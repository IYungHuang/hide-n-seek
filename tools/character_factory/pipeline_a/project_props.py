"""Station A3 Prop Multi-View Projection Baker (Helmet & Sledgehammer).

Imports untextured high-poly prop FBXs, normalizes scale/orientation, decimates/UV-unwraps
to clean game-ready tris, bakes 1K Normal (OpenGL +Y), AO, Curvature, and world Position/Normal
via Cycles METAL GPU, and projects multi-view prop sheets onto UV + synthesizes PBR maps.

Zero project-specific / OpenCV dependencies.
"""

from __future__ import annotations

import argparse
import json
import math
import subprocess
import sys
from pathlib import Path
from typing import Any, Dict, List, Sequence, Tuple

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))


def _split_horizontal_panels(sheet_path: Path, expected_count: int, out_dir: Path, names: Sequence[str]) -> List[Path]:
    from PIL import Image

    out_dir.mkdir(parents=True, exist_ok=True)
    with Image.open(sheet_path) as im:
        rgba = np.asarray(im.convert("RGBA"), dtype=np.float32)
        rgb = rgba[:, :, :3] / 255.0
        border = np.concatenate([rgb[0, :, :], rgb[-1, :, :], rgb[:, 0, :], rgb[:, -1, :]], axis=0)
        bg = np.median(border, axis=0)
        mask = np.linalg.norm(rgb - bg[None, None, :], axis=2) > (18.0 / 255.0)
        col_fg = mask.any(axis=0)
        padded = np.concatenate([[False], col_fg, [False]])
        starts = np.where(~padded[:-1] & padded[1:])[0]
        ends = np.where(padded[:-1] & ~padded[1:])[0]
        runs = [(int(s), int(e)) for s, e in zip(starts, ends) if (e - s) > 20]
        if len(runs) != expected_count:
            w = im.size[0] // expected_count
            runs = [(i * w, (i + 1) * w) for i in range(expected_count)]
        paths: List[Path] = []
        for nm, (x0, x1) in zip(names, runs):
            pad = 16
            crop = im.crop((max(0, x0 - pad), 0, min(im.size[0], x1 + pad), im.size[1]))
            p = out_dir / f"{nm}.png"
            crop.save(p)
            paths.append(p)
        return paths


def run_prop_bake_stage(
    prop_kind: str,
    source_fbx: Path,
    out_dir: Path,
    target_size_m: float,
    target_tris: int = 3500,
    resolution: int = 1024,
) -> Dict[str, Any]:
    import bpy
    from mathutils import Vector

    out_dir.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(source_fbx))
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    high = max(meshes, key=lambda o: len(o.data.vertices))
    for o in list(bpy.data.objects):
        if o != high:
            bpy.data.objects.remove(o, do_unlink=True)
    high.name = f"{prop_kind}_High"

    bpy.context.view_layer.objects.active = high
    high.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Orient and scale per prop kind
    bb = [high.matrix_world @ Vector(c) for c in high.bound_box]
    if prop_kind == "miner_helmet":
        # Ensure headlamp faces -Y: headlamp end is narrower in X than back dome
        ys = np.array([v.co.y for v in high.data.vertices])
        xs = np.array([abs(v.co.x) for v in high.data.vertices])
        y_hi = ys > np.percentile(ys, 85)
        y_lo = ys < np.percentile(ys, 15)
        if xs[y_hi].mean() < xs[y_lo].mean():
            high.rotation_euler = (0.0, 0.0, math.pi)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
        bb = [high.matrix_world @ Vector(c) for c in high.bound_box]
        span_y = max(v.y for v in bb) - min(v.y for v in bb)
        sf = target_size_m / max(span_y, 1e-4)
    else:  # miner_sledgehammer: iron head at +Z (wider X), grip at Z=0
        zs = np.array([v.co.z for v in high.data.vertices])
        xs = np.array([abs(v.co.x) for v in high.data.vertices])
        z_hi = zs > np.percentile(zs, 90)
        z_lo = zs < np.percentile(zs, 10)
        if xs[z_lo].max() > xs[z_hi].max():
            high.rotation_euler = (math.pi, 0.0, 0.0)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
        bb = [high.matrix_world @ Vector(c) for c in high.bound_box]
        span_z = max(v.z for v in bb) - min(v.z for v in bb)
        sf = target_size_m / max(span_z, 1e-4)

    high.scale = (sf, sf, sf)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bb = [high.matrix_world @ Vector(c) for c in high.bound_box]
    cx = 0.5 * (min(v.x for v in bb) + max(v.x for v in bb))
    cy = 0.5 * (min(v.y for v in bb) + max(v.y for v in bb))
    min_z = min(v.z for v in bb)
    high.location = (-cx, -cy, -min_z)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Low-poly decimate + Smart UV
    low = high.copy()
    low.data = high.data.copy()
    low.name = prop_kind
    bpy.context.collection.objects.link(low)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = low
    low.select_set(True)

    cur_polys = len(low.data.polygons)
    if cur_polys > target_tris:
        dec = low.modifiers.new("PropDec", "DECIMATE")
        dec.ratio = float(target_tris) / float(cur_polys)
        bpy.ops.object.modifier_apply(modifier=dec.name)

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.004, correct_aspect=True, scale_to_bounds=True)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(margin=0.002)
    bpy.ops.object.mode_set(mode="OBJECT")

    cage = low.copy()
    cage.data = low.data.copy()
    cage.name = "Prop_Cage"
    bpy.context.collection.objects.link(cage)
    bpy.context.view_layer.objects.active = cage
    disp = cage.modifiers.new("Disp", "DISPLACE")
    disp.strength = 0.015 * target_size_m
    bpy.ops.object.modifier_apply(modifier=disp.name)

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

    high_mat = bpy.data.materials.new("Prop_High_Mat")
    high_mat.use_nodes = True
    nt_h = high_mat.node_tree
    nt_h.nodes.clear()
    out_h = nt_h.nodes.new("ShaderNodeOutputMaterial")
    emit_h = nt_h.nodes.new("ShaderNodeEmission")
    nt_h.links.new(emit_h.outputs["Emission"], out_h.inputs["Surface"])
    high.data.materials.clear()
    high.data.materials.append(high_mat)

    low_mat = bpy.data.materials.new("Prop_Low_Mat")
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

    def _bake_s2a(bake_type: str, samples: int = 8):
        scene.cycles.samples = samples
        scene.render.bake.use_selected_to_active = True
        scene.render.bake.use_cage = True
        scene.render.bake.cage_object = cage
        scene.render.bake.max_ray_distance = 0.04 * target_size_m
        scene.render.bake.margin = 16
        bpy.ops.object.select_all(action="DESELECT")
        high.select_set(True)
        low.select_set(True)
        bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type=bake_type)

    img_nrm = _new_img("Normal_Bake")
    scene.render.bake.normal_space = "TANGENT"
    scene.render.bake.normal_r = "POS_X"
    scene.render.bake.normal_g = "POS_Y"
    scene.render.bake.normal_b = "POS_Z"
    _bake_s2a("NORMAL", samples=4)
    img_nrm.filepath_raw = str(out_dir / "Normal.png")
    img_nrm.file_format = "PNG"
    img_nrm.save()

    ao_node = nt_h.nodes.new("ShaderNodeAmbientOcclusion")
    ao_node.samples = 16
    ao_node.only_local = True
    ao_node.inputs["Distance"].default_value = 0.25 * target_size_m
    nt_h.links.new(ao_node.outputs["AO"], emit_h.inputs["Color"])
    img_ao = _new_img("AO_Bake")
    _bake_s2a("EMIT", samples=16)
    img_ao.filepath_raw = str(out_dir / "AO.png")
    img_ao.file_format = "PNG"
    img_ao.save()

    geom_h = nt_h.nodes.new("ShaderNodeNewGeometry")
    mr_h = nt_h.nodes.new("ShaderNodeMapRange")
    mr_h.inputs["From Min"].default_value = 0.42
    mr_h.inputs["From Max"].default_value = 0.58
    nt_h.links.new(geom_h.outputs["Pointiness"], mr_h.inputs["Value"])
    nt_h.links.new(mr_h.outputs["Result"], emit_h.inputs["Color"])
    img_curv = _new_img("Curvature_Bake")
    _bake_s2a("EMIT", samples=1)
    img_curv.filepath_raw = str(out_dir / "Curvature.png")
    img_curv.file_format = "PNG"
    img_curv.save()

    nt_l.nodes.clear()
    out_l = nt_l.nodes.new("ShaderNodeOutputMaterial")
    emit_l = nt_l.nodes.new("ShaderNodeEmission")
    geom_l = nt_l.nodes.new("ShaderNodeNewGeometry")
    tex_node = nt_l.nodes.new("ShaderNodeTexImage")
    nt_l.nodes.active = tex_node
    nt_l.links.new(emit_l.outputs["Emission"], out_l.inputs["Surface"])

    def _self_bake(link_out, fname: str):
        nt_l.links.new(link_out, emit_l.inputs["Color"])
        im = _new_img(fname, is_float=True)
        scene.cycles.samples = 1
        scene.render.bake.use_selected_to_active = False
        scene.render.bake.margin = 2
        bpy.ops.object.select_all(action="DESELECT")
        low.select_set(True)
        bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type="EMIT")
        px = np.empty(resolution * resolution * 4, dtype=np.float32)
        im.pixels.foreach_get(px)
        np.save(out_dir / fname, px.reshape(resolution, resolution, 4)[:, :, :3])

    _self_bake(geom_l.outputs["Position"], "pos_world.npy")
    _self_bake(geom_l.outputs["Normal"], "norm_world.npy")
    val_node = nt_l.nodes.new("ShaderNodeValue")
    val_node.outputs[0].default_value = 1.0
    _self_bake(val_node.outputs[0], "uv_mask.npy")
    np.save(out_dir / "uv_mask.npy", np.load(out_dir / "uv_mask.npy")[:, :, 0])

    bb_low = [low.matrix_world @ Vector(c) for c in low.bound_box]
    bmin = [min(v[i] for v in bb_low) for i in range(3)]
    bmax = [max(v[i] for v in bb_low) for i in range(3)]

    bpy.data.objects.remove(cage, do_unlink=True)
    bpy.data.objects.remove(high, do_unlink=True)
    blend_path = out_dir / f"{prop_kind}_a3.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

    return {
        "prop_kind": prop_kind,
        "low_tris": len(low.data.polygons),
        "bounds_min": bmin,
        "bounds_max": bmax,
        "blend_path": str(blend_path),
    }


def project_prop_textures(
    prop_kind: str,
    work_dir: Path,
    sheet_path: Path,
    bounds_min: Sequence[float],
    bounds_max: Sequence[float],
) -> None:
    from PIL import Image
    from scipy import ndimage
    from tools.character_factory.pipeline_a.multiview_project_bake import _extract_fg_and_bbox, _sample_bilinear

    views_tmp = work_dir / "_views"
    if prop_kind == "miner_helmet":
        panels = _split_horizontal_panels(sheet_path, 3, views_tmp, ["front", "side", "back"])
        # Side panel headlamp points RIGHT (+u) -> front (-Y) is at u=1, back (+Y) at u=0 -> y_neg
        view_defs = [
            (panels[0], np.array([0.0, -1.0, 0.0], dtype=np.float32), "x_pos"),
            (panels[1], np.array([-1.0, 0.0, 0.0], dtype=np.float32), "y_neg"),
            (panels[1], np.array([1.0, 0.0, 0.0], dtype=np.float32), "y_neg"),
            (panels[2], np.array([0.0, 1.0, 0.0], dtype=np.float32), "x_neg"),
        ]
    else:
        panels = _split_horizontal_panels(sheet_path, 2, views_tmp, ["front", "side"])
        view_defs = [
            (panels[0], np.array([0.0, -1.0, 0.0], dtype=np.float32), "x_pos"),
            (panels[0], np.array([0.0, 1.0, 0.0], dtype=np.float32), "x_neg"),
            (panels[1], np.array([1.0, 0.0, 0.0], dtype=np.float32), "y_pos"),
            (panels[1], np.array([-1.0, 0.0, 0.0], dtype=np.float32), "y_neg"),
        ]

    pos = np.flipud(np.load(work_dir / "pos_world.npy"))
    nrm = np.flipud(np.load(work_dir / "norm_world.npy"))
    uv_mask = np.flipud(np.load(work_dir / "uv_mask.npy")) > 0.5
    res_h, res_w = pos.shape[:2]

    with Image.open(work_dir / "Curvature.png") as cm:
        curv = np.asarray(cm.convert("L"), dtype=np.float32) / 255.0

    nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=2, keepdims=True), 1e-6)
    min_x, min_y, min_z = [float(v) for v in bounds_min]
    max_x, max_y, max_z = [float(v) for v in bounds_max]
    span_x = max(max_x - min_x, 1e-5)
    span_y = max(max_y - min_y, 1e-5)
    span_z = max(max_z - min_z, 1e-5)

    px, py, pz = pos[:, :, 0], pos[:, :, 1], pos[:, :, 2]
    v_norm_z = np.clip((max_z - pz) / span_z, 0.0, 1.0)

    accum_rgb = np.zeros((res_h, res_w, 3), dtype=np.float32)
    accum_w = np.zeros((res_h, res_w), dtype=np.float32)

    for p, v_nrm, h_mode in view_defs:
        rgb, fg_mask, (bx0, by0, bx1, by1) = _extract_fg_and_bbox(p)
        ih, iw = rgb.shape[:2]
        if h_mode == "x_pos":
            u_norm = np.clip((px - min_x) / span_x, 0.0, 1.0)
        elif h_mode == "x_neg":
            u_norm = np.clip((max_x - px) / span_x, 0.0, 1.0)
        elif h_mode == "y_pos":
            u_norm = np.clip((py - min_y) / span_y, 0.0, 1.0)
        else:
            u_norm = np.clip((max_y - py) / span_y, 0.0, 1.0)

        u_img = (bx0 + u_norm * (bx1 - bx0)) / max(iw - 1, 1)
        v_img = (by0 + v_norm_z * (by1 - by0)) / max(ih - 1, 1)
        fg_eroded = ndimage.binary_erosion(fg_mask, iterations=2).astype(np.float32)
        fg_sample = _sample_bilinear(fg_eroded, u_img, v_img)
        rgb_sample = _sample_bilinear(rgb, u_img, v_img)
        ndotv = np.clip(np.sum(nrm * v_nrm[None, None, :], axis=2), 0.0, 1.0)
        w = (ndotv ** 4) * (fg_sample > 0.5).astype(np.float32) * uv_mask.astype(np.float32)
        accum_rgb += rgb_sample * w[..., None]
        accum_w += w

    valid = uv_mask & (accum_w > 1e-4)
    albedo = np.zeros((res_h, res_w, 3), dtype=np.float32)
    albedo[valid] = accum_rgb[valid] / accum_w[valid, None]
    blind = uv_mask & ~valid
    if blind.any() and valid.any():
        _, idx = ndimage.distance_transform_edt(~valid, return_indices=True)
        albedo[blind] = albedo[idx[0][blind], idx[1][blind]]

    if prop_kind == "miner_helmet":
        is_lamp = (py < min_y + 0.14 * span_y) & (np.abs(px) < 0.22 * span_x) & (pz > min_z + 0.25 * span_z)
        metallic = np.full((res_h, res_w), 0.35, dtype=np.float32)
        metallic[is_lamp] = 0.85
        roughness = np.full((res_h, res_w), 0.48, dtype=np.float32)
        roughness[is_lamp] = 0.28
        emission = np.zeros((res_h, res_w, 3), dtype=np.float32)
        emission[is_lamp & (np.abs(px) < 0.14 * span_x)] = [1.0, 0.88, 0.62]
        Image.fromarray((emission * 255.0).astype(np.uint8), mode="RGB").save(work_dir / "Emission.png")
    else:
        is_head = pz > (min_z + 0.85 * span_z)
        is_grip = pz < (min_z + 0.25 * span_z)
        metallic = np.zeros((res_h, res_w), dtype=np.float32)
        metallic[is_head] = 0.85
        roughness = np.full((res_h, res_w), 0.78, dtype=np.float32)
        roughness[is_head] = 0.45
        roughness[is_grip] = 0.90

    roughness = np.clip(roughness - (curv - 0.5) * 0.14, 0.22, 0.96)

    def _dilate(arr: np.ndarray) -> np.ndarray:
        out = arr.copy()
        _, idx = ndimage.distance_transform_edt(~uv_mask, return_indices=True)
        dist = ndimage.distance_transform_edt(~uv_mask)
        pad = (~uv_mask) & (dist <= 16)
        out[pad] = arr[idx[0][pad], idx[1][pad]]
        return out

    Image.fromarray((np.clip(_dilate(albedo), 0, 1) * 255).astype(np.uint8), mode="RGB").save(work_dir / "Albedo.png")
    Image.fromarray((np.clip(_dilate(roughness), 0, 1) * 255).astype(np.uint8), mode="L").save(work_dir / "Roughness.png")
    Image.fromarray((np.clip(_dilate(metallic), 0, 1) * 255).astype(np.uint8), mode="L").save(work_dir / "Metallic.png")


def attach_prop_material(blend_path: Path, pbr_dir: Path, prop_kind: str) -> None:
    import bpy

    bpy.ops.wm.open_mainfile(filepath=str(blend_path))
    obj = next(o for o in bpy.data.objects if o.type == "MESH")
    mat = bpy.data.materials.new(f"Mat_{prop_kind}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    def _load(fname: str, cs: str):
        p = pbr_dir / fname
        if not p.exists():
            return None
        im = bpy.data.images.load(str(p), check_existing=True)
        im.colorspace_settings.name = cs
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = im
        return tex

    alb = _load("Albedo.png", "sRGB")
    if alb:
        nt.links.new(alb.outputs["Color"], bsdf.inputs["Base Color"])
    met = _load("Metallic.png", "Non-Color")
    if met:
        nt.links.new(met.outputs["Color"], bsdf.inputs["Metallic"])
    rgh = _load("Roughness.png", "Non-Color")
    if rgh:
        nt.links.new(rgh.outputs["Color"], bsdf.inputs["Roughness"])
    nrm = _load("Normal.png", "Non-Color")
    if nrm:
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(nrm.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    emi = _load("Emission.png", "sRGB")
    if emi and "Emission Color" in bsdf.inputs:
        nt.links.new(emi.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 3.0

    obj.data.materials.clear()
    obj.data.materials.append(mat)
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))


def main() -> None:
    if "--blender-stage" in sys.argv:
        argv = sys.argv[sys.argv.index("--") + 1:]
        p = argparse.ArgumentParser()
        p.add_argument("--blender-stage", required=True, choices=["bake", "attach"])
        p.add_argument("--prop-kind", required=True)
        p.add_argument("--source-fbx", default="")
        p.add_argument("--out-dir", required=True)
        p.add_argument("--size-m", type=float, default=0.30)
        p.add_argument("--blend", default="")
        args = p.parse_args(argv)
        if args.blender_stage == "bake":
            rep = run_prop_bake_stage(args.prop_kind, Path(args.source_fbx), Path(args.out_dir), args.size_m)
            (Path(args.out_dir) / "bake_meta.json").write_text(json.dumps(rep, indent=2), encoding="utf-8")
        else:
            attach_prop_material(Path(args.blend), Path(args.out_dir), args.prop_kind)
        return

    parser = argparse.ArgumentParser(description="Project and bake prop PBR textures")
    parser.add_argument("--prop-kind", required=True, choices=["miner_helmet", "miner_sledgehammer"])
    parser.add_argument("--source-fbx", required=True)
    parser.add_argument("--sheet", required=True)
    parser.add_argument("--out-dir", required=True)
    parser.add_argument("--size-m", type=float, required=True)
    args = parser.parse_args()

    blender_bin = "/Applications/Blender.app/Contents/MacOS/Blender"
    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        [
            blender_bin, "-b", "--factory-startup", "--python", __file__, "--",
            "--blender-stage", "bake", "--prop-kind", args.prop_kind,
            "--source-fbx", args.source_fbx, "--out-dir", str(out_dir), "--size-m", str(args.size_m),
        ],
        check=True,
    )
    meta = json.loads((out_dir / "bake_meta.json").read_text(encoding="utf-8"))
    project_prop_textures(args.prop_kind, out_dir, Path(args.sheet), meta["bounds_min"], meta["bounds_max"])
    subprocess.run(
        [
            blender_bin, "-b", "--factory-startup", "--python", __file__, "--",
            "--blender-stage", "attach", "--prop-kind", args.prop_kind,
            "--blend", meta["blend_path"], "--out-dir", str(out_dir),
        ],
        check=True,
    )
    print(json.dumps({"prop": args.prop_kind, "low_tris": meta["low_tris"], "blend": meta["blend_path"]}))


if __name__ == "__main__":
    main()
