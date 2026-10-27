#!/usr/bin/env python3
"""
Generates the PBR Textures (Albedo, Normal, Metallic/Smoothness, Emission)
for the Heavy Oni character from the aligned 4-view Atlas.
"""
import os
import cv2
import numpy as np

SRC_PATH = os.path.expanduser("~/Downloads/3d準備/oni/HeavyOni_Atlas_Albedo.png")
OUT_DIR = "Assets/Art/Characters/Textures"

def ensure_dirs():
    os.makedirs(OUT_DIR, exist_ok=True)

def generate_normal_from_gray(gray: np.ndarray, strength: float = 3.6) -> np.ndarray:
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
    if not os.path.exists(SRC_PATH):
        raise FileNotFoundError(f"Atlas not found: {SRC_PATH}")

    albedo = cv2.imread(SRC_PATH)
    h, w, _ = albedo.shape

    albedo_out = os.path.join(OUT_DIR, "HeavyOni_Albedo.png")
    cv2.imwrite(albedo_out, albedo)
    print(f"[OniTex] Saved Albedo: {albedo_out}")

    # Generate smooth PBR Normal Map
    gray = cv2.cvtColor(albedo, cv2.COLOR_BGR2GRAY)
    normal = generate_normal_from_gray(gray, strength=3.6)
    normal_out = os.path.join(OUT_DIR, "HeavyOni_Normal.png")
    cv2.imwrite(normal_out, normal)
    print(f"[OniTex] Saved Normal: {normal_out}")

    # Generate Metallic & Smoothness Map (Unity Standard Shader: R=Metallic, A=Smoothness)
    # Heavy armor plate and tanks: Metallic ~ 0.55, Smoothness ~ 0.35
    # Teal diving canvas: Metallic ~ 0.05, Smoothness ~ 0.20
    # Rubber hoses: Metallic ~ 0.0, Smoothness ~ 0.40
    # Distinguish metallic by color / brightness:
    # Rust iron has brownish hue / moderate luminance, teal has green/blue dominance
    b, g, r_ch = cv2.split(albedo)
    is_teal = (g > r_ch + 10) & (b > r_ch) # Canvas diving suit
    
    metallic = np.full((h, w), 140, dtype=np.uint8) # Default metal ~ 0.55
    metallic[is_teal] = 20 # Canvas ~ 0.08

    smoothness = np.full((h, w), 85, dtype=np.uint8) # Default ~ 0.33
    smoothness[is_teal] = 55 # Canvas matte ~ 0.22

    # Edges/screws highlights
    edges = cv2.Canny(gray, 50, 140)
    metallic[edges > 0] = 210
    smoothness[edges > 0] = 160

    metallic_rgba = cv2.merge([metallic, metallic, metallic, smoothness])
    metallic_out = os.path.join(OUT_DIR, "HeavyOni_Metallic.png")
    cv2.imwrite(metallic_out, metallic_rgba)
    print(f"[OniTex] Saved Metallic: {metallic_out}")

    # Generate Emission Map for Glowing Red Eyes
    # In Top-Left quadrant (Front view):
    # Detect high saturation red eye apertures (in front face mask)
    emission = np.zeros((h, w, 3), dtype=np.uint8)
    front_quad = albedo[0:1024, 0:1024]
    
    # Red is prominent where R > 150 and R > G*1.8 and R > B*1.8
    r_front, g_front, b_front = front_quad[:, :, 2], front_quad[:, :, 1], front_quad[:, :, 0]
    red_eye_mask = (r_front > 140) & (r_front > g_front.astype(np.int32) * 1.5) & (r_front > b_front.astype(np.int32) * 1.5)
    # Filter only in helmet head area: Y in [150, 350], X in [400, 624]
    head_mask = np.zeros_like(red_eye_mask)
    head_mask[160:320, 420:600] = True
    eyes = red_eye_mask & head_mask

    # Glow color: Bright glowing neon orange-red (BGR: 20, 80, 255)
    emission_front = np.zeros_like(front_quad)
    emission_front[eyes] = [20, 90, 255]
    # Slight bloom blur
    emission_front = cv2.GaussianBlur(emission_front, (7, 7), 2.0)
    emission[0:1024, 0:1024] = emission_front

    emission_out = os.path.join(OUT_DIR, "HeavyOni_Emission.png")
    cv2.imwrite(emission_out, emission)
    print(f"[OniTex] Saved Emission: {emission_out}")

if __name__ == "__main__":
    main()
