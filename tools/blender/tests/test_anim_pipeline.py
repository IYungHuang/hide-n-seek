"""Headless Blender automated unit & regression test suite for anim_pipeline_lib.

Run from repo root:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python tools/blender/tests/test_anim_pipeline.py
"""

from __future__ import annotations

import math
import os
import sys
import tempfile
import unittest

import bpy
import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector

TESTS_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_TOOLS_DIR = os.path.dirname(TESTS_DIR)
REPO_ROOT = os.path.dirname(os.path.dirname(BLENDER_TOOLS_DIR))
if BLENDER_TOOLS_DIR not in sys.path:
    sys.path.insert(0, BLENDER_TOOLS_DIR)

import anim_pipeline_lib as lib  # noqa: E402

SURVIVOR_FBX = os.path.join(REPO_ROOT, "Assets/Art/Characters/Survivor/Survivor.fbx")
STALKER_FBX = os.path.join(REPO_ROOT, "Assets/Art/Characters/StalkerOni.fbx")
HEAVY_FBX = os.path.join(REPO_ROOT, "Assets/Art/Characters/HeavyOni.fbx")


def _import_clean_fbx(fbx_path: str, fps: int = 30):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arm = lib.find_armature()
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.matrix_basis.identity()
    scene = bpy.context.scene
    scene.render.fps = fps
    scene.frame_start = 0
    scene.frame_end = 10
    act = bpy.data.actions.new("TestAction")
    lib.bind_action_compat(arm, act)
    return arm, act


class AnimPipelineTests(unittest.TestCase):
    def test_01_multi_rig_compat_and_fist_idempotence(self):
        configs = [
            (SURVIVOR_FBX, "mixamorig:", True),
            (STALKER_FBX, "mixamorig:", True),
            (HEAVY_FBX, "", False),
        ]
        palm_normals = [
            (0.0, 0.0, -1.0),
            (1.0, 0.0, 0.0),
            (0.0, -1.0, 0.0),
            (0.0, 0.0, 1.0),
            (-0.7, -0.3, -0.6),
        ]
        for fbx_path, prefix, has_fingers in configs:
            arm, _ = _import_clean_fbx(fbx_path)
            hips = lib._get_pbone(arm, "Hips", prefix)
            self.assertIsNotNone(hips, f"Hips missing on {fbx_path}")
            hloc = arm.matrix_world @ hips.head

            prev_quats: dict[str, Quaternion] = {}
            for i, pn in enumerate(palm_normals):
                for side in ("Left", "Right"):
                    sx = 0.25 if side == "Left" else -0.25
                    tgt = hloc + Vector((sx, -0.45, 0.15 + 0.05 * (i % 3)))
                    pole = lib.compute_anatomical_pole(arm.name, side, "arm", tgt, bone_prefix=prefix)
                    ua = lib._resolve_bone_name(arm, f"{side}Arm", prefix)
                    fa = lib._resolve_bone_name(arm, f"{side}ForeArm", prefix)
                    ha = lib._resolve_bone_name(arm, f"{side}Hand", prefix)
                    lib.aim_bone_chain_two_bone(arm.name, ua, fa, ha, tgt, pole, frame=i, soft_limit=0.96)
                    lib.orient_hand_from_forearm(arm.name, side, palm_normal_world=pn, bone_prefix=prefix, frame=i)
                    lib.pose_hand_fist(arm.name, side, curl=1.0, bone_prefix=prefix, frame=i)

                    if has_fingers:
                        for bshort in (f"{side}HandIndex1", f"{side}HandMiddle1", f"{side}HandThumb1"):
                            pb = lib._get_pbone(arm, bshort, prefix)
                            self.assertIsNotNone(pb)
                            q = pb.rotation_quaternion.copy()
                            if bshort not in prev_quats:
                                prev_quats[bshort] = q
                            else:
                                dot = abs(q.dot(prev_quats[bshort]))
                                self.assertGreater(
                                    dot, 0.99999,
                                    f"{fbx_path} {bshort} drifted across pose {i}: dot={dot}"
                                )

    def test_02_pelvis_leg_pole_and_shin_twist_alignment(self):
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        # Twist spine +45 deg yaw; pelvis remains forward
        for bshort in ("Spine", "Spine1", "Spine2"):
            pb = lib._get_pbone(arm, bshort, "mixamorig:")
            pb.rotation_quaternion = Euler((0.0, 0.0, math.radians(15.0)), "XYZ").to_quaternion()
        bpy.context.view_layer.update()

        mw = arm.matrix_world
        r_hip = mw @ lib._get_pbone(arm, "RightUpLeg", "mixamorig:").head
        tgt = r_hip + Vector((0.0, -0.10, -0.55))
        pole = lib.compute_anatomical_pole(arm.name, "Right", "leg", tgt, bone_prefix="mixamorig:")
        mid = (r_hip + tgt) * 0.5
        self.assertLess(abs(pole.x - mid.x), 0.16, f"Leg pole dragged sideways by twisted spine: {pole}")

        lib.solve_leg_ik_with_foot(
            arm.name, "Right", (r_hip.x, r_hip.y - 0.10, 0.0),
            mode="flat", forward_dir_world=(0.0, -1.0, 0.0), frame=0,
        )
        audit = lib.audit_pose_anatomy(arm.name, [0], grounded_feet={0: ("Right",)})
        self.assertLessEqual(audit["frames"][0]["right_ankle_twist_deg"], 5.0)

        # High side-kick 'thrust' mode test
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        lib.set_pose_bone_world(arm.name, "mixamorig:Hips", frame=0, world_location=(0.10, 0.0, 0.85), world_rotation_deg=(-30.0, 75.0, 0.0))
        lib.solve_leg_ik_with_foot(
            arm.name, "Left", (0.14, -0.05, 0.0),
            mode="flat", forward_dir_world=(0.8, -0.6, 0.0), frame=0,
        )
        lib.solve_leg_ik_with_foot(
            arm.name, "Right", (0.04, -0.65, 1.25),
            mode="thrust", forward_dir_world=(0.8, 0.0, 0.6), frame=0,
        )
        audit_kick = lib.audit_pose_anatomy(arm.name, [0], grounded_feet={0: ("Left",)})
        self.assertTrue(audit_kick["passed"], f"Thrust kick audit failed: {audit_kick['warnings']}")
        self.assertLessEqual(audit_kick["frames"][0]["right_ankle_twist_deg"], 10.0)

    def test_03_slerp_and_ballistic_arc_math(self):
        v0 = Vector((0.0, -1.0, 0.0))
        v1 = Vector((0.0, 0.8660254, -0.5))  # 150 deg away
        samples = [lib._slerp_dir(v0, v1, t) for t in (0.0, 0.25, 0.5, 0.75, 1.0)]
        for s in samples:
            self.assertAlmostEqual(s.length, 1.0, places=5)
        step_angles = [math.degrees(samples[i].angle(samples[i + 1])) for i in range(4)]
        for ang in step_angles:
            self.assertAlmostEqual(ang, step_angles[0], delta=0.5)

        arc = lib.sample_ballistic_arc(5, 21, (0.0, -0.36, 0.94), (0.0, -1.90, 0.80), apex_z=1.32, fps=30.0)
        self.assertAlmostEqual(arc[5].z, 0.94, places=4)
        self.assertAlmostEqual(arc[21].z, 0.80, places=4)
        self.assertAlmostEqual(max(p.z for p in arc.values()), 1.32, delta=0.005)
        dy = [arc[f + 1].y - arc[f].y for f in range(5, 21)]
        for d in dy:
            self.assertAlmostEqual(d, dy[0], places=5)
        ddz = [arc[f + 2].z - 2.0 * arc[f + 1].z + arc[f].z for f in range(5, 20)]
        for a in ddz:
            self.assertAlmostEqual(a, ddz[0], places=5)
            self.assertLess(a, 0.0)

    def test_04_anatomy_audit_catches_all_skeletal_anti_patterns(self):
        # Clean baseline passes (athletic stance with bent knees & grounded feet)
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        lib.set_pose_bone_world(arm.name, "mixamorig:Hips", frame=0, world_location=(0.0, 0.0, 0.78))
        lib.solve_leg_ik_with_foot(arm.name, "Left", (0.14, -0.08, 0.0), mode="flat", forward_dir_world=(0.0, -1.0, 0.0), frame=0)
        lib.solve_leg_ik_with_foot(arm.name, "Right", (-0.14, -0.08, 0.0), mode="flat", forward_dir_world=(0.0, -1.0, 0.0), frame=0)
        lib.pose_hand_fist(arm.name, "Left", curl=1.0, frame=0)
        lib.pose_hand_fist(arm.name, "Right", curl=1.0, frame=0)
        clean = lib.audit_pose_anatomy(arm.name, [0], grounded_feet={0: ("Left", "Right")})
        self.assertTrue(clean["passed"], f"Clean baseline failed: {clean['warnings']}")

        # 4a. Elbow above shoulder (chicken-wing / mantis)
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        sh_pos = arm.matrix_world @ lib._get_pbone(arm, "RightArm", "mixamorig:").head
        high_pole = sh_pos + Vector((0.0, 0.0, 1.0))
        lib.aim_bone_chain_two_bone(
            arm.name, "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
            sh_pos + Vector((0.0, -0.35, -0.15)), high_pole, frame=0,
        )
        res = lib.audit_pose_anatomy(arm.name, [0])
        self.assertFalse(res["passed"])
        self.assertTrue(any("elbow" in w.lower() for w in res["warnings"]), res["warnings"])

        # 4b. Dorsal backward-bent fingers (-95 deg local X)
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        idx1 = lib._get_pbone(arm, "RightHandIndex1", "mixamorig:")
        idx1.rotation_quaternion = Euler((math.radians(-95.0), 0.0, 0.0), "XYZ").to_quaternion()
        bpy.context.view_layer.update()
        res = lib.audit_pose_anatomy(arm.name, [0])
        self.assertFalse(res["passed"])
        self.assertTrue(any("dorsal" in w.lower() for w in res["warnings"]), res["warnings"])

        # 4c. Single-frame foot snap (> 38 deg/f)
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        rfoot = lib._get_pbone(arm, "RightFoot", "mixamorig:")
        rfoot.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        rfoot.keyframe_insert(data_path="rotation_quaternion", frame=0)
        rfoot.rotation_quaternion = Euler((math.radians(75.0), 0.0, 0.0), "XYZ").to_quaternion()
        rfoot.keyframe_insert(data_path="rotation_quaternion", frame=1)
        res = lib.audit_pose_anatomy(arm.name, [0, 1])
        self.assertFalse(res["passed"])
        self.assertTrue(any("angular snap" in w.lower() for w in res["warnings"]), res["warnings"])

        # 4d. Underground penetration & grounded float
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        lib.set_pose_bone_world(arm.name, "mixamorig:Hips", frame=0, world_location=(0.0, 0.0, 0.85))
        res_pen = lib.audit_pose_anatomy(arm.name, [0], grounded_feet={0: ("Left",)})
        self.assertFalse(res_pen["passed"])
        self.assertTrue(any("penetrated ground" in w.lower() for w in res_pen["warnings"]), res_pen["warnings"])

        lib.set_pose_bone_world(arm.name, "mixamorig:Hips", frame=0, world_location=(0.0, 0.0, 1.08))
        res_flt = lib.audit_pose_anatomy(arm.name, [0], grounded_feet={0: ("Left",)})
        self.assertFalse(res_flt["passed"])
        self.assertTrue(any("floating" in w.lower() for w in res_flt["warnings"]), res_flt["warnings"])

        # 4e. Excessive wrist twist (90 deg twist without forearm sharing)
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        rhand = lib._get_pbone(arm, "RightHand", "mixamorig:")
        rhand.rotation_quaternion = Euler((0.0, math.radians(90.0), 0.0), "XYZ").to_quaternion()
        bpy.context.view_layer.update()
        res_tw = lib.audit_pose_anatomy(arm.name, [0])
        self.assertFalse(res_tw["passed"])
        self.assertTrue(any("wrist twist" in w.lower() for w in res_tw["warnings"]), res_tw["warnings"])

    def test_05_mesh_deformation_audit_catches_rubber_hand_and_torso_clip(self):
        # Clean 3-frame punch with constant fists passes
        arm, act = _import_clean_fbx(SURVIVOR_FBX)
        for f, x_off in ((0, -0.25), (1, -0.15), (2, -0.08)):
            hips = lib._get_pbone(arm, "Hips", "mixamorig:")
            hloc = arm.matrix_world @ hips.head
            tgt = hloc + Vector((x_off, -0.55 - 0.1 * f, 0.30))
            pole = lib.compute_anatomical_pole(arm.name, "Right", "arm", tgt)
            lib.aim_bone_chain_two_bone(arm.name, "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand", tgt, pole, frame=f)
            lib.orient_hand_from_forearm(arm.name, "Right", (0.4, 0.0, -0.9), frame=f)
            lib.pose_hand_fist(arm.name, "Left", curl=1.0, frame=f)
            lib.pose_hand_fist(arm.name, "Right", curl=1.0, frame=f)
        lib.fix_quaternion_continuity(act)
        clean = lib.audit_mesh_deformation(arm.name, [0, 1, 2], constant_hands=True)
        self.assertTrue(clean["passed"], f"Clean mesh failed: {clean['warnings']}")

        # 5a. Inject +95 -> -95 deg finger sign flip (rubber-man midpoint stretch)
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        for finger in ("Index", "Middle", "Ring", "Pinky"):
            pb1 = lib._get_pbone(arm, f"RightHand{finger}1", "mixamorig:")
            pb1.rotation_quaternion = Euler((math.radians(95.0), 0.0, 0.0), "XYZ").to_quaternion()
            pb1.keyframe_insert(data_path="rotation_quaternion", frame=0)
            pb1.rotation_quaternion = -Euler((math.radians(-95.0), 0.0, 0.0), "XYZ").to_quaternion()
            pb1.keyframe_insert(data_path="rotation_quaternion", frame=2)
        res_rubber = lib.audit_mesh_deformation(arm.name, [0, 1, 2], constant_hands=True)
        self.assertFalse(res_rubber["passed"])
        self.assertTrue(
            any("rubber" in w.lower() or "drift" in w.lower() or "span ratio" in w.lower() for w in res_rubber["warnings"]),
            res_rubber["warnings"],
        )

        # 5b. Inject hand inside torso core (clipping)
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        hips_h = arm.matrix_world @ lib._get_pbone(arm, "Hips", "mixamorig:").head
        spine2_t = arm.matrix_world @ lib._get_pbone(arm, "Spine2", "mixamorig:").tail
        torso_mid = hips_h.lerp(spine2_t, 0.5)
        pole = lib.compute_anatomical_pole(arm.name, "Right", "arm", torso_mid)
        lib.aim_bone_chain_two_bone(arm.name, "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand", torso_mid, pole, frame=0)
        res_clip = lib.audit_mesh_deformation(arm.name, [0])
        self.assertFalse(res_clip["passed"])
        self.assertTrue(any("torso core" in w.lower() for w in res_clip["warnings"]), res_clip["warnings"])

    def test_06_render_diagnostic_suite_pixel_gate_and_unified_gate(self):
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        for f in (0, 1, 2):
            lib.set_pose_bone_world(arm.name, "mixamorig:Hips", frame=f, world_location=(0.0, 0.0, 0.78))
            lib.solve_leg_ik_with_foot(arm.name, "Left", (0.14, -0.08, 0.0), mode="flat", forward_dir_world=(0.0, -1.0, 0.0), frame=f)
            lib.solve_leg_ik_with_foot(arm.name, "Right", (-0.14, -0.08, 0.0), mode="flat", forward_dir_world=(0.0, -1.0, 0.0), frame=f)
            lib.pose_hand_fist(arm.name, "Left", curl=1.0, frame=f)
            lib.pose_hand_fist(arm.name, "Right", curl=1.0, frame=f)

        with tempfile.TemporaryDirectory() as tmpdir:
            gate = lib.run_animation_quality_gate(
                arm.name, 0, 2, tmpdir, key_frames=[0, 2],
                grounded_feet={0: ("Left", "Right"), 1: ("Left", "Right"), 2: ("Left", "Right")},
                constant_hands=True, raise_on_fail=False,
            )
            self.assertTrue(gate["passed"], f"Unified gate failed: {gate['warnings']}")
            self.assertEqual(gate["renders"]["sampled_frames"], [0, 1, 2])
            self.assertTrue(os.path.exists(gate["renders"]["multiview_sheet"]))
            self.assertTrue(os.path.exists(gate["renders"]["macro_hands_feet_sheet"]))
            self.assertTrue(os.path.exists(gate["report_path"]))

            # Blank image test
            blank_path = os.path.join(tmpdir, "blank.png")
            im = bpy.data.images.new("_Blank", width=64, height=64, alpha=True)
            arr = np.full((64, 64, 4), 0.85, dtype=np.float32)
            arr[:, :, 3] = 1.0
            im.pixels.foreach_set(arr.ravel())
            im.filepath_raw = blank_path
            im.file_format = "PNG"
            im.save()
            bpy.data.images.remove(im)
            res_blank = lib.audit_rendered_image(blank_path, check_edge_clipping=True)
            self.assertFalse(res_blank["passed"])

            # Clipped border image test
            clip_path = os.path.join(tmpdir, "clipped.png")
            im2 = bpy.data.images.new("_Clipped", width=64, height=64, alpha=True)
            arr2 = np.full((64, 64, 4), 0.85, dtype=np.float32)
            arr2[:, :, 3] = 1.0
            arr2[32:64, 20:44, :3] = 0.25  # touches top edge (row 63)
            im2.pixels.foreach_set(arr2.ravel())
            im2.filepath_raw = clip_path
            im2.file_format = "PNG"
            im2.save()
            bpy.data.images.remove(im2)
            res_clip = lib.audit_rendered_image(clip_path, check_edge_clipping=True)
            self.assertFalse(res_clip["passed"])
            self.assertTrue(any("clipped at frame border" in w.lower() for w in res_clip["warnings"]), res_clip["warnings"])

    def test_07_diverse_shipped_game_clips_across_motion_profiles(self):
        cases = [
            ("Assets/Art/Characters/Survivor/Animations/GelKneel.fbx", "upright", "mixamorig:"),
            ("Assets/Art/Characters/Survivor/Animations/FastRun.fbx", "locomotion", "mixamorig:"),
            ("Assets/Art/Characters/Animations/HeavyOni_Attack.fbx", "locomotion", ""),
            ("Assets/Art/Characters/Survivor/Animations/ClimbUp.fbx", "weight_bearing", "mixamorig:"),
            ("Assets/Art/Characters/Survivor/Animations/CrawlFast.fbx", "prone", "mixamorig:"),
            ("Assets/Art/Characters/Survivor/Animations/Dying.fbx", "prone", "mixamorig:"),
        ]
        for rel_path, profile, prefix in cases:
            abs_path = os.path.join(REPO_ROOT, rel_path)
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=abs_path)
            arm = lib.find_armature()
            act = arm.animation_data.action
            f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
            res = lib.audit_pose_anatomy(arm.name, range(f0, f1 + 1), bone_prefix=prefix, profile=profile)
            self.assertTrue(res["passed"], f"{rel_path} (profile={profile}) failed: {res['warnings'][:5]}")

        # Negative guardrail check: broken dorsal finger (-95 deg) must still fail under 'prone'
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        idx1 = lib._get_pbone(arm, "RightHandIndex1", "mixamorig:")
        idx1.rotation_quaternion = Euler((math.radians(-95.0), 0.0, 0.0), "XYZ").to_quaternion()
        bpy.context.view_layer.update()
        res_bad = lib.audit_pose_anatomy(arm.name, [0], profile="prone")
        self.assertFalse(res_bad["passed"])
        self.assertTrue(any("dorsal" in w.lower() for w in res_bad["warnings"]), res_bad["warnings"])

        # Open-palm check: curl=0.0 in 'upright' must not falsely trigger thumb_gap warning
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        lib.set_pose_bone_world(arm.name, "mixamorig:Hips", frame=0, world_location=(0.0, 0.0, 0.78))
        lib.solve_leg_ik_with_foot(arm.name, "Left", (0.14, -0.08, 0.0), mode="flat", forward_dir_world=(0.0, -1.0, 0.0), frame=0)
        lib.solve_leg_ik_with_foot(arm.name, "Right", (-0.14, -0.08, 0.0), mode="flat", forward_dir_world=(0.0, -1.0, 0.0), frame=0)
        lib.pose_hand_fist(arm.name, "Left", curl=0.0, frame=0)
        lib.pose_hand_fist(arm.name, "Right", curl=0.0, frame=0)
        res_open = lib.audit_pose_anatomy(arm.name, [0], grounded_feet={0: ("Left", "Right")}, profile="upright")
        self.assertTrue(res_open["passed"], f"Open palm triggered false warning: {res_open['warnings']}")

    def test_08_stateless_clavicle_hyperflexion_head_clip_and_loop_closure(self):
        # 8a. Stateless aim_bone_chain_two_bone never accumulates clavicle rotation & closes loop with 0.0° drift
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        hips = lib._get_pbone(arm, "Hips", "mixamorig:")
        hloc = arm.matrix_world @ hips.head
        for f, x_off in ((0, -0.28), (1, -0.35), (2, -0.25), (3, -0.28)):
            tgt = hloc + Vector((x_off, -0.40, 0.35))
            pole = lib.compute_anatomical_pole(arm.name, "Right", "arm", tgt)
            lib.aim_bone_chain_two_bone(
                arm.name, "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
                tgt, pole, frame=f, clavicle_bone="mixamorig:RightShoulder", clavicle_weight=0.35, max_clavicle_deg=25.0,
            )
            rsh = lib._get_pbone(arm, "RightShoulder", "mixamorig:")
            self.assertLessEqual(math.degrees(rsh.matrix_basis.to_quaternion().angle), 25.05)

        loop_ok = lib.audit_loop_closure(arm.name, 0, 3)
        self.assertTrue(loop_ok["passed"], f"Stateless loop closure failed: {loop_ok['warnings']}")
        self.assertLessEqual(loop_ok["max_rot_drift_deg"], 1.5)

        # 8b. Dislocated clavicle (>32 deg) fails audit_pose_anatomy
        rsh = lib._get_pbone(arm, "RightShoulder", "mixamorig:")
        rsh.rotation_quaternion = Euler((0.0, 0.0, math.radians(70.0)), "XYZ").to_quaternion()
        rsh.keyframe_insert(data_path="rotation_quaternion", frame=3)
        bpy.context.view_layer.update()
        res_clav = lib.audit_pose_anatomy(arm.name, [3], profile="upright")
        self.assertFalse(res_clav["passed"])
        self.assertTrue(any("clavicle" in w.lower() for w in res_clav["warnings"]), res_clav["warnings"])

        # 8c. Folded 170° elbow / hand-in-shoulder & hand-in-head fail guardrails
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        r_sh_pos = arm.matrix_world @ lib._get_pbone(arm, "RightArm", "mixamorig:").head
        pole = lib.compute_anatomical_pole(arm.name, "Right", "arm", r_sh_pos + Vector((0.0, -0.05, 0.0)))
        lib.aim_bone_chain_two_bone(
            arm.name, "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
            r_sh_pos + Vector((0.0, -0.05, 0.0)), pole, frame=0,
        )
        res_fold = lib.audit_pose_anatomy(arm.name, [0], profile="upright")
        self.assertFalse(res_fold["passed"])
        self.assertTrue(any("hyper-flexed" in w.lower() or "collapsed into shoulder" in w.lower() for w in res_fold["warnings"]), res_fold["warnings"])

        head_pb = lib._get_pbone(arm, "Head", "mixamorig:")
        head_c = (arm.matrix_world @ head_pb.head).lerp(arm.matrix_world @ head_pb.tail, 0.45)
        pole_h = lib.compute_anatomical_pole(arm.name, "Right", "arm", head_c)
        lib.aim_bone_chain_two_bone(
            arm.name, "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
            head_c, pole_h, frame=0,
        )
        res_head = lib.audit_mesh_deformation(arm.name, [0])
        self.assertFalse(res_head["passed"])
        self.assertTrue(any("head/face" in w.lower() for w in res_head["warnings"]), res_head["warnings"])

        # 8d. Broken loop closure fails audit_loop_closure
        arm, _ = _import_clean_fbx(SURVIVOR_FBX)
        sp = lib._get_pbone(arm, "Spine2", "mixamorig:")
        sp.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        sp.keyframe_insert(data_path="rotation_quaternion", frame=0)
        sp.rotation_quaternion = Euler((0.0, 0.0, math.radians(25.0)), "XYZ").to_quaternion()
        sp.keyframe_insert(data_path="rotation_quaternion", frame=5)
        loop_bad = lib.audit_loop_closure(arm.name, 0, 5)
        self.assertFalse(loop_bad["passed"])


if __name__ == "__main__":
    suite = unittest.defaultTestLoader.loadTestsFromTestCase(AnimPipelineTests)
    result = unittest.TextTestRunner(verbosity=2).run(suite)
    sys.exit(0 if result.wasSuccessful() else 1)
