#!/usr/bin/env python3
"""
Processes the official Meshy PBR textures for Unity Standard Shader:
- Copies Albedo -> HeavyOni_Albedo.png
- Copies Normal -> HeavyOni_Normal.png
- Packs Metallic (RGB) + (255 - Roughness) as Smoothness in Alpha -> HeavyOni_Metallic.png
- Generates glowing eye emission -> HeavyOni_Emission.png
"""
import os
import cv2
import numpy as np

MESHY_DIR = "/Users/appgongyong/Downloads/Meshy_AI_Rustbound_Juggernaut_20261027_texture_fbx"
OUT_DIR = "Assets/Art/Characters/Textures"

def process_textures():
    os.makedirs(OUT_DIR, exist_ok=True)

    albedo_src = os.path.join(MESHY_DIR, "Meshy_AI_Rustbound_Juggernaut_20261027_texture.png")
    normal_src = os.path.join(MESHY_DIR, "Meshy_AI_Rustbound_Juggernaut_20261027_texture_normal.png")
    metallic_src = os.path.join(MESHY_DIR, "Meshy_AI_Rustbound_Juggernaut_20261027_texture_metallic.png")
    roughness_src = os.path.join(MESHY_DIR, "Meshy_AI_Rustbound_Juggernaut_20261027_texture_roughness.png")

    albedo = cv2.imread(albedo_src)
    normal = cv2.imread(normal_src)
    metallic = cv2.imread(metallic_src, cv2.IMREAD_GRAYSCALE)
    roughness = cv2.imread(roughness_src, cv2.IMREAD_GRAYSCALE)

    if albedo is None or normal is None or metallic is None or roughness is None:
        raise FileNotFoundError("Missing one of the Meshy texture files!")

    h, w, _ = albedo.shape
    print(f"Texture dimensions: {w}x{h}")

    # 1. Albedo
    albedo_dst = os.path.join(OUT_DIR, "HeavyOni_Albedo.png")
    cv2.imwrite(albedo_dst, albedo)
    print(f"[PBR] Saved Albedo: {albedo_dst}")

    # 2. Normal (Ensure clean 8-bit normal map)
    normal_dst = os.path.join(OUT_DIR, "HeavyOni_Normal.png")
    cv2.imwrite(normal_dst, normal)
    print(f"[PBR] Saved Normal: {normal_dst}")

    # 3. MetallicGlossMap (R=Metallic, G=Metallic, B=Metallic, A=Smoothness)
    smoothness = 255 - roughness
    metallic_gloss = cv2.merge([metallic, metallic, metallic, smoothness])
    metallic_dst = os.path.join(OUT_DIR, "HeavyOni_Metallic.png")
    cv2.imwrite(metallic_dst, metallic_gloss)
    print(f"[PBR] Saved MetallicGlossMap: {metallic_dst}")

    # 4. Emission Map for glowing eyes
    # High-red saturated pixels in the helmet visor area
    b, g, r = cv2.split(albedo)
    red_mask = (r > 150) & (r > g.astype(np.int32) * 1.6) & (r > b.astype(np.int32) * 1.6)
    
    emission = np.zeros_like(albedo)
    # Bright orange-red glow
    emission[red_mask] = [20, 80, 255]
    if np.any(red_mask):
        emission = cv2.GaussianBlur(emission, (5, 5), 1.5)
    emission_dst = os.path.join(OUT_DIR, "HeavyOni_Emission.png")
    cv2.imwrite(emission_dst, emission)
    print(f"[PBR] Saved Emission: {emission_dst}")

if __name__ == "__main__":
    process_textures()
