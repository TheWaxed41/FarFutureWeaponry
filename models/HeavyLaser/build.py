"""Heavy Laser Cannon: a scaled-down "Exodus" beam (the Idris-K's nose laser) made into a 360-degree turret. A long,
angular charcoal housing with a stepped "Z" side profile: a tall rear block that slopes down at the front to a lower
emitter head, and a chin beam underneath that juts out ahead of the square, recessed emitter mouth. Four raised
capacitor blocks ride on the rear block with glowing slots between them; two vent banks with glowing fins sit in
each side of the chin. Red-orange accent bands (along the step, round the head, at the back and on the nose) and a
"BOBRIGH" plate on each side. It sits on side trunnions between two heavy armoured cheeks rising from a turntable on
an octagonal base plate.

Run with tools/model.py HeavyLaser. Writes model.mu, HeavyLaser.png (+_NRM, _Emissive).

Axes (Blender): the part attaches by its base plate, at the origin, and stands out of the hull along +Z; the
housing points along +Y (Unity forward) at rest.
Transforms (BDArmory ModuleTurret):
- "yawTransform" (empty at the origin, identity, turns about +Z): the turntable and the two cheeks.
- "pitchTransform" (empty at (0, 0, PIVOT_Z) on the trunnion axis, child of yawTransform, identity; tilts about its
  local X, + lifts the front): the housing.
- "fireTransform" (empty, identity, child of pitchTransform): 4 cm in front of the emitter mouth.
- Glow groups (each an empty with its mesh under it, children of pitchTransform): "capacitors" (the four slots on
  top), "vents" (the fins of the four vent banks), "emitter" (the mouth's lens).
Texture (1024 x 1024): v 0.5-1 the housing's side map (u = y, v = z, projected across X: every side face of the
housing samples it where it is, so the bands line up with the blocks); v 0.25-0.5 the housing's top map (u = y,
v = x); v 0.125-0.25 swatches in eight columns (see SW); v 0-0.125 the BOBRIGH plate.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import mulib

# Sizes (m). The base and yoke in the part's frame (Z up); the housing in the pitch frame (origin on the trunnion
# axis, +Y forward, +Z up at rest).
BASE_R, BASE_H = 1.25, 0.12            # the octagonal base plate (to its corners)
TT_R, TT_TOP = 1.05, 0.32              # the turntable
PIVOT_Z = 1.75                         # the trunnion axis
CHEEK_X0, CHEEK_X1 = 0.64, 0.92        # the cheeks' inner and outer faces
HALF_W = 0.5                           # the rear block's half width (the widest part of the housing)
# Side profiles (y, z) of the housing's blocks, convex, and their half widths.
UPPER = [(-1.4, 0.15), (-1.25, 0.0), (2.35, 0.0), (2.35, 0.2), (1.65, 0.62), (-1.25, 0.62), (-1.4, 0.47)]
CHIN = [(-0.9, 0.05), (-0.2, -0.55), (3.7, -0.55), (4.25, -0.2), (4.25, 0.05)]
CHIN_W = 0.45
HEAD = [(2.1, 0.0), (2.1, 0.3), (2.5, 0.48), (3.95, 0.48), (3.95, 0.0)]
HEAD_W = 0.42
SLOPE = ((1.65, 0.62), (2.35, 0.2))    # the rear block's sloping front (the step)
MOUTH_Z, MOUTH_Y = 0.26, 4.12          # the emitter mouth's centre height and the front of its frame
MOUTH_OUT, MOUTH_IN = (0.28, 0.2), (0.18, 0.11)   # its frame's half sizes (x, z) outside and inside
CAPS_Y = (-1.0, -0.45, 0.1, 0.65)      # the capacitor blocks' centres (0.4 long, 0.15 gaps)
CAP_TOP = 0.86
VENTS_Y = ((0.95, 1.6), (1.8, 2.45))   # the vent banks along the chin's sides
VENT_Z = (-0.45, -0.07)
PLATE_Y, PLATE_Z = (0.62, 1.7), (0.2, 0.47)   # the BOBRIGH plate on the rear block's sides
PITCH = (-10, 70)

SW = {'charcoal': 0, 'panel': 1, 'accent': 2, 'black': 3, 'metal': 4, 'glow': 5, 'emit': 6, 'dark': 7}
CHAR = np.array([0.17, 0.17, 0.18]); CHIN_C = np.array([0.135, 0.135, 0.145]); PANEL = np.array([0.25, 0.25, 0.26])
ACCENT = np.array([0.66, 0.2, 0.07])
GLOW = np.array([255, 120, 40]) / 255; EMIT = np.array([255, 200, 140]) / 255
SY0, SY1, SZ0, SZ1, TX = -1.5, 4.35, -0.65, 0.85, 0.6


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.15 + 0.7 * s) / 8, 0.13 + 0.115 * t)
def flat(name): return lambda co, n: sw(name)
def side_uv(y, z): return (0.005 + 0.99 * (y - SY0) / (SY1 - SY0), 0.505 + 0.49 * (z - SZ0) / (SZ1 - SZ0))
def top_uv(y, x): return (0.005 + 0.99 * (y - SY0) / (SY1 - SY0), 0.255 + 0.24 * (x + TX) / (2 * TX))


def housing_uv(co, n):
    """Side faces sample the side map, up/down faces the top map, front and back faces a panel swatch."""
    ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
    if ax >= max(ay, az) - 1e-6: return side_uv(co.y, co.z)
    if az >= ay: return top_uv(co.y, co.x)
    return sw('panel')


def framed_uv(co, n):
    """Side faces on the side map, every other face (the recess walls) black."""
    if abs(n.x) > 0.7: return side_uv(co.y, co.z)
    return sw('black')

# ---------------------------------------------------------------- texture

def slope_depth(y, z):
    """How far (m) a point lies inside the rear block's sloping front face."""
    (y0, z0), (y1, z1) = SLOPE
    dy, dz = y1 - y0, z1 - z0; L = math.hypot(dy, dz)
    return ((y - y0) * dz - (z - z0) * dy) / L


def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.35, np.float32); em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 36, 23)
    # The side map (v 0.5-1): y and z of each texel.
    s = v >= 0.5
    y = (u - 0.005) / 0.99 * (SY1 - SY0) + SY0
    z = (v - 0.505) / 0.49 * (SZ1 - SZ0) + SZ0
    col = np.zeros((N, N, 3), np.float32)
    col[:] = CHAR
    col[z < 0.0] = CHIN_C                                               # the chin, a shade darker
    col[(z >= 0.0) & (z < 0.36) & (y > 2.35)] = PANEL                    # the head's side, a shade lighter
    col[(z >= 0.62)] = PANEL * 0.85                                     # the capacitor blocks
    d = slope_depth(y, z)
    col[(z > 0.0) & (z < 0.62) & (y < 2.35) & (d > 0.07) & (d < 0.22)] = ACCENT      # the band along the step
    col[(z > 0.0) & (z < 0.62) & (y < -1.15)] = ACCENT                                # the band at the back
    col[(z >= 0.36) & (z < 0.62) & (y > 2.45)] = ACCENT                               # round the head's top
    col[(z < 0.0) & (y > 3.75)] = ACCENT                                              # the chin's nose
    alb[s] = (col * (0.94 + 0.1 * grain[..., None]))[s]
    # The top map (v 0.25-0.5): y and x.
    t = (v >= 0.25) & (v < 0.5)
    x = (v - 0.255) / 0.24 * (2 * TX) - TX
    col = np.zeros((N, N, 3), np.float32); col[:] = CHAR * 1.1
    col[y > 2.35] = PANEL
    col[y < -1.15] = ACCENT
    col[(y > 3.7)] = ACCENT
    col[(y > 3.95)] = ACCENT * 0.9
    col[(np.abs(x) < 0.12) & (y > 1.0) & (y < 3.7)] = PANEL * 1.15   # a lighter spine strip along the top
    alb[t] = (col * (0.94 + 0.1 * grain[..., None]))[t]
    # Swatches (v 0.125-0.25).
    w = N // 8
    sv = (v >= 0.125) & (v < 0.25)
    for nm, c, g in (('charcoal', CHAR, 0.35), ('panel', PANEL, 0.35), ('accent', ACCENT, 0.45), ('black', (0.025, 0.025, 0.03), 0.2),
                     ('metal', (0.3, 0.3, 0.32), 0.6), ('glow', GLOW * 0.6, 0.6), ('emit', EMIT * 0.75, 0.8), ('dark', (0.07, 0.07, 0.075), 0.35)):
        k = SW[nm]
        m = sv & (xx >= k * w) & (xx < (k + 1) * w)
        alb[m] = np.array(c) * (0.95 + 0.08 * grain[m, None]); gl[m] = g
        if nm in ('glow', 'emit'): em[m] = 1.0
    # The BOBRIGH plate (v 0-0.125): a lighter panel, light grey letters along u.
    p = v < 0.125
    alb[p] = PANEL * 1.1 * (0.95 + 0.08 * grain[p, None])
    strip = alb[:N // 8]
    L = PLATE_Y[1] - PLATE_Y[0]; H = PLATE_Z[1] - PLATE_Z[0]
    cell = 0.024                                          # one font pixel (m): letters 17 cm tall, the word 1.0 m long
    cx, cy = cell / L * N, cell / H * (N // 8)
    mulib.stencil(strip, 'BOBRIGH', (N - 41 * cx) / 2, N // 16, cx, cy, (0.62, 0.62, 0.6))
    main = mulib.save_png('HeavyLaser', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('HeavyLaser_NRM', mulib.normal_map(grain * 0.5, 0.3), out, data=True, shrink_by=4)
    glow = mulib.save_png('HeavyLaser_Emissive', em, out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry helpers

def face(b, verts, uvf, inside):
    """A flat face, turned to face away from the point inside; uvf(co, normal) gives each corner's UV."""
    f = b.bm.faces.new(verts)
    f.smooth = False
    f.normal_update()
    if f.normal.dot(f.calc_center_median() - inside) < 0: f.normal_flip()
    for loop in f.loops: loop[b.uv].uv = uvf(loop.vert.co, f.normal)
    return f


def inset(poly, c):
    """A convex polygon [(p, q)] moved in by c along each edge."""
    n = len(poly)
    area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
    sgn = 1 if area > 0 else -1
    lines = []
    for i in range(n):
        p = Vector(poly[i]); q = Vector(poly[(i + 1) % n]); d = (q - p).normalized()
        lines.append((p + Vector((-d.y, d.x)) * sgn * c, d))
    pts = []
    for i in range(n):
        (p1, d1), (p2, d2) = lines[i - 1], lines[i]
        den = d1.x * d2.y - d1.y * d2.x
        t = ((p2.x - p1.x) * d2.y - (p2.y - p1.y) * d2.x) / den
        pts.append(p1 + d1 * t)
    return pts


def YZX(p, q, e): return Vector((e, p, q))          # profile in (y, z), extruded along x
def XYZ(p, q, e): return Vector((p, q, e))          # profile in (x, y), extruded along z


def cprism(b, poly, e0, e1, c, uvf, W=YZX):
    """A convex profile [(p, q)] extruded from e0 to e1, its two end edges chamfered by c (no chamfer if c is 0)."""
    full = [Vector(p) for p in poly]
    layers = [(inset(poly, c), e0), (full, e0 + c), (full, e1 - c), (inset(poly, c), e1)] if c > 0 else [(full, e0), (full, e1)]
    rings = [[b.v(W(p.x, p.y, e)) for p in pts] for pts, e in layers]
    n = len(poly)
    inside = W(sum(p.x for p in full) / n, sum(p.y for p in full) / n, (e0 + e1) / 2)
    face(b, rings[0], uvf, inside); face(b, rings[-1], uvf, inside)
    for L in range(len(rings) - 1):
        for j in range(n):
            j2 = (j + 1) % n
            face(b, [rings[L][j], rings[L][j2], rings[L + 1][j2], rings[L + 1][j]], uvf, inside)


def rect(p0, p1, q0, q1): return [(p0, q0), (p1, q0), (p1, q1), (p0, q1)]


def blk(b, lo, hi, c, uvf):
    """A box from lo to hi (x, y, z), its edges along x chamfered."""
    cprism(b, rect(lo[1], hi[1], lo[2], hi[2]), lo[0], hi[0], c, uvf)


def ngon(r, n, rot=0.0, cy=0.0, cz=0.0): return [(cy + r * math.cos(rot + 2 * math.pi * k / n), cz + r * math.sin(rot + 2 * math.pi * k / n)) for k in range(n)]


def finish(b):
    bmesh.ops.triangulate(b.bm, faces=list(b.bm.faces))
    return b

# ---------------------------------------------------------------- the static base, the yoke (turntable and cheeks)

def base():
    b = mulib.Builder()
    cprism(b, ngon(BASE_R, 8, math.pi / 8), -0.02, BASE_H, 0.05, lambda co, n: sw('accent') if 0.3 < n.z < 0.95 else sw('dark'), XYZ)
    return finish(b)


def cheek_profile(T, H):
    return [(-0.85, T), (0.8, T), (0.8, T + 0.3), (0.42, H + 0.12), (0.2, H + 0.32), (-0.25, H + 0.32), (-0.5, H + 0.1), (-0.85, T + 0.45)]


def yoke():
    b = mulib.Builder()
    # The turntable: a 16-sided drum, chamfered top.
    cprism(b, ngon(TT_R, 16), BASE_H - 0.01, TT_TOP + 0.03, 0.04, lambda co, n: sw('panel') if n.z < 0.95 else sw('charcoal'), XYZ)
    for s in (-1, 1):
        x0, x1 = sorted((s * CHEEK_X0, s * CHEEK_X1))
        cuv = lambda co, n: sw('panel') if abs(n.x) > 0.7 else sw('charcoal')
        cprism(b, cheek_profile(TT_TOP, PIVOT_Z), x0, x1, 0.05, cuv)
        # The armour step on its outside (red-orange face).
        xa, xb = sorted((s * (CHEEK_X1 - 0.02), s * (CHEEK_X1 + 0.12)))
        cprism(b, [(-0.72, TT_TOP), (0.68, TT_TOP), (0.42, TT_TOP + 0.75), (-0.48, TT_TOP + 0.75)], xa, xb, 0.04,
               lambda co, n: sw('accent') if abs(n.x) > 0.7 else sw('charcoal'))
        # The trunnion boss on the outside.
        xa, xb = sorted((s * (CHEEK_X1 - 0.02), s * (CHEEK_X1 + 0.09)))
        cprism(b, ngon(0.26, 8, math.pi / 8, 0, PIVOT_Z), xa, xb, 0.03, lambda co, n: sw('metal') if abs(n.x) > 0.7 else sw('dark'))
        xa, xb = sorted((s * (CHEEK_X1 + 0.08), s * (CHEEK_X1 + 0.15)))
        cprism(b, ngon(0.15, 8, math.pi / 8, 0, PIVOT_Z), xa, xb, 0.02, flat('dark'))
    return finish(b)

# ---------------------------------------------------------------- the housing (pitch frame)

def housing():
    b = mulib.Builder()
    cprism(b, UPPER, -HALF_W, HALF_W, 0.05, housing_uv)
    cprism(b, CHIN, -CHIN_W, CHIN_W, 0.05, housing_uv)
    cprism(b, HEAD, -HEAD_W, HEAD_W, 0.05, housing_uv)
    # The emitter mouth: a square frame jutting from the head (black inside).
    ox, oz = MOUTH_OUT; ix, iz = MOUTH_IN; y0 = HEAD[-1][0] - 0.02
    def muv(co, n):
        if n.y > 0.7: return sw('accent')
        return sw('black') if co.x * n.x + (co.z - MOUTH_Z) * n.z < -1e-4 else sw('panel')     # (the walls facing the opening)
    blk(b, (-ox, y0, MOUTH_Z + iz), (ox, MOUTH_Y, MOUTH_Z + oz), 0.02, muv)
    blk(b, (-ox, y0, MOUTH_Z - oz), (ox, MOUTH_Y, MOUTH_Z - iz), 0.02, muv)
    for s in (-1, 1):
        blk(b, (min(s * ix, s * ox), y0, MOUTH_Z - iz), (max(s * ix, s * ox), MOUTH_Y, MOUTH_Z + iz), 0.0, muv)
    # The capacitor blocks: chamfered on top, with a black recess in front of each (the glowing slot sits in it).
    for yc in CAPS_Y:
        prof = [(yc - 0.2, 0.6), (yc + 0.2, 0.6), (yc + 0.2, CAP_TOP - 0.07), (yc + 0.13, CAP_TOP), (yc - 0.13, CAP_TOP), (yc - 0.2, CAP_TOP - 0.07)]
        cprism(b, prof, -0.36, 0.36, 0.04, housing_uv)
        blk(b, (-0.34, yc + 0.2, 0.6), (0.34, yc + 0.35, 0.66), 0.0, flat('black'))
    # The vent banks: a frame round a black recess in each side of the chin.
    for s in (-1, 1):
        for ya, yb in VENTS_Y:
            xa, xb = sorted((s * (CHIN_W - 0.02), s * HALF_W)); fw = 0.08
            blk(b, (xa, ya, VENT_Z[0]), (xb, yb, VENT_Z[0] + fw), 0.0, framed_uv)
            blk(b, (xa, ya, VENT_Z[1] - fw), (xb, yb, VENT_Z[1]), 0.0, framed_uv)
            blk(b, (xa, ya, VENT_Z[0] + fw), (xb, ya + fw, VENT_Z[1] - fw), 0.0, framed_uv)
            blk(b, (xa, yb - fw, VENT_Z[0] + fw), (xb, yb, VENT_Z[1] - fw), 0.0, framed_uv)
            xr = sorted((s * (CHIN_W - 0.005), s * (CHIN_W + 0.002)))
            blk(b, (xr[0], ya + fw, VENT_Z[0] + fw), (xr[1], yb - fw, VENT_Z[1] - fw), 0.0, flat('black'))
        # The BOBRIGH plate (2 cm proud; its letters read forwards on both sides).
        xa, xb = sorted((s * (HALF_W - 0.01), s * (HALF_W + 0.02)))
        def puv(co, n, s=s):
            if abs(n.x) < 0.7: return sw('panel')
            a = (co.y - PLATE_Y[0]) / (PLATE_Y[1] - PLATE_Y[0])
            return (0.003 + 0.994 * (a if s > 0 else 1 - a), 0.003 + 0.119 * (co.z - PLATE_Z[0]) / (PLATE_Z[1] - PLATE_Z[0]))
        cprism(b, rect(PLATE_Y[0], PLATE_Y[1], PLATE_Z[0], PLATE_Z[1]), xa, xb, 0.0, puv)
        # The trunnion stub out to the cheek.
        xa, xb = sorted((s * 0.42, s * (CHEEK_X0 + 0.03)))
        cprism(b, ngon(0.2, 12), xa, xb, 0.0, lambda co, n: sw('metal') if abs(n.x) < 0.7 else sw('dark'))
    return finish(b)


def capacitor_glow():
    b = mulib.Builder()
    for yc in CAPS_Y:
        blk(b, (-0.3, yc + 0.22, 0.6), (0.3, yc + 0.33, CAP_TOP - 0.06), 0.02, flat('glow'))
    return finish(b)


def vent_glow():
    """Three slanted fins in each vent bank."""
    b = mulib.Builder()
    fw = 0.08
    for s in (-1, 1):
        for ya, yb in VENTS_Y:
            y0, y1 = ya + fw, yb - fw; z0, z1 = VENT_Z[0] + fw, VENT_Z[1] - fw
            xa, xb = sorted((s * (CHIN_W - 0.005), s * (HALF_W - 0.012)))
            for k in range(3):
                yc = y0 + (y1 - y0) * (k + 0.5) / 3
                lean = 0.05
                prof = [(yc - 0.03 - lean, z0), (yc + 0.03 - lean, z0), (yc + 0.03 + lean, z1), (yc - 0.03 + lean, z1)]
                cprism(b, prof, xa, xb, 0.0, flat('glow'))
    return finish(b)


def emitter_glow():
    """The lens in the mouth: a shallow pyramid filling the frame's opening."""
    b = mulib.Builder()
    ix, iz = MOUTH_IN; y0 = HEAD[-1][0] - 0.005
    c = [b.v(Vector((sx * ix, y0, MOUTH_Z + sz * iz))) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    tip = b.v(Vector((0, y0 + 0.07, MOUTH_Z)))
    inside = Vector((0, y0 - 0.05, MOUTH_Z))
    for k in range(4):
        face(b, [c[k], c[(k + 1) % 4], tip], lambda co, n: sw('emit', 0.5 + co.x, 0.5 + co.z - MOUTH_Z), inside)
    face(b, c, flat('emit'), Vector((0, y0 + 0.03, MOUTH_Z)))
    return finish(b)


def rot_x(co, deg):
    a = math.radians(deg); c, s = math.cos(a), math.sin(a)
    return Vector((co.x, co.y * c - co.z * s, co.y * s + co.z * c))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('HeavyLaser', tex, nrm, glow, spec=0.35, shininess=0.4)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(GLOW * 0.4), 1)
    model = mulib.root('model')
    parts = {'base': base(), 'yoke': yoke(), 'housing': housing(), 'capacitorGlow': capacitor_glow(),
             'ventGlow': vent_glow(), 'emitterGlow': emitter_glow()}
    tris = sum(p.tris() for p in parts.values())
    # Clearance over the pitch range (housing verts in the pitch frame, against the turntable and the base plate;
    # sideways against the cheeks' inner faces, leaving out the trunnion stubs).
    hverts = [v.co.copy() for k in ('housing', 'capacitorGlow', 'ventGlow', 'emitterGlow') for v in parts[k].bm.verts]
    worst = (9, None)
    for deg in range(PITCH[0], PITCH[1] + 1):
        for co in hverts:
            w = rot_x(co, deg); w.z += PIVOT_Z
            floor = TT_TOP + 0.03 if math.hypot(w.x, w.y) < TT_R + 0.02 else BASE_H
            if w.z - floor < worst[0]: worst = (w.z - floor, deg, tuple(round(c, 2) for c in co))
    side = max(abs(co.x) for co in hverts if not (co.y ** 2 + co.z ** 2 < 0.2 ** 2 + 1e-6 and abs(co.x) > 0.41))
    allz = [v.co.z for v in parts['yoke'].bm.verts] + [c.z + PIVOT_Z for c in hverts]
    ally = [c.y for c in hverts]; allx = [v.co.x for v in parts['yoke'].bm.verts]
    print(f'Heavy laser: {tris} triangles; {max(allz):.3f} m tall at rest; x {min(allx):.2f}..{max(allx):.2f}, '
          f'housing y {min(ally):.2f}..{max(ally):.2f}; base plate {2 * BASE_R:.2f} m across corners.')
    print(f'  clearance over pitch {PITCH}: {worst[0] * 100:.1f} cm at {worst[1]} deg (vertex {worst[2]}); '
          f'housing half width {side:.3f} m vs cheeks at {CHEEK_X0} m: gap {(CHEEK_X0 - side) * 100:.1f} cm.')
    mulib.mesh_object('base', parts['base'].bm, mat, model)
    yaw = mulib.empty('yawTransform', model, (0, 0, 0))
    mulib.mesh_object('yoke', parts['yoke'].bm, mat, yaw)
    pitch = mulib.empty('pitchTransform', yaw, (0, 0, PIVOT_Z))
    mulib.mesh_object('housing', parts['housing'].bm, mat, pitch)
    groups = {}
    for g, k in (('capacitors', 'capacitorGlow'), ('vents', 'ventGlow'), ('emitter', 'emitterGlow')):
        e = mulib.empty(g, pitch, (0, 0, 0))
        groups[g] = mulib.mesh_object(k, parts[k].bm, mat, e)
    mulib.empty('fireTransform', pitch, (0, MOUTH_Y + 0.04, MOUTH_Z))
    # Colliders: the base and turntable (static); a box round each cheek (turns); the housing's hull (tilts).
    mulib.hull_collider(model, [Vector((TT_R * math.cos(a), TT_R * math.sin(a), z)) for a in [2 * math.pi * k / 16 for k in range(16)] for z in (BASE_H, TT_TOP)]
                        + [Vector((BASE_R * math.cos(a), BASE_R * math.sin(a), 0)) for a in [2 * math.pi * (k + 0.5) / 8 for k in range(8)]])
    for s in (-1, 1):
        x0, x1 = sorted((s * CHEEK_X0, s * (CHEEK_X1 + 0.12)))
        mulib.box_collider(yaw, (x0, -0.85, TT_TOP), (x1, 0.8, PIVOT_Z + 0.32), 'collider')
    mulib.hull_collider(pitch, [c for c in hverts if abs(c.x) <= HALF_W + 0.03])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        def glowing(m, colour):
            nt = m.node_tree; bsdf = nt.nodes['Principled BSDF']
            te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
            mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
            mix.inputs[2].default_value = (*colour, 1)
            nt.links.new(te.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
            return bsdf
        em = mat.copy(); groups['emitter'].data.materials[0] = em
        bs = [glowing(mat, GLOW), glowing(em, EMIT)]
        def pose(p, on=True):
            def f():
                pitch.rotation_euler = (math.radians(p), 0, 0)
                for x in bs: x.inputs['Emission Strength'].default_value = 1.6 if on else 0.0
            return f
        aim = (0, 1.0, 1.5)
        mulib.render_previews(o['preview'], [
            ('laser-side.png', (15.5, 1.0, 2.0), pose(0), aim),
            ('laser-three-quarter.png', (9.5, 11.5, 5.0), pose(0), aim),
            ('laser-three-quarter-off.png', (9.5, 11.5, 5.0), pose(0, False), aim),
            ('laser-pitch45.png', (11.0, 9.0, 4.5), pose(45), (0, 1.0, 2.6)),
            ('laser-rear.png', (-7.5, -10.0, 6.5), pose(0), aim),
            ('laser-pitch70-side.png', (14.0, 0.5, 2.5), pose(70), (0, 0.5, 2.5)),
        ])


main()
