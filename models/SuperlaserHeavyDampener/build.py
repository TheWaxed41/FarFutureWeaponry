"""TB-D5 Heavy Gravitational Flux Dampener: the TB-D's gimbal (models/SuperlaserDampener/build.py: its rings, pylons and
projectors) two and three quarter times the size, in a cradle of four armoured buttresses, with Graviolium tanks along both
sides feeding it.

Run with tools/model.py SuperlaserHeavyDampener. Writes model.mu, SuperlaserHeavyDampener.png (+_NRM, _Emissive).
Axes (Blender): +Z out of the hull, attached by its base at the origin; 5.0 m (X) x 6.0 m (Y) x 3.9 m (Z). The gimbal's centre at
(0, 0, 1.98). Transforms as the TB-D's: "ringA" (spins about its X), "ringB" under it (about its Z, Unity Y); glow groups "core"
(violet) and "rings".
"""
import importlib.util, math, os, sys

_p = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserDampener', 'build.py')
_s = importlib.util.spec_from_file_location('dampener_build', _p)
D0 = importlib.util.module_from_spec(_s); _s.loader.exec_module(D0)
S, K, mulib, zlathe, ring = D0.S, D0.K, D0.mulib, D0.zlathe, D0.ring
import bpy
from mathutils import Matrix, Vector

PART = 'SuperlaserHeavyDampener'
G = 2.75
C = D0.C * G


def big(fn, *a):
    b = mulib.Builder(); fn(b, *a) if fn is not D0.core_glow else None
    return b


def scale(b):
    for v in b.bm.verts: v.co *= G
    return b


def extras(b):
    top = D0.BZ * G
    # a skirt round the base, wider than the TB-D's
    K.blk(b, (-2.5, -3.0, 0.0), (2.5, 3.0, 0.20), 'hulldark', 0.10, 'hull')
    for x in (-2.38, 2.38):
        for k in range(13): K.bolt(b, (x, -2.7 + 0.45 * k, 0.20), (0, 0, 1), 0.05, 0.03)
    # four buttresses at the corners, arching in over the gimbal's shoulders to a ring above it
    for sx in (-1, 1):
        for sy in (-1, 1):
            pts = [Vector((sx * 2.05, sy * 2.45, 0.15)), Vector((sx * 2.02, sy * 2.30, 1.55)), Vector((sx * 1.72, sy * 1.85, 2.75)), Vector((sx * 0.95, sy * 1.08, 3.62))]
            side = Vector((sy, -sx, 0)).normalized()
            for i, (p, q) in enumerate(zip(pts, pts[1:])):
                w = 0.20 - 0.03 * i
                K.beam(b, p - (q - p).normalized() * 0.05, q + (q - p).normalized() * 0.05, side, w, w * 0.8, ['hull', 'panel', 'hull'][i], 0.05)
            for p in pts[1:3]: K.nprism(b, p, side, 0.21, -0.22, 0.22, 10, 'trim', 'steel')
    ring(b, 3.56, 3.80, 1.18, 1.48, 32, 'trim', inner='hulldark', top='hull', bottom='recess')
    S.bolt_ring(b, 3.80, 1.33, 16, size=0.05, h=0.03)
    # a Graviolium tank along each side (between the buttresses, outside the pylons)
    for s in (-1, 1):
        M = Matrix.Translation((s * 2.34, 0, 0.62)) @ Matrix.Rotation(-math.pi / 2, 4, 'X')
        zlathe(b, [(-1.85, 0.0), (-1.85, 0.20), (-1.70, 0.36), (-1.30, 0.36), (-1.30, 0.39), (-1.16, 0.39), (-1.16, 0.36), (1.16, 0.36), (1.16, 0.39), (1.30, 0.39), (1.30, 0.36),
                   (1.70, 0.36), (1.85, 0.20), (1.85, 0.0)], 20, 'panel',
               ['trim', 'trim', 'hull', 'trim', 'trim', 'trim', 'panel', 'trim', 'trim', 'trim', 'hull', 'trim', 'trim'], M=M)
        for y in (-0.7, 0.7):
            K.blk(b, (s * 2.34 - 0.30, y - 0.09, 0.18), (s * 2.34 + 0.30, y + 0.09, 0.45), 'hulldark', 0.03)
            K.beam(b, (s * 2.10, y, 0.72), (s * 1.98, y * 0.6, 1.1), (0, 1, 0), 0.07, 0.07, 'steel', 0.02)
    # the code plate on the +X skirt's step (over two of its bolts)
    K.blk(b, (2.02, -2.95, 0.19), (2.45, -2.05, 0.245), 'hulldark', special=[((0, 0, 1), 'plateD')])


def tank_glow(b):
    for s in (-1, 1):
        M = Matrix.Translation((s * 2.34, 0, 0.62)) @ Matrix.Rotation(-math.pi / 2, 4, 'X')
        for y in (-0.95, 0.0, 0.95): ring(b, y - 0.05, y + 0.05, 0.35, 0.372, 20, 'gravglow', M=M)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    S.setup(D0.EXTRA)
    tex, nrm, glow = S.texture(PART, out, [('plateD', (0.9, 0.43), [('TB-D5', 0.16, 0.66), ('HEAVY FLUX DAMPENER', 0.055, 0.28)])], seed=71)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    b = scale(big(D0.body))
    for v in b.bm.verts:        # (the TB-D's own underside: up inside the skirt, or the two fight)
        if v.co.z < 1e-4: v.co.z = 0.05
    extras(b)
    bo = K.mesh(PART, b, mat, model)
    ce = mulib.empty('core', model, (0, 0, 0)); g = scale(D0.core_glow()); tank_glow(g); co = K.mesh('coreGlow', g, mat, ce)
    ea = mulib.empty('ringA', model, tuple(C)); ao = K.mesh('ringAMesh', scale(big(D0.ring_a)), mat, ea)
    gao = K.mesh('ringAGlow', scale(big(D0.ring_glow, D0.RA, D0.TO_Y, 40)), mat, mulib.empty('rings', ea, (0, 0, 0)))
    eb = mulib.empty('ringB', ea, (0, 0, 0)); bo2 = K.mesh('ringBMesh', scale(big(D0.ring_b)), mat, eb)
    gbo = K.mesh('ringBGlow', scale(big(D0.ring_glow, D0.RB, D0.TO_X, 36)), mat, mulib.empty('rings', eb, (0, 0, 0)))
    K.report(PART, [bo, co, ao, gao, bo2, gbo])
    mulib.hull_collider(model, [Vector((x, y, z)) for x in (-2.5, 2.5) for y in (-3, 3) for z in (0, 0.2)] + [Vector((x, y, 1.0)) for x in (-2.7, 2.7) for y in (-1.85, 1.85)]
                        + [Vector((1.5 * math.cos(k * math.pi / 4), 1.5 * math.sin(k * math.pi / 4), 3.8)) for k in range(8)] + [Vector((x, y, 2.75)) for x in (-1.9, 1.9) for y in (-2.0, 2.0)])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        nt = mat.node_tree; te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
        nt.links.new(te.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Emission Color']); nt.nodes['Principled BSDF'].inputs['Emission Strength'].default_value = 1.5
        t = (0, 0, 1.7)
        def pose(): ea.rotation_euler = (math.radians(40), 0, 0); eb.rotation_euler = (0, 0, math.radians(60))
        mulib.render_previews(o['preview'], [('a.png', (12.5, -13, 8), None, t), ('b.png', (2, -18, 4), None, t), ('c.png', (10, 13, 11), pose, t)], size=520, samples=16)


if __name__ == '__main__':
    main()
