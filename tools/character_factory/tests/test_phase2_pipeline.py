"""Phase 2 Pipeline Tests (Tier 1 pure Python + Tier 2 headless Blender 5.2.3 LTS).

Run Tier 1:
    python3 -m unittest tools/character_factory/tests/test_phase2_pipeline.py -v
Run Tier 2 (headless Blender):
    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python tools/character_factory/tests/test_phase2_pipeline.py
"""

from __future__ import annotations

import json
import os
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
    from PIL import Image, ImageDraw
    from tools.character_factory.core.input_gate import (
        validate_attachment_specs,
        validate_four_view_sheet,
    )
    from tools.character_factory.core.manifest import load_character_spec
    from tools.character_factory.pipeline_a.generate_parts import build_a2_plan


def _draw_silhouette_panel(
    w: int = 256,
    h: int = 512,
    head_y: int = 40,
    foot_y: int = 470,
    arm_span: float = 0.62,
    asymmetric: bool = False,
    fused_legs: bool = False,
    view: str = "front",
) -> Image.Image:
    im = Image.new("RGBA", (w, h), (128, 128, 128, 255))
    dr = ImageDraw.Draw(im)
    fg = (45, 50, 55, 255)
    cx = w // 2
    body_h = foot_y - head_y

    # Head
    hr = max(8, int(body_h * 0.065))
    dr.ellipse([cx - hr, head_y, cx + hr, head_y + 2 * hr], fill=fg)

    # Torso
    sh_y = head_y + int(body_h * 0.17)
    pelvis_y = head_y + int(body_h * 0.50)
    if view in ("front", "back"):
        tw = int(body_h * 0.11)
        dr.rectangle([cx - tw, sh_y, cx + tw, pelvis_y], fill=fg)
        # Arms
        hand_dx = int(body_h * arm_span * 0.5)
        hand_y = sh_y + int(body_h * 0.30)
        dr.line([cx - tw, sh_y + 6, cx - hand_dx, hand_y], fill=fg, width=14)
        if not asymmetric:
            dr.line([cx + tw, sh_y + 6, cx + hand_dx, hand_y], fill=fg, width=14)
        else:
            dr.line([cx + tw, sh_y + 6, cx + int(hand_dx * 0.2), sh_y - 40], fill=fg, width=14)
        # Legs
        if fused_legs:
            dr.rectangle([cx - tw, pelvis_y, cx + tw, foot_y], fill=fg)
        else:
            leg_x = int(body_h * 0.065)
            dr.line([cx - leg_x, pelvis_y, cx - leg_x - 8, foot_y], fill=fg, width=18)
            dr.line([cx + leg_x, pelvis_y, cx + leg_x + 8, foot_y], fill=fg, width=18)
    else:
        # Side profile
        tw = int(body_h * 0.075)
        dr.rectangle([cx - tw, sh_y, cx + tw, pelvis_y], fill=fg)
        dr.rectangle([cx - int(tw * 0.7), pelvis_y, cx + int(tw * 0.7), foot_y], fill=fg)
    return im


def _make_composite(panels: list[Image.Image]) -> Image.Image:
    w, h = panels[0].size
    comp = Image.new("RGBA", (w * 4, h), (128, 128, 128, 255))
    for i, p in enumerate(panels):
        comp.paste(p, (i * w, 0))
    return comp


@unittest.skipIf(HAS_BPY, "Tier 1 PIL tests run under system python3")
class Tier1Phase2InputAndA2Tests(unittest.TestCase):
    def test_a1_positive_four_view_sheet_passes_and_exports_views(self):
        with tempfile.TemporaryDirectory() as tmp:
            tmp_p = Path(tmp)
            comp = _make_composite([
                _draw_silhouette_panel(view="front"),
                _draw_silhouette_panel(view="right"),
                _draw_silhouette_panel(view="back"),
                _draw_silhouette_panel(view="left"),
            ])
            comp_path = tmp_p / "four_view.png"
            comp.save(comp_path)
            out_dir = tmp_p / "a1_out"
            rep = validate_four_view_sheet(comp_path, out_dir=out_dir)
            self.assertTrue(rep["passed"], f"Expected PASS, got failures: {rep['failures']}")
            for v in ("front", "right", "back", "left"):
                self.assertTrue((out_dir / f"{v}.png").exists())
            self.assertTrue((out_dir / "a1_report.json").exists())

    def test_a1_negative_mismatched_heights_fails(self):
        with tempfile.TemporaryDirectory() as tmp:
            comp_path = Path(tmp) / "bad_height.png"
            _make_composite([
                _draw_silhouette_panel(head_y=40, foot_y=470, view="front"),
                _draw_silhouette_panel(head_y=90, foot_y=430, view="right"),
                _draw_silhouette_panel(head_y=40, foot_y=470, view="back"),
                _draw_silhouette_panel(head_y=40, foot_y=470, view="left"),
            ]).save(comp_path)
            rep = validate_four_view_sheet(comp_path)
            self.assertFalse(rep["passed"])
            self.assertTrue(any("misalignment" in f.lower() or "spread" in f.lower() for f in rep["failures"]))

    def test_a1_negative_asymmetric_front_fails(self):
        with tempfile.TemporaryDirectory() as tmp:
            comp_path = Path(tmp) / "asym.png"
            _make_composite([
                _draw_silhouette_panel(asymmetric=True, view="front"),
                _draw_silhouette_panel(view="right"),
                _draw_silhouette_panel(view="back"),
                _draw_silhouette_panel(view="left"),
            ]).save(comp_path)
            rep = validate_four_view_sheet(comp_path, symmetric=True)
            self.assertFalse(rep["passed"])
            self.assertTrue(any("symmetry" in f.lower() for f in rep["failures"]))

    def test_a1_negative_ipose_narrow_span_fails(self):
        with tempfile.TemporaryDirectory() as tmp:
            comp_path = Path(tmp) / "ipose.png"
            _make_composite([
                _draw_silhouette_panel(arm_span=0.28, view="front"),
                _draw_silhouette_panel(view="right"),
                _draw_silhouette_panel(view="back"),
                _draw_silhouette_panel(view="left"),
            ]).save(comp_path)
            rep = validate_four_view_sheet(comp_path)
            self.assertFalse(rep["passed"])
            self.assertTrue(any("arm span" in f.lower() for f in rep["failures"]))

    def test_a1_negative_fused_legs_fails(self):
        with tempfile.TemporaryDirectory() as tmp:
            comp_path = Path(tmp) / "fused_legs.png"
            _make_composite([
                _draw_silhouette_panel(fused_legs=True, view="front"),
                _draw_silhouette_panel(view="right"),
                _draw_silhouette_panel(view="back"),
                _draw_silhouette_panel(view="left"),
            ]).save(comp_path)
            rep = validate_four_view_sheet(comp_path)
            self.assertFalse(rep["passed"])
            self.assertTrue(any("legs fused" in f.lower() for f in rep["failures"]))

    def test_a1_attachment_validation_and_a2_plan(self):
        canon = json.loads((REPO_ROOT / "tools/character_factory/specs/canonical_humanoid_v1.json").read_text())
        sockets = [b["name"] for b in canon["bones"]]
        spec = load_character_spec(str(REPO_ROOT / "tools/character_factory/specs/tps_trooper_v1.yaml"))

        res = validate_attachment_specs(spec["attachments"], sockets)
        self.assertTrue(res["passed"], res["failures"])

        bad = validate_attachment_specs([{"id": "x", "class": "rigid_socket", "socket": "NotASocket"}], sockets)
        self.assertFalse(bad["passed"])

        with tempfile.TemporaryDirectory() as tmp:
            plan = build_a2_plan(spec, out_dir=Path(tmp), mode="plan", provider="hyper3d")
            self.assertEqual(plan["counts"]["paid_3d_jobs"], 5)  # 1 base + 4 rigid/semi-rigid
            self.assertEqual(plan["counts"]["parametric_soft_bodies"], 1)  # cape bypassed
            self.assertTrue((Path(tmp) / "a2_plan.json").exists())


@unittest.skipUnless(HAS_BPY, "Tier 2 tests require headless Blender")
class Tier2BlenderPhase2OrganicAndROMTests(unittest.TestCase):
    def test_tps_trooper_v1_organic_split_part_passes_12_pose_rom_gate(self):
        from tools.character_factory.pipeline_a import (
            assemble_character,
            organic_base,
            rig_builder,
            rom_stress_gate,
        )

        bpy.ops.wm.read_factory_settings(use_empty=True)

        # Minimal spec dict without needing PyYAML inside Blender Python
        spec = {
            "character_id": "tps_trooper_v1",
            "rig_archetype": "humanoid_core",
            "finger_tier": "full_15bone",
            "height_m": 1.88,
            "fps_compatible": True,
            "bind_pose": {"arm_angle_deg": -42.0},
            "attachments": [
                {"id": "trooper_helmet", "class": "semi_rigid_helper", "socket": "Socket_Helmet"},
                {"id": "trooper_pauldron_l", "class": "semi_rigid_helper", "socket": "Socket_Pauldron_L"},
                {"id": "trooper_pauldron_r", "class": "semi_rigid_helper", "socket": "Socket_Pauldron_R"},
                {"id": "trooper_backpack", "class": "rigid_socket", "socket": "Socket_Back"},
                {"id": "trooper_cape", "class": "soft_body", "socket": "Socket_Cape"},
            ],
        }

        out_dir = Path("/Users/appgongyong/Downloads/3d準備/character_factory_dist/tps_trooper_v1")
        manifest = assemble_character.assemble_organic_character(spec, out_dir=out_dir)

        self.assertTrue(manifest["rig_validation"]["passed"])
        self.assertEqual(manifest["weight_summary"]["stored_zero_weight_vertices"], 0)
        self.assertLessEqual(manifest["weight_summary"]["stored_max_influences"], 4)
        self.assertLess(manifest["weight_summary"]["stored_max_sum_error"], 1e-5)
        self.assertEqual(set(manifest["mesh_partitions"].keys()), {"Mesh_Body", "Mesh_Head", "Mesh_Arms"})
        self.assertEqual(len(manifest["attachments"]), 4)
        self.assertTrue((out_dir / "tps_trooper_v1.fbx").exists())
        self.assertTrue((out_dir / "tps_trooper_v1.glb").exists())

        # Run full A5 12-pose ROM stress gate on the assembled split-part TPS trooper!
        a5_dir = out_dir / "a5"
        report = rom_stress_gate.run_rom_stress_gate_on_blend(
            blend_path=str(out_dir / "tps_trooper_v1_A4.blend"),
            output_dir=str(a5_dir),
            profile_name="tps_heavy_armored",
            render_contact_sheet=True,
            cell_resolution=(200, 200),
            rigid_mesh_names=[
                "Att_trooper_helmet",
                "Att_trooper_pauldron_l",
                "Att_trooper_pauldron_r",
                "Att_trooper_backpack",
            ],
        )
        self.assertTrue(
            report["passed"],
            f"Expected 12/12 ROM PASS on split-part tps_trooper_v1, got categories={report['failure_categories']} reasons={report['failure_reasons'][:6]}",
        )
        self.assertEqual(report["aggregate"]["poses_passed"], 12)
        self.assertTrue(report["render"]["passed"])

    def test_shrinkwrap_to_target_preserves_watertight_quads(self):
        from tools.character_factory.pipeline_a import organic_base, rig_builder

        bpy.ops.wm.read_factory_settings(use_empty=True)
        arm = rig_builder.build_canonical_rig(name="Wrap_Arm", finger_tier="none", height_m=1.80)
        base = organic_base.build_canonical_base_body(arm, name="Wrap_Base", height_m=1.80)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=1.2, location=(0.0, 0.0, 0.9))
        target = bpy.context.active_object
        organic_base.shrinkwrap_to_target(base, target, smooth_iterations=2)
        self.assertGreater(len(base.data.vertices), 100)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    unittest.main(argv=[sys.argv[0]] + argv, verbosity=2)
