"""Full-Timeline BVH Mesh-Overlap Audit for Pipeline B character + weapon animations.

Checks every frame (0..frame_end) for geometric intersections between:
  - Weapon vs. Torso, Head, Legs, Upper/Lower Arms
  - Helmet vs. Arms
  - Forearms vs. Torso, Head, Legs, and Left vs. Right Forearm

Exits with non-zero status if any frame has overlap > 0 when --fail-on-overlap is set.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Dict, List


def audit_blend_clipping(blend_path: str) -> Dict[str, Any]:
    import bpy
    from mathutils.bvhtree import BVHTree

    bpy.ops.wm.open_mainfile(filepath=str(blend_path))
    body = bpy.data.objects["gaunt_miner_v1_LOD0"]
    ham = bpy.data.objects["Att_miner_sledgehammer"]
    helm = bpy.data.objects["Att_miner_helmet"]
    deps = bpy.context.evaluated_depsgraph_get()

    bnames = {i: vg.name for i, vg in enumerate(body.vertex_groups)}
    v_dom: List[str] = []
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

        if any(k in best_n for k in ("LowerArm_L", "ForeArmTwist_L", "Hand_L")):
            v_is_forearm.append("L")
        elif any(k in best_n for k in ("LowerArm_R", "ForeArmTwist_R", "Hand_R")):
            v_is_forearm.append("R")
        else:
            v_is_forearm.append("")

    n_frames = bpy.context.scene.frame_end + 1
    overlaps: List[Dict[str, Any]] = []
    for f in range(n_frames):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        deps.update()

        be = body.evaluated_get(deps)
        bm = be.to_mesh()
        bm.calc_loop_triangles()
        b_verts = [be.matrix_world @ v.co for v in bm.vertices]

        he = ham.evaluated_get(deps)
        hm = he.to_mesh()
        hm.calc_loop_triangles()
        h_verts = [he.matrix_world @ v.co for v in hm.vertices]
        bvh_ham = BVHTree.FromPolygons(h_verts, [tuple(t.vertices) for t in hm.loop_triangles])

        hle = helm.evaluated_get(deps)
        hlm = hle.to_mesh()
        hlm.calc_loop_triangles()
        hl_verts = [hle.matrix_world @ v.co for v in hlm.vertices]
        bvh_helm = BVHTree.FromPolygons(hl_verts, [tuple(t.vertices) for t in hlm.loop_triangles])

        reg_tris = {}
        for reg in ("torso", "head", "legs", "arm_l", "arm_r"):
            tris = [tuple(t.vertices) for t in bm.loop_triangles if all(v_dom[vi] == reg for vi in t.vertices)]
            if tris:
                reg_tris[reg] = BVHTree.FromPolygons(b_verts, tris)

        f_hit: Dict[str, int] = {}
        for reg in ("torso", "head", "legs", "arm_l", "arm_r"):
            if reg in reg_tris:
                ov = bvh_ham.overlap(reg_tris[reg])
                if ov:
                    f_hit[f"ham_vs_{reg}"] = len(ov)
        for reg in ("arm_l", "arm_r"):
            if reg in reg_tris:
                ov_h = bvh_helm.overlap(reg_tris[reg])
                if ov_h:
                    f_hit[f"helm_vs_{reg}"] = len(ov_h)

        fa_tris = {}
        for side in ("L", "R"):
            ftris = [
                tuple(t.vertices) for t in bm.loop_triangles
                if all(v_is_forearm[vi] == side for vi in t.vertices)
            ]
            if ftris:
                fa_tris[side] = BVHTree.FromPolygons(b_verts, ftris)
                for reg2 in ("torso", "head", "legs"):
                    if reg2 in reg_tris:
                        ov2 = fa_tris[side].overlap(reg_tris[reg2])
                        if ov2:
                            f_hit[f"forearm_{side}_vs_{reg2}"] = len(ov2)
                ov_hlm = bvh_helm.overlap(fa_tris[side])
                if ov_hlm:
                    f_hit[f"forearm_{side}_vs_helm"] = len(ov_hlm)
        if "L" in fa_tris and "R" in fa_tris:
            ov_lr = fa_tris["L"].overlap(fa_tris["R"])
            if ov_lr:
                f_hit["forearm_L_vs_R"] = len(ov_lr)

        be.to_mesh_clear()
        he.to_mesh_clear()
        hle.to_mesh_clear()
        if f_hit:
            overlaps.append({"frame": f, "hits": f_hit})

    return {
        "blend": str(blend_path),
        "total_frames": n_frames,
        "overlap_frames": len(overlaps),
        "passed": len(overlaps) == 0,
        "details": overlaps,
    }


def main() -> int:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--blends", nargs="+", required=True)
    p.add_argument("--fail-on-overlap", action="store_true")
    args = p.parse_args(argv)

    all_passed = True
    for bp in args.blends:
        rep = audit_blend_clipping(bp)
        all_passed = all_passed and rep["passed"]
        print("BVH_AUDIT:", json.dumps({
            "blend": Path(bp).name,
            "total_frames": rep["total_frames"],
            "overlap_frames": rep["overlap_frames"],
            "passed": rep["passed"],
            "sample_details": rep["details"][:8],
        }))
    return 0 if (all_passed or not args.fail_on_overlap) else 1


if __name__ == "__main__":
    raise SystemExit(main())
