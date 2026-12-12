"""Canonical Humanoid v1 <-> Unity Humanoid / UE5 Mannequin / Mixamo bone name mapping.

All tables come from ``specs/canonical_humanoid_v1.json``; this module only indexes them.
Unity names are ``HumanBodyBones`` enum names (``LeftUpperArm``, ``LeftThumbProximal``);
``unity_human_trait_name`` converts them to ``HumanTrait.BoneName`` strings when needed
("Left Thumb Proximal").
"""
from __future__ import annotations

import json
import re
from functools import lru_cache
from typing import Dict, Iterable, List, Optional

from .. import SPEC_DIR

CANONICAL_SPEC = SPEC_DIR / "canonical_humanoid_v1.json"
TARGETS = ("unity", "ue5", "mixamo")
FINGER_TIERS = ("none", "mitten_2bone", "full_15bone")
MIXAMO_PREFIX = "mixamorig:"


@lru_cache(maxsize=1)
def load_spec() -> Dict:
    with open(CANONICAL_SPEC, "r", encoding="utf-8") as handle:
        return json.load(handle)


def bones() -> List[Dict]:
    return load_spec()["bones"]


def _tiers_of(bone: Dict) -> Optional[List[str]]:
    tier = bone.get("finger_tier")
    return tier.split("+") if tier else None


def bone_names(finger_tier: str = "none", include_optional: bool = True,
               categories: Optional[Iterable[str]] = None) -> List[str]:
    """Canonical bone names present for a finger tier, in hierarchy order."""
    if finger_tier not in FINGER_TIERS:
        raise ValueError(f"unknown finger_tier {finger_tier!r}")
    wanted = set(categories) if categories else None
    out = []
    for b in bones():
        tiers = _tiers_of(b)
        if tiers is not None and finger_tier not in tiers:
            continue
        if not include_optional and b.get("optional"):
            continue
        if wanted is not None and b["category"] not in wanted:
            continue
        out.append(b["name"])
    return out


def parent_map(finger_tier: str = "none") -> Dict[str, Optional[str]]:
    names = set(bone_names(finger_tier))
    return {b["name"]: b["parent"] for b in bones() if b["name"] in names}


def deform_bones(finger_tier: str = "none") -> List[str]:
    names = set(bone_names(finger_tier))
    return [b["name"] for b in bones() if b["name"] in names and b["deform"]]


def mirror_name(name: str) -> str:
    if name.endswith("_L"):
        return name[:-2] + "_R"
    if name.endswith("_R"):
        return name[:-2] + "_L"
    return name


def strip_mixamo_prefix(name: str) -> str:
    # Mixamo exports use "mixamorig:" and sometimes numbered variants such as "mixamorig1:".
    return re.sub(r"^mixamorig\d*:", "", name)


def _check_target(target: str) -> None:
    if target not in TARGETS:
        raise ValueError(f"unknown target {target!r}; expected one of {TARGETS}")


def to_target(canonical: str, target: str, mixamo_prefix: bool = False) -> Optional[str]:
    """Canonical name -> target name (``None`` = no counterpart)."""
    _check_target(target)
    for b in bones():
        if b["name"] == canonical:
            name = b["map"].get(target)
            if name and target == "mixamo" and mixamo_prefix:
                name = MIXAMO_PREFIX + name
            return name
    raise KeyError(f"unknown canonical bone {canonical!r}")


def from_target(name: str, target: str, finger_tier: str = "full_15bone") -> Optional[str]:
    """Target name -> canonical name (``None`` = no canonical counterpart).

    Finger names are tier dependent: Unity ``LeftIndexProximal`` is ``Index_01_L`` for
    ``full_15bone`` and the merged ``Fingers_01_L`` for ``mitten_2bone``.
    """
    _check_target(target)
    if target == "mixamo":
        name = strip_mixamo_prefix(name)
    for canonical, mapped in table(target, finger_tier).items():
        if mapped == name:
            return canonical
    return None


@lru_cache(maxsize=None)
def _table(target: str, finger_tier: str) -> Dict[str, Optional[str]]:
    names = bone_names(finger_tier)
    lookup = {b["name"]: b for b in bones()}
    return {n: lookup[n]["map"].get(target) for n in names}


def table(target: str, finger_tier: str = "none", mapped_only: bool = False) -> Dict[str, Optional[str]]:
    """Canonical -> target table for a finger tier (a copy, safe to mutate)."""
    _check_target(target)
    out = dict(_table(target, finger_tier))
    if mapped_only:
        out = {k: v for k, v in out.items() if v}
    return out


def manifest_bone_map(finger_tier: str = "none") -> Dict[str, Dict[str, Optional[str]]]:
    """The ``bone_map`` block of a manifest v2 (mapped bones only, per target)."""
    return {t: table(t, finger_tier, mapped_only=True) for t in TARGETS}


def rename_map(source_target: str, dest_target: str, finger_tier: str = "full_15bone") -> Dict[str, str]:
    """Direct target -> target rename table through the canonical names (e.g. Mixamo -> UE5)."""
    src = table(source_target, finger_tier, mapped_only=True)
    dst = table(dest_target, finger_tier, mapped_only=True)
    return {src[c]: dst[c] for c in src if c in dst}


def unity_human_trait_name(enum_name: str) -> str:
    """``HumanBodyBones`` enum name -> ``HumanTrait.BoneName`` string.

    Body bones are identical; finger bones get spaces ("LeftThumbProximal" ->
    "Left Thumb Proximal").
    """
    m = re.match(r"^(Left|Right)(Thumb|Index|Middle|Ring|Little)(Proximal|Intermediate|Distal)$", enum_name)
    if m:
        return " ".join(m.groups())
    return enum_name


def validate_hierarchy(finger_tier: str = "none") -> List[str]:
    """Contract violations in the spec itself (empty list = OK)."""
    problems = []
    pm = parent_map(finger_tier)
    roots = [n for n, p in pm.items() if p is None]
    if roots != ["Root"]:
        problems.append(f"expected a single 'Root' root, got {roots}")
    for name, parent in pm.items():
        if parent is not None and parent not in pm:
            problems.append(f"{name}: parent {parent} missing")
        if name.endswith(("_L", "_R")) and mirror_name(name) not in pm:
            problems.append(f"{name}: no mirror {mirror_name(name)}")
    for side in ("L", "R"):
        if pm.get(f"UpperArmTwist_{side}") != f"UpperArm_{side}":
            problems.append(f"UpperArmTwist_{side} must be a parallel child of UpperArm_{side}")
        if pm.get(f"ForeArmTwist_{side}") != f"LowerArm_{side}":
            problems.append(f"ForeArmTwist_{side} must be a parallel child of LowerArm_{side}")
        if pm.get(f"LowerArm_{side}") != f"UpperArm_{side}":
            problems.append(f"LowerArm_{side} must hang directly from UpperArm_{side}")
        if pm.get(f"Hand_{side}") != f"LowerArm_{side}":
            problems.append(f"Hand_{side} must hang directly from LowerArm_{side}")
    children = {}
    for name, parent in pm.items():
        children.setdefault(parent, []).append(name)
    for name in pm:
        if ("Twist" in name or name.startswith("Socket_")) and children.get(name):
            problems.append(f"{name} must be a leaf, has children {children[name]}")
    for target in TARGETS:
        mapped = [v for v in table(target, finger_tier).values() if v]
        dupes = sorted({v for v in mapped if mapped.count(v) > 1})
        if dupes:
            problems.append(f"{target}: duplicate target names {dupes}")
    return problems


__all__ = [
    "TARGETS", "FINGER_TIERS", "load_spec", "bones", "bone_names", "parent_map", "deform_bones", "mirror_name",
    "strip_mixamo_prefix", "to_target", "from_target", "table", "manifest_bone_map", "rename_map",
    "unity_human_trait_name", "validate_hierarchy",
]
