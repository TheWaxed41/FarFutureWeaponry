"""Blue Rinse: after HBM's Nuclear Tech "The Blue Rinse" (solinium bomb), with more detail: a grey cylinder with a
rounded nose, a teal ring near the nose, raised collar bands joined by four thin straps, a big "SOL" stencil, a tapered
tail with four long thin fins. The teal ring and thin teal lines along the collars glow, pulsing brighter once it's
armed (ModuleFFWArmGlow). 2.6 m long, 0.54 m across.

Run with tools/model.py BlueRinseBomb. Axes (Blender): +Y forward, +Z up (the rail). Texture (2048 x 2048): rows of
v 0-0.5 the body (u along it, v round it from the top), v 0.75-1 swatches in eight columns.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from mathutils import Vector

import mulib
from mulib import P, revolve, cap, fin, box, bar

R = 0.27
Y_TIP, Y_NOSE = 1.3, 1.0                  # nose tip / where the nose meets the body
Y_TAIL0, Y_TAIL = -0.6, -1.25             # tail cone from / to
Y_TEX0, L_TEX = -1.4, 2.8
COLLARS = [(0.82, 0.92), (0.06, 0.16), (-0.6, -0.5)]     # raised bands
TEAL_RING = (0.94, 0.99)                  # the glowing ring, between the front collar and the nose
SEG = 48
SEED = 327
SW = {'grey': 0, 'dark': 1, 'teal': 2, 'metal': 3, 'fin': 4}
GREY = np.array([0.55, 0.57, 0.6]); DARK = np.array([0.36, 0.37, 0.4]); TEAL = np.array([0.1, 0.62, 0.68])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))


def r_at(y):
    if y > Y_NOSE:
        s = (y - Y_NOSE) / (Y_TIP - Y_NOSE)
        return R * math.sqrt(max(0, 1 - s * s)) * 0.98 + 0.002
    if y >= Y_TAIL0: return R
    s = (y - Y_TAIL0) / (Y_TAIL - Y_TAIL0)
    return R - (R - 0.12) * s


def texture(out):
    N = 2048
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32); em = np.zeros((N, N, 3), np.float32)
    px_u = N / L_TEX; px_v = 0.47 * N / (2 * math.pi * R)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    def row(theta): return int(round((0.01 + ((theta - math.pi / 2) % (2 * math.pi)) / (2 * math.pi) * 0.47) * N))
    body = alb[:1024]; body[:] = GREY; gl[:1024] = 0.45
    for a, b in COLLARS: body[:, col(a):col(b)] = DARK
    body[:, col(TEAL_RING[0]):col(TEAL_RING[1])] = TEAL; em[:1024, col(TEAL_RING[0]):col(TEAL_RING[1])] = TEAL * 1.4
    # Thin teal lines just inside each collar's edges (the "armed" glow runs along them).
    for a, b in COLLARS:
        for c in (col(a) - 10, col(b) + 6):
            body[:, c:c + 4] = TEAL; em[:1024, c:c + 4] = TEAL * 1.2; hg[:1024, c:c + 4] = -1.5
    # Panel lines and bolts along the body sections.
    for y in (0.45, -0.25, 0.65):
        c = col(y); hg[:1024, c - 1:c + 2] -= 2; body[:, c - 1:c + 2] *= 0.75
    yy, xx = np.mgrid[0:1024, 0:N]
    for y in (0.79, 0.19, 0.03, -0.47):
        cx = col(y)
        for k in range(16):
            cy = row(2 * math.pi * (k + 0.5) / 16)
            sub = (slice(max(cy - 12, 0), cy + 12), slice(cx - 6, cx + 6))
            d = np.sqrt(((xx[sub] - cx) / px_u) ** 2 + ((yy[sub] - cy) / px_v) ** 2)
            m = d < 0.008
            hg[sub][m] += 1.5; body[sub][m] *= 0.85
    # "SOL", big, on each side (dark teal).
    cu, cv = 0.045 * px_u, 0.042 * px_v
    mulib.stencil(body, "SOL", col(-0.42), row(0.0), cu, cv, (0.07, 0.24, 0.3))
    mulib.stencil(body, "SOL", col(-0.42), row(math.pi), cu, cv, (0.07, 0.24, 0.3), flip=True)
    body *= (0.94 + 0.12 * mulib.value_noise(1024, N, 40, SEED))[..., None]
    w = N // 8
    for name, c, g in (('grey', GREY, 0.45), ('dark', DARK, 0.4), ('teal', TEAL, 0.5), ('metal', (0.42, 0.43, 0.46), 0.6), ('fin', (0.5, 0.52, 0.55), 0.45)):
        k = SW[name]; alb[1536:, k * w:(k + 1) * w] = c; gl[1536:, k * w:(k + 1) * w] = g
    k = SW['teal']; em[1536:, k * w:(k + 1) * w] = TEAL * 1.4
    main = mulib.save_png('BlueRinse', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('BlueRinse_NRM', mulib.normal_map(hg, 0.3), out, data=True)
    glow = mulib.save_png('BlueRinse_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow


def build(b):
    # The body: tail cap, tail cone, cylinder, rounded nose.
    ys = [Y_TAIL + (Y_TAIL0 - Y_TAIL) * k / 6 for k in range(6)] + [Y_TAIL0 + (Y_NOSE - Y_TAIL0) * k / 12 for k in range(12)] + \
         [Y_NOSE + (Y_TIP - 0.004 - Y_NOSE) * math.sin(math.pi / 2 * k / 12) for k in range(13)]
    rings = revolve(b, [(y, r_at(y)) for y in ys], body_uv, True, seg=SEG)
    cap(b, rings[0], (0, Y_TAIL, 0), sw('metal'), Vector((0, -1, 0)))
    cap(b, rings[-1], (0, Y_TIP, 0), body_uv(Y_TIP, 0.1), Vector((0, 1, 0)))
    # Raised collars (a step up, a band, a step down) and the teal ring.
    def band(y0, y1, h, uvname):
        u = lambda y, a: sw(uvname, a / 6.3, 0.5)
        revolve(b, [(y0, R), (y0, R + h)], u, False, seg=SEG)            # (outward at y0: faces back)
        revolve(b, [(y0, R + h), (y1, R + h)], body_uv, True, seg=SEG)
        revolve(b, [(y1, R + h), (y1, R)], u, False, seg=SEG)            # (inward at y1: faces forward)
    for a, c in COLLARS: band(a, c, 0.014, 'dark')
    band(TEAL_RING[0], TEAL_RING[1], 0.006, 'teal')
    # Four thin straps between the collars (at 45 degrees: clear of the rail on top).
    for k in range(4):
        th = math.radians(45 + 90 * k)
        out = Vector((math.cos(th), 0, math.sin(th))); side = Vector((-math.sin(th), 0, math.cos(th)))
        for y0, y1 in ((COLLARS[1][1], COLLARS[0][0]), (COLLARS[2][1], COLLARS[1][0])):
            box(b, Vector((0, (y0 + y1) / 2, 0)) + out * (R + 0.005), (y1 - y0, 0.022, 0.012), sw('dark'), (Vector((0, 1, 0)), side, out))
    # Long thin fins along the tail cone.
    root = [(y, r_at(y) - 0.006) for y in [Y_TAIL + 0.02 + (Y_TAIL0 + 0.05 - Y_TAIL - 0.02) * k / 6 for k in range(7)]]
    for k in range(4):
        fin(b, math.radians(45 + 90 * k), root, [(-1.0, 0.52), (-1.32, 0.52)], 0.016,
            lambda y, r: sw('fin', (y + 1.4) * 1.5, (r - 0.1) * 2), sw('fin'))
    # Lugs on top.
    for y in (-0.25, 0.35): box(b, (0, y, R + 0.016), (0.07, 0.06, 0.04), sw('metal'))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('BlueRinse', tex, nrm, glow, spec=0.5, shininess=0.4)
    model = mulib.root('model')
    b = mulib.Builder(); build(b)
    print(f'Blue Rinse: {b.tris()} triangles.')
    mulib.mesh_object('BlueRinse', b.bm, mat, model)
    pts = [P(y, max(0.05, r_at(y)) + 0.01, 2 * math.pi * j / 10) for y in [Y_TAIL + k * (Y_TIP - Y_TAIL) / 12 for k in range(13)] for j in range(10)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        def g(k): return lambda: bsdf.inputs['Emission Strength'].__setattr__('default_value', k)
        mulib.render_previews(o['preview'], [('bluerinse-side.png', (3.2, 1.0, 0.9), g(1), (0, 0, 0)),
                                             ('bluerinse-reference.png', (2.4, 2.6, 1.4), g(1), (0, 0, 0)),
                                             ('bluerinse-tail.png', (1.6, -3.0, 0.8), g(3), (0, -0.7, 0))])


main()
