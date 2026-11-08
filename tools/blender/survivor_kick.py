# The survivor's wall kick (D-082, plan task 6), run headless on the rig file that holds the authored takes:
#   blender -b ~/Downloads/3d準備/FP_Body_grips.blend --python tools/blender/survivor_kick.py -- <out dir> <Rifle Turn And Kick.fbx> [draft|final]
# It makes two things on Survivor_Rig and saves <out dir>/FP_Body_kick.blend:
#   1. the arm take ArmPose_kick_guard: both fists up in front of the chest, elbows in (authored with sv_pose_lib like the climb and peek
#      takes, not solved in game), exported with every other take in ArmPoses.fbx.
#   2. the clip KickWall (KickWall.fbx): the legs, hips and trunk of the user's Mixamo "Rifle Turn And Kick" frames 34-56 (knee up, straight
#      kick, retract; the user's cut, 2026-11-08), the guard on the arms, and a foot return so one kick is a loop of exactly KICK_SECONDS.
# What is Mixamo's and what is not: frames 34-56 of the rifle clip (legs, hips, spine, neck, head) are Mixamo's, only turned 180 degrees
# about the vertical (the file first turns round, so its kick goes along the file's -Z) and scaled to the survivor. The ARMS are not
# Mixamo's (the guard take above). The FOOT RETURN is not Mixamo's either: the 14 frames that bring every bone from frame 56 back to
# frame 34 are a cubic Hermite per bone through the clip's own velocity at both ends (rotations as rotation vectors, the hips as a
# position), added by this script so that the cycle closes with no jump. The rifle clip's rest is not the model's (arms 40 degrees, fingers
# far off) but its legs, hips, spine and head are within 4 degrees of the survivor's, so those bones take the clip's world-space turn from
# its own rest, composed on the survivor's rest; nothing here depends on the Humanoid retarget.
import bpy, json, math, sys
from mathutils import Matrix, Quaternion, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
OUT, RIFLE = argv[0], argv[1]
MODE = argv[2] if len(argv) > 2 else "final"

ns = globals()
exec(bpy.data.texts["sv_pose_lib"].as_string(), ns)
exec(bpy.data.texts["sv_pose_lib2"].as_string().replace("import json", ""), ns)
ns["json"] = json

FIRST, LAST = 34, 56          # the user's cut, Blender frame numbers of the rifle clip
WALL_FACE = 1.0              # the preview wall: its face this far ahead of the hips
HIT = 46                      # the frame the sole is furthest ahead
FPS = 30
KICK_SECONDS = 1.2
RETURN_FRAMES = round(KICK_SECONDS * FPS) - (LAST - FIRST)   # 36 - 22 = 14 intervals back to the first frame
CHAIN = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head",
         "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase", "RightUpLeg", "RightLeg", "RightFoot", "RightToeBase"]

scene = bpy.context.scene
scene.render.fps = FPS
scene.render.resolution_x = 960
scene.render.resolution_y = 540
scene.render.image_settings.file_format = "PNG"

# ---------------------------------------------------------------- the guard take
FIST = {s: {n: Matrix(m) for n, m in d.items()} for s, d in json.loads(bpy.data.texts["sprint_fist"].as_string()).items()}
eye = bpy.data.objects["FP_ViewCam"].location.copy()


def guard():
    """Both fists at the chin-to-chest, elbows tucked in and down: a boxer's guard, thumbs toward the face."""
    reset_all()
    protract(8)
    for s, sg in (("Right", -1), ("Left", 1)):
        wrist = eye + Vector((sg * 0.14, -0.13, -0.30))
        elbow = eye + Vector((sg * 0.23, 0.09, -0.47))
        arm(s, wrist, elbow)
    bake_visual()
    for s, sg in (("Right", -1), ("Left", 1)):
        fa = pb[f"mixamorig:{s}ForeArm"]
        fy = (mw @ fa.tail) - (mw @ fa.head)
        orient(s, fy, Vector((-sg, 0.0, -0.25)))
        set_basis(FIST[s])
    upd()


def arm_basis():
    """The basis of every shoulder, arm, hand and finger bone as the guard has them."""
    return {b.name: b.matrix_basis.copy() for b in pb if any(k in b.name for k in ("Shoulder", "Arm", "Hand")) and "Hips" not in b.name}


skin = bpy.data.materials.new("draftskin")
skin.use_nodes = True
next(n for n in skin.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs[0].default_value = (0.62, 0.5, 0.42, 1)
for o in bpy.data.objects:
    if o.type == "MESH" and o.name in ("Body", "Body_Arms", "Body_Head"):
        o.data.materials.clear()
        o.data.materials.append(skin)
    elif o.type == "MESH":
        o.hide_render = True    # the other drafts' props and the old arm and leg meshes

guard()
GUARD = arm_basis()
save("kick_guard")
make_action("kick_guard")
for cam, tag in (("FP_ViewCam", "own"), ("SV_SideCam", "side")):
    scene.camera = bpy.data.objects[cam]
    scene.render.filepath = f"{OUT}/guard_{tag}.png"
    bpy.ops.render.render(write_still=True)
print("GUARD wrists", bone("RightHand"), bone("LeftHand"), "elbows", bone("RightForeArm"), bone("LeftForeArm"))

# ---------------------------------------------------------------- the clip
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=RIFLE)
src = next(o for o in bpy.data.objects if o not in before and o.type == "ARMATURE")
spb = src.pose.bones
src_q = src.matrix_world.to_3x3().normalized().to_quaternion()
src_axes = src.matrix_world.to_3x3().normalized()


def sname(b):
    return "mixamorig:" + b


def rest_q(arm_obj, name):
    return (arm_obj.matrix_world.to_3x3().normalized() @ arm_obj.data.bones[name].matrix_local.to_3x3().normalized()).to_quaternion()


# metres per armature unit of the rifle: the hips-to-head distance at its frame 1 against the survivor's.
scene.frame_set(1)
src_span = abs((src.matrix_world @ spb[sname("Head")].head - src.matrix_world @ spb[sname("Hips")].head).z)
surv_span = (mw @ pb[sname("Head")].head - mw @ pb[sname("Hips")].head).z
SCALE = surv_span / src_span
print("SCALE rifle->survivor", SCALE, "spans", src_span, surv_span)

rig.animation_data_create()
rig.animation_data.action = None
reset_all()
mute_ik()
rest_world = {b: rest_q(rig, sname(b)) for b in CHAIN}
src_rest = {b: rest_q(src, sname(b)) for b in CHAIN}
yaw_fix = Quaternion((0, 0, 1), math.pi)
ankle_rest = {s: (mw @ pb[sname(s + "Foot")].head).z for s in ("Left", "Right")}


def sample(f):
    """The rifle's chain at frame f as (survivor world rotations, hips position in survivor metres, 180 degrees turned)."""
    scene.frame_set(f)
    out = {}
    for b in CHAIN:
        w = (src.matrix_world.to_3x3().normalized() @ spb[sname(b)].matrix.to_3x3().normalized()).to_quaternion()
        delta = w @ src_rest[b].inverted()
        out[b] = yaw_fix @ delta @ rest_world[b]
    p = src.matrix_world @ spb[sname("Hips")].head
    return out, yaw_fix @ (p * SCALE)


rows = {f: sample(f) for f in range(FIRST, LAST + 1)}
# The hips go where the stance (left) foot stays planted on the survivor's floor: its ankle at the rest ankle's height on average.
center = Vector((0, 0, 0))
for f in rows:
    center += Vector((rows[f][1].x, rows[f][1].y, 0))
center /= len(rows)
rest_hips = mw @ pb[sname("Hips")].head


def apply(f_rows):
    """Writes one frame (chain rotations and hips) onto the rig and returns its basis table."""
    reset_all()
    set_basis(GUARD)
    quats, hip = f_rows
    for b in CHAIN:
        bp = pb[sname(b)]
        bp.rotation_mode = "QUATERNION"
        if b == "Hips":
            bp.matrix = Matrix.Translation(hip) @ quats[b].to_matrix().to_4x4()
        else:
            cur = bp.matrix.copy()
            bp.matrix = Matrix.Translation(cur.translation) @ quats[b].to_matrix().to_4x4()
        upd()


# first pass: the raw cut, to find the floor offset of the hips
raw = {}
lows = []
for f in range(FIRST, LAST + 1):
    quats, hip = rows[f]
    apply((quats, Vector((hip.x - center.x + rest_hips.x, hip.y - center.y + rest_hips.y, hip.z))))
    lows.append((mw @ pb[sname("LeftFoot")].head).z)
lift = ankle_rest["Left"] - sum(lows) / len(lows)
print("STANCE ankle mean", sum(lows) / len(lows), "rest", ankle_rest["Left"], "hips shifted by", lift)

basis_rows = []
for f in range(FIRST, LAST + 1):
    quats, hip = rows[f]
    apply((quats, Vector((hip.x - center.x + rest_hips.x, hip.y - center.y + rest_hips.y, hip.z + lift))))
    basis_rows.append({b.name: (b.location.copy(), b.rotation_quaternion.copy()) for b in pb})


def rotvec(q):
    """Rotation vector of a unit quaternion (shortest way)."""
    if q.w < 0:
        q = Quaternion((-q.w, -q.x, -q.y, -q.z))
    v = Vector((q.x, q.y, q.z))
    s = v.length
    return v * (2 * math.atan2(s, q.w) / s) if s > 1e-9 else Vector((0, 0, 0))


def from_rotvec(v):
    a = v.length
    return Quaternion(v / a, a) if a > 1e-9 else Quaternion((1, 0, 0, 0))


def hermite(p0, m0, p1, m1, t):
    """Cubic Hermite through p0, p1 with the slopes m0, m1 (per whole interval), at t in 0..1."""
    t2, t3 = t * t, t * t * t
    return (2 * t3 - 3 * t2 + 1) * p0 + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * p1 + (t3 - t2) * m1


def return_row(i, n):
    """The frame i of n intervals from the last row back to the first, bone by bone."""
    last, prev, first, after = basis_rows[-1], basis_rows[-2], basis_rows[0], basis_rows[1]
    t = i / n
    row = {}
    for name in last:
        l0, q0 = last[name]
        lp, qp = prev[name]
        l1, q1 = first[name]
        la, qa = after[name]
        # rotation: q0 * exp(r(t)), r from 0 to log(q0^-1 q1); the slopes are the clip's own per-frame turns times n frames
        target = rotvec(q0.inverted() @ q1)
        m0 = rotvec(qp.inverted() @ q0) * n
        m1 = rotvec(q1.inverted() @ qa) * n
        r = hermite(Vector((0, 0, 0)), m0, target, m1, t)
        q = q0 @ from_rotvec(r)
        loc = hermite(l0, (l0 - lp) * n, l1, (la - l1) * n, t)
        row[name] = (loc, q)
    return row


FLOOR_TOE = 0.012     # the toe's tip stays this high above the floor (the stance foot's is 0.017)
FLOOR_ANKLE = 0.11    # and the ankle this high (the stance foot's is 0.12)


def write_row(row):
    for name, (loc, q) in row.items():
        bp = pb[name]
        bp.rotation_mode = "QUATERNION"
        bp.rotation_quaternion = q
        bp.location = loc
    upd()


def point_bone(name, start, end):
    """Turns a bone about its head so it points from start to end, keeping its roll."""
    bp = pb[name]
    cur = bp.matrix.copy()
    y = (cur.to_3x3() @ Vector((0, 1, 0))).normalized()
    turn = y.rotation_difference((end - start).normalized())
    bp.matrix = Matrix.Translation(start) @ turn.to_matrix().to_4x4() @ Matrix.Translation(-cur.translation) @ cur
    upd()


def keep_foot_off_the_floor(row):
    """
    The Hermite return is a path in joint space, which does not know the floor: where the foot would go through it (the middle of the
    return, the foot back and low), the ankle is lifted by the shortfall and the two leg bones solved again toward it, the knee on the
    side it was, the foot keeping its turn in the world. Returns the row with the leg's three bones rewritten, and the lift made.
    """
    write_row(row)
    worst = 0.0
    for side in ("Right",):
        ankle = mw @ pb[sname(side + "Foot")].head
        toe = mw @ pb[sname(side + "ToeBase")].tail
        dz = max(0.0, FLOOR_TOE - toe.z, FLOOR_ANKLE - ankle.z)
        if dz <= 0:
            continue
        worst = max(worst, dz)
        thigh, shin, foot = (pb[sname(side + n)] for n in ("UpLeg", "Leg", "Foot"))
        hip, knee = mw @ thigh.head, mw @ shin.head
        foot_rot = (foot.matrix.to_3x3().normalized()).to_4x4()
        target = ankle + Vector((0, 0, dz))
        l1, l2 = (knee - hip).length, (ankle - knee).length
        to = target - hip
        d = min(to.length, (l1 + l2) * 0.999)
        along = to.normalized()
        x = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
        h = max(0.0, l1 * l1 - x * x) ** 0.5
        hint = (knee - hip) - along * (knee - hip).dot(along)
        hint = hint.normalized()
        knee2 = hip + along * x + hint * h
        point_bone(sname(side + "UpLeg"), hip, knee2)
        point_bone(sname(side + "Leg"), mw @ shin.head, hip + along * d)
        foot.matrix = Matrix.Translation(mw @ shin.tail) @ foot_rot
        upd()
        for n in ("UpLeg", "Leg", "Foot"):
            bp = pb[sname(side + n)]
            row[sname(side + n)] = (bp.location.copy(), bp.rotation_quaternion.copy())
    return row, worst


frames = list(basis_rows)
lifts = []
for i in range(1, RETURN_FRAMES):
    row, lift = keep_foot_off_the_floor(return_row(i, RETURN_FRAMES))
    frames.append(row)
    lifts.append(round(lift, 3))
print("FLOORLIFT per return frame", lifts)
frames.append({k: (v[0].copy(), v[1].copy()) for k, v in basis_rows[0].items()})   # the last key is the first: the loop closes
print("FRAMES", len(frames), "intervals", len(frames) - 1, "seconds", (len(frames) - 1) / FPS, "hit at", (HIT - FIRST) / FPS)

# ---------------------------------------------------------------- the action and measurements
act = bpy.data.actions.get("KickWall")
if act:
    bpy.data.actions.remove(act)
act = bpy.data.actions.new("KickWall")
act.use_fake_user = True
rig.animation_data.action = act
scene.frame_start, scene.frame_end = 1, len(frames)
for i, row in enumerate(frames):
    for name, (loc, q) in row.items():
        bp = pb[name]
        bp.rotation_mode = "QUATERNION"
        bp.rotation_quaternion = q
        bp.location = loc
        bp.keyframe_insert("rotation_quaternion", frame=i + 1)
        if bp.parent is None:
            bp.keyframe_insert("location", frame=i + 1)

REPORT = {}


def tip_of(side):
    """The furthest forward (-Y) vertex of the boot: the toe mesh's skinned vertices on this foot and toes."""
    return None


def measure(frame):
    scene.frame_set(frame)
    hips = mw @ pb[sname("Hips")].head
    out = {"hips": tuple(round(x, 3) for x in hips)}
    for s in ("Right", "Left"):
        a = mw @ pb[sname(s + "Foot")].head
        t = mw @ pb[sname(s + "ToeBase")].tail
        out[s] = dict(ankle=tuple(round(x, 3) for x in a), toe=tuple(round(x, 3) for x in t), ahead_of_hips=round(hips.y - t.y, 3), toe_z=round(t.z, 3), ankle_z=round(a.z, 3))
    return out


for k in (1, 13, 23, 30, 37):
    print("MEASURE clip frame", k, measure(k))
body = bpy.data.objects.get("Legs")


def boot_front(frame):
    """The most forward vertex of the legs mesh (the boots): evaluated, in metres, ahead of the hips along the facing (-Y)."""
    scene.frame_set(frame)
    dg = bpy.context.evaluated_depsgraph_get()
    best = None
    hips = mw @ pb[sname("Hips")].head
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name in ("Legs", "Body"):
            ev = o.evaluated_get(dg)
            me = ev.to_mesh()
            for v in me.vertices:
                w = ev.matrix_world @ v.co
                if w.z < 1.3:
                    ahead = hips.y - w.y
                    if best is None or ahead > best[0]:
                        best = (ahead, w.z, o.name)
            ev.to_mesh_clear()
    return best


for k in (13, 14):
    print("BOOTFRONT clip frame", k, boot_front(k))

# preview renders: wind-up, the hit, return
if MODE in ("draft", "final"):
    cam = bpy.data.objects.new("SV_Front", bpy.data.cameras.new("SV_Front"))
    bpy.context.collection.objects.link(cam)
    cam.location = (-2.7, -1.9, 1.4)
    d3 = Vector((0.0, -0.3, 0.95)) - Vector(cam.location)
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = d3.to_track_quat("-Z", "Y")
    cam.data.lens = 32
    side2 = bpy.data.objects.new("SV_Side2", bpy.data.cameras.new("SV_Side2"))
    bpy.context.collection.objects.link(side2)
    side2.location = (-4.4, -0.45, 1.0)
    side2.rotation_euler = (math.radians(90), 0, math.radians(-90))
    side2.data.lens = 40
    hips0 = rest_hips
    wall = prop("SV_Wall", "cube", (1.6, 0.3, 3), (0, hips0.y - WALL_FACE - 0.15, 1.5), (0, 0, 0))
    sun = bpy.data.objects.new("SV_Sun", bpy.data.lights.new("SV_Sun", "SUN"))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
    bpy.context.collection.objects.link(sun)
    wall.hide_render = False
    for k, tag in ((1, "a_windup"), (7, "b_rise"), (13, "c_hit"), (21, "d_retract"), (27, "e_return"), (34, "f_late")):
        scene.frame_set(k)
        for c, ctag in (("SV_Side2", "side"), ("FP_ViewCam", "own"), ("SV_Front", "front")):
            scene.camera = bpy.data.objects[c]
            scene.render.filepath = f"{OUT}/clip_{tag}_{ctag}.png"
            bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(wall)
    bpy.data.objects.remove(cam)
    bpy.data.objects.remove(sun)
    bpy.data.objects.remove(side2)

if MODE == "final":
    # KickWall.fbx: the armature alone, its action, IK muted; ArmPoses.fbx: every take, the guard among them.
    bpy.ops.object.select_all(action="DESELECT")
    for bp in pb:
        for c in bp.constraints:
            c.mute = True
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    rig.animation_data.action = act
    # The exporter writes each bone's node with the pose it has at the current frame, and a Humanoid clip's avatar takes its rest from
    # those nodes (the hips keep the file's own, SurvivorImport.UseModelRestPose): export from a frame before the clip where every bone
    # is at the model's rest (an extra key at frame 0, outside the range that is baked), or the hips rest comes out 18 degrees off.
    for bp in pb:
        bp.rotation_mode = "QUATERNION"
        bp.rotation_quaternion = (1, 0, 0, 0)
        bp.location = (0, 0, 0)
        bp.keyframe_insert("rotation_quaternion", frame=0)
        if bp.parent is None:
            bp.keyframe_insert("location", frame=0)
    scene.frame_start, scene.frame_end = 1, len(frames)
    scene.frame_set(0)
    bpy.ops.export_scene.fbx(filepath=OUT + "/KickWall.fbx", use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_use_all_bones=True,
                             bake_anim_force_startend_keying=True, apply_scale_options="FBX_SCALE_ALL", bake_anim_simplify_factor=0.0)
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
    bpy.ops.export_scene.fbx(filepath=OUT + "/ArmPoses.fbx", use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
                             bake_anim_force_startend_keying=True, apply_scale_options="FBX_SCALE_ALL", bake_anim_simplify_factor=0.0)
    for t in list(ad.nla_tracks):
        ad.nla_tracks.remove(t)
    ad.action = act
# The clip as joint positions, for the in-game check (KickWallClipPlayTests): every key, each joint head and the toe tip, in metres relative to
# the hips, in Unity's axes (x -> -x, y -> z, z -> -y: the rig faces -Y in Blender and +Z in the game).
JOINTS = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head", "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase", "RightUpLeg", "RightLeg", "RightFoot",
          "RightToeBase", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand"]
lines = ["time,joint,x,y,z"]
for k in range(1, len(frames) + 1):
    scene.frame_set(k)
    hips = mw @ pb[sname("Hips")].head
    t = round((k - 1) / FPS, 4)
    lines.append(f"{t},HipsAbsolute,{-hips.x:.4f},{hips.z:.4f},{-hips.y:.4f}")
    for j in JOINTS:
        v = mw @ pb[sname(j)].head - hips
        lines.append(f"{t},{j},{-v.x:.4f},{v.z:.4f},{-v.y:.4f}")
    v = mw @ pb[sname("RightToeBase")].tail - hips
    lines.append(f"{t},RightToeTip,{-v.x:.4f},{v.z:.4f},{-v.y:.4f}")
with open(OUT + "/kick_joints.csv", "w") as handle:
    handle.write("\n".join(lines) + "\n")
bpy.data.objects.remove(src)
bpy.ops.wm.save_as_mainfile(filepath=OUT + "/FP_Body_kick.blend")
