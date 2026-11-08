# A generated (Meshy) item into the game: decimated, scaled, its origin where the hand holds it, its head along Unity +Y and its marked side along Unity +Z, the maps made ready for the Standard shader.
# Run: blender -b --factory-startup --python tools/blender/import_item.py -- <source fbx> <out dir> <name> <scale> <ox,oy,oz> <head axis> <front axis> <triangles>
# Axes are the source's, like -x or +y. Writes <name>.fbx, <name>_albedo.png, <name>_normal.png, <name>_metalgloss.png.
# The source may also be a .blend with one mesh whose Principled material carries the maps (packed images are fine): the maps are read from the material's own nodes.
import bpy, os, sys, glob
import numpy as np
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index('--') + 1:]
src, out, name, scale = args[0], args[1], args[2], float(args[3])
origin = Vector([float(v) for v in args[4].split(',')])
AXES = {'+x': (1, 0, 0), '-x': (-1, 0, 0), '+y': (0, 1, 0), '-y': (0, -1, 0), '+z': (0, 0, 1), '-z': (0, 0, -1)}
head, front = Vector(AXES[args[5]]), Vector(AXES[args[6]])
triangles = int(args[7])
FROM_BLEND = src.lower().endswith('.blend')
if FROM_BLEND:
    bpy.ops.wm.open_mainfile(filepath=src)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.obj_import(filepath=src) if src.lower().endswith('.obj') else bpy.ops.import_scene.fbx(filepath=src)
ob = next(o for o in bpy.data.objects if o.type == 'MESH')
bpy.context.view_layer.objects.active = ob
ob.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
# Meshy's UVs only fit its own dense mesh (decimated, a straight band came out jagged): the low model gets UVs of its own and everything is baked onto them from the high one.
high = ob
ob = high.copy()
ob.data = high.data.copy()
ob.name = name
bpy.context.scene.collection.objects.link(ob)
bpy.ops.object.select_all(action='DESELECT')
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
d = ob.modifiers.new('d', 'DECIMATE')
d.ratio = min(1.0, triangles / sum(len(p.vertices) - 2 for p in ob.data.polygons))
bpy.ops.object.modifier_apply(modifier='d')
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.004)
bpy.ops.object.mode_set(mode='OBJECT')
SIZE = 1024
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 8
scene.cycles.device = 'CPU'
baker = bpy.data.materials.new('baker')
baker.use_nodes = True
target_node = baker.node_tree.nodes.new('ShaderNodeTexImage')
baker.node_tree.nodes.active = target_node
ob.data.materials.clear()
ob.data.materials.append(baker)
source = high.data.materials[0]
tree = source.node_tree
bsdf = next(n for n in tree.nodes if n.type == 'BSDF_PRINCIPLED')
output = next(n for n in tree.nodes if n.type == 'OUTPUT_MATERIAL')
stem = os.path.splitext(os.path.basename(src))[0]


def image_for(pattern):
    if FROM_BLEND:
        # The image feeding the matching Principled input (the colour map is "<stem>.png", then "_metallic", "_roughness").
        socket = 'Metallic' if pattern.endswith('_metallic.png') else 'Roughness' if pattern.endswith('_roughness.png') else 'Base Color'
        return bsdf.inputs[socket].links[0].from_node.image
    return bpy.data.images.load(glob.glob(os.path.join(os.path.dirname(src), pattern))[0])


def bake(kind, filename, colour):
    image = bpy.data.images.new(filename, SIZE, SIZE, alpha=False)
    image.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
    target_node.image = image
    bpy.ops.object.select_all(action='DESELECT')
    high.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    extent = max(high.dimensions)
    bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=extent * 0.012, max_ray_distance=extent * 0.03, margin=8, use_clear=True)
    return image


def emit_of(pattern, colour):
    """Sends a map straight out of the high model's surface, so a bake reads it as it is."""
    for link in list(output.inputs['Surface'].links):
        tree.links.remove(link)
    node = tree.nodes.new('ShaderNodeTexImage')
    node.image = image_for(pattern)
    node.image.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
    emission = tree.nodes.new('ShaderNodeEmission')
    tree.links.new(node.outputs[0], emission.inputs['Color'])
    tree.links.new(emission.outputs[0], output.inputs['Surface'])


def pixels_of(image):
    data = np.empty(SIZE * SIZE * 4, dtype=np.float32)
    image.pixels.foreach_get(data)
    return data.reshape(SIZE, SIZE, 4)


def write(image, filename):
    image.filepath_raw = os.path.join(out, filename)
    image.file_format = 'PNG'
    image.save()


emit_of(stem + '.png', True)
write(bake('EMIT', name + '_albedo.png', True), name + '_albedo.png')
# Some downloads (an .obj) have only the colour: a worn metal's values stand in for the other maps.
if FROM_BLEND or glob.glob(os.path.join(os.path.dirname(src), stem + '_metallic.png')):
    emit_of(stem + '_metallic.png', False)
    metal = pixels_of(bake('EMIT', 'metal', False))
    emit_of(stem + '_roughness.png', False)
    rough = pixels_of(bake('EMIT', 'rough', False))
else:
    metal = np.full((SIZE, SIZE, 4), 0.3, dtype=np.float32)
    rough = np.full((SIZE, SIZE, 4), 0.6, dtype=np.float32)
packed = metal.copy()
packed[:, :, 0:3] = metal[:, :, 0:1]
packed[:, :, 3] = 1.0 - rough[:, :, 0]
image = bpy.data.images.new('metalgloss', SIZE, SIZE, alpha=True)
image.colorspace_settings.name = 'Non-Color'
image.pixels.foreach_set(packed.reshape(-1))
write(image, name + '_metalgloss.png')
# The normals: the high model's own shape and its normal map, as seen from the low one.
for link in list(output.inputs['Surface'].links):
    tree.links.remove(link)
tree.links.new(bsdf.outputs[0], output.inputs['Surface'])
write(bake('NORMAL', name + '_normal.png', False), name + '_normal.png')
bpy.data.objects.remove(high)
bpy.ops.object.select_all(action='DESELECT')
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
# Source axes to Blender's: head to +Z and front to -Y, which the FBX export below turns into Unity's +Y and +Z.
to_z, to_minus_y = head, front
x = (to_minus_y * -1).cross(to_z)
turn = Matrix((x, to_minus_y * -1, to_z)).to_4x4()
ob.data.transform(Matrix.Scale(scale, 4) @ turn @ Matrix.Translation(-origin))
ob.data.update()
vs = [v.co for v in ob.data.vertices]
print('ITEMOUT', name, 'dims mm', [round((max(v[i] for v in vs) - min(v[i] for v in vs)) * 1000, 1) for i in range(3)], 'z', round(min(v[2] for v in vs), 4), round(max(v[2] for v in vs), 4), 'tris', sum(len(p.vertices) - 2 for p in ob.data.polygons))
for m in list(ob.data.materials):
    bpy.data.materials.remove(m)
ob.data.materials.clear()
bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + '.fbx'), use_selection=True, axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'}, mesh_smooth_type='FACE', path_mode='COPY', embed_textures=False)


