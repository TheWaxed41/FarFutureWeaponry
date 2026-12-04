"""Chronos Rust-Dart: a Starstreak-style hypervelocity dart (2.5 m long, 0.12 m across) in dark gunmetal with a tungsten
needle tip, brass collars and thin green bands. Its middle is an hourglass: two brass end plates held apart by three
turned brass posts, a smoky glass hourglass between them (an outer and an inner wall), and glowing green tachyon sand
inside, with a fine stream falling through the neck. The sand runs from the front bulb into the back one while the dart
flies. "sandTop" (its origin at the neck) and "sandBottom" (its origin on the back plate) are built full; at run time
ModuleFFWHourglass squeezes them along the axis to the level wanted, widening or narrowing each ring to the glass's
radius there (read from "ChronosGlass"), so the sand always fills the bulb out to the glass. "sandStream" (its origin
at the neck) is stretched to reach the pile, and its streaky texture scrolled so the grains fall. No markings.

Run with tools/model.py ChronosDart. Writes model.mu, ChronosDart.png (+_NRM), ChronosSand.png (+_NRM, _Emissive),
ChronosStream.png (+_Emissive) and ChronosGlass.png.

Axes (Blender): +Y forward, +Z up (the rail). Body texture (1024 x 1024): v 0-0.5 the body (u along it, v round it
from the top), v 0.75-1 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from mathutils import Vector

import mulib
from mulib import P, revolve, cap, fin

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
    # Swatches.
    w = N // 8
    for name, c, g in (('gun', GUN, 0.55), ('brass', BRASS, 0.75), ('tungsten', (0.32, 0.33, 0.35), 0.85), ('dark', (0.05, 0.05, 0.06), 0.3),
                       ('green', GREEN, 0.5), ('fin', GUN * 0.8, 0.45), ('inside', (0.03, 0.03, 0.03), 0.1), ('cream', (0.85, 0.72, 0.4), 0.5)):
        k = SW[name]; alb[768:, k * w:(k + 1) * w] = c; gl[768:, k * w:(k + 1) * w] = g
    main = mulib.save_png('ChronosDart', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('ChronosDart_NRM', mulib.normal_map(hg, 0.3), out, data=True)
    return main, nrm


def blur_wrap(a, k):
    """A box blur k pixels wide, wrapping at the edges (so the texture still tiles)."""
    for ax in (0, 1):
        a = sum(np.roll(a, d, axis=ax) for d in range(-(k // 2), k // 2 + 1)) / (2 * (k // 2) + 1)
    return a


def sand_texture(out):
    """Fine glowing green sand (1024 px, tiling both ways): single-pixel grains of mixed shades (deep green to pale lime,
    a few almost white), clumped a little, each grain shaded as a tiny bump; only some grains glow, the brightest
    sparkle."""
    N = 1024
    rng = np.random.default_rng(17)
    grain = rng.random((N, N))
    clump = blur_wrap(rng.random((N, N)), 9); clump = (clump - clump.min()) / (clump.max() - clump.min())
    mid = blur_wrap(rng.random((N, N)), 3); mid = (mid - mid.min()) / (mid.max() - mid.min())
    tone = 0.45 + 0.4 * grain + 0.25 * (clump - 0.5) + 0.15 * (mid - 0.5)
    hue = rng.random((N, N))
    deep, lime, pale = np.array([0.05, 0.32, 0.12]), np.array([0.3, 0.85, 0.25]), np.array([0.75, 1.0, 0.7])
    t = np.clip(tone, 0, 1)[..., None]
    alb = deep * (1 - t) + lime * t
    alb = np.where((hue > 0.97)[..., None], pale, alb)
    alb *= (0.85 + 0.3 * mid)[..., None]
    glow = np.clip((grain - 0.55) * 1.6, 0, 1) * (0.4 + 0.6 * clump)
    spark = (hue > 0.985).astype(np.float32)
    emi = np.dstack([0.15 * glow + 0.6 * spark, 0.55 * glow + 0.9 * spark, 0.2 * glow + 0.6 * spark])
    hgt = (grain * 2 + mid * 3).astype(np.float32)
    main = mulib.save_png('ChronosSand', np.clip(alb, 0, 1), out)
    nrm = mulib.save_png('ChronosSand_NRM', mulib.normal_map(hgt, 0.8), out, data=True)
    glow_img = mulib.save_png('ChronosSand_Emissive', np.clip(emi, 0, 1), out)
    return main, nrm, glow_img


def stream_texture(out):
    """The falling stream: grains drawn out into short streaks along v (it scrolls along v)."""
    W, H = 128, 1024
    rng = np.random.default_rng(23)
    a = np.zeros((H, W))
    for _ in range(1400):
        x, y, l = rng.integers(0, W), rng.integers(0, H), rng.integers(4, 16)
        a[np.arange(y, y + l) % H, x] = rng.uniform(0.5, 1)
    a = np.clip(blur_wrap(a, 3) * 2.2 + 0.25, 0, 1)
    alb = np.dstack([0.25 * a, 0.9 * a, 0.3 * a])
    emi = np.dstack([0.3 * a, 1.0 * a, 0.35 * a])
    return mulib.save_png('ChronosStream', alb, out), mulib.save_png('ChronosStream_Emissive', emi, out)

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
    """The glass: its outer wall, and an inner wall 1.5 mm in (facing in) so it reads as thick, smoky glass."""
    b = mulib.Builder()
    ys = [HG_Y0 + k * (HG_Y1 - HG_Y0) / 40 for k in range(41)]
    uv = lambda y, a: (a / (2 * math.pi), (y - HG_Y0) / (HG_Y1 - HG_Y0))
    revolve(b, [(y, bulb_r(y)) for y in ys], uv, True, seg=SEG)
    revolve(b, [(y, bulb_r(y) - 0.0015) for y in reversed(ys)], uv, True, seg=SEG)
    return b


SAND_MARGIN = 0.004                     # the sand's gap to the glass's outer wall
TOP_LEVEL = 0.93 * HG_HALF              # how far from the neck the top sand reaches, full
BOTTOM_LEVEL, BOTTOM_APEX = 0.8 * HG_HALF, 0.93 * HG_HALF    # the pile's side and its peak, from the plate, full


def sand_uv(y, a): return (a / (2 * math.pi) * 3, y * 10)        # (tiling: 3 times round, every 10 cm along)


def sand_top():
    """The sand in the front bulb, full: from the neck out to near the front plate, out to the glass all the way, its
    end dished in where it drains; its origin at the neck."""
    b = mulib.Builder()
    ys = [0.003 + (TOP_LEVEL - 0.003) * (k / 24) ** 1.2 for k in range(25)]
    rings = revolve(b, [(y, max(0.0025, bulb_r(HG_MID + y) - SAND_MARGIN)) for y in ys], sand_uv, True, seg=32)
    cap(b, rings[0], (0, ys[0], 0), (0.5, 0.5), Vector((0, -1, 0)))
    dish = revolve(b, [(TOP_LEVEL, bulb_r(HG_MID + TOP_LEVEL) - SAND_MARGIN)] +
                   [(TOP_LEVEL - 0.016 * (k / 4) ** 2, (bulb_r(HG_MID + TOP_LEVEL) - SAND_MARGIN) * (1 - k / 5)) for k in range(1, 5)],
                   sand_uv, True, seg=32)
    cap(b, dish[-1], (0, TOP_LEVEL - 0.018, 0), (0.5, 0.5), Vector((0, 1, 0)))
    return b


def sand_bottom():
    """The pile in the back bulb, full: from the back plate, out to the glass, then a mound to its peak; its origin
    on the plate."""
    b = mulib.Builder()
    ys = [0.0015 + (BOTTOM_LEVEL - 0.0015) * k / 20 for k in range(21)]
    rings = revolve(b, [(y, bulb_r(HG_Y0 + y) - SAND_MARGIN) for y in ys], sand_uv, True, seg=32)
    cap(b, rings[0], (0, ys[0], 0), (0.5, 0.5), Vector((0, -1, 0)))
    r0 = bulb_r(HG_Y0 + BOTTOM_LEVEL) - SAND_MARGIN
    mound = revolve(b, [(BOTTOM_LEVEL, r0)] + [(BOTTOM_LEVEL + (BOTTOM_APEX - BOTTOM_LEVEL) * math.sin(k / 5 * math.pi / 2), r0 * (1 - k / 5.5))
                                              for k in range(1, 6)], sand_uv, True, seg=32)
    cap(b, mound[-1], (0, BOTTOM_APEX, 0), (0.5, 0.5), Vector((0, 1, 0)))
    return b


STREAM_R = 0.0028


def sand_stream():
    """The falling stream, from just inside the top sand at the neck back to the plate; its origin at the neck; its UVs
    run along it (v, in metres x 8) so the scrolling texture makes it fall."""
    b = mulib.Builder()
    y0, y1 = -(HG_MID - HG_Y0), 0.006
    rings = revolve(b, [(y0 + (y1 - y0) * k / 8, STREAM_R) for k in range(9)], lambda y, a: (a / (2 * math.pi), y * 8), True, seg=8)
    cap(b, rings[0], (0, y0, 0), (0.5, 0.0), Vector((0, -1, 0)))
    cap(b, rings[-1], (0, y1, 0), (0.5, 0.0), Vector((0, 1, 0)))
    return b


def fill_preview(ob, f):
    """Squeeze a full sand object as ModuleFFWHourglass does, to show its default level in the previews: each vertex's
    distance from the origin along the axis times f, its distance out scaled to the glass's radius there."""
    base = ob.location.y
    for v in ob.data.vertices:
        y = v.co.y; r = math.hypot(v.co.x, v.co.z)
        y2 = y * f
        k = (bulb_r(base + y2) / bulb_r(base + y)) if r > 1e-6 else 1
        v.co.x *= k; v.co.z *= k; v.co.y = y2

# ---------------------------------------------------------------- main

def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm = body_texture(out)
    s_tex, s_nrm, s_glow = sand_texture(out)
    st_tex, st_glow = stream_texture(out)
    g_tex = mulib.save_png('ChronosGlass', np.ones((32, 32, 3), np.float32), out)
    m_body = mulib.ksp_material('ChronosDart', tex, nrm, spec=0.6, shininess=0.5)
    m_sand = mulib.ksp_material('ChronosSand', s_tex, s_nrm, s_glow, spec=0.35, shininess=0.35)
    m_stream = mulib.ksp_material('ChronosStream', st_tex, None, st_glow, spec=0.2, shininess=0.2)
    m_glass = mulib.glass_material('ChronosGlass', g_tex, (0.14, 0.19, 0.17), 0.62)       # (dark smoky glass: its shape reads from afar, the glowing sand still shows)
    model = mulib.root('model')
    b = mulib.Builder(); body(b); posts(b); fins(b)
    tris = b.tris()
    mulib.mesh_object('ChronosDart', b.bm, m_body, model)
    parts = [('sandTop', sand_top(), (0, HG_MID, 0), m_sand), ('sandBottom', sand_bottom(), (0, HG_Y0, 0), m_sand),
             ('sandStream', sand_stream(), (0, HG_MID, 0), m_stream)]
    sand = {}
    for name, sb, at, m in parts:
        tris += sb.tris()
        sand[name] = mulib.mesh_object(name, sb.bm, m, model); sand[name].location = at
    gb = glass(); tris += gb.tris()
    glass_ob = mulib.mesh_object('ChronosGlass', gb.bm, m_glass, model)
    for name in ('boostTransform', 'exhaustTransform'):
        mulib.empty(name, model, (0, Y_TAIL + 0.02, 0), (math.radians(90), 0, 0))
    pts = [P(y, (R_PLATE + 0.004 if HG_Y0 - PLATE <= y <= HG_Y1 + PLATE else r_at(y)) + 0.002, 2 * math.pi * j / 10)
           for y in [Y_TAIL + k * (Y_TIP - 0.05 - Y_TAIL) / 16 for k in range(17)] for j in range(10)]
    mulib.hull_collider(model, pts)
    print(f'Chronos dart: {tris} triangles.')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        # (as on the rail: 85 % of the sand still in the top, by volume roughly)
        fill_preview(sand['sandTop'], 0.85 ** 0.6); fill_preview(sand['sandBottom'], 0.15 ** 0.6)
        for m, g in ((m_sand, s_glow), (m_stream, st_glow)):
            bsdf = m.node_tree.nodes['Principled BSDF']
            te = m.node_tree.nodes.new('ShaderNodeTexImage'); te.image = g
            m.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
            bsdf.inputs['Emission Strength'].default_value = 1.5
        mulib.render_previews(o['preview'], [
            ('chronos-side.png', (2.6, 0.3, 0.7), None, (0, 0, 0)),
            ('chronos-hourglass.png', (0.42, 0.25, 0.2), None, (0, HG_MID, 0)),
            ('chronos-hourglass-side.png', (0.55, HG_MID, 0.08), None, (0, HG_MID, 0)),
            ('chronos-sand-close.png', (0.16, HG_MID + 0.05, 0.05), None, (0, HG_MID + 0.04, 0)),
            ('chronos-front.png', (0.7, 2.0, 0.45), None, (0, 0.6, 0)),
            ('chronos-rear.png', (-0.9, -2.1, 0.5), None, (0, -0.8, 0)),
            ('chronos-sand-noglass.png', (0.55, HG_MID, 0.08), lambda: setattr(glass_ob, 'hide_render', True), (0, HG_MID, 0)),
            ('chronos-sand-noglass-close.png', (0.13, HG_MID + 0.02, 0.03), None, (0, HG_MID + 0.02, 0)),
        ])

main()
