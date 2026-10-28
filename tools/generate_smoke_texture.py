#!/usr/bin/env python3
"""
Generates a high-quality 256x256 soft volumetric smoke puff texture
with multi-octave turbulence noise and smooth radial falloff.
"""
import os
import math
import numpy as np
from PIL import Image

OUT_PATH = "Assets/Art/Environment/Textures/Smoke_Puff.png"

def generate_smoke_texture(size=256):
    os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)
    
    # Generate coordinate grid [-1, 1]
    y, x = np.ogrid[-1:1:size*1j, -1:1:size*1j]
    r = np.sqrt(x*x + y*y)
    
    # Radial falloff (smooth hermite / cosine curve to 0 at r=1.0)
    radial_mask = np.clip(1.0 - r, 0.0, 1.0)
    # Smoothstep
    radial_mask = radial_mask * radial_mask * (3.0 - 2.0 * radial_mask)
    
    # Procedural multi-octave noise using trig harmonics
    noise = np.zeros((size, size), dtype=np.float32)
    freqs = [2.0, 4.0, 8.0, 16.0, 32.0]
    weights = [0.45, 0.25, 0.15, 0.10, 0.05]
    
    for f, w in zip(freqs, weights):
        theta = np.arctan2(y, x)
        harm = np.sin(x * f * 3.14 + np.cos(y * f * 2.5) * 1.5) * \
               np.cos(y * f * 3.14 + np.sin(x * f * 2.5) * 1.5)
        # Add swirl
        harm += np.sin(r * f * 4.0 + theta * 3.0) * 0.4
        noise += harm * w
        
    # Normalize noise to [0.5, 1.0] for soft billow variations
    noise = (noise - noise.min()) / (noise.max() - noise.min() + 1e-5)
    noise = 0.55 + 0.45 * noise
    
    # Combined alpha
    alpha = radial_mask * noise
    alpha = np.clip(alpha * 1.35, 0.0, 1.0) # boost core density
    alpha = (alpha * 255.0).astype(np.uint8)
    
    # Smoke color: off-white / light slate gray
    # Core has slight warm tint, edges cooler
    base_color = 235
    r_ch = np.full((size, size), base_color, dtype=np.uint8)
    g_ch = np.full((size, size), base_color, dtype=np.uint8)
    b_ch = np.full((size, size), base_color + 5, dtype=np.uint8)
    
    rgba = np.dstack([r_ch, g_ch, b_ch, alpha])
    img = Image.fromarray(rgba, mode="RGBA")
    img.save(OUT_PATH)
    print(f"[Smoke] Saved procedural smoke puff texture to: {OUT_PATH}")

if __name__ == "__main__":
    generate_smoke_texture()
