"""Pure-NumPy quantitative ROM stress-test metrics & exact Swing-Twist/Helper math.

ZERO ``bpy`` dependency — Tier 1 pytest runs in <2s.
Implements all 5 quantitative gates from Cross-Project Character & Animation Factory
Spec §4.4 & §4.5:
  1. Joint Volume Collapse / Candy-Wrapper Pinch (radial & band area ratios)
  2. Non-Adjacent Region Weight Bleed (isolated-pose local displacement + hop audit)
  3. Extreme Edge Stretch / Compression / Rigid Armor Deformation / Normal Inversion
  4. Static Weight & Rig Hygiene (inf <= 4, inf > 0, sum == 1, deform-only, identity xform)
  5. Exact Python Swing-Twist & Pauldron/Helmet Driver Math (1:1 with PostAnimatorRigDriver.cs)
"""

from __future__ import annotations

from collections import deque
import math
from typing import Dict, Iterable, List, Mapping, Optional, Sequence, Set, Tuple

import numpy as np

from .rom_profiles import DriverConfig, ROMThresholds

# ===========================================================================
# 5. Exact Quaternion & Swing-Twist / Semi-Rigid Helper Driver Math (Spec §4.4)
#    Convention: quaternions are numpy float64 arrays of shape (4,) in (w, x, y, z)
#    order (matching Blender mathutils.Quaternion and mathematically identical to
#    Unity Quaternion(x, y, z, w) with component reorder).
# ===========================================================================

QUAT_IDENTITY = np.array([1.0, 0.0, 0.0, 0.0], dtype=np.float64)


def quat_normalize(q: Sequence[float], canonical_w: bool = True) -> np.ndarray:
    """Return unit quaternion ``(w, x, y, z)``; optional hemisphere canonicalization ``w >= 0``."""
    arr = np.asarray(q, dtype=np.float64).reshape(4)
    norm = float(np.linalg.norm(arr))
    if norm < 1e-12 or not np.isfinite(norm):
        return QUAT_IDENTITY.copy()
    arr = arr / norm
    if canonical_w and arr[0] < 0.0:
        arr = -arr
    return arr


def quat_conj(q: Sequence[float]) -> np.ndarray:
    """Quaternion conjugate (inverse for unit quaternions)."""
    arr = np.asarray(q, dtype=np.float64).reshape(4)
    return np.array([arr[0], -arr[1], -arr[2], -arr[3]], dtype=np.float64)


def quat_mul(q1: Sequence[float], q2: Sequence[float]) -> np.ndarray:
    """Hamilton product ``q1 * q2`` in ``(w, x, y, z)`` order."""
    w1, x1, y1, z1 = np.asarray(q1, dtype=np.float64).reshape(4)
    w2, x2, y2, z2 = np.asarray(q2, dtype=np.float64).reshape(4)
    return np.array(
        [
            w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2,
            w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2,
            w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2,
            w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2,
        ],
        dtype=np.float64,
    )


def quat_from_axis_angle(axis: Sequence[float], angle_rad: float) -> np.ndarray:
    """Construct unit quaternion from rotation axis and signed angle in radians."""
    ax = np.asarray(axis, dtype=np.float64).reshape(3)
    ax_norm = float(np.linalg.norm(ax))
    if ax_norm < 1e-12 or abs(angle_rad) < 1e-12:
        return QUAT_IDENTITY.copy()
    ax = ax / ax_norm
    half = 0.5 * float(angle_rad)
    s = math.sin(half)
    return quat_normalize([math.cos(half), ax[0] * s, ax[1] * s, ax[2] * s], canonical_w=True)


def quat_to_axis_angle(q: Sequence[float]) -> Tuple[np.ndarray, float]:
    """Extract unit axis and unsigned angle in ``[0, pi]`` from a unit quaternion."""
    qn = quat_normalize(q, canonical_w=True)
    w = float(np.clip(qn[0], -1.0, 1.0))
    angle = 2.0 * math.acos(w)
    v = qn[1:]
    v_norm = float(np.linalg.norm(v))
    if v_norm < 1e-9 or angle < 1e-9:
        return np.array([1.0, 0.0, 0.0], dtype=np.float64), 0.0
    return v / v_norm, angle


def quat_rotate_vec(q: Sequence[float], v: Sequence[float]) -> np.ndarray:
    """Rotate 3D vector ``v`` by unit quaternion ``q``."""
    qn = quat_normalize(q, canonical_w=False)
    qv = np.array([0.0, float(v[0]), float(v[1]), float(v[2])], dtype=np.float64)
    return quat_mul(quat_mul(qn, qv), quat_conj(qn))[1:]


def quat_slerp(q0: Sequence[float], q1: Sequence[float], t: float) -> np.ndarray:
    """Shortest-arc spherical linear interpolation between unit quaternions."""
    a = quat_normalize(q0, canonical_w=False)
    b = quat_normalize(q1, canonical_w=False)
    t_clamped = float(np.clip(t, 0.0, 1.0))
    dot = float(np.dot(a, b))
    if dot < 0.0:
        b = -b
        dot = -dot
    if dot > 0.99995:
        return quat_normalize(a + t_clamped * (b - a), canonical_w=True)
    dot = min(1.0, max(-1.0, dot))
    theta = math.acos(dot)
    sin_theta = math.sin(theta)
    s0 = math.sin((1.0 - t_clamped) * theta) / sin_theta
    s1 = math.sin(t_clamped * theta) / sin_theta
    return quat_normalize(s0 * a + s1 * b, canonical_w=True)


def quat_clamp_angle(q: Sequence[float], max_angle_deg: float) -> np.ndarray:
    """Clamp rotation magnitude of quaternion ``q`` to ``max_angle_deg`` preserving axis."""
    axis, angle = quat_to_axis_angle(q)
    max_rad = math.radians(max(0.0, float(max_angle_deg)))
    if angle <= max_rad:
        return quat_normalize(q, canonical_w=True)
    return quat_from_axis_angle(axis, max_rad)


def swing_twist_decompose(
    q: Sequence[float],
    twist_axis: Sequence[float] = (0.0, 1.0, 0.0),
    singularity_eps: float = 1e-6,
) -> Tuple[np.ndarray, np.ndarray, float]:
    """Decompose unit quaternion ``q = q_swing * q_twist`` around ``twist_axis``.

    Includes an explicit 180-degree pure-swing singularity guard: when ``q`` is a
    180-degree rotation perpendicular to ``twist_axis`` (``w ~ 0`` and axial projection
    ``p ~ 0``), returns ``q_twist = identity``, ``q_swing = q``, and ``twist_angle = 0.0``
    without NaN/Inf.

    Returns:
        ``(q_swing, q_twist, twist_angle_rad)`` where ``twist_angle_rad in [-pi, pi]``.
    """
    qn = quat_normalize(q, canonical_w=True)
    ax = np.asarray(twist_axis, dtype=np.float64).reshape(3)
    ax_norm = float(np.linalg.norm(ax))
    if ax_norm < 1e-12:
        raise ValueError("twist_axis must be non-zero")
    ax = ax / ax_norm

    w = float(qn[0])
    v = qn[1:]
    proj_scalar = float(np.dot(v, ax))
    proj_vec = proj_scalar * ax

    twist_raw = np.array([w, proj_vec[0], proj_vec[1], proj_vec[2]], dtype=np.float64)
    twist_norm = float(np.linalg.norm(twist_raw))

    # 180-degree pure-swing singularity guard
    if twist_norm < singularity_eps:
        return qn.copy(), QUAT_IDENTITY.copy(), 0.0

    q_twist = twist_raw / twist_norm
    if q_twist[0] < 0.0:
        q_twist = -q_twist

    q_swing = quat_normalize(quat_mul(qn, quat_conj(q_twist)), canonical_w=True)

    # Signed twist angle around twist_axis in [-pi, pi]
    signed_sin = float(np.dot(q_twist[1:], ax))
    twist_angle_rad = 2.0 * math.atan2(signed_sin, float(q_twist[0]))
    return q_swing, q_twist, twist_angle_rad


def compute_forearm_twist(
    hand_local_quat: Sequence[float],
    weight: float = 0.60,
    twist_axis: Sequence[float] = (0.0, 1.0, 0.0),
) -> np.ndarray:
    """Compute ``ForeArmTwist_L/R`` local rotation: ``+0.60 * theta_wrist`` (Spec §4.4)."""
    _, _, theta = swing_twist_decompose(hand_local_quat, twist_axis=twist_axis)
    return quat_from_axis_angle(twist_axis, float(weight) * theta)


def compute_upper_arm_twist(
    upper_arm_local_quat: Sequence[float],
    weight: float = -0.55,
    twist_axis: Sequence[float] = (0.0, 1.0, 0.0),
) -> np.ndarray:
    """Compute ``UpperArmTwist_L/R`` counter-twist: ``-0.55 * theta_upper`` (Spec §4.4)."""
    _, _, theta = swing_twist_decompose(upper_arm_local_quat, twist_axis=twist_axis)
    return quat_from_axis_angle(twist_axis, float(weight) * theta)


def compute_pauldron_rotation(
    upper_arm_local_quat: Sequence[float],
    swing_weight: float = 0.45,
    max_angle_deg: float = 35.0,
    twist_axis: Sequence[float] = (0.0, 1.0, 0.0),
) -> np.ndarray:
    """Compute ``Helper_Pauldron_L/R`` rotation: 45% swing-only (0% twist), clamped <= 35 deg."""
    q_swing, _, _ = swing_twist_decompose(upper_arm_local_quat, twist_axis=twist_axis)
    q_partial = quat_slerp(QUAT_IDENTITY, q_swing, float(swing_weight))
    return quat_clamp_angle(q_partial, max_angle_deg=float(max_angle_deg))


def compute_helmet_rotation(
    head_rel_spine03_quat: Sequence[float],
    track_weight: float = 0.40,
    max_angle_deg: Optional[float] = 30.0,
) -> np.ndarray:
    """Compute ``Helper_Helmet`` rotation: 40% limited tracking of Head relative to Spine_03, capped at 30 deg."""
    q_tracked = quat_slerp(QUAT_IDENTITY, head_rel_spine03_quat, float(track_weight))
    if max_angle_deg is not None:
        q_tracked = quat_clamp_angle(q_tracked, max_angle_deg=float(max_angle_deg))
    return q_tracked


def compute_all_drivers(
    bone_local_quats: Mapping[str, Sequence[float]],
    config: Optional[DriverConfig] = None,
) -> Dict[str, np.ndarray]:
    """Compute all Twist & Semi-Rigid Helper target rotations from primary pose rotations."""
    cfg = config or DriverConfig()
    out: Dict[str, np.ndarray] = {}

    for side in ("L", "R"):
        ua_key = f"UpperArm_{side}"
        hand_key = f"Hand_{side}"
        if ua_key in bone_local_quats:
            q_ua = bone_local_quats[ua_key]
            out[f"UpperArmTwist_{side}"] = compute_upper_arm_twist(
                q_ua, weight=cfg.upper_arm_counter_twist_weight, twist_axis=cfg.twist_axis
            )
            out[f"Helper_Pauldron_{side}"] = compute_pauldron_rotation(
                q_ua,
                swing_weight=cfg.pauldron_swing_weight,
                max_angle_deg=cfg.pauldron_max_angle_deg,
                twist_axis=cfg.twist_axis,
            )
        if hand_key in bone_local_quats:
            out[f"ForeArmTwist_{side}"] = compute_forearm_twist(
                bone_local_quats[hand_key],
                weight=cfg.forearm_twist_weight,
                twist_axis=cfg.twist_axis,
            )

    q_neck = bone_local_quats.get("Neck_01", QUAT_IDENTITY)
    q_head = bone_local_quats.get("Head", QUAT_IDENTITY)
    if "Head" in bone_local_quats or "Neck_01" in bone_local_quats:
        q_head_rel = quat_normalize(quat_mul(q_neck, q_head), canonical_w=True)
        out["Helper_Helmet"] = compute_helmet_rotation(
            q_head_rel,
            track_weight=cfg.helmet_track_weight,
            max_angle_deg=cfg.helmet_max_angle_deg,
        )

    return out


# ===========================================================================
# Geometry Utilities (Pure NumPy)
# ===========================================================================


def _point_to_segment_dist(points: np.ndarray, a: np.ndarray, b: np.ndarray) -> np.ndarray:
    """Euclidean distance from each point in ``points (M, 3)`` to finite segment ``[a, b]``."""
    ab = b - a
    ab_len_sq = float(np.dot(ab, ab))
    if ab_len_sq < 1e-12:
        return np.linalg.norm(points - a, axis=1)
    ap = points - a
    t = np.clip(np.einsum("ij,j->i", ap, ab) / ab_len_sq, 0.0, 1.0)
    proj = a + t[:, None] * ab[None, :]
    return np.linalg.norm(points - proj, axis=1)


def _triangle_areas_and_normals(
    verts: np.ndarray, triangles: np.ndarray
) -> Tuple[np.ndarray, np.ndarray]:
    """Return ``(areas (T,), unit_normals (T, 3))`` for triangle soup."""
    v0 = verts[triangles[:, 0]]
    v1 = verts[triangles[:, 1]]
    v2 = verts[triangles[:, 2]]
    cross = np.cross(v1 - v0, v2 - v0)
    norms = np.linalg.norm(cross, axis=1)
    areas = 0.5 * norms
    safe = np.where(norms > 1e-12, norms, 1.0)
    normals = cross / safe[:, None]
    normals[norms <= 1e-12] = 0.0
    return areas, normals


def extract_unique_edges(triangles: np.ndarray) -> np.ndarray:
    """Extract sorted unique undirected edges ``(E, 2)`` from triangles ``(T, 3)``."""
    tris = np.asarray(triangles, dtype=np.int32).reshape(-1, 3)
    if tris.shape[0] == 0:
        return np.zeros((0, 2), dtype=np.int32)
    e01 = tris[:, [0, 1]]
    e12 = tris[:, [1, 2]]
    e20 = tris[:, [2, 0]]
    all_edges = np.vstack([e01, e12, e20])
    all_edges.sort(axis=1)
    return np.unique(all_edges, axis=0)


# ===========================================================================
# 1. Joint Volume Collapse / Candy-Wrapper Pinch (Spec §4.5 Gate 1)
# ===========================================================================


def evaluate_joint_volume_collapse(
    rest_verts: np.ndarray,
    posed_verts: np.ndarray,
    triangles: np.ndarray,
    joint_bands: Sequence[Mapping[str, object]],
    thresholds: Optional[ROMThresholds] = None,
) -> dict:
    """Evaluate radial volume ratio ``rho_rad`` and triangle area ratio ``rho_area``.

    Each entry in ``joint_bands`` is a dict containing:
      - ``name``: str
      - ``rest_parent_head``: (3,), ``rest_joint``: (3,), ``rest_child_tail``: (3,)
      - ``posed_parent_head``: (3,), ``posed_joint``: (3,), ``posed_child_tail``: (3,)
      - ``band_half_ratio``: float (default 0.12)
      - ``vertex_mask`` (optional): bool array (N,) restricting to this limb's vertices
        (if omitted, selects vertices within the ±0.12 L axial slab around the joint).

    FAIL if ``rho_rad < 0.62`` or ``rho_area < 0.55`` or ``rho_area > 1.65``.
    """
    th = thresholds or ROMThresholds()
    rv = np.asarray(rest_verts, dtype=np.float64)
    pv = np.asarray(posed_verts, dtype=np.float64)
    tris = np.asarray(triangles, dtype=np.int32).reshape(-1, 3)

    rest_areas, _ = _triangle_areas_and_normals(rv, tris)
    posed_areas, _ = _triangle_areas_and_normals(pv, tris)

    per_band: Dict[str, dict] = {}
    failures: List[str] = []
    worst_rad = float("inf")
    worst_area_min = float("inf")
    worst_area_max = 0.0

    for band in joint_bands:
        name = str(band["name"])
        rp_h = np.asarray(band["rest_parent_head"], dtype=np.float64)
        rj = np.asarray(band["rest_joint"], dtype=np.float64)
        rc_t = np.asarray(band["rest_child_tail"], dtype=np.float64)
        pp_h = np.asarray(band["posed_parent_head"], dtype=np.float64)
        pj = np.asarray(band["posed_joint"], dtype=np.float64)
        pc_t = np.asarray(band["posed_child_tail"], dtype=np.float64)
        half_ratio = float(band.get("band_half_ratio", 0.12))

        parent_len = float(np.linalg.norm(rj - rp_h))
        child_len = float(np.linalg.norm(rc_t - rj))
        ref_len = max(child_len, parent_len, 1e-6)
        half_w = half_ratio * ref_len

        # Axis along limb at the joint for axial slab selection
        u_parent = (rj - rp_h) / max(parent_len, 1e-8)
        u_child = (rc_t - rj) / max(child_len, 1e-8)
        u_joint = u_parent + u_child
        u_norm = float(np.linalg.norm(u_joint))
        u_joint = u_joint / u_norm if u_norm > 1e-8 else u_child

        center_t = float(band.get("center_t_on_child", 0.0))
        rest_center = rj + center_t * (rc_t - rj)

        if "band_vertex_indices" in band and band["band_vertex_indices"] is not None:
            v_idx = np.asarray(band["band_vertex_indices"], dtype=np.int32)
        else:
            rel = rv - rest_center[None, :]
            axial = np.abs(np.einsum("ij,j->i", rel, u_joint))
            in_slab = axial <= half_w
            if band.get("vertex_mask") is not None:
                in_slab = in_slab & np.asarray(band["vertex_mask"], dtype=bool)
            else:
                # Cap radial distance to avoid grabbing distant torso vertices
                r_rough = np.minimum(
                    _point_to_segment_dist(rv, rp_h, rj),
                    _point_to_segment_dist(rv, rj, rc_t),
                )
                in_slab = in_slab & (r_rough <= 0.85 * ref_len)
            v_idx = np.nonzero(in_slab)[0]

        if v_idx.size < 3:
            per_band[name] = {
                "evaluated": False,
                "vertex_count": int(v_idx.size),
                "reason": "insufficient_band_vertices",
            }
            continue

        # Radial distance to parent-child bone polyline [parent_head, joint, child_tail]
        r_rest = np.minimum(
            _point_to_segment_dist(rv[v_idx], rp_h, rj),
            _point_to_segment_dist(rv[v_idx], rj, rc_t),
        )
        r_posed = np.minimum(
            _point_to_segment_dist(pv[v_idx], pp_h, pj),
            _point_to_segment_dist(pv[v_idx], pj, pc_t),
        )

        med_rest = float(np.median(r_rest))
        med_posed = float(np.median(r_posed))
        if med_rest < 1e-6:
            per_band[name] = {
                "evaluated": False,
                "vertex_count": int(v_idx.size),
                "reason": "degenerate_rest_radius",
            }
            continue
        rho_rad = med_posed / med_rest

        # Triangles touching the joint band (all 3 vertices or >=2 vertices inside band)
        in_band_mask = np.zeros(rv.shape[0], dtype=bool)
        in_band_mask[v_idx] = True
        tri_hits = in_band_mask[tris].sum(axis=1)
        band_tri_mask = tri_hits >= 2
        if not np.any(band_tri_mask):
            band_tri_mask = tri_hits >= 1

        sum_area_rest = float(rest_areas[band_tri_mask].sum()) if np.any(band_tri_mask) else 0.0
        sum_area_posed = float(posed_areas[band_tri_mask].sum()) if np.any(band_tri_mask) else 0.0
        rho_area = (sum_area_posed / sum_area_rest) if sum_area_rest > 1e-10 else 1.0

        band_failed = False
        band_reasons: List[str] = []
        if rho_rad < th.min_radial_ratio:
            band_failed = True
            msg = f"{name}: radial volume collapse rho_rad={rho_rad:.3f} < {th.min_radial_ratio}"
            band_reasons.append(msg)
            failures.append(msg)
        if rho_area < th.min_area_ratio or rho_area > th.max_area_ratio:
            band_failed = True
            msg = (
                f"{name}: band triangle area ratio rho_area={rho_area:.3f} "
                f"outside [{th.min_area_ratio}, {th.max_area_ratio}]"
            )
            band_reasons.append(msg)
            failures.append(msg)

        worst_rad = min(worst_rad, rho_rad)
        worst_area_min = min(worst_area_min, rho_area)
        worst_area_max = max(worst_area_max, rho_area)

        per_band[name] = {
            "evaluated": True,
            "passed": not band_failed,
            "vertex_count": int(v_idx.size),
            "triangle_count": int(band_tri_mask.sum()),
            "rho_rad": round(rho_rad, 4),
            "rho_area": round(rho_area, 4),
            "reasons": band_reasons,
        }

    return {
        "passed": len(failures) == 0,
        "min_rho_rad": round(worst_rad, 4) if worst_rad < float("inf") else None,
        "min_rho_area": round(worst_area_min, 4) if worst_area_min < float("inf") else None,
        "max_rho_area": round(worst_area_max, 4) if worst_area_max > 0.0 else None,
        "bands": per_band,
        "failures": failures,
    }


# ===========================================================================
# 2. Non-Adjacent Region Weight Bleed (Spec §4.5 Gate 2)
# ===========================================================================


def compute_bone_hop_distances(
    bone_parents: Mapping[str, Optional[str]],
) -> Dict[str, Dict[str, int]]:
    """Compute all-pairs shortest topological hop distances on an undirected bone tree."""
    adj: Dict[str, Set[str]] = {b: set() for b in bone_parents}
    for child, parent in bone_parents.items():
        if parent is not None and parent in adj:
            adj[child].add(parent)
            adj[parent].add(child)

    distances: Dict[str, Dict[str, int]] = {}
    for start in adj:
        dist: Dict[str, int] = {start: 0}
        q = deque([start])
        while q:
            cur = q.popleft()
            d_next = dist[cur] + 1
            for nxt in adj[cur]:
                if nxt not in dist:
                    dist[nxt] = d_next
                    q.append(nxt)
        distances[start] = dist
    return distances


def audit_weight_hop_bleed(
    vertex_weights: Sequence[Sequence[Tuple[int, float]]],
    bone_names: Sequence[str],
    bone_parents: Mapping[str, Optional[str]],
    thresholds: Optional[ROMThresholds] = None,
) -> dict:
    """Static weight-table audit: FAIL if any vertex blends bones >2 hops apart with w > 0.01."""
    th = thresholds or ROMThresholds()
    hop_map = compute_bone_hop_distances(bone_parents)

    n_verts = len(vertex_weights)
    violating_verts = 0
    max_bleed_weight = 0.0
    max_hop_seen = 0
    sample_violations: List[dict] = []
    per_vertex_static_bleed = np.zeros(n_verts, dtype=np.float64)

    for vi, wlist in enumerate(vertex_weights):
        if not wlist:
            continue
        dom_bidx, _ = max(wlist, key=lambda pair: pair[1])
        if dom_bidx < 0 or dom_bidx >= len(bone_names):
            continue
        dom_name = bone_names[dom_bidx]
        dom_hops = hop_map.get(dom_name, {})

        vert_has_violation = False
        for bidx, w in wlist:
            if bidx == dom_bidx or w <= th.max_non_adjacent_weight:
                continue
            if bidx < 0 or bidx >= len(bone_names):
                continue
            bname = bone_names[bidx]
            hop = dom_hops.get(bname, 999)
            if hop > th.max_hop_distance_allowed:
                vert_has_violation = True
                if w > max_bleed_weight:
                    max_bleed_weight = float(w)
                if hop > max_hop_seen:
                    max_hop_seen = int(hop)
                if w > per_vertex_static_bleed[vi]:
                    per_vertex_static_bleed[vi] = float(w)
                if len(sample_violations) < 10:
                    sample_violations.append(
                        {
                            "vertex": vi,
                            "dominant_bone": dom_name,
                            "bleed_bone": bname,
                            "hop_distance": int(hop),
                            "weight": round(float(w), 4),
                        }
                    )
        if vert_has_violation:
            violating_verts += 1

    failures: List[str] = []
    if violating_verts > 0:
        failures.append(
            f"Static weight-table hop bleed: {violating_verts} vertices carry weight "
            f">{th.max_non_adjacent_weight} on bones >{th.max_hop_distance_allowed} hops "
            f"from dominant bone (max_w={max_bleed_weight:.4f}, max_hop={max_hop_seen})"
        )

    return {
        "passed": violating_verts == 0,
        "violating_vertex_count": violating_verts,
        "max_bleed_weight": round(max_bleed_weight, 4),
        "max_hop_distance": max_hop_seen,
        "samples": sample_violations,
        "per_vertex_static_bleed": per_vertex_static_bleed,
        "failures": failures,
    }


def evaluate_dynamic_weight_bleed(
    rest_verts: np.ndarray,
    posed_verts: np.ndarray,
    owner_bone_indices: np.ndarray,
    static_bone_indices: Iterable[int],
    rest_bone_mats: np.ndarray,
    posed_bone_mats: np.ndarray,
    thresholds: Optional[ROMThresholds] = None,
) -> dict:
    """Isolated-pose bleed test: measure displacement ``Delta d`` in static owner bone local space.

    FAIL if ``p99(Delta d) > 0.005m`` or ``max(Delta d) > 0.015m``.
    Returns per-vertex displacement array ``per_vertex_bleed_m`` for heatmap visualization.
    """
    th = thresholds or ROMThresholds()
    rv = np.asarray(rest_verts, dtype=np.float64)
    pv = np.asarray(posed_verts, dtype=np.float64)
    owners = np.asarray(owner_bone_indices, dtype=np.int32)
    static_set = sorted({int(b) for b in static_bone_indices})
    n_verts = rv.shape[0]
    per_vert_disp = np.zeros(n_verts, dtype=np.float64)

    if not static_set or n_verts == 0:
        return {
            "passed": True,
            "checked_vertex_count": 0,
            "p99_m": 0.0,
            "max_m": 0.0,
            "per_vertex_bleed_m": per_vert_disp,
            "failures": [],
        }

    checked_disps: List[np.ndarray] = []
    for bidx in static_set:
        mask = owners == bidx
        if not np.any(mask):
            continue
        inv_rest = np.linalg.inv(np.asarray(rest_bone_mats[bidx], dtype=np.float64))
        inv_posed = np.linalg.inv(np.asarray(posed_bone_mats[bidx], dtype=np.float64))

        # Transform world coordinates into bone local space: p_local = R_inv @ p + t_inv
        r_loc = rv[mask] @ inv_rest[:3, :3].T + inv_rest[:3, 3]
        p_loc = pv[mask] @ inv_posed[:3, :3].T + inv_posed[:3, 3]
        d = np.linalg.norm(p_loc - r_loc, axis=1)
        per_vert_disp[mask] = d
        checked_disps.append(d)

    if not checked_disps:
        return {
            "passed": True,
            "checked_vertex_count": 0,
            "p99_m": 0.0,
            "max_m": 0.0,
            "per_vertex_bleed_m": per_vert_disp,
            "failures": [],
        }

    all_d = np.concatenate(checked_disps)
    p99 = float(np.percentile(all_d, 99.0))
    max_d = float(np.max(all_d))

    failures: List[str] = []
    if p99 > th.max_bleed_p99_m:
        failures.append(
            f"Non-adjacent weight bleed p99={p99 * 1000.0:.2f}mm > {th.max_bleed_p99_m * 1000.0:.1f}mm"
        )
    if max_d > th.max_bleed_max_m:
        failures.append(
            f"Non-adjacent weight bleed max={max_d * 1000.0:.2f}mm > {th.max_bleed_max_m * 1000.0:.1f}mm"
        )

    return {
        "passed": len(failures) == 0,
        "checked_vertex_count": int(all_d.size),
        "p99_m": round(p99, 6),
        "max_m": round(max_d, 6),
        "per_vertex_bleed_m": per_vert_disp,
        "failures": failures,
    }


# ===========================================================================
# 3. Extreme Edge Stretch / Compression / Rigid Armor / Normal Inversion (Gate 3)
# ===========================================================================


def evaluate_edge_and_normal_metrics(
    rest_verts: np.ndarray,
    posed_verts: np.ndarray,
    triangles: np.ndarray,
    rigid_vertex_mask: Optional[np.ndarray] = None,
    character_height_m: float = 1.75,
    joint_band_tri_mask: Optional[np.ndarray] = None,
    tri_owner_bones: Optional[np.ndarray] = None,
    rest_bone_mats: Optional[np.ndarray] = None,
    posed_bone_mats: Optional[np.ndarray] = None,
    edges: Optional[np.ndarray] = None,
    thresholds: Optional[ROMThresholds] = None,
    vertex_weights: Optional[Sequence[Sequence[Tuple[int, float]]]] = None,
) -> dict:
    """Evaluate cloth edge stretch/compression, rigid armor deformation, and normal inversion.

    Thresholds (Spec §4.5):
      - Cloth: ``p99.9 > 2.2``, ``max > 3.0`` with ``Delta l > 0.04 * H/1.75``, ``min < 0.25``
      - Rigid armor: ``p99 > 1.08`` or ``p01 < 0.92``
      - Joint-band normal inversion: ``> 0.5%`` faces with ``dot(n_posed, R_bone * n_rest) < -0.2``
    """
    th = thresholds or ROMThresholds()
    rv = np.asarray(rest_verts, dtype=np.float64)
    pv = np.asarray(posed_verts, dtype=np.float64)
    tris = np.asarray(triangles, dtype=np.int32).reshape(-1, 3)
    n_verts = rv.shape[0]

    edge_arr = extract_unique_edges(tris) if edges is None else np.asarray(edges, dtype=np.int32)
    per_vert_max_stretch = np.ones(n_verts, dtype=np.float64)

    failures: List[str] = []
    failure_categories: List[str] = []

    cloth_stats = {"edge_count": 0, "p99_9": 1.0, "max": 1.0, "min": 1.0, "qualified_max_count": 0}
    rigid_stats = {"edge_count": 0, "p99": 1.0, "p01": 1.0, "max": 1.0, "min": 1.0}

    if edge_arr.shape[0] > 0:
        l0 = np.linalg.norm(rv[edge_arr[:, 1]] - rv[edge_arr[:, 0]], axis=1)
        valid = l0 > 1e-7
        e_valid = edge_arr[valid]
        l0 = l0[valid]
        l1 = np.linalg.norm(pv[e_valid[:, 1]] - pv[e_valid[:, 0]], axis=1)
        ratios = l1 / l0
        delta_l = np.abs(l1 - l0)

        # Scatter per-vertex max edge stretch for heatmap rendering
        np.maximum.at(per_vert_max_stretch, e_valid[:, 0], ratios)
        np.maximum.at(per_vert_max_stretch, e_valid[:, 1], ratios)

        if rigid_vertex_mask is not None:
            rmask = np.asarray(rigid_vertex_mask, dtype=bool)
            is_rigid_edge = rmask[e_valid[:, 0]] & rmask[e_valid[:, 1]]
        else:
            is_rigid_edge = np.zeros(e_valid.shape[0], dtype=bool)

        is_cloth_edge = ~is_rigid_edge

        if np.any(is_cloth_edge):
            s_c = ratios[is_cloth_edge]
            dl_c = delta_l[is_cloth_edge]
            p99_9 = float(np.percentile(s_c, 99.9))
            max_s = float(np.max(s_c))
            min_s = float(np.min(s_c))
            min_delta_m = th.cloth_stretch_delta_ref_m * (
                max(character_height_m, 0.25) / th.cloth_reference_height_m
            )
            qualified_mask = (s_c > th.cloth_stretch_max) & (dl_c > min_delta_m)
            qual_count = int(np.sum(qualified_mask))

            cloth_stats = {
                "edge_count": int(s_c.size),
                "p99_9": round(p99_9, 4),
                "max": round(max_s, 4),
                "min": round(min_s, 4),
                "qualified_max_count": qual_count,
                "delta_l_threshold_m": round(min_delta_m, 5),
            }

            if p99_9 > th.cloth_stretch_p99_9:
                failures.append(f"Cloth edge stretch p99.9={p99_9:.3f} > {th.cloth_stretch_p99_9}")
                failure_categories.append("edge_stretch")
            if qual_count > 0:
                failures.append(
                    f"Cloth extreme stretch: {qual_count} edges with s_e > {th.cloth_stretch_max} "
                    f"and delta_l > {min_delta_m:.4f}m (max s_e={max_s:.3f})"
                )
                failure_categories.append("edge_stretch")
            if min_s < th.cloth_compress_min:
                failures.append(f"Cloth edge compression min={min_s:.3f} < {th.cloth_compress_min}")
                failure_categories.append("edge_stretch")

        if np.any(is_rigid_edge):
            s_r = ratios[is_rigid_edge]
            p99_r = float(np.percentile(s_r, 99.0))
            p01_r = float(np.percentile(s_r, 1.0))
            rigid_stats = {
                "edge_count": int(s_r.size),
                "p99": round(p99_r, 4),
                "p01": round(p01_r, 4),
                "max": round(float(np.max(s_r)), 4),
                "min": round(float(np.min(s_r)), 4),
            }
            if p99_r > th.rigid_stretch_p99 or p01_r < th.rigid_compress_p01:
                failures.append(
                    f"Rigid armor deformation: p99={p99_r:.4f} (>{th.rigid_stretch_p99}) "
                    f"or p01={p01_r:.4f} (<{th.rigid_compress_p01})"
                )
                failure_categories.append("rigid_armor_deformation")

    # Joint-band normal inversion check
    normal_stats = {
        "checked_triangles": 0,
        "inverted_triangles": 0,
        "inverted_fraction": 0.0,
    }
    if tris.shape[0] > 0:
        _, n_rest = _triangle_areas_and_normals(rv, tris)
        _, n_posed = _triangle_areas_and_normals(pv, tris)

        if joint_band_tri_mask is not None:
            t_mask = np.asarray(joint_band_tri_mask, dtype=bool)
        else:
            t_mask = np.ones(tris.shape[0], dtype=bool)

        t_idx = np.nonzero(t_mask)[0]
        if t_idx.size > 0:
            expected_n = n_rest[t_idx].copy()
            if (
                vertex_weights is not None
                and rest_bone_mats is not None
                and posed_bone_mats is not None
            ):
                # Precompute delta rotations R_posed @ inv(R_rest) for each bone
                n_bones = len(rest_bone_mats)
                r_deltas = np.zeros((n_bones, 3, 3), dtype=np.float64)
                for bidx in range(n_bones):
                    r_rest = np.asarray(rest_bone_mats[bidx], dtype=np.float64)[:3, :3]
                    r_posed = np.asarray(posed_bone_mats[bidx], dtype=np.float64)[:3, :3]
                    r_deltas[bidx] = r_posed @ np.linalg.inv(r_rest)

                # Blend expected normal per triangle using its 3 vertices' bone weights
                for local_i, ti in enumerate(t_idx):
                    nr = n_rest[ti]
                    acc = np.zeros(3, dtype=np.float64)
                    w_total = 0.0
                    for vi in tris[ti]:
                        for bidx, w in vertex_weights[int(vi)]:
                            if 0 <= bidx < n_bones and w > 1e-6:
                                acc += w * (r_deltas[bidx] @ nr)
                                w_total += w
                    acc_len = float(np.linalg.norm(acc))
                    if w_total > 1e-6 and acc_len > 1e-12:
                        expected_n[local_i] = acc / acc_len
            elif (
                tri_owner_bones is not None
                and rest_bone_mats is not None
                and posed_bone_mats is not None
            ):
                owners_t = np.asarray(tri_owner_bones, dtype=np.int32)[t_idx]
                unique_bones = np.unique(owners_t)
                for bidx in unique_bones:
                    if bidx < 0 or bidx >= len(rest_bone_mats):
                        continue
                    sub = owners_t == bidx
                    r_rest = np.asarray(rest_bone_mats[bidx], dtype=np.float64)[:3, :3]
                    r_posed = np.asarray(posed_bone_mats[bidx], dtype=np.float64)[:3, :3]
                    r_delta = r_posed @ np.linalg.inv(r_rest)
                    rot_n = expected_n[sub] @ r_delta.T
                    rot_len = np.linalg.norm(rot_n, axis=1, keepdims=True)
                    expected_n[sub] = np.where(rot_len > 1e-12, rot_n / np.where(rot_len > 1e-12, rot_len, 1.0), 0.0)

            dots = np.einsum("ij,ij->i", n_posed[t_idx], expected_n)
            # Only count non-degenerate rest & posed triangles
            valid_n = (
                (np.linalg.norm(n_rest[t_idx], axis=1) > 0.5)
                & (np.linalg.norm(n_posed[t_idx], axis=1) > 0.5)
            )
            valid_dots = dots[valid_n]
            n_checked = int(valid_dots.size)
            n_inv = int(np.sum(valid_dots < th.normal_flip_dot_threshold))
            inv_frac = (n_inv / n_checked) if n_checked > 0 else 0.0
            normal_stats = {
                "checked_triangles": n_checked,
                "inverted_triangles": n_inv,
                "inverted_fraction": round(inv_frac, 6),
            }
            if inv_frac > th.normal_flip_max_fraction:
                failures.append(
                    f"Joint-band normal inversion: {inv_frac * 100.0:.2f}% "
                    f"({n_inv}/{n_checked}) > {th.normal_flip_max_fraction * 100.0:.2f}%"
                )
                failure_categories.append("normal_flip")

    return {
        "passed": len(failures) == 0,
        "cloth": cloth_stats,
        "rigid_armor": rigid_stats,
        "normals": normal_stats,
        "per_vertex_max_stretch": per_vert_max_stretch,
        "failure_categories": sorted(set(failure_categories)),
        "failures": failures,
    }


# ===========================================================================
# 4. Static Weight & Rig Hygiene (Spec §4.5 Gate 4)
# ===========================================================================


def evaluate_rig_and_weight_hygiene(
    vertex_weights: Sequence[Sequence[Tuple[int, float]]],
    deform_bone_mask: Sequence[bool],
    armature_transform: Mapping[str, Sequence[float]],
    mesh_transforms: Sequence[Mapping[str, object]],
    bone_names: Optional[Sequence[str]] = None,
    thresholds: Optional[ROMThresholds] = None,
) -> dict:
    """Audit static weight & rig hygiene across all vertices and object transforms.

    FAIL if ANY vertex has:
      - ``inf > 4``
      - ``inf == 0``
      - ``|sum(w) - 1.0| > 1e-3``
      - weight on a non-deform bone (``use_deform == False``)
    OR Armature / Mesh has non-identity transform (loc != 0, rot != 0, scale != 1).
    """
    th = thresholds or ROMThresholds()
    deform_mask = np.asarray(deform_bone_mask, dtype=bool)

    max_inf = 0
    over_4_count = 0
    zero_weight_count = 0
    bad_sum_count = 0
    max_sum_error = 0.0
    non_deform_vert_count = 0
    non_deform_bones_hit: Set[str] = set()

    for wlist in vertex_weights:
        active = [(b, float(w)) for b, w in wlist if float(w) > th.min_nonzero_weight]
        inf = len(active)
        if inf > max_inf:
            max_inf = inf
        if inf > th.max_bone_influences:
            over_4_count += 1
        if inf == 0:
            zero_weight_count += 1
        else:
            wsum = sum(w for _, w in active)
            err = abs(wsum - 1.0)
            if err > max_sum_error:
                max_sum_error = err
            if err > th.max_weight_sum_error:
                bad_sum_count += 1
            hit_non_deform = False
            for bidx, _ in active:
                if bidx < 0 or bidx >= deform_mask.size or not deform_mask[bidx]:
                    hit_non_deform = True
                    bname = (
                        bone_names[bidx]
                        if (bone_names is not None and 0 <= bidx < len(bone_names))
                        else f"bone_{bidx}"
                    )
                    non_deform_bones_hit.add(bname)
            if hit_non_deform:
                non_deform_vert_count += 1

    failures: List[str] = []
    failure_categories: List[str] = []

    if over_4_count > 0:
        failures.append(
            f"Weight hygiene: {over_4_count} vertices exceed max {th.max_bone_influences} "
            f"influences (max_inf={max_inf})"
        )
        failure_categories.append("weight_hygiene")
    if zero_weight_count > 0:
        failures.append(f"Weight hygiene: {zero_weight_count} zero-weight vertices (inf == 0)")
        failure_categories.append("weight_hygiene")
    if bad_sum_count > 0:
        failures.append(
            f"Weight hygiene: {bad_sum_count} unnormalized vertices "
            f"(max |sum(w)-1|={max_sum_error:.6f} > {th.max_weight_sum_error})"
        )
        failure_categories.append("weight_hygiene")
    if non_deform_vert_count > 0:
        failures.append(
            f"Weight hygiene: {non_deform_vert_count} vertices weighted to non-deform bones "
            f"{sorted(non_deform_bones_hit)}"
        )
        failure_categories.append("weight_hygiene")

    def _check_xform(label: str, xf: Mapping[str, object]) -> None:
        loc = np.asarray(xf.get("location", (0.0, 0.0, 0.0)), dtype=np.float64)
        rot = np.asarray(xf.get("rotation_euler", (0.0, 0.0, 0.0)), dtype=np.float64)
        scl = np.asarray(xf.get("scale", (1.0, 1.0, 1.0)), dtype=np.float64)
        bad_parts: List[str] = []
        if float(np.max(np.abs(loc))) > th.max_loc_error_m:
            bad_parts.append(f"loc={np.round(loc, 4).tolist()}")
        if float(np.max(np.abs(rot))) > th.max_rot_error_rad:
            bad_parts.append(f"rot_rad={np.round(rot, 4).tolist()}")
        if float(np.max(np.abs(scl - 1.0))) > th.max_scale_error:
            bad_parts.append(f"scale={np.round(scl, 4).tolist()}")
        if bad_parts:
            failures.append(f"Rig hygiene: non-identity transform on {label} ({', '.join(bad_parts)})")
            failure_categories.append("rig_hygiene")

    _check_xform(str(armature_transform.get("name", "Armature")), armature_transform)
    for mxf in mesh_transforms:
        _check_xform(str(mxf.get("name", "Mesh")), mxf)

    return {
        "passed": len(failures) == 0,
        "vertex_count": len(vertex_weights),
        "max_influences": max_inf,
        "over_4_influence_verts": over_4_count,
        "zero_weight_verts": zero_weight_count,
        "unnormalized_verts": bad_sum_count,
        "max_weight_sum_error": round(max_sum_error, 6),
        "non_deform_weight_verts": non_deform_vert_count,
        "non_deform_bones_hit": sorted(non_deform_bones_hit),
        "failure_categories": sorted(set(failure_categories)),
        "failures": failures,
    }
