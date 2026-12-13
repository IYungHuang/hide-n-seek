"""Station A4 Assembly for gaunt_miner_v1: Canonical Rig + Top-4 Twist Weights + Helmet + Sledgehammer.

Zero project-specific / OpenCV dependencies.
"""

from __future__ import annotations

import argparse
import json
import math
import shutil
import sys
from collections import OrderedDict
from pathlib import Path
from typing import Any, Dict, Tuple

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


def _measure_native_arm_landmarks(mesh_obj) -> Dict[str, Any]:
    """Measure native shoulder, elbow, wrist, and hand-tip centers directly from mesh slices."""
    n = len(mesh_obj.data.vertices)
    co = np.empty(n * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3).astype(np.float64)
    mw = np.array(mesh_obj.matrix_world, dtype=np.float64)
    co = co @ mw[:3, :3].T + mw[:3, 3]

    zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
    H = zmax - zmin
    zp = zmin + 0.52 * H
    band = co[(np.abs(co[:, 2] - zp) < 0.03 * H) & (np.abs(co[:, 0]) < 0.06 * H)]
    if len(band) >= 4:
        cy = 0.5 * (float(np.percentile(band[:, 1], 3)) + float(np.percentile(band[:, 1], 97)))
    else:
        cy = float(np.median(co[:, 1]))

    sides: Dict[str, Dict[str, Tuple[float, float, float]]] = {}
    for side in ("L", "R"):
        sgn = 1.0 if side == "L" else -1.0
        u = sgn * co[:, 0]

        ht_pts = co[(u > 0.160 * H) & (co[:, 2] < zmin + 0.52 * H)]
        if len(ht_pts) < 4:
            ht_pts = co[(u > 0.130 * H) & (co[:, 2] < zmin + 0.55 * H)]
        z_bot = float(np.percentile(ht_pts[:, 2], 2.0))
        h_nat = ht_pts[ht_pts[:, 2] <= z_bot + 0.025].mean(axis=0)

        best_w = None
        best_width = 1e9
        for z_s in np.linspace(h_nat[2] + 0.11, h_nat[2] + 0.19, 17):
            w_pts = co[(u > 0.150 * H) & (np.abs(co[:, 2] - z_s) <= 0.012)]
            if len(w_pts) >= 8:
                width_y = float(np.percentile(w_pts[:, 1], 95) - np.percentile(w_pts[:, 1], 5))
                if width_y < best_width:
                    best_width = width_y
                    best_w = np.array([float(w_pts[:, 0].mean()), float(w_pts[:, 1].mean()), float(z_s)])
        if best_w is None:
            z_fb = float(h_nat[2] + 0.152)
            w_pts = co[(u > 0.140 * H) & (np.abs(co[:, 2] - z_fb) <= 0.020)]
            best_w = w_pts.mean(axis=0) if len(w_pts) else np.array([h_nat[0], h_nat[1], z_fb])
        w_nat = best_w

        z_sh = zmin + 0.792 * H
        z_el = 0.5 * (z_sh + float(w_nat[2]))
        el_pts = co[(u > 0.125 * H) & (np.abs(co[:, 2] - z_el) < 0.022)]
        e_nat = el_pts.mean(axis=0) if len(el_pts) else 0.5 * (w_nat + np.array([sgn * 0.105 * H, cy, z_sh]))

        z1 = float(e_nat[2] + 0.35 * (z_sh - e_nat[2]))
        z2 = float(e_nat[2] + 0.68 * (z_sh - e_nat[2]))
        p1_pts = co[(u > 0.115 * H) & (np.abs(co[:, 2] - z1) < 0.018)]
        p2_pts = co[(u > 0.115 * H) & (np.abs(co[:, 2] - z2) < 0.018)]
        if len(p1_pts) >= 4 and len(p2_pts) >= 4 and abs(z2 - z1) > 1e-4:
            c1 = p1_pts.mean(axis=0)
            c2 = p2_pts.mean(axis=0)
            t_ex = (z_sh - float(c1[2])) / (float(c2[2]) - float(c1[2]))
            s_ex = c1 + t_ex * (c2 - c1)
            sx = sgn * max(0.092 * H, min(0.122 * H, abs(float(s_ex[0]))))
            s_nat = np.array([sx, float(s_ex[1]), z_sh])
        else:
            s_nat = np.array([sgn * 0.105 * H, cy, z_sh])

        sides[side] = {
            "shoulder": tuple(float(v) for v in s_nat),
            "elbow": tuple(float(v) for v in e_nat),
            "wrist": tuple(float(v) for v in w_nat),
            "hand_tip": tuple(float(v) for v in h_nat),
        }

    s_l = np.array(sides["L"]["shoulder"])
    s_r = np.array(sides["R"]["shoulder"])
    s_sym_l = (0.5 * (abs(float(s_l[0])) + abs(float(s_r[0]))), 0.5 * float(s_l[1] + s_r[1]), 0.5 * float(s_l[2] + s_r[2]))
    s_sym_r = (-s_sym_l[0], s_sym_l[1], s_sym_l[2])

    l1 = 0.5 * (
        float(np.linalg.norm(np.array(sides["L"]["elbow"]) - np.array(s_sym_l)))
        + float(np.linalg.norm(np.array(sides["R"]["elbow"]) - np.array(s_sym_r)))
    )
    l2 = 0.5 * (
        float(np.linalg.norm(np.array(sides["L"]["wrist"]) - np.array(sides["L"]["elbow"])))
        + float(np.linalg.norm(np.array(sides["R"]["wrist"]) - np.array(sides["R"]["elbow"])))
    )
    l3 = 0.5 * (
        float(np.linalg.norm(np.array(sides["L"]["hand_tip"]) - np.array(sides["L"]["wrist"])))
        + float(np.linalg.norm(np.array(sides["R"]["hand_tip"]) - np.array(sides["R"]["wrist"])))
    )
    native_deg = {
        "L": rig_builder.frontal_angle_deg(s_sym_l, sides["L"]["elbow"]),
        "R": rig_builder.frontal_angle_deg(s_sym_r, sides["R"]["elbow"]),
    }

    return {
        "height_m": H,
        "zmin": zmin,
        "body_center_y": cy,
        "shoulder_sym_L": s_sym_l,
        "shoulder_sym_R": s_sym_r,
        "l1": l1,
        "l2": l2,
        "l3": l3,
        "native_arm_deg": native_deg,
        "sides": sides,
    }


def _conform_mesh_to_canonical_apose(body_obj, measured: Dict[str, Any], can_layout: "OrderedDict[str, Dict[str, object]]") -> None:
    """Pass 1: Bind body_obj at native low-A-Pose arm centerline, conform arms to -42 deg, and bake vertices."""
    import bpy
    from mathutils import Matrix

    ref_arm = rig_builder.build_canonical_rig(
        name="_TmpRefCan",
        layout=can_layout,
        finger_tier="full_15bone",
        height_m=measured["height_m"],
    )
    r_can = {
        bname: ref_arm.data.bones[bname].matrix_local.to_3x3().copy()
        for side in ("L", "R")
        for bname in (f"UpperArm_{side}", f"LowerArm_{side}", f"Hand_{side}")
    }
    ref_data = ref_arm.data
    bpy.data.objects.remove(ref_arm, do_unlink=True)
    bpy.data.armatures.remove(ref_data)

    keep_core = {
        "Root", "Pelvis", "Spine_01", "Spine_02", "Spine_03", "Neck_01", "Head",
        "Clavicle_L", "Clavicle_R",
        "Thigh_L", "Calf_L", "Foot_L", "Toe_L",
        "Thigh_R", "Calf_R", "Foot_R", "Toe_R",
    }
    fit_layout: "OrderedDict[str, Dict[str, object]]" = OrderedDict()
    for bname, spec in can_layout.items():
        if bname in keep_core:
            fit_layout[bname] = dict(spec)
        elif bname in ("UpperArm_L", "LowerArm_L", "Hand_L", "UpperArm_R", "LowerArm_R", "Hand_R"):
            fit_layout[bname] = dict(spec)

    for side in ("L", "R"):
        sgn = 1.0 if side == "L" else -1.0
        s_pt = measured[f"shoulder_sym_{side}"]
        e_pt = measured["sides"][side]["elbow"]
        w_pt = measured["sides"][side]["wrist"]
        h_pt = measured["sides"][side]["hand_tip"]
        d_h = rig_builder._unit(rig_builder._sub(h_pt, w_pt))
        p0 = (-sgn, 0.0, 0.0)
        pn_nat = rig_builder._unit(rig_builder._sub(p0, rig_builder._mul(d_h, rig_builder._dot(p0, d_h))))

        fit_layout[f"UpperArm_{side}"] = rig_builder._bone(f"Clavicle_{side}", s_pt, e_pt, rig_builder.FORWARD, deform=True)
        fit_layout[f"LowerArm_{side}"] = rig_builder._bone(f"UpperArm_{side}", e_pt, w_pt, rig_builder.FORWARD, deform=True)
        fit_layout[f"Hand_{side}"] = rig_builder._bone(f"LowerArm_{side}", w_pt, h_pt, pn_nat, deform=True)

    tmp_arm = rig_builder.build_canonical_rig(
        name="_TmpConformArm",
        layout=fit_layout,
        finger_tier="none",
        height_m=measured["height_m"],
    )
    tmp_names = [b.name for b in tmp_arm.data.bones]
    tmp_deform = np.array([b.use_deform for b in tmp_arm.data.bones])
    w_tmp, _ = weight_engine.auto_weights(body_obj, tmp_arm, tmp_names)
    co_tmp, _ = weight_engine.mesh_arrays(body_obj)
    j_tmp = weight_engine.rig_joints(tmp_arm)
    parents_tmp = {b.name: (b.parent.name if b.parent else None) for b in tmp_arm.data.bones}
    w_tmp, _ = weight_engine.prune_hop_bleed(w_tmp, weight_engine.bone_hop_matrix(tmp_names, parents_tmp), 2, 0.20)
    w_tmp, _ = weight_engine.normalize_top_k(
        w_tmp,
        co_tmp,
        np.array([j_tmp[n]["head"] for n in tmp_names]),
        np.array([j_tmp[n]["tail"] for n in tmp_names]),
        tmp_deform,
    )
    weight_engine.write_weights(body_obj, w_tmp, tmp_names)

    bpy.context.view_layer.objects.active = tmp_arm
    bpy.ops.object.mode_set(mode="POSE")
    for side in ("L", "R"):
        for bname in (f"UpperArm_{side}", f"LowerArm_{side}", f"Hand_{side}"):
            pb = tmp_arm.pose.bones[bname]
            piv = pb.matrix.translation.copy()
            pb.matrix = Matrix.Translation(piv) @ r_can[bname].to_4x4()
            bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")

    bpy.ops.object.select_all(action="DESELECT")
    body_obj.select_set(True)
    bpy.context.view_layer.objects.active = body_obj
    mod = next(m for m in body_obj.modifiers if m.type == "ARMATURE" and m.object == tmp_arm)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    mw = body_obj.matrix_world.copy()
    body_obj.parent = None
    body_obj.matrix_world = mw
    body_obj.vertex_groups.clear()

    tmp_data = tmp_arm.data
    bpy.data.objects.remove(tmp_arm, do_unlink=True)
    bpy.data.armatures.remove(tmp_data)


def _audit_hand_alignment(body_obj, arm_obj) -> Dict[str, Any]:
    """Verify Hand_L/R have substantial weights and sit inside the sculpted hands (< 4 cm)."""
    from mathutils import Vector

    audit: Dict[str, Any] = {}
    for side in ("L", "R"):
        hand_vg = body_obj.vertex_groups.get(f"Hand_{side}")
        hand_bone_verts = 0
        if hand_vg is not None:
            hand_bone_verts = sum(
                1 for v in body_obj.data.vertices
                if any(g.group == hand_vg.index and g.weight > 0.10 for g in v.groups)
            )
        group_names = {f"Hand_{side}"} | {
            f"{fn}_{i:02d}_{side}" for fn in rig_builder.FULL_FINGERS for i in (1, 2, 3)
        }
        vg_indices = {
            body_obj.vertex_groups[nm].index
            for nm in group_names
            if nm in body_obj.vertex_groups
        }
        w_sum_pts = Vector((0.0, 0.0, 0.0))
        w_total = 0.0
        for v in body_obj.data.vertices:
            w = sum(g.weight for g in v.groups if g.group in vg_indices)
            if w > 0.50:
                w_sum_pts += (body_obj.matrix_world @ v.co) * w
                w_total += w
        if w_total <= 1e-6:
            raise RuntimeError(f"Hand_{side} + fingers have zero weighted vertices > 0.50")
        centroid = w_sum_pts / w_total
        hb = arm_obj.data.bones[f"Hand_{side}"]
        bone_mid = arm_obj.matrix_world @ ((hb.head_local + hb.tail_local) * 0.5)
        offset_m = float((centroid - bone_mid).length)
        audit[side] = {
            "hand_bone_verts": hand_bone_verts,
            "hand_cluster_verts": int(round(w_total)),
            "hand_offset_m": round(offset_m, 4),
        }
        if hand_bone_verts < 20 or offset_m > 0.040:
            raise RuntimeError(
                f"Hand_{side} alignment audit failed: verts={hand_bone_verts}, offset_m={offset_m:.4f}"
            )
    return audit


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

    measured = _measure_native_arm_landmarks(body_obj)
    h_meas = measured["height_m"]
    can_layout = rig_builder.compute_canonical_layout(
        height_m=h_meas,
        finger_tier="full_15bone",
        arm_angle_deg=-42.0,
        lateral_scale=1.0,
        body_center_y=measured["body_center_y"],
        proportions={
            "upper_arm_len": measured["l1"] / h_meas,
            "forearm_len": measured["l2"] / h_meas,
            "hand_len": measured["l3"] / h_meas,
        },
        landmarks={
            "shoulder_L": measured["shoulder_sym_L"],
            "shoulder_R": measured["shoulder_sym_R"],
        },
    )

    if any(
        not (rig_builder.A_POSE_RANGE_DEG[0] <= measured["native_arm_deg"][s] <= rig_builder.A_POSE_RANGE_DEG[1])
        for s in ("L", "R")
    ):
        _conform_mesh_to_canonical_apose(body_obj, measured, can_layout)

    # Pass 2: Build Canonical Humanoid v1 rig (full_15bone) 1:1 inside the conformed -42 deg mesh
    arm_obj = rig_builder.build_canonical_rig(
        name="gaunt_miner_v1_Armature",
        layout=can_layout,
        finger_tier="full_15bone",
        height_m=h_meas,
    )
    rig_rep = rig_builder.validate_rig(arm_obj, finger_tier="full_15bone")
    if not rig_rep.get("passed"):
        raise RuntimeError(f"Rig validation failed: {rig_rep}")

    w_rep = _bind_organic_with_twist(body_obj, arm_obj)
    hand_audit = _audit_hand_alignment(body_obj, arm_obj)

    # 1. Mount Miner Helmet snugly on Head (bound 100% to Helper_Helmet)
    helmet_obj = _append_object_from_blend(helmet_blend, "miner_helmet")
    helmet_obj.name = "Att_miner_helmet"
    head_bone = arm_obj.data.bones["Head"]
    head_mid = arm_obj.matrix_world @ ((head_bone.head_local + head_bone.tail_local) * 0.5)
    helmet_obj.location = Vector((head_mid.x, head_mid.y - 0.01, head_mid.z - 0.015))
    bpy.context.view_layer.objects.active = helmet_obj
    helmet_obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    assemble_character.mount_attachment_rigid(helmet_obj, arm_obj, "Helper_Helmet")

    # 2. Mount Heavy Sledgehammer in Hand_R at Socket_Weapon_R with shaft along -Hand_R_X (pinky side)
    hammer_obj = _append_object_from_blend(hammer_blend, "miner_sledgehammer")
    hammer_obj.name = "Att_miner_sledgehammer"
    sock_w_r = arm_obj.data.bones["Socket_Weapon_R"]
    grip_pos = arm_obj.matrix_world @ sock_w_r.head_local
    hand_r = arm_obj.data.bones["Hand_R"]
    hr_m = hand_r.matrix_local.to_3x3()
    hr_x, hr_y, hr_z = hr_m.col[0].normalized(), hr_m.col[1].normalized(), hr_m.col[2].normalized()

    # Align hammer shaft (+Z in hammer local) along -hr_x (pinky side) and striking face along hr_y
    from mathutils import Matrix

    h_verts = np.array([[v.co.x, v.co.y, v.co.z] for v in hammer_obj.data.vertices], dtype=np.float64)
    h_mean = h_verts.mean(axis=0)
    _, h_evecs = np.linalg.eigh(np.cov((h_verts - h_mean).T))
    h_axis = h_evecs[:, -1]
    h_proj = (h_verts - h_mean) @ h_axis
    pmin, pmax = float(h_proj.min()), float(h_proj.max())
    span = max(1e-4, pmax - pmin)

    def _end_rad(mask: np.ndarray) -> float:
        pts = h_verts[mask]
        c = pts.mean(axis=0)
        perp = pts - (c + ((pts - c) @ h_axis)[:, None] * h_axis[None, :])
        return float(np.linalg.norm(perp, axis=1).max()) if len(pts) else 0.0

    if _end_rad(h_proj <= pmin + 0.18 * span) > _end_rad(h_proj >= pmax - 0.18 * span):
        h_axis = -h_axis
        h_proj = (h_verts - h_mean) @ h_axis
        pmin, pmax = float(h_proj.min()), float(h_proj.max())

    grip_mask = (h_proj >= pmin + 0.04 * span) & (h_proj <= pmin + 0.10 * span)
    grip_center = Vector(h_verts[grip_mask].mean(axis=0).tolist())
    src_u = Vector(h_axis.tolist()).normalized()
    src_v = (Vector((0.0, 1.0, 0.0)) - src_u * Vector((0.0, 1.0, 0.0)).dot(src_u)).normalized()
    src_w = src_u.cross(src_v).normalized()

    dst_u = (-0.94 * hr_x + 0.34 * hr_y).normalized()
    dst_v = (hr_y - dst_u * hr_y.dot(dst_u)).normalized()
    dst_w = dst_u.cross(dst_v).normalized()
    rot_m = Matrix((dst_u, dst_v, dst_w)).transposed() @ Matrix((src_u, src_v, src_w)).transposed().inverted()
    for v in hammer_obj.data.vertices:
        v.co = grip_pos + (rot_m @ (v.co - grip_center))
    hammer_obj.data.update()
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
        "hand_alignment_audit": hand_audit,
        "native_arm_deg": {k: round(v, 2) for k, v in measured["native_arm_deg"].items()},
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
        "native_arm_deg": rep["native_arm_deg"],
        "hand_alignment_audit": rep["hand_alignment_audit"],
        "zero_weight_verts": rep["weight_report"]["stored_zero_weight_vertices"],
        "max_influences": rep["weight_report"]["stored_max_influences"],
    }))


if __name__ == "__main__":
    main()
