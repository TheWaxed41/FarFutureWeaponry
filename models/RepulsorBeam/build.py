"""Gravitolium Repulsor Beam, the "gravitolium core": a fixed forward gun firing a dark-violet beam of bent space that
pushes or pulls what it hits. Built like a field projector: at the back an angular field-generator receiver (layered
armour plates, two capacitor cans in clamp straps on top, a framed louvre vent on its left (-X) side, a big BOBRIGH
plate on its right (+X) side, a stepped rear cap with a power socket); in front of it the containment cage: two
octagonal end plates with faceted rims, six struts with clamped feet, four field-coil blocks (coil bands, violet
windows) on the diagonal struts, a violet pole piece on each end plate, and between them the glowing core (its own
object, "core", which FFW's ModuleFFWBlackHole turns into a tiny lensing black hole). Two power conduits run over the
cage from outlet boxes on the receiver into sockets on the front block, clamped to both end plates. The octagonal
front block carries a stepped emitter barrel (flanges, a framed violet lens) and, in two angled sockets, the horns:
segmented field emitters of chamfered section, three coil collars and a tip collar each, armour plates on top, the
violet strips recessed in a channel along their inner faces. Dark gunmetal and greys, one violet glow; a base plate,
saddle, spine, pedestal and gussets.

Run with tools/model.py RepulsorBeam. Writes model.mu, RepulsorBeam.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its base, at the origin (under roughly its centre of mass), and stands out of the hull
along +Z; it fires along +Y. The beam's axis is along Y at height AX.
Transforms (children of the model root, identity rotation):
- "core": the core sphere (radius CORE_R = 0.17, the config's meshRadius; origin at its centre on the axis). Nothing
  else comes within ~1.5 cm of its sphere.
- "hornGlow" (empty) with "hornStrips" (the horns' recessed strips and the barrel's lens) and "fieldGlow" (the coil
  windows and the two pole pieces): the glow group (violet).
- "fireTransform": on the axis between the horn tips.
Texture (1024 x 1024): v 0-0.5 sixteen swatches (8 columns x 2 rows, see SW); u 0-0.5, v 0.5-0.75 the BOBRIGH plate.
Each flat face maps onto a whole swatch, whose painted rim (worn lighter edges, a bevel in the normal map) follows the
face's edges; the horns' long faces map along their length. The emissive map lights the glow and core swatches.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import cap

# Sizes (m).
AX = 0.38                                        # the axis height
CORE_R, CORE_Y = 0.17, -0.27                     # the core: radius and centre along Y (as before: the config's meshRadius)
REC_Y0, REC_Y1, REC_X, REC_Z0, REC_Z1, REC_CH = -1.00, -0.47, 0.21, 0.11, 0.65, 0.045   # the receiver block
PL_A, PL_T = 0.275, 0.035                        # the cage's end plates: octagon apothem, thickness
PL_R0, PL_R1 = -0.50, -0.04                      # rear plate from PL_R0 (+PL_T); front plate to PL_R1 (-PL_T)
RIM_O, RIM_I, RIM_D = 0.262, 0.20, 0.018         # the plates' 12-sided rims (apothems) and their depth towards the core
STRUT_R, STRUT_S = 0.235, 0.046                  # struts: centreline radius, square section
STRUTS = (30, 90, 150, 210, 270, 330)            # (degrees from +X towards +Z)
COILS = (30, 150, 210, 330)
FB_A, FB_Y1 = 0.265, 0.13                        # the front block: octagon apothem, its front face (from PL_R1)
COND_A, COND_R, COND_RT = (60, 120), 0.312, 0.028   # the conduits: angles, radius from the axis, tube radius
COND_Y0, COND_Y1 = -0.57, 0.02
BAR_A, BAR_Y1 = 0.075, 0.505                     # the emitter barrel's apothem and end
LENS_Y = 0.53                                    # the lens's front face (in its frame, which ends at LENS_Y + 0.015)
# A horn's centreline (x, y) for the +X horn (the other is its mirror), a Bezier from inside the front block to the tip.
HORN = ((0.15, 0.06), (0.38, 0.30), (0.36, 0.82), (0.135, 1.0))
HORN_W, HORN_H = (0.105, 0.075), (0.16, 0.10)   # section (across, up) at the root and the tip
HORN_K = 0.2                                     # chamfer, x the smaller side
CH_D, CH_H = 0.016, 0.025                        # the strips' channel: depth and half height
SOCK = (0.03, 0.19)                              # the socket along the horn (arc length, m)
COLLARS = (0.42, 0.64, 0.86)                     # collar centres (arc length); the tip collar ends TIPC before the end
COL_L, TIPC = 0.044, 0.045
FIRE_Y = 1.04
SW = {'gun': 0, 'gunlight': 1, 'gundark': 2, 'plate': 3, 'recess': 4, 'glow': 5, 'core': 6, 'bolt': 7,
      'coil': 8, 'pipe': 9, 'base': 10, 'clamp': 11}
VIOLET = np.array([150, 60, 255]) / 255

# ---------------------------------------------------------------- atlas regions and faces

def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for k, i in SW.items()}
REG['stencil'] = (0.005, 0.505, 0.495, 0.745)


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


def F(b, pts, name, outward, bounds=None, frame=None, smooth=False):
    """A face through pts (flipped to face `outward`), mapped onto the whole of region `name` by projecting bounds
    (default its own points) onto the face's plane."""
    pts = [Vector(p) for p in pts]
    n = newell(pts)
    if n.dot(outward) < 0: pts.reverse(); n = -n
    fu, fv = frame or frame_for(n)
    bp = [Vector(p) for p in (bounds or pts)]
    us = [p.dot(fu) for p in bp]; vs = [p.dot(fv) for p in bp]
    u0, u1, v0, v1 = min(us), max(us), min(vs), max(vs)
    r = REG[name]
    uvs = [(r[0] + (r[2] - r[0]) * (p.dot(fu) - u0) / max(u1 - u0, 1e-6), r[1] + (r[3] - r[1]) * (p.dot(fv) - v0) / max(v1 - v0, 1e-6)) for p in pts]
    return b.face([b.v(p) for p in pts], uvs, smooth, n)


def poly(b, pts, name, outward, frame=None):
    """A convex polygon: one face up to quads, else a fan from its centre (all mapped over the whole polygon)."""
    pts = [Vector(p) for p in pts]
    if len(pts) <= 4: return F(b, pts, name, outward, frame=frame)
    c = sum(pts, Vector()) / len(pts)
    for i in range(len(pts)):
        F(b, [c, pts[i], pts[(i + 1) % len(pts)]], name, outward, pts, frame)


def loft(b, r0, r1, name, caps=True, capname=None, special=()):
    """A closed convex solid between two rings of points (same order): side quads and end caps, faces outward from
    its centre. special: [(direction, region, frame)]: faces whose normal is within ~25 deg of direction use that
    region."""
    r0 = [Vector(p) for p in r0]; r1 = [Vector(p) for p in r1]
    c = (sum(r0, Vector()) + sum(r1, Vector())) / (2 * len(r0))
    def pick(pts, default):
        n = newell(pts)
        if n.dot(sum(pts, Vector()) / len(pts) - c) < 0: n = -n
        for d, reg, fr in special:
            if n.dot(Vector(d)) > 0.9: return reg, fr
        return default, None
    n = len(r0)
    for i in range(n):
        q = [r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]]
        nm, fr = pick(q, name)
        F(b, q, nm, sum(q, Vector()) / 4 - c, frame=fr)
    if caps:
        for ring in (r0, r1):
            nm, fr = pick(ring, capname or name)
            poly(b, ring, nm, sum(ring, Vector()) / n - c, fr)


def cham(x0, x1, z0, z1, c):
    if c <= 0: return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
    return [(x0 + c, z0), (x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c)]


def prism(b, pol, y0, y1, name, capname=None, M=None, special=()):
    """A prism along Y through the polygon pol [(x, z)] from y0 to y1 (M: then transformed)."""
    M = M or Matrix.Identity(4)
    loft(b, [M @ Vector((x, y0, z)) for x, z in pol], [M @ Vector((x, y1, z)) for x, z in pol], name, True, capname, special)


def blk(b, lo, hi, name, ch=0.0, capname=None, special=()):
    """A box from lo to hi, its long edges along Y chamfered by ch."""
    prism(b, cham(lo[0], hi[0], lo[2], hi[2], ch), lo[1], hi[1], name, capname, None, special)


def ngon(a, n, rot=None, cx=0.0, cz=AX):
    """A regular n-gon of apothem a round (cx, cz), a flat face centred at +X (and so at the top for n = 8, 12)."""
    R = a / math.cos(math.pi / n)
    r0 = -math.pi / n if rot is None else rot
    return [(cx + R * math.cos(r0 + 2 * math.pi * k / n), cz + R * math.sin(r0 + 2 * math.pi * k / n)) for k in range(n)]


def ngon_ring(b, ao, ai, n, y0, y1, name):
    """A faceted ring (n slabs) between apothems ao and ai from y0 to y1."""
    po, pi = ngon(ao, n), ngon(ai, n)
    for k in range(n):
        q = [po[k], po[(k + 1) % n], pi[(k + 1) % n], pi[k]]
        loft(b, [(x, y0, z) for x, z in q], [(x, y1, z) for x, z in q], name)


def radial(a, y=0.0):
    """Local frame -> model for a piece at angle a (deg) round the axis: local +Z radial (out), +X tangential, +Y
    along the axis."""
    return Matrix.Translation((0, y, AX)) @ Matrix.Rotation(math.radians(90 - a), 4, 'Y')


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, 31); fine = mulib.value_noise(N, N, 160, 32)
    # Swatches: base colour, a worn rim along the face edges (rim factor), gloss.
    GUN = (0.33, 0.34, 0.37)
    spec = {'gun': (GUN, 1.35, 0.45), 'gunlight': ((0.45, 0.46, 0.49), 1.3, 0.45),
            'gundark': ((0.22, 0.225, 0.24), 1.5, 0.4), 'plate': ((0.38, 0.39, 0.42), 1.3, 0.5),
            'recess': ((0.045, 0.045, 0.055), 1.0, 0.15), 'glow': ((0.62, 0.38, 1.0), 1.0, 0.9),
            'core': ((0.3, 0.1, 0.55), 1.0, 0.85), 'bolt': ((0.52, 0.53, 0.56), 1.2, 0.6),
            'coil': ((0.27, 0.26, 0.31), 1.45, 0.55), 'pipe': ((0.4, 0.41, 0.44), 1.15, 0.7),
            'base': ((0.29, 0.3, 0.32), 1.35, 0.4), 'clamp': ((0.5, 0.51, 0.54), 1.25, 0.5)}
    for name, (c, rim, g) in spec.items():
        i = SW[name]; cc, rr = i % 8, i // 8
        x0, x1, y0, y1 = cc * N // 8, (cc + 1) * N // 8, rr * N // 4, (rr + 1) * N // 4
        r = REG[name]
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = np.clip(((xx + 0.5) / N - r[0]) / (r[2] - r[0]), 0, 1); t = np.clip(((yy + 0.5) / N - r[1]) / (r[3] - r[1]), 0, 1)
        d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
        edge = np.clip(1 - d / 0.08, 0, 1) ** 1.5
        wear = edge * (0.6 + 0.8 * fine[y0:y1, x0:x1])
        col = np.array(c) * (0.9 + 0.14 * grain[y0:y1, x0:x1, None]) * (0.96 + 0.06 * t[..., None])
        col = col * (1 + (rim - 1) * np.clip(wear, 0, 1)[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g * (1 + 0.3 * edge)
        hg[y0:y1, x0:x1] = np.clip(d / 0.08, 0, 1) * 3 + grain[y0:y1, x0:x1] * 0.5
        if name == 'glow':
            em[y0:y1, x0:x1] = np.array((0.9, 0.85, 1.0)) * (0.85 + 0.15 * (1 - edge))[..., None]
        if name == 'core':
            em[y0:y1, x0:x1] = (0.85, 0.7, 1.0)
    # The BOBRIGH plate (u 0-0.5, v 0.5-0.75): plate grey with a worn rim, the text in dark charcoal, a violet-grey bar.
    H, Q = N // 2, N // 4
    yy, xx = np.mgrid[0:Q, 0:H]
    s = (xx + 0.5) / H; t = (yy + 0.5) / Q
    d = np.minimum(np.minimum(s, 1 - s) * 2, np.minimum(t, 1 - t))
    edge = np.clip(1 - d / 0.08, 0, 1) ** 1.5
    st = np.zeros((Q, H, 3), np.float32)
    st[:] = np.array((0.47, 0.48, 0.5)) * (0.92 + 0.12 * grain[H:H + Q, :H, None])
    st *= (1 + 0.3 * edge * (0.6 + 0.8 * fine[H:H + Q, :H]))[..., None]
    mulib.stencil(st, 'BOBRIGH', 50, 140, 10, 15, (0.08, 0.08, 0.09))
    st[38:62, 50:460] = (0.24, 0.2, 0.3)
    alb[H:H + Q, :H] = st; gl[H:H + Q, :H] = 0.5
    hg[H:H + Q, :H] = np.clip(d / 0.08, 0, 1) * 3
    alb[H + Q:, :] = GUN; alb[H:H + Q, H:] = GUN                    # (the rest: unused)
    main = mulib.save_png('RepulsorBeam', np.clip(alb, 0, 1), out, alpha=np.clip(gl, 0, 1))
    nrm = mulib.save_png('RepulsorBeam_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('RepulsorBeam_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- the horns

class Horn:
    """The +X (sign 1) or -X (sign -1) horn's centreline, by arc length: at(s) -> (point, tangent, side, w, h); side
    is horizontal, away from the axis."""
    def __init__(self, sign):
        c = [Vector((sign * x, y, AX)) for x, y in HORN]
        self.sign = sign
        n = 400
        self.pts = mulib.bezier(c[0], c[1], c[2], c[3], n)
        self.s = [0.0]
        for i in range(1, n + 1): self.s.append(self.s[-1] + (self.pts[i] - self.pts[i - 1]).length)
        self.L = self.s[-1]

    def at(self, s):
        s = min(max(s, 0), self.L)
        i = 1
        while i < len(self.s) - 1 and self.s[i] < s: i += 1
        f = (s - self.s[i - 1]) / max(self.s[i] - self.s[i - 1], 1e-9)
        p = self.pts[i - 1].lerp(self.pts[i], f)
        tang = (self.pts[i] - self.pts[i - 1]).normalized()
        side = tang.cross(Vector((0, 0, 1))).normalized()
        if side.x * self.sign < 0: side = -side
        k = s / self.L
        return p, tang, side, HORN_W[0] + (HORN_W[1] - HORN_W[0]) * k, HORN_H[0] + (HORN_H[1] - HORN_H[0]) * k

    def matrix(self, s):
        """Local (x = side, y = tangent, z = up) -> model at arc length s."""
        p, t, sd, w, h = self.at(s)
        up = Vector((0, 0, 1))
        return Matrix(((sd.x, t.x, up.x, p.x), (sd.y, t.y, up.y, p.y), (sd.z, t.z, up.z, p.z), (0, 0, 0, 1)))


def horn_outline(w, h, channel=True):
    """The horn's section (side, up), anticlockwise: a chamfered rectangle, with the strip channel cut into its inner
    (-side) face."""
    k = HORN_K * min(w, h)
    pts = [(w / 2 - k, -h / 2), (w / 2, -h / 2 + k), (w / 2, h / 2 - k), (w / 2 - k, h / 2), (-w / 2 + k, h / 2), (-w / 2, h / 2 - k)]
    if channel:
        pts += [(-w / 2, CH_H), (-w / 2 + CH_D, CH_H), (-w / 2 + CH_D, -CH_H), (-w / 2, -CH_H)]
    pts += [(-w / 2, -h / 2 + k), (-w / 2 + k, -h / 2)]
    return pts


def sweep(b, horn, s0, s1, outline, name, n=None, scale_end=None):
    """A closed solid along the horn from s0 to s1 through outline(w, h) [(side, up)] (anticlockwise, the same
    number of points every ring); faces get their outward normals from the outline's edges; each long face is mapped
    along its length onto the whole region. scale_end: the last ring scaled down by this (a tapered tip)."""
    n = n or max(2, int(math.ceil((s1 - s0) / 0.05)))
    ss = [s0 + (s1 - s0) * i / n for i in range(n + 1)]
    rings = []
    for i, s in enumerate(ss):
        p, t, sd, w, h = horn.at(s)
        pts = outline(w, h)
        f = scale_end if (scale_end and i == n) else 1.0
        rings.append(([p + sd * (x * f) + Vector((0, 0, z * f)) for x, z in pts], pts, sd))
    r = REG[name]
    m = len(rings[0][0])
    for i in range(n):
        (A, pts, sd), (B, _, sd2) = rings[i], rings[i + 1]
        u0 = r[0] + (r[2] - r[0]) * i / n; u1 = r[0] + (r[2] - r[0]) * (i + 1) / n
        for k in range(m):
            k2 = (k + 1) % m
            ds, du = pts[k2][0] - pts[k][0], pts[k2][1] - pts[k][1]
            sdm = (sd + sd2).normalized()
            out = sdm * du + Vector((0, 0, -ds))
            q = [A[k], A[k2], B[k2], B[k]]
            uv = [(u0, r[1]), (u0, r[3]), (u1, r[3]), (u1, r[1])]
            b.face([b.v(x) for x in q], uv, False, out)
    _, t0, _, _, _ = horn.at(s0); _, t1, _, _, _ = horn.at(s1)
    for ring, tg in ((rings[0][0], -t0), (rings[-1][0], t1)):
        c = sum(ring, Vector()) / m
        for k in range(m):
            F(b, [c, ring[k], ring[(k + 1) % m]], name, tg, ring)


def horns(b):
    """Both horns' bodies, sockets, collars, top plates and tapered tips (the glowing strips are in strips())."""
    for sign in (1, -1):
        hn = Horn(sign); L = hn.L
        sweep(b, hn, 0.0, L - TIPC - 0.02, horn_outline, 'gun')
        # the tip: plain section, tapered, from inside the tip collar
        sweep(b, hn, L - TIPC - COL_L + 0.01, L, lambda w, h: horn_outline(w, h, False), 'gun', 3, 0.6)
        # the socket: a chamfered block on the horn's root, its back buried in the front block
        sm = (SOCK[0] + SOCK[1]) / 2; _, _, _, w, h = hn.at(sm)
        prism(b, cham(-w / 2 - 0.028, w / 2 + 0.028, -h / 2 - 0.03, h / 2 + 0.03, 0.025), SOCK[0] - sm, SOCK[1] - sm, 'gundark',
              None, hn.matrix(sm))
        prism(b, cham(-w / 2 - 0.036, w / 2 + 0.036, -h / 2 - 0.038, h / 2 + 0.038, 0.03), SOCK[1] - sm - 0.035, SOCK[1] - sm - 0.012,
              'gunlight', None, hn.matrix(sm))
        # coil collars and the tip collar
        for sc in list(COLLARS) + [L - TIPC - COL_L / 2]:
            _, _, _, w, h = hn.at(sc)
            prism(b, cham(-w / 2 - 0.014, w / 2 + 0.014, -h / 2 - 0.014, h / 2 + 0.014, 0.022), -COL_L / 2, COL_L / 2, 'coil',
                  None, hn.matrix(sc))
            # a raised band round the collar's outer (+side) half: the coil's winding
            prism(b, cham(-w / 2 + 0.01, w / 2 + 0.02, -h / 2 - 0.02, h / 2 + 0.02, 0.016), -COL_L / 2 + 0.01, COL_L / 2 - 0.01,
                  'clamp', None, hn.matrix(sc))
        # armour plates on top of each segment
        ends = [SOCK[1]] + list(COLLARS) + [L - TIPC - COL_L]
        for a, c in zip(ends, ends[1:]):
            s0, s1 = a + COL_L / 2 + 0.012, c - COL_L / 2 - 0.012
            if a == SOCK[1]: s0 = a + 0.015
            if c == ends[-1]: s1 = c - 0.012
            def top(w, h):
                k = HORN_K * min(w, h)
                x = w / 2 - k - 0.006
                return [(-x, h / 2 - 0.004), (x, h / 2 - 0.004), (x - 0.006, h / 2 + 0.011), (-x + 0.006, h / 2 + 0.011)]
            sweep(b, hn, s0, s1, top, 'plate')


def horn_windows():
    """The arc-length ranges of the strips, each running under the socket or collar at either end."""
    L = Horn(1).L
    ends = [SOCK[1] - 0.015] + [c for c in COLLARS] + [L - TIPC - COL_L / 2]
    return [(a + (COL_L / 2 - 0.008 if i else 0), c - COL_L / 2 + 0.008) for i, (a, c) in enumerate(zip(ends, ends[1:]))]

# ---------------------------------------------------------------- the body

def body():
    b = mulib.Builder()
    # ---- the mount: a chamfered base plate, a saddle under the receiver, a spine under the cage, a pedestal under the
    # front block, gussets, bolts
    blk(b, (-0.25, -1.0, -0.01), (0.25, 0.25, 0.045), 'base', 0.03)
    blk(b, (-0.19, -0.98, 0.04), (0.19, -0.5, REC_Z0 + 0.008), 'gundark', 0.015)
    blk(b, (-0.07, -0.52, 0.04), (0.07, -0.02, 0.125), 'gundark', 0.015)
    prism(b, [(-0.2, 0.04), (0.2, 0.04), (0.14, AX - FB_A + 0.008), (-0.14, AX - FB_A + 0.008)], PL_R1 - 0.01, FB_Y1 - 0.02, 'gundark')
    for y in (-0.93, -0.74, -0.55):
        for s in (-1, 1):
            prism(b, [(s * 0.185, 0.04), (s * 0.24, 0.04), (s * 0.185, 0.105)], y - 0.016, y + 0.016, 'gun')
    for x in (-0.07, 0.07):                              # fore gussets on the pedestal
        tri = [(FB_Y1 - 0.03, 0.04), (FB_Y1 + 0.1, 0.04), (FB_Y1 - 0.03, AX - FB_A + 0.004)]
        loft(b, [(x - 0.018, y, z) for y, z in tri], [(x + 0.018, y, z) for y, z in tri], 'gun')
    for x in (-0.215, 0.215):
        for y in (-0.96, -0.40, 0.21):
            blk(b, (x - 0.019, y - 0.019, 0.037), (x + 0.019, y + 0.019, 0.058), 'bolt', 0.006)   # (sunk 3 mm)
    for x in (-0.13, 0.13):
        blk(b, (x - 0.019, -0.29, 0.037), (x + 0.019, -0.25, 0.058), 'bolt', 0.006)
    # ---- the receiver: the block, rails along its sides, a stepped rear cap with a socket, layered top plates
    blk(b, (-REC_X, REC_Y0, REC_Z0), (REC_X, REC_Y1, REC_Z1), 'gun', REC_CH)
    for s in (-1, 1):
        x = s * REC_X
        blk(b, (min(x, x + s * 0.016), REC_Y0 + 0.015, 0.175), (max(x - s * 0.004, x + s * 0.016), REC_Y1 - 0.015, 0.215), 'gunlight', 0.007)
    blk(b, (-0.175, REC_Y0 - 0.035, 0.15), (0.175, REC_Y0 + 0.004, 0.61), 'gundark', 0.03)
    blk(b, (-0.08, REC_Y0 - 0.075, 0.30), (0.08, REC_Y0 - 0.035, 0.46), 'gunlight', 0.02)       # the power socket
    blk(b, (-0.05, REC_Y0 - 0.083, 0.33), (0.05, REC_Y0 - 0.07, 0.43), 'recess')
    for sx in (-1, 1):
        for z in (0.19, 0.57):
            blk(b, (sx * 0.14 - 0.018, REC_Y0 - 0.047, z - 0.018), (sx * 0.14 + 0.018, REC_Y0 - 0.03, z + 0.018), 'bolt', 0.006)
    blk(b, (-0.175, -0.975, REC_Z1 - 0.006), (0.175, -0.645, REC_Z1 + 0.02), 'plate', 0.016)
    blk(b, (-0.175, -0.63, REC_Z1 - 0.006), (0.175, -0.505, REC_Z1 + 0.012), 'gunlight', 0.01)
    # the capacitor cans on top: octagonal, stepped end caps, two clamp straps each on saddles
    for x in (-0.088, 0.088):
        cz = REC_Z1 + 0.02 + 0.055
        prism(b, ngon(0.05, 8, None, x, cz), -0.93, -0.69, 'pipe')
        for y0, y1 in ((-0.955, -0.93), (-0.69, -0.665)):
            prism(b, ngon(0.038, 8, None, x, cz), y0, y1, 'gundark')
        for y in (-0.87, -0.75):
            blk(b, (x - 0.058, y - 0.014, REC_Z1 + 0.015), (x + 0.058, y + 0.014, cz + 0.058), 'clamp', 0.012)
            blk(b, (x - 0.068, y - 0.024, REC_Z1 + 0.015), (x + 0.068, y + 0.024, REC_Z1 + 0.045), 'gundark', 0.008)
    # -X side: a framed louvre vent (recess, frame, centre post, angled louvres)
    vy0, vy1, vz0, vz1 = -0.92, -0.60, 0.27, 0.55
    xs = -REC_X
    blk(b, (xs - 0.006, vy0, vz0), (xs + 0.004, vy1, vz1), 'recess')
    for lo, hi in (((xs - 0.026, vy0 - 0.03, vz0 - 0.03), (xs, vy1 + 0.03, vz0)),
                   ((xs - 0.026, vy0 - 0.03, vz1), (xs, vy1 + 0.03, vz1 + 0.03)),
                   ((xs - 0.026, vy0 - 0.03, vz0), (xs, vy0, vz1)),
                   ((xs - 0.026, vy1, vz0), (xs, vy1 + 0.03, vz1)),
                   ((xs - 0.022, (vy0 + vy1) / 2 - 0.015, vz0), (xs, (vy0 + vy1) / 2 + 0.015, vz1))):
        blk(b, lo, hi, 'gunlight', 0.006)
    for i in range(6):
        z = vz0 + 0.025 + i * 0.046
        M = Matrix.Translation((xs - 0.01, 0, z)) @ Matrix.Rotation(math.radians(35), 4, 'Y')
        prism(b, cham(-0.011, 0.011, -0.014, 0.014, 0), vy0, vy1, 'gundark', None, M)
    # +X side: the BOBRIGH plate (raised, four corner bolts), the conduit outlets' cable glands below it
    sy0, sy1, sz0, sz1 = -0.95, -0.55, 0.29, 0.49
    blk(b, (REC_X - 0.004, sy0, sz0), (REC_X + 0.012, sy1, sz1), 'plate', 0.006, None, [((1, 0, 0), 'stencil', None)])
    for y in (sy0 + 0.022, sy1 - 0.022):
        for z in (sz0 + 0.022, sz1 - 0.022):
            blk(b, (REC_X + 0.01, y - 0.013, z - 0.013), (REC_X + 0.022, y + 0.013, z + 0.013), 'bolt', 0.004)
    # ---- the cage: end plates (octagons) with faceted rims, pole-piece frames, struts with clamped feet, field coils
    pr0, pr1 = PL_R0 + PL_T, PL_R1 - PL_T          # the plates' inner faces (towards the core)
    prism(b, ngon(PL_A, 8), PL_R0, pr0, 'gunlight')
    prism(b, ngon(PL_A, 8), pr1, PL_R1, 'gunlight')
    ngon_ring(b, RIM_O, RIM_I, 12, pr0 - 0.004, pr0 + RIM_D, 'gun')
    ngon_ring(b, RIM_O, RIM_I, 12, pr1 - RIM_D, pr1 + 0.004, 'gun')
    ngon_ring(b, 0.11, 0.07, 8, pr0 - 0.004, pr0 + 0.016, 'gundark')
    ngon_ring(b, 0.11, 0.07, 8, pr1 - 0.016, pr1 + 0.004, 'gundark')
    for sx in (-1, 1):                              # bolts on the rear plate's flange beside the receiver
        for z in (AX - 0.08, AX + 0.08):
            c = Vector((sx * 0.247, PL_R0 - 0.006, z))
            blk(b, c - Vector((0.015, 0.008, 0.015)), c + Vector((0.015, 0.008, 0.015)), 'bolt', 0.005)
    ya, yb = pr0 + RIM_D, pr1 - RIM_D
    for a in STRUTS:
        M = radial(a)
        h = STRUT_S / 2
        prism(b, cham(-h, h, STRUT_R - h, STRUT_R + h, 0.009), ya - 0.006, yb + 0.006, 'gunlight', None, M)
        for y0, y1 in ((ya - 0.002, ya + 0.04), (yb - 0.04, yb + 0.002)):      # clamped feet
            prism(b, cham(-0.038, 0.038, STRUT_R - h - 0.007, STRUT_R + h + 0.014, 0.012), y0, y1, 'clamp', None, M)
        if a not in COILS:                                                     # a mid clamp band on the plain struts
            prism(b, cham(-0.034, 0.034, STRUT_R - h - 0.008, STRUT_R + h + 0.012, 0.012), CORE_Y - 0.022, CORE_Y + 0.022, 'gundark', None, M)
    for a in COILS:                                 # field coils: a block, three winding bands (violet windows between)
        M = radial(a)
        prism(b, cham(-0.05, 0.05, 0.207, 0.29, 0.016), CORE_Y - 0.085, CORE_Y + 0.085, 'coil', None, M)   # (5 mm in from the strut's inner face)
        for dy in (-0.065, 0.0, 0.065):
            prism(b, cham(-0.056, 0.056, 0.203, 0.302, 0.018), CORE_Y + dy - 0.014, CORE_Y + dy + 0.014, 'clamp', None, M)
    # ---- the power conduits: outlet boxes on the receiver, tubes over the cage clamped to both plates, sockets in front
    for a in COND_A:
        M = radial(a)
        cx, cz = COND_R * math.cos(math.radians(a)), AX + COND_R * math.sin(math.radians(a))
        mulib.tube(b, [Vector((cx, COND_Y0, cz)), Vector((cx, COND_Y1, cz))], COND_RT, centre('pipe'), 8)
        s = 1 if cx > 0 else -1
        blk(b, (min(s * 0.095, s * 0.215), -0.62, REC_Z1 - 0.01), (max(s * 0.095, s * 0.215), -0.515, cz + 0.045), 'gundark', 0.018)
        blk(b, (min(s * 0.11, s * 0.2), -0.515, cz - 0.03), (max(s * 0.11, s * 0.2), -0.497, cz + 0.03), 'gunlight', 0.008)
        for y0, y1 in ((PL_R0 - 0.008, PL_R0 + PL_T + 0.008), (PL_R1 - PL_T - 0.008, PL_R1 + 0.008)):
            prism(b, cham(-0.045, 0.045, PL_A - 0.01, COND_R + COND_RT + 0.016, 0.014), y0, y1, 'clamp', None, M)
        prism(b, cham(-0.052, 0.052, FB_A - 0.03, COND_R + COND_RT + 0.022, 0.018), PL_R1 + 0.03, COND_Y1 + 0.05, 'gundark', None, M)
    # ---- the front block: an octagon, armour plates on its sides, bolts on its front face; the emitter barrel
    prism(b, ngon(FB_A, 8), PL_R1 - 0.004, FB_Y1, 'gun')
    for s in (-1, 1):
        blk(b, (min(s * (FB_A - 0.004), s * (FB_A + 0.014)), PL_R1 + 0.02, AX - 0.085),
            (max(s * (FB_A - 0.004), s * (FB_A + 0.014)), FB_Y1 - 0.02, AX + 0.085), 'plate', 0.01)
    for k in (1, 2, 5, 6):
        a = math.radians(22.5 + 45 * k)
        c = Vector((0.205 * math.cos(a), FB_Y1 + 0.006, AX + 0.205 * math.sin(a)))
        blk(b, c - Vector((0.016, 0.009, 0.016)), c + Vector((0.016, 0.009, 0.016)), 'bolt', 0.005)
    prism(b, ngon(0.15, 8), FB_Y1 - 0.01, 0.2, 'gunlight')
    prism(b, ngon(0.125, 8), 0.2, 0.25, 'gun')
    prism(b, ngon(BAR_A, 8), 0.245, BAR_Y1, 'gun')
    for y0, y1 in ((0.3, 0.33), (0.41, 0.44)):
        prism(b, ngon(0.095, 8), y0, y1, 'clamp')
    ngon_ring(b, 0.105, 0.062, 8, BAR_Y1 - 0.01, LENS_Y + 0.015, 'gundark')
    for sx in (-1, 1):
        for sz in (-1, 1):
            c = Vector((sx * 0.072, LENS_Y + 0.019, AX + sz * 0.072))
            blk(b, c - Vector((0.014, 0.006, 0.014)), c + Vector((0.014, 0.006, 0.014)), 'bolt', 0.004)
    horns(b)
    return b


def centre(name):
    r = REG[name]
    return ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)


def strips():
    """The horns' strips (recessed in their channels) and the barrel's lens."""
    b = mulib.Builder()
    def strip(w, h):
        x0, x1, z = -w / 2 + CH_D + 0.004, -w / 2 + 0.004, CH_H - 0.003
        return [(x1, -z), (x0, -z), (x0, z), (x1, z)]
    for sign in (1, -1):
        hn = Horn(sign)
        for s0, s1 in horn_windows():
            sweep(b, hn, s0, s1, strip, 'glow')
    prism(b, ngon(0.066, 8), BAR_Y1 - 0.012, LENS_Y, 'glow')
    return b


def field_glow():
    """The field coils' windows (between their bands) and the pole pieces' faces (recessed in their frames)."""
    b = mulib.Builder()
    for a in COILS:
        M = radial(a)
        for dy in (-0.0325, 0.0325):
            prism(b, cham(-0.04, 0.04, 0.284, 0.294, 0.006), CORE_Y + dy - 0.01, CORE_Y + dy + 0.01, 'glow', None, M)
    pr0, pr1 = PL_R0 + PL_T, PL_R1 - PL_T
    prism(b, ngon(0.073, 8), pr0 - 0.004, pr0 + 0.006, 'glow')
    prism(b, ngon(0.073, 8), pr1 - 0.006, pr1 + 0.004, 'glow')
    return b


def core():
    """The core: a UV sphere round its own origin (the black-hole shader takes the origin as the hole's centre)."""
    b = mulib.Builder()
    rings, segs = 16, 32
    r = REG['core']
    def pt(i, j):
        la = -math.pi / 2 + math.pi * i / rings; lo = 2 * math.pi * j / segs
        return Vector((CORE_R * math.cos(la) * math.cos(lo), CORE_R * math.sin(la), CORE_R * math.cos(la) * math.sin(lo)))
    def uv(i, j): return (r[0] + (r[2] - r[0]) * j / segs, r[1] + (r[3] - r[1]) * i / rings)
    rows = [[b.v(pt(i, j)) for j in range(segs)] for i in range(1, rings)]
    for i in range(len(rows) - 1):
        for j in range(segs):
            j2 = (j + 1) % segs
            q = [rows[i][j], rows[i + 1][j], rows[i + 1][j2], rows[i][j2]]
            b.face(q, [uv(i + 1, j), uv(i + 2, j), uv(i + 2, j + 1), uv(i + 1, j + 1)], True, sum((v.co for v in q), Vector()) / 4)
    cap(b, rows[0], (0, -CORE_R, 0), centre('core'), Vector((0, -1, 0)))
    cap(b, rows[-1], (0, CORE_R, 0), centre('core'), Vector((0, 1, 0)))
    return b


def core_clearance(ob_list):
    """The nearest any vertex of the other meshes comes to the core's centre, less its radius (must be > 0)."""
    c = Vector((0, CORE_Y, AX))
    return min((ob.matrix_world @ v.co - c).length for ob in ob_list for v in ob.data.vertices) - CORE_R


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('RepulsorBeam', tex, nrm, glow, spec=0.45, shininess=0.5)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(VIOLET * 0.4), 1)      # (reads in the editor; FFW drives it)
    model = mulib.root('model')
    bo = mulib.mesh_object('RepulsorBeam', body().bm, mat, model)
    co = mulib.mesh_object('core', core().bm, mat, model); co.location = (0, CORE_Y, AX)
    hg = mulib.empty('hornGlow', model, (0, 0, 0))
    so = mulib.mesh_object('hornStrips', strips().bm, mat, hg)
    fo = mulib.mesh_object('fieldGlow', field_glow().bm, mat, hg)
    mulib.empty('fireTransform', model, (0, FIRE_Y, AX))
    bpy.context.view_layer.update()
    obs = (bo, co, so, fo)
    total = sum(tris(x) for x in obs)
    lo = Vector((1e9,) * 3); hi = -lo
    for ob in obs:
        for v in ob.data.vertices:
            p = ob.matrix_world @ v.co
            lo = Vector(map(min, lo, p)); hi = Vector(map(max, hi, p))
    hn = Horn(1)
    tip_gap = min(abs(hn.at(s)[0].x) - hn.at(s)[3] / 2 for s in (hn.L * k / 20 for k in range(20)))
    print(f'Repulsor beam: {total} triangles (body {tris(bo)}); x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, '
          f'z {lo.z:.3f}..{hi.z:.3f}; core radius {CORE_R} at y {CORE_Y}, clearance {core_clearance([bo, so, fo]) * 100:.1f} cm; '
          f'horn length {hn.L:.3f}, inner faces >= {tip_gap * 100:.1f} cm off the axis')
    pts = [Vector((x, y, 0)) for x in (-0.25, 0.25) for y in (-1.0, 0.25)]
    pts += [Vector((x, y, z)) for x in (-REC_X - 0.03, REC_X + 0.03) for y in (REC_Y0 - 0.08, -0.04) for z in (REC_Z0, REC_Z1)]
    pts += [Vector((x, y, REC_Z1 + 0.13)) for x in (-0.15, 0.15) for y in (-0.95, -0.67)]
    for sign in (1, -1):
        h = Horn(sign)
        for k in range(11):
            p, t, sd, w, hh = h.at(h.L * k / 10)
            pts += [p + sd * w / 2 + Vector((0, 0, z)) for z in (-hh / 2, hh / 2)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*VIOLET, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def g(): bsdf.inputs['Emission Strength'].default_value = 3.0
        mid = (0, 0.0, AX)
        cage = (0, CORE_Y, AX)
        mulib.render_previews(o['preview'], [
            ('repulsor-side.png', (4.4, 0.0, 0.6), g, mid),
            ('repulsor-side-left.png', (-4.4, 0.0, 0.6), g, mid),
            ('repulsor-front.png', (2.3, 3.4, 1.4), g, mid),
            ('repulsor-front-low.png', (-1.2, 3.8, 0.7), g, mid),
            ('repulsor-rear.png', (-2.2, -3.2, 1.5), g, mid),
            ('repulsor-top.png', (0.3, 0.0, 4.6), g, mid),
            ('repulsor-cage.png', (1.4, -0.9, 1.1), g, cage),
        ])


main()
