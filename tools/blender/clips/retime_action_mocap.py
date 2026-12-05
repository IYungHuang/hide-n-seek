"""Clean, zero horizontal root motion, trim, and export Mixamo mocap clips for Survivor.

Produces Jump.fbx, RunningJump.fbx, Throw.fbx in ~/Downloads/3d準備/ActionPack/
and renders clay validation views to /tmp/mocap_eval/<clip>/.
"""

import os
import sys

import bpy

TOOLS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if TOOLS_DIR not in sys.path:
    sys.path.insert(0, TOOLS_DIR)

import anim_pipeline_lib as L  # noqa: E402

RIG_NAME = "Survivor_Rig"
SURVIVOR_FBX = "/Users/appgongyong/hide-n-seek/Assets/Art/Characters/Survivor/Survivor.fbx"
EVAL_ROOT = "/tmp/mocap_eval"
OUT_ROOT = os.path.expanduser("~/Downloads/3d準備/ActionPack")

CLIPS = [
    # (clip_name, src_fbx, trim_start, trim_end, eval_frames)
    ("Jump", "/Users/appgongyong/Downloads/Jumping.fbx", 10, 44, [15]),
    ("RunningJump", "/Users/appgongyong/Downloads/Jump.fbx", 1, 27, [12]),
    ("Throw", "/Users/appgongyong/Downloads/Throw (1).fbx", 16, 50, [10, 18]),
]


def iter_fcurves(act):
    if hasattr(act, "layers"):
        for layer in act.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    for fc in bag.fcurves:
                        yield fc
    elif hasattr(act, "fcurves"):
        for fc in act.fcurves:
            yield fc


def process_clip(clip_name, src_fbx, trim_start, trim_end, eval_frames):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SURVIVOR_FBX)
    surv_arm = L.find_armature(RIG_NAME)

    existing_objs = set(bpy.data.objects)
    existing_acts = set(bpy.data.actions)

    bpy.ops.import_scene.fbx(filepath=src_fbx)
    new_objs = [o for o in bpy.data.objects if o not in existing_objs]
    new_acts = [a for a in bpy.data.actions if a not in existing_acts]
    new_arms = [o for o in new_objs if o.type == "ARMATURE"]
    src_scale = new_arms[0].scale.x if new_arms else 0.01
    act = new_acts[0] if new_acts else new_arms[0].animation_data.action

    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)

    shift = trim_start - 1
    for fc in iter_fcurves(act):
        is_hips_loc = fc.data_path == 'pose.bones["mixamorig:Hips"].location'
        for kp in fc.keyframe_points:
            if shift != 0:
                kp.co.x -= shift
                kp.handle_left.x -= shift
                kp.handle_right.x -= shift
            if is_hips_loc:
                if fc.array_index in (0, 2):
                    kp.co.y = 0.0
                    kp.handle_left.y = 0.0
                    kp.handle_right.y = 0.0
                else:
                    kp.co.y *= src_scale
                    kp.handle_left.y *= src_scale
                    kp.handle_right.y *= src_scale

    if surv_arm.animation_data is None:
        surv_arm.animation_data_create()
    surv_arm.animation_data.action = act
    if hasattr(act, "slots") and act.slots:
        surv_arm.animation_data.action_slot = act.slots[0]

    new_end = trim_end - trim_start + 1
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.render.fps_base = 1.0
    scene.frame_start = 1
    scene.frame_end = new_end

    eval_dir = os.path.join(EVAL_ROOT, clip_name)
    os.makedirs(eval_dir, exist_ok=True)
    for ef in eval_frames:
        L.capture_validation_views(
            eval_dir,
            frame=ef,
            armature_name=RIG_NAME,
            views=("three_quarter",),
            include_fpv=False,
        )

    out_fbx = os.path.join(OUT_ROOT, f"{clip_name}.fbx")
    L.bake_and_export_unity_fbx(
        out_fbx,
        frame_start=1,
        frame_end=new_end,
        armature_name=RIG_NAME,
        clip_name=clip_name,
        character_id="survivor",
    )
    return out_fbx, new_end


def main():
    os.makedirs(EVAL_ROOT, exist_ok=True)
    os.makedirs(OUT_ROOT, exist_ok=True)
    for clip_name, src_fbx, t_start, t_end, eval_frames in CLIPS:
        out_fbx, nframes = process_clip(clip_name, src_fbx, t_start, t_end, eval_frames)
        print(f"EXPORTED {clip_name}: {out_fbx} ({nframes}f)")


if __name__ == "__main__":
    main()
