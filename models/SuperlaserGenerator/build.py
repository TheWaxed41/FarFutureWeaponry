"""TB-1 Beam Generator: the superlaser's tributary beam source. A 3.75 m stack part, 5.0 m long, in the superlaser
style (dark gunmetal plating, pale trim, copper coils, glowing beam-path marks).

A heavy 32-sided cylinder in segments: a pale bottom collar round a recessed end plate with a steel hub; an armour
ring with a glowing groove; coil bay 1 (a black core wall wound with two copper coil packs and a glowing ring
between them, seen through twelve slots between armour ribs); the armour belt with four power input sockets (copper
collars round black ports, ringed in glow) and two stencilled TB-1 plates; coil bay 2 (as bay 1); another grooved
armour ring; the emitter head, its top face a bolted annulus round the recessed emitter mouth (1.9 m across the
lip): a stepped mouth wall, a copper focusing coil and a domed glowing lens at its floor.

Run with tools/model.py SuperlaserGenerator. Writes model.mu, SuperlaserGenerator.png (+_NRM, _Emissive).

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y): centred on the origin, end faces at z = +-2.5 (the stack
nodes). The beam leaves through the top (+Z, KSP +Y) end: the lens's apex is at z = 2.28, the mouth's lip at 2.5.
Transforms: "SuperlaserGenerator" (the static body); glow groups (empties at the origin, identity, each with its
mesh under it): "emitter" (the lens) and "coils" (the bays' rings, the armour grooves' rings, the sockets' rings).
Collider: "collider" (a 24-sided convex cylinder, r 1.875, z +-2.5).
Texture (1024 x 1024): v 0-0.5 the superlaser swatches (slkit_power.NAMES); v 0.5-0.75, u 0-0.5 the TB-1 plate.
Emissive: the glow swatches white (neutral (light grey unlit, white emissive), tinted at runtime with the fitted crystal's colour).
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import slkit_power as S
from slkit_power import K, mulib, zlathe, ring, placed, rz
from mathutils import Matrix, Vector

PART = 'SuperlaserGenerator'
R, HALF = 1.875, 2.5
NS = 32                                         # sides of the main shell
BAYS = [(-1.95, -0.85), (0.15, 1.25)]
CORE_R = 1.55                                   # the bays' core wall
GROOVES = [(-2.12, -2.04), (1.42, 1.50)]
BELT = (-0.85, 0.15)
SOCKETS = [0, 90, 180, 270]                     # degrees round Z (0 = +X)
PLATES = [-45, 135]
SOCKET_X = 1.92                                 # the socket housings' faces
PLATE = dict(w=0.9, h=0.45)
MOUTH = dict(lip=1.05, wall=0.95, step=0.85, z_step=2.25, floor=2.05)
EXTRA = {'plateG': (0.004, 0.504, 0.496, 0.746)}


def body(b):
    m = MOUTH
    prof = [(-2.45, 0.0), (-2.45, 0.42), (-2.35, 0.50), (-2.35, 1.05), (-2.5, 1.12), (-2.5, 1.80), (-2.44, R), (-2.22, R)]
    names = ['steel', 'steel', 'recess', 'trim', 'hull', 'trim', 'trim']
    def groove(z0, z1):
        prof.extend([(z0, R), (z0, 1.78), (z1, 1.78), (z1, R)])
        names.extend(['hull', 'hulldark', 'recess', 'hulldark'])
    def bay(z0, z1):
        prof.extend([(z0, R), (z0, CORE_R), (z1, CORE_R), (z1, R)])
        names.extend(['hull', 'hulldark', 'recess', 'hulldark'])
    groove(*GROOVES[0])
    bay(*BAYS[0])
    prof.extend([(BELT[0] + 0.07, R), (BELT[1] - 0.07, R)]); names.extend(['trim', 'panel'])
    names.append('trim')
    prof.append((BAYS[1][0], R))
    prof.extend([(BAYS[1][0], CORE_R), (BAYS[1][1], CORE_R), (BAYS[1][1], R)]); names.extend(['hulldark', 'recess', 'hulldark'])
    groove(*GROOVES[1])
    prof.extend([(1.65, R), (2.25, R), (2.42, R), (HALF, 1.80), (HALF, m['lip']),
                 (2.47, m['wall'] + 0.03), (m['z_step'], m['wall']), (m['z_step'], m['step']), (m['floor'], m['step']),
                 (m['floor'], 0.0)])
    names.extend(['hull', 'panel', 'trim', 'trim', 'hull', 'trim', 'hulldark', 'trim', 'recess', 'recess'])
    assert len(names) == len(prof) - 1, (len(names), len(prof))
    zlathe(b, prof, NS, 'hull', names)
    # Coil packs in the bays (copper windings, dark ends), and the armour ribs over them (12 slots between).
    for z0, z1 in BAYS:
        mid = (z0 + z1) / 2
        for a0, a1 in ((z0 + 0.05, mid - 0.13), (mid + 0.13, z1 - 0.05)):
            ring(b, a0, a1, CORE_R - 0.01, 1.73, NS, 'copper', top='copperdark', bottom='copperdark')
            for zz in (a0 + 0.04, a1 - 0.04):            # retaining bands
                ring(b, zz - 0.025, zz + 0.025, 1.72, 1.755, NS, 'trim')
        for k in range(12):
            t = 2 * math.pi * (k + 0.5) / 12
            placed(b, lambda bb: rib(bb, z0, z1), rz(t))
    # The belt: sockets and plates.
    for d in SOCKETS:
        placed(b, socket, rz(math.radians(d)))
    for d in PLATES:
        placed(b, plate, rz(math.radians(d)))
    # Top face: a bolt ring; the mouth: a copper focusing coil against the stepped wall, six emitter vanes.
    S.bolt_ring(b, HALF, 1.45, 24, size=0.035, h=0.02)
    S.bolt_ring(b, -HALF, 1.45, 24, normal_up=False, size=0.035, h=0.02)
    ring(b, m['floor'] - 0.01, m['floor'] + 0.13, 0.76, m['step'] + 0.005, NS, 'copper', inner='copperdark', top='copperdark')
    for k in range(6):
        t = 2 * math.pi * k / 6
        placed(b, lambda bb: K.blk(bb, (m['step'] - 0.12, -0.035, m['floor'] + 0.13), (m['wall'] + 0.005, 0.035, m['z_step'] + 0.12),
                                   'trim', 0.012, 'steel', axis='z'), rz(t))


def rib(b, z0, z1):
    """An armour rib over a bay, on +X (local frame), with bolts at its ends."""
    K.blk(b, (CORE_R - 0.02, -0.12, z0 - 0.03), (R - 0.015, 0.12, z1 + 0.03), 'panel', 0.035, 'hull', axis='z',
          special=[((1, 0, 0), 'panel')])
    for z in (z0 + 0.09, z1 - 0.09):
        K.bolt(b, (R - 0.015, 0, z), (1, 0, 0), 0.03, 0.016)


def socket(b):
    """A power input socket on the belt (local frame, facing +X): a bolted housing, a copper collar round a sunken
    black port with three contact pins."""
    zc = (BELT[0] + BELT[1]) / 2
    x0 = SOCKET_X
    K.blk(b, (1.80, -0.34, zc - 0.34), (x0, 0.34, zc + 0.34), 'hulldark', 0.05, special=[((1, 0, 0), 'hull')], axis='x')
    M = Matrix.Translation((x0, 0, zc)) @ Matrix.Rotation(math.pi / 2, 4, 'Y')       # (local Z -> +X)
    ring(b, -0.005, 0.02, 0.20, 0.25, 20, 'trim', M=M)
    ring(b, -0.005, 0.07, 0.13, 0.20, 20, 'copper', inner='recess', top='copperdark', M=M)
    K.nprism(b, (x0, 0, zc), (1, 0, 0), 0.135, -0.005, 0.012, 20, 'recess', 'recess')
    for k in range(3):                                   # contact pins in the port
        t = 2 * math.pi * k / 3 + math.pi / 2
        K.nprism(b, (x0 + 0.012, 0.06 * math.cos(t), zc + 0.06 * math.sin(t)), (1, 0, 0), 0.022, -0.002, 0.04, 8, 'copper', 'steel')
    for y in (-0.27, 0.27):
        for z in (zc - 0.27, zc + 0.27):
            K.bolt(b, (x0, y, z), (1, 0, 0), 0.03, 0.016)


def plate(b):
    zc = (BELT[0] + BELT[1]) / 2
    w, h = PLATE['w'], PLATE['h']
    K.blk(b, (1.86, -w / 2, zc - h / 2), (1.893, w / 2, zc + h / 2), 'hulldark', special=[((1, 0, 0), 'plateG')], axis='x')
    for y in (-w / 2 + 0.04, w / 2 - 0.04):
        for z in (zc - h / 2 + 0.04, zc + h / 2 - 0.04):
            K.bolt(b, (1.893, y, z), (1, 0, 0), 0.016, 0.008)


def coils_glow():
    g = mulib.Builder()
    for z0, z1 in BAYS:
        mid = (z0 + z1) / 2
        ring(g, mid - 0.085, mid + 0.085, CORE_R - 0.01, 1.66, NS, 'glow')
    for z0, z1 in GROOVES:
        ring(g, z0 + 0.018, z1 - 0.018, 1.77, 1.835, NS, 'glow')
    zc = (BELT[0] + BELT[1]) / 2
    for d in SOCKETS:
        def ringf(bb):
            # (a glowing ring round the port, on the housing's face)
            n = 20
            for j in range(n):
                t0, t1 = 2 * math.pi * j / n, 2 * math.pi * (j + 1) / n
                p = lambda r, t, x: Vector((x, r * math.cos(t), zc + r * math.sin(t)))
                K.F(bb, [p(0.26, t0, SOCKET_X + 0.004), p(0.29, t0, SOCKET_X + 0.004), p(0.29, t1, SOCKET_X + 0.004), p(0.26, t1, SOCKET_X + 0.004)], 'glow', (1, 0, 0))
        placed(g, ringf, rz(math.radians(d)))
    return g


def emitter_glow():
    g = mulib.Builder()
    m = MOUTH
    zlathe(g, [(m['floor'] - 0.005, 0.0), (m['floor'] - 0.005, 0.765), (m['floor'] + 0.05, 0.765), (2.15, 0.66),
               (2.22, 0.48), (2.265, 0.26), (2.28, 0.0)], NS, 'lens',
           ['recess', 'lens', 'lens', 'lens', 'lens', 'lens'])
    return g


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    S.setup(EXTRA)
    tex, nrm, glow = S.texture(PART, out, [('plateG', (PLATE['w'], PLATE['h']),
                                            [('TB-1', 0.15, 0.66), ('BEAM GENERATOR', 0.07, 0.3)])], seed=21)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    bo = K.mesh(PART, b, mat, model)
    ge = mulib.empty('emitter', model, (0, 0, 0)); eo = K.mesh('emitterGlow', emitter_glow(), mat, ge)
    gc = mulib.empty('coils', model, (0, 0, 0)); co = K.mesh('coilsGlow', coils_glow(), mat, gc)
    K.report(PART, [bo, eo, co])
    pts = [Vector((R * math.cos(t), R * math.sin(t), z)) for t in [2 * math.pi * k / 24 for k in range(24)] for z in (-HALF, HALF)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0)
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('gen-three-quarter.png', (11, -12.5, 7), t, True),
            ('gen-side.png', (0.5, -21, 1.0), t, False),
            ('gen-top.png', (4, -5, 14), (0, 0, 2.2), True),
            ('gen-mouth-close.png', (1.5, -2.6, 5.6), (0, 0, 2.2), True),
            ('gen-socket-close.png', (7.5, -1.5, 0.2), (1.9, 0, -0.35), True),
            ('gen-bottom.png', (6, -9, -12), t, False),
        ])


main()
