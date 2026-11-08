# Drafts of the body's hold pose for sticking a breach gel (D-082), for the user to look at before anything goes into the game:
#   blender -b ~/Downloads/3d準備/FP_Body_gel.blend --python tools/blender/gel_kneel_drafts.py -- <out dir> <A|B>
#   A  side-on kneel: "Pistol Kneeling Idle" (right knee down, left knee up), the wall on the body's right, turned GEL_PHI degrees toward the front, the trunk
#      turned GEL_TWIST degrees toward it; the raised left leg runs along the wall, not into it.
#   B  both knees: the same kneel with the left leg given the right leg's (mirrored) turn, square to the wall.
# The right fist keeps the approved bar grip (the gel's axis leaves the fist on the little finger's side, square to the forearm), so the forearm lies along
# the wall and the wrist stays straight: the solver below looks for the forearm's turn about the gel's axis and the body's place that let the upper arm
# reach the elbow with the wrist unbent. The left hand rests on the left knee (A) or thigh (B), flat.
# It prints the checks and renders side, top, back, through-the-wall and first-person drafts:
#   WALL   the deepest skin vertex past the wall's face (must be <= 0)
#   SELF   arm and hand vertices inside the body's skin (count, deepest)
#   JOINT  wrist bend, elbow bend, both knees
import bpy, json, math, os, sys
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
OUT, VARIANT = argv[0], argv[1]
os.makedirs(OUT, exist_ok=True)
HERE = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("--python") + 1]))
ns = globals()
exec(bpy.data.texts["sv_pose_lib"].as_string(), ns)
exec(bpy.data.texts["sv_pose_lib2"].as_string().replace("import json", ""), ns)
exec(open(os.path.join(HERE, "grip_lib.py")).read(), ns)
exec(open(os.path.join(HERE, "gel_kneel_lib.py")).read(), ns)
rig = bpy.data.objects["Survivor_Rig"]; pb = rig.pose.bones; mw = rig.matrix_world
if rig.animation_data is not None:
    rig.animation_data.action = None

R = math.radians
H = float(os.environ.get("GEL_STICK", "0.85"))
PHI = float(os.environ.get("GEL_PHI", "30"))
TWIST = float(os.environ.get("GEL_TWIST", "20"))
GEL_HEAD, GEL_TAIL = 0.0919, 0.0646
GC = Vector((0.0, 0.1223, 0.028))
EYE_UP, EYE_AHEAD = 0.09, 0.11
IDLE = os.path.expanduser("~/Downloads/Pistol Kneeling Idle.fbx")
MIRROR = (1.0, -1.0, -1.0)

for o in bpy.data.objects:
    if o.type == "MESH" and o.name not in ("Body", "Body_Arms", "Body_Head"):
        o.hide_render = True
bpy.data.objects["Body_Head"].hide_render = False


def mat(name, rgba):
    m = bpy.data.materials.new(name); m.use_nodes = True
    next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs[0].default_value = rgba
    m.diffuse_color = rgba      # what the workbench draws
    return m


# ---------------------------------------------------------------- the body
reset_all(); mute_ik()
H0 = pb["mixamorig:Head"].matrix.to_3x3().copy()
FWD_LOCAL = H0.inverted() @ Vector((0, -1, 0)); UP_LOCAL = H0.inverted() @ Vector((0, 0, 1))
row = grab(IDLE, [60])[60]
for side in ("Left", "Right"):      # grab() takes every constraint off; the arms' IK (sv_pose_lib's arm()) comes back as the file had it
    c = pb[f"mixamorig:{side}ForeArm"].constraints.new("IK"); c.name = "IK"
    c.target = bpy.data.objects["SV_IK_" + side[0]]; c.pole_target = bpy.data.objects["SV_Pole_" + side[0]]; c.chain_count = 2; c.mute = True
if VARIANT == "B":
    for n in ("UpLeg", "Leg", "Foot", "ToeBase"):
        loc, q = row["mixamorig:Right" + n]
        row["mixamorig:Left" + n] = (row["mixamorig:Left" + n][0], Quaternion((q.w, q.x * MIRROR[0], q.y * MIRROR[1], q.z * MIRROR[2])))
apply_row(row); mute_ik()
for b in pb:
    if "Arm" in b.name or "Hand" in b.name or "Shoulder" in b.name:
        b.rotation_mode = "QUATERNION"; b.rotation_quaternion = (1, 0, 0, 0)
upd()


def turn_world(name, axis, degrees):
    b = pb[name]; m = mw @ b.matrix; p = m.translation.copy()
    b.matrix = mw.inverted() @ (Matrix.Translation(p) @ Matrix.Rotation(R(degrees), 4, axis) @ Matrix.Translation(-p) @ m); upd()


def twist_of(parent, child):
    """The child's turn about its own bone axis (y) against the parent's frame, degrees (swing-twist split)."""
    q = ((mw @ pb[parent].matrix).to_quaternion().inverted() @ (mw @ pb[child].matrix).to_quaternion())
    t = Quaternion((q.w, 0, q.y, 0)); t.normalize()
    a = 2 * math.degrees(math.atan2(t.y, t.w)); return (a + 180) % 360 - 180


def unwind_wrist(side):
    """Moves the hand's turn about the forearm into the forearm (pronation), which is where the body turns: the hand's world pose is kept."""
    fa_n, h_n = f"mixamorig:{side}ForeArm", f"mixamorig:{side}Hand"
    keep = mw @ pb[h_n].matrix
    t = twist_of(fa_n, h_n)
    b = pb[fa_n]; m = mw @ b.matrix; axis = (m.to_3x3() @ Vector((0, 1, 0))).normalized(); p = m.translation.copy()
    b.matrix = mw.inverted() @ (Matrix.Translation(p) @ Matrix.Rotation(R(t), 4, axis) @ Matrix.Translation(-p) @ m); upd()
    pb[h_n].matrix = mw.inverted() @ keep; upd()


def skin_points(names=("Body", "Body_Arms", "Body_Head")):
    dg = bpy.context.evaluated_depsgraph_get(); pts = {}
    for n in names:
        o = bpy.data.objects[n].evaluated_get(dg); me = o.to_mesh()
        pts[n] = [o.matrix_world @ v.co for v in me.vertices]
        o.to_mesh_clear()
    return pts


FLOOR = min(p.z for p in skin_points(("Body",))["Body"])
# the wall: on the body's right (-X) for A, turned PHI toward the front (-Y); square in front for B. n points from the wall toward the body.
if VARIANT == "A":
    n = Vector((math.cos(R(PHI)), math.sin(R(PHI)), 0.0))
    for s in ("Spine", "Spine1", "Spine2"):
        turn_world("mixamorig:" + s, "Z", -TWIST / 3.0)
else:
    n = Vector((0.0, 1.0, 0.0))
d = -n   # the gel's axis toward the nozzle: into the wall

S = bone("RightArm")
ua = (bone("RightForeArm") - bone("RightArm")).length
fa = (bone("RightHand") - bone("RightForeArm")).length


def hand_axes(d, roll):
    p = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    a = (p - d * p.dot(d)).normalized(); b = d.cross(a)
    y = d * -0.1203 + (a * math.cos(R(roll)) + b * math.sin(R(roll))) * 0.9927
    x = (-(d + 0.1203 * y) / 0.9927).normalized()
    return x, y, x.cross(y)


# search: the point's place along the wall (ahead of the shoulder, u) and the wall's distance (w); the fist's turn about the gel's axis (roll); the elbow then
# sits a forearm back from the wrist along the hand (the wrist unbent), and the upper arm must reach it.
along = Vector((0, 0, 1)).cross(n).normalized()
if along.dot(Vector((0, -1, 0))) < 0:
    along = -along
# the nearest the wall may come: the body without its arms (legs, trunk, head) stays 2 cm off its face
torso = [v for v in skin_points(("Body", "Body_Head"))["Body"] + skin_points(("Body_Head",))["Body_Head"] if (v - S).length > 0.12 or v.z < S.z - 0.25]
W_MIN = max((v - S).dot(-n) for v in torso) + 0.02
print(f"CLEAR the body reaches {W_MIN - 0.02:.2f} m past the right shoulder toward the wall")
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
                dd = (-n * math.cos(R(tilt)) + lean * math.sin(R(tilt))).normalized()     # the gel's axis, tilted off the wall's normal
                centre = P - dd * GEL_HEAD
                for roll in range(0, 360, 15):
                    x, y, palm = hand_axes(dd, roll)
                    wrist = centre - (y * GC.y + palm * GC.z)
                    for dev in (-20, -10, 0, 10, 20):      # the wrist bent sideways (radial / ulnar), within an easy range
                        yf = Matrix.Rotation(R(dev), 3, palm) @ y
                        elbow = wrist - yf * fa
                        if (elbow - P).dot(n) < 0.08 or (wrist - P).dot(n) < 0.06:
                            continue      # the forearm's skin (about 0.045 m round the bone) stays off the wall
                        err = abs((elbow - S).length - ua)
                        if err > 0.01:
                            continue
                        bend = 180 - math.degrees((S - elbow).angle(wrist - elbow))
                        lift = elbow.z - (S.z - 0.10)          # the elbow higher than 10 cm under the shoulder looks strained
                        cost = -w * 4 + max(0, lift) * 6 + max(0, bend - 70) * 0.01 + max(0, 15 - bend) * 0.01 + abs(u) * 0.5 + tilt * 0.004 + abs(dev) * 0.004
                        if best is None or cost < best[0]:
                            best = (cost, w, u, roll, P.copy(), wrist.copy(), elbow.copy(), err, dd.copy(), tilt, dev, yf.copy())
cost, w, u, roll, P, wrist, elbow, err, d, tilt, dev, yf = best
print(f"SOLVE variant {VARIANT} H {H} phi {PHI} twist {TWIST}: wall {w:.2f} m from the shoulder, point {u:+.2f} along, gel tilted {tilt} deg off the normal, roll {roll}, wrist sideways {dev} deg, upper arm miss {err*1000:.0f} mm")
x, y, palm = hand_axes(d, roll)
arm("Right", wrist, elbow); bake_visual()
for _ in range(3):
    o, xm, ym, zm, _m = hand_frame(pb, mw, "Right")
    F = Matrix((xm, ym, zm)).transposed(); Dm = Matrix((x, y, x.cross(y))).transposed()
    hb = pb["mixamorig:RightHand"]; cur = mw @ hb.matrix
    hb.matrix = mw.inverted() @ (Matrix.Translation(cur.translation) @ ((Dm @ F.inverted()) @ cur.to_3x3()).to_4x4()); upd()
load("bar", ("Right",))
# keep the arm just solved: load() wrote the bar take's arm too, so put the arm back and only keep its fingers
fingers = {b.name: b.matrix_basis.to_quaternion().to_matrix().to_4x4() for b in pb if "RightHand" in b.name and b.name != "mixamorig:RightHand"}   # turns only
arm("Right", wrist, elbow); bake_visual()
for _ in range(3):
    o, xm, ym, zm, _m = hand_frame(pb, mw, "Right")
    F = Matrix((xm, ym, zm)).transposed(); Dm = Matrix((x, y, x.cross(y))).transposed()
    hb = pb["mixamorig:RightHand"]; cur = mw @ hb.matrix
    hb.matrix = mw.inverted() @ (Matrix.Translation(cur.translation) @ ((Dm @ F.inverted()) @ cur.to_3x3()).to_4x4()); upd()
set_basis(fingers)
unwind_wrist("Right")

# the left hand flat on the raised knee (A) or the left thigh (B), fingers forward along the thigh, elbow out
knee = bone("LeftLeg"); hip = bone("LeftUpLeg")
rest = knee + Vector((0, 0, 0.14)) if VARIANT == "A" else hip.lerp(knee, 0.75) + Vector((0, 0, 0.15))
thigh = (knee - hip); thigh.z = 0; thigh = thigh.normalized() if thigh.length > 1e-3 else Vector((0, -1, 0))
yl = (thigh + Vector((0, 0, -0.3))).normalized(); pl = Vector((0, 0, -1)); pl = (pl - yl * pl.dot(yl)).normalized(); xl = -yl.cross(pl)   # a left hand's index lies on the other side
wl = rest - yl * 0.09 - pl * 0.03
arm("Left", wl, bone("LeftArm") + Vector((0.25, 0.05, -0.2))); bake_visual()
for _ in range(3):
    o, xm, ym, zm, _m = hand_frame(pb, mw, "Left")
    F = Matrix((xm, ym, zm)).transposed(); Dm = Matrix((xl, yl, xl.cross(yl))).transposed()
    hb = pb["mixamorig:LeftHand"]; cur = mw @ hb.matrix
    hb.matrix = mw.inverted() @ (Matrix.Translation(cur.translation) @ ((Dm @ F.inverted()) @ cur.to_3x3()).to_4x4()); upd()
for b in pb:
    if "LeftHand" in b.name and b.name != "mixamorig:LeftHand":
        b.rotation_mode = "QUATERNION"; b.rotation_quaternion = (1, 0, 0, 0)
upd()
unwind_wrist("Left")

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
    pitch = math.degrees(math.asin(max(-1, min(1, want.z))) - math.asin(max(-1, min(1, f.z))))
    pitch = max(-55, min(25, pitch))
    for nm, s in (("Neck", 0.4), ("Head", 0.6)):
        b = pb["mixamorig:" + nm]; m = mw @ b.matrix; p = m.translation.copy()
        b.matrix = mw.inverted() @ (Matrix.Translation(p) @ Matrix.Rotation(R(pitch * s), 4, side) @ Matrix.Translation(-p) @ m); upd()

def nearest_bone(v):
    return min(pb, key=lambda b: ((mw @ b.head).lerp(mw @ b.tail, 0.5) - v).length).name.split(":")[-1]


# ---------------------------------------------------------------- the checks
def ang(a, b):
    return math.degrees(a.angle(b))


hy = (bone("RightHand") - bone("RightForeArm")).normalized()
o, xm, ym, zm, _m = hand_frame(pb, mw, "Right")
wrist_bend = ang(hy, ym)
elbow_bend = 180 - ang(bone("RightArm") - bone("RightForeArm"), bone("RightHand") - bone("RightForeArm"))
o, xm, ym, zm, _m = hand_frame(pb, mw, "Left")
wrist_bend_l = ang((bone("LeftHand") - bone("LeftForeArm")).normalized(), ym)
knees = [180 - ang(bone(s + "UpLeg") - bone(s + "Leg"), bone(s + "Foot") - bone(s + "Leg")) for s in ("Left", "Right")]
pts = skin_points()
allp = pts["Body"] + pts["Body_Arms"] + pts["Body_Head"]
wall_depth = max(-(v - P).dot(n) for v in allp)
dg = bpy.context.evaluated_depsgraph_get()
bo = bpy.data.objects["Body"].evaluated_get(dg); me = bo.to_mesh()
bvh = BVHTree.FromPolygons([bo.matrix_world @ v.co for v in me.vertices], [tuple(pg.vertices) for pg in me.polygons])
bo.to_mesh_clear()
inside = []; inside_at = []
elbow_now = bone("RightForeArm"); elbow_l = bone("LeftForeArm")
for v in pts["Body_Arms"]:
    if (v - elbow_now).length < 0.08 or (v - elbow_l).length < 0.08:
        continue      # the sleeve's seam with the upper arm lies inside the body's own skin at any pose
    loc, nor, idx, dist = bvh.find_nearest(v)
    if loc is not None and (v - loc).dot(nor) < -0.004:
        inside.append(dist); inside_at.append(nearest_bone(v))
hm = (mw @ pb["mixamorig:Head"].matrix).to_3x3()
EYE = bone("Head") + (hm @ UP_LOCAL) * EYE_UP + (hm @ FWD_LOCAL) * EYE_AHEAD
look = (hm @ FWD_LOCAL)
print(f"TWIST forearm against the upper arm R {twist_of('mixamorig:RightArm','mixamorig:RightForeArm'):.0f} L {twist_of('mixamorig:LeftArm','mixamorig:LeftForeArm'):.0f} deg; hand against the forearm R {twist_of('mixamorig:RightForeArm','mixamorig:RightHand'):.0f} L {twist_of('mixamorig:LeftForeArm','mixamorig:LeftHand'):.0f} deg")
deep = sorted(((-(v - P).dot(n), mn, v) for mn, vs in pts.items() for v in vs), key=lambda t: -t[0])[:3]
print("WALLAT", [(mn, nearest_bone(v), round(dd * 1000)) for dd, mn, v in deep])
print(f"WALL deepest skin past the face {wall_depth*1000:+.0f} mm (<= 0 is clear)")
from collections import Counter
print("SELFAT", Counter(inside_at).most_common(6))
print(f"SELF arm/hand vertices inside the body {len(inside)} of {len(pts['Body_Arms'])}, deepest {max(inside)*1000 if inside else 0:.0f} mm")
print(f"JOINT right wrist {wrist_bend:.0f} deg, right elbow {elbow_bend:.0f} deg, left wrist {wrist_bend_l:.0f} deg, knees L {knees[0]:.0f} R {knees[1]:.0f} deg")
print(f"EYE {EYE.z - FLOOR:.2f} m over the floor, {(EYE - P).dot(n):.2f} m from the wall; the point {ang(look, P - EYE):.0f} deg off the face's forward")

# ---------------------------------------------------------------- the drafts
wallmat = mat("draftwall", (0.55, 0.57, 0.6, 1)); gelmat = mat("draftgel", (0.85, 0.35, 0.1, 1))
bpy.ops.mesh.primitive_cube_add(size=1); wall = bpy.context.active_object; wall.name = "DRAFT_Wall"
wall.scale = (4.0, 0.1, 3.0)
wall.rotation_euler = (0, 0, math.atan2(n.y, n.x) - math.pi / 2)
wall.location = P - n * 0.05 + Vector((0, 0, 1.5 - H))
wall.data.materials.append(wallmat)
bpy.ops.mesh.primitive_plane_add(size=6); fl = bpy.context.active_object; fl.location = (0, 0, FLOOR); fl.data.materials.append(wallmat)
centre = P - d * GEL_HEAD
add_cylinder("DRAFT_Gel", centre + d * (GEL_HEAD - GEL_TAIL) / 2, d, 0.019, GEL_HEAD + GEL_TAIL, gelmat)
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.render.resolution_x, scene.render.resolution_y = 900, 900
scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "MATERIAL"
mid = Vector((S.x, S.y, FLOOR + 0.6))
right_of_wall = along.cross(Vector((0, 0, 1)))
views = {
    "side": (mid + along * 3.9 + n * 0.45 + Vector((0, 0, 0.6)), mid),
    "back": (mid - along * 2.7 + n * 2.4 + Vector((0, 0, 1.8)), mid),
    "top": (mid + Vector((0, 0, 4.5)) + n * 0.01, mid),
    "through": (mid - n * 3.6 + along * 0.9 + Vector((0, 0, 0.45)), mid),
    "hands": (P + n * 0.9 + along * 0.5 + Vector((0, 0, 0.5)), P + n * 0.15),
}
for tag, (frm, at) in views.items():
    wall.hide_render = tag == "through"
    cam = look_at_camera("DRAFT_" + tag, at, frm, lens=50)
    scene.camera = cam; scene.render.filepath = os.path.join(OUT, f"{VARIANT}_{tag}.png")
    bpy.ops.render.render(write_still=True)
wall.hide_render = False
bpy.data.objects["Body_Head"].hide_render = True
scene.render.resolution_x, scene.render.resolution_y = 960, 540
cam = look_at_camera("DRAFT_own", EYE + look, EYE, lens=50)
cam.data.sensor_fit = "VERTICAL"; cam.data.angle = R(60); cam.data.clip_start = 0.01
scene.camera = cam; scene.render.filepath = os.path.join(OUT, f"{VARIANT}_own.png")
bpy.ops.render.render(write_still=True)
