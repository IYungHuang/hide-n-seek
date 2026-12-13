"""SteelCabinet (Cold-War 1965 double-door steel filing/tool cabinet) prop builder."""

import os
import bpy

from prop_forge.blender_core.geometry import (
    create_box,
    create_cyl,
    create_tube_along_points,
    create_uv_sphere,
    reset_scene,
)
from prop_forge.blender_core.render_export import export_fbx, setup_render
from prop_forge.blender_core.shader_bake import (
    bake_body_pbr,
    make_simple_tex_mat,
    make_weathered_shader,
)


def build(ctx):
    reset_scene()
    tex_dir = ctx["out_textures"]
    temp_dir = ctx["temp_dir"]
    bake_res = ctx["bake_res"]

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
    brass_mat = make_weathered_shader(
        "CabinetBrassBake",
        base_col=(0.70, 0.54, 0.20),
        rust_col=(0.34, 0.24, 0.09),
        base_rough=0.30,
        base_metal=0.88,
        bump_strength=0.05,
    )
    tag_mat = make_simple_tex_mat("CabinetTag", tex_dir, "Prop_CabinetTag", metallic=0.25, roughness=0.45)

    root = bpy.data.objects.new("SteelCabinetRoot", None)
    bpy.context.collection.objects.link(root)
    body_objs = []

    # Recessed plinth kick-plate (floor at Z=0, front at +Y)
    body_objs.append(create_box("PlinthBase", (0.86, 0.42, 0.06), (0, -0.01, 0.03), steel_mat, parent=root, bevel=0.004))

    # Main cabinet carcass (0.90w x 0.46d x 1.80h) with interior shelves
    body_objs.append(create_box("BottomPlate", (0.90, 0.46, 0.025), (0, 0, 0.072), steel_mat, parent=root, bevel=0.004))
    body_objs.append(create_box("TopPlate", (0.90, 0.46, 0.028), (0, 0, 1.772), steel_mat, parent=root, bevel=0.004))
    body_objs.append(create_box("TopCrown", (0.916, 0.476, 0.024), (0, 0, 1.792), steel_mat, parent=root, bevel=0.005))
    body_objs.append(create_box("BackPanel", (0.88, 0.022, 1.68), (0, -0.219, 0.92), steel_mat, parent=root, bevel=0.003))
    body_objs.append(create_box("SideWall_L", (0.024, 0.46, 1.68), (0.438, 0, 0.92), steel_mat, parent=root, bevel=0.004))
    body_objs.append(create_box("SideWall_R", (0.024, 0.46, 1.68), (-0.438, 0, 0.92), steel_mat, parent=root, bevel=0.004))

    for idx, sz in enumerate((0.48, 0.92, 1.36)):
        body_objs.append(create_box(f"InteriorShelf_{idx}", (0.84, 0.40, 0.018), (0, -0.015, sz), steel_mat, parent=root, bevel=0.002))

    # Runtime pivots for double doors (+X is left when viewed from +Y, -X is right)
    door_pivot_l = bpy.data.objects.new("DoorPivot_L", None)
    door_pivot_l.location = (0.425, 0.215, 0.92)
    door_pivot_l.parent = root
    bpy.context.collection.objects.link(door_pivot_l)

    door_pivot_r = bpy.data.objects.new("DoorPivot_R", None)
    door_pivot_r.location = (-0.425, 0.215, 0.92)
    door_pivot_r.parent = root
    bpy.context.collection.objects.link(door_pivot_r)

    # Left & right door leaves (0.415w x 0.022d x 1.66h)
    body_objs.append(create_box("DoorLeaf_L", (0.415, 0.022, 1.66), (-0.211, 0.008, 0.0), steel_mat, parent=door_pivot_l, bevel=0.004))
    body_objs.append(create_box("DoorLeaf_R", (0.415, 0.022, 1.66), (0.211, 0.008, 0.0), steel_mat, parent=door_pivot_r, bevel=0.004))
    # Center overlapping astragal strip on right door
    body_objs.append(create_box("CenterAstragal", (0.022, 0.008, 1.66), (0.418, 0.021, 0.0), steel_mat, parent=door_pivot_r, bevel=0.002))

    # 6 exterior barrel hinges (3 per side)
    for hz in (-0.62, 0.0, 0.62):
        body_objs.append(create_cyl(f"Hinge_L_{hz}", 0.010, 0.055, (0.006, 0.016, hz), hw_mat, parent=door_pivot_l, verts=16))
        body_objs.append(create_cyl(f"Hinge_R_{hz}", 0.010, 0.055, (-0.006, 0.016, hz), hw_mat, parent=door_pivot_r, verts=16))

    # Stamped ventilation louvers (upper & lower clusters on each door)
    for door_parent, lx in ((door_pivot_l, -0.21), (door_pivot_r, 0.21)):
        for cluster_z in (0.58, -0.58):
            for s in range(4):
                body_objs.append(
                    create_box(
                        f"Louver_{lx}_{cluster_z}_{s}",
                        (0.24, 0.008, 0.014),
                        (lx, 0.020, cluster_z + (s - 1.5) * 0.032),
                        steel_mat,
                        parent=door_parent,
                        bevel=0.002,
                        rot=(0.35, 0, 0),
                    )
                )

    # Smooth bent U-bar chrome D-handles + escutcheon plates
    for door_parent, hx, sign in ((door_pivot_l, -0.355, 1), (door_pivot_r, 0.355, -1)):
        body_objs.append(create_box(f"HandlePlate_{sign}", (0.030, 0.005, 0.16), (hx, 0.021, 0.02), hw_mat, parent=door_parent, bevel=0.002))
        pts = [
            (hx, 0.021, 0.075),
            (hx, 0.052, 0.075),
            (hx, 0.055, 0.065),
            (hx, 0.055, -0.025),
            (hx, 0.052, -0.035),
            (hx, 0.021, -0.035),
        ]
        body_objs.append(create_tube_along_points(f"HandleBar_{sign}", pts, 0.0065, hw_mat, parent=door_parent))

    # Rotating T-handle lock on right door
    body_objs.append(create_cyl("LockCylinder", 0.014, 0.016, (0.315, 0.024, 0.02), hw_mat, parent=door_pivot_r, rot=(1.5708, 0, 0), verts=20))
    body_objs.append(create_box("LockTHandle", (0.055, 0.012, 0.012), (0.315, 0.036, 0.02), hw_mat, parent=door_pivot_r, bevel=0.003))

    # Brass card label holders near top of both doors
    for door_parent, bx, tag in ((door_pivot_l, -0.21, "L"), (door_pivot_r, 0.21, "R")):
        body_objs.append(create_box(f"LabelHolder_{tag}", (0.088, 0.005, 0.044), (bx, 0.021, 0.40), brass_mat, parent=door_parent, bevel=0.001))

    # Stenciled unit nameplate on upper-left door (front-projected UV)
    create_box("CabinetTagPlate", (0.14, 0.004, 0.070), (-0.21, 0.022, 0.27), tag_mat, parent=door_pivot_l, bevel=0.0, uv_mode="front", smooth=False)
    for rx in (-0.272, -0.148):
        body_objs.append(create_uv_sphere(f"TagRivet_{rx}", 0.003, (rx, 0.024, 0.27), hw_mat, parent=door_pivot_l, segs=10, rings=6))

    bake_body_pbr(body_objs, "Prop_SteelCabinetBody", "SteelCabinetBody", tex_dir, temp_dir, res=bake_res)

    if ctx.get("do_render", True):
        setup_render(
            (-1.35, 1.95, 1.25),
            (0.0, 0.0, 0.90),
            os.path.join(ctx["out_previews"], "preview_SteelCabinet.png"),
            res=ctx["render_res"],
            samples=ctx["samples"],
        )
    if ctx.get("do_export", True):
        export_fbx(ctx["out_models"], "SteelCabinet.fbx")
