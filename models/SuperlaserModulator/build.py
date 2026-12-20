"""TB-V Power Modulator: throttles the superlaser's beam after the focusing coils, turning the power it holds back into
heat that leaves through radial thermal ports. A 3.75 m stack part, 2.0 m long, the beam running along the stack axis
through a clear bore (nothing within 0.6 m of the axis), in the superlaser style (dark gunmetal plating, pale trim)
with heat accents: hot orange glow slots between the heat-sink fins and heat-red lips round the port belt.

Two heavy end flanges (pale rims, a glowing groove ring and a ring of bolts in each end face) each hold a throttle iris
round the bore's mouth: twelve pinwheel blades on a dark recessed floor, a glowing ring at the bore's edge. The bore
is lined with dark panels and carries three glow rings (one in the middle, one near each mouth). Between the flanges,
on a dark core drum, two tiers of 32 radial heat-sink fins (steel), each gap between two fins a glowing heat slot, and
at mid-height a plain belt (the ports' band, like the capacitor's: r = 1.875 for |z| < 0.36, heat-red lips at
r = 1.895 up to |z| = 0.42), so a port can sit at any angle. The -Y side of the top flange's rim carries the stencilled
"TB-V POWER MODULATOR" plate.

The thermal port (one, under the "port" empty; ModuleFFWPorts clones it at 360/N deg steps for N = 1..4, starting at
+X): the capacitor's port housing on +X at mid-height (0.68 m square, its back buried in the belt, its face at
x = 1.92), a heat-red ring and a steel collar (out to x = 1.99) round a sunken black port with three pins, and an
orange glowing ring round it ("portGlow", on the main material, so it glows dimly at idle).

Run with tools/model.py SuperlaserModulator. Writes model.mu, SuperlaserModulator.png (+_NRM, _Emissive).

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y), the beam runs along +Z. Centred on the origin, the end
faces at z = +-1.0 (the stack nodes), the bore's liner at r = 0.64 (apothem), open end to end.
Transforms: "model" (root) > "SuperlaserModulator" (the static mesh); "coil" (glow group, an empty at the origin) >
"coilGlow" (the bore rings, the irises' rings and the end-face grooves: neutral, tinted with the crystal's colour);
"heat" (glow group, an empty at the origin) > "heatGlow" (the 64 heat slots: orange in the emissive map, so drive it
with a white colour); "port" (an empty at the origin, identity) > "portBody", "portGlow", "collider".
Colliders: eight convex sector hulls round the bore ("collider"...), so the bore stays open.
Texture (1024 x 1024): v 0-0.5 the superlaser swatches (slkit_power.NAMES, with 'grav' -> 'heat' (orange glow) and
'gravglow' -> 'heatpaint' (heat-red paint)); v 0.5-0.625, u 0-0.5 the TB-V plate.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserGenerator'))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserShaft'))
import slkit_power as S
import slkit as SL
from slkit_power import K, mulib, ring, placed, rz
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

PART = 'SuperlaserModulator'
N = 48
R, HALF = 1.875, 1.0
BELT, LIP, R_LIP = 0.36, 0.42, 1.895            # the port belt, as the capacitor's
DRUM = 1.45                                      # the core drum between the belt and the flanges
FL = 0.80                                        # the flanges' undersides (|z|)
IRIS_Z = 0.90                                    # the iris floor (|z|)
BORE = 0.64                                      # the bore liner's apothem
BEAM_CLEAR = 0.6
NFIN = 32
SOCKET_X, PORT_X, PORT_H = 1.92, 1.99, 0.34
PL = dict(w=0.62, h=0.11, z=0.90)
EXTRA = {'plateV': (0.004, 0.504, 0.496, 0.621)}
HEAT = (1.0, 0.42, 0.10)                         # the heat slots' emissive colour


def kit():
    """slkit_power's atlas with the two Graviolium swatches swapped for heat ones."""
    for old, new in (('grav', 'heat'), ('gravglow', 'heatpaint')):
        if old in S.NAMES: S.NAMES[S.NAMES.index(old)] = new
        S.SPEC.pop(old, None); S.GLOWS.pop(old, None)
    S.SPEC['heat'] = ((0.98, 0.62, 0.30), 1.0, 0.9)
    S.SPEC['heatpaint'] = ((0.62, 0.17, 0.07), 1.3, 0.5)
    S.GLOWS['heat'] = HEAT


class Builders:
    """Main mesh, the coil glow ('glow') and the heat glow ('heat')."""
    def __init__(self):
        self.m, self.g, self.h = mulib.Builder(), mulib.Builder(), mulib.Builder()

    def __getitem__(self, name):
        return self.g if name == 'glow' else self.h if name == 'heat' else self.m

    def lathe(self, prof, n, rot=None):
        """slkit_power.zlathe over a profile [(z, r, region)], each band into its builder."""
        pts = [(z, r) for z, r, _ in prof]
        names = [p[2] for p in prof[:-1]]
        for b in (self.m, self.g, self.h):
            sel = [nm if self[nm] is b else None for nm in names]
            if any(sel): S.zlathe(b, pts, n, None, sel, rot=rot)


def half_profile():
    """The top half of the body's section, from the belt at z = 0 up the outside, across the end face, through the
    iris and down the bore to z = 0: [(z, r, region of the band to the next point)]."""
    return [(0.0, R, 'panel'), (BELT, R, 'heatpaint'), (BELT, R_LIP, 'heatpaint'), (LIP, R_LIP, 'heatpaint'),
            (LIP, DRUM, 'hulldark'), (FL, DRUM, 'hull'), (FL, 1.80, 'steel'), (0.835, R, 'trim'),
            (0.965, R, 'steel'), (HALF, 1.80, 'hull'),
            (HALF, 1.56, 'recess'), (HALF - 0.025, 1.56, 'glow'), (HALF - 0.025, 1.48, 'recess'), (HALF, 1.48, 'hull'),
            (HALF, 1.12, 'trim'), (HALF - 0.012, 1.10, 'hulldark'), (IRIS_Z, 1.10, 'recess'), (IRIS_Z, 0.685, 'glow'),
            (IRIS_Z, BORE + 0.005, 'steel'), (IRIS_Z - 0.02, BORE, 'cable'),
            (0.78, BORE, 'recess'), (0.78, BORE + 0.03, 'glow'), (0.72, BORE + 0.03, 'recess'), (0.72, BORE, 'cable'),
            (0.08, BORE, 'recess'), (0.08, BORE + 0.03, 'glow'), (0.0, BORE + 0.03, None)]


def full_profile():
    h = half_profile()
    L = len(h)
    low = [(-h[L - 1 - j][0], h[L - 1 - j][1], h[L - 2 - j][2] if j < L - 1 else None) for j in range(L)]
    return low[:-1] + [(0.0, R, h[0][2])] + h[1:]


def iris(b, s):
    """The throttle iris on the s (+-1) end: twelve pinwheel blades on the floor (z = s IRIS_Z), 0.03 thick."""
    z0, z1 = s * IRIS_Z - s * 0.002, s * (IRIS_Z + 0.03)
    for k in range(12):
        a = 2 * math.pi * k / 12
        tw, wi, wo = math.radians(14), math.radians(22), math.radians(25)
        pol = [(0.70, a), (1.085, a + tw), (1.085, a + tw + wo), (0.70, a + wi)]
        if s < 0: pol = [(r, -t) for r, t in pol]
        K.loft(b, [Vector((r * math.cos(t), r * math.sin(t), z0)) for r, t in pol],
               [Vector((r * math.cos(t), r * math.sin(t), z1)) for r, t in pol], 'steel', True, 'panel')


def fins(bs):
    step = 2 * math.pi / NFIN
    for s in (-1, 1):
        za, zb = sorted((s * (LIP - 0.005), s * (FL + 0.005)))
        for k in range(NFIN):
            a = k * step
            SL.sector(bs, DRUM - 0.03, 1.84, za, zb, a - math.radians(1.1), a + math.radians(1.1), out='steel',
                      inn='steel', top='steel', bot='steel', side='steel', skip=('in', 'top', 'bot'))
            # the heat slot between this fin and the next: a glowing strip standing on the drum
            ha, hb = sorted((s * (LIP + 0.05), s * (FL - 0.05)))
            SL.sector(bs, DRUM - 0.02, DRUM + 0.022, ha, hb, a + step / 2 - math.radians(2.4),
                      a + step / 2 + math.radians(2.4), out='heat', top='heat', bot='heat', side='heat', skip=('in',))
            # a dark frame round the slot
            SL.sector(bs, DRUM - 0.02, DRUM + 0.012, ha - 0.025, hb + 0.025, a + step / 2 - math.radians(3.3),
                      a + step / 2 + math.radians(3.3), out='recess', top='hulldark', bot='hulldark', side='hulldark',
                      skip=('in',))


def body(bs):
    bs.lathe(full_profile(), N)
    for s in (-1, 1):
        iris(bs.m, s)
        S.bolt_ring(bs.m, s * HALF, 1.70, 24, normal_up=s > 0, size=0.032, h=0.016, phase=math.pi / 24)
        S.bolt_ring(bs.m, s * HALF, 1.30, 8, normal_up=s > 0, size=0.03, h=0.016)
    fins(bs)
    w, h, z = PL['w'], PL['h'], PL['z']
    def plate(b):
        K.blk(b, (R - 0.025, -w / 2, z - h / 2), (R + 0.006, w / 2, z + h / 2), 'hulldark', special=[((1, 0, 0), 'plateV')], axis='x')
    placed(bs.m, plate, rz(math.radians(-90)))


def port_body(b):
    """The thermal port on +X at mid-height (the capacitor's housing; a heat-red ring and a steel collar)."""
    x0 = SOCKET_X
    K.blk(b, (1.80, -PORT_H, -PORT_H), (x0, PORT_H, PORT_H), 'hulldark', 0.05, special=[((1, 0, 0), 'hull')], axis='x')
    M = Matrix.Translation((x0, 0, 0)) @ Matrix.Rotation(math.pi / 2, 4, 'Y')
    ring(b, -0.005, 0.02, 0.20, 0.25, 20, 'heatpaint', M=M)
    ring(b, -0.005, PORT_X - x0, 0.13, 0.20, 20, 'steel', inner='recess', top='trim', M=M)
    K.nprism(b, (x0, 0, 0), (1, 0, 0), 0.135, -0.005, 0.012, 20, 'recess', 'recess')
    for k in range(3):
        t = 2 * math.pi * k / 3 + math.pi / 2
        K.nprism(b, (x0 + 0.012, 0.06 * math.cos(t), 0.06 * math.sin(t)), (1, 0, 0), 0.022, -0.002, 0.04, 8, 'steel', 'bolt')
    for y in (-0.27, 0.27):
        for z in (-0.27, 0.27):
            K.bolt(b, (x0, y, z), (1, 0, 0), 0.03, 0.016)


def port_glow():
    g = mulib.Builder()
    n = 20
    p = lambda r, t: Vector((SOCKET_X + 0.004, r * math.cos(t), r * math.sin(t)))
    for j in range(n):
        t0, t1 = 2 * math.pi * j / n, 2 * math.pi * (j + 1) / n
        K.F(g, [p(0.26, t0), p(0.29, t0), p(0.29, t1), p(0.26, t1)], 'heat', (1, 0, 0))
    return g


# ---------------------------------------------------------------- checks

def port_copies(model, port, n):
    made = []
    for i in range(1, n):
        e = mulib.empty('portCopy', model, (0, 0, 0), (0, 0, 2 * math.pi * i / n)); made.append(e)
        for ch in port.children:
            if ch.type != 'MESH' or ch.name.startswith('collider'): continue
            c = ch.copy(); bpy.context.scene.collection.objects.link(c); c.parent = e; made.append(c)
    return made


def world_bvh(obs):
    bpy.context.view_layer.update()
    verts, polys = [], []
    for ob in obs:
        o = len(verts)
        verts += [ob.matrix_world @ v.co for v in ob.data.vertices]
        polys += [[o + i for i in p.vertices] for p in ob.data.polygons]
    return BVHTree.FromPolygons(verts, polys), verts, polys


def check_ports(model, port, hull, glows, n):
    """With n ports: no two touch, and a port meets the body only where its housing is buried in the belt's face."""
    copies = port_copies(model, port, n)
    groups = [[c for c in port.children if c.type == 'MESH' and not c.name.startswith('collider')]]
    for e in [c for c in copies if c.type == 'EMPTY']:
        groups.append(list(e.children))
    bvh = [world_bvh(g)[0] for g in groups]
    bad = sum(len(bvh[i].overlap(bvh[j])) for i in range(n) for j in range(i + 1, n))
    tb, tv, tp = world_bvh([hull])
    gb = world_bvh(glows)[0]
    other = 0; glow_hits = 0
    for t in bvh:
        for _, f in t.overlap(tb):
            pts = [tv[i] for i in tp[f]]
            c = sum(pts, Vector()) / len(pts)
            if not (abs(c.z) <= BELT + 1e-4 and all(math.hypot(p.x, p.y) > R - 0.002 for p in pts)): other += 1
        glow_hits += len(t.overlap(gb))
    print(f'{PART}: port check, {n} ports: {bad} port-port overlaps, {other} body faces hit off the belt face, '
          f'{glow_hits} glow hits')
    return copies


def beam_checks(bms):
    """Nothing within BEAM_CLEAR of the axis (z -1.5..1.5): nearest surface sampled every 1 cm, and ray bundles."""
    trees = [BVHTree.FromBMesh(bm) for bm in bms]
    best = 99.0
    for i in range(301):
        p = Vector((0, 0, -1.5 + i * 0.01))
        for t in trees:
            h = t.find_nearest(p, 3.0)
            if h[0] is not None: best = min(best, h[3])
    hits = 0
    for r in (0.0, BEAM_CLEAR / 2, BEAM_CLEAR - 0.001):
        for k in range(16 if r else 1):
            a = 2 * math.pi * k / 16
            o = Vector((r * math.cos(a), r * math.sin(a), -1.5))
            hits += sum(1 for t in trees if t.ray_cast(o, Vector((0, 0, 1)), 3.0)[0] is not None)
    print(f'{PART}: beam: nearest geometry to the axis {best:.3f} m (needs >= {BEAM_CLEAR}); ray bundle hits {hits}; '
          f'beam clearance problems: {hits + (best < BEAM_CLEAR)} (should be 0)')


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    kit()
    S.setup(EXTRA)
    tex, nrm, glow = S.texture(PART, out, [('plateV', (PL['w'], PL['h']), [('TB-V', 0.045, 0.70), ('POWER MODULATOR', 0.024, 0.36)])], seed=31)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = Builders(); body(bs)
    beam_checks([bs.m.bm, bs.g.bm, bs.h.bm])
    hull = K.mesh(PART, bs.m, mat, model)
    gc = K.mesh('coilGlow', bs.g, mat, mulib.empty('coil', model, (0, 0, 0)))
    gh = K.mesh('heatGlow', bs.h, mat, mulib.empty('heat', model, (0, 0, 0)))
    port = mulib.empty('port', model, (0, 0, 0))
    pb = mulib.Builder(); port_body(pb)
    po = K.mesh('portBody', pb, mat, port)
    pg = K.mesh('portGlow', port_glow(), mat, port)
    K.report(PART, [hull, gc, gh, po, pg])
    print(f'{PART}: main {K.tris(hull)}, coil {K.tris(gc)}, heat {K.tris(gh)}, port {K.tris(po) + K.tris(pg)} triangles '
          f'(4 ports: {K.tris(hull) + K.tris(gc) + K.tris(gh) + 4 * (K.tris(po) + K.tris(pg))})')
    mulib.hull_collider(port, [Vector((x, y, z)) for x in (1.80, PORT_X) for y in (-PORT_H, PORT_H) for z in (-PORT_H, PORT_H)])
    SL.ring_colliders(model, BORE, R, -HALF, HALF)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0)
        for n in (1, 2, 3, 4):
            for c in check_ports(model, port, hull, [gc, gh], n): bpy.data.objects.remove(c)
        copies = port_copies(model, port, 4)
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('mod4-three-quarter.png', (8, -9.5, 5), t, True),
            ('mod4-side.png', (0.5, -11, 0.6), t, False),
            ('mod4-end.png', (0.3, -1.2, 9), t, True),
            ('mod4-port-close.png', (4.6, -2.6, 0.9), (1.9, -0.3, 0.0), True),
            ('mod4-plate.png', (0.4, -4.5, 1.3), (0, -1.8, 0.9), False),
            ('mod4-below.png', (-6, 7, -6), t, True),
        ])
        for c in copies: bpy.data.objects.remove(c)
        nt = mat.node_tree
        nt.links.new(nt.nodes['Principled BSDF'].outputs[0], nt.nodes['Material Output'].inputs['Surface'])
        for ob in list(bpy.data.objects):
            if ob.type in ('LIGHT', 'CAMERA'): bpy.data.objects.remove(ob)
        port_copies(model, port, 3)
        bsdf = nt.nodes['Principled BSDF']
        def lit(): bsdf.inputs['Emission Strength'].default_value = 3.0
        mulib.render_previews(o['preview'], [('mod3-three-quarter.png', (8, -9.5, 5), lit, t),
                                             ('mod3-top.png', (2, -3, 11), lit, t)])


main()
