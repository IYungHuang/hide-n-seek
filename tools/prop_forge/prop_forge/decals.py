"""Stencil decal generation and Metallic+Smoothness channel packing using PIL and NumPy."""

import os
from typing import Iterable, List
import numpy as np
from PIL import Image, ImageDraw, ImageFont


def _load_fonts():
    try:
        return (
            ImageFont.truetype("/System/Library/Fonts/Helvetica.ttc", 24),
            ImageFont.truetype("/System/Library/Fonts/Helvetica.ttc", 20),
            ImageFont.truetype("/System/Library/Fonts/Helvetica.ttc", 12),
        )
    except Exception:
        return (
            ImageFont.load_default(size=24),
            ImageFont.load_default(size=20),
            ImageFont.load_default(size=12),
        )


def generate_stencil_decals(out_textures_dir: str) -> List[str]:
    """Generate crisp stenciled nameplate decals into `out_textures_dir`."""
    os.makedirs(out_textures_dir, exist_ok=True)
    font_lg, font_md, font_sm = _load_fonts()
    rng = np.random.default_rng(77)
    written: List[str] = []

    # 1. Prop_SeismicHeader_Albedo.png (512x128)
    w, h = 512, 128
    img = Image.new("RGB", (w, h), (62, 74, 52))
    arr = np.asarray(img, dtype=np.float32)
    arr = np.clip(arr + rng.normal(0, 5.5, (h, w, 1)), 0, 255).astype(np.uint8)
    img = Image.fromarray(arr, "RGB")
    draw = ImageDraw.Draw(img)
    draw.text((256, 36), "ANALOG SEISMIC RECORDER", fill=(225, 224, 210), font=font_lg, anchor="mm")
    draw.text((256, 66), "MODEL S-65", fill=(225, 224, 210), font=font_md, anchor="mm")
    draw.rectangle((196, 88, 316, 114), fill=(36, 38, 40), outline=(150, 152, 148), width=2)
    draw.text((256, 101), "SER. 1965-0482", fill=(205, 205, 198), font=font_sm, anchor="mm")
    header_path = os.path.join(out_textures_dir, "Prop_SeismicHeader_Albedo.png")
    img.save(header_path)
    written.append(header_path)

    # 2. Prop_LampTag_Albedo.png (256x128)
    lw, lh = 256, 128
    limg = Image.new("RGB", (lw, lh), (168, 172, 176))
    larr = np.asarray(limg, dtype=np.float32)
    limg = Image.fromarray(np.clip(larr + rng.normal(0, 8.0, (lh, lw, 1)), 0, 255).astype(np.uint8), "RGB")
    ldraw = ImageDraw.Draw(limg)
    ldraw.rectangle((4, 4, lw - 5, lh - 5), outline=(65, 68, 72), width=3)
    ldraw.ellipse((14, 54, 30, 70), fill=(90, 92, 95), outline=(45, 45, 48), width=2)
    ldraw.ellipse((lw - 30, 54, lw - 14, 70), fill=(90, 92, 95), outline=(45, 45, 48), width=2)
    ldraw.text((128, 38), "B3G-200", fill=(32, 34, 36), font=font_lg, anchor="mm")
    ldraw.text((128, 68), "GOST 1965", fill=(38, 40, 42), font=font_md, anchor="mm")
    ldraw.text((128, 96), "EX-PROOF 220V", fill=(50, 52, 54), font=font_sm, anchor="mm")
    tag_path = os.path.join(out_textures_dir, "Prop_LampTag_Albedo.png")
    limg.save(tag_path)
    written.append(tag_path)

    # 3. Prop_CabinetTag_Albedo.png (256x128)
    cw, ch = 256, 128
    cimg = Image.new("RGB", (cw, ch), (48, 58, 54))
    carr = np.asarray(cimg, dtype=np.float32)
    cimg = Image.fromarray(np.clip(carr + rng.normal(0, 6.0, (ch, cw, 1)), 0, 255).astype(np.uint8), "RGB")
    cdraw = ImageDraw.Draw(cimg)
    cdraw.rectangle((4, 4, cw - 5, ch - 5), outline=(140, 146, 142), width=3)
    cdraw.ellipse((14, 54, 30, 70), fill=(120, 124, 122), outline=(36, 40, 38), width=2)
    cdraw.ellipse((cw - 30, 54, cw - 14, 70), fill=(120, 124, 122), outline=(36, 40, 38), width=2)
    cdraw.text((128, 42), "TOOLS & RECORDS", fill=(224, 224, 212), font=font_md, anchor="mm")
    cdraw.text((128, 78), "SEC-04", fill=(210, 190, 110), font=font_lg, anchor="mm")
    cab_path = os.path.join(out_textures_dir, "Prop_CabinetTag_Albedo.png")
    cimg.save(cab_path)
    written.append(cab_path)

    return written


def pack_metallic_maps(temp_dir: str, out_textures_dir: str, prefixes: Iterable[str]) -> List[str]:
    """Pack `{prefix}_MetalTmp.png` (RGB) + `255 - {prefix}_RoughTmp.png` (Alpha) into Unity RGBA MetallicGlossMap."""
    os.makedirs(out_textures_dir, exist_ok=True)
    written: List[str] = []
    for prefix in prefixes:
        metal_tmp = os.path.join(temp_dir, f"{prefix}_MetalTmp.png")
        rough_tmp = os.path.join(temp_dir, f"{prefix}_RoughTmp.png")
        if not (os.path.exists(metal_tmp) and os.path.exists(rough_tmp)):
            continue
        m_arr = np.asarray(Image.open(metal_tmp).convert("L"), dtype=np.uint8)
        r_arr = np.asarray(Image.open(rough_tmp).convert("L"), dtype=np.uint8)
        s_arr = (255 - r_arr).astype(np.uint8)
        rgba = np.stack([m_arr, m_arr, m_arr, s_arr], axis=-1)
        out_path = os.path.join(out_textures_dir, f"{prefix}_Metallic.png")
        Image.fromarray(rgba, mode="RGBA").save(out_path)
        written.append(out_path)
    return written
