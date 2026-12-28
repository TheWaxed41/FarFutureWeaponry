"""Tachyon Bomb: a plain Mk82-shaped bomb (after BDArmory's, 2.3 m long, 0.34 m across) in matte black with green bands
and fins, and a big brass twin-bell alarm clock on a saddle strapped to its side: a glowing green dial whose hands move
(ModuleFFWClock: they keep time on the rail, then run faster and faster once it's dropped), and red, blue and yellow
wires running from the clock into an open panel in the casing.

Run with tools/model.py TachyonBomb. Axes (Blender): +Y forward, +Z up (the rail); the clock is on the +X side.
Texture (2048 x 2048): v 0-0.5 the body, v 0.5-0.75 the dial (a square at the left), v 0.75-1 swatches.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from mathutils import Vector, Matrix

import mulib
from mulib import P, revolve, cap, fin, box, tube, bezier

R = 0.17
Y_TIP, Y_NOSE, Y_BOAT, Y_TAIL = 1.15, 0.45, -0.45, -1.1
Y_TEX0, L_TEX = -1.2, 2.4
CLOCK_Y, CLOCK_R, CLOCK_D = 0.05, 0.13, 0.07     # the clock: where along the bomb, its radius, its depth
CLOCK_X = R + 0.04 + CLOCK_D / 2                 # its middle, out from the bomb's axis (+X side)
SEG = 40
SW = {'black': 0, 'green': 1, 'metal': 2, 'brass': 3, 'red': 4, 'blue': 5, 'yellow': 6, 'inside': 7, 'tachyon': 8, 'anti': 9}
BLACK = np.array([0.05, 0.05, 0.055]); GREEN = np.array([0.15, 0.72, 0.25])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 10, 0.77 + 0.21 * min(1, max(0, t)))
def dial_uv(x, y): return (0.01 + 0.115 * (x + 1) / 2, 0.51 + 0.23 * (y + 1) / 2)     # (x, y in -1..1 on the face)


def r_at(y):
    if y > Y_NOSE:
        s = (y - Y_NOSE) / (Y_TIP - Y_NOSE)
        return max(0.02, R * (1 - s * s) ** 0.6)
    if y >= Y_BOAT: return R
    s = (y - Y_BOAT) / (Y_TAIL - Y_BOAT)
    return R - (R - 0.075) * s


def texture(out):
    N = 2048
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32); em = np.zeros((N, N, 3), np.float32)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    body = alb[:1024]; body[:] = BLACK; gl[:1024] = 0.25
    for a, b in ((0.6, 0.66), (0.3, 0.34), (-0.4, -0.34)): body[:, col(a):col(b)] = GREEN
    for y in (Y_NOSE, Y_BOAT, -0.1): c = col(y); hg[:1024, c - 1:c + 2] -= 2; body[:, c - 1:c + 2] *= 0.6
    body *= (0.9 + 0.2 * mulib.value_noise(1024, N, 30, 7))[..., None]
    # The dial: a square in the band v 0.5-0.75 (rows 1024-1535) at the left: dark green, glowing marks.
    s0, s1 = 1024 + 20, 1024 + 20 + 471
    c0, c1 = 20, 20 + 235
    dial = alb[s0:s1, c0:c1]; de = em[s0:s1, c0:c1]
    hh, ww = dial.shape[:2]
    yy, xx = np.mgrid[0:hh, 0:ww]
    fx, fy = (xx + 0.5) / ww * 2 - 1, (yy + 0.5) / hh * 2 - 1
    r = np.sqrt(fx * fx + fy * fy); ang = np.arctan2(fx, fy)        # (0 at twelve, clockwise)
    dial[:] = (0.06, 0.2, 0.08); de[:] = (0.05, 0.25, 0.08)
    ticks = (np.abs(((ang / (2 * math.pi) * 60) + 0.5) % 1 - 0.5) < 0.12) & (r > 0.8) & (r < 0.9)
    hours = (np.abs(((ang / (2 * math.pi) * 12) + 0.5) % 1 - 0.5) < 0.06) & (r > 0.68) & (r < 0.9)
    for m in (ticks, hours):
        dial[m] = (0.6, 1.0, 0.6); de[m] = (0.5, 1.0, 0.5)
    ring = (r > 0.93) & (r < 1.0)
    dial[ring] = (0.1, 0.4, 0.15); de[ring] = (0.1, 0.5, 0.15)
    w = N // 10
    for name, c, g in (('black', BLACK, 0.25), ('green', GREEN, 0.4), ('metal', (0.6, 0.6, 0.62), 0.7), ('brass', (0.62, 0.5, 0.22), 0.6),
                       ('red', (0.75, 0.08, 0.06), 0.4), ('blue', (0.1, 0.25, 0.8), 0.4), ('yellow', (0.85, 0.75, 0.1), 0.4), ('inside', (0.03, 0.03, 0.03), 0.1),
                       ('tachyon', (0.35, 1.0, 0.5), 0.9), ('anti', (1.0, 0.3, 0.85), 0.9)):
        k = SW[name]; alb[1536:, k * w:(k + 1) * w] = c; gl[1536:, k * w:(k + 1) * w] = g
    k = SW['green']; em[1536:, k * w:(k + 1) * w] = GREEN * 0.4      # (the green bands glow faintly; the dial most)
    # (its light is green, 80 255 120: the anti-tachyons' magenta is made up for that)
    k = SW['tachyon']; em[1536:, k * w:(k + 1) * w] = (0.6, 1.0, 0.7)
    k = SW['anti']; em[1536:, k * w:(k + 1) * w] = (1.0, 0.03, 0.6)
    main = mulib.save_png('TachyonBomb', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('TachyonBomb_NRM', mulib.normal_map(hg, 0.3), out, data=True)
    glow = mulib.save_png('TachyonBomb_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow


def body(b):
    ys = [Y_TAIL + (Y_BOAT - Y_TAIL) * k / 6 for k in range(6)] + [Y_BOAT + (Y_NOSE - Y_BOAT) * k / 8 for k in range(8)] + \
         [Y_NOSE + (Y_TIP - 0.01 - Y_NOSE) * k / 14 for k in range(15)]
    rings = revolve(b, [(y, r_at(y)) for y in ys], body_uv, True, seg=SEG)
    cap(b, rings[0], (0, Y_TAIL, 0), sw('metal'), Vector((0, -1, 0)))
    cap(b, rings[-1], (0, Y_TIP, 0), sw('black'), Vector((0, 1, 0)))
    root = [(y, r_at(y) - 0.005) for y in [Y_TAIL + 0.02 + (-0.6 - Y_TAIL - 0.02) * k / 6 for k in range(7)]]
    for k in range(4):
        fin(b, math.radians(45 + 90 * k), root, [(-0.85, 0.3), (-1.13, 0.3)], 0.012, lambda y, r: sw('green', (y + 1.2) * 1.5, r * 3), sw('green'))
    for y in (-0.25, 0.35): box(b, (0, y, R + 0.012), (0.05, 0.05, 0.03), sw('metal'))
    panel(b)


def moved(b, build, matrix):
    """Build something into b (around the origin), then turn and move just what was added."""
    b.bm.verts.ensure_lookup_table()
    n0 = len(b.bm.verts)
    build()
    b.bm.verts.ensure_lookup_table()
    for v in b.bm.verts[n0:]: v.co = matrix @ v.co


def clock(b):
    """
    The alarm clock on the +X side, built in the clock's own frame (local +Y out of its face, +Z up, then turned so +Y
    is the world's +X): a brass case with a domed back and a raised bezel round the dial; two brass bells on posts at
    the top with the hammer between them and a carrying handle behind; two feet at the bottom. It sits on a dark
    saddle block strapped to the bomb with two metal bands.
    """
    cx, cy, cz = CLOCK_X, CLOCK_Y, 0.0
    place = Matrix.Translation((cx, cy, cz)) @ Matrix.Rotation(math.radians(-90), 4, 'Z')    # (local +Y -> +X)
    D2, CR = CLOCK_D / 2, CLOCK_R
    brass = lambda y, a: sw('brass', a / 6.3, 0.5)

    def case():
        back = [(-D2 - 0.012, 0.025), (-D2 - 0.011, CR * 0.55), (-D2 - 0.007, CR * 0.85), (-D2 - 0.002, CR * 0.97), (-D2, CR)]
        rings = revolve(b, back, brass, True, seg=40)
        cap(b, rings[0], (0, -D2 - 0.0122, 0), sw('brass'), Vector((0, -1, 0)))
        revolve(b, [(-D2, CR), (D2, CR)], brass, True, seg=40)                                   # the side
        # The bezel: out, forward, a rounded front edge, in, and back down to the dial (its inner wall faces the axis).
        revolve(b, [(D2, CR), (D2, CR + 0.01), (D2 + 0.01, CR + 0.01), (D2 + 0.015, CR + 0.004), (D2 + 0.014, CR - 0.008),
                    (D2 + 0.004, CR - 0.008)], brass, False, seg=40)
        n, fy, fr = 40, D2 + 0.004, CR - 0.008
        ring = [b.v(P(fy, fr, 2 * math.pi * j / n)) for j in range(n)]
        c = b.v((0, fy, 0))
        # (seen from +X after the turn, local -x is the viewer's right and local z is up)
        duv = lambda v: dial_uv(-v.co.x / fr, v.co.z / fr)
        for j in range(n):
            b.face([c, ring[j], ring[(j + 1) % n]], [duv(c), duv(ring[j]), duv(ring[(j + 1) % n])], False, Vector((0, 1, 0)))

    def bell():
        # Along local Y: the open rim at 0, the dome at +0.044 (closed both ends).
        rings = revolve(b, [(0, 0.04), (0.006, 0.041), (0.02, 0.037), (0.034, 0.026), (0.042, 0.01), (0.044, 0.002)], brass, True, seg=20)
        cap(b, rings[0], (0, 0, 0), sw('brass'), Vector((0, -1, 0)))
        cap(b, rings[-1], (0, 0.0442, 0), sw('brass'), Vector((0, 1, 0)))

    def round_bits():
        for s in (-1, 1):
            a = math.radians(s * 38)
            d = Vector((math.sin(a), 0, math.cos(a)))
            box(b, d * (CR + 0.012), (0.012, 0.012, 0.04), sw('metal'), (Vector((0, 1, 0)).cross(d), Vector((0, 1, 0)), d))    # bell post
            moved(b, bell, Matrix.Translation(d * (CR + 0.016)) @ Matrix.Rotation(a, 4, 'Y') @ Matrix.Rotation(math.radians(90), 4, 'X'))   # (+Y -> +Z -> d)
            f = math.radians(180 + s * 40)
            e = Vector((math.sin(f), 0, math.cos(f)))
            box(b, e * (CR + 0.012), (0.028, 0.04, 0.03), sw('brass'), (Vector((0, 1, 0)).cross(e), Vector((0, 1, 0)), e))   # foot
        box(b, (0, 0, CR + 0.02), (0.008, 0.008, 0.05), sw('metal'))          # the hammer's arm
        box(b, (0, 0, CR + 0.047), (0.022, 0.014, 0.014), sw('metal'))         # its head, between the bells
        # The carrying handle: an arch over the top, behind the bells.
        arch = [Vector((0.08 * math.sin(t), -D2 + 0.012, CR - 0.03 + 0.08 * math.cos(t))) for t in [math.radians(-100 + 200 * k / 14) for k in range(15)]]
        tube(b, arch, 0.006, sw('brass'), 6)
    moved(b, case, place)
    moved(b, round_bits, place)
    # The saddle it sits on, and two bands round the bomb holding it (each wraps the saddle too).
    back = cx - CLOCK_D / 2 - 0.011
    x0 = R - 0.03
    box(b, ((x0 + back) / 2, cy, 0), (back - x0, 0.13, 0.15), sw('metal'))
    for dy in (-0.04, 0.04):
        y = cy + dy
        revolve(b, [(y - 0.012, R - 0.002), (y - 0.012, R + 0.004), (y + 0.012, R + 0.004), (y + 0.012, R - 0.002)],
                lambda yy, a: sw('metal', a / 6.3, 0.5), False, seg=SEG)        # (closed edges)
        box(b, ((x0 + back) / 2 + 0.002, y, 0), (back - x0 + 0.004, 0.024, 0.158), sw('metal'))


def panel(b):
    """The open panel where the wires go in: a dark curved inset in the casing, framed with a raised metal rim."""
    y0, y1 = -0.4, -0.24
    t0, t1 = math.asin(-0.1 / R), math.asin(0.04 / R)
    ny, nt = 4, 6
    grid = [[b.v(P(y0 + (y1 - y0) * i / ny, R + 0.0015, t0 + (t1 - t0) * j / nt)) for j in range(nt + 1)] for i in range(ny + 1)]
    for i in range(ny):
        for j in range(nt):
            q = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
            b.face(q, [sw('inside')] * 4, False, sum((v.co for v in q), Vector()) / 4 * Vector((1, 0, 1)))
    rr = R + 0.004
    for t in (t0, t1):
        tube(b, [P(y0 - 0.006, rr, t), P(y1 + 0.006, rr, t)], 0.006, sw('metal'), 6)
    for y in (y0, y1):
        tube(b, [P(y, rr, t0 + (t1 - t0) * j / nt) for j in range(nt + 1)], 0.006, sw('metal'), 6)


def wires(b):
    start = Vector((CLOCK_X - 0.02, CLOCK_Y - 0.03, -CLOCK_R + 0.02))
    for k, colour in enumerate(('red', 'blue', 'yellow')):
        off = Vector((0.012 * (k - 1), 0.015 * (k - 1), 0))
        a = start + off
        z = -0.03 + 0.02 * (k - 1)
        d = Vector((math.sqrt(R * R - z * z) - 0.002, -0.3 + 0.03 * (k - 1), z))      # (into the panel's surface)
        pts = bezier(a, a + Vector((0.08, -0.05, -0.12)), d + Vector((0.12, 0.08, -0.05)), d, 14)
        tube(b, pts, 0.008, sw(colour), 6)


def tubes(b):
    """The two glass tubes on the -X side (tachyons green, anti-tachyons magenta), capped, in a cradle of two metal bands."""
    x, r = -(R + 0.036), 0.03
    for z, name in ((0.036, 'tachyon'), (-0.036, 'anti')):
        def along(yr, swatch):
            rings = revolve(b, yr, lambda y, a: sw(swatch, a / 6.3, 0.5), True, seg=16)
            cap(b, rings[0], (0, yr[0][0], 0), sw(swatch), Vector((0, -1, 0)))
            cap(b, rings[-1], (0, yr[-1][0], 0), sw(swatch), Vector((0, 1, 0)))
        at = Matrix.Translation((x, 0.05, z))
        moved(b, lambda: along([(-0.2, r - 0.004), (0.2, r - 0.004)], name), at)
        for s in (-1, 1):
            ends = sorted([(s * 0.18, r), (s * 0.225, r)]) + []
            y0, y1 = ends[0][0], ends[1][0]
            moved(b, lambda: along([(y0, r - 0.003), (y0 + 0.003, r), (y1 - 0.003, r), (y1, r - 0.003)], 'brass'), at)
    for y in (-0.06, 0.16):
        box(b, (-(R + 0.012), y, 0), (0.06, 0.03, 0.155), sw('metal'))


def hands(model, mat):
    """The hands, each its own object (ModuleFFWClock turns them round their +Z): built pointing at twelve along their
    +Y, flat in their XY plane, then turned so their +Z is the face's normal (+X) and twelve is up (+Z)."""
    face_x = CLOCK_X + CLOCK_D / 2 + 0.006
    lx, ly, lz = Vector((0, 1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))      # (right-handed: lx = ly x lz)
    rot = Matrix((lx, ly, lz)).transposed().to_euler()
    for name, length, width, swatch, z in (('hourHand', 0.07, 0.014, 'green', 0.002), ('minuteHand', 0.105, 0.01, 'green', 0.006),
                                           ('secondHand', 0.11, 0.004, 'red', 0.01)):
        hb = mulib.Builder()
        pts = [Vector((-width / 2, -0.015, 0)), Vector((width / 2, -0.015, 0)), Vector((width / 2, length, 0)), Vector((-width / 2, length, 0))]
        top = [hb.v(p + Vector((0, 0, 0.003))) for p in pts]; bot = [hb.v(p) for p in pts]
        hb.face(top, [sw(swatch)] * 4, False, Vector((0, 0, 1)))
        mid = Vector((0, (length - 0.015) / 2, 0))
        for i in range(4):
            hb.face([bot[i], bot[(i + 1) % 4], top[(i + 1) % 4], top[i]], [sw(swatch)] * 4, False, (pts[i] + pts[(i + 1) % 4]) / 2 - mid)
        ob = mulib.mesh_object(name, hb.bm, mat, model)
        ob.location = (face_x + z, CLOCK_Y, 0.0)
        ob.rotation_euler = rot


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('TachyonBomb', tex, nrm, glow, spec=0.4, shininess=0.4)
    model = mulib.root('model')
    b = mulib.Builder(); body(b); clock(b); wires(b); tubes(b)
    print(f'Tachyon bomb: {b.tris()} triangles.')
    mulib.mesh_object('TachyonBomb', b.bm, mat, model)
    hands(model, mat)
    pts = [P(y, r_at(y) + 0.005, 2 * math.pi * j / 10) for y in [Y_TAIL + k * (Y_TIP - Y_TAIL) / 12 for k in range(13)] for j in range(10)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        def g(k): return lambda: bsdf.inputs['Emission Strength'].__setattr__('default_value', k)
        mulib.render_previews(o['preview'], [('tachyon-side.png', (2.4, 0.6, 0.6), g(1.5), (0, 0, 0)),
                                             ('tachyon-clock.png', (0.9, 0.25, 0.25), g(1.5), (CLOCK_X, CLOCK_Y, 0)),
                                             ('tachyon-clock-above.png', (0.75, -0.35, 0.55), g(1.5), (CLOCK_X, CLOCK_Y, 0.05)),
                                             ('tachyon-tubes.png', (-1.1, 0.5, 0.35), g(1.5), (-R, 0.05, 0)),
                                             ('tachyon-tail.png', (1.2, -2.2, 0.6), g(1), (0, -0.6, 0))])


main()
