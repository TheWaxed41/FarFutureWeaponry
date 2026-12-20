"""TB-I Ionization Chamber: takes the power modulator's heat through a thermal conduit, and xenon, and makes plasma.
Not a beam part: a standalone glass pressure vessel in the superlaser style (dark gunmetal steel, pale trim, copper
windings), with orange heat accents on its thermal side and violet plasma accents on its plasma side.

A vertical glass cylinder (2.7 m across, the glass from z = -1.6 to +1.6) between two heavy steel end caps (3.2 m
across, 0.4 m deep; overall height 4.0 m, a size-2 face on each end). Pale gaskets seat the glass in both caps.
Inside, two electrodes stand on the caps' inner faces (stepped steel pedestals with copper windings), and between them
the plasma: a bright column (r 0.80 at mid-height, narrowing to the electrodes) wrapped in six dimmer twisted
filaments (r ~1.0) that make a softer outer shell; all seen through the glass.
Round the outside of the glass three containment rings (z = -0.95, 0, +0.95): a copper winding band between two pale
flanges, a glowing lip on the inner edge (just off the glass), armoured steel clamps where four thin struts (at 45,
135, 225, 315 deg) run from cap to cap. On +-X two heavier spines run from cap to cap and carry the ports:
- -X, the thermal port: the capacitor/modulator-style housing (0.68 m square) for the 1 m TB-H thermal conduit, a
  heat-red ring and a steel collar round a black socket with three pins, an orange glowing ring; its mating face (the
  collar's end) at x = -1.75. Orange heat strips run up and down the spine into the caps.
- +X, the plasma port: a round port drum (x 1.56..1.75) with a pale mating flange 2.5 m across at x = 1.75 (for the TB-E
  Thermal Vent's 2.5 m flange), a violet glowing ring on its face, a dark throat (glowing with the plasma) behind a
  steel grille, violet paint bands; violet strips on the spine above and below it.
Stencilled plates on the caps' rims: "TB-I / IONIZATION CHAMBER" (bottom cap, -Y), "PLASMA" (top cap, +X), "THERMAL"
(top cap, -X). Two xenon feed inlets (valve block, handwheel, flanged stub) on the bottom cap's rim at 112.5 and
247.5 deg.

Run with tools/model.py SuperlaserIonizer. Writes model.mu, SuperlaserIonizer.png (+_NRM, _Emissive, _Glass).

Axes (Blender): the vessel's axis is Blender Z (KSP/Unity Y); Blender X = KSP X. Centred on the origin: the end faces
at z = +-2.0 (the top/bottom stack nodes, size 2), the thermal port's mating face at x = -1.75 (facing -X, size 1),
the plasma port's at x = +1.75 (facing +X, size 2). The glass and its gaskets stay inside r = 1.43; the port housings
stand on the spines (x >= 1.47) and the caps, clear of the glass.
Transforms: "model" (root) > "SuperlaserIonizer" (the static mesh, main material), "chamberGlass" (the glass,
KSP/Alpha/Translucent Specular, its own material); "plasma" (glow group, an empty at the origin) > "plasmaGlow" (the
plasma column, the filaments and the plasma port's throat: neutral white emissive, tinted at runtime); "rings" (glow
group, an empty at the origin) > "ringGlow" (the containment rings' inner lips: neutral white emissive).
Colliders: "collider" x3 (convex hulls: the vessel, the thermal port housing, the plasma port drum).
Texture (1024 x 1024): v 0-0.5 the superlaser swatches (slkit_power.NAMES with 'grav' -> 'heat' (orange glow),
'gravglow' -> 'heatpaint' (heat-red paint), 'stripe' -> 'plasmapaint' (violet paint), 'cable' -> 'violet' (violet
glow)); v 0.5-0.75 the plates.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserGenerator'))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserShaft'))
import slkit_power as S
import slkit as SL
from slkit_power import K, mulib, placed, rz
import numpy as np
import bpy
from mathutils import Matrix, Vector

PART = 'SuperlaserIonizer'
D = math.radians
N = 48                                  # caps, glass
NR = 32                                 # containment rings
HALF, CAP_IN, CAP_R = 2.0, 1.6, 1.6     # end faces, the caps' inner faces, the caps' rim (apothem)
G_IN, G_OUT, G_END = 1.31, 1.35, 1.63   # the glass wall (vertex radii) and its ends (inside the caps)
RING_Z = (-0.95, 0.0, 0.95)
STRUT_R, STRUTS = 1.55, (45, 135, 225, 315)
SPINE = (1.47, 1.58, 0.15)              # the port spines: x from, x to, half width
PX0, PX1, PR = 1.56, 1.75, 1.25         # the plasma drum: back, mating face, flange radius
TX0, TX1, TH = 1.735, 1.75, 0.34        # the thermal housing: face, collar end (mating face), half size
HEAT = (1.0, 0.42, 0.10)
VIOLET = (0.62, 0.34, 1.0)
PLATES = {'plateI': ((0.004, 0.504, 0.496, 0.621), (0.80, 0.20), [('TB-I', 0.085, 0.68), ('IONIZATION CHAMBER', 0.035, 0.30)]),
          'plateP': ((0.504, 0.504, 0.996, 0.621), (0.62, 0.17), [('PLASMA', 0.095, 0.52)]),
          'plateT': ((0.004, 0.629, 0.496, 0.746), (0.62, 0.17), [('THERMAL', 0.085, 0.52)])}
PLASMA_SW = ('lens', 'glowdim')         # swatches that go into the plasma glow group
RING_SW = ('glow',)                     # ... and into the rings' glow group


def bolt(b, c, normal, r=0.012, h=0.01):
    """A hex bolt head (sunk 2 mm), its top as two quads and no bottom: 16 triangles (ammokit's has 24)."""
    a, u, v = K.axes_for(normal)
    c = Vector(c)
    ring = [u * (r * math.cos(math.pi / 6 + k * math.pi / 3)) + v * (r * math.sin(math.pi / 6 + k * math.pi / 3)) for k in range(6)]
    lo = [c - a * 0.002 + p for p in ring]; hi = [c + a * h + p for p in ring]
    for k in range(6):
        k2 = (k + 1) % 6
        K.F(b, [lo[k], lo[k2], hi[k2], hi[k]], 'bolt', ring[k] + ring[k2])
    K.F(b, hi[0:4], 'bolt', a); K.F(b, [hi[3], hi[4], hi[5], hi[0]], 'bolt', a)


K.bolt = bolt


def flatten_uvs(b):
    """Every face of a glow mesh onto the middle of its swatch (no panel lines across the glow)."""
    for f in b.bm.faces:
        uv = sum((l[b.uv].uv for l in f.loops), Vector((0, 0))) / len(f.loops)
        for r in K.REG.values():
            if r[0] <= uv.x <= r[2] and r[1] <= uv.y <= r[3]:
                for l in f.loops: l[b.uv].uv = ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)
                break


def kit():
    """slkit_power's atlas with heat and plasma swatches in place of the Graviolium, stripe and cable ones."""
    for old, new in (('grav', 'heat'), ('gravglow', 'heatpaint'), ('stripe', 'plasmapaint'), ('cable', 'violet')):
        if old in S.NAMES: S.NAMES[S.NAMES.index(old)] = new
        S.SPEC.pop(old, None); S.GLOWS.pop(old, None)
    S.SPEC['heat'] = ((0.98, 0.62, 0.30), 1.0, 0.9)
    S.SPEC['heatpaint'] = ((0.62, 0.17, 0.07), 1.3, 0.5)
    S.SPEC['plasmapaint'] = ((0.36, 0.20, 0.62), 1.3, 0.5)
    S.SPEC['violet'] = ((0.70, 0.55, 0.98), 1.0, 0.9)
    S.GLOWS['heat'] = HEAT
    S.GLOWS['violet'] = VIOLET
    S.GLOWS['glowdim'] = (0.55, 0.55, 0.55)
    S.setup({k: v[0] for k, v in PLATES.items()})


class Builders:
    """The main mesh (m), the plasma glow (p) and the rings' glow (r), picked by swatch."""
    def __init__(self):
        self.m, self.p, self.r = mulib.Builder(), mulib.Builder(), mulib.Builder()

    def __getitem__(self, name):
        return self.p if name in PLASMA_SW else self.r if name in RING_SW else self.m

    def lathe(self, prof, n, rot=None, M=None):
        """slkit_power.zlathe over [(z, r, swatch of the band to the next point)], each band into its builder."""
        pts = [(z, r) for z, r, _ in prof]
        names = [p[2] for p in prof[:-1]]
        for b in (self.m, self.p, self.r):
            sel = [nm if nm is not None and self[nm] is b else None for nm in names]
            if any(sel): S.zlathe(b, pts, n, None, sel, rot=rot, M=M)


def mirror(prof):
    """A profile [(z, r, swatch)] mirrored through z = 0 (walked the other way, so its faces still point out)."""
    L = len(prof)
    return [(-prof[L - 1 - j][0], prof[L - 1 - j][1], prof[L - 2 - j][2] if j < L - 1 else None) for j in range(L)]


# ---------------------------------------------------------------- the vessel

def top_cap():
    """From the inner face's centre out, up the rim and in across the end face."""
    return [(CAP_IN, 0.0, 'hulldark'), (CAP_IN, 1.50, 'steel'), (1.64, CAP_R, 'panel'), (1.86, CAP_R, 'trim'),
            (1.90, 1.56, 'hulldark'), (1.90, 1.44, 'trim'), (1.97, 1.38, 'steel'), (HALF, 1.32, 'panel'),
            (HALF, 1.10, 'recess'), (HALF - 0.02, 1.08, 'panel'), (HALF - 0.02, 0.0, None)]


def caps(bs):
    for prof in (top_cap(), mirror(top_cap())):
        bs.lathe(prof, N)
    m = bs.m
    for s in (-1, 1):
        S.bolt_ring(m, s * HALF, 1.21, 16, normal_up=s > 0, size=0.03, h=0.016, phase=D(11.25))
        S.bolts_side(m, s * 1.75, CAP_R, 16, size=0.026, h=0.014, phase=D(11.25))
        K.nprism(m, (0, 0, s * (HALF - 0.02)), (0, 0, s), 0.34, -0.005, 0.014, 12, 'trim', 'steel')     # the end hub
        # the bolt ring round the electrode on the inner face (seen through the glass)
        S.bolt_ring(m, s * CAP_IN, 0.95, 8, normal_up=s < 0, size=0.03, h=0.016, phase=D(22.5))
        # the gasket seating the glass (outside it): its outer wall and its free face
        z0, z1 = sorted((s * 1.50, s * 1.605))
        S.zlathe(m, [(z0, 1.355), (z0, 1.43), (z1, 1.43), (z1, 1.355), (z0, 1.355)], N, None,
                 [None if s < 0 else 'steel', 'trim', 'steel' if s < 0 else None, 'trim'])


def glass():
    """The glass wall (r 1.31..1.35, smooth), its ends inside the caps."""
    g = mulib.Builder()
    rot = math.pi / N
    for r, sgn in ((G_OUT, 1), (G_IN, -1)):
        ring = [(r * math.cos(rot + 2 * math.pi * j / N), r * math.sin(rot + 2 * math.pi * j / N)) for j in range(N)]
        lo = [g.v((x, y, -G_END)) for x, y in ring]
        hi = [g.v((x, y, G_END)) for x, y in ring]
        for j in range(N):
            j2 = (j + 1) % N
            a = (rot + 2 * math.pi * (j + 0.5) / N)
            g.face([lo[j], lo[j2], hi[j2], hi[j]], [(j / N, 0), ((j + 1) / N, 0), ((j + 1) / N, 1), (j / N, 1)], True,
                   Vector((math.cos(a), math.sin(a), 0)) * sgn)
    return g


def electrodes(bs):
    prof = [(-1.605, 0.62, 'steel'), (-1.52, 0.62, 'trim'), (-1.52, 0.52, 'copperdark'), (-1.44, 0.50, 'copper'),
            (-1.32, 0.50, 'steel'), (-1.28, 0.42, 'steel'), (-1.22, 0.38, 'trim'), (-1.22, 0.0, None)]
    bs.lathe(prof, 24)
    bs.lathe(mirror(prof), 24)
    for s in (-1, 1):                          # copper winding bands on the pedestals
        z0, z1 = sorted((s * 1.36, s * 1.42))
        S.zlathe(bs.m, [(z0, 0.49), (z0, 0.535), (z1, 0.535), (z1, 0.49)], 24, None, ['copperdark', 'copper', 'copperdark'])


CORE = [(-1.23, 0.0), (-1.23, 0.30), (-1.10, 0.48), (-0.85, 0.66), (-0.45, 0.77), (0.0, 0.80)]
CORE = CORE + [(-z, r) for z, r in reversed(CORE[1:-1])] + [(1.23, 0.0)]


def core_r(z):
    pts = [p for p in CORE if p[1] > 0]
    for (z0, r0), (z1, r1) in zip(pts, pts[1:]):
        if z0 <= z <= z1: return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
    return pts[0][1]


def plasma(bs):
    """The bright column and six twisted filaments round it (the softer outer shell)."""
    bs.lathe([(z, r, 'lens') for z, r in CORE[:-1]] + [(CORE[-1][0], CORE[-1][1], None)], 24)
    b = bs.p
    segs, hw, ht = 10, 0.055, 0.012
    for k in range(6):
        a0 = D(60 * k + 10)
        pts = []
        for i in range(segs + 1):
            t = i / segs
            z = -1.12 + 2.24 * t
            a = a0 + D(150) * t
            r = core_r(z) + 0.16 + 0.05 * math.sin(math.pi * t)
            pts.append(Vector((r * math.cos(a), r * math.sin(a), z)))
        quads = []
        for i, c in enumerate(pts):
            tg = (pts[min(i + 1, segs)] - pts[max(i - 1, 0)]).normalized()
            rd = Vector((c.x, c.y, 0)).normalized()
            w = rd.cross(tg).normalized(); rd = tg.cross(w).normalized()
            quads.append([c + w * hw + rd * ht, c - w * hw + rd * ht, c - w * hw - rd * ht, c + w * hw - rd * ht])
        for i in range(segs):
            q0, q1 = quads[i], quads[i + 1]
            ctr = (sum(q0, Vector()) + sum(q1, Vector())) / 8
            for j in range(4):
                f = [q0[j], q0[(j + 1) % 4], q1[(j + 1) % 4], q1[j]]
                K.F(b, f, 'glowdim', sum(f, Vector()) / 4 - ctr)
        K.F(b, quads[0], 'glowdim', quads[0][0] - quads[1][0])
        K.F(b, quads[-1], 'glowdim', quads[-1][0] - quads[-2][0])


def rings(bs):
    """Three containment rings round the glass: copper band, pale flanges, a glowing lip on the inner edge."""
    for z in RING_Z:
        S.zlathe(bs.m, [(z - 0.075, 1.40), (z - 0.075, 1.47), (z + 0.075, 1.47), (z + 0.075, 1.40)], NR, None,
                 [None, 'copper', None])
        S.zlathe(bs.m, [(z + 0.11, 1.395), (z - 0.11, 1.395)], NR, None, ['trim'])     # the ring's bore (round the lip)
        for s in (-1, 1):
            z0, z1 = sorted((z + s * 0.075, z + s * 0.11))
            S.zlathe(bs.m, [(z0, 1.395), (z0, 1.50), (z1, 1.50), (z1, 1.395), (z0, 1.395)], NR, None,
                     ['trim', 'trim', 'trim', None])
        S.zlathe(bs.r, [(z + 0.04, 1.405), (z + 0.04, 1.36), (z - 0.04, 1.36), (z - 0.04, 1.405)], NR, None,
                 ['glow', 'glow', 'glow'])
        # armoured clamps at the struts and the spines
        for ang in STRUTS + (0, 180):
            a = D(ang)
            w = SL.radial(a)
            c = SL.P(1.52, a, z)
            SL.obox(bs.m, c, w, (0, 0, 1), 0.09, 0.15, 0.10, 'steel', front='hulldark', ch=0.02)
            if ang in (0, 180): continue
            for dz in (-0.10, 0.10):
                K.bolt(bs.m, c + w * 0.10 + Vector((0, 0, dz)), w, 0.022, 0.012)


def struts(bs):
    for ang in STRUTS:
        a = D(ang)
        K.beam(bs.m, SL.P(STRUT_R, a, -1.66), SL.P(STRUT_R, a, 1.66), SL.tangent(a), 0.035, 0.035, 'trim', 0.01)
    x0, x1, hw = SPINE
    for s in (-1, 1):
        lo, hi = sorted((s * x0, s * x1))
        K.blk(bs.m, (lo, -hw, -1.66), (hi, hw, 1.66), 'hulldark', 0.03, special=[((s, 0, 0), 'panel')], axis='z')
        for z in (-1.30, 1.30):
            for y in (-0.10, 0.10):
                K.bolt(bs.m, (s * x1, y, z), (s, 0, 0), 0.02, 0.012)


def spine_strips(bs):
    """Orange heat strips on the -X spine (above and below the thermal housing), violet ones on the +X spine."""
    x1 = SPINE[1]
    for z0, z1 in ((0.42, 1.58), (-1.58, -0.42)):
        SL.obox(bs.m, (-x1 - 0.008, 0, (z0 + z1) / 2), (-1, 0, 0), (0, 0, 1), 0.07, (z1 - z0) / 2, 0.012, 'heatpaint',
                front='heatpaint')
        SL.obox(bs.m, (-x1 - 0.02, 0, (z0 + z1) / 2), (-1, 0, 0), (0, 0, 1), 0.025, (z1 - z0) / 2 - 0.03, 0.008, 'heat')
    for z0, z1 in ((1.28, 1.58), (-1.58, -1.28)):
        SL.obox(bs.m, (x1 + 0.008, 0, (z0 + z1) / 2), (1, 0, 0), (0, 0, 1), 0.07, (z1 - z0) / 2, 0.012, 'plasmapaint')
        SL.obox(bs.m, (x1 + 0.02, 0, (z0 + z1) / 2), (1, 0, 0), (0, 0, 1), 0.025, (z1 - z0) / 2 - 0.03, 0.008, 'violet')


# ---------------------------------------------------------------- the ports

MX = Matrix.Rotation(math.pi / 2, 4, 'Y')         # local Z -> +X


def plasma_port(bs):
    """The round port drum on +X: back on the spine, the 2.5 m mating flange at x = PX1."""
    prof = [(PX0, 0.0, 'hulldark'), (PX0, 1.02, 'steel'), (PX0 + 0.06, 1.10, 'plasmapaint'), (1.665, 1.10, 'steel'),
            (1.665, PR, 'trim'), (PX1, PR, 'trim'), (PX1, 1.10, 'hulldark'), (PX1, 0.98, 'violet'),
            (PX1, 0.90, 'hulldark'), (PX1, 0.70, 'steel'), (1.705, 0.64, 'recess'), (1.705, 0.60, None)]
    bs.lathe(prof, NR, M=MX)
    # the throat's glowing floor (plasma group) and the grille over it
    tf = 1.708
    S.zlathe(bs.p, [(tf, 0.62), (tf, 0.0)], NR, None, ['lens'], M=MX)
    for y in (-0.36, -0.12, 0.12, 0.36):
        h = math.sqrt(0.645 ** 2 - y ** 2)
        K.blk(bs.m, (1.70, y - 0.03, -h), (1.735, y + 0.03, h), 'steel', 0.008, axis='z')
    K.blk(bs.m, (1.715, -0.62, -0.03), (1.742, 0.62, 0.03), 'steel', 0.008, axis='y')
    m = bs.m
    for k in range(12):                       # on the flange's back (its face stays flat for the vent)
        t = 2 * math.pi * (k + 0.5) / 12
        K.bolt(m, (1.665, 1.18 * math.cos(t), 1.18 * math.sin(t)), (-1, 0, 0), 0.026, 0.014)
    for k in range(8):
        t = 2 * math.pi * (k + 0.5) / 8
        K.bolt(m, (1.63, 1.10 * math.cos(t), 1.10 * math.sin(t)), (0, math.cos(t), math.sin(t)),
               0.02, 0.012)


def thermal_port(b):
    """The thermal port housing, built on +X (then turned to -X): the capacitor/modulator housing and collar."""
    x0 = TX0
    K.blk(b, (1.50, -TH, -TH), (x0, TH, TH), 'hulldark', 0.05, special=[((1, 0, 0), 'hull')], axis='x')
    M = Matrix.Translation((x0, 0, 0)) @ MX
    S.ring(b, -0.005, 0.008, 0.20, 0.25, 20, 'heatpaint', M=M)
    S.ring(b, -0.005, TX1 - x0, 0.13, 0.20, 20, 'steel', inner='recess', top='trim', M=M)
    K.nprism(b, (x0, 0, 0), (1, 0, 0), 0.135, -0.01, 0.002, 20, 'recess', 'recess')
    for k in range(3):
        t = 2 * math.pi * k / 3 + math.pi / 2
        K.nprism(b, (x0, 0.06 * math.cos(t), 0.06 * math.sin(t)), (1, 0, 0), 0.022, -0.002, 0.010, 8, 'steel', 'bolt')
    for y in (-0.27, 0.27):
        for z in (-0.27, 0.27):
            K.bolt(b, (x0, y, z), (1, 0, 0), 0.03, 0.012)
    # heat-red straps from the housing over the spine's edges
    for z in (-0.25, 0.25):
        K.blk(b, (1.51, -0.36, z - 0.04), (1.70, 0.36, z + 0.04), 'heatpaint', 0.01, axis='y')
    n = 20
    p = lambda r, t: Vector((x0 + 0.004, r * math.cos(t), r * math.sin(t)))
    for j in range(n):
        t0, t1 = 2 * math.pi * j / n, 2 * math.pi * (j + 1) / n
        K.F(b, [p(0.26, t0), p(0.29, t0), p(0.29, t1), p(0.26, t1)], 'heat', (1, 0, 0))


# ---------------------------------------------------------------- plates, xenon

def plates(m):
    for reg, ang, z in (('plateI', 270, -1.75), ('plateP', 0, 1.75), ('plateT', 180, 1.75)):
        w, h = PLATES[reg][1]
        a = D(ang)
        SL.obox(m, SL.P(CAP_R - 0.015, a, z), SL.radial(a), (0, 0, 1), w / 2, h / 2, 0.04, 'hulldark', front=reg)
    # violet / heat paint flashes either side of the port plates
    for ang, nm in ((0, 'plasmapaint'), (180, 'heatpaint')):
        a = D(ang)
        for s in (-1, 1):
            c = SL.P(CAP_R - 0.015, a, 1.75) + SL.tangent(a) * s * 0.42
            SL.obox(m, c, SL.radial(a), (0, 0, 1), 0.06, 0.085, 0.035, 'hulldark', front=nm)


def xenon(m):
    for ang in (112.5, 247.5):
        a = D(ang)
        w = SL.radial(a)
        c = SL.P(CAP_R + 0.02, a, -1.75)
        SL.obox(m, c, w, (0, 0, 1), 0.10, 0.085, 0.06, 'hulldark', front='panel', ch=0.015)
        K.nprism(m, c + w * 0.06, w, 0.05, 0.0, 0.16, 10, 'copperdark', 'copperdark')        # the feed stub
        K.nprism(m, c + w * 0.20, w, 0.075, 0.0, 0.035, 10, 'steel', 'trim')                  # its flange
        K.nprism(m, c + Vector((0, 0, 0.085)), (0, 0, 1), 0.02, 0.0, 0.08, 8, 'steel', 'steel')   # the valve stem
        S.ring(m, -0.012, 0.012, 0.06, 0.08, 12, 'steel', M=Matrix.Translation(c + Vector((0, 0, 0.16))))


# ---------------------------------------------------------------- build

def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    kit()
    tex, nrm, glow = S.texture(PART, out, [(k, v[1], v[2]) for k, v in PLATES.items()], seed=37)
    mat = S.material(PART, tex, nrm, glow)
    gtex = mulib.save_png(PART + '_Glass', np.ones((32, 32, 3), np.float32), out)
    gmat = mulib.glass_material(PART + 'Glass', gtex, (0.70, 0.84, 1.0), 0.15)
    model = mulib.root('model')
    bs = Builders()
    caps(bs); electrodes(bs); plasma(bs); rings(bs); struts(bs); spine_strips(bs)
    plasma_port(bs)
    placed(bs.m, thermal_port, rz(math.pi))
    plates(bs.m); xenon(bs.m)
    flatten_uvs(bs.p); flatten_uvs(bs.r)
    hull = K.mesh(PART, bs.m, mat, model)
    go = mulib.mesh_object('chamberGlass', glass().bm, gmat, model)
    po = K.mesh('plasmaGlow', bs.p, mat, mulib.empty('plasma', model, (0, 0, 0)))
    ro = K.mesh('ringGlow', bs.r, mat, mulib.empty('rings', model, (0, 0, 0)))
    K.report(PART, [hull, go, po, ro])
    print(f'{PART}: main {K.tris(hull)}, glass {K.tris(go)}, plasma {K.tris(po)}, rings {K.tris(ro)}')
    ts = [2 * math.pi * k / 24 for k in range(24)]
    rim = CAP_R / math.cos(math.pi / N)
    mulib.hull_collider(model, [Vector((rim * math.cos(t), rim * math.sin(t), z)) for t in ts for z in (-1.9, 1.9)] +
                        [Vector((1.32 * math.cos(t), 1.32 * math.sin(t), z)) for t in ts for z in (-HALF, HALF)])
    mulib.hull_collider(model, [Vector((-x, y, z)) for x in (1.55, TX1) for y in (-TH, TH) for z in (-TH, TH)])
    mulib.hull_collider(model, [Vector((x, PR * math.cos(t), PR * math.sin(t))) for x in (PX0, PX1) for t in ts])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0)
        render = mulib.render_previews
        def without_glass_for_backfaces(folder, views, **kw):
            """The back-face renders leave the glass out (seen through it, magenta would be too faint to count)."""
            go.hide_render = any(v[0].startswith('backfaces-') for v in views)
            return render(folder, views, **kw)
        mulib.render_previews = without_glass_for_backfaces
        K.previews(o['preview'], mat, glow, (0.62, 0.45, 1.0), [
            ('ion5-three-quarter.png', (9, -10.5, 6), t, True),
            ('ion5-side.png', (0.5, -14, 0.4), t, False),
            ('ion5-plasma.png', (2.6, -5.2, 0.9), (0, 0, 0), True),
            ('ion5-thermal.png', (-7.5, -6, 2.5), (-1.2, 0, 0), True),
            ('ion5-plasma-port.png', (8, 5, 3), (1.2, 0, 0), True),
            ('ion5-top.png', (2, -3, 12), t, False),
            ('ion5-below.png', (-7, 8, -7), t, True),
            ('ion5-plate.png', (0.4, -5, -1.4), (0, -1.6, -1.75), False),
            ('ion5-xenon.png', (-2.6, -4.6, -0.9), (-0.7, -1.6, -1.75), False),
        ], strength=1.6)


main()
