"""TC-12 Tachyon Stasis Cell (Bobrigh Weaponry Inc.): the TPR-10 Tachyon Pulse Rifle's radial ammunition store.

A chronostatic containment cell in the rifle's "chronometer" style (dark gunmetal, brass, tachyon green): an octagonal
cell lying along the hull. Its middle is a window section: eight brass-capped corner posts and a brass mid band over a
recessed glowing green core (the held tachyons), two rows of eight panes. Either side a solid section with small
stencilled plates (TC-12 / STASIS CELL and KEEP POWERED on +X, BOBRIGH and TC-12 on -X), then a brass-dark collar with
a glowing groove round it (the stasis coils) and bolt heads. At the front a stepped cap carries a chronometer dial
(luminous marks and a charge arc, brass bezel and hands); at the back a stepped hub with a power conduit down into a
junction box. Two saddles and two keel blocks carry it on a bolted base plate.

Run with tools/model.py TachyonCell. Writes model.mu, TachyonCell.png (+_NRM, _Emissive).

Axes (Blender): +Y along the hull, +Z out of it; it attaches by the base plate's bottom at the origin (its middle).
Transforms (children of the model root, identity):
- "chamberGlow" (empty) with "cellGlow": the glowing core behind the panes and the dial's marks and arc (lights while it
  holds tachyons).
- "coils" (empty) with "coilGlow": the collars' grooves.
Emissive colour: tachyon green (80, 255, 120), as the rifle.
"""
import math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
from mathutils import Vector

import mulib
import ammokit as K
from ammokit import F, blk, nprism, bolt, lathe, poly

ANTI = bool(os.environ.get('FFW_ANTI'))             # the TC-13 Anti-Tachyon Stasis Cell (models/AntiTachyonCell)
PART = 'AntiTachyonCell' if ANTI else 'TachyonCell'
AX = 0.21                                        # the cell's axis height
R = 0.12                                         # its apothem (octagon, flats top, bottom and sides)
WIN = 0.13                                       # the window section: y -WIN..WIN
GLOW_R = 0.095                                   # the glowing core's apothem
COL = ((-0.31, -0.26), (0.26, 0.31))             # the collars
RO, LIP, GD = 0.145, 0.015, 0.01                 # collar apothem, lip width, groove depth
PLATE_Y = ((-0.25, -0.145), (0.145, 0.25))       # the side plates' y ranges
PLATE_H = 0.04                                   # half height
GREEN = (1.0, 70 / 255, 220 / 255) if ANTI else (80 / 255, 1.0, 120 / 255)
T8 = math.tan(math.pi / 8)

NAMES = ['gun', 'gunlight', 'gundark', 'brass', 'brassdark', 'recess', 'crystal', 'band', 'bolt', 'base', 'cable', 'face']
EXTRA = {'plateA': (0.004, 0.504, 0.246, 0.698), 'plateB': (0.254, 0.504, 0.496, 0.698),
         'plateC': (0.504, 0.504, 0.746, 0.698), 'plateD': (0.004, 0.754, 0.246, 0.948),
         'dial': (0.754, 0.504, 0.996, 0.746)}


def texture(out):
    spec = {'gun': ((0.2, 0.21, 0.23), 1.45, 0.45), 'gunlight': ((0.3, 0.31, 0.33), 1.35, 0.45),
            'gundark': ((0.12, 0.125, 0.135), 1.6, 0.4), 'brass': ((0.74, 0.57, 0.27), 1.2, 0.8),
            'brassdark': ((0.5, 0.38, 0.17), 1.3, 0.6), 'recess': ((0.045, 0.047, 0.05), 1.0, 0.15),
            'crystal': ((0.4, 1.0, 0.55), 1.0, 0.95), 'band': ((0.3, 0.85, 0.45), 1.0, 0.85),
            'bolt': ((0.42, 0.43, 0.45), 1.2, 0.6), 'base': ((0.24, 0.25, 0.27), 1.4, 0.4),
            'cable': ((0.07, 0.07, 0.075), 1.5, 0.3), 'face': ((0.05, 0.06, 0.055), 1.0, 0.3)}
    glows = {'crystal': (0.85, 1.0, 0.88), 'band': (0.85, 1.0, 0.88)}
    lume, word = (0.85, 1.0, 0.88), (0.55, 0.95, 0.6)
    if ANTI:
        spec['crystal'] = ((1.0, 0.35, 0.85), 1.0, 0.95); spec['band'] = ((0.85, 0.25, 0.7), 1.0, 0.85)
        spec['brass'] = ((0.62, 0.64, 0.68), 1.2, 0.85); spec['brassdark'] = ((0.36, 0.37, 0.4), 1.3, 0.65)      # (steel, not brass)
        lume, word = (1.0, 0.88, 0.97), (1.0, 0.55, 0.9)
        glows = {'crystal': lume, 'band': lume}
    name = 'TC-13' if ANTI else 'TC-12'
    bg, border, ink = (0.11, 0.115, 0.125), (0.62, 0.48, 0.22), (0.86, 0.78, 0.55)
    if ANTI: border, ink = (0.55, 0.57, 0.6), (0.85, 0.86, 0.88)
    size = (PLATE_Y[0][1] - PLATE_Y[0][0], 2 * PLATE_H)
    plates = [dict(reg=EXTRA['plateA'], size=size, bg=bg, border=border,
                   lines=[(name, 0.022, 0.62, ink), ('ANTI-TACHYON' if ANTI else 'STASIS CELL', 0.0082 if ANTI else 0.0095, 0.26, ink)]),
              dict(reg=EXTRA['plateB'], size=size, bg=bg, border=border,
                   lines=[('KEEP', 0.016, 0.68, word), ('POWERED', 0.016, 0.3, word)]),
              dict(reg=EXTRA['plateC'], size=size, bg=bg, border=border,
                   lines=[('BOBRIGH', 0.02, 0.5, ink)], bar=(0.22, 0.004, border)),
              dict(reg=EXTRA['plateD'], size=size, bg=bg, border=border,
                   lines=[(name, 0.022, 0.5, ink)])]
    dials = [dict(reg=EXTRA['dial'], face=(0.04, 0.05, 0.045), ring=(0.1, 0.1, 0.1), marks=(0.95, 0.6, 0.85) if ANTI else (0.6, 0.95, 0.65),
                  lume=lume, arc=(-1.2, 2.3, lume) if ANTI else (-2.3, 1.2, lume))]
    return K.texture(PART, out, spec, glows, plates, dials, seed=5)


def body(b):
    """The cell's two solid halves (each closed), stepped caps, collars, plates, saddles, keel, base, power."""
    rear = [(-0.365, 0.0), (-0.365, 0.045), (-0.345, 0.045), (-0.345, 0.085), (-0.315, 0.085), (-0.315, R),
            (-WIN - 0.015, R), (-WIN - 0.015, R + 0.006), (-WIN, R + 0.006), (-WIN, 0.0)]
    lathe(b, rear, 8, 'gun', 0, AX, names=['gundark', 'gun', 'gunlight', 'gun', 'gunlight', 'gun', 'brass', 'brass', 'brass'])
    front = [(WIN, 0.0), (WIN, R + 0.006), (WIN + 0.015, R + 0.006), (WIN + 0.015, R), (0.315, R), (0.315, 0.105),
             (0.33, 0.105), (0.33, 0.0)]
    lathe(b, front, 8, 'gun', 0, AX, names=['brass', 'brass', 'brass', 'gun', 'gunlight', 'gun', 'gundark'])
    # The window frame: eight corner posts and the brass mid band (round the glowing core).
    rc = R / math.cos(math.pi / 8)
    for k in range(8):
        t = math.pi / 8 + k * math.pi / 4
        rad = Vector((math.cos(t), 0, math.sin(t)))
        c0 = Vector((0, -WIN, AX)) + rad * (rc - 0.014); c1 = Vector((0, WIN, AX)) + rad * (rc - 0.014)
        K.beam(b, c0, c1, rad, 0.019, 0.016, 'gunlight', 0.004)
    lathe(b, [(-0.014, GLOW_R - 0.01), (-0.014, R + 0.004), (0.014, R + 0.004), (0.014, GLOW_R - 0.01)], 8, 'brass', 0, AX)
    # Collars (rings round the body; the grooves glow) with bolt heads on their outer faces.
    for y0, y1 in COL:
        ri = R - 0.004
        lathe(b, [(y0, ri), (y0, RO), (y0 + LIP, RO), (y0 + LIP, RO - GD)], 8, 'brassdark', 0, AX)
        lathe(b, [(y1 - LIP, RO - GD), (y1 - LIP, RO), (y1, RO), (y1, ri)], 8, 'brassdark', 0, AX)
        lathe(b, [(y0 + LIP, RO - GD - 0.002), (y1 - LIP, RO - GD - 0.002)], 8, 'recess', 0, AX)
        yb = y0 if y0 < 0 else y1
        for j in range(4):
            t = math.radians(45 + 90 * j)
            bolt(b, (RO * 0.9 * math.cos(t), yb, AX + RO * 0.9 * math.sin(t)), (0, -1 if y0 < 0 else 1, 0), 0.011)
    # Stencilled side plates, raised 4 mm from the side flats.
    for (ya, yb), (rp, lp) in zip(PLATE_Y, (('plateA', 'plateC'), ('plateB', 'plateD'))):
        blk(b, (R - 0.002, ya, AX - PLATE_H), (R + 0.004, yb, AX + PLATE_H), 'brass', special=[((1, 0, 0), rp)])
        blk(b, (-R - 0.004, ya, AX - PLATE_H), (-R + 0.002, yb, AX + PLATE_H), 'brass', special=[((-1, 0, 0), lp)])
    # The dial's brass bezel and hands (the face is in the glow group).
    lathe(b, [(0.33, 0.1), (0.346, 0.1), (0.346, 0.086), (0.33, 0.086)], 24, 'brass', 0, AX)
    for ang, ln, w in ((math.radians(60 if ANTI else -60), 0.05, 0.009), (math.radians(-35 if ANTI else 35), 0.07, 0.006)):
        d = Vector((math.sin(ang) * -1, 0, math.cos(ang)))          # (seen from the front, +X is on the left)
        p0 = Vector((0, 0.339, AX)) - d * 0.012; p1 = Vector((0, 0.339, AX)) + d * ln
        K.beam(b, p0, p1, (0, 1, 0), 0.002, w / 2, 'brass')
    nprism(b, (0, 0.336, AX), (0, 1, 0), 0.012, 0, 0.007, 8, 'brass')
    # Mounting: base plate, saddles under the collars, keel blocks under the solid halves.
    blk(b, (-0.165, -0.43, -0.005), (0.165, 0.36, 0.03), 'base', 0.02, 'gun')
    bot = AX - RO
    for y0, y1 in COL:
        K.prism(b, [(-0.15, 0.03), (0.15, 0.03), (0.062, bot + 0.002), (-0.062, bot + 0.002)], y0 - 0.012, y1 + 0.012, 'gundark')
    for ya, yb in ((-0.26, -WIN - 0.02), (WIN + 0.02, 0.26)):
        blk(b, (-0.045, ya, 0.028), (0.045, yb, AX - R + 0.003), 'gun', 0.012)
    for x in (-0.14, 0.14):
        for y in (-0.40, -0.2, 0.0, 0.2, 0.33):
            bolt(b, (x, y, 0.03), (0, 0, 1))
    # Power: a socket on the rear hub, a conduit down into a junction box on the plate.
    blk(b, (-0.06, -0.425, 0.028), (0.06, -0.365, 0.1), 'gunlight', 0.012, special=[((0, -1, 0), 'gundark')])
    blk(b, (-0.04, -0.432, 0.045), (0.04, -0.424, 0.085), 'brass', 0.006)
    nprism(b, (0, -0.365, AX), (0, -1, 0), 0.03, -0.002, 0.012, 8, 'brass')
    pts = mulib.bezier(Vector((0, -0.375, AX)), Vector((0, -0.41, AX)), Vector((0, -0.4, 0.14)), Vector((0, -0.395, 0.098)), 8)
    mulib.tube(b, pts, 0.016, K.centre('cable'), 8)


def glow_core():
    g = mulib.Builder()
    K.prism(g, K.ngon(GLOW_R / math.cos(math.pi / 8), 8), -WIN - 0.004, WIN + 0.004, 'crystal')
    # (move it to the axis height)
    for v in g.bm.verts: v.co.z += AX
    # the dial face
    ring = [Vector((0.087 * math.cos(2 * math.pi * k / 24), 0.3375, AX + 0.087 * math.sin(2 * math.pi * k / 24))) for k in range(24)]
    poly(g, ring, 'dial', (0, 1, 0))
    return g


def coil_glow():
    g = mulib.Builder()
    for y0, y1 in COL:
        lathe(g, [(y0 + LIP - 0.001, RO - GD), (y1 - LIP + 0.001, RO - GD)], 8, 'band', 0, AX)
    return g


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    K.setup(NAMES, EXTRA)
    tex, nrm, glow = texture(out)
    mat = K.material(PART, tex, nrm, glow, GREEN)
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    bo = K.mesh(PART, b, mat, model)
    cg = mulib.empty('chamberGlow', model, (0, 0, 0))
    go = K.mesh('cellGlow', glow_core(), mat, cg)
    cl = mulib.empty('coils', model, (0, 0, 0))
    co = K.mesh('coilGlow', coil_glow(), mat, cl)
    lo, hi = K.report(PART, [bo, go, co])
    pts = [Vector((x, y, z)) for x in (-0.165, 0.165) for y in (-0.43, 0.36) for z in (0, 0.03)]
    pts += [mulib.P(y, RO / math.cos(math.pi / 8), math.pi / 8 + k * math.pi / 4, 0, AX) for y in (COL[0][0], COL[1][1]) for k in range(8)]
    pts += [Vector((0, -0.38, AX)), Vector((0, 0.346, AX))]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, -0.03, 0.17)
        K.previews(o['preview'], mat, glow, GREEN, [
            ('cell-three-quarter.png', (1.7, -1.6, 1.1), t, True),
            ('cell-front.png', (-1.2, 2.0, 0.9), t, True),
            ('cell-side.png', (2.4, 0.0, 0.35), t, True),
            ('cell-side-left.png', (-2.4, -0.2, 0.5), t, True),
            ('cell-off.png', (1.7, -1.6, 1.1), t, False),
        ])


main()
