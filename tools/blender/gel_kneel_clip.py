# The one-knee kneel the survivor sinks into to stick a breach gel on a cracked wall (D-082, the user's second pick 2026-11-08: the pick-up squat sank the eyes 0.8 m
# and the hands out of the view), run headless on the file that holds the survivor rig:
#   blender -b ~/Downloads/3d準備/Survivor_PickUp.blend --python tools/blender/gel_kneel_clip.py -- <out dir>
# It writes <out dir>/GelKneel.fbx (the armature and its one action, 30 fps), <out dir>/gel_kneel_hold.json (every bone of the hold, and the numbers the game needs).
# Source (the user's skin-less Mixamo downloads, retargeted by copying each bone's world rotation onto Survivor_Rig by name, the hips' place too; nothing else):
#   down  "Kneeling Down.fbx" frames DOWN_FIRST..DOWN_LAST (its first 18 frames stand still; it ends sitting back on the heel, so only the part to hips 0.58 is used)
#   hold  "Pistol Kneeling Idle.fbx" (static): right knee on the floor, left knee up, torso upright; the arms are the gel takes' (tools/blender/gel_arm_poses.py)
#   rise  "Rifle Kneel To Stand.fbx" frames RISE_FIRST..38 (its hips are 0.51 there, like the idle's); "Standing.fbx" is not used.
# The hold's head is carried back 30 degrees (the idle's hangs forward of the shoulders: the lens, 0.14 m ahead of the axis, was 0.16 m from a wall the hands work at 0.37 m;
# raising it gives 0.28 m and 0.07 m of height). The planted foot: the survivor's LEFT foot (the front one) is where it is at the end of the descent (PF) for the whole clip. The idle has it 0.13 m further forward against
# the hips, and the rise's hips travel 0.11 m toward it, so the idle and the rise are laid in the descent's world with the left foot on PF (the body is moved, not the foot), and
# the seam frames (blended bone by bone) get a two-bone solve of the left leg onto PF. The game does not centre the hips over the capsule for this clip: the model's root
# stays where the capsule's axis is (+ the constants written to the json: the left ankle's place against the axis; the axis is under the hips of the hold), so the travel of
# the hips is the clip's and the foot does not slide. The capsule does NOT follow the rise's 0.2 m of hips travel: it stays, and when the clip ends the body (hung from the
# capsule again) glides back by that much. The arms: the descent's own, going over to the idle pose of the survivor's walk (hanging) from the seam on; the rise's rifle
# arms are not used.
import bpy, json, math, os, sys
from mathutils import Matrix, Quaternion, Vector

OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(OUT, exist_ok=True)
D = os.path.expanduser("~/Downloads/")
exec(open(os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("--python") + 1])), "gel_kneel_lib.py")).read())

DOWN_FIRST, DOWN_LAST = 18, 50
RISE_FIRST, RISE_LAST = 12, 38
DOWN_FRAMES = 21          # output frames 0..21: CrackRules.GelDownSeconds = 21 / 30 = 0.70 s
SEAM_DOWN = 8             # the last frames of the descent go over to the idle
RISE_AT = 49              # CrackRules.GelRiseAtSeconds = 49 / 30
SEAM_RISE = 5             # the first frames of the rise come from the idle
TOTAL = RISE_AT + (RISE_LAST - RISE_FIRST)      # 75 intervals: CrackRules.GelClipSeconds = 2.5 s
FPS = 30
IDLE_ARMS = "Clip_Idle"

for b in pb:
    for c in list(b.constraints):
        c.mute = True
rig.animation_data.action = bpy.data.actions[IDLE_ARMS]
scene.frame_set(1); upd()
idle_arms = {b.name: (b.location.copy(), b.rotation_quaternion.copy()) for b in pb if is_arm(b.name)}
rig.animation_data.action = None

down = grab(D + "Kneeling Down.fbx", range(DOWN_FIRST, DOWN_LAST + 1))
hold = grab(D + "Pistol Kneeling Idle.fbx", [60])[60]
rise = grab(D + "Rifle Kneel To Stand.fbx", range(RISE_FIRST, RISE_LAST + 1))

# the planted foot, in the descent's world
apply_row(down[DOWN_LAST]); PF = W("mixamorig:LeftFoot")
print("PF", tuple(round(v, 3) for v in PF))


def lay_on_pf(row):
    """Moves the whole body (the hips' place) so its left ankle is over PF in the plane."""
    apply_row(row)
    d = PF - W("mixamorig:LeftFoot")
    d.z = 0.0
    r = dict(row)
    hips = pb["mixamorig:Hips"]
    m = hips.matrix.copy()
    m.translation = m.translation + mw.to_3x3().inverted() @ d
    hips.matrix = m
    upd()
    r["mixamorig:Hips"] = (hips.location.copy(), hips.rotation_quaternion.copy())
    return r


hold = lay_on_pf(hold)
HEAD_BACK = float(os.environ.get("KNEEL_HEAD_BACK", "-30"))      # degrees, see tilt_head; the hold only
if HEAD_BACK:
    hold = tilt_head(hold, HEAD_BACK)
rise = {f: lay_on_pf(r) for f, r in rise.items()}


def down_row(s):
    a = int(math.floor(s)); b = min(a + 1, DOWN_LAST)
    return blend(down[a], down[b], s - a)


def ease(t):
    return t * t * (3 - 2 * t)


rows = []
for k in range(TOTAL + 1):
    if k <= DOWN_FRAMES:
        s = DOWN_FIRST + (DOWN_LAST - DOWN_FIRST) * k / DOWN_FRAMES
        row = down_row(s)
        t = ease(max(0.0, (k - (DOWN_FRAMES - SEAM_DOWN)) / SEAM_DOWN))
        arms = blend_arms(row, idle_arms, t)
        row = blend(row, hold, t)
    elif k < RISE_AT:
        row = hold; arms = idle_arms
    else:
        f = RISE_FIRST + (k - RISE_AT)
        row = rise[f]
        t = ease(min(1.0, (k - RISE_AT) / SEAM_RISE))
        row = blend(hold, row, t)
        arms = idle_arms
    row = with_arms(row, arms)
    row = lock_left_foot(row, PF)
    rows.append(row)

# numbers for the game and the arm takes
apply_row(rows[DOWN_FRAMES + 3])
hold_row = rows[DOWN_FRAMES + 3]
lf = W("mixamorig:LeftFoot"); hips_end = None
apply_row(rows[-1]); hips_end = W("mixamorig:Hips"); end_foot = W("mixamorig:LeftFoot")
apply_row(hold_row)
hold_hips = W("mixamorig:Hips")
# The capsule's axis is under the hips of the hold, where the hands work (the arm reaches the wall from there); the last frame has the hips travelled hips_end - axis
# toward the wall, and when the clip ends the body is hung from the capsule again (a glide of that length, reported).
axis = Vector((hold_hips.x, hold_hips.y, 0.0))
info = dict(PF=list(PF), axis=list(axis), hips_end=list(hips_end),
            foot_vs_axis_left=PF.x - axis.x, foot_vs_axis_ahead=axis.y - PF.y,
            ankle_z=PF.z, rise_travel_to_wall=axis.y - hips_end.y, total=TOTAL / FPS, down=DOWN_FRAMES / FPS, rise_at=RISE_AT / FPS)
print("INFO", json.dumps(info))
json.dump(dict(info=info, hold={n: {"loc": list(v[0]), "quat": list(v[1])} for n, v in hold_row.items()}), open(OUT + "/gel_kneel_hold.json", "w"))

act = bpy.data.actions.get("GelKneel")
if act:
    bpy.data.actions.remove(act)
act = bpy.data.actions.new("GelKneel"); act.use_fake_user = True
rig.animation_data.action = act
scene.frame_start, scene.frame_end = 1, len(rows)
for i, row in enumerate(rows):
    apply_row(row)
    for b in pb:
        b.keyframe_insert("rotation_quaternion", frame=i + 1)
        b.keyframe_insert("location", frame=i + 1)
bpy.ops.object.select_all(action="DESELECT"); rig.select_set(True); bpy.context.view_layer.objects.active = rig
for bp in pb:
    bp.rotation_mode = "QUATERNION"; bp.rotation_quaternion = (1, 0, 0, 0); bp.location = (0, 0, 0)
    bp.keyframe_insert("rotation_quaternion", frame=0)
    if bp.parent is None:
        bp.keyframe_insert("location", frame=0)
scene.frame_start, scene.frame_end = 1, len(rows)
scene.frame_set(0)
bpy.ops.export_scene.fbx(filepath=OUT + "/GelKneel.fbx", use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False, bake_anim=True,
                         bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_use_all_bones=True,
                         bake_anim_force_startend_keying=True, apply_scale_options="FBX_SCALE_ALL", bake_anim_simplify_factor=0.0)
print("EXPORTED", len(rows), "frames", TOTAL / FPS, "s")
