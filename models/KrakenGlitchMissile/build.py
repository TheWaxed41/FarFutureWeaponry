"""K.R.A.K.E.N. Missile, "Glitched Maverick": BDArmory's AGM-65 Maverick (2.5 m long, 0.3 m across: a round glass
seeker dome, long-chord delta wings over the rear body, small tail fins) caught mid-glitch. Black with Jool-green
bands; the body is cut into four sections (motor with the wings and fins, warhead, guidance, seeker), each knocked a few
degrees and a centimetre or two out of line, with gaps between them through which a Jool-green glowing core shows.
Once fired, ModuleFFWGlitch makes the sections jerk about their skewed rest (each "glitch" transform); the core glows
brighter (ModuleFFWArmGlow). Stencilled "KRAKEN" in green on both sides, and a few blocks of colour-shifted "glitch"
paint.

Run with tools/model.py KrakenGlitchMissile. Writes model.mu, KrakenGlitch.png (+_NRM, _Emissive, KrakenGlass.png).

Axes (Blender): +Y forward, +Z up (the rail). Texture (2048 x 2048): v 0-0.5 the body (u along it, v round it from the
top), v 0.75-1 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
import numpy as np
from mathutils import Vector, Euler

import mulib
from mulib import P, revolve, cap, fin

R = 0.15
Y_TAIL, Y_TIP = -1.25, 1.25
Y_DOME = 1.1                              # the glass dome (a hemisphere) starts here
CH = 0.012                                # the chamfer at each section's ends
# The sections (y from, y to), and how each is knocked out of line: (x, z) shift in metres, (pitch, roll, yaw) degrees.
SECTIONS = [
    ('motor', -1.25, -0.35, (0.0, 0.0), (0.0, 0.0, 0.0)),
    ('warhead', -0.33, 0.2, (0.012, 0.004), (2.5, 9.0, 0.0)),
    ('guidance', 0.22, 0.72, (-0.006, -0.015), (0.0, -6.0, -3.0)),
    ('seeker', 0.74, Y_DOME, (-0.01, 0.008), (-2.0, -14.0, 1.5)),
]
CORE = (-0.37, 0.76, 0.118)               # the glowing core inside: from, to, radius
Y_TEX0, L_TEX = -1.3, 2.6
SEG = 40
SW = {'black': 0, 'seam': 1, 'green': 2, 'inside': 3, 'eye': 4, 'fin': 5, 'core': 6, 'metal': 7}
BLACK = np.array([0.07, 0.075, 0.08]); JOOL = np.array([0.42, 0.78, 0.22]); CORE_GLOW = np.array([0.45, 1.0, 0.35])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))
def sw_any(name, y0=Y_TAIL, y1=Y_TIP): return lambda y, a: sw(name, a / (2 * math.pi), (y - y0) / (y1 - y0))

# ---------------------------------------------------------------- texture

def texture(out):
    N = 2048
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32); em = np.zeros((N, N, 3), np.float32)
    px_u, px_v = N / L_TEX, 0.47 * N / (2 * math.pi * R)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    def row(theta):                                   # theta from +X towards +Z, as in the geometry
        a = (theta - math.pi / 2) % (2 * math.pi)
        return int(round((0.01 + a / (2 * math.pi) * 0.47) * N))
    body = alb[:1024]; body[:] = BLACK; gl[:1024] = 0.5
    # Jool-green bands: round the warhead, behind the seeker, and the tail ring.
    for a, b in ((-0.06, 0.04), (0.78, 0.83), (-1.24, -1.2)):
        body[:, col(a):col(b)] = JOOL
    # Panel joints (grooves) on the motor and guidance sections.
    for y in (-0.9, -0.6, 0.47):
        c = col(y); hg[:1024, c - 1:c + 2] -= 2; body[:, c - 1:c + 2] *= 0.55
    # Glitch paint: a few blocks (15-25 cm) where the paint is torn into colour-shifted scanlines.
    rng = np.random.default_rng(1998)
    for y0, theta, w, h in ((-0.88, 0.0, 0.2, 0.07), (0.3, math.pi, 0.18, 0.06), (-0.2, math.pi * 1.5, 0.2, 0.08),
                            (0.55, 0.0, 0.15, 0.05), (-1.0, math.pi, 0.16, 0.06), (0.9, math.pi * 0.5, 0.14, 0.05)):
        r0, c0 = row(theta) - int(h * px_v / 2), col(y0)
        hgt, wid = int(h * px_v), int(w * px_u)
        lines = 6
        for k in range(lines):
            a = r0 + k * hgt // lines; b = r0 + (k + 1) * hgt // lines
            shift = int(rng.integers(-wid // 4, wid // 4))
            tint = [JOOL, np.array([0.75, 0.15, 0.7]), np.array([0.2, 0.25, 0.28]), JOOL * 0.6][int(rng.integers(0, 4))]
            body[max(a, 0):b, max(c0 + shift, 0):c0 + shift + wid] = tint
    # The name in green, on each side, on the guidance section; the maker small on the motor.
    for theta, flip in ((0.0, False), (math.pi, True)):
        mulib.stencil(body, 'KRAKEN', col(0.27), row(theta), 0.012 * px_u, 0.011 * px_v, JOOL, flip)
        mulib.stencil(body, 'BOBRIGH', col(-0.55), row(theta), 0.006 * px_u, 0.0055 * px_v, (0.55, 0.57, 0.6), flip)
    body *= (0.93 + 0.12 * mulib.value_noise(1024, N, 36, 65))[..., None]
    # Swatches.
    w = N // 8
    for name, c, g in (('black', BLACK, 0.5), ('seam', (0.16, 0.17, 0.18), 0.6), ('green', JOOL, 0.45), ('inside', (0.02, 0.02, 0.02), 0.1),
                       ('eye', (0.03, 0.04, 0.03), 0.8), ('fin', BLACK * 1.15, 0.45), ('core', CORE_GLOW * 0.6, 0.3), ('metal', (0.35, 0.36, 0.37), 0.6)):
        k = SW[name]; alb[1536:, k * w:(k + 1) * w] = c; gl[1536:, k * w:(k + 1) * w] = g
    k = SW['core']; em[1536:, k * w:(k + 1) * w] = CORE_GLOW
    # The seeker's eye: dark at the back, a glowing green lens at the front (t runs back to front).
    k = SW['eye']; t = np.linspace(0, 1, 512)[:, None]
    lens = np.clip((t - 0.55) / 0.25, 0, 1)
    alb[1536:, k * w:(k + 1) * w] = (0.03 + lens * 0.4)[..., None] * np.array([0.5, 1.0, 0.45])
    em[1536:, k * w:(k + 1) * w] = lens[..., None] * CORE_GLOW
    main = mulib.save_png('KrakenGlitch', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('KrakenGlitch_NRM', mulib.normal_map(hg, 0.3), out, data=True)
    glow = mulib.save_png('KrakenGlitch_Emissive', em, out, shrink_by=4)
    glass = mulib.save_png('KrakenGlass', np.full((16, 16, 3), 1.0, np.float32), out)
    return main, nrm, glow, glass

# ---------------------------------------------------------------- geometry

def r_at(y):
    if y > Y_DOME: return R * math.sqrt(max(0.0, 1 - ((y - Y_DOME) / (Y_TIP - Y_DOME)) ** 2))
    return R


def section(name, y0, y1):
    """One section: a cylinder chamfered at both ends, closed by dark discs (the core shows in the gaps between)."""
    b = mulib.Builder()
    ys = [y0, y0 + CH] + [y0 + CH + (y1 - y0 - 2 * CH) * k / 6 for k in range(1, 6)] + [y1 - CH, y1]
    prof = [(y, R - CH if (y == y0 or (y == y1 and name != 'seeker')) else R) for y in ys]     # (the seeker meets the dome flush)
    rings = revolve(b, prof, body_uv, True, seg=SEG)
    cap(b, rings[0], (0, y0, 0), sw('seam'), Vector((0, -1, 0)))
    if name != 'seeker':
        cap(b, rings[-1], (0, y1, 0), sw('seam'), Vector((0, 1, 0)))
    if name == 'motor':
        side = lambda y, r: sw('fin', (y - Y_TAIL) / 1.0, (r - R) / 0.13)
        for k in range(4):
            th = math.radians(45 + 90 * k)
            # Long-chord delta wings, as the Maverick's, and small tail fins behind them.
            fin(b, th, [(-1.1, R - 0.003), (-0.42, R - 0.003)], [(-0.96, R + 0.12), (-1.08, R + 0.12)], 0.014, side, sw('seam'))
            fin(b, th, [(Y_TAIL + 0.01, R - 0.003), (-1.14, R - 0.003)], [(-1.17, R + 0.1), (-1.235, R + 0.1)], 0.012, side, sw('seam'))
        # The nozzle: a dark rim facing back, a short tube, a black end.
        revolve(b, [(Y_TAIL, 0.06), (Y_TAIL, R - CH)], sw_any('seam'), False, seg=SEG)
        revolve(b, [(Y_TAIL + 0.1, 0.06), (Y_TAIL, 0.06)], sw_any('inside'), True, seg=SEG)
        cap(b, [b.v(P(Y_TAIL + 0.1, 0.06, 2 * math.pi * j / SEG)) for j in range(SEG)], (0, Y_TAIL + 0.1, 0), sw('inside'), Vector((0, -1, 0)))
    if name == 'seeker':
        # Behind the glass: a dark eye whose front is a glowing lens.
        ri = 0.122
        eye = [(Y_DOME + ri * math.sin(math.pi / 2 * k / 8), ri * math.cos(math.pi / 2 * k / 8) + 0.002) for k in range(9)]
        rr = revolve(b, [(Y_DOME, R)] + eye[:-1], sw_any('eye', Y_DOME, Y_DOME + ri), True, seg=SEG)
        cap(b, rr[-1], (0, Y_DOME + ri, 0), sw('eye', 0.5, 1), Vector((0, 1, 0)))
    return b


def dome():
    b = mulib.Builder()
    prof = [(Y_DOME + (Y_TIP - Y_DOME) * math.sin(math.pi / 2 * k / 10), R * math.cos(math.pi / 2 * k / 10) + 0.0005) for k in range(10)]
    rr = revolve(b, prof, lambda y, a: (a / (2 * math.pi), (y - Y_DOME) / (Y_TIP - Y_DOME)), True, seg=SEG)
    cap(b, rr[-1], (0, Y_TIP, 0), (0.5, 1), Vector((0, 1, 0)))
    return b


def core():
    y0, y1, rc = CORE
    b = mulib.Builder()
    rr = revolve(b, [(y0, rc), (y1, rc)], sw_any('core', y0, y1), True, seg=24)
    cap(b, rr[0], (0, y0, 0), sw('core'), Vector((0, -1, 0))); cap(b, rr[-1], (0, y1, 0), sw('core'), Vector((0, 1, 0)))
    return b


def placed(ob, centre, shift, angles):
    """A section's object: its origin at its own middle, knocked out of line about it."""
    me = ob.data
    for v in me.vertices: v.co -= centre
    ob.location = centre + Vector((shift[0], 0, shift[1]))
    # (pitch about X, roll about the missile's axis Y, yaw about Z)
    ob.rotation_euler = Euler((math.radians(angles[0]), math.radians(angles[1]), math.radians(angles[2])), 'XYZ')


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow, glass_tex = texture(out)
    mat = mulib.ksp_material('KrakenGlitch', tex, nrm, glow, spec=0.5, shininess=0.4)
    glass = mulib.glass_material('KrakenGlass', glass_tex, (0.2, 0.42, 0.18), 0.5)
    model = mulib.root('model')
    tris = 0
    seeker_ob = None
    for name, y0, y1, shift, angles in SECTIONS:
        b = section(name, y0, y1); tris += b.tris()
        ob = mulib.mesh_object('glitch', b.bm, mat, model)
        placed(ob, Vector((0, (y0 + y1) / 2, 0)), shift, angles)
        if name == 'seeker': seeker_ob = ob
    d = dome(); tris += d.tris()
    dob = mulib.mesh_object('dome', d.bm, glass, seeker_ob)
    for v in dob.data.vertices: v.co -= Vector((0, (SECTIONS[3][1] + SECTIONS[3][2]) / 2, 0))
    c = core(); tris += c.tris()
    mulib.mesh_object('core', c.bm, mat, model)
    print(f'K.R.A.K.E.N.: {tris} triangles.')
    for name in ('boostTransform', 'exhaustTransform'):
        mulib.empty(name, model, (0, Y_TAIL + 0.02, 0), (math.radians(90), 0, 0))
    pts = [P(y, r_at(y) + 0.004, 2 * math.pi * j / 12) for y in [Y_TAIL + k * (Y_TIP - 0.02 - Y_TAIL) / 16 for k in range(17)] for j in range(12)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 3.0
        mulib.render_previews(o['preview'], [
            ('kraken-side.png', (5.5, 0.0, 0.9), None, (0, 0, 0)),
            ('kraken-front.png', (2.2, 3.0, 1.2), None, (0, 0.4, 0)),
            ('kraken-rear.png', (-2.2, -3.0, 1.4), None, (0, -0.4, 0)),
            ('kraken-seams.png', (1.3, 0.3, 0.6), None, (0, 0.2, 0)),
        ])


main()
