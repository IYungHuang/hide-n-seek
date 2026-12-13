"""Orthographic multi-view PBR texture atlas generator (Albedo, Sobel Normal, Edge/Rust Metallic)."""

import os
from typing import Dict, Optional
import numpy as np
from PIL import Image, ImageFilter


def _sobel_gradients(gray_f: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """3x3 Sobel gradients on a float32 [0..255] grayscale image."""
    p = np.pad(gray_f, ((1, 1), (1, 1)), mode="edge")
    gx = (
        (p[:-2, 2:] + 2.0 * p[1:-1, 2:] + p[2:, 2:])
        - (p[:-2, :-2] + 2.0 * p[1:-1, :-2] + p[2:, :-2])
    )
    gy = (
        (p[2:, :-2] + 2.0 * p[2:, 1:-1] + p[2:, 2:])
        - (p[:-2, :-2] + 2.0 * p[:-2, 1:-1] + p[:-2, 2:])
    )
    return gx, gy


def generate_normal_from_albedo(albedo_rgb: np.ndarray, strength: float = 3.6) -> np.ndarray:
    """Compute OpenGL/Unity tangent-space normal map from an RGB Albedo array."""
    pil_gray = Image.fromarray(albedo_rgb, mode="RGB").convert("L")
    blurred = pil_gray.filter(ImageFilter.GaussianBlur(radius=1.2))
    gray_f = np.asarray(blurred, dtype=np.float32)

    gx, gy = _sobel_gradients(gray_f)
    dx = gx * (strength / 255.0)
    dy = gy * (strength / 255.0)
    dz = np.ones_like(gray_f, dtype=np.float32)

    norm = np.sqrt(dx * dx + dy * dy + dz * dz) + 1e-6
    nx = dx / norm
    ny = dy / norm
    nz = dz / norm

    r = np.clip((nx + 1.0) * 127.5, 0, 255).astype(np.uint8)
    g = np.clip(((-ny) + 1.0) * 127.5, 0, 255).astype(np.uint8)
    b = np.clip((nz + 1.0) * 127.5, 0, 255).astype(np.uint8)
    return np.stack([r, g, b], axis=-1)


def generate_metallic_from_albedo(albedo_rgb: np.ndarray) -> np.ndarray:
    """Compute Unity MetallicGlossMap RGBA (Metallic in RGB, Smoothness in Alpha) from Albedo."""
    arr = albedo_rgb.astype(np.float32)
    gray_f = arr.mean(axis=2)
    gx, gy = _sobel_gradients(gray_f)
    grad_mag = np.sqrt(gx * gx + gy * gy)

    h, w = gray_f.shape
    metallic = np.full((h, w), 115, dtype=np.uint8)
    smoothness = np.full((h, w), 95, dtype=np.uint8)

    # Scratches, rivets, seams -> exposed bare steel
    edge_mask = grad_mag > 85.0
    metallic[edge_mask] = 205
    smoothness[edge_mask] = 165

    # Dark / warm rust pockets -> matte low metallic
    warm_rust = (arr[..., 0] > arr[..., 2] + 18.0) & (gray_f < 125.0)
    deep_grime = gray_f < 52.0
    rust_mask = warm_rust | deep_grime
    metallic[rust_mask] = 30
    smoothness[rust_mask] = 40

    return np.stack([metallic, metallic, metallic, smoothness], axis=-1)


def build_ortho_atlas(
    front_path: str,
    side_path: str,
    out_textures_dir: str,
    name: str,
    back_path: Optional[str] = None,
    size: int = 2048,
    normal_strength: float = 3.6,
) -> Dict[str, str]:
    """Assemble Front/Side/Back orthographic images into a 2048x2048 PBR atlas set."""
    os.makedirs(out_textures_dir, exist_ok=True)
    half = size // 2
    quarter = size // 4

    front_img = Image.open(front_path).convert("RGB").resize((half, size), Image.Resampling.LANCZOS)
    side_img = Image.open(side_path).convert("RGB").resize((quarter, size), Image.Resampling.LANCZOS)
    if back_path:
        back_img = Image.open(back_path).convert("RGB").resize((quarter, size), Image.Resampling.LANCZOS)
    else:
        back_img = side_img

    atlas = Image.new("RGB", (size, size), (36, 44, 42))
    atlas.paste(front_img, (0, 0))
    atlas.paste(side_img, (half, 0))
    atlas.paste(back_img, (half + quarter, 0))

    albedo_arr = np.asarray(atlas, dtype=np.uint8)
    normal_arr = generate_normal_from_albedo(albedo_arr, strength=normal_strength)
    metallic_arr = generate_metallic_from_albedo(albedo_arr)

    albedo_out = os.path.join(out_textures_dir, f"{name}_Albedo.png")
    normal_out = os.path.join(out_textures_dir, f"{name}_Normal.png")
    metallic_out = os.path.join(out_textures_dir, f"{name}_Metallic.png")

    atlas.save(albedo_out)
    Image.fromarray(normal_arr, mode="RGB").save(normal_out)
    Image.fromarray(metallic_arr, mode="RGBA").save(metallic_out)

    return {
        "albedo": albedo_out,
        "normal": normal_out,
        "metallic": metallic_out,
    }
