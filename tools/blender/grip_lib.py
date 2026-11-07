# Closes a hand round an item by measurement (backlog B-034): the item is placed in the palm first, then each finger's three joints
# bend in turn until that bone reaches the surface. Loaded by grip_poses.py, inside FP_Body_peek.blend (sv_pose_lib, sv_pose_lib2).
import bpy, math
from mathutils import Vector, Matrix

FINGERS = ['Index', 'Middle', 'Ring', 'Pinky']
SKIN = 0.0085   # half the thickness of a finger bone's flesh (m)
PALM_PAD = 0.012  # flesh between the palm's bones and what lies in it (m)
FINGER_WIDTH = 0.018  # between the middles of two fingers side by side (m)


def seg_line(a, b, p, d):
    """Least distance from segment a-b to the line p + t d (d is a unit)."""
    best = 1e9
    for i in range(11):
        q = a.lerp(b, i / 10)
        best = min(best, ((q - p) - d * (q - p).dot(d)).length)
    return best


def seg_capped(a, b, p, d, half):
    """Least distance from segment a-b to the segment p +- half d."""
    best = 1e9
    for i in range(11):
        q = a.lerp(b, i / 10)
        t = max(-half, min(half, (q - p).dot(d)))
        best = min(best, (q - (p + d * t)).length)
    return best


def joint(pb, mw, side, finger, i):
    b = pb[f'mixamorig:{side}Hand{finger}{i}']
    return mw @ b.head, mw @ b.tail, b


def hand_frame(pb, mw, side):
    """The frame the game rebuilds from the same bones: origin the wrist, y wrist to middle knuckle, x little to index knuckle, z toward the palm."""
    o = mw @ pb[f'mixamorig:{side}Hand'].head
    index = mw @ pb[f'mixamorig:{side}HandIndex1'].head
    little = mw @ pb[f'mixamorig:{side}HandPinky1'].head
    middle = mw @ pb[f'mixamorig:{side}HandMiddle1'].head
    y = (middle - o).normalized()
    x = index - little
    x = (x - y * x.dot(y)).normalized()
    z = x.cross(y)
    return o, x, y, z, middle


def flex_sign(pb, mw, side, palm):
    """Which way a positive X turn takes the finger: +1 toward the palm, else -1."""
    bone = pb[f'mixamorig:{side}HandMiddle1']
    bone.rotation_mode = 'XYZ'
    keep = bone.rotation_euler.copy()
    bone.rotation_euler = (0, 0, 0)
    bpy.context.view_layer.update()
    a = mw @ pb[f'mixamorig:{side}HandMiddle3'].tail
    bone.rotation_euler = (math.radians(20), 0, 0)
    bpy.context.view_layer.update()
    b = mw @ pb[f'mixamorig:{side}HandMiddle3'].tail
    bone.rotation_euler = keep
    bpy.context.view_layer.update()
    return 1 if (b - a).dot(palm) > 0 else -1


def close_finger(pb, mw, side, finger, p, d, radius, sign, limits=(85, 95, 70), start=(0, 0, 0)):
    """Bends the three joints one after the other until each bone reaches the cylinder. Returns the gap of each bone."""
    upd = bpy.context.view_layer.update
    gaps = []
    for i in (1, 2, 3):
        _, _, b = joint(pb, mw, side, finger, i)
        b.rotation_mode = 'XYZ'
        b.rotation_euler = (math.radians(sign * start[i - 1]), 0, 0)
    upd()
    for i, limit in zip((1, 2, 3), limits):
        _, _, b = joint(pb, mw, side, finger, i)
        angle = start[i - 1]
        while angle < limit:
            # The bone's far end reaches the surface: laid tangent, each next bone would touch at once and the finger would lie flat on top.
            head, tail, _ = joint(pb, mw, side, finger, i)
            if seg_line(tail, tail, p, d) <= radius + SKIN:
                break
            angle += 1
            b.rotation_euler = (math.radians(sign * angle), 0, 0)
            upd()
        head, tail, _ = joint(pb, mw, side, finger, i)
        gaps.append(seg_line(tail, tail, p, d) - radius - SKIN)
    return gaps


def add_cylinder(name, centre, axis, radius, length, material):
    bpy.ops.mesh.primitive_cylinder_add(radius=radius, depth=length, vertices=32, location=centre)
    o = bpy.context.active_object
    o.name = name
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis)
    o.data.materials.append(material)
    return o


def look_at_camera(name, at, frm, lens=50):
    cam = bpy.data.objects.get(name)
    if cam is None:
        cam = bpy.data.objects.new(name, bpy.data.cameras.new(name))
        bpy.context.collection.objects.link(cam)
    cam.data.lens = lens
    cam.location = frm
    cam.rotation_mode = 'QUATERNION'
    cam.rotation_quaternion = (Vector(at) - Vector(frm)).to_track_quat('-Z', 'Y')
    return cam


def finger_cost(pb, mw, side, finger, p, d, radius, tip_along=None):
    """Each bone tangent to the surface: its middle at radius + flesh from the axis, and nothing inside it. A bone is straight, so its ends stand off a little, as a finger's joints do."""
    cost = 0.0
    for i in (1, 2, 3):
        head, tail, _ = joint(pb, mw, side, finger, i)
        middle = head.lerp(tail, 0.5)
        cost += (seg_line(middle, middle, p, d) - radius - SKIN) ** 2
        inside = radius + SKIN - seg_line(head, tail, p, d)
        if inside > 0:
            cost += 10 * inside ** 2
        # A closed fist's fingers go round the item, side by side: a bone running along the axis is a finger splayed from its neighbours.
        cost += 0.25 * (tail - head).dot(d) ** 2
    if tip_along is not None:
        # In a fist the fingers converge: the tip lies a finger's width from its neighbour's, closer than the knuckles are.
        cost += ((tail - p).dot(d) - tip_along) ** 2
    return cost


def wrap_finger(pb, mw, side, finger, p, d, radius, sign, limits=(90, 100, 75), tip_along=None):
    """Lays the finger's three bones round the cylinder (coordinate descent on finger_cost). Returns each bone's gap at its middle (mm)."""
    upd = bpy.context.view_layer.update
    bones = [joint(pb, mw, side, finger, i)[2] for i in (1, 2, 3)]
    angles = [30.0, 40.0, 30.0, 0.0]   # the three flexions, and the first joint's turn sideways
    lows = (0.0, 0.0, 0.0, -25.0)
    highs = tuple(limits) + (25.0,)
    for b in bones:
        b.rotation_mode = 'XYZ'

    def put():
        for b, a in zip(bones, angles):
            b.rotation_euler = (math.radians(sign * a), 0, 0)
        bones[0].rotation_euler = (math.radians(sign * angles[0]), 0, math.radians(angles[3]))
        upd()

    put()
    best = finger_cost(pb, mw, side, finger, p, d, radius, tip_along)
    for step in (16, 8, 4, 2, 1):
        moved = True
        while moved:
            moved = False
            for i in range(4):
                for s in (step, -step):
                    keep = angles[i]
                    angles[i] = min(highs[i], max(lows[i], keep + s))
                    put()
                    c = finger_cost(pb, mw, side, finger, p, d, radius, tip_along)
                    if c < best - 1e-9:
                        best = c
                        moved = True
                        break
                    angles[i] = keep
    put()
    gaps = []
    for i in (1, 2, 3):
        head, tail, _ = joint(pb, mw, side, finger, i)
        middle = head.lerp(tail, 0.5)
        gaps.append(round((seg_line(middle, middle, p, d) - radius - SKIN) * 1000, 1))
    return gaps


def wrap_fist(pb, mw, side, p, d, radius, sign):
    """All four fingers, the middle one first, the others closed up to it a finger's width apart. Returns each finger's gaps."""
    report = {'Middle': wrap_finger(pb, mw, side, 'Middle', p, d, radius, sign)}
    middle_tip = (joint(pb, mw, side, 'Middle', 3)[1] - p).dot(d)
    middle_knuckle = (joint(pb, mw, side, 'Middle', 1)[0] - p).dot(d)
    for finger, count in (('Index', 1), ('Ring', 1), ('Pinky', 2)):
        away = (joint(pb, mw, side, finger, 1)[0] - p).dot(d) - middle_knuckle
        wanted = middle_tip + (1 if away > 0 else -1) * count * FINGER_WIDTH
        report[finger] = wrap_finger(pb, mw, side, finger, p, d, radius, sign, tip_along=wanted)
    return report


def seg_seg(a, b, c, e):
    best = 1e9
    for i in range(7):
        q = a.lerp(b, i / 6)
        for j in range(7):
            best = min(best, (q - c.lerp(e, j / 6)).length)
    return best


def wrap_thumb(pb, mw, side, target, p, d, radius, half, fingers=FINGERS):
    """The thumb's tip goes to target, its pad on what is there, with no bone of it inside the item or a finger. Thumb1 turns freely within a joint's range, the two others only flex."""
    upd = bpy.context.view_layer.update
    b1, b2, b3 = [pb[f'mixamorig:{side}HandThumb{i}'] for i in (1, 2, 3)]
    for b in (b1, b2, b3):
        b.rotation_mode = 'XYZ'
    finger_bones = []
    for f in fingers:
        for i in (1, 2, 3):
            head, tail, _ = joint(pb, mw, side, f, i)
            finger_bones.append((head.copy(), tail.copy()))
    state = [0.0, 0.0, 0.0, 20.0, 20.0]
    limits = [(-80, 80), (-15, 15), (-80, 80), (15, 75), (15, 80)]

    def put():
        b1.rotation_euler = (math.radians(state[0]), math.radians(state[1]), math.radians(state[2]))
        b2.rotation_euler = (math.radians(state[3]), 0, 0)
        b3.rotation_euler = (math.radians(state[4]), 0, 0)
        upd()

    def cost():
        tip = mw @ b3.tail
        c = (tip - target).length ** 2 * 4
        for b in (b1, b2, b3):
            head, tail = mw @ b.head, mw @ b.tail
            inside = radius + SKIN - seg_capped(head, tail, p, d, half)
            if inside > 0:
                c += 40 * inside ** 2
            for fh, ft in finger_bones:
                into = 2 * SKIN * 0.9 - seg_seg(head, tail, fh, ft)
                if into > 0:
                    c += 20 * into ** 2
        return c

    def descend(steps, best):
        for step in steps:
            moved = True
            while moved:
                moved = False
                for i in range(5):
                    for s in (step, -step):
                        was = state[i]
                        state[i] = min(limits[i][1], max(limits[i][0], was + s))
                        put()
                        c = cost()
                        if c < best - 1e-9:
                            best = c
                            moved = True
                            break
                        state[i] = was
        return best

    # The cost has many valleys (which side of the shaft the thumb goes): every start is walked down roughly, the best one finely.
    best = None
    keep = None
    for ax in range(-60, 61, 40):
        for ay in (-15, 0, 15):
            for az in range(-60, 61, 40):
                for flex in (15, 50):
                    state[:] = [ax, ay, az, flex, flex]
                    put()
                    c = descend((16, 8), cost())
                    if best is None or c < best:
                        best, keep = c, list(state)
    state[:] = keep
    put()
    descend((4, 2, 1), best)
    put()
    return (mw @ b3.tail - target).length, state


def skin_gaps(pb, mw, side, p, d, radius, half):
    """How far the model's own surface stands from the item: for each finger's last two bones, the thumb and the palm, the nearest vertex of the evaluated mesh to the cylinder (mm, negative = inside)."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    verts = []
    for name in ('Body_Arms', 'Body'):
        ob = bpy.data.objects.get(name)
        if ob is None or ob.type != 'MESH':
            continue
        ev = ob.evaluated_get(depsgraph)
        m = ev.to_mesh()
        verts += [ev.matrix_world @ v.co for v in m.vertices]
        ev.to_mesh_clear()
    parts = {}
    for finger in FINGERS + ['Thumb']:
        for i in (1, 2, 3):
            b = pb[f'mixamorig:{side}Hand{finger}{i}']
            parts[f'{finger}{i}'] = (mw @ b.head, mw @ b.tail)
    hand = pb[f'mixamorig:{side}Hand']
    parts['Palm'] = (mw @ hand.head, (mw @ pb[f'mixamorig:{side}HandMiddle1'].head))
    out = {}
    for part, (a, b) in parts.items():
        reach = 0.03 if part == 'Palm' else 0.014
        best = 1e9
        for v in verts:
            t = max(0.0, min(1.0, (v - a).dot(b - a) / max((b - a).length_squared, 1e-9)))
            if (v - a.lerp(b, t)).length > reach:
                continue
            along = (v - p).dot(d)
            if abs(along) > half:
                continue
            best = min(best, ((v - p) - d * along).length - radius)
        out[part] = round(best * 1000, 1) if best < 1e8 else None
    return out
