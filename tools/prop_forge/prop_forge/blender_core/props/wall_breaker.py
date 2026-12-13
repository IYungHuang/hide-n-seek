"""WallBreakerSwitch prop builder using orthographic PBR atlas."""

import math
import os
import bpy

from prop_forge.blender_core.geometry import (
    create_box,
    create_cyl,
    create_lathe,
    create_torus,
    create_uv_sphere,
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


def _wire_roughness_from_metallic_alpha(mat):
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    metal_node = next((n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image and "Metallic" in n.image.name), None)
    if bsdf and metal_node:
        inv = nt.nodes.new("ShaderNodeInvert")
        nt.links.new(metal_node.outputs["Alpha"], inv.inputs["Color"])
        nt.links.new(inv.outputs["Color"], bsdf.inputs["Roughness"])


def build(ctx):
    reset_scene()
    tex_dir = ctx["out_textures"]
    temp_dir = ctx["temp_dir"]
    bake_res = ctx["bake_res"]

    use_atlas = os.path.exists(os.path.join(tex_dir, "Prop_WallBreakerAtlas_Albedo.png"))

    if use_atlas:
        iron_mat = make_simple_tex_mat("WallBreakerAtlas", tex_dir, "Prop_WallBreakerAtlas", metallic=0.50, roughness=0.52)
        _wire_roughness_from_metallic_alpha(iron_mat)
        steel_mat = make_solid_mat("BrushedSteel", (0.48, 0.50, 0.52), metallic=0.86, roughness=0.34)
    else:
        iron_mat = make_weathered_shader(
            "CastIronBake",
            base_col=(0.085, 0.092, 0.098),
            rust_col=(0.34, 0.11, 0.04),
            base_rough=0.54,
            base_metal=0.45,
            bump_strength=0.18,
        )
        steel_mat = make_weathered_shader(
            "SteelBake",
            base_col=(0.30, 0.32, 0.34),
            rust_col=(0.28, 0.13, 0.06),
            base_rough=0.38,
            base_metal=0.78,
            bump_strength=0.10,
        )

    red_bakelite = make_solid_mat("RedBakelite", (0.45, 0.06, 0.05), metallic=0.04, roughness=0.32)
    plaque_mat = make_simple_tex_mat("BreakerPlaque", tex_dir, "Prop_BreakerPlaque", metallic=0.15, roughness=0.45)
    led_mat = make_solid_mat("BreakerLedMat", (0.18, 0.92, 0.32), metallic=0.0, roughness=0.18, emission=(0.18, 0.92, 0.32), emission_strength=3.2)

    root = bpy.data.objects.new("WallBreakerSwitchRoot", None)
    bpy.context.collection.objects.link(root)
    body_objs = []
    uv_mode = "none" if use_atlas else "smart"

    flange = create_box("BackFlange", (0.30, 0.016, 0.44), (0, -0.055, 0), iron_mat, parent=root, bevel=0.005, uv_mode=uv_mode)
    body_objs.append(flange)
    for sx in (-1, 1):
        for sz in (-1, 1):
            body_objs.append(create_cyl(f"MountEar_{sx}_{sz}", 0.024, 0.016, (sx * 0.125, -0.055, sz * 0.212), iron_mat, parent=root, rot=(math.pi / 2, 0, 0), verts=20))
            body_objs.append(create_cyl(f"MountBolt_{sx}_{sz}", 0.011, 0.026, (sx * 0.125, -0.046, sz * 0.212), steel_mat, parent=root, rot=(math.pi / 2, 0, 0), verts=6))

    box = create_box("CastIronBox", (0.275, 0.105, 0.375), (0, 0.005, 0), iron_mat, parent=root, bevel=0.012, uv_mode=uv_mode)
    rim = create_box("DoorGasketRim", (0.255, 0.014, 0.355), (0, 0.058, 0), iron_mat, parent=root, bevel=0.005, uv_mode=uv_mode)
    door = create_box("FrontDoorPlate", (0.236, 0.024, 0.336), (0, 0.070, 0), iron_mat, parent=root, bevel=0.008, uv_mode=uv_mode)
    body_objs.extend([box, rim, door])

    if use_atlas:
        project_box_atlas_uv(flange, 0.50, 0.75, 0.0, 1.0, axis="front")
        project_box_atlas_uv(box, 0.50, 0.75, 0.0, 1.0, axis="side")
        project_box_atlas_uv(rim, 0.02, 0.48, 0.02, 0.98, axis="front")
        project_box_atlas_uv(door, 0.02, 0.48, 0.02, 0.98, axis="front")

    for sx in (-1, 1):
        for sz in (-1, 1):
            body_objs.append(create_cyl(f"DoorBolt_{sx}_{sz}", 0.010, 0.016, (sx * 0.102, 0.082, sz * 0.148), steel_mat, parent=root, rot=(math.pi / 2, 0, 0), verts=6))

    for sz in (-0.095, 0.095):
        body_objs.append(create_cyl(f"HingeKnuckle_{sz}", 0.012, 0.042, (0.140, 0.055, sz), iron_mat, parent=root, verts=16))
        body_objs.append(create_cyl(f"HingePin_{sz}", 0.006, 0.052, (0.140, 0.055, sz), steel_mat, parent=root, verts=12))

    for sign, zc in ((1, 0.230), (-1, -0.230)):
        body_objs.append(create_cyl(f"Conduit_{sign}", 0.025, 0.085, (0, -0.005, zc), steel_mat, parent=root, verts=28))
        body_objs.append(create_cyl(f"ConduitNut_{sign}", 0.040, 0.026, (0, -0.005, sign * 0.205), steel_mat, parent=root, verts=6))
        for t in range(3):
            body_objs.append(create_torus(f"Thread_{sign}_{t}", 0.026, 0.0025, (0, -0.005, sign * (0.184 + t * 0.006)), steel_mat, parent=root, major_segs=24, minor_segs=8))

    body_objs.append(create_cyl("LedBezel", 0.027, 0.018, (0.0, 0.084, 0.095), iron_mat, parent=root, rot=(math.pi / 2, 0, 0), verts=24))
    create_uv_sphere("LedLens", 0.018, (0.0, 0.092, 0.095), led_mat, parent=root, scale=(1.0, 1.2, 1.0), segs=24, rings=14)
    body_objs.append(create_torus("LedCageRing", 0.023, 0.0026, (0.0, 0.098, 0.095), steel_mat, parent=root, rot=(math.pi / 2, 0, 0)))
    body_objs.append(create_torus("LedCageArcH", 0.023, 0.0024, (0.0, 0.092, 0.095), steel_mat, parent=root, rot=(0, 0, 0)))
    body_objs.append(create_torus("LedCageArcV", 0.023, 0.0024, (0.0, 0.092, 0.095), steel_mat, parent=root, rot=(0, math.pi / 2, 0)))

    create_box("HazardPlate", (0.175, 0.007, 0.088), (0.0, 0.085, -0.028), plaque_mat, parent=root, bevel=0.001, uv_mode="front", smooth=False)
    for rx in (-0.078, 0.078):
        for rz in (-0.064, 0.008):
            body_objs.append(create_uv_sphere(f"PlaqueRivet_{rx}_{rz}", 0.0035, (rx, 0.089, rz), steel_mat, parent=root, segs=10, rings=6))

    guard = create_box("SwitchGuardPlate", (0.026, 0.078, 0.145), (-0.142, 0.015, 0.01), iron_mat, parent=root, bevel=0.008, uv_mode=uv_mode)
    if use_atlas:
        project_box_atlas_uv(guard, 0.55, 0.70, 0.2, 0.8, axis="side")
    body_objs.append(guard)
    body_objs.append(create_cyl("SwitchArcRim", 0.048, 0.012, (-0.155, 0.015, 0.01), iron_mat, parent=root, rot=(0, math.pi / 2, 0), verts=24))

    pivot = bpy.data.objects.new("LeverPivot", None)
    pivot.location = (-0.145, 0.015, 0.01)
    pivot.parent = root
    bpy.context.collection.objects.link(pivot)

    body_objs.append(create_cyl("LeverHub", 0.024, 0.032, (-0.015, 0, 0), iron_mat, parent=pivot, rot=(0, math.pi / 2, 0), verts=24))
    body_objs.append(create_cyl("LeverArm", 0.0085, 0.125, (-0.028, 0.045, 0.045), steel_mat, parent=pivot, rot=(-math.pi / 4, 0, 0), verts=16))
    grip_profile = [(0.0, 0.0), (0.013, 0.0), (0.016, 0.015), (0.018, 0.062), (0.014, 0.074), (0.006, 0.078), (0.0, 0.079)]
    create_lathe("LeverGrip", grip_profile, 24, (-0.028, 0.070, 0.070), red_bakelite, parent=pivot, rot=(-math.pi / 4, 0, 0))

    if not use_atlas:
        bake_body_pbr(body_objs, "Prop_WallBreakerBody", "WallBreakerBody", tex_dir, temp_dir, res=bake_res)

    if ctx.get("do_render", True):
        setup_render(
            (-0.38, 0.56, 0.18),
            (0.0, 0.02, 0.0),
            os.path.join(ctx["out_previews"], "preview_WallBreakerSwitch.png"),
            res=ctx["render_res"],
            samples=ctx["samples"],
        )
    if ctx.get("do_export", True):
        export_fbx(ctx["out_models"], "WallBreakerSwitch.fbx")
