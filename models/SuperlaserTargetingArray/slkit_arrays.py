"""Shared kit for three superlaser parts: SuperlaserTargetingArray, SuperlaserTributaryArray (the two beam-shaft end
turrets, which share the base drum, turntable and cheeks built here) and SuperlaserContainmentCoil.

Built on models/TachyonCell/ammokit.py (flat faces mapped onto whole swatches of a 1024 x 1024 atlas). The superlaser
style: dark charcoal-gunmetal hull plating with panel seams and bolts, pale grey trim, copper coil windings, black
recesses, glowing emitters: neutral (light grey unlit, white in the emissive map, the material's _EmissiveColor white),
tinted at runtime by the plugin with the fitted amplification crystal's colour (light grey with no crystal).

Atlas: v 0-0.5 sixteen swatches (NAMES, 8 columns x 2 rows); v 0.5-0.75 the stencilled code plate ('plate');
v 0.75-1 free. Painted extras: 'panel' (a seam across the middle and four rivets), 'coil' (twelve copper turns
across the swatch's u: faces mapped with u along a coil's axis show windings round it), 'vent' (seven slots).

Geometry helpers (all faces outward, mapped with ammokit.F):
- glathe / zlathe / ylathe: faceted bodies of revolution about any axis (profile [(h, apothem)], ammokit.lathe's
  rules), with the swatch's u along the axis ('axial') or round it ('around').
- sector: an annular sector (a curved slab) about an axis parallel to Y.
- sweep: a rectangular section swept along a polyline (prongs, vanes).
- oblk: ammokit.blk under a matrix.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'TachyonCell'))
sys.path.insert(0, os.path.join(HERE, '..'))
import numpy as np
from mathutils import Matrix, Vector

import mulib
import ammokit as K
from ammokit import F, poly, newell, cham

NAMES = ['hull', 'panel', 'hulldark', 'trim', 'copper', 'coil', 'recess', 'bolt',
         'steel', 'glow', 'vent', 'stripe', 'emit', 'copperdark', 'lens', 'hulllight']
PLATE = (0.004, 0.504, 0.996, 0.746)
GLOW = (1.0, 1.0, 1.0)              # the material's emissive colour (the plugin tints it at runtime)
SPEC = {'hull': ((0.18, 0.19, 0.21), 1.45, 0.42), 'panel': ((0.18, 0.19, 0.21), 1.45, 0.42),
        'hulldark': ((0.115, 0.12, 0.135), 1.6, 0.38), 'trim': ((0.55, 0.57, 0.60), 1.15, 0.55),
        'copper': ((0.74, 0.44, 0.26), 1.18, 0.8), 'coil': ((0.74, 0.44, 0.26), 1.0, 0.85),
        'recess': ((0.03, 0.032, 0.036), 1.0, 0.15), 'bolt': ((0.42, 0.43, 0.46), 1.25, 0.6),
        'steel': ((0.36, 0.37, 0.40), 1.3, 0.65), 'glow': ((0.74, 0.76, 0.79), 0.9, 0.7),
        'vent': ((0.115, 0.12, 0.135), 1.4, 0.4), 'stripe': ((0.72, 0.6, 0.16), 0.9, 0.45),
        'emit': ((0.86, 0.87, 0.89), 0.85, 0.9), 'copperdark': ((0.5, 0.29, 0.17), 1.3, 0.65),
        'lens': ((0.09, 0.095, 0.105), 1.2, 0.95), 'hulllight': ((0.26, 0.27, 0.29), 1.35, 0.45)}
GLOWS = {'glow': (0.88, 0.88, 0.88), 'emit': (1.0, 1.0, 1.0)}


def setup():
    K.setup(NAMES, {'plate': PLATE})


def plate_spec(code, name, size):
    """The stencilled plate: the code in large letters, the part's name under it (size: the plate's (w, h) in m)."""
    w, h = size
    ink = (0.80, 0.82, 0.78)
    return dict(reg=PLATE, size=size, bg=(0.085, 0.09, 0.1), border=(0.55, 0.57, 0.60), border_w=0.012 * h / 0.25,
                lines=[(code, 0.36 * h, 0.66, ink), (name, 0.15 * h, 0.25, ink)], bar=(0.43, 0.012 * h / 0.25, (0.62, 0.64, 0.67)))


def texture(part, out, plate, seed=0):
    def region(name):
        r = K.REG[name]; N = K.N
        x0, x1, y0, y1 = int(r[0] * N), int(r[2] * N), int(r[1] * N), int(r[3] * N)
        yy, xx = np.mgrid[y0:y1, x0:x1]
        return (slice(y0, y1), slice(x0, x1)), (xx + 0.5 - x0) / (x1 - x0), (yy + 0.5 - y0) / (y1 - y0)

    def extra(alb, gl, hg, em):
        sl, s, t = region('coil')                     # twelve round turns across u
        f = (s * 12) % 1.0
        prof = np.sin(np.pi * f)
        alb[sl] *= (0.45 + 0.75 * prof ** 0.6)[..., None]
        hg[sl] = prof * 2.2
        gl[sl] = 0.5 + 0.4 * prof
        sl, s, t = region('panel')                    # a seam across the middle, four rivets
        a = alb[sl]; h = hg[sl]
        seam = np.abs(t - 0.5) < 0.012
        a[seam] *= 0.35; h[seam] -= 1.5
        for cs in (0.12, 0.88):
            for ct in (0.14, 0.86):
                d = np.hypot((s - cs) * 0.5, t - ct)
                dot = d < 0.022
                a[dot] = (0.36, 0.37, 0.4); h[dot] += 1.2
        sl, s, t = region('vent')                     # seven slots
        a = alb[sl]; h = hg[sl]
        f = (t * 7) % 1.0
        slot = (np.abs(f - 0.5) < 0.24) & (s > 0.1) & (s < 0.9) & (t > 0.03) & (t < 0.97)
        a[slot] = (0.02, 0.022, 0.025); h[slot] -= 2.0
        lip = (np.abs(f - 0.5) >= 0.24) & (np.abs(f - 0.5) < 0.3) & (s > 0.1) & (s < 0.9)
        a[lip] *= 1.6
    return K.texture(part, out, SPEC, GLOWS, [plate], seed=seed, extra=extra)

# ---------------------------------------------------------------- geometry


def _frame(n, a, stripe):
    """A face frame with u along `a` (axial) or round it (around); None where the face looks along the axis."""
    if abs(n.dot(a)) > 0.75: return None
    if stripe == 'axial':
        fu = (a - n * a.dot(n)).normalized()
    else:
        fu = a.cross(n).normalized()
    return fu, n.cross(fu).normalized()


def glathe(b, prof, n, name, M=None, names=None, rot=None, stripe='axial'):
    """ammokit.lathe about local Y, placed by M (a 4x4 matrix). Returns the rings (world points)."""
    M = M or Matrix.Identity(4)
    rot = math.pi / n if rot is None else rot
    k = 1 / math.cos(math.pi / n)
    axis = (M.to_3x3() @ Vector((0, 1, 0))).normalized()
    rings = [[M @ Vector((r * k * math.cos(rot + 2 * math.pi * j / n), y, r * k * math.sin(rot + 2 * math.pi * j / n)))
              for j in range(n)] for y, r in prof]
    for i in range(len(prof) - 1):
        nm = names[i] if names else name
        if prof[i] == prof[i + 1]: continue
        for j in range(n):
            j2 = (j + 1) % n
            q = [rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]]
            if (q[0] - q[1]).length < 1e-7: q = [q[0], q[2], q[3]]
            elif (q[2] - q[3]).length < 1e-7: q = [q[0], q[1], q[2]]
            n_ = newell(q)
            F(b, q, nm, n_, frame=_frame(n_, axis, stripe))
    return rings


def ylathe(b, prof, n, name, cx=0.0, cz=0.0, y0=0.0, **kw):
    """A lathe along +Y through (cx, y0, cz): profile [(y, apothem)]."""
    return glathe(b, prof, n, name, Matrix.Translation((cx, y0, cz)), **kw)


def zlathe(b, prof, n, name, c=(0, 0, 0), M=None, **kw):
    """A lathe along +Z through c: profile [(z, apothem)]. With n a multiple of 4, faces face +-X and +-Y."""
    Ml = Matrix.Translation(c) @ Matrix.Rotation(math.pi / 2, 4, 'X')
    if M is not None: Ml = M @ Ml
    return glathe(b, prof, n, name, Ml, **kw)


def xlathe(b, prof, n, name, c=(0, 0, 0), **kw):
    """A lathe along +X through c: profile [(x, apothem)]."""
    return glathe(b, prof, n, name, Matrix.Translation(c) @ Matrix.Rotation(-math.pi / 2, 4, 'Z'), **kw)


SWAP = {'y': Matrix.Identity(4),
        'x': Matrix(((0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))),
        'z': Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))}


def oblk(b, M, lo, hi, name, ch=0.0, capname=None, special=(), axis='y'):
    """ammokit.blk (the box lo..hi, edges along `axis` chamfered by ch) placed by M. special: world directions."""
    lo, hi = Vector(lo), Vector(hi)
    if axis == 'y': pol, r = cham(lo.x, hi.x, lo.z, hi.z, ch), (lo.y, hi.y)
    elif axis == 'x': pol, r = cham(lo.y, hi.y, lo.z, hi.z, ch), (lo.x, hi.x)
    else: pol, r = cham(lo.x, hi.x, lo.y, hi.y, ch), (lo.z, hi.z)
    K.prism(b, pol, r[0], r[1], name, capname, (M or Matrix.Identity(4)) @ SWAP[axis], special)


def Mz(deg, t=(0, 0, 0)):
    return Matrix.Translation(t) @ Matrix.Rotation(math.radians(deg), 4, 'Z')


def radial(phi_deg):
    """The matrix turning a block built with its outward face on +Y to face the direction phi (deg from +X)."""
    return Mz(phi_deg - 90)


def sector(b, cx, cz, r0, r1, a0, a1, y0, y1, n, name, outer=None, inner=None, sides=None, ends=None,
           skip_inner=False, stripe='axial', outer_stripe=None):
    """A curved slab round an axis along Y through (cx, cz): radii r0..r1, angles a0..a1 (deg, from +Z towards +X),
    y0..y1. Faces: outer, inner, the two sides (at a0, a1) and the two ends (+-Y)."""
    A = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    Y = Vector((0, 1, 0))
    def P(r, a, y): return Vector((cx + r * math.sin(a), y, cz + r * math.cos(a)))
    def fr(nrm, st): return _frame(nrm, Y, st)
    for i in range(n):
        am = (A[i] + A[i + 1]) / 2; rad = Vector((math.sin(am), 0, math.cos(am)))
        q = [P(r1, A[i], y0), P(r1, A[i + 1], y0), P(r1, A[i + 1], y1), P(r1, A[i], y1)]
        F(b, q, outer or name, rad, frame=fr(rad, outer_stripe or stripe))
        if not skip_inner:
            q = [P(r0, A[i], y0), P(r0, A[i + 1], y0), P(r0, A[i + 1], y1), P(r0, A[i], y1)]
            F(b, q, inner or name, -rad, frame=fr(-rad, stripe))
    for a, s in ((A[0], -1), (A[-1], 1)):
        tng = Vector((math.cos(a), 0, -math.sin(a))) * s
        q = [P(r0, a, y0), P(r1, a, y0), P(r1, a, y1), P(r0, a, y1)]
        F(b, q, sides or name, tng, frame=fr(tng, stripe))
    for y, s in ((y0, -1), (y1, 1)):
        pts = [P(r, a, y) for r in (r0, r1) for a in A]
        for i in range(n):
            q = [P(r0, A[i], y), P(r1, A[i], y), P(r1, A[i + 1], y), P(r0, A[i + 1], y)]
            F(b, q, ends or name, Vector((0, s, 0)), bounds=pts)


def sweep(b, pts, side, hws, hts, namefn, caps=(True, True), capname='hulldark'):
    """A rectangular section (half width hws[i] along `side`, half thickness hts[i] across) swept along pts.
    namefn(outward, centre): the region of each side face. Returns the end sections."""
    pts = [Vector(p) for p in pts]; side = Vector(side) if not callable(side) else side
    m = len(pts)
    secs = []
    for i in range(m):
        t = (pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]).normalized()
        sd = side(pts[i]) if callable(side) else side
        s = (sd - t * sd.dot(t)).normalized(); w = t.cross(s)
        hw, ht = hws[i], hts[i]
        secs.append([pts[i] + s * hw + w * ht, pts[i] - s * hw + w * ht, pts[i] - s * hw - w * ht, pts[i] + s * hw - w * ht])
    for i in range(m - 1):
        c = (pts[i] + pts[i + 1]) / 2; d = (pts[i + 1] - pts[i]).normalized()
        for e in range(4):
            q = [secs[i][e], secs[i][(e + 1) % 4], secs[i + 1][(e + 1) % 4], secs[i + 1][e]]
            out = sum(q, Vector()) / 4 - c
            nn = newell(q)
            if nn.dot(out) < 0: nn = -nn
            F(b, q, namefn(nn, sum(q, Vector()) / 4), out, frame=_frame(nn, d, 'axial'))
    if caps[0]: poly(b, secs[0], capname, pts[0] - pts[1])
    if caps[1]: poly(b, secs[-1], capname, pts[-1] - pts[-2])
    return secs


def bolt_ring(b, c, r, n, normal, size=0.03, phase=0.0, axis='z'):
    """n bolt heads on a circle of radius r round c (in the plane across `axis`), facing `normal`."""
    c = Vector(c)
    for k in range(n):
        a = phase + 2 * math.pi * k / n
        if axis == 'z': p = c + Vector((r * math.cos(a), r * math.sin(a), 0))
        elif axis == 'y': p = c + Vector((r * math.cos(a), 0, r * math.sin(a)))
        else: p = c + Vector((0, r * math.cos(a), r * math.sin(a)))
        K.bolt(b, p, normal, size, size * 0.7)

# ---------------------------------------------------------------- the arrays' shared base (Z up, the stack axis)

DRUM_R, DRUM_H = 1.875, 1.0            # the base drum: 3.75 m across, 1.0 m tall
WALL_R = 1.80                          # its wall between the bottom flange and the top lip
OPEN_R = 1.2                           # the opening the beam comes up through (2.4 m)
WELL_Z = 0.25                          # the floor of the opening (an annulus round the intake hole)
HOLE_R = 0.9                           # the beam intake: a 1.8 m hole through the floor and the bottom face
TT_RI, TT_RO, TT_TOP = 1.44, 1.80, 1.30   # the turntable (inner and outer radius, top)
SEG = 48


def drum(b):
    """The static base drum (part frame, Z up): flange, panelled wall with ribs and vents, lip, the top annulus with a
    groove for the glow ring round the opening, the opening's wall and its floor: an annulus with a glow groove round
    the beam intake, a 1.8 m hole (chamfered lips) straight through to the bottom face, which is an annulus too."""
    prof = [(0.0, HOLE_R + 0.03), (0.0, DRUM_R), (0.10, DRUM_R), (0.10, WALL_R), (0.86, WALL_R), (0.86, DRUM_R),
            (0.96, DRUM_R), (DRUM_H, 1.835), (DRUM_H, 1.31), (0.95, 1.31), (0.95, 1.24), (DRUM_H, 1.24),
            (DRUM_H, OPEN_R), (WELL_Z, OPEN_R), (WELL_Z, 1.08), (WELL_Z - 0.025, 1.08), (WELL_Z - 0.025, 1.00),
            (WELL_Z, 1.00), (WELL_Z, HOLE_R + 0.06), (WELL_Z - 0.06, HOLE_R), (0.03, HOLE_R), (0.0, HOLE_R + 0.03)]
    names = ['hulldark', 'trim', 'hulldark', 'panel', 'hulldark', 'trim', 'trim', 'hull', 'recess', 'recess', 'recess',
             'trim', 'hulldark', 'recess', 'recess', 'recess', 'recess', 'steel', 'trim', 'hulldark', 'trim']
    zlathe(b, prof, SEG, 'hull', names=names)
    for k in range(12):                                   # ribs between the bays
        phi = 15 + 30 * k
        oblk(b, radial(phi), (-0.065, WALL_R - 0.04, 0.095), (0.065, DRUM_R - 0.004, 0.865), 'hulllight', 0.02, 'hulldark')
        K.bolt(b, radial(phi) @ Vector((0, DRUM_R - 0.004, 0.2)), radial(phi).to_3x3() @ Vector((0, 1, 0)), 0.022, 0.016)
        K.bolt(b, radial(phi) @ Vector((0, DRUM_R - 0.004, 0.76)), radial(phi).to_3x3() @ Vector((0, 1, 0)), 0.022, 0.016)
    for k in range(12):                                   # bays: vents, hazard bands, the plate (facing -Y)
        phi = 30 * k
        if phi == 270: continue
        M = radial(phi); out = M.to_3x3() @ Vector((0, 1, 0))
        if k % 2 == 0:
            oblk(b, M, (-0.3, WALL_R - 0.05, 0.22), (0.3, WALL_R + 0.035, 0.74), 'hulldark', 0.015, special=[(out, 'vent')])
        else:
            oblk(b, M, (-0.34, WALL_R - 0.05, 0.40), (0.34, WALL_R + 0.02, 0.56), 'hulldark', 0.0, special=[(out, 'stripe')])
    for k in range(16):                                   # flange bolts
        a = 2 * math.pi * (k + 0.5) / 16
        K.bolt(b, (1.84 * math.cos(a), 1.84 * math.sin(a), 0.10), (0, 0, 1), 0.025, 0.018)


def drum_plate(b, size=(0.78, 0.34), z=(0.33, 0.67)):
    """The code plate on the drum's -Y bay (Blender -Y = KSP -Z)."""
    M = radial(270); out = Vector((0, -1, 0))
    w = size[0] / 2
    oblk(b, M, (-w - 0.03, WALL_R - 0.06, z[0] - 0.03), (w + 0.03, WALL_R + 0.03, z[1] + 0.03), 'hulldark', 0.012)
    oblk(b, M, (-w, WALL_R + 0.02, z[0]), (w, WALL_R + 0.04, z[1]), 'hulldark', special=[(out, 'plate')])
    for x in (-w + 0.035, w - 0.035):
        for zz in (z[0] + 0.035, z[1] - 0.035):
            K.bolt(b, M @ Vector((x, WALL_R + 0.04, zz)), out, 0.014, 0.01)


def drum_glow(g):
    """Glow group "base": the ring in the groove round the opening, the intake ring in the floor's groove round the
    hole, and a band round the hole's wall."""
    zlathe(g, [(0.975, 1.302), (0.975, 1.248)], SEG, 'glow')
    zlathe(g, [(WELL_Z - 0.023, 1.078), (WELL_Z - 0.023, 1.002)], SEG, 'glow')
    zlathe(g, [(WELL_Z - 0.075, HOLE_R - 0.002), (WELL_Z - 0.135, HOLE_R - 0.002)], SEG, 'glow')


def turntable(b):
    """The turntable on the drum (turns with yawTransform): a bearing ring, a band, a chamfered top with bolts."""
    prof = [(DRUM_H - 0.002, TT_RI), (DRUM_H - 0.002, 1.76), (1.05, 1.76), (1.05, TT_RO), (1.24, TT_RO), (TT_TOP, 1.74),
            (TT_TOP, TT_RI + 0.04), (1.26, TT_RI), (DRUM_H - 0.002, TT_RI)]
    names = ['recess', 'steel', 'hulldark', 'hull', 'trim', 'hulldark', 'trim', 'hulldark']
    zlathe(b, prof, SEG, 'hull', names=names)
    bolt_ring(b, (0, 0, TT_TOP), 1.62, 24, (0, 0, 1), 0.026, math.pi / 24)


def cheek(b, x0, x1, z_top, y_bot, y_top, pivot_z, hub_r, sgn, stripes=True):
    """A trunnion cheek on the turntable between x0 < x1 (mirrored by sgn), from TT_TOP to z_top, its (y, z) profile
    a chamfered trapezoid; a bearing hub on the outer face at pivot_z."""
    pol = [(-y_bot, TT_TOP - 0.01), (y_bot, TT_TOP - 0.01), (y_top, z_top - 0.18), (y_top - 0.18, z_top),
           (-y_top + 0.18, z_top), (-y_top, z_top - 0.18)]
    xa, xb = sorted((sgn * x0, sgn * x1))
    K.prism(b, pol, xa, xb, 'hull', 'panel', SWAP['x'], special=[((0, 0, 1), 'hulldark')])
    xo = sgn * x1
    # The bearing hub (outer face) and its bolts; the inner bearing ring.
    xlathe(b, [(0, 0), (0, hub_r), (0.06, hub_r), (0.09, hub_r - 0.04), (0.09, hub_r * 0.45), (0.14, hub_r * 0.4), (0.14, 0)]
           if sgn > 0 else [(0, 0), (0, hub_r * 0.4), (0.05, hub_r * 0.45), (0.05, hub_r - 0.04), (0.08, hub_r), (0.14, hub_r), (0.14, 0)],
           24, 'trim', c=(xo - 0.005 if sgn > 0 else xo - 0.135, 0, pivot_z),
           names=['hulldark', 'trim', 'trim', 'steel', 'steel', 'hulldark'] if sgn > 0 else
           ['hulldark', 'steel', 'steel', 'trim', 'trim', 'hulldark'])
    bolt_ring(b, (xo + sgn * 0.06, 0, pivot_z), hub_r * 0.72, 8, (sgn, 0, 0), 0.024, math.pi / 8, axis='x')
    xi = sgn * x0
    xlathe(b, [(0, 0), (0, hub_r * 0.9), (0.06, hub_r * 0.9), (0.06, 0)] if sgn < 0 else
           [(0, 0), (0, hub_r * 0.9), (0.06, hub_r * 0.9), (0.06, 0)], 24, 'steel',
           c=(xi - 0.05 if sgn > 0 else xi - 0.01, 0, pivot_z), names=['steel', 'steel', 'steel'])
    if stripes:                                           # hazard bands on the cheek's front and back faces
        for sy in (-1, 1):
            y = sy * (y_bot - 0.02)
            ya, yb = sorted((y, y + sy * 0.04))
            oblk(b, None, (min(xa, xb) + 0.04, ya, TT_TOP + 0.12), (max(xa, xb) - 0.04, yb, TT_TOP + 0.32), 'hulldark',
                 special=[((0, sy, 0), 'stripe')])


def cheek_plate(b, x1, sgn, z0, z1, w, ):
    """The code plate on a cheek's outer face (centred on y = 0, between z0 and z1)."""
    xa, xb = sorted((sgn * x1 - sgn * 0.01, sgn * (x1 + 0.012)))
    oblk(b, None, (xa, -w / 2, z0), (xb, w / 2, z1), 'hulldark', special=[((sgn, 0, 0), 'plate')])
    for y in (-w / 2 + 0.03, w / 2 - 0.03):
        for z in (z0 + 0.03, z1 - 0.03):
            K.bolt(b, (sgn * (x1 + 0.012), y, z), (sgn, 0, 0), 0.012, 0.009)


def sector_colliders(parent, r0, r1, z0, z1, n=8):
    """n convex sector hulls round an open middle (r0..r1, z0..z1), as SuperlaserShaft's bore colliders."""
    r1 = r1 / math.cos(math.pi / 16)
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        pts = [Vector((r * math.cos(a), r * math.sin(a), z)) for r in (r0, r1)
               for a in [a0 + (a1 - a0) * t / 4 for t in range(5)] for z in (z0, z1)]
        mulib.hull_collider(parent, pts, 'collider')


def base_collider(model):
    """The drum: sector hulls round the intake hole (the floor) and round the opening (the wall), so the beam's path
    up the axis stays open."""
    sector_colliders(model, HOLE_R, OPEN_R, 0.0, WELL_Z)
    sector_colliders(model, OPEN_R, DRUM_R, 0.0, DRUM_H)


def turntable_collider(yaw):
    sector_colliders(yaw, TT_RI, TT_RO, DRUM_H, TT_TOP)
