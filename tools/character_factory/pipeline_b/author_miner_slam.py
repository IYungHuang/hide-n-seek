"""Pipeline B Combat Motion: 1957 Gaunt Miner Two-Handed Overhead Sledgehammer Slam.

Authors two variants on `gaunt_miner_v1_A4.blend`:
  - `normal`  (52 frames / 1.73s @ 30fps): crisp windup -> kinetic-chain apex -> 4-frame strike -> recovery.
  - `delayed` (78 frames / 2.60s @ 30fps): 4-stage non-linear "延遲刀（慢刀）":
      Stage 1 (f0..8)  : Explosive ease-out snap into overhead windup + 3f inertia settle (f8..11).
      Stage 2 (f11..44): Moving Hold with shallow linear creep, breathing, weapon sag/rebound,
                         muscular tremor, and lock-on front-foot shuffle (f22..34).
      Stage 3 (f44..50): Micro-anticipation recoil (f44..48) + kinetic-chain hip/spine lead (f48..50).
      Stage 4 (f50..77): 4-frame explosive strike (f50..54) -> 3f hitstop -> punish recovery -> loop.

Keeps Hand_R/L, Twist, and Finger bones at identity (avoiding A4's 30cm arm bone-mesh offset),
seats `Att_miner_sledgehammer` into the sculpted right palm with its striking face aligned to the
Y-Z swing plane, and solves `UpperArm_L`/`LowerArm_L` via damped CCD.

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
from typing import Any, Dict, List, Optional, Tuple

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


def _orient_foot_level(pb_foot, foot_rest_rot3, pitch_deg: float) -> None:
    """Keep boot sole level on Z=0 during stance and cleanly pitched during shuffle steps."""
    from mathutils import Euler, Matrix

    pos = pb_foot.matrix.translation.copy()
    r_pitch = Euler((math.radians(pitch_deg), 0.0, 0.0), "XYZ").to_matrix()
    rot_m = (r_pitch @ foot_rest_rot3).to_4x4()
    pb_foot.rotation_mode = "QUATERNION"
    pb_foot.matrix = Matrix.Translation(pos) @ rot_m


def _pick_thumb_rz(arm_obj, side: str, thumb_angles: Tuple[float, float, float]) -> float:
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
    finger_angles: Tuple[float, float, float],
    thumb_angles: Tuple[float, float, float],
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


def _build_twohand_rotations(u_world):
    """Build opposing medial Hand_R (overhand) and Hand_L (underhand) rotations around u_world."""
    from mathutils import Matrix, Vector

    u = u_world.normalized()
    x_hr = u
    z_raw_r = Vector((0.96, 0.0, -0.28)).normalized()
    z_hr = (z_raw_r - x_hr * z_raw_r.dot(x_hr)).normalized()
    y_hr = z_hr.cross(x_hr).normalized()
    z_hr = x_hr.cross(y_hr).normalized()
    r_hr = Matrix((x_hr, y_hr, z_hr)).transposed()

    x_hl = -u
    z_raw_l = Vector((-0.96, 0.0, 0.28)).normalized()
    z_hl = (z_raw_l - x_hl * z_raw_l.dot(x_hl)).normalized()
    y_hl = z_hl.cross(x_hl).normalized()
    z_hl = x_hl.cross(y_hl).normalized()
    r_hl = Matrix((x_hl, y_hl, z_hl)).transposed()
    return r_hr, r_hl


def _align_hammer_for_twohand_slam(arm_obj, ham_obj):
    """Re-seat Att_miner_sledgehammer into Hand_R butt-end grip with shaft along +Hand_R_X.

    Returns:
        head_pts_rel_fist_hr
    """
    from mathutils import Matrix, Vector

    b_hr = arm_obj.data.bones["Hand_R"]
    hr_m = b_hr.matrix_local.to_3x3()
    hr_x, hr_y, hr_z = hr_m.col[0].normalized(), hr_m.col[1].normalized(), hr_m.col[2].normalized()
    hand_r_len = (b_hr.tail_local - b_hr.head_local).length
    fist_r_local = Vector((0.0, 0.56 * hand_r_len, 0.026))
    palm_r = arm_obj.matrix_world @ (b_hr.head_local + 0.56 * (b_hr.tail_local - b_hr.head_local) + 0.026 * hr_z)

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

    grip_r_mask = (proj >= pmin + 0.04 * span) & (proj <= pmin + 0.10 * span)
    grip_r_center = Vector(verts[grip_r_mask].mean(axis=0).tolist())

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

    dst_u = hr_x.normalized()
    dst_v = hr_y.normalized()
    dst_w = dst_u.cross(dst_v).normalized()

    r_src = Matrix((src_u, src_v, src_w)).transposed()
    r_dst = Matrix((dst_u, dst_v, dst_w)).transposed()
    rot_m = (r_dst @ r_src.inverted()).to_4x4()

    for v in ham_obj.data.vertices:
        v.co = palm_r + (rot_m @ (v.co - grip_r_center))
    ham_obj.data.update()

    hr_mat_inv = (arm_obj.matrix_world @ b_hr.matrix_local).inverted()
    head_indices = np.nonzero(head_mask)[0]
    step = max(1, len(head_indices) // 60)
    head_pts_rel = [(hr_mat_inv @ ham_obj.data.vertices[int(idx)].co) - fist_r_local for idx in head_indices[::step]]
    return head_pts_rel


def _solve_left_arm_and_hand_to_handle(
    arm_obj,
    lh_target,
    r_hl,
    pole_l,
    frame: int,
) -> float:
    """Two-bone IK (with Clavicle_L) + exact Hand_L alignment onto the lower sledgehammer handle."""
    import bpy
    from mathutils import Matrix, Vector

    pb_hl = arm_obj.pose.bones["Hand_L"]
    b_hl = arm_obj.data.bones["Hand_L"]
    hand_l_len = (b_hl.tail_local - b_hl.head_local).length
    fist_offset_local = Vector((0.0, 0.56 * hand_l_len, 0.026))
    wrist_l_target = lh_target - (r_hl @ fist_offset_local)

    apl.aim_bone_chain_two_bone(
        arm_obj.name,
        "UpperArm_L",
        "LowerArm_L",
        "Hand_L",
        wrist_l_target,
        pole_l,
        frame=frame,
        clavicle_bone="Clavicle_L",
        clavicle_weight=0.35,
        max_clavicle_deg=18.0,
        soft_limit=0.995,
    )
    bpy.context.view_layer.update()
    pb_hl.rotation_mode = "QUATERNION"
    pb_hl.matrix = Matrix.Translation(pb_hl.matrix.translation.copy()) @ r_hl.to_4x4()
    pb_hl.keyframe_insert(data_path="rotation_quaternion", frame=frame)
    bpy.context.view_layer.update()

    actual_fist = pb_hl.matrix @ fist_offset_local
    return float((actual_fist - lh_target).length)


def _apply_ease(t: float, mode: str) -> float:
    t = max(0.0, min(1.0, t))
    if mode == "ease_out":
        return 1.0 - (1.0 - t) ** 3.2
    if mode == "ease_in":
        return t ** 2.2
    if mode == "strike":
        return t ** 1.6
    if mode == "linear":
        return t
    return t * t * (3.0 - 2.0 * t)


def _eval_timeline(keyframes: List[Tuple[int, Dict[str, float], str]], frame: int) -> Dict[str, float]:
    """Interpolate across named keyframes using per-segment non-linear easing curves."""
    if frame <= keyframes[0][0]:
        return dict(keyframes[0][1])
    if frame >= keyframes[-1][0]:
        return dict(keyframes[-1][1])
    for i in range(len(keyframes) - 1):
        f0, p0, _ = keyframes[i]
        f1, p1, mode = keyframes[i + 1]
        if f0 <= frame <= f1:
            t_raw = (frame - f0) / float(max(1, f1 - f0))
            t = _apply_ease(t_raw, mode)
            return {k: p0[k] + (p1[k] - p0[k]) * t for k in p0}
    return dict(keyframes[-1][1])


def _eval_zero_slide_foot(
    y_init: float,
    steps: List[Tuple[int, int, float, float, float]],
    frame: int,
) -> Tuple[float, float, float]:
    """Return (foot_y, lift_z, ankle_pitch_deg) with 100% locked ground contact outside step intervals."""
    cur_y = y_init
    for f0, f1, y_from, y_to, lift_h in steps:
        if frame < f0:
            return cur_y, 0.0, 0.0
        if f0 <= frame <= f1:
            t = (frame - f0) / float(max(1, f1 - f0))
            y_val = y_from + (y_to - y_from) * _apply_ease(t, "smooth")
            z_val = lift_h * (math.sin(math.pi * t) ** 0.85)
            if t < 0.5:
                pitch = 14.0 * math.sin(math.pi * t)
            else:
                pitch = -10.0 * math.sin(math.pi * (t - 0.5) * 2.0)
            return y_val, z_val, pitch
        cur_y = y_to
    return cur_y, 0.0, 0.0


def _get_variant_keyframes(
    variant: str,
) -> Tuple[int, int, int, int, List[int], List[Tuple[int, Dict[str, float], str]], Dict[str, Any]]:
    """Return (n_frames, peak_frame, impact_frame, pry_frame, sheet_cols, keyframes, foot_plan)."""
    ready = {
        "pelvis_x": -0.03, "pelvis_y": 0.04, "pelvis_z": -0.06,
        "pelvis_rx": 6.0, "pelvis_ry": -14.0, "pelvis_rz": -2.0,
        "spine_pitch": 15.0, "spine_yaw": -8.0, "spine_roll": 0.0, "head_pitch": -10.0,
        "hr_dx": -0.18, "hr_dy": -0.24, "hr_dz": -0.40, "slide_dist": 0.30,
        "ux": 0.52, "uy": -0.68, "uz": 0.51, "rear_heel": 0.0,
    }
    if variant == "normal":
        foot_plan = {
            "L_init": -0.20,
            "L_steps": [(11, 20, -0.20, -0.48, 0.075), (42, 52, -0.48, -0.20, 0.065)],
            "R_init": 0.22,
            "R_steps": [],
        }
        kfs = [
            # Col 1: Ready Guard (butt-end in front of right hip, wide 32cm grip)
            (0, ready, "smooth"),
            # Wind-up Front Lift Waypoint (sweep hammer out in front & up, clearing chest & chin)
            (6, {
                **ready,
                "pelvis_x": -0.04, "pelvis_y": 0.06, "pelvis_z": -0.04,
                "pelvis_rx": 0.0, "pelvis_ry": -20.0, "pelvis_rz": -2.0,
                "spine_pitch": 4.0, "spine_yaw": -14.0, "head_pitch": 0.0,
                "hr_dx": -0.24, "hr_dy": -0.40, "hr_dz": -0.12, "slide_dist": 0.22,
                "ux": -0.08, "uy": -0.58, "uz": 0.81, "rear_heel": 0.0,
            }, "ease_in"),
            # Col 2: Coiled Overhead Wind-up (high outside right shoulder, within LeftArm reach)
            (15, {
                **ready,
                "pelvis_x": -0.05, "pelvis_y": 0.07, "pelvis_z": -0.03,
                "pelvis_rx": -4.0, "pelvis_ry": -24.0, "pelvis_rz": -3.0,
                "spine_pitch": -4.0, "spine_yaw": -18.0, "head_pitch": 6.0,
                "hr_dx": -0.22, "hr_dy": -0.15, "hr_dz": 0.26, "slide_dist": 0.19,
                "ux": 0.12, "uy": 0.86, "uz": -0.49, "rear_heel": 0.0,
            }, "ease_out"),
            # Col 3: Apex Kinetic-Chain & Slide-Grip (hands pull down-forward below chin, shaft clear)
            (21, {
                **ready,
                "pelvis_x": 0.03, "pelvis_y": -0.20, "pelvis_z": -0.065,
                "pelvis_rx": 4.0, "pelvis_ry": 6.0, "pelvis_rz": 0.0,
                "spine_pitch": 12.0, "spine_yaw": -10.0, "head_pitch": -6.0,
                "hr_dx": -0.22, "hr_dy": -0.32, "hr_dz": 0.03, "slide_dist": 0.13,
                "ux": 0.12, "uy": 0.66, "uz": 0.74, "rear_heel": 6.0,
            }, "ease_in"),
            # Over-the-Top Forward Whip Waypoint (38cm in front of chest, clear of pitched helmet)
            (23, {
                **ready,
                "pelvis_x": 0.03, "pelvis_y": -0.24, "pelvis_z": -0.11,
                "pelvis_rx": 9.0, "pelvis_ry": 8.0, "pelvis_rz": 2.0,
                "spine_pitch": 28.0, "spine_yaw": -2.0, "head_pitch": -12.0,
                "hr_dx": -0.10, "hr_dy": -0.38, "hr_dz": -0.08, "slide_dist": 0.12,
                "ux": 0.04, "uy": -0.68, "uz": 0.73, "rear_heel": 11.0,
            }, "linear"),
            # Col 4: Full-Extension Ground Smash Impact (arms straight down, ~28° handle forward)
            (26, {
                **ready,
                "pelvis_x": 0.02, "pelvis_y": -0.28, "pelvis_z": -0.16,
                "pelvis_rx": 14.0, "pelvis_ry": 8.0, "pelvis_rz": 2.0,
                "spine_pitch": 48.0, "spine_yaw": 4.0, "head_pitch": -18.0,
                "hr_dx": -0.03, "hr_dy": -0.08, "hr_dz": -0.45, "slide_dist": 0.12,
                "ux": 0.02, "uy": -0.88, "uz": -0.47, "rear_heel": 14.0,
            }, "strike"),
            # 4-frame dead-weight hitstop
            (30, {
                **ready,
                "pelvis_x": 0.02, "pelvis_y": -0.28, "pelvis_z": -0.165,
                "pelvis_rx": 14.5, "pelvis_ry": 8.0, "pelvis_rz": 2.0,
                "spine_pitch": 49.0, "spine_yaw": 4.0, "head_pitch": -19.0,
                "hr_dx": -0.03, "hr_dy": -0.08, "hr_dz": -0.45, "slide_dist": 0.12,
                "ux": 0.02, "uy": -0.88, "uz": -0.47, "rear_heel": 14.0,
            }, "linear"),
            # Col 5: Heavy Dead-Weight Pry-Up (hips pull back first while head rests on floor)
            (40, {
                **ready,
                "pelvis_x": 0.00, "pelvis_y": -0.18, "pelvis_z": -0.11,
                "pelvis_rx": 11.0, "pelvis_ry": 2.0, "pelvis_rz": 1.0,
                "spine_pitch": 38.0, "spine_yaw": 2.0, "head_pitch": -14.0,
                "hr_dx": -0.04, "hr_dy": 0.00, "hr_dz": -0.45, "slide_dist": 0.15,
                "ux": 0.03, "uy": -0.80, "uz": -0.60, "rear_heel": 4.0,
            }, "smooth"),
            # Mid-Recovery Front Carry Waypoint (clears legs & torso)
            (49, {
                **ready,
                "pelvis_x": -0.02, "pelvis_y": -0.06, "pelvis_z": -0.08,
                "pelvis_rx": 8.0, "pelvis_ry": -6.0, "pelvis_rz": -1.0,
                "spine_pitch": 22.0, "spine_yaw": -4.0, "head_pitch": -12.0,
                "hr_dx": -0.14, "hr_dy": -0.24, "hr_dz": -0.42, "slide_dist": 0.26,
                "ux": 0.34, "uy": -0.88, "uz": 0.33, "rear_heel": 0.0,
            }, "smooth"),
            (57, ready, "smooth"),
        ]
        return 58, 15, 26, 40, [0, 15, 21, 26, 40], kfs, foot_plan

    # Delayed / Slow-Windup ("延遲刀 / 慢刀", 82 frames = 2.73s @ 30fps)
    foot_plan = {
        "L_init": -0.20,
        "L_steps": [(31, 45, -0.20, -0.48, 0.080), (69, 76, -0.48, -0.20, 0.065)],
        "R_init": 0.22,
        "R_steps": [(16, 29, 0.22, -0.10, 0.075), (75, 81, -0.10, 0.22, 0.065)],
    }
    kfs = [
        # Col 1: Ready Guard
        (0, ready, "smooth"),
        # Wind-up Front Lift Waypoint (sweep hammer out in front & up, clearing chest & chin)
        (5, {
            **ready,
            "pelvis_x": -0.04, "pelvis_y": 0.06, "pelvis_z": -0.04,
            "pelvis_rx": 0.0, "pelvis_ry": -20.0, "pelvis_rz": -2.0,
            "spine_pitch": 4.0, "spine_yaw": -14.0, "head_pitch": 0.0,
            "hr_dx": -0.24, "hr_dy": -0.40, "hr_dz": -0.12, "slide_dist": 0.22,
            "ux": -0.08, "uy": -0.58, "uz": 0.81, "rear_heel": 0.0,
        }, "ease_in"),
        # Stage 1 (f5..11): Explosive ease-out heave into Coiled Overhead Wind-up
        (11, {
            **ready,
            "pelvis_x": -0.05, "pelvis_y": 0.07, "pelvis_z": -0.03,
            "pelvis_rx": -4.0, "pelvis_ry": -24.0, "pelvis_rz": -3.0,
            "spine_pitch": -4.0, "spine_yaw": -18.0, "head_pitch": 6.0,
            "hr_dx": -0.22, "hr_dy": -0.15, "hr_dz": 0.26, "slide_dist": 0.19,
            "ux": 0.12, "uy": 0.86, "uz": -0.49, "rear_heel": 0.0,
        }, "ease_out"),
        # Stage 1 settle (f11..15): heavy iron head settles high behind shoulder
        (15, {
            **ready,
            "pelvis_x": -0.04, "pelvis_y": 0.06, "pelvis_z": -0.035,
            "pelvis_rx": -4.0, "pelvis_ry": -24.0, "pelvis_rz": -3.0,
            "spine_pitch": -4.0, "spine_yaw": -18.0, "head_pitch": 6.0,
            "hr_dx": -0.22, "hr_dy": -0.15, "hr_dz": 0.25, "slide_dist": 0.19,
            "ux": 0.12, "uy": 0.85, "uz": -0.51, "rear_heel": 0.0,
        }, "smooth"),
        # Stage 2a mid-step (f23): weight shifts onto Left stance leg while Right foot steps
        (23, {
            **ready,
            "pelvis_x": 0.05, "pelvis_y": -0.02, "pelvis_z": -0.02,
            "pelvis_rx": -4.0, "pelvis_ry": -16.0, "pelvis_rz": -2.0,
            "spine_pitch": -5.0, "spine_yaw": -19.0, "head_pitch": 7.0,
            "hr_dx": -0.22, "hr_dy": -0.15, "hr_dz": 0.25, "slide_dist": 0.188,
            "ux": 0.12, "uy": 0.85, "uz": -0.51, "rear_heel": 0.0,
        }, "linear"),
        # Stage 2a land (f29): Right foot plants
        (29, {
            **ready,
            "pelvis_x": -0.02, "pelvis_y": -0.09, "pelvis_z": -0.025,
            "pelvis_rx": -4.0, "pelvis_ry": -10.0, "pelvis_rz": -2.0,
            "spine_pitch": -5.0, "spine_yaw": -20.0, "head_pitch": 8.0,
            "hr_dx": -0.22, "hr_dy": -0.15, "hr_dz": 0.25, "slide_dist": 0.185,
            "ux": 0.12, "uy": 0.85, "uz": -0.51, "rear_heel": 0.0,
        }, "linear"),
        # Stage 2b mid-step (f38): weight shifts onto Right stance leg while Left foot steps
        (38, {
            **ready,
            "pelvis_x": -0.06, "pelvis_y": -0.16, "pelvis_z": -0.02,
            "pelvis_rx": -4.0, "pelvis_ry": -18.0, "pelvis_rz": -2.0,
            "spine_pitch": -6.0, "spine_yaw": -16.0, "head_pitch": 9.0,
            "hr_dx": -0.22, "hr_dy": -0.15, "hr_dz": 0.25, "slide_dist": 0.182,
            "ux": 0.12, "uy": 0.85, "uz": -0.51, "rear_heel": 0.0,
        }, "linear"),
        # Stage 2b land (f45): Left foot slams flat as brake
        (45, {
            **ready,
            "pelvis_x": 0.02, "pelvis_y": -0.22, "pelvis_z": -0.03,
            "pelvis_rx": -4.0, "pelvis_ry": -22.0, "pelvis_rz": -2.0,
            "spine_pitch": -6.0, "spine_yaw": -14.0, "head_pitch": 9.0,
            "hr_dx": -0.22, "hr_dy": -0.15, "hr_dz": 0.25, "slide_dist": 0.18,
            "ux": 0.12, "uy": 0.85, "uz": -0.51, "rear_heel": 0.0,
        }, "linear"),
        # Stage 3a (f45..50): Mechanical brake + Heavy dip (Col 2 deepest coil)
        (50, {
            **ready,
            "pelvis_x": 0.00, "pelvis_y": -0.24, "pelvis_z": -0.055,
            "pelvis_rx": -5.0, "pelvis_ry": -24.0, "pelvis_rz": -2.0,
            "spine_pitch": -8.0, "spine_yaw": -16.0, "head_pitch": 10.0,
            "hr_dx": -0.22, "hr_dy": -0.15, "hr_dz": 0.23, "slide_dist": 0.18,
            "ux": 0.12, "uy": 0.82, "uz": -0.55, "rear_heel": 0.0,
        }, "ease_in"),
        # Col 3 (f52): Apex Kinetic-Chain Lead & Slide-Grip
        (52, {
            **ready,
            "pelvis_x": 0.03, "pelvis_y": -0.24, "pelvis_z": -0.08,
            "pelvis_rx": 4.0, "pelvis_ry": 6.0, "pelvis_rz": 0.0,
            "spine_pitch": 12.0, "spine_yaw": -10.0, "head_pitch": -6.0,
            "hr_dx": -0.22, "hr_dy": -0.32, "hr_dz": 0.03, "slide_dist": 0.13,
            "ux": 0.12, "uy": 0.66, "uz": 0.74, "rear_heel": 6.0,
        }, "ease_in"),
        # Over-the-Top Forward Whip Waypoint (f54)
        (54, {
            **ready,
            "pelvis_x": 0.03, "pelvis_y": -0.26, "pelvis_z": -0.12,
            "pelvis_rx": 9.0, "pelvis_ry": 8.0, "pelvis_rz": 2.0,
            "spine_pitch": 28.0, "spine_yaw": -2.0, "head_pitch": -12.0,
            "hr_dx": -0.10, "hr_dy": -0.38, "hr_dz": -0.08, "slide_dist": 0.12,
            "ux": 0.04, "uy": -0.68, "uz": 0.73, "rear_heel": 11.0,
        }, "linear"),
        # Col 4 (f56): EXPLOSIVE SMASH into Ground Smash Impact
        (56, {
            **ready,
            "pelvis_x": 0.02, "pelvis_y": -0.28, "pelvis_z": -0.16,
            "pelvis_rx": 14.0, "pelvis_ry": 8.0, "pelvis_rz": 2.0,
            "spine_pitch": 48.0, "spine_yaw": 4.0, "head_pitch": -18.0,
            "hr_dx": -0.03, "hr_dy": -0.08, "hr_dz": -0.45, "slide_dist": 0.12,
            "ux": 0.02, "uy": -0.88, "uz": -0.47, "rear_heel": 14.0,
        }, "strike"),
        # Stage 4b (f56..61): Dead-weight hitstop
        (61, {
            **ready,
            "pelvis_x": 0.02, "pelvis_y": -0.28, "pelvis_z": -0.165,
            "pelvis_rx": 14.5, "pelvis_ry": 8.0, "pelvis_rz": 2.0,
            "spine_pitch": 49.0, "spine_yaw": 4.0, "head_pitch": -19.0,
            "hr_dx": -0.03, "hr_dy": -0.08, "hr_dz": -0.45, "slide_dist": 0.12,
            "ux": 0.02, "uy": -0.88, "uz": -0.47, "rear_heel": 14.0,
        }, "linear"),
        # Col 5 (f69): Heavy Dead-Weight Pry-Up (hips pull back first, head stays on floor)
        (69, {
            **ready,
            "pelvis_x": 0.00, "pelvis_y": -0.18, "pelvis_z": -0.11,
            "pelvis_rx": 11.0, "pelvis_ry": 2.0, "pelvis_rz": 1.0,
            "spine_pitch": 38.0, "spine_yaw": 2.0, "head_pitch": -14.0,
            "hr_dx": -0.04, "hr_dy": 0.00, "hr_dz": -0.45, "slide_dist": 0.15,
            "ux": 0.03, "uy": -0.80, "uz": -0.60, "rear_heel": 4.0,
        }, "smooth"),
        # Mid-Recovery Front Carry Waypoint (f76)
        (76, {
            **ready,
            "pelvis_x": -0.02, "pelvis_y": -0.06, "pelvis_z": -0.08,
            "pelvis_rx": 8.0, "pelvis_ry": -6.0, "pelvis_rz": -1.0,
            "spine_pitch": 22.0, "spine_yaw": -4.0, "head_pitch": -12.0,
            "hr_dx": -0.14, "hr_dy": -0.24, "hr_dz": -0.42, "slide_dist": 0.26,
            "ux": 0.34, "uy": -0.88, "uz": 0.33, "rear_heel": 0.0,
        }, "smooth"),
        # Recovery loop to Ready
        (81, ready, "smooth"),
    ]
    return 82, 50, 56, 69, [0, 30, 52, 56, 69], kfs, foot_plan


def _pt_seg_dist(p, a, b) -> float:
    ab = b - a
    denom = max(1e-8, ab.length_squared)
    t = max(0.0, min(1.0, (p - a).dot(ab) / denom))
    return float((p - (a + ab * t)).length)


def _evaluate_slam_metrics(
    arm_obj,
    body_obj,
    ham_obj,
    helm_obj,
    frames: List[int],
    impact_frame: int,
) -> Dict[str, float]:
    """Evaluate ground contact, impact height, and arm-to-head/helmet clearances across key frames."""
    import bpy
    from mathutils import Vector

    scene = bpy.context.scene
    depsgraph = bpy.context.evaluated_depsgraph_get()
    min_body_z = 999.0
    min_ham_z = 999.0
    impact_ham_z = 999.0
    min_arm_head_dist = 999.0
    min_arm_helm_dist = 999.0

    hand_idx = {}
    for side in ("L", "R"):
        names = {f"Hand_{side}"} | {
            f"{fn}_{i:02d}_{side}"
            for fn in ("Thumb", "Index", "Middle", "Ring", "Pinky")
            for i in (1, 2, 3)
        }
        vgs = {body_obj.vertex_groups[nm].index for nm in names if nm in body_obj.vertex_groups}
        hand_idx[side] = [
            v.index for v in body_obj.data.vertices
            if sum(g.weight for g in v.groups if g.group in vgs) > 0.40
        ]

    for f in sorted(set(frames + [impact_frame])):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        depsgraph.update()

        be = body_obj.evaluated_get(depsgraph)
        bm = be.to_mesh()
        b_pts = [be.matrix_world @ v.co for v in bm.vertices]
        be.to_mesh_clear()
        if b_pts:
            min_body_z = min(min_body_z, min(p.z for p in b_pts))

        he = ham_obj.evaluated_get(depsgraph)
        hm = he.to_mesh()
        h_zs = [(he.matrix_world @ v.co).z for v in hm.vertices]
        he.to_mesh_clear()
        if h_zs:
            z_low = min(h_zs)
            min_ham_z = min(min_ham_z, z_low)
            if f == impact_frame:
                impact_ham_z = z_low

        pb_hd = arm_obj.pose.bones["Head"]
        head_c = arm_obj.matrix_world @ ((pb_hd.head + pb_hd.tail) * 0.5)
        hle = helm_obj.evaluated_get(depsgraph)
        hlm = hle.to_mesh()
        hlpts = [hle.matrix_world @ v.co for v in hlm.vertices]
        hle.to_mesh_clear()
        helm_c = sum(hlpts, Vector()) / float(len(hlpts)) if hlpts else head_c

        for side in ("L", "R"):
            sh = arm_obj.matrix_world @ arm_obj.pose.bones[f"UpperArm_{side}"].head
            el = arm_obj.matrix_world @ arm_obj.pose.bones[f"LowerArm_{side}"].head
            hnd_pts = [b_pts[i] for i in hand_idx[side]]
            hnd = sum(hnd_pts, Vector()) / float(len(hnd_pts))
            min_arm_head_dist = min(min_arm_head_dist, _pt_seg_dist(head_c, sh, el), _pt_seg_dist(head_c, el, hnd))
            min_arm_helm_dist = min(min_arm_helm_dist, _pt_seg_dist(helm_c, sh, el), _pt_seg_dist(helm_c, el, hnd))

    return {
        "min_body_z_m": round(min_body_z, 4),
        "min_hammer_z_m": round(min_ham_z, 4),
        "impact_hammer_z_m": round(impact_ham_z, 4),
        "min_arm_head_dist_m": round(min_arm_head_dist, 4),
        "min_arm_helm_dist_m": round(min_arm_helm_dist, 4),
    }


def _render_four_angles_mp4(scene, cam_o, n_frames: int, fps: int, mp4_4angles_out: Path) -> None:
    """Render synchronized 2x2 multi-angle MP4 framed to fit the full overhead hammer arc."""
    import bpy
    from mathutils import Vector

    center = Vector((0.0, -0.35, 0.88))
    cam_offsets = [
        ("v0", Vector((3.2, -3.5, 0.78))),
        ("v1", Vector((-5.0, 0.0, 0.35))),
        ("v2", Vector((-3.2, 3.5, 0.78))),
        ("v3", Vector((5.0, 0.0, 0.35))),
    ]
    with tempfile.TemporaryDirectory(prefix="miner_slam_4ang_") as tmp:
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


def author_slam_variant(
    a4_blend: Path,
    dist_dir: Path,
    variant: str,
    sheet_out: Path,
    mp4_out: Path,
    mp4_4angles_out: Optional[Path] = None,
    fps: int = 30,
) -> Dict[str, Any]:
    import bpy
    from mathutils import Matrix, Vector

    n_frames, peak_frame, impact_frame, pry_frame, sheet_cols, kfs, foot_plan = _get_variant_keyframes(variant)

    bpy.ops.wm.open_mainfile(filepath=str(a4_blend))
    arm_obj = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body_obj = bpy.data.objects["gaunt_miner_v1_LOD0"]
    ham_obj = bpy.data.objects["Att_miner_sledgehammer"]
    scene = bpy.context.scene
    scene.render.fps = fps
    scene.frame_start = 0
    scene.frame_end = n_frames - 1

    head_pts_rel_fist_hr = _align_hammer_for_twohand_slam(arm_obj, ham_obj)
    b_hr = arm_obj.data.bones["Hand_R"]
    hand_r_len = (b_hr.tail_local - b_hr.head_local).length
    fist_r_local = Vector((0.0, 0.56 * hand_r_len, 0.026))

    act_name = f"GauntMiner_twohand_slam_{variant}"
    act = bpy.data.actions.new(act_name)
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

    max_lh_dist = 0.0
    impact_face_axis_x = 0.0
    thumb_rz_r = _pick_thumb_rz(arm_obj, "R", (26.0, 32.0, 22.0))
    thumb_rz_l = _pick_thumb_rz(arm_obj, "L", (26.0, 32.0, 22.0))
    for f in range(n_frames):
        scene.frame_set(f)
        for pb in arm_obj.pose.bones:
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)

        p = _eval_timeline(kfs, f)
        hr_dz_overlay = 0.0
        uz_overlay = 0.0
        spine_pitch_overlay = 0.0
        spine_yaw_overlay = 0.0
        pelvis_z_overlay = 0.0
        if variant == "delayed":
            if 11 <= f <= 15:
                # Heavy iron head flops onto shoulders: elbow bends deeper & hips compress
                s_catch = math.sin(math.pi * (f - 11) / 4.0)
                hr_dz_overlay = -0.020 * s_catch
                uz_overlay = -0.060 * s_catch
                pelvis_z_overlay = -0.020 * s_catch
            elif 15 < f <= 45:
                # Moving Hold: breathing ribcage + weapon sag/rebound + muscular tremor + step-landing dip
                t_hold = f - 15
                breath = math.sin(math.pi * t_hold / 30.0)
                sag = math.sin(2.0 * math.pi * t_hold / 16.0)
                tremor = math.sin(2.0 * math.pi * t_hold / 4.5)
                step_dip = math.exp(-((f - 29) / 2.2) ** 2)
                spine_pitch_overlay = -2.0 * breath
                spine_yaw_overlay = 0.6 * tremor
                hr_dz_overlay = -0.012 * step_dip + 0.008 * sag
                uz_overlay = -0.035 * sag + 0.015 * tremor
                pelvis_z_overlay = -0.020 * step_dip

        # 1. Pelvis
        pb_pelvis = arm_obj.pose.bones["Pelvis"]
        pb_pelvis.location = pelvis_inv @ Vector((p["pelvis_x"], p["pelvis_y"], p["pelvis_z"] + pelvis_z_overlay))
        pb_pelvis.keyframe_insert(data_path="location", frame=f)
        _set_euler(pb_pelvis, p["pelvis_rx"], p["pelvis_ry"], p["pelvis_rz"], f)

        # 2. Spine & Head (counter-rotate Neck + Head against total hip+spine twist for locked gaze)
        sp = p["spine_pitch"] + spine_pitch_overlay
        sy = p["spine_yaw"] + spine_yaw_overlay
        sr = p["spine_roll"]
        gaze_counter = -0.85 * (p["pelvis_ry"] + sy)
        _set_euler(arm_obj.pose.bones["Spine_01"], sp * 0.34, sy * 0.30, sr * 0.3, f)
        _set_euler(arm_obj.pose.bones["Spine_02"], sp * 0.34, sy * 0.35, sr * 0.3, f)
        _set_euler(arm_obj.pose.bones["Spine_03"], sp * 0.32, sy * 0.35, sr * 0.4, f)
        _set_euler(arm_obj.pose.bones["Neck_01"], p["head_pitch"] * 0.5, gaze_counter * 0.5, 0.0, f)
        _set_euler(arm_obj.pose.bones["Head"], p["head_pitch"] * 0.5, gaze_counter * 0.5, 0.0, f)

        bpy.context.view_layer.update()

        # 3 & 4. Dual 2-Bone IK (+ Clavicles) driving Right & Left hands on butt-end + slide grip
        clav_mid = 0.5 * (arm_obj.pose.bones["Clavicle_L"].head + arm_obj.pose.bones["Clavicle_R"].head)
        fist_r_target = clav_mid + Vector((p["hr_dx"], p["hr_dy"], p["hr_dz"] + hr_dz_overlay))
        hitstop_end = impact_frame + (5 if variant == "delayed" else 4)
        if impact_frame <= f <= pry_frame:
            # Closed-form binary search so iron head smashes flat at Impact (-0.005m) and rests
            # heavily on floor during Heavy Pry-Up (+0.004m) while hips/back strain upward first.
            z_tgt = -0.005 if f <= hitstop_end else 0.004
            lo_deg, hi_deg = 12.0, 62.0
            for _ in range(14):
                mid_deg = 0.5 * (lo_deg + hi_deg)
                u_cand = Vector((0.02, -math.cos(math.radians(mid_deg)), -math.sin(math.radians(mid_deg)))).normalized()
                r_cand, _ = _build_twohand_rotations(u_cand)
                z_low = fist_r_target.z + min((r_cand @ p_rel).z for p_rel in head_pts_rel_fist_hr)
                if z_low > z_tgt:
                    lo_deg = mid_deg
                else:
                    hi_deg = mid_deg
            th_best = math.radians(0.5 * (lo_deg + hi_deg))
            u_w = Vector((0.02, -math.cos(th_best), -math.sin(th_best))).normalized()
        else:
            u_w = Vector((p["ux"], p["uy"], p["uz"] + uz_overlay)).normalized()

        r_hr, r_hl = _build_twohand_rotations(u_w)
        wrist_r_target = fist_r_target - (r_hr @ fist_r_local)
        s_upper = max(0.0, min(1.0, (p["hr_dz"] + 0.36) / 0.30))
        pole_r = clav_mid + Vector((
            -0.58,
            -0.25 * s_upper + 0.16 * (1.0 - s_upper),
            -0.14 * s_upper - 0.20 * (1.0 - s_upper),
        ))
        pole_l = clav_mid + Vector((
            +0.36 * s_upper + 0.55 * (1.0 - s_upper),
            -0.52 * s_upper - 0.05 * (1.0 - s_upper),
            -0.38 * s_upper - 0.24 * (1.0 - s_upper),
        ))

        apl.aim_bone_chain_two_bone(
            arm_obj.name, "UpperArm_R", "LowerArm_R", "Hand_R",
            wrist_r_target, pole_r, frame=f,
            clavicle_bone="Clavicle_R", clavicle_weight=0.35, max_clavicle_deg=18.0, soft_limit=0.995,
        )
        bpy.context.view_layer.update()
        pb_hr = arm_obj.pose.bones["Hand_R"]
        pb_hr.rotation_mode = "QUATERNION"
        pb_hr.matrix = Matrix.Translation(pb_hr.matrix.translation.copy()) @ r_hr.to_4x4()
        pb_hr.keyframe_insert(data_path="rotation_quaternion", frame=f)
        bpy.context.view_layer.update()

        actual_fist_r = pb_hr.matrix @ fist_r_local
        u_actual = pb_hr.matrix.to_3x3().col[0].normalized()
        lh_target = actual_fist_r + p["slide_dist"] * u_actual
        lh_dist = _solve_left_arm_and_hand_to_handle(
            arm_obj,
            lh_target=lh_target,
            r_hl=r_hl,
            pole_l=pole_l,
            frame=f,
        )
        max_lh_dist = max(max_lh_dist, lh_dist)
        if f == impact_frame:
            impact_face_axis_x = abs(r_hr.col[1].normalized().x)

        # Real 10-finger closed-fist grips around sledgehammer shaft
        _curl_hand_grip(
            arm_obj, "R",
            finger_angles=(54.0, 64.0, 46.0),
            thumb_angles=(26.0, 32.0, 22.0),
            thumb_rz=thumb_rz_r,
            frame=f,
            verify_inward=(f == 0),
        )
        _curl_hand_grip(
            arm_obj, "L",
            finger_angles=(54.0, 64.0, 46.0),
            thumb_angles=(26.0, 32.0, 22.0),
            thumb_rz=thumb_rz_l,
            frame=f,
            verify_inward=(f == 0),
        )

        # 5. Feet: zero-slide stalking & lunge strides with rear-heel lunge pivot
        fl_y, fl_z, fl_pitch = _eval_zero_slide_foot(foot_plan["L_init"], foot_plan["L_steps"], f)
        fr_y, fr_z, fr_pitch = _eval_zero_slide_foot(foot_plan["R_init"], foot_plan["R_steps"], f)
        rear_heel = float(p.get("rear_heel", 0.0))
        if rear_heel > 0.0 and fr_z < 0.005:
            fr_z = max(fr_z, 0.025 * (rear_heel / 14.0))
            fr_pitch = max(fr_pitch, rear_heel)
        for side, f_rest, fx_val, fy_val, fz_lift in (
            ("L", foot_l_rest, 0.19, fl_y, fl_z),
            ("R", foot_r_rest, -0.19, fr_y, fr_z),
        ):
            foot_t = Vector((fx_val, fy_val, float(f_rest.z) + fz_lift))
            pole_leg = Vector((fx_val * 1.15, fy_val - 0.45, 0.44 + fz_lift))
            apl.aim_bone_chain_two_bone(
                arm_obj.name, f"Thigh_{side}", f"Calf_{side}", f"Foot_{side}",
                foot_t, pole_leg, frame=f, soft_limit=0.98,
            )

        bpy.context.view_layer.update()
        _orient_foot_level(arm_obj.pose.bones["Foot_L"], foot_l_rot3, fl_pitch)
        arm_obj.pose.bones["Foot_L"].keyframe_insert(data_path="rotation_quaternion", frame=f)
        _orient_foot_level(arm_obj.pose.bones["Foot_R"], foot_r_rot3, fr_pitch)
        arm_obj.pose.bones["Foot_R"].keyframe_insert(data_path="rotation_quaternion", frame=f)

        # 6. Swing-Twist & Helper drivers (UpperArmTwist, ForeArmTwist, Helper_Pauldron, Helper_Helmet)
        _apply_drivers_for_current_pose(arm_obj, bone_map, driver_cfg)
        for dbn in driver_bones:
            pb_d = arm_obj.pose.bones.get(dbn)
            if pb_d is not None:
                pb_d.keyframe_insert(data_path="rotation_quaternion", frame=f)

    apl.fix_quaternion_continuity(act)
    bpy.ops.object.mode_set(mode="OBJECT")

    helm_obj = bpy.data.objects["Att_miner_helmet"]
    eval_frames = (
        [0, 14, 29, 36, 45, 50, 52, 56, 81]
        if variant == "delayed"
        else [0, 16, 22, 26, 57]
    )
    metrics = _evaluate_slam_metrics(arm_obj, body_obj, ham_obj, helm_obj, eval_frames, impact_frame)
    metrics["max_lh_handle_dist_m"] = round(max_lh_dist, 4)
    metrics["impact_face_axis_x"] = round(float(impact_face_axis_x), 4)

    anim_blend = dist_dir / f"gaunt_miner_v1_slam_{variant}.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(anim_blend))

    anim_fbx = dist_dir / f"GauntMiner_v1_twohand_slam_{variant}.fbx"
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
        scene.world = bpy.data.worlds.new("SlamWorld")
    scene.world.color = (0.22, 0.23, 0.25)

    bpy.ops.mesh.primitive_plane_add(size=7.0, location=(0.0, 0.0, 0.0))
    ground = bpy.context.active_object
    ground.name = "GroundPlane"
    gmat = bpy.data.materials.new("GroundMat")
    gmat.diffuse_color = (0.14, 0.15, 0.16, 1.0)
    ground.data.materials.append(gmat)

    cam_d = bpy.data.cameras.new("SlamCam")
    cam_d.lens = 45.0
    cam_o = bpy.data.objects.new("SlamCam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o

    center = Vector((0.0, -0.35, 0.88))
    cam_tq = center + Vector((3.2, -3.5, 0.78))
    cam_front = center + Vector((0.0, -4.0, 0.0))
    cam_side = center + Vector((-4.0, 0.0, 0.0))

    front_row_paths: List[str] = []
    side_row_paths: List[str] = []

    with tempfile.TemporaryDirectory(prefix=f"miner_slam_{variant}_") as tmp:
        tmp_p = Path(tmp)
        cam_d.type = "ORTHO"
        cam_d.ortho_scale = 2.75
        for f in sheet_cols:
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
        "motion": f"twohand_slam_{variant}_v2",
        "frames": n_frames,
        "peak_frame": peak_frame,
        "impact_frame": impact_frame,
        "metrics": metrics,
        "blend": str(anim_blend),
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
    p.add_argument("--variant", choices=["normal", "delayed"], required=True)
    p.add_argument("--sheet-out", required=True)
    p.add_argument("--mp4-out", required=True)
    p.add_argument("--mp4-4angles-out", default=None)
    args = p.parse_args(argv)
    rep = author_slam_variant(
        Path(args.blend),
        Path(args.dist_dir),
        args.variant,
        Path(args.sheet_out),
        Path(args.mp4_out),
        Path(args.mp4_4angles_out) if args.mp4_4angles_out else None,
    )
    print("MINER_SLAM_SUMMARY:", json.dumps(rep))


if __name__ == "__main__":
    main()
