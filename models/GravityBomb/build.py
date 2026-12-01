"""Gravity Bomb, the "basement relic": an old, stubby WWII-style general-purpose bomb (after BDArmory's Mk82, fattened
like a 1000 lb bomb of the era: 1.9 m long, 0.5 m across) in faded grey paint, rusted and dented, with a worn yellow
nose band, a faded stencil and a box-fin tail; in a riveted, barred window on each side, the gravity core: a tiny
black hole (its own object, "core", drawn by ModuleFFWBlackHole's lensing shader: a black horizon, a bright photon
ring, a swirling violet accretion and the cavity's nebula bent round it; without the shader bundle, a glowing violet
sphere), in a cavity painted as a faint glowing nebula. Brighter once armed (ModuleFFWArmGlow).

Run with tools/model.py GravityBomb. Axes (Blender): +Y forward, +Z up (the rail). Texture (2048 x 2048): v 0-0.5 the
body (u along it, v round it from the top), v 0.5-0.75 the cavity's nebula, v 0.75-1 swatches in eight columns.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from mathutils import Vector

import mulib
from mulib import P, revolve, cap, fin, box, tube

R = 0.25
Y_TIP, Y_NOSE = 0.95, 0.35               # nose tip / nose base
Y_BOAT, Y_TAILCONE, Y_END = -0.4, -0.75, -1.0
WIN_Y = (-0.1, 0.22)                     # the windows' extent along the body
WIN_CELLS = 5                            # either side of each window's middle, in body segments (7.5 deg each)
LINER = R - 0.03                         # the cavity behind the windows
CORE_R = 0.18                            # the core's mesh (the black hole's lensing reaches its edge)
CAV_Y = (WIN_Y[0] - 0.045, WIN_Y[1] + 0.045)     # the cavity, longer than the windows to hold the core
Y_TEX0, L_TEX = -1.05, 2.05
SEG = 48
SEED = 1944
SW = {'olive': 0, 'metal': 1, 'inside': 2, 'core': 3, 'rust': 4, 'frame': 5}
OLIVE = np.array([0.38, 0.39, 0.4]); RUST = np.array([0.42, 0.2, 0.08]); YELLOW = np.array([0.72, 0.58, 0.16])   # (OLIVE: the paint, now grey)
VIOLET = np.array([0.45, 0.18, 0.85])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))


def r_at(y):
    if y > Y_NOSE:
        s = (y - Y_NOSE) / (Y_TIP - Y_NOSE)
        return max(0.035, R * (1 - s ** 1.6) ** 0.85)         # blunt ogive down to the fuze
    if y >= Y_BOAT: return R
    if y >= Y_TAILCONE:
        s = (y - Y_BOAT) / (Y_TAILCONE - Y_BOAT)
        return R - (R - 0.13) * s * s
    s = (y - Y_TAILCONE) / (Y_END - Y_TAILCONE)
    return 0.13 - 0.06 * s


def texture(out):
    N = 2048
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32); em = np.zeros((N, N, 3), np.float32)
    px_u = N / L_TEX; px_v = 0.47 * N / (2 * math.pi * R)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    def row(theta): return int(round((0.01 + ((theta - math.pi / 2) % (2 * math.pi)) / (2 * math.pi) * 0.47) * N))
    H = 1024
    body = alb[:H]; bh = hg[:H]
    paint = OLIVE * (0.85 + 0.3 * mulib.value_noise(H, N, 20, SEED))[..., None]
    body[:] = paint; gl[:H] = 0.2
    # A worn yellow nose band and a faded stencil on each side.
    c0, c1 = col(0.42), col(0.52)
    body[:, c0:c1] = body[:, c0:c1] * 0.35 + YELLOW * 0.65
    cu, cv = 0.022 * px_u, 0.026 * px_v
    for th, flip in ((0.0, False), (math.pi, True)):
        tmp = body.copy()
        mulib.stencil(tmp, "KB-1000 GP", col(-0.38), row(th) - int(0.12 * px_v) * (1 if not flip else -1), cu, cv, YELLOW * 0.9, flip)
        body[:] = body * 0.4 + tmp * 0.6                       # (faded: half worn off)
    # Rust: patches where the noise runs high, streaks below rivets, heavier towards the tail.
    rn = mulib.value_noise(H, N, 28, SEED + 1) * 0.7 + mulib.value_noise(H, N, 90, SEED + 2) * 0.3
    tail = np.clip((col(-0.2) - np.arange(N)) / (N * 0.25), 0, 1)[None, :]
    rust = np.clip((rn + 0.25 * tail - 0.55) * 5, 0, 1)
    body[:] = body * (1 - rust[..., None]) + RUST * (0.8 + 0.4 * mulib.value_noise(H, N, 120, SEED + 3))[..., None] * rust[..., None]
    gl[:H] = 0.2 * (1 - rust) + 0.05 * rust
    # Dents (in the normal map) and pitting where it's rusted.
    dn = mulib.value_noise(H, N, 14, SEED + 4)
    bh[:] = np.clip((dn - 0.62) * 25, -2, 3) * -1 + rust * mulib.value_noise(H, N, 300, SEED + 5) * 2
    # Seams and rivets round the windows and the joints.
    yy, xx = np.mgrid[0:H, 0:N]
    for y in (Y_NOSE, Y_BOAT, WIN_Y[0] - 0.05, WIN_Y[1] + 0.05):
        c = col(y); bh[:, c - 1:c + 2] -= 2.5; body[:, c - 1:c + 2] *= 0.7
    for y in (WIN_Y[0] - 0.03, WIN_Y[1] + 0.03):
        cx = col(y)
        for k in range(32):
            cy = row(2 * math.pi * (k + 0.5) / 32)
            sub = (slice(max(cy - 12, 0), cy + 12), slice(cx - 7, cx + 7))
            d = np.sqrt(((xx[sub] - cx) / px_u) ** 2 + ((yy[sub] - cy) / px_v) ** 2)
            m = d < 0.009
            bh[sub][m] += 2; body[sub][m] *= 0.8
    # The cavity's nebula (v 0.5-0.75): deep blue and violet clouds with specks of stars, glowing faintly.
    nb = alb[1024 + 8:1536 - 8]; ne = em[1024 + 8:1536 - 8]
    hh = nb.shape[0]
    n1 = mulib.value_noise(hh, N, 10, SEED + 7) * 0.6 + mulib.value_noise(hh, N, 40, SEED + 8) * 0.4
    n2 = mulib.value_noise(hh, N, 16, SEED + 9)
    cloud = np.clip((n1 - 0.35) * 2, 0, 1)[..., None]
    tint = np.array([0.12, 0.08, 0.55]) * (1 - n2[..., None]) + np.array([0.55, 0.15, 0.75]) * n2[..., None]
    stars = (np.random.default_rng(SEED).random((hh, N)) > 0.9985).astype(np.float32)[..., None]
    nb[:] = 0.03 + tint * cloud * 0.5
    ne[:] = np.clip(tint * cloud * 0.6 + stars * 0.9, 0, 1)
    w = N // 8
    for name, c, g in (('olive', OLIVE, 0.2), ('metal', (0.3, 0.29, 0.27), 0.4), ('inside', (0.05, 0.04, 0.06), 0.1),
                       ('core', (0.2, 0.06, 0.35), 0.8), ('rust', RUST, 0.05), ('frame', (0.24, 0.22, 0.2), 0.3)):
        k = SW[name]; alb[1536:, k * w:(k + 1) * w] = c; gl[1536:, k * w:(k + 1) * w] = g
    k = SW['core']; em[1536:, k * w:(k + 1) * w] = VIOLET
    k = SW['frame']; alb[1536:, k * w:(k + 1) * w] *= (0.7 + 0.6 * mulib.value_noise(512, w, 8, SEED + 6))[..., None]
    main = mulib.save_png('GravityBomb', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('GravityBomb_NRM', mulib.normal_map(hg, 0.35), out, data=True)
    glow = mulib.save_png('GravityBomb_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow


def windowed_section(b):
    """
    The middle of the body, with a window cut on each side: a grid of cells round and along it; window cells are left
    open, with walls down to the liner round their edges; behind them a dark cavity (the liner, facing in).
    """
    ys = sorted(set([Y_BOAT + (Y_NOSE - Y_BOAT) * k / 8 for k in range(9)] + list(WIN_Y)))
    th = [2 * math.pi * j / SEG for j in range(SEG)]
    def hole(j, i):
        ym = (ys[i] + ys[i + 1]) / 2
        if not (WIN_Y[0] <= ym <= WIN_Y[1]): return False
        for c in (0, SEG // 2):          # (windows centred at 0 and 180 degrees)
            if (j - c) % SEG < WIN_CELLS or (c - 1 - j) % SEG < WIN_CELLS: return True
        return False
    verts = [[b.v(P(y, R, t)) for t in th] for y in ys]
    for i in range(len(ys) - 1):
        for j in range(SEG):
            j2 = (j + 1) % SEG
            if hole(j, i): continue
            a0 = (th[j] - math.pi / 2) % (2 * math.pi); a1 = a0 + 2 * math.pi / SEG
            b.face([verts[i][j], verts[i + 1][j], verts[i + 1][j2], verts[i][j2]],
                   [body_uv(ys[i], a0), body_uv(ys[i + 1], a0), body_uv(ys[i + 1], a1), body_uv(ys[i], a1)], True)
            # Walls into a neighbouring window.
            for nj, ni, edge in ((j2, i, 'j2'), ((j - 1) % SEG, i, 'j'), (j, i + 1, 'i1'), (j, i - 1, 'i0')):
                if not (0 <= ni < len(ys) - 1) or not hole(nj, ni): continue
                if edge in ('j2', 'j'):
                    t = th[j2] if edge == 'j2' else th[j]
                    q = [P(ys[i], R, t), P(ys[i + 1], R, t), P(ys[i + 1], LINER, t), P(ys[i], LINER, t)]
                    into = Vector((-math.sin(t), 0, math.cos(t))) * (1 if edge == 'j2' else -1)
                else:
                    y = ys[i + 1] if edge == 'i1' else ys[i]
                    q = [P(y, R, th[j]), P(y, R, th[j2]), P(y, LINER, th[j2]), P(y, LINER, th[j])]
                    into = Vector((0, 1 if edge == 'i1' else -1, 0))
                b.face([b.v(x) for x in q], [sw('frame')] * 4, False, into)
    # The cavity: the liner (facing in) and its ends.
    neb = lambda y, a: (0.01 + 0.98 * a / (2 * math.pi), 0.505 + 0.24 * (y - CAV_Y[0]) / (CAV_Y[1] - CAV_Y[0]))
    cav = revolve(b, [(CAV_Y[1], LINER), (CAV_Y[0], LINER)], neb, True, seg=SEG)
    cap(b, cav[0], (0, CAV_Y[1], 0), (0.5, 0.74), Vector((0, -1, 0)))
    cap(b, cav[1], (0, CAV_Y[0], 0), (0.5, 0.51), Vector((0, 1, 0)))


def cage(b):
    """Bars across each window: two along the body, two round it, leaving the middle clear. They sit inside the opening
    (wholly below the shell's surface) and end in its walls."""
    half = math.radians(7.5 * WIN_CELLS)
    rb, tb = R - 0.016, 0.0075
    mid = (WIN_Y[0] + WIN_Y[1]) / 2
    for c in (0.0, math.pi):
        for k in (-0.45, 0.45):                         # along the body
            t = c + k * half
            tube(b, [P(WIN_Y[0] - 0.002, rb, t), P(WIN_Y[1] + 0.002, rb, t)], tb, sw('metal'), 6)
        for y in (mid - 0.075, mid + 0.075):            # round it (a little into the side walls at each end)
            tube(b, [P(y, rb, c + half * (s / 6 - 1) * 1.01) for s in range(13)], tb, sw('metal'), 6)


def core():
    """The core: a sphere round its own origin (the shader takes the object's origin as the hole's centre), placed in
    the middle of the cavity; its own object, so the black-hole shader can go on it in KSP."""
    b = mulib.Builder()
    rings, segs = 16, 32
    c = Vector((0, 0, 0))
    pts = [[c + Vector((CORE_R * math.cos(-math.pi / 2 + math.pi * i / rings) * math.cos(2 * math.pi * j / segs), CORE_R * math.sin(-math.pi / 2 + math.pi * i / rings),
                        CORE_R * math.cos(-math.pi / 2 + math.pi * i / rings) * math.sin(2 * math.pi * j / segs))) for j in range(segs)] for i in range(1, rings)]
    rows = [[b.v(p) for p in row] for row in pts]
    for i in range(len(rows) - 1):
        for j in range(segs):
            j2 = (j + 1) % segs
            q = [rows[i][j], rows[i + 1][j], rows[i + 1][j2], rows[i][j2]]
            b.face(q, [sw('core', j / segs, i / rings)] * 4, True, sum((v.co for v in q), Vector()) / 4 - c)
    cap(b, rows[0], c - Vector((0, CORE_R, 0)), sw('core'), Vector((0, -1, 0)))
    cap(b, rows[-1], c + Vector((0, CORE_R, 0)), sw('core'), Vector((0, 1, 0)))
    return b, Vector((0, (WIN_Y[0] + WIN_Y[1]) / 2, 0))


def tail(b):
    """Tail cone, four fins in an X, and the box joining their tips (a WWII box tail)."""
    ys = [Y_END + (Y_BOAT - Y_END) * k / 10 for k in range(11)]
    rings = revolve(b, [(y, r_at(y)) for y in ys], body_uv, True, seg=SEG)
    cap(b, rings[0], (0, Y_END, 0), sw('metal'), Vector((0, -1, 0)))
    rt = 0.33
    root = [(y, r_at(y) - 0.006) for y in [Y_END + 0.01 + (-0.55 - Y_END - 0.01) * k / 6 for k in range(7)]]
    for k in range(4):
        fin(b, math.radians(45 + 90 * k), root, [(-0.74, rt), (Y_END - 0.02, rt)], 0.014,
            lambda y, r: sw('olive', (y + 1) * 2, r * 2), sw('olive'))
    # The box: a plate between each pair of fin tips.
    tips = [Vector((rt * math.cos(math.radians(45 + 90 * k)), 0, rt * math.sin(math.radians(45 + 90 * k)))) for k in range(4)]
    for k in range(4):
        a, c = tips[k], tips[(k + 1) % 4]
        along = (c - a).normalized(); normal = Vector((0, 1, 0)).cross(along).normalized()
        if normal.dot((a + c) / 2) < 0: normal = -normal
        box(b, (a + c) / 2 + Vector((0, (Y_END - 0.02 + -0.76) / 2, 0)), ((c - a).length + 0.02, 0.22, 0.012), sw('olive'), (along, Vector((0, 1, 0)), normal))


def build(b):
    nose = [Y_NOSE + (Y_TIP - Y_NOSE) * k / 12 for k in range(13)]
    rings = revolve(b, [(y, r_at(y)) for y in nose], body_uv, True, seg=SEG)
    fuze = revolve(b, [(Y_TIP, r_at(Y_TIP)), (Y_TIP + 0.04, 0.03)], lambda y, a: sw('metal', a / 6.3, 0.5), True, seg=SEG)
    cap(b, fuze[-1], (0, Y_TIP + 0.045, 0), sw('metal'), Vector((0, 1, 0)))
    windowed_section(b)
    cage(b)
    tail(b)
    for y in (-0.3, 0.3): box(b, (0, y, R + 0.015), (0.07, 0.06, 0.04), sw('metal'))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('GravityBomb', tex, nrm, glow, spec=0.3, shininess=0.3)
    model = mulib.root('model')
    b = mulib.Builder(); build(b)
    print(f'Gravity bomb: {b.tris()} triangles.')
    mulib.mesh_object('GravityBomb', b.bm, mat, model)
    cb, centre = core()
    mulib.mesh_object('core', cb.bm, mat, model).location = centre
    pts = [P(y, r_at(y) + 0.005, 2 * math.pi * j / 10) for y in [Y_END + k * (Y_TIP - Y_END) / 12 for k in range(13)] for j in range(10)]
    pts += [P(y, 0.34, math.radians(45 + 90 * k)) for y in (Y_END, -0.75) for k in range(4)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        def g(k): return lambda: bsdf.inputs['Emission Strength'].__setattr__('default_value', k)
        mulib.render_previews(o['preview'], [('gravity-side.png', (2.6, 0.8, 0.7), g(1), (0, 0, 0)),
                                             ('gravity-window.png', (1.1, 0.5, 0.3), g(2), (0, 0.05, 0)),
                                             ('gravity-tail.png', (1.3, -2.2, 0.9), g(1), (0, -0.6, 0)),
                                             ('gravity-into-window.png', (0.9, 0.06, 0.05), g(3), (0, 0.06, 0))])


main()
