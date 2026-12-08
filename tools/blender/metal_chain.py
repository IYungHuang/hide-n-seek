import math
import os
import bpy
import numpy as np
from mathutils import Matrix, Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(REPO_ROOT, "Assets", "Resources", "SoftObjects")
FBX_OUT = os.path.join(OUT_DIR, "MetalChain.fbx")
ALBEDO_OUT = os.path.join(OUT_DIR, "MetalChain_albedo.png")
BLEND_OUT = os.path.expanduser("~/Downloads/3d準備/MetalChain.blend")

SEG_LEN = 0.13
NUM_LINKS = 10


def clear_scene() -> None:
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for block in (bpy.data.meshes, bpy.data.armatures, bpy.data.materials, bpy.data.images):
        for item in list(block):
            if item.users == 0:
                block.remove(item)


def make_metal_chain_albedo(filepath: str, size: int = 512) -> None:
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    yy, xx = np.mgrid[0:size, 0:size]
    u = xx / float(size - 1)
    v = 1.0 - yy / float(size - 1)

    rng = np.random.default_rng(313)
    grain = rng.normal(0.0, 0.018, size=(size, size)).astype(np.float32)

    # Dark gunmetal forged iron base
    r = np.full((size, size), 0.25, dtype=np.float32) + grain
    g = np.full((size, size), 0.26, dtype=np.float32) + grain
    b = np.full((size, size), 0.28, dtype=np.float32) + grain

    # Brushed forged highlight along ring circumference
    sheen = 0.06 * np.sin(u * math.pi * 4.0) ** 2
    r += sheen
    g += sheen
    b += sheen * 1.05

    # Subtle weathered rust patches in crevices (near v=0.25 and v=0.75)
    rust_band = np.exp(-((v - 0.25) / 0.12) ** 2) + np.exp(-((v - 0.75) / 0.12) ** 2)
    rust_noise = np.clip(0.5 + 0.5 * np.sin(u * 23.0 + v * 17.0), 0.0, 1.0)
    rust = 0.28 * rust_band * rust_noise
    r = r * (1.0 - rust) + 0.42 * rust
    g = g * (1.0 - rust) + 0.19 * rust
    b = b * (1.0 - rust) + 0.09 * rust

    rgba = np.ones((size, size, 4), dtype=np.float32)
    rgba[:, :, 0] = np.clip(r, 0.0, 1.0)
    rgba[:, :, 1] = np.clip(g, 0.0, 1.0)
    rgba[:, :, 2] = np.clip(b, 0.0, 1.0)

    img = bpy.data.images.new("MetalChain_albedo", width=size, height=size, alpha=False)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(rgba.reshape(-1))
    img.filepath_raw = filepath
    img.file_format = "PNG"
    img.save()


def build_armature() -> bpy.types.Object:
    arm_data = bpy.data.armatures.new("MetalChain_Rig")
    arm_obj = bpy.data.objects.new("MetalChain_Rig", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones
    root = eb.new("Soft_0")
    root.head = Vector((0.0, 0.0, 0.06))
    root.tail = Vector((0.0, 0.0, 0.0))

    parent = root
    for i in range(1, NUM_LINKS + 1):
        b = eb.new(f"Soft_{i}")
        b.head = Vector((0.0, 0.0, -(i - 1) * SEG_LEN))
        b.tail = Vector((0.0, 0.0, -i * SEG_LEN))
        b.parent = parent
        b.use_connect = i > 1
        parent = b

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def append_stadium_link(
    verts: list,
    uvs: list,
    faces: list,
    vert_bone_indices: list,
    bone_idx: int,
    center_z: float,
    half_straight: float,
    ring_radius: float,
    wire_radius: float,
    rot_z: float,
    n_loop: int = 24,
    n_tube: int = 10,
) -> None:
    """Appends a closed stadium-shaped forged chain link aligned along Z and rotated around Z."""
    rot_mat = Matrix.Rotation(rot_z, 3, "Z")
    base_v = len(verts)

    # Parameterize closed stadium loop in X-Z plane (major axis Z, minor axis X)
    for i in range(n_loop):
        t = (i / float(n_loop)) * 2.0 * math.pi
        # Smooth stadium-like oval: stretch Z by half_straight
        c_t = math.cos(t)
        s_t = math.sin(t)
        # Centerline point in local X-Z
        cx = ring_radius * c_t
        cz = ring_radius * s_t + math.copysign(half_straight, s_t) * (abs(s_t) ** 0.45)

        # Tangent approximation
        dt = 1e-3
        c_next = math.cos(t + dt)
        s_next = math.sin(t + dt)
        nx = ring_radius * c_next
        nz = ring_radius * s_next + math.copysign(half_straight, s_next) * (abs(s_next) ** 0.45)
        tangent = Vector((nx - cx, 0.0, nz - cz)).normalized()
        binormal = Vector((0.0, 1.0, 0.0))
        normal = tangent.cross(binormal).normalized()

        center = Vector((cx, 0.0, cz))
        u_coord = i / float(n_loop)

        for j in range(n_tube):
            phi = (j / float(n_tube)) * 2.0 * math.pi
            offset = (normal * math.cos(phi) + binormal * math.sin(phi)) * wire_radius
            pos = rot_mat @ (center + offset) + Vector((0.0, 0.0, center_z))
            verts.append(pos)
            uvs.append((u_coord, j / float(n_tube)))
            vert_bone_indices.append(bone_idx)

    for i in range(n_loop):
        i_next = (i + 1) % n_loop
        for j in range(n_tube):
            j_next = (j + 1) % n_tube
            v00 = base_v + i * n_tube + j
            v10 = base_v + i_next * n_tube + j
            v11 = base_v + i_next * n_tube + j_next
            v01 = base_v + i * n_tube + j_next
            faces.append((v00, v10, v11, v01))


def build_chain_mesh(arm_obj: bpy.types.Object, albedo_path: str) -> bpy.types.Object:
    verts = []
    uvs = []
    faces = []
    vert_bone_indices = []

    # Root shackle ring on Soft_0
    append_stadium_link(
        verts, uvs, faces, vert_bone_indices,
        bone_idx=0,
        center_z=0.015,
        half_straight=0.018,
        ring_radius=0.038,
        wire_radius=0.019,
        rot_z=math.pi * 0.5,
    )

    # 10 interlocking heavy forged iron links on Soft_1..Soft_10
    for i in range(1, NUM_LINKS + 1):
        center_z = -(i - 0.5) * SEG_LEN
        rot_z = 0.0 if (i % 2 == 1) else math.pi * 0.5
        is_end_cuff = i == NUM_LINKS
        append_stadium_link(
            verts, uvs, faces, vert_bone_indices,
            bone_idx=i,
            center_z=center_z,
            half_straight=0.046,
            ring_radius=0.044 if is_end_cuff else 0.036,
            wire_radius=0.023 if is_end_cuff else 0.018,
            rot_z=rot_z,
        )

    mesh_data = bpy.data.meshes.new("MetalChain")
    mesh_data.from_pydata(verts, [], faces)
    mesh_data.update()

    uv_layer = mesh_data.uv_layers.new(name="UVMap")
    for poly in mesh_data.polygons:
        poly.use_smooth = True
        for loop_idx in poly.loop_indices:
            vi = mesh_data.loops[loop_idx].vertex_index
            uv_layer.data[loop_idx].uv = uvs[vi]

    mesh_obj = bpy.data.objects.new("MetalChain", mesh_data)
    bpy.context.scene.collection.objects.link(mesh_obj)

    for b_idx in range(NUM_LINKS + 1):
        mesh_obj.vertex_groups.new(name=f"Soft_{b_idx}")

    for v_idx, b_idx in enumerate(vert_bone_indices):
        mesh_obj.vertex_groups[f"Soft_{b_idx}"].add([v_idx], 1.0, "REPLACE")

    mat = bpy.data.materials.new("Mat_MetalChain")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    tex_node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex_node.image = bpy.data.images.load(albedo_path)
    mat.node_tree.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    if bsdf:
        bsdf.inputs["Metallic"].default_value = 0.85
        bsdf.inputs["Roughness"].default_value = 0.42
    mesh_obj.data.materials.append(mat)

    arm_mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = arm_obj
    mesh_obj.parent = arm_obj

    return mesh_obj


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

    make_metal_chain_albedo(ALBEDO_OUT)
    arm_obj = build_armature()
    mesh_obj = build_chain_mesh(arm_obj, ALBEDO_OUT)
    export_fbx(arm_obj, mesh_obj, FBX_OUT)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved blend file: {BLEND_OUT}")


if __name__ == "__main__":
    main()
