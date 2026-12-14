"""Unit tests for Route 1 mocap retargeting bone mapping and posture presets."""

from __future__ import annotations

import unittest
import numpy as np

from tools.character_factory.core import bone_map as bm
from tools.character_factory.pipeline_a.weight_engine import (
    apply_organic_cloth_barriers,
    audit_anatomical_weights,
)
from tools.character_factory.pipeline_b.retarget_mocap import (
    POSTURE_PRESETS,
    detect_source_convention,
    resolve_source_bone_map,
)


class RetargetMocapMappingTests(unittest.TestCase):
    def test_detect_source_convention(self):
        self.assertEqual(
            detect_source_convention(["mixamorig:Hips", "mixamorig:LeftUpLeg", "mixamorig:LeftArm"]),
            "mixamo",
        )
        self.assertEqual(
            detect_source_convention(["Hips", "LeftUpperLeg", "LeftUpperArm"]),
            "unity",
        )
        self.assertEqual(
            detect_source_convention(["pelvis", "thigh_l", "upperarm_l"]),
            "ue5",
        )
        self.assertEqual(
            detect_source_convention(["Pelvis", "Thigh_L", "UpperArm_L"]),
            "canonical",
        )
        self.assertEqual(
            detect_source_convention(["Hip", "LeftThigh", "LeftShin"]),
            "generic_bvh",
        )

    def test_resolve_source_bone_map_mixamo(self):
        target_bones = bm.bone_names("none")
        mixamo_bones = [
            "mixamorig:Hips",
            "mixamorig:Spine",
            "mixamorig:Spine1",
            "mixamorig:Spine2",
            "mixamorig:Neck",
            "mixamorig:Head",
            "mixamorig:LeftShoulder",
            "mixamorig:LeftArm",
            "mixamorig:LeftForeArm",
            "mixamorig:LeftHand",
            "mixamorig:RightShoulder",
            "mixamorig:RightArm",
            "mixamorig:RightForeArm",
            "mixamorig:RightHand",
            "mixamorig:LeftUpLeg",
            "mixamorig:LeftLeg",
            "mixamorig:LeftFoot",
            "mixamorig:LeftToeBase",
            "mixamorig:RightUpLeg",
            "mixamorig:RightLeg",
            "mixamorig:RightFoot",
            "mixamorig:RightToeBase",
        ]
        mapping = resolve_source_bone_map(mixamo_bones, target_bones, finger_tier="none")
        self.assertEqual(mapping["Pelvis"], "mixamorig:Hips")
        self.assertEqual(mapping["UpperArm_L"], "mixamorig:LeftArm")
        self.assertEqual(mapping["LowerArm_R"], "mixamorig:RightForeArm")
        self.assertEqual(mapping["Thigh_L"], "mixamorig:LeftUpLeg")
        self.assertEqual(mapping["Calf_R"], "mixamorig:RightLeg")
        self.assertGreaterEqual(len(mapping), 20)

    def test_resolve_source_bone_map_rokoko_bvh(self):
        target_bones = bm.bone_names("none")
        rokoko_bones = [
            "Hip",
            "Spine",
            "Chest",
            "UpperChest",
            "Neck",
            "Head",
            "LeftCollar",
            "LeftUpperArm",
            "LeftLowerArm",
            "LeftHand",
            "RightCollar",
            "RightUpperArm",
            "RightLowerArm",
            "RightHand",
            "LeftThigh",
            "LeftShin",
            "LeftFoot",
            "LeftToe",
            "RightThigh",
            "RightShin",
            "RightFoot",
            "RightToe",
        ]
        mapping = resolve_source_bone_map(rokoko_bones, target_bones, finger_tier="none")
        self.assertEqual(mapping["Pelvis"], "Hip")
        self.assertEqual(mapping["Spine_02"], "Chest")
        self.assertEqual(mapping["Spine_03"], "UpperChest")
        self.assertEqual(mapping["Clavicle_L"], "LeftCollar")
        self.assertEqual(mapping["Calf_L"], "LeftShin")
        self.assertEqual(mapping["Toe_R"], "RightToe")
        self.assertGreaterEqual(len(mapping), 20)

    def test_posture_presets_present(self):
        self.assertIn("neutral", POSTURE_PRESETS)
        self.assertIn("hunched_stalker", POSTURE_PRESETS)
        self.assertIn("UpperArm_L", POSTURE_PRESETS["hunched_stalker"])

    def test_apply_organic_cloth_barriers_and_audit(self):
        bones = ["Spine_03", "Neck_01", "Head", "Helper_Helmet", "UpperArm_L", "LowerArm_L", "LowerArm_R"]
        joints = {
            "Spine_03": {"head": (0.0, 0.0, 1.30)},
            "Neck_01": {"head": (0.0, 0.0, 1.50)},
            "Head": {"head": (0.0, 0.0, 1.60)},
            "UpperArm_L": {"head": (0.14, 0.0, 1.47)},
            "LowerArm_L": {"head": (0.30, 0.0, 1.32)},
            "LowerArm_R": {"head": (-0.30, 0.0, 1.32)},
        }
        co = np.array([
            [0.0, -0.10, 1.35],   # chest leaked to Head
            [0.0, 0.0, 1.72],     # valid Head
            [0.0, 0.05, 1.00],    # coat skirt leaked to LowerArm_L
            [0.35, 0.0, 1.20],    # valid LowerArm_L
            [-0.35, 0.0, 1.20],   # valid LowerArm_R
        ])
        W = np.array([
            [0.2, 0.0, 0.8, 0.0, 0.0, 0.0, 0.0],
            [0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 0.0],
            [0.3, 0.0, 0.0, 0.0, 0.0, 0.7, 0.0],
            [0.0, 0.0, 0.0, 0.0, 0.0, 1.0, 0.0],
            [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 1.0],
        ], dtype=np.float64)

        bad_audit = audit_anatomical_weights(W, co, bones, joints)
        self.assertFalse(bad_audit["passed"])
        self.assertEqual(bad_audit["counts"]["head_below_collar_leak"], 1)
        self.assertEqual(bad_audit["counts"]["forearm_L_midline_leak"], 1)

        W_clean = apply_organic_cloth_barriers(W, co, bones, joints)
        clean_audit = audit_anatomical_weights(W_clean, co, bones, joints)
        self.assertTrue(clean_audit["passed"])
        self.assertEqual(W_clean[1, 2], 1.0)
        self.assertEqual(W_clean[3, 5], 1.0)
        self.assertEqual(W_clean[4, 6], 1.0)

        W_helper = W_clean.copy()
        W_helper[0] = [0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0]
        helper_audit = audit_anatomical_weights(W_helper, co, bones, joints, allow_helper_helmet=False)
        self.assertFalse(helper_audit["passed"])
        self.assertEqual(helper_audit["counts"]["helper_helmet_chest_leak"], 1)

    def test_apply_organic_cloth_barriers_cylinder_clears_poncho_skirt(self):
        bones = ["Pelvis", "UpperArm_L", "LowerArm_L", "Hand_L"]
        joints = {
            "Head": {"head": (0.0, 0.0, 1.68)},
            "UpperArm_L": {"head": (0.18, 0.0, 1.48), "tail": (0.36, 0.0, 1.32)},
            "LowerArm_L": {"head": (0.36, 0.0, 1.32), "tail": (0.50, 0.0, 1.16)},
            "Hand_L": {"head": (0.50, 0.0, 1.16), "tail": (0.58, 0.0, 1.06)},
        }
        co = np.array([
            [0.32, 0.0, 0.80],   # poncho skirt below -42 deg arm
            [0.52, 0.0, 1.14],   # valid Hand_L vertex
        ])
        W = np.array([
            [0.3, 0.0, 0.4, 0.3],
            [0.0, 0.0, 0.0, 1.0],
        ], dtype=np.float64)
        W_out = apply_organic_cloth_barriers(W, co, bones, joints)
        self.assertEqual(W_out[0, 2], 0.0)
        self.assertEqual(W_out[0, 3], 0.0)
        self.assertEqual(W_out[1, 3], 1.0)


if __name__ == "__main__":
    unittest.main()
