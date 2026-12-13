"""Blender entry script to import, floor-align, scale, decimate, extract PBR maps, render, and export FBX."""

import argparse
import json
import math
import os
import sys
import bpy
from mathutils import Vector


def _bootstrap_pkg_path():
    pkg_root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    if pkg_root not in sys.path:
        sys.path.insert(0, pkg_root)


def _combined_world_bbox(mesh_objs):
    mins = Vector((float("inf"), float("inf"), float("inf")))
    maxs = Vector((float("-inf"), float("-inf"), float("-inf")))
    for obj in mesh_objs:
        for corner in obj.bound_box:
            wc = obj.matrix_world @ Vector(corner)
            mins.x = min(mins.x, wc.x)
            mins.y = min(mins.y, wc.y)
            mins.z = min(mins.z, wc.z)
            maxs.x = max(maxs.x, wc.x)
            maxs.y = max(maxs.y, wc.y)
            maxs.z = max(maxs.z, wc.z)
    return mins, maxs


def _save_image_png(img, out_path):
    img.filepath_raw = out_path
    img.file_format = "PNG"
    try:
        img.save()
    except RuntimeError:
        img.pack()
        img.unpack(method="USE_LOCAL")
        img.filepath_raw = out_path
        img.save()


def _extract_embedded_textures(mesh_objs, out_textures, name):
    extracted = {}
    mat_name = f"{name}Hunyuan"
    seen_mats = set()

    for obj in mesh_objs:
        for slot in obj.material_slots:
            mat = slot.material
            if not mat or mat in seen_mats:
                continue
            seen_mats.add(mat)
            mat.name = mat_name
            if not mat.use_nodes:
                continue
            nt = mat.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if not bsdf:
                continue

            # Base Color -> Prop_<name>_Albedo.png
            if bsdf.inputs["Base Color"].is_linked:
                src_node = bsdf.inputs["Base Color"].links[0].from_node
                if src_node.type == "TEX_IMAGE" and src_node.image:
                    albedo_path = os.path.join(out_textures, f"Prop_{name}_Albedo.png")
                    _save_image_png(src_node.image, albedo_path)
                    extracted["albedo"] = albedo_path

            # Normal -> Prop_<name>_Normal.png
            if bsdf.inputs["Normal"].is_linked:
                n_node = bsdf.inputs["Normal"].links[0].from_node
                if n_node.type == "NORMAL_MAP" and n_node.inputs["Color"].is_linked:
                    img_node = n_node.inputs["Color"].links[0].from_node
                    if img_node.type == "TEX_IMAGE" and img_node.image:
                        normal_path = os.path.join(out_textures, f"Prop_{name}_Normal.png")
                        _save_image_png(img_node.image, normal_path)
                        extracted["normal"] = normal_path

            # Fallback: if Base Color was routed through intermediate nodes, grab first TEX_IMAGE in material
            if "albedo" not in extracted:
                for node in nt.nodes:
                    if node.type == "TEX_IMAGE" and node.image and node.image.name not in ("Render Result", "Viewer Node"):
                        albedo_path = os.path.join(out_textures, f"Prop_{name}_Albedo.png")
                        _save_image_png(node.image, albedo_path)
                        extracted["albedo"] = albedo_path
                        break

    # Final fallback: check bpy.data.images
    if "albedo" not in extracted:
        for img in bpy.data.images:
            if img.name not in ("Render Result", "Viewer Node") and img.size[0] > 0:
                albedo_path = os.path.join(out_textures, f"Prop_{name}_Albedo.png")
                _save_image_png(img, albedo_path)
                extracted["albedo"] = albedo_path
                break

    return extracted


def main():
    _bootstrap_pkg_path()
    from prop_forge.blender_core.geometry import apply_smooth, reset_scene
    from prop_forge.blender_core.render_export import export_fbx, setup_render

    argv = sys.argv
    argv = argv[argv.index("--") + 1 :] if "--" in argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--config", required=True)
    args = parser.parse_args(argv)

    with open(args.config, "r", encoding="utf-8") as f:
        ctx = json.load(f)

    raw_mesh = ctx["raw_mesh"]
    name = ctx["name"]
    out_models = ctx["out_models"]
    out_textures = ctx["out_textures"]
    out_previews = ctx["out_previews"]
    target_height = float(ctx.get("height", 1.0))
    max_tris = int(ctx.get("max_tris", 12000))
    rot_z_deg = float(ctx.get("rot_z", 0.0))

    os.makedirs(out_models, exist_ok=True)
    os.makedirs(out_textures, exist_ok=True)
    os.makedirs(out_previews, exist_ok=True)

    reset_scene()

    with open(raw_mesh, "rb") as mf:
        magic = mf.read(16)

    ext = os.path.splitext(raw_mesh)[1].lower()
    if magic[:4] == b"glTF" or (ext == ".gltf" and magic.lstrip()[:1] == b"{"):
        bpy.ops.import_scene.gltf(filepath=raw_mesh)
    elif ext == ".obj" or magic.lstrip()[:2] in (b"v ", b"# ", b"mt", b"o ", b"g "):
        if ext != ".obj":
            obj_alias = os.path.join(os.path.dirname(raw_mesh), "_import_tmp.obj")
            import shutil
            shutil.copy2(raw_mesh, obj_alias)
            bpy.ops.wm.obj_import(filepath=obj_alias)
            os.remove(obj_alias)
        else:
            bpy.ops.wm.obj_import(filepath=raw_mesh)
    else:
        raise ValueError(f"Unsupported mesh format (ext={ext}, magic={magic[:8]!r})")

    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not mesh_objs:
        raise RuntimeError("No mesh objects found in imported Hunyuan3D asset.")

    # Apply existing transforms before normalizing
    bpy.ops.object.select_all(action="DESELECT")
    for o in mesh_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Rotate around Z if requested, then center X/Y at 0, floor Z=0, and scale to target_height
    if abs(rot_z_deg) > 1e-4:
        for o in mesh_objs:
            o.rotation_mode = "XYZ"
            o.rotation_euler.z += math.radians(rot_z_deg)
        bpy.ops.object.transform_apply(rotation=True)

    mins, maxs = _combined_world_bbox(mesh_objs)
    cur_height = max(maxs.z - mins.z, 1e-5)
    scale_factor = (target_height / cur_height) if target_height > 0.0 else 1.0
    cx = 0.5 * (mins.x + maxs.x)
    cy = 0.5 * (mins.y + maxs.y)
    min_z = mins.z

    for o in mesh_objs:
        for v in o.data.vertices:
            v.co.x = (v.co.x - cx) * scale_factor
            v.co.y = (v.co.y - cy) * scale_factor
            v.co.z = (v.co.z - min_z) * scale_factor
        o.data.update()

    # Decimate if above triangle budget
    if max_tris > 0:
        total_tris = sum(sum(max(1, len(p.vertices) - 2) for p in o.data.polygons) for o in mesh_objs)
        if total_tris > max_tris:
            ratio = max(0.05, float(max_tris) / float(total_tris))
            for o in mesh_objs:
                mod = o.modifiers.new(name="HunyuanDecimate", type="DECIMATE")
                mod.decimate_type = "COLLAPSE"
                mod.ratio = ratio
                bpy.context.view_layer.objects.active = o
                bpy.ops.object.modifier_apply(modifier=mod.name)

    for o in mesh_objs:
        apply_smooth(o, 45.0)

    root = bpy.data.objects.new(f"{name}Root", None)
    bpy.context.collection.objects.link(root)
    for o in mesh_objs:
        o.parent = root

    extracted = _extract_embedded_textures(mesh_objs, out_textures, name)
    print("Extracted textures:", json.dumps(extracted))

    mins, maxs = _combined_world_bbox(mesh_objs)
    size = maxs - mins
    span = max(size.x, size.y, size.z, 0.2)
    center = Vector((0.0, 0.0, 0.5 * (mins.z + maxs.z)))
    cam_loc = (center.x - span * 1.15, center.y + span * 1.45, center.z + span * 0.65)

    if ctx.get("do_render", True):
        setup_render(
            cam_loc,
            (center.x, center.y, center.z),
            os.path.join(out_previews, f"preview_{name}.png"),
            res=int(ctx.get("render_res", 768)),
            samples=int(ctx.get("samples", 48)),
        )

    if ctx.get("do_export", True):
        export_fbx(out_models, f"{name}.fbx")


if __name__ == "__main__":
    main()
