"""TB-I Ionization Chamber: takes the power modulator's heat through a thermal conduit, and xenon, and makes plasma.
Not a beam part: a big glass "T-shape" (tubular Edison) bulb lying on its side on a radial mount, in the superlaser
style (dark gunmetal steel, pale trim, copper windings), orange heat accents at its base (the thermal input) and violet
plasma accents at its neck (the plasma output).

Along X (5.0 m overall, the bulb's axis on the X axis through the origin):
- x = -2.50 .. -2.14, the thermal input: the capacitor/modulator-style port housing (0.68 m square) for the 1 m TB-H
  thermal conduit, a heat-red ring and a steel collar round a black socket with three pins, an orange glowing ring;
  its mating face (the collar's end) at x = -2.50. Behind it a heat-red insulator cone (the bulb base's "eyelet").
- x = -2.14 .. -1.62, the screw base: an Edison thread (eight pale ridges, r 0.755..0.80), an orange glowing ring on
  its back shoulder, a steel rim round its mouth. The glass's end sits in its bore (r 0.70) with clearance. Inside, a
  steel electrode stem with a copper winding stands on the bore's floor, out to x = -1.36 (seen through the glass).
- The glass: r 0.66 in the base, a rounded shoulder (x -1.62 .. -1.20) up to the body (r 1.0, x -1.20 .. 1.20), a
  rounded shoulder down (x 1.20 .. 1.62) to the neck (r 0.60, x 1.62 .. 1.85) and a rounded tip (to x = 2.15).
  One surface, normals outward, smooth.
- Three containment coils (x = -0.8, 0, +0.8) round the body: a copper winding band between two pale flanges (r 1.06
  .. 1.26), a glowing lip on the bore (r 1.025, 25 mm off the glass); two pale tie bars along the top quarters.
- x = 1.66 .. 1.80, a steel collar round the neck (clear of it); four struts from it out to the plasma output: a
  round mating flange 2.5 m across (to match the TB-E Thermal Vent's 2.5 m flange), back at x = 2.30, its flat face
  at x = 2.50 with a violet glowing ring and a shallow glowing throat; on its back, facing the bulb's tip, a glowing
  intake funnel.
- Under the middle, the mount: a flat pad (2.5 x 1.9 m, its underside at z = -1.80, the surface-attach face), a
  pedestal on it, and three curved saddles that cup the coils from below (r 1.25 .. 1.42, 110 deg), four gussets.
  Plates: "TB-I / IONIZATION CHAMBER" on the pedestal's -Y side, "THERMAL" on its -X end, "PLASMA" on its +X end; two
  xenon feed inlets (valve block, handwheel, flanged stub) on its -Y side either side of the plate.

Inside the glass, the plasma: a three-turn helical filament (a thick glowing tube, r 0.45, x -1.05 .. 1.05, coming in
to the axis at its ends like a bulb's coiled filament) and three thin wisps (r ~0.7) spiralling the other way; these
spin. A dim core glow runs along the axis from the electrode to the tip (swelling in the tip); it and the port's
throats (the funnel and the face's throat) don't spin.

Run with tools/model.py SuperlaserIonizer. Writes model.mu, SuperlaserIonizer.png (+_NRM, _Emissive, _Glass).

Axes (Blender): the bulb's axis is Blender X (= KSP X); Blender Z is KSP/Unity Y (up, the surface normal when
radially attached); Blender Y is KSP Z. Nodes (KSP): thermal port face at (-2.5, 0, 0) facing -X (size 1), plasma
flange face at (2.5, 0, 0) facing +X (size 2), the pad's underside at (0, -1.8, 0) facing -Y (surface attach).
Transforms: "model" (root) > "SuperlaserIonizer" (the static mesh, main material), "chamberGlass" (the glass,
KSP/Alpha/Translucent Specular, its own material, _Color alpha 0.75, _SpecColor alpha 0.1); "plasma" (glow group, an
empty at the origin) > "plasmaGlow" (the core and the port's throats: neutral white emissive, tinted at runtime) and
"plasmaSpin" (an empty at the origin, identity rotation: spin it about its local X, the bulb's axis) >
"plasmaFilament" (the helix and the wisps, neutral white emissive); "rings" (glow group, an empty at the origin) >
"ringGlow" (the coils' inner lips: neutral white emissive).
Colliders: "collider" x4 (convex hulls: the body and coils, the base and thermal port, the neck and plasma flange,
the mount).
Texture (1024 x 1024): v 0-0.5 the superlaser swatches (slkit_power.NAMES with 'grav' -> 'heat' (orange glow),
'gravglow' -> 'heatpaint' (heat-red paint), 'stripe' -> 'plasmapaint' (violet paint), 'cable' -> 'violet' (violet
glow)); v 0.5-0.75 the plates. The glass texture: 32 x 32 RGBA, white, alpha 1.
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
NG = 64                                 # glass (round the axis)
N = 48                                  # base, flange
NR = 48                                 # coils
MX = Matrix.Rotation(math.pi / 2, 4, 'Y')        # a zlathe's local Z -> world +X (the profile's z is world x)

# the glass profile
G_BASE, G_SH0, G_BODY, G_SH1, G_NECK, G_TIP = -1.86, -1.62, 1.20, 1.62, 1.85, 2.15
G_R, G_RB, G_RN = 1.0, 0.66, 0.60       # body, in the base, neck
COILS = (-0.8, 0.0, 0.8)
C_BORE, C_OUT, C_BAND, C_HW, C_FL = 1.06, 1.26, 1.20, 0.15, 0.04
SAD = (1.25, 1.42, D(55))               # saddles: inner, outer radius, half angle from straight down
PAD = (1.25, 0.95, -1.80, -1.66)        # half x, half y, underside, top
PED = (1.0, 0.60, -1.30)                # pedestal: half x, half y, top
FL_BACK, FL_FACE, FL_R = 2.30, 2.50, 1.25
TX0, TX1, TH = 2.485, 2.50, 0.34        # the thermal housing (built on +X, turned to -X): face, collar end, half size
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
    """The main mesh (m), the plasma glow (p), the rings' glow (r) and the spinning filament (s)."""
    def __init__(self):
        self.m, self.p, self.r, self.s = mulib.Builder(), mulib.Builder(), mulib.Builder(), mulib.Builder()

    def __getitem__(self, name):
        return self.p if name in PLASMA_SW else self.r if name in RING_SW else self.m

    def xlathe(self, prof, n, rot=None):
        """slkit_power.zlathe round the X axis over [(x, r, swatch of the band to the next point)], each band into its
        builder. Faces point away from the axis while x increases; at a constant x they face -X when r grows."""
        pts = [(x, r) for x, r, _ in prof]
        names = [p[2] for p in prof[:-1]]
        for b in (self.m, self.p, self.r):
            sel = [nm if nm is not None and self[nm] is b else None for nm in names]
            if any(sel): S.zlathe(b, pts, n, None, sel, rot=rot, M=MX)


def ax(x, r, t):
    """A point at distance r from the X axis, at angle t (0 = +Y, 90 deg = +Z)."""
    return Vector((x, r * math.cos(t), r * math.sin(t)))


# ---------------------------------------------------------------- the glass

def smooth(t):
    return t * t * (3 - 2 * t)


def glass_profile():
    """[(x, r)] from the open end in the base to the tip."""
    p = [(G_BASE, G_RB), (-1.74, G_RB)]
    n = 10
    for i in range(n + 1):                       # the base shoulder: a rounded rise from the base to the body
        t = i / n
        p.append((G_SH0 + (-1.20 - G_SH0) * t, G_RB + (G_R - G_RB) * math.sin(t * math.pi / 2) ** 0.8 * smooth(min(1, t * 1.6)) ** 0.25))
    for x in (-0.6, 0.0, 0.6):
        p.append((x, G_R))
    for i in range(n + 1):                       # the neck shoulder: round over, then a concave run into the neck
        t = i / n
        p.append((G_BODY + (G_SH1 - G_BODY) * t, G_RN + (G_R - G_RN) * (1 - smooth(t))))
    p.append((1.74, G_RN))
    for i in range(9):                           # the rounded tip (an elliptical dome), its apex closed separately
        ph = math.pi / 2 * i / 9
        p.append((G_NECK + (G_TIP - G_NECK) * math.sin(ph), G_RN * math.cos(ph)))
    # drop near-duplicates
    out = [p[0]]
    for q in p[1:]:
        if abs(q[0] - out[-1][0]) > 1e-4 or abs(q[1] - out[-1][1]) > 1e-4: out.append(q)
    return out


def glass():
    """One smooth surface, normals outward; open at the base end (inside the base's bore), closed at the tip."""
    g = mulib.Builder()
    prof = glass_profile()
    L = len(prof)
    rings = [[g.v(ax(x, r, 2 * math.pi * j / NG)) for j in range(NG)] for x, r in prof]
    for i in range(L - 1):
        (x0, r0), (x1, r1) = prof[i], prof[i + 1]
        for j in range(NG):
            j2 = (j + 1) % NG
            q = [rings[i][j], rings[i][j2], rings[i + 1][j2], rings[i + 1][j]]
            c = sum((v.co for v in q), Vector()) / 4
            out = c - Vector((min(c.x, G_NECK), 0, 0))
            g.face(q, [(j / NG, i / L), ((j + 1) / NG, i / L), ((j + 1) / NG, (i + 1) / L), (j / NG, (i + 1) / L)],
                   True, out)
    apex = g.v((G_TIP, 0, 0))
    for j in range(NG):
        j2 = (j + 1) % NG
        g.face([rings[-1][j], rings[-1][j2], apex], [(j / NG, (L - 1) / L), ((j + 1) / NG, (L - 1) / L), (0.5, 1)], True,
               Vector((1, 0, 0)))
    return g


# ---------------------------------------------------------------- the base (thermal input)

def base(bs):
    th = []
    x = -2.14
    for k in range(8):                           # the Edison thread: eight rounded ridges
        th += [(x, 0.80, 'trim'), (x + 0.0275, 0.755, 'steel')]
        x += 0.055
    prof = [(-2.24, 0.0, 'hulldark'), (-2.24, 0.50, 'heatpaint'), (-2.14, 0.62, 'hulldark'), (-2.14, 0.68, 'heat'),
            (-2.14, 0.74, 'trim')] + th + \
           [(-1.70, 0.80, 'trim'), (-1.70, 0.83, 'steel'), (-1.62, 0.83, 'trim'), (-1.62, 0.70, 'hulldark'),
            (-1.90, 0.70, 'hulldark'), (-1.90, 0.0, None)]
    bs.xlathe(prof, N)
    for k in range(12):                          # bolts round the rim band
        t = 2 * math.pi * (k + 0.5) / 12
        K.bolt(bs.m, ax(-1.66, 0.83, t), ax(0, 1, t), 0.022, 0.012)
    # the electrode stem on the bore's floor (seen through the glass)
    stem = [(-1.905, 0.26, 'trim'), (-1.80, 0.26, 'steel'), (-1.80, 0.20, 'steel'), (-1.75, 0.20, 'copperdark'),
            (-1.75, 0.235, 'copper'), (-1.55, 0.235, 'copperdark'), (-1.55, 0.20, 'steel'), (-1.42, 0.20, 'trim'),
            (-1.36, 0.12, 'steel'), (-1.36, 0.0, None)]
    bs.xlathe(stem, 24)


def thermal_port(b):
    """The thermal port housing, built on +X (then turned to -X): the capacitor/modulator housing and collar."""
    x0 = TX0
    K.blk(b, (2.20, -TH, -TH), (x0, TH, TH), 'hulldark', 0.05, special=[((1, 0, 0), 'hull')], axis='x')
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
    # heat-red straps round the housing's sides
    for xx in (2.29, 2.40):
        K.blk(b, (xx - 0.03, -TH - 0.012, -TH - 0.012), (xx + 0.03, TH + 0.012, TH + 0.012), 'heatpaint', 0.02, axis='x')
    n = 20
    p = lambda r, t: Vector((x0 + 0.004, r * math.cos(t), r * math.sin(t)))
    for j in range(n):
        t0, t1 = 2 * math.pi * j / n, 2 * math.pi * (j + 1) / n
        K.F(b, [p(0.26, t0), p(0.29, t0), p(0.29, t1), p(0.26, t1)], 'heat', (1, 0, 0))


# ---------------------------------------------------------------- the coils

def coils(bs):
    m = bs.m
    for c in COILS:
        S.zlathe(m, [(c - 0.11, C_BORE + 0.02), (c - 0.11, C_BAND), (c + 0.11, C_BAND), (c + 0.11, C_BORE + 0.02)], NR,
                 None, [None, 'copper', None], M=MX)
        S.zlathe(m, [(c + C_HW, C_BORE), (c - C_HW, C_BORE)], NR, None, ['trim'], M=MX)         # the bore
        for s in (-1, 1):
            z0, z1 = sorted((c + s * (C_HW - C_FL), c + s * C_HW))
            S.zlathe(m, [(z0, C_BORE), (z0, C_OUT), (z1, C_OUT), (z1, C_BORE), (z0, C_BORE)], NR, None,
                     ['trim', 'steel', 'trim', None], M=MX)
            for k in range(8):
                t = 2 * math.pi * (k + 0.5) / 8
                K.bolt(m, ax(c + s * C_HW, 1.19, t), (s, 0, 0), 0.022, 0.012)
        S.zlathe(bs.r, [(c + 0.04, C_BORE + 0.01), (c + 0.04, 1.025), (c - 0.04, 1.025), (c - 0.04, C_BORE + 0.01)], NR,
                 None, ['glow', 'glow', 'glow'], M=MX)
    # two tie bars along the top quarters, resting on the flanges
    for a in (D(40), D(140)):
        K.beam(m, ax(-1.0, 1.29, a), ax(1.0, 1.29, a), ax(0, 1, a + math.pi / 2), 0.05, 0.04, 'trim', 0.01)
        for c in COILS:
            SL.obox(m, ax(c, 1.33, a), ax(0, 1, a), (1, 0, 0), 0.07, 0.16, 0.02, 'steel', front='hulldark', ch=0.015)


# ---------------------------------------------------------------- the neck and the plasma output

def plasma_port(bs):
    # the collar round the neck (clear of the glass)
    S.zlathe(bs.m, [(1.66, 0.635), (1.66, 0.74), (1.80, 0.74), (1.80, 0.635), (1.66, 0.635)], N, None,
             ['trim', 'steel', 'trim', 'hulldark'], M=MX)
    for k in range(8):
        t = 2 * math.pi * (k + 0.5) / 8
        K.bolt(bs.m, ax(1.73, 0.74, t), ax(0, 1, t), 0.02, 0.012)
    # four struts from it to the flange's back
    for k in range(4):
        t = D(45 + 90 * k)
        K.beam(bs.m, ax(1.70, 0.73, t), ax(FL_BACK + 0.02, 1.00, t), ax(0, 1, t + math.pi / 2), 0.05, 0.035, 'hulldark', 0.01)
    # the flange: intake funnel facing the tip, back, rim, the flat mating face with its violet ring and throat
    prof = [(2.27, 0.0, 'lens'), (2.27, 0.14, 'glowdim'), (2.20, 0.24, 'trim'), (2.20, 0.30, 'steel'),
            (FL_BACK, 0.44, 'hulldark'), (FL_BACK, 1.10, 'steel'), (FL_BACK, FL_R, 'plasmapaint'), (2.40, FL_R, 'trim'),
            (FL_FACE, FL_R, 'hulldark'), (FL_FACE, 1.10, 'violet'), (FL_FACE, 0.98, 'hulldark'), (FL_FACE, 0.62, 'steel'),
            (FL_FACE, 0.52, 'recess'), (2.44, 0.46, 'lens'), (2.44, 0.0, None)]
    bs.xlathe(prof, N)
    for k in range(12):                       # on the flange's back (its face stays flat for the vent)
        t = 2 * math.pi * (k + 0.5) / 12
        K.bolt(bs.m, ax(FL_BACK, 1.18, t), (-1, 0, 0), 0.026, 0.014)


# ---------------------------------------------------------------- the plasma

def plasma(bs):
    """The core (static, along the axis, swelling in the tip) and the spinning filament and wisps."""
    core = [(-1.37, 0.0), (-1.37, 0.06), (-1.2, 0.09), (0.0, 0.11), (1.2, 0.09), (1.62, 0.12), (1.85, 0.30),
            (2.02, 0.26), (2.10, 0.12), (2.12, 0.0)]
    bs.xlathe([(x, r, 'glowdim') for x, r in core[:-1]] + [(core[-1][0], core[-1][1], None)], 16)
    uv_hot, uv_dim = K.centre('lens'), K.centre('glowdim')
    # the helical filament: three turns, coming in to the axis at its ends
    n, x0, x1, R = 108, -1.05, 1.05, 0.45
    pts = []
    for i in range(n + 1):
        t = i / n
        ramp = smooth(min(1.0, t / 0.12, (1 - t) / 0.12))
        a = 2 * math.pi * 3 * t
        pts.append(ax(x0 + (x1 - x0) * t, R * ramp, a))
    mulib.tube(bs.s, pts, 0.07, uv_hot, sides=8)
    # three thin wisps the other way round, further out
    for k in range(3):
        n, pts = 40, []
        for i in range(n + 1):
            t = i / n
            r = 0.66 + 0.08 * math.sin(2 * math.pi * (2 * t + k / 3))
            pts.append(ax(-0.95 + 1.9 * t, r * smooth(min(1.0, t / 0.08, (1 - t) / 0.08)) ** 0.5, D(120 * k) - 2 * math.pi * 1.5 * t))
        mulib.tube(bs.s, pts, 0.022, uv_dim, sides=6)


# ---------------------------------------------------------------- the mount

def sector(b, x0, x1, r0, r1, a0, a1, n, name, inner='steel'):
    """A curved saddle round the X axis: angles from straight down (-Z), towards +Y."""
    P = lambda x, r, a: Vector((x, r * math.sin(a), -r * math.cos(a)))
    As = [a0 + (a1 - a0) * i / n for i in range(n + 1)]
    for i in range(n):
        a, b_ = As[i], As[i + 1]
        mid = (a + b_) / 2; rd = Vector((0, math.sin(mid), -math.cos(mid)))
        K.F(b, [P(x0, r1, a), P(x1, r1, a), P(x1, r1, b_), P(x0, r1, b_)], name, rd)
        K.F(b, [P(x0, r0, a), P(x1, r0, a), P(x1, r0, b_), P(x0, r0, b_)], inner, -rd)
        for x, s in ((x0, -1), (x1, 1)):
            K.F(b, [P(x, r0, a), P(x, r1, a), P(x, r1, b_), P(x, r0, b_)], 'hulldark', (s, 0, 0))
    for a, s in ((a0, -1), (a1, 1)):
        tg = Vector((0, math.cos(a), math.sin(a))) * s
        K.F(b, [P(x0, r0, a), P(x1, r0, a), P(x1, r1, a), P(x0, r1, a)], 'trim', tg)


def mount(bs):
    m = bs.m
    hx, hy, z0, z1 = PAD
    K.blk(m, (-hx, -hy, z0), (hx, hy, z1), 'hulldark', 0.04, special=[((0, 0, 1), 'panel'), ((0, 0, -1), 'hulldark')], axis='z')
    px, py, pz = PED
    K.blk(m, (-px, -py, z1 - 0.04), (px, py, pz), 'hull', 0.04, special=[((0, 0, 1), 'hulldark')], axis='z')
    for c in COILS:
        sector(m, c - 0.18, c + 0.18, SAD[0], SAD[1], -SAD[2], SAD[2], 12, 'hull')
    # gussets from the pad up to the end saddles' flanks
    for x in (-0.92, 0.92):
        for s in (-1, 1):
            pol = [(s * 0.58, z1 - 0.02), (s * 0.88, z1 - 0.02), (s * 1.06, -1.0), (s * 0.58, -1.25)]
            K.loft(m, [Vector((x - 0.04, y, z)) for y, z in pol], [Vector((x + 0.04, y, z)) for y, z in pol], 'steel',
                   capname='hulldark')
    # bolts on the pad's top, round the pedestal
    for x in (-1.12, -0.4, 0.4, 1.12):
        for y in (-0.82, 0.82):
            K.bolt(m, (x, y, z1), (0, 0, 1), 0.03, 0.014)


def plates(m):
    px, py, _ = PED
    zc = (PAD[3] + PED[2]) / 2
    w, h = PLATES['plateI'][1]
    SL.obox(m, (0, -py - 0.01, zc), (0, -1, 0), (0, 0, 1), w / 2, h / 2, 0.025, 'hulldark', front='plateI')
    for reg, s, paint in (('plateT', -1, 'heatpaint'), ('plateP', 1, 'plasmapaint')):
        w, h = PLATES[reg][1]
        SL.obox(m, (s * (px + 0.01), 0, zc), (s, 0, 0), (0, 0, 1), w / 2, h / 2, 0.025, 'hulldark', front=reg)
        for t in (-1, 1):                      # paint flashes either side of the end plates
            SL.obox(m, (s * (px + 0.01), t * 0.42, zc), (s, 0, 0), (0, 0, 1), 0.06, 0.085, 0.022, 'hulldark', front=paint)


def xenon(m):
    py = PED[1]
    zc = (PAD[3] + PED[2]) / 2
    w = Vector((0, -1, 0))
    for x in (-0.55, 0.55):
        c = Vector((x, -py - 0.08, zc - 0.02))
        SL.obox(m, c, w, (0, 0, 1), 0.10, 0.085, 0.09, 'hulldark', front='panel', ch=0.015)
        K.nprism(m, c + w * 0.08, w, 0.05, 0.0, 0.14, 10, 'copperdark', 'copperdark')        # the feed stub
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
    # the glass: white RGBA (alpha 1); _Color alpha 0.75; a low specular alpha so it doesn't read as opaque
    gtex = mulib.save_png(PART + '_Glass', np.ones((32, 32, 3), np.float32), out, alpha=np.ones((32, 32), np.float32))
    gmat = mulib.glass_material(PART + 'Glass', gtex, (0.60, 0.70, 0.82), 0.75)
    for it in gmat.mumatprop.color.properties:
        if it.name == '_SpecColor': it.value = (0.9, 0.9, 0.9, 0.1)
    model = mulib.root('model')
    bs = Builders()
    base(bs)
    placed(bs.m, thermal_port, rz(math.pi))
    coils(bs); plasma_port(bs); plasma(bs); mount(bs)
    plates(bs.m); xenon(bs.m)
    flatten_uvs(bs.p); flatten_uvs(bs.r)
    hull = K.mesh(PART, bs.m, mat, model)
    go = mulib.mesh_object('chamberGlass', glass().bm, gmat, model)
    pe = mulib.empty('plasma', model, (0, 0, 0))
    po = K.mesh('plasmaGlow', bs.p, mat, pe)
    so = K.mesh('plasmaFilament', bs.s, mat, mulib.empty('plasmaSpin', pe, (0, 0, 0)))
    ro = K.mesh('ringGlow', bs.r, mat, mulib.empty('rings', model, (0, 0, 0)))
    K.report(PART, [hull, go, po, so, ro])
    print(f'{PART}: main {K.tris(hull)}, glass {K.tris(go)}, plasma {K.tris(po)}, filament {K.tris(so)}, rings {K.tris(ro)}')
    ts = [2 * math.pi * k / 24 for k in range(24)]
    circ = lambda x, r: [ax(x, r, t) for t in ts]
    mulib.hull_collider(model, circ(-1.62, 0.83) + circ(-1.20, G_R) + circ(-0.95, C_OUT) + circ(0.95, C_OUT) +
                        circ(1.20, G_R) + circ(1.62, 0.74))
    mulib.hull_collider(model, circ(-1.62, 0.83) + circ(-2.14, 0.80) +
                        [Vector((-x, y, z)) for x in (2.20, TX1) for y in (-TH, TH) for z in (-TH, TH)])
    mulib.hull_collider(model, circ(1.62, 0.74) + circ(FL_BACK, FL_R) + circ(FL_FACE, FL_R))
    hx, hy, z0, _ = PAD
    sx = SAD[1] * math.sin(SAD[2]); sz = -SAD[1] * math.cos(SAD[2])
    mulib.hull_collider(model, [Vector((x, y, z0)) for x in (-hx, hx) for y in (-hy, hy)] +
                        [Vector((x, y, sz)) for x in (-0.98, 0.98) for y in (-sx, sx)] +
                        [Vector((x, 0, -SAD[1])) for x in (-0.98, 0.98)])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, -0.2)
        render = mulib.render_previews
        def without_glass_for_backfaces(folder, views, **kw):
            """The back-face renders leave the glass out (seen through it, magenta would be too faint to count)."""
            go.hide_render = any(v[0].startswith('backfaces-') for v in views)
            return render(folder, views, **kw)
        mulib.render_previews = without_glass_for_backfaces
        K.previews(o['preview'], mat, glow, (0.62, 0.45, 1.0), [
            ('ion6-three-quarter.png', (10, -12, 6.5), t, True),
            ('ion6-side.png', (0.0, -16, 0.2), t, False),
            ('ion6-plasma.png', (1.5, -6.5, 2.5), (0, 0, 0), True),
            ('ion6-thermal.png', (-8, -6, 2.5), (-2.0, 0, 0), True),
            ('ion6-plasma-port.png', (8, 5, 2.5), (2.2, 0, 0), True),
            ('ion6-top.png', (1.5, -3, 15), t, True),
            ('ion6-below.png', (-7, 8, -7), t, True),
            ('ion6-plate.png', (0.6, -5.5, -1.2), (0, -0.6, -1.48), False),
            ('ion6-mount.png', (-5.5, -5.0, -1.0), (-0.6, 0, -1.3), False),
        ], strength=1.6)


main()
