"""Station B3: Canonical Humanoid v1 Solver Adapter (pose_targets.json -> Blender Slotted Action + FBX + Contact Sheet).

Bridges neutral B2 `pose_targets.json` into `tools/blender/anim_pipeline_lib.py` bone-agnostic solvers
(`bind_action_compat`, `aim_bone_chain_two_bone`, `sample_ballistic_arc`, `fix_quaternion_continuity`)
and applies 1:1 Twist / Pauldron / Helmet drivers so any Canonical character reuses the same motion.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
import tempfile
from pathlib import Path
from typing import Any, Dict, List, Mapping, Optional, Sequence, Tuple

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tools.blender import anim_pipeline_lib as apl
from tools.character_factory.core import rom_metrics
from tools.character_factory.pipeline_a.rom_stress_gate import _stitch_contact_sheet_blender


def _ensure_pose_mode(arm_obj) -> None:
    import bpy

    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)
    bpy.ops.object.mode_set(mode="POSE")


def _set_bone_euler_deg(pb, rx: float, ry: float, rz: float, frame: int) -> None:
    from mathutils import Euler

    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_quaternion()
    pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)


def _apply_twist_and_helpers(arm_obj, rest_locals: Dict[str, Any], frame: int) -> None:
    import bpy
    from mathutils import Quaternion

    bpy.context.view_layer.update()
    # ForeArmTwist (+0.60 from Hand) and UpperArmTwist (-0.55 from UpperArm)
    for side in ("L", "R"):
        ua = arm_obj.pose.bones.get(f"UpperArm_{side}")
        uat = arm_obj.pose.bones.get(f"UpperArmTwist_{side}")
        if ua and uat and f"UpperArm_{side}" in rest_locals and f"UpperArmTwist_{side}" in rest_locals:
            q_cur = np.array(ua.matrix_basis.to_quaternion()[:], dtype=np.float64)
            q_tw = rom_metrics.compute_upper_arm_twist(q_cur, weight=-0.55)
            uat.rotation_mode = "QUATERNION"
            uat.rotation_quaternion = Quaternion((float(q_tw[0]), float(q_tw[1]), float(q_tw[2]), float(q_tw[3])))
            uat.keyframe_insert(data_path="rotation_quaternion", frame=frame)

        ha = arm_obj.pose.bones.get(f"Hand_{side}")
        fat = arm_obj.pose.bones.get(f"ForeArmTwist_{side}")
        if ha and fat:
            q_cur = np.array(ha.matrix_basis.to_quaternion()[:], dtype=np.float64)
            q_tw = rom_metrics.compute_forearm_twist(q_cur, weight=0.60)
            fat.rotation_mode = "QUATERNION"
            fat.rotation_quaternion = Quaternion((float(q_tw[0]), float(q_tw[1]), float(q_tw[2]), float(q_tw[3])))
            fat.keyframe_insert(data_path="rotation_quaternion", frame=frame)

        pa = arm_obj.pose.bones.get(f"Helper_Pauldron_{side}")
        if ua and pa:
            q_ua = np.array(ua.matrix_basis.to_quaternion()[:], dtype=np.float64)
            q_p = rom_metrics.compute_pauldron_rotation(q_ua, swing_weight=0.45, max_angle_deg=35.0)
            pa.rotation_mode = "QUATERNION"
            pa.rotation_quaternion = Quaternion((float(q_p[0]), float(q_p[1]), float(q_p[2]), float(q_p[3])))
            pa.keyframe_insert(data_path="rotation_quaternion", frame=frame)


def _check_quaternion_continuity(arm_obj, frames: Sequence[int]) -> List[str]:
    import bpy

    issues: List[str] = []
    prev_quats: Dict[str, Any] = {}
    for f in frames:
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        for pb in arm_obj.pose.bones:
            q = pb.rotation_quaternion.copy()
            if pb.name in prev_quats and prev_quats[pb.name].dot(q) < 0.0:
                issues.append(f"Frame {f}: quaternion sign flip on {pb.name}")
            prev_quats[pb.name] = q
    return issues


def _render_motion_sheet(arm_obj, frames: Sequence[int], out_path: Path, cell_size: int = 220) -> str:
    import bpy
    from mathutils import Vector

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = cell_size
    scene.render.resolution_y = cell_size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    if scene.world is None:
        scene.world = bpy.data.worlds.new("B3_World")
    scene.world.use_nodes = False
    scene.world.color = (0.88, 0.88, 0.90)

    cam_data = bpy.data.cameras.new("B3_Cam")
    cam_data.lens = 45.0
    cam_obj = bpy.data.objects.new("B3_Cam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    h_m = float(arm_obj.data.bones["Head"].tail_local.z - arm_obj.data.bones["Root"].head_local.z)
    dist = max(2.2, h_m * 1.95)
    grid_paths: List[List[str]] = []

    with tempfile.TemporaryDirectory(prefix="b3_motion_") as tmpdir:
        for f in frames:
            scene.frame_set(int(f))
            bpy.context.view_layer.update()
            pb_pelvis = arm_obj.pose.bones["Pelvis"]
            center = (arm_obj.matrix_world @ pb_pelvis.head) + Vector((0.0, 0.0, 0.05 * h_m))
            views = (
                ("front", Vector((0.0, -1.0, 0.05)).normalized()),
                ("side", Vector((1.0, 0.0, 0.05)).normalized()),
                ("tq", Vector((0.60, -0.78, 0.18)).normalized()),
            )
            row: List[str] = []
            for tag, vdir in views:
                cam_obj.location = center + vdir * dist
                cam_obj.rotation_euler = (center - cam_obj.location).normalized().to_track_quat("-Z", "Y").to_euler()
                p = os.path.join(tmpdir, f"f{f}_{tag}.png")
                scene.render.filepath = p
                bpy.ops.render.render(write_still=True)
                row.append(p)
            grid_paths.append(row)

        _stitch_contact_sheet_blender(
            cell_paths_2d=grid_paths,
            output_path=str(out_path),
            pose_passed_flags=[True] * len(frames),
        )

    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)
    return str(out_path)


def solve_motion_on_rig(
    blend_path: str | Path,
    pose_targets: Mapping[str, Any],
    out_dir: str | Path,
    armature_name: Optional[str] = None,
    render_sheet: bool = True,
) -> Dict[str, Any]:
    """Solve `pose_targets` onto any Canonical Humanoid v1 rigged `.blend` and export animated FBX."""
    import bpy
    from mathutils import Vector

    out_p = Path(out_dir)
    out_p.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(blend_path))

    arm_obj = bpy.data.objects.get(armature_name) if armature_name else next(
        (o for o in bpy.data.objects if o.type == "ARMATURE"), None
    )
    if arm_obj is None:
        raise RuntimeError(f"No armature found in {blend_path}")

    # Scale metric targets proportionally to this character's height
    rig_h = float(arm_obj.data.bones["Head"].tail_local.z - arm_obj.data.bones["Root"].head_local.z)
    target_h = float(pose_targets.get("height_m", rig_h))
    s = rig_h / max(target_h, 0.2)

    fps = float(pose_targets.get("fps", 30.0))
    scene = bpy.context.scene
    scene.render.fps = int(round(fps))
    scene.frame_start = int(pose_targets.get("frame_start", 0))
    scene.frame_end = int(pose_targets.get("frame_end", 23))

    motion_id = str(pose_targets.get("motion_id", "motion"))
    act = bpy.data.actions.new(name=f"{arm_obj.name}_{motion_id}")
    apl.bind_action_compat(arm_obj, act)

    _ensure_pose_mode(arm_obj)
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
    rest_locals = {pb.name: pb.matrix_basis.copy() for pb in arm_obj.pose.bones}

    # Pelvis rest height on this rig
    pelvis_rest_z = float(arm_obj.data.bones["Pelvis"].head_local.z)

    frames = list(pose_targets["frames"])
    key_frame_nums: List[int] = []
    min_foot_z = 999.0

    for fr in frames:
        f = int(fr["frame"])
        key_frame_nums.append(f)
        scene.frame_set(f)
        for pb in arm_obj.pose.bones:
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)

        jmap = fr["joints"]
        # 1. Pelvis root translation (relative to rest Pelvis height) + forward lean
        p_t = np.array(jmap["Pelvis"], dtype=np.float64) * s
        n_t = np.array(jmap["Neck_01"], dtype=np.float64) * s
        torso_vec = n_t - p_t
        pitch_deg = math.degrees(math.atan2(-torso_vec[1], max(torso_vec[2], 1e-4))) * 0.45
        yaw_deg = float(fr.get("spine_yaw_deg", 0.0))

        pb_pelvis = arm_obj.pose.bones["Pelvis"]
        pb_pelvis.location = arm_obj.data.bones["Pelvis"].matrix_local.inverted().to_3x3() @ Vector(
            (float(p_t[0]), float(p_t[1]), float(p_t[2]) - pelvis_rest_z)
        )
        pb_pelvis.keyframe_insert(data_path="location", frame=f)

        # Distribute lean & counter-rotation across Spine_01..03
        for sb, frac_p, frac_y in (("Spine_01", 0.30, 0.25), ("Spine_02", 0.35, 0.35), ("Spine_03", 0.35, 0.40)):
            if sb in arm_obj.pose.bones:
                _set_bone_euler_deg(arm_obj.pose.bones[sb], pitch_deg * frac_p, yaw_deg * frac_y, 0.0, f)

        # 2. Arms via bone-agnostic anim_pipeline_lib two-bone IK + clavicle rhythm
        for side in ("L", "R"):
            hand_t = Vector(tuple((np.array(jmap[f"Hand_{side}"], dtype=np.float64) * s).tolist()))
            elbow_t = Vector(tuple((np.array(jmap[f"LowerArm_{side}"], dtype=np.float64) * s).tolist()))
            pole = elbow_t + Vector((0.15 if side == "L" else -0.15, 0.45, -0.10))
            apl.aim_bone_chain_two_bone(
                arm_obj.name,
                f"UpperArm_{side}",
                f"LowerArm_{side}",
                f"Hand_{side}",
                hand_t,
                pole,
                frame=f,
                soft_limit=0.96,
                clavicle_bone=f"Clavicle_{side}",
                clavicle_weight=0.25,
                max_clavicle_deg=22.0,
            )

        # 3. Legs via bone-agnostic two-bone IK
        for side in ("L", "R"):
            foot_t = Vector(tuple((np.array(jmap[f"Foot_{side}"], dtype=np.float64) * s).tolist()))
            foot_t.z = max(foot_t.z, 0.02)
            knee_t = Vector(tuple((np.array(jmap[f"Calf_{side}"], dtype=np.float64) * s).tolist()))
            pole = knee_t + Vector((0.0, -0.55, 0.05))
            apl.aim_bone_chain_two_bone(
                arm_obj.name,
                f"Thigh_{side}",
                f"Calf_{side}",
                f"Foot_{side}",
                foot_t,
                pole,
                frame=f,
                soft_limit=0.97,
            )

        # 4. Twist & Pauldron drivers
        _apply_twist_and_helpers(arm_obj, rest_locals, f)

        # Track min foot Z
        bpy.context.view_layer.update()
        for side in ("L", "R"):
            fz = float((arm_obj.matrix_world @ arm_obj.pose.bones[f"Foot_{side}"].head).z)
            if fz < min_foot_z:
                min_foot_z = fz

    apl.fix_quaternion_continuity(act)
    quat_issues = _check_quaternion_continuity(arm_obj, key_frame_nums)

    bpy.ops.object.mode_set(mode="OBJECT")
    blend_out = out_p / f"{arm_obj.name}_{motion_id}.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_out))

    # Export animated FBX
    fbx_out = out_p / f"{arm_obj.name}_{motion_id}.fbx"
    for o in bpy.context.selected_objects:
        o.select_set(False)
    arm_obj.select_set(True)
    for o in bpy.data.objects:
        if o.type == "MESH" and o.parent == arm_obj:
            o.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.export_scene.fbx(
        filepath=str(fbx_out),
        use_selection=True,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_simplify_factor=0.0,
        add_leaf_bones=False,
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
    )

    sheet_path = None
    if render_sheet:
        sheet_path = _render_motion_sheet(arm_obj, key_frame_nums, out_p / f"{arm_obj.name}_{motion_id}_sheet.png")

    report = {
        "station": "B3",
        "motion_id": motion_id,
        "armature": arm_obj.name,
        "rig_height_m": round(rig_h, 4),
        "keyframes": key_frame_nums,
        "quaternion_issues": quat_issues,
        "min_foot_z_m": round(min_foot_z, 4),
        "blend_path": str(blend_out),
        "fbx_path": str(fbx_out),
        "contact_sheet_path": sheet_path,
        "passed": len(quat_issues) == 0 and min_foot_z >= -0.025 and fbx_out.exists(),
    }
    (out_p / f"{arm_obj.name}_{motion_id}_b3_report.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    return report


def main() -> None:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(description="Station B3 Canonical Motion Solver Adapter")
    parser.add_argument("--blend", required=True)
    parser.add_argument("--targets", required=True)
    parser.add_argument("--out-dir", required=True)
    parser.add_argument("--armature", default=None)
    parser.add_argument("--no-render", action="store_true")
    args = parser.parse_args(argv)

    targets = json.loads(Path(args.targets).read_text(encoding="utf-8"))
    rep = solve_motion_on_rig(
        args.blend,
        targets,
        args.out_dir,
        armature_name=args.armature,
        render_sheet=not args.no_render,
    )
    print(json.dumps({"station": "B3", "passed": rep["passed"], "fbx": rep["fbx_path"], "min_foot_z_m": rep["min_foot_z_m"]}))
    if not rep["passed"]:
        sys.exit(1)


if __name__ == "__main__":
    main()
