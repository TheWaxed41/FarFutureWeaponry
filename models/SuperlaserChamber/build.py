"""TB-A Amplification Chamber: the superlaser's crystal amplification chamber, a 3.75 m stack part 3.0 m long with the
beam (along the stack axis) passing through a 2.4 m open bore and, in the middle, through a large green amplification
crystal held in the chamber's cavity.

Two heavy end caps (pale grey rims, a glowing green groove ring in each end face, a glow ring in the bore and another
round the bore's mouth on the cavity side) hold between them a charcoal cage: four armoured pillars (0, 90, 180,
270 deg, 30 deg wide, with a glowing green strip down each edge and bolts) and four big open windows between them
(60 deg wide, 1.6 m tall, pale grey sills and jambs), so the crystal can be seen from outside; the cavity inside them
is 3.2 m across, lined with dark panels. The crystal, a hexagonal prism with pointed hexagonal-pyramid ends (2.0 m
long, 1.0 m across its corners), is held on the axis by two hexagonal clamp collars (a glowing groove round each),
each braced to the four pillars by struts. The -Y pillar carries the stencilled "TB-A AMPLIFICATION CHAMBER" plate.

Run with tools/model.py SuperlaserChamber. Writes model.mu, SuperlaserChamber.png (+_NRM, _Emissive) and
SuperlaserCrystal.png (+_NRM, _Emissive). Uses models/SuperlaserShaft/slkit.py (the shared kit for the beam-path
superlaser parts).

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y), the beam runs along +Z. The part is centred on the origin,
its end faces at z = +-1.5 (the stack nodes), the bore 2.4 m across (r = 1.2) and open end to end (the crystal
stands in it, on the axis, from z = -1.0 to 1.0).
Transforms: "model" (root) > "SuperlaserChamber" (the static mesh: caps, cage, collars, struts), "chamber" (glow
group, an empty at the origin) > "chamberGlow" (the pillar strips, the collar grooves, the end-face and bore rings),
"crystal" (glow group and the crystal's switch: an empty at the origin) > "crystalGem" (the crystal mesh only, on its
own material "SuperlaserCrystal": KSP/Emissive/Bumped Specular, a pale near-white texture tinted green by _Color
(0.45, 1.0, 0.55) and _EmissiveColor (0.21, 0.6, 0.27), so code can recolour it by setting those two).
Colliders: eight convex sector hulls round the bore ("collider"...); none on the crystal.
Texture (1024 x 1024, slkit's atlas): v 0-0.5 swatches; v 0.5-0.75 the code plate. The crystal's (256 x 256) maps
onto every facet whole: faint streaks along the crystal, brighter facet edges.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserShaft'))
import numpy as np
import slkit as S
from slkit import K, mulib, D, P, radial, tangent
from mathutils import Vector

PART = 'SuperlaserChamber'
N = 72
HALF = 1.5
CAP = 1.1                       # the caps' inner faces (z)
RIN, ROUT = 1.6, 1.84           # the cage wall
WZ = 0.8                        # the windows' half height
TINT = (0.45, 1.0, 0.55)
CRYSTAL = [(-1.0, 0.0), (-0.62, 0.34), (-0.40, 0.5), (0.40, 0.5), (0.62, 0.34), (1.0, 0.0)]   # (z, corner radius)
HEX = math.cos(math.pi / 6)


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
            S.sector(bs, ROUT - 0.01, 1.875, -WZ - 0.06, WZ + 0.06, D(a0), D(a1), out='trim', top='trimdark',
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
            S.sector(bs, ROUT - 0.01, 1.875, z0, z1, D(w0), D(w1), out='trim', top='trimdark', bot='trimdark',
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
        for k in range(6):                                   # jaws at the crystal's corners
            a = D(60 * k)
            S.obox(bs.m, P(0.52, a, zc), radial(a), (0, 0, 1), 0.035, 0.05, 0.03, 'trimdark', 'hulldark')
        for c in (0, 90, 180, 270):                          # struts to the pillars
            a = D(c)
            K.beam(bs.m, P(0.6, a, zc), P(RIN + 0.02, a, zc), (0, 0, 1), 0.05, 0.065, 'hulldark', 0.015)
            K.beam(bs.m, P(1.3, a, zc), P(RIN + 0.02, a, zc), (0, 0, 1), 0.085, 0.09, 'trimdark', 0.02)


def crystal_texture(out):
    n = 256
    yy, xx = np.mgrid[0:n, 0:n]
    s = (xx + 0.5) / n; t = (yy + 0.5) / n
    d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
    edge = np.clip(1 - d / 0.07, 0, 1) ** 2
    streak = mulib.value_noise(n, n, 6, 77)[:, :] * 0.6 + mulib.value_noise(n, n, 24, 78) * 0.4
    streak = np.repeat(streak[n // 2:n // 2 + 1, :], n, axis=0) * 0.7 + mulib.value_noise(n, n, 10, 79) * 0.3
    alb = np.zeros((n, n, 3), np.float32)
    v = 0.72 + 0.18 * streak + 0.12 * edge
    alb[:] = v[..., None] * np.array((0.96, 1.0, 0.97))
    em = np.clip(0.45 + 0.35 * streak + 0.5 * edge, 0, 1)[..., None] * np.ones(3)
    gloss = np.full((n, n), 0.95, np.float32)
    hg = np.clip(d / 0.03, 0, 1) * 2
    tex = mulib.save_png('SuperlaserCrystal', np.clip(alb, 0, 1), out, alpha=gloss)
    nrm = mulib.save_png('SuperlaserCrystal_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('SuperlaserCrystal_Emissive', em.astype(np.float32), out)
    return tex, nrm, glow


def crystal_material(out):
    tex, nrm, glow = crystal_texture(out)
    mat = mulib.ksp_material('SuperlaserCrystal', tex, nrm, glow, spec=0.9, shininess=0.9)
    for it in mat.mumatprop.color.properties:
        if it.name == '_Color': it.value = (*TINT, 1)
        if it.name == '_EmissiveColor': it.value = (0.35 * 0.6, 1.0 * 0.6, 0.45 * 0.6, 1)
    # previews: the texture times the tint, glowing
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    tn = [n for n in nt.nodes if n.type == 'TEX_IMAGE' and n.image == tex][0]
    mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
    mix.inputs[2].default_value = (*TINT, 1)
    nt.links.new(tn.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Base Color'])
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
    m2 = nt.nodes.new('ShaderNodeMixRGB'); m2.blend_type = 'MULTIPLY'; m2.inputs[0].default_value = 1
    m2.inputs[2].default_value = (0.35, 1.0, 0.45, 1)
    nt.links.new(te.outputs['Color'], m2.inputs[1]); nt.links.new(m2.outputs[0], bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = 1.2
    bsdf.inputs['Roughness'].default_value = 0.08
    bsdf.inputs['Metallic'].default_value = 0.0
    return mat


def crystal():
    bs = S.Builders()
    K.REG['gem'] = (0.0, 0.0, 1.0, 1.0)
    S.zlathe(bs, [(z, r * HEX, 'gem') for z, r in CRYSTAL], 6, rot=0.0)
    return bs.m


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.6, 0.26), [('TB-A', 0.10, 0.66), ('AMPLIFICATION CHAMBER', 0.036, 0.25)],
                               seed=43)
    mat = S.material(PART, tex, nrm, glow)
    cmat = crystal_material(out)
    model = mulib.root('model')
    bs = S.Builders()
    top = cap_profile()
    S.zlathe(bs, top, N); S.zlathe(bs, S.mirror_profile(top), N)
    cage(bs); clamps(bs)
    hull = K.mesh(PART, bs.m, mat, model)
    gl = K.mesh('chamberGlow', bs.g, mat, mulib.empty('chamber', model, (0, 0, 0)))
    gem = K.mesh('crystalGem', crystal(), cmat, mulib.empty('crystal', model, (0, 0, 0)))
    K.report(PART, [hull, gl, gem])
    S.ring_colliders(model, S.R_BORE, S.R_OUT, -HALF, HALF)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('chamber-three-quarter.png', (9, -9, 4.5), (0, 0, 0), False),
            ('chamber-glow.png', (-8, -10, -3.5), (0, 0, 0), True),
            ('chamber-end.png', (0.02, -0.4, 16), (0, 0, 0), True),
            ('chamber-window.png', (4.2, -4.2, 0.8), (0, 0, 0), True),
            ('chamber-side.png', (0, -13, 0.4), (0, 0, 0), False),
        ])


main()
