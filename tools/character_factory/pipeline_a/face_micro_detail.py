"""Layer 1 facial realism: tileable skin-pore Detail Normal, zoned skin Smoothness, and DetailMask.

Pure Python + NumPy + Pillow + SciPy (no Blender required) so it runs fast in host Python and
is directly unit-testable.
"""
from __future__ import annotations

import json
from pathlib import Path
from typing import Dict, Tuple

import numpy as np


def _smoothstep(x: np.ndarray, e0: float, e1: float) -> np.ndarray:
    t = np.clip((x - e0) / max(e1 - e0, 1e-6), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _dilate_array(arr: np.ndarray, valid_mask: np.ndarray) -> np.ndarray:
    from scipy import ndimage

    if valid_mask.all() or not valid_mask.any():
        return arr
    _, idx = ndimage.distance_transform_edt(~valid_mask, return_indices=True)
    fill = ~valid_mask
    out = arr.copy()
    out[fill] = arr[idx[0][fill], idx[1][fill]]
    return out


def generate_tileable_skin_pore_normal(
    out_path: str | Path,
    size: int = 512,
    seed: int = 42,
    strength: float = 0.45,
) -> Path:
    """Generate a 100% seamless tileable tangent-space Skin Pore Detail Normal Map (512x512 RGB)."""
    from PIL import Image
    from scipy import ndimage

    rng = np.random.default_rng(seed)

    # 1. Periodic multi-octave value noise (micro skin grain + fine intersecting micro-wrinkles)
    def _periodic_noise(grid_n: int, sigma_px: float) -> np.ndarray:
        raw = rng.standard_normal((grid_n, grid_n)).astype(np.float32)
        up = np.asarray(
            Image.fromarray(raw, mode="F").resize((size, size), resample=Image.Resampling.BICUBIC),
            dtype=np.float32,
        )
        return ndimage.gaussian_filter(up, sigma=sigma_px, mode="wrap")

    h_micro = (
        0.45 * _periodic_noise(64, 1.4)
        + 0.35 * _periodic_noise(128, 0.9)
        + 0.20 * _periodic_noise(256, 0.5)
    )

    # 2. Periodic cellular pore dimples (wrapped Voronoi distance to jittered pore centers)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cell_grid = 28  # ~18 px spacing at 512 -> realistic micro pores at 12x12 UV tiling
    cell_sz = float(size) / cell_grid
    pts_y = (np.arange(cell_grid)[:, None] + rng.uniform(0.18, 0.82, (cell_grid, cell_grid))) * cell_sz
    pts_x = (np.arange(cell_grid)[None, :] + rng.uniform(0.18, 0.82, (cell_grid, cell_grid))) * cell_sz
    min_d2 = np.full((size, size), 1e9, dtype=np.float32)

    iy_map = np.floor(yy / cell_sz).astype(np.int32) % cell_grid
    ix_map = np.floor(xx / cell_sz).astype(np.int32) % cell_grid
    for dy_c in (-1, 0, 1):
        for dx_c in (-1, 0, 1):
            ny_c = (iy_map + dy_c) % cell_grid
            nx_c = (ix_map + dx_c) % cell_grid
            py = pts_y[ny_c, nx_c]
            px = pts_x[ny_c, nx_c]
            dy = np.abs(yy - py)
            dy = np.minimum(dy, size - dy)
            dx = np.abs(xx - px)
            dx = np.minimum(dx, size - dx)
            d2 = dx * dx + dy * dy
            min_d2 = np.minimum(min_d2, d2)

    d_norm = np.sqrt(min_d2) / (0.34 * cell_sz)
    # Small concave pore pits where d_norm < 1
    pores = -0.65 * np.exp(-3.2 * (d_norm ** 2))
    pores = ndimage.gaussian_filter(pores, sigma=0.75, mode="wrap")

    # 3. Combine height and compute periodic central-difference tangent-space normal
    height = h_micro * 0.55 + pores
    height = (height - height.mean()) / max(float(height.std()), 1e-6)

    gx = 0.5 * (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1))
    gy = 0.5 * (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0))

    nx = -gx * strength
    ny = gy * strength
    nz = np.ones_like(nx)
    nrm = np.stack([nx, ny, nz], axis=2)
    nrm /= np.maximum(np.linalg.norm(nrm, axis=2, keepdims=True), 1e-6)

    out_p = Path(out_path)
    out_p.parent.mkdir(parents=True, exist_ok=True)
    out_u8 = np.clip(np.rint((nrm * 0.5 + 0.5) * 255.0), 0, 255).astype(np.uint8)
    Image.fromarray(out_u8, mode="RGB").save(out_p)
    return out_p


def compute_zoned_smoothness_and_detail_mask(
    albedo_rgb: np.ndarray,
    pos_w: np.ndarray,
    nrm_w: np.ndarray,
    uv_mask: np.ndarray,
    height_m: float,
    *,
    eye_z_frac: float = 0.918,
    nose_z_frac: float = 0.898,
    mouth_z_frac: float = 0.872,
) -> Tuple[np.ndarray, np.ndarray, Dict[str, float]]:
    """Compute anatomically zoned Smoothness (0..1) and skin DetailMask (0..1) for HeadHands UV.

    - Eyes (sclera + iris): high smoothness (~0.88-0.93) for wet specular catchlight, detail_mask=0.
    - T-zone (forehead center, nose bridge/tip) + lower lip: moderate sheen (~0.50-0.62).
    - Cheeks / temples / chin / neck skin: natural matte (~0.32-0.40), detail_mask=1.0.
    - Hair, eyebrows, beard stubble, & cloth wimple/collar: low smoothness (~0.08-0.16), detail_mask=0.
    """
    from scipy import ndimage

    rgb = np.asarray(albedo_rgb, dtype=np.float32)
    px = pos_w[:, :, 0]
    pz = pos_w[:, :, 2]
    ny = nrm_w[:, :, 1]
    nz = nrm_w[:, :, 2]
    H = float(height_m)

    r, g, b = rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    res_scale = max(0.25, float(rgb.shape[0]) / 2048.0)

    # Skin chroma indicator: human skin has R > G >= B and moderate warmth (rejects grey/white cloth & dark hair)
    rg = r - g
    rb = r - b
    skin_chroma = _smoothstep(rg, 0.015, 0.065) * _smoothstep(rb, 0.035, 0.110) * _smoothstep(lum, 0.16, 0.34)
    # High-frequency dark hair/stubble/eyebrow penalty
    lum_hp = ndimage.gaussian_filter(lum, sigma=max(0.8, 2.5 * res_scale)) - lum
    stubble_hair = _smoothstep(lum_hp, 0.025, 0.090)

    # Frontal facial oval (where skin lives; cloth/hair outside)
    face_oval_d = np.sqrt((px / (0.064 * H)) ** 2 + ((pz - 0.896 * H) / (0.074 * H)) ** 2)
    in_face = (1.0 - _smoothstep(face_oval_d, 0.78, 1.12)) * _smoothstep(-ny, 0.25, 0.58)
    # Include neck skin below chin if skin_chroma is strong
    in_neck = (
        (1.0 - _smoothstep(np.abs(px), 0.042 * H, 0.060 * H))
        * _smoothstep(pz, 0.800 * H, 0.830 * H)
        * (1.0 - _smoothstep(pz, 0.855 * H, 0.875 * H))
        * _smoothstep(-ny, 0.15, 0.45)
    )
    skin_mask = np.clip(np.maximum(in_face, in_neck) * skin_chroma * (1.0 - 0.85 * stubble_hair), 0.0, 1.0)

    # 1. Eyeballs (left & right eye ovals in 3D coordinates, refined to avoid brow/eyelid skin)
    eye_z = eye_z_frac * H
    eye_x = 0.0225 * H
    eye_d_l = np.sqrt(((px - eye_x) / (0.0125 * H)) ** 2 + ((pz - eye_z) / (0.0068 * H)) ** 2)
    eye_d_r = np.sqrt(((px + eye_x) / (0.0125 * H)) ** 2 + ((pz - eye_z) / (0.0068 * H)) ** 2)
    eye_d = np.minimum(eye_d_l, eye_d_r)
    eye_geo = (1.0 - _smoothstep(eye_d, 0.55, 1.0)) * _smoothstep(-ny, 0.50, 0.78)
    # Inside eye aperture: sclera/iris has lower R-B warmth than reddish eyelids/skin
    eye_chroma = 1.0 - _smoothstep(rg, 0.045, 0.110)
    eye_mask = ndimage.gaussian_filter(np.clip(eye_geo * (0.45 + 0.55 * eye_chroma), 0.0, 1.0), sigma=max(0.4, 1.5 * res_scale))
    eye_mask = np.clip(eye_mask * 1.15, 0.0, 1.0)

    # 2. T-zone (nose bridge + tip + central forehead)
    nose_d = np.sqrt((px / (0.016 * H)) ** 2 + ((pz - nose_z_frac * H) / (0.024 * H)) ** 2)
    forehead_d = np.sqrt((px / (0.036 * H)) ** 2 + ((pz - (eye_z_frac + 0.026) * H) / (0.018 * H)) ** 2)
    tzone_mask = np.maximum(1.0 - _smoothstep(nose_d, 0.45, 1.05), 0.75 * (1.0 - _smoothstep(forehead_d, 0.45, 1.05)))
    tzone_mask = tzone_mask * skin_mask * (1.0 - eye_mask)

    # 3. Lips (subtle moisture sheen, especially lower lip)
    lip_d = np.sqrt((px / (0.020 * H)) ** 2 + ((pz - mouth_z_frac * H) / (0.0095 * H)) ** 2)
    lip_mask = (1.0 - _smoothstep(lip_d, 0.45, 1.0)) * _smoothstep(-ny, 0.45, 0.75) * (1.0 - stubble_hair)

    # Assemble Smoothness (0..1):
    # - Non-skin (cloth/hair/wimple): 0.10..0.16
    # - Base cheek/jaw/neck skin: 0.34
    # - T-zone sheen: up to 0.54
    # - Lips sheen: up to 0.60
    # - Eyeballs (wet cornea): up to 0.90
    smooth = np.full_like(lum, 0.12, dtype=np.float32)
    smooth = smooth + 0.22 * skin_mask  # 0.12 -> 0.34 on skin
    smooth = smooth + 0.20 * tzone_mask  # -> 0.54 on nose/T-zone
    smooth = np.maximum(smooth, 0.12 + 0.48 * lip_mask)  # -> 0.60 on lips
    smooth = smooth * (1.0 - eye_mask) + 0.90 * eye_mask  # -> 0.90 on eyes
    # Subtle micro-variation from albedo luminance so skin specular never looks flat
    smooth = np.clip(smooth + 0.035 * (lum - 0.5) * skin_mask, 0.06, 0.94)
    smooth = ndimage.gaussian_filter(smooth, sigma=max(0.35, 1.2 * res_scale))
    smooth = _dilate_array(smooth, uv_mask)

    # Assemble DetailMask (1.0 on exposed skin, 0.25 on lips, 0.0 on eyes/hair/cloth)
    detail_mask = skin_mask * (1.0 - eye_mask) * (1.0 - 0.75 * lip_mask)
    detail_mask = np.clip(ndimage.gaussian_filter(detail_mask, sigma=max(0.45, 1.8 * res_scale)), 0.0, 1.0)
    detail_mask = _dilate_array(detail_mask, uv_mask)

    stats = {
        "mean_smooth_skin": round(float(smooth[skin_mask > 0.6].mean()), 3) if np.any(skin_mask > 0.6) else 0.0,
        "max_smooth_eye": round(float(smooth[eye_mask > 0.5].max()), 3) if np.any(eye_mask > 0.5) else 0.0,
        "mean_smooth_cloth": round(float(smooth[(uv_mask) & (skin_mask < 0.1) & (eye_mask < 0.1)].mean()), 3)
        if np.any((uv_mask) & (skin_mask < 0.1) & (eye_mask < 0.1)) else 0.0,
        "skin_detail_pct": round(float((detail_mask[uv_mask] > 0.5).mean() * 100.0), 1) if np.any(uv_mask) else 0.0,
    }
    return smooth, detail_mask, stats


def upgrade_character_head_layer1(
    char_id: str,
    slug: str,
    height_m: float,
    root_prep: Path,
    unity_chars_dir: Path,
    shared_detail_normal_rel: str = "Assets/Art/Characters/Shared/SkinPore_DetailNormal.png",
    *,
    eye_z_frac: float = 0.918,
    nose_z_frac: float = 0.898,
    mouth_z_frac: float = 0.872,
) -> Dict[str, object]:
    """Generate zoned HeadHands_MetallicGlossMap.png + HeadHands_DetailMask.png and update manifest_v2.json."""
    from PIL import Image

    hh_dir = root_prep / slug / "polished_4k" / "headhands_pbr"
    uhh_dir = unity_chars_dir / char_id / "textures" / "HeadHands"
    uhh_dir.mkdir(parents=True, exist_ok=True)

    alb = np.asarray(Image.open(hh_dir / "Albedo.png").convert("RGB"), dtype=np.float32) / 255.0
    pos_w = np.flipud(np.load(hh_dir / "pos_world.npy"))
    nrm_w = np.flipud(np.load(hh_dir / "norm_world.npy"))
    uv_mask = np.flipud(np.load(hh_dir / "uv_mask.npy")) > 0.5

    smooth, detail_mask, stats = compute_zoned_smoothness_and_detail_mask(
        alb, pos_w, nrm_w, uv_mask, height_m,
        eye_z_frac=eye_z_frac, nose_z_frac=nose_z_frac, mouth_z_frac=mouth_z_frac,
    )

    # Save Roughness.png (1 - smooth) to polished_4k for Blender sync
    rgh_u8 = np.clip(np.rint((1.0 - smooth) * 255.0), 0, 255).astype(np.uint8)
    Image.fromarray(rgh_u8, mode="L").save(hh_dir / "Roughness.png")

    # Pack Unity Built-in MetallicGlossMap.png: RGB = 0 (non-metallic skin/cloth), A = zoned Smoothness
    sm_u8 = np.clip(np.rint(smooth * 255.0), 0, 255).astype(np.uint8)
    mg_rgba = np.zeros((sm_u8.shape[0], sm_u8.shape[1], 4), dtype=np.uint8)
    mg_rgba[:, :, 3] = sm_u8
    Image.fromarray(mg_rgba, mode="RGBA").save(uhh_dir / "HeadHands_MetallicGlossMap.png")

    # Save Unity DetailMask.png: RGBA with skin mask in BOTH RGB (preview) and Alpha (Unity Standard reads .a!)
    dm_u8 = np.clip(np.rint(detail_mask * 255.0), 0, 255).astype(np.uint8)
    dm_rgba = np.stack([dm_u8, dm_u8, dm_u8, dm_u8], axis=2)
    Image.fromarray(dm_rgba, mode="RGBA").save(hh_dir / "DetailMask.png")
    Image.fromarray(dm_rgba, mode="RGBA").save(uhh_dir / "HeadHands_DetailMask.png")

    # Update manifest_v2.json HeadHands slot with detail_normal & detail_mask
    manifest_path = unity_chars_dir / char_id / "manifest_v2.json"
    if manifest_path.exists():
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        for slot in manifest.get("material_slots", []):
            if str(slot.get("slot_name", "")).lower() == "headhands":
                tex = slot.setdefault("textures", {})
                tex["detail_normal"] = shared_detail_normal_rel
                tex["detail_mask"] = "textures/HeadHands/HeadHands_DetailMask.png"
        manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")

    return {"character_id": char_id, **stats}
