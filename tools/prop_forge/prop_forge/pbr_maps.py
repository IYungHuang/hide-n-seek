"""Procedural industrial PBR texture synthesis and image-to-PBR conversion."""

import os
from typing import Iterable, List
import numpy as np
from PIL import Image


def fbm_2d(h: int, w: int, octaves: int = 5, base_freq: int = 4, seed: int = 42) -> np.ndarray:
    """Tileable 2D fractional Brownian motion using periodic bilinear/bicubic upsampling."""
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 1.0
    norm = 0.0
    for i in range(octaves):
        freq = base_freq * (2 ** i)
        gh = max(2, min(h, freq))
        gw = max(2, min(w, freq))
        grid = rng.random((gh, gw), dtype=np.float32)
        padded = np.pad(grid, ((0, 1), (0, 1)), mode="wrap")
        pimg = Image.fromarray((padded * 255.0).astype(np.uint8), mode="L")
        up = pimg.resize((w + w // gw, h + h // gh), Image.Resampling.BICUBIC)
        arr = np.asarray(up, dtype=np.float32)[:h, :w] / 255.0
        acc += arr * amp
        norm += amp
        amp *= 0.5
    acc /= max(norm, 1e-6)
    return np.clip(acc, 0.0, 1.0)


def height_to_normal(height: np.ndarray, strength: float = 2.5) -> np.ndarray:
    """Convert a [0,1] heightmap to a tangent-space RGB normal map (OpenGL +Y up)."""
    h = height.astype(np.float32)
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5 * strength
    nx = -dx
    ny = dy
    nz = np.ones_like(h)
    length = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nx /= length
    ny /= length
    nz /= length
    rgb = np.stack([(nx * 0.5 + 0.5), (ny * 0.5 + 0.5), (nz * 0.5 + 0.5)], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def save_pbr_set(
    out_dir: str,
    name: str,
    albedo_rgb: np.ndarray,
    normal_rgb: np.ndarray,
    metallic_gray: np.ndarray,
    smoothness_gray: np.ndarray,
) -> None:
    os.makedirs(out_dir, exist_ok=True)
    Image.fromarray(np.clip(albedo_rgb, 0, 255).astype(np.uint8), mode="RGB").save(
        os.path.join(out_dir, f"{name}_Albedo.png")
    )
    Image.fromarray(np.clip(normal_rgb, 0, 255).astype(np.uint8), mode="RGB").save(
        os.path.join(out_dir, f"{name}_Normal.png")
    )
    m = np.clip(metallic_gray * 255.0, 0, 255).astype(np.uint8)
    s = np.clip(smoothness_gray * 255.0, 0, 255).astype(np.uint8)
    rgba = np.stack([m, m, m, s], axis=-1)
    Image.fromarray(rgba, mode="RGBA").save(os.path.join(out_dir, f"{name}_Metallic.png"))


def convert_image_to_pbr(
    src_path: str,
    name: str,
    out_textures_dir: str,
    width: int = 1024,
    height: int = 1024,
    normal_strength: float = 2.0,
) -> None:
    """Convert a detail reference image into an Albedo/Normal/Metallic PBR set."""
    src = Image.open(src_path).convert("RGB").resize((width, height), Image.Resampling.LANCZOS)
    arr = np.asarray(src, dtype=np.float32)
    lum = arr.mean(axis=2) / 255.0
    micro = fbm_2d(height, width, octaves=4, base_freq=14, seed=202)
    hmap = np.clip(lum * 0.55 + micro * 0.25, 0.0, 1.0)
    normal = height_to_normal(hmap, strength=normal_strength)
    metallic = np.full((height, width), 0.12, dtype=np.float32)
    smoothness = np.clip(0.25 + lum * 0.2, 0.1, 0.6)
    save_pbr_set(out_textures_dir, name, arr, normal, metallic, smoothness)


def _build_cast_iron(out_dir: str, size: int = 1024) -> None:
    pit_coarse = fbm_2d(size, size, octaves=5, base_freq=8, seed=301)
    pit_fine = fbm_2d(size, size, octaves=4, base_freq=32, seed=302)
    rust_mask = np.clip((fbm_2d(size, size, octaves=4, base_freq=5, seed=303) - 0.58) * 3.2, 0.0, 1.0)
    wear_mask = np.clip((pit_coarse - 0.68) * 3.5, 0.0, 1.0)

    base = np.zeros((size, size, 3), dtype=np.float32)
    base[..., 0] = 44 + pit_coarse * 20 - pit_fine * 10
    base[..., 1] = 47 + pit_coarse * 21 - pit_fine * 10
    base[..., 2] = 50 + pit_coarse * 22 - pit_fine * 10

    rust_col = np.array([98.0, 52.0, 28.0], dtype=np.float32)
    base = base * (1.0 - rust_mask[..., None] * 0.75) + rust_col * (rust_mask[..., None] * 0.75)
    wear_col = np.array([115.0, 118.0, 122.0], dtype=np.float32)
    base = base * (1.0 - wear_mask[..., None] * 0.55) + wear_col * (wear_mask[..., None] * 0.55)

    hmap = pit_coarse * 0.55 + pit_fine * 0.45 - rust_mask * 0.15
    normal = height_to_normal(hmap, strength=3.2)
    metallic = np.clip(0.78 - rust_mask * 0.55 + wear_mask * 0.18, 0.1, 0.95)
    smoothness = np.clip(0.38 - rust_mask * 0.25 + wear_mask * 0.25 + pit_fine * 0.08, 0.1, 0.75)
    save_pbr_set(out_dir, "Prop_CastIron", base, normal, metallic, smoothness)


def _build_olive_steel(out_dir: str, size: int = 1024) -> None:
    mottle = fbm_2d(size, size, octaves=5, base_freq=6, seed=401)
    fine = fbm_2d(size, size, octaves=4, base_freq=24, seed=402)
    scratches = fbm_2d(size, size, octaves=3, base_freq=18, seed=403)
    chip_mask = np.clip((mottle - 0.67) * 3.8, 0.0, 1.0)
    grime = np.clip((0.42 - mottle) * 2.5, 0.0, 1.0)

    base = np.zeros((size, size, 3), dtype=np.float32)
    base[..., 0] = 68 + mottle * 18 + fine * 8
    base[..., 1] = 80 + mottle * 20 + fine * 8
    base[..., 2] = 56 + mottle * 14 + fine * 6
    base *= 1.0 - grime[..., None] * 0.32
    chip_col = np.array([104.0, 96.0, 86.0], dtype=np.float32)
    base = base * (1.0 - chip_mask[..., None] * 0.7) + chip_col * (chip_mask[..., None] * 0.7)

    hmap = mottle * 0.5 + fine * 0.35 + scratches * 0.15 - chip_mask * 0.22
    normal = height_to_normal(hmap, strength=2.0)
    metallic = np.clip(0.18 + chip_mask * 0.68, 0.05, 0.9)
    smoothness = np.clip(0.42 - grime * 0.20 + chip_mask * 0.18, 0.12, 0.72)
    save_pbr_set(out_dir, "Prop_OliveSteel", base, normal, metallic, smoothness)


def _build_cast_aluminum(out_dir: str, size: int = 1024) -> None:
    mottle = fbm_2d(size, size, octaves=5, base_freq=7, seed=501)
    grain = fbm_2d(size, size, octaves=4, base_freq=32, seed=502)
    soot = np.clip((0.45 - mottle) * 2.4, 0.0, 1.0)

    base = np.zeros((size, size, 3), dtype=np.float32)
    base[..., 0] = 148 + mottle * 34 - grain * 14
    base[..., 1] = 151 + mottle * 34 - grain * 14
    base[..., 2] = 154 + mottle * 32 - grain * 14
    base *= 1.0 - soot[..., None] * 0.38

    hmap = mottle * 0.5 + grain * 0.5
    normal = height_to_normal(hmap, strength=2.6)
    metallic = np.clip(0.86 - soot * 0.35, 0.25, 0.95)
    smoothness = np.clip(0.48 - soot * 0.25 + grain * 0.12, 0.15, 0.75)
    save_pbr_set(out_dir, "Prop_CastAluminum", base, normal, metallic, smoothness)


def _build_ribbed_glass(out_dir: str, size: int = 1024) -> None:
    xs = np.linspace(0.0, 1.0, size, endpoint=False, dtype=np.float32)
    ribs = 0.5 + 0.5 * np.sin(2.0 * np.pi * 36.0 * xs)
    ribs_2d = np.broadcast_to(ribs[None, :], (size, size)).copy()
    frost = fbm_2d(size, size, octaves=3, base_freq=12, seed=601) * 0.08
    hmap = np.clip(ribs_2d * 0.9 + frost, 0.0, 1.0)
    normal = height_to_normal(hmap, strength=4.5)

    base = np.zeros((size, size, 3), dtype=np.float32)
    base[..., 0] = 245 - (1.0 - ribs_2d) * 18
    base[..., 1] = 228 - (1.0 - ribs_2d) * 24
    base[..., 2] = 190 - (1.0 - ribs_2d) * 28

    metallic = np.full((size, size), 0.04, dtype=np.float32)
    smoothness = np.full((size, size), 0.88, dtype=np.float32)
    save_pbr_set(out_dir, "Prop_RibbedGlass", base, normal, metallic, smoothness)


def build_industrial_base_maps(out_textures_dir: str, size: int = 1024) -> List[str]:
    """Generate the 4 procedural industrial PBR texture sets."""
    _build_cast_iron(out_textures_dir, size=size)
    _build_olive_steel(out_textures_dir, size=size)
    _build_cast_aluminum(out_textures_dir, size=size)
    _build_ribbed_glass(out_textures_dir, size=size)
    return ["Prop_CastIron", "Prop_OliveSteel", "Prop_CastAluminum", "Prop_RibbedGlass"]


def build_contact_sheet(out_textures_dir: str, names: Iterable[str], out_path: str, tile: int = 256) -> str:
    name_list = list(names)
    sheet = Image.new("RGB", (tile * 3, tile * len(name_list)), (24, 24, 24))
    for row, name in enumerate(name_list):
        a = Image.open(os.path.join(out_textures_dir, f"{name}_Albedo.png")).convert("RGB").resize((tile, tile))
        n = Image.open(os.path.join(out_textures_dir, f"{name}_Normal.png")).convert("RGB").resize((tile, tile))
        m = Image.open(os.path.join(out_textures_dir, f"{name}_Metallic.png")).convert("RGB").resize((tile, tile))
        sheet.paste(a, (0, row * tile))
        sheet.paste(n, (tile, row * tile))
        sheet.paste(m, (tile * 2, row * tile))
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    sheet.save(out_path)
    return out_path
