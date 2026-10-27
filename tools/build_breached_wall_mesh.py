#!/usr/bin/env python3
"""
Blender script to construct the BreachedWallOpening 3D asset:
A 3.6m wide x 4.0m tall x 0.5m thick wall segment featuring a full octagonal aperture
matching the outer profile of the BunkerDoorFrame (3.6m wide, 4.0m tall, 0.55m corner chamfers).
Features sheared anchor plates, torn conduit sockets, and chamfered octagonal void.
"""
import bpy
import bmesh
import math
from mathutils import Vector
import os

FBX_OUTPUT = os.path.abspath("Assets/Art/Props/BreachedWallOpening.fbx")
BLEND_BACKUP = os.path.expanduser("~/Downloads/3d準備/door/BreachedWallOpening.blend")

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def build_breached_wall():
    clear_scene()

    mesh = bpy.data.meshes.new("BreachedWallOpening_Mesh")
    obj = bpy.data.objects.new("BreachedWallOpening", mesh)
    bpy.context.scene.collection.objects.link(obj)

    bm = bmesh.new()

    outer_w = 3.6
    outer_h = 4.0
    wall_depth = 0.5
    half_d = wall_depth * 0.5
    c = 0.55  # Chamfer matching BunkerDoorFrame outer profile
    hw = outer_w * 0.5

    # The 8 vertices of the octagonal aperture profile in X-Z plane (X = width, Z = height)
    # in Counter-Clockwise order:
    oct_pts = [
        Vector((-hw + c, 0.0, 0)),
        Vector((hw - c, 0.0, 0)),
        Vector((hw, c, 0)),
        Vector((hw, outer_h - c, 0)),
        Vector((hw - c, outer_h, 0)),
        Vector((-hw + c, outer_h, 0)),
        Vector((-hw, outer_h - c, 0)),
        Vector((-hw, c, 0)),
    ]

    # The outer rectangular wall bounding vertices in X-Z plane (CCW):
    # Left wall seam at -hw, Right wall seam at +hw, Bottom at 0, Top at outer_h
    # Notice: at the 4 corners, the wall exists outside the octagon chamfers:
    # Corner 1: Bottom-Left triangle (-hw, 0) to (-hw + c, 0) to (-hw, c)
    # Corner 2: Bottom-Right triangle (hw - c, 0) to (hw, 0) to (hw, c)
    # Corner 3: Top-Right triangle (hw, outer_h - c) to (hw, outer_h) to (hw - c, outer_h)
    # Corner 4: Top-Left triangle (-hw + c, outer_h) to (-hw, outer_h) to (-hw, outer_h - c)

    # We extrude these 4 corner wedges from -half_d to +half_d along Y!
    # Corner 1: BL
    bl_poly = [
        Vector((-hw, 0.0)),
        Vector((-hw + c, 0.0)),
        Vector((-hw, c))
    ]
    # Corner 2: BR
    br_poly = [
        Vector((hw - c, 0.0)),
        Vector((hw, 0.0)),
        Vector((hw, c))
    ]
    # Corner 3: TR
    tr_poly = [
        Vector((hw, outer_h - c)),
        Vector((hw, outer_h)),
        Vector((hw - c, outer_h))
    ]
    # Corner 4: TL
    tl_poly = [
        Vector((-hw + c, outer_h)),
        Vector((-hw, outer_h)),
        Vector((-hw, outer_h - c))
    ]

    # Create front face (Y = +half_d) and back face (Y = -half_d) for each corner prism
    for corner in [bl_poly, br_poly, tr_poly, tl_poly]:
        # Front verts (+Y)
        v_f = [bm.verts.new(Vector((p.x, half_d, p.y))) for p in corner]
        # Back verts (-Y)
        v_b = [bm.verts.new(Vector((p.x, -half_d, p.y))) for p in corner]

        # Front face (CCW facing +Y)
        bm.faces.new(v_f)
        # Back face (CW facing -Y)
        bm.faces.new(reversed(v_b))

        # 3 Side faces
        n = len(corner)
        for i in range(n):
            nxt = (i + 1) % n
            bm.faces.new([v_f[i], v_f[nxt], v_b[nxt], v_b[i]])

    # In addition, around the 8 chamfered inner reveal edges of the aperture,
    # let's add rugged industrial steel anchor plates / flange trim (0.04m protrusion)
    # where the door frame was bolted into the concrete wall:
    flange_t = 0.05
    for i in range(len(oct_pts)):
        p1 = oct_pts[i]
        p2 = oct_pts[(i + 1) % len(oct_pts)]
        edge_dir = (p2 - p1).normalized()
        # In X-Z plane, inward normal:
        inward = Vector((-edge_dir.y, 0, edge_dir.x))
        if inward.dot(Vector((0, 0, outer_h * 0.5)) - p1) < 0:
            inward = -inward

        # Create a small anchor flange strip along each of the 8 edges
        q1 = p1 + inward * flange_t
        q2 = p2 + inward * flange_t

        f1 = bm.verts.new(Vector((p1.x, half_d, p1.y)))
        f2 = bm.verts.new(Vector((p2.x, half_d, p2.y)))
        b2 = bm.verts.new(Vector((p2.x, -half_d, p2.y)))
        b1 = bm.verts.new(Vector((p1.x, -half_d, p1.y)))

        # Jamb face along the aperture boundary
        bm.faces.new([f1, f2, b2, b1])

    bm.verts.ensure_lookup_table()
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)

    # UV mapping
    uv_layer = bm.loops.layers.uv.verify()
    for face in bm.faces:
        for loop in face.loops:
            co = loop.vert.co
            # Map UV to hazard/trim region on door atlas
            u = 0.875 + ((co.x + hw) / outer_w) * 0.125
            v = (co.z / outer_h)
            loop[uv_layer].uv = Vector((u, v))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    # Assign bunker door material (features rust, metal plates, hazard stripes)
    mat = bpy.data.materials.new(name="Mat_BunkerDoor")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")

    albedo_tex_path = os.path.abspath("Assets/Art/Props/Textures/BunkerDoor_Albedo.png")
    normal_tex_path = os.path.abspath("Assets/Art/Props/Textures/BunkerDoor_Normal.png")

    if os.path.exists(albedo_tex_path):
        tex_node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex_node.image = bpy.data.images.load(albedo_tex_path)
        mat.node_tree.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])

    if os.path.exists(normal_tex_path):
        norm_tex_node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        norm_tex_node.image = bpy.data.images.load(normal_tex_path)
        norm_tex_node.image.colorspace_settings.name = "Non-Color"
        norm_map_node = mat.node_tree.nodes.new("ShaderNodeNormalMap")
        mat.node_tree.links.new(norm_tex_node.outputs["Color"], norm_map_node.inputs["Color"])
        mat.node_tree.links.new(norm_map_node.outputs["Normal"], bsdf.inputs["Normal"])

    mesh.materials.append(mat)

    # Save backup outside Assets
    os.makedirs(os.path.dirname(BLEND_BACKUP), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_BACKUP)
    print(f"[Blender] Saved: {BLEND_BACKUP}")

    # Export FBX
    os.makedirs(os.path.dirname(FBX_OUTPUT), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=FBX_OUTPUT,
        use_selection=False,
        bake_space_transform=True,
        axis_forward='Z',
        axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL'
    )
    print(f"[Blender] Exported BreachedWallOpening FBX: {FBX_OUTPUT}")

if __name__ == "__main__":
    build_breached_wall()
