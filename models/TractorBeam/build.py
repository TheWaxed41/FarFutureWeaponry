"""Tractor Beam: an emitter dish on a yoke turret. A round base plate with a broad yellow-and-black hazard band round
it, a dark turntable, and a safety-yellow yoke (a bridge across the turntable and two arms) carrying the dish on
trunnions. The dish: a pale grey concave front in a chunky dark grey rim, a yellow back and a dark housing behind it,
and three dark prongs rising from lugs on the rim, curving forward and in to hold a collar with the round,
pale-blue glowing lens on the beam axis. The prong tips glow too.

Run with tools/model.py TractorBeam. Writes model.mu, TractorBeam.png (+_NRM, _Emissive).

Axes (Blender): the part attaches by its base plate, at the origin, and stands out of the hull along +Z; the dish
faces +Y (Unity forward) at rest.
Transforms (BDArmory ModuleTurret):
- "yawTransform" (empty at the origin, identity, turns about +Z): the turntable and the yoke.
- "pitchTransform" (empty at (0, 0, PIVOT_Z) on the trunnion axis, child of yawTransform, identity; tilts about its
  local X, + lifts the front): the dish, its prongs and lens.
- "fireTransform" (empty, identity, child of pitchTransform): 3 cm in front of the lens.
- "lens" (empty, child of pitchTransform): the glow group, the lens and the prong tips (mesh "lensGlow").
Texture (1024 x 1024): v 0.25-0.5 the hazard band (u round the base, v across it); v 0-0.25 swatches in eight
columns (see SW); the rest unused.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap

# Sizes (m). Base and yoke in the part's frame (Z up); the dish in the pitch frame (origin on the trunnion axis,
# its axis along +Y).
BASE_R = 0.5
BASE_PROF = [(0.0, BASE_R), (0.075, BASE_R), (0.105, BASE_R - 0.03), (0.105, 0.36)]   # (z, r): side, chamfer, top ring
TT_R, TT_TOP = 0.36, 0.15              # the turntable
BRIDGE = (0.7, 0.22, 0.14, 0.28)       # the yoke's bridge: half width (x), half depth (y), bottom, top
ARM_X0, ARM_X1, ARM_H = 0.62, 0.74, 0.19   # the arms' inner and outer faces, half depth (their top's radius)
PIVOT_Z = 0.95                         # the trunnion axis
DISH_R, RIM_IN = 0.55, 0.46            # the dish's outer radius, the rim's inner radius
RIM_Y = 0.12                           # the rim's front
FRONT_Y0 = -0.22                       # the concave front's centre
PRONG_R = 0.035                        # the prongs: 7 cm thick
PRONG = [(0.5, 0.06), (0.53, 0.3), (0.36, 0.44), (0.15, 0.42)]   # a prong's centreline (r, y), a Bezier
LENS_Y, LENS_R = 0.42, 0.115           # the lens's collar centre (y), the lens radius
PITCH = (-10, 85)
SEG = 40

SW = {'yellow': 0, 'dark': 1, 'dish': 2, 'black': 3, 'metal': 4, 'lens': 5, 'grey': 6, 'yellow2': 7}
YELLOW = np.array([0.92, 0.7, 0.07]); DARK = np.array([0.17, 0.18, 0.19]); DISH = np.array([0.6, 0.62, 0.64])
LENS = np.array([140, 200, 255]) / 255


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.15 + 0.7 * s) / 8, 0.03 + 0.19 * t)
def flat(name): return lambda co, n: sw(name)
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.35, np.float32); em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 40, 5)
    # The hazard band (v 0.25-0.5): ten yellow and ten black diagonal stripes round the base (16 cm each).
    hz = (v >= 0.25) & (v < 0.5)
    hatch = ((u * 10 + (v - 0.25) / 0.25 * 0.45) % 1) < 0.5
    col = np.where(hatch[..., None], YELLOW, np.array([0.06, 0.06, 0.065]))
    alb[hz] = (col * (0.94 + 0.1 * grain[..., None]))[hz]; gl[hz] = 0.35
    w = N // 8
    for nm, c, g in (('yellow', YELLOW, 0.4), ('dark', DARK, 0.4), ('dish', DISH, 0.6), ('black', (0.03, 0.03, 0.035), 0.2),
                     ('metal', (0.42, 0.43, 0.45), 0.6), ('lens', LENS * 0.8, 0.9), ('grey', (0.3, 0.31, 0.32), 0.45),
                     ('yellow2', YELLOW * 0.8, 0.4)):
        k = SW[nm]
        m = (v < 0.25) & (xx >= k * w) & (xx < (k + 1) * w)
        alb[m] = np.array(c) * (0.95 + 0.08 * grain[m, None]); gl[m] = g
        if nm == 'lens': em[m] = 1.0
    main = mulib.save_png('TractorBeam', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('TractorBeam_NRM', mulib.normal_map(grain * 0.5, 0.3), out, data=True, shrink_by=4)
    glow = mulib.save_png('TractorBeam_Emissive', em, out, shrink_by=8)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry helpers

def face(b, verts, uvf, inside):
    """A flat face, turned to face away from the point inside; uvf(co, normal) gives each corner's UV."""
    f = b.bm.faces.new(verts)
    f.smooth = False
    f.normal_update()
    if f.normal.dot(f.calc_center_median() - inside) < 0: f.normal_flip()
    for loop in f.loops: loop[b.uv].uv = uvf(loop.vert.co, f.normal)
    return f


def inset(poly, c):
    """A convex polygon [(p, q)] moved in by c along each edge."""
    n = len(poly)
    area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
    sgn = 1 if area > 0 else -1
    lines = []
    for i in range(n):
        p = Vector(poly[i]); q = Vector(poly[(i + 1) % n]); d = (q - p).normalized()
        lines.append((p + Vector((-d.y, d.x)) * sgn * c, d))
    pts = []
    for i in range(n):
        (p1, d1), (p2, d2) = lines[i - 1], lines[i]
        den = d1.x * d2.y - d1.y * d2.x
        t = ((p2.x - p1.x) * d2.y - (p2.y - p1.y) * d2.x) / den
        pts.append(p1 + d1 * t)
    return pts


def YZX(p, q, e): return Vector((e, p, q))          # profile in (y, z), extruded along x
def XYZ(p, q, e): return Vector((p, q, e))          # profile in (x, y), extruded along z


def cprism(b, poly, e0, e1, c, uvf, W=YZX):
    """A convex profile [(p, q)] extruded from e0 to e1, its two end edges chamfered by c (no chamfer if c is 0)."""
    full = [Vector(p) for p in poly]
    layers = [(inset(poly, c), e0), (full, e0 + c), (full, e1 - c), (inset(poly, c), e1)] if c > 0 else [(full, e0), (full, e1)]
    rings = [[b.v(W(p.x, p.y, e)) for p in pts] for pts, e in layers]
    n = len(poly)
    inside = W(sum(p.x for p in full) / n, sum(p.y for p in full) / n, (e0 + e1) / 2)
    face(b, rings[0], uvf, inside); face(b, rings[-1], uvf, inside)
    for L in range(len(rings) - 1):
        for j in range(n):
            j2 = (j + 1) % n
            face(b, [rings[L][j], rings[L][j2], rings[L + 1][j2], rings[L + 1][j]], uvf, inside)


def ngon(r, n, rot=0.0, cy=0.0, cz=0.0): return [(cy + r * math.cos(rot + 2 * math.pi * k / n), cz + r * math.sin(rot + 2 * math.pi * k / n)) for k in range(n)]


def upright(bm):
    """Turn geometry built round the Y axis (revolve's) to stand along +Z."""
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def finish(b):
    bmesh.ops.triangulate(b.bm, faces=list(b.bm.faces))
    for f in b.bm.faces: f.normal_update()
    return b

# ---------------------------------------------------------------- base and yoke

def base():
    b = mulib.Builder()
    L = [0.0]
    for (y0, r0), (y1, r1) in zip(BASE_PROF, BASE_PROF[1:]): L.append(L[-1] + math.hypot(y1 - y0, r1 - r0))
    th = [2 * math.pi * j / 48 for j in range(48)]
    rings = [[b.v(mulib.P(y, r, t)) for t in th] for y, r in BASE_PROF]
    for i in range(len(BASE_PROF) - 1):
        for j in range(48):
            j2 = (j + 1) % 48
            a0 = (th[j] - math.pi / 2) % (2 * math.pi); a1 = a0 + 2 * math.pi / 48
            v0 = 0.255 + 0.24 * L[i] / L[-1]; v1 = 0.255 + 0.24 * L[i + 1] / L[-1]
            uvs = [(0.005 + 0.99 * a0 / (2 * math.pi), v0), (0.005 + 0.99 * a0 / (2 * math.pi), v1),
                   (0.005 + 0.99 * a1 / (2 * math.pi), v1), (0.005 + 0.99 * a1 / (2 * math.pi), v0)]
            b.face([rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]], uvs, False)
    cap(b, rings[0], (0, 0, 0), sw('dark'), Vector((0, -1, 0)))
    cap(b, rings[-1], (0, BASE_PROF[-1][0], 0), sw('dark'), Vector((0, 1, 0)))
    upright(b.bm)
    return finish(b)


def yoke():
    b = mulib.Builder()
    cprism(b, ngon(TT_R, 24), BASE_PROF[-1][0] - 0.01, TT_TOP, 0.015, lambda co, n: sw('grey') if n.z < 0.9 else sw('dark'), XYZ)
    hx, hy, z0, z1 = BRIDGE
    cprism(b, [(-hy, z0), (hy, z0), (hy, z1), (-hy, z1)], -hx, hx, 0.03, flat('yellow'))
    for s in (-1, 1):
        x0, x1 = sorted((s * ARM_X0, s * ARM_X1))
        poly = [(-ARM_H - 0.04, z0 + 0.02), (ARM_H + 0.04, z0 + 0.02)] + \
               [(ARM_H * math.cos(math.pi * k / 8), PIVOT_Z + ARM_H * math.sin(math.pi * k / 8)) for k in range(9)]
        cprism(b, poly, x0, x1, 0.025, lambda co, n: sw('yellow') if abs(n.x) > 0.7 else sw('yellow2'))
        # The trunnion hub on the arm's outside.
        xa, xb = sorted((s * (ARM_X1 - 0.01), s * (ARM_X1 + 0.06)))
        cprism(b, ngon(0.11, 12, 0, 0, PIVOT_Z), xa, xb, 0.015, lambda co, n: sw('metal') if abs(n.x) > 0.7 else sw('dark'))
    return finish(b)

# ---------------------------------------------------------------- the dish (pitch frame)

def front_y(r): return FRONT_Y0 + (RIM_Y - 0.07 - FRONT_Y0) * (r / RIM_IN) ** 2


def dish():
    b = mulib.Builder()
    # The back housing (dark), the yellow back, the dark rim, the pale concave front and a dark boss at its centre:
    # one closed profile (y, r), in order round the outline (faces outward).
    hous = [(-0.44, 0.19), (-0.415, 0.235), (-0.215, 0.235)]
    back = [(-0.215, 0.235), (-0.17, 0.33), (-0.115, 0.42), (-0.055, 0.5), (-0.02, DISH_R)]
    rim = [(-0.02, DISH_R), (RIM_Y - 0.025, DISH_R), (RIM_Y, DISH_R - 0.025), (RIM_Y, RIM_IN + 0.015), (front_y(RIM_IN), RIM_IN)]
    rs = [RIM_IN, 0.4, 0.33, 0.25, 0.17, 0.09]
    front = [(front_y(r), r) for r in rs]
    boss = [(front_y(0.09), 0.09), (front_y(0.09) + 0.07, 0.075), (front_y(0.09) + 0.09, 0.045)]
    r0 = revolve(b, hous, sw_any('dark'), False, seg=SEG)
    revolve(b, back, sw_any('yellow'), True, seg=SEG)
    revolve(b, rim, sw_any('dark'), False, seg=SEG)
    revolve(b, front, sw_any('dish'), True, seg=SEG)
    r1 = revolve(b, boss, sw_any('grey'), False, seg=SEG)
    cap(b, r0[0], (0, hous[0][0], 0), sw('dark'), Vector((0, -1, 0)))
    cap(b, r1[-1], (0, boss[-1][0], 0), sw('black'), Vector((0, 1, 0)))
    # The lens collar (dark ring) held by the prong tips.
    col = [(LENS_Y - 0.04, 0.165), (LENS_Y + 0.04, 0.165), (LENS_Y + 0.04, 0.105), (LENS_Y - 0.04, 0.105), (LENS_Y - 0.04, 0.165)]
    revolve(b, col, sw_any('dark'), False, seg=24)
    # The prongs, each rising from a lug on the rim.
    for k in range(3):
        a = math.pi / 2 + 2 * math.pi * k / 3
        pts = prong_pts(a)
        mulib.tube(b, pts[:-3] + [pts[-3]], PRONG_R, sw('grey'), sides=10)
        rad = Vector((math.cos(a), 0, math.sin(a))); tan = Vector((-math.sin(a), 0, math.cos(a)))
        mulib.box(b, rad * (DISH_R - 0.06) + Vector((0, RIM_Y + 0.02, 0)), (0.11, 0.08, 0.12), sw('dark'), (rad, Vector((0, 1, 0)), tan))
    # The trunnion stubs and their collars on the rim.
    for s in (-1, 1):
        xa, xb = sorted((s * 0.5, s * (ARM_X0 + 0.02)))
        cprism(b, ngon(0.075, 12), xa, xb, 0.0, flat('metal'))
        xa, xb = sorted((s * 0.49, s * 0.575))
        cprism(b, ngon(0.12, 12), xa, xb, 0.015, lambda co, n: sw('dark') if abs(n.x) > 0.7 else sw('grey'))
    return finish(b)


def prong_pts(a):
    rad = Vector((math.cos(a), 0, math.sin(a)))
    c = [rad * r + Vector((0, y, 0)) for r, y in PRONG]
    return mulib.bezier(c[0], c[1], c[2], c[3], 12)


def lens_glow():
    """The lens (a domed disc in the collar, facing +Y) and a glowing sleeve on each prong's tip."""
    b = mulib.Builder()
    prof = [(LENS_Y - 0.03, LENS_R), (LENS_Y + 0.03, LENS_R), (LENS_Y + 0.055, LENS_R * 0.75), (LENS_Y + 0.07, LENS_R * 0.4)]
    rings = revolve(b, prof, sw_any('lens'), True, seg=24)
    cap(b, rings[0], (0, prof[0][0], 0), sw('lens'), Vector((0, -1, 0)))
    cap(b, rings[-1], (0, LENS_Y + 0.075, 0), sw('lens'), Vector((0, 1, 0)))
    for k in range(3):
        pts = prong_pts(math.pi / 2 + 2 * math.pi * k / 3)
        mulib.tube(b, pts[-4:], PRONG_R + 0.008, sw('lens'), sides=10)
    return finish(b)


def rot_x(co, deg):
    a = math.radians(deg); c, s = math.cos(a), math.sin(a)
    return Vector((co.x, co.y * c - co.z * s, co.y * s + co.z * c))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('TractorBeam', tex, nrm, glow, spec=0.4, shininess=0.45)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(LENS * 0.4), 1)
    model = mulib.root('model')
    parts = {'base': base(), 'yoke': yoke(), 'dish': dish(), 'lensGlow': lens_glow()}
    tris = sum(p.tris() for p in parts.values())
    dverts = [v.co.copy() for k in ('dish', 'lensGlow') for v in parts[k].bm.verts]
    worst = (9, None)
    for deg in range(PITCH[0], PITCH[1] + 1):
        for co in dverts:
            w = rot_x(co, deg); w.z += PIVOT_Z
            floor = BRIDGE[3] if abs(w.x) < BRIDGE[0] and abs(w.y) < BRIDGE[1] + 0.03 else TT_TOP
            if w.z - floor < worst[0]: worst = (w.z - floor, deg, tuple(round(c, 2) for c in co))
    side = max(abs(co.x) for co in dverts if not (co.y ** 2 + co.z ** 2 < 0.12 ** 2 + 1e-6 and abs(co.x) > 0.48))
    allz = [v.co.z for v in parts['yoke'].bm.verts] + [c.z + PIVOT_Z for c in dverts]
    ally = [c.y for c in dverts]; allx = [v.co.x for v in parts['yoke'].bm.verts]
    print(f'Tractor beam: {tris} triangles; {max(allz):.3f} m tall at rest; x {min(allx):.2f}..{max(allx):.2f}; '
          f'dish y {min(ally):.2f}..{max(ally):.2f}; base {2 * BASE_R:.2f} m across.')
    print(f'  clearance over pitch {PITCH}: {worst[0] * 100:.1f} cm at {worst[1]} deg (vertex {worst[2]}); '
          f'dish half width {side:.3f} m vs arms at {ARM_X0} m: gap {(ARM_X0 - side) * 100:.1f} cm.')
    mulib.mesh_object('base', parts['base'].bm, mat, model)
    yaw = mulib.empty('yawTransform', model, (0, 0, 0))
    mulib.mesh_object('yoke', parts['yoke'].bm, mat, yaw)
    pitch = mulib.empty('pitchTransform', yaw, (0, 0, PIVOT_Z))
    mulib.mesh_object('dish', parts['dish'].bm, mat, pitch)
    lens = mulib.empty('lens', pitch, (0, 0, 0))
    mulib.mesh_object('lensGlow', parts['lensGlow'].bm, mat, lens)
    mulib.empty('fireTransform', pitch, (0, LENS_Y + 0.105, 0))
    # Colliders: the base (static), the yoke (turns), the dish (tilts).
    mulib.hull_collider(model, [Vector((BASE_R * math.cos(a), BASE_R * math.sin(a), z)) for a in [2 * math.pi * k / 16 for k in range(16)] for z in (0, 0.105)]
                        + [Vector((TT_R * math.cos(a), TT_R * math.sin(a), TT_TOP)) for a in [2 * math.pi * k / 16 for k in range(16)]])
    hx, hy, z0, z1 = BRIDGE
    mulib.box_collider(yaw, (-hx, -hy, z0), (hx, hy, z1), 'collider')
    for s in (-1, 1):
        x0, x1 = sorted((s * ARM_X0, s * ARM_X1))
        mulib.box_collider(yaw, (x0, -ARM_H - 0.04, z1), (x1, ARM_H + 0.04, PIVOT_Z + ARM_H), 'collider')
    mulib.hull_collider(pitch, [c for c in dverts if abs(c.x) <= DISH_R + 0.01])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
        te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*LENS, 1)
        nt.links.new(te.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def pose(p, on=True):
            def f():
                pitch.rotation_euler = (math.radians(p), 0, 0)
                bsdf.inputs['Emission Strength'].default_value = 3.0 if on else 0.0
            return f
        aim = (0, 0.1, 0.75)
        mulib.render_previews(o['preview'], [
            ('tractor-three-quarter.png', (2.6, 3.4, 1.8), pose(0), aim),
            ('tractor-front.png', (0.4, 4.4, 1.1), pose(0), aim),
            ('tractor-pitch60.png', (2.8, 3.0, 2.2), pose(60), (0, 0.1, 0.9)),
            ('tractor-rear.png', (-2.4, -3.4, 2.0), pose(0, False), aim),
            ('tractor-side-85.png', (4.4, 0.2, 1.0), pose(85), (0, 0, 0.8)),
            ('tractor-side--10.png', (4.4, 0.2, 1.0), pose(-10), (0, 0, 0.8)),
        ])


main()
