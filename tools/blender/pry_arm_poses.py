# Prying a cracked wall with the crowbar (D-082, the look redone 2026-11-08), run headless on the rig file that holds the authored takes:
#   blender -b ~/Downloads/3d準備/FP_Body_kick.blend --python tools/blender/pry_arm_poses.py -- <out dir> [draft|final]
# It makes two arm takes on Survivor_Rig and saves <out dir>/FP_Body_pry.blend (with "final" it also writes <out dir>/ArmPoses.fbx, every take of the file):
#   ArmPose_pry_insert  the chisel end of the bar wedged in the seam of the wall, the bar angled to one side of the wall's normal, both fists on its shank
#   ArmPose_pry_heave   the free end heaved round the chisel: the bar has swung about the tip (the tip stays in the seam), the trunk twisted and leaned with it
# Both are authored with sv_pose_lib like the climb and peek takes (nothing is solved in game). Where things are, in the rig's frame (Blender: the rig faces -Y,
# +X is the body's left, the lens is at (0,-0.14,1.66) and the head bone 0.173 m behind and 0.096 m below it, which is how the game hangs the body from the lens):
#   the wall: its face is WALL_AHEAD = 0.545 m ahead of the lens. That is where the game stands the body: the crowbar's reach from the capsule's axis
#             CrackRules.PryReach(ArmsFront 0.50) = 0.72, less half a KickBand (0.015) = 0.705, less the camera's 0.16 ahead of the axis.
#   the seam: the joint of the two plug panels (1.15 m each) of the cracked edge, a vertical line on the face; the chisel stands in it SEAM_BELOW_LENS = 0.35 m
#             under the lens, that is 1.65 - 0.35 = 1.30 m over the floor (my call: the bar's fists have to be where the arms reach and the lens sees them; at the
#             chest's 1.0 m the left fist is 0.6 m from its shoulder, out of an arm's reach, and the hands fall out of the 60 degree view).
#   the bar:  the crowbar of Assets/Resources/Items (head +Y = the chisel end, origin 0.22 m from the chisel on the shank's taped middle, 0.65 m long).
#             The left fist (nearer the wall) is LEFT_FROM_TIP, the right (nearer the free end) RIGHT_FROM_TIP from the chisel. Each fist is the approved
#             closed `bar` grip (the right take as it is; the left is the same fist mirrored): the bar crosses the fist at GripPlace.Bar.
# The arms: the wrist is put where the fist's centre minus the hand's own offset says, the elbow where a two-bone chain with the elbow low and out puts it.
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
    rig.animation_data.action = None     # the kick file leaves its clip on the rig

WALL_AHEAD = 0.545          # lens to the wall face, m
SEAM_BELOW_LENS = 0.35      # lens to the chisel, m
LEFT_FROM_TIP = float(os.environ.get("PRY_L", "0.26"))        # left fist centre, along the bar from the chisel
RIGHT_FROM_TIP = float(os.environ.get("PRY_RT", "0.42"))
CHISEL_FROM_ORIGIN = 0.22   # the model's origin to its chisel end
BAR_RADIUS = 0.0239         # the shank of the model (measured below)
LENS_FROM_HEAD = Vector((0.0, -0.173, 0.096))   # the game hangs the head 0.17 behind and 0.10 below the lens

# azimuth: 0 = the free end straight back from the wall, + = toward the body's left; elevation up from the floor plane
TAKES = {
    "pry_insert": dict(az=-5, el=30, roll_l=120, roll_r=60, lean=0.0, twist=0.0),
    "pry_heave": dict(az=-45, el=30, roll_l=120, roll_r=90, lean=6.0, twist=-22.0),
}
if os.environ.get("PRY_TAKES"):
    TAKES.update(json.loads(os.environ["PRY_TAKES"]))

R = math.radians
GC = Vector((0.0, 0.1223, 0.028))        # GripPlace.Bar centre in the hand's frame
scene = bpy.context.scene
scene.render.resolution_x, scene.render.resolution_y = 960, 540
scene.render.image_settings.file_format = "PNG"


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


def load_right_bar_fingers():
    reset_all()
    mute_ik()
    load("bar", ("Right",))
    upd()
    return {b.name: b.matrix_basis.copy() for b in pb if "RightHand" in b.name and b.name != "mixamorig:RightHand"}


BAR_FINGERS = load_right_bar_fingers()


def mirrored(name):
    return name.replace("Right", "Left")


def left_fingers():
    """The right fist's finger rotations on the left hand: a mirror across the body's middle turns the local quaternion (w,x,y,z) into (w,x,-y,-z)."""
    out = {}
    for n, m in BAR_FINGERS.items():
        q = m.to_quaternion()
        out[mirrored(n)] = Quaternion((q.w, q.x * MIRROR[0], q.y * MIRROR[1], q.z * MIRROR[2])).to_matrix().to_4x4()
    return out


MIRROR = tuple(float(v) for v in os.environ.get("PRY_MIRROR", "1,-1,-1").split(","))
LEFT_FINGERS = left_fingers()


def uvec(az, el):
    a, e = R(az), R(el)
    return Vector((math.cos(e) * math.sin(a), math.cos(e) * math.cos(a), math.sin(e)))


def hand_axes(side, d, roll_deg):
    """The hand frame (x, y, palm z, and the z hand_frame() reads) with the bar's direction d (toward the chisel) = -0.9927 x - 0.1203 y, rolled about d."""
    p = Vector((1, 0, 0)) if abs(d.x) < 0.9 else Vector((0, 1, 0))
    a = (p - d * p.dot(d)).normalized()
    b = d.cross(a)
    # d . y = -0.1203 (the bar crosses the fist a little off square to the hand's length), so y is that far off the plane square to d
    y = d * -0.1203 + (a * math.cos(R(roll_deg)) + b * math.sin(R(roll_deg))) * 0.9927
    x = (-(d + 0.1203 * y) / 0.9927).normalized()
    palm = x.cross(y)
    if side == "Left":
        palm = -palm            # mirrored: the palm is the other way from the cross product hand_frame() takes
    return x, y, palm


def set_hand_frame(side, x, y, z_read):
    """Turn the hand bone, about its wrist, until hand_frame() reads (x, y, z_read)."""
    h = pb[f"mixamorig:{side}Hand"]
    for _ in range(3):
        o, xm, ym, zm, _m = hand_frame(pb, mw, side)
        F = Matrix((xm, ym, zm)).transposed()
        D = Matrix((x, y, z_read)).transposed()
        Rm = D @ F.inverted()
        cur = mw @ h.matrix
        new = Matrix.Translation(cur.translation) @ (Rm @ cur.to_3x3()).to_4x4()
        h.matrix = mw.inverted() @ new
        upd()


def twist_trunk(lean, twist):
    """Lean the trunk back (about the body's left-right axis) and twist it (about the vertical), shared over Spine, Spine1 and Spine2."""
    for name in ("Spine", "Spine1", "Spine2"):
        b = pb["mixamorig:" + name]
        b.rotation_mode = "QUATERNION"
        M = b.matrix.copy()
        p = M.translation.copy()
        Rm = Matrix.Rotation(R(twist / 3), 4, "Z") @ Matrix.Rotation(R(-lean / 3), 4, "X")
        b.matrix = Matrix.Translation(p) @ Rm @ Matrix.Translation(-p) @ M
        upd()


def elbow_for(side, wrist, shoulder):
    hint = Vector((-0.5 if side == "Right" else 0.5, 0.3, -1.0))
    ua = (bone(side + "ForeArm") - bone(side + "Arm")).length
    fa = (bone(side + "Hand") - bone(side + "ForeArm")).length
    dvec = wrist - shoulder
    L = min(dvec.length, ua + fa - 1e-3)
    a = (ua * ua - fa * fa + L * L) / (2 * L)
    h = math.sqrt(max(ua * ua - a * a, 0.0))
    dn = dvec.normalized()
    hv = hint - dn * hint.dot(dn)
    return shoulder + dn * a + hv.normalized() * h


def build(name, az, el, roll_l, roll_r, lean, twist):
    reset_all()
    pb["mixamorig:LeftForeArm"].constraints[0].mute = True
    pb["mixamorig:RightForeArm"].constraints[0].mute = True
    twist_trunk(lean, twist)
    protract(10)
    upd()
    lens = bone("Head") + LENS_FROM_HEAD
    tip = lens + Vector((0.0, -WALL_AHEAD, -SEAM_BELOW_LENS))
    u = uvec(az, el)
    d = -u
    info = dict(lens=lens, tip=tip, u=u)
    want = {}
    for side, dist, roll in (("Left", LEFT_FROM_TIP, roll_l), ("Right", RIGHT_FROM_TIP, roll_r)):
        c = tip + u * dist
        x, y, palm = hand_axes(side, d, roll)
        wrist = c - (y * GC.y + palm * GC.z)
        want[side] = (c, x, y, palm, wrist)
    for side in ("Right", "Left"):
        c, x, y, palm, wrist = want[side]
        elbow = elbow_for(side, wrist, bone(side + "Arm"))
        arm(side, wrist, elbow)
    bake_visual()
    for side in ("Right", "Left"):
        c, x, y, palm, wrist = want[side]
        h = pb[f"mixamorig:{side}Hand"]
        orient(side, y, palm)
        z_read = x.cross(y)
        set_hand_frame(side, x, y, z_read)
        set_basis(BAR_FINGERS if side == "Right" else LEFT_FINGERS)
    upd()
    if os.environ.get("PRY_WRAP_LEFT", "1") == "1":
        # The left fist's four fingers are laid round the shank by measurement (grip_lib.wrap_fist), the thumb is the right one's mirrored.
        c, x, y, palm, wrist = want["Left"]
        o, xm, ym, zm, _m = hand_frame(pb, mw, "Left")
        sign = flex_sign(pb, mw, "Left", palm)
        centre = o + ym * GC.y + palm * GC.z
        info["wrap_report"] = wrap_fist(pb, mw, "Left", centre, d, BAR_RADIUS, sign)
        upd()
    info["want"] = want
    return info


def measure(info):
    """Where the fists, the bar and the chisel are, and how well the hands hold it."""
    lens, tip, u = info["lens"], info["tip"], info["u"]
    res = {}
    bar_c = {}
    for side in ("Left", "Right"):
        o, x, y, z, _m = hand_frame(pb, mw, side)
        zp = z if side == "Right" else -z
        c = o + y * GC.y + zp * GC.z
        d = -(0.9927 * x + 0.1203 * y)
        bar_c[side] = (c, d)
        want_c = info["want"][side][0]
        res[side] = dict(centre_err_mm=round((c - want_c).length * 1000, 1), axis_err_deg=round(math.degrees(d.angle(-u)), 2),
                         wrist_err_mm=round((o - info["want"][side][4]).length * 1000, 1),
                         shoulder_reach=round((o - bone(side + "Arm")).length, 3), wrist=tuple(round(v, 3) for v in o))
        rel = c - lens
        fwd = -rel.y
        res[side]["fist_in_lens_h_v_deg"] = (round(math.degrees(math.atan2(rel.x, fwd)), 1), round(math.degrees(math.atan2(rel.z, fwd)), 1), round(fwd, 3))
        res[side]["gaps_mm"] = skin_gaps(pb, mw, side, c, d, BAR_RADIUS, 0.05)
        fa = (o - bone(side + "ForeArm")).normalized()
        res[side]["wrist_bend_deg"] = round(math.degrees(math.acos(max(-1, min(1, fa.dot(y))))), 1)
    # the line through the two grip centres, the way the game rebuilds the bar
    line = (bar_c["Left"][0] - bar_c["Right"][0]).normalized()
    mid = (bar_c["Left"][0] + bar_c["Right"][0]) * 0.5
    chisel = mid + line * ((LEFT_FROM_TIP + RIGHT_FROM_TIP) * 0.5)
    res["chisel_from_hands"] = tuple(round(v, 3) for v in chisel)
    res["tip_target"] = tuple(round(v, 3) for v in tip)
    res["tip_err_mm"] = round((chisel - tip).length * 1000, 1)
    res["bar_from_grips_angle_deg"] = round(math.degrees(line.angle(-u)), 2)
    return res, line, mid


def seam_wall(tip):
    """A stand-in wall: the face at the tip's depth, a vertical dark seam at the tip's x."""
    for n in ("PRY_Wall", "PRY_Wall2", "PRY_Seam"):
        o = bpy.data.objects.get(n)
        if o:
            bpy.data.objects.remove(o)
    wall = prop("PRY_Wall", "cube", (1.15, 0.25, 1.6), (tip.x - 0.575, tip.y - 0.125, 1.4), (0, 0, 0))
    wall2 = prop("PRY_Wall2", "cube", (1.15, 0.25, 1.6), (tip.x + 0.575, tip.y - 0.125, 1.4), (0, 0, 0))
    seam = prop("PRY_Seam", "cube", (0.004, 0.004, 1.6), (tip.x, tip.y + 0.002, 1.4), (0, 0, 0))
    for o, col in ((wall, (0.34, 0.36, 0.38, 1)), (wall2, (0.30, 0.32, 0.34, 1)), (seam, (0.02, 0.02, 0.02, 1))):
        m = mat("m_" + o.name, col)
        o.data.materials.clear()
        o.data.materials.append(m)
        o.hide_render = False
        o.hide_viewport = False


def crowbar_model(origin, d, front):
    """The game's crowbar placed where the grips say (head along d, marked side along front)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ITEMS, "Crowbar.fbx"))
    ob = [o for o in bpy.data.objects if o not in before and o.type == "MESH"][0]
    y = d.normalized()
    z = (front - y * front.dot(y)).normalized()
    x = y.cross(z)
    ob.matrix_world = Matrix.Translation(origin) @ Matrix((x, y, z)).transposed().to_4x4() @ Matrix.Scale(0.01, 4)
    m = mat("barDraft", (0.5, 0.5, 0.52, 1))
    ob.data.materials.clear()
    ob.data.materials.append(m)
    return ob


def chisel_of(ob):
    """The model's far end along +Y of its own frame, in the world (the mean of the vertices within 5 mm of the end)."""
    ys = [v.co.y for v in ob.data.vertices]
    top = max(ys)
    pts = [ob.matrix_world @ v.co for v in ob.data.vertices if v.co.y > top - 0.5]
    # the model is in centimetres in its own frame
    return sum(pts, Vector()) / len(pts), top * 0.01, min(ys) * 0.01


def look(name, at, frm, lens=50):
    return look_at_camera(name, at, frm, lens)


results = {}
os.makedirs(OUT, exist_ok=True)
for name, p in TAKES.items():
    info = build(name, **p)
    m, line, mid = measure(info)
    results[name] = m
    # the bar placed from the posed hands: the origin sits 0.22 from the chisel: the chisel is (L+R)/2 from the midpoint of the fists, the origin 0.22 short of it
    chisel = mid + line * ((LEFT_FROM_TIP + RIGHT_FROM_TIP) * 0.5)
    origin = chisel - line * CHISEL_FROM_ORIGIN
    for old in [o for o in bpy.data.objects if o.name.startswith("Crowbar")]:
        bpy.data.objects.remove(old)
    bar = crowbar_model(origin, line, Vector((0, 0, 1)) if abs(line.z) < 0.9 else Vector((1, 0, 0)))
    end, top, bottom = chisel_of(bar)
    m["model_chisel_end_err_mm"] = round((origin + line * top - info["tip"]).length * 1000, 1)
    radial = [math.hypot(v.co.x, v.co.z) * 0.01 for v in bar.data.vertices if abs(v.co.y) < 3.0]
    m["shank_radius_m"] = round(max(radial), 4)
    m["model_extent_m"] = (round(bottom, 3), round(top, 3))
    seam_wall(info["tip"])
    save(name)
    make_action(name)
    # drafts: the player's eyes, from the side, from above and from the front-left
    cam_own = bpy.data.objects["FP_ViewCam"]
    cam_own.location = info["lens"]
    tipv = info["tip"]
    shots = [("own", cam_own),
             ("side", look("PRY_Side", Vector((tipv.x, tipv.y + 0.3, 1.35)), Vector((-1.9, tipv.y + 0.3, 1.35)), 35)),
             ("top", look("PRY_Top", Vector((tipv.x, tipv.y + 0.3, 1.2)), Vector((tipv.x, tipv.y + 0.3, 3.2)), 35)),
             ("front", look("PRY_Front", Vector((tipv.x, tipv.y + 0.3, 1.35)), Vector((tipv.x + 1.1, tipv.y + 0.6, 1.6)), 35))]
    for tag, cam in ([] if os.environ.get("PRY_NORENDER") else shots):
        scene.camera = cam
        scene.render.filepath = f"{OUT}/{name}_{tag}.png"
        bpy.ops.render.render(write_still=True)
    print("POSE", name, json.dumps(m, default=str))
    print("LENS", name, tuple(info["lens"]))

with open(OUT + "/pry_measure.json", "w") as handle:
    json.dump(results, handle, indent=1, default=str)

ad = rig.animation_data
ad.action = None
names = sorted(a.name for a in bpy.data.actions if a.name.startswith("ArmPose_"))
for n in names:
    t = ad.nla_tracks.new()
    t.name = n
    a = bpy.data.actions[n]
    st = t.strips.new(n, 1, a)
    st.action_frame_start, st.action_frame_end = 1, 2
    st.frame_end = 2
print("TAKES", len(names))
bpy.ops.object.select_all(action="DESELECT")
for b in pb:
    for c in b.constraints:
        c.mute = True
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
if MODE == "final":
    bpy.ops.export_scene.fbx(filepath=OUT + "/ArmPoses.fbx", use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False, bake_anim=True,
                             bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                             apply_scale_options="FBX_SCALE_ALL", bake_anim_simplify_factor=0.0)
for t in list(ad.nla_tracks):
    ad.nla_tracks.remove(t)
bpy.ops.wm.save_as_mainfile(filepath=OUT + "/FP_Body_pry.blend")
