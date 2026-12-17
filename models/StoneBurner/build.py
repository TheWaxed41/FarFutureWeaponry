"""PA-35 Stone Burner (Bobleft Weaponry Co.): a huge bomb, a grey box 6.8 m long with large chamfers on every edge and
corner. Its plating is a light grey hull carrying darker raised armour panels (the gaps between them read as the panel
lines), with bolt heads, access hatches, a louvred cooling vent over the core bay, lifting eyes on the upper chamfers,
jack pads underneath, a fuze boss on the nose and a drogue-chute canister on the tail. Two hardpoint lugs stand on the
top face, one near each end. In the middle of the top and bottom faces a 2.4 m x 1.4 m bay opening is closed by two
ribbed door panels that slide fore and aft into slots just under the skin, showing the core bay: a small, smooth,
glowing blue orb (the light source) inside a spinning gyroscope of three nested steel gimbal rings on pivot pins, held
tight round it, inside a static containment ring with eight emitter pylons pointing at the core. The chamber round it is
packed with machinery, mirrored top and bottom: banks of hazard-banded capacitors on the side and end walls, power
cabinets with conduits, copper coolant lines along the side walls and from the ring into the end walls, corner coolant
risers that the ring is braced to, junction boxes feeding cable trays. All of it stays below the door slots, inside the
hull, out of the columns above and below the core, and at least SWEEP_MARGIN outside the gyroscope's sweep sphere (the
build checks the clearances).
A drogue chute (9.5 m canopy, sixteen gores, white and light grey with a blue band) deploys from the tail.

Run with tools/model.py StoneBurner. Writes model.mu, StoneBurner.png (+_NRM, _Emissive).

Axes (Blender; io_object_mu writes Blender (x, y, z) as Unity (x, z, y)): the box's centre is the origin; its length
runs along +Y (the nose, Unity +Z), its top along +Z (Unity +Y). The lugs' mounting plane is z = LUG_TOP.
Hierarchy (children of the model root, all identity rotation):
- "body": hull, panels, lugs, bay interior, nose, tail canister. Material "StoneBurner".
- "cradle": the static containment ring round the core and the machinery filling the chamber. Material "StoneBurner".
- "core" (empty, origin at the centre; spun about its +Z = Unity +Y by the runtime code), with:
  - "coreGlow" (empty, glow group) with "orb": a smooth UV-sphere (radius ORB_R) at the centre, material
    "StoneBurnerGlow", default _EmissiveColor 0.4 x BLUE (the plugin drives it; its glow swatch is a near-white blue).
  - the gyroscope: three nested gimbal rings (material "StoneBurner"), each a child of the next one out, all with their
    origins at the centre and identity rest rotation; each spins about an axis that lies in its parent ring's plane:
    - "gyroOuter" (radius 0.352 m, in Blender's XZ plane = Unity's XY plane): spin about Unity +Y (Blender +Z), the axis
      of the bearing nubs on its top and bottom. Carries bearing bosses at Blender +/-X for the middle ring's pins.
    - "gyroMiddle" (0.285 m, in Blender's XY plane = Unity's XZ plane), child of gyroOuter: spin about its local Unity +X
      (Blender +X), the axis of its pins into gyroOuter's bosses. Carries bosses at Blender +/-Y for the inner ring's pins.
    - "gyroInner" (0.235 m, in Blender's YZ plane = Unity's ZY plane), child of gyroMiddle: spin about its local Unity +Z
      (Blender +Y), the axis of its pins into gyroMiddle's bosses.
- "doorTopFore", "doorTopAft", "doorBottomFore", "doorBottomAft": origins at their closed centres; each opens by
  moving DOOR_SLIDE along +/-Y (Unity +/-Z).
- "chuteHatch": the round tail hatch (hidden when the chute deploys).
- "chute" (empty at the riser confluence, on the tail canister's eye; its -Y = Unity -Z points back along the risers),
  with "canopy" (outer and inner surfaces) and "rigging" (riser and suspension lines): material "StoneBurnerCanopy".
- "collider": one convex hull round the box (no doors, no chute).
Texture (1024 x 1024): v 0-0.5 thirty-two swatches (8 x 4); each flat face maps onto a whole swatch, whose painted
rim (edge wear, a bevel in the normal map) follows the face's outline. Three swatches carry colour for the bay
machinery: 'capbody' (blue-grey), 'capband' (hazard yellow) and 'pipe' (copper). v 0.5-1: the stencil plates, "PA-35"
(u 0-0.5) and "BOBLEFT" (u 0.5-1), on the side panels fore and aft of the bay.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import mulib

# ---------------------------------------------------------------- sizes (m)

A = 1.125               # half width = half height of the box
C = 0.28                # chamfer of the long edges (along each axis)
L2 = 3.2                # half length of the box (nose/tail faces)
CE = 0.30               # chamfer of the end edges
HX, HY = 0.70, 1.20     # half size of the bay openings
FR = 0.10               # the opening's raised frame: width
FR_H = 0.035            # ... height above the skin
SKIN_BOT = 1.045        # the skin's underside round the openings (|z|)
CHX, SLOT_Y = 0.73, 2.5 # the door channel under the skin: half width, half length
SLOT_BOT = 0.965        # the channel's floor (|z|)
CX, CY = 0.92, 1.23     # the core chamber: half width, half length (|z| < SLOT_BOT)
DOOR_HX = 0.72          # the doors: half width
DOOR_Y = (0.005, 1.225) # a fore door's y extent when closed (aft doors mirrored)
DOOR_Z = (0.975, 1.005, 1.033)   # door slab bottom, slab top, rib top (|z|)
DOOR_SLIDE = 1.24       # how far each door slides to open
PANEL_H = 0.035         # raised panels' height above the hull
END_H = 0.035           # the end cap plates' height
LUG_Y = 2.25            # the lugs' y (+/-)
SADDLE_TOP = A + 0.10
EYE_ZC, EYE_R, EYE_HOLE, EYE_T = SADDLE_TOP + 0.06, 0.12, 0.055, 0.10
LUG_TOP = EYE_ZC + EYE_R
CAN = (0.50, 0.46, 0.40, 0.16, 0.02)   # tail canister: outer r, chamfer r, well r, length, well floor (from the tail face)
HATCH_R, HATCH_H = 0.385, (0.115, 0.140, 0.155)
CONFLUENCE_Y = -L2 - (CAN[4] + 0.06)  # the riser eye's tip on the canister floor
ORB_R = 0.18                          # the glowing orb's radius
GYRO = {'outer': (0.352, 0.015, 0.020), 'middle': (0.285, 0.014, 0.018), 'inner': (0.235, 0.013, 0.016)}  # ring: r, radial half, axial half
GSEG = 32                             # the gimbal rings' segments (a multiple of 4: a flat facet faces each pin)
STAT = (0.52, 0.60, 0.045)            # static containment ring: inner r, outer r, half height
STAT_R = 0.56                         # ... its centre line (where the coolant lines enter its faces)
SWEEP_MARGIN = 0.04                   # static machinery keeps at least this far outside the gyroscope's sweep sphere
CHUTE_RISER, CHUTE_LINES = 1.5, 6.5   # riser length; lines' reach back from the riser end to the skirt
CANOPY_RM, CANOPY_DM, NGORE, GSUB = 4.9, 2.6, 16, 4
PHI = [-15, -5, 5, 15, 25, 35, 45, 55, 65, 75, 84]   # canopy rows (deg); band 15-25 blue
BLUE = np.array([70, 150, 255]) / 255
SEED = 35
TEX = 1024

SLOTS = ['hull', 'hullch', 'panel', 'panelch', 'trim', 'bay', 'door', 'doorrib',
         'bolt', 'lug', 'lugplate', 'hatch', 'vent', 'slat', 'cradle', 'cage',
         'canin', 'orb', 'white', 'cgrey', 'cblue', 'line', 'pad', 'hub',
         'chutehatch', 'eye', 'nose', 'baydark', 'emitter', 'capbody', 'capband', 'pipe']


def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.125, 1 / 8, 0.125
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for i, k in enumerate(SLOTS)}
STENCIL_PAD = 0.03
REG['pa35'] = (0.0 + STENCIL_PAD / 2, 0.5 + STENCIL_PAD / 2, 0.5 - STENCIL_PAD / 2, 1.0 - STENCIL_PAD / 2)
REG['bobleft'] = (0.5 + STENCIL_PAD / 2, 0.5 + STENCIL_PAD / 2, 1.0 - STENCIL_PAD / 2, 1.0 - STENCIL_PAD / 2)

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


def plate(b, c, N, U, hu, hv, k=0.0, h0=-0.01, h1=PANEL_H, ch=0.02, side='panelch', top='panel'):
    """A raised chamfered plate on a surface (its base sunk h0 below it)."""
    rloft(b, c, N, U, hu, hv, k, [(0, h0, None), (0, h1 - ch, side), (-ch, h1, side)], top)


def bolt(b, c, N, h0, h1, r=0.035):
    U = X if abs(Vector(N).x) < 0.9 else Y
    lathe(b, Vector(c), N, U, [(r, h0, None), (r, h1 - 0.006, 'bolt'), (r - 0.006, h1, 'bolt')], 6, cap='bolt')


def box(b, c, size, axes, name):
    c = Vector(c); ax = [Vector(a) for a in axes]
    pts = [c + ax[0] * (sx * size[0] / 2) + ax[1] * (sy * size[1] / 2) + ax[2] * (sz * size[2] / 2)
           for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
    for f in ((4, 5, 7, 6), (0, 1, 3, 2), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)):
        q = [pts[i] for i in f]
        F(b, q, name, sum(q, Vector()) / 4 - c)


def inner_quad(b, pts, name, toward):
    """A face that looks into a cavity (towards the point `toward`)."""
    pts = [Vector(p) for p in pts]
    F(b, pts, name, Vector(toward) - sum(pts, Vector()) / len(pts))


def eye(b, base, A_, N, T, half_w, zc, R, hole, thick, name='lug'):
    """An eye lug standing on a surface: a D-shaped plate in the (A_, N) plane, thick along T, its hole's centre zc
    above `base` along N; its foot sunk 5 mm into the surface."""
    base = Vector(base); A_, N, T = Vector(A_), Vector(N), Vector(T)
    foot = -0.005
    ca = math.atan2(foot - zc, half_w)
    # round the top, then the two foot corners and the bottom middle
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

# ---------------------------------------------------------------- the box

def octagon(h, c, y):
    k = h - c
    return [Vector(p) for p in ((h, y, -k), (h, y, k), (k, y, h), (-k, y, h), (-h, y, k), (-h, y, -k), (-k, y, -h), (k, y, -h))]


def hull(b):
    ce_c = C - CE * (2 - math.sqrt(2))
    rings = [octagon(A - CE, ce_c, -L2), octagon(A, C, -L2 + CE), octagon(A, C, L2 - CE), octagon(A - CE, ce_c, L2)]
    for i in range(3):
        for j in range(8):
            if i == 1 and j in (2, 6): continue          # the top and bottom flats: cut round the openings
            q = [rings[i][j], rings[i][(j + 1) % 8], rings[i + 1][(j + 1) % 8], rings[i + 1][j]]
            m = sum(q, Vector()) / 4
            name = 'hull' if j % 2 == 0 else 'hullch'
            F(b, q, name, m - Vector((0, m.y, 0)) + Y * (0.5 * m.y if i != 1 else 0))
    F(b, rings[0], 'hull', -Y); F(b, rings[3], 'hull', Y)
    xs = [-(A - C), -(HX + FR / 2), HX + FR / 2, A - C]
    ys = [-(L2 - CE), -(HY + FR / 2), HY + FR / 2, L2 - CE]
    for s in (1, -1):
        for i in range(3):
            for j in range(3):
                if i == 1 and j == 1: continue
                F(b, [(xs[i], ys[j], s * A), (xs[i + 1], ys[j], s * A), (xs[i + 1], ys[j + 1], s * A), (xs[i], ys[j + 1], s * A)],
                  'hull', Z * s)


def bay(b, s):
    """The opening's frame and walls, the door channel under the skin and the core chamber's half on side s."""
    N = Z * s
    # frame: outer wall (sunk 1 cm), chamfer, top, then the opening's walls down to the skin's underside
    rloft(b, (0, 0, 0), N, X, HX, HY, 0.0,
          [(FR, A - 0.01, None), (FR, A + FR_H - 0.012, 'trim'), (FR - 0.012, A + FR_H, 'trim'),
           (0, A + FR_H, 'trim'), (0, SKIN_BOT, 'baydark')])
    zt, zb = s * SKIN_BOT, s * SLOT_BOT
    ctr = (0, 0, s * (SKIN_BOT + SLOT_BOT) / 2)
    # channel ceiling (the skin's underside) round the opening
    xs = [-CHX, -HX, HX, CHX]; ys = [-SLOT_Y, -HY, HY, SLOT_Y]
    for i in range(3):
        for j in range(3):
            if i == 1 and j == 1: continue
            F(b, [(xs[i], ys[j], zt), (xs[i + 1], ys[j], zt), (xs[i + 1], ys[j + 1], zt), (xs[i], ys[j + 1], zt)], 'baydark', -N)
    # channel side walls, end walls, floor beyond the chamber
    for sx in (1, -1):
        for y0, y1 in ((-SLOT_Y, -CY), (-CY, CY), (CY, SLOT_Y)):
            inner_quad(b, [(sx * CHX, y0, zb), (sx * CHX, y1, zb), (sx * CHX, y1, zt), (sx * CHX, y0, zt)], 'baydark', (0, (y0 + y1) / 2, ctr[2]))
    for sy in (1, -1):
        inner_quad(b, [(-CHX, sy * SLOT_Y, zb), (CHX, sy * SLOT_Y, zb), (CHX, sy * SLOT_Y, zt), (-CHX, sy * SLOT_Y, zt)], 'baydark', ctr)
        F(b, [(-CHX, sy * CY, zb), (CHX, sy * CY, zb), (CHX, sy * SLOT_Y, zb), (-CHX, sy * SLOT_Y, zb)], 'baydark', N)
    # the chamber: ceiling strips beside the channel, and its walls (this half)
    for sx in (1, -1):
        F(b, [(sx * CHX, -CY, zb), (sx * CX, -CY, zb), (sx * CX, CY, zb), (sx * CHX, CY, zb)], 'bay', -N)
        inner_quad(b, [(sx * CX, -CY, 0), (sx * CX, CY, 0), (sx * CX, CY, zb), (sx * CX, -CY, zb)], 'bay', (0, 0, zb / 2))
    for sy in (1, -1):
        xs2 = [-CX, -CHX, CHX, CX]
        for i in range(3):
            inner_quad(b, [(xs2[i], sy * CY, 0), (xs2[i + 1], sy * CY, 0), (xs2[i + 1], sy * CY, zb), (xs2[i], sy * CY, zb)], 'bay', (0, 0, zb / 2))
    # wall ribs (vertical bars, run into the walls and past the ceiling)
    for sx in (1, -1):
        for y in (-1.0, -0.45, 0.45, 1.0):
            box(b, (sx * (CX - 0.025), y, zb / 2 + s * 0.0075), (0.09, 0.08, SLOT_BOT + 0.015), (X, Y, Z), 'trim')
    for sy in (1, -1):
        for x in (-0.45, 0.45):
            box(b, (x, sy * (CY - 0.025), zb / 2 + s * 0.0075), (0.08, 0.09, SLOT_BOT + 0.015), (X, Y, Z), 'trim')


def panels(b):
    """Raised armour panels, hatches, the vent, bolts, stencil plates."""
    sides = [(1.17, 2.82, 'pa35'), (-1.07, 1.07, 'panel'), (-2.82, -1.17, 'bobleft')]
    zh = 0.72
    for sx in (1, -1):
        N = X * sx; base = A
        for y0, y1, top in sides:
            c = Vector((0, (y0 + y1) / 2, 0))
            rloft(b, c, N, Y, (y1 - y0) / 2, zh, 0.05, [(0, base - 0.01, None), (0, base + PANEL_H - 0.02, 'panelch'),
                                                       (-0.02, base + PANEL_H, 'panelch')], top)
            top_h = base + PANEL_H
            # bolts along the top and bottom edges
            n = int(round((y1 - y0) / 0.42))
            for i in range(n + 1):
                y = y0 + 0.09 + (y1 - y0 - 0.18) * i / n
                for z in (zh - 0.07, -zh + 0.07):
                    bolt(b, (sx * 0, y, z), N, top_h - 0.01, top_h + 0.022)
            if top != 'panel':
                # an access hatch low on the plate
                hy = (y0 + y1) / 2
                hc = Vector((0, hy, -0.40))
                plate(b, hc, N, Y, 0.27, 0.16, 0.03, top_h - 0.01, top_h + 0.02, 0.01, 'hatch', 'hatch')
                for dy in (-0.21, 0.21):
                    for dz in (-0.10, 0.10):
                        bolt(b, (0, hy + dy, -0.40 + dz), N, top_h + 0.01, top_h + 0.035, 0.025)
                box(b, Vector((sx * (top_h + 0.03), hy, -0.40)), (0.03, 0.16, 0.05), (X, Y, Z), 'trim')   # handle
        # the cooling vent on the middle panel: a raised frame round a dark recess with slanted slats
        top_h = A + PANEL_H
        vc = Vector((0, 0, 0.05))
        vw, vh = 0.62, 0.34
        rloft(b, vc, N, Y, vw, vh, 0.04, [(0.07, top_h - 0.01, None), (0.07, top_h + 0.04, 'trim'), (0.055, top_h + 0.055, 'trim'),
                                         (0, top_h + 0.055, 'trim'), (0, top_h + 0.01, 'vent')], 'vent')
        ns = 6
        tilt = math.radians(35)
        Vs = Z * math.cos(tilt) - N * math.sin(tilt)
        for i in range(ns):
            z = -vh + 2 * vh * (i + 0.5) / ns + 0.05
            box(b, Vector((sx * (top_h + 0.02), 0, z)), (2 * vw + 0.02, 0.08, 0.014), (Y, Vs, Vs.cross(Y).normalized()), 'slat')
        for dy in (-0.4, 0.0, 0.4):
            for dz in (0.05 - 0.3675, 0.05 + 0.3675):
                bolt(b, (0, dy, dz), N, top_h + 0.045, top_h + 0.075, 0.024)
        # middle panel bolts at its ends
        for y in (-0.98, 0.98):
            for z in (-0.5, 0.0, 0.5):
                bolt(b, (0, y, z), N, top_h - 0.01, top_h + 0.022)

    # top and bottom panels fore and aft of the openings
    for s in (1, -1):
        N = Z * s
        for y0, y1 in ((1.42, 2.82), (-2.82, -1.42)):
            c = Vector((0, (y0 + y1) / 2, 0))
            rloft(b, c, N, X, 0.66, (y1 - y0) / 2, 0.06, [(0, A - 0.01, None), (0, A + PANEL_H - 0.02, 'panelch'),
                                                       (-0.02, A + PANEL_H, 'panelch')], 'panel')
            for x in (-0.57, 0.57):
                for i in range(4):
                    y = y0 + 0.1 + (y1 - y0 - 0.2) * i / 3
                    bolt(b, (x, y, 0), N, A + PANEL_H - 0.01, A + PANEL_H + 0.022)
        # bolts on the frame round the opening
        for x in (-(HX + FR / 2), HX + FR / 2):
            for i in range(5):
                bolt(b, (x, -HY + 2 * HY * i / 4, 0), N, A + FR_H - 0.01, A + FR_H + 0.018, 0.025)
        for y in (-(HY + FR / 2), HY + FR / 2):
            for x in (-0.45, 0.0, 0.45):
                bolt(b, (x, y, 0), N, A + FR_H - 0.01, A + FR_H + 0.018, 0.025)


def lugs(b):
    for y in (-LUG_Y, LUG_Y):
        c = Vector((0, y, 0))
        rloft(b, c, Z, X, 0.20, 0.30, 0.05, [(0, A + 0.02, None), (0, SADDLE_TOP - 0.02, 'lug'), (-0.02, SADDLE_TOP, 'lug')], 'lugplate')
        for dx in (-0.13, 0.13):
            for dy in (-0.22, 0.22):
                bolt(b, (dx, y + dy, 0), Z, SADDLE_TOP - 0.01, SADDLE_TOP + 0.022, 0.03)
        eye(b, Vector((0, y, SADDLE_TOP)), Y, Z, X, EYE_R, EYE_ZC - SADDLE_TOP, EYE_R, EYE_HOLE, EYE_T, 'eye')
        # sway-brace pads either side
        for dx in (-0.40, 0.40):
            for dy in (-0.42, 0.42):
                plate(b, Vector((dx, y + dy, 0)), Z, X, 0.09, 0.12, 0.02, A + 0.02, A + 0.065, 0.012, 'lug', 'pad')


def handling(b):
    """Lifting eyes on the upper chamfers, jack pads underneath."""
    for sx in (1, -1):
        Nn = Vector((sx, 0, 1)).normalized()
        T = Nn.cross(Y)
        mid = Vector((sx * (A - C / 2), 0, A - C / 2))
        for y in (-1.75, 1.75):
            c = mid + Y * y
            rloft(b, c, Nn, Y, 0.14, 0.09, 0.03, [(0, -0.01, None), (0, 0.025, 'lug'), (-0.012, 0.037, 'lug')], 'lugplate')
            eye(b, c + Nn * 0.037, Y, Nn, T, 0.07, 0.065, 0.07, 0.032, 0.05, 'eye')
    for sx in (1, -1):
        for y in (-2.45, 2.45):
            c = Vector((sx * 0.36, y, 0))
            plate(b, c, -Z, X, 0.15, 0.15, 0.04, A + 0.02, A + 0.075, 0.015, 'lug', 'lugplate')
            lathe(b, c, -Z, X, [(0.085, A + 0.07, None), (0.085, A + 0.09, 'pad'), (0.07, A + 0.1, 'pad')], 12, cap='pad')


def end_plate(b, y, N):
    """The slim cap plate on a box end."""
    rloft(b, Vector((0, y, 0)), N, Z, 0.70, 0.70, 0.22, [(0, -0.01, None), (0, END_H - 0.015, 'trim'), (-0.015, END_H, 'trim')], 'nose')


def nose(b):
    c = Vector((0, L2, 0))
    end_plate(b, L2, Y); end_plate(b, -L2, -Y)
    rloft(b, c, Y, Z, 0.34, 0.34, 0.12, [(0, -0.01, None), (0, 0.06, 'nose'), (-0.03, 0.09, 'nose')], 'trim')
    lathe(b, c, Y, Z, [(0.15, 0.08, None), (0.15, 0.13, 'nose'), (0.12, 0.155, 'nose')], 16, cap='trim')
    lathe(b, c, Y, Z, [(0.045, 0.15, None), (0.045, 0.20, 'bolt'), (0.02, 0.225, 'bolt')], 12, cap='bolt')
    for sx in (-1, 1):
        for sz in (-1, 1):
            bolt(b, (sx * 0.52, L2, sz * 0.52), Y, END_H - 0.01, END_H + 0.03, 0.04)
            bolt(b, (sx * 0.52, -L2, sz * 0.52), -Y, END_H - 0.01, END_H + 0.03, 0.04)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        bolt(b, (0.24 * math.cos(a), L2 + 0.09, 0.24 * math.sin(a)), Y, -0.01, 0.022, 0.028)


def canister(b):
    c = Vector((0, -L2, 0))
    r0, r1, r2, ln, fl = CAN
    lathe(b, c, -Y, Z, [(r0, -0.02, None), (r0, ln - 0.04, 'trim'), (r1, ln, 'trim'), (r2, ln, 'trim'), (r2, fl, 'canin')], 24,
          cap='canin', rot=math.pi / 24)
    # the riser eye on the well floor (its tip is the chute's confluence)
    eye(b, c - Y * fl, Z, -Y, X, 0.03, 0.03, 0.03, 0.014, 0.03, 'eye')
    # hinge block and latch on the rim
    for a in (0.5 * math.pi, 1.5 * math.pi):
        p = c - Y * (ln + 0.015) + (Z * math.sin(a) + X * math.cos(a)) * 0.43
        box(b, p, (0.14, 0.04, 0.06) if a < math.pi else (0.10, 0.04, 0.06), (X, Y, Z), 'trim')
    # stencilled ring of bolts round the canister base
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        bolt(b, (0.60 * math.cos(a), -L2, 0.60 * math.sin(a)), -Y, END_H - 0.01, END_H + 0.03, 0.035)


def chute_hatch(b):
    c = Vector((0, -L2, 0))
    lathe(b, c, -Y, Z, [(HATCH_R, HATCH_H[0], None), (HATCH_R, HATCH_H[1], 'chutehatch'), (HATCH_R - 0.015, HATCH_H[2], 'chutehatch')],
          24, cap='chutehatch', cap0='chutehatch', rot=math.pi / 24)
    lathe(b, c, -Y, Z, [(0.11, HATCH_H[2] - 0.01, None), (0.11, HATCH_H[2] + 0.015, 'hub'), (0.09, HATCH_H[2] + 0.025, 'hub')], 12, cap='hub')
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        d = X * math.cos(a) + Z * math.sin(a)
        box(b, c - Y * (HATCH_H[2] + 0.008) + d * 0.22, (0.22, 0.026, 0.05), (d, Y, d.cross(Y)), 'trim')
    for k in range(4):
        a = k * math.pi / 2
        bolt(b, (0.31 * math.cos(a), -L2 - HATCH_H[2], 0.31 * math.sin(a)), -Y, -0.01, 0.018, 0.022)


def door(s, fore):
    """One door (world coordinates) and its closed centre."""
    b = B()
    N = Z * s
    sy = 1 if fore else -1
    y0, y1 = DOOR_Y
    yc = sy * (y0 + y1) / 2
    c = Vector((0, yc, 0))
    hv = (y1 - y0) / 2
    rloft(b, c, N, X, DOOR_HX, hv, 0.0, [(0, DOOR_Z[0], None), (0, DOOR_Z[1] - 0.012, 'door'), (-0.012, DOOR_Z[1], 'door')],
          'door', 'baydark')
    # ribs across the door, and a seal bar on the meeting edge
    for t in (-0.30, 0.0, 0.30):
        rc = Vector((0, yc + sy * t, 0))
        rloft(b, rc, N, X, DOOR_HX - 0.05, 0.045, 0.0, [(0, DOOR_Z[1] - 0.005, None), (0, DOOR_Z[2] - 0.01, 'doorrib'),
                                                      (-0.01, DOOR_Z[2], 'doorrib')], 'doorrib')
    sc = Vector((0, sy * (y0 + 0.035), 0))
    rloft(b, sc, N, X, DOOR_HX - 0.03, 0.03, 0.0, [(0, DOOR_Z[1] - 0.005, None), (0, DOOR_Z[2] - 0.008, 'trim'),
                                                 (-0.008, DOOR_Z[2], 'trim')], 'trim')
    for x in (-0.5, -0.17, 0.17, 0.5):
        bolt(b, (x, yc + sy * 0.45, 0), N, DOOR_Z[1] - 0.01, DOOR_Z[1] + 0.015, 0.025)
    origin = Vector((0, yc, s * (DOOR_Z[0] + DOOR_Z[2]) / 2))
    return b, origin


def perp(d):
    """A unit vector at right angles to d."""
    d = Vector(d).normalized()
    a = X if abs(d.x) < 0.9 else Y
    return (a - d * a.dot(d)).normalized()


def pipe(b, pts, r, name, sides=8, bend=0.06, caps=False):
    """A round pipe along a polyline, its corners bent round arcs of radius `bend` (ends open: bury them)."""
    pts = [Vector(p) for p in pts]
    path = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, c, d = pts[i - 1], pts[i], pts[i + 1]
        u1, u2 = (c - a).normalized(), (d - c).normalized()
        ang = u1.angle(u2)
        if ang < 1e-3: path.append(c); continue
        inward = (u2 - u1 * u1.dot(u2)).normalized()
        ctr = c - u1 * (bend * math.tan(ang / 2)) + inward * bend
        k = max(2, int(math.ceil(ang / math.radians(31))))
        path += [ctr + (-inward * math.cos(ang * j / k) + u1 * math.sin(ang * j / k)) * bend for j in range(k + 1)]
    path.append(pts[-1])
    n = len(path)
    tang = [(path[min(i + 1, n - 1)] - path[max(i - 1, 0)]).normalized() for i in range(n)]
    nrm = perp(tang[0])
    rings = []
    for i in range(n):
        nrm = (nrm - tang[i] * nrm.dot(tang[i])).normalized()
        bi = tang[i].cross(nrm)
        rings.append([path[i] + (nrm * math.cos(2 * math.pi * k / sides) + bi * math.sin(2 * math.pi * k / sides)) * r
                      for k in range(sides)])
    uvs = [(0.25, 0.25), (0.75, 0.25), (0.75, 0.75), (0.25, 0.75)]
    for i in range(n - 1):
        m = (path[i] + path[i + 1]) / 2
        for k in range(sides):
            k2 = (k + 1) % sides
            q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            F(b, q, name, sum(q, Vector()) / 4 - m, uvs)
    if caps:
        F(b, rings[0], name, -tang[0]); F(b, rings[-1], name, tang[-1])


def flange(b, c, d, r, w=0.011, name='hub', seg=8):
    """A flange (a short fat disc) round a pipe at c, along direction d."""
    lathe(b, c, d, perp(d), [(r, -w, None), (r, w, name)], seg, cap=name, cap0=name, rot=math.pi / seg)


def capacitor(b, x, y, sz, h0, h1, r, wall, reach):
    """A cylindrical capacitor standing along Z * sz from |z| = h0 to h1, with hazard-banded ends, an insulator post on
    its top, and two brackets back to the wall (horizontal unit vector `wall`, its face `reach` from the capacitor's
    axis)."""
    c, N, e = Vector((x, y, 0)), Z * sz, 0.008
    lathe(b, c, N, X, [(r + e, h0, None), (r + e, h0 + 0.05, 'capband'), (r, h0 + 0.05, 'capband'), (r, h1 - 0.10, 'capbody'),
                       (r + e, h1 - 0.10, 'capband'), (r + e, h1 - 0.04, 'capband'), (r - 0.02, h1, 'capband')], 10,
          cap='trim', cap0='capband', rot=math.pi / 10)
    lathe(b, c, N, X, [(r * 0.4, h1 - 0.01, None), (r * 0.4, h1 + 0.03, 'hub'), (r * 0.28, h1 + 0.04, 'hub')], 6, cap='hub')
    w = Vector(wall)
    for h in (h0 + 0.16, h1 - 0.22):
        box(b, c + N * h + w * ((reach + 0.01 + r * 0.5) / 2), (reach + 0.01 - r * 0.5, 0.045, 0.035) if abs(w.x) > 0.5 else
            (0.045, reach + 0.01 - r * 0.5, 0.035), (X, Y, Z), 'trim')


def cradle():
    """The static containment ring round the core with its emitter pylons, arms and bracing struts, and the machinery
    filling the core chamber round it: capacitor banks, coolant lines, cabinets, junction boxes and cable trays."""
    b = B()
    ri, ro, hz = STAT
    lathe(b, (0, 0, 0), Z, X, [(ro, -hz, None), (ro, hz, 'cradle'), (ri, hz, 'cradle'), (ri, -hz, 'cradle'), (ro, -hz, 'cradle')], 24,
          rot=math.pi / 24)
    # emitter pylons on the ring's inner face, pointing at the core
    for k in range(8):
        a = math.pi / 8 + k * math.pi / 4
        d = X * math.cos(a) + Y * math.sin(a)
        box(b, d * (ri + 0.005), (0.07, 0.09, 0.11), (d, Z.cross(d), Z), 'emitter')
        lathe(b, (0, 0, 0), -d, Z, [(0.032, -ri + 0.02, None), (0.032, -ri + 0.045, 'hub'), (0.018, -ri + 0.065, 'emitter')], 8,
              cap='emitter', rot=math.pi / 8)
    # arms to the chamber walls, with mounting plates
    for sy in (1, -1):
        box(b, (0, sy * (ro + CY + 0.03) / 2, 0), (0.12, CY + 0.03 - ro + 0.04, 0.08), (X, Y, Z), 'cradle')
        box(b, (0, sy * (CY - 0.02), 0), (0.30, 0.06, 0.30), (X, Y, Z), 'trim')
    for sx in (1, -1):
        box(b, (sx * (ro + CX + 0.03) / 2, 0, 0), (CX + 0.03 - ro + 0.04, 0.12, 0.08), (X, Y, Z), 'cradle')
        box(b, (sx * (CX - 0.02), 0, 0), (0.06, 0.30, 0.30), (X, Y, Z), 'trim')
    # corner coolant risers (floor to ceiling) and the bracing struts from the ring to them
    for sx in (1, -1):
        for sy in (1, -1):
            rc = Vector((sx * 0.86, sy * 1.17, 0))
            pipe(b, [rc - Z * 0.985, rc + Z * 0.985], 0.04, 'pipe')
            for z in (-0.45, 0.45):
                flange(b, rc + Z * z, Z, 0.058)
            p0 = Vector((sx * 0.40, sy * 0.40, 0)); u = (rc - p0).normalized()
            box(b, (p0 + rc) / 2, ((rc - p0).length, 0.05, 0.05), (u, Z.cross(u), Z), 'cradle')
    for sz in (1, -1):
        # side walls: four capacitors in the bays between the wall ribs, a power cabinet in the middle, and a pair of
        # coolant lines along the wall, the lower one branching into the ring
        for sx in (1, -1):
            for y in (-0.835, -0.615, 0.615, 0.835):
                capacitor(b, sx * 0.80, y, sz, 0.33, 0.86, 0.085, X * sx, CX - 0.80)
            N = -X * sx
            cc = Vector((0, 0, sz * 0.575))
            rloft(b, cc, N, Y, 0.30, 0.215, 0.02, [(0, -(CX + 0.01), None), (0, -(CX - 0.12) - 0.015, 'panelch'),
                                                   (-0.015, -(CX - 0.12), 'panelch')], 'hatch')
            plate(b, cc, N, Y, 0.20, 0.14, 0.02, -(CX - 0.12) - 0.005, -(CX - 0.12) + 0.016, 0.008, 'panelch', 'panel')
            box(b, Vector((sx * (CX - 0.12 - 0.03), 0.13, sz * 0.575)), (0.03, 0.04, 0.12), (X, Y, Z), 'capband')
            for y in (-0.15, 0.15):
                pipe(b, [(sx * 0.86, y, sz * 0.77), (sx * 0.86, y, sz * 0.985)], 0.02, 'hub', 6)
            for z, fy in ((0.17, 0.55), (0.25, 0.95)):
                pipe(b, [(sx * 0.76, -CY - 0.02, sz * z), (sx * 0.76, CY + 0.02, sz * z)], 0.03, 'pipe')
                for y in (-fy, fy):
                    flange(b, (sx * 0.76, y, sz * z), Y, 0.044)
            for y in (-0.72, 0.0, 0.72):
                box(b, (sx * 0.825, y, sz * 0.21), (0.21, 0.05, 0.18), (X, Y, Z), 'trim')
            for sy in (1, -1):
                yb = sy * 0.36; xb = sx * math.sqrt(STAT_R ** 2 - 0.36 ** 2)
                pipe(b, [(sx * 0.76, yb, sz * 0.17), (xb, yb, sz * 0.17), (xb, yb, sz * 0.02)], 0.028, 'pipe', bend=0.05)
        # end walls: two big capacitors, coolant lines from the ring, junction boxes feeding a cable tray
        for sy in (1, -1):
            for sx in (1, -1):
                capacitor(b, sx * 0.66, sy * 1.10, sz, 0.33, 0.86, 0.10, Y * sy, CY - 1.10)
                N = -Y * sy
                jc = Vector((sx * 0.28, 0, sz * 0.56))
                rloft(b, jc, N, X, 0.09, 0.12, 0.015, [(0, -(CY + 0.01), None), (0, -(CY - 0.09) - 0.012, 'panelch'),
                                                     (-0.012, -(CY - 0.09), 'panelch')], 'hatch')
                box(b, Vector((sx * 0.28, sy * (CY - 0.09 - 0.012), sz * 0.60)), (0.05, 0.03, 0.035), (X, Y, Z), 'capband')
                for dx in (-0.04, 0.04):
                    pipe(b, [(sx * 0.28 + dx, sy * (CY - 0.045), sz * 0.67), (sx * 0.28 + dx, sy * (CY - 0.045), sz * 0.83)],
                         0.016, 'hub', 6)
            box(b, (0, sy * (CY - 0.03), sz * 0.84), (0.80, 0.08, 0.05), (X, Y, Z), 'trim')
            for x in (-0.12, 0.0, 0.12):
                y0 = sy * math.sqrt(STAT_R ** 2 - x * x)
                pipe(b, [(x, y0, sz * 0.02), (x, y0, sz * 0.20), (x, sy * (CY + 0.02), sz * 0.20)], 0.03, 'pipe', bend=0.05)
                flange(b, (x, sy * 1.12, sz * 0.20), Y, 0.044)
    return b


def gimbal_ring(N, U, key):
    """A thin flat ring of rectangular section round the axis N (its plane is normal to N), a flat facet facing U."""
    b = B()
    r, dr, t = GYRO[key]
    ri, ro = r - dr, r + dr
    lathe(b, (0, 0, 0), N, U, [(ro, -t, None), (ro, t, 'cage'), (ri, t, 'cage'), (ri, -t, 'cage'), (ro, -t, 'cage')], GSEG,
          rot=math.pi / GSEG)
    return b


def boss(b, d, r0, r1, rad):
    """A round bearing boss on a ring's outer face, along direction d from the centre (its base sunk into the ring)."""
    U = X if abs(Vector(d).x) < 0.9 else Y
    lathe(b, (0, 0, 0), d, U, [(rad, r0, None), (rad, r1 - 0.006, 'hub'), (rad - 0.006, r1, 'hub')], 12, cap='hub', cap0='hub')


def pin(b, d, r0, r1, rad):
    """A pivot pin along direction d from r0 to r1 from the centre (both ends buried in the rings it joins)."""
    U = X if abs(Vector(d).x) < 0.9 else Y
    lathe(b, (0, 0, 0), d, U, [(rad, r0, None), (rad, r1, 'bolt')], 8, cap='bolt', cap0='bolt', rot=math.pi / 8)


def gyro_outer():
    """The outer gimbal ring (XZ plane): bearing nubs top and bottom (its spin axis, Z), bosses at +/-X for the middle
    ring's pins."""
    b = gimbal_ring(Y, X, 'outer')
    r, dr, _ = GYRO['outer']
    for s in (1, -1):
        boss(b, Z * s, r + dr - 0.008, r + dr + 0.030, 0.032)
        boss(b, X * s, r + dr - 0.008, r + dr + 0.022, 0.028)
    return b


def gyro_middle():
    """The middle gimbal ring (XY plane): pins along X into the outer ring's bosses, bosses at +/-Y for the inner ring."""
    b = gimbal_ring(Z, X, 'middle')
    r, dr, _ = GYRO['middle']
    ro = GYRO['outer']
    for s in (1, -1):
        pin(b, X * s, r, ro[0] + ro[1] + 0.012, 0.012)
        boss(b, Y * s, r + dr - 0.008, r + dr + 0.016, 0.024)
    return b


def gyro_inner():
    """The inner gimbal ring (YZ plane): pins along Y into the middle ring's bosses."""
    b = gimbal_ring(X, Y, 'inner')
    r, dr, _ = GYRO['inner']
    rm = GYRO['middle']
    for s in (1, -1):
        pin(b, Y * s, r, rm[0] + rm[1] + 0.008, 0.010)
    return b


def orb():
    """The light source: a smooth UV-sphere, mapped into the orb swatch."""
    b = B()
    bmesh.ops.create_uvsphere(b.bm, u_segments=24, v_segments=14, radius=ORB_R)
    r = REG['orb']
    for f in b.bm.faces:
        f.smooth = True
        for loop in f.loops:
            p = loop.vert.co.normalized()
            u = (math.atan2(p.y, p.x) / (2 * math.pi)) % 1.0; v = math.acos(max(-1.0, min(1.0, p.z))) / math.pi
            loop[b.uv].uv = (r[0] + (r[2] - r[0]) * (0.1 + 0.8 * u), r[1] + (r[3] - r[1]) * (0.1 + 0.8 * v))
    return b

# ---------------------------------------------------------------- the drogue chute (in the chute empty's frame)

def canopy_point(phi_deg, th, bulge=True):
    phi = math.radians(phi_deg); phi0 = math.radians(PHI[0])
    y_sk = -CHUTE_RISER - CHUTE_LINES
    r = CANOPY_RM * math.cos(phi)
    y = y_sk - CANOPY_DM * (math.sin(phi) - math.sin(phi0))
    if bulge:
        f = (th * NGORE / (2 * math.pi)) % 1.0
        r *= 1 + 0.035 * math.sin(math.pi * f) * (0.4 + 0.6 * math.cos(phi))
    return Vector((r * math.cos(th), y, r * math.sin(th)))


def canopy():
    b = B()
    phi0 = math.radians(PHI[0])
    centre = Vector((0, -CHUTE_RISER - CHUTE_LINES + CANOPY_DM * math.sin(phi0), 0))
    nth = NGORE * GSUB
    th = [2 * math.pi * j / nth for j in range(nth)]
    outer = [[canopy_point(p, t) for t in th] for p in PHI]
    inner = [[q - (q - centre).normalized() * 0.025 for q in row] for row in outer]
    for i in range(len(PHI) - 1):
        for j in range(nth):
            j2 = (j + 1) % nth
            g = j // GSUB
            name = 'cblue' if PHI[i] == 15 else ('white' if g % 2 == 0 else 'cgrey')
            q = [outer[i][j], outer[i][j2], outer[i + 1][j2], outer[i + 1][j]]
            uvs = [((j % GSUB) / GSUB, 0), ((j % GSUB + 1) / GSUB, 0), ((j % GSUB + 1) / GSUB, 1), ((j % GSUB) / GSUB, 1)]
            F(b, q, name, sum(q, Vector()) / 4 - centre, uvs)
            q = [inner[i][j], inner[i][j2], inner[i + 1][j2], inner[i + 1][j]]
            F(b, q, name, centre - sum(q, Vector()) / 4, uvs)
    # smooth cloth: weld each surface's corners (the two surfaces stay 2.5 cm apart) and shade smooth
    bmesh.ops.remove_doubles(b.bm, verts=b.bm.verts[:], dist=0.001)
    for f in b.bm.faces: f.smooth = True
    # rims joining the two surfaces at the skirt and round the vent (flat, not welded)
    for i, k in ((0, 1), (len(PHI) - 1, len(PHI) - 2)):
        for j in range(nth):
            j2 = (j + 1) % nth
            q = [outer[i][j], outer[i][j2], inner[i][j2], inner[i][j]]
            F(b, q, 'line', outer[i][j] - outer[k][j])
    return b


def rigging():
    b = B()
    q = Vector((0, -CHUTE_RISER, 0))
    box(b, q / 2, (0.08, CHUTE_RISER, 0.025), (X, Y, Z), 'line')
    box(b, q, (0.14, 0.14, 0.14), (X, Y, Z), 'trim')
    for g in range(NGORE):
        p = canopy_point(PHI[0], 2 * math.pi * g / NGORE, bulge=False)
        p = p + (p - q).normalized() * 0.03
        u = (p - q).normalized()
        s1 = u.cross(Z if abs(u.z) < 0.9 else X).normalized(); s2 = u.cross(s1)
        box(b, (p + q) / 2, ((p - q).length, 0.035, 0.035), (u, s1, s2), 'line')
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
            em[y0:y1, x0:x1] = np.array(glow) * (0.5 + 0.5 * (1 - edge))[..., None]

    grey = lambda v: (v, v, v * 1.02)
    spec = {'hull': (0.53, 1.12, 0.45), 'hullch': (0.49, 1.15, 0.45), 'panel': (0.40, 1.2, 0.5), 'panelch': (0.45, 1.18, 0.55),
            'trim': (0.33, 1.25, 0.5), 'bay': (0.25, 1.15, 0.35), 'baydark': (0.20, 1.1, 0.3), 'door': (0.42, 1.2, 0.5),
            'doorrib': (0.36, 1.25, 0.55), 'bolt': (0.30, 1.3, 0.6), 'lug': (0.36, 1.3, 0.55), 'lugplate': (0.44, 1.2, 0.5),
            'hatch': (0.47, 1.15, 0.5), 'vent': (0.17, 1.0, 0.25), 'slat': (0.34, 1.2, 0.5), 'cradle': (0.33, 1.25, 0.55),
            'cage': (0.38, 1.3, 0.65), 'canin': (0.19, 1.05, 0.3), 'pad': (0.27, 1.15, 0.4), 'hub': (0.30, 1.3, 0.6),
            'chutehatch': (0.46, 1.18, 0.5), 'eye': (0.37, 1.3, 0.6), 'nose': (0.44, 1.2, 0.5), 'emitter': (0.26, 1.2, 0.5),
            }
    for name, (v, rim, g) in spec.items():
        i = SLOTS.index(name); a = slot_rect(i, 0)
        paint(a, REG[name], grey(v), rim, g)
    for name, c, g in (('capbody', (0.30, 0.37, 0.46), 0.55), ('capband', (0.80, 0.62, 0.18), 0.45), ('pipe', (0.70, 0.45, 0.28), 0.7)):
        paint(slot_rect(SLOTS.index(name), 0), REG[name], c, 1.2, g)
    cloth = {'white': (0.90, 0.90, 0.88), 'cgrey': (0.68, 0.69, 0.70), 'cblue': (0.22, 0.42, 0.80), 'line': (0.80, 0.80, 0.78)}
    for name, c in cloth.items():
        paint(slot_rect(SLOTS.index(name), 0), REG[name], c, 0.97, 0.12, wear=0.04)
    paint(slot_rect(SLOTS.index('orb'), 0), REG['orb'], (0.82, 0.91, 1.0), 1.0, 0.9, glow=(0.85, 0.93, 1.0), wear=0.002)
    # the stencil plates: panel paint, then the letters in a lighter grey
    cap_u = 2.82 - 1.17 - 2 * 0.02; cap_v = 2 * 0.72 - 2 * 0.02
    for name, text, u0 in (('pa35', 'PA-35', 0.0), ('bobleft', 'BOBLEFT', 0.5)):
        reg = REG[name]
        paint((u0, 0.5, u0 + 0.5, 1.0), reg, grey(0.40), 1.2, 0.5, wear=0.025)
        px_u = (reg[2] - reg[0]) * N / cap_u; px_v = (reg[3] - reg[1]) * N / cap_v
        cell = 0.24 / 7
        width = (6 * len(text) - 1) * cell
        x0 = reg[0] * N + (cap_u / 2 - width / 2) * px_u
        ymid = reg[1] * N + (cap_v / 2 + 0.22) * px_v
        lay = np.zeros((N, N, 3), np.float32)
        mulib.stencil(lay, text, x0, ymid, cell * px_u, cell * px_v, (1, 1, 1))
        m = lay[..., 0] > 0.5
        alb[m] = alb[m] * 0.25 + np.array(grey(0.62)) * 0.75 * (0.95 + 0.08 * grain[m][:, None])
        gl[m] = 0.35
    main = mulib.save_png('StoneBurner', np.clip(alb, 0, 1), out, alpha=np.clip(gl, 0, 1))
    nrm = mulib.save_png('StoneBurner_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('StoneBurner_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- main

def obj(name, b, mat, parent, origin=None):
    if origin is not None:
        for v in b.bm.verts: v.co -= origin
    me = bpy.data.meshes.new(name)
    b.bm.to_mesh(me); b.bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    if origin is not None: ob.location = origin
    return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def nearest(ob):
    """The distance from the centre to the nearest point of the object's faces (its origin is the centre)."""
    from mathutils.geometry import closest_point_on_tri
    o, best, vs = Vector(), 1e9, ob.data.vertices
    for p in ob.data.polygons:
        q = [vs[i].co for i in p.vertices]
        for k in range(1, len(q) - 1):
            best = min(best, closest_point_on_tri(o, q[0], q[k], q[k + 1]).length)
    return best


def sweep(ob, axis, pin_r):
    """The radius of the sphere an object sweeps turning freely about the centre, leaving out its pins along `axis` (the
    axis it turns about inside its parent, so they don't sweep) out to pin_r from that axis."""
    return max(v.co.length for v in ob.data.vertices if (v.co - axis * v.co.dot(axis)).length > pin_r + 1e-4)


def bbox(obs):
    bpy.context.view_layer.update()
    lo = Vector((1e9,) * 3); hi = -lo
    for ob in obs:
        for v in ob.data.vertices:
            w = ob.matrix_world @ v.co
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    return lo, hi


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('StoneBurner', tex, nrm, None, spec=0.35, shininess=0.4)
    gmat = mulib.ksp_material('StoneBurnerGlow', tex, nrm, glow, spec=0.6, shininess=0.7)
    for it in gmat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(BLUE * 0.4), 1)
    cmat = mulib.ksp_material('StoneBurnerCanopy', tex, nrm, None, spec=0.1, shininess=0.1)

    model = mulib.root('model')
    b = B()
    hull(b)
    for s in (1, -1): bay(b, s)
    panels(b); lugs(b); handling(b); nose(b); canister(b)
    body = obj('body', b, mat, model)
    crad = obj('cradle', cradle(), mat, model)
    core = mulib.empty('core', model, (0, 0, 0))
    cg = mulib.empty('coreGlow', core, (0, 0, 0))
    orb_ob = obj('orb', orb(), gmat, cg)
    g_out = obj('gyroOuter', gyro_outer(), mat, core)
    g_mid = obj('gyroMiddle', gyro_middle(), mat, g_out)
    g_in = obj('gyroInner', gyro_inner(), mat, g_mid)
    doors = {}
    for s, sname in ((1, 'Top'), (-1, 'Bottom')):
        for fore, fname in ((True, 'Fore'), (False, 'Aft')):
            db, org = door(s, fore)
            doors[f'door{sname}{fname}'] = obj(f'door{sname}{fname}', db, mat, model, org)
    hb = B(); chute_hatch(hb)
    hatch = obj('chuteHatch', hb, mat, model, Vector((0, -L2 - HATCH_H[1], 0)))
    chute = mulib.empty('chute', model, (0, CONFLUENCE_Y, 0))
    can = obj('canopy', canopy(), cmat, chute)
    rig = obj('rigging', rigging(), cmat, chute)

    # clearances: the orb inside the inner ring, each ring's sweep inside the next, the whole gyroscope's sweep inside
    # the static machinery
    near_in, near_mid, near_out = nearest(g_in), nearest(g_mid), nearest(g_out)
    sw_in, sw_mid, sw_out = sweep(g_in, Y, 0.010), sweep(g_mid, X, 0.012), sweep(g_out, Z, 0.0)
    near_static = min(nearest(crad), nearest(body))
    gaps = {'orb/inner': near_in - ORB_R, 'inner/middle': near_mid - sw_in, 'middle/outer': near_out - sw_mid,
            'gyroscope/static': near_static - sw_out}
    print(f'gyro: inner {near_in:.4f}..{sw_in:.4f}, middle {near_mid:.4f}..{sw_mid:.4f}, outer {near_out:.4f}..{sw_out:.4f};'
          f' static machinery from {near_static:.4f}; gaps ' + ', '.join(f'{k} {v * 1000:.1f} mm' for k, v in gaps.items()))
    assert min(gaps.values()) > 0.012 and gaps['gyroscope/static'] >= SWEEP_MARGIN, gaps

    parts = [body, crad, g_out, g_mid, g_in, orb_ob, hatch] + list(doors.values())
    total = sum(tris(x) for x in parts + [can, rig])
    lo, hi = bbox(parts)
    print(f'Stone Burner: {total} triangles: ' + ', '.join(f'{x.name} {tris(x)}' for x in parts + [can, rig]))
    print(f'bomb x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}; lug top {LUG_TOP:.3f}; confluence y {CONFLUENCE_Y:.3f}')
    clo, chi = bbox([can, rig])
    print(f'chute x {clo.x:.3f}..{chi.x:.3f}, y {clo.y:.3f}..{chi.y:.3f}, z {clo.z:.3f}..{chi.z:.3f}')

    # collider: a convex hull round the box, the lugs, nose boss and canister
    ce_c = C - CE * (2 - math.sqrt(2))
    pts = octagon(A - CE, ce_c, -L2) + octagon(A, C, -L2 + CE) + octagon(A, C, L2 - CE) + octagon(A - CE, ce_c, L2)
    pts += [Vector((x, y, LUG_TOP)) for x in (-0.05, 0.05) for y in (-LUG_Y - 0.1, -LUG_Y + 0.1, LUG_Y - 0.1, LUG_Y + 0.1)]
    pts += [Vector((x, L2 + 0.15, z)) for x in (-0.15, 0.15) for z in (-0.15, 0.15)]
    pts += [Vector((0.46 * math.cos(a), -L2 - CAN[3], 0.46 * math.sin(a))) for a in np.linspace(0, 2 * math.pi, 8, endpoint=False)]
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
        closed = {k: v.location.copy() for k, v in doors.items()}

        def state(opened=False, chute_on=False, spin=0.0, gyro=(0, 0, 0)):
            def f():
                for k, d in doors.items():
                    d.location = closed[k] + Y * ((DOOR_SLIDE if 'Fore' in k else -DOOR_SLIDE) if opened else 0)
                core.rotation_euler = (0, 0, math.radians(spin))
                g_out.rotation_euler = (0, 0, math.radians(gyro[0]))       # (about its Z = Unity Y)
                g_mid.rotation_euler = (math.radians(gyro[1]), 0, 0)       # (about its X = Unity X)
                g_in.rotation_euler = (0, math.radians(gyro[2]), 0)        # (about its Y = Unity Z)
                chute.hide_render = not chute_on
                for ch in chute.children: ch.hide_render = not chute_on
                hatch.hide_render = chute_on
            return f
        f = o['preview']
        mulib.render_previews(f, [
            ('stoneburner-closed.png', (9.5, 10.5, 6.0), state()),
            ('stoneburner-closed-rear.png', (-8.0, -11.0, -4.0), state()),
            ('stoneburner-side.png', (16.0, 0.4, 0.6), state()),
            ('stoneburner-side-left.png', (-16.0, -0.4, 0.6), state()),
            ('stoneburner-open-top.png', (4.2, 4.6, 7.5), state(True, spin=20, gyro=(25, 35, 50)), (0, 0, 0.3)),
            ('stoneburner-open-bottom.png', (-4.0, -4.4, -7.2), state(True, spin=20, gyro=(25, 35, 50)), (0, 0, -0.3)),
            ('stoneburner-core-closeup.png', (1.3, 1.6, 3.6), state(True, spin=20, gyro=(25, 35, 50)), (0, 0, 0.2)),
            ('stoneburner-bay-top.png', (2.0, 2.9, 4.4), state(True, spin=20, gyro=(25, 35, 50)), (0, 0, 0.0)),
            ('stoneburner-bay-bottom.png', (-2.0, -2.9, -4.4), state(True, spin=20, gyro=(25, 35, 50)), (0, 0, 0.0)),
            ('stoneburner-chute.png', (34.0, 14.0, 14.0), state(chute_on=True), (0, -5.5, 0)),
            ('stoneburner-chute-front.png', (5.0, 10.0, 4.0), state(chute_on=True), (0, -6.0, 0)),
            ('stoneburner-tail.png', (2.2, -6.0, 1.5), state(), (0, -3.3, 0)),
            ('stoneburner-tail-open.png', (1.6, -5.5, 1.2), state(chute_on=True), (0, -3.3, 0)),
            ('stoneburner-lugs.png', (3.0, 4.5, 3.4), state(), (0, 2.0, 1.2)),
            ('stoneburner-nose.png', (3.0, 7.5, 1.6), state(), (0, 3.0, 0)),
        ])


main()
