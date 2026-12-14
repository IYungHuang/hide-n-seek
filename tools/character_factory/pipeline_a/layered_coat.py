"""Plan B: Layered Outer Coat + Lightweight SpringBone Standard Template.

Tailors a hollow-shell belted hospital gown (or future layered coat preset) onto any
``canonical_humanoid_v1`` A4 Blender rig, adds ``CoatHem_*_1..4`` and ``BeltTie_*_1..3``
SpringBone chains parented to ``Pelvis``, assigns deterministic zero-bleed weights, and
generates weathered woven-cotton PBR textures.
"""

from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path
from typing import Any, Dict, List, Mapping, Optional, Sequence, Tuple

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

COAT_HEM_CHAIN_PREFIXES: Tuple[str, ...] = (
    "CoatHem_FL_",
    "CoatHem_L_",
    "CoatHem_BL_",
    "CoatHem_BR_",
    "CoatHem_R_",
    "CoatHem_FR_",
)
# Angles around +Z where 0 deg = -Y (front), +90 deg = +X (left), +-180 deg = +Y (back).
COAT_HEM_ANGLES_DEG: Tuple[float, ...] = (28.0, 82.0, 142.0, -142.0, -82.0, -28.0)
BELT_TIE_PREFIXES: Tuple[str, ...] = ("BeltTie_L_", "BeltTie_R_")

COAT_PRESETS: Dict[str, Dict[str, Any]] = {
    "hospital_gown_belted": {
        "soft_material_kind": "ThinCloth",
        "hem_height_frac": 0.24,
        "waist_height_frac": 0.56,
        "sleeve_length_frac": 0.68,
        "torso_clearance_m": 0.015,
        "skirt_flare_m": 0.045,
        "sleeve_clearance_m": 0.022,
        "front_slit_half_deg": 18.0,
        "thickness_m": 0.0025,
        "roughness_range": (0.86, 0.95),
        "metallic": 0.0,
        "base_rgb": (178, 180, 170),
    },
    "heavy_rubber_raincoat": {
        "soft_material_kind": "Leather",
        "hem_height_frac": 0.22,
        "waist_height_frac": 0.55,
        "sleeve_length_frac": 0.78,
        "torso_clearance_m": 0.024,
        "skirt_flare_m": 0.065,
        "sleeve_clearance_m": 0.028,
        "front_slit_half_deg": 14.0,
        "thickness_m": 0.0050,
        "roughness_range": (0.34, 0.52),
        "metallic": 0.05,
        "base_rgb": (78, 86, 68),
    },
    "heavy_canvas_coat": {
        "soft_material_kind": "HeavyCanvas",
        "hem_height_frac": 0.26,
        "waist_height_frac": 0.56,
        "sleeve_length_frac": 0.75,
        "torso_clearance_m": 0.020,
        "skirt_flare_m": 0.055,
        "sleeve_clearance_m": 0.025,
        "front_slit_half_deg": 16.0,
        "thickness_m": 0.0040,
        "roughness_range": (0.80, 0.90),
        "metallic": 0.0,
        "base_rgb": (118, 114, 102),
    },
}


def coat_spring_bone_names(bones_per_hem: int = 4, bones_per_tie: int = 3) -> List[str]:
    """Return ordered list of all SpringBone names for the layered coat."""
    names: List[str] = []
    for prefix in COAT_HEM_CHAIN_PREFIXES:
        for i in range(1, bones_per_hem + 1):
            names.append(f"{prefix}{i}")
    for prefix in BELT_TIE_PREFIXES:
        for i in range(1, bones_per_tie + 1):
            names.append(f"{prefix}{i}")
    return names


def compute_skirt_chain_weights(
    vert_xyz: np.ndarray,
    waist_z: float,
    hem_z: float,
    chain_angles_deg: Sequence[float] = COAT_HEM_ANGLES_DEG,
    bones_per_chain: int = 4,
) -> Tuple[np.ndarray, List[str]]:
    """Compute smooth Top-4 weights across ``Pelvis`` + ``CoatHem_*_1..N`` (pure numpy)."""
    xyz = np.asarray(vert_xyz, dtype=np.float64)
    n = len(xyz)
    bone_names = ["Pelvis"]
    for p in COAT_HEM_CHAIN_PREFIXES:
        for i in range(1, bones_per_chain + 1):
            bone_names.append(f"{p}{i}")

    W = np.zeros((n, len(bone_names)), dtype=np.float64)
    if n == 0:
        return W, bone_names

    span_z = max(waist_z - hem_z, 1e-4)
    t_v = np.clip((waist_z - xyz[:, 2]) / span_z, 0.0, 1.0)  # 0 at waist, 1 at hem

    # Azimuth around +Z: 0 deg = -Y (front), +90 deg = +X (left)
    az_deg = np.degrees(np.arctan2(xyz[:, 0], -xyz[:, 1]))
    c_angles = np.asarray(chain_angles_deg, dtype=np.float64)
    diff = np.abs((az_deg[:, None] - c_angles[None, :] + 180.0) % 360.0 - 180.0)
    ang_w = np.exp(-0.5 * (diff / 34.0) ** 2)
    ang_w /= np.maximum(ang_w.sum(axis=1, keepdims=True), 1e-12)

    # Pick top-2 angular chains per vertex so total influences stay <= 4 (2 chains x 2 vertical segments)
    top2_c = np.argsort(-ang_w, axis=1)[:, :2]

    # Vertical blend across Pelvis (0) -> node 1..bones_per_chain
    seg_f = t_v * bones_per_chain
    seg_i = np.clip(np.floor(seg_f).astype(int), 0, bones_per_chain - 1)
    seg_frac = np.clip(seg_f - seg_i, 0.0, 1.0)

    for vi in range(n):
        c0, c1 = int(top2_c[vi, 0]), int(top2_c[vi, 1])
        w0, w1 = float(ang_w[vi, c0]), float(ang_w[vi, c1])
        ws = max(w0 + w1, 1e-12)
        w0 /= ws
        w1 /= ws

        s_lo = int(seg_i[vi])
        s_hi = min(bones_per_chain, s_lo + 1)
        f_hi = float(seg_frac[vi])
        f_lo = 1.0 - f_hi

        if s_lo == 0:
            W[vi, 0] += f_lo
        else:
            W[vi, 1 + c0 * bones_per_chain + (s_lo - 1)] += w0 * f_lo
            W[vi, 1 + c1 * bones_per_chain + (s_lo - 1)] += w1 * f_lo

        W[vi, 1 + c0 * bones_per_chain + (s_hi - 1)] += w0 * f_hi
        W[vi, 1 + c1 * bones_per_chain + (s_hi - 1)] += w1 * f_hi

    W /= np.maximum(W.sum(axis=1, keepdims=True), 1e-12)
    return W, bone_names


def _save_u8_png(path: Path, arr: np.ndarray) -> None:
    """Save (H, W) L or (H, W, 3) RGB uint8 array to PNG (uses PIL if available, else pure stdlib zlib)."""
    try:
        from PIL import Image

        mode = "L" if arr.ndim == 2 else "RGB"
        Image.fromarray(arr, mode).save(path)
        return
    except ImportError:
        import struct
        import zlib

        h, w = arr.shape[:2]
        color_type = 0 if arr.ndim == 2 else 2
        raw = b"".join(b"\x00" + arr[y].tobytes() for y in range(h))

        def _chunk(tag: bytes, data: bytes) -> bytes:
            return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

        ihdr = struct.pack(">IIBBBBB", w, h, 8, color_type, 0, 0, 0)
        png = b"\x89PNG\r\n\x1a\n" + _chunk(b"IHDR", ihdr) + _chunk(b"IDAT", zlib.compress(raw, level=6)) + _chunk(b"IEND", b"")
        path.write_bytes(png)


def generate_hospital_gown_textures(
    out_dir: str | Path,
    size: int = 1024,
    base_rgb: Tuple[int, int, int] = (178, 180, 170),
    roughness_range: Tuple[float, float] = (0.86, 0.95),
) -> Dict[str, str]:
    """Generate weathered pale grey-olive cotton PBR textures (Albedo, Normal, Roughness, AO)."""
    out_p = Path(out_dir)
    out_p.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(42)

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float64)
    u = xx / size
    v = yy / size

    # Woven cotton micro-grid + subtle vertical drape streaks + hem damp grime
    weave = 0.5 * np.sin(xx * (math.pi * 0.85)) + 0.5 * np.sin(yy * (math.pi * 0.85))
    drape = 0.045 * np.sin(u * 14.0 * math.pi + 0.6 * np.sin(v * 3.0 * math.pi))
    noise = rng.normal(0.0, 0.025, size=(size, size))
    # UV v=1 is bottom hem: darker, slightly damp yellowish-brown grime near hem
    hem_grime = np.clip((v - 0.72) / 0.28, 0.0, 1.0) ** 1.6
    stain_field = np.clip(
        0.5 + 0.5 * np.sin(u * 9.0 + 1.2) * np.cos(v * 7.0 - 0.5), 0.0, 1.0
    )

    albedo = np.empty((size, size, 3), dtype=np.float64)
    for ch, grime_mul in enumerate((0.68, 0.66, 0.56)):
        base = base_rgb[ch] / 255.0
        val = base + 0.018 * weave + drape + noise
        val *= 1.0 - hem_grime * (1.0 - grime_mul) * (0.55 + 0.45 * stain_field)
        albedo[:, :, ch] = np.clip(val, 0.0, 1.0)

    albedo_path = out_p / "Coat_Albedo.png"
    _save_u8_png(albedo_path, (albedo * 255.0).astype(np.uint8))

    # Normal map from weave + drape heightfield
    height = 0.08 * weave + 0.35 * drape + 0.12 * noise
    gy, gx = np.gradient(height)
    nx = -gx * 2.2
    ny = -gy * 2.2
    nz = np.ones_like(nx)
    norm_len = np.sqrt(nx * nx + ny * ny + nz * nz)
    normal = np.stack([nx / norm_len, ny / norm_len, nz / norm_len], axis=-1)
    normal_u8 = np.clip((normal * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    normal_path = out_p / "Coat_Normal.png"
    _save_u8_png(normal_path, normal_u8)

    # Calibrated roughness from cloth preset (e.g., matte cotton vs. damp rubber raincoat)
    r_lo, r_hi = roughness_range
    r_mid = 0.5 * (r_lo + r_hi)
    r_amp = 0.5 * (r_hi - r_lo)
    rough = np.clip(r_mid + r_amp * weave - 0.08 * hem_grime, max(0.20, r_lo - 0.08), min(0.98, r_hi + 0.02))
    rough_path = out_p / "Coat_Roughness.png"
    _save_u8_png(rough_path, (rough * 255.0).astype(np.uint8))

    # Ambient occlusion (waist fold + hem creases)
    waist_band = np.exp(-0.5 * ((v - 0.36) / 0.03) ** 2)
    ao = np.clip(0.94 + 0.04 * drape - 0.12 * waist_band - 0.08 * hem_grime, 0.68, 1.0)
    ao_path = out_p / "Coat_AO.png"
    _save_u8_png(ao_path, (ao * 255.0).astype(np.uint8))

    return {
        "albedo": str(albedo_path),
        "normal": str(normal_path),
        "roughness": str(rough_path),
        "ao": str(ao_path),
    }


def _sample_body_ellipse(
    body_verts: np.ndarray, z_val: float, half_band: float = 0.035
) -> Tuple[float, float, float, float]:
    """Measure ``(cx, cy, rx, ry)`` elliptical envelope of torso/hips around ``z_val``."""
    band = body_verts[np.abs(body_verts[:, 2] - z_val) <= half_band]
    # Exclude extended arms (|x| > 0.22 when above waist)
    torso = band[np.abs(band[:, 0]) < 0.22]
    if len(torso) < 8:
        return 0.0, 0.0, 0.15, 0.11
    cx = float(np.mean(torso[:, 0]))
    cy = float(np.mean(torso[:, 1]))
    rx = float(np.percentile(np.abs(torso[:, 0] - cx), 96))
    ry = float(np.percentile(np.abs(torso[:, 1] - cy), 96))
    return cx, cy, max(rx, 0.11), max(ry, 0.09)


def attach_layered_coat_to_blend(
    target_blend: str | Path,
    out_blend: str | Path,
    out_fbx: Optional[str | Path] = None,
    preset: str = "hospital_gown_belted",
    tex_dir: Optional[str | Path] = None,
) -> Dict[str, Any]:
    """Tailor a belted hospital gown onto a canonical_humanoid_v1 A4 blend + SpringBones."""
    import bpy
    import bmesh
    from mathutils import Vector
    from tools.character_factory.exporters.export_fbx import export_fbx
    from tools.character_factory.pipeline_a.weight_engine import (
        mesh_arrays,
        normalize_top_k,
        rig_joints,
        write_weights,
    )

    if preset not in COAT_PRESETS:
        raise ValueError(f"Unknown coat preset {preset!r}; expected {list(COAT_PRESETS)}")
    cfg = COAT_PRESETS[preset]

    bpy.ops.wm.open_mainfile(filepath=str(target_blend))
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = max(
        (o for o in bpy.data.objects if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers)),
        key=lambda o: len(o.data.vertices),
    )

    body_co, _ = mesh_arrays(body)
    min_z = float(body_co[:, 2].min())
    max_z = float(body_co[:, 2].max())
    h = max_z - min_z
    waist_z = min_z + cfg["waist_height_frac"] * h
    hem_z = min_z + cfg["hem_height_frac"] * h
    neck_z = float((arm.matrix_world @ arm.data.bones["Neck_01"].head_local).z)
    shoulder_z = float((arm.matrix_world @ arm.data.bones["UpperArm_L"].head_local).z)

    # 1. Add CoatHem_*_1..4 and BeltTie_*_1..3 bones under Pelvis
    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    pelvis_eb = eb["Pelvis"]

    cx_w, cy_w, rx_w, ry_w = _sample_body_ellipse(body_co, waist_z)
    r_waist = 0.5 * (rx_w + ry_w)
    r_hem = r_waist + cfg["torso_clearance_m"] + cfg["skirt_flare_m"]
    arm_inv = arm.matrix_world.inverted()

    for prefix, ang_deg in zip(COAT_HEM_CHAIN_PREFIXES, COAT_HEM_ANGLES_DEG):
        rad = math.radians(ang_deg)
        ux, uy = math.sin(rad), -math.cos(rad)
        parent = pelvis_eb
        for seg in range(4):
            t0 = seg / 4.0
            t1 = (seg + 1) / 4.0
            rx0 = (rx_w + cfg["torso_clearance_m"]) + cfg["skirt_flare_m"] * t0
            ry0 = (ry_w + cfg["torso_clearance_m"]) + cfg["skirt_flare_m"] * t0
            rx1 = (rx_w + cfg["torso_clearance_m"]) + cfg["skirt_flare_m"] * t1
            ry1 = (ry_w + cfg["torso_clearance_m"]) + cfg["skirt_flare_m"] * t1
            z0 = waist_z * (1.0 - t0) + hem_z * t0
            z1 = waist_z * (1.0 - t1) + hem_z * t1
            bname = f"{prefix}{seg + 1}"
            if bname in eb:
                eb.remove(eb[bname])
            b = eb.new(bname)
            b.head = arm_inv @ Vector((cx_w + rx0 * ux, cy_w + ry0 * uy, z0))
            b.tail = arm_inv @ Vector((cx_w + rx1 * ux, cy_w + ry1 * uy, z1))
            b.parent = parent
            b.use_connect = seg > 0
            b.use_deform = True
            parent = b

    for side, ang_deg in (("L", 16.0), ("R", -16.0)):
        rad = math.radians(ang_deg)
        ux, uy = math.sin(rad), -math.cos(rad)
        parent = pelvis_eb
        tie_len = 0.24
        for seg in range(3):
            z0 = waist_z - (seg / 3.0) * tie_len
            z1 = waist_z - ((seg + 1) / 3.0) * tie_len
            rx_t = rx_w + cfg["torso_clearance_m"] + 0.014
            ry_t = ry_w + cfg["torso_clearance_m"] + 0.014
            bname = f"BeltTie_{side}_{seg + 1}"
            if bname in eb:
                eb.remove(eb[bname])
            b = eb.new(bname)
            b.head = arm_inv @ Vector((cx_w + rx_t * ux, cy_w + ry_t * uy, z0))
            b.tail = arm_inv @ Vector((cx_w + rx_t * ux, cy_w + ry_t * uy, z1))
            b.parent = parent
            b.use_connect = seg > 0
            b.use_deform = True
            parent = b

    bpy.ops.object.mode_set(mode="OBJECT")

    # 2. Build clean hollow-shell Coat_HospitalGown mesh (elliptical body-hug + sloped shoulder + belt + ties)
    coat_name = "Coat_HospitalGown"
    if coat_name in bpy.data.objects:
        bpy.data.objects.remove(bpy.data.objects[coat_name], do_unlink=True)

    bm_mesh = bmesh.new()
    uv_layer = bm_mesh.loops.layers.uv.new("UVMap")

    n_rings = 18
    n_cols = 28
    slit_half = cfg["front_slit_half_deg"]
    ang_span = 360.0 - 2.0 * slit_half
    ring_verts: List[List[Any]] = []
    vert_region: List[str] = []

    z_levels = np.linspace(shoulder_z + 0.04, hem_z, n_rings)
    for ri, zv in enumerate(z_levels):
        cx, cy, rx_b, ry_b = _sample_body_ellipse(body_co, float(zv))
        t_skirt = max(0.0, (waist_z - float(zv)) / max(waist_z - hem_z, 1e-4))
        flare = cfg["skirt_flare_m"] * (t_skirt ** 1.15)
        rx_ring = rx_b + cfg["torso_clearance_m"] + flare
        ry_ring = ry_b + cfg["torso_clearance_m"] + flare
        row = []
        for ci in range(n_cols):
            u = ci / float(n_cols - 1)
            ang = math.radians(slit_half + u * ang_span)
            fold = 0.005 * math.sin(u * 12.0 * math.pi) * (0.25 + 0.75 * t_skirt)
            rx_f = rx_ring + fold
            ry_f = ry_ring + fold
            vx = cx + rx_f * math.sin(ang)
            vy = cy - ry_f * math.cos(ang)
            # Slope top collar-to-shoulder ring naturally from neck_z down to shoulder_z
            vz = float(zv)
            if ri == 0:
                collar_blend = max(0.0, 1.0 - abs(math.sin(ang)) / 0.55)
                vz = (shoulder_z + 0.015) * (1.0 - collar_blend) + (neck_z + 0.01) * collar_blend
            elif ri == 1:
                collar_blend = max(0.0, 1.0 - abs(math.sin(ang)) / 0.65)
                vz = vz + 0.025 * collar_blend
            v = bm_mesh.verts.new((vx, vy, vz))
            row.append(v)
            vert_region.append("skirt" if zv < waist_z - 0.01 else "bodice")
        ring_verts.append(row)

    for ri in range(n_rings - 1):
        v0 = ri / float(n_rings - 1)
        v1 = (ri + 1) / float(n_rings - 1)
        for ci in range(n_cols - 1):
            u0 = ci / float(n_cols - 1)
            u1 = (ci + 1) / float(n_cols - 1)
            f = bm_mesh.faces.new((
                ring_verts[ri][ci],
                ring_verts[ri][ci + 1],
                ring_verts[ri + 1][ci + 1],
                ring_verts[ri + 1][ci],
            ))
            f.smooth = True
            for loop, (lu, lv) in zip(f.loops, ((u0, v0), (u1, v0), (u1, v1), (u0, v1))):
                loop[uv_layer].uv = (lu, 1.0 - lv)

    # Add 2 tapered 3/4 sleeves from shoulder down to mid-forearm
    for side in ("L", "R"):
        ua_h = arm.matrix_world @ arm.data.bones[f"UpperArm_{side}"].head_local
        la_h = arm.matrix_world @ arm.data.bones[f"LowerArm_{side}"].head_local
        ha_h = arm.matrix_world @ arm.data.bones[f"Hand_{side}"].head_local
        pts = [ua_h, ua_h.lerp(la_h, 0.5), la_h, la_h.lerp(ha_h, 0.55)]
        rads = [0.070, 0.064, 0.062, 0.066]
        s_cols = 12
        s_rings = []
        for pi, (pt, sr) in enumerate(zip(pts, rads)):
            d = (pts[min(pi + 1, len(pts) - 1)] - pts[max(pi - 1, 0)]).normalized()
            ref = Vector((0.0, 1.0, 0.0)) if abs(d.y) < 0.9 else Vector((0.0, 0.0, 1.0))
            t1 = d.cross(ref).normalized()
            t2 = d.cross(t1).normalized()
            srow = []
            for ci in range(s_cols):
                a = (2.0 * math.pi * ci) / s_cols
                pos = pt + (t1 * math.cos(a) + t2 * math.sin(a)) * sr
                srow.append(bm_mesh.verts.new(pos))
                vert_region.append(f"sleeve_{side}")
            s_rings.append(srow)
        for ri in range(len(s_rings) - 1):
            for ci in range(s_cols):
                cn = (ci + 1) % s_cols
                f = bm_mesh.faces.new((s_rings[ri][ci], s_rings[ri][cn], s_rings[ri + 1][cn], s_rings[ri + 1][ci]))
                f.smooth = True

    # Add wrapped waist belt band
    belt_rows = []
    for bz in (waist_z + 0.018, waist_z - 0.018):
        brow = []
        for ci in range(n_cols):
            u = ci / float(n_cols - 1)
            ang = math.radians(slit_half + u * ang_span)
            rx_b_w = rx_w + cfg["torso_clearance_m"] + 0.012
            ry_b_w = ry_w + cfg["torso_clearance_m"] + 0.012
            brow.append(bm_mesh.verts.new((cx_w + rx_b_w * math.sin(ang), cy_w - ry_b_w * math.cos(ang), bz)))
            vert_region.append("bodice")
        belt_rows.append(brow)
    for ci in range(n_cols - 1):
        f = bm_mesh.faces.new((belt_rows[0][ci], belt_rows[0][ci + 1], belt_rows[1][ci + 1], belt_rows[1][ci]))
        f.smooth = True

    # Add 2 hanging tie strips in front
    for side, ang_deg in (("L", 16.0), ("R", -16.0)):
        rad = math.radians(ang_deg)
        ux, uy = math.sin(rad), -math.cos(rad)
        tx, ty = math.cos(rad), math.sin(rad)
        rx_t = rx_w + cfg["torso_clearance_m"] + 0.014
        ry_t = ry_w + cfg["torso_clearance_m"] + 0.014
        t_rings = []
        for si in range(5):
            zt = waist_z - (si / 4.0) * 0.24
            hw = 0.014
            v_l = bm_mesh.verts.new((cx_w + rx_t * ux - hw * tx, cy_w + ry_t * uy - hw * ty, zt))
            v_r = bm_mesh.verts.new((cx_w + rx_t * ux + hw * tx, cy_w + ry_t * uy + hw * ty, zt))
            t_rings.append((v_l, v_r))
            vert_region.extend([f"tie_{side}", f"tie_{side}"])
        for si in range(4):
            f = bm_mesh.faces.new((t_rings[si][0], t_rings[si][1], t_rings[si + 1][1], t_rings[si + 1][0]))
            f.smooth = True

    coat_data = bpy.data.meshes.new(coat_name)
    bm_mesh.to_mesh(coat_data)
    bm_mesh.free()

    coat_obj = bpy.data.objects.new(coat_name, coat_data)
    bpy.context.scene.collection.objects.link(coat_obj)
    coat_obj.parent = arm
    arm_mod = coat_obj.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm

    # 3. Assign deterministic weights (zero Bone Heat bleed)
    bone_names = [b.name for b in arm.data.bones]
    b_idx = {n: i for i, n in enumerate(bone_names)}
    deform = np.array([b.use_deform for b in arm.data.bones], dtype=bool)
    joints = rig_joints(arm)
    heads = np.array([joints[nm]["head"] for nm in bone_names], dtype=np.float64)
    tails = np.array([joints[nm]["tail"] for nm in bone_names], dtype=np.float64)
    coat_co, _ = mesh_arrays(coat_obj)
    W = np.zeros((len(coat_co), len(bone_names)), dtype=np.float64)

    skirt_indices = [i for i, rg in enumerate(vert_region) if rg == "skirt"]
    if skirt_indices:
        W_sk, sk_names = compute_skirt_chain_weights(coat_co[skirt_indices], waist_z, hem_z)
        for j, sbn in enumerate(sk_names):
            if sbn in b_idx:
                W[skirt_indices, b_idx[sbn]] = W_sk[:, j]

    spine_z1 = float(joints["Spine_01"]["head"][2])
    spine_z2 = float(joints["Spine_02"]["head"][2])
    spine_z3 = float(joints["Spine_03"]["head"][2])
    for vi, rg in enumerate(vert_region):
        zv = float(coat_co[vi, 2])
        if rg == "bodice":
            if zv < spine_z2:
                W[vi, b_idx["Spine_01"]] = 0.6
                W[vi, b_idx["Spine_02"]] = 0.4
            elif zv < spine_z3:
                W[vi, b_idx["Spine_02"]] = 0.5
                W[vi, b_idx["Spine_03"]] = 0.5
            else:
                W[vi, b_idx["Spine_03"]] = 0.8
                if abs(coat_co[vi, 0]) > 0.08:
                    clav = "Clavicle_L" if coat_co[vi, 0] > 0 else "Clavicle_R"
                    W[vi, b_idx[clav]] = 0.2
        elif rg.startswith("sleeve_"):
            side = rg.split("_")[1]
            la_z = float(joints[f"LowerArm_{side}"]["head"][2])
            if zv > la_z:
                W[vi, b_idx[f"UpperArm_{side}"]] = 0.85
                W[vi, b_idx[f"LowerArm_{side}"]] = 0.15
            else:
                W[vi, b_idx[f"UpperArm_{side}"]] = 0.25
                W[vi, b_idx[f"LowerArm_{side}"]] = 0.75
        elif rg.startswith("tie_"):
            side = rg.split("_")[1]
            t_tie = np.clip((waist_z - zv) / 0.24, 0.0, 1.0)
            seg = min(3, max(1, int(math.ceil(t_tie * 3.0))))
            W[vi, b_idx[f"BeltTie_{side}_{seg}"]] = 1.0

    W, w_stats = normalize_top_k(W, coat_co, heads, tails, deform)
    write_weights(coat_obj, W, bone_names)

    # Add Solidify modifier AFTER Armature modifier so shell has clean thickness
    sol = coat_obj.modifiers.new(name="CoatThickness", type="SOLIDIFY")
    sol.thickness = cfg["thickness_m"]
    sol.offset = 1.0

    # 4. Generate PBR textures and assign material
    t_dir = Path(tex_dir) if tex_dir else (Path(out_blend).parent / "coat_textures")
    tex_paths = generate_hospital_gown_textures(
        t_dir,
        base_rgb=cfg["base_rgb"],
        roughness_range=cfg.get("roughness_range", (0.86, 0.95)),
    )
    mat = bpy.data.materials.new(name="Mat_HospitalGown")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Metallic"].default_value = float(cfg.get("metallic", 0.0))
        img_alb = bpy.data.images.load(tex_paths["albedo"], check_existing=True)
        n_alb = nt.nodes.new("ShaderNodeTexImage")
        n_alb.image = img_alb
        nt.links.new(n_alb.outputs["Color"], bsdf.inputs["Base Color"])

        img_rgh = bpy.data.images.load(tex_paths["roughness"], check_existing=True)
        img_rgh.colorspace_settings.name = "Non-Color"
        n_rgh = nt.nodes.new("ShaderNodeTexImage")
        n_rgh.image = img_rgh
        nt.links.new(n_rgh.outputs["Color"], bsdf.inputs["Roughness"])

        img_nrm = bpy.data.images.load(tex_paths["normal"], check_existing=True)
        img_nrm.colorspace_settings.name = "Non-Color"
        n_nrm = nt.nodes.new("ShaderNodeTexImage")
        n_nrm.image = img_nrm
        nrm_map = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(n_nrm.outputs["Color"], nrm_map.inputs["Color"])
        nt.links.new(nrm_map.outputs["Normal"], bsdf.inputs["Normal"])
    coat_obj.data.materials.append(mat)

    out_b = Path(out_blend)
    out_b.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(out_b))
    fbx_res = export_fbx(str(out_fbx), [arm, body, coat_obj]) if out_fbx else None

    return {
        "preset": preset,
        "soft_material_kind": cfg["soft_material_kind"],
        "coat_object": coat_name,
        "coat_vertices": len(coat_co),
        "spring_bones_added": len(coat_spring_bone_names()),
        "weight_stats": w_stats,
        "textures": tex_paths,
        "out_blend": str(out_b),
        "out_fbx": fbx_res["path"] if fbx_res else None,
    }


def main() -> int:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Attach Plan B layered coat + SpringBones to canonical rig")
    p.add_argument("--target-blend", required=True)
    p.add_argument("--out-blend", required=True)
    p.add_argument("--out-fbx", default=None)
    p.add_argument("--preset", default="hospital_gown_belted", choices=sorted(COAT_PRESETS))
    p.add_argument("--tex-dir", default=None)
    args = p.parse_args(argv)
    rep = attach_layered_coat_to_blend(
        target_blend=args.target_blend,
        out_blend=args.out_blend,
        out_fbx=args.out_fbx,
        preset=args.preset,
        tex_dir=args.tex_dir,
    )
    print("LAYERED_COAT_REPORT:", json.dumps(rep, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
