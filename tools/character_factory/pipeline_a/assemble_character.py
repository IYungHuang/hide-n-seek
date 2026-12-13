"""Station A4 Split-Part Assembler: mounts separate rigid/semi-rigid attachments,
partitions optional FPS sub-meshes (Mesh_Body / Mesh_Head / Mesh_Arms), and exports FBX/GLB + manifest_v2.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path
from typing import Any, Dict, List, Mapping, Optional, Sequence, Tuple

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from . import organic_base, rig_builder, weight_engine


def _create_attachment_proxy_mesh(arm_obj, att_spec: Mapping[str, Any]):
    """Build a clean watertight quad box/capsule proxy for an attachment at its canonical socket/helper."""
    import bpy
    import bmesh

    att_id = str(att_spec["id"])
    socket = str(att_spec["socket"])
    joints = weight_engine.rig_joints(arm_obj)
    H = float(joints["Head"]["tail"][2] - joints["Root"]["head"][2])

    # Determine mount position and bone for 100% rigid skinning.
    if socket == "Socket_Helmet" or "helmet" in att_id.lower():
        center = (np.array(joints["Head"]["head"]) + np.array(joints["Head"]["tail"])) * 0.5
        scale = (0.095 * H, 0.105 * H, 0.095 * H)
        bind_bone = "Helper_Helmet"
    elif socket == "Socket_Pauldron_L" or "pauldron_l" in att_id.lower():
        j = np.array(joints["Helper_Pauldron_L"]["head"])
        center = j + np.array([0.045 * H, 0.0, 0.035 * H])
        scale = (0.065 * H, 0.085 * H, 0.055 * H)
        bind_bone = "Helper_Pauldron_L"
    elif socket == "Socket_Pauldron_R" or "pauldron_r" in att_id.lower():
        j = np.array(joints["Helper_Pauldron_R"]["head"])
        center = j + np.array([-0.045 * H, 0.0, 0.035 * H])
        scale = (0.065 * H, 0.085 * H, 0.055 * H)
        bind_bone = "Helper_Pauldron_R"
    elif socket == "Socket_Back" or "back" in att_id.lower():
        j = np.array(joints["Spine_03"]["head"])
        center = j + np.array([0.0, 0.145 * H, 0.04 * H])
        scale = (0.12 * H, 0.07 * H, 0.14 * H)
        bind_bone = "Spine_03"
    else:
        j = np.array(joints.get(socket, joints["Spine_03"])["head"])
        center = j
        scale = (0.05 * H, 0.05 * H, 0.05 * H)
        bind_bone = socket if arm_obj.data.bones.get(socket) and arm_obj.data.bones[socket].use_deform else "Spine_03"

    mesh_data = bpy.data.meshes.new(f"Att_{att_id}")
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True)
    for v in bm.verts:
        v.co.x = v.co.x * scale[0] + center[0]
        v.co.y = v.co.y * scale[1] + center[1]
        v.co.z = v.co.z * scale[2] + center[2]
    bm.to_mesh(mesh_data)
    bm.free()

    uv_layer = mesh_data.uv_layers.new(name="UVMap")
    for poly in mesh_data.polygons:
        for li in poly.loop_indices:
            uv_layer.data[li].uv = (0.5, 0.5)

    obj = bpy.data.objects.new(f"Att_{att_id}", mesh_data)
    arm_obj.users_collection[0].objects.link(obj)
    return obj, bind_bone


def mount_attachment_rigid(mesh_obj, arm_obj, bind_bone: str):
    """Bind an isolated watertight attachment mesh 100% rigidly to ``bind_bone``."""
    bone_names = [b.name for b in arm_obj.data.bones]
    if bind_bone not in bone_names:
        raise ValueError(f"Bind bone '{bind_bone}' not found on armature '{arm_obj.name}'")
    n = len(mesh_obj.data.vertices)
    W = np.zeros((n, len(bone_names)), dtype=np.float64)
    W[:, bone_names.index(bind_bone)] = 1.0
    weight_engine.write_weights(mesh_obj, W, bone_names)
    weight_engine._armature_modifier(mesh_obj, arm_obj)
    return mesh_obj


def partition_fps_meshes(body_obj, arm_obj) -> Dict[str, Any]:
    """Partition ``body_obj`` into ``Mesh_Body``, ``Mesh_Head``, and ``Mesh_Arms`` for FPS compatibility."""
    import bpy

    bone_names = [b.name for b in arm_obj.data.bones]
    W = weight_engine.read_weights(body_obj, bone_names)
    dom_idx = W.argmax(1)
    dom_names = [bone_names[i] for i in dom_idx]

    head_bones = {"Neck_01", "Head", "Helper_Helmet"}
    arm_prefixes = ("UpperArm_", "UpperArmTwist_", "LowerArm_", "ForeArmTwist_", "Hand_",
                    "Thumb_", "Index_", "Middle_", "Ring_", "Pinky_", "Fingers_")

    def _region_for_poly(poly) -> str:
        votes: Dict[str, int] = {"Mesh_Body": 0, "Mesh_Head": 0, "Mesh_Arms": 0}
        for vi in poly.vertices:
            bn = dom_names[vi]
            if bn in head_bones:
                votes["Mesh_Head"] += 1
            elif bn.startswith(arm_prefixes):
                votes["Mesh_Arms"] += 1
            else:
                votes["Mesh_Body"] += 1
        return max(votes.items(), key=lambda kv: kv[1])[0]

    poly_regions = [_region_for_poly(p) for p in body_obj.data.polygons]
    out_meshes: Dict[str, Any] = {}
    for part_name in ("Mesh_Body", "Mesh_Head", "Mesh_Arms"):
        keep_polys = [i for i, r in enumerate(poly_regions) if r == part_name]
        if not keep_polys:
            continue
        dup = body_obj.copy()
        dup.data = body_obj.data.copy()
        dup.name = part_name
        body_obj.users_collection[0].objects.link(dup)

        import bmesh
        bm = bmesh.new()
        bm.from_mesh(dup.data)
        bm.faces.ensure_lookup_table()
        del_faces = [bm.faces[i] for i, r in enumerate(poly_regions) if r != part_name]
        bmesh.ops.delete(bm, geom=del_faces, context="FACES")
        bm.to_mesh(dup.data)
        bm.free()
        weight_engine._armature_modifier(dup, arm_obj)
        out_meshes[part_name] = dup

    bpy.data.objects.remove(body_obj, do_unlink=True)
    return out_meshes


def assemble_organic_character(
    spec: Mapping[str, Any],
    out_dir: Path,
    attachment_meshes: Optional[Mapping[str, Any]] = None,
) -> Dict[str, Any]:
    """Build Canonical Rig + Track A3-Organic Base Body + Separate Attachments -> FBX/GLB + manifest_v2."""
    import bpy
    from tools.character_factory.exporters.export_fbx import export_fbx
    from tools.character_factory.exporters.export_glb import export_glb

    out_dir = Path(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    char_id = str(spec["character_id"])
    height_m = float(spec.get("height_m", 1.88))
    finger_tier = str(spec.get("finger_tier", "full_15bone"))
    arm_angle_deg = float((spec.get("bind_pose") or {}).get("arm_angle_deg", -42.0))
    fps_compat = bool(spec.get("fps_compatible", False))

    arm_obj = rig_builder.build_canonical_rig(
        name=f"{char_id}_Armature",
        finger_tier=finger_tier,
        height_m=height_m,
        arm_angle_deg=arm_angle_deg,
    )
    rig_report = rig_builder.validate_rig(arm_obj, finger_tier=finger_tier)
    if not rig_report.get("passed", False):
        raise RuntimeError(f"Canonical rig validation failed: {rig_report}")

    base_obj = organic_base.build_canonical_base_body(arm_obj, name=f"{char_id}_BaseBody", height_m=height_m)

    mounted_objects: List[Any] = []
    if fps_compat:
        parts = partition_fps_meshes(base_obj, arm_obj)
        mounted_objects.extend(parts.values())
        mesh_partitions = {k: obj.name for k, obj in parts.items()}
    else:
        mounted_objects.append(base_obj)
        mesh_partitions = {"Mesh_Body": base_obj.name}

    att_reports: List[Dict[str, Any]] = []
    for att in spec.get("attachments") or []:
        att_id = str(att["id"])
        cls = str(att["class"])
        if cls == "soft_body":
            continue
        if attachment_meshes and att_id in attachment_meshes:
            obj, bind_bone = attachment_meshes[att_id]
        else:
            obj, bind_bone = _create_attachment_proxy_mesh(arm_obj, att)
        mount_attachment_rigid(obj, arm_obj, bind_bone)
        mounted_objects.append(obj)
        att_reports.append({"id": att_id, "class": cls, "socket": att["socket"], "bind_bone": bind_bone, "mesh": obj.name})

    weight_reports = [weight_engine.verify_mesh_weights(m, arm_obj) for m in mounted_objects]
    total_zero = sum(r["stored_zero_weight_vertices"] for r in weight_reports)
    max_inf = max(r["stored_max_influences"] for r in weight_reports)
    max_err = max(r["stored_max_sum_error"] for r in weight_reports)

    blend_out = out_dir / f"{char_id}_A4.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_out))

    fbx_out = out_dir / f"{char_id}.fbx"
    glb_out = out_dir / f"{char_id}.glb"
    export_fbx(str(fbx_out), [arm_obj] + mounted_objects)
    export_glb(str(glb_out), [arm_obj] + mounted_objects)

    spec_path = REPO_ROOT / "tools/character_factory/specs/canonical_humanoid_v1.json"
    canon_spec = json.loads(spec_path.read_text(encoding="utf-8"))
    unity_map = {}
    for binfo in canon_spec.get("bones", []):
        if isinstance(binfo, dict):
            bname = binfo.get("name")
            umap = (binfo.get("map") or {}).get("unity")
            if bname and umap:
                unity_map[bname] = umap

    drivers = rig_builder.driver_tables()
    manifest = {
        "schema_version": "2.0",
        "character_id": char_id,
        "rig_archetype": str(spec.get("rig_archetype", "humanoid_core")),
        "finger_tier": finger_tier,
        "height_m": height_m,
        "canonical_pose": {"name": "A_POSE_42", "arm_angle_deg": arm_angle_deg},
        "artifacts": {"blend": blend_out.name, "fbx": fbx_out.name, "glb": glb_out.name},
        "mesh_partitions": mesh_partitions,
        "attachments": att_reports,
        "bone_map": {"unity": unity_map},
        "twist_drivers": drivers["twist_drivers"],
        "helper_drivers": drivers["helper_drivers"],
        "sockets": rig_builder.socket_table(arm_obj),
        "rig_validation": rig_report,
        "weight_summary": {
            "meshes": len(mounted_objects),
            "stored_zero_weight_vertices": total_zero,
            "stored_max_influences": max_inf,
            "stored_max_sum_error": max_err,
        },
    }
    (out_dir / "manifest_v2.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    return manifest
