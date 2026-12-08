import math
import os
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SURVIVOR_FBX = os.path.join(REPO_ROOT, "Assets", "Art", "Characters", "Survivor", "Survivor.fbx")
OUT_DIR = os.path.join(REPO_ROOT, "Assets", "Resources", "Characters")
CAPE_FBX = os.path.join(OUT_DIR, "SurvivorCape.fbx")
ALBEDO_PNG = os.path.join(OUT_DIR, "SurvivorCape_albedo.png")
BLEND_OUT = os.path.expanduser("~/Downloads/3d準備/SurvivorCape.blend")
RENDER_DIR = "/tmp/survivor_cape_renders"
FIT_SHEET_PNG = os.path.join(RENDER_DIR, "cape_fit_sheet.png")

SPINE_X = -0.0019
Z_TOP = 1.415
Z_HEM = 0.715
CAPE_LEN = Z_TOP - Z_HEM


def y_back_profile(v: float) -> float:
    """Back surface clearance profile along v in [0, 1] from Z_TOP to Z_HEM."""
    return 0.222 + 0.022 * v - 0.008 * math.sin(math.pi * v) + 0.008 * v * v


def half_width(v: float) -> float:
    return 0.195 + 0.080 * max(0.0, v)


def generate_albedo_png(filepath: str, size: int = 512) -> None:
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    yy, xx = np.mgrid[0:size, 0:size]
    u = xx / float(size - 1)
    # Note: Blender image pixel array row 0 is bottom (UV v=0), row size-1 is top (UV v=1).
    # Our mesh UV v=0 is top collar, v=1 is bottom hem. So let's map UV v = 1.0 - yy/(size-1).
    v = 1.0 - yy / float(size - 1)

    # Base weathered dark charcoal-olive canvas
    base_r = np.full((size, size), 0.185, dtype=np.float32)
    base_g = np.full((size, size), 0.205, dtype=np.float32)
    base_b = np.full((size, size), 0.195, dtype=np.float32)

    # Subtle ripstop crosshatch weave
    weave = 0.012 * (np.sin(xx * 0.85) * np.sin(yy * 0.85))
    rng = np.random.default_rng(42)
    grain = rng.normal(0.0, 0.008, size=(size, size)).astype(np.float32)

    r = base_r + weave + grain
    g = base_g + weave + grain
    b = base_b + weave + grain

    # Reinforced darker shoulder yoke (top 18% -> v in [0, 0.18])
    yoke_mask = v < 0.18
    r[yoke_mask] *= 0.72
    g[yoke_mask] *= 0.74
    b[yoke_mask] *= 0.75

    # Yoke border seam highlight
    seam_h = (v >= 0.175) & (v <= 0.185)
    r[seam_h] += 0.05
    g[seam_h] += 0.05
    b[seam_h] += 0.045

    # Vertical panel seams at u = 0.28 and u = 0.72
    seam_v = (np.abs(u - 0.28) < 0.005) | (np.abs(u - 0.72) < 0.005)
    r[seam_v] *= 0.78
    g[seam_v] *= 0.78
    b[seam_v] *= 0.78

    # Subtle lower-hem weathering + muted industrial amber/rust hazard trim stripe (v in [0.91, 0.95])
    hem_stripe = (v >= 0.91) & (v <= 0.95)
    r[hem_stripe] = 0.46 + grain[hem_stripe]
    g[hem_stripe] = 0.27 + grain[hem_stripe]
    b[hem_stripe] = 0.10 + grain[hem_stripe]

    # Slight darkening right at hem edge
    hem_edge = v > 0.96
    r[hem_edge] *= 0.75
    g[hem_edge] *= 0.75
    b[hem_edge] *= 0.75

    rgba = np.ones((size, size, 4), dtype=np.float32)
    rgba[:, :, 0] = np.clip(r, 0.0, 1.0)
    rgba[:, :, 1] = np.clip(g, 0.0, 1.0)
    rgba[:, :, 2] = np.clip(b, 0.0, 1.0)

    img = bpy.data.images.new("SurvivorCape_albedo", width=size, height=size, alpha=False)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(rgba.reshape(-1))
    img.filepath_raw = filepath
    img.file_format = "PNG"
    img.save()
    print(f"Saved albedo texture: {filepath}")


def build_armature() -> bpy.types.Object:
    arm_data = bpy.data.armatures.new("SurvivorCape_Rig")
    arm_obj = bpy.data.objects.new("SurvivorCape_Rig", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones
    root = eb.new("Cape_Root")
    root.head = Vector((SPINE_X, 0.062, 1.435))
    root.tail = Vector((SPINE_X, 0.185, 1.435))

    chains = [
        ("L", +0.145, +0.205),
        ("C", 0.000, 0.000),
        ("R", -0.145, -0.205),
    ]

    for side, x0_off, x1_off in chains:
        p_top = Vector((SPINE_X + x0_off, y_back_profile(0.0), Z_TOP))
        p_bot = Vector((SPINE_X + x1_off, y_back_profile(1.0), Z_HEM))
        parent_bone = root
        for seg in range(4):
            t0 = seg / 4.0
            t1 = (seg + 1) / 4.0
            h = p_top.lerp(p_bot, t0)
            t = p_top.lerp(p_bot, t1)
            # Slight surface curve in Y
            u_approx = 0.0 if side == "C" else (0.74 if side == "L" else -0.74)
            h.y = y_back_profile(t0) - 0.038 * (u_approx * u_approx) * (1.0 - 0.45 * t0)
            t.y = y_back_profile(t1) - 0.038 * (u_approx * u_approx) * (1.0 - 0.45 * t1)

            b = eb.new(f"Cape_{side}_{seg + 1}")
            b.head = h
            b.tail = t
            b.parent = parent_bone
            b.use_connect = False
            parent_bone = b

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def eval_cape_point(u: float, row_t: float) -> Vector:
    """
    u in [-1, 1] (right to left).
    row_t in [-0.15, 1.0]: negative is collar yoke curving over shoulders, [0, 1] is drape.
    """
    if row_t < 0.0:
        # Collar yoke: row_t = -0.15 at shoulder top, 0.0 at Z_TOP
        k = -row_t / 0.15  # 0 at Z_TOP, 1 at collar front edge
        w = half_width(0.0) * (1.0 - 0.14 * k)
        x = SPINE_X + u * w
        # Arch slightly up over the rear trapezius/deltoids so it clears the shoulder blades cleanly
        y_base = y_back_profile(0.0) - 0.018 * (u * u)
        y = y_base - 0.020 * k * (0.45 + 0.55 * (u * u))
        z = Z_TOP + 0.040 * k * (1.0 - 0.12 * (u * u))
        return Vector((x, y, z))

    v = row_t
    w = half_width(v)
    x = SPINE_X + u * w
    y = y_back_profile(v) - 0.010 * (u * u) * (1.0 - 0.45 * v)
    # Subtle pleat contour
    y += 0.005 * math.cos(3.0 * math.pi * u) * v
    # Subtle arched hem drop in center
    z = Z_TOP - CAPE_LEN * v - 0.015 * (1.0 - u * u) * (v * v)
    return Vector((x, y, z))


def build_cape_mesh(arm_obj: bpy.types.Object) -> bpy.types.Object:
    n_cols = 11
    u_vals = [-1.0 + 2.0 * i / (n_cols - 1) for i in range(n_cols)]
    # 2 collar yoke rows + 13 drape rows = 15 rows total
    row_ts = [-0.15, -0.075] + [i / 12.0 for i in range(13)]
    n_rows = len(row_ts)

    verts = []
    uvs = []
    v_param_by_row = []

    for r, rt in enumerate(row_ts):
        v_uv = 0.0 if rt < 0.0 else rt
        # Remap yoke UV smoothly to [0, 0.06] and drape to [0.06, 1.0]
        uv_y = (rt + 0.15) / 1.15
        v_param_by_row.append(rt)
        for c, u in enumerate(u_vals):
            verts.append(eval_cape_point(u, rt))
            uvs.append(((u + 1.0) * 0.5, 1.0 - uv_y))  # Blender UV V=1 is top of image

    faces = []
    for r in range(n_rows - 1):
        for c in range(n_cols - 1):
            v00 = r * n_cols + c
            v10 = r * n_cols + (c + 1)
            v11 = (r + 1) * n_cols + (c + 1)
            v01 = (r + 1) * n_cols + c
            faces.append((v00, v10, v11, v01))

    mesh = bpy.data.meshes.new("SurvivorCape")
    mesh.from_pydata(verts, [], faces)
    mesh.update()

    # Smooth shading on all faces
    for poly in mesh.polygons:
        poly.use_smooth = True

    uv_layer = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            vert_idx = mesh.loops[loop_idx].vertex_index
            uv_layer.data[loop_idx].uv = uvs[vert_idx]

    obj = bpy.data.objects.new("SurvivorCape", mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = arm_obj

    # Add Solidify outward (+Y normal) BEFORE assigning vertex weights so inner & outer shells share identical weights
    solid = obj.modifiers.new("Solidify", "SOLIDIFY")
    solid.thickness = 0.0045
    solid.offset = 1.0
    solid.use_even_offset = True
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier="Solidify")

    # Assign analytical smooth vertex weights
    bone_names = ["Cape_Root"] + [f"Cape_{s}_{i}" for s in ("L", "C", "R") for i in range(1, 5)]
    groups = {name: obj.vertex_groups.new(name=name) for name in bone_names}

    # Map each vertex back to (u, row_t) by inverse X/Z approximation
    for v_idx, vert in enumerate(obj.data.vertices):
        co = vert.co
        # Approximate row_t from Z and Y
        if co.z > Z_TOP + 0.002:
            rt = -0.15 * min(1.0, (co.z - Z_TOP) / 0.025)
        else:
            rt = max(0.0, min(1.0, (Z_TOP - co.z) / CAPE_LEN))

        w = half_width(max(0.0, rt))
        u = max(-1.0, min(1.0, (co.x - SPINE_X) / max(0.05, w)))

        if rt <= 0.0:
            groups["Cape_Root"].add([v_idx], 1.0, "REPLACE")
            continue

        # Smooth transition from Cape_Root into segment 1 over rt in [0, 0.14]
        root_w = max(0.0, 1.0 - rt / 0.14) if rt < 0.14 else 0.0
        drape_w = 1.0 - root_w

        # Horizontal weights across R (u=-0.74), C (u=0), L (u=+0.74)
        if u <= 0.0:
            t_u = min(1.0, abs(u) / 0.74)
            # Smoothstep
            s_u = t_u * t_u * (3.0 - 2.0 * t_u)
            w_R, w_C, w_L = s_u, 1.0 - s_u, 0.0
        else:
            t_u = min(1.0, u / 0.74)
            s_u = t_u * t_u * (3.0 - 2.0 * t_u)
            w_R, w_C, w_L = 0.0, 1.0 - s_u, s_u

        # Vertical weights across 4 segments centered at 0.125, 0.375, 0.625, 0.875
        centers = [0.125, 0.375, 0.625, 0.875]
        seg_w = [max(0.0, 1.0 - abs(rt - c_val) / 0.25) for c_val in centers]
        seg_sum = sum(seg_w)
        if seg_sum > 1e-6:
            seg_w = [x / seg_sum for x in seg_w]
        else:
            seg_w = [0.0, 0.0, 0.0, 1.0]

        if root_w > 1e-5:
            groups["Cape_Root"].add([v_idx], root_w, "REPLACE")

        for side, sw in (("L", w_L), ("C", w_C), ("R", w_R)):
            if sw <= 1e-5:
                continue
            for seg_idx, vw in enumerate(seg_w):
                val = drape_w * sw * vw
                if val > 1e-5:
                    groups[f"Cape_{side}_{seg_idx + 1}"].add([v_idx], val, "REPLACE")

    arm_mod = obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True

    return obj


def verify_clearance_against_survivor(cape_obj: bpy.types.Object, body_obj: bpy.types.Object) -> None:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(body_obj, depsgraph)

    # Note: Body in Survivor.fbx may have inward/outward normals; check signed distance + raycast along -Y
    min_dist = 999.0
    penetrating = 0
    max_z = -999.0
    min_z = 999.0

    for v in cape_obj.data.vertices:
        p = cape_obj.matrix_world @ v.co
        max_z = max(max_z, p.z)
        min_z = min(min_z, p.z)
        loc, normal, idx, dist = bvh.find_nearest(p)
        if loc is not None:
            min_dist = min(min_dist, dist)
            # Inside check: if cape vertex is closer to spine (smaller Y) than body back surface at same (X,Z)
            if p.y < loc.y - 0.001 and abs(p.x - loc.x) < 0.03 and abs(p.z - loc.z) < 0.03:
                penetrating += 1

    print(f"FIT_CHECK: verts={len(cape_obj.data.vertices)}, max_z={max_z:.4f}, min_z={min_z:.4f}, min_dist_to_body={min_dist:.4f}, penetrating={penetrating}")
    assert max_z <= 1.46, f"Cape top Z {max_z:.4f} too high (neck/eyes risk)"
    assert penetrating == 0, f"Found {penetrating} penetrating vertices!"


def render_fit_sheet(cape_obj: bpy.types.Object, albedo_path: str) -> None:
    os.makedirs(RENDER_DIR, exist_ok=True)
    # Temporary material for Blender preview render
    mat = bpy.data.materials.new("TempCapePreview")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(albedo_path)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    cape_obj.data.materials.append(mat)

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items else "BLENDER_EEVEE"
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512

    bpy.ops.object.light_add(type="SUN", location=(2.0, 3.0, 4.0))
    sun = bpy.context.active_object
    sun.data.energy = 3.0
    bpy.ops.object.light_add(type="AREA", location=(-1.5, -2.0, 2.5))
    fill = bpy.context.active_object
    fill.data.energy = 60.0

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam

    views = [
        ("back", Vector((0.0, 2.2, 1.05)), Vector((0.0, 0.0, 1.02))),
        ("profile", Vector((2.2, 0.0, 1.05)), Vector((0.0, 0.05, 1.02))),
        ("back_34", Vector((1.55, 1.65, 1.25)), Vector((0.0, 0.05, 1.02))),
        ("shoulder", Vector((0.75, 0.95, 1.55)), Vector((0.0, 0.08, 1.32))),
    ]

    panel_paths = []
    for name, loc, target in views:
        cam.location = loc
        direction = target - loc
        cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        p = os.path.join(RENDER_DIR, f"panel_{name}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        panel_paths.append(p)

    # Combine 4 panels into 2x2 contact sheet using Blender image API / numpy
    # Load rendered PNGs via bpy.data.images
    imgs = [bpy.data.images.load(p) for p in panel_paths]
    w, h = 512, 512
    sheet = np.zeros((h * 2, w * 2, 4), dtype=np.float32)
    coords = [(h, 0), (h, w), (0, 0), (0, w)]  # top-left, top-right, bottom-left, bottom-right
    for img, (ry, rx) in zip(imgs, coords):
        arr = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        sheet[ry:ry + h, rx:rx + w] = arr

    out_img = bpy.data.images.new("FitSheet", width=w * 2, height=h * 2, alpha=True)
    out_img.pixels.foreach_set(sheet.reshape(-1))
    out_img.filepath_raw = FIT_SHEET_PNG
    out_img.file_format = "PNG"
    out_img.save()
    print(f"Saved diagnostic fit sheet: {FIT_SHEET_PNG}")

    # Clean up preview objects & material before export
    for obj_name in ("PreviewCam", sun.name, fill.name):
        o = bpy.data.objects.get(obj_name)
        if o:
            bpy.data.objects.remove(o, do_unlink=True)
    cape_obj.data.materials.clear()
    bpy.data.materials.remove(mat)


def main() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SURVIVOR_FBX)

    generate_albedo_png(ALBEDO_PNG)
    arm_obj = build_armature()
    cape_obj = build_cape_mesh(arm_obj)

    body_obj = bpy.data.objects["Body"]
    verify_clearance_against_survivor(cape_obj, body_obj)

    os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved working .blend: {BLEND_OUT}")

    render_fit_sheet(cape_obj, ALBEDO_PNG)

    # Remove Survivor objects before exporting standalone SurvivorCape.fbx
    for obj in list(bpy.data.objects):
        if obj not in (arm_obj, cape_obj):
            bpy.data.objects.remove(obj, do_unlink=True)

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    cape_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=CAPE_FBX,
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
    print(f"Exported standalone cape FBX: {CAPE_FBX}")


if __name__ == "__main__":
    main()
