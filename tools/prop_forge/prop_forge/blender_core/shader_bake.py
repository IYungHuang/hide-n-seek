"""Cycles weathered shader construction and multi-pass PBR baking."""

import os
import bpy


def load_image_cached(tex_dir, filename, colorspace="sRGB"):
    path = os.path.join(tex_dir, filename)
    if not os.path.exists(path):
        return None
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = colorspace
    return img


def make_simple_tex_mat(name, tex_dir, tex_prefix, metallic=0.1, roughness=0.45, emission=None, emission_strength=1.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness

    albedo_img = load_image_cached(tex_dir, f"{tex_prefix}_Albedo.png", "sRGB")
    normal_img = load_image_cached(tex_dir, f"{tex_prefix}_Normal.png", "Non-Color")
    metal_img = load_image_cached(tex_dir, f"{tex_prefix}_Metallic.png", "Non-Color")

    if albedo_img:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = albedo_img
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if normal_img:
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = normal_img
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = 0.85
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if metal_img:
        tm = nt.nodes.new("ShaderNodeTexImage")
        tm.image = metal_img
        nt.links.new(tm.outputs["Color"], bsdf.inputs["Metallic"])
    if emission is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def make_solid_mat(name, base_color, metallic=0.0, roughness=0.5, emission=None, emission_strength=2.0, transmission=0.0, ior=1.5):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Transmission Weight" in bsdf.inputs and transmission > 0.0:
        bsdf.inputs["Transmission Weight"].default_value = transmission
        bsdf.inputs["IOR"].default_value = ior
    if emission is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def make_weathered_shader(name, base_col, rust_col, base_rough=0.48, base_metal=0.25, bump_strength=0.14):
    """Cycles procedural shader with softened AO crevices, sand-cast pitting, and vertical rust/oil streaks."""
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    texcoord = nt.nodes.new("ShaderNodeTexCoord")

    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.samples = 16
    ao.inputs["Distance"].default_value = 0.018

    noise_macro = nt.nodes.new("ShaderNodeTexNoise")
    noise_macro.inputs["Scale"].default_value = 9.0
    noise_macro.inputs["Detail"].default_value = 6.0
    noise_macro.inputs["Roughness"].default_value = 0.6
    nt.links.new(texcoord.outputs["Object"], noise_macro.inputs["Vector"])

    noise_pit = nt.nodes.new("ShaderNodeTexNoise")
    noise_pit.inputs["Scale"].default_value = 85.0
    noise_pit.inputs["Detail"].default_value = 8.0
    noise_pit.inputs["Roughness"].default_value = 0.7
    nt.links.new(texcoord.outputs["Object"], noise_pit.inputs["Vector"])

    mapping_streak = nt.nodes.new("ShaderNodeMapping")
    mapping_streak.inputs["Scale"].default_value = (14.0, 14.0, 2.2)
    nt.links.new(texcoord.outputs["Object"], mapping_streak.inputs["Vector"])
    noise_streak = nt.nodes.new("ShaderNodeTexNoise")
    noise_streak.inputs["Scale"].default_value = 1.8
    noise_streak.inputs["Detail"].default_value = 5.0
    nt.links.new(mapping_streak.outputs["Vector"], noise_streak.inputs["Vector"])

    streak_ramp = nt.nodes.new("ShaderNodeValToRGB")
    streak_ramp.color_ramp.elements[0].position = 0.55
    streak_ramp.color_ramp.elements[0].color = (0, 0, 0, 1)
    streak_ramp.color_ramp.elements[1].position = 0.74
    streak_ramp.color_ramp.elements[1].color = (1, 1, 1, 1)
    nt.links.new(noise_streak.outputs["Fac"], streak_ramp.inputs["Fac"])

    base_dark = (base_col[0] * 0.72, base_col[1] * 0.72, base_col[2] * 0.72, 1.0)
    mix_macro = nt.nodes.new("ShaderNodeMix")
    mix_macro.data_type = "RGBA"
    mix_macro.inputs[6].default_value = (*base_col, 1.0)
    mix_macro.inputs[7].default_value = base_dark
    nt.links.new(noise_macro.outputs["Fac"], mix_macro.inputs[0])

    mix_ao = nt.nodes.new("ShaderNodeMix")
    mix_ao.data_type = "RGBA"
    mix_ao.inputs[6].default_value = (base_col[0] * 0.58, base_col[1] * 0.58, base_col[2] * 0.58, 1.0)
    nt.links.new(ao.outputs["AO"], mix_ao.inputs[0])
    nt.links.new(mix_macro.outputs[2], mix_ao.inputs[7])

    mix_rust = nt.nodes.new("ShaderNodeMix")
    mix_rust.data_type = "RGBA"
    mix_rust.inputs[7].default_value = (*rust_col, 1.0)
    nt.links.new(streak_ramp.outputs["Color"], mix_rust.inputs[0])
    nt.links.new(mix_ao.outputs[2], mix_rust.inputs[6])
    nt.links.new(mix_rust.outputs[2], bsdf.inputs["Base Color"])

    metal_rust = nt.nodes.new("ShaderNodeMix")
    metal_rust.data_type = "FLOAT"
    metal_rust.inputs[2].default_value = base_metal
    metal_rust.inputs[3].default_value = 0.05
    nt.links.new(streak_ramp.outputs["Color"], metal_rust.inputs[0])
    nt.links.new(metal_rust.outputs[0], bsdf.inputs["Metallic"])

    rough_rust = nt.nodes.new("ShaderNodeMix")
    rough_rust.data_type = "FLOAT"
    rough_rust.inputs[2].default_value = base_rough
    rough_rust.inputs[3].default_value = 0.85
    nt.links.new(streak_ramp.outputs["Color"], rough_rust.inputs[0])
    nt.links.new(rough_rust.outputs[0], bsdf.inputs["Roughness"])

    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = bump_strength
    bump.inputs["Distance"].default_value = 0.004
    nt.links.new(noise_pit.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


def bake_body_pbr(objects, out_prefix, final_mat_name, tex_dir, temp_dir, res=1024):
    """Pack shared UV atlas across `objects`, bake Albedo/Normal/Roughness/Metallic via Cycles, and assign baked PBR mat."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=66.0, island_margin=0.008)
    bpy.ops.object.mode_set(mode="OBJECT")

    dups = []
    for o in objects:
        d = o.copy()
        d.data = o.data.copy()
        bpy.context.collection.objects.link(d)
        d.matrix_world = o.matrix_world.copy()
        d.parent = None
        dups.append(d)

    bpy.ops.object.select_all(action="DESELECT")
    for d in dups:
        d.select_set(True)
    bpy.context.view_layer.objects.active = dups[0]
    if len(dups) > 1:
        bpy.ops.object.join()
    target = bpy.context.active_object
    target.name = "TempBakeTarget"

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False

    albedo_img = bpy.data.images.new(f"{out_prefix}_Albedo", width=res, height=res, alpha=False)
    albedo_img.colorspace_settings.name = "sRGB"
    normal_img = bpy.data.images.new(f"{out_prefix}_Normal", width=res, height=res, alpha=False)
    normal_img.colorspace_settings.name = "Non-Color"
    rough_img = bpy.data.images.new(f"{out_prefix}_Rough", width=res, height=res, alpha=False)
    rough_img.colorspace_settings.name = "Non-Color"
    metal_img = bpy.data.images.new(f"{out_prefix}_Metal", width=res, height=res, alpha=False)
    metal_img.colorspace_settings.name = "Non-Color"

    bake_nodes = []
    for slot in target.material_slots:
        if slot.material and slot.material.use_nodes:
            nt = slot.material.node_tree
            node = nt.nodes.new("ShaderNodeTexImage")
            node.location = (300, 300)
            nt.nodes.active = node
            bake_nodes.append((nt, node))

    def run_bake(img, bake_type, **kwargs):
        for nt, node in bake_nodes:
            node.image = img
            nt.nodes.active = node
        bpy.ops.object.select_all(action="DESELECT")
        target.select_set(True)
        bpy.context.view_layer.objects.active = target
        bpy.ops.object.bake(type=bake_type, use_clear=True, margin=4, **kwargs)

    # Disconnect Metallic temporarily so DIFFUSE COLOR bake captures un-darkened Albedo
    saved_metal_links = []
    for slot in target.material_slots:
        m = slot.material
        if m and m.use_nodes:
            nt = m.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf:
                if bsdf.inputs["Metallic"].is_linked:
                    src_sock = bsdf.inputs["Metallic"].links[0].from_socket
                    saved_metal_links.append((nt, bsdf, src_sock))
                    nt.links.remove(bsdf.inputs["Metallic"].links[0])
                bsdf.inputs["Metallic"].default_value = 0.0

    run_bake(albedo_img, "DIFFUSE", pass_filter={"COLOR"})
    albedo_path = os.path.join(tex_dir, f"{out_prefix}_Albedo.png")
    albedo_img.filepath_raw = albedo_path
    albedo_img.file_format = "PNG"
    albedo_img.save()

    for nt, bsdf, src_sock in saved_metal_links:
        nt.links.new(src_sock, bsdf.inputs["Metallic"])

    run_bake(normal_img, "NORMAL", normal_space="TANGENT")
    normal_path = os.path.join(tex_dir, f"{out_prefix}_Normal.png")
    normal_img.filepath_raw = normal_path
    normal_img.file_format = "PNG"
    normal_img.save()

    run_bake(rough_img, "ROUGHNESS")
    rough_tmp = os.path.join(temp_dir, f"{out_prefix}_RoughTmp.png")
    rough_img.filepath_raw = rough_tmp
    rough_img.file_format = "PNG"
    rough_img.save()

    for slot in target.material_slots:
        m = slot.material
        if m and m.use_nodes:
            nt = m.node_tree
            out = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"), None)
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if out and bsdf and bsdf.inputs["Metallic"].is_linked:
                src_socket = bsdf.inputs["Metallic"].links[0].from_socket
                nt.links.new(src_socket, out.inputs["Surface"])

    run_bake(metal_img, "EMIT")
    metal_tmp = os.path.join(temp_dir, f"{out_prefix}_MetalTmp.png")
    metal_img.filepath_raw = metal_tmp
    metal_img.file_format = "PNG"
    metal_img.save()

    bpy.data.objects.remove(target, do_unlink=True)
    for img in (albedo_img, normal_img, rough_img, metal_img):
        bpy.data.images.remove(img)

    baked_mat = make_simple_tex_mat(final_mat_name, tex_dir, out_prefix, metallic=0.5, roughness=0.45)
    nt = baked_mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    m_img = bpy.data.images.load(metal_tmp, check_existing=False)
    m_img.colorspace_settings.name = "Non-Color"
    tm = nt.nodes.new("ShaderNodeTexImage")
    tm.image = m_img
    nt.links.new(tm.outputs["Color"], bsdf.inputs["Metallic"])

    r_img = bpy.data.images.load(rough_tmp, check_existing=False)
    r_img.colorspace_settings.name = "Non-Color"
    tr = nt.nodes.new("ShaderNodeTexImage")
    tr.image = r_img
    nt.links.new(tr.outputs["Color"], bsdf.inputs["Roughness"])

    for o in objects:
        o.data.materials.clear()
        o.data.materials.append(baked_mat)
    print(f"Baked {out_prefix} -> {albedo_path}, {normal_path}")
