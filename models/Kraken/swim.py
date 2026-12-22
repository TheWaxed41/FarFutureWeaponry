# How the Kraken swims (run by build.py --clip). Bursts: its arms spread and its mantle fills; they snap shut, it empties, and it
# shoots ahead; then it glides, everything streaming behind. Its tentacles and tendrils are ropes in still water, held by muscle near the root; its arms are all muscle.
# Plain sums, no Blender in the moving part: the game does the same.
FPS, SECONDS, BURST = 30, 16.0, 2.8
FIRST, LAST = int(VIEWS[0]), int(VIEWS[1]); STEP = int(VIEWS[2]) if len(VIEWS) > 2 else 1

# ---- The bursts: c, how far through one (0: the stroke) ----
def opened(t):
    """How far its arms are spread: 1 wide, -1 shut tight. They open slowly and shut in a fifth of a second."""
    c = (np.asarray(t) / BURST) % 1.0
    return np.where(c < 0.10, 1 - 2 * sm(c / 0.10), -1 + 2 * sm((c - 0.10) / 0.86))
def speed(t):       # (lengths a second)
    c = (t / BURST) % 1.0; before = math.exp(-(1.0 - 0.06) * BURST / 1.15); return 0.26 + 1.05 * ((c / 0.06) * (1 - before) + before if c < 0.06 else math.exp(-(c - 0.06) * BURST / 1.15))
def breath(t): o = float(opened(t)); return 0.10 * o if o > 0 else 0.085 * o

# ---- Its way: weaving loops round the core ----
def way(s):
    a = s / 1.42; r = 1.42 + 0.16 * math.sin(1.7 * a + 0.4); z = 0.34 * math.sin(a + 0.6) + 0.12 * math.sin(2.3 * a)
    return np.array([r * math.cos(a), r * math.sin(a), z])
def frame(s):
    p = way(s); h = unit(way(s + 0.03) - way(s - 0.03)); out = unit(p * [1, 1, 0.4]); x = unit(out - h * np.dot(out, h)); return p, np.stack([x, np.cross(h, x), h], 1)
def turning(s):     # which way, and how hard, its path bends (in its own frame)
    p, B = frame(s); k = (unit(way(s + 0.13) - way(s + 0.07)) - unit(way(s - 0.07) - way(s - 0.13))) / 0.2; return B.T @ k

U = np.linspace(0, 1, NODES)
kind = np.array([l.kind for l in LIMBS]); seg = np.array([np.linalg.norm(np.diff(l.pose(), axis=0), axis=1) for l in LIMBS])
root = {'arm': 0.30, 'tentacle': 0.20, 'tendril': 0.16}; tip = {'arm': 0.020, 'tentacle': 0.006, 'tendril': 0.0022}
hold = np.stack([tip[k] + (root[k] - tip[k]) * np.exp(-U / (0.26 if k == 'arm' else 0.09)) for k in kind])[..., None]
# Its arms are thick and all muscle: no ropes. Each stretch of one turns towards the way its muscles would have it, the slower
# the nearer its end, and the water going by bends it back. That can't swing past, so an arm's end only curls as the arm moves.
ARMS = kind == 'arm'
quick = (6 + 23 * np.exp(-U[1:] / 0.28) + 10 * sm((U[1:] - 0.5) / 0.3))[None, :, None]; swept = (0.55 * sm(U[1:] / 0.9))[None, :, None]
MID = 15; end = sm((U[1:] - 0.52) / 0.26)[None, :, None]     # (past here it goes by where the arm is, not where it should be)
PASS = 17.0         # (how fast its movement runs on down it, stretch to stretch: its end comes along about 0.6 s behind)
LOOSE, MOST = 7.0, 0.45     # (how many times over each stretch of an arm's end bends for lagging the one before, and the most it can: radians)
def lagging(go):        # how far each stretch lags, as a turn about an axis, that many times over: more towards the tip, each eased off towards the most
    w = np.cross(go[:, :-1], go[:, 1:]); n = np.linalg.norm(w, axis=-1, keepdims=True); more = np.linspace(0.6, 1.5, w.shape[1])[None, :, None]
    turn = MOST * more * np.tanh(LOOSE * np.arctan2(n, (go[:, :-1] * go[:, 1:]).sum(-1, keepdims=True)) / MOST); return np.concatenate([np.zeros_like(w[:, :1]), np.cumsum(w / (n + 1e-9) * turn, 1)], 1)
SHARP = 0.42           # (the most an arm bends from one stretch to the next, eased off towards it: a curve, never a corner)
def eased(d):           # the same arm, its bends spread along it and none too sharp
    for i in range(6): d = unit(np.concatenate([d[:, :1], d[:, 1:-1] + 0.5 * (d[:, :-2] + d[:, 2:]), d[:, -1:] * 1.5 + 0.5 * d[:, -2:-1]], 1))
    out = [d[:, 0]]
    for i in range(1, d.shape[1]):
        w = np.cross(d[:, i - 1], d[:, i]); n = np.linalg.norm(w, axis=-1, keepdims=True); a = np.arctan2(n, (d[:, i - 1] * d[:, i]).sum(-1, keepdims=True)); w = w / (n + 1e-9)
        if i > 1: w = turned(w, d[:, i - 1], out[-1])
        out.append(unit(about(out[-1], w * SHARP * np.tanh(a / SHARP))))
    return np.stack(out, 1)
def about(v, w):        # v, turned by w
    n = np.linalg.norm(w, axis=-1, keepdims=True); k = w / (n + 1e-9); return v * np.cos(n) + np.cross(k, v) * np.sin(n) + k * (k * v).sum(-1, keepdims=True) * (1 - np.cos(n))
def turned(v, a, b):    # v, turned as a would be to point along b
    w = np.cross(a, b); return v + np.cross(w, v) + np.cross(w, np.cross(w, v)) / np.maximum(1 + (a * b).sum(-1, keepdims=True), 0.05)
BASES = np.stack([l.base for l in LIMBS])
class Swim:
    SUB = 4
    def __init__(s): s.t = -6.0; s.s = 0.0; s.x = None; s.bend = np.zeros(3); s.step(0)
    def pose(s):
        B = s.B; st = State(); st.breath = breath(s.t); st.bend = (s.bend[0] * 0.35, s.bend[1] * 0.35); shift = warp(BASES, st) - BASES
        return np.stack([l.pose(lambda u: opened(s.t - 0.42 * u), s.t) for l in LIMBS]) + shift[:, None]
    def step(s, n=1):
        dt = 1 / FPS / s.SUB
        for f in range(max(n, 1)):
            s.p, s.B = frame(s.s); mine = s.pose()
            if s.x is None: s.x = mine @ s.B.T + s.p; s.old = s.x.copy(); s.d = unit(np.diff(s.x[ARMS], axis=1)); s.go = np.repeat(s.d[:, MID:MID+1], NODES - 1 - MID, 1); return
            for k in range(s.SUB):
                s.t += dt; s.s += speed(s.t) * dt; s.p, s.B = frame(s.s); s.bend += (turning(s.s) - s.bend) * min(1, dt * 3)
                want = mine @ s.B.T + s.p
                v = (s.x - s.old) * 0.905; s.old = s.x.copy(); x = s.x + v           # (the water slows it)
                x = x + (want - x) * hold
                x[:, 1:-1] += 0.10 * ((x[:, :-2] + x[:, 2:]) / 2 - x[:, 1:-1])         # (stiff enough not to kink)
                x[:, 0] = want[:, 0]
                for i in range(1, NODES): d = x[:, i] - x[:, i - 1]; x[:, i] = x[:, i - 1] + d * (seg[:, i - 1] / (np.linalg.norm(d, axis=1) + 1e-12))[:, None]
                m = unit(np.diff(want[ARMS], axis=1)); to = unit(m - s.B[:, 2] * speed(s.t) * swept); s.go[:, 0] = s.d[:, MID]
                for i in range(1, s.go.shape[1]): s.go[:, i] = unit(s.go[:, i] + (s.go[:, i - 1] - s.go[:, i]) * (1 - math.exp(-PASS * dt)))
                w = lagging(s.go); w = np.concatenate([np.repeat(w[:, :1], MID, 1), w], 1); to = unit(to + (about(turned(m, m[:, MID:MID+1], s.d[:, MID:MID+1]), w) - to) * end); to = eased(to); s.d = unit(s.d + (to - s.d) * (1 - np.exp(-quick * dt)))
                x[ARMS, 1:] = x[ARMS, :1] + np.cumsum(s.d * seg[ARMS][..., None], axis=1)
                s.x = x
    def state(s):
        st = State(); c = (s.t / BURST) % 1.0; st.breath = breath(s.t); st.bend = (s.bend[0] * 0.35, s.bend[1] * 0.35); st.beat = s.t * 3.0; st.beatHeart = 0.22 * math.exp(-((c - 0.05) / 0.07) ** 2)
        st.limbs = curves((s.x - s.p) @ s.B); return st

# ---- The scene: the core, and two shots ----
from mathutils import Matrix
rig = bpy.data.objects.new('kraken', None); sc.collection.objects.link(rig)
for o, v, fn in objs: o.parent = rig
bpy.ops.mesh.primitive_uv_sphere_add(segments=96, ring_count=48, radius=0.1); core = bpy.context.object; bpy.ops.object.shade_smooth()
mat = bpy.data.materials.new('core'); g = N(nodes(mat)); tn = g.n('ShaderNodeTexNoise'); tn.inputs['Scale'].default_value = 34; tn.inputs['Detail'].default_value = 8; tn.inputs['Distortion'].default_value = 1.2
co_ = g.n('ShaderNodeTexCoord'); g.link(co_.outputs['Object'], tn.inputs['Vector']); e = g.n('ShaderNodeEmission'); g.link(g.ramp(tn.outputs['Fac'], [(0.42, (0.015, 0.004, 0.001)), (0.52, (0.6, 0.06, 0.005)), (0.66, (1.0, 0.36, 0.05))]), e.inputs[0]); e.inputs[1].default_value = 1.3; g.link(e, g.n('ShaderNodeOutputMaterial').inputs[0]); core.data.materials.append(mat)
lp = bpy.data.objects.new('glow', bpy.data.lights.new('glow', 'POINT')); lp.data.energy = 14; lp.data.color = (1, 0.42, 0.12); lp.data.shadow_soft_size = 0.1; sc.collection.objects.link(lp)
beats = [m.node_tree.nodes['beat'].outputs[0] for m in M.values() if 'beat' in m.node_tree.nodes]
sc.render.resolution_x, sc.render.resolution_y = (640, 360) if DRAFT else (1280, 720); sc.cycles.samples = 8 if DRAFT else 20; sc.render.use_persistent_data = True

sw = Swim(); sw.step(int(6 * FPS)); s0 = sw.s; drift = np.mean([speed(q) for q in np.linspace(0, BURST, 400)])
def shot(f):
    t = f / FPS; mean = s0 + drift * t - 0.05
    if t < SECONDS / 2:         # alongside, at its usual speed: it shoots ahead with each stroke and falls back
        p, B = frame(mean + 0.02); k = t / (SECONDS / 2); return p + B @ np.array([1.95 - 0.35 * k, 0.65 - 0.85 * k, 0.85 - 1.15 * k]), p, B[:, 1] * 0.94 + B[:, 0] * 0.1, 40
    return np.array([-1.5, -3.5, 1.1]), 0.72 * way(mean), (0, 0, 1), 52        # from outside, as it goes round
for f in range(0, LAST + 1):
    if f:
        was = sw.x.copy(); sw.step(); go = np.linalg.norm(sw.x - was, axis=-1).max(); most = max(globals().get('most', 0), go)
        if f == LAST: print(f'SWIM farthest any point moved in a frame: {most:.3f}; body {speed(sw.t) / FPS:.3f}, at most {1.31 / FPS:.3f}')
    if f < FIRST or (f - FIRST) % STEP: continue
    st = sw.state(); rig.matrix_world = Matrix.Translation(Vector(sw.p)) @ Matrix(sw.B.tolist()).to_4x4()
    for o, v, fn in objs: o.data.vertices.foreach_set('co', (fn(st) if fn else warp(v, st)).astype(np.float32).ravel()); o.data.update()
    c = (sw.t / BURST) % 1.0
    for b in beats: b.default_value = c * 2.6 - 0.15
    aim(*shot(f)); sc.render.filepath = f'{OUT}/f{f:04d}.png'; bpy.ops.render.render(write_still=True)
