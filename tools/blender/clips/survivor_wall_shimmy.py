"""Procedural Survivor wall-shimmy (back to wall, side step toward character's right = -X).

Run inside Blender (BlenderMCP execute_blender_code or `blender -b file --python`).
Armature faces -Y, wall plane is at +Y behind the character. 30-frame loop, frames 1..31.
No root motion: stance feet slide backwards relative to the body at STRIDE_SPEED so feet stay planted in world.
"""
import math
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, "/Users/appgongyong/hide-n-seek/tools/blender")
import anim_pipeline_lib as L  # noqa: E402

P = "mixamorig:"
ARM = None
FRAMES = 30
STRIDE_SPEED = 0.4   # m/s of body travel (visual only, no root motion)
STANCE = 0.6          # fraction of cycle a foot is planted
CROUCH = 0.03
SPINE_LEAN_DEG = -3.0  # per spine bone; negative leans chest toward +Y (the wall)


def rot_about_head(pb, axis, deg):
    h = pb.head.copy()
    R = Matrix.Rotation(math.radians(deg), 4, axis)
    pb.matrix = Matrix.Translation(h) @ R @ Matrix.Translation(-h) @ pb.matrix
    bpy.context.view_layer.update()


def reset_pose(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()


def foot_target(rest, phase, mirror_sign):
    """rest: Vector ankle rest world pos. Returns world ankle target for given phase 0..1."""
    u = phase % 1.0
    half = STRIDE_SPEED * (STANCE) / 2.0
    if u < STANCE:
        k = u / STANCE
        x = rest.x + (-half + 2 * half * k)           # stance: foot slides +X relative to body
        return Vector((x, rest.y, rest.z))
    k = (u - STANCE) / (1.0 - STANCE)
    x = rest.x + (half - 2 * half * k)               # swing: foot returns toward -X
    lift = 0.09 * math.sin(math.pi * k)
    y = rest.y + 0.05 * mirror_sign * math.sin(math.pi * k)
    return Vector((x, y, rest.z + lift))


def build():
    global ARM
    ARM = L.find_armature(armature_name="Survivor_Rig")
    bpy.context.view_layer.objects.active = ARM
    bpy.ops.object.mode_set(mode="POSE")
    reset_pose(ARM)
    pb = ARM.pose.bones
    rest_hips = pb[P + "Hips"].head.copy()
    rest_foot = {s: pb[P + s + "Foot"].matrix.copy() for s in ("Left", "Right")}
    rest_ankle = {s: rest_foot[s].translation.copy() for s in rest_foot}
    rest_foot_rot = {s: rest_foot[s].to_3x3().to_4x4() for s in rest_foot}

    scn = bpy.context.scene
    scn.render.fps = 30
    scn.frame_start, scn.frame_end = 1, FRAMES + 1
    if ARM.animation_data:
        ARM.animation_data_clear()

    for i in range(FRAMES + 1):
        f = 1 + i
        ph = (i % FRAMES) / FRAMES
        reset_pose(ARM)
        # hips: crouch, double-frequency bob, small lateral sway
        hip_world = rest_hips + Vector((0.02 * math.sin(2 * math.pi * ph), 0.0,
                                        -CROUCH + 0.015 * math.cos(4 * math.pi * ph)))
        h = pb[P + "Hips"]
        delta = hip_world - h.head
        h.matrix = Matrix.Translation(delta) @ h.matrix
        bpy.context.view_layer.update()
        # torso lean toward the wall
        for s in ("Spine", "Spine1", "Spine2"):
            rot_about_head(pb[P + s], "X", SPINE_LEAN_DEG)
        # head upright: counter the lean (look direction is camera-driven at runtime)
        rot_about_head(pb[P + "Head"], "X", -SPINE_LEAN_DEG * 3 * 0.8)
        # arms: bring down along the body then press back toward the wall, with a slight drag
        drag = 1.5 * math.sin(2 * math.pi * ph)
        rot_about_head(pb[P + "LeftArm"], "Y", 28)
        rot_about_head(pb[P + "RightArm"], "Y", -28)
        rot_about_head(pb[P + "LeftArm"], "X", 13 + drag)
        rot_about_head(pb[P + "RightArm"], "X", 13 - drag)
        rot_about_head(pb[P + "LeftForeArm"], "X", 2)
        rot_about_head(pb[P + "RightForeArm"], "X", 2)
        # legs: IK feet. Right foot leads (character's right = -X). Phase offset 0.5 between feet.
        for side, off, sgn in (("Right", 0.0, 1.0), ("Left", 0.5, -1.0)):
            tgt = foot_target(rest_ankle[side], ph + off, sgn)
            knee = pb[P + side + "Leg"].head
            pole = Vector((knee.x, knee.y - 1.0, knee.z + 0.3))
            L.aim_bone_chain_two_bone("Survivor_Rig", P + side + "UpLeg", P + side + "Leg",
                                      P + side + "Foot", tgt, pole, frame=None)
            bpy.context.view_layer.update()
            fp = pb[P + side + "Foot"]
            fp.matrix = Matrix.Translation(fp.head) @ rest_foot_rot[side]
            bpy.context.view_layer.update()
        # key everything
        for b in ARM.pose.bones:
            b.keyframe_insert("location", frame=f)
            b.keyframe_insert("rotation_quaternion", frame=f)
    scn.frame_set(1)
    ARM.animation_data.action.name = "Survivor_WallShimmy_R"
    return ARM.animation_data.action.name


if __name__ in ("__main__", "builtins") or True:
    print("built:", build())
