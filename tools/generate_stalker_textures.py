#!/usr/bin/env python3
"""
Generates the PBR Textures (Albedo, Normal, Metallic/Smoothness, Emission)
for the Stalker Oni (The Wasteland Biochemist) character.
"""
import os
import numpy as np
from PIL import Image, ImageFilter

SRC_DIR = "/Users/appgongyong/Downloads/Meshy_AI_The_Wasteland_Biochemist_20261028_texture_obj"
SRC_PNG = os.path.join(SRC_DIR, "Meshy_AI_The_Wasteland_Biochemist_20261028_texture.png")
OUT_DIR = "Assets/Art/Characters/Textures"

def ensure_dirs():
    os.makedirs(OUT_DIR, exist_ok=True)

def generate_normal_from_gray(gray_arr: np.ndarray, strength: float = 3.2) -> np.ndarray:
    # Use Sobel filters
    # Apply small blur
    pil_img = Image.fromarray(gray_arr)
    blurred = pil_img.filter(ImageFilter.GaussianBlur(radius=1.0))
    b_arr = np.array(blurred, dtype=np.float32)

    # Sobel kernels
    gx = np.zeros_like(b_arr)
    gy = np.zeros_like(b_arr)

    # 3x3 Sobel
    gx[:, 1:-1] = (b_arr[:, 2:] - b_arr[:, :-2]) * 0.5
    gy[1:-1, :] = (b_arr[2:, :] - b_arr[:-2, :]) * 0.5

    dx = gx * (strength / 255.0)
    dy = gy * (strength / 255.0)
    dz = np.ones_like(b_arr)

    norm = np.sqrt(dx**2 + dy**2 + dz**2)
    nx = dx / norm
    ny = dy / norm
    nz = dz / norm

    r = np.clip((nx + 1.0) * 127.5, 0, 255).astype(np.uint8)
    g = np.clip(((-ny) + 1.0) * 127.5, 0, 255).astype(np.uint8)
    b = np.clip((nz + 1.0) * 127.5, 0, 255).astype(np.uint8)

    return np.dstack([r, g, b])

def main():
    ensure_dirs()
    if not os.path.exists(SRC_PNG):
        raise FileNotFoundError(f"Source texture not found: {SRC_PNG}")

    img = Image.open(SRC_PNG).convert("RGB")
    albedo_arr = np.array(img)
    h, w, _ = albedo_arr.shape

    # 1. Albedo
    albedo_out = os.path.join(OUT_DIR, "StalkerOni_Albedo.png")
    img.save(albedo_out)
    print(f"[Texture] Saved Albedo: {albedo_out}")

    # 2. Normal Map
    gray = np.array(img.convert("L"))
    normal_rgb = generate_normal_from_gray(gray, strength=3.5)
    normal_img = Image.fromarray(normal_rgb)
    normal_out = os.path.join(OUT_DIR, "StalkerOni_Normal.png")
    normal_img.save(normal_out)
    print(f"[Texture] Saved Normal: {normal_out}")

    # 3. Metallic & Smoothness Map (Unity Standard: R=Metallic, A=Smoothness)
    r_ch = albedo_arr[:, :, 0].astype(np.float32)
    g_ch = albedo_arr[:, :, 1].astype(np.float32)
    b_ch = albedo_arr[:, :, 2].astype(np.float32)

    # Leather / cloth is matte (metallic ~ 0.05, smoothness ~ 0.20)
    # Metal buckles, canisters, mask rims, shackles have distinct shiny/metallic properties
    metallic = np.full((h, w), 25, dtype=np.uint8)
    smoothness = np.full((h, w), 55, dtype=np.uint8)

    # Bright gray metal accents (low saturation, moderate brightness)
    sat = np.maximum(np.maximum(r_ch, g_ch), b_ch) - np.minimum(np.minimum(r_ch, g_ch), b_ch)
    is_metal = (sat < 35) & (r_ch > 100) & (r_ch < 220)
    metallic[is_metal] = 160
    smoothness[is_metal] = 140

    # Glass / liquid lenses (high smoothness)
    is_lens = (g_ch > r_ch + 20) & (b_ch > r_ch + 20)
    smoothness[is_lens] = 200

    metallic_rgba = np.dstack([metallic, metallic, metallic, smoothness])
    metallic_img = Image.fromarray(metallic_rgba, mode="RGBA")
    metallic_out = os.path.join(OUT_DIR, "StalkerOni_Metallic.png")
    metallic_img.save(metallic_out)
    print(f"[Texture] Saved Metallic: {metallic_out}")

    # 4. Toxic Bioluminescent Emission Map (Glowing toxic green/amber eyes and canister tubes)
    # Gas mask eyes & chemical tubes on back have yellow-green / amber hue
    is_toxic_green = (g_ch > 100) & (g_ch > b_ch + 15) & (g_ch > r_ch * 0.9) & (r_ch > 60)
    emission = np.zeros((h, w, 3), dtype=np.uint8)
    
    # Toxic green/cyan luminescence (R: 30, G: 255, B: 180)
    emission[is_toxic_green, 0] = 40
    emission[is_toxic_green, 1] = 255
    emission[is_toxic_green, 2] = 160

    # Slight bloom blur
    emission_img = Image.fromarray(emission).filter(ImageFilter.GaussianBlur(radius=2.0))
    emission_out = os.path.join(OUT_DIR, "StalkerOni_Emission.png")
    emission_img.save(emission_out)
    print(f"[Texture] Saved Emission: {emission_out}")

if __name__ == "__main__":
    main()
