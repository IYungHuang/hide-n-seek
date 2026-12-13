"""Pipeline B Signature Motion: 1957 Gaunt Miner Hunched One-Handed Sledgehammer Drag Walk.

Authors a 48-frame (1.60s @ 30fps) looping Slotted Action on `gaunt_miner_v1_A4.blend`,
exports `GauntMiner_v1_hunched_sledge_drag.fbx`, renders a textured contact sheet PNG,
and stitches a 30fps MP4 preview video via ffmpeg.

Zero project-specific / OpenCV dependencies.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Any, Dict, List

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tools.blender import anim_pipeline_lib as apl
from tools.character_factory.core import rom_metrics
from tools.character_factory.pipeline_a.rom_stress_gate import _stitch_contact_sheet_blender


def _set_euler(pb, rx: float, ry: float, rz: float, frame: int) -> None:
    from mathutils import Euler

    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_quaternion()
    pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)


def author_drag_walk(
    a4_blend: Path,
    dist_dir: Path,
    sheet_out: Path,
    mp4_out: Path,
    n_frames: int = 48,
    fps: int = 30,
) -> Dict[str, Any]:
    import bpy
    from mathutils import Euler, Vector

    bpy.ops.wm.open_mainfile(filepath=str(a4_blend))
    arm_obj = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    scene = bpy.context.scene
    scene.render.fps = fps
    scene.frame_start = 0
    scene.frame_end = n_frames - 1

    act = bpy.data.actions.new("GauntMiner_hunched_sledge_drag")
    apl.bind_action_compat(arm_obj, act)

    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")

    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)

    pelvis_rest_z = float(arm_obj.data.bones["Pelvis"].head_local.z)
    foot_l_rest = arm_obj.data.bones["Foot_L"].head_local.copy()
    foot_r_rest = arm_obj.data.bones["Foot_R"].head_local.copy()
    hand_r_rest = arm_obj.data.bones["Hand_R"].head_local.copy()
    hand_l_rest = arm_obj.data.bones["Hand_L"].head_local.copy()

    pelvis_inv = arm_obj.data.bones["Pelvis"].matrix_local.inverted().to_3x3()

    for f in range(n_frames):
        phase = 2.0 * math.pi * f / float(n_frames)
        scene.frame_set(f)
        for pb in arm_obj.pose.bones:
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)

        # 1. Pelvis: low hunched crouch (-0.09m), heavy bob, lateral weight shift
        bob_z = -0.09 + 0.022 * math.cos(2.0 * phase)
        shift_x = 0.032 * math.sin(phase)
        pb_pelvis = arm_obj.pose.bones["Pelvis"]
        pb_pelvis.location = pelvis_inv @ Vector((shift_x, -0.04, bob_z))
        pb_pelvis.keyframe_insert(data_path="location", frame=f)
        _set_euler(pb_pelvis, 8.0, 4.0 * math.sin(phase), -3.5 * math.cos(phase), f)

        # 2. Hunched Spine (+42 deg total forward pitch, slight right droop under hammer weight)
        sway_y = 3.0 * math.sin(phase)
        _set_euler(arm_obj.pose.bones["Spine_01"], 15.0, sway_y * 0.4, 2.0, f)
        _set_euler(arm_obj.pose.bones["Spine_02"], 15.0, sway_y * 0.6, 3.0, f)
        _set_euler(arm_obj.pose.bones["Spine_03"], 12.0, sway_y, 3.5, f)

        # Head peers forward from beneath the hunched shoulders & glowing headlamp
        _set_euler(arm_obj.pose.bones["Neck_01"], -15.0, -sway_y * 0.5, 0.0, f)
        _set_euler(arm_obj.pose.bones["Head"], -15.0, -sway_y * 0.5, 0.0, f)

        # 3. Right Arm: heavy downward/backward drag holding the sledgehammer
        drag_swing = 0.055 * math.sin(phase)
        hand_r_target = Vector((
            hand_r_rest.x - 0.10,
            0.24 + drag_swing,
            0.78 + 0.018 * math.cos(2.0 * phase),
        ))
        pole_r = Vector((-0.55, 0.35, 1.05))
        apl.aim_bone_chain_two_bone(
            arm_obj.name, "UpperArm_R", "LowerArm_R", "Hand_R",
            hand_r_target, pole_r, frame=f, soft_limit=0.97,
            clavicle_bone="Clavicle_R", clavicle_weight=0.20, max_clavicle_deg=15.0,
        )
        # Curl Hand_R slightly back/outward so sledgehammer clears thigh and drags near floor
        _set_euler(arm_obj.pose.bones["Hand_R"], -10.0, -14.0, 8.0 * math.sin(phase), f)

        # Grip all 5 right-hand fingers around the sledgehammer handle
        for fn in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
            for seg_i, curl in ((1, 48.0), (2, 65.0), (3, 45.0)):
                bname = f"{fn}_{seg_i:02d}_R"
                if bname in arm_obj.pose.bones:
                    _set_euler(arm_obj.pose.bones[bname], curl, 0.0, 0.0, f)

        # 4. Left Arm: gaunt counterbalance swing forward/down
        swing_l = -0.14 * math.sin(phase)
        hand_l_target = Vector((
            hand_l_rest.x - 0.16,
            -0.22 + swing_l,
            0.78 + 0.025 * abs(math.sin(phase)),
        ))
        pole_l = Vector((0.36, 0.25, 1.05))
        apl.aim_bone_chain_two_bone(
            arm_obj.name, "UpperArm_L", "LowerArm_L", "Hand_L",
            hand_l_target, pole_l, frame=f, soft_limit=0.95,
            clavicle_bone="Clavicle_L", clavicle_weight=0.15, max_clavicle_deg=12.0,
        )

        # 5. Feet: slow heavy dragging 2-step trudge
        for side, ph_off, f_rest in (("L", 0.0, foot_l_rest), ("R", math.pi, foot_r_rest)):
            p_s = phase + ph_off
            # Forward-backward foot stride (-Y is forward)
            stride_y = -0.18 * math.cos(p_s)
            lift_z = max(0.0, math.sin(p_s)) * 0.065
            foot_t = Vector((f_rest.x, stride_y, max(0.085, f_rest.z) + lift_z))
            pole_leg = Vector((f_rest.x, stride_y - 0.45, 0.45 + lift_z))
            apl.aim_bone_chain_two_bone(
                arm_obj.name, f"Thigh_{side}", f"Calf_{side}", f"Foot_{side}",
                foot_t, pole_leg, frame=f, soft_limit=0.97,
            )

        # 6. Apply Twist & Helper_Helmet drivers
        bpy.context.view_layer.update()
        for side in ("L", "R"):
            ua = arm_obj.pose.bones[f"UpperArm_{side}"]
            uat = arm_obj.pose.bones[f"UpperArmTwist_{side}"]
            q_u = rom_metrics.compute_upper_arm_twist(np.array(ua.matrix_basis.to_quaternion()[:]), weight=-0.55)
            uat.rotation_quaternion = (float(q_u[0]), float(q_u[1]), float(q_u[2]), float(q_u[3]))
            uat.keyframe_insert(data_path="rotation_quaternion", frame=f)

            ha = arm_obj.pose.bones[f"Hand_{side}"]
            fat = arm_obj.pose.bones[f"ForeArmTwist_{side}"]
            q_f = rom_metrics.compute_forearm_twist(np.array(ha.matrix_basis.to_quaternion()[:]), weight=0.60)
            fat.rotation_quaternion = (float(q_f[0]), float(q_f[1]), float(q_f[2]), float(q_f[3]))
            fat.keyframe_insert(data_path="rotation_quaternion", frame=f)

        pb_hh = arm_obj.pose.bones.get("Helper_Helmet")
        pb_hd = arm_obj.pose.bones.get("Head")
        if pb_hh and pb_hd:
            q_hh = rom_metrics.compute_helmet_rotation(np.array(pb_hd.matrix_basis.to_quaternion()[:]), 0.40, 30.0)
            pb_hh.rotation_quaternion = (float(q_hh[0]), float(q_hh[1]), float(q_hh[2]), float(q_hh[3]))
            pb_hh.keyframe_insert(data_path="rotation_quaternion", frame=f)

    apl.fix_quaternion_continuity(act)
    bpy.ops.object.mode_set(mode="OBJECT")

    anim_blend = dist_dir / "gaunt_miner_v1_hunched_drag.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(anim_blend))

    anim_fbx = dist_dir / "GauntMiner_v1_hunched_sledge_drag.fbx"
    for o in bpy.context.selected_objects:
        o.select_set(False)
    arm_obj.select_set(True)
    for o in bpy.data.objects:
        if o.type == "MESH" and o.parent == arm_obj:
            o.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.export_scene.fbx(
        filepath=str(anim_fbx),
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

    # Render textured frames with BLENDER_WORKBENCH (MATERIAL color) for fast clean MP4 + 6-pose sheet
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x = 640
    scene.render.resolution_y = 640
    scene.render.image_settings.file_format = "PNG"
    if scene.world is None:
        scene.world = bpy.data.worlds.new("DragWorld")
    scene.world.use_nodes = False
    scene.world.color = (0.22, 0.23, 0.25)

    # Add ground plane so floor-dragging height is crystal clear
    bpy.ops.mesh.primitive_plane_add(size=6.0, location=(0.0, 0.0, 0.0))
    ground = bpy.context.active_object
    gmat = bpy.data.materials.new("GroundMat")
    gmat.diffuse_color = (0.14, 0.15, 0.16, 1.0)
    ground.data.materials.append(gmat)

    cam_d = bpy.data.cameras.new("DragCam")
    cam_d.lens = 45.0
    cam_o = bpy.data.objects.new("DragCam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o

    center = Vector((0.0, 0.0, 0.78))
    cam_tq = center + Vector((2.2, -2.1, 0.65))
    cam_side = center + Vector((3.0, 0.0, 0.15))

    sheet_frames = [0, 8, 16, 24, 32, 40]
    sheet_grid: List[List[str]] = []

    with tempfile.TemporaryDirectory(prefix="miner_drag_") as tmp:
        tmp_p = Path(tmp)
        for f in range(n_frames):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            cam_o.location = cam_tq
            cam_o.rotation_euler = (center - cam_tq).normalized().to_track_quat("-Z", "Y").to_euler()
            fp_tq = str(tmp_p / f"tq_{f:04d}.png")
            scene.render.filepath = fp_tq
            bpy.ops.render.render(write_still=True)

            if f in sheet_frames:
                cam_o.location = cam_side
                cam_o.rotation_euler = (center - cam_side).normalized().to_track_quat("-Z", "Y").to_euler()
                fp_side = str(tmp_p / f"side_{f:04d}.png")
                scene.render.filepath = fp_side
                bpy.ops.render.render(write_still=True)
                sheet_grid.append([fp_side, fp_tq])

        sheet_out.parent.mkdir(parents=True, exist_ok=True)
        _stitch_contact_sheet_blender(
            cell_paths_2d=sheet_grid,
            output_path=str(sheet_out),
            pose_passed_flags=[True] * len(sheet_frames),
        )

        # Stitch 2 loops (96 frames, 3.2s) into smooth MP4
        mp4_out.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(
            [
                "ffmpeg", "-y", "-stream_loop", "1", "-framerate", str(fps),
                "-i", str(tmp_p / "tq_%04d.png"),
                "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "20",
                str(mp4_out),
            ],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )

    return {
        "station": "B3",
        "motion": "hunched_sledge_drag_v1",
        "frames": n_frames,
        "fbx": str(anim_fbx),
        "sheet": str(sheet_out),
        "mp4": str(mp4_out),
    }


def main() -> None:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--blend", required=True)
    p.add_argument("--dist-dir", required=True)
    p.add_argument("--sheet-out", required=True)
    p.add_argument("--mp4-out", required=True)
    args = p.parse_args(argv)
    rep = author_drag_walk(Path(args.blend), Path(args.dist_dir), Path(args.sheet_out), Path(args.mp4_out))
    print("MINER_DRAG_SUMMARY:", json.dumps(rep))


if __name__ == "__main__":
    main()
