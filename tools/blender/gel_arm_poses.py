# Sticking a breach gel on a cracked wall (D-082, the user's pick 2026-11-08, "蹲下來貼"), run headless on the rig file that holds the authored takes:
#   blender -b ~/Downloads/3d準備/FP_Body_pry.blend --python tools/blender/gel_arm_poses.py -- <out dir> [draft|final]
# It makes three arm takes on Survivor_Rig and saves <out dir>/FP_Body_gel.blend (with "final" it also writes <out dir>/ArmPoses.fbx, every take of the file;
# GEL_ONLY=gel_ GEL_ONLY_FILE=GelPoses.fbx writes the three alone, which is what the project uses: see SurvivorImport.GelPosesPath):
#   ArmPose_gel_press   the right fist holds the gel (the approved bar grip) with its nozzle on the stick point of the wall; the left hand is open, waiting
#   ArmPose_gel_pinch   the gel is on the wall (the right fist still round it); the left thumb and index take the pull ring between them
#   ArmPose_gel_pull    the left hand has drawn the ring GEL_PULL = float(os.environ.get("GEL_PULL", "0.10")) m back along the tube
# They are authored on the KNEELING body, not the standing one: the rig is put to the hold frame of GelKneel (tools/blender/gel_kneel_clip.py; tools/blender/
# gel_kneel_hold.json holds every bone of that frame and the capsule's axis), because that is where they are seen. The pull is 0.10 m. The hold's head is raised 30 degrees (KNEEL_HEAD_BACK in gel_kneel_clip.py). The game keeps the clip's own
# trunk while the takes play (PlayerBodyView, IsGelPose: no torso bone of a take is applied), so the arm bones' local rotations reproduce the hands.
# Where things are, in the rig's frame (Blender: the rig faces -Y, +X is the body's left):
#   the axis:  the hold frame's hips (x, y): the game stands the hips over the capsule's axis while it squats (PlayerBodyView.FollowHeadWhileDown), and the lower
#              ankle 0.11 m over the floor (ClimbAnkleHeight), so the floor is that ankle's z less 0.11.
#   the wall:  its face is STAND_AT = CrackRules.GelStandAt ahead of the axis, straight ahead (the game turns the body square to the wall before it squats).
#   the point: on the face, straight ahead of the axis, CrackRules.GelStickHeight (0.70 m, the user's pick 2026-11-08) over the floor.
#   the gel:   the model of Assets/Resources/Items (head +Y = the nozzle, origin on the grip's axis, 3.8 cm across, y from -0.0796 (the ring's far side) to +0.0919),
#              held in the right fist as ItemGrips/grip_poses `gel` has it (the model's origin at the fist's GripPlace.Bar centre, axis toward the nozzle
#              -0.9927 x - 0.1203 y of the hand frame). Pressed, its axis is the wall's normal and the nozzle is on the point: BreachGel puts the model on the
#              wall exactly there, so the gel does not move when the hand lets go of the item and the wall has it.
#   the ring:  part 1 of the mesh (112 vertices): a flat ring in the model's XY plane, 21 mm across, 2.2 mm thick, centred at y = -0.0692: 0.161 m from the wall.
#              On the wall it lies flat (its plane is horizontal when the normal is horizontal: BreachGel's FromToRotation(up, -normal) takes the model's +Z down).
import bpy, json, math, os, sys
from mathutils import Matrix, Quaternion, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
MODE = argv[1] if len(argv) > 1 else "final"
HERE = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("--python") + 1]))
ITEMS = os.path.join(os.path.dirname(os.path.dirname(HERE)), "Assets", "Resources", "Items")

ns = globals()
exec(bpy.data.texts["sv_pose_lib"].as_string(), ns)
exec(bpy.data.texts["sv_pose_lib2"].as_string().replace("import json", ""), ns)
ns["json"] = json
exec(open(os.path.join(HERE, "grip_lib.py")).read(), ns)
if rig.animation_data is not None:
    rig.animation_data.action = None

STAND_AT = float(os.environ.get("GEL_STAND_AT", "0.37"))     # axis to the wall's face, m (CrackRules.GelStandAt)
STICK_HEIGHT = float(os.environ.get("GEL_STICK", "0.70"))                                           # over the floor (CrackRules.GelStickHeight)
ANKLE_HEIGHT = 0.11                                          # the lower ankle over the floor (PlayerBodyView.ClimbAnkleHeight)
GEL_PULL = float(os.environ.get("GEL_PULL", "0.10"))                                              # how far the ring is drawn back (m)
GEL_HEAD = 0.0919                                            # the model's nozzle end from its origin
GEL_TAIL = 0.0646                                            # the body's tail end from its origin (the ring lies beyond it)
RING_Y = -0.0692                                             # the ring's centre, model y
RING_R_OUT = 0.0105                                          # outer radius, m
RING_R_TUBE = 0.0011                                         # half its thickness, m (measured below)
GC = Vector((0.0, 0.1223, 0.028))                            # GripPlace.Bar centre in the hand's frame
AXIS_H = (-0.9927, -0.1203, 0.0)                             # GripPlace.Bar axis (toward the nozzle) in the hand's frame
EYE_UP, EYE_AHEAD = 0.09, 0.11                               # PlayerBodyView.EyeAboveHead / EyeAheadOfHead
R = math.radians
scene = bpy.context.scene
scene.render.resolution_x, scene.render.resolution_y = 960, 540
scene.render.image_settings.file_format = "PNG"
MIRROR = (1.0, -1.0, -1.0)

_kneel = json.load(open(os.path.join(HERE, "gel_kneel_hold.json")))
hold = _kneel["hold"]


def mat(name, rgba):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs[0].default_value = rgba
    return m


skin = mat("draftskin", (0.62, 0.5, 0.42, 1))
for o in bpy.data.objects:
    if o.type == "MESH" and o.name in ("Body", "Body_Arms", "Body_Head"):
        o.data.materials.clear()
        o.data.materials.append(skin)
    elif o.type == "MESH":
        o.hide_render = True
        o.hide_viewport = True
bpy.data.objects["Body_Head"].hide_render = True       # the owner's body is headless (the game draws Body_Head for others only)


SRC_FRAME = os.environ.get("GEL_SRC_FRAME")      # exploration only: run on Survivor_PickUp.blend and take this frame of its "PickUp" action as the hold


def put_squat():
    """Every bone of the hold frame of GelSquat (arms included: they are then replaced)."""
    reset_all()
    mute_ik()
    if SRC_FRAME:
        rig.animation_data.action = bpy.data.actions["PickUp"]
        scene.frame_set(int(SRC_FRAME))
        upd()
        snap = {b.name: (b.location.copy(), b.rotation_quaternion.copy()) for b in pb}
        rig.animation_data.action = None
        for name, (loc, q) in snap.items():
            pb[name].rotation_mode = "QUATERNION"
            pb[name].location = loc
            pb[name].rotation_quaternion = q
        upd()
        return
    for name, v in hold.items():
        b = pb[name]
        b.rotation_mode = "QUATERNION"
        b.location = v["loc"]
        b.rotation_quaternion = v["quat"]
    upd()


# the game's eye: head joint + the head's up (0.09) and forward (0.11) as the head has turned from its rest (PlayerBodyView.FollowHeadWhileDown)
reset_all()
H0 = pb["mixamorig:Head"].matrix.to_3x3().copy()
FWD_LOCAL = H0.inverted() @ Vector((0, -1, 0))
UP_LOCAL = H0.inverted() @ Vector((0, 0, 1))
put_squat()
head_m = pb["mixamorig:Head"].matrix.to_3x3()
EYE = bone("Head") + (head_m @ UP_LOCAL) * EYE_UP + (head_m @ FWD_LOCAL) * EYE_AHEAD
OVER = os.environ.get("GEL_OVER", "Hips")      # which joint the game stands over the capsule's axis while squatting (PlayerBodyView.FollowHeadWhileDown)
HIPS = bone("Hips")
AXIS = Vector(_kneel["info"]["axis"])          # the capsule's axis: where the last frame of the clip has its hips (the game does not centre the hips: see gel_kneel_clip.py)
FLOOR = min(bone("LeftFoot").z, bone("RightFoot").z) - ANKLE_HEIGHT
WALL_Y = AXIS.y - STAND_AT
POINT = Vector((AXIS.x, WALL_Y, FLOOR + STICK_HEIGHT))
N_OUT = Vector((0.0, 1.0, 0.0))        # the wall's normal, toward the body
D = -N_OUT                              # the gel's axis toward the nozzle: into the wall
print("SQUAT eye", tuple(round(v, 3) for v in EYE), "axis", tuple(round(v, 3) for v in AXIS), "floor", round(FLOOR, 3), "point", tuple(round(v, 3) for v in POINT),
      "eye over floor", round(EYE.z - FLOOR, 3), "standing eye 1.66; drop", round(1.66 - (EYE.z - FLOOR), 3))


def load_right_bar_fingers():
    reset_all()
    mute_ik()
    load("bar", ("Right",))
    upd()
    return {b.name: b.matrix_basis.copy() for b in pb if "RightHand" in b.name and b.name != "mixamorig:RightHand"}


BAR_FINGERS = load_right_bar_fingers()


def uvec_roll(d, roll_deg, a_hint):
    p = a_hint
    a = (p - d * p.dot(d)).normalized()
    b = d.cross(a)
    return a, b


def hand_axes(side, d, roll_deg):
    """The hand frame (x, y, palm z, and the z hand_frame() reads) with the tube's direction d (toward the nozzle) = -0.9927 x - 0.1203 y, rolled about d."""
    p = Vector((1, 0, 0)) if abs(d.x) < 0.9 else Vector((0, 1, 0))
    a = (p - d * p.dot(d)).normalized()
    b = d.cross(a)
    y = d * -0.1203 + (a * math.cos(R(roll_deg)) + b * math.sin(R(roll_deg))) * 0.9927
    x = (-(d + 0.1203 * y) / 0.9927).normalized()
    palm = x.cross(y)
    return x, y, palm


def set_hand_frame(side, x, y, z_read):
    h = pb[f"mixamorig:{side}Hand"]
    for _ in range(3):
        o, xm, ym, zm, _m = hand_frame(pb, mw, side)
        F = Matrix((xm, ym, zm)).transposed()
        Dm = Matrix((x, y, z_read)).transposed()
        Rm = Dm @ F.inverted()
        cur = mw @ h.matrix
        new = Matrix.Translation(cur.translation) @ (Rm @ cur.to_3x3()).to_4x4()
        h.matrix = mw.inverted() @ new
        upd()


def elbow_for(side, wrist, shoulder, hint):
    ua = (bone(side + "ForeArm") - bone(side + "Arm")).length
    fa = (bone(side + "Hand") - bone(side + "ForeArm")).length
    dvec = wrist - shoulder
    L = min(dvec.length, ua + fa - 1e-3)
    a = (ua * ua - fa * fa + L * L) / (2 * L)
    h = math.sqrt(max(ua * ua - a * a, 0.0))
    dn = dvec.normalized()
    hv = hint - dn * hint.dot(dn)
    return shoulder + dn * a + hv.normalized() * h


def left_fingers(src):
    out = {}
    for n, m in src.items():
        q = m.to_quaternion()
        out[n.replace("Right", "Left")] = Quaternion((q.w, q.x * MIRROR[0], q.y * MIRROR[1], q.z * MIRROR[2])).to_matrix().to_4x4()
    return out


LEFT_FIST = left_fingers(BAR_FINGERS)

# ------------------------------------------------------------------------------------------------ the right hand, shared by the three takes
RIGHT = dict(roll=float(os.environ.get("GEL_ROLL", "0")), tilt_az=float(os.environ.get("GEL_AZ", "0")), tilt_el=float(os.environ.get("GEL_EL", "0")),
             elbow=Vector(tuple(float(v) for v in os.environ.get("GEL_RELBOW_HINT", "-0.5,0.3,-1.0").split(","))))


def tube_dir():
    """The gel's axis in the right fist: into the wall, turned by (az, el) when the wrist asks for it."""
    a, e = R(RIGHT["tilt_az"]), R(RIGHT["tilt_el"])
    # az: toward the body's left positive, el: up positive, both off the wall's normal
    return Vector((-math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))).normalized()


def right_target():
    d = tube_dir()
    nozzle = POINT
    centre = nozzle - d * GEL_HEAD
    x, y, palm = hand_axes("Right", d, RIGHT["roll"])
    wrist = centre - (y * GC.y + palm * GC.z)
    return d, centre, x, y, palm, wrist


def pose_right():
    d, centre, x, y, palm, wrist = right_target()
    print("TARGET right wrist from shoulder", round((wrist - bone("RightArm")).length, 3), "wrist", tuple(round(v, 3) for v in wrist), "shoulder", tuple(round(v, 3) for v in bone("RightArm")))
    elbow = elbow_for("Right", wrist, bone("RightArm"), RIGHT["elbow"])
    arm("Right", wrist, elbow)
    return d, centre, x, y, palm, wrist


def finish_right(x, y, palm):
    orient("Right", y, palm)
    set_hand_frame("Right", x, y, x.cross(y))
    set_basis(BAR_FINGERS)


# ------------------------------------------------------------------------------------------------ the left hand
def index_to(side, target, sign=1):
    """Bend the index finger's three joints until its tip (the third bone's tail) is nearest the target; returns the miss (m)."""
    import itertools
    bs = [pb[f"mixamorig:{side}HandIndex{i}"] for i in (1, 2, 3)]
    for b in bs:
        b.rotation_mode = "XYZ"
    best = None
    for a, b2, c in itertools.product(range(0, 81, 10), range(0, 91, 10), range(0, 71, 10)):
        bs[0].rotation_euler = (R(a), 0, 0)
        bs[1].rotation_euler = (R(b2), 0, 0)
        bs[2].rotation_euler = (R(c), 0, 0)
        upd()
        dist = ((mw @ bs[2].tail) - target).length
        if best is None or dist < best[0]:
            best = (dist, a, b2, c)
    dist, a, b2, c = best
    bs[0].rotation_euler = (R(a), 0, 0)
    bs[1].rotation_euler = (R(b2), 0, 0)
    bs[2].rotation_euler = (R(c), 0, 0)
    upd()
    return dist


LEFT = dict(y=Vector(tuple(float(v) for v in os.environ.get("GEL_LY", "-0.35,-1.0,-0.15").split(","))).normalized(),
            palm=Vector(tuple(float(v) for v in os.environ.get("GEL_LPALM", "-1.0,0.0,-0.25").split(","))),
            elbow=Vector(tuple(float(v) for v in os.environ.get("GEL_LELBOW_HINT", "0.6,0.4,-1.0").split(","))))


def ring_centre(pull):
    """The ring's centre on the wall (model y = RING_Y, 0.0919 above the wall along the normal) and pulled back by `pull`."""
    return POINT + N_OUT * (GEL_HEAD - RING_Y + pull)


def pose_left_pinch(pull):
    """The left hand's thumb tip over and the index tip under the ring's rim nearest the hand."""
    rc = ring_centre(pull)
    rim = rc + Vector((RING_R_OUT - 0.002, 0.0, 0.0))      # the hand comes from the left (+X): its side of the ring
    top = rim + Vector((0.0, 0.0, 0.0065))
    under = rim - Vector((0.0, 0.0, 0.0065))
    reset_left()
    wrist = rim + Vector((0.07, 0.07, 0.0))
    for it in range(4):
        elbow = elbow_for("Left", wrist, bone("LeftArm"), LEFT["elbow"])
        arm("Left", wrist, elbow)
        bake_visual()
        orient("Left", LEFT["y"], LEFT["palm"])
        set_basis({n: m for n, m in LEFT_FIST.items() if "Thumb" not in n and "Index" not in n})
        miss_t = thumb_to("Left", top)
        miss_i = index_to("Left", under)
        got = (mw @ pb["mixamorig:LeftHandThumb3"].tail + mw @ pb["mixamorig:LeftHandIndex3"].tail) * 0.5
        want = (top + under) * 0.5
        wrist = wrist + (want - got)
        print("  pinch iter", it, "thumb miss mm", round(miss_t * 1000, 1), "index miss mm", round(miss_i * 1000, 1), "mid off mm", round((want - got).length * 1000, 1))
    return rc


def reset_left():
    pb["mixamorig:LeftForeArm"].constraints[0].mute = True
    h = pb["mixamorig:LeftHand"]
    h.rotation_mode = "QUATERNION"
    h.rotation_quaternion = (1, 0, 0, 0)
    for b in pb:
        if "LeftHand" in b.name and b.name != "mixamorig:LeftHand":
            b.rotation_mode = "XYZ"
            b.rotation_euler = (0, 0, 0)
    upd()


def pose_left_open():
    """Waiting at the left of the gel: the hand open and relaxed, a little ahead of the chest."""
    reset_left()
    wrist = Vector((AXIS.x + 0.16, AXIS.y - 0.20, FLOOR + 0.92))
    elbow = elbow_for("Left", wrist, bone("LeftArm"), LEFT["elbow"])
    arm("Left", wrist, elbow)
    bake_visual()
    orient("Left", Vector((-0.3, -1.0, -0.2)).normalized(), Vector((-1.0, 0.0, -0.3)))
    curl("Left", {"Index": (15, 15, 10), "Middle": (20, 20, 10), "Ring": (25, 20, 10), "Pinky": (30, 20, 10), "Thumb": (0, 0, 0)})
    upd()


TAKES = {
    "gel_press": dict(left="open", pull=0.0),
    "gel_pinch": dict(left="pinch", pull=0.0),
    "gel_pull": dict(left="pinch", pull=GEL_PULL),
}


def build(name, left, pull):
    put_squat()
    protract(float(os.environ.get("GEL_PROTRACT", "6")))
    upd()
    pb["mixamorig:LeftForeArm"].constraints[0].mute = True
    pb["mixamorig:RightForeArm"].constraints[0].mute = True
    d, centre, x, y, palm, wrist = pose_right()
    bake_visual()
    finish_right(x, y, palm)
    info = dict(d=d, centre=centre, wrist=wrist)
    if left == "open":
        pose_left_open()
    else:
        info["ring"] = pose_left_pinch(pull)
    upd()
    return info


def measure(info):
    res = {}
    for side in ("Right", "Left"):
        o = mw @ pb[f"mixamorig:{side}Hand"].head
        sh = bone(side + "Arm")
        res[side + "_wrist_from_shoulder_m"] = round((o - sh).length, 3)
        ua = (bone(side + "ForeArm") - sh).length
        fa = (o - bone(side + "ForeArm")).length
        res[side + "_arm_length_m"] = round(ua + fa, 3)
        rel = o - EYE
        res[side + "_wrist_below_lens_deg"] = round(math.degrees(math.atan2(-rel.z, -rel.y)), 1)
        fa_dir = (o - bone(side + "ForeArm")).normalized()
        _o, _x, ym, _z, _m = hand_frame(pb, mw, side)
        res[side + "_wrist_bend_deg"] = round(math.degrees(math.acos(max(-1, min(1, fa_dir.dot(ym))))), 1)
    # the nozzle and the ring as the game will place them
    o, xm, ym, zm, _m = hand_frame(pb, mw, "Right")
    zp = zm
    c = o + ym * GC.y + zp * GC.z
    ax = xm * AXIS_H[0] + ym * AXIS_H[1] + zp * AXIS_H[2]
    nozzle = c + ax * GEL_HEAD
    res["nozzle_err_mm"] = round((nozzle - POINT).length * 1000, 1)
    res["tube_axis_off_normal_deg"] = round(math.degrees(ax.angle(D)), 2)
    ring_in_hand = c + ax * RING_Y
    res["ring_from_right_fist_m"] = round((ring_in_hand - c).length, 3)
    for lbl, p in (("nozzle", nozzle), ("ring_on_wall", info.get("ring", ring_centre(0.0)))):
        rel = p - EYE
        fwd = -rel.y
        res[lbl + "_h_v_deg_fwd_m"] = (round(math.degrees(math.atan2(rel.x, fwd)), 1), round(math.degrees(math.atan2(rel.z, fwd)), 1), round(fwd, 3))
    if "ring" in info:
        t = mw @ pb["mixamorig:LeftHandThumb3"].tail
        i = mw @ pb["mixamorig:LeftHandIndex3"].tail
        res["pinch_tips_gap_mm"] = round((t - i).length * 1000, 1)
        res["pinch_mid_to_ring_mm"] = round((((t + i) * 0.5) - (info["ring"] + Vector((RING_R_OUT - 0.002, 0, 0)))).length * 1000, 1)
    return res


def stand_in_wall():
    for n in ("GEL_Wall", "GEL_Gel", "GEL_Ring", "GEL_Floor"):
        o = bpy.data.objects.get(n)
        if o:
            bpy.data.objects.remove(o)
    wall = prop("GEL_Wall", "cube", (1.8, 0.25, 1.8), (AXIS.x, WALL_Y - 0.125, FLOOR + 0.9), (0, 0, 0))
    flo = prop("GEL_Floor", "cube", (3, 3, 0.02), (AXIS.x, AXIS.y, FLOOR - 0.01), (0, 0, 0))
    for o, col in ((wall, (0.34, 0.36, 0.38, 1)), (flo, (0.2, 0.2, 0.22, 1))):
        o.data.materials.clear()
        o.data.materials.append(mat("m_" + o.name, col))
        o.hide_render = False
        o.hide_viewport = False


def gel_model(origin, axis, name="GEL_Gel"):
    """The game's gel placed with its origin at `origin` and its nozzle toward `axis`; its ring flat (the model's Z down for a horizontal axis)."""
    old = bpy.data.objects.get(name)
    if old:
        bpy.data.objects.remove(old)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ITEMS, "Gel.fbx"))
    ob = [o for o in bpy.data.objects if o not in before and o.type == "MESH"][0]
    ob.name = name
    ob.parent = None
    y = axis.normalized()
    z = Vector((0, 0, -1)) if abs(y.z) < 0.9 else Vector((0, 1, 0))
    z = (z - y * z.dot(y)).normalized()
    x = y.cross(z)
    ob.matrix_world = Matrix.Translation(origin) @ Matrix((x, y, z)).transposed().to_4x4() @ Matrix.Scale(0.01, 4)
    ob.data.materials.clear()
    ob.data.materials.append(mat("gel_" + name, (0.45, 0.5, 0.2, 1)))
    return ob


def small_ring(centre, name="GEL_Ring"):
    old = bpy.data.objects.get(name)
    if old:
        bpy.data.objects.remove(old)
    bpy.ops.mesh.primitive_torus_add(major_radius=RING_R_OUT - RING_R_TUBE, minor_radius=RING_R_TUBE, location=centre, major_segments=32, minor_segments=8)
    ob = bpy.context.active_object
    ob.name = name
    ob.data.materials.append(mat("ring_" + name, (0.8, 0.8, 0.82, 1)))
    return ob


results = {}
os.makedirs(OUT, exist_ok=True)
cam_own = bpy.data.objects["FP_ViewCam"]
cam_own.location = EYE
LOOK_YAW = float(os.environ.get("GEL_LOOK_YAW", "0"))        # PlayerBodyView.GelLookYaw: the view turns toward the work (to the right of the wall's normal), look only
LOOK_PITCH = float(os.environ.get("GEL_LOOK_PITCH", "-60"))    # PlayerBodyView.GelLookPitch: and up (the point is over the squatted eye)


def aim_camera(cam, yaw, pitch):
    v = Vector((-math.sin(R(yaw)) * math.cos(R(pitch)), -math.cos(R(yaw)) * math.cos(R(pitch)), math.sin(R(pitch))))
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = v.to_track_quat("-Z", "Y")


for name, p in TAKES.items():
    info = build(name, **p)
    m = measure(info)
    results[name] = m
    stand_in_wall()
    if name == "gel_press":
        o, xm, ym, zm, _m = hand_frame(pb, mw, "Right")
        c = o + ym * GC.y + zm * GC.z
        ax = xm * AXIS_H[0] + ym * AXIS_H[1] + zm * AXIS_H[2]
        gel_model(c, ax)
    else:
        gel_model(POINT - N_OUT * 0.0 + N_OUT * GEL_HEAD, D)
        small_ring(info["ring"] + Vector((0, 0, 0)))
    save(name)
    make_action(name)
    tipv = POINT
    cam_level = bpy.data.objects.get("GEL_Level")
    if cam_level is None:
        cam_level = bpy.data.objects.new("GEL_Level", cam_own.data)
        bpy.context.collection.objects.link(cam_level)
    cam_level.location = EYE
    cam_own.data.clip_start = 0.12      # the owner's material cuts a hole of this radius round the eye (_EyeClip)
    aim_camera(cam_level, 0.0, 0.0)
    aim_camera(cam_own, LOOK_YAW, LOOK_PITCH)
    shots = [("own", cam_own), ("level", cam_level),
             ("side", look_at_camera("GEL_Side", Vector((AXIS.x, WALL_Y + 0.3, FLOOR + 0.9)), Vector((AXIS.x - 1.9, WALL_Y + 0.3, FLOOR + 0.9)), 35)),
             ("top", look_at_camera("GEL_Top", Vector((AXIS.x, WALL_Y + 0.3, FLOOR + 0.8)), Vector((AXIS.x, WALL_Y + 0.3, FLOOR + 3.2)), 35)),
             ("front", look_at_camera("GEL_Front", Vector((AXIS.x, WALL_Y + 0.3, FLOOR + 0.9)), Vector((AXIS.x + 1.1, WALL_Y + 0.8, FLOOR + 1.3)), 35))]
    for tag, cam in ([] if os.environ.get("GEL_NORENDER") else shots):
        scene.camera = cam
        scene.render.filepath = f"{OUT}/{name}_{tag}.png"
        bpy.ops.render.render(write_still=True)
    print("POSE", name, json.dumps(m, default=str))

with open(OUT + "/gel_measure.json", "w") as handle:
    json.dump(dict(results=results, eye=list(EYE), axis=list(AXIS), floor=FLOOR, point=list(POINT), stand_at=STAND_AT), handle, indent=1, default=str)

ad = rig.animation_data
ad.action = None
names = sorted(a.name for a in bpy.data.actions if a.name.startswith("ArmPose_"))
print("TAKES", len(names), names)
assert SRC_FRAME or len(names) == 33, f"expected 30 existing takes + 3, found {len(names)}"
ONLY = os.environ.get("GEL_ONLY")      # "gel_": export only the takes whose name starts so, to GEL_ONLY_FILE (GelPoses.fbx); the project's ArmPoses.fbx is left as it is
if ONLY:
    names = [n for n in names if n.startswith("ArmPose_" + ONLY)]
    print("EXPORTING", names)
for n in names:
    t = ad.nla_tracks.new()
    t.name = n
    a = bpy.data.actions[n]
    st = t.strips.new(n, 1, a)
    st.action_frame_start, st.action_frame_end = 1, 2
    st.frame_end = 2
bpy.ops.object.select_all(action="DESELECT")
for b in pb:
    for c in b.constraints:
        c.mute = True
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
if MODE == "final":
    bpy.ops.export_scene.fbx(filepath=OUT + "/" + os.environ.get("GEL_ONLY_FILE", "ArmPoses.fbx"), use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False, bake_anim=True,
                             bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                             apply_scale_options="FBX_SCALE_ALL", bake_anim_simplify_factor=0.0)
for t in list(ad.nla_tracks):
    ad.nla_tracks.remove(t)
bpy.ops.wm.save_as_mainfile(filepath=OUT + "/FP_Body_gel.blend")
