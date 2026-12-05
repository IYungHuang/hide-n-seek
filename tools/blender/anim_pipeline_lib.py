"""Reusable Blender animation pipeline helpers for hide-n-seek.

Works in both BlenderMCP (`execute_blender_code`) and headless `blender -b`.
Provides rig inspection, world-space pose bone keying, analytic two-bone IK,
headless-safe multi-view validation rendering, non-destructive Unity FBX export,
and handoff payload serialization.
"""

from __future__ import annotations

import json
import math
import os
from typing import Iterable, Optional

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

DEFAULT_MANIFEST_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "rig_manifest.json")

_DEFAULT_LIMB_BONES = (
    "Hips",
    "Spine",
    "Chest",
    "Head",
    "LeftArm",
    "LeftForeArm",
    "LeftHand",
    "RightArm",
    "RightForeArm",
    "RightHand",
    "LeftUpLeg",
    "LeftLeg",
    "LeftFoot",
    "RightUpLeg",
    "RightLeg",
    "RightFoot",
)


def load_manifest(manifest_path: Optional[str] = None) -> dict:
    """Load rig_manifest.json from the given path or default sibling file."""
    path = os.path.expanduser(manifest_path or DEFAULT_MANIFEST_PATH)
    with open(path, "r", encoding="utf-8") as f:
        return json.load(f)


def get_character_spec(character_id: str, manifest_path: Optional[str] = None) -> dict:
    """Return a character entry from rig_manifest.json, raising KeyError if missing."""
    manifest = load_manifest(manifest_path)
    characters = manifest.get("characters", {})
    if character_id not in characters:
        raise KeyError(
            f"Character '{character_id}' not found in manifest. Available: {sorted(characters.keys())}"
        )
    return characters[character_id]


def find_armature(
    armature_name: Optional[str] = None,
    character_spec: Optional[dict] = None,
) -> bpy.types.Object:
    """Resolve an armature object by explicit name, manifest spec, or single-armature fallback."""
    candidates = []
    if armature_name:
        candidates.append(armature_name)
    if character_spec and character_spec.get("armature_name"):
        candidates.append(character_spec["armature_name"])

    for name in candidates:
        obj = bpy.data.objects.get(name)
        if obj and obj.type == "ARMATURE":
            return obj

    armatures = [obj for obj in bpy.data.objects if obj.type == "ARMATURE"]
    if len(armatures) == 1:
        return armatures[0]
    if not armatures:
        raise ValueError("No ARMATURE object found in the current Blender scene.")
    raise ValueError(
        f"Multiple armatures found ({[a.name for a in armatures]}); specify armature_name explicitly."
    )


def _round_vec(vec: Iterable[float], digits: int = 4) -> list[float]:
    return [round(float(v), digits) for v in vec]


def _resolve_bone_name(arm_obj: bpy.types.Object, raw_name: str, bone_prefix: str = "") -> Optional[str]:
    if raw_name in arm_obj.pose.bones:
        return raw_name
    if bone_prefix and f"{bone_prefix}{raw_name}" in arm_obj.pose.bones:
        return f"{bone_prefix}{raw_name}"
    return None


def inspect_scene_rig(
    character_id: Optional[str] = None,
    armature_name: Optional[str] = None,
    target_sockets: Optional[list[str]] = None,
    bone_names: Optional[list[str]] = None,
    manifest_path: Optional[str] = None,
) -> str:
    """Inspect armature transforms, IK controls, key bones, and socket empties as JSON."""
    spec = get_character_spec(character_id, manifest_path) if character_id else None
    arm_obj = find_armature(armature_name=armature_name, character_spec=spec)
    bpy.context.view_layer.update()

    scale = arm_obj.scale
    rot_deg = [math.degrees(a) for a in arm_obj.rotation_euler]
    warnings = []
    if any(abs(s - 1.0) > 1e-3 for s in scale):
        warnings.append(f"Armature scale is { _round_vec(scale) }; expected (1, 1, 1).")
    if any(abs(r) > 1e-2 for r in rot_deg):
        warnings.append(f"Armature rotation_deg is { _round_vec(rot_deg, 2) }; expected (0, 0, 0).")

    report: dict = {
        "character_id": character_id,
        "armature": arm_obj.name,
        "world_location": _round_vec(arm_obj.matrix_world.translation),
        "world_rotation_deg": _round_vec(rot_deg, 2),
        "world_scale": _round_vec(scale),
        "transform_warnings": warnings,
        "total_bones": len(arm_obj.pose.bones),
        "ik_controls": {},
        "bones": {},
        "sockets": {},
    }

    if spec and spec.get("ik_controls"):
        for role, bname in spec["ik_controls"].items():
            if not bname:
                continue
            pbone = arm_obj.pose.bones.get(bname)
            if pbone:
                wmat = arm_obj.matrix_world @ pbone.matrix
                report["ik_controls"][role] = {
                    "bone_name": bname,
                    "world_location": _round_vec(wmat.translation),
                    "local_x_axis": _round_vec(wmat.col[0].xyz.normalized(), 3),
                    "local_y_axis": _round_vec(wmat.col[1].xyz.normalized(), 3),
                    "local_z_axis": _round_vec(wmat.col[2].xyz.normalized(), 3),
                }

    prefix = spec.get("bone_prefix", "mixamorig:") if spec else "mixamorig:"
    requested_bones = bone_names if bone_names is not None else list(_DEFAULT_LIMB_BONES)
    for raw_name in requested_bones:
        resolved = _resolve_bone_name(arm_obj, raw_name, prefix)
        if not resolved:
            continue
        pbone = arm_obj.pose.bones[resolved]
        wmat = arm_obj.matrix_world @ pbone.matrix
        report["bones"][resolved] = {
            "world_head": _round_vec(arm_obj.matrix_world @ pbone.head),
            "world_tail": _round_vec(arm_obj.matrix_world @ pbone.tail),
            "local_x_axis": _round_vec(wmat.col[0].xyz.normalized(), 3),
            "local_y_axis": _round_vec(wmat.col[1].xyz.normalized(), 3),
            "local_z_axis": _round_vec(wmat.col[2].xyz.normalized(), 3),
        }

    if target_sockets:
        for sock_name in target_sockets:
            obj = bpy.data.objects.get(sock_name)
            if obj:
                report["sockets"][sock_name] = {
                    "world_location": _round_vec(obj.matrix_world.translation),
                    "world_rotation_deg": _round_vec(
                        [math.degrees(a) for a in obj.matrix_world.to_euler()], 2
                    ),
                }
            else:
                report["sockets"][sock_name] = {"error": "Not found in scene"}

    return json.dumps(report, indent=2, ensure_ascii=False)


def set_pose_bone_world(
    armature_name: str,
    bone_name: str,
    frame: Optional[int],
    world_location: Optional[Iterable[float]] = None,
    world_rotation_deg: Optional[Iterable[float]] = None,
    rotation_mode: str = "QUATERNION",
) -> None:
    """Set a pose bone's world-space location and/or rotation and optionally keyframe it.

    Converts world transforms into armature pose space via `pbone.matrix` rather than
    writing world values directly to local Euler/location channels.
    """
    scene = bpy.context.scene
    if frame is not None:
        scene.frame_set(frame)

    arm_obj = bpy.data.objects[armature_name]
    pbone = arm_obj.pose.bones[bone_name]
    pbone.rotation_mode = rotation_mode
    bpy.context.view_layer.update()

    arm_inv = arm_obj.matrix_world.inverted()
    current_pose_mat = pbone.matrix.copy()
    current_loc, current_rot, current_scale = current_pose_mat.decompose()

    if world_location is not None:
        target_loc = arm_inv @ Vector(world_location)
    else:
        target_loc = current_loc

    if world_rotation_deg is not None:
        rad = [math.radians(float(d)) for d in world_rotation_deg]
        world_rot = Euler(rad, "XYZ").to_quaternion()
        arm_rot_inv = arm_obj.matrix_world.to_3x3().to_quaternion().inverted()
        target_rot = (arm_rot_inv @ world_rot).normalized()
    else:
        target_rot = current_rot

    new_pose_mat = (
        Matrix.Translation(target_loc)
        @ target_rot.to_matrix().to_4x4()
        @ Matrix.Diagonal(current_scale.to_4d())
    )
    pbone.matrix = new_pose_mat
    bpy.context.view_layer.update()

    if frame is not None:
        if world_location is not None:
            pbone.keyframe_insert(data_path="location", frame=frame)
        if world_rotation_deg is not None:
            data_path = "rotation_quaternion" if rotation_mode == "QUATERNION" else "rotation_euler"
            pbone.keyframe_insert(data_path=data_path, frame=frame)


def _rotate_pose_bone_world(
    arm_obj: bpy.types.Object,
    pbone: bpy.types.PoseBone,
    from_dir_world: Vector,
    to_dir_world: Vector,
) -> None:
    """Rotate a pose bone around its head so `from_dir_world` aligns with `to_dir_world`."""
    arm_rot_inv = arm_obj.matrix_world.to_3x3().inverted()
    from_arm = (arm_rot_inv @ from_dir_world).normalized()
    to_arm = (arm_rot_inv @ to_dir_world).normalized()
    if from_arm.length < 1e-6 or to_arm.length < 1e-6:
        return

    rot_arm = from_arm.rotation_difference(to_arm)
    m = pbone.matrix.copy()
    pivot = m.translation.copy()
    pbone.matrix = (
        Matrix.Translation(pivot)
        @ rot_arm.to_matrix().to_4x4()
        @ Matrix.Translation(-pivot)
        @ m
    )
    bpy.context.view_layer.update()


def aim_bone_chain_two_bone(
    armature_name: str,
    upper_bone: str,
    lower_bone: str,
    end_bone: str,
    target_world: Iterable[float],
    pole_world: Iterable[float],
    frame: Optional[int] = None,
) -> dict:
    """Analytic two-bone IK solver operating directly on FK pose bones.

    Allows precise world-space placement on Mixamo or custom FK rigs without requiring
    pre-built Blender IK constraints.
    """
    scene = bpy.context.scene
    if frame is not None:
        scene.frame_set(frame)

    arm_obj = bpy.data.objects[armature_name]
    pb_upper = arm_obj.pose.bones[upper_bone]
    pb_lower = arm_obj.pose.bones[lower_bone]
    pb_end = arm_obj.pose.bones[end_bone]
    pb_upper.rotation_mode = "QUATERNION"
    pb_lower.rotation_mode = "QUATERNION"
    bpy.context.view_layer.update()

    mw = arm_obj.matrix_world
    a = mw @ pb_upper.head
    b = mw @ pb_lower.head
    c = mw @ pb_end.head
    t = Vector(target_world)
    p = Vector(pole_world)

    l1 = (b - a).length
    l2 = (c - b).length
    if l1 < 1e-5 or l2 < 1e-5:
        raise ValueError(f"Degenerate bone chain lengths: l1={l1}, l2={l2}")

    to_target = t - a
    raw_dist = to_target.length
    min_dist = abs(l1 - l2) + 1e-4
    max_dist = (l1 + l2) - 1e-4
    d = max(min_dist, min(max_dist, raw_dist))
    dir_at = to_target.normalized() if raw_dist > 1e-6 else Vector((0.0, -1.0, 0.0))

    cos_alpha = max(-1.0, min(1.0, (l1 * l1 + d * d - l2 * l2) / (2.0 * l1 * d)))
    sin_alpha = math.sqrt(max(0.0, 1.0 - cos_alpha * cos_alpha))

    pole_proj = (p - a) - dir_at * (p - a).dot(dir_at)
    if pole_proj.length < 1e-6:
        fallback = Vector((0.0, 0.0, 1.0)) if abs(dir_at.z) < 0.9 else Vector((1.0, 0.0, 0.0))
        pole_proj = fallback - dir_at * fallback.dot(dir_at)
    bend_dir = pole_proj.normalized()

    b_target = a + (dir_at * cos_alpha + bend_dir * sin_alpha) * l1

    # 1. Aim upper bone toward desired mid-joint position
    upper_now = (mw @ pb_lower.head) - (mw @ pb_upper.head)
    _rotate_pose_bone_world(arm_obj, pb_upper, upper_now, b_target - (mw @ pb_upper.head))

    # 2. Aim lower bone toward target position
    b_now = mw @ pb_lower.head
    lower_now = (mw @ pb_end.head) - b_now
    _rotate_pose_bone_world(arm_obj, pb_lower, lower_now, t - b_now)

    if frame is not None:
        pb_upper.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        pb_lower.keyframe_insert(data_path="rotation_quaternion", frame=frame)

    end_after = mw @ pb_end.head
    return {
        "end_bone": end_bone,
        "target_world": _round_vec(t),
        "achieved_world": _round_vec(end_after),
        "error_m": round((end_after - t).length, 5),
    }


def _armature_world_bounds(arm_obj: bpy.types.Object) -> tuple[Vector, Vector]:
    """Compute world-space min/max bounds from child meshes or pose bone joints."""
    pts: list[Vector] = []
    for obj in bpy.data.objects:
        if obj.type == "MESH" and (obj.parent == arm_obj or any(
            m.type == "ARMATURE" and m.object == arm_obj for m in obj.modifiers
        )):
            for corner in obj.bound_box:
                pts.append(obj.matrix_world @ Vector(corner))

    if not pts:
        for pbone in arm_obj.pose.bones:
            pts.append(arm_obj.matrix_world @ pbone.head)
            pts.append(arm_obj.matrix_world @ pbone.tail)

    mins = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    maxs = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mins, maxs


def _pick_render_engine() -> str:
    """Pick a fast render engine; probe by assignment because enum lists differ across Blender versions."""
    scene = bpy.context.scene
    prev = scene.render.engine
    for engine in ("BLENDER_WORKBENCH", "BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = engine
            return engine
        except TypeError:
            continue
    scene.render.engine = prev
    return prev


def capture_validation_views(
    output_dir: str,
    frame: int,
    armature_name: Optional[str] = None,
    views: Iterable[str] = ("front", "side", "three_quarter"),
    include_fpv: bool = False,
    head_bone: Optional[str] = None,
    fpv_eye_offset_z: float = 0.10,
    resolution: tuple[int, int] = (768, 768),
) -> list[str]:
    """Render validation views using temporary cameras, safe for both headless and GUI Blender."""
    os.makedirs(output_dir, exist_ok=True)
    arm_obj = find_armature(armature_name=armature_name)
    scene = bpy.context.scene
    scene.frame_set(frame)
    bpy.context.view_layer.update()

    mins, maxs = _armature_world_bounds(arm_obj)
    center = (mins + maxs) * 0.5
    extent = max((maxs - mins).length, 0.5)
    dist = extent * 1.45

    view_dirs = {
        "front": Vector((0.0, -1.0, 0.08)).normalized(),
        "side": Vector((1.0, 0.0, 0.08)).normalized(),
        "three_quarter": Vector((0.7, -0.7, 0.25)).normalized(),
        "back": Vector((0.0, 1.0, 0.12)).normalized(),
    }

    prev_state = {
        "camera": scene.camera,
        "engine": scene.render.engine,
        "res_x": scene.render.resolution_x,
        "res_y": scene.render.resolution_y,
        "file_format": scene.render.image_settings.file_format,
        "filepath": scene.render.filepath,
    }

    created_cam_objs: list[bpy.types.Object] = []
    saved_files: list[str] = []

    try:
        scene.render.engine = _pick_render_engine()
        if scene.render.engine == "BLENDER_WORKBENCH":
            # Readable studio-lit gray clay so a VLM can judge silhouettes and limb depth.
            sh = scene.display.shading
            sh.light = "STUDIO"
            sh.color_type = "SINGLE"
            sh.single_color = (0.75, 0.75, 0.75)
        scene.render.resolution_x = int(resolution[0])
        scene.render.resolution_y = int(resolution[1])
        scene.render.image_settings.file_format = "PNG"

        requested = list(views)
        if include_fpv and "fpv" not in requested:
            requested.append("fpv")

        for tag in requested:
            cam_data = bpy.data.cameras.new(f"_EvalCam_{tag}")
            cam_obj = bpy.data.objects.new(f"_EvalCam_{tag}", cam_data)
            scene.collection.objects.link(cam_obj)
            created_cam_objs.append(cam_obj)

            if tag == "fpv":
                cam_data.lens = 24.0
                cam_data.clip_start = 0.02
                resolved_head = _resolve_bone_name(arm_obj, head_bone or "Head", "mixamorig:")
                if resolved_head:
                    head_pos = arm_obj.matrix_world @ arm_obj.pose.bones[resolved_head].head
                    eye_pos = head_pos + Vector((0.0, 0.0, fpv_eye_offset_z))
                else:
                    eye_pos = Vector((center.x, center.y, maxs.z - 0.15))
                cam_obj.location = eye_pos
                look_dir = Vector((0.0, -1.0, -0.15)).normalized()
                cam_obj.rotation_euler = look_dir.to_track_quat("-Z", "Y").to_euler()
            else:
                direction = view_dirs.get(tag, view_dirs["three_quarter"])
                cam_obj.location = center + direction * dist
                look_dir = (center - cam_obj.location).normalized()
                cam_obj.rotation_euler = look_dir.to_track_quat("-Z", "Y").to_euler()

            scene.camera = cam_obj
            out_path = os.path.join(output_dir, f"eval_f{frame:03d}_{tag}.png")
            scene.render.filepath = out_path
            bpy.ops.render.render(write_still=True)
            saved_files.append(out_path)
    finally:
        scene.camera = prev_state["camera"]
        scene.render.engine = prev_state["engine"]
        scene.render.resolution_x = prev_state["res_x"]
        scene.render.resolution_y = prev_state["res_y"]
        scene.render.image_settings.file_format = prev_state["file_format"]
        scene.render.filepath = prev_state["filepath"]
        for cam_obj in created_cam_objs:
            cam_data = cam_obj.data
            bpy.data.objects.remove(cam_obj, do_unlink=True)
            if cam_data and cam_data.users == 0:
                bpy.data.cameras.remove(cam_data)

    return saved_files


def bake_and_export_unity_fbx(
    output_fbx_path: str,
    frame_start: int,
    frame_end: int,
    armature_name: Optional[str] = None,
    clip_name: Optional[str] = None,
    character_id: Optional[str] = None,
    manifest_path: Optional[str] = None,
    deform_only: bool = True,
) -> str:
    """Non-destructively bake pose animation on a duplicate armature and export Unity FBX."""
    manifest = load_manifest(manifest_path) if os.path.exists(manifest_path or DEFAULT_MANIFEST_PATH) else {}
    exp_cfg = manifest.get("defaults", {}).get("export", {})
    spec = get_character_spec(character_id, manifest_path) if character_id else None
    arm_obj = find_armature(armature_name=armature_name, character_spec=spec)

    abs_fbx_path = os.path.abspath(os.path.expanduser(output_fbx_path))
    os.makedirs(os.path.dirname(abs_fbx_path), exist_ok=True)

    scene = bpy.context.scene
    prev_start, prev_end = scene.frame_start, scene.frame_end
    temp_arm = None

    try:
        if bpy.context.object and bpy.context.object.mode != "OBJECT":
            bpy.ops.object.mode_set(mode="OBJECT")

        bpy.ops.object.select_all(action="DESELECT")
        arm_obj.select_set(True)
        bpy.context.view_layer.objects.active = arm_obj
        bpy.ops.object.duplicate()
        temp_arm = bpy.context.active_object
        temp_arm.name = f"{arm_obj.name}_TempExport"

        if clip_name and temp_arm.animation_data and temp_arm.animation_data.action:
            temp_arm.animation_data.action.name = clip_name

        bpy.ops.object.mode_set(mode="POSE")
        bpy.ops.pose.select_all(action="SELECT")
        bpy.ops.nla.bake(
            frame_start=int(frame_start),
            frame_end=int(frame_end),
            only_selected=False,
            visual_keying=bool(exp_cfg.get("bake_visual_keying", True)),
            clear_constraints=bool(exp_cfg.get("clear_constraints", True)),
            clear_parents=False,
            use_current_action=True,
            bake_types={"POSE"},
        )

        bpy.ops.object.mode_set(mode="OBJECT")
        bpy.ops.object.select_all(action="DESELECT")
        temp_arm.select_set(True)
        bpy.context.view_layer.objects.active = temp_arm
        scene.frame_start = int(frame_start)
        scene.frame_end = int(frame_end)

        bpy.ops.export_scene.fbx(
            filepath=abs_fbx_path,
            use_selection=True,
            object_types={"ARMATURE"},
            use_armature_deform_only=bool(deform_only),
            add_leaf_bones=bool(exp_cfg.get("add_leaf_bones", False)),
            bake_anim=True,
            bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=False,
            bake_anim_use_all_actions=False,
            bake_anim_force_startend_keying=True,
            bake_anim_simplify_factor=float(exp_cfg.get("bake_anim_simplify_factor", 0.0)),
            axis_forward=str(exp_cfg.get("axis_forward", "-Z")),
            axis_up=str(exp_cfg.get("axis_up", "Y")),
            apply_scale_options=str(exp_cfg.get("apply_scale_options", "FBX_SCALE_ALL")),
            bake_space_transform=bool(exp_cfg.get("bake_space_transform", True)),
        )
    finally:
        scene.frame_start = prev_start
        scene.frame_end = prev_end
        if bpy.context.object and bpy.context.object.mode != "OBJECT":
            try:
                bpy.ops.object.mode_set(mode="OBJECT")
            except RuntimeError:
                pass
        if temp_arm is not None and temp_arm.name in bpy.data.objects:
            temp_data = temp_arm.data
            bpy.data.objects.remove(temp_arm, do_unlink=True)
            if temp_data and temp_data.users == 0:
                bpy.data.armatures.remove(temp_data)

    return abs_fbx_path


def write_handoff_payload(output_json_path: str, payload: dict) -> str:
    """Write a standardized handoff JSON payload for Unity integration."""
    abs_path = os.path.abspath(os.path.expanduser(output_json_path))
    os.makedirs(os.path.dirname(abs_path), exist_ok=True)
    with open(abs_path, "w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2, ensure_ascii=False)
    return abs_path


def bind_action_compat(arm_obj, action) -> None:
    """Assign an Action to an armature, binding Blender 5.2+ action_slot if present."""
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()
    arm_obj.animation_data.action = action
    if hasattr(action, "slots") and action.slots:
        arm_obj.animation_data.action_slot = action.slots[0]


def analyze_reference_fbx(fbx_path: str) -> dict:
    """Inspect a reference FBX in headless Blender (rig family, range, root travel, peak hand speed)."""
    abs_path = os.path.abspath(os.path.expanduser(fbx_path))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=abs_path)

    arm = find_armature()
    bone_names = {b.name for b in arm.pose.bones}
    if any(n.startswith("mixamorig:") for n in bone_names):
        rig_family = "mixamo"
        hips_name, rhand_name, lknee_name, rknee_name = (
            "mixamorig:Hips",
            "mixamorig:RightHand",
            "mixamorig:LeftLeg",
            "mixamorig:RightLeg",
        )
    elif "pelvis" in bone_names and "hand_r" in bone_names:
        rig_family = "ue_mannequin"
        hips_name, rhand_name, lknee_name, rknee_name = (
            "pelvis",
            "hand_r",
            "calf_l",
            "calf_r",
        )
    else:
        rig_family = "custom"
        hips_name = next((b.name for b in arm.pose.bones if "hip" in b.name.lower() or "pelvis" in b.name.lower()), "")
        rhand_name = next((b.name for b in arm.pose.bones if "righthand" in b.name.lower() or "hand_r" in b.name.lower()), "")
        lknee_name, rknee_name = "", ""

    act = arm.animation_data.action if arm.animation_data else None
    if act is None and bpy.data.actions:
        act = bpy.data.actions[0]
        bind_action_compat(arm, act)
    if act is None:
        raise ValueError(f"No action found in {abs_path}")

    f_start = int(round(act.frame_range[0]))
    f_end = int(round(act.frame_range[1]))
    fps = float(bpy.context.scene.render.fps) / max(1e-6, float(bpy.context.scene.render.fps_base))

    def _wpos(bname):
        pb = arm.pose.bones.get(bname)
        return (arm.matrix_world @ pb.head) if pb else None

    hips_pts = []
    min_hz, max_hz = float("inf"), float("-inf")
    lk_min_z, rk_min_z = float("inf"), float("inf")
    prev_ry = None
    peak_vel, peak_frame = -float("inf"), f_start

    for f in range(f_start, f_end + 1):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        hp = _wpos(hips_name)
        if hp is not None:
            hips_pts.append(hp.copy())
            min_hz, max_hz = min(min_hz, hp.z), max(max_hz, hp.z)
        lk = _wpos(lknee_name)
        if lk is not None:
            lk_min_z = min(lk_min_z, lk.z)
        rk = _wpos(rknee_name)
        if rk is not None:
            rk_min_z = min(rk_min_z, rk.z)
        rh = _wpos(rhand_name)
        if rh is not None:
            if prev_ry is not None:
                fwd_vel = (prev_ry - rh.y) * fps  # -Y forward
                if fwd_vel > peak_vel:
                    peak_vel, peak_frame = fwd_vel, f
            prev_ry = rh.y

    dh = (hips_pts[-1] - hips_pts[0]) if len(hips_pts) >= 2 else Vector((0.0, 0.0, 0.0))
    return {
        "fbx_path": abs_path,
        "rig_family": rig_family,
        "frames": [f_start, f_end],
        "fps": round(fps, 2),
        "duration_sec": round((f_end - f_start) / max(1.0, fps), 3),
        "hips_delta_m": [round(dh.x, 3), round(dh.y, 3), round(dh.z, 3)],
        "is_in_place": (dh.x ** 2 + dh.y ** 2) ** 0.5 < 0.15,
        "hips_z_range_m": [round(min_hz, 3), round(max_hz, 3)] if hips_pts else None,
        "knee_z_min_m": {
            "left": round(lk_min_z, 3) if lk_min_z < float("inf") else None,
            "right": round(rk_min_z, 3) if rk_min_z < float("inf") else None,
        },
        "right_hand_peak_fwd_vel": {"frame": peak_frame, "mps": round(peak_vel, 2)} if peak_vel > -float("inf") else None,
    }
