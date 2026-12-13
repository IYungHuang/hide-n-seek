"""Station A1 Automated Input Gate: 4-view orthographic A-Pose sheet & attachment validation.

Pure numpy + PIL (zero bpy, zero OpenCV, zero project-specific imports).
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Dict, Iterable, List, Mapping, Optional, Sequence, Tuple, Union

import numpy as np
from PIL import Image

VIEW_NAMES = ("front", "right", "back", "left")
VALID_ATTACHMENT_CLASSES = ("rigid_socket", "semi_rigid_helper", "soft_body")


def extract_silhouette_mask(img: Image.Image, bg_threshold: float = 18.0) -> np.ndarray:
    """Return boolean foreground mask (H, W) from alpha channel or border-sampled neutral background."""
    rgba = img.convert("RGBA")
    arr = np.asarray(rgba, dtype=np.float32)
    alpha = arr[:, :, 3]
    # Use alpha if the image actually has transparency.
    if alpha.min() < 250.0 and alpha.max() > 10.0:
        return alpha > 128.0

    rgb = arr[:, :, :3]
    # Sample border pixels (top, bottom, left, right strips) to estimate studio background color.
    border = np.concatenate(
        [
            rgb[0, :, :],
            rgb[-1, :, :],
            rgb[:, 0, :],
            rgb[:, -1, :],
        ],
        axis=0,
    )
    bg = np.median(border, axis=0)
    dist = np.linalg.norm(rgb - bg[None, None, :], axis=2)
    return dist > bg_threshold


def _split_four_view_composite(img: Image.Image) -> Dict[str, Image.Image]:
    w, h = img.size
    if w < 4 or h < 4:
        raise ValueError(f"Composite 4-view image too small: {w}x{h}")
    col_w = w // 4
    views: Dict[str, Image.Image] = {}
    for idx, name in enumerate(VIEW_NAMES):
        x0 = idx * col_w
        x1 = (idx + 1) * col_w if idx < 3 else w
        views[name] = img.crop((x0, 0, x1, h))
    return views


def _load_views(
    image_or_paths: Union[str, Path, Sequence[Union[str, Path]], Mapping[str, Union[str, Path]]]
) -> Dict[str, Image.Image]:
    if isinstance(image_or_paths, (str, Path)):
        p = Path(image_or_paths)
        with Image.open(p) as im:
            return _split_four_view_composite(im.copy())
    if isinstance(image_or_paths, Mapping):
        missing = [v for v in VIEW_NAMES if v not in image_or_paths]
        if missing:
            raise ValueError(f"Missing required view keys: {missing}")
        return {v: Image.open(Path(image_or_paths[v])).convert("RGBA") for v in VIEW_NAMES}
    paths = list(image_or_paths)
    if len(paths) != 4:
        raise ValueError(f"Expected 4 view paths (front, right, back, left), got {len(paths)}")
    return {v: Image.open(Path(p)).convert("RGBA") for v, p in zip(VIEW_NAMES, paths)}


def _bbox_from_mask(mask: np.ndarray) -> Optional[Tuple[int, int, int, int]]:
    ys, xs = np.nonzero(mask)
    if len(ys) == 0:
        return None
    return int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())


def _centered_flip_iou(mask: np.ndarray) -> float:
    bbox = _bbox_from_mask(mask)
    if bbox is None:
        return 0.0
    x0, y0, x1, y1 = bbox
    crop = mask[y0 : y1 + 1, x0 : x1 + 1]
    flipped = np.fliplr(crop)
    inter = np.logical_and(crop, flipped).sum()
    union = np.logical_or(crop, flipped).sum()
    return float(inter) / float(max(union, 1))


def _has_separated_legs(mask: np.ndarray, y0: int, y1: int) -> Tuple[bool, float]:
    """Verify two distinct leg foreground runs exist in the 15%-35% height band above foot bottom."""
    h_px = y1 - y0 + 1
    if h_px < 20:
        return False, 0.0
    # In image coords, y1 is foot bottom, y0 is head top.
    row_lo = max(0, int(y1 - 0.35 * h_px))
    row_hi = min(mask.shape[0] - 1, int(y1 - 0.15 * h_px))
    if row_hi <= row_lo:
        return False, 0.0

    two_run_rows = 0
    total_rows = 0
    for r in range(row_lo, row_hi + 1):
        row = mask[r]
        if not row.any():
            continue
        total_rows += 1
        # Count contiguous True runs separated by at least 2 False pixels.
        padded = np.concatenate([[False], row, [False]])
        starts = np.where(~padded[:-1] & padded[1:])[0]
        ends = np.where(padded[:-1] & ~padded[1:])[0]
        # Merge runs separated by <= 1 px noise.
        merged_runs = 0
        prev_end = None
        for s, e in zip(starts, ends):
            if (e - s) < 2:
                continue
            if prev_end is not None and (s - prev_end) <= 1:
                prev_end = e
                continue
            merged_runs += 1
            prev_end = e
        if merged_runs >= 2:
            two_run_rows += 1

    ratio = float(two_run_rows) / float(max(total_rows, 1))
    return ratio >= 0.50, ratio


def validate_four_view_sheet(
    image_or_paths: Union[str, Path, Sequence[Union[str, Path]], Mapping[str, Union[str, Path]]],
    out_dir: Optional[Union[str, Path]] = None,
    symmetric: bool = True,
    max_height_err: float = 0.025,
    min_symmetry_iou: float = 0.85,
    min_arm_span_ratio: float = 0.50,
    max_arm_span_ratio: float = 1.25,
) -> Dict[str, Any]:
    """Validate a 4-view orthographic A-Pose base-body sheet (Front, Right, Back, Left)."""
    views = _load_views(image_or_paths)
    failures: List[str] = []
    view_metrics: Dict[str, Dict[str, Any]] = {}

    head_ys: List[float] = []
    foot_ys: List[float] = []
    heights: List[float] = []

    for vname in VIEW_NAMES:
        im = views[vname]
        w, h = im.size
        mask = extract_silhouette_mask(im)
        fg_ratio = float(mask.mean())
        bbox = _bbox_from_mask(mask)

        if bbox is None or fg_ratio < 0.04 or fg_ratio > 0.85:
            failures.append(f"[{vname}] Foreground ratio {fg_ratio:.4f} outside [0.04, 0.85]")
            view_metrics[vname] = {"fg_ratio": round(fg_ratio, 4), "bbox": None}
            continue

        x0, y0, x1, y1 = bbox
        # Edge clipping check on top/bottom borders.
        if y0 == 0 or y1 == (h - 1):
            failures.append(f"[{vname}] Silhouette clipped at vertical image border (y0={y0}, y1={y1}, h={h})")

        h_px = float(y1 - y0 + 1)
        w_px = float(x1 - x0 + 1)
        head_ys.append(float(y0) / float(h))
        foot_ys.append(float(y1) / float(h))
        heights.append(h_px / float(h))

        metrics: Dict[str, Any] = {
            "width": w,
            "height": h,
            "fg_ratio": round(fg_ratio, 4),
            "bbox": [x0, y0, x1, y1],
            "aspect_wh": round(w_px / max(h_px, 1.0), 4),
        }

        if vname in ("front", "back") and symmetric:
            iou = _centered_flip_iou(mask)
            metrics["symmetry_iou"] = round(iou, 4)
            if iou < min_symmetry_iou:
                failures.append(f"[{vname}] Horizontal symmetry IoU {iou:.3f} < {min_symmetry_iou:.3f}")

        if vname == "front":
            span = w_px / max(h_px, 1.0)
            metrics["arm_span_ratio"] = round(span, 4)
            if not (min_arm_span_ratio <= span <= max_arm_span_ratio):
                failures.append(
                    f"[front] A-Pose arm span ratio {span:.3f} outside [{min_arm_span_ratio:.2f}, {max_arm_span_ratio:.2f}]"
                )
            legs_ok, legs_ratio = _has_separated_legs(mask, y0, y1)
            metrics["separated_legs_ratio"] = round(legs_ratio, 4)
            if not legs_ok:
                failures.append(
                    f"[front] Lower legs fused / missing inner gap (two-run row ratio {legs_ratio:.2f} < 0.50)"
                )

        view_metrics[vname] = metrics

    if len(heights) == 4:
        mean_h = float(np.mean(heights))
        head_spread = float(max(head_ys) - min(head_ys)) / max(mean_h, 1e-6)
        foot_spread = float(max(foot_ys) - min(foot_ys)) / max(mean_h, 1e-6)
        height_spread = float(max(heights) - min(heights)) / max(mean_h, 1e-6)
        if head_spread > max_height_err:
            failures.append(f"Head-top Y misalignment across 4 views: {head_spread:.4f} > {max_height_err:.4f}")
        if foot_spread > max_height_err:
            failures.append(f"Foot-bottom Y misalignment across 4 views: {foot_spread:.4f} > {max_height_err:.4f}")
        if height_spread > max_height_err:
            failures.append(f"Total height spread across 4 views: {height_spread:.4f} > {max_height_err:.4f}")
        alignment = {
            "head_spread": round(head_spread, 4),
            "foot_spread": round(foot_spread, 4),
            "height_spread": round(height_spread, 4),
        }
    else:
        alignment = {"head_spread": None, "foot_spread": None, "height_spread": None}

    report: Dict[str, Any] = {
        "station": "A1",
        "passed": len(failures) == 0,
        "failures": failures,
        "alignment": alignment,
        "views": view_metrics,
    }

    if out_dir is not None:
        out_path = Path(out_dir)
        out_path.mkdir(parents=True, exist_ok=True)
        # Write normalized equal-size PNGs for downstream A2 multi-view generation.
        target_h = max(im.size[1] for im in views.values())
        target_w = max(im.size[0] for im in views.values())
        for vname, im in views.items():
            if im.size != (target_w, target_h):
                canvas = Image.new("RGBA", (target_w, target_h), (128, 128, 128, 255))
                ox = (target_w - im.size[0]) // 2
                oy = (target_h - im.size[1]) // 2
                canvas.paste(im, (ox, oy))
                canvas.save(out_path / f"{vname}.png")
            else:
                im.save(out_path / f"{vname}.png")
        (out_path / "a1_report.json").write_text(json.dumps(report, indent=2), encoding="utf-8")

    return report


def validate_attachment_specs(
    attachments: Sequence[Mapping[str, Any]],
    canonical_sockets: Iterable[str],
    base_dir: Optional[Union[str, Path]] = None,
) -> Dict[str, Any]:
    """Validate separate attachment entries against canonical socket & image requirements."""
    valid_sockets = set(canonical_sockets)
    failures: List[str] = []
    seen_ids = set()
    checked: List[Dict[str, Any]] = []

    for idx, att in enumerate(attachments):
        att_id = str(att.get("id", "")).strip()
        cls = str(att.get("class", "")).strip()
        socket = str(att.get("socket", "")).strip()

        if not att_id:
            failures.append(f"Attachment[{idx}] missing non-empty 'id'")
        elif att_id in seen_ids:
            failures.append(f"Duplicate attachment id '{att_id}'")
        seen_ids.add(att_id)

        if cls not in VALID_ATTACHMENT_CLASSES:
            failures.append(f"[{att_id or idx}] Invalid class '{cls}' (expected {VALID_ATTACHMENT_CLASSES})")
        if socket not in valid_sockets:
            failures.append(f"[{att_id or idx}] Unknown canonical socket '{socket}'")

        scale_m = att.get("scale_m")
        if scale_m is not None:
            try:
                if float(scale_m) <= 0.0:
                    failures.append(f"[{att_id or idx}] scale_m must be > 0, got {scale_m}")
            except (TypeError, ValueError):
                failures.append(f"[{att_id or idx}] scale_m is not numeric: {scale_m}")

        img_path = att.get("image")
        fg_ratio = None
        if img_path:
            p = Path(img_path)
            if not p.is_absolute() and base_dir is not None:
                p = Path(base_dir) / p
            if not p.exists():
                failures.append(f"[{att_id or idx}] Attachment image not found: {p}")
            else:
                with Image.open(p) as im:
                    mask = extract_silhouette_mask(im)
                    fg_ratio = round(float(mask.mean()), 4)
                    if fg_ratio < 0.02 or fg_ratio > 0.92:
                        failures.append(f"[{att_id or idx}] Attachment silhouette ratio {fg_ratio} outside [0.02, 0.92]")

        checked.append({"id": att_id, "class": cls, "socket": socket, "fg_ratio": fg_ratio})

    return {
        "passed": len(failures) == 0,
        "count": len(attachments),
        "failures": failures,
        "attachments": checked,
    }
