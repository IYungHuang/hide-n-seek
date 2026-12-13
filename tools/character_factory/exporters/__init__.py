"""Neutral model exporters: FBX 7.4 binary (main deliverable) and glTF 2.0 ``.glb`` (inspection/CI).

Usage::

    from character_factory.exporters import export_fbx, export_glb
    export_fbx.export_fbx(path, [armature, mesh])
    export_glb.export_glb(path, [armature, mesh])

The settings tables and container readers are pure Python; the export calls need Blender. The
submodules are exposed as modules (not their same-named functions) so ``export_fbx.FBX_EXPORT_SETTINGS``
and friends stay reachable.
"""

from . import export_fbx, export_glb

__all__ = ["export_fbx", "export_glb"]
