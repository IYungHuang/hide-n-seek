"""Station B1: Multi-view motion sheet slicer, 2D keypoint backend, and 3-check AI bad-sheet gate.

Pure numpy + PIL (optional lazy onnxruntime), zero bpy, zero OpenCV.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Dict, List, Mapping, Optional, Sequence, Tuple

import numpy as np
from PIL import Image

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))


def _fg_mask(img: Image.Image, bg_threshold: float = 18.0) -> np.ndarray:
    rgba = img.convert("RGBA")
    arr = np.asarray(rgba, dtype=np.float32)
    alpha = arr[:, :, 3]
    if alpha.min() < 250.0 and alpha.max() > 10.0:
        return alpha > 128.0
    rgb = arr[:, :, :3]
    border = np.concatenate([rgb[0, :, :], rgb[-1, :, :], rgb[:, 0, :], rgb[:, -1, :]], axis=0)
    bg = np.median(border, axis=0)
    return np.linalg.norm(rgb - bg[None, None, :], axis=2) > bg_threshold


def slice_motion_sheet(
    image_path: str | Path,
    rows: int = 3,
    cols: int = 5,
    row_views: Sequence[str] = ("front", "right", "back"),
    out_dir: Optional[str | Path] = None,
) -> Dict[str, Any]:
    """Slice an R x C motion sheet into cells and estimate per-row ground baseline & character pixel height."""
    if len(row_views) != rows:
        raise ValueError(f"row_views length {len(row_views)} != rows {rows}")

    p = Path(image_path)
    with Image.open(p) as im:
        w, h = im.size
        cell_w = w // cols
        cell_h = h // rows
        cells: Dict[str, List[Dict[str, Any]]] = {}
        row_stats: Dict[str, Dict[str, float]] = {}

        out_path = Path(out_dir) if out_dir is not None else None
        if out_path is not None:
            out_path.mkdir(parents=True, exist_ok=True)

        for r_idx, vname in enumerate(row_views):
            y0 = r_idx * cell_h
            y1 = (r_idx + 1) * cell_h if r_idx < rows - 1 else h
            row_cells: List[Dict[str, Any]] = []
            bottoms: List[float] = []
            heights: List[float] = []

            for c_idx in range(cols):
                x0 = c_idx * cell_w
                x1 = (c_idx + 1) * cell_w if c_idx < cols - 1 else w
                crop = im.crop((x0, y0, x1, y1))
                mask = _fg_mask(crop)
                ys, xs = np.nonzero(mask)
                if len(ys) > 0:
                    bx0, by0, bx1, by1 = int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())
                    ch = float(by1 - by0 + 1)
                    bottoms.append(float(by1))
                    heights.append(ch)
                    bbox = [bx0, by0, bx1, by1]
                else:
                    bbox = None

                saved_path = None
                if out_path is not None:
                    cell_file = out_path / f"r{r_idx}_{vname}_c{c_idx}.png"
                    crop.save(cell_file)
                    saved_path = str(cell_file)

                row_cells.append({
                    "col": c_idx,
                    "bbox": bbox,
                    "fg_ratio": round(float(mask.mean()), 4),
                    "cell_size": [crop.size[0], crop.size[1]],
                    "path": saved_path,
                })

            cells[vname] = row_cells
            # Ground baseline is typically the lowest foot line (max y in standing frames, e.g. col 0 / col -1).
            y_gnd = float(max(bottoms)) if bottoms else float(cell_h - 1)
            h_px = float(np.median(heights)) if heights else float(cell_h * 0.75)
            row_stats[vname] = {"y_gnd_px": round(y_gnd, 2), "h_px": round(h_px, 2)}

    return {
        "image": str(p),
        "sheet_size": [w, h],
        "rows": rows,
        "cols": cols,
        "row_views": list(row_views),
        "row_stats": row_stats,
        "cells": cells,
    }


class ONNXRTMPOSEBackend:
    """Lazy-loading ONNX Runtime RTMPose-l (Halpe-26) 2D keypoint backend (CPU / CoreML)."""

    def __init__(self, model_path: str | Path):
        self.model_path = Path(model_path)
        self._session = None

    def _ensure_session(self):
        if self._session is None:
            import onnxruntime as ort  # type: ignore

            providers = [p for p in ("CoreMLExecutionProvider", "CPUExecutionProvider") if p in ort.get_available_providers()]
            self._session = ort.InferenceSession(str(self.model_path), providers=providers or ["CPUExecutionProvider"])
        return self._session

    def predict_cell(self, image: Image.Image) -> Dict[str, List[float]]:
        sess = self._ensure_session()
        inp_name = sess.get_inputs()[0].name
        resized = image.convert("RGB").resize((192, 256), Image.Resampling.BILINEAR)
        arr = (np.asarray(resized, dtype=np.float32) / 255.0 - np.array([0.485, 0.456, 0.406], dtype=np.float32)) / np.array(
            [0.229, 0.224, 0.225], dtype=np.float32
        )
        tensor = np.transpose(arr, (2, 0, 1))[None, ...].astype(np.float32)
        simcc_x, simcc_y = sess.run(None, {inp_name: tensor})[:2]
        x_idx = np.argmax(simcc_x[0], axis=-1) / 2.0 * (image.size[0] / 192.0)
        y_idx = np.argmax(simcc_y[0], axis=-1) / 2.0 * (image.size[1] / 256.0)
        halpe_names = [
            "nose", "eye_l", "eye_r", "ear_l", "ear_r", "shoulder_l", "shoulder_r",
            "elbow_l", "elbow_r", "wrist_l", "wrist_r", "hip_l", "hip_r",
            "knee_l", "knee_r", "ankle_l", "ankle_r", "head", "neck", "pelvis",
            "toe_l", "toe_r", "small_toe_l", "small_toe_r", "heel_l", "heel_r",
        ]
        out: Dict[str, List[float]] = {}
        for i, nm in enumerate(halpe_names[: len(x_idx)]):
            out[nm] = [float(x_idx[i]), float(y_idx[i]), 0.9]
        return out


class PrecomputedKeypointsBackend:
    """Deterministic keypoint backend for offline/CI or pre-verified 2D keypoint JSON."""

    def __init__(self, keypoints_by_view: Mapping[str, Sequence[Mapping[str, Sequence[float]]]]):
        self.keypoints_by_view = keypoints_by_view

    def get_all(self) -> Mapping[str, Sequence[Mapping[str, Sequence[float]]]]:
        return self.keypoints_by_view


def _vec(p0: Sequence[float], p1: Sequence[float]) -> np.ndarray:
    return np.array([float(p1[0]) - float(p0[0]), float(p1[1]) - float(p0[1])], dtype=np.float64)


def _limb_cosine_similarity(kp_a: Mapping[str, Sequence[float]], kp_b: Mapping[str, Sequence[float]]) -> float:
    pairs = [
        ("shoulder_l", "elbow_l"), ("elbow_l", "wrist_l"),
        ("shoulder_r", "elbow_r"), ("elbow_r", "wrist_r"),
        ("hip_l", "knee_l"), ("knee_l", "ankle_l"),
        ("hip_r", "knee_r"), ("knee_r", "ankle_r"),
    ]
    va: List[float] = []
    vb: List[float] = []
    for p0, p1 in pairs:
        if p0 in kp_a and p1 in kp_a and p0 in kp_b and p1 in kp_b:
            da = _vec(kp_a[p0], kp_a[p1])
            db = _vec(kp_b[p0], kp_b[p1])
            na = np.linalg.norm(da)
            nb = np.linalg.norm(db)
            if na > 1e-6 and nb > 1e-6:
                va.extend((da / na).tolist())
                vb.extend((db / nb).tolist())
    if len(va) < 4:
        return 0.0
    a = np.asarray(va, dtype=np.float64)
    b = np.asarray(vb, dtype=np.float64)
    denom = float(np.linalg.norm(a) * np.linalg.norm(b))
    return float(np.dot(a, b) / denom) if denom > 1e-12 else 0.0


def _facing_sign(kp: Mapping[str, Sequence[float]]) -> float:
    votes: List[float] = []
    for toe_k, heel_k in (("toe_r", "heel_r"), ("toe_l", "heel_l")):
        if toe_k in kp and heel_k in kp:
            dx = float(kp[toe_k][0]) - float(kp[heel_k][0])
            if abs(dx) > 2.0:
                votes.append(1.0 if dx > 0 else -1.0)
    if "nose" in kp and "pelvis" in kp:
        dx = float(kp["nose"][0]) - float(kp["pelvis"][0])
        if abs(dx) > 2.0:
            votes.append(1.0 if dx > 0 else -1.0)
    if not votes:
        return 0.0
    s = float(sum(votes))
    return 1.0 if s > 0 else (-1.0 if s < 0 else 0.0)


def diagnose_multiview_2d(
    keypoints_by_view: Mapping[str, Sequence[Mapping[str, Sequence[float]]]],
    h_px: float,
    profile_leak_shoulder_ratio: float = 0.08,
    profile_leak_cosine: float = 0.85,
    view_mismatch_height_frac: float = 0.08,
    reject_facing_flip: bool = True,
) -> Dict[str, Any]:
    """Run the 3 geometric AI bad-sheet detectors (Spec §5) across all columns."""
    front_cols = list(keypoints_by_view.get("front") or [])
    right_cols = list(keypoints_by_view.get("right") or [])
    n_cols = min(len(front_cols), len(right_cols))
    if n_cols == 0:
        raise ValueError("Both 'front' and 'right' views are required for multi-view diagnostics")

    h_px = max(float(h_px), 1.0)
    per_col: List[Dict[str, Any]] = []
    rejected = False
    rejection_reasons: List[str] = []

    facing_signs: List[float] = []
    for c in range(n_cols):
        f_kp = front_cols[c]
        r_kp = right_cols[c]
        flags: List[str] = []

        # 1. ROW1_PROFILE_LEAK
        sh_ratio = 1.0
        if "shoulder_l" in f_kp and "shoulder_r" in f_kp:
            sh_ratio = abs(float(f_kp["shoulder_l"][0]) - float(f_kp["shoulder_r"][0])) / h_px
        cos_sim = _limb_cosine_similarity(f_kp, r_kp)
        if sh_ratio < profile_leak_shoulder_ratio or cos_sim > profile_leak_cosine:
            flags.append("ROW1_PROFILE_LEAK")
            row1_weight = 0.0
        else:
            row1_weight = 1.0

        # 2. VIEW_MISMATCH (only meaningful when Row-1 wasn't already degraded, or check height epipolar error)
        y_diffs: List[float] = []
        for j in ("wrist_l", "wrist_r", "knee_l", "knee_r", "ankle_l", "ankle_r"):
            if j in f_kp and j in r_kp:
                y_diffs.append(abs(float(f_kp[j][1]) - float(r_kp[j][1])) / h_px)
        med_y_err = float(np.median(y_diffs)) if y_diffs else 0.0
        if med_y_err > view_mismatch_height_frac:
            flags.append("VIEW_MISMATCH")

        fs = _facing_sign(r_kp)
        facing_signs.append(fs)

        per_col.append({
            "col": c,
            "flags": flags,
            "row1_weight": row1_weight,
            "shoulder_ratio": round(sh_ratio, 4),
            "limb_cosine_sim": round(cos_sim, 4),
            "epipolar_y_err": round(med_y_err, 4),
            "side_facing_sign": fs,
        })

    # 3. FACING_FLIP on Row-2 (side view)
    nonzero_signs = [(i, s) for i, s in enumerate(facing_signs) if s != 0.0]
    for k in range(1, len(nonzero_signs)):
        prev_c, prev_s = nonzero_signs[k - 1]
        cur_c, cur_s = nonzero_signs[k]
        if prev_s != cur_s:
            per_col[cur_c]["flags"].append("FACING_FLIP")
            if reject_facing_flip:
                rejected = True
                rejection_reasons.append(f"Col {prev_c}->{cur_c}: side-view FACING_FLIP detected")

    return {
        "rejected": rejected,
        "rejection_reasons": rejection_reasons,
        "columns": per_col,
    }


def extract_motion_sheet(
    image_path: str | Path,
    keypoints_by_view: Optional[Mapping[str, Sequence[Mapping[str, Sequence[float]]]]] = None,
    rows: int = 3,
    cols: int = 5,
    row_views: Sequence[str] = ("front", "right", "back"),
    out_dir: Optional[str | Path] = None,
    onnx_model_path: Optional[str | Path] = None,
    **diag_kwargs: Any,
) -> Dict[str, Any]:
    """Full Station B1 extraction: slice sheet, obtain 2D keypoints, run 3-check bad-sheet gate."""
    sliced = slice_motion_sheet(image_path, rows=rows, cols=cols, row_views=row_views, out_dir=out_dir)

    if keypoints_by_view is None:
        if onnx_model_path is None:
            raise ValueError("Provide either keypoints_by_view or onnx_model_path for 2D pose inference")
        backend = ONNXRTMPOSEBackend(onnx_model_path)
        kp_map: Dict[str, List[Dict[str, List[float]]]] = {}
        with Image.open(image_path) as im:
            w, h = im.size
            cw, ch = w // cols, h // rows
            for r_idx, vname in enumerate(row_views):
                kp_map[vname] = []
                for c_idx in range(cols):
                    crop = im.crop((c_idx * cw, r_idx * ch, (c_idx + 1) * cw, (r_idx + 1) * ch))
                    kp_map[vname].append(backend.predict_cell(crop))
        keypoints_by_view = kp_map

    h_px = sliced["row_stats"]["right"]["h_px"]
    diag = diagnose_multiview_2d(keypoints_by_view, h_px=h_px, **diag_kwargs)

    result = {
        "station": "B1",
        "sheet": sliced,
        "keypoints": keypoints_by_view,
        "view_diagnostics": diag,
    }
    if out_dir is not None:
        out_p = Path(out_dir)
        out_p.mkdir(parents=True, exist_ok=True)
        (out_p / "b1_2d_extraction.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    return result


def main() -> None:
    parser = argparse.ArgumentParser(description="Station B1 Multi-View Motion Sheet Extractor")
    parser.add_argument("--image", required=True)
    parser.add_argument("--keypoints-json", default=None)
    parser.add_argument("--onnx-model", default=None)
    parser.add_argument("--rows", type=int, default=3)
    parser.add_argument("--cols", type=int, default=5)
    parser.add_argument("--out-dir", required=True)
    args = parser.parse_args()

    kp = json.loads(Path(args.keypoints_json).read_text(encoding="utf-8")) if args.keypoints_json else None
    res = extract_motion_sheet(
        args.image,
        keypoints_by_view=kp,
        rows=args.rows,
        cols=args.cols,
        out_dir=args.out_dir,
        onnx_model_path=args.onnx_model,
    )
    print(json.dumps({"station": "B1", "rejected": res["view_diagnostics"]["rejected"], "cols": len(res["view_diagnostics"]["columns"])}))


if __name__ == "__main__":
    main()
