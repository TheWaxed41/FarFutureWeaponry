"""Satellite Interceptor: a two-stage direct-ascent anti-satellite missile (9 m long, 1.25 m across), stock-ish.

1. The booster (first stage): a white 1.25 m solid motor with two black roll-pattern bands (a quartered band near the
   base and a two-row checker band near the top), a raised grey raceway down its top (+Z), "FFW-ASAT" stencilled on
   both sides, four grey fins in an X at the base, a dark nozzle bell below y = 0 with a black throat, and a dark grey
   interstage collar on top (y 6.0-6.35, tapering from 0.625 to the fairing's 0.6, closed on top).
2. The fairing: a short cylinder (r 0.6, y 6.35-7.3) and a tangent ogive to a rounded tip at y 9.0, white with a
   black band, split in two along the X = 0 plane. Each half is a closed solid (outer skin, dark grey inner wall, the
   split faces and the bottom edge), with a dark grey flange along both split edges.
3. The kill vehicle inside the fairing (y 6.4-7.38): an octagonal body in gold MLI foil, a front seeker (dark window
   inside a sunshade ring), two white propellant-tank bulges (on the 45 and 225 degree facets), a dark rear plate,
   four divert thrusters at the waist (+X, -X, +Z, -Z) and two thruster pods (on the 135 and 315 degree facets),
   each with an attitude jet pointing forward from its top and one pointing back from its bottom.

Transforms (all children of the root "model"):
  boosterTransform  at (0, 2.9, 0): every booster mesh, its convex hull collider (the body and nozzle; the fins are
                    left out of it) and "boostExhaust" (at the nozzle exit, rotation (90 deg, 0, 0) as on the rods and
                    the cruise missile: BDArmory's convention, its Unity up points back out of the nozzle). BDArmory
                    unparents it when the boost ends.
  fairingHalf (x2)  each at its half's centroid (area-weighted over its faces: (+-0.289, 7.475, 0)), holding that half's mesh and
                    its own convex hull collider. The +X half is first in the hierarchy.
  killVehicle       at the KV's centre (0, 6.89, 0), identity rotation: the KV meshes, eight "kvPort" empties and its
                    convex hull collider.
  kvPort (x8)       at each nozzle exit. Rotation: each port's Blender local +Z axis points out of the nozzle (the
                    exhaust direction). io_object_mu turns Blender Z into Unity Y, so in KSP the port's
                    transform.up (local +Y) is the exhaust direction, as on boostExhaust. The rotation_euler values
                    (XYZ): exhaust +X (0, 90, 0) deg; -X (0, -90, 0); +Z (0, 0, 0); -Z (180, 0, 0);
                    +Y (-90, 0, 0); -Y (90, 0, 0). The build checks each one (matrix_world times local Z) and prints it.

Axes (Blender): +Y forward (the nose, Unity forward), +Z up. The booster's tail is y = 0; its nozzle reaches below.
Texture (2048 x 2048, SatelliteInterceptor.png + _NRM): v 0-0.5 the booster body (u along y -0.05..6.05, v round it
from the top), v 0.5-0.73 the fairing (u along y 6.3..9.05, v round it: the +X half 0-0.5, the -X half 0.5-1),
v 0.75-1 swatches in eight columns (see SW); the gold column has the crinkled foil (and its normal map).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Vector, Matrix

import mulib
from mulib import P, revolve, cap, fin, box

NAME = 'SatelliteInterceptor'
R = 0.625
Y_BODY_TOP, Y_COLLAR_TOP = 6.0, 6.35
RF = 0.6                                     # fairing radius
Y_CYL_TOP, Y_TIP = 7.3, 9.0
T_FAIR = 0.04                                # fairing wall (at the cylinder)
NOZ_Y, NOZ_R = -0.55, 0.45                   # nozzle exit
SEG = 48
FIN_TH = [math.radians(45 + 90 * k) for k in range(4)]
RACEWAY_TH = math.pi / 2                     # (+Z, between two fins)
Y_TEX0, L_TEX = -0.05, 6.1
F_TEX0, F_LTEX = 6.3, 2.75
BOOSTER_C = Vector((0, (NOZ_Y + Y_COLLAR_TOP) / 2, 0))
# Kill vehicle.
KV_Y0, KV_PLATE, KV_TOP = 6.4, 6.48, 7.15
KV_RC = 0.3                                  # the octagon's corner radius
KV_AP = KV_RC * math.cos(math.pi / 8)        # its facets' distance from the axis
KV_WAIST = 6.85
SEEK_R, SEEK_TOP = 0.17, 7.38
SW = {'black': 0, 'nozzle': 1, 'fin': 2, 'collar': 3, 'metal': 4, 'gold': 5, 'glass': 6, 'white': 7}
WHITE = np.array([0.86, 0.86, 0.84]); BLACK = np.array([0.05, 0.05, 0.06]); GOLD = np.array([0.8, 0.6, 0.2])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))
def sw_any(name, y0=NOZ_Y, y1=Y_TIP): return lambda y, a: sw(name, a / (2 * math.pi), (y - y0) / (y1 - y0))
def fair_uv(y, t): return ((y - F_TEX0) / F_LTEX, 0.51 + 0.21 * t)


# ---------------------------------------------------------------- the fairing's profile

def ogive_profile():
    """[(y, r)] of the fairing's outer skin from its base to the rounded tip (a tangent ogive blunted by a sphere)."""
    rn = 0.09
    want = Y_TIP - Y_CYL_TOP
    L = want
    for _ in range(30):                     # (the sharp ogive's length, so the blunted tip lands at Y_TIP)
        rho = (RF * RF + L * L) / (2 * RF)
        x0 = L - math.sqrt((rho - rn) ** 2 - (rho - RF) ** 2)
        L += want - (L - (x0 - rn))
    rho = (RF * RF + L * L) / (2 * RF)
    x0 = L - math.sqrt((rho - rn) ** 2 - (rho - RF) ** 2)
    yt = rn * (rho - RF) / (rho - rn); xt = x0 - math.sqrt(rn * rn - yt * yt)
    y_of = lambda x: Y_CYL_TOP + (L - x)
    prof = [(Y_COLLAR_TOP, RF), (Y_COLLAR_TOP + 0.4, RF), (Y_CYL_TOP, RF)]
    n = 12
    for k in range(1, n + 1):
        s = k / n
        x = L - (L - xt) * (1 - (1 - s) ** 1.3)          # (closer together towards the tip)
        prof.append((y_of(x), math.sqrt(rho * rho - (L - x) ** 2) + RF - rho))
    # The spherical tip: from the tangent point round to the apex.
    yc = y_of(x0); a0 = math.atan2(yt, y_of(xt) - yc)
    for k in range(1, 4):
        a = a0 * (1 - k / 4)
        prof.append((yc + rn * math.cos(a), rn * math.sin(a)))
    prof.append((yc + rn, 0.0))
    return prof


OUTER = ogive_profile()
S_R = (RF - T_FAIR) / RF
S_Y = (Y_TIP - 0.07 - Y_COLLAR_TOP) / (Y_TIP - Y_COLLAR_TOP)
INNER = [(Y_COLLAR_TOP + (y - Y_COLLAR_TOP) * S_Y, r * S_R) for y, r in OUTER]


def inner_r(y):
    for (y0, r0), (y1, r1) in zip(INNER, INNER[1:]):
        if y0 <= y <= y1: return r0 + (r1 - r0) * (y - y0) / max(1e-9, y1 - y0)
    return 0.0 if y > INNER[-1][0] else INNER[0][1]

# ---------------------------------------------------------------- texture

def texture(out):
    N = 2048
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32)
    px_u, px_v = N / L_TEX, 0.47 * N / (2 * math.pi * R)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    def row(theta):
        a = (theta - math.pi / 2) % (2 * math.pi)
        return int(round((0.01 + a / (2 * math.pi) * 0.47) * N))
    # The booster body (rows 0-1023): white, two black roll-pattern bands, a scorched base, the stencils.
    bod = alb[:1024]; bod[:] = WHITE; gl[:1024] = 0.45
    rows = np.arange(1024)
    a = ((rows / N) - 0.01) / 0.47 * 2 * math.pi                 # angle from the top
    theta = (a + math.pi / 2) % (2 * math.pi)                     # angle from +X towards +Z
    quad = np.floor(theta / (math.pi / 2)).astype(int) % 4
    def band(y0, y1, phase):
        c0, c1 = col(y0), col(y1)
        mask = ((quad + phase) % 2 == 0) & (rows / N < 0.485)
        bod[mask, c0:c1] = BLACK
    band(1.2, 1.55, 0)
    band(4.2, 4.55, 1); band(4.55, 4.9, 0)
    bod[:, :col(0.12)] *= 0.72
    for theta_, flip in ((0.0, False), (math.pi, True)):
        mulib.stencil(bod, 'FFW-ASAT', col(2.05), row(theta_), 0.032 * px_u, 0.032 * px_v, tuple(BLACK), flip)
    bod *= (0.96 + 0.06 * mulib.value_noise(1024, N, 30, 11))[..., None]
    # The fairing (rows 1024-1495): white, a black band on the cylinder.
    fr = alb[1024:1536]; fr[:] = WHITE; gl[1024:1536] = 0.5
    fc = lambda y: int(round((y - F_TEX0) / F_LTEX * N))
    fr[:, fc(6.9):fc(7.2)] = BLACK
    fr *= (0.96 + 0.06 * mulib.value_noise(512, N, 24, 12))[..., None]
    # Swatches (rows 1536-2047).
    w = N // 8
    for nm, c, g in (('black', (0.03, 0.03, 0.03), 0.2), ('nozzle', (0.17, 0.17, 0.18), 0.5), ('fin', (0.48, 0.49, 0.5), 0.45),
                     ('collar', (0.26, 0.26, 0.28), 0.45), ('metal', (0.62, 0.63, 0.64), 0.6), ('gold', GOLD, 0.85),
                     ('glass', (0.03, 0.05, 0.09), 0.95), ('white', tuple(WHITE), 0.5)):
        k = SW[nm]; alb[1536:, k * w:(k + 1) * w] = c; gl[1536:, k * w:(k + 1) * w] = g
    # The gold foil: crinkled (colour and normal map).
    k = SW['gold']
    crinkle = np.abs(mulib.value_noise(512, w, 6, 7) - 0.5) * 1.3 + np.abs(mulib.value_noise(512, w, 13, 8) - 0.5) * 0.7
    alb[1536:, k * w:(k + 1) * w] = GOLD * (0.85 + 0.35 * crinkle[..., None])
    hg[1536:, k * w:(k + 1) * w] = crinkle * 4
    main = mulib.save_png(NAME, np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png(NAME + '_NRM', mulib.normal_map(hg, 0.3), out, data=True)
    return main, nrm

# ---------------------------------------------------------------- the booster

def booster():
    b = mulib.Builder()
    # The body: a short chamfer at the base, then straight to the collar.
    rings = revolve(b, [(0.0, R - 0.035), (0.04, R), (Y_BODY_TOP, R)], body_uv, True, seg=SEG)
    # The base plate round the nozzle (facing back).
    revolve(b, [(0.0, 0.3), (0.0, R - 0.035)], sw_any('collar'), False, seg=SEG)
    # The collar: dark grey, tapering to the fairing's radius, closed on top.
    rings = revolve(b, [(Y_BODY_TOP, R), (Y_BODY_TOP + 0.05, R), (Y_COLLAR_TOP, RF)], sw_any('collar'), False, seg=SEG)
    cap(b, rings[-1], (0, Y_COLLAR_TOP, 0), sw('collar'), Vector((0, 1, 0)))
    # The nozzle: the bell's outside, its rim, its inside down to a black throat.
    nz = sw_any('nozzle', NOZ_Y, 0)
    revolve(b, [(NOZ_Y, NOZ_R), (-0.4, 0.4), (-0.22, 0.34), (0.0, 0.3)], nz, True, seg=32)
    revolve(b, [(NOZ_Y, NOZ_R - 0.035), (NOZ_Y, NOZ_R)], nz, False, seg=32)
    inner = [(NOZ_Y, NOZ_R - 0.035), (-0.38, 0.33), (-0.2, 0.24), (-0.06, 0.16)]
    rings = revolve(b, inner, sw_any('black', NOZ_Y, 0), True, seg=32)
    cap(b, rings[-1], (0, -0.06, 0), sw('black'), Vector((0, -1, 0)))
    # Four fins in an X.
    side = lambda y, r: sw('fin', y / 1.1, (r - R) / 0.5)
    for th in FIN_TH:
        fin(b, th, [(0.02, R - 0.005), (1.05, R - 0.005)], [(0.5, R + 0.5), (0.04, R + 0.5)], 0.06, side, sw('fin'))
    # The raceway: a raised conduit down the top.
    out = Vector((math.cos(RACEWAY_TH), 0, math.sin(RACEWAY_TH)))
    box(b, out * (R + 0.02) + Vector((0, 3.45, 0)), (0.11, 4.7, 0.07), sw('metal'))
    for y in (1.1, 5.8):                        # (its end fairings)
        box(b, out * (R + 0.015) + Vector((0, y, 0)), (0.15, 0.12, 0.07), sw('collar'))
    return b


def booster_hull():
    pts = [P(y, r, 2 * math.pi * j / 16) for y, r in ((NOZ_Y, NOZ_R), (0.0, R), (Y_BODY_TOP, R), (Y_COLLAR_TOP, RF)) for j in range(16)]
    return [p - BOOSTER_C for p in pts]

# ---------------------------------------------------------------- the fairing

def fairing_half(sign):
    """One half: sign +1 is the +X half (angles -90..90 deg from +X towards +Z), -1 the -X half."""
    b = mulib.Builder()
    t0 = -math.pi / 2 if sign > 0 else math.pi / 2
    def grid(prof, m, inward, uvf):
        th = [t0 + math.pi * j / m for j in range(m + 1)]
        rings = []
        for y, r in prof:
            if r < 1e-6:
                v = b.v((0, y, 0)); rings.append([v] * (m + 1))
            else:
                rings.append([b.v(P(y, r, t)) for t in th])
        for i in range(len(prof) - 1):
            (y0, _), (y1, _) = prof[i], prof[i + 1]
            for j in range(m):
                q = [rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], rings[i + 1][j]]
                uv = [uvf(y0, j / m), uvf(y0, (j + 1) / m), uvf(y1, (j + 1) / m), uvf(y1, j / m)]
                if q[2] is q[3]: q, uv = q[:3], uv[:3]
                c = sum((v.co for v in q), Vector()) / len(q)
                radial = Vector((c.x, 0, c.z))
                if radial.length < 1e-4: radial = Vector((0, 1, 0))
                b.face(q, uv, True, -radial if inward else radial)
        return rings
    half = 0.0 if sign > 0 else 0.5
    grid(OUTER, 20, False, lambda y, t: fair_uv(y, half + 0.5 * t))
    grid(INNER, 10, True, lambda y, t: sw('collar', t, (y - Y_COLLAR_TOP) / 2.7))
    # The split faces (x = 0, both edges) and the bottom edge: dark grey, flat.
    xn = Vector((-sign, 0, 0))
    for t in (t0, t0 + math.pi):
        for i in range(len(OUTER) - 1):
            q = [P(*OUTER[i], t), P(*OUTER[i + 1], t), P(*INNER[i + 1], t), P(*INNER[i], t)]
            pts = [q[0], q[1]] + ([q[2]] if (q[2] - q[1]).length > 1e-6 else []) + [q[3]]
            if (pts[-1] - pts[-2]).length < 1e-6: pts.pop()
            b.face([b.v(p) for p in pts], [sw('collar')] * len(pts), False, xn)
    m = 20
    for j in range(m):
        ta, tb = t0 + math.pi * j / m, t0 + math.pi * (j + 1) / m
        q = [P(Y_COLLAR_TOP, RF, ta), P(Y_COLLAR_TOP, RF, tb), P(Y_COLLAR_TOP, RF * S_R, tb), P(Y_COLLAR_TOP, RF * S_R, ta)]
        b.face([b.v(p) for p in q], [sw('collar')] * 4, False, Vector((0, -1, 0)))
    # The flanges along both split edges: a bar following the skin, 4 cm wide (out from the split), 5 cm deep.
    for t in (t0, t0 + math.pi):
        radial = Vector((0, 0, round(math.sin(t))))
        path = [(y, r) for y, r in OUTER if r > 0.2]
        secs = []
        for y, r in path:
            base = Vector((0, y, 0))
            secs.append([base + radial * (r + dr) + Vector((sign * dx, 0, 0)) for dx, dr in ((0, -0.02), (0.04, -0.02), (0.04, 0.03), (0, 0.03))])
        vs = [[b.v(p) for p in s] for s in secs]
        for i in range(len(vs) - 1):
            mid = sum(secs[i] + secs[i + 1], Vector()) / 8
            for k in range(4):
                q = [vs[i][k], vs[i][(k + 1) % 4], vs[i + 1][(k + 1) % 4], vs[i + 1][k]]
                c = sum((v.co for v in q), Vector()) / 4
                b.face(q, [sw('collar')] * 4, False, c - mid)
        for s, d in ((0, -1), (-1, 1)):
            q = [b.v(p) for p in secs[s]]
            c = sum(secs[s], Vector()) / 4
            nxt = secs[s + d] if s == 0 else secs[s - 1]
            b.face(q, [sw('collar')] * 4, False, c - sum(nxt, Vector()) / 4)
    return b


def centroid(ob):
    """The area-weighted centre of a mesh's faces (in its own space)."""
    tot, acc = 0.0, Vector()
    for p in ob.data.polygons:
        tot += p.area; acc += p.center * p.area
    return acc / tot


def fairing_hull(sign):
    t0 = -math.pi / 2 if sign > 0 else math.pi / 2
    return [P(y, r + 0.005, t0 + math.pi * j / 8) for y, r in OUTER[::2] + [OUTER[-1]] for j in range(9)]

# ---------------------------------------------------------------- the kill vehicle

def oriented(b, build, origin, d):
    """Run build(b) (geometry along +Y from the origin) and turn what it made so +Y runs along d, placed at origin."""
    b.bm.verts.ensure_lookup_table(); n0 = len(b.bm.verts)
    build(b)
    b.bm.verts.ensure_lookup_table()
    M = Matrix.Translation(origin) @ Vector((0, 1, 0)).rotation_difference(d).to_matrix().to_4x4()
    for i in range(n0, len(b.bm.verts)): b.bm.verts[i].co = M @ b.bm.verts[i].co
    for f in b.bm.faces: f.normal_update()


def nozzle(rh, hl, rt, re, L, seg=12):
    """A thruster along +Y: a housing (radius rh, to hl), a bell from rt to its exit re at L, a black throat."""
    def build(b):
        w = 0.012
        revolve(b, [(0, rh), (hl, rh)], sw_any('metal'), True, seg=seg)
        revolve(b, [(hl, rh), (hl, rt + w)], sw_any('metal'), False, seg=seg)
        revolve(b, [(hl, rt + w), (hl + (L - hl) * 0.5, (rt + re) * 0.5 + w * 0.6), (L, re)], sw_any('nozzle'), True, seg=seg)
        revolve(b, [(L, re), (L, re - w)], sw_any('nozzle'), False, seg=seg)
        rings = revolve(b, [(L, re - w), (hl + 0.01, rt)], sw_any('black'), True, seg=seg)
        cap(b, rings[-1], (0, hl + 0.01, 0), sw('black'), Vector((0, 1, 0)))
    return build


def kill_vehicle():
    """The KV's meshes (in model space) and its thrusters [(exit point, exhaust direction)]."""
    b = mulib.Builder()
    ports = []
    # The rear plate.
    rings = revolve(b, [(KV_Y0, 0.25), (KV_PLATE, 0.25)], sw_any('collar'), True, seg=16)
    cap(b, rings[0], (0, KV_Y0, 0), sw('collar'), Vector((0, -1, 0)))
    # The octagonal body in gold foil (flat facets), its top and bottom.
    th = [math.pi / 8 + math.pi / 4 * k for k in range(8)]
    lo = [b.v(P(KV_PLATE, KV_RC, t)) for t in th]; hi = [b.v(P(KV_TOP, KV_RC, t)) for t in th]
    for k in range(8):
        k2 = (k + 1) % 8
        c = (P(KV_WAIST, KV_RC, th[k]) + P(KV_WAIST, KV_RC, th[k2])) / 2
        s0 = 0.5 * (k % 2)                   # (each facet gets half the swatch's width: about square texels)
        b.face([lo[k], lo[k2], hi[k2], hi[k]], [sw('gold', s0, 0), sw('gold', s0 + 0.5, 0), sw('gold', s0 + 0.5, 1), sw('gold', s0, 1)],
               False, Vector((c.x, 0, c.z)))
    cap(b, hi, (0, KV_TOP, 0), sw('gold'), Vector((0, 1, 0)))
    cap(b, lo, (0, KV_PLATE, 0), sw('collar'), Vector((0, -1, 0)))
    # The seeker: a dark grey sunshade ring with a dark window sunk inside it.
    dark = sw_any('collar', KV_TOP, SEEK_TOP)
    revolve(b, [(KV_TOP - 0.01, SEEK_R), (SEEK_TOP, SEEK_R)], dark, True, seg=24)
    revolve(b, [(SEEK_TOP, SEEK_R), (SEEK_TOP, SEEK_R - 0.045)], dark, False, seg=24)
    revolve(b, [(SEEK_TOP, SEEK_R - 0.045), (7.27, SEEK_R - 0.045)], dark, True, seg=24)
    rings = revolve(b, [(7.27, SEEK_R - 0.045), (7.3, 0.09), (7.315, 0.045)], sw_any('glass', 7.27, 7.32), True, seg=24)
    cap(b, rings[-1], (0, 7.32, 0), sw('glass'), Vector((0, 1, 0)))
    # Two propellant tanks bulging from the 45 and 225 degree facets.
    for t in (math.radians(45), math.radians(225)):
        cx, cz = (KV_AP + 0.035) * math.cos(t), (KV_AP + 0.035) * math.sin(t)
        prof = [(KV_WAIST - 0.19 * math.cos(math.pi * k / 7), 0.115 * math.sin(math.pi * k / 7)) for k in range(1, 7)]
        rings = revolve(b, prof, sw_any('white', KV_WAIST - 0.2, KV_WAIST + 0.2), True, cx, cz, 14)
        cap(b, rings[0], (cx, KV_WAIST - 0.19, cz), sw('white'), Vector((0, -1, 0)))
        cap(b, rings[-1], (cx, KV_WAIST + 0.19, cz), sw('white'), Vector((0, 1, 0)))
    # Four divert thrusters at the waist, pointing out along +X, +Z, -X, -Z.
    L = 0.17
    for t in (0.0, math.pi / 2, math.pi, 1.5 * math.pi):
        d = Vector((round(math.cos(t)), 0, round(math.sin(t))))
        o = d * (KV_AP - 0.02) + Vector((0, KV_WAIST, 0))
        oriented(b, nozzle(0.06, 0.07, 0.035, 0.075, L), o, d)
        ports.append((o + d * L, d))
    # Two thruster pods on the 135 and 315 degree facets, each with a jet forward (top) and one back (bottom).
    for t in (math.radians(135), math.radians(315)):
        out = Vector((math.cos(t), 0, math.sin(t))); across = out.cross(Vector((0, 1, 0))).normalized()
        y0, y1 = 6.56, 7.08
        box(b, out * (KV_AP + 0.04) + Vector((0, (y0 + y1) / 2, 0)), (0.13, y1 - y0, 0.1), sw('metal'), (across, Vector((0, 1, 0)), out))
        base = out * (KV_AP + 0.045)
        for yy, d in ((y1 - 0.01, Vector((0, 1, 0))), (y0 + 0.01, Vector((0, -1, 0)))):
            o = base + Vector((0, yy, 0))
            oriented(b, nozzle(0.035, 0.03, 0.018, 0.042, 0.1, 10), o, d)
            ports.append((o + d * 0.1, d))
    return b, ports


def port_euler(d):
    """rotation_euler (XYZ) that turns the empty's local +Z (Unity +Y) onto d."""
    table = {(1, 0, 0): (0, 90, 0), (-1, 0, 0): (0, -90, 0), (0, 0, 1): (0, 0, 0), (0, 0, -1): (180, 0, 0),
             (0, 1, 0): (-90, 0, 0), (0, -1, 0): (90, 0, 0)}
    return tuple(math.radians(a) for a in table[tuple(int(round(c)) for c in d)])

# ---------------------------------------------------------------- build

def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm = texture(out)
    mat = mulib.ksp_material(NAME, tex, nrm, spec=0.4, shininess=0.4)
    model = mulib.root('model')
    tris = {}
    world_pts = {}

    # Booster.
    holder = mulib.empty('boosterTransform', model, tuple(BOOSTER_C))
    bb = booster(); tris['booster'] = bb.tris()
    world_pts['booster'] = [v.co.copy() for v in bb.bm.verts]
    ob = mulib.mesh_object('booster', bb.bm, mat, holder)
    for v in ob.data.vertices: v.co -= BOOSTER_C
    mulib.empty('boostExhaust', holder, (0, NOZ_Y - BOOSTER_C.y, 0), (math.radians(90), 0, 0))
    mulib.hull_collider(holder, booster_hull())

    # Fairing halves.
    halves = []
    tris['fairing'] = 0
    for sign in (1, -1):
        fb = fairing_half(sign); tris['fairing'] += fb.tris()
        world_pts.setdefault('fairing', []).extend(v.co.copy() for v in fb.bm.verts)
        holder = mulib.empty('fairingHalf', model, (0, 0, 0))
        ob = mulib.mesh_object('fairing', fb.bm, mat, holder)
        c = centroid(ob)
        holder.location = c
        for v in ob.data.vertices: v.co -= c
        mulib.hull_collider(holder, [p - c for p in fairing_hull(sign)])
        halves.append((holder, ob, sign))

    # Kill vehicle.
    kb, ports = kill_vehicle(); tris['kill vehicle'] = kb.tris()
    kv_pts = [v.co.copy() for v in kb.bm.verts]
    world_pts['kill vehicle'] = kv_pts
    lo = min(p.y for p in kv_pts); hi = max(p.y for p in kv_pts)
    kc = Vector((0, (lo + hi) / 2, 0))
    holder = mulib.empty('killVehicle', model, tuple(kc))
    ob = mulib.mesh_object('killVehicle', kb.bm, mat, holder)
    for v in ob.data.vertices: v.co -= kc
    port_obs = [mulib.empty('kvPort', holder, tuple(p - kc), port_euler(d)) for p, d in ports]
    mulib.hull_collider(holder, [p - kc for p in kv_pts])

    # Report.
    bpy.context.view_layer.update()
    total = sum(tris.values())
    print(f'{NAME}: {total} triangles ({", ".join(f"{k} {v}" for k, v in tris.items())}).')
    ext = {k: (min(p.y for p in v), max(p.y for p in v)) for k, v in world_pts.items()}
    for k, (a, b_) in ext.items(): print(f'  {k}: y {a:.3f} .. {b_:.3f}')
    y_lo = min(a for a, _ in ext.values()); y_hi = max(b_ for _, b_ in ext.values())
    print(f'  overall length {y_hi - y_lo:.3f} m; tail end (lowest point, nozzle exit) y = {y_lo:.3f}; nose y = {y_hi:.3f}')
    print(f'  booster top (collar) y = {Y_COLLAR_TOP}; booster body r = {R}, fins out to r = {R + 0.5}')
    clear = min(inner_r(p.y) - math.hypot(p.x, p.z) for p in kv_pts)
    print(f'  KV clearance inside the fairing: {clear:.3f} m (min); KV lowest y {lo:.3f} vs collar top {Y_COLLAR_TOP}')
    for h, _, s in halves: print(f'  fairingHalf ({"+X" if s > 0 else "-X"}) at {tuple(round(c, 3) for c in h.location)}')
    print(f'  boosterTransform at {tuple(BOOSTER_C)}; killVehicle at {tuple(round(c, 3) for c in kc)}')
    for po in port_obs:
        mw = po.matrix_world
        ex = (mw.to_3x3() @ Vector((0, 0, 1))).normalized()
        print(f'  kvPort local {tuple(round(c, 3) for c in po.location)} world {tuple(round(c, 3) for c in mw.translation)} '
              f'exhaust (Blender local +Z = Unity up) -> {tuple(round(c, 3) for c in ex)}')
    be = [x for x in bpy.data.objects if x.name.startswith('boostExhaust')][0]
    print(f'  boostExhaust world {tuple(round(c, 3) for c in be.matrix_world.translation)} up -> '
          f'{tuple(round(c, 3) for c in (be.matrix_world.to_3x3() @ Vector((0, 0, 1))))}')
    mulib.export(model, os.path.join(out, 'model.mu'))

    if o['preview']:
        base = [h.location.copy() for h, _, _ in halves]
        def fairing(show, apart=0.0, tilt=0.0):
            def f():
                for (h, mob, s), b0 in zip(halves, base):
                    mob.hide_render = not show
                    h.location = b0 + Vector((s * apart, 0, 0))
                    h.rotation_euler = (0, 0, -s * math.radians(tilt))
            return f
        mulib.render_previews(o['preview'], [
            ('interceptor-side.png', (23.0, 1.5, 3.0), fairing(True), (0, 4.2, 0)),
            ('interceptor-three-quarter.png', (8.0, -4.5, 7.0), fairing(True), (0, 3.6, 0)),
            ('interceptor-tail.png', (3.2, -3.8, 2.0), fairing(True), (0, 0.2, 0)),
            ('interceptor-jettison.png', (2.6, 4.2, 5.2), fairing(True, 1.0, 14), (0, 7.1, 0)),
            ('interceptor-kv.png', (2.4, 6.1, 1.3), fairing(False), (0, 6.85, 0)),
            ('interceptor-kv-front.png', (1.3, 8.6, 1.9), fairing(False), (0, 6.9, 0)),
        ])


main()
