"""Build 3D modular hexagonal floor tiles (Hazard Tile with vent well & grate, and Safe Tile with solid tread plate)
and export them to FBX for Unity.

Grid & Tile Math:
- Lattice radius: 1.25m (center-to-center distance w = 1.25 * sqrt(3) ~ 2.165m)
- Tile outer radius: 1.24m (10mm inset -> 20mm groove/channel between adjacent tiles)
- Tile height: 0.08m (8cm steel plate) with 0.015m 45-degree top bevel
- Pointy-topped hexagon (vertices at 30, 90, 150, 210, 270, 330 degrees)

Outputs:
- <repo>/Assets/Art/Environment/Floor_Hazard_Tile.fbx
- <repo>/Assets/Art/Environment/Floor_Safe_Tile.fbx
- ~/Downloads/3d準備/floor/FloorTiles.blend
- ~/Downloads/3d準備/floor/FloorTiles_Hero.png
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Euler

PROJECT = "/Users/appgongyong/hide-n-seek"
OUT_DIR = os.path.join(PROJECT, "Assets", "Art", "Environment")
BLEND_DIR = os.path.expanduser("~/Downloads/3d準備/floor")
FBX_HAZARD = os.path.join(OUT_DIR, "Floor_Hazard_Tile.fbx")
FBX_SAFE = os.path.join(OUT_DIR, "Floor_Safe_Tile.fbx")
BLEND_FILE = os.path.join(BLEND_DIR, "FloorTiles.blend")
HERO_PNG = os.path.join(BLEND_DIR, "FloorTiles_Hero.png")

R_LATTICE = 1.25
R_TILE = 1.24
TILE_HEIGHT = 0.08
BEVEL_SIZE = 0.015
WELL_RADIUS = 0.22
WELL_DEPTH = -0.12


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 32
    return scene


def make_pbr_material(name, base_color, metallic, roughness, texture_path=None):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    output = nodes.new(type="ShaderNodeOutputMaterial")
    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    links.new(bsdf.outputs["BSDF"], output.inputs["Surface"])

    if texture_path and os.path.exists(texture_path):
        tex_node = nodes.new(type="ShaderNodeTexImage")
        tex_node.image = bpy.data.images.load(texture_path)
        links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])

    return mat


def create_hex_mesh(name, radius, height, inner_radius=0.0):
    """Create a pointy-topped hexagonal prism with optional center circular hole."""
    bm = bmesh.new()
    outer_angles = [math.radians(30 + i * 60) for i in range(6)]

    # Bottom outer vertices
    bot_outer = [bm.verts.new((math.cos(a) * radius, math.sin(a) * radius, 0.0)) for a in outer_angles]
    # Top outer vertices (recessed for bevel)
    top_bevel = [bm.verts.new((math.cos(a) * (radius - BEVEL_SIZE), math.sin(a) * (radius - BEVEL_SIZE), height)) for a in outer_angles]
    # Mid-outer vertices for bevel
    mid_bevel = [bm.verts.new((math.cos(a) * radius, math.sin(a) * radius, height - BEVEL_SIZE)) for a in outer_angles]

    # Create outer side walls
    for i in range(6):
        next_i = (i + 1) % 6
        # Lower vertical wall
        bm.faces.new([bot_outer[i], bot_outer[next_i], mid_bevel[next_i], mid_bevel[i]])
        # Bevel chamfer face
        bm.faces.new([mid_bevel[i], mid_bevel[next_i], top_bevel[next_i], top_bevel[i]])

    # Bottom cap
    bm.faces.new(list(reversed(bot_outer)))

    if inner_radius <= 0.0:
        # Solid top face
        bm.faces.new(top_bevel)
    else:
        # Hexagonal top with circular hole
        num_circle = 24
        circle_angles = [math.radians(i * (360.0 / num_circle)) for i in range(num_circle)]
        circle_verts = [bm.verts.new((math.cos(a) * inner_radius, math.sin(a) * inner_radius, height)) for a in circle_angles]

        # Triangulate / stitch top_bevel to circle_verts
        # For each of the 6 hex segments, map 4 circle vertices
        for i in range(6):
            next_i = (i + 1) % 6
            c_start = i * 4
            c_end = ((i + 1) * 4) % num_circle

            v_hex1 = top_bevel[i]
            v_hex2 = top_bevel[next_i]

            bm.faces.new([v_hex1, v_hex2, circle_verts[c_end], circle_verts[(c_start + 2) % num_circle]])
            bm.faces.new([v_hex1, circle_verts[(c_start + 2) % num_circle], circle_verts[(c_start + 1) % num_circle]])
            bm.faces.new([v_hex1, circle_verts[(c_start + 1) % num_circle], circle_verts[c_start]])

    bm.normal_update()
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return mesh


def add_corner_bolts(parts, radius, height, mat_bolt):
    """Add 6 recessed hex socket bolts near the 6 corners of the tile."""
    bolt_radius = radius - 0.12
    bolt_size = 0.024
    for i in range(6):
        angle = math.radians(30 + i * 60)
        bx = math.cos(angle) * bolt_radius
        by = math.sin(angle) * bolt_radius

        # Washer ring
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=bolt_size * 1.4, depth=0.006, location=(bx, by, height + 0.003))
        washer = bpy.context.active_object
        washer.data.materials.append(mat_bolt)
        parts.append(washer)

        # Hex bolt head
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=bolt_size, depth=0.012, location=(bx, by, height + 0.006))
        bolt = bpy.context.active_object
        bolt.data.materials.append(mat_bolt)
        parts.append(bolt)


def build_hazard_tile(mat_plate, mat_steel, mat_dark):
    """Create the 3D Hazard Tile with recessed well, collar flange, and internal grill."""
    mesh = create_hex_mesh("Hazard_Plate_Mesh", R_TILE, TILE_HEIGHT, inner_radius=WELL_RADIUS + 0.03)
    obj_plate = bpy.data.objects.new("Floor_Hazard_Tile", mesh)
    bpy.context.scene.collection.objects.link(obj_plate)
    obj_plate.data.materials.append(mat_plate)
    parts = [obj_plate]

    # 1. Outer raised collar flange ring
    flange_radius = WELL_RADIUS + 0.06
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=flange_radius, depth=0.012, location=(0, 0, TILE_HEIGHT + 0.006))
    flange = bpy.context.active_object
    flange.data.materials.append(mat_steel)
    parts.append(flange)

    # 2. Flange bolts (8 hex studs around collar)
    for k in range(8):
        ang = math.radians(k * 45)
        fx = math.cos(ang) * (flange_radius - 0.025)
        fy = math.sin(ang) * (flange_radius - 0.025)
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.012, depth=0.012, location=(fx, fy, TILE_HEIGHT + 0.014))
        fbolt = bpy.context.active_object
        fbolt.data.materials.append(mat_steel)
        parts.append(fbolt)

    # 3. Recessed well cylindrical inner liner wall
    well_depth = 0.22
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=WELL_RADIUS, depth=well_depth, location=(0, 0, TILE_HEIGHT - well_depth * 0.5 + 0.01))
    well = bpy.context.active_object
    well.data.materials.append(mat_dark)
    parts.append(well)

    # Invert normals of inner liner so it faces inward
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.flip_normals()
    bpy.ops.object.mode_set(mode='OBJECT')

    # 4. Mechanical radial grate / grill ring inside the well
    grill_z = TILE_HEIGHT - 0.05
    grill_inner_r = 0.12  # Central aperture for spike spear shaft
    grill_outer_r = WELL_RADIUS - 0.01

    # Central aperture ring
    bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=grill_inner_r + 0.015, depth=0.015, location=(0, 0, grill_z))
    ring_inner = bpy.context.active_object
    ring_inner.data.materials.append(mat_steel)
    parts.append(ring_inner)

    # Radial grill bars (8 heavy steel bars radiating outward)
    for b_idx in range(8):
        ang = math.radians(b_idx * 45)
        mid_r = (grill_inner_r + grill_outer_r) * 0.5
        len_bar = grill_outer_r - grill_inner_r
        bar_x = math.cos(ang) * mid_r
        bar_y = math.sin(ang) * mid_r
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(bar_x, bar_y, grill_z))
        bar = bpy.context.active_object
        bar.scale = (len_bar, 0.018, 0.012)
        bar.rotation_euler = Euler((0, 0, ang))
        bpy.ops.object.transform_apply(scale=True, rotation=True)
        bar.data.materials.append(mat_steel)
        parts.append(bar)

    # 5. Add 6 corner hex bolts
    add_corner_bolts(parts, R_TILE, TILE_HEIGHT, mat_steel)

    # Join only hazard tile parts
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = obj_plate
    bpy.ops.object.join()
    obj_plate.name = "Floor_Hazard_Tile"

    # Generate box UV mapping for all faces
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.cube_project(cube_size=2.5)
    bpy.ops.object.mode_set(mode='OBJECT')

    return obj_plate


def build_safe_tile(mat_safe, mat_steel):
    """Create the 3D Safe Tile with solid tread plate, corner bolts, and beveled grooves."""
    mesh = create_hex_mesh("Safe_Plate_Mesh", R_TILE, TILE_HEIGHT, inner_radius=0.0)
    obj_plate = bpy.data.objects.new("Floor_Safe_Tile", mesh)
    bpy.context.scene.collection.objects.link(obj_plate)
    obj_plate.data.materials.append(mat_safe)
    parts = [obj_plate]

    # Add 6 corner hex bolts
    add_corner_bolts(parts, R_TILE, TILE_HEIGHT, mat_steel)

    # Add subtle central structural ribbing / cross-hatched tread plate
    for rot in (30, 90, 150):
        ang = math.radians(rot)
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, TILE_HEIGHT + 0.003))
        rib = bpy.context.active_object
        rib.scale = (1.4, 0.035, 0.006)
        rib.rotation_euler = Euler((0, 0, ang))
        bpy.ops.object.transform_apply(scale=True, rotation=True)
        rib.data.materials.append(mat_safe)
        parts.append(rib)

    # Join only safe tile parts
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = obj_plate
    bpy.ops.object.join()
    obj_plate.name = "Floor_Safe_Tile"

    # Generate UV mapping
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.cube_project(cube_size=2.5)
    bpy.ops.object.mode_set(mode='OBJECT')

    return obj_plate


def render_preview(scene, hazard_tile, safe_tile):
    """Render a hero preview with both tiles side by side, directional light and camera."""
    # Move tiles side by side for beauty shot
    hazard_tile.location = Vector((-1.35, 0, 0))
    safe_tile.location = Vector((1.35, 0, 0))

    # Add lighting
    bpy.ops.object.light_add(type='SUN', location=(4, -5, 8))
    sun = bpy.context.active_object
    sun.data.energy = 3.5
    sun.rotation_euler = Euler((math.radians(45), math.radians(20), math.radians(-30)))

    bpy.ops.object.light_add(type='AREA', location=(-3, 4, 6))
    fill = bpy.context.active_object
    fill.data.energy = 120.0
    fill.data.size = 5.0

    # Add camera
    bpy.ops.object.camera_add(location=(0, -4.2, 3.8))
    cam = bpy.context.active_object
    cam.rotation_euler = Euler((math.radians(52), 0, 0))
    scene.camera = cam

    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.filepath = HERO_PNG
    bpy.ops.render.render(write_still=True)
    print("Rendered beauty shot:", HERO_PNG)

    # Reset locations to origin before FBX export
    hazard_tile.location = Vector((0, 0, 0))
    safe_tile.location = Vector((0, 0, 0))


def export_fbx(obj, fbx_path):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={'MESH'},
        apply_scale_options='FBX_SCALE_ALL',
        global_scale=1.0,
        axis_forward='-Z',
        axis_up='Y',
        bake_anim=False,
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        path_mode='RELATIVE',
        embed_textures=False
    )
    print("Exported FBX:", fbx_path, f"({os.path.getsize(fbx_path)} bytes)")


def main():
    scene = reset_scene()
    os.makedirs(BLEND_DIR, exist_ok=True)
    os.makedirs(OUT_DIR, exist_ok=True)

    tex_hazard_path = os.path.join(OUT_DIR, "Textures", "Floor_Hex.png")
    tex_safe_path = os.path.join(OUT_DIR, "Textures", "Floor_Safe_Hex.png")

    mat_hazard = make_pbr_material("Floor_Hazard_Mat", (0.22, 0.23, 0.26), 0.65, 0.35, tex_hazard_path)
    mat_safe = make_pbr_material("Floor_Safe_Mat", (0.25, 0.45, 0.35), 0.55, 0.35, tex_safe_path)
    mat_steel = make_pbr_material("Floor_Steel_Machined", (0.75, 0.76, 0.78), 0.9, 0.25)
    mat_dark = make_pbr_material("Floor_Well_Interior", (0.05, 0.05, 0.06), 0.3, 0.6)

    hazard_tile = build_hazard_tile(mat_hazard, mat_steel, mat_dark)
    safe_tile = build_safe_tile(mat_safe, mat_steel)

    # Render beauty preview
    render_preview(scene, hazard_tile, safe_tile)

    # Export FBX models individually
    export_fbx(hazard_tile, FBX_HAZARD)
    export_fbx(safe_tile, FBX_SAFE)

    # Save Blend file
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_FILE)
    print("Saved blend file:", BLEND_FILE)


if __name__ == "__main__":
    main()
