#!/usr/bin/env python3
"""
Blender script to procedurally construct the low-poly sci-fi industrial bunker door frame,
apply UV unwrapping aligned with the generated Atlas, and export to FBX.
"""
import bpy
import bmesh
import math
from mathutils import Vector, Matrix
import os

FBX_OUTPUT = os.path.abspath("Assets/Art/Props/BunkerDoorFrame.fbx")
BLEND_BACKUP = os.path.expanduser("~/Downloads/3d準備/door/BunkerDoorFrame.blend")

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def create_octagonal_profile(outer_w, outer_h, chamfer_outer, inner_w, inner_h, chamfer_inner, inner_z_offset):
    """
    Creates 2D loop coordinates in X-Z plane (X = width, Z = height).
    """
    hw = outer_w * 0.5
    c = chamfer_outer
    # 8 outer vertices in CCW order in X-Z plane
    outer = [
        Vector((-hw + c, 0, 0)),
        Vector((hw - c, 0, 0)),
        Vector((hw, c, 0)),
        Vector((hw, outer_h - c, 0)),
        Vector((hw - c, outer_h, 0)),
        Vector((-hw + c, outer_h, 0)),
        Vector((-hw, outer_h - c, 0)),
        Vector((-hw, c, 0)),
    ]

    ihw = inner_w * 0.5
    ic = chamfer_inner
    iz_base = inner_z_offset
    iz_top = inner_z_offset + inner_h
    # 8 inner vertices in CW order (so face extrusion is hollow)
    inner = [
        Vector((-ihw + ic, iz_base, 0)),
        Vector((-ihw, iz_base + ic, 0)),
        Vector((-ihw, iz_top - ic, 0)),
        Vector((-ihw + ic, iz_top, 0)),
        Vector((ihw - ic, iz_top, 0)),
        Vector((ihw, iz_top - ic, 0)),
        Vector((ihw, iz_base + ic, 0)),
        Vector((ihw - ic, iz_base, 0)),
    ]
    return outer, inner

def build_door_frame():
    clear_scene()

    mesh = bpy.data.meshes.new("BunkerDoorFrame_Mesh")
    obj = bpy.data.objects.new("BunkerDoorFrame", mesh)
    bpy.context.scene.collection.objects.link(obj)

    bm = bmesh.new()

    # Dimensions in meters
    outer_w = 3.6
    outer_h = 4.0
    chamfer_outer = 0.55
    inner_w = 1.8
    inner_h = 3.2
    chamfer_inner = 0.28
    inner_z_offset = 0.08
    depth = 0.8
    half_d = depth * 0.5

    outer_2d, inner_2d = create_octagonal_profile(
        outer_w, outer_h, chamfer_outer, inner_w, inner_h, chamfer_inner, inner_z_offset
    )

    # In Blender: Z is UP, Y is DEPTH (front/back), X is WIDTH (left/right)
    # Front is at Y = +half_d, Back is at Y = -half_d
    v_front_outer = [bm.verts.new(Vector((p.x, half_d, p.y))) for p in outer_2d]
    v_front_inner = [bm.verts.new(Vector((p.x, half_d, p.y))) for p in inner_2d]

    v_back_outer = [bm.verts.new(Vector((p.x, -half_d, p.y))) for p in outer_2d]
    v_back_inner = [bm.verts.new(Vector((p.x, -half_d, p.y))) for p in inner_2d]

    bm.verts.ensure_lookup_table()

    # Front face quads facing +Y
    front_faces = []
    for i in range(8):
        ni = (i + 1) % 8
        f = bm.faces.new([
            v_front_outer[i],
            v_front_outer[ni],
            v_front_inner[(8 - ni) % 8],
            v_front_inner[(8 - i) % 8]
        ])
        front_faces.append(f)

    # Back face quads facing -Y
    back_faces = []
    for i in range(8):
        ni = (i + 1) % 8
        f = bm.faces.new([
            v_back_outer[ni],
            v_back_outer[i],
            v_back_inner[(8 - i) % 8],
            v_back_inner[(8 - ni) % 8]
        ])
        back_faces.append(f)

    # Outer perimeter wall quads (connecting front outer to back outer)
    outer_side_faces = []
    for i in range(8):
        ni = (i + 1) % 8
        f = bm.faces.new([
            v_front_outer[ni],
            v_front_outer[i],
            v_back_outer[i],
            v_back_outer[ni]
        ])
        outer_side_faces.append(f)

    # Inner door jamb quads (connecting front inner to back inner, facing into opening)
    inner_jamb_faces = []
    for i in range(8):
        ni = (i + 1) % 8
        f = bm.faces.new([
            v_front_inner[i],
            v_front_inner[ni],
            v_back_inner[ni],
            v_back_inner[i]
        ])
        inner_jamb_faces.append(f)

    # Add exterior reinforced side support pillars on left (X < -1.8) and right (X > 1.8)
    pillar_w = 0.22
    pillar_d = 0.88
    pillar_h = 4.0
    for side in (-1, 1):
        px = side * (outer_w * 0.5 + pillar_w * 0.5 - 0.05)
        # Add pillar cube: center at (px, 0, pillar_h * 0.5)
        bmesh.ops.create_cube(
            bm,
            size=1.0,
            matrix=Matrix.Translation((px, 0, pillar_h * 0.5)) @ Matrix.Scale(pillar_w, 4, Vector((1, 0, 0))) @ Matrix.Scale(pillar_d, 4, Vector((0, 1, 0))) @ Matrix.Scale(pillar_h, 4, Vector((0, 0, 1)))
        )
        # Add heavy side mounting bracket bolts
        for bz in (0.9, 1.3, 2.7, 3.1):
            bmesh.ops.create_cube(
                bm,
                size=1.0,
                matrix=Matrix.Translation((px + side * pillar_w * 0.5, 0, bz)) @ Matrix.Scale(0.08, 4, Vector((1, 0, 0))) @ Matrix.Scale(0.35, 4, Vector((0, 1, 0))) @ Matrix.Scale(0.18, 4, Vector((0, 0, 1)))
            )

    # Add front door hinge plates and conduit pipes
    # Left hinge blocks at Z = 1.0, 2.5
    for hz in (1.0, 2.5):
        bmesh.ops.create_cube(
            bm,
            size=1.0,
            matrix=Matrix.Translation((-inner_w * 0.5 - 0.12, half_d + 0.06, hz)) @ Matrix.Scale(0.25, 4, Vector((1, 0, 0))) @ Matrix.Scale(0.12, 4, Vector((0, 1, 0))) @ Matrix.Scale(0.35, 4, Vector((0, 0, 1)))
        )

    # Right control keypad box at Z = 1.65 (eye level)
    bmesh.ops.create_cube(
        bm,
        size=1.0,
        matrix=Matrix.Translation((inner_w * 0.5 + 0.14, half_d + 0.07, 1.65)) @ Matrix.Scale(0.20, 4, Vector((1, 0, 0))) @ Matrix.Scale(0.14, 4, Vector((0, 1, 0))) @ Matrix.Scale(0.40, 4, Vector((0, 0, 1)))
    )

    # Back support structural H-beams at X = -1.1 and X = 1.1
    for bx in (-1.1, 1.1):
        bmesh.ops.create_cube(
            bm,
            size=1.0,
            matrix=Matrix.Translation((bx, -half_d - 0.05, outer_h * 0.5)) @ Matrix.Scale(0.16, 4, Vector((1, 0, 0))) @ Matrix.Scale(0.10, 4, Vector((0, 1, 0))) @ Matrix.Scale(outer_h, 4, Vector((0, 0, 1)))
        )

    # Back junction boxes at Z = 1.8, 3.2
    bmesh.ops.create_cube(
        bm,
        size=1.0,
        matrix=Matrix.Translation((1.35, -half_d - 0.06, 1.8)) @ Matrix.Scale(0.35, 4, Vector((1, 0, 0))) @ Matrix.Scale(0.12, 4, Vector((0, 1, 0))) @ Matrix.Scale(0.35, 4, Vector((0, 0, 1)))
    )

    # UV Unwrapping
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Projection bounds
    # Front region: U in [0.0, 0.4375], V in [0.5, 1.0]
    # Back region:  U in [0.4375, 0.875], V in [0.5, 1.0]
    # Side/Trim:    U in [0.875, 1.0], V in [0.5, 1.0] and [0.0, 0.5]
    for face in bm.faces:
        normal = face.normal
        # Check primary orientation in Blender (Y is depth)
        if normal.y > 0.4:
            # Front facing (+Y)
            for loop in face.loops:
                co = loop.vert.co
                u = (co.x / outer_w + 0.5) * 0.4375
                v = 0.5 + (co.z / outer_h) * 0.5
                loop[uv_layer].uv = Vector((u, v))
        elif normal.y < -0.4:
            # Back facing (-Y)
            for loop in face.loops:
                co = loop.vert.co
                # Flip X horizontally for back view
                u = 0.4375 + (0.5 - co.x / outer_w) * 0.4375
                v = 0.5 + (co.z / outer_h) * 0.5
                loop[uv_layer].uv = Vector((u, v))
        else:
            # Side / Jamb / Bevel / Top / Bottom
            for loop in face.loops:
                co = loop.vert.co
                # Wrap based on depth (Y) and height (Z)
                u = 0.875 + ((co.y + half_d) / depth) * 0.125
                v = (co.z / outer_h) * 0.5
                loop[uv_layer].uv = Vector((u, v))

    # Recalculate normals
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    bm.to_mesh(mesh)
    bm.free()

    # Create & Assign Material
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

    bsdf.inputs["Metallic"].default_value = 0.55
    bsdf.inputs["Roughness"].default_value = 0.45

    mesh.materials.append(mat)

    # Save .blend backup outside Assets (per AGENTS.md rules)
    os.makedirs(os.path.dirname(BLEND_BACKUP), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_BACKUP)
    print(f"[Blender] Saved working blend file: {BLEND_BACKUP}")

    # Export FBX: Blender Z is UP -> Unity Y is UP, Blender -Y is forward -> Unity +Z is forward
    os.makedirs(os.path.dirname(FBX_OUTPUT), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=FBX_OUTPUT,
        use_selection=False,
        bake_space_transform=True,
        axis_forward='Z',
        axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL'
    )
    print(f"[Blender] Successfully exported FBX: {FBX_OUTPUT}")

if __name__ == "__main__":
    build_door_frame()
