"""SteelCabinet (Cold-War 1965 double-door steel filing/tool cabinet) prop builder using orthographic PBR atlas."""

import os
import bpy

from prop_forge.blender_core.geometry import (
    create_box,
    create_cyl,
    create_tube_along_points,
    project_box_atlas_uv,
    reset_scene,
)
from prop_forge.blender_core.render_export import export_fbx, setup_render
from prop_forge.blender_core.shader_bake import (
    bake_body_pbr,
    make_simple_tex_mat,
    make_solid_mat,
    make_weathered_shader,
)


def build(ctx):
    reset_scene()
    tex_dir = ctx["out_textures"]
    temp_dir = ctx["temp_dir"]
    bake_res = ctx["bake_res"]

    atlas_albedo_path = os.path.join(tex_dir, "Prop_SteelCabinetAtlas_Albedo.png")
    use_atlas = os.path.exists(atlas_albedo_path)

    if use_atlas:
        atlas_mat = make_simple_tex_mat(
            "SteelCabinetAtlas",
            tex_dir,
            "Prop_SteelCabinetAtlas",
            metallic=0.35,
            roughness=0.58,
        )
        # Wire Metallic.png alpha inverted into Roughness for accurate Cycles preview
        nt = atlas_mat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        metal_node = next((n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image and "Metallic" in n.image.name), None)
        if bsdf and metal_node:
            inv = nt.nodes.new("ShaderNodeInvert")
            nt.links.new(metal_node.outputs["Alpha"], inv.inputs["Color"])
            nt.links.new(inv.outputs["Color"], bsdf.inputs["Roughness"])

        hw_mat = make_solid_mat("DarkPanel", (0.22, 0.24, 0.25), metallic=0.80, roughness=0.36)
        steel_mat = atlas_mat
    else:
        steel_mat = make_weathered_shader(
            "CabinetSteelBake",
            base_col=(0.15, 0.19, 0.18),
            rust_col=(0.28, 0.12, 0.05),
            base_rough=0.48,
            base_metal=0.22,
            bump_strength=0.10,
        )
        hw_mat = make_weathered_shader(
            "CabinetHardwareBake",
            base_col=(0.38, 0.40, 0.42),
            rust_col=(0.24, 0.12, 0.05),
            base_rough=0.34,
            base_metal=0.82,
            bump_strength=0.06,
        )

    root = bpy.data.objects.new("SteelCabinetRoot", None)
    bpy.context.collection.objects.link(root)
    body_objs = []

    uv_mode = "none" if use_atlas else "smart"

    # Recessed plinth kick-plate (floor at Z=0, front at +Y)
    plinth = create_box("PlinthBase", (0.86, 0.42, 0.06), (0, -0.01, 0.03), steel_mat, parent=root, bevel=0.004, uv_mode=uv_mode)
    # Main cabinet carcass (0.90w x 0.46d x 1.80h) with interior shelves
    bottom = create_box("BottomPlate", (0.90, 0.46, 0.025), (0, 0, 0.072), steel_mat, parent=root, bevel=0.004, uv_mode=uv_mode)
    top = create_box("TopPlate", (0.90, 0.46, 0.028), (0, 0, 1.772), steel_mat, parent=root, bevel=0.004, uv_mode=uv_mode)
    crown = create_box("TopCrown", (0.916, 0.476, 0.024), (0, 0, 1.792), steel_mat, parent=root, bevel=0.005, uv_mode=uv_mode)
    back = create_box("BackPanel", (0.88, 0.022, 1.68), (0, -0.219, 0.92), steel_mat, parent=root, bevel=0.003, uv_mode=uv_mode)
    side_l = create_box("SideWall_L", (0.024, 0.46, 1.68), (0.438, 0, 0.92), steel_mat, parent=root, bevel=0.004, uv_mode=uv_mode)
    side_r = create_box("SideWall_R", (0.024, 0.46, 1.68), (-0.438, 0, 0.92), steel_mat, parent=root, bevel=0.004, uv_mode=uv_mode)

    shelves = []
    for idx, sz in enumerate((0.48, 0.92, 1.36)):
        shelves.append(create_box(f"InteriorShelf_{idx}", (0.84, 0.40, 0.018), (0, -0.015, sz), steel_mat, parent=root, bevel=0.002, uv_mode=uv_mode))

    # Runtime pivots for double doors (+X is left when viewed from +Y, -X is right)
    door_pivot_l = bpy.data.objects.new("DoorPivot_L", None)
    door_pivot_l.location = (0.425, 0.215, 0.92)
    door_pivot_l.parent = root
    bpy.context.collection.objects.link(door_pivot_l)

    door_pivot_r = bpy.data.objects.new("DoorPivot_R", None)
    door_pivot_r.location = (-0.425, 0.215, 0.92)
    door_pivot_r.parent = root
    bpy.context.collection.objects.link(door_pivot_r)

    door_l = create_box("DoorLeaf_L", (0.415, 0.022, 1.66), (-0.211, 0.008, 0.0), steel_mat, parent=door_pivot_l, bevel=0.004, uv_mode=uv_mode)
    door_r = create_box("DoorLeaf_R", (0.415, 0.022, 1.66), (0.211, 0.008, 0.0), steel_mat, parent=door_pivot_r, bevel=0.004, uv_mode=uv_mode)

    if use_atlas:
        project_box_atlas_uv(door_l, 0.020, 0.248, 0.030, 0.960, axis="front")
        project_box_atlas_uv(door_r, 0.252, 0.480, 0.030, 0.960, axis="front")
        project_box_atlas_uv(side_l, 0.505, 0.745, 0.010, 0.990, axis="side")
        project_box_atlas_uv(side_r, 0.505, 0.745, 0.010, 0.990, axis="side")
        project_box_atlas_uv(back, 0.755, 0.995, 0.010, 0.990, axis="front")
        for part in (plinth, bottom, top, crown, *shelves):
            project_box_atlas_uv(part, 0.780, 0.960, 0.050, 0.200, axis="top")

    # 6 exterior barrel hinges (3 per side)
    for hz in (-0.62, 0.0, 0.62):
        body_objs.append(create_cyl(f"Hinge_L_{hz}", 0.010, 0.055, (0.006, 0.016, hz), hw_mat, parent=door_pivot_l, verts=16))
        body_objs.append(create_cyl(f"Hinge_R_{hz}", 0.010, 0.055, (-0.006, 0.016, hz), hw_mat, parent=door_pivot_r, verts=16))

    # 3D D-handles aligned over the painted door handles
    for door_parent, hx, sign in ((door_pivot_l, -0.345, 1), (door_pivot_r, 0.345, -1)):
        pts = [
            (hx, 0.019, 0.045),
            (hx, 0.044, 0.045),
            (hx, 0.047, 0.035),
            (hx, 0.047, -0.035),
            (hx, 0.044, -0.045),
            (hx, 0.019, -0.045),
        ]
        body_objs.append(create_tube_along_points(f"HandleBar_{sign}", pts, 0.0055, hw_mat, parent=door_parent))

    if not use_atlas:
        body_objs.extend([plinth, bottom, top, crown, back, side_l, side_r, door_l, door_r, *shelves])
        bake_body_pbr(body_objs, "Prop_SteelCabinetBody", "SteelCabinetBody", tex_dir, temp_dir, res=bake_res)

    if ctx.get("do_render", True):
        setup_render(
            (-1.65, 2.55, 1.25),
            (0.0, 0.0, 0.90),
            os.path.join(ctx["out_previews"], "preview_SteelCabinet.png"),
            res=ctx["render_res"],
            samples=ctx["samples"],
        )
    if ctx.get("do_export", True):
        export_fbx(ctx["out_models"], "SteelCabinet.fbx")
