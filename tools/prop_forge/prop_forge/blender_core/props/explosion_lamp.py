"""ExplosionProofLamp prop builder using orthographic PBR atlas."""

import math
import os
import bpy

from prop_forge.blender_core.geometry import (
    create_box,
    create_cyl,
    create_lathe,
    create_torus,
    create_tube_along_points,
    create_uv_sphere,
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

    use_atlas = os.path.exists(os.path.join(tex_dir, "Prop_LampMetalAtlas_Albedo.png"))

    if use_atlas:
        alum_mat = make_simple_tex_mat("LampMetalAtlas", tex_dir, "Prop_LampMetalAtlas", metallic=0.80, roughness=0.40)
        _wire_roughness_from_metallic_alpha(alum_mat)
        cage_mat = alum_mat
    else:
        alum_mat = make_weathered_shader(
            "AlumBake",
            base_col=(0.48, 0.50, 0.52),
            rust_col=(0.24, 0.19, 0.14),
            base_rough=0.42,
            base_metal=0.78,
            bump_strength=0.14,
        )
        cage_mat = make_weathered_shader(
            "CageBake",
            base_col=(0.38, 0.40, 0.42),
            rust_col=(0.30, 0.16, 0.07),
            base_rough=0.38,
            base_metal=0.82,
            bump_strength=0.10,
        )

    tag_mat = make_simple_tex_mat("LampTag", tex_dir, "Prop_LampTag", metallic=0.75, roughness=0.38)
    glass_mat = make_solid_mat("BulbGlass", (0.98, 0.94, 0.86), metallic=0.0, roughness=0.08, transmission=0.92, ior=1.52)
    filament_mat = make_solid_mat("InnerFilament", (1.0, 0.72, 0.30), metallic=0.0, roughness=0.2, emission=(1.0, 0.72, 0.30), emission_strength=18.0)

    root = bpy.data.objects.new("ExplosionProofLampRoot", None)
    bpy.context.collection.objects.link(root)
    body_objs = []

    cap_profile = [
        (0.0, 0.0),
        (0.115, 0.0),
        (0.115, -0.020),
        (0.068, -0.024),
        (0.065, -0.062),
        (0.088, -0.072),
        (0.092, -0.095),
        (0.092, -0.145),
        (0.108, -0.152),
        (0.108, -0.168),
        (0.075, -0.168),
        (0.0, -0.168),
    ]
    body_objs.append(create_lathe("BallastHousing", cap_profile, 48, (0, 0, 0), alum_mat, parent=root))
    body_objs.append(create_cyl("SideConduitNut", 0.021, 0.036, (0.072, 0, -0.044), alum_mat, parent=root, rot=(0, math.pi / 2, 0), verts=6))

    for i in range(16):
        ang = i * (2.0 * math.pi / 16.0)
        ca, sa = math.cos(ang), math.sin(ang)
        body_objs.append(create_box(
            f"RadialFin_{i}",
            (0.024, 0.008, 0.068),
            (ca * 0.094, sa * 0.094, -0.114),
            alum_mat,
            parent=root,
            bevel=0.002,
            rot=(0, 0, ang),
        ))

    create_box("LampTagPlate", (0.046, 0.003, 0.023), (0.0, 0.109, -0.158), tag_mat, parent=root, bevel=0.0, uv_mode="front", smooth=False)

    for sx in (-1, 1):
        body_objs.append(create_box(f"LatchLug_{sx}", (0.028, 0.020, 0.034), (sx * 0.115, 0, -0.158), alum_mat, parent=root, bevel=0.003))
        body_objs.append(create_cyl(f"LatchBolt_{sx}", 0.0045, 0.044, (sx * 0.120, 0, -0.152), cage_mat, parent=root, verts=12))
        body_objs.append(create_box(f"WingNut_{sx}", (0.020, 0.004, 0.010), (sx * 0.120, 0, -0.134), cage_mat, parent=root, bevel=0.001))

    glass_profile = [
        (0.0, -0.168),
        (0.072, -0.168),
        (0.072, -0.265),
        (0.066, -0.295),
        (0.050, -0.318),
        (0.026, -0.330),
        (0.0, -0.334),
    ]
    create_lathe("BulbGlass", glass_profile, 48, (0, 0, 0), glass_mat, parent=root, flute_amp=0.026, flute_count=32)
    create_uv_sphere("InnerFilament", 0.024, (0, 0, -0.245), filament_mat, parent=root, scale=(0.8, 0.8, 1.5), segs=20, rings=12)

    for rz, rr in ((-0.175, 0.092), (-0.248, 0.092), (-0.318, 0.080), (-0.352, 0.042)):
        body_objs.append(create_torus(f"CageRing_{rz}", rr, 0.0042, (0, 0, rz), cage_mat, parent=root))

    for i in range(8):
        ang = i * (2.0 * math.pi / 8.0)
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [
            (ca * 0.092, sa * 0.092, -0.168),
            (ca * 0.092, sa * 0.092, -0.255),
            (ca * 0.088, sa * 0.088, -0.295),
            (ca * 0.080, sa * 0.080, -0.318),
            (ca * 0.064, sa * 0.064, -0.338),
            (ca * 0.042, sa * 0.042, -0.352),
        ]
        body_objs.append(create_tube_along_points(f"CageBar_{i}", pts, 0.0042, cage_mat, parent=root))

    if not use_atlas:
        bake_body_pbr(body_objs, "Prop_LampBody", "LampBody", tex_dir, temp_dir, res=bake_res)

    if ctx.get("do_render", True):
        setup_render(
            (0.44, 0.44, -0.08),
            (0.0, 0.0, -0.18),
            os.path.join(ctx["out_previews"], "preview_ExplosionProofLamp.png"),
            res=ctx["render_res"],
            samples=ctx["samples"],
        )
    if ctx.get("do_export", True):
        export_fbx(ctx["out_models"], "ExplosionProofLamp.fbx")
