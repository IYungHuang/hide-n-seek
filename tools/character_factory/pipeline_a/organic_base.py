"""Track A3-Organic: Procedural pure-quad Canonical Base Body + Shrinkwrap adapter.

Generates a clean, watertight, pure-quad humanoid mesh aligned to a Canonical Humanoid v1
armature with dense concentric joint loops, non-overlapping UVs, and pre-authored
anti-collapse Top-4 weights (including UpperArmTwist / ForeArmTwist smoothstep ramps).
"""

from __future__ import annotations

import math
from typing import Dict, List, Optional, Sequence, Tuple

import numpy as np

from . import weight_engine


def _smoothstep(t: float) -> float:
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def _ortho_basis(axis: np.ndarray) -> Tuple[np.ndarray, np.ndarray]:
    a = axis / max(float(np.linalg.norm(axis)), 1e-12)
    ref = np.array([0.0, -1.0, 0.0]) if abs(a[1]) < 0.9 else np.array([1.0, 0.0, 0.0])
    u = np.cross(ref, a)
    u /= max(float(np.linalg.norm(u)), 1e-12)
    v = np.cross(a, u)
    v /= max(float(np.linalg.norm(v)), 1e-12)
    return u, v


def _add_watertight_tube(
    verts: List[Tuple[float, float, float]],
    faces: List[Tuple[int, int, int, int]],
    uvs: List[Tuple[float, float]],
    weights_list: List[Dict[str, float]],
    rings: Sequence[Tuple[np.ndarray, np.ndarray, float, float, Dict[str, float]]],
    n_seg: int = 12,
    uv_rect: Tuple[float, float, float, float] = (0.0, 0.0, 1.0, 1.0),
) -> None:
    """Append a watertight pure-quad tube (requires even ``n_seg`` for quad end caps)."""
    if n_seg < 4 or n_seg % 2 != 0:
        raise ValueError("n_seg must be even >= 4 for pure-quad caps")

    u0, v0, u1, v1 = uv_rect
    ring_indices: List[List[int]] = []
    n_rings = len(rings)

    for r_i, (center, axis, rx, ry, wdict) in enumerate(rings):
        u_dir, v_dir = _ortho_basis(axis)
        row: List[int] = []
        v_coord = v0 + (v1 - v0) * (r_i / max(n_rings - 1, 1))
        for s_i in range(n_seg):
            ang = 2.0 * math.pi * s_i / n_seg
            p = center + u_dir * (rx * math.cos(ang)) + v_dir * (ry * math.sin(ang))
            idx = len(verts)
            verts.append((float(p[0]), float(p[1]), float(p[2])))
            uvs.append((u0 + (u1 - u0) * (s_i / n_seg), v_coord))
            weights_list.append(dict(wdict))
            row.append(idx)
        ring_indices.append(row)

    for r_i in range(n_rings - 1):
        a = ring_indices[r_i]
        b = ring_indices[r_i + 1]
        for s_i in range(n_seg):
            s_next = (s_i + 1) % n_seg
            faces.append((a[s_i], a[s_next], b[s_next], b[s_i]))

    # Pure-quad end caps by fan-pairing opposite vertices into quads (works for any even n_seg >= 4).
    def _cap_ring(ring: List[int], center_pt: np.ndarray, wdict: Dict[str, float], flip: bool) -> None:
        c_idx = len(verts)
        verts.append((float(center_pt[0]), float(center_pt[1]), float(center_pt[2])))
        uvs.append(((u0 + u1) * 0.5, (v0 + v1) * 0.5))
        weights_list.append(dict(wdict))
        for k in range(0, n_seg, 2):
            i0 = ring[k]
            i1 = ring[(k + 1) % n_seg]
            i2 = ring[(k + 2) % n_seg]
            if flip:
                faces.append((c_idx, i2, i1, i0))
            else:
                faces.append((c_idx, i0, i1, i2))

    _cap_ring(ring_indices[0], rings[0][0], rings[0][4], flip=True)
    _cap_ring(ring_indices[-1], rings[-1][0], rings[-1][4], flip=False)


def _limb_rings(
    joints: Dict[str, Dict[str, Tuple[float, float, float]]],
    bone_chain: Sequence[Tuple[str, float, float]],
    twist_map: Dict[str, Tuple[str, float, bool]],
    root_blend_bone: Optional[str] = None,
    n_sub: int = 5,
) -> List[Tuple[np.ndarray, np.ndarray, float, float, Dict[str, float]]]:
    rings: List[Tuple[np.ndarray, np.ndarray, float, float, Dict[str, float]]] = []
    for b_idx, (bname, r_start, r_end) in enumerate(bone_chain):
        h = np.array(joints[bname]["head"], dtype=np.float64)
        t = np.array(joints[bname]["tail"], dtype=np.float64)
        axis = t - h
        steps = n_sub
        for s_i in range(steps + (1 if b_idx == len(bone_chain) - 1 else 0)):
            u = s_i / float(steps)
            pos = h + axis * u
            rad = r_start + (r_end - r_start) * u

            w: Dict[str, float] = {}
            if b_idx == 0 and root_blend_bone is not None and u < 0.25:
                blend = 0.35 * (1.0 - u / 0.25)
                w[root_blend_bone] = blend
                w[bname] = 1.0 - blend
            elif b_idx > 0 and u < 0.25:
                prev_bone = bone_chain[b_idx - 1][0]
                prev_share = 0.45 * (1.0 - u / 0.25)
                w[prev_bone] = prev_share
                w[bname] = 1.0 - prev_share
            elif b_idx < len(bone_chain) - 1 and u > 0.75:
                next_bone = bone_chain[b_idx + 1][0]
                next_share = 0.45 * ((u - 0.75) / 0.25)
                w[next_bone] = next_share
                w[bname] = 1.0 - next_share
            else:
                w[bname] = 1.0

            if bname in twist_map and bname in w:
                tw_bone, tw_share, rising = twist_map[bname]
                s = u if rising else (1.0 - u)
                frac = tw_share * _smoothstep(s)
                moved = w[bname] * frac
                w[bname] -= moved
                w[tw_bone] = w.get(tw_bone, 0.0) + moved

            rings.append((pos, axis, rad, rad, w))
    return rings


def build_canonical_base_body(
    arm_obj,
    name: str = "Canonical_BaseBody",
    height_m: Optional[float] = None,
    n_seg: int = 12,
):
    """Build a watertight, pure-quad Canonical Base Body bound to ``arm_obj`` with Top-4 weights."""
    import bpy
    import bmesh

    joints = weight_engine.rig_joints(arm_obj)
    H = float(height_m) if height_m is not None else float(joints["Head"]["tail"][2] - joints["Root"]["head"][2])
    H = max(H, 0.5)

    verts: List[Tuple[float, float, float]] = []
    faces: List[Tuple[int, int, int, int]] = []
    uvs: List[Tuple[float, float]] = []
    weights_list: List[Dict[str, float]] = []

    # 1. Torso + Neck + Head (Pelvis -> Spine_01 -> Spine_02 -> Spine_03 -> Neck_01 -> Head)
    pelvis_h = np.array(joints["Pelvis"]["head"], dtype=np.float64)
    head_t = np.array(joints["Head"]["tail"], dtype=np.float64)
    torso_rings: List[Tuple[np.ndarray, np.ndarray, float, float, Dict[str, float]]] = []
    torso_chain = [
        ("Pelvis", 0.13 * H, 0.105 * H, 0.125 * H, 0.095 * H),
        ("Spine_01", 0.12 * H, 0.095 * H, 0.12 * H, 0.092 * H),
        ("Spine_02", 0.125 * H, 0.095 * H, 0.145 * H, 0.105 * H),
        ("Spine_03", 0.15 * H, 0.105 * H, 0.125 * H, 0.095 * H),
        ("Neck_01", 0.055 * H, 0.055 * H, 0.052 * H, 0.052 * H),
        ("Head", 0.068 * H, 0.075 * H, 0.052 * H, 0.060 * H),
    ]
    # Add groin cap slightly below Pelvis head so legs seat inside Pelvis cleanly.
    up_axis = np.array([0.0, 0.0, 1.0])
    torso_rings.append((pelvis_h - up_axis * (0.045 * H), up_axis, 0.08 * H, 0.07 * H, {"Pelvis": 1.0}))
    for b_idx, (bn, rx0, ry0, rx1, ry1) in enumerate(torso_chain):
        h = np.array(joints[bn]["head"], dtype=np.float64)
        t = np.array(joints[bn]["tail"], dtype=np.float64)
        axis = t - h
        steps = 4
        for s_i in range(steps + (1 if b_idx == len(torso_chain) - 1 else 0)):
            u = s_i / float(steps)
            pos = h + axis * u
            rx = rx0 + (rx1 - rx0) * u
            ry = ry0 + (ry1 - ry0) * u
            w: Dict[str, float] = {}
            if b_idx > 0 and u < 0.30:
                prev_b = torso_chain[b_idx - 1][0]
                ps = 0.45 * (1.0 - u / 0.30)
                w[prev_b] = ps
                w[bn] = 1.0 - ps
            elif b_idx < len(torso_chain) - 1 and u > 0.70:
                next_b = torso_chain[b_idx + 1][0]
                ns = 0.45 * ((u - 0.70) / 0.30)
                w[next_b] = ns
                w[bn] = 1.0 - ns
            else:
                w[bn] = 1.0
            torso_rings.append((pos, axis, rx, ry, w))

    _add_watertight_tube(verts, faces, uvs, weights_list, torso_rings, n_seg=16, uv_rect=(0.02, 0.05, 0.48, 0.95))

    # 2. Arms (UpperArm -> LowerArm -> Hand) with twist smoothstep ramps
    for s_idx, side in enumerate(("L", "R")):
        twist_map = {
            f"UpperArm_{side}": (f"UpperArmTwist_{side}", 0.85, False),
            f"LowerArm_{side}": (f"ForeArmTwist_{side}", 1.00, True),
        }
        arm_rings = _limb_rings(
            joints,
            [
                (f"UpperArm_{side}", 0.058 * H, 0.046 * H),
                (f"LowerArm_{side}", 0.045 * H, 0.036 * H),
                (f"Hand_{side}", 0.038 * H, 0.026 * H),
            ],
            twist_map=twist_map,
            root_blend_bone=f"Clavicle_{side}",
            n_sub=6,
        )
        u_start = 0.52 if s_idx == 0 else 0.76
        _add_watertight_tube(
            verts, faces, uvs, weights_list, arm_rings, n_seg=n_seg, uv_rect=(u_start, 0.52, u_start + 0.22, 0.95)
        )

    # 3. Legs (Thigh -> Calf -> Foot)
    for s_idx, side in enumerate(("L", "R")):
        leg_rings = _limb_rings(
            joints,
            [
                (f"Thigh_{side}", 0.078 * H, 0.058 * H),
                (f"Calf_{side}", 0.056 * H, 0.042 * H),
                (f"Foot_{side}", 0.045 * H, 0.038 * H),
            ],
            twist_map={},
            root_blend_bone="Pelvis",
            n_sub=6,
        )
        u_start = 0.52 if s_idx == 0 else 0.76
        _add_watertight_tube(
            verts, faces, uvs, weights_list, leg_rings, n_seg=n_seg, uv_rect=(u_start, 0.05, u_start + 0.22, 0.48)
        )

    mesh_data = bpy.data.meshes.new(name)
    mesh_data.from_pydata(verts, [], faces)
    mesh_data.update()

    # Write clean UV layer
    uv_layer = mesh_data.uv_layers.new(name="UVMap")
    for poly in mesh_data.polygons:
        for li in poly.loop_indices:
            vi = mesh_data.loops[li].vertex_index
            uv_layer.data[li].uv = uvs[vi]

    # Validate pure-quad & watertight via bmesh
    bm = bmesh.new()
    bm.from_mesh(mesh_data)
    non_manifold = sum(1 for e in bm.edges if not e.is_manifold)
    bm.free()
    if non_manifold != 0:
        raise RuntimeError(f"Canonical base body must be watertight, found {non_manifold} non-manifold edges")

    mesh_obj = bpy.data.objects.new(name, mesh_data)
    arm_obj.users_collection[0].objects.link(mesh_obj)

    # Assemble & normalize Top-4 weights
    bone_names = [b.name for b in arm_obj.data.bones]
    deform_mask = np.array([b.use_deform for b in arm_obj.data.bones])
    bi = {nm: idx for idx, nm in enumerate(bone_names)}
    W = np.zeros((len(verts), len(bone_names)), dtype=np.float64)
    for vi, wdict in enumerate(weights_list):
        for bn, wval in wdict.items():
            if bn in bi:
                W[vi, bi[bn]] += float(wval)

    co, _ = weight_engine.mesh_arrays(mesh_obj)
    heads = np.array([joints[nm]["head"] for nm in bone_names])
    tails = np.array([joints[nm]["tail"] for nm in bone_names])
    W, _ = weight_engine.normalize_top_k(W, co, heads, tails, deform_mask)
    weight_engine.write_weights(mesh_obj, W, bone_names)
    weight_engine._armature_modifier(mesh_obj, arm_obj)
    return mesh_obj


def shrinkwrap_to_target(base_body_obj, target_high_obj, smooth_iterations: int = 4, offset: float = 0.0):
    """Wrap ``base_body_obj`` onto ``target_high_obj`` while preserving quad topology & weights."""
    import bpy
    import bmesh

    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    sw = base_body_obj.modifiers.new(name="CF_OrganicShrinkwrap", type="SHRINKWRAP")
    sw.target = target_high_obj
    sw.wrap_method = "NEAREST_SURFACEPOINT"
    sw.offset = offset

    sm = base_body_obj.modifiers.new(name="CF_OrganicSmooth", type="SMOOTH")
    sm.factor = 0.35
    sm.iterations = smooth_iterations

    bpy.context.view_layer.objects.active = base_body_obj
    bpy.ops.object.modifier_apply(modifier=sw.name)
    bpy.ops.object.modifier_apply(modifier=sm.name)

    bm = bmesh.new()
    bm.from_mesh(base_body_obj.data)
    non_manifold = sum(1 for e in bm.edges if not e.is_manifold)
    bm.free()
    if non_manifold != 0:
        raise RuntimeError(f"Shrinkwrapped base body has {non_manifold} non-manifold edges")
    return base_body_obj
