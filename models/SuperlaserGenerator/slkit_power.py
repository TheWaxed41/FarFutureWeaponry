"""Shared helpers for the superlaser's power-train parts (SuperlaserGenerator, SuperlaserCapacitor, SuperlaserConduit,
SuperlaserDampener), on top of models/TachyonCell/ammokit.py (swatch atlas, blk, nprism, F, poly, sphere, previews).

The superlaser style: dark charcoal-gunmetal hull plating with panel seams (each flat face maps onto a whole swatch,
whose worn rim reads as a panel line), pale grey trim bands, copper coil windings (the copper swatches carry winding
lines running round the stack axis), black recesses, glowing strips along the beam/power path (neutral: light grey unlit, white in the emissive
map, tinted at runtime by the plugin with the fitted amplification crystal's colour, light grey with no crystal).

Atlas (1024 x 1024): v 0-0.5 sixteen swatches (NAMES, 8 columns x 2 rows); v 0.5-1 the part's stencilled plates.
Emissive map: the crystal-light swatches ('glow', 'lens', 'glowdim') are painted white/grey (keeping their relative
brightness) so the runtime tint gives them the crystal's colour; the Graviolium swatches ('grav', 'gravglow') keep
their own violet. The material's _EmissiveColor / ModuleFFWStateGlow colour scales them all.

zlathe: bodies of revolution round the Blender Z axis (the stack axis of a stack part). Its side faces map with v
along Z, so the copper swatches' winding lines run round the axis.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'TachyonCell'))
sys.path.insert(0, os.path.join(HERE, '..'))
import numpy as np
from mathutils import Matrix, Vector

import mulib
import ammokit as K
from ammokit import F, newell

VIOLET = (150 / 255, 60 / 255, 1.0)
NAMES = ['hull', 'panel', 'hulldark', 'trim', 'copper', 'copperdark', 'recess', 'glow',
         'bolt', 'steel', 'lens', 'grav', 'stripe', 'cable', 'gravglow', 'glowdim']
SPEC = {'hull': ((0.18, 0.19, 0.21), 1.55, 0.45), 'panel': ((0.23, 0.24, 0.265), 1.45, 0.45),
        'hulldark': ((0.12, 0.125, 0.14), 1.6, 0.4), 'trim': ((0.55, 0.57, 0.60), 1.15, 0.55),
        'copper': ((0.74, 0.44, 0.26), 1.15, 0.8), 'copperdark': ((0.50, 0.29, 0.16), 1.25, 0.65),
        'recess': ((0.035, 0.037, 0.042), 1.0, 0.15), 'glow': ((0.74, 0.76, 0.79), 1.0, 0.9),
        'bolt': ((0.42, 0.43, 0.46), 1.2, 0.6), 'steel': ((0.40, 0.41, 0.44), 1.2, 0.65),
        'lens': ((0.82, 0.84, 0.86), 0.95, 0.95), 'grav': ((0.55, 0.32, 0.95), 1.0, 0.9),
        'stripe': ((0.86, 0.68, 0.12), 0.9, 0.5), 'cable': ((0.09, 0.095, 0.105), 1.3, 0.3),
        'gravglow': ((0.66, 0.45, 1.0), 1.0, 0.9), 'glowdim': ((0.50, 0.52, 0.55), 1.0, 0.85)}
GLOWS = {'glow': (0.92, 0.92, 0.92), 'lens': (1.0, 1.0, 1.0), 'grav': (0.62, 0.30, 1.0),
         'gravglow': (0.70, 0.45, 1.0), 'glowdim': (0.40, 0.40, 0.40)}
PLATE_BG, PLATE_BORDER, PLATE_INK = (0.55, 0.57, 0.60), (0.18, 0.19, 0.21), (0.07, 0.075, 0.085)


def setup(extra):
    K.setup(NAMES, extra)


def texture(part, out, plates, seed=0):
    """plates: [(region name, (w, h) m, [(text, letter height m, centre height 0-1)])] -- pale stencilled plates."""
    pl = [dict(reg=K.REG[r], size=size, bg=PLATE_BG, border=PLATE_BORDER, border_w=min(size) * 0.05,
               lines=[(t, lh, mid, PLATE_INK) for t, lh, mid in lines], bar=(0.2, min(size) * 0.03, (0.18, 0.19, 0.21)))
          for r, size, lines in plates]

    def extra(alb, gl, hg, em):
        N = K.N
        for nm in ('copper', 'copperdark'):           # winding lines across v (round the axis on zlathe faces)
            r = K.REG[nm]
            x0, x1, y0, y1 = int(r[0] * N), int(r[2] * N), int(r[1] * N), int(r[3] * N)
            yy = np.arange(y0, y1)[:, None]
            ph = ((yy - y0) / 9.0) % 1.0
            groove = np.clip(1 - np.abs(ph - 0.5) / 0.18, 0, 1)
            alb[y0:y1, x0:x1] *= (1 - 0.45 * groove)[..., None]
            hg[y0:y1, x0:x1] -= 1.2 * groove
        r = K.REG['hull']                                  # a few rivets/scratches feel on the main hull swatch
        x0, x1, y0, y1 = int(r[0] * N), int(r[2] * N), int(r[1] * N), int(r[3] * N)
        noise = mulib.value_noise(y1 - y0, x1 - x0, 24, 77 + seed)
        alb[y0:y1, x0:x1] *= (0.93 + 0.1 * noise)[..., None]
    return K.texture(part, out, SPEC, GLOWS, pl, seed=seed, extra=extra)


def material(part, tex, nrm, glow):
    return K.material(part, tex, nrm, glow, (1, 1, 1), idle=0.4)


# ---------------------------------------------------------------- geometry

def zlathe(b, prof, n, name, names=None, rot=None, c=(0, 0, 0), M=None):
    """A faceted body of revolution round the Z axis through c: profile [(z, apothem)], n flat sides. Faces point away
    from the axis while z increases along the profile; at a constant z they face down when r grows, up when it shrinks.
    names: a region per band. M: a matrix applied afterwards (the solid is built round local Z)."""
    rot = math.pi / n if rot is None else rot
    k = 1 / math.cos(math.pi / n)
    c = Vector(c)
    rings = [[c + Vector((r * k * math.cos(rot + 2 * math.pi * j / n), r * k * math.sin(rot + 2 * math.pi * j / n), z))
              for j in range(n)] for z, r in prof]
    if M is not None:
        rings = [[M @ p for p in ring] for ring in rings]
    for i in range(len(prof) - 1):
        nm = names[i] if names else name
        if nm is None: continue
        for j in range(n):
            j2 = (j + 1) % n
            q = [rings[i][j], rings[i][j2], rings[i + 1][j2], rings[i + 1][j]]
            if (q[0] - q[1]).length < 1e-7: q = [q[0], q[2], q[3]]
            elif (q[2] - q[3]).length < 1e-7: q = [q[0], q[1], q[2]]
            if len(q) == 3 and min((q[0] - q[1]).length, (q[1] - q[2]).length, (q[2] - q[0]).length) < 1e-7: continue
            F(b, q, nm, newell(q))
    return rings


def ring(b, z0, z1, r_in, r_out, n, name, inner=None, top=None, bottom=None, c=(0, 0, 0), M=None):
    """A closed ring (washer) round Z from z0 to z1: outer wall `name`, inner wall `inner`, faces `top`/`bottom`."""
    zlathe(b, [(z0, r_in), (z0, r_out), (z1, r_out), (z1, r_in), (z0, r_in)], n, name,
           [bottom or name, name, top or name, inner or name], c=c, M=M)


def placed(b, fn, M):
    """Run fn(b) (building in a local frame) and move what it added by the matrix M."""
    n0 = len(b.bm.verts)
    fn(b)
    b.bm.verts.ensure_lookup_table()
    for v in b.bm.verts[n0:]:
        v.co = M @ v.co
    for f in b.bm.faces:
        f.normal_update()


def rz(a, t=(0, 0, 0)):
    """Rotation about Z by a (radians), then a translation."""
    return Matrix.Translation(Vector(t)) @ Matrix.Rotation(a, 4, 'Z')


def bolt_ring(b, z, r, n, normal_up=True, size=0.03, h=0.018, phase=0.0):
    """n bolt heads on a flat face at height z, on a circle of radius r (facing +Z or -Z)."""
    for k in range(n):
        t = phase + 2 * math.pi * k / n
        K.bolt(b, (r * math.cos(t), r * math.sin(t), z), (0, 0, 1 if normal_up else -1), size, h)


def bolts_side(b, z, r, n, size=0.03, h=0.018, phase=0.0):
    """n bolt heads on a cylinder's side at height z, radius r (facing out)."""
    for k in range(n):
        t = phase + 2 * math.pi * k / n
        d = Vector((math.cos(t), math.sin(t), 0))
        K.bolt(b, d * r + Vector((0, 0, z)), d, size, h)
