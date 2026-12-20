"""TB-I Ionization Chamber: takes the power modulator's heat through thermal conduits, and xenon, and makes plasma. Not a
beam part. A 3.75 m pressure vessel 3.0 m tall in the superlaser style (dark gunmetal plating, pale trim) with heat-red
accents, a size-2 face on top for a thermal vent.

From the bottom: a heavy base flange (pale rim); the lower vessel (r 1.72) with two reinforcing bands, four xenon feed
lines (at 45, 135, 225 and 315 deg: each a pipe from the base flange up to a valve block on the wall, with a steel
handwheel) and the stencilled "TB-I IONIZATION CHAMBER" plate on -Y; at mid-height the plain thermal port belt (the
capacitor's: r = 1.875 for |z| < 0.36, heat-red lips at r = 1.895 up to |z| = 0.42); above it the viewport cage: six
armoured pillars and six open viewports (40 deg wide, z 0.47..1.10, pale sills and lintels) through which the plasma
core is seen in its dark cavity: a glowing plasma column (r 0.62) held between two electrodes, two copper containment
rings round it; then the top cap: a pale rim band and the flat top (r 1.70 at z = 1.5, the size-2 vent's face r 1.25) with a dark vent throat (r 0.75) and a bolt ring.

The thermal port (one, under the "port" empty; ModuleFFWPorts clones it at 360/N deg steps, starting at +X): the
modulator's (the capacitor's housing on +X at mid-height, face x = 1.92, a heat-red ring, a steel collar out to
x = 1.99, an orange glowing ring "portGlow" on the main material). Nothing but the belt's plain face is within the
ports' reach at any of 1-8 ports.

Run with tools/model.py SuperlaserIonizer. Writes model.mu, SuperlaserIonizer.png (+_NRM, _Emissive).

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y). Centred on the origin: the bottom face at z = -1.5 (bottom
stack node, size 3), the top face at z = +1.5 (top stack node, size 2).
Transforms: "model" (root) > "SuperlaserIonizer" (the static mesh); "plasma" (glow group, an empty at the origin) >
"plasmaGlow" (the plasma column and the electrodes' glowing tips: white in the emissive map, tinted at runtime);
"port" (an empty at the origin, identity) > "portBody", "portGlow", "collider".
Collider: "collider" (a convex hull round the vessel).
Texture (1024 x 1024): v 0-0.5 the superlaser swatches (slkit_power.NAMES, with 'grav' -> 'heat' (orange glow) and
'gravglow' -> 'heatpaint' (heat-red paint)); v 0.5-0.625, u 0-0.5 the TB-I plate.
"""
import importlib.util, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserGenerator'))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserShaft'))
import slkit_power as S
import slkit as SL
from slkit_power import K, mulib, ring, placed, rz
import bpy
from mathutils import Matrix, Vector

_spec = importlib.util.spec_from_file_location('modulator_build', os.path.join(HERE, '..', 'SuperlaserModulator', 'build.py'))

PART = 'SuperlaserIonizer'
N = 48
R, HALF = 1.875, 1.5
BELT, LIP, R_LIP = 0.36, 0.42, 1.895
VES = 1.72                                       # the lower vessel's wall
CAGE_IN, CAGE_OUT = 1.60, 1.80                   # the viewport cage
CEIL = 1.27                                      # the cavity's ceiling
WIN = (0.47, 1.22)                               # the viewports' openings (z)
TOP_R = 1.25                                     # the size-2 top face
CORE_R = 0.62
PL = dict(w=0.70, h=0.20, z=-0.80)
EXTRA = {'plateI': (0.004, 0.504, 0.496, 0.621)}
D = math.radians


def load_modulator():
    """The modulator's build module (kit, Builders, the thermal port, the port checks) without running its main()."""
    src = open(os.path.join(HERE, '..', 'SuperlaserModulator', 'build.py')).read().replace('\nmain()\n', '\n')
    mod = type(sys)('modulator_build'); mod.__file__ = _spec.origin
    exec(compile(src, _spec.origin, 'exec'), mod.__dict__)
    return mod


M = load_modulator()


class Builders(M.Builders):
    """Main mesh and the plasma glow ('lens')."""
    def __getitem__(self, name):
        return self.g if name == 'lens' else self.m


def lower_profile():
    """From the bottom face's centre out, up the outside to the belt's top lip, then in across the cavity floor."""
    return [(-HALF, 0.0, 'hull'), (-HALF, 1.80, 'steel'), (-1.46, R, 'trim'), (-1.24, R, 'steel'), (-1.20, 1.80, 'hull'),
            (-1.20, VES, 'panel'), (-LIP, VES, 'heatpaint'), (-LIP, R_LIP, 'heatpaint'), (-BELT, R_LIP, 'heatpaint'),
            (-BELT, R, 'panel'), (BELT, R, 'heatpaint'), (BELT, R_LIP, 'heatpaint'), (LIP, R_LIP, 'heatpaint'),
            (LIP, CAGE_OUT, 'hulldark'), (LIP, 0.0, None)]


def top_profile():
    """From the cavity ceiling's centre out, up the top cap and in across the top face (the vent throat)."""
    return [(CEIL, 0.0, 'cable'), (CEIL, CAGE_OUT, 'steel'), (1.30, R, 'trim'), (1.42, R, 'steel'), (1.46, 1.80, 'steel'),
            (HALF, 1.70, 'panel'), (HALF, 0.75, 'steel'), (HALF - 0.03, 0.72, 'cable'),
            (HALF - 0.03, 0.0, None)]


def cage(bs):
    """Six pillars (16 deg) and six viewports (44 deg) between them, the windows centred on 0, 60, 120... deg + 30."""
    b = bs.m
    for k in range(6):
        c = 60 * k
        SL.sector(bs, CAGE_IN, CAGE_OUT, LIP - 0.005, CEIL + 0.005, D(c - 8), D(c + 8), out='panel', inn='cable',
                  side='hulldark', skip=('top', 'bot'))
        w = Vector((math.cos(D(c)), math.sin(D(c)), 0))
        for z in (0.56, 0.845, 1.13):
            K.bolt(b, w * CAGE_OUT * math.cos(D(16 / 5 / 2)) + Vector((0, 0, z)), w, 0.03, 0.016)
        # the viewport's sill and lintel
        a0, a1 = D(c + 8), D(c + 52)
        SL.sector(bs, CAGE_IN, CAGE_OUT + 0.03, LIP - 0.005, WIN[0], a0, a1, out='trim', inn='cable', top='trim',
                  side='steel', skip=('bot',))
        SL.sector(bs, CAGE_IN, CAGE_OUT + 0.03, WIN[1], CEIL + 0.005, a0, a1, out='trim', inn='cable', bot='trim',
                  side='steel', skip=('top',))
        # the jambs: pale strips standing on the pillars' sides
        for a, sg in ((a0, 1), (a1, -1)):
            aa, ab = sorted((a, a + sg * D(1.4)))
            SL.sector(bs, CAGE_IN + 0.04, CAGE_OUT + 0.03, WIN[0], WIN[1], aa, ab, out='trim', inn='steel',
                      side='steel', skip=('top', 'bot'))


def core(bs):
    """The electrodes (main mesh) and the plasma column between them (plasma glow)."""
    b = bs.m
    z0, z1 = 0.60, CEIL - 0.18                      # the plasma column's ends (the electrodes' tips)
    # bottom electrode: a stepped pedestal on the floor; top electrode hanging from the ceiling (its mirror image)
    prof = [(LIP - 0.01, 0.0), (LIP - 0.01, 1.08), (LIP + 0.06, 1.08), (LIP + 0.06, 0.92), (z0 - 0.04, 0.86), (z0, 0.80),
            (z0, 0.72), (z0, 0.0)]
    names = ['steel', 'trim', 'steel', 'steel', 'steel', 'steel', None]
    S.zlathe(b, [(z, r) for z, r in prof], 32, None, names)
    S.zlathe(b, [(LIP + CEIL - z, r) for z, r in reversed(prof)], 32, None, list(reversed(names)))
    g = bs.g
    zc = (LIP + CEIL) / 2
    S.zlathe(g, [(z0, 0.0), (z0, 0.72), (z0 + 0.005, 0.72), (z0 + 0.005, 0.0)], 32, 'lens', [None, 'lens', 'lens'])
    S.zlathe(g, [(z1 - 0.005, 0.0), (z1 - 0.005, 0.72), (z1, 0.72), (z1, 0.0)], 32, 'lens', ['lens', 'lens', None])
    S.zlathe(g, [(z0 + 0.002, 0.0), (z0 + 0.002, CORE_R * 0.75), (z0 + 0.07, CORE_R), (z1 - 0.07, CORE_R),
                 (z1 - 0.002, CORE_R * 0.75), (z1 - 0.002, 0.0)], 32, 'lens', ['lens', 'lens', 'lens', 'lens', 'lens'])
    # copper containment rings round the column, held by three struts between the electrodes
    for z in (zc - 0.13, zc + 0.13):
        ring(b, z - 0.035, z + 0.035, CORE_R + 0.06, CORE_R + 0.17, 32, 'copper', inner='copperdark', top='copperdark',
             bottom='copperdark')
    for k in range(3):
        t = D(120 * k + 30)
        d = Vector((math.cos(t), math.sin(t), 0))
        K.beam(b, d * (CORE_R + 0.115) + Vector((0, 0, z0 - 0.03)), d * (CORE_R + 0.115) + Vector((0, 0, z1 + 0.03)),
               (math.cos(t + 1.57), math.sin(t + 1.57), 0), 0.025, 0.025, 'steel')


def xenon(b):
    """Four feed lines on the lower vessel at 45, 135, 225, 315 deg."""
    for k in range(4):
        t = D(45 + 90 * k)
        d = Vector((math.cos(t), math.sin(t), 0)); tg = Vector((-d.y, d.x, 0))
        pr = 1.80
        K.nprism(b, d * pr + Vector((0, 0, -1.22)), (0, 0, 1), 0.055, 0.0, 0.43, 10, 'copperdark', 'copperdark')
        K.nprism(b, d * pr + Vector((0, 0, -1.235)), (0, 0, 1), 0.08, 0.0, 0.05, 10, 'steel', 'trim')   # foot
        # the valve block on the wall, and its handwheel facing out
        c = d * 1.79 + Vector((0, 0, -0.70))
        SL.obox(b, c, d, Vector((0, 0, 1)), 0.11, 0.10, 0.10, 'hulldark', 'panel', ch=0.02)
        K.nprism(b, d * 1.89 + Vector((0, 0, -0.70)), d, 0.025, 0.0, 0.06, 8, 'steel', 'steel')
        ring(b, -0.012, 0.012, 0.07, 0.09, 12, 'steel', M=Matrix.Translation(d * 1.95 + Vector((0, 0, -0.70))) @
             d.to_track_quat('Z', 'Y').to_matrix().to_4x4())
        # a clamp at each band
        for z in (-1.08, -0.93):
            SL.obox(b, d * 1.80 + Vector((0, 0, z)), d, Vector((0, 0, 1)), 0.075, 0.025, 0.07, 'steel', 'steel')


def body(bs):
    b = bs.m
    S.zlathe(b, [(z, r) for z, r, _ in lower_profile()], N, None, [p[2] for p in lower_profile()[:-1]])
    S.zlathe(b, [(z, r) for z, r, _ in top_profile()], N, None, [p[2] for p in top_profile()[:-1]])
    for z in (-1.08, -0.52):                                 # reinforcing bands on the lower vessel
        ring(b, z - 0.04, z + 0.04, VES - 0.01, VES + 0.04, N, 'trim', top='steel', bottom='steel')
    S.bolts_side(b, -1.35, R, 24, size=0.03, h=0.016)
    S.bolt_ring(b, HALF, 1.0, 12, size=0.032, h=0.016)
    cage(bs)
    core(bs)
    xenon(b)
    w, h, z = PL['w'], PL['h'], PL['z']
    placed(b, lambda bb: K.blk(bb, (VES - 0.02, -w / 2, z - h / 2), (VES + 0.012, w / 2, z + h / 2), 'hulldark',
                               special=[((1, 0, 0), 'plateI')], axis='x'), rz(D(-90)))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    M.kit()
    S.setup(EXTRA)
    tex, nrm, glow = S.texture(PART, out, [('plateI', (PL['w'], PL['h']), [('TB-I', 0.085, 0.68), ('IONIZATION CHAMBER', 0.035, 0.36)])], seed=37)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = Builders(); body(bs)
    hull = K.mesh(PART, bs.m, mat, model)
    gp = K.mesh('plasmaGlow', bs.g, mat, mulib.empty('plasma', model, (0, 0, 0)))
    port = mulib.empty('port', model, (0, 0, 0))
    pb = mulib.Builder(); M.port_body(pb)
    po = K.mesh('portBody', pb, mat, port)
    pg = K.mesh('portGlow', M.port_glow(), mat, port)
    K.report(PART, [hull, gp, po, pg])
    pt = K.tris(po) + K.tris(pg)
    print(f'{PART}: main {K.tris(hull)}, plasma {K.tris(gp)}, port {pt} triangles (4 ports: {K.tris(hull) + K.tris(gp) + 4 * pt})')
    mulib.hull_collider(port, [Vector((x, y, z)) for x in (1.80, M.PORT_X) for y in (-M.PORT_H, M.PORT_H) for z in (-M.PORT_H, M.PORT_H)])
    ts = [2 * math.pi * k / 24 for k in range(24)]
    pts = [Vector((R * math.cos(t), R * math.sin(t), z)) for t in ts for z in (-HALF, 1.42)]
    pts += [Vector((1.70 * math.cos(t), 1.70 * math.sin(t), HALF)) for t in ts]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0)
        M.PART = PART
        for n in (1, 2, 3, 4, 8):
            for c in M.check_ports(model, port, hull, [gp], n): bpy.data.objects.remove(c)
        copies = M.port_copies(model, port, 4)
        K.previews(o['preview'], mat, glow, (0.62, 0.55, 1.0), [
            ('ion4-three-quarter.png', (9, -10.5, 6), t, True),
            ('ion4-side.png', (0.5, -13, 0.4), t, False),
            ('ion4-viewport.png', (3.2, -4.6, 1.6), (0, 0, 0.75), True),
            ('ion4-top.png', (2, -3, 12), t, False),
            ('ion4-below.png', (-7, 8, -7), t, True),
            ('ion4-plate.png', (0.4, -5, -0.6), (0, -1.7, -0.8), False),
            ('ion4-xenon.png', (4.5, -3.5, -1.0), (1.3, -1.3, -0.8), False),
        ])
        for c in copies: bpy.data.objects.remove(c)


main()
