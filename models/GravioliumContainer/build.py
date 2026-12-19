"""GV-5 Graviolium Containment Flask (Bobrigh Weaponry Inc.): the radial Graviolium store for the BW-7 Repulsor Beam and
GT-8 Tractor Beam, in the Repulsor's gunmetal-and-violet style.

A heavy armoured pressure flask lying along the hull: a 12-sided body with stepped domed ends, four heavy armour bands
(bolted, violet-grey), and in its middle a view port: six thick armour posts round an open cavity (you can see right
through it) in which a small dark core floats between two violet pole pieces, faint violet strips on the posts' inner
faces. The rear dome ends in a filler port, the front in a neck with a red valve handwheel. On +X a stencilled plate
(GV-5 / GRAVIOLIUM) and a round pressure gauge; on -X a BOBRIGH plate and a MASS HAZARD plate. Lifting lugs on the outer
bands; saddles under them and keel blocks under the body carry it on a bolted base plate.

Run with tools/model.py GravioliumContainer. Writes model.mu, GravioliumContainer.png (+_NRM, _Emissive).

Axes (Blender): +Y along the hull, +Z out of it; it attaches by the base plate's bottom at the origin (its middle).
Transforms (children of the model root, identity rotation):
- "core": the core sphere (radius CORE_R = 0.055, origin at its centre on the axis, (0, 0, AX)): for ModuleFFWBlackHole
  (coreTransform = core, meshRadius = 0.055). Nothing else comes within ~2 cm of it.
- "chamberGlow" (empty) with "flaskGlow": the pole pieces, the posts' inner strips and the gauge's marks (violet).
Emissive colour: violet (150, 60, 255), as the Repulsor Beam.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'TachyonCell'))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
from mathutils import Vector

import mulib
import ammokit as K
from ammokit import F, blk, nprism, bolt, lathe, poly

PART = 'GravioliumContainer'
AX = 0.235                                       # the flask's axis height
R = 0.14                                         # its apothem (12 sides, flats top, bottom and sides)
CAV = 0.085                                      # the cavity: y -CAV..CAV
RB = 0.165                                       # the armour bands' apothem
BANDS = ((-0.32, -0.27), (-0.125, -CAV), (CAV, 0.125), (0.27, 0.32))
CORE_R = 0.055
POLE_R, POLE_Y = 0.07, 0.075                     # the pole pieces' apothem and inner face (|y|)
POST_IN, POST_OUT, POST_HW = R - 0.04, R + 0.018, 0.024   # the posts: inner, outer radius, half width
PLATE_Y = (0.135, 0.26)
PLATE_H = 0.03
VIOLET = (150 / 255, 60 / 255, 1.0)
T12 = math.tan(math.pi / 12)

NAMES = ['gun', 'gunlight', 'gundark', 'armour', 'recess', 'glow', 'core', 'bolt', 'base', 'red', 'stripe', 'steel']
EXTRA = {'plateA': (0.004, 0.504, 0.246, 0.628), 'plateB': (0.254, 0.504, 0.496, 0.628),
         'plateC': (0.504, 0.504, 0.746, 0.628), 'gauge': (0.754, 0.504, 0.996, 0.746)}


def texture(out):
    spec = {'gun': ((0.33, 0.34, 0.37), 1.35, 0.45), 'gunlight': ((0.45, 0.46, 0.49), 1.3, 0.45),
            'gundark': ((0.22, 0.225, 0.24), 1.5, 0.4), 'armour': ((0.27, 0.25, 0.32), 1.45, 0.5),
            'recess': ((0.045, 0.045, 0.055), 1.0, 0.15), 'glow': ((0.62, 0.38, 1.0), 1.0, 0.9),
            'core': ((0.3, 0.1, 0.55), 1.0, 0.85), 'bolt': ((0.52, 0.53, 0.56), 1.2, 0.6),
            'base': ((0.29, 0.3, 0.32), 1.35, 0.4), 'red': ((0.55, 0.08, 0.06), 1.3, 0.45),
            'stripe': ((0.86, 0.68, 0.12), 0.9, 0.5), 'steel': ((0.56, 0.57, 0.6), 1.2, 0.6)}
    glows = {'glow': (0.9, 0.85, 1.0), 'core': (0.85, 0.7, 1.0)}
    bg, border, ink = (0.47, 0.48, 0.5), (0.3, 0.31, 0.34), (0.08, 0.08, 0.09)
    size = (PLATE_Y[1] - PLATE_Y[0], 2 * PLATE_H)
    plates = [dict(reg=EXTRA['plateA'], size=size, bg=bg, border=border,
                   lines=[('GV-5', 0.022, 0.63, ink), ('GRAVIOLIUM', 0.0105, 0.24, ink)]),
              dict(reg=EXTRA['plateB'], size=size, bg=bg, border=border,
                   lines=[('BOBRIGH', 0.022, 0.56, ink)], bar=(0.2, 0.004, (0.24, 0.2, 0.3))),
              dict(reg=EXTRA['plateC'], size=size, bg=(0.86, 0.68, 0.12), border=(0.08, 0.085, 0.09),
                   lines=[('MASS', 0.017, 0.68, ink), ('HAZARD', 0.017, 0.3, ink)])]
    dials = [dict(reg=EXTRA['gauge'], face=(0.8, 0.8, 0.76), ring=(0.2, 0.2, 0.22), marks=(0.1, 0.08, 0.14),
                  lume=(0.0, 0.0, 0.0), arc=(-2.3, 2.3, (0.0, 0.0, 0.0)))]
    def extra(alb, gl, hg, em):
        # the gauge's needle (painted) pointing to ~2 o'clock, in dark red
        r = EXTRA['gauge']; N = K.N
        x0, y0, W = int(r[0] * N), int(r[1] * N), int((r[2] - r[0]) * N)
        for t in range(0, 100):
            f = t / 100 * 0.75
            x = x0 + W / 2 + f * math.sin(1.0) * W / 2; y = y0 + W / 2 + f * math.cos(1.0) * W / 2
            alb[int(y) - 3:int(y) + 3, int(x) - 3:int(x) + 3] = (0.6, 0.06, 0.05)
    return K.texture(PART, out, spec, glows, plates, dials, seed=9, extra=extra)


def body(b):
    rear = [(-0.42, 0.0), (-0.42, 0.05), (-0.40, 0.05), (-0.40, 0.07), (-0.37, 0.105), (-0.345, 0.13), (-0.32, R),
            (-CAV - 0.004, R), (-CAV - 0.004, 0.0)]
    lathe(b, rear, 12, 'gun', 0, AX, names=['steel', 'steel', 'gundark', 'gun', 'gunlight', 'gun', 'gun', 'recess'])
    front = [(CAV + 0.004, 0.0), (CAV + 0.004, R), (0.32, R), (0.345, 0.13), (0.37, 0.105), (0.40, 0.07), (0.40, 0.045),
             (0.45, 0.045), (0.45, 0.0)]
    lathe(b, front, 12, 'gun', 0, AX, names=['recess', 'gun', 'gun', 'gunlight', 'gun', 'gundark', 'steel', 'steel'])
    # Armour bands (12-sided rings, bolt heads on their flats).
    for y0, y1 in BANDS:
        ri = R - 0.004
        lathe(b, [(y0, ri), (y0, RB), (y1, RB), (y1, ri)], 12, 'armour', 0, AX)
        for k in range(6):
            t = k * math.pi / 3 + (math.pi / 6 if abs(y0) > 0.2 else 0)
            if abs(y0) > 0.2 and min(abs(t - math.pi / 2), abs(t - 3 * math.pi / 2)) < 0.1: continue   # (the lug, the saddle)
            n = Vector((math.cos(t), 0, math.sin(t)))
            bolt(b, Vector((0, (y0 + y1) / 2, AX)) + n * RB, n, 0.012)
    # The view port's six armour posts (one on top, none at the sides: the port looks through along X).
    for k in range(6):
        t = math.pi / 6 + k * math.pi / 3
        rad = Vector((math.cos(t), 0, math.sin(t)))
        mid = (POST_IN + POST_OUT) / 2; hd = (POST_OUT - POST_IN) / 2
        K.beam(b, Vector((0, -CAV - 0.01, AX)) + rad * mid, Vector((0, CAV + 0.01, AX)) + rad * mid, rad, hd, POST_HW, 'armour', 0.006)
    # Lifting lugs on top of the outer bands.
    for y0, y1 in (BANDS[0], BANDS[3]):
        yc = (y0 + y1) / 2
        blk(b, (-0.03, yc - 0.018, AX + RB - 0.01), (0.03, yc + 0.018, AX + RB + 0.035), 'steel', 0.012, axis='x')
    # Valve handwheel on the front neck (a 12-sided ring, four spokes) and a filler cap at the back.
    yw0, yw1 = 0.418, 0.432
    lathe(b, [(yw0, 0.062), (yw0, 0.078), (yw1, 0.078), (yw1, 0.062), (yw0, 0.062)], 12, 'red', 0, AX)
    for k in range(4):
        t = math.pi / 4 + k * math.pi / 2
        d = Vector((math.cos(t), 0, math.sin(t)))
        K.beam(b, Vector((0, (yw0 + yw1) / 2, AX)) + d * 0.04, Vector((0, (yw0 + yw1) / 2, AX)) + d * 0.066, (0, 1, 0), 0.006, 0.008, 'red')
    nprism(b, (0, 0.45, AX), (0, 1, 0), 0.03, -0.002, 0.02, 6, 'steel')
    nprism(b, (0, -0.42, AX), (0, -1, 0), 0.035, -0.002, 0.018, 6, 'gundark')
    # Side plates (raised on the side flats) and the pressure gauge.
    ya, yb = -PLATE_Y[1], -PLATE_Y[0]
    blk(b, (R - 0.002, ya, AX - PLATE_H), (R + 0.004, yb, AX + PLATE_H), 'gundark', special=[((1, 0, 0), 'plateA')])
    blk(b, (-R - 0.004, ya, AX - PLATE_H), (-R + 0.002, yb, AX + PLATE_H), 'gundark', special=[((-1, 0, 0), 'plateB')])
    blk(b, (-R - 0.004, PLATE_Y[0], AX - PLATE_H), (-R + 0.002, PLATE_Y[1], AX + PLATE_H), 'gundark', special=[((-1, 0, 0), 'plateC')])
    gy = (PLATE_Y[0] + PLATE_Y[1]) / 2
    blk(b, (R - 0.004, gy - 0.05, AX - 0.045), (R + 0.012, gy + 0.05, AX + 0.045), 'gundark', 0.012, axis='x')
    lathe_x(b, gy, R + 0.012, R + 0.026, 0.036, 0.042, 'steel')
    for z in (-0.033, 0.033):
        for y in (gy - 0.04, gy + 0.04):
            bolt(b, (R + 0.012, y, AX + z), (1, 0, 0), 0.007, 0.006)
    # Mounting: base plate, saddles under the outer bands, keel blocks under the halves.
    blk(b, (-0.19, -0.40, -0.005), (0.19, 0.40, 0.03), 'base', 0.02, 'gun')
    bot = AX - RB
    for y0, y1 in (BANDS[0], BANDS[3]):
        K.prism(b, [(-0.17, 0.03), (0.17, 0.03), (RB * T12, bot + 0.002), (-RB * T12, bot + 0.002)], y0 - 0.012, y1 + 0.012, 'gundark')
        for x in (-0.15, 0.15): bolt(b, (x, (y0 + y1) / 2, 0.03), (0, 0, 1))
    for ya_, yb_ in ((-0.27, -0.125), (0.125, 0.27)):
        blk(b, (-0.04, ya_, 0.028), (0.04, yb_, AX - R + 0.003), 'gun', 0.012)
    for x in (-0.165, 0.165):
        for y in (-0.37, -0.1, 0.1, 0.37):
            bolt(b, (x, y, 0.03), (0, 0, 1))


def lathe_x(b, y, x0, x1, r_in, r_out, name):
    """A 16-sided bezel ring facing +X at (x, y, AX) from x0 to x1 (inner, outer radius)."""
    n = 16; k = 1 / math.cos(math.pi / n)
    def P(x, r, j): t = 2 * math.pi * j / n; return Vector((x, y + r * k * math.cos(t), AX + r * k * math.sin(t)))
    for j in range(n):
        j2 = (j + 1) % n
        F(b, [P(x0, r_out, j), P(x1, r_out, j), P(x1, r_out, j2), P(x0, r_out, j2)], name,
          (P(x0, r_out, j) + P(x0, r_out, j2)) / 2 - Vector((x0, y, AX)))
        F(b, [P(x1, r_in, j), P(x1, r_out, j), P(x1, r_out, j2), P(x1, r_in, j2)], name, (1, 0, 0))
        F(b, [P(x0, r_in, j), P(x1, r_in, j), P(x1, r_in, j2), P(x0, r_in, j2)], name,
          Vector((x0, y, AX)) - (P(x0, r_in, j) + P(x0, r_in, j2)) / 2)


def glow():
    g = mulib.Builder()
    for s in (-1, 1):                            # pole pieces (12-sided, stepped) on the cavity's end walls
        y0, y1 = s * (CAV + 0.008), s * POLE_Y
        prof = [(y0, 0.0), (y0, POLE_R), (y1, POLE_R - 0.012), (y1, 0.0)] if s < 0 else \
               [(y1, 0.0), (y1, POLE_R - 0.012), (y0, POLE_R), (y0, 0.0)]
        lathe(g, prof, 12, 'glow', 0, AX)
    for k in range(6):                           # strips on the posts' inner faces
        t = math.pi / 6 + k * math.pi / 3
        rad = Vector((math.cos(t), 0, math.sin(t)))
        K.beam(g, Vector((0, -CAV + 0.012, AX)) + rad * (POST_IN - 0.002), Vector((0, CAV - 0.012, AX)) + rad * (POST_IN - 0.002),
               rad, 0.004, 0.008, 'glow')
    gy = (PLATE_Y[0] + PLATE_Y[1]) / 2
    n = 16
    ring = [Vector((R + 0.02, gy + 0.037 * math.cos(2 * math.pi * j / n), AX + 0.037 * math.sin(2 * math.pi * j / n))) for j in range(n)]
    poly(g, ring, 'gauge', (1, 0, 0))
    return g


def core():
    c = mulib.Builder()
    K.sphere(c, CORE_R, 'core', 12, 24)
    return c


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    K.setup(NAMES, EXTRA)
    tex, nrm, glow_img = texture(out)
    mat = K.material(PART, tex, nrm, glow_img, VIOLET)
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    bo = K.mesh(PART, b, mat, model)
    cg = mulib.empty('chamberGlow', model, (0, 0, 0))
    go = K.mesh('flaskGlow', glow(), mat, cg)
    co = K.mesh('core', core(), mat, model); co.location = (0, 0, AX)
    lo, hi = K.report(PART, [bo, go, co])
    c = Vector((0, 0, AX))
    clear = min((ob.matrix_world @ v.co - c).length for ob in (bo, go) for v in ob.data.vertices) - CORE_R
    print(f'core radius {CORE_R} at z {AX}; nearest other vertex {clear * 100:.1f} cm outside it')
    pts = [Vector((x, y, z)) for x in (-0.19, 0.19) for y in (-0.40, 0.40) for z in (-0.005, 0.03)]
    rb = RB / math.cos(math.pi / 12)
    pts += [mulib.P(y, rb, math.pi / 12 + k * math.pi / 6, 0, AX) for y in (BANDS[0][0], BANDS[3][1]) for k in range(12)]
    pts += [Vector((0, -0.44, AX)), Vector((0, 0.47, AX)), Vector((0, 0.3, AX + RB + 0.035))]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0.0, 0.2)
        K.previews(o['preview'], mat, glow_img, VIOLET, [
            ('flask-three-quarter.png', (1.8, -1.7, 1.2), t, True),
            ('flask-side.png', (2.6, 0.0, 0.4), t, True),
            ('flask-front-left.png', (-1.6, 2.0, 1.0), t, True),
            ('flask-port.png', (0.9, -0.35, 0.45), (0, 0, AX), True),
        ])


main()
