"""TB-G Guide Coil: the superlaser's beam guide coil, a thin 3.75 m ring 0.75 m long round a 2.4 m open bore, which
steers the beam (along its axis) through the ship. It stacks, or surface-attaches by a mounting pad on its rim.

A charcoal ring with a pale grey outer rim (r = 1.68, chamfered edges) and four pale alignment vanes standing out of it at 45,
135, 225 and 315 deg. Each end face has a channel round it packed with 36 radial copper winding bars, the channel's
floor glowing green between them. The bore is lined with dark panels and a glowing band round its middle. On the rim,
eight dark double chevrons point along +Z (the beam's direction, toward the +Z end face), a stencilled
"TB-G GUIDE COIL" plate at +X, and on -Y a flat mounting pad whose face is the surface-attach face.

Run with tools/model.py SuperlaserGuideCoil. Writes model.mu, SuperlaserGuideCoil.png (+_NRM, _Emissive). Uses
models/SuperlaserShaft/slkit.py (the shared kit for the beam-path superlaser parts).

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y), the beam runs along +Z. The part is centred on the origin,
its end faces at z = +-0.375 (the stack nodes), the bore 2.4 m across (r = 1.2), open end to end. The rim is at
r = 1.68, the vanes reach r = 1.875; the mounting pad (0.5 x 0.5 m) has its flat face at Blender y = -1.875, facing
-Y (KSP: the face's centre is at (0, 0, -1.875), its outward normal (0, 0, -1); node_attach goes there).
Transforms: "model" (root) > "SuperlaserGuideCoil" (the static mesh), "coil" (the glow group: an empty at the
origin) > "coilGlow" (the channel floors and the bore band). Colliders: eight convex sector hulls round the bore and a
box round the pad ("collider"...), so the bore stays open.
Texture (1024 x 1024, slkit's atlas): v 0-0.5 swatches; v 0.5-0.75 the code plate.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserShaft'))
import slkit as S
from slkit import K, mulib, D, P, radial, tangent
from mathutils import Vector

PART = 'SuperlaserGuideCoil'
N = 72
HALF = 0.375
RIM = 1.68
PAD = 1.875


def profile():
    return [(-HALF, 1.64, 'trimdark', 3), (-0.30, RIM, 'trim', 3), (0.30, RIM, 'trimdark', 3),
            (HALF, 1.64, 'hull', 3), (HALF, 1.59, 'recess'), (0.33, 1.59, 'glow'), (0.33, 1.31, 'recess'),
            (HALF, 1.31, 'hull', 3), (HALF, 1.2, 'liner', 2),
            (0.12, 1.2, 'recess'), (0.12, 1.235, 'glow'), (-0.12, 1.235, 'recess'), (-0.12, 1.2, 'liner', 2),
            (-HALF, 1.2, 'hull', 3), (-HALF, 1.31, 'recess'), (-0.33, 1.31, 'glow'), (-0.33, 1.59, 'recess'),
            (-HALF, 1.59, 'hull', 3), (-HALF, 1.64)]


def windings(bs):
    for i in range(36):
        a0 = D(10 * i + 2); a1 = D(10 * i + 8)
        S.sector(bs, 1.305, 1.595, 0.325, 0.362, a0, a1, top='copper', side='copperdark', skip=('in', 'out', 'bot'))
        S.sector(bs, 1.305, 1.595, -0.362, -0.325, a0, a1, bot='copper', side='copperdark', skip=('in', 'out', 'top'))


def vanes(b):
    pol = [(1.65, -0.30), (1.79, -0.30), (1.875, -0.19), (1.875, 0.19), (1.79, 0.30), (1.65, 0.30)]
    for k in range(4):
        a = D(45 + 90 * k); t = tangent(a)
        K.loft(b, [P(r, a, z) - t * 0.05 for r, z in pol], [P(r, a, z) + t * 0.05 for r, z in pol], 'trim', True,
               'trimdark')
        for z in (-0.15, 0.15):                              # a bolt each side of the vane's root
            for s in (-1, 1):
                K.bolt(b, P(RIM - 0.003, a, z) + t * (s * 0.09), radial(a), 0.018, 0.014)


def rim_details(b):
    for k in range(8):                                       # double chevrons pointing +Z
        a = D(22.5 + 45 * k); w = radial(a)
        for zc in (-0.1, 0.09):
            S.chevron(b, P(RIM, a, zc), w, (0, 0, 1), 0.11, 0.055, 0.045, 0.012, 'hull')
    w = radial(0.0)                                          # the code plate at +X
    S.obox(b, w * 1.6725, w, (0, 0, 1), 0.27, 0.1, 0.0225, 'trimdark', 'stencil', ch=0.015)
    w = radial(D(270))                                       # the mounting pad at -Y, flanked by two brackets
    S.obox(b, w * (PAD - 0.1175), w, (0, 0, 1), 0.25, 0.25, 0.1175, 'trimdark', 'hull', ch=0.03)
    for s in (-1, 1):
        S.obox(b, w * 1.705 + Vector((s * 0.3, 0, 0)), w, (0, 0, 1), 0.05, 0.22, 0.075, 'hulldark', 'trimdark', ch=0.01)
        for z in (-0.14, 0.14):
            K.bolt(b, w * 1.78 + Vector((s * 0.3, 0, z)), w, 0.016, 0.012)


def body(bs):
    S.zlathe(bs, profile(), N)
    windings(bs)
    vanes(bs.m)
    rim_details(bs.m)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.54, 0.2), [('TB-G', 0.08, 0.66), ('GUIDE COIL', 0.04, 0.25)], seed=44)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders(); body(bs)
    hull = K.mesh(PART, bs.m, mat, model)
    gl = K.mesh('coilGlow', bs.g, mat, mulib.empty('coil', model, (0, 0, 0)))
    K.report(PART, [hull, gl])
    S.ring_colliders(model, S.R_BORE, RIM + 0.03, -HALF, HALF)
    mulib.box_collider(model, (-0.35, -PAD, -0.25), (0.35, -1.62, 0.25))
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('guide-three-quarter.png', (8, -9, 5), (0, 0, 0), False),
            ('guide-glow.png', (-7, -9, 4), (0, 0, 0), True),
            ('guide-end.png', (0.02, -0.4, 13), (0, 0, 0), True),
            ('guide-pad.png', (1.5, -7.5, 1.2), (0, -1.5, 0), False),
            ('guide-plate.png', (6.5, 0.8, 0.8), (1.6, 0, 0), False),
        ])


main()
