"""Station A4: anti-collapse weight engine (Spec section 4.4).

Two binding modes:

1. **Track A3-Organic** - :func:`transfer_template_weights`: copy weights from a standard
   template body of the same proportions with a ``DATA_TRANSFER`` modifier, then normalize.
2. **Track A3-Armor** - :func:`bind_armored`: automatic (bone heat) weights for the cloth under
   the armor, then :func:`segment_armor_weights` locks metal plates as rigid Dirichlet regions on
   one bone each, using **joint-relative proportional bounds** (no absolute metres), the
   ``Metallic`` mask and topological island voting, then Laplacian-smooths the cloth/seam band.

   * Pauldron plates -> 100 % ``Helper_Pauldron_L/R`` (the old 50/50 skin squashed them).
   * Helmet -> 100 % ``Helper_Helmet``; a collar band below it blends ``Spine_03`` -> helmet.
   * Back tanks and chest plate -> 100 % ``Spine_03`` (no thigh-to-back-gear, arm-to-chest bleed).
   * Upper-arm (deltoid) and forearm cloth is shared out smoothly to ``UpperArmTwist_L/R`` and
     ``ForeArmTwist_L/R``.

Everything ends in :func:`normalize_top_k`, the strict **Top-4 zero-empty** normalization
(pure ``numpy``): at most 4 influences per vertex, prune ``< 0.015`` but always keep the top bone,
a vertex that starts empty gets ``1.0`` on its nearest deform bone, and
``max(|sum(w) - 1|) < 1e-5``. This fixes the 10 zero-weight vertices the legacy
``vertex_group_clean(limit=0.03)`` pass left in ``HeavyOni.fbx``.

All array functions here are pure ``numpy`` (testable without Blender); only the functions that
take Blender objects import ``bpy``.
"""

from __future__ import annotations

import math
from typing import Dict, List, Mapping, Optional, Sequence, Tuple

import numpy as np

MAX_INFLUENCES = 4
PRUNE_THRESHOLD = 0.015
SUM_TOLERANCE = 1e-5

# Joint-relative armor bounds. Lengths are fractions of joint spans or of the height H; the
# Blender world convention is +Z up, character faces -Y (so the back is +Y), left is +X.
#   helmet_bottom_z    = Neck_01.z - helmet_bottom_neck_frac * (Neck_01.z - Spine_03.z)
#   collar_bottom_z    = helmet_bottom_z - collar_height_neck_frac * (Neck_01.z - Spine_03.z)
#   head column        = |x| <= head_column_half_width_shoulder_frac * shoulder_x
#                        and y < back_gear_y (in front of the back gear)
#   back_gear_y        = Spine_03.y + back_gear_offset_h * H
#   back gear          = y >= back_gear_y and z >= back_gear_bottom_pelvis_frac * Pelvis.z
#   chest_plate_bottom = Pelvis.z + chest_plate_bottom_spine_frac * (Spine_03.z - Pelvis.z)
#   belly_plate_bottom = Pelvis.z + belly_plate_bottom_spine_frac * (Spine_03.z - Pelvis.z)
#   pauldron           = metal, auto-dominant on Clavicle_X/UpperArm_X,
#                        |x| >= pauldron_min_lateral_shoulder_frac * shoulder_x,
#                        z >= UpperArm_X.head.z - pauldron_drop_upperarm_frac * len(UpperArm_X)
#   metal              = Laplacian-smoothed (metal_smooth_iterations) metallic > metal_threshold
# shoulder_x = |UpperArm_L.head.x - Spine_03.head.x|.
DEFAULT_ARMOR_BOUNDS: Dict[str, float] = {
    "has_helmet": 1.0,
    "helmet_includes_nonmetal": 1.0,
    "helmet_bottom_neck_frac": 0.0,
    "collar_height_neck_frac": 0.0,
    "head_column_half_width_shoulder_frac": 0.60,
    "head_column_fade_frac": 0.15,
    "back_gear_offset_h": 0.13,
    "back_gear_bottom_pelvis_frac": 0.70,
    "chest_plate_bottom_spine_frac": 0.60,
    "belly_plate_bottom_spine_frac": 0.00,
    "pauldron_drop_upperarm_frac": 0.35,
    "pauldron_min_lateral_shoulder_frac": 0.80,
    "metal_threshold": 0.27,
    "metal_smooth_iterations": 4.0,
    "seam_band_rings": 2.0,
    "smooth_iterations": 50.0,
    "island_max_fraction": 0.25,
    "upper_twist_share": 0.85,
    "fore_twist_share": 1.00,
    # Weights on bones more than this many hops (bone tree, undirected) from a vertex's dominant
    # bone are pruned: the A5 gate fails any such weight > 0.01 (e.g. Spine_02 on a thigh vertex).
    "max_hop_distance": 2.0,
    # Two-hop weights below this are stray share (e.g. Spine_01 on a thigh vertex) and are pruned
    # too: they cost millimetres of non-adjacent displacement in the A5 isolated-pose test.
    "two_hop_min_weight": 0.25,
}

# HeavyOni_v2 starting values (2.18 m, helmet sunk into a ring collar, wide pauldrons, back tanks).
HEAVY_ONI_V2_ARMOR_BOUNDS: Dict[str, float] = dict(
    DEFAULT_ARMOR_BOUNDS,
    helmet_bottom_neck_frac=0.86,
    collar_height_neck_frac=0.44,
    head_column_half_width_shoulder_frac=1.10,
    back_gear_offset_h=0.13,
    back_gear_bottom_pelvis_frac=0.95,
    chest_plate_bottom_spine_frac=0.35,
    belly_plate_bottom_spine_frac=-0.35,
    pauldron_drop_upperarm_frac=0.40,
    pauldron_min_lateral_shoulder_frac=0.85,
    metal_threshold=0.40,
    seam_band_rings=3,
)

TORSO_BONES = ("Pelvis", "Spine_01", "Spine_02", "Spine_03", "Neck_01", "Head")
HELPER_PREFIXES = ("Helper_",)


# ============================================================================================
# Pure numpy: hygiene and normalization
# ============================================================================================

def segment_distances(co: np.ndarray, heads: np.ndarray, tails: np.ndarray, chunk: int = 65536) -> np.ndarray:
    """Distance from each point ``co (n,3)`` to each bone segment ``heads/tails (b,3)`` -> ``(n,b)``."""
    co = np.asarray(co, dtype=np.float64)
    heads = np.asarray(heads, dtype=np.float64)
    tails = np.asarray(tails, dtype=np.float64)
    seg = tails - heads
    seg_len2 = np.maximum((seg * seg).sum(1), 1e-18)
    out = np.empty((len(co), len(heads)), dtype=np.float64)
    for s in range(0, len(co), chunk):
        p = co[s:s + chunk, None, :]  # (c,1,3)
        t = np.clip(((p - heads[None]) * seg[None]).sum(2) / seg_len2[None], 0.0, 1.0)
        closest = heads[None] + t[..., None] * seg[None]
        out[s:s + chunk] = np.sqrt(((p - closest) ** 2).sum(2))
    return out


def normalize_top_k(
    weights: np.ndarray,
    co: Optional[np.ndarray] = None,
    bone_heads: Optional[np.ndarray] = None,
    bone_tails: Optional[np.ndarray] = None,
    deform_mask: Optional[np.ndarray] = None,
    k: int = MAX_INFLUENCES,
    prune_threshold: float = PRUNE_THRESHOLD,
) -> Tuple[np.ndarray, Dict[str, float]]:
    """Strict Top-k zero-empty normalization.

    1. NaN / negative weights -> 0; non-deform bones (``deform_mask == False``) -> 0.
    2. Vertices with no weight left get ``1.0`` on the nearest deform bone segment
       (needs ``co``, ``bone_heads``, ``bone_tails``).
    3. Keep the ``k`` largest influences, normalize, prune those ``< prune_threshold`` while
       always keeping the largest one, normalize again (float64).

    Returns ``(weights (n,b) float64, stats)``; raises ``AssertionError`` if any invariant fails.
    """
    W = np.array(weights, dtype=np.float64, copy=True)
    if W.ndim != 2:
        raise ValueError("weights must be (n_vertices, n_bones)")
    n, b = W.shape
    if b == 0:
        raise ValueError("no bones")
    W[~np.isfinite(W)] = 0.0
    np.maximum(W, 0.0, out=W)
    if deform_mask is not None:
        deform_mask = np.asarray(deform_mask, dtype=bool)
        if deform_mask.shape != (b,):
            raise ValueError("deform_mask must have one entry per bone")
        if not deform_mask.any():
            raise ValueError("no deform bones")
        W[:, ~deform_mask] = 0.0
    else:
        deform_mask = np.ones(b, dtype=bool)

    empty = W.sum(1) <= 1e-12
    n_empty = int(empty.sum())
    if n_empty:
        if co is None or bone_heads is None or bone_tails is None:
            raise ValueError(f"{n_empty} vertices have no weights; pass co/bone_heads/bone_tails to auto-assign")
        idx = np.where(empty)[0]
        d = segment_distances(np.asarray(co)[idx], np.asarray(bone_heads)[deform_mask], np.asarray(bone_tails)[deform_mask])
        deform_idx = np.where(deform_mask)[0]
        nearest = deform_idx[d.argmin(1)]
        W[idx] = 0.0
        W[idx, nearest] = 1.0

    if b > k:
        order = np.argsort(-W, axis=1, kind="stable")
        keep = np.zeros_like(W, dtype=bool)
        np.put_along_axis(keep, order[:, :k], True, axis=1)
        W[~keep] = 0.0
    W /= W.sum(1, keepdims=True)
    top = W.argmax(1)
    small = W < prune_threshold
    small[np.arange(n), top] = False
    W[small] = 0.0
    W /= W.sum(1, keepdims=True)

    stats = weight_stats(W)
    stats["auto_assigned_empty"] = n_empty
    assert stats["zero_weight_vertices"] == 0, stats
    assert stats["max_influences"] <= k, stats
    assert stats["max_sum_error"] < SUM_TOLERANCE, stats
    return W, stats


def weight_stats(W: np.ndarray, eps: float = 0.0) -> Dict[str, float]:
    """Hygiene numbers: vertex count, zero-weight vertices, max influences, max |sum - 1|."""
    W = np.asarray(W, dtype=np.float64)
    nz = W > eps
    inf = nz.sum(1)
    sums = W.sum(1)
    return {
        "vertex_count": int(W.shape[0]),
        "zero_weight_vertices": int((inf == 0).sum()),
        "max_influences": int(inf.max()) if len(inf) else 0,
        "max_sum_error": float(np.abs(sums - 1.0).max()) if len(sums) else 0.0,
    }


def envelope_weights(co: np.ndarray, heads: np.ndarray, tails: np.ndarray, deform_mask: Optional[np.ndarray] = None,
                     scale: float = 1.0, power: float = 4.0) -> np.ndarray:
    """Deterministic fallback base weights: inverse distance^power to deform bone segments."""
    d = segment_distances(co, heads, tails)
    W = 1.0 / np.power(d + 0.01 * scale, power)
    if deform_mask is not None:
        W[:, ~np.asarray(deform_mask, dtype=bool)] = 0.0
    return W / W.sum(1, keepdims=True)


# ============================================================================================
# Pure numpy: mesh topology
# ============================================================================================

def connected_components(n: int, edges: np.ndarray) -> np.ndarray:
    """Island label per vertex (min-label propagation with pointer jumping; numpy only)."""
    labels = np.arange(n, dtype=np.int64)
    edges = np.asarray(edges, dtype=np.int64).reshape(-1, 2)
    if len(edges) == 0:
        return labels
    a, b = edges[:, 0], edges[:, 1]
    while True:
        la, lb = labels[a], labels[b]
        m = np.minimum(la, lb)
        new = labels.copy()
        np.minimum.at(new, la, m)
        np.minimum.at(new, lb, m)
        np.minimum.at(new, a, m)
        np.minimum.at(new, b, m)
        new = new[new]
        while True:
            jumped = new[new]
            if np.array_equal(jumped, new):
                break
            new = jumped
        if np.array_equal(new, labels):
            break
        labels = new
    _, compact = np.unique(labels, return_inverse=True)
    return compact


def laplacian_smooth(values: np.ndarray, edges: np.ndarray, iterations: int,
                     fixed: Optional[np.ndarray] = None, fixed_values: Optional[np.ndarray] = None) -> np.ndarray:
    """Umbrella smoothing of per-vertex values; ``fixed`` vertices are Dirichlet boundaries."""
    v = np.array(values, dtype=np.float64, copy=True)
    n = v.shape[0]
    edges = np.asarray(edges, dtype=np.int64).reshape(-1, 2)
    if len(edges) == 0 or iterations <= 0:
        return v
    deg = np.bincount(edges.ravel(), minlength=n).astype(np.float64)
    deg = deg[:, None] if v.ndim == 2 else deg
    if fixed is not None and fixed_values is None:
        fixed_values = v.copy()
    for _ in range(int(iterations)):
        acc = v.copy()
        np.add.at(acc, edges[:, 0], v[edges[:, 1]])
        np.add.at(acc, edges[:, 1], v[edges[:, 0]])
        v = acc / (deg + 1.0)
        if fixed is not None:
            v[fixed] = fixed_values[fixed]
    return v


def bone_hop_matrix(bone_names: Sequence[str], parents: Mapping[str, Optional[str]]) -> np.ndarray:
    """All-pairs hop distances on the undirected bone tree (``(b, b)`` int, large if unconnected)."""
    names = list(bone_names)
    idx = {n: i for i, n in enumerate(names)}
    nb = len(names)
    adj: List[List[int]] = [[] for _ in range(nb)]
    for child, parent in parents.items():
        if child in idx and parent in idx:
            adj[idx[child]].append(idx[parent])
            adj[idx[parent]].append(idx[child])
    hop = np.full((nb, nb), 10 ** 6, dtype=np.int64)
    for s in range(nb):
        hop[s, s] = 0
        frontier = [s]
        d = 0
        while frontier:
            d += 1
            nxt = []
            for u in frontier:
                for v in adj[u]:
                    if hop[s, v] > d:
                        hop[s, v] = d
                        nxt.append(v)
            frontier = nxt
    return hop


def prune_hop_bleed(W: np.ndarray, hop: np.ndarray, max_hop: int = 2,
                    two_hop_min_weight: float = 0.0) -> Tuple[np.ndarray, int]:
    """Zero every weight on a bone more than ``max_hop`` hops from the vertex's dominant bone, and
    exactly-two-hop weights below ``two_hop_min_weight``. Returns ``(weights, vertices changed)``;
    rows are not renormalized here."""
    W = np.array(W, dtype=np.float64, copy=True)
    dom = W.argmax(1)
    h = hop[dom]
    far = ((h > max_hop) | ((h == 2) & (W < two_hop_min_weight))) & (W > 0.0)
    far[np.arange(len(W)), dom] = False
    changed = int(far.any(1).sum())
    W[far] = 0.0
    return W, changed


def grow_mask(mask: np.ndarray, edges: np.ndarray, rings: int) -> np.ndarray:
    m = np.asarray(mask, dtype=bool).copy()
    edges = np.asarray(edges, dtype=np.int64).reshape(-1, 2)
    for _ in range(int(rings)):
        g = m.copy()
        g[edges[m[edges[:, 0]], 1]] = True
        g[edges[m[edges[:, 1]], 0]] = True
        m = g
    return m


# ============================================================================================
# Pure numpy: armor segmentation
# ============================================================================================

def _joint(joints: Mapping[str, Mapping[str, Sequence[float]]], name: str, key: str = "head") -> np.ndarray:
    if name not in joints:
        raise KeyError(f"joint {name!r} missing from rig joints")
    return np.asarray(joints[name][key], dtype=np.float64)


def segment_armor_weights(
    co: np.ndarray,
    edges: np.ndarray,
    base_weights: np.ndarray,
    bone_names: Sequence[str],
    joints: Mapping[str, Mapping[str, Sequence[float]]],
    metallic: np.ndarray,
    height_m: Optional[float] = None,
    bounds: Optional[Mapping[str, float]] = None,
    deform_mask: Optional[np.ndarray] = None,
    parents: Optional[Mapping[str, Optional[str]]] = None,
) -> Tuple[np.ndarray, Dict[str, object]]:
    """Rigid-armor segmentation + cloth smoothing + twist distribution + Top-4 normalization.

    ``parents`` (``{bone: parent}``) drives the hop-distance bleed pruning; it defaults to the
    Canonical Humanoid v1 hierarchy.

    ``co (n,3)`` world vertices, ``edges (m,2)``, ``base_weights (n,b)`` automatic weights over
    ``bone_names``, ``joints`` ``{bone: {"head": xyz, "tail": xyz}}`` (Canonical Humanoid v1),
    ``metallic (n,)`` per-vertex metallic value 0..1 (or bool mask). Returns ``(weights, report)``.
    """
    B = dict(DEFAULT_ARMOR_BOUNDS)
    if bounds:
        unknown = set(bounds) - set(B)
        if unknown:
            raise KeyError(f"unknown armor_bounds keys: {sorted(unknown)}")
        B.update({k: float(v) for k, v in bounds.items()})
    co = np.asarray(co, dtype=np.float64)
    edges = np.asarray(edges, dtype=np.int64).reshape(-1, 2)
    n = len(co)
    names = list(bone_names)
    bi = {nm: i for i, nm in enumerate(names)}
    nb = len(names)
    if base_weights.shape != (n, nb):
        raise ValueError(f"base_weights shape {base_weights.shape} != {(n, nb)}")
    if deform_mask is None:
        deform_mask = np.array([not nm.startswith("Socket_") and nm != "Root" for nm in names])
    heads = np.array([_joint(joints, nm, "head") for nm in names])
    tails = np.array([_joint(joints, nm, "tail") for nm in names])
    H = float(height_m) if height_m else float(co[:, 2].max() - co[:, 2].min())

    # Base: automatic weights restricted to the "anatomical" bones (helpers and twists get their
    # share explicitly below), empties filled from the nearest segment.
    anat = deform_mask.copy()
    for nm in names:
        if nm.startswith(HELPER_PREFIXES) or "Twist" in nm:
            anat[bi[nm]] = False
    auto = np.array(base_weights, dtype=np.float64)
    auto[:, ~anat] = 0.0
    empty = auto.sum(1) <= 1e-12
    if empty.any():
        auto[empty] = envelope_weights(co[empty], heads, tails, anat, scale=H)
    auto /= auto.sum(1, keepdims=True)

    # Metal mask, de-speckled over a few rings so rust spots on plates do not count as cloth.
    met = np.asarray(metallic, dtype=np.float64).reshape(-1)
    if met.shape[0] != n:
        raise ValueError("metallic must have one value per vertex")
    met = laplacian_smooth(met, edges, int(B["metal_smooth_iterations"]))
    metal = met > B["metal_threshold"]

    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    pelvis = _joint(joints, "Pelvis")
    sp1 = _joint(joints, "Spine_01")
    sp2 = _joint(joints, "Spine_02")
    sp3 = _joint(joints, "Spine_03")
    neck = _joint(joints, "Neck_01")
    shoulder_x = abs(_joint(joints, "UpperArm_L")[0] - sp3[0])
    chest_span = neck[2] - sp3[2]
    torso_span = sp3[2] - pelvis[2]

    helmet_bottom = neck[2] - B["helmet_bottom_neck_frac"] * chest_span
    collar_bottom = helmet_bottom - B["collar_height_neck_frac"] * chest_span
    back_gear_y = sp3[1] + B["back_gear_offset_h"] * H
    col_half = B["head_column_half_width_shoulder_frac"] * shoulder_x
    head_column = (np.abs(x - sp3[0]) <= col_half) & (y < back_gear_y)
    has_helmet = B["has_helmet"] >= 0.5 and "Helper_Helmet" in bi
    helmet = head_column & (z >= helmet_bottom) & has_helmet
    if B["helmet_includes_nonmetal"] < 0.5:
        helmet &= metal
    collar = head_column & (z >= collar_bottom) & ~helmet & has_helmet & (B["collar_height_neck_frac"] > 0)
    back_gear = (y >= back_gear_y) & (z >= B["back_gear_bottom_pelvis_frac"] * pelvis[2])
    chest_bottom = pelvis[2] + B["chest_plate_bottom_spine_frac"] * torso_span
    belly_bottom = pelvis[2] + B["belly_plate_bottom_spine_frac"] * torso_span

    dom = auto.argmax(1)
    dom_names = np.array(names, dtype=object)[dom]
    target = np.zeros((n, nb), dtype=np.float64)
    fixed = np.zeros(n, dtype=bool)
    region = np.full(n, "cloth", dtype=object)

    def assign(mask: np.ndarray, bone: str, tag: str) -> None:
        if not mask.any():
            return
        target[mask] = 0.0
        target[mask, bi[bone]] = 1.0
        fixed[mask] = True
        region[mask] = tag

    torso_dom = np.isin(dom_names, TORSO_BONES)
    side_masks = {}
    for side in ("L", "R"):
        ua_h = _joint(joints, f"UpperArm_{side}")
        ua_t = _joint(joints, f"UpperArm_{side}", "tail")
        ua_len = float(np.linalg.norm(ua_t - ua_h))
        on_side = (x - sp3[0]) * (1.0 if side == "L" else -1.0) > 0
        shoulder_dom = np.isin(dom_names, (f"Clavicle_{side}", f"UpperArm_{side}"))
        lateral = np.abs(x - sp3[0]) >= B["pauldron_min_lateral_shoulder_frac"] * shoulder_x
        high = z >= ua_h[2] - B["pauldron_drop_upperarm_frac"] * ua_len
        side_masks[side] = metal & on_side & shoulder_dom & lateral & high & ~helmet & ~back_gear
        # Clavicle-dominant metal inside the shoulder line belongs to the chest plate.
        torso_dom = torso_dom | (np.isin(dom_names, (f"Clavicle_{side}",)) & ~lateral)

    torso_metal = metal & torso_dom & ~helmet & ~collar & ~back_gear
    # Torso plates by height band between joints (proportional, no metres).
    assign(torso_metal & (z < belly_bottom), "Pelvis", "groin_plate")
    assign(torso_metal & (z >= belly_bottom) & (z < chest_bottom), "Spine_01", "belly_plate")
    assign(torso_metal & (z >= chest_bottom), "Spine_03", "chest_plate")
    # Remaining limb metal: rigid on the dominant anatomical bone.
    limb_metal = metal & ~torso_metal & ~helmet & ~collar & ~back_gear
    for j in np.unique(dom[limb_metal]) if limb_metal.any() else []:
        assign(limb_metal & (dom == j), names[j], "limb_plate")
    for side in ("L", "R"):
        if f"Helper_Pauldron_{side}" in bi:
            assign(side_masks[side], f"Helper_Pauldron_{side}", f"pauldron_{side}")
    assign(back_gear, "Spine_03", "back_gear")
    if has_helmet:
        assign(helmet, "Helper_Helmet", "helmet")
        if collar.any():
            # Spine_03 -> Neck_01 -> Helper_Helmet in two halves, so no vertex blends bones more
            # than two hops apart (Spine_03 and Helper_Helmet are three).
            t = np.clip((z[collar] - collar_bottom) / max(helmet_bottom - collar_bottom, 1e-9), 0.0, 1.0)
            lo = t < 0.5
            target[collar] = 0.0
            rows = np.where(collar)[0]
            target[rows[lo], bi["Spine_03"]] = 1.0 - 2.0 * t[lo]
            target[rows[lo], bi["Neck_01"]] = 2.0 * t[lo]
            target[rows[~lo], bi["Neck_01"]] = 2.0 - 2.0 * t[~lo]
            target[rows[~lo], bi["Helper_Helmet"]] = 2.0 * t[~lo] - 1.0
            fixed[collar] = True
            region[collar] = "collar"

    # Topological isolation: a small island (separate plate, strap, tank) that is mostly rigid
    # goes rigid as a whole on its majority bone, so no stray vertex of it stays on a limb or
    # on a neighbouring plate's bone (a plate is one piece; it cannot bend between two bones).
    islands = connected_components(n, edges)
    n_islands = int(islands.max()) + 1 if n else 0
    island_votes = 0
    if n_islands > 1:
        sizes = np.bincount(islands, minlength=n_islands)
        for isl in np.where(sizes < B["island_max_fraction"] * n)[0]:
            members = (islands == isl) & ~collar
            rigid_members = members & fixed
            if rigid_members.sum() * 2 <= members.sum():
                continue
            votes = np.bincount(target[rigid_members].argmax(1), minlength=nb)
            bone = int(votes.argmax())
            winners = rigid_members & (target.argmax(1) == bone)
            tag = str(region[winners][0])
            changed = members & ~winners
            if changed.any():
                assign(changed, names[bone], tag)
                island_votes += int(changed.sum())

    # Seam band: a couple of rings either side of every region boundary are released and smoothed.
    key = target.argmax(1) * 2 + (target.max(1) < 0.999)
    key = np.where(fixed, key, -1)
    seam_edges = key[edges[:, 0]] != key[edges[:, 1]]
    band = np.zeros(n, dtype=bool)
    band[edges[seam_edges].ravel()] = True
    band = grow_mask(band, edges, int(B["seam_band_rings"]))
    hard = fixed & ~band
    hard |= collar  # the collar gradient is authored, keep it
    W0 = np.where(fixed[:, None], target, auto)
    # Only the seam band is relaxed (Spec 4.4: 2-3 rings, 40-60 iterations). Cloth outside the band
    # keeps its automatic weights as a Dirichlet boundary too: smoothing all cloth diffused hip-level
    # thigh weights up the trunk (3-hop bleed, measured by the A5 gate).
    clamp = ~band | collar
    # Smoothing must not cross between two different rigid regions (topological isolation):
    # drop edges whose ends are both hard and on different bones.
    hard_key = np.where(hard, target.argmax(1), -1)
    cross = (hard_key[edges[:, 0]] >= 0) & (hard_key[edges[:, 1]] >= 0) & (hard_key[edges[:, 0]] != hard_key[edges[:, 1]])
    W = laplacian_smooth(W0, edges[~cross], int(B["smooth_iterations"]), fixed=clamp, fixed_values=W0)

    # Twist distribution on soft vertices: deltoid share to UpperArmTwist (high at the shoulder),
    # forearm share to ForeArmTwist (high at the wrist).
    soft = ~hard
    twist_moved = 0.0
    for side in ("L", "R"):
        for bone, tw, share, rising in (
            (f"UpperArm_{side}", f"UpperArmTwist_{side}", B["upper_twist_share"], False),
            (f"LowerArm_{side}", f"ForeArmTwist_{side}", B["fore_twist_share"], True),
        ):
            if bone not in bi or tw not in bi:
                continue
            h = _joint(joints, bone)
            tl = _joint(joints, bone, "tail")
            seg = tl - h
            t = np.clip(((co - h) @ seg) / max(float(seg @ seg), 1e-12), 0.0, 1.0)
            s = t if rising else (1.0 - t)
            frac = share * s * s * (3.0 - 2.0 * s)  # smoothstep ramp along the bone
            moved = W[:, bi[bone]] * frac * soft
            W[:, bi[bone]] -= moved
            W[:, bi[tw]] += moved
            twist_moved += float(moved.sum())

    # Head-column fade: smoothing leaks helmet/head share into the shoulder cloth; outside the
    # head column that share goes to Spine_03 (faded over head_column_fade_frac of the column).
    fade_w = max(B["head_column_fade_frac"] * col_half, 1e-9)
    fade = np.clip((np.abs(x - sp3[0]) - col_half) / fade_w + 1.0, 0.0, 1.0) * soft
    for nm in ("Helper_Helmet", "Head", "Neck_01"):
        if nm in bi and "Spine_03" in bi:
            moved = W[:, bi[nm]] * fade
            W[:, bi[nm]] -= moved
            W[:, bi["Spine_03"]] += moved

    if parents is None:
        try:
            from . import rig_builder
        except ImportError:  # loaded as a plain script
            import importlib.util
            import os
            spec = importlib.util.spec_from_file_location(
                "rig_builder", os.path.join(os.path.dirname(os.path.abspath(__file__)), "rig_builder.py"))
            rig_builder = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(rig_builder)
        canon = rig_builder.compute_canonical_layout(finger_tier="full_15bone")
        parents = {nm: canon[nm]["parent"] for nm in names if nm in canon}
    hop = bone_hop_matrix(names, parents)
    W, hop_pruned = prune_hop_bleed(W, hop, int(B["max_hop_distance"]), B["two_hop_min_weight"])

    W, stats = normalize_top_k(W, co, heads, tails, deform_mask)
    # Top-4 pruning can change the dominant bone of a near-tie vertex; prune once more if so.
    W2, again = prune_hop_bleed(W, hop, int(B["max_hop_distance"]), B["two_hop_min_weight"])
    if again:
        W, stats = normalize_top_k(W2, co, heads, tails, deform_mask)
        hop_pruned += again
    counts = {tag: int((region == tag).sum()) for tag in np.unique(region)}
    report: Dict[str, object] = dict(stats)
    report.update({
        "height_m": H,
        "metal_vertices": int(metal.sum()),
        "rigid_vertices": int(hard.sum()),
        "seam_band_vertices": int((band & fixed).sum()),
        "regions": counts,
        "islands": n_islands,
        "island_vote_vertices": island_votes,
        "twist_weight_moved": round(twist_moved, 4),
        "hop_pruned_vertices": hop_pruned,
        "bounds": B,
    })
    return W, report


# ============================================================================================
# Blender side
# ============================================================================================

def rig_joints(arm_obj) -> Dict[str, Dict[str, Tuple[float, float, float]]]:
    """``{bone: {"head", "tail"}}`` in world space from a Blender armature's rest pose."""
    mw = arm_obj.matrix_world
    return {
        b.name: {"head": tuple(mw @ b.head_local), "tail": tuple(mw @ b.tail_local)}
        for b in arm_obj.data.bones
    }


def mesh_arrays(mesh_obj) -> Tuple[np.ndarray, np.ndarray]:
    """World-space vertex coordinates ``(n,3)`` and edges ``(m,2)`` of a mesh object."""
    me = mesh_obj.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    mw = np.array(mesh_obj.matrix_world, dtype=np.float64)
    co = co @ mw[:3, :3].T + mw[:3, 3]
    edges = np.empty(len(me.edges) * 2, dtype=np.int64)
    me.edges.foreach_get("vertices", edges)
    return co, edges.reshape(-1, 2)


def read_weights(mesh_obj, bone_names: Sequence[str]) -> np.ndarray:
    names = list(bone_names)
    col = {g.index: names.index(g.name) for g in mesh_obj.vertex_groups if g.name in names}
    W = np.zeros((len(mesh_obj.data.vertices), len(names)), dtype=np.float64)
    for v in mesh_obj.data.vertices:
        for g in v.groups:
            c = col.get(g.group)
            if c is not None:
                W[v.index, c] = g.weight
    return W


def write_weights(mesh_obj, W: np.ndarray, bone_names: Sequence[str]) -> None:
    """Replace every vertex group on ``mesh_obj`` with ``W`` (zeros are not stored)."""
    names = list(bone_names)
    mesh_obj.vertex_groups.clear()
    for j, nm in enumerate(names):
        col = W[:, j]
        idx = np.nonzero(col > 0.0)[0]
        if len(idx) == 0:
            continue
        g = mesh_obj.vertex_groups.new(name=nm)
        # Batch vertices that share a weight value (rigid regions are one call).
        vals = col[idx]
        uniq, inv = np.unique(vals, return_inverse=True)
        for u_i, u in enumerate(uniq):
            g.add(idx[inv == u_i].tolist(), float(u), "REPLACE")


def vertex_metallic(mesh_obj, image_path: Optional[str] = None) -> np.ndarray:
    """Per-vertex metallic 0..1: from a metallic image sampled at the UVs, else from material
    slots (Principled ``Metallic`` default value, or a slot name containing ``metal``)."""
    import bpy

    me = mesh_obj.data
    n = len(me.vertices)
    loop_vertex = np.empty(len(me.loops), dtype=np.int64)
    me.loops.foreach_get("vertex_index", loop_vertex)
    if image_path and me.uv_layers.active is not None:
        img = bpy.data.images.load(image_path, check_existing=True)
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size
        px = np.empty(w * h * img.channels, dtype=np.float32)
        img.pixels.foreach_get(px)
        px = px.reshape(h, w, img.channels)[:, :, 0]
        uvs = np.empty(len(me.loops) * 2, dtype=np.float64)
        me.uv_layers.active.data.foreach_get("uv", uvs)
        uvs = uvs.reshape(-1, 2)
        ix = np.clip(((uvs[:, 0] % 1.0) * w).astype(int), 0, w - 1)
        iy = np.clip(((uvs[:, 1] % 1.0) * h).astype(int), 0, h - 1)
        acc = np.zeros(n)
        cnt = np.zeros(n)
        np.add.at(acc, loop_vertex, px[iy, ix])
        np.add.at(cnt, loop_vertex, 1.0)
        return acc / np.maximum(cnt, 1.0)
    slot_metal = []
    for slot in mesh_obj.material_slots:
        m = slot.material
        val = 0.0
        if m is not None:
            if "metal" in m.name.lower():
                val = 1.0
            elif m.use_nodes and m.node_tree:
                for node in m.node_tree.nodes:
                    if node.type == "BSDF_PRINCIPLED":
                        val = float(node.inputs["Metallic"].default_value)
                        break
        slot_metal.append(val)
    if not slot_metal:
        return np.zeros(n)
    poly_mat = np.empty(len(me.polygons), dtype=np.int64)
    me.polygons.foreach_get("material_index", poly_mat)
    acc = np.zeros(n)
    cnt = np.zeros(n)
    for p in me.polygons:
        val = slot_metal[min(poly_mat[p.index], len(slot_metal) - 1)]
        for vi in p.vertices:
            acc[vi] = max(acc[vi], val)
            cnt[vi] += 1
    return acc


def _armature_modifier(mesh_obj, arm_obj):
    mod = next((m for m in mesh_obj.modifiers if m.type == "ARMATURE"), None)
    if mod is None:
        mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True
    mod.use_bone_envelopes = False
    mesh_obj.parent = arm_obj
    mesh_obj.matrix_parent_inverse = arm_obj.matrix_world.inverted()
    return mod


def auto_weights(mesh_obj, arm_obj, bone_names: Sequence[str]) -> Tuple[np.ndarray, str]:
    """Bone-heat automatic weights over the anatomical bones (helpers/twists/sockets excluded),
    falling back to inverse-distance envelopes if bone heat leaves vertices empty or fails."""
    import bpy

    names = list(bone_names)
    bones = arm_obj.data.bones
    saved = {b.name: b.use_deform for b in bones}
    for b in bones:
        if b.name.startswith(HELPER_PREFIXES) or "Twist" in b.name or b.name.startswith("Socket_") or b.name == "Root":
            b.use_deform = False
    method = "ARMATURE_AUTO"
    try:
        if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
            bpy.ops.object.mode_set(mode="OBJECT")
        for o in bpy.context.selected_objects:
            o.select_set(False)
        mesh_obj.select_set(True)
        arm_obj.select_set(True)
        bpy.context.view_layer.objects.active = arm_obj
        bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        W = read_weights(mesh_obj, names)
    except RuntimeError:
        W = np.zeros((len(mesh_obj.data.vertices), len(names)))
        method = "ENVELOPE_FALLBACK"
    finally:
        for b in bones:
            b.use_deform = saved[b.name]
    co, _ = mesh_arrays(mesh_obj)
    joints = rig_joints(arm_obj)
    heads = np.array([joints[nm]["head"] for nm in names])
    tails = np.array([joints[nm]["tail"] for nm in names])
    anat = np.array([saved[nm] and not nm.startswith(HELPER_PREFIXES) and "Twist" not in nm for nm in names])
    empty = W.sum(1) <= 1e-12
    if empty.any():
        H = float(co[:, 2].max() - co[:, 2].min())
        W[empty] = envelope_weights(co[empty], heads, tails, anat, scale=H)
        if method == "ARMATURE_AUTO" and empty.mean() > 0.5:
            method = "ENVELOPE_FALLBACK"
    _armature_modifier(mesh_obj, arm_obj)
    return W, method


def bind_armored(mesh_obj, arm_obj, bounds: Optional[Mapping[str, float]] = None,
                 metallic: Optional[np.ndarray] = None, metallic_image: Optional[str] = None,
                 height_m: Optional[float] = None, base_weights: Optional[np.ndarray] = None) -> Dict[str, object]:
    """Track A3-Armor binding of ``mesh_obj`` to a Canonical Humanoid v1 ``arm_obj``.

    ``metallic`` (per-vertex array) wins over ``metallic_image`` (UV-sampled), which wins over
    material slots. Writes the final Top-4 weights and returns the segmentation report.
    """
    names = [b.name for b in arm_obj.data.bones]
    deform = np.array([b.use_deform for b in arm_obj.data.bones])
    if base_weights is None:
        base, method = auto_weights(mesh_obj, arm_obj, names)
    else:
        base, method = np.asarray(base_weights, dtype=np.float64), "PROVIDED"
        _armature_modifier(mesh_obj, arm_obj)
    co, edges = mesh_arrays(mesh_obj)
    met = metallic if metallic is not None else vertex_metallic(mesh_obj, metallic_image)
    parents = {b.name: (b.parent.name if b.parent else None) for b in arm_obj.data.bones}
    W, report = segment_armor_weights(co, edges, base, names, rig_joints(arm_obj), met,
                                      height_m=height_m, bounds=bounds, deform_mask=deform, parents=parents)
    write_weights(mesh_obj, W, names)
    report["base_method"] = method
    report.update(verify_mesh_weights(mesh_obj, arm_obj))
    return report


def transfer_template_weights(target_obj, template_obj, arm_obj, vert_mapping: str = "POLYINTERP_NEAREST") -> Dict[str, object]:
    """Track A3-Organic: copy vertex-group weights from a weighted template body, then apply the
    strict Top-4 normalization. The template must already be weighted to the same armature."""
    import bpy

    names = [b.name for b in arm_obj.data.bones]
    deform = np.array([b.use_deform for b in arm_obj.data.bones])
    target_obj.vertex_groups.clear()
    for g in template_obj.vertex_groups:
        target_obj.vertex_groups.new(name=g.name)
    mod = target_obj.modifiers.new(name="CF_WeightTransfer", type="DATA_TRANSFER")
    mod.object = template_obj
    mod.use_object_transform = True
    mod.use_vert_data = True
    mod.data_types_verts = {"VGROUP_WEIGHTS"}
    mod.vert_mapping = vert_mapping
    mod.layers_vgroup_select_src = "ALL"
    mod.layers_vgroup_select_dst = "NAME"
    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.objects.active = target_obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    W = read_weights(target_obj, names)
    co, _ = mesh_arrays(target_obj)
    joints = rig_joints(arm_obj)
    heads = np.array([joints[nm]["head"] for nm in names])
    tails = np.array([joints[nm]["tail"] for nm in names])
    W, stats = normalize_top_k(W, co, heads, tails, deform)
    write_weights(target_obj, W, names)
    _armature_modifier(target_obj, arm_obj)
    stats["base_method"] = "DATA_TRANSFER"
    stats.update(verify_mesh_weights(target_obj, arm_obj))
    return stats


def verify_mesh_weights(mesh_obj, arm_obj) -> Dict[str, object]:
    """Re-read the stored weights from Blender and measure hygiene (what the exporter will see)."""
    names = [b.name for b in arm_obj.data.bones]
    deform = {b.name: b.use_deform for b in arm_obj.data.bones}
    W = read_weights(mesh_obj, names)
    s = weight_stats(W)
    non_deform = [nm for j, nm in enumerate(names) if not deform[nm] and W[:, j].any()]
    unknown_groups = [g.name for g in mesh_obj.vertex_groups if g.name not in deform]
    return {
        "stored_zero_weight_vertices": s["zero_weight_vertices"],
        "stored_max_influences": s["max_influences"],
        "stored_max_sum_error": s["max_sum_error"],
        "non_deform_weighted": non_deform,
        "unknown_groups": unknown_groups,
    }


def apply_organic_cloth_barriers(
    weights: np.ndarray,
    co: np.ndarray,
    bone_names: Sequence[str],
    joints: Mapping[str, Mapping[str, Sequence[float]]],
) -> np.ndarray:
    """Zero out cross-seam weight leakage for coated/hooded organic characters (pure numpy).

    - Prevents ``Head`` / ``Neck_01`` from pulling chest/upper-back coat vertices below the collar.
    - Prevents ``LowerArm_*`` / ``Hand_*`` / ``UpperArm_*`` from leaking onto the coat skirt/midline.
    """
    W = np.array(weights, dtype=np.float64, copy=True)
    co = np.asarray(co, dtype=np.float64)
    b_idx = {n: i for i, n in enumerate(bone_names)}
    x_co = co[:, 0]
    z_co = co[:, 2]

    if "Neck_01" in joints:
        neck_z = float(joints["Neck_01"]["head"][2])
        head_z = float(joints["Head"]["head"][2]) if "Head" in joints else neck_z + 0.08
        if "Head" in b_idx:
            span = max(head_z - neck_z, 0.04)
            W[:, b_idx["Head"]] *= np.clip((z_co - neck_z) / span, 0.0, 1.0)
        if "Neck_01" in b_idx:
            W[:, b_idx["Neck_01"]] *= np.clip((z_co - (neck_z - 0.08)) / 0.08, 0.0, 1.0)

    if "LowerArm_L" in joints:
        la_lx = abs(float(joints["LowerArm_L"]["head"][0]))
        la_lz = float(joints["LowerArm_L"]["head"][2])
        for bn in ("LowerArm_L", "ForeArmTwist_L", "Hand_L"):
            if bn in b_idx:
                W[x_co < la_lx * 0.80, b_idx[bn]] = 0.0
        if "UpperArm_L" in b_idx and "UpperArm_L" in joints:
            ua_lx = abs(float(joints["UpperArm_L"]["head"][0]))
            mask_ua_l = (x_co < ua_lx * 0.95) | ((z_co < la_lz * 0.95) & (x_co < la_lx * 0.78))
            W[mask_ua_l, b_idx["UpperArm_L"]] = 0.0

    if "LowerArm_R" in joints:
        la_rx = abs(float(joints["LowerArm_R"]["head"][0]))
        la_rz = float(joints["LowerArm_R"]["head"][2])
        for bn in ("LowerArm_R", "ForeArmTwist_R", "Hand_R"):
            if bn in b_idx:
                W[x_co > -la_rx * 0.80, b_idx[bn]] = 0.0
        if "UpperArm_R" in b_idx and "UpperArm_R" in joints:
            ua_rx = abs(float(joints["UpperArm_R"]["head"][0]))
            mask_ua_r = (x_co > -ua_rx * 0.95) | ((z_co < la_rz * 0.95) & (x_co > -la_rx * 0.78))
            W[mask_ua_r, b_idx["UpperArm_R"]] = 0.0

    # 3D bone-segment cylinder barrier for wide poncho/chasuble characters (prevents Hand/LowerArm
    # from grabbing draped skirt/cape edges below the arm).
    H = max(
        float(joints["Head"]["head"][2]) * 1.12 if "Head" in joints else 0.0,
        float(z_co.max() - z_co.min()) if len(z_co) else 0.0,
        1.50,
    )
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        for bn, r_max, x_frac in (
            (f"Hand_{side}", 0.095 * H, 0.88),
            (f"LowerArm_{side}", 0.105 * H, 0.90),
            (f"UpperArm_{side}", 0.135 * H, 0.85),
        ):
            if bn in b_idx and bn in joints and "tail" in joints[bn]:
                a = np.asarray(joints[bn]["head"], dtype=np.float64)
                b = np.asarray(joints[bn]["tail"], dtype=np.float64)
                ab = b - a
                t = np.clip(((co - a) @ ab) / max(float(ab @ ab), 1e-8), 0.0, 1.0)
                d = np.linalg.norm(co - (a[None, :] + t[:, None] * ab[None, :]), axis=1)
                x_min = max(0.11 * H, min(abs(a[0]) * x_frac, abs(a[0]) - 0.045 * H))
                x_ok = (sgn * x_co) >= x_min
                W[(d > r_max) | (~x_ok), b_idx[bn]] = 0.0

    # Prevent Thigh/Calf from climbing above pelvis onto wide poncho/robe torso
    if "Pelvis" in joints:
        pel_z = float(joints["Pelvis"]["head"][2])
        thigh_gate = np.clip(((pel_z + 0.03 * H) - z_co) / (0.06 * H), 0.0, 1.0)
        calf_gate = np.clip(((pel_z - 0.12 * H) - z_co) / (0.06 * H), 0.0, 1.0)
        for bn in ("Thigh_L", "Thigh_R"):
            if bn in b_idx:
                W[:, b_idx[bn]] *= thigh_gate
        for bn in ("Calf_L", "Calf_R", "Foot_L", "Foot_R", "Toe_L", "Toe_R"):
            if bn in b_idx:
                W[:, b_idx[bn]] *= calf_gate

    # Refill any vertices emptied by barriers onto torso/pelvis so normalize_top_k
    # never re-assigns them back to LowerArm/Hand via envelope_weights.
    empty = W.sum(axis=1) <= 1e-8
    if np.any(empty) and ("Pelvis" in joints or "Spine_02" in joints):
        pel_z_f = float(joints["Pelvis"]["head"][2]) if "Pelvis" in joints else 0.53 * H
        sp2_z_f = float(joints["Spine_02"]["head"][2]) if "Spine_02" in joints else 0.65 * H
        for vi in np.flatnonzero(empty):
            zv = z_co[vi]
            if zv >= sp2_z_f and "Spine_02" in b_idx:
                W[vi, b_idx["Spine_02"]] = 1.0
            elif zv >= pel_z_f and "Spine_01" in b_idx:
                W[vi, b_idx["Spine_01"]] = 1.0
            elif "Pelvis" in b_idx:
                W[vi, b_idx["Pelvis"]] = 1.0

    return W


def audit_anatomical_weights(
    weights: np.ndarray,
    co: np.ndarray,
    bone_names: Sequence[str],
    joints: Mapping[str, Mapping[str, Sequence[float]]],
    *,
    allow_helper_helmet: bool = False,
) -> Dict[str, object]:
    """Anatomical sanity gate catching cross-seam weight leakage (pure numpy)."""
    W = np.asarray(weights, dtype=np.float64)
    co = np.asarray(co, dtype=np.float64)
    b_idx = {n: i for i, n in enumerate(bone_names)}
    row_sum = W.sum(axis=1)
    has_w = row_sum > 1e-9
    dom = np.argmax(W, axis=1)
    z_co = co[:, 2]
    x_co = co[:, 0]

    neck_z = float(joints["Neck_01"]["head"][2]) if "Neck_01" in joints else 1.50
    counts: Dict[str, int] = {
        "helper_helmet_chest_leak": 0,
        "head_below_collar_leak": 0,
        "forearm_L_midline_leak": 0,
        "forearm_R_midline_leak": 0,
    }
    if not allow_helper_helmet and "Helper_Helmet" in b_idx:
        counts["helper_helmet_chest_leak"] = int(
            np.sum(has_w & (dom == b_idx["Helper_Helmet"]) & (z_co < neck_z))
        )
    if "Head" in b_idx:
        counts["head_below_collar_leak"] = int(
            np.sum(has_w & (dom == b_idx["Head"]) & (z_co < neck_z - 0.04))
        )
    for side, key, op in (("L", "forearm_L_midline_leak", "lt"), ("R", "forearm_R_midline_leak", "gt")):
        fa_ids = [b_idx[bn] for bn in (f"LowerArm_{side}", f"ForeArmTwist_{side}", f"Hand_{side}") if bn in b_idx]
        if fa_ids:
            is_fa = np.isin(dom, fa_ids)
            cross = (x_co < 0.10) if op == "lt" else (x_co > -0.10)
            counts[key] = int(np.sum(has_w & is_fa & cross))

    issues = [f"{k}={v}" for k, v in counts.items() if v > 0]
    return {"passed": len(issues) == 0, "counts": counts, "issues": issues}


def bind_organic_cloth(mesh_obj, arm_obj, smooth_repeat: int = 4) -> Dict[str, object]:
    """Bind a hooded/coated organic character with anatomical X/Z barriers + smoothing."""
    import bpy

    for b in arm_obj.data.bones:
        if (
            b.name.startswith("Helper_")
            or "Twist" in b.name
            or b.name.startswith("Socket_")
        ):
            b.use_deform = False

    names = [b.name for b in arm_obj.data.bones]
    deform = np.array([b.use_deform for b in arm_obj.data.bones])
    W, method = auto_weights(mesh_obj, arm_obj, names)
    co, _ = mesh_arrays(mesh_obj)
    joints = rig_joints(arm_obj)
    heads = np.array([joints[nm]["head"] for nm in names])
    tails = np.array([joints[nm]["tail"] for nm in names])

    W = apply_organic_cloth_barriers(W, co, names, joints)
    W, stats = normalize_top_k(W, co, heads, tails, deform)
    write_weights(mesh_obj, W, names)

    if smooth_repeat > 0:
        if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
            bpy.ops.object.mode_set(mode="OBJECT")
        for o in bpy.context.selected_objects:
            o.select_set(False)
        mesh_obj.select_set(True)
        bpy.context.view_layer.objects.active = mesh_obj
        bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
        bpy.ops.object.vertex_group_smooth(group_select_mode="ALL", factor=0.5, repeat=smooth_repeat, expand=0.0)
        bpy.ops.object.mode_set(mode="OBJECT")
        W_sm = apply_organic_cloth_barriers(read_weights(mesh_obj, names), co, names, joints)
        W, stats = normalize_top_k(W_sm, co, heads, tails, deform)
        write_weights(mesh_obj, W, names)

    audit = audit_anatomical_weights(W, co, names, joints, allow_helper_helmet=False)
    stats["base_method"] = method
    stats["anatomical_audit"] = audit
    stats.update(verify_mesh_weights(mesh_obj, arm_obj))
    return stats


def _deg(rad: float) -> float:
    return math.degrees(rad)
