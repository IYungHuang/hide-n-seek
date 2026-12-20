"""One-shot, zero-manual-tuning Hunyuan3D-2mv character onboarding script for hide-n-seek.

Enforces 5 hard invariants so new characters never require multi-stage manual rig/weight fixes:
1. Pre-rig UV-seam vertex weld + normal recalc (prevents glTF open-edge Bone Heat failure).
2. Hard gate: ABORTS if Blender falls back to ENVELOPE_FALLBACK instead of ARMATURE_AUTO.
3. Generic anatomical arm/leg cross-bleed barrier (prevents heavy forearms/coats/tools inheriting thigh/pelvis weights).
4. Exact auto-measured arm_angle_deg written directly to manifest_v2.json + Built-in RP MetallicGlossMap packing.
5. Automatic extreme-pose deformation render (<id>_pose_gate.png) for instant visual sign-off before Unity import.

Usage:
  /Applications/Blender.app/Contents/MacOS/Blender -b --python tools/character_factory/onboard_hunyuan_character.py -- \
      --id <CharacterId> --glb <painted.glb> --pbr-zip <painted_pbr.zip> --height 1.85 --tris 16000
"""

from __future__ import annotations

import argparse
import json
import math
import sys
import zipfile
from pathlib import Path

import bpy
import bmesh
import numpy as np
from mathutils import Vector, Euler

REPO_ROOT = Path(__file__).resolve().parents[2]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tools.character_factory.pipeline_a import rig_builder, weight_engine
from tools.character_factory.exporters.export_fbx import export_fbx


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="One-shot Hunyuan3D character onboarder.")
    p.add_argument("--id", required=True, help="Character ID (e.g. FacilityArchivist_v1)")
    p.add_argument("--glb", required=True, help="Path to *_painted.glb")
    p.add_argument("--pbr-zip", required=True, help="Path to *_painted_pbr.zip")
    p.add_argument("--height", type=float, default=1.80, help="Target metric height (m)")
    p.add_argument("--tris", type=int, default=16000, help="Target triangle budget")
    p.add_argument("--preview-dir", default="/tmp/character_onboard_previews", help="Output dir for pose gate render")
    return p.parse_args(argv)


def extract_and_pack_pbr(zip_path: Path, char_id: str, tex_dir: Path) -> dict[str, Path]:
    from PIL import Image

    tex_dir.mkdir(parents=True, exist_ok=True)
    out: dict[str, Path] = {}
    with zipfile.ZipFile(zip_path, "r") as zf:
        for name in zf.namelist():
            low = name.lower()
            if low.endswith("_roughness.jpg") or low.endswith("_roughness.png"):
                dst = tex_dir / f"{char_id}_Roughness{Path(name).suffix}"
                dst.write_bytes(zf.read(name))
                out["roughness"] = dst
            elif low.endswith("_metallic.jpg") or low.endswith("_metallic.png"):
                dst = tex_dir / f"{char_id}_Metallic{Path(name).suffix}"
                dst.write_bytes(zf.read(name))
                out["metallic"] = dst
            elif (low.endswith(".jpg") or low.endswith(".png")) and "rough" not in low and "metal" not in low:
                dst = tex_dir / f"{char_id}_Albedo{Path(name).suffix}"
                dst.write_bytes(zf.read(name))
                out["albedo"] = dst

    if "albedo" in out:
        alb = Image.open(out["albedo"]).convert("RGB")
        w, h = alb.size
        met = np.array(Image.open(out["metallic"]).convert("L").resize((w, h)), dtype=np.uint8) if "metallic" in out else np.full((h, w), 20, dtype=np.uint8)
        rgh = np.array(Image.open(out["roughness"]).convert("L").resize((w, h)), dtype=np.uint8) if "roughness" in out else np.full((h, w), 175, dtype=np.uint8)
        mg = np.stack([met, met, met, (255 - rgh).astype(np.uint8)], axis=-1)
        mg_path = tex_dir / f"{char_id}_MetallicGlossMap.png"
        Image.fromarray(mg, mode="RGBA").save(mg_path)
        out["metallic_gloss"] = mg_path
    return out


def strip_arm_leg_cross_bleed(mesh_obj, arm_obj):
    """Generic anatomical barrier: vertices clearly in the arm/forearm outer zone cannot inherit leg/pelvis weights."""
    bone_names = [b.name for b in arm_obj.data.bones if b.use_deform]
    if "UpperArm_L" not in bone_names or "UpperArm_R" not in bone_names:
        return 0
    W = weight_engine.read_weights(mesh_obj, bone_names)
    co, _ = weight_engine.mesh_arrays(mesh_obj)

    sh_l = arm_obj.data.bones["UpperArm_L"].head_local
    sh_r = arm_obj.data.bones["UpperArm_R"].head_local
    hip_l = arm_obj.data.bones["Thigh_L"].head_local if "Thigh_L" in bone_names else Vector((0.1, 0, 0.9))
    outer_x = max(abs(sh_l.x), abs(sh_r.x)) * 1.15
    leg_bones = [bone_names.index(b) for b in ("Thigh_L", "Thigh_R", "Calf_L", "Calf_R", "Foot_L", "Foot_R", "Pelvis") if b in bone_names]

    cleaned = 0
    for i in range(len(co)):
        x, _, z = co[i]
        if abs(x) > outer_x and z > hip_l.z * 0.45 and z < max(sh_l.z, sh_r.z) + 0.08:
            had_bleed = any(W[i, bi] > 1e-4 for bi in leg_bones)
            if had_bleed:
                for bi in leg_bones:
                    W[i, bi] = 0.0
                s = W[i].sum()
                if s > 1e-6:
                    W[i] /= s
                    cleaned += 1
    if cleaned > 0:
        weight_engine.write_weights(mesh_obj, W, bone_names)
    return cleaned


def main():
    args = parse_args()
    cid = args.id
    out_dir = REPO_ROOT / "Assets/Art/Characters" / cid
    tex_dir = out_dir / "Textures"
    preview_dir = Path(args.preview_dir)
    preview_dir.mkdir(parents=True, exist_ok=True)

    textures = extract_and_pack_pbr(Path(args.pbr_zip), cid, tex_dir)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(args.glb))
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    mesh_obj = bpy.context.view_layer.objects.active
    for o in list(bpy.data.objects):
        if o != mesh_obj:
            bpy.data.objects.remove(o, do_unlink=True)
    mesh_obj.parent = None
    mesh_obj.name = f"{cid}_Mesh"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Normalize orientation (-Y front -> Unity +Z), center X/Y, ground Z=0, exact height
    verts = [mesh_obj.matrix_world @ v.co for v in mesh_obj.data.vertices]
    min_x, max_x = min(v.x for v in verts), max(v.x for v in verts)
    min_y, max_y = min(v.y for v in verts), max(v.y for v in verts)
    min_z, max_z = min(v.z for v in verts), max(v.z for v in verts)
    cur_h = max(max_z - min_z, 1e-4)
    foot_ys = [v.y for v in verts if v.z <= min_z + cur_h * 0.08]
    if foot_ys and (sum(foot_ys) / len(foot_ys)) > 0.5 * (min_y + max_y):
        mesh_obj.rotation_euler = (0.0, 0.0, math.pi)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
        verts = [mesh_obj.matrix_world @ v.co for v in mesh_obj.data.vertices]
        min_x, max_x = min(v.x for v in verts), max(v.x for v in verts)
        min_y, max_y = min(v.y for v in verts), max(v.y for v in verts)
        min_z, max_z = min(v.z for v in verts), max(v.z for v in verts)

    scale = args.height / cur_h
    mesh_obj.location = (-0.5 * (min_x + max_x) * scale, -0.5 * (min_y + max_y) * scale, -min_z * scale)
    mesh_obj.scale = (scale, scale, scale)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # INVARIANT 1: Weld glTF UV-seam duplicate vertices & fix normals BEFORE decimate & Bone Heat
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    tri_count = sum(len(p.vertices) - 2 for p in mesh_obj.data.polygons)
    if tri_count > args.tris * 1.25:
        mod = mesh_obj.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = max(0.25, min(0.95, args.tris / float(tri_count)))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=0.0001)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    if "albedo" in textures:
        mat = bpy.data.materials.new(name=f"Mat_{cid}_Body_Mat")
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(str(textures["albedo"]), check_existing=True)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        mesh_obj.data.materials.clear()
        mesh_obj.data.materials.append(mat)

    # Fit native A-pose canonical skeleton & bind weights
    layout_res = rig_builder.fit_native_apose_layout(mesh_obj, finger_tier="none")
    layout = layout_res[0] if isinstance(layout_res, tuple) else layout_res
    arm_obj = rig_builder.build_canonical_rig(name=f"{cid}_Armature", layout=layout, finger_tier="none", height_m=args.height)
    rig_rep = rig_builder.validate_rig(arm_obj, finger_tier="none")
    arm_deg = round(float(rig_rep["arm_angle_deg"]["L"]), 2)

    weight_report = weight_engine.bind_organic_cloth(mesh_obj, arm_obj, smooth_repeat=4)

    # INVARIANT 2: Hard-fail if Bone Heat fell back to ENVELOPE_FALLBACK
    if weight_report.get("base_method") != "ARMATURE_AUTO":
        raise RuntimeError(f"[{cid}] Weight gate FAILED: base_method={weight_report.get('base_method')} (expected ARMATURE_AUTO)")
    if weight_report.get("stored_zero_weight_vertices", 1) != 0:
        raise RuntimeError(f"[{cid}] Weight gate FAILED: zero_weight_vertices={weight_report.get('stored_zero_weight_vertices')}")

    # INVARIANT 3: Generic arm-vs-leg cross-bleed cleanup
    cleaned = strip_arm_leg_cross_bleed(mesh_obj, arm_obj)

    # INVARIANT 4: Export FBX + exact manifest_v2.json
    fbx_path = out_dir / f"{cid}.fbx"
    export_fbx(str(fbx_path), [arm_obj, mesh_obj])

    template = json.loads((REPO_ROOT / "Assets/Art/Characters/TallNun_v1/manifest_v2.json").read_text())
    manifest = {
        "schema_version": "2.0",
        "character_id": cid,
        "rig_archetype": "humanoid_core",
        "finger_tier": "none",
        "height_m": args.height,
        "canonical_pose": {"name": "A_POSE_NATIVE", "arm_angle_deg": arm_deg},
        "artifacts": {"fbx": f"{cid}.fbx"},
        "textures": {
            "pipeline": "builtin",
            "albedo": f"Textures/{cid}_Albedo.jpg",
            "metallic_gloss": f"Textures/{cid}_MetallicGlossMap.png",
            "packing": "MetallicGlossMap RGB=Metallic A=1-Roughness",
        },
        "bone_map": template["bone_map"],
    }
    (out_dir / "manifest_v2.json").write_text(json.dumps(manifest, indent=2))

    # INVARIANT 5: Automatic extreme-pose visual gate render
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    for bname, eul in [
        ("UpperArm_L", (0.45, 0.0, 0.55)), ("LowerArm_L", (0.0, 0.0, 0.65)),
        ("UpperArm_R", (-0.50, 0.0, -0.45)), ("LowerArm_R", (0.0, 0.0, -0.55)),
        ("Thigh_L", (0.60, 0.0, 0.0)), ("Calf_L", (-0.70, 0.0, 0.0)),
        ("Thigh_R", (-0.42, 0.0, 0.0)), ("Calf_R", (-0.28, 0.0, 0.0)),
    ]:
        pb = arm_obj.pose.bones.get(bname)
        if pb:
            pb.rotation_mode = "XYZ"
            pb.rotation_euler = Euler(eul, "XYZ")
    bpy.ops.object.mode_set(mode="OBJECT")

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 640
    scene.render.resolution_y = 640
    w = bpy.data.worlds.new("W"); scene.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.18, 0.19, 0.20, 1.0)
    ld = bpy.data.lights.new("L", type="AREA"); ld.energy = 280; ld.size = 2.0
    lo = bpy.data.objects.new("L", ld); bpy.context.collection.objects.link(lo)
    lo.location = (2.0, -3.0, 2.5); lo.rotation_euler = (Vector((0, 0, args.height * 0.5)) - lo.location).to_track_quat("-Z", "Y").to_euler()
    cd = bpy.data.cameras.new("C"); cd.lens = 45
    co = bpy.data.objects.new("C", cd); bpy.context.collection.objects.link(co); scene.camera = co
    co.location = (1.5, -3.1, args.height * 0.56); co.rotation_euler = (Vector((0, 0, args.height * 0.5)) - co.location).to_track_quat("-Z", "Y").to_euler()
    gate_png = preview_dir / f"{cid}_pose_gate.png"
    scene.render.filepath = str(gate_png)
    bpy.ops.render.render(write_still=True)

    print(f"[ONBOARD OK] {cid}: ARMATURE_AUTO, cleaned_bleed={cleaned}, arm_deg={arm_deg}, fbx={fbx_path}, pose_gate={gate_png}")


if __name__ == "__main__":
    main()
