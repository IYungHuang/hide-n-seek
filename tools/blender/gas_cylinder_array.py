"""Build the GasCylinderArray prop (wasteland high-pressure bottle bank) for Unity.

Reference: the 2026-10-25 turnaround (front 11.39.40, side 11.39.57, back
11.40.09) in ~/Downloads/3d準備/gascan/.  Panels prepared by
tools/blender/gas_cylinder_textures.py.

Layout (metres, world: front = -Y, up = Z, base centre at the origin)
--------------------------------------------------------------------
  z 0.00 - 0.12   steel base plate + plinth, corner feet, sloped front pad
  z 0.12 - 1.87   four bottles, 2 x 2: front pair X +/-0.305 Y -0.095 (r 0.155),
                  back pair X +/-0.160 Y +0.135 (r 0.148).  This is the only
                  arrangement that satisfies all three views: the front view
                  shows two wide bottles with a plumbing gap, the side view
                  shows two bottles one behind the other, and the back view
                  shows the back pair between the front pair.
  z 0.56 / 1.20   two rusty steel clamping straps, quick-release latches
  z 0.37 - 1.31   welded H brackets and four lifting lugs on the back
  z 0.11 - 1.90   vertical I-beam wall frame at Y +0.27..+0.33
  z 1.42 - 1.78   brass handwheel (O 0.35) on the front valve block, gauges,
                  regulator barrel, copper pipe runs and rubber hoses

Texture
-------
One tri-planar material samples the three prepared views by world position and
face normal (front/back/side blend), then the prop is baked to a single atlas
per object so Unity gets one material and one texture.  Metallic 0.6 and
roughness 0.7 as requested in the brief.

Run inside Blender (the MCP session or headless):

    blender -b --factory-startup -P tools/blender/gas_cylinder_array.py

Set GAS_BAKE=0 to skip the bake and inspect the projection directly.

Outputs
-------
<repo>/Assets/Art/Props/GasCylinderArray.fbx
<repo>/Assets/Art/Props/Textures/GasCylinderArray_Body.png
<repo>/Assets/Art/Props/Textures/GasCylinderArray_Valve.png
~/Downloads/3d準備/gascan/GasCylinderArray.blend   (working file, outside Assets/)
"""

import math
import os

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

PROJECT = "/Users/appgongyong/hide-n-seek"
TEX = os.path.join(PROJECT, "Assets", "Art", "Props", "Textures")
FBX = os.path.join(PROJECT, "Assets", "Art", "Props", "GasCylinderArray.fbx")
BLEND = os.path.expanduser("~/Downloads/3d準備/gascan/GasCylinderArray.blend")
COLLECTION = "GasCylinderArray"
BAKE = os.environ.get("GAS_BAKE", "1") != "0"
CHECK = os.environ.get("GAS_CHECK", "0") == "1"
BAKE_BODY = 2048
BAKE_VALVE = 1024

# --------------------------------------------------------------------------- #
# layout (metres)
# --------------------------------------------------------------------------- #
BASE_W, BASE_D, BASE_H = 1.08, 0.60, 0.196
PLINTH_TOP = 0.12
BODY_TOP = 1.90
FRONT_CYL = (-0.305, -0.145)
BACK_CYL = (0.165, 0.115)
CYL_R_FRONT, CYL_R_BACK = 0.155, 0.138
CYL_Z0 = 0.19
CYL_H_FRONT, CYL_H_BACK = 1.700, 1.670
STRAP_FRONT_Y, STRAP_BACK_Y = -0.310, 0.264
STRAP_SIDE_X = 0.466

M_PROJ = "GCA_Projected"
M_STEEL = "GCA_Steel"
M_BRASS = "GCA_Brass"
M_COPPER = "GCA_Copper"
M_RUBBER = "GCA_Rubber"
M_DARK = "GCA_Dark"
M_DIAL = "GCA_Dial"

# (radius / 0.155, height / 1.0) - bottle outline: straight shell, shoulder,
# sunken neck, then the small domed valve cover the references show.
CYL_PROFILE = (
    (0.720, 0.000),
    (0.960, 0.006),
    (1.000, 0.018),
    (1.000, 0.800),
    (0.997, 0.812),
    (0.978, 0.828),
    (0.930, 0.846),
    (0.845, 0.863),
    (0.735, 0.879),
    (0.630, 0.893),
    (0.560, 0.903),
    (0.535, 0.912),
    (0.525, 0.930),
    (0.545, 0.944),
    (0.552, 0.968),
    (0.530, 0.980),
    (0.470, 0.989),
    (0.370, 0.995),
    (0.200, 0.999),
    (0.000, 1.000),
)

COL = None
PARTS = []


# --------------------------------------------------------------------------- #
# scene helpers
# --------------------------------------------------------------------------- #
def reset_collection():
    collection = bpy.data.collections.get(COLLECTION)
    if collection is not None:
        for obj in list(collection.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        return collection
    collection = bpy.data.collections.new(COLLECTION)
    bpy.context.scene.collection.children.link(collection)
    return collection


def _adopt(obj, name, mat, bevel=0.0, smooth=False):
    obj.name = name
    obj.data.name = name
    for link in list(obj.users_collection):
        link.objects.unlink(obj)
    COL.objects.link(obj)
    if bevel > 0.0:
        modifier = obj.modifiers.new("bevel", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
        modifier.limit_method = "ANGLE"
        modifier.angle_limit = math.radians(40)
    if mat is not None:
        obj.data.materials.append(mat)
    for polygon in getattr(obj.data, "polygons", []):
        polygon.use_smooth = smooth
    PARTS.append(obj)
    return obj


def box(name, center, size, mat, bevel=0.008, smooth=False):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=center)
    obj = bpy.context.active_object
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return _adopt(obj, name, mat, bevel, smooth)


def cyl(name, center, radius, depth, mat, axis="Z", verts=24, bevel=0.0, smooth=True):
    rotation = {"Z": (0.0, 0.0, 0.0), "Y": (math.radians(90), 0.0, 0.0), "X": (0.0, math.radians(90), 0.0)}[axis]
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=center)
    obj = bpy.context.active_object
    obj.rotation_euler = Euler(rotation)
    return _adopt(obj, name, mat, bevel, smooth)


def cyl_between(name, a, b, radius, mat, verts=16, bevel=0.0):
    a, b = Vector(a), Vector(b)
    direction = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=direction.length, location=(a + b) * 0.5)
    obj = bpy.context.active_object
    obj.rotation_euler = direction.to_track_quat("Z", "Y").to_euler()
    return _adopt(obj, name, mat, bevel, True)


def sphere(name, center, radius, mat, segments=24, rings=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=radius, location=center)
    return _adopt(bpy.context.active_object, name, mat, 0.0, True)


def torus(name, center, major, minor, mat, axis="Y", maj_seg=28, min_seg=10):
    bpy.ops.mesh.primitive_torus_add(
        location=center, major_radius=major, minor_radius=minor,
        major_segments=maj_seg, minor_segments=min_seg,
    )
    obj = bpy.context.active_object
    if axis == "Y":
        obj.rotation_euler = Euler((math.radians(90), 0.0, 0.0))
    elif axis == "X":
        obj.rotation_euler = Euler((0.0, math.radians(90), 0.0))
    return _adopt(obj, name, mat, 0.0, True)


def beam(name, start, end, width, height, mat, bevel=0.006, taper=1.0):
    start, end = Vector(start), Vector(end)
    direction = end - start
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(start + end) * 0.5)
    obj = bpy.context.active_object
    obj.scale = (direction.length, width, height)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.rotation_euler = direction.to_track_quat("X", "Z").to_euler()
    if taper != 1.0:
        for vert in obj.data.vertices:
            if vert.co.x > 0.0:
                vert.co.y *= taper
                vert.co.z *= taper
    return _adopt(obj, name, mat, bevel)


def lathe(name, cx, cy, profile, mat, segments=48):
    """Revolve a (radius, z) profile around the vertical axis at (cx, cy)."""
    rings = [(r, z) for (r, z) in profile if r > 1e-6]
    verts = []
    for radius, z in rings:
        for s in range(segments):
            angle = 2.0 * math.pi * s / segments
            verts.append((cx + radius * math.cos(angle), cy + radius * math.sin(angle), z))
    faces = []
    for i in range(len(rings) - 1):
        for s in range(segments):
            s2 = (s + 1) % segments
            faces.append((i * segments + s, i * segments + s2, (i + 1) * segments + s2, (i + 1) * segments + s))

    bottom_z = profile[0][1]
    top_z = profile[-1][1]
    bottom_center = len(verts)
    verts.append((cx, cy, bottom_z))
    for s in range(segments):
        s2 = (s + 1) % segments
        faces.append((bottom_center, s2, s))
    top_center = len(verts)
    verts.append((cx, cy, top_z))
    base = (len(rings) - 1) * segments
    for s in range(segments):
        s2 = (s + 1) % segments
        faces.append((top_center, base + s, base + s2))

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    COL.objects.link(obj)
    obj.data.materials.append(mat)
    for polygon in mesh.polygons:
        polygon.use_smooth = True
    PARTS.append(obj)
    return obj


def tube(name, points, radius, mat, per_segment=6, bevel_res=2):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.bevel_resolution = bevel_res
    curve.resolution_u = per_segment
    spline = curve.splines.new("POLY")
    sampled = catmull_rom([Vector(p) for p in points], per_segment + 2)
    spline.points.add(len(sampled) - 1)
    for point, value in zip(spline.points, sampled):
        point.co = (value.x, value.y, value.z, 1.0)
    obj = bpy.data.objects.new(name, curve)
    COL.objects.link(obj)
    obj.data.materials.append(mat)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.object.convert(target="MESH")
    converted = bpy.context.active_object
    converted.name = name
    converted.data.name = name
    for polygon in converted.data.polygons:
        polygon.use_smooth = True
    PARTS.append(converted)
    return converted


def catmull_rom(points, per_segment=8):
    if len(points) < 2:
        return points
    padded = [points[0]] + list(points) + [points[-1]]
    out = []
    for index in range(len(padded) - 3):
        p0, p1, p2, p3 = padded[index:index + 4]
        for step in range(per_segment):
            t = step / float(per_segment)
            t2, t3 = t * t, t * t * t
            out.append(
                0.5 * ((2.0 * p1) + (-p0 + p2) * t + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2 + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3)
            )
    out.append(points[-1])
    return out


def bolt(name, center, mat, axis="Y", radius=0.018, height=0.028):
    return cyl(name, center, radius, height, mat, axis=axis, verts=6, smooth=False)


# --------------------------------------------------------------------------- #
# materials
# --------------------------------------------------------------------------- #
def new_material(name):
    material = bpy.data.materials.get(name)
    if material is not None:
        bpy.data.materials.remove(material)
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes = material.node_tree.nodes
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    material.node_tree.links.new(shader.outputs["BSDF"], output.inputs["Surface"])
    material.diffuse_color = (0.45, 0.55, 0.48, 1.0)
    return material, nodes, material.node_tree.links, shader


def grunge(material, shader, base, metallic, roughness, scale=18.0, amount=0.35, rust=(0.26, 0.13, 0.06)):
    """Large rust patches + fine speckle, so solid-colour parts do not bake flat.

    Two noises keep the surface readable at bake resolution: the coarse one
    decides where rust blooms, the fine one breaks up the paint so the atlas
    does not look like a flat fill.
    """
    nodes, links = material.node_tree.nodes, material.node_tree.links

    coarse = nodes.new("ShaderNodeTexNoise")
    coarse.inputs["Scale"].default_value = scale
    coarse.inputs["Detail"].default_value = 8.0
    coarse.inputs["Roughness"].default_value = 0.62
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.50
    ramp.color_ramp.elements[0].color = (*base, 1.0)
    ramp.color_ramp.elements[1].position = 0.72
    ramp.color_ramp.elements[1].color = (*rust, 1.0)
    links.new(coarse.outputs["Fac"], ramp.inputs["Fac"])

    fine = nodes.new("ShaderNodeTexNoise")
    fine.inputs["Scale"].default_value = scale * 7.0
    fine.inputs["Detail"].default_value = 4.0
    fine.inputs["Roughness"].default_value = 0.5
    shade = nodes.new("ShaderNodeMapRange")
    shade.inputs["From Min"].default_value = 0.25
    shade.inputs["From Max"].default_value = 0.75
    shade.inputs["To Min"].default_value = 0.72
    shade.inputs["To Max"].default_value = 1.18
    shade.clamp = True
    links.new(fine.outputs["Fac"], shade.inputs["Value"])

    mix = nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = amount
    links.new(ramp.outputs["Color"], mix.inputs[6])
    links.new(shade.outputs[0], mix.inputs[7])
    links.new(mix.outputs[2], shader.inputs["Base Color"])

    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = roughness
    return material


def solid_material(name, colour, metallic, roughness):
    material, _, _, shader = new_material(name)
    shader.inputs["Base Color"].default_value = (*colour, 1.0)
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = roughness
    material.diffuse_color = (*colour, 1.0)
    return material


def projection_material():
    """Tri-planar world-space projection of the three reference panels."""
    material, nodes, links, shader = new_material(M_PROJ)
    material.diffuse_color = (0.45, 0.55, 0.48, 1.0)

    geom = nodes.new("ShaderNodeNewGeometry")
    pos = nodes.new("ShaderNodeSeparateXYZ")
    nrm = nodes.new("ShaderNodeSeparateXYZ")
    links.new(geom.outputs["Position"], pos.inputs[0])
    links.new(geom.outputs["Normal"], nrm.inputs[0])

    def view(filename, input_vec, scale, location):
        map_node = nodes.new("ShaderNodeMapping")
        map_node.vector_type = "POINT"
        map_node.inputs["Scale"].default_value = scale
        map_node.inputs["Location"].default_value = location
        links.new(input_vec, map_node.inputs["Vector"])
        image_node = nodes.new("ShaderNodeTexImage")
        image = bpy.data.images.load(os.path.join(TEX, filename), check_existing=True)
        image.colorspace_settings.name = "sRGB"
        image_node.image = image
        image_node.extension = "EXTEND"
        image_node.interpolation = "Linear"
        links.new(map_node.outputs["Vector"], image_node.inputs["Vector"])
        return image_node.outputs["Color"]

    # u = 0.5 + 0.8803 x, v = z / 1.90      (front view)
    combine_f = nodes.new("ShaderNodeCombineXYZ")
    links.new(pos.outputs["X"], combine_f.inputs["X"])
    links.new(pos.outputs["Z"], combine_f.inputs["Y"])
    front_col = view("GasCylinderArray_Front.png", combine_f.outputs[0], (0.8803, 1.0 / 1.90, 1.0), (0.5, 0.0, 0.0))

    # side view, right side of the prop: back at u 0, front at u 1.
    # Two scales: the base/frame columns align with the base edges, while the
    # bottles use the bottle edges (the drawing's depth is wider than the
    # 0.62 m built depth, so one scale cannot fit both).
    combine_s = nodes.new("ShaderNodeCombineXYZ")
    links.new(pos.outputs["Y"], combine_s.inputs["X"])
    links.new(pos.outputs["Z"], combine_s.inputs["Y"])
    side_col = view("GasCylinderArray_Side.png", combine_s.outputs[0], (-1.27, 1.0 / 1.90, 1.0), (0.49, 0.0, 0.0))

    # u = 0.4961 - 0.8963 x        (back view, mirrored)
    combine_b = nodes.new("ShaderNodeCombineXYZ")
    links.new(pos.outputs["X"], combine_b.inputs["X"])
    links.new(pos.outputs["Z"], combine_b.inputs["Y"])
    back_col = view("GasCylinderArray_Back.png", combine_b.outputs[0], (-0.900, 1.0 / 1.90, 1.0), (0.500, 0.0, 0.0))

    def mix(a_socket, b_socket, factor_socket):
        node = nodes.new("ShaderNodeMix")
        node.data_type = "RGBA"
        node.clamp_factor = True
        links.new(factor_socket, node.inputs[0])
        links.new(a_socket, node.inputs[6])
        links.new(b_socket, node.inputs[7])
        return node.outputs[2]

    front_back = nodes.new("ShaderNodeMapRange")
    front_back.inputs["From Min"].default_value = -0.55
    front_back.inputs["From Max"].default_value = 0.55
    front_back.inputs["To Min"].default_value = 0.0
    front_back.inputs["To Max"].default_value = 1.0
    front_back.clamp = True
    links.new(nrm.outputs["Y"], front_back.inputs["Value"])
    fb = mix(front_col, back_col, front_back.outputs[0])

    abs_x = nodes.new("ShaderNodeMath")
    abs_x.operation = "ABSOLUTE"
    links.new(nrm.outputs["X"], abs_x.inputs[0])
    pow_x = nodes.new("ShaderNodeMath")
    pow_x.operation = "POWER"
    pow_x.inputs[1].default_value = 2.4
    links.new(abs_x.outputs[0], pow_x.inputs[0])

    abs_y = nodes.new("ShaderNodeMath")
    abs_y.operation = "ABSOLUTE"
    links.new(nrm.outputs["Y"], abs_y.inputs[0])
    pow_y = nodes.new("ShaderNodeMath")
    pow_y.operation = "POWER"
    pow_y.inputs[1].default_value = 2.4
    links.new(abs_y.outputs[0], pow_y.inputs[0])
    weight_sum = nodes.new("ShaderNodeMath")
    weight_sum.operation = "ADD"
    links.new(pow_x.outputs[0], weight_sum.inputs[0])
    links.new(pow_y.outputs[0], weight_sum.inputs[1])
    weight_sum.inputs[1].default_value = 0.0
    weight_eps = nodes.new("ShaderNodeMath")
    weight_eps.operation = "ADD"
    links.new(weight_sum.outputs[0], weight_eps.inputs[0])
    weight_eps.inputs[1].default_value = 1e-4
    side_factor = nodes.new("ShaderNodeMath")
    side_factor.operation = "DIVIDE"
    links.new(pow_x.outputs[0], side_factor.inputs[0])
    links.new(weight_eps.outputs[0], side_factor.inputs[1])

    side_blend = mix(fb, side_col, side_factor.outputs[0])

    abs_z = nodes.new("ShaderNodeMath")
    abs_z.operation = "ABSOLUTE"
    links.new(nrm.outputs["Z"], abs_z.inputs[0])
    pow_z = nodes.new("ShaderNodeMath")
    pow_z.operation = "POWER"
    pow_z.inputs[1].default_value = 2.0
    links.new(abs_z.outputs[0], pow_z.inputs[0])

    # horizontal faces (base tops, cap tops) get clean painted steel instead of
    # a stretched view column
    paint = nodes.new("ShaderNodeTexNoise")
    paint.inputs["Scale"].default_value = 9.0
    paint.inputs["Detail"].default_value = 8.0
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.30
    ramp.color_ramp.elements[0].color = (0.150, 0.205, 0.175, 1.0)
    ramp.color_ramp.elements[1].position = 0.75
    ramp.color_ramp.elements[1].color = (0.105, 0.055, 0.028, 1.0)
    links.new(paint.outputs["Fac"], ramp.inputs["Fac"])
    top_blend = mix(side_blend, ramp.outputs["Color"], pow_z.outputs[0])
    links.new(top_blend, shader.inputs["Base Color"])
    shader.inputs["Roughness"].default_value = 0.7
    shader.inputs["Metallic"].default_value = 0.6

    # adjustable projection strength for the rust/paint look
    return material


def build_materials():
    return {
        M_PROJ: projection_material(),
        M_STEEL: _grunge(M_STEEL, (0.050, 0.054, 0.048), 0.50, 0.78, 20.0, 0.55, (0.100, 0.046, 0.018)),
        M_BRASS: _grunge(M_BRASS, (0.245, 0.180, 0.078), 0.85, 0.44, 24.0, 0.45, (0.105, 0.070, 0.028)),
        M_COPPER: _grunge(M_COPPER, (0.190, 0.092, 0.048), 0.80, 0.48, 28.0, 0.45, (0.078, 0.042, 0.022)),
        M_RUBBER: solid_material(M_RUBBER, (0.022, 0.021, 0.019), 0.0, 0.88),
        M_DARK: solid_material(M_DARK, (0.030, 0.030, 0.028), 0.25, 0.62),
        M_DIAL: solid_material(M_DIAL, (0.78, 0.76, 0.66), 0.0, 0.45),
    }


def _grunge(name, base, metallic, roughness, scale, amount, rust):
    material, _, _, shader = new_material(name)
    grunge(material, shader, base, metallic, roughness, scale, amount, rust)
    material.diffuse_color = (*base, 1.0)
    return material


# --------------------------------------------------------------------------- #
# base
# --------------------------------------------------------------------------- #
def build_base(mats):
    proj, steel = mats[M_PROJ], mats[M_STEEL]
    # wide bottom lip, then the block, then the raised trapezoid pad the four
    # big bolts sit in (front view: pad covers the bottle feet)
    box("Base_Slab", (0, 0, 0.045), (BASE_W, BASE_D, 0.090), proj, bevel=0.010)
    box("Base_Block", (0, 0, 0.143), (1.00, 0.52, 0.106), proj, bevel=0.008)

    for sx in (-1, 1):
        for sy in (-1, 1):
            box("Base_Foot_%+d%+d" % (sx, sy), (sx * 0.44, sy * 0.225, 0.009), (0.16, 0.14, 0.018), steel, bevel=0.004)
        for sy in (-1, 1):
            bolt("Base_Bolt_%+d%+d" % (sx, sy), (sx * 0.462, sy * 0.212, 0.198), steel, radius=0.019, height=0.032)
        box("Base_Side_Plate_%+d" % sx, (sx * (BASE_W * 0.5 + 0.004), 0.0, 0.062), (0.010, 0.26, 0.075), proj, bevel=0.004)

    # raised front pad, a trapezoid standing proud of the base face
    verts = [
        (-0.31, -0.335, 0.150), (0.31, -0.335, 0.150), (0.245, -0.335, 0.288), (-0.245, -0.335, 0.288),
        (-0.31, -0.300, 0.150), (0.31, -0.300, 0.150), (0.245, -0.300, 0.288), (-0.245, -0.300, 0.288),
    ]
    faces = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    mesh = bpy.data.meshes.new("Base_Front_Pad")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    pad = bpy.data.objects.new("Base_Front_Pad", mesh)
    COL.objects.link(pad)
    pad.data.materials.append(proj)
    PARTS.append(pad)
    for x, z in ((-0.105, 0.180), (0.105, 0.180), (-0.105, 0.258), (0.105, 0.258)):
        bolt("Base_Pad_Bolt_%0.2f_%0.2f" % (x, z), (x, -0.345, z), steel, radius=0.019, height=0.032)

    # rear foot bracket (side view)
    box("Base_Rear_Foot", (0, 0.285, 0.108), (0.30, 0.09, 0.055), steel, bevel=0.006)


# --------------------------------------------------------------------------- #
# bottles
# --------------------------------------------------------------------------- #
def cylinder_profile(radius, height):
    return [(r * radius, CYL_Z0 + z * height) for (r, z) in CYL_PROFILE]


def build_cylinders(mats):
    proj, brass, dark = mats[M_PROJ], mats[M_BRASS], mats[M_DARK]
    specs = (
        ("FL", -0.305, FRONT_CYL[1], CYL_H_FRONT, CYL_R_FRONT, -1),
        ("FR", 0.305, FRONT_CYL[1], CYL_H_FRONT, CYL_R_FRONT, 1),
        ("BL", -BACK_CYL[0], BACK_CYL[1], CYL_H_BACK, CYL_R_BACK, 0),
        ("BR", BACK_CYL[0], BACK_CYL[1], CYL_H_BACK, CYL_R_BACK, 0),
    )
    for tag, x, y, height, radius, port in specs:
        lathe("Bottle_%s" % tag, x, y, cylinder_profile(radius, height), proj, segments=48)
        torus("Bottle_%s_Foot" % tag, (x, y, CYL_Z0 + 0.010), radius + 0.002, 0.006, proj, axis="Z", maj_seg=40, min_seg=8)
        torus("Bottle_%s_Seam" % tag, (x, y, CYL_Z0 + 0.24), radius + 0.003, 0.005, proj, axis="Z", maj_seg=40, min_seg=8)
        torus("Bottle_%s_Collar" % tag, (x, y, CYL_Z0 + 0.912 * height), 0.552 * radius, 0.008, steel_ring(mats), axis="Z", maj_seg=28, min_seg=8)
        if port:
            # dark oval valve port let into the front of the cap
            cap_z = CYL_Z0 + 0.952 * height
            cap_y = y - 0.520 * radius
            oval = cyl("Bottle_%s_Port" % tag, (x, cap_y, cap_z), 0.031, 0.020, dark, axis="Y", verts=20)
            oval.scale.z = 1.45
        # neck valve: brass body with a dark handwheel nut
        cyl("Bottle_%s_Valve" % tag, (x, y, CYL_Z0 + 0.990 * height), 0.020, 0.022, dark, verts=12)
        cyl("Bottle_%s_Valve_Nut" % tag, (x, y, CYL_Z0 + 0.976 * height), 0.034, 0.014, brass, verts=6, smooth=False)

    # small brass accumulator behind the top centre (back view)
    sphere("Bottle_Back_Ball", (0.055, 0.245, 1.775), 0.045, brass, segments=20, rings=10)
    cyl_between("Bottle_Back_Ball_Stem", (0.055, 0.240, 1.700), (0.055, 0.243, 1.750), 0.016, mats[M_COPPER], verts=10)


# --------------------------------------------------------------------------- #
# straps, plates, frame
# --------------------------------------------------------------------------- #
def steel_ring(mats):
    return mats[M_STEEL]


def build_straps(mats):
    proj, steel = mats[M_PROJ], mats[M_STEEL]
    for tag, z, height in (("Low", 0.62, 0.075), ("High", 1.22, 0.080)):
        box("Strap_%s_Front" % tag, (0, STRAP_FRONT_Y, z), (0.90, 0.022, height), steel, bevel=0.004)
        box("Strap_%s_Back" % tag, (0, STRAP_BACK_Y, z), (0.90, 0.022, height), steel, bevel=0.004)
        for sx in (-1, 1):
            box("Strap_%s_Side_%+d" % (tag, sx), (sx * STRAP_SIDE_X, 0.0, z), (0.022, 0.575, height), steel, bevel=0.004)
            for sy in (-1, 1):
                box("Strap_%s_Corner_%+d%+d" % (tag, sx, sy), (sx * STRAP_SIDE_X, sy * 0.265, z), (0.050, 0.050, height + 0.020), steel, bevel=0.005)
        for sx in (-1, 1):
            box("Strap_%s_Clamp_%+d" % (tag, sx), (sx * 0.482, 0.0, z), (0.028, 0.115, height + 0.050), steel, bevel=0.005)
            for sy in (-1, 1):
                bolt("Strap_%s_Clamp_Bolt_%+d%+d" % (tag, sx, sy), (sx * 0.497, sy * 0.033, z), steel, axis="X", radius=0.012, height=0.016)

    # quick-release latches riding on the front runs
    box("Strap_Latch_High_Block", (0.02, -0.322, 1.22), (0.14, 0.050, 0.100), steel, bevel=0.008)
    beam("Strap_Latch_High_Lever", (0.090, -0.332, 1.22), (0.335, -0.332, 1.22), 0.042, 0.048, steel, bevel=0.008, taper=0.60)
    bolt("Strap_Latch_High_Pin", (0.02, -0.348, 1.22), steel, radius=0.021, height=0.028)
    box("Strap_Latch_Low_Block", (-0.02, -0.322, 0.62), (0.14, 0.050, 0.095), steel, bevel=0.008)
    beam("Strap_Latch_Low_Lever", (-0.090, -0.332, 0.62), (-0.315, -0.332, 0.62), 0.042, 0.046, steel, bevel=0.008, taper=0.60)
    bolt("Strap_Latch_Low_Pin", (-0.02, -0.348, 0.62), steel, radius=0.019, height=0.028)

    # long side link plates between the straps (side view)
    for sx in (-1, 1):
        box("Link_Plate_%+d" % sx, (sx * 0.472, 0.0, 0.92), (0.020, 0.095, 0.545), steel, bevel=0.005)
        for z in (0.70, 1.14):
            bolt("Link_Plate_Bolt_%+d_%0.2f" % (sx, z), (sx * 0.484, 0.0, z), steel, axis="X", radius=0.013, height=0.018)

    # riveted plate on the front-left bottle and a vent box on the right one
    box("Front_Plate_L", (-0.305, -0.312, 1.02), (0.11, 0.020, 0.15), proj, bevel=0.004)
    for x, z in ((-0.34, 0.965), (-0.27, 0.965), (-0.34, 1.075), (-0.27, 1.075)):
        bolt("Front_Plate_Bolt_%0.2f_%0.2f" % (x, z), (x, -0.323, z), steel, radius=0.012, height=0.018)
    box("Front_Vent_R", (0.305, -0.316, 0.99), (0.085, 0.028, 0.15), steel, bevel=0.004)


def build_frame(mats):
    proj, steel = mats[M_PROJ], mats[M_STEEL]
    box("Frame_Flange_Front", (0, 0.274, 1.038), (0.15, 0.020, 1.696), proj, bevel=0.004)
    box("Frame_Flange_Back", (0, 0.314, 1.038), (0.15, 0.020, 1.696), proj, bevel=0.004)
    box("Frame_Web", (0, 0.294, 1.038), (0.030, 0.060, 1.696), proj, bevel=0.004)
    box("Frame_Cap", (0, 0.300, 1.872), (0.17, 0.100, 0.028), proj, bevel=0.006)
    box("Frame_Foot", (0, 0.300, 0.205), (0.22, 0.080, 0.045), steel, bevel=0.006)
    for x in (-0.07, 0.07):
        bolt("Frame_Foot_Bolt_%0.2f" % x, (x, 0.300, 0.229), steel, radius=0.016, height=0.024)

    # upper welded H bracket with two lugs
    for z in (1.03, 1.30):
        box("Frame_Cross_Up_%0.2f" % z, (0, 0.294, z), (0.66, 0.052, 0.048), proj, bevel=0.005)
    for sx in (-1, 1):
        box("Frame_End_Up_%+d" % sx, (sx * 0.29, 0.294, 1.165), (0.10, 0.052, 0.31), proj, bevel=0.005)
    box("Frame_Hub_Up", (0, 0.292, 1.165), (0.17, 0.060, 0.13), proj, bevel=0.006)

    # lower welded H bracket
    for z in (0.375, 0.655):
        box("Frame_Cross_Low_%0.2f" % z, (0, 0.294, z), (0.58, 0.052, 0.048), proj, bevel=0.005)
    for sx in (-1, 1):
        box("Frame_End_Low_%+d" % sx, (sx * 0.255, 0.294, 0.515), (0.09, 0.052, 0.31), proj, bevel=0.005)
    box("Frame_Hub_Low", (0, 0.292, 0.515), (0.15, 0.060, 0.12), proj, bevel=0.006)

    # four lifting lugs (rings), mounted on the back of the brackets
    for cx, cz in ((-0.29, 1.165), (0.29, 1.165), (-0.255, 0.515), (0.255, 0.515)):
        box("Lug_Plate_%0.2f_%0.2f" % (cx, cz), (cx, 0.326, cz), (0.085, 0.022, 0.115), steel, bevel=0.005)
        torus("Lug_%0.2f_%0.2f" % (cx, cz), (cx, 0.346, cz), 0.044, 0.011, steel, axis="Y", maj_seg=24, min_seg=8)

    # wall brackets on the outer edges (back view shows bolted flanges)
    for sx in (-1, 1):
        box("Wall_Bracket_%+d" % sx, (sx * 0.500, 0.314, 0.78), (0.022, 0.060, 1.00), proj, bevel=0.004)
        for z in (0.42, 0.78, 1.14):
            bolt("Wall_Bracket_Bolt_%+d_%0.2f" % (sx, z), (sx * 0.500, 0.340, z), steel, radius=0.013, height=0.018)

    box("Back_Lower_Plate", (0, 0.330, 0.30), (0.52, 0.020, 0.16), proj, bevel=0.004)


# --------------------------------------------------------------------------- #
# front valve cluster
# --------------------------------------------------------------------------- #
def build_valve(mats):
    proj, brass, copper, rubber, dark, dial = (
        mats[M_PROJ], mats[M_BRASS], mats[M_COPPER], mats[M_RUBBER], mats[M_DARK], mats[M_DIAL],
    )

    # bridge plate across the two front bottle shoulders + the valve back plate
    box("Valve_Bridge", (0, -0.314, 1.62), (0.56, 0.022, 0.058), proj, bevel=0.006)
    box("Valve_Plate", (0, -0.316, 1.575), (0.19, 0.020, 0.21), mats[M_STEEL], bevel=0.005)

    # valve body, flange and handwheel (O 0.35)
    cyl("Valve_Body", (0, -0.334, 1.565), 0.100, 0.050, mats[M_STEEL], axis="Y", verts=28)
    cyl("Valve_Flange", (0, -0.364, 1.565), 0.106, 0.014, mats[M_STEEL], axis="Y", verts=32)
    cyl("Valve_Stem", (0, -0.374, 1.565), 0.026, 0.018, brass, axis="Y", verts=16)
    # dark cover + brass trim ring so the wheel reads against the housing
    cyl("Valve_Cover", (0, -0.366, 1.565), 0.090, 0.010, dark, axis="Y", verts=32)
    torus("Valve_Cover_Ring", (0, -0.372, 1.565), 0.098, 0.008, brass, axis="Y", maj_seg=32, min_seg=8)
    torus("Wheel_Rim", (0.0, -0.382, 1.565), 0.174, 0.011, brass, axis="Y", maj_seg=40, min_seg=10)
    for index, angle in enumerate((90.0, 210.0, 330.0)):
        rad = math.radians(angle)
        cyl_between(
            "Wheel_Spoke_%d" % index,
            (0.0, -0.382, 1.565),
            (0.174 * math.cos(rad), -0.382, 1.565 + 0.174 * math.sin(rad)),
            0.010, brass, verts=12,
        )
    cyl("Wheel_Hub", (0, -0.384, 1.565), 0.032, 0.028, brass, axis="Y", verts=20)
    cyl("Wheel_Hub_Cap", (0, -0.398, 1.565), 0.020, 0.010, brass, axis="Y", verts=12)

    # pressure gauge 1 (upper left)
    gauge("Gauge_One", (-0.190, -0.305, 1.735), 0.066, brass, dial, dark)
    cyl_between("Gauge_One_Stem", (-0.190, -0.302, 1.672), (-0.190, -0.300, 1.610), 0.013, copper, verts=12)
    cyl("Gauge_One_Fitting", (-0.190, -0.298, 1.668), 0.023, 0.030, brass, verts=8)

    # regulator: upright cylinder on the right shoulder with a black knob,
    # matching the front view (grey body, two ports, pipe out of the top)
    cyl("Reg_Body", (0.268, -0.356, 1.545), 0.052, 0.215, mats[M_STEEL], verts=24)
    cyl("Reg_Cap", (0.268, -0.356, 1.658), 0.056, 0.024, brass, verts=24)
    cyl("Reg_Foot", (0.268, -0.356, 1.430), 0.044, 0.024, brass, verts=20)
    cyl("Reg_Collar", (0.268, -0.356, 1.596), 0.056, 0.020, brass, verts=24)
    cyl("Reg_Port_A", (0.268, -0.402, 1.566), 0.024, 0.024, brass, axis="Y", verts=16)
    cyl("Reg_Port_B", (0.268, -0.402, 1.500), 0.022, 0.020, brass, axis="Y", verts=16)
    cyl("Reg_Knob_Stem", (0.320, -0.356, 1.545), 0.016, 0.030, brass, axis="X", verts=12)
    cyl("Reg_Knob", (0.342, -0.356, 1.545), 0.034, 0.030, dark, axis="X", verts=20)
    cyl("Reg_Knob_Face", (0.359, -0.356, 1.545), 0.024, 0.008, brass, axis="X", verts=16)

    # copper runs
    tube("Pipe_Top_Loop", [
        (0.268, -0.356, 1.676), (0.290, -0.360, 1.752), (0.288, -0.356, 1.836),
        (0.190, -0.344, 1.864), (0.070, -0.344, 1.870), (-0.040, -0.340, 1.850),
        (-0.080, -0.334, 1.800), (-0.070, -0.326, 1.730), (-0.040, -0.318, 1.672),
    ], 0.0165, copper, per_segment=6)

    tube("Pipe_Centre_L", [
        (-0.055, -0.316, 1.640), (-0.065, -0.320, 1.400), (-0.075, -0.322, 1.180),
        (-0.078, -0.322, 0.720), (-0.075, -0.318, 0.480), (-0.030, -0.312, 0.395),
        (0.055, -0.304, 0.368), (0.105, -0.298, 0.330),
    ], 0.0155, copper, per_segment=6)
    tube("Pipe_Centre_R", [
        (0.050, -0.352, 1.560), (0.045, -0.358, 1.300), (0.040, -0.360, 1.050),
        (0.048, -0.358, 0.720), (0.060, -0.352, 0.470), (0.100, -0.344, 0.395),
        (0.150, -0.338, 0.360), (0.185, -0.332, 0.310),
    ], 0.0135, copper, per_segment=6)
    tube("Pipe_Left_Feed", [
        (-0.300, -0.318, 1.330), (-0.245, -0.316, 1.315), (-0.170, -0.312, 1.290),
        (-0.115, -0.308, 1.250), (-0.085, -0.306, 1.205),
    ], 0.0150, copper, per_segment=6)
    tube("Pipe_Gauge_Feed", [
        (0.310, -0.336, 1.470), (0.316, -0.340, 1.280), (0.316, -0.342, 1.140),
        (0.310, -0.338, 1.090), (0.285, -0.330, 1.075),
    ], 0.0135, copper, per_segment=6)
    tube("Pipe_Horizontal", [
        (-0.300, -0.318, 1.045), (-0.150, -0.320, 1.048), (0.000, -0.322, 1.050),
        (0.150, -0.322, 1.050), (0.265, -0.318, 1.048),
    ], 0.0145, copper, per_segment=6)

    # T fittings / clamps
    cyl("Pipe_T_Centre", (0.000, -0.322, 1.050), 0.027, 0.065, brass, axis="Y", verts=12)
    cyl("Pipe_T_Low", (0.060, -0.314, 0.385), 0.025, 0.055, brass, axis="Y", verts=12)
    for z in (1.205, 0.620):
        box("Pipe_Clamp_%0.3f" % z, (0.0, -0.322, z), (0.070, 0.030, 0.048), mats[M_STEEL], bevel=0.004)
    box("Pipe_Clamp_Mid", (-0.075, -0.320, 0.860), (0.048, 0.028, 0.058), mats[M_STEEL], bevel=0.004)

    # second gauge on a bolted plate (front view, right of centre)
    box("Plate_GaugeTwo", (0.278, -0.312, 1.055), (0.145, 0.024, 0.17), proj, bevel=0.005)
    gauge("Gauge_Two", (0.278, -0.340, 1.060), 0.060, brass, dial, dark)
    for x, z in ((0.225, 1.000), (0.331, 1.000), (0.225, 1.112), (0.331, 1.112)):
        bolt("Gauge_Two_Bolt_%0.2f_%0.2f" % (x, z), (x, -0.324, z), mats[M_STEEL], radius=0.011, height=0.016)

    # small side valve + knob
    cyl("Side_Valve_Body", (0.318, -0.332, 0.780), 0.032, 0.050, brass, axis="Y", verts=14)
    cyl("Side_Valve_Knob", (0.318, -0.362, 0.780), 0.028, 0.022, brass, axis="Y", verts=10)

    # bottom drain stub into the base
    cyl("Drain_Stub", (0.110, -0.300, 0.300), 0.026, 0.16, copper, verts=14)
    cyl("Drain_Flange", (0.110, -0.300, 0.228), 0.040, 0.022, brass, verts=12)

    # rubber hoses (front view: braided lines hanging through the middle)
    tube("Hose_Main", [
        (-0.090, -0.350, 1.505), (-0.155, -0.360, 1.330), (-0.165, -0.366, 1.150),
        (-0.120, -0.370, 0.970), (-0.030, -0.372, 0.830), (0.040, -0.364, 0.700),
        (0.070, -0.348, 0.570), (0.045, -0.332, 0.440),
    ], 0.0125, rubber, per_segment=6)
    tube("Hose_Thin", [
        (0.055, -0.356, 1.470), (0.110, -0.364, 1.290), (0.090, -0.370, 1.100),
        (0.055, -0.372, 0.930), (0.075, -0.366, 0.780), (0.130, -0.352, 0.640),
    ], 0.0085, rubber, per_segment=6)

def gauge(name, center, radius, brass, dial, dark):
    x, y, z = center
    cyl(name + "_Case", (x, y, z), radius, 0.06, brass, axis="Y", verts=28)
    cyl(name + "_Dial", (x, y - 0.032, z), radius * 0.84, 0.008, dial, axis="Y", verts=28)
    torus(name + "_Rim", (x, y - 0.032, z), radius * 0.90, 0.008, brass, axis="Y", maj_seg=28, min_seg=8)
    box(name + "_Needle", (x, y - 0.038, z + radius * 0.30), (0.006, 0.004, radius * 0.62), dark, bevel=0.0)
    box(name + "_Needle_Tail", (x, y - 0.038, z - radius * 0.12), (0.008, 0.004, radius * 0.26), dark, bevel=0.0)
    cyl(name + "_Pin", (x, y - 0.040, z), 0.009, 0.012, dark, axis="Y", verts=10)
    for index in range(12):
        angle = math.pi * 2.0 * index / 12.0
        tx = x + math.cos(angle) * radius * 0.70
        tz = z + math.sin(angle) * radius * 0.70
        tick = box("%s_Tick_%02d" % (name, index), (tx, y - 0.038, tz), (0.005, 0.003, 0.014), dark, bevel=0.0)
        tick.rotation_euler = (0.0, -angle, 0.0)



def report_clipping(objects):
    """List parts that cut into the bottle shells (catches valve/pipe embeddings)."""
    from mathutils.bvhtree import BVHTree
    deps = bpy.context.evaluated_depsgraph_get()

    def world_bvh(obj):
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        matrix = obj.matrix_world
        verts = [matrix @ v.co for v in mesh.vertices]
        polys = [tuple(p.vertices) for p in mesh.polygons]
        tree = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
        ev.to_mesh_clear()
        return tree

    bottles = [o for o in objects if o.name in ("Bottle_FL", "Bottle_FR", "Bottle_BL", "Bottle_BR")]
    if not bottles:
        return
    trees = {o.name: world_bvh(o) for o in bottles}
    hits = []
    for obj in objects:
        if obj in bottles or obj.name.startswith("Bottle_"):
            continue
        tree = world_bvh(obj)
        for bottle, bottle_tree in trees.items():
            count = len(tree.overlap(bottle_tree))
            if count:
                hits.append((obj.name, bottle, count))
    print("CLIP_REPORT %d pairs" % len(hits))
    for name, bottle, count in sorted(hits, key=lambda row: -row[2])[:20]:
        print("  CLIP %-30s %-12s %d" % (name, bottle, count))



def face_islands(bm):
    remaining = set(bm.faces)
    islands = []
    while remaining:
        start = remaining.pop()
        stack = [start]
        island = [start]
        while stack:
            face = stack.pop()
            for edge in face.edges:
                for other in edge.link_faces:
                    if other in remaining:
                        remaining.remove(other)
                        stack.append(other)
                        island.append(other)
        islands.append(island)
    return islands


def island_volume(faces):
    """Signed volume of a closed island (positive = normals point outward)."""
    total = 0.0
    for face in faces:
        verts = [v.co for v in face.verts]
        for index in range(1, len(verts) - 1):
            a, b, c = verts[0], verts[index], verts[index + 1]
            total += a.dot(b.cross(c))
    return total / 6.0


def fix_normals_by_volume(obj):
    """Recalculate normals, then flip any closed island whose volume is negative.

    recalc_face_normals can leave a whole island inside-out when parts overlap;
    the signed-volume test catches exactly that case and flips it back.
    """
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])

    closed = 0
    flip = 0
    for island in face_islands(bm):
        if any(len(edge.link_faces) != 2 for face in island for edge in face.edges):
            continue                      # open shell: leave the recalc result
        closed += 1
        if island_volume(island) < 0.0:
            bmesh.ops.reverse_faces(bm, faces=island)
            flip += 1
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    print("NORMALS %-26s closed_islands=%d flipped=%d" % (obj.name, closed, flip))



def purge_previous_data():
    """Drop datablocks this script generated on earlier runs (0-user only)."""
    prefixes = ("GasCylinderArray", "GCA_")
    removed = 0
    for collection in (bpy.data.materials, bpy.data.images, bpy.data.meshes, bpy.data.curves):
        for block in list(collection):
            if block.users == 0 and block.name.startswith(prefixes):
                collection.remove(block)
                removed += 1
    print("PURGED %d orphan datablocks" % removed)


# --------------------------------------------------------------------------- #
# finishing
# --------------------------------------------------------------------------- #
def apply_modifiers(objects):
    for obj in objects:
        if obj.type != "MESH" or not obj.modifiers:
            continue
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        for modifier in list(obj.modifiers):
            try:
                bpy.ops.object.modifier_apply(modifier=modifier.name)
            except RuntimeError:
                obj.modifiers.remove(modifier)


def join(objects, name):
    objects = [obj for obj in objects if obj.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    joined = bpy.context.active_object
    joined.name = name
    joined.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return joined


def recalc_normals(obj):
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()


def shade_smooth_by_angle(obj, degrees=34.0):
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(degrees))


def smart_uv(obj, margin=0.003):
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(62.0), island_margin=margin, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")


def emission_wrap(material):
    node_tree = material.node_tree
    output = next(node for node in node_tree.nodes if node.type == "OUTPUT_MATERIAL")
    surface = output.inputs["Surface"]
    if not surface.links:
        return None
    original = surface.links[0]
    shader = original.from_node
    if shader.type != "BSDF_PRINCIPLED":
        return None
    base = shader.inputs["Base Color"]
    emission = node_tree.nodes.new("ShaderNodeEmission")
    emission.inputs["Strength"].default_value = 1.0
    if base.is_linked:
        node_tree.links.new(base.links[0].from_socket, emission.inputs["Color"])
    else:
        emission.inputs["Color"].default_value = base.default_value
    bsdf_socket = shader.outputs["BSDF"]
    node_tree.links.new(emission.outputs["Emission"], surface)
    return bsdf_socket, output, emission


def bake_object(obj, size, path):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 1
    scene.cycles.use_denoising = False
    scene.cycles.device = "CPU"
    scene.render.bake.margin = 8
    scene.render.bake.use_clear = True
    scene.render.bake.use_selected_to_active = False

    image = bpy.data.images.new(os.path.basename(path).replace(".png", ""), size, size, alpha=False)
    image.colorspace_settings.name = "sRGB"

    wrapped = []
    for slot in obj.material_slots:
        material = slot.material
        if material is None:
            continue
        nodes = material.node_tree.nodes
        target = nodes.new("ShaderNodeTexImage")
        target.image = image
        for node in nodes:
            node.select = False
        target.select = True
        nodes.active = target
        wrapped.append((material, target))

    restores = []
    for material in {slot.material for slot in obj.material_slots if slot.material}:
        restore = emission_wrap(material)
        if restore is not None:
            restores.append((material, restore))

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.bake(type="EMIT", margin=8, use_clear=True)

    for material, (socket, output, emission) in restores:
        material.node_tree.links.new(socket, output.inputs["Surface"])
        material.node_tree.nodes.remove(emission)
    for material, target in wrapped:
        material.node_tree.nodes.remove(target)

    os.makedirs(os.path.dirname(path), exist_ok=True)
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    print("BAKE %s %dx%d %s" % (obj.name, size, size, path))
    return path


def baked_material(name, path):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    image = bpy.data.images.load(path, check_existing=True)
    image.colorspace_settings.name = "sRGB"
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    links.new(tex.outputs["Color"], shader.inputs["Base Color"])
    shader.inputs["Metallic"].default_value = 0.6
    shader.inputs["Roughness"].default_value = 0.7
    material.diffuse_color = (0.45, 0.52, 0.45, 1.0)
    return material


def main():
    global COL, PARTS
    purge_previous_data()
    COL = reset_collection()
    PARTS = []

    for obj in bpy.data.objects:
        if obj.name == "Cube":
            obj.hide_set(True)
            obj.hide_render = True

    mats = build_materials()

    build_base(mats)
    build_cylinders(mats)
    build_straps(mats)
    build_frame(mats)
    build_valve(mats)

    meshes = [obj for obj in COL.objects if obj.type == "MESH"]
    apply_modifiers(meshes)
    if CHECK:
        report_clipping(meshes)

    valve_prefixes = {"Valve", "Wheel", "Gauge", "Reg", "Pipe", "Drain", "Hose"}
    valve_parts = [obj for obj in meshes if obj.name.split("_")[0] in valve_prefixes]
    body_parts = [obj for obj in meshes if obj not in valve_parts]

    body = join(body_parts, "GasCylinderArray_Body")
    valve = join(valve_parts, "GasCylinderArray_Valve")
    for obj in (body, valve):
        fix_normals_by_volume(obj)
        shade_smooth_by_angle(obj, 34.0)

    corners = []
    for obj in (body, valve):
        corners.extend(obj.matrix_world @ Vector(corner) for corner in obj.bound_box)
    low = Vector((min(c.x for c in corners), min(c.y for c in corners), min(c.z for c in corners)))
    high = Vector((max(c.x for c in corners), max(c.y for c in corners), max(c.z for c in corners)))
    tris = 0
    for obj in (body, valve):
        obj.data.calc_loop_triangles()
        tris += len(obj.data.loop_triangles)
    print("MODEL_BOUNDS min=%s max=%s size=%s" % (
        tuple(round(v, 3) for v in low),
        tuple(round(v, 3) for v in high),
        tuple(round(v, 3) for v in (high - low)),
    ))
    print("MODEL_TRIS %d" % tris)

    if BAKE:
        images = {}
        for obj, size, name in ((body, BAKE_BODY, "GasCylinderArray_Body.png"), (valve, BAKE_VALVE, "GasCylinderArray_Valve.png")):
            smart_uv(obj)
            path = os.path.join(TEX, name)
            bake_object(obj, size, path)
            images[obj.name] = path
        for obj, name in ((body, "GasCylinderArray_Body"), (valve, "GasCylinderArray_Valve")):
            material = baked_material(name, images[obj.name])
            obj.data.materials.clear()
            obj.data.materials.append(material)

    root = bpy.data.objects.new("GasCylinderArray", None)
    root.empty_display_size = 0.4
    COL.objects.link(root)
    for obj in (body, valve):
        obj.parent = root
        obj.matrix_parent_inverse = Matrix.Identity(4)

    os.makedirs(os.path.dirname(FBX), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in (root, body, valve):
        obj.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.export_scene.fbx(
        filepath=FBX,
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        apply_scale_options="FBX_SCALE_ALL",
        global_scale=1.0,
        axis_forward="-Z",
        axis_up="Y",
        bake_anim=False,
        add_leaf_bones=False,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        path_mode="RELATIVE",
        embed_textures=False,
        use_custom_props=False,
    )
    print("FBX_EXPORT %s bytes=%d" % (FBX, os.path.getsize(FBX)))

    os.makedirs(os.path.dirname(BLEND), exist_ok=True)
    try:
        bpy.ops.wm.save_as_mainfile(filepath=BLEND)
        print("BLEND_SAVED %s" % BLEND)
    except RuntimeError as error:
        print("BLEND_SAVE_FAILED %s" % error)


if __name__ == "__main__":
    main()
