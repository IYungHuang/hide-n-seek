# The keycards: a thin rounded card with a worn 1960s punched face, made here (a generator cannot do anything this thin). 102 x 65 x 2.4 mm, sized to the model's hand like the other items.
# Run: blender -b --factory-startup --python tools/blender/card_model.py -- <out dir>
import bpy, bmesh, math, os, sys
import numpy as np

out = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
W, H, T, R = 0.065, 0.102, 0.0024, 0.005
SIZE = 1024
rng = np.random.default_rng(1965)


def outline():
    pts = []
    for cx, cz, a0 in ((W / 2 - R, H / 2 - R, 0), (-W / 2 + R, H / 2 - R, 90), (-W / 2 + R, -H / 2 + R, 180), (W / 2 - R, -H / 2 + R, 270)):
        for i in range(7):
            a = math.radians(a0 + i * 15)
            pts.append((cx + R * math.cos(a), cz + R * math.sin(a)))
    return pts


mesh = bpy.data.meshes.new('Card')
bm = bmesh.new()
uv = bm.loops.layers.uv.new('UV')
pts = outline()
front = [bm.verts.new((x, -T / 2, z)) for x, z in pts]   # faces -Y: the export's +Z
back = [bm.verts.new((x, T / 2, z)) for x, z in pts]
# The face takes the left half of the map, the back the right half, a strip of the edge colour between them.
def face_uv(x, z, right):
    u = (x / W + 0.5) * 0.48
    v = z / H + 0.5
    return (u + (0.5 if right else 0.0), v)


f = bm.faces.new(front)
for l in f.loops:
    l[uv].uv = face_uv(l.vert.co.x, l.vert.co.z, False)
f = bm.faces.new(list(reversed(back)))
for l in f.loops:
    l[uv].uv = face_uv(-l.vert.co.x, l.vert.co.z, True)
n = len(pts)
for i in range(n):
    f = bm.faces.new((front[i], back[i], back[(i + 1) % n], front[(i + 1) % n]))
    for l in f.loops:
        l[uv].uv = (0.49, 0.5)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for e in bm.edges:
    e.smooth = False
for f in bm.faces:
    f.smooth = True
bm.to_mesh(mesh)
bm.free()
ob = bpy.data.objects.new('Card', mesh)
bpy.context.scene.collection.objects.link(ob)
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
bpy.ops.export_scene.fbx(filepath=os.path.join(out, 'Card.fbx'), use_selection=True, axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'}, mesh_smooth_type='FACE')


def noise(scale, seed):
    r = np.random.default_rng(seed)
    small = r.random((SIZE // scale + 2, SIZE // scale + 2))
    ys = np.linspace(0, small.shape[0] - 1.001, SIZE)
    xs = np.linspace(0, small.shape[1] - 1.001, SIZE)
    y0, x0 = ys.astype(int), xs.astype(int)
    fy, fx = (ys - y0)[:, None], (xs - x0)[None, :]
    a = small[y0][:, x0]
    b = small[y0 + 1][:, x0]
    c = small[y0][:, x0 + 1]
    d = small[y0 + 1][:, x0 + 1]
    return (a * (1 - fx) + c * fx) * (1 - fy) + (b * (1 - fx) + d * fx) * fy


def rect(img, x0, y0, x1, y1, colour):
    """In face fractions (0..1 across the left half, y up)."""
    px0, px1 = int(x0 * 0.48 * SIZE), int(x1 * 0.48 * SIZE)
    py0, py1 = int(y0 * SIZE), int(y1 * SIZE)
    img[py0:py1, px0:px1, :3] = colour


def rect_back(img, x0, y0, x1, y1, colour):
    px0, px1 = int((0.5 + x0 * 0.48) * SIZE), int((0.5 + x1 * 0.48) * SIZE)
    py0, py1 = int(y0 * SIZE), int(y1 * SIZE)
    img[py0:py1, px0:px1, :3] = colour


def card(colour):
    img = np.ones((SIZE, SIZE, 4), dtype=np.float32)
    img[:, :, :3] = colour
    dark = np.array((0.03, 0.03, 0.035))
    paper = np.array((0.62, 0.6, 0.52))
    rect(img, 0.08, 0.76, 0.92, 0.92, paper)           # the label across the top
    for i, (a, b) in enumerate(((0.12, 0.7), (0.12, 0.52), (0.12, 0.82))):
        rect(img, a, 0.885 - i * 0.04, b, 0.895 - i * 0.04, dark)
    rect(img, 0.42, 0.965, 0.58, 0.985, dark)          # the lanyard slot
    rect(img, 0.08, 0.68, 0.92, 0.72, np.array(colour) * 0.45)
    # The punched code: the reader's holes, in rows, some punched and some not.
    r = np.random.default_rng(int(colour[0] * 100) + 7)
    for row in range(7):
        for col in range(9):
            x = 0.12 + col * 0.088
            y = 0.2 + row * 0.058
            if r.random() < 0.55:
                rect(img, x, y, x + 0.045, y + 0.034, dark)
            else:
                rect(img, x, y, x + 0.045, y + 0.034, np.array(colour) * 0.72)
    rect(img, 0.08, 0.07, 0.3, 0.14, np.array((0.62, 0.47, 0.2)))   # the brass contact
    rect(img, 0.1, 0.09, 0.28, 0.12, np.array((0.4, 0.3, 0.13)))
    rect_back(img, 0.0, 0.72, 1.0, 0.84, dark)         # the back's stripe
    rect_back(img, 0.1, 0.3, 0.9, 0.34, np.array(colour) * 0.6)
    rect_back(img, 0.1, 0.22, 0.7, 0.26, np.array(colour) * 0.6)
    # Wear: grime in blotches, the paint gone in flecks down to bare metal, scratches, rubbed edges.
    grime = noise(40, 1)[:, :, None]
    img[:, :, :3] *= 0.72 + 0.4 * grime
    fine = noise(3, 2)[:, :, None]
    flecks = ((noise(14, 3)[:, :, None] * 0.65 + fine * 0.35) > 0.8)
    img[:, :, :3] = np.where(flecks, np.array((0.42, 0.42, 0.4)) * (0.7 + 0.5 * fine), img[:, :, :3])
    for _ in range(90):
        x, y = rng.integers(0, SIZE, 2)
        a = rng.random() * math.pi
        length = int(rng.integers(20, 180))
        t = np.arange(length)
        xs = np.clip((x + t * math.cos(a)).astype(int), 0, SIZE - 1)
        ys = np.clip((y + t * math.sin(a)).astype(int), 0, SIZE - 1)
        img[ys, xs, :3] = img[ys, xs, :3] * 0.5 + 0.28
    for half in (0.0, 0.5):
        px0, px1 = int(half * SIZE), int((half + 0.48) * SIZE)
        u = np.linspace(0, 1, px1 - px0)[None, :]
        v = np.linspace(0, 1, SIZE)[:, None]
        edge = np.minimum(np.minimum(u, 1 - u) * 0.65, np.minimum(v, 1 - v))
        rubbed = np.clip(1 - edge / 0.022, 0, 1) * (noise(5, 4)[:, px0:px1] > 0.35)
        img[:, px0:px1, :3] = img[:, px0:px1, :3] * (1 - rubbed[:, :, None]) + 0.45 * rubbed[:, :, None]
    return img, flecks[:, :, 0]


def save(pixels, name, colour):
    image = bpy.data.images.new(name, SIZE, SIZE, alpha=True)
    image.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
    image.pixels.foreach_set(pixels.reshape(-1))
    image.filepath_raw = os.path.join(out, name + '.png')
    image.file_format = 'PNG'
    image.save()


blue, flecks = card((0.05, 0.13, 0.36))
red, _ = card((0.34, 0.05, 0.05))
save(blue, 'Card_albedo', True)
save(red, 'Card_red_albedo', True)
metalgloss = np.zeros((SIZE, SIZE, 4), dtype=np.float32)
metalgloss[:, :, 3] = 0.38 + 0.15 * noise(30, 6)
metalgloss[:, :, 0:3] = np.where(flecks[:, :, None], 0.9, 0.0)
metalgloss[:, :, 3] = np.where(flecks, 0.55, metalgloss[:, :, 3])
save(metalgloss, 'Card_metalgloss', False)
normal = np.ones((SIZE, SIZE, 4), dtype=np.float32)
normal[:, :, 0] = 0.5 + 0.02 * (noise(4, 7) - 0.5)
normal[:, :, 1] = 0.5 + 0.02 * (noise(4, 8) - 0.5)
save(normal, 'Card_normal', False)
