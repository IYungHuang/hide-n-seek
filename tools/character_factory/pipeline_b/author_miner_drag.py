"""Pipeline B Signature Motion: 1957 Gaunt Miner Hunched One-Handed Sledgehammer Drag Walk.

Authors a 60-frame (2.00s @ 30fps) looping Slotted Action on `gaunt_miner_v1_A4.blend`,
seating `Att_miner_sledgehammer` into the sculpted right palm centroid, driving the arms
with clean world-space FK (keeping wrist/twist/finger bones at identity to avoid the
rest-pose arm offset in A4), and keeping both boots planted flat during stance.
Exports `GauntMiner_v1_hunched_sledge_drag.fbx`, renders a textured contact sheet PNG,
and stitches a 30fps MP4 (plus optional 2x2 4-angle MP4) via ffmpeg.

Zero project-specific / OpenCV dependencies.
"""

from __future__ import annotations

import argparse
import json
import math
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Any, Dict, List, Optional

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tools.blender import anim_pipeline_lib as apl
from tools.character_factory.core import rom_metrics
from tools.character_factory.core.rom_profiles import DriverConfig
from tools.character_factory.pipeline_a.rom_stress_gate import (
    _apply_drivers_for_current_pose,
    _stitch_contact_sheet_blender,
)


def _set_euler(pb, rx: float, ry: float, rz: float, frame: int) -> None:
    from mathutils import Euler

    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_quaternion()
    pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)


def _apply_world_delta_rot(pb, rx_deg: float, ry_deg: float, rz_deg: float, frame: int) -> None:
    """Apply an incremental world-space XYZ Euler rotation around pb's head pivot."""
    from mathutils import Euler, Matrix

    m = pb.matrix.copy()
    piv = m.translation.copy()
    r_w = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), "XYZ").to_matrix().to_4x4()
    pb.rotation_mode = "QUATERNION"
    pb.matrix = Matrix.Translation(piv) @ r_w @ Matrix.Translation(-piv) @ m
    pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)


def _pick_thumb_rz(arm_obj, side: str, thumb_angles: tuple) -> float:
    """Pick the thumb opposition Z rotation sign that wraps Thumb_03 closest to Index_02."""
    import bpy
    from mathutils import Euler

    b_idx2 = arm_obj.pose.bones.get(f"Index_02_{side}")
    pb_t1 = arm_obj.pose.bones.get(f"Thumb_01_{side}")
    pb_t2 = arm_obj.pose.bones.get(f"Thumb_02_{side}")
    pb_t3 = arm_obj.pose.bones.get(f"Thumb_03_{side}")
    if not (b_idx2 and pb_t1 and pb_t2 and pb_t3):
        return 14.0 if side == "L" else -14.0
    best_rz = -14.0
    best_d = 1e9
    for cand_rz in (-16.0, 16.0):
        pb_t1.rotation_mode = "QUATERNION"
        pb_t1.rotation_quaternion = Euler((math.radians(thumb_angles[0]), 0.0, math.radians(cand_rz)), "XYZ").to_quaternion()
        pb_t2.rotation_mode = "QUATERNION"
        pb_t2.rotation_quaternion = Euler((math.radians(thumb_angles[1]), 0.0, 0.0), "XYZ").to_quaternion()
        pb_t3.rotation_mode = "QUATERNION"
        pb_t3.rotation_quaternion = Euler((math.radians(thumb_angles[2]), 0.0, 0.0), "XYZ").to_quaternion()
        bpy.context.view_layer.update()
        d = (pb_t3.tail - b_idx2.head).length
        if d < best_d:
            best_d = d
            best_rz = cand_rz
    return best_rz


def _curl_hand_grip(
    arm_obj,
    side: str,
    finger_angles: tuple,
    thumb_angles: tuple,
    thumb_rz: float,
    frame: int,
    verify_inward: bool = False,
) -> None:
    """Curl 5-finger chain around local +X (into +Z palm normal) and keyframe."""
    import bpy
    from mathutils import Euler

    for fn in ("Index", "Middle", "Ring", "Pinky"):
        for seg_i in (1, 2, 3):
            pb = arm_obj.pose.bones.get(f"{fn}_{seg_i:02d}_{side}")
            if pb is None:
                continue
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = Euler((math.radians(finger_angles[seg_i - 1]), 0.0, 0.0), "XYZ").to_quaternion()
            pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
    for seg_i in (1, 2, 3):
        pb = arm_obj.pose.bones.get(f"Thumb_{seg_i:02d}_{side}")
        if pb is None:
            continue
        pb.rotation_mode = "QUATERNION"
        rz_rad = math.radians(thumb_rz if seg_i == 1 else 0.0)
        pb.rotation_quaternion = Euler((math.radians(thumb_angles[seg_i - 1]), 0.0, rz_rad), "XYZ").to_quaternion()
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)

    if verify_inward:
        bpy.context.view_layer.update()
        b_hand = arm_obj.data.bones[f"Hand_{side}"]
        b_mid3 = arm_obj.data.bones[f"Middle_03_{side}"]
        pb_hand = arm_obj.pose.bones[f"Hand_{side}"]
        pb_mid3 = arm_obj.pose.bones[f"Middle_03_{side}"]
        rest_z = b_hand.matrix_local.to_3x3().col[2].normalized()
        rest_proj = (b_mid3.tail_local - b_hand.head_local).dot(rest_z)
        posed_z = pb_hand.matrix.to_3x3().col[2].normalized()
        posed_proj = (pb_mid3.tail - pb_hand.head).dot(posed_z)
        if posed_proj <= rest_proj:
            raise RuntimeError(
                f"Hand_{side} finger curl went outward instead of into palm: posed={posed_proj:.4f} <= rest={rest_proj:.4f}"
            )


def _build_hand_r_drag_rot(u_world):
    """Build Hand_R world rotation matrix so -X (pinky side) aligns with trailing shaft u_world."""
    from mathutils import Matrix, Vector

    x_hr = -u_world.normalized()
    z_raw = Vector((0.94, 0.0, -0.34))
    z_hr = (z_raw - x_hr * z_raw.dot(x_hr)).normalized()
    y_hr = z_hr.cross(x_hr).normalized()
    z_hr = x_hr.cross(y_hr).normalized()
    return Matrix((x_hr, y_hr, z_hr)).transposed()


def _align_hammer_to_hand_r(arm_obj, ham_obj):
    """Re-seat Att_miner_sledgehammer into Hand_R palm grip with shaft along -Hand_R_X.

    Returns:
        List of hammer-head vertex offsets relative to fist_r_local in Hand_R local space.
    """
    from mathutils import Matrix, Vector

    b_hr = arm_obj.data.bones["Hand_R"]
    hr_m = b_hr.matrix_local.to_3x3()
    hr_x, hr_y, hr_z = hr_m.col[0].normalized(), hr_m.col[1].normalized(), hr_m.col[2].normalized()
    hand_r_len = (b_hr.tail_local - b_hr.head_local).length
    fist_r_local = Vector((0.0, 0.56 * hand_r_len, 0.026))
    palm_pos = arm_obj.matrix_world @ (b_hr.head_local + 0.56 * (b_hr.tail_local - b_hr.head_local) + 0.026 * hr_z)

    verts = np.array([[v.co.x, v.co.y, v.co.z] for v in ham_obj.data.vertices], dtype=np.float64)
    mean = verts.mean(axis=0)
    _, evecs = np.linalg.eigh(np.cov((verts - mean).T))
    axis = evecs[:, -1]
    proj = (verts - mean) @ axis
    pmin, pmax = float(proj.min()), float(proj.max())
    span = max(1e-4, pmax - pmin)

    def _end_max_rad(mask: np.ndarray) -> float:
        pts = verts[mask]
        c = pts.mean(axis=0)
        perp = pts - (c + ((pts - c) @ axis)[:, None] * axis[None, :])
        return float(np.linalg.norm(perp, axis=1).max()) if len(pts) else 0.0

    rad_lo = _end_max_rad(proj <= pmin + 0.18 * span)
    rad_hi = _end_max_rad(proj >= pmax - 0.18 * span)
    if rad_lo > rad_hi:
        axis_to_head = -axis
        proj = (verts - mean) @ axis_to_head
        pmin, pmax = float(proj.min()), float(proj.max())
    else:
        axis_to_head = axis

    grip_mask = (proj >= pmin + 0.035 * span) & (proj <= pmin + 0.095 * span)
    grip_center = Vector(verts[grip_mask].mean(axis=0).tolist())

    head_mask = proj >= pmax - 0.15 * span
    head_pts = verts[head_mask]
    head_center_orig = Vector(head_pts.mean(axis=0).tolist())
    head_axis_np = np.array([axis_to_head[0], axis_to_head[1], axis_to_head[2]])
    head_perp = head_pts - (
        np.array(head_center_orig[:])
        + ((head_pts - np.array(head_center_orig[:])) @ head_axis_np)[:, None] * head_axis_np[None, :]
    )
    _, head_evecs = np.linalg.eigh(np.cov(head_perp.T)) if len(head_pts) > 3 else (None, np.eye(3))
    sec_orig = Vector(head_evecs[:, -1].tolist())
    src_u = Vector(axis_to_head.tolist()).normalized()
    src_v = (sec_orig - src_u * sec_orig.dot(src_u)).normalized()
    src_w = src_u.cross(src_v).normalized()

    dst_u = (-hr_x).normalized()
    dst_v = hr_y.normalized()
    dst_w = dst_u.cross(dst_v).normalized()

    r_src = Matrix((src_u, src_v, src_w)).transposed()
    r_dst = Matrix((dst_u, dst_v, dst_w)).transposed()
    rot_m = (r_dst @ r_src.inverted()).to_4x4()

    for v in ham_obj.data.vertices:
        v.co = palm_pos + (rot_m @ (v.co - grip_center))
    ham_obj.data.update()

    hr_inv = (arm_obj.matrix_world @ b_hr.matrix_local).inverted()
    head_indices = np.nonzero(head_mask)[0]
    step = max(1, len(head_indices) // 60)
    return [(hr_inv @ ham_obj.data.vertices[int(idx)].co) - fist_r_local for idx in head_indices[::step]]


def _orient_foot_level(pb_foot, foot_rest_rot3, pitch_deg: float) -> None:
    """Keep boot sole level during stance and cleanly pitched during swing without dipping underground."""
    from mathutils import Euler, Matrix

    pos = pb_foot.matrix.translation.copy()
    r_pitch = Euler((math.radians(pitch_deg), 0.0, 0.0), "XYZ").to_matrix()
    rot_m = (r_pitch @ foot_rest_rot3).to_4x4()
    pb_foot.rotation_mode = "QUATERNION"
    pb_foot.matrix = Matrix.Translation(pos) @ rot_m


def _evaluate_clearance_metrics(
    arm_obj,
    body_obj,
    ham_obj,
    frames: List[int],
) -> Dict[str, float]:
    """Evaluate world-space ground contact and sculpted hand/thigh/hammer clearances."""
    import bpy

    scene = bpy.context.scene
    depsgraph = bpy.context.evaluated_depsgraph_get()
    min_body_z = 999.0
    min_ham_z = 999.0
    max_ham_head_x = -999.0
    min_hl_gap = 999.0
    min_hr_gap = 999.0

    def _hand_indices(side: str) -> List[int]:
        names = {f"Hand_{side}"} | {
            f"{fn}_{i:02d}_{side}"
            for fn in ("Thumb", "Index", "Middle", "Ring", "Pinky")
            for i in (1, 2, 3)
        }
        vgs = {body_obj.vertex_groups[nm].index for nm in names if nm in body_obj.vertex_groups}
        return [
            v.index for v in body_obj.data.vertices
            if sum(g.weight for g in v.groups if g.group in vgs) > 0.40
        ]

    hl_indices = _hand_indices("L")
    hr_indices = _hand_indices("R")

    for f in frames:
        scene.frame_set(f)
        bpy.context.view_layer.update()
        depsgraph.update()

        body_eval = body_obj.evaluated_get(depsgraph)
        mesh_b = body_eval.to_mesh()
        b_pts = [body_eval.matrix_world @ v.co for v in mesh_b.vertices]
        body_eval.to_mesh_clear()

        if b_pts:
            min_body_z = min(min_body_z, min(p.z for p in b_pts))
            hl_x = sum(b_pts[i].x for i in hl_indices) / float(len(hl_indices))
            hr_x = sum(b_pts[i].x for i in hr_indices) / float(len(hr_indices))
            tl_x = (arm_obj.matrix_world @ arm_obj.pose.bones["Thigh_L"].head).x
            tr_x = (arm_obj.matrix_world @ arm_obj.pose.bones["Thigh_R"].head).x
            min_hl_gap = min(min_hl_gap, float(hl_x - tl_x))
            min_hr_gap = min(min_hr_gap, float(tr_x - hr_x))

        ham_eval = ham_obj.evaluated_get(depsgraph)
        mesh_h = ham_eval.to_mesh()
        h_pts = [ham_eval.matrix_world @ v.co for v in mesh_h.vertices]
        ham_eval.to_mesh_clear()
        if h_pts:
            lowest = min(h_pts, key=lambda p: p.z)
            min_ham_z = min(min_ham_z, float(lowest.z))
            max_ham_head_x = max(max_ham_head_x, float(lowest.x))

    return {
        "min_body_z_m": round(min_body_z, 4),
        "min_hammer_z_m": round(min_ham_z, 4),
        "max_hammer_head_x_m": round(max_ham_head_x, 4),
        "min_hand_l_to_thigh_l_x_m": round(min_hl_gap, 4),
        "min_hand_r_to_thigh_r_x_m": round(min_hr_gap, 4),
    }


def _render_four_angles_mp4(scene, cam_o, n_frames: int, fps: int, mp4_4angles_out: Path) -> None:
    """Render synchronized 2x2 multi-angle MP4 (Front-3/4, Right-Side, Back-3/4, Left-Side)."""
    import bpy
    from mathutils import Vector

    center = Vector((0.0, 0.0, 0.78))
    cam_offsets = [
        ("v0", Vector((2.0, -2.2, 0.55))),
        ("v1", Vector((-3.0, 0.0, 0.15))),
        ("v2", Vector((-2.0, 2.2, 0.55))),
        ("v3", Vector((3.0, 0.0, 0.15))),
    ]
    with tempfile.TemporaryDirectory(prefix="miner_drag_4ang_") as tmp:
        tmp_p = Path(tmp)
        for f in range(n_frames):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            for tag, offset in cam_offsets:
                cam_o.location = center + offset
                cam_o.rotation_euler = (center - cam_o.location).normalized().to_track_quat("-Z", "Y").to_euler()
                scene.render.filepath = str(tmp_p / f"{tag}_{f:04d}.png")
                bpy.ops.render.render(write_still=True)

        mp4_4angles_out.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(
            [
                "ffmpeg", "-y",
                "-stream_loop", "1", "-framerate", str(fps), "-i", str(tmp_p / "v0_%04d.png"),
                "-stream_loop", "1", "-framerate", str(fps), "-i", str(tmp_p / "v1_%04d.png"),
                "-stream_loop", "1", "-framerate", str(fps), "-i", str(tmp_p / "v2_%04d.png"),
                "-stream_loop", "1", "-framerate", str(fps), "-i", str(tmp_p / "v3_%04d.png"),
                "-filter_complex", "[0:v][1:v]hstack=inputs=2[top];[2:v][3:v]hstack=inputs=2[bot];[top][bot]vstack=inputs=2[v]",
                "-map", "[v]",
                "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "20",
                str(mp4_4angles_out),
            ],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )


def author_drag_walk(
    a4_blend: Path,
    dist_dir: Path,
    sheet_out: Path,
    mp4_out: Path,
    mp4_4angles_out: Optional[Path] = None,
    n_frames: int = 60,
    fps: int = 30,
) -> Dict[str, Any]:
    import bpy
    from mathutils import Matrix, Vector

    bpy.ops.wm.open_mainfile(filepath=str(a4_blend))
    arm_obj = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body_obj = bpy.data.objects["gaunt_miner_v1_LOD0"]
    ham_obj = bpy.data.objects["Att_miner_sledgehammer"]
    scene = bpy.context.scene
    scene.render.fps = fps
    scene.frame_start = 0
    scene.frame_end = n_frames - 1

    head_pts_rel_fist_hr = _align_hammer_to_hand_r(arm_obj, ham_obj)
    b_hr = arm_obj.data.bones["Hand_R"]
    hand_r_len = (b_hr.tail_local - b_hr.head_local).length
    fist_r_local = Vector((0.0, 0.56 * hand_r_len, 0.026))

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

    foot_l_rest = arm_obj.data.bones["Foot_L"].head_local.copy()
    foot_r_rest = arm_obj.data.bones["Foot_R"].head_local.copy()
    foot_l_rot3 = arm_obj.data.bones["Foot_L"].matrix_local.to_3x3().copy()
    foot_r_rot3 = arm_obj.data.bones["Foot_R"].matrix_local.to_3x3().copy()
    pelvis_inv = arm_obj.data.bones["Pelvis"].matrix_local.inverted().to_3x3()

    bone_map = {b.name: b.name for b in arm_obj.data.bones}
    driver_cfg = DriverConfig(helmet_track_weight=0.88)
    driver_bones = (
        "UpperArmTwist_L", "UpperArmTwist_R",
        "ForeArmTwist_L", "ForeArmTwist_R",
        "Helper_Pauldron_L", "Helper_Pauldron_R",
        "Helper_Helmet",
    )
    thumb_rz_r = _pick_thumb_rz(arm_obj, "R", (26.0, 32.0, 22.0))
    thumb_rz_l = _pick_thumb_rz(arm_obj, "L", (20.0, 24.0, 16.0))

    for f in range(n_frames):
        phase = 2.0 * math.pi * f / float(n_frames)
        scene.frame_set(f)
        for pb in arm_obj.pose.bones:
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)

        # 1. Pelvis: natural gait bob (lowest after contact loading), lateral shift over stance leg, & forward hip lead
        bob_z = -0.036 - 0.020 * math.cos(2.0 * (phase - 0.35))
        shift_x = -0.032 * math.sin(phase)
        pb_pelvis = arm_obj.pose.bones["Pelvis"]
        pb_pelvis.location = pelvis_inv @ Vector((shift_x, -0.02, bob_z))
        pb_pelvis.keyframe_insert(data_path="location", frame=f)
        pelvis_yaw = 6.5 * math.cos(phase)
        _set_euler(pb_pelvis, 3.0, pelvis_yaw, 3.0 * math.sin(phase), f)

        # 2. Kyphotic upper-back hunch + spine counter-rotation + heavy right-hand drag pull
        counter_yaw = -8.5 * math.cos(phase) - 3.5
        _set_euler(arm_obj.pose.bones["Spine_01"], 7.0, counter_yaw * 0.25, 0.8, f)
        _set_euler(arm_obj.pose.bones["Spine_02"], 12.0, counter_yaw * 0.35, 1.2, f)
        _set_euler(arm_obj.pose.bones["Spine_03"], 15.0, counter_yaw * 0.40, 1.8, f)

        total_yaw = pelvis_yaw + counter_yaw
        _set_euler(arm_obj.pose.bones["Neck_01"], 8.0, -0.5 * total_yaw, 0.0, f)
        _set_euler(arm_obj.pose.bones["Head"], -26.0, -0.5 * total_yaw, 0.0, f)

        # Update spine before reading shoulder positions
        bpy.context.view_layer.update()

        # 3. Right Arm: taut ~95.5% straight-arm hang at butt-end with closed-form floor drag
        sh_r = arm_obj.pose.bones["UpperArm_R"].head.copy()
        fist_r_target = sh_r + Vector((-0.055, 0.065 + 0.030 * math.cos(phase), -0.530))
        lo_deg, hi_deg = 20.0, 75.0
        for _ in range(14):
            mid_deg = 0.5 * (lo_deg + hi_deg)
            u_cand = Vector((-0.14, math.cos(math.radians(mid_deg)), -math.sin(math.radians(mid_deg)))).normalized()
            r_cand = _build_hand_r_drag_rot(u_cand)
            z_low = fist_r_target.z + min((r_cand @ p_rel).z for p_rel in head_pts_rel_fist_hr)
            if z_low > 0.006:
                lo_deg = mid_deg
            else:
                hi_deg = mid_deg
        u_best = Vector((-0.14, math.cos(math.radians(0.5 * (lo_deg + hi_deg))), -math.sin(math.radians(0.5 * (lo_deg + hi_deg))))).normalized()
        r_hr = _build_hand_r_drag_rot(u_best)
        wrist_r_target = fist_r_target - (r_hr @ fist_r_local)
        pole_r = sh_r + Vector((-0.22, 0.35, -0.22))
        apl.aim_bone_chain_two_bone(
            arm_obj.name, "UpperArm_R", "LowerArm_R", "Hand_R",
            wrist_r_target, pole_r, frame=f,
            clavicle_bone="Clavicle_R", clavicle_weight=0.20, max_clavicle_deg=12.0, soft_limit=0.995,
        )
        bpy.context.view_layer.update()
        pb_hr = arm_obj.pose.bones["Hand_R"]
        pb_hr.rotation_mode = "QUATERNION"
        pb_hr.matrix = Matrix.Translation(pb_hr.matrix.translation.copy()) @ r_hr.to_4x4()
        pb_hr.keyframe_insert(data_path="rotation_quaternion", frame=f)

        # 4. Left Arm: 2-bone IK contralateral swing forward & backward past hip
        sh_l = arm_obj.pose.bones["UpperArm_L"].head.copy()
        wrist_l_target = sh_l + Vector((0.095, -0.06 - 0.13 * math.cos(phase), -0.455 + 0.015 * abs(math.cos(phase))))
        pole_l = sh_l + Vector((0.28, 0.35, -0.20))
        apl.aim_bone_chain_two_bone(
            arm_obj.name, "UpperArm_L", "LowerArm_L", "Hand_L",
            wrist_l_target, pole_l, frame=f,
            clavicle_bone="Clavicle_L", clavicle_weight=0.20, max_clavicle_deg=12.0, soft_limit=0.995,
        )

        # Real Hand_L hang & snug 5-finger sledgehammer grip
        bpy.context.view_layer.update()
        _set_euler(arm_obj.pose.bones["Hand_L"], 6.0, 0.0, 5.0, f)
        _curl_hand_grip(
            arm_obj, "R",
            finger_angles=(52.0, 62.0, 45.0),
            thumb_angles=(26.0, 32.0, 22.0),
            thumb_rz=thumb_rz_r,
            frame=f,
            verify_inward=(f == 0),
        )
        _curl_hand_grip(
            arm_obj, "L",
            finger_angles=(20.0, 26.0, 18.0),
            thumb_angles=(20.0, 24.0, 16.0),
            thumb_rz=thumb_rz_l,
            frame=f,
            verify_inward=(f == 0),
        )

        # 5. Feet: true forward-walking stance (sin>=0 moving back on floor) & swing (sin<0 lifted forward)
        foot_pitches: Dict[str, float] = {}
        for side, ph_off, f_rest, fx_sign in (("R", 0.0, foot_r_rest, -1.0), ("L", math.pi, foot_l_rest, 1.0)):
            p_s = phase + ph_off
            s_val = math.sin(p_s)
            stride_y = -0.175 * math.cos(p_s)
            if s_val < 0.0:
                u_sw = -s_val
                t_sw = ((p_s % (2.0 * math.pi)) - math.pi) / math.pi
                lift_z = 0.050 * (u_sw ** 1.15)
                if t_sw < 0.55:
                    foot_pitches[side] = 12.0 * math.sin(math.pi * min(1.0, t_sw * 1.8))
                else:
                    foot_pitches[side] = -8.0 * math.sin(math.pi * (t_sw - 0.55) / 0.45)
            else:
                lift_z = 0.0
                foot_pitches[side] = 0.0
            f_x = fx_sign * 0.105
            foot_t = Vector((f_x, stride_y, float(f_rest.z) + lift_z))
            pole_leg = Vector((f_x * 1.15, stride_y - 0.45, 0.44 + lift_z))
            apl.aim_bone_chain_two_bone(
                arm_obj.name, f"Thigh_{side}", f"Calf_{side}", f"Foot_{side}",
                foot_t, pole_leg, frame=f, soft_limit=0.98,
            )

        bpy.context.view_layer.update()
        _orient_foot_level(arm_obj.pose.bones["Foot_L"], foot_l_rot3, foot_pitches["L"])
        arm_obj.pose.bones["Foot_L"].keyframe_insert(data_path="rotation_quaternion", frame=f)
        _orient_foot_level(arm_obj.pose.bones["Foot_R"], foot_r_rot3, foot_pitches["R"])
        arm_obj.pose.bones["Foot_R"].keyframe_insert(data_path="rotation_quaternion", frame=f)

        # 6. Swing-Twist & Helper drivers (UpperArmTwist, ForeArmTwist, Helper_Pauldron, Helper_Helmet)
        _apply_drivers_for_current_pose(arm_obj, bone_map, driver_cfg)
        for dbn in driver_bones:
            pb_d = arm_obj.pose.bones.get(dbn)
            if pb_d is not None:
                pb_d.keyframe_insert(data_path="rotation_quaternion", frame=f)

    apl.fix_quaternion_continuity(act)
    bpy.ops.object.mode_set(mode="OBJECT")

    eval_frames = [int(round(i * (n_frames / 8.0))) % n_frames for i in range(8)]
    clearances = _evaluate_clearance_metrics(arm_obj, body_obj, ham_obj, eval_frames)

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

    bpy.ops.mesh.primitive_plane_add(size=6.0, location=(0.0, 0.0, 0.0))
    ground = bpy.context.active_object
    ground.name = "GroundPlane"
    gmat = bpy.data.materials.new("GroundMat")
    gmat.diffuse_color = (0.14, 0.15, 0.16, 1.0)
    ground.data.materials.append(gmat)

    cam_d = bpy.data.cameras.new("DragCam")
    cam_d.lens = 45.0
    cam_o = bpy.data.objects.new("DragCam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o

    center = Vector((0.0, 0.0, 0.85))
    cam_tq = center + Vector((2.2, -2.1, 0.65))
    cam_front = center + Vector((0.0, -3.5, 0.0))
    cam_side = center + Vector((-3.5, 0.15, 0.0))

    sheet_frames = [0, 15, 30, 45]
    front_row_paths: List[str] = []
    side_row_paths: List[str] = []

    with tempfile.TemporaryDirectory(prefix="miner_drag_") as tmp:
        tmp_p = Path(tmp)
        cam_d.type = "ORTHO"
        cam_d.ortho_scale = 2.35
        for f in sheet_frames:
            scene.frame_set(f)
            bpy.context.view_layer.update()
            cam_o.location = cam_front
            cam_o.rotation_euler = (center - cam_front).normalized().to_track_quat("-Z", "Y").to_euler()
            fp_front = str(tmp_p / f"front_{f:04d}.png")
            scene.render.filepath = fp_front
            bpy.ops.render.render(write_still=True)
            front_row_paths.append(fp_front)

            cam_o.location = cam_side
            cam_o.rotation_euler = (center - cam_side).normalized().to_track_quat("-Z", "Y").to_euler()
            fp_side = str(tmp_p / f"side_{f:04d}.png")
            scene.render.filepath = fp_side
            bpy.ops.render.render(write_still=True)
            side_row_paths.append(fp_side)

        sheet_out.parent.mkdir(parents=True, exist_ok=True)
        _stitch_contact_sheet_blender(
            cell_paths_2d=[front_row_paths, side_row_paths],
            output_path=str(sheet_out),
            pose_passed_flags=[True, True],
        )

        cam_d.type = "PERSP"
        cam_d.lens = 45.0
        for f in range(n_frames):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            cam_o.location = cam_tq
            cam_o.rotation_euler = (center - cam_tq).normalized().to_track_quat("-Z", "Y").to_euler()
            fp_tq = str(tmp_p / f"tq_{f:04d}.png")
            scene.render.filepath = fp_tq
            bpy.ops.render.render(write_still=True)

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

    if mp4_4angles_out is not None:
        _render_four_angles_mp4(scene, cam_o, n_frames, fps, mp4_4angles_out)

    return {
        "station": "B3",
        "motion": "hunched_sledge_drag_v3",
        "frames": n_frames,
        "clearances": clearances,
        "fbx": str(anim_fbx),
        "sheet": str(sheet_out),
        "mp4": str(mp4_out),
        "mp4_4angles": str(mp4_4angles_out) if mp4_4angles_out else None,
    }


def main() -> None:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--blend", required=True)
    p.add_argument("--dist-dir", required=True)
    p.add_argument("--sheet-out", required=True)
    p.add_argument("--mp4-out", required=True)
    p.add_argument("--mp4-4angles-out", default=None)
    args = p.parse_args(argv)
    rep = author_drag_walk(
        Path(args.blend),
        Path(args.dist_dir),
        Path(args.sheet_out),
        Path(args.mp4_out),
        Path(args.mp4_4angles_out) if args.mp4_4angles_out else None,
    )
    print("MINER_DRAG_SUMMARY:", json.dumps(rep))


if __name__ == "__main__":
    main()
