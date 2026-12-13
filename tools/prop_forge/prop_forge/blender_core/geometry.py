"""Reusable Blender bmesh/curve geometry and UV projection helpers."""

import math
import bpy
import bmesh


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def apply_smooth(obj, angle_deg=35.0):
    if obj.type != "MESH":
        return
    for p in obj.data.polygons:
        p.use_smooth = True
    mod = obj.modifiers.new(name="EdgeSplit", type="EDGE_SPLIT")
    mod.split_angle = math.radians(angle_deg)
    mod.use_edge_angle = True
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def smart_uv(obj, margin=0.012):
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=66.0, island_margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")


def cube_uv(obj, cube_size=0.65):
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=cube_size)
    bpy.ops.object.mode_set(mode="OBJECT")


def project_front_uv(obj):
    """Project UVs from +Y front view so text/dials read left-to-right without mirroring."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    xs = [v.co.x for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    min_x, max_x = min(xs), max(xs)
    min_z, max_z = min(zs), max(zs)
    span_x = max(max_x - min_x, 1e-5)
    span_z = max(max_z - min_z, 1e-5)
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            v = mesh.vertices[mesh.loops[loop_idx].vertex_index].co
            u = (max_x - v.x) / span_x
            w = (v.z - min_z) / span_z
            uv_layer[loop_idx].uv = (u, w)


def project_drum_uv(obj):
    """Wrap UVs around X-axis cylinder: circumference = U, X-length = V."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    xs = [v.co.x for v in mesh.vertices]
    min_x, max_x = min(xs), max(xs)
    span_x = max(max_x - min_x, 1e-5)
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            v = mesh.vertices[mesh.loops[loop_idx].vertex_index].co
            ang = math.atan2(v.z, v.y)
            u = (ang + math.pi) / (2.0 * math.pi)
            w = (v.x - min_x) / span_x
            uv_layer[loop_idx].uv = (u, w)


def add_bevel(obj, width=0.005, segments=2):
    mod = obj.modifiers.new(name="Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def create_box(name, size, loc, mat, parent=None, bevel=0.004, rot=(0, 0, 0), uv_mode="smart", smooth=True):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        add_bevel(obj, bevel, 2)
    if smooth:
        apply_smooth(obj, 38.0)
    if mat:
        obj.data.materials.append(mat)
    if uv_mode == "front":
        project_front_uv(obj)
    elif uv_mode == "cube":
        cube_uv(obj)
    elif uv_mode == "smart":
        smart_uv(obj)
    if parent:
        obj.parent = parent
    return obj


def create_cyl(name, radius, depth, loc, mat, parent=None, rot=(0, 0, 0), verts=32, uv_mode="smart", smooth=True):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    if smooth:
        apply_smooth(obj, 38.0)
    if mat:
        obj.data.materials.append(mat)
    if uv_mode == "front":
        project_front_uv(obj)
    elif uv_mode == "drum":
        project_drum_uv(obj)
    elif uv_mode == "smart":
        smart_uv(obj)
    if parent:
        obj.parent = parent
    return obj


def create_uv_sphere(name, radius, loc, mat, parent=None, scale=(1, 1, 1), segs=28, rings=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings, radius=radius, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    apply_smooth(obj, 60.0)
    if mat:
        obj.data.materials.append(mat)
    smart_uv(obj)
    if parent:
        obj.parent = parent
    return obj


def create_torus(name, major_r, minor_r, loc, mat, parent=None, rot=(0, 0, 0), major_segs=36, minor_segs=14):
    bpy.ops.mesh.primitive_torus_add(
        major_segments=major_segs,
        minor_segments=minor_segs,
        major_radius=major_r,
        minor_radius=minor_r,
        location=loc,
        rotation=rot,
    )
    obj = bpy.context.active_object
    obj.name = name
    apply_smooth(obj, 60.0)
    if mat:
        obj.data.materials.append(mat)
    smart_uv(obj)
    if parent:
        obj.parent = parent
    return obj


def create_lathe(name, profile_rz, segs, loc, mat, parent=None, rot=(0, 0, 0), flute_amp=0.0, flute_count=0):
    """Create a smooth revolved mesh around local Z from [(r, z), ...] profile."""
    bm = bmesh.new()
    verts_profile = [bm.verts.new((max(r, 0.0), 0.0, z)) for (r, z) in profile_rz]
    for i in range(len(verts_profile) - 1):
        bm.edges.new((verts_profile[i], verts_profile[i + 1]))

    bmesh.ops.spin(
        bm,
        geom=bm.verts[:] + bm.edges[:],
        cent=(0.0, 0.0, 0.0),
        axis=(0.0, 0.0, 1.0),
        angle=2.0 * math.pi,
        steps=segs,
        use_merge=True,
    )
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)

    if flute_amp > 0.0 and flute_count > 0:
        for v in bm.verts:
            rr = math.hypot(v.co.x, v.co.y)
            if rr > 0.015:
                ang = math.atan2(v.co.y, v.co.x)
                scale = 1.0 + flute_amp * math.cos(flute_count * ang)
                v.co.x *= scale
                v.co.y *= scale

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = loc
    obj.rotation_euler = rot
    apply_smooth(obj, 48.0)
    if mat:
        obj.data.materials.append(mat)
    smart_uv(obj)
    if parent:
        obj.parent = parent
    return obj


def create_tube_along_points(name, points, radius, mat, parent=None, closed=False):
    """Create a smooth continuous swept wire/bar mesh from 3D control points."""
    curve_data = bpy.data.curves.new(name=f"{name}_Curve", type="CURVE")
    curve_data.dimensions = "3D"
    curve_data.resolution_u = 8
    curve_data.bevel_depth = radius
    curve_data.bevel_resolution = 2
    curve_data.use_fill_caps = not closed

    spline = curve_data.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for i, pt in enumerate(points):
        spline.points[i].co = (pt[0], pt[1], pt[2], 1.0)
    spline.use_cyclic_u = closed

    curve_obj = bpy.data.objects.new(name, curve_data)
    bpy.context.collection.objects.link(curve_obj)
    bpy.context.view_layer.objects.active = curve_obj
    curve_obj.select_set(True)
    bpy.ops.object.convert(target="MESH")
    curve_obj.select_set(False)
    apply_smooth(curve_obj, 60.0)
    if mat:
        curve_obj.data.materials.append(curve_obj.data.materials[0] if curve_obj.data.materials else mat)
    if mat and not curve_obj.data.materials:
        curve_obj.data.materials.append(mat)
    smart_uv(curve_obj)
    if parent:
        curve_obj.parent = parent
    return curve_obj


def project_box_atlas_uv(obj, u_min, u_max, v_min=0.0, v_max=1.0, axis="front"):
    """Project object vertices into a [u_min, u_max] x [v_min, v_max] orthographic atlas region."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data

    if axis == "front":
        hs = [v.co.x for v in mesh.vertices]
        vs = [v.co.z for v in mesh.vertices]
        min_h, max_h = min(hs), max(hs)
        min_v, max_v = min(vs), max(vs)
        span_h = max(max_h - min_h, 1e-5)
        span_v = max(max_v - min_v, 1e-5)
        for poly in mesh.polygons:
            for loop_idx in poly.loop_indices:
                v = mesh.vertices[mesh.loops[loop_idx].vertex_index].co
                th = (max_h - v.x) / span_h
                tv = (v.z - min_v) / span_v
                uv_layer[loop_idx].uv = (u_min + th * (u_max - u_min), v_min + tv * (v_max - v_min))
    elif axis == "side":
        hs = [v.co.y for v in mesh.vertices]
        vs = [v.co.z for v in mesh.vertices]
        min_h, max_h = min(hs), max(hs)
        min_v, max_v = min(vs), max(vs)
        span_h = max(max_h - min_h, 1e-5)
        span_v = max(max_v - min_v, 1e-5)
        for poly in mesh.polygons:
            for loop_idx in poly.loop_indices:
                v = mesh.vertices[mesh.loops[loop_idx].vertex_index].co
                th = (v.y - min_h) / span_h
                tv = (v.z - min_v) / span_v
                uv_layer[loop_idx].uv = (u_min + th * (u_max - u_min), v_min + tv * (v_max - v_min))
    else:
        hs = [v.co.x for v in mesh.vertices]
        vs = [v.co.y for v in mesh.vertices]
        min_h, max_h = min(hs), max(hs)
        min_v, max_v = min(vs), max(vs)
        span_h = max(max_h - min_h, 1e-5)
        span_v = max(max_v - min_v, 1e-5)
        for poly in mesh.polygons:
            for loop_idx in poly.loop_indices:
                v = mesh.vertices[mesh.loops[loop_idx].vertex_index].co
                th = (v.x - min_h) / span_h
                tv = (v.y - min_v) / span_v
                uv_layer[loop_idx].uv = (u_min + th * (u_max - u_min), v_min + tv * (v_max - v_min))
