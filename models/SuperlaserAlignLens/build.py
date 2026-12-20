"""TB-R Resonance Alignment Lens: the superlaser's phase-alignment stage, a 3.75 m stack part 1.5 m long that every
tributary beam must pass through after its amplification crystal (else tributaries explode where they meet). The
beam runs along the stack axis through a 2.4 m bore and, in the middle, through the alignment lens.

Two pale grey end flanges (a glowing groove ring in each end face, a ring of bolts on their backs) hold a dark drum
between them, divided into eight bays by pale double tuning fins (at 22.5, 67.5, 112.5... deg). Seven bays carry a
resonance tuning coil: seven copper turns across the bay over a glowing band (seen between the turns), two dark
straps across them; the -Y bay (centred on 270 deg) (KSP -Z) carries a charcoal panel with the stencilled "TB-R ALIGNMENT LENS" plate.
Inside, the bore is lined with dark panels and a glow ring near each end; across its middle stands a dark diaphragm
(z -0.12..0.12, r 0.82..1.2) with a pale hub ring round the lens (r 0.68..0.82, z -0.16..0.16). The lens itself is a
faceted biconvex disc (r 0.70, 0.26 m thick at the centre, its rim seated in the hub) of glowing crystal, on the beam
axis. Twelve glowing crystal shards (hexagonal bipyramids) lie half sunk, radially, in each face of the diaphragm.

Run with tools/model.py SuperlaserAlignLens. Writes model.mu, SuperlaserAlignLens.png (+_NRM, _Emissive). Uses
models/SuperlaserShaft/slkit.py (the shared kit for the beam-path superlaser parts).

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y), the beam runs along +Z. The part is centred on the origin,
its end faces at z = +-0.75 (the stack nodes). Apart from the lens, nothing comes within BEAM_CLEAR (0.6 m) of the
axis (checked when built, along z -30..30, with the splitter's beam_checks).
Transforms: "model" (root) > "SuperlaserAlignLens" (the static mesh), "coil" (the glow group: an empty at the
origin) > "coilGlow" (the lens, the shards, the coil bands, the bore rings and the end-face grooves).
Colliders: eight convex sector hulls round the bore ("collider"...), so the bore (and the lens) stays open.
Texture (1024 x 1024, slkit's atlas): v 0-0.5 swatches; v 0.5-0.75 the code plate.
"""
import importlib.util, math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserShaft'))
import slkit as S
from slkit import K, mulib, D, P, radial, tangent
from mathutils import Vector

PART = 'SuperlaserAlignLens'
N = 72
HALF = 0.75
FL = 0.58                       # the flanges' backs (z)
DRUM = 1.55                     # the drum floor between the flanges
DIA, HUB, HUB_IN = 0.12, 0.16, 0.68     # the diaphragm's and hub's half thickness, the hub's bore
LENS_R = 0.70


def profile():
    """Up the outside, across the top end face, down the bore (round the diaphragm and hub), out across the bottom."""
    pr = [(-HALF, 1.875, 'trim', 3), (-FL, 1.875, 'trimdark', 3), (-FL, DRUM, 'hulldark', 3),
          (FL, DRUM, 'trimdark', 3), (FL, 1.875, 'trim', 3),
          (HALF, 1.875, 'trim', 3), (HALF, 1.52, 'recess'), (HALF - 0.025, 1.52, 'glow'), (HALF - 0.025, 1.46, 'recess'),
          (HALF, 1.46, 'hull', 3), (HALF, 1.2, 'liner', 2),
          (0.50, 1.2, 'recess'), (0.50, 1.235, 'glow'), (0.44, 1.235, 'recess'), (0.44, 1.2, 'liner', 2),
          (DIA, 1.2, 'hulldark', 3), (DIA, 0.82, 'trim', 2), (HUB, 0.82, 'trimdark', 2), (HUB, HUB_IN, 'hulldark', 2),
          (-HUB, HUB_IN, 'trimdark', 2), (-HUB, 0.82, 'trim', 2), (-DIA, 0.82, 'hulldark', 3), (-DIA, 1.2, 'liner', 2),
          (-0.44, 1.2, 'recess'), (-0.44, 1.235, 'glow'), (-0.50, 1.235, 'recess'), (-0.50, 1.2, 'liner', 2),
          (-HALF, 1.2, 'hull', 3), (-HALF, 1.46, 'recess'), (-HALF + 0.025, 1.46, 'glow'), (-HALF + 0.025, 1.52, 'recess'),
          (-HALF, 1.52, 'trim', 3), (-HALF, 1.875, 'trim')]
    return pr


def lens(b):
    """The faceted biconvex lens (glow), its rim (r 0.70) seated in the hub's bore (r 0.68)."""
    S.zlathe({'glow': b}, [(-0.13, 0.0, 'glow'), (-0.115, 0.26, 'glow'), (-0.08, 0.50, 'glow'), (-0.04, LENS_R, 'glow'),
                           (0.04, LENS_R, 'glow'), (0.08, 0.50, 'glow'), (0.115, 0.26, 'glow'), (0.13, 0.0)], 16)


def shard(b, a, z, sgn):
    """A glowing hexagonal bipyramid lying radially on a diaphragm face (z), half sunk into it."""
    u = tangent(a); up = Vector((0, 0, sgn)); h = z + sgn * 0.02
    cen = P(1.015, a, h)
    hexr = [cen + u * (0.045 * math.cos(D(60 * k + 30))) + up * (0.045 * math.sin(D(60 * k + 30))) for k in range(6)]
    for tip in (P(0.88, a, h), P(1.15, a, h)):
        for k in range(6):
            q = [tip, hexr[k], hexr[(k + 1) % 6]]
            K.F(b, q, 'glow', sum(q, Vector()) / 3 - cen)


def tuning(bs):
    """Double fins on the bay boundaries (22.5 + 45k deg); a tuning coil in each bay but the -Y one (the plate)."""
    for k in range(8):
        c = 22.5 + 45 * k
        for s in (-1, 1):
            for off in (1.2, 3.4):
                a0, a1 = sorted((c + s * off, c + s * (off + 1.4)))
                S.sector(bs, DRUM - 0.01, 1.86, -FL - 0.01, FL + 0.01, D(a0), D(a1), out='trim', side='trimdark',
                         skip=('in', 'top', 'bot'))
    for k in range(8):
        mid = 45 * k; b0 = mid - 17.1; b1 = mid + 17.1
        if mid == 270:
            plate_bay(bs, b0, b1)
            continue
        S.sector(bs, DRUM - 0.01, 1.60, -0.44, 0.44, D(b0 + 0.6), D(b1 - 0.6), out='glow', skip=('in', 's0', 's1'),
                 top='hulldark', bot='hulldark', step=D(6.25))
        for i in range(7):                                  # seven copper turns over the glowing band
            z0 = -0.4025 + i * 0.12
            S.sector(bs, DRUM - 0.01, 1.73, z0, z0 + 0.065, D(b0 + 1.5), D(b1 - 1.5), out='copper', top='copperdark',
                     bot='copperdark', side='copperdark', skip=('in',), step=D(6.25))
        for am in (mid - 7, mid + 7):                       # two straps across them
            S.sector(bs, 1.72, 1.76, -0.47, 0.47, D(am - 1.6), D(am + 1.6), out='hulldark', top='hulldark',
                     bot='hulldark', side='hulldark', skip=('in',))


def plate_bay(bs, b0, b1):
    """The -Y bay: a charcoal panel with the stencilled code plate and four bolts."""
    S.sector(bs, DRUM - 0.01, 1.80, -0.47, 0.47, D(b0 + 0.6), D(b1 - 0.6), out='hull', top='hulldark', bot='hulldark',
             side='hulldark', skip=('in',))
    a = D(270); w = radial(a)
    S.obox(bs.m, w * 1.80, w, (0, 0, 1), 0.40, 0.15, 0.025, 'trimdark', 'stencil', ch=0.015)
    for x in (-0.37, 0.37):
        for zz in (-0.3, 0.3):
            K.bolt(bs.m, w * 1.797 + tangent(a) * x + Vector((0, 0, zz)), w, 0.022, 0.016)


def body(bs):
    S.zlathe(bs, profile(), N)
    tuning(bs)
    for z, nz in ((-FL, 1), (FL, -1)):                      # bolts on the flanges' backs
        S.bolt_ring(bs.m, 1.8375, z, (0, 0, nz), 24, 0.022, 0.018)
    for k in range(12):                                     # crystal shards on both faces of the diaphragm
        a = D(15 + 30 * k)
        shard(bs.g, a, DIA, 1); shard(bs.g, a, -DIA, -1)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.8, 0.3), [('TB-R', 0.11, 0.66), ('ALIGNMENT LENS', 0.05, 0.25)], seed=48)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders(); body(bs)
    ln = mulib.Builder(); lens(ln)
    spec = importlib.util.spec_from_file_location(
        'superlaser_splitter_build', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserSplitter',
                                                  'build.py'))
    SP = importlib.util.module_from_spec(spec); spec.loader.exec_module(SP)
    SP.beam_checks([bs.m.bm, bs.g.bm], [('axis (lens excluded)', Vector((0, 0, -30)), Vector((0, 0, 1)), 60.0)], PART)
    for f in ln.bm.faces:                                   # the lens joins the glow group
        nf = bs.g.bm.faces.new([bs.g.v(v.co) for v in f.verts]); nf.smooth = False
        for l0, l1 in zip(f.loops, nf.loops): l1[bs.g.uv].uv = l0[ln.uv].uv
        nf.normal_update()
    hull = K.mesh(PART, bs.m, mat, model)
    gl = K.mesh('coilGlow', bs.g, mat, mulib.empty('coil', model, (0, 0, 0)))
    K.report(PART, [hull, gl])
    S.ring_colliders(model, S.R_BORE, S.R_OUT, -HALF, HALF)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0)
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('lens-three-quarter.png', (8, -10, 5), t, False),
            ('lens-glow.png', (-7, -10, -4), t, True),
            ('lens-end.png', (0.02, -0.4, 12), t, True),
            ('lens-bore.png', (0.6, -1.6, 4.0), (0, 0, 0), True),
            ('lens-plate.png', (0.8, -6.0, 0.6), (0, -1.8, 0), False),
            ('lens-side.png', (0, -12, 0.4), t, False),
        ])


main()
