"""TB-F Focusing Coil: the superlaser's primary focusing coil, a 3.75 m stack ring 1.25 m long round a 2.4 m open bore
(the beam runs along the stack axis through it). Two pale grey end flanges (a glowing green groove ring in each end
face, a ring of bolts on their backs) clamp a dark core drum carrying twelve armoured housing segments (charcoal, each
with four pale cooling fins round it) alternating with twelve packs of thick copper windings: each pack two banks of
four copper turns, a glowing green slot between the banks, two dark straps across it. The -Y housing segment carries
the stencilled "TB-F FOCUSING COIL" plate (reading along the axis) instead of fins. The bore is lined with dark
panels, with a broad glowing band round its middle and a narrow glow ring either side.

Run with tools/model.py SuperlaserFocusCoil. Writes model.mu, SuperlaserFocusCoil.png (+_NRM, _Emissive). Uses
models/SuperlaserShaft/slkit.py (the shared kit for the beam-path superlaser parts).

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y), the beam runs along +Z. The part is centred on the origin,
its end faces at z = +-0.625 (the stack nodes), the bore 2.4 m across (r = 1.2), open end to end.
Transforms: "model" (root) > "SuperlaserFocusCoil" (the static mesh), "coil" (the glow group: an empty at the
origin) > "coilGlow" (the bore's glow band and rings, the slots between the windings, the end-face grooves).
Colliders: eight convex sector hulls round the bore ("collider"...), so the bore stays open.
Texture (1024 x 1024, slkit's atlas): v 0-0.5 swatches; v 0.5-0.75 the code plate.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserShaft'))
import slkit as S
from slkit import K, mulib, D, P, radial, tangent
from mathutils import Vector

PART = 'SuperlaserFocusCoil'
N = 72
HALF = 0.625
FL = 0.52                      # the flanges' backs (z)
ZS = 0.53                      # the windings and housings run into the flanges to here


def profile():
    pr = [(-HALF, 1.875, 'trim', 3), (-FL, 1.875, 'trimdark', 3), (-FL, 1.60, 'recess', 3),
          (FL, 1.60, 'trimdark', 3), (FL, 1.875, 'trim', 3),
          (HALF, 1.875, 'trim', 3), (HALF, 1.52, 'recess'), (HALF - 0.025, 1.52, 'glow'), (HALF - 0.025, 1.46, 'recess'),
          (HALF, 1.46, 'hull', 3), (HALF, 1.2, 'liner', 2)]
    for z0, z1 in ((0.35, 0.29), (0.1, -0.1), (-0.29, -0.35)):        # down the bore: ring, band, ring
        pr += [(z0, 1.2, 'recess'), (z0, 1.235, 'glow'), (z1, 1.235, 'recess'), (z1, 1.2, 'liner', 2)]
    pr += [(-HALF, 1.2, 'hull', 3), (-HALF, 1.46, 'recess'), (-HALF + 0.025, 1.46, 'glow'), (-HALF + 0.025, 1.52, 'recess'),
           (-HALF, 1.52, 'trim', 3), (-HALF, 1.875, 'trim')]
    return pr


def windings(bs):
    for k in range(12):
        c = 30 * k
        # the housing segment (fins, or the plate on the -Y one)
        S.sector(bs, 1.58, 1.80, -ZS, ZS, D(c - 6), D(c + 6), out='hull', side='hulldark', skip=('in', 'top', 'bot'))
        if c == 270:
            a = D(c); w = radial(a)
            S.obox(bs.m, w * 1.80, w, -tangent(a), 0.44, 0.12, 0.02, 'trimdark', 'stencil', ch=0.015)
            for x in (-0.41, 0.41):
                for y in (-0.09, 0.09):
                    K.bolt(bs.m, w * 1.82 + Vector((0, 0, x)) - tangent(a) * y, w, 0.011, 0.009)
        else:
            for zc in (-0.36, -0.12, 0.12, 0.36):
                S.sector(bs, 1.79, 1.875, zc - 0.025, zc + 0.025, D(c - 6), D(c + 6), out='trim', top='trimdark',
                         bot='trimdark', side='trimdark', skip=('in',))
        # the winding pack: two banks of four turns, a glowing slot between them, two straps across
        for a0 in (c + 6.25, c + 15.75):
            for i in range(4):
                t0 = a0 + i * (1.6 + 1.6 / 3)
                S.sector(bs, 1.58, 1.78, -ZS, ZS, D(t0), D(t0 + 1.6), out='copper', side='copperdark',
                         skip=('in', 'top', 'bot'))
        S.sector(bs, 1.58, 1.70, -ZS, ZS, D(c + 14.25), D(c + 15.75), out='glow', skip=('in', 'top', 'bot', 's0', 's1'))
        for zc in (-0.26, 0.26):
            S.sector(bs, 1.77, 1.80, zc - 0.035, zc + 0.035, D(c + 6.1), D(c + 23.9), out='hulldark', top='hulldark',
                     bot='hulldark', side='hulldark', skip=('in',))


def body(bs):
    S.zlathe(bs, profile(), N)
    windings(bs)
    for z, nz in ((-FL, 1), (FL, -1)):          # bolts on the flanges' backs
        S.bolt_ring(bs.m, 1.8375, z, (0, 0, nz), 36, 0.022, 0.018, off=D(5))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.88, 0.24), [('TB-F', 0.09, 0.66), ('FOCUSING COIL', 0.045, 0.25)], seed=42)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders(); body(bs)
    hull = K.mesh(PART, bs.m, mat, model)
    grp = mulib.empty('coil', model, (0, 0, 0))
    gl = K.mesh('coilGlow', bs.g, mat, grp)
    K.report(PART, [hull, gl])
    S.ring_colliders(model, S.R_BORE, S.R_OUT, -HALF, HALF)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('focus-three-quarter.png', (8, -10, 5), (0, 0, 0), False),
            ('focus-glow.png', (-7, -10, -4), (0, 0, 0), True),
            ('focus-end.png', (0.02, -0.4, 14), (0, 0, 0), True),
            ('focus-plate.png', (0.8, -5.5, 0.6), (0, -1.8, 0), False),
            ('focus-bore.png', (0.4, -1.3, 4.5), (0, 0, -0.3), True),
        ])


main()
