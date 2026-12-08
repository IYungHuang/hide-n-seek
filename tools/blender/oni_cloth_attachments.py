import math
import os
import bpy
import numpy as np
from mathutils import Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(REPO_ROOT, "Assets", "Resources", "SoftObjects")
BLEND_OUT = os.path.expanduser("~/Downloads/3d準備/OniClothAttachments.blend")


def clear_scene() -> None:
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for block in (bpy.data.meshes, bpy.data.armatures, bpy.data.materials, bpy.data.images):
        for item in list(block):
            if item.users == 0:
                block.remove(item)


def generate_tattered_cloak_albedo(filepath: str, size: int = 512) -> None:
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    yy, xx = np.mgrid[0:size, 0:size]
    u = xx / float(size - 1)
    v = 1.0 - yy / float(size - 1)

    rng = np.random.default_rng(107)
    grain = rng.normal(0.0, 0.015, size=(size, size)).astype(np.float32)

    # Dark soot-charcoal / bruised indigo tattered shroud
    r = np.full((size, size), 0.145, dtype=np.float32) + grain
    g = np.full((size, size), 0.140, dtype=np.float32) + grain
    b = np.full((size, size), 0.175, dtype=np.float32) + grain

    # Vertical thread-wear streaks
    streaks = 0.018 * np.sin(u * 46.0 + 0.7 * np.sin(v * 9.0))
    r += streaks
    g += streaks
    b += streaks * 1.15

    # Frayed / ash-stained lower third (v > 0.65)
    ash = np.clip((v - 0.65) / 0.35, 0.0, 1.0)
    r = r * (1.0 - 0.35 * ash) + 0.09 * ash
    g = g * (1.0 - 0.35 * ash) + 0.09 * ash
    b = b * (1.0 - 0.30 * ash) + 0.11 * ash

    # Torn-slit dark accent lines along v > 0.5
    slit_mask = (v > 0.52) & (
        (np.abs(u - 0.24) < 0.012) | (np.abs(u - 0.51) < 0.010) | (np.abs(u - 0.77) < 0.012)
    )
    r[slit_mask] *= 0.52
    g[slit_mask] *= 0.52
    b[slit_mask] *= 0.55

    # Reinforced collar band at top (v < 0.12)
    collar = v < 0.12
    r[collar] *= 0.78
    g[collar] *= 0.78
    b[collar] *= 0.82

    rgba = np.ones((size, size, 4), dtype=np.float32)
    rgba[:, :, 0] = np.clip(r, 0.0, 1.0)
    rgba[:, :, 1] = np.clip(g, 0.0, 1.0)
    rgba[:, :, 2] = np.clip(b, 0.0, 1.0)

    img = bpy.data.images.new("TatteredCloak_albedo", width=size, height=size, alpha=False)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(rgba.reshape(-1))
    img.filepath_raw = filepath
    img.file_format = "PNG"
    img.save()


def generate_armour_waistcloth_albedo(filepath: str, size: int = 512) -> None:
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    yy, xx = np.mgrid[0:size, 0:size]
    u = xx / float(size - 1)
    v = 1.0 - yy / float(size - 1)

    rng = np.random.default_rng(211)
    grain = rng.normal(0.0, 0.011, size=(size, size)).astype(np.float32)

    # Heavy oiled dark brown-charcoal industrial leather
    r = np.full((size, size), 0.245, dtype=np.float32) + grain
    g = np.full((size, size), 0.185, dtype=np.float32) + grain
    b = np.full((size, size), 0.155, dtype=np.float32) + grain

    # Top waist-belt plate (v < 0.16)
    belt = v < 0.16
    r[belt] = 0.16 + grain[belt]
    g[belt] = 0.15 + grain[belt]
    b[belt] = 0.16 + grain[belt]

    # Segmented armour panel horizontal seams
    for seam_v in (0.16, 0.42, 0.68):
        seam = np.abs(v - seam_v) < 0.009
        r[seam] *= 0.55
        g[seam] *= 0.55
        b[seam] *= 0.55

    # Vertical panel split lines
    v_seam = (np.abs(u - 0.30) < 0.008) | (np.abs(u - 0.70) < 0.008)
    r[v_seam] *= 0.60
    g[v_seam] *= 0.60
    b[v_seam] *= 0.60

    # Metallic rivets near top belt corners & panel seams
    rivet_centers = [
        (0.15, 0.08), (0.35, 0.08), (0.65, 0.08), (0.85, 0.08),
        (0.22, 0.39), (0.78, 0.39), (0.22, 0.65), (0.78, 0.65),
    ]
    for ru, rv in rivet_centers:
        dist2 = (u - ru) ** 2 + (v - rv) ** 2
        rivet = dist2 < (0.016 ** 2)
        r[rivet] = 0.62
        g[rivet] = 0.58
        b[rivet] = 0.52

    # Industrial muted rust/amber hazard band near lower hem (v in [0.86, 0.93])
    band = (v >= 0.86) & (v <= 0.93)
    r[band] = 0.54 + grain[band]
    g[band] = 0.26 + grain[band]
    b[band] = 0.10 + grain[band]

    rgba = np.ones((size, size, 4), dtype=np.float32)
    rgba[:, :, 0] = np.clip(r, 0.0, 1.0)
    rgba[:, :, 1] = np.clip(g, 0.0, 1.0)
    rgba[:, :, 2] = np.clip(b, 0.0, 1.0)

    img = bpy.data.images.new("ArmourWaistcloth_albedo", width=size, height=size, alpha=False)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(rgba.reshape(-1))
    img.filepath_raw = filepath
    img.file_format = "PNG"
    img.save()


def build_cloth_armature(name: str, length: float, top_half_w: float, bot_half_w: float) -> bpy.types.Object:
    arm_data = bpy.data.armatures.new(f"{name}_Rig")
    arm_obj = bpy.data.objects.new(f"{name}_Rig", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones
    root = eb.new("Cape_Root")
    root.head = Vector((0.0, 0.0, 0.03))
    root.tail = Vector((0.0, 0.0, 0.0))

    chains = [
        ("L", +0.72 * top_half_w, +0.74 * bot_half_w),
        ("C", 0.0, 0.0),
        ("R", -0.72 * top_half_w, -0.74 * bot_half_w),
    ]

    for side, x0, x1 in chains:
        p_top = Vector((x0, 0.0, 0.0))
        p_bot = Vector((x1, 0.0, -length))
        parent_bone = root
        for seg in range(4):
            t0 = seg / 4.0
            t1 = (seg + 1) / 4.0
            h = p_top.lerp(p_bot, t0)
            t = p_top.lerp(p_bot, t1)
            # Subtle backward arch away from local -Y/0 plane
            u_approx = 0.0 if side == "C" else (0.72 if side == "L" else -0.72)
            h.y = -0.025 * (u_approx * u_approx) * (1.0 - 0.4 * t0)
            t.y = -0.025 * (u_approx * u_approx) * (1.0 - 0.4 * t1)

            b = eb.new(f"Cape_{side}_{seg + 1}")
            b.head = h
            b.tail = t
            b.parent = parent_bone
            b.use_connect = False
            parent_bone = b

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def assign_cloth_weights(mesh_obj: bpy.types.Object, length: float) -> None:
    bone_names = ["Cape_Root"] + [f"Cape_{s}_{i}" for s in ("L", "C", "R") for i in range(1, 5)]
    for bname in bone_names:
        mesh_obj.vertex_groups.new(name=bname)

    for v in mesh_obj.data.vertices:
        z_frac = max(0.0, min(1.0, -v.co.z / length))
        u_norm = max(-1.0, min(1.0, v.co.x / 0.35))

        # Horizontal weights across R (-0.72), C (0.0), L (+0.72)
        if u_norm >= 0.0:
            w_l = min(1.0, u_norm / 0.72)
            w_c = 1.0 - w_l
            w_r = 0.0
        else:
            w_r = min(1.0, -u_norm / 0.72)
            w_c = 1.0 - w_r
            w_l = 0.0

        # Vertical weights across Root (top pin) and segments 1..4
        if z_frac < 0.05:
            root_w = 1.0 - (z_frac / 0.05)
            seg_w = 1.0 - root_w
            mesh_obj.vertex_groups["Cape_Root"].add([v.index], root_w, "REPLACE")
            if seg_w > 1e-4:
                for side, sw in (("L", w_l), ("C", w_c), ("R", w_r)):
                    if sw > 1e-4:
                        mesh_obj.vertex_groups[f"Cape_{side}_1"].add([v.index], seg_w * sw, "REPLACE")
        else:
            s_pos = min(3.999, max(0.0, z_frac * 4.0 - 0.25))
            idx0 = int(math.floor(s_pos))
            frac = s_pos - idx0
            idx1 = min(3, idx0 + 1)
            for side, sw in (("L", w_l), ("C", w_c), ("R", w_r)):
                if sw <= 1e-4:
                    continue
                if idx0 == idx1:
                    mesh_obj.vertex_groups[f"Cape_{side}_{idx0 + 1}"].add([v.index], sw, "REPLACE")
                else:
                    mesh_obj.vertex_groups[f"Cape_{side}_{idx0 + 1}"].add([v.index], sw * (1.0 - frac), "REPLACE")
                    mesh_obj.vertex_groups[f"Cape_{side}_{idx1 + 1}"].add([v.index], sw * frac, "REPLACE")


def create_cloth_object(
    name: str,
    albedo_path: str,
    length: float,
    top_half_w: float,
    bot_half_w: float,
    thickness: float,
    tattered: bool,
) -> tuple[bpy.types.Object, bpy.types.Object]:
    arm_obj = build_cloth_armature(name, length, top_half_w, bot_half_w)

    n_cols = 13
    n_rows = 15
    u_vals = [-1.0 + 2.0 * i / (n_cols - 1) for i in range(n_cols)]
    v_vals = [i / float(n_rows - 1) for i in range(n_rows)]

    verts = []
    uvs = []
    for r, v in enumerate(v_vals):
        w = top_half_w + (bot_half_w - top_half_w) * v
        for c, u in enumerate(u_vals):
            x = u * w
            y = -0.020 * (u * u) * (1.0 - 0.4 * v)
            if tattered:
                # Wispy folds and jagged hem teeth
                y += 0.010 * math.sin(4.0 * math.pi * u) * v
                hem_jag = 0.14 * abs(math.sin(3.5 * math.pi * u + 0.4)) * (v ** 3)
                z = -length * v + hem_jag
            else:
                # Structured armoured panel pleats + subtle central tabard drop
                y += 0.006 * math.cos(2.0 * math.pi * u) * v
                z = -length * v - 0.04 * (1.0 - u * u) * (v * v)
            verts.append(Vector((x, y, z)))
            uvs.append(((u + 1.0) * 0.5, 1.0 - v))

    faces = []
    for r in range(n_rows - 1):
        for c in range(n_cols - 1):
            v00 = r * n_cols + c
            v10 = r * n_cols + c + 1
            v11 = (r + 1) * n_cols + c + 1
            v01 = (r + 1) * n_cols + c
            faces.append((v00, v10, v11, v01))

    mesh_data = bpy.data.meshes.new(name)
    mesh_data.from_pydata(verts, [], faces)
    mesh_data.update()

    uv_layer = mesh_data.uv_layers.new(name="UVMap")
    for poly in mesh_data.polygons:
        for loop_idx in poly.loop_indices:
            vi = mesh_data.loops[loop_idx].vertex_index
            uv_layer.data[loop_idx].uv = uvs[vi]

    mesh_obj = bpy.data.objects.new(name, mesh_data)
    bpy.context.scene.collection.objects.link(mesh_obj)

    for poly in mesh_data.polygons:
        poly.use_smooth = True

    assign_cloth_weights(mesh_obj, length)

    # Material with albedo
    mat = bpy.data.materials.new(f"Mat_{name}")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    tex_node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex_node.image = bpy.data.images.load(albedo_path)
    mat.node_tree.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    if bsdf:
        bsdf.inputs["Roughness"].default_value = 0.85 if tattered else 0.55
    mesh_obj.data.materials.append(mat)

    # Solidify for double-sided cloth volume
    solid = mesh_obj.modifiers.new("Solidify", "SOLIDIFY")
    solid.thickness = thickness
    solid.offset = 1.0
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.modifier_apply(modifier="Solidify")

    # Armature binding
    arm_mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = arm_obj
    mesh_obj.parent = arm_obj

    return arm_obj, mesh_obj


def export_fbx(arm_obj: bpy.types.Object, mesh_obj: bpy.types.Object, filepath: str) -> None:
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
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
    print(f"Exported FBX: {filepath}")


def main() -> None:
    clear_scene()
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)

    tattered_png = os.path.join(OUT_DIR, "TatteredCloak_albedo.png")
    waist_png = os.path.join(OUT_DIR, "ArmourWaistcloth_albedo.png")
    generate_tattered_cloak_albedo(tattered_png)
    generate_armour_waistcloth_albedo(waist_png)

    tattered_arm, tattered_mesh = create_cloth_object(
        name="TatteredCloak",
        albedo_path=tattered_png,
        length=1.05,
        top_half_w=0.22,
        bot_half_w=0.34,
        thickness=0.008,
        tattered=True,
    )
    export_fbx(tattered_arm, tattered_mesh, os.path.join(OUT_DIR, "TatteredCloak.fbx"))

    waist_arm, waist_mesh = create_cloth_object(
        name="ArmourWaistcloth",
        albedo_path=waist_png,
        length=0.85,
        top_half_w=0.24,
        bot_half_w=0.30,
        thickness=0.014,
        tattered=False,
    )
    export_fbx(waist_arm, waist_mesh, os.path.join(OUT_DIR, "ArmourWaistcloth.fbx"))
    # Offset in .blend scene after FBX export so both are cleanly inspectable side-by-side in Blender
    waist_arm.location = Vector((1.0, 0.0, 0.0))

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved blend file: {BLEND_OUT}")


if __name__ == "__main__":
    main()
