# The Kraken: blender -b --factory-startup --python models/Kraken/build.py -- <out folder> [view ...] [--draft]
# Part giant squid (a spear of a body, fins, two eyes, eight arms and two clubbed tentacles), part Maris (clear, lit along its
# edges, full of filaments and sparks), trailing tendrils. 1 unit = 6,000 km, tip of the body to the ends of the arms.
# It swims body first: +Z is ahead. Every limb is a chain of points (chain()), so it can be posed, and later moved.
import bpy, sys, math, numpy as np
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else ['/tmp']
DRAFT = '--draft' in A; A = [a for a in A if a != '--draft']
OUT, VIEWS = A[0], A[1:]
rnd = np.random.default_rng(7)
TAU = 2 * np.pi
sm = lambda x: (lambda c: c * c * (3 - 2 * c))(np.clip(x, 0, 1))

# ---- The body: how wide it is, all the way from its tip to its mouth ----
TIP, COLLAR, NECK, EYES, MOUTH = 0.46, 0.075, 0.055, 0.015, -0.045
_z = np.array([MOUTH, -0.035, -0.01, EYES, 0.035, NECK, COLLAR, 0.10, 0.16, 0.22, 0.28, 0.34, 0.39, 0.43, 0.452, TIP])
_r = np.array([0.030, 0.040, 0.052, 0.056, 0.050, 0.043, 0.060, 0.066, 0.070, 0.069, 0.061, 0.047, 0.032, 0.017, 0.007, 0.0])
def spline(x, xp, fp):
    m = np.gradient(fp, xp); i = np.clip(np.searchsorted(xp, x) - 1, 0, len(xp) - 2); h = xp[i + 1] - xp[i]; t = (x - xp[i]) / h
    return (2*t**3 - 3*t**2 + 1) * fp[i] + (t**3 - 2*t**2 + t) * h * m[i] + (-2*t**3 + 3*t**2) * fp[i + 1] + (t**3 - t**2) * h * m[i + 1]
def girth(z): return np.maximum(spline(np.asarray(z, float), _z, _r), 0)

meshes = []
def add(name, v, f, rest, u=None, edge=None):
    n = len(v); meshes.append((name, np.asarray(v, float), np.asarray(f, int), np.asarray(rest, float), np.zeros(n) if u is None else np.asarray(u, float), np.ones(n) if edge is None else np.asarray(edge, float)))
def grid(nu, nv, wrap):
    i, j = np.meshgrid(np.arange(nu - 1), np.arange(nv if wrap else nv - 1), indexing='ij'); k = (j + 1) % nv
    return np.stack([i * nv + j, i * nv + k, (i + 1) * nv + k, (i + 1) * nv + j], -1).reshape(-1, 4)

def body():
    nz, na = 300, 224
    t = np.linspace(0, 1, nz); z = MOUTH + (TIP - MOUTH) * (1 - (1 - t) ** 1.25)
    a = np.arange(na) / na * TAU
    Z, An = np.meshgrid(z, a, indexing='ij'); R = girth(Z)
    on = sm((Z - COLLAR) / 0.05) * sm((TIP - Z) / 0.10)
    # long soft folds down the mantle, like ropes under glass, winding a little
    fold = np.sin(7 * An + 9 * Z + 1.3 * np.sin(2 * An + 21 * Z)) + 0.6 * np.sin(13 * An - 15 * Z + 1.7 * np.sin(3 * An))
    R = R * (1 + 0.055 * on * fold)
    # the mantle's lip stands proud of the neck, wavy
    lip = np.exp(-((Z - COLLAR + 0.004 * np.sin(5 * An)) / 0.008) ** 2); R = R + 0.0075 * lip
    # brows over the eyes, and the skull drawn in between them
    side = np.abs(np.cos(An)); R = R * (1 + 0.16 * side ** 6 * np.exp(-((Z - EYES - 0.006) / 0.022) ** 2))
    flat = 1 - 0.10 * np.exp(-((Z - EYES) / 0.05) ** 2)
    v = np.stack([R * np.cos(An), R * np.sin(An) * flat, Z], -1).reshape(-1, 3)
    add('body', v, grid(nz, na, True), v, (Z.ravel() - MOUTH) / (TIP - MOUTH))

# ---- Limbs ----
def chain(base, out, length, spread, waves, n=160, curl=0.0, hug=0.0):
    """Points of a limb's middle: it leaves outwards, falls in behind, and waves; its tip curls. All its length is kept."""
    out = out / np.linalg.norm(out); side = np.cross([0, 0, 1.0], out); u = np.linspace(0, 1, n)
    # how far it leans out from straight behind, and to the side, all the way along (radians)
    lean = spread * np.exp(-u / 0.16) - hug * np.exp(-((u - 0.42) / 0.22) ** 2) + curl * np.clip((u - 0.72) / 0.28, 0, 1) ** 2
    turn = np.zeros(n)
    for amp, k, ph, way in waves:
        w = amp * u ** 0.7 * np.sin(k * u * TAU + ph)
        lean = lean + w * math.cos(way); turn = turn + w * math.sin(way)
    d = (np.cos(lean) * np.cos(turn))[:, None] * np.array([0, 0, -1.0]) + np.sin(lean)[:, None] * out + (np.cos(lean) * np.sin(turn))[:, None] * side
    p = np.vstack([np.zeros(3), np.cumsum((d[1:] + d[:-1]) / 2, 0) * length / (n - 1)]) + base
    return p, d
def frames(d, first):
    n = len(d); a = np.zeros((n, 3)); x = first - d[0] * np.dot(first, d[0]); a[0] = x / np.linalg.norm(x)
    for i in range(1, n): x = a[i - 1] - d[i] * np.dot(a[i - 1], d[i]); a[i] = x / np.linalg.norm(x)
    return a, np.cross(d, a)
def tube(name, p, d, first, radius, na=20, oval=1.0, tag=0.0, inner=None, fade=None):
    n = len(p); a, b = frames(d, first); th = np.arange(na) / na * TAU
    c, s = np.cos(th), np.sin(th); r = np.asarray(radius)
    ov = np.broadcast_to(np.asarray(oval), (n,))
    R = np.repeat(r[:, None], na, 1)
    if inner is not None: R = R * inner(np.linspace(0, 1, n)[:, None], th[None, :])
    v = p[:, None] + (R * c)[..., None] * a[:, None] + (R * s * ov[:, None])[..., None] * b[:, None]
    L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    rest = np.stack([R * c + tag * 3.1, R * s, np.repeat(L[:, None], na, 1) * 0.55], -1)
    add(name, v.reshape(-1, 3), grid(n, na, True), rest.reshape(-1, 3), np.repeat(np.linspace(0, 1, n), na), None if fade is None else np.repeat(fade, na))
    return a, b
def suckers(p, d, a, b, r, every, span, size, rows=2, name='suckers'):
    L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]); at = span[0] * L[-1]
    V, F, U = [], [], []; k = 0
    while at < span[1] * L[-1]:
        i = min(np.searchsorted(L, at), len(p) - 1); rr = r[i]
        for row in range(rows):
            off = (row - (rows - 1) / 2) * 0.95; shift = 0.5 * every * rr * (row % 2)
            j = min(np.searchsorted(L, at + shift), len(p) - 1)
            nrm = -a[j] * math.cos(off) + b[j] * math.sin(off); c = p[j] + nrm * r[j] * 0.97
            x = d[j] - nrm * np.dot(d[j], nrm); x /= np.linalg.norm(x); y = np.cross(nrm, x); q = r[j] * size; m = len(V) * 1
            for ring, (w, h) in enumerate(((1.0, 0.0), (0.92, 0.38), (0.62, 0.42), (0.42, 0.10), (0.0, 0.05))):
                for g in range(12):
                    t = g / 12 * TAU; V.append(c + q * (w * (math.cos(t) * x + math.sin(t) * y) + h * nrm)); U.append((ring >= 1) * (1.0 - 0.6 * (ring == 4)))
            for ring in range(4):
                for g in range(12): F.append((m + ring*12 + g, m + ring*12 + (g+1) % 12, m + ring*12 + 12 + (g+1) % 12, m + ring*12 + 12 + g))
        at += every * rr; k += 1
    if V: add(name, V, F, V, U)

def limbs():
    veins = []
    bases = []
    for i in range(8):
        a = (i + 0.5) / 8 * TAU; out = np.array([math.cos(a), math.sin(a), 0]); base = out * 0.031 + np.array([0, 0, MOUTH + 0.010])
        L = 0.60 * rnd.uniform(0.88, 1.16)
        waves = [(rnd.uniform(0.45, 0.75), rnd.uniform(0.75, 1.1), rnd.uniform(0, TAU), rnd.uniform(0, TAU)), (rnd.uniform(0.35, 0.60), rnd.uniform(1.6, 2.3), rnd.uniform(0, TAU), rnd.uniform(0, TAU))]
        p, d = chain(base, out, L, 1.15, waves, 220, curl=rnd.uniform(1.8, 4.6) * rnd.choice([-1, 1]), hug=-0.22)
        u = np.linspace(0, 1, 220); r = 0.0275 * (0.95 * (1 - u) ** 0.95 + 0.05 * (1 - u) ** 0.3) + 0.0004
        rib = lambda U, T: 1 + 0.05 * np.sin(U * 210) * np.clip(np.cos(T), 0, 1) + 0.12 * np.clip(np.cos(T), 0, 1) ** 8      # (a keel outside, muscle rings)
        fa, fb = tube(f'arm{i}', p, d, out, r, 24, 1.0, i, rib)
        suckers(p, d, fa, fb, r, 0.92, (0.05, 0.93), 0.36)
        veins.append((p, d, out, r)); bases.append((p, fa, r))
    # the web between the arms: a short veil, its edge hanging in curves
    for i in range(8):
        p0, p1 = bases[i][0], bases[(i + 1) % 8][0]; nu, nw = 60, 22; w = np.linspace(0, 1, nw); u = np.linspace(0, 1, nu)
        V = np.zeros((nu, nw, 3)); E = np.zeros((nu, nw))
        for k in range(nw):
            far = 0.30 * (1 - 0.62 * math.sin(math.pi * w[k]) ** 0.6); q = u * far * 219; lo = np.clip(q.astype(int), 0, 218); f = (q - lo)[:, None]
            a0 = p0[lo] * (1 - f) + p0[lo + 1] * f; a1 = p1[lo] * (1 - f) + p1[lo + 1] * f; m = a0 * (1 - w[k]) + a1 * w[k]
            puff = m * np.array([1, 1, 0]); puff /= np.linalg.norm(puff, axis=1)[:, None] + 1e-9
            V[:, k] = m + puff * (0.010 * math.sin(math.pi * w[k]) * np.sin(u * math.pi * 0.9))[:, None]; E[:, k] = 1 - 0.55 * u
        add(f'web{i}', V.reshape(-1, 3), grid(nu, nw, False), V.reshape(-1, 3), np.repeat(u, nw), E.ravel())
    # the two long ones, with clubs
    for i, s in enumerate((-1, 1)):
        out = np.array([0.62 * s, -0.78, 0]); out /= np.linalg.norm(out); base = out * 0.018 + np.array([0, 0, MOUTH + 0.004])
        waves = [(0.62, 0.95, 0.6 + 2.4 * i, 0.5 + i), (0.42, 2.1, 2.0 + i, 2.1 + i)]
        p, d = chain(base, out, 1.05, 0.75, waves, 300, curl=0.9 * s); u = np.linspace(0, 1, 300)
        club = sm((u - 0.80) / 0.07) * sm((1.0 - u) / 0.10); r = 0.0088 * (1 - 0.45 * u) * sm((1.004 - u) / 0.02) + 0.0185 * club + 0.0003
        fa, fb = tube(f'tentacle{i}', p, d, out, r, 20, 1 - 0.35 * club, 10 + i)
        suckers(p, d, fa, fb, r, 0.62, (0.81, 0.975), 0.30, 3)
        veins.append((p, d, out, r))
    # tendrils: long threads and ribbons from under the mantle's lip, the fins and between the arms
    for i in range(64):
        a = rnd.uniform(0, TAU); out = np.array([math.cos(a), math.sin(a), 0]); kind = i % 4
        if kind < 2: base = out * girth(COLLAR + 0.004) * 0.98 + np.array([0, 0, COLLAR - 0.004]); sp = rnd.uniform(0.25, 0.75)
        elif kind == 2: base = out * 0.020 + np.array([0, 0, MOUTH]); sp = rnd.uniform(0.1, 0.7)
        else: z = rnd.uniform(0.20, 0.36); base = out * girth(z) + np.array([0, 0, z]); sp = rnd.uniform(0.35, 0.6)
        L = rnd.uniform(0.75, 1.55) if kind else rnd.uniform(0.45, 0.9)
        waves = [(rnd.uniform(0.25, 0.60), rnd.uniform(0.6, 1.3), rnd.uniform(0, TAU), rnd.uniform(0, TAU)), (rnd.uniform(0.25, 0.55), rnd.uniform(1.8, 3.8), rnd.uniform(0, TAU), rnd.uniform(0, TAU))]
        p, d = chain(base, out, L, sp, waves, 200, curl=rnd.uniform(-0.8, 0.8)); u = np.linspace(0, 1, 200)
        r = 0.0007 + 0.0022 * rnd.random() ** 2.5; r = r * (1 - u) ** 0.7 + 0.00012
        tube(f'tendril{i}', p, d, out, r, 8, 1.0, 20 + i, None, 1 - 0.92 * u ** 1.5)
    return veins

def fins():
    for s in (-1, 1):
        nu, nw = 150, 110; u = np.linspace(0, 1, nu); w = np.linspace(0, 1, nw); V = np.zeros((nu, nw, 3)); E = np.zeros((nu, nw))
        z = 0.225 + (TIP - 0.004 - 0.225) * u; r = girth(z)
        ragged = 0.5 + 0.5 * np.sin(u * 23 + 2.2 * np.sin(u * 9)) * np.cos(u * 41 + s)
        wide = 0.225 * np.sin(math.pi * np.clip(u, 0, 1) ** 0.72) ** 0.75 * (1 - 0.35 * u) * (0.80 + 0.20 * ragged)
        for k in range(nw):
            q = w[k]; back = 0.24 * q ** 1.8 * (0.55 + 0.75 * ragged)              # (swept back, in streamers)
            x = r * 0.90 + wide * q; y = 0.030 * q * np.sin(u * 13 - q * 3.2 + s * 0.7) + 0.022 * q ** 2 * np.sin(u * 29 + q * 5)
            V[:, k] = np.stack([s * x, y, z - back], -1); E[:, k] = 1 - q ** 2.2
        add(f'fin{s}', V.reshape(-1, 3), grid(nu, nw, False), V.reshape(-1, 3), np.repeat(u, nw), E.ravel())

def inside(veins):
    # its heart: a knot of three lobes in the mantle, and vessels from it to the tip, the eyes and down every limb
    n, m = 60, 60; th = np.linspace(0, math.pi, n); ph = np.arange(m) / m * TAU; T, P = np.meshgrid(th, ph, indexing='ij')
    lump = 1 + 0.22 * np.sin(3 * P + 4 * T) * np.sin(T) + 0.12 * np.sin(5 * T - 2 * P)
    v = np.stack([0.017 * lump * np.sin(T) * np.cos(P), 0.017 * lump * np.sin(T) * np.sin(P), 0.155 + 0.034 * lump * np.cos(T)], -1).reshape(-1, 3)
    add('heart', v, grid(n, m, True), v)
    def run(pts, r0, r1, k):
        pts = np.asarray(pts, float); t = np.linspace(0, 1, len(pts)); u = np.linspace(0, 1, 120)
        p = np.stack([spline(u, t, pts[:, c]) for c in range(3)], -1); d = np.gradient(p, axis=0); d /= np.linalg.norm(d, axis=1)[:, None] + 1e-12
        tube(f'vein{k}', p, d, np.array([0.3, 1, 0.2]), r0 + (r1 - r0) * u, 8, 1.0, k)
    k = 0
    for j in range(9):                          # winding up to the tip and along the mantle
        a = j / 9 * TAU; pts = [(0, 0, 0.16)]
        for q in np.linspace(0.12, 1, 9):
            z = 0.16 + (0.43 - 0.16) * q; w = girth(z) * 0.72 * math.sin(math.pi * min(q * 1.3, 1) ** 0.6 * 0.5 + 0.2); b = a + 2.6 * q + 0.35 * math.sin(9 * q + j)
            pts.append((w * math.cos(b), w * math.sin(b), z))
        run(pts, 0.0013, 0.0002, k); k += 1
    for j, (p, d, out, r) in enumerate(veins):  # down through the head into each limb
        b = p[0]; pts = [(0, 0, 0.14), (b[0] * 0.5, b[1] * 0.5, 0.08), (b[0] * 0.55, b[1] * 0.55, 0.02), tuple(b)]; run(pts, 0.0017, 0.0015, k); k += 1
        u = np.linspace(0, 1, len(p)); tube(f'vein{k}', p, d, out, np.minimum(0.0015 * (1 - u) ** 0.7 + 0.0001, r * 0.3), 8, 1.0, k, None, 1 - 0.85 * u); k += 1

def eyes():
    for s in (-1, 1):
        n, m = 48, 64; th = np.linspace(0, math.pi, n); ph = np.arange(m) / m * TAU; T, P = np.meshgrid(th, ph, indexing='ij'); R = 0.0225
        # (looking out to its side and a little ahead)
        look = np.array([s * 0.95, -0.12, 0.10]); look /= np.linalg.norm(look); x = np.cross([0, 0, 1.0], look); x /= np.linalg.norm(x); y = np.cross(look, x)
        d = (np.sin(T) * np.cos(P))[..., None] * x + (np.sin(T) * np.sin(P))[..., None] * y + np.cos(T)[..., None] * look
        c = np.array([s * 0.0475, -0.004, EYES]); v = (c + d * R * np.where(np.cos(T) > 0, 1, 1.0)[..., None]).reshape(-1, 3)
        rest = np.stack([np.sin(T) * np.cos(P), np.sin(T) * np.sin(P), np.cos(T)], -1).reshape(-1, 3); add(f'eye{s}', v, grid(n, m, True), rest)
        # its lids: a thick ring round it
        q = np.arange(97) / 96 * TAU; ring = c + look * R * 0.50 + (np.cos(q)[:, None] * x * 1.02 + np.sin(q)[:, None] * y * 0.86) * R * 0.98
        dd = np.gradient(ring, axis=0); dd /= np.linalg.norm(dd, axis=1)[:, None]; tube(f'lid{s}', ring, dd, look, np.full(97, 0.0052) * (1 + 0.25 * np.sin(q * 2 + 0.6)), 14, 1.0, 90 + s)

body(); V = limbs(); fins(); inside(V); eyes()

# ---- Into Blender ----
def glows():
    for s in (-1, 1):
        n, m = 24, 48; th = np.linspace(0, math.pi, n); ph = np.arange(m) / m * TAU; T, P = np.meshgrid(th, ph, indexing='ij')
        v = np.stack([np.sin(T) * np.cos(P), np.sin(T) * np.sin(P), np.cos(T)], -1).reshape(-1, 3); add(f'halo{s}', v * 0.055 + np.array([s * 0.0475, -0.004, EYES]), grid(n, m, True), v)
glows()
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
def nodes(mat):
    mat.use_nodes = True; t = mat.node_tree; t.nodes.clear(); return t
class N:            # a little shorthand for shader sums
    def __init__(s, t): s.t = t
    def n(s, kind, **k):
        x = s.t.nodes.new(kind)
        for a, v in k.items(): setattr(x, a, v)
        return x
    def link(s, a, b):
        if hasattr(a, 'outputs'): a = a.outputs[0]
        if isinstance(a, (int, float)): b.default_value = a
        elif isinstance(a, tuple): b.default_value = a
        else: s.t.links.new(a, b)
    def m(s, op, a, b=0.0, c=0.0, clamp=False):
        x = s.n('ShaderNodeMath', operation=op, use_clamp=clamp); s.link(a, x.inputs[0]); s.link(b, x.inputs[1])
        if op in ('MULTIPLY_ADD', 'SMOOTH_MIN'): s.link(c, x.inputs[2])
        return x.outputs[0]
    def attr(s, name, vec=False): x = s.n('ShaderNodeAttribute', attribute_name=name); return x.outputs['Vector'] if vec else x.outputs['Fac']
    def ramp(s, v, stops):
        x = s.n('ShaderNodeValToRGB'); r = x.color_ramp
        while len(r.elements) < len(stops): r.elements.new(0.5)
        for e, (p, c) in zip(r.elements, stops): e.position = p; e.color = (*c, 1)
        s.link(v, x.inputs[0]); return x.outputs[0]
    def smooth(s, v, lo, hi):
        x = s.n('ShaderNodeMapRange', interpolation_type='SMOOTHSTEP'); s.link(v, x.inputs[0]); x.inputs[1].default_value = lo; x.inputs[2].default_value = hi; return x.outputs[0]

GREEN = [(0.0, (0.0, 0.010, 0.004)), (0.20, (0.001, 0.075, 0.026)), (0.45, (0.008, 0.34, 0.115)), (0.72, (0.10, 0.88, 0.38)), (1.0, (0.80, 1.0, 0.86))]
def flesh(name, base=0.05, rim=0.75, fil=0.55, spark=1.0, power=2.4, tint=0.80, scale=1.0, sucker=False, body=0.16, gloss=0.16, tips=0.22):
    mat = bpy.data.materials.new(name); g = N(nodes(mat)); rest = g.attr('rest', True); edge = g.attr('edge'); u = g.attr('along')
    lw = g.n('ShaderNodeLayerWeight'); lw.inputs[0].default_value = 0.5; face = g.m('POWER', lw.outputs['Facing'], power)
    warp = g.n('ShaderNodeTexNoise'); g.link(rest, warp.inputs['Vector']); warp.inputs['Scale'].default_value = 26 * scale; warp.inputs['Detail'].default_value = 3
    off = g.n('ShaderNodeVectorMath', operation='MULTIPLY_ADD'); g.link(warp.outputs['Color'], off.inputs[0]); off.inputs[1].default_value = (0.030 / scale,) * 3; g.link(rest, off.inputs[2])
    # filaments: a web of fine bright threads, coarse and fine, thicker in places
    def web(size, width, det):
        x = g.n('ShaderNodeTexNoise'); g.link(off, x.inputs['Vector']); x.inputs['Scale'].default_value = size * scale; x.inputs['Detail'].default_value = det; x.inputs['Roughness'].default_value = 0.55
        r = g.m('ABSOLUTE', g.m('SUBTRACT', x.outputs['Fac'], 0.5)); return g.m('POWER', g.m('SUBTRACT', 1.0, g.m('DIVIDE', r, width, clamp=True), clamp=True), 2.0)
    patch = g.smooth(warp.outputs['Fac'], 0.36, 0.66)
    threads = g.m('ADD', g.m('MULTIPLY', web(34, 0.030, 2.0), 0.9), g.m('ADD', g.m('MULTIPLY', web(85, 0.035, 2.0), 0.55), g.m('MULTIPLY', web(210, 0.05, 1.0), 0.28)))
    threads = g.m('MULTIPLY', threads, g.m('ADD', 0.30, g.m('MULTIPLY', patch, 0.9)))
    # sparks
    vo = g.n('ShaderNodeTexVoronoi'); g.link(rest, vo.inputs['Vector']); vo.inputs['Scale'].default_value = 150 * scale
    sep = g.n('ShaderNodeSeparateColor'); g.link(vo.outputs['Color'], sep.inputs[0])
    dots = g.m('MULTIPLY', g.m('SUBTRACT', 1.0, g.smooth(vo.outputs['Distance'], 0.03, 0.17)), g.smooth(sep.outputs[0], 0.80, 0.98))
    glow = g.m('ADD', base, g.m('ADD', g.m('MULTIPLY', face, rim), g.m('MULTIPLY', threads, fil)))
    if sucker: glow = g.m('ADD', g.m('MULTIPLY', u, 0.42), g.m('MULTIPLY', face, 0.35))
    # light held in it: more where it's thick, in slow uneven clouds
    lump = g.n('ShaderNodeTexNoise'); g.link(rest, lump.inputs['Vector']); lump.inputs['Scale'].default_value = 11 * scale; lump.inputs['Detail'].default_value = 2
    glow = g.m('ADD', glow, g.m('MULTIPLY', body, g.m('POWER', g.smooth(lump.outputs['Fac'], 0.30, 0.74), 1.6)))
    # (lighter towards the ends of its limbs, darker where it's deep)
    glow = g.m('ADD', glow, g.m('MULTIPLY', g.m('POWER', u, 2.0), tips * 0.6))
    back = g.n('ShaderNodeNewGeometry').outputs['Backfacing']; glow = g.m('MULTIPLY', glow, g.m('SUBTRACT', 1.0, g.m('MULTIPLY', back, 0.55)))
    glow = g.m('MULTIPLY', glow, edge)
    col = g.ramp(glow, GREEN)
    e = g.n('ShaderNodeEmission'); g.link(col, e.inputs[0]); g.link(g.m('ADD', 0.30, g.m('MULTIPLY', glow, 1.15)), e.inputs[1])
    es = g.n('ShaderNodeEmission'); es.inputs[0].default_value = (0.80, 1.0, 0.55, 1); g.link(g.m('MULTIPLY', g.m('MULTIPLY', dots, 3.2 * spark), edge), es.inputs[1])
    tr = g.n('ShaderNodeBsdfTransparent'); mx = g.n('ShaderNodeMix', data_type='RGBA'); g.link(edge, mx.inputs[0]); mx.inputs['A'].default_value = (1, 1, 1, 1); mx.inputs['B'].default_value = (tint * 0.82, tint * 1.05, tint * 0.94, 1); g.link(mx.outputs['Result'], tr.inputs[0])
    a = g.n('ShaderNodeAddShader'); g.link(e, a.inputs[0]); g.link(es, a.inputs[1]); b = g.n('ShaderNodeAddShader'); g.link(a, b.inputs[0]); g.link(tr, b.inputs[1])
    # wet: sharp highlights of the Sun, broken up by its skin
    bu = g.n('ShaderNodeBump'); bu.inputs['Strength'].default_value = 0.35; bu.inputs['Distance'].default_value = 0.004; g.link(threads, bu.inputs['Height'])
    gs = g.n('ShaderNodeBsdfAnisotropic'); gs.inputs['Roughness'].default_value = 0.24; gc = g.n('ShaderNodeMix', data_type='RGBA'); g.link(edge, gc.inputs[0]); gc.inputs['A'].default_value = (0, 0, 0, 1); gc.inputs['B'].default_value = (gloss * 0.8, gloss, gloss * 0.85, 1)
    g.link(gc.outputs['Result'], gs.inputs['Color']); g.link(bu, gs.inputs['Normal']); w = g.n('ShaderNodeAddShader'); g.link(b, w.inputs[0]); g.link(gs, w.inputs[1])
    g.link(w, g.n('ShaderNodeOutputMaterial').inputs[0]); return mat
def lit(name, stops, power, add=0.35):
    mat = bpy.data.materials.new(name); g = N(nodes(mat)); lw = g.n('ShaderNodeLayerWeight'); lw.inputs[0].default_value = 0.5
    f = g.m('SUBTRACT', 1.0, lw.outputs['Facing']); e = g.n('ShaderNodeEmission'); g.link(g.ramp(f, stops), e.inputs[0]); e.inputs[1].default_value = power
    tr = g.n('ShaderNodeBsdfTransparent'); tr.inputs[0].default_value = (add,) * 3 + (1,); b = g.n('ShaderNodeAddShader'); g.link(e, b.inputs[0]); g.link(tr, b.inputs[1]); g.link(b, g.n('ShaderNodeOutputMaterial').inputs[0]); return mat
def eye():
    mat = bpy.data.materials.new('eye'); g = N(nodes(mat)); s = g.n('ShaderNodeSeparateXYZ'); g.link(g.attr('rest', True), s.inputs[0]); x, y, z = s.outputs
    r = g.m('SQRT', g.m('ADD', g.m('MULTIPLY', x, x), g.m('MULTIPLY', y, y)))
    ang = g.m('ARCTAN2', y, x); st = g.n('ShaderNodeTexNoise', noise_dimensions='2D'); cb = g.n('ShaderNodeCombineXYZ'); g.link(g.m('MULTIPLY', ang, 7.0), cb.inputs[0]); g.link(g.m('MULTIPLY', r, 1.2), cb.inputs[1]); g.link(cb, st.inputs['Vector']); st.inputs['Detail'].default_value = 3
    slit = g.m('SQRT', g.m('ADD', g.m('POWER', g.m('MULTIPLY', x, 1.15), 2.0), g.m('POWER', g.m('MULTIPLY', y, 3.4), 2.0)))     # (a long pupil, lying across)
    iris = g.m('MULTIPLY', g.smooth(slit, 0.30, 0.42), g.m('SUBTRACT', 1.0, g.smooth(r, 0.55, 1.0)))
    v = g.m('MULTIPLY', iris, g.m('ADD', 0.45, g.m('MULTIPLY', st.outputs['Fac'], 0.95))); front = g.smooth(z, -0.1, 0.15)
    e = g.n('ShaderNodeEmission'); g.link(g.ramp(v, [(0.0, (0.02, 0.0, 0.0)), (0.35, (0.22, 0.0, 0.001)), (0.75, (0.85, 0.002, 0.003)), (1.0, (1.0, 0.055, 0.02))]), e.inputs[0]); g.link(g.m('MULTIPLY', g.m('ADD', 0.5, g.m('MULTIPLY', v, 3.2)), front), e.inputs[1])
    g.link(e, g.n('ShaderNodeOutputMaterial').inputs[0]); return mat
M = {'body': flesh('body', 0.02, 0.78, 0.68, 1.4, 3.4, 0.62, body=0.26, gloss=0.11, tips=0.0), 'arm': flesh('arm', 0.02, 0.72, 0.60, 1.2, 3.2, 0.58, body=0.24, gloss=0.11), 'tentacle': flesh('tentacle', 0.06, 0.55, 0.40, 0.6, 2.4, 0.66, body=0.20),
     'tendril': flesh('tendril', 0.20, 0.30, 0.20, 0.25, 1.5, 0.95, body=0.10, gloss=0.05), 'fin': flesh('fin', 0.07, 0.40, 1.25, 1.0, 2.0, 0.84, body=0.16, gloss=0.0, tips=0.0), 'web': flesh('web', 0.04, 0.40, 0.55, 0.7, 2.5, 0.86, body=0.12, gloss=0.0, tips=0.0),
     'suckers': flesh('suckers', sucker=True, spark=0, tint=0.85, body=0.05), 'lid': flesh('lid', 0.05, 0.55, 0.30, 0.3, 2.2, 0.25, body=0.12),
     'heart': lit('heart', [(0, (0.0, 0.10, 0.04)), (0.35, (0.03, 0.42, 0.16)), (0.72, (0.22, 0.90, 0.42)), (1, (0.85, 1, 0.72))], 1.0, 0.25), 'vein': lit('vein', [(0, (0.0, 0.10, 0.04)), (0.6, (0.04, 0.55, 0.22)), (1, (0.40, 1, 0.55))], 0.75, 0.8), 'eye': eye()}
def halo():
    mat = bpy.data.materials.new('halo'); g = N(nodes(mat)); lw = g.n('ShaderNodeLayerWeight'); lw.inputs[0].default_value = 0.5; ge = g.n('ShaderNodeNewGeometry')
    f = g.m('MULTIPLY', g.m('POWER', g.m('SUBTRACT', 1.0, lw.outputs['Facing']), 3.0), g.m('SUBTRACT', 1.0, ge.outputs['Backfacing']))
    e = g.n('ShaderNodeEmission'); e.inputs[0].default_value = (1.0, 0.01, 0.01, 1); g.link(g.m('MULTIPLY', f, 0.42), e.inputs[1]); a = g.n('ShaderNodeAddShader'); g.link(e, a.inputs[0]); g.link(g.n('ShaderNodeBsdfTransparent'), a.inputs[1])
    g.link(a, g.n('ShaderNodeOutputMaterial').inputs[0]); return mat
M['halo'] = halo()
tris = 0
for name, v, f, rest, u, edge in meshes:
    me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], f.tolist()); me.polygons.foreach_set('use_smooth', np.ones(len(f), bool)); tris += 2 * len(f)
    me.attributes.new('rest', 'FLOAT_VECTOR', 'POINT').data.foreach_set('vector', rest.astype(np.float32).ravel())
    me.attributes.new('along', 'FLOAT', 'POINT').data.foreach_set('value', u.astype(np.float32)); me.attributes.new('edge', 'FLOAT', 'POINT').data.foreach_set('value', edge.astype(np.float32))
    me.materials.append(M[name.rstrip('-0123456789')]); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
print('KRAKEN', len(meshes), 'pieces,', tris, 'triangles')

# ---- The pictures ----
su = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); su.data.energy = 3.0; su.data.angle = 0.02; su.rotation_euler = (math.radians(50), math.radians(20), math.radians(35)); sc.collection.objects.link(su)
w = bpy.data.worlds.new('space'); sc.world = w; w.use_nodes = True; g = N(w.node_tree); w.node_tree.nodes.clear()
tc = g.n('ShaderNodeTexCoord'); n1 = g.n('ShaderNodeTexNoise'); g.link(tc.outputs['Generated'], n1.inputs['Vector']); n1.inputs['Scale'].default_value = 2.2; n1.inputs['Detail'].default_value = 8; n1.inputs['Distortion'].default_value = 0.8
neb = g.ramp(n1.outputs['Fac'], [(0.40, (0, 0, 0)), (0.58, (0.002, 0.012, 0.004)), (0.80, (0.010, 0.050, 0.014))]); vs = g.n('ShaderNodeTexVoronoi'); g.link(tc.outputs['Generated'], vs.inputs['Vector']); vs.inputs['Scale'].default_value = 130
star = g.m('MULTIPLY', g.m('SUBTRACT', 1.0, g.smooth(vs.outputs['Distance'], 0.0, 0.06)), 0.8); ad = g.n('ShaderNodeMix', data_type='RGBA', blend_type='ADD'); ad.inputs[0].default_value = 1; g.link(neb, ad.inputs['A']); g.link(star, ad.inputs['B'])
bg = g.n('ShaderNodeBackground'); g.link(ad.outputs['Result'], bg.inputs[0]); g.link(bg, g.n('ShaderNodeOutputWorld').inputs[0])
sc.render.engine = 'CYCLES'; sc.cycles.samples = 16 if DRAFT else 64; sc.cycles.use_denoising = False; sc.cycles.transparent_max_bounces = 96; sc.cycles.max_bounces = 2
try:
    pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices()
    for dv in pr.devices: dv.use = dv.type == 'OPTIX'
    sc.cycles.device = 'GPU'
except Exception as ex: print('CPU:', ex)
sc.render.resolution_x, sc.render.resolution_y = (960, 600) if DRAFT else (1920, 1200); sc.view_settings.view_transform = 'Standard'
sc.use_nodes = True; ct = sc.node_tree; ct.nodes.clear(); rl = ct.nodes.new('CompositorNodeRLayers'); gl = ct.nodes.new('CompositorNodeGlare'); co = ct.nodes.new('CompositorNodeComposite')
gl.glare_type = 'BLOOM'
for k, val in (('Threshold', 0.8), ('Strength', 0.35), ('Size', 0.45)):
    if k in gl.inputs: gl.inputs[k].default_value = val
ct.links.new(rl.outputs[0], gl.inputs[0]); ct.links.new(gl.outputs[0], co.inputs[0])
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_start = 0.001
SHOTS = {  # from, to, up, lens (mm)
    'hero': ((1.25, -1.35, 0.85), (0, 0, -0.10), (0.75, 0.75, 0.55), 50), 'side': ((0, -2.6, -0.22), (0, 0, -0.22), (1, 0, 0), 50), 'top': ((2.6, 0, -0.22), (0, 0, -0.22), (0, 1, 0), 50),
    'face': ((0.50, -0.20, 0.17), (0.0, 0, 0.03), (0.3, 0.75, 0.6), 50), 'arms': ((0.55, -0.62, -0.75), (0, 0, -0.22), (0.7, 0.7, 0.3), 40), 'front': ((0.55, -0.50, 1.25), (0, 0, 0.0), (0.7, 0.7, 0), 50)}
for name in VIEWS or SHOTS:
    at, to, up, lens = SHOTS[name]; d = (Vector(to) - Vector(at)).normalized(); x = d.cross(Vector(up)).normalized(); y = x.cross(d)
    from mathutils import Matrix
    m = Matrix((x, y, -d)).transposed().to_4x4(); m.translation = Vector(at); cam.matrix_world = m; cam.data.lens = lens
    sc.render.filepath = f'{OUT}/{name}.png'; bpy.ops.render.render(write_still=True)
