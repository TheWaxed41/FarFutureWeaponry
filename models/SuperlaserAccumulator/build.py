"""TB-B Beam Accumulator: a 3.75 m stack part that stores a beam. Two heavy collars (the beam goes in at the bottom's bore and
comes out of the top's) hold a big glass drum between eight armoured pillars, ringed by three copper containment coils.
The beam swirls round inside the glass (drawn by ModuleFFWAccumulator).

Run with tools/model.py SuperlaserAccumulator. Writes model.mu, SuperlaserAccumulator.png (+_NRM, _Emissive), and the glass's.
Axes (Blender): the stack axis is Z (KSP/Unity Y), the beam goes up it; z = -2.5 to 2.5 (the stack nodes), 1.875 m out to
the sides (the pillars and coils stay inside that). The glass: 1.38 m round, z = -1.78 to 1.78.
Transforms: "SuperlaserAccumulator" (static), "accumulatorGlass", glow groups "charge" (the pillars' and coils' strips: how
full it is) and "coil" (the bores' rings: the beam going in or out). Collider: one convex drum.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserShaft'))
import numpy as np
import slkit as S
from slkit import K, mulib, D, P, radial, tangent
from mathutils import Vector

PART = 'SuperlaserAccumulator'
H, COL, RO, RB, RG = 2.5, 1.66, 1.875, 1.2, 1.38      # half height, collars' inner faces, outside, bore, glass
Z = Vector((0, 0, 1))


def closed(z0, z1, r0, r1, out, inn=None, top=None, bot=None):
    return [(z0, r0, bot or out), (z0, r1, out), (z1, r1, top or out), (z1, r0, inn or out), (z0, r0)]


def body(bs):
    low = [(-H, 1.79, 'trim'), (-2.42, RO, 'hull', 3), (-2.02, RO, 'trimdark'), (-2.02, 1.80, 'hulldark', 3), (-1.92, 1.80, 'trimdark'), (-1.92, RO, 'panel', 3),
           (-COL - 0.06, RO, 'trim'), (-COL, 1.80, 'hulldark', 3), (-COL, 1.44, 'recess'), (-1.80, 1.44, 'hulldark'), (-1.80, RB, 'liner'),
           (-H, RB, 'trim'), (-H, 1.79)]
    S.zlathe(bs, low, 48)
    S.zlathe(bs, S.mirror_profile(low), 48)
    for s in (-1, 1):
        S.bolt_ring(bs.m, 1.5, s * H, Z * s, 24, 0.04, 0.02)
        for k in range(24):
            K.bolt(bs.m, P(RO - 0.004, D(7.5 + 15 * k), s * 2.22), radial(D(7.5 + 15 * k)), 0.032, 0.018)
    # the containment coils round the glass
    for z in (-1.02, 0.0, 1.02):
        S.zlathe(bs, closed(z - 0.17, z + 0.17, 1.46, 1.66, 'copperdark'), 48)
        for i in range(4):
            c = z - 0.12 + 0.08 * i
            S.zlathe(bs, closed(c - 0.03, c + 0.03, 1.64, 1.70, 'copper'), 48)
    # eight pillars, over them
    for k in range(8):
        a = D(22.5 + 45 * k)
        S.obox(bs.m, P(1.66, a, 0), radial(a), Z, 0.15, COL + 0.02, 0.13, 'hull', ch=0.05)
        for s in (-1, 1):
            S.obox(bs.m, P(1.70, a, s * 1.40), radial(a), Z, 0.21, 0.24, 0.15, 'trimdark', ch=0.06)
            for x in (-0.13, 0.13):
                for z in (1.26, 1.54):
                    K.bolt(bs.m, P(1.85, a, s * z) + tangent(a) * x, radial(a), 0.028, 0.016)
        for z in (-1.02, 0.0, 1.02):                    # the clamps holding the coils
            S.obox(bs.m, P(1.70, a, z), radial(a), Z, 0.19, 0.21, 0.12, 'trim', ch=0.04)
    # feed lines from collar to collar beside every other pillar
    for k in range(4):
        for s in (-1, 1):
            a = D(45 + 90 * k + s * 7)
            K.beam(bs.m, P(1.76, a, -COL - 0.02), P(1.76, a, COL + 0.02), radial(a), 0.035, 0.035, 'hulldark', 0.012)
    # which way the beam goes: chevrons on the collars, and the code plate
    for k in range(8):
        for z in (-1.79, 1.79):
            if k != 6 or z > 0: S.chevron(bs.m, P(RO - 0.004, D(45 * k), z), radial(D(45 * k)), Z, 0.10, 0.045, 0.045, 0.014, 'trim')
    S.obox(bs.m, P(RO + 0.004, D(270), -2.2), radial(D(270)), Z, 0.42, 0.155, 0.02, 'trimdark', 'stencil', ch=0.012)


def strips(bs):
    for k in range(8):
        a = D(22.5 + 45 * k)
        for z0, z1 in ((-1.14, -0.24), (0.24, 1.14)):
            zc = (z0 + z1) / 2
            S.obox(bs.g, P(1.79, a, zc), radial(a), Z, 0.04, 0.20, 0.012, 'glow', back=False)
    for z in (-1.02, 1.02, 0.0):
        for d in (-0.155, 0.155):
            S.zlathe(bs, closed(z + d - 0.014, z + d + 0.014, 1.655, 1.675, 'glow'), 48)


def bores(bs):
    for s in (-1, 1):
        for z in (2.32, 2.02):
            z0, z1 = sorted((s * z, s * (z - 0.07)))
            S.zlathe(bs, closed(z0, z1, RB - 0.03, RB + 0.005, 'glow'), 48)
        z0, z1 = sorted((s * 1.795, s * 1.75))
        S.zlathe(bs, closed(z0, z1, 1.24, 1.32, 'glow'), 48)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.84, 0.31), [('TB-B', 0.11, 0.66), ('BEAM ACCUMULATOR', 0.042, 0.25)], seed=61)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders(); body(bs)
    hull = K.mesh(PART, bs.m, mat, model)
    st = S.Builders(); strips(st); so = K.mesh('chargeGlow', st.g, mat, mulib.empty('charge', model, (0, 0, 0)))
    bo = S.Builders(); bores(bo); bg = K.mesh('coilGlow', bo.g, mat, mulib.empty('coil', model, (0, 0, 0)))
    n = 32
    gtex = mulib.save_png(PART + 'Glass', np.ones((n, n, 3), np.float32), out, alpha=np.ones((n, n), np.float32))
    gmat = mulib.glass_material(PART + 'Glass', gtex, (0.62, 0.70, 0.80), 0.22, spec=0.6)
    gs = S.Builders()
    S.zlathe(gs, [(-1.78, RG, 'panel'), (1.78, RG)], 48)
    go = K.mesh('accumulatorGlass', gs.m, gmat, model)
    for p in go.data.polygons: p.use_smooth = True
    K.report(PART, [hull, so, bg, go])
    mulib.hull_collider(model, [P(RO, D(22.5 * k), z) for k in range(16) for z in (-H, H)])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']; S.glow_preview(mat, glow, 1.5)
        mulib.render_previews(o['preview'], [('a.png', (9.5, -11, 5), None, (0, 0, 0)), ('b.png', (1.5, -14.5, 0.3), None, (0, 0, 0)), ('c.png', (3, -5, 12), None, (0, 0, 0.6))], size=520, samples=16)


if __name__ == '__main__':
    main()
