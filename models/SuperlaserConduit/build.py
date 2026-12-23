"""TB-P Power Conduit: the superlaser's armoured power cable (capacitor bank to beam generator), in the superlaser style.
0.625 m across, two straight 16-sided segments joined by an articulated knuckle so it can bend 0..90 deg.

Base segment (static): a pale connector collar at the bottom (the attach face), a smooth armour sleeve carrying the
stencilled TB-P plate (+X), an armoured run of ribs, a pale collar, then a steel neck into the knuckle. The knuckle: a
0.84 m faceted sphere at z = 1.0 with two raised track rings (glowing inlays) and bolted hinge caps on +-X (the hinge
axis). Upper segment (under bendTransform): a steel neck out of the knuckle, a pale collar, an armoured run of ribs
and a connector collar at its end. Along both segments, on +-Y, raised pale channels with glowing strips (the
power flow).

Run with tools/model.py SuperlaserConduit. Writes model.mu, SuperlaserConduit.png (+_NRM, _Emissive).

Axes (Blender): the cable runs up Blender Z (KSP/Unity Y). The bottom end (the attach face) is at z = 0, the knuckle's
centre at z = 1.0, the upper end at z = 2.0 at rest. The knuckle sphere is 0.84 m across and the hinge caps make it
0.98 m wide along X; the cable and collars are 0.625-0.69 m across.
Transforms:
- "SuperlaserConduit" (the base segment and the knuckle, static).
- "bendTransform": an empty at (0, 0, 1.0), identity rotation; the upper segment's mesh "conduitUpper" under it.
  Turning it about its local X (Blender X = Unity X) by +a tips the upper segment towards Blender -Y (Unity -Z);
  the knuckle is clear from 0 to 90 deg both ways (the necks meet only inside the sphere).
- Glow group "flow": two empties named "flow" (Blender "flow" and "flow.001"; both export as "flow"): one under the
  model root with the base strips and the knuckle's track-ring inlays, one under bendTransform with the upper strips.
- Colliders: "collider" (the base and knuckle, convex) and "collider" under bendTransform (the upper segment).
Texture (1024 x 1024): v 0-0.5 the superlaser swatches (slkit_power.NAMES); v 0.5-0.75, u 0-0.5 the TB-P plate.
Emissive: the glow swatches white (neutral (light grey unlit, white emissive), tinted at runtime with the fitted crystal's colour).
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserGenerator'))
import slkit_power as S
from slkit_power import K, mulib, zlathe, ring
import bpy
from mathutils import Matrix, Vector

PART = 'SuperlaserConduit'
N = 16
RC, RRIB, RGAP, RCOL = 0.3125, 0.3125, 0.285, 0.345       # cable sleeve, ribs, between ribs, collars
NECK = 0.25
JOINT = 1.0
SPH = 0.42
PL = dict(w=0.24, h=0.15, z=0.24)
EXTRA = {'plateP': (0.004, 0.504, 0.496, 0.746)}
MX = Matrix.Rotation(math.pi / 2, 4, 'Y')                    # (local Z -> +X: solids round the hinge axis)


def ribs(prof, names, z0, z1, n):
    """n ribs (with gaps between) from z0 to z1, appended to a profile that is at (z0, something)."""
    p = (z1 - z0) / n
    for i in range(n):
        a = z0 + i * p
        prof.extend([(a + 0.012, RGAP), (a + 0.012, RRIB), (a + p - 0.03, RRIB), (a + p - 0.03, RGAP), (a + p, RGAP)])
        names.extend(['hulldark', 'hulldark', 'hull', 'hulldark', 'hulldark'])


def base(b):
    prof = [(0.0, 0.0), (0.0, 0.30), (0.02, RCOL), (0.12, RCOL), (0.14, RC), (0.34, RC), (0.34, RGAP)]
    names = ['hulldark', 'trim', 'trim', 'trim', 'panel', 'hulldark']
    ribs(prof, names, 0.34, 0.54, 3)
    prof.extend([(0.54, RCOL), (0.62, RCOL), (0.62, NECK), (0.95, NECK), (0.95, 0.0)])
    names.extend(['hulldark', 'trim', 'trim', 'steel', 'recess'])
    zlathe(b, prof, N, 'hull', names)
    S.bolts_side(b, 0.07, RCOL, 8, size=0.018, h=0.01, phase=math.pi / 8)
    S.bolts_side(b, 0.58, RCOL, 8, size=0.018, h=0.01, phase=math.pi / 8)
    # The plate on the sleeve (+X).
    w, h, z = PL['w'], PL['h'], PL['z']
    K.blk(b, (RC - 0.006, -w / 2, z - h / 2), (RC + 0.008, w / 2, z + h / 2), 'hulldark', special=[((1, 0, 0), 'plateP')], axis='x')
    # The knuckle: a faceted sphere round the hinge axis (X), track rings, hinge caps.
    lat = [-90, -75, -60, -45, -30, -15, 0, 15, 30, 45, 60, 75, 90]
    sp = [(SPH * math.sin(math.radians(a)), SPH * math.cos(math.radians(a))) for a in lat]
    zlathe(b, sp, 20, 'hull', ['panel', 'hull', 'hull', 'hull', 'panel', 'hull', 'hull', 'panel', 'hull', 'hull', 'hull', 'panel'],
           M=Matrix.Translation((0, 0, JOINT)) @ MX)
    for s in (-1, 1):
        M = Matrix.Translation((0, 0, JOINT)) @ MX
        z0, z1 = sorted((s * 0.25, s * 0.30))
        ring(b, z0, z1, 0.27, 0.34, 24, 'hulldark', M=M)
        z0, z1 = sorted((s * 0.34, s * 0.47))
        ring(b, z0, z1, 0.0, 0.22, 16, 'trim', top='hull', bottom='hull', M=M)
        K.nprism(b, (s * 0.47, 0, JOINT), (s, 0, 0), 0.09, -0.005, 0.035, 6, 'steel', 'bolt')
        for k in range(6):
            t = 2 * math.pi * (k + 0.5) / 6
            K.bolt(b, (s * 0.47, 0.16 * math.cos(t), JOINT + 0.16 * math.sin(t)), (s, 0, 0), 0.018, 0.01)


def upper(b):
    """The upper segment in bendTransform's frame (origin at the knuckle's centre)."""
    prof = [(0.0, 0.0), (0.0, NECK), (0.38, NECK), (0.38, RCOL), (0.47, RCOL), (0.49, RGAP)]
    names = ['recess', 'steel', 'trim', 'trim', 'trim']
    ribs(prof, names, 0.49, 0.86, 5)
    prof.extend([(0.86, RC), (0.88, RCOL), (0.98, RCOL), (1.0, 0.30), (1.0, 0.0)])
    names.extend(['hulldark', 'trim', 'trim', 'trim', 'hulldark'])
    zlathe(b, prof, N, 'hull', names)
    S.bolts_side(b, 0.425, RCOL, 8, size=0.018, h=0.01, phase=math.pi / 8)
    S.bolts_side(b, 0.93, RCOL, 8, size=0.018, h=0.01, phase=math.pi / 8)


def strips(b, z0, z1):
    for s in (-1, 1):
        y0, y1 = sorted((s * (RRIB - 0.012), s * (RRIB + 0.022)))
        K.blk(b, (-0.06, y0, z0), (0.06, y1, z1), 'trim', 0.012, special=[((0, s, 0), 'hulldark')])


def strip_glow(b, z0, z1):
    for s in (-1, 1):
        y0, y1 = sorted((s * (RRIB + 0.018), s * (RRIB + 0.027)))
        K.blk(b, (-0.03, y0, z0 + 0.02), (0.03, y1, z1 - 0.02), 'glow', 0.004)


def knuckle_glow(b):
    for s in (-1, 1):
        z0, z1 = sorted((s * 0.262, s * 0.288))
        ring(b, z0, z1, 0.30, 0.345, 24, 'glow', M=Matrix.Translation((0, 0, JOINT)) @ MX)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    S.setup(EXTRA)
    tex, nrm, glow = S.texture(PART, out, [('plateP', (PL['w'], PL['h']), [('TB-P', 0.055, 0.66), ('POWER CONDUIT', 0.018, 0.28)])], seed=23)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    b = mulib.Builder(); base(b); strips(b, 0.345, 0.535)
    bo = K.mesh(PART, b, mat, model)
    g = mulib.Builder(); strip_glow(g, 0.345, 0.535); knuckle_glow(g)
    fe = mulib.empty('flow', model, (0, 0, 0)); fo = K.mesh('flowGlow', g, mat, fe)
    bend = mulib.empty('bendTransform', model, (0, 0, JOINT))
    u = mulib.Builder(); upper(u); strips(u, 0.495, 0.855)
    uo = K.mesh('conduitUpper', u, mat, bend)
    ug = mulib.Builder(); strip_glow(ug, 0.495, 0.855)
    fe2 = mulib.empty('flow', bend, (0, 0, 0)); fo2 = K.mesh('flowUpperGlow', ug, mat, fe2)
    print('Glow empties:', fe.name, fe2.name)
    K.report(PART, [bo, fo, uo, fo2])
    cyl = lambda r, z0, z1, n=12: [Vector((r * math.cos(t), r * math.sin(t), z)) for t in [2 * math.pi * k / n for k in range(n)] for z in (z0, z1)]
    mulib.hull_collider(model, cyl(RCOL, 0.0, 0.62) + [Vector((x, y, JOINT + z)) for x in (-0.47, 0.47) for y in (-SPH, SPH) for z in (-SPH, SPH)])
    mulib.hull_collider(bend, cyl(RCOL, 0.42, 1.0))
    bend.rotation_euler = (0, 0, 0)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 1.0)
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('conduit-three-quarter.png', (3.2, -4.2, 2.6), t, True),
            ('conduit-side.png', (6.0, -0.3, 1.0), t, False),
            ('conduit-knuckle.png', (1.6, -1.6, 1.4), (0, 0, 1.0), True),
        ])
        # Bent poses (the material now also shows back faces magenta: a check for the bent knuckle).
        for ob in list(bpy.data.objects):
            if ob.name.startswith(('sun', 'cam')): bpy.data.objects.remove(ob)
        bsdf = mat.node_tree.nodes['Principled BSDF']
        def pose(deg):
            def f():
                bend.rotation_euler = (math.radians(deg), 0, 0)
                bsdf.inputs['Emission Strength'].default_value = 3.0
            return f
        mulib.render_previews(o['preview'], [
            ('conduit-bent45.png', (4.4, -2.4, 2.2), pose(45), (0, -0.3, 1.1)),
            ('conduit-bent90.png', (4.6, -1.2, 1.6), pose(90), (0, -0.5, 1.0)),
            ('conduit-bent90-under.png', (2.4, -2.6, -0.4), pose(90), (0, -0.4, 0.9)),
            ('conduit-bent90-back.png', (-2.4, 3.0, 2.6), pose(90), (0, -0.4, 1.0)),
        ])
        bend.rotation_euler = (0, 0, 0)


if __name__ == '__main__':
    main()
