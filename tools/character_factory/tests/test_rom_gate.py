"""Dual-tier automated test suite for Station A5 (12-Pose ROM Stress Test Gate).

Tier 1 (Pure Python + NumPy, <2s, ZERO bpy dependency):
    python3 -m pytest tools/character_factory/tests/test_rom_gate.py
    python3 -m unittest tools/character_factory/tests/test_rom_gate.py

Tier 2 (Headless Blender 5.2.3 LTS — positive synthetic rig + 4 mandatory negative injections):
    /Applications/Blender.app/Contents/MacOS/Blender -b --python \\
        tools/character_factory/tests/test_rom_gate.py
"""

from __future__ import annotations

import json
import math
import os
import shutil
import sys
import tempfile
import unittest

import numpy as np

# Ensure tools/ is importable regardless of cwd or invocation mode
_TESTS_DIR = os.path.dirname(os.path.abspath(__file__))
_FACTORY_DIR = os.path.dirname(_TESTS_DIR)
_TOOLS_DIR = os.path.dirname(_FACTORY_DIR)
if _TOOLS_DIR not in sys.path:
    sys.path.insert(0, _TOOLS_DIR)

from character_factory.core.rom_metrics import (  # noqa: E402
    QUAT_IDENTITY,
    audit_weight_hop_bleed,
    compute_all_drivers,
    compute_bone_hop_distances,
    compute_forearm_twist,
    compute_helmet_rotation,
    compute_pauldron_rotation,
    compute_upper_arm_twist,
    evaluate_dynamic_weight_bleed,
    evaluate_edge_and_normal_metrics,
    evaluate_joint_volume_collapse,
    evaluate_rig_and_weight_hygiene,
    quat_from_axis_angle,
    quat_mul,
    quat_normalize,
    quat_to_axis_angle,
    swing_twist_decompose,
)
from character_factory.core.rom_profiles import (  # noqa: E402
    CANONICAL_BONE_PARENTS,
    ROM_12_POSES,
    ROM_PROFILES,
    DriverConfig,
    ROMThresholds,
    get_rom_profile,
    resolve_bone_map,
)

try:
    import bpy  # type: ignore
    import bmesh  # type: ignore
    from mathutils import Matrix, Vector  # type: ignore

    _HAS_BPY = True
except ImportError:
    _HAS_BPY = False


# ===========================================================================
# Synthetic Pure-NumPy Geometry Helpers (Tier 1)
# ===========================================================================


def _make_cylinder_mesh(
    z_min: float = -0.25,
    z_max: float = 0.25,
    radius: float = 0.06,
    rings: int = 9,
    segs: int = 16,
) -> tuple[np.ndarray, np.ndarray]:
    """Build a triangulated open cylinder centered on the Z axis."""
    zs = np.linspace(z_min, z_max, rings)
    thetas = np.linspace(0.0, 2.0 * math.pi, segs, endpoint=False)
    verts = []
    for z in zs:
        for th in thetas:
            verts.append([radius * math.cos(th), radius * math.sin(th), z])
    verts_arr = np.asarray(verts, dtype=np.float64)

    tris = []
    for r in range(rings - 1):
        for s in range(segs):
            s_next = (s + 1) % segs
            v00 = r * segs + s
            v01 = r * segs + s_next
            v10 = (r + 1) * segs + s
            v11 = (r + 1) * segs + s_next
            tris.append([v00, v01, v11])
            tris.append([v00, v11, v10])
    return verts_arr, np.asarray(tris, dtype=np.int32)


def _rot_mat_4x4_z(angle_deg: float) -> np.ndarray:
    rad = math.radians(angle_deg)
    c, s = math.cos(rad), math.sin(rad)
    m = np.eye(4, dtype=np.float64)
    m[0, 0], m[0, 1] = c, -s
    m[1, 0], m[1, 1] = s, c
    return m


# ===========================================================================
# Tier 1: Pure-Python / NumPy Unit Tests (<2s)
# ===========================================================================


class Tier1ROMProfilesTests(unittest.TestCase):
    def test_12_pose_matrix_completeness_and_frames(self):
        self.assertEqual(len(ROM_12_POSES), 12)
        expected_ids = [f"P{i:02d}" for i in range(1, 13)]
        expected_names = [
            "Rest_APose",
            "ArmsDown_Relaxed",
            "Overhead_Reach_160",
            "CrossChest_RifleAim",
            "Elbow_MaxFlex_140",
            "Forearm_Twist_90",
            "UpperArm_Twist_80",
            "Spine_Twist_50",
            "Spine_Flex_Arch",
            "Deep_Squat_Cover",
            "Sprint_HighLunge",
            "Head_Look_Extreme",
        ]
        self.assertEqual([p.pose_id for p in ROM_12_POSES], expected_ids)
        self.assertEqual([p.name for p in ROM_12_POSES], expected_names)
        self.assertEqual([p.frame for p in ROM_12_POSES], list(range(1, 13)))

    def test_profile_presets_and_isolation_masks(self):
        self.assertIn("tps_heavy_armored", ROM_PROFILES)
        self.assertIn("fps_standard", ROM_PROFILES)
        tps = get_rom_profile("tps_heavy_armored")
        fps = get_rom_profile("fps_standard")
        self.assertTrue(tps.require_rigid_armor_check)
        self.assertFalse(fps.require_rigid_armor_check)
        with self.assertRaises(KeyError):
            get_rom_profile("nonexistent_profile")

        # Verify P11 Sprint_HighLunge isolates legs from Spine_03/back-gear
        p11 = next(p for p in tps.poses if p.pose_id == "P11")
        self.assertIn("Thigh_L", p11.active_bones)
        self.assertIn("Spine_03", p11.static_bleed_check_bones)
        # Verify P12 Head_Look_Extreme isolates head from shoulders
        p12 = next(p for p in tps.poses if p.pose_id == "P12")
        self.assertIn("Head", p12.active_bones)
        self.assertIn("Clavicle_L", p12.static_bleed_check_bones)

    def test_bone_alias_resolution(self):
        mixamo_bones = [
            "mixamorig:Hips",
            "mixamorig:Spine",
            "mixamorig:Spine1",
            "mixamorig:Spine2",
            "mixamorig:Head",
            "mixamorig:LeftArm",
            "mixamorig:LeftForeArm",
            "mixamorig:LeftHand",
        ]
        bmap = resolve_bone_map(mixamo_bones)
        self.assertEqual(bmap["Pelvis"], "mixamorig:Hips")
        self.assertEqual(bmap["Spine_03"], "mixamorig:Spine2")
        self.assertEqual(bmap["UpperArm_L"], "mixamorig:LeftArm")

        custom = resolve_bone_map(["CustomPelvis", "CustomArm"], custom_aliases={"Pelvis": "CustomPelvis"})
        self.assertEqual(custom["Pelvis"], "CustomPelvis")


class Tier1ROMMetricsTests(unittest.TestCase):
    def test_gate1_volume_collapse_pass_and_fail(self):
        rest_v, tris = _make_cylinder_mesh(z_min=-0.25, z_max=0.25, radius=0.06, rings=11, segs=16)
        band = {
            "name": "Wrist_L",
            "rest_parent_head": [0.0, 0.0, -0.25],
            "rest_joint": [0.0, 0.0, 0.0],
            "rest_child_tail": [0.0, 0.0, 0.25],
            "posed_parent_head": [0.0, 0.0, -0.25],
            "posed_joint": [0.0, 0.0, 0.0],
            "posed_child_tail": [0.0, 0.0, 0.25],
            "band_half_ratio": 0.12,
        }

        # Clean rest pose passes with rho_rad == 1.0, rho_area == 1.0
        ok = evaluate_joint_volume_collapse(rest_v, rest_v.copy(), tris, [band])
        self.assertTrue(ok["passed"], ok)
        self.assertAlmostEqual(ok["min_rho_rad"], 1.0, places=4)
        self.assertAlmostEqual(ok["min_rho_area"], 1.0, places=4)

        # Candy-wrapper pinch at joint: shrink radius in center band to 0.50 (< 0.62)
        pinched_v = rest_v.copy()
        w_center = np.exp(-((rest_v[:, 2] / 0.05) ** 2))
        scale_xy = 1.0 - 0.55 * w_center
        pinched_v[:, 0] *= scale_xy
        pinched_v[:, 1] *= scale_xy
        bad_rad = evaluate_joint_volume_collapse(rest_v, pinched_v, tris, [band])
        self.assertFalse(bad_rad["passed"])
        self.assertLess(bad_rad["min_rho_rad"], 0.62)

        # Ballooning area ratio > 1.65 fails
        balloon_v = rest_v.copy()
        balloon_v[:, 0] *= 1.85
        balloon_v[:, 1] *= 1.85
        bad_area = evaluate_joint_volume_collapse(rest_v, balloon_v, tris, [band])
        self.assertFalse(bad_area["passed"])
        self.assertGreater(bad_area["max_rho_area"], 1.65)

    def test_gate2_dynamic_and_static_hop_weight_bleed(self):
        # Bone hop distances verify Canonical Humanoid v1 parallel leaf rules
        hops = compute_bone_hop_distances(CANONICAL_BONE_PARENTS)
        self.assertEqual(hops["UpperArmTwist_L"]["Clavicle_L"], 2)
        self.assertEqual(hops["ForeArmTwist_L"]["Hand_L"], 2)
        self.assertEqual(hops["Spine_03"]["Thigh_L"], 4)

        bones = list(CANONICAL_BONE_PARENTS.keys())
        bidx = {b: i for i, b in enumerate(bones)}

        # Clean adjacent weights pass static hop audit
        clean_weights = [
            [(bidx["Spine_03"], 1.0)],
            [(bidx["Clavicle_L"], 0.5), (bidx["UpperArmTwist_L"], 0.5)],
            [(bidx["ForeArmTwist_L"], 0.6), (bidx["Hand_L"], 0.4)],
        ]
        ok_hop = audit_weight_hop_bleed(clean_weights, bones, CANONICAL_BONE_PARENTS)
        self.assertTrue(ok_hop["passed"], ok_hop)

        # Inject 15% Thigh_L weight onto Spine_03 vertex (hop=4 > 2) -> FAIL
        bleed_weights = list(clean_weights) + [[(bidx["Spine_03"], 0.85), (bidx["Thigh_L"], 0.15)]]
        bad_hop = audit_weight_hop_bleed(bleed_weights, bones, CANONICAL_BONE_PARENTS)
        self.assertFalse(bad_hop["passed"])
        self.assertEqual(bad_hop["violating_vertex_count"], 1)
        self.assertEqual(bad_hop["max_hop_distance"], 4)

        # Dynamic isolated-pose local-space bleed check
        rest_v = np.array([[0.0, 0.2, 1.3], [0.1, 0.2, 1.3], [-0.1, 0.2, 1.3]], dtype=np.float64)
        owners = np.array([0, 0, 0], dtype=np.int32)
        rest_mats = np.array([np.eye(4, dtype=np.float64)])
        # Rigid rotation of static bone alone produces 0.0 bleed in bone local space
        rot_mat = _rot_mat_4x4_z(25.0)
        posed_mats = np.array([rot_mat])
        posed_rigid = rest_v @ rot_mat[:3, :3].T + rot_mat[:3, 3]
        ok_dyn = evaluate_dynamic_weight_bleed(rest_v, posed_rigid, owners, [0], rest_mats, posed_mats)
        self.assertTrue(ok_dyn["passed"], ok_dyn)
        self.assertAlmostEqual(ok_dyn["max_m"], 0.0, places=6)

        # Inject 20mm spurious bleed displacement -> FAIL
        posed_bleed = posed_rigid.copy()
        posed_bleed[0, 2] += 0.020
        bad_dyn = evaluate_dynamic_weight_bleed(rest_v, posed_bleed, owners, [0], rest_mats, posed_mats)
        self.assertFalse(bad_dyn["passed"])
        self.assertGreater(bad_dyn["max_m"], 0.015)

    def test_gate3_edge_stretch_rigid_armor_and_normal_inversion(self):
        rest_v, tris = _make_cylinder_mesh(z_min=0.0, z_max=1.0, radius=0.12, rings=6, segs=12)
        n = rest_v.shape[0]
        rigid_mask = np.zeros(n, dtype=bool)
        rigid_mask[:24] = True  # Bottom two rings marked as rigid armor

        # Clean rigid 160 deg rotation of entire mesh: zero stretch, zero normal flip!
        rot160 = _rot_mat_4x4_z(160.0)
        posed_rot = rest_v @ rot160[:3, :3].T
        ok = evaluate_edge_and_normal_metrics(
            rest_verts=rest_v,
            posed_verts=posed_rot,
            triangles=tris,
            rigid_vertex_mask=rigid_mask,
            character_height_m=1.75,
            tri_owner_bones=np.zeros(tris.shape[0], dtype=np.int32),
            rest_bone_mats=np.array([np.eye(4)]),
            posed_bone_mats=np.array([rot160]),
        )
        self.assertTrue(ok["passed"], ok)
        self.assertEqual(ok["normals"]["inverted_triangles"], 0)

        # Rigid armor deformed by 15% (> 1.08) -> FAIL rigid_armor_deformation
        posed_bad_rigid = rest_v.copy()
        posed_bad_rigid[:24, 0] *= 1.18
        bad_rigid = evaluate_edge_and_normal_metrics(
            rest_verts=rest_v, posed_verts=posed_bad_rigid, triangles=tris, rigid_vertex_mask=rigid_mask
        )
        self.assertFalse(bad_rigid["passed"])
        self.assertIn("rigid_armor_deformation", bad_rigid["failure_categories"])

        # Cloth extreme stretch > 3.0 with delta_l > 0.04m -> FAIL edge_stretch
        posed_bad_cloth = rest_v.copy()
        posed_bad_cloth[-1, 2] += 0.50
        bad_cloth = evaluate_edge_and_normal_metrics(
            rest_verts=rest_v, posed_verts=posed_bad_cloth, triangles=tris, rigid_vertex_mask=rigid_mask
        )
        self.assertFalse(bad_cloth["passed"])
        self.assertIn("edge_stretch", bad_cloth["failure_categories"])

        # Normal inversion: invert Z on posed mesh without rotating bone -> FAIL normal_flip
        posed_flip = rest_v.copy()
        posed_flip[:, 2] = -posed_flip[:, 2]
        bad_flip = evaluate_edge_and_normal_metrics(
            rest_verts=rest_v,
            posed_verts=posed_flip,
            triangles=tris,
            tri_owner_bones=np.zeros(tris.shape[0], dtype=np.int32),
            rest_bone_mats=np.array([np.eye(4)]),
            posed_bone_mats=np.array([np.eye(4)]),
        )
        self.assertFalse(bad_flip["passed"])
        self.assertIn("normal_flip", bad_flip["failure_categories"])

    def test_gate4_static_weight_and_rig_hygiene(self):
        deform = [False, True, True, True, True, True]  # bone 0 is non-deform Root
        bnames = ["Root", "B1", "B2", "B3", "B4", "B5"]
        id_xf = {"name": "Arm", "location": [0, 0, 0], "rotation_euler": [0, 0, 0], "scale": [1, 1, 1]}
        mesh_xf = [{"name": "Mesh", "location": [0, 0, 0], "rotation_euler": [0, 0, 0], "scale": [1, 1, 1]}]

        clean_w = [[(1, 0.5), (2, 0.5)], [(2, 1.0)]]
        self.assertTrue(evaluate_rig_and_weight_hygiene(clean_w, deform, id_xf, mesh_xf, bnames)["passed"])

        # inf > 4 fails
        over4 = [[(1, 0.2), (2, 0.2), (3, 0.2), (4, 0.2), (5, 0.2)]]
        r_over4 = evaluate_rig_and_weight_hygiene(over4, deform, id_xf, mesh_xf, bnames)
        self.assertFalse(r_over4["passed"])
        self.assertIn("weight_hygiene", r_over4["failure_categories"])

        # inf == 0 fails
        zero_w = [[(1, 1.0)], []]
        r_zero = evaluate_rig_and_weight_hygiene(zero_w, deform, id_xf, mesh_xf, bnames)
        self.assertFalse(r_zero["passed"])
        self.assertEqual(r_zero["zero_weight_verts"], 1)

        # unnormalized sum fails
        unnorm = [[(1, 0.5), (2, 0.4)]]
        self.assertFalse(evaluate_rig_and_weight_hygiene(unnorm, deform, id_xf, mesh_xf, bnames)["passed"])

        # non-deform bone weight fails
        non_def = [[(0, 0.2), (1, 0.8)]]
        r_nd = evaluate_rig_and_weight_hygiene(non_def, deform, id_xf, mesh_xf, bnames)
        self.assertFalse(r_nd["passed"])
        self.assertIn("Root", r_nd["non_deform_bones_hit"])

        # non-identity transform fails
        bad_xf = {"name": "Arm", "location": [0, 0, 0], "rotation_euler": [0, 0, 0], "scale": [1, 1, 1.05]}
        r_xf = evaluate_rig_and_weight_hygiene(clean_w, deform, bad_xf, mesh_xf, bnames)
        self.assertFalse(r_xf["passed"])
        self.assertIn("rig_hygiene", r_xf["failure_categories"])

    def test_gate5_swing_twist_and_180_singularity_and_drivers(self):
        # 1. General swing + twist reconstruction: q == q_swing * q_twist
        q_s_in = quat_from_axis_angle([1.0, 0.0, 0.3], math.radians(72.0))
        q_t_in = quat_from_axis_angle([0.0, 1.0, 0.0], math.radians(80.0))
        q_comb = quat_mul(q_s_in, q_t_in)
        q_s_out, q_t_out, theta = swing_twist_decompose(q_comb, twist_axis=(0.0, 1.0, 0.0))
        recon = quat_normalize(quat_mul(q_s_out, q_t_out), canonical_w=True)
        self.assertGreater(abs(float(np.dot(recon, quat_normalize(q_comb)))), 0.999999)
        self.assertAlmostEqual(math.degrees(theta), 80.0, places=4)

        # 2. Exact 180-degree pure-swing singularity (around X, perpendicular to Y twist axis)
        q_180_x = quat_from_axis_angle([1.0, 0.0, 0.0], math.pi)
        q_s_180, q_t_180, theta_180 = swing_twist_decompose(q_180_x, twist_axis=(0.0, 1.0, 0.0))
        self.assertTrue(np.all(np.isfinite(q_s_180)))
        self.assertTrue(np.all(np.isfinite(q_t_180)))
        self.assertAlmostEqual(theta_180, 0.0, places=6)
        self.assertGreater(abs(float(np.dot(q_t_180, QUAT_IDENTITY))), 0.999999)
        self.assertGreater(abs(float(np.dot(q_s_180, q_180_x))), 0.999999)

        # 3. ForeArmTwist (+0.60) & UpperArmTwist (-0.55)
        q_hand_90 = quat_from_axis_angle([0.0, 1.0, 0.0], math.radians(90.0))
        q_fa = compute_forearm_twist(q_hand_90, weight=0.60)
        _, fa_ang = quat_to_axis_angle(q_fa)
        self.assertAlmostEqual(math.degrees(fa_ang), 54.0, places=3)

        q_ua = quat_mul(
            quat_from_axis_angle([0.0, 0.0, 1.0], math.radians(120.0)),
            quat_from_axis_angle([0.0, 1.0, 0.0], math.radians(80.0)),
        )
        q_uat = compute_upper_arm_twist(q_ua, weight=-0.55)
        _, _, uat_signed = swing_twist_decompose(q_uat, twist_axis=(0.0, 1.0, 0.0))
        self.assertAlmostEqual(math.degrees(uat_signed), -44.0, places=3)

        # 4. Helper_Pauldron: 45% swing-only (0% twist), clamped <= 35 deg
        # 120 deg swing * 0.45 = 54 deg -> clamped to 35 deg, with 0 deg axial twist!
        q_pd = compute_pauldron_rotation(q_ua, swing_weight=0.45, max_angle_deg=35.0)
        _, pd_ang = quat_to_axis_angle(q_pd)
        self.assertAlmostEqual(math.degrees(pd_ang), 35.0, places=3)
        _, _, pd_twist = swing_twist_decompose(q_pd, twist_axis=(0.0, 1.0, 0.0))
        self.assertAlmostEqual(math.degrees(pd_twist), 0.0, places=4)

        # Moderate 40 deg swing * 0.45 = 18 deg (below 35 deg clamp)
        q_ua_small = quat_from_axis_angle([0.0, 0.0, 1.0], math.radians(40.0))
        q_pd_small = compute_pauldron_rotation(q_ua_small, swing_weight=0.45, max_angle_deg=35.0)
        _, pd_small_ang = quat_to_axis_angle(q_pd_small)
        self.assertAlmostEqual(math.degrees(pd_small_ang), 18.0, places=3)

        # 5. Helper_Helmet: 40% tracking, capped at 30 deg
        q_head_60 = quat_from_axis_angle([0.0, 1.0, 0.0], math.radians(60.0))
        q_hlm = compute_helmet_rotation(q_head_60, track_weight=0.40, max_angle_deg=30.0)
        _, hlm_ang = quat_to_axis_angle(q_hlm)
        self.assertAlmostEqual(math.degrees(hlm_ang), 24.0, places=3)

        q_head_95 = quat_from_axis_angle([0.0, 1.0, 0.0], math.radians(95.0))
        q_hlm_cap = compute_helmet_rotation(q_head_95, track_weight=0.40, max_angle_deg=30.0)
        _, hlm_cap_ang = quat_to_axis_angle(q_hlm_cap)
        self.assertAlmostEqual(math.degrees(hlm_cap_ang), 30.0, places=3)

        # compute_all_drivers batch check
        drv = compute_all_drivers({"UpperArm_L": q_ua, "Hand_L": q_hand_90, "Head": q_head_60}, DriverConfig())
        self.assertIn("UpperArmTwist_L", drv)
        self.assertIn("ForeArmTwist_L", drv)
        self.assertIn("Helper_Pauldron_L", drv)
        self.assertIn("Helper_Helmet", drv)


# ===========================================================================
# Tier 2: Headless Blender 5.2.3 LTS Synthetic Rig & Negative-Injection Tests
# ===========================================================================


def _build_synthetic_canonical_humanoid():
    """Create a clean Canonical Humanoid v1 rig + skinned mesh + rigid armor blocks in Blender."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = 30

    arm_data = bpy.data.armatures.new("CanonicalRig")
    arm_obj = bpy.data.objects.new("CanonicalRig", arm_data)
    scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones

    def _add_bone(
        name: str,
        head: tuple[float, float, float],
        tail: tuple[float, float, float],
        parent: str | None = None,
        use_deform: bool = True,
        z_hint: tuple[float, float, float] = (0.0, -1.0, 0.0),
    ):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        if parent is not None:
            b.parent = eb[parent]
            b.use_connect = False
        b.use_deform = use_deform
        b.align_roll(Vector(z_hint))
        return b

    # Torso & head (height ~1.80m, facing -Y, Left = +X, Right = -X)
    _add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.15), parent=None, use_deform=False)
    _add_bone("Pelvis", (0.0, 0.0, 0.92), (0.0, 0.0, 1.06), parent="Root")
    _add_bone("Spine_01", (0.0, 0.0, 1.06), (0.0, 0.0, 1.20), parent="Pelvis")
    _add_bone("Spine_02", (0.0, 0.0, 1.20), (0.0, 0.0, 1.34), parent="Spine_01")
    _add_bone("Spine_03", (0.0, 0.0, 1.34), (0.0, 0.0, 1.50), parent="Spine_02")
    _add_bone("Neck_01", (0.0, 0.0, 1.50), (0.0, 0.0, 1.59), parent="Spine_03")
    _add_bone("Head", (0.0, 0.0, 1.59), (0.0, 0.0, 1.79), parent="Neck_01")
    _add_bone("Helper_Helmet", (0.0, 0.0, 1.62), (0.0, 0.0, 1.80), parent="Head")
    _add_bone("Socket_Back", (0.0, 0.16, 1.38), (0.0, 0.24, 1.38), parent="Spine_03", use_deform=False)

    # Arms in -42 deg A-Pose
    ang = math.radians(42.0)
    ca, sa = math.cos(ang), math.sin(ang)
    for side, sx in (("L", 1.0), ("R", -1.0)):
        clav_h = (sx * 0.05, 0.0, 1.46)
        sh_pos = (sx * 0.19, 0.0, 1.45)
        ua_len, la_len, ha_len = 0.30, 0.27, 0.15
        el_pos = (sh_pos[0] + sx * ua_len * ca, 0.015, sh_pos[2] - ua_len * sa)
        wr_pos = (el_pos[0] + sx * la_len * ca, 0.0, el_pos[2] - la_len * sa)
        ha_end = (wr_pos[0] + sx * ha_len * ca, 0.0, wr_pos[2] - ha_len * sa)

        _add_bone(f"Clavicle_{side}", clav_h, sh_pos, parent="Spine_03")
        _add_bone(f"Helper_Pauldron_{side}", sh_pos, el_pos, parent=f"Clavicle_{side}")
        _add_bone(f"UpperArm_{side}", sh_pos, el_pos, parent=f"Clavicle_{side}")
        # Parallel leaf twist bones (Spec §3.2)
        ua_mid = tuple(0.5 * (sh_pos[i] + el_pos[i]) for i in range(3))
        _add_bone(f"UpperArmTwist_{side}", sh_pos, ua_mid, parent=f"UpperArm_{side}")
        _add_bone(f"LowerArm_{side}", el_pos, wr_pos, parent=f"UpperArm_{side}")
        la_mid = tuple(0.5 * (el_pos[i] + wr_pos[i]) for i in range(3))
        _add_bone(f"ForeArmTwist_{side}", la_mid, wr_pos, parent=f"LowerArm_{side}")
        _add_bone(f"Hand_{side}", wr_pos, ha_end, parent=f"LowerArm_{side}")

    # Legs (shoulder-width stance, slight 4 deg forward knee preload)
    for side, sx in (("L", 1.0), ("R", -1.0)):
        hip = (sx * 0.11, 0.0, 0.92)
        knee = (sx * 0.11, -0.025, 0.50)
        ankle = (sx * 0.11, 0.0, 0.08)
        toe_base = (sx * 0.11, -0.12, 0.02)
        toe_tip = (sx * 0.11, -0.20, 0.02)
        _add_bone(f"Thigh_{side}", hip, knee, parent="Pelvis")
        _add_bone(f"Calf_{side}", knee, ankle, parent=f"Thigh_{side}")
        _add_bone(f"Foot_{side}", ankle, toe_base, parent=f"Calf_{side}", z_hint=(0.0, 0.0, 1.0))
        _add_bone(f"Toe_{side}", toe_base, toe_tip, parent=f"Foot_{side}", z_hint=(0.0, 0.0, 1.0))

    # Cache bone rest segment endpoints for clean analytical skinning
    bone_segs = {
        b.name: (b.head.copy(), b.tail.copy())
        for b in arm_data.edit_bones
    }
    bpy.ops.object.mode_set(mode="OBJECT")

    # Build clean procedural humanoid body + rigid back-gear / pauldron / helmet blocks
    mesh_data = bpy.data.meshes.new("SyntheticHumanoidMesh")
    mesh_obj = bpy.data.objects.new("SyntheticHumanoid", mesh_data)
    scene.collection.objects.link(mesh_obj)

    bm = bmesh.new()
    # Record explicit per-vertex (bone_weights_dict, is_rigid)
    vert_weight_records: list[tuple[dict[str, float], bool]] = []

    def _add_tube_chain(
        stations: list[tuple[Vector, float, float, dict[str, float]]],
        segs: int = 16,
        is_rigid: bool = False,
    ) -> None:
        """Build a closed capped tube along stations [(center, rx, ry, weights_dict), ...]."""
        ring_verts = []
        for idx, (ctr, rx, ry, wdict) in enumerate(stations):
            if idx == 0:
                tangent = (stations[1][0] - ctr).normalized()
            elif idx == len(stations) - 1:
                tangent = (ctr - stations[idx - 1][0]).normalized()
            else:
                tangent = (stations[idx + 1][0] - stations[idx - 1][0]).normalized()

            ref = Vector((0.0, -1.0, 0.0)) if abs(tangent.y) < 0.9 else Vector((0.0, 0.0, 1.0))
            side_x = tangent.cross(ref).normalized()
            side_y = side_x.cross(tangent).normalized()

            ring = []
            for s in range(segs):
                th = 2.0 * math.pi * s / segs
                p = ctr + side_x * (rx * math.cos(th)) + side_y * (ry * math.sin(th))
                v = bm.verts.new(p)
                vert_weight_records.append((dict(wdict), is_rigid))
                ring.append(v)
            ring_verts.append(ring)

        for r in range(len(ring_verts) - 1):
            r0, r1 = ring_verts[r], ring_verts[r + 1]
            for s in range(segs):
                sn = (s + 1) % segs
                bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
        # End caps
        c_bot = bm.verts.new(stations[0][0])
        vert_weight_records.append((dict(stations[0][3]), is_rigid))
        c_top = bm.verts.new(stations[-1][0])
        vert_weight_records.append((dict(stations[-1][3]), is_rigid))
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((c_bot, ring_verts[0][sn], ring_verts[0][s]))
            bm.faces.new((c_top, ring_verts[-1][s], ring_verts[-1][sn]))

    def _add_rigid_box(
        center: Vector,
        size: Vector,
        bone_name: str,
        subdivs: int = 2,
    ) -> list[int]:
        """Add a subdivided rigid armor block 100% bound to ``bone_name``."""
        start_idx = len(vert_weight_records)
        ret = bmesh.ops.create_cube(bm, size=1.0)
        box_verts = ret["verts"]
        box_edges = list({e for v in box_verts for e in v.link_edges})
        bmesh.ops.subdivide_edges(bm, edges=box_edges, cuts=subdivs, use_grid_fill=True)
        bm.verts.ensure_lookup_table()
        for i in range(start_idx, len(bm.verts)):
            v = bm.verts[i]
            v.co = Vector((center.x + v.co.x * size.x, center.y + v.co.y * size.y, center.z + v.co.z * size.z))
            vert_weight_records.append(({bone_name: 1.0}, True))
        return list(range(start_idx, len(bm.verts)))

    # 1. Torso + Neck + Head tube (smooth anatomical seams, hop <= 1)
    torso_stations = [
        (Vector((0.0, 0.0, 0.88)), 0.145, 0.105, {"Pelvis": 1.0}),
        (Vector((0.0, 0.0, 0.97)), 0.150, 0.110, {"Pelvis": 1.0}),
        (Vector((0.0, 0.0, 1.06)), 0.142, 0.102, {"Pelvis": 0.5, "Spine_01": 0.5}),
        (Vector((0.0, 0.0, 1.13)), 0.140, 0.102, {"Spine_01": 1.0}),
        (Vector((0.0, 0.0, 1.20)), 0.150, 0.108, {"Spine_01": 0.5, "Spine_02": 0.5}),
        (Vector((0.0, 0.0, 1.27)), 0.162, 0.115, {"Spine_02": 1.0}),
        (Vector((0.0, 0.0, 1.34)), 0.172, 0.120, {"Spine_02": 0.5, "Spine_03": 0.5}),
        (Vector((0.0, 0.0, 1.44)), 0.175, 0.118, {"Spine_03": 1.0}),
        (Vector((0.0, 0.0, 1.50)), 0.075, 0.072, {"Spine_03": 0.5, "Neck_01": 0.5}),
        (Vector((0.0, 0.0, 1.55)), 0.062, 0.062, {"Neck_01": 1.0}),
        (Vector((0.0, 0.0, 1.59)), 0.068, 0.070, {"Neck_01": 0.5, "Head": 0.5}),
        (Vector((0.0, 0.0, 1.69)), 0.095, 0.105, {"Head": 1.0}),
        (Vector((0.0, 0.0, 1.79)), 0.075, 0.085, {"Head": 1.0}),
    ]
    _add_tube_chain(torso_stations, segs=16)

    # 2. Arms (anatomical ring spacing & Twist bone seams at shoulder and wrist)
    for side in ("L", "R"):
        clav_h, sh = bone_segs[f"Clavicle_{side}"]
        _, el = bone_segs[f"UpperArm_{side}"]
        _, wr = bone_segs[f"LowerArm_{side}"]
        _, ha_e = bone_segs[f"Hand_{side}"]

        arm_stations = [
            (clav_h.lerp(sh, 0.25), 0.044, 0.044, {f"Clavicle_{side}": 1.0}),
            (sh.lerp(el, 0.00), 0.042, 0.042, {f"Clavicle_{side}": 0.50, f"UpperArmTwist_{side}": 0.50}),
            (sh.lerp(el, 0.30), 0.040, 0.040, {f"UpperArmTwist_{side}": 1.0}),
            (sh.lerp(el, 0.55), 0.038, 0.038, {f"UpperArmTwist_{side}": 0.50, f"UpperArm_{side}": 0.50}),
            (sh.lerp(el, 0.78), 0.036, 0.036, {f"UpperArm_{side}": 1.0}),
            (el.lerp(wr, 0.00), 0.035, 0.035, {f"UpperArm_{side}": 0.50, f"LowerArm_{side}": 0.50}),
            (el.lerp(wr, 0.32), 0.034, 0.034, {f"LowerArm_{side}": 1.0}),
            (el.lerp(wr, 0.62), 0.032, 0.032, {f"LowerArm_{side}": 0.50, f"ForeArmTwist_{side}": 0.50}),
            (el.lerp(wr, 0.85), 0.030, 0.030, {f"ForeArmTwist_{side}": 1.0}),
            (wr.lerp(ha_e, 0.00), 0.029, 0.029, {f"ForeArmTwist_{side}": 0.50, f"Hand_{side}": 0.50}),
            (wr.lerp(ha_e, 0.48), 0.034, 0.022, {f"Hand_{side}": 1.0}),
            (ha_e, 0.028, 0.018, {f"Hand_{side}": 1.0}),
        ]
        _add_tube_chain(arm_stations, segs=16)

    # 3. Legs (anatomical ring spacing so 125 deg squat knee flex stays fold-free)
    for side in ("L", "R"):
        hip, knee = bone_segs[f"Thigh_{side}"]
        _, ankle = bone_segs[f"Calf_{side}"]
        _, toe_b = bone_segs[f"Foot_{side}"]
        _, toe_t = bone_segs[f"Toe_{side}"]

        leg_stations = [
            (hip + Vector((0.0, 0.0, 0.06)), 0.062, 0.062, {"Pelvis": 1.0}),
            (hip, 0.060, 0.060, {"Pelvis": 0.50, f"Thigh_{side}": 0.50}),
            (hip.lerp(knee, 0.30), 0.056, 0.056, {f"Thigh_{side}": 1.0}),
            (hip.lerp(knee, 0.72), 0.050, 0.050, {f"Thigh_{side}": 1.0}),
            (knee, 0.046, 0.046, {f"Thigh_{side}": 0.50, f"Calf_{side}": 0.50}),
            (knee.lerp(ankle, 0.28), 0.044, 0.044, {f"Calf_{side}": 1.0}),
            (knee.lerp(ankle, 0.72), 0.038, 0.038, {f"Calf_{side}": 1.0}),
            (ankle, 0.036, 0.036, {f"Calf_{side}": 0.50, f"Foot_{side}": 0.50}),
            (toe_b, 0.042, 0.026, {f"Foot_{side}": 1.0}),
            (toe_t, 0.036, 0.018, {f"Foot_{side}": 0.30, f"Toe_{side}": 0.70}),
        ]
        _add_tube_chain(leg_stations, segs=16)

    # 4. Rigid Armor Blocks (Back-gear canister, Pauldrons, Helmet collar)
    back_gear_vidxs = _add_rigid_box(
        center=Vector((0.0, 0.19, 1.38)),
        size=Vector((0.26, 0.14, 0.28)),
        bone_name="Spine_03",
        subdivs=2,
    )
    for side, sx in (("L", 1.0), ("R", -1.0)):
        _add_rigid_box(
            center=Vector((sx * 0.24, 0.0, 1.47)),
            size=Vector((0.12, 0.14, 0.10)),
            bone_name=f"Helper_Pauldron_{side}",
            subdivs=1,
        )
    _add_rigid_box(
        center=Vector((0.0, 0.02, 1.72)),
        size=Vector((0.22, 0.23, 0.16)),
        bone_name="Helper_Helmet",
        subdivs=1,
    )

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh_data)
    bm.free()
    mesh_data.update()

    # Create vertex groups for all deform bones + RigidArmor utility group
    vgroups = {}
    for b in arm_obj.data.bones:
        if b.use_deform:
            vgroups[b.name] = mesh_obj.vertex_groups.new(name=b.name)
    vg_rigid = mesh_obj.vertex_groups.new(name="RigidArmor")

    for vi, (wdict, is_rigid) in enumerate(vert_weight_records):
        for bname, w in wdict.items():
            vgroups[bname].add([vi], float(w), "REPLACE")
        if is_rigid:
            vg_rigid.add([vi], 1.0, "REPLACE")

    # Bind mesh to armature with identity transforms
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj

    bpy.context.view_layer.update()
    return arm_obj, mesh_obj, back_gear_vidxs


@unittest.skipUnless(_HAS_BPY, "Tier 2 tests require headless Blender runtime")
class Tier2BlenderROMGateTests(unittest.TestCase):
    def test_01_positive_synthetic_canonical_humanoid_passes_with_36_cell_sheet(self):
        from character_factory.pipeline_a.rom_stress_gate import run_rom_stress_gate

        arm_obj, _, _ = _build_synthetic_canonical_humanoid()
        with tempfile.TemporaryDirectory(prefix="a5_rom_pos_") as tmpdir:
            report = run_rom_stress_gate(
                output_dir=tmpdir,
                armature_name=arm_obj.name,
                profile_name="tps_heavy_armored",
                enable_twist_drivers=True,
                render_contact_sheet=True,
                cell_resolution=(240, 240),
            )
            self.assertTrue(
                report["passed"],
                f"Clean Canonical Humanoid v1 failed ROM gate:\n"
                f"categories={report['failure_categories']}\n"
                f"reasons={report['failure_reasons'][:10]}",
            )
            self.assertEqual(report["aggregate"]["poses_total"], 12)
            self.assertEqual(report["aggregate"]["poses_passed"], 12)
            self.assertEqual(report["render"]["cell_count"], 36)
            self.assertTrue(report["render"]["passed"], report["render"]["warnings"])

            sheet_path = report["render"]["contact_sheet_path"]
            report_path = report["report_path"]
            self.assertTrue(os.path.isfile(sheet_path))
            self.assertTrue(os.path.isfile(report_path))
            with open(report_path, "r", encoding="utf-8") as f:
                loaded = json.load(f)
            self.assertTrue(loaded["passed"])

            # Optionally copy positive contact sheet to requested artifact path
            save_copy = os.environ.get("A5_SAVE_CONTACT_SHEET_PATH")
            if save_copy:
                os.makedirs(os.path.dirname(os.path.abspath(save_copy)), exist_ok=True)
                shutil.copy2(sheet_path, save_copy)

    def test_02_negative_injection_remove_twist_drive_triggers_volume_collapse(self):
        from character_factory.pipeline_a.rom_stress_gate import run_rom_stress_gate

        arm_obj, _, _ = _build_synthetic_canonical_humanoid()
        report = run_rom_stress_gate(
            output_dir=None,
            armature_name=arm_obj.name,
            profile_name="tps_heavy_armored",
            enable_twist_drivers=False,
            render_contact_sheet=False,
        )
        self.assertFalse(report["passed"], "Removing Twist bone drive MUST fail ROM gate")
        self.assertIn(
            "volume_collapse",
            report["failure_categories"],
            f"Expected volume_collapse, got {report['failure_categories']}: {report['failure_reasons']}",
        )
        self.assertIsNotNone(report["aggregate"]["min_rho_rad"])
        self.assertLess(report["aggregate"]["min_rho_rad"], 0.62)

    def test_03_negative_injection_15pct_thigh_bleed_into_back_gear(self):
        from character_factory.pipeline_a.rom_stress_gate import run_rom_stress_gate

        arm_obj, mesh_obj, back_gear_vidxs = _build_synthetic_canonical_humanoid()
        vg_sp3 = mesh_obj.vertex_groups["Spine_03"]
        vg_thigh = mesh_obj.vertex_groups["Thigh_L"]
        # Inject 15% Thigh_L bleed into rigid back-gear block (normalized: 85% Spine_03 + 15% Thigh_L)
        for vi in back_gear_vidxs:
            vg_sp3.add([vi], 0.85, "REPLACE")
            vg_thigh.add([vi], 0.15, "REPLACE")

        report = run_rom_stress_gate(
            output_dir=None,
            armature_name=arm_obj.name,
            profile_name="tps_heavy_armored",
            enable_twist_drivers=True,
            render_contact_sheet=False,
        )
        self.assertFalse(report["passed"], "15% thigh bleed into back-gear MUST fail ROM gate")
        self.assertIn(
            "weight_bleed",
            report["failure_categories"],
            f"Expected weight_bleed, got {report['failure_categories']}: {report['failure_reasons']}",
        )
        # Caught by BOTH static hop-distance (>2) AND dynamic isolated-pose displacement (>5mm)
        self.assertFalse(report["static_checks"]["hop_bleed"]["passed"])
        self.assertGreater(report["aggregate"]["max_bleed_p99_m"], 0.005)

    def test_04_negative_injection_max_inf_5_triggers_weight_hygiene(self):
        from character_factory.pipeline_a.rom_stress_gate import run_rom_stress_gate

        arm_obj, mesh_obj, _ = _build_synthetic_canonical_humanoid()
        # Inject 5 normalized bone influences on vertex 0
        v0 = 0
        for vg in mesh_obj.vertex_groups:
            if vg.name != "RigidArmor":
                try:
                    vg.remove([v0])
                except RuntimeError:
                    pass
        for bname in ("Pelvis", "Spine_01", "Spine_02", "Thigh_L", "Thigh_R"):
            mesh_obj.vertex_groups[bname].add([v0], 0.20, "REPLACE")

        report = run_rom_stress_gate(
            output_dir=None,
            armature_name=arm_obj.name,
            profile_name="tps_heavy_armored",
            enable_twist_drivers=True,
            render_contact_sheet=False,
        )
        self.assertFalse(report["passed"], "max_inf=5 MUST fail ROM gate")
        self.assertIn("weight_hygiene", report["failure_categories"])
        self.assertEqual(report["static_checks"]["hygiene"]["max_influences"], 5)
        self.assertGreaterEqual(report["static_checks"]["hygiene"]["over_4_influence_verts"], 1)

    def test_05_negative_injection_zero_weight_vertex_triggers_weight_hygiene(self):
        from character_factory.pipeline_a.rom_stress_gate import run_rom_stress_gate

        arm_obj, mesh_obj, _ = _build_synthetic_canonical_humanoid()
        # Strip all bone weights from vertex 0 -> inf == 0
        v0 = 0
        for vg in mesh_obj.vertex_groups:
            if vg.name != "RigidArmor":
                try:
                    vg.remove([v0])
                except RuntimeError:
                    pass

        report = run_rom_stress_gate(
            output_dir=None,
            armature_name=arm_obj.name,
            profile_name="tps_heavy_armored",
            enable_twist_drivers=True,
            render_contact_sheet=False,
        )
        self.assertFalse(report["passed"], "Zero-weight vertex (inf==0) MUST fail ROM gate")
        self.assertIn("weight_hygiene", report["failure_categories"])
        self.assertGreaterEqual(report["static_checks"]["hygiene"]["zero_weight_verts"], 1)


if __name__ == "__main__":
    suite = unittest.defaultTestLoader.loadTestsFromModule(sys.modules[__name__])
    runner = unittest.TextTestRunner(verbosity=2)
    result = runner.run(suite)
    sys.exit(0 if result.wasSuccessful() else 1)
