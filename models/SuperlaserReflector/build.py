"""TB-L Beam Reflector: a polished round mirror, 3.4 m across, in a heavy bolted frame. Behind it, a finned heat spreader drawn
together by copper pipes into one thermal port. A foot on one side mounts it to a hull, its face across the hull.

Run with tools/model.py SuperlaserReflector. Writes model.mu, SuperlaserReflector.png (+_NRM, _Emissive) and the mirror's.
Axes (Blender): the mirror faces +Z (KSP/Unity +Y), its face at z = 0, its middle at the origin. The thermal port (a stack
node) at (0, 0, -1.0) faces -Z. The foot's plate is at y = -2.2 (KSP z = -2.2), facing -Y: the surface attachment.
Transforms: "SuperlaserReflector" (static), "mirror" > "mirrorFace" (its own material, SuperlaserReflectorMirror, which
ModuleFFWReflector makes a real mirror), "coil" (the glowing ring round the face). Colliders: the drum, the foot.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserShaft'))
import numpy as np
import slkit as S
from slkit import K, mulib, D, P, radial, tangent
from mathutils import Vector

PART = 'SuperlaserReflector'
RM, RO = 1.70, 1.92
Z = Vector((0, 0, 1))


def body(bs):
    b = bs.m
    S.zlathe(bs, [(-0.62, 0.0, 'hulldark'), (-0.62, 0.62, 'trimdark'), (-0.50, 0.70, 'hulldark'), (-0.34, 1.62, 'trim'), (-0.30, 1.78, 'trim'), (-0.24, RO, 'hull', 3),
                  (0.06, RO, 'trim'), (0.10, RO - 0.05, 'trim', 3), (0.10, RM + 0.10, 'trimdark'), (0.0, RM, 'recess'), (-0.02, RM, 'recess'), (-0.02, 0.0)], 48)
    # the thermal port and its collar
    S.zlathe(bs, [(-1.0, 0.0, 'copperdark'), (-1.0, 0.30, 'copper'), (-0.98, 0.345, 'copper'), (-0.86, 0.345, 'copperdark'), (-0.86, 0.26, 'trimdark'),
                  (-0.74, 0.26, 'copper'), (-0.74, 0.42, 'copper'), (-0.60, 0.42)], 16)
    for k in range(8): K.bolt(b, P(0.345, D(22.5 + 45 * k), -0.92), radial(D(22.5 + 45 * k)), 0.018, 0.01)
    # fins, and copper pipes between them running in to the port
    for k in range(32):
        a = D(11.25 * k + 5.6)
        if k % 4 == 0:
            K.beam(b, P(0.40, a, -0.67), P(1.05, a, -0.70), tangent(a), 0.05, 0.05, 'copper', 0.018)
            K.beam(b, P(1.03, a, -0.71), P(1.60, a, -0.36), tangent(a), 0.05, 0.05, 'copper', 0.018)
            continue
        lo = [P(0.72, a, -0.46), P(0.86, a, -0.74), P(1.30, a, -0.74), P(1.62, a, -0.50), P(1.62, a, -0.30)]
        t = tangent(a) * 0.016
        K.loft(b, [p - t for p in lo], [p + t for p in lo], 'trimdark')
    # clamps round the frame
    for k in range(8):
        a = D(22.5 + 45 * k)
        S.obox(b, P(RO - 0.01, a, -0.08), radial(a), Z, 0.17, 0.21, 0.05, 'trimdark', ch=0.05)
        S.obox(b, P(RO - 0.10, a, 0.11), Z, radial(a), 0.17, 0.10, 0.025, 'trimdark', ch=0.03)
        for x in (-0.1, 0.1): K.bolt(b, P(RO - 0.10, a, 0.135) + tangent(a) * x, Z, 0.026, 0.014)
    # the foot (-Y): two arms down to a plate
    dn = Vector((0, -1, 0))
    for s in (-1, 1):
        K.beam(b, (s * 0.55, -1.72, -0.10), (s * 0.42, -2.14, -0.10), Z, 0.15, 0.10, 'hull', 0.03)
        K.nprism(b, (s * 0.55, -1.80, -0.10), (s, 0, 0), 0.10, 0.09, 0.14, 12, 'trim', 'bolt')
    S.obox(b, (0, -2.16, -0.10), dn, Z, 0.75, 0.34, 0.04, 'hull', ch=0.08)
    for x in (-0.62, 0.62):
        for z in (-0.32, 0.12): K.bolt(b, (x, -2.12, z), (0, 1, 0), 0.035, 0.02)
    # the code plate, across the arms
    S.obox(b, (0, -2.005, 0.125), Z, (0, 1, 0), 0.29, 0.109, 0.015, 'trimdark', 'stencil', ch=0.012)
    S.obox(b, (0, -1.98, 0.05), Z, (0, 1, 0), 0.40, 0.12, 0.06, 'hulldark', ch=0.02)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.72, 0.27), [('TB-L', 0.095, 0.66), ('BEAM REFLECTOR', 0.04, 0.25)], seed=67)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders(); body(bs)
    hull = K.mesh(PART, bs.m, mat, model)
    g = S.Builders()
    S.zlathe(g, [(0.085, RM + 0.11, 'glow'), (0.085, RM + 0.15, 'glow'), (0.106, RM + 0.15, 'glow'), (0.106, RM + 0.11, 'glow'), (0.085, RM + 0.11)], 48)
    go = K.mesh('coilGlow', g.g, mat, mulib.empty('coil', model, (0, 0, 0)))
    n = 32
    white = mulib.save_png(PART + 'Mirror', np.full((n, n, 3), 0.86, np.float32), out, alpha=np.ones((n, n), np.float32))
    mm = mulib.ksp_material(PART + 'Mirror', white, None, None, spec=1.0, shininess=1.0)
    bsdf = mm.node_tree.nodes['Principled BSDF']; bsdf.inputs['Metallic'].default_value = 1; bsdf.inputs['Roughness'].default_value = 0.03
    f = mulib.Builder(); K.REG['mir'] = (0.1, 0.1, 0.9, 0.9)
    K.poly(f, [P(RM / math.cos(math.pi / 48), D(3.75 + 7.5 * k), 0) for k in range(48)], 'mir', Z)
    fo = K.mesh('mirrorFace', f, mm, mulib.empty('mirror', model, (0, 0, 0)))
    K.report(PART, [hull, go, fo])
    mulib.hull_collider(model, [P(RO, D(22.5 * k), z) for k in range(16) for z in (-0.35, 0.1)] + [P(0.5, D(45 * k), -1.0) for k in range(8)])
    mulib.box_collider(model, (-0.75, -2.2, -0.44), (0.75, -1.7, 0.24))
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        S.glow_preview(mat, glow, 1.5)
        mulib.render_previews(o['preview'], [('a.png', (4.5, -7, 6.5), None, (0, -0.2, -0.2)), ('b.png', (4, -6, -6.5), None, (0, -0.2, -0.3)), ('c.png', (9, -1, 0.6), None, (0, -0.2, -0.3))], size=520, samples=16)


if __name__ == '__main__':
    main()
