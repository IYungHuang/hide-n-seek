#!/usr/bin/env python3
"""
Generates the PBR Texture Atlas (Albedo, Normal, Metallic/Smoothness)
for the modular Bunker Door Frame from the uploaded orthographic images.
"""
import os
import cv2
import numpy as np
from PIL import Image

SRC_DIR = os.path.expanduser("~/Downloads/3d準備/door")
OUT_DIR = "Assets/Art/Props/Textures"

def ensure_dirs():
    os.makedirs(OUT_DIR, exist_ok=True)

def generate_normal_from_gray(gray: np.ndarray, strength: float = 3.8) -> np.ndarray:
    blurred = cv2.GaussianBlur(gray, (5, 5), 1.2)
    grad_x = cv2.Sobel(blurred, cv2.CV_32F, 1, 0, ksize=3)
    grad_y = cv2.Sobel(blurred, cv2.CV_32F, 0, 1, ksize=3)

    dx = grad_x * (strength / 255.0)
    dy = grad_y * (strength / 255.0)
    dz = np.ones_like(gray, dtype=np.float32)

    norm = np.sqrt(dx**2 + dy**2 + dz**2)
    nx = dx / norm
    ny = dy / norm
    nz = dz / norm

    r = np.clip((nx + 1.0) * 127.5, 0, 255).astype(np.uint8)
    g = np.clip(((-ny) + 1.0) * 127.5, 0, 255).astype(np.uint8)
    b = np.clip((nz + 1.0) * 127.5, 0, 255).astype(np.uint8)

    return cv2.merge([b, g, r])

def main():
    ensure_dirs()
    front_p = os.path.join(SRC_DIR, "Door_Front.jpg")
    side_p = os.path.join(SRC_DIR, "Door_Side.png")
    back_p = os.path.join(SRC_DIR, "Door_Back.jpg")

    front = cv2.imread(front_p)
    side = cv2.imread(side_p, cv2.IMREAD_UNCHANGED)
    back = cv2.imread(back_p)

    if front is None or side is None or back is None:
        raise FileNotFoundError(f"Missing source images in {SRC_DIR}")

    # Standardize height to 1024
    target_h = 1024
    front = cv2.resize(front, (896, target_h), interpolation=cv2.INTER_LANCZOS4)
    back = cv2.resize(back, (896, target_h), interpolation=cv2.INTER_LANCZOS4)
    if side.shape[2] == 4:
        # composite on neutral dark teal
        bgr = side[:, :, :3]
        alpha = side[:, :, 3] / 255.0
        bg = np.full_like(bgr, 35)
        side_bgr = (bgr * alpha[:, :, None] + bg * (1.0 - alpha[:, :, None])).astype(np.uint8)
    else:
        side_bgr = side
    side_bgr = cv2.resize(side_bgr, (256, target_h), interpolation=cv2.INTER_LANCZOS4)

    # Build 2048x2048 Atlas
    # Row 0 (top half 0..1024):
    #   [0:896] Front (896x1024)
    #   [896:1792] Back (896x1024)
    #   [1792:2048] Side (256x1024)
    # Row 1 (bottom half 1024..2048):
    #   Replicate side / interior metal trims and bevel details
    atlas_albedo = np.zeros((2048, 2048, 3), dtype=np.uint8)

    # Top half
    atlas_albedo[0:1024, 0:896] = front
    atlas_albedo[0:1024, 896:1792] = back
    atlas_albedo[0:1024, 1792:2048] = side_bgr

    # Bottom half:
    # 0..1024, repeat side textures tiled for door frame jambs/reveals/thresholds
    side_tiled = cv2.resize(side_bgr, (512, 1024))
    atlas_albedo[1024:2048, 0:512] = side_tiled
    atlas_albedo[1024:2048, 512:1024] = side_tiled
    atlas_albedo[1024:2048, 1024:1536] = side_tiled
    atlas_albedo[1024:2048, 1536:2048] = side_tiled

    albedo_out = os.path.join(OUT_DIR, "BunkerDoor_Albedo.png")
    cv2.imwrite(albedo_out, atlas_albedo)
    print(f"[Atlas] Generated Albedo: {albedo_out}")

    # Generate Normal Map with smooth industrial bevel gradient (subdued micro-noise)
    gray = cv2.cvtColor(atlas_albedo, cv2.COLOR_BGR2GRAY)
    normal_map = generate_normal_from_gray(gray, strength=3.8)
    normal_out = os.path.join(OUT_DIR, "BunkerDoor_Normal.png")
    cv2.imwrite(normal_out, normal_map)
    print(f"[Atlas] Generated Normal Map: {normal_out}")

    # Generate Metallic / Smoothness Map (Unity Standard Shader: Metallic in R, Smoothness in Alpha)
    # Most is painted teal metal: Metallic ~ 0.5, rust: Metallic ~ 0.1, edges/bolts: Metallic ~ 0.85
    # Smoothness: rust ~ 0.15, painted metal ~ 0.45, shiny bolts ~ 0.7
    metallic = np.full((2048, 2048), 120, dtype=np.uint8) # ~0.47
    smoothness = np.full((2048, 2048), 90, dtype=np.uint8) # ~0.35

    # Highlight pipes and metal beams based on brightness / edges
    edges = cv2.Canny(gray, 60, 150)
    metallic[edges > 0] = 200
    smoothness[edges > 0] = 160

    # Rust is darker in gray
    rust_mask = gray < 60
    metallic[rust_mask] = 30
    smoothness[rust_mask] = 40

    # In Unity Standard MetallicAlpha, R=G=B=Metallic, A=Smoothness
    metallic_rgba = cv2.merge([metallic, metallic, metallic, smoothness])
    metallic_out = os.path.join(OUT_DIR, "BunkerDoor_Metallic.png")
    cv2.imwrite(metallic_out, metallic_rgba)
    print(f"[Atlas] Generated Metallic Map: {metallic_out}")

if __name__ == "__main__":
    main()
