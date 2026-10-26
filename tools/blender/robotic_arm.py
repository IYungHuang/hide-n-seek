"""Build the RoboticArm prop (factory manipulator on a cabinet) and export it to FBX.

Rebuilt from the 2026-10-25 turnaround (front 12.30.42, side 12.31.02, back
12.31.08; all three share one scale, about 1200 px per 2.2 m).

Kinematics
----------
The arm is a planar chain that lies in one vertical plane through the turntable
axis C. The plane's azimuth BETA points from C toward the gripper:

    turntable (yaw about Z at C)
      -> shoulder S      column rotates
         -> top joint T  upper arm rotates
            -> elbow E   forearm rotates
               -> wrist W   gripper rotates

Every pivot pin runs along the plane normal (local Y of the plane frame), so each
link lifts in the plane. Each pivot is an empty; links and hubs are parented to
it so the chain can be posed (see `pose()`). The exported FBX is the rest pose.

Front view gives X, side view gives Y, height comes from both. Where the views
disagree on depth, the plane is a compromise (see `PLANE` notes below).

Run inside Blender (the MCP session or headless):

    blender -b --factory-startup -P tools/blender/robotic_arm.py

Textures come from tools/blender/robotic_arm_textures.py and must exist first.

Outputs
-------
<repo>/Assets/Art/Props/RoboticArm.fbx
~/Downloads/3d準備/robot-arm/RoboticArm.blend   (working file, outside Assets/)
"""

import math
import os

import bpy
from mathutils import Matrix, Vector

PROJECT = "/Users/appgongyong/hide-n-seek"
TEX = os.path.join(PROJECT, "Assets", "Art", "Props", "Textures")
FBX = os.path.join(PROJECT, "Assets", "Art", "Props", "RoboticArm.fbx")
BLEND = os.path.expanduser("~/Downloads/3d準備/robot-arm/RoboticArm.blend")

COLLECTION = "RoboticArm"
KEEP_JOINTS = False   # set True in a test run to keep the chain posable (no export)
M_METAL = "RA_Metal"
M_DARK = "RA_Dark"
M_STEEL = "RA_Steel"
M_RUBBER = "RA_Rubber"
M_GLASS = "RA_ScreenGlass"
M_HAZARD = "RA_Hazard"

# --------------------------------------------------------------------------- #
# Layout (metres, world frame: front = -Y, Z up, X right)
# --------------------------------------------------------------------------- #
C = Vector((0.15, 0.10, 0.0))            # turntable axis (front view: disc centre X 0.15)
BETA = math.radians(-127.0)              # plane azimuth: local X = toward gripper
D = Vector((math.cos(BETA), math.sin(BETA), 0.0))     # local X (plane direction)
N = Vector((-math.sin(BETA), math.cos(BETA), 0.0))    # local Y (pin axis)


def plane(r, z):
    """World point at plane offset r (along D from C) and height z."""
    return C + D * r + Vector((0.0, 0.0, z))


# Joint positions in the plane (r, z). Lengths: column ~0.80, upper arm ~1.05,
# forearm ~0.34. The side view puts the top joint behind the axis and the elbow
# out front, which is why r goes negative and then positive.
S = plane(0.06, 1.11)                    # shoulder (column base)
T = plane(-0.38, 1.84)                   # top joint (column top / upper-arm root)
E = plane(0.83, 1.86)                    # elbow
W = plane(1.11, 1.66)                    # wrist (front X -0.52, side Y -0.79)

# Controller box on the column's back. X from the front view (right edge at 0.53),
# Y from the side view (0.33 deep, rear at ~0.66). The back view draws it centred
# behind the column; by the X-from-front rule that view does not move it.
BOX = Vector((0.40, 0.49, 1.37))
BOX_SIZE = (0.26, 0.33, 0.50)

CAB_TOP = 0.89
PLATE_X = (-0.39, 0.62)
PLATE_Y = (-0.48, 0.60)


# --------------------------------------------------------------------------- #
# scene helpers
# --------------------------------------------------------------------------- #
COL = None


def reset_collection():
    collection = bpy.data.collections.get(COLLECTION)
    if collection is not None:
        for obj in list(collection.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        return collection
    collection = bpy.data.collections.new(COLLECTION)
    bpy.context.scene.collection.children.link(collection)
    return collection


def _adopt(obj, name, mat, bevel):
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
    return obj


def box(name, center, size, mat, bevel=0.012):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=center)
    obj = bpy.context.active_object
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return _adopt(obj, name, mat, bevel)


def cyl(name, center, radius, depth, mat, axis="Z", verts=28, bevel=0.004):
    rotation = {"Z": (0.0, 0.0, 0.0), "Y": (math.radians(90), 0.0, 0.0), "X": (0.0, math.radians(90), 0.0)}[axis]
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=center)
    obj = bpy.context.active_object
    obj.rotation_euler = Euler_(rotation)
    return _adopt(obj, name, mat, bevel)


def Euler_(values):
    from mathutils import Euler

    return Euler(values)


def cyl_between(name, a, b, radius, mat, verts=20, bevel=0.0):
    a = Vector(a)
    b = Vector(b)
    direction = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=direction.length, location=(a + b) * 0.5)
    obj = bpy.context.active_object
    obj.rotation_euler = direction.to_track_quat("Z", "Y").to_euler()
    return _adopt(obj, name, mat, bevel)


def sphere(name, center, radius, mat, segments=24, rings=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=radius, location=center)
    return _adopt(bpy.context.active_object, name, mat, 0.0)


def beam(name, start, end, width, height, mat, bevel=0.012, taper=1.0):
    """A box stretched between two points; local X runs start -> end, local Y is width."""
    start = Vector(start)
    end = Vector(end)
    direction = end - start
    length = direction.length
    rotation = direction.to_track_quat("X", "Z").to_euler()
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(start + end) * 0.5)
    obj = bpy.context.active_object
    obj.scale = (length, width, height)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.rotation_euler = rotation
    if taper != 1.0:
        for vert in obj.data.vertices:
            if vert.co.x > 0.0:
                vert.co.y *= taper
                vert.co.z *= taper
    return _adopt(obj, name, mat, bevel)


def panel(name, center, right, up, width, height, mat, u_repeat=1.0):
    """A UV-mapped quad; the normal is right x up. u_repeat tiles the texture along `right`."""
    right = Vector(right).normalized() * (width * 0.5)
    up = Vector(up).normalized() * (height * 0.5)
    centre = Vector(center)
    corners = [centre - right - up, centre + right - up, centre + right + up, centre - right + up]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(c) for c in corners], [], [(0, 1, 2, 3)])
    mesh.update()
    uv_layer = mesh.uv_layers.new(name="UVMap")
    for index, uv in enumerate([(0.0, 0.0), (u_repeat, 0.0), (u_repeat, 1.0), (0.0, 1.0)]):
        uv_layer.data[index].uv = uv
    obj = bpy.data.objects.new(name, mesh)
    COL.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def hazard_strip(name, center, right, up, width, height, mats):
    """Hazard stripe panel; the texture is 4:1, so tile it to keep stripes square-ish."""
    return panel(name, center, right, up, width, height, mats[M_HAZARD], u_repeat=max(1.0, (width / height) / 4.0))


def tube(name, points, radius, mat, resolution=8):
    """Rubber cable through the given points (Catmull-Rom smoothed)."""
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.bevel_resolution = 3
    curve.resolution_u = 6
    spline = curve.splines.new("POLY")
    sampled = catmull_rom([Vector(p) for p in points], resolution)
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
    return bpy.context.active_object


def catmull_rom(points, per_segment=8):
    if len(points) < 2:
        return points
    padded = [points[0]] + list(points) + [points[-1]]
    out = []
    for index in range(len(padded) - 3):
        p0, p1, p2, p3 = padded[index : index + 4]
        for step in range(per_segment):
            t = step / float(per_segment)
            t2 = t * t
            t3 = t2 * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(points[-1])
    return out


# --------------------------------------------------------------------------- #
# joints (empties) and attaching parts to them
# --------------------------------------------------------------------------- #
JOINTS = {}     # name -> (empty, rest_world_matrix)


def rest_matrix(position):
    return Matrix.Translation(position) @ Matrix.Rotation(BETA, 4, "Z")


def make_root():
    root = bpy.data.objects.new("RA_Turntable", None)
    root.empty_display_size = 0.2
    root.location = C
    root.rotation_euler = (0.0, 0.0, BETA)
    COL.objects.link(root)
    JOINTS["turntable"] = (root, rest_matrix(C))
    return root


def make_joint(name, parent_name, position):
    parent, parent_rest = JOINTS[parent_name]
    rest = rest_matrix(position)
    empty = bpy.data.objects.new("RA_" + name, None)
    empty.empty_display_size = 0.05
    COL.objects.link(empty)
    empty.parent = parent
    empty.matrix_parent_inverse = Matrix.Identity(4)
    empty.matrix_basis = parent_rest.inverted() @ rest
    JOINTS[name] = (empty, rest)
    return empty


def attach(obj, joint_name):
    """Parent a finished part to a joint, keeping it where it was at rest."""
    empty, rest = JOINTS[joint_name]
    bpy.context.view_layer.update()
    world = obj.matrix_world.copy()
    obj.parent = empty
    obj.matrix_parent_inverse = Matrix.Identity(4)
    obj.matrix_basis = rest.inverted() @ world
    return obj


# Turntable yaw windows (degrees from rest) where a claw would hit the cabinet.
# Regenerate with claw_sweep() after any geometry change; the arm must not stop inside these.
BLOCKED_YAW_DEG = []   # claw_sweep() found no blocked yaw after the side-view fit


def pose(angles):
    """Set joint angles (radians): yaw about Z, then shoulder/top/elbow/wrist pitch about the pin axis."""
    yaw_deg = math.degrees(angles.get("yaw", 0.0))
    for low, high in BLOCKED_YAW_DEG:
        if low <= yaw_deg <= high:
            raise ValueError("yaw %.1f deg hits the cabinet (blocked %s)" % (yaw_deg, (low, high)))
    root = JOINTS["turntable"][0]
    root.rotation_euler = (0.0, 0.0, BETA + angles.get("yaw", 0.0))
    for name, key in (("shoulder", "S"), ("top", "T"), ("elbow", "E"), ("wrist", "W")):
        empty = JOINTS[name][0]
        empty.rotation_euler = (0.0, angles.get(key, 0.0), 0.0)
    bpy.context.view_layer.update()


# --------------------------------------------------------------------------- #
# materials
# --------------------------------------------------------------------------- #
def image_material(name, filename, roughness=0.6, metallic=0.3):
    material = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    material.use_nodes = True
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = bpy.data.images.load(os.path.join(TEX, filename), check_existing=False)
    texture.image.colorspace_settings.name = "sRGB"
    links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    links.new(shader.outputs["BSDF"], output.inputs["Surface"])
    material.diffuse_color = (0.38, 0.44, 0.40, 1.0)
    return material


def solid_material(name, colour, metallic, roughness):
    material = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    material.use_nodes = True
    shader = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (colour[0], colour[1], colour[2], 1.0)
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = roughness
    material.diffuse_color = (colour[0], colour[1], colour[2], 1.0)
    return material


# --------------------------------------------------------------------------- #
# static cabinet (world rest, never moves)
# --------------------------------------------------------------------------- #
def build_cabinet(mats):
    plate_cx = (PLATE_X[0] + PLATE_X[1]) * 0.5
    plate_cy = (PLATE_Y[0] + PLATE_Y[1]) * 0.5
    box("Base_Plate", (plate_cx, plate_cy, 0.025), (PLATE_X[1] - PLATE_X[0], PLATE_Y[1] - PLATE_Y[0], 0.05), mats[M_STEEL], bevel=0.01)

    # Main cabinet: 0.64 wide, 0.85 deep, 0.80 tall on the plate.
    box("Cabinet", (0.0, 0.045, 0.445), (0.64, 0.95, 0.89), mats[M_METAL], bevel=0.02)
    # Keypad shelf: the only part proud of the front (side view: Y -0.58 at Z 0.30-0.55).
    # A box with its top face tilted back toward the operator.
    shelf = box("Keypad_Shelf", (0.0, -0.505, 0.425), (0.60, 0.15, 0.25), mats[M_METAL], bevel=0.015)
    for vert in shelf.data.vertices:
        if vert.co.z > 0.0 and vert.co.y < 0.0:
            vert.co.z -= 0.06          # front-top edge drops: sloped keypad face
    # Right-hand block with the ribbed side panel.
    box("Right_Block", (0.44, 0.05, 0.425), (0.32, 0.70, 0.75), mats[M_METAL], bevel=0.02)

    # Monitor (recessed in the front face, side view: Y -0.46 at Z 0.55-0.80), the
    # keypad on the sloped shelf, two knobs right of the monitor, the lower panel flush.
    box("Monitor_Bezel", (0.025, -0.445, 0.705), (0.37, 0.04, 0.27), mats[M_DARK], bevel=0.02)
    panel("Monitor_Glass", (0.025, -0.467, 0.705), (1, 0, 0), (0, 0, 1), 0.30, 0.22, mats[M_GLASS])
    box("Keypad", (-0.03, -0.53, 0.50), (0.30, 0.10, 0.03), mats[M_DARK], bevel=0.006)
    cyl("Knob", (0.20, -0.56, 0.47), 0.035, 0.04, mats[M_STEEL], axis="Y", verts=20, bevel=0.004)
    for index, z in enumerate((0.76, 0.66)):
        cyl("Knob_Upper_%d" % index, (0.265, -0.445, z), 0.03, 0.04, mats[M_DARK], axis="Y", verts=20, bevel=0.004)
    box("Lower_Panel", (0.02, -0.435, 0.15), (0.39, 0.02, 0.15), mats[M_STEEL], bevel=0.008)

    # Back of the cabinet: three cable gland plates and a vent.
    for index, x in enumerate((0.12, 0.0, -0.15)):
        box("Gland_Plate_%d" % index, (x, 0.53, 0.66), (0.10, 0.02, 0.10), mats[M_STEEL], bevel=0.004)
    box("Back_Vent", (-0.10, 0.53, 0.20), (0.30, 0.02, 0.10), mats[M_DARK], bevel=0.004)

    # Hazard stripes along the cabinet's top edge (side and back references).
    hazard_strip("Hazard_Side", (0.323, 0.045, 0.845), (0, 1, 0), (0, 0, 1), 0.80, 0.06, mats)
    hazard_strip("Hazard_Back", (0.0, 0.523, 0.845), (-1, 0, 0), (0, 0, 1), 0.55, 0.06, mats)


def build_turntable(mats):
    """Rotating disc on top of the cabinet: this is the part that yaws with the arm."""
    cyl("Turntable_Disc", (C.x, C.y, 0.93), 0.25, 0.08, mats[M_STEEL], verts=44, bevel=0.012)
    cyl("Turntable_Ring", (C.x, C.y, 0.975), 0.20, 0.02, mats[M_DARK], verts=40, bevel=0.0)
    for index in range(6):
        angle = math.radians(30 + index * 60)
        cyl("Turntable_Bolt_%d" % index, (C.x + math.cos(angle) * 0.23, C.y + math.sin(angle) * 0.23, 0.97), 0.014, 0.02, mats[M_DARK], verts=10, bevel=0.0)
        attach(bpy.context.active_object, "turntable")
    attach(bpy.data.objects["Turntable_Disc"], "turntable")
    attach(bpy.data.objects["Turntable_Ring"], "turntable")


# --------------------------------------------------------------------------- #
# arm (each part attaches to the joint it moves with)
# --------------------------------------------------------------------------- #
def build_arm(mats):
    # Make the joints (empties), root -> shoulder -> top -> elbow -> wrist.
    make_joint("shoulder", "turntable", S)
    make_joint("top", "shoulder", T)
    make_joint("elbow", "top", E)
    make_joint("wrist", "elbow", W)

    # Shoulder: column link, its hub and pin, and the controller box on the back.
    attach(beam("Arm_Column", S, T, 0.20, 0.24, mats[M_METAL], bevel=0.02), "shoulder")
    attach(cyl_between("Arm_Shoulder_Hub", S - N * 0.13, S + N * 0.13, 0.12, mats[M_METAL], verts=36, bevel=0.012), "shoulder")
    attach(cyl_between("Arm_Shoulder_Pin", S - N * 0.18, S + N * 0.18, 0.035, mats[M_STEEL], verts=16), "shoulder")
    # Hazard stripe on the column's +N face (side reference: on the lower arm).
    along_column = (T - S).normalized()
    attach(hazard_strip("Arm_Column_Hazard", S.lerp(T, 0.55) + N * 0.103, along_column, N.cross(along_column), 0.26, 0.10, mats), "shoulder")
    # Controller box, square to the arm plane, with two cable glands on its underside.
    attach(box("Arm_Control_Box", BOX, BOX_SIZE, mats[M_METAL], bevel=0.02), "shoulder")
    for index, lateral in enumerate((-0.08, 0.08)):
        gland = BOX + N * lateral + Vector((0.0, 0.0, -BOX_SIZE[2] * 0.5 - 0.02))
        attach(cyl("Arm_Control_Gland_%d" % index, gland, 0.03, 0.05, mats[M_STEEL], verts=14), "shoulder")

    # Top joint -> elbow: upper arm. Hydraulic ram on short brackets above it:
    # a thick cylinder over the first half, a thinner rod over the second.
    attach(beam("Arm_Upper", T, E, 0.18, 0.22, mats[M_METAL], bevel=0.02, taper=0.92), "top")
    attach(cyl_between("Arm_Top_Hub", T - N * 0.12, T + N * 0.12, 0.10, mats[M_METAL], verts=32, bevel=0.012), "top")
    attach(cyl_between("Arm_Top_Pin", T - N * 0.16, T + N * 0.16, 0.035, mats[M_STEEL], verts=16), "top")
    up = Vector((0.0, 0.0, 0.17))

    def along(t):
        return T.lerp(E, t) + up

    attach(cyl_between("Arm_Ram_Cylinder", along(0.12), along(0.55), 0.045, mats[M_METAL], verts=20, bevel=0.0), "top")
    attach(cyl_between("Arm_Ram_Rod", along(0.55), along(0.86), 0.022, mats[M_STEEL], verts=16), "top")
    for index, t in enumerate((0.12, 0.86)):
        foot = T.lerp(E, t) + Vector((0.0, 0.0, 0.10))
        attach(box("Arm_Ram_Bracket_%d" % index, foot + Vector((0.0, 0.0, 0.035)), (0.06, 0.06, 0.09), mats[M_STEEL], bevel=0.005), "top")

    # Elbow -> wrist: forearm and its hub.
    attach(beam("Arm_Forearm", E, W, 0.16, 0.18, mats[M_METAL], bevel=0.02, taper=0.9), "elbow")
    attach(cyl_between("Arm_Elbow_Hub", E - N * 0.12, E + N * 0.12, 0.10, mats[M_METAL], verts=32, bevel=0.012), "elbow")
    attach(cyl_between("Arm_Elbow_Pin", E - N * 0.16, E + N * 0.16, 0.035, mats[M_STEEL], verts=16), "elbow")

    # Wrist, as both references draw it: a ball housing on the pitch pin, a neck
    # that starts inside the ball, a ring collar, then a base plate the claws hang
    # from on their own pins. Everything is one solid stack: no air gaps.
    attach(sphere("Arm_Wrist_Ball", W, 0.11, mats[M_METAL], segments=28, rings=14), "wrist")
    attach(cyl_between("Arm_Wrist_Pin", W - N * 0.14, W + N * 0.14, 0.045, mats[M_STEEL], verts=20), "wrist")
    neck_bottom = W.z - 0.20
    attach(cyl("Arm_Wrist_Neck", (W.x, W.y, (W.z + neck_bottom) * 0.5), 0.06, W.z - neck_bottom, mats[M_STEEL], verts=24, bevel=0.0), "wrist")
    attach(cyl("Arm_Wrist_Collar", (W.x, W.y, neck_bottom - 0.005), 0.10, 0.05, mats[M_STEEL], verts=32, bevel=0.006), "wrist")
    attach(cyl("Arm_Wrist_Collar_Teeth", (W.x, W.y, neck_bottom - 0.035), 0.105, 0.015, mats[M_DARK], verts=40, bevel=0.0), "wrist")
    plate_z = neck_bottom - 0.065
    # Base plate ~0.30 x 0.26 (front view 0.31 wide, side view 0.27 deep).
    attach(box("Arm_Grip_Plate", (W.x, W.y, plate_z), (0.30, 0.26, 0.04), mats[M_METAL], bevel=0.01), "wrist")
    build_claws(mats, W.xy, plate_z - 0.035)


def ribbon(name, points, width, thickness, mat):
    """One continuous flat plate swept along a polyline: `width` across (world Y),
    `thickness` in the plane of the path. Mitred at the bends, so no joint gaps."""
    import bmesh

    pts = [Vector(p) for p in points]
    count = len(pts)
    y_axis = Vector((0.0, 1.0, 0.0))
    normals = []
    for index in range(count):
        if index == 0:
            tangent = pts[1] - pts[0]
        elif index == count - 1:
            tangent = pts[-1] - pts[-2]
        else:
            tangent = pts[index + 1] - pts[index - 1]
        tangent.normalize()
        normals.append(y_axis.cross(tangent).normalized())
    verts = []
    for point, normal in zip(pts, normals):
        half_w = y_axis * (width * 0.5)
        half_t = normal * (thickness * 0.5)
        verts += [point + half_w + half_t, point + half_w - half_t, point - half_w - half_t, point - half_w + half_t]
    faces = []
    for index in range(count - 1):
        a = index * 4
        b = (index + 1) * 4
        for k in range(4):
            k2 = (k + 1) % 4
            faces.append((a + k, a + k2, b + k2, b + k))
    last = (count - 1) * 4
    faces.append((0, 1, 2, 3))
    faces.append((last + 3, last + 2, last + 1, last))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    COL.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def build_claws(mats, centre_xy, pin_z):
    """Gripper: two flat claws in the world XZ plane. Each hangs from its own pin
    (along Y) at an end of the base plate, splays out, then hooks back in at the tip.
    The centre blade stays removed at the user's request."""
    cx, cy = centre_xy.x, centre_xy.y

    def pt(x_off, z):
        return (cx + x_off, cy, z)

    # Front view: claws span ~0.68 m tip-to-tip at their widest.
    profile = ((0.14, pin_z), (0.26, pin_z - 0.10), (0.33, pin_z - 0.24), (0.31, pin_z - 0.34), (0.22, pin_z - 0.39))
    for sign, tag in ((1.0, "R"), (-1.0, "L")):
        points = [pt(sign * x, z) for (x, z) in profile]
        attach(ribbon("Arm_Claw_%s" % tag, points, 0.10, 0.05, mats[M_METAL]), "wrist")
        pin = Vector(pt(sign * 0.14, pin_z))
        attach(cyl_between("Arm_Claw_%s_Pin" % tag, pin - Vector((0.0, 0.08, 0.0)), pin + Vector((0.0, 0.08, 0.0)), 0.025, mats[M_STEEL], verts=14), "wrist")


# --------------------------------------------------------------------------- #
# cables (rest pose only; cable slack at the turntable is not modelled yet)
# --------------------------------------------------------------------------- #
def build_cables(mats):
    up = Vector((0.0, 0.0, 1.0))
    box_bottom_z = BOX.z - BOX_SIZE[2] * 0.5 - 0.045       # just below the box glands

    # Controller box glands -> cabinet back gland plates (rest only: the box rides the
    # turntable, the plates do not, so a real build needs slack here).
    for index, (lateral, plate_x) in enumerate(((-0.08, 0.12), (0.0, 0.0), (0.08, -0.15))):
        start = BOX + N * lateral
        start.z = box_bottom_z
        tube(
            "Cable_Box_Down_%d" % index,
            [start, start + Vector((0.0, 0.08, -0.10)), (plate_x, 0.62, 0.86), (plate_x, 0.57, 0.72), (plate_x, 0.55, 0.66)],
            0.018,
            mats[M_RUBBER],
        )

    # Side-reference U-loop: from a box gland down and back to the shoulder hub.
    # Both ends ride the shoulder, so it moves with the arm.
    loop_start = BOX - N * 0.08
    loop_start.z = box_bottom_z
    hub_end = S - N * 0.15
    attach(
        tube("Cable_Column_U", [loop_start, loop_start + up * -0.12 + D * 0.05, hub_end + up * -0.12 - D * 0.12, hub_end], 0.016, mats[M_RUBBER]),
        "shoulder",
    )

    # Arm bundle (front + side references): out of the box top, arching over the top
    # hub, along the top of the upper arm beside the ram, over the elbow hub and
    # down into the top of the wrist ball. Tight bundle: 5 cables, ~2.2x radius apart.
    radius = 0.014
    bundle = ((0.07, 0.0), (0.10, 0.0), (0.13, 0.0), (0.085, 0.03), (0.115, 0.03))
    for index, (lateral, dz) in enumerate(bundle):
        side = N * lateral + up * dz
        box_top = BOX + up * (BOX_SIZE[2] * 0.5) + N * (lateral - 0.10)
        over_t = T + up * 0.15 + side
        over_e = E + up * 0.15 + side
        into_w = W + up * 0.10 + D * 0.04 + side * 0.4
        attach(tube("Cable_Arm_%d_Column" % index, [box_top, box_top + up * 0.12, over_t - D * 0.10 + up * 0.03, over_t], radius, mats[M_RUBBER]), "shoulder")
        attach(tube("Cable_Arm_%d_Upper" % index, [over_t, T.lerp(E, 0.5) + up * 0.13 + side, over_e], radius, mats[M_RUBBER]), "top")
        attach(tube("Cable_Arm_%d_Forearm" % index, [over_e, over_e + D * 0.10 - up * 0.05, into_w], radius, mats[M_RUBBER]), "elbow")

    # Lower-left loops (back reference): three fittings on the back face at
    # X 0.13, Z 0.46 / 0.35 / 0.23. Each cable leaves its fitting, sweeps out toward +X
    # and bows down, staying on the back face.
    for index, z in enumerate((0.46, 0.35, 0.23)):
        tube(
            "Cable_Loop_%d" % index,
            [
                (0.13, 0.56, z),
                (0.22, 0.60, z - 0.04),
                (0.31, 0.60, z - 0.12),
                (0.35, 0.57, z - 0.22),
            ],
            0.016,
            mats[M_RUBBER],
        )
    # Bottom U-loop: from the lower gland down and back up to the fitting at (0.13, 0.23).
    tube(
        "Cable_Loop_U",
        [(-0.10, 0.56, 0.23), (-0.10, 0.62, 0.11), (0.03, 0.63, 0.07), (0.13, 0.60, 0.12), (0.13, 0.56, 0.23)],
        0.016,
        mats[M_RUBBER],
    )

    # Cabinet base bundle: out of the back-bottom, down to the plate, along the plate to +X.
    for index, lateral in enumerate((-0.03, 0.0, 0.03)):
        tube(
            "Cable_Base_%d" % index,
            [
                (-0.10 + lateral, 0.56, 0.22),
                (-0.10 + lateral, 0.66, 0.12),
                (-0.02 + lateral, 0.68, 0.075),
                (0.10 + lateral, 0.66, 0.075),
                (0.22 + lateral, 0.58, 0.075),
            ],
            0.018,
            mats[M_RUBBER],
        )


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


def uv_unwrap(objects):
    for obj in objects:
        if obj.name.startswith("Arm_Claw"):
            continue   # sheet-metal claws stay flat-shaded
        if "Hazard" in obj.name or obj.name == "Monitor_Glass":
            continue   # hand-set UVs (tiled stripes, glass quad)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02, correct_aspect=True, scale_to_bounds=False)
        bpy.ops.object.mode_set(mode="OBJECT")
        for polygon in obj.data.polygons:
            polygon.use_smooth = True


def join(objects, name):
    objects = [obj for obj in objects if obj.type == "MESH"]
    if not objects:
        return None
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


def unparent_keep_world(objects):
    bpy.context.view_layer.update()
    for obj in objects:
        world = obj.matrix_world.copy()
        obj.parent = None
        obj.matrix_world = world
    bpy.context.view_layer.update()


def claw_sweep(objects):
    """Turntable yaw sweep: which angles put any claw point below the cabinet top
    inside the cabinet footprint (cabinet, monitor pod, right block), with margin."""
    margin = 0.04
    x0, x1 = -0.32 - margin, 0.60 + margin
    y0, y1 = -0.56 - margin, 0.52 + margin
    points = []
    for obj in objects:
        points.extend(obj.matrix_world @ v.co for v in obj.data.vertices)
    points = [p for p in points if p.z < CAB_TOP]
    blocked = []
    for deg in range(-180, 181, 2):
        a = math.radians(deg)
        hit = False
        for p in points:
            q = p - C
            x = C.x + q.x * math.cos(a) - q.y * math.sin(a)
            y = C.y + q.x * math.sin(a) + q.y * math.cos(a)
            if x0 <= x <= x1 and y0 <= y <= y1:
                hit = True
                break
        if hit:
            blocked.append(deg)
    return blocked


def group_ranges(degrees):
    ranges = []
    for deg in degrees:
        if ranges and deg - ranges[-1][1] <= 2:
            ranges[-1][1] = deg
        else:
            ranges.append([deg, deg])
    return ranges


def clearance_report():
    # Every arm part rides the turntable, so sweep all of them (not just the claws).
    claws = [o for o in COL.objects if o.name.startswith("Arm_") and o.type == "MESH"]
    blocked = claw_sweep(claws)
    print("CLAW_BLOCKED_YAW_DEG %s" % group_ranges(blocked))
    low = min(p.z for o in claws for p in [o.matrix_world @ v.co for v in o.data.vertices])
    print("CLEARANCE cabinet_top %.2f  claw_low %.2f" % (CAB_TOP, low))


def build():
    global COL
    COL = reset_collection()
    JOINTS.clear()

    for obj in bpy.data.objects:
        if obj.name == "Cube":
            obj.hide_set(True)
            obj.hide_render = True

    mats = {
        M_METAL: image_material(M_METAL, "RoboticArm_Metal.png", 0.7, 0.1),
        M_DARK: solid_material(M_DARK, (0.06, 0.06, 0.055), 0.6, 0.4),
        M_STEEL: solid_material(M_STEEL, (0.30, 0.31, 0.30), 0.9, 0.42),
        M_RUBBER: solid_material(M_RUBBER, (0.025, 0.024, 0.022), 0.0, 0.8),
        M_GLASS: solid_material(M_GLASS, (0.03, 0.05, 0.04), 0.2, 0.1),
        M_HAZARD: image_material(M_HAZARD, "RoboticArm_Hazard.png", 0.6, 0.1),
    }

    make_root()
    build_cabinet(mats)
    build_turntable(mats)
    build_arm(mats)
    build_cables(mats)
    if KEEP_JOINTS:
        # Test mode: leave the joint empties in place so pose() can move the chain.
        return

    attached = [o for o in COL.objects if o.parent is not None and o.type != "EMPTY"]
    unparent_keep_world([o for o in COL.objects if o.type != "EMPTY"])
    empties = [o for o in COL.objects if o.type == "EMPTY"]
    for empty in empties:
        bpy.data.objects.remove(empty, do_unlink=True)

    clearance_report()

    meshes = [o for o in COL.objects if o.type in {"MESH", "CURVE"}]
    apply_modifiers(meshes)
    uv_unwrap([o for o in meshes if o.type == "MESH"])

    body = [o for o in COL.objects if o.type == "MESH" and not o.name.startswith("Arm_") and not o.name.startswith("Cable_")]
    arm = [o for o in COL.objects if o.type == "MESH" and o.name.startswith("Arm_")]
    cables = [o for o in COL.objects if o.type == "MESH" and o.name.startswith("Cable_")]
    joined_body = join(body, "RoboticArm_Body")
    joined_arm = join(arm, "RoboticArm_Arm")
    joined_cables = join(cables, "RoboticArm_Cables")

    root = bpy.data.objects.new("RoboticArm", None)
    root.empty_display_size = 0.4
    COL.objects.link(root)
    for obj in (joined_body, joined_arm, joined_cables):
        if obj is not None:
            obj.parent = root
            obj.matrix_parent_inverse = root.matrix_world.inverted()

    corners = []
    for obj in COL.objects:
        if obj.type == "MESH":
            corners.extend(obj.matrix_world @ Vector(corner) for corner in obj.bound_box)
    low = Vector((min(c.x for c in corners), min(c.y for c in corners), min(c.z for c in corners)))
    high = Vector((max(c.x for c in corners), max(c.y for c in corners), max(c.z for c in corners)))
    tris = 0
    for obj in COL.objects:
        if obj.type == "MESH":
            obj.data.calc_loop_triangles()
            tris += len(obj.data.loop_triangles)
    print("MODEL_BOUNDS min=%s max=%s size=%s" % (tuple(round(v, 3) for v in low), tuple(round(v, 3) for v in high), tuple(round(v, 3) for v in (high - low))))
    print("MODEL_TRIS %d  OBJECTS %d" % (tris, len(COL.objects)))

    # Centre the prop on X and Y so the base plate sits on the origin.
    root.location.x = -(low.x + high.x) * 0.5
    root.location.y = -(low.y + high.y) * 0.5

    os.makedirs(os.path.dirname(FBX), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in COL.objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = joined_body or joined_arm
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
    build()
