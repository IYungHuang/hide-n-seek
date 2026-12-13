"""Station B2: Principal-Plane Authoritative 3D Fusion (2D Keypoints -> pose_targets.json).

Instead of naive triangulation (which collapses on AI front-view profile leaks),
Row-2 (Side) is authoritative for sagittal (Y, Z), while Row-1 (Front) supplies
lateral X stance width on clean frames and biomechanical counter-rotation fills
any ROW1_PROFILE_LEAK columns.

Pure numpy, zero bpy, zero OpenCV.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path
from typing import Any, Dict, List, Mapping, Optional, Sequence

import numpy as np


def _classify_foot_mode(heel_z_m: float, toe_z_m: float, air_thresh: float = 0.06, lift_thresh: float = 0.025) -> str:
    if heel_z_m > air_thresh and toe_z_m > air_thresh:
        return "air"
    if heel_z_m > lift_thresh and toe_z_m <= lift_thresh:
        return "ball"
    if toe_z_m > lift_thresh and heel_z_m > lift_thresh * 0.5:
        return "pointed"
    return "flat"


def fuse_to_pose_targets(
    b1_data: Mapping[str, Any],
    height_m: float = 1.80,
    fps: float = 30.0,
    key_frames: Optional[Sequence[int]] = None,
    motion_id: str = "motion",
) -> Dict[str, Any]:
    """Fuse B1 2D extraction + view_diagnostics into metric Canonical Humanoid 3D targets."""
    diag = b1_data["view_diagnostics"]
    if diag.get("rejected"):
        raise ValueError(f"Cannot fuse rejected B1 sheet: {diag.get('rejection_reasons')}")

    sheet = b1_data["sheet"]
    row_stats = sheet["row_stats"]
    h_px_side = max(float(row_stats["right"]["h_px"]), 1.0)
    y_gnd_side = float(row_stats["right"]["y_gnd_px"])
    h_px_front = max(float(row_stats.get("front", {}).get("h_px", h_px_side)), 1.0)

    scale_side = float(height_m) / h_px_side
    scale_front = float(height_m) / h_px_front

    front_cols = list(b1_data["keypoints"]["front"])
    right_cols = list(b1_data["keypoints"]["right"])
    cols = diag["columns"]
    n_cols = len(cols)

    if key_frames is None:
        # Default 0.75s span at 30fps -> [0, 5, 11, 15, 23] scaled for n_cols
        key_frames = [int(round(i * (23.0 / max(n_cols - 1, 1)))) for i in range(n_cols)]
    if len(key_frames) != n_cols:
        raise ValueError(f"key_frames length {len(key_frames)} != columns {n_cols}")

    # Collect clean-frame X stance widths for interpolation across profile-leaked frames
    clean_x: Dict[str, List[Optional[float]]] = {
        "shoulder_l": [], "shoulder_r": [], "wrist_l": [], "wrist_r": [],
        "hip_l": [], "hip_r": [], "ankle_l": [], "ankle_r": [],
    }
    for c_i, col_diag in enumerate(cols):
        fk = front_cols[c_i]
        w1 = float(col_diag.get("row1_weight", 1.0))
        cx = float(fk["pelvis"][0]) if "pelvis" in fk else 0.0
        for j in clean_x:
            if w1 > 0.0 and j in fk:
                clean_x[j].append((float(fk[j][0]) - cx) * scale_front)
            else:
                clean_x[j].append(None)

    # Interpolate missing X from nearest clean boundary frames
    def _interp_x(j: str, c_i: int, default_val: float) -> float:
        vals = clean_x[j]
        if vals[c_i] is not None:
            return float(vals[c_i])  # type: ignore[arg-type]
        valid = [(idx, v) for idx, v in enumerate(vals) if v is not None]
        if not valid:
            return default_val
        xs = [idx for idx, _ in valid]
        ys = [float(v) for _, v in valid]  # type: ignore[arg-type]
        return float(np.interp(c_i, xs, ys))

    # Sagittal reference origin: pelvis X in first column
    origin_side_x = float(right_cols[0].get("pelvis", [0.0, 0.0])[0])
    facing = next((c["side_facing_sign"] for c in cols if c["side_facing_sign"] != 0.0), 1.0)

    frames_out: List[Dict[str, Any]] = []
    airborne_flags: List[bool] = []

    default_x = {
        "shoulder_l": 0.19 * (height_m / 1.80), "shoulder_r": -0.19 * (height_m / 1.80),
        "wrist_l": 0.25 * (height_m / 1.80), "wrist_r": -0.25 * (height_m / 1.80),
        "hip_l": 0.11 * (height_m / 1.80), "hip_r": -0.11 * (height_m / 1.80),
        "ankle_l": 0.14 * (height_m / 1.80), "ankle_r": -0.14 * (height_m / 1.80),
    }

    for c_i in range(n_cols):
        rk = right_cols[c_i]
        col_diag = cols[c_i]

        def _yz(kp_name: str, fallback_y: float = 0.0, fallback_z: float = 1.0) -> tuple[float, float]:
            if kp_name not in rk:
                return fallback_y, fallback_z
            # Side view moving right (+x_px) maps to character forward (-Y in Blender world)
            px_x, px_y = float(rk[kp_name][0]), float(rk[kp_name][1])
            y_m = -facing * (px_x - origin_side_x) * scale_side
            z_m = (y_gnd_side - px_y) * scale_side
            return y_m, z_m

        pelvis_y, pelvis_z = _yz("pelvis", 0.0, 0.53 * height_m)
        neck_y, neck_z = _yz("neck", pelvis_y, 0.82 * height_m)
        head_y, head_z = _yz("head", neck_y, 0.94 * height_m)

        joints_3d: Dict[str, List[float]] = {
            "Pelvis": [0.0, round(pelvis_y, 4), round(pelvis_z, 4)],
            "Neck_01": [0.0, round(neck_y, 4), round(neck_z, 4)],
            "Head": [0.0, round(head_y, 4), round(head_z, 4)],
        }

        for side_u, side_l in (("L", "l"), ("R", "r")):
            sh_y, sh_z = _yz(f"shoulder_{side_l}", neck_y, 0.80 * height_m)
            el_y, el_z = _yz(f"elbow_{side_l}", sh_y, 0.65 * height_m)
            wr_y, wr_z = _yz(f"wrist_{side_l}", el_y, 0.50 * height_m)
            hip_y, hip_z = _yz(f"hip_{side_l}", pelvis_y, 0.51 * height_m)
            kn_y, kn_z = _yz(f"knee_{side_l}", hip_y, 0.28 * height_m)
            an_y, an_z = _yz(f"ankle_{side_l}", kn_y, 0.06 * height_m)

            sh_x = _interp_x(f"shoulder_{side_l}", c_i, default_x[f"shoulder_{side_l}"])
            wr_x = _interp_x(f"wrist_{side_l}", c_i, default_x[f"wrist_{side_l}"])
            el_x = (sh_x + wr_x) * 0.5 + (0.04 if side_u == "L" else -0.04)
            hip_x = _interp_x(f"hip_{side_l}", c_i, default_x[f"hip_{side_l}"])
            an_x = _interp_x(f"ankle_{side_l}", c_i, default_x[f"ankle_{side_l}"])
            kn_x = (hip_x + an_x) * 0.5

            joints_3d[f"UpperArm_{side_u}"] = [round(sh_x, 4), round(sh_y, 4), round(sh_z, 4)]
            joints_3d[f"LowerArm_{side_u}"] = [round(el_x, 4), round(el_y, 4), round(el_z, 4)]
            joints_3d[f"Hand_{side_u}"] = [round(wr_x, 4), round(wr_y, 4), round(wr_z, 4)]
            joints_3d[f"Thigh_{side_u}"] = [round(hip_x, 4), round(hip_y, 4), round(hip_z, 4)]
            joints_3d[f"Calf_{side_u}"] = [round(kn_x, 4), round(kn_y, 4), round(kn_z, 4)]
            joints_3d[f"Foot_{side_u}"] = [round(an_x, 4), round(an_y, 4), round(an_z, 4)]

        # Biomechanical spine counter-rotation yaw (deg) driven by forward reach asymmetry (R vs L)
        dy_reach = (-joints_3d["Hand_R"][1]) - (-joints_3d["Hand_L"][1])  # positive when right hand reaches further forward (-Y)
        spine_yaw_deg = float(np.clip(dy_reach * 55.0, -42.0, 42.0))

        # Foot modes
        foot_modes: Dict[str, str] = {}
        for side_u, side_l in (("L", "l"), ("R", "r")):
            _, heel_z = _yz(f"heel_{side_l}", joints_3d[f"Foot_{side_u}"][1], joints_3d[f"Foot_{side_u}"][2])
            _, toe_z = _yz(f"toe_{side_l}", joints_3d[f"Foot_{side_u}"][1], joints_3d[f"Foot_{side_u}"][2])
            foot_modes[side_u] = _classify_foot_mode(heel_z, toe_z)

        is_air = (foot_modes["L"] == "air" and foot_modes["R"] == "air")
        airborne_flags.append(is_air)

        frames_out.append({
            "col": c_i,
            "frame": int(key_frames[c_i]),
            "row1_weight": float(col_diag["row1_weight"]),
            "flags": list(col_diag["flags"]),
            "spine_yaw_deg": round(spine_yaw_deg, 2),
            "foot_modes": foot_modes,
            "joints": joints_3d,
        })

    # Detect contiguous airborne frame windows
    airborne_windows: List[List[int]] = []
    start_f: Optional[int] = None
    for i, flag in enumerate(airborne_flags):
        if flag and start_f is None:
            start_f = frames_out[max(0, i - 1)]["frame"]
        elif not flag and start_f is not None:
            airborne_windows.append([start_f, frames_out[i]["frame"]])
            start_f = None
    if start_f is not None:
        airborne_windows.append([start_f, frames_out[-1]["frame"]])

    return {
        "station": "B2",
        "motion_id": motion_id,
        "target_skeleton": "canonical_humanoid_v1",
        "fps": float(fps),
        "height_m": float(height_m),
        "frame_start": int(key_frames[0]),
        "frame_end": int(key_frames[-1]),
        "airborne_windows": airborne_windows,
        "view_diagnostics": diag,
        "frames": frames_out,
    }


def main() -> None:
    parser = argparse.ArgumentParser(description="Station B2 Dominant-Plane 3D Fusion")
    parser.add_argument("--b1-json", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--height-m", type=float, default=1.80)
    parser.add_argument("--fps", type=float, default=30.0)
    parser.add_argument("--motion-id", default="motion")
    args = parser.parse_args()

    b1_data = json.loads(Path(args.b1_json).read_text(encoding="utf-8"))
    targets = fuse_to_pose_targets(b1_data, height_m=args.height_m, fps=args.fps, motion_id=args.motion_id)
    out_p = Path(args.out)
    out_p.parent.mkdir(parents=True, exist_ok=True)
    out_p.write_text(json.dumps(targets, indent=2), encoding="utf-8")
    print(json.dumps({"station": "B2", "motion_id": targets["motion_id"], "frames": len(targets["frames"]), "airborne_windows": targets["airborne_windows"]}))


if __name__ == "__main__":
    main()
