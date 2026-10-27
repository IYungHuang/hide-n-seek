#!/usr/bin/env python3
"""
Imports the high-resolution Meshy Heavy Oni mesh, scales it to 2.15m height,
aligns the Humanoid Armature to its joints, binds it with Automatic Weights,
and locks the back tanks to the Chest bone.
"""
import os
import bpy
import math
from mathutils import Vector, Matrix, Euler

MESHY_FBX = "/Users/appgongyong/Downloads/Meshy_AI_Rustbound_Juggernaut_20261027_texture_fbx/Meshy_AI_Rustbound_Juggernaut_20261027_texture.fbx"
OUT_RIGGED_FBX = os.path.abspath("Assets/Art/Characters/HeavyOni.fbx")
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

    # 5. Lock Hard-Surface / Armor Components to 100% Rigid Weights
    # Enforce 100% rigid unyielding exoskeleton armor:
    #   1. Helmet & Visor (center column |X|<=0.28, |Y|<=0.30, Z>=1.66) -> Head (100%)
    #   2. Full Torso Carapace (Front Chestplate + Back Tanks/Pipes + Collar) -> Chest (100%)
    #   3. Steel Boots (Z < 0.22) -> LeftFoot / RightFoot (100%)
    #   4. Metal Forearm Claws (|X| > 1.08) -> LeftHand / RightHand (100%)
    print("Locking hard-surface components to 100% rigid weights...")
    
    head_vg = mesh_obj.vertex_groups.get("Head")
    chest_vg = mesh_obj.vertex_groups.get("Chest")
    sh_l_vg = mesh_obj.vertex_groups.get("LeftShoulder")
    sh_r_vg = mesh_obj.vertex_groups.get("RightShoulder")
    foot_l_vg = mesh_obj.vertex_groups.get("LeftFoot")
    foot_r_vg = mesh_obj.vertex_groups.get("RightFoot")
    hand_l_vg = mesh_obj.vertex_groups.get("LeftHand")
    hand_r_vg = mesh_obj.vertex_groups.get("RightHand")

    h_count, t_count, sh_count, fb_count, cl_count = 0, 0, 0, 0, 0

    for v in mesh_obj.data.vertices:
        x, y, z = v.co.x, v.co.y, v.co.z

        # 1. Complete Diving Helmet, Face Visor, Snout Grilles, Filter & Breathing Tubes (100% Rigid Exoskeleton)
        is_snout_and_grille = (abs(x) <= 0.42 and y <= -0.15 and z >= 1.45)
        is_helmet_dome = (abs(x) <= 0.42 and -0.15 < y <= 0.12 and z >= 1.50)
        is_collar_side = (0.20 <= abs(x) <= 0.44 and -0.30 <= y <= 0.05 and z >= 1.37)
        if (is_snout_and_grille or is_helmet_dome or is_collar_side) and head_vg:
            for vg in mesh_obj.vertex_groups:
                if vg.name != "Head":
                    vg.remove([v.index])
            head_vg.add([v.index], 1.0, 'REPLACE')
            h_count += 1
            continue

        # 2. Torso Carapace: Front Chestplate + Back Oxygen Tanks + Industrial Backpack
        # Front chest plate extends from z=0.88 to 1.48, protruding forward y <= 0.05, |x| <= 0.46
        is_front_chest = (abs(x) <= 0.46 and y <= 0.05 and 0.88 <= z < 1.48)
        # Back Oxygen Tanks & Industrial Backpack:
        is_back_tanks = (abs(x) <= 0.52 and y > 0.05 and 0.90 <= z <= 2.20)
        if (is_front_chest or is_back_tanks) and chest_vg:
            for vg in mesh_obj.vertex_groups:
                if vg.name != "Chest":
                    vg.remove([v.index])
            chest_vg.add([v.index], 1.0, 'REPLACE')
            t_count += 1
            continue

        # 3. Shoulder Pauldrons (Forged Iron Plates)
        if x > 0.44 and 1.38 <= z <= 1.85 and -0.25 <= y <= 0.25 and sh_l_vg:
            for vg in mesh_obj.vertex_groups:
                if vg.name != "LeftShoulder":
                    vg.remove([v.index])
            sh_l_vg.add([v.index], 1.0, 'REPLACE')
            sh_count += 1
            continue
        elif x < -0.44 and 1.38 <= z <= 1.85 and -0.25 <= y <= 0.25 and sh_r_vg:
            for vg in mesh_obj.vertex_groups:
                if vg.name != "RightShoulder":
                    vg.remove([v.index])
            sh_r_vg.add([v.index], 1.0, 'REPLACE')
            sh_count += 1
            continue

        # 4. Steel Boots (Z < 0.22)
        if z < 0.22:
            if x > 0.15 and foot_l_vg:
                for vg in mesh_obj.vertex_groups:
                    if vg.name != "LeftFoot":
                        vg.remove([v.index])
                foot_l_vg.add([v.index], 1.0, 'REPLACE')
                fb_count += 1
                continue
            elif x < -0.15 and foot_r_vg:
                for vg in mesh_obj.vertex_groups:
                    if vg.name != "RightFoot":
                        vg.remove([v.index])
                foot_r_vg.add([v.index], 1.0, 'REPLACE')
                fb_count += 1
                continue

        # 5. Metal Claws (|X| > 1.08)
        if x > 1.08 and hand_l_vg:
            for vg in mesh_obj.vertex_groups:
                if vg.name != "LeftHand":
                    vg.remove([v.index])
            hand_l_vg.add([v.index], 1.0, 'REPLACE')
            cl_count += 1
            continue
        elif x < -1.08 and hand_r_vg:
            for vg in mesh_obj.vertex_groups:
                if vg.name != "RightHand":
                    vg.remove([v.index])
            hand_r_vg.add([v.index], 1.0, 'REPLACE')
            cl_count += 1
            continue

    print(f"Rigid Weight Hardening complete: Helmet={h_count}, TorsoCarapace={t_count}, Pauldrons={sh_count}, Boots={fb_count}, Claws={cl_count} (Total: {h_count+t_count+sh_count+fb_count+cl_count} vertices locked)")

    # 5.05 Purge stray leg weights from torso & waist
    leg_vgs = [mesh_obj.vertex_groups.get(n) for n in ["LeftUpperLeg", "RightUpperLeg", "LeftLowerLeg", "RightLowerLeg"] if mesh_obj.vertex_groups.get(n)]
    leg_purged = 0
    for v in mesh_obj.data.vertices:
        x, y, z = v.co.x, v.co.y, v.co.z
        if (z >= 0.88 and abs(x) <= 0.35) or (z >= 0.82 and y <= -0.15):
            for l_vg in leg_vgs:
                l_vg.remove([v.index])
            leg_purged += 1
    print(f"Purged stray leg weights from {leg_purged} torso/waist vertices.")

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
