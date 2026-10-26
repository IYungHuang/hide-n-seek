"""Make the RoboticArm surface textures from the 2026-10-25 turnaround sheets.

Only flat, feature-free patches are used, so no painted bolts, glands or
monitor end up baked onto modelled geometry:

    RoboticArm_Metal.png   teal-grey painted steel with rust, tiled from a clean
                           patch of the side view's cabinet face
    RoboticArm_Hazard.png  yellow/black hazard stripe, from the side view

Run with system python3 (Pillow + numpy):

    python3 tools/blender/robotic_arm_textures.py
"""

import os

import numpy as np
from PIL import Image

REF = os.path.expanduser("~/Downloads/3d準備/robot-arm")
SIDE = os.path.join(REF, "截圖 2026-10-25 中午12.31.02.png")
OUT = os.path.join(os.path.expanduser("~/hide-n-seek"), "Assets", "Art", "Props", "Textures")
SIZE = 1024


def mirror_tile(patch, size):
    """Mirror a patch into a 2x2 block so its edges meet seamlessly, then resize."""
    top = np.concatenate([patch, patch[:, ::-1]], axis=1)
    bottom = np.concatenate([patch[::-1, :], patch[::-1, ::-1]], axis=1)
    block = np.concatenate([top, bottom], axis=0)
    return Image.fromarray(block).resize((size, size), Image.LANCZOS)


def grain(image, amount, seed):
    rng = np.random.default_rng(seed)
    array = np.asarray(image).astype(np.float32)
    noise = rng.normal(0.0, amount, size=array.shape[:2])[..., None]
    return Image.fromarray(np.clip(array + noise, 0, 255).astype(np.uint8))


def metal():
    side = Image.open(SIDE).convert("RGB")
    patch = np.asarray(side.crop((360, 1000, 460, 1100)))   # clean teal, no stickers
    tile = mirror_tile(patch, SIZE)
    tile = grain(tile, 6.0, seed=3)
    tile.save(os.path.join(OUT, "RoboticArm_Metal.png"))
    mean = np.asarray(tile).reshape(-1, 3).mean(axis=0)
    print("metal mean colour", tuple(int(v) for v in mean))


def hazard():
    side = Image.open(SIDE).convert("RGB")
    strip = np.asarray(side.crop((450, 790, 730, 830)))
    tile = Image.fromarray(strip).resize((SIZE, 256), Image.LANCZOS)
    tile = grain(tile, 4.0, seed=5)
    tile.save(os.path.join(OUT, "RoboticArm_Hazard.png"))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    metal()
    hazard()
    print("textures written to", OUT)
