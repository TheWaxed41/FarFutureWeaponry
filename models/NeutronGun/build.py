"""Neutron Gun, the "linac gun": a fixed forward gun firing a thin electric-blue beam (the description jokes it was
meant for radiotherapy), built like a medical linear accelerator. A long square waveguide of ten accelerating
cavities (clinical-white blocks between blue-grey flanges, each with a small glowing blue window on top and on its
right side), fed by a klystron box on the right of the rear block through a squared waveguide elbow over the top;
two chunky cooling pipes run down the left side in clamps; a squared beam port at the front with a recessed blue window
in a frame; an angular electron-gun housing at the back with a big radiation trefoil label, and the Bobrigh stencil
on the klystron. A sturdy mount: a chamfered base plate, a spine under the cavity stack, two pedestals with gussets.

Run with tools/model.py NeutronGun. Writes model.mu, NeutronGun.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its base, at the origin (under roughly its centre of mass), and stands out of the hull
along +Z; it fires along +Y. The beam axis is along Y at height AX.
Transforms (children of the model root, identity rotation):
- "lenses" (empty) with "beamWindow" (the beam port's window) and "cavityWindows" (the cavities' windows): the glow
  group (electric blue).
- "fireTransform": on the axis just in front of the beam port.
Texture (1024 x 1024): v 0-0.5 sixteen swatches (8 columns x 2 rows, see SW); u 0-0.5, v 0.5-1 the radiation label;
u 0.5-1, v 0.5-0.75 the BOBRIGH stencil panel. Each flat face maps onto a whole swatch, whose painted rim (grime on the
white, worn edges on the trim, a bevel in the normal map) follows the face's edges; the emissive map lights the window
swatch only.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib

# Sizes (m).
AX = 0.30                                        # the beam axis height
CAV_Y0, NCELL, CELL = -0.55, 10, 0.17            # the cavity stack: from CAV_Y0, NCELL cells of CELL
CAV_Y1 = CAV_Y0 + NCELL * CELL                   # (1.15)
CAV_H, FL_H, FL_T = 0.10, 0.125, 0.03            # half sizes of a cell and of a flange; the flange's thickness
GUN_Y0, GUN_Y1, GUN_X, GUN_Z0, GUN_Z1 = -0.98, CAV_Y0, 0.15, 0.12, 0.46     # the electron-gun housing
KLY_X0, KLY_X1, KLY_Y0, KLY_Y1, KLY_Z0, KLY_Z1 = 0.16, 0.33, -0.92, -0.40, 0.09, 0.33   # the klystron box
WG_Y, WG_Z = -0.465, 0.53                        # the waveguide's run over the top (y of its centre, z of its top run)
PORT_Y0, PORT_Y1, PORT_H = CAV_Y1, 1.33, 0.13    # the beam port block
FR_Y1, FR_H, FR_IN = 1.40, 0.10, 0.058           # its front frame (half sizes)
FIRE_Y = FR_Y1 + 0.05
PIPE_R, PIPE_X, PIPE_Z = 0.022, -0.165, (0.25, 0.35)
SW = {'white': 0, 'grey': 1, 'trim': 2, 'dark': 3, 'pipe': 4, 'window': 5, 'bolt': 6, 'kly': 7, 'plate': 8,
      'yellow': 9, 'clamp': 10}
BLUE = np.array([60, 150, 255]) / 255

# ---------------------------------------------------------------- atlas regions and faces

def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for k, i in SW.items()}
REG['label'] = (0.01, 0.51, 0.49, 0.99)
REG['stencil'] = (0.505, 0.505, 0.995, 0.745)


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
    grain = mulib.value_noise(N, N, 48, 22); fine = mulib.value_noise(N, N, 160, 23)
    # Swatches: base colour, rim factor along the face edges (grime < 1, wear > 1), gloss.
    WHITE = (0.84, 0.86, 0.86)
    spec = {'white': (WHITE, 0.8, 0.55), 'grey': ((0.66, 0.68, 0.7), 0.82, 0.5), 'trim': ((0.34, 0.41, 0.5), 1.35, 0.5),
            'dark': ((0.07, 0.075, 0.085), 1.0, 0.2), 'pipe': ((0.6, 0.62, 0.65), 1.0, 0.75),
            'window': ((0.3, 0.6, 1.0), 1.0, 0.95), 'bolt': ((0.3, 0.32, 0.36), 1.3, 0.6),
            'kly': ((0.75, 0.77, 0.78), 0.82, 0.5), 'plate': ((0.42, 0.44, 0.47), 1.3, 0.45),
            'yellow': ((0.9, 0.72, 0.1), 0.85, 0.5), 'clamp': ((0.26, 0.31, 0.38), 1.4, 0.5)}
    for name, (c, rim, g) in spec.items():
        i = SW[name]; cc, rr = i % 8, i // 8
        x0, x1, y0, y1 = cc * N // 8, (cc + 1) * N // 8, rr * N // 4, (rr + 1) * N // 4
        r = REG[name]
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = np.clip(((xx + 0.5) / N - r[0]) / (r[2] - r[0]), 0, 1); t = np.clip(((yy + 0.5) / N - r[1]) / (r[3] - r[1]), 0, 1)
        d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
        edge = np.clip(1 - d / 0.08, 0, 1) ** 1.5
        wear = edge * (0.6 + 0.8 * fine[y0:y1, x0:x1])
        col = np.array(c) * (0.92 + 0.1 * grain[y0:y1, x0:x1, None]) * (0.95 + 0.07 * t[..., None])
        col = col * (1 + (rim - 1) * np.clip(wear, 0, 1)[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g
        hg[y0:y1, x0:x1] = np.clip(d / 0.08, 0, 1) * 3 + grain[y0:y1, x0:x1] * 0.4
        if name == 'window':
            em[y0:y1, x0:x1] = np.array((0.85, 0.93, 1.0)) * (0.8 + 0.2 * (1 - edge))[..., None]
    # The radiation label (u 0-0.5, v 0.5-1): a black-bordered yellow square, a big black trefoil.
    H = N // 2
    yy, xx = np.mgrid[0:H, 0:H]
    r0 = REG['label']
    fx = ((xx + 0.5) / N - (r0[0] + r0[2]) / 2) / ((r0[2] - r0[0]) / 2)
    fz = ((yy + 0.5) / N + 0.5 - (r0[1] + r0[3]) / 2) / ((r0[3] - r0[1]) / 2)
    rad = np.sqrt(fx * fx + fz * fz); ang = np.degrees(np.arctan2(fz, fx))
    lab = np.zeros((H, H, 3), np.float32); lab[:] = np.array((0.95, 0.78, 0.08)) * (0.94 + 0.08 * grain[H:, :H, None])
    BLACK = (0.04, 0.04, 0.045)
    sq = np.maximum(np.abs(fx), np.abs(fz))
    lab[(sq > 0.86) & (sq < 0.95)] = BLACK
    lab[sq >= 0.95] = (0.34, 0.41, 0.5)
    blade = np.zeros_like(rad, bool)
    for c in (30, 150, 270):
        da = (ang - c + 180) % 360 - 180
        blade |= (np.abs(da) < 30) & (rad > 0.2) & (rad < 0.68)
    lab[blade | (rad < 0.13)] = BLACK
    alb[H:, :H] = lab; gl[H:, :H] = 0.45; hg[H:, :H] = np.where(sq > 0.95, 0, 1.5)
    # The stencil panel (u 0.5-1, v 0.5-0.75): the white, BOBRIGH in blue-grey, a blue-grey bar under it.
    st = np.zeros((N // 4, N // 2, 3), np.float32)
    st[:] = np.array(WHITE) * (0.93 + 0.08 * grain[H:H + N // 4, H:, None])
    mulib.stencil(st, 'BOBRIGH', 52, 150, 10, 15, (0.2, 0.26, 0.36))
    st[40:66, 52:462] = (0.3, 0.38, 0.5)
    alb[H:H + N // 4, H:] = st; gl[H:H + N // 4, H:] = 0.5
    # (the rest of the top half: plain white, unused)
    alb[H + N // 4:, H:] = WHITE
    main = mulib.save_png('NeutronGun', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('NeutronGun_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('NeutronGun_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def rounded(pts, r, n=5):
    """A polyline with each inner corner rounded (radius about r)."""
    pts = [Vector(p) for p in pts]
    outp = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, c, d = pts[i - 1], pts[i], pts[i + 1]
        p0 = c + (a - c).normalized() * r; p1 = c + (d - c).normalized() * r
        outp += [p0 * (1 - t) ** 2 + c * 2 * t * (1 - t) + p1 * t * t for t in (k / n for k in range(n + 1))]
    outp.append(pts[-1])
    return outp


def body():
    b = mulib.Builder()
    # ---- the mount: base plate (wider at the back under the klystron), pedestals, a spine, bolts
    blk(b, (-0.18, -0.92, -0.01), (0.18, 0.80, 0.05), 'grey', 0.03)
    blk(b, (0.1, -0.95, -0.008), (0.35, -0.36, 0.045), 'grey', 0.025)
    prism(b, [(-0.16, 0.05), (0.16, 0.05), (0.13, GUN_Z0 + 0.005), (-0.13, GUN_Z0 + 0.005)], -0.94, -0.6, 'trim')
    blk(b, (-0.06, -0.62, 0.05), (0.06, 0.82, AX - FL_H + 0.002), 'plate', 0.015)     # (under the pedestal's top)
    prism(b, [(-0.16, 0.05), (0.16, 0.05), (0.11, AX - FL_H + 0.004), (-0.11, AX - FL_H + 0.004)], 0.28, 0.62, 'trim')
    for y in (0.28, 0.62):                                 # gussets fore and aft of the front pedestal
        s = 1 if y > 0.5 else -1
        prism(b, [(-0.035, 0.05), (0.035, 0.05), (0.035, 0.16), (-0.035, 0.16)], y if s > 0 else y - 0.1, y + 0.1 if s > 0 else y, 'grey')
    for x in (-0.15, 0.15):
        for y in (-0.86, -0.5, 0.0, 0.45, 0.74):
            if x > 0 and y < -0.3: continue
            blk(b, (x - 0.018, y - 0.018, 0.047), (x + 0.018, y + 0.018, 0.066), 'bolt', 0.006)
    for x, y in ((0.32, -0.92), (0.32, -0.39), (0.13, -0.92), (0.13, -0.39)):
        blk(b, (x - 0.016, y - 0.016, 0.045), (x + 0.016, y + 0.016, 0.06), 'bolt', 0.005)
    # ---- the electron-gun housing: the block, a stepped rear cap, the cathode box, a top plate, labels, a trim collar
    blk(b, (-GUN_X, GUN_Y0, GUN_Z0), (GUN_X, GUN_Y1, GUN_Z1), 'white', 0.045)
    blk(b, (-0.12, GUN_Y0 - 0.04, 0.16), (0.12, GUN_Y0, 0.42), 'trim', 0.03)
    blk(b, (-0.075, GUN_Y0 - 0.09, 0.22), (0.075, GUN_Y0 - 0.04, 0.37), 'grey', 0.02)
    blk(b, (-0.04, GUN_Y0 - 0.105, 0.25), (0.04, GUN_Y0 - 0.09, 0.34), 'dark', 0.008)
    blk(b, (-0.115, -0.94, GUN_Z1 - 0.005), (0.115, -0.6, GUN_Z1 + 0.025), 'grey', 0.015)
    blk(b, (-0.095, -0.87, GUN_Z1 + 0.025), (0.095, -0.68, GUN_Z1 + 0.031), 'yellow', 0, None, [((0, 0, 1), 'label', None)])
    blk(b, (-GUN_X - 0.007, -0.95, 0.18), (-GUN_X + 0.002, -0.73, 0.40), 'yellow', 0, None, [((-1, 0, 0), 'label', None)])
    blk(b, (-GUN_X - 0.012, GUN_Y1 - 0.05, GUN_Z0 + 0.01), (GUN_X + 0.012, GUN_Y1 - 0.01, GUN_Z1 - 0.01), 'trim', 0.05)
    # ---- the cavity stack: white cells between blue-grey flanges (bolted), dark window frames on top and +X
    for i in range(NCELL):
        y0 = CAV_Y0 + i * CELL
        blk(b, (-CAV_H, y0, AX - CAV_H), (CAV_H, y0 + CELL, AX + CAV_H), 'white', 0.022)
        if i == 0: continue
        yc = y0 + CELL / 2
        blk(b, (-0.046, yc - 0.046, AX + CAV_H - 0.004), (0.046, yc + 0.046, AX + CAV_H + 0.008), 'dark', 0.008)
        blk(b, (CAV_H - 0.004, yc - 0.046, AX - 0.046), (CAV_H + 0.008, yc + 0.046, AX + 0.046), 'dark', 0.008)
    for i in range(NCELL + 1):
        y = CAV_Y0 + i * CELL
        blk(b, (-FL_H, y - FL_T / 2, AX - FL_H), (FL_H, y + FL_T / 2, AX + FL_H), 'trim', 0.03)
        for sx in (-1, 1):
            for sz in (-1, 1):
                c = Vector((sx * 0.095, y + FL_T / 2 + 0.006, AX + sz * 0.095))   # (corners inside the flange's chamfer)
                blk(b, c - Vector((0.013, 0.007, 0.013)), c + Vector((0.013, 0.007, 0.013)), 'bolt', 0.004)
    # ---- the klystron: a box on feet beside the housing, ribs on top, the stencil panel on its outer side, a connector
    blk(b, (KLY_X0, KLY_Y0, KLY_Z0), (KLY_X1, KLY_Y1, KLY_Z1), 'kly', 0.03)
    for y0, y1 in ((-0.88, -0.8), (-0.52, -0.44)):
        blk(b, (KLY_X0 + 0.02, y0, 0.045), (KLY_X1 - 0.02, y1, KLY_Z0 + 0.005), 'trim', 0.01)
    for x in (0.2, 0.29):
        blk(b, (x - 0.012, -0.88, KLY_Z1 - 0.005), (x + 0.012, -0.56, KLY_Z1 + 0.03), 'grey', 0.006)
    blk(b, (KLY_X1 - 0.004, -0.885, 0.125), (KLY_X1 + 0.006, -0.455, 0.305), 'kly', 0, None, [((1, 0, 0), 'stencil', None)])
    blk(b, (0.2, KLY_Y0 - 0.04, 0.15), (0.29, KLY_Y0, 0.26), 'trim', 0.015)
    blk(b, (0.215, KLY_Y0 - 0.05, 0.17), (0.275, KLY_Y0 - 0.04, 0.24), 'dark', 0.006)
    # ---- the waveguide: up from the klystron, over the top, down into the first cell; flanged corners and ends
    wx, ww, wt = 0.245, 0.05, 0.03                   # (its x on the klystron; half its width (y) and thickness)
    blk(b, (wx - wt, WG_Y - ww, KLY_Z1), (wx + wt, WG_Y + ww, WG_Z), 'grey', 0.01)
    blk(b, (0.0, WG_Y - ww, WG_Z - 2 * wt), (wx, WG_Y + ww, WG_Z), 'grey', 0.01)
    blk(b, (-wt, WG_Y - ww, AX + CAV_H), (wt, WG_Y + ww, WG_Z - wt), 'grey', 0.01)
    for x, z in ((wx, WG_Z - wt), (0.0, WG_Z - wt)):
        blk(b, (x - wt - 0.012, WG_Y - ww - 0.012, z - wt - 0.012), (x + wt + 0.012, WG_Y + ww + 0.012, z + wt + 0.012), 'trim', 0.02)
    blk(b, (wx - wt - 0.015, WG_Y - ww - 0.012, KLY_Z1 - 0.005), (wx + wt + 0.015, WG_Y + ww + 0.012, KLY_Z1 + 0.02), 'trim', 0.01)
    blk(b, (-wt - 0.015, WG_Y - ww - 0.015, AX + CAV_H - 0.005), (wt + 0.015, WG_Y + ww + 0.015, AX + CAV_H + 0.02), 'trim', 0.01)
    # ---- cooling pipes down the -X side, bent into the housing and the beam port; clamps on alternate flanges
    for z in PIPE_Z:
        path = rounded([(-0.12, -0.66, z), (PIPE_X, -0.66, z), (PIPE_X, 1.24, z), (-0.11, 1.24, z)], 0.04)
        mulib.tube(b, path, PIPE_R, ((REG['pipe'][0] + REG['pipe'][2]) / 2, (REG['pipe'][1] + REG['pipe'][3]) / 2), 8)
    for i in range(1, NCELL, 2):
        y = CAV_Y0 + i * CELL
        blk(b, (PIPE_X - 0.035, y - 0.02, PIPE_Z[0] - 0.04), (-FL_H + 0.005, y + 0.02, PIPE_Z[1] + 0.04), 'clamp', 0.012)
    # ---- the beam port: a block, a trim band, a squared frame round the recessed window, corner bolts
    blk(b, (-PORT_H, PORT_Y0, AX - PORT_H), (PORT_H, PORT_Y1, AX + PORT_H), 'white', 0.03)
    blk(b, (-PORT_H - 0.008, 1.275, AX - PORT_H - 0.008), (PORT_H + 0.008, 1.305, AX + PORT_H + 0.008), 'trim', 0.035)
    blk(b, (-FR_IN, PORT_Y1 - 0.005, AX - FR_IN), (FR_IN, PORT_Y1 + 0.004, AX + FR_IN), 'dark')
    for lo, hi in (((-FR_H, PORT_Y1 - 0.005, AX - FR_H), (FR_H, FR_Y1, AX - FR_IN)),
                   ((-FR_H, PORT_Y1 - 0.005, AX + FR_IN), (FR_H, FR_Y1, AX + FR_H)),
                   ((-FR_H, PORT_Y1 - 0.005, AX - FR_IN), (-FR_IN, FR_Y1, AX + FR_IN)),
                   ((FR_IN, PORT_Y1 - 0.005, AX - FR_IN), (FR_H, FR_Y1, AX + FR_IN))):
        blk(b, lo, hi, 'trim', 0.008)
    for sx in (-1, 1):
        for sz in (-1, 1):
            c = Vector((sx * (FR_H - 0.02), FR_Y1 + 0.006, AX + sz * (FR_H - 0.02)))
            blk(b, c - Vector((0.014, 0.008, 0.014)), c + Vector((0.014, 0.008, 0.014)), 'bolt', 0.004)
    return b


def windows():
    """The glow group: the beam port's window, and the cavities' windows (top and +X side)."""
    w = mulib.Builder()
    blk(w, (-0.05, PORT_Y1, AX - 0.05), (0.05, PORT_Y1 + 0.03, AX + 0.05), 'window', 0.012)
    c = mulib.Builder()
    for i in range(1, NCELL):
        yc = CAV_Y0 + (i + 0.5) * CELL
        blk(c, (-0.031, yc - 0.031, AX + CAV_H), (0.031, yc + 0.031, AX + CAV_H + 0.014), 'window', 0.006)
        blk(c, (CAV_H, yc - 0.031, AX - 0.031), (CAV_H + 0.014, yc + 0.031, AX + 0.031), 'window', 0.006)
    return w, c


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('NeutronGun', tex, nrm, glow, spec=0.45, shininess=0.5)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(BLUE * 0.4), 1)      # (reads in the editor; FFW drives it)
    model = mulib.root('model')
    bob = mulib.mesh_object('NeutronGun', body().bm, mat, model)
    lg = mulib.empty('lenses', model, (0, 0, 0))
    w, c = windows()
    wob = mulib.mesh_object('beamWindow', w.bm, mat, lg)
    cob = mulib.mesh_object('cavityWindows', c.bm, mat, lg)
    mulib.empty('fireTransform', model, (0, FIRE_Y, AX))
    total = sum(tris(x) for x in (bob, wob, cob))
    lo = Vector((1e9,) * 3); hi = -lo
    for ob in (bob, wob, cob):
        for v in ob.data.vertices:
            lo = Vector(map(min, lo, v.co)); hi = Vector(map(max, hi, v.co))
    print(f'Neutron gun: {total} triangles; x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}')
    pts = [Vector((x, y, 0)) for x in (-0.18, 0.18) for y in (-0.92, 0.80)]
    pts += [Vector((x, y, z)) for x in (-GUN_X, KLY_X1) for y in (GUN_Y0 - 0.1, -0.4) for z in (0.0, GUN_Z1 + 0.03)]
    pts += [Vector((x, y, z)) for x in (PIPE_X - PIPE_R, PORT_H) for y in (-0.4, FR_Y1) for z in (AX - PORT_H, AX + PORT_H)]
    pts += [Vector((x, WG_Y, WG_Z)) for x in (0, wx_max())]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*BLUE, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def glow_on(): bsdf.inputs['Emission Strength'].default_value = 4.0
        mid = (0, 0.2, AX)
        mulib.render_previews(o['preview'], [
            ('neutron-gun-side.png', (-4.4, 0.2, 0.55), glow_on, mid),
            ('neutron-gun-side-right.png', (4.4, 0.2, 0.6), glow_on, mid),
            ('neutron-gun-front.png', (2.1, 3.3, 1.2), glow_on, mid),
            ('neutron-gun-rear.png', (-2.1, -3.1, 1.3), glow_on, mid),
        ])


def wx_max():
    return 0.275


main()
