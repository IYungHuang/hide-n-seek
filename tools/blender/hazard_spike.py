import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix

PROJECT = "/Users/appgongyong/hide-n-seek"
TEX_PATH = os.path.join(PROJECT, "Assets", "Art", "Props", "Textures", "HazardSpike_Side.png")
FBX_PATH = os.path.join(PROJECT, "Assets", "Art", "Props", "HazardSpike.fbx")
BLEND_DIR = os.path.expanduser("~/Downloads/3d準備/spike")
BLEND_PATH = os.path.join(BLEND_DIR, "HazardSpike.blend")

def build_spike():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    
    # 建立主集合
    col = bpy.data.collections.new("HazardSpike")
    bpy.context.scene.collection.children.link(col)
    
    # 建立材質
    mat = bpy.data.materials.new("HazardSpike_Mat")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    
    # 載入貼圖
    if os.path.exists(TEX_PATH):
        tex_image = nodes.new('ShaderNodeTexImage')
        tex_image.image = bpy.data.images.load(TEX_PATH)
        links.new(tex_image.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Metallic'].default_value = 0.6
    bsdf.inputs['Roughness'].default_value = 0.4
    
    parts = []
    
    # 1. 底座 (Base Plate): 0.44m x 0.44m x 0.03m (Z: 0.00 -> 0.03)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0.015))
    base = bpy.context.active_object
    base.scale = (0.44, 0.40, 0.03)
    bpy.ops.object.transform_apply(scale=True)
    parts.append(base)
    
    # 底座上層縮小台階 (Z: 0.03 -> 0.06)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0.045))
    step = bpy.context.active_object
    step.scale = (0.36, 0.32, 0.03)
    bpy.ops.object.transform_apply(scale=True)
    parts.append(step)
    
    # 2. 下部液壓套筒 (Hydraulic Cylinder, Z: 0.06 -> 0.34)
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.08, depth=0.28, location=(0, 0, 0.20))
    cylinder = bpy.context.active_object
    parts.append(cylinder)
    
    # 3. 兩側液壓副桿 (Side Rods, Z: 0.06 -> 0.40)
    for sign in (-1, 1):
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.018, depth=0.34, location=(sign * 0.14, 0, 0.23))
        rod = bpy.context.active_object
        parts.append(rod)
        
    # 4. 中間固定法蘭座 (Mounting Collar, Z: 0.34 -> 0.48)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0.41))
    collar = bpy.context.active_object
    collar.scale = (0.24, 0.20, 0.14)
    bpy.ops.object.transform_apply(scale=True)
    parts.append(collar)
    
    # 中間圓形轉軸外蓋
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.08, depth=0.24, location=(0, 0, 0.41), rotation=(math.pi/2, 0, 0))
    pin = bpy.context.active_object
    parts.append(pin)
    
    # 5. 上部尖刺柱身 (Spike Shaft, Z: 0.48 -> 0.65)
    # 四角柱 (0.10 x 0.10)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0.565))
    shaft = bpy.context.active_object
    shaft.scale = (0.10, 0.10, 0.17)
    bpy.ops.object.transform_apply(scale=True)
    parts.append(shaft)
    
    # 6. 最頂端四角錐刺 (Spike Tip, Z: 0.65 -> 0.82)
    # 用 bmesh 製作精確四角錐
    bm = bmesh.new()
    v0 = bm.verts.new((-0.05, -0.05, 0.65))
    v1 = bm.verts.new(( 0.05, -0.05, 0.65))
    v2 = bm.verts.new(( 0.05,  0.05, 0.65))
    v3 = bm.verts.new((-0.05,  0.05, 0.65))
    top = bm.verts.new((0.0, 0.0, 0.82)) # 頂點
    
    bm.faces.new((v3, v2, v1, v0)) # 底面
    bm.faces.new((v0, v1, top))    # 前
    bm.faces.new((v1, v2, top))    # 右
    bm.faces.new((v2, v3, top))    # 後
    bm.faces.new((v3, v0, top))    # 左
    
    mesh = bpy.data.meshes.new("SpikeTipMesh")
    bm.to_mesh(mesh)
    bm.free()
    tip = bpy.data.objects.new("SpikeTip", mesh)
    col.objects.link(tip)
    parts.append(tip)
    
    # 合併所有部件
    for p in parts:
        if p.name not in col.objects:
            col.objects.link(p)
            
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = base
    bpy.ops.object.join()
    
    spike_obj = bpy.context.active_object
    spike_obj.name = "HazardSpike"
    spike_obj.data.materials.clear()
    spike_obj.data.materials.append(mat)
    
    # 自動投影 UV (從正面與側面投影)
    # 我們以 Z 高度 (0 -> 0.82) 映射 V: 0 -> 1
    # X 寬度 (-0.22 -> +0.22) 映射 U: 0 -> 1
    mesh = spike_obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            vert_idx = mesh.loops[loop_idx].vertex_index
            co = mesh.vertices[vert_idx].co
            # 正面投影
            u = 0.5 + (co.x / 0.44) * 0.85
            v = co.z / 0.82
            uv_layer[loop_idx].uv = (min(max(u, 0.0), 1.0), min(max(v, 0.0), 1.0))
            
    # 設定平滑
    for poly in mesh.polygons:
        poly.use_smooth = False
        
    # 建立相機與燈光方便檢視
    bpy.ops.object.camera_add(location=(0.8, -1.2, 0.6), rotation=(1.25, 0, 0.6))
    cam = bpy.context.active_object
    cam.name = "SpikeCam"
    bpy.context.scene.camera = cam
    
    bpy.ops.object.light_add(type='SUN', location=(2, -2, 4))
    
    # 匯出 FBX
    os.makedirs(os.path.dirname(FBX_PATH), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    spike_obj.select_set(True)
    bpy.context.view_layer.objects.active = spike_obj
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=True,
        object_types={'MESH'},
        axis_forward='-Z',
        axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL',
        bake_anim=False
    )
    print("Exported FBX successfully to:", FBX_PATH)
    
    os.makedirs(BLEND_DIR, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print("Saved Blend file to:", BLEND_PATH)

if __name__ == "__main__":
    build_spike()
