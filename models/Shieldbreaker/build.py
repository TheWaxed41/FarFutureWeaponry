"""CE-96 Shieldbreaker (Bobleft Weaponry Co.): a fixed forward energy gun firing blue laser bolts that knock out force
fields. Built after a pulsed-laser / particle-accelerator stage: at the back a power pack (a stepped rear cap with a
copper power socket and a cable down to a junction box, and a bank of three capacitor cans strapped round a core),
then a heat-sink bank (wrap-around radiator fins between two flanges), then the front receiver block carrying the big
BOBLEFT side plates and a CE-96 top plate. A lean octagonal barrel leaves it through a collar, carrying five focusing
stages (blue emitter rings between dark flanges, shrinking towards the muzzle) clamped to a busbar conduit underneath,
and ends in an octagonal muzzle ring round a recessed blue lens.

Run with tools/model.py Shieldbreaker. Writes model.mu, Shieldbreaker.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its base plate's underside at the origin (roughly under its centre of mass) and stands
out of the hull along +Z; it fires along +Y. The barrel's axis is along Y at height AX.
Transforms (children of the model root):
- "emitters" (empty, identity) with "emitterRings" (the five rings and the muzzle lens): glow group, blue; the
  material's default _EmissiveColor is 0.4 x BLUE.
- "heatsinks" (empty, identity) with "heatsinkFins" (the radiator fins): their own material "ShieldbreakerHeat"
  (same textures) whose default _EmissiveColor is black, for a module to drive orange-red as the gun heats.
- "fireTransform": identity, on the axis just in front of the muzzle.
Texture (1024 x 1024): v 0-0.5 sixteen swatches (8 x 2); v 0.5-0.75 the BOBLEFT side plates; u 0-0.5, v 0.75-1 the
CE-96 top plate. Each flat face maps onto a whole swatch, whose painted rim (worn edges, a bevel in the normal map)
follows the face's edges.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib

# Sizes (m).
AX = 0.17                                            # the barrel's axis height
BODY = (-0.10, 0.10, 0.035, 0.265, 0.045)            # the receiver's section (x0, x1, z0, z1, chamfer)
CAP_Y0, CAP_Y1 = -0.60, -0.395                       # the capacitor bank
FL_A, FL_B = (-0.41, -0.385), (-0.115, -0.09)        # the flanges either side of the heat-sink bank
FIN_Y = [-0.3601 + 0.0314 * i for i in range(8)]      # fin centres (evenly spaced between the flanges)
FIN_T, FIN_D = 0.013, 0.028                          # fin thickness, how far it stands out
REC_Y0, REC_Y1 = -0.095, 0.30                        # the front receiver block
PLATE = (-0.07, 0.28, 0.088, 0.212)                  # the BOBLEFT side plates (y0, y1, z0, z1)
TOP = (-0.045, 0.245, 0.05)                          # the CE-96 top plate (y0, y1, half width)
CORE_R = 0.04
ROD_H = 0.007                                        # half the tie rods' section
VENT_Y, VENT_N = (0.0, 0.25), 7                      # the chamfer vents' extent and slat count
STAGES = [(0.43 + 0.135 * i, 0.086 - 0.005 * i) for i in range(5)]   # (centre y, flange circumradius)
ST_FL, ST_WIN = 0.022, 0.042                         # stage flange length, window length
MZ_Y0, MZ_Y1, MZ_RO, MZ_RI = 1.045, 1.135, 0.066, 0.036
FIRE_Y = MZ_Y1 + 0.03
SW = {'gun': 0, 'gunlight': 1, 'gundark': 2, 'plate': 3, 'copper': 4, 'copperdark': 5, 'recess': 6, 'emit': 7,
      'fin': 8, 'bolt': 9, 'can': 10, 'cable': 11}
BLUE = np.array([80, 160, 255]) / 255

# ---------------------------------------------------------------- atlas regions and faces

def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for k, i in SW.items()}
REG['label'] = (0.01, 0.51, 0.99, 0.74)
REG['label2'] = (0.01, 0.76, 0.49, 0.99)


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
    """A face through pts (flipped to face `outward`), mapped onto the whole of region `name`."""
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
    pts = [Vector(p) for p in pts]
    if len(pts) <= 4: return F(b, pts, name, outward, frame=frame)
    c = sum(pts, Vector()) / len(pts)
    for i in range(len(pts)):
        F(b, [c, pts[i], pts[(i + 1) % len(pts)]], name, outward, pts, frame)


def loft(b, r0, r1, name, caps=True, capname=None, special=()):
    """A closed solid between two rings of points; special: [(direction, region, frame)] for faces facing that way."""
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
    c = min(c, (x1 - x0) * 0.45, (z1 - z0) * 0.45)
    if c <= 0: return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
    return [(x0 + c, z0), (x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c)]


def prism(b, pol, y0, y1, name, capname=None, M=None, special=()):
    M = M or Matrix.Identity(4)
    loft(b, [M @ Vector((x, y0, z)) for x, z in pol], [M @ Vector((x, y1, z)) for x, z in pol], name, True, capname, special)


def blk(b, lo, hi, name, ch=0.0, capname=None, special=()):
    """A box from lo to hi, its long edges along Y chamfered by ch."""
    prism(b, cham(lo[0], hi[0], lo[2], hi[2], ch), lo[1], hi[1], name, capname, None, special)


def ngon(n, r, cx=0.0, cz=AX, rot=None):
    """A regular n-gon (circumradius r) round (cx, cz); by default a flat at the top and bottom."""
    rot = math.pi / n if rot is None else rot
    return [(cx + r * math.cos(2 * math.pi * k / n - rot), cz + r * math.sin(2 * math.pi * k / n - rot)) for k in range(n)]


def offset(pol, d):
    """A convex CCW polygon [(x, z)] pushed out by d (mitred corners)."""
    P = [Vector(p) for p in pol]; n = len(P)
    nr = []
    for i in range(n):
        e = P[(i + 1) % n] - P[i]
        nr.append(Vector((e.y, -e.x)).normalized())
    out = []
    for i in range(n):
        a, c = nr[i - 1], nr[i]
        out.append(P[i] + (a + c) * (d / (1 + a.dot(c))))
    return [(p.x, p.y) for p in out]


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, 21); fine = mulib.value_noise(N, N, 160, 22)

    def paint(px, reg, c, rim, g, glow=None):
        x0, x1, y0, y1 = px
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = np.clip(((xx + 0.5) / N - reg[0]) / (reg[2] - reg[0]), 0, 1); t = np.clip(((yy + 0.5) / N - reg[1]) / (reg[3] - reg[1]), 0, 1)
        sx = (reg[2] - reg[0]) / 0.11; sy = (reg[3] - reg[1]) / 0.21           # (keep rims about one width on wide regions)
        d = np.minimum(np.minimum(s, 1 - s) * sx, np.minimum(t, 1 - t) * sy)
        edge = np.clip(1 - d / 0.08, 0, 1) ** 1.5
        wear = edge * (0.6 + 0.8 * fine[y0:y1, x0:x1])
        col = np.array(c) * (0.9 + 0.14 * grain[y0:y1, x0:x1, None]) * (0.96 + 0.06 * t[..., None])
        col = col * (1 + (rim - 1) * np.clip(wear, 0, 1)[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g * (1 + 0.3 * edge)
        hg[y0:y1, x0:x1] = np.clip(d / 0.08, 0, 1) * 3 + grain[y0:y1, x0:x1] * 0.5
        if glow is not None:
            em[y0:y1, x0:x1] = np.array(glow) * (0.8 + 0.2 * (1 - edge))[..., None]

    spec = {'gun': ((0.37, 0.38, 0.40), 1.35, 0.45), 'gunlight': ((0.47, 0.48, 0.50), 1.25, 0.45),
            'gundark': ((0.27, 0.28, 0.30), 1.45, 0.4), 'plate': ((0.31, 0.32, 0.34), 1.4, 0.5),
            'copper': ((0.68, 0.41, 0.25), 1.2, 0.8), 'copperdark': ((0.5, 0.3, 0.19), 1.3, 0.6),
            'recess': ((0.06, 0.065, 0.07), 1.0, 0.15), 'emit': ((0.38, 0.62, 1.0), 1.0, 0.9),
            'fin': ((0.33, 0.33, 0.34), 1.5, 0.5), 'bolt': ((0.52, 0.53, 0.55), 1.2, 0.6),
            'can': ((0.41, 0.42, 0.44), 1.3, 0.55), 'cable': ((0.13, 0.13, 0.14), 1.2, 0.3)}
    glows = {'emit': (0.85, 0.95, 1.0), 'fin': (1.0, 1.0, 1.0)}
    for name, (c, rim, g) in spec.items():
        i = SW[name]; cc, rr = i % 8, i // 8
        paint((cc * N // 8, (cc + 1) * N // 8, rr * N // 4, (rr + 1) * N // 4), REG[name], c, rim, g, glows.get(name))
    # The label plates: charcoal with the stencil in pale grey. Letter cells are square on the plate itself.
    ink = np.array((0.84, 0.85, 0.82))
    for reg, px, text, (lu, lv) in ((REG['label'], (0, N, N // 2, 3 * N // 4), 'BOBLEFT', label_size()),
                                    (REG['label2'], (0, N // 2, 3 * N // 4, N), 'CE-96', top_size())):
        paint(px, reg, (0.29, 0.30, 0.32), 1.45, 0.5)
        ppm_u = (reg[2] - reg[0]) * N / lu; ppm_v = (reg[3] - reg[1]) * N / lv     # pixels per metre on the plate
        cell = 0.78 * lu / (len(text) * 6 - 1)                                      # (the text fills 78% of the length)
        cell = min(cell, 0.5 * lv / 7)
        width = (len(text) * 6 - 1) * cell
        x0 = reg[0] * N + (lu - width) / 2 * ppm_u
        mulib.stencil(alb, text, x0, (reg[1] + reg[3]) / 2 * N, cell * ppm_u, cell * ppm_v, ink)
    main = mulib.save_png('Shieldbreaker', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('Shieldbreaker_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('Shieldbreaker_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow


def label_size():
    """The BOBLEFT plate's outer face: (length along y, height along z) after its chamfer."""
    return PLATE[1] - PLATE[0], PLATE[3] - PLATE[2] - 2 * 0.008


def top_size():
    return TOP[1] - TOP[0], 2 * TOP[2] - 2 * 0.008

# ---------------------------------------------------------------- geometry

def body_pol():
    return cham(*BODY)


def body():
    b = mulib.Builder()
    # ---- the base plate, a saddle under the receiver, a strut under the barrel's conduit, bolts
    blk(b, (-0.12, -0.72, -0.0), (0.12, 0.44, 0.03), 'plate', 0.025)
    blk(b, (-0.08, -0.62, 0.026), (0.08, 0.31, 0.045), 'gundark', 0.01)
    blk(b, (-0.035, 0.30, 0.026), (0.035, 0.42, 0.062), 'gundark', 0.012)
    for x in (-0.098, 0.098):
        for y in (-0.69, -0.47, 0.0, 0.40):
            blk(b, (x - 0.014, y - 0.014, 0.027), (x + 0.014, y + 0.014, 0.046), 'bolt', 0.005)
    # ---- the power pack: a stepped rear cap, a copper power socket, a cable to a junction box on the plate
    blk(b, (-0.092, CAP_Y0 - 0.045, 0.045), (0.092, CAP_Y0 + 0.004, 0.255), 'gunlight', 0.035)
    blk(b, (-0.07, CAP_Y0 - 0.06, 0.075), (0.07, CAP_Y0 - 0.04, 0.225), 'gun', 0.025)
    blk(b, (-0.042, CAP_Y0 - 0.085, 0.12), (0.042, CAP_Y0 - 0.055, 0.2), 'copper', 0.012)
    blk(b, (-0.05, -0.725, 0.026), (0.05, -0.665, 0.085), 'gundark', 0.012)
    mulib.tube(b, mulib.bezier(Vector((0, CAP_Y0 - 0.075, 0.16)), Vector((0, -0.73, 0.16)), Vector((0, -0.695, 0.13)),
                               Vector((0, -0.695, 0.075)), 8), 0.017, centre('cable'), 12)
    # ---- the capacitor bank: a core and three strapped cans (two low at the sides, one on top)
    blk(b, (-0.075, CAP_Y0 - 0.002, 0.04), (0.075, CAP_Y1 + 0.004, 0.25), 'gundark', 0.03)
    for cx, cz in ((-0.072, 0.115), (0.072, 0.115), (0.0, 0.212)):
        prism(b, ngon(12, 0.048, cx, cz), CAP_Y0 + 0.002, CAP_Y1 - 0.002, 'can')
        for y in (CAP_Y0 + 0.04, CAP_Y1 - 0.065):
            prism(b, ngon(12, 0.055, cx, cz), y, y + 0.025, 'copper')
    # ---- the heat-sink bank: a dark core between two flanges (the fins are separate)
    hb = cham(BODY[0] + 0.005, BODY[1] - 0.005, BODY[2] + 0.005, BODY[3] - 0.005, BODY[4])
    prism(b, hb, FL_A[0] + 0.004, FL_B[1] - 0.004, 'gundark')
    fl = cham(-0.132, 0.132, 0.028, 0.298, 0.065)
    for y0, y1 in (FL_A, FL_B):
        prism(b, fl, y0, y1, 'gunlight')
    for x in (-0.117, 0.117):                     # (bolts on the flanges' outer faces, clear of the cans / the block)
        for z in (0.11, 0.215):
            blk(b, (x - 0.011, FL_B[1] - 0.003, z - 0.011), (x + 0.011, FL_B[1] + 0.01, z + 0.011), 'bolt', 0.004)
        blk(b, (x - 0.011, FL_A[0] - 0.01, 0.204), (x + 0.011, FL_A[0] + 0.003, 0.226), 'bolt', 0.004)
    # ---- the front receiver block, its side plates (BOBLEFT) and top plate (CE-96)
    prism(b, body_pol(), REC_Y0, REC_Y1, 'gun')
    for s in (-1, 1):
        lo, hi = sorted((s * (BODY[1] - 0.004), s * (BODY[1] + 0.008)))
        blk(b, (lo, PLATE[0], PLATE[2]), (hi, PLATE[1], PLATE[3]), 'gunlight', 0.008, special=[((s, 0, 0), 'label', None)])
    blk(b, (-TOP[2], TOP[0], BODY[3] - 0.004), (TOP[2], TOP[1], BODY[3] + 0.009), 'gunlight', 0.008,
        special=[((0, 0, 1), 'label2', (Vector((0, 1, 0)), Vector((-1, 0, 0))))])
    for s in (-1, 1):
        prism(b, cham(-0.022, 0.022, -0.008, 0.003, 0), VENT_Y[0], VENT_Y[1], 'recess', None, chamfer_frame(s))
    # bolts on the top flat behind the CE-96 plate, and a vent grille block on the upper chamfers? (kept plain)
    for x in (-0.03, 0.03):
        blk(b, (x - 0.013, -0.08, BODY[3] - 0.003), (x + 0.013, -0.054, BODY[3] + 0.012), 'bolt', 0.005)
    # ---- the barrel: a collar, a copper ring, the core tube, the stages' flanges, the muzzle ring and its crown
    prism(b, ngon(8, 0.108), REC_Y1 - 0.01, REC_Y1 + 0.035, 'gunlight')
    prism(b, ngon(8, 0.085), REC_Y1 + 0.03, REC_Y1 + 0.05, 'copper')
    prism(b, ngon(8, CORE_R), REC_Y1 + 0.04, MZ_Y0 + 0.012, 'gun')
    for yc, r in STAGES:
        ya = yc - ST_WIN / 2 - ST_FL; yb = yc + ST_WIN / 2
        prism(b, ngon(8, r), ya, ya + ST_FL, 'gundark')
        prism(b, ngon(8, r), yb, yb + ST_FL, 'gundark')
        # bolts on the rear flange's back face, at the diagonals
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            d = (r * math.cos(math.pi / 8) + CORE_R * math.cos(math.pi / 8)) / 2     # (midway between core and rim)
            p = Vector((d * math.cos(a), 0, AX + d * math.sin(a)))
            blk(b, (p.x - 0.008, ya - 0.008, p.z - 0.008), (p.x + 0.008, ya + 0.004, p.z + 0.008), 'bolt', 0.003)
    # the muzzle ring: eight slabs round the lens hole, closed at the back by the lens
    o, i_ = ngon(8, MZ_RO), ngon(8, MZ_RI)
    for k in range(8):
        q = [o[k], o[(k + 1) % 8], i_[(k + 1) % 8], i_[k]]
        prism(b, q, MZ_Y0, MZ_Y1, 'gundark')
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        cx, cz = 0.058 * math.cos(a), AX + 0.058 * math.sin(a)
        prism(b, ngon(4, 0.022, cx, cz, rot=-a), MZ_Y1 - 0.06, MZ_Y1 + 0.012, 'copperdark')
    # ---- two tie rods along the top diagonals, resting on the stages' flanges (they taper with them)
    for a in (math.pi / 4, 3 * math.pi / 4):
        er = Vector((math.cos(a), 0, math.sin(a))); et = Vector((-math.sin(a), 0, math.cos(a)))
        def sq(y):
            c = Vector((0, y, AX)) + er * (stage_r(y) * math.cos(math.pi / 8) + ROD_H - 0.002)
            return [c + er * sr * ROD_H + et * st * ROD_H for sr, st in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        loft(b, sq(REC_Y1 + 0.02), sq(MZ_Y1 - 0.04), 'gunlight')
    # ---- coolant pipes from the heat-sink bank's front flange along the front block's lower chamfers, bending down
    # into the base plate, held by clamps
    x0, x1, z0, z1, c = BODY
    for s in (-1, 1):
        n = Vector((s, 0, -1)).normalized()
        p = Vector((s * (x1 - c / 2), 0, z0 + c / 2)) + n * 0.013
        pts = [Vector((p.x, y, p.z)) for y in (FL_B[0] + 0.01, 0.0, 0.1, 0.2)]
        pts += mulib.bezier(Vector((p.x, 0.25, p.z)), Vector((p.x, 0.31, p.z)), Vector((p.x, 0.34, p.z)),
                            Vector((p.x, 0.36, 0.012)), 6)
        mulib.tube(b, pts, 0.012, centre('can'), 12)
        for y in (0.03, 0.21):
            M = Matrix.Translation(p) @ Matrix.Rotation(-s * math.pi / 4, 4, 'Y')
            prism(b, cham(-0.022, 0.022, -0.02, 0.019, 0.006), y - 0.014, y + 0.014, 'gundark', None, M)
    # ---- bolts on the rear cap's back face
    for x in (-0.055, 0.055):
        for z in (0.085, 0.215):
            blk(b, (x - 0.012, CAP_Y0 - 0.052, z - 0.012), (x + 0.012, CAP_Y0 - 0.04, z + 0.012), 'bolt', 0.004)
    # ---- the busbar conduit under the barrel, clamped to each stage's rear flange
    cz0, cz1 = 0.05, 0.08
    blk(b, (-0.016, REC_Y1 - 0.02, cz0), (0.016, STAGES[-1][0] + 0.02, cz1), 'can', 0.007)
    for yc, r in STAGES:
        ya = yc - ST_WIN / 2 - ST_FL
        top = AX - r * math.cos(math.pi / 8) + 0.008
        blk(b, (-0.02, ya + 0.003, cz0 - 0.008), (0.02, ya + ST_FL - 0.003, top), 'copperdark', 0.005)
    return b


def stage_r(y):
    return STAGES[0][1] - 0.005 * (y - STAGES[0][0]) / 0.135


def chamfer_frame(s):
    """The front block's upper chamfer on side s: a matrix from (x across it, y along, z out of it) to the model."""
    x0, x1, z0, z1, c = BODY
    mid = Vector(((x1 - c / 2) * s, 0, z1 - c / 2))
    return Matrix.Translation(mid) @ Matrix.Rotation(s * math.pi / 4, 4, 'Y')


def centre(name):
    r = REG[name]
    return ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)


def emitters():
    """The glow group: a window ring in each stage (its ends pushed into the flanges) and the muzzle lens."""
    b = mulib.Builder()
    for yc, r in STAGES:
        prism(b, ngon(8, r - 0.013), yc - ST_WIN / 2 - 0.004, yc + ST_WIN / 2 + 0.004, 'emit')
    prism(b, ngon(8, MZ_RI + 0.003), MZ_Y0 + 0.004, MZ_Y1 - 0.028, 'emit')
    return b


def fins():
    """Wrap-around radiator fins over the sides, upper chamfers and top of the heat-sink bank's core."""
    b = mulib.Builder()
    pol = body_pol()
    inner = offset(pol, -0.009); outer = offset(pol, FIN_D)
    for y in FIN_Y:
        for k in (2, 3, 4, 5, 6):
            q = [inner[k], inner[(k + 1) % 8], outer[(k + 1) % 8], outer[k]]
            prism(b, q, y - FIN_T / 2, y + FIN_T / 2, 'fin')
    # louvred vents on the front block's upper chamfers: slats over a dark recess (the recess is in body())
    for s in (-1, 1):
        M = chamfer_frame(s)
        for i in range(VENT_N):
            y = VENT_Y[0] + 0.016 + i * (VENT_Y[1] - VENT_Y[0] - 0.032) / (VENT_N - 1)
            q = [(-0.019, 0.0), (0.019, 0.0), (0.019, 0.012), (-0.019, 0.012)]
            prism(b, q, y - 0.006, y + 0.006, 'fin', None, M)
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('Shieldbreaker', tex, nrm, glow, spec=0.5, shininess=0.55)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(BLUE * 0.4), 1)      # (reads in the editor; FFW drives it)
    heat = mulib.ksp_material('ShieldbreakerHeat', tex, nrm, glow, spec=0.5, shininess=0.55)   # (_EmissiveColor black)
    model = mulib.root('model')
    bob = mulib.mesh_object('Shieldbreaker', body().bm, mat, model)
    eg = mulib.empty('emitters', model, (0, 0, 0))
    eob = mulib.mesh_object('emitterRings', emitters().bm, mat, eg)
    hg = mulib.empty('heatsinks', model, (0, 0, 0))
    fob = mulib.mesh_object('heatsinkFins', fins().bm, heat, hg)
    mulib.empty('fireTransform', model, (0, FIRE_Y, AX))
    obs = (bob, eob, fob)
    total = sum(tris(x) for x in obs)
    lo = Vector((1e9,) * 3); hi = -lo
    for ob in obs:
        for v in ob.data.vertices:
            lo = Vector(map(min, lo, v.co)); hi = Vector(map(max, hi, v.co))
    print(f'Shieldbreaker: {total} triangles ({", ".join(f"{x.name} {tris(x)}" for x in obs)}); '
          f'x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}')
    pts = [Vector((x, y, z)) for x in (-0.12, 0.12) for y in (-0.72, 0.44) for z in (0.0,)]
    pts += [Vector((x, y, z)) for x in (-0.132, 0.132) for y in (-0.685, REC_Y1 + 0.035) for z in (0.028, 0.298)]
    pts += [Vector((x, y, z)) for x in (-MZ_RO, MZ_RO) for y in (REC_Y1, MZ_Y1 + 0.012) for z in (0.05, AX + MZ_RO)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        def glow_nodes(m, colour):
            bsdf = m.node_tree.nodes['Principled BSDF']
            te = m.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
            mix = m.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
            mix.inputs[2].default_value = (*colour, 1)
            m.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
            m.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
            return bsdf
        bb = glow_nodes(mat, BLUE); hb = glow_nodes(heat, (1.0, 0.32, 0.08))
        def pose(k, h):
            def f():
                bb.inputs['Emission Strength'].default_value = k
                hb.inputs['Emission Strength'].default_value = h
            return f
        mid = (0, 0.25, AX)
        mulib.render_previews(o['preview'], [
            ('shieldbreaker-side.png', (-4.3, 0.22, 0.45), pose(1.6, 0), mid),
            ('shieldbreaker-side-right.png', (4.3, 0.22, 0.55), pose(1.6, 0), mid),
            ('shieldbreaker-front.png', (1.8, 2.7, 1.0), pose(1.6, 0), mid),
            ('shieldbreaker-rear.png', (-1.8, -2.6, 1.1), pose(1.6, 0), mid),
            ('shieldbreaker-top.png', (0.4, 0.2, 4.6), pose(1.6, 0), (0, 0.2, AX)),
            ('shieldbreaker-stages.png', (-0.75, 1.25, 0.55), pose(1.6, 0), (0, 0.7, AX)),
            ('shieldbreaker-hot.png', (1.4, -1.3, 0.9), pose(0.4, 1.4), (0, -0.25, 0.15)),
            ('shieldbreaker-idle.png', (-1.6, 2.2, 0.9), pose(0.5, 0), mid),
        ])


main()
