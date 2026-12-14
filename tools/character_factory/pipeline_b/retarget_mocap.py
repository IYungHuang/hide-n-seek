"""Route 1: Rest-Pose-Compensated Mocap Retargeting + Grounding + BVH Anti-Clipping.

Supports Mixamo FBX, Rokoko FBX/BVH, CMU BVH, Unity Humanoid, UE5 Mannequin, and
canonical_humanoid_v1 sources, targeting any ``canonical_humanoid_v1`` Blender rig.
"""

from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path
from typing import Any, Dict, Iterable, List, Optional, Sequence, Tuple

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tools.character_factory.core import bone_map as bm

# Case-insensitive fallback aliases for Rokoko, CMU BVH, and generic mocap rigs.
EXTRA_SOURCE_ALIASES: Dict[str, Tuple[str, ...]] = {
    "Pelvis": ("hip", "hips", "pelvis", "root_hips", "mixamorig:hips"),
    "Spine_01": ("spine", "spine_01", "abdomen", "lowerback"),
    "Spine_02": ("spine1", "spine_02", "chest", "torso"),
    "Spine_03": ("spine2", "spine_03", "upperchest", "upper_chest", "chest2"),
    "Neck_01": ("neck", "neck_01", "neck1"),
    "Head": ("head",),
    "Clavicle_L": ("leftshoulder", "leftcollar", "clavicle_l", "l_shoulder", "lcollar"),
    "Clavicle_R": ("rightshoulder", "rightcollar", "clavicle_r", "r_shoulder", "rcollar"),
    "UpperArm_L": ("leftarm", "leftupperarm", "upperarm_l", "l_upperarm", "lshldr", "leftshoulder_arm"),
    "UpperArm_R": ("rightarm", "rightupperarm", "upperarm_r", "r_upperarm", "rshldr", "rightshoulder_arm"),
    "LowerArm_L": ("leftforearm", "leftlowerarm", "lowerarm_l", "l_forearm", "lforearm"),
    "LowerArm_R": ("rightforearm", "rightlowerarm", "lowerarm_r", "r_forearm", "rforearm"),
    "Hand_L": ("lefthand", "hand_l", "l_hand", "lhand"),
    "Hand_R": ("righthand", "hand_r", "r_hand", "rhand"),
    "Thigh_L": ("leftupleg", "leftupperleg", "leftthigh", "thigh_l", "l_thigh", "lthigh"),
    "Thigh_R": ("rightupleg", "rightupperleg", "rightthigh", "thigh_r", "r_thigh", "rthigh"),
    "Calf_L": ("leftleg", "leftlowerleg", "leftshin", "leftcalf", "calf_l", "l_shin", "lshin"),
    "Calf_R": ("rightleg", "rightlowerleg", "rightshin", "rightcalf", "calf_r", "r_shin", "rshin"),
    "Foot_L": ("leftfoot", "foot_l", "l_foot", "lfoot"),
    "Foot_R": ("rightfoot", "foot_r", "r_foot", "rfoot"),
    "Toe_L": ("lefttoebase", "lefttoe", "lefttoes", "toe_l", "l_toe", "ltoe"),
    "Toe_R": ("righttoebase", "righttoe", "righttoes", "toe_r", "r_toe", "rtoe"),
}

POSTURE_PRESETS: Dict[str, Dict[str, Dict[str, float]]] = {
    "neutral": {},
    "hunched_stalker": {
        "Spine_01": {"pitch_deg": 3.0},
        "Spine_02": {"pitch_deg": 4.0},
        "Spine_03": {"pitch_deg": 3.0},
        "Neck_01": {"pitch_deg": 5.0},
        "Head": {"pitch_deg": 6.0},
        "UpperArm_L": {"abduct_deg": 10.0},
        "UpperArm_R": {"abduct_deg": 10.0},
    },
    "heavy_wide": {
        "UpperArm_L": {"abduct_deg": 14.0},
        "UpperArm_R": {"abduct_deg": 14.0},
    },
}


def detect_source_convention(bone_names: Sequence[str]) -> str:
    """Detect source armature naming convention from bone names."""
    bset = set(bone_names)
    if "Pelvis" in bset and "Thigh_L" in bset and "UpperArm_L" in bset:
        return "canonical"
    if any(n.startswith("mixamorig") for n in bset) or ("Hips" in bset and "LeftUpLeg" in bset and "LeftArm" in bset):
        return "mixamo"
    if "pelvis" in bset and "thigh_l" in bset and "upperarm_l" in bset:
        return "ue5"
    if "Hips" in bset and "LeftUpperLeg" in bset and "LeftUpperArm" in bset:
        return "unity"
    return "generic_bvh"


def resolve_source_bone_map(
    source_bone_names: Sequence[str],
    target_bone_names: Sequence[str],
    finger_tier: str = "none",
) -> Dict[str, str]:
    """Resolve ``{canonical_target_bone: actual_source_bone}`` across conventions."""
    src_list = list(source_bone_names)
    src_lower = {bm.strip_mixamo_prefix(n).lower(): n for n in src_list}
    src_exact_stripped = {bm.strip_mixamo_prefix(n): n for n in src_list}
    tgt_set = set(target_bone_names)
    canonical_order = [n for n in bm.bone_names(finger_tier) if n in tgt_set]

    mapping: Dict[str, str] = {}
    for canon in canonical_order:
        if canon in src_exact_stripped:
            mapping[canon] = src_exact_stripped[canon]
            continue
        matched = None
        for conv in ("mixamo", "unity", "ue5"):
            tname = bm.to_target(canon, conv)
            if tname and tname in src_exact_stripped:
                matched = src_exact_stripped[tname]
                break
        if matched:
            mapping[canon] = matched
            continue
        for alias in EXTRA_SOURCE_ALIASES.get(canon, ()):
            if alias.lower() in src_lower:
                mapping[canon] = src_lower[alias.lower()]
                break
    return mapping


def _norm_rot3(mat):
    return mat.to_3x3().normalized()


def _world_abduct_rot3(side: str, deg: float):
    from mathutils import Matrix

    rad = math.radians(deg)
    angle = -rad if side == "L" else rad
    return Matrix.Rotation(angle, 3, "Y")


def _world_pitch_rot3(deg: float):
    from mathutils import Matrix

    return Matrix.Rotation(math.radians(deg), 3, "X")


def _world_outward_3d_rot3(arm_obj, pb, side: str, deg: float):
    from mathutils import Matrix, Vector

    out_dir = Vector((1.0, 0.0, 0.0)) if side == "L" else Vector((-1.0, 0.0, 0.0))
    d_arm = ((arm_obj.matrix_world @ pb.tail) - (arm_obj.matrix_world @ pb.head))
    if d_arm.length < 1e-6:
        return Matrix.Identity(3)
    d_arm.normalize()
    axis = d_arm.cross(out_dir)
    if axis.length < 0.05:
        return Matrix.Identity(3)
    axis.normalize()
    return Matrix.Rotation(math.radians(deg), 3, axis)


def _find_armature_and_body(bpy, exclude_names: Iterable[str] = ()):
    ex = set(exclude_names)
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE" and o.name not in ex]
    if not arms:
        raise RuntimeError("No target ARMATURE found in scene")
    arm = arms[0]
    meshes = [
        o for o in bpy.data.objects
        if o.type == "MESH" and any(m.type == "ARMATURE" and m.object == arm for m in o.modifiers)
    ]
    body = max(meshes, key=lambda o: len(o.data.vertices)) if meshes else None
    return arm, body


def _import_mocap_source(bpy, source_path: Path):
    before_objs = set(bpy.data.objects.keys())
    ext = source_path.suffix.lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=str(source_path))
    elif ext == ".bvh":
        bpy.ops.import_anim.bvh(filepath=str(source_path))
    else:
        raise ValueError(f"Unsupported mocap format {ext!r}; expected .fbx or .bvh")
    new_objs = [bpy.data.objects[k] for k in bpy.data.objects.keys() if k not in before_objs]
    src_arms = [o for o in new_objs if o.type == "ARMATURE"]
    if not src_arms:
        raise RuntimeError(f"Imported {source_path} contained no ARMATURE")
    return src_arms[0], new_objs


def _bone_world_dir(arm_obj, bone) -> Any:
    h = arm_obj.matrix_world @ bone.head_local
    t = arm_obj.matrix_world @ bone.tail_local
    d = t - h
    return d.normalized() if d.length > 1e-6 else None


def _compute_facing_yaw_rot3(src_arm, tgt_arm, bone_mapping: Dict[str, str]):
    from mathutils import Matrix, Vector

    def _fwd(arm, l_name, r_name):
        if l_name in arm.data.bones and r_name in arm.data.bones:
            hl = arm.matrix_world @ arm.data.bones[l_name].head_local
            hr = arm.matrix_world @ arm.data.bones[r_name].head_local
            lr = Vector((hl.x - hr.x, hl.y - hr.y, 0.0))
            if lr.length > 1e-5:
                # Left->Right cross +Z gives forward (-Y when Left=+X, Right=-X)
                fwd = lr.cross(Vector((0.0, 0.0, 1.0)))
                if fwd.length > 1e-5:
                    return fwd.normalized()
        return Vector((0.0, -1.0, 0.0))

    src_fwd = _fwd(src_arm, bone_mapping.get("Thigh_L", ""), bone_mapping.get("Thigh_R", ""))
    tgt_fwd = _fwd(tgt_arm, "Thigh_L", "Thigh_R")
    angle = src_fwd.xy.angle_signed(tgt_fwd.xy)
    return Matrix.Rotation(angle, 3, "Z")


def _estimate_leg_length(arm, thigh_name: str, foot_name: str) -> float:
    if thigh_name in arm.data.bones and foot_name in arm.data.bones:
        ht = arm.matrix_world @ arm.data.bones[thigh_name].head_local
        hf = arm.matrix_world @ arm.data.bones[foot_name].head_local
        dist = float((ht - hf).length)
        if dist > 1e-4:
            return dist
    return 0.85


def _apply_windowed_abduction(
    arm_obj,
    bone_name: str,
    center_frames: Iterable[int],
    deg: float,
    frame_start: int,
    frame_end: int,
    radius: int = 4,
    mode: str = "abduct",
) -> None:
    import bpy

    pb = arm_obj.pose.bones.get(bone_name)
    if pb is None:
        return
    side = "L" if bone_name.endswith("_L") else "R"
    weights: Dict[int, float] = {}
    for cf in center_frames:
        for df in range(-radius, radius + 1):
            f = cf + df
            if frame_start <= f <= frame_end:
                w = 0.5 * (1.0 + math.cos(math.pi * df / (radius + 1)))
                weights[f] = max(weights.get(f, 0.0), w)
    if not weights:
        return

    scene = bpy.context.scene
    for f, w in sorted(weights.items()):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        cur_world_rot = _norm_rot3(arm_obj.matrix_world @ pb.matrix)
        rot_delta = (
            _world_outward_3d_rot3(arm_obj, pb, side, deg * w)
            if mode == "outward_3d"
            else _world_abduct_rot3(side, deg * w)
        )
        new_world_rot = rot_delta @ cur_world_rot
        _set_pose_bone_world_rot(arm_obj, pb, new_world_rot)
        pb.keyframe_insert(data_path="rotation_quaternion", frame=f)


def _set_pose_bone_world_rot(arm_obj, pb, target_world_rot3) -> None:
    b = pb.bone
    arm_rot3 = _norm_rot3(arm_obj.matrix_world)
    if pb.parent is not None:
        parent_world_rot3 = _norm_rot3(arm_obj.matrix_world @ pb.parent.matrix)
        rest_local_rot3 = _norm_rot3(b.parent.matrix_local.inverted() @ b.matrix_local)
        base_world_rot3 = parent_world_rot3 @ rest_local_rot3
    else:
        base_world_rot3 = arm_rot3 @ _norm_rot3(b.matrix_local)
    basis_rot3 = base_world_rot3.inverted() @ target_world_rot3
    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = basis_rot3.to_quaternion()


def retarget_mocap_to_canonical(
    target_blend: str | Path,
    source_mocap: str | Path,
    out_blend: str | Path,
    out_fbx: Optional[str | Path] = None,
    action_name: str = "Retargeted_Action",
    finger_tier: str = "none",
    in_place: bool = True,
    posture_preset: str = "neutral",
    auto_clear_clipping: bool = True,
    ground_z: float = 0.0,
    report_json: Optional[str | Path] = None,
) -> Dict[str, Any]:
    """Retarget a source FBX/BVH mocap onto a canonical_humanoid_v1 Blender rig."""
    import bpy
    from mathutils import Vector
    from tools.blender import anim_pipeline_lib as apl
    from tools.character_factory.pipeline_b.audit_clipping import audit_scene_clipping

    if posture_preset not in POSTURE_PRESETS:
        raise ValueError(f"Unknown posture_preset {posture_preset!r}; expected {list(POSTURE_PRESETS)}")

    bpy.ops.wm.open_mainfile(filepath=str(target_blend))
    tgt_arm, tgt_body = _find_armature_and_body(bpy)
    src_arm, imported_objs = _import_mocap_source(bpy, Path(source_mocap))

    src_bones = [b.name for b in src_arm.data.bones]
    tgt_bones = [b.name for b in tgt_arm.data.bones]
    convention = detect_source_convention(src_bones)
    bone_mapping = resolve_source_bone_map(src_bones, tgt_bones, finger_tier=finger_tier)
    if "Pelvis" not in bone_mapping:
        raise RuntimeError(f"Could not map Pelvis from source bones: {src_bones[:15]}")

    src_act = src_arm.animation_data.action if src_arm.animation_data else None
    if src_act is not None:
        f_start = int(round(src_act.frame_range[0]))
        f_end = int(round(src_act.frame_range[1]))
    else:
        f_start = int(bpy.context.scene.frame_start)
        f_end = int(bpy.context.scene.frame_end)
    if f_end <= f_start:
        f_end = f_start + 1

    r_yaw = _compute_facing_yaw_rot3(src_arm, tgt_arm, bone_mapping)
    src_leg = _estimate_leg_length(src_arm, bone_mapping.get("Thigh_L", ""), bone_mapping.get("Foot_L", ""))
    tgt_leg = _estimate_leg_length(tgt_arm, "Thigh_L", "Foot_L")
    leg_ratio = tgt_leg / max(src_leg, 1e-4)

    # Precompute rest orientations and rest-pose A-to-T compensation quaternions
    skip_q_align = {"Foot_L", "Foot_R", "Toe_L", "Toe_R"}
    rest_src_rot: Dict[str, Any] = {}
    rest_tgt_rot: Dict[str, Any] = {}
    q_t_to_s: Dict[str, Any] = {}

    for tgt_name, src_name in bone_mapping.items():
        sb = src_arm.data.bones[src_name]
        tb = tgt_arm.data.bones[tgt_name]
        r0_s = r_yaw @ _norm_rot3(src_arm.matrix_world @ sb.matrix_local)
        r0_t = _norm_rot3(tgt_arm.matrix_world @ tb.matrix_local)
        rest_src_rot[tgt_name] = r0_s
        rest_tgt_rot[tgt_name] = r0_t

        if tgt_name in skip_q_align:
            q_t_to_s[tgt_name] = None
        else:
            d0_s = _bone_world_dir(src_arm, sb)
            d0_t = _bone_world_dir(tgt_arm, tb)
            if d0_s is not None and d0_t is not None:
                d0_s_aligned = (r_yaw @ d0_s).normalized()
                q_t_to_s[tgt_name] = d0_t.rotation_difference(d0_s_aligned).to_matrix()
            else:
                q_t_to_s[tgt_name] = None

    src_pelvis_name = bone_mapping["Pelvis"]
    src_pelvis_rest_w = src_arm.matrix_world @ src_arm.data.bones[src_pelvis_name].head_local

    # Sample source pelvis world positions across frames for optional in-place drift removal
    scene = bpy.context.scene
    scene.frame_start = f_start
    scene.frame_end = f_end
    pelvis_deltas: Dict[int, Vector] = {}
    for f in range(f_start, f_end + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        sp_w = src_arm.matrix_world @ src_arm.pose.bones[src_pelvis_name].head
        pelvis_deltas[f] = (r_yaw @ (sp_w - src_pelvis_rest_w)) * leg_ratio

    if in_place and f_end > f_start:
        d0 = pelvis_deltas[f_start]
        d1 = pelvis_deltas[f_end]
        drift_xy = Vector((d1.x - d0.x, d1.y - d0.y, 0.0))
        span = float(f_end - f_start)
        for f in range(f_start, f_end + 1):
            t = (f - f_start) / span
            pelvis_deltas[f] = pelvis_deltas[f] - drift_xy * t - Vector((d0.x, d0.y, 0.0))

    # Prepare clean action on target armature
    if tgt_arm.animation_data is None:
        tgt_arm.animation_data_create()
    new_act = bpy.data.actions.new(name=action_name)
    apl.bind_action_compat(tgt_arm, new_act)
    for pb in tgt_arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)

    preset_cfg = POSTURE_PRESETS[posture_preset]
    ordered_targets = [c for c in bm.bone_names(finger_tier) if c in bone_mapping]
    pelvis_rest_local_mat = tgt_arm.data.bones["Pelvis"].matrix_local
    pelvis_parent_inv = tgt_arm.data.bones["Pelvis"].parent.matrix_local.inverted() if tgt_arm.data.bones["Pelvis"].parent else None
    arm_world_inv3 = _norm_rot3(tgt_arm.matrix_world).inverted()

    for f in range(f_start, f_end + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()

        # Pelvis translation
        pb_pelvis = tgt_arm.pose.bones["Pelvis"]
        dp_arm = arm_world_inv3 @ pelvis_deltas[f]
        if pelvis_parent_inv is not None:
            local_rest_rot3 = _norm_rot3(pelvis_parent_inv @ pelvis_rest_local_mat)
        else:
            local_rest_rot3 = _norm_rot3(pelvis_rest_local_mat)
        pb_pelvis.location = local_rest_rot3.inverted() @ dp_arm
        pb_pelvis.keyframe_insert(data_path="location", frame=f)

        # Hierarchy rotations (parent-before-child)
        computed_world_rot: Dict[str, Any] = {}
        for tgt_name in ordered_targets:
            src_name = bone_mapping[tgt_name]
            spb = src_arm.pose.bones[src_name]
            tpb = tgt_arm.pose.bones[tgt_name]

            rf_s = r_yaw @ _norm_rot3(src_arm.matrix_world @ spb.matrix)
            delta_r = rf_s @ rest_src_rot[tgt_name].inverted()
            q_align = q_t_to_s[tgt_name]
            base_t = (q_align @ rest_tgt_rot[tgt_name]) if q_align is not None else rest_tgt_rot[tgt_name]
            rf_t = delta_r @ base_t

            if tgt_name in preset_cfg:
                pc = preset_cfg[tgt_name]
                if "pitch_deg" in pc:
                    rf_t = _world_pitch_rot3(pc["pitch_deg"]) @ rf_t
                if "abduct_deg" in pc:
                    side = "L" if tgt_name.endswith("_L") else "R"
                    rf_t = _world_abduct_rot3(side, pc["abduct_deg"]) @ rf_t

            # Compute local basis quaternion using parent's already-computed world rotation
            tb = tpb.bone
            if tpb.parent is not None:
                p_name = tpb.parent.name
                p_world_rot = computed_world_rot.get(p_name)
                if p_world_rot is None:
                    p_world_rot = _norm_rot3(tgt_arm.matrix_world @ tb.parent.matrix_local)
                rest_local_rot3 = _norm_rot3(tb.parent.matrix_local.inverted() @ tb.matrix_local)
                base_world_rot = p_world_rot @ rest_local_rot3
            else:
                base_world_rot = _norm_rot3(tgt_arm.matrix_world) @ _norm_rot3(tb.matrix_local)

            basis_rot3 = base_world_rot.inverted() @ rf_t
            tpb.rotation_mode = "QUATERNION"
            tpb.rotation_quaternion = basis_rot3.to_quaternion()
            tpb.keyframe_insert(data_path="rotation_quaternion", frame=f)
            computed_world_rot[tgt_name] = rf_t

    # Remove temporary imported source objects cleanly
    for o in imported_objs:
        if o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)

    # Ground-Z Alignment Pass: shift Pelvis Z uniformly so lowest mesh vertex sits at ground_z
    min_mesh_z = 999.0
    if tgt_body is not None:
        deps = bpy.context.evaluated_depsgraph_get()
        for f in range(f_start, f_end + 1):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            deps.update()
            be = tgt_body.evaluated_get(deps)
            bm_eval = be.to_mesh()
            if len(bm_eval.vertices) > 0:
                fz = min((be.matrix_world @ v.co).z for v in bm_eval.vertices)
                min_mesh_z = min(min_mesh_z, fz)
            be.to_mesh_clear()

        if min_mesh_z < 900.0:
            dz_ground = ground_z - min_mesh_z
            pb_pelvis = tgt_arm.pose.bones["Pelvis"]
            if pelvis_parent_inv is not None:
                local_rest_rot3 = _norm_rot3(pelvis_parent_inv @ pelvis_rest_local_mat)
            else:
                local_rest_rot3 = _norm_rot3(pelvis_rest_local_mat)
            dp_shift = local_rest_rot3.inverted() @ (arm_world_inv3 @ Vector((0.0, 0.0, dz_ground)))
            for f in range(f_start, f_end + 1):
                scene.frame_set(f)
                bpy.context.view_layer.update()
                pb_pelvis.location = pb_pelvis.location + dp_shift
                pb_pelvis.keyframe_insert(data_path="location", frame=f)

    # Closed-Loop BVH Anti-Clipping Solver
    clipping_iterations = 0
    arm_push_deg_L = 0.0
    arm_push_deg_R = 0.0
    clip_report = audit_scene_clipping(
        body_name=tgt_body.name if tgt_body else None,
        frame_start=f_start,
        frame_end=f_end,
    )
    if auto_clear_clipping:
        while not clip_report["passed"] and clipping_iterations < 14:
            clipping_iterations += 1
            frames_arm_l = []
            frames_arm_r = []
            frames_legs = []
            for d in clip_report["details"]:
                fr = d["frame"]
                hits = d["hits"]
                if any(k.startswith("forearm_L_vs_") for k in hits):
                    frames_arm_l.append(fr)
                if any(k.startswith("forearm_R_vs_") for k in hits):
                    frames_arm_r.append(fr)
                if "leg_L_vs_leg_R" in hits:
                    frames_legs.append(fr)
            if not (frames_arm_l or frames_arm_r or frames_legs):
                break
            if frames_arm_l:
                _apply_windowed_abduction(tgt_arm, "UpperArm_L", frames_arm_l, 5.0, f_start, f_end, mode="outward_3d")
                _apply_windowed_abduction(tgt_arm, "LowerArm_L", frames_arm_l, 3.0, f_start, f_end, mode="outward_3d")
                arm_push_deg_L += 5.0
            if frames_arm_r:
                _apply_windowed_abduction(tgt_arm, "UpperArm_R", frames_arm_r, 5.0, f_start, f_end, mode="outward_3d")
                _apply_windowed_abduction(tgt_arm, "LowerArm_R", frames_arm_r, 3.0, f_start, f_end, mode="outward_3d")
                arm_push_deg_R += 5.0
            if frames_legs:
                _apply_windowed_abduction(tgt_arm, "Thigh_L", frames_legs, 2.5, f_start, f_end)
                _apply_windowed_abduction(tgt_arm, "Thigh_R", frames_legs, 2.5, f_start, f_end)
            clip_report = audit_scene_clipping(
                body_name=tgt_body.name if tgt_body else None,
                frame_start=f_start,
                frame_end=f_end,
            )

    quat_fixes = apl.fix_quaternion_continuity(new_act)

    out_blend_p = Path(out_blend)
    out_blend_p.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(out_blend_p))

    fbx_written = None
    if out_fbx is not None:
        out_fbx_p = Path(out_fbx)
        out_fbx_p.parent.mkdir(parents=True, exist_ok=True)
        for o in bpy.context.selected_objects:
            o.select_set(False)
        tgt_arm.select_set(True)
        if tgt_body is not None:
            tgt_body.select_set(True)
        bpy.context.view_layer.objects.active = tgt_arm
        bpy.ops.export_scene.fbx(
            filepath=str(out_fbx_p),
            use_selection=True,
            object_types={"ARMATURE", "MESH"},
            bake_anim=True,
            bake_anim_use_all_bones=True,
            bake_anim_simplify_factor=0.0,
            add_leaf_bones=False,
            axis_forward="-Z",
            axis_up="Y",
        )
        fbx_written = str(out_fbx_p)

    warnings: List[str] = []
    if arm_push_deg_L > 30.0:
        warnings.append(
            f"excessive_arm_push_L ({arm_push_deg_L:.1f} deg): inspect rig weights for arm-to-coat leakage"
        )
    if arm_push_deg_R > 30.0:
        warnings.append(
            f"excessive_arm_push_R ({arm_push_deg_R:.1f} deg): inspect rig weights for arm-to-coat leakage"
        )

    summary = {
        "target_blend": str(target_blend),
        "source_mocap": str(source_mocap),
        "source_convention": convention,
        "mapped_bones": len(bone_mapping),
        "frame_start": f_start,
        "frame_end": f_end,
        "in_place": in_place,
        "posture_preset": posture_preset,
        "clipping_iterations": clipping_iterations,
        "arm_push_deg_L": arm_push_deg_L,
        "arm_push_deg_R": arm_push_deg_R,
        "overlap_frames": clip_report["overlap_frames"],
        "clipping_passed": clip_report["passed"],
        "warnings": warnings,
        "quat_continuity_fixes": quat_fixes,
        "out_blend": str(out_blend_p),
        "out_fbx": fbx_written,
    }
    if report_json is not None:
        rp = Path(report_json)
        rp.parent.mkdir(parents=True, exist_ok=True)
        rp.write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")
    return summary


def main() -> int:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Retarget FBX/BVH mocap onto canonical_humanoid_v1")
    p.add_argument("--target-blend", required=True)
    p.add_argument("--source-mocap", required=True)
    p.add_argument("--out-blend", required=True)
    p.add_argument("--out-fbx", default=None)
    p.add_argument("--action-name", default="Retargeted_Action")
    p.add_argument("--finger-tier", default="none")
    p.add_argument("--in-place", action="store_true")
    p.add_argument("--posture-preset", default="neutral", choices=sorted(POSTURE_PRESETS))
    p.add_argument("--auto-clear-clipping", action="store_true")
    p.add_argument("--report-json", default=None)
    args = p.parse_args(argv)

    rep = retarget_mocap_to_canonical(
        target_blend=args.target_blend,
        source_mocap=args.source_mocap,
        out_blend=args.out_blend,
        out_fbx=args.out_fbx,
        action_name=args.action_name,
        finger_tier=args.finger_tier,
        in_place=args.in_place,
        posture_preset=args.posture_preset,
        auto_clear_clipping=args.auto_clear_clipping,
        report_json=args.report_json,
    )
    print("RETARGET_REPORT:", json.dumps(rep, ensure_ascii=False))
    return 0 if rep["clipping_passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
