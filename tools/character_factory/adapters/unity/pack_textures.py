"""Neutral PBR -> Unity channel packing (pure ``numpy`` + ``PIL``, no OpenCV).

Neutral inputs (Spec section 2.3): ``Albedo`` (sRGB), ``Normal`` (linear, OpenGL ``+Y``),
``Metallic`` / ``Roughness`` / ``AO`` (linear grey, roughness never smoothness), ``Emission``
(sRGB, optional).

Outputs:

* Built-in Standard / URP Lit: ``MetallicGlossMap`` RGBA = ``(M, M, M, 1 - R)``, plus Albedo,
  Normal (copied: Unity reads OpenGL ``+Y``), Occlusion and Emission.
* HDRP Lit: ``MaskMap`` RGBA = ``(M, AO, DetailMask, 1 - R)`` with DetailMask ``0`` by default,
  plus Albedo, Normal, Emission.
"""

from __future__ import annotations

import os
import shutil
from typing import Dict, Mapping, Optional, Tuple

import numpy as np

PIPELINES = ("builtin", "urp", "hdrp")

NEUTRAL_NAMES = {
    "albedo": ("Albedo", "BaseColor", "Base_Color", "Diffuse"),
    "normal": ("Normal", "Normal_GL", "NormalGL"),
    "metallic": ("Metallic", "Metalness"),
    "roughness": ("Roughness",),
    "ao": ("AO", "Occlusion", "AmbientOcclusion"),
    "emission": ("Emission", "Emissive"),
}


def _to_unit_gray(img) -> np.ndarray:
    """PIL image -> float64 ``(h, w)`` in 0..1. Colour images use the first channel (data maps
    store the value in every channel; luminance weighting would scale it)."""
    mode = img.mode
    if mode in ("I;16", "I;16B", "I;16L"):
        return np.asarray(img, dtype=np.float64) / 65535.0
    if mode == "I":
        arr = np.asarray(img, dtype=np.float64)
        return arr / (65535.0 if arr.max() > 255 else 255.0)
    if mode == "F":
        return np.clip(np.asarray(img, dtype=np.float64), 0.0, 1.0)
    if mode in ("L", "LA", "P"):
        return np.asarray(img.convert("L"), dtype=np.float64) / 255.0
    return np.asarray(img.convert("RGB"), dtype=np.float64)[:, :, 0] / 255.0


def load_gray(path: str, size: Optional[Tuple[int, int]] = None) -> np.ndarray:
    from PIL import Image

    with Image.open(path) as img:
        img.load()
        if size is not None and img.size != size:
            img = img.resize(size, Image.BILINEAR) if img.mode in ("L", "RGB", "RGBA", "F") else \
                img.convert("RGB").resize(size, Image.BILINEAR)
        return _to_unit_gray(img)


def _u8(a: np.ndarray) -> np.ndarray:
    return np.clip(np.rint(np.asarray(a, dtype=np.float64) * 255.0), 0, 255).astype(np.uint8)


def _match(a: np.ndarray, shape: Tuple[int, int], fill: float) -> np.ndarray:
    if a is None:
        return np.full(shape, fill, dtype=np.float64)
    a = np.asarray(a, dtype=np.float64)
    if a.ndim == 0:
        return np.full(shape, float(a), dtype=np.float64)
    if a.shape != shape:
        raise ValueError(f"map shape {a.shape} != {shape}; resize before packing")
    return a


def pack_metallic_gloss(metallic: np.ndarray, roughness: np.ndarray) -> np.ndarray:
    """Built-in Standard / URP Lit ``MetallicGlossMap``: uint8 RGBA ``(M, M, M, 1 - R)``."""
    m = np.asarray(metallic, dtype=np.float64)
    r = _match(roughness, m.shape, 0.5)
    m = np.clip(m, 0.0, 1.0)
    smooth = 1.0 - np.clip(r, 0.0, 1.0)
    return np.stack([_u8(m), _u8(m), _u8(m), _u8(smooth)], axis=-1)


def pack_hdrp_mask_map(metallic: np.ndarray, roughness: np.ndarray, ao: Optional[np.ndarray] = None,
                       detail_mask: Optional[np.ndarray] = None) -> np.ndarray:
    """HDRP Lit ``MaskMap``: uint8 RGBA ``(M, AO, DetailMask, 1 - R)``; AO defaults to 1, detail to 0."""
    m = np.clip(np.asarray(metallic, dtype=np.float64), 0.0, 1.0)
    shape = m.shape
    r = np.clip(_match(roughness, shape, 0.5), 0.0, 1.0)
    o = np.clip(_match(ao, shape, 1.0), 0.0, 1.0)
    d = np.clip(_match(detail_mask, shape, 0.0), 0.0, 1.0)
    return np.stack([_u8(m), _u8(o), _u8(d), _u8(1.0 - r)], axis=-1)


def find_neutral_maps(src_dir: str, prefix: str = "") -> Dict[str, str]:
    """Locate neutral maps in ``src_dir`` by conventional names (``[prefix_]Albedo.png`` ...)."""
    found: Dict[str, str] = {}
    try:
        files = os.listdir(src_dir)
    except FileNotFoundError:
        return found
    lower = {f.lower(): f for f in files}
    for key, stems in NEUTRAL_NAMES.items():
        for stem in stems:
            for cand in (f"{prefix}_{stem}" if prefix else stem, stem):
                for ext in (".png", ".tga", ".tif", ".tiff", ".jpg"):
                    hit = lower.get((cand + ext).lower())
                    if hit:
                        found[key] = os.path.join(src_dir, hit)
                        break
                if key in found:
                    break
            if key in found:
                break
    return found


def pack_unity_textures(
    src_dir: Optional[str] = None,
    out_dir: str = ".",
    pipeline: str = "builtin",
    prefix: str = "",
    maps: Optional[Mapping[str, str]] = None,
    detail_mask_path: Optional[str] = None,
) -> Dict[str, object]:
    """Pack neutral maps for one Unity render pipeline and write PNGs into ``out_dir``.

    ``maps`` (``{"albedo": path, "normal": path, ...}``) overrides discovery in ``src_dir``.
    Returns the manifest ``textures`` block: file names relative to ``out_dir`` plus
    ``pipeline`` and the packing rule used.
    """
    from PIL import Image

    pipeline = pipeline.lower()
    if pipeline not in PIPELINES:
        raise ValueError(f"pipeline must be one of {PIPELINES}")
    paths = dict(find_neutral_maps(src_dir, prefix) if src_dir else {})
    paths.update({k: v for k, v in (maps or {}).items() if v})
    if "metallic" not in paths and "roughness" not in paths:
        raise FileNotFoundError("need at least a Metallic or Roughness map to pack")
    os.makedirs(out_dir, exist_ok=True)

    ref_path = paths.get("albedo") or paths.get("metallic") or paths.get("roughness")
    with Image.open(ref_path) as ref:
        size = ref.size
    shape = (size[1], size[0])
    metallic = load_gray(paths["metallic"], size) if "metallic" in paths else np.zeros(shape)
    roughness = load_gray(paths["roughness"], size) if "roughness" in paths else np.full(shape, 0.5)
    ao = load_gray(paths["ao"], size) if "ao" in paths else None

    stem = f"{prefix}_" if prefix else ""
    out: Dict[str, object] = {"pipeline": pipeline}

    def copy(key: str, name: str) -> None:
        if key in paths:
            dst = os.path.join(out_dir, f"{stem}{name}.png")
            if os.path.abspath(paths[key]) != os.path.abspath(dst):
                if paths[key].lower().endswith(".png"):
                    shutil.copyfile(paths[key], dst)
                else:
                    with Image.open(paths[key]) as im:
                        im.save(dst)
            out[key] = os.path.basename(dst)

    copy("albedo", "Albedo")
    copy("normal", "Normal")
    copy("emission", "Emission")
    if pipeline in ("builtin", "urp"):
        rgba = pack_metallic_gloss(metallic, roughness)
        name = f"{stem}MetallicGlossMap.png"
        Image.fromarray(rgba).save(os.path.join(out_dir, name))
        out["metallic_gloss"] = name
        out["packing"] = "MetallicGlossMap RGB=Metallic A=1-Roughness"
        if ao is not None:
            name = f"{stem}Occlusion.png"
            Image.fromarray(_u8(ao)).save(os.path.join(out_dir, name))
            out["ao"] = name
    else:
        detail = load_gray(detail_mask_path, size) if detail_mask_path else None
        rgba = pack_hdrp_mask_map(metallic, roughness, ao, detail)
        name = f"{stem}MaskMap.png"
        Image.fromarray(rgba).save(os.path.join(out_dir, name))
        out["mask_map"] = name
        out["packing"] = "MaskMap R=Metallic G=AO B=DetailMask A=1-Roughness"
    return out


def pack_multi_slot_unity_textures(
    slots_map: Mapping[str, str],
    out_root: str,
    pipeline: str = "urp",
) -> Dict[str, Dict[str, object]]:
    """Pack Neutral PBR maps for multiple material slots (e.g. ``Body`` & ``HeadHands``)."""
    results: Dict[str, Dict[str, object]] = {}
    for slot_name, src_dir in slots_map.items():
        slot_out = os.path.join(out_root, slot_name)
        packed = pack_unity_textures(src_dir=src_dir, out_dir=slot_out, pipeline=pipeline, prefix=slot_name)
        # Store paths relative to out_root parent or out_root
        rel_packed: Dict[str, object] = {}
        for k, v in packed.items():
            if k in ("albedo", "normal", "emission", "metallic_gloss", "ao", "mask_map") and isinstance(v, str):
                rel_packed[k] = f"{slot_name}/{v}"
            else:
                rel_packed[k] = v
        results[slot_name] = rel_packed
    return results


def main(argv=None) -> int:
    import argparse
    import json

    ap = argparse.ArgumentParser(description="Pack Neutral PBR maps for Unity (Built-in/URP/HDRP).")
    ap.add_argument("src_dir")
    ap.add_argument("out_dir")
    ap.add_argument("--pipeline", default="builtin", choices=PIPELINES)
    ap.add_argument("--prefix", default="")
    args = ap.parse_args(argv)
    print(json.dumps(pack_unity_textures(args.src_dir, args.out_dir, args.pipeline, args.prefix), indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
