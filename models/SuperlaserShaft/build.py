"""TB-S Beam Shaft: the superlaser's tributary beam shaft, a 3.75 m stack tube 4.0 m long that carries the beam (along
the stack axis) through a 2.4 m open bore. Heavy charcoal armour: pale grey end flanges (a glowing green groove ring
in each end face, a ring of bolts on their backs), a hull of plated bands with recessed seams and two pale trim belts,
and the open bore lined with dark segmented panels and five faint green glow rings set in grooves. Round the outside,
mounting hardware for the radial magnetic containment coils: at 0, 90, 180 and 270 deg a pair of rails along the
tube carrying a flat mounting pad (1.2 m along the axis, 0.9 m wide, its face at r = 1.875) at mid-length. A
stencilled "TB-S BEAM SHAFT" plate at 315 deg (between the +X and -Y pads), below mid-length.

Run with tools/model.py SuperlaserShaft. Writes model.mu, SuperlaserShaft.png (+_NRM, _Emissive). slkit.py in this
folder is the shared kit for the four beam-path superlaser parts.

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y), the beam runs along +Z. The part is centred on the origin,
its end faces at z = +-2.0 (the stack nodes), the bore 2.4 m across (r = 1.2), open end to end. The pads' faces are
flat, square to Blender +X, +Y, -X and -Y, at r = 1.875 (KSP: (+-1.875, 0, 0) and (0, 0, +-1.875)).
Transforms: "model" (root) > "SuperlaserShaft" (the hull mesh), "bore" (the glow group: an empty at the origin) >
"boreGlow" (the bore's glow rings and the end-face grooves). Colliders: eight convex sector hulls round the bore
("collider"...), so the bore stays open.
Texture (1024 x 1024, slkit's atlas): v 0-0.5 swatches; v 0.5-0.75 the code plate.
"""
import math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import slkit as S
from slkit import K, mulib, D, P, radial, tangent
from mathutils import Vector

PART = 'SuperlaserShaft'
N = 72
HALF = 2.0
RINGS = (1.5, 0.75, 0.0, -0.75, -1.5)          # the bore's glow rings (centres)


def profile():
    pr = [(-HALF, 1.875, 'trim', 3), (-1.82, 1.875, 'trimdark', 3), (-1.82, 1.80, 'hull', 3)]
    # up the outside: plated bands, a seam, a trim belt, the mid seam (and mirrored)
    up = [(1.58, 'seam'), (1.32, 'belt'), (0.0, 'mid')]
    def seam(z0, z1):
        return [(z0, 1.80, 'recess'), (z0, 1.775, 'recess'), (z1, 1.775, 'recess'), (z1, 1.80, 'hull', 3)]
    def belt(z0, z1):
        return [(z0, 1.80, 'trimdark', 3), (z0, 1.845, 'trim', 3), (z1, 1.845, 'trimdark', 3), (z1, 1.80, 'hull', 3)]
    pr += seam(-1.58, -1.54) + belt(-1.32, -1.12) + seam(-0.02, 0.02) + belt(1.12, 1.32) + seam(1.54, 1.58)
    pr += [(1.82, 1.80, 'trimdark', 3), (1.82, 1.875, 'trim', 3)]
    # the top end face with its glow groove, then down the bore
    pr += [(HALF, 1.875, 'trim', 3), (HALF, 1.52, 'recess'), (HALF - 0.025, 1.52, 'glow'), (HALF - 0.025, 1.46, 'recess'),
           (HALF, 1.46, 'hull', 3), (HALF, 1.2, 'liner', 2)]
    for zc in RINGS:
        pr += [(zc + 0.03, 1.2, 'recess'), (zc + 0.03, 1.23, 'glow'), (zc - 0.03, 1.23, 'recess'), (zc - 0.03, 1.2, 'liner', 2)]
    pr += [(-HALF, 1.2, 'hull', 3), (-HALF, 1.46, 'recess'), (-HALF + 0.025, 1.46, 'glow'), (-HALF + 0.025, 1.52, 'recess'),
           (-HALF, 1.52, 'trim', 3), (-HALF, 1.875, 'trim')]
    return pr


def mounts(b):
    """Rails and a mounting pad at 0, 90, 180, 270 deg."""
    for k in range(4):
        a = D(90 * k); w = radial(a); t = tangent(a)
        for lat in (-0.36, 0.36):
            c = w * 1.78 + t * lat
            S.obox(b, c, w, (0, 0, 1), 0.04, 1.12, 0.05, 'trimdark', 'hulldark', ch=0.012)
            for z in (-1.04, -0.7, 0.7, 1.04):
                K.bolt(b, c + w * 0.05 + Vector((0, 0, z)), w, 0.022, 0.016)
        S.obox(b, w * 1.82, w, (0, 0, 1), 0.45, 0.6, 0.055, 'hulldark', 'trimdark', ch=0.03)


def plate(b):
    a = D(315); w = radial(a); t = tangent(a)
    c = w * 1.7775 + Vector((0, 0, -0.55))
    S.obox(b, c, w, (0, 0, 1), 0.4, 0.13, 0.0375, 'trimdark', 'stencil', ch=0.02)
    for x in (-0.37, 0.37):
        for y in (-0.1, 0.1):
            K.bolt(b, c + w * 0.0375 + t * x + Vector((0, 0, y)), w, 0.012, 0.01)


def body(bs):
    S.zlathe(bs, profile(), N)
    mounts(bs.m)
    plate(bs.m)
    for z, nz in ((-1.82, 1), (1.82, -1)):     # bolts on the flanges' backs
        S.bolt_ring(bs.m, 1.8375, z, (0, 0, nz), 36, 0.022, 0.018, off=D(5))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.8, 0.26), [('TB-S', 0.10, 0.66), ('BEAM SHAFT', 0.05, 0.25)], seed=41)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders(); body(bs)
    hull = K.mesh(PART, bs.m, mat, model)
    grp = mulib.empty('bore', model, (0, 0, 0))
    gl = K.mesh('boreGlow', bs.g, mat, grp)
    K.report(PART, [hull, gl])
    S.ring_colliders(model, S.R_BORE, S.R_OUT, -HALF, HALF)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('shaft-three-quarter.png', (10, -13, 6.5), (0, 0, 0), False),
            ('shaft-glow.png', (-9, -12, -6), (0, 0, 0), True),
            ('shaft-end.png', (0.02, -0.4, 18), (0, 0, 0), True),
            ('shaft-side.png', (0, -16, 0.5), (0, 0, 0), False),
            ('shaft-bore.png', (0.5, -1.4, 6.5), (0, 0, -0.5), True),
        ])


main()
