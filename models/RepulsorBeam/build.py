"""Gravitolium Repulsor Beam, the "gravitolium core": a fixed forward gun firing a dark-violet beam that pushes or pulls
what it hits. At the back, the Gravity Bomb's idea: a glowing violet core (its own object, "core", which FFW's
ModuleFFWBlackHole can turn into a tiny lensing black hole) held in a cage of four chunky bars between a rear
housing and a front housing. From the front housing a tapered hub carries two thick curved horns, left and right,
that sweep forward and curve in towards the beam's axis like a tuning fork, with violet glowing strips along their
inner faces and a violet emitter lens in the hub's nose. Worn blackened steel with dark-violet painted accents, on a
mount block and base plate.

Run with tools/model.py RepulsorBeam. Writes model.mu, RepulsorBeam.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its base, at the origin (under roughly its centre of mass), and stands out of the hull
along +Z; it fires along +Y. The beam's axis is along Y at height AX.
Transforms (children of the model root, identity rotation):
- "core": the core sphere (radius CORE_R, origin at its centre on the axis). Nothing else sits inside its sphere.
- "hornGlow" (empty) with "hornStrips" (the horns' inner strips and the hub's emitter lens): glow group (violet).
- "fireTransform": on the axis between the horn tips.
Texture (1024 x 1024): swatches in eight columns (SW), the full height each.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from mathutils import Vector

import mulib
from mulib import revolve, cap, box, bezier

# Sizes (m).
AX = 0.38                                # the axis height
CORE_R, CORE_Y = 0.17, -0.27             # the core: radius and centre along Y
Y_REAR0, Y_REAR1 = -0.60, -0.46          # the rear housing
Y_FRONT0, Y_FRONT1 = -0.08, 0.10         # the front housing
R_HOUS = 0.29
Y_HUB1, R_HUB0, R_HUB1 = 0.30, 0.24, 0.15        # the hub: a cone forward from the front housing
R_EMIT, Y_EMIT = 0.085, 0.27             # the emitter lens in the hub's nose
BAR_RC, BAR_S = 0.25, 0.06               # the cage bars: centreline radius, square section
BAR_ANGLES = (45, 135, 225, 315)
# A horn's centreline (x, y) for the +X horn (the other is its mirror), a Bezier from inside the hub to the tip.
HORN = ((0.15, 0.08), (0.38, 0.32), (0.36, 0.82), (0.135, 1.0))
HORN_W, HORN_H = (0.105, 0.075), (0.16, 0.1)   # section (across, up) at the root and the tip
STRIP_T = (0.28, 0.93)                   # where along the horn (Bezier t) its inner strip runs
STRIP_H = 0.05
FIRE_Y = 1.04
SEG = 40
SW = {'steel': 0, 'dark': 1, 'violet': 2, 'core': 3, 'glow': 4, 'inside': 5, 'base': 6, 'edge': 7}
STEEL = np.array([0.17, 0.165, 0.175]); VIOLET = np.array([0.24, 0.1, 0.38])
GLOW = np.array([150, 60, 255]) / 255


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.96 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), (y + 0.6) / 1.7)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.3, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    w = N // 8
    wear = mulib.value_noise(N, N, 24, 5) * 0.6 + mulib.value_noise(N, N, 90, 6) * 0.4
    pit = mulib.value_noise(N, N, 200, 7)
    for name, c, g, worn in (('steel', STEEL, 0.35, True), ('dark', (0.09, 0.085, 0.095), 0.3, True), ('violet', VIOLET, 0.4, True),
                             ('core', (0.45, 0.2, 0.85), 0.9, False), ('glow', (0.6, 0.35, 1.0), 0.9, False),
                             ('inside', (0.03, 0.02, 0.04), 0.1, False), ('base', (0.13, 0.13, 0.14), 0.25, True),
                             ('edge', (0.3, 0.29, 0.3), 0.5, True)):
        k = SW[name]; sl = (slice(None), slice(k * w, (k + 1) * w))
        col = np.array(c, np.float32)
        if worn:
            # Blackened steel: mottled, with paler rubbed patches where the wear noise runs high.
            rub = np.clip((wear[sl] - 0.6) * 4, 0, 1)[..., None]
            alb[sl] = col * (0.85 + 0.3 * wear[sl][..., None]) * (1 - rub) + np.array([0.33, 0.32, 0.33]) * rub
            gl[sl] = g + 0.25 * rub[..., 0]
            hg[sl] = pit[sl] * 1.2 + rub[..., 0] * 0.5
        else:
            alb[sl] = col; gl[sl] = g
    for name, e in (('core', (0.85, 0.7, 1.0)), ('glow', (0.9, 0.85, 1.0))):
        k = SW[name]; em[:, k * w:(k + 1) * w] = e          # (the glow modules multiply by their colour)
    main = mulib.save_png('RepulsorBeam', np.clip(alb, 0, 1), out, alpha=np.clip(gl, 0, 1))
    nrm = mulib.save_png('RepulsorBeam_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('RepulsorBeam_Emissive', np.clip(em, 0, 1), out, shrink_by=8)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def seg(b, prof, name, smooth=False, n=SEG):
    return revolve(b, prof, sw_any(name), smooth, 0, AX, n)


def horn_frame(sign):
    """The horn's centreline (points at the axis height), its section sizes and inward (towards the axis) directions."""
    c = [Vector((sign * x, y, AX)) for x, y in HORN]
    pts = bezier(c[0], c[1], c[2], c[3], 18)
    n = len(pts)
    out = []
    for i, p in enumerate(pts):
        t = i / (n - 1)
        tang = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        side = tang.cross(Vector((0, 0, 1))).normalized()
        if side.x * sign < 0: side = -side                  # (side: away from the axis)
        out.append((t, p, side, HORN_W[0] + (HORN_W[1] - HORN_W[0]) * t, HORN_H[0] + (HORN_H[1] - HORN_H[0]) * t))
    return out


def sweep(b, sections, uv, chamfer=0.0):
    """A closed tube of box section (its corners cut by chamfer x the smaller side) through sections
    [(centre, side, width, height)] (side horizontal, height along Z); the ends capped with fans."""
    up = Vector((0, 0, 1))
    rings = []
    for c, s, w, h in sections:
        k = chamfer * min(w, h)
        outline = [(w / 2, h / 2 - k), (w / 2 - k, h / 2), (-w / 2 + k, h / 2), (-w / 2, h / 2 - k),
                   (-w / 2, -h / 2 + k), (-w / 2 + k, -h / 2), (w / 2 - k, -h / 2), (w / 2, -h / 2 + k)] if k else \
                  [(w / 2, h / 2), (-w / 2, h / 2), (-w / 2, -h / 2), (w / 2, -h / 2)]
        rings.append([b.v(c + s * x + up * z) for x, z in outline])
    n = len(rings[0])
    for i in range(len(rings) - 1):
        mid = (sections[i][0] + sections[i + 1][0]) / 2
        for k in range(n):
            k2 = (k + 1) % n
            q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            b.face(q, [uv] * 4, False, sum((v.co for v in q), Vector()) / 4 - mid)
    for ring, (c, _, _, _), other in ((rings[0], sections[0], sections[1][0]), (rings[-1], sections[-1], sections[-2][0])):
        cap(b, ring, c, uv, c - other)


def body():
    b = mulib.Builder()
    # The rear housing: a domed back with a violet band and a boss, its front face (towards the core) closed.
    rr = seg(b, [(Y_REAR0, 0.12), (Y_REAR0, 0.2), (Y_REAR0 + 0.03, R_HOUS - 0.02), (Y_REAR0 + 0.05, R_HOUS)], 'steel')
    seg(b, [(Y_REAR0 + 0.05, R_HOUS), (Y_REAR1 - 0.04, R_HOUS)], 'violet', True)
    rf = seg(b, [(Y_REAR1 - 0.04, R_HOUS), (Y_REAR1 - 0.01, R_HOUS), (Y_REAR1, R_HOUS - 0.02), (Y_REAR1, 0.2)], 'steel')
    cap(b, rf[-1], (0, Y_REAR1, AX), sw('dark'), Vector((0, 1, 0)))
    boss = seg(b, [(Y_REAR0 - 0.06, 0.09), (Y_REAR0 - 0.04, 0.12), (Y_REAR0, 0.12)], 'edge')
    cap(b, boss[0], (0, Y_REAR0 - 0.06, AX), sw('violet'), Vector((0, -1, 0)))
    # The front housing (its back face towards the core closed), a violet band, then the hub's cone and the nose.
    fb = seg(b, [(Y_FRONT0, 0.2), (Y_FRONT0, R_HOUS - 0.02), (Y_FRONT0 + 0.01, R_HOUS), (Y_FRONT0 + 0.05, R_HOUS)], 'steel')
    cap(b, fb[0], (0, Y_FRONT0, AX), sw('dark'), Vector((0, -1, 0)))
    seg(b, [(Y_FRONT0 + 0.05, R_HOUS), (Y_FRONT1 - 0.05, R_HOUS)], 'violet', True)
    seg(b, [(Y_FRONT1 - 0.05, R_HOUS), (Y_FRONT1 - 0.01, R_HOUS), (Y_FRONT1, R_HOUS - 0.02), (Y_FRONT1, R_HUB0)], 'steel')
    seg(b, [(Y_FRONT1, R_HUB0), (Y_HUB1, R_HUB1)], 'steel', True)
    nr = seg(b, [(Y_HUB1, R_HUB1), (Y_HUB1, R_EMIT + 0.02), (Y_EMIT - 0.01, R_EMIT + 0.02), (Y_EMIT - 0.02, R_EMIT + 0.02)], 'edge')
    cap(b, nr[-1], (0, Y_EMIT - 0.02, AX), sw('inside'), Vector((0, 1, 0)))
    # The cage: four chunky bars (diagonals, so the core shows from the sides and the top), into both housings.
    yl = Y_REAR1 - 0.02; yh = Y_FRONT0 + 0.02
    for a in BAR_ANGLES:
        t = math.radians(a)
        rad = Vector((math.cos(t), 0, math.sin(t))); tan = Vector((-math.sin(t), 0, math.cos(t)))
        box(b, Vector((0, (yl + yh) / 2, AX)) + rad * BAR_RC, (BAR_S, yh - yl, BAR_S), sw('edge'), (tan, Vector((0, 1, 0)), rad))
    # The horns.
    for sign in (1, -1):
        sweep(b, [(p, s, w, h) for t, p, s, w, h in horn_frame(sign)], sw('steel'), 0.22)
    # The mount: a base plate, blocks under the housings and the hub, a spine under the cage.
    box(b, (0, -0.17, 0.025), (0.5, 0.86, 0.05), sw('base'))
    box(b, (0, (Y_REAR0 + Y_REAR1) / 2, 0.08), (0.3, Y_REAR1 - Y_REAR0 - 0.02, 0.1), sw('dark'))
    box(b, (0, (Y_FRONT0 + Y_FRONT1) / 2, 0.08), (0.3, Y_FRONT1 - Y_FRONT0 - 0.02, 0.1), sw('dark'))
    box(b, (0, (Y_FRONT1 + 0.25) / 2 - 0.01, 0.14), (0.16, 0.25 - Y_FRONT1 + 0.02, 0.22), sw('dark'))
    box(b, (0, (Y_REAR1 + Y_FRONT0) / 2, 0.07), (0.12, Y_FRONT0 - Y_REAR1 + 0.04, 0.1), sw('violet'))
    return b


def strips():
    """The horns' glowing inner strips (proud of the inner faces) and the emitter lens in the hub's nose."""
    b = mulib.Builder()
    for sign in (1, -1):
        secs = [(p - s * (w / 2 + 0.004), s, 0.024, STRIP_H) for t, p, s, w, h in horn_frame(sign) if STRIP_T[0] <= t <= STRIP_T[1]]
        sweep(b, secs, sw('glow'))
    n = 6
    prof = [(Y_EMIT - 0.015 + 0.04 * math.sin(math.pi / 2 * i / n), R_EMIT * math.cos(math.pi / 2 * i / n * 0.9)) for i in range(n + 1)]
    rings = seg(b, prof, 'glow', True, 24)
    cap(b, rings[-1], (0, prof[-1][0] + 0.002, AX), sw('glow'), Vector((0, 1, 0)))
    return b


def core():
    """The core: a UV sphere round its own origin (the black-hole shader takes the origin as the hole's centre)."""
    b = mulib.Builder()
    rings, segs = 16, 32
    def pt(i, j):
        la = -math.pi / 2 + math.pi * i / rings; lo = 2 * math.pi * j / segs
        return Vector((CORE_R * math.cos(la) * math.cos(lo), CORE_R * math.sin(la), CORE_R * math.cos(la) * math.sin(lo)))
    rows = [[b.v(pt(i, j)) for j in range(segs)] for i in range(1, rings)]
    for i in range(len(rows) - 1):
        for j in range(segs):
            j2 = (j + 1) % segs
            q = [rows[i][j], rows[i + 1][j], rows[i + 1][j2], rows[i][j2]]
            b.face(q, [sw('core', j / segs, i / rings)] * 4, True, sum((v.co for v in q), Vector()) / 4)
    cap(b, rows[0], (0, -CORE_R, 0), sw('core'), Vector((0, -1, 0)))
    cap(b, rows[-1], (0, CORE_R, 0), sw('core'), Vector((0, 1, 0)))
    return b


def core_clearance(ob_list):
    """The nearest any vertex of the other meshes comes to the core's centre, less its radius (must be > 0)."""
    c = Vector((0, CORE_Y, AX))
    return min((ob.matrix_world @ v.co - c).length for ob in ob_list for v in ob.data.vertices) - CORE_R


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('RepulsorBeam', tex, nrm, glow, spec=0.4, shininess=0.45)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(GLOW * 0.4), 1)       # (reads in the editor; FFW drives it)
    model = mulib.root('model')
    b = body(); tris = b.tris()
    bo = mulib.mesh_object('RepulsorBeam', b.bm, mat, model)
    c = core(); tris += c.tris()
    co = mulib.mesh_object('core', c.bm, mat, model); co.location = (0, CORE_Y, AX)
    hg = mulib.empty('hornGlow', model, (0, 0, 0))
    s = strips(); tris += s.tris()
    so = mulib.mesh_object('hornStrips', s.bm, mat, hg)
    mulib.empty('fireTransform', model, (0, FIRE_Y, AX))
    import bpy
    bpy.context.view_layer.update()
    clear = core_clearance([bo, so])
    hp = [p for sign in (1, -1) for t, p, s_, w, h in horn_frame(sign)]
    xmax = max(abs(p.x) + w / 2 for sign in (1, -1) for t, p, s_, w, h in horn_frame(sign))
    tip_gap = min(abs(p.x) - w / 2 for sign in (1, -1) for t, p, s_, w, h in horn_frame(sign) if t > 0.9) - 0.024
    print(f'Repulsor beam: {tris} triangles; {Y_REAR0 - 0.06:.2f} to {max(p.y for p in hp) + 0.01:.2f} m along Y, '
          f'{2 * xmax:.2f} m wide, {AX + R_HOUS:.2f} m tall; core radius {CORE_R} at y {CORE_Y}, clearance {clear * 100:.1f} cm; '
          f'horn strips {tip_gap * 100:.1f} cm off the axis at the tips.')
    pts = [mulib.P(y, R_HOUS, 2 * math.pi * k / 16, 0, AX) for y in (Y_REAR0, Y_FRONT1) for k in range(16)]
    pts += [Vector((0, Y_REAR0 - 0.06, AX))]
    pts += [p + Vector((0, 0, z)) for p in hp for z in (-0.07, 0.07)]
    pts += [Vector((x, y, 0)) for x in (-0.25, 0.25) for y in (-0.6, 0.26)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*GLOW, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def g(k): return lambda: bsdf.inputs['Emission Strength'].__setattr__('default_value', k)
        mid = (0, 0.2, AX)
        mulib.render_previews(o['preview'], [
            ('repulsor-side.png', (4.0, 0.2, 0.75), g(3), mid),
            ('repulsor-front.png', (2.2, 3.4, 1.5), g(3), mid),
            ('repulsor-back.png', (1.8, -3.2, 1.6), g(3), (0, 0, AX)),
            ('repulsor-top.png', (0.3, 0.2, 4.0), g(3), mid),
        ])


main()
