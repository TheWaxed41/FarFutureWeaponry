"""TB-C Capacitor Bank: the superlaser's energy store. A 3.75 m stack part, 2.5 m long, also surface-attachable, in the
superlaser style (dark gunmetal plating, pale trim, copper bus work, glowing green charge strips).

Two heavy 32-sided end plates (pale rim bands, bolt rings, a stencilled TB-C plate on each rim) clamp a frame of eight
armour posts (two with hazard-striped panels) tied by a mid-height ring. Between the posts, eight chunky 16-sided
capacitor cans stand round a dark core column (copper bus rings); copper bus bars run from the core to each can's
terminals. Each can carries a charge-indicator on its outer face: a black recessed channel with six glowing segments
(three above and three below the tie ring).

Run with tools/model.py SuperlaserCapacitor. Writes model.mu, SuperlaserCapacitor.png (+_NRM, _Emissive).

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y): centred on the origin, end faces at z = +-1.25 (the stack
nodes); the outer radius is 1.875 (the posts' faces at 1.86, the rims at 1.875) for node_attach on the side.
Transforms: "SuperlaserCapacitor" (the static body); glow group "charge" (an empty at the origin, identity) with the
charge strips' mesh "chargeGlow" under it. Collider: "collider" (a 24-sided convex cylinder, r 1.875, z +-1.25).
Texture (1024 x 1024): v 0-0.5 the superlaser swatches (slkit_power.NAMES); v 0.5-0.625, u 0-0.5 the TB-C plate.
Emissive: the glow swatches in green.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserGenerator'))
import slkit_power as S
from slkit_power import K, mulib, zlathe, ring, placed, rz
from mathutils import Vector

PART = 'SuperlaserCapacitor'
R, HALF = 1.875, 1.25
PLATE_IN = 1.0                                   # the end plates' inner faces (|z|)
NCAP, CAP_R, CAP_A = 8, 1.22, 0.40              # cans: count, ring radius, apothem
CORE = 0.5
STRIP_X = CAP_R + CAP_A                         # the can's outer flat
SEGS = [(-0.70, -0.51), (-0.48, -0.29), (-0.26, -0.08), (0.08, 0.26), (0.29, 0.48), (0.51, 0.70)]
TIE = 0.06
PL = dict(w=0.62, h=0.13)
EXTRA = {'plateC': (0.004, 0.504, 0.496, 0.621)}


def end_plate(b, s):
    """The end plate at the s (+-1) end."""
    prof = [(HALF, 0.0), (HALF, 1.80), (1.19, R), (1.06, R), (PLATE_IN, 1.80), (PLATE_IN, 0.0)]
    names = ['hull', 'trim', 'trim', 'hull', 'panel']
    if s > 0:
        prof = [(z, r) for z, r in reversed(prof)]
        names = list(reversed(names))
    else:
        prof = [(-z, r) for z, r in prof]
    zlathe(b, prof, 32, 'hull', names)
    S.bolt_ring(b, s * HALF, 1.55, 24, normal_up=s > 0, size=0.035, h=0.018)
    S.bolt_ring(b, s * HALF, 0.55, 8, normal_up=s > 0, size=0.035, h=0.018, phase=math.pi / 8)


def can(b):
    """A capacitor can on +X (local frame), a flat facing out."""
    c = (CAP_R, 0, 0)
    prof = [(-PLATE_IN - 0.01, 0.0), (-PLATE_IN - 0.01, CAP_A + 0.025), (-0.90, CAP_A + 0.025), (-0.90, CAP_A),
            (0.78, CAP_A), (0.86, CAP_A - 0.06), (0.90, CAP_A - 0.06), (0.90, 0.0)]
    zlathe(b, prof, 16, 'hull', ['trim', 'trim', 'trim', 'hull', 'trim', 'trim', 'panel'], c=c)
    ring(b, -0.07, 0.07, CAP_A - 0.01, CAP_A + 0.015, 16, 'trim', c=c)
    for z0, z1 in ((-0.88, -0.71), (0.71, 0.78)):        # copper bands near the ends (over the channel's ends)
        ring(b, z0, z1, CAP_A - 0.01, CAP_A + 0.025, 16, 'copper', top='copperdark', bottom='copperdark', c=c)
    # Terminals on top (copper posts up to the plate) and the charge channel on the outer flat.
    for y in (-0.15, 0.15):
        K.nprism(b, (CAP_R - 0.08, y, 0.90), (0, 0, 1), 0.07, -0.005, 0.06, 10, 'copper', 'copperdark')
        K.nprism(b, (CAP_R - 0.08, y, 0.955), (0, 0, 1), 0.045, 0.0, PLATE_IN - 0.955 + 0.01, 8, 'steel')
    K.blk(b, (STRIP_X - 0.02, -0.075, SEGS[0][0] - 0.04), (STRIP_X + 0.012, 0.075, SEGS[-1][1] + 0.04), 'trim', 0.012,
          special=[((1, 0, 0), 'recess')], axis='x')


def post(b):
    """An armour post on +X (local frame)."""
    K.blk(b, (1.56, -0.12, -PLATE_IN - 0.02), (1.86, 0.12, PLATE_IN + 0.02), 'panel', 0.03, 'hull', axis='z',
          special=[((1, 0, 0), 'panel')])
    for z in (-0.88, -0.2, 0.2, 0.88):
        K.bolt(b, (1.86, 0, z), (1, 0, 0), 0.025, 0.014)


def hazard(b):
    K.blk(b, (1.855, -0.085, 0.3), (1.866, 0.085, 0.8), 'hulldark', special=[((1, 0, 0), 'stripe')], axis='x')
    K.blk(b, (1.855, -0.085, -0.8), (1.866, 0.085, -0.3), 'hulldark', special=[((1, 0, 0), 'stripe')], axis='x')


def rim_plate(b, z):
    w, h = PL['w'], PL['h']
    K.blk(b, (R - 0.025, -w / 2, z - h / 2), (R + 0.006, w / 2, z + h / 2), 'hulldark', special=[((1, 0, 0), 'plateC')], axis='x')


def body(b):
    end_plate(b, -1); end_plate(b, 1)
    # The core column, its bus rings, and the bus bars out to the cans.
    zlathe(b, [(-PLATE_IN - 0.01, CORE), (PLATE_IN + 0.01, CORE)], 16, 'hulldark')
    for z in (-0.86, 0.86):
        ring(b, z - 0.07, z + 0.07, CORE - 0.01, CORE + 0.06, 16, 'copper', top='copperdark', bottom='copperdark')
    ring(b, -0.2, 0.2, CORE - 0.01, CORE + 0.03, 16, 'trim')
    for k in range(NCAP):
        t = 2 * math.pi * k / NCAP
        placed(b, can, rz(t))
        d = Vector((math.cos(t), math.sin(t), 0))
        for z in (0.86, -0.86):
            K.beam(b, d * (CORE + 0.04) + Vector((0, 0, z)), d * (CAP_R - CAP_A + 0.02) + Vector((0, 0, z)), (0, 0, 1), 0.05, 0.045, 'copper', 0.01)
        ta = t + math.pi / NCAP
        placed(b, post, rz(ta))
        if k in (1, 5): placed(b, hazard, rz(ta))
    # The tie ring round the posts.
    ring(b, -TIE, TIE, 1.60, 1.74, 32, 'hull', inner='hulldark', top='trim', bottom='trim')
    S.bolts_side(b, 0.0, 1.74, 16, size=0.022, h=0.012, phase=math.pi / 16)
    placed(b, lambda bb: rim_plate(bb, 1.125), rz(math.radians(-67.5)))
    placed(b, lambda bb: rim_plate(bb, -1.125), rz(math.radians(112.5)))


def charge_glow():
    g = mulib.Builder()
    for k in range(NCAP):
        def segs(bb):
            for z0, z1 in SEGS:
                K.blk(bb, (STRIP_X - 0.02, -0.045, z0), (STRIP_X + 0.019, 0.045, z1), 'glow', 0.006, axis='x')
        placed(g, segs, rz(2 * math.pi * k / NCAP))
    return g


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    S.setup(EXTRA)
    tex, nrm, glow = S.texture(PART, out, [('plateC', (PL['w'], PL['h']), [('TB-C', 0.05, 0.68), ('CAPACITOR BANK', 0.028, 0.27)])], seed=22)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    bo = K.mesh(PART, b, mat, model)
    gc = mulib.empty('charge', model, (0, 0, 0)); co = K.mesh('chargeGlow', charge_glow(), mat, gc)
    K.report(PART, [bo, co])
    pts = [Vector((R * math.cos(t), R * math.sin(t), z)) for t in [2 * math.pi * k / 24 for k in range(24)] for z in (-HALF, HALF)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0)
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('cap-three-quarter.png', (8, -9.5, 5), t, True),
            ('cap-side.png', (0.5, -13, 0.6), t, False),
            ('cap-close.png', (4.0, -3.2, 1.2), (1.4, -0.6, 0.2), True),
            ('cap-top.png', (2, -3, 11), t, False),
        ])


main()
