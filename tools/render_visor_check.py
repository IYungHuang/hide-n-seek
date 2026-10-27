import bpy
import os

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.open_mainfile(filepath=os.path.expanduser('~/Downloads/3d準備/oni/HeavyOni_Meshy_Rigged.blend'))

mesh = bpy.data.objects.get('HeavyOni')
verts = mesh.data.vertices

# Define the face mask & helmet mask:
# Helmet dome: |X| <= 0.32, -0.65 <= Y <= 0.30, Z >= 1.70
# Face mask / snout: |X| <= 0.30, Y <= -0.12, Z >= 1.64
# This covers 100% of the protruding diving helmet, front face cage, grille, and visor!
head_mask = set()
for v in verts:
    x, y, z = v.co.x, v.co.y, v.co.z
    is_helmet_dome = (abs(x) <= 0.32 and -0.65 <= y <= 0.30 and z >= 1.70)
    is_front_visor = (abs(x) <= 0.28 and y <= -0.12 and z >= 1.64)
    if is_helmet_dome or is_front_visor:
        head_mask.add(v.index)

print(f'Total Head & Visor vertices: {len(head_mask)}')

# Create vertex color layer to visualize
if not mesh.data.color_attributes:
    vcol = mesh.data.color_attributes.new(name="RigidCheck", type='BYTE_COLOR', domain='POINT')
else:
    vcol = mesh.data.color_attributes[0]

for i, v in enumerate(verts):
    if i in head_mask:
        vcol.data[i].color = (1.0, 0.1, 0.1, 1.0) # RED = Head & Face Mask
    elif abs(v.co.x) <= 0.35 and v.co.y < 0.14 and 1.25 <= v.co.z < 1.64:
        vcol.data[i].color = (0.1, 0.2, 1.0, 1.0) # BLUE = Chestplate
    elif abs(v.co.x) <= 0.48 and v.co.y >= 0.14 and 1.15 <= v.co.z <= 2.08:
        vcol.data[i].color = (0.1, 0.8, 1.0, 1.0) # CYAN = Tanks
    else:
        vcol.data[i].color = (0.3, 0.3, 0.3, 1.0) # GRAY = Cloth / Limbs

# Setup camera for head close-up (side-front 3/4 view)
cam_data = bpy.data.cameras.new("CloseUpCam")
cam_obj = bpy.data.objects.new("CloseUpCam", cam_data)
bpy.context.scene.collection.objects.link(cam_obj)
cam_obj.location = (1.2, -1.8, 1.85)
cam_obj.rotation_euler = (1.45, 0.0, 0.58) # Looking at head

# Light
light_data = bpy.data.lights.new("CloseUpLight", type='SUN')
light_data.energy = 4.0
light_obj = bpy.data.objects.new("CloseUpLight", light_data)
bpy.context.scene.collection.objects.link(light_obj)
light_obj.rotation_euler = (0.8, 0.2, 0.5)

# Render settings
bpy.context.scene.camera = cam_obj
bpy.context.scene.render.resolution_x = 960
bpy.context.scene.render.resolution_y = 720
bpy.context.scene.render.film_transparent = False

# Material to show vertex colors
mat = bpy.data.materials.new("VColMat")
mat.use_nodes = True
bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
vcol_node = mat.node_tree.nodes.new("ShaderNodeVertexColor")
vcol_node.layer_name = "RigidCheck"
mat.node_tree.links.new(vcol_node.outputs["Color"], bsdf.inputs["Base Color"])
mesh.data.materials.clear()
mesh.data.materials.append(mat)

out_png = "/Users/appgongyong/.gemini/antigravity/brain/1dd0a1ec-cb59-4678-ad42-96470a821577/Visor_Rigid_Mask_Check.png"
bpy.context.scene.render.filepath = out_png
bpy.ops.render.render(write_still=True)
print(f"Rendered close-up check to: {out_png}")
