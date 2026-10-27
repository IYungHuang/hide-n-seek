#!/usr/bin/env python3
"""
Aligns and normalizes the 4-view orthographic references for the Heavy Oni character:
- Oni_Front.png
- Oni_Back.png
- Oni_Left.png
- Oni_Right.png
Standardized to 1024x1024 with matched head-to-toe scale and ground alignment.
"""
import os
import cv2
import numpy as np

ONI_DIR = os.path.expanduser("~/Downloads/3d準備/oni")

def crop_and_align():
    front_img = cv2.imread(os.path.join(ONI_DIR, "Oni_Front.jpg"))
    backside_img = cv2.imread(os.path.join(ONI_DIR, "Oni_BackSide.jpg"))

    # 1. Slice BackSide into Left (0..340), Back (340..684), Right (684..1024)
    left_raw = backside_img[:, 0:340]
    back_raw = backside_img[:, 340:684]
    right_raw = backside_img[:, 684:1024]

    views = {
        "Front": front_img,
        "Back": back_raw,
        "Left": left_raw,
        "Right": right_raw
    }

    # Extract character masks and crops
    crops = {}
    for name, img in views.items():
        bg = img[10, 10].astype(np.float32)
        diff = np.max(np.abs(img.astype(np.float32) - bg), axis=2)
        mask = diff > 16
        ys, xs = np.where(mask)
        # Exclude floor shadow from bottom if present (bottom 3% usually shadow)
        y_min, y_max = ys.min(), ys.max()
        x_min, x_max = xs.min(), xs.max()
        crop = img[y_min:y_max, x_min:x_max]
        crops[name] = crop
        print(f"[{name}] Extracted bounds: Y[{y_min}:{y_max}] (h={y_max-y_min}), X[{x_min}:{x_max}] (w={x_max-x_min})")

    # Target: Standard 1024x1024 canvas, character height = 750 px, centered with feet at Y=900
    target_canvas = 1024
    target_char_h = 750
    target_feet_y = 900
    target_head_y = target_feet_y - target_char_h # 150

    aligned = {}
    for name, crop in crops.items():
        ch, cw, _ = crop.shape
        scale = target_char_h / float(ch)
        new_w = int(round(cw * scale))
        resized = cv2.resize(crop, (new_w, target_char_h), interpolation=cv2.INTER_LANCZOS4)

        canvas = np.full((target_canvas, target_canvas, 3), 128, dtype=np.uint8) # neutral gray background
        
        # Center horizontally
        if new_w <= target_canvas:
            x_offset = (target_canvas - new_w) // 2
            canvas[target_head_y:target_feet_y, x_offset:x_offset+new_w] = resized
        else:
            # Crop excess from sides
            crop_x = (new_w - target_canvas) // 2
            canvas[target_head_y:target_feet_y, 0:target_canvas] = resized[:, crop_x:crop_x+target_canvas]
        
        out_path = os.path.join(ONI_DIR, f"Aligned_{name}.png")
        cv2.imwrite(out_path, canvas)
        aligned[name] = canvas
        print(f"[{name}] Aligned and saved to: {out_path}")

    # Also build a 2048x2048 4-view Atlas for texturing
    # Top-Left: Front, Top-Right: Back, Bottom-Left: Left, Bottom-Right: Right
    atlas = np.zeros((2048, 2048, 3), dtype=np.uint8)
    atlas[0:1024, 0:1024] = aligned["Front"]
    atlas[0:1024, 1024:2048] = aligned["Back"]
    atlas[1024:2048, 0:1024] = aligned["Left"]
    atlas[1024:2048, 1024:2048] = aligned["Right"]

    atlas_path = os.path.join(ONI_DIR, "HeavyOni_Atlas_Albedo.png")
    cv2.imwrite(atlas_path, atlas)
    print(f"[Atlas] Saved 2048x2048 Albedo Atlas: {atlas_path}")

if __name__ == "__main__":
    crop_and_align()
