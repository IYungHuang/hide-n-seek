# Helpers of gel_kneel_clip.py (loaded by it): retargeting the user's Mixamo clips onto Survivor_Rig and blending whole-body rows.
import bpy, math
from mathutils import Matrix, Quaternion, Vector

rig = bpy.data.objects["Survivor_Rig"]; pb = rig.pose.bones; mw = rig.matrix_world
scene = bpy.context.scene


def upd():
    bpy.context.view_layer.update()


def depth(b):
    d = 0
    while b.parent:
        d += 1; b = b.parent
    return d


ORDER = sorted(pb, key=depth)


def W(name, tail=False):
    b = pb[name]
    return mw @ (b.tail if tail else b.head)


def is_arm(name):
    return any(k in name for k in ("Shoulder", "Arm", "Hand"))


def apply_row(row):
    for b in ORDER:
        loc, q = row[b.name]
        b.rotation_mode = "QUATERNION"; b.location = loc; b.rotation_quaternion = q; b.scale = (1.0, 1.0, 1.0)
    upd()


def grab(path, frames):
    """Binds the survivor's bones to the clip (world copy rotation, the hips' place) and reads every wanted frame as a row of (location, quaternion) bases."""
    rig.animation_data.action = None
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    src = next(o for o in bpy.data.objects if o not in before and o.type == "ARMATURE")
    src.scale = (1, 1, 1); upd()
    sn = {b.name.split(":")[-1]: b.name for b in src.pose.bones}
    for b in pb:
        for c in list(b.constraints):
            b.constraints.remove(c)
        k = b.name.split(":")[-1]
        if k in sn:
            c = b.constraints.new("COPY_ROTATION"); c.target = src; c.subtarget = sn[k]; c.target_space = "WORLD"; c.owner_space = "WORLD"
            if k == "Hips":
                c2 = b.constraints.new("COPY_LOCATION"); c2.target = src; c2.subtarget = sn[k]
    mats = {}
    for f in frames:
        scene.frame_set(f); upd()
        mats[f] = {b.name: b.matrix.copy() for b in pb}
    for b in pb:
        for c in list(b.constraints):
            b.constraints.remove(c)
    bpy.data.objects.remove(src)
    out = {}
    for f, m in mats.items():
        for b in ORDER:
            b.rotation_mode = "QUATERNION"; b.matrix = m[b.name]; upd()
        out[f] = {b.name: (b.location.copy(), b.rotation_quaternion.copy()) for b in pb}
    return out


def blend(a, b, t):
    return {n: (a[n][0].lerp(b[n][0], t), a[n][1].slerp(b[n][1], t)) for n in a}


def blend_arms(row, arms, t):
    return {n: (row[n][0].lerp(arms[n][0], t), row[n][1].slerp(arms[n][1], t)) for n in arms}


def with_arms(row, arms):
    r = dict(row)
    r.update(arms)
    return r


def point_bone(name, start, end):
    bp = pb[name]
    cur = bp.matrix.copy()
    y = (cur.to_3x3() @ Vector((0, 1, 0))).normalized()
    turn = y.rotation_difference((end - start).normalized())
    bp.matrix = Matrix.Translation(start) @ turn.to_matrix().to_4x4() @ Matrix.Translation(-cur.translation) @ cur
    upd()


def lock_left_foot(row, pf):
    """Two-bone solve of the left leg so the ankle is on pf (x, y; its own height), the knee on the side it was, the foot keeping its turn in the world."""
    apply_row(row)
    ankle = W("mixamorig:LeftFoot")
    d = pf - ankle
    d.z = 0.0
    if d.length < 0.002:
        return row
    thigh, shin, foot = pb["mixamorig:LeftUpLeg"], pb["mixamorig:LeftLeg"], pb["mixamorig:LeftFoot"]
    hip, knee = mw @ thigh.head, mw @ shin.head
    foot_rot = foot.matrix.to_3x3().normalized().to_4x4()
    target = ankle + d
    l1, l2 = (knee - hip).length, (ankle - knee).length
    to = target - hip
    dist = min(to.length, (l1 + l2) * 0.999)
    along = to.normalized()
    x = (l1 * l1 - l2 * l2 + dist * dist) / (2 * dist)
    h = max(0.0, l1 * l1 - x * x) ** 0.5
    hint = (knee - hip) - along * (knee - hip).dot(along)
    knee2 = hip + along * x + hint.normalized() * h
    point_bone("mixamorig:LeftUpLeg", hip, knee2)
    point_bone("mixamorig:LeftLeg", mw @ shin.head, hip + along * dist)
    foot.matrix = Matrix.Translation(mw @ shin.tail) @ foot_rot
    upd()
    out = dict(row)
    for n in ("LeftUpLeg", "LeftLeg", "LeftFoot"):
        bp = pb["mixamorig:" + n]
        out["mixamorig:" + n] = (bp.location.copy(), bp.rotation_quaternion.copy())
    return out


def tilt_head(row, degrees, neck_share=0.4):
    """Raises the head: the neck and the head turned back about the body's left-right axis (world X) by `degrees` in all, each about its own joint, so the head sits
    further back over the shoulders (the Pistol Kneeling Idle's head hangs forward of them). Returns the row with the two bones rewritten."""
    apply_row(row)
    out = dict(row)
    for name, share in (("mixamorig:Neck", neck_share), ("mixamorig:Head", 1.0 - neck_share)):
        b = pb[name]
        m = b.matrix.copy()
        p = m.translation.copy()
        rot = Matrix.Rotation(math.radians(degrees * share), 4, "X")
        b.matrix = Matrix.Translation(p) @ rot @ Matrix.Translation(-p) @ m
        upd()
        out[name] = (b.location.copy(), b.rotation_quaternion.copy())
    return out
