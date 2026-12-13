"""Station A3 Multi-View Projection Texture Baker.

Takes an untextured high-poly sculpt (e.g. Meshy generate.fbx) + 4 normalized orthographic
views (front, right, back, left), retopologizes to clean quads (~26k-28k tris), bakes
2K Normal (OpenGL +Y), AO, Curvature, and world-space Position/Normal buffers via
Cycles METAL GPU, projects the 4 views onto the UV atlas with view-angle weighting &
blind-spot inpainting, synthesizes Roughness/Metallic maps, and saves a textured .blend.

Zero project-specific / OpenCV dependencies.
"""

from __future__ import annotations

import argparse
import json
import math
import subprocess
import sys
import time
from pathlib import Path
from typing import Any, Dict, List, Mapping, Optional, Sequence, Tuple

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))


# ---------------------------------------------------------------------------
# Pure Python (numpy + scipy + PIL): 4-view projection & PBR synthesis
# ---------------------------------------------------------------------------

def _extract_fg_and_bbox(img_path: Path, bg_threshold: float = 18.0) -> Tuple[np.ndarray, np.ndarray, Tuple[int, int, int, int]]:
    from PIL import Image

    with Image.open(img_path) as im:
        rgba = np.asarray(im.convert("RGBA"), dtype=np.float32)
    alpha = rgba[:, :, 3]
    rgb = rgba[:, :, :3] / 255.0
    if alpha.min() < 250.0 and alpha.max() > 10.0:
        mask = alpha > 128.0
    else:
        border = np.concatenate([rgb[0, :, :], rgb[-1, :, :], rgb[:, 0, :], rgb[:, -1, :]], axis=0)
        bg = np.median(border, axis=0)
        mask = np.linalg.norm(rgb - bg[None, None, :], axis=2) > (bg_threshold / 255.0)
    ys, xs = np.nonzero(mask)
    if len(ys) == 0:
        raise ValueError(f"Empty silhouette in {img_path}")
    return rgb, mask, (int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max()))


def _sample_bilinear(arr: np.ndarray, u: np.ndarray, v: np.ndarray) -> np.ndarray:
    """Sample (H, W, C) or (H, W) array at normalized coords u,v in [0, 1] (v=0 top, v=1 bottom)."""
    h, w = arr.shape[:2]
    x = np.clip(u * (w - 1), 0.0, w - 1.0001)
    y = np.clip(v * (h - 1), 0.0, h - 1.0001)
    x0 = np.floor(x).astype(np.int32)
    y0 = np.floor(y).astype(np.int32)
    x1 = np.minimum(x0 + 1, w - 1)
    y1 = np.minimum(y0 + 1, h - 1)
    fx = x - x0
    fy = y - y0
    if arr.ndim == 3:
        fx = fx[..., None]
        fy = fy[..., None]
    v00 = arr[y0, x0]
    v10 = arr[y0, x1]
    v01 = arr[y1, x0]
    v11 = arr[y1, x1]
    return (v00 * (1 - fx) + v10 * fx) * (1 - fy) + (v01 * (1 - fx) + v11 * fx) * fy


def project_four_views_to_pbr(
    work_dir: Path,
    views_dir: Path,
    bounds_min: Sequence[float],
    bounds_max: Sequence[float],
    height_m: float,
    margin_px: int = 16,
) -> Dict[str, Any]:
    """Project 4 orthographic views onto baked pos_world.npy / norm_world.npy & synthesize PBR."""
    from PIL import Image
    from scipy import ndimage

    pos = np.load(work_dir / "pos_world.npy")       # (H, W, 3) float32
    nrm = np.load(work_dir / "norm_world.npy")      # (H, W, 3) float32
    uv_mask = np.load(work_dir / "uv_mask.npy") > 0.5  # (H, W) bool
    res_h, res_w = pos.shape[:2]

    curv_path = work_dir / "Curvature.png"
    with Image.open(curv_path) as cm:
        curv = np.asarray(cm.convert("L"), dtype=np.float32) / 255.0
    # Image rows are top-to-bottom; Blender foreach_get buffers are bottom-to-top -> flipud npy to match PNG orientation
    pos = np.flipud(pos)
    nrm = np.flipud(nrm)
    uv_mask = np.flipud(uv_mask)

    # Normalize normals
    n_len = np.linalg.norm(nrm, axis=2, keepdims=True)
    nrm = nrm / np.maximum(n_len, 1e-6)

    min_x, min_y, min_z = [float(v) for v in bounds_min]
    max_x, max_y, max_z = [float(v) for v in bounds_max]
    span_x = max(max_x - min_x, 1e-5)
    span_y = max(max_y - min_y, 1e-5)
    span_z = max(max_z - min_z, 1e-5)

    # View specs matching Blender world (+Z up, -Y forward, +X character left):
    # (filename, view_normal, horizontal_axis_map)
    view_defs = [
        ("front_crop.png", np.array([0.0, -1.0, 0.0], dtype=np.float32), "x_pos"),
        ("right_crop.png", np.array([1.0, 0.0, 0.0], dtype=np.float32), "y_pos"),
        ("back_crop.png", np.array([0.0, 1.0, 0.0], dtype=np.float32), "x_neg"),
        ("left_crop.png", np.array([-1.0, 0.0, 0.0], dtype=np.float32), "y_neg"),
    ]

    accum_rgb = np.zeros((res_h, res_w, 3), dtype=np.float32)
    accum_w = np.zeros((res_h, res_w), dtype=np.float32)

    px = pos[:, :, 0]
    py = pos[:, :, 1]
    pz = pos[:, :, 2]
    v_norm_z = np.clip((max_z - pz) / span_z, 0.0, 1.0)

    view_hits: Dict[str, float] = {}
    for fname, v_nrm, h_mode in view_defs:
        p = views_dir / fname
        if not p.exists():
            p = views_dir / fname.replace("_crop.png", ".png")
        rgb, fg_mask, (bx0, by0, bx1, by1) = _extract_fg_and_bbox(p)
        ih, iw = rgb.shape[:2]

        if h_mode == "x_pos":
            u_norm = np.clip((px - min_x) / span_x, 0.0, 1.0)
        elif h_mode == "x_neg":
            u_norm = np.clip((max_x - px) / span_x, 0.0, 1.0)
        elif h_mode == "y_pos":
            u_norm = np.clip((py - min_y) / span_y, 0.0, 1.0)
        else:  # y_neg
            u_norm = np.clip((max_y - py) / span_y, 0.0, 1.0)

        # Map [0, 1] object bbox -> view's foreground pixel bbox
        u_img = (bx0 + u_norm * (bx1 - bx0)) / max(iw - 1, 1)
        v_img = (by0 + v_norm_z * (by1 - by0)) / max(ih - 1, 1)

        # Erode fg_mask by 2px to avoid sampling anti-aliased gray studio border pixels
        fg_eroded = ndimage.binary_erosion(fg_mask, iterations=2).astype(np.float32)
        fg_sample = _sample_bilinear(fg_eroded, u_img, v_img)
        rgb_sample = _sample_bilinear(rgb, u_img, v_img)

        ndotv = np.clip(np.sum(nrm * v_nrm[None, None, :], axis=2), 0.0, 1.0)
        w = (ndotv ** 4) * (fg_sample > 0.5).astype(np.float32) * uv_mask.astype(np.float32)

        accum_rgb += rgb_sample * w[..., None]
        accum_w += w
        view_hits[fname] = round(float((w > 0.01).sum()) / max(float(uv_mask.sum()), 1.0), 4)

    valid_proj = uv_mask & (accum_w > 1e-4)
    albedo = np.zeros((res_h, res_w, 3), dtype=np.float32)
    albedo[valid_proj] = accum_rgb[valid_proj] / accum_w[valid_proj, None]

    # Fill blind-spot UV texels (inner armpits, soles) from nearest valid projected texel
    blind = uv_mask & ~valid_proj
    if blind.any() and valid_proj.any():
        _, indices = ndimage.distance_transform_edt(~valid_proj, return_indices=True)
        albedo[blind] = albedo[indices[0][blind], indices[1][blind]]

    # Physical dielectric Albedo clamp (sRGB -> linear -> clamp [0.03, 0.80] -> sRGB)
    lin = np.where(albedo <= 0.04045, albedo / 12.92, ((albedo + 0.055) / 1.055) ** 2.4)
    lin = np.clip(lin, 0.03, 0.80)
    albedo = np.where(lin <= 0.0031308, lin * 12.92, 1.055 * (lin ** (1.0 / 2.4)) - 0.055)

    # Synthesize Metallic & Roughness (skin vs trousers/suspenders/boots)
    # Trousers are below ~53% height (dark charcoal/brown); upper torso is bare skin + leather suspenders
    z_frac = np.clip(pz / max(height_m, 1e-4), 0.0, 1.0)
    luma = 0.2126 * albedo[:, :, 0] + 0.7152 * albedo[:, :, 1] + 0.0722 * albedo[:, :, 2]
    is_skin = (z_frac > 0.53) & (luma > 0.26)
    is_buckle = (z_frac > 0.46) & (z_frac < 0.56) & (np.abs(px) < 0.08 * height_m) & (py < 0.0) & (luma > 0.32)

    metallic = np.zeros((res_h, res_w), dtype=np.float32)
    metallic[is_buckle] = 0.85

    roughness = np.full((res_h, res_w), 0.86, dtype=np.float32)  # cloth / boots base
    roughness[is_skin] = 0.62                                     # gaunt matte/sweaty skin
    roughness[(z_frac > 0.53) & ~is_skin] = 0.68                  # leather suspenders
    roughness[is_buckle] = 0.35                                   # tarnished brass/iron buckle
    # Modulate with Curvature (worn edges smoother, crevices dirtier/rougher)
    roughness = np.clip(roughness - (curv - 0.5) * 0.14, 0.22, 0.96)

    # Dilate UV margins outward by margin_px so mipmaps never bleed black
    def _dilate_uv(img_arr: np.ndarray, mask: np.ndarray) -> np.ndarray:
        out = img_arr.copy()
        _, idx = ndimage.distance_transform_edt(~mask, return_indices=True)
        dist = ndimage.distance_transform_edt(~mask)
        pad = (~mask) & (dist <= margin_px)
        if img_arr.ndim == 3:
            out[pad] = img_arr[idx[0][pad], idx[1][pad]]
        else:
            out[pad] = img_arr[idx[0][pad], idx[1][pad]]
        return out

    albedo_pad = _dilate_uv(albedo, uv_mask)
    rough_pad = _dilate_uv(roughness, uv_mask)
    metal_pad = _dilate_uv(metallic, uv_mask)

    Image.fromarray((np.clip(albedo_pad, 0.0, 1.0) * 255.0).astype(np.uint8), mode="RGB").save(work_dir / "Albedo.png")
    Image.fromarray((np.clip(rough_pad, 0.0, 1.0) * 255.0).astype(np.uint8), mode="L").save(work_dir / "Roughness.png")
    Image.fromarray((np.clip(metal_pad, 0.0, 1.0) * 255.0).astype(np.uint8), mode="L").save(work_dir / "Metallic.png")

    return {
        "projected_coverage": round(float(valid_proj.sum()) / max(float(uv_mask.sum()), 1.0), 4),
        "blind_spot_filled_px": int(blind.sum()),
        "view_hits": view_hits,
    }


# ---------------------------------------------------------------------------
# Blender 5.2.3 LTS Headless Stage
# ---------------------------------------------------------------------------

def run_blender_bake_stage(
    source_fbx: Path,
    out_dir: Path,
    character_id: str,
    height_m: float,
    target_faces: int = 14000,
    resolution: int = 2048,
) -> Dict[str, Any]:
    import bpy
    import bmesh
    from mathutils import Vector

    t0 = time.perf_counter()
    out_dir.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(source_fbx))

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    # Pick largest mesh (ignore default Cube if present)
    high = max(meshes, key=lambda o: len(o.data.vertices))
    for o in list(bpy.data.objects):
        if o != high:
            bpy.data.objects.remove(o, do_unlink=True)
    high.name = f"{character_id}_SourceHigh"

    # Uniform scale to height_m, center X/Y at 0, feet at Z=0
    bpy.context.view_layer.objects.active = high
    high.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bb = [high.matrix_world @ Vector(c) for c in high.bound_box]
    min_z = min(v.z for v in bb)
    max_z = max(v.z for v in bb)
    cur_h = max(max_z - min_z, 1e-4)
    sf = height_m / cur_h
    high.scale = (sf, sf, sf)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bb = [high.matrix_world @ Vector(c) for c in high.bound_box]
    cx = 0.5 * (min(v.x for v in bb) + max(v.x for v in bb))
    cy = 0.5 * (min(v.y for v in bb) + max(v.y for v in bb))
    min_z = min(v.z for v in bb)
    high.location = (-cx, -cy, -min_z)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Auto-orient front facing to -Y (boots toe protrusion at Z < 0.08 * H)
    ys_foot = [v.co.y for v in high.data.vertices if v.co.z < 0.08 * height_m]
    if ys_foot:
        if abs(max(ys_foot)) > abs(min(ys_foot)):
            high.rotation_euler = (0.0, 0.0, math.pi)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    src_tris = len(high.data.polygons)

    # Duplicate & pre-decimate to ~90k for fast QuadriFlow, then Shrinkwrap onto full 988k High
    low = high.copy()
    low.data = high.data.copy()
    low.name = f"{character_id}_LOD0"
    bpy.context.collection.objects.link(low)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = low
    low.select_set(True)

    if src_tris > 120000:
        dec = low.modifiers.new("PreDec", "DECIMATE")
        dec.ratio = 100000.0 / float(src_tris)
        bpy.ops.object.modifier_apply(modifier=dec.name)

    bpy.ops.object.quadriflow_remesh(
        mode="FACES",
        target_faces=target_faces,
        use_mesh_symmetry=False,
        use_preserve_sharp=False,
        use_preserve_boundary=False,
        smooth_normals=True,
        seed=0,
    )
    sw = low.modifiers.new("ShrinkToHigh", "SHRINKWRAP")
    sw.target = high
    sw.wrap_method = "NEAREST_SURFACEPOINT"
    bpy.ops.object.modifier_apply(modifier=sw.name)

    # Tri count & manifold check
    bm = bmesh.new()
    bm.from_mesh(low.data)
    non_manifold = sum(1 for e in bm.edges if not e.is_manifold)
    bm.free()
    low_polys = len(low.data.polygons)
    low_tris = sum(1 if len(p.vertices) == 3 else 2 for p in low.data.polygons)

    # Smart UV Project + tight pack (margin 0.001)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.002, correct_aspect=True, scale_to_bounds=True)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(margin=0.001)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Compute UV utilization
    uv_layer = low.data.uv_layers.active.data
    uv_area = 0.0
    for p in low.data.polygons:
        pts = [uv_layer[li].uv for li in p.loop_indices]
        for k in range(1, len(pts) - 1):
            ax, ay = pts[k].x - pts[0].x, pts[k].y - pts[0].y
            bx, by = pts[k + 1].x - pts[0].x, pts[k + 1].y - pts[0].y
            uv_area += 0.5 * abs(ax * by - ay * bx)

    # Smooth Cage for Selected-to-Active
    cage = low.copy()
    cage.data = low.data.copy()
    cage.name = "A3_Cage"
    bpy.context.collection.objects.link(cage)
    bpy.context.view_layer.objects.active = cage
    disp = cage.modifiers.new("CageDisp", "DISPLACE")
    disp.strength = 0.010 * height_m
    sm = cage.modifiers.new("CageSmooth", "SMOOTH")
    sm.iterations = 3
    bpy.ops.object.modifier_apply(modifier=disp.name)
    bpy.ops.object.modifier_apply(modifier=sm.name)

    # Cycles METAL GPU init + Standard color management
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    cp = bpy.context.preferences.addons["cycles"].preferences
    cp.compute_device_type = "METAL"
    cp.get_devices()
    metal_ok = False
    for d in cp.devices:
        d.use = (d.type == "METAL")
        metal_ok = metal_ok or d.use
    scene.cycles.device = "GPU" if metal_ok else "CPU"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.gamma = 1.0
    scene.view_settings.exposure = 0.0

    # Ensure High material supports AO & Curvature nodes
    high_mat = bpy.data.materials.new("High_Bake_Mat")
    high_mat.use_nodes = True
    nt_h = high_mat.node_tree
    nt_h.nodes.clear()
    out_h = nt_h.nodes.new("ShaderNodeOutputMaterial")
    emit_h = nt_h.nodes.new("ShaderNodeEmission")
    nt_h.links.new(emit_h.outputs["Emission"], out_h.inputs["Surface"])
    high.data.materials.clear()
    high.data.materials.append(high_mat)

    # Low bake target material
    low_mat = bpy.data.materials.new("Low_Bake_Target")
    low_mat.use_nodes = True
    nt_l = low_mat.node_tree
    tex_node = nt_l.nodes.new("ShaderNodeTexImage")
    nt_l.nodes.active = tex_node
    low.data.materials.clear()
    low.data.materials.append(low_mat)

    def _new_img(name: str, is_float: bool = False):
        im = bpy.data.images.new(name, width=resolution, height=resolution, alpha=False, float_buffer=is_float)
        im.colorspace_settings.name = "Non-Color"
        tex_node.image = im
        return im

    def _bake_s2a(img, bake_type: str, samples: int = 16):
        scene.cycles.samples = samples
        scene.render.bake.use_selected_to_active = True
        scene.render.bake.use_cage = True
        scene.render.bake.cage_object = cage
        scene.render.bake.max_ray_distance = 0.03 * height_m
        scene.render.bake.margin = 16
        scene.render.bake.margin_type = "ADJACENT_FACES"
        bpy.ops.object.select_all(action="DESELECT")
        high.select_set(True)
        low.select_set(True)
        bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type=bake_type)

    # 1. Normal (OpenGL +Y)
    img_nrm = _new_img("Normal_Bake")
    scene.render.bake.normal_space = "TANGENT"
    scene.render.bake.normal_r = "POS_X"
    scene.render.bake.normal_g = "POS_Y"
    scene.render.bake.normal_b = "POS_Z"
    _bake_s2a(img_nrm, "NORMAL", samples=8)
    img_nrm.filepath_raw = str(out_dir / "Normal.png")
    img_nrm.file_format = "PNG"
    img_nrm.save()

    # 2. AO (ShaderNodeAmbientOcclusion -> EMIT)
    ao_node = nt_h.nodes.new("ShaderNodeAmbientOcclusion")
    ao_node.samples = 16
    ao_node.only_local = True
    ao_node.inputs["Distance"].default_value = 0.20 * height_m
    nt_h.links.new(ao_node.outputs["AO"], emit_h.inputs["Color"])
    img_ao = _new_img("AO_Bake")
    _bake_s2a(img_ao, "EMIT", samples=16)
    img_ao.filepath_raw = str(out_dir / "AO.png")
    img_ao.file_format = "PNG"
    img_ao.save()

    # 3. Curvature (Pointiness -> MapRange -> EMIT)
    geom_h = nt_h.nodes.new("ShaderNodeNewGeometry")
    mr_h = nt_h.nodes.new("ShaderNodeMapRange")
    mr_h.inputs["From Min"].default_value = 0.42
    mr_h.inputs["From Max"].default_value = 0.58
    nt_h.links.new(geom_h.outputs["Pointiness"], mr_h.inputs["Value"])
    nt_h.links.new(mr_h.outputs["Result"], emit_h.inputs["Color"])
    img_curv = _new_img("Curvature_Bake")
    _bake_s2a(img_curv, "EMIT", samples=1)
    img_curv.filepath_raw = str(out_dir / "Curvature.png")
    img_curv.file_format = "PNG"
    img_curv.save()

    # 4. Self-bake World Position, World Normal, and UV Mask on LOD0 (float32 .npy)
    nt_l.nodes.clear()
    out_l = nt_l.nodes.new("ShaderNodeOutputMaterial")
    emit_l = nt_l.nodes.new("ShaderNodeEmission")
    geom_l = nt_l.nodes.new("ShaderNodeNewGeometry")
    tex_node = nt_l.nodes.new("ShaderNodeTexImage")
    nt_l.nodes.active = tex_node
    nt_l.links.new(emit_l.outputs["Emission"], out_l.inputs["Surface"])

    def _self_bake_npy(link_out, fname: str, margin_px: int = 0) -> None:
        nt_l.links.new(link_out, emit_l.inputs["Color"])
        im = _new_img(fname, is_float=True)
        scene.cycles.samples = 1
        scene.render.bake.use_selected_to_active = False
        scene.render.bake.margin = margin_px
        bpy.ops.object.select_all(action="DESELECT")
        low.select_set(True)
        bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type="EMIT")
        px = np.empty(resolution * resolution * 4, dtype=np.float32)
        im.pixels.foreach_get(px)
        arr = px.reshape(resolution, resolution, 4)[:, :, :3]
        np.save(out_dir / fname, arr)

    _self_bake_npy(geom_l.outputs["Position"], "pos_world.npy", margin_px=2)
    _self_bake_npy(geom_l.outputs["Normal"], "norm_world.npy", margin_px=2)

    val_node = nt_l.nodes.new("ShaderNodeValue")
    val_node.outputs[0].default_value = 1.0
    _self_bake_npy(val_node.outputs[0], "uv_mask.npy", margin_px=0)
    mask_arr = np.load(out_dir / "uv_mask.npy")[:, :, 0]
    np.save(out_dir / "uv_mask.npy", mask_arr)

    bb_low = [low.matrix_world @ Vector(c) for c in low.bound_box]
    bmin = [min(v[i] for v in bb_low) for i in range(3)]
    bmax = [max(v[i] for v in bb_low) for i in range(3)]

    # Remove High & Cage, save intermediate A3 blend
    bpy.data.objects.remove(cage, do_unlink=True)
    bpy.data.objects.remove(high, do_unlink=True)
    blend_path = out_dir / f"{character_id}_a3.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

    return {
        "character_id": character_id,
        "source_tris": src_tris,
        "low_polys": low_polys,
        "low_tris": low_tris,
        "non_manifold_edges": non_manifold,
        "uv_utilization": round(uv_area, 4),
        "metal_gpu": metal_ok,
        "bounds_min": bmin,
        "bounds_max": bmax,
        "blend_path": str(blend_path),
        "bake_seconds": round(time.perf_counter() - t0, 2),
    }


def apply_pbr_and_render_showcase(
    blend_path: Path,
    pbr_dir: Path,
    showcase_path: Path,
    height_m: float,
) -> None:
    """Attach baked PBR textures to LOD0, save blend, and render 2x2 showcase PNG."""
    import bpy
    from mathutils import Vector

    bpy.ops.wm.open_mainfile(filepath=str(blend_path))
    low = next(o for o in bpy.data.objects if o.type == "MESH")

    mat = bpy.data.materials.new("Mat_Miner_PBR")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    def _load(fname: str, cs: str):
        im = bpy.data.images.load(str(pbr_dir / fname), check_existing=True)
        im.colorspace_settings.name = cs
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = im
        return tex

    alb = _load("Albedo.png", "sRGB")
    ao = _load("AO.png", "Non-Color")
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 0.55
    nt.links.new(alb.outputs["Color"], mix.inputs[6])
    nt.links.new(ao.outputs["Color"], mix.inputs[7])
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])

    met = _load("Metallic.png", "Non-Color")
    nt.links.new(met.outputs["Color"], bsdf.inputs["Metallic"])
    rgh = _load("Roughness.png", "Non-Color")
    nt.links.new(rgh.outputs["Color"], bsdf.inputs["Roughness"])
    nrm = _load("Normal.png", "Non-Color")
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    low.data.materials.clear()
    low.data.materials.append(mat)
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

    # Render 2x2 showcase using Cycles METAL + studio 3-point light
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.render.resolution_x = 560
    scene.render.resolution_y = 640
    scene.view_settings.view_transform = "AgX"
    if scene.world is None:
        scene.world = bpy.data.worlds.new("ShowWorld")
    scene.world.use_nodes = True
    bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (0.18, 0.19, 0.20, 1.0)
    bg.inputs["Strength"].default_value = 0.8

    for lpos, energy in (((2.5, -3.5, 2.6), 280.0), ((-2.8, -2.0, 2.0), 140.0), ((0.0, 3.2, 2.4), 180.0)):
        ld = bpy.data.lights.new("Light", type="AREA")
        ld.energy = energy
        ld.size = 2.0
        lo = bpy.data.objects.new("Light", ld)
        lo.location = lpos
        lo.rotation_euler = (Vector((0, 0, height_m * 0.5)) - Vector(lpos)).normalized().to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(lo)

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 50.0
    cam_o = bpy.data.objects.new("Cam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o

    center = Vector((0.0, 0.0, height_m * 0.50))
    dist = height_m * 1.95
    panels = [
        ("front", Vector((0.0, -1.0, 0.04)).normalized(), False),
        ("tq", Vector((0.62, -0.78, 0.12)).normalized(), False),
        ("back", Vector((0.0, 1.0, 0.04)).normalized(), False),
        ("wire", Vector((0.45, -0.88, 0.10)).normalized(), True),
    ]
    cell_paths: List[str] = []
    for tag, vdir, wire in panels:
        cam_o.location = center + vdir * dist
        cam_o.rotation_euler = (center - cam_o.location).normalized().to_track_quat("-Z", "Y").to_euler()
        if wire:
            scene.render.engine = "BLENDER_WORKBENCH"
            scene.display.shading.light = "STUDIO"
            scene.display.shading.show_object_outline = True
            low.show_wire = True
            low.show_all_edges = True
        else:
            scene.render.engine = "CYCLES"
            low.show_wire = False
        p = str(pbr_dir / f"_show_{tag}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        cell_paths.append(p)

    # Stitch 2x2 grid in Blender compositor/images
    imgs = [bpy.data.images.load(p) for p in cell_paths]
    cw, ch = imgs[0].size
    canvas = bpy.data.images.new("Showcase", width=cw * 2, height=ch * 2, alpha=False)
    buf = np.zeros((ch * 2, cw * 2, 4), dtype=np.float32)
    coords = [(0, ch), (cw, ch), (0, 0), (cw, 0)]
    for im, (ox, oy) in zip(imgs, coords):
        px = np.empty(cw * ch * 4, dtype=np.float32)
        im.pixels.foreach_get(px)
        buf[oy:oy + ch, ox:ox + cw] = px.reshape(ch, cw, 4)
    canvas.pixels.foreach_set(buf.ravel())
    canvas.filepath_raw = str(showcase_path)
    canvas.file_format = "PNG"
    canvas.save()


def main() -> None:
    if "--blender-stage" in sys.argv:
        argv = sys.argv[sys.argv.index("--") + 1:]
        p = argparse.ArgumentParser()
        p.add_argument("--blender-stage", required=True, choices=["bake", "showcase"])
        p.add_argument("--source-fbx", default="")
        p.add_argument("--out-dir", required=True)
        p.add_argument("--character-id", default="gaunt_miner_v1")
        p.add_argument("--height-m", type=float, default=1.74)
        p.add_argument("--blend", default="")
        p.add_argument("--showcase", default="")
        args = p.parse_args(argv)
        if args.blender_stage == "bake":
            rep = run_blender_bake_stage(Path(args.source_fbx), Path(args.out_dir), args.character_id, args.height_m)
            (Path(args.out_dir) / "bake_meta.json").write_text(json.dumps(rep, indent=2), encoding="utf-8")
        else:
            apply_pbr_and_render_showcase(Path(args.blend), Path(args.out_dir), Path(args.showcase), args.height_m)
        return

    parser = argparse.ArgumentParser(description="Station A3 Multi-View Projection Texture Baker")
    parser.add_argument("--source-fbx", required=True)
    parser.add_argument("--views-dir", required=True)
    parser.add_argument("--out-dir", required=True)
    parser.add_argument("--character-id", default="gaunt_miner_v1")
    parser.add_argument("--height-m", type=float, default=1.74)
    parser.add_argument("--showcase", required=True)
    args = parser.parse_args()

    blender_bin = "/Applications/Blender.app/Contents/MacOS/Blender"
    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    subprocess.run(
        [
            blender_bin, "-b", "--factory-startup", "--python", __file__, "--",
            "--blender-stage", "bake",
            "--source-fbx", args.source_fbx,
            "--out-dir", str(out_dir),
            "--character-id", args.character_id,
            "--height-m", str(args.height_m),
        ],
        check=True,
    )
    meta = json.loads((out_dir / "bake_meta.json").read_text(encoding="utf-8"))
    proj_rep = project_four_views_to_pbr(
        out_dir,
        Path(args.views_dir),
        meta["bounds_min"],
        meta["bounds_max"],
        args.height_m,
    )
    subprocess.run(
        [
            blender_bin, "-b", "--factory-startup", "--python", __file__, "--",
            "--blender-stage", "showcase",
            "--blend", meta["blend_path"],
            "--out-dir", str(out_dir),
            "--height-m", str(args.height_m),
            "--showcase", args.showcase,
        ],
        check=True,
    )
    full_rep = {**meta, "projection": proj_rep, "showcase": args.showcase}
    (out_dir / "a3_project_report.json").write_text(json.dumps(full_rep, indent=2), encoding="utf-8")
    print(json.dumps(full_rep, indent=2))


if __name__ == "__main__":
    main()
