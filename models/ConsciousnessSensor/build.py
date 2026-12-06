"""Consciousness Field Sensor, a sci-fi brain in a jar: a squat glass cylinder with a low domed top, full of faintly green
fluid, on a dark metal base with a collar round the glass, bolts and two small status lights. A large red brain
sits low inside on a short stem, six fleshy tendrils trailing from its underside down to the floor of the jar and snaking
along it, and three thick cables come out of the base's sides and down to the hull. Bubbles ("bubble", each its own
object) rise through the fluid beside the brain (ModuleFFWBubbles). The brain's folds glow (the emissive map):
ModuleFFWSensor's glow makes it pulse slowly, brighter while it tracks, and swells it a little with each pulse
("brainPulse").

Run with tools/model.py ConsciousnessSensor. Writes model.mu, ConsciousnessSensor.png (+_NRM, _Emissive,
ConsciousnessGlass.png).

Axes (Blender): it attaches by its base, at the origin, and stands out of the hull along +Z. Texture (1024 x 1024):
u 0-0.5, v 0.5-1 the brain (painted; the brain's own spherical UVs), v 0-0.25 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box

BASE_R, BASE_H = 0.15, 0.1
GLASS_R, GLASS_Z1 = 0.115, 0.23          # the cylinder, from the base's top up to here; then a dome
DOME_H = 0.07                            # the dome's height (a squashed half-ellipse): the glass's top at 0.30
BRAIN = Vector((0, 0, 0.205))            # the brain's centre (a short stem: ~2 cm shows above the socket)
BRAIN_SIZE = (0.078, 0.098, 0.066)       # half-sizes: across (x), front-back (y), up (z)
FLOOR = BASE_H + 0.012                   # the jar's floor
BUBBLE_R = 0.1                           # how far out the bubbles rise (beside the brain, across x)
BUBBLE_TOP = 0.25                        # where the dome closes in on them (ModuleFFWBubbles' top; bottom 0.13)
SEG = 32
SW = {'base': 0, 'metal': 1, 'cable': 2, 'light': 3, 'stem': 4, 'plug': 5, 'bubble': 6}
DARK = np.array([0.13, 0.14, 0.15])


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    # The brain (u 0-0.5, v 0.5-1): raw red, its folds (gyri) a net of soft ridges with dark grooves (sulci).
    H = N // 2
    n1 = mulib.value_noise(H, H, 14, 41); n2 = mulib.value_noise(H, H, 30, 42)
    ridge = 1 - np.abs(2 * (0.65 * n1 + 0.35 * n2) - 1)                 # 1 on the ridges' crests...
    groove = np.clip((0.35 - ridge) * 6, 0, 1)                           # ...the grooves where it's low
    brain = np.array([0.74, 0.27, 0.27]) * (0.75 + 0.35 * ridge)[..., None]
    brain = brain * (1 - 0.6 * groove)[..., None] + np.array([0.3, 0.05, 0.07]) * 0.6 * groove[..., None]
    alb[H:, :H] = brain; gl[H:, :H] = 0.75; hg[H:, :H] = ridge * 5
    # Its glow: the crests of the folds, red; the grooves dark.
    em[H:, :H] = np.array([1.0, 0.25, 0.2]) * (np.clip((ridge - 0.45) * 2, 0, 1) * 0.8 + 0.1)[..., None]
    # Swatches.
    w = N // 8
    grain = mulib.value_noise(N // 4, N, 40, 43)
    for nm, c, g in (('base', DARK, 0.45), ('metal', (0.42, 0.43, 0.45), 0.6), ('cable', (0.06, 0.06, 0.065), 0.35),
                     ('light', (0.3, 0.9, 0.4), 0.8), ('stem', (0.6, 0.2, 0.22), 0.7), ('plug', (0.55, 0.42, 0.18), 0.7),
                     ('bubble', (0.85, 0.97, 0.9), 0.95)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.94 + 0.08 * grain[:, k * w:(k + 1) * w, None]); gl[:N // 4, k * w:(k + 1) * w] = g
    k = SW['light']; em[:N // 4, k * w:(k + 1) * w] = (0.3, 1.0, 0.4)
    main = mulib.save_png('ConsciousnessSensor', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('ConsciousnessSensor_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('ConsciousnessSensor_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    glass = mulib.save_png('ConsciousnessGlass', np.full((16, 16, 3), 1.0, np.float32), out)
    return main, nrm, glow, glass

# ---------------------------------------------------------------- geometry

def upright(bm):
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def merge(b, other):
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def base():
    """The base (built along Y and turned upright): a stepped dark drum, a collar round the glass's foot."""
    b = mulib.Builder()
    prof = [(0.0, BASE_R), (0.02, BASE_R), (0.03, BASE_R - 0.01), (0.075, BASE_R - 0.01), (0.085, BASE_R - 0.004),
            (BASE_H - 0.01, BASE_R - 0.004), (BASE_H, BASE_R - 0.016), (BASE_H, GLASS_R + 0.012),
            (BASE_H + 0.03, GLASS_R + 0.012), (BASE_H + 0.03, GLASS_R)]
    rings = revolve(b, prof, sw_any('base'), False, 0, 0, SEG)
    cap(b, rings[0], (0, 0, 0), sw('base'), Vector((0, -1, 0)))
    # (inside the glass: the floor, metal)
    floor = revolve(b, [(BASE_H + 0.03, GLASS_R), (BASE_H + 0.012, GLASS_R)], sw_any('metal'), False, 0, 0, SEG)
    cap(b, floor[-1], (0, BASE_H + 0.012, 0), sw('metal'), Vector((0, 1, 0)))
    # The stem's socket on the floor.
    s = revolve(b, [(BASE_H + 0.012, 0.04), (BASE_H + 0.03, 0.035), (BASE_H + 0.035, 0.022)], sw_any('metal'), False, 0, 0, 16)
    cap(b, s[-1], (0, BASE_H + 0.035, 0), sw('metal'), Vector((0, 1, 0)))
    upright(b.bm)
    # Bolts round the top step, two status lights, the cables' plugs.
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        box(b, ((BASE_R - 0.012) * math.cos(a), (BASE_R - 0.012) * math.sin(a), BASE_H - 0.002), (0.014, 0.014, 0.01), sw('metal'))
    for k, a in enumerate((math.radians(-80), math.radians(-100))):
        c = Vector((math.cos(a), math.sin(a), 0)) * (BASE_R - 0.004)
        box(b, (c.x, c.y, 0.052), (0.02, 0.02, 0.016), sw('light'), (Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0)), Vector((0, 0, 1))))
    return b


def cables(b):
    """Three thick cables from plugs on the base's sides: out sideways, then bending down to the hull the part sits on,
    the ends going straight down a little below z = 0 (as if plugged into the hull)."""
    for k in range(3):
        a = math.radians(90 + 120 * k)
        out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0))
        p0 = out * (BASE_R - 0.002) + Vector((0, 0, 0.052))
        box(b, p0 + out * 0.01, (0.03, 0.04, 0.04), sw('plug'), (out, side, Vector((0, 0, 1))))
        end = out * 0.245 + side * 0.035 + Vector((0, 0, -0.035))
        pts = mulib.bezier(p0 + out * 0.02, p0 + out * 0.085, end + Vector((0, 0, 0.075)), end, 12)
        mulib.tube(b, pts, 0.019, sw('cable'), sides=10)


def brain():
    """The brain (frame: origin at its centre): a squashed ball with lobes, its fissure down the middle, folds in the
    texture and the normal map; a stem below."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=20, radius=1)
    uv = bm.loops.layers.uv.new('UV')
    for v in bm.verts:
        d = v.co.normalized()
        r = 1.0
        r *= 1 - 0.32 * math.exp(-(d.x / 0.12) ** 2) * max(0.0, d.z + 0.25)     # the fissure between the halves, on top
        r *= 1 + 0.08 * max(0.0, -d.y) * max(0.0, -d.z)                         # the back lobes, low
        r *= 1 - 0.18 * max(0.0, -d.z) ** 2                                     # flatter underneath
        r *= 1 + 0.05 * math.sin(d.x * 9) * math.sin(d.y * 7 + 1) * math.sin(d.z * 8 + 2)   # lumpy
        v.co = Vector((d.x * BRAIN_SIZE[0], d.y * BRAIN_SIZE[1], d.z * BRAIN_SIZE[2])) * r
    for f in bm.faces:
        us = []
        for l in f.loops:
            d = l.vert.co
            u = (math.atan2(d.x, d.y) / (2 * math.pi)) % 1
            us.append(u)
        wrap = max(us) - min(us) > 0.5
        for l, u in zip(f.loops, us):
            d = l.vert.co
            if wrap and u < 0.5: u += 1
            vv = math.acos(max(-1, min(1, d.z / max(1e-6, d.length)))) / math.pi
            # (the brain's area: u 0-0.5, v 0.5-1; u spread over it twice round, so the folds are finer)
            l[uv].uv = (0.01 + (u * 2 % 2) * 0.24, 0.51 + (1 - vv) * 0.48)
        f.smooth = True
    me = bpy.data.meshes.new('tmp'); bm.to_mesh(me); bm.free()
    b = mulib.Builder(); b.bm.from_mesh(me); bpy.data.meshes.remove(me)
    # The stem: down from under the brain to the socket.
    stem = mulib.Builder()
    rings = revolve(stem, [(-(BRAIN.z - BASE_H - 0.035), 0.016), (-BRAIN_SIZE[2] * 0.5, 0.022)], sw_any('stem'), True, 0, 0, 12)
    upright(stem.bm)
    merge(b, stem)
    return b


def tapered(b, pts, r0, r1, uv, sides=8):
    """A round tube along a polyline, its radius going from r0 to r1, its frame carried along without twisting; capped."""
    n = len(pts)
    tang = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    up = Vector((0, 0, 1)) if abs(tang[0].z) < 0.9 else Vector((1, 0, 0))
    nrm = tang[0].cross(up).normalized()
    rings = []
    for i in range(n):
        if i: nrm = (nrm - tang[i] * nrm.dot(tang[i])).normalized()
        bi = tang[i].cross(nrm)
        r = r0 + (r1 - r0) * i / (n - 1)
        rings.append([b.v(pts[i] + (nrm * math.cos(2 * math.pi * k / sides) + bi * math.sin(2 * math.pi * k / sides)) * r) for k in range(sides)])
    for i in range(n - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            b.face(q, [uv] * 4, True, sum((v.co for v in q), Vector()) / 4 - (pts[i] + pts[i + 1]) / 2)
    cap(b, rings[0], pts[0], uv, -tang[0]); cap(b, rings[-1], pts[-1], uv, tang[-1])


def tendrils(b):
    """Six fleshy tendrils from the brain's underside, down to the jar's floor and snaking along it towards the glass."""
    for k in range(6):
        a = math.radians(30 + 60 * k + 12 * math.sin(k * 2.3))
        out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0))
        r0 = 0.011
        top = Vector((0, 0, BRAIN.z - BRAIN_SIZE[2] * 0.6)) + out * 0.035
        land = out * 0.058 + Vector((0, 0, FLOOR + r0 * 0.9))
        pts = mulib.bezier(top, top + Vector((0, 0, -0.025)) + out * 0.005, land + out * -0.012 + Vector((0, 0, 0.012)), land, 6)
        # Along the floor: outwards, winding from side to side, the end curling round near the glass.
        for i in range(1, 11):
            t = i / 10
            r = 0.058 + 0.045 * t
            wig = 0.018 * math.sin(t * 2 * math.pi * 1.4 + k * 1.7) * (0.4 + t)
            pts.append(out * r + side * wig + Vector((0, 0, FLOOR + r0 * 0.9 * (1 - 0.6 * t))))
        tapered(b, pts, r0, 0.004, sw('stem'), sides=8)


def bubbles(model, mat):
    """Bubbles in two columns beside the brain (across x, where it's narrowest), each its own object for
    ModuleFFWBubbles to raise; their places here are only where they start."""
    rng = np.random.default_rng(5)
    for k in range(12):
        a = (0 if k % 2 else math.pi) + rng.uniform(-0.6, 0.6)
        r = BUBBLE_R + rng.uniform(-0.006, 0.006)
        z = rng.uniform(FLOOR + 0.02, BUBBLE_TOP - 0.01)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=rng.uniform(0.005, 0.009))
        uvl = bm.loops.layers.uv.new('UV')
        for f in bm.faces:
            f.smooth = True
            for l in f.loops: l[uvl].uv = sw('bubble')
        ob = mulib.mesh_object('bubble', bm, mat, model)
        ob.location = (r * math.cos(a), r * math.sin(a), z)


def glass():
    b = mulib.Builder()
    dome = [(GLASS_Z1 + DOME_H * math.sin(math.pi / 2 * k / 8), GLASS_R * math.cos(math.pi / 2 * k / 8)) for k in range(9)]
    prof = [(BASE_H + 0.03, GLASS_R), (GLASS_Z1, GLASS_R)] + dome[1:]
    prof[-1] = (prof[-1][0], 0.002)
    rings = revolve(b, prof, lambda y, a: (0.5, 0.5), True, 0, 0, SEG)
    cap(b, rings[-1], (0, GLASS_Z1 + DOME_H, 0), (0.5, 0.5), Vector((0, 1, 0)))
    upright(b.bm)
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow, glass_tex = texture(out)
    mat = mulib.ksp_material('ConsciousnessSensor', tex, nrm, glow, spec=0.4, shininess=0.5)
    gmat = mulib.glass_material('ConsciousnessGlass', glass_tex, (0.45, 0.95, 0.55), 0.32)
    model = mulib.root('model')
    b = base(); cables(b); tendrils(b); tris = b.tris()
    mulib.mesh_object('base', b.bm, mat, model)
    pulse = mulib.empty('brainPulse', model, tuple(BRAIN))
    br = brain(); tris += br.tris()
    mulib.mesh_object('brain', br.bm, mat, pulse)
    bubbles(model, mat)
    g = glass(); tris += g.tris()
    mulib.mesh_object('jar', g.bm, gmat, model)
    print(f'Consciousness sensor: {tris} triangles; {GLASS_Z1 + DOME_H:.3f} m tall.')
    pts = [Vector((BASE_R * math.cos(a), BASE_R * math.sin(a), z)) for a in [2 * math.pi * k / 12 for k in range(12)] for z in (0, BASE_H)]
    pts += [Vector((GLASS_R * math.cos(a), GLASS_R * math.sin(a), GLASS_Z1)) for a in [2 * math.pi * k / 12 for k in range(12)]]
    pts += [Vector((0, 0, GLASS_Z1 + DOME_H))]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 1.2
        mulib.render_previews(o['preview'], [
            ('brain-front.png', (0.4, -1.2, 0.55), None, (0, 0, 0.15)),
            ('brain-side.png', (1.1, -0.5, 0.3), None, (0, 0, 0.15)),
            ('brain-close.png', (0.2, -0.65, 0.3), None, (0, 0, 0.2)),
        ])


main()
