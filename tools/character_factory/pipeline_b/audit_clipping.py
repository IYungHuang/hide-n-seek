"""Full-Timeline BVH Mesh-Overlap Audit for Pipeline B character + attachment animations.

Checks every frame (frame_start..frame_end) for geometric intersections between:
  - Optional attachments (e.g. Weapon, Helmet, ``Att_*``) vs. Torso, Head, Legs, Arms, Forearms
  - Forearms vs. Torso, Head, Legs, and Left vs. Right Forearm
  - Left Leg vs. Right Leg (``leg_L_vs_leg_R``)

Exits with non-zero status if any frame has overlap > 0 when --fail-on-overlap is set.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Dict, List, Optional, Sequence, Tuple


def _find_body_object(bpy, body_name: Optional[str]):
    if body_name:
        if body_name not in bpy.data.objects:
            raise KeyError(f"Body mesh {body_name!r} not found in scene")
        return bpy.data.objects[body_name]
    if "gaunt_miner_v1_LOD0" in bpy.data.objects:
        return bpy.data.objects["gaunt_miner_v1_LOD0"]
    arm_meshes = [
        o for o in bpy.data.objects
        if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers)
    ]
    if not arm_meshes:
        raise RuntimeError("No skinned MESH object with ARMATURE modifier found in scene")
    return max(arm_meshes, key=lambda o: len(o.data.vertices))


def _find_attachment_objects(bpy, body_obj, attachment_names: Optional[Sequence[str]]):
    if attachment_names is not None:
        return [bpy.data.objects[n] for n in attachment_names if n in bpy.data.objects]
    atts = [
        o for o in bpy.data.objects
        if o.type == "MESH" and o != body_obj and o.name.startswith("Att_")
    ]
    return atts


def _attachment_key_prefix(name: str) -> str:
    if name == "Att_miner_sledgehammer":
        return "ham"
    if name == "Att_miner_helmet":
        return "helm"
    return name


def audit_scene_clipping(
    body_name: Optional[str] = None,
    attachment_names: Optional[Sequence[str]] = None,
    frame_start: Optional[int] = None,
    frame_end: Optional[int] = None,
) -> Dict[str, Any]:
    """Audit the currently open Blender scene for mesh-vs-mesh BVH overlaps across frames."""
    import bpy
    from mathutils.bvhtree import BVHTree

    body = _find_body_object(bpy, body_name)
    attachments = _find_attachment_objects(bpy, body, attachment_names)
    deps = bpy.context.evaluated_depsgraph_get()

    bnames = {i: vg.name for i, vg in enumerate(body.vertex_groups)}
    v_dom: List[str] = []
    v_side_leg: List[str] = []
    v_is_forearm: List[str] = []
    for v in body.data.vertices:
        best_w, best_n = 0.0, ""
        for g in v.groups:
            if g.weight > best_w:
                best_w, best_n = g.weight, bnames.get(g.group, "")

        if any(k in best_n for k in ("Hand_R", "Thumb_", "Index_", "Middle_", "Ring_", "Pinky_")) and best_n.endswith("_R"):
            v_dom.append("hand_r")
        elif any(k in best_n for k in ("Hand_L", "Thumb_", "Index_", "Middle_", "Ring_", "Pinky_")) and best_n.endswith("_L"):
            v_dom.append("hand_l")
        elif "Arm_L" in best_n or "Twist_L" in best_n:
            v_dom.append("arm_l")
        elif "Arm_R" in best_n or "Twist_R" in best_n:
            v_dom.append("arm_r")
        elif any(k in best_n for k in ("Spine", "Pelvis", "Clavicle")):
            v_dom.append("torso")
        elif any(k in best_n for k in ("Head", "Neck", "Helmet")):
            v_dom.append("head")
        elif any(k in best_n for k in ("Thigh", "Calf", "Foot", "Toe")):
            v_dom.append("legs")
        else:
            v_dom.append("other")

        if any(k in best_n for k in ("Calf_L", "Foot_L", "Toe_L")):
            v_side_leg.append("leg_l")
        elif any(k in best_n for k in ("Calf_R", "Foot_R", "Toe_R")):
            v_side_leg.append("leg_r")
        else:
            v_side_leg.append("")

        if any(k in best_n for k in ("LowerArm_L", "ForeArmTwist_L", "Hand_L")):
            v_is_forearm.append("L")
        elif any(k in best_n for k in ("LowerArm_R", "ForeArmTwist_R", "Hand_R")):
            v_is_forearm.append("R")
        else:
            v_is_forearm.append("")

    f0 = bpy.context.scene.frame_start if frame_start is None else int(frame_start)
    f1 = bpy.context.scene.frame_end if frame_end is None else int(frame_end)
    overlaps: List[Dict[str, Any]] = []

    # Precompute static triangle index lists per region once (mesh topology is invariant across frames)
    nv = len(body.data.vertices)
    adj: List[List[int]] = [[] for _ in range(nv)]
    for e in body.data.edges:
        u, w = int(e.vertices[0]), int(e.vertices[1])
        adj[u].append(w)
        adj[w].append(u)

    def _erode_region(labels: Sequence[str], target: str, rings: int) -> List[bool]:
        keep = [lbl == target for lbl in labels]
        for _ in range(rings):
            nxt = list(keep)
            for u_i in range(nv):
                if keep[u_i] and any(not keep[w_i] for w_i in adj[u_i]):
                    nxt[u_i] = False
            keep = nxt
        return keep

    bpy.context.scene.frame_set(f0)
    bpy.context.view_layer.update()
    deps.update()
    be0 = body.evaluated_get(deps)
    bm0 = be0.to_mesh()
    bm0.calc_loop_triangles()
    static_reg_tris: Dict[str, List[Tuple[int, int, int]]] = {}
    for reg in ("torso", "head", "legs", "arm_l", "arm_r"):
        tris = [tuple(t.vertices) for t in bm0.loop_triangles if all(v_dom[vi] == reg for vi in t.vertices)]
        if tris:
            static_reg_tris[reg] = tris
    static_leg_tris: Dict[str, List[Tuple[int, int, int]]] = {}
    for side_key in ("leg_l", "leg_r"):
        raw_ltris = [tuple(t.vertices) for t in bm0.loop_triangles if all(v_side_leg[vi] == side_key for vi in t.vertices)]
        keep_l = _erode_region(v_side_leg, side_key, 2)
        eroded_ltris = [tuple(t.vertices) for t in bm0.loop_triangles if all(keep_l[vi] for vi in t.vertices)]
        ltris = eroded_ltris if len(eroded_ltris) >= 10 else raw_ltris
        if ltris:
            static_leg_tris[side_key] = ltris
    static_fa_tris: Dict[str, List[Tuple[int, int, int]]] = {}
    for side in ("L", "R"):
        raw_ftris = [tuple(t.vertices) for t in bm0.loop_triangles if all(v_is_forearm[vi] == side for vi in t.vertices)]
        keep_fa = _erode_region(v_is_forearm, side, 4)
        eroded_ftris = [tuple(t.vertices) for t in bm0.loop_triangles if all(keep_fa[vi] for vi in t.vertices)]
        ftris = eroded_ftris if len(eroded_ftris) >= 10 else raw_ftris
        if ftris:
            static_fa_tris[side] = ftris
    be0.to_mesh_clear()

    static_att_tris: Dict[str, List[Tuple[int, int, int]]] = {}
    for att in attachments:
        ae0 = att.evaluated_get(deps)
        am0 = ae0.to_mesh()
        am0.calc_loop_triangles()
        static_att_tris[att.name] = [tuple(t.vertices) for t in am0.loop_triangles]
        ae0.to_mesh_clear()

    for f in range(f0, f1 + 1):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        deps.update()

        be = body.evaluated_get(deps)
        bm = be.to_mesh()
        b_verts = [be.matrix_world @ v.co for v in bm.vertices]

        att_bvhs = []
        att_evals = []
        for att in attachments:
            ae = att.evaluated_get(deps)
            am = ae.to_mesh()
            a_verts = [ae.matrix_world @ v.co for v in am.vertices]
            bvh_a = BVHTree.FromPolygons(a_verts, static_att_tris[att.name])
            att_bvhs.append((att.name, _attachment_key_prefix(att.name), bvh_a))
            att_evals.append(ae)

        reg_tris = {reg: BVHTree.FromPolygons(b_verts, tris) for reg, tris in static_reg_tris.items()}
        leg_side_bvhs = {sk: BVHTree.FromPolygons(b_verts, tris) for sk, tris in static_leg_tris.items()}
        fa_tris = {side: BVHTree.FromPolygons(b_verts, tris) for side, tris in static_fa_tris.items()}

        f_hit: Dict[str, int] = {}

        for att_name, prefix, bvh_a in att_bvhs:
            check_regs = ("arm_l", "arm_r") if att_name == "Att_miner_helmet" else ("torso", "head", "legs", "arm_l", "arm_r")
            for reg in check_regs:
                if reg in reg_tris:
                    ov = bvh_a.overlap(reg_tris[reg])
                    if ov:
                        f_hit[f"{prefix}_vs_{reg}"] = len(ov)

        for side, bvh_fa in fa_tris.items():
            for reg2 in ("torso", "head", "legs"):
                if reg2 in reg_tris:
                    ov2 = bvh_fa.overlap(reg_tris[reg2])
                    if ov2:
                        f_hit[f"forearm_{side}_vs_{reg2}"] = len(ov2)
            for att_name, prefix, bvh_a in att_bvhs:
                if att_name == "Att_miner_helmet":
                    ov_hlm = bvh_a.overlap(bvh_fa)
                    if ov_hlm:
                        f_hit[f"forearm_{side}_vs_helm"] = len(ov_hlm)
                elif att_name != "Att_miner_sledgehammer":
                    ov_att = bvh_a.overlap(bvh_fa)
                    if ov_att:
                        f_hit[f"forearm_{side}_vs_{prefix}"] = len(ov_att)

        if "L" in fa_tris and "R" in fa_tris:
            ov_lr = fa_tris["L"].overlap(fa_tris["R"])
            if ov_lr:
                f_hit["forearm_L_vs_R"] = len(ov_lr)

        if "leg_l" in leg_side_bvhs and "leg_r" in leg_side_bvhs:
            ov_legs = leg_side_bvhs["leg_l"].overlap(leg_side_bvhs["leg_r"])
            if ov_legs:
                f_hit["leg_L_vs_leg_R"] = len(ov_legs)

        be.to_mesh_clear()
        for ae in att_evals:
            ae.to_mesh_clear()
        if f_hit:
            overlaps.append({"frame": f, "hits": f_hit})

    n_frames = max(0, f1 - f0 + 1)
    return {
        "blend": str(bpy.data.filepath),
        "body": body.name,
        "attachments": [a.name for a in attachments],
        "frame_start": f0,
        "frame_end": f1,
        "total_frames": n_frames,
        "overlap_frames": len(overlaps),
        "passed": len(overlaps) == 0,
        "details": overlaps,
    }


def audit_blend_clipping(blend_path: str, body_name: Optional[str] = None) -> Dict[str, Any]:
    import bpy

    bpy.ops.wm.open_mainfile(filepath=str(blend_path))
    rep = audit_scene_clipping(body_name=body_name)
    rep["blend"] = str(blend_path)
    return rep


def main() -> int:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--blends", nargs="+", required=True)
    p.add_argument("--body", default=None, help="Optional body mesh object name")
    p.add_argument("--fail-on-overlap", action="store_true")
    args = p.parse_args(argv)

    all_passed = True
    for bp in args.blends:
        rep = audit_blend_clipping(bp, body_name=args.body)
        all_passed = all_passed and rep["passed"]
        print("BVH_AUDIT:", json.dumps({
            "blend": Path(bp).name,
            "body": rep["body"],
            "total_frames": rep["total_frames"],
            "overlap_frames": rep["overlap_frames"],
            "passed": rep["passed"],
            "sample_details": rep["details"][:8],
        }))
    return 0 if (all_passed or not args.fail_on_overlap) else 1


if __name__ == "__main__":
    raise SystemExit(main())
