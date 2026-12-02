"""Quantum Phase-Shift Missile: an AIM-120 AMRAAM shape (3.6 m long, 0.18 m across) in pale grey with a dark grey
radome, a yellow warhead band, four cropped-delta wings at mid-body and four tail fins, and two thin cyan bands that
glow once it's armed (ModuleFFWArmGlow). Stencilled "QUANTUM PHASE-SHIFT" and, under it, "PROBABLY HERE".
The model is plain on purpose: in game ModuleFFWPhaseBlur lays the PhaseBlur shader over it (shimmering bands and
rim, and faint ghost copies of its outline hopping about it, as if it were in several places at once). The previews
fake those ghosts with two offset see-through copies.

Run with tools/model.py PhaseMissile. Writes model.mu, PhaseMissile.png (+_NRM, _Emissive).

Axes (Blender): +Y forward, +Z up (the rail). Texture (2048 x 2048): v 0-0.5 the body (u along it, v round it from the
top), v 0.75-1 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
import numpy as np
from mathutils import Vector

import mulib
from mulib import P, revolve, cap, fin

R = 0.09
Y_TAIL, Y_TIP = -1.8, 1.8
Y_BOAT, Y_NOSE = -1.68, 1.12            # the short boat-tail starts / the ogive starts
Y_RADOME = 1.3
BANDS = [(-0.62, -0.6), (0.92, 0.94)]   # the glowing cyan bands
Y_TEX0, L_TEX = -1.85, 3.7
SEG = 40
SW = {'grey': 0, 'dark': 1, 'radome': 2, 'inside': 3, 'cyan': 4, 'fin': 5, 'yellow': 6, 'metal': 7}
GREY = np.array([0.7, 0.72, 0.74]); CYAN = np.array([0.3, 0.88, 1.0])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), (y - Y_TAIL) / (Y_TIP - Y_TAIL))


def r_at(y):
    if y >= Y_NOSE:
        t = min(1.0, (y - Y_NOSE) / (Y_TIP - Y_NOSE))
        return max(0.006, R * (1 - t ** 1.8) ** 0.6)
    if y >= Y_BOAT: return R
    s = (y - Y_BOAT) / (Y_TAIL - Y_BOAT)
    return R - 0.012 * s

# ---------------------------------------------------------------- texture

def texture(out):
    N = 2048
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32); em = np.zeros((N, N, 3), np.float32)
    px_u, px_v = N / L_TEX, 0.47 * N / (2 * math.pi * R)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    def row(a): return int(round((0.01 + a / (2 * math.pi) * 0.47) * N))
    body = alb[:1024]; body[:] = GREY; gl[:1024] = 0.55
    body[:, col(Y_RADOME):] = (0.3, 0.31, 0.33)
    body[:, col(0.62):col(0.68)] = (0.82, 0.66, 0.12)                       # (warhead: live)
    for a, b in BANDS: body[:, col(a):col(b)] = CYAN * 0.7; em[:1024, col(a):col(b)] = CYAN
    for y in (Y_BOAT, -1.0, -0.1, 0.55, 0.75, Y_RADOME):
        c = col(y); hg[:1024, c - 1:c + 2] -= 2; body[:, c - 1:c + 2] *= 0.6
    # (+X is 3/2 pi from the top: there u runs forward and v up; on -X both run the other way, so its text is turned
    # half round.)
    cu, cv = 0.0098 * px_u, 0.008 * px_v
    for a, flip in ((3 * math.pi / 2, False), (math.pi / 2, True)):
        s = (1 if not flip else -1) * px_v
        mulib.stencil(body, "QUANTUM PHASE-SHIFT", col(-0.62), row(a) + s * 0.012, cu, cv, (0.2, 0.22, 0.25), flip)
        mulib.stencil(body, "PROBABLY HERE", col(-0.62), row(a) - s * 0.03, cu * 0.6, cv * 0.6, (0.12, 0.45, 0.55), flip)
    body *= (0.95 + 0.08 * mulib.value_noise(1024, N, 40, 61))[..., None]
    w = N // 8
    for name, c, g in (('grey', GREY, 0.55), ('dark', (0.12, 0.12, 0.13), 0.4), ('radome', (0.3, 0.31, 0.33), 0.5), ('inside', (0.03, 0.03, 0.03), 0.1),
                       ('cyan', CYAN * 0.7, 0.5), ('fin', GREY * 0.92, 0.5), ('yellow', (0.82, 0.66, 0.12), 0.4), ('metal', (0.4, 0.41, 0.42), 0.6)):
        k = SW[name]; alb[1536:, k * w:(k + 1) * w] = c; gl[1536:, k * w:(k + 1) * w] = g
    k = SW['cyan']; em[1536:, k * w:(k + 1) * w] = CYAN
    main = mulib.save_png('PhaseMissile', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('PhaseMissile_NRM', mulib.normal_map(hg, 0.3), out, data=True)
    glow = mulib.save_png('PhaseMissile_Emissive', em, out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def body(b):
    revolve(b, [(Y_TAIL, 0.05), (Y_TAIL, R - 0.012)], sw_any('dark'), False, seg=SEG)
    revolve(b, [(Y_TAIL + 0.1, 0.05), (Y_TAIL, 0.05)], sw_any('inside'), True, seg=SEG)
    cap(b, [b.v(P(Y_TAIL + 0.1, 0.05, 2 * math.pi * j / SEG)) for j in range(SEG)], (0, Y_TAIL + 0.1, 0), sw('inside'), Vector((0, -1, 0)))
    ys = [Y_TAIL, Y_BOAT] + [Y_BOAT + k * (Y_NOSE - Y_BOAT) / 12 for k in range(1, 13)] + [Y_NOSE + k * (Y_TIP - 0.003 - Y_NOSE) / 20 for k in range(1, 21)]
    rings = revolve(b, [(y, r_at(y)) for y in ys], body_uv, True, seg=SEG)
    cap(b, rings[-1], (0, Y_TIP, 0), body_uv(Y_TIP - 0.01, 0.1), Vector((0, 1, 0)))


def fins(b):
    side = lambda y, r: sw('fin', (y - Y_TAIL) / 3.6, (r - R) / 0.2)
    for k in range(4):
        th = math.radians(45 + 90 * k)
        fin(b, th, [(0.12, R - 0.003), (0.58, R - 0.003)], [(0.27, R + 0.16), (0.16, R + 0.16)], 0.012, side, sw('dark'))
        fin(b, th, [(Y_TAIL + 0.03, r_at(Y_TAIL + 0.03) - 0.003), (Y_BOAT, R - 0.003), (-1.42, R - 0.003)],
            [(-1.6, R + 0.17), (-1.74, R + 0.17), (Y_TAIL + 0.03, R + 0.1)], 0.01, side, sw('dark'))


def ghost_previews(model_ob):
    """For the previews only: two see-through, glowing copies of the missile, offset as the shader's ghosts are."""
    m = bpy.data.materials.new('ghost'); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    mix = nt.nodes.new('ShaderNodeMixShader'); tr = nt.nodes.new('ShaderNodeBsdfTransparent'); em = nt.nodes.new('ShaderNodeEmission')
    fres = nt.nodes.new('ShaderNodeLayerWeight'); fres.inputs['Blend'].default_value = 0.35
    em.inputs['Color'].default_value = (0.3, 0.88, 1.0, 1); em.inputs['Strength'].default_value = 2
    pw = nt.nodes.new('ShaderNodeMath'); pw.operation = 'POWER'; pw.inputs[1].default_value = 3
    nt.links.new(fres.outputs['Facing'], pw.inputs[0]); nt.links.new(pw.outputs['Value'], mix.inputs['Fac'])
    nt.links.new(tr.outputs['BSDF'], mix.inputs[1]); nt.links.new(em.outputs['Emission'], mix.inputs[2])
    nt.links.new(mix.outputs['Shader'], out.inputs['Surface'])
    for off in ((0.0, 0.0, 0.16), (0.0, -0.1, -0.12)):
        g = model_ob.copy(); g.data = model_ob.data.copy(); g.data.materials.clear(); g.data.materials.append(m)
        g.location = Vector(off); bpy.context.scene.collection.objects.link(g)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('PhaseMissile', tex, nrm, glow, spec=0.5, shininess=0.45)
    model = mulib.root('model')
    b = mulib.Builder(); body(b); fins(b)
    print(f'Phase missile: {b.tris()} triangles.')
    ob = mulib.mesh_object('PhaseMissile', b.bm, mat, model)
    for name in ('boostTransform', 'exhaustTransform'):
        mulib.empty(name, model, (0, Y_TAIL + 0.02, 0), (math.radians(90), 0, 0))
    pts = [P(y, r_at(y) + 0.002, 2 * math.pi * j / 10) for y in [Y_TAIL + k * (Y_TIP - 0.02 - Y_TAIL) / 16 for k in range(17)] for j in range(10)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 2.0
        mulib.render_previews(o['preview'], [
            ('phase-side.png', (8.0, 0.0, 1.6), None, (0, 0, 0)),
            ('phase-front.png', (1.4, 3.6, 0.8), None, (0, 0.6, 0)),
            ('phase-ghosts.png', (5.0, 2.5, 1.6), lambda: ghost_previews(ob), (0, 0, 0)),
        ])

main()
