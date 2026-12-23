"""The Cracked Amplification Crystal: the green crystal's size and ferrules (models/SuperlaserCrystal/build.py), but its gem
is broken into chunks that have drifted a little apart, with a molten core glowing in the gaps between them, and one tip gone.

Run with tools/model.py SuperlaserCrystalCracked. Axes and transforms as SuperlaserCrystal: "crystal" (the glow group)
holds "crystalGem" (the chunks) and "crystalCore" (the light inside, its own material, the same colours a lot brighter).
"""
import importlib.util, math, os, random

_p = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserCrystal', 'build.py')
_s = importlib.util.spec_from_file_location('crystal_build', _p)
C = importlib.util.module_from_spec(_s); _s.loader.exec_module(C)
import bmesh
import numpy as np
from mathutils import Matrix, Vector
K, S, mulib = C.K, C.S, C.mulib
PART = 'SuperlaserCrystalCracked'
# the planes it broke along: (a point, the way across it)
CRACKS = [((0, 0, 0.52), (0.35, 0.2, 1)), ((0, 0, 0.05), (-0.5, 0.15, 1)), ((0, 0, -0.44), (0.25, -0.45, 1)),
          ((0.05, 0, 0), (1, 0.35, 0.18)), ((0, -0.06, 0), (-0.25, 1, -0.3))]


def whole(scale=1.0):
    bm = bmesh.new()
    vs = []
    for z, r in C.CRYSTAL:
        if r < 1e-6: vs.append(bm.verts.new((0, 0, z * scale)))
        else: vs += [bm.verts.new((r * scale * math.cos(k * math.pi / 3), r * scale * math.sin(k * math.pi / 3), z * scale)) for k in range(6)]
    bmesh.ops.convex_hull(bm, input=vs)
    bmesh.ops.dissolve_limit(bm, angle_limit=0.01, verts=list(bm.verts), edges=list(bm.edges))
    return bm


def chunks():
    """The gem cut along every crack: each piece's faces, as lists of points."""
    pieces = [whole()]
    for co, no in CRACKS:
        out = []
        for bm in pieces:
            for side in (True, False):
                b = bm.copy()
                bmesh.ops.bisect_plane(b, geom=list(b.verts) + list(b.edges) + list(b.faces), plane_co=co, plane_no=no,
                                       clear_outer=side, clear_inner=not side)
                edges = [e for e in b.edges if e.is_boundary]
                if edges: bmesh.ops.holes_fill(b, edges=edges, sides=0)
                if len(b.faces) >= 4 and b.calc_volume(signed=False) > 2e-3: out.append(b)
                else: b.free()
            bm.free()
        pieces = out
    return pieces


def gem():
    b = mulib.Builder(); K.REG['gem'] = (0.0, 0.0, 1.0, 1.0)
    rnd = random.Random(7)
    ps = chunks()
    top = max(range(len(ps)), key=lambda i: max(v.co.z for v in ps[i].verts))       # (its tip is gone)
    n = 0
    for i, bm in enumerate(ps):
        c = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
        if i == top: bm.free(); continue
        away = Vector((c.x, c.y, c.z * 0.35)); away = away.normalized() if away.length > 1e-3 else Vector((0, 0, 1))
        grip = abs(c.z) < 0.4
        M = Matrix.Translation(away * (0.012 if grip else 0.03) + c) @ Matrix.Rotation(math.radians(rnd.uniform(-3, 3) * (0.4 if grip else 1)), 4,
                                                                                     Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))).normalized()) @ Matrix.Scale(0.972, 4) @ Matrix.Translation(-c)
        for f in bm.faces:
            pts = [M @ v.co for v in f.verts]
            K.poly(b, pts, 'gem', (sum(pts, Vector()) / len(pts)) - M @ c)
        n += 1
        bm.free()
    print(f'{PART}: {n} chunks')
    return b


def core():
    b = mulib.Builder(); K.REG['gem'] = (0.0, 0.0, 1.0, 1.0)
    bm = whole(0.86)
    for f in bm.faces:
        pts = [Vector((v.co.x, v.co.y, min(v.co.z, 0.52))) for v in f.verts]
        if K.newell(pts).length > 0.5: K.poly(b, pts, 'gem', sum(pts, Vector()) / len(pts))
    bm.free()
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    C.recolour(PART, (1.0, 0.52, 0.16), (1.0, 0.38, 0.06))
    model = mulib.root('model')
    cmat = C.crystal_material(out); mmat = C.mount_material(out)
    hull = K.mesh(PART, C.ferrules(), mmat, model)
    ce = mulib.empty('crystal', model, (0, 0, 0))
    g = K.mesh('crystalGem', gem(), cmat, ce)
    # the core: white-hot all over
    n = 32
    white = mulib.save_png(PART + 'Core', np.ones((n, n, 3), np.float32), out, alpha=np.full((n, n), 0.2, np.float32))
    glow = mulib.save_png(PART + 'Core_Emissive', np.ones((n, n, 3), np.float32), out)
    hot = mulib.ksp_material(PART + 'Core', white, None, glow, spec=0.1, shininess=0.1)
    for it in hot.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (1.0, 0.55, 0.12, 1)
        if it.name == '_Color': it.value = (1.0, 0.6, 0.2, 1)
    bsdf = hot.node_tree.nodes['Principled BSDF']; bsdf.inputs['Emission Color'].default_value = (1, 0.5, 0.1, 1); bsdf.inputs['Emission Strength'].default_value = 5
    c = K.mesh('crystalCore', core(), hot, ce)
    K.report(PART, [hull, g, c])
    mulib.hull_collider(model, C.collider_points())
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        mulib.render_previews(o['preview'], [('a.png', (3.0, -3.6, 1.6), None, (0, 0, 0)), ('b.png', (-3.4, 2.6, -1.2), None, (0, 0, 0))], size=520, samples=16)


if __name__ == '__main__':
    main()
