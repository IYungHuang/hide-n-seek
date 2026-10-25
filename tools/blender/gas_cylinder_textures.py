#!/usr/bin/env python3
"""Prepare the gas-cylinder turnaround for projection.

The three views (front / side / back) were generated with a dark studio
background and a soft white cut-out glow.  Projecting them raw would paint a
grey halo around every silhouette, so each view is cut out, the background is
in-painted with the nearest silhouette colours, and the result is cropped to
the object's bounding box.

Panel -> world mapping (kept in sync with gas_cylinder_array.py):

    front : x -0.55..0.55,  z 0..1.90   (image left = -X)
    side  : y +0.35..-0.35, z 0..1.90   (image left = back, right = front)
    back  : x +0.55..-0.55, z 0..1.90   (image left = +X)

Run with the system python (numpy + Pillow):

    python3 tools/blender/gas_cylinder_textures.py
"""

import glob
import os

import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as ndi

SRC = os.path.expanduser("~/Downloads/3d準備/gascan")
PROJECT = "/Users/appgongyong/hide-n-seek"
OUT = os.path.join(PROJECT, "Assets", "Art", "Props", "Textures")
PANEL_HEIGHT = 1024

# image index -> (output name, mirror horizontally when mapping)
VIEWS = {
    "front": "GasCylinderArray_Front.png",
    "side": "GasCylinderArray_Side.png",
    "back": "GasCylinderArray_Back.png",
}


def source_files():
    files = sorted(glob.glob(os.path.join(SRC, "*.png")))
    if len(files) != 3:
        raise SystemExit("expected the three turnaround PNGs in %s, found %d" % (SRC, len(files)))
    # 11.39.40 = front (wheel centred), 11.39.57 = side, 11.40.09 = back
    order = []
    for key in ("11.39.40", "11.39.57", "11.40.09"):
        match = [f for f in files if key in os.path.basename(f)]
        if not match:
            raise SystemExit("missing view %s in %s" % (key, SRC))
        order.append(match[0])
    return dict(zip(("front", "side", "back"), order))


def foreground_mask(rgb):
    """Silhouette: the prop is textured and green/rust; the studio is smooth.

    Local contrast finds the prop even where the paint is desaturated, and a
    largest-component + hole fill pass turns that into one solid silhouette.
    """
    a = rgb.astype(np.float32)
    lum = a.mean(2)
    mean = ndi.uniform_filter(lum, 7)
    sq = ndi.uniform_filter(lum * lum, 7)
    std = np.sqrt(np.maximum(sq - mean * mean, 0.0))
    sat = a.max(2) - a.min(2)
    candidate = (std > 5.0) | (sat > 22.0)

    candidate = ndi.binary_closing(candidate, np.ones((7, 7)))
    candidate = ndi.binary_fill_holes(candidate)
    labels, count = ndi.label(candidate)
    if count == 0:
        raise SystemExit("could not find the prop silhouette")
    sizes = ndi.sum(candidate, labels, range(1, count + 1))
    mask = labels == (1 + int(np.argmax(sizes)))
    return ndi.binary_dilation(mask, iterations=2)


def inpaint(rgb, mask):
    """Push silhouette colours outward into the background (multi-scale fill)."""
    h, w = mask.shape
    scale = 3
    sw, sh = max(2, w // scale), max(2, h // scale)
    small = np.asarray(Image.fromarray(rgb).resize((sw, sh), Image.BILINEAR)).astype(np.float32)
    # start the fill inside the painted edge, so the silhouette's dark outline
    # does not spread outwards as a black halo
    inner = ndi.binary_erosion(mask, iterations=4)
    known = np.asarray(Image.fromarray((inner * 255).astype(np.uint8)).resize((sw, sh), Image.NEAREST)) > 127
    work = small.copy()
    work[~known] = 0.0
    weight = known.astype(np.float32)

    for _ in range(120):
        if known.all():
            break
        padded_c = np.pad(work, ((1, 1), (1, 1), (0, 0)), mode="edge")
        padded_w = np.pad(weight, ((1, 1), (1, 1)), mode="edge")
        acc = np.zeros_like(work)
        accw = np.zeros_like(weight)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += padded_c[1 + dy:1 + dy + work.shape[0], 1 + dx:1 + dx + work.shape[1]]
            accw += padded_w[1 + dy:1 + dy + work.shape[0], 1 + dx:1 + dx + work.shape[1]]
        grow = (~known) & (accw > 0.0)
        work[grow] = acc[grow] / accw[grow, None]
        weight[grow] = 1.0
        known |= grow
    if not known.all():               # safety net for huge empty corners
        work[~known] = work[known].mean(axis=0)

    filled = np.asarray(
        Image.fromarray(work.clip(0, 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    ).astype(np.float32)
    filled = np.asarray(
        Image.fromarray(filled.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9))
    ).astype(np.float32)
    out = rgb.astype(np.float32)
    out[~mask] = filled[~mask]

    # feather the seam: blur only the (former) background pixels
    blurred = np.asarray(
        Image.fromarray(out.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2))
    ).astype(np.float32)
    edge = np.asarray(
        Image.fromarray((~mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3))
    ).astype(np.float32)[..., None] / 255.0
    return (out * (1.0 - edge) + blurred * edge).clip(0, 255).astype(np.uint8)


def crop_panel(rgb, mask):
    ys, xs = np.where(mask)
    pad = 4
    x0, x1 = max(0, xs.min() - pad), min(rgb.shape[1], xs.max() + 1 + pad)
    y0, y1 = max(0, ys.min() - pad), min(rgb.shape[0], ys.max() + 1 + pad)
    panel = rgb[y0:y1, x0:x1]
    height = PANEL_HEIGHT
    width = max(1, int(round(panel.shape[1] * height / panel.shape[0])))
    image = Image.fromarray(panel).resize((width, height), Image.LANCZOS)
    return image, (x0, y0, x1, y1)


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, path in source_files().items():
        image = Image.open(path).convert("RGB")
        rgb = np.asarray(image)
        mask = foreground_mask(rgb)
        filled = inpaint(rgb, mask)
        panel, box = crop_panel(filled, mask)
        target = os.path.join(OUT, VIEWS[name])
        panel.save(target)
        print("PANEL %-5s %s %s box=%s" % (name, target, panel.size, box))


if __name__ == "__main__":
    main()
