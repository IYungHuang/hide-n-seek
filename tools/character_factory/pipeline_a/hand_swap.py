"""Canonical 5-finger unified pure-quad hand builder and wrist-graft adapter (v2).

Builds a single connected, watertight, 100% pure-quad 5-finger hand mesh (palm +
knuckle webbing + 4 fingers + opposable thumb) with clean non-overlapping
dorsal/palmar UVs, and grafts it onto character meshes using planar wrist
bisection and Catmull-Clark subdivision.
"""

from __future__ import annotations

import math
from typing import Any, Dict, List, Sequence, Tuple

import numpy as np


def _make_palm_ring(
    x: float,
    half_w: float,
    half_t: float,
    arch_z: float = 0.0,
    y_shift: float = 0.0,
) -> List[Tuple[float, float, float]]:
    """Return 10-vertex perimeter ring in CCW order (+X view): bot[0..4], top[4..0]."""
    ys = np.linspace(-half_w, half_w, 5) + y_shift
    bot: List[Tuple[float, float, float]] = []
    top: List[Tuple[float, float, float]] = []
    for i, y in enumerate(ys):
        u = (i - 2.0) / 2.0  # [-1 .. +1]
        t_scale = 1.0 - 0.16 * (u * u)
        z_arch = arch_z * (1.0 - 0.75 * (u * u))
        bot.append((x, float(y), float(-half_t * t_scale + z_arch * 0.3)))
        top.append((x, float(y), float(+half_t * t_scale + z_arch)))
    return bot + list(reversed(top))


def _extrude_quad_chain(
    verts: List[Tuple[float, float, float]],
    faces: List[Tuple[int, int, int, int]],
    base_quad: Tuple[int, int, int, int],
    rings_pts: Sequence[Sequence[np.ndarray]],
) -> None:
    """Inset base_quad (CCW outward) into first ring, extrude through rings_pts, and cap tip."""
    first_ring_idx: List[int] = []
    for pt in rings_pts[0]:
        first_ring_idx.append(len(verts))
        verts.append((float(pt[0]), float(pt[1]), float(pt[2])))

    for m in range(4):
        mn = (m + 1) % 4
        faces.append((base_quad[m], base_quad[mn], first_ring_idx[mn], first_ring_idx[m]))

    prev_idx = first_ring_idx
    for r_pts in rings_pts[1:]:
        cur_idx: List[int] = []
        for pt in r_pts:
            cur_idx.append(len(verts))
            verts.append((float(pt[0]), float(pt[1]), float(pt[2])))
        for m in range(4):
            mn = (m + 1) % 4
            faces.append((prev_idx[m], prev_idx[mn], cur_idx[mn], cur_idx[m]))
        prev_idx = cur_idx

    faces.append((prev_idx[0], prev_idx[1], prev_idx[2], prev_idx[3]))


def _finger_rings_from_quad(
    v_arr: Sequence[Tuple[float, float, float]],
    base_quad: Tuple[int, int, int, int],
    length: float,
    splay_y: float,
    curl_deg: float,
    n_steps: int = 5,
    inset_frac: float = 0.16,
    base_rad_scale: float = 0.86,
) -> List[List[np.ndarray]]:
    """Generate 4-corner finger cross-section rings from an existing quad."""
    pts = [np.array(v_arr[idx], dtype=np.float64) for idx in base_quad]
    center0 = sum(pts, np.zeros(3)) / 4.0
    u_vec = pts[1] - pts[0]
    v_vec = pts[3] - pts[0]
    nrm = np.cross(u_vec, v_vec)
    nrm /= max(float(np.linalg.norm(nrm)), 1e-12)

    u_dir = u_vec / max(float(np.linalg.norm(u_vec)), 1e-12)
    half_u = 0.5 * float(np.linalg.norm(u_vec)) * (1.0 - inset_frac) * base_rad_scale
    half_v = 0.5 * float(np.linalg.norm(v_vec)) * (1.0 - inset_frac) * base_rad_scale

    rings: List[List[np.ndarray]] = []
    cur_c = center0 + nrm * (0.04 * length)
    d = nrm + np.array([0.0, splay_y, 0.0])
    d /= np.linalg.norm(d)
    step_len = length / float(n_steps)

    for s_i in range(n_steps + 1):
        t = s_i / float(n_steps)
        taper = 1.0 - 0.34 * (t ** 1.2)
        if s_i == n_steps:
            taper *= 0.65
        hu = half_u * taper
        hv = half_v * taper
        uu = u_dir - d * float(np.dot(u_dir, d))
        uu /= max(float(np.linalg.norm(uu)), 1e-12)
        vv = np.cross(d, uu)
        vv /= max(float(np.linalg.norm(vv)), 1e-12)

        ring = [
            cur_c - uu * hu - vv * hv,
            cur_c + uu * hu - vv * hv,
            cur_c + uu * hu + vv * hv,
            cur_c - uu * hu + vv * hv,
        ]
        rings.append(ring)

        ang = math.radians(curl_deg * ((s_i + 1) / float(n_steps)))
        d = np.array([
            nrm[0] * math.cos(ang),
            nrm[1] + splay_y * (1.0 - 0.5 * t),
            nrm[2] - math.sin(ang),
        ])
        d /= max(float(np.linalg.norm(d)), 1e-12)
        cur_c = cur_c + d * step_len
    return rings


def build_canonical_hand_geometry_with_uvs(
    side: str = "L",
    palm_width: float = 0.088,
    hand_length: float = 0.180,
) -> Tuple[List[Tuple[float, float, float]], List[Tuple[int, int, int, int]], List[Tuple[float, float]]]:
    """Build a single connected watertight pure-quad 5-finger hand + per-vertex UVs."""
    if side not in ("L", "R"):
        raise ValueError(f"side must be 'L' or 'R', got {side!r}")

    verts: List[Tuple[float, float, float]] = []
    faces: List[Tuple[int, int, int, int]] = []

    palm_len = 0.46 * hand_length
    finger_len = 0.54 * hand_length
    half_t = 0.145 * palm_width

    # 1. Unified 4x1 palm grid (5 longitudinal rings x 10 perimeter verts)
    ring_specs = [
        (-0.06 * hand_length, 0.35 * palm_width, 0.96 * half_t, 0.00 * half_t, 0.00),
        (0.00 * hand_length, 0.37 * palm_width, 1.00 * half_t, 0.10 * half_t, 0.00),
        (0.32 * palm_len, 0.44 * palm_width, 1.04 * half_t, 0.22 * half_t, -0.02 * palm_width),
        (0.68 * palm_len, 0.49 * palm_width, 1.00 * half_t, 0.25 * half_t, 0.00),
        (palm_len, 0.48 * palm_width, 0.88 * half_t, 0.18 * half_t, 0.01 * palm_width),
    ]
    palm_ring_idx: List[List[int]] = []
    for x, hw, ht, arch, ysh in ring_specs:
        r_pts = _make_palm_ring(x, hw, ht, arch_z=arch, y_shift=ysh)
        row_idx: List[int] = []
        for pt in r_pts:
            row_idx.append(len(verts))
            verts.append(pt)
        palm_ring_idx.append(row_idx)

    for k in range(len(palm_ring_idx) - 1):
        ra = palm_ring_idx[k]
        rb = palm_ring_idx[k + 1]
        for m in range(10):
            mn = (m + 1) % 10
            faces.append((ra[m], ra[mn], rb[mn], rb[m]))

    r0 = palm_ring_idx[0]
    for i in range(4):
        faces.append((r0[i], r0[9 - i], r0[8 - i], r0[i + 1]))

    # 2. Four distal knuckle quads -> extrude Index, Middle, Ring, Pinky
    rk = palm_ring_idx[-1]
    finger_params = [
        (0.88, -0.06, 14.0),
        (1.00, -0.01, 16.0),
        (0.92, 0.03, 18.0),
        (0.72, 0.08, 21.0),
    ]
    for i, (l_scale, splay, curl_deg) in enumerate(finger_params):
        knuckle_quad = (rk[i], rk[i + 1], rk[8 - i], rk[9 - i])
        f_rings = _finger_rings_from_quad(
            verts,
            knuckle_quad,
            length=finger_len * l_scale,
            splay_y=splay,
            curl_deg=curl_deg,
            n_steps=5,
            inset_frac=0.18,
            base_rad_scale=0.88,
        )
        _extrude_quad_chain(verts, faces, knuckle_quad, f_rings)

    # 3. Opposable Thumb on -Y side quad between k=1 (wrist) and k=2 (mid-palm)
    r1 = palm_ring_idx[1]
    r2 = palm_ring_idx[2]
    thumb_base_quad = (r1[9], r1[0], r2[0], r2[9])
    faces = [f for f in faces if f != thumb_base_quad]

    t_pts = [np.array(verts[idx], dtype=np.float64) for idx in thumb_base_quad]
    t_center = sum(t_pts, np.zeros(3)) / 4.0
    t_u = t_pts[1] - t_pts[0]
    t_u /= max(float(np.linalg.norm(t_u)), 1e-12)
    t_dir = np.array([0.74, -0.58, -0.34])
    t_dir /= np.linalg.norm(t_dir)
    t_len = finger_len * 0.58
    t_rad = palm_width * 0.105

    t_rings: List[List[np.ndarray]] = []
    cur_tc = t_center + t_dir * (0.04 * t_len)
    for s_i in range(5):
        u = s_i / 4.0
        rad = t_rad * (1.0 - 0.30 * (u ** 1.2))
        if s_i == 4:
            rad *= 0.65
        uu = t_u - t_dir * float(np.dot(t_u, t_dir))
        uu /= max(float(np.linalg.norm(uu)), 1e-12)
        vv = np.cross(t_dir, uu)
        vv /= max(float(np.linalg.norm(vv)), 1e-12)
        t_rings.append([
            cur_tc - uu * rad - vv * rad,
            cur_tc + uu * rad - vv * rad,
            cur_tc + uu * rad + vv * rad,
            cur_tc - uu * rad + vv * rad,
        ])
        t_dir = np.array([0.74 + 0.08 * u, -0.58 + 0.16 * u, -0.34 - 0.12 * u])
        t_dir /= np.linalg.norm(t_dir)
        cur_tc = cur_tc + t_dir * (t_len / 4.0)
    _extrude_quad_chain(verts, faces, thumb_base_quad, t_rings)

    # Clean non-overlapping dorsal/palmar UVs in [0..1] x [0..1]
    uvs: List[Tuple[float, float]] = []
    xs = [v[0] for v in verts]
    ys = [v[1] for v in verts]
    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    sx = max(max_x - min_x, 1e-5)
    sy = max(max_y - min_y, 1e-5)
    for vx, vy, vz in verts:
        nu = 0.06 + 0.88 * ((vx - min_x) / sx)
        ny = (vy - min_y) / sy
        nv = (0.54 + 0.42 * ny) if vz >= 0.0 else (0.04 + 0.42 * ny)
        uvs.append((float(nu), float(nv)))

    if side == "R":
        verts = [(-vx, vy, vz) for vx, vy, vz in verts]
        faces = [(d, c, b, a) for a, b, c, d in faces]

    return verts, faces, uvs


def build_canonical_hand_geometry(
    side: str = "L",
    palm_width: float = 0.088,
    hand_length: float = 0.180,
) -> Tuple[List[Tuple[float, float, float]], List[Tuple[int, int, int, int]]]:
    """Return ``(verts, faces)`` for a single connected watertight pure-quad 5-finger hand."""
    verts, faces, _ = build_canonical_hand_geometry_with_uvs(
        side=side,
        palm_width=palm_width,
        hand_length=hand_length,
    )
    return verts, faces


def graft_canonical_hands_onto_mesh(
    mesh_obj: Any,
    height_m: float,
    headhands_mat_index: int = 0,
    subsurf_levels: int = 1,
    skip_face_delete: bool = False,
) -> Dict[str, Any]:
    """Slice distal AI hands via planar bisection and graft smooth subdivided 5-finger hands."""
    import bpy
    import bmesh
    from mathutils import Matrix, Vector

    bpy.context.view_layer.objects.active = mesh_obj
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    report: Dict[str, Any] = {"sides": {}}
    z_lo, z_hi = 0.30 * height_m, 0.68 * height_m

    wrist_specs: List[Tuple[str, Any, Any, float, float]] = []
    for side in ("L", "R"):
        arm_verts = [
            v for v in bm.verts
            if z_lo <= v.co.z <= z_hi and (v.co.x > 0.14 * height_m if side == "L" else v.co.x < -0.14 * height_m)
        ]
        if len(arm_verts) < 20:
            report["sides"][side] = {"status": "skipped_no_arm_verts"}
            continue

        tip_v = max(arm_verts, key=lambda v: v.co.x) if side == "L" else min(arm_verts, key=lambda v: v.co.x)
        p_tip = tip_v.co.copy()

        prox_pts = [
            v.co for v in arm_verts
            if 0.12 * height_m <= (v.co - p_tip).length <= 0.19 * height_m
        ]
        wrist_pts = [
            v.co for v in arm_verts
            if 0.075 * height_m <= (v.co - p_tip).length <= 0.115 * height_m
        ]
        if prox_pts and wrist_pts:
            c_prox = sum(prox_pts, Vector()) / float(len(prox_pts))
            c_wrist = sum(wrist_pts, Vector()) / float(len(wrist_pts))
            arm_dir = (c_wrist - c_prox).normalized()
        else:
            arm_dir = Vector((0.67 if side == "L" else -0.67, 0.0, -0.74)).normalized()

        wrist_center = p_tip - arm_dir * (0.092 * height_m)

        ring_dists = [
            (v.co - wrist_center).length for v in arm_verts
            if abs((v.co - wrist_center).dot(arm_dir)) < 0.018 * height_m
            and (v.co - wrist_center).length < 0.08 * height_m
        ]
        r_wrist = float(np.median(ring_dists)) if len(ring_dists) >= 6 else 0.024 * height_m
        r_wrist = max(0.018 * height_m, min(0.036 * height_m, r_wrist))

        palm_width = max(0.044 * height_m, min(0.068 * height_m, r_wrist * 2.15))
        hand_length = 0.102 * height_m

        removed_faces = 0
        if not skip_face_delete:
            x_min_arm = abs(wrist_center.x) - 0.065 * height_m
            local_faces = [
                f for f in bm.faces
                if (f.calc_center_median() - wrist_center).length < 0.135 * height_m
                and abs(f.calc_center_median().x) >= x_min_arm
                and abs(f.calc_center_median().y - wrist_center.y) < 0.11 * height_m
            ]
            local_geom = list({e for f in local_faces for e in f.edges}) + local_faces
            if local_geom:
                bmesh.ops.bisect_plane(
                    bm,
                    geom=local_geom,
                    dist=0.0001 * height_m,
                    plane_co=wrist_center,
                    plane_no=arm_dir,
                    clear_outer=False,
                    clear_inner=False,
                )
            bm.faces.ensure_lookup_table()
            to_del = [
                f for f in bm.faces
                if (f.calc_center_median() - wrist_center).dot(arm_dir) > 0.0005 * height_m
                and (f.calc_center_median() - wrist_center).length < 0.135 * height_m
                and abs(f.calc_center_median().x) >= x_min_arm
                and abs(f.calc_center_median().y - wrist_center.y) < 0.11 * height_m
            ]
            removed_faces = len(to_del)
            if to_del:
                bmesh.ops.delete(bm, geom=to_del, context="FACES")
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context="VERTS")
            # Remove any tiny disconnected fingertip crumbs left behind near the arm
            bm.verts.ensure_lookup_table()
            vis_v = set()
            for v0 in bm.verts:
                if v0.index in vis_v:
                    continue
                stk, comp = [v0], []
                vis_v.add(v0.index)
                while stk:
                    cv = stk.pop()
                    comp.append(cv)
                    for e in cv.link_edges:
                        ov = e.other_vert(cv)
                        if ov.index not in vis_v:
                            vis_v.add(ov.index)
                            stk.append(ov)
                if len(comp) < 200 and any(v.co.z > 0.20 * height_m for v in comp):
                    bmesh.ops.delete(bm, geom=comp, context="VERTS")
            open_edges = [
                e for e in bm.edges
                if e.is_boundary and (e.verts[0].co - wrist_center).length < 0.08 * height_m
            ]
            if open_edges:
                try:
                    bmesh.ops.holes_fill(bm, edges=open_edges, sides=0)
                except Exception:
                    pass

        wrist_specs.append((side, wrist_center, arm_dir, palm_width, hand_length))
        report["sides"][side] = {
            "status": "grafted",
            "wrist_center": [round(v, 4) for v in wrist_center],
            "palm_width_m": round(palm_width, 4),
            "hand_length_m": round(hand_length, 4),
            "removed_faces": removed_faces,
        }

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    uv_boxes = {
        "L": (0.35, 0.03, 0.65, 0.29),
        "R": (0.67, 0.03, 0.97, 0.29),
    }
    for side, wrist_center, arm_dir, palm_width, hand_length in wrist_specs:
        x_ax = arm_dir.copy() if side == "L" else -arm_dir.copy()
        fwd_ref = Vector((0.0, 1.0, 0.0))
        y_ax = fwd_ref - x_ax * fwd_ref.dot(x_ax)
        if y_ax.length < 1e-4:
            y_ax = Vector((0.0, 1.0, 0.0))
        y_ax.normalize()
        z_ax = x_ax.cross(y_ax).normalized()
        rot_mat = Matrix((x_ax, y_ax, z_ax)).transposed().to_4x4()
        origin = wrist_center - arm_dir * (0.016 * height_m)
        xform = Matrix.Translation(origin) @ rot_mat

        h_verts, h_faces, h_uvs = build_canonical_hand_geometry_with_uvs(
            side=side, palm_width=palm_width, hand_length=hand_length
        )
        h_mesh = bpy.data.meshes.new(f"_tmp_hand_{side}")
        h_obj = bpy.data.objects.new(f"_tmp_hand_{side}", h_mesh)
        bpy.context.collection.objects.link(h_obj)

        bm_h = bmesh.new()
        bm_verts = [bm_h.verts.new(xform @ Vector(co)) for co in h_verts]
        uv_layer = bm_h.loops.layers.uv.new("UVMap")
        u0, v0, u1, v1 = uv_boxes[side]
        for q in h_faces:
            f = bm_h.faces.new([bm_verts[i] for i in q])
            f.material_index = headhands_mat_index
            f.smooth = True
            for loop, vi in zip(f.loops, q):
                lu, lv = h_uvs[vi]
                loop[uv_layer].uv = (u0 + lu * (u1 - u0), v0 + lv * (v1 - v0))
        bmesh.ops.recalc_face_normals(bm_h, faces=bm_h.faces)
        bm_h.to_mesh(h_mesh)
        bm_h.free()

        if subsurf_levels > 0:
            bpy.ops.object.select_all(action="DESELECT")
            h_obj.select_set(True)
            bpy.context.view_layer.objects.active = h_obj
            sub = h_obj.modifiers.new("HandSubsurf", "SUBSURF")
            sub.levels = subsurf_levels
            sub.render_levels = subsurf_levels
            bpy.ops.object.modifier_apply(modifier=sub.name)

        bpy.ops.object.select_all(action="DESELECT")
        h_obj.select_set(True)
        bpy.context.view_layer.objects.active = h_obj
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.context.tool_settings.mesh_select_mode = (False, False, True)
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.01, correct_aspect=True, scale_to_bounds=True)
        bpy.ops.uv.pack_islands(margin=0.01)
        bpy.ops.object.mode_set(mode="OBJECT")
        u0, v0, u1, v1 = uv_boxes[side]
        uv_data = h_obj.data.uv_layers[0].data
        for uv_loop in uv_data:
            uv_loop.uv.x = u0 + uv_loop.uv.x * (u1 - u0)
            uv_loop.uv.y = v0 + uv_loop.uv.y * (v1 - v0)

        if not mesh_obj.data.uv_layers:
            mesh_obj.data.uv_layers.new(name="UVMap")
        if h_obj.data.uv_layers and mesh_obj.data.uv_layers:
            h_obj.data.uv_layers[0].name = mesh_obj.data.uv_layers[0].name

        while len(mesh_obj.data.materials) <= headhands_mat_index:
            mesh_obj.data.materials.append(None)
        h_obj.data.materials.clear()
        for mat in mesh_obj.data.materials:
            h_obj.data.materials.append(mat)
        for poly in h_obj.data.polygons:
            poly.material_index = headhands_mat_index
            poly.use_smooth = True

        report["sides"][side]["added_faces"] = len(h_obj.data.polygons)

        bpy.ops.object.select_all(action="DESELECT")
        mesh_obj.select_set(True)
        h_obj.select_set(True)
        bpy.context.view_layer.objects.active = mesh_obj
        bpy.ops.object.join()

    bpy.context.view_layer.objects.active = mesh_obj
    return report
