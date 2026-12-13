"""Station A5: Automated 12-Pose ROM Stress Test Quality Gate (Blender 5.2.3 LTS).

Runs headless in Blender 5.2.3 LTS:
  - Accepts any rigged ``.blend`` (Canonical Humanoid v1 or legacy bone aliases)
  - Creates a temporary Blender 5.2 Slotted Action across frames 1..12 (P01..P12)
  - Applies exact Python Swing-Twist & Pauldron/Helmet driver math (1:1 with Unity)
  - Evaluates real ``evaluated_depsgraph`` deformed meshes for all 5 quantitative gates
  - Paints Vertex Color heatmap (red for stretch > 1.8 or bleed > 5mm)
  - Renders 36-cell ``12 Poses x 3 Views (Front / Side / Focus Close-up)`` via
    ``BLENDER_WORKBENCH`` and stitches ``a5_rom_contact_sheet.png``
  - Audits rendered frames for blankness/clipping and writes ``a5_rom_report.json``

CLI usage:
    /Applications/Blender.app/Contents/MacOS/Blender -b --python \\
        tools/character_factory/pipeline_a/rom_stress_gate.py -- \\
        --blend /path/to/character.blend \\
        --output-dir /path/to/out \\
        --profile tps_heavy_armored
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
import tempfile
from typing import Dict, Iterable, List, Mapping, Optional, Sequence, Set, Tuple

import bpy
import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector

# Allow standalone execution via `blender -b --python .../rom_stress_gate.py`
_THIS_DIR = os.path.dirname(os.path.abspath(__file__))
_FACTORY_DIR = os.path.dirname(_THIS_DIR)
_TOOLS_DIR = os.path.dirname(_FACTORY_DIR)
if _TOOLS_DIR not in sys.path:
    sys.path.insert(0, _TOOLS_DIR)

from character_factory.core.rom_metrics import (  # noqa: E402
    QUAT_IDENTITY,
    audit_weight_hop_bleed,
    compute_forearm_twist,
    compute_helmet_rotation,
    compute_pauldron_rotation,
    compute_upper_arm_twist,
    evaluate_dynamic_weight_bleed,
    evaluate_edge_and_normal_metrics,
    evaluate_joint_volume_collapse,
    evaluate_rig_and_weight_hygiene,
    extract_unique_edges,
    quat_conj,
    quat_mul,
    quat_normalize,
)
from character_factory.core.rom_profiles import (  # noqa: E402
    DriverConfig,
    JointBandDefinition,
    ROMPoseSpec,
    ROMProfile,
    ROMThresholds,
    get_rom_profile,
    resolve_bone_map,
)

DEFAULT_RIGID_VGROUP_NAMES: Tuple[str, ...] = ("RigidArmor", "rigid_mask", "ArmorRigid")
HEATMAP_ATTR_NAME = "ROM_Heatmap"


# ---------------------------------------------------------------------------
# Blender 5.2 Slotted Action & Scene Utilities
# ---------------------------------------------------------------------------


def bind_action_compat(arm_obj: bpy.types.Object, action: bpy.types.Action) -> None:
    """Assign an Action to an armature and bind its Blender 5.2+ ActionSlot."""
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()
    arm_obj.animation_data.action = action
    if hasattr(action, "slots"):
        if not action.slots:
            slot = action.slots.new(id_type="OBJECT", name=arm_obj.name)
        else:
            slot = action.slots[0]
        arm_obj.animation_data.action_slot = slot


def find_target_armature(armature_name: Optional[str] = None) -> bpy.types.Object:
    """Resolve target armature object in the current Blender scene."""
    if armature_name:
        obj = bpy.data.objects.get(armature_name)
        if obj and obj.type == "ARMATURE":
            return obj
        raise ValueError(f"Armature '{armature_name}' not found in Blender scene.")
    arms = [obj for obj in bpy.data.objects if obj.type == "ARMATURE"]
    if len(arms) == 1:
        return arms[0]
    if not arms:
        raise ValueError("No ARMATURE object found in the current Blender scene.")
    raise ValueError(
        f"Multiple armatures found ({[a.name for a in arms]}); pass armature_name explicitly."
    )


def find_skinned_meshes(arm_obj: bpy.types.Object) -> List[bpy.types.Object]:
    """Return all visible mesh objects deformed by ``arm_obj``, deterministically sorted."""
    meshes: List[bpy.types.Object] = []
    for obj in bpy.data.objects:
        if obj.type != "MESH" or obj.hide_viewport or obj.hide_render:
            continue
        is_bound = obj.parent == arm_obj or any(
            m.type == "ARMATURE" and m.object == arm_obj for m in obj.modifiers
        )
        if is_bound and len(obj.data.vertices) > 0:
            meshes.append(obj)
    meshes.sort(key=lambda o: o.name)
    if not meshes:
        raise ValueError(f"No skinned MESH objects found bound to armature '{arm_obj.name}'.")
    return meshes


# ---------------------------------------------------------------------------
# Mesh / Weight / Bone Extraction Helpers
# ---------------------------------------------------------------------------


def _extract_evaluated_world_verts(
    mesh_objs: Sequence[bpy.types.Object],
    depsgraph: bpy.types.Depsgraph,
) -> np.ndarray:
    """Evaluate deformed world-space vertex positions across all skinned meshes."""
    chunks: List[np.ndarray] = []
    for obj in mesh_objs:
        eval_obj = obj.evaluated_get(depsgraph)
        eval_mesh = eval_obj.to_mesh()
        try:
            n = len(eval_mesh.vertices)
            co = np.empty(n * 3, dtype=np.float64)
            eval_mesh.vertices.foreach_get("co", co)
            pts = co.reshape((n, 3))
            mw = np.asarray(eval_obj.matrix_world, dtype=np.float64)
            world_pts = pts @ mw[:3, :3].T + mw[:3, 3]
            chunks.append(world_pts)
        finally:
            eval_obj.to_mesh_clear()
    return np.vstack(chunks) if chunks else np.zeros((0, 3), dtype=np.float64)


def _extract_combined_topology_and_weights(
    arm_obj: bpy.types.Object,
    mesh_objs: Sequence[bpy.types.Object],
    rigid_mask: Optional[object] = None,
    rigid_mesh_names: Optional[Sequence[str]] = None,
    rigid_vgroup_names: Sequence[str] = DEFAULT_RIGID_VGROUP_NAMES,
) -> dict:
    """Extract combined triangles, bone weights, owner bones, and rigid armor mask."""
    bone_names = [b.name for b in arm_obj.data.bones]
    bone_idx_map = {name: idx for idx, name in enumerate(bone_names)}
    deform_mask = [bool(b.use_deform) for b in arm_obj.data.bones]
    bone_parents = {
        b.name: (b.parent.name if b.parent is not None else None) for b in arm_obj.data.bones
    }

    all_tris: List[np.ndarray] = []
    all_weights: List[List[Tuple[int, float]]] = []
    owner_bones: List[int] = []
    rigid_chunks: List[np.ndarray] = []
    mesh_slices: List[Tuple[bpy.types.Object, int, int]] = []
    rigid_mesh_set = set(rigid_mesh_names or ())
    rigid_vg_set = set(rigid_vgroup_names)

    v_offset = 0
    for obj in mesh_objs:
        me = obj.data
        n_v = len(me.vertices)
        me.calc_loop_triangles()
        n_t = len(me.loop_triangles)
        if n_t > 0:
            t_arr = np.empty(n_t * 3, dtype=np.int32)
            me.loop_triangles.foreach_get("vertices", t_arr)
            all_tris.append(t_arr.reshape((n_t, 3)) + v_offset)

        # Map mesh vertex group indices -> armature bone indices (ignore utility groups)
        vg_to_bone: Dict[int, int] = {}
        rigid_vg_indices: Set[int] = set()
        for vg in obj.vertex_groups:
            if vg.name in bone_idx_map:
                vg_to_bone[vg.index] = bone_idx_map[vg.name]
            if vg.name in rigid_vg_set:
                rigid_vg_indices.add(vg.index)

        obj_rigid = np.zeros(n_v, dtype=bool)
        if obj.name in rigid_mesh_set or bool(obj.get("is_rigid_armor", False)):
            obj_rigid[:] = True
        elif isinstance(rigid_mask, Mapping) and obj.name in rigid_mask:
            arr = np.asarray(rigid_mask[obj.name], dtype=bool)
            if arr.shape[0] != n_v:
                raise ValueError(
                    f"rigid_mask[{obj.name}] length {arr.shape[0]} != vertex count {n_v}"
                )
            obj_rigid[:] = arr

        for v in me.vertices:
            wlist: List[Tuple[int, float]] = []
            for g in v.groups:
                if g.group in rigid_vg_indices and g.weight > 0.5:
                    obj_rigid[v.index] = True
                bidx = vg_to_bone.get(g.group)
                if bidx is not None and g.weight > 0.0:
                    wlist.append((bidx, float(g.weight)))
            all_weights.append(wlist)
            if wlist:
                dom_b, _ = max(wlist, key=lambda pair: pair[1])
                owner_bones.append(dom_b)
            else:
                owner_bones.append(-1)

        rigid_chunks.append(obj_rigid)
        mesh_slices.append((obj, v_offset, v_offset + n_v))
        v_offset += n_v

    combined_rigid = np.concatenate(rigid_chunks) if rigid_chunks else np.zeros(0, dtype=bool)
    if rigid_mask is not None and not isinstance(rigid_mask, Mapping):
        flat_mask = np.asarray(rigid_mask, dtype=bool)
        if flat_mask.shape[0] != v_offset:
            raise ValueError(
                f"Flat rigid_mask length {flat_mask.shape[0]} != combined vertex count {v_offset}"
            )
        combined_rigid = flat_mask

    combined_tris = np.vstack(all_tris) if all_tris else np.zeros((0, 3), dtype=np.int32)
    owner_arr = np.asarray(owner_bones, dtype=np.int32)

    # Triangle dominant bone (mode / first valid owner of triangle's 3 vertices)
    tri_owners = np.full(combined_tris.shape[0], -1, dtype=np.int32)
    if combined_tris.shape[0] > 0:
        t_vowners = owner_arr[combined_tris]  # (T, 3)
        # Prefer bone appearing >=2 times on the triangle, else vertex 0's owner
        eq01 = t_vowners[:, 0] == t_vowners[:, 1]
        eq12 = t_vowners[:, 1] == t_vowners[:, 2]
        tri_owners = np.where(eq12, t_vowners[:, 1], np.where(eq01, t_vowners[:, 0], t_vowners[:, 0]))

    return {
        "bone_names": bone_names,
        "bone_idx_map": bone_idx_map,
        "deform_mask": deform_mask,
        "bone_parents": bone_parents,
        "triangles": combined_tris,
        "edges": extract_unique_edges(combined_tris),
        "vertex_weights": all_weights,
        "owner_bones": owner_arr,
        "tri_owners": tri_owners,
        "rigid_mask": combined_rigid,
        "mesh_slices": mesh_slices,
        "vertex_count": v_offset,
    }


def _extract_bone_world_matrices(
    arm_obj: bpy.types.Object,
    bone_names: Sequence[str],
) -> Tuple[np.ndarray, Dict[str, Tuple[np.ndarray, np.ndarray]]]:
    """Return ``(B, 4, 4)`` world matrices and ``bone_name -> (head_w, tail_w)``."""
    mw = arm_obj.matrix_world
    mats = np.zeros((len(bone_names), 4, 4), dtype=np.float64)
    endpoints: Dict[str, Tuple[np.ndarray, np.ndarray]] = {}
    for idx, bname in enumerate(bone_names):
        pb = arm_obj.pose.bones[bname]
        wmat = mw @ pb.matrix
        mats[idx] = np.asarray(wmat, dtype=np.float64)
        hw = mw @ pb.head
        tw = mw @ pb.tail
        endpoints[bname] = (
            np.array([hw.x, hw.y, hw.z], dtype=np.float64),
            np.array([tw.x, tw.y, tw.z], dtype=np.float64),
        )
    return mats, endpoints


def _object_transform_dict(obj: bpy.types.Object) -> dict:
    return {
        "name": obj.name,
        "location": [float(v) for v in obj.location],
        "rotation_euler": [float(v) for v in obj.rotation_euler],
        "scale": [float(v) for v in obj.scale],
    }


# ---------------------------------------------------------------------------
# Pose Authoring & Exact Python Swing-Twist / Helper Driver Application
# ---------------------------------------------------------------------------


def _apply_drivers_for_current_pose(
    arm_obj: bpy.types.Object,
    bone_map: Mapping[str, str],
    driver_cfg: DriverConfig,
) -> None:
    """Apply ForeArmTwist, UpperArmTwist, Helper_Pauldron, Helper_Helmet in pose space."""
    bpy.context.view_layer.update()

    def _pb(canon: str) -> Optional[bpy.types.PoseBone]:
        actual = bone_map.get(canon)
        return arm_obj.pose.bones.get(actual) if actual else None

    for side in ("L", "R"):
        pb_ua = _pb(f"UpperArm_{side}")
        pb_uat = _pb(f"UpperArmTwist_{side}")
        pb_pd = _pb(f"Helper_Pauldron_{side}")
        pb_hand = _pb(f"Hand_{side}")
        pb_fat = _pb(f"ForeArmTwist_{side}")

        if pb_ua is not None:
            q_ua_np = np.array(pb_ua.rotation_quaternion, dtype=np.float64)
            if pb_uat is not None:
                q_counter = compute_upper_arm_twist(
                    q_ua_np,
                    weight=driver_cfg.upper_arm_counter_twist_weight,
                    twist_axis=driver_cfg.twist_axis,
                )
                # Map from UpperArm rest frame to UpperArmTwist rest frame
                q_ua_rest = pb_ua.bone.matrix_local.to_quaternion()
                q_uat_rest = pb_uat.bone.matrix_local.to_quaternion()
                q_map = q_uat_rest.inverted() @ q_ua_rest
                q_local = q_map @ Quaternion(tuple(q_counter)) @ q_map.inverted()
                pb_uat.rotation_mode = "QUATERNION"
                pb_uat.rotation_quaternion = q_local.normalized()

            if pb_pd is not None:
                q_swing = compute_pauldron_rotation(
                    q_ua_np,
                    swing_weight=driver_cfg.pauldron_swing_weight,
                    max_angle_deg=driver_cfg.pauldron_max_angle_deg,
                    twist_axis=driver_cfg.twist_axis,
                )
                q_ua_rest = pb_ua.bone.matrix_local.to_quaternion()
                q_pd_rest = pb_pd.bone.matrix_local.to_quaternion()
                q_map = q_pd_rest.inverted() @ q_ua_rest
                q_local = q_map @ Quaternion(tuple(q_swing)) @ q_map.inverted()
                pb_pd.rotation_mode = "QUATERNION"
                pb_pd.rotation_quaternion = q_local.normalized()

        if pb_hand is not None and pb_fat is not None:
            q_hand_np = np.array(pb_hand.rotation_quaternion, dtype=np.float64)
            q_twist = compute_forearm_twist(
                q_hand_np,
                weight=driver_cfg.forearm_twist_weight,
                twist_axis=driver_cfg.twist_axis,
            )
            pb_la = _pb(f"LowerArm_{side}")
            ref_rest = (pb_la or pb_fat).bone.matrix_local.to_quaternion()
            fat_rest = pb_fat.bone.matrix_local.to_quaternion()
            q_map = fat_rest.inverted() @ ref_rest
            q_local = q_map @ Quaternion(tuple(q_twist)) @ q_map.inverted()
            pb_fat.rotation_mode = "QUATERNION"
            pb_fat.rotation_quaternion = q_local.normalized()

    # Helper_Helmet: tracks 40% of Head rotation relative to Spine_03 (capped at 30 deg)
    pb_helmet = _pb("Helper_Helmet")
    pb_head = _pb("Head")
    pb_spine3 = _pb("Spine_03")
    if pb_helmet is not None and pb_head is not None:
        bpy.context.view_layer.update()
        if pb_spine3 is not None:
            m_sp_delta = pb_spine3.matrix @ pb_spine3.bone.matrix_local.inverted()
        else:
            m_sp_delta = Matrix.Identity(4)
        m_hd_delta = pb_head.matrix @ pb_head.bone.matrix_local.inverted()
        q_rel_arm = (m_sp_delta.inverted() @ m_hd_delta).to_quaternion()

        q_hd_rest = pb_head.bone.matrix_local.to_quaternion()
        q_hlm_rest = pb_helmet.bone.matrix_local.to_quaternion()
        q_rel_hd = q_hd_rest.inverted() @ q_rel_arm @ q_hd_rest
        q_rel_np = quat_normalize(tuple(q_rel_hd), canonical_w=True)
        q_target_np = compute_helmet_rotation(
            q_rel_np,
            track_weight=driver_cfg.helmet_track_weight,
            max_angle_deg=driver_cfg.helmet_max_angle_deg,
        )
        # Helper_Helmet is child of Head (which already rotated by q_rel_np)
        q_delta_hd = quat_mul(quat_conj(q_rel_np), q_target_np)
        q_map = q_hlm_rest.inverted() @ q_hd_rest
        q_local = q_map @ Quaternion(tuple(q_delta_hd)) @ q_map.inverted()
        pb_helmet.rotation_mode = "QUATERNION"
        pb_helmet.rotation_quaternion = q_local.normalized()


def _keyframe_12_rom_poses(
    arm_obj: bpy.types.Object,
    poses: Sequence[ROMPoseSpec],
    bone_map: Mapping[str, str],
    character_height_m: float,
    driver_cfg: DriverConfig,
    enable_twist_drivers: bool = True,
) -> bpy.types.Action:
    """Create a Blender 5.2 Slotted Action with frames 1..12 keyed for all ROM poses."""
    scene = bpy.context.scene
    act = bpy.data.actions.new("_A5_ROM_Gate_Action")
    bind_action_compat(arm_obj, act)

    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"

    for pose in poses:
        scene.frame_set(pose.frame)
        # Stateless reset each pose
        for pb in arm_obj.pose.bones:
            pb.rotation_mode = "QUATERNION"
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
            pb.scale = (1.0, 1.0, 1.0)

        # Optional Pelvis world-space offset (e.g. P10 Deep_Squat_Cover)
        if any(abs(v) > 1e-6 for v in pose.pelvis_offset_norm):
            pelvis_name = bone_map.get("Pelvis")
            if pelvis_name and pelvis_name in arm_obj.pose.bones:
                pb_pelvis = arm_obj.pose.bones[pelvis_name]
                world_off = Vector(
                    (
                        pose.pelvis_offset_norm[0] * character_height_m,
                        pose.pelvis_offset_norm[1] * character_height_m,
                        pose.pelvis_offset_norm[2] * character_height_m,
                    )
                )
                # Convert armature-space offset to bone local space
                rest_rot_inv = pb_pelvis.bone.matrix_local.to_3x3().inverted()
                pb_pelvis.location = rest_rot_inv @ world_off

        # Apply primary pose bone rotations
        for canon_name, euler_deg in pose.bone_rotations_deg.items():
            actual = bone_map.get(canon_name)
            if not actual or actual not in arm_obj.pose.bones:
                continue
            pb = arm_obj.pose.bones[actual]
            eul = Euler([math.radians(float(a)) for a in euler_deg], "XYZ")
            pb.rotation_quaternion = eul.to_quaternion()

        bpy.context.view_layer.update()

        if enable_twist_drivers:
            _apply_drivers_for_current_pose(arm_obj, bone_map, driver_cfg)
            bpy.context.view_layer.update()

        for pb in arm_obj.pose.bones:
            pb.keyframe_insert(data_path="location", frame=pose.frame)
            pb.keyframe_insert(data_path="rotation_quaternion", frame=pose.frame)

    return act


# ---------------------------------------------------------------------------
# Heatmap Painting, BLENDER_WORKBENCH 36-Cell Rendering & Pixel Audit
# ---------------------------------------------------------------------------


def _paint_vertex_heatmap(
    mesh_slices: Sequence[Tuple[bpy.types.Object, int, int]],
    per_vert_stretch: np.ndarray,
    per_vert_bleed_m: np.ndarray,
    per_vert_static_bleed: np.ndarray,
    rigid_mask: np.ndarray,
    thresholds: ROMThresholds,
) -> None:
    """Paint Vertex Color heatmap on all skinned meshes for BLENDER_WORKBENCH rendering."""
    n = per_vert_stretch.shape[0]
    rgba = np.empty((n, 4), dtype=np.float32)

    # Default healthy clay vs subtle steel-blue rigid armor
    rgba[:, :] = np.array([0.76, 0.77, 0.80, 1.0], dtype=np.float32)
    if rigid_mask.size == n and np.any(rigid_mask):
        rgba[rigid_mask] = np.array([0.52, 0.62, 0.74, 1.0], dtype=np.float32)

    # Moderate warning (amber): stretch in (1.45, threshold]
    warn_mask = (per_vert_stretch > 1.45) & (per_vert_stretch <= thresholds.heatmap_stretch_threshold)
    rgba[warn_mask] = np.array([0.95, 0.72, 0.14, 1.0], dtype=np.float32)

    # Critical red heatmap: stretch > 1.8 OR dynamic bleed > 5mm OR static hop bleed > 0.01
    red_mask = (
        (per_vert_stretch > thresholds.heatmap_stretch_threshold)
        | (per_vert_bleed_m > thresholds.heatmap_bleed_threshold_m)
        | (per_vert_static_bleed > thresholds.max_non_adjacent_weight)
    )
    rgba[red_mask] = np.array([0.95, 0.10, 0.08, 1.0], dtype=np.float32)

    for obj, start, end in mesh_slices:
        me = obj.data
        ca = me.color_attributes.get(HEATMAP_ATTR_NAME)
        if ca is None:
            ca = me.color_attributes.new(name=HEATMAP_ATTR_NAME, type="FLOAT_COLOR", domain="POINT")
        me.color_attributes.active_color = ca
        idx = me.color_attributes.find(HEATMAP_ATTR_NAME)
        if idx >= 0:
            me.color_attributes.render_color_index = idx
        ca.data.foreach_set("color", rgba[start:end].ravel())
        me.update()


def audit_rendered_image(
    image_path: str,
    check_edge_clipping: bool = True,
    min_foreground_ratio: float = 0.015,
    max_foreground_ratio: float = 0.90,
    bg_tolerance: float = 0.035,
) -> dict:
    """Pixel-level render gate catching blank frames, flat renders, and border-clipped silhouettes."""
    img = bpy.data.images.load(image_path, check_existing=False)
    try:
        w, h = img.size[0], img.size[1]
        if w < 16 or h < 16:
            return {"passed": False, "warnings": [f"{image_path}: degenerate size {w}x{h}"]}
        arr = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        arr = arr.reshape((h, w, 4))
    finally:
        bpy.data.images.remove(img)

    # Sample all 4 corners and take median RGB so a limb crossing 1 corner does not corrupt bg estimate
    corners = np.concatenate(
        [
            arr[h - 4 : h, 0:4, :].reshape(-1, 4),
            arr[h - 4 : h, w - 4 : w, :].reshape(-1, 4),
            arr[0:4, 0:4, :].reshape(-1, 4),
            arr[0:4, w - 4 : w, :].reshape(-1, 4),
        ],
        axis=0,
    )
    if float(np.median(corners[:, 3])) < 0.05:
        fg = arr[:, :, 3] > 0.10
    else:
        bg_rgb = np.median(corners[:, :3], axis=0)
        fg = np.max(np.abs(arr[:, :, :3] - bg_rgb), axis=2) > bg_tolerance

    fg_ratio = float(fg.mean())
    rgb_std = float(arr[:, :, :3].std())

    warnings: List[str] = []
    if fg_ratio < min_foreground_ratio:
        warnings.append(f"{os.path.basename(image_path)}: blank/empty render (fg_ratio={fg_ratio:.4f})")
    if fg_ratio > max_foreground_ratio:
        warnings.append(
            f"{os.path.basename(image_path)}: subject fills frame / camera inside mesh (fg_ratio={fg_ratio:.4f})"
        )
    if rgb_std < 0.010:
        warnings.append(f"{os.path.basename(image_path)}: flat unshaded render (std={rgb_std:.4f})")

    if check_edge_clipping:
        top_clip = float(fg[h - 2 : h, :].mean())
        bottom_clip = float(fg[0:2, :].mean())
        left_clip = float(fg[:, 0:2].mean())
        right_clip = float(fg[:, w - 2 : w].mean())
        if top_clip > 0.02 or bottom_clip > 0.02 or left_clip > 0.02 or right_clip > 0.02:
            warnings.append(
                f"{os.path.basename(image_path)}: silhouette clipped at frame border "
                f"(top={top_clip:.3f}, bottom={bottom_clip:.3f}, left={left_clip:.3f}, right={right_clip:.3f})"
            )

    return {
        "passed": len(warnings) == 0,
        "fg_ratio": round(fg_ratio, 4),
        "rgb_std": round(rgb_std, 4),
        "warnings": warnings,
    }


def _stitch_contact_sheet_blender(
    cell_paths_2d: Sequence[Sequence[str]],
    output_path: str,
    pose_passed_flags: Optional[Sequence[bool]] = None,
    pad: int = 4,
    status_bar_px: int = 4,
    bg_rgba: Tuple[float, float, float, float] = (0.16, 0.17, 0.19, 1.0),
) -> str:
    """Composite a 2D grid of rendered PNG cells into ``a5_rom_contact_sheet.png``."""
    n_rows = len(cell_paths_2d)
    n_cols = max((len(r) for r in cell_paths_2d), default=0)
    if n_rows == 0 or n_cols == 0:
        raise ValueError("cell_paths_2d must be non-empty")

    first = bpy.data.images.load(cell_paths_2d[0][0], check_existing=False)
    cw, ch = first.size[0], first.size[1]
    bpy.data.images.remove(first)

    out_w = n_cols * cw + (n_cols + 1) * pad
    out_h = n_rows * ch + (n_rows + 1) * pad
    canvas = np.empty((out_h, out_w, 4), dtype=np.float32)
    canvas[:, :] = np.array(bg_rgba, dtype=np.float32)

    for r_idx, row in enumerate(cell_paths_2d):
        y0 = out_h - (r_idx + 1) * (ch + pad)
        for c_idx, path in enumerate(row):
            x0 = pad + c_idx * (cw + pad)
            im = bpy.data.images.load(path, check_existing=False)
            try:
                buf = np.empty(cw * ch * 4, dtype=np.float32)
                im.pixels.foreach_get(buf)
                canvas[y0 : y0 + ch, x0 : x0 + cw, :] = buf.reshape((ch, cw, 4))
            finally:
                bpy.data.images.remove(im)

        # Crisp status stripe along left pad of each pose row (green = PASS, red = FAIL)
        if pose_passed_flags is not None and r_idx < len(pose_passed_flags):
            stripe = (
                np.array([0.16, 0.78, 0.34, 1.0], dtype=np.float32)
                if pose_passed_flags[r_idx]
                else np.array([0.92, 0.16, 0.14, 1.0], dtype=np.float32)
            )
            sw = min(status_bar_px, pad)
            if sw > 0:
                canvas[y0 : y0 + ch, 0:sw, :] = stripe

    os.makedirs(os.path.dirname(os.path.abspath(output_path)), exist_ok=True)
    out_img = bpy.data.images.new("_A5_ROM_ContactSheet", width=out_w, height=out_h, alpha=True)
    try:
        out_img.pixels.foreach_set(canvas.ravel())
        out_img.filepath_raw = output_path
        out_img.file_format = "PNG"
        out_img.save()
    finally:
        bpy.data.images.remove(out_img)
    return output_path


def _render_36_cell_contact_sheet(
    arm_obj: bpy.types.Object,
    mesh_slices: Sequence[Tuple[bpy.types.Object, int, int]],
    poses: Sequence[ROMPoseSpec],
    pose_eval_cache: Sequence[dict],
    per_vert_static_bleed: np.ndarray,
    rigid_mask: np.ndarray,
    bone_map: Mapping[str, str],
    thresholds: ROMThresholds,
    output_path: str,
    character_height_m: float,
    cell_resolution: Tuple[int, int] = (240, 240),
) -> dict:
    """Render 12 Poses x 3 Views (Front / Side / Focus Close-up) using BLENDER_WORKBENCH."""
    scene = bpy.context.scene
    prev_state = {
        "camera": scene.camera,
        "engine": scene.render.engine,
        "res_x": scene.render.resolution_x,
        "res_y": scene.render.resolution_y,
        "res_pct": scene.render.resolution_percentage,
        "file_format": scene.render.image_settings.file_format,
        "filepath": scene.render.filepath,
        "frame": scene.frame_current,
        "world": scene.world,
        "view_transform": scene.view_settings.view_transform,
        "look": scene.view_settings.look,
        "light": scene.display.shading.light,
        "color_type": scene.display.shading.color_type,
        "film_transparent": scene.render.film_transparent,
    }

    temp_world = None
    cam_obj = None
    audit_warnings: List[str] = []
    cell_audits: List[dict] = []

    try:
        # Blender 5.2 rule: ALWAYS use BLENDER_WORKBENCH for fast deterministic contact sheets
        scene.render.engine = "BLENDER_WORKBENCH"
        sh = scene.display.shading
        sh.light = "STUDIO"
        sh.color_type = "VERTEX"
        scene.view_settings.view_transform = "Standard"
        scene.view_settings.look = "None"
        scene.render.film_transparent = False
        scene.render.resolution_x = int(cell_resolution[0])
        scene.render.resolution_y = int(cell_resolution[1])
        scene.render.resolution_percentage = 100
        scene.render.image_settings.file_format = "PNG"

        temp_world = bpy.data.worlds.new("_A5_ROM_World")
        temp_world.color = (0.86, 0.88, 0.91)
        scene.world = temp_world

        cam_data = bpy.data.cameras.new("_A5_ROM_Cam")
        cam_data.lens = 45.0
        cam_data.clip_start = 0.02
        cam_data.clip_end = 100.0
        cam_obj = bpy.data.objects.new("_A5_ROM_Cam", cam_data)
        scene.collection.objects.link(cam_obj)
        scene.camera = cam_obj

        mw = arm_obj.matrix_world
        pose_passed_flags = [bool(c["passed"]) for c in pose_eval_cache]

        with tempfile.TemporaryDirectory(prefix="a5_rom_cells_") as tmpdir:
            grid_paths: List[List[str]] = []
            for pose, cache in zip(poses, pose_eval_cache):
                scene.frame_set(pose.frame)
                bpy.context.view_layer.update()

                _paint_vertex_heatmap(
                    mesh_slices=mesh_slices,
                    per_vert_stretch=cache["per_vert_stretch"],
                    per_vert_bleed_m=cache["per_vert_bleed_m"],
                    per_vert_static_bleed=per_vert_static_bleed,
                    rigid_mask=rigid_mask,
                    thresholds=thresholds,
                )

                verts = cache["posed_verts"]
                vmin = verts.min(axis=0)
                vmax = verts.max(axis=0)
                center = Vector(((vmin + vmax) * 0.5).tolist())
                span = vmax - vmin
                max_dim = float(max(span[0], span[1], span[2], 0.5))
                # Frame comfortably so extreme overhead reach / squat never clips borders
                full_dist = max_dim * 1.95

                # Determine Focus Close-up target around pose.focus_bone
                focus_bname = bone_map.get(pose.focus_bone)
                if focus_bname and focus_bname in arm_obj.pose.bones:
                    pb_f = arm_obj.pose.bones[focus_bname]
                    focus_target = mw @ pb_f.head.lerp(pb_f.tail, 0.35)
                else:
                    focus_target = center.copy()
                focus_dist = max(0.85, character_height_m * pose.focus_radius_scale * 4.0)

                views = (
                    ("front", center, Vector((0.0, -1.0, 0.06)).normalized(), full_dist, True),
                    ("side", center, Vector((1.0, 0.0, 0.06)).normalized(), full_dist, True),
                    ("focus", focus_target, Vector((0.45, -0.86, 0.22)).normalized(), focus_dist, False),
                )

                row_paths: List[str] = []
                for tag, tgt, vdir, dist, clip_check in views:
                    cam_obj.location = tgt + vdir * dist
                    look = (tgt - cam_obj.location).normalized()
                    cam_obj.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
                    cell_path = os.path.join(tmpdir, f"{pose.pose_id}_{tag}.png")
                    scene.render.filepath = cell_path
                    bpy.ops.render.render(write_still=True)
                    row_paths.append(cell_path)

                    audit = audit_rendered_image(cell_path, check_edge_clipping=clip_check)
                    cell_audits.append(
                        {
                            "pose_id": pose.pose_id,
                            "view": tag,
                            "passed": audit["passed"],
                            "fg_ratio": audit.get("fg_ratio"),
                            "rgb_std": audit.get("rgb_std"),
                        }
                    )
                    if not audit["passed"]:
                        audit_warnings.extend(audit["warnings"])

                grid_paths.append(row_paths)

            _stitch_contact_sheet_blender(
                cell_paths_2d=grid_paths,
                output_path=output_path,
                pose_passed_flags=pose_passed_flags,
            )

        # Verify stitched sheet is non-degenerate and shaded (each of the 36 cells was audited individually)
        sheet_audit = audit_rendered_image(
            output_path,
            check_edge_clipping=False,
            min_foreground_ratio=0.01,
            max_foreground_ratio=0.995,
        )
        if not sheet_audit["passed"]:
            audit_warnings.extend(sheet_audit["warnings"])

    finally:
        scene.camera = prev_state["camera"]
        scene.render.engine = prev_state["engine"]
        scene.render.resolution_x = prev_state["res_x"]
        scene.render.resolution_y = prev_state["res_y"]
        scene.render.resolution_percentage = prev_state["res_pct"]
        scene.render.image_settings.file_format = prev_state["file_format"]
        scene.render.filepath = prev_state["filepath"]
        scene.frame_set(prev_state["frame"])
        scene.world = prev_state["world"]
        scene.view_settings.view_transform = prev_state["view_transform"]
        scene.view_settings.look = prev_state["look"]
        scene.display.shading.light = prev_state["light"]
        scene.display.shading.color_type = prev_state["color_type"]
        scene.render.film_transparent = prev_state["film_transparent"]
        if cam_obj is not None and cam_obj.name in bpy.data.objects:
            cdata = cam_obj.data
            bpy.data.objects.remove(cam_obj, do_unlink=True)
            if cdata and cdata.users == 0:
                bpy.data.cameras.remove(cdata)
        if temp_world is not None and temp_world.name in bpy.data.worlds:
            bpy.data.worlds.remove(temp_world)

    return {
        "passed": len(audit_warnings) == 0,
        "contact_sheet_path": os.path.abspath(output_path),
        "cell_count": len(cell_audits),
        "layout": f"{len(poses)}x3",
        "warnings": audit_warnings,
    }


# ---------------------------------------------------------------------------
# Main Public Gate Entrypoints
# ---------------------------------------------------------------------------


def _build_pose_joint_bands(
    joint_band_defs: Sequence[JointBandDefinition],
    bone_map: Mapping[str, str],
    bone_idx_map: Mapping[str, int],
    owner_bones: np.ndarray,
    vertex_weights: Sequence[Sequence[Tuple[int, float]]],
    rest_endpoints: Mapping[str, Tuple[np.ndarray, np.ndarray]],
    posed_endpoints: Mapping[str, Tuple[np.ndarray, np.ndarray]],
    n_verts: int,
) -> Tuple[List[dict], np.ndarray]:
    """Assemble joint band descriptors and a combined joint-band vertex mask."""
    bands: List[dict] = []
    # Precompute membership per bone index for fast limb masking
    bone_to_verts: Dict[int, List[int]] = {}
    for vi, wlist in enumerate(vertex_weights):
        for bidx, w in wlist:
            if w > 0.05:
                bone_to_verts.setdefault(bidx, []).append(vi)

    any_band_vert = np.zeros(n_verts, dtype=bool)
    for jdef in joint_band_defs:
        p_actual = bone_map.get(jdef.parent_bone)
        c_actual = bone_map.get(jdef.child_bone)
        if not p_actual or not c_actual:
            continue
        if p_actual not in rest_endpoints or c_actual not in rest_endpoints:
            continue

        rp_h, _ = rest_endpoints[p_actual]
        rj, rc_t = rest_endpoints[c_actual]
        pp_h, _ = posed_endpoints[p_actual]
        pj, pc_t = posed_endpoints[c_actual]

        vmask = np.zeros(n_verts, dtype=bool)
        for canon_lb in jdef.limb_bones:
            lb_actual = bone_map.get(canon_lb)
            if lb_actual and lb_actual in bone_idx_map:
                bidx = bone_idx_map[lb_actual]
                v_list = bone_to_verts.get(bidx)
                if v_list:
                    vmask[v_list] = True
                vmask |= owner_bones == bidx

        any_band_vert |= vmask
        bands.append(
            {
                "name": jdef.name,
                "rest_parent_head": rp_h,
                "rest_joint": rj,
                "rest_child_tail": rc_t,
                "posed_parent_head": pp_h,
                "posed_joint": pj,
                "posed_child_tail": pc_t,
                "band_half_ratio": jdef.band_half_ratio,
                "center_t_on_child": jdef.center_t_on_child,
                "vertex_mask": vmask,
            }
        )

    return bands, any_band_vert


def run_rom_stress_gate(
    output_dir: Optional[str] = None,
    armature_name: Optional[str] = None,
    profile_name: str = "tps_heavy_armored",
    bone_aliases: Optional[Mapping[str, str]] = None,
    rigid_mask: Optional[object] = None,
    rigid_mesh_names: Optional[Sequence[str]] = None,
    enable_twist_drivers: bool = True,
    driver_config: Optional[DriverConfig] = None,
    thresholds: Optional[ROMThresholds] = None,
    render_contact_sheet: bool = True,
    cell_resolution: Tuple[int, int] = (240, 240),
) -> dict:
    """Run full Station A5 12-Pose ROM Stress Test Gate on the active Blender scene."""
    profile: ROMProfile = get_rom_profile(profile_name)
    th = thresholds or profile.thresholds
    dcfg = driver_config or profile.drivers

    arm_obj = find_target_armature(armature_name=armature_name)
    mesh_objs = find_skinned_meshes(arm_obj)
    topo = _extract_combined_topology_and_weights(
        arm_obj=arm_obj,
        mesh_objs=mesh_objs,
        rigid_mask=rigid_mask,
        rigid_mesh_names=rigid_mesh_names,
    )
    bone_names = topo["bone_names"]
    bone_idx_map = topo["bone_idx_map"]
    bone_map = resolve_bone_map(bone_names, custom_aliases=bone_aliases)

    # Save original armature animation state so gate execution is non-destructive
    prev_action = arm_obj.animation_data.action if arm_obj.animation_data else None
    prev_slot = (
        getattr(arm_obj.animation_data, "action_slot", None)
        if arm_obj.animation_data
        else None
    )
    prev_frame = bpy.context.scene.frame_current
    temp_action = None

    try:
        # Gate 4: Static Weight & Rig Hygiene
        hygiene_res = evaluate_rig_and_weight_hygiene(
            vertex_weights=topo["vertex_weights"],
            deform_bone_mask=topo["deform_mask"],
            armature_transform=_object_transform_dict(arm_obj),
            mesh_transforms=[_object_transform_dict(m) for m in mesh_objs],
            bone_names=bone_names,
            thresholds=th,
        )

        # Gate 2b: Static Weight-Table Topological Hop-Distance Audit
        hop_res = audit_weight_hop_bleed(
            vertex_weights=topo["vertex_weights"],
            bone_names=bone_names,
            bone_parents=topo["bone_parents"],
            thresholds=th,
        )

        # Measure rest height on neutral pose before keyframing
        for pb in arm_obj.pose.bones:
            pb.rotation_mode = "QUATERNION"
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
            pb.scale = (1.0, 1.0, 1.0)
        bpy.context.view_layer.update()
        depsgraph = bpy.context.evaluated_depsgraph_get()
        rest_verts = _extract_evaluated_world_verts(mesh_objs, depsgraph)
        char_height = float(max(0.25, rest_verts[:, 2].max() - rest_verts[:, 2].min()))

        # Author Blender 5.2 Slotted Action for P01..P12 (frames 1..12)
        temp_action = _keyframe_12_rom_poses(
            arm_obj=arm_obj,
            poses=profile.poses,
            bone_map=bone_map,
            character_height_m=char_height,
            driver_cfg=dcfg,
            enable_twist_drivers=enable_twist_drivers,
        )

        # Evaluate P01 (frame 1) as authoritative rest reference
        scene = bpy.context.scene
        scene.frame_set(profile.poses[0].frame)
        bpy.context.view_layer.update()
        depsgraph = bpy.context.evaluated_depsgraph_get()
        rest_verts = _extract_evaluated_world_verts(mesh_objs, depsgraph)
        rest_bone_mats, rest_endpoints = _extract_bone_world_matrices(arm_obj, bone_names)

        all_failure_cats: List[str] = list(hygiene_res["failure_categories"])
        all_failure_reasons: List[str] = list(hygiene_res["failures"])
        if not hop_res["passed"]:
            all_failure_cats.append("weight_bleed")
            all_failure_reasons.extend(hop_res["failures"])

        pose_reports: List[dict] = []
        pose_eval_cache: List[dict] = []

        worst_rho_rad = float("inf")
        worst_rho_area_min = float("inf")
        worst_rho_area_max = 0.0
        worst_bleed_p99 = 0.0
        worst_bleed_max = 0.0
        worst_cloth_p999 = 1.0
        worst_cloth_max = 1.0
        worst_cloth_min = 1.0
        worst_rigid_p99 = 1.0
        worst_rigid_p01 = 1.0
        worst_normal_inv = 0.0

        tris = topo["triangles"]
        edges = topo["edges"]
        owner_bones = topo["owner_bones"]
        tri_owners = topo["tri_owners"]
        rigid_arr = topo["rigid_mask"]

        for pose in profile.poses:
            scene.frame_set(pose.frame)
            bpy.context.view_layer.update()
            depsgraph = bpy.context.evaluated_depsgraph_get()
            posed_verts = _extract_evaluated_world_verts(mesh_objs, depsgraph)
            posed_bone_mats, posed_endpoints = _extract_bone_world_matrices(arm_obj, bone_names)

            # Gate 1: Joint Volume Collapse
            bands, band_vmask = _build_pose_joint_bands(
                joint_band_defs=profile.joint_bands,
                bone_map=bone_map,
                bone_idx_map=bone_idx_map,
                owner_bones=owner_bones,
                vertex_weights=topo["vertex_weights"],
                rest_endpoints=rest_endpoints,
                posed_endpoints=posed_endpoints,
                n_verts=topo["vertex_count"],
            )
            vol_res = evaluate_joint_volume_collapse(
                rest_verts=rest_verts,
                posed_verts=posed_verts,
                triangles=tris,
                joint_bands=bands,
                thresholds=th,
            )

            # Gate 2a: Dynamic Isolated-Pose Weight Bleed
            static_bidxs = []
            for canon_sb in pose.static_bleed_check_bones:
                actual_sb = bone_map.get(canon_sb)
                if actual_sb and actual_sb in bone_idx_map:
                    static_bidxs.append(bone_idx_map[actual_sb])
            bleed_res = evaluate_dynamic_weight_bleed(
                rest_verts=rest_verts,
                posed_verts=posed_verts,
                owner_bone_indices=owner_bones,
                static_bone_indices=static_bidxs,
                rest_bone_mats=rest_bone_mats,
                posed_bone_mats=posed_bone_mats,
                thresholds=th,
            )

            # Gate 3: Edge Stretch / Compression / Rigid Armor / Normal Inversion
            band_tri_mask = (
                (band_vmask[tris].sum(axis=1) >= 2) if tris.shape[0] > 0 else np.zeros(0, dtype=bool)
            )
            edge_res = evaluate_edge_and_normal_metrics(
                rest_verts=rest_verts,
                posed_verts=posed_verts,
                triangles=tris,
                rigid_vertex_mask=rigid_arr,
                character_height_m=char_height,
                joint_band_tri_mask=band_tri_mask,
                tri_owner_bones=tri_owners,
                rest_bone_mats=rest_bone_mats,
                posed_bone_mats=posed_bone_mats,
                edges=edges,
                thresholds=th,
                vertex_weights=topo["vertex_weights"],
            )

            p_cats: List[str] = []
            p_reasons: List[str] = []
            if not vol_res["passed"]:
                p_cats.append("volume_collapse")
                p_reasons.extend(vol_res["failures"])
            if not bleed_res["passed"]:
                p_cats.append("weight_bleed")
                p_reasons.extend(bleed_res["failures"])
            if not edge_res["passed"]:
                p_cats.extend(edge_res["failure_categories"])
                p_reasons.extend(edge_res["failures"])

            p_cats = sorted(set(p_cats))
            pose_passed = len(p_reasons) == 0
            all_failure_cats.extend(p_cats)
            all_failure_reasons.extend(f"[{pose.pose_id} {pose.name}] {r}" for r in p_reasons)

            # Update aggregate worst-case summaries
            if vol_res["min_rho_rad"] is not None:
                worst_rho_rad = min(worst_rho_rad, vol_res["min_rho_rad"])
            if vol_res["min_rho_area"] is not None:
                worst_rho_area_min = min(worst_rho_area_min, vol_res["min_rho_area"])
            if vol_res["max_rho_area"] is not None:
                worst_rho_area_max = max(worst_rho_area_max, vol_res["max_rho_area"])
            worst_bleed_p99 = max(worst_bleed_p99, bleed_res["p99_m"])
            worst_bleed_max = max(worst_bleed_max, bleed_res["max_m"])
            worst_cloth_p999 = max(worst_cloth_p999, edge_res["cloth"]["p99_9"])
            worst_cloth_max = max(worst_cloth_max, edge_res["cloth"]["max"])
            worst_cloth_min = min(worst_cloth_min, edge_res["cloth"]["min"])
            worst_rigid_p99 = max(worst_rigid_p99, edge_res["rigid_armor"]["p99"])
            worst_rigid_p01 = min(worst_rigid_p01, edge_res["rigid_armor"]["p01"])
            worst_normal_inv = max(worst_normal_inv, edge_res["normals"]["inverted_fraction"])

            pose_reports.append(
                {
                    "pose_id": pose.pose_id,
                    "name": pose.name,
                    "frame": pose.frame,
                    "passed": pose_passed,
                    "volume_collapse": vol_res,
                    "weight_bleed": {
                        "passed": bleed_res["passed"],
                        "checked_vertex_count": bleed_res["checked_vertex_count"],
                        "p99_m": bleed_res["p99_m"],
                        "max_m": bleed_res["max_m"],
                        "failures": bleed_res["failures"],
                    },
                    "edge_and_normals": {
                        "passed": edge_res["passed"],
                        "cloth": edge_res["cloth"],
                        "rigid_armor": edge_res["rigid_armor"],
                        "normals": edge_res["normals"],
                        "failures": edge_res["failures"],
                    },
                    "failure_categories": p_cats,
                    "failure_reasons": p_reasons,
                }
            )
            pose_eval_cache.append(
                {
                    "passed": pose_passed,
                    "posed_verts": posed_verts,
                    "per_vert_stretch": edge_res["per_vertex_max_stretch"],
                    "per_vert_bleed_m": bleed_res["per_vertex_bleed_m"],
                }
            )

        # Gate 5: 36-cell BLENDER_WORKBENCH Heatmap Contact Sheet
        render_res = {
            "passed": True,
            "contact_sheet_path": None,
            "cell_count": 0,
            "layout": f"{len(profile.poses)}x3",
            "warnings": [],
        }
        if render_contact_sheet and output_dir:
            os.makedirs(output_dir, exist_ok=True)
            sheet_path = os.path.join(output_dir, "a5_rom_contact_sheet.png")
            render_res = _render_36_cell_contact_sheet(
                arm_obj=arm_obj,
                mesh_slices=topo["mesh_slices"],
                poses=profile.poses,
                pose_eval_cache=pose_eval_cache,
                per_vert_static_bleed=hop_res["per_vertex_static_bleed"],
                rigid_mask=rigid_arr,
                bone_map=bone_map,
                thresholds=th,
                output_path=sheet_path,
                character_height_m=char_height,
                cell_resolution=cell_resolution,
            )
            if not render_res["passed"]:
                all_failure_cats.append("render_audit")
                all_failure_reasons.extend(render_res["warnings"])

        unique_cats = sorted(set(all_failure_cats))
        overall_passed = len(all_failure_reasons) == 0

        report = {
            "passed": overall_passed,
            "profile": profile.name,
            "armature": arm_obj.name,
            "meshes": [m.name for m in mesh_objs],
            "vertex_count": topo["vertex_count"],
            "triangle_count": int(tris.shape[0]),
            "rigid_vertex_count": int(np.sum(rigid_arr)),
            "character_height_m": round(char_height, 4),
            "twist_drivers_enabled": bool(enable_twist_drivers),
            "failure_categories": unique_cats,
            "failure_reasons": all_failure_reasons,
            "static_checks": {
                "hygiene": hygiene_res,
                "hop_bleed": {
                    "passed": hop_res["passed"],
                    "violating_vertex_count": hop_res["violating_vertex_count"],
                    "max_bleed_weight": hop_res["max_bleed_weight"],
                    "max_hop_distance": hop_res["max_hop_distance"],
                    "samples": hop_res["samples"],
                    "failures": hop_res["failures"],
                },
            },
            "aggregate": {
                "poses_total": len(pose_reports),
                "poses_passed": sum(1 for p in pose_reports if p["passed"]),
                "min_rho_rad": round(worst_rho_rad, 4) if worst_rho_rad < float("inf") else None,
                "min_rho_area": round(worst_rho_area_min, 4)
                if worst_rho_area_min < float("inf")
                else None,
                "max_rho_area": round(worst_rho_area_max, 4) if worst_rho_area_max > 0.0 else None,
                "max_bleed_p99_m": round(worst_bleed_p99, 6),
                "max_bleed_m": round(worst_bleed_max, 6),
                "max_cloth_stretch_p99_9": round(worst_cloth_p999, 4),
                "max_cloth_stretch": round(worst_cloth_max, 4),
                "min_cloth_compress": round(worst_cloth_min, 4),
                "max_rigid_p99": round(worst_rigid_p99, 4),
                "min_rigid_p01": round(worst_rigid_p01, 4),
                "max_normal_inversion_fraction": round(worst_normal_inv, 6),
            },
            "poses": pose_reports,
            "render": render_res,
        }

        if output_dir:
            os.makedirs(output_dir, exist_ok=True)
            report_path = os.path.join(output_dir, "a5_rom_report.json")
            with open(report_path, "w", encoding="utf-8") as f:
                json.dump(report, f, indent=2, ensure_ascii=False)
            report["report_path"] = os.path.abspath(report_path)

        return report
    finally:
        # Cleanly restore armature state and drop temporary ROM action
        if arm_obj.animation_data is not None:
            arm_obj.animation_data.action = prev_action
            if prev_slot is not None and hasattr(arm_obj.animation_data, "action_slot"):
                try:
                    arm_obj.animation_data.action_slot = prev_slot
                except Exception:
                    pass
        if temp_action is not None and temp_action.name in bpy.data.actions:
            bpy.data.actions.remove(temp_action)
        bpy.context.scene.frame_set(prev_frame)


def run_rom_stress_gate_on_blend(
    blend_path: str,
    output_dir: str,
    **kwargs,
) -> dict:
    """Open ``blend_path`` cleanly in headless Blender and execute Station A5 ROM gate."""
    abs_blend = os.path.abspath(os.path.expanduser(blend_path))
    bpy.ops.wm.open_mainfile(filepath=abs_blend)
    return run_rom_stress_gate(output_dir=output_dir, **kwargs)


def _parse_cli_args(argv: Sequence[str]) -> argparse.Namespace:
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser(description="Station A5 12-Pose ROM Stress Test Quality Gate")
    parser.add_argument("--blend", required=True, help="Path to rigged character .blend file")
    parser.add_argument("--output-dir", required=True, help="Directory for report JSON & contact sheet PNG")
    parser.add_argument("--profile", default="tps_heavy_armored", help="ROM profile preset name")
    parser.add_argument("--armature", default=None, help="Optional explicit armature object name")
    parser.add_argument("--aliases-json", default=None, help="Optional JSON file mapping canonical -> rig bone names")
    parser.add_argument("--no-render", action="store_true", help="Skip 36-cell contact sheet rendering")
    parser.add_argument("--disable-twist-drivers", action="store_true", help="Disable Twist/Helper drivers (negative test)")
    parser.add_argument("--cell-size", type=int, default=240, help="Square pixel resolution per contact-sheet cell")
    return parser.parse_args(argv)


def main(argv: Optional[Sequence[str]] = None) -> int:
    args = _parse_cli_args(sys.argv if argv is None else argv)
    aliases = None
    if args.aliases_json:
        with open(args.aliases_json, "r", encoding="utf-8") as f:
            aliases = json.load(f)

    report = run_rom_stress_gate_on_blend(
        blend_path=args.blend,
        output_dir=args.output_dir,
        armature_name=args.armature,
        profile_name=args.profile,
        bone_aliases=aliases,
        enable_twist_drivers=not args.disable_twist_drivers,
        render_contact_sheet=not args.no_render,
        cell_resolution=(args.cell_size, args.cell_size),
    )
    print(
        json.dumps(
            {
                "passed": report["passed"],
                "profile": report["profile"],
                "failure_categories": report["failure_categories"],
                "report_path": report.get("report_path"),
                "contact_sheet_path": report["render"].get("contact_sheet_path"),
            },
            indent=2,
        )
    )
    return 0 if report["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
