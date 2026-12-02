"""Kessler Swarm Pod: a cluster-munition canister after the MLRS's M26 rocket and the CBU-97 dispenser (4 m long, 0.28 m
across) in olive drab. Its payload section is three long panels with grooved seams, rivet rows and red cutting cords
along them, hazard stripes at its back end and a yellow live-munition band at its front; two steel straps with
buckles hold it closed. A small off-white radar radome on the nose, four small canards, four swept tail fins and a
boat-tail nozzle. Stencilled on each side, in three well-spaced lines: "KESSLER SWARM POD", "500 X TUNGSTEN DARTS", "PANELS
SEPARATE IN FLIGHT".

Run with tools/model.py KesslerPod. Writes model.mu, KesslerPod.png (+_NRM).

Axes (Blender): +Y forward, +Z up (the rail). Texture (2048 x 2048): v 0-0.5 the body (u along it, v round it from the
top), v 0.75-1 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from mathutils import Vector

import mulib
from mulib import P, revolve, cap, fin, box

R = 0.14
Y_TAIL, Y_TIP = -2.05, 1.95
Y_BOAT, Y_NOSE = -1.8, 1.15             # the boat-tail starts / the ogive starts
Y_RADOME = 1.55
PAY0, PAY1 = -1.25, 1.0                 # the payload section (the panels)
SEAMS = [math.radians(a) for a in (45, 135, 225, 315)]     # the four panels' seams, as angles from the top
STRAPS = [-1.0, 0.75]
Y_TEX0, L_TEX = -2.1, 4.1
SEG = 48
SW = {'olive': 0, 'steel': 1, 'dark': 2, 'inside': 3, 'radome': 4, 'yellow': 5, 'red': 6, 'fin': 7}
OLIVE = np.array([0.25, 0.28, 0.17]); YELLOW = np.array([0.85, 0.68, 0.1]); STENCIL = np.array([0.9, 0.88, 0.72])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), (y - Y_TAIL) / (Y_TIP - Y_TAIL))


def r_at(y):
    if y >= Y_NOSE:
        t = min(1.0, (y - Y_NOSE) / (Y_TIP - Y_NOSE))
        return max(0.012, R * (1 - t ** 1.9) ** 0.62)
    if y >= Y_BOAT: return R
    s = (y - Y_BOAT) / (Y_TAIL - Y_BOAT)
    return R - (R - 0.105) * s ** 1.5

# ---------------------------------------------------------------- texture

def texture(out):
    N = 2048
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32)
    px_u, px_v = N / L_TEX, 0.47 * N / (2 * math.pi * R)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    def row(a): return int(round((0.01 + a / (2 * math.pi) * 0.47) * N))
    body = alb[:1024]; bh = hg[:1024]; body[:] = OLIVE; gl[:1024] = 0.3
    # Live-munition band, the radome (off-white, behind a dark ring), the boat-tail a little scorched.
    body[:, col(1.05):col(1.11)] = YELLOW
    body[:, col(Y_RADOME):] = (0.78, 0.76, 0.69); gl[:1024, col(Y_RADOME):] = 0.5
    body[:, col(Y_RADOME - 0.025):col(Y_RADOME)] = (0.08, 0.08, 0.08)
    body[:, :col(Y_BOAT + 0.05)] *= 0.75
    # Hazard stripes at the payload's back end.
    yy, xx = np.mgrid[0:1024, 0:N]
    stripe = ((xx / px_u + yy / px_v) / 0.06).astype(int) % 2 == 0
    zone = (xx >= col(PAY0 - 0.09)) & (xx < col(PAY0 - 0.02))
    body[zone & stripe] = YELLOW; body[zone & ~stripe] = (0.05, 0.05, 0.05)
    # Section joints, grooved.
    for y in (PAY0, PAY1, Y_BOAT, Y_NOSE, -1.55):
        c = col(y); bh[:, c - 2:c + 2] -= 3; body[:, c - 2:c + 2] *= 0.45
    # The panels' seams: a groove, a red cutting cord beside it, a rivet row each side; bolts at the ends.
    c0, c1 = col(PAY0), col(PAY1)
    for a in SEAMS:
        r0 = row(a)
        bh[r0 - 2:r0 + 2, c0:c1] -= 3; body[r0 - 2:r0 + 2, c0:c1] *= 0.4
        rc = r0 + int(0.008 * px_v); body[rc:rc + 4, c0:c1] = (0.55, 0.08, 0.06)
        for side in (-1, 1):
            rr = r0 + side * int(0.02 * px_v)
            for y in np.arange(PAY0 + 0.04, PAY1 - 0.02, 0.07):
                d = (xx[rr - 6:rr + 7, :] - col(y)) ** 2 + (yy[rr - 6:rr + 7, :] - rr) ** 2
                m = d < 25
                body[rr - 6:rr + 7][m] *= 0.7; bh[rr - 6:rr + 7][m] += 2
        for y in (PAY0 + 0.015, PAY1 - 0.015):
            d = (xx - col(y)) ** 2 + (yy - r0) ** 2
            body[d < 100] = (0.12, 0.12, 0.12); bh[d < 100] += 3
    # Stencils on both sides. (+X is 3/2 pi from the top: there u runs forward and v up; on -X both run the other way,
    # so its text is turned half round.)
    # (each side's text on the panel between two seams: three lines 5.2, 3.4 and 2.4 cm tall with 2.6 cm between them,
    # clear of the rivet rows 9 cm either side of the panel's middle)
    cu, cv = 0.0105 * px_u, 0.00743 * px_v
    for a, flip in ((3 * math.pi / 2, False), (math.pi / 2, True)):
        s = (1 if not flip else -1) * px_v
        mulib.stencil(body, "KESSLER SWARM POD", col(-0.85), row(a) + s * 0.055, cu, cv, STENCIL, flip)
        mulib.stencil(body, "500 X TUNGSTEN DARTS", col(-0.85), row(a) - s * 0.014, cu * 0.65, cv * 0.65, STENCIL, flip)
        mulib.stencil(body, "PANELS SEPARATE IN FLIGHT", col(-0.85), row(a) - s * 0.069, cu * 0.46, cv * 0.46, YELLOW, flip)
    # Grime: blotches and streaks running back.
    grime = mulib.value_noise(1024, N, 24, 31) * 0.6 + mulib.value_noise(1024, N, 90, 32) * 0.4
    body *= (0.82 + 0.3 * grime)[..., None]
    # Swatches.
    w = N // 8
    for name, c, g in (('olive', OLIVE, 0.3), ('steel', (0.45, 0.46, 0.47), 0.6), ('dark', (0.08, 0.08, 0.08), 0.3), ('inside', (0.03, 0.03, 0.03), 0.1),
                       ('radome', (0.78, 0.76, 0.69), 0.5), ('yellow', YELLOW, 0.4), ('red', (0.55, 0.08, 0.06), 0.4), ('fin', OLIVE * 0.85, 0.3)):
        k = SW[name]; alb[1536:, k * w:(k + 1) * w] = c; gl[1536:, k * w:(k + 1) * w] = g
    main = mulib.save_png('KesslerPod', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('KesslerPod_NRM', mulib.normal_map(hg, 0.35), out, data=True)
    return main, nrm

# ---------------------------------------------------------------- geometry

def body(b):
    revolve(b, [(Y_TAIL, 0.075), (Y_TAIL, 0.105)], sw_any('dark'), False, seg=SEG)              # (the nozzle's rim)
    revolve(b, [(Y_TAIL + 0.12, 0.075), (Y_TAIL, 0.075)], sw_any('inside'), True, seg=SEG)
    cap(b, [b.v(P(Y_TAIL + 0.12, 0.075, 2 * math.pi * j / SEG)) for j in range(SEG)], (0, Y_TAIL + 0.12, 0), sw('inside'), Vector((0, -1, 0)))
    ys = [Y_TAIL + k * (Y_BOAT - Y_TAIL) / 6 for k in range(7)] + [Y_BOAT + k * (Y_NOSE - Y_BOAT) / 12 for k in range(1, 13)] + \
         [Y_NOSE + k * (Y_TIP - 0.004 - Y_NOSE) / 20 for k in range(1, 21)]
    rings = revolve(b, [(y, r_at(y)) for y in ys], body_uv, True, seg=SEG)
    cap(b, rings[-1], (0, Y_TIP, 0), body_uv(Y_TIP - 0.01, 0.1), Vector((0, 1, 0)))


def straps(b):
    """Two steel straps round the canister, each with a buckle on the right side."""
    for y in STRAPS:
        revolve(b, [(y - 0.03, R - 0.001), (y - 0.026, R + 0.007), (y + 0.026, R + 0.007), (y + 0.03, R - 0.001)], sw_any('steel'), False, seg=SEG)
        box(b, (R + 0.013, y, 0), (0.016, 0.075, 0.06), sw('steel', 0.3, 0.3))
        box(b, (R + 0.021, y, 0), (0.006, 0.04, 0.03), sw('dark'))


def lugs(b):
    """The hooks it hangs from."""
    for y in (-0.4, 0.2):
        box(b, (0, y, R + 0.012), (0.04, 0.07, 0.03), sw('steel'))


def fins(b):
    side = lambda y, r: sw('fin', (y - Y_TAIL) / 0.5, (r - R) / 0.25)
    root = [(y, r_at(y) - 0.004) for y in (Y_TAIL + 0.04, -1.98, -1.9, -1.8, -1.6)]
    for k in range(4):
        th = math.radians(45 + 90 * k)
        fin(b, th, root, [(-1.84, R + 0.21), (Y_TAIL + 0.04, R + 0.21)], 0.014, side, sw('dark'))
        fin(b, th, [(0.86, R - 0.003), (1.02, R - 0.003)], [(0.97, R + 0.07), (0.9, R + 0.07)], 0.009, side, sw('dark'))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm = texture(out)
    mat = mulib.ksp_material('KesslerPod', tex, nrm, spec=0.3, shininess=0.3)
    model = mulib.root('model')
    b = mulib.Builder(); body(b); straps(b); lugs(b); fins(b)
    print(f'Kessler pod: {b.tris()} triangles.')
    mulib.mesh_object('KesslerPod', b.bm, mat, model)
    for name in ('boostTransform', 'exhaustTransform'):
        mulib.empty(name, model, (0, Y_TAIL + 0.03, 0), (math.radians(90), 0, 0))
    pts = [P(y, r_at(y) + 0.002, 2 * math.pi * j / 12) for y in [Y_TAIL + k * (Y_TIP - 0.02 - Y_TAIL) / 20 for k in range(21)] for j in range(12)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        mulib.render_previews(o['preview'], [
            ('kessler-side.png', (8.0, 0.2, 1.6), None, (0, 0, 0)),
            ('kessler-front.png', (1.3, 3.4, 0.8), None, (0, 0.9, 0)),
            ('kessler-rear.png', (-1.5, -3.6, 1.0), None, (0, -1.2, 0)),
            ('kessler-panels.png', (0.9, -0.5, 0.75), None, (0, -0.4, 0)),
        ])


main()
