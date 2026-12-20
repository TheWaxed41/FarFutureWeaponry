"""TB-E Thermal Vent: dumps the ionization chamber's superheated plasma into space, in the superlaser style (dark
gunmetal plating, pale trim, orange heat bands, glowing throat).

A heavy exhaust nozzle 2.5 m across and 2.0 m tall that stands on a size-2 node. From the bottom: a bolted mating
flange (2.5 m), a cylindrical lower housing carrying the stencilled TB-E plate (+X) and a striped hazard panel (-X), a
pale collar, then a tapering heat-exchanger cone ringed by twelve radial cooling fins with a louvred glowing vent slot
between each pair, a pale collar, an orange-striped heat band and a flared nozzle lip. Inside the lip a dark bell
narrows to a glowing throat: the bell's lower walls glow, the throat floor brighter, and in the middle a domed
injector glows brightest (where the plasma comes out). Nothing stands above the lip (z = 2.0).

Run with tools/model.py SuperlaserVent. Writes model.mu, SuperlaserVent.png (+_NRM, _Emissive).

Axes (Blender): the vent's axis is Blender Z (KSP/Unity part +Y). The mating face (the bottom of the flange) is at
z = 0, 2.5 m across; the mouth (the top of the lip, 2.1 m across, the bell 1.76 m) at z = 2.0.
Transforms:
- "SuperlaserVent" (the body, static).
- "throat": a glow empty at the origin: the bell's glowing walls, throat floor and injector dome ("throatGlow").
- "vents": a glow empty at the origin: the twelve vent slots between the fins ("ventGlow").
- "jetTransform": an empty at (0, 0, 2.0) (the middle of the mouth), turned +90 deg about X like the tributary array's
  fireTransform: its Unity forward (+Z) points along the part's +Y (out of the mouth), its Unity up along part -Z.
- Collider: "collider" (one convex hull round the flange, housing and lip).
Texture (1024 x 1024): v 0-0.5 the swatches (NAMES below); v 0.5-0.75, u 0-0.5 the TB-E plate.
Emissive: white/grey throat (injector 1.0, floor and lower walls 0.75, upper bell ring 0.35) and vent slots 0.8,
neutral: tinted at runtime.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserShaft'))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserGenerator'))
import slkit as L
import slkit_power as S
from slkit_power import K, mulib
import bpy
from mathutils import Vector

PART = 'SuperlaserVent'
N = 48
D = math.radians
PL = dict(w=0.52, h=0.30, z=0.37)
EXTRA = {'plateE': (0.004, 0.504, 0.496, 0.746)}
R_FL, R_HS = 1.25, 1.18                               # flange, lower housing
CONE = ((0.70, 1.00), (1.55, 0.80))                    # the heat-exchanger cone: (z, apothem) at its ends
N_FIN = 12

NAMES = ['hull', 'panel', 'hulldark', 'trim', 'trimdark', 'steel', 'recess', 'liner',
         'bolt', 'stripe', 'heat', 'lens', 'glow', 'glowdim', 'vent']
SPEC = {'hull': ((0.18, 0.19, 0.21), 1.55, 0.45), 'panel': ((0.23, 0.24, 0.265), 1.45, 0.45),
        'hulldark': ((0.12, 0.125, 0.14), 1.6, 0.4), 'trim': ((0.55, 0.57, 0.60), 1.15, 0.55),
        'trimdark': ((0.34, 0.35, 0.38), 1.35, 0.5), 'steel': ((0.40, 0.41, 0.44), 1.2, 0.65),
        'recess': ((0.035, 0.037, 0.042), 1.0, 0.15), 'liner': ((0.075, 0.07, 0.068), 1.8, 0.3),
        'bolt': ((0.42, 0.43, 0.46), 1.2, 0.6), 'stripe': ((0.86, 0.36, 0.09), 0.95, 0.5),
        'heat': ((0.78, 0.20, 0.07), 1.15, 0.5), 'lens': ((0.86, 0.87, 0.88), 0.95, 0.95),
        'glow': ((0.72, 0.74, 0.76), 1.0, 0.8), 'glowdim': ((0.42, 0.42, 0.43), 1.0, 0.7),
        'vent': ((0.66, 0.68, 0.70), 1.0, 0.7)}
GLOWS = {'lens': (1.0, 1.0, 1.0), 'glow': (0.75, 0.75, 0.75), 'glowdim': (0.35, 0.35, 0.35), 'vent': (0.8, 0.8, 0.8)}
THROAT = ('lens', 'glow', 'glowdim')


class Builders:
    """The body (m), the throat glow (t) and the vent-slot glow (v), picked by swatch."""
    def __init__(self):
        self.m, self.t, self.v = mulib.Builder(), mulib.Builder(), mulib.Builder()

    def __getitem__(self, name):
        return self.t if name in THROAT else self.v if name == 'vent' else self.m


def texture(out, seed=31):
    K.setup(NAMES, EXTRA)
    pl = [dict(reg=K.REG['plateE'], size=(PL['w'], PL['h']), bg=S.PLATE_BG, border=S.PLATE_BORDER,
               border_w=min(PL['w'], PL['h']) * 0.05,
               lines=[(t, lh, mid, S.PLATE_INK) for t, lh, mid in [('TB-E', 0.11, 0.64), ('THERMAL VENT', 0.04, 0.26)]],
               bar=(0.14, PL['h'] * 0.03, (0.78, 0.20, 0.07)))]
    return K.texture(PART, out, SPEC, GLOWS, pl, seed=seed)


def cone_r(z):
    (z0, r0), (z1, r1) = CONE
    return r0 + (r1 - r0) * (z - z0) / (z1 - z0)


def body(bs):
    prof = [(0.0, 0.0, 'hulldark'), (0.0, R_FL, 'trim'), (0.12, R_FL, 'trimdark'), (0.12, R_HS, 'panel', 2),
            (0.62, R_HS, 'hulldark'), (0.62, 1.22, 'trim'), (0.70, 1.22, 'hulldark'), (0.70, CONE[0][1], 'hull'),
            (1.55, CONE[1][1], 'hulldark'), (1.55, 0.93, 'trim'), (1.68, 0.93, 'hulldark'), (1.68, 0.90, 'stripe', 2),
            (1.80, 0.97, 'hulldark', 2), (2.0, 1.05, 'trim'),
            # mouth: down the bell
            (2.0, 0.88, 'liner', 2), (1.90, 0.84, 'liner', 2), (1.75, 0.76, 'recess', 2), (1.60, 0.665, 'liner', 2),
            (1.45, 0.565, 'glowdim'), (1.30, 0.475, 'liner'), (1.22, 0.435, 'glow'), (1.08, 0.39, 'glow'),
            (0.95, 0.38, 'glow'), (0.95, 0.25, 'steel'), (1.0, 0.25, 'lens'), (1.08, 0.17, 'lens'), (1.12, 0.0, 'lens')]
    L.zlathe(bs, prof, N)
    m = bs.m
    L.bolt_ring(m, 1.215, 0.12, (0, 0, 1), 32, 0.028, 0.016, D(360 / 64))
    S.bolts_side(m, 0.66, 1.22, 24, size=0.02, h=0.012, phase=D(7.5))
    S.bolts_side(m, 1.615, 0.93, 24, size=0.018, h=0.01, phase=D(7.5))
    # The plate (+X) and the hazard panel (-X) on the lower housing.
    w, h, z = PL['w'], PL['h'], PL['z']
    L.obox(m, (R_HS + 0.006, 0, z), (1, 0, 0), (0, 0, 1), w / 2, h / 2, 0.012, 'hulldark', front='plateE')
    L.obox(m, (-R_HS - 0.006, 0, z), (-1, 0, 0), (0, 0, 1), w / 2, h / 2, 0.012, 'hulldark', front='stripe')
    # Housing ribs at the diagonals.
    for k in range(4):
        a = D(45 + 90 * k)
        L.obox(m, L.P(R_HS + 0.02, a, 0.37), L.radial(a), (0, 0, 1), 0.05, 0.25, 0.03, 'trimdark', front='hull', ch=0.01)
    # Cooling fins (between the slots), each a tapered plate standing on the cone.
    for k in range(N_FIN):
        a = D(15 + 360 / N_FIN * k)
        rd, tg = L.radial(a), L.tangent(a)
        pol = [(cone_r(0.70) - 0.03, 0.70), (1.24, 0.70), (1.24, 0.84), (0.95, 1.50), (cone_r(1.50) - 0.03, 1.50)]
        pts = lambda s: [rd * r + tg * s + Vector((0, 0, zz)) for r, zz in pol]
        K.loft(m, pts(-0.025), pts(0.025), 'trim', capname='hull')
    # Vent slots between the fins: a recess, a glowing strip, louvre slats across it.
    dz, dr = CONE[1][0] - CONE[0][0], CONE[1][1] - CONE[0][1]
    for k in range(N_FIN):
        a = D(360 / N_FIN * k)
        w_ = (L.radial(a) * dz - Vector((0, 0, dr))).normalized()
        up = (L.radial(a) * dr + Vector((0, 0, dz))).normalized()
        zc = 1.12
        c = L.P(cone_r(zc), a, zc)
        L.obox(m, c, w_, up, 0.075, 0.30, 0.014, 'trimdark', front='recess')
        L.obox(bs.v, c + w_ * 0.011, w_, up, 0.05, 0.27, 0.011, 'vent', back=False)
        for j in range(5):
            L.obox(m, c + w_ * 0.03 + up * (-0.22 + 0.11 * j), w_, up, 0.07, 0.014, 0.012, 'hulldark', ch=0.004)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = Builders(); body(bs)
    bo = K.mesh(PART, bs.m, mat, model)
    te = mulib.empty('throat', model, (0, 0, 0)); to = K.mesh('throatGlow', bs.t, mat, te)
    ve = mulib.empty('vents', model, (0, 0, 0)); vo = K.mesh('ventGlow', bs.v, mat, ve)
    mulib.empty('jetTransform', model, (0, 0, 2.0), (math.pi / 2, 0, 0))
    K.report(PART, [bo, to, vo])
    cyl = lambda r, z, n=24: [Vector((r * math.cos(t), r * math.sin(t), z)) for t in [2 * math.pi * k / n for k in range(n)]]
    mulib.hull_collider(model, cyl(R_FL, 0.0) + cyl(R_FL, 0.86) + cyl(1.05, 2.0))
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 1.0)
        K.previews(o['preview'], mat, glow, (0.75, 0.85, 1.0), [
            ('vent-three-quarter.png', (5.2, -6.6, 5.4), t, True),
            ('vent-side.png', (9.0, -0.4, 1.0), t, False),
            ('vent-mouth.png', (1.6, -2.4, 6.5), (0, 0, 1.2), True),
            ('vent-plate.png', (3.6, -1.2, 1.0), (1.1, 0, 0.6), False),
        ])


main()
