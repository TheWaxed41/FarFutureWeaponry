"""Orbital Telescope Camera: a "telescope turret", a bigger and busier cousin of the Optical Camera. A dark-grey round
base plate on the hull; on it a turntable drum with cooling fins round its sides and a two-arm yoke carrying a 2.2 m
white telescope on trunnions. The telescope has a sunshade hood with a slanted mouth (black inside, the silvery-blue
primary mirror deep in the tube), stiffener rings, a gold-foil instrument box and radiator fins at the back, a laser
rangefinder (dark red lens) on top and a small finder camera underneath. Riding on the yoke: two star trackers with
conical sun baffles on the arm tops, a small radar dish at the back of the turntable and a stubby antenna on one
arm's ledge.

Built as the Optical Camera is (after BDArmory's FLIR ball), so BDArmory's targeting camera can drive it:
- "camPivot" (empty at the origin, child of the model root): the turntable, yoke and their instruments. It turns round
  Blender +Z (the mount's axis; BDArmory's eyeHolderTransform). Its +Y (Unity forward) is the side the telescope tips
  towards; the radar dish sits at its back (-Y).
- "camGimbal" (empty at (0, 0, PIVOT_Z) on the trunnion axis, rotated 90 deg about X, child of the model root, static):
  its +Y (Unity forward) points out of the hull (Blender +Z): BDArmory's gimbal reference.
- "camTransform" (empty, child of camGimbal at identity; BDArmory's cameraTransform): BDArmory points its +Y (Unity
  forward) where the camera looks. The telescope mesh is its child: optical axis along local +Y, centred on the
  trunnion axis (local X); its "top" (rangefinder side) is local +Z, which at rest faces the turntable's back.

Run with tools/model.py OrbitalCamera. Writes model.mu, OrbitalCamera.png (+_NRM).

Axes (Blender): the part stands out of the hull along +Z (it attaches by its base, at the origin). Texture
(1024 x 1024): u 0-0.5, v 0.5-1 the barrel (painted: u round it from the top, v along it; the Bobrigh label);
u 0.5-0.75, v 0.75-1 the primary mirror (painted, the mirror disc mapped onto it); u 0.75-0.875, v 0.875-1 a glass
lens; u 0.875-1, v 0.875-1 the rangefinder's red lens; u 0.5-1, v 0.5-0.75 gold MLI foil (crinkled, in the normal map
too); v 0-0.25 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box, bar

# Sizes (m). Static mount and the yoke are in the model's frame (Z up); the telescope in its own (Y along the axis).
BASE_R, BASE_H = 0.6, 0.1              # the base plate on the hull
TT_R, TT_TOP = 0.5, 0.25               # the turntable drum (from the plate's top up to TT_TOP)
PIVOT_Z = 1.0                          # the trunnion axis
ARM_X0, ARM_X1, ARM_D = 0.5, 0.62, 0.4  # the yoke arms: inner and outer faces (x), depth (y)
FOOT_X0, FOOT_X1, FOOT_TOP = 0.4, 0.72, 0.34   # the arms' feet on the turntable (with a ledge outboard)
HUB_R = 0.13
TUBE_R = 0.42                          # the main barrel
TUBE_Y0, TUBE_Y1 = -0.40, 1.10         # the barrel (rear bulkhead to hood)
HOOD_R, HOOD_IN = 0.45, 0.405          # the hood's outer and inner radius
HOOD_MID, HOOD_K = 1.43, 0.27          # the hood's mouth: at HOOD_MID + HOOD_K x (z / r): longer on top
MIRROR_Y = -0.08                       # the primary mirror's face, deep in the tube
BOX_Y0, BOX_S = -0.55, 0.5             # the gold instrument box: from the bulkhead back to BOX_Y0, BOX_S square
RINGS = (-0.30, 0.33, 0.93)            # stiffener rings (their rear edge)
RF_Z, RF_R, RF_Y = 0.57, 0.08, (-0.12, 0.78)   # the laser rangefinder on top
FC_Z, FC_R, FC_Y = -0.52, 0.06, (0.02, 0.58)   # the finder camera underneath
SEG = 32
SW = {'white': 0, 'light': 1, 'dark': 2, 'base': 3, 'black': 4, 'metal': 5, 'gold': 6, 'rad': 7}
WHITE = np.array([0.86, 0.86, 0.84]); LIGHT = np.array([0.66, 0.67, 0.68])
DARK = np.array([0.22, 0.23, 0.24]); BASE = np.array([0.17, 0.175, 0.18])


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def barrel_uv(y, a): return (0.005 + 0.49 * a / (2 * math.pi), 0.505 + 0.49 * (y - TUBE_Y0) / (TUBE_Y1 - TUBE_Y0))
def mirror_uv(x, z): return (0.625 + x / HOOD_IN * 0.122, 0.875 + z / HOOD_IN * 0.122)
def lens_uv(dx, dz, r, red=False): return ((0.9375 if red else 0.8125) + dx / r * 0.06, 0.9375 + dz / r * 0.06)
def gold_uv(s, t): return (0.505 + 0.49 * (s % 1), 0.505 + 0.24 * (t % 1))

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 48, 7)
    # The barrel: white thermal paint, a faint mottle, a grey band at each end, the Bobrigh label on both sides.
    bar_ = (u < 0.5) & (v >= 0.5)
    alb[bar_] = WHITE * (0.95 + 0.06 * grain[bar_, None]); gl[bar_] = 0.35
    by = (v - 0.505) / 0.49 * (TUBE_Y1 - TUBE_Y0) + TUBE_Y0          # along the barrel (m)
    band = bar_ & ((by < TUBE_Y0 + 0.06) | (by > TUBE_Y1 - 0.05))
    alb[band] = LIGHT
    # The label runs along the barrel (letters upright towards the angle): painted into a strip, then turned.
    px_along = 0.49 * N / (TUBE_Y1 - TUBE_Y0); px_round = 0.49 * N / (2 * math.pi * TUBE_R)
    text = 'BOBRIGH'
    cell = 0.0115                                                     # one font pixel (m)
    for a_mid, flip in ((1.5 * math.pi, False), (0.5 * math.pi, True)):
        h = int(8 * cell * px_round) + 2; w = int(len(text) * 6 * cell * px_along) + 2
        strip = np.zeros((h, w, 3), np.float32) - 1
        mulib.stencil(strip, text, 1, h / 2, cell * px_along, cell * px_round, (0.16, 0.17, 0.2), flip)
        strip = np.transpose(strip, (1, 0, 2))
        r0 = int((0.505 + 0.49 * (0.41 - TUBE_Y0) / (TUBE_Y1 - TUBE_Y0)) * N)
        c0 = int((0.005 + 0.49 * a_mid / (2 * math.pi)) * N - strip.shape[1] / 2)
        reg = alb[r0:r0 + strip.shape[0], c0:c0 + strip.shape[1]]
        m = strip[..., 0] >= 0
        reg[m] = strip[m]
    # The primary mirror: silvery blue, a sheen, a dark central hole, a dark cell rim.
    mir = (u >= 0.5) & (u < 0.75) & (v >= 0.75)
    mx = (u - 0.625) / 0.122; mz = (v - 0.875) / 0.122
    mr = np.hypot(mx, mz)
    sheen = np.clip(1 - np.hypot(mx + 0.3, mz - 0.35) / 0.9, 0, 1)
    col = np.stack([0.5 + 0.4 * sheen, 0.6 + 0.35 * sheen, 0.75 + 0.25 * sheen], -1)
    col = col * (0.92 + 0.08 * np.cos(mr * 40))[..., None]
    col[mr > 0.93] = (0.05, 0.05, 0.055)
    col[mr < 0.24] = (0.03, 0.03, 0.035)
    alb[mir] = col[mir]; gl[mir] = 0.95
    # The lenses: black glass with a coating sheen and a highlight; the rangefinder's dark red.
    for red, uc in ((False, 0.8125), (True, 0.9375)):
        ln = (u >= uc - 0.0625) & (u < uc + 0.0625) & (v >= 0.875)
        lx = (u - uc) / 0.06; lz = (v - 0.9375) / 0.06
        lr = np.hypot(lx, lz)
        sh = np.clip(1 - np.hypot(lx + 0.35, lz - 0.35) / 0.6, 0, 1)
        if red: col = np.stack([0.2 + 0.4 * sh, 0.02 + 0.05 * sh, 0.03 + 0.06 * sh], -1)
        else: col = np.stack([0.03 + 0.18 * sh, 0.03 + 0.1 * sh, 0.06 + 0.3 * sh], -1)
        col[lr > 0.84] = (0.06, 0.06, 0.07)
        col[np.hypot(lx + 0.3, lz - 0.32) < 0.12] = (0.85, 0.88, 0.95)
        alb[ln] = col[ln]; gl[ln] = 0.95
    # Gold MLI foil: crinkled, bright, shiny; a few taped seams.
    gold = (u >= 0.5) & (v >= 0.5) & (v < 0.75)
    cr = mulib.value_noise(N, N, 60, 3) * 0.6 + mulib.value_noise(N, N, 140, 4) * 0.4
    gc = np.array([0.86, 0.62, 0.2])
    alb[gold] = gc * (0.72 + 0.5 * cr[gold, None])
    tape = gold & ((np.abs(((u - 0.5) / 0.5 * 2) % 1 - 0.5) > 0.47) | (np.abs(((v - 0.5) / 0.25 * 2) % 1 - 0.5) > 0.46))
    alb[tape] = gc * 0.6
    gl[gold] = 0.85; hg[gold] = (cr[gold] - 0.5) * 6
    # Swatches (v 0-0.25).
    w = N // 8
    for nm, c, g in (('white', WHITE, 0.35), ('light', LIGHT, 0.4), ('dark', DARK, 0.45), ('base', BASE, 0.4),
                     ('black', (0.025, 0.025, 0.028), 0.1), ('metal', (0.4, 0.41, 0.42), 0.6),
                     ('gold', gc * 0.95, 0.85), ('rad', (0.55, 0.57, 0.6), 0.6)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.95 + 0.08 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    # The radiator swatch: ribbed, in the normal map.
    rad = (v < 0.25) & (u >= SW['rad'] / 8) & (u < (SW['rad'] + 1) / 8)
    hg[rad] = np.sin(v[rad] * N / 5) * 1.5
    main = mulib.save_png('OrbitalCamera', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('OrbitalCamera_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    return main, nrm

# ---------------------------------------------------------------- geometry helpers

def upright(bm):
    """Turn geometry built round the Y axis (revolve's) to stand along +Z: y becomes z, z becomes -y."""
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def merge(b, other, mat=None):
    """Copy another builder's mesh (with UVs) into b, transformed by mat first (a mirroring mat flips the faces back)."""
    if mat is not None:
        bmesh.ops.transform(other.bm, matrix=mat, verts=list(other.bm.verts))
        if mat.to_3x3().determinant() < 0: bmesh.ops.reverse_faces(other.bm, faces=list(other.bm.faces))
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def frame(y_to, origin):
    """A matrix taking geometry built along +Y to point along y_to, its origin moved to origin."""
    q = Vector((0, 1, 0)).rotation_difference(Vector(y_to).normalized())
    return Matrix.Translation(Vector(origin)) @ q.to_matrix().to_4x4()


def cylinder(b, y0, y1, r, uv, seg=16, cx=0.0, cz=0.0, uv_cap=None):
    """A closed cylinder along Y."""
    rings = revolve(b, [(y0, r), (y1, r)], lambda y, a: uv, False, cx, cz, seg)
    cap(b, rings[0], (cx, y0, cz), uv_cap or uv, Vector((0, -1, 0)))
    cap(b, rings[-1], (cx, y1, cz), uv_cap or uv, Vector((0, 1, 0)))


def revolve_k(b, prof, uvf, smooth=True, seg=48):
    """revolve() round the Y axis, but each ring (y, r, k) is slanted: its points sit at y + k x (z / r)."""
    th = [2 * math.pi * j / seg for j in range(seg)]
    rings = [[b.v(Vector((r * math.cos(t), y + k * math.sin(t), r * math.sin(t)))) for t in th] for y, r, k in prof]
    for i in range(len(prof) - 1):
        (y0, _, k0), (y1, _, k1) = prof[i], prof[i + 1]
        for j in range(seg):
            j2 = (j + 1) % seg
            a0 = (th[j] - math.pi / 2) % (2 * math.pi); a1 = a0 + 2 * math.pi / seg
            b.face([rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]],
                   [uvf(y0, a0), uvf(y1, a0), uvf(y1, a1), uvf(y0, a1)], smooth)
    return rings


def prism(b, poly, x0, x1, uv_side, uv_edge):
    """A flat plate: the polygon [(y, z)] (convex, counter-clockwise or not) extruded along x from x0 to x1."""
    n = len(poly)
    cy = sum(p[0] for p in poly) / n; cz = sum(p[1] for p in poly) / n
    for x, s in ((x0, -1), (x1, 1)):
        c = b.v(Vector((x, cy, cz))); ring = [b.v(Vector((x, y, z))) for y, z in poly]
        for j in range(n):
            b.face([c, ring[j], ring[(j + 1) % n]], [uv_side] * 3, False, Vector((s, 0, 0)))
    for j in range(n):
        (ya, za), (yb, zb) = poly[j], poly[(j + 1) % n]
        q = [b.v(Vector((x0, ya, za))), b.v(Vector((x0, yb, zb))), b.v(Vector((x1, yb, zb))), b.v(Vector((x1, ya, za)))]
        b.face(q, [uv_edge] * 4, False, Vector((0, (ya + yb) / 2 - cy, (za + zb) / 2 - cz)))


def foil_box(b, centre, size, axes=None):
    """A box in gold MLI foil: each face maps (a piece of) the painted foil area."""
    ax = axes or (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
    c = Vector(centre)
    for i in range(3):
        for s in (-1, 1):
            n = ax[i] * s; p, q = ax[(i + 1) % 3], ax[(i + 2) % 3]
            sp, sq = size[(i + 1) % 3], size[(i + 2) % 3]
            fc = c + n * (size[i] / 2)
            pts = [fc + p * (a * sp / 2) + q * (d * sq / 2) for a, d in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            uvs = [gold_uv(0.5 + a * min(0.49, sp) * 0.9 + 0.13 * i, 0.5 + d * min(0.49, sq) * 0.9) for a, d in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            b.face([b.v(x) for x in pts], uvs, False, n)

# ---------------------------------------------------------------- the static mount

def mount():
    """The base plate on the hull (static), with bolts round it."""
    b = mulib.Builder()
    prof = [(0.0, BASE_R), (BASE_H * 0.65, BASE_R), (BASE_H, BASE_R - 0.035), (BASE_H, TT_R - 0.02)]
    rings = revolve(b, prof, sw_any('base'), False, 0, 0, 40)
    cap(b, rings[-1], (0, BASE_H, 0), sw('base'), Vector((0, 1, 0)))
    cap(b, rings[0], (0, 0, 0), sw('base'), Vector((0, -1, 0)))
    for k in range(12):
        a = 2 * math.pi * (k + 0.5) / 12
        box(b, (0.537 * math.cos(a), BASE_H + 0.008, 0.537 * math.sin(a)), (0.05, 0.03, 0.05), sw('metal'))
    upright(b.bm)
    return b

# ---------------------------------------------------------------- the yoke (turns with camPivot)

def star_tracker(b, base, out):
    """A star tracker: a box on a pedestal, its conical sun baffle pointing along out (open, black inside)."""
    t = mulib.Builder()
    box(t, (0, 0.06, 0), (0.13, 0.12, 0.13), sw('light'))
    box(t, (0, -0.03, 0), (0.08, 0.08, 0.08), sw('dark'))
    prof = [(0.12, 0.045), (0.27, 0.085), (0.27, 0.07), (0.15, 0.04)]
    revolve(t, prof, sw_any('dark'), False, 0, 0, 16)
    rings = revolve(t, [(0.15, 0.04), (0.15, 0.0001)], sw_any('black'), False, 0, 0, 16)
    merge(b, t, frame(out, base))


def radar_dish(b, centre, facing, r=0.24):
    """A small parabolic dish (white inside, grey back) with a stubby feed horn on struts."""
    d = mulib.Builder()
    f = 0.32
    rs = [0.03, 0.09, 0.16, r]
    back = [(rr * rr / (4 * f) - 0.025, rr) for rr in rs]
    front = [(rr * rr / (4 * f), rr) for rr in reversed(rs)]
    rings = revolve(d, back, sw_any('light'), True, 0, 0, 24)
    revolve(d, [back[-1], front[0]], sw_any('light'), False, 0, 0, 24)
    rf = revolve(d, front, sw_any('white'), True, 0, 0, 24)
    cap(d, rings[0], (0, back[0][0], 0), sw('light'), Vector((0, -1, 0)))
    cap(d, rf[-1], (0, front[-1][0], 0), sw('white'), Vector((0, 1, 0)))
    # The feed: a horn on the axis held by two flat struts (4 cm).
    cylinder(d, 0.02, 0.23, 0.035, sw('dark'), 12)
    for s in (-1, 1):
        bar(d, (s * 0.2, 0.035, 0), (s * 0.03, 0.2, 0), 0.04, 0.04, sw('light'))
    # The back mount: a block.
    box(d, (0, -0.07, 0), (0.1, 0.1, 0.1), sw('dark'))
    merge(b, d, frame(facing, centre))


def yoke():
    """What turns (pivot frame, origin at the base, Z up): the turntable, the arms and their instruments."""
    b = mulib.Builder()
    # The turntable drum.
    prof = [(BASE_H, TT_R - 0.02), (BASE_H + 0.012, TT_R), (TT_TOP - 0.02, TT_R), (TT_TOP, TT_R - 0.03)]
    t = mulib.Builder()
    rings = revolve(t, prof, sw_any('dark'), False, 0, 0, 40)
    cap(t, rings[-1], (0, TT_TOP, 0), sw('dark'), Vector((0, 1, 0)))
    cap(t, rings[0], (0, BASE_H, 0), sw('dark'), Vector((0, -1, 0)))
    # Cooling fins round its sides (4 cm plates), in front and at the back quarters (not under the arms or the dish).
    for deg in (50, 70, 90, 110, 130, 220, 240, 300, 320):
        a = math.radians(deg)
        rad = Vector((math.cos(a), 0, math.sin(a))); tan = Vector((-math.sin(a), 0, math.cos(a)))
        box(t, rad * (TT_R + 0.035) + Vector((0, (BASE_H + 0.035 + TT_TOP - 0.01) / 2, 0)),
            (0.1, TT_TOP - 0.01 - BASE_H - 0.035, 0.04), sw('rad'), (rad, Vector((0, 1, 0)), tan))
    upright(t.bm)
    merge(b, t)
    # The arms: a foot on the turntable (with a ledge outboard), then up to a round top round the trunnion axis.
    for s in (-1, 1):
        box(b, (s * (FOOT_X0 + FOOT_X1) / 2, 0, (TT_TOP + FOOT_TOP) / 2 - 0.005), (FOOT_X1 - FOOT_X0, ARM_D + 0.04, FOOT_TOP - TT_TOP + 0.01), sw('dark'))
        h = ARM_D / 2
        poly = [(-h, FOOT_TOP - 0.01), (h, FOOT_TOP - 0.01)] + [(h * math.cos(math.pi * k / 8), PIVOT_Z + h * math.sin(math.pi * k / 8)) for k in range(9)]
        x0, x1 = (ARM_X0, ARM_X1) if s > 0 else (-ARM_X1, -ARM_X0)
        prism(b, poly, x0, x1, sw('dark'), sw('dark', 0.3))
        # A gusset either side of the arm, down to the foot.
        for gy in (-1, 1):
            box(b, (s * (ARM_X1 + 0.03), gy * (h - 0.03), FOOT_TOP + 0.12), (0.06, 0.05, 0.24), sw('dark'))
        # The trunnion hub on the arm's outside, a cap and four bolts.
        hb = mulib.Builder()
        cylinder(hb, ARM_X1 - 0.01, ARM_X1 + 0.06, HUB_R, sw('light'), 24)
        cylinder(hb, ARM_X1 + 0.06, ARM_X1 + 0.09, 0.07, sw('metal'), 16)
        for k in range(4):
            a = 2 * math.pi * (k + 0.5) / 4
            box(hb, (0.095 * math.cos(a), ARM_X1 + 0.065, 0.095 * math.sin(a)), (0.035, 0.03, 0.035), sw('metal'))
        mat = Matrix.Translation((0, 0, PIVOT_Z)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z')
        if s < 0: mat = Matrix.Scale(-1, 4, (1, 0, 0)) @ mat
        merge(b, hb, mat)
        # A star tracker on the arm's top, pointing up and outward (and a little apart, fore and aft).
        star_tracker(b, (s * (ARM_X0 + ARM_X1) / 2, 0, PIVOT_Z + h - 0.02), (s * 0.55, s * 0.25, 1))
    # The radar dish at the back of the turntable on a short mast, facing back and up.
    up = math.radians(35)
    facing = Vector((0, -math.cos(up), math.sin(up)))
    dc = Vector((0, -0.63, 0.45))
    bar(b, (0, -0.36, TT_TOP - 0.01), dc - facing * 0.1, 0.08, 0.08, sw('dark'))
    box(b, (0, -0.36, TT_TOP + 0.03), (0.16, 0.16, 0.08), sw('dark'))
    radar_dish(b, dc, facing)
    # The stubby antenna on the -X ledge (5 cm thick, a knob on top), and a small electronics box on the +X ledge.
    ant = mulib.Builder()
    cylinder(ant, 0.0, 0.05, 0.045, sw('dark'), 12)
    cylinder(ant, 0.05, 0.36, 0.025, sw('rad'), 10)
    cylinder(ant, 0.36, 0.42, 0.04, sw('dark'), 12)
    upright(ant.bm)
    merge(b, ant, Matrix.Translation((-(ARM_X1 + FOOT_X1) / 2 - 0.005, 0.12, FOOT_TOP)))
    box(b, ((ARM_X1 + FOOT_X1) / 2 + 0.005, -0.09, FOOT_TOP + 0.06), (0.08, 0.16, 0.12), sw('light'))
    return b

# ---------------------------------------------------------------- the telescope (camTransform's child)

def disc(b, c, y, r, seg, uvf, facing=1):
    """A flat disc facing +Y (or -Y) at height y, centred on (x, z) = c; uvf(x, z) gives each point's UV."""
    cx, cz = c
    centre = b.v(Vector((cx, y, cz)))
    ring = [b.v(Vector((cx + r * math.cos(2 * math.pi * j / seg), y, cz + r * math.sin(2 * math.pi * j / seg)))) for j in range(seg)]
    for j in range(seg):
        j2 = (j + 1) % seg
        b.face([centre, ring[j], ring[j2]], [uvf(cx, cz), uvf(ring[j].co.x, ring[j].co.z), uvf(ring[j2].co.x, ring[j2].co.z)],
               False, Vector((0, facing, 0)))


def telescope():
    """The telescope (its own frame: origin on the trunnion axis, looking along +Y, top +Z)."""
    b = mulib.Builder()
    # The barrel, the rear bulkhead.
    rings = revolve(b, [(TUBE_Y0, TUBE_R - 0.03), (TUBE_Y0, TUBE_R), (TUBE_Y1, TUBE_R)], barrel_uv, True, 0, 0, SEG)
    cap(b, rings[0], (0, TUBE_Y0, 0), sw('light'), Vector((0, -1, 0)))
    # The hood: steps out, runs to the slanted mouth, a lip, and the black inner wall back down to the mirror.
    revolve(b, [(TUBE_Y1, TUBE_R), (TUBE_Y1, HOOD_R)], sw_any('light'), False, 0, 0, SEG)
    revolve_k(b, [(TUBE_Y1, HOOD_R, 0), (HOOD_MID, HOOD_R, HOOD_K)], sw_any('white'), True, SEG)
    revolve_k(b, [(HOOD_MID, HOOD_R, HOOD_K), (HOOD_MID, HOOD_IN, HOOD_K)], sw_any('light'), False, SEG)
    revolve_k(b, [(HOOD_MID, HOOD_IN, HOOD_K), (TUBE_Y1, HOOD_IN, 0), (MIRROR_Y, HOOD_IN, 0)], sw_any('black'), True, SEG)
    # The primary mirror deep inside (painted), with its black central baffle tube.
    disc(b, (0, 0), MIRROR_Y, HOOD_IN, SEG, mirror_uv)
    cylinder(b, MIRROR_Y - 0.01, MIRROR_Y + 0.3, 0.075, sw('black'), 16)
    # A baffle ring inside where the hood meets the barrel (dark grey: shows the tube's depth).
    revolve(b, [(TUBE_Y1 + 0.04, HOOD_IN), (TUBE_Y1 + 0.04, HOOD_IN - 0.045), (TUBE_Y1, HOOD_IN - 0.045), (TUBE_Y1, HOOD_IN)],
            sw_any('dark'), False, 0, 0, SEG)
    # Stiffener rings.
    for y in RINGS:
        revolve(b, [(y, TUBE_R - 0.005), (y, TUBE_R + 0.035), (y + 0.06, TUBE_R + 0.035), (y + 0.06, TUBE_R - 0.005)],
                sw_any('light'), False, 0, 0, SEG)
    # The gold instrument box at the back, a grey connector block on it.
    foil_box(b, (0, (TUBE_Y0 + BOX_Y0) / 2 + 0.005, 0), (BOX_S, TUBE_Y0 - BOX_Y0 + 0.01, BOX_S))
    box(b, (0.1, BOX_Y0 - 0.02, -0.08), (0.16, 0.04, 0.12), sw('dark'))
    # Radiator fins on the diagonals at the back (4 cm plates).
    for deg in (45, 135, 225, 315):
        a = math.radians(deg)
        rad = Vector((math.cos(a), 0, math.sin(a))); tan = Vector((-math.sin(a), 0, math.cos(a)))
        box(b, rad * (TUBE_R + 0.06) + Vector((0, -0.16, 0)), (0.16, 0.42, 0.04), sw('rad'), (rad, Vector((0, 1, 0)), tan))
    # The trunnion stubs out to the yoke's arms.
    for s in (-1, 1):
        st = mulib.Builder()
        cylinder(st, TUBE_R - 0.04, ARM_X0 + 0.005, 0.1, sw('light'), 20)
        cylinder(st, TUBE_R - 0.04, TUBE_R + 0.035, 0.15, sw('light'), 20)
        mat = Matrix.Rotation(-math.pi / 2, 4, 'Z')
        if s < 0: mat = Matrix.Scale(-1, 4, (1, 0, 0)) @ mat
        merge(b, st, mat)
    # The laser rangefinder on top: two saddles, a barrel with a lens hood and a dark red lens.
    for y in (RF_Y[0] + 0.12, RF_Y[1] - 0.2):
        box(b, (0, y, (TUBE_R + RF_Z) / 2 - 0.01), (0.12, 0.1, RF_Z - TUBE_R + 0.04), sw('light'))
    y0, y1 = RF_Y
    rr = revolve(b, [(y0, RF_R - 0.02), (y0 + 0.02, RF_R), (y1 - 0.1, RF_R), (y1 - 0.1, RF_R + 0.012), (y1, RF_R + 0.012),
                     (y1, RF_R - 0.006), (y1 - 0.03, RF_R - 0.006)], sw_any('light'), False, 0, RF_Z, 20)
    cap(b, rr[0], (0, y0, RF_Z), sw('dark'), Vector((0, -1, 0)))
    disc(b, (0, RF_Z), y1 - 0.03, RF_R - 0.006, 20, lambda x, z: lens_uv(x, z - RF_Z, RF_R - 0.006, True))
    box(b, (0, y0 + 0.15, RF_Z + RF_R - 0.01), (0.07, 0.16, 0.05), sw('dark'))
    # The finder camera underneath.
    for y in (FC_Y[0] + 0.1, FC_Y[1] - 0.15):
        box(b, (0, y, (-TUBE_R + FC_Z) / 2 + 0.01), (0.09, 0.08, -FC_Z - TUBE_R + 0.04), sw('light'))
    y0, y1 = FC_Y
    fr = revolve(b, [(y0, FC_R - 0.015), (y0 + 0.015, FC_R), (y1 - 0.08, FC_R), (y1 - 0.08, FC_R + 0.01), (y1, FC_R + 0.01),
                     (y1, FC_R - 0.006), (y1 - 0.025, FC_R - 0.006)], sw_any('dark'), False, 0, FC_Z, 16)
    cap(b, fr[0], (0, y0, FC_Z), sw('dark'), Vector((0, -1, 0)))
    disc(b, (0, FC_Z), y1 - 0.025, FC_R - 0.006, 16, lambda x, z: lens_uv(x, z - FC_Z, FC_R - 0.006))
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm = texture(out)
    mat = mulib.ksp_material('OrbitalCamera', tex, nrm, None, spec=0.5, shininess=0.5)
    model = mulib.root('model')
    m = mount(); tris = m.tris()
    mulib.mesh_object('mount', m.bm, mat, model)
    pivot = mulib.empty('camPivot', model, (0, 0, 0))
    y = yoke(); tris += y.tris()
    mulib.mesh_object('yoke', y.bm, mat, pivot)
    gimbal = mulib.empty('camGimbal', model, (0, 0, PIVOT_Z), (math.radians(90), 0, 0))    # (its +Y, Unity's forward, along +Z)
    aim = mulib.empty('camTransform', gimbal, (0, 0, 0))
    t = telescope(); tris += t.tris()
    mulib.mesh_object('telescope', t.bm, mat, aim)
    reach = HOOD_MID + HOOD_K + 0.01
    print(f'Orbital camera: {tris} triangles; {PIVOT_Z + reach:.3f} m tall at rest; telescope {BOX_Y0:.2f} to {reach:.2f} m '
          f'along its axis ({reach - BOX_Y0:.2f} m); base {2 * FOOT_X1:.2f} m across (plate {2 * BASE_R:.2f} m).')
    # The collider: the plate and the yoke, and the ball the telescope sweeps round the pivot (down to 30 deg below it).
    pts = [Vector((r * math.cos(a), r * math.sin(a), z)) for a in [2 * math.pi * k / 16 for k in range(16)]
           for r, z in ((BASE_R, 0), (FOOT_X1, FOOT_TOP))]
    R = reach + 0.03
    pts += [Vector((0, 0, PIVOT_Z)) + Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) * R
            for a in [2 * math.pi * k / 16 for k in range(16)] for e in [math.radians(x) for x in (-30, 0, 30, 60)]]
    pts.append(Vector((0, 0, PIVOT_Z + R)))
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        def pose(yaw, tilt):
            """Yaw the pivot; tip the telescope by tilt towards world -Y, its top towards the sky (as BDArmory does)."""
            def f():
                pivot.rotation_euler = (0, 0, math.radians(yaw))
                c, s = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
                if tilt == 0: rot = Matrix.Identity(3)
                else: rot = Matrix(((-1, 0, 0), (0, c, s), (0, s, -c))).transposed()     # columns: x, look, up (gimbal frame)
                aim.rotation_mode = 'QUATERNION'; aim.rotation_quaternion = rot.to_quaternion()
            return f
        T = 55
        look = Vector((0, -math.sin(math.radians(T)), math.cos(math.radians(T))))
        piv = Vector((0, 0, PIVOT_Z))
        mulib.render_previews(o['preview'], [
            ('orbital-front.png', (1.4, -6.5, 2.4), pose(180, T), (0, -0.3, 1.1)),
            ('orbital-side.png', (6.5, -1.2, 1.6), pose(180, T), (0, -0.3, 1.1)),
            ('orbital-three-quarter.png', (4.0, -5.2, 3.4), pose(180, T), (0, -0.3, 1.1)),
            ('orbital-hood.png', tuple(piv + look * 3.6 + Vector((0.5, 0, 0.35))), pose(180, T), tuple(piv + look * 0.9)),
            ('orbital-rest.png', (4.6, -4.6, 2.0), pose(0, 0), (0, 0, 1.2)),
            # (the swing: tipped 30 deg, where the back end comes nearest the turntable, and 100 deg, the limit)
            ('orbital-swing30.png', (6.5, -0.6, 1.2), pose(180, 30), (0, 0, 0.9)),
            ('orbital-swing100.png', (6.5, -0.6, 1.2), pose(180, 100), (0, -0.4, 0.9)),
        ])


main()
