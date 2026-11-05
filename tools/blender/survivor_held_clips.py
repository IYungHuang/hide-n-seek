# The survivor's held and dragged clips, cut and composed from Mixamo takes (run headless):
#   Blender -b --python tools/blender/survivor_held_clips.py -- <source dir> <Walking.fbx> <output dir> <preview json>
# Sources (the user's downloads, kept in ~/Downloads/3d準備/survivor_held):
#   Taken Hostage - Victim: the yank. Being Strangled: the struggle and the collapse, and the trunk of the dragged clips.
#   Tripping / Stumble Backwards: the first stumble of a drag. Walking: the legs of the dragged loops.
# Everything works on tables of (location, rotation) per bone per frame in pose-bone (basis) terms, with forward kinematics of
# its own, so no scene evaluation decides anything and takes with different rests can be mixed.
import bpy, json, os, sys
from mathutils import Matrix, Quaternion, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, WALK, OUT, PREVIEW = argv
LEGS = ("UpLeg", "Leg", "Foot", "ToeBase", "Toe_End")
FPS = 30


def short(name):
    return name.split(":")[-1]


class Take:
    """One FBX's rest and its keys sampled per frame."""

    def __init__(self, path):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=path)
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        self.order = [b.name for b in arm.data.bones]  # parents come first
        self.parent = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
        self.rest = {}
        for b in arm.data.bones:
            self.rest[b.name] = b.parent.matrix_local.inverted() @ b.matrix_local if b.parent else b.matrix_local.copy()
        first, last = map(int, arm.animation_data.action.frame_range)
        scene = bpy.context.scene
        self.frames = []
        for f in range(first, last + 1):
            scene.frame_set(f)
            row = {}
            for p in arm.pose.bones:
                loc, rot, _ = p.matrix_basis.decompose()
                row[p.name] = (loc.copy(), rot.copy())
            self.frames.append(row)
        self.fps = scene.render.fps or FPS
        self.unit = 1.8 / self.height(self.frames[0])  # metres per armature unit, the standing body taken as 1.8 m

    def fk(self, row):
        m = {}
        for n in self.order:
            loc, rot = row[n]
            basis = Matrix.Translation(loc) @ rot.to_matrix().to_4x4()
            p = self.parent[n]
            m[n] = (m[p] if p else Matrix.Identity(4)) @ self.rest[n] @ basis
        return m

    def height(self, row):
        ys = [v.to_translation().y for v in self.fk(row).values()]
        return max(ys) - min(ys)

    def bone(self, tail):
        return next(n for n in self.order if short(n) == tail)

    def cut(self, a, b):
        return [dict(r) for r in self.frames[round(a * self.fps):round(b * self.fps) + 1]]


def convert(src, dst, row):
    """A row of src's in dst's rest: the same turn against the parent."""
    out = {}
    for n in dst.order:
        loc, rot = row[n]
        into = dst.rest[n].to_quaternion().inverted() @ src.rest[n].to_quaternion()
        out[n] = (loc.copy() * (src.unit / dst.unit), into @ rot)
    return out


def close_loop(frames, seconds, fps):
    """The last moments ease back to the first frame, so the clip loops."""
    n = min(len(frames) - 1, round(seconds * fps))
    first = frames[0]
    for i in range(n):
        t = (i + 1) / n
        row = frames[len(frames) - n + i]
        for b, (loc, rot) in row.items():
            row[b] = (loc.lerp(first[b][0], t), rot.slerp(first[b][1], t))
    return frames


def set_bone(take, row, m, name, wanted):
    """Basis of a bone so its armature-space matrix takes wanted's rotation; updates m below it."""
    parent = take.parent[name]
    frame = (m[parent] if parent else Matrix.Identity(4)) @ take.rest[name]
    basis = frame.inverted() @ wanted
    row[name] = (row[name][0], basis.to_quaternion())
    return m


def compose(take, walk_rows, walk, trunk_rows, hips_pitch_rows, stride, feet_ahead, hip_drop, heel_up, lean_share):
    """
    One stride of a dragged body: walking legs with a shorter stride whose feet land feet_ahead metres ahead of the hips, the toes
    up on the leading foot (heel_up degrees, the heel digging in), the hips hip_drop lower, and the trunk of the struggle.
    """
    unit = take.unit
    up, ahead = Vector((0, 1, 0)), Vector((0, 0, 1))
    hips = take.bone("Hips")
    out = []
    # Hips travel taken out of the walk: where the feet are against the hips is what counts.
    first, last = walk_rows[0][hips][0], walk_rows[-1][hips][0]
    mean_turn = None
    for t_row in hips_pitch_rows:
        q = t_row[hips][1]
        mean_turn = q if mean_turn is None else mean_turn.slerp(q, 0.5)
    walk_mean = None
    for w_row in walk_rows:
        q = w_row[hips][1]
        walk_mean = q if walk_mean is None else walk_mean.slerp(q, 0.5)
    lean = Quaternion().slerp(mean_turn @ walk_mean.inverted(), lean_share)
    ankles = {}
    for side in ("Left", "Right"):
        ankles[side] = []
        for i, w_row in enumerate(walk_rows):
            r = dict(w_row)
            drift = (last - first) * (i / max(1, len(walk_rows) - 1))
            r[hips] = (w_row[hips][0] - Vector((drift.x, 0, drift.z)), w_row[hips][1])
            m = take.fk(r)
            ankles[side].append(m[take.bone(side + "Foot")].to_translation() - Vector((m[hips].to_translation().x, 0, m[hips].to_translation().z)))
    all_z = [p.z for s in ankles.values() for p in s]
    mid = (max(all_z) + min(all_z)) / 2
    for i, w_row in enumerate(walk_rows):
        drift = (last - first) * (i / max(1, len(walk_rows) - 1))
        row = dict(w_row)
        t_row = trunk_rows[round(i * (len(trunk_rows) - 1) / max(1, len(walk_rows) - 1))]
        for n in take.order:
            if not any(short(n).endswith(l) for l in LEGS) and n != hips:
                row[n] = t_row[n]
        loc, rot = w_row[hips]
        row[hips] = (loc - Vector((drift.x, hip_drop / unit, drift.z)), lean @ rot)
        walking = dict(w_row)
        walking[hips] = (loc - Vector((drift.x, 0, drift.z)), rot)
        walk_m = take.fk(walking)
        m = take.fk(row)
        hx, hz = m[hips].to_translation().x, m[hips].to_translation().z
        for side in ("Left", "Right"):
            thigh, shin, foot = (take.bone(side + s) for s in ("UpLeg", "Leg", "Foot"))
            a = ankles[side][i]
            target = Vector((hx + a.x, a.y, hz + mid + (a.z - mid) * stride + feet_ahead / unit))
            hip_at, knee_at = m[thigh].to_translation(), m[shin].to_translation()
            l1 = (m[shin].to_translation() - hip_at).length
            l2 = (m[foot].to_translation() - knee_at).length
            to = target - hip_at
            d = min(to.length, (l1 + l2) * 0.995)
            along = to.normalized()
            x = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
            h = max(0.0, l1 * l1 - x * x) ** 0.5
            # The knee stays forward of the hip-ankle line: a knee off the walk's own side folds backwards when the foot moves far.
            hint = (knee_at - hip_at) - along * (knee_at - hip_at).dot(along)
            hint = hint + ahead * (0.25 * l1)
            hint = (hint - along * hint.dot(along)).normalized()
            knee = hip_at + along * x + hint * h
            ankle = hip_at + along * d
            for name, start, end, old_child in ((thigh, hip_at, knee, m[shin]), (shin, knee, ankle, m[foot])):
                bone_y = (m[name].to_3x3() @ Vector((0, 1, 0))).normalized()
                turn = bone_y.rotation_difference((end - start).normalized())
                wanted = Matrix.Translation(start) @ turn.to_matrix().to_4x4() @ Matrix.Translation(-m[name].to_translation()) @ m[name]
                set_bone(take, row, m, name, wanted)
                m = take.fk(row)
            # The foot keeps the walk's turn in the world, then the toes come up as it leads.
            lead = max(0.0, min(1.0, (target.z - hz) * unit / 0.25))
            low = max(0.0, min(1.0, 1.0 - (a.y * unit - 0.09) / 0.12))
            right = Vector((1, 0, 0))
            toes_up = Quaternion(right, -heel_up * lead * low * 3.14159265 / 180.0)
            foot_rot = toes_up.to_matrix() @ walk_m[foot].to_3x3()
            wanted = Matrix.Translation(m[foot].to_translation()) @ foot_rot.to_4x4()
            set_bone(take, row, m, foot, wanted)
            m = take.fk(row)
        out.append(row)
    return out


def write_clip(path_in, frames, take, name, fps):
    """Keys the table on a fresh import of the rest's own file and exports the armature alone."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path_in)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for o in list(bpy.data.objects):
        if o != arm:
            bpy.data.objects.remove(o)
    arm.animation_data_create()
    action = bpy.data.actions.new(name)
    arm.animation_data.action = action
    scene = bpy.context.scene
    scene.render.fps = fps
    scene.frame_start, scene.frame_end = 1, len(frames)
    for i, row in enumerate(frames):
        for p in arm.pose.bones:
            p.rotation_mode = "QUATERNION"
            loc, rot = row[p.name]
            p.rotation_quaternion = rot
            p.keyframe_insert("rotation_quaternion", frame=i + 1)
            if p.parent is None:
                p.location = loc
                p.keyframe_insert("location", frame=i + 1)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
                             bake_anim_force_startend_keying=True, apply_scale_options="FBX_SCALE_ALL", bake_anim_simplify_factor=0.0)
    print("OK", name, len(frames), "frames", round((len(frames) - 1) / fps, 2), "s")


def preview(take, frames):
    pts = []
    for row in frames:
        m = take.fk(row)
        pts.append({short(n): [v * take.unit for v in m[n].to_translation()] for n in take.order})
    return pts


strangled_path = os.path.join(SRC, "Being Strangled.fbx")
strangled = Take(strangled_path)
hostage = Take(os.path.join(SRC, "Taken Hostage - Victim.fbx"))
tripping = Take(os.path.join(SRC, "Tripping.fbx"))
stumble = Take(os.path.join(SRC, "Stumble Backwards.fbx"))
walking = Take(WALK)

walk_rows = [convert(walking, strangled, r) for r in walking.frames]
hips = strangled.bone("Hips")
travel = (walk_rows[-1][hips][0] - walk_rows[0][hips][0]) * strangled.unit
walk_seconds = (len(walk_rows) - 1) / walking.fps
print("WALK speed", round(travel.length / walk_seconds, 3), "m/s over", round(walk_seconds, 3), "s")

trunk = strangled.cut(8.1, 10.0)
pitch = strangled.cut(8.1, 12.5)
# Dragged toward what holds it: the hips behind the feet, heels in, leaning back as the struggle does.
forward = compose(strangled, walk_rows, walking, trunk, pitch, stride=0.7, feet_ahead=0.18, hip_drop=0.06, heel_up=24.0, lean_share=1.0)
# Shoved backward: the same walk run in reverse, the feet hurrying under a body that leans only a little.
backward = compose(strangled, list(reversed(walk_rows)), walking, trunk, pitch, stride=0.7, feet_ahead=-0.08, hip_drop=0.03, heel_up=0.0, lean_share=0.35)

clips = {
    "HeldYank": ([convert(hostage, strangled, r) for r in hostage.cut(0.75, 1.4)], hostage.fps),
    "HeldStruggle": (close_loop(strangled.cut(8.1, 12.5), 0.3, strangled.fps), strangled.fps),
    "HeldCollapse": (strangled.cut(13.0, 17.6), strangled.fps),
    "DragStumbleForward": ([convert(tripping, strangled, r) for r in tripping.cut(0.1, 0.7)], tripping.fps),
    "DragStumbleBack": ([convert(stumble, strangled, r) for r in stumble.cut(0.33, 0.62)], stumble.fps),
    "DraggedForward": (forward, walking.fps),
    "DraggedBack": (backward, walking.fps),
}
with open(PREVIEW, "w") as f:
    json.dump({k: {"fps": v[1], "frames": preview(strangled, v[0])} for k, v in clips.items()}, f)
for name, (frames, fps) in clips.items():
    write_clip(strangled_path, frames, strangled, name, fps)
