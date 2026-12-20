"""TB-M Containment Coil: a radial magnet that clamps onto the outside of a 3.75 m tributary beam shaft (four of them
round it) and holds the beam in the shaft's middle.

A curved saddle magnet: a curved base plate whose underside follows the shaft (a 1.875 m radius cylinder about the
Blender Y axis), bolted down along both edges; on it three copper winding packs (the turns run round the shaft)
between steel clamp bands, all between two tall armoured end caps with pale grey crowns, bolts and a stencilled
TB-M plate on each end. On top, between the caps, a field-emitter housing with a glowing green emitter face, split
by five dark ribs.

Run with tools/model.py SuperlaserContainmentCoil. Writes model.mu, SuperlaserContainmentCoil.png (+_NRM, _Emissive).

Axes (Blender): +Y along the hull (the shaft's axis), +Z out of it; the part attaches by the bottom of its base
plate, at the origin (the middle of its underside, the top of the shaft); the shaft's axis is the line
x = 0, z = -1.875. Size: 1.24 m along the shaft, 0.94 m across, 0.5 m tall.
Transforms: "coil" (empty at the origin, a glow group) with "coilGlow" under it: the emitter face. Collider: the
convex hull of the body ("collider").
Texture (1024 x 1024): v 0-0.5 swatches (see models/SuperlaserTargetingArray/slkit_arrays.py), v 0.5-0.75 the TB-M
plate.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserTargetingArray'))
import bpy
from mathutils import Vector

import slkit_arrays as S
from slkit_arrays import K, mulib, sector, oblk

PART = 'SuperlaserContainmentCoil'
CODE, NAME = 'TB-M', 'CONTAINMENT COIL'
R = 1.875                              # the shaft's radius
CZ = -R                                # the shaft's axis (z), x = 0
L = 0.62                               # half length along the shaft
BASE_T = 0.07                          # the base plate's thickness
CAP_Y = 0.46                           # the end caps' inner faces
TOP = 0.50                             # the end caps' top (the part's height)
PLATE = (0.62, 0.22)                   # the end plates (w, h)
PLATE_Z = (0.13, 0.35)


def ang(x, r):
    return math.degrees(math.asin(x / r))


def body(b):
    r0 = R
    # The base plate (its underside on the shaft) and its edge bolts.
    a = ang(0.47, R + BASE_T)
    sector(b, 0, CZ, r0, R + BASE_T, -a, a, -L, L, 12, 'hull', inner='hulldark', sides='trim', ends='hulldark', outer='panel')
    for s in (-1, 1):
        aa = math.radians(s * (a - 1.3))
        n = Vector((math.sin(aa), 0, math.cos(aa)))
        for y in (-0.53, -0.3, 0.3, 0.53):
            K.bolt(b, Vector((0, y, CZ)) + n * (R + BASE_T), n, 0.022, 0.016)
    # The end caps: a body and a pale crown; the plates on their outer faces.
    for s in (-1, 1):
        y0, y1 = sorted((s * CAP_Y, s * L))
        ac = ang(0.44, R + 0.44)
        sector(b, 0, CZ, R + BASE_T - 0.005, R + 0.44, -ac, ac, y0, y1, 10, 'hull', outer='panel', sides='hulldark',
               ends='hulldark', skip_inner=True)
        yc0, yc1 = sorted((s * (CAP_Y + 0.02), s * (L - 0.02)))
        acc = ang(0.36, R + TOP)
        sector(b, 0, CZ, R + 0.43, R + TOP, -acc, acc, yc0, yc1, 8, 'trim', ends='hulldark', skip_inner=True)
        for x in (-0.22, 0.22):
            aa = math.asin(x / (R + TOP)); n = Vector((math.sin(aa), 0, math.cos(aa)))
            K.bolt(b, Vector((0, s * (CAP_Y + 0.08), CZ)) + n * (R + TOP), n, 0.022, 0.014)
        # The code plate (a flat plate on the cap's flat outer end).
        ya, yb = sorted((s * (L - 0.005), s * (L + 0.012)))
        oblk(b, None, (-PLATE[0] / 2, ya, PLATE_Z[0]), (PLATE[0] / 2, yb, PLATE_Z[1]), 'hulldark',
             special=[((0, s, 0), 'plate')])
        for x in (-PLATE[0] / 2 + 0.025, PLATE[0] / 2 - 0.025):
            for z in (PLATE_Z[0] + 0.025, PLATE_Z[1] - 0.025):
                K.bolt(b, (x, s * (L + 0.012), z), (0, s, 0), 0.01, 0.008)
        # Lifting lugs on the caps' sides.
        for sx in (-1, 1):
            aa = math.radians(sx * ac); n = Vector((math.sin(aa), 0, math.cos(aa)))
            t = Vector((math.cos(aa), 0, -math.sin(aa))) * sx
            p = Vector((0, s * (CAP_Y + L) / 2, CZ)) + n * (R + 0.26)
            K.nprism(b, p, t, 0.05, -0.01, 0.045, 8, 'steel', 'hulldark')
    # The winding packs (turns round the shaft) between steel clamp bands, on a dark core.
    aw = ang(0.40, R + 0.34)
    sector(b, 0, CZ, R + BASE_T - 0.005, R + 0.30, -aw + 1, aw - 1, -CAP_Y - 0.01, CAP_Y + 0.01, 8, 'hulldark', skip_inner=True)
    packs = [(-0.44, -0.17), (-0.13, 0.13), (0.17, 0.44)]
    for y0, y1 in packs:
        sector(b, 0, CZ, R + BASE_T - 0.005, R + 0.34, -aw, aw, y0, y1, 10, 'coil', ends='copperdark', skip_inner=True)
    acl = ang(0.43, R + 0.36)
    for y0, y1 in ((-0.17, -0.13), (0.13, 0.17)):
        sector(b, 0, CZ, R + BASE_T - 0.005, R + 0.36, -acl, acl, y0, y1, 10, 'steel', ends='hulldark', skip_inner=True)
        for x in (-0.3, 0.0, 0.3):
            aa = math.asin(x / (R + 0.36)); n = Vector((math.sin(aa), 0, math.cos(aa)))
            K.bolt(b, Vector((0, (y0 + y1) / 2, CZ)) + n * (R + 0.36), n, 0.014, 0.01)
    # The field-emitter housing on top and the ribs across its face.
    ah = ang(0.21, R + 0.42)
    sector(b, 0, CZ, R + 0.33, R + 0.42, -ah, ah, -CAP_Y - 0.01, CAP_Y + 0.01, 6, 'hull', sides='hulldark', ends='hulldark',
           skip_inner=True)
    ar = ang(0.165, R + 0.445)
    for y in (-0.3, -0.15, 0.0, 0.15, 0.3):
        sector(b, 0, CZ, R + 0.41, R + 0.445, -ar, ar, y - 0.018, y + 0.018, 4, 'hulldark', skip_inner=True)


def glow(g):
    ae = ang(0.15, R + 0.435)
    sector(g, 0, CZ, R + 0.415, R + 0.435, -ae, ae, -0.42, 0.42, 6, 'glow', skip_inner=True)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    S.setup()
    tex, nrm, glow_img = S.texture(PART, out, S.plate_spec(CODE, NAME, PLATE), seed=7)
    mat = K.material(PART, tex, nrm, glow_img, S.GREEN)
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    g = mulib.Builder(); glow(g)
    pts = [v.co.copy() for v in b.bm.verts]
    bo = K.mesh(PART, b, mat, model)
    ge = mulib.empty('coil', model, (0, 0, 0))
    go = K.mesh('coilGlow', g, mat, ge)
    K.report(PART, [bo, go])
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0.2)
        views = [('coil-three-quarter.png', (2.6, 2.4, 2.0), t, True),
                 ('coil-side.png', (3.4, 0.1, 0.4), t, True),
                 ('coil-end.png', (0.6, 3.6, 0.6), t, True),
                 ('coil-off.png', (-2.6, -2.4, 2.0), t, False)]
        K.previews(o['preview'], mat, glow_img, S.GREEN, views)
        # On a stand-in shaft section, four round it.
        import bmesh
        sh = bpy.data.materials.new('shaft'); sh.use_nodes = True
        sh.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.25, 0.26, 0.28, 1)
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=R - 0.002, radius2=R - 0.002, depth=3.0)
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=__import__('mathutils').Matrix.Rotation(math.pi / 2, 3, 'X'))
        bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, CZ))
        me = bpy.data.meshes.new('shaft'); bm.to_mesh(me); me.materials.append(sh)
        so = bpy.data.objects.new('shaft', me); bpy.context.scene.collection.objects.link(so)
        for k in range(1, 4):
            for src in (bo, go):
                c = src.copy(); bpy.context.scene.collection.objects.link(c)
                c.parent = None
                c.matrix_world = __import__('mathutils').Matrix.Translation((0, 0, CZ)) @ \
                    __import__('mathutils').Matrix.Rotation(math.pi / 2 * k, 4, 'Y') @ __import__('mathutils').Matrix.Translation((0, 0, -CZ))
        bsdf = mat.node_tree.nodes['Principled BSDF']
        def on(): bsdf.inputs['Emission Strength'].default_value = 3.0
        mulib.render_previews(o['preview'], [('coil-on-shaft.png', (6.5, 7.0, 3.5), on, (0, 0, CZ))])


main()
