"""RG-90S Gauss Slug Magazine (Bobrigh Weaponry Inc.): the radial ammunition store of ferro-tungsten slugs for the RG-90
Gauss Cannon and RG-90T Gauss Turret, in the Gauss guns' style (gunmetal, navy, copper, ceramic, blue glow).

A chamfered gunmetal magazine on a bolted base plate. Its +X side is a navy side panel framing a long window onto the
rack: nine slugs (three rows of three, lying along the hull, copper driving bands, pointed noses towards the front) held
by two navy rack clips. Two navy clamp bands with bolt heads wrap the box; on -X a big navy BOBRIGH / RG-90S plate. On
top a dark housing with a row of four status lights and a striped strip; at the front (+Y) a feed chute with copper
contact rails in a ceramic collar; at the back a ceramic power socket and a cable down into a junction box.

Run with tools/model.py GaussSlugBox. Writes model.mu, GaussSlugBox.png (+_NRM, _Emissive).

Axes (Blender): +Y along the hull, +Z out of it; it attaches by the base plate's bottom at the origin (its middle).
Transforms (children of the model root, identity):
- "chamberGlow" (empty) with "statusLights": the four status lights on top (blue glow, optional).
Emissive colour: Gauss blue (80, 160, 255), as the guns.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'TachyonCell'))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
from mathutils import Vector

import mulib
import ammokit as K
from ammokit import blk, nprism, bolt, loft

PART = 'GaussSlugBox'
BX0, BX1, BY, BZ0, BZ1, BCH = -0.15, 0.13, 0.28, 0.026, 0.29, 0.025   # the box (its +X face is under the side panel)
PX = 0.152                                       # the side panel's outer face
WY, WZ0, WZ1 = 0.20, 0.09, 0.24                  # the window: half length, bottom, top
SLUG_R, SLUG_L = 0.017, 0.11
COLS, ROWS = (-0.133, 0.0, 0.133), (0.115, 0.165, 0.215)
CLAMPS = (-0.24, 0.24)
PL = dict(y=0.17, z0=0.08, z1=0.22)              # the -X plate
BLUE = (80 / 255, 160 / 255, 1.0)

NAMES = ['gun', 'gunlight', 'gundark', 'navy', 'navydark', 'steel', 'copper', 'recess', 'glow', 'insulator', 'bolt',
         'base', 'cable', 'stripe', 'slug']
EXTRA = {'plate': (0.004, 0.504, 0.996, 0.746)}


def texture(out):
    spec = {'gun': ((0.36, 0.37, 0.40), 1.35, 0.45), 'gunlight': ((0.47, 0.48, 0.51), 1.28, 0.45),
            'gundark': ((0.25, 0.26, 0.28), 1.5, 0.4), 'navy': ((0.17, 0.26, 0.50), 1.35, 0.55),
            'navydark': ((0.12, 0.18, 0.36), 1.45, 0.5), 'steel': ((0.62, 0.64, 0.67), 1.15, 0.7),
            'copper': ((0.74, 0.44, 0.26), 1.18, 0.8), 'recess': ((0.05, 0.052, 0.058), 1.0, 0.15),
            'glow': ((0.62, 0.82, 1.0), 1.0, 0.9), 'insulator': ((0.80, 0.78, 0.72), 0.86, 0.65),
            'bolt': ((0.52, 0.53, 0.56), 1.2, 0.6), 'base': ((0.29, 0.30, 0.32), 1.4, 0.4),
            'cable': ((0.09, 0.09, 0.10), 1.6, 0.3), 'stripe': ((0.86, 0.68, 0.12), 0.9, 0.5),
            'slug': ((0.30, 0.31, 0.35), 1.35, 0.85)}
    plates = [dict(reg=EXTRA['plate'], size=(2 * PL['y'], PL['z1'] - PL['z0']), bg=(0.17, 0.26, 0.50),
                   border=(0.3, 0.31, 0.34), border_w=0.008,
                   lines=[('BOBRIGH', 0.046, 0.6, (0.86, 0.89, 0.95)), ('RG-90S SLUGS', 0.018, 0.2, (0.86, 0.89, 0.95))],
                   bar=(0.36, 0.004, (0.62, 0.82, 1.0)))]
    return K.texture(PART, out, spec, {'glow': (0.9, 0.95, 1.0)}, plates, seed=17)


def slug(b, y, z):
    x = BX1 + SLUG_R + 0.002
    y0 = y - SLUG_L / 2
    nprism(b, (x, y0, z), (0, 1, 0), SLUG_R, 0, 0.075, 8, 'slug', 'gundark', rot=math.pi / 8)
    nprism(b, (x, y0, z), (0, 1, 0), SLUG_R + 0.0015, 0.075, 0.087, 8, 'copper', rot=math.pi / 8)
    k = [(math.cos(math.pi / 8 + j * math.pi / 4), math.sin(math.pi / 8 + j * math.pi / 4)) for j in range(8)]
    r0 = [Vector((x + SLUG_R * c, y0 + 0.087, z + SLUG_R * s)) for c, s in k]
    r1 = [Vector((x + 0.006 * c, y0 + SLUG_L, z + 0.006 * s)) for c, s in k]
    loft(b, r0, r1, 'slug')


def body(b):
    blk(b, (BX0, -BY, BZ0), (BX1, BY, BZ1), 'gun', BCH, 'gunlight', special=[((1, 0, 0), 'recess')])
    # The +X side panel round the window, its frame lip, two rack clips, and the slugs.
    zt = BZ1 - BCH
    blk(b, (BX1, -BY, zt - 0.025), (PX, BY, zt), 'navy', axis='x')
    blk(b, (BX1, -BY, BZ0 + 0.004), (PX, BY, WZ0), 'navy', axis='x')
    for s in (-1, 1):
        y0, y1 = sorted((s * WY, s * BY))
        blk(b, (BX1, y0, WZ0), (PX, y1, zt - 0.025), 'navy', axis='x')
    lip = 0.008
    for z0, z1 in ((WZ0 - 0.012, WZ0), (WZ1, WZ1 + 0.012)):
        blk(b, (PX, -WY - 0.012, z0), (PX + lip, WY + 0.012, z1), 'gunlight', axis='x')
    for s in (-1, 1):
        y0, y1 = sorted((s * WY, s * (WY + 0.012)))
        blk(b, (PX, y0, WZ0), (PX + lip, y1, WZ1), 'gunlight', axis='x')
    for y in (-0.0665, 0.0665):
        blk(b, (BX1 - 0.002, y - 0.011, WZ0), (BX1 + 0.03, y + 0.011, WZ1), 'navydark', 0.004, axis='z')
    for y in COLS:
        for z in ROWS:
            slug(b, y, z)
    # Clamp bands (navy, over the top and both sides), with bolt heads.
    for yc in CLAMPS:
        blk(b, (BX0 - 0.012, yc - 0.02, BZ0), (PX + 0.01, yc + 0.02, BZ1 + 0.012), 'navy', 0.03, 'navydark')
        for z in (0.07, 0.2):
            bolt(b, (PX + 0.01, yc, z), (1, 0, 0), 0.009, 0.007)
            bolt(b, (BX0 - 0.012, yc, z), (-1, 0, 0), 0.009, 0.007)
    # -X plate.
    blk(b, (BX0 - 0.008, -PL['y'], PL['z0']), (BX0 + 0.002, PL['y'], PL['z1']), 'gundark', special=[((-1, 0, 0), 'plate')])
    for y in (-PL['y'] + 0.015, PL['y'] - 0.015):
        for z in (PL['z0'] + 0.015, PL['z1'] - 0.015):
            bolt(b, (BX0 - 0.008, y, z), (-1, 0, 0), 0.007, 0.005)
    # Top: status-light housing and a striped strip.
    blk(b, (-0.05, 0.03, BZ1 - 0.004), (0.05, 0.19, BZ1 + 0.022), 'gundark', 0.01, 'recess')
    blk(b, (-0.08, -0.19, BZ1 - 0.004), (0.08, -0.06, BZ1 + 0.006), 'stripe')
    # Front feed chute: a block, a ceramic collar, two copper contact rails.
    blk(b, (-0.07, BY - 0.004, 0.095), (0.07, BY + 0.035, 0.215), 'gunlight', 0.015, 'gundark')
    blk(b, (-0.05, BY + 0.03, 0.115), (0.05, BY + 0.05, 0.195), 'insulator', 0.01, 'recess')
    for x in (-0.03, 0.03):
        blk(b, (x - 0.006, BY + 0.03, 0.12), (x + 0.006, BY + 0.053, 0.19), 'copper')
    # Rear power socket, a cable down into a junction box.
    nprism(b, (0, -BY, 0.2), (0, -1, 0), 0.03, -0.002, 0.025, 8, 'insulator', 'gundark')
    blk(b, (-0.055, -BY - 0.075, 0.028), (0.055, -BY - 0.02, 0.09), 'gunlight', 0.012, special=[((0, -1, 0), 'navy')])
    pts = mulib.bezier(Vector((0, -BY - 0.02, 0.2)), Vector((0, -BY - 0.06, 0.2)), Vector((0, -BY - 0.05, 0.13)),
                       Vector((0, -BY - 0.047, 0.088)), 8)
    mulib.tube(b, pts, 0.014, K.centre('cable'), 8)
    # Base plate.
    blk(b, (-0.18, -0.37, -0.005), (0.18, 0.32, 0.03), 'base', 0.02, 'gun')
    for x in (-0.165, 0.165):
        for y in (-0.34, -0.1, 0.1, 0.3):
            bolt(b, (x, y, 0.03), (0, 0, 1))


def lights():
    g = mulib.Builder()
    for i in range(4):
        y = 0.05 + 0.04 * i
        blk(g, (-0.025, y - 0.012, BZ1 + 0.018), (0.025, y + 0.012, BZ1 + 0.03), 'glow', 0.004)
    return g


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    K.setup(NAMES, EXTRA)
    tex, nrm, glow = texture(out)
    mat = K.material(PART, tex, nrm, glow, BLUE)
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    bo = K.mesh(PART, b, mat, model)
    cg = mulib.empty('chamberGlow', model, (0, 0, 0))
    go = K.mesh('statusLights', lights(), mat, cg)
    K.report(PART, [bo, go])
    pts = [Vector((x, y, z)) for x in (-0.18, 0.18) for y in (-0.37, 0.32) for z in (-0.005, 0.03)]
    pts += [Vector((x, y, z)) for x in (BX0 - 0.014, PX + 0.012) for y in (-BY, BY) for z in (0.03, BZ1 + 0.012)]
    pts += [Vector((x, BY + 0.053, z)) for x in (-0.07, 0.07) for z in (0.095, 0.215)]
    pts += [Vector((x, -BY - 0.03, z)) for x in (-0.03, 0.03) for z in (0.17, 0.23)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0.0, 0.16)
        K.previews(o['preview'], mat, glow, BLUE, [
            ('mag-three-quarter.png', (1.5, -1.4, 1.0), t, True),
            ('mag-left-front.png', (-1.3, 1.5, 0.9), t, True),
            ('mag-window.png', (0.9, -0.25, 0.3), (0.13, 0, 0.165), True),
        ])


main()
