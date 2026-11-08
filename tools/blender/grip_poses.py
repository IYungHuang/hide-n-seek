# Hand grips by measured contact (backlog B-034). Run: blender -b FP_Body_peek.blend --python tools/blender/grip_poses.py -- <out dir> <grip,grip,...> [export]
import bpy, sys, os, math, json
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index('--') + 1:]
sp = args[0]
wanted = args[1].split(',')
ns = globals()
exec(bpy.data.texts['sv_pose_lib'].as_string(), ns)
exec(bpy.data.texts['sv_pose_lib2'].as_string().replace('import json', ''), ns)
ns['json'] = json
exec(open(os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('--python') + 1])), 'grip_lib.py')).read(), ns)
# FP_Body_kick.blend leaves a clip assigned to the rig, which would put the pose back at every update: pose by hand only.
if rig.animation_data is not None:
    rig.animation_data.action = None
scene = bpy.context.scene
scene.render.resolution_x = 960
scene.render.resolution_y = 540
scene.render.image_settings.file_format = 'PNG'


def mat(name, rgba):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs[0].default_value = rgba
    return m


skin = mat('draftskin', (0.62, 0.5, 0.42, 1))
steel = mat('draftsteel', (0.35, 0.36, 0.38, 1))
for o in bpy.data.objects:
    if o.name.startswith('SV_') and o.type == 'MESH':
        o.hide_render = True
    if o.type == 'MESH' and o.name.startswith('Body'):
        o.data.materials.clear()
        o.data.materials.append(skin)
side = 'Right'
ITEMS = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index('--python') + 1])))), 'Assets', 'Resources', 'Items')
upd = bpy.context.view_layer.update
RESULT = {}


def pose_hand(wrist, elbow, fingers, palm):
    reset_all()
    pb['mixamorig:LeftForeArm'].constraints[0].mute = True
    arm(side, wrist, elbow)
    bake_visual()
    orient(side, fingers, palm)
    upd()


def shoot(name, item_centre, back_from, palm_from):
    for cam, tag in (('FP_ViewCam', 'own'),):
        scene.camera = bpy.data.objects[cam]
        scene.render.filepath = f'{sp}/{name}_{tag}.png'
        bpy.ops.render.render(write_still=True)
    for tag, frm in (('back', back_from), ('palm', palm_from)):
        scene.camera = look_at_camera('SV_Grip' + tag, item_centre, frm, 60)
        scene.render.filepath = f'{sp}/{name}_{tag}.png'
        bpy.ops.render.render(write_still=True)


REACH_WEIGHT = 0.0004
WRIST_FREE = 25.0  # degrees between forearm and hand that cost nothing


def fit_wrist(wrist, fingers):
    """A wrist bends about 20 degrees toward the thumb: the forearm has to come up nearly in line with the hand. Near where the hand was wanted, the place whose forearm lies most in line
    with the fingers' direction; the elbow is wanted straight behind it. The arm's own lengths decide how far that can go. Returns the wrist and the elbow."""
    along = Vector(fingers).normalized()
    forearm = 0.26
    best = None
    for dx in (-0.06, 0.0, 0.06):
        for dy in (0.0, 0.04, 0.08):
            for dz in (-0.06, 0.0, 0.06):
                w = Vector(wrist) + Vector((dx, dy, dz))
                e = w - along * forearm
                reset_all()
                pb['mixamorig:LeftForeArm'].constraints[0].mute = True
                got = arm(side, tuple(w), tuple(e))
                f = (w - got).normalized()
                off = max(0.0, math.degrees(f.angle(along)) - WRIST_FREE) + 200 * (w - Vector(wrist)).length
                if best is None or off < best[0]:
                    best = (off, w, e)
    return tuple(best[1]), tuple(best[2])


def power_grip(name, wrist, elbow, fingers, palm, head_in_hand, radius, length, along, thumb_target, slide=0.0, fit=True):
    """A fist round a cylinder: head_in_hand is the way its head points in the hand's frame (x to the index side, y to the knuckles, z to the palm), along how far along y its axis crosses the palm (m from the wrist)."""
    if fit:
        wrist, elbow = fit_wrist(wrist, fingers)
    pose_hand(wrist, elbow, fingers, palm)
    o, x, y, z, middle = hand_frame(pb, mw, side)
    sign = flex_sign(pb, mw, side, z)
    d = (x * head_in_hand[0] + y * head_in_hand[1] + z * head_in_hand[2]).normalized()
    # Across the base of the fingers: where in the palm is searched, so that every finger's bones lie on the surface with none inside it.
    best = None
    for along_try in [(middle - o).length - i * 0.004 for i in range(2, 14)]:
        for pad in (0.006, 0.010, 0.014):
            centre_try = o + y * along_try + z * (radius + pad) + d * slide
            total = 0.0
            for f in FINGERS:
                wrap_finger(pb, mw, side, f, centre_try, d, radius, sign)
                total += finger_cost(pb, mw, side, f, centre_try, d, radius)
                # A firm grip: the farther round the item the fingertips come, the better, against a little air under the first bones.
                tip_rel = mw @ pb[f'mixamorig:RightHand{f}3'].tail - centre_try
                total += REACH_WEIGHT * (1 - math.degrees(math.atan2(-tip_rel.dot(y), tip_rel.dot(z))) / 90)
            if best is None or total < best[0]:
                best = (total, along_try, pad, centre_try)
    _, along, pad, centre = best
    report = wrap_fist(pb, mw, side, centre, d, radius, sign)
    reach = {}
    for f in FINGERS:
        tip_rel = mw @ pb[f'mixamorig:RightHand{f}3'].tail - centre
        reach[f] = round(math.degrees(math.atan2(-tip_rel.dot(y), tip_rel.dot(z))) + 90)
    print('GRIPPLACE', name, 'along', round(along, 4), 'knuckle', round((middle - o).length, 4), 'pad', pad, 'wrap degrees (90 front, 180 at the wrist side)', reach, 'bones', [round((mw @ pb[f'mixamorig:RightHandMiddle{i}'].tail - mw @ pb[f'mixamorig:RightHandMiddle{i}'].head).length, 4) for i in (1, 2, 3)])
    upd()
    tip = thumb_target(o, x, y, z, centre, d, radius)
    miss, thumb_state = wrap_thumb(pb, mw, side, tip, centre, d, radius, length / 2)
    upd()
    thumb_tip = mw @ pb['mixamorig:RightHandThumb3'].tail
    print('GRIP', name, 'sign', sign, 'gaps mm', report, 'thumb miss mm', round(miss * 1000, 1), 'thumb gap mm', round((seg_line(thumb_tip, thumb_tip, centre, d) - radius - SKIN) * 1000, 1), 'thumb', [round(v) for v in thumb_state])
    forearm_dir = (o - mw @ pb['mixamorig:RightForeArm'].head).normalized()
    print('GRIPVEC', name, 'elbow', mw @ pb['mixamorig:RightForeArm'].head, 'wrist', o, 'forearm', forearm_dir, 'y', y, 'x', x, 'z', z)
    print('GRIPWRIST', name, 'bend degrees', round(math.degrees(forearm_dir.angle(y))), 'toward palm', round(math.degrees(math.asin(max(-1, min(1, forearm_dir.dot(z)))))), 'toward index', round(math.degrees(math.asin(max(-1, min(1, forearm_dir.dot(x)))))))
    print('GRIPSKIN', name, skin_gaps(pb, mw, side, centre, d, radius, length / 2))
    add = add_cylinder('SV_Item_' + name, centre, d, radius, length, steel)
    RESULT[name] = dict(center=[round((centre - o).dot(a), 4) for a in (x, y, z)], axis=[round(d.dot(a), 4) for a in (x, y, z)], radius=radius, length=length)
    print('GRIPITEM', name, RESULT[name], 'head world', d, 'wrist', o)
    for tag, frm in (('front', centre + z * 0.42), ('thumb', centre + x * 0.32 + z * 0.2)):
        scene.camera = look_at_camera('SV_Grip' + tag, centre, frm, 60)
        scene.render.filepath = f'{sp}/{name}_{tag}.png'
        bpy.ops.render.render(write_still=True)
    return add, centre


def fingers_for(head, palm, across, lean):
    """The way the fingers point so that an item whose head is -across x - lean y in the hand's frame points along head, the palm facing palm."""
    d = Vector(head).normalized()
    z = Vector(palm)
    z = (z - d * z.dot(d)).normalized()
    e = z.cross(d)
    return tuple(-lean * d - across * e)


def on_the_fingers(o, x, y, z, centre, d, r):
    """The thumb's tip lies on the backs of the index and middle fingers' second bones, outside the shaft: it locks the fist (the user's reference)."""
    index = mw @ pb['mixamorig:RightHandIndex3'].tail
    middle = mw @ pb['mixamorig:RightHandMiddle3'].tail
    at = index.lerp(middle, 0.25)
    q = at - centre
    q = q - d * q.dot(d)
    return at + q.normalized() * (2 * SKIN)


def item_model(name, centre, d, front, colour=None):
    """The game's model where the hand holds it (origin on the axis, head along d, marked side along front), for the drafts."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ITEMS, name + '.fbx'))
    ob = [o for o in bpy.data.objects if o not in before and o.type == 'MESH'][0]
    # As the file has it: head +Y, marked side +Z, in centimetres.
    y = d.normalized()
    z = (front - y * front.dot(y)).normalized()
    x = y.cross(z)
    ob.matrix_world = Matrix.Translation(centre) @ Matrix((x, y, z)).transposed().to_4x4() @ Matrix.Scale(0.01, 4)
    m = bpy.data.materials.new(name + 'Draft')
    m.use_nodes = True
    n = next(k for k in m.node_tree.nodes if k.type == 'BSDF_PRINCIPLED')
    t = m.node_tree.nodes.new('ShaderNodeTexImage')
    t.image = bpy.data.images.load(os.path.join(ITEMS, name + '_albedo.png'))
    m.node_tree.links.new(t.outputs[0], n.inputs['Base Color'])
    n.inputs['Metallic'].default_value = 0.6
    n.inputs['Roughness'].default_value = 0.45
    ob.data.materials.clear()
    ob.data.materials.append(m)
    bpy.context.view_layer.objects.active = None
    return ob


def show_on_hand(names, c, item, front_in_hand, cams):
    """The drafts of a grip with its real models in place of the cylinder."""
    o, x, y, z, middle = hand_frame(pb, mw, side)
    d = (item.rotation_quaternion @ Vector((0, 0, 1))).normalized()
    item.hide_render = True
    for name in names:
        front = x * front_in_hand[0] + y * front_in_hand[1] + z * front_in_hand[2]
        model = item_model(name, c, d, front)
        for tag, frm in cams(o, x, y, z, c):
            scene.camera = bpy.data.objects['FP_ViewCam'] if frm is None else look_at_camera('SV_Grip' + tag, c, frm, 60)
            scene.render.filepath = f'{sp}/{name}_{tag}.png'
            bpy.ops.render.render(write_still=True)
        model.hide_render = True


def hand_views(o, x, y, z, c):
    return (('own', None), ('front', c + z * 0.42), ('thumb', c + x * 0.32 + z * 0.2), ('back', c - z * 0.4))


def on_the_can(o, x, y, z, centre, d, r):
    """Too thick for the thumb to meet the fingertips: its pad lies on the front of the can, toward the wrist from them and on the index's side of the fist, closing the ring as far as it goes."""
    n = (z - y * 0.45).normalized()
    n = (n - d * n.dot(d)).normalized()
    along = x - d * 0.0
    return centre + n * (r + SKIN) + along * 0.022


def flashlight():
    # The user's reference: reverse grip, the head out of the little-finger side, the tail at the thumb. The model's handle is 38 mm across; its switch faces the wrist side of the fist, between the
    # fingertips and the heel of the hand, where no finger lies. The torch points forward and a little inward, so the head is seen past the fist.
    across, lean = 0.99, 0.12
    head = (0.28, -1.0, -0.30)
    palm = (1.0, 0.28, 0.05)
    wrist = (-0.17, -0.37, 1.47)
    elbow = (-0.24, -0.22, 1.22)
    item, c = power_grip('flashlight', wrist, elbow, fingers_for(head, palm, across, lean), palm, (-across, -lean, 0.0), 0.023, 0.222, 0.105, on_the_fingers, fit=False)
    make_save('flashlight')
    o, x, y, z, middle = hand_frame(pb, mw, side)
    d = (item.rotation_quaternion @ Vector((0, 0, 1))).normalized()
    RESULT['flashlight']['front'] = [0.0, -1.0, 0.0]
    item.hide_render = True
    model = item_model('Flashlight', c, d, -y)
    print('GRIPTORCH head', d, 'centre', c)
    for tag, frm in (('own', None), ('front', c + z * 0.42), ('thumb', c + x * 0.32 + z * 0.2)):
        scene.camera = bpy.data.objects['FP_ViewCam'] if frm is None else look_at_camera('SV_Grip' + tag, c, frm, 60)
        scene.render.filepath = f'{sp}/flashlight_{tag}.png'
        bpy.ops.render.render(write_still=True)
    model.hide_render = True


def canister():
    # The same closed fist as the flashlight: the fingers round the can, the thumb over their tips, not stretched to the top, which opened the hand.
    # The hand as for the pen, which reads as a grip from the eye: the can's top leans back toward the eye, the fingers are seen on its side.
    top, palm = (-0.25, 0.45, 0.85), (1.0, 0.28, 0.05)
    # 55 mm across: the model's hand is 23 cm from wrist to fingertip on a 1.8 m body (about 1.2 times a real one), and the items are made to that hand.
    r, length = 0.0276, 0.137
    item, c = power_grip('canister', (-0.15, -0.43, 1.53), (-0.33, -0.30, 1.28), fingers_for(top, palm, -0.98, -0.15), palm, (0.98, 0.15, 0.0), r, length, 0.082, on_the_can, slide=0.0)
    make_save('canister')
    show_on_hand(['Smoke', 'Beacon'], c, item, (0.0, 0.0, -1.0), hand_views)
    item.hide_render = True


def syringe():
    # The user's reference: an auto-injector in a fist, the working end down out of the little-finger side, the thumb on the cap, the wrist straight.
    # The placeholder is a pen now, 30 mm thick, not a thin syringe.
    head = (0.25, -0.45, -0.85)
    palm = (1.0, 0.28, 0.05)
    r, length = 0.018, 0.18
    item, c = power_grip('syringe', (-0.15, -0.43, 1.53), (-0.33, -0.30, 1.28), fingers_for(head, palm, 0.98, 0.15), palm, (-0.98, -0.15, 0.0), r, length, 0.100, on_the_fingers, slide=0.0)
    make_save('syringe')
    show_on_hand(['Injector'], c, item, (0.0, -1.0, 0.0), hand_views)
    shoot('syringe', c, (c.x - 0.36, c.y - 0.08, c.z + 0.04), (c.x + 0.30, c.y - 0.22, c.z - 0.02))
    item.hide_render = True


def bar():
    # A fuse cell, a jammer or a crank handle: the same closed fist as the flashlight, the thumb over the fingertips, the head forward past the little finger.
    across, lean = 0.99, 0.12
    head = (0.28, -1.0, -0.30)
    palm = (1.0, 0.28, 0.05)
    r, length = 0.018, 0.19
    item, c = power_grip('bar', (-0.17, -0.37, 1.47), (-0.24, -0.22, 1.22), fingers_for(head, palm, across, lean), palm, (-across, -lean, 0.0), r, length, 0.100, on_the_fingers, fit=False)
    make_save('bar')
    show_on_hand(['Fuse', 'Jammer'], c, item, (0.0, -1.0, 0.0), hand_views)
    item.hide_render = True


def hold_take(name):
    """Puts the right hand in an approved take as it is (no solving), with the left arm resting: for fitting another item to a grip that is already approved."""
    reset_all()
    mute_ik()
    upd()
    load(name, ('Right',))
    upd()


def place_in_hand(model_name, grip_center, grip_axis, front_in_hand, tags=('own', 'front', 'thumb', 'back')):
    """The game's model where GripPlace puts it (centre and axis in the hand's frame), rendered from the eye and round the fist."""
    o, x, y, z, middle = hand_frame(pb, mw, side)
    c = o + x * grip_center[0] + y * grip_center[1] + z * grip_center[2]
    d = (x * grip_axis[0] + y * grip_axis[1] + z * grip_axis[2]).normalized()
    front = x * front_in_hand[0] + y * front_in_hand[1] + z * front_in_hand[2]
    model = item_model(model_name, c, d, front)
    views = {'own': None, 'front': c + z * 0.42, 'thumb': c + x * 0.32 + z * 0.2, 'back': c - z * 0.4}
    for tag in tags:
        frm = views[tag]
        scene.camera = bpy.data.objects['FP_ViewCam'] if frm is None else look_at_camera('SV_Grip' + tag, c, frm, 60)
        scene.render.filepath = f'{sp}/{model_name}_{tag}.png'
        bpy.ops.render.render(write_still=True)
    return model, c, d


def gel():
    # The breach gel is a 38 mm cartridge, 17 cm long: held as the approved bar take holds the fuse cell and the jammer (the same closed fist, the thumb over the
    # fingertips, the head forward past the little finger). Nothing is solved again, so the approved pose is not moved: this only shows the model in it.
    hold_take('bar')
    place_in_hand('Gel', (0.0, 0.1223, 0.028), (-0.9927, -0.1203, 0.0), (0.0, -1.0, 0.0))


def crowbar():
    # The crowbar, 65 cm, held at its taped middle in the approved bar take (the same closed fist), the chisel end forward past the little finger, the hook trailing back
    # past the thumb side. Nothing is solved again.
    hold_take('bar')
    place_in_hand('Crowbar', (0.0, 0.1223, 0.028), (-0.9927, -0.1203, 0.0), (0.0, -1.0, 0.0))


def loose_curl(values):
    for f, (a, b, cc) in values.items():
        curl(side, {f: (a, b, cc)})


def penknife():
    # Not a fighting knife: a small tool for a lock, held between the thumb and the side of the bent index, the point forward; the other fingers tuck away.
    fingers = (-0.05, -0.75, 0.65)
    palm = (0.6, -0.55, -0.55)
    pose_hand((-0.15, -0.42, 1.47), (-0.33, -0.27, 1.23), fingers, palm)
    o, x, y, z, middle = hand_frame(pb, mw, side)
    loose_curl({'Middle': (55, 70, 40), 'Ring': (65, 75, 45), 'Pinky': (70, 80, 45), 'Index': (35, 55, 30)})
    upd()
    a = mw @ pb['mixamorig:RightHandIndex2'].head
    b = mw @ pb['mixamorig:RightHandIndex3'].head
    side_of_index = x
    r = 0.008
    d = (y * 0.82 + x * 0.10 + z * 0.56).normalized()
    centre = a.lerp(b, 0.5) + side_of_index * (SKIN + r)
    miss, _ = wrap_thumb(pb, mw, side, centre + side_of_index * (r + SKIN) + d * -0.005, centre, d, r, 0.065, ["Middle", "Ring", "Pinky"])
    upd()
    length = 0.13
    centre = centre + d * 0.018
    item = add_cylinder('SV_Item_penknife', centre, d, r, length, steel)
    RESULT['penknife'] = dict(center=[round((centre - o).dot(k), 4) for k in (x, y, z)], axis=[round(d.dot(k), 4) for k in (x, y, z)], radius=r, length=length)
    print('GRIP penknife thumb miss mm', round(miss * 1000, 1), 'head world', d)
    make_save('penknife')
    shoot('penknife', centre, (centre.x - 0.30, centre.y - 0.08, centre.z + 0.16), (centre.x + 0.26, centre.y - 0.22, centre.z - 0.02))
    item.hide_render = True


def card():
    # A key card pinched by a corner: the thumb's pad on one face, the side of the bent index on the other, the rest of the hand closed; the face
    # turned a little toward the view.
    fingers = (0.02, -0.78, 0.62)
    palm = (0.70, -0.45, -0.55)
    pose_hand((-0.15, -0.40, 1.47), (-0.33, -0.25, 1.23), fingers, palm)
    o, x, y, z, middle = hand_frame(pb, mw, side)
    loose_curl({'Index': (40, 65, 35), 'Middle': (60, 75, 40), 'Ring': (70, 80, 45), 'Pinky': (75, 85, 50)})
    upd()
    a = mw @ pb['mixamorig:RightHandIndex2'].head
    b = mw @ pb['mixamorig:RightHandIndex3'].head
    grip_point = a.lerp(b, 0.6) + x * SKIN
    miss, _ = wrap_thumb(pb, mw, side, grip_point + x * (0.002 + SKIN), grip_point, x, 0.001, 0.001, ['Middle', 'Ring', 'Pinky'])
    upd()
    # the card's long edge goes on past the fingers, its face square to the thumb's push (x)
    long_axis = (y * 0.95 + z * 0.30).normalized()
    short_axis = x.cross(long_axis).normalized()
    centre = grip_point + x * 0.001 + long_axis * 0.030 + short_axis * 0.012
    bpy.ops.mesh.primitive_cube_add(size=1, location=centre)
    item = bpy.context.active_object
    item.name = 'SV_Item_card'
    item.rotation_mode = 'QUATERNION'
    item.rotation_quaternion = Matrix((x, short_axis, long_axis)).transposed().to_quaternion()
    item.scale = (0.002, 0.054, 0.085)
    item.data.materials.append(steel)
    RESULT['card'] = dict(center=[round((centre - o).dot(k), 4) for k in (x, y, z)], thin=[round(x.dot(k), 4) for k in (x, y, z)], long=[round(long_axis.dot(k), 4) for k in (x, y, z)])
    print('GRIP card thumb miss mm', round(miss * 1000, 1))
    make_save('card')
    shoot('card', centre, (centre.x - 0.28, centre.y - 0.10, centre.z + 0.16), (centre.x + 0.24, centre.y - 0.24, centre.z))
    item.hide_render = True


def inject():
    # The injection (backlog B-034; the user's OK of the idea, 2026-11-07): the left forearm comes up across the view, the right fist with the pen raised over it
    # (inject_raise), then pressed down onto the forearm with the thumb on the cap (inject_stab). Both arms.
    # The fist in line with the forearm that comes over from the right: the pen leaves it square to the forearm, leaning toward the left arm.
    head = (0.50, -0.15, -0.85)
    r, length = 0.018, 0.18
    # The right hand goes where it reads well in the view; the left forearm is then brought under the pen's tip, the fist raised over it for the first pose.
    forearm_way = Vector((0.02, -0.50, 1.50)) - Vector((0.26, -0.30, 1.32))
    stab_wrist = Vector((0.07, -0.37, 1.53))
    elbow = Vector((-0.16, -0.28, 1.36))
    land = None
    fist = {}
    for name, lift in (('inject_stab', 0.0), ('inject_raise', 0.09)):
        wrist = stab_wrist + Vector((0, 0, lift))
        reset_all()
        pb['mixamorig:LeftForeArm'].constraints[0].mute = True
        along = (wrist - arm(side, tuple(wrist), tuple(elbow))).normalized()
        # palm = pen's tail x forearm, so the hand's long axis lies along the forearm
        palm = tuple((-Vector(head).normalized()).cross(along))
        item, c = power_grip(name, tuple(wrist), tuple(elbow), fingers_for(head, palm, 0.98, 0.15), palm, (-0.98, -0.15, 0.0), r, length, 0.100, on_the_fingers, slide=0.0, fit=False)
        d = (item.rotation_quaternion @ Vector((0, 0, 1))).normalized()
        tip = c + d * (length * 0.5)
        if land is None:
            land = tip - Vector((0, 0, 0.045))
        left_elbow = land - forearm_way * 0.55
        left_wrist = land + forearm_way * 0.45
        print('INJECT', name, 'tip', tip, 'over the arm by mm', round((tip - land).length * 1000, 1), 'wrist', wrist)
        right = finger_basis('Right')
        pose_left = pb['mixamorig:LeftForeArm'].constraints[0]
        pose_left.mute = False
        arm('Left', tuple(left_wrist), tuple(left_elbow))
        bake_visual()
        orient('Left', tuple((left_wrist - left_elbow).normalized()), (0.2, 0.3, -1.0))
        curl('Left', {'Index': (35, 45, 30), 'Middle': (38, 48, 30), 'Ring': (40, 50, 30), 'Pinky': (42, 52, 30)})
        set_basis(right)
        upd()
        make_save(name)
        shoot(name, c, (c.x - 0.30, c.y - 0.42, c.z + 0.10), (c.x + 0.42, c.y - 0.05, c.z + 0.05))
        item.hide_render = True


def throw():
    # The wind-up and the release of the throw, the arms taken from the user's Mixamo "Throw" (reference_grips/Throw.fbx; "only part of it"): the arms' turn against the
    # chest. Its trunk, which turns 60 degrees, and its legs are left out: the first person keeps the view. The right hand keeps the canister's grip (run canister first).
    fist = finger_basis('Right')
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.expanduser('~/Downloads/3d準備/reference_grips/Throw.fbx'), automatic_bone_orientation=False)
    clip = [o for o in bpy.data.objects if o not in before and o.type == 'ARMATURE'][0]
    new = [o for o in bpy.data.objects if o not in before]
    chain = ['Shoulder', 'Arm', 'ForeArm', 'Hand']
    saved = {}
    # The start stays the take it was (at frames 13-19 the hand is low and behind, out of the view). The left arm is from a little later than the right, where it has come up in front.
    for name, frames in (('aim', {'Right': 25, 'Left': 28}), ('aim_release', {'Right': 28, 'Left': 31})):
        saved[name] = {}
        for sd in ('Right', 'Left'):
            scene.frame_set(frames[sd])
            upd()
            chest = (clip.matrix_world.to_3x3() @ clip.pose.bones['mixamorig:Spine2'].matrix.to_3x3()).normalized()
            for bone_name in chain:
                n = f'mixamorig:{sd}{bone_name}'
                saved[name][n] = chest.transposed() @ (clip.matrix_world.to_3x3() @ clip.pose.bones[n].matrix.to_3x3()).normalized()
    for o in new:
        bpy.data.objects.remove(o)
    scene.frame_set(1)
    for name, rots in saved.items():
        reset_all()
        mute_ik()
        upd()
        chest = (mw.to_3x3() @ pb['mixamorig:Spine2'].matrix.to_3x3()).normalized()
        for n in [f'mixamorig:{sd}{b}' for sd in ('Right', 'Left') for b in chain]:
            bone_ = pb[n]
            bone_.rotation_mode = 'QUATERNION'
            head_ = bone_.matrix.translation.copy()
            world = chest @ rots[n]
            local = mw.to_3x3().inverted() @ world
            scale = bone_.matrix.to_3x3().to_scale()
            m = local.to_4x4()
            m.translation = head_
            bone_.matrix = m
            upd()
        set_basis(fist)
        upd()
        print('THROW', name, 'R hand', bone('RightHand'), 'L hand', bone('LeftHand'))
        make_save(name)
        c = bone('RightHand')
        shoot(name, c, (0.0, -1.6, 1.5), (-1.5, -0.2, 1.5))


def make_save(name):
    save(name)
    make_action(name)
    rig.animation_data.action = None


for g in wanted:
    ns[g]()
print('RESULTS', json.dumps(RESULT))
if len(args) > 2 and args[2] == 'export':
    open(sp + '/grips.json', 'w').write(json.dumps(RESULT, indent=1))
    ad = rig.animation_data
    ad.action = None
    names = sorted(a.name for a in bpy.data.actions if a.name.startswith('ArmPose_'))
    for n in names:
        t = ad.nla_tracks.new()
        t.name = n
        act = bpy.data.actions[n]
        st = t.strips.new(n, 1, act)
        st.action_frame_start, st.action_frame_end = 1, 2
        st.frame_end = 2
    print('TAKES', len(names))
    bpy.ops.object.select_all(action='DESELECT')
    for b in pb:
        for c in b.constraints:
            c.mute = True
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=sp + '/ArmPoses.fbx', use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, apply_scale_options='FBX_SCALE_ALL', bake_anim_simplify_factor=0.0)
    for t in list(ad.nla_tracks):
        ad.nla_tracks.remove(t)
    for o in list(bpy.data.objects):
        if o.name.startswith('SV_Item_') or o.name.startswith('SV_Grip'):
            bpy.data.objects.remove(o)
    bpy.ops.wm.save_as_mainfile(filepath=sp + '/FP_Body_grips_saved.blend')
