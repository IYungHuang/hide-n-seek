#!/usr/bin/env python3
import os
import glob
import cv2
import numpy as np

BASE_DIR = "Assets/Textures/Walls/Base"
DECAL_DIR = "Assets/Textures/Walls/Decals"

def ensure_dirs():
    os.makedirs(BASE_DIR, exist_ok=True)
    os.makedirs(DECAL_DIR, exist_ok=True)

def generate_normal_map(image_path: str, output_path: str, strength: float = 3.6):
    """從 2D Albedo 貼圖計算 Sobel 梯度並輸出 Unity 標準 Normal Map"""
    img = cv2.imread(image_path)
    if img is None:
        raise FileNotFoundError(f"Cannot read image: {image_path}")

    gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
    gray = cv2.GaussianBlur(gray, (5, 5), 1.2)

    grad_x = cv2.Sobel(gray, cv2.CV_32F, 1, 0, ksize=3)
    grad_y = cv2.Sobel(gray, cv2.CV_32F, 0, 1, ksize=3)

    dx = grad_x * (strength / 255.0)
    dy = grad_y * (strength / 255.0)
    dz = np.ones_like(gray, dtype=np.float32)

    norm = np.sqrt(dx**2 + dy**2 + dz**2)
    nx = dx / norm
    ny = dy / norm
    nz = dz / norm

    # 映射至 Unity 標準 RGB 法線空間 (Y 軸反轉配合 OpenGL/Unity 慣例)
    r = np.clip((nx + 1.0) * 127.5, 0, 255).astype(np.uint8)
    g = np.clip(((-ny) + 1.0) * 127.5, 0, 255).astype(np.uint8)
    b = np.clip((nz + 1.0) * 127.5, 0, 255).astype(np.uint8)

    normal_map = cv2.merge([b, g, r])
    cv2.imwrite(output_path, normal_map)
    print(f"[NormalGen] Created: {output_path}")

def generate_sector_decal(plate_img: np.ndarray, label_text: str, sub_text: str, output_path: str):
    """合成具邊緣磨損 Alpha 遮罩、黃黑警示條與噴漆編號的貼片"""
    h, w = 512, 512
    base = cv2.resize(plate_img, (w, h), interpolation=cv2.INTER_AREA)
    decal = cv2.cvtColor(base, cv2.COLOR_BGR2BGRA)

    # 1. 建立圓角矩形軟邊 Alpha 遮罩
    mask = np.zeros((h, w), dtype=np.uint8)
    margin = 24
    cv2.rectangle(mask, (margin, margin), (w - margin, h - margin), 255, thickness=-1)
    mask = cv2.GaussianBlur(mask, (21, 21), 0)

    # 2. 繪製底部黃黑斜紋警示帶
    stripe_h = 72
    stripe_y1 = h - margin - stripe_h
    stripe_y2 = h - margin
    cv2.rectangle(decal, (margin, stripe_y1), (w - margin, stripe_y2), (20, 20, 20, 255), thickness=-1)

    stripe_overlay = decal.copy()
    step = 48
    for x in range(-stripe_h, w + stripe_h, step):
        pts = np.array([
            [x, stripe_y1],
            [x + step // 2, stripe_y1],
            [x + step // 2 - stripe_h, stripe_y2],
            [x - stripe_h, stripe_y2]
        ], dtype=np.int32)
        cv2.fillPoly(stripe_overlay, [pts], (0, 195, 245, 255))

    roi_orig = decal[stripe_y1:stripe_y2, margin:w-margin]
    roi_over = stripe_overlay[stripe_y1:stripe_y2, margin:w-margin]
    cv2.addWeighted(roi_over, 0.75, roi_orig, 0.25, 0, roi_orig)

    # 3. 繪製外框工業邊線
    cv2.rectangle(decal, (margin + 8, margin + 8), (w - margin - 8, h - margin - 8), (70, 75, 80, 255), thickness=4)

    # 4. 繪製主編號噴漆文字 (如 SEC-01)
    font = cv2.FONT_HERSHEY_DUPLEX
    (tw, th), _ = cv2.getTextSize(label_text, font, 2.2, 6)
    tx = (w - tw) // 2
    ty = (h // 2) - 10
    cv2.putText(decal, label_text, (tx + 3, ty + 3), font, 2.2, (10, 10, 10, 255), 8, cv2.LINE_AA)
    cv2.putText(decal, label_text, (tx, ty), font, 2.2, (225, 230, 230, 255), 6, cv2.LINE_AA)

    # 5. 繪製副標題 (如 HEX [0, 0] // 8S LIMIT)
    (sw, sh), _ = cv2.getTextSize(sub_text, font, 0.75, 2)
    sx = (w - sw) // 2
    sy = ty + 55
    cv2.putText(decal, sub_text, (sx, sy), font, 0.75, (80, 180, 250, 255), 2, cv2.LINE_AA)

    # 套用 Alpha 通道
    decal[:, :, 3] = mask
    cv2.imwrite(output_path, decal)

def main():
    ensure_dirs()
    albedo_files = sorted([p for p in glob.glob(os.path.join(BASE_DIR, "*_Albedo.*")) if not p.endswith(".meta")])
    if not albedo_files:
        print(f"[Warning] No *_Albedo.* files found in {BASE_DIR}")
        return

    # 1. 為所有基礎牆面生成 Normal Map (使用溫和梯度強度 3.2~3.8，消除高頻粗糙反光噪點)
    for path in albedo_files:
        prefix = os.path.basename(path).split("_Albedo")[0]
        normal_out = os.path.join(BASE_DIR, f"{prefix}_Normal.png")
        strength = 3.8 if "IronArmor" in prefix or "Perforated" in prefix else 3.2
        generate_normal_map(path, normal_out, strength=strength)

    # 2. 選取鐵板作為 Decal 基底，生成 4x4 房間貼片與共用法線貼圖
    armor_candidates = [p for p in albedo_files if "IronArmor" in p]
    plate_source = armor_candidates[0] if armor_candidates else albedo_files[0]
    plate_img = cv2.imread(plate_source)

    decal_normal_out = os.path.join(DECAL_DIR, "Decal_Plate_Normal.png")
    generate_normal_map(plate_source, decal_normal_out, strength=3.5)

    idx = 1
    for r in range(4):
        for c in range(4):
            label = f"SEC-{idx:02d}"
            sub = f"HEX [{r},{c}] // 8S LIMIT"
            out_file = os.path.join(DECAL_DIR, f"Decal_Sector_{r}_{c}_Albedo.png")
            generate_sector_decal(plate_img, label, sub, out_file)
            idx += 1

    print("[Success] All wall normal maps and 16 sector decals generated.")

if __name__ == "__main__":
    main()
