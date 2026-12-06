"""Gauss Cannon (fixed gun): the twin-rail railgun of cannon.py on its saddle, plus the smooth "Hidden" fairing.

Run with tools/model.py GaussCannon. Writes model.mu, GaussCannon.png (+_NRM, _Emissive).

Axes (Blender): +Y forward (the bore), +Z out of the hull; the origin (the attach point, on the hull) sits under the
gun's centre of mass. Texture layout: see cannon.py.

Objects (ModulePartVariants toggles them by name):
- "Body" (mesh: breech, saddle, rails, clamps) with "railGlow" (mesh, the glowing core in the rail gap) as its child;
  "Body_COL" (empty) with its box colliders as children. The "Bare" variant.
- "Housing" (mesh: the fairing over it all, the rail ends showing at its mouth, the same saddle); "Housing_COL" (a
  convex hull collider). The "Hidden" variant.
- "muzzleTransform" (at the rail ends) and "fireTransform" (3 cm in front, centred in the gap), identity rotation,
  children of the model root, so both variants fire from the same place.
Glow: "railGlow", suggested colour (80, 160, 255).
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(HERE, '..'))
from mathutils import Vector

import mulib
import cannon as C


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    mat, glow = C.material(out, 'GaussCannon')
    model = mulib.root('model')
    body, rail_glow, tris = C.build_gun(model, mat, 'Body')
    h = C.housing(); htris = h.tris()
    housing = C.mesh('Housing', h, mat, model)
    mulib.empty('muzzleTransform', model, (0, C.RAIL_Y1 + 0.005, C.BORE_Z))
    mulib.empty('fireTransform', model, tuple(C.MUZZLE))
    # Colliders: the bare gun as two boxes (breech on its saddle, the rails with their clamps); the fairing as a hull.
    bcol = mulib.empty('Body_COL', model, (0, 0, 0))
    mulib.box_collider(bcol, (-C.BR_X - 0.02, C.BR_Y0 - 0.02, 0), (C.BR_X + 0.02, C.BR_Y1 + 0.1, C.CAP_Z1), 'Body_COL_breech')
    mulib.box_collider(bcol, (-C.CL_X, C.BR_Y1 + 0.1, C.CL_Z0), (C.CL_X, C.RAIL_Y1, C.CL_Z1), 'Body_COL_rails')
    hv = [v.co for v in housing.data.vertices]
    hcol = mulib.hull_collider(model, [p for p in hv if p.z > 0.0] + [Vector((x, y, 0)) for x in (-C.SAD_X, C.SAD_X) for y in (C.SAD_Y0, C.SUP_Y1)],
                        'Housing_COL')
    hcol.muproperties.separate = True       # (else io_object_mu folds a lone collider child into the root, name and all)
    xs = [v.co for v in body.data.vertices] + [v.co for v in housing.data.vertices]
    lo = Vector([min(p[i] for p in xs) for i in range(3)]); hi = Vector([max(p[i] for p in xs) for i in range(3)])
    print(f'Gauss cannon: bare {tris} triangles, housing {htris}; extents x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, '
          f'z {lo.z:.3f}..{hi.z:.3f}')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        C.preview_glow(mat, glow)
        def show(bare):
            def f():
                for ob in (body, rail_glow): ob.hide_render = not bare
                housing.hide_render = bare
            return f
        t = (0, 0.35, 0.25)
        mulib.render_previews(o['preview'], [
            ('cannon-three-quarter.png', (3.4, 4.3, 2.2), show(True), t),
            ('cannon-rear.png', (-3.2, -4.2, 2.4), show(True), t),
            ('cannon-side.png', (6.2, 0.35, 0.6), show(True), t),
            ('cannon-top.png', (0.6, 0.35, 6.2), show(True), t),
            ('cannon-muzzle.png', (1.0, 3.6, 0.9), show(True), (0, 1.6, 0.3)),
            ('cannon-housing.png', (3.4, 4.3, 2.2), show(False), t),
            ('cannon-housing-rear.png', (-3.2, -4.2, 2.4), show(False), t),
        ])


if __name__ == '__main__':
    main()
