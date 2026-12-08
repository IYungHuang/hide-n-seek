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
import numpy as np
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


_HUMANOID_BONE_ALIASES: dict[str, tuple[str, ...]] = {
    "Spine2": ("Spine2", "Chest", "UpperChest"),
    "Chest": ("Chest", "Spine2", "UpperChest"),
    "LeftArm": ("LeftArm", "LeftUpperArm"),
    "RightArm": ("RightArm", "RightUpperArm"),
    "LeftForeArm": ("LeftForeArm", "LeftLowerArm"),
    "RightForeArm": ("RightForeArm", "RightLowerArm"),
    "LeftUpLeg": ("LeftUpLeg", "LeftUpperLeg"),
    "RightUpLeg": ("RightUpLeg", "RightUpperLeg"),
    "LeftLeg": ("LeftLeg", "LeftLowerLeg"),
    "RightLeg": ("RightLeg", "RightLowerLeg"),
    "LeftToeBase": ("LeftToeBase", "LeftToes"),
    "RightToeBase": ("RightToeBase", "RightToes"),
}


def _resolve_bone_name(arm_obj: bpy.types.Object, raw_name: str, bone_prefix: str = "") -> Optional[str]:
    db = arm_obj.data.bones
    prefixes = [bone_prefix] + (["mixamorig:"] if bone_prefix != "mixamorig:" else [])
    for p in prefixes:
        if raw_name in db:
            return raw_name
        if p and f"{p}{raw_name}" in db:
            return f"{p}{raw_name}"
    for p in prefixes:
        for alias in _HUMANOID_BONE_ALIASES.get(raw_name, ()):
            if alias in db:
                return alias
            if p and f"{p}{alias}" in db:
                return f"{p}{alias}"
    return None


def _get_pbone(
    arm_obj: bpy.types.Object, raw_name: str, bone_prefix: str = "mixamorig:"
) -> Optional[bpy.types.PoseBone]:
    bname = _resolve_bone_name(arm_obj, raw_name, bone_prefix)
    return arm_obj.pose.bones.get(bname) if bname else None


def _get_dbone(
    arm_obj: bpy.types.Object, raw_name: str, bone_prefix: str = "mixamorig:"
) -> Optional[bpy.types.Bone]:
    bname = _resolve_bone_name(arm_obj, raw_name, bone_prefix)
    return arm_obj.data.bones.get(bname) if bname else None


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
    soft_limit: float = 0.96,
    clavicle_bone: Optional[str] = None,
    clavicle_weight: float = 0.30,
    max_clavicle_deg: float = 25.0,
) -> dict:
    """Analytic two-bone IK solver with Soft-IK and optional scapulohumeral clavicle rhythm.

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
    pb_clav = arm_obj.pose.bones.get(clavicle_bone) if clavicle_bone else None

    # Stateless reset so repeated keyframes never accumulate clavicle or swing-roll drift
    pb_upper.rotation_mode = "QUATERNION"
    pb_lower.rotation_mode = "QUATERNION"
    pb_upper.matrix_basis.identity()
    pb_lower.matrix_basis.identity()
    if pb_clav is not None:
        pb_clav.rotation_mode = "QUATERNION"
        pb_clav.matrix_basis.identity()
    bpy.context.view_layer.update()

    mw = arm_obj.matrix_world
    t = Vector(target_world)
    p = Vector(pole_world)

    # Optional scapulohumeral rhythm: drive clavicle toward target before solving arm IK
    if pb_clav is not None and clavicle_weight > 0.0:
        clav_head = mw @ pb_clav.head
        upper_head_now = mw @ pb_upper.head
        from_v = upper_head_now - clav_head
        to_v = t - clav_head
        if from_v.length > 1e-5 and to_v.length > 1e-5:
            q_full = from_v.normalized().rotation_difference(to_v.normalized())
            axis, ang = q_full.to_axis_angle()
            clamped_ang = min(ang * clavicle_weight, math.radians(max_clavicle_deg))
            if clamped_ang > 1e-5:
                rot_world = Quaternion(axis, clamped_ang)
                arm_rot_inv = mw.to_3x3().inverted().to_quaternion()
                rot_arm = (arm_rot_inv @ rot_world @ arm_rot_inv.inverted()).normalized()
                m_c = pb_clav.matrix.copy()
                piv_c = m_c.translation.copy()
                pb_clav.matrix = (
                    Matrix.Translation(piv_c)
                    @ rot_arm.to_matrix().to_4x4()
                    @ Matrix.Translation(-piv_c)
                    @ m_c
                )
                bpy.context.view_layer.update()
        if frame is not None:
            pb_clav.keyframe_insert(data_path="rotation_quaternion", frame=frame)

    a = mw @ pb_upper.head
    b = mw @ pb_lower.head
    c = mw @ pb_end.head

    l1 = (b - a).length
    l2 = (c - b).length
    if l1 < 1e-5 or l2 < 1e-5:
        raise ValueError(f"Degenerate bone chain lengths: l1={l1}, l2={l2}")

    to_target = t - a
    raw_dist = to_target.length
    min_dist = abs(l1 - l2) + 1e-4
    total_len = l1 + l2
    soft_start = 0.90 * total_len
    soft_max = min(0.995, float(soft_limit)) * total_len
    if raw_dist <= soft_start:
        d = max(min_dist, raw_dist)
    else:
        span = max(1e-4, soft_max - soft_start)
        d = soft_start + span * math.tanh((raw_dist - soft_start) / span)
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



def orient_bone_two_axis_world(
    armature_name: str,
    bone_name: str,
    primary_dir_world: Iterable[float],
    secondary_dir_world: Iterable[float],
    primary_axis: str = "Y",
    secondary_axis: str = "Z",
    frame: Optional[int] = None,
) -> None:
    """Orient a pose bone in world space using two orthogonalized axes (no twist ambiguity)."""
    scene = bpy.context.scene
    if frame is not None:
        scene.frame_set(frame)

    arm_obj = bpy.data.objects[armature_name]
    pbone = arm_obj.pose.bones[bone_name]
    pbone.rotation_mode = "QUATERNION"
    bpy.context.view_layer.update()

    p_vec = Vector(primary_dir_world)
    if p_vec.length < 1e-6:
        raise ValueError(f"Zero primary_dir_world for bone '{bone_name}'.")
    p_vec.normalize()

    s_raw = Vector(secondary_dir_world)
    s_proj = s_raw - p_vec * s_raw.dot(p_vec)
    if s_proj.length < 1e-6:
        fallback = Vector((0.0, 0.0, 1.0)) if abs(p_vec.z) < 0.9 else Vector((1.0, 0.0, 0.0))
        s_proj = fallback - p_vec * fallback.dot(p_vec)
    s_vec = s_proj.normalized()

    def _parse_axis(tag: str) -> tuple[str, float]:
        t = tag.strip().upper()
        if t.startswith("-"):
            return t[1:], -1.0
        return t, 1.0

    p_base, p_sign = _parse_axis(primary_axis)
    s_base, s_sign = _parse_axis(secondary_axis)
    if p_base == s_base or p_base not in ("X", "Y", "Z") or s_base not in ("X", "Y", "Z"):
        raise ValueError(f"Invalid orthogonal axis pair: {primary_axis}, {secondary_axis}")

    cols: dict[str, Vector] = {
        p_base: p_vec * p_sign,
        s_base: s_vec * s_sign,
    }
    if "X" not in cols:
        cols["X"] = cols["Y"].cross(cols["Z"]).normalized()
    elif "Y" not in cols:
        cols["Y"] = cols["Z"].cross(cols["X"]).normalized()
    else:
        cols["Z"] = cols["X"].cross(cols["Y"]).normalized()

    rot_world = Matrix((cols["X"], cols["Y"], cols["Z"])).transposed()
    arm_rot_inv = arm_obj.matrix_world.to_3x3().inverted()
    rot_arm = (arm_rot_inv @ rot_world).to_quaternion().normalized()

    m = pbone.matrix.copy()
    loc, _, scale = m.decompose()
    pbone.matrix = (
        Matrix.Translation(loc)
        @ rot_arm.to_matrix().to_4x4()
        @ Matrix.Diagonal(scale.to_4d())
    )
    bpy.context.view_layer.update()

    if frame is not None:
        pbone.keyframe_insert(data_path="rotation_quaternion", frame=frame)


def _measure_hand_palm_axes(
    arm_obj: bpy.types.Object,
    side: str,
    bone_prefix: str = "mixamorig:",
) -> tuple[str, int]:
    """Inspect rest-pose bone matrices (100% pose-invariant) to find local palm axis and finger curl sign."""
    hand_b = _get_dbone(arm_obj, f"{side}Hand", bone_prefix)
    if hand_b is None:
        return "Z", 1
    idx_b = _get_dbone(arm_obj, f"{side}HandIndex1", bone_prefix)
    mid_b = _get_dbone(arm_obj, f"{side}HandMiddle1", bone_prefix)
    pnk_b = _get_dbone(arm_obj, f"{side}HandPinky1", bone_prefix)

    rmat = hand_b.matrix_local.to_3x3()
    if idx_b and mid_b and pnk_b:
        o = hand_b.head_local
        y_palm = (mid_b.head_local - o).normalized()
        x_palm = idx_b.head_local - pnk_b.head_local
        x_palm = (x_palm - y_palm * x_palm.dot(y_palm)).normalized()
        palm_sign = 1.0 if side.lower().startswith("r") else -1.0
        palm_rest = (x_palm.cross(y_palm) * palm_sign).normalized()
    else:
        palm_rest = rmat.col[2].normalized()

    candidates = {
        "Z": rmat.col[2].normalized(),
        "-Z": -rmat.col[2].normalized(),
        "X": rmat.col[0].normalized(),
        "-X": -rmat.col[0].normalized(),
    }
    best_axis = max(candidates.keys(), key=lambda k: candidates[k].dot(palm_rest))

    flex_sign = 1
    if mid_b is not None:
        mid3_b = _get_dbone(arm_obj, f"{side}HandMiddle3", bone_prefix) or mid_b
        m_loc = mid_b.matrix_local.to_3x3()
        rot_x20 = Euler((math.radians(20.0), 0.0, 0.0), "XYZ").to_matrix()
        rel_tip = mid3_b.tail_local - mid_b.head_local
        rotated_tip = mid_b.head_local + (m_loc @ rot_x20 @ m_loc.inverted()) @ rel_tip
        flex_sign = 1 if (rotated_tip - mid3_b.tail_local).dot(palm_rest) >= 0.0 else -1

    return best_axis, flex_sign


def _chest_orthonormal_axes(
    arm_obj: bpy.types.Object,
    bone_prefix: str = "mixamorig:",
) -> tuple[Vector, Vector, Vector, Vector, Vector]:
    """Return (chest_head, chest_tail, left_ax, fwd_ax, up_ax) in world space from posed Spine2/Chest."""
    mw = arm_obj.matrix_world
    chest_pb = _get_pbone(arm_obj, "Spine2", bone_prefix) or _get_pbone(arm_obj, "Chest", bone_prefix)
    if chest_pb is None:
        o = mw.translation.copy()
        return o, o + Vector((0.0, 0.0, 0.15)), Vector((1.0, 0.0, 0.0)), Vector((0.0, -1.0, 0.0)), Vector((0.0, 0.0, 1.0))
    p_head = mw @ chest_pb.head
    p_tail = mw @ chest_pb.tail
    up_ax = (p_tail - p_head).normalized() if (p_tail - p_head).length > 1e-5 else Vector((0.0, 0.0, 1.0))
    left_raw = (mw @ chest_pb.matrix).col[0].xyz.normalized()
    fwd_ax = left_raw.cross(up_ax).normalized()
    left_ax = up_ax.cross(fwd_ax).normalized()
    return p_head, p_tail, left_ax, fwd_ax, up_ax


def chest_rel_to_world(
    armature_name: str,
    offset_lfu: Iterable[float],
    origin: str = "sternum",
    bone_prefix: str = "mixamorig:",
) -> Vector:
    """Convert chest-local (left_m, forward_m, up_m) offset into world space."""
    arm_obj = bpy.data.objects[armature_name]
    bpy.context.view_layer.update()
    p_head, p_tail, left_ax, fwd_ax, up_ax = _chest_orthonormal_axes(arm_obj, bone_prefix=bone_prefix)
    dl, df, du = (float(x) for x in offset_lfu)
    base = p_tail if origin == "sternum" else p_head
    return base + left_ax * dl + fwd_ax * df + up_ax * du


def chest_dir_to_world(
    armature_name: str,
    dir_lfu: Iterable[float],
    bone_prefix: str = "mixamorig:",
) -> Vector:
    """Convert chest-local (left, forward, up) direction vector into world space."""
    arm_obj = bpy.data.objects[armature_name]
    bpy.context.view_layer.update()
    _, _, left_ax, fwd_ax, up_ax = _chest_orthonormal_axes(arm_obj, bone_prefix=bone_prefix)
    dl, df, du = (float(x) for x in dir_lfu)
    return (left_ax * dl + fwd_ax * df + up_ax * du).normalized()


def aim_head_at_world(
    armature_name: str,
    look_dir_world: Iterable[float],
    up_dir_world: Iterable[float] = (0.0, 0.0, 1.0),
    neck_share: float = 0.35,
    bone_prefix: str = "mixamorig:",
    frame: Optional[int] = None,
) -> None:
    """Statelessly orient Neck and Head so face looks along look_dir_world with level up_dir_world."""
    scene = bpy.context.scene
    if frame is not None:
        scene.frame_set(frame)
    arm_obj = bpy.data.objects[armature_name]
    mw = arm_obj.matrix_world
    neck_pb = _get_pbone(arm_obj, "Neck", bone_prefix)
    head_pb = _get_pbone(arm_obj, "Head", bone_prefix)
    if head_pb is None:
        return
    if neck_pb is not None:
        neck_pb.rotation_mode = "QUATERNION"
        neck_pb.matrix_basis.identity()
    head_pb.rotation_mode = "QUATERNION"
    head_pb.matrix_basis.identity()
    bpy.context.view_layer.update()

    tgt_look = Vector(look_dir_world).normalized()
    raw_up = Vector(up_dir_world).normalized()
    tgt_up = raw_up - tgt_look * raw_up.dot(tgt_look)
    if tgt_up.length < 1e-5:
        fallback = Vector((0.0, 0.0, 1.0)) if abs(tgt_look.z) < 0.9 else Vector((1.0, 0.0, 0.0))
        tgt_up = fallback - tgt_look * fallback.dot(tgt_look)
    tgt_up.normalize()

    # Detect rest local forward axis of Head (+Z on Survivor/HeavyOni vs +Y on StalkerOni)
    head_db = _get_dbone(arm_obj, "Head", bone_prefix)
    rmat = head_db.matrix_local.to_3x3() if head_db else Matrix.Identity(3)
    rest_y = rmat.col[1].normalized()
    rest_z = rmat.col[2].normalized()
    # On Mixamo Y-up rigs, Head bone tail points up (+Y) and face points -Y (local +Z)
    prim_ax, sec_ax = ("Y", "Z") if abs(rest_y.z) > abs(rest_z.z) else ("Z", "Y")

    if neck_pb is not None and neck_share > 0.0:
        inh_mat = mw @ head_pb.matrix
        inh_up = inh_mat.col[1 if prim_ax == "Y" else 2].xyz.normalized()
        inh_look = inh_mat.col[2 if sec_ax == "Z" else 1].xyz.normalized()
        n_look = _slerp_dir(inh_look, tgt_look, neck_share)
        n_up = _slerp_dir(inh_up, tgt_up, neck_share)
        orient_bone_two_axis_world(
            armature_name, neck_pb.name,
            primary_dir_world=n_up, secondary_dir_world=n_look,
            primary_axis=prim_ax, secondary_axis=sec_ax, frame=frame,
        )

    orient_bone_two_axis_world(
        armature_name, head_pb.name,
        primary_dir_world=tgt_up, secondary_dir_world=tgt_look,
        primary_axis=prim_ax, secondary_axis=sec_ax, frame=frame,
    )


def compute_anatomical_pole(
    armature_name: str,
    side: str,
    limb: str,
    target_world: Iterable[float],
    elevation_bias: float = 0.0,
    lateral_bias: float = 0.0,
    pole_dir_override: Optional[Iterable[float]] = None,
    bone_prefix: str = "mixamorig:",
) -> Vector:
    """Compute a torso/pelvis-relative anatomical pole vector so elbows/knees never flip."""
    arm_obj = bpy.data.objects[armature_name]
    mw = arm_obj.matrix_world
    bpy.context.view_layer.update()

    t = Vector(target_world)
    if pole_dir_override is not None:
        root_pb = _get_pbone(arm_obj, f"{side}Arm" if limb.lower() == "arm" else f"{side}UpLeg", bone_prefix)
        mid = ((mw @ root_pb.head) + t) * 0.5
        return mid + Vector(pole_dir_override).normalized() * 0.65

    if limb.lower() == "arm":
        hips = _get_pbone(arm_obj, "Hips", bone_prefix)
        head = _get_pbone(arm_obj, "Head", bone_prefix) or _get_pbone(arm_obj, "Spine2", bone_prefix) or hips
        l_arm = _get_pbone(arm_obj, "LeftArm", bone_prefix)
        r_arm = _get_pbone(arm_obj, "RightArm", bone_prefix)
        up = ((mw @ head.head) - (mw @ hips.head)).normalized()
        left_vec = ((mw @ l_arm.head) - (mw @ r_arm.head)).normalized()
        fwd = left_vec.cross(up).normalized()
        side_out = left_vec if side.lower().startswith("l") else -left_vec
        root = mw @ _get_pbone(arm_obj, f"{side}Arm", bone_prefix).head
        mid = (root + t) * 0.5
        drop_up = (up * 0.45 + Vector((0.0, 0.0, 1.0)) * 0.55).normalized()
        lat_dist = 0.32 + float(lateral_bias)
        return mid + side_out * lat_dist - fwd * 0.30 - drop_up * (0.38 - float(elevation_bias))
    if limb.lower() == "leg":
        # Use 3D PELVIS frame (Hips + LeftUpLeg/RightUpLeg), never shoulders, so torso
        # counter-rotation cannot drag knees sideways while pelvic tilt + elevation_bias aim kicking knees.
        hips_pb = _get_pbone(arm_obj, "Hips", bone_prefix)
        l_hip = _get_pbone(arm_obj, "LeftUpLeg", bone_prefix)
        r_hip = _get_pbone(arm_obj, "RightUpLeg", bone_prefix)
        if hips_pb and ((mw @ hips_pb.tail) - (mw @ hips_pb.head)).length > 1e-4:
            pelvis_up = ((mw @ hips_pb.tail) - (mw @ hips_pb.head)).normalized()
        else:
            pelvis_up = Vector((0.0, 0.0, 1.0))
        raw_left = ((mw @ l_hip.head) - (mw @ r_hip.head)).normalized()
        left_vec = (raw_left - pelvis_up * raw_left.dot(pelvis_up)).normalized()
        fwd = left_vec.cross(pelvis_up).normalized()
        side_out = left_vec if side.lower().startswith("l") else -left_vec
        root = mw @ _get_pbone(arm_obj, f"{side}UpLeg", bone_prefix).head
        mid = (root + t) * 0.5
        return (
            mid
            + fwd * 0.65
            + side_out * (0.12 + float(lateral_bias))
            + pelvis_up * float(elevation_bias)
        )
    raise ValueError(f"Unknown limb '{limb}'; expected 'arm' or 'leg'.")


def orient_hand_from_forearm(
    armature_name: str,
    side: str,
    palm_normal_world: Iterable[float],
    hand_dir_world: Optional[Iterable[float]] = None,
    max_wrist_bend_deg: float = 50.0,
    forearm_twist_share: float = 0.72,
    bone_prefix: str = "mixamorig:",
    frame: Optional[int] = None,
) -> None:
    """Orient Hand from forearm with forearm pronation/supination sharing and clamped wrist bend."""
    scene = bpy.context.scene
    if frame is not None:
        scene.frame_set(frame)

    arm_obj = bpy.data.objects[armature_name]
    mw = arm_obj.matrix_world
    forearm_pb = _get_pbone(arm_obj, f"{side}ForeArm", bone_prefix)
    hand_pb = _get_pbone(arm_obj, f"{side}Hand", bone_prefix)
    if forearm_pb is None or hand_pb is None:
        return
    hand_pb.rotation_mode = "QUATERNION"
    hand_pb.matrix_basis.identity()
    bpy.context.view_layer.update()

    forearm_dir = ((mw @ hand_pb.head) - (mw @ forearm_pb.head)).normalized()
    palm_axis, _ = _measure_hand_palm_axes(arm_obj, side, bone_prefix=bone_prefix)

    # Share axial pronation/supination with ForeArm so Hand doesn't twist 90 deg at the wrist
    if forearm_twist_share > 0.0:
        hand_wmat = mw @ hand_pb.matrix
        col_idx = 2 if palm_axis.endswith("Z") else 0
        axis_sign = -1.0 if palm_axis.startswith("-") else 1.0
        cur_p = hand_wmat.col[col_idx].xyz * axis_sign
        cur_p = cur_p - forearm_dir * cur_p.dot(forearm_dir)
        tgt_p = Vector(palm_normal_world)
        tgt_p = tgt_p - forearm_dir * tgt_p.dot(forearm_dir)
        if cur_p.length > 1e-5 and tgt_p.length > 1e-5:
            cur_p.normalize()
            tgt_p.normalize()
            sin_a = forearm_dir.dot(cur_p.cross(tgt_p))
            cos_a = max(-1.0, min(1.0, cur_p.dot(tgt_p)))
            twist_rad = math.atan2(sin_a, cos_a) * float(forearm_twist_share)
            if abs(twist_rad) > 1e-4:
                rot_world = Quaternion(forearm_dir, twist_rad)
                arm_rot_inv = mw.to_3x3().inverted().to_quaternion()
                rot_arm = (arm_rot_inv @ rot_world @ arm_rot_inv.inverted()).normalized()
                m_f = forearm_pb.matrix.copy()
                piv_f = m_f.translation.copy()
                forearm_pb.rotation_mode = "QUATERNION"
                forearm_pb.matrix = (
                    Matrix.Translation(piv_f)
                    @ rot_arm.to_matrix().to_4x4()
                    @ Matrix.Translation(-piv_f)
                    @ m_f
                )
                bpy.context.view_layer.update()
                if frame is not None:
                    forearm_pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)

    if hand_dir_world is None:
        tgt_dir = forearm_dir
    else:
        tgt_dir = Vector(hand_dir_world).normalized()
        ang = forearm_dir.angle(tgt_dir)
        max_rad = math.radians(max_wrist_bend_deg)
        if ang > max_rad and ang > 1e-5:
            t = max_rad / ang
            tgt_dir = forearm_dir.lerp(tgt_dir, t).normalized()

    orient_bone_two_axis_world(
        armature_name,
        hand_pb.name,
        primary_dir_world=tgt_dir,
        secondary_dir_world=palm_normal_world,
        primary_axis="Y",
        secondary_axis=palm_axis,
        frame=frame,
    )


def pose_hand_fist(
    armature_name: str,
    side: str,
    curl: float = 1.0,
    bone_prefix: str = "mixamorig:",
    frame: Optional[int] = None,
) -> None:
    """Curl fingers tightly and wrap thumb in deterministic rest-hand local space (zero frame wobble)."""
    scene = bpy.context.scene
    if frame is not None:
        scene.frame_set(frame)

    arm_obj = bpy.data.objects[armature_name]
    pb = arm_obj.pose.bones
    hand_b = _get_dbone(arm_obj, f"{side}Hand", bone_prefix)
    if hand_b is None:
        return
    # Gracefully no-op on rigs without finger bones (e.g. 19-bone HeavyOni)
    if _get_dbone(arm_obj, f"{side}HandIndex1", bone_prefix) is None:
        return

    palm_axis, flex_sign = _measure_hand_palm_axes(arm_obj, side, bone_prefix=bone_prefix)
    axis_sign = -1.0 if palm_axis.startswith("-") else 1.0
    col_idx = 2 if palm_axis.endswith("Z") else 0
    palm_rest = (hand_b.matrix_local.to_3x3().col[col_idx] * axis_sign).normalized()

    c = max(0.0, min(1.0, float(curl)))
    side_sign = 1.0 if side.lower().startswith("l") else -1.0
    adduct_deg = {"Index": -5.0, "Middle": 0.0, "Ring": 4.0, "Pinky": 7.0}

    finger_quats: dict[str, dict[int, Quaternion]] = {}
    for finger in ("Index", "Middle", "Ring", "Pinky"):
        finger_quats[finger] = {}
        for seg, deg in ((1, 95.0), (2, 108.0), (3, 82.0)):
            pbone = _get_pbone(arm_obj, f"{side}Hand{finger}{seg}", bone_prefix)
            if pbone is None:
                continue
            z_add = math.radians(side_sign * adduct_deg[finger] * c) if seg == 1 else 0.0
            q_seg = Euler((math.radians(flex_sign * c * deg), 0.0, z_add), "XYZ").to_quaternion()
            finger_quats[finger][seg] = q_seg
            pbone.rotation_mode = "QUATERNION"
            pbone.rotation_quaternion = q_seg
            if frame is not None:
                pbone.keyframe_insert(data_path="rotation_quaternion", frame=frame)

    # Anatomical 3-segment thumb opposition + wrap computed purely in rest-armature local space
    t1 = _get_pbone(arm_obj, f"{side}HandThumb1", bone_prefix)
    t2 = _get_pbone(arm_obj, f"{side}HandThumb2", bone_prefix)
    t3 = _get_pbone(arm_obj, f"{side}HandThumb3", bone_prefix)
    idx1_b = _get_dbone(arm_obj, f"{side}HandIndex1", bone_prefix)
    mid1_b = _get_dbone(arm_obj, f"{side}HandMiddle1", bone_prefix)
    idx2_b = _get_dbone(arm_obj, f"{side}HandIndex2", bone_prefix)
    mid2_b = _get_dbone(arm_obj, f"{side}HandMiddle2", bone_prefix)
    rng1_b = _get_dbone(arm_obj, f"{side}HandRing1", bone_prefix)
    rng2_b = _get_dbone(arm_obj, f"{side}HandRing2", bone_prefix)
    t1_b = _get_dbone(arm_obj, f"{side}HandThumb1", bone_prefix)
    t2_b = _get_dbone(arm_obj, f"{side}HandThumb2", bone_prefix)
    t3_b = _get_dbone(arm_obj, f"{side}HandThumb3", bone_prefix)

    if t1 and t2 and t3 and t1_b and t2_b and t3_b and idx1_b and mid1_b and idx2_b and mid2_b:
        hand_scale = (mid1_b.head_local - hand_b.head_local).length / 0.09
        if hand_scale < 0.2 or hand_scale > 5.0:
            hand_scale = 1.0

        def _posed_seg2_head(finger_name: str, b1, b2) -> tuple[Vector, Matrix]:
            m1 = b1.matrix_local.to_3x3()
            q1 = finger_quats[finger_name].get(1, Quaternion())
            r1 = m1 @ q1.to_matrix() @ m1.inverted()
            pos2 = b1.head_local + r1 @ ((b2.head_local if b2 else b1.tail_local) - b1.head_local)
            return pos2, r1

        pos_idx2_head, _ = _posed_seg2_head("Index", idx1_b, idx2_b)
        pos_mid2_head, r_mid1 = _posed_seg2_head("Middle", mid1_b, mid2_b)
        m2_mid = r_mid1 @ mid2_b.matrix_local.to_3x3()
        q_mid2 = finger_quats["Middle"].get(2, Quaternion())
        r_mid2 = m2_mid @ q_mid2.to_matrix() @ m2_mid.inverted()
        pos_mid2_tail = pos_mid2_head + (r_mid2 @ r_mid1) @ (mid2_b.tail_local - mid2_b.head_local)

        if rng1_b and rng2_b:
            pos_rng2_head, _ = _posed_seg2_head("Ring", rng1_b, rng2_b)
        else:
            pos_rng2_head = pos_mid2_tail

        ident = Quaternion((1.0, 0.0, 0.0, 0.0))
        if c <= 1e-4:
            q_t1, q_t2, q_t3 = ident, ident, ident
        else:
            t1_tgt = idx1_b.head_local.lerp(mid1_b.head_local, 0.35) + palm_rest * (0.032 * hand_scale * c)
            v1_from = (t1_b.tail_local - t1_b.head_local).normalized()
            v1_to = (t1_tgt - t1_b.head_local).normalized()
            r1 = v1_from.rotation_difference(v1_to)
            m1_q = t1_b.matrix_local.to_3x3().to_quaternion()
            q_t1 = (m1_q.inverted() @ r1 @ m1_q).normalized()

            t2_pos = t1_b.head_local + r1 @ (t2_b.head_local - t1_b.head_local)
            t2_tgt = pos_idx2_head.lerp(pos_mid2_head, 0.45) + palm_rest * (0.018 * hand_scale * c)
            v2_from = (r1 @ (t2_b.tail_local - t2_b.head_local)).normalized()
            v2_to = (t2_tgt - t2_pos).normalized()
            r2 = v2_from.rotation_difference(v2_to)
            m2_inh = (r1 @ t2_b.matrix_local.to_3x3().to_quaternion()).normalized()
            q_t2 = (m2_inh.inverted() @ r2 @ m2_inh).normalized()

            r21 = (r2 @ r1).normalized()
            t3_pos = t2_pos + r21 @ (t3_b.head_local - t2_b.head_local)
            t3_end = pos_rng2_head if (rng1_b and rng2_b) else pos_mid2_tail
            t3_tgt = pos_mid2_head.lerp(t3_end, 0.30) + palm_rest * (0.012 * hand_scale * c)
            v3_from = (r21 @ (t3_b.tail_local - t3_b.head_local)).normalized()
            v3_to = (t3_tgt - t3_pos).normalized()
            r3 = v3_from.rotation_difference(v3_to)
            m3_inh = (r21 @ t3_b.matrix_local.to_3x3().to_quaternion()).normalized()
            q_t3 = (m3_inh.inverted() @ r3 @ m3_inh).normalized()

            if c < 0.25:
                blend = c / 0.25
                q_t1 = ident.slerp(q_t1, blend).normalized()
                q_t2 = ident.slerp(q_t2, blend).normalized()
                q_t3 = ident.slerp(q_t3, blend).normalized()

        for tb, q_val in ((t1, q_t1), (t2, q_t2), (t3, q_t3)):
            tb.rotation_mode = "QUATERNION"
            tb.rotation_quaternion = q_val
            if frame is not None:
                tb.keyframe_insert(data_path="rotation_quaternion", frame=frame)

    bpy.context.view_layer.update()


def sample_ballistic_arc(
    frame_start: int,
    frame_end: int,
    start_loc: Iterable[float],
    end_loc: Iterable[float],
    apex_z: float,
    fps: float = 30.0,
) -> dict[int, Vector]:
    """Generate a Newtonian free-flight CoM trajectory (constant horizontal speed + gravity parabola)."""
    f0, f1 = int(frame_start), int(frame_end)
    if f1 <= f0:
        raise ValueError(f"frame_end ({f1}) must be > frame_start ({f0}).")
    p0 = Vector(start_loc)
    p1 = Vector(end_loc)
    T = (f1 - f0) / float(fps)
    dz0 = max(1e-4, float(apex_z) - p0.z)
    dz1 = max(1e-4, float(apex_z) - p1.z)
    g_eff = ((math.sqrt(2.0 * dz0) + math.sqrt(2.0 * dz1)) / T) ** 2
    vz0 = math.sqrt(2.0 * g_eff * dz0)

    out: dict[int, Vector] = {}
    for f in range(f0, f1 + 1):
        u = (f - f0) / float(f1 - f0)
        t = u * T
        xy = p0.lerp(p1, u)
        z = p0.z + vz0 * t - 0.5 * g_eff * t * t
        out[f] = Vector((xy.x, xy.y, z))
    return out


def _slerp_dir(v0: Vector, v1: Vector, t: float) -> Vector:
    """Spherical linear interpolation between two unit direction vectors."""
    a = v0.normalized()
    b = v1.normalized()
    ang = a.angle(b)
    if ang < 1e-5:
        return a
    axis = a.cross(b)
    if axis.length < 1e-5:
        return a.lerp(b, t).normalized()
    return (Quaternion(axis.normalized(), ang * float(t)) @ a).normalized()


def pose_foot_ground_or_air(
    armature_name: str,
    side: str,
    mode: str,
    forward_dir_world: Iterable[float],
    shin_follow: float = 0.82,
    max_ankle_dorsi_deg: float = 92.0,
    heel_lift_deg: float = 20.0,
    dorsiflex_blend: float = 0.0,
    bone_prefix: str = "mixamorig:",
    frame: Optional[int] = None,
) -> None:
    """Orient Foot and ToeBase anatomically for 'flat', 'ball', 'pointed', or 'preland'."""
    scene = bpy.context.scene
    if frame is not None:
        scene.frame_set(frame)

    arm_obj = bpy.data.objects[armature_name]
    mw = arm_obj.matrix_world
    leg_pb = _get_pbone(arm_obj, f"{side}Leg", bone_prefix)
    foot_pb = _get_pbone(arm_obj, f"{side}Foot", bone_prefix)
    toe_pb = _get_pbone(arm_obj, f"{side}ToeBase", bone_prefix)
    rest_foot_bone = _get_dbone(arm_obj, f"{side}Foot", bone_prefix)
    if leg_pb is None or foot_pb is None or rest_foot_bone is None:
        return
    bpy.context.view_layer.update()

    # Read rig's rest Foot pitch so this generalizes across different character models
    rest_vec = (rest_foot_bone.tail_local - rest_foot_bone.head_local).normalized()
    rest_pitch_rad = math.asin(max(-1.0, min(1.0, rest_vec.z)))

    mode_l = mode.strip().lower()
    shin_dir = ((mw @ foot_pb.head) - (mw @ leg_pb.head)).normalized()
    fwd = Vector(forward_dir_world)
    fwd_xy = Vector((fwd.x, fwd.y, 0.0))
    if fwd_xy.length < 1e-6:
        fwd_xy = Vector((0.0, -1.0, 0.0))
    fwd_xy.normalize()

    if mode_l == "thrust":
        plane_normal = (-shin_dir).normalized()
        plane_fwd = fwd - plane_normal * fwd.dot(plane_normal)
        if plane_fwd.length < 1e-5:
            fallback = Vector((0.0, 0.0, 1.0)) if abs(plane_normal.z) < 0.9 else Vector((1.0, 0.0, 0.0))
            plane_fwd = fallback - plane_normal * fallback.dot(plane_normal)
        plane_fwd.normalize()
    else:
        plane_normal = Vector((0.0, 0.0, 1.0))
        plane_fwd = fwd_xy

    # Align Leg's axial twist around shin_dir so Leg's lateral X axis matches the foot's hinge plane
    # (prevents 110 deg ankle twist from two-bone IK without knee-pole roll alignment).
    desired_lat = plane_fwd.cross(plane_normal).normalized()
    leg_x = (mw @ leg_pb.matrix).col[0].xyz
    leg_xp = leg_x - shin_dir * leg_x.dot(shin_dir)
    lat_p = desired_lat - shin_dir * desired_lat.dot(shin_dir)
    if leg_xp.length > 1e-5 and lat_p.length > 1e-5:
        leg_xp.normalize()
        lat_p.normalize()
        sin_a = shin_dir.dot(leg_xp.cross(lat_p))
        cos_a = max(-1.0, min(1.0, leg_xp.dot(lat_p)))
        twist_rad = math.atan2(sin_a, cos_a)
        if abs(twist_rad) > 1e-4:
            rot_world = Quaternion(shin_dir, twist_rad)
            arm_rot_inv = mw.to_3x3().inverted().to_quaternion()
            rot_arm = (arm_rot_inv @ rot_world @ arm_rot_inv.inverted()).normalized()
            m_l = leg_pb.matrix.copy()
            piv_l = m_l.translation.copy()
            leg_pb.rotation_mode = "QUATERNION"
            leg_pb.matrix = (
                Matrix.Translation(piv_l)
                @ rot_arm.to_matrix().to_4x4()
                @ Matrix.Translation(-piv_l)
                @ m_l
            )
            bpy.context.view_layer.update()
            if frame is not None:
                leg_pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)

    if mode_l == "flat":
        foot_dir = (
            fwd_xy * math.cos(rest_pitch_rad)
            + Vector((0.0, 0.0, math.sin(rest_pitch_rad)))
        ).normalized()
        orient_bone_two_axis_world(
            armature_name, foot_pb.name,
            primary_dir_world=foot_dir,
            secondary_dir_world=Vector((0.0, 0.0, 1.0)),
            primary_axis="Y", secondary_axis="Z", frame=frame,
        )
        if toe_pb is not None:
            orient_bone_two_axis_world(
                armature_name, toe_pb.name,
                primary_dir_world=fwd_xy,
                secondary_dir_world=Vector((0.0, 0.0, 1.0)),
                primary_axis="Y", secondary_axis="Z", frame=frame,
            )
    elif mode_l == "ball":
        # Heel lifted by heel_lift_deg, toes flat on ground; clamp dorsiflexion vs shin (exact rotation)
        pitch = rest_pitch_rad - math.radians(float(heel_lift_deg))
        foot_dir = (
            fwd_xy * math.cos(pitch)
            + Vector((0.0, 0.0, math.sin(pitch)))
        ).normalized()
        ang = shin_dir.angle(foot_dir)
        max_rad = math.radians(min(max_ankle_dorsi_deg, 88.0))
        if ang > max_rad and ang > 1e-5:
            axis = shin_dir.cross(foot_dir)
            if axis.length > 1e-5:
                foot_dir = (Quaternion(axis.normalized(), max_rad) @ shin_dir).normalized()
        orient_bone_two_axis_world(
            armature_name, foot_pb.name,
            primary_dir_world=foot_dir,
            secondary_dir_world=Vector((0.0, 0.0, 1.0)),
            primary_axis="Y", secondary_axis="Z", frame=frame,
        )
        if toe_pb is not None:
            orient_bone_two_axis_world(
                armature_name, toe_pb.name,
                primary_dir_world=fwd_xy,
                secondary_dir_world=Vector((0.0, 0.0, 1.0)),
                primary_axis="Y", secondary_axis="Z", frame=frame,
            )
    elif mode_l in ("pointed", "preland"):
        if shin_dir.z > -0.15:
            pointed_dir = shin_dir
        else:
            down_fwd = Vector((fwd_xy.x * 0.25, fwd_xy.y * 0.25, -1.0)).normalized()
            pointed_dir = (shin_dir * shin_follow + down_fwd * (1.0 - shin_follow)).normalized()
        sec_pointed = desired_lat.cross(pointed_dir)
        if sec_pointed.length < 1e-5:
            sec_pointed = fwd_xy
        else:
            sec_pointed.normalize()
        b = max(0.0, min(1.0, float(dorsiflex_blend))) if mode_l == "preland" else 0.0
        if b > 1e-4:
            ready_pitch = rest_pitch_rad - math.radians(15.0)
            ready_foot = (
                fwd_xy * math.cos(ready_pitch)
                + Vector((0.0, 0.0, math.sin(ready_pitch)))
            ).normalized()
            foot_dir = _slerp_dir(pointed_dir, ready_foot, b)
            toe_dir = _slerp_dir(pointed_dir, fwd_xy, b)
            sec_dir = _slerp_dir(sec_pointed, Vector((0.0, 0.0, 1.0)), b)
        else:
            foot_dir = pointed_dir
            toe_dir = pointed_dir
            sec_dir = sec_pointed
        orient_bone_two_axis_world(
            armature_name, foot_pb.name,
            primary_dir_world=foot_dir,
            secondary_dir_world=sec_dir,
            primary_axis="Y", secondary_axis="Z", frame=frame,
        )
        if toe_pb is not None:
            orient_bone_two_axis_world(
                armature_name, toe_pb.name,
                primary_dir_world=toe_dir,
                secondary_dir_world=sec_dir,
                primary_axis="Y", secondary_axis="Z", frame=frame,
            )
    elif mode_l == "thrust":
        foot_dir = (
            plane_fwd * math.cos(rest_pitch_rad)
            + plane_normal * math.sin(rest_pitch_rad)
        ).normalized()
        orient_bone_two_axis_world(
            armature_name, foot_pb.name,
            primary_dir_world=foot_dir,
            secondary_dir_world=plane_normal,
            primary_axis="Y", secondary_axis="Z", frame=frame,
        )
        if toe_pb is not None:
            orient_bone_two_axis_world(
                armature_name, toe_pb.name,
                primary_dir_world=plane_fwd,
                secondary_dir_world=plane_normal,
                primary_axis="Y", secondary_axis="Z", frame=frame,
            )
    else:
        raise ValueError(f"Unknown foot mode '{mode}'; expected 'flat', 'ball', 'pointed', 'preland', or 'thrust'.")


def solve_leg_ik_with_foot(
    armature_name: str,
    side: str,
    target_world: Iterable[float],
    mode: str,
    forward_dir_world: Iterable[float],
    heel_lift_deg: float = 18.0,
    dorsiflex_blend: float = 0.0,
    shin_follow: float = 0.75,
    soft_limit: float = 0.96,
    ground_z: float = 0.0,
    bone_prefix: str = "mixamorig:",
    frame: Optional[int] = None,
) -> dict:
    """Solve leg 2-bone IK + foot/toe placement.

    For grounded modes ('flat', 'ball'), `target_world` (x, y) pins the ball of the foot
    (ToeBase.head) to `ground_z + rest_ball_z` and derives the ankle IK target backward,
    preventing floating feet and underground penetration.
    """
    scene = bpy.context.scene
    if frame is not None:
        scene.frame_set(frame)

    arm_obj = bpy.data.objects[armature_name]
    mode_l = mode.strip().lower()
    kpole = compute_anatomical_pole(armature_name, side, "leg", target_world, bone_prefix=bone_prefix)
    upleg_name = _resolve_bone_name(arm_obj, f"{side}UpLeg", bone_prefix)
    leg_name = _resolve_bone_name(arm_obj, f"{side}Leg", bone_prefix)
    foot_name = _resolve_bone_name(arm_obj, f"{side}Foot", bone_prefix)

    if mode_l in ("flat", "ball"):
        rest_foot = _get_dbone(arm_obj, f"{side}Foot", bone_prefix)
        rest_toe = _get_dbone(arm_obj, f"{side}ToeBase", bone_prefix)
        rest_vec = rest_foot.tail_local - rest_foot.head_local
        foot_len = rest_vec.length
        rest_pitch_rad = math.asin(max(-1.0, min(1.0, rest_vec.normalized().z)))
        rest_ball_z = rest_toe.head_local.z if rest_toe is not None else rest_foot.tail_local.z

        fwd = Vector(forward_dir_world)
        fwd_xy = Vector((fwd.x, fwd.y, 0.0))
        if fwd_xy.length < 1e-6:
            fwd_xy = Vector((0.0, -1.0, 0.0))
        fwd_xy.normalize()

        t_in = Vector(target_world)
        ball_pos = Vector((t_in.x, t_in.y, float(ground_z) + rest_ball_z))
        lift = 0.0 if mode_l == "flat" else float(heel_lift_deg)
        pitch = rest_pitch_rad - math.radians(lift)
        foot_dir = (
            fwd_xy * math.cos(pitch)
            + Vector((0.0, 0.0, math.sin(pitch)))
        ).normalized()
        ankle_target = ball_pos - foot_dir * foot_len

        res = aim_bone_chain_two_bone(
            armature_name, upleg_name, leg_name,
            foot_name, ankle_target, kpole,
            frame=frame, soft_limit=soft_limit,
        )

        # If shin-to-foot angle exceeds 88 deg in ball mode, clamp lift & re-solve ankle so ball stays pinned
        if mode_l == "ball":
            mw = arm_obj.matrix_world
            leg_pb = arm_obj.pose.bones[leg_name]
            foot_pb = arm_obj.pose.bones[foot_name]
            shin_dir = ((mw @ foot_pb.head) - (mw @ leg_pb.head)).normalized()
            ang = shin_dir.angle(foot_dir)
            max_rad = math.radians(88.0)
            if ang > max_rad and ang > 1e-5:
                axis = shin_dir.cross(foot_dir)
                if axis.length > 1e-5:
                    foot_dir = (Quaternion(axis.normalized(), max_rad) @ shin_dir).normalized()
                    ankle_target = ball_pos - foot_dir * foot_len
                    res = aim_bone_chain_two_bone(
                        armature_name, upleg_name, leg_name,
                        foot_name, ankle_target, kpole,
                        frame=frame, soft_limit=soft_limit,
                    )

        actual_pitch_deg = math.degrees(math.asin(max(-1.0, min(1.0, foot_dir.z))))
        effective_lift = max(0.0, math.degrees(rest_pitch_rad) - actual_pitch_deg)
        pose_foot_ground_or_air(
            armature_name, side, mode=mode_l, forward_dir_world=fwd_xy,
            heel_lift_deg=effective_lift, bone_prefix=bone_prefix, frame=frame,
        )
        return res

    res = aim_bone_chain_two_bone(
        armature_name, upleg_name, leg_name,
        foot_name, target_world, kpole,
        frame=frame, soft_limit=soft_limit,
    )
    pose_foot_ground_or_air(
        armature_name, side, mode=mode_l, forward_dir_world=forward_dir_world,
        shin_follow=shin_follow, dorsiflex_blend=dorsiflex_blend,
        bone_prefix=bone_prefix, frame=frame,
    )
    return res


def bake_grounded_leg_contacts(
    armature_name: str,
    contacts: Iterable[dict],
    ground_z: float = 0.0,
    bone_prefix: str = "mixamorig:",
) -> None:
    """Bake per-frame ball-pinned leg IK over grounded intervals to prevent sliding & penetration."""
    for c in contacts:
        side = c["side"]
        f0 = int(c["frame_start"])
        f1 = int(c["frame_end"])
        ball_xy = c["ball_xy"]
        fwd = c["forward_dir"]
        l0 = float(c.get("heel_lift_start", 0.0))
        l1 = float(c.get("heel_lift_end", 0.0))
        soft_lim = float(c.get("soft_limit", 0.985))

        for f in range(f0, f1 + 1):
            u = 0.0 if f1 == f0 else (f - f0) / float(f1 - f0)
            lift = l0 + (l1 - l0) * u
            mode = "ball" if lift > 0.5 else "flat"
            solve_leg_ik_with_foot(
                armature_name, side, target_world=(ball_xy[0], ball_xy[1], ground_z),
                mode=mode, forward_dir_world=fwd, heel_lift_deg=lift,
                soft_limit=soft_lim, ground_z=ground_z, bone_prefix=bone_prefix, frame=f,
            )


def fix_quaternion_continuity(action: bpy.types.Action) -> int:
    """Align consecutive quaternion keyframes to the same hemisphere (Blender 5.2+ compatible)."""
    fcurves = []
    if hasattr(action, "layers") and action.layers:
        for layer in action.layers:
            for strip in layer.strips:
                for cbag in strip.channelbags:
                    fcurves.extend(cbag.fcurves)
    elif hasattr(action, "fcurves"):
        fcurves = list(action.fcurves)

    quat_groups: dict[str, dict[int, object]] = {}
    for fc in fcurves:
        if fc.data_path.endswith("rotation_quaternion"):
            quat_groups.setdefault(fc.data_path, {})[fc.array_index] = fc

    flipped = 0
    for idx_map in quat_groups.values():
        if len(idx_map) != 4:
            continue
        frames = sorted({kp.co[0] for fc in idx_map.values() for kp in fc.keyframe_points})
        prev_q = None
        for f in frames:
            q = Quaternion([idx_map[i].evaluate(f) for i in range(4)])
            if prev_q is not None and q.dot(prev_q) < 0.0:
                q = -q
                flipped += 1
                for i in range(4):
                    for kp in idx_map[i].keyframe_points:
                        if abs(kp.co[0] - f) < 1e-4:
                            kp.co[1] = q[i]
                            kp.handle_left[1] = q[i]
                            kp.handle_right[1] = q[i]
            prev_q = q
    return flipped


MOTION_PROFILES: dict[str, dict[str, object]] = {
    "upright": {
        "max_wrist_bend_deg": 65.0,
        "max_wrist_twist_deg": 42.0,
        "min_limb_bend_deg": 6.0,
        "max_elbow_deg": 145.0,
        "max_knee_deg": 142.0,
        "max_clavicle_deg": 32.0,
        "max_consecutive_locked_frames": 0,
        "check_elbow_above_shoulder": True,
        "min_finger_palm_dot": -0.35,
        "min_finger2_palm_dot": -0.25,
        "max_finger_snap_deg": 68.0,
        "ankle_deg_range": (5.0, 102.0),
        "max_ankle_twist_deg": 45.0,
        "max_angular_vel_deg_per_frame": 42.0,
        "max_limb_vel_deg": 72.0,
        "check_ground_penetration": True,
    },
    "locomotion": {
        "max_wrist_bend_deg": 92.0,
        "max_wrist_twist_deg": 85.0,
        "min_limb_bend_deg": 6.0,
        "max_elbow_deg": 145.0,
        "max_knee_deg": 142.0,
        "max_clavicle_deg": 68.0,
        "max_consecutive_locked_frames": 2,
        "check_elbow_above_shoulder": True,
        "min_finger_palm_dot": -0.35,
        "min_finger2_palm_dot": -0.25,
        "max_finger_snap_deg": 72.0,
        "ankle_deg_range": (5.0, 135.0),
        "max_ankle_twist_deg": 52.0,
        "max_angular_vel_deg_per_frame": 48.0,
        "max_limb_vel_deg": 75.0,
        "check_ground_penetration": True,
    },
    "weight_bearing": {
        "max_wrist_bend_deg": 108.0,
        "max_wrist_twist_deg": 88.0,
        "min_limb_bend_deg": 5.0,
        "max_elbow_deg": 152.0,
        "max_knee_deg": 156.0,
        "max_clavicle_deg": 68.0,
        "max_consecutive_locked_frames": 2,
        "check_elbow_above_shoulder": False,
        "min_finger_palm_dot": -0.55,
        "min_finger2_palm_dot": -0.45,
        "max_finger_snap_deg": 75.0,
        "ankle_deg_range": (5.0, 115.0),
        "max_ankle_twist_deg": 52.0,
        "max_angular_vel_deg_per_frame": 48.0,
        "max_limb_vel_deg": 75.0,
        "check_ground_penetration": True,
    },
    "prone": {
        "max_wrist_bend_deg": 112.0,
        "max_wrist_twist_deg": 88.0,
        "min_limb_bend_deg": 4.0,
        "max_elbow_deg": 152.0,
        "max_knee_deg": 156.0,
        "max_clavicle_deg": 68.0,
        "max_consecutive_locked_frames": 4,
        "check_elbow_above_shoulder": False,
        "min_finger_palm_dot": -0.75,
        "min_finger2_palm_dot": -0.70,
        "max_finger_snap_deg": 75.0,
        "ankle_deg_range": (5.0, 125.0),
        "max_ankle_twist_deg": 55.0,
        "max_angular_vel_deg_per_frame": 50.0,
        "max_limb_vel_deg": 75.0,
        "check_ground_penetration": False,
    },
}


def audit_pose_anatomy(
    armature_name: str,
    frames: Iterable[int],
    grounded_feet: Optional[dict[int, Iterable[str]]] = None,
    ground_z: float = 0.0,
    max_angular_vel_deg_per_frame: Optional[float] = None,
    bone_prefix: str = "mixamorig:",
    profile: str = "upright",
    profile_overrides: Optional[dict] = None,
) -> dict:
    """Automated anatomical, ground-contact, and temporal smoothness audit."""
    if profile not in MOTION_PROFILES:
        raise ValueError(f"Unknown motion profile '{profile}'; expected one of {sorted(MOTION_PROFILES.keys())}")
    cfg = dict(MOTION_PROFILES[profile])
    if profile_overrides:
        cfg.update(profile_overrides)
    if max_angular_vel_deg_per_frame is not None:
        cfg["max_angular_vel_deg_per_frame"] = float(max_angular_vel_deg_per_frame)

    max_ang_vel = float(cfg["max_angular_vel_deg_per_frame"])
    max_limb_vel = float(cfg["max_limb_vel_deg"])
    max_wb = float(cfg["max_wrist_bend_deg"])
    max_wt = float(cfg["max_wrist_twist_deg"])
    min_lb = float(cfg["min_limb_bend_deg"])
    max_el = float(cfg["max_elbow_deg"])
    max_kn = float(cfg["max_knee_deg"])
    max_clav = float(cfg["max_clavicle_deg"])
    max_locked = int(cfg["max_consecutive_locked_frames"])
    check_el_sh = bool(cfg["check_elbow_above_shoulder"])
    min_fp_dot = float(cfg["min_finger_palm_dot"])
    min_f2_dot = float(cfg["min_finger2_palm_dot"])
    max_f_snap = float(cfg["max_finger_snap_deg"])
    ak_lo, ak_hi = (float(cfg["ankle_deg_range"][0]), float(cfg["ankle_deg_range"][1]))
    max_at = float(cfg["max_ankle_twist_deg"])
    check_gnd = bool(cfg["check_ground_penetration"])

    scene = bpy.context.scene
    arm_obj = bpy.data.objects[armature_name]
    mw = arm_obj.matrix_world
    grounded_feet = grounded_feet or {}

    warnings: list[str] = []
    per_frame: dict[int, dict] = {}
    prev_f: Optional[int] = None
    prev_dirs: dict[str, Vector] = {}
    prev_finger_local_dirs: dict[str, Vector] = {}
    prev_ball_xy: dict[str, tuple[int, Vector]] = {}
    locked_counts: dict[str, int] = {}

    snap_bones = (
        "Hips",
        "Head",
        "LeftFoot",
        "LeftToeBase",
        "RightFoot",
        "RightToeBase",
    )
    limb_snap_bones = (
        "LeftArm",
        "RightArm",
        "LeftForeArm",
        "RightForeArm",
        "LeftUpLeg",
        "RightUpLeg",
        "LeftLeg",
        "RightLeg",
    )
    prev_limb_dirs: dict[str, Vector] = {}

    for f in sorted(int(x) for x in frames):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        f_info: dict[str, object] = {}
        grounded = {s.lower() for s in grounded_feet.get(f, ())}

        hips_pb = _get_pbone(arm_obj, "Hips", bone_prefix)
        top_pb = _get_pbone(arm_obj, "Neck", bone_prefix) or _get_pbone(arm_obj, "Spine2", bone_prefix)
        if hips_pb and top_pb and ((mw @ top_pb.head) - (mw @ hips_pb.head)).length > 1e-4:
            torso_up = ((mw @ top_pb.head) - (mw @ hips_pb.head)).normalized()
        else:
            torso_up = Vector((0.0, 0.0, 1.0))

        for raw_bname in snap_bones:
            b = _get_pbone(arm_obj, raw_bname, bone_prefix)
            if not b:
                continue
            d = ((mw @ b.tail) - (mw @ b.head)).normalized()
            if prev_f is not None and f - prev_f == 1 and raw_bname in prev_dirs:
                ang_vel = round(math.degrees(d.angle(prev_dirs[raw_bname])), 1)
                if ang_vel > max_ang_vel:
                    warnings.append(
                        f"Frame {prev_f}->{f} {b.name} angular snap {ang_vel}°/f > {max_ang_vel}°/f"
                    )
            prev_dirs[raw_bname] = d

        for raw_bname in limb_snap_bones:
            b = _get_pbone(arm_obj, raw_bname, bone_prefix)
            if not b:
                continue
            d = ((mw @ b.tail) - (mw @ b.head)).normalized()
            if prev_f is not None and f - prev_f == 1 and raw_bname in prev_limb_dirs:
                ang_vel = round(math.degrees(d.angle(prev_limb_dirs[raw_bname])), 1)
                if ang_vel > max_limb_vel:
                    warnings.append(
                        f"Frame {prev_f}->{f} {b.name} limb snap {ang_vel}°/f > {max_limb_vel}°/f"
                    )
            prev_limb_dirs[raw_bname] = d

        for side in ("Left", "Right"):
            sh_pb = _get_pbone(arm_obj, f"{side}Shoulder", bone_prefix)
            if sh_pb:
                clav_deg = round(math.degrees(sh_pb.matrix_basis.to_quaternion().angle), 1)
                f_info[f"{side.lower()}_clavicle_deg"] = clav_deg
                if clav_deg > max_clav:
                    warnings.append(f"Frame {f} {side} clavicle rotation {clav_deg}° > {max_clav}°")

            ua = _get_pbone(arm_obj, f"{side}Arm", bone_prefix)
            fa = _get_pbone(arm_obj, f"{side}ForeArm", bone_prefix)
            ha = _get_pbone(arm_obj, f"{side}Hand", bone_prefix)
            if ua and fa and ha:
                sh_pos = mw @ ua.head
                el_pos = mw @ fa.head
                ha_pos = mw @ ha.head
                ua_dir = (el_pos - sh_pos).normalized()
                fa_dir = (ha_pos - el_pos).normalized()
                ha_dir = ((mw @ ha.tail) - ha_pos).normalized()

                elbow_deg = round(math.degrees(ua_dir.angle(fa_dir)), 1)
                wrist_deg = round(math.degrees(fa_dir.angle(ha_dir)), 1)
                q_swing = ha_dir.rotation_difference(fa_dir)
                fa_z = (mw @ fa.matrix).col[2].xyz
                ha_z = q_swing @ ((mw @ ha.matrix).col[2].xyz)
                fa_zp = (fa_z - fa_dir * fa_z.dot(fa_dir)).normalized()
                ha_zp = (ha_z - fa_dir * ha_z.dot(fa_dir)).normalized()
                wrist_twist_deg = round(math.degrees(fa_zp.angle(ha_zp)), 1)

                f_info[f"{side.lower()}_elbow_deg"] = elbow_deg
                f_info[f"{side.lower()}_wrist_bend_deg"] = wrist_deg
                f_info[f"{side.lower()}_wrist_twist_deg"] = wrist_twist_deg

                el_key = f"{side}_elbow"
                if elbow_deg < min_lb:
                    locked_counts[el_key] = (locked_counts.get(el_key, 0) + 1) if (prev_f is not None and f - prev_f == 1) else 1
                    if locked_counts[el_key] > max_locked:
                        warnings.append(f"Frame {f} {side} elbow locked straight ({elbow_deg}° < {min_lb}°)")
                else:
                    locked_counts[el_key] = 0

                if elbow_deg > max_el:
                    warnings.append(f"Frame {f} {side} elbow hyper-flexed ({elbow_deg}° > {max_el}°)")
                arm_len = (el_pos - sh_pos).length + (ha_pos - el_pos).length
                if arm_len > 1e-5 and (ha_pos - sh_pos).length < 0.22 * arm_len:
                    warnings.append(
                        f"Frame {f} {side} hand collapsed into shoulder "
                        f"({(ha_pos - sh_pos).length:.3f}m < 22% arm_len)"
                    )

                if wrist_deg > max_wb:
                    warnings.append(f"Frame {f} {side} wrist bend {wrist_deg}° > {max_wb}°")
                if wrist_twist_deg > max_wt:
                    warnings.append(f"Frame {f} {side} wrist twist {wrist_twist_deg}° > {max_wt}°")
                if check_el_sh:
                    ha_up = (ha_pos - sh_pos).dot(torso_up)
                    el_up = (el_pos - sh_pos).dot(torso_up)
                    if ha_up < 0.08 and el_up > max(0.0, ha_up) + 0.10:
                        warnings.append(
                            f"Frame {f} {side} elbow flipped above shoulder/hand "
                            f"(ha_up={ha_up:.2f}, el_up={el_up:.2f})"
                        )
                    if ha_up < -0.05 and el_up > 0.01:
                        warnings.append(
                            f"Frame {f} {side} elbow raised above shoulder while hand is low "
                            f"(ha_up={ha_up:.2f}, el_up={el_up:.2f})"
                        )

            palm_dots: list[float] = []
            if ha and _get_pbone(arm_obj, f"{side}HandIndex1", bone_prefix) is not None:
                palm_axis, _ = _measure_hand_palm_axes(arm_obj, side, bone_prefix=bone_prefix)
                hand_wmat = mw @ ha.matrix
                axis_sign = -1.0 if palm_axis.startswith("-") else 1.0
                col_idx = 2 if palm_axis.endswith("Z") else 0
                palm_n = (hand_wmat.col[col_idx].xyz * axis_sign).normalized()
                hand_rot_inv = hand_wmat.to_3x3().inverted()

                for finger in ("Index", "Middle", "Ring", "Pinky"):
                    f1 = _get_pbone(arm_obj, f"{side}Hand{finger}1", bone_prefix)
                    f2 = _get_pbone(arm_obj, f"{side}Hand{finger}2", bone_prefix)
                    if not f1:
                        continue
                    f1_dir = ((mw @ f1.tail) - (mw @ f1.head)).normalized()
                    p_dot = f1_dir.dot(palm_n)
                    palm_dots.append(p_dot)
                    if finger == "Index":
                        f_info[f"{side.lower()}_index_palm_dot"] = round(p_dot, 3)
                    if p_dot < min_fp_dot:
                        warnings.append(
                            f"Frame {f} {side} {finger}1 hyper-extended backward to dorsal side (palm_dot={p_dot:.2f})"
                        )
                    if f2:
                        mid_rel = (mw @ f2.tail) - (mw @ f1.head)
                        if mid_rel.length > 1e-4 and mid_rel.normalized().dot(palm_n) < min_f2_dot:
                            warnings.append(
                                f"Frame {f} {side} {finger}2 inverted onto dorsal side"
                            )
                    if finger in ("Index", "Middle"):
                        f_key = f"{side}{finger}1"
                        local_dir = (hand_rot_inv @ f1_dir).normalized()
                        if prev_f is not None and f - prev_f == 1 and f_key in prev_finger_local_dirs:
                            f_vel = round(math.degrees(local_dir.angle(prev_finger_local_dirs[f_key])), 1)
                            if f_vel > max_f_snap:
                                warnings.append(
                                    f"Frame {prev_f}->{f} {side} {finger}1 local finger snap {f_vel}°/f > {max_f_snap}°/f"
                                )
                        prev_finger_local_dirs[f_key] = local_dir

            t3 = _get_pbone(arm_obj, f"{side}HandThumb3", bone_prefix)
            mid2 = _get_pbone(arm_obj, f"{side}HandMiddle2", bone_prefix)
            if t3 and mid2:
                thumb_gap = round(((mw @ t3.tail) - (mw @ mid2.head)).length, 4)
                f_info[f"{side.lower()}_thumb_gap_m"] = thumb_gap
                is_curled_fist = len(palm_dots) > 0 and (sum(palm_dots) / len(palm_dots)) > 0.55
                if is_curled_fist and thumb_gap > 0.085:
                    warnings.append(f"Frame {f} {side} thumb gap {thumb_gap}m > 0.085m")

            upleg = _get_pbone(arm_obj, f"{side}UpLeg", bone_prefix)
            leg = _get_pbone(arm_obj, f"{side}Leg", bone_prefix)
            foot = _get_pbone(arm_obj, f"{side}Foot", bone_prefix)
            toe = _get_pbone(arm_obj, f"{side}ToeBase", bone_prefix)
            if upleg and leg and foot:
                ankle_pos = mw @ foot.head
                ball_pos = (mw @ toe.head) if toe else (mw @ foot.tail)
                toe_end = (mw @ toe.tail) if toe else (mw @ foot.tail)
                ul_dir = ((mw @ leg.head) - (mw @ upleg.head)).normalized()
                leg_dir = (ankle_pos - (mw @ leg.head)).normalized()
                foot_dir = ((mw @ foot.tail) - ankle_pos).normalized()
                toe_dir = ((toe_end - ball_pos).normalized()) if toe else foot_dir
                knee_deg = round(math.degrees(ul_dir.angle(leg_dir)), 1)
                ankle_deg = round(math.degrees(leg_dir.angle(foot_dir)), 1)
                lg_x = (mw @ leg.matrix).col[0].xyz
                ft_x = (mw @ foot.matrix).col[0].xyz
                lg_xp = (lg_x - leg_dir * lg_x.dot(leg_dir)).normalized()
                ft_xp = (ft_x - leg_dir * ft_x.dot(leg_dir)).normalized()
                ankle_twist_deg = round(math.degrees(lg_xp.angle(ft_xp)), 1)

                f_info[f"{side.lower()}_knee_deg"] = knee_deg
                f_info[f"{side.lower()}_ankle_deg"] = ankle_deg
                f_info[f"{side.lower()}_ankle_twist_deg"] = ankle_twist_deg
                f_info[f"{side.lower()}_ball_z"] = round(ball_pos.z, 4)
                f_info[f"{side.lower()}_toe_dir_z"] = round(toe_dir.z, 3)

                kn_key = f"{side}_knee"
                if knee_deg < min_lb:
                    locked_counts[kn_key] = (locked_counts.get(kn_key, 0) + 1) if (prev_f is not None and f - prev_f == 1) else 1
                    if locked_counts[kn_key] > max_locked:
                        warnings.append(f"Frame {f} {side} knee locked straight ({knee_deg}° < {min_lb}°)")
                else:
                    locked_counts[kn_key] = 0

                if knee_deg > max_kn:
                    warnings.append(f"Frame {f} {side} knee hyper-flexed ({knee_deg}° > {max_kn}°)")

                if ankle_deg > ak_hi or ankle_deg < ak_lo:
                    warnings.append(f"Frame {f} {side} ankle angle {ankle_deg}° out of [{ak_lo}°, {ak_hi}°]")
                if ankle_twist_deg > max_at:
                    warnings.append(f"Frame {f} {side} ankle twist {ankle_twist_deg}° > {max_at}°")

                # Ground penetration check on every frame when enabled
                if check_gnd and (
                    ankle_pos.z < ground_z - 0.005
                    or ball_pos.z < ground_z - 0.005
                    or toe_end.z < ground_z - 0.008
                ):
                    warnings.append(
                        f"Frame {f} {side} foot penetrated ground "
                        f"(ankle_z={ankle_pos.z:.3f}, ball_z={ball_pos.z:.3f}, toe_z={toe_end.z:.3f})"
                    )

                if side.lower() in grounded:
                    if toe_dir.z > 0.10:
                        warnings.append(f"Frame {f} {side} grounded toe tilted up (dir.z={toe_dir.z:.3f})")
                    if ball_pos.z > ground_z + 0.030:
                        warnings.append(f"Frame {f} {side} grounded ball floating (ball_z={ball_pos.z:.3f}m)")
                    bxy = Vector((ball_pos.x, ball_pos.y, 0.0))
                    if side in prev_ball_xy and prev_ball_xy[side][0] == f - 1:
                        slip = (bxy - prev_ball_xy[side][1]).length
                        if slip > 0.015:
                            warnings.append(f"Frame {f} {side} grounded foot slid {slip:.3f}m > 0.015m")
                    prev_ball_xy[side] = (f, bxy)

        per_frame[f] = f_info
        prev_f = f

    return {
        "passed": len(warnings) == 0,
        "warning_count": len(warnings),
        "warnings": warnings,
        "frames": per_frame,
    }


def audit_mesh_deformation(
    armature_name: str,
    frames: Iterable[int],
    constant_hands: bool = False,
    max_edge_elongation_m: float = 0.26,
    max_hand_local_jump_m: float = 0.045,
    max_constant_hand_drift_m: float = 0.015,
    check_hand_torso_clipping: bool = True,
    bone_prefix: str = "mixamorig:",
) -> dict:
    """Audit evaluated skin deformation across all frames for rubber-stretching, tears, and torso clipping."""
    scene = bpy.context.scene
    arm_obj = bpy.data.objects[armature_name]
    amw = arm_obj.matrix_world

    meshes = [
        o for o in bpy.data.objects
        if o.type == "MESH"
        and not o.name.startswith("Shadow_")
        and any(m.type == "ARMATURE" and m.object == arm_obj for m in o.modifiers)
    ]

    mins, maxs = _armature_world_bounds(arm_obj)
    rig_h = max(0.8, float(maxs.z - mins.z))
    scale_f = max(1.0, rig_h / 1.75)

    mesh_specs = []
    for mo in meshes:
        n_v = len(mo.data.vertices)
        n_e = len(mo.data.edges)
        if n_v == 0 or n_e == 0:
            continue
        rc = np.empty(n_v * 3, dtype=np.float32)
        mo.data.vertices.foreach_get("co", rc)
        mw_mat = np.array(mo.matrix_world, dtype=np.float32)
        rest_w = rc.reshape(-1, 3) @ mw_mat[:3, :3].T + mw_mat[:3, 3]
        edges = np.empty(n_e * 2, dtype=np.int32)
        mo.data.edges.foreach_get("vertices", edges)
        edges = edges.reshape(-1, 2)
        l0 = np.linalg.norm(rest_w[edges[:, 0]] - rest_w[edges[:, 1]], axis=1)

        vg_names = {g.index: g.name for g in mo.vertex_groups}
        hand_vids: dict[str, list[int]] = {"Left": [], "Right": []}
        for vid, v in enumerate(mo.data.vertices):
            best_g, best_w = "", 0.0
            for g in v.groups:
                if g.weight > best_w:
                    best_w, best_g = g.weight, vg_names.get(g.group, "")
            if best_w >= 0.4 and best_g:
                if "LeftHand" in best_g:
                    hand_vids["Left"].append(vid)
                elif "RightHand" in best_g:
                    hand_vids["Right"].append(vid)

        rest_spans: dict[str, float] = {}
        for side in ("Left", "Right"):
            vids = hand_vids[side]
            hdb = _get_dbone(arm_obj, f"{side}Hand", bone_prefix)
            if vids and hdb is not None:
                hw = np.array(amw @ hdb.head_local, dtype=np.float32)
                rest_spans[side] = float(np.percentile(np.linalg.norm(rest_w[vids] - hw, axis=1), 95))

        mesh_specs.append({
            "obj": mo,
            "mw_mat": mw_mat,
            "edges": edges,
            "l0": l0,
            "hand_vids": {k: np.array(v, dtype=np.int32) for k, v in hand_vids.items() if v},
            "rest_spans": rest_spans,
        })

    warnings: list[str] = []
    prev_local_v: dict[tuple[str, str], np.ndarray] = {}
    first_local_v: dict[tuple[str, str], np.ndarray] = {}
    prev_f: Optional[int] = None
    global_max_dl = 0.0
    global_max_jump = 0.0
    global_max_drift = 0.0

    hips_pb = _get_pbone(arm_obj, "Hips", bone_prefix)
    chest_pb = _get_pbone(arm_obj, "Spine2", bone_prefix) or _get_pbone(arm_obj, "Chest", bone_prefix)
    head_pb = _get_pbone(arm_obj, "Head", bone_prefix)
    l_arm_pb = _get_pbone(arm_obj, "LeftArm", bone_prefix)
    r_arm_pb = _get_pbone(arm_obj, "RightArm", bone_prefix)
    l_arm_db = _get_dbone(arm_obj, "LeftArm", bone_prefix)
    r_arm_db = _get_dbone(arm_obj, "RightArm", bone_prefix)
    if l_arm_db and r_arm_db:
        rest_sh_w = max(0.20, ((amw @ l_arm_db.head_local) - (amw @ r_arm_db.head_local)).length)
    else:
        rest_sh_w = 0.36

    for f in sorted(int(x) for x in frames):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        deps = bpy.context.evaluated_depsgraph_get()

        for spec in mesh_specs:
            mo = spec["obj"]
            mw_mat = spec["mw_mat"]
            edges = spec["edges"]
            l0 = spec["l0"]

            eo = mo.evaluated_get(deps)
            em = eo.to_mesh()
            try:
                co = np.empty(len(em.vertices) * 3, dtype=np.float32)
                em.vertices.foreach_get("co", co)
                co = co.reshape(-1, 3) @ mw_mat[:3, :3].T + mw_mat[:3, 3]
            finally:
                eo.to_mesh_clear()

            cur_l = np.linalg.norm(co[edges[:, 0]] - co[edges[:, 1]], axis=1)
            dl = cur_l - l0
            max_dl = float(dl.max())
            global_max_dl = max(global_max_dl, max_dl)
            ratio = cur_l / np.maximum(l0, 1e-4)
            bad = (dl > max_edge_elongation_m * scale_f) & (ratio > 3.5)
            if np.any(bad):
                idx = int(np.argmax(dl * bad))
                warnings.append(
                    f"Frame {f} {mo.name} severe mesh edge tear (+{float(dl[idx]):.3f}m, {float(ratio[idx]):.1f}x)"
                )

            for side, vids in spec["hand_vids"].items():
                hpb = _get_pbone(arm_obj, f"{side}Hand", bone_prefix)
                if hpb is None:
                    continue
                h_wmat = amw @ hpb.matrix
                h_inv = np.array(h_wmat.inverted(), dtype=np.float32)
                local_v = co[vids] @ h_inv[:3, :3].T + h_inv[:3, 3]

                key = (mo.name, side)
                if prev_f is not None and f - prev_f == 1 and key in prev_local_v:
                    jump = float(np.linalg.norm(local_v - prev_local_v[key], axis=1).max())
                    global_max_jump = max(global_max_jump, jump)
                    if jump > max_hand_local_jump_m * scale_f:
                        warnings.append(
                            f"Frame {prev_f}->{f} {mo.name} {side}Hand rubber vertex jump "
                            f"{jump:.4f}m > {max_hand_local_jump_m * scale_f:.4f}m"
                        )
                prev_local_v[key] = local_v

                if key not in first_local_v:
                    first_local_v[key] = local_v
                elif constant_hands:
                    drift = float(np.linalg.norm(local_v - first_local_v[key], axis=1).max())
                    global_max_drift = max(global_max_drift, drift)
                    if drift > max_constant_hand_drift_m * scale_f:
                        warnings.append(
                            f"Frame {f} {mo.name} {side}Hand constant-fist mesh drift "
                            f"{drift:.4f}m > {max_constant_hand_drift_m * scale_f:.4f}m"
                        )

                rest_sp = spec["rest_spans"].get(side, 0.0)
                if rest_sp > 1e-4:
                    hw = np.array(amw @ hpb.head, dtype=np.float32)
                    span_p95 = float(np.percentile(np.linalg.norm(co[vids] - hw, axis=1), 95))
                    sp_ratio = span_p95 / rest_sp
                    if sp_ratio < 0.45 or sp_ratio > 1.15:
                        warnings.append(
                            f"Frame {f} {mo.name} {side}Hand span ratio {sp_ratio:.2f} out of [0.45, 1.15]"
                        )

        if check_hand_torso_clipping and hips_pb and chest_pb and l_arm_pb and r_arm_pb:
            p0 = amw @ hips_pb.head
            p1 = amw @ chest_pb.tail
            spine_vec = p1 - p0
            spine_len = spine_vec.length
            if spine_len > 1e-4:
                up_ax = spine_vec.normalized()
                sh_vec = (amw @ l_arm_pb.head) - (amw @ r_arm_pb.head)
                left_ax = (sh_vec - up_ax * sh_vec.dot(up_ax)).normalized()
                fwd_ax = left_ax.cross(up_ax).normalized()
                rx = 0.34 * rest_sh_w
                ry = 0.24 * rest_sh_w
                head_center = ((amw @ head_pb.head).lerp(amw @ head_pb.tail, 0.45)) if head_pb else None
                head_r = 0.24 * rest_sh_w
                for side in ("Left", "Right"):
                    for bname in (f"{side}Hand", f"{side}HandMiddle1"):
                        hpb = _get_pbone(arm_obj, bname, bone_prefix)
                        if hpb is None:
                            continue
                        pt = amw @ hpb.head
                        rel = pt - p0
                        t = rel.dot(up_ax) / spine_len
                        if 0.08 <= t <= 0.96:
                            dx = rel.dot(left_ax)
                            dy = rel.dot(fwd_ax)
                            ell = (dx / rx) ** 2 + (dy / ry) ** 2
                            if ell < 1.0:
                                warnings.append(
                                    f"Frame {f} {side} hand clipped inside torso core (ellipse={ell:.2f} < 1.0)"
                                )
                        if head_center is not None and (pt - head_center).length < head_r:
                            warnings.append(
                                f"Frame {f} {side} hand clipped into head/face "
                                f"(dist={(pt - head_center).length:.3f}m < {head_r:.3f}m)"
                            )

        prev_f = f

    return {
        "passed": len(warnings) == 0,
        "warning_count": len(warnings),
        "warnings": warnings,
        "max_edge_elongation_m": round(global_max_dl, 4),
        "max_hand_local_jump_m": round(global_max_jump, 4),
        "max_hand_drift_m": round(global_max_drift, 4),
    }


def audit_rendered_image(
    image_path: str,
    check_edge_clipping: bool = True,
    min_foreground_ratio: float = 0.015,
    max_foreground_ratio: float = 0.88,
    bg_tolerance: float = 0.035,
) -> dict:
    """Pixel-level render gate catching blank frames, flat renders, and border-clipped silhouettes."""
    img = bpy.data.images.load(image_path, check_existing=False)
    try:
        w, h = img.size[0], img.size[1]
        if w < 16 or h < 16:
            return {"passed": False, "warnings": [f"{image_path}: degenerate size {w}x{h}"]}
        arr = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        arr = arr.reshape((h, w, 4))  # Blender row 0 is bottom, row h-1 is top
    finally:
        bpy.data.images.remove(img)

    top_corners = np.concatenate([arr[h - 4 : h, 0:4, :], arr[h - 4 : h, w - 4 : w, :]], axis=1)
    if float(top_corners[:, :, 3].mean()) < 0.05:
        fg = arr[:, :, 3] > 0.10
    else:
        bg_rgb = top_corners[:, :, :3].mean(axis=(0, 1))
        fg = np.max(np.abs(arr[:, :, :3] - bg_rgb), axis=2) > bg_tolerance

    # Ignore bottom 22% floor slab for full-body blankness/clipping checks
    y_floor = int(h * 0.22) if check_edge_clipping else 0
    fg_roi = fg[y_floor:h, :]
    fg_ratio = float(fg_roi.mean())
    rgb_std = float(arr[:, :, :3].std())

    warnings: list[str] = []
    if fg_ratio < min_foreground_ratio:
        warnings.append(f"{os.path.basename(image_path)}: blank/empty render (fg_ratio={fg_ratio:.4f})")
    if fg_ratio > max_foreground_ratio:
        warnings.append(f"{os.path.basename(image_path)}: subject fills frame / camera inside mesh (fg_ratio={fg_ratio:.4f})")
    if rgb_std < 0.010:
        warnings.append(f"{os.path.basename(image_path)}: flat unshaded render (std={rgb_std:.4f})")

    if check_edge_clipping:
        top_clip = float(fg[h - 2 : h, :].mean())
        y_side = int(h * 0.65)
        left_clip = float(fg[y_side:h, 0:2].mean())
        right_clip = float(fg[y_side:h, w - 2 : w].mean())
        if top_clip > 0.01 or left_clip > 0.01 or right_clip > 0.01:
            warnings.append(
                f"{os.path.basename(image_path)}: silhouette clipped at frame border "
                f"(top={top_clip:.3f}, left={left_clip:.3f}, right={right_clip:.3f})"
            )

    return {
        "passed": len(warnings) == 0,
        "fg_ratio": round(fg_ratio, 4),
        "rgb_std": round(rgb_std, 4),
        "warnings": warnings,
    }


def _stitch_image_grid_blender(
    cell_paths_2d: list[list[str]],
    output_path: str,
    pad: int = 4,
    bg_rgba: tuple[float, float, float, float] = (0.92, 0.93, 0.94, 1.0),
) -> str:
    """Composite a 2D list of PNG paths into a contact-sheet PNG using pure Blender+numpy."""
    n_rows = len(cell_paths_2d)
    n_cols = max((len(r) for r in cell_paths_2d), default=0)
    if n_rows == 0 or n_cols == 0:
        raise ValueError("cell_paths_2d must be non-empty")

    first = bpy.data.images.load(cell_paths_2d[0][0], check_existing=False)
    cw, ch = first.size[0], first.size[1]
    bpy.data.images.remove(first)

    out_w = n_cols * cw + (n_cols + 1) * pad
    out_h = n_rows * ch + (n_rows + 1) * pad
    canvas = np.empty((out_h, out_w, 4), dtype=np.float32)
    canvas[:, :] = np.array(bg_rgba, dtype=np.float32)

    for r_idx, row in enumerate(cell_paths_2d):
        # Grid row 0 is top of image -> high Y in Blender bottom-up pixels
        y0 = out_h - (r_idx + 1) * (ch + pad)
        for c_idx, path in enumerate(row):
            x0 = pad + c_idx * (cw + pad)
            im = bpy.data.images.load(path, check_existing=False)
            try:
                buf = np.empty(cw * ch * 4, dtype=np.float32)
                im.pixels.foreach_get(buf)
                canvas[y0 : y0 + ch, x0 : x0 + cw, :] = buf.reshape((ch, cw, 4))
            finally:
                bpy.data.images.remove(im)

    os.makedirs(os.path.dirname(os.path.abspath(output_path)), exist_ok=True)
    out_img = bpy.data.images.new("_GridSheet", width=out_w, height=out_h, alpha=True)
    try:
        out_img.pixels.foreach_set(canvas.ravel())
        out_img.filepath_raw = output_path
        out_img.file_format = "PNG"
        out_img.save()
    finally:
        bpy.data.images.remove(out_img)
    return output_path


def render_diagnostic_suite(
    output_dir: str,
    key_frames: Iterable[int],
    armature_name: Optional[str] = None,
    include_midpoints: bool = True,
    include_macro_hands_feet: bool = True,
    bone_prefix: str = "mixamorig:",
    cell_resolution: tuple[int, int] = (400, 400),
    macro_resolution: tuple[int, int] = (256, 256),
) -> dict:
    """Render bilateral multi-view + macro hands/feet sheets with automatic pixel-level gate."""
    os.makedirs(output_dir, exist_ok=True)
    cells_dir = os.path.join(output_dir, "_cells")
    os.makedirs(cells_dir, exist_ok=True)
    arm_obj = find_armature(armature_name=armature_name)
    scene = bpy.context.scene
    mw = arm_obj.matrix_world

    sorted_keys = sorted({int(k) for k in key_frames})
    sampled = list(sorted_keys)
    if include_midpoints and len(sorted_keys) >= 2:
        mids = []
        for a, b in zip(sorted_keys, sorted_keys[1:]):
            if b - a >= 2:
                mids.append((a + b) // 2)
        sampled = sorted(set(sampled + mids))

    prev_state = {
        "camera": scene.camera,
        "engine": scene.render.engine,
        "res_x": scene.render.resolution_x,
        "res_y": scene.render.resolution_y,
        "file_format": scene.render.image_settings.file_format,
        "filepath": scene.render.filepath,
        "frame": scene.frame_current,
        "world": scene.world,
    }
    temp_world = None
    created_cam_objs: list[bpy.types.Object] = []
    warnings: list[str] = []

    try:
        scene.render.engine = _pick_render_engine()
        if scene.render.engine == "BLENDER_WORKBENCH":
            sh = scene.display.shading
            sh.light = "STUDIO"
            sh.color_type = "SINGLE"
            sh.single_color = (0.74, 0.74, 0.76)
        if scene.world is None:
            temp_world = bpy.data.worlds.new("_DiagWorld")
            temp_world.color = (0.86, 0.87, 0.89)
            scene.world = temp_world
        scene.render.image_settings.file_format = "PNG"

        cam_data = bpy.data.cameras.new("_DiagCam")
        cam_data.type = "ORTHO"
        cam_obj = bpy.data.objects.new("_DiagCam", cam_data)
        scene.collection.objects.link(cam_obj)
        created_cam_objs.append(cam_obj)
        scene.camera = cam_obj

        # 1. Bilateral 4-row full-body diagnostic sheet
        full_views = [
            ("front", Vector((0.0, -1.0, 0.06)).normalized()),
            ("right_side", Vector((-1.0, 0.0, 0.05)).normalized()),
            ("left_side", Vector((1.0, 0.0, 0.05)).normalized()),
            ("three_quarter", Vector((-0.68, -0.68, 0.24)).normalized()),
        ]
        scene.render.resolution_x = int(cell_resolution[0])
        scene.render.resolution_y = int(cell_resolution[1])

        full_grid: list[list[str]] = [[] for _ in full_views]
        for f in sampled:
            scene.frame_set(f)
            bpy.context.view_layer.update()
            mins, maxs = _armature_world_bounds(arm_obj)
            center = (mins + maxs) * 0.5
            span = max(float(maxs.x - mins.x), float(maxs.y - mins.y), float(maxs.z - mins.z), 1.2)
            cam_data.ortho_scale = span * 1.42
            dist = span * 2.8

            for r_i, (tag, vdir) in enumerate(full_views):
                cam_obj.location = center + vdir * dist
                cam_obj.rotation_euler = (center - cam_obj.location).normalized().to_track_quat("-Z", "Y").to_euler()
                cpath = os.path.join(cells_dir, f"full_{tag}_f{f:03d}.png")
                scene.render.filepath = cpath
                bpy.ops.render.render(write_still=True)
                full_grid[r_i].append(cpath)
                px = audit_rendered_image(cpath, check_edge_clipping=True)
                warnings.extend(px["warnings"])

        mv_sheet = _stitch_image_grid_blender(full_grid, os.path.join(output_dir, "multiview_sheet.png"))

        # 2. Macro hands + feet contact sheet
        macro_sheet = None
        if include_macro_hands_feet:
            scene.render.resolution_x = int(macro_resolution[0])
            scene.render.resolution_y = int(macro_resolution[1])
            macro_grid: list[list[str]] = [[], [], []]
            r_hand = _get_pbone(arm_obj, "RightHand", bone_prefix)
            l_hand = _get_pbone(arm_obj, "LeftHand", bone_prefix)
            l_foot = _get_pbone(arm_obj, "LeftFoot", bone_prefix)
            r_foot = _get_pbone(arm_obj, "RightFoot", bone_prefix)

            for f in sampled:
                scene.frame_set(f)
                bpy.context.view_layer.update()
                if r_hand and l_hand and l_foot and r_foot:
                    targets = [
                        ("r_hand", mw @ r_hand.head, Vector((-1.1, -0.7, 0.35)), 0.48),
                        ("l_hand", mw @ l_hand.head, Vector((1.1, -0.7, 0.35)), 0.48),
                        (
                            "feet",
                            ((mw @ l_foot.head) + (mw @ r_foot.head)) * 0.5,
                            Vector((-2.2, -0.5, 0.35)),
                            max(0.75, ((mw @ l_foot.head) - (mw @ r_foot.head)).length * 1.55),
                        ),
                    ]
                    for r_i, (tag, tgt, off, oscale) in enumerate(targets):
                        cam_data.ortho_scale = oscale
                        cam_obj.location = tgt + off
                        cam_obj.rotation_euler = (tgt - cam_obj.location).normalized().to_track_quat("-Z", "Y").to_euler()
                        mpath = os.path.join(cells_dir, f"macro_{tag}_f{f:03d}.png")
                        scene.render.filepath = mpath
                        bpy.ops.render.render(write_still=True)
                        macro_grid[r_i].append(mpath)
                        px = audit_rendered_image(mpath, check_edge_clipping=False, max_foreground_ratio=1.0)
                        warnings.extend(px["warnings"])
            if macro_grid[0]:
                macro_sheet = _stitch_image_grid_blender(
                    macro_grid, os.path.join(output_dir, "macro_hands_feet_sheet.png")
                )
    finally:
        scene.frame_set(prev_state["frame"])
        scene.camera = prev_state["camera"]
        scene.render.engine = prev_state["engine"]
        scene.render.resolution_x = prev_state["res_x"]
        scene.render.resolution_y = prev_state["res_y"]
        scene.render.image_settings.file_format = prev_state["file_format"]
        scene.render.filepath = prev_state["filepath"]
        scene.world = prev_state["world"]
        if temp_world is not None and temp_world.users == 0:
            bpy.data.worlds.remove(temp_world)
        for cam_obj in created_cam_objs:
            cam_data = cam_obj.data
            bpy.data.objects.remove(cam_obj, do_unlink=True)
            if cam_data and cam_data.users == 0:
                bpy.data.cameras.remove(cam_data)

    return {
        "passed": len(warnings) == 0,
        "warning_count": len(warnings),
        "warnings": warnings,
        "sampled_frames": sampled,
        "multiview_sheet": mv_sheet,
        "macro_hands_feet_sheet": macro_sheet,
    }


def audit_loop_closure(
    armature_name: str,
    frame_start: int,
    frame_end: int,
    max_rot_drift_deg: float = 3.5,
    max_hips_drift_m: float = 0.015,
    bone_prefix: str = "mixamorig:",
) -> dict:
    """Verify start/end frames match cleanly without accumulated IK/clavicle drift."""
    scene = bpy.context.scene
    arm_obj = bpy.data.objects[armature_name]
    mw = arm_obj.matrix_world
    warnings: list[str] = []

    scene.frame_set(int(frame_start))
    bpy.context.view_layer.update()
    start_quats = {pb.name: pb.matrix_basis.to_quaternion().copy() for pb in arm_obj.pose.bones}
    hips_pb = _get_pbone(arm_obj, "Hips", bone_prefix)
    start_hips = (mw @ hips_pb.head).copy() if hips_pb else None

    scene.frame_set(int(frame_end))
    bpy.context.view_layer.update()
    max_deg = 0.0
    for pb in arm_obj.pose.bones:
        q0 = start_quats.get(pb.name)
        if q0 is None:
            continue
        q1 = pb.matrix_basis.to_quaternion()
        deg = round(math.degrees(q0.rotation_difference(q1).angle), 2)
        if deg > 180.0:
            deg = round(360.0 - deg, 2)
        max_deg = max(max_deg, deg)
        if deg > max_rot_drift_deg:
            warnings.append(
                f"Loop closure {pb.name} drift {deg}° > {max_rot_drift_deg}° (f{frame_start} vs f{frame_end})"
            )
    hips_drift = 0.0
    if start_hips is not None and hips_pb is not None:
        hips_drift = round(((mw @ hips_pb.head) - start_hips).length, 4)
        if hips_drift > max_hips_drift_m:
            warnings.append(
                f"Loop closure Hips drift {hips_drift}m > {max_hips_drift_m}m (f{frame_start} vs f{frame_end})"
            )

    return {
        "passed": len(warnings) == 0,
        "warning_count": len(warnings),
        "warnings": warnings,
        "max_rot_drift_deg": max_deg,
        "hips_drift_m": hips_drift,
    }


def run_animation_quality_gate(
    armature_name: str,
    frame_start: int,
    frame_end: int,
    output_dir: str,
    key_frames: Optional[Iterable[int]] = None,
    grounded_feet: Optional[dict[int, Iterable[str]]] = None,
    constant_hands: bool = False,
    ground_z: float = 0.0,
    bone_prefix: str = "mixamorig:",
    profile: str = "upright",
    profile_overrides: Optional[dict] = None,
    check_loop_closure: bool = False,
    raise_on_fail: bool = True,
) -> dict:
    """Run all automated guardrails: full-frame anatomy, evaluated-mesh deformation, loop closure, and bilateral render gate."""
    all_frames = list(range(int(frame_start), int(frame_end) + 1))
    anatomy = audit_pose_anatomy(
        armature_name, all_frames, grounded_feet=grounded_feet, ground_z=ground_z,
        bone_prefix=bone_prefix, profile=profile, profile_overrides=profile_overrides,
    )
    mesh = audit_mesh_deformation(
        armature_name, all_frames, constant_hands=constant_hands, bone_prefix=bone_prefix
    )
    loop = (
        audit_loop_closure(armature_name, frame_start, frame_end, bone_prefix=bone_prefix)
        if check_loop_closure else None
    )
    keys = list(key_frames) if key_frames is not None else [int(frame_start), (int(frame_start) + int(frame_end)) // 2, int(frame_end)]
    renders = render_diagnostic_suite(
        output_dir, keys, armature_name=armature_name, include_midpoints=True,
        include_macro_hands_feet=True, bone_prefix=bone_prefix,
    )

    all_warnings = (
        list(anatomy["warnings"])
        + list(mesh["warnings"])
        + (list(loop["warnings"]) if loop else [])
        + list(renders["warnings"])
    )
    passed = len(all_warnings) == 0
    report = {
        "passed": passed,
        "warning_count": len(all_warnings),
        "warnings": all_warnings,
        "anatomy": {k: v for k, v in anatomy.items() if k != "frames"},
        "mesh": mesh,
        "loop_closure": loop,
        "renders": renders,
    }
    report_path = os.path.join(output_dir, "quality_gate_report.json")
    os.makedirs(output_dir, exist_ok=True)
    with open(report_path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2, ensure_ascii=False)
    report["report_path"] = report_path

    if raise_on_fail and not passed:
        raise RuntimeError(f"Animation quality gate failed ({len(all_warnings)} warnings): {all_warnings[:8]}")
    return report
