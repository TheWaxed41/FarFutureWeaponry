"""The antimatter weapon parts (shared by models/AntimatterRifle and models/AntimatterTrap).

Both are built round the same containment cell, after Far Future Technologies' antimatter tanks: a dark charcoal
16-sided tank (axis along +Y) inside an exposed truss cage. Two chunky 16-sided end rings collar the tank's ends (a
recessed glowing groove round each); six square longerons run between them at 30 + 60k deg (one on top, one
underneath) with one bold diagonal per panel, zig-zagging. Round the tank's middle a recessed glowing window band
divided by ribs; gold and silver foil patches on some facets; a status module bridging the rings on the +X side
(a dark box with a row of glowing lights); stepped octagonal end caps, a hub at the back and a valve/connector block
at the front.

- Antimatter-ial Rifle ("caged-cell rifle"): an angular anti-materiel rifle. A long octagonal barrel with four
  accelerator collars (recessed glowing bands) and heat-sink ribs top and bottom, a multi-baffle muzzle brake, a
  chamfered receiver with layered side armour plates (BOBRIGH on them), bolt heads, a rail and vents, a chunky
  octagonal breech, an angular scope on the rail, a stepped pylon on a base plate, and the cell behind the breech
  (on saddles, a conduit and two cables into the breech).
- Antimatter Containment Trap: the cell, longer, on a radial cradle (base plate, saddles under the rings, a keel
  under the bottom longeron).

Axes (Blender): +Y forward, +Z out of the hull; the parts attach by the plate's bottom at the origin.
Transforms: "chamberGlow" (empty at the origin: "cellGlow", the window band and status lights; on the rifle also the
rings' grooves) and "coils" (empty at the origin: "coilGlow"; the rifle's barrel collars, the trap's ring grooves);
the rifle also has "fireTransform" (identity, 4 cm in front of the muzzle brake on the bore axis).
ModuleFFWStateGlow drives "chamberGlow" and "coils" (_EmissiveColor; suggested colour magenta (1.0, 0.27, 0.78)).

Texture (1024 x 1024): v 0-0.25 swatches, two rows of eight (see SW; the foil swatches are crinkled in the normal
map); v 0.25-0.375 yellow-and-black hazard stripes; v 0.375-0.5 the label panel (light gunmetal, BOBRIGH);
v 0.5-1 unused. Emissive: the glow swatch only.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import mulib

# name: (column, row)
SW = {'tank': (0, 0), 'gun': (1, 0), 'black': (2, 0), 'truss': (3, 0), 'gold': (4, 0), 'silver': (5, 0),
      'glow': (6, 0), 'bore': (7, 0),
      'lens': (0, 1), 'plate': (1, 1), 'yellow': (2, 1), 'red': (3, 1), 'panel': (4, 1), 'steel': (5, 1)}
COLOURS = {'tank': ((0.075, 0.078, 0.085), 0.45), 'gun': ((0.37, 0.38, 0.4), 0.5), 'black': ((0.04, 0.04, 0.045), 0.3),
           'truss': ((0.5, 0.51, 0.53), 0.6), 'gold': ((0.8, 0.6, 0.22), 0.9), 'silver': ((0.74, 0.75, 0.77), 0.9),
           'glow': ((0.85, 0.3, 0.7), 0.7), 'bore': ((0.015, 0.015, 0.018), 0.2),
           'lens': ((0.05, 0.1, 0.13), 0.95), 'plate': ((0.47, 0.48, 0.5), 0.5), 'yellow': ((0.9, 0.7, 0.1), 0.4),
           'red': ((0.55, 0.08, 0.06), 0.45), 'panel': ((0.26, 0.27, 0.285), 0.45), 'steel': ((0.56, 0.57, 0.59), 0.6)}
YELLOW = np.array(COLOURS['yellow'][0])
GLOW = (1.0, 70 / 255, 200 / 255)                   # the suggested glow colour (255, 70, 200)
LABEL_V = (0.385, 0.49)


def sw(name, s=0.5, t=0.5):
    c, r = SW[name]
    return ((c + 0.1 + 0.8 * min(1, max(0, s))) / 8, r * 0.125 + 0.012 + 0.1 * min(1, max(0, t)))


def const(name): return lambda p, n: sw(name)

# ---------------------------------------------------------------- texture

def texture(part, out, label_m=None):
    """label_m: (length, height, mid) of the panel the label maps onto (u 0.02-0.98, LABEL_V): its size in m and the
    height of the text's centre as a fraction of it; or None."""
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.3, np.float32); em = np.zeros((N, N, 3), np.float32)
    hgt = np.zeros((N, N), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 48, 23)
    crinkle = mulib.value_noise(N, N, 160, 7) * 0.6 + mulib.value_noise(N, N, 60, 8) * 0.4
    tone = (0.93 + 0.1 * grain)[..., None]
    w = N // 8; h = N // 8
    for nm, (c, r) in SW.items():
        col, g = COLOURS[nm]
        sl = (slice(r * h, (r + 1) * h), slice(c * w, (c + 1) * w))
        t = tone[sl]
        if nm in ('gold', 'silver'):
            t = (0.78 + 0.4 * crinkle[sl])[..., None]
            hgt[sl] = crinkle[sl] * 6
        alb[sl] = np.array(col) * t
        gl[sl] = g
        if nm == 'glow': em[sl] = (1.0, 0.85, 0.95)
    # Hazard stripes (v 0.25-0.375): 16 diagonal stripes across u.
    hz = (v >= 0.25) & (v < 0.375)
    t = (v - 0.25) / 0.125
    stripe = ((u * 16 + t * 0.8) % 1) < 0.5
    col = np.where(stripe[..., None], YELLOW, np.array(COLOURS['black'][0]) * 1.5) * tone
    alb[hz] = col[hz]; gl[hz] = 0.35
    # Label panel (v 0.375-0.5): light gunmetal, BOBRIGH in pale yellow.
    lb = (v >= 0.375) & (v < 0.5)
    alb[lb] = (np.array(COLOURS['plate'][0]) * tone)[lb]; gl[lb] = 0.5
    if label_m:
        L, H, mid = label_m
        pu = 0.96 * N / L; pv = (LABEL_V[1] - LABEL_V[0]) * N / H
        hh = 0.05
        cy = hh / 7 * pv; cx = hh / 7 * pu
        text = 'BOBRIGH'
        x0 = N / 2 - (len(text) * 6 - 1) * cx / 2
        mulib.stencil(alb, text, x0, int((LABEL_V[0] + (LABEL_V[1] - LABEL_V[0]) * mid) * N), cx, cy, YELLOW * 0.85)
    hgt += grain * 0.6
    main = mulib.save_png(part, np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png(part + '_NRM', mulib.normal_map(hgt, 0.3), out, data=True)
    glow = mulib.save_png(part + '_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow


def materials(part, out, label_m=None):
    tex, nrm, glow = texture(part, out, label_m)
    mat = mulib.ksp_material(part, tex, nrm, glow, spec=0.4, shininess=0.4)
    for it in mat.mumatprop.color.properties:          # a moderate glow by default, so it reads in the editor
        if it.name == '_EmissiveColor': it.value = (GLOW[0] * 0.4, GLOW[1] * 0.4, GLOW[2] * 0.4, 1)
    return mat, glow

# ---------------------------------------------------------------- geometry helpers

def face(b, verts, uvf, outward):
    """A flat face; uvf(point, normal) gives each corner's uv."""
    f = b.face(verts, [(0, 0)] * len(verts), False, outward)
    for l in f.loops: l[b.uv].uv = uvf(l.vert.co, f.normal)
    return f


AXES = {'y': lambda t, p, q: Vector((p, t, q)), 'x': lambda t, p, q: Vector((t, p, q)),
        'z': lambda t, p, q: Vector((p, q, t))}
AXVEC = {'y': Vector((0, 1, 0)), 'x': Vector((1, 0, 0)), 'z': Vector((0, 0, 1))}


def prism(b, secs, uvf, axis='y', caps=(True, True)):
    """
    A faceted body through sections [(t, [(p, q), ...])] along an axis (convex polygons, same vertex count): for 'y'
    p, q = x, z; for 'x' p, q = y, z; for 'z' p, q = x, y. Flat faces, capped ends.
    """
    mk = AXES[axis]; ax = AXVEC[axis]
    rings = [[b.v(mk(t, p, q)) for p, q in pts] for t, pts in secs]
    cents = [sum((v.co for v in r), Vector()) / len(r) for r in rings]
    n = len(rings[0])
    for i in range(len(rings) - 1):
        c = (cents[i] + cents[i + 1]) / 2
        for k in range(n):
            k2 = (k + 1) % n
            q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            fc = sum((v.co for v in q), Vector()) / 4
            o = fc - c; o = o - ax * o.dot(ax)
            face(b, q, uvf, o)
    if caps[0]: face(b, rings[0][::-1], uvf, -ax)
    if caps[-1]: face(b, rings[-1], uvf, ax)
    return rings


def rch(w, h, c, cx=0.0, cz=0.0):
    """A w x h rectangle with corners chamfered by c, centred on (cx, cz): 8 points, anticlockwise."""
    x0, x1, z0, z1 = cx - w / 2, cx + w / 2, cz - h / 2, cz + h / 2
    return [(x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c), (x0 + c, z0)]


def octa(a, cx=0.0, cz=0.0):
    return rch(2 * a, 2 * a, a - a * math.tan(math.pi / 8), cx, cz)


def cbox(b, lo, hi, uvf, c=0.0, axis='y'):
    """An axis-aligned box from lo to hi, its edges along `axis` chamfered by c."""
    lo, hi = Vector(lo), Vector(hi)
    if axis == 'y': t0, t1, (p0, p1), (q0, q1) = lo.y, hi.y, (lo.x, hi.x), (lo.z, hi.z)
    elif axis == 'x': t0, t1, (p0, p1), (q0, q1) = lo.x, hi.x, (lo.y, hi.y), (lo.z, hi.z)
    else: t0, t1, (p0, p1), (q0, q1) = lo.z, hi.z, (lo.x, hi.x), (lo.y, hi.y)
    sec = rch(p1 - p0, q1 - q0, c, (p0 + p1) / 2, (q0 + q1) / 2) if c > 0 else \
        [(p1, q0), (p1, q1), (p0, q1), (p0, q0)]
    return prism(b, [(t0, sec), (t1, sec)], uvf, axis)


def lathe(b, prof, uvf, seg, cz, cx=0.0, phase=None):
    """
    A faceted body of revolution round an axis along Y through (cx, cz): profile [(y, apothem)], seg flat sides
    (a flat on top and underneath by default). Faces point away from the axis while y increases along the profile; at
    a constant y they face back (-Y) when r grows, forward when it shrinks. uvf(y, a), a = angle from the top.
    """
    ph = math.pi / seg if phase is None else phase
    k = 1 / math.cos(math.pi / seg)
    th = [ph + 2 * math.pi * j / seg for j in range(seg)]
    rings = [[b.v(mulib.P(y, r * k, t, cx, cz)) for t in th] for y, r in prof]
    for i in range(len(prof) - 1):
        (y0, _), (y1, _) = prof[i], prof[i + 1]
        for j in range(seg):
            j2 = (j + 1) % seg
            a0 = (th[j] - math.pi / 2) % (2 * math.pi); a1 = a0 + 2 * math.pi / seg
            b.face([rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]],
                   [uvf(y0, a0), uvf(y1, a0), uvf(y1, a1), uvf(y0, a1)], False)
    return rings


def disc(b, ring, centre, uv, outward):
    mulib.cap(b, ring, Vector(centre), uv, Vector(outward))


def rbar(b, a, c, w, d, uv, up):
    """A square-ish bar from a to c, w wide, d deep along `up` (made perpendicular to the bar)."""
    a, c, up = Vector(a), Vector(c), Vector(up)
    u = (c - a).normalized()
    s2 = (up - u * up.dot(u)).normalized(); s1 = s2.cross(u)
    mulib.box(b, (a + c) / 2, ((c - a).length, w, d), uv, (u, s1, s2))


def bolts(b, pts, s, uv='steel'):
    for p in pts: mulib.box(b, p, (s, s, s), sw(uv))


def any_uv(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)

# ---------------------------------------------------------------- the containment cell

TANK_SEG = 24


def cell(body, chamber, ringglow, yA, yB, cz, R, Rt, Rc, bw, wr):
    """
    The containment cell between y = yA (the rear ring's back face) and yB (the front ring's front face), axis at
    (0, *, cz). R: the tank's apothem; Rt: the longerons' radius; Rc: the rings' outer apothem; bw: the truss bars'
    size; wr: the rings' width. Glowing pieces go into `chamber` (window band, status lights) and `ringglow` (the
    rings' grooves). Returns the front connector's tip y and the front ring's top z.
    """
    s = R / 0.13                                            # detail scale (the rifle's cell = 1)
    L = yB - yA; ym = (yA + yB) / 2
    hw, dep = 0.045 * s, 0.014 * s                          # the window band's half-width and depth
    tank_uv = lambda y, a: sw('tank', a / (2 * math.pi), (y - yA) / L)
    # The tank, with the recessed window band (its floor glows).
    lathe(body, [(yA, R), (ym - hw, R), (ym - hw, R - dep)], tank_uv, TANK_SEG, cz)
    lathe(chamber, [(ym - hw, R - dep), (ym + hw, R - dep)], any_uv('glow'), TANK_SEG, cz)
    lathe(body, [(ym + hw, R - dep), (ym + hw, R), (yB, R)], tank_uv, TANK_SEG, cz)
    for j in range(12):                                     # ribs across the band (dividing it into windows)
        t = math.radians(15 + 30 * j)
        rad = Vector((math.cos(t), 0, math.sin(t))); tan = Vector((-math.sin(t), 0, math.cos(t)))
        mulib.box(body, Vector((0, ym, cz)) + rad * (R - dep / 2 - 0.002), (0.022 * s, 2 * hw, dep + 0.004),
                  sw('gun'), (tan, Vector((0, 1, 0)), rad))
    # End rings: 16-sided, rectangular section, a glowing groove round the outside.
    lip, gd = 0.02 * s, 0.012 * s
    for y0 in (yA, yB - wr):
        y1 = y0 + wr; ri = R - 0.012 * s
        lathe(body, [(y0, ri), (y0, Rc), (y0 + lip, Rc), (y0 + lip, Rc - gd)], any_uv('truss'), TANK_SEG, cz)
        lathe(ringglow, [(y0 + lip, Rc - gd), (y1 - lip, Rc - gd)], any_uv('glow'), TANK_SEG, cz)
        lathe(body, [(y1 - lip, Rc - gd), (y1 - lip, Rc), (y1, Rc), (y1, ri), (y0, ri)], any_uv('truss'), TANK_SEG, cz)
        for j in range(4):                                  # bolt blocks on the rings' outer faces
            t = math.radians(45 + 90 * j)
            yb = y0 - 0.006 * s if y0 == yA else y1 + 0.006 * s
            bolts(body, [Vector((Rc * 0.86 * math.cos(t), yb, cz + Rc * 0.86 * math.sin(t)))], 0.024 * s)
    # The truss: six longerons, one diagonal per panel (zig-zag).
    ya, yb = yA + wr - 0.01, yB - wr + 0.01
    ang = [math.radians(30 + 60 * k) for k in range(6)]
    def Q(t, y, r=Rt): return Vector((r * math.cos(t), y, cz + r * math.sin(t)))
    def radial(t): return Vector((math.cos(t), 0, math.sin(t)))
    for t in ang:
        rbar(body, Q(t, ya), Q(t, yb), bw, bw, sw('truss'), radial(t))
    for k in range(6):
        t0, t1 = ang[k], ang[(k + 1) % 6] + (2 * math.pi if k == 5 else 0)
        p, q = (Q(t0, ya + 0.01), Q(t1, yb - 0.01)) if k % 2 == 0 else (Q(t0, yb - 0.01), Q(t1, ya + 0.01))
        rbar(body, p, q, bw * 0.9, bw * 0.9, sw('truss'), radial((t0 + t1) / 2))
    for t in ang:                                           # brackets where the longerons meet the rings
        for y in (yA + wr + 0.012 * s, yB - wr - 0.012 * s):
            mulib.box(body, Q(t, y), (0.05 * s, 0.024 * s, 0.05 * s), sw('steel'),
                      (Vector((-math.sin(t), 0, math.cos(t))), Vector((0, 1, 0)), radial(t)))
    # Foil patches on some facets (facet j is centred at 15 j deg): gold rear-top-left / front-top-right, silver -X.
    e = 0.006 * s
    def foil(js, y0, y1, name):
        for j in js:
            c = math.radians(360 / TANK_SEG * j); h = math.pi / TANK_SEG
            vr = (R + e) / math.cos(h); vi = (R - 0.003) / math.cos(h)
            pts = [Q(c - h, y0, vr), Q(c - h, y1, vr), Q(c + h, y1, vr), Q(c + h, y0, vr)]
            ins = [Q(c - h, y0, vi), Q(c - h, y1, vi), Q(c + h, y1, vi), Q(c + h, y0, vi)]
            uvf = lambda p, n: sw(name, ((math.atan2(p.z - cz, p.x) - c) / (2 * h) + 0.5), (p.y - y0) / (y1 - y0))
            face(body, [body.v(p) for p in pts], uvf, radial(c))
            for i in range(4):
                a, bb = pts[i], pts[(i + 1) % 4]; ia, ib = ins[i], ins[(i + 1) % 4]
                o = (a + bb) / 2 - (pts[0] + pts[2]) / 2
                face(body, [body.v(x) for x in (a, bb, ib, ia)], const(name), o)
    m = 0.03 * s
    foil((3, 4, 5), yA + wr + m, ym - hw - m, 'gold')
    foil((7, 8, 9), ym + hw + m, yB - wr - m, 'gold')
    foil((11, 12, 13), yA + wr + m, ym - hw - m, 'silver')
    foil((15, 16), ym + hw + m, yB - wr - m, 'silver')
    # The status module bridging the rings on +X, with a row of lights.
    x0 = Rt * 0.866 + bw * 0.55; x1 = x0 + 0.05 * s; mh = 0.09 * s
    cbox(body, (x0, yA + wr, cz - mh / 2), (x1, yB - wr, cz + mh / 2), const('panel'), 0.012 * s)
    cbox(body, (x1 - 0.004, ym - 0.13 * s, cz - mh / 2 + 0.012 * s), (x1 + 0.008 * s, ym + 0.13 * s, cz + mh / 2 - 0.012 * s),
         const('black'), 0.006 * s)
    n = 5; ls = 0.03 * s
    for i in range(n):
        y = ym + (i - (n - 1) / 2) * 0.05 * s
        mulib.box(chamber, (x1 + 0.008 * s + 0.006 * s, y, cz), (0.014 * s, ls, ls), sw('glow'))
    bolts(body, [Vector((x1 + 0.004 * s, y, cz + z)) for y in (yA + wr + 0.03 * s, yB - wr - 0.03 * s) for z in (-0.025 * s, 0.025 * s)],
          0.018 * s)
    # On -X a coolant module: a box with three vent ribs and two pipes into the rings.
    cbox(body, (-x1, yA + wr, cz - mh / 2), (-x0, yB - wr, cz + mh / 2), const('panel'), 0.012 * s)
    for i in range(3):
        y = ym + (i - 1) * 0.06 * s
        cbox(body, (-x1 - 0.012 * s, y - 0.014 * s, cz - mh / 2 + 0.014 * s), (-x1 + 0.004, y + 0.014 * s, cz + mh / 2 - 0.014 * s),
             const('steel'), 0.005 * s)
    for sy in (-1, 1):
        p0 = Vector((-x1 + 0.012 * s, ym + sy * 0.12 * s, cz + mh / 2 - 0.005))
        p3 = Vector((-Rc * 0.8, ym + sy * (L / 2 - wr * 0.5), cz + Rc * 0.62))
        mulib.tube(body, mulib.bezier(p0, p0 + Vector((0, 0, 0.06 * s)), p3 - Vector((0, sy * 0.06 * s, 0)), p3, 6), 0.014 * s, sw('black'), 8)
    # Lifting lugs on top of the rings.
    for y0 in (yA, yB - wr):
        cbox(body, (-0.035 * s, y0 + 0.008 * s, cz + Rc - 0.01 * s), (0.035 * s, y0 + wr - 0.008 * s, cz + Rc + 0.025 * s),
             const('steel'), 0.01 * s)
    # End caps: stepped octagonal plates, a hub at the back, a valve/connector block at the front.
    for sgn, yy in ((-1, yA), (1, yB)):
        prof = [(yy, R * 0.97), (yy + sgn * 0.022 * s, R * 0.82), (yy + sgn * 0.022 * s, R * 0.55), (yy + sgn * 0.04 * s, R * 0.5)]
        if sgn < 0: prof = prof[::-1]
        rings = lathe(body, prof, any_uv('gun'), 8, cz)
        disc(body, rings[0] if sgn < 0 else rings[-1], (0, yy + sgn * 0.04 * s, cz), sw('gun'), (0, sgn, 0))
    yr = yA - 0.04 * s
    prism(body, [(yr - 0.04 * s, octa(0.035 * s, 0, cz)), (yr + 0.005, octa(0.04 * s, 0, cz))], const('steel'))
    yf = yB + 0.04 * s
    prism(body, [(yf - 0.005, octa(0.05 * s, 0, cz)), (yf + 0.02 * s, octa(0.05 * s, 0, cz))], const('steel'))
    # valve block on top of the connector, with a red handle
    cbox(body, (-0.03 * s, yf + 0.0, cz + 0.035 * s), (0.03 * s, yf + 0.05 * s, cz + 0.085 * s), const('gun'), 0.008 * s)
    cbox(body, (-0.055 * s, yf + 0.012 * s, cz + 0.085 * s), (0.055 * s, yf + 0.038 * s, cz + 0.105 * s), const('red'), 0.005 * s)
    tip = yf + 0.07 * s
    prism(body, [(yf + 0.02 * s, octa(0.035 * s, 0, cz)), (tip, octa(0.035 * s, 0, cz))], const('gun'))
    return tip, cz + Rc

# ---------------------------------------------------------------- previews

def tint(mat, glow_img):
    """The previews' emission: the emissive texture times the glow colour (as the plugin's _EmissiveColor does)."""
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow_img
    mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
    mix.inputs[2].default_value = (*GLOW, 1)
    nt.links.new(te.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])


def glow_on(mat, strength):
    def f():
        mat.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value = strength
    return f


def finish(part, model, mat, parts):
    """parts: [(name, builder, parent)]: make the mesh objects; returns the triangle count."""
    tris = 0
    for name, b, parent in parts:
        ng = [f for f in b.bm.faces if len(f.verts) > 4]          # n-gons (caps): triangulate, so tangents export
        if ng:
            for f in bmesh.ops.triangulate(b.bm, faces=ng)['faces']: f.normal_update()
        tris += b.tris()
        mulib.mesh_object(name, b.bm, mat, parent)
    return tris

# ---------------------------------------------------------------- the rifle

ZB = 0.34                                   # the bore axis height
RC = dict(yA=-1.13, yB=-0.63, cz=0.30, R=0.13, Rt=0.18, Rc=0.20, bw=0.032, wr=0.06)   # the rifle's cell
BREECH = (-0.56, -0.38)
RECV = (-0.38, 0.30)
BARREL_A = 0.062                            # the barrel's apothem
COLLARS = (0.58, 0.80, 1.02, 1.24)
COLLAR_L, COLLAR_A, COLLAR_G = 0.12, 0.1, 0.086
BRAKE = (1.40, 1.74)
FIRE_Y = BRAKE[1] + 0.04
PLATE = (-1.16, 0.34)
SIDE = ((-0.30, 0.20), (0.25, 0.44))        # the side armour plates: y range, z range (label on them)
LABEL_MID = 0.3                             # the label's centre height on them (below the upper plates)


def rifle_body(chamber, coils):
    b = mulib.Builder()
    # --- the mount: base plate, stepped pylon, saddles and a keel under the cell
    cbox(b, (-0.17, PLATE[0], -0.005), (0.17, PLATE[1], 0.035), const('gun'), 0.012)
    cbox(b, (-0.15, -0.56, 0.035), (0.15, 0.30, 0.09), const('panel'), 0.02)
    tz = 0.22
    prism(b, [(-0.54, [(0.13, 0.09), (0.10, tz), (-0.10, tz), (-0.13, 0.09)]),
              (0.12, [(0.13, 0.09), (0.10, tz), (-0.10, tz), (-0.13, 0.09)]),
              (0.28, [(0.13, 0.09), (0.10, 0.16), (-0.10, 0.16), (-0.13, 0.09)])], const('gun'))
    sl = Vector((-0.03, 0, 0.13)).normalized()                                        # panels on the pylon's slopes
    for sx in (-1, 1):
        nrm = Vector((sx * 0.13, 0, 0.03)).normalized(); sd = Vector((sx * sl.x, 0, sl.z))
        for y0, y1 in ((-0.50, -0.20), (-0.16, 0.10)):
            mid = Vector((sx * 0.115, (y0 + y1) / 2, 0.155)) + nrm * 0.006
            mulib.box(b, mid, (y1 - y0, 0.09, 0.014), sw('plate'), (Vector((0, 1, 0)), sd, nrm))
    bolts(b, [Vector((x, y, 0.098)) for x in (-0.12, 0.12) for y in (-0.48, -0.2, 0.08, 0.26)], 0.026)
    bolts(b, [Vector((x, y, 0.043)) for x in (-0.15, 0.15) for y in (-1.1, -0.7, 0.30)], 0.026)
    c = RC; ring_bot = c['cz'] - c['Rc']
    for y0 in (c['yA'], c['yB'] - c['wr']):
        prism(b, [(y0 - 0.01, [(0.16, 0.035), (0.11, ring_bot + 0.005), (-0.11, ring_bot + 0.005), (-0.16, 0.035)]),
                  (y0 + c['wr'] + 0.01, [(0.16, 0.035), (0.11, ring_bot + 0.005), (-0.11, ring_bot + 0.005), (-0.16, 0.035)])],
              const('panel'))
    kz = c['cz'] - c['Rt'] - c['bw'] / 2 + 0.004
    cbox(b, (-0.035, c['yA'] + c['wr'], 0.035), (0.035, c['yB'] - c['wr'], kz), const('gun'), 0.01)
    # --- the cell
    tip, _ = cell(b, chamber, chamber, **c)
    # --- conduit and cables from the cell into the breech
    cbox(b, (-0.045, tip - 0.01, c['cz'] - 0.045), (0.045, BREECH[0] + 0.01, c['cz'] + 0.045),
         lambda p, n: (0.25 * (p.y - tip) / 0.1, 0.26 + 0.105 * (p.z - c['cz'] + 0.045) / 0.09) if abs(n.x) > 0.5 else sw('gun'), 0.012)
    for sx in (-1, 1):
        p0 = Vector((sx * 0.07, c['yB'] - 0.03, c['cz'] + 0.17)); p3 = Vector((sx * 0.1, BREECH[0] + 0.03, 0.47))
        mulib.tube(b, mulib.bezier(p0, p0 + Vector((0, 0.08, 0.08)), p3 + Vector((0, -0.08, 0.03)), p3, 8), 0.018, sw('black'), 8)
    # --- the breech: a chunky octagonal block
    zc = 0.35
    big = rch(0.32, 0.30, 0.075, 0, zc); small = rch(0.27, 0.25, 0.06, 0, zc)
    prism(b, [(BREECH[0], small), (BREECH[0] + 0.035, big), (BREECH[1] - 0.03, big), (BREECH[1] + 0.01, small)], const('gun'))
    for sx in (-1, 1):                                                               # breech cooling ribs
        for z in (0.27, 0.43):
            cbox(b, (sx * 0.16 - 0.015, -0.52, z - 0.014), (sx * 0.16 + 0.015, -0.42, z + 0.014), const('steel'), 0.006)
    cbox(b, (0.16, -0.52, 0.30), (0.19, -0.42, 0.40), const('plate'), 0.01)           # breech side block
    cbox(b, (0.19, -0.49, 0.33), (0.25, -0.45, 0.37), const('black'), 0.008)          # its lever
    bolts(b, [Vector((x, BREECH[0] - 0.002, zc + z)) for x in (-0.09, 0.09) for z in (-0.09, 0.09)], 0.028)
    # --- the receiver: chamfered body, tapered nose, layered side plates, rail, vents
    full = rch(0.24, 0.26, 0.04, 0, 0.35); nose = rch(0.18, 0.2, 0.035, 0, ZB)
    prism(b, [(RECV[0], full), (0.20, full), (RECV[1], nose)], const('gun'))
    (py0, py1), (pz0, pz1) = SIDE
    def label_uv(p, n):
        if abs(n.x) < 0.5: return sw('plate')
        s_ = (p.y - py0) / (py1 - py0)
        if n.x < 0: s_ = 1 - s_
        return (0.02 + 0.96 * s_, LABEL_V[0] + (LABEL_V[1] - LABEL_V[0]) * (p.z - pz0) / (pz1 - pz0))
    plate = [(py0, pz0), (py1 - 0.06, pz0), (py1, pz0 + 0.06), (py1, pz1), (py0 + 0.03, pz1), (py0, pz1 - 0.03)]
    upper = [(py0 + 0.06, pz1 - 0.07), (py1 - 0.12, pz1 - 0.07), (py1 - 0.06, pz1 + 0.025), (py0 + 0.03, pz1 + 0.025)]
    for sx in (-1, 1):
        xs = sorted((sx * 0.115, sx * 0.14))
        prism(b, [(xs[0], plate), (xs[1], plate)], label_uv, 'x')
        xs = sorted((sx * 0.115, sx * 0.152))
        prism(b, [(xs[0], upper), (xs[1], upper)], const('plate'), 'x')
        bolts(b, [Vector((sx * 0.143, y, z)) for y, z in ((py0 + 0.025, pz0 + 0.025), (py1 - 0.03, pz0 + 0.025),
                                                          (py0 + 0.03, pz1 - 0.06))], 0.022)
        cbox(b, (sx * 0.12 - 0.01, -0.36, 0.25), (sx * 0.12 + 0.01, -0.31, 0.45), const('black'), 0.0)   # plate stops
    cbox(b, (-0.04, -0.20, 0.48), (0.04, 0.26, 0.50), const('black'), 0.008)           # rail
    for y in (-0.17, -0.09, -0.01, 0.07, 0.15, 0.23):
        cbox(b, (-0.05, y - 0.015, 0.495), (0.05, y + 0.015, 0.515), const('gun'), 0.006)
    for y in (-0.355, -0.315, -0.275, -0.235):                                        # vents
        cbox(b, (-0.08, y - 0.012, 0.47), (0.08, y + 0.012, 0.505), const('steel'), 0.005)
    # receiver underside: a chin block and the barrel collar at the nose
    cbox(b, (-0.09, -0.10, 0.20), (0.09, 0.26, 0.23), const('panel'), 0.012)
    # --- the barrel: root shroud, octagonal tube, ribs, accelerator collars
    lathe(b, [(0.24, 0.085), (0.26, 0.095), (0.40, 0.095), (0.44, 0.075), (0.44, BARREL_A)], any_uv('gun'), 8, ZB)
    lathe(b, [(0.44, BARREL_A), (BRAKE[0] + 0.02, BARREL_A)], any_uv('steel'), 8, ZB)
    for y in (0.27, 0.31, 0.35):                                                     # the shroud's cooling fins
        lathe(b, [(y, 0.095), (y, 0.118), (y + 0.022, 0.118), (y + 0.022, 0.095)], any_uv('steel'), 8, ZB)
    for sz in (1, -1):
        z0, z1 = sorted((ZB + sz * 0.055, ZB + sz * 0.088))
        cbox(b, (-0.016, 0.42, z0), (0.016, BRAKE[0] + 0.01, z1), const('gun'), 0.005)
    for y in COLLARS:
        y0, y1 = y - COLLAR_L / 2, y + COLLAR_L / 2
        lp, ch = 0.03, 0.012
        lathe(b, [(y0, BARREL_A), (y0, COLLAR_A - ch), (y0 + ch, COLLAR_A), (y0 + lp, COLLAR_A), (y0 + lp, COLLAR_G)], any_uv('gun'), 8, ZB)
        lathe(coils, [(y0 + lp, COLLAR_G), (y1 - lp, COLLAR_G)], any_uv('glow'), 8, ZB)
        lathe(b, [(y1 - lp, COLLAR_G), (y1 - lp, COLLAR_A), (y1 - ch, COLLAR_A), (y1, COLLAR_A - ch), (y1, BARREL_A)], any_uv('gun'), 8, ZB)
        for sx in (-1, 1):                                                           # clamp bolts on the sides
            bolts(b, [Vector((sx * (COLLAR_A + 0.006), yy, ZB)) for yy in (y0 + lp / 2, y1 - lp / 2)], 0.02)
    # glowing accelerator strips in the receiver's nose sides
    for sx in (-1, 1):
        mulib.box(coils, (sx * 0.121, 0.0, 0.31), (0.008, 0.30, 0.025), sw('glow'))
    # a cable run down the -X side, feeding the collars
    p0 = Vector((-0.10, 0.22, 0.30)); p3 = Vector((-0.088, 0.50, ZB - 0.02))
    mulib.tube(b, mulib.bezier(p0, p0 + Vector((0, 0.12, 0)), p3 - Vector((0, 0.12, 0)), p3, 6)
               + [Vector((-0.088, COLLARS[-1], ZB - 0.02))], 0.016, sw('black'), 8)
    # a folded bipod under the barrel: hinge block, two legs, feet
    cbox(b, (-0.07, 0.40, ZB - 0.16), (0.07, 0.50, ZB - 0.085), const('gun'), 0.015)
    for sx in (-1, 1):
        rbar(b, (sx * 0.05, 0.44, ZB - 0.125), (sx * 0.05, 1.12, ZB - 0.125), 0.03, 0.03, sw('steel'), Vector((0, 0, 1)))
        cbox(b, (sx * 0.05 - 0.025, 1.08, ZB - 0.15), (sx * 0.05 + 0.025, 1.16, ZB - 0.105), const('black'), 0.01)
    cbox(b, (-0.05, 0.76, ZB - 0.135), (0.05, 0.80, ZB - 0.115), const('gun'), 0.0)    # the legs' spreader
    # --- the muzzle brake: top and bottom plates, four angular baffles, a dark bore core
    yb0, yb1 = BRAKE
    cbox(b, (-0.095, yb0, ZB + 0.06), (0.095, yb1 - 0.02, ZB + 0.09), const('gun'), 0.01)
    cbox(b, (-0.095, yb0, ZB - 0.09), (0.095, yb1 - 0.02, ZB - 0.06), const('gun'), 0.01)
    lathe(b, [(yb0, 0.042), (yb1 - 0.01, 0.042)], any_uv('bore'), 8, ZB)
    for i, (a, d) in enumerate(((yb0, 0.06), (yb0 + 0.10, 0.045), (yb0 + 0.18, 0.045), (yb1 - 0.075, 0.075))):
        w, h = 0.23 - 0.008 * i, 0.17
        prism(b, [(a, rch(w - 0.02, h - 0.02, 0.045, 0, ZB)), (a + 0.012, rch(w, h, 0.05, 0, ZB)),
                  (a + d - 0.012, rch(w, h, 0.05, 0, ZB)), (a + d, rch(w - 0.03, h - 0.03, 0.04, 0, ZB))], const('gun'))
    ring = [b.v(Vector((p, yb1 + 0.001, q))) for p, q in octa(0.035, 0, ZB)]
    face(b, ring, const('bore'), Vector((0, 1, 0)))
    # --- the scope: mounts, body, flared hood with a lens, eyepiece, turrets
    sz = 0.60
    for y in (-0.095, 0.145):             # (their ends 5 mm past the rail ribs': no shared planes)
        cbox(b, (-0.035, y - 0.025, 0.51), (0.035, y + 0.025, 0.56), const('black'), 0.008)
    prism(b, [(-0.21, rch(0.07, 0.07, 0.018, 0, sz)), (-0.19, rch(0.085, 0.085, 0.02, 0, sz)),
              (0.18, rch(0.085, 0.085, 0.02, 0, sz)), (0.21, rch(0.11, 0.11, 0.03, 0, sz)),
              (0.33, rch(0.125, 0.12, 0.035, 0, sz))], const('gun'))
    prism(b, [(0.30, rch(0.1, 0.095, 0.028, 0, sz)), (0.325, rch(0.1, 0.095, 0.028, 0, sz))], const('lens'))
    prism(b, [(-0.30, rch(0.06, 0.06, 0.016, 0, sz)), (-0.21, rch(0.065, 0.065, 0.018, 0, sz))], const('black'))
    cbox(b, (-0.025, -0.03, sz + 0.04), (0.025, 0.03, sz + 0.07), const('steel'), 0.008)
    cbox(b, (0.04, -0.03, sz - 0.025), (0.07, 0.03, sz + 0.025), const('steel'), 0.008, 'x')
    # a laser rangefinder block on the scope's left, with a lens
    cbox(b, (-0.11, -0.02, sz - 0.03), (-0.045, 0.24, sz + 0.03), const('gun'), 0.012)
    prism(b, [(0.24, rch(0.045, 0.04, 0.01, -0.0775, sz)), (0.25, rch(0.045, 0.04, 0.01, -0.0775, sz))], const('lens'))
    cbox(b, (-0.06, 0.0, sz - 0.02), (-0.04, 0.05, sz + 0.02), const('black'), 0.0)
    return b


def build_rifle(part='AntimatterRifle'):
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    (py0, py1), (pz0, pz1) = SIDE
    mat, glow_img = materials(part, out, label_m=(py1 - py0, pz1 - pz0, LABEL_MID))
    model = mulib.root('model')
    chamber = mulib.Builder(); coils = mulib.Builder()
    b = rifle_body(chamber, coils)
    cg = mulib.empty('chamberGlow', model, (0, 0, 0))
    cl = mulib.empty('coils', model, (0, 0, 0))
    tris = finish(part, model, mat, [('body', b, model), ('cellGlow', chamber, cg), ('coilGlow', coils, cl)])
    mulib.empty('fireTransform', model, (0, FIRE_Y, ZB))
    c = RC
    print(f'{part}: {tris} triangles; y {c["yA"] - 0.08:.2f} to {BRAKE[1]:.2f}, fireTransform at y {FIRE_Y:.2f}, z {ZB:.2f}.')
    # Colliders: the mount, the gun (receiver, barrel, brake, scope), the cell.
    mulib.box_collider(model, (-0.17, PLATE[0], 0), (0.17, PLATE[1], 0.22), 'collider')
    pts = [Vector((x, y, z)) for x in (-0.16, 0.16) for y in (BREECH[0], 0.25) for z in (0.2, 0.5)]
    pts += [Vector((x, y, z)) for x in (-0.115, 0.115) for y in (0.4, BRAKE[1]) for z in (ZB - 0.09, ZB + 0.09)]
    pts += [Vector((x, y, z)) for x in (-0.06, 0.06) for y in (-0.3, 0.33) for z in (0.5, 0.67)]
    mulib.hull_collider(model, pts, 'colliderGun')
    pts = [mulib.P(y, c['Rc'] * 1.02, 2 * math.pi * k / 16, 0, c['cz']) for y in (c['yA'], c['yB']) for k in range(16)]
    pts += [Vector((0, c['yA'] - 0.09, c['cz'])), Vector((0.26, (c['yA'] + c['yB']) / 2, c['cz']))]
    mulib.hull_collider(model, pts, 'colliderCell')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        tint(mat, glow_img)
        target = (0, 0.25, 0.35)
        mulib.render_previews(o['preview'], [
            ('rifle-three-quarter-front.png', (3.6, 4.6, 2.0), glow_on(mat, 1.5), target),
            ('rifle-side.png', (6.2, 0.25, 0.6), glow_on(mat, 1.5), target),
            ('rifle-three-quarter-rear.png', (3.0, -4.4, 1.9), glow_on(mat, 1.5), (0, -0.3, 0.35)),
            ('rifle-cell.png', (1.4, -2.2, 1.1), glow_on(mat, 1.5), (0, -0.85, 0.3)),
            ('rifle-front-detail.png', (1.2, 2.6, 0.9), glow_on(mat, 1.5), (0, 1.3, 0.35)),
            ('rifle-off.png', (3.6, 4.6, 2.0), glow_on(mat, 0.0), target),
            ('rifle-label-px.png', (1.6, 0.6, 0.6), glow_on(mat, 1.5), (0, -0.05, 0.36)),
            ('rifle-label-nx.png', (-1.6, 0.6, 0.6), glow_on(mat, 1.5), (0, -0.05, 0.36)),
        ])

# ---------------------------------------------------------------- the trap

TC = dict(yA=-0.31, yB=0.31, cz=0.255, R=0.135, Rt=0.19, Rc=0.212, bw=0.035, wr=0.065)


def build_trap(part='AntimatterTrap'):
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    mat, glow_img = materials(part, out)
    model = mulib.root('model')
    b = mulib.Builder(); chamber = mulib.Builder(); coils = mulib.Builder()
    c = TC
    tip, top = cell(b, chamber, coils, **c)
    # The cradle: plate, saddles under the rings, a keel under the bottom longeron.
    cbox(b, (-0.17, -0.37, -0.005), (0.17, 0.37, 0.03), const('gun'), 0.012)
    ring_bot = c['cz'] - c['Rc']
    for y0 in (c['yA'], c['yB'] - c['wr']):
        sec = [(0.16, 0.03), (0.12, ring_bot + 0.004), (-0.12, ring_bot + 0.004), (-0.16, 0.03)]
        prism(b, [(y0 - 0.012, sec), (y0 + c['wr'] + 0.012, sec)], const('panel'))
        bolts(b, [Vector((x, y0 + c['wr'] / 2, 0.034)) for x in (-0.145, 0.145)], 0.024)
    bolts(b, [Vector((x, y, 0.034)) for x in (-0.15, 0.15) for y in (-0.35, -0.12, 0.12, 0.35)], 0.024)
    kz = c['cz'] - c['Rt'] - c['bw'] / 2 + 0.004
    cbox(b, (-0.04, c['yA'] + c['wr'], 0.03), (0.04, c['yB'] - c['wr'], kz), const('gun'), 0.012)
    for y in (-0.12, 0.12):                                                       # keel gussets
        prism(b, [(y - 0.012, [(0.1, 0.03), (0.04, kz - 0.005), (-0.04, kz - 0.005), (-0.1, 0.03)]),
                  (y + 0.012, [(0.1, 0.03), (0.04, kz - 0.005), (-0.04, kz - 0.005), (-0.1, 0.03)])], const('gun'))
    # A hazard plate on the plate's front edge.
    cbox(b, (-0.1, 0.33, 0.03), (0.1, 0.36, 0.045),
         lambda p, n: (0.25 * (p.x + 0.1) / 0.2, 0.26 + 0.1 * (p.y - 0.33) / 0.03) if n.z > 0.5 else sw('gun'))
    cg = mulib.empty('chamberGlow', model, (0, 0, 0))
    cl = mulib.empty('coils', model, (0, 0, 0))
    tris = finish(part, model, mat, [('body', b, model), ('cellGlow', chamber, cg), ('coilGlow', coils, cl)])
    print(f'{part}: {tris} triangles; y {c["yA"] - 0.09:.2f} to {tip:.2f}, z 0 to {top:.3f}.')
    pts = [Vector((x, y, z)) for x in (-0.17, 0.17) for y in (-0.37, 0.37) for z in (0, 0.03)]
    pts += [mulib.P(y, c['Rc'] * 1.02, 2 * math.pi * k / 16, 0, c['cz']) for y in (c['yA'], c['yB']) for k in range(16)]
    pts += [Vector((0, c['yA'] - 0.09, c['cz'])), Vector((0, tip, c['cz'])), Vector((0.27, 0, c['cz']))]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        tint(mat, glow_img)
        target = (0, 0, 0.22)
        mulib.render_previews(o['preview'], [
            ('trap-three-quarter.png', (1.7, 1.8, 1.2), glow_on(mat, 1.5), target),
            ('trap-side.png', (2.4, 0.0, 0.3), glow_on(mat, 1.5), target),
            ('trap-three-quarter-rear.png', (-1.4, -1.9, 1.1), glow_on(mat, 1.5), target),
            ('trap-off.png', (1.7, 1.8, 1.2), glow_on(mat, 0.0), target),
        ])
