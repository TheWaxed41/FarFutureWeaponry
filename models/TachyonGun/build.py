"""Tachyon Gun, the "chronometer rifle": a fixed forward gun firing a thin bright-green pulse beam that slows time on
what it hits. A long octagonal barrel shroud in dark gunmetal with brass bands and brass edge rails, vent slots along
its sides (a dark core behind them), two green glowing bands, then a row of emitter slots near the muzzle through which
a green crystal shows, and a squared muzzle frame round the crystal's pointed tip. At the back an angular receiver
block of layered plates: a framed louvre vent on its right (+X) side and, set into its left (-X) side, a flat recessed
precision chronometer: a dark dial with chunky luminous hour marks under a brass bezel, with two hands. A low angular
saddle and strut carry it on a base plate.

Run with tools/model.py TachyonGun. Writes model.mu, TachyonGun.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its base, at the origin (under roughly its centre of mass), and stands out of the hull
along +Z; it fires along +Y. The shroud's axis is along Y at height AX.
Transforms (children of the model root unless said):
- "dialPivot" (empty at the dial face's centre, on the receiver's -X side, rotated +90 deg about Z so its local +Y
  points out of the dial, world -X; its local +Z is world up, the dial's 12 o'clock).
- "hourHand", "minuteHand": children of dialPivot, identity rotation, origin at the dial centre, each built pointing up
  (local +Z) and lying a little proud of the dial along local +Y. Turn them about local +Y (Unity local +Z, the dial's
  normal): a NEGATIVE Blender angle is clockwise seen looking at the dial, i.e. a POSITIVE Unity angle about
  (0, 0, 1) (StateGlow spinAxis = 0, 0, 1).
- "lens" (empty) with "emitterCrystal" (the crystal core seen through the muzzle slots) and "lensTip" (its pointed tip
  in the muzzle frame); "rings" (empty) with "ringBands" (two glowing bands round the shroud): glow groups (green).
- "fireTransform": on the axis just in front of the crystal tip.
Texture (1024 x 1024): u 0-0.5, v 0.5-1 the dial (the disc mapped onto it); v 0-0.5 sixteen swatches (8 columns x 2
rows, see SW). Each flat face maps onto a whole swatch, whose painted rim (worn lighter edges, a bevel in the normal
map) follows the face's edges; the emissive map lights the glow swatches and the dial's hour marks (a faint lume at the
material's default _EmissiveColor).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve

# Sizes (m).
AX = 0.27                                        # the shroud's axis height
REC_Y0, REC_Y1 = -0.90, -0.10                    # the receiver block
REC_X, REC_Z0, REC_Z1, REC_CH = 0.15, 0.10, 0.42, 0.04
SH_RO, SH_RI = 0.095, 0.075                      # the shroud's octagon (circumradius), outside and inside
SH_Y0, SH_YA, SH_YB, SH_Y1 = -0.10, 0.50, 0.71, 1.00   # shroud: section A (vents) to SH_YA, bands, section B (emitter) to SH_Y1
VENTS_A = [(0.06 + 0.12 * i, 0.12 + 0.12 * i) for i in range(4)]          # vent slots along section A
VENTS_B = [(0.745 + 0.085 * i, 0.795 + 0.085 * i) for i in range(3)]      # emitter slots along section B
BRASS_BANDS = [(SH_YA, SH_YA + 0.04), (0.59, 0.62), (SH_YB - 0.04, SH_YB), (SH_Y1, SH_Y1 + 0.03)]
GLOW_BANDS = [(SH_YA + 0.04, 0.59), (0.62, SH_YB - 0.04)]
MZ_Y0, MZ_Y1, MZ_H, MZ_IN = 1.03, 1.13, 0.11, 0.062      # the squared muzzle frame (half sizes)
TIP_Y = 1.18                                     # the crystal's point
FIRE_Y = TIP_Y + 0.04
DIAL_Y, DIAL_Z = -0.50, 0.26                     # the dial's centre on the receiver's -X side
DIAL_R, BEZ_R, PLATE_H = 0.10, 0.128, 0.125      # dial radius, bezel outside, half the boss plate
DIAL_D = 0.022                                   # the dial face's height above the receiver's side (in the boss)
SEG = 32
SW = {'gun': 0, 'gunlight': 1, 'gundark': 2, 'brass': 3, 'brassdark': 4, 'recess': 5, 'crystal': 6, 'band': 7,
      'hand': 8, 'core': 9, 'plate': 10, 'bolt': 11}
GREEN = np.array([80, 255, 120]) / 255

# ---------------------------------------------------------------- atlas regions and faces

def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for k, i in SW.items()}
REG['dial'] = (0.005, 0.505, 0.495, 0.995)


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
    return b.face([b.v(p) for p in pts], uvs, smooth)


def poly(b, pts, name, outward, frame=None):
    """A convex polygon: one face up to quads, else a fan from its centre (all mapped over the whole polygon)."""
    pts = [Vector(p) for p in pts]
    if len(pts) <= 4: return F(b, pts, name, outward, frame=frame)
    c = sum(pts, Vector()) / len(pts)
    for i in range(len(pts)):
        F(b, [c, pts[i], pts[(i + 1) % len(pts)]], name, outward, pts, frame)


def loft(b, r0, r1, name, caps=True, capname=None, special=()):
    """A closed solid between two rings of points (same order): side quads and end caps, faces outward from its
    centre. special: [(direction, region, frame)]: faces whose normal is within ~25 deg of direction use that region."""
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


def xblk(b, lo, hi, name, ch=0.0):
    """A box from lo to hi, its edges along X chamfered by ch."""
    M = Matrix(((0, 1, 0, 0), (-1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))    # (prism's y -> -x, x -> y)
    prism(b, cham(lo[1], hi[1], lo[2], hi[2], ch), -hi[0], -lo[0], name, None, M)


def moved(b, build, matrix):
    b.bm.verts.ensure_lookup_table(); n0 = len(b.bm.verts)
    build()
    b.bm.verts.ensure_lookup_table()
    for v in b.bm.verts[n0:]: v.co = matrix @ v.co


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, 12); fine = mulib.value_noise(N, N, 160, 13)
    # Swatches: base colour, a worn rim along the face edges (rim factor), a bevel in the height map, gloss.
    spec = {'gun': ((0.2, 0.21, 0.23), 1.45, 0.45), 'gunlight': ((0.3, 0.31, 0.33), 1.35, 0.45),
            'gundark': ((0.12, 0.125, 0.135), 1.6, 0.4), 'brass': ((0.74, 0.57, 0.27), 1.2, 0.8),
            'brassdark': ((0.5, 0.38, 0.17), 1.3, 0.6), 'recess': ((0.045, 0.047, 0.05), 1.0, 0.15),
            'crystal': ((0.4, 1.0, 0.55), 1.0, 0.95), 'band': ((0.3, 0.85, 0.45), 1.0, 0.85),
            'hand': ((0.86, 0.9, 0.8), 0.8, 0.6), 'core': ((0.06, 0.08, 0.07), 1.0, 0.3),
            'plate': ((0.25, 0.26, 0.28), 1.4, 0.5), 'bolt': ((0.42, 0.43, 0.45), 1.2, 0.6)}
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
        if name in ('crystal', 'band'):
            em[y0:y1, x0:x1] = np.array((0.85, 1.0, 0.88)) * (0.85 + 0.15 * (1 - edge))[..., None]
    # The dial (u 0-0.5, v 0.5-1): deep blue-black with a fine-grained sunburst, a lighter chapter ring, 12 chunky
    # luminous hour blocks (a double block at 12, longer at 3/6/9), a small subdial at 6, a brass centre.
    H = N // 2
    yy, xx = np.mgrid[0:H, 0:H]
    r0 = REG['dial']
    fx = ((xx + 0.5) / N - (r0[0] + r0[2]) / 2) / ((r0[2] - r0[0]) / 2)
    fz = ((yy + 0.5) / N + 0.5 - (r0[1] + r0[3]) / 2) / ((r0[3] - r0[1]) / 2)
    rad = np.sqrt(fx * fx + fz * fz); ang = np.arctan2(fx, fz)
    d = np.zeros((H, H, 3), np.float32); de = np.zeros((H, H, 3), np.float32)
    d[:] = np.array((0.05, 0.06, 0.075)) * (0.9 + 0.2 * (0.5 + 0.5 * np.cos(ang * 60)))[..., None]
    d[(rad > 0.82) & (rad < 0.97)] = (0.13, 0.14, 0.16)
    d[rad > 0.97] = (0.62, 0.48, 0.22)
    lume = np.array((0.86, 0.95, 0.82)); lume_e = np.array((0.55, 0.95, 0.65))
    for k in range(12):
        a = 2 * math.pi * k / 12
        along = fx * math.sin(a) + fz * math.cos(a); across = fx * math.cos(a) - fz * math.sin(a)
        L0 = 0.52 if k % 3 == 0 else 0.6
        offs = (-0.07, 0.07) if k == 0 else (0.0,)
        for o in offs:
            m = (along > L0) & (along < 0.9) & (np.abs(across - o) < (0.05 if k == 0 else 0.055 if k % 3 else 0.065))
            d[m] = lume; de[m] = lume_e
    # the subdial at 6 o'clock: a ring and a short luminous pointer
    sx, sz = fx, fz + 0.36
    sr = np.sqrt(sx * sx + sz * sz)
    d[(sr > 0.17) & (sr < 0.21)] = (0.3, 0.31, 0.33)
    m = (np.abs(sx) < 0.03) & (sz > 0) & (sz < 0.15); d[m] = lume; de[m] = lume_e * 0.7
    d[rad < 0.08] = (0.62, 0.48, 0.22)
    alb[H:, :H] = d; em[H:, :H] = de; gl[H:, :H] = np.where(rad < 0.97, 0.85, 0.7)
    hg[H:, :H] = np.where(rad > 0.97, 1.5, 0)
    main = mulib.save_png('TachyonGun', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('TachyonGun_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('TachyonGun_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def octv(k, r, t=0.0):
    """A point on the shroud's octagon at radius r: along facet k's edge (t 0-1); facets are centred at 45k deg
    from +X towards +Z (k = 2 the top, 4 the -X side, 6 the bottom)."""
    a0 = math.radians(-22.5 + 45 * k); a1 = a0 + math.radians(45)
    p0 = Vector((r * math.cos(a0), r * math.sin(a0))); p1 = Vector((r * math.cos(a1), r * math.sin(a1)))
    p = p0.lerp(p1, t)
    return p.x, p.y + AX


def slab(b, k, y0, y1, ro, ri, name, t0=0.0, t1=1.0):
    pts = [octv(k, ro, t0), octv(k, ro, t1), octv(k, ri, t1), octv(k, ri, t0)]
    loft(b, [(x, y0, z) for x, z in pts], [(x, y1, z) for x, z in pts], name)


def ring(b, y0, y1, ro, ri, name):
    for k in range(8): slab(b, k, y0, y1, ro, ri, name)


def oct_poly(r, rot=0.0):
    return [(r * math.cos(math.radians(-22.5 + 45 * k) + rot), AX + r * math.sin(math.radians(-22.5 + 45 * k) + rot)) for k in range(8)]


def shroud_section(b, y0, y1, slots, facets, name='gun'):
    """The shell from y0 to y1; on the given facets, open slots (middle 64% of the facet) over the y ranges."""
    cuts = sorted({y0, y1} | {y for s in slots for y in s})
    for k in range(8):
        for ya, yb in zip(cuts, cuts[1:]):
            open_ = k in facets and any(s0 <= ya and yb <= s1 for s0, s1 in slots)
            if open_:
                slab(b, k, ya, yb, SH_RO, SH_RI, name, 0.0, 0.18)
                slab(b, k, ya, yb, SH_RO, SH_RI, name, 0.82, 1.0)
            else:
                slab(b, k, ya, yb, SH_RO, SH_RI, name)


def body():
    b = mulib.Builder()
    # ---- the mount: a chamfered base plate, a saddle under the receiver, a strut under the shroud's root, bolts
    blk(b, (-0.14, -0.78, -0.01), (0.14, 0.30, 0.04), 'plate', 0.025)
    prism(b, [(-0.125, 0.04), (0.125, 0.04), (0.105, REC_Z0 + 0.005), (-0.105, REC_Z0 + 0.005)], -0.82, -0.16, 'gundark')
    prism(b, [(-0.075, 0.04), (0.075, 0.04), (0.05, AX - 0.08), (-0.05, AX - 0.08)], -0.16, 0.24, 'gun')
    blk(b, (-0.085, -0.05, 0.04), (0.085, 0.16, 0.09), 'brassdark', 0.015)            # (a brass step on the strut's foot)
    for x in (-0.11, 0.11):
        for y in (-0.72, -0.48, 0.0, 0.24):
            blk(b, (x - 0.017, y - 0.017, 0.037), (x + 0.017, y + 0.017, 0.058), 'bolt', 0.006)   # (sunk 3 mm)
    # ---- the receiver: the main block, a stepped rear cap, layered top plates, brass side rails
    blk(b, (-REC_X, REC_Y0, REC_Z0), (REC_X, REC_Y1, REC_Z1), 'gun', REC_CH)
    blk(b, (-0.125, REC_Y0 - 0.035, 0.13), (0.125, REC_Y0, 0.39), 'gundark', 0.03)
    blk(b, (-0.06, REC_Y0 - 0.06, 0.2), (0.06, REC_Y0 - 0.035, 0.32), 'brassdark', 0.015)      # (the power socket)
    blk(b, (-0.04, REC_Y0 - 0.068, 0.22), (0.04, REC_Y0 - 0.06, 0.30), 'recess')
    blk(b, (-0.115, -0.86, REC_Z1 - 0.005), (0.115, -0.14, REC_Z1 + 0.025), 'gunlight', 0.018)
    blk(b, (-0.075, -0.74, REC_Z1 + 0.025), (0.075, -0.30, REC_Z1 + 0.05), 'gun', 0.014)
    for x in (-0.055, 0.055):
        for y in (-0.715, -0.325):
            blk(b, (x - 0.014, y - 0.014, REC_Z1 + 0.05), (x + 0.014, y + 0.014, REC_Z1 + 0.062), 'brass', 0.004)
    blk(b, (-0.035, -0.26, REC_Z1 + 0.025), (0.035, -0.16, REC_Z1 + 0.04), 'brassdark', 0.008)  # (a sight block)
    for s in (-1, 1):
        x = s * (REC_X + 0.008)
        blk(b, (x - 0.012, REC_Y0 + 0.02, 0.135), (x + 0.012, REC_Y1 - 0.02, 0.165), 'brass', 0.006)
    # +X side: a framed vent: dark recess, a frame, five louvres and a centre post
    vy0, vy1, vz0, vz1 = -0.80, -0.22, 0.185, 0.385
    blk(b, (REC_X - 0.004, vy0, vz0), (REC_X + 0.006, vy1, vz1), 'recess')
    for lo, hi in (((REC_X, vy0 - 0.03, vz0 - 0.03), (REC_X + 0.025, vy1 + 0.03, vz0)),
                   ((REC_X, vy0 - 0.03, vz1), (REC_X + 0.025, vy1 + 0.03, vz1 + 0.03)),
                   ((REC_X, vy0 - 0.03, vz0), (REC_X + 0.025, vy0, vz1)),
                   ((REC_X, vy1, vz0), (REC_X + 0.025, vy1 + 0.03, vz1)),
                   ((REC_X, (vy0 + vy1) / 2 - 0.015, vz0), (REC_X + 0.022, (vy0 + vy1) / 2 + 0.015, vz1))):
        blk(b, lo, hi, 'gunlight', 0.006)
    for i in range(5):
        z = vz0 + 0.02 + i * 0.04
        M = Matrix.Translation((REC_X + 0.012, 0, z)) @ Matrix.Rotation(math.radians(-35), 4, 'Y')
        prism(b, cham(-0.01, 0.01, -0.012, 0.012, 0), vy0, vy1, 'gundark', None, M)
    # -X side: the chronometer's boss plate (the dial and bezel are added in dial()), an armour plate in front of it,
    # a small vent behind it
    blk(b, (-REC_X - 0.018, DIAL_Y - PLATE_H, DIAL_Z - PLATE_H - 0.004), (-REC_X + 0.004, DIAL_Y + PLATE_H, DIAL_Z + PLATE_H), 'gunlight', 0.02)   # (its foot past the brass rail's)
    blk(b, (-REC_X - 0.02, -0.33, 0.17), (-REC_X + 0.004, -0.15, 0.37), 'plate', 0.02)
    blk(b, (-REC_X - 0.006, -0.86, 0.19), (-REC_X + 0.004, -0.68, 0.37), 'recess')
    for i in range(4):
        z = 0.215 + i * 0.043
        M = Matrix.Translation((-REC_X - 0.008, 0, z)) @ Matrix.Rotation(math.radians(35), 4, 'Y')
        prism(b, cham(-0.01, 0.01, -0.012, 0.012, 0), -0.86, -0.68, 'gundark', None, M)
    for lo, hi in (((-REC_X - 0.024, -0.89, 0.16), (-REC_X, -0.86, 0.40)), ((-REC_X - 0.024, -0.68, 0.16), (-REC_X, -0.65, 0.40))):
        blk(b, lo, hi, 'gunlight', 0.006)
    # ---- the front flange where the shroud leaves the receiver (layered octagons)
    prism(b, oct_poly(0.13), REC_Y1 - 0.01, -0.04, 'gunlight')
    prism(b, oct_poly(0.118), -0.04, -0.005, 'brass')
    # ---- the shroud: section A with vents on the sides and upper diagonals (a dark core behind), brass and glow bands
    # (glow bands are separate), section B with emitter slots all round but the bottom (the crystal behind)
    shroud_section(b, -0.005, SH_YA, VENTS_A, (0, 1, 3, 4))
    prism(b, oct_poly(SH_RI + 0.002), -0.005, SH_YA, 'core')
    ring(b, SH_YA, SH_YB, SH_RO - 0.004, SH_RI, 'gundark')
    for y0, y1 in BRASS_BANDS: ring(b, y0, y1, SH_RO + 0.014, SH_RI + 0.01, 'brass')
    shroud_section(b, SH_YB, SH_Y1, VENTS_B, (0, 1, 2, 3, 4), 'gundark')
    # brass rails along the top facet's edges, and a squared conduit under the shroud with clamps
    for k in (1, 2):
        x, z = octv(k, SH_RO + 0.004, 1.0)
        blk(b, (x - 0.013, -0.005, z - 0.013), (x + 0.013, SH_YA, z + 0.013), 'brassdark', 0.005)
        blk(b, (x - 0.013, SH_YB, z - 0.013), (x + 0.013, SH_Y1, z + 0.013), 'brassdark', 0.005)
    zc = AX - SH_RO * math.cos(math.radians(22.5)) - 0.024
    blk(b, (-0.022, 0.24, zc - 0.02), (0.022, 0.95, zc + 0.02), 'gunlight', 0.008)
    for y in (0.36, 0.83):
        blk(b, (-0.04, y - 0.025, zc - 0.03), (0.04, y + 0.025, zc + 0.03), 'gundark', 0.01)
    # ---- the muzzle: a back plate closing the shroud, a squared frame (four bars), brass corner caps
    blk(b, (-MZ_H - 0.004, MZ_Y0, AX - MZ_H - 0.004), (MZ_H + 0.004, MZ_Y0 + 0.025, AX + MZ_H + 0.004), 'gundark', 0.02)   # (proud of the frame)
    blk(b, (-MZ_IN, MZ_Y0 + 0.024, AX - MZ_IN), (MZ_IN, MZ_Y0 + 0.03, AX + MZ_IN), 'recess')
    for lo, hi in (((-MZ_H, MZ_Y0 + 0.02, AX - MZ_H), (MZ_H, MZ_Y1, AX - MZ_IN)),
                   ((-MZ_H, MZ_Y0 + 0.02, AX + MZ_IN), (MZ_H, MZ_Y1, AX + MZ_H)),
                   ((-MZ_H, MZ_Y0 + 0.02, AX - MZ_IN), (-MZ_IN, MZ_Y1, AX + MZ_IN)),
                   ((MZ_IN, MZ_Y0 + 0.02, AX - MZ_IN), (MZ_H, MZ_Y1, AX + MZ_IN))):
        blk(b, lo, hi, 'gun', 0.008)
    for sx in (-1, 1):
        for sz in (-1, 1):
            c = Vector((sx * (MZ_H - 0.012), MZ_Y1 - 0.005, AX + sz * (MZ_H - 0.012)))
            blk(b, c - Vector((0.024, 0.025, 0.024)), c + Vector((0.024, 0.025, 0.024)), 'brass', 0.008)
    return b


def dial(b):
    """The chronometer on the receiver's -X side, built in its own frame (local +Y out of the dial, +Z up) then turned
    there: the bezel (a brass ring standing round the recessed dial), the dial disc, four bezel screws."""
    M = dial_matrix(0.0)
    def build():
        prof = [(0.016, BEZ_R), (0.042, BEZ_R), (0.054, BEZ_R - 0.012), (0.054, DIAL_R + 0.008), (0.05, DIAL_R), (DIAL_D, DIAL_R)]   # (outside in: faces outward)
        revolve(b, prof, lambda y, a: (sum(REG['brass'][0::2]) / 2, sum(REG['brass'][1::2]) / 2), False, 0, 0, SEG)
        c = Vector((0, DIAL_D, 0))
        rim = [Vector((DIAL_R * math.cos(2 * math.pi * j / SEG), DIAL_D, DIAL_R * math.sin(2 * math.pi * j / SEG))) for j in range(SEG)]
        for j in range(SEG):
            F(b, [c, rim[j], rim[(j + 1) % SEG]], 'dial', Vector((0, 1, 0)), rim, (Vector((-1, 0, 0)), Vector((0, 0, 1))))
        for a in (45, 135, 225, 315):
            p = Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a)))) * (PLATE_H - 0.022)
            blk(b, (p.x - 0.014, 0.012, p.z - 0.014), (p.x + 0.014, 0.03, p.z + 0.014), 'brassdark', 0.005)
    # (seen from the dial's front, local -X is to the right: the dial texture is mapped so)
    moved(b, build, M)


def dial_matrix(lift):
    """Dial frame -> model: origin on the receiver's -X face at the dial centre (+lift out), local +Y -> world -X."""
    return Matrix.Translation((-REC_X - lift, DIAL_Y, DIAL_Z)) @ Matrix.Rotation(math.radians(90), 4, 'Z')


def hands(pivot, mat):
    """The hands, in dialPivot's frame (origin at the dial face's centre, +Y out of it, +Z up): flat chunky swords
    pointing up +Z, the minute hand longer and above the hour hand; a hub on the minute hand."""
    obs = []
    for name, length, w, y0, y1 in (('hourHand', 0.06, 0.026, 0.004, 0.011), ('minuteHand', 0.088, 0.02, 0.013, 0.02)):
        hb = mulib.Builder()
        outline = [(-w / 2, -0.022), (w / 2, -0.022), (w / 2, length * 0.72), (0, length), (-w / 2, length * 0.72)]
        loft(hb, [(x, y0, z) for x, z in outline], [(x, y1, z) for x, z in outline], 'hand')
        if name == 'minuteHand':
            prism(hb, [(0.017 * math.cos(2 * math.pi * k / 8), 0.017 * math.sin(2 * math.pi * k / 8)) for k in range(8)],
                  0, 0.006, 'brass', None, Matrix.Translation((0, y1, 0)))
        ob = mulib.mesh_object(name, hb.bm, mat, pivot)
        obs.append(ob)
    return obs


def crystal():
    """The emitter crystal (glow group "lens"): an octagonal core turned 22.5 deg inside section B, and the tip: an
    octagonal prism through the muzzle frame ending in a point."""
    b = mulib.Builder()
    prism(b, oct_poly(0.064, math.radians(22.5)), SH_YB, SH_Y1 + 0.02, 'crystal')
    t = mulib.Builder()
    pol = oct_poly(0.05, math.radians(22.5))
    loft(t, [(x, SH_Y1, z) for x, z in pol], [(x, MZ_Y1 - 0.01, z) for x, z in pol], 'crystal', caps=False)
    tipc = Vector((0, TIP_Y, AX))
    for i in range(8):
        p, q = pol[i], pol[(i + 1) % 8]
        tri = [Vector((p[0], MZ_Y1 - 0.01, p[1])), Vector((q[0], MZ_Y1 - 0.01, q[1])), tipc]
        F(t, tri, 'crystal', sum(tri, Vector()) / 3 - Vector((0, MZ_Y1 - 0.04, AX)))
    poly(t, [(x, SH_Y1, z) for x, z in pol], 'crystal', Vector((0, -1, 0)))
    return b, t


def glow_bands():
    b = mulib.Builder()
    for y0, y1 in GLOW_BANDS: ring(b, y0, y1, SH_RO + 0.007, SH_RO - 0.01, 'band')
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('TachyonGun', tex, nrm, glow, spec=0.5, shininess=0.55)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(GREEN * 0.4), 1)      # (reads in the editor; FFW drives it)
    model = mulib.root('model')
    b = body(); dial(b)
    bob = mulib.mesh_object('TachyonGun', b.bm, mat, model)
    lg = mulib.empty('lens', model, (0, 0, 0))
    c, t = crystal()
    cob = mulib.mesh_object('emitterCrystal', c.bm, mat, lg)
    tob = mulib.mesh_object('lensTip', t.bm, mat, lg)
    rg = mulib.empty('rings', model, (0, 0, 0))
    rob = mulib.mesh_object('ringBands', glow_bands().bm, mat, rg)
    piv = mulib.empty('dialPivot', model, (-REC_X - DIAL_D, DIAL_Y, DIAL_Z), (0, 0, math.radians(90)))
    hs = hands(piv, mat)
    mulib.empty('fireTransform', model, (0, FIRE_Y, AX))
    total = sum(tris(x) for x in (bob, cob, tob, rob, *hs))
    lo = Vector((1e9,) * 3); hi = -lo
    for ob in (bob, cob, tob, rob):
        for v in ob.data.vertices:
            lo = Vector(map(min, lo, v.co)); hi = Vector(map(max, hi, v.co))
    print(f'Tachyon gun: {total} triangles; x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}')
    pts = [Vector((x, y, z)) for x in (-0.14, 0.14) for y in (-0.78, 0.30) for z in (0.0,)]
    pts += [Vector((x, y, z)) for x in (-REC_X - 0.02, REC_X + 0.025) for y in (REC_Y0 - 0.06, REC_Y1) for z in (REC_Z0, REC_Z1 + 0.05)]
    pts += [Vector((x, y, z)) for x in (-MZ_H, MZ_H) for y in (0.0, MZ_Y1) for z in (AX - MZ_H, AX + MZ_H)]
    pts += [Vector((0, TIP_Y, AX))]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*GREEN, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        H = {h.name: h for h in hs}
        def pose(k, hour, minute):
            def f():
                bsdf.inputs['Emission Strength'].default_value = k
                H['hourHand'].rotation_euler = (0, math.radians(-hour), 0)       # (negative = clockwise seen from the front)
                H['minuteHand'].rotation_euler = (0, math.radians(-minute), 0)
            return f
        mid = (0, 0.12, AX)
        dc = Vector((-REC_X - DIAL_D, DIAL_Y, DIAL_Z))
        mulib.render_previews(o['preview'], [
            ('tachyon-gun-side.png', (-3.9, 0.12, 0.45), pose(3, 305, 60), mid),
            ('tachyon-gun-side-right.png', (3.9, 0.12, 0.55), pose(3, 305, 60), mid),
            ('tachyon-gun-front.png', (1.9, 2.8, 1.1), pose(3, 305, 60), mid),
            ('tachyon-gun-rear.png', (-1.9, -2.7, 1.2), pose(3, 305, 60), mid),
            ('tachyon-gun-dial.png', tuple(dc + Vector((-0.9, -0.25, 0.25))), pose(3, 305, 60), tuple(dc)),
        ])


main()
