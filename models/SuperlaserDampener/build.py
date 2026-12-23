"""TB-D Flux Dampener: the superlaser's gravitational flux dampener (it burns Graviolium), a radial part in the superlaser
style (dark gunmetal plating, pale trim, glowing ring grooves; FFW's Graviolium violet for the core).

A heavy chamfered base plate (bolted rim) carries two armour pylons on +-X with bearing housings, a low violet field
pad in the middle and a field projector at each end (+-Y) aimed at the core. Between the pylons hangs a gimbal of two
gyroscopic rings: ringA (upright, across the hull, pivoting on the pylons about X) and, inside it, ringB (pivoting on
ringA's top and bottom pins, about ringA's own Z). Each ring has glowing inlays on both faces. In the middle a
floating spherical Graviolium core (violet), held by the field. The +X pylon carries the stencilled TB-D plate, the
-X pylon a hazard panel.

Run with tools/model.py SuperlaserDampener. Writes model.mu, SuperlaserDampener.png (+_NRM, _Emissive).

Axes (Blender): +Y along the hull, +Z out of it; it attaches by the base plate's bottom at the origin (its middle).
Size: 1.6 m (X; the bearing caps reach +-0.8) x 2.0 m (Y) x 1.28 m (Z). The gimbal's centre is at (0, 0, 0.72).
Transforms:
- "SuperlaserDampener" (the static base, pylons and projectors).
- "ringA": an empty at (0, 0, 0.72), identity; spins about its local X (Unity local X, 1 0 0). Its mesh "ringAMesh"
  and a glow empty "rings" are under it.
- "ringB": an empty under ringA at its origin, identity; spins about its local Z (Blender) = Unity local Y (0 1 0).
  Its mesh "ringBMesh" and a glow empty "rings" are under it. Any angles of the two are clear of each other and of the
  static parts (ringA sweeps a 0.565 m sphere round the centre; everything static stays outside it).
- Glow groups: "core" (an empty at the origin: the core sphere, the field pad and the projectors' tips, violet);
  "rings" (two empties, Blender "rings" and "rings.001", both export as "rings": the ring inlays).
- Collider: "collider" (a convex hull round the base, pylons and the gimbal's sphere).
Texture (1024 x 1024): v 0-0.5 the superlaser swatches (slkit_power.NAMES); v 0.5-0.75, u 0-0.5 the TB-D plate.
Emissive: white ring inlays (tinted at runtime with the crystal's colour), violet Graviolium core.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserGenerator'))
import slkit_power as S
from slkit_power import K, mulib, zlathe, ring
import bpy
from mathutils import Matrix, Vector

PART = 'SuperlaserDampener'
BX, BY, BZ = 0.8, 1.0, 0.14                     # base plate half width, half length, top
C = Vector((0, 0, 0.72))                         # gimbal centre
RA = (0.495, 0.56, 0.05)                         # ringA: inner, outer radius, half width
RB = (0.385, 0.43, 0.04)                         # ringB
CORE_R = 0.27
PY = (0.64, 0.765, 0.22, 0.90)                   # pylons: inner x, outer x, half length, top
PL = dict(w=0.38, h=0.19, z=0.36)
EXTRA = {'plateD': (0.004, 0.504, 0.496, 0.746)}
TO_X = Matrix.Rotation(math.pi / 2, 4, 'Y')      # (local Z -> +X)
TO_Y = Matrix.Rotation(-math.pi / 2, 4, 'X')     # (local Z -> +Y)


def body(b):
    # Base plate and its bolts.
    K.blk(b, (-BX, -BY, 0.0), (BX, BY, BZ), 'hull', 0.05, 'panel')
    for x in (-BX + 0.06, BX - 0.06):
        for y in (-0.9, -0.6, -0.3, 0.3, 0.6, 0.9):
            K.bolt(b, (x, y, BZ), (0, 0, 1), 0.025, 0.014)
    # The field pad (its glowing face is in the core group).
    zlathe(b, [(BZ - 0.005, 0.0), (BZ - 0.005, 0.40), (BZ + 0.007, 0.38), (BZ + 0.007, 0.33), (BZ + 0.001, 0.33), (BZ + 0.001, 0.0)],
           24, 'trim', ['trim', 'trim', 'trim', 'hulldark', 'recess'])
    # Pylons with bearing housings (+-X).
    x0, x1, hy, top = PY
    for s in (-1, 1):
        xa, xb = sorted((s * x0, s * x1))
        K.blk(b, (xa, -hy, BZ - 0.01), (xb, hy, top), 'panel', 0.05, 'hull', axis='x')
        # gussets
        for sy in (-1, 1):
            ya, yb = sorted((sy * hy, sy * (hy + 0.16)))
            K.prism(b, [(xa + 0.02, BZ - 0.01), (xb - 0.02, BZ - 0.01), (xb - 0.02, BZ + 0.04), (xa + 0.02, BZ + 0.04)], ya, yb, 'hulldark')
            K.beam(b, (s * (x0 + x1) / 2, sy * hy, 0.5), (s * (x0 + x1) / 2, sy * (hy + 0.15), BZ + 0.03), (1, 0, 0), 0.06, 0.035, 'hulldark', 0.01)
        M = Matrix.Translation(C) @ TO_X
        za, zb = sorted((s * 0.60, s * (x0 + 0.005)))
        ring(b, za, zb, 0.065, 0.19, 24, 'trim', inner='recess', top='hulldark', bottom='hulldark', M=M)
        K.nprism(b, C + Vector((s * x1, 0, 0)), (s, 0, 0), 0.12, -0.005, 0.03, 12, 'trim', 'steel')
        for k in range(6):
            t = 2 * math.pi * (k + 0.5) / 6
            K.bolt(b, C + Vector((s * (x1 + 0.03), 0.085 * math.cos(t), 0.085 * math.sin(t))), (s, 0, 0), 0.016, 0.01)
    # +X plate, -X hazard panel.
    w, h, z = PL['w'], PL['h'], PL['z']
    K.blk(b, (x1 - 0.005, -w / 2, z - h / 2), (x1 + 0.01, w / 2, z + h / 2), 'hulldark', special=[((1, 0, 0), 'plateD')], axis='x')
    K.blk(b, (-x1 - 0.01, -w / 2, z - h / 2), (-x1 + 0.005, w / 2, z + h / 2), 'hulldark', special=[((-1, 0, 0), 'stripe')], axis='x')
    # Field projectors at the ends (+-Y), aimed at the core.
    for s in (-1, 1):
        ya, yb = sorted((s * 0.74, s * 0.95))
        K.blk(b, (-0.2, ya, BZ - 0.01), (0.2, yb, 0.36), 'panel', 0.04, 'hull')
        p, d = projector(s)
        K.nprism(b, p - d * 0.14, d, 0.10, 0.0, 0.10, 12, 'hulldark', 'trim')
        K.nprism(b, p - d * 0.04, d, 0.075, 0.0, 0.04, 12, 'trim', 'recess')
        for x in (-0.15, 0.15):
            K.bolt(b, (x, s * 0.85, 0.36), (0, 0, 1), 0.02, 0.012)


def projector(s):
    """The projector's tip (its glowing lens) and its direction (towards the core)."""
    p = Vector((0, s * 0.80, 0.42))
    return p, (C - p).normalized()


def ring_a(b):
    """ringA in its own frame (origin at the centre): upright across the hull (the XZ plane), pivots on +-X."""
    ring(b, -RA[2], RA[2], RA[0], RA[1], 40, 'hull', inner='hulldark', top='hulldark', bottom='hulldark', M=TO_Y)
    for s in (-1, 1):
        K.nprism(b, (s * (RA[1] - 0.01), 0, 0), (s, 0, 0), 0.05, 0.0, 0.60 - RA[1] + 0.01, 10, 'steel', 'bolt')
        K.nprism(b, (s * (RA[1] - 0.01), 0, 0), (s, 0, 0), 0.085, 0.0, 0.025, 10, 'trim', 'trim')
        K.nprism(b, (0, 0, s * (RA[0] + 0.005)), (0, 0, -s), 0.035, 0.0, RA[0] + 0.005 - 0.449, 8, 'steel', 'bolt')
        K.nprism(b, (0, 0, s * (RA[0] + 0.005)), (0, 0, -s), 0.065, 0.0, 0.02, 10, 'trim', 'trim')
    for k in range(8):                                  # bolts on the outer rim, between the pivots
        t = 2 * math.pi * (k + 0.5) / 8
        d = Vector((math.cos(t), 0, math.sin(t)))
        K.bolt(b, d * RA[1], d, 0.02, 0.012)


def ring_b(b):
    """ringB in its own frame: in the YZ plane, its bosses on +-Z (on ringA's pins)."""
    ring(b, -RB[2], RB[2], RB[0], RB[1], 36, 'panel', inner='hulldark', top='hulldark', bottom='hulldark', M=TO_X)
    for s in (-1, 1):
        K.nprism(b, (0, 0, s * (RB[1] - 0.01)), (0, 0, s), 0.05, 0.0, 0.45 - RB[1] + 0.01, 10, 'trim', 'steel')
    for k in range(8):
        t = 2 * math.pi * (k + 0.5) / 8
        d = Vector((0, math.cos(t), math.sin(t)))
        K.bolt(b, d * RB[1], d, 0.016, 0.01)


def ring_glow(b, rr, M, n):
    for s in (-1, 1):
        z0, z1 = sorted((s * (rr[2] - 0.01), s * (rr[2] + 0.006)))
        ring(b, z0, z1, rr[0] + 0.012, rr[1] - 0.012, n, 'glow', M=M)


def core_glow():
    g = mulib.Builder()
    # (no core sphere since 3.4.0: a black hole appears there while it works, drawn by ModuleFFWDampener)
    zlathe(g, [(BZ, 0.0), (BZ, 0.33), (BZ + 0.004, 0.33), (BZ + 0.004, 0.0)], 24, 'gravglow')
    for s in (-1, 1):
        p, d = projector(s)
        K.nprism(g, p - d * 0.035, d, 0.055, 0.0, 0.04, 12, 'gravglow', 'gravglow')
    return g


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    S.setup(EXTRA)
    tex, nrm, glow = S.texture(PART, out, [('plateD', (PL['w'], PL['h']), [('TB-D', 0.075, 0.66), ('FLUX DAMPENER', 0.03, 0.28)])], seed=24)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    bo = K.mesh(PART, b, mat, model)
    ce = mulib.empty('core', model, (0, 0, 0)); co = K.mesh('coreGlow', core_glow(), mat, ce)
    ea = mulib.empty('ringA', model, tuple(C))
    a = mulib.Builder(); ring_a(a); ao = K.mesh('ringAMesh', a, mat, ea)
    ga = mulib.Builder(); ring_glow(ga, RA, TO_Y, 40)
    ra = mulib.empty('rings', ea, (0, 0, 0)); gao = K.mesh('ringAGlow', ga, mat, ra)
    eb = mulib.empty('ringB', ea, (0, 0, 0))
    bb = mulib.Builder(); ring_b(bb); bo2 = K.mesh('ringBMesh', bb, mat, eb)
    gb = mulib.Builder(); ring_glow(gb, RB, TO_X, 36)
    rb = mulib.empty('rings', eb, (0, 0, 0)); gbo = K.mesh('ringBGlow', gb, mat, rb)
    print('Glow empties:', ce.name, ra.name, rb.name)
    K.report(PART, [bo, co, ao, gao, bo2, gbo])
    pts = [Vector((x, y, z)) for x in (-BX, BX) for y in (-BY, BY) for z in (0.0, BZ)]
    pts += [Vector((x, y, PY[3])) for x in (-PY[1], PY[1]) for y in (-PY[2], PY[2])]
    pts += [C + Vector((0.57 * math.cos(t) * math.cos(p), 0.57 * math.sin(t) * math.cos(p), 0.57 * math.sin(p)))
            for t in [2 * math.pi * k / 12 for k in range(12)] for p in (0.0, 0.6, 1.2)]
    pts += [Vector((x, y, 0.36)) for x in (-0.2, 0.2) for y in (-0.95, 0.95)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0.6)
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('damp-three-quarter.png', (4.2, -4.6, 3.0), t, True),
            ('damp-side.png', (5.5, 0.3, 0.9), t, False),
            ('damp-end.png', (0.4, -6.0, 1.2), t, True),
        ])
        for ob in list(bpy.data.objects):
            if ob.name.startswith(('sun', 'cam')): bpy.data.objects.remove(ob)
        bsdf = mat.node_tree.nodes['Principled BSDF']
        def pose(da, db):
            def f():
                ea.rotation_euler = (math.radians(da), 0, 0); eb.rotation_euler = (0, 0, math.radians(db))
                bsdf.inputs['Emission Strength'].default_value = 3.0
            return f
        mulib.render_previews(o['preview'], [
            ('damp-spun-a.png', (4.2, -4.6, 3.0), pose(35, 55), t),
            ('damp-spun-b.png', (-3.8, 4.4, 2.6), pose(80, 120), t),
            ('damp-spun-c.png', (4.6, 1.5, 1.6), pose(150, 30), t),
        ])
        ea.rotation_euler = (0, 0, 0); eb.rotation_euler = (0, 0, 0)


if __name__ == '__main__':
    main()
