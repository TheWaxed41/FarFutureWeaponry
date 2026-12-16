"""MD-81 Aerial Minefield (Bobleft Weaponry Co.; the model is shared by the MD-82-C Cloaker and the MD-83-L
Mirrorball): a 1.25 m faceted ball of dark steel whose 100 faces are mines. Each mine is a chamfered slab cut to its
face's outline, standing ~2.5 cm proud of the core, with a gemstone pavilion behind it that sits in a matching pit in
the core; when the mines leave, each face is left with a hole of the mine's shape. A small electric-blue jet engine
sits under the ball (it doesn't spin), and a hardpoint lug stands on one face at the equator.

Run with tools/model.py AerialMinefield. Writes model.mu, AerialMinefield.png (+_NRM, _Emissive).

The faceted body: 102 points spread evenly on a sphere (Fibonacci points, then Lloyd-relaxed), two of them fixed:
straight down (the engine's face) and -Y at the equator (the lug's face). The body is the intersection of the
half-spaces n_i . x <= R_IN, i.e. the dual of the points' convex hull: one flat face per point (pentagons, hexagons,
heptagons). The other 100 faces carry the mines.

Axes (Blender): the ball's centre is the origin; up is +Z; the engine is under it (-Z) and fires down; the lug is on
the -Y side at the equator, its mounting face flat at y = -LUG_FACE, facing -Y.
Hierarchy (children of the model root):
- "spinner" (empty, identity, at the centre): spun about its +Z by the runtime code. Children:
    "core" (the faceted body with its 100 pits), "lug" (the hardpoint lug), "mine00".."mine99".
  Each mine's origin is the centre of its outer face, its local +Z straight out along the face normal; material
  "AerialMinefield" (chamfers, sides, underside and the gemstone back). Its outer face is a child object "faceNN"
  (identity transform) with its own material "MineFace", for the Mirrorball to swap (io_object_mu writes one submesh
  per mesh, and KSP reads only the first, so the two materials can't share a mesh).
- "engine" (the housing and bell; doesn't spin).
- "glow" (empty, identity) with "engineGlow": the bearing ring between the ball and the housing, and the bell's
  throat. Material "AerialMinefield", whose default _EmissiveColor is 0.4 x BLUE.
- "jetTransform": at the bell's exit, its local +Z pointing down out of the nozzle.
Texture (1024 x 1024): sixteen swatches (8 x 2, v 0-0.5); each flat face maps onto a whole swatch.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib

# Sizes (m).
R_IN = 0.585            # the core's faces: distance from the centre
H = 0.025               # how far a mine's outer face stands proud of its core face
CH = 0.009              # the mines' chamfer (45 deg) round the outer face
GAP = 0.004             # each mine's sides stand this far in from its face's edges (so 8 mm between mines)
ZB = 0.003              # a mine's underside floats this far above the core's face (no z-fighting)
ES = 0.014              # the pits' rims stand this far in from the face's edges
EPS = 0.003             # the pavilion's rim, this far inside the pit's rim
PAV = (-0.030, 0.58, -0.072)    # the pavilion: its girdle-to-point break (z, scale of the rim there), its point's z
PIT = (-0.034, 0.62, -0.081)    # the pit: the same, a few mm clear all round
N_MINES = 100
LUG_FACE = R_IN + 0.06  # the lug's mounting face (y = -LUG_FACE)
SEG = 16                # the engine's sections
# The engine, top down: bearing plate, glowing ring, housing, bell.
PLATE_Z, PLATE_R = (-0.5875, -0.600), 0.095
RING_Z, RING_R = (-0.598, -0.614), 0.086
HOUS = [(-0.612, 0.100), (-0.655, 0.100), (-0.668, 0.084)]
BELL_OUT = [(-0.666, 0.052), (-0.700, 0.064), (-0.735, 0.078)]
BELL_IN = [(-0.735, 0.070), (-0.712, 0.056), (-0.697, 0.046)]
THROAT = (-0.683, 0.032)
JET_Z = -0.735
BLUE = np.array([70, 150, 255]) / 255
SEED = 81

SW = {'table': 0, 'chamfer': 1, 'side': 2, 'under': 3, 'pav': 4, 'ledge': 5, 'pit': 6, 'housing': 7,
      'housingdark': 8, 'bell': 9, 'bellin': 10, 'emit': 11, 'lug': 12, 'lugplate': 13, 'plain': 14}


def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for k, i in SW.items()}

# ---------------------------------------------------------------- the points and the polyhedron

def hull_tris(P):
    """Triangles (i, j, k) of the points' convex hull, wound outward."""
    bm = bmesh.new()
    vs = [bm.verts.new(Vector(p)) for p in P]
    for i, v in enumerate(vs): v.index = i
    bmesh.ops.convex_hull(bm, input=vs)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    out = []
    for f in bm.faces:
        ids = [v.index for v in f.verts]
        a, b_, c = (np.array(P[i]) for i in ids)
        if np.dot(np.cross(b_ - a, c - a), a + b_ + c) < 0: ids.reverse()
        out.append(tuple(ids))
    bm.free()
    return out


def faces_of(P, merge=0.0):
    """For each point: its face of the dual polyhedron, as polyhedron vertices in counter-clockwise order (seen from
    outside), at distance R_IN. merge > 0: corners closer than that are merged into one (a very short edge, where
    four points are nearly on one circle), placed where its faces' planes nearly meet (least squares)."""
    T = hull_tris(P)
    corner = []
    for i, j, k in T:
        c = np.cross(P[j] - P[i], P[k] - P[i]); c /= np.linalg.norm(c)
        corner.append(R_IN * c / np.dot(c, P[i]))
    rep = list(range(len(T)))
    def find(a):
        while rep[a] != a: a = rep[a]
        return a
    if merge:
        for a in range(len(T)):
            for c in range(a + 1, len(T)):
                if np.linalg.norm(corner[a] - corner[c]) < merge: rep[find(c)] = find(a)
        groups = {}
        for t in range(len(T)): groups.setdefault(find(t), []).append(t)
        for r, ts in groups.items():
            if len(ts) < 2: continue
            ids = sorted({i for t in ts for i in T[t]})
            x = np.linalg.lstsq(np.array([P[i] for i in ids]), np.full(len(ids), R_IN), rcond=None)[0]
            for t in ts: corner[t] = x
    inc = [[] for _ in P]
    for t, tri in enumerate(T):
        for i in tri: inc[i].append(t)
    polys = []
    for i, p in enumerate(P):
        u, v = frame(p)
        ang = [math.atan2(np.dot(corner[t] - p * R_IN, v), np.dot(corner[t] - p * R_IN, u)) for t in inc[i]]
        ts = [find(t) for _, t in sorted(zip(ang, inc[i]))]
        ts = [t for k, t in enumerate(ts) if t != ts[k - 1]] if len(set(ts)) > 1 else ts
        polys.append([corner[t] for t in ts])
    return polys


def frame(n):
    n = np.asarray(n, float)
    up = np.array((0, 0, 1.0)) if abs(n[2]) < 0.95 else np.array((1.0, 0, 0))
    u = np.cross(up, n); u /= np.linalg.norm(u)
    return u, np.cross(n, u)


def points():
    """102 points, evenly spread: indices 0 (down, the engine) and 1 (-Y, the lug) fixed, then the 100 mines."""
    n = 100
    g = math.pi * (3 - math.sqrt(5))
    P = [np.array((0, 0, -1.0)), np.array((0, -1.0, 0))]
    for i in range(n):
        z = 1 - 2 * (i + 0.5) / n
        r = math.sqrt(1 - z * z)
        P.append(np.array((r * math.cos(g * i + 0.4), r * math.sin(g * i + 0.4), z)))
    P = np.array(P)
    for _ in range(80):                                   # Lloyd: each point to its face's centroid
        polys = faces_of(P)
        for i in range(2, len(P)):
            poly = polys[i]
            c0 = poly[0]; acc = np.zeros(3); area = 0
            for k in range(1, len(poly) - 1):
                a = np.linalg.norm(np.cross(poly[k] - c0, poly[k + 1] - c0)) / 2
                acc += a * (c0 + poly[k] + poly[k + 1]) / 3; area += a
            c = acc / area
            P[i] = c / np.linalg.norm(c)
    return P

# ---------------------------------------------------------------- 2D polygon helpers (counter-clockwise)

def offset(pol, d):
    """Pushed in by d (mitred corners)."""
    n = len(pol); out = []
    nr = []
    for i in range(n):
        e = pol[(i + 1) % n] - pol[i]
        nr.append(np.array((-e[1], e[0])) / np.linalg.norm(e))
    for i in range(n):
        a, c = nr[i - 1], nr[i]
        out.append(pol[i] + (a + c) * (d / (1 + np.dot(a, c))))
    return out


def centroid(pol):
    A = 0; C = np.zeros(2)
    for i in range(len(pol)):
        p, q = pol[i], pol[(i + 1) % len(pol)]
        cr = p[0] * q[1] - q[0] * p[1]
        A += cr; C += (p + q) * cr
    return C / (3 * A)


def scaled(pol, k, c):
    return [c + (p - c) * k for p in pol]

# ---------------------------------------------------------------- mesh building

class B:
    """A bmesh with one UV layer; faces carry a material index."""
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UV')

    def tris(self):
        return sum(len(f.verts) - 2 for f in self.bm.faces)


def newell(pts):
    n = Vector()
    for i, p in enumerate(pts):
        q = pts[(i + 1) % len(pts)]
        n += Vector(((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y)))
    return n.normalized()


def face_frame(n):
    up = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((0, 1, 0))
    v = (up - n * up.dot(n)).normalized()
    return v.cross(n), v


def F(b, pts, name, outward, mat=0):
    """A convex face through pts (flipped to face `outward`), fanned into triangles, mapped onto region `name`."""
    pts = [Vector(p) for p in pts]
    n = newell(pts)
    if n.dot(Vector(outward)) < 0: pts.reverse(); n = -n
    fu, fv = face_frame(n)
    us = [p.dot(fu) for p in pts]; vs = [p.dot(fv) for p in pts]
    u0, u1, v0, v1 = min(us), max(us), min(vs), max(vs)
    r = REG[name]
    uv = [(r[0] + (r[2] - r[0]) * (p.dot(fu) - u0) / max(u1 - u0, 1e-6),
           r[1] + (r[3] - r[1]) * (p.dot(fv) - v0) / max(v1 - v0, 1e-6)) for p in pts]
    vs_ = [b.bm.verts.new(p) for p in pts]
    groups = [list(range(len(pts)))] if len(pts) <= 4 else [[0, k, k + 1] for k in range(1, len(pts) - 1)]
    for g in groups:
        f = b.bm.faces.new([vs_[k] for k in g])
        f.smooth = False; f.material_index = mat
        f.normal_update()
        for loop, k in zip(f.loops, g): loop[b.uv].uv = uv[k]


def band(b, r0, r1, name, centre, mat=0, inward=False):
    """Quads between two rings of points, facing away from (or towards) the axis point `centre`."""
    n = len(r0)
    for i in range(n):
        q = [Vector(r0[i]), Vector(r0[(i + 1) % n]), Vector(r1[(i + 1) % n]), Vector(r1[i])]
        m = sum(q, Vector()) / 4
        out = m - Vector(centre)
        F(b, q, name, -out if inward else out, mat)


def ring(r, z, n=SEG, rot=math.pi / SEG):
    return [Vector((r * math.cos(2 * math.pi * k / n + rot), r * math.sin(2 * math.pi * k / n + rot), z)) for k in range(n)]


def prism(b, rings, name, capname=None):
    """A closed solid through rings (top to bottom along -Z here), its two ends capped."""
    for a, c in zip(rings, rings[1:]):
        band(b, a, c, name, (0, 0, (a[0].z + c[0].z) / 2))
    F(b, rings[0], capname or name, (0, 0, 1) if rings[0][0].z > rings[-1][0].z else (0, 0, -1))
    F(b, rings[-1], capname or name, (0, 0, -1) if rings[0][0].z > rings[-1][0].z else (0, 0, 1))

# ---------------------------------------------------------------- the body, the mines

def to3(f, p2, z):
    """Face-frame (x, y, z) to world: f = (foot, u, v, n)."""
    foot, u, v, n = f
    return foot + u * p2[0] + v * p2[1] + n * z


def mine(f, pol):
    """One mine, in its own object's frame (origin at the outer face's centre, +Z out). Returns (B, origin, rotation)."""
    foot, u, v, n = f
    s = lambda z: [p * (R_IN + z) / R_IN for p in pol]       # the face's outline carried out radially to height z
    outline = lambda z: offset(s(z), GAP)
    table = offset(outline(H), CH)
    tc = centroid(table)
    rim = offset(pol, ES + EPS)
    rc = centroid(rim)
    mid = scaled(rim, PAV[1], rc)

    def L(p2, z): return Vector((p2[0] - tc[0], p2[1] - tc[1], z - H))
    b, fb = B(), B()
    up, down = Vector((0, 0, 1)), Vector((0, 0, -1))
    F(fb, [L(p, H) for p in table], 'table', up)
    top, low = outline(H - CH), outline(ZB)
    band(b, [L(p, H) for p in table], [L(p, H - CH) for p in top], 'chamfer', Vector((0, 0, -CH - 0.01)))
    band(b, [L(p, H - CH) for p in top], [L(p, ZB) for p in low], 'side', Vector((0, 0, (ZB + H - CH) / 2 - H)))
    m = len(pol)
    for i in range(m):                                    # the underside, from the sides in to the pavilion's rim
        j = (i + 1) % m
        F(b, [L(low[i], ZB), L(low[j], ZB), L(rim[j], ZB), L(rim[i], ZB)], 'under', down)
    apex = L(rc, PAV[2])
    for i in range(m):
        j = (i + 1) % m
        q = [L(rim[i], ZB), L(rim[j], ZB), L(mid[j], PAV[0]), L(mid[i], PAV[0])]
        F(b, q, 'pav', sum(q, Vector()) / 4 - L(rc, -0.03))
        t = [L(mid[i], PAV[0]), L(mid[j], PAV[0]), apex]
        F(b, t, 'pav', sum(t, Vector()) / 3 - L(rc, -0.03))
    origin = to3(f, tc, H)
    rot = Matrix([list(u), list(v), list(n)]).transposed()                   # columns: local x, y, z
    return b, fb, origin, rot, (rim, mid, rc)


def pit(b, f, pol, pol3):
    """The core round one mine: the face's ledge (face edge to pit rim) and the pit (rim, break, point)."""
    foot, u, v, n = f
    rim = offset(pol, ES)
    rc = centroid(offset(pol, ES + EPS))                  # (the pavilion's axis)
    mid = scaled(rim, PIT[1], rc)
    m = len(pol)
    W = lambda p2, z: Vector(to3(f, p2, z))
    nv = Vector(n)
    for i in range(m):
        j = (i + 1) % m
        F(b, [Vector(pol3[i]), Vector(pol3[j]), W(rim[j], 0), W(rim[i], 0)], 'ledge', nv)
    apex = W(rc, PIT[2])
    axis = W(rc, -0.03)
    for i in range(m):
        j = (i + 1) % m
        q = [W(rim[i], 0), W(rim[j], 0), W(mid[j], PIT[0]), W(mid[i], PIT[0])]
        F(b, q, 'pit', axis - sum(q, Vector()) / 4)       # (pit walls face into the hole)
        t = [W(mid[i], PIT[0]), W(mid[j], PIT[0]), apex]
        F(b, t, 'pit', axis - sum(t, Vector()) / 3)
    return rim, mid, rc


def clearance(f, pav, pitg):
    """Smallest distance from the pavilion's corners to the pit's walls (the pavilion is convex, so its corners are
    where it comes closest); negative = it pokes through."""
    rim, mid, rc = pav
    prim, pmid, prc = pitg
    pv = [np.array((*p, ZB)) for p in rim] + [np.array((*p, PAV[0])) for p in mid] + [np.array((*rc, PAV[2]))]
    planes = []
    m = len(prim)
    apex = np.array((*prc, PIT[2]))
    for i in range(m):
        j = (i + 1) % m
        for tri in ((np.array((*prim[i], 0)), np.array((*prim[j], 0)), np.array((*pmid[j], PIT[0]))),
                    (np.array((*pmid[i], PIT[0])), np.array((*pmid[j], PIT[0])), apex)):
            nn = np.cross(tri[1] - tri[0], tri[2] - tri[0]); nn /= np.linalg.norm(nn)
            if np.dot(nn, np.array((*prc, -0.03)) - tri[0]) < 0: nn = -nn     # (pointing into the pit)
            planes.append((nn, tri[0]))
    return min(min(np.dot(nn, p - p0) for nn, p0 in planes) for p in pv)


def plain_face(b, f, pol3, name):
    F(b, [Vector(p) for p in pol3], name, Vector(f[3]))

# ---------------------------------------------------------------- the lug and the engine

def lug(f, pol):
    """A faceted pedestal on the lug face and a chamfered plate on it, long along Z; its outer face is the mount."""
    b = B()
    foot, u, v, n = f
    W = lambda p2, z: Vector(to3(f, p2, z))
    nv = Vector(n)
    base = offset(pol, 0.016); topp = offset(pol, 0.034)
    lo = [W(p, -0.004) for p in base]; hi = [W(p, 0.028) for p in topp]
    band(b, lo, hi, 'lug', W((0, 0), 0.01))
    F(b, hi, 'lug', nv); F(b, lo, 'lug', -nv)
    # the plate: 7 cm across (x = u), 16 cm along Z (y = v), chamfered all round its outer edge
    def rect(a, c, ch):
        return [np.array(p) for p in ((-a + ch, -c), (a - ch, -c), (a, -c + ch), (a, c - ch), (a - ch, c), (-a + ch, c), (-a, c - ch), (-a, -c + ch))]
    z0, z1, zc = 0.024, LUG_FACE - R_IN, 0.008
    r0 = [W(p, z0) for p in rect(0.035, 0.08, 0.01)]
    r1 = [W(p, z1 - zc) for p in rect(0.035, 0.08, 0.01)]
    r2 = [W(p, z1) for p in offset(rect(0.035, 0.08, 0.01), zc)]
    band(b, r0, r1, 'lugplate', W((0, 0), z0))
    band(b, r1, r2, 'lug', W((0, 0), z1 - zc))
    F(b, r2, 'lugplate', nv); F(b, r0, 'lugplate', -nv)
    return b


def engine():
    b = B()
    prism(b, [ring(PLATE_R, PLATE_Z[0]), ring(PLATE_R, PLATE_Z[1])], 'housingdark')
    prism(b, [ring(r, z) for z, r in HOUS], 'housing', 'housingdark')
    # The bell: outside down to the lip, the lip, the inside back up to the throat ring (where the glow takes over).
    outs = [ring(r, z) for z, r in BELL_OUT]
    ins = [ring(r, z) for z, r in BELL_IN]
    F(b, outs[0], 'bell', (0, 0, 1))                       # (inside the housing)
    for a, c in zip(outs, outs[1:]):
        band(b, a, c, 'bell', (0, 0, (a[0].z + c[0].z) / 2))
    band(b, outs[-1], ins[0], 'bell', (0, 0, JET_Z + 0.02), inward=False)
    for a, c in zip(ins, ins[1:]):
        band(b, a, c, 'bellin', (0, 0, (a[0].z + c[0].z) / 2), inward=True)
    return b


def engine_glow():
    b = B()
    prism(b, [ring(RING_R, RING_Z[0]), ring(RING_R, RING_Z[1])], 'emit')
    last = ring(BELL_IN[-1][1], BELL_IN[-1][0]); th = ring(THROAT[1], THROAT[0])
    band(b, last, th, 'emit', (0, 0, (last[0].z + th[0].z) / 2), inward=True)
    F(b, th, 'emit', (0, 0, -1))
    return b

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, SEED); fine = mulib.value_noise(N, N, 160, SEED + 1)

    def paint(i, c, rim, g, glow=None):
        cc, rr = i % 8, i // 8
        x0, x1, y0, y1 = cc * N // 8, (cc + 1) * N // 8, rr * N // 4, (rr + 1) * N // 4
        reg = slot_rect(i)
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = np.clip(((xx + 0.5) / N - reg[0]) / (reg[2] - reg[0]), 0, 1); t = np.clip(((yy + 0.5) / N - reg[1]) / (reg[3] - reg[1]), 0, 1)
        d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t) * 0.5)
        edge = np.clip(1 - d / 0.07, 0, 1) ** 1.5
        wear = edge * (0.6 + 0.8 * fine[y0:y1, x0:x1])
        col = np.array(c) * (0.93 + 0.1 * grain[y0:y1, x0:x1, None])
        col = col * (1 + (rim - 1) * np.clip(wear, 0, 1)[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g * (1 + 0.25 * edge)
        hg[y0:y1, x0:x1] = (np.clip(d / 0.07, 0, 1) * 2 if rim != 1 else 0) + grain[y0:y1, x0:x1] * 0.4
        if glow is not None:
            em[y0:y1, x0:x1] = np.array(glow) * (0.85 + 0.15 * (1 - edge))[..., None]

    steel = np.array((0.95, 0.98, 1.0))
    spec = {'table': (0.33, 1.0, 0.55), 'chamfer': (0.47, 1.12, 0.7), 'side': (0.35, 1.15, 0.5),
            'under': (0.22, 1.0, 0.35), 'pav': (0.31, 1.0, 0.6), 'ledge': (0.26, 1.0, 0.35), 'pit': (0.12, 1.0, 0.25),
            'housing': (0.39, 1.3, 0.5), 'housingdark': (0.27, 1.35, 0.45), 'bell': (0.31, 1.25, 0.55),
            'bellin': (0.10, 1.0, 0.3), 'emit': (0.4, 1.0, 0.9), 'lug': (0.37, 1.3, 0.5), 'lugplate': (0.29, 1.35, 0.45),
            'plain': (0.28, 1.0, 0.4)}
    for name, (c, rim, g) in spec.items():
        col = (0.38, 0.62, 1.0) if name == 'emit' else tuple(steel * c)
        paint(SW[name], col, rim, g, (0.8, 0.92, 1.0) if name == 'emit' else None)
    main = mulib.save_png('AerialMinefield', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('AerialMinefield_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('AerialMinefield_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- main

def obj(name, b, mats, parent):
    me = bpy.data.meshes.new(name)
    b.bm.to_mesh(me); b.bm.free()
    for m in mats: me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('AerialMinefield', tex, nrm, glow, spec=0.45, shininess=0.5)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(BLUE * 0.4), 1)
    face_mat = mulib.ksp_material('MineFace', tex, nrm, None, spec=0.45, shininess=0.5)

    P = points()
    polys = faces_of(P, merge=0.03)
    frames, pols2 = [], []
    for i, p in enumerate(P):
        u, v = frame(p)
        foot = p * R_IN
        frames.append((foot, u, v, p))
        pols2.append([np.array((np.dot(c - foot, u), np.dot(c - foot, v))) for c in polys[i]])
    edges = [np.linalg.norm(pl[k] - pl[k - 1]) for pl in pols2 for k in range(len(pl))]
    sides = {}
    for pl in pols2: sides[len(pl)] = sides.get(len(pl), 0) + 1

    model = mulib.root('model')
    spinner = mulib.empty('spinner', model, (0, 0, 0))
    core = B()
    plain_face(core, frames[0], polys[0], 'plain')
    plain_face(core, frames[1], polys[1], 'plain')
    mines, faces, worst = [], [], 1.0
    order = sorted(range(2, len(P)), key=lambda i: (-P[i][2], math.atan2(P[i][1], P[i][0])))  # top down
    for k, i in enumerate(order):
        pitg = pit(core, frames[i], pols2[i], polys[i])
        mb, fb, origin, rot, pav = mine(frames[i], pols2[i])
        cl = clearance(frames[i], pav, pitg)
        if cl < 0.002: print(f'  tight: face {i} ({len(pols2[i])} sides) {cl*1000:.1f} mm')
        worst = min(worst, cl)
        ob = obj(f'mine{k:02d}', mb, (mat,), spinner)
        faces.append(obj(f'face{k:02d}', fb, (face_mat,), ob))
        ob.rotation_mode = 'QUATERNION'
        ob.rotation_quaternion = rot.to_quaternion()
        ob.location = Vector(origin)
        mines.append(ob)
    cob = obj('core', core, (mat,), spinner)
    lob = obj('lug', lug(frames[1], pols2[1]), (mat,), spinner)
    eob = obj('engine', engine(), (mat,), model)
    gg = mulib.empty('glow', model, (0, 0, 0))
    gob = obj('engineGlow', engine_glow(), (mat,), gg)
    mulib.empty('jetTransform', model, (0, 0, JET_Z), (math.pi, 0, 0))

    names = sorted(m.name for m in mines)
    assert names == [f'mine{k:02d}' for k in range(N_MINES)], names
    obs = [cob, lob, eob, gob] + mines + faces
    total = sum(tris(x) for x in obs)
    bpy.context.view_layer.update()
    lo = Vector((1e9,) * 3); hi = -lo
    for ob in obs:
        for v in ob.data.vertices:
            w = ob.matrix_world @ v.co
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    print(f'Aerial minefield: {total} triangles (core {tris(cob)}, mines {sum(tris(m) for m in mines + faces)}, lug {tris(lob)}, '
          f'engine {tris(eob)}, glow {tris(gob)}); x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}')
    print(f'faces by sides: {dict(sorted(sides.items()))}; edges {min(edges):.3f}..{max(edges):.3f} m; '
          f'smallest pavilion-to-pit clearance {worst * 1000:.1f} mm; {len(mines)} mines')
    # Collider: one convex hull round the ball, the lug's plate and the bell.
    g = math.pi * (3 - math.sqrt(5)); pts = []
    for i in range(56):
        z = 1 - 2 * (i + 0.5) / 56; r = math.sqrt(1 - z * z)
        pts.append(Vector((r * math.cos(g * i), r * math.sin(g * i), z)) * 0.625)
    pts += [Vector((x, -LUG_FACE, z)) for x in (-0.035, 0.035) for z in (-0.08, 0.08)]
    pts += ring(0.078, JET_Z, 8)
    col = mulib.hull_collider(model, pts)
    print(f'collider: {len(col.data.polygons)} faces')
    mulib.export(model, os.path.join(out, 'model.mu'))

    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*BLUE, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 3

        def show(hide=()):
            def f():
                for i, m in enumerate(mines): m.hide_render = faces[i].hide_render = i in hide
            return f
        some = set(range(0, 100, 3))
        mulib.render_previews(o['preview'], [
            ('minefield-side.png', (3.6, -2.4, 1.3), show()),
            ('minefield-front.png', (-2.2, -3.8, 0.2), show(), (0, -0.1, -0.05)),
            ('minefield-below.png', (1.6, -1.9, -2.6), show(), (0, 0, -0.2)),
            ('minefield-holes.png', (3.6, -2.4, 1.3), show(set(range(100)))),
            ('minefield-some-gone.png', (2.8, 2.6, 1.6), show(some)),
            ('minefield-closeup.png', (1.05, 0.95, 0.8), show({k for k in range(100) if k % 4 == 1}), (0.3, 0.3, 0.3)),
            ('minefield-engine.png', (0.75, -0.9, -1.25), show(), (0, 0, -0.66)),
            ('minefield-lug.png', (0.6, -1.4, 0.35), show(), (0, -0.62, 0)),
        ])


main()
