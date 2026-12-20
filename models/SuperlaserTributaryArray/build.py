"""TB-X Tributary Array: the beam-shaft end that aims its tributary beam automatically at the meeting point of all the
tributary beams. Same base as the TB-T Targeting Array (models/SuperlaserTargetingArray/slkit_arrays.py), a different
head: a gimballed crown emitter that points up the stack axis at rest.

A 3.75 m round base drum, 1.0 m tall, with the 2.4 m opening the beam comes up through (its floor an annulus round a
1.8 m intake hole straight through to the bottom face; glowing green rings round the opening's rim and the hole), a
stencilled TB-X plate on its -Y bay; on it a turntable carrying two slim fork posts with
bearing hubs. Between the posts, on trunnions along X, a gimbal ring (2.8 m across, copper-wound, four armoured
clamps) braced by a cross bar through the emitter column: a 1.0 m column (copper winding pack, pale collar) whose top
holds a glowing green emitter crystal in a dark glass lens, and whose foot, reaching down into the turntable's
opening, is the beam intake: an open bell (1.36 m lip) lined with a glowing funnel up to a lens, so the beam rising
up the axis from the bottom node enters it at every pitch.
Round it a crown of six curved prongs rises from a steel collar, bows out past the column and converges over the
emitter, each with a copper inner face, a glowing strip down it and a glowing crystal tip.

Run with tools/model.py SuperlaserTributaryArray. Writes model.mu, SuperlaserTributaryArray.png (+_NRM, _Emissive).

Axes (Blender): the part attaches by the bottom of the drum, at the origin, and stands out along +Z (the stack axis,
KSP +Y; the stack node is at the origin pointing -Z). At rest the emitter points straight up the stack axis (+Z).
Transforms (driven by FFW's own code):
- "yawTransform" (empty at the origin, identity, turns about +Z): the turntable, the posts and their hubs.
- "pitchTransform" (empty at (0, 0, PIVOT_Z) on the trunnion axis, child of yawTransform, identity; tilts about its
  local X: + tilts the emitter towards -Y): the gimbal ring, cross bar, column and prongs. So yaw picks the direction
  the emitter leans in and pitch how far it leans off the stack axis.
- "fireTransform" (empty at (0, 0, FIRE_Z) in the pitch frame, child of pitchTransform, turned +90 deg about X): its
  +Y (Unity +Z, forward) points up the stack axis at rest (Blender +Z = KSP/Unity part +Y); its +Z (Unity up) points
  along Blender -Y (Unity part -Z).
- Glow groups (empties with their meshes under them): "emitter" (the crystal, the ring round the column's top and
  the intake's funnel, lens and lip ring)
  and "prongs" (the prongs' tips and strips), children of pitchTransform; "base" (the rings round the opening and the
  intake hole), a child of the model root. Colliders: sector hulls round the hole and the turntable's ring.
Texture (1024 x 1024): v 0-0.5 swatches (slkit_arrays.NAMES), v 0.5-0.75 the TB-X plate.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserTargetingArray'))
import bpy
from mathutils import Matrix, Vector

import slkit_arrays as S
from slkit_arrays import K, mulib, zlathe, xlathe, oblk, sweep, radial

PART = 'SuperlaserTributaryArray'
CODE, NAME = 'TB-X', 'TRIBUTARY ARRAY'
PIVOT_Z = 2.25                         # the trunnion axis (the gimbal ring's middle)
POST_X0, POST_X1 = 1.50, 1.74          # the posts' inner and outer faces
RING_RI, RING_RO, RING_H = 1.20, 1.40, 0.16
FIRE_Z = 1.04                          # fireTransform, over the crystal's tip (0.99)
PITCH = (-30, 30)
PRONG_PATH = [(0.50, -0.30), (0.86, -0.06), (1.05, 0.35), (1.02, 0.85), (0.83, 1.30), (0.58, 1.62)]
PRONG_HW = [0.12, 0.12, 0.11, 0.09, 0.075, 0.06]
PRONG_HT = [0.09, 0.09, 0.08, 0.07, 0.06, 0.05]
PRONG_PHI = [30 + 60 * k for k in range(6)]
TT_PLATE = (1.45, 1.80)


def head(b, eg, pg):
    # The gimbal ring (copper-wound round its section) and its four clamps; trunnion stubs to the posts.
    zlathe(b, [(-RING_H, RING_RI), (-RING_H, RING_RO), (RING_H, RING_RO), (RING_H, RING_RI), (-RING_H, RING_RI)], 48, 'hull',
           names=['hulldark', 'coil', 'hull', 'hulldark'], stripe='around')
    for phi in (0, 90, 180, 270):
        ro = RING_RO + (0.03 if phi in (0, 180) else 0.07)
        oblk(b, radial(phi), (-0.17, RING_RI - 0.05, -0.22), (0.17, ro, 0.22), 'hull', 0.04, 'trim')
        M = radial(phi); out = M.to_3x3() @ Vector((0, 1, 0))
        for x in (-0.11, 0.11):
            for z in (-0.15, 0.15):
                K.bolt(b, M @ Vector((x, ro, z)), out, 0.018, 0.012)
    for s in (-1, 1):                                    # trunnion stubs from the X clamps into the posts' bearings
        L = POST_X0 + 0.01 - 1.40
        xlathe(b, [(0, 0), (0, 0.2), (L, 0.2), (L, 0)], 24, 'steel', c=(1.40 if s > 0 else -1.40 - L, 0, 0),
               names=['hulldark', 'steel', 'hulldark'])
    # The cross bar through the column, to the ring's clamps on X.
    oblk(b, None, (-RING_RI - 0.02, -0.14, -0.11), (RING_RI + 0.02, 0.14, 0.11), 'hulldark', 0.03, 'hull', axis='x')
    # The emitter column.
    # Its foot is the beam intake: an open bell (lip 1.36 m across at z = -0.97) lined with a glowing funnel
    # (emitter group, below) up to a lens at z = -0.62; the hull starts at the funnel's mouth.
    prof = [(-0.95, 0.58), (-0.97, 0.60), (-0.97, 0.68), (-0.88, 0.68), (-0.72, 0.5), (-0.35, 0.5), (-0.35, 0.62), (-0.15, 0.62), (-0.15, 0.48),
            (0.55, 0.48), (0.55, 0.56), (0.75, 0.56), (0.9, 0.44), (0.9, 0.36), (0.84, 0.36), (0.84, 0.0)]
    names = ['trim', 'trim', 'hull', 'hulldark', 'panel', 'hulldark', 'steel', 'hulldark', 'coil', 'hulldark', 'trim', 'hull',
             'hulldark', 'recess', 'recess']
    zlathe(b, prof, 24, 'hull', names=names)
    S.bolt_ring(b, (0, 0, -0.15), 0.56, 12, (0, 0, 1), 0.02, math.pi / 12)
    # The intake's glowing funnel and lens (open to below; a beam up the axis meets it at every pitch) and a ring
    # under the lip.
    zlathe(eg, [(-0.62, 0.0), (-0.62, 0.14), (-0.95, 0.58)], 24, 'emit', names=['emit', 'glow'])
    zlathe(eg, [(-0.972, 0.62), (-0.972, 0.66)], 24, 'glow')
    # The emitter: a crystal in a dark glass lens, a glowing ring round the collar.
    zlathe(eg, [(0.845, 0.37), (0.86, 0.30), (0.9, 0.14), (0.99, 0.0)], 24, 'emit', names=['emit', 'lens', 'emit'])
    zlathe(eg, [(0.62, 0.55), (0.62, 0.568), (0.68, 0.568), (0.68, 0.55), (0.62, 0.55)], 24, 'glow')
    # The crown: six prongs, their glowing strips and crystal tips.
    for phi in PRONG_PHI:
        a = math.radians(phi)
        rd = Vector((math.cos(a), math.sin(a), 0)); tg = Vector((-math.sin(a), math.cos(a), 0))
        pts = [rd * r + Vector((0, 0, z)) for r, z in PRONG_PATH]
        def nf(n, c, rd=rd):
            d = n.dot(rd)
            return 'hull' if d > 0.6 else ('copper' if d < -0.6 else 'hulldark')
        secs = sweep(b, pts, tg, PRONG_HW, PRONG_HT, nf, caps=(True, True))
        # The strip down the inner face.
        sp, hw, ht = [], [], []
        for i in range(1, 5):
            t = (pts[min(i + 1, 5)] - pts[i - 1]).normalized()
            u = -rd; u = (u - t * u.dot(t)).normalized()
            sp.append(pts[i] + u * PRONG_HT[i]); hw.append(0.03); ht.append(0.012)
        sweep(pg, sp, tg, hw, ht, lambda n, c: 'glow', capname='glow')
        # The tip: a four-sided crystal from inside the prong's end.
        t = (pts[-1] - pts[-2]).normalized(); tip = pts[-1] + t * 0.26
        base = [pts[-1] - t * 0.03 + (p - pts[-1]) * 0.8 for p in secs[-1]]
        for i in range(4):
            q = [base[i], base[(i + 1) % 4], tip]
            K.F(pg, q, 'emit', sum(q, Vector()) / 3 - (pts[-1] + t * 0.08))
        # Root bolts on the collar.
        K.bolt(b, rd * 0.64 + Vector((0, 0, -0.25)), rd, 0.02, 0.014)


def yoke(b):
    S.turntable(b)
    for s in (-1, 1):
        S.cheek(b, POST_X0, POST_X1, PIVOT_Z + 0.42, 0.48, 0.36, PIVOT_Z, 0.32, s)
        S.cheek_plate(b, POST_X1, s, TT_PLATE[0], TT_PLATE[1], 0.7)


def rot_x(co, deg):
    a = math.radians(deg); c, s = math.cos(a), math.sin(a)
    return Vector((co.x, co.y * c - co.z * s, co.y * s + co.z * c))


def floor_at(w):
    r = math.hypot(w.x, w.y)
    if r < S.HOLE_R: return -9
    if r < S.OPEN_R: return S.WELL_Z
    if r < S.TT_RI: return S.DRUM_H
    if r < S.TT_RO + 0.02: return S.TT_TOP
    if r < S.DRUM_R + 0.02: return S.DRUM_H
    return -9


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    S.setup()
    tex, nrm, glow = S.texture(PART, out, S.plate_spec(CODE, NAME, (0.86, 0.38)), seed=33)
    mat = K.material(PART, tex, nrm, glow, S.GREEN)
    model = mulib.root('model')
    bb = mulib.Builder(); S.drum(bb); S.drum_plate(bb, (0.86, 0.38), (0.31, 0.69))
    yb = mulib.Builder(); yoke(yb)
    hb, eg, pg = mulib.Builder(), mulib.Builder(), mulib.Builder(); head(hb, eg, pg)
    bg = mulib.Builder(); S.drum_glow(bg)
    hverts = [v.co.copy() for bld in (hb, eg, pg) for v in bld.bm.verts]
    worst = (9, None)
    for deg in range(PITCH[0], PITCH[1] + 1, 2):
        for co in hverts:
            w = rot_x(co, deg); w.z += PIVOT_Z
            d = w.z - floor_at(w)
            if d < worst[0]: worst = (d, deg, tuple(round(c, 2) for c in co))
    side = max(abs(c.x) for c in hverts if not (abs(c.y) < 0.25 and abs(c.z) < 0.25))
    print(f'{PART}: clearance over pitch {PITCH}: {worst[0] * 100:.1f} cm at {worst[1]} deg (vertex {worst[2]}); '
          f'head half width (off the stubs) {side:.3f} m vs posts at {POST_X0}; head z {min(c.z for c in hverts):.2f}..'
          f'{max(c.z for c in hverts):.2f} (pitch frame)')
    # The beam's path: origin -> pivot clear of the drum, its glow and the yoke at every yaw (rays on the axis and
    # 10 cm round it), and at every pitch the line meets the column first at the intake's glow.
    from mathutils.bvhtree import BVHTree
    hits = 0
    for t in (BVHTree.FromBMesh(bb.bm), BVHTree.FromBMesh(bg.bm), BVHTree.FromBMesh(yb.bm)):
        for yaw in range(0, 360, 10):
            for k in range(9):
                a = math.radians(45 * k + yaw); rr = 0.10 if k < 8 else 0.0
                if t.ray_cast(Vector((rr * math.cos(a), rr * math.sin(a), -0.01)), Vector((0, 0, 1)), PIVOT_Z + 0.01)[0]:
                    hits += 1
    print(f'{PART}: beam path origin -> pivot: {hits} hits on non-head geometry (should be 0)')
    ht, gt = BVHTree.FromBMesh(hb.bm), BVHTree.FromBMesh(eg.bm)
    bad = []
    for deg in range(PITCH[0], PITCH[1] + 1, 2):
        d = rot_x(Vector((0, 0, -1)), -deg); o_ = d * 3.0
        dh, dg = ht.ray_cast(o_, -d, 3.0)[3], gt.ray_cast(o_, -d, 3.0)[3]
        if dg is None or (dh is not None and dh < dg): bad.append(deg)
    print(f'{PART}: pitches where the beam line meets bare hull before the intake glow: {bad or "none"}')
    drum = K.mesh('drum', bb, mat, model)
    be = mulib.empty('base', model, (0, 0, 0)); bgo = K.mesh('baseGlow', bg, mat, be)
    yaw = mulib.empty('yawTransform', model, (0, 0, 0))
    yo = K.mesh('yoke', yb, mat, yaw)
    pitch = mulib.empty('pitchTransform', yaw, (0, 0, PIVOT_Z))
    ho = K.mesh('head', hb, mat, pitch)
    ee = mulib.empty('emitter', pitch, (0, 0, 0)); eo = K.mesh('emitterGlow', eg, mat, ee)
    pe = mulib.empty('prongs', pitch, (0, 0, 0)); po = K.mesh('prongGlow', pg, mat, pe)
    mulib.empty('fireTransform', pitch, (0, 0, FIRE_Z), (math.pi / 2, 0, 0))
    K.report(PART, [drum, bgo, yo, ho, eo, po])
    S.base_collider(model)
    S.turntable_collider(yaw)
    for s in (-1, 1):
        x0, x1 = sorted((s * POST_X0, s * (POST_X1 + 0.15)))
        mulib.box_collider(yaw, (x0, -0.48, S.TT_TOP), (x1, 0.48, PIVOT_Z + 0.42), 'collider')
    mulib.hull_collider(pitch, [c for c in hverts if abs(c.x) <= RING_RO + 0.08])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        views = [('tx-three-quarter.png', (8.5, -9.5, 6.5), (0, 0, 2.3), True),
                 ('tx-side.png', (13.0, 0.3, 2.6), (0, 0, 2.2), True),
                 ('tx-front.png', (0.5, -13.0, 3.0), (0, 0, 2.2), True),
                 ('tx-top.png', (1.5, -4.5, 13.0), (0, 0, 2.5), True),
                 ('tx-off.png', (8.5, -9.5, 6.5), (0, 0, 2.3), False)]
        K.previews(o['preview'], mat, glow, S.GREEN, views, strength=3.0)
        bsdf = mat.node_tree.nodes['Principled BSDF']
        def posed(p, y):
            def f():
                pitch.rotation_euler = (math.radians(p), 0, 0); yaw.rotation_euler = (0, 0, math.radians(y))
                bsdf.inputs['Emission Strength'].default_value = 3.0
            return f
        mulib.render_previews(o['preview'], [
            ('tx-tilt30.png', (11.0, -7.0, 5.0), posed(30, 0), (0, 0, 2.4)),
            ('tx-tilt-30-yaw45.png', (8.5, -9.5, 6.5), posed(-30, 45), (0, 0, 2.4)),
            # The beam intake: from straight below, from below at an angle, the column's foot tilted.
            ('tx-below.png', (0.6, -1.2, -12.0), posed(0, 0), (0, 0, 1.0)),
            ('tx-hole.png', (7.5, -8.0, -4.5), posed(0, 0), (0, 0, 0.6)),
            ('tx-below-tilt30.png', (0.6, -1.2, -12.0), posed(30, 0), (0, 0, 1.0)),
            ('tx-hole-tilt30.png', (7.5, -8.0, -4.5), posed(30, 0), (0, 0, 0.6)),
        ])
        import numpy as np
        tot = 0
        for n in ('tx-below.png', 'tx-hole.png', 'tx-below-tilt30.png', 'tx-hole-tilt30.png', 'tx-tilt30.png'):
            px = np.array(bpy.data.images.load(os.path.join(o['preview'], n)).pixels[:]).reshape(-1, 4)
            m = int(((px[:, 0] > 0.6) & (px[:, 1] < 0.25) & (px[:, 2] > 0.6)).sum()); tot += m
            print(f'Back-face check {n}: {m} magenta pixels')
        print(f'Back-face check (extra views) total: {tot} magenta pixels')


main()
