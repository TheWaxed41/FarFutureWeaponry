"""EX-13S Tungsten Shot Box (Bobleft Weaponry Co.): the EX-13 Eviscerator's radial ammunition box (tungsten shot
shells, 50 pellets each), in the Eviscerator's style (gunmetal, copper, charcoal-blue plates with pale lettering).

A rugged steel ammo can on a bolted base plate: a chamfered box with dark corner guards on its four upright edges, a
ribbed lid hinged along -X (three knuckles) and held by two copper latches on +X, U-shaped carry handles on both ends,
a feed port (chute block, copper collar) on the front (+Y) with a striped strip below it. +X carries a big framed
plate (TUNGSTEN SHOT / EX-13S); -X a framed window onto a row of copper shell bases over a BOBLEFT plate. No glow.

Run with tools/model.py TungstenAmmoBox. Writes model.mu, TungstenAmmoBox.png (+_NRM).

Axes (Blender): +Y along the hull, +Z out of it; it attaches by the base plate's bottom at the origin (its middle).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'TachyonCell'))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
from mathutils import Vector

import mulib
import ammokit as K
from ammokit import blk, nprism, bolt

PART = 'TungstenAmmoBox'
BX, BY, BZ0, BZ1, BCH = 0.15, 0.25, 0.03, 0.29, 0.02      # the box: half width, half length, bottom, top, chamfer
LZ1 = 0.32                                                 # the lid's top
PL = dict(y=0.19, z0=0.06, z1=0.20)                        # the +X plate (half length, bottom, top)
WIN = dict(y=0.19, z0=0.17, z1=0.255)                      # the -X shell window
BL = dict(y=0.15, z0=0.06, z1=0.14)                        # the -X BOBLEFT plate

NAMES = ['gun', 'gunlight', 'gundark', 'copper', 'copperdark', 'recess', 'steel', 'bolt', 'base', 'stripe', 'shell', 'plate']
EXTRA = {'plateTS': (0.004, 0.504, 0.996, 0.746), 'plateBL': (0.004, 0.754, 0.496, 0.996)}


def texture(out):
    spec = {'gun': ((0.37, 0.38, 0.41), 1.35, 0.45), 'gunlight': ((0.48, 0.49, 0.52), 1.28, 0.45),
            'gundark': ((0.27, 0.28, 0.30), 1.5, 0.4), 'copper': ((0.74, 0.44, 0.26), 1.18, 0.8),
            'copperdark': ((0.52, 0.30, 0.17), 1.3, 0.65), 'recess': ((0.05, 0.052, 0.058), 1.0, 0.15),
            'steel': ((0.62, 0.64, 0.67), 1.15, 0.7), 'bolt': ((0.53, 0.54, 0.57), 1.2, 0.6),
            'base': ((0.30, 0.31, 0.33), 1.4, 0.4), 'stripe': ((0.78, 0.80, 0.84), 0.9, 0.5),
            'shell': ((0.78, 0.52, 0.28), 1.25, 0.85), 'plate': ((0.23, 0.245, 0.28), 1.4, 0.45)}
    bg, border, ink, bar = (0.23, 0.245, 0.28), (0.40, 0.41, 0.44), (0.80, 0.82, 0.86), (0.55, 0.62, 0.70)
    plates = [dict(reg=EXTRA['plateTS'], size=(2 * PL['y'], PL['z1'] - PL['z0']), bg=bg, border=border, border_w=0.008,
                   lines=[('TUNGSTEN SHOT', 0.042, 0.64, ink), ('EX-13S', 0.024, 0.24, ink)], bar=(0.42, 0.004, bar)),
              dict(reg=EXTRA['plateBL'], size=(2 * BL['y'], BL['z1'] - BL['z0']), bg=bg, border=border, border_w=0.007,
                   lines=[('BOBLEFT', 0.036, 0.56, ink)], bar=(0.2, 0.005, bar))]
    def extra(alb, gl, hg, em):
        # the shell base swatch: a brass-copper disc with a dark primer and a rim (mapped onto each base's octagon)
        r = K.REG['shell']; N = K.N
        x0, x1, y0, y1 = int(r[0] * N), int(r[2] * N), int(r[1] * N), int(r[3] * N)
        yy, xx = np.mgrid[y0:y1, x0:x1]
        px = (xx + 0.5 - (x0 + x1) / 2) / ((x1 - x0) / 2); py = (yy + 0.5 - (y0 + y1) / 2) / ((y1 - y0) / 2)
        rr = np.hypot(px, py)
        sub = alb[y0:y1, x0:x1]
        sub[(rr > 0.78)] *= 0.75
        sub[(rr < 0.22)] = (0.25, 0.2, 0.16)
        hg[y0:y1, x0:x1] += np.where(rr > 0.78, 0.0, 1.5) + np.where(rr < 0.22, -1.0, 0.0)
    return K.texture(PART, out, spec, {}, plates, seed=13, extra=extra)


def body(b):
    # The can and its lid (ribbed), corner guards.
    blk(b, (-BX, -BY, BZ0 - 0.004), (BX, BY, BZ1), 'gun', BCH, 'gunlight')
    blk(b, (-BX - 0.006, -BY - 0.006, BZ1 - 0.004), (BX + 0.006, BY + 0.006, LZ1), 'gunlight', 0.014, 'gun')
    for y in (-0.15, 0.0, 0.15):
        blk(b, (-BX + 0.02, y - 0.022, LZ1 - 0.003), (BX - 0.02, y + 0.022, LZ1 + 0.014), 'gun', 0.008, axis='x')
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * (BX - 0.03), sx * (BX + 0.008)))
            y0, y1 = sorted((sy * (BY + 0.008), sy * (BY - 0.004)))
            blk(b, (x0, y0, BZ0), (x1, y1, BZ1 - 0.012), 'gundark', axis='z')
            x0, x1 = sorted((sx * (BX + 0.008), sx * (BX - 0.004)))
            y0, y1 = sorted((sy * (BY - 0.03), sy * (BY - 0.004)))
            blk(b, (x0, y0, BZ0), (x1, y1, BZ1 - 0.012), 'gundark', axis='z')
            for z in (0.08, 0.22):
                bolt(b, (sx * (BX - 0.015), sy * (BY + 0.008), z), (0, sy, 0), 0.008, 0.006)
    # Lid hinge (-X): a leaf and three knuckles; latches (+X): copper bodies with steel levers.
    blk(b, (-BX - 0.012, -0.2, LZ1 - 0.03), (-BX - 0.004, 0.2, LZ1 - 0.004), 'gundark')
    for y in (-0.15, 0.0, 0.15):
        nprism(b, (-BX - 0.016, y, LZ1 - 0.018), (0, 1, 0), 0.013, -0.035, 0.035, 8, 'gun')
    for y in (-0.12, 0.12):
        blk(b, (BX - 0.002, y - 0.028, 0.225), (BX + 0.016, y + 0.028, 0.275), 'copper', 0.006, 'copperdark', axis='x')
        blk(b, (BX + 0.012, y - 0.012, 0.255), (BX + 0.022, y + 0.012, LZ1 - 0.004), 'steel', 0.003, axis='x')
        blk(b, (BX + 0.004, y - 0.02, LZ1 - 0.012), (BX + 0.019, y + 0.02, LZ1 + 0.002), 'steel', 0.004, axis='x')
    # +X plate.
    blk(b, (BX - 0.002, -PL['y'], PL['z0']), (BX + 0.008, PL['y'], PL['z1']), 'gundark', special=[((1, 0, 0), 'plateTS')])
    for y in (-PL['y'] + 0.016, PL['y'] - 0.016):
        for z in (PL['z0'] + 0.016, PL['z1'] - 0.016):
            bolt(b, (BX + 0.008, y, z), (1, 0, 0), 0.007, 0.005)
    # -X: shell window (frame, dark back, seven copper shell bases) and the BOBLEFT plate.
    wy, z0, z1 = WIN['y'], WIN['z0'], WIN['z1']
    fw = 0.018
    blk(b, (-BX - 0.016, -wy - fw, z0 - fw), (-BX + 0.002, wy + fw, z0), 'gunlight', axis='x')
    blk(b, (-BX - 0.016, -wy - fw, z1), (-BX + 0.002, wy + fw, z1 + fw), 'gunlight', axis='x')
    for s in (-1, 1):
        y0, y1 = sorted((s * wy, s * (wy + fw)))
        blk(b, (-BX - 0.016, y0, z0), (-BX + 0.002, y1, z1), 'gunlight', axis='x')
    blk(b, (-BX - 0.004, -wy, z0), (-BX + 0.002, wy, z1), 'recess', axis='x')
    n = 7; pitch = 2 * wy / n
    for i in range(n):
        y = -wy + pitch * (i + 0.5)
        nprism(b, (-BX - 0.004, y, (z0 + z1) / 2), (-1, 0, 0), pitch * 0.46, -0.002, 0.009, 8, 'copperdark', 'shell', rot=math.pi / 8)
    blk(b, (-BX - 0.008, -BL['y'], BL['z0']), (-BX + 0.002, BL['y'], BL['z1']), 'gundark', special=[((-1, 0, 0), 'plateBL')])
    # Carry handles on both ends.
    for s in (-1, 1):
        yb = s * (BY + 0.008)
        for x in (-0.07, 0.07):
            K.beam(b, (x, yb - s * 0.004, 0.245), (x, yb + s * 0.05, 0.245), (0, 0, 1), 0.012, 0.01, 'steel', 0.004)
        K.beam(b, (-0.082, yb + s * 0.044, 0.245), (0.082, yb + s * 0.044, 0.245), (0, 0, 1), 0.014, 0.012, 'gundark', 0.005)
    # Feed port on the front (+Y), a striped strip below it.
    blk(b, (-0.065, BY - 0.002, 0.08), (0.065, BY + 0.04, 0.19), 'gunlight', 0.012, special=[((0, 1, 0), 'gundark')])
    nprism(b, (0, BY + 0.04, 0.135), (0, 1, 0), 0.042, -0.004, 0.02, 12, 'copper', 'recess')
    blk(b, (-0.11, BY - 0.002, 0.045), (0.11, BY + 0.008, 0.07), 'stripe', axis='z')
    # Base plate and feet.
    blk(b, (-0.18, -0.29, -0.005), (0.18, 0.29, 0.03), 'base', 0.02, 'gun')
    for x in (-0.165, 0.165):
        for y in (-0.26, 0.0, 0.26):
            bolt(b, (x, y, 0.03), (0, 0, 1))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    K.setup(NAMES, EXTRA)
    tex, nrm, glow = texture(out)
    mat = K.material(PART, tex, nrm, glow, (1, 1, 1))
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    bo = K.mesh(PART, b, mat, model)
    K.report(PART, [bo])
    pts = [Vector((x, y, z)) for x in (-0.18, 0.18) for y in (-0.29, 0.29) for z in (-0.005, 0.03)]
    pts += [Vector((x, y, z)) for x in (-BX - 0.03, BX + 0.02) for y in (-BY - 0.06, BY + 0.06) for z in (0.2, LZ1 + 0.01)]
    pts += [Vector((x, y, 0.08)) for x in (-BX - 0.02, BX + 0.01) for y in (-BY - 0.01, BY + 0.01)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0.0, 0.16)
        K.previews(o['preview'], mat, None, (1, 1, 1), [
            ('box-three-quarter.png', (1.5, -1.4, 1.0), t, True),
            ('box-left.png', (-1.5, -1.2, 0.8), t, True),
            ('box-front.png', (0.9, 1.8, 0.9), t, True),
        ])


import numpy as np
main()
