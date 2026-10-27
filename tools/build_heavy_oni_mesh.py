#!/usr/bin/env python3
"""
Builds the complete Heavy Armored Oni character 3D model and rigged humanoid armature
matching the 4-view orthographic reference design:
- Industrial diving-suit cage helmet with dual glowing red eyes
- Heavy rusted bolted chest/abdomen plate with hazard stripes
- Massive domed shoulder pauldrons & claw gauntlets
- Dual back high-pressure steel tanks with manifold cross-tubes and pressure dial
- Reinforced piston ankle struts and cleat work boots
- Standard Humanoid bone hierarchy with 100% rigid tanks parenting for Unity compatibility.
"""
import sys
import os
import math
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

OUT_FBX = os.path.abspath("Assets/Art/Characters/HeavyOni.fbx")
BLEND_BACKUP = os.path.expanduser("~/Downloads/3d準備/oni/HeavyOni_Rigged.blend")

def reset_scene():
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete()
    for block in bpy.data.meshes:
        bpy.data.meshes.remove(block)
    for block in bpy.data.armatures:
        bpy.data.armatures.remove(block)
    for block in bpy.data.materials:
        bpy.data.materials.remove(block)

def create_humanoid_armature():
    arm_data = bpy.data.armatures.new("HeavyOni_Armature")
    arm_obj = bpy.data.objects.new("HeavyOni_Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    # 1. Hips (root)
    hips = eb.new("Hips")
    hips.head = (0.0, 0.0, 1.05)
    hips.tail = (0.0, 0.0, 1.20)

    # 2. Spine & Chest
    spine = eb.new("Spine")
    spine.head = (0.0, 0.0, 1.20)
    spine.tail = (0.0, 0.0, 1.42)
    spine.parent = hips

    chest = eb.new("Chest")
    chest.head = (0.0, 0.0, 1.42)
    chest.tail = (0.0, 0.0, 1.68)
    chest.parent = spine

    neck = eb.new("Neck")
    neck.head = (0.0, 0.0, 1.68)
    neck.tail = (0.0, 0.0, 1.76)
    neck.parent = chest

    head = eb.new("Head")
    head.head = (0.0, 0.0, 1.76)
    head.tail = (0.0, 0.0, 2.10)
    head.parent = neck

    # 3. Arms (A-Pose angle ~ 40 degrees downward)
    # Left
    sh_l = eb.new("LeftShoulder")
    sh_l.head = (0.08, 0.0, 1.64)
    sh_l.tail = (0.28, -0.02, 1.60)
    sh_l.parent = chest

    arm_l = eb.new("LeftUpperArm")
    arm_l.head = (0.28, -0.02, 1.60)
    arm_l.tail = (0.60, -0.12, 1.34)
    arm_l.parent = sh_l

    forearm_l = eb.new("LeftLowerArm")
    forearm_l.head = (0.60, -0.12, 1.34)
    forearm_l.tail = (0.86, -0.22, 1.08)
    forearm_l.parent = arm_l

    hand_l = eb.new("LeftHand")
    hand_l.head = (0.86, -0.22, 1.08)
    hand_l.tail = (1.02, -0.28, 0.92)
    hand_l.parent = forearm_l

    # Right
    sh_r = eb.new("RightShoulder")
    sh_r.head = (-0.08, 0.0, 1.64)
    sh_r.tail = (-0.28, -0.02, 1.60)
    sh_r.parent = chest

    arm_r = eb.new("RightUpperArm")
    arm_r.head = (-0.28, -0.02, 1.60)
    arm_r.tail = (-0.60, -0.12, 1.34)
    arm_r.parent = sh_r

    forearm_r = eb.new("RightLowerArm")
    forearm_r.head = (-0.60, -0.12, 1.34)
    forearm_r.tail = (-0.86, -0.22, 1.08)
    forearm_r.parent = arm_r

    hand_r = eb.new("RightHand")
    hand_r.head = (-0.86, -0.22, 1.08)
    hand_r.tail = (-1.02, -0.28, 0.92)
    hand_r.parent = forearm_r

    # 4. Legs
    # Left
    up_leg_l = eb.new("LeftUpperLeg")
    up_leg_l.head = (0.24, 0.0, 1.05)
    up_leg_l.tail = (0.26, 0.02, 0.55)
    up_leg_l.parent = hips

    low_leg_l = eb.new("LeftLowerLeg")
    low_leg_l.head = (0.26, 0.02, 0.55)
    low_leg_l.tail = (0.27, 0.0, 0.16)
    low_leg_l.parent = up_leg_l

    foot_l = eb.new("LeftFoot")
    foot_l.head = (0.27, 0.0, 0.16)
    foot_l.tail = (0.27, -0.24, 0.0)
    foot_l.parent = low_leg_l

    # Right
    up_leg_r = eb.new("RightUpperLeg")
    up_leg_r.head = (-0.24, 0.0, 1.05)
    up_leg_r.tail = (-0.26, 0.02, 0.55)
    up_leg_r.parent = hips

    low_leg_r = eb.new("RightLowerLeg")
    low_leg_r.head = (-0.26, 0.02, 0.55)
    low_leg_r.tail = (-0.27, 0.0, 0.16)
    low_leg_r.parent = up_leg_r

    foot_r = eb.new("RightFoot")
    foot_r.head = (-0.27, 0.0, 0.16)
    foot_r.tail = (-0.27, -0.24, 0.0)
    foot_r.parent = low_leg_r

    # 5. Backpack Tanks (rigidly attached to Chest)
    tanks = eb.new("BackpackTanks")
    tanks.head = (0.0, 0.28, 1.38)
    tanks.tail = (0.0, 0.28, 1.88)
    tanks.parent = chest

    bpy.ops.object.mode_set(mode='OBJECT')
    return arm_obj

def add_cylinder(bm, center, radius, height, segments=12, rot_x=0.0, rot_y=0.0):
    """Helper to add cylinder mesh with rotation and position"""
    rot = Euler((rot_x, rot_y, 0.0), 'XYZ').to_matrix().to_4x4()
    trans = Matrix.Translation(Vector(center))
    mat = trans @ rot
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=radius,
        radius2=radius,
        depth=height,
        matrix=mat
    )

def add_box(bm, center, size, rot_x=0.0, rot_y=0.0, rot_z=0.0):
    """Helper to add box mesh"""
    rot = Euler((rot_x, rot_y, rot_z), 'XYZ').to_matrix().to_4x4()
    trans = Matrix.Translation(Vector(center))
    mat = trans @ rot
    bmesh.ops.create_cube(
        bm,
        size=1.0,
        matrix=mat @ Matrix.Diagonal(Vector((size[0], size[1], size[2], 1.0)))
    )

def add_sphere(bm, center, radius, segments=12, rings=8):
    mat = Matrix.Translation(Vector(center))
    bmesh.ops.create_uvsphere(
        bm,
        u_segments=segments,
        v_segments=rings,
        radius=radius,
        matrix=mat
    )

def build_heavy_oni_mesh(arm_obj):
    mesh_data = bpy.data.meshes.new("HeavyOni_Mesh")
    mesh_obj = bpy.data.objects.new("HeavyOni", mesh_data)
    bpy.context.scene.collection.objects.link(mesh_obj)
    bpy.context.view_layer.objects.active = mesh_obj

    bm = bmesh.new()

    # Part tracker for vertex grouping
    # We will record vertex slices for each anatomical segment
    part_vert_indices = {}

    def record_part(name, builder_func):
        v_start = len(bm.verts)
        builder_func()
        bm.verts.ensure_lookup_table()
        v_end = len(bm.verts)
        if name not in part_vert_indices:
            part_vert_indices[name] = []
        part_vert_indices[name].extend(range(v_start, v_end))

    # --- 1. HEAD & HELMET ---
    def build_head():
        # Dome Cage Helmet (Z: 1.68 to 2.06)
        add_cylinder(bm, (0.0, -0.04, 1.84), radius=0.22, height=0.34, segments=16)
        # Visor Grill Ring
        add_box(bm, (0.0, -0.22, 1.84), size=(0.28, 0.08, 0.16))
        # Grill Bars
        for gx in [-0.08, -0.04, 0.0, 0.04, 0.08]:
            add_cylinder(bm, (gx, -0.24, 1.84), radius=0.012, height=0.14, segments=6)
        # Face Breathing Cap
        add_cylinder(bm, (0.0, -0.22, 1.73), radius=0.07, height=0.09, segments=10, rot_x=math.radians(90))
        # Dual Glowing Red Eyes
        add_sphere(bm, (-0.055, -0.19, 1.86), radius=0.028, segments=8, rings=6)
        add_sphere(bm, (0.055, -0.19, 1.86), radius=0.028, segments=8, rings=6)
    record_part("Head", build_head)

    # --- 2. NECK & COLLAR ---
    def build_neck():
        add_cylinder(bm, (0.0, 0.0, 1.69), radius=0.25, height=0.10, segments=16)
    record_part("Neck", build_neck)

    # --- 3. CHEST & UPPER TORSO ---
    def build_chest():
        # Canvas Torso
        add_cylinder(bm, (0.0, 0.02, 1.54), radius=0.38, height=0.28, segments=16)
        # Heavy Front Bolted Breastplate (Iron Armor)
        add_box(bm, (0.0, -0.22, 1.55), size=(0.52, 0.14, 0.26))
        # Hazard Stripe Plate on Chest
        add_box(bm, (0.0, -0.28, 1.55), size=(0.28, 0.04, 0.12))
        # Heavy Collar Mounts
        add_box(bm, (-0.28, -0.04, 1.64), size=(0.14, 0.18, 0.08), rot_y=math.radians(-25))
        add_box(bm, (0.28, -0.04, 1.64), size=(0.14, 0.18, 0.08), rot_y=math.radians(25))
    record_part("Chest", build_chest)

    # --- 4. SPINE & ABDOMEN ---
    def build_spine():
        # Quilted Canvas Midsection
        add_cylinder(bm, (0.0, 0.02, 1.32), radius=0.36, height=0.22, segments=16)
        # Abdominal Articulated Plate
        add_box(bm, (0.0, -0.20, 1.32), size=(0.38, 0.10, 0.18))
        # Side Armor Plates
        add_box(bm, (-0.32, 0.02, 1.34), size=(0.10, 0.28, 0.16))
        add_box(bm, (0.32, 0.02, 1.34), size=(0.10, 0.28, 0.16))
    record_part("Spine", build_spine)

    # --- 5. HIPS & BELT ---
    def build_hips():
        # Heavy Iron Reinforced Tool Belt
        add_cylinder(bm, (0.0, 0.02, 1.18), radius=0.38, height=0.12, segments=16)
        # Front Belt Buckle & Flap
        add_box(bm, (0.0, -0.24, 1.14), size=(0.24, 0.08, 0.18))
        # Pelvis Suit Base
        add_cylinder(bm, (0.0, 0.02, 1.06), radius=0.34, height=0.18, segments=16)
        # Rear Butt Plate
        add_box(bm, (0.0, 0.24, 1.12), size=(0.36, 0.08, 0.16))
    record_part("Hips", build_hips)

    # --- 6. BACKPACK HIGH-PRESSURE TANKS (Rigid to Chest) ---
    def build_backpack():
        # Left Tank
        add_cylinder(bm, (-0.18, 0.32, 1.70), radius=0.12, height=0.62, segments=12)
        add_sphere(bm, (-0.18, 0.32, 2.01), radius=0.12, segments=12, rings=6)
        add_cylinder(bm, (-0.18, 0.32, 2.08), radius=0.035, height=0.08, segments=8)
        # Right Tank
        add_cylinder(bm, (0.18, 0.32, 1.70), radius=0.12, height=0.62, segments=12)
        add_sphere(bm, (0.18, 0.32, 2.01), radius=0.12, segments=12, rings=6)
        add_cylinder(bm, (0.18, 0.32, 2.08), radius=0.035, height=0.08, segments=8)
        # Manifold Cross-Pipes
        add_cylinder(bm, (0.0, 0.32, 1.95), radius=0.025, height=0.36, segments=8, rot_y=math.radians(90))
        add_cylinder(bm, (0.0, 0.32, 1.48), radius=0.025, height=0.36, segments=8, rot_y=math.radians(90))
        # Central Pressure Regulator Valve & Wheel
        add_box(bm, (0.0, 0.34, 1.72), size=(0.08, 0.08, 0.10))
        add_cylinder(bm, (0.06, 0.38, 1.72), radius=0.05, height=0.02, segments=10, rot_x=math.radians(90))
        # Pressure Gauge Dial (Left Side)
        add_cylinder(bm, (-0.29, 0.30, 1.88), radius=0.055, height=0.04, segments=10, rot_y=math.radians(-90))
        # Rigging Mounting Straps & Bracket
        add_box(bm, (0.0, 0.22, 1.68), size=(0.44, 0.08, 0.38))
    record_part("Chest", build_backpack) # Rigidly weight backpack to Chest!

    # --- 7. LEFT ARM ---
    def build_left_arm():
        # Shoulder Pauldron (Dome + Hazard Plate)
        add_sphere(bm, (0.42, 0.0, 1.62), radius=0.22, segments=12, rings=8)
        add_box(bm, (0.45, 0.0, 1.68), size=(0.28, 0.32, 0.08), rot_y=math.radians(25))
    record_part("LeftShoulder", build_left_arm)

    def build_left_upper_arm():
        # Upper Arm Quilted Sleeve
        add_cylinder(bm, (0.44, -0.06, 1.48), radius=0.16, height=0.28, segments=12, rot_y=math.radians(35), rot_x=math.radians(-15))
    record_part("LeftUpperArm", build_left_upper_arm)

    def build_left_lower_arm():
        # Elbow Guard
        add_box(bm, (0.58, -0.08, 1.35), size=(0.14, 0.14, 0.10), rot_y=math.radians(35))
        # Heavy Forearm Bracer / Armor Plates
        add_cylinder(bm, (0.72, -0.16, 1.22), radius=0.17, height=0.32, segments=12, rot_y=math.radians(40), rot_x=math.radians(-20))
        add_box(bm, (0.74, -0.19, 1.22), size=(0.12, 0.22, 0.30), rot_y=math.radians(40))
    record_part("LeftLowerArm", build_left_lower_arm)

    def build_left_hand():
        # Heavy Industrial Gauntlet
        add_box(bm, (0.88, -0.24, 1.05), size=(0.18, 0.22, 0.14), rot_y=math.radians(40))
        # Articulated Claw Fingers
        for fx, fz in [(-0.04, 0.04), (0.0, 0.0), (0.04, -0.04)]:
            add_cylinder(bm, (0.94 + fx, -0.32, 0.98 + fz), radius=0.03, height=0.12, segments=6, rot_x=math.radians(45))
        # Thumb
        add_cylinder(bm, (0.82, -0.30, 1.08), radius=0.035, height=0.10, segments=6, rot_y=math.radians(-30))
    record_part("LeftHand", build_left_hand)

    # --- 8. RIGHT ARM ---
    def build_right_arm():
        add_sphere(bm, (-0.42, 0.0, 1.62), radius=0.22, segments=12, rings=8)
        add_box(bm, (-0.45, 0.0, 1.68), size=(0.28, 0.32, 0.08), rot_y=math.radians(-25))
    record_part("RightShoulder", build_right_arm)

    def build_right_upper_arm():
        add_cylinder(bm, (-0.44, -0.06, 1.48), radius=0.16, height=0.28, segments=12, rot_y=math.radians(-35), rot_x=math.radians(-15))
    record_part("RightUpperArm", build_right_upper_arm)

    def build_right_lower_arm():
        add_box(bm, (-0.58, -0.08, 1.35), size=(0.14, 0.14, 0.10), rot_y=math.radians(-35))
        add_cylinder(bm, (-0.72, -0.16, 1.22), radius=0.17, height=0.32, segments=12, rot_y=math.radians(-40), rot_x=math.radians(-20))
        add_box(bm, (-0.74, -0.19, 1.22), size=(0.12, 0.22, 0.30), rot_y=math.radians(-40))
    record_part("RightLowerArm", build_right_lower_arm)

    def build_right_hand():
        add_box(bm, (-0.88, -0.24, 1.05), size=(0.18, 0.22, 0.14), rot_y=math.radians(-40))
        for fx, fz in [(-0.04, -0.04), (0.0, 0.0), (0.04, 0.04)]:
            add_cylinder(bm, (-0.94 + fx, -0.32, 0.98 + fz), radius=0.03, height=0.12, segments=6, rot_x=math.radians(45))
        add_cylinder(bm, (-0.82, -0.30, 1.08), radius=0.035, height=0.10, segments=6, rot_y=math.radians(30))
    record_part("RightHand", build_right_hand)

    # --- 9. LEFT LEG ---
    def build_left_upper_leg():
        # Thigh Canvas Trouser
        add_cylinder(bm, (0.24, 0.0, 0.82), radius=0.19, height=0.38, segments=12)
        # Side Thigh Armor Plate
        add_box(bm, (0.38, 0.0, 0.82), size=(0.06, 0.24, 0.22))
    record_part("LeftUpperLeg", build_left_upper_leg)

    def build_left_lower_leg():
        # Iron Knee Guard
        add_box(bm, (0.26, -0.15, 0.55), size=(0.18, 0.10, 0.16), rot_x=math.radians(15))
        # Shin / Calf Bulky Quilted Leg
        add_cylinder(bm, (0.26, 0.0, 0.36), radius=0.18, height=0.34, segments=12)
        # Front Shin Armor Plate
        add_box(bm, (0.26, -0.16, 0.36), size=(0.16, 0.08, 0.24))
        # Ankle Piston Struts (Outer & Inner)
        add_cylinder(bm, (0.40, 0.0, 0.26), radius=0.025, height=0.22, segments=6)
        add_cylinder(bm, (0.12, 0.0, 0.26), radius=0.025, height=0.22, segments=6)
    record_part("LeftLowerLeg", build_left_lower_leg)

    def build_left_foot():
        # Heavy Reinforced Steel Boot
        add_box(bm, (0.26, -0.10, 0.10), size=(0.26, 0.44, 0.20))
        # Toe Guard Plate
        add_box(bm, (0.26, -0.26, 0.08), size=(0.28, 0.12, 0.16))
        # Cleat Sole (Tread)
        add_box(bm, (0.26, -0.10, 0.015), size=(0.28, 0.46, 0.03))
    record_part("LeftFoot", build_left_foot)

    # --- 10. RIGHT LEG ---
    def build_right_upper_leg():
        add_cylinder(bm, (-0.24, 0.0, 0.82), radius=0.19, height=0.38, segments=12)
        add_box(bm, (-0.38, 0.0, 0.82), size=(0.06, 0.24, 0.22))
    record_part("RightUpperLeg", build_right_upper_leg)

    def build_right_lower_leg():
        add_box(bm, (-0.26, -0.15, 0.55), size=(0.18, 0.10, 0.16), rot_x=math.radians(15))
        add_cylinder(bm, (-0.26, 0.0, 0.36), radius=0.18, height=0.34, segments=12)
        add_box(bm, (-0.26, -0.16, 0.36), size=(0.16, 0.08, 0.24))
        add_cylinder(bm, (-0.40, 0.0, 0.26), radius=0.025, height=0.22, segments=6)
        add_cylinder(bm, (-0.12, 0.0, 0.26), radius=0.025, height=0.22, segments=6)
    record_part("RightLowerLeg", build_right_lower_leg)

    def build_right_foot():
        add_box(bm, (-0.26, -0.10, 0.10), size=(0.26, 0.44, 0.20))
        add_box(bm, (-0.26, -0.26, 0.08), size=(0.28, 0.12, 0.16))
        add_box(bm, (-0.26, -0.10, 0.015), size=(0.28, 0.46, 0.03))
    record_part("RightFoot", build_right_foot)

    # --- 11. UV MAPPING TO 4-VIEW ATLAS ---
    # Top-Left: Front (U: 0..0.5, V: 0.5..1.0)
    # Top-Right: Back (U: 0.5..1.0, V: 0.5..1.0)
    # Bottom-Left: Left (U: 0..0.5, V: 0..0.5)
    # Bottom-Right: Right (U: 0.5..1.0, V: 0..0.5)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    uv_layer = bm.loops.layers.uv.verify()

    for face in bm.faces:
        fn = face.normal
        for loop in face.loops:
            co = loop.vert.co
            z_norm = max(0.0, min(1.0, co.z / 2.15))
            
            # Decide dominant view by normal and position
            if abs(fn.y) >= abs(fn.x):
                if fn.y < 0: # Front Facing
                    # Atlas Top-Left (0..0.5, 0.5..1.0)
                    u = 0.25 + (co.x / 2.2) * 0.45
                    v = 0.50 + z_norm * 0.45
                else: # Back Facing
                    # Atlas Top-Right (0.5..1.0, 0.5..1.0)
                    u = 0.75 - (co.x / 2.2) * 0.45
                    v = 0.50 + z_norm * 0.45
            else:
                if fn.x > 0: # Left Side Facing
                    # Atlas Bottom-Left (0..0.5, 0..0.5)
                    u = 0.25 + (co.y / 1.5) * 0.40
                    v = 0.00 + z_norm * 0.45
                else: # Right Side Facing
                    # Atlas Bottom-Right (0.5..1.0, 0..0.5)
                    u = 0.75 - (co.y / 1.5) * 0.40
                    v = 0.00 + z_norm * 0.45
                    
            u = max(0.001, min(0.999, u))
            v = max(0.001, min(0.999, v))
            loop[uv_layer].uv = (u, v)

    bm.to_mesh(mesh_data)
    bm.free()

    # --- 12. ASSIGN VERTEX GROUPS FOR BONE WEIGHTING ---
    for bone_name, indices in part_vert_indices.items():
        vg = mesh_obj.vertex_groups.new(name=bone_name)
        vg.add(indices, 1.0, 'REPLACE')
        print(f"[Rig] Assigned {len(indices)} vertices to bone '{bone_name}'")

    # Add Armature Modifier
    mod = mesh_obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj
    mesh_obj.parent = arm_obj

    # Parent Inverse setup
    mesh_obj.matrix_world = Matrix.Identity(4)

    return mesh_obj

def assign_material(mesh_obj):
    mat = bpy.data.materials.new(name="Mat_HeavyOni")
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")

    # Connect textures if present
    tex_dir = os.path.abspath("Assets/Art/Characters/Textures")
    albedo_p = os.path.join(tex_dir, "HeavyOni_Albedo.png")
    normal_p = os.path.join(tex_dir, "HeavyOni_Normal.png")
    metallic_p = os.path.join(tex_dir, "HeavyOni_Metallic.png")
    emission_p = os.path.join(tex_dir, "HeavyOni_Emission.png")

    if os.path.exists(albedo_p):
        img = bpy.data.images.load(albedo_p)
        tex_node = mat.node_tree.nodes.new('ShaderNodeTexImage')
        tex_node.image = img
        mat.node_tree.links.new(tex_node.outputs['Color'], bsdf.inputs['Base Color'])

    if os.path.exists(emission_p):
        e_img = bpy.data.images.load(emission_p)
        e_node = mat.node_tree.nodes.new('ShaderNodeTexImage')
        e_node.image = e_img
        # Emission Strength
        if 'Emission Color' in bsdf.inputs:
            mat.node_tree.links.new(e_node.outputs['Color'], bsdf.inputs['Emission Color'])
            bsdf.inputs['Emission Strength'].default_value = 2.5
        elif 'Emission' in bsdf.inputs:
            mat.node_tree.links.new(e_node.outputs['Color'], bsdf.inputs['Emission'])

    mesh_obj.data.materials.append(mat)

def main():
    print("=== Building Heavy Armored Oni 3D Model & Humanoid Armature ===")
    reset_scene()
    arm_obj = create_humanoid_armature()
    mesh_obj = build_heavy_oni_mesh(arm_obj)
    assign_material(mesh_obj)

    # Save .blend backup outside Assets
    os.makedirs(os.path.dirname(BLEND_BACKUP), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_BACKUP)
    print(f"[Save] Saved working blend file to: {BLEND_BACKUP}")

    # Export FBX for Unity (Apply Transform, -Z Forward, Y Up, Humanoid format)
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    
    # Select both mesh and armature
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
