"""Neutral PBR texture polish: pure numpy + scipy + PIL (no OpenCV).

Station A3 second half (spec section 4.3):

1. Normal Y-flip auto-detection against a pure-geometry bake, OpenGL ``+Y`` correction
   (``G = 1 - G``) and re-normalisation to unit vectors.
2. Two-stage linear-space albedo delighting: conservative AO crevice fill, Retinex
   low-frequency luminance balance (chroma kept), then physical PBR clamping.
3. Metallic-segmented roughness remapping with curvature edge wear / crevice dirt.
4. HSV + RGB emission extraction with a ``scipy.ndimage.gaussian_filter`` glow.

Array conventions: float32 images in ``[0, 1]``, shape ``(H, W)`` or ``(H, W, C)``, rows
top-down (row 0 = top = UV v max), exactly as written by ``pipeline_a/retopo_bake.py``.
Normal maps are *encoded* (``rgb = n * 0.5 + 0.5``) in OpenGL tangent space.

The numpy-only helpers (Y-flip detection, normal encode/decode, colour transforms) import
without scipy or PIL so Blender's bundled Python can call them; scipy and PIL load lazily.
"""
from __future__ import annotations

import argparse
import json
import os
import time
from pathlib import Path
from typing import Any, Dict, Optional, Sequence, Tuple

import numpy as np

# Spec section 4.3 defaults.
Y_FLIP_MARGIN = 0.02
AO_FILL = 0.45
RETINEX_STRENGTH = 0.40
ALBEDO_DIELECTRIC = (0.03, 0.80)
ALBEDO_METAL = (0.15, 0.95)
ROUGH_METAL = (0.22, 0.48)
ROUGH_PAINTED = (0.55, 0.85)
ROUGH_CLOTH = (0.78, 0.96)
METAL_SPLIT = (0.15, 0.6)
EDGE_WEAR = 0.08
CREVICE_DIRT = 0.12
REC709 = np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)

BAKE_FILES = ("n_geo", "n_src", "ao", "curvature", "albedo", "metallic", "roughness", "mask")


# --------------------------------------------------------------------------------------------
# Colour helpers (numpy only)
# --------------------------------------------------------------------------------------------

def srgb_to_linear(c: np.ndarray) -> np.ndarray:
    c = np.clip(np.asarray(c, dtype=np.float32), 0.0, 1.0)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4).astype(np.float32)


def linear_to_srgb(c: np.ndarray) -> np.ndarray:
    c = np.clip(np.asarray(c, dtype=np.float32), 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1.0 / 2.4) - 0.055).astype(np.float32)


def luminance(rgb: np.ndarray) -> np.ndarray:
    return (np.asarray(rgb, dtype=np.float32)[..., :3] @ REC709).astype(np.float32)


def rgb_to_hsv(rgb: np.ndarray) -> Tuple[np.ndarray, np.ndarray, np.ndarray]:
    rgb = np.asarray(rgb, dtype=np.float32)[..., :3]
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(-1)
    mn = rgb.min(-1)
    delta = mx - mn
    safe = np.where(delta > 1e-8, delta, 1.0)
    h = np.zeros_like(mx)
    h = np.where(mx == r, ((g - b) / safe) % 6.0, h)
    h = np.where(mx == g, (b - r) / safe + 2.0, h)
    h = np.where(mx == b, (r - g) / safe + 4.0, h)
    h = np.where(delta > 1e-8, h / 6.0, 0.0) % 1.0
    s = np.where(mx > 1e-8, delta / np.where(mx > 1e-8, mx, 1.0), 0.0)
    return h.astype(np.float32), s.astype(np.float32), mx.astype(np.float32)


# --------------------------------------------------------------------------------------------
# Normals (numpy only)
# --------------------------------------------------------------------------------------------

def decode_normal(rgb01: np.ndarray) -> np.ndarray:
    return np.asarray(rgb01, dtype=np.float32)[..., :3] * 2.0 - 1.0


def encode_normal(n: np.ndarray) -> np.ndarray:
    return np.clip(np.asarray(n, dtype=np.float32) * 0.5 + 0.5, 0.0, 1.0)


def renormalize_normals(rgb01: np.ndarray) -> np.ndarray:
    """Encoded normals -> encoded unit normals with ``z >= 0`` (degenerate texels -> +Z)."""
    n = decode_normal(rgb01)
    n[..., 2] = np.maximum(n[..., 2], 0.0)
    length = np.linalg.norm(n, axis=-1, keepdims=True)
    flat = np.array([0.0, 0.0, 1.0], dtype=np.float32)
    n = np.where(length > 1e-6, n / np.maximum(length, 1e-6), flat)
    return encode_normal(n)


def fix_normal_y(rgb01: np.ndarray) -> np.ndarray:
    """DirectX ``-Y`` -> OpenGL ``+Y``: ``G = 1 - G`` then re-normalise."""
    out = np.array(rgb01, dtype=np.float32, copy=True)[..., :3]
    out[..., 1] = 1.0 - out[..., 1]
    return renormalize_normals(out)


def _box_blur(img: np.ndarray, radius: int) -> np.ndarray:
    """Separable box blur via cumulative sums (numpy only, edge-clamped)."""
    if radius <= 0:
        return img.astype(np.float32)
    out = img.astype(np.float64)
    for axis in (0, 1):
        pad = [(0, 0)] * out.ndim
        pad[axis] = (radius + 1, radius)
        padded = np.pad(out, pad, mode="edge")
        csum = np.cumsum(padded, axis=axis)
        hi = np.take(csum, np.arange(2 * radius + 1, padded.shape[axis]), axis=axis)
        lo = np.take(csum, np.arange(0, padded.shape[axis] - 2 * radius - 1), axis=axis)
        out = (hi - lo) / (2 * radius + 1)
    return out.astype(np.float32)


def _corr(a: np.ndarray, b: np.ndarray) -> float:
    a = a - a.mean()
    b = b - b.mean()
    denom = float(np.sqrt((a * a).sum() * (b * b).sum()))
    return float((a * b).sum() / denom) if denom > 1e-12 else 0.0


def detect_normal_y_flip(n_geo: np.ndarray, n_src: np.ndarray, mask: Optional[np.ndarray] = None,
                         margin: float = Y_FLIP_MARGIN, grad_quantile: float = 0.75,
                         detail_radius: int = 4) -> Dict[str, Any]:
    """Decide whether ``n_src`` carries a flipped green channel relative to geometry.

    ``n_geo`` is a bake of pure geometry (always correct ``+Y``); ``n_src`` is the same
    bake with the source normal map applied. On the high-gradient texels of ``n_geo`` the
    source's own green detail (high-passed ``n_src.g - n_geo.g``) is correlated with the
    geometry's green detail. If the reverse
    correlation (green inverted) wins by more than ``margin`` the map is DirectX ``-Y``.
    The red channel is reported as a control: it must agree in both conventions.
    """
    geo = np.asarray(n_geo, dtype=np.float32)[..., :3]
    src = np.asarray(n_src, dtype=np.float32)[..., :3]
    if geo.shape != src.shape:
        raise ValueError(f"shape mismatch {geo.shape} vs {src.shape}")
    valid = np.ones(geo.shape[:2], bool) if mask is None else (np.asarray(mask) > 0.5)
    valid &= (geo[..., 2] > 0.5) & (src[..., 2] > 0.5)  # real tangent-space texels, not background

    def high_pass(channel: np.ndarray) -> np.ndarray:
        return channel - _box_blur(channel, detail_radius)

    geo_detail_g = high_pass(geo[..., 1])
    geo_detail_r = high_pass(geo[..., 0])
    # Residual = what the source adds on top of geometry (the map's own detail). A correct
    # map's detail sits on the same features with the same sign; an inverted green flips it.
    src_detail_g = high_pass(src[..., 1] - geo[..., 1])
    src_detail_r = high_pass(src[..., 0] - geo[..., 0])

    grad = np.zeros(geo.shape[:2], np.float32)
    for c in range(2):
        dy, dx = np.gradient(geo[..., c])
        grad += dx * dx + dy * dy
    sel = valid.copy()
    if valid.sum() > 16:
        thresh = float(np.quantile(grad[valid], grad_quantile))
        sel = valid & (grad >= thresh)
    count = int(sel.sum())
    if count < 16:
        return {"flip": False, "conclusive": False, "corr_keep": 0.0, "corr_flip": 0.0, "corr_red": 0.0,
                "margin": margin, "samples": count, "method": "residual_green_correlation"}
    c_keep = _corr(src_detail_g[sel], geo_detail_g[sel])
    c_flip = -c_keep
    c_red = _corr(src_detail_r[sel], geo_detail_r[sel])
    flip = (c_flip - c_keep) > margin
    return {
        "flip": bool(flip),
        "conclusive": bool(abs(c_flip - c_keep) > margin),
        "corr_keep": round(c_keep, 6),
        "corr_flip": round(c_flip, 6),
        "corr_red": round(c_red, 6),
        "margin": margin,
        "samples": count,
        "method": "residual_green_correlation",
    }


def y_flip_curl_vote(rgb01: np.ndarray, mask: Optional[np.ndarray] = None, rows_top_down: bool = True,
                     seam_quantile: float = 0.98) -> Dict[str, Any]:
    """Second opinion from integrability: the right green convention gives a curl-free gradient field.

    A tangent normal of a height field has ``dh/du = -nx/nz`` and ``dh/dv = -ny/nz``; their
    curl ``d(dh/dv)/du - d(dh/du)/dv`` vanishes only under the correct ``Y`` sign.
    """
    n = decode_normal(rgb01)
    nz = np.maximum(n[..., 2], 0.2)
    gu = -n[..., 0] / nz
    gv = -n[..., 1] / nz
    sign = -1.0 if rows_top_down else 1.0  # d/dv along rows (v grows upward)
    d_gv_du = np.gradient(gv, axis=1)
    d_gu_dv = sign * np.gradient(gu, axis=0)
    curl_gl = d_gv_du - d_gu_dv
    curl_dx = -d_gv_du - d_gu_dv
    valid = np.ones(n.shape[:2], bool) if mask is None else (np.asarray(mask) > 0.5)
    valid &= n[..., 2] > 0.3
    jump = np.abs(np.gradient(gu, axis=1)) + np.abs(np.gradient(gv, axis=0))
    if valid.sum() > 16:
        valid &= jump <= np.quantile(jump[valid], seam_quantile)  # drop UV seams / discontinuities
    if valid.sum() < 16:
        return {"vote": "inconclusive", "curl_gl": 0.0, "curl_dx": 0.0, "ratio": 1.0}
    e_gl = float(np.mean(curl_gl[valid] ** 2))
    e_dx = float(np.mean(curl_dx[valid] ** 2))
    ratio = e_dx / max(e_gl, 1e-12)
    vote = "opengl" if ratio > 1.05 else ("directx" if ratio < 1 / 1.05 else "inconclusive")
    return {"vote": vote, "curl_gl": e_gl, "curl_dx": e_dx, "ratio": round(ratio, 4)}


# --------------------------------------------------------------------------------------------
# scipy-backed filters
# --------------------------------------------------------------------------------------------

CURL_DECISIVE_RATIO = 3.0


def decide_y_flip(geometry: Dict[str, Any], curl: Optional[Dict[str, Any]] = None,
                  decisive_ratio: float = CURL_DECISIVE_RATIO) -> Dict[str, Any]:
    """Final Y-flip verdict: geometry correlation first, integrability (curl) as the tie-breaker.

    Fine Meshy-style detail is often too weak to correlate against a low-poly bake; the curl of the
    source map's own gradient field is then decisive when one convention is at least
    ``decisive_ratio`` times more integrable than the other.
    """
    if geometry.get("conclusive"):
        return {"flip": bool(geometry["flip"]), "basis": "geometry_correlation"}
    if curl and curl.get("vote") in ("opengl", "directx"):
        ratio = curl.get("ratio", 1.0)
        strength = ratio if ratio >= 1.0 else 1.0 / max(ratio, 1e-12)
        if strength >= decisive_ratio:
            return {"flip": curl["vote"] == "directx", "basis": "curl_integrability", "strength": round(strength, 2)}
    return {"flip": False, "basis": "inconclusive_default_opengl"}


# --------------------------------------------------------------------------------------------
# scipy-backed filters
# --------------------------------------------------------------------------------------------

def masked_gaussian(img: np.ndarray, sigma: float, mask: Optional[np.ndarray] = None) -> np.ndarray:
    """Normalised-convolution Gaussian: texels outside ``mask`` neither contribute nor dilute."""
    from scipy.ndimage import gaussian_filter

    img = np.asarray(img, dtype=np.float32)
    if mask is None:
        return gaussian_filter(img, sigma=sigma, mode="nearest").astype(np.float32)
    w = (np.asarray(mask) > 0.5).astype(np.float32)
    num = gaussian_filter(img * w, sigma=sigma, mode="nearest")
    den = gaussian_filter(w, sigma=sigma, mode="nearest")
    fallback = float((img * w).sum() / max(w.sum(), 1.0))
    return np.where(den > 1e-4, num / np.maximum(den, 1e-4), fallback).astype(np.float32)


# --------------------------------------------------------------------------------------------
# Albedo delighting
# --------------------------------------------------------------------------------------------

def albedo_bounds(metallic: np.ndarray, dielectric: Sequence[float] = ALBEDO_DIELECTRIC,
                  metal: Sequence[float] = ALBEDO_METAL) -> Tuple[np.ndarray, np.ndarray]:
    m = np.clip(np.asarray(metallic, dtype=np.float32), 0.0, 1.0)
    lo = dielectric[0] + (metal[0] - dielectric[0]) * m
    hi = dielectric[1] + (metal[1] - dielectric[1]) * m
    return lo.astype(np.float32), hi.astype(np.float32)


def clamp_albedo(rgb_lin: np.ndarray, metallic: np.ndarray, dielectric: Sequence[float] = ALBEDO_DIELECTRIC,
                 metal: Sequence[float] = ALBEDO_METAL) -> np.ndarray:
    """Physical clamp in linear space: luminance into the metallic-blended range, chroma kept."""
    rgb = np.clip(np.asarray(rgb_lin, dtype=np.float32)[..., :3], 0.0, None)
    lo, hi = albedo_bounds(metallic, dielectric, metal)
    lum = luminance(rgb)
    target = np.clip(lum, lo, hi)
    grey = np.repeat(target[..., None], 3, axis=-1)
    scaled = rgb * (target / np.maximum(lum, 1e-6))[..., None]
    out = np.where((lum > 1e-6)[..., None], scaled, grey)
    out = np.minimum(out, hi[..., None])
    # A channel clipped at hi can leave luminance below lo on extreme saturations: desaturate
    # toward grey hi just enough (channels stay <= hi, luminance lands exactly on lo).
    lum2 = luminance(out)
    t = np.clip((lo - lum2) / np.maximum(hi - lum2, 1e-6), 0.0, 1.0)
    out = out * (1.0 - t[..., None]) + (t * hi)[..., None]
    return np.clip(out, 0.0, 1.0).astype(np.float32)


def delight_albedo(albedo_lin: np.ndarray, ao: np.ndarray, metallic: np.ndarray, mask: Optional[np.ndarray] = None,
                   ao_fill: float = AO_FILL, retinex: float = RETINEX_STRENGTH, sigma: Optional[float] = None,
                   dielectric: Sequence[float] = ALBEDO_DIELECTRIC, metal: Sequence[float] = ALBEDO_METAL
                   ) -> Tuple[np.ndarray, Dict[str, Any]]:
    """Two-stage linear-space delighting followed by physical PBR clamping."""
    rgb = np.clip(np.asarray(albedo_lin, dtype=np.float32)[..., :3], 0.0, None)
    ao = np.clip(np.asarray(ao, dtype=np.float32), 0.0, 1.0)
    h, w = rgb.shape[:2]
    valid = np.ones((h, w), bool) if mask is None else (np.asarray(mask) > 0.5)
    lum_before = luminance(rgb)

    # Stage 1: conservative AO crevice fill (only lifts texels the geometry occludes).
    gain = 1.0 / np.maximum(1.0 - ao_fill * (1.0 - ao), 1e-3)
    rgb = rgb * gain[..., None]

    # Stage 2: Retinex low-frequency light-field balance on log luminance (chroma kept).
    sigma = float(sigma) if sigma else max(h, w) / 48.0
    lum = luminance(rgb)
    log_l = np.log(np.maximum(lum, 1e-4))
    low = masked_gaussian(log_l, sigma, valid)
    mean = float(log_l[valid].mean()) if valid.any() else float(log_l.mean())
    balance = np.exp(-retinex * (low - mean)).astype(np.float32)
    rgb = rgb * balance[..., None]

    out = clamp_albedo(rgb, metallic, dielectric, metal)
    lum_after = luminance(out)
    stats = {
        "ao_fill": ao_fill,
        "retinex_strength": retinex,
        "retinex_sigma_px": round(sigma, 2),
        "ao_gain_max": round(float(gain[valid].max()) if valid.any() else 1.0, 4),
        "balance_range": [round(float(balance[valid].min()), 4), round(float(balance[valid].max()), 4)]
        if valid.any() else [1.0, 1.0],
        "luminance_mean_before": round(float(lum_before[valid].mean()) if valid.any() else 0.0, 5),
        "luminance_mean_after": round(float(lum_after[valid].mean()) if valid.any() else 0.0, 5),
        "lowfreq_std_before": round(float(np.std(masked_gaussian(np.log(np.maximum(lum_before, 1e-4)), sigma, valid)[valid]))
                                    if valid.any() else 0.0, 5),
        "lowfreq_std_after": round(float(np.std(masked_gaussian(np.log(np.maximum(lum_after, 1e-4)), sigma, valid)[valid]))
                                   if valid.any() else 0.0, 5),
    }
    return out, stats


# --------------------------------------------------------------------------------------------
# Roughness
# --------------------------------------------------------------------------------------------

def segment_masks(metallic: np.ndarray, split: Sequence[float] = METAL_SPLIT) -> Dict[str, np.ndarray]:
    m = np.asarray(metallic, dtype=np.float32)
    return {"metal": m > split[1], "painted": (m >= split[0]) & (m <= split[1]), "cloth": m < split[0]}


def remap_roughness(roughness: np.ndarray, metallic: np.ndarray, curvature: Optional[np.ndarray] = None,
                    mask: Optional[np.ndarray] = None, metal_range: Sequence[float] = ROUGH_METAL,
                    painted_range: Sequence[float] = ROUGH_PAINTED, cloth_range: Sequence[float] = ROUGH_CLOTH,
                    split: Sequence[float] = METAL_SPLIT, edge_wear: float = EDGE_WEAR,
                    crevice_dirt: float = CREVICE_DIRT, percentiles: Sequence[float] = (2.0, 98.0)
                    ) -> Tuple[np.ndarray, Dict[str, Any]]:
    """Per-material roughness remap (kills the plastic sheen), plus curvature wear on bare metal.

    Each segment's own source distribution (robust percentiles) is stretched into its
    physical range, so relative variation (scratches, grime) survives. On bare metal,
    convex edges get ``-edge_wear`` (polished) and crevices ``+crevice_dirt`` (dirt).
    """
    r = np.clip(np.asarray(roughness, dtype=np.float32), 0.0, 1.0)
    valid = np.ones(r.shape, bool) if mask is None else (np.asarray(mask) > 0.5)
    segs = segment_masks(metallic, split)
    ranges = {"metal": metal_range, "painted": painted_range, "cloth": cloth_range}
    out = np.full(r.shape, float(np.mean(cloth_range)), np.float32)
    stats: Dict[str, Any] = {}
    for name, seg in segs.items():
        a, b = ranges[name]
        sample = r[seg & valid]
        if sample.size == 0:
            sample = r[seg]
        if sample.size == 0:
            stats[name] = {"texels": 0}
            continue
        p_lo, p_hi = np.percentile(sample, percentiles)
        if p_hi - p_lo < 1e-4:
            t = np.full(r.shape, 0.5, np.float32)
        else:
            t = np.clip((r - p_lo) / (p_hi - p_lo), 0.0, 1.0)
        out = np.where(seg, a + t * (b - a), out)
        stats[name] = {"texels": int((seg & valid).sum()), "range": [a, b],
                       "source_percentiles": [round(float(p_lo), 4), round(float(p_hi), 4)]}
    if curvature is not None:
        c = np.clip(np.asarray(curvature, dtype=np.float32), 0.0, 1.0)
        convex = np.clip((c - 0.5) * 2.0, 0.0, 1.0)
        concave = np.clip((0.5 - c) * 2.0, 0.0, 1.0)
        wear = -edge_wear * convex + crevice_dirt * concave
        out = np.where(segs["metal"], out + wear, out)
        stats["curvature"] = {"edge_wear": edge_wear, "crevice_dirt": crevice_dirt,
                              "metal_convex_mean": round(float(convex[segs["metal"] & valid].mean()), 4)
                              if (segs["metal"] & valid).any() else 0.0}
    out = np.clip(out, 0.0, 1.0).astype(np.float32)
    stats["mean"] = round(float(out[valid].mean()) if valid.any() else 0.0, 4)
    return out, stats


# --------------------------------------------------------------------------------------------
# Emission
# --------------------------------------------------------------------------------------------

def extract_emission(albedo_srgb: np.ndarray, mask: Optional[np.ndarray] = None, hue_max: float = 0.07,
                     hue_wrap: float = 0.95, sat_min: float = 0.55, val_min: float = 0.55,
                     rgb_ratio: float = 1.6, boost: float = 1.25, sigma: float = 1.5,
                     max_fraction: float = 0.03) -> Tuple[np.ndarray, Dict[str, Any]]:
    """Glowing eye / vent extraction from the albedo: saturated hot red-orange texels plus a glow.

    HSV gates (hue in red-orange, saturation, value) AND the RGB dominance rule
    (``r > rgb_ratio * g`` and ``r > rgb_ratio * b``). Rust is darker and less saturated, so it
    fails the value gate; if the hit fraction still exceeds ``max_fraction`` only the
    brightest ``max_fraction`` of hits is kept.
    """
    from scipy.ndimage import gaussian_filter

    rgb = np.clip(np.asarray(albedo_srgb, dtype=np.float32)[..., :3], 0.0, 1.0)
    valid = np.ones(rgb.shape[:2], bool) if mask is None else (np.asarray(mask) > 0.5)
    h, s, v = rgb_to_hsv(rgb)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    hot = ((h <= hue_max) | (h >= hue_wrap)) & (s >= sat_min) & (v >= val_min)
    hot &= (r > rgb_ratio * g) & (r > rgb_ratio * b) & valid
    total = max(int(valid.sum()), 1)
    capped = False
    if hot.sum() > max_fraction * total:
        keep = int(max_fraction * total)
        cutoff = np.sort(v[hot])[-keep] if keep > 0 else np.inf
        hot &= v >= cutoff
        capped = True
    core = np.where(hot[..., None], np.clip(rgb * boost, 0.0, 1.0), 0.0).astype(np.float32)
    if hot.any():
        glow = np.stack([gaussian_filter(core[..., i], sigma=sigma, mode="constant") for i in range(3)], -1)
        out = np.maximum(core, glow)
    else:
        out = core
    stats = {"texels": int(hot.sum()), "fraction": round(float(hot.sum()) / total, 6), "capped": capped,
             "gaussian_sigma": sigma}
    return np.clip(out, 0.0, 1.0).astype(np.float32), stats


# --------------------------------------------------------------------------------------------
# I/O and the bake-directory driver
# --------------------------------------------------------------------------------------------

def to_uint8(img: np.ndarray) -> np.ndarray:
    return np.clip(np.round(np.asarray(img, dtype=np.float32) * 255.0), 0, 255).astype(np.uint8)


def save_png(path: os.PathLike, img: np.ndarray) -> Path:
    from PIL import Image

    arr = to_uint8(img)
    if arr.ndim == 3 and arr.shape[2] == 1:
        arr = arr[..., 0]
    mode = "L" if arr.ndim == 2 else ("RGBA" if arr.shape[2] == 4 else "RGB")
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(arr, mode=mode).save(path, optimize=False, compress_level=6)
    return path


def load_png(path: os.PathLike) -> np.ndarray:
    from PIL import Image

    with Image.open(path) as im:
        arr = np.asarray(im)
    if arr.dtype == np.uint16:
        return arr.astype(np.float32) / 65535.0
    return arr.astype(np.float32) / 255.0


def _load_bake(bake_dir: Path, name: str) -> np.ndarray:
    arr = np.load(bake_dir / f"{name}.npy").astype(np.float32)
    return arr


def polish_bake_dir(bake_dir: os.PathLike, out_dir: os.PathLike, params: Optional[Dict[str, Any]] = None
                    ) -> Dict[str, Any]:
    """Raw float32 bakes (``*.npy``) -> final Neutral PBR PNGs + a report dict."""
    t0 = time.perf_counter()
    params = dict(params or {})
    bake_dir, out_dir = Path(bake_dir), Path(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    b = {name: _load_bake(bake_dir, name) for name in BAKE_FILES if (bake_dir / f"{name}.npy").exists()}
    mask = b["mask"] if b["mask"].ndim == 2 else b["mask"][..., 0]
    mask = mask > 0.5
    first = lambda a: a if a.ndim == 2 else a[..., 0]  # noqa: E731
    metallic = np.clip(first(b["metallic"]), 0.0, 1.0)
    from scipy.ndimage import gaussian_filter

    metallic_seg = gaussian_filter(metallic, sigma=1.0, mode="nearest")
    report: Dict[str, Any] = {}

    # 1. Normal Y-flip detection + OpenGL correction + re-normalisation.
    y = detect_normal_y_flip(b["n_geo"], b["n_src"], mask, margin=params.get("y_flip_margin", Y_FLIP_MARGIN))
    already = bool(params.get("source_y_flipped", False))
    normal = fix_normal_y(b["n_src"]) if (y["flip"] and not already) else renormalize_normals(b["n_src"])
    report["normal"] = {"y_flip": y, "applied_flip_in_polish": bool(y["flip"] and not already),
                        "source_flipped_before_bake": already, "convention": "OpenGL +Y"}
    nz = decode_normal(normal)[..., 2]
    report["normal"]["mean_z"] = round(float(nz[mask].mean()), 4) if mask.any() else 0.0
    save_png(out_dir / "Normal.png", normal)

    # 2. Albedo delighting (linear) -> sRGB PNG.
    ao = np.clip(first(b["ao"]), 0.0, 1.0)
    albedo_lin, dstats = delight_albedo(
        b["albedo"][..., :3], ao, metallic, mask,
        ao_fill=params.get("ao_fill", AO_FILL), retinex=params.get("retinex_strength", RETINEX_STRENGTH))
    lum = luminance(albedo_lin)
    lo, hi = albedo_bounds(metallic)
    dstats["clamp_violations"] = int(((lum < lo - 1e-3) | (lum > hi + 1e-3))[mask].sum())
    report["albedo"] = dstats
    albedo_srgb = linear_to_srgb(albedo_lin)
    save_png(out_dir / "Albedo.png", albedo_srgb)

    # 3. Roughness remap by metallic segment + curvature wear.
    curvature = np.clip(first(b["curvature"]), 0.0, 1.0)
    rough, rstats = remap_roughness(first(b["roughness"]), metallic_seg, curvature, mask,
                                    edge_wear=params.get("edge_wear", EDGE_WEAR),
                                    crevice_dirt=params.get("crevice_dirt", CREVICE_DIRT))
    report["roughness"] = rstats
    save_png(out_dir / "Roughness.png", rough)

    # 4. Data maps.
    save_png(out_dir / "Metallic.png", metallic)
    save_png(out_dir / "AO.png", ao)
    save_png(out_dir / "Curvature.png", curvature)
    report["metallic"] = {"mean": round(float(metallic[mask].mean()), 4) if mask.any() else 0.0,
                          "metal_fraction": round(float((metallic_seg > METAL_SPLIT[1])[mask].mean()), 4)
                          if mask.any() else 0.0}
    report["ao"] = {"mean": round(float(ao[mask].mean()), 4) if mask.any() else 0.0,
                    "p05": round(float(np.percentile(ao[mask], 5)), 4) if mask.any() else 0.0}
    report["curvature"] = {"mean": round(float(curvature[mask].mean()), 4) if mask.any() else 0.0,
                           "std": round(float(curvature[mask].std()), 4) if mask.any() else 0.0}

    # 5. Emission from the (pre-delight) source albedo in sRGB.
    emission, estats = extract_emission(linear_to_srgb(b["albedo"][..., :3]), mask)
    report["emission"] = estats
    save_png(out_dir / "Emission.png", emission)

    report["coverage"] = round(float(mask.mean()), 4)
    report["resolution"] = [int(mask.shape[1]), int(mask.shape[0])]
    report["outputs"] = ["Albedo.png", "Normal.png", "Metallic.png", "Roughness.png", "AO.png", "Curvature.png",
                         "Emission.png"]
    report["seconds"] = round(time.perf_counter() - t0, 3)
    return report


def main(argv: Optional[Sequence[str]] = None) -> int:
    ap = argparse.ArgumentParser(description="Polish raw A3 bakes into Neutral PBR PNGs (numpy/scipy/PIL).")
    ap.add_argument("--bake-dir", required=True, help="directory of float32 *.npy bakes from retopo_bake.py")
    ap.add_argument("--out-dir", required=True)
    ap.add_argument("--report", help="write the polish report JSON here")
    ap.add_argument("--params", help="JSON object of polish parameters")
    args = ap.parse_args(argv)
    params = json.loads(args.params) if args.params else {}
    report = polish_bake_dir(args.bake_dir, args.out_dir, params)
    text = json.dumps(report, indent=2)
    if args.report:
        Path(args.report).write_text(text + "\n", encoding="utf-8")
    print(text)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
