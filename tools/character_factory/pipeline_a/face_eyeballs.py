"""Layer 2 facial realism: independent 3D eyeballs, eyelid socket recess, and wet-cornea textures.

Pure-Python texture generation & 3D eye-socket detection run without Blender;
``install_eyeballs_in_blender`` runs inside headless Blender 5.2 LTS to recess the eyelid opening,
seat left/right UV-mapped eyeball meshes parented rigidly to the ``Head`` bone, and update
``Blink_L``/``Blink_R`` shape keys so eyelids close cleanly over the 3D eyeballs.
"""
from __future__ import annotations

import math
from pathlib import Path
from typing import Dict, Tuple

import numpy as np


def _smoothstep(x: np.ndarray, e0: float, e1: float) -> np.ndarray:
    t = np.clip((x - e0) / max(e1 - e0, 1e-6), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def generate_eyeball_textures(
    out_dir: str | Path,
    iris_rgb: Tuple[float, float, float] = (0.36, 0.43, 0.37),
    *,
    size: int = 1024,
    bloodshot: float = 0.35,
    sclera_scale: float = 1.0,
    seed: int = 11,
) -> Dict[str, Path]:
    """Generate front-polar UV eyeball Albedo, Normal, and high-gloss MetallicGlossMap."""
    from PIL import Image
    from scipy import ndimage

    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(seed)

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = (xx / (size - 1)) * 2.0 - 1.0
    v = (yy / (size - 1)) * 2.0 - 1.0
    r = np.sqrt(u * u + v * v)
    ang = np.arctan2(v, u)  # -pi..pi

    # Radial iris fiber noise (angular streaks)
    ang_bins = 256
    ang_idx = np.clip(((ang + math.pi) / (2.0 * math.pi) * ang_bins).astype(np.int32) % ang_bins, 0, ang_bins - 1)
    fiber_1d = ndimage.gaussian_filter1d(rng.standard_normal(ang_bins).astype(np.float32), sigma=1.1, mode="wrap")
    fiber_fine = ndimage.gaussian_filter1d(rng.standard_normal(ang_bins).astype(np.float32), sigma=0.45, mode="wrap")
    fibers = 0.65 * fiber_1d[ang_idx] + 0.35 * fiber_fine[ang_idx]
    fibers = fibers / max(float(fibers.std()), 1e-6)

    # Sclera base: realistic slightly muted off-white darkening toward periphery + subtle pink/red veins
    sclera = np.zeros((size, size, 3), dtype=np.float32)
    sclera[:, :, 0] = (0.76 - 0.16 * _smoothstep(r, 0.36, 0.95)) * sclera_scale
    sclera[:, :, 1] = (0.72 - 0.24 * _smoothstep(r, 0.34, 0.92)) * sclera_scale
    sclera[:, :, 2] = (0.68 - 0.26 * _smoothstep(r, 0.34, 0.92)) * sclera_scale

    # Fine branching bloodshot capillaries in peripheral sclera
    vein_noise = ndimage.gaussian_filter(rng.standard_normal((size // 2, size // 2)).astype(np.float32), sigma=2.2)
    vein_up = np.asarray(
        Image.fromarray(vein_noise, mode="F").resize((size, size), resample=Image.Resampling.BICUBIC),
        dtype=np.float32,
    )
    veins = np.exp(-((np.abs(vein_up) / 0.055) ** 2)) * _smoothstep(r, 0.32, 0.62) * bloodshot
    sclera[:, :, 0] = np.clip(sclera[:, :, 0] - 0.05 * veins + 0.08 * veins, 0.0, 1.0)
    sclera[:, :, 1] = np.clip(sclera[:, :, 1] - 0.32 * veins, 0.0, 1.0)
    sclera[:, :, 2] = np.clip(sclera[:, :, 2] - 0.30 * veins, 0.0, 1.0)

    # Iris disk (anatomical human iris ~11.8 mm on 24 mm eyeball -> r ≈ 0.46 in polar projection)
    iris_col = np.array(iris_rgb, dtype=np.float32)[None, None, :]
    iris_tex = iris_col * (1.0 + 0.18 * fibers[:, :, None])
    # Warm golden-brown collarette near pupil
    collarette = np.exp(-(((r - 0.23) / 0.055) ** 2))[:, :, None]
    iris_tex = iris_tex * (1.0 - 0.28 * collarette) + np.array([0.40, 0.33, 0.22], dtype=np.float32)[None, None, :] * (0.28 * collarette)
    # Dark limbal ring at outer iris boundary
    limbal = np.exp(-(((r - 0.44) / 0.035) ** 2))[:, :, None]
    iris_tex = iris_tex * (1.0 - 0.65 * limbal)

    in_iris = 1.0 - _smoothstep(r, 0.44, 0.475)
    rgb = sclera * (1.0 - in_iris[:, :, None]) + np.clip(iris_tex, 0.0, 1.0) * in_iris[:, :, None]

    # Deep black pupil (r < 0.175)
    in_pupil = 1.0 - _smoothstep(r, 0.160, 0.185)
    rgb = rgb * (1.0 - in_pupil[:, :, None]) + 0.015 * in_pupil[:, :, None]

    # Upper-eyelid ambient shadow gradient on top of sclera/iris for haunted recessed realism
    upper_ao = 1.0 - 0.38 * _smoothstep(v, 0.04, 0.50)
    rgb = rgb * upper_ao[:, :, None]

    # Subtle ambient darkening near far back of sphere (r > 0.75)
    back_ao = 1.0 - 0.35 * _smoothstep(r, 0.65, 1.0)
    rgb = np.clip(rgb * back_ao[:, :, None], 0.0, 1.0)

    alb_path = out / "Eye_Albedo.png"
    Image.fromarray(np.clip(np.rint(rgb * 255.0), 0, 255).astype(np.uint8), mode="RGB").save(alb_path)

    # Gentle normal map (flat cornea + very subtle iris fiber relief)
    h_eye = 0.06 * fibers * in_iris * (1.0 - in_pupil)
    gy, gx = np.gradient(h_eye)
    nrm = np.stack([-gx * 1.5, gy * 1.5, np.ones_like(gx)], axis=2)
    nrm /= np.maximum(np.linalg.norm(nrm, axis=2, keepdims=True), 1e-6)
    nrm_path = out / "Eye_Normal.png"
    Image.fromarray(np.clip(np.rint((nrm * 0.5 + 0.5) * 255.0), 0, 255).astype(np.uint8), mode="RGB").save(nrm_path)

    # High-gloss wet cornea MetallicGlossMap (RGB=0, Alpha=0.95 Smoothness)
    mg = np.zeros((size, size, 4), dtype=np.uint8)
    mg[:, :, 3] = 242  # 0.95 smoothness
    mg_path = out / "Eye_MetallicGlossMap.png"
    Image.fromarray(mg, mode="RGBA").save(mg_path)

    return {"albedo": alb_path, "normal": nrm_path, "metallic_gloss": mg_path}


def detect_3d_pupil_centers(
    pos_w: np.ndarray,
    nrm_w: np.ndarray,
    uv_mask: np.ndarray,
    albedo_rgb: np.ndarray,
    height_m: float,
    *,
    z_min_frac: float = 0.890,
    z_max_frac: float = 0.942,
) -> Dict[str, Tuple[float, float, float]]:
    """Detect left and right 3D pupil surface coordinates from HeadHands pos_world + HD Albedo."""
    rgb = np.asarray(albedo_rgb, dtype=np.float32)
    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    H = float(height_m)
    out: Dict[str, Tuple[float, float, float]] = {}
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        m = (
            uv_mask
            & (sgn * pos_w[:, :, 0] >= 0.012 * H)
            & (sgn * pos_w[:, :, 0] <= 0.036 * H)
            & (pos_w[:, :, 2] >= z_min_frac * H)
            & (pos_w[:, :, 2] <= z_max_frac * H)
            & (nrm_w[:, :, 1] < -0.55)
        )
        ys, xs = np.where(m)
        if len(ys) < 10:
            raise RuntimeError(f"Could not find eye socket pixels for side {side}")
        dark = lum[ys, xs] <= np.percentile(lum[ys, xs], 5.0)
        c = np.median(pos_w[ys[dark], xs[dark]], axis=0)
        out[side] = (float(c[0]), float(c[1]), float(c[2]))

    # Symmetrize Z and Y slightly while preserving each eye's exact socket X/Y depth
    z_avg = 0.5 * (out["L"][2] + out["R"][2])
    out["L"] = (out["L"][0], out["L"][1], z_avg)
    out["R"] = (out["R"][0], out["R"][1], z_avg)
    return out


def install_eyeballs_in_blender(
    mesh_obj,
    arm_obj,
    pupil_centers: Dict[str, Tuple[float, float, float]],
    height_m: float,
    eye_tex_paths: Dict[str, Path],
    mat_name: str,
    *,
    r_eye_frac: float = 0.0068,
    depth_mult: float = 1.18,
) -> Tuple[object, object, Dict[str, object]]:
    """Recess eyelid openings on ``mesh_obj``, create ``Eye_L`` / ``Eye_R`` parented to ``Head``,
    and update ``Blink_L``/``Blink_R`` shape keys so eyelids close cleanly over the 3D spheres.
    """
    import bpy
    import bmesh
    from mathutils import Vector

    H = float(height_m)
    r_eye = float(r_eye_frac) * H
    # Seat sphere center deeply behind the eyelid rim so upper/lower lids wrap naturally over the cornea
    eye_centers: Dict[str, Vector] = {}
    for side in ("L", "R"):
        px, py, pz = pupil_centers[side]
        eye_centers[side] = Vector((px, py + float(depth_mult) * r_eye, pz - 0.05 * r_eye))

    # 1. Locally subdivide only the eye-socket polygons (1 cut) so almond recess & Blink lids are butter-smooth
    me = mesh_obj.data
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.mode_set(mode="EDIT")
    bm_sub = bmesh.from_edit_mesh(me)
    sub_edges = set()
    for f in bm_sub.faces:
        fc = f.calc_center_median()
        for side in ("L", "R"):
            px, py, pz = pupil_centers[side]
            if (
                abs(fc.x - px) < 1.55 * r_eye
                and abs(fc.z - pz) < 1.05 * r_eye
                and fc.y < py + 1.0 * r_eye
            ):
                for e in f.edges:
                    sub_edges.add(e)
    if sub_edges:
        bmesh.ops.subdivide_edges(bm_sub, edges=list(sub_edges), cuts=1, use_grid_fill=True)
        bmesh.update_edit_mesh(me)
    bpy.ops.object.mode_set(mode="OBJECT")

    # 2. Sculpt smooth almond-shaped eye-socket recess on mesh_obj (Basis + all shape keys)
    n = len(me.vertices)
    if me.shape_keys and "Basis" in me.shape_keys.key_blocks:
        basis_kb = me.shape_keys.key_blocks["Basis"]
        co = np.empty(n * 3, dtype=np.float32)
        basis_kb.data.foreach_get("co", co)
        co = co.reshape(-1, 3)
    else:
        basis_kb = None
        co = np.empty(n * 3, dtype=np.float32)
        me.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)

    recess_dy = np.zeros(n, dtype=np.float32)
    hood_dy = np.zeros(n, dtype=np.float32)
    for side in ("L", "R"):
        px, py, pz = pupil_centers[side]
        # Almond opening: wider horizontally than vertically so upper/lower eyelids wrap tightly over sphere
        rx = 0.92 * r_eye
        rz = 0.38 * r_eye
        d_almond = np.sqrt(((co[:, 0] - px) / rx) ** 2 + ((co[:, 2] - (pz - 0.04 * r_eye)) / rz) ** 2)
        front_side = (co[:, 1] < py + 0.9 * r_eye) & (co[:, 1] > py - 1.2 * r_eye)
        # Push vertices inside almond opening backward (+Y) so old flat painted eye sits behind 3D sphere
        w_rec = np.where(front_side, 1.0 - _smoothstep(d_almond, 0.35, 0.98), 0.0)
        recess_dy = np.maximum(recess_dy, w_rec * (0.95 * r_eye))
        # Subtle forward (-Y) upper eyelid hood overhang so upper lid frames top 20% of iris
        d_hood = np.sqrt(((co[:, 0] - px) / (1.15 * r_eye)) ** 2 + ((co[:, 2] - (pz + 0.42 * r_eye)) / (0.34 * r_eye)) ** 2)
        w_hood = np.where(front_side, 1.0 - _smoothstep(d_hood, 0.25, 1.0), 0.0)
        hood_dy = np.maximum(hood_dy, w_hood * (0.18 * r_eye))

    net_dy = recess_dy - hood_dy
    recessed_verts = int((recess_dy > 1e-4).sum())
    co[:, 1] += net_dy
    if basis_kb is not None:
        basis_kb.data.foreach_set("co", co.ravel())
        # Propagate recess to all shape keys, and refine Blink_L/R so upper lid closes cleanly in front of sphere
        for kb in me.shape_keys.key_blocks:
            if kb.name == "Basis":
                continue
            kco = np.empty(n * 3, dtype=np.float32)
            kb.data.foreach_get("co", kco)
            kco = kco.reshape(-1, 3)
            kco[:, 1] += net_dy
            if kb.name in ("Blink_L", "Blink_R"):
                s = "L" if kb.name.endswith("_L") else "R"
                px, py, pz = pupil_centers[s]
                ec = np.array([eye_centers[s].x, eye_centers[s].y, eye_centers[s].z], dtype=np.float32)

                # Start from Basis with recess temporarily lifted forward so eyelid skin wraps cleanly over cornea
                co_unrec = co.copy()
                co_unrec[:, 1] -= recess_dy
                kco = co.copy()
                rel = co_unrec - ec[None, :]
                front_eye = (co[:, 1] < ec[1] + 0.15 * r_eye) & (np.abs(co[:, 0] - px) < 1.55 * r_eye)

                # 1. Upper eyelid: rotate smoothly DOWNWARD (-Z) around eyeball center (spherical wrap!)
                # Since front is -Y, positive angle around +X maps (-Y) -> (-Z) via rz' = ry*sin(a) + rz*cos(a)
                ux = np.abs(co[:, 0] - px) / (1.35 * r_eye)
                uz_top = (co[:, 2] - (ec[2] - 0.12 * r_eye)) / (1.05 * r_eye)
                w_x = 1.0 - _smoothstep(ux, 0.45, 1.05)
                w_up = w_x * _smoothstep(uz_top, -0.05, 0.22) * (1.0 - _smoothstep(uz_top, 0.55, 1.15))
                w_up = np.where(front_eye, w_up, 0.0)

                ang_up = w_up * math.radians(50.0)
                ca, sa = np.cos(ang_up), np.sin(ang_up)
                ry_new = rel[:, 1] * ca - rel[:, 2] * sa
                rz_new = rel[:, 1] * sa + rel[:, 2] * ca

                # 2. Lower eyelid: gentle UPWARD (+Z) meet (~14 deg) so closed seam sits naturally at lower-middle eye
                uz_bot = ((ec[2] - 0.12 * r_eye) - co[:, 2]) / (0.65 * r_eye)
                w_lo = w_x * _smoothstep(uz_bot, -0.05, 0.20) * (1.0 - _smoothstep(uz_bot, 0.45, 1.05))
                w_lo = np.where(front_eye, w_lo, 0.0)
                ang_lo = -w_lo * math.radians(16.0)
                cb, sb = np.cos(ang_lo), np.sin(ang_lo)
                ry_lo = rel[:, 1] * cb - rel[:, 2] * sb
                rz_lo = rel[:, 1] * sb + rel[:, 2] * cb

                # Blend only where w_up or w_lo is active (so non-eye vertices stay at Basis `co`)
                w_any = np.maximum(w_up, w_lo)
                use_up = w_up >= w_lo
                target_y = ec[1] + np.where(use_up, ry_new, ry_lo)
                target_z = ec[2] + np.where(use_up, rz_new, rz_lo)
                kco[:, 1] = np.where(w_any > 1e-4, target_y, co[:, 1])
                kco[:, 2] = np.where(w_any > 1e-4, target_z, co[:, 2])

                # 3. Radial spherical clearance: any moved eyelid vertex must stay >= 1.06 * r_eye outside eyeball!
                moved = (w_up > 0.02) | (w_lo > 0.02)
                if np.any(moved):
                    v_rel = kco[moved] - ec[None, :]
                    v_dist = np.linalg.norm(v_rel, axis=1, keepdims=True)
                    min_r = 1.06 * r_eye
                    need_push = (v_dist[:, 0] < min_r) & (v_rel[:, 1] < 0.0)
                    if np.any(need_push):
                        idx_m = np.where(moved)[0][need_push]
                        push_dir = v_rel[need_push] / np.maximum(v_dist[need_push], 1e-6)
                        # Blend smoothly by eyelid weight so boundary never steps
                        w_push = np.clip(np.maximum(w_up[idx_m], w_lo[idx_m]) * 2.5, 0.0, 1.0)[:, None]
                        target_pos = ec[None, :] + push_dir * min_r
                        kco[idx_m] = kco[idx_m] * (1.0 - w_push) + target_pos * w_push

                    # 4. 3-pass Laplacian smoothing on the blink delta vector for butter-smooth eyelid curvature
                    edges_arr = np.empty(len(me.edges) * 2, dtype=np.int64)
                    me.edges.foreach_get("vertices", edges_arr)
                    edges_2 = edges_arr.reshape(-1, 2)
                    delta = kco - co
                    active = (np.linalg.norm(delta, axis=1) > 1e-5)
                    for _ in range(3):
                        acc = np.zeros_like(delta)
                        cnt = np.zeros(n, dtype=np.float32)
                        u0, v0 = edges_2[:, 0], edges_2[:, 1]
                        np.add.at(acc, u0, delta[v0])
                        np.add.at(cnt, u0, 1.0)
                        np.add.at(acc, v0, delta[u0])
                        np.add.at(cnt, v0, 1.0)
                        avg = acc / np.maximum(cnt[:, None], 1.0)
                        delta[active] = 0.55 * delta[active] + 0.45 * avg[active]
                    kco = co + delta
                    # Re-enforce minimal radial clearance after smoothing so cornea never pokes through
                    v_rel2 = kco[moved] - ec[None, :]
                    v_dist2 = np.linalg.norm(v_rel2, axis=1, keepdims=True)
                    poke = (v_dist2[:, 0] < 1.04 * r_eye) & (v_rel2[:, 1] < 0.0)
                    if np.any(poke):
                        idx_p = np.where(moved)[0][poke]
                        kco[idx_p] = ec[None, :] + (v_rel2[poke] / np.maximum(v_dist2[poke], 1e-6)) * (1.04 * r_eye)
            kb.data.foreach_set("co", kco.ravel())
    else:
        me.vertices.foreach_set("co", co.ravel())
    me.update()

    # 2. Build shared high-gloss wet Eyeball material
    mat = bpy.data.materials.get(mat_name) or bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out_n = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])

    im_alb = bpy.data.images.load(str(eye_tex_paths["albedo"]), check_existing=False)
    im_alb.colorspace_settings.name = "sRGB"
    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.image = im_alb
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    im_nrm = bpy.data.images.load(str(eye_tex_paths["normal"]), check_existing=False)
    im_nrm.colorspace_settings.name = "Non-Color"
    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.image = im_nrm
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nm.inputs["Strength"].default_value = 0.5
    nt.links.new(t_nrm.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.05
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = 1.0
        bsdf.inputs["Coat Roughness"].default_value = 0.02

    # 3. Create UV-mapped Eye_L and Eye_R spheres with front-polar UVs centered on -Y
    created = {}
    for side in ("L", "R"):
        ename = f"Eye_{side}"
        old = bpy.data.objects.get(ename)
        if old is not None:
            bpy.data.objects.remove(old, do_unlink=True)

        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=18, radius=r_eye)
        uv_layer = bm.loops.layers.uv.new("UVMap")
        for f in bm.faces:
            f.smooth = True
            for loop in f.loops:
                vco = loop.vert.co
                # Front is -Y; map (x, z) polar projection so cornea (-Y pole) sits at UV (0.5, 0.5)
                if vco.y <= 0.0:
                    ux = 0.5 + 0.5 * (vco.x / max(r_eye, 1e-6))
                    uy = 0.5 + 0.5 * (vco.z / max(r_eye, 1e-6))
                else:
                    # Back hemisphere maps to outer rim (sclera back)
                    ang = math.atan2(vco.z, vco.x)
                    ux = 0.5 + 0.49 * math.cos(ang)
                    uy = 0.5 + 0.49 * math.sin(ang)
                loop[uv_layer].uv = (ux, uy)

        eme = bpy.data.meshes.new(f"{ename}_Mesh")
        bm.to_mesh(eme)
        bm.free()
        eme.materials.append(mat)

        eobj = bpy.data.objects.new(ename, eme)
        bpy.context.scene.collection.objects.link(eobj)
        eobj.location = eye_centers[side]
        eobj.rotation_mode = "XYZ"
        eobj.rotation_euler = (0.0, 0.0, 0.0)

        # Parent rigidly to Head bone so eyes follow all Mixamo animations while remaining rotatable for LookAt
        if arm_obj is not None and "Head" in arm_obj.data.bones:
            head_bone = arm_obj.data.bones["Head"]
            eobj.parent = arm_obj
            eobj.parent_type = "BONE"
            eobj.parent_bone = "Head"
            # Preserve exact world position AND world orientation (so -Y iris faces forward -Y in world space!)
            bone_tail_w = arm_obj.matrix_world @ head_bone.tail_local
            bone_rot_inv = (arm_obj.matrix_world.to_3x3() @ head_bone.matrix_local.to_3x3()).inverted()
            eobj.location = bone_rot_inv @ (eye_centers[side] - bone_tail_w)
            eobj.rotation_euler = bone_rot_inv.to_euler("XYZ")
            eobj.matrix_parent_inverse.identity()

        created[side] = eobj

    info = {
        "r_eye_m": round(r_eye, 5),
        "recessed_verts": recessed_verts,
        "eye_L_center": [round(c, 4) for c in eye_centers["L"]],
        "eye_R_center": [round(c, 4) for c in eye_centers["R"]],
    }
    return created["L"], created["R"], info
