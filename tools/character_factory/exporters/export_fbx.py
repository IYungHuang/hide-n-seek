"""FBX 7.4 binary export for the character factory (Blender 5.2.3 LTS).

Unity / Unreal convention: ``-Z`` forward, ``Y`` up, 1 unit = 1 m, ``FBX_SCALE_ALL``,
``bake_space_transform=True`` (axis conversion baked into the data so the root has identity
rotation in the engine), ``add_leaf_bones=False``. Socket bones are not deform bones but must reach
the engine, so ``use_armature_deform_only`` stays ``False``.
"""

from __future__ import annotations

import os
import struct
from typing import Dict, Iterable, Optional

FBX_BINARY_MAGIC = b"Kaydara FBX Binary  \x00"
FBX_VERSION = 7400

FBX_EXPORT_SETTINGS: Dict[str, object] = {
    "use_selection": True,
    "object_types": {"ARMATURE", "MESH"},
    "global_scale": 1.0,
    "apply_unit_scale": True,
    "apply_scale_options": "FBX_SCALE_ALL",
    "axis_forward": "-Z",
    "axis_up": "Y",
    "bake_space_transform": True,
    "use_mesh_modifiers": True,
    "mesh_smooth_type": "FACE",
    "use_tspace": True,
    "add_leaf_bones": False,
    "primary_bone_axis": "Y",
    "secondary_bone_axis": "X",
    "armature_nodetype": "NULL",
    "use_armature_deform_only": False,
    "bake_anim": False,
    "path_mode": "AUTO",
}


def _supported(op, kwargs: Dict[str, object]) -> Dict[str, object]:
    """Keep only keyword arguments the running Blender's operator knows (5.x renames guard)."""
    try:
        props = {p.identifier for p in op.get_rna_type().properties}
    except Exception:  # pragma: no cover - very old Blender
        return kwargs
    return {k: v for k, v in kwargs.items() if k in props}


def export_fbx(filepath: str, objects: Iterable, overrides: Optional[Dict[str, object]] = None) -> Dict[str, object]:
    """Export ``objects`` (armature + meshes) to ``filepath`` as FBX 7.4 binary and verify the header."""
    import bpy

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
    settings = dict(FBX_EXPORT_SETTINGS)
    settings.update(overrides or {})
    kwargs = _supported(bpy.ops.export_scene.fbx, settings)
    result = bpy.ops.export_scene.fbx(filepath=path, **kwargs)
    if "FINISHED" not in result:
        raise RuntimeError(f"FBX export failed: {result}")
    header = read_fbx_header(path)
    if header["version"] != FBX_VERSION:
        raise RuntimeError(f"Expected FBX {FBX_VERSION} binary, got {header}")
    return {"path": path, "bytes": os.path.getsize(path), **header, "settings_used": sorted(kwargs)}


def read_fbx_header(path: str) -> Dict[str, object]:
    """Parse the 27-byte binary FBX header: ``{"binary": bool, "version": int}``."""
    with open(path, "rb") as f:
        head = f.read(27)
    if len(head) < 27 or not head.startswith(FBX_BINARY_MAGIC):
        return {"binary": False, "version": 0}
    version = struct.unpack("<I", head[23:27])[0]
    return {"binary": True, "version": int(version)}
