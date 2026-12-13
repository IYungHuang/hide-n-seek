"""Phase 3 Pipeline B Tests (Tier 1 pure Python + Tier 2 headless Blender cross-character proof).

Run Tier 1:
    python3 -m unittest tools/character_factory/tests/test_phase3_pipeline_b.py -v
Run Tier 2 (headless Blender):
    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python tools/character_factory/tests/test_phase3_pipeline_b.py
"""

from __future__ import annotations

import json
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

try:
    import bpy  # type: ignore

    HAS_BPY = True
except ImportError:
    HAS_BPY = False

if not HAS_BPY:
    import yaml  # type: ignore
    from PIL import Image
    from tools.character_factory.core.manifest import validate_motion_brief
    from tools.character_factory.pipeline_b.extract_motion_sheet import (
        diagnose_multiview_2d,
        extract_motion_sheet,
        slice_motion_sheet,
    )
    from tools.character_factory.pipeline_b.triangulate_fuse import fuse_to_pose_targets


def _leaping_punch_synthetic_keypoints(h_px: float = 200.0, y_gnd: float = 230.0):
    """5-frame leaping punch keypoints matching 2026-12-07 F1..F5 biomechanics (with F2..F4 Row-1 profile leak)."""
    # Side view (Row 2): moving left -> right (+x)
    side = [
        # F1: crouch anticipation on ground
        {
            "pelvis": [100, y_gnd - 0.36 * h_px], "neck": [112, y_gnd - 0.68 * h_px], "head": [116, y_gnd - 0.80 * h_px],
            "shoulder_l": [112, y_gnd - 0.65 * h_px], "elbow_l": [132, y_gnd - 0.56 * h_px], "wrist_l": [148, y_gnd - 0.58 * h_px],
            "shoulder_r": [110, y_gnd - 0.65 * h_px], "elbow_r": [92, y_gnd - 0.52 * h_px], "wrist_r": [86, y_gnd - 0.44 * h_px],
            "hip_l": [100, y_gnd - 0.36 * h_px], "knee_l": [126, y_gnd - 0.20 * h_px], "ankle_l": [114, y_gnd - 10],
            "hip_r": [100, y_gnd - 0.36 * h_px], "knee_r": [116, y_gnd - 0.20 * h_px], "ankle_r": [92, y_gnd - 10],
            "heel_l": [108, y_gnd], "toe_l": [126, y_gnd], "heel_r": [86, y_gnd], "toe_r": [104, y_gnd], "nose": [124, y_gnd - 0.78 * h_px],
        },
        # F2: explosive takeoff
        {
            "pelvis": [120, y_gnd - 0.52 * h_px], "neck": [136, y_gnd - 0.84 * h_px], "head": [142, y_gnd - 0.96 * h_px],
            "shoulder_l": [136, y_gnd - 0.81 * h_px], "elbow_l": [150, y_gnd - 0.72 * h_px], "wrist_l": [162, y_gnd - 0.74 * h_px],
            "shoulder_r": [134, y_gnd - 0.81 * h_px], "elbow_r": [118, y_gnd - 0.70 * h_px], "wrist_r": [126, y_gnd - 0.62 * h_px],
            "hip_l": [120, y_gnd - 0.52 * h_px], "knee_l": [148, y_gnd - 0.38 * h_px], "ankle_l": [136, y_gnd - 0.18 * h_px],
            "hip_r": [120, y_gnd - 0.52 * h_px], "knee_r": [112, y_gnd - 0.30 * h_px], "ankle_r": [102, y_gnd - 0.08 * h_px],
            "heel_l": [130, y_gnd - 0.17 * h_px], "toe_l": [146, y_gnd - 0.18 * h_px], "heel_r": [96, y_gnd - 0.06 * h_px], "toe_r": [112, y_gnd - 0.01 * h_px], "nose": [150, y_gnd - 0.94 * h_px],
        },
        # F3: airborne apex wind-up
        {
            "pelvis": [145, y_gnd - 0.76 * h_px], "neck": [158, y_gnd - 1.06 * h_px], "head": [164, y_gnd - 1.18 * h_px],
            "shoulder_l": [158, y_gnd - 1.03 * h_px], "elbow_l": [174, y_gnd - 0.96 * h_px], "wrist_l": [186, y_gnd - 1.00 * h_px],
            "shoulder_r": [154, y_gnd - 1.03 * h_px], "elbow_r": [132, y_gnd - 1.04 * h_px], "wrist_r": [142, y_gnd - 1.12 * h_px],
            "hip_l": [145, y_gnd - 0.76 * h_px], "knee_l": [176, y_gnd - 0.66 * h_px], "ankle_l": [162, y_gnd - 0.44 * h_px],
            "hip_r": [145, y_gnd - 0.76 * h_px], "knee_r": [126, y_gnd - 0.54 * h_px], "ankle_r": [104, y_gnd - 0.36 * h_px],
            "heel_l": [156, y_gnd - 0.43 * h_px], "toe_l": [172, y_gnd - 0.44 * h_px], "heel_r": [98, y_gnd - 0.35 * h_px], "toe_r": [114, y_gnd - 0.37 * h_px], "nose": [172, y_gnd - 1.16 * h_px],
        },
        # F4: airborne right cross punch full extension
        {
            "pelvis": [170, y_gnd - 0.68 * h_px], "neck": [190, y_gnd - 0.94 * h_px], "head": [198, y_gnd - 1.05 * h_px],
            "shoulder_l": [188, y_gnd - 0.91 * h_px], "elbow_l": [168, y_gnd - 0.86 * h_px], "wrist_l": [154, y_gnd - 0.82 * h_px],
            "shoulder_r": [194, y_gnd - 0.91 * h_px], "elbow_r": [224, y_gnd - 0.92 * h_px], "wrist_r": [254, y_gnd - 0.93 * h_px],
            "hip_l": [170, y_gnd - 0.68 * h_px], "knee_l": [194, y_gnd - 0.56 * h_px], "ankle_l": [178, y_gnd - 0.34 * h_px],
            "hip_r": [170, y_gnd - 0.68 * h_px], "knee_r": [142, y_gnd - 0.50 * h_px], "ankle_r": [114, y_gnd - 0.32 * h_px],
            "heel_l": [172, y_gnd - 0.33 * h_px], "toe_l": [188, y_gnd - 0.34 * h_px], "heel_r": [108, y_gnd - 0.31 * h_px], "toe_r": [124, y_gnd - 0.33 * h_px], "nose": [206, y_gnd - 1.03 * h_px],
        },
        # F5: wide heroic landing on ground
        {
            "pelvis": [185, y_gnd - 0.38 * h_px], "neck": [198, y_gnd - 0.69 * h_px], "head": [204, y_gnd - 0.81 * h_px],
            "shoulder_l": [196, y_gnd - 0.66 * h_px], "elbow_l": [178, y_gnd - 0.58 * h_px], "wrist_l": [166, y_gnd - 0.52 * h_px],
            "shoulder_r": [200, y_gnd - 0.66 * h_px], "elbow_r": [226, y_gnd - 0.66 * h_px], "wrist_r": [250, y_gnd - 0.65 * h_px],
            "hip_l": [185, y_gnd - 0.38 * h_px], "knee_l": [212, y_gnd - 0.22 * h_px], "ankle_l": [206, y_gnd - 10],
            "hip_r": [185, y_gnd - 0.38 * h_px], "knee_r": [170, y_gnd - 0.22 * h_px], "ankle_r": [150, y_gnd - 10],
            "heel_l": [200, y_gnd], "toe_l": [218, y_gnd], "heel_r": [144, y_gnd], "toe_r": [162, y_gnd], "nose": [212, y_gnd - 0.79 * h_px],
        },
    ]

    # Front view (Row 1): F1 & F5 true frontal wide stance; F2..F4 AI profile-leaked (narrow shoulder width + copies side)
    front = [
        {
            "pelvis": [128, side[0]["pelvis"][1]],
            "shoulder_l": [154, side[0]["shoulder_l"][1]], "shoulder_r": [102, side[0]["shoulder_r"][1]],
            "elbow_l": [164, side[0]["elbow_l"][1]], "elbow_r": [92, side[0]["elbow_r"][1]],
            "wrist_l": [156, side[0]["wrist_l"][1]], "wrist_r": [96, side[0]["wrist_r"][1]],
            "hip_l": [144, side[0]["hip_l"][1]], "hip_r": [112, side[0]["hip_r"][1]],
            "knee_l": [152, side[0]["knee_l"][1]], "knee_r": [104, side[0]["knee_r"][1]],
            "ankle_l": [154, side[0]["ankle_l"][1]], "ankle_r": [102, side[0]["ankle_r"][1]],
        },
        # F2 profile leak (shoulder width < 0.08 * h_px)
        {k: [v[0], v[1]] for k, v in side[1].items()},
        # F3 profile leak
        {k: [v[0], v[1]] for k, v in side[2].items()},
        # F4 profile leak
        {k: [v[0], v[1]] for k, v in side[3].items()},
        # F5 clean frontal
        {
            "pelvis": [128, side[4]["pelvis"][1]],
            "shoulder_l": [156, side[4]["shoulder_l"][1]], "shoulder_r": [100, side[4]["shoulder_r"][1]],
            "elbow_l": [166, side[4]["elbow_l"][1]], "elbow_r": [92, side[4]["elbow_r"][1]],
            "wrist_l": [160, side[4]["wrist_l"][1]], "wrist_r": [112, side[4]["wrist_r"][1]],
            "hip_l": [146, side[4]["hip_l"][1]], "hip_r": [110, side[4]["hip_r"][1]],
            "knee_l": [156, side[4]["knee_l"][1]], "knee_r": [100, side[4]["knee_r"][1]],
            "ankle_l": [158, side[4]["ankle_l"][1]], "ankle_r": [98, side[4]["ankle_r"][1]],
        },
    ]
    return {"front": front, "right": side}


@unittest.skipIf(HAS_BPY, "Tier 1 PIL/JSON tests run under system python3")
class Tier1Phase3PipelineBTests(unittest.TestCase):
    def test_motion_brief_schema_validation(self):
        brief_path = REPO_ROOT / "tools/character_factory/specs/leaping_punch_v1.motion.yaml"
        doc = yaml.safe_load(brief_path.read_text(encoding="utf-8"))
        validated = validate_motion_brief(doc)
        self.assertEqual(validated["motion_id"], "leaping_punch_v1")

    def test_slice_real_2026_12_07_multiview_sheet(self):
        sheet_path = REPO_ROOT / "docs/handoffs/2026-12-07-multiview-anim/grok_image_1796668598857.jpg"
        self.assertTrue(sheet_path.exists(), f"Missing reference sheet: {sheet_path}")
        sliced = slice_motion_sheet(sheet_path, rows=3, cols=5, row_views=("front", "right", "back"))
        self.assertEqual(len(sliced["cells"]["front"]), 5)
        self.assertEqual(len(sliced["cells"]["right"]), 5)
        self.assertGreater(sliced["row_stats"]["right"]["h_px"], 100.0)

    def test_bad_sheet_detectors_and_b2_fusion(self):
        kp = _leaping_punch_synthetic_keypoints()
        diag = diagnose_multiview_2d(kp, h_px=200.0)
        self.assertFalse(diag["rejected"])
        # F1 & F5 clean (weight=1), F2..F4 caught by ROW1_PROFILE_LEAK (weight=0)
        self.assertEqual(diag["columns"][0]["row1_weight"], 1.0)
        self.assertEqual(diag["columns"][4]["row1_weight"], 1.0)
        for c in (1, 2, 3):
            self.assertIn("ROW1_PROFILE_LEAK", diag["columns"][c]["flags"])
            self.assertEqual(diag["columns"][c]["row1_weight"], 0.0)

        # Negative: VIEW_MISMATCH (shift F1 front wrist Y by 0.25 * h_px)
        kp_mis = _leaping_punch_synthetic_keypoints()
        for j in ("wrist_l", "wrist_r", "knee_l", "knee_r", "ankle_l", "ankle_r"):
            kp_mis["front"][0][j][1] -= 50.0
        diag_mis = diagnose_multiview_2d(kp_mis, h_px=200.0)
        self.assertIn("VIEW_MISMATCH", diag_mis["columns"][0]["flags"])

        # Negative: FACING_FLIP (flip toe/heel + nose direction on F4)
        kp_flip = _leaping_punch_synthetic_keypoints()
        kp_flip["right"][3]["toe_r"][0] = kp_flip["right"][3]["heel_r"][0] - 20.0
        kp_flip["right"][3]["toe_l"][0] = kp_flip["right"][3]["heel_l"][0] - 20.0
        kp_flip["right"][3]["nose"][0] = kp_flip["right"][3]["pelvis"][0] - 20.0
        diag_flip = diagnose_multiview_2d(kp_flip, h_px=200.0)
        self.assertTrue(diag_flip["rejected"])
        self.assertIn("FACING_FLIP", diag_flip["columns"][3]["flags"])

        # Fuse to pose_targets.json
        sheet_path = REPO_ROOT / "docs/handoffs/2026-12-07-multiview-anim/grok_image_1796668598857.jpg"
        with tempfile.TemporaryDirectory() as tmp:
            b1 = extract_motion_sheet(sheet_path, keypoints_by_view=kp, out_dir=tmp)
            targets = fuse_to_pose_targets(b1, height_m=1.80, fps=30.0, motion_id="leaping_punch_v1")
            self.assertEqual(len(targets["frames"]), 5)
            self.assertTrue(len(targets["airborne_windows"]) >= 1)
            # F4 right punch reaches far forward -> positive counter-rotation yaw
            self.assertGreater(targets["frames"][3]["spine_yaw_deg"], 10.0)
            # F3 wind-up right hand behind left -> negative counter-rotation yaw
            self.assertLess(targets["frames"][2]["spine_yaw_deg"], -5.0)


@unittest.skipUnless(HAS_BPY, "Tier 2 tests require headless Blender")
class Tier2BlenderPhase3PipelineBTests(unittest.TestCase):
    def test_cross_character_leaping_punch_and_mocap_polish(self):
        from tools.character_factory.pipeline_b.mocap_polish import polish_mocap_action
        from tools.character_factory.pipeline_b.solve_from_targets import solve_motion_on_rig

        # Build canonical pose_targets directly in Blender test (mirrors Tier 1 B2 output)
        targets = {
            "station": "B2",
            "motion_id": "leaping_punch_v1",
            "target_skeleton": "canonical_humanoid_v1",
            "fps": 30.0,
            "height_m": 1.80,
            "frame_start": 0,
            "frame_end": 23,
            "frames": [
                {
                    "col": 0, "frame": 0, "spine_yaw_deg": -8.0,
                    "joints": {
                        "Pelvis": [0.0, 0.0, 0.72], "Neck_01": [0.0, -0.10, 1.26],
                        "UpperArm_L": [0.20, -0.10, 1.22], "LowerArm_L": [0.24, -0.26, 1.06], "Hand_L": [0.18, -0.36, 1.10],
                        "UpperArm_R": [-0.20, -0.06, 1.22], "LowerArm_R": [-0.24, 0.12, 1.02], "Hand_R": [-0.20, 0.18, 0.88],
                        "Thigh_L": [0.14, 0.0, 0.68], "Calf_L": [0.16, -0.18, 0.38], "Foot_L": [0.16, -0.06, 0.08],
                        "Thigh_R": [-0.14, 0.0, 0.68], "Calf_R": [-0.16, -0.08, 0.38], "Foot_R": [-0.16, 0.10, 0.08],
                    },
                },
                {
                    "col": 1, "frame": 5, "spine_yaw_deg": -15.0,
                    "joints": {
                        "Pelvis": [0.0, -0.15, 0.98], "Neck_01": [0.0, -0.26, 1.50],
                        "UpperArm_L": [0.20, -0.24, 1.46], "LowerArm_L": [0.22, -0.38, 1.32], "Hand_L": [0.18, -0.46, 1.36],
                        "UpperArm_R": [-0.20, -0.20, 1.46], "LowerArm_R": [-0.26, -0.02, 1.30], "Hand_R": [-0.24, -0.10, 1.18],
                        "Thigh_L": [0.14, -0.15, 0.94], "Calf_L": [0.14, -0.36, 0.68], "Foot_L": [0.14, -0.24, 0.36],
                        "Thigh_R": [-0.14, -0.15, 0.94], "Calf_R": [-0.14, -0.04, 0.56], "Foot_R": [-0.14, 0.14, 0.16],
                    },
                },
                {
                    "col": 2, "frame": 11, "spine_yaw_deg": -32.0,
                    "joints": {
                        "Pelvis": [0.0, -0.35, 1.36], "Neck_01": [0.0, -0.42, 1.88],
                        "UpperArm_L": [0.20, -0.42, 1.84], "LowerArm_L": [0.24, -0.58, 1.72], "Hand_L": [0.18, -0.66, 1.80],
                        "UpperArm_R": [-0.20, -0.34, 1.84], "LowerArm_R": [-0.30, -0.12, 1.86], "Hand_R": [-0.24, -0.22, 1.98],
                        "Thigh_L": [0.14, -0.35, 1.32], "Calf_L": [0.16, -0.60, 1.14], "Foot_L": [0.16, -0.46, 0.78],
                        "Thigh_R": [-0.14, -0.35, 1.32], "Calf_R": [-0.14, -0.16, 0.96], "Foot_R": [-0.14, 0.06, 0.64],
                    },
                },
                {
                    "col": 3, "frame": 15, "spine_yaw_deg": 32.0,
                    "joints": {
                        "Pelvis": [0.0, -0.55, 1.22], "Neck_01": [0.0, -0.72, 1.68],
                        "UpperArm_L": [0.20, -0.64, 1.64], "LowerArm_L": [0.26, -0.44, 1.54], "Hand_L": [0.24, -0.32, 1.46],
                        "UpperArm_R": [-0.20, -0.78, 1.64], "LowerArm_R": [-0.16, -1.08, 1.65], "Hand_R": [-0.10, -1.36, 1.66],
                        "Thigh_L": [0.14, -0.55, 1.18], "Calf_L": [0.16, -0.78, 0.96], "Foot_L": [0.16, -0.62, 0.60],
                        "Thigh_R": [-0.14, -0.55, 1.18], "Calf_R": [-0.14, -0.28, 0.86], "Foot_R": [-0.14, 0.02, 0.56],
                    },
                },
                {
                    "col": 4, "frame": 23, "spine_yaw_deg": 18.0,
                    "joints": {
                        "Pelvis": [0.0, -0.70, 0.74], "Neck_01": [0.0, -0.82, 1.28],
                        "UpperArm_L": [0.20, -0.76, 1.24], "LowerArm_L": [0.26, -0.60, 1.10], "Hand_L": [0.24, -0.48, 1.00],
                        "UpperArm_R": [-0.20, -0.86, 1.24], "LowerArm_R": [-0.16, -1.12, 1.24], "Hand_R": [-0.12, -1.36, 1.23],
                        "Thigh_L": [0.16, -0.70, 0.70], "Calf_L": [0.18, -0.96, 0.42], "Foot_L": [0.18, -0.88, 0.08],
                        "Thigh_R": [-0.16, -0.70, 0.70], "Calf_R": [-0.16, -0.56, 0.40], "Foot_R": [-0.16, -0.36, 0.08],
                    },
                },
            ],
        }

        out_base = Path("/Users/appgongyong/Downloads/3d準備/character_factory_dist/pipeline_b_pilot")
        trooper_blend = Path("/Users/appgongyong/Downloads/3d準備/character_factory_dist/tps_trooper_v1/tps_trooper_v1_A4.blend")
        heavy_blend = Path("/Users/appgongyong/Downloads/3d準備/character_factory_dist/heavy_oni_v2/dist/HeavyOni_v2_A4.blend")

        rep_trooper = solve_motion_on_rig(trooper_blend, targets, out_base / "tps_trooper_v1", render_sheet=True)
        self.assertTrue(rep_trooper["passed"], rep_trooper)
        self.assertTrue(Path(rep_trooper["fbx_path"]).exists())
        self.assertTrue(Path(rep_trooper["contact_sheet_path"]).exists())

        rep_heavy = solve_motion_on_rig(heavy_blend, targets, out_base / "HeavyOni_v2", render_sheet=False)
        self.assertTrue(rep_heavy["passed"], rep_heavy)
        self.assertTrue(Path(rep_heavy["fbx_path"]).exists())

        # B4 Mocap Polish test: inject underground penetration and verify clamp + continuity
        from mathutils import Vector
        bpy.ops.wm.open_mainfile(filepath=str(trooper_blend))
        arm_obj = bpy.data.objects["tps_trooper_v1_Armature"]
        act = bpy.data.actions.new("NoisyMocap")
        from tools.blender import anim_pipeline_lib as apl
        apl.bind_action_compat(arm_obj, act)
        bpy.context.view_layer.objects.active = arm_obj
        bpy.ops.object.mode_set(mode="POSE")
        pb_p = arm_obj.pose.bones["Pelvis"]
        for f, dz in ((1, -0.18), (2, -0.20), (3, -0.15)):
            bpy.context.scene.frame_set(f)
            pb_p.location = arm_obj.data.bones["Pelvis"].matrix_local.inverted().to_3x3() @ Vector((0.0, 0.0, dz))
            pb_p.keyframe_insert(data_path="location", frame=f)
        bpy.ops.object.mode_set(mode="OBJECT")

        pol = polish_mocap_action(
            arm_obj, act, 1, 3,
            grounded_intervals=[("Foot_L", 1, 3), ("Foot_R", 1, 3)],
            out_fbx_path=out_base / "tps_trooper_v1/mocap_polished.fbx",
        )
        self.assertTrue(pol["passed"], pol)
        self.assertLess(pol["raw_min_foot_z_m"], -0.05)
        self.assertGreaterEqual(pol["polished_min_foot_z_m"], -0.025)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    unittest.main(argv=[sys.argv[0]] + argv, verbosity=2)
