"""Option B Formal Industrial Hybrid Character Builder.

Combines:
- Body 2K PBR material (Smart UV + floor-shadow-cleaned 4-view projection + 3D cKDTree fill)
- Dedicated HeadHands 2K PBR material (Taubin de-stepped high-res head + seamless cylindrical
  UV + 1K front portrait registration + Catmull-Clark 5-finger hands with skin-matched PBR)
- 3D facial micro-relief + procedural facial BlendShapes (Blink_L, Blink_R, Jaw_Open, Brow_Frown)
"""

from __future__ import annotations

import argparse
import json
import math
import subprocess
import sys
import time
from pathlib import Path
from typing import Any, Dict, List, Optional, Sequence, Tuple

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tools.character_factory.pipeline_a import multiview_project_bake as mpb


def _smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / max(edge1 - edge0, 1e-6), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _taubin_smooth_head_vertices(mesh_obj: Any, z_neck: float, height_m: float, iters: int = 12) -> int:
    """Volume-preserving Taubin smoothing (lambda=+0.50, mu=-0.52) on Head vertices to erase voxel steps."""
    import bmesh

    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bm.verts.ensure_lookup_table()

    z_cut = z_neck + 0.010 * height_m
    head_set = {
        v.index for v in bm.verts
        if v.co.z >= z_cut and abs(v.co.x) <= 0.22 * height_m
    }
    if not head_set:
        bm.free()
        return 0

    adj: Dict[int, List[int]] = {}
    for v_idx in head_set:
        v = bm.verts[v_idx]
        nbrs = [e.other_vert(v).index for e in v.link_edges]
        # Skip boundary vertices connecting to non-head neck verts
        if nbrs and all(n in head_set for n in nbrs):
            adj[v_idx] = nbrs

    coords = np.array([v.co[:] for v in bm.verts], dtype=np.float64)
    for _ in range(iters):
        for factor in (0.50, -0.52):
            nxt = coords.copy()
            for v_idx, nbrs in adj.items():
                avg = coords[nbrs].mean(axis=0)
                nxt[v_idx] = coords[v_idx] + factor * (avg - coords[v_idx])
            coords = nxt

    for v_idx in adj:
        bm.verts[v_idx].co = tuple(coords[v_idx])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()
    return len(adj)


def _unwrap_head_abf_uv(
    mesh_obj: Any,
    z_neck: float,
    height_m: float,
    head_mat_idx: int = 1,
    full_atlas: bool = False,
) -> None:
    """Assign clean 2-island (Front-Face + Back-Head) ANGLE_BASED UV to Head faces on slot 1."""
    import bpy
    import bmesh

    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    head_pts = [
        v.co for v in bm.verts
        if v.co.z >= z_neck and abs(v.co.x) <= 0.22 * height_m
    ]
    if not head_pts:
        bm.free()
        return
    cy_h = float(np.mean([p.y for p in head_pts]))

    for e in bm.edges:
        e.seam = False

    y_split = cy_h + 0.015 * height_m
    front_head_faces = set()
    back_head_faces = set()
    for f in bm.faces:
        if f.material_index == head_mat_idx and f.calc_center_median().z >= z_neck - 0.02 * height_m:
            if f.calc_center_median().y <= y_split:
                front_head_faces.add(f.index)
            else:
                back_head_faces.add(f.index)
    head_face_indices = front_head_faces | back_head_faces

    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj

    for face_group in (front_head_faces, back_head_faces):
        if not face_group:
            continue
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.context.tool_settings.mesh_select_mode = (False, False, True)
        bpy.ops.mesh.select_all(action="DESELECT")
        bpy.ops.object.mode_set(mode="OBJECT")
        for p in mesh_obj.data.polygons:
            if p.index in face_group:
                p.select = True
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.004)
        bpy.ops.object.mode_set(mode="OBJECT")

    # Pack both islands cleanly together
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)
    bpy.ops.mesh.select_all(action="DESELECT")
    bpy.ops.object.mode_set(mode="OBJECT")
    for p in mesh_obj.data.polygons:
        if p.index in head_face_indices:
            p.select = True
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.pack_islands(rotate=True, margin=0.006)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Remap Head UVs from [0, 1]^2 into [0.03, 0.97] x [0.03..0.97] (full_atlas) or [0.32..0.97]
    v_lo = 0.03 if full_atlas else 0.32
    v_span = 0.94 if full_atlas else 0.65
    uv_data = mesh_obj.data.uv_layers.active.data
    head_loops = [li for p in mesh_obj.data.polygons if p.index in head_face_indices for li in p.loop_indices]
    if head_loops:
        us = [uv_data[li].uv.x for li in head_loops]
        vs = [uv_data[li].uv.y for li in head_loops]
        u_min, u_max = min(us), max(us)
        v_min, v_max = min(vs), max(vs)
        su = max(u_max - u_min, 1e-5)
        sv = max(v_max - v_min, 1e-5)
        for li in head_loops:
            nu = (uv_data[li].uv.x - u_min) / su
            nv = (uv_data[li].uv.y - v_min) / sv
            uv_data[li].uv.x = 0.03 + nu * 0.94
            uv_data[li].uv.y = v_lo + nv * v_span


def _register_and_project_portrait(
    front_crop_path: Path,
    portrait_path: Path,
    pos: np.ndarray,
    nrm: np.ndarray,
    uv_mask: np.ndarray,
    bounds_min: Sequence[float],
    bounds_max: Sequence[float],
    height_m: float,
    albedo: np.ndarray,
) -> Tuple[np.ndarray, Dict[str, Any]]:
    """Register 1K front portrait to front_crop head bbox via NCC and project onto frontal head."""
    from PIL import Image
    from scipy import ndimage

    rgb_f, fg_f, (fx0, fy0, fx1, fy1) = mpb._extract_fg_and_bbox(front_crop_path)
    rgb_p, fg_p, (px0, py0, px1, py1) = mpb._extract_fg_and_bbox(portrait_path)

    min_x, _, min_z = [float(v) for v in bounds_min]
    max_x, _, max_z = [float(v) for v in bounds_max]
    span_x = max(max_x - min_x, 1e-5)
    span_z = max(max_z - min_z, 1e-5)

    # Crop head/face core from front_crop (top 16% of full-body foreground height)
    fh, fw = rgb_f.shape[:2]
    f_head_h = int(0.16 * (fy1 - fy0 + 1))
    hy0, hy1 = fy0, min(fh - 1, fy0 + f_head_h)
    head_fg = fg_f[hy0:hy1 + 1, fx0:fx1 + 1]
    h_xs = np.nonzero(head_fg)[1]
    hx0 = fx0 + int(h_xs.min())
    hx1 = fx0 + int(h_xs.max())

    # Corresponding head/face core in 1K bust portrait (top 55% of portrait fg height)
    p_fg_h = py1 - py0 + 1
    py_head1 = min(rgb_p.shape[0] - 1, py0 + int(0.55 * p_fg_h))
    p_head_fg = fg_p[py0:py_head1 + 1, px0:px1 + 1]
    ph_xs = np.nonzero(p_head_fg)[1]
    px_h0 = px0 + int(ph_xs.min()) if len(ph_xs) else px0
    px_h1 = px0 + int(ph_xs.max()) if len(ph_xs) else px1

    def _gray_crop(rgb_arr: np.ndarray, box: Tuple[int, int, int, int], size: Tuple[int, int]) -> np.ndarray:
        x0, y0, x1, y1 = box
        im = Image.fromarray((np.clip(rgb_arr[y0:y1 + 1, x0:x1 + 1], 0, 1) * 255).astype(np.uint8))
        im = im.resize(size, Image.Resampling.BILINEAR).convert("L")
        g = np.asarray(im, dtype=np.float32)
        g = (g - g.mean()) / max(float(g.std()), 1e-4)
        return g

    g_ref = _gray_crop(rgb_f, (hx0, hy0, hx1, hy1), (64, 64))
    p_w = max(px_h1 - px_h0 + 1, 16)
    p_h = max(py_head1 - py0 + 1, 16)

    best_ncc = -1.0
    best_box = (px_h0, py0, px_h1, py_head1)
    for sc_x in (0.90, 0.96, 1.00, 1.04, 1.10):
        for sc_y in (0.85, 0.92, 1.00, 1.08, 1.15):
            cw = int(p_w * sc_x)
            ch = int(p_h * sc_y)
            cx = 0.5 * (px_h0 + px_h1)
            for dx_f in (-0.06, -0.03, 0.0, 0.03, 0.06):
                for dy_f in (-0.12, -0.08, -0.04, 0.0, 0.04, 0.08, 0.12):
                    bx0 = max(0, int(cx + dx_f * p_w - 0.5 * cw))
                    bx1 = min(rgb_p.shape[1] - 1, bx0 + cw)
                    by0 = max(0, int(py0 + dy_f * p_h))
                    by1 = min(rgb_p.shape[0] - 1, by0 + ch)
                    if bx1 <= bx0 + 8 or by1 <= by0 + 8:
                        continue
                    g_p = _gray_crop(rgb_p, (bx0, by0, bx1, by1), (64, 64))
                    ncc = float(np.mean(g_ref * g_p))
                    if ncc > best_ncc:
                        best_ncc = ncc
                        best_box = (bx0, by0, bx1, by1)

    bx0, by0, bx1, by1 = best_box
    ih, iw = rgb_p.shape[:2]

    # Map head 3D (px, pz) -> normalized coords inside front_crop head bbox -> best_box in 1K portrait
    px = pos[:, :, 0]
    pz = pos[:, :, 2]
    u_full = (fx0 + np.clip((px - min_x) / span_x, 0.0, 1.0) * (fx1 - fx0))
    v_full = (fy0 + np.clip((max_z - pz) / span_z, 0.0, 1.0) * (fy1 - fy0))

    u_head_norm = np.clip((u_full - hx0) / max(float(hx1 - hx0), 1.0), 0.0, 1.0)
    v_head_norm = np.clip((v_full - hy0) / max(float(hy1 - hy0), 1.0), 0.0, 1.0)

    u_img = (bx0 + u_head_norm * (bx1 - bx0)) / max(iw - 1, 1)
    v_img = (by0 + v_head_norm * (by1 - by0)) / max(ih - 1, 1)

    fg_eroded = ndimage.binary_erosion(fg_p, iterations=2).astype(np.float32)
    fg_s = mpb._sample_bilinear(fg_eroded, u_img, v_img)
    rgb_s = mpb._sample_bilinear(rgb_p, u_img, v_img)

    # Front-locked blend on head region (z >= 0.78 * H)
    in_head = uv_mask & (pz >= 0.78 * height_m) & (np.abs(px) <= 0.24 * height_m)
    front_facing = np.clip(-nrm[:, :, 1], 0.0, 1.0)
    w_port = _smoothstep(0.02, 0.38, front_facing) * (fg_s > 0.5).astype(np.float32) * in_head.astype(np.float32)
    # Lock inner facial oval (eyes/nose/mouth/chin) 100% to 1K portrait so under-eyelid & nostril normals never drop out
    inner_face = in_head & (np.abs(px) < 0.065 * height_m) & (pz > 0.84 * height_m) & (pz < 0.955 * height_m) & (pos[:, :, 1] < 0.015 * height_m)
    w_port = np.where(inner_face & (fg_s > 0.5), 1.0, w_port)

    out = albedo * (1.0 - w_port[..., None]) + rgb_s * w_port[..., None]

    # Suppress side-view facial skin bleed onto dark outer veil/hair (|px| > 0.068*H where front is dark)
    front_luma = 0.2126 * rgb_s[:, :, 0] + 0.7152 * rgb_s[:, :, 1] + 0.0722 * rgb_s[:, :, 2]
    out_luma = 0.2126 * out[:, :, 0] + 0.7152 * out[:, :, 1] + 0.0722 * out[:, :, 2]
    outer_veil_bleed = (
        in_head
        & (np.abs(px) > 0.068 * height_m)
        & (fg_s > 0.5)
        & (front_luma < 0.22)
        & (out[:, :, 0] > out[:, :, 1] + 0.025)
        & (out_luma > 0.32)
    )
    if outer_veil_bleed.any():
        out[outer_veil_bleed] = rgb_s[outer_veil_bleed]

    return out, {
        "portrait_ncc": round(best_ncc, 4),
        "portrait_px_applied": int((w_port > 0.1).sum()),
        "veil_bleed_cleaned_px": int(outer_veil_bleed.sum()),
    }


def _synthesize_hand_pbr(
    albedo: np.ndarray,
    roughness: np.ndarray,
    metallic: np.ndarray,
    pos: np.ndarray,
    nrm: np.ndarray,
    uv_mask: np.ndarray,
    ao: np.ndarray,
    curv: np.ndarray,
    height_m: float,
) -> Tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Synthesize skin-matched Albedo, Roughness, and subtle nail/knuckle shading for grafted 5-finger hands."""
    res_h, res_w = albedo.shape[:2]
    px = pos[:, :, 0]
    pz = pos[:, :, 2]

    # Sample exposed lit facial skin RGB (exclude dark hair, eyebrows, and eye-bag shadows)
    luma_alb = 0.2126 * albedo[:, :, 0] + 0.7152 * albedo[:, :, 1] + 0.0722 * albedo[:, :, 2]
    face_skin = (
        uv_mask
        & (np.abs(px) < 0.055 * height_m)
        & (pz > 0.86 * height_m)
        & (pz < 0.935 * height_m)
        & (-nrm[:, :, 1] > 0.55)
        & (albedo[:, :, 0] > albedo[:, :, 1] + 0.02)
        & (luma_alb > 0.38)
    )
    if face_skin.sum() >= 50:
        base_skin = np.percentile(albedo[face_skin], 68, axis=0).astype(np.float32)
    else:
        base_skin = np.array([0.66, 0.50, 0.43], dtype=np.float32)

    # Hand UV region in top-down image coords: UV v in [0.03..0.29] -> img row y in [0.71..0.97], u > 0.34
    yy, xx = np.mgrid[0:res_h, 0:res_w]
    u_coord = xx / float(max(res_w - 1, 1))
    v_uv = 1.0 - (yy / float(max(res_h - 1, 1)))
    hand_mask = uv_mask & (v_uv < 0.31) & (u_coord > 0.34)
    if not hand_mask.any():
        return albedo, roughness, metallic

    # Dorsal vs palmar split within each hand UV box ([0.03..0.29] -> mid ~0.16)
    is_dorsal = v_uv > 0.16
    hand_col = np.broadcast_to(base_skin, (res_h, res_w, 3)).copy()
    # Palmar slightly warmer/lighter; dorsal knuckles modulated by curvature & AO
    palm_tint = np.clip(base_skin * np.array([1.06, 1.01, 0.99], dtype=np.float32), 0.03, 0.80)
    hand_col[~is_dorsal] = palm_tint

    # Subtle rosy blush on knuckles / fingertips (curv > 0.54)
    knuckle = np.clip((curv - 0.52) * 2.2, 0.0, 1.0)
    blush = np.array([0.04, -0.02, -0.02], dtype=np.float32)
    hand_col = np.clip(hand_col + knuckle[..., None] * blush[None, None, :], 0.03, 0.80)
    # Soft AO crevice darkening between fingers
    ao_mod = 0.72 + 0.28 * ao
    hand_col = np.clip(hand_col * ao_mod[..., None], 0.03, 0.80)

    out_alb = albedo.copy()
    out_alb[hand_mask] = hand_col[hand_mask]
    out_rgh = roughness.copy()
    out_rgh[hand_mask] = np.clip(0.56 - (curv[hand_mask] - 0.5) * 0.10, 0.35, 0.78)
    out_met = metallic.copy()
    out_met[hand_mask] = 0.0
    return out_alb, out_rgh, out_met


def _lock_native_front_head(
    front_crop_path: Path,
    pos: np.ndarray,
    nrm: np.ndarray,
    uv_mask: np.ndarray,
    bounds_min: Sequence[float],
    bounds_max: Sequence[float],
    height_m: float,
    albedo: np.ndarray,
) -> Tuple[np.ndarray, Dict[str, Any]]:
    """Lock inner facial oval to native 4K front_crop.png and clean outer veil side-bleed."""
    from scipy import ndimage

    rgb_f, fg_f, (fx0, fy0, fx1, fy1) = mpb._extract_fg_and_bbox(front_crop_path)
    ih, iw = rgb_f.shape[:2]
    min_x, _, min_z = [float(v) for v in bounds_min]
    max_x, _, max_z = [float(v) for v in bounds_max]
    span_x = max(max_x - min_x, 1e-5)
    span_z = max(max_z - min_z, 1e-5)

    px = pos[:, :, 0]
    pz = pos[:, :, 2]
    u_img = (fx0 + np.clip((px - min_x) / span_x, 0.0, 1.0) * (fx1 - fx0)) / max(iw - 1, 1)
    v_img = (fy0 + np.clip((max_z - pz) / span_z, 0.0, 1.0) * (fy1 - fy0)) / max(ih - 1, 1)

    fg_eroded = ndimage.binary_erosion(fg_f, iterations=4).astype(np.float32)
    fg_soft = ndimage.gaussian_filter(fg_eroded, sigma=3.5)
    fg_s = np.clip((mpb._sample_bilinear(fg_soft, u_img, v_img) - 0.15) / 0.75, 0.0, 1.0)
    rgb_s = mpb._sample_bilinear(rgb_f, u_img, v_img)

    in_head = uv_mask & (pz >= 0.78 * height_m) & (np.abs(px) <= 0.24 * height_m)
    neck_w = _smoothstep(0.77 * height_m, 0.82 * height_m, pz)
    front_w = _smoothstep(0.12, 0.58, np.clip(-nrm[:, :, 1], 0.0, 1.0))
    front_half_w = _smoothstep(0.04 * height_m, -0.01 * height_m, pos[:, :, 1])
    w_lock = neck_w * front_w * front_half_w * fg_s * uv_mask.astype(np.float32)

    out = albedo * (1.0 - w_lock[..., None]) + rgb_s * w_lock[..., None]

    front_luma = 0.2126 * rgb_s[:, :, 0] + 0.7152 * rgb_s[:, :, 1] + 0.0722 * rgb_s[:, :, 2]
    out_luma = 0.2126 * out[:, :, 0] + 0.7152 * out[:, :, 1] + 0.0722 * out[:, :, 2]
    outer_veil_bleed = (
        in_head
        & (np.abs(px) > 0.068 * height_m)
        & (fg_s > 0.5)
        & (front_luma < 0.22)
        & (out[:, :, 0] > out[:, :, 1] + 0.025)
        & (out_luma > 0.32)
    )
    if outer_veil_bleed.any():
        out[outer_veil_bleed] = rgb_s[outer_veil_bleed]

    return out, {
        "native_front_px_applied": int((w_lock > 0.1).sum()),
        "veil_bleed_cleaned_px": int(outer_veil_bleed.sum()),
    }


def project_hybrid_pbr(
    out_dir: Path,
    views_dir: Path,
    meta: Dict[str, Any],
    height_m: float,
    face_portrait: Optional[Path] = None,
    has_swapped_hands: bool = True,
) -> Dict[str, Any]:
    """Project 2K PBR textures for both Body (slot 0) and HeadHands (slot 1)."""
    from PIL import Image
    from scipy import ndimage

    body_dir = out_dir / "body_pbr"
    hh_dir = out_dir / "headhands_pbr"

    body_rep = mpb.project_four_views_to_pbr(
        body_dir,
        views_dir,
        meta["bounds_min"],
        meta["bounds_max"],
        height_m,
        enable_miner_buckle=False,
    )

    # HeadHands base 4-view projection
    hh_rep = mpb.project_four_views_to_pbr(
        hh_dir,
        views_dir,
        meta["bounds_min"],
        meta["bounds_max"],
        height_m,
        enable_miner_buckle=False,
    )

    pos = np.flipud(np.load(hh_dir / "pos_world.npy"))
    nrm = np.flipud(np.load(hh_dir / "norm_world.npy"))
    nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=2, keepdims=True), 1e-6)
    uv_mask = np.flipud(np.load(hh_dir / "uv_mask.npy") > 0.5)

    with Image.open(hh_dir / "Albedo.png") as im:
        alb = np.asarray(im.convert("RGB"), dtype=np.float32) / 255.0
    with Image.open(hh_dir / "Roughness.png") as im:
        rgh = np.asarray(im.convert("L"), dtype=np.float32) / 255.0
    with Image.open(hh_dir / "Metallic.png") as im:
        met = np.asarray(im.convert("L"), dtype=np.float32) / 255.0
    with Image.open(hh_dir / "AO.png") as im:
        ao = np.asarray(im.convert("L"), dtype=np.float32) / 255.0
    with Image.open(hh_dir / "Curvature.png") as im:
        curv = np.asarray(im.convert("L"), dtype=np.float32) / 255.0

    portrait_rep: Dict[str, Any] = {}
    front_crop = views_dir / "front_crop.png"
    if not front_crop.exists():
        front_crop = views_dir / "front.png"
    if face_portrait and face_portrait.exists():
        alb, portrait_rep = _register_and_project_portrait(
            front_crop, face_portrait, pos, nrm, uv_mask,
            meta["bounds_min"], meta["bounds_max"], height_m, alb,
        )

    if has_swapped_hands:
        alb, rgh, met = _synthesize_hand_pbr(alb, rgh, met, pos, nrm, uv_mask, ao, curv, height_m)

    def _dilate(arr: np.ndarray, mask: np.ndarray, margin_px: int = 16) -> np.ndarray:
        out = arr.copy()
        _, idx = ndimage.distance_transform_edt(~mask, return_indices=True)
        dist = ndimage.distance_transform_edt(~mask)
        pad = (~mask) & (dist <= margin_px)
        out[pad] = arr[idx[0][pad], idx[1][pad]]
        return out

    alb_pad = _dilate(alb, uv_mask)
    rgh_pad = _dilate(rgh, uv_mask)
    met_pad = _dilate(met, uv_mask)
    Image.fromarray((np.clip(alb_pad, 0, 1) * 255).astype(np.uint8), mode="RGB").save(hh_dir / "Albedo.png")
    Image.fromarray((np.clip(rgh_pad, 0, 1) * 255).astype(np.uint8), mode="L").save(hh_dir / "Roughness.png")
    Image.fromarray((np.clip(met_pad, 0, 1) * 255).astype(np.uint8), mode="L").save(hh_dir / "Metallic.png")

    nrm_geo_path = hh_dir / "Normal_geo.png"
    src_nrm = nrm_geo_path if nrm_geo_path.exists() else (hh_dir / "Normal.png")
    if src_nrm.exists():
        with Image.open(src_nrm) as nm:
            nrm_geo = np.asarray(nm.convert("RGB"), dtype=np.float32) / 255.0
        nrm_micro = mpb._blend_micro_normal_from_albedo(nrm_geo, alb_pad, uv_mask, strength=1.35)
        nrm_pad = _dilate(nrm_micro, uv_mask)
        Image.fromarray((np.clip(nrm_pad, 0, 1) * 255).astype(np.uint8), mode="RGB").save(hh_dir / "Normal.png")

    return {"body": body_rep, "headhands": hh_rep, "portrait": portrait_rep}


def run_blender_hybrid_bake(
    source_fbx: Path,
    out_dir: Path,
    character_id: str,
    height_m: float,
    body_target_faces: int = 26000,
    resolution: int = 2048,
    auto_orient: bool = True,
    head_mesh: Optional[Path] = None,
    swap_hands: bool = True,
) -> Dict[str, Any]:
    import bpy
    import bmesh
    from mathutils import Vector
    from tools.character_factory.pipeline_a import hand_swap

    t0 = time.perf_counter()
    out_dir.mkdir(parents=True, exist_ok=True)
    body_dir = out_dir / "body_pbr"
    hh_dir = out_dir / "headhands_pbr"
    body_dir.mkdir(parents=True, exist_ok=True)
    hh_dir.mkdir(parents=True, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    if source_fbx.suffix.lower() in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=str(source_fbx))
    else:
        bpy.ops.import_scene.fbx(filepath=str(source_fbx))

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    high = max(meshes, key=lambda o: len(o.data.vertices))
    for o in list(bpy.data.objects):
        if o != high:
            bpy.data.objects.remove(o, do_unlink=True)
    high.name = f"{character_id}_SourceHigh"

    bpy.context.view_layer.objects.active = high
    high.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bb = [high.matrix_world @ Vector(c) for c in high.bound_box]
    sf = height_m / max(max(v.z for v in bb) - min(v.z for v in bb), 1e-4)
    high.scale = (sf, sf, sf)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bb = [high.matrix_world @ Vector(c) for c in high.bound_box]
    cx = 0.5 * (min(v.x for v in bb) + max(v.x for v in bb))
    cy = 0.5 * (min(v.y for v in bb) + max(v.y for v in bb))
    min_z = min(v.z for v in bb)
    high.location = (-cx, -cy, -min_z)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    if auto_orient:
        ys_foot = [v.co.y for v in high.data.vertices if v.co.z < 0.08 * height_m]
        if ys_foot and abs(max(ys_foot)) > abs(min(ys_foot)):
            high.rotation_euler = (0.0, 0.0, math.pi)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    z_neck = 0.815 * height_m
    if head_mesh and head_mesh.exists():
        if head_mesh.suffix.lower() in (".glb", ".gltf"):
            bpy.ops.import_scene.gltf(filepath=str(head_mesh))
        else:
            bpy.ops.import_scene.fbx(filepath=str(head_mesh))
        ext_meshes = [o for o in bpy.data.objects if o.type == "MESH" and o != high]
        if ext_meshes:
            hm = max(ext_meshes, key=lambda o: len(o.data.vertices))
            bm_b = bmesh.new()
            bm_b.from_mesh(high.data)
            del_f = [f for f in bm_b.faces if f.calc_center_median().z >= z_neck and abs(f.calc_center_median().x) < 0.16 * height_m]
            if del_f:
                bmesh.ops.delete(bm_b, geom=del_f, context="FACES")
            bm_b.to_mesh(high.data)
            bm_b.free()
            bpy.ops.object.select_all(action="DESELECT")
            high.select_set(True)
            hm.select_set(True)
            bpy.context.view_layer.objects.active = high
            bpy.ops.object.join()

    src_tris = len(high.data.polygons)
    low = high.copy()
    low.data = high.data.copy()
    low.name = f"{character_id}_LOD0"
    bpy.context.collection.objects.link(low)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = low
    low.select_set(True)

    # Clean tiny dust (< 1% verts)
    bm_clean = bmesh.new()
    bm_clean.from_mesh(low.data)
    bm_clean.verts.ensure_lookup_table()
    bmesh.ops.remove_doubles(bm_clean, verts=bm_clean.verts, dist=0.0002 * height_m)
    visited, components = set(), []
    for v in bm_clean.verts:
        if v.index in visited:
            continue
        stack, comp = [v], []
        visited.add(v.index)
        while stack:
            cur = stack.pop()
            comp.append(cur)
            for e in cur.link_edges:
                ov = e.other_vert(cur)
                if ov.index not in visited:
                    visited.add(ov.index)
                    stack.append(ov)
        components.append(comp)
    if len(components) > 1:
        total_v = len(bm_clean.verts)
        components.sort(key=len, reverse=True)
        drop_v = [v for c in components[1:] if len(c) < 0.01 * total_v for v in c]
        if drop_v:
            bmesh.ops.delete(bm_clean, geom=drop_v, context="VERTS")
    bm_clean.to_mesh(low.data)
    bm_clean.free()
    low.data.update()

    # Adaptive retopo: keep Head (~16-20k) high density, decimate Body to ~26k
    if len(low.data.polygons) > 65000:
        d1 = low.modifiers.new("PreDecUniform", "DECIMATE")
        d1.ratio = 65000.0 / float(len(low.data.polygons))
        bpy.ops.object.modifier_apply(modifier=d1.name)

    max_abs_x = max((abs(v.co.x) for v in low.data.vertices), default=0.5 * height_m)
    body_vg = low.vertex_groups.new(name="A3_BodyOnly")
    body_idx = []
    for v in low.data.vertices:
        is_head = (v.co.z >= z_neck) and (abs(v.co.x) <= 0.22 * height_m)
        is_hand = (not swap_hands) and (abs(v.co.x) >= 0.55 * max_abs_x) and (0.32 * height_m <= v.co.z <= 0.66 * height_m)
        if not (is_head or is_hand):
            body_idx.append(v.index)
    if body_idx:
        body_vg.add(body_idx, 1.0, "REPLACE")
        d2 = low.modifiers.new("BodyDec", "DECIMATE")
        d2.ratio = max(0.45, float(body_target_faces) / max(float(len(low.data.polygons)), 1.0))
        d2.vertex_group = body_vg.name
        d2.invert_vertex_group = False
        d2.vertex_group_factor = 1.0
        bpy.ops.object.modifier_apply(modifier=d2.name)

    # Taubin smooth head on both low and high to erase voxel steps
    taubin_low = _taubin_smooth_head_vertices(low, z_neck, height_m, iters=12)
    _taubin_smooth_head_vertices(high, z_neck, height_m, iters=12)

    # Setup 2 material slots on low: Slot 0 = Body, Slot 1 = HeadHands
    low.data.materials.clear()
    mat_body = bpy.data.materials.new(f"Mat_{character_id}_Body")
    mat_hh = bpy.data.materials.new(f"Mat_{character_id}_HeadHands")
    low.data.materials.append(mat_body)
    low.data.materials.append(mat_hh)
    for p in low.data.polygons:
        p.use_smooth = True
        p.material_index = 1 if (p.center.z >= z_neck and abs(p.center.x) <= 0.22 * height_m) else 0

    if swap_hands:
        hand_rep = hand_swap.graft_canonical_hands_onto_mesh(low, height_m, headhands_mat_index=1, subsurf_levels=1)
        hand_swap.graft_canonical_hands_onto_mesh(high, height_m, headhands_mat_index=0, subsurf_levels=1)
    else:
        hand_rep = None

    # Smart UV Project Body (Slot 0) AFTER hand graft so wrist cut caps are cleanly unwrapped
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)
    bpy.ops.mesh.select_all(action="DESELECT")
    low.active_material_index = 0
    bpy.ops.object.material_slot_select()
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.002, correct_aspect=True, scale_to_bounds=True)
    bpy.ops.uv.pack_islands(margin=0.002)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Non-overlapping ANGLE_BASED UV for Head (Slot 1)
    _unwrap_head_abf_uv(low, z_neck, height_m, head_mat_idx=1, full_atlas=not swap_hands)

    # Cage for Selected-to-Active
    cage = low.copy()
    cage.data = low.data.copy()
    cage.name = "A3_Cage"
    bpy.context.collection.objects.link(cage)
    bpy.context.view_layer.objects.active = cage
    disp = cage.modifiers.new("CageDisp", "DISPLACE")
    disp.strength = 0.010 * height_m
    sm = cage.modifiers.new("CageSmooth", "SMOOTH")
    sm.iterations = 3
    bpy.ops.object.modifier_apply(modifier=disp.name)
    bpy.ops.object.modifier_apply(modifier=sm.name)

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    cp = bpy.context.preferences.addons["cycles"].preferences
    cp.compute_device_type = "METAL"
    cp.get_devices()
    metal_ok = False
    for d in cp.devices:
        d.use = (d.type == "METAL")
        metal_ok = metal_ok or d.use
    scene.cycles.device = "GPU" if metal_ok else "CPU"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.gamma = 1.0
    scene.view_settings.exposure = 0.0

    # High bake material
    high_mat = bpy.data.materials.new("High_Bake_Mat")
    high_mat.use_nodes = True
    nt_h = high_mat.node_tree
    nt_h.nodes.clear()
    out_h = nt_h.nodes.new("ShaderNodeOutputMaterial")
    emit_h = nt_h.nodes.new("ShaderNodeEmission")
    nt_h.links.new(emit_h.outputs["Emission"], out_h.inputs["Surface"])
    high.data.materials.clear()
    high.data.materials.append(high_mat)

    def _setup_slot_bake_mats(active_slot: int, img_name: str, is_float: bool = False):
        im = bpy.data.images.new(img_name, width=resolution, height=resolution, alpha=False, float_buffer=is_float)
        im.colorspace_settings.name = "Non-Color"
        for s_idx, m in enumerate((mat_body, mat_hh)):
            m.use_nodes = True
            nt = m.node_tree
            nt.nodes.clear()
            out_n = nt.nodes.new("ShaderNodeOutputMaterial")
            bsdf_n = nt.nodes.new("ShaderNodeBsdfPrincipled")
            nt.links.new(bsdf_n.outputs["BSDF"], out_n.inputs["Surface"])
            if s_idx == active_slot:
                tn = nt.nodes.new("ShaderNodeTexImage")
                tn.image = im
                nt.nodes.active = tn
        return im

    def _bake_slot_Maps(slot_idx: int, slot_dir: Path) -> None:
        def _s2a(bake_type: str, fname: str, samples: int = 16) -> None:
            im = _setup_slot_bake_mats(slot_idx, f"{fname}_{slot_idx}")
            scene.cycles.samples = samples
            scene.render.bake.use_selected_to_active = True
            scene.render.bake.use_cage = True
            scene.render.bake.cage_object = cage
            scene.render.bake.max_ray_distance = 0.03 * height_m
            scene.render.bake.margin = 16
            scene.render.bake.margin_type = "ADJACENT_FACES"
            bpy.ops.object.select_all(action="DESELECT")
            high.select_set(True)
            low.select_set(True)
            bpy.context.view_layer.objects.active = low
            bpy.ops.object.bake(type=bake_type)
            im.filepath_raw = str(slot_dir / fname)
            im.file_format = "PNG"
            im.save()

        # Normal
        nt_h.links.clear()
        nt_h.links.new(emit_h.outputs["Emission"], out_h.inputs["Surface"])
        scene.render.bake.normal_space = "TANGENT"
        scene.render.bake.normal_r = "POS_X"
        scene.render.bake.normal_g = "POS_Y"
        scene.render.bake.normal_b = "POS_Z"
        _s2a("NORMAL", "Normal.png", samples=8)

        # AO
        ao_n = nt_h.nodes.new("ShaderNodeAmbientOcclusion")
        ao_n.samples = 16
        ao_n.only_local = True
        ao_n.inputs["Distance"].default_value = 0.20 * height_m
        nt_h.links.new(ao_n.outputs["AO"], emit_h.inputs["Color"])
        _s2a("EMIT", "AO.png", samples=16)

        # Curvature
        geom_h = nt_h.nodes.new("ShaderNodeNewGeometry")
        mr_h = nt_h.nodes.new("ShaderNodeMapRange")
        mr_h.inputs["From Min"].default_value = 0.42
        mr_h.inputs["From Max"].default_value = 0.58
        nt_h.links.new(geom_h.outputs["Pointiness"], mr_h.inputs["Value"])
        nt_h.links.new(mr_h.outputs["Result"], emit_h.inputs["Color"])
        _s2a("EMIT", "Curvature.png", samples=1)

        # Self-bake pos_world, norm_world, uv_mask
        def _self_npy(mode: str, fname: str, margin_px: int = 0) -> None:
            im = bpy.data.images.new(f"{fname}_{slot_idx}", width=resolution, height=resolution, alpha=False, float_buffer=True)
            im.colorspace_settings.name = "Non-Color"
            for s_idx, m in enumerate((mat_body, mat_hh)):
                nt = m.node_tree
                nt.nodes.clear()
                out_l = nt.nodes.new("ShaderNodeOutputMaterial")
                emit_l = nt.nodes.new("ShaderNodeEmission")
                nt.links.new(emit_l.outputs["Emission"], out_l.inputs["Surface"])
                if s_idx == slot_idx:
                    if mode == "pos":
                        g = nt.nodes.new("ShaderNodeNewGeometry")
                        nt.links.new(g.outputs["Position"], emit_l.inputs["Color"])
                    elif mode == "nrm":
                        g = nt.nodes.new("ShaderNodeNewGeometry")
                        nt.links.new(g.outputs["Normal"], emit_l.inputs["Color"])
                    else:
                        v = nt.nodes.new("ShaderNodeValue")
                        v.outputs[0].default_value = 1.0
                        nt.links.new(v.outputs[0], emit_l.inputs["Color"])
                    tn = nt.nodes.new("ShaderNodeTexImage")
                    tn.image = im
                    nt.nodes.active = tn
            scene.cycles.samples = 1
            scene.render.bake.use_selected_to_active = False
            scene.render.bake.margin = margin_px
            bpy.ops.object.select_all(action="DESELECT")
            low.select_set(True)
            bpy.context.view_layer.objects.active = low
            bpy.ops.object.bake(type="EMIT")
            px = np.empty(resolution * resolution * 4, dtype=np.float32)
            im.pixels.foreach_get(px)
            arr = px.reshape(resolution, resolution, 4)[:, :, :3]
            if mode == "mask":
                np.save(slot_dir / fname, arr[:, :, 0])
            else:
                np.save(slot_dir / fname, arr)

        _self_npy("pos", "pos_world.npy", margin_px=2)
        _self_npy("nrm", "norm_world.npy", margin_px=2)
        _self_npy("mask", "uv_mask.npy", margin_px=0)

    _bake_slot_Maps(0, body_dir)
    _bake_slot_Maps(1, hh_dir)

    bb_low = [low.matrix_world @ Vector(c) for c in low.bound_box]
    bmin = [min(v[i] for v in bb_low) for i in range(3)]
    bmax = [max(v[i] for v in bb_low) for i in range(3)]

    bpy.data.objects.remove(cage, do_unlink=True)
    bpy.data.objects.remove(high, do_unlink=True)
    blend_path = out_dir / f"{character_id}_hybrid.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

    return {
        "character_id": character_id,
        "source_tris": src_tris,
        "low_polys": len(low.data.polygons),
        "taubin_head_verts": taubin_low,
        "swap_hands": hand_rep,
        "metal_gpu": metal_ok,
        "bounds_min": bmin,
        "bounds_max": bmax,
        "blend_path": str(blend_path),
        "bake_seconds": round(time.perf_counter() - t0, 2),
    }


def _author_facial_relief_and_shapekeys(low: Any, hh_dir: Path, height_m: float) -> List[str]:
    """Author 4 procedural facial Shape Keys (Basis, Blink_L, Blink_R, Jaw_Open, Brow_Frown) at weight 0.0."""
    # Procedural Shape Keys: Basis, Blink_L, Blink_R, Jaw_Open, Brow_Frown
    if not low.data.shape_keys:
        low.shape_key_add(name="Basis", from_mix=False)
    basis = [v.co.copy() for v in low.data.vertices]

    eye_z = 0.915 * height_m
    eye_x = 0.032 * height_m
    jaw_z = 0.855 * height_m
    brow_z = 0.930 * height_m

    created = []
    for sk_name in ("Blink_L", "Blink_R", "Jaw_Open", "Brow_Frown"):
        sk = low.shape_key_add(name=sk_name, from_mix=False)
        sk.value = 0.0
        for i, co in enumerate(basis):
            n = low.data.vertices[i].normal
            if -n.y < 0.25 or co.z < 0.82 * height_m:
                continue
            if sk_name == "Blink_L" and co.x > 0.005 * height_m:
                d = math.hypot((co.x - eye_x) / (0.024 * height_m), (co.z - eye_z) / (0.012 * height_m))
                if d < 1.0 and co.z >= eye_z - 0.003 * height_m:
                    sk.data[i].co.z -= (1.0 - d * d) * 0.006 * height_m
            elif sk_name == "Blink_R" and co.x < -0.005 * height_m:
                d = math.hypot((co.x + eye_x) / (0.024 * height_m), (co.z - eye_z) / (0.012 * height_m))
                if d < 1.0 and co.z >= eye_z - 0.003 * height_m:
                    sk.data[i].co.z -= (1.0 - d * d) * 0.006 * height_m
            elif sk_name == "Jaw_Open":
                d = math.hypot(co.x / (0.045 * height_m), (co.z - jaw_z) / (0.032 * height_m))
                if d < 1.0:
                    w = (1.0 - d * d)
                    sk.data[i].co.z -= w * 0.014 * height_m
                    sk.data[i].co.y += w * 0.004 * height_m
            elif sk_name == "Brow_Frown":
                d = math.hypot(co.x / (0.055 * height_m), (co.z - brow_z) / (0.016 * height_m))
                if d < 1.0:
                    sk.data[i].co.z -= (1.0 - d * d) * 0.005 * height_m
        created.append(sk_name)
    return created


def apply_hybrid_pbr_and_showcase(
    blend_path: Path,
    out_dir: Path,
    showcase_path: Path,
    height_m: float,
) -> Dict[str, Any]:
    """Attach both 2K PBR materials, author facial BlendShapes, and render full + close-up showcases."""
    import bpy
    from mathutils import Vector

    bpy.ops.wm.open_mainfile(filepath=str(blend_path))
    low = next(o for o in bpy.data.objects if o.type == "MESH")

    def _wire_pbr(mat, pbr_dir: Path) -> None:
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out_n = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])

        def _ld(fn: str, cs: str):
            im = bpy.data.images.load(str(pbr_dir / fn), check_existing=False)
            im.colorspace_settings.name = cs
            tn = nt.nodes.new("ShaderNodeTexImage")
            tn.image = im
            return tn

        alb = _ld("Albedo.png", "sRGB")
        ao = _ld("AO.png", "Non-Color")
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 0.50
        nt.links.new(alb.outputs["Color"], mix.inputs[6])
        nt.links.new(ao.outputs["Color"], mix.inputs[7])
        nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])

        met = _ld("Metallic.png", "Non-Color")
        nt.links.new(met.outputs["Color"], bsdf.inputs["Metallic"])
        rgh = _ld("Roughness.png", "Non-Color")
        nt.links.new(rgh.outputs["Color"], bsdf.inputs["Roughness"])
        nrm = _ld("Normal.png", "Non-Color")
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(nrm.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    _wire_pbr(low.data.materials[0], out_dir / "body_pbr")
    _wire_pbr(low.data.materials[1], out_dir / "headhands_pbr")
    sk_names = _author_facial_relief_and_shapekeys(low, out_dir / "headhands_pbr", height_m)
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

    # Render 2x2 showcase + 3-panel closeup strip
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.render.resolution_x = 560
    scene.render.resolution_y = 640
    scene.view_settings.view_transform = "AgX"
    if scene.world is None:
        scene.world = bpy.data.worlds.new("ShowWorld")
    scene.world.use_nodes = True
    bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (0.18, 0.19, 0.20, 1.0)
    bg.inputs["Strength"].default_value = 0.8

    for lpos, energy in (((2.5, -3.5, 2.6), 280.0), ((-2.8, -2.0, 2.0), 140.0), ((0.0, 3.2, 2.4), 180.0)):
        ld = bpy.data.lights.new("Light", type="AREA")
        ld.energy = energy
        ld.size = 2.0
        lo = bpy.data.objects.new("Light", ld)
        lo.location = lpos
        lo.rotation_euler = (Vector((0, 0, height_m * 0.5)) - Vector(lpos)).normalized().to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(lo)

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 50.0
    cam_o = bpy.data.objects.new("Cam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o

    center = Vector((0.0, 0.0, height_m * 0.50))
    dist = height_m * 1.95
    panels = [
        ("front", Vector((0.0, -1.0, 0.04)).normalized(), False),
        ("tq", Vector((0.62, -0.78, 0.12)).normalized(), False),
        ("back", Vector((0.0, 1.0, 0.04)).normalized(), False),
        ("clay", Vector((0.45, -0.88, 0.10)).normalized(), True),
    ]
    cell_paths: List[str] = []
    for tag, vdir, clay in panels:
        cam_o.location = center + vdir * dist
        cam_o.rotation_euler = (center - cam_o.location).normalized().to_track_quat("-Z", "Y").to_euler()
        if clay:
            scene.render.engine = "BLENDER_WORKBENCH"
            scene.display.shading.light = "STUDIO"
            scene.display.shading.show_object_outline = True
            low.show_wire = False
        else:
            scene.render.engine = "CYCLES"
        p = str(out_dir / f"_show_{tag}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        cell_paths.append(p)

    imgs = [bpy.data.images.load(p) for p in cell_paths]
    cw, ch = imgs[0].size
    canvas = bpy.data.images.new("Showcase", width=cw * 2, height=ch * 2, alpha=False)
    buf = np.zeros((ch * 2, cw * 2, 4), dtype=np.float32)
    for im, (ox, oy) in zip(imgs, [(0, ch), (cw, ch), (0, 0), (cw, 0)]):
        px = np.empty(cw * ch * 4, dtype=np.float32)
        im.pixels.foreach_get(px)
        buf[oy:oy + ch, ox:ox + cw] = px.reshape(ch, cw, 4)
    canvas.pixels.foreach_set(buf.ravel())
    canvas.filepath_raw = str(showcase_path)
    canvas.file_format = "PNG"
    canvas.save()

    # 3-panel close-up strip: Face Front, Face 3/4, Right 5-Finger Hand
    scene.render.engine = "CYCLES"
    cam_d.lens = 85.0
    face_tgt = Vector((0.0, 0.0, height_m * 0.90))
    r_hand_pts = [
        v.co for v in low.data.vertices
        if 0.32 * height_m <= v.co.z <= 0.66 * height_m and v.co.x < -0.14 * height_m
    ]
    if r_hand_pts:
        tip_x = min(p.x for p in r_hand_pts)
        near_tip = [p for p in r_hand_pts if p.x <= tip_x + 0.09 * height_m]
        hand_tgt = sum(near_tip, Vector()) / float(len(near_tip))
    else:
        hand_tgt = Vector((-0.28 * height_m, 0.0, 0.48 * height_m))

    cu_paths: List[str] = []
    for tag, tgt, vdir, cdist in (
        ("face_front", face_tgt, Vector((0.0, -1.0, 0.02)).normalized(), height_m * 0.34),
        ("face_tq", face_tgt, Vector((0.55, -0.83, 0.05)).normalized(), height_m * 0.36),
        ("hand_r", hand_tgt, Vector((-0.35, -0.92, 0.15)).normalized(), height_m * 0.30),
    ):
        cam_o.location = tgt + vdir * cdist
        cam_o.rotation_euler = (tgt - cam_o.location).normalized().to_track_quat("-Z", "Y").to_euler()
        p = str(out_dir / f"_show_cu_{tag}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        cu_paths.append(p)

    cu_imgs = [bpy.data.images.load(p) for p in cu_paths]
    cu_canvas = bpy.data.images.new("Closeup", width=cw * 3, height=ch, alpha=False)
    cu_buf = np.zeros((ch, cw * 3, 4), dtype=np.float32)
    for idx_c, im in enumerate(cu_imgs):
        px = np.empty(cw * ch * 4, dtype=np.float32)
        im.pixels.foreach_get(px)
        cu_buf[:, idx_c * cw:(idx_c + 1) * cw] = px.reshape(ch, cw, 4)
    cu_canvas.pixels.foreach_set(cu_buf.ravel())
    cu_path = showcase_path.with_name(showcase_path.stem + "_closeup.png")
    cu_canvas.filepath_raw = str(cu_path)
    cu_canvas.file_format = "PNG"
    cu_canvas.save()
    return {"shape_keys": sk_names, "closeup": str(cu_path)}


def main() -> None:
    if "--blender-stage" in sys.argv:
        argv = sys.argv[sys.argv.index("--") + 1:]
        p = argparse.ArgumentParser()
        p.add_argument("--blender-stage", required=True, choices=["bake", "showcase"])
        p.add_argument("--source-fbx", default="")
        p.add_argument("--out-dir", required=True)
        p.add_argument("--character-id", default="character_v1")
        p.add_argument("--height-m", type=float, default=1.74)
        p.add_argument("--no-auto-orient", action="store_true")
        p.add_argument("--no-swap-hands", action="store_true")
        p.add_argument("--head-mesh", default="")
        p.add_argument("--blend", default="")
        p.add_argument("--showcase", default="")
        args = p.parse_args(argv)
        if args.blender_stage == "bake":
            hm = Path(args.head_mesh) if args.head_mesh else None
            rep = run_blender_hybrid_bake(
                Path(args.source_fbx),
                Path(args.out_dir),
                args.character_id,
                args.height_m,
                auto_orient=not args.no_auto_orient,
                head_mesh=hm,
                swap_hands=not args.no_swap_hands,
            )
            (Path(args.out_dir) / "hybrid_bake_meta.json").write_text(json.dumps(rep, indent=2), encoding="utf-8")
        else:
            s_rep = apply_hybrid_pbr_and_showcase(Path(args.blend), Path(args.out_dir), Path(args.showcase), args.height_m)
            (Path(args.out_dir) / "hybrid_showcase_meta.json").write_text(json.dumps(s_rep, indent=2), encoding="utf-8")
        return

    parser = argparse.ArgumentParser(description="Option B Formal Industrial Hybrid Character Builder")
    parser.add_argument("--source-fbx", required=True)
    parser.add_argument("--views-dir", required=True)
    parser.add_argument("--face-portrait", default="")
    parser.add_argument("--head-mesh", default="")
    parser.add_argument("--out-dir", required=True)
    parser.add_argument("--character-id", required=True)
    parser.add_argument("--height-m", type=float, default=1.74)
    parser.add_argument("--no-auto-orient", action="store_true")
    parser.add_argument("--no-swap-hands", action="store_true")
    parser.add_argument("--showcase", required=True)
    args = parser.parse_args()

    blender_bin = "/Applications/Blender.app/Contents/MacOS/Blender"
    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    bake_cmd = [
        blender_bin, "-b", "--factory-startup", "--python", __file__, "--",
        "--blender-stage", "bake",
        "--source-fbx", args.source_fbx,
        "--out-dir", str(out_dir),
        "--character-id", args.character_id,
        "--height-m", str(args.height_m),
    ]
    if args.no_auto_orient:
        bake_cmd.append("--no-auto-orient")
    if args.no_swap_hands:
        bake_cmd.append("--no-swap-hands")
    if args.head_mesh:
        bake_cmd.extend(["--head-mesh", args.head_mesh])
    subprocess.run(bake_cmd, check=True)

    meta = json.loads((out_dir / "hybrid_bake_meta.json").read_text(encoding="utf-8"))
    fp = Path(args.face_portrait) if args.face_portrait else None
    proj_rep = project_hybrid_pbr(
        out_dir,
        Path(args.views_dir),
        meta,
        args.height_m,
        face_portrait=fp,
        has_swapped_hands=not args.no_swap_hands,
    )

    subprocess.run(
        [
            blender_bin, "-b", "--factory-startup", "--python", __file__, "--",
            "--blender-stage", "showcase",
            "--blend", meta["blend_path"],
            "--out-dir", str(out_dir),
            "--height-m", str(args.height_m),
            "--showcase", args.showcase,
        ],
        check=True,
    )
    show_rep = json.loads((out_dir / "hybrid_showcase_meta.json").read_text(encoding="utf-8"))
    full_rep = {**meta, "projection": proj_rep, **show_rep, "showcase": args.showcase}
    (out_dir / "hybrid_report.json").write_text(json.dumps(full_rep, indent=2), encoding="utf-8")
    print(json.dumps(full_rep, indent=2))


if __name__ == "__main__":
    main()
