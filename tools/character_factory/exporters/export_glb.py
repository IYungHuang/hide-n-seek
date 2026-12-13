"""glTF 2.0 binary (``.glb``) export for neutral inspection, CI geometry checks and Godot/WebGPU.

``read_glb`` parses the container with the standard library only, so CI can check skins, joint
names and influence counts without Blender.
"""

from __future__ import annotations

import json
import os
import struct
from typing import Dict, Iterable, Optional

GLB_MAGIC = b"glTF"

GLB_EXPORT_SETTINGS: Dict[str, object] = {
    "export_format": "GLB",
    "use_selection": True,
    "export_yup": True,
    "export_apply": False,
    "export_skins": True,
    "export_def_bones": False,
    "export_influence_nb": 4,
    "export_all_influences": False,
    "export_animations": False,
    "export_morph": False,
    "export_materials": "EXPORT",
    "export_tangents": True,
    "export_normals": True,
    "export_texcoords": True,
}


def export_glb(filepath: str, objects: Iterable, overrides: Optional[Dict[str, object]] = None) -> Dict[str, object]:
    """Export ``objects`` (armature + meshes) to ``filepath`` as ``.glb`` and verify the container."""
    import bpy
    from .export_fbx import _supported

    path = os.path.abspath(os.path.expanduser(filepath))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    objs = list(objects)
    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    arm = next((o for o in objs if o.type == "ARMATURE"), objs[0] if objs else None)
    if arm is not None:
        bpy.context.view_layer.objects.active = arm
    settings = dict(GLB_EXPORT_SETTINGS)
    settings.update(overrides or {})
    kwargs = _supported(bpy.ops.export_scene.gltf, settings)
    result = bpy.ops.export_scene.gltf(filepath=path, **kwargs)
    if "FINISHED" not in result:
        raise RuntimeError(f"glTF export failed: {result}")
    doc = read_glb(path)
    return {
        "path": path,
        "bytes": os.path.getsize(path),
        "version": doc["version"],
        "skins": len(doc["json"].get("skins", [])),
        "joints": joint_names(doc["json"]),
        "meshes": len(doc["json"].get("meshes", [])),
        "settings_used": sorted(kwargs),
    }


def read_glb(path: str) -> Dict[str, object]:
    """Parse a GLB container: ``{"version", "json", "bin_bytes"}``; raises ``ValueError`` if invalid."""
    with open(path, "rb") as f:
        data = f.read()
    if len(data) < 20 or data[:4] != GLB_MAGIC:
        raise ValueError(f"{path} is not a GLB file")
    version, length = struct.unpack("<II", data[4:12])
    if length != len(data):
        raise ValueError(f"GLB length field {length} != file size {len(data)}")
    chunk_len, chunk_type = struct.unpack("<II", data[12:20])
    if chunk_type != 0x4E4F534A:  # 'JSON'
        raise ValueError("first GLB chunk is not JSON")
    doc = json.loads(data[20:20 + chunk_len].decode("utf-8"))
    off = 20 + chunk_len
    bin_bytes = 0
    if off + 8 <= len(data):
        bl, bt = struct.unpack("<II", data[off:off + 8])
        if bt == 0x004E4942:  # 'BIN\0'
            bin_bytes = bl
    return {"version": int(version), "json": doc, "bin_bytes": bin_bytes}


def joint_names(doc: Dict[str, object]) -> list:
    nodes = doc.get("nodes", [])
    out = []
    for skin in doc.get("skins", []):
        out.extend(nodes[j].get("name", "") for j in skin.get("joints", []))
    return out
