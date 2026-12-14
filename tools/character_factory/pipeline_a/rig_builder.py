"""Station A4: Canonical Humanoid v1 rig builder (Blender 5.2.3 LTS, headless safe).

The joint layout is pure Python (no ``bpy``) so it can be unit tested and reused by the engine
adapters; only :func:`build_canonical_rig`, :func:`validate_rig` and :func:`conform_to_canonical_apose`
need Blender.

Conventions (Spec section 3.2):

* Blender world: character faces ``-Y``, ``+Z`` up, character's left is ``+X``.
* Bind pose: A-Pose, upper arm and forearm at ``-42`` degrees in the frontal plane
  (allowed ``-40 .. -45``), elbows bent back and knees bent forward by ``4`` degrees
  (allowed ``3 .. 5``) so two-bone IK pole vectors never flip.
* Bone axes: ``+Y`` along the bone (head to tail), ``+X`` the main flex hinge,
  ``+Z`` forward for trunk and limbs, palm normal for hands and fingers.
* Twist bones are parallel children (``UpperArmTwist_X`` under ``UpperArm_X``, ``ForeArmTwist_X``
  under ``LowerArm_X``), never in line between ``UpperArm`` and ``LowerArm``.
* Armature object transform is identity: ``scale=(1,1,1)``, ``rot=(0,0,0)``, ``loc=(0,0,0)``.

Every length comes from the character height ``H`` and proportions (or measured landmarks), never
absolute metres, so the same code fits ``HeavyOni_v2`` (2.18 m) and an ordinary 1.75 m humanoid.
"""

from __future__ import annotations

import math
from collections import OrderedDict
from typing import Dict, Iterable, List, Mapping, Optional, Sequence, Tuple

Vec3 = Tuple[float, float, float]

RIG_ID = "canonical_humanoid_v1"
FINGER_TIERS = ("none", "mitten_2bone", "full_15bone")

A_POSE_DEG = -42.0
A_POSE_RANGE_DEG = (-45.0, -40.0)
PREBEND_DEG = 4.0
PREBEND_RANGE_DEG = (3.0, 5.0)

SIDES = ("L", "R")
FORWARD: Vec3 = (0.0, -1.0, 0.0)
UP: Vec3 = (0.0, 0.0, 1.0)

# Proportions as fractions of the character height H (feet at z=0). Lateral values are scaled
# together by ``lateral_scale`` when fitting to a mesh's arm span.
DEFAULT_PROPORTIONS: Dict[str, float] = {
    "pelvis_z": 0.520,
    "spine_01_z": 0.560,
    "spine_02_z": 0.630,
    "spine_03_z": 0.700,
    "neck_z": 0.815,
    "head_z": 0.860,
    "head_top_z": 0.990,
    "clavicle_x": 0.012,
    "clavicle_z": 0.800,
    "clavicle_y": -0.010,
    "shoulder_x": 0.105,
    "shoulder_z": 0.795,
    "upper_arm_len": 0.172,
    "forearm_len": 0.155,
    "hand_len": 0.100,
    "hip_x": 0.055,
    "thigh_len": 0.245,
    "calf_len": 0.245,
    "ankle_z": 0.045,
    "foot_len": 0.105,
    "toe_len": 0.050,
    "ball_z": 0.012,
    "eye_forward": 0.055,
    "back_offset": 0.075,
}

CANONICAL_CORE_BONES: Tuple[str, ...] = (
    "Root", "Pelvis", "Spine_01", "Spine_02", "Spine_03", "Neck_01", "Head",
    "Helper_Helmet", "Socket_Helmet", "Socket_EyeAnchor", "Socket_Back", "Socket_Cape",
    "Clavicle_L", "Helper_Pauldron_L", "Socket_Pauldron_L", "UpperArm_L", "UpperArmTwist_L",
    "LowerArm_L", "ForeArmTwist_L", "Hand_L", "Socket_Weapon_L",
    "Clavicle_R", "Helper_Pauldron_R", "Socket_Pauldron_R", "UpperArm_R", "UpperArmTwist_R",
    "LowerArm_R", "ForeArmTwist_R", "Hand_R", "Socket_Weapon_R",
    "Thigh_L", "Calf_L", "Foot_L", "Toe_L",
    "Thigh_R", "Calf_R", "Foot_R", "Toe_R",
)

FULL_FINGERS = ("Thumb", "Index", "Middle", "Ring", "Pinky")
MITTEN_FINGERS = ("Thumb", "Fingers")

# Driver defaults written into manifest_v2 (twist_drivers / helper_drivers) and mirrored 1:1 by
# CharacterFactory.Unity.PostAnimatorRigDriver.
TWIST_DRIVERS: Tuple[Dict[str, object], ...] = tuple(
    d
    for side in SIDES
    for d in (
        {"bone": f"ForeArmTwist_{side}", "source": f"Hand_{side}", "axis_from": f"LowerArm_{side}",
         "mode": "twist", "weight": 0.60},
        {"bone": f"UpperArmTwist_{side}", "source": f"UpperArm_{side}", "axis_from": f"UpperArm_{side}",
         "mode": "twist", "weight": -0.55},
    )
)
HELPER_DRIVERS: Tuple[Dict[str, object], ...] = (
    {"bone": "Helper_Pauldron_L", "source": "UpperArm_L", "mode": "swing", "weight": 0.45,
     "twist_weight": 0.0, "max_angle_deg": 35.0},
    {"bone": "Helper_Pauldron_R", "source": "UpperArm_R", "mode": "swing", "weight": 0.45,
     "twist_weight": 0.0, "max_angle_deg": 35.0},
    {"bone": "Helper_Helmet", "source": "Head", "relative_to": "Spine_03", "mode": "follow",
     "weight": 0.40, "max_angle_deg": 30.0},
)


# --------------------------------------------------------------------------------------------
# Small vector helpers (pure Python so this module imports anywhere).
# --------------------------------------------------------------------------------------------

def _add(a: Sequence[float], b: Sequence[float]) -> Vec3:
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def _sub(a: Sequence[float], b: Sequence[float]) -> Vec3:
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def _mul(a: Sequence[float], s: float) -> Vec3:
    return (a[0] * s, a[1] * s, a[2] * s)


def _dot(a: Sequence[float], b: Sequence[float]) -> float:
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def _cross(a: Sequence[float], b: Sequence[float]) -> Vec3:
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def _norm(a: Sequence[float]) -> float:
    return math.sqrt(_dot(a, a))


def _unit(a: Sequence[float]) -> Vec3:
    n = _norm(a)
    if n < 1e-12:
        raise ValueError(f"Cannot normalize zero vector {tuple(a)}")
    return (a[0] / n, a[1] / n, a[2] / n)


def _mirror(p: Sequence[float]) -> Vec3:
    return (-p[0], p[1], p[2])


def frontal_angle_deg(head: Sequence[float], tail: Sequence[float]) -> float:
    """Signed angle of a limb segment from horizontal in the frontal (XZ) plane; negative = down."""
    d = _sub(tail, head)
    return math.degrees(math.atan2(d[2], abs(d[0])))


def segment_angle_deg(a: Sequence[float], b: Sequence[float], c: Sequence[float]) -> float:
    """Bend angle at joint b between segments a->b and b->c (0 = straight)."""
    u = _unit(_sub(b, a))
    v = _unit(_sub(c, b))
    return math.degrees(math.acos(max(-1.0, min(1.0, _dot(u, v)))))


# --------------------------------------------------------------------------------------------
# Layout
# --------------------------------------------------------------------------------------------

def _bone(parent: Optional[str], head: Vec3, tail: Vec3, z_axis: Vec3, deform: bool = True) -> Dict[str, object]:
    return {"parent": parent, "head": head, "tail": tail, "z_axis": z_axis, "deform": deform}


def canonical_bone_names(finger_tier: str = "none") -> List[str]:
    if finger_tier not in FINGER_TIERS:
        raise ValueError(f"finger_tier must be one of {FINGER_TIERS}, got {finger_tier!r}")
    names = list(CANONICAL_CORE_BONES)
    for side in SIDES:
        names.extend(_finger_names(finger_tier, side))
    return names


def _finger_names(finger_tier: str, side: str) -> List[str]:
    if finger_tier == "none":
        return []
    if finger_tier == "mitten_2bone":
        return [f"{f}_01_{side}" for f in MITTEN_FINGERS]
    return [f"{f}_{i:02d}_{side}" for f in FULL_FINGERS for i in (1, 2, 3)]


def compute_canonical_layout(
    height_m: float = 1.75,
    finger_tier: str = "none",
    arm_angle_deg: float = A_POSE_DEG,
    prebend_deg: float = PREBEND_DEG,
    proportions: Optional[Mapping[str, float]] = None,
    lateral_scale: float = 1.0,
    body_center_y: float = 0.0,
    landmarks: Optional[Mapping[str, Sequence[float]]] = None,
    arm_angle_range_deg: Tuple[float, float] = A_POSE_RANGE_DEG,
) -> "OrderedDict[str, Dict[str, object]]":
    """Return the Canonical Humanoid v1 joint layout in Blender world space (metres).

    ``landmarks`` may pin measured joints (world positions, left side; right side is mirrored
    unless ``*_R`` keys are given): ``pelvis``, ``neck``, ``head_top``, ``shoulder_L``,
    ``hip_L``, ``ankle_L``. Arm joints are always re-derived at the canonical A-Pose angle.
    """
    if finger_tier not in FINGER_TIERS:
        raise ValueError(f"finger_tier must be one of {FINGER_TIERS}, got {finger_tier!r}")
    if not (arm_angle_range_deg[0] <= arm_angle_deg <= arm_angle_range_deg[1]):
        raise ValueError(f"arm_angle_deg {arm_angle_deg} outside canonical A-Pose window {arm_angle_range_deg}")
    if not (PREBEND_RANGE_DEG[0] <= prebend_deg <= PREBEND_RANGE_DEG[1]):
        raise ValueError(f"prebend_deg {prebend_deg} outside {PREBEND_RANGE_DEG}")
    if height_m <= 0.2:
        raise ValueError(f"height_m {height_m} is not a humanoid height")

    P = dict(DEFAULT_PROPORTIONS)
    if proportions:
        unknown = set(proportions) - set(P)
        if unknown:
            raise KeyError(f"Unknown proportion keys: {sorted(unknown)}")
        P.update({k: float(v) for k, v in proportions.items()})
    H = float(height_m)
    ls = float(lateral_scale)
    lm = {k: tuple(float(c) for c in v) for k, v in (landmarks or {}).items()}
    cy = float(body_center_y)

    def z(key: str) -> float:
        return P[key] * H

    pelvis = lm.get("pelvis", (0.0, cy, z("pelvis_z")))
    neck = lm.get("neck", (0.0, cy, z("neck_z")))
    head_top = lm.get("head_top", (0.0, cy, z("head_top_z")))
    # Spine joints spaced between pelvis and neck at the default ratios.
    span = neck[2] - pelvis[2]
    def spine_z(key: str) -> float:
        return pelvis[2] + span * (P[key] - P["pelvis_z"]) / (P["neck_z"] - P["pelvis_z"])
    spine_01 = (0.0, cy, spine_z("spine_01_z"))
    spine_02 = (0.0, cy, spine_z("spine_02_z"))
    spine_03 = (0.0, cy, spine_z("spine_03_z"))
    head = (0.0, neck[1], neck[2] + (P["head_z"] - P["neck_z"]) * H)
    head_tail = (0.0, head[1], head_top[2] - 0.01 * H)

    L: "OrderedDict[str, Dict[str, object]]" = OrderedDict()
    L["Root"] = _bone(None, (0.0, 0.0, 0.0), (0.0, 0.0, 0.10 * H), FORWARD, deform=False)
    L["Pelvis"] = _bone("Root", pelvis, spine_01, FORWARD)
    L["Spine_01"] = _bone("Pelvis", spine_01, spine_02, FORWARD)
    L["Spine_02"] = _bone("Spine_01", spine_02, spine_03, FORWARD)
    L["Spine_03"] = _bone("Spine_02", spine_03, neck, FORWARD)
    L["Neck_01"] = _bone("Spine_03", neck, head, FORWARD)
    L["Head"] = _bone("Neck_01", head, head_tail, FORWARD)
    L["Helper_Helmet"] = _bone("Head", head, _add(head, (0.0, 0.0, 0.6 * (head_tail[2] - head[2]))), FORWARD)
    L["Socket_Helmet"] = _bone("Helper_Helmet", head_tail, _add(head_tail, (0.0, 0.0, 0.04 * H)), FORWARD, deform=False)
    eye = (0.0, head[1] - P["eye_forward"] * H, head[2] + 0.45 * (head_tail[2] - head[2]))
    L["Socket_EyeAnchor"] = _bone("Head", eye, _add(eye, (0.0, 0.0, 0.03 * H)), FORWARD, deform=False)
    back = (0.0, spine_03[1] + P["back_offset"] * H, spine_03[2] + 0.3 * (neck[2] - spine_03[2]))
    L["Socket_Back"] = _bone("Spine_03", back, _add(back, (0.0, 0.0, 0.05 * H)), FORWARD, deform=False)
    cape = (0.0, spine_03[1] + 0.8 * P["back_offset"] * H, neck[2] - 0.01 * H)
    L["Socket_Cape"] = _bone("Spine_03", cape, _add(cape, (0.0, 0.0, 0.05 * H)), FORWARD, deform=False)

    a = math.radians(arm_angle_deg)
    half_bend = math.radians(prebend_deg) / 2.0
    for side in SIDES:
        sgn = 1.0 if side == "L" else -1.0
        def side_pt(p: Sequence[float]) -> Vec3:
            return (p[0], p[1], p[2]) if side == "L" else _mirror(p)

        clav_head = side_pt((P["clavicle_x"] * H * ls, cy + P["clavicle_y"] * H, P["clavicle_z"] * H))
        shoulder_key = f"shoulder_{side}"
        if shoulder_key in lm:
            shoulder = lm[shoulder_key]
        elif "shoulder_L" in lm:
            shoulder = side_pt(lm["shoulder_L"])
        else:
            shoulder = side_pt((P["shoulder_x"] * H * ls, cy, P["shoulder_z"] * H))
        # Arm line at the A-Pose angle in the frontal plane; elbow pushed back (+Y) for the pre-bend.
        d = (sgn * math.cos(a), 0.0, math.sin(a))
        back_dir = (0.0, 1.0, 0.0)
        l1 = P["upper_arm_len"] * H * ls
        l2 = P["forearm_len"] * H * ls
        l3 = P["hand_len"] * H * ls
        elbow = _add(shoulder, _mul(_add(_mul(d, math.cos(half_bend)), _mul(back_dir, math.sin(half_bend))), l1))
        wrist = _add(elbow, _mul(_add(_mul(d, math.cos(half_bend)), _mul(back_dir, -math.sin(half_bend))), l2))
        hand_tip = _add(wrist, _mul(d, l3))
        palm_normal = (-sgn, 0.0, 0.0)  # A-Pose palms face the thighs (medial)
        # Project palm normal perpendicular to the hand axis.
        pn = _unit(_sub(palm_normal, _mul(d, _dot(palm_normal, d))))

        L[f"Clavicle_{side}"] = _bone("Spine_03", clav_head, shoulder, FORWARD)
        L[f"Helper_Pauldron_{side}"] = _bone(f"Clavicle_{side}", shoulder, _add(shoulder, _mul(_sub(elbow, shoulder), 0.45)), FORWARD)
        sock_p = _add(shoulder, (0.0, 0.0, 0.045 * H))
        L[f"Socket_Pauldron_{side}"] = _bone(f"Helper_Pauldron_{side}", sock_p, _add(sock_p, (0.0, 0.0, 0.04 * H)), FORWARD, deform=False)
        L[f"UpperArm_{side}"] = _bone(f"Clavicle_{side}", shoulder, elbow, FORWARD)
        L[f"UpperArmTwist_{side}"] = _bone(f"UpperArm_{side}", shoulder, _add(shoulder, _mul(_sub(elbow, shoulder), 0.5)), FORWARD)
        L[f"LowerArm_{side}"] = _bone(f"UpperArm_{side}", elbow, wrist, FORWARD)
        L[f"ForeArmTwist_{side}"] = _bone(f"LowerArm_{side}", _add(elbow, _mul(_sub(wrist, elbow), 0.5)), wrist, FORWARD)
        L[f"Hand_{side}"] = _bone(f"LowerArm_{side}", wrist, hand_tip, pn)
        grip = _add(_add(wrist, _mul(d, 0.45 * l3)), _mul(pn, 0.02 * H))
        L[f"Socket_Weapon_{side}"] = _bone(f"Hand_{side}", grip, _add(grip, _mul(d, 0.04 * H)), pn, deform=False)
        _add_fingers(L, finger_tier, side, wrist, d, pn, l3, H)

        # Legs: knee pushed forward (-Y) for the pre-bend.
        hip_key = f"hip_{side}"
        if hip_key in lm:
            hip = lm[hip_key]
        elif "hip_L" in lm:
            hip = side_pt(lm["hip_L"])
        else:
            hip = side_pt((P["hip_x"] * H * ls, cy, pelvis[2] - 0.02 * H))
        ankle_key = f"ankle_{side}"
        if ankle_key in lm:
            ankle = lm[ankle_key]
        elif "ankle_L" in lm:
            ankle = side_pt(lm["ankle_L"])
        else:
            ankle = (hip[0] + sgn * 0.01 * H, cy, P["ankle_z"] * H)
        leg = _sub(ankle, hip)
        leg_len = _norm(leg)
        leg_d = _unit(leg)
        fwd_perp = _unit(_sub(FORWARD, _mul(leg_d, _dot(FORWARD, leg_d))))
        t_ratio = P["thigh_len"] / (P["thigh_len"] + P["calf_len"])
        # Place the knee so the bend at the knee is prebend_deg (small-angle solve on the chord).
        l_th = leg_len * t_ratio
        l_ca = leg_len - l_th
        # Offset h so atan(h/l_th) + atan(h/l_ca) = prebend.
        target = math.radians(prebend_deg)
        lo_h, hi_h = 0.0, 0.2 * leg_len
        for _ in range(60):
            mid = 0.5 * (lo_h + hi_h)
            if math.atan2(mid, l_th) + math.atan2(mid, l_ca) < target:
                lo_h = mid
            else:
                hi_h = mid
        knee = _add(_add(hip, _mul(leg_d, l_th)), _mul(fwd_perp, 0.5 * (lo_h + hi_h)))
        ball = (ankle[0], ankle[1] - P["foot_len"] * H, P["ball_z"] * H)
        toe_tip = (ball[0], ball[1] - P["toe_len"] * H, P["ball_z"] * H)
        L[f"Thigh_{side}"] = _bone("Pelvis", hip, knee, FORWARD)
        L[f"Calf_{side}"] = _bone(f"Thigh_{side}", knee, ankle, FORWARD)
        L[f"Foot_{side}"] = _bone(f"Calf_{side}", ankle, ball, UP)
        L[f"Toe_{side}"] = _bone(f"Foot_{side}", ball, toe_tip, UP)

    # Keep the declared order stable: core bones first, then fingers.
    ordered: "OrderedDict[str, Dict[str, object]]" = OrderedDict()
    for name in canonical_bone_names(finger_tier):
        ordered[name] = L[name]
    return ordered


def _add_fingers(L, finger_tier: str, side: str, wrist: Vec3, d: Vec3, pn: Vec3, hand_len: float, H: float) -> None:
    if finger_tier == "none":
        return
    sgn = 1.0 if side == "L" else -1.0
    across = _unit(_cross(d, pn))  # across the palm (thumb side is forward, -Y)
    if across[1] > 0:
        across = _mul(across, -1.0)
    knuckle = _add(wrist, _mul(d, 0.55 * hand_len))
    if finger_tier == "mitten_2bone":
        thumb_base = _add(_add(wrist, _mul(d, 0.20 * hand_len)), _mul(across, 0.30 * hand_len))
        thumb_dir = _unit(_add(_mul(d, 0.6), _mul(across, 0.8)))
        L[f"Thumb_01_{side}"] = _bone(f"Hand_{side}", thumb_base, _add(thumb_base, _mul(thumb_dir, 0.40 * hand_len)), pn)
        L[f"Fingers_01_{side}"] = _bone(f"Hand_{side}", knuckle, _add(knuckle, _mul(d, 0.45 * hand_len)), pn)
        return
    spread = {"Index": 0.36, "Middle": 0.12, "Ring": -0.12, "Pinky": -0.34}
    lengths = {"Thumb": 0.42, "Index": 0.40, "Middle": 0.45, "Ring": 0.42, "Pinky": 0.34}
    for finger in FULL_FINGERS:
        seg = lengths[finger] * hand_len / 3.0
        if finger == "Thumb":
            base = _add(_add(wrist, _mul(d, 0.18 * hand_len)), _mul(across, 0.32 * hand_len))
            fdir = _unit(_add(_mul(d, 0.6), _mul(across, 0.8)))
        else:
            base = _add(knuckle, _mul(across, spread[finger] * hand_len))
            fdir = d
        parent = f"Hand_{side}"
        head = base
        for i in (1, 2, 3):
            tail = _add(head, _mul(fdir, seg))
            name = f"{finger}_{i:02d}_{side}"
            L[name] = _bone(parent, head, tail, pn)
            parent, head = name, tail
    _ = (sgn, H)


def fit_layout_params_from_vertices(co, arm_angle_deg: float = A_POSE_DEG) -> Dict[str, float]:
    """Proportional auto-fit from a mesh's world vertices (``numpy`` array ``(n, 3)``).

    Returns ``height_m``, ``lateral_scale`` (from the A-Pose arm span) and ``body_center_y``
    (median front/back midpoint of the central column at pelvis height). Feet are assumed at the
    mesh's minimum z; the result is relative to the measured height, so it fits any humanoid.
    """
    import numpy as np

    co = np.asarray(co, dtype=np.float64)
    if co.ndim != 2 or co.shape[1] != 3 or len(co) < 8:
        raise ValueError("co must be an (n, 3) array with at least 8 vertices")
    zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
    H = zmax - zmin
    P = DEFAULT_PROPORTIONS
    a = math.radians(arm_angle_deg)
    arm_reach = (P["upper_arm_len"] + P["forearm_len"] + P["hand_len"]) * math.cos(a)
    predicted_half_span = (P["shoulder_x"] + arm_reach) * H
    measured_half_span = 0.5 * float(np.percentile(co[:, 0], 99.8) - np.percentile(co[:, 0], 0.2))
    lateral = max(0.7, min(1.5, measured_half_span / max(predicted_half_span, 1e-6)))
    zp = zmin + P["pelvis_z"] * H
    band = co[(np.abs(co[:, 2] - zp) < 0.03 * H) & (np.abs(co[:, 0]) < 0.06 * H)]
    if len(band) >= 4:
        y_front = float(np.percentile(band[:, 1], 3))
        y_back = float(np.percentile(band[:, 1], 97))
        cy = 0.5 * (y_front + y_back)
    else:
        cy = float(np.median(co[:, 1]))
    return {"height_m": H, "lateral_scale": lateral, "body_center_y": cy, "z_offset": zmin}


def layout_report(layout: Mapping[str, Mapping[str, object]]) -> Dict[str, object]:
    """Measure the canonical pose invariants of a layout (pure Python)."""
    rep: Dict[str, object] = {"arm_angle_deg": {}, "forearm_angle_deg": {}, "elbow_prebend_deg": {}, "knee_prebend_deg": {}}
    for side in SIDES:
        ua, la, hd = layout[f"UpperArm_{side}"], layout[f"LowerArm_{side}"], layout[f"Hand_{side}"]
        rep["arm_angle_deg"][side] = frontal_angle_deg(ua["head"], ua["tail"])
        rep["forearm_angle_deg"][side] = frontal_angle_deg(la["head"], la["tail"])
        rep["elbow_prebend_deg"][side] = segment_angle_deg(ua["head"], la["head"], hd["head"])
        th, ca = layout[f"Thigh_{side}"], layout[f"Calf_{side}"]
        rep["knee_prebend_deg"][side] = segment_angle_deg(th["head"], ca["head"], ca["tail"])
        # Elbow must point back (+Y), knee forward (-Y), relative to the straight chord.
        mid_arm = _mul(_add(ua["head"], hd["head"]), 0.5)
        mid_leg = _mul(_add(th["head"], ca["tail"]), 0.5)
        rep.setdefault("elbow_points_back", {})[side] = la["head"][1] > mid_arm[1]
        rep.setdefault("knee_points_forward", {})[side] = ca["head"][1] < mid_leg[1]
    return rep


def driver_tables() -> Dict[str, List[Dict[str, object]]]:
    """``twist_drivers`` / ``helper_drivers`` blocks for manifest_v2 (plain dicts)."""
    return {"twist_drivers": [dict(d) for d in TWIST_DRIVERS], "helper_drivers": [dict(d) for d in HELPER_DRIVERS]}


def socket_table(layout: Mapping[str, Mapping[str, object]]) -> List[Dict[str, object]]:
    """``sockets`` block for manifest_v2: name, parent bone and rest head position."""
    return [
        {"name": n, "parent": b["parent"], "position": [round(c, 5) for c in b["head"]]}
        for n, b in layout.items() if n.startswith("Socket_")
    ]


# --------------------------------------------------------------------------------------------
# Blender side
# --------------------------------------------------------------------------------------------

def build_canonical_rig(
    name: str = "Canonical_Armature",
    layout: Optional[Mapping[str, Mapping[str, object]]] = None,
    finger_tier: str = "none",
    height_m: float = 1.75,
    collection=None,
    fit_mesh=None,
    **layout_kwargs,
):
    """Create the Canonical Humanoid v1 armature in the current Blender scene and return it.

    Pass ``layout`` directly, or let it be computed from ``height_m`` / ``layout_kwargs``. If
    ``fit_mesh`` (a mesh object) is given, height, lateral scale and body centre are fitted to its
    world vertices first (feet must be at z=0).
    """
    import bpy
    import numpy as np
    from mathutils import Vector

    if layout is None:
        if fit_mesh is not None:
            n = len(fit_mesh.data.vertices)
            co = np.empty(n * 3, dtype=np.float32)
            fit_mesh.data.vertices.foreach_get("co", co)
            co = co.reshape(-1, 3).astype(np.float64)
            mw = np.array(fit_mesh.matrix_world, dtype=np.float64)
            co = co @ mw[:3, :3].T + mw[:3, 3]
            fit = fit_layout_params_from_vertices(co, layout_kwargs.get("arm_angle_deg", A_POSE_DEG))
            height_m = fit["height_m"]
            layout_kwargs.setdefault("lateral_scale", fit["lateral_scale"])
            layout_kwargs.setdefault("body_center_y", fit["body_center_y"])
        layout = compute_canonical_layout(height_m=height_m, finger_tier=finger_tier, **layout_kwargs)

    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    arm_data = bpy.data.armatures.new(name)
    arm_obj = bpy.data.objects.new(name, arm_data)
    (collection or bpy.context.scene.collection).objects.link(arm_obj)
    arm_obj.location = (0.0, 0.0, 0.0)
    arm_obj.rotation_mode = "XYZ"
    arm_obj.rotation_euler = (0.0, 0.0, 0.0)
    arm_obj.scale = (1.0, 1.0, 1.0)
    arm_obj.show_in_front = True
    arm_obj["canonical_rig"] = RIG_ID
    arm_obj["finger_tier"] = finger_tier

    for o in bpy.context.selected_objects:
        o.select_set(False)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones
    for bname, spec in layout.items():
        b = eb.new(bname)
        b.head = Vector(spec["head"])
        b.tail = Vector(spec["tail"])
        b.align_roll(Vector(spec["z_axis"]))
        b.use_deform = bool(spec["deform"])
        b.use_connect = False
    for bname, spec in layout.items():
        if spec["parent"]:
            eb[bname].parent = eb[spec["parent"]]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return arm_obj


def fit_native_apose_layout(
    mesh_obj,
    finger_tier: str = "none",
    height_m: Optional[float] = None,
) -> Tuple["OrderedDict[str, Dict[str, object]]", Dict[str, object]]:
    """Measure the mesh's true 3D arm+hand centerline and return a Canonical Humanoid v1 layout
    fitted to the sculpted native A-Pose (e.g. -65..-72 deg) with zero mesh deformation.
    """
    from collections import deque
    import numpy as np

    me = mesh_obj.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3).astype(np.float64)
    mw = np.array(mesh_obj.matrix_world, dtype=np.float64)
    co = co @ mw[:3, :3].T + mw[:3, 3]

    adj: List[List[int]] = [[] for _ in range(n)]
    edges_arr = np.empty(len(me.edges) * 2, dtype=np.int64)
    me.edges.foreach_get("vertices", edges_arr)
    for u0, v0 in edges_arr.reshape(-1, 2):
        ui, vi = int(u0), int(v0)
        adj[ui].append(vi)
        adj[vi].append(ui)

    zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
    h_meas = zmax - zmin
    h_use = float(height_m) if height_m is not None else h_meas
    _ = h_use

    zp = zmin + 0.52 * h_meas
    band = co[(np.abs(co[:, 2] - zp) < 0.03 * h_meas) & (np.abs(co[:, 0]) < 0.06 * h_meas)]
    if len(band) >= 4:
        cy = 0.5 * (float(np.percentile(band[:, 1], 3)) + float(np.percentile(band[:, 1], 97)))
    else:
        cy = float(np.median(co[:, 1]))

    sides_raw: Dict[str, Dict[str, np.ndarray]] = {}
    for side in SIDES:
        sgn = 1.0 if side == "L" else -1.0
        u = sgn * co[:, 0]

        z_sh = zmin + 0.795 * h_meas
        sh_sl = co[(np.abs(co[:, 2] - z_sh) < 0.025 * h_meas) & (u > 0.05 * h_meas)]
        u_delt = float(np.percentile(sgn * sh_sl[:, 0], 92)) if len(sh_sl) >= 8 else 0.15 * h_meas
        sx = max(0.098 * h_meas, min(0.118 * h_meas, u_delt - 0.060 * h_meas))
        sy = float(np.median(sh_sl[:, 1])) if len(sh_sl) >= 8 else cy
        sh_pt = np.array([sgn * sx, sy, z_sh], dtype=np.float64)

        cand = np.where((co[:, 2] >= zmin + 0.35 * h_meas) & (co[:, 2] <= zmin + 0.78 * h_meas))[0]
        if len(cand) == 0:
            raise RuntimeError(f"No arm/hand candidate vertices found for side {side}")
        seed = int(cand[np.argmax(sgn * co[cand, 0])])

        vis = np.zeros(n, dtype=bool)
        q: deque[int] = deque([seed])
        vis[seed] = True
        seg = sh_pt - co[seed]
        seg_len2 = max(float(np.dot(seg, seg)), 1e-9)
        while q:
            cur = q.popleft()
            for nb in adj[cur]:
                if not vis[nb] and (sgn * co[nb, 0] > sx + 0.005 * h_meas) and (co[nb, 2] > zmin + 0.34 * h_meas):
                    t = max(0.0, min(1.0, float(np.dot(co[nb] - co[seed], seg)) / seg_len2))
                    d_chord = float(np.linalg.norm(co[nb] - (co[seed] + t * seg)))
                    if d_chord < 0.11 * h_meas:
                        vis[nb] = True
                        q.append(nb)

        arm_co = co[vis]
        if len(arm_co) < 16:
            raise RuntimeError(f"Arm topological BFS returned too few vertices ({len(arm_co)}) for side {side}")

        u_arm = sgn * arm_co[:, 0]
        outer_hand = arm_co[u_arm >= np.percentile(u_arm, 92)]
        tip_pt = outer_hand[outer_hand[:, 2] <= np.percentile(outer_hand[:, 2], 25)].mean(axis=0)

        axis = tip_pt - sh_pt
        l_tot = max(float(np.linalg.norm(axis)), 1e-6)
        ax_u = axis / l_tot
        proj = (arm_co - sh_pt) @ ax_u / l_tot

        el_sl = arm_co[np.abs(proj - 0.403) <= 0.06]
        if len(el_sl) >= 6:
            el_pt = 0.5 * (np.percentile(el_sl, 10, axis=0) + np.percentile(el_sl, 90, axis=0))
        else:
            el_pt = sh_pt + 0.403 * axis

        wr_sl = arm_co[np.abs(proj - 0.766) <= 0.06]
        if len(wr_sl) >= 6:
            u_wr = sgn * wr_sl[:, 0]
            wr_outer = wr_sl[u_wr >= np.percentile(u_wr, 30)]
            if len(wr_outer) >= 4:
                wr_pt = 0.5 * (np.percentile(wr_outer, 10, axis=0) + np.percentile(wr_outer, 90, axis=0))
            else:
                wr_pt = 0.5 * (np.percentile(wr_sl, 10, axis=0) + np.percentile(wr_sl, 90, axis=0))
        else:
            wr_pt = sh_pt + 0.766 * axis

        min_wr_x = abs(float(el_pt[0])) + 0.48 * max(0.0, abs(float(tip_pt[0])) - abs(float(el_pt[0])))
        if abs(float(wr_pt[0])) < min_wr_x:
            wr_pt[0] = sgn * min_wr_x

        sides_raw[side] = {"sh": sh_pt, "el": el_pt, "wr": wr_pt, "tip": tip_pt}

    def _sym(key: str) -> Tuple[Vec3, Vec3]:
        l_p = sides_raw["L"][key]
        r_p = sides_raw["R"][key]
        sx_s = 0.5 * (abs(float(l_p[0])) + abs(float(r_p[0])))
        sy_s = 0.5 * (float(l_p[1]) + float(r_p[1]))
        sz_s = 0.5 * (float(l_p[2]) + float(r_p[2]))
        return (sx_s, sy_s, sz_s), (-sx_s, sy_s, sz_s)

    sh_l, sh_r = _sym("sh")
    el_l, el_r = _sym("el")
    wr_l, wr_r = _sym("wr")
    tp_l, tp_r = _sym("tip")

    min_el_y = 0.5 * (sh_l[1] + wr_l[1]) + 0.012 * h_meas
    if el_l[1] < min_el_y:
        el_l = (el_l[0], min_el_y, el_l[2])
        el_r = (el_r[0], min_el_y, el_r[2])

    upper_arm_deg = max(-78.0, min(-28.0, frontal_angle_deg(sh_l, el_l)))
    forearm_deg = frontal_angle_deg(el_l, wr_l)
    layout = compute_canonical_layout(
        height_m=h_meas,
        finger_tier=finger_tier,
        arm_angle_deg=upper_arm_deg,
        arm_angle_range_deg=(-80.0, -25.0),
        body_center_y=cy,
        landmarks={"shoulder_L": sh_l, "shoulder_R": sh_r},
    )

    for side, sh_p, el_p, wr_p, tp_p in (
        ("L", sh_l, el_l, wr_l, tp_l),
        ("R", sh_r, el_r, wr_r, tp_r),
    ):
        sgn = 1.0 if side == "L" else -1.0
        d_h = _unit(_sub(tp_p, wr_p))
        p0 = (-sgn, 0.0, 0.0)
        pn = _unit(_sub(p0, _mul(d_h, _dot(p0, d_h))))
        hand_len = _norm(_sub(tp_p, wr_p))

        layout[f"UpperArm_{side}"] = _bone(f"Clavicle_{side}", sh_p, el_p, FORWARD)
        layout[f"Helper_Pauldron_{side}"] = _bone(
            f"Clavicle_{side}", sh_p, _add(sh_p, _mul(_sub(el_p, sh_p), 0.45)), FORWARD
        )
        layout[f"UpperArmTwist_{side}"] = _bone(
            f"UpperArm_{side}", sh_p, _add(sh_p, _mul(_sub(el_p, sh_p), 0.50)), FORWARD
        )
        layout[f"LowerArm_{side}"] = _bone(f"UpperArm_{side}", el_p, wr_p, FORWARD)
        layout[f"ForeArmTwist_{side}"] = _bone(
            f"LowerArm_{side}", _add(el_p, _mul(_sub(wr_p, el_p), 0.50)), wr_p, FORWARD
        )
        layout[f"Hand_{side}"] = _bone(f"LowerArm_{side}", wr_p, tp_p, pn)
        grip = _add(_add(wr_p, _mul(d_h, 0.45 * hand_len)), _mul(pn, 0.02 * h_meas))
        layout[f"Socket_Weapon_{side}"] = _bone(
            f"Hand_{side}", grip, _add(grip, _mul(d_h, 0.04 * h_meas)), pn, deform=False
        )
        if finger_tier != "none":
            _add_fingers(layout, finger_tier, side, wr_p, d_h, pn, hand_len, h_meas)

    info = {
        "height_m": round(h_meas, 4),
        "body_center_y": round(cy, 4),
        "measured_arm_angle_deg": round(upper_arm_deg, 2),
        "forearm_angle_deg": round(forearm_deg, 2),
        "shoulder_L": [round(c, 4) for c in sh_l],
        "elbow_L": [round(c, 4) for c in el_l],
        "wrist_L": [round(c, 4) for c in wr_l],
        "hand_tip_L": [round(c, 4) for c in tp_l],
    }
    return layout, info


def validate_rig(
    arm_obj,
    finger_tier: Optional[str] = None,
    arm_angle_range_deg: Tuple[float, float] = A_POSE_RANGE_DEG,
) -> Dict[str, object]:
    """Check a Blender armature against the Canonical Humanoid v1 contract.

    Returns a report dict with ``passed`` and ``errors`` (list of strings).
    """
    tier = finger_tier or str(arm_obj.get("finger_tier", "none"))
    bones = arm_obj.data.bones
    errors: List[str] = []
    expected = canonical_bone_names(tier)
    names = [b.name for b in bones]
    missing = [n for n in expected if n not in bones]
    extra = [n for n in names if n not in expected]
    if missing:
        errors.append(f"missing bones: {missing}")
    if extra:
        errors.append(f"unexpected bones: {extra}")

    arm_deg: Dict[str, float] = {}
    for side in SIDES:
        ua = bones.get(f"UpperArm_{side}")
        if ua is not None:
            arm_deg[side] = frontal_angle_deg(tuple(ua.head_local), tuple(ua.tail_local))
            if not (arm_angle_range_deg[0] <= arm_deg[side] <= arm_angle_range_deg[1]):
                errors.append(f"UpperArm_{side} A-Pose angle {arm_deg[side]:.2f} outside {arm_angle_range_deg}")

    if all(s in arm_deg and arm_angle_range_deg[0] <= arm_deg[s] <= arm_angle_range_deg[1] for s in SIDES):
        ref_arm_deg = 0.5 * (arm_deg["L"] + arm_deg["R"])
    else:
        ref_arm_deg = A_POSE_DEG
    ref = compute_canonical_layout(
        finger_tier=tier,
        arm_angle_deg=ref_arm_deg,
        arm_angle_range_deg=arm_angle_range_deg,
    )
    for n in expected:
        if n in bones:
            want = ref[n]["parent"]
            got = bones[n].parent.name if bones[n].parent else None
            if want != got:
                errors.append(f"{n}: parent {got!r}, expected {want!r}")
            if bool(bones[n].use_deform) != bool(ref[n]["deform"]):
                errors.append(f"{n}: use_deform={bones[n].use_deform}, expected {ref[n]['deform']}")
    for side in SIDES:
        if f"LowerArm_{side}" in bones and bones[f"LowerArm_{side}"].parent and \
                bones[f"LowerArm_{side}"].parent.name != f"UpperArm_{side}":
            errors.append(f"LowerArm_{side} is not a direct child of UpperArm_{side} (twist bone in line?)")
        for tw, par in ((f"UpperArmTwist_{side}", f"UpperArm_{side}"), (f"ForeArmTwist_{side}", f"LowerArm_{side}")):
            if tw in bones and bones[tw].children:
                errors.append(f"{tw} must be a leaf (parallel child), has children {[c.name for c in bones[tw].children]}")

    # Bone axis convention: +Y along the bone; +Z forward (trunk/limbs) or palm normal (hands).
    axis_errors = 0
    for b in bones:
        m = b.matrix_local
        y = (m[0][1], m[1][1], m[2][1])
        zax = (m[0][2], m[1][2], m[2][2])
        along = _unit(_sub(tuple(b.tail_local), tuple(b.head_local)))
        if _dot(y, along) < 0.999:
            axis_errors += 1
        if b.name in ref:
            want_z = _unit(_sub(ref[b.name]["z_axis"], _mul(along, _dot(ref[b.name]["z_axis"], along))))
            if _dot(zax, want_z) < 0.98:
                axis_errors += 1
    if axis_errors:
        errors.append(f"{axis_errors} bone axis convention violations (+Y along bone, +Z forward/palm)")

    loc = tuple(arm_obj.location)
    rot = tuple(arm_obj.rotation_euler) if arm_obj.rotation_mode != "QUATERNION" else (0.0, 0.0, 0.0)
    if arm_obj.rotation_mode == "QUATERNION":
        q = arm_obj.rotation_quaternion
        if abs(abs(q[0]) - 1.0) > 1e-6:
            errors.append("armature rotation is not identity")
    scale = tuple(arm_obj.scale)
    if any(abs(s - 1.0) > 1e-6 for s in scale):
        errors.append(f"armature scale {scale} != (1,1,1)")
    if any(abs(r) > 1e-6 for r in rot):
        errors.append(f"armature rotation {rot} != (0,0,0)")
    return {
        "passed": not errors,
        "errors": errors,
        "bone_count": len(names),
        "finger_tier": tier,
        "arm_angle_deg": arm_deg,
        "location": loc,
    }


def conform_to_canonical_apose(arm_obj, mesh_objs: Iterable = (), target_deg: float = A_POSE_DEG) -> Dict[str, float]:
    """Re-pose a bound rig (and its meshes) so both upper arms sit at ``target_deg``, then make it
    the new rest pose. Use when the source mesh came in at a different arm angle (e.g. -33.8 deg).
    """
    import bpy
    from mathutils import Matrix, Quaternion, Vector

    meshes = list(mesh_objs)
    bones = arm_obj.data.bones
    before: Dict[str, float] = {}
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    for side in SIDES:
        ua = bones[f"UpperArm_{side}"]
        before[side] = frontal_angle_deg(tuple(ua.head_local), tuple(ua.tail_local))
        delta = math.radians(target_deg - before[side])
        # Rotate about world +Y: R_y(+t) takes +X toward -Z, so the left arm goes down for +t and the
        # right arm goes up; delta < 0 means "lower the arm".
        sgn = 1.0 if side == "L" else -1.0
        q_world = Quaternion(Vector((0.0, 1.0, 0.0)), -sgn * delta)
        pb = arm_obj.pose.bones[ua.name]
        pb.rotation_mode = "QUATERNION"
        m = pb.matrix.copy()
        pivot = m.translation.copy()
        pb.matrix = Matrix.Translation(pivot) @ q_world.to_matrix().to_4x4() @ Matrix.Translation(-pivot) @ m
        bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")
    for mesh in meshes:
        mods = [m for m in mesh.modifiers if m.type == "ARMATURE" and m.object == arm_obj]
        if not mods:
            continue
        bpy.context.view_layer.objects.active = mesh
        name = mods[0].name
        bpy.ops.object.modifier_apply(modifier=name)
        new_mod = mesh.modifiers.new(name=name, type="ARMATURE")
        new_mod.object = arm_obj
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    after = {s: frontal_angle_deg(tuple(bones[f"UpperArm_{s}"].head_local), tuple(bones[f"UpperArm_{s}"].tail_local)) for s in SIDES}
    return {"before_L": before["L"], "before_R": before["R"], "after_L": after["L"], "after_R": after["R"]}
