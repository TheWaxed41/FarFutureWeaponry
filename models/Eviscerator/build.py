"""EX-13 Eviscerator (Bobleft Weaponry Co.): a fixed long-range magnetic shotgun, a "heavy coil shotgun". Each shot
throws 50 tungsten pellets through five coilgun driver stages and out of a wide flared rectangular mouth.

Its working parts, front to back:
- The muzzle: a chamfered block, then a flared rectangular horn (the bore is wide and flat), ribbed top and bottom,
  bolted cheek plates on its sides.
- Five driver coils along a rectangular barrel: each a chunky chamfered band (gunmetal end flanges, two copper winding
  packs, a recessed groove between them in which the glowing core shows: glow group "coils"), bolted flanges. Four tie
  rods run through the coils' corners from the breech collar to the muzzle block; in the gaps between coils, sparks
  jump between the rods and the barrel's chamfered corners ("sparkPoints").
- A copper bus spine along the top, on a terminal block on each coil, fed by a cross bar from the capacitor banks.
- The breech/power block: a chamfered breech with a front collar; on its top a shell magazine (a framed side window
  shows the copper shell bases), at its back a stepped rear plate with a hinged loader door and a striped strip.
  Either side a capacitor rack: five upright cans (banded caps, ceramic terminals, nuts) under a copper bus bar that
  ends in a riser at the cross bar. The racks' outer faces are big framed plates: BOBLEFT on +X, EX-13 on -X.
- A bolted base plate with a saddle under the breech and a strut under the barrel.

Run with tools/model.py Eviscerator. Writes model.mu, Eviscerator.png (+_NRM, _Emissive).

Axes (Blender): as the Tachyon Gun: it attaches by its base, at the origin (under roughly its centre of mass), and
stands out of the hull along +Z; it fires along +Y. The bore's axis is along Y at height BZ.
Transforms (children of the model root):
- "coils" (empty, identity) with "coilGlow" (the glowing cores in the five coils' grooves): the glow group.
- "sparkPoints" (empty, identity) with 32 "sparkPoint" children: pairs 4-5 cm apart (rod <-> barrel corner) at the
  middle of the four gaps between coils. ModuleFFWSparkGap reach 0.05 joins each pair only.
- "fireTransform": identity, on the bore axis just in front of the muzzle.
Texture (1024 x 1024): v 0-0.5 sixteen swatches (8 x 2, see SW); v 0.5-0.75 the BOBLEFT plate, v 0.75-1 the EX-13
plate. Each flat face maps onto a whole swatch (worn edges, a bevel in the normal map follow its outline); the emissive
map lights the 'glow' swatch only.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib

# ---------------------------------------------------------------- sizes (m)
BZ = 0.25                                        # the bore axis height
BR_Y0, BR_Y1, BR_X, BR_Z0, BR_Z1 = -1.22, -0.41, 0.12, 0.06, 0.40     # the breech block
COL_Y0, COL_Y1, COL_X, COL_H = -0.41, -0.35, 0.175, 0.15               # its front collar (half height about BZ)
RK_X1, RK_Z0, RK_Z1 = 0.215, 0.06, 0.34          # the capacitor racks: outer x, floor, top of their end walls
PL_X0, PL_X1, PL_Y0, PL_Y1, PL_Z0, PL_Z1 = 0.200, 0.214, -1.16, -0.47, 0.09, 0.30   # the stencil plate in each rack
CAN_X, CAN_R, CAN_Z1 = 0.161, 0.037, 0.35        # capacitor cans (x of the centres, radius, top)
CANS_Y = (-1.09, -0.95, -0.81, -0.67, -0.53)
BUS_Z0, BUS_Z1 = 0.405, 0.425                    # the racks' bus bars
CROSS_Y0, CROSS_Y1, CROSS_Z0, CROSS_Z1 = -0.47, -0.43, 0.418, 0.443   # the cross bar at the breech's front
SPINE_Z0, SPINE_Z1, SPINE_X = 0.415, 0.437, 0.022  # the bus spine over the coils
BAR_X, BAR_H, BAR_CH = 0.085, 0.06, 0.015        # the barrel (half width, half height about BZ, chamfer)
BAR_Y0, BAR_Y1 = -0.38, 0.94
ROD_X, ROD_DZ, ROD_R = 0.118, 0.094, 0.013       # tie rods (x, z offset from BZ, radius)
COIL_L = 0.15
COILS = (-0.30, -0.06, 0.18, 0.42, 0.66)         # each coil's back face
FL_X, FL_H, FL_CH, FL_L = 0.16, 0.142, 0.04, 0.025   # coil flanges (half width, half height, chamfer, length)
CU_X, CU_H, CU_CH = 0.146, 0.130, 0.034          # copper winding packs
GV_Y0, GV_Y1 = 0.055, 0.095                      # the groove in a coil (from its back face)
GL_X, GL_H, GL_CH = 0.131, 0.116, 0.030          # the glowing core in it
MZ_Y0, MZ_Y1, MZ_X, MZ_H = 0.90, 1.00, 0.135, 0.10   # the muzzle block
HN_Y1 = 1.24                                     # the horn's mouth
HN_OX, HN_OZ, HN_IX, HN_IZ = 0.215, 0.14, 0.19, 0.113   # its outside and inside at the mouth (half sizes)
FIRE_Y = HN_Y1 + 0.03
MAG_Y0, MAG_Y1, MAG_X, MAG_Z1 = -1.10, -0.62, 0.088, 0.468   # the shell magazine on the breech
SEG = 12
GLOW = (140, 200, 255)

SW = {'gun': 0, 'gunlight': 1, 'gundark': 2, 'copper': 3, 'copperdark': 4, 'recess': 5, 'glow': 6, 'insulator': 7,
      'bolt': 8, 'plate': 9, 'base': 10, 'can': 11, 'stripe': 12, 'bore': 13, 'steel': 14, 'shell': 15}

# ---------------------------------------------------------------- atlas regions and faces (as the Tachyon Gun's)

def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for k, i in SW.items()}
REG['stencilL'] = (0.004, 0.504, 0.996, 0.746)   # BOBLEFT (+X plate)
REG['stencilR'] = (0.004, 0.754, 0.996, 0.996)   # EX-13 (-X plate)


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
    pts = [Vector(p) for p in pts]
    n = newell(pts)
    if n.dot(outward) < 0: pts.reverse(); n = -n
    fu, fv = frame or frame_for(n)
    bp = [Vector(p) for p in (bounds or pts)]
    us = [p.dot(fu) for p in bp]; vs = [p.dot(fv) for p in bp]
    u0, u1, v0, v1 = min(us), max(us), min(vs), max(vs)
    r = REG[name]
    uvs = [(r[0] + (r[2] - r[0]) * (p.dot(fu) - u0) / max(u1 - u0, 1e-6), r[1] + (r[3] - r[1]) * (p.dot(fv) - v0) / max(v1 - v0, 1e-6)) for p in pts]
    return b.face([b.v(p) for p in pts], uvs, False)


def poly(b, pts, name, outward):
    pts = [Vector(p) for p in pts]
    if len(pts) <= 4: return F(b, pts, name, outward)
    c = sum(pts, Vector()) / len(pts)
    for i in range(len(pts)):
        F(b, [c, pts[i], pts[(i + 1) % len(pts)]], name, outward, pts)


def loft(b, r0, r1, name, caps=True, capname=None, special=()):
    """A closed solid between two rings of points (same order), faces outward from its centre. special:
    [(direction, region)]: faces whose normal is within ~25 deg of direction use that region."""
    r0 = [Vector(p) for p in r0]; r1 = [Vector(p) for p in r1]
    c = (sum(r0, Vector()) + sum(r1, Vector())) / (2 * len(r0))
    def pick(pts, default):
        n = newell(pts)
        if n.dot(sum(pts, Vector()) / len(pts) - c) < 0: n = -n
        for d, reg in special:
            if n.dot(Vector(d)) > 0.9: return reg
        return default
    n = len(r0)
    for i in range(n):
        q = [r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]]
        F(b, q, pick(q, name), sum(q, Vector()) / 4 - c)
    if caps:
        for ring in (r0, r1):
            poly(b, ring, pick(ring, capname or name), sum(ring, Vector()) / n - c)


def cham(x0, x1, z0, z1, c):
    c = min(c, 0.4 * min(x1 - x0, z1 - z0))
    if c <= 0: return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
    return [(x0 + c, z0), (x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c)]


def prism(b, pol, y0, y1, name, capname=None, M=None, special=()):
    M = M or Matrix.Identity(4)
    loft(b, [M @ Vector((x, y0, z)) for x, z in pol], [M @ Vector((x, y1, z)) for x, z in pol], name, True, capname, special)


def blk(b, lo, hi, name, ch=0.0, capname=None, special=()):
    """A box from lo to hi, its long edges along Y chamfered by ch."""
    prism(b, cham(lo[0], hi[0], lo[2], hi[2], ch), lo[1], hi[1], name, capname, None, special)


def rect(hx, hz, ch, z=BZ):
    """A chamfered rectangle about the bore axis."""
    return cham(-hx, hx, z - hz, z + hz, ch)


def axes_for(axis):
    a = Vector(axis).normalized()
    u = Vector((1, 0, 0)) if abs(a.x) < 0.9 else Vector((0, 1, 0))
    u = (u - a * u.dot(a)).normalized(); v = a.cross(u)
    return a, u, v


def nprism(b, c, axis, r, h0, h1, n, name, capname=None, rot=None):
    """An n-sided prism of circumradius r along the unit `axis` through c, from c + axis h0 to c + axis h1."""
    a, u, v = axes_for(axis)
    rot = math.pi / n if rot is None else rot
    ring = [u * (r * math.cos(rot + 2 * math.pi * k / n)) + v * (r * math.sin(rot + 2 * math.pi * k / n)) for k in range(n)]
    c = Vector(c)
    loft(b, [c + a * h0 + p for p in ring], [c + a * h1 + p for p in ring], name, True, capname)


def bolt(b, c, normal, r=0.013, h=0.011):
    """A hex bolt head standing on a surface at c (sunk 2 mm), facing `normal`."""
    nprism(b, c, normal, r, -0.002, h, 6, 'bolt')


def beam(b, p0, p1, side, hw, ht, name, ch=0.0):
    p0, p1 = Vector(p0), Vector(p1)
    a = (p1 - p0).normalized(); s = Vector(side); s = (s - a * s.dot(a)).normalized(); t = a.cross(s)
    pol = cham(-hw, hw, -ht, ht, ch)
    loft(b, [p0 + s * x + t * z for x, z in pol], [p1 + s * x + t * z for x, z in pol], name)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, 71); fine = mulib.value_noise(N, N, 160, 72)
    # base colour, rim factor (worn > 1, grimy < 1), gloss
    spec = {'gun': ((0.37, 0.38, 0.41), 1.35, 0.45), 'gunlight': ((0.48, 0.49, 0.52), 1.28, 0.45),
            'gundark': ((0.27, 0.28, 0.30), 1.5, 0.4), 'copper': ((0.74, 0.44, 0.26), 1.18, 0.8),
            'copperdark': ((0.52, 0.30, 0.17), 1.3, 0.65), 'recess': ((0.05, 0.052, 0.058), 1.0, 0.15),
            'glow': ((0.70, 0.86, 1.0), 1.0, 0.9), 'insulator': ((0.80, 0.78, 0.72), 0.86, 0.65),
            'bolt': ((0.53, 0.54, 0.57), 1.2, 0.6), 'plate': ((0.30, 0.31, 0.34), 1.4, 0.45),
            'base': ((0.30, 0.31, 0.33), 1.4, 0.4), 'can': ((0.34, 0.36, 0.40), 1.3, 0.55),
            'stripe': ((0.78, 0.80, 0.84), 0.9, 0.5), 'bore': ((0.30, 0.31, 0.33), 1.4, 0.35),
            'steel': ((0.62, 0.64, 0.67), 1.15, 0.7), 'shell': ((0.70, 0.50, 0.28), 1.2, 0.8)}
    for nm, (c, rim, g) in spec.items():
        i = SW[nm]; cc, rr = i % 8, i // 8
        x0, x1, y0, y1 = cc * N // 8, (cc + 1) * N // 8, rr * N // 4, (rr + 1) * N // 4
        r = REG[nm]
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = np.clip(((xx + 0.5) / N - r[0]) / (r[2] - r[0]), 0, 1); t = np.clip(((yy + 0.5) / N - r[1]) / (r[3] - r[1]), 0, 1)
        d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
        edge = np.clip(1 - d / 0.08, 0, 1) ** 1.5
        wear = edge * (0.6 + 0.8 * fine[y0:y1, x0:x1])
        col = np.array(c) * (0.9 + 0.14 * grain[y0:y1, x0:x1, None]) * (0.96 + 0.06 * t[..., None])
        if nm == 'stripe':                       # broad diagonal pale/charcoal stripes
            dark = ((s * 3 + t * 1.2) % 1.0) < 0.5
            col[dark] = np.array((0.08, 0.085, 0.09))
        col = col * (1 + (rim - 1) * np.clip(wear, 0, 1)[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g * (1 + 0.3 * edge)
        hg[y0:y1, x0:x1] = np.clip(d / 0.08, 0, 1) * 3 + grain[y0:y1, x0:x1] * 0.5
        if nm == 'glow':
            em[y0:y1, x0:x1] = np.array((0.9, 0.95, 1.0)) * (0.85 + 0.15 * (1 - edge))[..., None]
    # The two plates (full width, a quarter high each): charcoal-blue with a worn gunmetal border, the text in pale
    # grey, a bar under it.
    H, Q = N // 2, N // 4
    for v0, text, cx in ((H, 'BOBLEFT', 20.0), (H + Q, 'EX-13', 27.0)):
        st = np.zeros((Q, N, 3), np.float32)
        yy, xx = np.mgrid[0:Q, 0:N]
        s = (xx + 0.5) / N; t = (yy + 0.5) / Q
        d = np.minimum(np.minimum(s * 4, (1 - s) * 4), np.minimum(t, 1 - t))
        st[:] = np.array((0.23, 0.245, 0.28)) * (0.9 + 0.14 * grain[v0:v0 + Q, :, None])
        border = d < 0.08
        st[border] = (np.array(spec['gun'][0]) * (1.1 + 0.3 * fine[v0:v0 + Q, :, None]))[border]
        n = len(text); w = (n * 6 - 1) * cx
        mulib.stencil(st, text, (N - w) / 2, 150, cx, 21, (0.80, 0.82, 0.86))
        st[50:66, int((N - w) / 2):int((N + w) / 2)] = (0.55, 0.62, 0.70)
        alb[v0:v0 + Q] = st; gl[v0:v0 + Q] = 0.5
        hg[v0:v0 + Q] = np.clip(d / 0.08, 0, 1) * 3
    main = mulib.save_png('Eviscerator', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('Eviscerator_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('Eviscerator_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def mount(b):
    blk(b, (-0.17, -1.16, -0.01), (0.17, 0.50, 0.04), 'base', 0.025)
    prism(b, [(-0.135, 0.035), (0.135, 0.035), (0.115, BR_Z0 + 0.008), (-0.115, BR_Z0 + 0.008)], -1.18, -0.44, 'gundark')
    prism(b, [(-0.07, 0.035), (0.07, 0.035), (0.045, BZ - BAR_H + 0.006), (-0.045, BZ - BAR_H + 0.006)], -0.44, 0.46, 'gun')
    for y in (-0.36, 0.0, 0.36):                 # gussets either side of the strut
        for s in (-1, 1):
            prism(b, [(s * 0.06, 0.035), (s * 0.13, 0.035), (s * 0.06, 0.10)], y - 0.012, y + 0.012, 'gundark')
    for x in (-0.15, 0.15):
        for y in (-1.10, -0.72, -0.20, 0.18, 0.44):
            bolt(b, (x, y, 0.04), (0, 0, 1))


def breech(b):
    # the block, its front collar (bolted), the stepped rear plate, the loader door, a striped strip
    blk(b, (-BR_X, BR_Y0, BR_Z0), (BR_X, BR_Y1, BR_Z1), 'gun', 0.03, 'gundark')
    prism(b, rect(COL_X, COL_H, 0.045), COL_Y0, COL_Y1, 'gunlight', 'gundark')
    for sx in (-1, 1):
        for sz in (-1, 1):
            bolt(b, (sx * 0.142, COL_Y1, BZ + sz * 0.112), (0, 1, 0))
    blk(b, (-0.20, BR_Y0 - 0.035, 0.08), (0.20, BR_Y0 + 0.005, 0.37), 'gundark', 0.035, 'plate')
    blk(b, (-0.095, BR_Y0 - 0.075, 0.13), (0.095, BR_Y0 - 0.034, 0.31), 'gunlight', 0.022, 'gun')
    for z in (0.15, 0.29):                       # hinge knuckles on the door's -X edge
        nprism(b, (-0.105, BR_Y0 - 0.055, 0), (0, 0, 1), 0.017, z - 0.02, z + 0.02, 8, 'gun')
    blk(b, (-0.112, BR_Y0 - 0.05, 0.135), (-0.098, BR_Y0 - 0.034, 0.305), 'gundark')   # (the hinge leaf)
    beam(b, (-0.05, BR_Y0 - 0.085, 0.22), (0.075, BR_Y0 - 0.085, 0.22), (0, 0, 1), 0.012, 0.012, 'steel', 0.004)
    blk(b, (0.06, BR_Y0 - 0.1, 0.195), (0.098, BR_Y0 - 0.073, 0.245), 'gundark', 0.008)   # (the lever's grip block)
    for sx in (-1, 1):
        for z in (0.12, 0.33):
            bolt(b, (sx * 0.16, BR_Y0 - 0.035, z), (0, -1, 0))
    blk(b, (-0.15, BR_Y0 - 0.043, 0.325), (0.15, BR_Y0 - 0.034, 0.355), 'stripe')


def magazine(b):
    """The shell magazine on the breech: a top plate, frame rails and end posts round a side window each side, a dark
    core, and eight shells lying across it (their copper bases show in the windows)."""
    wz0, wz1 = BR_Z1 + 0.012, MAG_Z1 - 0.018
    blk(b, (-0.072, MAG_Y0 + 0.035, BR_Z1 - 0.005), (0.072, MAG_Y1 - 0.035, MAG_Z1 - 0.015), 'recess')
    blk(b, (-MAG_X, MAG_Y0, MAG_Z1 - 0.018), (MAG_X, MAG_Y1, MAG_Z1), 'gunlight', 0.012, 'gun')
    for s in (-1, 1):
        xa, xb = sorted((s * 0.07, s * MAG_X))
        blk(b, (xa, MAG_Y0 + 0.01, BR_Z1 - 0.005), (xb, MAG_Y1 - 0.01, wz0), 'gun')     # (ends inside the posts)
    for y0, y1 in ((MAG_Y0 - 0.004, MAG_Y0 + 0.04), (MAG_Y1 - 0.04, MAG_Y1 + 0.004)):     # (4 mm past the top plate's ends)
        blk(b, (-MAG_X - 0.003, y0, BR_Z1 - 0.005), (MAG_X + 0.003, y1, MAG_Z1 - 0.015), 'gun', 0.008)
    n = 8
    for i in range(n):
        y = MAG_Y0 + 0.07 + i * (MAG_Y1 - MAG_Y0 - 0.14) / (n - 1)
        nprism(b, (0, y, (wz0 + wz1) / 2 + 0.001), (1, 0, 0), 0.019, -0.081, 0.081, 8, 'shell', 'copper')
    for s in (-1, 1):
        bolt(b, (s * 0.05, MAG_Y0 + 0.06, MAG_Z1), (0, 0, 1), 0.011, 0.009)
        bolt(b, (s * 0.05, MAG_Y1 - 0.06, MAG_Z1), (0, 0, 1), 0.011, 0.009)


def racks(b):
    """The capacitor racks either side of the breech: floor, end walls, the framed outer plate (stencils), five cans
    with banded caps, ceramic terminals and nuts, a copper bus bar over them ending in a riser at the cross bar."""
    for s in (-1, 1):
        def xs(a, c): return tuple(sorted((s * a, s * c)))
        xa, xb = xs(BR_X - 0.005, RK_X1 - 0.005)
        blk(b, (xa, BR_Y0 + 0.012, RK_Z0), (xb, BR_Y1 - 0.008, RK_Z0 + 0.025), 'gundark')    # (inside the walls' outlines)
        xa, xb = xs(BR_X - 0.012, RK_X1)
        for y0, y1 in ((BR_Y0 + 0.006, BR_Y0 + 0.045), (BR_Y1 - 0.04, BR_Y1 - 0.004)):
            blk(b, (xa, y0, RK_Z0 - 0.004), (xb, y1, RK_Z1), 'gunlight', 0.012)
        # the outer plate (the stencil faces out), in a frame of four bars
        pa, pb = xs(PL_X0, PL_X1)
        blk(b, (pa, PL_Y0, PL_Z0), (pb, PL_Y1, PL_Z1), 'plate', 0.0, None, [((s, 0, 0), 'stencilL' if s > 0 else 'stencilR')])
        fa, fb = xs(PL_X0 - 0.004, PL_X1 + 0.012)
        for lo_y, hi_y, lo_z, hi_z in ((PL_Y0 - 0.03, PL_Y1 + 0.03, PL_Z0 - 0.028, PL_Z0), (PL_Y0 - 0.03, PL_Y1 + 0.03, PL_Z1, PL_Z1 + 0.028),
                                       (PL_Y0 - 0.03, PL_Y0, PL_Z0, PL_Z1), (PL_Y1, PL_Y1 + 0.03, PL_Z0, PL_Z1)):
            blk(b, (fa, lo_y, lo_z), (fb, hi_y, hi_z), 'gunlight', 0.006)
        for y in (PL_Y0 - 0.015, PL_Y1 + 0.015):
            for z in (PL_Z0 - 0.014, PL_Z1 + 0.014):
                bolt(b, (s * (PL_X1 + 0.012), y, z), (s, 0, 0), 0.01, 0.008)
        # the cans
        x = s * CAN_X
        for y in CANS_Y:
            nprism(b, (x, y, 0), (0, 0, 1), CAN_R, RK_Z0 + 0.025, CAN_Z1, SEG, 'can', 'gundark')
            nprism(b, (x, y, 0), (0, 0, 1), CAN_R + 0.005, CAN_Z1 - 0.03, CAN_Z1 + 0.012, SEG, 'gunlight', 'gundark')
            nprism(b, (x, y, 0), (0, 0, 1), 0.018, CAN_Z1 + 0.008, BUS_Z0 + 0.004, 8, 'insulator')
            nprism(b, (x, y, 0), (0, 0, 1), 0.02, BUS_Z1 - 0.002, BUS_Z1 + 0.012, 6, 'bolt')
        # the bus bar, its riser at the front (under the cross bar)
        beam(b, (x, CANS_Y[0] - 0.05, (BUS_Z0 + BUS_Z1) / 2), (x, CROSS_Y1 - 0.005, (BUS_Z0 + BUS_Z1) / 2), (1, 0, 0),
             0.022, (BUS_Z1 - BUS_Z0) / 2, 'copper', 0.004)
        blk(b, (x - 0.032, CROSS_Y0 - 0.008, BR_Z1 - 0.02), (x + 0.032, CROSS_Y1 + 0.008, CROSS_Z0 + 0.008), 'gundark', 0.01)
    # the cross bar to the spine
    blk(b, (-CAN_X - 0.026, CROSS_Y0, CROSS_Z0), (CAN_X + 0.026, CROSS_Y1, CROSS_Z1), 'copper', 0.005, 'copperdark')
    for s in (-1, 1):
        bolt(b, (s * CAN_X, (CROSS_Y0 + CROSS_Y1) / 2, CROSS_Z1), (0, 0, 1), 0.012, 0.01)


def coil(b, y0):
    """One driver coil from y0 to y0 + COIL_L: two flanges, two copper packs (inset 4 mm from the flanges' faces, the
    groove between them), bolts on the flanges' outer faces, a terminal block on top under the spine."""
    y1 = y0 + COIL_L
    for a, c in ((y0, y0 + FL_L), (y1 - FL_L, y1)):
        prism(b, rect(FL_X, FL_H, FL_CH), a, c, 'gun', 'gunlight')
    prism(b, rect(CU_X, CU_H, CU_CH), y0 + FL_L - 0.004, y0 + GV_Y0, 'copper', 'copperdark')
    prism(b, rect(CU_X, CU_H, CU_CH), y0 + GV_Y1, y1 - FL_L + 0.004, 'copper', 'copperdark')
    for yy, d in ((y0, -1), (y1, 1)):
        for sx in (-1, 1):
            for sz in (-1, 1):
                bolt(b, (sx * 0.07, yy, BZ + sz * 0.118), (0, d, 0), 0.011, 0.009)
    blk(b, (-0.042, y0 + 0.018, BZ + FL_H - 0.01), (0.042, y0 + GV_Y0 - 0.004, SPINE_Z0 + 0.004), 'gundark', 0.008)


def coils(b):
    """The barrel, the tie rods, the five coils, the spine."""
    prism(b, rect(BAR_X, BAR_H, BAR_CH), BAR_Y0, BAR_Y1, 'gundark')
    for sx in (-1, 1):
        for sz in (-1, 1):
            nprism(b, (sx * ROD_X, 0, BZ + sz * ROD_DZ), (0, 1, 0), ROD_R, COL_Y1 - 0.01, MZ_Y0 + 0.01, 8, 'steel')
    for y0 in COILS: coil(b, y0)
    blk(b, (-SPINE_X, CROSS_Y0 + 0.005, SPINE_Z0), (SPINE_X, COILS[-1] + 0.07, SPINE_Z1), 'copper', 0.004, 'copperdark')
    for y0 in COILS:
        bolt(b, (0, y0 + 0.038, SPINE_Z1), (0, 0, 1), 0.012, 0.009)


def muzzle(b):
    """The muzzle block (its front face dark: the bore's end), the flared horn round a wide rectangular mouth, ribs on
    the horn, bolted cheek plates."""
    prism(b, rect(MZ_X, MZ_H, 0.03), MZ_Y0, MZ_Y1, 'gun', None, None, [((0, 1, 0), 'bore'), ((0, -1, 0), 'gunlight')])
    oa = rect(MZ_X - 0.006, MZ_H - 0.006, 0.028); ob = rect(HN_OX, HN_OZ, 0.035)
    ia = rect(0.072, 0.042, 0.012); ib = rect(HN_IX, HN_IZ, 0.02)
    A = lambda pol, y: [Vector((x, y, z)) for x, z in pol]
    o0, o1, i0, i1 = A(oa, MZ_Y1 - 0.004), A(ob, HN_Y1), A(ia, MZ_Y1 - 0.004), A(ib, HN_Y1)
    axis = lambda p: Vector((0, p.y, BZ))
    n = len(oa)
    for i in range(n):
        j = (i + 1) % n
        q = [o0[i], o0[j], o1[j], o1[i]]; c = sum(q, Vector()) / 4
        F(b, q, 'gun', c - axis(c))                                   # outside, facing out
        q = [i0[i], i0[j], i1[j], i1[i]]; c = sum(q, Vector()) / 4
        F(b, q, 'bore', axis(c) - c)                                  # inside, facing the axis
        q = [o1[i], o1[j], i1[j], i1[i]]
        F(b, q, 'gunlight', Vector((0, 1, 0)))                        # the mouth's rim
    # ribs on the horn's top and bottom
    for sz in (-1, 1):
        for sx in (-1, 1):
            x = sx * 0.09
            za = BZ + sz * (MZ_H - 0.006); zb = BZ + sz * (HN_OZ - 0.004)
            beam(b, (x, MZ_Y0 + 0.03, za + sz * 0.012), (x, MZ_Y1 - 0.004, za + sz * 0.012), (1, 0, 0), 0.011, 0.016, 'gunlight', 0.004)
            beam(b, (x, MZ_Y1 - 0.02, za + sz * 0.012), (x, HN_Y1 - 0.012, zb + sz * 0.012), (1, 0, 0), 0.0095, 0.016, 'gunlight', 0.004)
    # cheek plates with two bolts
    for s in (-1, 1):
        xa, xb = sorted((s * (MZ_X - 0.004), s * (MZ_X + 0.014)))
        blk(b, (xa, MZ_Y0 + 0.015, BZ - 0.085), (xb, MZ_Y1 - 0.02, BZ + 0.085), 'gunlight', 0.01)
        for z in (BZ - 0.055, BZ + 0.055):
            bolt(b, (s * (MZ_X + 0.014), (MZ_Y0 + MZ_Y1) / 2 - 0.002, z), (s, 0, 0), 0.012, 0.009)


def glow_cores():
    b = mulib.Builder()
    for y0 in COILS:
        prism(b, rect(GL_X, GL_H, GL_CH), y0 + GV_Y0 - 0.004, y0 + GV_Y1 + 0.004, 'glow')
    return b


def spark_points():
    """Pairs across the gaps between coils: each tie rod's surface facing the barrel <-> the barrel's chamfer face."""
    pts = []
    for k in range(len(COILS) - 1):
        y = COILS[k] + COIL_L + (COILS[k + 1] - COILS[k] - COIL_L) / 2
        for sx in (-1, 1):
            for sz in (-1, 1):
                a = Vector((sx * (BAR_X - BAR_CH / 2), y, BZ + sz * (BAR_H - BAR_CH / 2)))
                r = Vector((sx * ROD_X, y, BZ + sz * ROD_DZ))
                d = (a - r).normalized()
                pts += [r + d * ROD_R, a]
    return pts


def mesh(name, b, mat, parent):
    ng = [f for f in b.bm.faces if len(f.verts) > 4]
    if ng: bmesh.ops.triangulate(b.bm, faces=ng)
    return mulib.mesh_object(name, b.bm, mat, parent)


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('Eviscerator', tex, nrm, glow, spec=0.45, shininess=0.5)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (0.4 * GLOW[0] / 255, 0.4 * GLOW[1] / 255, 0.4 * GLOW[2] / 255, 1)
    model = mulib.root('model')
    b = mulib.Builder(); mount(b); breech(b); magazine(b); racks(b); coils(b); muzzle(b)
    bob = mesh('Eviscerator', b, mat, model)
    cg = mulib.empty('coils', model, (0, 0, 0))
    gob = mesh('coilGlow', glow_cores(), mat, cg)
    sp = mulib.empty('sparkPoints', model, (0, 0, 0))
    pts = spark_points()
    for p in pts: mulib.empty('sparkPoint', sp, p)
    mulib.empty('fireTransform', model, (0, FIRE_Y, BZ))
    near = [sum(1 for q in pts if q is not p and (p - q).length <= 0.05) for p in pts]
    gaps = sorted({round((pts[i] - pts[i + 1]).length, 4) for i in range(0, len(pts), 2)})
    print(f'Spark points: {len(pts)}, neighbours within 0.05: {sorted(set(near))}, pair gaps {gaps}')
    lo = Vector((1e9,) * 3); hi = -lo
    for ob in (bob, gob):
        for v in ob.data.vertices:
            lo = Vector(map(min, lo, v.co)); hi = Vector(map(max, hi, v.co))
    print(f'Eviscerator: {tris(bob) + tris(gob)} triangles; x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}')
    hp = [Vector((x, y, z)) for x in (-0.17, 0.17) for y in (-1.16, 0.50) for z in (-0.01,)]
    hp += [Vector((x, y, z)) for x in (-RK_X1 - 0.012, RK_X1 + 0.012) for y in (BR_Y0 - 0.1, BR_Y1) for z in (RK_Z0, BR_Z1)]
    hp += [Vector((x, y, z)) for x in (-MAG_X, MAG_X) for y in (MAG_Y0, MAG_Y1) for z in (MAG_Z1,)]
    hp += [Vector((x, y, z)) for x in (-FL_X, FL_X) for y in (COILS[0],) for z in (BZ - FL_H, CROSS_Z1)]
    hp += [Vector((x, y, z)) for x in (-HN_OX, HN_OX) for y in (HN_Y1,) for z in (BZ - HN_OZ - 0.03, BZ + HN_OZ + 0.03)]
    hp += [Vector((x, y, z)) for x in (-FL_X, FL_X) for y in (COILS[-1] + COIL_L,) for z in (BZ - FL_H, SPINE_Z1)]
    mulib.hull_collider(model, hp)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (GLOW[0] / 255, GLOW[1] / 255, GLOW[2] / 255, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def on():
            bsdf.inputs['Emission Strength'].default_value = 3
        mid = (0, 0.0, BZ)
        mulib.render_previews(o['preview'], [
            ('eviscerator-side-left.png', (-5.6, 0.0, 0.7), on, mid),
            ('eviscerator-side-right.png', (5.6, 0.0, 0.8), on, mid),
            ('eviscerator-front.png', (2.6, 3.6, 1.6), on, mid),
            ('eviscerator-rear.png', (-2.6, -3.7, 1.7), on, mid),
            ('eviscerator-top.png', (0.6, 0.0, 5.6), on, mid),
            ('eviscerator-muzzle.png', (0.55, 2.3, 0.55), on, (0, 1.05, BZ)),
            ('eviscerator-coils.png', (1.1, 0.75, 0.75), on, (0, 0.2, BZ + 0.05)),
            ('eviscerator-breech.png', (-1.1, -1.9, 0.9), on, (0, -0.85, 0.3)),
        ])


main()
