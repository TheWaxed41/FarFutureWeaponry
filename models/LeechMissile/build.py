"""Telemetry Leech Missile: a faceted JASSM-style stealth cruise missile (3.6 m long, 0.5 m wide) whose nose turns round
into a lamprey's mouth, made as a machine: a ribbed metal collar for a lip, a cupped disc of machined gunmetal (grooved
rings, panel seams, glowing cyan circuit rings) lined with four rings of steel electrode teeth raked inwards, their
tips glowing, and in the throat a small dish antenna with a glowing feed. Blue sparks jump between the teeth
(ModuleFFWSparkGap, between the "sparkPoints" empties at the tooth tips). Dark grey-green body with darker mottling
and a sheen; seven glowing gill pores down each side behind the head; swept wings low on the body, a ventral tail
fin, a small jet nozzle. The glow (the circuits, tooth tips, feed, gills, a Wi-Fi mark on each side) is driven by
ModuleFFWArmGlow.

Run with tools/model.py LeechMissile. Writes model.mu, LeechMissile.png (+_NRM, _Emissive).

Axes (Blender): +Y forward, +Z up (the rail, on the flat top). Texture (2048 x 2048): v 0-0.5 the body (u along it,
v round it from the top), v 0.75-1 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from mathutils import Vector

import mulib
from mulib import P, revolve, cap, fin, tube

WB, WT, ZB, ZT, CH = 0.25, 0.15, -0.15, 0.17, 0.04     # the section: bottom and top half-widths, bottom, top, chamfer
Y_TAIL, Y_TAPER = -1.9, -1.5             # the tail taper starts
Y_HEAD0, Y_HEAD1 = 0.8, 1.5              # the body turns round into the head
RM = 0.17                                # the head's radius
Y_RIM, R_RIM = 1.665, 0.165              # the mouth's rim
Y_DISC, R_THROAT = 1.63, 0.07            # the cupped disc, down to the throat
Y_THROAT = 1.42
Y_DISH = 1.47
GILLS = [0.42 + 0.075 * k for k in range(7)]
Y_TEX0, L_TEX = -2.0, 3.8
N = 64                                   # points round the section
SW = {'skin': 0, 'disc': 1, 'tooth': 2, 'inside': 3, 'metal': 4, 'glow': 5, 'fin': 6, 'dark': 7}
SKIN = np.array([0.13, 0.15, 0.14]); CYAN = np.array([0.35, 0.85, 1.0])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), (y - Y_TAIL) / 3.6)


def polygon():
    """The body's section: a trapezoid (flat bottom, sloped sides, flat top), corners chamfered."""
    c = CH
    return [(WB - c, ZB), (WB, ZB + c), (WT + c * 0.4, ZT - c), (WT - c, ZT), (-WT + c, ZT), (-WT - c * 0.4, ZT - c), (-WB, ZB + c), (-WB + c, ZB)]


POLY = polygon()


def ray_hit(th):
    """Where a ray from the axis at angle th (from +X towards +Z) leaves the section."""
    d = (math.cos(th), math.sin(th))
    best = None
    for i in range(len(POLY)):
        (x1, z1), (x2, z2) = POLY[i], POLY[(i + 1) % len(POLY)]
        ex, ez = x2 - x1, z2 - z1
        den = d[0] * ez - d[1] * ex
        if abs(den) < 1e-12: continue
        t = (x1 * ez - z1 * ex) / den
        u = (x1 * d[1] - z1 * d[0]) / den
        if t > 0 and -1e-9 <= u <= 1 + 1e-9 and (best is None or t < best): best = t
    return best


THETAS = [2 * math.pi * j / N for j in range(N)]
BODY = [ray_hit(t) for t in THETAS]


def smooth(t): t = min(1, max(0, t)); return t * t * (3 - 2 * t)


def section(y):
    """The section's distance from the axis at each angle: the body, shrinking at the tail, turning round at the head."""
    if y < Y_TAPER:
        s = 1 - 0.45 * ((Y_TAPER - y) / (Y_TAPER - Y_TAIL)) ** 1.5
        return [r * s for r in BODY]
    t = smooth((y - Y_HEAD0) / (Y_HEAD1 - Y_HEAD0))
    return [r * (1 - t) + RM * t for r in BODY]


def loft(b, ys, smooth_shade):
    """Bands through the sections at ys (faces outward), UVs as revolve's."""
    rings = [[b.v(P(y, r, th)) for r, th in zip(section(y), THETAS)] for y in ys]
    for i in range(len(ys) - 1):
        for j in range(N):
            j2 = (j + 1) % N
            a0 = (THETAS[j] - math.pi / 2) % (2 * math.pi); a1 = a0 + 2 * math.pi / N
            b.face([rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]],
                   [body_uv(ys[i], a0), body_uv(ys[i + 1], a0), body_uv(ys[i + 1], a1), body_uv(ys[i], a1)], smooth_shade)
    return rings

# ---------------------------------------------------------------- texture

def texture(out):
    S = 2048
    alb = np.zeros((S, S, 3), np.float32); gl = np.zeros((S, S), np.float32); hg = np.zeros((S, S), np.float32); em = np.zeros((S, S, 3), np.float32)
    perim = sum(math.dist(POLY[i], POLY[(i + 1) % len(POLY)]) for i in range(len(POLY)))
    px_u, px_v = S / L_TEX, 0.47 * S / perim          # (roughly: v goes round by angle, not by length)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * S))
    def row(a): return int(round((0.01 + a / (2 * math.pi) * 0.47) * S))
    body = alb[:1024]; bh = hg[:1024]; be = em[:1024]
    # Skin: dark grey-green, mottled darker (blotches of two sizes), a wet sheen.
    m1 = mulib.value_noise(1024, S, 18, 51); m2 = mulib.value_noise(1024, S, 55, 52)
    blot = np.clip((m1 * 0.65 + m2 * 0.35 - 0.5) * 4, 0, 1)
    body[:] = SKIN * (1 - 0.45 * blot)[..., None] + np.array([0.02, 0.035, 0.02]) * blot[..., None]
    gl[:1024] = 0.7
    bh += (m2 - 0.5) * 1.5
    # Panel lines (it's still a missile under the skin).
    for y in (-1.5, -0.9, -0.1, 0.8):
        c = col(y); bh[:, c - 1:c + 2] -= 2.5; body[:, c - 1:c + 2] *= 0.55
    yy, xx = np.mgrid[0:1024, 0:S]
    # Seven gill pores on each side: dark holes with a glowing ring inside.
    for a in (math.pi / 2, 3 * math.pi / 2):
        for y in GILLS:
            d = np.sqrt(((xx - col(y)) / px_u) ** 2 + ((yy - row(a)) / px_v) ** 2)
            hole = d < 0.03; ring = (d < 0.024) & (d > 0.012)
            body[hole] = (0.02, 0.02, 0.025); bh[d < 0.036] -= 3 * np.clip(1 - d[d < 0.036] / 0.036, 0, 1)
            body[ring] = CYAN * 0.6; be[ring] = CYAN
    # The name, and a Wi-Fi mark (glowing) in front of it, on each side. (+X is 3/2 pi from the top: there u runs
    # forward and v up; on -X both run the other way, so its text is turned half round.)
    cu, cv = 0.014 * px_u, 0.012 * px_v
    for a, flip in ((3 * math.pi / 2, False), (math.pi / 2, True)):
        s = 1 if not flip else -1
        mulib.stencil(body, "TELEMETRY LEECH", col(-1.4), row(a) + s * 0.01 * px_v, cu, cv, (0.42, 0.46, 0.44), flip)
        mulib.stencil(body, "BOBRIGH WEAPONRY", col(-1.4), row(a) - s * 0.07 * px_v, cu * 0.5, cv * 0.5, (0.32, 0.35, 0.34), flip)
        cx, cy = col(0.0), row(a) - s * 0.035 * px_v
        du, dv = (xx - cx) / px_u, s * (yy - cy) / px_v          # (dv up the side, either way round)
        if flip: du = -du
        rr = np.sqrt(du * du + dv * dv); ang = np.degrees(np.arctan2(du, dv))
        mark = (rr < 0.012) | ((np.abs(ang) < 45) & ((np.abs(rr - 0.035) < 0.007) | (np.abs(rr - 0.062) < 0.007) | (np.abs(rr - 0.089) < 0.007)))
        body[mark] = CYAN * 0.5; be[mark] = CYAN
    # Swatches.
    w = S // 8
    for name, c, g in (('skin', SKIN, 0.7), ('disc', (0.17, 0.18, 0.2), 0.75), ('tooth', (0.62, 0.64, 0.66), 0.9), ('inside', (0.03, 0.02, 0.03), 0.2),
                       ('metal', (0.35, 0.36, 0.37), 0.6), ('glow', CYAN, 0.5), ('fin', SKIN * 0.8, 0.6), ('dark', (0.07, 0.07, 0.07), 0.4)):
        k = SW[name]; alb[1536:, k * w:(k + 1) * w] = c; gl[1536:, k * w:(k + 1) * w] = g
    k = SW['glow']; em[1536:, k * w:(k + 1) * w] = CYAN
    # The disc swatch (s round it, t from the rim in to the throat): machined grooves in rings, a panel seam every
    # 15 degrees, and two thin glowing circuit rings joined by short radial traces.
    k = SW['disc']; c0 = k * w
    tt = (np.arange(512) / 2048 - 0.02) / 0.21                       # (rows 1536.. back to t, as sw() maps it)
    ss = ((np.arange(w) / w) - 0.1) / 0.8
    T, Sg = np.meshgrid(tt, ss, indexing='ij')
    disc = alb[1536:, c0:c0 + w]; dh = hg[1536:, c0:c0 + w]; de = em[1536:, c0:c0 + w]
    groove = (np.abs(((T * 14) % 1) - 0.5) > 0.44)
    disc[groove] *= 0.55; dh[groove] -= 1.5
    seam = np.abs(((Sg * 24) % 1) - 0.5) > 0.47
    disc[seam] *= 0.45; dh[seam] -= 2
    circuit = (np.abs(T - 0.33) < 0.012) | (np.abs(T - 0.66) < 0.012) | ((T > 0.33) & (T < 0.66) & (np.abs(((Sg * 48) % 1) - 0.5) > 0.46))
    disc[circuit] = CYAN * 0.55; de[circuit] = CYAN
    # The metal swatch (the collar, the nozzle): ribs round it every 360/40 degrees.
    k = SW['metal']; c0 = k * w
    rib = np.abs(((ss[None, :].repeat(512, 0) * 40) % 1) - 0.5) > 0.4
    alb[1536:, c0:c0 + w][rib] *= 0.55; hg[1536:, c0:c0 + w][rib] -= 2
    main = mulib.save_png('LeechMissile', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('LeechMissile_NRM', mulib.normal_map(hg, 0.35), out, data=True)
    glow = mulib.save_png('LeechMissile_Emissive', em, out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def body(b):
    ys = [Y_TAIL + k * (Y_TAPER - Y_TAIL) / 6 for k in range(7)] + [Y_TAPER + k * (Y_HEAD0 - Y_TAPER) / 6 for k in range(1, 7)] + \
         [Y_HEAD0 + k * (Y_HEAD1 - Y_HEAD0) / 14 for k in range(1, 15)]
    i = min(range(len(ys)), key=lambda k: abs(ys[k] - Y_HEAD0))
    rings = loft(b, ys[:i + 1], False)          # (flat facets along the body, smooth where it rounds into the head)
    loft(b, ys[i:], True)
    cap(b, rings[0], (0, Y_TAIL, 0), sw('dark'), Vector((0, -1, 0)))
    # The nozzle.
    revolve(b, [(Y_TAIL - 0.07, 0.068), (Y_TAIL + 0.01, 0.075)], sw_any('metal'), True, seg=32)
    revolve(b, [(Y_TAIL - 0.07, 0.05), (Y_TAIL - 0.07, 0.068)], sw_any('metal'), False, seg=32)
    revolve(b, [(Y_TAIL + 0.02, 0.05), (Y_TAIL - 0.07, 0.05)], sw_any('inside'), True, seg=32)
    cap(b, [b.v(P(Y_TAIL + 0.02, 0.05, 2 * math.pi * j / 32)) for j in range(32)], (0, Y_TAIL + 0.02, 0), sw('inside'), Vector((0, -1, 0)))


def head(b):
    """The lip round the mouth, the cupped disc, the throat; the dish antenna and its feed inside."""
    disc_uv = lambda y, a: sw('disc', a / (2 * math.pi), ((Y_RIM - y) / (Y_RIM - Y_DISC)) ** (1 / 0.8))
    collar = lambda y, a: sw('metal', a / (2 * math.pi), (y - Y_HEAD1) / (Y_RIM - Y_HEAD1))
    revolve(b, [(Y_HEAD1, RM), (Y_HEAD1, RM + 0.004), (1.56, 0.182), (1.615, 0.186), (1.648, 0.18), (Y_RIM, R_RIM)], collar, True, seg=N)
    k = 6
    disc = [(Y_RIM - (Y_RIM - Y_DISC) * (i / k) ** 0.8, R_RIM - (R_RIM - R_THROAT) * i / k) for i in range(k + 1)]
    revolve(b, [(Y_RIM, R_RIM)] + disc[1:], disc_uv, True, seg=N)
    revolve(b, [(Y_DISC, R_THROAT), (Y_DISC - 0.012, R_THROAT - 0.006), (Y_THROAT, R_THROAT - 0.008)], sw_any('inside'), True, seg=N)
    cap(b, [b.v(P(Y_THROAT, R_THROAT - 0.008, 2 * math.pi * j / N)) for j in range(N)], (0, Y_THROAT, 0), sw('inside'), Vector((0, 1, 0)))
    # The dish (its front face, concave forward) on a short mast, the feed out in front of it on three struts.
    rd = R_THROAT - 0.016
    prof = [(Y_DISH + 5 * r * r, r) for r in [rd * (1 - i / 6) for i in range(6)]]
    rings = revolve(b, prof, sw_any('tooth'), True, seg=24)
    cap(b, rings[-1], (0, Y_DISH, 0), sw('tooth'), Vector((0, 1, 0)))
    revolve(b, [(Y_THROAT, 0.012), (Y_DISH + 0.002, 0.012)], sw_any('dark'), True, seg=12)
    y_feed = Y_DISH + 0.075
    tube(b, [Vector((0, Y_DISH, 0)), Vector((0, y_feed, 0))], 0.005, sw('dark'), sides=8)
    r_feed = revolve(b, [(y_feed - 0.012, 0.004), (y_feed - 0.006, 0.011), (y_feed + 0.004, 0.011)], sw_any('glow'), True, seg=16)
    cap(b, r_feed[-1], (0, y_feed + 0.008, 0), sw('glow'), Vector((0, 1, 0)))
    for k3 in range(3):
        th = 2 * math.pi * k3 / 3 + math.pi / 2
        tube(b, [P(Y_DISH + 5 * rd * rd - 0.002, rd - 0.004, th), Vector((0, y_feed - 0.01, 0))], 0.0025, sw('dark'), sides=6)


def disc_at(r):
    """A point's y on the cupped disc, at r from the axis."""
    t = (R_RIM - r) / (R_RIM - R_THROAT)
    return Y_RIM - (Y_RIM - Y_DISC) * max(0, t) ** 0.8


def teeth(b):
    """Four rings of steel electrode teeth on the disc, raked forward and in towards the throat (bigger nearer it),
    their tips glowing. Returns the tips of the inner three rings (where the sparks jump)."""
    up = Vector((0, 1, 0)); tips = []
    for r, n, h, w, off in ((0.088, 12, 0.036, 0.017, 0.0), (0.111, 18, 0.025, 0.012, 0.5), (0.134, 24, 0.017, 0.009, 0.25),
                            (0.153, 30, 0.011, 0.0065, 0.75)):
        for k in range(n):
            th = 2 * math.pi * (k + off) / n
            radial = Vector((math.cos(th), 0, math.sin(th))); tang = Vector((-math.sin(th), 0, math.cos(th)))
            base = Vector((0, disc_at(r) - 0.002, 0)) + radial * r
            apex = base + (up * 0.8 - radial * 0.6).normalized() * h
            corners = [base + radial * (w / 2) + tang * (w / 2), base + tang * (w / 2) - radial * (w / 2),
                       base - radial * (w / 2) - tang * (w / 2), base - tang * (w / 2) + radial * (w / 2)]
            centre = (base + apex) / 2
            mid = base + (apex - base) * 0.65            # (steel to here, then the glowing tip)
            for i in range(4):
                c1, c2 = corners[i], corners[(i + 1) % 4]
                m1, m2 = c1 + (apex - c1) * 0.65, c2 + (apex - c2) * 0.65
                b.face([b.v(p) for p in (c1, c2, m2, m1)], [sw('tooth', 0.2, 0.2), sw('tooth', 0.8, 0.2), sw('tooth', 0.8, 0.8), sw('tooth', 0.2, 0.8)],
                       False, (c1 + c2 + m1 + m2) / 4 - centre)
                b.face([b.v(p) for p in (m1, m2, apex)], [sw('glow', 0.3, 0.3), sw('glow', 0.7, 0.3), sw('glow', 0.5, 0.7)], False,
                       (m1 + m2 + apex) / 3 - mid)
            if r < 0.15: tips.append(apex)
    return tips


def bottom_r(y):
    """How far below the axis the body's bottom is, at y."""
    return -min(r * math.sin(th) for r, th in zip(section(y), THETAS))


def side_r(y, z):
    """How far out the body's side is at height z, at y (the section's right half)."""
    pts = [(r * math.cos(th), r * math.sin(th)) for r, th in zip(section(y), THETAS) if math.cos(th) > 0]
    pts.sort(key=lambda p: p[1])
    for (x1, z1), (x2, z2) in zip(pts, pts[1:]):
        if z1 <= z <= z2: return x1 + (x2 - x1) * (z - z1) / max(1e-9, z2 - z1)
    return pts[0][0]


def fins(b):
    side = lambda y, r: sw('fin', (y + 2) / 2, r / 0.7)
    zw = -0.1                                   # the wings' plane
    for th in (0.0, math.pi):
        root = [(y, side_r(y, zw) - 0.006) for y in (-0.6, -0.35, -0.1)]
        fin(b, th, root, [(-0.3, 0.68), (-0.48, 0.68)], 0.022, side, sw('dark'), 0, zw)
    root = [(y, bottom_r(y) - 0.005) for y in (Y_TAIL + 0.03, -1.8, -1.7, -1.6, -1.45)]
    fin(b, -math.pi / 2, root, [(-1.66, 0.42), (-1.82, 0.42)], 0.018, side, sw('dark'))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('LeechMissile', tex, nrm, glow, spec=0.6, shininess=0.55)
    model = mulib.root('model')
    b = mulib.Builder(); body(b); head(b); tips = teeth(b); fins(b)
    print(f'Leech missile: {b.tris()} triangles.')
    mulib.mesh_object('LeechMissile', b.bm, mat, model)
    sparks = mulib.empty('sparkPoints', model, (0, 0, 0))
    for p in tips: mulib.empty('sparkPoint', sparks, p)
    for name in ('boostTransform', 'exhaustTransform'):
        mulib.empty(name, model, (0, Y_TAIL - 0.06, 0), (math.radians(90), 0, 0))
    pts = [P(y, r + 0.002, th) for y in [Y_TAIL + k * (Y_RIM - Y_TAIL) / 16 for k in range(17)]
           for r, th in list(zip(section(min(y, Y_HEAD1)), THETAS))[::4]]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 2.0
        mulib.render_previews(o['preview'], [
            ('leech-side.png', (9.5, 0.0, 2.0), None, (0, 0, 0)),
            ('leech-mouth.png', (0.35, 2.45, 0.25), None, (0, 1.6, 0)),
            ('leech-head.png', (1.1, 2.3, 0.6), None, (0, 1.0, 0)),
            ('leech-rear.png', (-2.2, -3.8, 1.2), None, (0, -1.0, 0)),
        ])


main()
