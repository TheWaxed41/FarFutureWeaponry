"""Gauss Cannon (fixed gun): the twin-rail railgun of cannon.py on its saddle, plus the faceted "Hidden" fairing.

Run with tools/model.py GaussCannon. Writes model.mu, GaussCannon.png (+_NRM, _Emissive).

Axes (Blender): +Y forward (the bore), +Z out of the hull; the origin (the attach point, on the hull) sits under the
gun's centre of mass. Texture layout: see cannon.py.

Objects (ModulePartVariants toggles them by name):
- "Body" (mesh: breech with its capacitor bank and bus bars, rails, clamps, muzzle block, saddle, cables) with
  "railGlow" (mesh: the glowing core in the rail gap and the strips behind the rails' side windows) as its child;
  "Body_COL" (empty) with its box colliders as children. The "Bare" variant.
- "Housing" (mesh: a faceted fairing over it all, the muzzle block showing at its mouth, the same saddle);
  "Housing_COL" (a convex hull collider). The "Hidden" variant.
- "muzzleTransform" (at the rail ends) and "fireTransform" (3 cm in front, on the bore axis), identity rotation,
  children of the model root, so both variants fire from the same place.
Glow: "railGlow", suggested colour (80, 160, 255).
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(HERE, '..'))
from mathutils import Vector

import mulib
import cannon as C
from cannon import blk, bolt, cham, loft, poly, prism, nprism

# The fairing's sections: (y, half width, bottom, top, chamfer)
SECS = [(-1.36, 0.17, 0.13, 0.43, 0.05), (-1.30, 0.235, 0.075, 0.50, 0.075), (-0.55, 0.235, 0.075, 0.50, 0.075),
        (-0.15, 0.20, 0.17, 0.43, 0.06), (1.75, 0.19, 0.18, 0.42, 0.055)]


def housing():
    """The 'Hidden' fairing: a faceted shell lofted over the breech and rails (navy flanks on the breech section, framed
    BOBRIGH plates on both sides, a vented spine on top, navy bands where the bare gun's clamps are), the bare gun's
    muzzle block at its mouth (a dark plug in the bore between the conductors' ends), the rear socket, cables and saddle."""
    b = mulib.Builder()
    rings = [[Vector((x, y, z)) for x, z in cham(-a, a, z0, z1, c)] for y, a, z0, z1, c in SECS]
    names = ['gundark', 'gun', 'gun', 'gun']
    for i in range(len(rings) - 1):
        sp = [((1, 0, 0), 'navy'), ((-1, 0, 0), 'navy')] if i == 1 else [((0, 0, 1), 'gunlight')] if i == 3 else []
        loft(b, rings[i], rings[i + 1], names[i], False, None, sp)
    poly(b, rings[0], 'gundark', Vector((0, -1, 0)))
    # framed BOBRIGH plates on the breech section's flanks
    py0, py1, pz0, pz1 = -1.20, -0.64, 0.17, 0.40
    for s in (-1, 1):
        xo = s * 0.235
        def xs(a, c): return tuple(sorted((xo + s * a, xo + s * c)))
        for lo_y, hi_y, lo_z, hi_z in ((py0 - 0.03, py1 + 0.03, pz0 - 0.028, pz0), (py0 - 0.03, py1 + 0.03, pz1, pz1 + 0.028),
                                       (py0 - 0.03, py0, pz0, pz1), (py1, py1 + 0.03, pz0, pz1)):
            xa, xb = xs(-0.003, 0.025)
            blk(b, (xa, lo_y, lo_z), (xb, hi_y, hi_z), 'gunlight', 0.006)
        xa, xb = xs(-0.004, 0.012)
        blk(b, (xa, py0, pz0), (xb, py1, pz1), 'navy', 0.0, None, [((s, 0, 0), 'stencil')])
    # the spine on top: a raised plate, a louvred vent on it, bolts
    blk(b, (-0.14, -1.26, 0.495), (0.14, -0.59, 0.522), 'gunlight', 0.015, 'gundark')
    blk(b, (-0.095, -1.13, 0.518), (0.095, -0.72, 0.526), 'recess')
    for i in range(6):
        y = -1.105 + i * 0.072
        blk(b, (-0.095, y - 0.014, 0.52), (0.095, y + 0.014, 0.542), 'gun', 0.006)
    for x in (-0.115, 0.115):
        for y in (-1.22, -0.63):
            bolt(b, (x, y, 0.522), (0, 0, 1), 0.012, 0.01)
    # navy bands round the shroud (where the bare gun's clamps are), bolted
    for y in C.CLAMPS:
        blk(b, (-0.212, y - 0.05, 0.158), (0.212, y + 0.05, 0.442), 'navy', 0.07, 'navydark')
        for x in (-0.09, 0.09): bolt(b, (x, y, 0.442), (0, 0, 1))
        for s in (-1, 1): bolt(b, (s * 0.212, y, C.BORE_Z), (s, 0, 0))
    # dark vent plates on the shroud's flanks between the bands
    for s in (-1, 1):
        for y0, y1 in ((0.05, 0.36), (0.54, 0.81), (0.99, 1.26), (1.44, 1.64)):
            hw = [SECS[3][1] + (SECS[4][1] - SECS[3][1]) * (y - SECS[3][0]) / (SECS[4][0] - SECS[3][0]) for y in (y0, y1)]
            xa, xb = sorted((s * (min(hw) - 0.004), s * (max(hw) + 0.006)))
            blk(b, (xa, y0, C.BORE_Z - 0.035), (xb, y1, C.BORE_Z + 0.035), 'recess')
    # the mouth: the muzzle block, the conductors' ends, a dark plug in the bore
    C.muzzle(b)
    for s in (-1, 1):
        xa, xb = sorted((s * C.CD_X0, s * C.CD_X1))
        prism(b, [(xa, C.CD_Z0), (xb, C.CD_Z0), (xb, C.CD_Z1), (xa, C.CD_Z1)], 1.70, C.RAIL_Y1 - 0.02, 'copper')
    blk(b, (-0.062, 1.70, 0.228), (0.062, 1.86, 0.372), 'recess')
    # the rear: hazard strip, socket, cables down to the junction box; the saddle
    y0 = SECS[0][0]
    blk(b, (-0.12, y0 - 0.008, 0.36), (0.12, y0 + 0.004, 0.40), 'hazard', 0.0, 'hazard')
    blk(b, (-0.10, y0 - 0.055, 0.17), (0.10, y0 + 0.005, 0.32), 'gunlight', 0.02, 'gundark')
    for sx in (-1, 1):
        nprism(b, (sx * 0.05, y0 - 0.055, 0.235), (0, -1, 0), 0.04, -0.005, 0.03, 8, 'gundark')
    C.cables(b, y0 + 0.035)
    C.saddle(b)
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    mat, glow = C.material(out, 'GaussCannon')
    model = mulib.root('model')
    body, rail_glow, tris = C.build_gun(model, mat, 'Body')
    h = housing(); htris = h.tris()
    hob = C.mesh('Housing', h, mat, model)
    mulib.empty('muzzleTransform', model, (0, C.RAIL_Y1 + 0.005, C.BORE_Z))
    mulib.empty('fireTransform', model, tuple(C.MUZZLE))
    # Colliders: the bare gun as boxes (breech with its capacitor bank, the saddle's front, the rails with clamps and
    # muzzle); the fairing as a hull.
    bcol = mulib.empty('Body_COL', model, (0, 0, 0))
    mulib.box_collider(bcol, (-0.25, C.BR_Y0 - 0.10, 0), (0.25, C.COL_Y1, C.BUS_Z1 + 0.02), 'Body_COL_breech')
    mulib.box_collider(bcol, (-C.SAD_X, C.COL_Y1, 0), (C.SAD_X, C.SAD_Y1, 0.18), 'Body_COL_strut')
    mulib.box_collider(bcol, (-C.MZ_X1, C.COL_Y1, C.MZ_Z0), (C.MZ_X1, C.MZ_Y1, C.MZ_Z1), 'Body_COL_rails')
    hv = [v.co for v in hob.data.vertices]
    hcol = mulib.hull_collider(model, [p for p in hv if p.z > 0.0] + [Vector((x, y, 0)) for x in (-C.SAD_X, C.SAD_X)
                                                                       for y in (C.SAD_Y0, C.SAD_Y1)], 'Housing_COL')
    hcol.muproperties.separate = True       # (else io_object_mu folds a lone collider child into the root, name and all)
    xs = [v.co for v in body.data.vertices] + hv
    lo = Vector([min(p[i] for p in xs) for i in range(3)]); hi = Vector([max(p[i] for p in xs) for i in range(3)])
    rr, rc = C.spark_radius()
    print(f'Gauss cannon: bare {tris} triangles (glow {C.tris(rail_glow)}), housing {htris}; extents x {lo.x:.3f}..{hi.x:.3f}, '
          f'y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}; spark R rails {rr:.3f} clamps {rc:.3f}; '
          f'L fire->collar {C.MUZZLE.y - C.COL_Y1:.3f}', flush=True)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        C.preview_glow(mat, glow)
        def show(bare):
            def f():
                for ob in (body, rail_glow): ob.hide_render = not bare
                hob.hide_render = bare
            return f
        t = (0, 0.3, 0.3)
        mulib.render_previews(o['preview'], [
            ('cannon-three-quarter.png', (3.4, 4.3, 2.2), show(True), t),
            ('cannon-rear.png', (-3.2, -4.2, 2.4), show(True), t),
            ('cannon-side.png', (6.2, 0.3, 0.6), show(True), t),
            ('cannon-side-left.png', (-6.2, 0.3, 0.6), show(True), t),
            ('cannon-top.png', (0.6, 0.3, 6.2), show(True), t),
            ('cannon-muzzle.png', (1.0, 3.6, 0.9), show(True), (0, 1.6, 0.3)),
            ('cannon-breech-close.png', (1.6, -0.2, 1.5), show(True), (0, -0.7, 0.45)),
            ('cannon-housing.png', (3.4, 4.3, 2.2), show(False), t),
            ('cannon-housing-rear.png', (-3.2, -4.2, 2.4), show(False), t),
        ])


if __name__ == '__main__':
    main()
