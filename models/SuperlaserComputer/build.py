"""TB-C Superlaser Firing Computer: a small radial console box that opens the superlaser's firing console, in the
superlaser style (dark gunmetal plating, pale trim, neutral glows tinted at runtime by the crystal's colour).

A sturdy armoured box 1.0 m wide, 0.7 m along the hull and 0.45 m deep: a chamfered pale mounting flange (bolted
along its top and bottom strips) carries a housing whose front face is slanted about 22 deg (deep at -Y, shallow at
+Y), so the face looks out and towards +Y (KSP +Z). Trim rails run along the slanted face's top and bottom edges. On
the face: a raised pale bezel round a recessed dark glass screen showing seven glowing fader columns (dim tracks,
bright bars of different heights, brighter caps) under a bright header strip; to its right a red FIRE lamp
(an octagonal lamp in a hazard-striped guard collar) over the stencilled "TB-C / FIRING COMPUTER" plate; a steel grab
handle at each end of the face. Each side carries a dark vent recess with seven heat-sink fins standing out of it.

Run with tools/model.py SuperlaserComputer. Writes model.mu, SuperlaserComputer.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its back face, at the origin, and stands out of the hull along +Z (KSP +Y): the
surface-attach node is at the origin pointing KSP -Y. +Y (KSP +Z) runs along the hull (ammokit's convention); the
screen leans towards +Y (TILT below flips it).
Transforms:
- "SuperlaserComputer" (the body, static).
- "screen": a glow empty at the origin > "screenGlow" (the header strip, fader tracks, bars and caps: neutral
  white/grey emissive, for a crystal-tinted ModuleFFWStateGlow).
- "fire": a glow empty at the origin > "fireGlow" (the FIRE lamp: painted red in the emissive map, so drive it with a
  white, untinted ModuleFFWStateGlow).
- Collider: "collider" (one convex hull round the flange, housing and fins).
Texture (1024 x 1024): v 0-0.5 the swatches (NAMES); v 0.5-0.75, u 0-0.5 the TB-C plate.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserShaft'))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserGenerator'))
import slkit as L
import slkit_power as S
from slkit_power import K, mulib
from mathutils import Matrix, Vector

PART = 'SuperlaserComputer'
TILT = 1                                    # +1: the screen leans towards +Y (KSP +Z); -1: towards -Y
FW, FH, FT = 0.5, 0.35, 0.04                # the flange: half width (x), half height (y), thickness
HX, HY = 0.44, 0.30                         # the housing: half width, half height
# The housing's side outline (y, z), convex: deep at -Y, the slanted face from A to B.
A, B = (-0.25, 0.45), (0.25, 0.25)
OUTLINE = [(-HY, FT), (HY, FT), (HY, 0.21), B, A, (-HY, 0.40)]
PL = dict(w=0.16, h=0.09)
EXTRA = {'plateC': (0.004, 0.504, 0.496, 0.746)}

NAMES = ['hull', 'panel', 'hulldark', 'trim', 'trimdark', 'steel', 'recess', 'screen',
         'bolt', 'stripe', 'glow', 'glowdim', 'lens', 'red']
SPEC = {'hull': ((0.18, 0.19, 0.21), 1.55, 0.45), 'panel': ((0.23, 0.24, 0.265), 1.45, 0.45),
        'hulldark': ((0.12, 0.125, 0.14), 1.6, 0.4), 'trim': ((0.55, 0.57, 0.60), 1.15, 0.55),
        'trimdark': ((0.34, 0.35, 0.38), 1.35, 0.5), 'steel': ((0.40, 0.41, 0.44), 1.2, 0.65),
        'recess': ((0.035, 0.037, 0.042), 1.0, 0.15), 'screen': ((0.03, 0.04, 0.05), 1.0, 0.95),
        'bolt': ((0.42, 0.43, 0.46), 1.2, 0.6), 'stripe': ((0.86, 0.68, 0.12), 0.95, 0.5),
        'glow': ((0.72, 0.74, 0.76), 1.0, 0.8), 'glowdim': ((0.42, 0.42, 0.43), 1.0, 0.7),
        'lens': ((0.86, 0.87, 0.88), 0.95, 0.95), 'red': ((0.85, 0.10, 0.06), 1.0, 0.9)}
GLOWS = {'glow': (0.92, 0.92, 0.92), 'glowdim': (0.40, 0.40, 0.40), 'lens': (1.0, 1.0, 1.0), 'red': (1.0, 0.15, 0.08)}
SCREEN = ('glow', 'glowdim', 'lens')


class Builders:
    """The body (m), the screen glow (s) and the FIRE lamp (f), picked by swatch."""
    def __init__(self):
        self.m, self.s, self.f = mulib.Builder(), mulib.Builder(), mulib.Builder()

    def __getitem__(self, name):
        return self.s if name in SCREEN else self.f if name == 'red' else self.m


def texture(out, seed=57):
    K.setup(NAMES, EXTRA)
    pl = [dict(reg=K.REG['plateC'], size=(PL['w'], PL['h']), bg=S.PLATE_BG, border=S.PLATE_BORDER,
               border_w=min(PL['w'], PL['h']) * 0.05,
               lines=[(t, lh, mid, S.PLATE_INK) for t, lh, mid in [('TB-C', 0.032, 0.66), ('FIRING COMPUTER', 0.012, 0.27)]],
               bar=(0.46, PL['h'] * 0.03, (0.18, 0.19, 0.21)))]
    return K.texture(PART, out, SPEC, GLOWS, pl, seed=seed)


# The slanted face's frame: centre C, u across (+X), v up the slope, w out of it.
_A, _B = Vector((0, A[0] * TILT, A[1])), Vector((0, B[0] * TILT, B[1]))
C = (_A + _B) / 2
VU = (_B - _A).normalized()
U = Vector((1, 0, 0)) if TILT > 0 else Vector((-1, 0, 0))
W = U.cross(VU) if U.cross(VU).z > 0 else -U.cross(VU)
HALF_V = (_B - _A).length / 2


def fp(u, v, off):
    """A point on (off above) the slanted face."""
    return C + U * u + VU * v + W * off


def fbox(b, u0, u1, v0, v1, z0, z1, name, front=None, ch=0.0, back=False):
    """A box on the face: u0..u1 across, v0..v1 up the slope, z0..z1 above it."""
    L.obox(b, fp((u0 + u1) / 2, (v0 + v1) / 2, (z0 + z1) / 2), W, VU, (u1 - u0) / 2, (v1 - v0) / 2, (z1 - z0) / 2,
           name, front=front, ch=ch, back=back)


def ymap(y):
    return y * TILT


def body(bs):
    m = bs.m
    # Flange, chamfered round its outline, bolted along its top and bottom strips.
    K.blk(m, (-FW, -FH, 0), (FW, FH, FT), 'trimdark', ch=0.035, capname='trim', axis='z')
    for y in (-0.325, 0.325):
        for x in (-0.42, -0.21, 0.0, 0.21, 0.42):
            K.bolt(m, Vector((x, y, FT)), (0, 0, 1), 0.016, 0.012)
    # Housing: the outline extruded across x; its slanted face on 'panel', its sides on 'hull'.
    M = Matrix(((0, 1, 0, 0), (TILT, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
    pol = OUTLINE if TILT > 0 else list(reversed(OUTLINE))
    K.loft(m, [M @ Vector((y, -HX, z)) for y, z in pol], [M @ Vector((y, HX, z)) for y, z in pol], 'hulldark',
           capname='hull', special=[(W, 'panel'), ((0, 0, 1), 'panel')])
    # Trim rails along the slanted face's top and bottom edges.
    for p in (_A, _B):
        K.beam(m, Vector((-HX - 0.01, p.y, p.z)), Vector((HX + 0.01, p.y, p.z)), W, 0.022, 0.018, 'trim', ch=0.008)
    face(bs)
    for sx in (-1, 1):
        sides(m, sx)


def face(bs):
    m = bs.m
    # Bezel (raised pale frame) round the recessed dark screen.
    su0, su1, sv = -0.33, 0.07, 0.17
    fbox(m, su0, su1, -sv, sv, 0.0, 0.006, 'recess', front='screen')
    bw, bz = 0.035, 0.03
    fbox(m, su0 - bw, su1 + bw, sv, sv + bw, 0.0, bz, 'trimdark', front='trim', ch=0.008)
    fbox(m, su0 - bw, su1 + bw, -sv - bw, -sv, 0.0, bz, 'trimdark', front='trim', ch=0.008)
    fbox(m, su0 - bw, su0, -sv, sv, 0.0, bz, 'trimdark', front='trim', ch=0.008)
    fbox(m, su1, su1 + bw, -sv, sv, 0.0, bz, 'trimdark', front='trim', ch=0.008)
    for u in (su0 - bw / 2, su1 + bw / 2):
        for v in (-sv - bw / 2, sv + bw / 2):
            K.bolt(m, fp(u, v, bz), W, 0.011, 0.008)
    # The display: a header strip and seven fader columns (dim track, bright bar, brighter cap).
    fbox(bs['lens'], -0.31, 0.05, 0.135, 0.145, 0.006, 0.010, 'lens')
    v0, v1 = -0.145, 0.11
    for i, h in enumerate((0.55, 0.8, 0.4, 0.95, 0.65, 0.3, 0.7)):
        u = -0.28 + 0.05 * i
        fbox(bs['glowdim'], u - 0.008, u + 0.008, v0, v1, 0.006, 0.010, 'glowdim')
        top = v0 + (v1 - v0) * h
        fbox(bs['glow'], u - 0.014, u + 0.014, v0, top, 0.006, 0.013, 'glow')
        fbox(bs['lens'], u - 0.02, u + 0.02, top - 0.006, top + 0.01, 0.006, 0.017, 'lens')
    # The FIRE lamp in a hazard-striped guard collar, the code plate under it.
    fu, fv = 0.25, 0.08
    fbox(m, fu - 0.075, fu + 0.075, fv - 0.075, fv + 0.075, 0.0, 0.02, 'trimdark', front='stripe', ch=0.01)
    K.nprism(bs['red'], fp(fu, fv, 0.0), W, 0.048, 0.0, 0.045, 8, 'red')
    K.nprism(m, fp(fu, fv, 0.0), W, 0.058, 0.0, 0.03, 8, 'steel')
    fbox(m, fu - PL['w'] / 2, fu + PL['w'] / 2, -0.17 - PL['h'] / 2, -0.17 + PL['h'] / 2, 0.0, 0.008, 'hulldark',
         front='plateC')
    # Grab handles at both ends of the face.
    for u in (-0.405, 0.405):
        for v in (-0.15, 0.15):
            K.beam(m, fp(u, v, -0.005), fp(u, v, 0.065), U, 0.011, 0.011, 'steel')
            K.nprism(m, fp(u, v, 0.0), W, 0.022, -0.002, 0.008, 6, 'bolt')
        K.beam(m, fp(u, -0.161, 0.065), fp(u, 0.161, 0.065), U, 0.011, 0.011, 'steel')


def sides(m, sx):
    """A dark vent recess on each side, seven heat-sink fins standing out of it."""
    x0, x1 = HX, HX + 0.05
    L.obox(m, (sx * (HX + 0.002), 0, 0.20), (sx, 0, 0), (0, 0, 1), 0.27, 0.12, 0.002, 'recess', back=False)
    def ztop(y):                                # the housing's outline top at y (on the slant or its corners)
        ys = y * TILT
        if ys <= A[0]: return 0.40 + (A[1] - 0.40) * (ys + HY) / (A[0] + HY)
        if ys >= B[0]: return B[1] + (0.21 - B[1]) * (ys - B[0]) / (HY - B[0])
        return A[1] + (B[1] - A[1]) * (ys - A[0]) / (B[0] - A[0])
    for k in range(7):
        y = -0.24 + 0.08 * k
        z1 = ztop(y) - 0.04
        r0 = [Vector((sx * x0, y - 0.008, 0.07)), Vector((sx * x0, y + 0.008, 0.07)),
              Vector((sx * x0, y + 0.008, z1)), Vector((sx * x0, y - 0.008, z1))]
        r1 = [Vector((sx * x1, y - 0.008, 0.09)), Vector((sx * x1, y + 0.008, 0.09)),
              Vector((sx * x1, y + 0.008, z1 - 0.03)), Vector((sx * x1, y - 0.008, z1 - 0.03))]
        K.loft(m, r0, r1, 'trim', capname='trimdark')


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = Builders(); body(bs)
    bo = K.mesh(PART, bs.m, mat, model)
    so = K.mesh('screenGlow', bs.s, mat, mulib.empty('screen', model, (0, 0, 0)))
    fo = K.mesh('fireGlow', bs.f, mat, mulib.empty('fire', model, (0, 0, 0)))
    K.report(PART, [bo, so, fo])
    pts = [Vector((x, y, z)) for x in (-FW, FW) for y in (-FH, FH) for z in (0, FT)]
    pts += [Vector((x, ymap(y), z)) for x in (-HX - 0.05, HX + 0.05) for y, z in OUTLINE]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0.2)
        K.previews(o['preview'], mat, glow, (0.55, 0.85, 1.0), [
            ('computer-three-quarter.png', (2.2, 2.4 * TILT, 2.4), t, True),
            ('computer-front.png', (0.0, 1.2 * TILT, 3.0), t, True),
            ('computer-side.png', (3.2, 0.0, 0.5), t, False),
            ('computer-unlit.png', (-2.0, 2.0 * TILT, 2.2), t, False),
        ])


main()
