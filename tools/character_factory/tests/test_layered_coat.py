"""Tier 1 unit tests for Plan B layered coat + SpringBone standard template."""

from __future__ import annotations

import tempfile
import unittest
from pathlib import Path

import numpy as np

from tools.character_factory.pipeline_a.layered_coat import (
    COAT_PRESETS,
    coat_spring_bone_names,
    compute_skirt_chain_weights,
    generate_hospital_gown_textures,
)


class LayeredCoatTemplateTests(unittest.TestCase):
    def test_coat_spring_bone_names_count_and_prefixes(self):
        names = coat_spring_bone_names(bones_per_hem=4, bones_per_tie=3)
        self.assertEqual(len(names), 30)  # 6*4 + 2*3
        self.assertIn("CoatHem_FL_1", names)
        self.assertIn("CoatHem_FR_4", names)
        self.assertIn("BeltTie_L_1", names)
        self.assertIn("BeltTie_R_3", names)

    def test_compute_skirt_chain_weights_normalized_and_directional(self):
        # Test 3 vertices: waist front-left, hem front-left, hem back-right
        xyz = np.array([
            [0.10, -0.18, 1.00],  # waist front-left
            [0.12, -0.22, 0.65],  # hem front-left (~ +28.6 deg -> CoatHem_FL_*)
            [-0.14, 0.18, 0.65],  # hem back-right (~ -142 deg -> CoatHem_BR_*)
        ], dtype=np.float64)
        W, bnames = compute_skirt_chain_weights(xyz, waist_z=1.00, hem_z=0.65, bones_per_chain=4)
        self.assertEqual(W.shape, (3, 1 + 6 * 4))
        self.assertTrue(np.allclose(W.sum(axis=1), 1.0, atol=1e-6))
        self.assertTrue(np.all((W > 0).sum(axis=1) <= 4))
        # Waist vertex is dominated by Pelvis
        self.assertEqual(bnames[int(np.argmax(W[0]))], "Pelvis")
        # Hem front-left is dominated by CoatHem_FL_4
        self.assertEqual(bnames[int(np.argmax(W[1]))], "CoatHem_FL_4")
        # Hem back-right is dominated by CoatHem_BR_4
        self.assertEqual(bnames[int(np.argmax(W[2]))], "CoatHem_BR_4")

    def test_generate_hospital_gown_textures(self):
        for preset_name in ("hospital_gown_belted", "heavy_rubber_raincoat", "heavy_canvas_coat"):
            self.assertIn(preset_name, COAT_PRESETS)
            self.assertIn(COAT_PRESETS[preset_name]["soft_material_kind"], ("ThinCloth", "HeavyCanvas", "Leather"))
        with tempfile.TemporaryDirectory() as tmp:
            paths = generate_hospital_gown_textures(tmp, size=128)
            for key in ("albedo", "normal", "roughness", "ao"):
                p = Path(paths[key])
                self.assertTrue(p.is_file(), f"missing {key}")
                self.assertGreater(p.stat().st_size, 100)


if __name__ == "__main__":
    unittest.main()
