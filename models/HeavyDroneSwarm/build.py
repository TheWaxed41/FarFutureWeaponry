"""G-60 Heavy Drone Swarm (Optical) (Bobleft Weaponry Co.): a chamfered gunmetal box, 1.48 m x 0.68 m x 0.70 m, whose
top deck carries ten launch tubes (5 x 2, 0.2 m bore, the same as the G-50's) with raised collars. In each tube sits a
heavy anti-armour seeker drone: a slim faceted body with four rotor arms folded down flat against it, under a wide
armoured cap (a stepped 12-sided shaped-charge dome, 0.26 m across, with a seeker/fuze probe and a blue status light)
that rests just above the tube's collar. Raised side plates carry "BOBLEFT" and "G-60" stencils; the ends have grab
handles, an umbilical connector and lifting eyes on the upper chamfers. The pod mounts by its flat bottom face.

Run with tools/model.py HeavyDroneSwarm. Writes model.mu, HeavyDroneSwarm.png (+_NRM, _Emissive).

Axes (Blender; io_object_mu writes Blender (x, y, z) as Unity (x, z, y)): the box's centre is the origin; the 5-tube
rows run along X, the two rows sit at y = +-0.15 (Unity z), the tubes open upwards (+Z, Unity +Y). The bottom face is
z = -AZ (Unity y = -AZ, the attach plane).
Hierarchy (children of the model root):
- "pod": the box, tubes, deck, plates, handles. Material "HeavyDroneSwarm".
- "drone00".."drone09" (meshes: body, neck, hinge clevises, cap, probe; origin at the drone's centre, identity
  rotation; numbered along +X, row y = -0.15 first). Children:
    "droneNN_light" (status light, material "HeavyDroneSwarmGlow", default _EmissiveColor 0.4 x BLUE),
    "droneNN_arm0".."droneNN_arm3" (empties at the hinge pins; rotated about the drone's Z by 45 + 90 k deg so their
    local X points radially out), each with "droneNN_strutK" (the arm, hinge barrel and motor) and "droneNN_propK"
    (the rotor, origin at its hub, spinning about its local Z = Unity +Y).
  Arms are stowed folded down; unfolding = rotating the hinge about its local Blender -Y by 90 deg, i.e. in Unity:
  hinge.localRotation = rest * Quaternion.AngleAxis(+90, Vector3.forward) (local +Z).
- "aimYaw" (empty, identity, centre of the top face) > "aimPitch" (identity) > "fireTransform" (identity).
- "collider": one convex hull round the box.
Texture (1024 x 1024): v 0-0.5 thirty-two swatches (8 x 4), each flat face mapped onto a whole swatch (the deck cells
by plan position, so each tube cell reads as one panel); v 0.5-1 the two stencil plates "BOBLEFT" (u 0-0.5) and
"G-60" (u 0.5-1).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

import mulib

# ---------------------------------------------------------------- sizes (m)

AX, AY, AZ = 0.74, 0.34, 0.35   # half sizes of the box
C = 0.04                        # chamfer of the long (X) edges
CE = 0.04                       # chamfer of the end edges
PX, PY = 0.28, 0.30             # tube pitch (cells of the deck)
NX, NY = 5, 2
HOLE_R = 0.10                   # tube bore (24-gon circumradius)
COL_R = 0.122                   # the collar's outer radius (the deck's hole)
COL_TOP = AZ + 0.015            # the collar's top
FLOOR = -0.30                   # the tube floor
SEG = 24
# The drone (world z, for a drone standing in its tube)
CAP0 = COL_TOP + 0.012          # the cap's underside
CAP_R = 0.13                    # the cap's circumradius (12-gon)
CAP_TOP = CAP0 + 0.105
BOT = FLOOR + 0.012             # the drone's bottom
DRONE_C = round((BOT + CAP_TOP) / 2, 3)   # the drone's centre (its origin)
SQ, DIAG = 0.064, 0.052        # upper body: half width across its faces, apothem of its corner flats (the arms')
PACK_R, PACK_TOP = 0.080, 0.015   # the lower power pack: radius (12-gon), top (world z)
NECK_R = 0.036
R_P = 0.064                     # hinge pins: radius from the drone's axis
ZP = CAP0 - 0.018               # ... height
ARM_L = 0.26                    # pin to arm tip
ARM_W, ARM_T = 0.034, 0.014     # arm width (tangential), thickness
MOTOR_Z = ARM_L - 0.018         # motor centre, down the arm from the pin
HUB_X = 0.016                   # rotor hub: out from the arm's centreline (the rotor's axis when folded)
BLADE = 0.080                   # rotor blade reach from the hub
ARM_ANG = [math.radians(45 + 90 * k) for k in range(4)]
BLUE = np.array([70, 150, 255]) / 255
SEED = 60
TEX = 1024

SLOTS = ['hull', 'hullch', 'deck', 'panel', 'panelch', 'trim', 'bolt', 'tube',
         'floor', 'collar', 'eye', 'handle', 'conn', 'socket', 'pusher', 'bottom',
         'cap', 'capch', 'skirt', 'captop', 'probe', 'lens', 'body', 'bodydark',
         'band', 'arm', 'armch', 'motor', 'blade', 'hub', 'clevis', 'light']


def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.125, 1 / 8, 0.125
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for i, k in enumerate(SLOTS)}
STENCIL_PAD = 0.03
REG['bobleft'] = (0.0 + STENCIL_PAD / 2, 0.5 + STENCIL_PAD / 2, 0.5 - STENCIL_PAD / 2, 1.0 - STENCIL_PAD / 2)
REG['g60'] = (0.5 + STENCIL_PAD / 2, 0.5 + STENCIL_PAD / 2, 1.0 - STENCIL_PAD / 2, 1.0 - STENCIL_PAD / 2)

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

# ---------------------------------------------------------------- faces (as in StoneBurner/build.py)

class B:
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
    up = Z if abs(n.z) < 0.9 else Y
    v = (up - n * up.dot(n)).normalized()
    return v.cross(n), v


def F(b, pts, name, outward, uvs=None):
    """A convex face through pts (flipped to face `outward`), fanned into triangles, mapped onto region `name` whole
    (or by uvs: fractions (s, t) of the region per point)."""
    pts = [Vector(p) for p in pts]
    n = newell(pts)
    if n.dot(Vector(outward)) < 0:
        pts.reverse(); n = -n
        if uvs: uvs = list(reversed(uvs))
    r = REG[name]
    if uvs is None:
        fu, fv = face_frame(n)
        us = [p.dot(fu) for p in pts]; vs = [p.dot(fv) for p in pts]
        u0, u1, v0, v1 = min(us), max(us), min(vs), max(vs)
        uvs = [((p.dot(fu) - u0) / max(u1 - u0, 1e-6), (p.dot(fv) - v0) / max(v1 - v0, 1e-6)) for p in pts]
    uv = [(r[0] + (r[2] - r[0]) * s, r[1] + (r[3] - r[1]) * t) for s, t in uvs]
    vs_ = [b.bm.verts.new(p) for p in pts]
    groups = [list(range(len(pts)))] if len(pts) <= 4 else [[0, k, k + 1] for k in range(1, len(pts) - 1)]
    for g in groups:
        f = b.bm.faces.new([vs_[k] for k in g])
        f.smooth = False
        f.normal_update()
        for loop, k in zip(f.loops, g): loop[b.uv].uv = uv[k]


def rect_ring(c, U, V, N, hu, hv, k, d, h):
    """A rectangle (corners cut by k) offset outward by d, at height h along N from its centre c."""
    hu, hv = hu + d, hv + d
    o = Vector(c) + N * h
    if k <= 1e-6:
        return [o + U * a + V * bb for a, bb in ((hu, -hv), (hu, hv), (-hu, hv), (-hu, -hv))]
    k = max(k + d * (2 - math.sqrt(2)), 0.002)
    pts = ((hu, -hv + k), (hu, hv - k), (hu - k, hv), (-hu + k, hv), (-hu, hv - k), (-hu, -hv + k), (-hu + k, -hv), (hu - k, -hv))
    return [o + U * a + V * bb for a, bb in pts]


def loft(b, rings, prof, axis_pt, N, cap=None, cap0=None):
    """Bands between rings (one per profile point (d, h, name)); each band faces (dh, -dd) in (radial, N), i.e. the
    solid lies on the right walking the profile. cap/cap0: swatch for the last/first ring's face, facing +N/-N."""
    for i in range(1, len(rings)):
        (d0, h0, _), (d1, h1, name) = prof[i - 1], prof[i]
        nd, nh = h1 - h0, -(d1 - d0)
        ra, rb = rings[i - 1], rings[i]
        n = len(ra)
        for j in range(n):
            q = [ra[j], ra[(j + 1) % n], rb[(j + 1) % n], rb[j]]
            if (q[0] - q[1]).length < 1e-6 and (q[2] - q[3]).length < 1e-6: continue
            m = sum(q, Vector()) / 4
            ax = Vector(axis_pt) + N * (m - Vector(axis_pt)).dot(N)
            rad = (m - ax).normalized()
            F(b, q, name, rad * nd + N * nh)
    if cap: F(b, rings[-1], cap, N)
    if cap0: F(b, rings[0], cap0, -N)


def rloft(b, c, N, U, hu, hv, k, prof, cap=None, cap0=None):
    N, U = Vector(N), Vector(U); V = N.cross(U)
    rings = [rect_ring(c, U, V, N, hu, hv, k, d, h) for d, h, _ in prof]
    loft(b, rings, prof, c, N, cap, cap0)


def lathe(b, c, N, U, prof, seg=16, cap=None, cap0=None, rot=0.0):
    N, U = Vector(N), Vector(U); V = N.cross(U)
    th = [2 * math.pi * j / seg + rot for j in range(seg)]
    rings = [[Vector(c) + N * h + (U * math.cos(t) + V * math.sin(t)) * r for t in th] for r, h, _ in prof]
    loft(b, rings, prof, c, N, cap, cap0)


def plate(b, c, N, U, hu, hv, k=0.0, h0=-0.01, h1=0.02, ch=0.008, side='panelch', top='panel'):
    """A raised chamfered plate on a surface (its base sunk below it)."""
    rloft(b, c, N, U, hu, hv, k, [(0, h0, None), (0, h1 - ch, side), (-ch, h1, side)], top)


def bolt(b, c, N, h0, h1, r=0.014, name='bolt'):
    N = Vector(N)
    U = X if abs(N.x) < 0.9 else Y
    lathe(b, Vector(c), N, U, [(r, h0, None), (r, h1 - 0.003, name), (r - 0.003, h1, name)], 6, cap=name)


def box(b, c, size, axes, name):
    c = Vector(c); ax = [Vector(a) for a in axes]
    pts = [c + ax[0] * (sx * size[0] / 2) + ax[1] * (sy * size[1] / 2) + ax[2] * (sz * size[2] / 2)
           for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
    for f in ((4, 5, 7, 6), (0, 1, 3, 2), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)):
        q = [pts[i] for i in f]
        F(b, q, name, sum(q, Vector()) / 4 - c)


def eye(b, base, A_, N, T, half_w, zc, R, hole, thick, name='eye'):
    """An eye lug standing on a surface: a D-shaped plate in the (A_, N) plane, thick along T, its hole's centre zc
    above `base` along N; its foot sunk 5 mm into the surface."""
    base = Vector(base); A_, N, T = Vector(A_), Vector(N), Vector(T)
    foot = -0.005
    ca = math.atan2(foot - zc, half_w)
    angs = [math.pi * i / 8 for i in range(9)] + [math.pi - ca, 1.5 * math.pi, 2 * math.pi + ca]
    angs = sorted(set(round(a, 9) for a in angs))

    def outer(a):
        if a <= math.pi + 1e-9:
            return Vector((R * math.cos(a), zc + R * math.sin(a)))
        d = Vector((math.cos(a), math.sin(a)))
        ts = []
        if abs(d.x) > 1e-9: ts.append(half_w / abs(d.x))
        if d.y < -1e-9: ts.append((zc - foot) / -d.y)
        t = min(ts)
        return Vector((d.x * t, zc + d.y * t))
    P2 = lambda p, s: base + A_ * p.x + N * p.y + T * (s * thick / 2)
    out = [outer(a) for a in angs]
    inn = [Vector((hole * math.cos(a), zc + hole * math.sin(a))) for a in angs]
    n = len(angs)
    cen = base + N * zc
    for i in range(n):
        j = (i + 1) % n
        for s in (1, -1):
            F(b, [P2(out[i], s), P2(out[j], s), P2(inn[j], s), P2(inn[i], s)], name, T * s)
        q = [P2(out[i], 1), P2(out[j], 1), P2(out[j], -1), P2(out[i], -1)]
        F(b, q, name, sum(q, Vector()) / 4 - cen)
        q = [P2(inn[i], 1), P2(inn[j], 1), P2(inn[j], -1), P2(inn[i], -1)]
        F(b, q, name, cen - sum(q, Vector()) / 4)

# ---------------------------------------------------------------- the pod

def octagon(hy, hz, c, x):
    ky, kz = hy - c, hz - c
    return [Vector(p) for p in ((x, hy, -kz), (x, hy, kz), (x, ky, hz), (x, -ky, hz), (x, -hy, kz), (x, -hy, -kz),
                                (x, -ky, -hz), (x, ky, -hz))]


def hull_rings():
    ce_c = C - CE * (2 - math.sqrt(2))
    return [octagon(AY - CE, AZ - CE, ce_c, -AX), octagon(AY, AZ, C, -AX + CE), octagon(AY, AZ, C, AX - CE),
            octagon(AY - CE, AZ - CE, ce_c, AX)]


def tube_centres():
    return [((i - (NX - 1) / 2) * PX, (j - (NY - 1) / 2) * PY) for j in range(NY) for i in range(NX)]


def hull(b):
    rings = hull_rings()
    for i in range(3):
        for j in range(8):
            if i == 1 and j == 2: continue                   # the deck: cut into tube cells
            q = [rings[i][j], rings[i][(j + 1) % 8], rings[i + 1][(j + 1) % 8], rings[i + 1][j]]
            m = sum(q, Vector()) / 4
            name = ('bottom' if j == 6 else 'hull') if j % 2 == 0 else 'hullch'
            F(b, q, name, m - Vector((m.x, 0, 0)) + X * (0.5 * m.x if i != 1 else 0))
    F(b, rings[0], 'hull', -X); F(b, rings[3], 'hull', X)


def deck_cell(b, cx, cy):
    """One deck cell (PX x PY) round a hole of radius COL_R: faces from the hole's edges out to the cell's border."""
    hx, hy = PX / 2, PY / 2
    corners = [(math.atan2(sy * hy, sx * hx) % (2 * math.pi), Vector((cx + sx * hx, cy + sy * hy, AZ)))
               for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    uvf = lambda p: ((p.x - (cx - hx)) / PX, (p.y - (cy - hy)) / PY)
    th = [2 * math.pi * k / SEG for k in range(SEG + 1)]

    def proj(t):
        d = Vector((math.cos(t), math.sin(t), 0))
        s = min(hx / max(abs(d.x), 1e-9), hy / max(abs(d.y), 1e-9))
        return Vector((cx, cy, AZ)) + d * s
    for k in range(SEG):
        t0, t1 = th[k], th[k + 1]
        h0 = Vector((cx + COL_R * math.cos(t0), cy + COL_R * math.sin(t0), AZ))
        h1 = Vector((cx + COL_R * math.cos(t1), cy + COL_R * math.sin(t1), AZ))
        pts = [h0, proj(t0)] + [p for a, p in corners if t0 + 1e-9 < a < t1 - 1e-9] + [proj(t1), h1]
        F(b, pts, 'deck', Z, [uvf(p) for p in pts])


def tubes(b):
    for cx, cy in tube_centres():
        deck_cell(b, cx, cy)
        c = Vector((cx, cy, 0))
        # collar (sunk 1 cm into the deck) and bore, down to the floor
        lathe(b, c, Z, X, [(COL_R, AZ - 0.01, None), (COL_R, COL_TOP - 0.004, 'collar'), (COL_R - 0.004, COL_TOP, 'collar'),
                           (HOLE_R + 0.004, COL_TOP, 'collar'), (HOLE_R, COL_TOP - 0.004, 'collar'), (HOLE_R, FLOOR, 'tube')],
              SEG, cap='floor')
        # the ejector's pusher plate on the floor
        lathe(b, c, Z, X, [(0.064, FLOOR - 0.004, None), (0.064, FLOOR + 0.006, 'pusher'), (0.060, FLOOR + 0.009, 'pusher')],
              12, cap='pusher', rot=math.pi / 12)
    # bolts where four deck cells meet
    for i in range(1, NX):
        x = -AX + CE + i * PX
        bolt(b, (x, 0, AZ), Z, -0.004, 0.009, 0.014)


def side_plates(b):
    """The raised stencil plates on both sides, their bolts, and a bolt row on the upper chamfers."""
    HU, HV, ZC = 0.30, 0.19, -0.02
    for sy in (1, -1):
        N = Y * sy
        for xc, top in ((0.335 * sy, 'bobleft'), (-0.335 * sy, 'g60')):
            c = Vector((xc, 0, ZC))
            plate(b, c, N, X, HU, HV, 0.03, AY - 0.008, AY + 0.016, 0.008, 'panelch', top)
            for dx in (-HU + 0.035, HU - 0.035):
                for dz in (-HV + 0.035, HV - 0.035):
                    bolt(b, (xc + dx, 0, ZC + dz), N, AY + 0.012, AY + 0.026, 0.012)
        # the narrow seam plate between the two, with a cable conduit clamp
        plate(b, Vector((0, 0, ZC)), N, Z, HV, 0.016, 0.0, AY - 0.008, AY + 0.010, 0.005, 'trim', 'trim')
        # a reinforcing strip along the bottom of each side
        plate(b, Vector((0, 0, -AZ + C + 0.045)), N, X, AX - CE - 0.04, 0.025, 0.012, AY - 0.008, AY + 0.012, 0.006, 'trim', 'trim')
        for i in range(7):
            x = -0.60 + 1.2 * i / 6
            bolt(b, (x, 0, -AZ + C + 0.045), N, AY + 0.008, AY + 0.020, 0.011)


def ends(b):
    """Each end: a raised plate with two grab handles and an umbilical connector; lifting eyes on the top chamfer."""
    for sx in (1, -1):
        N = X * sx
        c = Vector((0, 0, -0.02))
        plate(b, c, N, Y, AY - CE - 0.03, AZ - CE - 0.06, 0.04, AX - 0.008, AX + 0.016, 0.008, 'panelch', 'panel')
        top = AX + 0.016
        for dy in (-0.22, 0.22):
            for dz in (-0.19, 0.15):
                bolt(b, (0, dy, -0.02 + dz), N, top - 0.004, top + 0.010, 0.012)
            # grab handle: two standoffs and a bar
            for dz in (-0.12, 0.08):
                box(b, (sx * (top + 0.02), dy, -0.02 + dz), (0.044, 0.03, 0.03), (X, Y, Z), 'handle')
            box(b, (sx * (top + 0.05), dy, -0.04), (0.024, 0.026, 0.26), (X, Y, Z), 'handle')
        # umbilical connector: a square housing with a round socket
        plate(b, Vector((0, 0, 0.02)), N, Y, 0.075, 0.075, 0.015, top - 0.004, top + 0.034, 0.008, 'conn', 'conn')
        lathe(b, Vector((sx * (top + 0.034), 0, 0.02)), N, Y, [(0.045, -0.004, None), (0.045, 0.014, 'socket'),
                                                              (0.038, 0.018, 'socket'), (0.026, 0.018, 'socket'),
                                                              (0.026, 0.008, 'socket')], 12, cap='lens', rot=math.pi / 12)
        for dy in (-0.055, 0.055):
            for dz in (-0.055, 0.055):
                bolt(b, (0, dy, 0.02 + dz), N, top + 0.03, top + 0.04, 0.008)
        # lifting eyes on the upper end chamfer
        Nn = Vector((sx, 0, 1)).normalized()
        mid = Vector((sx * (AX - CE / 2), 0, AZ - CE / 2))
        T = Y
        for y in (-0.20, 0.20):
            cc = mid + Y * y
            rloft(b, cc, Nn, Y, 0.06, 0.016, 0.008, [(0, -0.008, None), (0, 0.008, 'eye'), (-0.005, 0.013, 'eye')], 'trim')
            eye(b, cc + Nn * 0.013, Y, Nn, Nn.cross(Y), 0.034, 0.03, 0.03, 0.014, 0.018)

# ---------------------------------------------------------------- the drone (drone frame: origin at its centre)

def dz(z):
    return z - DRONE_C


def drone_body():
    b = B()
    o = Vector((0, 0, 0))
    # the power pack: tail chamfer, bands, top chamfer
    lathe(b, o, Z, X, [(0.058, dz(BOT), None), (PACK_R, dz(BOT + 0.022), 'bodydark'), (PACK_R, dz(-0.035), 'body'), (PACK_R + 0.006, dz(-0.035), 'band'), (PACK_R + 0.006, dz(-0.005), 'band'),
                       (PACK_R, dz(-0.005), 'band'), (PACK_R, dz(PACK_TOP - 0.012), 'body'),
                       (PACK_R - 0.012, dz(PACK_TOP), 'bodydark')], 12, cap='bodydark', cap0='bodydark')
    # access panels on the pack, between the arms' lines
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 12 * 0
        nn = Vector((math.cos(a + math.pi / 12), math.sin(a + math.pi / 12), 0))
        ap = PACK_R * math.cos(math.pi / 12)
        plate(b, Vector((0, 0, dz(-0.14))), nn, Z, 0.06, 0.014, 0.0, ap - 0.004, ap + 0.003, 0.002, 'clevis', 'clevis')
    # the upper body: a square section whose corners are cut into flats for the stowed arms
    sq = lambda k, z: [Vector((x * k, y * k, dz(z))) for x, y in
                       ((SQ, DIAG * math.sqrt(2) - SQ), (DIAG * math.sqrt(2) - SQ, SQ), (SQ - DIAG * math.sqrt(2), SQ),
                        (-SQ, DIAG * math.sqrt(2) - SQ), (-SQ, SQ - DIAG * math.sqrt(2)), (SQ - DIAG * math.sqrt(2), -SQ),
                        (DIAG * math.sqrt(2) - SQ, -SQ), (SQ, SQ - DIAG * math.sqrt(2)))]
    zs = [(PACK_TOP - 0.01, 1.0, None), (ZP - 0.030, 1.0, 'body'), (ZP - 0.022, 0.82, 'body')]
    loft(b, [sq(k, z) for z, k, _ in zs], [(k * SQ, dz(z), n) for z, k, n in zs], (0, 0, 0), Z, cap='bodydark')
    # ribs on the square faces (between the arms)
    for k in range(4):
        a = k * math.pi / 2
        r = Vector((math.cos(a), math.sin(a), 0)); t = Vector((-math.sin(a), math.cos(a), 0))
        box(b, r * (SQ + 0.002) + Z * dz((PACK_TOP + ZP) / 2 - 0.02), (0.012, 0.016, ZP - PACK_TOP - 0.07), (r, t, Z), 'band')
    # neck up into the cap
    lathe(b, o, Z, X, [(NECK_R, dz(ZP - 0.022), None), (NECK_R, dz(CAP0 + 0.004), 'bodydark')], 12, rot=math.pi / 12)
    # hinge clevises: two lugs beside each arm's root
    for a in ARM_ANG:
        r = Vector((math.cos(a), math.sin(a), 0)); t = Vector((-math.sin(a), math.cos(a), 0))
        for s in (1, -1):
            box(b, r * 0.054 + t * s * (ARM_W / 2 + 0.008) + Z * dz(ZP), (0.040, 0.008, 0.026), (r, t, Z), 'clevis')
        box(b, r * 0.033 + Z * dz(ZP + 0.005), (0.012, ARM_W + 0.016, 0.03), (r, t, Z), 'clevis')
    # the armoured cap: underside, chamfer, skirt, step, upper skirt, cone, top
    c0 = CAP0
    lathe(b, o, Z, X, [(NECK_R - 0.004, dz(c0), None), (CAP_R - 0.012, dz(c0), 'skirt'), (CAP_R, dz(c0 + 0.012), 'capch'),
                       (CAP_R, dz(c0 + 0.038), 'skirt'), (CAP_R - 0.012, dz(c0 + 0.038), 'capch'),
                       (CAP_R - 0.012, dz(c0 + 0.050), 'cap'), (0.088, dz(c0 + 0.088), 'cap'),
                       (0.062, dz(c0 + 0.100), 'capch'), (0.056, dz(CAP_TOP), 'capch')], 12, cap='captop')
    # bolts on the step
    for k in range(6):
        a = math.pi / 6 + k * math.pi / 3
        bolt(b, (0.1235 * math.cos(a), 0.1235 * math.sin(a), dz(c0 + 0.038)), Z, -0.003, 0.006, 0.007)
    # seeker/fuze probe, its lens, and the light's bezel
    lathe(b, Vector((0, 0, dz(CAP_TOP))), Z, X, [(0.020, -0.004, None), (0.020, 0.012, 'probe'), (0.015, 0.016, 'probe'),
                                                 (0.015, 0.036, 'probe'), (0.011, 0.040, 'probe')], 8, cap='lens', rot=math.pi / 8)
    box(b, (0.040, 0, dz(CAP_TOP) + 0.001), (0.024, 0.032, 0.008), (X, Y, Z), 'probe')
    return b


def drone_light():
    b = B()
    box(b, (0.040, 0, dz(CAP_TOP) + 0.003), (0.014, 0.022, 0.008), (X, Y, Z), 'light')
    return b


def strut():
    """One arm in its hinge's frame, folded: X radially out, Y along the pin, the arm hanging down -Z."""
    b = B()
    rloft(b, (0, 0, 0), -Z, Y, ARM_W / 2, ARM_T / 2, 0.004,
          [(0, 0.0, None), (0, ARM_L - 0.006, 'arm'), (-0.004, ARM_L, 'armch')], cap='armch', cap0='armch')
    # the hinge barrel on the pin
    lathe(b, Vector((0, -ARM_W / 2 - 0.002, 0)), Y, X, [(0.010, 0, None), (0.010, ARM_W + 0.004, 'clevis')], 8,
          cap='clevis', cap0='clevis', rot=math.pi / 8)
    # the motor on the arm's outer (rotor) side
    lathe(b, Vector((0.004, 0, -MOTOR_Z)), X, Z, [(0.018, 0, None), (0.018, HUB_X - 0.006, 'motor'),
                                                  (0.014, HUB_X - 0.002, 'motor')], 10, cap='hub')
    return b


def prop():
    """A two-bladed rotor in its own frame: hub at the origin, spinning about +Z (Unity +Y); blades along X."""
    b = B()
    lathe(b, (0, 0, 0), Z, X, [(0.010, -0.003, None), (0.010, 0.005, 'hub'), (0.006, 0.008, 'hub')], 8,
          cap='hub', cap0='hub', rot=math.pi / 8)
    pitch = math.radians(14)
    for s in (1, -1):
        Yb = Y * math.cos(pitch) + Z * math.sin(pitch) * s
        box(b, (s * (0.006 + BLADE / 2), 0, 0.002), (BLADE, 0.026, 0.006), (X, Yb, X.cross(Yb)), 'blade')
    return b

# ---------------------------------------------------------------- texture

def texture(out):
    N = TEX
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, SEED); fine = mulib.value_noise(N, N, 160, SEED + 1)

    def paint(area, reg, c, rim, g, glow=None, wear=0.07):
        x0, y0, x1, y1 = (int(round(v * N)) for v in area)
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = np.clip(((xx + 0.5) / N - reg[0]) / (reg[2] - reg[0]), 0, 1); t = np.clip(((yy + 0.5) / N - reg[1]) / (reg[3] - reg[1]), 0, 1)
        d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
        edge = np.clip(1 - d / wear, 0, 1) ** 1.5
        w = edge * (0.6 + 0.8 * fine[y0:y1, x0:x1])
        col = np.array(c, np.float32) * (0.94 + 0.09 * grain[y0:y1, x0:x1, None])
        col = col * (1 + (rim - 1) * np.clip(w, 0, 1)[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g * (1 + 0.25 * edge)
        hg[y0:y1, x0:x1] = (np.clip(d / wear, 0, 1) * 2 if rim != 1 else 0) + grain[y0:y1, x0:x1] * 0.4
        if glow is not None:
            em[y0:y1, x0:x1] = np.array(glow) * (0.6 + 0.4 * (1 - edge))[..., None]

    grey = lambda v: (v, v, v * 1.03)
    bluegrey = lambda v: (v * 0.92, v * 0.98, v * 1.10)
    spec = {'hull': (grey(0.38), 1.18, 0.45), 'hullch': (grey(0.42), 1.2, 0.5), 'deck': (grey(0.33), 1.2, 0.45),
            'panel': (grey(0.30), 1.25, 0.5), 'panelch': (grey(0.36), 1.2, 0.55), 'trim': (grey(0.27), 1.3, 0.5),
            'bolt': (grey(0.40), 1.25, 0.6), 'tube': (grey(0.16), 1.0, 0.25), 'floor': (grey(0.13), 1.0, 0.2),
            'collar': (grey(0.44), 1.25, 0.6), 'eye': (grey(0.36), 1.3, 0.55), 'handle': (grey(0.26), 1.3, 0.5),
            'conn': (grey(0.31), 1.25, 0.5), 'socket': (grey(0.22), 1.2, 0.45), 'pusher': (grey(0.24), 1.2, 0.4),
            'bottom': (grey(0.33), 1.1, 0.35),
            'cap': (bluegrey(0.36), 1.22, 0.55), 'capch': (bluegrey(0.42), 1.2, 0.6), 'skirt': (bluegrey(0.30), 1.25, 0.5),
            'captop': (bluegrey(0.33), 1.2, 0.55), 'probe': (grey(0.24), 1.3, 0.6), 'lens': ((0.05, 0.07, 0.10), 1.0, 0.95),
            'body': (grey(0.28), 1.2, 0.45), 'bodydark': (grey(0.20), 1.2, 0.4), 'band': (grey(0.37), 1.25, 0.55),
            'arm': (grey(0.25), 1.3, 0.5), 'armch': (grey(0.32), 1.2, 0.55), 'motor': (grey(0.34), 1.25, 0.6),
            'blade': (grey(0.17), 1.1, 0.45), 'hub': (grey(0.40), 1.2, 0.6), 'clevis': (grey(0.35), 1.25, 0.55)}
    for name, (col, rim, g) in spec.items():
        paint(slot_rect(SLOTS.index(name), 0), REG[name], col, rim, g, wear=0.035 if name == 'deck' else 0.07)
    paint(slot_rect(SLOTS.index('light'), 0), REG['light'], (0.40, 0.66, 1.0), 0.8, 0.9, glow=(1.0, 1.0, 1.0), wear=0.2)
    # the stencil plates: panel paint, then the letters in a light grey
    cap_u, cap_v = 2 * 0.30 - 2 * 0.008, 2 * 0.19 - 2 * 0.008
    for name, text, u0 in (('bobleft', 'BOBLEFT', 0.0), ('g60', 'G-60', 0.5)):
        reg = REG[name]
        paint((u0, 0.5, u0 + 0.5, 1.0), reg, grey(0.30), 1.25, 0.5, wear=0.03)
        px_u = (reg[2] - reg[0]) * N / cap_u; px_v = (reg[3] - reg[1]) * N / cap_v
        cell = (0.075 if name == 'bobleft' else 0.11) / 7
        width = (6 * len(text) - 1) * cell
        x0 = reg[0] * N + (cap_u / 2 - width / 2) * px_u
        ymid = reg[1] * N + (cap_v / 2 + 0.01) * px_v
        lay = np.zeros((N, N, 3), np.float32)
        mulib.stencil(lay, text, x0, ymid, cell * px_u, cell * px_v, (1, 1, 1))
        m = lay[..., 0] > 0.5
        alb[m] = alb[m] * 0.2 + np.array(grey(0.66)) * 0.8 * (0.95 + 0.08 * grain[m][:, None])
        gl[m] = 0.35
    main = mulib.save_png('HeavyDroneSwarm', np.clip(alb, 0, 1), out, alpha=np.clip(gl, 0, 1))
    nrm = mulib.save_png('HeavyDroneSwarm_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('HeavyDroneSwarm_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- main

def obj(name, b, mat, parent, loc=None):
    me = bpy.data.meshes.new(name)
    b.bm.to_mesh(me); b.bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    if loc is not None: ob.location = loc
    return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def bbox(obs):
    bpy.context.view_layer.update()
    lo = Vector((1e9,) * 3); hi = -lo
    for ob in obs:
        for v in ob.data.vertices:
            w = ob.matrix_world @ v.co
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    return lo, hi


UNFOLD = Quaternion((0, 1, 0), math.radians(-90))   # Blender: about the hinge's local Y by -90 deg


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('HeavyDroneSwarm', tex, nrm, None, spec=0.35, shininess=0.4)
    gmat = mulib.ksp_material('HeavyDroneSwarmGlow', tex, nrm, glow, spec=0.6, shininess=0.7)
    for it in gmat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(BLUE * 0.4), 1)

    model = mulib.root('model')
    b = B()
    hull(b); tubes(b); side_plates(b); ends(b)
    pod = obj('pod', b, mat, model)

    drones, hinges, props, struts, lights = [], [], [], [], []
    for n, (cx, cy) in enumerate(tube_centres()):
        d = obj(f'drone{n:02d}', drone_body(), mat, model, Vector((cx, cy, DRONE_C)))
        lights.append(obj(f'drone{n:02d}_light', drone_light(), gmat, d))
        for k, a in enumerate(ARM_ANG):
            h = mulib.empty(f'drone{n:02d}_arm{k}', d, (R_P * math.cos(a), R_P * math.sin(a), dz(ZP)))
            h.rotation_mode = 'QUATERNION'
            h.rotation_quaternion = Quaternion((0, 0, 1), a)
            struts.append(obj(f'drone{n:02d}_strut{k}', strut(), mat, h))
            p = obj(f'drone{n:02d}_prop{k}', prop(), mat, h, Vector((HUB_X, 0, -MOTOR_Z)))
            p.rotation_mode = 'QUATERNION'
            p.rotation_quaternion = Quaternion((0, 1, 0), math.radians(90))   # its +Z radially out while folded
            hinges.append(h); props.append(p)
        drones.append(d)

    yaw = mulib.empty('aimYaw', model, (0, 0, AZ))
    pitch = mulib.empty('aimPitch', yaw, (0, 0, 0))
    mulib.empty('fireTransform', pitch, (0, 0, 0))

    # checks: unfolding puts every rotor axis along the drone's +Z, the arm horizontal and outward
    bpy.context.view_layer.update()
    rest = {h.name: h.rotation_quaternion.copy() for h in hinges}
    for h in hinges: h.rotation_quaternion = rest[h.name] @ UNFOLD
    bpy.context.view_layer.update()
    worst = 0.0
    for p, h in zip(props, hinges):
        d = h.parent
        ax = (d.matrix_world.inverted().to_3x3() @ p.matrix_world.to_3x3() @ Z).normalized()
        worst = max(worst, (ax - Z).length)
        armdir = (d.matrix_world.inverted().to_3x3() @ h.matrix_world.to_3x3() @ -Z).normalized()
        hp = d.matrix_world.inverted() @ h.matrix_world.translation
        assert abs(armdir.z) < 1e-6 and armdir.dot(Vector((hp.x, hp.y, 0)).normalized()) > 0.999, armdir
    assert worst < 1e-6, worst
    lo_u, hi_u = bbox([s for s in struts[:4]] + props[:4])
    for h in hinges: h.rotation_quaternion = rest[h.name]
    bpy.context.view_layer.update()
    # the same unfold in Unity terms: S M S with S swapping y and z must be a +90 deg turn about Unity +Z
    S = Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0)))
    mu = S @ UNFOLD.to_matrix() @ S
    want = Quaternion((0, 0, 1), math.radians(90)).to_matrix()
    assert max(abs(mu[i][j] - want[i][j]) for i in range(3) for j in range(3)) < 1e-6, mu

    parts = [pod] + drones + lights + struts + props
    total = sum(tris(x) for x in parts)
    one = sum(tris(x) for x in [drones[0], lights[0]] + struts[:4] + props[:4])
    lo, hi = bbox(parts)
    plo, phi_ = bbox([pod])
    dlo, dhi = bbox([drones[0], lights[0]] + struts[:4] + props[:4])
    print(f'Heavy drone swarm: {total} triangles: pod {tris(pod)}, one drone {one} (body {tris(drones[0])}, '
          f'light {tris(lights[0])}, strut {tris(struts[0])}, prop {tris(props[0])})')
    print(f'all x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}; pod z {plo.z:.3f}..{phi_.z:.3f}')
    print(f'drone00 at {tuple(round(v, 3) for v in drones[0].location)}; folded radius '
          f'{max(math.hypot(v.x - drones[0].location.x, v.y - drones[0].location.y) for ob in [drones[0]] + struts[:4] + props[:4] for v in [ob.matrix_world @ w.co for w in ob.data.vertices if (ob.matrix_world @ w.co).z < CAP0 - 0.001]):.4f}'
          f' (bore apothem {HOLE_R * math.cos(math.pi / SEG):.4f}); drone z {dlo.z:.3f}..{dhi.z:.3f}; centre {DRONE_C} '
          f'({DRONE_C - AZ:+.3f} from the deck); tube depth {AZ - FLOOR:.3f} from the deck, {COL_TOP - FLOOR:.3f} from the collar')
    print(f'unfolded arm+rotor span (drone00) x {lo_u.x:.3f}..{hi_u.x:.3f}, z {lo_u.z:.3f}..{hi_u.z:.3f}; rotor axis error {worst:.2e}')

    col = mulib.hull_collider(model, [p for r in hull_rings() for p in r])
    print(f'collider: {len(col.data.polygons)} faces')
    mulib.export(model, os.path.join(out, 'model.mu'))

    if o['preview']:
        bsdf = gmat.node_tree.nodes['Principled BSDF']
        te = gmat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = gmat.node_tree.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
        mix.inputs['Factor'].default_value = 1
        mix.inputs['B'].default_value = (*BLUE, 1)
        gmat.node_tree.links.new(te.outputs['Color'], mix.inputs['A'])
        gmat.node_tree.links.new(mix.outputs['Result'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 3
        home = {d.name: d.location.copy() for d in drones}

        def state(hidden=(), lifted=None, unfold=()):
            lifted = lifted or {}
            def f():
                for i, d in enumerate(drones):
                    for ob in [d] + list(d.children_recursive): ob.hide_render = i in hidden
                    d.location = home[d.name] + Vector(lifted.get(i, (0, 0, 0)))
                for h in hinges:
                    i = int(h.name[5:7])
                    h.rotation_quaternion = rest[h.name] @ UNFOLD if i in unfold else rest[h.name]
            return f
        allh = set(range(10))
        f = o['preview']
        mulib.render_previews(f, [
            ('hds-front.png', (2.3, -2.6, 1.7), state(), (0, 0, 0.1)),
            ('hds-rear.png', (-2.4, 2.5, 1.2), state(), (0, 0, 0.05)),
            ('hds-side.png', (0.0, -3.6, 0.35), state(), (0, 0, 0.05)),
            ('hds-side-back.png', (0.0, 3.6, 0.35), state(), (0, 0, 0.05)),
            ('hds-end.png', (3.0, -0.9, 0.6), state(), (0.6, 0, 0.0)),
            ('hds-below.png', (1.6, -2.2, -1.8), state(), (0, 0, -0.1)),
            ('hds-tops.png', (1.0, -1.05, 1.25), state(), (0.25, 0, 0.42)),
            ('hds-empty.png', (1.6, -1.8, 2.2), state(hidden=allh), (0, 0, 0.2)),
            ('hds-empty-closeup.png', (0.55, -0.55, 1.25), state(hidden=allh), (0.15, 0, 0.1)),
            ('hds-some-out.png', (1.9, -2.3, 1.7), state(hidden={1, 3, 6, 8}), (0, 0, 0.1)),
            ('hds-drone-folded.png', (1.45, -1.75, 0.95), state(lifted={4: (0.0, -0.55, 0.45)}), (0.56, -0.70, 0.5)),
            ('hds-unfolded.png', (2.0, -2.6, 2.4), state(lifted={0: (0, 0, 0.9), 4: (0, -0.4, 1.3), 7: (0, 0.3, 1.0)},
                                                       unfold={0, 4, 7}), (0, 0, 0.6)),
            ('hds-unfolded-closeup.png', (1.25, -1.6, 1.75), state(lifted={4: (0, -0.4, 1.0)}, unfold={4}), (0.56, -0.55, 1.1)),
            ('hds-unfolded-side.png', (0.56, -2.0, 1.15), state(lifted={4: (0, -0.4, 1.0)}, unfold={4}), (0.56, -0.55, 1.1)),
        ], size=900, samples=40)


main()
