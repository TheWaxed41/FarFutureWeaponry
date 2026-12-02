"""Chronos Rust-Dart: a Starstreak-style hypervelocity dart (2.5 m long, 0.12 m across) in dark gunmetal with a tungsten
needle tip, brass collars and thin green bands. Its middle is an hourglass: two brass end plates held apart by three
turned brass posts, a glass hourglass between them, and glowing green tachyon sand inside. The sand runs from the
front bulb into the back one while the dart flies (ModuleFFWHourglass scales "sandTop" down towards the neck and
"sandBottom" up from the back plate, and shows the thin "sandStream" between them).

Run with tools/model.py ChronosDart. Writes model.mu, ChronosDart.png (+_NRM), ChronosSand.png (+_NRM, _Emissive) and
ChronosGlass.png.

Axes (Blender): +Y forward, +Z up (the rail). Body texture (1024 x 1024): v 0-0.5 the body (u along it, v round it
from the top), v 0.75-1 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from mathutils import Vector

import mulib
from mulib import P, revolve, cap, fin, tube

R = 0.06
Y_TAIL, Y_TIP = -1.25, 1.25
Y_OGIVE, Y_NEEDLE = 0.55, 1.05          # the taper to the needle starts / the tungsten needle starts
R_NEEDLE = 0.012
HG_Y0, HG_Y1 = -0.12, 0.22              # the hourglass: the back plate's face .. the front plate's face
PLATE = 0.03                            # the plates' thickness
R_PLATE = 0.068
HG_MID = (HG_Y0 + HG_Y1) / 2            # the neck
HG_HALF = (HG_Y1 - HG_Y0) / 2
HG_MAX, HG_NECK = 0.05, 0.007
POST_R = 0.058                          # the posts' distance from the axis
POSTS = [math.radians(a) for a in (30, 150, 270)]      # (none on top, under the rail)
Y_TEX0, L_TEX = -1.3, 2.6
SEG = 40
SW = {'gun': 0, 'brass': 1, 'tungsten': 2, 'dark': 3, 'green': 4, 'fin': 5, 'inside': 6, 'cream': 7}
GUN = np.array([0.17, 0.18, 0.2]); BRASS = np.array([0.72, 0.53, 0.2]); GREEN = np.array([0.2, 0.8, 0.3])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), (y - Y_TAIL) / (Y_TIP - Y_TAIL))


def bulb_r(y):
    """The hourglass glass: narrow at the neck, full in each bulb, rounding in to the plates."""
    s = min(1.0, abs(y - HG_MID) / HG_HALF)
    if s <= 0.75:
        return HG_NECK + (HG_MAX - HG_NECK) * math.sin(s / 0.75 * math.pi / 2) ** 1.3
    return HG_MAX - 0.012 * ((s - 0.75) / 0.25) ** 2


def r_at(y):
    if y >= Y_NEEDLE: return R_NEEDLE * max(0.0, (Y_TIP - y) / (Y_TIP - Y_NEEDLE))
    if y >= Y_OGIVE:
        t = (y - Y_OGIVE) / (Y_NEEDLE - Y_OGIVE)
        return R_NEEDLE + (R - R_NEEDLE) * (1 - t * t) ** 0.75
    return R

# ---------------------------------------------------------------- textures

def body_texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32)
    px_u, px_v = N / L_TEX, 0.47 * N / (2 * math.pi * R)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    def row(a): return int(round((0.01 + a / (2 * math.pi) * 0.47) * N))      # (a: the angle from the top)
    body = alb[:512]; body[:] = GUN; gl[:512] = 0.55
    # Brushed metal: fine streaks along the dart.
    streak = mulib.value_noise(512, N, 6, 3)[:, :1]
    body *= (0.9 + 0.15 * streak + 0.06 * mulib.value_noise(512, N, 60, 4))[..., None]
    # Thin green bands, a brass band behind the needle, section joints.
    for a, b in ((-0.33, -0.31), (-0.28, -0.27), (0.33, 0.345), (0.36, 0.365)): body[:, col(a):col(b)] = GREEN
    body[:, col(0.9):col(0.96)] = BRASS
    for y in (-0.95, -0.6, 0.45, Y_OGIVE): c = col(y); hg[:512, c - 1:c + 2] -= 2; body[:, c - 1:c + 2] *= 0.6
    # The name on each side, and a small warning under it. (+X is 3/2 pi from the top: there u runs forward and v up;
    # on the -X side both run the other way, so its text is turned half round.)
    cu, cv = 0.011 * px_u, 0.008 * px_v
    for a, flip in ((3 * math.pi / 2, False), (math.pi / 2, True)):
        mulib.stencil(body, "CHRONOS", col(-0.98), row(a) + (cv * 2 if not flip else -cv * 2), cu, cv, (0.85, 0.72, 0.4), flip)
        mulib.stencil(body, "DO NOT WIND", col(-0.98), row(a) - (cv * 7 if not flip else -cv * 7), cu * 0.55, cv * 0.6, GREEN * 0.9, flip)
    # Swatches.
    w = N // 8
    for name, c, g in (('gun', GUN, 0.55), ('brass', BRASS, 0.75), ('tungsten', (0.32, 0.33, 0.35), 0.85), ('dark', (0.05, 0.05, 0.06), 0.3),
                       ('green', GREEN, 0.5), ('fin', GUN * 0.8, 0.45), ('inside', (0.03, 0.03, 0.03), 0.1), ('cream', (0.85, 0.72, 0.4), 0.5)):
        k = SW[name]; alb[768:, k * w:(k + 1) * w] = c; gl[768:, k * w:(k + 1) * w] = g
    main = mulib.save_png('ChronosDart', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('ChronosDart_NRM', mulib.normal_map(hg, 0.3), out, data=True)
    return main, nrm


def sand_texture(out):
    """Glowing green grains."""
    N = 256
    g = mulib.value_noise(N, N, 64, 11); h = mulib.value_noise(N, N, 16, 12)
    tone = (0.6 + 0.4 * g) * (0.8 + 0.2 * h)
    alb = np.dstack([0.25 * tone, 0.95 * tone, 0.35 * tone])
    emi = np.dstack([0.25 * tone, 0.9 * tone ** 2, 0.3 * tone])
    main = mulib.save_png('ChronosSand', alb, out)
    nrm = mulib.save_png('ChronosSand_NRM', mulib.normal_map((g * 3).astype(np.float32), 0.6), out, data=True)
    glow = mulib.save_png('ChronosSand_Emissive', emi, out)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def body(b):
    # The tail: a nozzle (its rim, the wall inside, a dark end), a short chamfer out to the body.
    revolve(b, [(Y_TAIL, 0.032), (Y_TAIL, 0.045)], sw_any('dark'), False, seg=SEG)
    revolve(b, [(Y_TAIL + 0.06, 0.032), (Y_TAIL, 0.032)], sw_any('inside'), True, seg=SEG)
    cap(b, [b.v(P(Y_TAIL + 0.06, 0.032, 2 * math.pi * j / SEG)) for j in range(SEG)], (0, Y_TAIL + 0.06, 0), sw('inside'), Vector((0, -1, 0)))
    ys = [Y_TAIL + 0.04 + k * (HG_Y0 - PLATE - Y_TAIL - 0.04) / 8 for k in range(9)]
    revolve(b, [(Y_TAIL, 0.045)] + [(y, R) for y in ys], body_uv, True, seg=SEG)
    # The plates (brass): out from the body, the rim, in to the glass.
    revolve(b, [(HG_Y0 - PLATE, R), (HG_Y0 - PLATE, R_PLATE), (HG_Y0 - PLATE + 0.004, R_PLATE + 0.004), (HG_Y0 - 0.004, R_PLATE + 0.004),
                (HG_Y0, R_PLATE), (HG_Y0, bulb_r(HG_Y0) - 0.001)], sw_any('brass'), False, seg=SEG)
    revolve(b, [(HG_Y1, bulb_r(HG_Y1) - 0.001), (HG_Y1, R_PLATE), (HG_Y1 + 0.004, R_PLATE + 0.004), (HG_Y1 + PLATE - 0.004, R_PLATE + 0.004),
                (HG_Y1 + PLATE, R_PLATE), (HG_Y1 + PLATE, R)], sw_any('brass'), False, seg=SEG)
    # (behind the glass: the plates' faces, dark, so the bulbs don't show the body's inside)
    for y, out in ((HG_Y0, 1), (HG_Y1, -1)):
        ring = [b.v(P(y, bulb_r(y) - 0.001, 2 * math.pi * j / SEG)) for j in range(SEG)]
        cap(b, ring, (0, y, 0), sw('brass', 0.5, 0.2), Vector((0, out, 0)))
    # The front body, the taper and the needle; a brass collar where the needle starts.
    ys = [HG_Y1 + PLATE + k * (Y_OGIVE - HG_Y1 - PLATE) / 4 for k in range(5)] + [Y_OGIVE + k * (Y_NEEDLE - Y_OGIVE) / 12 for k in range(1, 13)]
    revolve(b, [(y, r_at(y)) for y in ys], body_uv, True, seg=SEG)
    revolve(b, [(Y_NEEDLE - 0.01, r_at(Y_NEEDLE - 0.01)), (Y_NEEDLE - 0.01, R_NEEDLE + 0.006), (Y_NEEDLE + 0.025, R_NEEDLE + 0.006),
                (Y_NEEDLE + 0.025, R_NEEDLE)], sw_any('brass'), False, seg=SEG)
    ys = [Y_NEEDLE + 0.025 + k * (Y_TIP - 0.004 - Y_NEEDLE - 0.025) / 6 for k in range(7)]
    rings = revolve(b, [(y, max(0.0012, r_at(y))) for y in ys], sw_any('tungsten'), True, seg=SEG)
    cap(b, rings[-1], (0, Y_TIP, 0), sw('tungsten'), Vector((0, 1, 0)))


def posts(b):
    """Three turned brass posts between the plates, like an old hourglass's."""
    L = HG_Y1 - HG_Y0
    prof = [(0, 0.0065), (0.02, 0.0065), (0.028, 0.0042), (0.06, 0.0045), (0.5 * L - 0.02, 0.0042), (0.5 * L, 0.0058),
            (0.5 * L + 0.02, 0.0042), (L - 0.06, 0.0045), (L - 0.028, 0.0042), (L - 0.02, 0.0065), (L, 0.0065)]
    for th in POSTS:
        cx, cz = POST_R * math.cos(th), POST_R * math.sin(th)
        revolve(b, [(HG_Y0 + y, r) for y, r in prof], sw_any('brass'), True, cx, cz, seg=10)


def fins(b):
    side = lambda y, r: sw('fin', (y - Y_TAIL) / 0.4, (r - R) / 0.12)
    for k in range(4):
        th = math.radians(45 + 90 * k)
        fin(b, th, [(Y_TAIL + 0.04, R - 0.003), (Y_TAIL + 0.32, R - 0.003)], [(Y_TAIL + 0.2, R + 0.11), (Y_TAIL + 0.05, R + 0.11)],
            0.008, side, sw('brass'))
        fin(b, th, [(0.39, R - 0.002), (0.5, R - 0.002)], [(0.47, R + 0.045), (0.41, R + 0.045)], 0.005, side, sw('brass'))


def glass():
    b = mulib.Builder()
    ys = [HG_Y0 + k * (HG_Y1 - HG_Y0) / 40 for k in range(41)]
    revolve(b, [(y, bulb_r(y)) for y in ys], lambda y, a: (a / (2 * math.pi), (y - HG_Y0) / (HG_Y1 - HG_Y0)), True, seg=SEG)
    return b


def sand_uv(y, a): return (a / (2 * math.pi), y * 4 % 1)


def sand_top():
    """The sand in the front bulb, from the neck to its level, with a dimple where it drains; its origin at the neck
    (scaled down towards it, it stays inside the glass)."""
    b = mulib.Builder()
    level = 0.62 * HG_HALF
    ys = [0.004 + k * (level - 0.004) / 14 for k in range(15)]
    rings = revolve(b, [(y, max(0.003, bulb_r(HG_MID + y) - 0.0035)) for y in ys], sand_uv, True, seg=24)
    cap(b, rings[0], (0, ys[0], 0), (0.5, 0.5), Vector((0, -1, 0)))
    cap(b, rings[-1], (0, level - 0.014, 0), (0.5, 0.5), Vector((0, 1, 0)))
    return b


def sand_bottom():
    """The pile in the back bulb: from the back plate, following the glass, up to a cone; its origin on the plate."""
    b = mulib.Builder()
    h1, apex = 0.045, 0.1
    ys = [0.0015 + k * (h1 - 0.0015) / 6 for k in range(7)]
    rings = revolve(b, [(y, bulb_r(HG_Y0 + y) - 0.004) for y in ys], sand_uv, True, seg=24)
    cap(b, rings[0], (0, ys[0], 0), (0.5, 0.5), Vector((0, -1, 0)))
    cap(b, rings[-1], (0, apex, 0), (0.5, 0.5), Vector((0, 1, 0)))
    return b


def sand_stream():
    """The thin falling stream, from the neck back to the plate; its origin at the neck."""
    b = mulib.Builder()
    tube(b, [Vector((0, -k * (HG_MID - HG_Y0) / 4, 0)) for k in range(5)], 0.0022, (0.5, 0.5), sides=6)
    return b

# ---------------------------------------------------------------- main

def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm = body_texture(out)
    s_tex, s_nrm, s_glow = sand_texture(out)
    g_tex = mulib.save_png('ChronosGlass', np.ones((32, 32, 3), np.float32), out)
    m_body = mulib.ksp_material('ChronosDart', tex, nrm, spec=0.6, shininess=0.5)
    m_sand = mulib.ksp_material('ChronosSand', s_tex, s_nrm, s_glow, spec=0.3, shininess=0.3)
    m_glass = mulib.glass_material('ChronosGlass', g_tex, (0.75, 0.95, 0.8), 0.28)
    model = mulib.root('model')
    b = mulib.Builder(); body(b); posts(b); fins(b)
    tris = b.tris()
    mulib.mesh_object('ChronosDart', b.bm, m_body, model)
    parts = [('sandTop', sand_top(), (0, HG_MID, 0)), ('sandBottom', sand_bottom(), (0, HG_Y0, 0)), ('sandStream', sand_stream(), (0, HG_MID, 0))]
    for name, sb, at in parts:
        tris += sb.tris()
        mulib.mesh_object(name, sb.bm, m_sand, model).location = at
    gb = glass(); tris += gb.tris()
    mulib.mesh_object('ChronosGlass', gb.bm, m_glass, model)
    for name in ('boostTransform', 'exhaustTransform'):
        mulib.empty(name, model, (0, Y_TAIL + 0.02, 0), (math.radians(90), 0, 0))
    pts = [P(y, (R_PLATE + 0.004 if HG_Y0 - PLATE <= y <= HG_Y1 + PLATE else r_at(y)) + 0.002, 2 * math.pi * j / 10)
           for y in [Y_TAIL + k * (Y_TIP - 0.05 - Y_TAIL) / 16 for k in range(17)] for j in range(10)]
    mulib.hull_collider(model, pts)
    print(f'Chronos dart: {tris} triangles.')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = m_sand.node_tree.nodes['Principled BSDF']
        te = m_sand.node_tree.nodes.new('ShaderNodeTexImage'); te.image = s_glow
        m_sand.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 2.0
        mulib.render_previews(o['preview'], [
            ('chronos-side.png', (2.6, 0.3, 0.7), None, (0, 0, 0)),
            ('chronos-hourglass.png', (0.42, 0.25, 0.2), None, (0, HG_MID, 0)),
            ('chronos-front.png', (0.7, 2.0, 0.45), None, (0, 0.6, 0)),
            ('chronos-rear.png', (-0.9, -2.1, 0.5), None, (0, -0.8, 0)),
        ])


main()
