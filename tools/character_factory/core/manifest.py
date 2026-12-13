"""Manifest v2: load, validate, save, plus a SHA256 helper.

Pure Python. Uses ``jsonschema`` when it is installed; without it (for example inside
Blender's bundled Python) a minimal structural check of the required keys runs instead,
so the factory never hard-fails on a missing optional dependency.
"""
from __future__ import annotations

import hashlib
import json
import os
from pathlib import Path
from typing import Any, Dict, Iterable, List, Optional, Union

from .. import SCHEMA_DIR

PathLike = Union[str, "os.PathLike[str]"]

SCHEMA_VERSION = "2.0"
MANIFEST_SCHEMA = SCHEMA_DIR / "manifest_v2.schema.json"
CHARACTER_SPEC_SCHEMA = SCHEMA_DIR / "character_spec.schema.json"
MOTION_BRIEF_SCHEMA = SCHEMA_DIR / "motion_brief.schema.json"


class ManifestError(ValueError):
    """Raised when a manifest or spec does not satisfy its schema."""

    def __init__(self, errors: List[str]):
        self.errors = list(errors)
        super().__init__("; ".join(self.errors) if self.errors else "invalid document")


def sha256_file(path: PathLike, chunk_size: int = 1 << 20) -> str:
    """Hex SHA256 of a file, streamed in chunks."""
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        for chunk in iter(lambda: handle.read(chunk_size), b""):
            digest.update(chunk)
    return digest.hexdigest()


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def load_schema(path: PathLike) -> Dict[str, Any]:
    with open(path, "r", encoding="utf-8") as handle:
        return json.load(handle)


def _minimal_errors(doc: Dict[str, Any], schema: Dict[str, Any]) -> List[str]:
    errors = []
    if not isinstance(doc, dict):
        return ["document must be an object"]
    for key in schema.get("required", []):
        if key not in doc:
            errors.append(f"missing required key '{key}'")
    props = schema.get("properties", {})
    for key, rule in props.items():
        if key not in doc:
            continue
        if "enum" in rule and doc[key] not in rule["enum"]:
            errors.append(f"'{key}' = {doc[key]!r} not in {rule['enum']}")
        if "const" in rule and doc[key] != rule["const"]:
            errors.append(f"'{key}' = {doc[key]!r} must be {rule['const']!r}")
    return errors


def schema_errors(doc: Dict[str, Any], schema: Union[Dict[str, Any], PathLike]) -> List[str]:
    """Every validation error message (empty list = valid)."""
    if not isinstance(schema, dict):
        schema = load_schema(schema)
    try:
        import jsonschema  # type: ignore
    except ImportError:
        return _minimal_errors(doc, schema)
    validator_cls = jsonschema.validators.validator_for(schema)
    validator = validator_cls(schema)
    errors = []
    for err in sorted(validator.iter_errors(doc), key=lambda e: list(e.absolute_path)):
        where = "/".join(str(p) for p in err.absolute_path) or "<root>"
        errors.append(f"{where}: {err.message}")
    return errors


def validate(doc: Dict[str, Any], schema: Union[Dict[str, Any], PathLike] = MANIFEST_SCHEMA) -> Dict[str, Any]:
    errors = schema_errors(doc, schema)
    if errors:
        raise ManifestError(errors)
    return doc


def validate_manifest(doc: Dict[str, Any]) -> Dict[str, Any]:
    return validate(doc, MANIFEST_SCHEMA)


def validate_character_spec(doc: Dict[str, Any]) -> Dict[str, Any]:
    return validate(doc, CHARACTER_SPEC_SCHEMA)


def validate_motion_brief(doc: Dict[str, Any]) -> Dict[str, Any]:
    return validate(doc, MOTION_BRIEF_SCHEMA)


def load_manifest(path: PathLike, check: bool = True) -> Dict[str, Any]:
    with open(path, "r", encoding="utf-8") as handle:
        doc = json.load(handle)
    if check:
        validate_manifest(doc)
    return doc


def save_manifest(doc: Dict[str, Any], path: PathLike, check: bool = True) -> Path:
    """Validate, then write deterministic JSON (sorted keys, 2-space indent, trailing newline)."""
    if check:
        validate_manifest(doc)
    out = Path(path)
    out.parent.mkdir(parents=True, exist_ok=True)
    tmp = out.with_suffix(out.suffix + ".tmp")
    with open(tmp, "w", encoding="utf-8") as handle:
        json.dump(doc, handle, indent=2, sort_keys=True, ensure_ascii=False)
        handle.write("\n")
    os.replace(tmp, out)
    return out


def load_character_spec(path: PathLike, check: bool = True) -> Dict[str, Any]:
    """Load a character spec from YAML (``.yaml``/``.yml``) or JSON."""
    path = Path(path)
    text = path.read_text(encoding="utf-8")
    if path.suffix.lower() in (".yaml", ".yml"):
        import yaml  # type: ignore

        doc = yaml.safe_load(text)
    else:
        doc = json.loads(text)
    if check:
        validate_character_spec(doc)
    return doc


def file_ref(path: PathLike, manifest_dir: PathLike, **extra: Any) -> Dict[str, Any]:
    """A manifest file entry: path relative to the manifest plus its SHA256."""
    path = Path(path)
    rel = os.path.relpath(path, manifest_dir)
    entry: Dict[str, Any] = {"path": Path(rel).as_posix(), "sha256": sha256_file(path)}
    entry.update(extra)
    return entry


def verify_hashes(doc: Dict[str, Any], manifest_dir: PathLike) -> List[str]:
    """Every file entry whose on-disk SHA256 no longer matches (empty list = all good)."""
    mismatches = []

    def walk(node: Any, where: str) -> None:
        if isinstance(node, dict):
            if "path" in node and "sha256" in node and isinstance(node["path"], str):
                target = Path(manifest_dir) / node["path"]
                if not target.exists():
                    mismatches.append(f"{where}: missing {node['path']}")
                elif sha256_file(target) != node["sha256"]:
                    mismatches.append(f"{where}: sha256 mismatch for {node['path']}")
            for key, value in node.items():
                walk(value, f"{where}/{key}")
        elif isinstance(node, list):
            for i, value in enumerate(node):
                walk(value, f"{where}/{i}")

    walk(doc, "")
    return mismatches


def new_manifest(character_id: str, version: str, *, rig_archetype: str = "humanoid_core",
                 finger_tier: str = "none", arm_angle_deg: float = -42.0,
                 extra: Optional[Dict[str, Any]] = None) -> Dict[str, Any]:
    """Skeleton manifest with the required keys filled."""
    doc: Dict[str, Any] = {
        "schema_version": SCHEMA_VERSION,
        "character_id": character_id,
        "version": version,
        "skeleton_spec": "canonical_humanoid_v1",
        "rig_archetype": rig_archetype,
        "finger_tier": finger_tier,
        "canonical_pose": {"name": "A-Pose", "arm_angle_deg": float(arm_angle_deg)},
    }
    if extra:
        doc.update(extra)
    return doc


__all__: Iterable[str] = [
    "ManifestError", "SCHEMA_VERSION", "sha256_file", "sha256_bytes", "schema_errors", "validate",
    "validate_manifest", "validate_character_spec", "validate_motion_brief", "load_manifest", "save_manifest",
    "load_character_spec", "file_ref", "verify_hashes", "new_manifest",
]
