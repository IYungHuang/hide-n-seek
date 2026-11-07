# Held item models (backlog B-034): low-poly, built from code so a size can change. Each item's origin is the middle of its length and its long axis +Z (head up), as the grips expect.
# Run: blender -b --factory-startup --python tools/blender/item_models.py -- <out dir>
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

out = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
SEGMENTS = 32


def material(name, colour, metal=0.0, rough=0.6, glow=0.0):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')
    n.inputs['Base Color'].default_value = (*colour, 1)
    n.inputs['Metallic'].default_value = metal
    n.inputs['Roughness'].default_value = rough
    if glow:
        n.inputs['Emission Color'].default_value = (*colour, 1)
        n.inputs['Emission Strength'].default_value = glow
    return m


STEEL = material('Steel', (0.55, 0.56, 0.58), 1.0, 0.38)
DARK_STEEL = material('DarkSteel', (0.13, 0.14, 0.15), 0.9, 0.5)
RUBBER = material('Rubber', (0.025, 0.025, 0.027), 0.0, 0.85)
BRASS = material('Brass', (0.62, 0.46, 0.2), 1.0, 0.42)
OLIVE = material('Olive', (0.13, 0.16, 0.08), 0.0, 0.65)
GUNMETAL = material('Gunmetal', (0.08, 0.09, 0.1), 0.7, 0.55)
WHITE_PAINT = material('WhitePaint', (0.72, 0.72, 0.66), 0.0, 0.6)
LENS = material('Lens', (0.75, 0.82, 0.8), 0.0, 0.08)
GLASS = material('Glass', (0.35, 0.42, 0.4), 0.0, 0.12)
LED_RED = material('LedRed', (0.9, 0.05, 0.03), 0.0, 0.3, 1.5)
LED_AMBER = material('LedAmber', (0.95, 0.5, 0.05), 0.0, 0.3, 1.5)
RED_PAINT = material('RedPaint', (0.55, 0.05, 0.06), 0.0, 0.5)
ORANGE_PAINT = material('OrangePaint', (0.8, 0.28, 0.03), 0.0, 0.5)
YELLOW = material('Yellow', (0.85, 0.6, 0.05), 0.0, 0.5)
BLUE_CARD = material('BlueCard', (0.06, 0.16, 0.55), 0.0, 0.45)
RED_CARD = material('RedCard', (0.55, 0.06, 0.05), 0.0, 0.45)
CHIP = material('Chip', (0.7, 0.55, 0.2), 1.0, 0.35)
BLACK_STRIPE = material('BlackStripe', (0.01, 0.01, 0.01), 0.0, 0.4)


class Item:
    def __init__(self, name):
        self.name = name
        self.mesh = bpy.data.meshes.new(name)
        self.bm = bmesh.new()
        self.materials = []

    def slot(self, m):
        if m not in self.materials:
            self.materials.append(m)
        return self.materials.index(m)

    def lathe(self, m, profile, segments=SEGMENTS, at=Matrix.Identity(4)):
        """A body of revolution about +Z from (radius, z) points, closed at both ends."""
        s = self.slot(m)
        rings = []
        for r, z in profile:
            rings.append([self.bm.verts.new(at @ Vector((r * math.cos(2 * math.pi * i / segments), r * math.sin(2 * math.pi * i / segments), z))) for i in range(segments)])
        for a, b in zip(rings, rings[1:]):
            for i in range(segments):
                f = self.bm.faces.new((a[i], a[(i + 1) % segments], b[(i + 1) % segments], b[i]))
                f.material_index = s
        for ring, flip in ((rings[0], True), (rings[-1], False)):
            f = self.bm.faces.new(list(reversed(ring)) if flip else ring)
            f.material_index = s

    def box(self, m, size, at=Matrix.Identity(4)):
        s = self.slot(m)
        made = bmesh.ops.create_cube(self.bm, size=1.0, matrix=at @ Matrix.Diagonal((*size, 1)))
        for f in {f for v in made['verts'] for f in v.link_faces}:
            f.material_index = s

    def torus(self, m, major, minor, at=Matrix.Identity(4), segments=24, sides=8):
        s = self.slot(m)
        rings = []
        for i in range(segments):
            a = 2 * math.pi * i / segments
            ring = []
            for j in range(sides):
                b = 2 * math.pi * j / sides
                d = major + minor * math.cos(b)
                ring.append(self.bm.verts.new(at @ Vector((d * math.cos(a), d * math.sin(a), minor * math.sin(b)))))
            rings.append(ring)
        for i in range(segments):
            for j in range(sides):
                f = self.bm.faces.new((rings[i][j], rings[(i + 1) % segments][j], rings[(i + 1) % segments][(j + 1) % sides], rings[i][(j + 1) % sides]))
                f.material_index = s

    def done(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        for f in self.bm.faces:
            f.smooth = True
        for e in self.bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle() > math.radians(35):
                e.smooth = False
        self.bm.to_mesh(self.mesh)
        self.bm.free()
        for m in self.materials:
            self.mesh.materials.append(m)
        ob = bpy.data.objects.new(self.name, self.mesh)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def at(x=0.0, y=0.0, z=0.0):
    return Matrix.Translation((x, y, z))


def around_x(deg):
    return Matrix.Rotation(math.radians(deg), 4, 'X')


def around_y(deg):
    return Matrix.Rotation(math.radians(deg), 4, 'Y')


def flashlight():
    # 240 mm. The handle (34 mm across, knurled by rings) takes the lower 140 mm, the head flares to 60 mm with a scalloped bezel.
    it = Item('Flashlight')
    bottom, top = -0.12, 0.12
    it.lathe(RUBBER, [(0.009, bottom), (0.0155, bottom + 0.001), (0.0165, bottom + 0.004), (0.0165, bottom + 0.012)])
    z = bottom + 0.012
    prof = [(0.0165, z)]
    while z < 0.012:
        prof += [(0.0172, z + 0.001), (0.0172, z + 0.004), (0.0162, z + 0.005)]
        z += 0.005
    it.lathe(GUNMETAL, prof + [(0.0162, 0.016)])
    it.lathe(STEEL, [(0.0162, 0.016), (0.0165, 0.018), (0.0158, 0.022), (0.017, 0.024), (0.0158, 0.027), (0.017, 0.029), (0.0158, 0.032)])
    it.lathe(GUNMETAL, [(0.0158, 0.032), (0.021, 0.05), (0.028, 0.072), (0.029, 0.098)])
    it.lathe(STEEL, [(0.029, 0.098), (0.0305, 0.1), (0.0305, 0.112), (0.0285, 0.114), (0.0285, 0.116)])
    it.lathe(LENS, [(0.0262, 0.112), (0.0262, 0.115), (0.0, 0.115)])
    for i in range(6):
        a = i * 60
        it.box(STEEL, (0.012, 0.0045, 0.007), Matrix.Rotation(math.radians(a), 4, 'Z') @ at(0.0285, 0, top - 0.0045))
    return it.done()


def smoke_can():
    # 110 mm with its fuse; a body of 46 mm in olive with a pale band, a striker lever down the side and a ring on a pin.
    it = Item('SmokeCan')
    b, t = -0.055, 0.022
    it.lathe(DARK_STEEL, [(0.018, b), (0.0225, b + 0.001), (0.023, b + 0.003), (0.023, b + 0.005)])
    it.lathe(OLIVE, [(0.023, b + 0.005), (0.023, -0.012), (0.0232, -0.012)])
    it.lathe(WHITE_PAINT, [(0.0232, -0.012), (0.0232, 0.002)])
    it.lathe(OLIVE, [(0.0232, 0.002), (0.023, 0.002), (0.023, t)])
    it.lathe(DARK_STEEL, [(0.023, t), (0.0238, t + 0.001), (0.0238, t + 0.004), (0.02, t + 0.006), (0.0115, t + 0.007)])
    it.lathe(STEEL, [(0.0115, t + 0.007), (0.0115, 0.044), (0.0095, 0.046), (0.0095, 0.05)])
    # vents round the fuse
    for i in range(4):
        it.lathe(BLACK_STRIPE, [(0.0022, t + 0.0058), (0.0022, t + 0.0066)], 10, Matrix.Rotation(math.radians(45 + i * 90), 4, 'Z') @ at(0.0155, 0, 0))
    # lever: over the fuse and down the side, on the thumb's side (-X)
    it.box(STEEL, (0.019, 0.012, 0.0016), at(-0.0085, 0, 0.052))
    it.box(STEEL, (0.0016, 0.012, 0.0177), at(-0.0208, 0, 0.044) @ around_y(25))
    it.box(STEEL, (0.0016, 0.012, 0.056), at(-0.0245, 0, 0.008))
    # pin and ring, out of the fuse on +Y
    it.lathe(STEEL, [(0.0009, 0.0), (0.0009, 0.022)], 8, at(0, 0, 0.04) @ around_x(-90))
    it.torus(BRASS, 0.0105, 0.0012, at(0, 0.032, 0.04) @ around_y(90))
    return it.done()


def decoy_beacon():
    # The same size as the can, a noise maker: a slotted speaker in the top half, a dome lamp and a push switch instead of a lever.
    it = Item('DecoyBeacon')
    b = -0.055
    it.lathe(RUBBER, [(0.019, b), (0.0235, b + 0.002), (0.0235, b + 0.012)])
    it.lathe(GUNMETAL, [(0.0235, b + 0.012), (0.023, b + 0.012), (0.023, -0.002)])
    z = -0.002
    prof = [(0.023, z)]
    for i in range(6):
        prof += [(0.0205, z + 0.0005), (0.0205, z + 0.0035), (0.023, z + 0.004), (0.023, z + 0.006)]
        z += 0.006
    it.lathe(DARK_STEEL, prof)
    it.lathe(GUNMETAL, [(0.023, z), (0.0235, z + 0.001), (0.0235, 0.04), (0.02, 0.043), (0.012, 0.044)])
    it.lathe(LED_AMBER, [(0.012, 0.044), (0.0115, 0.048), (0.008, 0.053), (0.0, 0.055)])
    it.lathe(RED_PAINT, [(0.006, 0.0), (0.006, 0.006), (0.0048, 0.0075), (0.0, 0.0075)], 16, at(0.018, 0, 0) @ around_y(90) @ at(-0.02, 0, 0.002))
    return it.done()


def injector(name, barrel, band):
    # 150 mm, 30 mm across: the cap on top (+Z, under the thumb), a window, a band, the guard the needle comes out of at the bottom.
    it = Item(name)
    it.lathe(DARK_STEEL, [(0.0, -0.075), (0.0085, -0.075), (0.009, -0.073), (0.009, -0.062), (0.0145, -0.058)])
    it.lathe(barrel, [(0.0145, -0.058), (0.015, -0.056), (0.015, -0.03)])
    it.lathe(band, [(0.0152, -0.03), (0.0152, -0.022)])
    it.lathe(barrel, [(0.015, -0.022), (0.015, 0.042), (0.0145, 0.044)])
    it.box(GLASS, (0.0016, 0.009, 0.034), at(0.0145, 0, 0.012))
    it.box(GLASS, (0.0016, 0.009, 0.034), at(-0.0145, 0, 0.012))
    z = 0.044
    prof = [(0.0125, z)]
    for i in range(3):
        prof += [(0.0135, z + 0.002), (0.0135, z + 0.004), (0.0125, z + 0.005)]
        z += 0.005
    it.lathe(RUBBER, prof)
    it.lathe(band, [(0.0125, z), (0.0135, z + 0.001), (0.0135, 0.07), (0.012, 0.073), (0.008, 0.075), (0.0, 0.075)])
    return it.done()


def card(name, colour):
    # 54 x 85 x 2 mm, with a chip, a black stripe and a punched slot. Long edge along +Z, face toward +X.
    it = Item(name)
    r = 0.004
    pts = []
    for cx, cz, a0 in ((0.027 - r, 0.0425 - r, 0), (-0.027 + r, 0.0425 - r, 90), (-0.027 + r, -0.0425 + r, 180), (0.027 - r, -0.0425 + r, 270)):
        for i in range(5):
            a = math.radians(a0 + i * 22.5)
            pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    s = it.slot(colour)
    front = [it.bm.verts.new((0.001, y, z)) for y, z in pts]
    back = [it.bm.verts.new((-0.001, y, z)) for y, z in pts]
    n = len(pts)
    for i in range(n):
        it.bm.faces.new((front[i], back[i], back[(i + 1) % n], front[(i + 1) % n])).material_index = s
    it.bm.faces.new(front).material_index = s
    it.bm.faces.new(list(reversed(back))).material_index = s
    it.box(CHIP, (0.0006, 0.014, 0.011), at(0.0012, -0.012, 0.012))
    it.box(BLACK_STRIPE, (0.0006, 0.054, 0.009), at(-0.0012, 0, 0.018))
    it.box(WHITE_PAINT, (0.0006, 0.03, 0.006), at(0.0012, 0.006, -0.024))
    it.box(BLACK_STRIPE, (0.0024, 0.012, 0.003), at(0, 0, 0.037))
    return it.done()


def lockpick():
    # 130 mm: a slim grooved handle (16 mm) and a hooked pick out of its head.
    it = Item('LockpickKit')
    z = -0.065
    prof = [(0.005, z), (0.0075, z + 0.002)]
    while z < 0.012:
        prof += [(0.008, z + 0.003), (0.008, z + 0.006), (0.007, z + 0.007)]
        z += 0.007
    it.lathe(RUBBER, prof + [(0.0065, z + 0.003)], 16)
    it.lathe(STEEL, [(0.0065, z + 0.003), (0.0045, z + 0.006), (0.0035, z + 0.009), (0.0012, z + 0.012)], 16)
    it.box(STEEL, (0.0016, 0.0008, 0.05), at(0, 0, 0.044))
    it.box(STEEL, (0.0052, 0.0008, 0.0016), at(-0.0022, 0, 0.0685) @ around_y(-25))
    return it.done()


def fuse_cell():
    # 160 mm, 30 mm across: brass end contacts, a glass waist with a filament, ribbed black collars.
    it = Item('FuseCell')
    it.lathe(BRASS, [(0.0, -0.08), (0.008, -0.08), (0.009, -0.078), (0.009, -0.07), (0.015, -0.068), (0.015, -0.058)])
    it.lathe(RUBBER, [(0.015, -0.058), (0.0155, -0.056), (0.0155, -0.042), (0.015, -0.04)])
    it.lathe(GLASS, [(0.015, -0.04), (0.0135, -0.038), (0.0135, 0.038), (0.015, 0.04)])
    it.lathe(LED_AMBER, [(0.0018, -0.036), (0.0018, 0.036)], 8)
    it.lathe(RUBBER, [(0.015, 0.04), (0.0155, 0.042), (0.0155, 0.056), (0.015, 0.058)])
    it.lathe(BRASS, [(0.015, 0.058), (0.015, 0.068), (0.009, 0.07), (0.009, 0.078), (0.008, 0.08), (0.0, 0.08)])
    return it.done()


def door_jammer():
    # 160 mm: a rubber-gripped steel bar ending in a wedge that goes under a leaf.
    it = Item('DoorJammer')
    it.lathe(DARK_STEEL, [(0.0, -0.08), (0.013, -0.08), (0.015, -0.078), (0.015, -0.07)], 20)
    z = -0.07
    prof = [(0.015, z)]
    while z < 0.02:
        prof += [(0.0152, z + 0.002), (0.0152, z + 0.006), (0.0142, z + 0.007)]
        z += 0.007
    it.lathe(RUBBER, prof, 20)
    it.lathe(STEEL, [(0.0142, z), (0.013, z + 0.002), (0.013, 0.036)], 20)
    s = it.slot(ORANGE_PAINT)
    v = [it.bm.verts.new(p) for p in ((-0.021, -0.016, 0.034), (0.021, -0.016, 0.034), (0.021, 0.016, 0.034), (-0.021, 0.016, 0.034), (-0.021, -0.016, 0.08), (0.021, -0.016, 0.08), (0.021, -0.012, 0.08), (-0.021, -0.012, 0.08))]
    for q in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (3, 0, 4, 7)):
        it.bm.faces.new([v[i] for i in q]).material_index = s
    return it.done()


def crank():
    # 160 mm grip that turns on a square shaft through an arm: the hand takes the handle, the arm and socket stand out of the top end.
    it = Item('ManualCrank')
    it.lathe(YELLOW, [(0.0, -0.08), (0.013, -0.08), (0.015, -0.078), (0.015, -0.02), (0.012, -0.018)], 20)
    it.lathe(STEEL, [(0.012, -0.018), (0.008, -0.016), (0.008, 0.04)], 16)
    it.box(DARK_STEEL, (0.07, 0.022, 0.012), at(0.028, 0, 0.044))
    it.lathe(DARK_STEEL, [(0.0, 0.0), (0.012, 0.0), (0.012, 0.02), (0.0, 0.02)], 20, at(0.058, 0, 0.05))
    it.box(BLACK_STRIPE, (0.012, 0.012, 0.004), at(0.058, 0, 0.0695))
    return it.done()


items = [flashlight(), smoke_can(), decoy_beacon(), injector('MedicalInjector', WHITE_PAINT, RED_PAINT), injector('AdrenalineShot', ORANGE_PAINT, BLACK_STRIPE),
         card('BlueKeycard', BLUE_CARD), card('RedKeycard', RED_CARD), lockpick(), fuse_cell(), door_jammer(), crank()]

scene = bpy.context.scene
try:
    scene.render.engine = 'BLENDER_EEVEE_NEXT'
except TypeError:
    scene.render.engine = 'BLENDER_EEVEE'
scene.render.resolution_x, scene.render.resolution_y = 640, 640
scene.render.image_settings.file_format = 'PNG'
world = bpy.data.worlds.new('w')
world.use_nodes = True
world.node_tree.nodes['Background'].inputs[0].default_value = (0.32, 0.33, 0.35, 1)
world.node_tree.nodes['Background'].inputs[1].default_value = 0.9
scene.world = world
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN'))
sun.data.energy = 3
sun.rotation_euler = (math.radians(50), 0, math.radians(35))
scene.collection.objects.link(sun)
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam'))
cam.data.lens = 85
scene.collection.objects.link(cam)
scene.camera = cam
for ob in items:
    ob.hide_render = True
for ob in items:
    ob.hide_render = False
    bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    centre = sum(bb, Vector()) / 8
    size = max((b - centre).length for b in bb)
    for tag, way in (('a', (1.0, -1.0, 0.45)), ('b', (-1.0, -0.6, 0.7))):
        d = Vector(way).normalized()
        cam.location = centre + d * size * 5.2
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(out, f'{ob.name}_{tag}.png')
        bpy.ops.render.render(write_still=True)
    ob.hide_render = True
    print('ITEM', ob.name, 'size mm', [round(x * 1000, 1) for x in ob.dimensions], 'faces', len(ob.data.polygons))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'Items.blend'))
