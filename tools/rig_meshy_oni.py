#!/usr/bin/env python3
"""
Imports the high-resolution Meshy Heavy Oni mesh, scales it to 2.15m height,
aligns the Humanoid Armature to its joints, binds it with Automatic Weights,
and makes each armor plate rigid on the bone of its body segment (see rigidify_armor).
"""
import os
import bpy
import math
import numpy as np
from mathutils import Vector, Matrix, Euler

MESHY_FBX = "/Users/appgongyong/Downloads/Meshy_AI_Rustbound_Juggernaut_20261027_texture_fbx/Meshy_AI_Rustbound_Juggernaut_20261027_texture.fbx"
OUT_RIGGED_FBX = os.path.abspath("Assets/Art/Characters/HeavyOni.fbx")
HELMET_BOTTOM = 1.56  # lowest point of the helmet and mask, above the ring collar
# Share of the head bone's turn the helmet takes. The clips turn the head up to 74 degrees against the chest (roar) and
# hold it 30 degrees down while walking; a helmet on a ring collar cannot, so it follows only part of that.
HELMET_HEAD_SHARE = 0.4
COLLAR_BOTTOM = 1.45  # top edge of the chest plate, under the ring collar
# Behind this (m, +y is the back) and above BACK_GEAR_BOTTOM everything is the back tanks and their hoses, carried by the Chest.
# At hip height the body ends by y 0.3 and the tanks start past 0.5 (a gap with almost no vertices between); the automatic
# weights gave the tanks' lower ends mostly to the thighs (up to 0.5), so they stretched with each stride (2026-11-03).
BACK_GEAR_Y = 0.30
BACK_GEAR_BOTTOM = 0.80
# |x| (m) over which the Head and Neck weights fade out sideways: the head column ends at 0.42 (rigidify_armor).
SHOULDER_HEAD_FADE = (0.36, 0.42)
MESHY_METALLIC = MESHY_FBX.replace(".fbx", "_metallic.png")
BLEND_OUT = os.path.expanduser("~/Downloads/3d準備/oni/HeavyOni_Meshy_Rigged.blend")

def setup_material(mesh_obj):
    tex_dir = os.path.abspath("Assets/Art/Characters/Textures")
    albedo_p = os.path.join(tex_dir, "HeavyOni_Albedo.png")
    normal_p = os.path.join(tex_dir, "HeavyOni_Normal.png")
    metallic_p = os.path.join(tex_dir, "HeavyOni_Metallic.png")
    emission_p = os.path.join(tex_dir, "HeavyOni_Emission.png")

    mat = bpy.data.materials.new(name="Mat_HeavyOni")
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")

    if os.path.exists(albedo_p):
        tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
        tex.image = bpy.data.images.load(albedo_p)
        mat.node_tree.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])

    if os.path.exists(normal_p):
        norm_tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
        norm_tex.image = bpy.data.images.load(normal_p)
        norm_tex.image.colorspace_settings.name = 'Non-Color'
        norm_node = mat.node_tree.nodes.new('ShaderNodeNormalMap')
        mat.node_tree.links.new(norm_tex.outputs['Color'], norm_node.inputs['Color'])
        mat.node_tree.links.new(norm_node.outputs['Normal'], bsdf.inputs['Normal'])

    if os.path.exists(metallic_p):
        met_tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
        met_tex.image = bpy.data.images.load(metallic_p)
        met_tex.image.colorspace_settings.name = 'Non-Color'
        mat.node_tree.links.new(met_tex.outputs['Color'], bsdf.inputs['Metallic'])

    if os.path.exists(emission_p):
        e_tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
        e_tex.image = bpy.data.images.load(emission_p)
        if 'Emission Color' in bsdf.inputs:
            mat.node_tree.links.new(e_tex.outputs['Color'], bsdf.inputs['Emission Color'])
            bsdf.inputs['Emission Strength'].default_value = 2.5
        elif 'Emission' in bsdf.inputs:
            mat.node_tree.links.new(e_tex.outputs['Color'], bsdf.inputs['Emission'])

    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)
    print("Assigned PBR material to mesh.")

def rigidify_armor(mesh_obj):
    """
    Metal plates (told apart from the cloth suit by the Meshy metallic map) take one rigid weight from the body segment
    they sit on; the cloth between them keeps the automatic weights, smoothed, so it stretches instead of the plates.
    Segments follow the visible plate seams, never a bone pivot: helmet -> Head, the ring collar under it blends from
    Head to Chest by height (it is where the head turns), chest plate and back tanks -> Chest, belly plate -> Spine, groin -> Hips, pauldrons half Shoulder / half UpperArm, limbs by their own bone.
    A thin band where two segments meet is smoothed too, so no plate edge tears.
    """
    mesh = mesh_obj.data
    n = len(mesh.vertices)
    names = [g.name for g in mesh_obj.vertex_groups]
    bone = {name: i for i, name in enumerate(names)}

    co = np.zeros(n * 3, dtype=np.float32)
    mesh.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    edges = np.zeros(len(mesh.edges) * 2, dtype=np.int32)
    mesh.edges.foreach_get("vertices", edges)
    edges = edges.reshape(-1, 2)

    auto = np.zeros((n, len(names)), dtype=np.float32)
    for v in mesh.vertices:
        for g in v.groups:
            auto[v.index, g.group] = g.weight
    auto /= np.maximum(auto.sum(1, keepdims=True), 1e-6)

    def smooth(values, fixed=None, target=None, iterations=1):
        degree = np.bincount(edges.ravel(), minlength=n).astype(np.float32)
        if values.ndim == 2:
            degree = degree[:, None]
        for _ in range(iterations):
            acc = values.copy()
            np.add.at(acc, edges[:, 0], values[edges[:, 1]])
            np.add.at(acc, edges[:, 1], values[edges[:, 0]])
            values = acc / (degree + 1)
            if fixed is not None:
                values = np.where(fixed[:, None], target, values)
        return values

    # Metal or cloth: the metallic map at each vertex's UVs, averaged over a few rings so rust spots do not count as cloth.
    image = bpy.data.images.load(MESHY_METALLIC, check_existing=True)
    image.colorspace_settings.name = "Non-Color"
    width, height = image.size
    pixels = np.array(image.pixels[:], dtype=np.float32).reshape(height, width, image.channels)[:, :, 0]
    uvs = np.zeros(len(mesh.loops) * 2, dtype=np.float32)
    mesh.uv_layers.active.data.foreach_get("uv", uvs)
    uvs = uvs.reshape(-1, 2)
    loop_vertex = np.zeros(len(mesh.loops), dtype=np.int32)
    mesh.loops.foreach_get("vertex_index", loop_vertex)
    px = np.clip((uvs[:, 0] % 1) * width, 0, width - 1).astype(int)
    py = np.clip((uvs[:, 1] % 1) * height, 0, height - 1).astype(int)
    metallic = np.zeros(n)
    count = np.zeros(n)
    np.add.at(metallic, loop_vertex, pixels[py, px])
    np.add.at(count, loop_vertex, 1)
    metal = smooth(metallic / np.maximum(count, 1), iterations=4) > 0.27

    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    dominant = np.array(names)[auto.argmax(1)]
    # The helmet sits on a ring collar (z 1.45-1.56) above the chest plate: the helmet turns with the head, the collar
    # twists between head and chest, the chest plate below it never follows the head.
    head_column = (np.abs(x) < 0.42) & (y < 0.22)  # in front of the back tanks
    helmet = head_column & (z >= HELMET_BOTTOM)
    collar = head_column & (z >= COLLAR_BOTTOM) & ~helmet
    torso = {"Hips", "Spine", "Chest", "Neck", "Head"}

    target = np.zeros_like(auto)
    for i in range(n):
        d = dominant[i]
        if helmet[i]:
            pick = {"Head": HELMET_HEAD_SHARE, "Chest": 1.0 - HELMET_HEAD_SHARE}
        elif collar[i]:
            up = (z[i] - COLLAR_BOTTOM) / (HELMET_BOTTOM - COLLAR_BOTTOM) * HELMET_HEAD_SHARE
            pick = {"Head": up, "Chest": 1.0 - up}
        elif y[i] >= BACK_GEAR_Y and z[i] >= BACK_GEAR_BOTTOM:
            pick = {"Chest": 1.0}  # back tanks and hoses, whatever bone the automatic weights favoured
        elif d in torso or (d.endswith("Shoulder") and abs(x[i]) < 0.46):
            if z[i] >= 1.22 or (y[i] > 0.15 and z[i] > 0.9):
                pick = {"Chest": 1.0}  # chest plate, back tanks
            elif z[i] >= 0.93:
                pick = {"Spine": 1.0}  # belly plate
            else:
                pick = {"Hips": 1.0}
        elif d.endswith("Shoulder"):
            pick = {d: 0.5, d[:-len("Shoulder")] + "UpperArm": 0.5}  # pauldron rides between shoulder and arm
        else:
            pick = {d: 1.0}
        for name, w in pick.items():
            target[i, bone[name]] = w

    # Where two segments meet, two rings either side blend instead of staying rigid.
    key = target.argmax(1) * 10 + (target.max(1) < 0.99)
    band = np.zeros(n, bool)
    seam = key[edges[:, 0]] != key[edges[:, 1]]
    band[edges[seam, 0]] = True
    band[edges[seam, 1]] = True
    for _ in range(2):
        grown = band.copy()
        grown[edges[band[edges[:, 0]], 1]] = True
        grown[edges[band[edges[:, 1]], 0]] = True
        band = grown
    fixed = (metal & ~band) | collar

    weights = np.where(metal[:, None], target, auto).astype(np.float32)
    weights = smooth(weights, fixed, target, iterations=60)

    # Only the column the head sits in turns with the head. The smoothing spread the collar's and helmet's Head share into the
    # cloth over the shoulders and upper arms (505 vertices at |x| 0.42-0.51 m, up to 0.32 Head), so the head look turning the
    # neck and head stretched a streak over the upper arm (in-game shots, 2026-11-03). Outside the column sideways that share
    # goes to the Chest, faded in from |x| 0.36 to 0.42 so no seam shows; the back of the helmet (y >= 0.22) keeps its own.
    fade = np.clip((np.abs(x) - SHOULDER_HEAD_FADE[0]) / (SHOULDER_HEAD_FADE[1] - SHOULDER_HEAD_FADE[0]), 0.0, 1.0)
    fade = np.where(y < 0.22, fade, 0.0).astype(np.float32)
    for name in ("Head", "Neck"):
        moved = weights[:, bone[name]] * fade
        weights[:, bone[name]] -= moved
        weights[:, bone["Chest"]] += moved

    order = np.argsort(-weights, 1)
    keep = np.zeros_like(weights, bool)
    np.put_along_axis(keep, order[:, :4], True, 1)
    weights = np.where(keep & (weights > 0.02), weights, 0)
    weights /= np.maximum(weights.sum(1, keepdims=True), 1e-6)

    everyone = list(range(n))
    for g in mesh_obj.vertex_groups:
        g.remove(everyone)
    for b, name in enumerate(names):
        group = mesh_obj.vertex_groups[name]
        for i in np.where(weights[:, b] > 0)[0]:
            group.add([int(i)], float(weights[i, b]), "REPLACE")
    print(f"Armor rigidified: {int(fixed.sum())} plate vertices rigid, {int((metal & band).sum())} in seam bands, "
          f"{int((~metal).sum())} cloth vertices smoothed.")


def rig_meshy_oni():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    # 1. Import Meshy FBX
    bpy.ops.import_scene.fbx(filepath=MESHY_FBX)
    mesh_objs = [o for o in scene.objects if o.type == 'MESH']
    if not mesh_objs:
        raise RuntimeError("No mesh found in FBX!")

    mesh_obj = mesh_objs[0]
    mesh_obj.name = "HeavyOni"
    print(f"Imported Mesh: {mesh_obj.name}, original dimensions: {mesh_obj.dimensions}")

    # 2. Scale to 2.18m total height and align feet to Z=0
    target_height = 2.18
    scale_factor = target_height / mesh_obj.dimensions.z
    mesh_obj.scale = (scale_factor, scale_factor, scale_factor)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Move feet to Z=0
    bbox_corners = [mesh_obj.matrix_world @ Vector(corner) for corner in mesh_obj.bound_box]
    min_z = min(c.z for c in bbox_corners)
    mesh_obj.location.z -= min_z
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Re-calculate bounding box
    bbox_corners = [mesh_obj.matrix_world @ Vector(corner) for corner in mesh_obj.bound_box]
    final_h = max(c.z for c in bbox_corners) - min(c.z for c in bbox_corners)
    print(f"Scaled Mesh: dimensions={mesh_obj.dimensions}, height={final_h:.3f}m, min_z={min(c.z for c in bbox_corners):.3f}m")

    # 3. Create Humanoid Armature matched to the Meshy proportions
    arm_data = bpy.data.armatures.new("HeavyOni_Armature")
    arm_obj = bpy.data.objects.new("HeavyOni_Armature", arm_data)
    scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    # Hips & Spine
    hips = eb.new("Hips")
    hips.head = (0.0, 0.0, 1.10)
    hips.tail = (0.0, 0.0, 1.25)

    spine = eb.new("Spine")
    spine.head = (0.0, 0.0, 1.25)
    spine.tail = (0.0, 0.0, 1.48)
    spine.parent = hips

    chest = eb.new("Chest")
    chest.head = (0.0, 0.0, 1.48)
    chest.tail = (0.0, 0.0, 1.76)
    chest.parent = spine

    neck = eb.new("Neck")
    neck.head = (0.0, 0.0, 1.76)
    neck.tail = (0.0, 0.0, 1.84)
    neck.parent = chest

    head = eb.new("Head")
    head.head = (0.0, 0.0, 1.84)
    head.tail = (0.0, 0.0, 2.15)
    head.parent = neck

    # Arms (matching A-pose of this mesh: arm span ~ 3.0m, angle ~ 38 deg)
    sh_l = eb.new("LeftShoulder")
    sh_l.head = (0.12, 0.0, 1.70)
    sh_l.tail = (0.38, -0.04, 1.66)
    sh_l.parent = chest

    arm_l = eb.new("LeftUpperArm")
    arm_l.head = (0.38, -0.04, 1.66)
    arm_l.tail = (0.78, -0.16, 1.38)
    arm_l.parent = sh_l

    forearm_l = eb.new("LeftLowerArm")
    forearm_l.head = (0.78, -0.16, 1.38)
    forearm_l.tail = (1.14, -0.28, 1.10)
    forearm_l.parent = arm_l

    hand_l = eb.new("LeftHand")
    hand_l.head = (1.14, -0.28, 1.10)
    hand_l.tail = (1.38, -0.36, 0.90)
    hand_l.parent = forearm_l

    # Symmetrical Right Arm
    sh_r = eb.new("RightShoulder")
    sh_r.head = (-0.12, 0.0, 1.70)
    sh_r.tail = (-0.38, -0.04, 1.66)
    sh_r.parent = chest

    arm_r = eb.new("RightUpperArm")
    arm_r.head = (-0.38, -0.04, 1.66)
    arm_r.tail = (-0.78, -0.16, 1.38)
    arm_r.parent = sh_r

    forearm_r = eb.new("RightLowerArm")
    forearm_r.head = (-0.78, -0.16, 1.38)
    forearm_r.tail = (-1.14, -0.28, 1.10)
    forearm_r.parent = arm_r

    hand_r = eb.new("RightHand")
    hand_r.head = (-1.14, -0.28, 1.10)
    hand_r.tail = (-1.38, -0.36, 0.90)
    hand_r.parent = forearm_r

    # Legs
    up_leg_l = eb.new("LeftUpperLeg")
    up_leg_l.head = (0.30, 0.0, 1.08)
    up_leg_l.tail = (0.34, 0.02, 0.58)
    up_leg_l.parent = hips

    low_leg_l = eb.new("LeftLowerLeg")
    low_leg_l.head = (0.34, 0.02, 0.58)
    low_leg_l.tail = (0.36, 0.0, 0.18)
    low_leg_l.parent = up_leg_l

    foot_l = eb.new("LeftFoot")
    foot_l.head = (0.36, 0.0, 0.18)
    foot_l.tail = (0.36, -0.28, 0.0)
    foot_l.parent = low_leg_l

    up_leg_r = eb.new("RightUpperLeg")
    up_leg_r.head = (-0.30, 0.0, 1.08)
    up_leg_r.tail = (-0.34, 0.02, 0.58)
    up_leg_r.parent = hips

    low_leg_r = eb.new("RightLowerLeg")
    low_leg_r.head = (-0.34, 0.02, 0.58)
    low_leg_r.tail = (-0.36, 0.0, 0.18)
    low_leg_r.parent = up_leg_r

    foot_r = eb.new("RightFoot")
    foot_r.head = (-0.36, 0.0, 0.18)
    foot_r.tail = (-0.36, -0.28, 0.0)
    foot_r.parent = low_leg_r

    bpy.ops.object.mode_set(mode='OBJECT')

    # 4. Bind Mesh with Armature using Automatic Weights
    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    print("Binding mesh with automatic weights...")
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')

    # 5. Armor plates move as one piece, cloth bends between them
    rigidify_armor(mesh_obj)

    # 5.1 Clean tiny stray weights and normalize
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    bpy.ops.object.vertex_group_clean(group_select_mode='ALL', limit=0.03)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL')
    bpy.ops.object.mode_set(mode='OBJECT')
    print("Cleaned stray weights and normalized all vertex groups.")

    # 5.5 Setup PBR Material
    setup_material(mesh_obj)

    # 6. Save .blend file
    os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved blend file to: {BLEND_OUT}")

    # 7. Export FBX for Unity
    os.makedirs(os.path.dirname(OUT_RIGGED_FBX), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=OUT_RIGGED_FBX,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        bake_space_transform=True,
        object_types={'ARMATURE', 'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        armature_nodetype='NULL'
    )
    print(f"Exported rigged FBX to: {OUT_RIGGED_FBX}")

if __name__ == "__main__":
    rig_meshy_oni()
