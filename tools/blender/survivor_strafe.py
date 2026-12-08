import math
import os
import sys
import bpy
from mathutils import Vector

THIS_DIR = os.path.dirname(os.path.abspath(__file__))
if THIS_DIR not in sys.path:
    sys.path.insert(0, THIS_DIR)

import anim_pipeline_lib as apl

REPO_ROOT = os.path.abspath(os.path.join(THIS_DIR, "..", ".."))
SURVIVOR_FBX = os.path.join(REPO_ROOT, "Assets", "Art", "Characters", "Survivor", "Survivor.fbx")
OUT_FBX = os.path.join(REPO_ROOT, "Assets", "Art", "Characters", "Survivor", "Animations", "StrafeRight.fbx")
RENDER_DIR = "/tmp/survivor_strafe_renders"

N_STEPS = 12  # frames 1..13 (13 == 1 for seamless loop; 0.40s at 30fps, 1.20m cycle -> 3.0 m/s)


def smoothstep(t: float) -> float:
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def build_strafe_right():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SURVIVOR_FBX)

    rig = bpy.data.objects["Survivor_Rig"]
    scene = bpy.context.scene
    scene.render.fps = 30
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="POSE")

    pb = rig.pose.bones
    for b in pb:
        b.rotation_mode = "QUATERNION"

    # Measure rest hip and ankle heights
    hips_rest = (rig.matrix_world @ rig.data.bones["mixamorig:Hips"].head_local).copy()
    l_foot_rest = (rig.matrix_world @ rig.data.bones["mixamorig:LeftFoot"].head_local).copy()
    ankle_z = l_foot_rest.z

    # Frame 0: clean model rest pose so FBX avatar keeps Survivor.fbx rest
    scene.frame_set(0)
    for b in pb:
        b.rotation_quaternion = (1, 0, 0, 0)
        b.location = (0, 0, 0)
        b.keyframe_insert("rotation_quaternion", frame=0)
        if b.parent is None:
            b.keyframe_insert("location", frame=0)

    grounded_feet = {}

    for frame in range(1, N_STEPS + 2):
        scene.frame_set(frame)
        phi = ((frame - 1) % N_STEPS) / float(N_STEPS)  # 0..1, frame N_STEPS+1 == frame 1

        # Reset all bones before solving each frame cleanly
        for b in pb:
            b.rotation_quaternion = (1, 0, 0, 0)
            b.location = (0, 0, 0)

        # Athletic upright crouch-ready pelvis height with double-bounce
        hip_dz = -0.065 + 0.020 * math.cos(4.0 * math.pi * phi)
        hip_yaw = math.radians(5.0 * math.sin(2.0 * math.pi * phi))
        hips_b = pb["mixamorig:Hips"]
        hips_b.location = (0.0, 0.0, hip_dz)
        hips_b.rotation_quaternion = apl.Euler((0.0, 0.0, hip_yaw), "XYZ").to_quaternion() if hasattr(apl, "Euler") else hips_b.rotation_quaternion

        from mathutils import Euler
        hips_b.rotation_quaternion = Euler((math.radians(6.0), 0.0, hip_yaw), "XYZ").to_quaternion()

        # Keep spine & chest upright and facing straight ahead (-Y in Blender)
        pb["mixamorig:Spine"].rotation_quaternion = Euler((math.radians(4.0), 0.0, -hip_yaw * 0.4), "XYZ").to_quaternion()
        pb["mixamorig:Spine1"].rotation_quaternion = Euler((math.radians(3.0), 0.0, -hip_yaw * 0.3), "XYZ").to_quaternion()
        pb["mixamorig:Spine2"].rotation_quaternion = Euler((math.radians(2.0), 0.0, -hip_yaw * 0.3), "XYZ").to_quaternion()
        bpy.context.view_layer.update()

        # Head always looks straight ahead (-Y) for 1st-person coordination
        head_pos = rig.matrix_world @ pb["mixamorig:Head"].head
        apl.aim_head_at_world("Survivor_Rig", head_pos + Vector((0.0, -2.0, 0.02)), bone_prefix="mixamorig:")

        # True directional lateral stride (Rightward travel is -X in Blender, so BOTH stance feet push strictly in +X!)
        # 14 cm Y-lane separation (Right front y=-0.07, Left rear y=+0.07) prevents leg collision during cross-over.
        if phi <= 0.5:
            u = phi * 2.0
            rx = -0.44 + 0.60 * u
            rz = ankle_z
            lx = 0.44 - 0.60 * smoothstep(u)
            lz = ankle_z + 0.16 * math.sin(math.pi * u)
            grounded_feet[frame] = ("R",)
        else:
            u = (phi - 0.5) * 2.0
            lx = -0.16 + 0.60 * u
            lz = ankle_z
            rx = 0.16 - 0.60 * smoothstep(u)
            rz = ankle_z + 0.16 * math.sin(math.pi * u)
            grounded_feet[frame] = ("L",)

        r_target = Vector((rx, -0.07, rz))
        l_target = Vector((lx, 0.07, lz))

        # Solve both legs with forward-pointing anatomical knee poles
        for side, target in (("Right", r_target), ("Left", l_target)):
            upper_n = f"mixamorig:{side}UpLeg"
            lower_n = f"mixamorig:{side}Leg"
            foot_n = f"mixamorig:{side}Foot"
            pole = apl.compute_anatomical_pole(
                "Survivor_Rig", side, "leg", target, bone_prefix="mixamorig:"
            )
            apl.aim_bone_chain_two_bone("Survivor_Rig", upper_n, lower_n, foot_n, target, pole_world=pole)
            apl.pose_foot_ground_or_air(
                "Survivor_Rig", side, mode="flat", forward_dir_world=(0.0, -1.0, 0.0), bone_prefix="mixamorig:"
            )

        # Compact athletic arm guard (elbows bent ~75 deg, clear of torso, facing forward)
        arm_sway = 0.045 * math.sin(2.0 * math.pi * phi)
        for side, x_sign in (("Left", 1.0), ("Right", -1.0)):
            clav_n = f"mixamorig:{side}Shoulder"
            upper_n = f"mixamorig:{side}Arm"
            lower_n = f"mixamorig:{side}ForeArm"
            hand_n = f"mixamorig:{side}Hand"
            hand_target = apl.chest_rel_to_world(
                "Survivor_Rig", (x_sign * (0.24 + arm_sway), 0.28, -0.14), bone_prefix="mixamorig:"
            )
            elb_pole = apl.chest_rel_to_world(
                "Survivor_Rig", (x_sign * 0.45, -0.25, -0.35), bone_prefix="mixamorig:"
            )
            apl.aim_bone_chain_two_bone(
                "Survivor_Rig", upper_n, lower_n, hand_n, hand_target, pole_world=elb_pole, clavicle_bone=clav_n
            )
            palm_in = apl.chest_dir_to_world("Survivor_Rig", (-x_sign, 0.2, 0.0), bone_prefix="mixamorig:")
            apl.orient_hand_from_forearm("Survivor_Rig", side, palm_normal_world=palm_in, bone_prefix="mixamorig:")

        # Keyframe all pose bones
        for b in pb:
            b.keyframe_insert("rotation_quaternion", frame=frame)
            if b.parent is None:
                b.keyframe_insert("location", frame=frame)

    scene.frame_start = 1
    scene.frame_end = N_STEPS + 1

    os.makedirs(RENDER_DIR, exist_ok=True)
    report = apl.run_animation_quality_gate(
        "Survivor_Rig",
        1,
        N_STEPS + 1,
        RENDER_DIR,
        key_frames=[1, 4, 8, 12, N_STEPS + 1],
        grounded_feet=grounded_feet,
        bone_prefix="mixamorig:",
        profile="upright",
        check_loop_closure=True,
        raise_on_fail=False,
    )
    print("STRAFE_GATE:", report["passed"], "warnings:", report["warnings"])
    assert report["passed"], f"Quality gate failed: {report['warnings']}"

    # Export from frame 0 rest so Unity Humanoid avatar matches Survivor.fbx rest
    scene.frame_set(0)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        object_types={"ARMATURE"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_use_all_bones=True,
        bake_anim_force_startend_keying=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_anim_simplify_factor=0.0,
    )
    print("Exported StrafeRight.fbx to:", OUT_FBX)


if __name__ == "__main__":
    build_strafe_right()
