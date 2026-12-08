import math
import os
import bpy
import numpy as np
from mathutils import Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(REPO_ROOT, "Assets", "Resources", "SoftObjects")
BLEND_OUT = os.path.expanduser("~/Downloads/3d準備/SoftObjects.blend")


def make_whip_albedo(filepath: str, size: int = 512) -> None:
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    yy, xx = np.mgrid[0:size, 0:size]
    u = xx / float(size - 1)
    v = 1.0 - yy / float(size - 1)  # v=0 handle base -> v=1 tip

    # Dark braided charcoal-brown leather lash
    braid = 0.03 * np.sin((u * 18.0 + v * 48.0) * math.pi) * np.sin((u * 18.0 - v * 48.0) * math.pi)
    r = np.full((size, size), 0.20, dtype=np.float32) + braid
    g = np.full((size, size), 0.14, dtype=np.float32) + braid * 0.8
    b = np.full((size, size), 0.10, dtype=np.float32) + braid * 0.6

    # Steel handle grip (v in [0, 0.11])
    handle = v < 0.11
    knurl = 0.03 * np.sin(u * 40.0) * np.sin(v * 140.0)
    r[handle] = 0.14 + knurl[handle]
    g[handle] = 0.15 + knurl[handle]
    b[handle] = 0.17 + knurl[handle]

    # Brass collar ring (v in [0.11, 0.14])
    collar = (v >= 0.11) & (v < 0.14)
    r[collar] = 0.68
    g[collar] = 0.50
    b[collar] = 0.20

    # Industrial amber tip marker (v >= 0.90)
    tip = v >= 0.90
    r[tip] = 0.85
    g[tip] = 0.45
    b[tip] = 0.08

    rgba = np.ones((size, size, 4), dtype=np.float32)
    rgba[:, :, 0] = np.clip(r, 0.0, 1.0)
    rgba[:, :, 1] = np.clip(g, 0.0, 1.0)
    rgba[:, :, 2] = np.clip(b, 0.0, 1.0)

    img = bpy.data.images.new("Whip_albedo", width=size, height=size, alpha=False)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(rgba.reshape(-1))
    img.filepath_raw = filepath
    img.file_format = "PNG"
    img.save()


def make_tentacle_albedo(filepath: str, size: int = 512) -> None:
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    yy, xx = np.mgrid[0:size, 0:size]
    u = xx / float(size - 1)
    v = 1.0 - yy / float(size - 1)  # v=0 base -> v=1 tip

    # Deep slate-crimson dorsal bio-tissue, paler ventral underside around u ~ 0.5
    ventral = np.exp(-((u - 0.5) / 0.22) ** 2)
    rng = np.random.default_rng(7)
    mottle = 0.03 * np.sin(u * 24.0) * np.cos(v * 35.0) + rng.normal(0.0, 0.012, size=(size, size))

    r = 0.22 + 0.18 * ventral + 0.12 * v + mottle
    g = 0.10 + 0.14 * ventral + 0.04 * v + mottle * 0.6
    b = 0.14 + 0.16 * ventral + 0.05 * v + mottle * 0.7

    # Subtle dark ridge bands along length
    bands = 0.04 * np.sin(v * 65.0) * (1.0 - ventral)
    r -= bands
    g -= bands * 0.5
    b -= bands * 0.5

    rgba = np.ones((size, size, 4), dtype=np.float32)
    rgba[:, :, 0] = np.clip(r, 0.0, 1.0)
    rgba[:, :, 1] = np.clip(g, 0.0, 1.0)
    rgba[:, :, 2] = np.clip(b, 0.0, 1.0)

    img = bpy.data.images.new("Tentacle_albedo", width=size, height=size, alpha=False)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(rgba.reshape(-1))
    img.filepath_raw = filepath
    img.file_format = "PNG"
    img.save()


def build_chain_armature(name: str, total_length: float, n_sim_bones: int = 10, handle_len: float = 0.0) -> bpy.types.Object:
    arm_data = bpy.data.armatures.new(f"{name}_Rig")
    arm_obj = bpy.data.objects.new(f"{name}_Rig", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones
    root = eb.new("Soft_0")
    root_end = handle_len if handle_len > 0.0 else 0.10
    root.head = Vector((0.0, 0.0, 0.0))
    root.tail = Vector((0.0, -root_end, 0.0))

    sim_start = handle_len
    sim_len = total_length - sim_start
    parent = root
    for i in range(n_sim_bones):
        t0 = i / float(n_sim_bones)
        t1 = (i + 1) / float(n_sim_bones)
        b = eb.new(f"Soft_{i + 1}")
        b.head = Vector((0.0, -(sim_start + sim_len * t0), 0.0))
        b.tail = Vector((0.0, -(sim_start + sim_len * t1), 0.0))
        b.parent = parent
        b.use_connect = (i > 0) or (handle_len > 0.0)
        parent = b

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def build_tapered_tube_mesh(
    name: str,
    arm_obj: bpy.types.Object,
    total_length: float,
    n_radial: int,
    n_rings: int,
    radius_fn,
    n_sim_bones: int = 10,
    handle_len: float = 0.0,
) -> bpy.types.Object:
    verts = []
    uvs = []
    ring_v = []

    for r_idx in range(n_rings + 1):
        v = r_idx / float(n_rings)
        y = -total_length * v
        ring_v.append(v)
        for c_idx in range(n_radial):
            u = c_idx / float(n_radial)
            theta = 2.0 * math.pi * u
            rad = radius_fn(u, v, theta)
            x = rad * math.sin(theta)
            z = rad * math.cos(theta)
            verts.append(Vector((x, y, z)))
            uvs.append((u, 1.0 - v))

    # Tip cap vertex
    tip_idx = len(verts)
    verts.append(Vector((0.0, -total_length, 0.0)))
    uvs.append((0.5, 0.0))

    faces = []
    for r_idx in range(n_rings):
        for c_idx in range(n_radial):
            c_next = (c_idx + 1) % n_radial
            v00 = r_idx * n_radial + c_idx
            v10 = r_idx * n_radial + c_next
            v11 = (r_idx + 1) * n_radial + c_next
            v01 = (r_idx + 1) * n_radial + c_idx
            faces.append((v00, v10, v11, v01))

    last_ring = n_rings * n_radial
    for c_idx in range(n_radial):
        c_next = (c_idx + 1) % n_radial
        faces.append((last_ring + c_idx, last_ring + c_next, tip_idx))

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    for poly in mesh.polygons:
        poly.use_smooth = True

    uv_layer = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            uv_layer.data[loop_idx].uv = uvs[mesh.loops[loop_idx].vertex_index]

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = arm_obj

    groups = {f"Soft_{i}": obj.vertex_groups.new(name=f"Soft_{i}") for i in range(n_sim_bones + 1)}
    for v_idx, vert in enumerate(obj.data.vertices):
        dist = -vert.co.y
        if dist <= handle_len + 1e-4 and handle_len > 0.0:
            groups["Soft_0"].add([v_idx], 1.0, "REPLACE")
            continue

        sim_span = max(1e-4, total_length - handle_len)
        s = max(0.0, min(1.0, (dist - handle_len) / sim_span))
        # Smooth linear blend across Soft_0 (base) and Soft_1..Soft_10
        f_bone = s * n_sim_bones
        idx0 = min(n_sim_bones, max(0, int(math.floor(f_bone))))
        idx1 = min(n_sim_bones, idx0 + 1)
        frac = f_bone - idx0
        if idx0 == idx1:
            groups[f"Soft_{idx0}"].add([v_idx], 1.0, "REPLACE")
        else:
            groups[f"Soft_{idx0}"].add([v_idx], 1.0 - frac, "REPLACE")
            groups[f"Soft_{idx1}"].add([v_idx], frac, "REPLACE")

    arm_mod = obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True
    return obj


def export_asset(arm_obj: bpy.types.Object, mesh_obj: bpy.types.Object, filepath: str) -> None:
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        add_leaf_bones=False,
        bake_anim=False,
        mesh_smooth_type="FACE",
        embed_textures=False,
    )
    print(f"Exported {filepath}")


def main() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT_DIR, exist_ok=True)

    make_whip_albedo(os.path.join(OUT_DIR, "Whip_albedo.png"))
    make_tentacle_albedo(os.path.join(OUT_DIR, "Tentacle_albedo.png"))

    # 1. Whip (0.22m handle + 1.80m tapered lash = 2.02m total)
    def whip_radius(u: float, v: float, theta: float) -> float:
        if v < 0.11:
            return 0.018
        if v < 0.14:
            return 0.022  # brass collar
        s = (v - 0.14) / 0.86
        return 0.014 * (1.0 - s) + 0.004 * s

    whip_arm = build_chain_armature("Whip", total_length=2.02, n_sim_bones=10, handle_len=0.22)
    whip_mesh = build_tapered_tube_mesh("Whip", whip_arm, 2.02, 12, 36, whip_radius, n_sim_bones=10, handle_len=0.22)

    # 2. Tentacle (1.60m organic tapered bio-tentacle with dorsal ridge + ventral sucker bumps)
    def tentacle_radius(u: float, v: float, theta: float) -> float:
        base_r = 0.062 * ((1.0 - v) ** 0.85) + 0.010
        # Dorsal spine ridge around theta=0 (z > 0)
        dorsal = 0.009 * (1.0 - v) * max(0.0, math.cos(theta)) ** 4
        # Ventral sucker nodules around theta=pi (z < 0)
        ventral_mask = max(0.0, -math.cos(theta)) ** 6
        sucker = 0.008 * (1.0 - 0.7 * v) * ventral_mask * max(0.0, math.sin(v * 34.0))
        return base_r + dorsal + sucker

    tent_arm = build_chain_armature("Tentacle", total_length=1.60, n_sim_bones=10, handle_len=0.0)
    tent_arm.location = (1.5, 0.0, 0.0)
    tent_mesh = build_tapered_tube_mesh("Tentacle", tent_arm, 1.60, 16, 40, tentacle_radius, n_sim_bones=10, handle_len=0.0)

    os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)

    tent_arm.location = (0.0, 0.0, 0.0)
    export_asset(whip_arm, whip_mesh, os.path.join(OUT_DIR, "Whip.fbx"))
    export_asset(tent_arm, tent_mesh, os.path.join(OUT_DIR, "Tentacle.fbx"))


if __name__ == "__main__":
    main()
