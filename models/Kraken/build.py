# The Kraken: blender -b --factory-startup --python models/Kraken/build.py -- <out folder> [view ...] [--draft]
#   or the mesh the game draws (assets/Kraken/kraken.bin: fewer triangles, see game.py): ... -- <out file> --game
#   or the swimming clip's frames: ... -- <out folder> --clip <first> <last> [step] [--draft]     (how it moves: swim.py)
# Part giant squid (a spear of a body, fins, two eyes, eight arms and two clubbed tentacles), part Maris (clear, lit along its
# edges, full of filaments and sparks), trailing tendrils. 1 unit = 6,000 km, tip of the body to the ends of the arms.
# It swims body first: +Z is ahead. Every limb is a chain of points (chain()), so it can be posed, and later moved.
import bpy, sys, math, numpy as np
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else ['/tmp']
DRAFT = '--draft' in A; CLIP = '--clip' in A; GAME = '--game' in A; A = [a for a in A if a not in ('--draft', '--clip', '--game')]
few = lambda n, g: g if GAME else n          # (how finely it's made: for pictures, for the game)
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

# Each piece is made in the body's own frame. fn(state) gives its points again for another moment (None: only warped with the body).
meshes = []
hows = []           # (for the game: how each piece is moved, in its own numbers)
def add(name, v, f, rest, u=None, edge=None, fn=None, how=None):
    n = len(v); hows.append(how); meshes.append((name, np.asarray(v, float), np.asarray(f, int), np.asarray(rest, float), np.zeros(n) if u is None else np.asarray(u, float), np.ones(n) if edge is None else np.asarray(edge, float), fn))
def grid(nu, nv, wrap):
    i, j = np.meshgrid(np.arange(nu - 1), np.arange(nv if wrap else nv - 1), indexing='ij'); k = (j + 1) % nv
    return np.stack([i * nv + j, i * nv + k, (i + 1) * nv + k, (i + 1) * nv + j], -1).reshape(-1, 4)

class State:        # one moment: how full its mantle is, how it's bent (x, y: to the sides), its fins' beat, its limbs
    breath = 0.0; bend = (0.0, 0.0); beat = 0.0; limbs = None
def warp(v, st):
    """The body's own points as it breathes and turns."""
    z = v[..., 2]; on = sm((z - COLLAR + 0.02) / 0.10) * sm((TIP + 0.02 - z) / 0.16); k = 1 + st.breath * on; far = np.maximum(z - NECK, 0) ** 2
    return np.stack([v[..., 0] * k + st.bend[0] * far, v[..., 1] * k + st.bend[1] * far, z], -1)

def body():
    nz, na = few(300, 150), few(224, 96)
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
NODES = 28          # the points each limb's moved by; what's drawn is a smooth curve through them
def unit(v): return v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)
def through(m):     # the curve's points (m of them) from the nodes, and its directions
    u = np.linspace(0, 1, NODES); q = np.linspace(0, 1, m); W = np.stack([spline(q, u, e) for e in np.eye(NODES)], 1); return W, np.gradient(W, q, axis=0)
_through = {}
class Limb:
    """One limb: where it's rooted, and the shape its muscles hold it to (pose), which the water and its own weight then bend."""
    def __init__(s, kind, base, out, length, spread, waves, m, curl=0.0, hug=0.0):
        s.kind, s.base, s.out, s.length, s.spread, s.waves, s.m, s.curl, s.hug = kind, base, unit(out), length, spread, waves, m, curl, hug
        s.side = np.cross([0, 0, 1.0], s.out); s.opens = {'arm': 1.05, 'tentacle': 0.35, 'tendril': 0.30}[kind]; s.stir = 0.45 if kind == 'arm' else 1.0; s.i = len(LIMBS); LIMBS.append(s)
    def pose(s, open_=None, t=0.0):
        """Leaves outwards, falls in behind, and waves; its tip curls. open_(u): how far spread (1) or drawn in (-1). All its length is kept."""
        n = (NODES - 1) * 8 + 1; u = np.linspace(0, 1, n)
        lean = s.spread * np.exp(-u / 0.16) - s.hug * np.exp(-((u - 0.42) / 0.22) ** 2) + (s.curl if open_ is None else s.curl + math.copysign(0.36, s.curl) * float(open_(0.9))) * np.clip((u - 0.72) / 0.28, 0, 1) ** 2; turn = np.zeros(n)
        for amp, k, ph, way in s.waves:
            w = amp * u ** 0.7 * np.sin(k * u * TAU + ph - t * (0.7 + 0.35 * k) * s.stir); lean = lean + w * math.cos(way); turn = turn + w * math.sin(way)
        if open_ is not None: o = open_(u); lean = lean + s.opens * (0.775 * o + 0.225 * o * o) * np.exp(-(u / 0.52) ** 2)
        d = (np.cos(lean) * np.cos(turn))[:, None] * np.array([0, 0, -1.0]) + np.sin(lean)[:, None] * s.out + (np.cos(lean) * np.sin(turn))[:, None] * s.side
        return (np.vstack([np.zeros(3), np.cumsum((d[1:] + d[:-1]) / 2, 0) * s.length / (n - 1)]) + s.base)[::8]
LIMBS = []
def curves(x):
    """Every limb's drawn curve from its nodes (limb, node, 3): points, directions, and two sides carried along it without twist."""
    d = unit(np.gradient(x, axis=1)); a = np.zeros_like(x)
    # (from the way across it, which it never points along: from the way out, it turned right over as an arm opened past that)
    o = -np.stack([l.side for l in LIMBS]); a[:, 0] = unit(np.cross(unit(o - d[:, 0] * (o * d[:, 0]).sum(-1, keepdims=True)), d[:, 0]))
    for i in range(1, NODES):      # (turned with it, however sharply it bends)
        w = np.cross(d[:, i - 1], d[:, i]); q = np.cross(w, a[:, i - 1]); q = a[:, i - 1] + q + np.cross(w, q) / np.maximum(1 + (d[:, i - 1] * d[:, i]).sum(-1, keepdims=True), 0.05); a[:, i] = unit(q - d[:, i] * (q * d[:, i]).sum(-1, keepdims=True))
    out = []
    for l in LIMBS:
        if l.m not in _through: _through[l.m] = through(l.m)
        W, D = _through[l.m]; p = W @ x[l.i]; dd = unit(D @ x[l.i]); aa = W @ a[l.i]; aa = unit(aa - dd * (aa * dd).sum(-1, keepdims=True)); out.append((p, dd, aa, np.cross(dd, aa)))
    return out

def ringed(name, n, radius, na, oval, tag, inner, fade, first, length, on, l=None):
    """A tube: rings of na points round a curve. on(state): the curve then (points, directions, sides)."""
    th = np.arange(na) / na * TAU; c, s = np.cos(th), np.sin(th); r = np.asarray(radius); ov = np.broadcast_to(np.asarray(oval), (n,)); R = np.repeat(r[:, None], na, 1)
    if inner is not None: R = R * inner(np.linspace(0, 1, n)[:, None], th[None, :])
    X, Y = R * c, R * s * ov[:, None]; L = np.linspace(0, length, n)
    fn = lambda st: (lambda q: (q[0][:, None] + X[..., None] * q[2][:, None] + Y[..., None] * q[3][:, None]).reshape(-1, 3))(on(st))
    rest = np.stack([X + tag * 3.1, R * s, np.repeat(L[:, None], na, 1) * 0.55], -1)
    add(name, fn(first), grid(n, na, True), rest.reshape(-1, 3), np.repeat(np.linspace(0, 1, n), na), None if fade is None else np.repeat(fade, na), fn, None if l is None else ('limb', l.i, np.repeat(np.linspace(0, 1, n), na), np.stack([X, Y, 0 * X], -1).reshape(-1, 3), l.length))
def limb_tube(name, l, radius, na, oval=1.0, tag=0.0, inner=None, fade=None): ringed(name, l.m, radius, na, oval, tag, inner, fade, STILL, l.length, lambda st: st.limbs[l.i], l)
def tube(name, p, d, first, radius, na=20, tag=0.0):      # (one that's part of the body)
    n = len(p); a = np.zeros((n, 3)); a[0] = unit(first - d[0] * np.dot(first, d[0]))
    for i in range(1, n): a[i] = unit(a[i - 1] - d[i] * np.dot(a[i - 1], d[i]))
    L = np.sum(np.linalg.norm(np.diff(p, axis=0), axis=1)); q = (p, d, a, np.cross(d, a)); k = len(meshes); ringed(name, n, radius, na, 1.0, tag, None, None, None, L, lambda st: q)
    meshes[k] = meshes[k][:6] + (None,)
def suckers(l, r, every, span, size, rows=2):
    p, d, a, b = STILL.limbs[l.i]; L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]); at = span[0] * L[-1]
    J, Q, F, U = [], [], [], []; S = few(12, 7)
    while at < span[1] * L[-1]:
        i = min(np.searchsorted(L, at), len(p) - 1); rr = r[i]
        for row in range(rows):
            off = (row - (rows - 1) / 2) * 0.95; j = min(np.searchsorted(L, at + 0.5 * every * rr * (row % 2)), len(p) - 1); q = r[j] * size; m = len(J)
            co, si = -math.cos(off), math.sin(off)                      # (which way it faces, in the limb's two sides)
            for ring, (w, h) in enumerate(((1.0, 0.0), (0.92, 0.38), (0.62, 0.42), (0.42, 0.10), (0.0, 0.05))):
                for g in range(S):
                    t = g / S * TAU; o = r[j] * 0.97 + q * h; y = q * w * math.sin(t); J.append(j); Q.append((o * co + y * si, o * si - y * co, q * w * math.cos(t))); U.append((ring >= 1) * (1.0 - 0.6 * (ring == 4)))
            for ring in range(4):
                for g in range(S): F.append((m + ring*S + g, m + ring*S + (g+1) % S, m + ring*S + S + (g+1) % S, m + ring*S + S + g))
        at += every * max(rr, 0.0035)
    J, Q = np.array(J), np.array(Q)
    fn = lambda st: (lambda c: c[0][J] + Q[:, :1] * c[2][J] + Q[:, 1:2] * c[3][J] + Q[:, 2:] * c[1][J])(st.limbs[l.i]); v = fn(STILL); add('suckers', v, F, v, U, None, fn, ('limb', l.i, J / (l.m - 1), Q, l.length))

STILL = State()
def limbs():
    todo = []       # (all the limbs first, then what's built on them)
    rib = lambda U, T: 1 + 0.05 * np.sin(U * 210) * np.clip(np.cos(T), 0, 1) + 0.12 * np.clip(np.cos(T), 0, 1) ** 8      # (a keel outside, muscle rings)
    any_ = lambda: rnd.uniform(0, TAU)
    arms = []
    for i in range(8):
        a = (i + 0.5) / 8 * TAU; out = np.array([math.cos(a), math.sin(a), 0]); base = out * 0.031 + np.array([0, 0, MOUTH + 0.010]); L = 0.60 * rnd.uniform(0.88, 1.16)
        waves = [(rnd.uniform(0.45, 0.75), rnd.uniform(0.75, 1.1), any_(), any_()), (rnd.uniform(0.35, 0.60), rnd.uniform(1.6, 2.3), any_(), any_())]
        l = Limb('arm', base, out, L, 1.15, waves, few(220, 110), curl=rnd.uniform(1.8, 4.6) * rnd.choice([-1, 1]), hug=-0.22); u = np.linspace(0, 1, l.m); r = 0.0275 * (0.95 * (1 - u) ** 0.95 + 0.05 * (1 - u) ** 0.3) + 0.0004
        arms.append(l); todo.append(lambda l=l, r=r, i=i: (limb_tube(f'arm{i}', l, r, few(24, 16), 1.0, i, rib), suckers(l, r, 0.92, (0.05, 0.93), 0.36)))
        l.vein = r
    for i, s in enumerate((-1, 1)):             # the two long ones, with clubs
        out = np.array([0.62 * s, -0.78, 0]); out /= np.linalg.norm(out); base = out * 0.018 + np.array([0, 0, MOUTH + 0.004])
        l = Limb('tentacle', base, out, 1.05, 0.75, [(0.62, 0.95, 0.6 + 2.4 * i, 0.5 + i), (0.42, 2.1, 2.0 + i, 2.1 + i)], few(300, 150), curl=0.9 * s); u = np.linspace(0, 1, l.m)
        club = sm((u - 0.80) / 0.07) * sm((1.0 - u) / 0.10); r = 0.0088 * (1 - 0.45 * u) * sm((1.004 - u) / 0.02) + 0.0185 * club + 0.0003; l.vein = r
        todo.append(lambda l=l, r=r, i=i, club=club: (limb_tube(f'tentacle{i}', l, r, few(20, 12), 1 - 0.35 * club, 10 + i), suckers(l, r, 0.62, (0.81, 0.975), 0.30, 3)))
    # tendrils: long threads and ribbons from under the mantle's lip, the fins and between the arms
    for i in range(64):
        a = rnd.uniform(0, TAU); out = np.array([math.cos(a), math.sin(a), 0]); kind = i % 4
        if kind < 2: base = out * girth(COLLAR + 0.004) * 0.98 + np.array([0, 0, COLLAR - 0.004]); sp = rnd.uniform(0.25, 0.75)
        elif kind == 2: base = out * 0.020 + np.array([0, 0, MOUTH]); sp = rnd.uniform(0.1, 0.7)
        else: z = rnd.uniform(0.20, 0.36); base = out * girth(z) + np.array([0, 0, z]); sp = rnd.uniform(0.35, 0.6)
        L = rnd.uniform(0.75, 1.55) if kind else rnd.uniform(0.45, 0.9)
        waves = [(rnd.uniform(0.25, 0.60), rnd.uniform(0.6, 1.3), any_(), any_()), (rnd.uniform(0.25, 0.55), rnd.uniform(1.8, 3.8), any_(), any_())]
        l = Limb('tendril', base, out, L, sp, waves, few(200, 84), curl=rnd.uniform(-0.8, 0.8)); u = np.linspace(0, 1, l.m); r = 0.0007 + 0.0022 * rnd.random() ** 2.5; r = r * (1 - u) ** 0.7 + 0.00012
        todo.append(lambda l=l, r=r, i=i, u=u: limb_tube(f'tendril{i}', l, r, few(8, 5), 1.0, 20 + i, None, 1 - 0.92 * u ** 1.5))
    STILL.limbs = curves(np.stack([l.pose() for l in LIMBS]))
    for f in todo: f()
    # the web between the arms: a short veil, its edge hanging in curves
    nu, nw = few(60, 26), few(22, 14); last = arms[0].m - 1; w = np.linspace(0, 1, nw); u = np.linspace(0, 1, nu); far = 0.30 * (1 - 0.62 * np.sin(math.pi * w) ** 0.6); q = u[:, None] * far * last; lo = np.clip(q.astype(int), 0, last - 1); f = (q - lo)[..., None]
    for i in range(8):
        def fn(st, l0=arms[i], l1=arms[(i + 1) % 8]):
            p0, p1 = st.limbs[l0.i][0], st.limbs[l1.i][0]; m = (p0[lo] * (1 - f) + p0[lo + 1] * f) * (1 - w[:, None]) + (p1[lo] * (1 - f) + p1[lo + 1] * f) * w[:, None]
            return (m + unit(m * np.array([1, 1, 0])) * (0.010 * np.sin(math.pi * w) * np.sin(u * math.pi * 0.9)[:, None])[..., None]).reshape(-1, 3)
        v = fn(STILL); add(f'web{i}', v, grid(nu, nw, False), v, np.repeat(u, nw), np.repeat(1 - 0.55 * u, nw), fn, ('web', arms[i].i, arms[(i + 1) % 8].i, (q / last).ravel(), np.tile(w, nu), np.repeat(u, nw)))

def fins():
    for s in (-1, 1):
        nu, nw = few(150, 90), few(110, 56); u = np.linspace(0, 1, nu); w = np.linspace(0, 1, nw); z = 0.225 + (TIP - 0.004 - 0.225) * u; r = girth(z)
        ragged = 0.5 + 0.5 * np.sin(u * 23 + 2.2 * np.sin(u * 9)) * np.cos(u * 41 + s); wide = 0.225 * np.sin(math.pi * np.clip(u, 0, 1) ** 0.72) ** 0.75 * (1 - 0.35 * u) * (0.80 + 0.20 * ragged)
        q, U = w[None, :], u[:, None]; back = 0.24 * q ** 1.8 * (0.55 + 0.75 * ragged[:, None])              # (swept back, in streamers)
        def fn(st, s=s, r=r, wide=wide, back=back, z=z, q=q, U=U):
            b = st.beat; x = r[:, None] * 0.90 + wide[:, None] * q * (1 - 0.10 * np.sin(b))
            y = (0.030 * q + 0.030 * q ** 2) * np.sin(U * 13 - q * 3.2 + s * 0.7 + b) + 0.022 * q ** 2 * np.sin(U * 29 + q * 5 + 1.7 * b) + 0.030 * q ** 1.5 * np.sin(b)
            return warp(np.stack([s * x, y, z[:, None] - back], -1).reshape(-1, 3), st)
        v = fn(STILL); add(f'fin{s}', v, grid(nu, nw, False), v, np.repeat(u, nw), np.tile(1 - w ** 2.2, nu), fn, ('fin', s, np.tile(w, nu), np.repeat(u, nw), np.stack([np.broadcast_to(r[:, None] * 0.90, back.shape), wide[:, None] * q, z[:, None] - back], -1).reshape(-1, 3)))

def inside():
    # its heart: a knot of three lobes in the mantle, and vessels from it to the tip, the eyes and down every limb
    n, m = few(60, 36), few(60, 36); th = np.linspace(0, math.pi, n); ph = np.arange(m) / m * TAU; T, P = np.meshgrid(th, ph, indexing='ij')
    lump = 1 + 0.22 * np.sin(3 * P + 4 * T) * np.sin(T) + 0.12 * np.sin(5 * T - 2 * P)
    v = np.stack([0.017 * lump * np.sin(T) * np.cos(P), 0.017 * lump * np.sin(T) * np.sin(P), 0.155 + 0.034 * lump * np.cos(T)], -1).reshape(-1, 3)
    add('heart', v, grid(n, m, True), v, None, None, lambda st: warp((v - [0, 0, 0.155]) * (1 + st.beatHeart) + [0, 0, 0.155], st), ('heart',))
    def run(pts, r0, r1, k, name='vein'):
        pts = np.asarray(pts, float); t = np.linspace(0, 1, len(pts)); u = np.linspace(0, 1, few(120, 60))
        p = np.stack([spline(u, t, pts[:, c]) for c in range(3)], -1); tube(f'{name}{k}', p, unit(np.gradient(p, axis=0)), np.array([0.3, 1, 0.2]), r0 + (r1 - r0) * u, few(8, 5), k)
    k = 0
    for j in range(9):                          # winding up to the tip and along the mantle
        a = j / 9 * TAU; pts = [(0, 0, 0.16)]
        for q in np.linspace(0.12, 1, 9):
            z = 0.16 + (0.43 - 0.16) * q; w = girth(z) * 0.72 * math.sin(math.pi * min(q * 1.3, 1) ** 0.6 * 0.5 + 0.2); b = a + 2.6 * q + 0.35 * math.sin(9 * q + j)
            pts.append((w * math.cos(b), w * math.sin(b), z))
        run(pts, 0.0013, 0.0002, k); k += 1
    for l in LIMBS[:10]:                        # down through the head into each limb
        b = l.base; run([(0, 0, 0.14), (b[0] * 0.5, b[1] * 0.5, 0.08), (b[0] * 0.55, b[1] * 0.55, 0.02), tuple(b)], 0.0017, 0.0015, k); k += 1
        u = np.linspace(0, 1, l.m); limb_tube(f'pulse{k}', l, np.minimum(0.0015 * (1 - u) ** 0.7 + 0.0001, l.vein * 0.3), few(8, 5), 1.0, k, None, 1 - 0.85 * u); k += 1

def eyes():
    for s in (-1, 1):
        n, m = 48, 64; th = np.linspace(0, math.pi, n); ph = np.arange(m) / m * TAU; T, P = np.meshgrid(th, ph, indexing='ij'); R = 0.0225
        # (looking out to its side and a little ahead)
        look = np.array([s * 0.95, -0.12, 0.10]); look /= np.linalg.norm(look); x = np.cross([0, 0, 1.0], look); x /= np.linalg.norm(x); y = np.cross(look, x)
        d = (np.sin(T) * np.cos(P))[..., None] * x + (np.sin(T) * np.sin(P))[..., None] * y + np.cos(T)[..., None] * look
        c = np.array([s * 0.0475, -0.004, EYES]); v = (c + d * R).reshape(-1, 3)
        rest = np.stack([np.sin(T) * np.cos(P), np.sin(T) * np.sin(P), np.cos(T)], -1).reshape(-1, 3); add(f'eye{s}', v, grid(n, m, True), rest, how=('eye', s, look, x, y))
        # its lids: a thick ring round it
        q = np.arange(97) / 96 * TAU; ring = c + look * R * 0.50 + (np.cos(q)[:, None] * x * 1.02 + np.sin(q)[:, None] * y * 0.86) * R * 0.98
        tube(f'lid{s}', ring, unit(np.gradient(ring, axis=0)), look, np.full(97, 0.0052) * (1 + 0.25 * np.sin(q * 2 + 0.6)), 14, 90 + s)

State.beatHeart = 0.0
body(); limbs(); fins(); inside(); eyes()

def glows():
    for s in (-1, 1):
        n, m = 24, 48; th = np.linspace(0, math.pi, n); ph = np.arange(m) / m * TAU; T, P = np.meshgrid(th, ph, indexing='ij')
        v = np.stack([np.sin(T) * np.cos(P), np.sin(T) * np.sin(P), np.cos(T)], -1).reshape(-1, 3); add(f'halo{s}', v * 0.055 + np.array([s * 0.0475, -0.004, EYES]), grid(n, m, True), v)
glows()
if GAME: exec(compile(open(__file__.replace('build.py', 'game.py')).read(), 'game.py', 'exec')); sys.exit(0)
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
    f = g.m('SUBTRACT', 1.0, lw.outputs['Facing']); e = g.n('ShaderNodeEmission'); g.link(g.ramp(f, stops), e.inputs[0])
    at = g.n('ShaderNodeValue'); at.name = 'beat'; at.outputs[0].default_value = -9; wave = g.m('POWER', 2.718, g.m('MULTIPLY', g.m('POWER', g.m('ABSOLUTE', g.m('DIVIDE', g.m('SUBTRACT', g.attr('along'), at.outputs[0]), 0.16)), 2.0), -1.0))
    g.link(g.m('MULTIPLY', power, g.m('ADD', 1.0, g.m('MULTIPLY', wave, 2.6))), e.inputs[1])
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
M['pulse'] = M['vein']
def halo():
    mat = bpy.data.materials.new('halo'); g = N(nodes(mat)); lw = g.n('ShaderNodeLayerWeight'); lw.inputs[0].default_value = 0.5; ge = g.n('ShaderNodeNewGeometry')
    f = g.m('MULTIPLY', g.m('POWER', g.m('SUBTRACT', 1.0, lw.outputs['Facing']), 3.0), g.m('SUBTRACT', 1.0, ge.outputs['Backfacing']))
    e = g.n('ShaderNodeEmission'); e.inputs[0].default_value = (1.0, 0.01, 0.01, 1); g.link(g.m('MULTIPLY', f, 0.42), e.inputs[1]); a = g.n('ShaderNodeAddShader'); g.link(e, a.inputs[0]); g.link(g.n('ShaderNodeBsdfTransparent'), a.inputs[1])
    g.link(a, g.n('ShaderNodeOutputMaterial').inputs[0]); return mat
M['halo'] = halo()
tris = 0
objs = []
for name, v, f, rest, u, edge, fn in meshes:
    me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], f.tolist()); me.polygons.foreach_set('use_smooth', np.ones(len(f), bool)); tris += 2 * len(f)
    me.attributes.new('rest', 'FLOAT_VECTOR', 'POINT').data.foreach_set('vector', rest.astype(np.float32).ravel())
    me.attributes.new('along', 'FLOAT', 'POINT').data.foreach_set('value', u.astype(np.float32)); me.attributes.new('edge', 'FLOAT', 'POINT').data.foreach_set('value', edge.astype(np.float32))
    me.materials.append(M[name.rstrip('-0123456789')]); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); objs.append((o, v, fn))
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
def aim(at, to, up, lens):
    from mathutils import Matrix
    d = (Vector(to) - Vector(at)).normalized(); x = d.cross(Vector(up)).normalized(); y = x.cross(d); m = Matrix((x, y, -d)).transposed().to_4x4(); m.translation = Vector(at); cam.matrix_world = m; cam.data.lens = lens
if CLIP:
    import os; exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'swim.py')).read(), 'swim.py', 'exec'))
else:
    for name in VIEWS or SHOTS:
        aim(*SHOTS[name]); sc.render.filepath = f'{OUT}/{name}.png'; bpy.ops.render.render(write_still=True)
