"""Track 2 (Station A4 + Unity adapter) regression tests.

Tier 1 (pure Python, no Blender)::

    python3 -m pytest tools/character_factory/tests/test_rig_unity.py

Tier 2 (headless Blender 5.2.3 LTS; also runs every Tier 1 test that does not need PIL)::

    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup \
        --python tools/character_factory/tests/test_rig_unity.py

Set ``CF_RUN_BLENDER=1`` to make the pytest run launch Tier 2 as a subprocess too.
"""

from __future__ import annotations

import json
import math
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
FACTORY = os.path.dirname(HERE)
TOOLS = os.path.dirname(FACTORY)
if TOOLS not in sys.path:
    sys.path.insert(0, TOOLS)

import numpy as np  # noqa: E402

from character_factory.pipeline_a import rig_builder as rb  # noqa: E402
from character_factory.pipeline_a import weight_engine as we  # noqa: E402
from character_factory.exporters import export_fbx as efbx  # noqa: E402
from character_factory.exporters import export_glb as eglb  # noqa: E402

try:
    import bpy  # noqa: F401
    HAS_BPY = True
except ImportError:
    HAS_BPY = False

try:
    import PIL  # noqa: F401
    HAS_PIL = True
except ImportError:
    HAS_PIL = False

DRIVER_CS = os.path.join(FACTORY, "adapters", "unity", "runtime_package", "Runtime", "PostAnimatorRigDriver.cs")
IMPORTER_CS = os.path.join(FACTORY, "adapters", "unity", "runtime_package", "Editor", "CharacterFactoryImporter.cs")
BLENDER = os.environ.get("BLENDER_BIN", "/Applications/Blender.app/Contents/MacOS/Blender")
UNITY_SCRIPTING = os.environ.get(
    "UNITY_SCRIPTING", "/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/Resources/Scripting")


# =============================================================================================
# Shared synthetic armored humanoid (tubes per body part, plates as separate islands)
# =============================================================================================

def _read(path):
    with open(path, encoding="utf-8", errors="ignore") as f:
        return f.read()


def _basis(d):
    ref = np.array([0.0, 0.0, 1.0]) if abs(d[2]) < 0.9 else np.array([0.0, 1.0, 0.0])
    u = np.cross(d, ref)
    u /= np.linalg.norm(u)
    v = np.cross(d, u)
    return u, v


def make_synthetic_armored_humanoid(layout, H, seg=10):
    """Verts, quad faces, per-vertex metal mask and part labels for a tube-built armored body."""
    verts, faces, metal, part = [], [], [], []

    def head(n):
        return np.asarray(layout[n]["head"], dtype=np.float64)

    def tail(n):
        return np.asarray(layout[n]["tail"], dtype=np.float64)

    def tube(p0, p1, r, label, is_metal):
        p0 = np.asarray(p0, dtype=np.float64)
        p1 = np.asarray(p1, dtype=np.float64)
        axis = p1 - p0
        length = float(np.linalg.norm(axis))
        d = axis / length
        u, v = _basis(d)
        rings = max(3, int(length / (0.03 * H)) + 2)
        base = len(verts)
        for i in range(rings):
            c = p0 + axis * (i / (rings - 1))
            for k in range(seg):
                a = 2.0 * math.pi * k / seg
                verts.append(c + r * (math.cos(a) * u + math.sin(a) * v))
        for i in range(rings - 1):
            for k in range(seg):
                a = base + i * seg + k
                b = base + i * seg + (k + 1) % seg
                faces.append((a, b, b + seg, a + seg))
        metal.extend([is_metal] * (rings * seg))
        part.extend([label] * (rings * seg))

    sp3, neck = head("Spine_03"), head("Neck_01")
    tube(head("Pelvis") - np.array([0, 0, 0.03 * H]), neck, 0.085 * H, "torso", False)
    tube(sp3, sp3 + 0.6 * (neck - sp3), 0.095 * H, "chest_plate", True)
    tube(neck, tail("Head"), 0.05 * H, "head", False)
    tube(head("Head"), tail("Head") + np.array([0, 0, 0.01 * H]), 0.07 * H, "helmet", True)
    for sx in (1.0, -1.0):
        c = np.array([sx * 0.045 * H, sp3[1] + 0.17 * H, 0.0])
        tube(c + np.array([0, 0, 0.62 * H]), c + np.array([0, 0, 0.80 * H]), 0.03 * H, "back_gear", True)
    for s in ("L", "R"):
        sh, el = head(f"UpperArm_{s}"), head(f"LowerArm_{s}")
        tube(sh, el, 0.032 * H, f"upper_arm_{s}", False)
        tube(el, head(f"Hand_{s}"), 0.028 * H, f"forearm_{s}", False)
        tube(head(f"Hand_{s}"), tail(f"Hand_{s}"), 0.02 * H, f"hand_{s}", False)
        lift = np.array([0, 0, 0.02 * H])
        tube(sh - 0.1 * (el - sh) + lift, sh + 0.3 * (el - sh) + lift, 0.05 * H, f"pauldron_{s}", True)
        wr = head(f"Hand_{s}")
        tube(el + 0.3 * (wr - el), el + 0.7 * (wr - el), 0.036 * H, f"bracer_{s}", True)
        tube(head(f"Thigh_{s}"), head(f"Calf_{s}"), 0.05 * H, f"thigh_{s}", False)
        tube(head(f"Calf_{s}"), head(f"Foot_{s}"), 0.04 * H, f"calf_{s}", False)
        tube(head(f"Foot_{s}"), tail(f"Toe_{s}"), 0.025 * H, f"foot_{s}", False)
    verts = np.array(verts)
    faces = np.array(faces, dtype=np.int64)
    edges = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 3]], faces[:, [3, 0]]])
    edges = np.unique(np.sort(edges, axis=1), axis=0)
    return verts, faces, edges, np.array(metal, dtype=bool), np.array(part, dtype=object)


def joints_from_layout(layout):
    return {n: {"head": b["head"], "tail": b["tail"]} for n, b in layout.items()}


def check_armor_result(tc, W, names, part):
    """Shared assertions for Tier 1 (numpy) and Tier 2 (Blender) armored binding."""
    bi = {n: i for i, n in enumerate(names)}
    stats = we.weight_stats(W)
    tc.assertEqual(stats["zero_weight_vertices"], 0)
    tc.assertLessEqual(stats["max_influences"], 4)
    tc.assertLess(stats["max_sum_error"], 1e-5)
    for s in ("L", "R"):
        m = part == f"pauldron_{s}"
        np.testing.assert_allclose(W[m, bi[f"Helper_Pauldron_{s}"]], 1.0, atol=1e-6,
                                   err_msg=f"pauldron_{s} must be 100% rigid on Helper_Pauldron_{s}")
        bracer = part == f"bracer_{s}"
        tc.assertTrue(np.all(W[bracer].max(1) > 1.0 - 1e-6), "bracer plate must be rigid on one bone")
        arm = part == f"upper_arm_{s}"
        tc.assertGreater(W[arm, bi[f"UpperArmTwist_{s}"]].max(), 0.2, "deltoid share must reach UpperArmTwist")
        fore = part == f"forearm_{s}"
        tc.assertGreater(W[fore, bi[f"ForeArmTwist_{s}"]].max(), 0.2, "forearm share must reach ForeArmTwist")
    for label in ("helmet", "head"):
        np.testing.assert_allclose(W[part == label, bi["Helper_Helmet"]], 1.0, atol=1e-6)
    np.testing.assert_allclose(W[part == "back_gear", bi["Spine_03"]], 1.0, atol=1e-6)
    np.testing.assert_allclose(W[part == "chest_plate", bi["Spine_03"]], 1.0, atol=1e-6)
    thighs = [bi[n] for n in names if n.startswith(("Thigh_", "Calf_"))]
    tc.assertEqual(float(W[part == "back_gear"][:, thighs].max()), 0.0, "no thigh-to-back-gear bleed")
    arms = [bi[n] for n in names if n.startswith(("UpperArm", "LowerArm", "ForeArmTwist", "Hand_"))]
    tc.assertEqual(float(W[part == "chest_plate"][:, arms].max()), 0.0, "no arm-to-chest bleed")
    for n in names:
        if n.startswith("Socket_") or n == "Root":
            tc.assertEqual(float(W[:, bi[n]].max()), 0.0, f"non-deform bone {n} carries weight")


# =============================================================================================
# Python mirror of PostAnimatorRigDriver.cs (quaternions as (w, x, y, z))
# =============================================================================================

def q_axis_angle(axis, deg):
    a = np.asarray(axis, dtype=np.float64)
    a = a / np.linalg.norm(a)
    h = math.radians(deg) / 2.0
    return np.array([math.cos(h), *(a * math.sin(h))])


def q_mul(a, b):
    w1, x1, y1, z1 = a
    w2, x2, y2, z2 = b
    return np.array([
        w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2,
        w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2,
        w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2,
        w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2,
    ])


def q_inv(q):
    return np.array([q[0], -q[1], -q[2], -q[3]]) / float(np.dot(q, q))


def q_angle(q):
    q = q if q[0] >= 0 else -q
    return math.degrees(2.0 * math.atan2(np.linalg.norm(q[1:]), q[0]))


def swing_twist(q, axis):
    q = np.asarray(q, dtype=np.float64)
    if q[0] < 0:
        q = -q
    a = np.asarray(axis, dtype=np.float64)
    p = float(np.dot(q[1:], a))
    n2 = p * p + q[0] * q[0]
    if n2 < 1e-12:
        twist = np.array([1.0, 0.0, 0.0, 0.0])
    else:
        inv = 1.0 / math.sqrt(n2)
        twist = np.array([q[0] * inv, *(a * p * inv)])
    return q_mul(q, q_inv(twist)), twist


def twist_angle(q, axis):
    q = np.asarray(q, dtype=np.float64)
    if q[0] < 0:
        q = -q
    p = float(np.dot(q[1:], axis))
    if p * p + q[0] * q[0] < 1e-12:
        return 0.0
    return math.degrees(2.0 * math.atan2(p, q[0]))


def scaled_rotation(q, weight, max_angle):
    q = np.asarray(q, dtype=np.float64)
    if q[0] < 0:
        q = -q
    s = float(np.linalg.norm(q[1:]))
    if s < 1e-7:
        return np.array([1.0, 0.0, 0.0, 0.0])
    angle = math.degrees(2.0 * math.atan2(s, q[0]))
    return q_axis_angle(q[1:] / s, min(angle * weight, max_angle))


def drive_pauldron(upper_rest, upper_now, upper_axis, pauldron_rest, weight=0.45, max_angle=35.0):
    delta = q_mul(q_inv(upper_rest), upper_now)
    swing, _ = swing_twist(delta, upper_axis)
    follow = scaled_rotation(swing, weight, max_angle)
    return q_mul(q_mul(q_mul(upper_rest, follow), q_inv(upper_rest)), pauldron_rest)


# =============================================================================================
# Tier 1: weight normalization
# =============================================================================================

class TestTop4Normalization(unittest.TestCase):
    def setUp(self):
        rng = np.random.default_rng(7)
        self.n, self.b = 600, 12
        W = rng.random((self.n, self.b)) ** 3
        W[rng.random((self.n, self.b)) < 0.35] = 0.0
        W[:40] = 0.0                       # empty vertices (the legacy 10-zero-weight bug)
        W[40:60] = 0.004                   # everything below the prune threshold
        W[60, 3] = np.nan
        W[61, 4] = -0.5
        self.W = W
        self.co = rng.normal(size=(self.n, 3))
        self.heads = rng.normal(size=(self.b, 3))
        self.tails = self.heads + rng.normal(scale=0.3, size=(self.b, 3))
        self.deform = np.ones(self.b, dtype=bool)
        self.deform[[0, 11]] = False       # Root / a socket

    def test_invariants(self):
        out, stats = we.normalize_top_k(self.W, self.co, self.heads, self.tails, self.deform)
        self.assertEqual(stats["zero_weight_vertices"], 0)
        self.assertLessEqual(stats["max_influences"], 4)
        self.assertLess(stats["max_sum_error"], 1e-5)
        self.assertGreaterEqual(stats["auto_assigned_empty"], 40)
        self.assertEqual(float(out[:, ~self.deform].max()), 0.0)
        nz = out[out > 0]
        self.assertGreaterEqual(float(nz.min()), 0.015 * 0.999)
        self.assertTrue(np.all(np.isfinite(out)))
        self.assertTrue(np.all(out >= 0.0))

    def test_top1_always_kept(self):
        W = self.W.copy()
        W[~np.isfinite(W)] = 0
        W = np.maximum(W, 0)
        W[:, ~self.deform] = 0
        rows = np.where(W.sum(1) > 0)[0]
        out, _ = we.normalize_top_k(self.W, self.co, self.heads, self.tails, self.deform)
        before = W[rows].argmax(1)
        self.assertTrue(np.all(out[rows, before] > 0))
        # Below-threshold rows keep at least their top bone.
        self.assertTrue(np.all((out[40:60] > 0).sum(1) >= 1))

    def test_empty_goes_to_nearest_deform_bone(self):
        out, _ = we.normalize_top_k(self.W, self.co, self.heads, self.tails, self.deform)
        d = we.segment_distances(self.co[:40], self.heads, self.tails)
        d[:, ~self.deform] = np.inf
        np.testing.assert_array_equal(out[:40].argmax(1), d.argmin(1))
        np.testing.assert_allclose(out[:40].max(1), 1.0)

    def test_empty_without_geometry_raises(self):
        with self.assertRaises(ValueError):
            we.normalize_top_k(self.W)

    def test_seven_influences_cut_to_four(self):
        W = np.zeros((3, 9))
        W[0, :7] = [0.3, 0.2, 0.15, 0.12, 0.1, 0.08, 0.05]
        W[1, :2] = [0.6, 0.4]
        W[2, 5] = 2.0
        out, stats = we.normalize_top_k(W)
        self.assertEqual(int((out[0] > 0).sum()), 4)
        np.testing.assert_allclose(out[0, :4], np.array([0.3, 0.2, 0.15, 0.12]) / 0.77)
        np.testing.assert_allclose(out[1, :2], [0.6, 0.4])
        np.testing.assert_allclose(out[2, 5], 1.0)
        self.assertLessEqual(stats["max_influences"], 4)

    def test_float32_roundtrip_stays_in_tolerance(self):
        out, _ = we.normalize_top_k(self.W, self.co, self.heads, self.tails, self.deform)
        self.assertLess(float(np.abs(out.astype(np.float32).astype(np.float64).sum(1) - 1).max()), 1e-5)


class TestTopology(unittest.TestCase):
    def test_connected_components(self):
        edges = np.array([[0, 1], [1, 2], [3, 4], [6, 5], [5, 7], [7, 3]])
        lab = we.connected_components(9, edges)
        self.assertEqual(len(set(lab[[0, 1, 2]])), 1)
        self.assertEqual(len(set(lab[[3, 4, 5, 6, 7]])), 1)
        self.assertNotEqual(lab[0], lab[3])
        self.assertEqual(len(set(lab)), 3)  # vertex 8 alone

    def test_long_chain_converges(self):
        n = 5000
        edges = np.stack([np.arange(n - 1), np.arange(1, n)], 1)[::-1]
        self.assertEqual(len(set(we.connected_components(n, edges))), 1)

    def test_laplacian_dirichlet(self):
        edges = np.array([[0, 1], [1, 2], [2, 3], [3, 4]])
        v = np.array([0.0, 0, 0, 0, 1.0])
        fixed = np.array([True, False, False, False, True])
        out = we.laplacian_smooth(v, edges, 500, fixed=fixed)
        np.testing.assert_allclose(out, [0, 0.25, 0.5, 0.75, 1.0], atol=1e-3)


class TestArmorSegmentation(unittest.TestCase):
    def _run(self, height, bounds=None):
        layout = rb.compute_canonical_layout(height_m=height)
        verts, faces, edges, metal, part = make_synthetic_armored_humanoid(layout, height)
        names = list(layout)
        heads = np.array([layout[n]["head"] for n in names])
        tails = np.array([layout[n]["tail"] for n in names])
        anat = np.array([layout[n]["deform"] and not n.startswith("Helper_") and "Twist" not in n for n in names])
        base = we.envelope_weights(verts, heads, tails, anat, scale=height)
        W, rep = we.segment_armor_weights(verts, edges, base, names, joints_from_layout(layout),
                                          metal.astype(float), height_m=height, bounds=bounds)
        return W, rep, names, part

    def test_generic_175(self):
        W, rep, names, part = self._run(1.75)
        check_armor_result(self, W, names, part)
        self.assertGreater(rep["island_vote_vertices"], 0)

    def test_heavy_oni_218_proportional(self):
        bounds = dict(we.DEFAULT_ARMOR_BOUNDS)
        W, rep, names, part = self._run(2.18, bounds)
        check_armor_result(self, W, names, part)
        self.assertAlmostEqual(rep["height_m"], 2.18)

    def test_no_weight_beyond_two_hops_of_dominant_bone(self):
        W, rep, names, part = self._run(1.75)
        layout = rb.compute_canonical_layout()
        hop = we.bone_hop_matrix(names, {n: layout[n]["parent"] for n in names})
        dom = W.argmax(1)
        self.assertFalse(bool(((hop[dom] > 2) & (W > 0)).any()))
        stray = (hop[dom] == 2) & (W > 0) & (W < 0.25 - 1e-9)
        self.assertFalse(bool(stray.any()))

    def test_prune_hop_bleed_keeps_dominant(self):
        hop = we.bone_hop_matrix(["A", "B", "C", "D"], {"B": "A", "C": "B", "D": "C"})
        W = np.array([[0.6, 0.0, 0.0, 0.4], [0.5, 0.3, 0.2, 0.0], [0.7, 0.3, 0.0, 0.0]])
        out, changed = we.prune_hop_bleed(W, hop, 2, 0.25)
        self.assertEqual(changed, 2)
        np.testing.assert_allclose(out[0], [0.6, 0, 0, 0])      # three hops away
        np.testing.assert_allclose(out[1], [0.5, 0.3, 0.0, 0])  # 0.2 on a two-hop bone < 0.25
        np.testing.assert_allclose(out[2], [0.7, 0.3, 0, 0])    # one hop: kept

    def test_unknown_bound_key_rejected(self):
        layout = rb.compute_canonical_layout()
        names = list(layout)
        with self.assertRaises(KeyError):
            we.segment_armor_weights(np.zeros((1, 3)), np.zeros((0, 2)), np.ones((1, len(names))), names,
                                     joints_from_layout(layout), np.zeros(1), bounds={"helmet_bottom_z_m": 1.56})

    def test_heavy_oni_preset_keys_known(self):
        self.assertEqual(set(we.HEAVY_ONI_V2_ARMOR_BOUNDS), set(we.DEFAULT_ARMOR_BOUNDS))


# =============================================================================================
# Tier 1: rig layout
# =============================================================================================

class TestCanonicalLayout(unittest.TestCase):
    def test_names_and_counts(self):
        self.assertEqual(len(rb.canonical_bone_names("none")), 38)
        self.assertEqual(len(rb.canonical_bone_names("mitten_2bone")), 42)
        self.assertEqual(len(rb.canonical_bone_names("full_15bone")), 68)
        with self.assertRaises(ValueError):
            rb.canonical_bone_names("five")

    def test_parenting(self):
        L = rb.compute_canonical_layout(finger_tier="full_15bone")
        expect = {
            "Pelvis": "Root", "Spine_01": "Pelvis", "Spine_02": "Spine_01", "Spine_03": "Spine_02",
            "Neck_01": "Spine_03", "Head": "Neck_01", "Helper_Helmet": "Head", "Socket_Helmet": "Helper_Helmet",
            "Socket_EyeAnchor": "Head", "Socket_Back": "Spine_03", "Socket_Cape": "Spine_03",
        }
        for s in ("L", "R"):
            expect.update({
                f"Clavicle_{s}": "Spine_03", f"Helper_Pauldron_{s}": f"Clavicle_{s}",
                f"Socket_Pauldron_{s}": f"Helper_Pauldron_{s}", f"UpperArm_{s}": f"Clavicle_{s}",
                f"UpperArmTwist_{s}": f"UpperArm_{s}", f"LowerArm_{s}": f"UpperArm_{s}",
                f"ForeArmTwist_{s}": f"LowerArm_{s}", f"Hand_{s}": f"LowerArm_{s}",
                f"Socket_Weapon_{s}": f"Hand_{s}", f"Thigh_{s}": "Pelvis", f"Calf_{s}": f"Thigh_{s}",
                f"Foot_{s}": f"Calf_{s}", f"Toe_{s}": f"Foot_{s}", f"Thumb_01_{s}": f"Hand_{s}",
                f"Index_02_{s}": f"Index_01_{s}", f"Pinky_03_{s}": f"Pinky_02_{s}",
            })
        for child, parent in expect.items():
            self.assertEqual(L[child]["parent"], parent, child)
        children = {}
        for n, b in L.items():
            children.setdefault(b["parent"], []).append(n)
        for s in ("L", "R"):
            self.assertNotIn(f"UpperArmTwist_{s}", children, "twist bones must be leaves (parallel)")
            self.assertNotIn(f"ForeArmTwist_{s}", children)
        deform = {n for n, b in L.items() if b["deform"]}
        self.assertNotIn("Root", deform)
        self.assertFalse(any(n.startswith("Socket_") for n in deform))
        self.assertIn("Helper_Pauldron_L", deform)

    def test_apose_and_prebend(self):
        for H in (1.75, 2.18):
            rep = rb.layout_report(rb.compute_canonical_layout(height_m=H))
            for s in ("L", "R"):
                self.assertAlmostEqual(rep["arm_angle_deg"][s], -42.0, places=6)
                self.assertAlmostEqual(rep["forearm_angle_deg"][s], -42.0, places=6)
                self.assertAlmostEqual(rep["elbow_prebend_deg"][s], 4.0, places=4)
                self.assertAlmostEqual(rep["knee_prebend_deg"][s], 4.0, places=3)
                self.assertTrue(rep["elbow_points_back"][s])
                self.assertTrue(rep["knee_points_forward"][s])

    def test_pose_window_enforced(self):
        with self.assertRaises(ValueError):
            rb.compute_canonical_layout(arm_angle_deg=-35.0)
        with self.assertRaises(ValueError):
            rb.compute_canonical_layout(arm_angle_deg=-68.0)
        with self.assertRaises(ValueError):
            rb.compute_canonical_layout(prebend_deg=8.0)
        rb.compute_canonical_layout(arm_angle_deg=-40.0)
        rb.compute_canonical_layout(arm_angle_deg=-45.0)
        layout_steep = rb.compute_canonical_layout(arm_angle_deg=-68.0, arm_angle_range_deg=(-80.0, -25.0))
        rep = rb.layout_report(layout_steep)
        for s in rb.SIDES:
            self.assertAlmostEqual(rep["arm_angle_deg"][s], -68.0, places=4)

    def test_proportional_scaling(self):
        a = rb.compute_canonical_layout(height_m=1.75)
        b = rb.compute_canonical_layout(height_m=2.18)
        k = 2.18 / 1.75
        for n in a:
            np.testing.assert_allclose(np.array(b[n]["head"]), np.array(a[n]["head"]) * k, atol=1e-9)
        self.assertLess(b["Head"]["tail"][2], 2.18)
        self.assertGreater(b["Head"]["tail"][2], 2.0)

    def test_symmetry(self):
        L = rb.compute_canonical_layout(finger_tier="full_15bone")
        for n, b in L.items():
            if n.endswith("_L"):
                r = L[n[:-2] + "_R"]
                np.testing.assert_allclose(r["head"], (-b["head"][0], b["head"][1], b["head"][2]), atol=1e-12)

    def test_fit_from_vertices(self):
        L = rb.compute_canonical_layout(height_m=2.18, lateral_scale=1.2, body_center_y=0.05)
        verts, *_ = make_synthetic_armored_humanoid(L, 2.18)
        fit = rb.fit_layout_params_from_vertices(verts)
        self.assertAlmostEqual(fit["height_m"], 2.18, delta=0.03)
        self.assertGreater(fit["lateral_scale"], 1.0)
        self.assertAlmostEqual(fit["body_center_y"], 0.05, delta=0.03)

    def test_driver_tables_match_csharp(self):
        t = rb.driver_tables()
        tw = {d["bone"]: d["weight"] for d in t["twist_drivers"]}
        self.assertEqual(tw["ForeArmTwist_L"], 0.60)
        self.assertEqual(tw["UpperArmTwist_R"], -0.55)
        hp = {d["bone"]: d for d in t["helper_drivers"]}
        self.assertEqual(hp["Helper_Pauldron_L"]["weight"], 0.45)
        self.assertEqual(hp["Helper_Pauldron_L"]["max_angle_deg"], 35.0)
        self.assertEqual(hp["Helper_Pauldron_L"]["twist_weight"], 0.0)
        self.assertEqual(hp["Helper_Helmet"]["weight"], 0.40)
        src = _read(DRIVER_CS)
        for pat in (r"ForeArmTwistWeight\s*=\s*0\.60f", r"UpperArmTwistWeight\s*=\s*-0\.55f",
                    r"PauldronSwingWeight\s*=\s*0\.45f", r"PauldronMaxAngle\s*=\s*35f",
                    r"HelmetFollowWeight\s*=\s*0\.40f", r"HelmetMaxAngle\s*=\s*30f",
                    r"\[DefaultExecutionOrder\(160\)\]", r"namespace CharacterFactory\.Unity\b"):
            self.assertRegex(src, pat)
        self.assertAlmostEqual(float(re.search(r"HelmetMaxAngle\s*=\s*(\d+)f", src).group(1)),
                               hp["Helper_Helmet"]["max_angle_deg"])


# =============================================================================================
# Tier 1: swing-twist / pauldron / helmet math (mirror of the C# driver)
# =============================================================================================

class TestDriverMath(unittest.TestCase):
    Y = np.array([0.0, 1.0, 0.0])

    def test_pure_twist(self):
        sw, tw = swing_twist(q_axis_angle(self.Y, 70), self.Y)
        self.assertAlmostEqual(twist_angle(q_axis_angle(self.Y, 70), self.Y), 70.0, places=6)
        self.assertAlmostEqual(q_angle(sw), 0.0, places=5)

    def test_decomposition_recovers_parts(self):
        swing = q_axis_angle([1, 0, 0.3], 40)
        twist = q_axis_angle(self.Y, 50)
        q = q_mul(swing, twist)
        sw, tw = swing_twist(q, self.Y)
        self.assertAlmostEqual(twist_angle(q, self.Y), 50.0, places=6)
        np.testing.assert_allclose(sw if sw[0] >= 0 else -sw, swing, atol=1e-9)
        np.testing.assert_allclose(q_mul(sw, tw), q, atol=1e-12)
        # Swing has no component along the twist axis.
        self.assertAlmostEqual(float(np.dot(sw[1:], self.Y)), 0.0, places=12)

    def test_180_singularity_guard(self):
        q = q_axis_angle([1, 0, 0], 180.0)  # w = 0 and axial part = 0
        self.assertLess(abs(q[0]), 1e-12)
        sw, tw = swing_twist(q, self.Y)
        self.assertTrue(np.all(np.isfinite(sw)) and np.all(np.isfinite(tw)))
        np.testing.assert_allclose(tw, [1, 0, 0, 0])
        self.assertEqual(twist_angle(q, self.Y), 0.0)
        self.assertAlmostEqual(q_angle(sw), 180.0, places=6)
        follow = scaled_rotation(sw, 0.45, 35.0)
        self.assertAlmostEqual(q_angle(follow), 35.0, places=6)
        for deg in (179.9, 179.999, 180.001):
            sw2, tw2 = swing_twist(q_axis_angle([1, 0, 0], deg), self.Y)
            self.assertTrue(np.all(np.isfinite(sw2)) and np.all(np.isfinite(tw2)))

    def test_twist_wraps(self):
        self.assertAlmostEqual(twist_angle(q_axis_angle(self.Y, 190), self.Y), -170.0, places=6)
        self.assertAlmostEqual(twist_angle(q_axis_angle(self.Y, -90), self.Y), -90.0, places=6)

    def test_forearm_and_upperarm_twist(self):
        hand_twist = twist_angle(q_mul(q_axis_angle([0, 0, 1], 25), q_axis_angle(self.Y, 90)), self.Y)
        self.assertAlmostEqual(0.60 * hand_twist, 54.0, places=6)
        upper = 80.0
        counter = -0.55 * upper
        self.assertAlmostEqual(counter, -44.0)
        self.assertAlmostEqual(upper + counter, 36.0)

    def test_pauldron_swing_only_and_clamp(self):
        rest = q_axis_angle([0, 0, 1], -42)  # upper arm rest local rotation (A-Pose)
        axis = self.Y
        # Twist only -> pauldron stays at rest.
        p = drive_pauldron(rest, q_mul(rest, q_axis_angle(axis, 80)), axis, rest)
        self.assertAlmostEqual(q_angle(q_mul(q_inv(rest), p)), 0.0, places=6)
        # 40 degree swing -> 18 degrees.
        p = drive_pauldron(rest, q_mul(rest, q_axis_angle([1, 0, 0], 40)), axis, rest)
        self.assertAlmostEqual(q_angle(q_mul(q_inv(rest), p)), 18.0, places=5)
        # 160 degree overhead reach with twist -> clamped to 35, still no twist.
        now = q_mul(rest, q_mul(q_axis_angle([0, 0, 1], 160), q_axis_angle(axis, 30)))
        p = drive_pauldron(rest, now, axis, rest)
        rel = q_mul(q_inv(rest), p)
        self.assertAlmostEqual(q_angle(rel), 35.0, places=5)
        self.assertAlmostEqual(twist_angle(rel, axis), 0.0, places=5)

    def test_helmet_follow(self):
        rel = q_axis_angle([0, 0, 1], 55)
        self.assertAlmostEqual(q_angle(scaled_rotation(rel, 0.40, 30.0)), 22.0, places=6)
        self.assertAlmostEqual(q_angle(scaled_rotation(q_axis_angle([0, 0, 1], 90), 0.40, 30.0)), 30.0, places=6)
        # Helmet local = inv(rel) * follow * rest: world turn = 40% of head (relative to Spine_03).
        follow = scaled_rotation(rel, 0.40, 30.0)
        local = q_mul(q_inv(rel), follow)
        world_rel = q_mul(rel, local)
        self.assertAlmostEqual(q_angle(world_rel), 22.0, places=6)


# =============================================================================================
# Tier 1: Unity texture packing
# =============================================================================================

@unittest.skipUnless(HAS_PIL, "PIL not available")
class TestUnityPacking(unittest.TestCase):
    def setUp(self):
        from PIL import Image
        self.tmp = tempfile.mkdtemp(prefix="cf_pack_")
        h, w = 8, 16
        yy, xx = np.mgrid[0:h, 0:w]
        self.m = (xx * 16).astype(np.uint8)
        self.r = (yy * 30 + 10).astype(np.uint8)
        self.ao = np.full((h, w), 200, np.uint8)
        Image.fromarray(np.dstack([np.full((h, w), 128, np.uint8)] * 3)).save(os.path.join(self.tmp, "Hero_Albedo.png"))
        nrm = np.dstack([np.full((h, w), 128, np.uint8), np.full((h, w), 128, np.uint8), np.full((h, w), 255, np.uint8)])
        Image.fromarray(nrm).save(os.path.join(self.tmp, "Hero_Normal.png"))
        # Metallic stored as RGB (data in every channel), roughness as 16-bit at half size.
        Image.fromarray(np.dstack([self.m] * 3)).save(os.path.join(self.tmp, "Hero_Metallic.png"))
        Image.fromarray((self.r.astype(np.uint16) * 257)).save(os.path.join(self.tmp, "Hero_Roughness.png"))
        Image.fromarray(self.ao).save(os.path.join(self.tmp, "Hero_AO.png"))

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def test_metallic_gloss_channels(self):
        from character_factory.adapters.unity import pack_textures as pt
        rgba = pt.pack_metallic_gloss(self.m / 255.0, self.r / 255.0)
        np.testing.assert_array_equal(rgba[..., 0], self.m)
        np.testing.assert_array_equal(rgba[..., 1], self.m)
        np.testing.assert_array_equal(rgba[..., 2], self.m)
        np.testing.assert_array_equal(rgba[..., 3], 255 - self.r)

    def test_hdrp_mask_channels(self):
        from character_factory.adapters.unity import pack_textures as pt
        rgba = pt.pack_hdrp_mask_map(self.m / 255.0, self.r / 255.0, self.ao / 255.0)
        np.testing.assert_array_equal(rgba[..., 0], self.m)
        np.testing.assert_array_equal(rgba[..., 1], self.ao)
        np.testing.assert_array_equal(rgba[..., 2], 0)
        np.testing.assert_array_equal(rgba[..., 3], 255 - self.r)
        no_ao = pt.pack_hdrp_mask_map(self.m / 255.0, self.r / 255.0)
        np.testing.assert_array_equal(no_ao[..., 1], 255)

    def test_pack_files_builtin_urp_hdrp(self):
        from PIL import Image
        from character_factory.adapters.unity import pack_textures as pt
        for pipe in ("builtin", "urp"):
            out_dir = os.path.join(self.tmp, pipe)
            res = pt.pack_unity_textures(self.tmp, out_dir, pipe, prefix="Hero")
            self.assertEqual(res["metallic_gloss"], "Hero_MetallicGlossMap.png")
            for key in ("albedo", "normal", "ao"):
                self.assertTrue(os.path.exists(os.path.join(out_dir, res[key])), key)
            with Image.open(os.path.join(out_dir, res["metallic_gloss"])) as im:
                self.assertEqual(im.mode, "RGBA")
                a = np.asarray(im)
            np.testing.assert_array_equal(a[..., 0], self.m)
            np.testing.assert_array_equal(a[..., 3], 255 - self.r)
        out_dir = os.path.join(self.tmp, "hdrp")
        res = pt.pack_unity_textures(self.tmp, out_dir, "hdrp", prefix="Hero")
        with Image.open(os.path.join(out_dir, res["mask_map"])) as im:
            a = np.asarray(im)
        np.testing.assert_array_equal(a[..., 0], self.m)
        np.testing.assert_array_equal(a[..., 1], self.ao)
        np.testing.assert_array_equal(a[..., 2], 0)
        np.testing.assert_array_equal(a[..., 3], 255 - self.r)

    def test_mismatched_sizes_resized(self):
        from PIL import Image
        from character_factory.adapters.unity import pack_textures as pt
        Image.fromarray(np.full((4, 8), 51, np.uint8)).save(os.path.join(self.tmp, "Hero_Roughness.png"))
        res = pt.pack_unity_textures(self.tmp, os.path.join(self.tmp, "o"), "builtin", prefix="Hero")
        with Image.open(os.path.join(self.tmp, "o", res["metallic_gloss"])) as im:
            self.assertEqual(im.size, (16, 8))
            self.assertEqual(int(np.asarray(im)[0, 0, 3]), 204)

    def test_bad_pipeline(self):
        from character_factory.adapters.unity import pack_textures as pt
        with self.assertRaises(ValueError):
            pt.pack_unity_textures(self.tmp, self.tmp, "unreal")


# =============================================================================================
# Tier 1: exporter settings and container readers
# =============================================================================================

class TestExporterContracts(unittest.TestCase):
    def test_fbx_settings(self):
        s = efbx.FBX_EXPORT_SETTINGS
        self.assertEqual(s["axis_forward"], "-Z")
        self.assertEqual(s["axis_up"], "Y")
        self.assertEqual(s["apply_scale_options"], "FBX_SCALE_ALL")
        self.assertIs(s["add_leaf_bones"], False)
        self.assertIs(s["bake_space_transform"], True)
        self.assertIs(s["use_armature_deform_only"], False)  # sockets must reach the engine

    def test_fbx_header_reader(self):
        with tempfile.NamedTemporaryFile(suffix=".fbx", delete=False) as f:
            f.write(efbx.FBX_BINARY_MAGIC + b"\x1a\x00" + struct.pack("<I", 7400) + b"\x00" * 16)
            path = f.name
        try:
            self.assertEqual(efbx.read_fbx_header(path), {"binary": True, "version": 7400})
        finally:
            os.unlink(path)

    def test_glb_reader(self):
        doc = {"asset": {"version": "2.0"}, "nodes": [{"name": "Root"}, {"name": "Pelvis"}], "skins": [{"joints": [0, 1]}]}
        js = json.dumps(doc).encode()
        js += b" " * ((4 - len(js) % 4) % 4)
        binc = b"\x00" * 8
        total = 12 + 8 + len(js) + 8 + len(binc)
        data = b"glTF" + struct.pack("<II", 2, total) + struct.pack("<II", len(js), 0x4E4F534A) + js + \
            struct.pack("<II", len(binc), 0x004E4942) + binc
        with tempfile.NamedTemporaryFile(suffix=".glb", delete=False) as f:
            f.write(data)
            path = f.name
        try:
            r = eglb.read_glb(path)
            self.assertEqual(r["version"], 2)
            self.assertEqual(eglb.joint_names(r["json"]), ["Root", "Pelvis"])
            self.assertEqual(r["bin_bytes"], 8)
        finally:
            os.unlink(path)


# =============================================================================================
# Tier 1: hygiene and C# sanity
# =============================================================================================

class TestHygiene(unittest.TestCase):
    def test_no_project_or_opencv_references(self):
        project = "Hide" + "NSeek"
        cv = re.compile(r"\b" + "cv" + r"2\b")
        offenders = []
        for root, _, files in os.walk(FACTORY):
            if "__pycache__" in root:
                continue
            for fn in files:
                if not fn.endswith((".py", ".cs", ".json", ".yaml", ".yml", ".toml", ".md")):
                    continue
                p = os.path.join(root, fn)
                text = _read(p)
                if project in text or cv.search(text):
                    offenders.append(os.path.relpath(p, FACTORY))
        self.assertEqual(offenders, [])

    def test_csharp_api_sanity(self):
        for path in (DRIVER_CS, IMPORTER_CS):
            src = _read(path)
            self.assertNotIn("FindObjectOfType", src)        # deprecated in Unity 6
            self.assertNotIn("FindObjectsOfType", src)
            self.assertNotIn("using " + "Hide" + "NSeek", src)
        imp = _read(IMPORTER_CS)
        self.assertIn("namespace CharacterFactory.Unity.Editor", imp)
        for canon, human in (("Spine_01", "Spine"), ("Spine_02", "Chest"), ("Spine_03", "UpperChest"),
                             ("Pelvis", "Hips")):
            self.assertRegex(imp, r'\{\s*"%s",\s*"%s"\s*\}' % (canon, human))
        for frag in ('"Clavicle_" + side] = s + "Shoulder"', '"Toe_" + side] = s + "Toes"',
                     "ModelImporterSkinWeights.Standard", "optimizeGameObjects = false", "CalibrateTPose"):
            self.assertIn(frag, imp)

    @unittest.skipUnless(os.path.exists(os.path.join(UNITY_SCRIPTING, "DotNetSdkRoslyn", "csc.dll")),
                         "Unity 6000.3 Roslyn not installed")
    def test_csharp_compiles_against_unity_6000_3(self):
        dotnet = os.path.join(UNITY_SCRIPTING, "NetCoreRuntime", "dotnet")
        csc = os.path.join(UNITY_SCRIPTING, "DotNetSdkRoslyn", "csc.dll")
        managed = os.path.join(UNITY_SCRIPTING, "Managed", "UnityEngine")
        netstd = os.path.join(UNITY_SCRIPTING, "NetStandard", "ref", "2.1.0", "netstandard.dll")
        refs = [os.path.join(managed, f) for f in sorted(os.listdir(managed)) if f.endswith(".dll")]
        out = tempfile.mkdtemp(prefix="cf_csc_")
        try:
            runtime_dll = os.path.join(out, "CharacterFactory.Unity.dll")
            base = [dotnet, csc, "-nologo", "-noconfig", "-nostdlib+", "-target:library", "-langversion:9.0",
                    "-warnaserror+", "-nowarn:1701,1702", f"-r:{netstd}"] + [f"-r:{r}" for r in refs]
            r1 = subprocess.run(base + [f"-out:{runtime_dll}", DRIVER_CS], capture_output=True, text=True, timeout=180)
            self.assertEqual(r1.returncode, 0, r1.stdout + r1.stderr)
            r2 = subprocess.run(base + [f"-r:{runtime_dll}", f"-out:{os.path.join(out, 'CharacterFactory.Unity.Editor.dll')}",
                                        IMPORTER_CS], capture_output=True, text=True, timeout=180)
            self.assertEqual(r2.returncode, 0, r2.stdout + r2.stderr)
        finally:
            shutil.rmtree(out, ignore_errors=True)


@unittest.skipUnless(os.environ.get("CF_RUN_BLENDER") == "1" and not HAS_BPY and os.path.exists(BLENDER),
                     "set CF_RUN_BLENDER=1 to run Tier 2 from pytest")
class TestTier2Subprocess(unittest.TestCase):
    def test_blender_tier2(self):
        r = subprocess.run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "--python", os.path.abspath(__file__)],
                           capture_output=True, text=True, timeout=900)
        self.assertEqual(r.returncode, 0, r.stdout[-4000:] + r.stderr[-4000:])


# =============================================================================================
# Tier 2: headless Blender
# =============================================================================================

def _reset_scene():
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)


def _make_mesh(name, verts, faces):
    import bpy
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], [tuple(int(i) for i in f) for f in faces])
    me.update()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


@unittest.skipUnless(HAS_BPY, "needs Blender (bpy)")
class TestTier2Blender(unittest.TestCase):
    OUT = None

    @classmethod
    def setUpClass(cls):
        cls.OUT = tempfile.mkdtemp(prefix="cf_rig_unity_t2_")

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.OUT, ignore_errors=True)

    def _rig(self, tier, H=1.75, **kw):
        _reset_scene()
        arm = rb.build_canonical_rig("CF_Rig", finger_tier=tier, height_m=H, **kw)
        return arm

    def test_build_rig_none(self):
        arm = self._rig("none", 2.18)
        rep = rb.validate_rig(arm)
        self.assertTrue(rep["passed"], rep["errors"])
        self.assertEqual(rep["bone_count"], 38)
        for s in ("L", "R"):
            self.assertAlmostEqual(rep["arm_angle_deg"][s], -42.0, places=3)
            b = arm.data.bones
            self.assertEqual(b[f"UpperArmTwist_{s}"].parent.name, f"UpperArm_{s}")
            self.assertEqual(b[f"ForeArmTwist_{s}"].parent.name, f"LowerArm_{s}")
            self.assertEqual(b[f"LowerArm_{s}"].parent.name, f"UpperArm_{s}")
            self.assertEqual(b[f"Hand_{s}"].parent.name, f"LowerArm_{s}")
            self.assertEqual(len(b[f"UpperArmTwist_{s}"].children), 0)
        self.assertEqual(tuple(arm.scale), (1.0, 1.0, 1.0))
        self.assertEqual(tuple(arm.rotation_euler), (0.0, 0.0, 0.0))
        self.assertFalse(arm.data.bones["Root"].use_deform)
        self.assertFalse(arm.data.bones["Socket_Weapon_L"].use_deform)
        # Bone roll: elbow hinge is +X, so +Z of the arm bones faces forward (-Y).
        m = arm.data.bones["LowerArm_L"].matrix_local
        self.assertLess(m[1][2], -0.9)

    def test_build_rig_full_fingers(self):
        arm = self._rig("full_15bone")
        rep = rb.validate_rig(arm)
        self.assertTrue(rep["passed"], rep["errors"])
        self.assertEqual(rep["bone_count"], 68)
        self.assertEqual(arm.data.bones["Middle_03_R"].parent.name, "Middle_02_R")

    def test_validate_catches_inline_twist(self):
        import bpy
        arm = self._rig("none")
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="EDIT")
        eb = arm.data.edit_bones
        eb["LowerArm_L"].parent = eb["UpperArmTwist_L"]
        bpy.ops.object.mode_set(mode="OBJECT")
        rep = rb.validate_rig(arm)
        self.assertFalse(rep["passed"])
        self.assertTrue(any("LowerArm_L" in e for e in rep["errors"]))

    def _armored(self, H, tier="none"):
        layout = rb.compute_canonical_layout(height_m=H, finger_tier=tier)
        _reset_scene()
        verts, faces, edges, metal, part = make_synthetic_armored_humanoid(layout, H)
        mesh = _make_mesh("CF_Body", verts, faces)
        arm = rb.build_canonical_rig("CF_Rig", layout=layout, finger_tier=tier)
        return arm, mesh, metal, part

    def test_bind_armored_and_export(self):
        H = 2.18
        arm, mesh, metal, part = self._armored(H)
        rep = we.bind_armored(mesh, arm, bounds=None, metallic=metal.astype(float), height_m=H)
        names = [b.name for b in arm.data.bones]
        W = we.read_weights(mesh, names)
        check_armor_result(self, W, names, part)
        self.assertEqual(rep["stored_zero_weight_vertices"], 0)
        self.assertLessEqual(rep["stored_max_influences"], 4)
        self.assertLess(rep["stored_max_sum_error"], 1e-5)
        self.assertEqual(rep["non_deform_weighted"], [])
        print(f"[tier2] armored bind: base={rep['base_method']} regions={rep['regions']} "
              f"zero={rep['stored_zero_weight_vertices']} max_inf={rep['stored_max_influences']} "
              f"max_sum_err={rep['stored_max_sum_error']:.2e}")

        fbx = efbx.export_fbx(os.path.join(self.OUT, "CF_Armored.fbx"), [arm, mesh])
        self.assertTrue(fbx["binary"])
        self.assertEqual(fbx["version"], 7400)
        glb = eglb.export_glb(os.path.join(self.OUT, "CF_Armored.glb"), [arm, mesh])
        self.assertEqual(glb["version"], 2)
        self.assertEqual(glb["skins"], 1)
        for j in ("Pelvis", "UpperArmTwist_L", "ForeArmTwist_R", "Helper_Pauldron_L", "Helper_Helmet", "Spine_03"):
            self.assertIn(j, glb["joints"])
        doc = eglb.read_glb(glb["path"])["json"]
        for m in doc["meshes"]:
            for prim in m["primitives"]:
                self.assertIn("JOINTS_0", prim["attributes"])
                self.assertNotIn("JOINTS_1", prim["attributes"], "more than 4 influences exported")
        print(f"[tier2] FBX {fbx['version']} binary {fbx['bytes']} B; GLB v{glb['version']} "
              f"{glb['bytes']} B, {len(glb['joints'])} joints")

        # Round trip: re-import the FBX and check names + weight hygiene as an engine would see them.
        import bpy
        _reset_scene()
        bpy.ops.import_scene.fbx(filepath=fbx["path"])
        arm2 = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
        mesh2 = next(o for o in bpy.context.scene.objects if o.type == "MESH")
        bone_names = {b.name for b in arm2.data.bones}
        for n in rb.canonical_bone_names("none"):
            self.assertIn(n, bone_names)
        self.assertNotIn("Hand_L_end", bone_names)  # add_leaf_bones=False
        W2 = we.read_weights(mesh2, [b.name for b in arm2.data.bones])
        s2 = we.weight_stats(W2)
        self.assertEqual(s2["zero_weight_vertices"], 0)
        self.assertLessEqual(s2["max_influences"], 4)
        self.assertLess(s2["max_sum_error"], 1e-4)

    def test_bind_armored_generic_full_fingers(self):
        arm, mesh, metal, part = self._armored(1.75, "full_15bone")
        rep = we.bind_armored(mesh, arm, metallic=metal.astype(float))
        names = [b.name for b in arm.data.bones]
        check_armor_result(self, we.read_weights(mesh, names), names, part)
        self.assertEqual(rep["stored_zero_weight_vertices"], 0)
        out = efbx.export_fbx(os.path.join(self.OUT, "CF_Generic.fbx"), [arm, mesh])
        self.assertEqual(out["version"], 7400)
        self.assertGreater(eglb.export_glb(os.path.join(self.OUT, "CF_Generic.glb"), [arm, mesh])["bytes"], 0)

    def test_organic_template_transfer(self):
        H = 1.75
        layout = rb.compute_canonical_layout(height_m=H)
        _reset_scene()
        verts, faces, edges, metal, part = make_synthetic_armored_humanoid(layout, H)
        cloth = ~metal
        keep = np.where(cloth)[0]
        remap = -np.ones(len(verts), dtype=np.int64)
        remap[keep] = np.arange(len(keep))
        fmask = cloth[faces].all(1)
        tfaces = remap[faces[fmask]]
        template = _make_mesh("CF_Template", verts[keep], tfaces)
        target = _make_mesh("CF_Target", verts[keep] * 1.01, tfaces)
        arm = rb.build_canonical_rig("CF_Rig", layout=layout)
        names = [b.name for b in arm.data.bones]
        heads = np.array([layout[n]["head"] for n in names])
        tails = np.array([layout[n]["tail"] for n in names])
        deform = np.array([layout[n]["deform"] for n in names])
        Wt, _ = we.normalize_top_k(we.envelope_weights(verts[keep], heads, tails, deform, scale=H), deform_mask=deform)
        we.write_weights(template, Wt, names)
        rep = we.transfer_template_weights(target, template, arm)
        self.assertEqual(rep["stored_zero_weight_vertices"], 0)
        self.assertLessEqual(rep["stored_max_influences"], 4)
        self.assertLess(rep["stored_max_sum_error"], 1e-5)
        Wg = we.read_weights(target, names)
        agree = float((Wg.argmax(1) == Wt.argmax(1)).mean())
        self.assertGreater(agree, 0.9)

    def test_conform_to_canonical_apose(self):
        import bpy
        H = 1.75
        layout = rb.compute_canonical_layout(height_m=H, arm_angle_deg=-40.0)
        _reset_scene()
        verts, faces, edges, metal, part = make_synthetic_armored_humanoid(layout, H)
        mesh = _make_mesh("CF_Body", verts, faces)
        arm = rb.build_canonical_rig("CF_Rig", layout=layout)
        we.bind_armored(mesh, arm, metallic=metal.astype(float))
        hand_before = np.array(arm.data.bones["Hand_L"].head_local)
        res = rb.conform_to_canonical_apose(arm, [mesh], target_deg=-42.0)
        self.assertAlmostEqual(res["before_L"], -40.0, places=3)
        self.assertAlmostEqual(res["after_L"], -42.0, places=3)
        self.assertAlmostEqual(res["after_R"], -42.0, places=3)
        v = rb.validate_rig(arm)
        self.assertTrue(v["passed"], v["errors"])
        self.assertLess(arm.data.bones["Hand_L"].head_local.z, hand_before[2])
        # Mesh followed: hand tube vertices moved down with the hand.
        co, _ = we.mesh_arrays(mesh)
        self.assertLess(float(co[part == "hand_L"][:, 2].mean()), float(verts[part == "hand_L"][:, 2].mean()))
        s = we.verify_mesh_weights(mesh, arm)
        self.assertEqual(s["stored_zero_weight_vertices"], 0)
        bpy.context.view_layer.update()


def _run_main():
    argv = [sys.argv[0]]
    if "--" in sys.argv:
        argv += sys.argv[sys.argv.index("--") + 1:]
    result = unittest.main(module=__name__, argv=argv, exit=False, verbosity=2).result
    ok = result.wasSuccessful()
    print(f"[test_rig_unity] {'OK' if ok else 'FAILED'}: ran={result.testsRun} "
          f"failures={len(result.failures)} errors={len(result.errors)} skipped={len(result.skipped)}")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    _run_main()
