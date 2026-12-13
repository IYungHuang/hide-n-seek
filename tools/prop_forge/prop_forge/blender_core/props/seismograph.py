"""SeismographConsole prop builder using orthographic PBR atlas."""

import math
import os
import bpy

from prop_forge.blender_core.geometry import (
    create_box,
    create_cyl,
    create_torus,
    create_tube_along_points,
    project_box_atlas_uv,
    project_front_uv,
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

    use_atlas = os.path.exists(os.path.join(tex_dir, "Prop_SeismographAtlas_Albedo.png"))

    if use_atlas:
        olive_mat = make_simple_tex_mat("SeismographAtlas", tex_dir, "Prop_SeismographAtlas", metallic=0.22, roughness=0.52)
        _wire_roughness_from_metallic_alpha(olive_mat)
        steel_mat = make_solid_mat("BrushedSteel", (0.48, 0.50, 0.52), metallic=0.86, roughness=0.34)
        brass_mat = make_solid_mat("Brass", (0.74, 0.56, 0.20), metallic=0.88, roughness=0.28)
    else:
        olive_mat = make_weathered_shader(
            "OliveBake",
            base_col=(0.13, 0.19, 0.11),
            rust_col=(0.20, 0.11, 0.05),
            base_rough=0.46,
            base_metal=0.14,
            bump_strength=0.10,
        )
        steel_mat = make_weathered_shader(
            "ConsoleSteelBake",
            base_col=(0.34, 0.36, 0.38),
            rust_col=(0.28, 0.14, 0.06),
            base_rough=0.35,
            base_metal=0.80,
            bump_strength=0.08,
        )
        brass_mat = make_weathered_shader(
            "BrassBake",
            base_col=(0.74, 0.56, 0.18),
            rust_col=(0.36, 0.27, 0.10),
            base_rough=0.28,
            base_metal=0.88,
            bump_strength=0.06,
        )

    dark_panel = make_solid_mat("DarkPanel", (0.05, 0.055, 0.06), metallic=0.18, roughness=0.62)
    paper = make_simple_tex_mat("SeismicPaper", tex_dir, "Prop_SeismicPaper", metallic=0.0, roughness=0.85)
    dial_mat = make_simple_tex_mat("SeismicDial", tex_dir, "Prop_SeismicDial", metallic=0.20, roughness=0.35)
    header_mat = make_simple_tex_mat("SeismicHeader", tex_dir, "Prop_SeismicHeader", metallic=0.20, roughness=0.45)
    led_mat = make_solid_mat("AlertLampMat", (0.85, 0.16, 0.14), metallic=0.0, roughness=0.20, emission=(0.85, 0.16, 0.14), emission_strength=3.0)

    root = bpy.data.objects.new("SeismographConsoleRoot", None)
    bpy.context.collection.objects.link(root)
    body_objs = []
    uv_mode = "cube" if use_atlas else "smart"

    cbase = create_box("ConsoleBase", (0.64, 0.42, 0.13), (0, 0.02, 0.065), olive_mat, parent=root, bevel=0.008, uv_mode=uv_mode)
    cback = create_box("ConsoleBack", (0.64, 0.22, 0.27), (0, -0.08, 0.265), olive_mat, parent=root, bevel=0.008, uv_mode=uv_mode)
    body_objs.extend([cbase, cback])

    for sx in (-1, 1):
        body_objs.append(create_box(f"CornerBracketTop_{sx}", (0.044, 0.044, 0.048), (sx * 0.302, -0.172, 0.380), steel_mat, parent=root, bevel=0.003))
        body_objs.append(create_box(f"CornerBracketFront_{sx}", (0.044, 0.044, 0.048), (sx * 0.302, 0.212, 0.022), steel_mat, parent=root, bevel=0.003))
        body_objs.append(create_torus(f"SideHandle_{sx}", 0.040, 0.0055, (sx * 0.324, -0.02, 0.16), steel_mat, parent=root, rot=(0, math.pi / 2, 0)))
        for lz in (0.24, 0.265, 0.29):
            body_objs.append(create_box(f"Louver_{sx}_{lz}", (0.008, 0.095, 0.010), (sx * 0.322, -0.08, lz), steel_mat, parent=root, bevel=0.001))

    create_box("DarkFacePanel", (0.576, 0.024, 0.245), (0, 0.06, 0.21), dark_panel, parent=root, bevel=0.004, rot=(0.45, 0, 0))
    create_box("HeaderPlaque", (0.24, 0.004, 0.060), (0, 0.032, 0.345), header_mat, parent=root, bevel=0.0, uv_mode="front", smooth=False)

    body_objs.append(create_cyl("AlertLampBase", 0.042, 0.018, (0.0, -0.08, 0.408), steel_mat, parent=root, verts=28))
    create_cyl("AlertLamp", 0.025, 0.050, (0.0, -0.08, 0.438), led_mat, parent=root, verts=24)
    body_objs.append(create_torus("AlertCageRing", 0.034, 0.0028, (0.0, -0.08, 0.448), steel_mat, parent=root))
    for i in range(4):
        ang = i * (math.pi / 2.0) + math.pi / 4.0
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [(ca * 0.034, -0.08 + sa * 0.034, 0.415), (ca * 0.034, -0.08 + sa * 0.034, 0.460), (ca * 0.018, -0.08 + sa * 0.018, 0.478), (0.0, -0.08, 0.484)]
        body_objs.append(create_tube_along_points(f"AlertCageBar_{i}", pts, 0.0026, steel_mat, parent=root))

    dial_rot = (-math.pi / 2.0 + 0.45, 0, 0)
    for i, z_p in enumerate((0.055, -0.040)):
        dx = 0.185
        dy = 0.06 + 0.015 * 0.9004 - z_p * 0.4350
        dz = 0.21 + 0.015 * 0.4350 + z_p * 0.9004
        gf = create_cyl(f"GaugeFace_{i}", 0.038, 0.010, (dx, dy, dz), dial_mat, parent=root, rot=dial_rot, verts=36, uv_mode="none")
        bpy.context.view_layer.objects.active = gf
        bpy.ops.object.transform_apply(rotation=True)
        project_front_uv(gf)
        body_objs.append(create_torus(f"GaugeBezel_{i}", 0.040, 0.0055, (dx, dy + 0.004, dz + 0.002), brass_mat, parent=root, rot=dial_rot, major_segs=36, minor_segs=12))

    drum_pivot = bpy.data.objects.new("PaperDrum", None)
    drum_pivot.location = (-0.09, 0.095, 0.225)
    drum_pivot.parent = root
    bpy.context.collection.objects.link(drum_pivot)
    create_cyl("DrumCylinder", 0.068, 0.24, (0, 0, 0), paper, parent=drum_pivot, rot=(0, math.pi / 2, 0), verts=48, uv_mode="drum")
    body_objs.append(create_cyl("DrumEndCap_L", 0.072, 0.014, (-0.126, 0, 0), brass_mat, parent=drum_pivot, rot=(0, math.pi / 2, 0), verts=36))
    body_objs.append(create_cyl("DrumEndCap_R", 0.072, 0.014, (0.126, 0, 0), brass_mat, parent=drum_pivot, rot=(0, math.pi / 2, 0), verts=36))
    body_objs.append(create_cyl("DrumGearKnob", 0.030, 0.024, (-0.145, 0, 0), brass_mat, parent=drum_pivot, rot=(0, math.pi / 2, 0), verts=28))

    body_objs.append(create_box("DrumBracket_L", (0.014, 0.08, 0.09), (-0.225, 0.09, 0.245), brass_mat, parent=root, bevel=0.002))
    body_objs.append(create_box("DrumBracket_R", (0.014, 0.08, 0.09), (0.045, 0.09, 0.245), brass_mat, parent=root, bevel=0.002))
    body_objs.append(create_cyl("GuideRail_Top", 0.0055, 0.28, (-0.09, 0.11, 0.305), steel_mat, parent=root, rot=(0, math.pi / 2, 0), verts=16))
    body_objs.append(create_cyl("GuideRail_Bot", 0.0055, 0.28, (-0.09, 0.125, 0.285), steel_mat, parent=root, rot=(0, math.pi / 2, 0), verts=16))

    stylus = bpy.data.objects.new("StylusPivot", None)
    stylus.location = (-0.09, 0.12, 0.295)
    stylus.parent = root
    bpy.context.collection.objects.link(stylus)
    body_objs.append(create_box("StylusCarriage", (0.028, 0.028, 0.032), (0, 0, 0), brass_mat, parent=stylus, bevel=0.002))
    body_objs.append(create_cyl("StylusNeedle", 0.0028, 0.085, (0, 0.035, -0.025), brass_mat, parent=stylus, rot=(0.65, 0, 0), verts=12))

    ctrl_y = 0.06 + 0.018 * 0.9004 - (-0.092) * 0.4350
    ctrl_z = 0.21 + 0.018 * 0.4350 + (-0.092) * 0.9004
    for kx in (-0.21, -0.15, -0.03, 0.03, 0.09):
        body_objs.append(create_cyl(f"Knob_{kx}", 0.011, 0.018, (kx, ctrl_y, ctrl_z), steel_mat, parent=root, rot=dial_rot, verts=20))
    for tx in (0.14, 0.18):
        body_objs.append(create_cyl(f"Toggle_{tx}", 0.0038, 0.022, (tx, ctrl_y + 0.004, ctrl_z + 0.002), steel_mat, parent=root, rot=dial_rot, verts=12))

    if not use_atlas:
        bake_body_pbr(body_objs, "Prop_SeismographBody", "SeismographBody", tex_dir, temp_dir, res=bake_res)

    if ctx.get("do_render", True):
        setup_render(
            (-0.62, 0.85, 0.62),
            (0.0, 0.02, 0.22),
            os.path.join(ctx["out_previews"], "preview_SeismographConsole.png"),
            res=ctx["render_res"],
            samples=ctx["samples"],
        )
    if ctx.get("do_export", True):
        export_fbx(ctx["out_models"], "SeismographConsole.fbx")
