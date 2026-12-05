"""Procedural Blender animations for Survivor: Jump, RunningJump, Throw, JamDoor, Lockpick.

100% original procedural authoring via anim_pipeline_lib (D-008 compliant).
Run inside Blender (e.g. `blender -b --python survivor_action_pack.py`) to generate
validation clay renders in /tmp/action_pack_eval_v2/<clip>/ and export FBXs to
~/Downloads/3d準備/ActionPack/.
"""

import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

TOOLS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if TOOLS_DIR not in sys.path:
    sys.path.insert(0, TOOLS_DIR)

import anim_pipeline_lib as L  # noqa: E402

P = "mixamorig:"
RIG_NAME = "Survivor_Rig"
SURVIVOR_FBX = "/Users/appgongyong/hide-n-seek/Assets/Art/Characters/Survivor/Survivor.fbx"
EVAL_ROOT = "/tmp/action_pack_eval_v2"
OUT_ROOT = os.path.expanduser("~/Downloads/3d準備/ActionPack")


def ensure_rig():
    try:
        arm = L.find_armature(RIG_NAME)
        if arm is not None:
            return arm
    except ValueError:
        pass
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SURVIVOR_FBX)
    arm = L.find_armature(RIG_NAME)
    if arm is None:
        raise RuntimeError(f"Could not find armature {RIG_NAME} after importing {SURVIVOR_FBX}")
    return arm


def reset_pose_bones_only(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def reset_pose(arm):
    if arm.animation_data and arm.animation_data.action:
        arm.animation_data.action = None
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    reset_pose_bones_only(arm)
    bpy.context.view_layer.update()


def rot_world_axis(arm, bone_name, axis_world, angle_deg, frame=None):
    """Apply a rotation around a world-space axis relative to the bone's rest pose."""
    pb = arm.pose.bones.get(bone_name)
    if pb is None:
        return
    pb.rotation_mode = "QUATERNION"
    rest_3x3 = pb.bone.matrix_local.to_3x3()
    r_world = Matrix.Rotation(math.radians(angle_deg), 3, Vector(axis_world).normalized())
    local_mat = rest_3x3.inverted() @ r_world @ rest_3x3
    pb.rotation_quaternion = local_mat.to_quaternion()
    if frame is not None:
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)


def set_hips_offset_world(arm, dx=0.0, dy=0.0, dz=0.0, frame=None):
    """Translate Hips in world space (converted to Hips local rest space)."""
    pb = arm.pose.bones.get(f"{P}Hips")
    if pb is None:
        return
    rest_3x3 = pb.bone.matrix_local.to_3x3()
    world_vec = Vector((dx, dy, dz))
    inv_arm = arm.matrix_world.to_3x3().inverted()
    arm_vec = inv_arm @ world_vec
    pb.location = rest_3x3.inverted() @ arm_vec
    if frame is not None:
        pb.keyframe_insert(data_path="location", frame=frame)


def key_all_used(arm, frame):
    for pb in arm.pose.bones:
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        if pb.name == f"{P}Hips":
            pb.keyframe_insert(data_path="location", frame=frame)


def aim_limb(arm, upper, lower, end, target_world, pole_world, frame):
    L.aim_bone_chain_two_bone(
        RIG_NAME,
        f"{P}{upper}",
        f"{P}{lower}",
        f"{P}{end}",
        Vector(target_world),
        Vector(pole_world),
        frame=frame,
    )


def get_rest_world_pos(arm, bone_name):
    pb = arm.pose.bones[bone_name]
    return arm.matrix_world @ pb.bone.head_local


def set_fps(scene, fps=30):
    scene.render.fps = fps
    scene.render.fps_base = 1.0


def build_jump(arm):
    """Standing jump (25f, 30fps): fast takeoff, knees tucked under chest, arms swept back-out."""
    scene = bpy.context.scene
    set_fps(scene, 30)
    reset_pose(arm)
    scene.frame_start = 1
    scene.frame_end = 25

    lf_rest = get_rest_world_pos(arm, f"{P}LeftFoot")
    rf_rest = get_rest_world_pos(arm, f"{P}RightFoot")

    # (frame, hdz, hdy, pitch, l_foot_offset, r_foot_offset, l_hand, r_hand, arm_pole_y)
    poses = [
        # 1: Quick launch crouch (no sluggish pre-squat)
        (1, -0.10, 0.02, 16.0, (0.0, 0.0, 0.0), (0.0, 0.0, 0.0), (0.28, 0.24, 0.90), (-0.28, 0.24, 0.90), 0.30),
        # 4: Upward launch extension
        (4, 0.12, -0.02, -6.0, (0.0, 0.04, 0.10), (0.0, 0.04, 0.10), (0.32, -0.10, 1.35), (-0.32, -0.10, 1.35), 0.25),
        # 12: Mid-air apex: both knees tucked high, arms swept back-out for balance
        (12, 0.42, -0.02, 14.0, (0.02, -0.20, 0.62), (-0.02, -0.16, 0.56), (0.42, 0.26, 1.32), (-0.42, 0.26, 1.32), 0.35),
        # 19: Descent legs reaching down
        (19, 0.14, 0.0, 10.0, (0.0, -0.06, 0.16), (0.0, -0.06, 0.16), (0.36, 0.08, 1.15), (-0.36, 0.08, 1.15), 0.30),
        # 25: Soft landing absorption
        (25, -0.12, 0.02, 18.0, (0.0, 0.0, 0.0), (0.0, 0.0, 0.0), (0.30, 0.12, 0.88), (-0.30, 0.12, 0.88), 0.30),
    ]

    for f, hdz, hdy, pitch, lfo, rfo, lh, rh, apy in poses:
        scene.frame_set(f)
        reset_pose_bones_only(arm)
        set_hips_offset_world(arm, 0.0, hdy, hdz, frame=f)
        rot_world_axis(arm, f"{P}Hips", (1, 0, 0), pitch * 0.35, frame=f)
        rot_world_axis(arm, f"{P}Spine", (1, 0, 0), pitch * 0.35, frame=f)
        rot_world_axis(arm, f"{P}Spine1", (1, 0, 0), pitch * 0.30, frame=f)
        rot_world_axis(arm, f"{P}Head", (1, 0, 0), -pitch * 0.50, frame=f)
        bpy.context.view_layer.update()

        l_target = (lf_rest.x + lfo[0], lf_rest.y + lfo[1], lf_rest.z + lfo[2])
        r_target = (rf_rest.x + rfo[0], rf_rest.y + rfo[1], rf_rest.z + rfo[2])
        aim_limb(arm, "LeftUpLeg", "LeftLeg", "LeftFoot", l_target, (lf_rest.x + 0.08, -0.85, 0.60 + lfo[2]), f)
        aim_limb(arm, "RightUpLeg", "RightLeg", "RightFoot", r_target, (rf_rest.x - 0.08, -0.85, 0.60 + rfo[2]), f)
        aim_limb(arm, "LeftArm", "LeftForeArm", "LeftHand", lh, (0.50, apy, 1.15), f)
        aim_limb(arm, "RightArm", "RightForeArm", "RightHand", rh, (-0.50, apy, 1.15), f)
        key_all_used(arm, f)


def build_running_jump(arm):
    """Running parkour jump (26f, 30fps): front leg extended forward, back leg folded behind."""
    scene = bpy.context.scene
    set_fps(scene, 30)
    reset_pose(arm)
    scene.frame_start = 1
    scene.frame_end = 26

    lf_rest = get_rest_world_pos(arm, f"{P}LeftFoot")
    rf_rest = get_rest_world_pos(arm, f"{P}RightFoot")

    poses = [
        # 1: Forward-leaning sprint takeoff
        (1, -0.04, -0.04, 22.0, (0.02, -0.22, 0.14), (-0.02, 0.18, 0.06), (0.28, 0.20, 1.05), (-0.28, -0.32, 1.28)),
        # 11: Mid-air stride apex: left leg forward stride, right leg folded behind
        (11, 0.36, -0.06, 26.0, (0.04, -0.48, 0.30), (-0.04, 0.36, 0.42), (0.34, 0.28, 1.28), (-0.26, -0.38, 1.48)),
        # 19: Landing reach
        (19, 0.10, -0.02, 20.0, (0.02, -0.26, 0.12), (-0.02, 0.18, 0.18), (0.32, 0.15, 1.15), (-0.30, -0.24, 1.26)),
        # 26: Forward run-out absorption
        (26, -0.06, 0.0, 18.0, (0.02, -0.10, 0.0), (-0.02, 0.12, 0.02), (0.28, 0.08, 1.02), (-0.28, -0.14, 1.10)),
    ]

    for f, hdz, hdy, pitch, lfo, rfo, lh, rh in poses:
        scene.frame_set(f)
        reset_pose_bones_only(arm)
        set_hips_offset_world(arm, 0.0, hdy, hdz, frame=f)
        rot_world_axis(arm, f"{P}Hips", (1, 0, 0), pitch * 0.35, frame=f)
        rot_world_axis(arm, f"{P}Spine", (1, 0, 0), pitch * 0.35, frame=f)
        rot_world_axis(arm, f"{P}Spine1", (1, 0, 0), pitch * 0.30, frame=f)
        rot_world_axis(arm, f"{P}Head", (1, 0, 0), -pitch * 0.55, frame=f)
        bpy.context.view_layer.update()

        l_target = (lf_rest.x + lfo[0], lf_rest.y + lfo[1], lf_rest.z + lfo[2])
        r_target = (rf_rest.x + rfo[0], rf_rest.y + rfo[1], rf_rest.z + rfo[2])
        aim_limb(arm, "LeftUpLeg", "LeftLeg", "LeftFoot", l_target, (lf_rest.x + 0.08, -0.95, 0.65 + lfo[2]), f)
        aim_limb(arm, "RightUpLeg", "RightLeg", "RightFoot", r_target, (rf_rest.x - 0.08, -0.60, 0.35 + rfo[2]), f)
        aim_limb(arm, "LeftArm", "LeftForeArm", "LeftHand", lh, (0.48, 0.35, 1.15), f)
        aim_limb(arm, "RightArm", "RightForeArm", "RightHand", rh, (-0.46, 0.05, 1.18), f)
        key_all_used(arm, f)


def build_throw(arm):
    """Snappy overhand throw (25f, 30fps): immediate high wind-up, fast whip release, clean elbow clearance."""
    scene = bpy.context.scene
    set_fps(scene, 30)
    reset_pose(arm)
    scene.frame_start = 1
    scene.frame_end = 25

    lf_rest = get_rest_world_pos(arm, f"{P}LeftFoot")
    rf_rest = get_rest_world_pos(arm, f"{P}RightFoot")

    # (frame, hdz, yaw, pitch, lh, l_pole, rh, r_pole)
    poses = [
        # 1: Coiled high-overhand wind-up (left elbow pushed out so it never clips jacket)
        (1, -0.04, -28.0, 6.0, (0.18, -0.48, 1.32), (0.50, -0.10, 1.20), (-0.32, 0.18, 1.66), (-0.58, 0.15, 1.38)),
        # 6: Explosive whip release
        (6, -0.05, 18.0, 18.0, (0.34, 0.08, 1.14), (0.52, 0.18, 1.12), (-0.08, -0.62, 1.46), (-0.44, -0.15, 1.32)),
        # 13: Follow-through across body
        (13, -0.04, 24.0, 14.0, (0.36, 0.12, 1.06), (0.52, 0.22, 1.08), (0.16, -0.42, 0.96), (-0.28, -0.20, 1.06)),
        # 25: Return to ready stance
        (25, -0.02, 0.0, 6.0, (0.26, -0.20, 1.12), (0.48, 0.12, 1.08), (-0.26, -0.20, 1.14), (-0.48, 0.12, 1.10)),
    ]

    for f, hdz, yaw, pitch, lh, l_pole, rh, r_pole in poses:
        scene.frame_set(f)
        reset_pose_bones_only(arm)
        set_hips_offset_world(arm, 0.0, 0.0, hdz, frame=f)
        rot_world_axis(arm, f"{P}Hips", (0, 0, 1), yaw * 0.4, frame=f)
        rot_world_axis(arm, f"{P}Spine", (0, 0, 1), yaw * 0.3, frame=f)
        rot_world_axis(arm, f"{P}Spine1", (0, 0, 1), yaw * 0.3, frame=f)
        rot_world_axis(arm, f"{P}Spine2", (1, 0, 0), pitch, frame=f)
        rot_world_axis(arm, f"{P}Head", (0, 0, 1), -yaw * 0.6, frame=f)
        bpy.context.view_layer.update()

        aim_limb(arm, "LeftUpLeg", "LeftLeg", "LeftFoot", (lf_rest.x + 0.06, lf_rest.y - 0.10, lf_rest.z), (0.20, -0.65, 0.45), f)
        aim_limb(arm, "RightUpLeg", "RightLeg", "RightFoot", (rf_rest.x - 0.06, rf_rest.y + 0.10, rf_rest.z), (-0.20, -0.65, 0.45), f)
        aim_limb(arm, "LeftArm", "LeftForeArm", "LeftHand", lh, l_pole, f)
        aim_limb(arm, "RightArm", "RightForeArm", "RightHand", rh, r_pole, f)
        key_all_used(arm, f)


def build_jam_door(arm):
    """One-knee kneel door jammer (33f, 30fps): left foot planted forward, right knee down."""
    scene = bpy.context.scene
    set_fps(scene, 30)
    reset_pose(arm)
    scene.frame_start = 1
    scene.frame_end = 33

    lf_rest = get_rest_world_pos(arm, f"{P}LeftFoot")
    rf_rest = get_rest_world_pos(arm, f"{P}RightFoot")

    l_stand = (lf_rest.x + 0.04, lf_rest.y - 0.04, lf_rest.z)
    r_stand = (rf_rest.x - 0.04, rf_rest.y + 0.04, rf_rest.z)

    l_kneel = (0.18, -0.14, lf_rest.z)
    r_kneel = (-0.16, 0.36, 0.16)

    # (frame, hdz, hdy, pitch, l_foot, r_foot, r_knee_pole, lh, rh)
    poses = [
        (1, -0.02, 0.0, 6.0, l_stand, r_stand, (-0.18, -0.65, 0.45), (0.22, -0.20, 1.12), (-0.22, -0.20, 1.12)),
        (9, -0.46, 0.02, 24.0, l_kneel, r_kneel, (-0.18, -0.25, 0.05), (0.12, -0.48, 0.22), (-0.12, -0.48, 0.22)),
        (17, -0.48, 0.0, 28.0, l_kneel, r_kneel, (-0.18, -0.25, 0.05), (0.10, -0.55, 0.14), (-0.10, -0.55, 0.14)),
        (24, -0.46, 0.02, 24.0, l_kneel, r_kneel, (-0.18, -0.25, 0.05), (0.12, -0.48, 0.20), (-0.12, -0.48, 0.20)),
        (33, -0.03, 0.0, 8.0, l_stand, r_stand, (-0.18, -0.65, 0.45), (0.22, -0.22, 1.10), (-0.22, -0.22, 1.10)),
    ]

    for f, hdz, hdy, pitch, lft, rft, rkp, lh, rh in poses:
        scene.frame_set(f)
        reset_pose_bones_only(arm)
        set_hips_offset_world(arm, 0.0, hdy, hdz, frame=f)
        rot_world_axis(arm, f"{P}Spine", (1, 0, 0), pitch * 0.45, frame=f)
        rot_world_axis(arm, f"{P}Spine1", (1, 0, 0), pitch * 0.35, frame=f)
        rot_world_axis(arm, f"{P}Spine2", (1, 0, 0), pitch * 0.20, frame=f)
        rot_world_axis(arm, f"{P}Head", (1, 0, 0), -pitch * 0.45, frame=f)
        bpy.context.view_layer.update()

        aim_limb(arm, "LeftUpLeg", "LeftLeg", "LeftFoot", lft, (0.20, -0.70, 0.48), f)
        aim_limb(arm, "RightUpLeg", "RightLeg", "RightFoot", rft, rkp, f)
        aim_limb(arm, "LeftArm", "LeftForeArm", "LeftHand", lh, (0.38, -0.10, 0.55), f)
        aim_limb(arm, "RightArm", "RightForeArm", "RightHand", rh, (-0.38, -0.10, 0.55), f)
        key_all_used(arm, f)


def build_lockpick(arm):
    """One-knee kneel lockpick loop (31f, 30fps): left foot planted, right knee down, hands at lock height."""
    scene = bpy.context.scene
    set_fps(scene, 30)
    reset_pose(arm)
    scene.frame_start = 1
    scene.frame_end = 31

    lf_rest = get_rest_world_pos(arm, f"{P}LeftFoot")
    l_kneel = (0.18, -0.14, lf_rest.z)
    r_kneel = (-0.16, 0.36, 0.16)

    # Seamless 30-frame loop (frame 1 == frame 31)
    poses = [
        (1, -0.44, 18.0, (0.10, -0.48, 0.62), (-0.08, -0.48, 0.60)),
        (8, -0.445, 19.0, (0.10, -0.48, 0.62), (-0.14, -0.51, 0.65)),
        (16, -0.44, 18.0, (0.10, -0.48, 0.62), (-0.06, -0.46, 0.58)),
        (24, -0.445, 19.0, (0.10, -0.48, 0.62), (-0.12, -0.52, 0.66)),
        (31, -0.44, 18.0, (0.10, -0.48, 0.62), (-0.08, -0.48, 0.60)),
    ]

    for f, hdz, pitch, lh, rh in poses:
        scene.frame_set(f)
        reset_pose_bones_only(arm)
        set_hips_offset_world(arm, 0.0, 0.02, hdz, frame=f)
        rot_world_axis(arm, f"{P}Spine", (1, 0, 0), pitch * 0.45, frame=f)
        rot_world_axis(arm, f"{P}Spine1", (1, 0, 0), pitch * 0.35, frame=f)
        rot_world_axis(arm, f"{P}Spine2", (1, 0, 0), pitch * 0.20, frame=f)
        rot_world_axis(arm, f"{P}Head", (1, 0, 0), -pitch * 0.50, frame=f)
        bpy.context.view_layer.update()

        aim_limb(arm, "LeftUpLeg", "LeftLeg", "LeftFoot", l_kneel, (0.20, -0.70, 0.48), f)
        aim_limb(arm, "RightUpLeg", "RightLeg", "RightFoot", r_kneel, (-0.18, -0.25, 0.05), f)
        aim_limb(arm, "LeftArm", "LeftForeArm", "LeftHand", lh, (0.36, -0.10, 0.68), f)
        aim_limb(arm, "RightArm", "RightForeArm", "RightHand", rh, (-0.36, -0.10, 0.68), f)
        key_all_used(arm, f)


def run_all():
    os.makedirs(EVAL_ROOT, exist_ok=True)
    os.makedirs(OUT_ROOT, exist_ok=True)

    arm = ensure_rig()
    clips = [
        ("Jump", build_jump, 1, 25, [12]),
        ("RunningJump", build_running_jump, 1, 26, [11]),
        ("Throw", build_throw, 1, 25, [1, 6]),
        ("JamDoor", build_jam_door, 1, 33, [17]),
        ("Lockpick", build_lockpick, 1, 31, [8]),
    ]

    results = {}
    for clip_name, builder, f_start, f_end, eval_frames in clips:
        builder(arm)
        clip_eval_dir = os.path.join(EVAL_ROOT, clip_name)
        os.makedirs(clip_eval_dir, exist_ok=True)
        for ef in eval_frames:
            L.capture_validation_views(
                clip_eval_dir,
                frame=ef,
                armature_name=RIG_NAME,
                views=("three_quarter", "side"),
                include_fpv=False,
            )
        out_fbx = os.path.join(OUT_ROOT, f"{clip_name}.fbx")
        L.bake_and_export_unity_fbx(
            out_fbx,
            frame_start=f_start,
            frame_end=f_end,
            armature_name=RIG_NAME,
            clip_name=clip_name,
            character_id="survivor",
        )
        results[clip_name] = {"fbx": out_fbx, "eval_dir": clip_eval_dir, "frames": eval_frames}
    return results


if __name__ == "__main__":
    print(run_all())
