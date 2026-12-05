"""Consciousness Field Sensor, a sci-fi brain in a jar: a tall glass cylinder with a rounded top, full of faintly green
fluid, on a dark metal base with a collar round the glass, bolts and two small status lights. A brain floats inside on
its stem, and three thick cables come out of the base's sides and down to the hull. The brain's folds glow (the
emissive map): ModuleFFWSensor's glow makes it pulse slowly, brighter while it tracks, and swells it a little with
each pulse ("brainPulse").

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
GLASS_R, GLASS_Z1 = 0.115, 0.36          # the cylinder, from the base's top up to here; then a dome
BRAIN = Vector((0, 0, 0.255))            # the brain's centre
BRAIN_SIZE = (0.065, 0.082, 0.055)       # half-sizes: across (x), front-back (y), up (z)
SEG = 32
SW = {'base': 0, 'metal': 1, 'cable': 2, 'light': 3, 'stem': 4, 'plug': 5}
DARK = np.array([0.13, 0.14, 0.15])


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    # The brain (u 0-0.5, v 0.5-1): pinkish grey, its folds (gyri) a net of soft ridges with dark grooves (sulci).
    H = N // 2
    n1 = mulib.value_noise(H, H, 14, 41); n2 = mulib.value_noise(H, H, 30, 42)
    ridge = 1 - np.abs(2 * (0.65 * n1 + 0.35 * n2) - 1)                 # 1 on the ridges' crests...
    groove = np.clip((0.35 - ridge) * 6, 0, 1)                           # ...the grooves where it's low
    brain = np.array([0.78, 0.6, 0.6]) * (0.75 + 0.3 * ridge)[..., None]
    brain = brain * (1 - 0.55 * groove)[..., None] + np.array([0.35, 0.18, 0.22]) * 0.55 * groove[..., None]
    alb[H:, :H] = brain; gl[H:, :H] = 0.75; hg[H:, :H] = ridge * 5
    # Its glow: the crests of the folds, pale green; the grooves dark.
    em[H:, :H] = np.array([0.55, 1.0, 0.6]) * (np.clip((ridge - 0.45) * 2, 0, 1) * 0.8 + 0.1)[..., None]
    # Swatches.
    w = N // 8
    grain = mulib.value_noise(N // 4, N, 40, 43)
    for nm, c, g in (('base', DARK, 0.45), ('metal', (0.42, 0.43, 0.45), 0.6), ('cable', (0.06, 0.06, 0.065), 0.35),
                     ('light', (0.3, 0.9, 0.4), 0.8), ('stem', (0.62, 0.45, 0.46), 0.6), ('plug', (0.55, 0.42, 0.18), 0.7)):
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
    """Three thick cables from plugs on the base's sides, curving down onto the hull and away."""
    for k in range(3):
        a = math.radians(90 + 120 * k)
        out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0))
        p0 = out * (BASE_R - 0.002) + Vector((0, 0, 0.052))
        box(b, p0 + out * 0.01, (0.03, 0.04, 0.04), sw('plug'), (out, side, Vector((0, 0, 1))))
        pts = mulib.bezier(p0 + out * 0.02, p0 + out * 0.1, out * 0.2 + side * 0.03 + Vector((0, 0, 0.02)),
                           out * 0.32 + side * 0.07 + Vector((0, 0, 0.02)), 10)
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


def glass():
    b = mulib.Builder()
    dome = [(GLASS_Z1 + GLASS_R * math.sin(math.pi / 2 * k / 8), GLASS_R * math.cos(math.pi / 2 * k / 8)) for k in range(9)]
    prof = [(BASE_H + 0.03, GLASS_R), (GLASS_Z1, GLASS_R)] + dome[1:]
    prof[-1] = (prof[-1][0], 0.002)
    rings = revolve(b, prof, lambda y, a: (0.5, 0.5), True, 0, 0, SEG)
    cap(b, rings[-1], (0, GLASS_Z1 + GLASS_R, 0), (0.5, 0.5), Vector((0, 1, 0)))
    upright(b.bm)
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow, glass_tex = texture(out)
    mat = mulib.ksp_material('ConsciousnessSensor', tex, nrm, glow, spec=0.4, shininess=0.5)
    gmat = mulib.glass_material('ConsciousnessGlass', glass_tex, (0.45, 0.95, 0.55), 0.32)
    model = mulib.root('model')
    b = base(); cables(b); tris = b.tris()
    mulib.mesh_object('base', b.bm, mat, model)
    pulse = mulib.empty('brainPulse', model, tuple(BRAIN))
    br = brain(); tris += br.tris()
    mulib.mesh_object('brain', br.bm, mat, pulse)
    g = glass(); tris += g.tris()
    mulib.mesh_object('jar', g.bm, gmat, model)
    print(f'Consciousness sensor: {tris} triangles; {GLASS_Z1 + GLASS_R:.3f} m tall.')
    pts = [Vector((BASE_R * math.cos(a), BASE_R * math.sin(a), z)) for a in [2 * math.pi * k / 12 for k in range(12)] for z in (0, BASE_H)]
    pts += [Vector((GLASS_R * math.cos(a), GLASS_R * math.sin(a), GLASS_Z1)) for a in [2 * math.pi * k / 12 for k in range(12)]]
    pts += [Vector((0, 0, GLASS_Z1 + GLASS_R))]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 1.2
        mulib.render_previews(o['preview'], [
            ('brain-front.png', (0.5, -1.5, 0.75), None, (0, 0, 0.2)),
            ('brain-side.png', (1.4, -0.6, 0.4), None, (0, 0, 0.2)),
            ('brain-close.png', (0.2, -0.75, 0.4), None, (0, 0, 0.26)),
        ])


main()
