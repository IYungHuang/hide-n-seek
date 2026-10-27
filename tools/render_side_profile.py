import bpy
import os

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.open_mainfile(filepath=os.path.expanduser('~/Downloads/3d準備/oni/HeavyOni_Meshy_Rigged.blend'))

mesh = bpy.data.objects.get('HeavyOni')

# Let's render a side-view orthographic profile (looking from +X towards -X)
# X = 0 slice
cam_data = bpy.data.cameras.new("SideCam")
cam_data.type = 'ORTHO'
cam_data.ortho_scale = 1.5
cam_obj = bpy.data.objects.new("SideCam", cam_data)
bpy.context.scene.collection.objects.link(cam_obj)
cam_obj.location = (2.5, -0.15, 1.70)
cam_obj.rotation_euler = (1.570796, 0.0, 1.570796) # Looking along -X at (0, -0.15, 1.70)

# Light
light_data = bpy.data.lights.new("SideLight", type='SUN')
light_data.energy = 3.0
light_obj = bpy.data.objects.new("SideLight", light_data)
bpy.context.scene.collection.objects.link(light_obj)
light_obj.rotation_euler = (0.5, 0.5, 1.0)

bpy.context.scene.camera = cam_obj
bpy.context.scene.render.resolution_x = 800
bpy.context.scene.render.resolution_y = 800

# Color by current vertex group: Head vs Chest vs other
if not mesh.data.color_attributes:
    vcol = mesh.data.color_attributes.new(name="GroupCheck", type='BYTE_COLOR', domain='POINT')
else:
    vcol = mesh.data.color_attributes[0]

head_vg = mesh.vertex_groups.get("Head")
chest_vg = mesh.vertex_groups.get("Chest")

for i, v in enumerate(mesh.data.vertices):
    w_head = 0.0
    w_chest = 0.0
    for g in v.groups:
        if head_vg and g.group == head_vg.index: w_head = g.weight
        if chest_vg and g.group == chest_vg.index: w_chest = g.weight
    
    if w_head > 0.8:
        vcol.data[i].color = (1.0, 0.0, 0.0, 1.0) # RED = Head
    elif w_chest > 0.8:
        vcol.data[i].color = (0.0, 0.3, 1.0, 1.0) # BLUE = Chest
    elif w_head > 0.1 or w_chest > 0.1:
        vcol.data[i].color = (1.0, 1.0, 0.0, 1.0) # YELLOW = Blended
    else:
        vcol.data[i].color = (0.3, 0.3, 0.3, 1.0) # GRAY = Other

mat = bpy.data.materials.new("VColMat2")
mat.use_nodes = True
bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
vcol_node = mat.node_tree.nodes.new("ShaderNodeVertexColor")
vcol_node.layer_name = "GroupCheck"
mat.node_tree.links.new(vcol_node.outputs["Color"], bsdf.inputs["Base Color"])
mesh.data.materials.clear()
mesh.data.materials.append(mat)

out_png = "/Users/appgongyong/.gemini/antigravity/brain/1dd0a1ec-cb59-4678-ad42-96470a821577/Side_Profile_Weight_Check.png"
bpy.context.scene.render.filepath = out_png
bpy.ops.render.render(write_still=True)
print("Saved side profile check to:", out_png)
