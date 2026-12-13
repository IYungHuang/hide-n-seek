"""Station A4 end-to-end headless Blender builder: A3 blend -> Canonical Rig + Top-4 Weights -> FBX/GLB + manifest_v2."""

from __future__ import annotations

import argparse
import json
import shutil
import sys
from pathlib import Path
from typing import Any, Dict

REPO_ROOT = Path(__file__).resolve().parents[3]
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))


def _strip_non_target_meshes(target_name: str):
    import bpy

    keep = bpy.data.objects.get(target_name)
    if keep is None:
        meshes = [o for o in bpy.data.objects if o.type == "MESH" and "High" not in o.name and "Cage" not in o.name]
        if not meshes:
            raise RuntimeError(f"Could not locate target LOD0 mesh '{target_name}' in blend.")
        keep = meshes[0]
    for obj in list(bpy.data.objects):
        if obj != keep:
            bpy.data.objects.remove(obj, do_unlink=True)
    return keep


def _assign_neutral_pbr_material(mesh_obj, pbr_dir: Path, mat_name: str):
    import bpy

    mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    def _load(fname: str, colorspace: str):
        p = pbr_dir / fname
        if not p.exists():
            return None
        img = bpy.data.images.load(str(p), check_existing=True)
        img.colorspace_settings.name = colorspace
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        return tex

    alb = _load("Albedo.png", "sRGB")
    if alb:
        nt.links.new(alb.outputs["Color"], bsdf.inputs["Base Color"])
    met = _load("Metallic.png", "Non-Color")
    if met:
        nt.links.new(met.outputs["Color"], bsdf.inputs["Metallic"])
    rgh = _load("Roughness.png", "Non-Color")
    if rgh:
        nt.links.new(rgh.outputs["Color"], bsdf.inputs["Roughness"])
    nrm = _load("Normal.png", "Non-Color")
    if nrm:
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(nrm.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    emi = _load("Emission.png", "sRGB")
    if emi and "Emission Color" in bsdf.inputs:
        nt.links.new(emi.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 2.0

    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)


HEAVY_ONI_LANDMARKS = {
    "pelvis": (0.0, 0.0, 1.10),
    "neck": (0.0, 0.0, 1.76),
    "head_top": (0.0, 0.0, 2.15),
    "shoulder_L": (0.38, -0.04, 1.66),
    "hip_L": (0.30, 0.0, 1.08),
    "ankle_L": (0.36, 0.0, 0.14),
}


def build_a4(a3_blend: Path, a3_dir: Path, dist_dir: Path, character_id: str,
             finger_tier: str = "none", height_m: float = 2.18,
             armor_bounds: Dict[str, Any] | None = None,
             joint_profile: str = "auto") -> Dict[str, Any]:
    import bpy
    from tools.character_factory.pipeline_a import rig_builder, weight_engine
    from tools.character_factory.exporters.export_fbx import export_fbx
    from tools.character_factory.exporters.export_glb import export_glb

    dist_dir.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(a3_blend))

    mesh_obj = _strip_non_target_meshes(f"{character_id}_LOD0")
    mesh_obj.name = f"{character_id}_LOD0"
    _assign_neutral_pbr_material(mesh_obj, a3_dir, f"Mat_{character_id}")

    if joint_profile == "heavy_oni":
        layout = rig_builder.compute_canonical_layout(
            height_m=height_m,
            finger_tier=finger_tier,
            arm_angle_deg=-42.0,
            landmarks=HEAVY_ONI_LANDMARKS,
        )
        arm_obj = rig_builder.build_canonical_rig(
            name=f"{character_id}_Armature",
            layout=layout,
            finger_tier=finger_tier,
            height_m=height_m,
        )
    else:
        arm_obj = rig_builder.build_canonical_rig(
            name=f"{character_id}_Armature",
            finger_tier=finger_tier,
            height_m=height_m,
            fit_mesh=mesh_obj,
            arm_angle_deg=-42.0,
        )
    rig_report = rig_builder.validate_rig(arm_obj, finger_tier=finger_tier)
    if not rig_report.get("passed", False):
        raise RuntimeError(f"Canonical rig validation failed: {rig_report}")

    bounds = dict(weight_engine.HEAVY_ONI_V2_ARMOR_BOUNDS)
    if armor_bounds:
        bounds.update(armor_bounds)

    metallic_img = a3_dir / "Metallic.png"
    weight_report = weight_engine.bind_armored(
        mesh_obj,
        arm_obj,
        bounds=bounds,
        metallic_image=str(metallic_img) if metallic_img.exists() else None,
        height_m=height_m,
    )

    blend_out = dist_dir / f"{character_id}_A4.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_out))

    fbx_out = dist_dir / f"{character_id}.fbx"
    glb_out = dist_dir / f"{character_id}.glb"
    export_fbx(str(fbx_out), [arm_obj, mesh_obj])
    export_glb(str(glb_out), [arm_obj, mesh_obj])

    tex_out = dist_dir / "textures"
    tex_out.mkdir(parents=True, exist_ok=True)
    copied_textures: Dict[str, str] = {}
    for key, fname in [
        ("albedo", "Albedo.png"),
        ("normal", "Normal.png"),
        ("metallic", "Metallic.png"),
        ("roughness", "Roughness.png"),
        ("ao", "AO.png"),
        ("curvature", "Curvature.png"),
        ("emission", "Emission.png"),
    ]:
        src = a3_dir / fname
        if src.exists():
            dst = tex_out / fname
            shutil.copy2(src, dst)
            copied_textures[key] = f"textures/{fname}"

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
        "character_id": character_id,
        "rig_archetype": "humanoid_core",
        "finger_tier": finger_tier,
        "height_m": height_m,
        "canonical_pose": {"name": "A_POSE_42", "arm_angle_deg": -42.0},
        "artifacts": {
            "blend": blend_out.name,
            "fbx": fbx_out.name,
            "glb": glb_out.name,
        },
        "textures": copied_textures,
        "bone_map": {"unity": unity_map},
        "twist_drivers": drivers["twist_drivers"],
        "helper_drivers": drivers["helper_drivers"],
        "sockets": rig_builder.socket_table(arm_obj),
        "rig_validation": rig_report,
        "weight_report": {
            k: v for k, v in weight_report.items() if isinstance(v, (int, float, str, bool, list, dict, type(None)))
        },
    }
    manifest_path = dist_dir / "manifest_v2.json"
    manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    return manifest


def main():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    parser = argparse.ArgumentParser(description="Build Station A4 Canonical Rig & Dist Bundle")
    parser.add_argument("--a3-blend", required=True)
    parser.add_argument("--a3-dir", required=True)
    parser.add_argument("--dist-dir", required=True)
    parser.add_argument("--character-id", default="HeavyOni_v2")
    parser.add_argument("--finger-tier", default="none")
    parser.add_argument("--height-m", type=float, default=2.18)
    parser.add_argument("--joint-profile", default="auto", choices=["auto", "heavy_oni"])
    args = parser.parse_args(argv)

    result = build_a4(
        Path(args.a3_blend),
        Path(args.a3_dir),
        Path(args.dist_dir),
        character_id=args.character_id,
        finger_tier=args.finger_tier,
        height_m=args.height_m,
        joint_profile=args.joint_profile,
    )
    print("A4_SUMMARY:", json.dumps({
        "character_id": result["character_id"],
        "rig_passed": result["rig_validation"].get("passed"),
        "stored_zero_weight_vertices": result["weight_report"].get("stored_zero_weight_vertices"),
        "stored_max_influences": result["weight_report"].get("stored_max_influences"),
        "stored_max_sum_error": result["weight_report"].get("stored_max_sum_error"),
        "non_deform_weighted": result["weight_report"].get("non_deform_weighted"),
    }))


if __name__ == "__main__":
    main()
