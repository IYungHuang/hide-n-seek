#!/usr/bin/env python3
"""
Builds the complete Stalker Oni (The Wasteland Biochemist) 3D model and rigged humanoid armature:
- Slender agile biochemist silhouette (1.75m height, 0.32m physical radius)
- Tattered lab coat, gas mask with glowing amber/toxic lenses
- Long claw gauntlets
- Dual chemical tanks & flexible manifold tubes on back
- Standard Humanoid bone hierarchy with 100% rigid tanks parenting for Unity compatibility.
"""
import sys
import os
import math
import bpy
import numpy as np
from mathutils import Vector, Matrix

OBJ_PATH = "/Users/appgongyong/Downloads/Meshy_AI_The_Wasteland_Biochemist_20261028_texture_obj/Meshy_AI_The_Wasteland_Biochemist_20261028_texture.obj"
OUT_FBX = os.path.abspath("Assets/Art/Characters/StalkerOni.fbx")
BLEND_BACKUP = os.path.expanduser("~/Downloads/3d準備/oni/StalkerOni_Rigged.blend")

def reset_scene():
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete()
    for block in list(bpy.data.meshes):
        bpy.data.meshes.remove(block)
    for block in list(bpy.data.armatures):
        bpy.data.armatures.remove(block)
    for block in list(bpy.data.materials):
        bpy.data.materials.remove(block)

def import_and_align_mesh():
    bpy.ops.wm.obj_import(filepath=OBJ_PATH, forward_axis="NEGATIVE_Z", up_axis="Y")
    mesh_obj = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
    mesh_obj.name = "StalkerOni_Mesh"
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Rotate 180 degrees around Z so character faces -Y (Forward in our FBX export pipeline)
    mesh_obj.rotation_euler.z = math.pi
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Ground feet to Z=0
    coords = np.array([v.co for v in mesh_obj.data.vertices])
    mesh_obj.location.z -= coords.min(axis=0)[2]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Scale total height to exactly 1.75m (Stalker archetype body specification)
    current_height = np.array([v.co for v in mesh_obj.data.vertices]).max(axis=0)[2]
    scale_factor = 1.75 / current_height
    mesh_obj.scale = (scale_factor, scale_factor, scale_factor)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    print(f"[Mesh] Aligned & scaled mesh to height 1.75m (scale factor: {scale_factor:.4f})")
    return mesh_obj

def create_humanoid_armature():
    arm_data = bpy.data.armatures.new("StalkerOni_Armature")
    arm_obj = bpy.data.objects.new("StalkerOni_Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    # 1. Hips (root)
    hips = eb.new("Hips")
    hips.head = (0.0, 0.07, 0.90)
    hips.tail = (0.0, 0.08, 1.09)

    # 2. Spine & Chest
    spine = eb.new("Spine")
    spine.head = (0.0, 0.08, 1.09)
    spine.tail = (0.0, 0.01, 1.27)
    spine.parent = hips

    chest = eb.new("Chest")
    chest.head = (0.0, 0.01, 1.27)
    chest.tail = (0.0, 0.10, 1.49)
    chest.parent = spine

    neck = eb.new("Neck")
    neck.head = (0.0, 0.10, 1.49)
    neck.tail = (0.0, 0.10, 1.58)
    neck.parent = chest

    head = eb.new("Head")
    head.head = (0.0, 0.10, 1.58)
    head.tail = (0.0, 0.10, 1.75)
    head.parent = neck

    # 3. Arms (A-Pose)
    # Left (X > 0)
    sh_l = eb.new("LeftShoulder")
    sh_l.head = (0.08, 0.01, 1.35)
    sh_l.tail = (0.19, -0.02, 1.33)
    sh_l.parent = chest

    arm_l = eb.new("LeftUpperArm")
    arm_l.head = (0.19, -0.02, 1.33)
    arm_l.tail = (0.35, 0.08, 1.13)
    arm_l.parent = sh_l

    forearm_l = eb.new("LeftLowerArm")
    forearm_l.head = (0.35, 0.08, 1.13)
    forearm_l.tail = (0.48, 0.15, 0.88)
    forearm_l.parent = arm_l

    hand_l = eb.new("LeftHand")
    hand_l.head = (0.48, 0.15, 0.88)
    hand_l.tail = (0.50, 0.15, 0.65)
    hand_l.parent = forearm_l

    # Right (X < 0)
    sh_r = eb.new("RightShoulder")
    sh_r.head = (-0.08, 0.01, 1.35)
    sh_r.tail = (-0.19, -0.02, 1.33)
    sh_r.parent = chest

    arm_r = eb.new("RightUpperArm")
    arm_r.head = (-0.19, -0.02, 1.33)
    arm_r.tail = (-0.35, 0.08, 1.13)
    arm_r.parent = sh_r

    forearm_r = eb.new("RightLowerArm")
    forearm_r.head = (-0.35, 0.08, 1.13)
    forearm_r.tail = (-0.48, 0.15, 0.88)
    forearm_r.parent = arm_r

    hand_r = eb.new("RightHand")
    hand_r.head = (-0.48, 0.15, 0.88)
    hand_r.tail = (-0.50, 0.15, 0.65)
    hand_r.parent = forearm_r

    # 4. Legs
    # Left
    up_leg_l = eb.new("LeftUpperLeg")
    up_leg_l.head = (0.13, 0.10, 0.85)
    up_leg_l.tail = (0.14, 0.10, 0.48)
    up_leg_l.parent = hips

    low_leg_l = eb.new("LeftLowerLeg")
    low_leg_l.head = (0.14, 0.10, 0.48)
    low_leg_l.tail = (0.16, 0.06, 0.13)
    low_leg_l.parent = up_leg_l

    foot_l = eb.new("LeftFoot")
    foot_l.head = (0.16, 0.06, 0.13)
    foot_l.tail = (0.16, -0.05, 0.02)
    foot_l.parent = low_leg_l

    toe_l = eb.new("LeftToes")
    toe_l.head = (0.16, -0.05, 0.02)
    toe_l.tail = (0.16, -0.16, 0.01)
    toe_l.parent = foot_l

    # Right
    up_leg_r = eb.new("RightUpperLeg")
    up_leg_r.head = (-0.13, 0.10, 0.85)
    up_leg_r.tail = (-0.14, 0.10, 0.48)
    up_leg_r.parent = hips

    low_leg_r = eb.new("RightLowerLeg")
    low_leg_r.head = (-0.14, 0.10, 0.48)
    low_leg_r.tail = (-0.16, 0.06, 0.13)
    low_leg_r.parent = up_leg_r

    foot_r = eb.new("RightFoot")
    foot_r.head = (-0.16, 0.06, 0.13)
    foot_r.tail = (-0.16, -0.05, 0.02)
    foot_r.parent = low_leg_r

    toe_r = eb.new("RightToes")
    toe_r.head = (-0.16, -0.05, 0.02)
    toe_r.tail = (-0.16, -0.16, 0.01)
    toe_r.parent = foot_r

    # 5. Backpack Canisters & Chemical Tubes (rigidly attached to Chest)
    tanks = eb.new("BackpackCanisters")
    tanks.head = (0.0, 0.20, 1.25)
    tanks.tail = (0.0, 0.25, 1.60)
    tanks.parent = chest

    bpy.ops.object.mode_set(mode='OBJECT')
    return arm_obj

def bind_and_skin(mesh_obj, arm_obj):
    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    print(f"[Skinning] Bound armature with auto weights. Vertex groups: {len(mesh_obj.vertex_groups)}")

    mesh_obj.parent = arm_obj
    mesh_obj.matrix_world = Matrix.Identity(4)

def assign_material(mesh_obj):
    mesh_obj.data.materials.clear()
    mat = bpy.data.materials.new(name="Mat_StalkerOni")
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")

    tex_dir = os.path.abspath("Assets/Art/Characters/Textures")
    albedo_p = os.path.join(tex_dir, "StalkerOni_Albedo.png")
    normal_p = os.path.join(tex_dir, "StalkerOni_Normal.png")
    metallic_p = os.path.join(tex_dir, "StalkerOni_Metallic.png")
    emission_p = os.path.join(tex_dir, "StalkerOni_Emission.png")

    if os.path.exists(albedo_p):
        img = bpy.data.images.load(albedo_p)
        tex_node = mat.node_tree.nodes.new('ShaderNodeTexImage')
        tex_node.image = img
        mat.node_tree.links.new(tex_node.outputs['Color'], bsdf.inputs['Base Color'])

    if os.path.exists(emission_p):
        e_img = bpy.data.images.load(emission_p)
        e_node = mat.node_tree.nodes.new('ShaderNodeTexImage')
        e_node.image = e_img
        if 'Emission Color' in bsdf.inputs:
            mat.node_tree.links.new(e_node.outputs['Color'], bsdf.inputs['Emission Color'])
            bsdf.inputs['Emission Strength'].default_value = 2.0
        elif 'Emission' in bsdf.inputs:
            mat.node_tree.links.new(e_node.outputs['Color'], bsdf.inputs['Emission'])

    mesh_obj.data.materials.append(mat)

def main():
    print("=== Building Stalker Oni 3D Model & Humanoid Armature ===")
    reset_scene()
    mesh_obj = import_and_align_mesh()
    arm_obj = create_humanoid_armature()
    bind_and_skin(mesh_obj, arm_obj)
    assign_material(mesh_obj)

    # Save .blend backup outside Assets
    os.makedirs(os.path.dirname(BLEND_BACKUP), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_BACKUP)
    print(f"[Save] Saved working blend file to: {BLEND_BACKUP}")

    # Export FBX for Unity
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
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
    print(f"[Export] Successfully exported FBX: {OUT_FBX}")

if __name__ == "__main__":
    main()
