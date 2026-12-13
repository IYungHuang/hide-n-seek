"""Station B4: Monocular Video Mocap Post-Processing & Grounded Foot-Locking (Blender 5.2.3 LTS)."""

from __future__ import annotations

import json
import sys
from pathlib import Path
from typing import Any, Dict, Optional, Sequence, Tuple

import numpy as np

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tools.blender import anim_pipeline_lib as apl


def polish_mocap_action(
    arm_obj,
    action,
    frame_start: int,
    frame_end: int,
    grounded_intervals: Optional[Sequence[Tuple[str, int, int]]] = None,
    ground_z: float = 0.0,
    foot_ankle_height_m: float = 0.09,
    out_fbx_path: Optional[str | Path] = None,
) -> Dict[str, Any]:
    """Apply grounded foot-locking (clamp Z >= ground_z + reduce XY slide) & quaternion continuity."""
    import bpy
    from mathutils import Vector

    apl.bind_action_compat(arm_obj, action)
    scene = bpy.context.scene
    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")

    # Measure raw ground penetration & foot slide before polish
    raw_min_foot_z = 999.0
    for f in range(frame_start, frame_end + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        for side in ("L", "R"):
            pb = arm_obj.pose.bones.get(f"Foot_{side}")
            if pb:
                fz = float((arm_obj.matrix_world @ pb.head).z) - foot_ankle_height_m
                raw_min_foot_z = min(raw_min_foot_z, fz)

    # Lock grounded foot intervals by adjusting Pelvis height & Foot XY targets via two-bone IK
    locked_frames = 0
    if grounded_intervals:
        for bone_name, f0, f1 in grounded_intervals:
            side = "L" if bone_name.endswith("_L") else "R"
            scene.frame_set(f0)
            bpy.context.view_layer.update()
            pb_foot = arm_obj.pose.bones.get(f"Foot_{side}")
            if pb_foot is None:
                continue
            anchor = (arm_obj.matrix_world @ pb_foot.head).copy()
            anchor.z = max(anchor.z, ground_z + foot_ankle_height_m)

            for f in range(max(frame_start, f0), min(frame_end, f1) + 1):
                scene.frame_set(f)
                bpy.context.view_layer.update()
                pb_pelvis = arm_obj.pose.bones.get("Pelvis")
                cur_foot = arm_obj.matrix_world @ pb_foot.head
                dz = anchor.z - cur_foot.z
                if pb_pelvis is not None and dz > 0.0:
                    pb_pelvis.location = pb_pelvis.location + (
                        arm_obj.data.bones["Pelvis"].matrix_local.inverted().to_3x3() @ Vector((0.0, 0.0, dz))
                    )
                    pb_pelvis.keyframe_insert(data_path="location", frame=f)
                pb_knee = arm_obj.pose.bones.get(f"Calf_{side}")
                pole = (arm_obj.matrix_world @ pb_knee.head) + Vector((0.0, -0.5, 0.0)) if pb_knee else Vector((0.0, -0.5, 0.5))
                apl.aim_bone_chain_two_bone(
                    arm_obj.name,
                    f"Thigh_{side}",
                    f"Calf_{side}",
                    f"Foot_{side}",
                    anchor,
                    pole,
                    frame=f,
                    soft_limit=0.97,
                )
                locked_frames += 1

    apl.fix_quaternion_continuity(action)

    # Measure polished min foot Z and verify zero quaternion flips
    polished_min_foot_z = 999.0
    quat_flips = 0
    prev_q: Dict[str, Any] = {}
    for f in range(frame_start, frame_end + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        for pb in arm_obj.pose.bones:
            q = pb.rotation_quaternion.copy()
            if pb.name in prev_q and prev_q[pb.name].dot(q) < 0.0:
                quat_flips += 1
            prev_q[pb.name] = q
        for side in ("L", "R"):
            pb = arm_obj.pose.bones.get(f"Foot_{side}")
            if pb:
                fz = float((arm_obj.matrix_world @ pb.head).z) - foot_ankle_height_m
                polished_min_foot_z = min(polished_min_foot_z, fz)

    bpy.ops.object.mode_set(mode="OBJECT")
    fbx_written = None
    if out_fbx_path is not None:
        out_p = Path(out_fbx_path)
        out_p.parent.mkdir(parents=True, exist_ok=True)
        for o in bpy.context.selected_objects:
            o.select_set(False)
        arm_obj.select_set(True)
        bpy.context.view_layer.objects.active = arm_obj
        bpy.ops.export_scene.fbx(
            filepath=str(out_p),
            use_selection=True,
            bake_anim=True,
            bake_anim_use_all_bones=True,
            bake_anim_simplify_factor=0.0,
            add_leaf_bones=False,
            axis_forward="-Z",
            axis_up="Y",
        )
        fbx_written = str(out_p)

    return {
        "station": "B4",
        "locked_frames": locked_frames,
        "raw_min_foot_z_m": round(raw_min_foot_z, 4),
        "polished_min_foot_z_m": round(polished_min_foot_z, 4),
        "quaternion_flips": quat_flips,
        "fbx_path": fbx_written,
        "passed": quat_flips == 0 and polished_min_foot_z >= ground_z - 0.025,
    }
