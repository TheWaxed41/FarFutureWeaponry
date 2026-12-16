"""G-50 Drone Swarm (Optical), Bobleft Weaponry Co.: a chamfered gunmetal box, 1.3 m square and 0.45 m tall, whose top
deck carries a 5 x 5 grid of launch tubes. Each tube (a real bore with a floor and an ejector pad) holds a small
kamikaze seeker drone: a squat octagonal body under a wider armoured crown, a faceted sensor dome with a dark lens on
top, a blue status light, and four rotor arms folded down flat against its sides; the crown and dome stand proud of
the deck. Once launched, each arm swings out level on its hinge and its two-blade rotor spins.
The box has raised side plates ("BOBLEFT" and "G-50" stencils on the front and back), a carrying handle and a louvred
vent on each end, armoured corner guards, a plinth round the base and bolts; it mounts by its flat bottom.

Run with tools/model.py DroneSwarm. Writes model.mu, DroneSwarm.png (+_NRM, _Emissive).

Axes (Blender; io_object_mu writes Blender (x, y, z) as Unity (x, z, y)): the box's centre is the origin, the deck on
top (+Z = Unity +Y), the bottom face (the attach plane) at z = -H.
Hierarchy (children of the model root):
- "pod": the box, deck, tubes. Material "DroneSwarm".
- "drone00".."drone24" (meshes: body, crown, dome; identity rotation, origin at the drone's centre): drone r*5+c sits
  at x = (c-2)*PITCH, y = (2-r)*PITCH (row 0 at Unity +Z). Children:
    "droneNN_light" (status light; material "DroneSwarmGlow", default _EmissiveColor 0.4 x BLUE),
    "droneNN_arm0".."droneNN_arm3" (hinge empties, turned about the drone's +Z by 45 + 90k deg; local x = out, y =
    along the hinge pin, z = up) each with "droneNN_strutK" (the arm and motor, built folded: pointing down) and
    "droneNN_propK" (origin at the rotor hub, its local +Z = the rotor axis: out sideways while folded).
  Unfolding = turning the hinge by -90 deg about its local Blender +Y (Unity: +90 deg about its local +Z); then each
  rotor's axis is the drone's +Z (Unity +Y).
- "aimYaw" (top centre) > "aimPitch" > "fireTransform" (all identity).
- "collider": one convex hull round the box.
Texture (1024 x 1024): v 0-0.5 thirty-two swatches (8 x 4), each flat face mapped onto a whole swatch; v 0.5-1 the two
stencil plates, "BOBLEFT" (u 0-0.5) and "G-50" (u 0.5-1).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector

import mulib

# ---------------------------------------------------------------- sizes (m)

A = 0.65                # half width of the box (x and y)
H = 0.225               # half height (the deck at z = H, the bottom at -H)
C = 0.045               # chamfer of the vertical edges
CT = 0.03               # chamfer of the top edges
PL = 0.012              # the plinth: how far it stands out
PL_Z = (0.015, 0.060, 0.072)   # plinth: bottom chamfer top, top, step top (above -H)
PITCH = 0.235           # tube spacing
RT, RM, MOUTH = 0.100, 0.104, 0.004   # tube bore radius, mouth radius at the deck, mouth chamfer depth
SEG = 16                # tube sides
PANEL_H = 0.022         # side plates' height above the wall
PZ = (-0.125, 0.165)    # side plates' z range

# The drone (its own frame: origin at its centre, +Z up).
CORE_R, CORE_Z = 0.062, (-0.043, 0.045)        # octagonal body: circumradius (faces towards the arms), z range
CROWN_R, CROWN_Z = 0.092, (0.042, 0.068, 0.077)  # crown: circumradius, underside, chamfer start, top
CROWN_RT = 0.082                                # crown top's circumradius
DOME = [(0.052, 0.074), (0.052, 0.084), (0.047, 0.093), (0.036, 0.100), (0.020, 0.104)]
R_H, Z_H = 0.066, 0.030                         # hinge: radius and height
ARM_L = 0.085                                   # hinge to rotor axis
ARM_W, ARM_T = 0.016, 0.010                     # arm bar width (along the pin), thickness
KNUCKLE_R = 0.008
MOTOR_R, MOTOR_Z = 0.012, (-0.009, 0.011)       # motor can (arm frame, along the rotor axis)
PROP_Z = 0.016                                  # rotor hub above the arm's axis (arm frame)
HUB_R, HUB_H = 0.008, 0.008
BLADE = (0.006, 0.050, 0.013, 0.009, 0.003, 0.0025, math.radians(12))  # root r, tip r, root w, tip w, thick, z, pitch
STICK = 0.025           # how far the crown's top stands above the deck
DRONE_Z = H + STICK - CROWN_Z[2]               # drone origin height
DRONE_LOW = -0.105      # lowest point of a folded drone (blade tips), checked at build
PAD_TOP = DRONE_Z + DRONE_LOW - 0.006           # ejector pad top (6 mm under the blade tips)
FLOOR = PAD_TOP - 0.012                          # tube floor
UNFOLD = Quaternion((0, 1, 0), -math.pi / 2)    # hinge-local unfold (Blender)
BLUE = np.array([70, 150, 255]) / 255
SEED = 50
TEX = 1024

SLOTS = ['hull', 'hullch', 'panel', 'panelch', 'deck', 'mouth', 'tube', 'floor',
         'pad', 'bolt', 'trim', 'vent', 'slat', 'plinth', 'bottom', 'guard',
         'dcore', 'dcrown', 'dcrownch', 'dtop', 'dome', 'lens', 'cheek', 'strut',
         'knuckle', 'motor', 'hub', 'blade', 'dbolt', 'glow', 'handle', 'spare']


def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.125, 1 / 8, 0.125
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for i, k in enumerate(SLOTS)}
STENCIL_PAD = 0.03
REG['bob'] = (0.0 + STENCIL_PAD / 2, 0.5 + STENCIL_PAD / 2, 0.5 - STENCIL_PAD / 2, 1.0 - STENCIL_PAD / 2)
REG['g50'] = (0.5 + STENCIL_PAD / 2, 0.5 + STENCIL_PAD / 2, 1.0 - STENCIL_PAD / 2, 1.0 - STENCIL_PAD / 2)

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

# ---------------------------------------------------------------- faces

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


def bolt(b, c, N, h0, h1, r=0.016, name='bolt'):
    N = Vector(N).normalized()
    ref = X if abs(N.x) < 0.9 else Y
    U = (ref - N * ref.dot(N)).normalized()
    lathe(b, Vector(c), N, U, [(r, h0, None), (r, h1 - r * 0.2, name), (r * 0.8, h1, name)], 6, cap=name)


def box(b, c, size, axes, name):
    c = Vector(c); ax = [Vector(a) for a in axes]
    pts = [c + ax[0] * (sx * size[0] / 2) + ax[1] * (sy * size[1] / 2) + ax[2] * (sz * size[2] / 2)
           for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
    for f in ((4, 5, 7, 6), (0, 1, 3, 2), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)):
        q = [pts[i] for i in f]
        F(b, q, name, sum(q, Vector()) / 4 - c)

# ---------------------------------------------------------------- the pod

def oct_ring(half, z):
    """The box's outline at height z: a square of this half width with its corners cut (the vertical chamfers,
    kept parallel to the wall's)."""
    k = C + (half - A) * (2 - math.sqrt(2))
    return [Vector(p) for p in ((half, -half + k, z), (half, half - k, z), (half - k, half, z), (-half + k, half, z),
                                (-half, half - k, z), (-half, -half + k, z), (-half + k, -half, z), (half - k, -half, z))]


def tube_centres():
    """(index, x, y): row r = index // 5 from Unity +Z (Blender +Y), column c = index % 5 from -X."""
    return [(r * 5 + c, (c - 2) * PITCH, (2 - r) * PITCH) for r in range(5) for c in range(5)]


def hull(b):
    prof = [(A + PL - 0.015, -H, None), (A + PL, -H + PL_Z[0], 'hullch'), (A + PL, -H + PL_Z[1], 'plinth'),
            (A, -H + PL_Z[2], 'hullch'), (A, H - CT, 'hull'), (A - CT, H, 'hullch')]
    rings = [oct_ring(h, z) for h, z, _ in prof]
    for i in range(1, len(rings)):
        name = prof[i][2]
        for j in range(8):
            q = [rings[i - 1][j], rings[i - 1][(j + 1) % 8], rings[i][(j + 1) % 8], rings[i][j]]
            m = sum(q, Vector()) / 4
            nm = name if j % 2 == 0 else ('hullch' if name == 'hull' else name)
            dz = (prof[i - 1][0] - prof[i][0])
            F(b, q, nm, Vector((m.x, m.y, 0)).normalized() + Z * dz * 20)
    F(b, rings[0], 'bottom', -Z)
    return rings[-1]


def deck(b, outer):
    """The top deck: per tube a square cell round a 16-sided mouth; a frame from the grid out to the top chamfer.
    UVs: one planar map over the deck (its edge wear follows the box's outline)."""
    DO = A - CT
    st = lambda p: ((p.x + DO) / (2 * DO), (p.y + DO) / (2 * DO))
    G = 2.5 * PITCH
    th = [2 * math.pi * j / SEG for j in range(SEG)]
    for _, cx, cy in tube_centres():
        c = Vector((cx, cy, H))
        sq = [c + Vector((math.cos(t), math.sin(t), 0)) * (PITCH / 2 / max(abs(math.cos(t)), abs(math.sin(t)))) for t in th]
        ci = [c + Vector((math.cos(t), math.sin(t), 0)) * RM for t in th]
        for j in range(SEG):
            k = (j + 1) % SEG
            q = [sq[j], sq[k], ci[k], ci[j]]
            F(b, q, 'deck', Z, [st(p) for p in q])
        # the mouth's chamfer, the bore, the floor
        lathe(b, (cx, cy, 0), Z, X, [(RM, H, None), (RT, H - MOUTH, 'mouth'), (RT, FLOOR, 'tube')], SEG, cap='floor')
        # ejector pad: an octagonal plate with a chamfered top
        lathe(b, (cx, cy, 0), Z, X, [(0.072, FLOOR - 0.004, None), (0.072, PAD_TOP - 0.004, 'pad'),
                                     (0.066, PAD_TOP, 'pad')], 8, cap='pad', rot=math.pi / 8)
    sq = [Vector((G, -G, H)), Vector((G, G, H)), Vector((-G, G, H)), Vector((-G, -G, H))]
    # frame: outer octagon edges j = 0 (+X side), 2 (+Y), 4 (-X), 6 (-Y); odd ones are the cut corners
    for s in range(4):
        a, c_ = outer[2 * s], outer[2 * s + 1]
        q = [sq[s], sq[(s + 1) % 4], c_, a]
        # the side runs from the square's corner s to s+1; the octagon's edge 2s runs the same way
        F(b, q, 'deck', Z, [st(p) for p in q])
        t = [sq[(s + 1) % 4], outer[(2 * s + 2) % 8], c_]
        F(b, t, 'deck', Z, [st(p) for p in t])
    # deck bolts where four cells meet, and round the edge between the outer tubes
    for i in range(4):
        for j in range(4):
            bolt(b, ((i - 1.5) * PITCH, (j - 1.5) * PITCH, 0), Z, H - 0.005, H + 0.012, 0.013)


def side_plates(b):
    """The four walls: stencil plates front and back (+/-Y), a plate with handle and vent on each end (+/-X), corner
    guards on the vertical chamfers, bolts."""
    zc, hz = (PZ[0] + PZ[1]) / 2, (PZ[1] - PZ[0]) / 2
    top = A + PANEL_H
    prof = lambda: [(0, A - 0.01, None), (0, A + PANEL_H - 0.012, 'panelch'), (-0.012, A + PANEL_H, 'panelch')]
    for sy in (1, -1):
        N = Y * sy
        left = sy         # the viewer's left, seen from outside: -X on the -Y side, +X on the +Y side
        for xc, cap in ((left * 0.30, 'bob'), (-left * 0.30, 'g50')):
            rloft(b, (xc, 0, zc), N, X, 0.285, hz, 0.02, prof(), cap)
            for dx in (-0.25, 0.25):
                for dz in (-hz + 0.035, hz - 0.035):
                    bolt(b, (xc + dx, 0, zc + dz), N, top - 0.005, top + 0.012, 0.012)
    for sx in (1, -1):
        N = X * sx
        rloft(b, (0, 0, zc), N, Y, 0.585, hz, 0.02, prof(), 'panel')
        for dy in (-0.55, -0.275, 0.0, 0.275, 0.55):
            for dz in (-hz + 0.035, hz - 0.035):
                if (dy == 0.0 and dz > 0) or (abs(dy) < 0.35 and dz < 0): continue
                bolt(b, (0, dy, zc + dz), N, top - 0.005, top + 0.012, 0.012)
        # carrying handle: two standoffs and a grip
        hz_ = 0.095
        for dy in (-0.17, 0.17):
            box(b, (sx * (top + 0.024), dy, hz_), (0.058, 0.036, 0.036), (X, Y, Z), 'trim')
        box(b, (sx * (top + 0.046), 0, hz_), (0.026, 0.39, 0.026), (X, Y, Z), 'handle')
        # louvred vent below it: a raised frame round a dark recess with slanted slats
        vc, vw, vh = Vector((0, 0, -0.035)), 0.30, 0.055
        rloft(b, vc, N, Y, vw, vh, 0.015, [(0.03, top - 0.005, None), (0.03, top + 0.016, 'trim'), (0.022, top + 0.024, 'trim'),
                                         (0, top + 0.024, 'trim'), (0, top + 0.004, 'vent')], 'vent')
        tilt = math.radians(35)
        Vs = Z * math.cos(tilt) - N * math.sin(tilt)
        for i in range(3):
            z = vc.z - vh + 2 * vh * (i + 0.5) / 3
            box(b, Vector((sx * (top + 0.012), 0, z)), (2 * vw + 0.01, 0.034, 0.008), (Y, Vs, Vs.cross(Y).normalized()), 'slat')
    # corner guards on the vertical chamfers
    for sx in (1, -1):
        for sy in (1, -1):
            Nn = Vector((sx, sy, 0)).normalized()
            mid = Vector((sx * (A - C / 2), sy * (A - C / 2), zc))
            V_ = Z.cross(Nn)
            rloft(b, mid, Nn, Z, hz + 0.02, 0.020, 0.006, [(0, -0.008, None), (0, 0.010, 'guard'), (-0.006, 0.016, 'guard')], 'guard')
            for dz in (-hz + 0.02, hz - 0.01):
                bolt(b, mid + Z * dz, Nn, 0.010, 0.024, 0.009)

# ---------------------------------------------------------------- the drone

def drone_body():
    """Body, hinge cheeks, crown, dome (the drone's own frame)."""
    b = B()
    rot8 = math.pi / 8          # octagon vertices at 22.5 + 45k deg: flats face 0, 45, 90... (the arms at 45 + 90k)
    lathe(b, (0, 0, 0), Z, X, [(CORE_R - 0.014, CORE_Z[0], None), (CORE_R, CORE_Z[0] + 0.012, 'dcore'),
                               (CORE_R, CORE_Z[1], 'dcore')], 8, cap0='dcore', rot=rot8)
    # crown: underside, wall, chamfer, top
    lathe(b, (0, 0, 0), Z, X, [(CROWN_R, CROWN_Z[0], None), (CROWN_R, CROWN_Z[1], 'dcrown'),
                               (CROWN_RT, CROWN_Z[2], 'dcrownch')], 8, cap='dtop', cap0='dcrown', rot=rot8)
    # dome: collar, facets, lens
    prof = [(r, z, 'dome' if i < 4 else 'lens') for i, (r, z) in enumerate(DOME)]
    prof[0] = (prof[0][0], prof[0][1], None)
    lathe(b, (0, 0, 0), Z, X, prof, 8, cap='lens', rot=rot8)
    # the warhead cap underneath: a stepped octagonal shaped-charge cone
    lathe(b, (0, 0, 0), Z, X, [(0.024, CORE_Z[0] - 0.019, None), (0.036, CORE_Z[0] - 0.014, 'dcrownch'),
                               (0.046, CORE_Z[0] - 0.006, 'dcrownch'), (0.046, CORE_Z[0] + 0.004, 'cheek')],
          8, cap0='lens', rot=rot8)
    # battery packs on the four flats between the arms
    for k in range(4):
        phi = math.radians(90 * k)
        u = Vector((math.cos(phi), math.sin(phi), 0)); t = Z.cross(u)
        box(b, u * (CORE_R * math.cos(math.pi / 8) + 0.003) + Z * 0.0, (0.012, 0.030, 0.052), (u, t, Z), 'dcrown')
    # hinge cheeks either side of each arm (from inside the body up into the crown)
    for k in range(4):
        phi = math.radians(45 + 90 * k)
        u = Vector((math.cos(phi), math.sin(phi), 0)); t = Z.cross(u)
        for s in (1, -1):
            c = u * 0.062 + t * (s * (ARM_W / 2 + 0.0035)) + Z * ((Z_H - 0.012 + CROWN_Z[0] + 0.003) / 2)
            box(b, c, (0.024, 0.0045, CROWN_Z[0] + 0.003 - (Z_H - 0.012)), (u, t, Z), 'cheek')
    return b


def drone_light():
    b = B()
    lathe(b, (0.066, 0, 0), Z, X, [(0.0075, CROWN_Z[2] - 0.003, None), (0.0075, CROWN_Z[2] + 0.004, 'glow'),
                                   (0.0055, CROWN_Z[2] + 0.0065, 'glow')], 6, cap='glow')
    return b


def fold(v):
    """Arm frame (unfolded: x out along the arm, y along the pin, z up) to the hinge's frame (folded): R(Y, +90)."""
    return Vector((v.z, v.y, -v.x))


def strut():
    """The arm bar, the hinge knuckle and the motor can, built unfolded then folded down."""
    b = B()
    box(b, (ARM_L / 2 - 0.004, 0, 0), (ARM_L - 0.004, ARM_W - 0.004, ARM_T), (X, Y, Z), 'strut')   # (narrower than the knuckle: no shared plane)
    lathe(b, (0, 0, 0), Y, X, [(KNUCKLE_R, -ARM_W / 2, None), (KNUCKLE_R, ARM_W / 2, 'knuckle')], 8, cap='knuckle', cap0='knuckle')
    lathe(b, (ARM_L, 0, 0), Z, X, [(MOTOR_R, MOTOR_Z[0], None), (MOTOR_R, MOTOR_Z[1] - 0.003, 'motor'),
                                   (MOTOR_R - 0.003, MOTOR_Z[1], 'motor')],
          8, cap='hub', cap0='motor', rot=math.pi / 8)
    for v in b.bm.verts: v.co = fold(v.co)
    return b


def prop():
    """Hub and two pitched blades in the rotor's own frame (spins about +Z)."""
    b = B()
    lathe(b, (0, 0, 0), Z, X, [(HUB_R, -0.006, None), (HUB_R, HUB_H - 0.003, 'hub'), (HUB_R - 0.003, HUB_H, 'hub')], 6, cap='hub')
    r0, r1, w0, w1, th, zb, pitch = BLADE
    for s in (1, -1):
        pts = []
        for r, w in ((r0, w0), (r1, w1)):
            for a, c in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                # cross-section: a (across the blade), c (thickness), turned by the pitch about the blade's length
                yy, zz = a * w / 2, c * th / 2
                y2 = yy * math.cos(pitch) - zz * math.sin(pitch); z2 = yy * math.sin(pitch) + zz * math.cos(pitch)
                pts.append(Vector((s * r, s * y2, zb + z2)))
        cen = sum(pts, Vector()) / 8
        for f in ((0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            q = [pts[i] for i in f]
            F(b, q, 'blade', sum(q, Vector()) / 4 - cen)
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

    gm = lambda v: (v, v * 1.01, v * 1.05)        # gunmetal: a cool grey
    spec = {'hull': (0.40, 1.15, 0.45), 'hullch': (0.45, 1.15, 0.5), 'panel': (0.33, 1.2, 0.5), 'panelch': (0.39, 1.2, 0.55),
            'deck': (0.37, 1.18, 0.45), 'mouth': (0.47, 1.0, 0.6), 'tube': (0.22, 1.0, 0.3), 'floor': (0.20, 1.0, 0.3),
            'pad': (0.30, 1.2, 0.5), 'bolt': (0.29, 1.3, 0.6), 'trim': (0.30, 1.25, 0.5), 'vent': (0.15, 1.0, 0.25),
            'slat': (0.32, 1.2, 0.5), 'plinth': (0.30, 1.2, 0.45), 'bottom': (0.30, 1.1, 0.4), 'guard': (0.35, 1.25, 0.55),
            'dcore': (0.28, 1.2, 0.5), 'dcrown': (0.42, 1.18, 0.55), 'dcrownch': (0.47, 1.15, 0.6), 'dtop': (0.38, 1.2, 0.55),
            'dome': (0.33, 1.2, 0.6), 'cheek': (0.30, 1.2, 0.5), 'strut': (0.36, 1.2, 0.55), 'knuckle': (0.44, 1.15, 0.65),
            'motor': (0.25, 1.2, 0.55), 'hub': (0.45, 1.1, 0.65), 'blade': (0.21, 1.25, 0.45), 'dbolt': (0.30, 1.25, 0.6),
            'handle': (0.26, 1.35, 0.5), 'spare': (0.4, 1, 0.4)}
    for name, (v, rim, g) in spec.items():
        paint(slot_rect(SLOTS.index(name), 0), REG[name], gm(v), rim, g)
    paint(slot_rect(SLOTS.index('lens'), 0), REG['lens'], (0.05, 0.08, 0.13), 1.0, 0.95)
    paint(slot_rect(SLOTS.index('glow'), 0), REG['glow'], tuple(BLUE * 0.9), 1.0, 0.9, glow=(1.0, 1.0, 1.0), wear=0.2)
    # the stencil plates: panel paint, then the letters in a lighter grey
    cap_u, cap_v = 2 * (0.285 - 0.012), 2 * ((PZ[1] - PZ[0]) / 2 - 0.012)
    cell = 0.36 / 41
    for name, text, u0 in (('bob', 'BOBLEFT', 0.0), ('g50', 'G-50', 0.5)):
        reg = REG[name]
        paint((u0, 0.5, u0 + 0.5, 1.0), reg, gm(0.33), 1.2, 0.5, wear=0.03)
        px_u = (reg[2] - reg[0]) * N / cap_u; px_v = (reg[3] - reg[1]) * N / cap_v
        width = (6 * len(text) - 1) * cell
        x0 = reg[0] * N + (cap_u / 2 - width / 2) * px_u
        ymid = reg[1] * N + (cap_v / 2) * px_v
        lay = np.zeros((N, N, 3), np.float32)
        mulib.stencil(lay, text, x0, ymid, cell * px_u, cell * px_v, (1, 1, 1))
        m = lay[..., 0] > 0.5
        alb[m] = alb[m] * 0.25 + np.array(gm(0.62)) * 0.75 * (0.95 + 0.08 * grain[m][:, None])
        gl[m] = 0.35
    main = mulib.save_png('DroneSwarm', np.clip(alb, 0, 1), out, alpha=np.clip(gl, 0, 1))
    nrm = mulib.save_png('DroneSwarm_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('DroneSwarm_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- main

def obj(name, b, mat, parent, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    b.bm.to_mesh(me); b.bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    ob.location = loc
    return ob


def copy_obj(name, src, parent, loc=(0, 0, 0)):
    ob = bpy.data.objects.new(name, src.data.copy())
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    ob.location = loc
    return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def world_pts(obs):
    bpy.context.view_layer.update()
    return [ob.matrix_world @ v.co for ob in obs for v in ob.data.vertices]


def bbox(obs):
    a = np.array([tuple(p) for p in world_pts(obs)])
    return Vector(a.min(0)), Vector(a.max(0))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('DroneSwarm', tex, nrm, None, spec=0.35, shininess=0.45)
    gmat = mulib.ksp_material('DroneSwarmGlow', tex, nrm, glow, spec=0.6, shininess=0.7)
    for it in gmat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(BLUE * 0.4), 1)

    model = mulib.root('model')
    b = B()
    outer = hull(b)
    deck(b, outer)
    side_plates(b)
    pod = obj('pod', b, mat, model)

    # one drone's pieces, copied for each
    body_src = obj('_body', drone_body(), mat, None)
    light_src = obj('_light', drone_light(), gmat, None)
    strut_src = obj('_strut', strut(), mat, None)
    prop_src = obj('_prop', prop(), mat, None)
    srcs = (body_src, light_src, strut_src, prop_src)
    drones, hinges, props, drone_obs = [], [], [], []
    for k, x, y in tube_centres():
        n = f'drone{k:02d}'
        d = bpy.data.objects.new(n, body_src.data.copy())
        bpy.context.scene.collection.objects.link(d)
        d.parent = model; d.location = (x, y, DRONE_Z)
        drones.append(d); drone_obs.append(d)
        drone_obs.append(copy_obj(f'{n}_light', light_src, d))
        for a in range(4):
            phi = math.radians(45 + 90 * a)
            h = mulib.empty(f'{n}_arm{a}', d, (R_H * math.cos(phi), R_H * math.sin(phi), Z_H))
            h.rotation_mode = 'QUATERNION'
            h.rotation_quaternion = Quaternion(Z, phi)
            hinges.append(h)
            drone_obs.append(copy_obj(f'{n}_strut{a}', strut_src, h))
            p = copy_obj(f'{n}_prop{a}', prop_src, h, fold(Vector((ARM_L, 0, PROP_Z))))
            p.rotation_mode = 'QUATERNION'
            p.rotation_quaternion = Quaternion(Y, math.pi / 2)        # its +Z out along the hinge's +X (folded)
            props.append(p); drone_obs.append(p)
    for s in srcs:
        bpy.data.objects.remove(s)

    yaw = mulib.empty('aimYaw', model, (0, 0, H))
    pitch = mulib.empty('aimPitch', yaw, (0, 0, 0))
    mulib.empty('fireTransform', pitch, (0, 0, 0))

    # ---- report and checks
    total = tris(pod) + sum(tris(x) for x in drone_obs)
    per_drone = sum(tris(x) for x in drone_obs) // 25
    lo, hi = bbox([pod] + drone_obs)
    print(f'Drone swarm: {total} triangles (pod {tris(pod)}, each drone {per_drone}); '
          f'x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}')
    d0 = drones[12]
    mine = [d0] + [x for x in d0.children_recursive if x.type == 'MESH']
    inv = d0.matrix_world.inverted()
    pts = [inv @ p for p in world_pts(mine)]
    rmax = max(math.hypot(p.x, p.y) for p in pts); zmin = min(p.z for p in pts); zmax = max(p.z for p in pts)
    print(f'drone folded: max radius {rmax:.4f} (bore {RT}, 16-gon apothem {RT * math.cos(math.pi / SEG):.4f}), '
          f'z {zmin:.4f}..{zmax:.4f} (DRONE_LOW {DRONE_LOW}); origin z {DRONE_Z:.4f} = deck {DRONE_Z - H:+.4f}; '
          f'pad top {PAD_TOP:.4f}, floor {FLOOR:.4f}, tube depth {H - FLOOR:.4f}; crown top {DRONE_Z + CROWN_Z[2]:.4f}, '
          f'dome top {DRONE_Z + DOME[-1][1]:.4f}')
    assert zmin >= DRONE_LOW - 1e-4, zmin
    assert rmax < RT * math.cos(math.pi / SEG) - 0.004, rmax
    # unfold check: every rotor's axis should come out as the drone's +Z, arms level and radial
    stowed = {h.name: h.rotation_quaternion.copy() for h in hinges}
    for h in hinges: h.rotation_quaternion = stowed[h.name] @ UNFOLD
    bpy.context.view_layer.update()
    worst = 0
    for p in props:
        dr = p.parent.parent
        ax = (dr.matrix_world.inverted().to_3x3() @ p.matrix_world.to_3x3() @ Z).normalized()
        worst = max(worst, (ax - Z).length)
    hub = inv @ props[48].matrix_world.translation
    mine_u = [inv @ q for q in world_pts(mine)]
    print(f'unfolded: worst rotor axis error {worst:.2e}; drone12 prop0 hub at {tuple(round(c, 4) for c in hub)}; '
          f'span {2 * max(math.hypot(q.x, q.y) for q in mine_u):.3f} m; z {min(q.z for q in mine_u):.4f}..{max(q.z for q in mine_u):.4f}')
    assert worst < 1e-5
    for h in hinges: h.rotation_quaternion = stowed[h.name]
    bpy.context.view_layer.update()

    # collider: one convex hull round the box
    pts = oct_ring(A + PL, -H) + oct_ring(A + PL, -H + PL_Z[1]) + oct_ring(A, H - CT) + oct_ring(A - CT, H)
    col = mulib.hull_collider(model, pts)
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
        bsdf.inputs['Emission Strength'].default_value = 2.5
        home = {d.name: d.location.copy() for d in drones}

        def state(hidden=False, lifted=(), unfolded=(), spin=0.0):
            """lifted: {index: height above its tube}; unfolded: drone indices with arms out."""
            def f():
                for i, d in enumerate(drones):
                    d.location = home[d.name] + Z * dict(lifted).get(i, 0)
                    for ob in [d] + list(d.children_recursive): ob.hide_render = hidden
                for h in hinges:
                    i = int(h.name[5:7])
                    h.rotation_quaternion = stowed[h.name] @ UNFOLD if i in unfolded else stowed[h.name]
                for p in props:
                    p.rotation_quaternion = Quaternion(Y, math.pi / 2) @ Quaternion(Z, math.radians(spin))
            return f
        lift = {12: 0.42, 6: 0.30, 18: 0.30}
        f = o['preview']
        mulib.render_previews(f, [
            ('droneswarm-closed.png', (2.6, -3.0, 2.2), state(), (0, 0, -0.02)),
            ('droneswarm-closed-rear.png', (-2.9, 2.7, 1.5), state(), (0, 0, -0.02)),
            ('droneswarm-side.png', (0.25, -4.2, 0.45), state(), (0, 0, -0.02)),
            ('droneswarm-side-x.png', (4.2, 0.3, 0.45), state(), (0, 0, -0.02)),
            ('droneswarm-below.png', (2.2, -2.6, -2.2), state(), (0, 0, -0.1)),
            ('droneswarm-tops-closeup.png', (0.95, -0.95, 0.95), state(), (0.18, -0.18, 0.2)),
            ('droneswarm-tops-closeup2.png', (0.25, -0.75, 0.62), state(), (0.0, -0.1, 0.22)),
            ('droneswarm-empty.png', (2.1, -2.4, 2.4), state(hidden=True), (0, 0, 0)),
            ('droneswarm-empty-closeup.png', (0.75, -0.95, 0.85), state(hidden=True), (0.12, -0.12, 0.12)),
            ('droneswarm-launch.png', (1.9, -2.5, 1.7), state(lifted=lift, unfolded=(12, 6, 18), spin=20), (0, 0, 0.3)),
            ('droneswarm-unfolded-closeup.png', (0.45, -0.55, 0.95), state(lifted=lift, unfolded=(12, 6, 18), spin=20), (0, 0, 0.62)),
            ('droneswarm-folded-closeup.png', (0.4, -0.5, 0.75), state(lifted={12: 0.42}), (0, 0, 0.55)),
            ('droneswarm-unfolded-side.png', (0.05, -0.75, 0.66), state(lifted={12: 0.42}, unfolded=(12,), spin=20), (0, 0, 0.62)),
        ])


main()
