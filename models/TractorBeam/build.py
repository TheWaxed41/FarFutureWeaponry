"""Tractor Beam: an emitter dish on an industrial yoke turret, like a tracking-radar pedestal. "We took the gravitolium
out of a Repulsor Beam, ran it backwards and spread it into a nice friendly cone."

- Static ("base"): a round (24-sided) armoured base plate, a broad yellow-and-black hazard band round its side, a
  chamfered deck, six bolted armour clamps over its edge, bolts sunk in the deck, a bolted bearing race round the
  turntable.
- "yawTransform" (empty at the origin, identity, turns about +Z), mesh "yoke": a 16-sided turntable drum (framed louvre
  vents, a lip), a safety-yellow box bridge across it (hazard plates on its front, a big BOBRIGH plate on its back, a
  bolted gunmetal deck plate, gussets) and two arms, each an I-beam (two yellow flanges, a web, an open channel front and
  back) closed by a solid bearing block with a round, faceted top. The yaw drive (gearbox and motor can) stands on the
  drum in front of the bridge. Each arm carries a bearing collar inside and a doubler plate outside; on the +X arm a
  bolted bearing hub and a TRACTOR plate; on the -X arm the pitch drive: a belt guard from the hub down to a motor can
  (cooling bands, terminal box), its cable run down the arm's rear channel into a junction box.
- "pitchTransform" (empty at (0, 0, PIVOT_Z) on the trunnion axis, child of yawTransform, identity; tilts about its
  local X, + lifts the front), mesh "dish": a 24-faceted dish: a yellow back shell with six gunmetal ribs, a dark
  finned housing with a stepped rear cap behind it, a dark rim with bolts, a dark bowl carrying twelve radial ribs and
  24 pale emitter panels in two rings, a stepped emitter boss at its centre; trunnion blocks and stubs on the rim at
  +-X; a power cable from the housing to the -X trunnion. Three prongs (chamfered section, armour plates on their
  outer faces, two field-coil collars and a tip collar each) rise from bolted lugs on the rim, curve forward and in,
  and run into a stepped, bolted lens collar on the beam axis.
- "lens" (empty at the pitch origin, child of pitchTransform), mesh "lensGlow": the glow group (pale blue, the config's
  140, 200, 255): the faceted lens in the collar, the prongs' glowing tips (from the tip collars into the lens collar)
  and the emitter core in the boss's frame.
- "fireTransform" (empty, identity, child of pitchTransform): on the axis, 3.7 cm in front of the lens's crown.
- Colliders: the base (static hull), the bridge and arms (boxes, yaw), the dish (hull, pitch).
Pitch range -10 to +85 deg (the config's); main() checks it: the pitching meshes against the yawing and static ones at
every degree (intersections and a 1 cm margin; the trunnion stubs, which run into the arms, are left out).

Run with tools/model.py TractorBeam. Writes model.mu, TractorBeam.png (+_NRM, _Emissive).
Axes (Blender): the part attaches by its base plate at the origin and stands out of the hull along +Z; the dish faces
+Y (Unity forward) at rest. Dish frame: angles round the beam axis are measured from +X towards +Z.
Texture (1024 x 1024): v 0-0.5 sixteen swatches (8 columns x 2 rows, see SW); u 0-0.5, v 0.5-0.75 the TRACTOR plate;
v 0.755-0.865 the BOBRIGH plate; v 0.875-0.995 the base's hazard band (round the base in u). Each flat face maps onto a
whole swatch, whose painted rim (worn edges, a bevel in the normal map) follows the face's outline. The emissive map
lights the 'glow' swatch only (white: ModuleFFWStateGlow multiplies it by its colour).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import mulib

# ---------------------------------------------------------------- sizes (m)
# Static base.
BASE_R, BAND_Z0, BAND_Z1 = 0.50, -0.01, 0.075     # the 24-gon plate (circumradius), its hazard band
DECK_R, DECK_Z = 0.47, 0.105                      # the deck (after the chamfer)
RACE_A0, RACE_A1, RACE_Z = 0.385, 0.43, 0.125     # the bearing race (16-gon apothems), its top
CLAMP_R0, CLAMP_R1, CLAMP_Z = 0.43, 0.512, 0.14   # the armour clamps over the edge
# Yaw.
DRUM_R, DRUM_Z0, DRUM_Z1 = 0.357, 0.10, 0.17      # the turntable drum (16-gon circumradius)
LIP_R, LIP_Z0, LIP_Z1 = 0.372, 0.165, 0.192
BR_X, BR_Y, BR_Z0, BR_Z1 = 0.78, 0.21, 0.18, 0.34  # the bridge
ARM_X0, ARM_X1, FL_T = 0.62, 0.76, 0.035          # the arms: inner and outer faces, flange thickness
ARM_Y, ARM_Z0 = 0.20, 0.30                        # the arms' half depth (and their round top's radius), bottom
PIVOT_Z = 0.95                                    # the trunnion axis
WEB_Y, FILL_Z = 0.14, 0.78                        # the web's half depth, where the solid bearing block starts
# Pitch (the dish frame: origin on the trunnion axis, beam axis +Y).
FY0, FYK = -0.17, 0.945                           # the bowl: y = FY0 + FYK r^2
DISH_R, RIM_Y = 0.55, 0.12
LUGS = (90, 210, 330)                             # the prongs (deg from +X towards +Z)
PRONG = ((0.515, 0.12), (0.53, 0.30), (0.37, 0.45), (0.15, 0.43))   # a prong's centreline (r, y), a Bezier
PR_W, PR_H = (0.06, 0.045), (0.07, 0.052)         # its section (across, in its plane) at the root and the tip
COILS = (0.17, 0.32)                              # coil collars (arc length); the tip collar at L - TIP_C
TIP_C, COL_L = 0.105, 0.05
LENS_Y0, LENS_Y1 = 0.38, 0.46                     # the lens collar
FIRE_Y = 0.525
PITCH = (-10, 85)                                 # the config's minPitch, maxPitch
LENS = np.array([140, 200, 255]) / 255

SW = {'yellow': 0, 'yellowdark': 1, 'gun': 2, 'gunlight': 3, 'gundark': 4, 'plate': 5, 'recess': 6, 'glow': 7,
      'bolt': 8, 'dish': 9, 'base': 10, 'steel': 11, 'cable': 12, 'hazard': 13, 'coil': 14, 'bowl': 15}


def FY(r): return FY0 + FYK * r * r

# ---------------------------------------------------------------- atlas regions and faces

def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for k, i in SW.items()}
REG['stencil'] = (0.005, 0.505, 0.495, 0.745)
REG['stencil2'] = (0.005, 0.757, 0.995, 0.863)
REG['band'] = (0.005, 0.877, 0.995, 0.993)


def mid(name):
    r = REG[name]; return ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)


def newell(pts):
    n = Vector()
    for i, p in enumerate(pts):
        q = pts[(i + 1) % len(pts)]
        n += Vector(((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y)))
    return n.normalized()


def frame_for(n):
    up = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((0, 1, 0))
    v = (up - n * up.dot(n)).normalized()
    return v.cross(n), v                         # (u to the viewer's right, v up, seen looking at the face)


def F(b, pts, name, outward, bounds=None, frame=None):
    """A face through pts (flipped to face `outward`), mapped onto the whole of region `name` by projecting bounds
    (default its own points) onto the face's plane."""
    pts = [Vector(p) for p in pts]
    n = newell(pts)
    if n.dot(Vector(outward)) < 0: pts.reverse(); n = -n
    fu, fv = frame or frame_for(n)
    bp = [Vector(p) for p in (bounds or pts)]
    us = [p.dot(fu) for p in bp]; vs = [p.dot(fv) for p in bp]
    u0, u1, v0, v1 = min(us), max(us), min(vs), max(vs)
    r = REG[name]
    uvs = [(r[0] + (r[2] - r[0]) * (p.dot(fu) - u0) / max(u1 - u0, 1e-6), r[1] + (r[3] - r[1]) * (p.dot(fv) - v0) / max(v1 - v0, 1e-6)) for p in pts]
    return b.face([b.v(p) for p in pts], uvs, False, n)


def poly(b, pts, name, outward, frame=None):
    """A convex polygon: one face up to quads, else a fan from its centre (all mapped over the whole polygon)."""
    pts = [Vector(p) for p in pts]
    if len(pts) <= 4: return F(b, pts, name, outward, frame=frame)
    c = sum(pts, Vector()) / len(pts)
    for i in range(len(pts)):
        F(b, [c, pts[i], pts[(i + 1) % len(pts)]], name, outward, pts, frame)


def chain(b, rings, name, capname=None, special=(), caps=True):
    """A closed convex solid through a chain of rings of points (same count and order): side quads between
    neighbouring rings, caps on the first and last. special: [(direction, region)]: faces whose normal is within
    ~25 deg of direction use that region."""
    rings = [[Vector(p) for p in r] for r in rings]
    n = len(rings[0])
    cs = [sum(r, Vector()) / n for r in rings]
    def pick(n_, default):
        for d, reg in special:
            if n_.dot(Vector(d).normalized()) > 0.9: return reg
        return default
    for L in range(len(rings) - 1):
        c = (cs[L] + cs[L + 1]) / 2
        for i in range(n):
            q = [rings[L][i], rings[L][(i + 1) % n], rings[L + 1][(i + 1) % n], rings[L + 1][i]]
            nn = newell(q)
            if nn.dot(sum(q, Vector()) / 4 - c) < 0: nn = -nn
            F(b, q, pick(nn, name), nn)
    if caps:
        for ring, c, o in ((rings[0], cs[0], cs[1]), (rings[-1], cs[-1], cs[-2])):
            out = c - o
            nn = newell(ring)
            if nn.dot(out) < 0: nn = -nn
            poly(b, ring, pick(nn, capname or name), nn)


def loft(b, r0, r1, name, capname=None, special=()):
    chain(b, [r0, r1], name, capname, special)


def cham(x0, x1, z0, z1, c):
    c = min(c, 0.4 * min(x1 - x0, z1 - z0))
    if c <= 0: return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
    return [(x0 + c, z0), (x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c)]


def prism(b, pol, y0, y1, name, capname=None, M=None, special=()):
    """A prism along Y through the polygon pol [(x, z)] from y0 to y1 (M: then transformed)."""
    M = M or Matrix.Identity(4)
    loft(b, [M @ Vector((x, y0, z)) for x, z in pol], [M @ Vector((x, y1, z)) for x, z in pol], name, capname, special)


def blk(b, lo, hi, name, ch=0.0, capname=None, special=()):
    """A box from lo to hi, its edges along Y chamfered by ch."""
    prism(b, cham(lo[0], hi[0], lo[2], hi[2], ch), lo[1], hi[1], name, capname, None, special)


def xblk(b, lo, hi, name, ch=0.0, capname=None, special=()):
    """A box from lo to hi, its edges along X chamfered by ch."""
    pol = cham(lo[1], hi[1], lo[2], hi[2], ch)
    loft(b, [Vector((lo[0], y, z)) for y, z in pol], [Vector((hi[0], y, z)) for y, z in pol], name, capname, special)


def zblk(b, lo, hi, name, ch=0.0, capname=None, special=()):
    """A box from lo to hi, its edges along Z chamfered by ch."""
    pol = cham(lo[0], hi[0], lo[1], hi[1], ch)
    loft(b, [Vector((x, y, lo[2])) for x, y in pol], [Vector((x, y, hi[2])) for x, y in pol], name, capname, special)


def obox(b, c, u, v, w, ur, vr, wr, name, ch=0.0, capname=None, special=()):
    """A box in the frame (u, v, w) at c: u in ur, v in vr, w in wr (its edges along v chamfered by ch)."""
    c, u, v, w = Vector(c), Vector(u), Vector(v), Vector(w)
    pol = cham(ur[0], ur[1], wr[0], wr[1], ch)
    loft(b, [c + u * x + v * vr[0] + w * z for x, z in pol], [c + u * x + v * vr[1] + w * z for x, z in pol], name,
         capname, special)


def basis(axis):
    a = Vector(axis).normalized()
    u = Vector((1, 0, 0)) if abs(a.x) < 0.9 else Vector((0, 1, 0))
    u = (u - a * u.dot(a)).normalized()
    return a, u, a.cross(u)


def stack(b, prof, n, names, c=(0, 0, 0), axis=(0, 1, 0), uv=None, rot=None, caps=(None, None), closed=False):
    """A faceted body of revolution: prof [(h, r)] (r: circumradius at the n vertices, h along axis through c),
    segment i named names[i] (or one name for all); caps: region names for the first and last ring (None: open);
    closed: the profile is a loop (a ring section). Faces get their outward side from the profile: walking along it,
    the outside is to the (-dr, +dh) side."""
    c = Vector(c)
    if uv: a = Vector(axis); u, v = Vector(uv[0]), Vector(uv[1])
    else: a, u, v = basis(axis)
    rot = math.pi / n if rot is None else rot
    ang = [rot + 2 * math.pi * k / n for k in range(n)]
    def P(h, r, t): return c + a * h + (u * math.cos(t) + v * math.sin(t)) * r
    m = len(prof)
    segs = range(m if closed else m - 1)
    for i in segs:
        (h0, r0), (h1, r1) = prof[i], prof[(i + 1) % m]
        nm = names if isinstance(names, str) else names[i]
        for k in range(n):
            t0, t1 = ang[k], ang[(k + 1) % n]
            tm = (t0 + t1) / 2 + (math.pi if k == n - 1 and t1 < t0 else 0)
            er = u * math.cos(tm) + v * math.sin(tm)
            out = a * (-(r1 - r0)) + er * (h1 - h0)
            if r0 < 1e-6: q = [P(h0, 0, 0), P(h1, r1, t1), P(h1, r1, t0)]
            elif r1 < 1e-6: q = [P(h0, r0, t0), P(h0, r0, t1), P(h1, 0, 0)]
            else: q = [P(h0, r0, t0), P(h0, r0, t1), P(h1, r1, t1), P(h1, r1, t0)]
            F(b, q, nm, out)
    if not closed:
        for (h, r), nm, sg in ((prof[0], caps[0], -1), (prof[-1], caps[1], 1)):
            if nm and r > 1e-6:
                poly(b, [P(h, r, t) for t in ang], nm, a * sg * (1 if (prof[-1][0] - prof[0][0]) >= 0 else -1))


def nprism(b, c, axis, r, h0, h1, n, name, capname=None, rot=None, uv=None):
    """An n-sided prism of circumradius r along the unit axis through c, from c + axis h0 to c + axis h1."""
    stack(b, [(h0, r), (h1, r)], n, name, c, axis, uv, rot, (capname or name, capname or name))


def ap(a, n): return a / math.cos(math.pi / n)        # circumradius from apothem


def bolt(b, c, normal, r=0.016, h=0.013, sink=0.003):
    """A hex bolt head standing on a surface at c (sunk 3 mm into it), facing normal."""
    nprism(b, c, normal, r, -sink, h, 6, 'bolt')


def hull2d(pts):
    pts = sorted(set(pts))
    def half(seq):
        out = []
        for p in seq:
            while len(out) >= 2 and (out[-1][0] - out[-2][0]) * (p[1] - out[-2][1]) - (out[-1][1] - out[-2][1]) * (p[0] - out[-2][0]) <= 0:
                out.pop()
            out.append(p)
        return out
    lo, hi = half(pts), half(reversed(pts))
    return lo[:-1] + hi[:-1]


def spline(pts, k=6):
    """A Catmull-Rom curve through pts, k points per span."""
    pts = [Vector(p) for p in pts]
    ext = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
    out = []
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1], ext[i], ext[i + 1], ext[i + 2]
        for j in range(k):
            t = j / k
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(pts[-1])
    return out


def cable(b, pts, r=0.022, sides=8, name='cable'):
    """A cable along a polyline (both ends buried in glands or boxes): rings carried along without twist."""
    n = len(pts)
    tang = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    up = Vector((0, 0, 1)) if abs(tang[0].z) < 0.9 else Vector((1, 0, 0))
    nrm = tang[0].cross(up).normalized()
    rings = []
    for i in range(n):
        if i: nrm = (nrm - tang[i] * nrm.dot(tang[i])).normalized()
        bi = tang[i].cross(nrm)
        rings.append([pts[i] + (nrm * math.cos(2 * math.pi * k / sides) + bi * math.sin(2 * math.pi * k / sides)) * r for k in range(sides)])
    rr = REG[name]
    L = [0.0]
    for i in range(1, n): L.append(L[-1] + (pts[i] - pts[i - 1]).length)
    for i in range(n - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            uv = [(rr[0] + (rr[2] - rr[0]) * k / sides, rr[1] + (rr[3] - rr[1]) * L[i] / L[-1]),
                  (rr[0] + (rr[2] - rr[0]) * (k + 1) / sides, rr[1] + (rr[3] - rr[1]) * L[i] / L[-1]),
                  (rr[0] + (rr[2] - rr[0]) * (k + 1) / sides, rr[1] + (rr[3] - rr[1]) * L[i + 1] / L[-1]),
                  (rr[0] + (rr[2] - rr[0]) * k / sides, rr[1] + (rr[3] - rr[1]) * L[i + 1] / L[-1])]
            b.face([b.v(p) for p in q], uv, True, sum(q, Vector()) / 4 - (pts[i] + pts[i + 1]) / 2)
    for ring, p, t in ((rings[0], pts[0], -tang[0]), (rings[-1], pts[-1], tang[-1])):
        poly(b, ring, name, t)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, 41); fine = mulib.value_noise(N, N, 160, 42)
    METAL = np.array((0.5, 0.5, 0.51))
    BLACK = np.array((0.06, 0.06, 0.065))
    YEL = (0.88, 0.66, 0.09)
    # Swatches: base colour, rim factor along the face edges (wear > 1, grime < 1), gloss; paint: worn edges show metal.
    spec = {'yellow': (YEL, 1.0, 0.45), 'yellowdark': ((0.72, 0.53, 0.07), 1.0, 0.42),
            'gun': ((0.37, 0.38, 0.41), 1.35, 0.45), 'gunlight': ((0.47, 0.48, 0.51), 1.28, 0.45),
            'gundark': ((0.26, 0.27, 0.29), 1.5, 0.4), 'plate': ((0.42, 0.43, 0.46), 1.3, 0.5),
            'recess': ((0.05, 0.052, 0.058), 1.0, 0.15), 'glow': ((0.72, 0.86, 1.0), 1.0, 0.9),
            'bolt': ((0.53, 0.54, 0.57), 1.2, 0.6), 'dish': ((0.63, 0.67, 0.72), 1.2, 0.65),
            'base': ((0.30, 0.31, 0.33), 1.4, 0.4), 'steel': ((0.62, 0.64, 0.67), 1.15, 0.7),
            'cable': ((0.09, 0.09, 0.10), 1.6, 0.3), 'hazard': (YEL, 0.9, 0.45),
            'coil': ((0.33, 0.35, 0.40), 1.35, 0.55), 'bowl': ((0.25, 0.26, 0.28), 1.5, 0.4)}
    paint = ('yellow', 'yellowdark', 'hazard')
    for nm, (c, rim, g) in spec.items():
        i = SW[nm]; cc, rr = i % 8, i // 8
        x0, x1, y0, y1 = cc * N // 8, (cc + 1) * N // 8, rr * N // 4, (rr + 1) * N // 4
        r = REG[nm]
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = np.clip(((xx + 0.5) / N - r[0]) / (r[2] - r[0]), 0, 1); t = np.clip(((yy + 0.5) / N - r[1]) / (r[3] - r[1]), 0, 1)
        d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
        edge = np.clip(1 - d / 0.08, 0, 1) ** 1.5
        wear = np.clip(edge * (0.6 + 0.8 * fine[y0:y1, x0:x1]), 0, 1)
        col = np.array(c) * (0.9 + 0.14 * grain[y0:y1, x0:x1, None]) * (0.96 + 0.06 * t[..., None])
        if nm == 'hazard':                       # broad diagonal yellow/black stripes
            col[((s * 4 + t * 1.0) % 1.0) < 0.5] = BLACK
        if nm in paint:
            chip = np.clip((wear - 0.45) * 2.2, 0, 1)[..., None]
            col = col * (1 - chip) + METAL * chip
        else:
            col = col * (1 + (rim - 1) * wear[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g * (1 + 0.3 * edge)
        hg[y0:y1, x0:x1] = np.clip(d / 0.08, 0, 1) * 3 + grain[y0:y1, x0:x1] * 0.5
        if nm == 'glow':
            em[y0:y1, x0:x1] = np.array((0.9, 0.95, 1.0)) * (0.85 + 0.15 * (1 - edge))[..., None]
    alb[N // 2:] = spec['gun'][0]
    # The TRACTOR plate (u 0-0.5, v 0.5-0.75): light grey with a worn rim, the name in charcoal, a yellow bar under it.
    H, Q = N // 2, N // 4
    def plate(rows, cols, text, x0, ymid, cx, cy, bar):
        h, w = rows.stop - rows.start, cols.stop - cols.start
        yy, xx = np.mgrid[0:h, 0:w]
        s = (xx + 0.5) / w; t = (yy + 0.5) / h
        ar = w / h
        d = np.minimum(np.minimum(s, 1 - s) * ar, np.minimum(t, 1 - t))
        edge = np.clip(1 - d / 0.08, 0, 1) ** 1.5
        st = np.zeros((h, w, 3), np.float32)
        st[:] = np.array(spec['plate'][0]) * (0.92 + 0.12 * grain[rows, cols, None])
        st *= (1 + 0.3 * edge * (0.6 + 0.8 * fine[rows, cols]))[..., None]
        mulib.stencil(st, text, x0, ymid, cx, cy, (0.08, 0.08, 0.09))
        if bar: st[bar[0]:bar[1], bar[2]:bar[3]] = np.array(YEL) * 0.95
        alb[rows, cols] = st; gl[rows, cols] = 0.5
        hg[rows, cols] = np.clip(d / 0.08, 0, 1) * 3
    plate(slice(H, H + Q), slice(0, H), 'TRACTOR', 50, 150, 10, 14, (40, 62, 50, H - 50))
    plate(slice(int(0.755 * N), int(0.865 * N)), slice(0, N), 'BOBRIGH', 238, 58, 13, 10.5, None)
    # The hazard band (v 0.875-1): twelve yellow and twelve black stripes round the base; worn along its top and bottom.
    y0 = int(0.875 * N)
    r = REG['band']
    yy, xx = np.mgrid[y0:N, 0:N]
    s = np.clip(((xx + 0.5) / N - r[0]) / (r[2] - r[0]), 0, 1); t = np.clip(((yy + 0.5) / N - r[1]) / (r[3] - r[1]), 0, 1)
    d = np.minimum(t, 1 - t)
    edge = np.clip(1 - d / 0.12, 0, 1) ** 1.5
    col = np.where((((s * 12 + t * 0.55) % 1) < 0.5)[..., None], np.array(YEL), BLACK) * (0.92 + 0.12 * grain[y0:, :, None])
    chip = np.clip((edge * (0.6 + 0.8 * fine[y0:, :]) - 0.45) * 2.2, 0, 1)[..., None]
    alb[y0:] = col * (1 - chip) + METAL * chip; gl[y0:] = 0.45
    hg[y0:] = np.clip(d / 0.12, 0, 1) * 3 + grain[y0:] * 0.5
    main = mulib.save_png('TractorBeam', np.clip(alb, 0, 1), out, alpha=np.clip(gl, 0, 1))
    nrm = mulib.save_png('TractorBeam_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('TractorBeam_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- static base

def base():
    b = mulib.Builder()
    n = 24
    th = [2 * math.pi * (k + 0.5) / n for k in range(n)]           # (facet centres at multiples of 15 deg)
    def ring(r, z): return [Vector((r * math.cos(t), r * math.sin(t), z)) for t in th]
    r0, r1, r2 = ring(BASE_R, BAND_Z0), ring(BASE_R, BAND_Z1), ring(DECK_R, DECK_Z)
    rb = REG['band']
    for k in range(n):
        k2 = (k + 1) % n
        u0 = rb[0] + (rb[2] - rb[0]) * k / n; u1 = rb[0] + (rb[2] - rb[0]) * (k + 1) / n
        q = [r0[k], r0[k2], r1[k2], r1[k]]
        b.face([b.v(p) for p in q], [(u0, rb[1]), (u1, rb[1]), (u1, rb[3]), (u0, rb[3])], False,
               Vector((math.cos(th[k] + math.pi / n), math.sin(th[k] + math.pi / n), 0)))
    chain(b, [r1, r2], 'gun', caps=False)
    poly(b, r2, 'base', (0, 0, 1))
    poly(b, r0, 'gundark', (0, 0, -1))
    # The bearing race round the drum (16 slabs), bolted.
    stack(b, [(DECK_Z - 0.005, ap(RACE_A0, 16)), (DECK_Z - 0.005, ap(RACE_A1, 16)), (RACE_Z, ap(RACE_A1, 16)),
              (RACE_Z, ap(RACE_A0, 16))], 16, ['gunlight', 'gunlight', 'gun', 'gundark'], axis=(0, 0, 1),
          uv=((1, 0, 0), (0, 1, 0)), closed=True)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        bolt(b, (0.4075 * math.cos(a), 0.4075 * math.sin(a), RACE_Z), (0, 0, 1), 0.013, 0.011)
    # Six armour clamps over the edge (on facet centres), a bolt on each; bolts sunk in the deck between them.
    for k in range(6):
        a = math.radians(30 + 60 * k)
        rad = Vector((math.cos(a), math.sin(a), 0)); tan = Vector((-math.sin(a), math.cos(a), 0))
        pol = [(CLAMP_R0, 0.05), (CLAMP_R1, 0.05), (CLAMP_R1, CLAMP_Z - 0.03), (CLAMP_R1 - 0.03, CLAMP_Z), (CLAMP_R0, CLAMP_Z)]
        loft(b, [rad * x + tan * -0.055 + Vector((0, 0, z)) for x, z in pol], [rad * x + tan * 0.055 + Vector((0, 0, z)) for x, z in pol],
             'gundark', None, [((0, 0, 1), 'gun')])
        bolt(b, rad * 0.457 + Vector((0, 0, CLAMP_Z)), (0, 0, 1))
        a2 = math.radians(60 * k)
        bolt(b, (0.448 * math.cos(a2), 0.448 * math.sin(a2), DECK_Z), (0, 0, 1), 0.015, 0.011)
    return b

# ---------------------------------------------------------------- yaw: drum, bridge, arms, drives

def arm_profile(r, z0, zc):
    """An arm's outline (y, z): flat bottom at z0, straight sides, a round top of radius r (9 facets) round zc."""
    return [(-r, z0), (r, z0)] + [(r * math.cos(math.pi * k / 8), zc + r * math.sin(math.pi * k / 8)) for k in range(9)]


def xprism(b, pol, x0, x1, name, capname=None, special=()):
    loft(b, [Vector((x0, y, z)) for y, z in pol], [Vector((x1, y, z)) for y, z in pol], name, capname, special)


def yoke():
    b = mulib.Builder()
    # The drum: 16 sides, a lip; framed louvre vents on every other face.
    nprism(b, (0, 0, 0), (0, 0, 1), DRUM_R, DRUM_Z0, DRUM_Z1, 16, 'gundark', 'gun')
    nprism(b, (0, 0, 0), (0, 0, 1), LIP_R, LIP_Z0, LIP_Z1, 16, 'gunlight', 'gun')
    da = DRUM_R * math.cos(math.pi / 16)
    for k in range(8):
        a = 2 * math.pi * k / 8 + math.pi / 8
        rad = Vector((math.cos(a), math.sin(a), 0)); tan = Vector((-math.sin(a), math.cos(a), 0)); Z = Vector((0, 0, 1))
        obox(b, (0, 0, 0), rad, tan, Z, (da - 0.004, da + 0.005), (-0.05, 0.05), (0.112, 0.153), 'recess')
        for t in (-0.062, 0.062):
            obox(b, (0, 0, 0), rad, tan, Z, (da - 0.004, da + 0.017), (t - 0.012, t + 0.012), (0.106, 0.16), 'gun', 0.004)
        for z in (0.124, 0.141):
            obox(b, (0, 0, 0), rad, tan, Z, (da - 0.002, da + 0.011), (-0.046, 0.046), (z - 0.005, z + 0.005), 'gundark')
    # The bridge, its deck plate, hazard plates in front, the BOBRIGH plate behind.
    xblk(b, (-BR_X, -BR_Y, BR_Z0), (BR_X, BR_Y, BR_Z1), 'yellow', 0.03, 'yellowdark')
    zblk(b, (-0.48, -0.165, BR_Z1 - 0.005), (0.48, 0.165, BR_Z1 + 0.012), 'gun', 0.012, 'gunlight')
    for x in (-0.42, 0.42):
        for y in (-0.11, 0.11):
            bolt(b, (x, y, BR_Z1 + 0.012), (0, 0, 1), 0.015, 0.012)
    for s in (-1, 1):
        xa, xb = sorted((s * 0.14, s * 0.60))
        blk(b, (xa, BR_Y - 0.005, 0.215), (xb, BR_Y + 0.012, 0.305), 'gundark', 0.006, None, [((0, 1, 0), 'hazard')])
    blk(b, (-0.45, -BR_Y - 0.012, 0.212), (0.45, -BR_Y + 0.005, 0.308), 'gundark', 0.006, None, [((0, -1, 0), 'stencil2')])
    for x in (-0.475, 0.475):
        for z in (0.235, 0.285):
            bolt(b, (x, -BR_Y, z), (0, -1, 0), 0.012, 0.01)
    # The yaw drive in front of the bridge: a gearbox on the drum, a motor can on it.
    zblk(b, (-0.11, BR_Y - 0.01, BR_Z0), (0.11, 0.31, 0.27), 'gun', 0.015, 'gunlight')
    nprism(b, (0, 0.255, 0), (0, 0, 1), 0.062, 0.265, 0.35, 8, 'gundark', 'gun')
    nprism(b, (0, 0.255, 0), (0, 0, 1), 0.068, 0.29, 0.312, 8, 'coil', 'gunlight')
    nprism(b, (0, 0.255, 0), (0, 0, 1), 0.044, 0.345, 0.362, 8, 'gun', 'gunlight')
    for x in (-0.085, 0.085):
        for y in (0.228, 0.29):
            bolt(b, (x, y, 0.27), (0, 0, 1), 0.013, 0.011)
    # The arms: I-beams (two flanges, a web) closed by a solid bearing block at the top.
    for s in (-1, 1):
        def X(a, c): return sorted((s * a, s * c))
        for x0, x1 in ((ARM_X0, ARM_X0 + FL_T), (ARM_X1 - FL_T, ARM_X1)):
            xa, xb = X(x0, x1)
            xprism(b, arm_profile(ARM_Y, ARM_Z0, PIVOT_Z), xa, xb, 'yellow')
        xa, xb = X(ARM_X0 + FL_T - 0.005, ARM_X1 - FL_T + 0.005)
        xprism(b, arm_profile(ARM_Y - 0.012, FILL_Z, PIVOT_Z), xa, xb, 'yellowdark')
        xblk(b, (xa, -WEB_Y, ARM_Z0), (xb, WEB_Y, FILL_Z + 0.01), 'yellowdark')
        # gussets on the bridge inside the arm
        for y in (-0.11, 0.11):
            tri = [(s * (ARM_X0 + 0.005), BR_Z1 - 0.005), (s * 0.50, BR_Z1 - 0.005), (s * (ARM_X0 + 0.005), 0.47)]
            loft(b, [(x, y - 0.022, z) for x, z in tri], [(x, y + 0.022, z) for x, z in tri], 'yellowdark')
        # bolts along the arm's foot (outer flange)
        for y in (-0.12, 0.0, 0.12):
            bolt(b, (s * ARM_X1, y, 0.38), (s, 0, 0), 0.016, 0.013)
        # the bearing collar inside, the doubler plate outside
        c = Vector((0, 0, PIVOT_Z))
        nprism(b, c, (s, 0, 0), 0.12, ARM_X0 - 0.02, ARM_X0 + 0.005, 12, 'gun', 'gunlight')
        nprism(b, c, (s, 0, 0), 0.178, ARM_X1 - 0.005, ARM_X1 + 0.015, 12, 'gunlight', 'gun')
    c = Vector((0, 0, PIVOT_Z))
    # +X: the bearing hub (bolted, capped) and the TRACTOR plate under it.
    o = ARM_X1 + 0.015
    nprism(b, c, (1, 0, 0), 0.135, o - 0.005, o + 0.055, 12, 'gundark', 'gun')
    nprism(b, c, (1, 0, 0), 0.085, o + 0.05, o + 0.085, 8, 'gun', 'gunlight')
    for k in range(6):
        a = 2 * math.pi * k / 6
        bolt(b, c + Vector((o + 0.055, 0.11 * math.cos(a), 0.11 * math.sin(a))), (1, 0, 0), 0.014, 0.011)
    blk(b, (ARM_X1 - 0.005, -0.17, 0.47), (ARM_X1 + 0.012, 0.17, 0.64), 'gundark', 0.008, None, [((1, 0, 0), 'stencil')])
    for y in (-0.15, 0.15):
        for z in (0.49, 0.62):
            bolt(b, (ARM_X1 + 0.012, y, z), (1, 0, 0), 0.011, 0.009)
    # -X: the pitch drive: a belt guard from the hub down to the motor, the motor can (bands, end cap, terminal box).
    MY, MZ = -0.03, 0.62
    pts = [(0.15 * math.cos(2 * math.pi * k / 24), PIVOT_Z + 0.15 * math.sin(2 * math.pi * k / 24)) for k in range(24)]
    pts += [(MY + 0.105 * math.cos(2 * math.pi * k / 24), MZ + 0.105 * math.sin(2 * math.pi * k / 24)) for k in range(24)]
    g0 = -(ARM_X1 + 0.01)
    xprism(b, hull2d([(round(y, 6), round(z, 6)) for y, z in pts]), g0 - 0.05, g0, 'gun', 'gunlight')
    g1 = g0 - 0.05
    nprism(b, c, (-1, 0, 0), 0.12, -g1 - 0.005, -g1 + 0.04, 12, 'gundark', 'gun')
    nprism(b, c, (-1, 0, 0), 0.075, -g1 + 0.035, -g1 + 0.065, 8, 'gun', 'gunlight')
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        bolt(b, c + Vector((g1 - 0.04, 0.098 * math.cos(a), 0.098 * math.sin(a))), (-1, 0, 0), 0.013, 0.01)
    mc = Vector((0, MY, MZ))
    nprism(b, mc, (-1, 0, 0), 0.082, -g1 - 0.005, -g1 + 0.115, 8, 'gundark', 'gun', uv=((0, 1, 0), (0, 0, 1)))
    for h in (0.02, 0.07):
        nprism(b, mc, (-1, 0, 0), 0.09, -g1 + h, -g1 + h + 0.024, 8, 'coil', 'gunlight', uv=((0, 1, 0), (0, 0, 1)))
    nprism(b, mc, (-1, 0, 0), 0.056, -g1 + 0.11, -g1 + 0.135, 8, 'gun', 'gunlight', uv=((0, 1, 0), (0, 0, 1)))
    tx = g1 - 0.06
    blk(b, (tx - 0.035, MY - 0.115, MZ - 0.045), (tx + 0.035, MY - 0.045, MZ + 0.045), 'gun', 0.01)
    gl = Vector((tx, MY - 0.115, MZ))
    nprism(b, gl, (0, -1, 0), 0.03, -0.005, 0.02, 8, 'gunlight', 'gun')
    # its cable: out of the terminal box, behind the outer flange, down the arm's rear channel into a junction box
    cx = -(ARM_X0 + ARM_X1) / 2
    path = spline([gl + Vector((0, 0.01, 0)), gl + Vector((0, -0.07, -0.005)), Vector((tx + 0.06, -0.27, MZ - 0.04)),
                   Vector((cx - 0.04, -0.265, 0.53)), Vector((cx, -0.215, 0.475)), Vector((cx, -0.172, 0.42)),
                   Vector((cx, -0.172, 0.36))], 5)
    cable(b, path)
    xblk(b, (cx - 0.03, -BR_Y - 0.005, BR_Z1 - 0.01), (cx + 0.03, -WEB_Y + 0.005, 0.40), 'gun', 0.008, 'gunlight')
    return b

# ---------------------------------------------------------------- pitch: the dish (beam axis +Y)

DX, DZ = Vector((1, 0, 0)), Vector((0, 0, 1))
DUV = (DX, DZ)


def er(a): return Vector((math.cos(a), 0, math.sin(a)))
def et(a): return Vector((-math.sin(a), 0, math.cos(a)))
def DP(r, y, a): return er(a) * r + Vector((0, y, 0))


class Prong:
    """A prong's centreline by arc length: at(s) -> (point, tangent, side, up, w, h); side is tangential (across the
    prong's plane), up in the plane, away from the curve's inside."""
    def __init__(self, a):
        c = [DP(r, y, math.radians(a)) for r, y in PRONG]
        n = 300
        self.pts = mulib.bezier(c[0], c[1], c[2], c[3], n)
        self.s = [0.0]
        for i in range(1, n + 1): self.s.append(self.s[-1] + (self.pts[i] - self.pts[i - 1]).length)
        self.L = self.s[-1]
        self.side = et(math.radians(a))
        t0 = (self.pts[1] - self.pts[0]).normalized()
        self.sg = 1 if t0.cross(self.side).dot(er(math.radians(a))) > 0 else -1

    def at(self, s):
        s = min(max(s, 0), self.L)
        i = 1
        while i < len(self.s) - 1 and self.s[i] < s: i += 1
        f = (s - self.s[i - 1]) / max(self.s[i] - self.s[i - 1], 1e-9)
        p = self.pts[i - 1].lerp(self.pts[i], f)
        t = (self.pts[i] - self.pts[i - 1]).normalized()
        up = t.cross(self.side) * self.sg
        k = s / self.L
        return p, t, self.side, up, PR_W[0] + (PR_W[1] - PR_W[0]) * k, PR_H[0] + (PR_H[1] - PR_H[0]) * k

    def matrix(self, s):
        """Local (x = side, y = tangent, z = up) -> dish frame at arc length s."""
        p, t, sd, up, w, h = self.at(s)
        return Matrix(((sd.x, t.x, up.x, p.x), (sd.y, t.y, up.y, p.y), (sd.z, t.z, up.z, p.z), (0, 0, 0, 1)))


def prong_section(w, h): return cham(-w / 2, w / 2, -h / 2, h / 2, 0.22 * min(w, h))


def sweep(b, pr, s0, s1, outline, name, n=None, scale=1.0):
    """A solid along the prong from s0 to s1 through outline(w, h) [(side, up)]; long faces mapped along their
    length onto the whole region."""
    n = n or max(2, int(math.ceil((s1 - s0) / 0.04)))
    rings = []
    for i in range(n + 1):
        s = s0 + (s1 - s0) * i / n
        p, t, sd, up, w, h = pr.at(s)
        rings.append([p + sd * x + up * z for x, z in outline(w * scale, h * scale)])
    r = REG[name]
    m = len(rings[0])
    for i in range(n):
        A, B = rings[i], rings[i + 1]
        c = (sum(A, Vector()) + sum(B, Vector())) / (2 * m)
        u0 = r[0] + (r[2] - r[0]) * i / n; u1 = r[0] + (r[2] - r[0]) * (i + 1) / n
        for k in range(m):
            k2 = (k + 1) % m
            q = [A[k], A[k2], B[k2], B[k]]
            b.face([b.v(x) for x in q], [(u0, r[1]), (u0, r[3]), (u1, r[3]), (u1, r[1])], False, sum(q, Vector()) / 4 - c)
    for ring, o in ((rings[0], rings[1]), (rings[-1], rings[-2])):
        c = sum(ring, Vector()) / m; d = c - sum(o, Vector()) / m
        poly(b, ring, name, d)


def prong(b, a):
    pr = Prong(a); L = pr.L
    tc = L - TIP_C
    sweep(b, pr, 0.0, tc + 0.01, prong_section, 'gun')
    for sc in list(COILS) + [tc]:
        _, _, _, _, w, h = pr.at(sc)
        M = pr.matrix(sc)
        prism(b, cham(-w / 2 - 0.014, w / 2 + 0.014, -h / 2 - 0.014, h / 2 + 0.014, 0.018), -COL_L / 2, COL_L / 2,
              'coil' if sc != tc else 'gunlight', None, M)
        if sc != tc:          # the winding: a raised band round the collar's middle
            prism(b, cham(-w / 2 - 0.022, w / 2 + 0.022, -h / 2 - 0.022, h / 2 + 0.022, 0.022), -0.014, 0.014, 'gundark', None, M)
    # armour plates on the outer (up) face between the collars
    ends = [0.07] + list(COILS) + [tc]
    for s0, s1 in zip(ends, ends[1:]):
        lo = s0 + (COL_L / 2 + 0.012 if s0 != ends[0] else 0)
        hi = s1 - COL_L / 2 - 0.012
        def top(w, h):
            k = 0.22 * min(w, h); x = w / 2 - k - 0.004
            return [(-x, h / 2 - 0.004), (x, h / 2 - 0.004), (x - 0.006, h / 2 + 0.012), (-x + 0.006, h / 2 + 0.012)]
        sweep(b, pr, lo, hi, top, 'gundark')
    # the lug on the rim, bolted
    ar = math.radians(a)
    obox(b, (0, 0, 0), er(ar), (0, 1, 0), et(ar), (0.465, 0.567), (0.095, 0.18), (-0.065, 0.065), 'gun', 0.0, 'gunlight')
    for t in (-0.042, 0.042):
        bolt(b, DP(0.54, 0.18, ar) + et(ar) * t, (0, 1, 0), 0.013, 0.011)
    return pr


BACK = [(-0.215, 0.25), (-0.15, 0.38), (-0.08, 0.48), (-0.03, DISH_R)]


def back_shell(b, n, rot):
    """The yellow back shell (n facets round, BACK's segments along): each 60-degree sector between the back ribs
    mapped as one panel onto the yellow swatch (u round, v along the profile), so its worn rim follows the ribs."""
    r = REG['yellow']
    L = [0.0]
    for (y0, r0), (y1, r1) in zip(BACK, BACK[1:]): L.append(L[-1] + math.hypot(y1 - y0, r1 - r0))
    ang = [rot + 2 * math.pi * k / n for k in range(n)]
    for i in range(len(BACK) - 1):
        (y0, r0), (y1, r1) = BACK[i], BACK[i + 1]
        for k in range(n):
            t0 = ang[k]; t1 = t0 + 2 * math.pi / n
            cdeg = math.degrees((t0 + t1) / 2)
            start = math.floor((cdeg - 30) / 60) * 60 + 30
            def U(t): return r[0] + (r[2] - r[0]) * min(max((math.degrees(t) - start) / 60, 0), 1)
            def V(j): return r[1] + (r[3] - r[1]) * L[j] / L[-1]
            q = [DP(r0, y0, t0), DP(r0, y0, t1), DP(r1, y1, t1), DP(r1, y1, t0)]
            uv = [(U(t0), V(i)), (U(t1), V(i)), (U(t1), V(i + 1)), (U(t0), V(i + 1))]
            out = Vector((0, -(r1 - r0), 0)) + er((t0 + t1) / 2) * (y1 - y0)
            b.face([b.v(p) for p in q], uv, False, out)
    poly(b, [DP(BACK[0][1], BACK[0][0], t) for t in ang], 'gundark', (0, -1, 0))


def dish():
    b = mulib.Builder()
    n, rot = 24, math.radians(7.5)
    # The shell: the yellow back, the rim, the bowl (one profile (y, r), faces outward to its (-dr, +dy) side).
    rb = [0.46, 0.38, 0.30, 0.22, 0.14, 0.11]
    prof = [(-0.03, DISH_R), (0.10, DISH_R), (RIM_Y, 0.535), (RIM_Y, 0.475), (0.105, 0.46)] + [(FY(r), r) for r in rb]
    names = ['gun', 'gunlight', 'gun', 'gun', 'gundark'] + ['bowl'] * (len(rb) - 1)
    stack(b, prof, n, names, uv=DUV, rot=rot, caps=(None, 'bowl'))
    back_shell(b, n, rot)
    # bolts round the rim's front, clear of the lugs
    for k in range(n):
        a = 7.5 + 15 * k
        if min(abs((a - l + 180) % 360 - 180) for l in LUGS) < 20: continue
        bolt(b, DP(0.505, RIM_Y, math.radians(a)), (0, 1, 0), 0.013, 0.011)
    # ribs on the back shell (gunmetal), from the housing to the rim
    bp = [(-0.22, 0.24), (-0.15, 0.38), (-0.08, 0.48), (-0.034, 0.545)]
    for k in range(6):
        a = math.radians(30 + 60 * k)
        rings = []
        for i, (y, r) in enumerate(bp):
            nb = Vector((0.0, 0.0))
            for j in (i - 1, i):
                if 0 <= j < len(bp) - 1:
                    dy, dr = bp[j + 1][0] - bp[j][0], bp[j + 1][1] - bp[j][1]
                    nb += Vector((-dr, dy)).normalized()
            nb.normalize()
            def Q(o, t): return DP(r + nb.y * o, y + nb.x * o, a) + et(a) * t
            rings.append([Q(-0.012, -0.018), Q(-0.012, 0.018), Q(0.035, 0.018), Q(0.035, -0.018)])
        chain(b, rings, 'gun', 'gunlight')
    # ribs across the bowl (dark gunmetal), from the boss into the rim's inner wall
    for k in range(12):
        a = math.radians(30 * k)
        rings = []
        for r in (0.115, 0.14, 0.22, 0.30, 0.38, 0.465):
            rings.append([DP(r, FY(r) - 0.015, a) - et(a) * 0.016, DP(r, FY(r) - 0.015, a) + et(a) * 0.016,
                          DP(r, FY(r) + 0.03, a) + et(a) * 0.016, DP(r, FY(r) + 0.03, a) - et(a) * 0.016])
        chain(b, rings, 'gun', 'gunlight')
    # the emitter panels: two rings of tiles between the ribs
    for k in range(12):
        a0, a1 = math.radians(30 * k), math.radians(30 * (k + 1))
        for ra, rb_ in ((0.18, 0.295), (0.315, 0.445)):
            def corners(off):
                return [DP(ra, FY(ra) + off, a0 + 0.028 / ra), DP(ra, FY(ra) + off, a1 - 0.028 / ra),
                        DP(rb_, FY(rb_) + off, a1 - 0.028 / rb_), DP(rb_, FY(rb_) + off, a0 + 0.028 / rb_)]
            loft(b, corners(-0.012), corners(0.015), 'gun', 'dish')
    # the boss at the bowl's centre (bolted), the frame round the emitter core
    st = math.pi / 12
    stack(b, [(-0.20, ap(0.125, 12)), (-0.115, ap(0.125, 12))], 12, 'gun', uv=DUV, rot=st, caps=('gun', 'gunlight'))
    stack(b, [(-0.12, ap(0.09, 12)), (-0.09, ap(0.09, 12))], 12, 'gundark', uv=DUV, rot=st, caps=('gun', 'gun'))
    stack(b, [(-0.095, ap(0.062, 12)), (-0.095, ap(0.08, 12)), (-0.075, ap(0.08, 12)), (-0.075, ap(0.062, 12))], 12,
          ['gundark', 'gun', 'gunlight', 'gundark'], uv=DUV, rot=st, closed=True)
    for k in range(6):
        bolt(b, DP(0.107, -0.115, math.radians(30 + 60 * k)), (0, 1, 0), 0.011, 0.009)
    # the housing behind (finned), its stepped rear cap (bolted), a cable gland on its -X side
    stack(b, [(-0.45, ap(0.235, 12)), (-0.20, ap(0.235, 12))], 12, 'gundark', uv=DUV, rot=st, caps=('gun', 'gun'))
    stack(b, [(-0.475, ap(0.19, 12)), (-0.445, ap(0.19, 12))], 12, 'gun', uv=DUV, rot=st, caps=('gunlight', 'gun'))
    stack(b, [(-0.50, ap(0.09, 8)), (-0.47, ap(0.09, 8))], 8, 'gunlight', uv=DUV, rot=math.pi / 8, caps=('gun', 'gun'))
    for k in range(4):
        bolt(b, DP(0.14, -0.475, math.radians(45 + 90 * k)), (0, -1, 0), 0.013, 0.011)
    for k in range(6):
        a = math.radians(30 + 60 * k)
        obox(b, (0, 0, 0), er(a), (0, 1, 0), et(a), (0.225, 0.305), (-0.43, -0.24), (-0.013, 0.013), 'gun', 0.008, 'gunlight')
    obox(b, (0, 0, 0), -DX, (0, 1, 0), DZ, (0.225, 0.262), (-0.37, -0.30), (-0.04, 0.04), 'gun', 0.008, 'gunlight')
    # the trunnion blocks on the rim (bolted), the stubs into the arms
    for s in (-1, 1):
        xa, xb = sorted((s * 0.50, s * 0.585))
        blk(b, (xa, -0.05, -0.10), (xb, 0.09, 0.10), 'gun', 0.015, 'gunlight')
        for z in (-0.065, 0.065):
            bolt(b, (s * 0.543, 0.09, z), (0, 1, 0), 0.013, 0.011)
        nprism(b, (0, 0, 0), (s, 0, 0), 0.075, 0.575, ARM_X0 + 0.025, 12, 'steel', 'gunlight')
    # the power cable from the housing's gland to the -X trunnion block
    cable(b, mulib.bezier(Vector((-0.25, -0.335, 0)), Vector((-0.42, -0.335, 0)), Vector((-0.545, -0.24, 0)),
                          Vector((-0.545, -0.04, 0)), 14))
    # the prongs and the lens collar (a main ring, a stepped back ring, a bolted front flange)
    for a in LUGS: prong(b, a)
    stack(b, [(LENS_Y0, ap(0.10, 12)), (LENS_Y0, ap(0.175, 12)), (LENS_Y1, ap(0.175, 12)), (LENS_Y1, ap(0.10, 12))], 12,
          ['gundark', 'gun', 'gun', 'gundark'], uv=DUV, rot=st, closed=True)
    stack(b, [(0.365, ap(0.104, 12)), (0.365, ap(0.15, 12)), (0.385, ap(0.15, 12)), (0.385, ap(0.104, 12))], 12,
          'gundark', uv=DUV, rot=st, closed=True)
    stack(b, [(0.455, ap(0.112, 12)), (0.455, ap(0.165, 12)), (0.472, ap(0.165, 12)), (0.472, ap(0.112, 12))], 12,
          ['gunlight', 'gunlight', 'gunlight', 'gundark'], uv=DUV, rot=st, closed=True)
    for k in range(6):
        bolt(b, DP(0.1385, 0.472, math.radians(30 * (2 * k + 1))), (0, 1, 0), 0.011, 0.009)
    return b


def lens_glow():
    """The lens in its collar, the prongs' glowing tips and the emitter core in the boss's frame."""
    b = mulib.Builder()
    st = math.pi / 12
    stack(b, [(0.39, ap(0.094, 12)), (0.446, ap(0.094, 12)), (0.463, ap(0.077, 12)), (0.477, ap(0.048, 12)), (0.483, 0.0)],
          12, 'glow', uv=DUV, rot=st, caps=('glow', None))
    for a in LUGS:
        pr = Prong(a)
        sweep(b, pr, pr.L - TIP_C - 0.017, pr.L, prong_section, 'glow', scale=0.8)
    stack(b, [(-0.10, ap(0.058, 12)), (-0.082, ap(0.058, 12))], 12, 'glow', uv=DUV, rot=st, caps=('glow', 'glow'))
    return b

# ---------------------------------------------------------------- checks

def geo(b):
    """(vertex positions, faces) of a builder's mesh (copied, since mesh_object frees it)."""
    return [v.co.copy() for v in b.bm.verts], [[v.index for v in f.verts] for f in b.bm.faces]


def tri_tree(geom, M):
    vs, fs = geom
    return BVHTree.FromPolygons([M @ v for v in vs], fs), [M @ v for v in vs]


def in_trunnion(p):
    """The trunnion stubs run into the arms on purpose: points round them are left out of the check."""
    return abs(p.x) > 0.56 and math.hypot(p.y, p.z - PIVOT_Z) < 0.13


def clearance(moving, fixed, m=0.01):
    """moving: geometries in the pitch frame; fixed: in the yaw frame. For every degree of pitch: intersecting
    triangle pairs and points nearer than m, outside the trunnions."""
    vf, ff = [], []
    for vs, fs in fixed:
        o = len(vf); vf += vs; ff += [[i + o for i in f] for f in fs]
    ftree = BVHTree.FromPolygons(vf, ff)
    vm, fm = [], []
    for vs, fs in moving:
        o = len(vm); vm += vs; fm += [[i + o for i in f] for f in fs]
    hits, near, best = {}, (9, None, None), (9, None)
    for deg in range(PITCH[0], PITCH[1] + 1):
        M = Matrix.Translation((0, 0, PIVOT_Z)) @ Matrix.Rotation(math.radians(deg), 4, 'X')
        pv = [M @ v for v in vm]
        ptree = BVHTree.FromPolygons(pv, fm)
        for i, j in ftree.overlap(ptree):
            c = sum((pv[k] for k in fm[j]), Vector()) / len(fm[j])
            if not in_trunnion(c): hits.setdefault(deg, []).append(tuple(round(x, 3) for x in c))
        for p in pv:
            if in_trunnion(p): continue
            r = ftree.find_nearest(p, 0.05)
            if r[0] is not None and r[3] < near[0]: near = (r[3], deg, tuple(round(x, 3) for x in p))
        for p in vf:
            if in_trunnion(p): continue
            r = ptree.find_nearest(p, 0.05)
            if r[0] is not None and r[3] < near[0]: near = (r[3], deg, tuple(round(x, 3) for x in p))
    return hits, near

# ---------------------------------------------------------------- main

def mesh(name, b, mat, parent):
    ng = [f for f in b.bm.faces if len(f.verts) > 4]
    if ng: bmesh.ops.triangulate(b.bm, faces=ng)
    return mulib.mesh_object(name, b.bm, mat, parent)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('TractorBeam', tex, nrm, glow, spec=0.45, shininess=0.5)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(LENS * 0.4), 1)      # (reads in the editor; FFW drives it)
    parts = {'base': base(), 'yoke': yoke(), 'dish': dish(), 'lensGlow': lens_glow()}
    for p in parts.values():
        bmesh.ops.triangulate(p.bm, faces=[f for f in p.bm.faces if len(f.verts) > 4])
    tris = {k: p.tris() for k, p in parts.items()}
    G = {k: geo(p) for k, p in parts.items()}
    # Clearance: the dish and its glow (pitching) against the yoke and the base.
    hits, near = clearance([G['dish'], G['lensGlow']], [G['yoke'], G['base']])
    # Yawing over the base: the yoke's lowest point outside the drum vs the base's highest there.
    ylow = min(v.z for v in G['yoke'][0] if math.hypot(v.x, v.y) > LIP_R + 0.005)
    bhigh = max(v.z for v in G['base'][0] if math.hypot(v.x, v.y) > RACE_A0 - 0.01)
    drum_gap = RACE_A0 - LIP_R
    allp = G['base'][0] + G['yoke'][0] + [v + Vector((0, 0, PIVOT_Z)) for v in G['dish'][0] + G['lensGlow'][0]]
    lo = Vector([min(p[k] for p in allp) for k in range(3)]); hi = Vector([max(p[k] for p in allp) for k in range(3)])
    print(f'Tractor beam: {sum(tris.values())} triangles ({", ".join(f"{k} {v}" for k, v in tris.items())}); '
          f'extents x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f} at rest; pivot {PIVOT_Z}; '
          f'fire at y {FIRE_Y} in the pitch frame.')
    print(f'Clearance, pitch {PITCH[0]}..{PITCH[1]} deg: '
          + (f'HITS at {sorted(hits)[:5]}... e.g. {hits[sorted(hits)[0]][:3]}' if hits else 'no intersections')
          + f'; nearest approach {near[0] * 100:.1f} cm at {near[1]} deg near {near[2]}; '
          f'yaw: yoke lowest {ylow:.3f} m over base parts up to {bhigh:.3f} m (gap {(ylow - bhigh) * 100:.1f} cm) '
          f'outside the drum; lip-to-race gap {drum_gap * 100:.1f} cm.', flush=True)
    model = mulib.root('model')
    mesh('base', parts['base'], mat, model)
    yaw = mulib.empty('yawTransform', model, (0, 0, 0))
    mesh('yoke', parts['yoke'], mat, yaw)
    pitch = mulib.empty('pitchTransform', yaw, (0, 0, PIVOT_Z))
    mesh('dish', parts['dish'], mat, pitch)
    lens = mulib.empty('lens', pitch, (0, 0, 0))
    mesh('lensGlow', parts['lensGlow'], mat, lens)
    mulib.empty('fireTransform', pitch, (0, FIRE_Y, 0))
    # Colliders: the base and drum (static), the bridge and arms (yaw), the dish (pitch).
    mulib.hull_collider(model, [Vector((r * math.cos(a), r * math.sin(a), z)) for a in [2 * math.pi * k / 16 for k in range(16)]
                                for r, z in ((BASE_R, 0), (BASE_R, BAND_Z1), (DECK_R, DECK_Z), (LIP_R, LIP_Z1))])
    mulib.box_collider(yaw, (-BR_X, -BR_Y, BR_Z0), (BR_X, BR_Y, BR_Z1), 'collider')
    for s in (-1, 1):
        x0, x1 = sorted((s * ARM_X0, s * ARM_X1))
        mulib.box_collider(yaw, (x0, -ARM_Y, BR_Z1), (x1, ARM_Y, PIVOT_Z + ARM_Y), 'collider')
    mulib.hull_collider(pitch, [v for v in G['dish'][0] if abs(v.x) <= 0.57])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
        te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*LENS, 1)
        nt.links.new(te.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def pose(yw, p, on=True):
            def f():
                yaw.rotation_euler = (0, 0, math.radians(yw)); pitch.rotation_euler = (math.radians(p), 0, 0)
                bsdf.inputs['Emission Strength'].default_value = 3.0 if on else 0.0
            return f
        aim = (0, 0.05, 0.75)
        mulib.render_previews(o['preview'], [
            ('tractor-three-quarter.png', (3.0, 4.0, 2.0), pose(0, 0), aim),
            ('tractor-front.png', (0.3, 5.0, 1.2), pose(0, 0), aim),
            ('tractor-pitch40.png', (3.4, 3.4, 2.4), pose(0, 40), (0, 0.1, 0.9)),
            ('tractor-rear.png', (-2.8, -4.0, 2.0), pose(0, 0, False), aim),
            ('tractor-left.png', (-4.6, 1.2, 1.4), pose(0, 15), aim),
            ('tractor-side-85.png', (5.0, 0.2, 1.0), pose(0, 85), (0, 0, 0.8)),
            ('tractor-side--10.png', (5.0, 0.2, 1.0), pose(0, -10), (0, 0, 0.8)),
            ('tractor-top.png', (0.4, 0.6, 5.2), pose(0, 0), (0, 0, 0.6)),
            ('tractor-close-drive.png', (-2.0, -1.4, 1.3), pose(0, 0, False), (-0.75, -0.1, 0.62)),
            ('tractor-close-dish.png', (1.2, 2.2, 1.6), pose(0, 10), (0, 0.2, 0.98)),
        ])


main()
