"""Station A4 Assembly for gaunt_miner_v1: Canonical Rig + Top-4 Twist Weights + Helmet + Sledgehammer.

Zero project-specific / OpenCV dependencies.
"""

from __future__ import annotations

import argparse
import json
import math
import shutil
import sys
from pathlib import Path
from typing import Any, Dict

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tools.character_factory.exporters.export_fbx import export_fbx
from tools.character_factory.exporters.export_glb import export_glb
from tools.character_factory.pipeline_a import assemble_character, rig_builder, weight_engine


def _smoothstep(t: np.ndarray) -> np.ndarray:
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _bind_organic_with_twist(mesh_obj, arm_obj) -> Dict[str, Any]:
    names = [b.name for b in arm_obj.data.bones]
    deform = np.array([b.use_deform for b in arm_obj.data.bones])
    bi = {nm: i for i, nm in enumerate(names)}
    W, method = weight_engine.auto_weights(mesh_obj, arm_obj, names)

    co, _ = weight_engine.mesh_arrays(mesh_obj)
    joints = weight_engine.rig_joints(arm_obj)
    heads = np.array([joints[nm]["head"] for nm in names])
    tails = np.array([joints[nm]["tail"] for nm in names])

    # Distribute smoothstep twist weights to parallel UpperArmTwist & ForeArmTwist leaves
    for side in ("L", "R"):
        for bone, tw, share, rising in (
            (f"UpperArm_{side}", f"UpperArmTwist_{side}", 0.85, False),
            (f"LowerArm_{side}", f"ForeArmTwist_{side}", 1.00, True),
        ):
            if bone not in bi or tw not in bi:
                continue
            h = np.array(joints[bone]["head"], dtype=np.float64)
            tl = np.array(joints[bone]["tail"], dtype=np.float64)
            seg = tl - h
            t = np.clip(((co - h) @ seg) / max(float(seg @ seg), 1e-12), 0.0, 1.0)
            s = t if rising else (1.0 - t)
            frac = share * _smoothstep(s)
            moved = W[:, bi[bone]] * frac
            W[:, bi[bone]] -= moved
            W[:, bi[tw]] += moved

    parents = {b.name: (b.parent.name if b.parent else None) for b in arm_obj.data.bones}
    hop = weight_engine.bone_hop_matrix(names, parents)
    W, hop_pruned = weight_engine.prune_hop_bleed(W, hop, 2, 0.25)
    W, stats = weight_engine.normalize_top_k(W, co, heads, tails, deform)
    weight_engine.write_weights(mesh_obj, W, names)
    rep = dict(stats)
    rep["base_method"] = method
    rep["hop_pruned_vertices"] = hop_pruned
    rep.update(weight_engine.verify_mesh_weights(mesh_obj, arm_obj))
    return rep


def _append_object_from_blend(blend_path: Path, obj_name: str):
    import bpy

    with bpy.data.libraries.load(str(blend_path), link=False) as (data_from, data_to):
        if obj_name in data_from.objects:
            data_to.objects = [obj_name]
        else:
            data_to.objects = [data_from.objects[0]]
    obj = data_to.objects[0]
    bpy.context.collection.objects.link(obj)
    return obj


def assemble_miner(
    body_blend: Path,
    body_a3_dir: Path,
    helmet_blend: Path,
    hammer_blend: Path,
    dist_dir: Path,
    height_m: float = 1.74,
) -> Dict[str, Any]:
    import bpy
    from mathutils import Vector

    dist_dir.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(body_blend))
    body_obj = next(o for o in bpy.data.objects if o.type == "MESH")
    body_obj.name = "gaunt_miner_v1_LOD0"

    # Build Canonical Humanoid v1 rig (full_15bone for gripping sledgehammer)
    arm_obj = rig_builder.build_canonical_rig(
        name="gaunt_miner_v1_Armature",
        finger_tier="full_15bone",
        height_m=height_m,
        fit_mesh=body_obj,
        arm_angle_deg=-42.0,
    )
    rig_rep = rig_builder.validate_rig(arm_obj, finger_tier="full_15bone")
    if not rig_rep.get("passed"):
        raise RuntimeError(f"Rig validation failed: {rig_rep}")

    w_rep = _bind_organic_with_twist(body_obj, arm_obj)

    # 1. Mount Miner Helmet snugly on Head (bound 100% to Helper_Helmet)
    helmet_obj = _append_object_from_blend(helmet_blend, "miner_helmet")
    helmet_obj.name = "Att_miner_helmet"
    head_bone = arm_obj.data.bones["Head"]
    head_mid = arm_obj.matrix_world @ ((head_bone.head_local + head_bone.tail_local) * 0.5)
    # Place helmet rim slightly above ear/brow level (head_mid.z - 0.02m), centered on head
    helmet_obj.location = Vector((head_mid.x, head_mid.y - 0.01, head_mid.z - 0.015))
    bpy.context.view_layer.objects.active = helmet_obj
    helmet_obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    assemble_character.mount_attachment_rigid(helmet_obj, arm_obj, "Helper_Helmet")

    # 2. Mount Heavy Sledgehammer in Hand_R (grip handle at Z~0.14m inside palm, iron head hanging down-back)
    hammer_obj = _append_object_from_blend(hammer_blend, "miner_sledgehammer")
    hammer_obj.name = "Att_miner_sledgehammer"
    hand_r = arm_obj.data.bones["Hand_R"]
    hand_pos = arm_obj.matrix_world @ ((hand_r.head_local + hand_r.tail_local) * 0.5)
    # In rest A-Pose, point sledgehammer shaft downward along the arm/floor so grip sits in palm
    bpy.ops.object.select_all(action="DESELECT")
    hammer_obj.select_set(True)
    bpy.context.view_layer.objects.active = hammer_obj
    # Rotate 180 deg around X so iron head (originally +Z) hangs down, plus slight tilt back (+Y)
    hammer_obj.rotation_euler = (math.radians(165.0), math.radians(-18.0), 0.0)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    # Shift so grip zone (now near top after 180 flip, ~0.14m from butt end) sits at hand_pos
    bb_h = [hammer_obj.matrix_world @ Vector(c) for c in hammer_obj.bound_box]
    max_hz = max(v.z for v in bb_h)
    grip_offset = Vector((0.0, 0.0, max_hz - 0.14))
    hammer_obj.location = hand_pos - grip_offset
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=True)
    assemble_character.mount_attachment_rigid(hammer_obj, arm_obj, "Hand_R")

    blend_out = dist_dir / "gaunt_miner_v1_A4.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_out))

    fbx_out = dist_dir / "GauntMiner_v1.fbx"
    glb_out = dist_dir / "GauntMiner_v1.glb"
    export_fbx(str(fbx_out), [arm_obj, body_obj, helmet_obj, hammer_obj])
    export_glb(str(glb_out), [arm_obj, body_obj, helmet_obj, hammer_obj])

    # Copy Neutral PBR textures from body_a3_dir
    tex_out = dist_dir / "textures"
    tex_out.mkdir(parents=True, exist_ok=True)
    copied_tex: Dict[str, str] = {}
    for key, fn in [
        ("albedo", "Albedo.png"),
        ("normal", "Normal.png"),
        ("metallic", "Metallic.png"),
        ("roughness", "Roughness.png"),
        ("ao", "AO.png"),
        ("curvature", "Curvature.png"),
    ]:
        src = body_a3_dir / fn
        if src.exists():
            shutil.copy2(src, tex_out / fn)
            copied_tex[key] = f"textures/{fn}"

    spec_path = REPO_ROOT / "tools/character_factory/specs/canonical_humanoid_v1.json"
    canon_spec = json.loads(spec_path.read_text(encoding="utf-8"))
    unity_map = {}
    for binfo in canon_spec.get("bones", []):
        if isinstance(binfo, dict) and binfo.get("name") and (binfo.get("map") or {}).get("unity"):
            unity_map[binfo["name"]] = binfo["map"]["unity"]

    drivers = rig_builder.driver_tables()
    manifest = {
        "schema_version": "2.0",
        "character_id": "GauntMiner_v1",
        "rig_archetype": "humanoid_core",
        "finger_tier": "full_15bone",
        "height_m": height_m,
        "canonical_pose": {"name": "A_POSE_42", "arm_angle_deg": -42.0},
        "artifacts": {"blend": blend_out.name, "fbx": fbx_out.name, "glb": glb_out.name},
        "textures": copied_tex,
        "bone_map": {"unity": unity_map},
        "twist_drivers": drivers["twist_drivers"],
        "helper_drivers": drivers["helper_drivers"],
        "sockets": rig_builder.socket_table(arm_obj),
        "attachments": [
            {"id": "miner_helmet", "class": "semi_rigid_helper", "bind_bone": "Helper_Helmet"},
            {"id": "miner_sledgehammer", "class": "rigid_socket", "bind_bone": "Hand_R"},
        ],
        "rig_validation": rig_rep,
        "weight_report": {k: v for k, v in w_rep.items() if isinstance(v, (int, float, str, bool, list, dict, type(None)))},
    }
    (dist_dir / "manifest_v2.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    return manifest


def main() -> None:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--body-blend", required=True)
    p.add_argument("--body-a3-dir", required=True)
    p.add_argument("--helmet-blend", required=True)
    p.add_argument("--hammer-blend", required=True)
    p.add_argument("--dist-dir", required=True)
    p.add_argument("--height-m", type=float, default=1.74)
    args = p.parse_args(argv)

    rep = assemble_miner(
        Path(args.body_blend),
        Path(args.body_a3_dir),
        Path(args.helmet_blend),
        Path(args.hammer_blend),
        Path(args.dist_dir),
        height_m=args.height_m,
    )
    print("MINER_A4_SUMMARY:", json.dumps({
        "rig_passed": rep["rig_validation"]["passed"],
        "zero_weight_verts": rep["weight_report"]["stored_zero_weight_vertices"],
        "max_influences": rep["weight_report"]["stored_max_influences"],
    }))


if __name__ == "__main__":
    main()
