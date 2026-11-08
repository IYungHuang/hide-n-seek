# Sticking a breach gel on a cracked wall, SIDE-ON (D-082, the user's approved pose 2026-11-08, "gel_kneel_draft_A2"): one script makes the whole look, run headless on the
# rig file with the authored takes:
#   blender -b <FP_Body_gel base>.blend --python tools/blender/gel_side_kneel.py -- <out dir> [draft|final]
# It writes <out dir>/GelKneel.fbx (the clip), <out dir>/GelPoses.fbx (gel_press, gel_pinch, gel_pull), <out dir>/gel_side.json (the numbers the game reads), the drafts
# (<out dir>/drafts) and prints the CHECK table. Nothing is exported when a check fails (GEL_FORCE=1 exports anyway, to look at it in the game).
#   pose   "Pistol Kneeling Idle" (the user's Mixamo download): right knee down, left knee up. The wall is on the body's RIGHT, its normal turned PHI = 45 degrees toward the
#          front (n = (cos, sin, 0) in the rig frame, the rig faces -Y); the trunk is turned TWIST = 15 degrees toward it, the head turned to look at the point.
#          The stick point is 0.85 m over the floor. The right fist keeps the approved bar grip; the gel may lie up to 45 degrees off the wall's normal (the solver below
#          looks for the place, the tilt, the fist's turn and the sideways bend of the wrist that let the upper arm reach with the wrist within 25 degrees).
#   clip   "Kneeling Down" (frames 18-50) -> the pose -> "Rifle Kneel To Stand" (frames 12-38), the left foot locked on the descent's spot (see gel_kneel_clip.py, which this
#          replaces); the arms of the clip hang (the survivor's idle, moved out until they clear the body when they do not).
#   game   the capsule follows the clip's hips (gel_side.json "path": hips against the hold, in the body's frame, per clip frame) so the planted foot stays where it is
#          and nothing glides back at the end; the model's root is the hips over the capsule.
# CHECK (every authored frame: the three takes, and every 3rd frame of the clip): the first column that is not clear fails the whole run.
import bpy, json, math, os, sys
from collections import Counter
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
MODE = argv[1] if len(argv) > 1 else "final"
os.makedirs(OUT + "/drafts", exist_ok=True)
HERE = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("--python") + 1]))
ns = globals()
exec(bpy.data.texts["sv_pose_lib"].as_string(), ns)
exec(bpy.data.texts["sv_pose_lib2"].as_string().replace("import json", ""), ns)
ns["json"] = json
exec(open(os.path.join(HERE, "grip_lib.py")).read(), ns)
exec(open(os.path.join(HERE, "gel_kneel_lib.py")).read(), ns)
rig = bpy.data.objects["Survivor_Rig"]; pb = rig.pose.bones; mw = rig.matrix_world
scene = bpy.context.scene
R = math.radians
H = float(os.environ.get("GEL_STICK", "0.85"))
PHI = float(os.environ.get("GEL_PHI", "45"))
TWIST = float(os.environ.get("GEL_TWIST", "15"))
PULL = float(os.environ.get("GEL_PULL", "0.10"))
GEL_HEAD, GEL_TAIL, RING_Y = 0.0919, 0.0646, -0.0692
RING_R_OUT, GC = 0.0105, Vector((0.0, 0.1223, 0.028))
EYE_UP, EYE_AHEAD = 0.09, 0.11
D = os.path.expanduser("~/Downloads/")
DOWN_FIRST, DOWN_LAST, RISE_FIRST, RISE_LAST = 18, 50, 12, 38
DOWN_FRAMES, SEAM_DOWN, RISE_AT, SEAM_RISE = 21, 8, 49, 5
TOTAL = RISE_AT + (RISE_LAST - RISE_FIRST)
FPS = 30
MIRROR = (1.0, -1.0, -1.0)
FORCE = bool(os.environ.get("GEL_FORCE"))
for o in bpy.data.objects:
    if o.type == "MESH" and o.name not in ("Body", "Body_Arms", "Body_Head"):
        o.hide_render = True
        o.hide_viewport = True
rig.animation_data_create(); rig.animation_data.action = None


def add_ik():
    for side in ("Left", "Right"):
        for c in list(pb[f"mixamorig:{side}ForeArm"].constraints):
            pb[f"mixamorig:{side}ForeArm"].constraints.remove(c)
        c = pb[f"mixamorig:{side}ForeArm"].constraints.new("IK"); c.name = "IK"
        c.target = bpy.data.objects["SV_IK_" + side[0]]; c.pole_target = bpy.data.objects["SV_Pole_" + side[0]]; c.chain_count = 2; c.mute = True


def mat(name, rgba):
    m = bpy.data.materials.new(name); m.use_nodes = True
    next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs[0].default_value = rgba
    m.diffuse_color = rgba
    return m


reset_all(); mute_ik()
REST_LEN = {b.name: ((mw @ b.tail) - (mw @ b.head)).length for b in pb}
H0 = pb["mixamorig:Head"].matrix.to_3x3().copy()
FWD_LOCAL = H0.inverted() @ Vector((0, -1, 0)); UP_LOCAL = H0.inverted() @ Vector((0, 0, 1))
down = grab(D + "Kneeling Down.fbx", range(DOWN_FIRST, DOWN_LAST + 1))
idle = grab(D + "Pistol Kneeling Idle.fbx", [60])[60]
rise = grab(D + "Rifle Kneel To Stand.fbx", range(RISE_FIRST, RISE_LAST + 1))
add_ik()
apply_row(down[DOWN_LAST]); PF = W("mixamorig:LeftFoot")


def lay_on_pf(row):
    apply_row(row)
    d = PF - W("mixamorig:LeftFoot"); d.z = 0.0
    r = dict(row); hips = pb["mixamorig:Hips"]; m = hips.matrix.copy()
    m.translation = m.translation + mw.to_3x3().inverted() @ d
    hips.matrix = m; upd()
    r["mixamorig:Hips"] = (hips.location.copy(), hips.rotation_quaternion.copy())
    return r


idle = lay_on_pf(idle)
rise = {f: lay_on_pf(r) for f, r in rise.items()}
idle_arms = {}
rig.animation_data.action = bpy.data.actions["Clip_Idle"]; scene.frame_set(1); upd(); mute_ik()
idle_arms = {b.name: (b.location.copy(), b.rotation_quaternion.copy()) for b in pb if is_arm(b.name)}
rig.animation_data.action = None


def turn_world(name, axis, degrees):
    b = pb[name]; m = mw @ b.matrix; p = m.translation.copy()
    b.matrix = mw.inverted() @ (Matrix.Translation(p) @ Matrix.Rotation(R(degrees), 4, axis) @ Matrix.Translation(-p) @ m); upd()


def twist_of(parent, child):
    q = ((mw @ pb[parent].matrix).to_quaternion().inverted() @ (mw @ pb[child].matrix).to_quaternion())
    t = Quaternion((q.w, 0, q.y, 0)); t.normalize()
    a = 2 * math.degrees(math.atan2(t.y, t.w)); return (a + 180) % 360 - 180


def unwind_wrist(side):
    fa_n, h_n = f"mixamorig:{side}ForeArm", f"mixamorig:{side}Hand"
    keep = mw @ pb[h_n].matrix
    t = twist_of(fa_n, h_n)
    b = pb[fa_n]; m = mw @ b.matrix; axis = (m.to_3x3() @ Vector((0, 1, 0))).normalized(); p = m.translation.copy()
    b.matrix = mw.inverted() @ (Matrix.Translation(p) @ Matrix.Rotation(R(t), 4, axis) @ Matrix.Translation(-p) @ m); upd()
    pb[h_n].matrix = mw.inverted() @ keep; upd()


def row_now():
    return {b.name: (b.matrix_basis.to_translation(), b.matrix_basis.to_quaternion()) for b in pb}      # whatever rotation mode the solvers left a bone in


def skin_points(names=("Body", "Body_Arms", "Body_Head")):
    dg = bpy.context.evaluated_depsgraph_get(); pts = {}
    for n in names:
        o = bpy.data.objects[n].evaluated_get(dg); me = o.to_mesh()
        pts[n] = [o.matrix_world @ v.co for v in me.vertices]
        o.to_mesh_clear()
    return pts


# the side of each arm skin vertex (its heaviest group)
_ba = bpy.data.objects["Body_Arms"]
ARM_SIDE = []
for v in _ba.data.vertices:
    g = max(v.groups, key=lambda t: t.weight) if len(v.groups) else None
    ARM_SIDE.append(_ba.vertex_groups[g.group].name.split(":")[-1][:4] if g else "")
ARM_SIDE = ["L" if s.startswith("Left") else "R" for s in ARM_SIDE]

# ---------------------------------------------------------------- the hold: the pose, the trunk turned, the wall, the right arm
apply_row(idle); mute_ik()
n = Vector((math.cos(R(PHI)), math.sin(R(PHI)), 0.0)); d_unused = -n
for s in ("Spine", "Spine1", "Spine2"):
    turn_world("mixamorig:" + s, "Z", -TWIST / 3.0)
FLOOR = PF.z - 0.11
S = bone("RightArm")
ua = (bone("RightForeArm") - bone("RightArm")).length
fa = (bone("RightHand") - bone("RightForeArm")).length
body_row = row_now()


def hand_axes(dd, roll):
    p = Vector((0, 0, 1)) if abs(dd.z) < 0.9 else Vector((1, 0, 0))
    a = (p - dd * p.dot(dd)).normalized(); b = dd.cross(a)
    y = dd * -0.1203 + (a * math.cos(R(roll)) + b * math.sin(R(roll))) * 0.9927
    x = (-(dd + 0.1203 * y) / 0.9927).normalized()
    return x, y, x.cross(y)


along = Vector((0, 0, 1)).cross(n).normalized()
if along.dot(Vector((0, -1, 0))) < 0:
    along = -along
torso = [v for v in skin_points(("Body", "Body_Head"))["Body"] + skin_points(("Body_Head",))["Body_Head"] if (v - S).length > 0.12 or v.z < S.z - 0.25]
W_MIN = max((v - S).dot(-n) for v in torso) + 0.02
best = None
wall_x = Vector((0, 0, 1)).cross(n).normalized(); wall_y = Vector((0, 0, 1))
for w10 in range(int(W_MIN * 100), int(W_MIN * 100) + 50, 2):
    w = w10 / 100.0
    for u10 in range(-30, 41, 4):
        u = u10 / 100.0
        P = Vector((S.x, S.y, 0)) - n * w + along * u; P.z = FLOOR + H
        for tilt in (0, 15, 25, 35, 45):
            for tdir in range(0, 360, 45):
                lean = wall_x * math.cos(R(tdir)) + wall_y * math.sin(R(tdir))
                dd = (-n * math.cos(R(tilt)) + lean * math.sin(R(tilt))).normalized()
                centre = P - dd * GEL_HEAD
                if (centre - P).dot(n) < float(os.environ.get("GEL_FIST_OFF", "0.076")):
                    continue      # the fist's skin (pinky side near the nozzle) stays off the wall
                for roll in range(0, 360, 15):
                    x, y, palm = hand_axes(dd, roll)
                    wrist = centre - (y * GC.y + palm * GC.z)
                    for dev in (-20, -10, 0, 10, 20):
                        yf = Matrix.Rotation(R(dev), 3, palm) @ y
                        elbow = wrist - yf * fa
                        if (elbow - P).dot(n) < 0.08 or (wrist - P).dot(n) < 0.09:
                            continue
                        err = abs((elbow - S).length - ua)
                        if err > 0.01:
                            continue
                        bend = 180 - math.degrees((S - elbow).angle(wrist - elbow))
                        lift = elbow.z - (S.z - 0.10)
                        cost = -w * 4 + max(0, lift) * 6 + max(0, bend - 70) * 0.01 + max(0, 15 - bend) * 0.01 + abs(u) * 0.5 + tilt * 0.004 + abs(dev) * 0.004
                        if best is None or cost < best[0]:
                            best = (cost, w, u, roll, P.copy(), wrist.copy(), elbow.copy(), err, dd.copy(), tilt, dev, yf.copy())
cost, w_sol, u_sol, roll, P, wrist, elbow, err, dd, tilt, dev, yf = best
print(f"SOLVE wall {w_sol:.2f} m from the shoulder, point {u_sol:+.2f} along, gel {tilt} deg off the normal, roll {roll}, wrist sideways {dev}, upper arm miss {err*1000:.0f} mm")
x, y, palm = hand_axes(dd, roll)


def orient_hand(side, xv, yv, zv):
    for _ in range(3):
        o, xm, ym, zm, _m = hand_frame(pb, mw, side)
        F = Matrix((xm, ym, zm)).transposed(); Dm = Matrix((xv, yv, zv)).transposed()
        hb = pb[f"mixamorig:{side}Hand"]; cur = mw @ hb.matrix
        hb.matrix = mw.inverted() @ (Matrix.Translation(cur.translation) @ ((Dm @ F.inverted()) @ cur.to_3x3()).to_4x4()); upd()


apply_row(body_row); mute_ik()
for b in pb:
    if is_arm(b.name):
        b.rotation_mode = "QUATERNION"; b.rotation_quaternion = (1, 0, 0, 0)
upd()
arm("Right", wrist, elbow); bake_visual()
orient_hand("Right", x, y, x.cross(y))
print("DBG1 hand y vs target", round(math.degrees(hand_frame(pb, mw, "Right")[2].angle(y)), 1))
load("bar", ("Right",))
fingers = {b.name: b.matrix_basis.to_quaternion().to_matrix().to_4x4() for b in pb if "RightHand" in b.name and b.name != "mixamorig:RightHand"}
arm("Right", wrist, elbow); bake_visual()
orient_hand("Right", x, y, x.cross(y))
set_basis(fingers)
orient_hand("Right", x, y, x.cross(y))
# the fingers laid on the real tube by measurement (grip_lib's wrap_fist, as the approved grips were made), the thumb's pad on it
_o, _xm, _ym, _zm, _mm = hand_frame(pb, mw, "Right")
_sign = flex_sign(pb, mw, "Right", _zm)
_O = P - dd * GEL_HEAD; _mid = _O + dd * (GEL_HEAD - GEL_TAIL) / 2; _half = (GEL_HEAD + GEL_TAIL) / 2
print("WRAP", wrap_fist(pb, mw, "Right", _mid, dd, 0.019, _sign))
import itertools


def fit_thumb():
    """The thumb's three bones turned (the first freely within a joint's range, the other two flexing) until none of them is inside the tube and the tip lies on it as near as
    the approved bar fist had it: least penetration first, then the least move of the tip."""
    b1, b2, b3 = [pb[f"mixamorig:RightHandThumb{i}"] for i in (1, 2, 3)]
    for b in (b1, b2, b3):
        b.rotation_mode = "XYZ"
    keep = [b.rotation_euler.copy() for b in (b1, b2, b3)]
    upd()
    tip0 = mw @ b3.tail
    best_ = None
    for ax, az, c2 in itertools.product(range(-60, 61, 10), range(-60, 61, 10), range(0, 91, 10)):
        b1.rotation_euler = (R(ax), 0, R(az)); b2.rotation_euler = (R(c2), 0, 0); b3.rotation_euler = (R(c2 * 0.7), 0, 0); upd()
        pen = 0.0
        for b in (b2, b3):
            hd, tl = mw @ b.head, mw @ b.tail
            pen += max(0.0, (0.019 + SKIN + 0.004) - seg_capped(hd, tl, _mid, dd, _half))
        cost = pen * 30 + ((mw @ b3.tail) - tip0).length
        if best_ is None or cost < best_[0]:
            best_ = (cost, ax, az, c2)
    cost, ax, az, c2 = best_
    b1.rotation_euler = (R(ax), 0, R(az)); b2.rotation_euler = (R(c2), 0, 0); b3.rotation_euler = (R(c2 * 0.7), 0, 0); upd()
    return cost


print("THUMBFIT cost", round(fit_thumb(), 4))
fingers = {b.name: b.matrix_basis.to_quaternion().to_matrix().to_4x4() for b in pb if "RightHand" in b.name and b.name != "mixamorig:RightHand"}
print("DBG2 hand y vs target", round(math.degrees(hand_frame(pb, mw, "Right")[2].angle(y)), 1))
unwind_wrist("Right")
print("DBG3 hand y vs target", round(math.degrees(hand_frame(pb, mw, "Right")[2].angle(y)), 1))
# the head looks at the work: yaw then pitch, 40 % on the neck, 60 % on the head
for _ in range(4):
    hm = (mw @ pb["mixamorig:Head"].matrix).to_3x3()
    eye = bone("Head") + (hm @ UP_LOCAL) * EYE_UP + (hm @ FWD_LOCAL) * EYE_AHEAD
    f = (hm @ FWD_LOCAL); want = (P - eye).normalized()
    yaw = math.degrees(math.atan2(want.y, want.x) - math.atan2(f.y, f.x)); yaw = (yaw + 180) % 360 - 180
    for nm, s in (("Neck", 0.4), ("Head", 0.6)):
        turn_world("mixamorig:" + nm, "Z", yaw * s)
    hm = (mw @ pb["mixamorig:Head"].matrix).to_3x3(); f = (hm @ FWD_LOCAL)
    side = f.cross(Vector((0, 0, 1))).normalized()
    pitch = math.degrees(math.asin(max(-1, min(1, want.z))) - math.asin(max(-1, min(1, f.z)))); pitch = max(-55, min(25, pitch))
    for nm, s in (("Neck", 0.4), ("Head", 0.6)):
        b = pb["mixamorig:" + nm]; m = mw @ b.matrix; p = m.translation.copy()
        b.matrix = mw.inverted() @ (Matrix.Translation(p) @ Matrix.Rotation(R(pitch * s), 4, side) @ Matrix.Translation(-p) @ m); upd()
_o, _xm, _ym, _zm, _m = hand_frame(pb, mw, "Right")
_hy = (bone("RightHand") - bone("RightForeArm")).normalized()
print("DBG miss wrist", round((bone("RightHand")-wrist).length,3), "elbow", round((bone("RightForeArm")-elbow).length,3), "yf vs actual", round(math.degrees((bone("RightHand")-bone("RightForeArm")).angle(yf))), "yf vs y", round(math.degrees(yf.angle(y))))
print("DBG right wrist after solve: total", round(math.degrees(_hy.angle(_ym))), "x", round(_hy.dot(_xm), 2), "y", round(_hy.dot(_ym), 2), "z", round(_hy.dot(_zm), 2))
right_arm_row = row_now()
HIPS_HOLD = bone("Hips")
AXIS = Vector((HIPS_HOLD.x, HIPS_HOLD.y, 0.0))

# ---------------------------------------------------------------- the checks
bo_name = "Body"


def body_bvh():
    dg = bpy.context.evaluated_depsgraph_get()
    bo = bpy.data.objects[bo_name].evaluated_get(dg); me = bo.to_mesh()
    t = BVHTree.FromPolygons([bo.matrix_world @ v.co for v in me.vertices], [tuple(pg.vertices) for pg in me.polygons])
    bo.to_mesh_clear()
    return t


RAYS = [Vector((0.3, 0.2, 1)).normalized(), Vector((-0.4, 1, -0.2)).normalized(), Vector((1, -0.5, -0.3)).normalized()]


def inside_count(tree):
    """Arm skin vertices inside the body's skin: odd ray parity in at least two of three directions (the mesh is open at the wrists and the neck, so one ray can lie), more than
    3 mm under the nearest surface, outside the sleeve's seam with the upper arm."""
    pts = skin_points(("Body_Arms",))["Body_Arms"]
    seam = [bone("LeftForeArm"), bone("RightForeArm")]
    out = {"L": 0, "R": 0}; where = Counter()
    for i, v in enumerate(pts):
        if min((v - s).length for s in seam) < 0.11:
            continue
        loc, nor, idx, dist = tree.find_nearest(v)
        if loc is None or dist < 0.003:
            continue
        votes = 0
        for r in RAYS:
            hits = 0; o = v + r * 1e-4
            for _ in range(20):
                hl, hn, hi, hd = tree.ray_cast(o, r)
                if hl is None:
                    break
                hits += 1; o = hl + r * 1e-4
            votes += hits % 2
        if votes >= 2:
            out[ARM_SIDE[i]] += 1; where[ARM_SIDE[i]] += 1
    return out


def angle(a, b):
    return math.degrees(a.angle(b))


def check(label, P_, n_, gel=None, fingers_on=False, self_on=True):
    """One row of the table. Returns (row dict, list of failed columns)."""
    pts = skin_points()
    allp = pts["Body"] + pts["Body_Arms"] + pts["Body_Head"]
    wall = max(-(v - P_).dot(n_) for v in allp) * 1000
    if wall > 0:
        names_ = [(nm, -(v - P_).dot(n_)) for nm, vs in pts.items() for v in vs]
        worst = max(names_, key=lambda t: t[1])
        vv = [v for nm, vs in pts.items() for v in vs][names_.index(worst)]
        print("WALLAT", label, worst[0], round(worst[1] * 1000, 1), min(pb, key=lambda b: ((mw @ b.head).lerp(mw @ b.tail, 0.5) - vv).length).name)
    tree = body_bvh()
    inside = inside_count(tree) if self_on else {"L": 0, "R": 0}
    o, xm, ym, zm, _m = hand_frame(pb, mw, "Right")
    yF = (bone("RightHand") - bone("RightForeArm")).normalized()
    fx, fy, fz = yF.dot(xm), yF.dot(ym), yF.dot(zm)
    flex = abs(math.degrees(math.atan2(fz, fy))); dev_ = abs(math.degrees(math.atan2(fx, fy)))
    o, xl, yl, zl, _m = hand_frame(pb, mw, "Left")
    yFl = (bone("LeftHand") - bone("LeftForeArm")).normalized()
    flex_l = abs(math.degrees(math.atan2(yFl.dot(zl), yFl.dot(yl)))); dev_l = abs(math.degrees(math.atan2(yFl.dot(xl), yFl.dot(yl))))
    twist = max(abs(twist_of("mixamorig:RightArm", "mixamorig:RightForeArm")), abs(twist_of("mixamorig:LeftArm", "mixamorig:LeftForeArm")))
    elbow_r = 180 - angle(bone("RightArm") - bone("RightForeArm"), bone("RightHand") - bone("RightForeArm"))
    elbow_l = 180 - angle(bone("LeftArm") - bone("LeftForeArm"), bone("LeftHand") - bone("LeftForeArm"))
    knees = [180 - angle(bone(s + "UpLeg") - bone(s + "Leg"), bone(s + "Foot") - bone(s + "Leg")) for s in ("Left", "Right")]
    stretch = max(abs(((mw @ b.tail) - (mw @ b.head)).length / REST_LEN[b.name] - 1) for b in pb if REST_LEN[b.name] > 0.02)
    if stretch > 0.02:
        wb = max((b for b in pb if REST_LEN[b.name] > 0.02), key=lambda b: abs(((mw @ b.tail) - (mw @ b.head)).length / REST_LEN[b.name] - 1))
        print('STRETCHAT', label, wb.name, round(((mw @ wb.tail) - (mw @ wb.head)).length, 3), 'rest', round(REST_LEN[wb.name], 3), 'loc', tuple(round(v, 3) for v in wb.location))
    gap = None
    if fingers_on and gel is not None:
        p_, d_, half_ = gel
        g = skin_gaps(pb, mw, "Right", p_, d_, 0.019, half_)
        print('GAPS', label, g)
        vals = [v for k_, v in g.items() if v is not None and k_ not in ('Palm', 'Pinky1', 'Index1', 'Middle1', 'Ring1', 'Thumb1')]
        gap = min(vals) if vals else None
    row = dict(label=label, wall_mm=round(wall, 1), self_L=inside["L"], self_R=inside["R"], flexR=round(flex), devR=round(dev_), flexL=round(flex_l), devL=round(dev_l),
               twist=round(twist), elbowR=round(elbow_r), elbowL=round(elbow_l), kneeL=round(knees[0]), kneeR=round(knees[1]), stretch=round(stretch * 100, 1), gap_mm=gap)
    bad = []
    if wall > 0: bad.append("wall")
    if inside["L"] + inside["R"] > 0: bad.append("self")
    if flex > 30: bad.append("flexR")
    if dev_ > 25: bad.append("devR")
    if flex_l > 30: bad.append("flexL")
    if dev_l > 25: bad.append("devL")
    if twist > 80: bad.append("twist")
    if max(elbow_r, elbow_l) > 140: bad.append("elbow")
    if min(knees) < -2 or max(knees) > 150: bad.append("knee")
    if stretch > 0.02: bad.append("stretch")
    if gap is not None and gap < -2: bad.append("fingers")
    row["FAIL"] = bad
    return row, bad


# ---------------------------------------------------------------- the left hand: on the knee (press), on the ring (pinch, pull)
def solve_left_hand(wrist_l, y_l, z_l, elbow_hint):
    pb["mixamorig:LeftForeArm"].constraints[0].mute = True
    h = pb["mixamorig:LeftHand"]; h.rotation_mode = "QUATERNION"; h.rotation_quaternion = (1, 0, 0, 0)
    for b in pb:
        if "LeftHand" in b.name and b.name != "mixamorig:LeftHand":
            b.rotation_mode = "XYZ"; b.rotation_euler = (0, 0, 0)
    upd()
    arm("Left", wrist_l, elbow_hint); bake_visual()
    x_l = -y_l.cross(z_l)
    orient_hand("Left", x_l, y_l, x_l.cross(y_l))


def left_wrist():
    """The left wrist's flexion and sideways bend (degrees), as the check measures them."""
    o, xl, yl, zl, _m = hand_frame(pb, mw, "Left")
    yFl = (bone("LeftHand") - bone("LeftForeArm")).normalized()
    return abs(math.degrees(math.atan2(yFl.dot(zl), yFl.dot(yl)))), abs(math.degrees(math.atan2(yFl.dot(xl), yFl.dot(yl))))


def left_on_knee(lift):
    """The left palm flat on the raised knee, its fingers turned about the vertical to the way that leaves the wrist least bent (laid along the thigh the wrist bent 34
    degrees sideways)."""
    best_k = None
    for yaw in range(-60, 65, 5):
        apply_row(right_arm_row); mute_ik()
        knee = bone("LeftLeg"); hip = bone("LeftUpLeg")
        rest = knee + Vector((0, 0, 0.14 + lift))
        thigh = (knee - hip); thigh.z = 0; thigh = thigh.normalized() if thigh.length > 1e-3 else Vector((0, -1, 0))
        thigh = Matrix.Rotation(R(yaw), 3, "Z") @ thigh
        yl = (thigh + Vector((0, 0, -0.3))).normalized(); pl = Vector((0, 0, -1)); pl = (pl - yl * pl.dot(yl)).normalized()
        wl = rest - yl * 0.09 - pl * 0.03
        solve_left_hand(wl, yl, pl, bone("LeftArm") + Vector((0.25, 0.05, -0.2)))
        unwind_wrist("Left")
        fl, dv = left_wrist()
        over = max(0.0, fl - 30) + max(0.0, dv - 25)
        if best_k is None or (over, fl + dv) < best_k[0]:
            best_k = ((over, fl + dv), row_now(), yaw, fl, dv)
    print("LEFTKNEE yaw", best_k[2], "flex", round(best_k[3]), "dev", round(best_k[4]))
    apply_row(best_k[1]); mute_ik()
    return best_k[1]


O_GEL = P - dd * GEL_HEAD                       # the model's origin
_hx, _hy, _hz = x, y, x.cross(y)
RING_NORMAL = (-_hy - dd * (-_hy).dot(dd)).normalized()      # the model's +Z is toward the wrist (ItemGrips ToWrist)
RING0 = O_GEL + dd * RING_Y                    # the ring's centre on the gel at the tail
GEL_MID = O_GEL + dd * (GEL_HEAD - GEL_TAIL) / 2
GEL_HALF = (GEL_HEAD + GEL_TAIL) / 2


def left_on_ring(pull, variant, hint=(0.25, 0.0, -0.2)):
    """The left hand's thumb on one face of the ring and its index on the other, from the hand's own side. The hand's attitude is the one of the first (upright) takes,
    which pinched a horizontal ring with a palm turned to it, carried over to this ring's frame: e1 from the ring toward the left shoulder, t along the gel's tail, N across the ring
    (variant: a turn of the hand about the ring's normal, degrees)."""
    apply_row(right_arm_row); mute_ik()
    rc = RING0 - dd * pull
    sh = bone("LeftArm")
    e1 = dd.cross(RING_NORMAL).normalized()
    if (sh - rc).dot(e1) < 0:
        e1 = -e1
    t = -dd
    N = e1.cross(t).normalized()
    rim = rc + e1 * (RING_R_OUT - 0.002)
    top = rim + N * 0.0065; under = rim - N * 0.0065
    turn = Matrix.Rotation(R(variant), 3, N)
    yv = (turn @ (-0.35 * e1 + dd - 0.15 * N)).normalized()
    zv = (turn @ (-1.0 * e1 - 0.25 * N)); zv = (zv - yv * zv.dot(yv)).normalized()
    wrist_l = rim + (turn @ (0.07 * e1 - 0.07 * dd))
    miss = 1
    for it in range(3):
        pb["mixamorig:LeftForeArm"].constraints[0].mute = True
        solve_left_hand(wrist_l, yv, zv, sh + Vector(hint))
        set_basis({n_: m for n_, m in left_fist.items() if "Thumb" not in n_ and "Index" not in n_})
        mt = thumb_to("Left", top)
        mi = index_to("Left", under)
        got = (mw @ pb["mixamorig:LeftHandThumb3"].tail + mw @ pb["mixamorig:LeftHandIndex3"].tail) * 0.5
        wrist_l = wrist_l + (top.lerp(under, 0.5) - got)
        miss = (mt + mi)
    unwind_wrist("Left")
    return row_now(), miss


def index_to(side, target):
    import itertools
    bs = [pb[f"mixamorig:{side}HandIndex{i}"] for i in (1, 2, 3)]
    for b in bs:
        b.rotation_mode = "XYZ"
    best_ = None
    for a, b2, c in itertools.product(range(0, 81, 10), range(0, 91, 10), range(0, 71, 10)):
        bs[0].rotation_euler = (R(a), 0, 0); bs[1].rotation_euler = (R(b2), 0, 0); bs[2].rotation_euler = (R(c), 0, 0); upd()
        dist = ((mw @ bs[2].tail) - target).length
        if best_ is None or dist < best_[0]:
            best_ = (dist, a, b2, c)
    dist, a, b2, c = best_
    bs[0].rotation_euler = (R(a), 0, 0); bs[1].rotation_euler = (R(b2), 0, 0); bs[2].rotation_euler = (R(c), 0, 0); upd()
    return dist


# a closed left fist (the right bar fist's finger turns, mirrored) for the three fingers not pinching
apply_row(right_arm_row)
left_fist = {}
for nm, m in fingers.items():
    q = m.to_quaternion()
    left_fist[nm.replace("Right", "Left")] = Quaternion((q.w, q.x * MIRROR[0], q.y * MIRROR[1], q.z * MIRROR[2])).to_matrix().to_4x4()

TAKES = {}
# press: the left hand flat on the raised knee, the least lift that leaves no arm skin inside the body
for lift in [i * 0.005 for i in range(0, 17)]:
    TAKES["gel_press"] = left_on_knee(lift)
    tree = body_bvh(); ins = inside_count(tree)
    if ins["L"] == 0:
        print("LEFTKNEE lift", round(lift * 1000), "mm")
        break
TAKES["gel_press"] = TAKES["gel_press"]
apply_row(TAKES["gel_press"]); unwind_wrist("Left") if False else None
def left_cost(rowv, miss):
    apply_row(rowv); mute_ik()
    ins = inside_count(body_bvh())
    yFl = (bone("LeftHand") - bone("LeftForeArm")).normalized()
    elbow_l = 180 - angle(bone("LeftArm") - bone("LeftForeArm"), bone("LeftHand") - bone("LeftForeArm"))
    o_, xl_, yl_, zl_, _m_ = hand_frame(pb, mw, "Left")
    fl = abs(math.degrees(math.atan2(yFl.dot(zl_), yFl.dot(yl_)))); dv = abs(math.degrees(math.atan2(yFl.dot(xl_), yFl.dot(yl_))))
    c = miss * 100 + (ins["L"] + ins["R"]) * 0.1 + max(0, elbow_l - 125) * 0.2 + max(0, fl - 30) * 0.5 + max(0, dv - 25) * 0.5
    tw = abs(twist_of("mixamorig:LeftArm", "mixamorig:LeftForeArm"))
    c += max(0, tw - 70) * 0.5
    ok = ins["L"] + ins["R"] == 0 and elbow_l <= 138 and tw <= 78 and fl <= 30 and dv <= 25
    return c, ok


HINTS = [(0.25, 0.0, -0.2), (0.3, -0.1, -0.3), (0.15, 0.15, -0.3), (0.3, 0.1, -0.1), (0.2, -0.25, -0.25), (0.1, 0.25, -0.35), (0.4, 0.0, -0.4), (0.35, 0.2, -0.2)]
VARIANTS = (0, 25, -25, 50, -50)
if os.environ.get("GEL_FAST"):
    VARIANTS = (25,); HINTS = HINTS[6:7]


def best_left(pull, combos=None):
    bestt = None
    for variant, hint in (combos or [(v_, h_) for v_ in VARIANTS for h_ in HINTS]):
        rowv, miss = left_on_ring(pull, variant, hint)
        c, ok = left_cost(rowv, miss)
        if bestt is None or (ok, -c) > (bestt[3], -bestt[0]):
            bestt = (c, rowv, miss, ok, variant, hint)
        if ok and miss < 0.006:
            break
    return bestt


bt = best_left(0.0)
TAKES["gel_pinch"] = bt[1]
print("PINCH gel_pinch variant", bt[4], "hint", bt[5], "tip miss mm", round(bt[2] * 1000, 1), "ok", bt[3])
PULL_USED = None
for pull_try in sorted({PULL, 0.08, 0.06, 0.04, 0.03}, reverse=True):
    cand = best_left(pull_try, [(bt[4], bt[5])])
    if cand[3]:
        PULL_USED, bpull = pull_try, cand
        break
if PULL_USED is None:
    PULL_USED = 0.03
    bpull = best_left(PULL_USED)
TAKES["gel_pull"] = bpull[1]
print("PINCH gel_pull", PULL_USED, "variant", bpull[4], "hint", bpull[5], "tip miss mm", round(bpull[2] * 1000, 1), "ok", bpull[3])
PULL = PULL_USED

# ---------------------------------------------------------------- the clip rows
def hang_arms(forward=0.30, lateral=0.17, down=0.16, elbow_down=0.30):
    """The clip's arms, in all of it: relaxed and in front of the chest, the elbows bent about 90 degrees and the hands before the belly (the survivor's idle arms hang straight
    down, which in a kneel is through the thighs and the hips; they sank into the back and hips on the rise). Solved once on the hold's chest and kept as local turns, so they
    stay before the chest whatever the trunk does."""
    apply_row(TAKES["gel_press"]); mute_ik()
    for b_ in pb:
        if is_arm(b_.name):
            b_.rotation_mode = "QUATERNION"; b_.rotation_quaternion = (1, 0, 0, 0)
    upd()
    c = bone("Spine2")
    fwd = Vector((-math.sin(R(TWIST)), -math.cos(R(TWIST)), 0.0))        # the trunk's forward (the trunk is turned toward the wall, to the right)
    left = Vector((-fwd.y, fwd.x, 0.0)) * -1.0
    left = Vector((fwd.y * -1.0, fwd.x, 0.0))
    for side, sgn in (("Left", 1.0), ("Right", -1.0)):
        wrist_ = c + fwd * forward + left * (sgn * lateral) + Vector((0, 0, -down))
        elbow_ = c + left * (sgn * 0.26) + Vector((0, 0, -elbow_down)) + fwd * 0.02
        pb[f"mixamorig:{side}ForeArm"].constraints[0].mute = True
        arm(side, wrist_, elbow_)
        print('HANGPOS', side, 'chest', tuple(round(v, 2) for v in c), 'shoulder', tuple(round(v, 2) for v in bone(side + 'Arm')), 'wrist target', tuple(round(v, 2) for v in wrist_), 'left', tuple(round(v, 2) for v in left), 'fwd', tuple(round(v, 2) for v in fwd))
        print('HANGARM', side, 'target from shoulder', round((wrist_ - bone(side + 'Arm')).length, 3), 'got', round((bone(side + 'Hand') - bone(side + 'Arm')).length, 3), 'elbow bend', round(180 - angle(bone(side + 'Arm') - bone(side + 'ForeArm'), bone(side + 'Hand') - bone(side + 'ForeArm'))))
    bake_visual()
    for side in ("Left", "Right"):
        for f in ("Index", "Middle", "Ring", "Pinky"):
            pass
        curl(side, {"Index": (15, 15, 10), "Middle": (20, 20, 10), "Ring": (25, 20, 10), "Pinky": (30, 20, 10), "Thumb": (0, 0, 0)})
        unwind_wrist(side)
    mute_ik()
    r = row_now()
    return {k_: r[k_] for k_ in idle_arms}


def blend_arm_rows(a, b, t):
    return blend_arms(a, b, t)


def ease(t):
    return t * t * (3 - 2 * t)


def down_row(s):
    a = int(math.floor(s)); b = min(a + 1, DOWN_LAST)
    return blend(down[a], down[b], s - a)


def build_rows(hanging, lock=True, hanging_after=None):
    hold_clip = with_arms(TAKES["gel_press"], hanging)       # the press row with hanging arms: the clip's hold
    out = []
    for k in range(TOTAL + 1):
        if k <= DOWN_FRAMES:
            s_ = DOWN_FIRST + (DOWN_LAST - DOWN_FIRST) * k / DOWN_FRAMES
            row = down_row(s_)
            t = ease(max(0.0, (k - (DOWN_FRAMES - SEAM_DOWN)) / SEAM_DOWN))
            row = blend(row, hold_clip, t)
        elif k < RISE_AT:
            row = hold_clip
        else:
            f = RISE_FIRST + (k - RISE_AT)
            t = ease(min(1.0, (k - RISE_AT) / SEAM_RISE))
            row = blend(hold_clip, rise[f], t)
        row = with_arms(row, hanging if (k < RISE_AT or hanging_after is None) else hanging_after)
        out.append(lock_left_foot(row, PF) if lock else row)
    return out


ARMS_SHOWN = [k for k in range(0, TOTAL + 1, 3) if k <= 14 or k >= RISE_AT - 1]     # the frames whose arms are the clip's (the takes hold the arms from there to the rise)
best_h = None
SAMPLE_K = [k for k in (0, 9, 14, 48, 57, 72) if k in ARMS_SHOWN or True]
HANG_GRID = [(f_, l_, d_, e_) for d_ in (0.02, 0.10) for f_ in (0.30, 0.38) for l_ in (0.17, 0.24) for e_ in (0.18, 0.26)]
for h_fwd, h_lat, h_dn, h_eld in HANG_GRID:
    hanging_try = hang_arms(h_fwd, h_lat, h_dn, h_eld)
    trial = build_rows(hanging_try, lock=False)
    bad_ = 0
    for k in SAMPLE_K:
        apply_row(trial[k]); mute_ik()
        c_ = inside_count(body_bvh()); bad_ += c_["L"] + c_["R"]
        pts_ = skin_points(); bad_ += 1000 * (max(-(v - P).dot(n) for v in pts_["Body_Arms"]) > 0)
    print("HANG", (h_fwd, h_lat, h_dn, h_eld), "arm vertices inside / past the wall over", len(ARMS_SHOWN), "frames:", bad_)
    if best_h is None or bad_ < best_h[0]:
        best_h = (bad_, hanging_try)
    if bad_ == 0:
        break
hanging0 = best_h[1]


def flexed(arms, angle, bones=("RightForeArm",)):
    out = dict(arms)
    for bn in bones:
        key = "mixamorig:" + bn
        loc, q = out[key]
        out[key] = (loc, q @ Quaternion((1, 0, 0), R(angle)))
    return out


def arms_count(arms, frames):
    trial = build_rows(arms, lock=False)
    tot = 0
    for k in frames:
        apply_row(trial[k]); mute_ik()
        c_ = inside_count(body_bvh()); tot += c_["L"] + c_["R"]
    return tot


# the arms of the descent and of the rise may each need the elbow a little more or less bent (the right forearm meets the thigh or the belly as the trunk leans)
FR_DOWN = [k for k in range(0, TOTAL + 1, 3) if k <= 21]
FR_RISE = [k for k in range(0, TOTAL + 1, 3) if k >= RISE_AT - 1]
def abducted(arms, alpha):
    """The right upper arm turned out (to the right) about the world's forward axis by alpha degrees."""
    apply_row(with_arms(TAKES["gel_press"], arms)); mute_ik()
    bn = pb["mixamorig:RightArm"]; m = mw @ bn.matrix; p_ = m.translation.copy()
    bn.matrix = mw.inverted() @ (Matrix.Translation(p_) @ Matrix.Rotation(R(-alpha), 4, "Y") @ Matrix.Translation(-p_) @ m); upd()
    r = row_now()
    return {k_: r[k_] for k_ in arms}


def game_arms(k, rowk, hang):
    tk_ = k / FPS
    up_ = min(max((tk_ - (DOWN_FRAMES / FPS - 0.15)) / 0.15, 0.0), 1.0)
    dn_ = min(max((RISE_AT / FPS + 0.25 - tk_) / 0.25, 0.0), 1.0)
    w_ = ease(min(up_, dn_))
    return blend_arms(with_arms(rowk, hang), TAKES["gel_press" if k < RISE_AT else "gel_pull"], w_)      # the arms as the game blends the takes over the clip's (GelPlaceRules.ArmsUp)


def arms_cost(arms, frames):
    trial = build_rows(arms, lock=False)
    tot = 0
    for k in frames:
        apply_row(with_arms(trial[k], game_arms(k, trial[k], arms))); mute_ik()
        c_ = inside_count(body_bvh()); tot += c_["L"] + c_["R"]
        tot += 1000 * (max(-(v - P).dot(n) for v in skin_points(("Body_Arms",))["Body_Arms"]) > 0)
    return tot


def fisted(arms):
    """The right hand and fingers as the press holds the tube: on the way down the fist already carries the gel, so the fade to the press only moves shoulder and elbow
    (with the open hanging hand the fade turned the fingers out through the wall, up to 33 mm at frames 17-20)."""
    out = dict(arms)
    for k_ in out:
        if "RightHand" in k_:
            out[k_] = TAKES["gel_press"][k_]
    return out


FR_DOWN = sorted(set(FR_DOWN) | set(range(12, DOWN_FRAMES + 1)))
adjust = {}
chosen = {}
for name_, frames_ in (("down", FR_DOWN), ("rise", FR_RISE)):
    best_a = None
    combos_ = ([(-18, 15), (-16, 15), (-20, 15), (-18, 12), (-18, 20), (-16, 20), (-20, 12), (-18, 10), (-18, 5), (-18, -10), (-14, -10), (-18, -5), (-10, -10), (-6, -10), (-18, -20), (-14, -20), (-18, 0), (-14, 5), (-22, -5), (-22, 0), (-10, 10)] if name_ == "down" else [(-6, 6), (-6, 7), (-7, 6), (-6, 5), (-7, 8), (-5, 5)])
    for alpha_, ang_ in combos_:
        h0_ = fisted(hanging0) if name_ == "down" else hanging0
        base_ = abducted(h0_, alpha_) if alpha_ else h0_
        cand_ = flexed(base_, ang_)
        tot_ = arms_cost(cand_, frames_)
        print("HANGADJ", name_, "abduct", alpha_, "flex", ang_, tot_)
        if best_a is None or tot_ < best_a[0]:
            best_a = (tot_, cand_, alpha_, ang_)
        if tot_ == 0:
            break
    chosen[name_] = best_a
hanging_down, hanging_rise = chosen["down"][1], chosen["rise"][1]
adjust = {k_: (v_[2], v_[3], v_[0]) for k_, v_ in chosen.items()}
print("HANGCHOSEN", adjust)
hanging = hanging0
rows = build_rows(hanging_down, hanging_after=hanging_rise)

# ---------------------------------------------------------------- the table
table = []
fails = []
mute_ik()
Pn = (P, n)
for name in ("gel_press", "gel_pinch", "gel_pull"):
    apply_row(TAKES[name]); mute_ik()
    r, bad = check(name, P, n, gel=(GEL_MID, dd, GEL_HALF), fingers_on=True)
    table.append(r); fails += [(name, b) for b in bad]
for k in sorted(set(range(0, TOTAL + 1, 3)) | set(range(12, 25))):
    apply_row(game_arms(k, rows[k], hanging_down if k < RISE_AT else hanging_rise)); mute_ik()
    r, bad = check(f"clip{k:02d}", P, n)
    table.append(r); fails += [(f"clip{k:02d}", b) for b in bad]
if os.environ.get("GEL_PROBE"):
    for k in range(14, 23):
        for w_ in (0.0, 0.25, 0.5, 0.75, 1.0):
            apply_row(blend_arms(with_arms(rows[k], hanging_down), TAKES["gel_press"], w_)); mute_ik()
            pts_ = skin_points(("Body_Arms",))["Body_Arms"]
            wv = max(pts_, key=lambda v: -(v - P).dot(n))
            print("PROBE", k, w_, round(-(wv - P).dot(n) * 1000, 1), "hipsZ", round(bone("Hips").z, 3), "wristR_to_wall", round(-(bone("RightHand") - P).dot(n) * 1000, 1))
cols = ["label", "wall_mm", "self_L", "self_R", "flexR", "devR", "flexL", "devL", "twist", "elbowR", "elbowL", "kneeL", "kneeR", "stretch", "gap_mm", "FAIL"]
print("CHECK " + " ".join(f"{c:>8}" for c in cols))
for r in table:
    print("CHECK " + " ".join(f"{str(r[c]):>8}" for c in cols))
print("FAILS", fails)

# ---------------------------------------------------------------- the numbers for the game
def body_frame(v):
    return [-(v.y), v.x]       # forward (-Y), left (+X) of the rig


apply_row(rows[DOWN_FRAMES + 3]); hold_hips = bone("Hips")
path = []
for k, row in enumerate(rows):
    apply_row(row); hh = bone("Hips") - hold_hips
    path.append([round(-hh.y, 4), round(hh.x, 4)])
apply_row(TAKES["gel_press"]); mute_ik()
hm = (mw @ pb["mixamorig:Head"].matrix).to_3x3()
EYE = bone("Head") + (hm @ UP_LOCAL) * EYE_UP + (hm @ FWD_LOCAL) * EYE_AHEAD
look = (hm @ FWD_LOCAL)
bodyf = Vector((0, -1, 0))
def yaw_pitch(v):
    yaw = math.degrees(math.atan2(-(v.x), -(v.y))); pitch = math.degrees(math.asin(v.normalized().z))   # right of the body's forward positive; up positive
    return round(yaw, 1), round(pitch, 1)
view = {}
for name in ("gel_press", "gel_pinch", "gel_pull"):
    apply_row(TAKES[name]); mute_ik()
    rc = RING0 - dd * (PULL if name == "gel_pull" else 0.0)
    pts_ = {"nozzle": P, "ring": rc, "leftHand": bone("LeftHand"), "rightHand": bone("RightHand")}
    view[name] = {k_: yaw_pitch(v_ - EYE) + (round((v_ - EYE).length, 3),) for k_, v_ in pts_.items()}
apply_row(TAKES["gel_press"]); mute_ik()
info = dict(axis=list(AXIS), floor=FLOOR, point=list(P), n=list(n), d=list(dd), tilt=tilt, stand_axis_to_wall=float((AXIS - P).dot(n)), stand_hips_to_wall=float((hold_hips - P).dot(n)),
            nozzle_vs_axis=[float(-(P - hold_hips).y), float((P - hold_hips).x), float(P.z - FLOOR)], eye=list(EYE), eye_over_floor=float(EYE.z - FLOOR), eye_to_wall=float((EYE - P).dot(n)),
            look_yaw_pitch=yaw_pitch(look), total=TOTAL / FPS, down=DOWN_FRAMES / FPS, rise_at=RISE_AT / FPS, path=path, view=view, wall_phi=PHI, twist=TWIST, pull=PULL,
            table=table, fails=fails)
print("INFO", json.dumps({k_: v_ for k_, v_ in info.items() if k_ not in ("path", "table")}))
json.dump(info, open(OUT + "/gel_side.json", "w"), indent=0, default=str)
json.dump({n_: {"loc": list(v_[0]), "quat": list(v_[1])} for n_, v_ in TAKES["gel_press"].items()}, open(OUT + "/gel_side_hold.json", "w"))

# ---------------------------------------------------------------- drafts
wallmat = mat("draftwall", (0.55, 0.57, 0.6, 1)); gelmat = mat("draftgel", (0.85, 0.35, 0.1, 1))
bpy.ops.mesh.primitive_cube_add(size=1); wall = bpy.context.active_object; wall.name = "DRAFT_Wall"
wall.scale = (4.0, 0.1, 3.0); wall.rotation_euler = (0, 0, math.atan2(n.y, n.x) - math.pi / 2)
wall.location = P - n * 0.05 + Vector((0, 0, 1.5 - H)); wall.data.materials.append(wallmat)
bpy.ops.mesh.primitive_plane_add(size=6); fl = bpy.context.active_object; fl.location = (0, 0, FLOOR); fl.data.materials.append(wallmat)
scene.render.engine = "BLENDER_WORKBENCH"; scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "MATERIAL"
scene.render.resolution_x = scene.render.resolution_y = 900
bpy.data.objects["Body_Head"].hide_render = False
for o in ("Body", "Body_Arms", "Body_Head"):
    bpy.data.objects[o].hide_render = False
mid = Vector((S.x, S.y, FLOOR + 0.6)); right_of_wall = along.cross(Vector((0, 0, 1)))
views = {"side": (mid + along * 3.9 + n * 0.45 + Vector((0, 0, 0.6)), mid), "back": (mid - along * 2.7 + n * 2.4 + Vector((0, 0, 1.8)), mid),
         "top": (mid + Vector((0, 0, 4.5)) + n * 0.01, mid), "through": (mid - n * 3.6 + along * 0.9 + Vector((0, 0, 0.45)), mid),
         "hands": (P + n * 0.9 + along * 0.5 + Vector((0, 0, 0.5)), P + n * 0.15)}
for name in ("gel_press", "gel_pinch", "gel_pull"):
    apply_row(TAKES[name]); mute_ik()
    for o in [o for o in bpy.data.objects if o.name.startswith("DRAFT_Gel") or o.name.startswith("DRAFT_Ring")]:
        bpy.data.objects.remove(o)
    add_cylinder("DRAFT_Gel", GEL_MID, dd, 0.019, GEL_HEAD + GEL_TAIL, gelmat)
    rcen = RING0 - dd * (PULL if name == "gel_pull" else 0.0)
    bpy.ops.mesh.primitive_torus_add(major_radius=RING_R_OUT - 0.0011, minor_radius=0.0011, location=rcen, major_segments=32, minor_segments=8)
    ring_o = bpy.context.active_object; ring_o.name = "DRAFT_Ring"; ring_o.rotation_mode = "QUATERNION"; ring_o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(RING_NORMAL)
    ring_o.data.materials.append(gelmat)
    tags = views if name == "gel_press" else {"hands": views["hands"], "side": views["side"]}
    for tag, (frm, at) in tags.items():
        wall.hide_render = tag == "through"
        cam = look_at_camera("DRAFT_" + tag, at, frm, lens=50); scene.camera = cam
        scene.render.filepath = os.path.join(OUT, "drafts", f"{name}_{tag}.png"); bpy.ops.render.render(write_still=True)
    wall.hide_render = False
    bpy.data.objects["Body_Head"].hide_render = True
    scene.render.resolution_x, scene.render.resolution_y = 960, 540
    cam = look_at_camera("DRAFT_own", EYE + look, EYE, lens=50)
    cam.data.sensor_fit = "VERTICAL"; cam.data.angle = R(60); cam.data.clip_start = 0.01
    # the view the game gives (the look assist): from the body's forward turned by the numbers in gel_side.json
    scene.camera = cam; scene.render.filepath = os.path.join(OUT, "drafts", f"{name}_own.png"); bpy.ops.render.render(write_still=True)
    bpy.data.objects["Body_Head"].hide_render = False
    scene.render.resolution_x = scene.render.resolution_y = 900
for o in [o for o in bpy.data.objects if o.name.startswith("DRAFT_")]:
    bpy.data.objects.remove(o)
for o in ("Body", "Body_Arms", "Body_Head"):
    bpy.data.objects[o].hide_render = False

if fails and not FORCE:
    print("NOT EXPORTED: a check failed")
    raise SystemExit(2)
if MODE != "final":
    raise SystemExit(0)

# ---------------------------------------------------------------- the takes and the clip
for b in pb:
    for c in list(b.constraints):
        c.mute = True
for name in ("gel_press", "gel_pinch", "gel_pull"):
    # The last take's action is still on the rig: evaluated on the update, it would put its pose back over this one (all three takes came out the press).
    rig.animation_data.action = None
    apply_row(TAKES[name]); mute_ik()
    make_action(name)
rig.animation_data.action = None
act = bpy.data.actions.get("GelKneel")
if act:
    bpy.data.actions.remove(act)
act = bpy.data.actions.new("GelKneel"); act.use_fake_user = True
rig.animation_data.action = act
for i, row in enumerate(rows):
    apply_row(row)
    for b in pb:
        b.keyframe_insert("rotation_quaternion", frame=i + 1); b.keyframe_insert("location", frame=i + 1)
bpy.ops.object.select_all(action="DESELECT"); rig.select_set(True); bpy.context.view_layer.objects.active = rig
for bp in pb:
    bp.rotation_mode = "QUATERNION"; bp.rotation_quaternion = (1, 0, 0, 0); bp.location = (0, 0, 0)
    bp.keyframe_insert("rotation_quaternion", frame=0)
    if bp.parent is None:
        bp.keyframe_insert("location", frame=0)
scene.frame_start, scene.frame_end = 1, len(rows); scene.frame_set(0)
bpy.ops.export_scene.fbx(filepath=OUT + "/GelKneel.fbx", use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False, bake_anim=True, bake_anim_use_nla_strips=False,
                         bake_anim_use_all_actions=False, bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True, apply_scale_options="FBX_SCALE_ALL", bake_anim_simplify_factor=0.0)
ad = rig.animation_data; ad.action = None
for t in list(ad.nla_tracks):
    ad.nla_tracks.remove(t)
for name in ("gel_press", "gel_pinch", "gel_pull"):
    t = ad.nla_tracks.new(); t.name = "ArmPose_" + name
    st = t.strips.new("ArmPose_" + name, 1, bpy.data.actions["ArmPose_" + name]); st.action_frame_start, st.action_frame_end = 1, 2; st.frame_end = 2
apply_row(TAKES["gel_pull"])
bpy.ops.export_scene.fbx(filepath=OUT + "/GelPoses.fbx", use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True,
                         bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, apply_scale_options="FBX_SCALE_ALL", bake_anim_simplify_factor=0.0)
for t in list(ad.nla_tracks):
    ad.nla_tracks.remove(t)
bpy.ops.wm.save_as_mainfile(filepath=OUT + "/FP_Body_gel.blend")
print("EXPORTED")
