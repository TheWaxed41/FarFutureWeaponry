"""TB-A Amplification Chamber: the superlaser's crystal amplification chamber, a 3.75 m stack part 3.0 m long with the
beam (along the stack axis) passing through a 2.4 m open bore and, in the middle, through the Amplification Crystal (a
separate part, SuperlaserCrystal, placed into the chamber on its central node) held in the chamber's cavity.

Two heavy end caps (pale grey rims, a glowing green groove ring in each end face, a glow ring in the bore and another
round the bore's mouth on the cavity side) hold between them a charcoal cage: four armoured pillars (0, 90, 180,
270 deg, 30 deg wide, with a glowing green strip down each edge and bolts) and four big open windows between them
(60 deg wide, 1.6 m tall, pale grey sills and jambs), so the crystal can be seen from outside; the cavity inside them
is 3.2 m across, lined with dark panels. Two hexagonal clamp collars on the axis (z = +-0.28, 0.12 m tall, a glowing
groove round each, each braced to the four pillars by struts) take the crystal: they close on its two metal ferrules
(sleeve corner radius 0.520) between the ferrules' lips, and six jaws in each collar bear on the ferrules' corners
(at 0, 60, 120... deg from +X, the jaws' inner faces at r = 0.5205). The -Y pillar carries the stencilled
"TB-A AMPLIFICATION CHAMBER" plate.

Run with tools/model.py SuperlaserChamber. Writes model.mu, SuperlaserChamber.png (+_NRM, _Emissive). Uses
models/SuperlaserShaft/slkit.py (the shared kit for the beam-path superlaser parts). The previews include the
finished assembly (assembly-*.png): the crystal part, from models/SuperlaserCrystal/build.py, centred in the chamber.

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y), the beam runs along +Z. The part is centred on the origin,
its end faces at z = +-1.5 (the stack nodes), the bore 2.4 m across (r = 1.2) and open end to end. The crystal part
sits with its centre at the chamber's centre (the origin), its long axis along Z, from z = -1.0 to 1.0.
Transforms: "model" (root) > "SuperlaserChamber" (the static mesh: caps, cage, collars, struts), "chamber" (glow
group, an empty at the origin) > "chamberGlow" (the pillar strips, the collar grooves, the end-face and bore rings).
Colliders: eight convex sector hulls round the bore ("collider"...).
Texture (1024 x 1024, slkit's atlas): v 0-0.5 swatches; v 0.5-0.75 the code plate.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserShaft'))
import slkit as S
from slkit import K, mulib, D, P, radial, tangent
from mathutils import Vector

PART = 'SuperlaserChamber'
N = 72
HALF = 1.5
CAP = 1.1                       # the caps' inner faces (z)
RIN, ROUT = 1.6, 1.84           # the cage wall
WZ = 0.8                        # the windows' half height
HEX = math.cos(math.pi / 6)
JAW = 0.5205                    # the clamp jaws' inner faces (radius): just clear of the crystal ferrules' corners


def cap_profile():
    """The top cap (closed): up its rim, across the end face, down the bore, out across the cavity face."""
    return [(CAP, 1.875, 'trim', 3), (1.28, 1.875, 'recess'), (1.28, 1.85, 'recess'), (1.32, 1.85, 'recess'),
            (1.32, 1.875, 'trim', 3),
            (HALF, 1.875, 'trim', 3), (HALF, 1.52, 'recess'), (HALF - 0.025, 1.52, 'glow'), (HALF - 0.025, 1.46, 'recess'),
            (HALF, 1.46, 'hull', 3), (HALF, 1.2, 'liner', 2),
            (1.33, 1.2, 'recess'), (1.33, 1.235, 'glow'), (1.27, 1.235, 'recess'), (1.27, 1.2, 'liner', 2),
            (CAP, 1.2, 'hull', 3), (CAP, 1.30, 'recess'), (CAP + 0.025, 1.30, 'glow'), (CAP + 0.025, 1.36, 'recess'),
            (CAP, 1.36, 'hulldark', 3), (CAP, 1.875, 'trim')]


def cage(bs):
    zs = CAP + 0.02
    for c in (0, 90, 180, 270):
        S.sector(bs, RIN, ROUT, -zs, zs, D(c - 15), D(c + 15), out='hull', inn='liner', side='hulldark', skip=('top', 'bot'))
        for s in (-1, 1):                                    # jambs, glow strips
            a0, a1 = sorted((c + s * 15, c + s * 13))
            S.sector(bs, ROUT, 1.875, -WZ - 0.06, WZ + 0.06, D(a0), D(a1), out='trim', top='trimdark',
                     bot='trimdark', side='trimdark', skip=('in',))
            a0, a1 = sorted((c + s * 12.2, c + s * 11.4))
            S.sector(bs, ROUT - 0.01, ROUT + 0.012, -WZ, WZ, D(a0), D(a1), out='glow', top='glow', bot='glow', side='glow',
                     skip=('in',))
            for z in (-0.95, -0.5, 0.5, 0.95):
                K.bolt(bs.m, P(ROUT - 0.002, D(c + s * 7), z), radial(D(c + s * 7)), 0.024, 0.018)
        w0 = c + 15; w1 = c + 75                             # the window to the next pillar
        S.sector(bs, RIN, ROUT, WZ, zs, D(w0), D(w1), out='panel', inn='liner', bot='hulldark', skip=('top', 's0', 's1'))
        S.sector(bs, RIN, ROUT, -zs, -WZ, D(w0), D(w1), out='panel', inn='liner', top='hulldark', skip=('bot', 's0', 's1'))
        for z0, z1 in ((WZ, WZ + 0.06), (-WZ - 0.06, -WZ)):  # sills
            S.sector(bs, ROUT, 1.875, z0, z1, D(w0), D(w1), out='trim', top='trimdark', bot='trimdark',
                     skip=('in', 's0', 's1'))
        for z in (0.97, -0.97):                              # bolts along the bands over and under the window
            for i in range(5):
                a = D(w0 + 10 + 10 * i)
                K.bolt(bs.m, P(ROUT - 0.002, a, z), radial(a), 0.024, 0.018)
    # the code plate on the -Y pillar
    a = D(270); w = radial(a)
    S.obox(bs.m, w * 1.825, w, (0, 0, 1), 0.3, 0.13, 0.025, 'trimdark', 'stencil', ch=0.02)


def clamps(bs):
    ai, ao = 0.53 * HEX, 0.72 * HEX                          # the collars' inner and outer apothems
    for zc in (-0.28, 0.28):
        z0, z1 = zc - 0.06, zc + 0.06
        S.zlathe(bs, [(z0, ao, 'trimdark'), (zc - 0.018, ao, 'recess'), (zc - 0.018, ao - 0.015, 'glow'),
                      (zc + 0.018, ao - 0.015, 'recess'), (zc + 0.018, ao, 'trimdark'), (z1, ao, 'trim'),
                      (z1, ai, 'hulldark'), (z0, ai, 'trim'), (z0, ao)], 6, rot=0.0)
        for k in range(6):                                   # jaws on the crystal's ferrule corners (r 0.520)
            a = D(60 * k)
            S.obox(bs.m, P(JAW + 0.03, a, zc), radial(a), (0, 0, 1), 0.035, 0.05, 0.03, 'trimdark', 'hulldark')
        for c in (0, 90, 180, 270):                          # struts to the pillars
            a = D(c)
            K.beam(bs.m, P(0.6, a, zc), P(RIN + 0.03, a, zc), (0, 0, 1), 0.05, 0.065, 'hulldark', 0.015)
            K.beam(bs.m, P(1.3, a, zc), P(RIN + 0.02, a, zc), (0, 0, 1), 0.085, 0.09, 'trimdark', 0.02)


def assembly_previews(folder, mat, glow):
    """The finished assembly: the SuperlaserCrystal part (built by models/SuperlaserCrystal/build.py, its textures
    into a scratch folder) placed with its centre at the chamber's centre. After the export, so not in model.mu."""
    import importlib.util, tempfile
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserCrystal', 'build.py')
    spec = importlib.util.spec_from_file_location('superlaser_crystal_build', path)
    C = importlib.util.module_from_spec(spec); spec.loader.exec_module(C)
    nt = mat.node_tree                                   # (undo the chamber's back-face set-up)
    nt.links.new(nt.nodes['Principled BSDF'].outputs[0], nt.nodes['Material Output'].inputs['Surface'])
    C.clear_lights()
    tmp = tempfile.mkdtemp(prefix='ffw-crystal-')
    _, _, cmat, mmat = C.build_crystal(mulib.empty('crystalPart', None, (0, 0, 0)), tmp)
    t = (0, 0, 0)
    views = [('assembly-three-quarter.png', (9, -9, 4.5), t, True),
             ('assembly-window.png', (4.2, -4.2, 0.8), t, True),
             ('assembly-collar-close.png', (0.95, -0.95, 0.75), (0.25, -0.1, 0.28), True),
             ('assembly-end.png', (0.02, -0.4, 16), t, True)]
    K.previews(folder, mat, glow, (1, 1, 1), views, backface=False)
    C.clear_lights()
    C.backface_check(folder, [(f, c, g) for f, c, g, _ in views[:3]] + [('assembly-under.png', (5.4, 9, -4.5), t)],
                     [mat, cmat, mmat])
    import shutil; shutil.rmtree(tmp, ignore_errors=True)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.6, 0.26), [('TB-A', 0.10, 0.66), ('AMPLIFICATION CHAMBER', 0.036, 0.25)],
                               seed=43)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders()
    top = cap_profile()
    S.zlathe(bs, top, N); S.zlathe(bs, S.mirror_profile(top), N)
    cage(bs); clamps(bs)
    hull = K.mesh(PART, bs.m, mat, model)
    gl = K.mesh('chamberGlow', bs.g, mat, mulib.empty('chamber', model, (0, 0, 0)))
    K.report(PART, [hull, gl])
    S.ring_colliders(model, S.R_BORE, S.R_OUT, -HALF, HALF)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0)
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('chamber-three-quarter.png', (9, -9, 4.5), t, False),
            ('chamber-glow.png', (-8, -10, -3.5), t, True),
            ('chamber-end.png', (0.02, -0.4, 16), t, True),
            ('chamber-window.png', (4.2, -4.2, 0.8), t, True),
            ('chamber-side.png', (0, -13, 0.4), t, False),
        ])
        assembly_previews(o['preview'], mat, glow)


main()
