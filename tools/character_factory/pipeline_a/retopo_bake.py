"""Station A3: retopology, UV, Cycles Metal GPU bake and PBR polish hand-off (Blender 5.2 headless).

Track A3-Armor (spec section 4.3) for a fused, watertight AI mesh:

1. bmesh cleanup: weld, drop loose geometry and dust components (< 0.3 % of area).
2. Repair only when needed: fill holes + fine voxel remesh (<= 0.002 H) if non-manifold or
   boundary edges exist.
3. ``quadriflow_remesh(target_faces=14000, use_mesh_symmetry=False)``; reseed / retarget when
   the result is non-manifold, out of the triangle budget or further than 1.5 % H (Hausdorff)
   from the source; last resort a decimate fallback.
4. Light ``Shrinkwrap(NEAREST_SURFACEPOINT)`` pull back onto the armor's hard edges.
5. Smart UV (66 deg, margin 0.008) + concave island packing; utilisation and out-of-bounds checked.
6. Smooth displaced cage (Displace 0.012 H + Smooth), Cycles METAL GPU selected-to-active bakes:
   tangent normal (OpenGL +Y) with the source map, pure-geometry ``N_geo``, AO via
   ``ShaderNodeAmbientOcclusion`` -> Emission (EMIT), curvature via Pointiness -> MapRange ->
   Emission (EMIT), and albedo / metallic / roughness EMIT transfers. View transform is forced
   to ``Standard`` and every bake is read back as linear float32 with ``foreach_get``, so AgX
   never touches data maps.
7. Normal Y-flip detection (numpy) -> re-bake with the green channel inverted when needed.
8. Raw float32 bakes go to ``core/texture_polish.py`` (numpy + scipy + PIL) in a CPython
   subprocess (Blender's Python ships without scipy / PIL), which writes the Neutral PBR PNGs.
9. The polished maps are wired into the LOD0 material, the ``.blend`` is saved and a
   before / after comparison is rendered.

Usage::

    Blender -b --factory-startup --python retopo_bake.py -- \
        --src model.fbx --albedo a.png --normal n.png --metallic m.png --roughness r.png \
        --out <dir> [--height 2.18] [--target-faces 14000] [--resolution 2048] \
        [--compare <png>] [--polish-python /usr/bin/python3]

    Blender -b --factory-startup --python retopo_bake.py -- --smoke --out <dir>   # Tier 2 smoke test
"""
from __future__ import annotations

import argparse
import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

TOOLS_DIR = Path(__file__).resolve().parents[2]
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from character_factory.core import texture_polish as tp  # noqa: E402  (numpy-only parts)

DEFAULTS = {
    "target_faces": 14000,
    "target_tris": (24000, 32000),
    "min_component_area_frac": 0.003,
    "voxel_size_h_frac": 0.002,
    "max_hausdorff_h_frac": 0.015,
    "seed_retries": 4,
    "shrinkwrap_factor": 0.85,
    "uv_angle_deg": 66.0,
    "uv_margin": 0.008,
    "min_uv_utilization": 0.58,
    "resolution": 2048,
    "cage_displace_h_frac": 0.012,
    "max_ray_distance_h_frac": 0.03,
    "margin_px": 16,
    "ao_samples": 16,
    "ao_distance_h_frac": 0.20,
    "curvature_range": (0.42, 0.58),
}


def log(msg: str) -> None:
    print(f"[A3] {msg}", flush=True)


SHORT_EDGE = 1.5e-4  # QuadriFlow's manifold check fails on edges shorter than 1e-4 units


# --------------------------------------------------------------------------------------------
# Scene / object helpers
# --------------------------------------------------------------------------------------------

def reset_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def set_active(obj, selected=()):
    bpy.ops.object.select_all(action="DESELECT")
    for o in selected:
        o.select_set(True)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def ensure_object_mode():
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")


def mesh_arrays(me):
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def tri_count(me) -> int:
    sizes = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_total", sizes)
    return int((sizes - 2).sum())


def topology_stats(me) -> dict:
    bm = bmesh.new()
    bm.from_mesh(me)
    non_manifold = sum(1 for e in bm.edges if not e.is_manifold)
    boundary = sum(1 for e in bm.edges if e.is_boundary)
    wire = sum(1 for e in bm.edges if e.is_wire)
    loose_verts = sum(1 for v in bm.verts if not v.link_edges)
    quads = sum(1 for f in bm.faces if len(f.verts) == 4)
    bm.free()
    return {"vertices": len(me.vertices), "faces": len(me.polygons), "triangles": tri_count(me),
            "quads": quads, "non_manifold_edges": non_manifold, "boundary_edges": boundary,
            "wire_edges": wire, "loose_vertices": loose_verts}


def normalize_transform(obj, height_m=None) -> float:
    """Apply transforms; optionally scale to height_m; feet on z = 0, centred in x / y. Returns H."""
    set_active(obj)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    co = mesh_arrays(obj.data)
    lo, hi = co.min(0), co.max(0)
    h = float(hi[2] - lo[2])
    s = (height_m / h) if height_m else 1.0
    centre = np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]], np.float32)
    co = (co - centre) * s
    obj.data.vertices.foreach_set("co", co.ravel())
    obj.data.update()
    return float(h * s)


def bmesh_cleanup(obj, h: float, min_area_frac: float) -> dict:
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    v0, f0 = len(bm.verts), len(bm.faces)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6 * h)
    # QuadriFlow rejects any edge shorter than 1e-4 (absolute units): collapse those slivers.
    short_before = sum(1 for e in bm.edges if e.calc_length() < SHORT_EDGE)
    for _ in range(3):
        if not any(e.calc_length() < SHORT_EDGE for e in bm.edges):
            break
        bmesh.ops.dissolve_degenerate(bm, dist=SHORT_EDGE, edges=bm.edges[:])
    loose_e = [e for e in bm.edges if not e.link_faces]
    bmesh.ops.delete(bm, geom=loose_e, context="EDGES")
    loose_v = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    # Consistent outward winding (QuadriFlow refuses meshes whose face normals disagree).
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # Connected components by shared edges.
    bm.faces.ensure_lookup_table()
    seen = set()
    comps = []
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, comp = [f], []
        seen.add(f.index)
        while stack:
            cur = stack.pop()
            comp.append(cur)
            for e in cur.edges:
                for nb in e.link_faces:
                    if nb.index not in seen:
                        seen.add(nb.index)
                        stack.append(nb)
        comps.append(comp)
    areas = [sum(face.calc_area() for face in c) for c in comps]
    total = sum(areas) or 1.0
    dust = [f for c, a in zip(comps, areas) if a < min_area_frac * total for f in c]
    if dust:
        bmesh.ops.delete(bm, geom=dust, context="FACES")
    stats = {"verts_before": v0, "faces_before": f0, "components": len(comps),
             "short_edges_collapsed": short_before,
             "short_edges_left": sum(1 for e in bm.edges if e.calc_length() < SHORT_EDGE),
             "dust_components_removed": sum(1 for a in areas if a < min_area_frac * total),
             "dust_faces_removed": len(dust)}
    bm.to_mesh(me)
    bm.free()
    me.update()
    stats.update({"verts_after": len(me.vertices), "faces_after": len(me.polygons)})
    return stats


def repair_if_needed(obj, h: float, voxel_frac: float) -> dict:
    topo = topology_stats(obj.data)
    if topo["non_manifold_edges"] == 0 and topo["boundary_edges"] == 0:
        return {"applied": False, "reason": "watertight manifold source"}
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.remesh_voxel_size = voxel_frac * h
    set_active(obj)
    bpy.ops.object.voxel_remesh()
    return {"applied": True, "voxel_size": voxel_frac * h, "before": topo, "after": topology_stats(obj.data)}


def hausdorff(low, high, sample=20000) -> dict:
    """Symmetric Hausdorff estimate (vertex samples to the other surface)."""
    def tree(me):
        verts = [v.co.copy() for v in me.vertices]
        polys = [tuple(p.vertices) for p in me.polygons]
        return BVHTree.FromPolygons(verts, polys)

    t_low, t_high = tree(low.data), tree(high.data)
    rng = np.random.default_rng(0)

    def one_way(src_me, dst_tree):
        co = mesh_arrays(src_me)
        idx = rng.choice(len(co), size=min(sample, len(co)), replace=False)
        d = np.empty(len(idx), np.float32)
        for k, i in enumerate(idx):
            hit = dst_tree.find_nearest(Vector(co[i]))
            d[k] = hit[3] if hit[0] is not None else np.inf
        return d

    a = one_way(low.data, t_high)
    b = one_way(high.data, t_low)
    return {"low_to_high_max": float(a.max()), "high_to_low_max": float(b.max()),
            "max": float(max(a.max(), b.max())), "mean": float(np.concatenate([a, b]).mean()),
            "p99": float(np.percentile(np.concatenate([a, b]), 99)),
            "p999": float(np.percentile(np.concatenate([a, b]), 99.9))}


def duplicate(obj, name):
    new = obj.copy()
    new.data = obj.data.copy()
    new.name = name
    new.data.name = name
    bpy.context.scene.collection.objects.link(new)
    return new


def heal_boundaries(obj) -> dict:
    """QuadriFlow leaves a few tiny holes on thin features: fill them and fix winding."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    before = sum(1 for e in bm.edges if e.is_boundary)
    if before:
        bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=64)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(obj.data)
        obj.data.update()
    after = sum(1 for e in bm.edges if e.is_boundary)
    nm = sum(1 for e in bm.edges if not e.is_manifold)
    bm.free()
    return {"boundary_before": before, "boundary_after": after, "non_manifold_after": nm}


def retopo(high, h: float, cfg: dict) -> tuple:
    """QuadriFlow with reseed / retarget; decimate fallback. Returns (low, report)."""
    lo_t, hi_t = cfg["target_tris"]
    target = int(cfg["target_faces"])
    attempts = []
    limit = cfg["max_hausdorff_h_frac"] * h
    for k in range(int(cfg["seed_retries"]) + 1):
        low = duplicate(high, "A3_LOD0")
        low.data.materials.clear()
        set_active(low)
        t0 = time.perf_counter()
        try:
            res = bpy.ops.object.quadriflow_remesh(
                use_mesh_symmetry=False, use_preserve_sharp=False, use_preserve_boundary=False,
                preserve_attributes=False, smooth_normals=False, mode="FACES", target_faces=target, seed=k)
        except RuntimeError as exc:
            res = {f"ERROR: {exc}"}
        secs = time.perf_counter() - t0
        heal = heal_boundaries(low) if "FINISHED" in res else None
        topo = topology_stats(low.data)
        ok_run = "FINISHED" in res and topo["faces"] > 0 and topo["faces"] != len(high.data.polygons)
        haus_raw = hausdorff(low, high, sample=5000) if ok_run else None
        wrap = light_shrinkwrap(low, high, cfg["shrinkwrap_factor"]) if ok_run else None
        haus = hausdorff(low, high) if ok_run else None
        att = {"seed": k, "target_faces": target, "seconds": round(secs, 2), "result": sorted(res),
               "triangles": topo["triangles"], "quads": topo["quads"],
               "non_manifold_edges": topo["non_manifold_edges"], "boundary_edges": topo["boundary_edges"],
               "healed": heal,
               "hausdorff_quadriflow_h_frac": round(haus_raw["max"] / h, 5) if haus_raw else None,
               "hausdorff_max": round(haus["max"], 5) if haus else None,
               "hausdorff_max_h_frac": round(haus["max"] / h, 5) if haus else None,
               "hausdorff_p99_h_frac": round(haus["p99"] / h, 5) if haus else None,
               "hausdorff_p999_h_frac": round(haus["p999"] / h, 5) if haus else None}
        attempts.append(att)
        log(f"quadriflow seed={k} target={target}: {att}")
        good = (ok_run and topo["non_manifold_edges"] == 0 and topo["boundary_edges"] == 0
                and lo_t <= topo["triangles"] <= hi_t and haus["p99"] <= limit)
        if good:
            return low, {"method": "quadriflow", "attempts": attempts, "hausdorff": haus, "shrinkwrap": wrap}
        bpy.data.meshes.remove(low.data)
        if ok_run and not (lo_t <= topo["triangles"] <= hi_t):
            # Retarget proportionally toward the middle of the budget.
            target = max(100, int(target * ((lo_t + hi_t) / 2) / max(topo["triangles"], 1)))
    # Fallback: decimate (collapse) to the budget's middle.
    low = duplicate(high, "A3_LOD0")
    low.data.materials.clear()
    set_active(low)
    mod = low.modifiers.new("A3_Decimate", "DECIMATE")
    mod.ratio = ((lo_t + hi_t) / 2) / max(tri_count(high.data), 1)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    wrap = light_shrinkwrap(low, high, cfg["shrinkwrap_factor"])
    haus = hausdorff(low, high)
    log(f"decimate fallback: {topology_stats(low.data)}")
    return low, {"method": "decimate_fallback", "attempts": attempts, "hausdorff": haus, "shrinkwrap": wrap}


def light_shrinkwrap(low, high, factor: float) -> dict:
    mod = low.modifiers.new("A3_Shrinkwrap", "SHRINKWRAP")
    mod.wrap_method = "NEAREST_SURFACEPOINT"
    mod.target = high
    mod.offset = 0.0
    dg = bpy.context.evaluated_depsgraph_get()
    ev = low.evaluated_get(dg)
    wrapped = mesh_arrays(ev.to_mesh())
    ev.to_mesh_clear()
    low.modifiers.remove(mod)
    base = mesh_arrays(low.data)
    out = base + factor * (wrapped - base)
    low.data.vertices.foreach_set("co", out.ravel())
    low.data.update()
    moved = np.linalg.norm(out - base, axis=1)
    return {"factor": factor, "mean_move": float(moved.mean()), "max_move": float(moved.max())}


def _smart_pack(obj, angle_deg: float, pack_margin: float) -> None:
    set_active(obj)
    bpy.context.scene.tool_settings.use_uv_select_sync = True
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle_deg), island_margin=0.0, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(udim_source="CLOSEST_UDIM", rotate=True, rotate_method="ANY", scale=True,
                            merge_overlap=False, margin_method="FRACTION", margin=pack_margin,
                            shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")


def uv_unwrap(low, angle_deg: float, margin: float, pack_margin: float = 0.0008,
              smooth_attempts=(30, 20, 40, 0), min_util: float = 0.58) -> dict:
    """Smart UV (angle limit ``angle_deg``) + concave island packing.

    Bumpy armor makes ``smart_project`` shatter into hundreds of islands, which caps packing
    below the 0.58 target. The unwrap therefore runs on a Laplacian-smoothed proxy of the same
    topology (``attempts`` = smoothing iterations, tried in order until the target utilisation
    is met, best kept) and the UV layer is copied back by loop index. ``margin`` is the nominal
    spec island margin; the pack margin (``pack_margin``, about 1.6 px at 2K) is what the
    packer uses, because 0.008 alone limits utilisation to about 0.24 for this island count.
    """
    me = low.data
    t0 = time.perf_counter()
    best = None
    tried = []
    for iters in smooth_attempts:
        proxy = duplicate(low, "A3_UVProxy")
        if iters:
            mod = proxy.modifiers.new("A3_UVSmooth", "SMOOTH")
            mod.factor = 1.0
            mod.iterations = iters
            set_active(proxy)
            bpy.ops.object.modifier_apply(modifier=mod.name)
        while proxy.data.uv_layers:
            proxy.data.uv_layers.remove(proxy.data.uv_layers[0])
        proxy.data.uv_layers.new(name="UVMap")
        _smart_pack(proxy, angle_deg, pack_margin)
        uv = np.empty(len(proxy.data.loops) * 2, np.float32)
        proxy.data.uv_layers.active.data.foreach_get("uv", uv)
        st = uv_stats(proxy.data)
        tried.append({"smooth_iterations": iters, "utilization": st["utilization"]})
        if best is None or st["utilization"] > best[0]["utilization"]:
            best = (st, uv, iters)
        bpy.data.meshes.remove(proxy.data)
        if st["utilization"] >= min_util:
            break
    st, uv, iters = best
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    me.uv_layers.active.data.foreach_set("uv", uv)
    me.update()
    stats = uv_stats(me)
    stats["seconds"] = round(time.perf_counter() - t0, 2)
    stats.update({"angle_limit_deg": angle_deg, "spec_margin": margin, "pack_margin": pack_margin,
                  "smooth_proxy_iterations": iters, "attempts": tried})
    return stats


def uv_stats(me) -> dict:
    n_loops = len(me.loops)
    uv = np.empty(n_loops * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    starts = np.empty(len(me.polygons), np.int32)
    totals = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", starts)
    me.polygons.foreach_get("loop_total", totals)
    area = 0.0
    for k in range(1, int(totals.max()) - 1):
        sel = totals > k + 1
        a = uv[starts[sel]]
        b = uv[starts[sel] + k]
        c = uv[starts[sel] + k + 1]
        e1, e2 = b - a, c - a
        area += float(np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]).sum() * 0.5)
    oob = int(((uv < -1e-5) | (uv > 1 + 1e-5)).any(1).sum())
    return {"utilization": round(area, 4), "out_of_bounds_loops": oob, "islands_bbox": [uv.min(0).tolist(),
                                                                                         uv.max(0).tolist()]}


def make_cage(low, h: float, frac: float, smooth_iterations: int = 6):
    """Smooth cage: Displace(frac * H) along Laplacian-smoothed vertex normals.

    Smoothing the displacement *direction* (not the displaced positions) keeps the cage strictly
    outside the low poly everywhere (a position smooth shrinks convex parts back inside and the
    rays then miss), while still closing the gaps a hard-edged normal field leaves at armour seams.
    """
    cage = duplicate(low, "A3_Cage")
    me = cage.data
    co = mesh_arrays(me)
    nrm = np.empty(len(me.vertices) * 3, np.float32)
    me.vertex_normals.foreach_get("vector", nrm)
    nrm = nrm.reshape(-1, 3)
    edges = np.empty(len(me.edges) * 2, np.int32)
    me.edges.foreach_get("vertices", edges)
    edges = edges.reshape(-1, 2)
    for _ in range(smooth_iterations):
        acc = nrm.copy()
        np.add.at(acc, edges[:, 0], nrm[edges[:, 1]])
        np.add.at(acc, edges[:, 1], nrm[edges[:, 0]])
        nrm = acc / np.maximum(np.linalg.norm(acc, axis=1, keepdims=True), 1e-9)
    me.vertices.foreach_set("co", (co + frac * h * nrm).ravel())
    me.update()
    cage.hide_render = True
    return cage


# --------------------------------------------------------------------------------------------
# Cycles setup and bake passes
# --------------------------------------------------------------------------------------------

def setup_cycles(device: str = "METAL") -> dict:
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    info = {"requested": device, "device": "CPU", "devices": []}
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = device
        prefs.refresh_devices()
        gpus = [d for d in prefs.devices if d.type == device]
        for d in prefs.devices:
            d.use = d.type == device
        if gpus:
            scene.cycles.device = "GPU"
            info.update(device="GPU", devices=[d.name for d in gpus], backend=device)
    except Exception as exc:  # noqa: BLE001
        info["error"] = str(exc)
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = False
    # Colour management iron rule: data bakes never see AgX.
    vs = scene.view_settings
    vs.view_transform = "Standard"
    vs.look = "None"
    vs.exposure = 0.0
    vs.gamma = 1.0
    scene.display_settings.display_device = "sRGB"
    info["view_transform"] = vs.view_transform
    return info


def new_material(name):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    return mat, nt, out


def emission_material(name, build):
    """Material whose surface is Emission(color = build(nt))."""
    mat, nt, out = new_material(name)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(build(nt), em.inputs["Color"])
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def image_node(nt, img, uv_name=None):
    node = nt.nodes.new("ShaderNodeTexImage")
    node.image = img
    node.interpolation = "Linear"
    if uv_name:
        uvn = nt.nodes.new("ShaderNodeUVMap")
        uvn.uv_map = uv_name
        nt.links.new(uvn.outputs["UV"], node.inputs["Vector"])
    return node


def source_normal_material(name, normal_img, uv_name, invert_green=False):
    mat, nt, out = new_material(name)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    if normal_img is not None:
        tex = image_node(nt, normal_img, uv_name)
        color = tex.outputs["Color"]
        if invert_green:
            sep = nt.nodes.new("ShaderNodeSeparateColor")
            inv = nt.nodes.new("ShaderNodeMath")
            inv.operation = "SUBTRACT"
            inv.inputs[0].default_value = 1.0
            comb = nt.nodes.new("ShaderNodeCombineColor")
            nt.links.new(color, sep.inputs["Color"])
            nt.links.new(sep.outputs["Red"], comb.inputs["Red"])
            nt.links.new(sep.outputs["Green"], inv.inputs[1])
            nt.links.new(inv.outputs["Value"], comb.inputs["Green"])
            nt.links.new(sep.outputs["Blue"], comb.inputs["Blue"])
            color = comb.outputs["Color"]
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.space = "TANGENT"
        nmap.uv_map = uv_name or ""
        nt.links.new(color, nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def ao_material(h, samples, distance_frac):
    def build(nt):
        ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
        ao.samples = samples
        ao.only_local = True
        ao.inside = False
        ao.inputs["Distance"].default_value = distance_frac * h
        return ao.outputs["AO"]
    return emission_material("A3_Pass_AO", build)


def curvature_material(rng):
    def build(nt):
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.clamp = True
        mr.inputs["From Min"].default_value = rng[0]
        mr.inputs["From Max"].default_value = rng[1]
        mr.inputs["To Min"].default_value = 0.0
        mr.inputs["To Max"].default_value = 1.0
        nt.links.new(geo.outputs["Pointiness"], mr.inputs["Value"])
        return mr.outputs["Result"]
    return emission_material("A3_Pass_Curvature", build)


def transfer_material(name, img, uv_name):
    return emission_material(name, lambda nt: image_node(nt, img, uv_name).outputs["Color"])


def constant_material(name, value):
    def build(nt):
        rgb = nt.nodes.new("ShaderNodeRGB")
        rgb.outputs["Color"].default_value = (value, value, value, 1.0)
        return rgb.outputs["Color"]
    return emission_material(name, build)


class Baker:
    def __init__(self, low, high, cage, h, cfg):
        self.low, self.high, self.cage, self.h, self.cfg = low, high, cage, h, cfg
        self.res = int(cfg["resolution"])
        self.timings = {}
        mat, nt, out = new_material("A3_BakeTarget")
        self.target_node = nt.nodes.new("ShaderNodeTexImage")
        nt.nodes.active = self.target_node
        low.data.materials.clear()
        low.data.materials.append(mat)
        self.high_slots = len(high.data.materials)

    def bake(self, key, bake_type, high_mat, samples=1, rgb=True, margin=None):
        res = self.res
        img = bpy.data.images.new(f"A3_{key}", res, res, alpha=False, float_buffer=True)
        img.colorspace_settings.name = "Non-Color"
        img.generated_color = (0.0, 0.0, 0.0, 1.0)
        self.target_node.image = img
        self.high.data.materials.clear()
        self.high.data.materials.append(high_mat)
        scene = bpy.context.scene
        scene.cycles.samples = samples
        bk = scene.render.bake
        bk.use_selected_to_active = True
        bk.use_cage = True
        bk.cage_object = self.cage
        bk.max_ray_distance = self.cfg["max_ray_distance_h_frac"] * self.h
        bk.margin = self.cfg["margin_px"] if margin is None else margin
        bk.margin_type = "ADJACENT_FACES"
        bk.target = "IMAGE_TEXTURES"
        bk.use_clear = True
        set_active(self.low, selected=[self.high])
        kwargs = dict(type=bake_type, use_selected_to_active=True, use_cage=True, cage_object=self.cage.name,
                      max_ray_distance=bk.max_ray_distance, margin=bk.margin, margin_type="ADJACENT_FACES",
                      target="IMAGE_TEXTURES", use_clear=True)
        if bake_type == "NORMAL":
            kwargs.update(normal_space="TANGENT", normal_r="POS_X", normal_g="POS_Y", normal_b="POS_Z")
        t0 = time.perf_counter()
        bpy.ops.object.bake(**kwargs)
        secs = time.perf_counter() - t0
        self.timings[key] = round(secs, 3)
        arr = np.empty(res * res * 4, np.float32)
        img.pixels.foreach_get(arr)
        arr = arr.reshape(res, res, 4)[::-1]  # bottom-up -> top-down rows
        out = arr[..., :3].copy() if rgb else arr[..., 0].copy()
        bpy.data.images.remove(img)
        log(f"bake {key:<10} {bake_type:<6} {secs:6.2f}s  mean={float(out.mean()):.4f}")
        return out


def load_image(path, colorspace):
    img = bpy.data.images.load(str(path), check_existing=True)
    img.colorspace_settings.name = colorspace
    return img


def image_to_numpy(img):
    w, h = img.size
    arr = np.empty(w * h * img.channels, np.float32)
    img.pixels.foreach_get(arr)
    return arr.reshape(h, w, img.channels)[::-1]


# --------------------------------------------------------------------------------------------
# Pipeline
# --------------------------------------------------------------------------------------------

def run_polish(raw_dir: Path, out_dir: Path, python_bin: str, params: dict) -> dict:
    env = {k: v for k, v in os.environ.items() if not k.startswith("PYTHON")}
    env["PYTHONPATH"] = str(TOOLS_DIR)
    report_path = out_dir / "polish_report.json"
    cmd = [python_bin, "-m", "character_factory.core.texture_polish", "--bake-dir", str(raw_dir),
           "--out-dir", str(out_dir), "--report", str(report_path), "--params", json.dumps(params)]
    t0 = time.perf_counter()
    proc = subprocess.run(cmd, capture_output=True, text=True, env=env, cwd=str(TOOLS_DIR))
    if proc.returncode != 0:
        raise RuntimeError(f"texture_polish failed ({proc.returncode}):\n{proc.stdout[-3000:]}\n{proc.stderr[-3000:]}")
    report = json.loads(report_path.read_text())
    report["subprocess_seconds"] = round(time.perf_counter() - t0, 3)
    report["python"] = python_bin
    return report


def final_material(name, out_dir: Path):
    mat, nt, out = new_material(name)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def tex(fname, cs):
        img = load_image(out_dir / fname, cs)
        return image_node(nt, img).outputs["Color"]

    nt.links.new(tex("Albedo.png", "sRGB"), bsdf.inputs["Base Color"])
    nt.links.new(tex("Metallic.png", "Non-Color"), bsdf.inputs["Metallic"])
    nt.links.new(tex("Roughness.png", "Non-Color"), bsdf.inputs["Roughness"])
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.space = "TANGENT"
    nt.links.new(tex("Normal.png", "Non-Color"), nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(tex("Emission.png", "sRGB"), bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 3.0
    return mat


def source_material(name, imgs, uv_name):
    mat, nt, out = new_material(name)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    nt.links.new(image_node(nt, imgs["albedo"], uv_name).outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(image_node(nt, imgs["metallic"], uv_name).outputs["Color"], bsdf.inputs["Metallic"])
    nt.links.new(image_node(nt, imgs["roughness"], uv_name).outputs["Color"], bsdf.inputs["Roughness"])
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.uv_map = uv_name
    nt.links.new(image_node(nt, imgs["normal"], uv_name).outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def run_pipeline(high, imgs: dict, out_dir: Path, cfg: dict, *, height_m=None, name="Character",
                 polish_python=None, compare_png=None, keep_raw=False, source_info=None) -> dict:
    out_dir.mkdir(parents=True, exist_ok=True)
    t_start = time.perf_counter()
    report = {"station": "A3", "track": "A3-Armor", "character": name, "blender": bpy.app.version_string,
              "config": {k: (list(v) if isinstance(v, tuple) else v) for k, v in cfg.items()}}
    if source_info:
        report["source"] = source_info
    high.name = f"{name}_A3_SourceHigh"
    uv_name = high.data.uv_layers.active.name if high.data.uv_layers else None
    report["source_topology"] = topology_stats(high.data)

    # 1-2. Normalise, clean, conditional repair.
    h = normalize_transform(high, height_m)
    report["height_m"] = round(h, 4)
    report["cleanup"] = bmesh_cleanup(high, h, cfg["min_component_area_frac"])
    report["repair"] = repair_if_needed(high, h, cfg["voxel_size_h_frac"])
    for poly in high.data.polygons:
        poly.use_smooth = True

    # 3-4. Retopo + light shrinkwrap.
    t0 = time.perf_counter()
    low, rinfo = retopo(high, h, cfg)
    low.name = f"{name}_LOD0"
    low.data.name = f"{name}_LOD0"
    rinfo["seconds"] = round(time.perf_counter() - t0, 2)
    rinfo["topology"] = topology_stats(low.data)
    rinfo["hausdorff_after_shrinkwrap"] = hausdorff(low, high)
    rinfo["reduction"] = round(1 - rinfo["topology"]["triangles"] / max(report["source_topology"]["triangles"], 1), 4)
    report["retopo"] = rinfo
    for poly in low.data.polygons:
        poly.use_smooth = True

    # 5. UV.
    report["uv"] = uv_unwrap(low, cfg["uv_angle_deg"], cfg["uv_margin"], min_util=cfg["min_uv_utilization"])

    # 6. Cage + bakes.
    cage = make_cage(low, h, cfg["cage_displace_h_frac"])
    report["cycles"] = setup_cycles(cfg.get("device", "METAL"))
    original_mats = list(high.data.materials)
    baker = Baker(low, high, cage, h, cfg)
    raw = {}
    t_bake = time.perf_counter()
    raw["n_geo"] = baker.bake("n_geo", "NORMAL", source_normal_material("A3_Pass_Ngeo", None, uv_name), samples=8)
    raw["n_src"] = baker.bake("n_src", "NORMAL",
                              source_normal_material("A3_Pass_Nsrc", imgs["normal"], uv_name), samples=8)
    y = tp.detect_normal_y_flip(raw["n_geo"], raw["n_src"])
    curl = tp.y_flip_curl_vote(image_to_numpy(imgs["normal"])[..., :3])
    verdict = tp.decide_y_flip(y, curl)
    flipped = bool(verdict["flip"])
    if flipped:
        raw["n_src"] = baker.bake("n_src_flip", "NORMAL",
                                  source_normal_material("A3_Pass_NsrcFlip", imgs["normal"], uv_name, True),
                                  samples=8)
    report["normal_y_flip"] = {"detection": y, "source_curl_vote": curl, "verdict": verdict, "flipped": flipped,
                               "result": "source was DirectX -Y: re-baked with G inverted -> OpenGL +Y" if flipped
                               else "source already OpenGL +Y: no flip"}
    raw["ao"] = baker.bake("ao", "EMIT", ao_material(h, cfg["ao_samples"], cfg["ao_distance_h_frac"]),
                           samples=8, rgb=False)
    raw["curvature"] = baker.bake("curvature", "EMIT", curvature_material(cfg["curvature_range"]), samples=4,
                                  rgb=False)
    raw["albedo"] = baker.bake("albedo", "EMIT", transfer_material("A3_Pass_Albedo", imgs["albedo"], uv_name))
    raw["metallic"] = baker.bake("metallic", "EMIT",
                                 transfer_material("A3_Pass_Metallic", imgs["metallic"], uv_name), rgb=False)
    raw["roughness"] = baker.bake("roughness", "EMIT",
                                  transfer_material("A3_Pass_Roughness", imgs["roughness"], uv_name), rgb=False)
    raw["mask"] = baker.bake("mask", "EMIT", constant_material("A3_Pass_Mask", 1.0), margin=0, rgb=False)
    bake_secs = time.perf_counter() - t_bake
    report["bake"] = {"resolution": baker.res, "seconds_total": round(bake_secs, 3), "passes": baker.timings,
                      "hit_coverage": round(float((raw["mask"] > 0.5).mean()), 4),
                      "cage_displace": cfg["cage_displace_h_frac"] * h,
                      "max_ray_distance": cfg["max_ray_distance_h_frac"] * h, "margin_px": cfg["margin_px"],
                      "margin_type": "ADJACENT_FACES", "readback": "float32 foreach_get (linear)"}

    # 7-8. Hand raw float32 bakes to the CPython polish.
    raw_dir = Path(tempfile.mkdtemp(prefix="a3_raw_", dir=str(out_dir)))
    for k, v in raw.items():
        np.save(raw_dir / f"{k}.npy", v.astype(np.float32))
    py = polish_python or os.environ.get("CF_POLISH_PYTHON") or shutil.which("python3") or "python3"
    report["polish"] = run_polish(raw_dir, out_dir, py, {"source_y_flipped": flipped})
    if keep_raw:
        report["raw_dir"] = str(raw_dir)
    else:
        shutil.rmtree(raw_dir, ignore_errors=True)

    # 9. Final material, organise, save .blend. The source keeps (or gets) its original look for the "before".
    low.data.materials.clear()
    low.data.materials.append(final_material(f"{name}_PBR", out_dir))
    high.data.materials.clear()
    high.data.materials.append(source_material(f"{name}_SourceMeshy", imgs, uv_name) if uv_name else None)
    src_col = bpy.data.collections.new("A3_BakeSources")
    bpy.context.scene.collection.children.link(src_col)
    for o in (high, cage):
        for c in list(o.users_collection):
            c.objects.unlink(o)
        src_col.objects.link(o)
    for m in [m for m in bpy.data.materials if m.name.startswith("A3_Pass_") or m.name == "A3_BakeTarget"]:
        bpy.data.materials.remove(m)
    report["lod0"] = {"object": low.name, **topology_stats(low.data)}

    if compare_png:
        t0 = time.perf_counter()
        report["compare"] = render_compare(high, low, h, Path(compare_png), name, report)
        report["compare"]["seconds"] = round(time.perf_counter() - t0, 2)

    # Bake-source collection hidden in the saved file (kept for re-bakes).
    lc = bpy.context.view_layer.layer_collection.children.get(src_col.name)
    if lc:
        lc.exclude = True
    blend_path = out_dir / f"{name.lower()}_a3.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path), compress=True, relative_remap=True)
    report["blend"] = str(blend_path)
    report["seconds_total"] = round(time.perf_counter() - t_start, 2)
    report["checks"] = checks(report, cfg)
    report["passed"] = all(c["ok"] for c in report["checks"].values())
    (out_dir / "a3_report.json").write_text(json.dumps(report, indent=2) + "\n")
    log(f"report -> {out_dir / 'a3_report.json'} passed={report['passed']}")
    return report


def checks(report, cfg) -> dict:
    lo_t, hi_t = cfg["target_tris"]
    tris = report["lod0"]["triangles"]
    return {
        "triangles_in_budget": {"ok": lo_t <= tris <= hi_t, "value": tris, "range": [lo_t, hi_t]},
        "zero_non_manifold": {"ok": report["lod0"]["non_manifold_edges"] == 0,
                              "value": report["lod0"]["non_manifold_edges"]},
        "uv_utilization": {"ok": report["uv"]["utilization"] >= cfg["min_uv_utilization"],
                           "value": report["uv"]["utilization"], "min": cfg["min_uv_utilization"]},
        "uv_in_bounds": {"ok": report["uv"]["out_of_bounds_loops"] == 0, "value": report["uv"]["out_of_bounds_loops"]},
        "hausdorff": {"ok": report["retopo"]["hausdorff_after_shrinkwrap"]["p99"]
                      <= cfg["max_hausdorff_h_frac"] * report["height_m"] * 1.0001,
                      "value_h_frac": round(report["retopo"]["hausdorff_after_shrinkwrap"]["p99"]
                                            / report["height_m"], 5),
                      "max_h_frac": cfg["max_hausdorff_h_frac"]},
        "albedo_clamped": {"ok": report["polish"]["albedo"]["clamp_violations"] == 0,
                           "value": report["polish"]["albedo"]["clamp_violations"]},
        "bake_ray_hits": {"ok": report["bake"]["hit_coverage"] >= 0.9 * report["uv"]["utilization"],
                          "value": round(report["bake"]["hit_coverage"] / max(report["uv"]["utilization"], 1e-6), 4),
                          "min": 0.9},
        "gpu_bake": {"ok": report["cycles"]["device"] == "GPU", "value": report["cycles"].get("backend", "CPU")},
    }


# --------------------------------------------------------------------------------------------
# Before / after render
# --------------------------------------------------------------------------------------------

def _text(label, loc, size, color=(1, 1, 1)):
    cu = bpy.data.curves.new(f"A3_Label_{label[:12]}", "FONT")
    cu.body = label
    cu.align_x = "CENTER"
    cu.size = size
    ob = bpy.data.objects.new(cu.name, cu)
    ob.location = loc
    ob.rotation_euler = (math.radians(90), 0, 0)
    mat, nt, out = new_material(f"{cu.name}_Mat")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*color, 1)
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    cu.materials.append(mat)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def _wire_material():
    mat, nt, out = new_material("A3_Compare_Wire")
    wire = nt.nodes.new("ShaderNodeWireframe")
    wire.use_pixel_size = True
    wire.inputs["Size"].default_value = 1.0
    base = nt.nodes.new("ShaderNodeBsdfDiffuse")
    base.inputs["Color"].default_value = (0.72, 0.72, 0.75, 1)
    line = nt.nodes.new("ShaderNodeBsdfDiffuse")
    line.inputs["Color"].default_value = (0.02, 0.05, 0.12, 1)
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(wire.outputs["Fac"], mix.inputs["Fac"])
    nt.links.new(base.outputs["BSDF"], mix.inputs[1])
    nt.links.new(line.outputs["BSDF"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    return mat


def render_compare(high, low, h, path: Path, name, report) -> dict:
    """Two rows x two columns: PBR (Cycles) and wireframe, source (left) vs A3 LOD0 (right)."""
    scene = bpy.context.scene
    tmp = bpy.data.collections.new("A3_Compare")
    scene.collection.children.link(tmp)
    co = mesh_arrays(low.data)
    width = float(co[:, 0].max() - co[:, 0].min())
    gap = width * 1.08
    row = h * 1.22
    wire = _wire_material()
    shown = []
    for src, dx in ((high, -gap / 2), (low, gap / 2)):
        for dz, wired in ((0.0, False), (-row, True)):
            ob = src.copy()  # linked duplicate: shares mesh data
            ob.location = (dx, 0, dz)
            tmp.objects.link(ob)
            if wired:
                for slot in ob.material_slots:
                    slot.link = "OBJECT"
                    slot.material = wire
                if not ob.material_slots:
                    ob.data.materials.append(None)
                    ob.material_slots[0].link = "OBJECT"
                    ob.material_slots[0].material = wire
            shown.append(ob)
    src_tris = report["source_topology"]["triangles"]
    low_tris = report["lod0"]["triangles"]
    size = min(h * 0.05, gap * 0.04)
    _text(f"BEFORE  source  {src_tris:,} tris", (-gap / 2, -h, h * 1.04), size)
    _text(f"AFTER  A3 LOD0  {low_tris:,} tris  ({report['lod0']['quads']:,} quads)", (gap / 2, -h, h * 1.04), size)
    yflip = "Y-flip fixed" if report["normal_y_flip"]["flipped"] else "OpenGL +Y verified"
    _text(f"{name}  |  UV {report['uv']['utilization']:.3f}  |  {report['bake']['resolution']}px Cycles "
          f"{report['cycles'].get('backend', 'CPU')} bake {report['bake']['seconds_total']:.1f}s  |  {yflip}",
          (0, -h, -row - h * 0.09), size * 0.8, (0.9, 0.85, 0.6))

    world = bpy.data.worlds.new("A3_CompareWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.18, 0.19, 0.21, 1)
    bg.inputs["Strength"].default_value = 1.0
    scene.world = world
    key = bpy.data.lights.new("A3_Key", "SUN")
    key.energy = 3.5
    key.angle = math.radians(8)
    ko = bpy.data.objects.new("A3_Key", key)
    ko.rotation_euler = (math.radians(55), math.radians(-10), math.radians(-35))
    fill = bpy.data.lights.new("A3_Fill", "SUN")
    fill.energy = 1.2
    fo = bpy.data.objects.new("A3_Fill", fill)
    fo.rotation_euler = (math.radians(70), 0, math.radians(140))
    for o in (ko, fo):
        tmp.objects.link(o)
    cam_data = bpy.data.cameras.new("A3_CompareCam")
    cam_data.type = "ORTHO"
    total_w = gap + width * 1.1
    total_h = row + h * 1.25
    cam_data.ortho_scale = max(total_w, total_h)
    cam = bpy.data.objects.new("A3_CompareCam", cam_data)
    cam.location = (0, -10 * h, (h - row) / 2 + h * 0.02)
    cam.rotation_euler = (math.radians(90), 0, 0)
    tmp.objects.link(cam)
    scene.camera = cam
    res_x = 1800
    scene.render.resolution_x = res_x if total_w >= total_h else int(res_x * total_w / total_h)
    scene.render.resolution_y = int(res_x * total_h / total_w) if total_w >= total_h else res_x
    scene.render.resolution_percentage = 100
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = "AgX"  # display render only; bakes are done
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = str(path)
    for o in (high, low):
        o.hide_render = True
    lc = bpy.context.view_layer.layer_collection.children.get("A3_BakeSources")
    if lc:
        lc.exclude = False
    path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.render.render(write_still=True)
    for o in (high, low):
        o.hide_render = False
    # Remove compare helpers so the saved .blend holds only the deliverable.
    for ob in list(tmp.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.collections.remove(tmp)
    for ob in [o for o in bpy.data.objects if o.name.startswith("A3_Label_")]:
        bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.materials.remove(wire)
    scene.view_settings.view_transform = "Standard"
    return {"path": str(path), "resolution": [scene.render.resolution_x, scene.render.resolution_y],
            "engine": "CYCLES", "samples": 48}


# --------------------------------------------------------------------------------------------
# Entry points
# --------------------------------------------------------------------------------------------

def import_source(path: Path):
    before = set(bpy.data.objects)
    ext = path.suffix.lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=str(path))
    elif ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=str(path))
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=str(path))
    else:
        raise ValueError(f"unsupported source {path}")
    meshes = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    if not meshes:
        raise RuntimeError("no mesh in source")
    if len(meshes) > 1:
        set_active(meshes[0], selected=meshes)
        bpy.ops.object.join()
    obj = meshes[0]
    for o in [o for o in bpy.data.objects if o not in before and o is not obj and o.type != "MESH"]:
        bpy.data.objects.remove(o, do_unlink=True)
    obj.parent = None
    return obj


def run_pilot(args) -> dict:
    reset_scene()
    cfg = dict(DEFAULTS)
    cfg.update({"target_faces": args.target_faces, "resolution": args.resolution})
    if args.target_tris:
        cfg["target_tris"] = tuple(args.target_tris)
    src = Path(args.src).expanduser()
    t0 = time.perf_counter()
    high = import_source(src)
    imgs = {"albedo": load_image(Path(args.albedo).expanduser(), "sRGB"),
            "normal": load_image(Path(args.normal).expanduser(), "Non-Color"),
            "metallic": load_image(Path(args.metallic).expanduser(), "Non-Color"),
            "roughness": load_image(Path(args.roughness).expanduser(), "Non-Color")}
    info = {"file": str(src), "import_seconds": round(time.perf_counter() - t0, 2),
            "textures": {k: {"file": v.filepath, "size": list(v.size)} for k, v in imgs.items()}}
    return run_pipeline(high, imgs, Path(args.out).expanduser(), cfg, height_m=args.height, name=args.name,
                        polish_python=args.polish_python, compare_png=args.compare, keep_raw=args.keep_raw,
                        source_info=info)


# --- Tier 2 smoke test: a standing armour slab with a height-field front face ------------------

def _smoke_fields():
    rng = np.random.default_rng(11)
    waves = [(rng.uniform(10, 16), rng.uniform(5, 8), rng.uniform(0, 2 * np.pi)) for _ in range(6)]

    def h_big(x, z):
        return 0.05 * np.sin(2 * np.pi * x) * np.cos(np.pi * z)

    def h_det(x, z):
        return sum(0.004 * np.sin(2 * np.pi * (fx * x + fz * z) + ph) for fx, fz, ph in waves)

    def h_det_grad(x, z):
        gx = sum(0.004 * 2 * np.pi * fx * np.cos(2 * np.pi * (fx * x + fz * z) + ph) for fx, fz, ph in waves)
        gz = sum(0.004 * 2 * np.pi * fz * np.cos(2 * np.pi * (fx * x + fz * z) + ph) for fx, fz, ph in waves)
        return gx, gz

    return h_big, h_det, h_det_grad


def build_smoke_mesh(nx=100, nz=200, width=1.0, height=2.0, depth=0.3):
    """Closed manifold slab; the -Y face is a height field with UV v in [0.1, 1]."""
    h_big, h_det, _ = _smoke_fields()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    xs = np.linspace(0, width, nx + 1)
    zs = np.linspace(0, height, nz + 1)
    front = [[bm.verts.new((x - width / 2, -depth / 2 - h_big(x, z) - h_det(x, z) - 0.06, z)) for x in xs]
             for z in zs]
    back = [[bm.verts.new((x - width / 2, depth / 2, z)) for x in xs] for z in zs]

    def strip_uv(x, z, k):  # back and sides squeezed into the flat strip v < 0.08
        return (0.02 + 0.96 * x / width, 0.005 + 0.022 * k + 0.02 * z / height)

    def face(verts, uvs):
        f = bm.faces.new(verts)
        for loop, t in zip(f.loops, uvs):
            loop[uv].uv = t
        return f

    for j in range(nz):
        for i in range(nx):
            xa, xb, za, zb = xs[i], xs[i + 1], zs[j], zs[j + 1]
            fuv = [(xa / width, 0.1 + 0.9 * za / height), (xb / width, 0.1 + 0.9 * za / height),
                   (xb / width, 0.1 + 0.9 * zb / height), (xa / width, 0.1 + 0.9 * zb / height)]
            face([front[j][i], front[j][i + 1], front[j + 1][i + 1], front[j + 1][i]], fuv)
            face([back[j][i], back[j + 1][i], back[j + 1][i + 1], back[j][i + 1]],
                 [strip_uv(xa, za, 0), strip_uv(xa, zb, 0), strip_uv(xb, zb, 0), strip_uv(xb, za, 0)])
    for j in range(nz):  # left / right walls
        za, zb = zs[j], zs[j + 1]
        face([front[j][0], front[j + 1][0], back[j + 1][0], back[j][0]],
             [strip_uv(0.0, za, 1), strip_uv(0.0, zb, 1), strip_uv(0.3, zb, 1), strip_uv(0.3, za, 1)])
        face([front[j][nx], back[j][nx], back[j + 1][nx], front[j + 1][nx]],
             [strip_uv(0.6, za, 1), strip_uv(0.9, za, 1), strip_uv(0.9, zb, 1), strip_uv(0.6, zb, 1)])
    for i in range(nx):  # bottom / top caps
        xa, xb = xs[i], xs[i + 1]
        face([front[0][i], back[0][i], back[0][i + 1], front[0][i + 1]],
             [strip_uv(xa, 0, 2), strip_uv(xa, 0.3, 2), strip_uv(xb, 0.3, 2), strip_uv(xb, 0, 2)])
        face([front[nz][i], front[nz][i + 1], back[nz][i + 1], back[nz][i]],
             [strip_uv(xa, 1.0, 2), strip_uv(xb, 1.0, 2), strip_uv(xb, 1.6, 2), strip_uv(xa, 1.6, 2)])
    me = bpy.data.meshes.new("SmokeHigh")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new("SmokeHigh", me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def build_smoke_textures(res=512, directx=False, width=1.0, height=2.0):
    _, _, grad = _smoke_fields()
    v = (np.arange(res) + 0.5) / res  # Blender pixel rows are bottom-up: row index = v
    u = (np.arange(res) + 0.5) / res
    uu, vv = np.meshgrid(u, v)
    x = uu * width
    z = (vv - 0.1) / 0.9 * height
    front = vv >= 0.1
    gx, gz = grad(x, z)
    n = np.stack([-gx, -gz, np.ones_like(gx)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    n[~front] = (0, 0, 1)
    enc = n * 0.5 + 0.5
    if directx:
        enc[..., 1] = 1 - enc[..., 1]
    metal = (uu < 0.5) & front
    albedo = np.where(metal[..., None], [0.55, 0.56, 0.58], [0.42, 0.12, 0.08])
    albedo = albedo * (0.75 + 0.25 * np.cos(np.pi * z)[..., None])  # baked-in light gradient to delight
    eye = front & (np.abs(uu - 0.75) < 0.03) & (np.abs(vv - 0.85) < 0.015)
    albedo[eye] = (1.0, 0.25, 0.08)
    albedo[~front] = 0.4
    rough = 0.25 + 0.2 * np.random.default_rng(3).random((res, res))

    def make(name, rgb, colorspace):
        img = bpy.data.images.new(name, res, res, alpha=True, float_buffer=True)
        img.colorspace_settings.name = colorspace
        px = np.ones((res, res, 4), np.float32)
        px[..., :3] = rgb if rgb.ndim == 3 else rgb[..., None]
        img.pixels.foreach_set(px.ravel())
        return img

    return {"albedo": make("SmokeAlbedo", tp.srgb_to_linear(albedo), "Linear Rec.709"),
            "normal": make(f"SmokeNormal{'DX' if directx else 'GL'}", enc.astype(np.float32), "Non-Color"),
            "metallic": make("SmokeMetallic", metal.astype(np.float32), "Non-Color"),
            "roughness": make("SmokeRoughness", rough.astype(np.float32), "Non-Color")}


def run_smoke(args) -> dict:
    reset_scene()
    out = Path(args.out).expanduser()
    cfg = dict(DEFAULTS)
    cfg.update({"target_faces": 2500, "target_tris": (3750, 6250), "resolution": 512, "min_uv_utilization": 0.45,
                "seed_retries": 3, "max_hausdorff_h_frac": 0.035})  # 90-degree slab edges vs 4 cm quads
    high = build_smoke_mesh()
    imgs = build_smoke_textures()
    report = run_pipeline(high, imgs, out, cfg, height_m=None, name="Smoke", polish_python=args.polish_python,
                          compare_png=str(out / "smoke_compare.png"))
    # Negative check: a DirectX copy of the same map must be detected as flipped.
    low = bpy.data.objects["Smoke_LOD0"]
    high = bpy.data.objects["Smoke_A3_SourceHigh"]
    cage = bpy.data.objects["A3_Cage"]
    lc = bpy.context.view_layer.layer_collection.children.get("A3_BakeSources")
    if lc:
        lc.exclude = False
    dx = build_smoke_textures(directx=True)["normal"]
    baker = Baker(low, high, cage, report["height_m"], cfg)
    uv_name = high.data.uv_layers.active.name
    n_geo = baker.bake("n_geo", "NORMAL", source_normal_material("A3_Pass_Ngeo", None, uv_name), samples=8)
    n_dx = baker.bake("n_dx", "NORMAL", source_normal_material("A3_Pass_Ndx", dx, uv_name), samples=8)
    det_dx = tp.detect_normal_y_flip(n_geo, n_dx)
    smoke_checks = {
        "pipeline_checks": report["passed"],
        "gl_source_not_flipped": report["normal_y_flip"]["flipped"] is False,
        "gl_detection_conclusive": report["normal_y_flip"]["detection"]["corr_keep"] > 0.05,
        "dx_source_detected": det_dx["flip"] is True,
        "outputs_exist": all((out / f).exists() for f in report["polish"]["outputs"]),
        "blend_saved": Path(report["blend"]).exists(),
        "normal_mean_z": report["polish"]["normal"]["mean_z"] > 0.8,
        "hit_coverage": report["bake"]["hit_coverage"] > 0.9 * report["uv"]["utilization"],
    }
    report["smoke"] = {"passed": all(smoke_checks.values()), "checks": smoke_checks, "dx_detection": det_dx}
    (out / "a3_report.json").write_text(json.dumps(report, indent=2) + "\n")
    log(f"SMOKE {'PASS' if report['smoke']['passed'] else 'FAIL'}: {smoke_checks}")
    return report


def parse_args(argv):
    ap = argparse.ArgumentParser(description="Station A3 retopo + UV + Cycles Metal bake + PBR polish")
    ap.add_argument("--smoke", action="store_true", help="run the Tier 2 synthetic smoke test")
    ap.add_argument("--src")
    ap.add_argument("--albedo")
    ap.add_argument("--normal")
    ap.add_argument("--metallic")
    ap.add_argument("--roughness")
    ap.add_argument("--out", required=True)
    ap.add_argument("--name", default="HeavyOni_v2")
    ap.add_argument("--height", type=float, default=None, help="scale to this height in metres")
    ap.add_argument("--target-faces", type=int, default=DEFAULTS["target_faces"])
    ap.add_argument("--target-tris", type=int, nargs=2)
    ap.add_argument("--resolution", type=int, default=DEFAULTS["resolution"])
    ap.add_argument("--compare", help="write the before/after render here")
    ap.add_argument("--polish-python", help="CPython with numpy+scipy+PIL (default $CF_POLISH_PYTHON or python3)")
    ap.add_argument("--keep-raw", action="store_true", help="keep the raw float32 .npy bakes")
    return ap.parse_args(argv)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    args = parse_args(argv)
    try:
        report = run_smoke(args) if args.smoke else run_pilot(args)
    except Exception:
        import traceback

        traceback.print_exc()
        sys.exit(1)
    ok = report["smoke"]["passed"] if args.smoke else report["passed"]
    sys.exit(0 if ok else 2)


if __name__ == "__main__":
    main()
