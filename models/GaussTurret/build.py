"""Gauss Cannon Turret: "basically just the cannon on a fancy gimbal". The user picked gyro rings: the same bare
twin-rail cannon (models/GaussCannon/cannon.py, scale 1, without its hull saddle and cables, a plain navy plate where
the fixed gun has BOBRIGH) held inside two nested gimbal rings, like a gyroscope, on a round armoured base.

- Static ("base"): a 16-sided armoured base on the hull (1.4 m across, 0.2 m tall): a navy skirt, a chamfer band,
  eight bolted armour blocks round it, a bearing race on its deck.
- "yawTransform" (empty at the origin, identity; BDArmory turns it about +Z), mesh "yoke": a 16-sided turntable drum
  (vents round it, a lip), a cradle block, two navy cheek blocks either side (BOBRIGH on their outer faces), and the
  OUTER ring standing in the XZ plane (axis along Y; 32 flat segments: navy faces, gunmetal rims, five bolted joint
  plates), centred on the pivot at (0, 0, H), its bottom sunk in the cradle. Bearing hubs (bolted, capped) and pins on
  it at (+-R1, 0, H).
- "pitchTransform" (empty at (0, 0, H), identity, child of yawTransform; pitches about its X, positive lifts the
  front), mesh "innerRing": the INNER ring (horizontal at rest, axis Z; gunmetal faces, lipped outer rim with a channel
  round it), pinned to the outer ring by bosses at (+-R2, 0, 0); two clamp blocks where it crosses the cannon (the front
  one round the rails' first clamp, a band round the breech between the capacitor groups). In the channel a blue glow
  band ("ringGlow" empty, mesh "ringGlowBand"). The cannon ("cannon" mesh, its "railGlow" child) lies along the ring's
  Y diameter, its bore on the pivot. "fireTransform" (identity) 3 cm in front of the rail ends, on the bore.
- Glows: "railGlow" and "ringGlow"; suggested colour (80, 160, 255) for both.
- Colliders: the base (static, with the drum), the cradle and cheeks (yaw), the cannon (pitch).
Pitch range -5 to +50 deg; main() checks the clearance of everything that pitches against everything static or yawing
by sampling it (1 cm margin).

Run with tools/model.py GaussTurret. Writes model.mu, GaussTurret.png (+_NRM, _Emissive); texture layout as cannon.py.
Axes (Blender): +Z out of the hull, +Y forward (the bore at rest).
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'GaussCannon')); sys.path.insert(0, os.path.join(HERE, '..'))
from mathutils import Matrix, Vector

import mulib
import cannon as C
from cannon import F, blk, bolt, cham, loft, nprism, poly

# Sizes (m), the turret's frame (Z up).
BASE_R, BASE_H = 0.70, 0.19            # the armoured base on the hull (16-gon circumradius; deck height)
DECK_R = 0.62
DRUM_R, DRUM_TOP = 0.45, 0.34          # the turntable drum
H = 1.30                               # the pivot (both ring centres)
R1, T1, W1 = 0.75, 0.12, 0.07          # the outer ring: mean radius, radial thickness, half its depth (along Y)
R2, T2, W2 = 0.62, 0.10, 0.05          # the inner ring: mean radius, radial thickness, half its height (along Z)
CH_R0, CH_R1, CH_W = 0.65, 0.67, 0.025  # the inner ring's channel: floor radius, lip radius, half height
CR_X, CR_Y, CR_TOP = 0.26, 0.16, 0.63  # the cradle block
CK_X0, CK_X1, CK_Y, CK_TOP = 0.30, 0.44, 0.30, 0.60   # the cheek blocks
BR_X, BR_Y, BR_TOP = 0.32, 0.12, 0.46  # the bridge under them
JOINTS = (45, 90, 135, 225, 315)       # the outer ring's joint plates (deg from +X towards +Z)
JR0, JR1, JW = 0.70, 0.83, 0.085
DY = C.CLAMPS[0] - R2                  # the cannon's shift back so its first clamp sits where the ring crosses the rails
PITCH = (-5, 50)
SEG = 32


def ngon(r, n, z, rot=None):
    rot = math.pi / n if rot is None else rot
    return [Vector((r * math.cos(rot + 2 * math.pi * k / n), r * math.sin(rot + 2 * math.pi * k / n), z)) for k in range(n)]


def obox(b, c, u, v, w, ur, vr, wr, name, ch=0.0, special=()):
    """A box in the frame (u, v, w) at c: u in ur, v in vr, w in wr (its edges along v chamfered by ch)."""
    c, u, v, w = Vector(c), Vector(u), Vector(v), Vector(w)
    pol = cham(ur[0], ur[1], wr[0], wr[1], ch)
    loft(b, [c + u * x + v * vr[0] + w * z for x, z in pol], [c + u * x + v * vr[1] + w * z for x, z in pol], name, True,
         None, special)

# ---------------------------------------------------------------- static base

def base():
    b = mulib.Builder()
    r0, r1, r2 = ngon(BASE_R, 16, -0.01), ngon(BASE_R, 16, 0.12), ngon(DECK_R, 16, BASE_H)
    loft(b, r0, r1, 'navy', False)
    loft(b, r1, r2, 'gun', False)
    poly(b, r2, 'plate', Vector((0, 0, 1)))
    poly(b, r0, 'base', Vector((0, 0, -1)))
    nprism(b, (0, 0, 0), (0, 0, 1), 0.53, BASE_H - 0.01, BASE_H + 0.022, 16, 'gunlight', 'gundark')
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        rad = Vector((math.cos(a), math.sin(a), 0)); tan = Vector((-math.sin(a), math.cos(a), 0))
        obox(b, (0, 0, 0), rad, tan, (0, 0, 1), (0.56, 0.725), (-0.085, 0.085), (0.04, BASE_H + 0.03), 'gundark', 0.02)
        bolt(b, rad * 0.64 + Vector((0, 0, BASE_H + 0.03)), (0, 0, 1), 0.017, 0.013)
        a2 = 2 * math.pi * k / 8
        bolt(b, (0.585 * math.cos(a2), 0.585 * math.sin(a2), BASE_H - 0.004), (0, 0, 1), 0.015, 0.012)
    return b

# ---------------------------------------------------------------- yaw: drum, cradle, cheeks, outer ring

def ring_xz(b, r0, r1, w, faces, inner, outer, seg=SEG):
    """A ring round the Y axis through (0, 0, H): radii r0..r1, y from -w to w, seg flat segments."""
    for j in range(seg):
        a0, a1 = 2 * math.pi * j / seg, 2 * math.pi * (j + 1) / seg
        def P(r, a, y): return Vector((r * math.cos(a), y, H + r * math.sin(a)))
        am = (a0 + a1) / 2; rad = Vector((math.cos(am), 0, math.sin(am)))
        F(b, [P(r1, a0, -w), P(r1, a1, -w), P(r1, a1, w), P(r1, a0, w)], outer, rad)
        F(b, [P(r0, a0, -w), P(r0, a1, -w), P(r0, a1, w), P(r0, a0, w)], inner, -rad)
        for y, n in ((w, 1), (-w, -1)):
            F(b, [P(r0, a0, y), P(r1, a0, y), P(r1, a1, y), P(r0, a1, y)], faces, Vector((0, n, 0)))


def yoke():
    b = mulib.Builder()
    # the drum: 16 sides, a lip round its top, eight framed vents
    nprism(b, (0, 0, 0), (0, 0, 1), DRUM_R, BASE_H + 0.01, DRUM_TOP, 16, 'gundark', 'gunlight')
    nprism(b, (0, 0, 0), (0, 0, 1), DRUM_R + 0.025, DRUM_TOP - 0.04, DRUM_TOP + 0.004, 16, 'gunlight', 'gun')
    ap = DRUM_R * math.cos(math.pi / 16)
    for k in range(8):
        a = 2 * math.pi * k / 8
        rad = Vector((math.cos(a), math.sin(a), 0)); tan = Vector((-math.sin(a), math.cos(a), 0))
        obox(b, (0, 0, 0), rad, tan, (0, 0, 1), (ap - 0.004, ap + 0.006), (-0.07, 0.07), (0.235, 0.285), 'recess')
        for t in (-0.085, 0.085):
            obox(b, (0, 0, 0), rad, tan, (0, 0, 1), (ap - 0.004, ap + 0.018), (t - 0.014, t + 0.014), (0.225, 0.295), 'gun', 0.004)
    # the cradle block, the bridge and the cheeks (BOBRIGH outside)
    blk(b, (-CR_X, -CR_Y, DRUM_TOP - 0.02), (CR_X, CR_Y, CR_TOP), 'gun', 0.04, 'gundark', [((0, 0, 1), 'navy')])
    blk(b, (-BR_X, -BR_Y, DRUM_TOP - 0.02), (BR_X, BR_Y, BR_TOP), 'gundark', 0.02)
    for s in (-1, 1):
        xa, xb = sorted((s * CK_X0, s * CK_X1))
        blk(b, (xa, -CK_Y, DRUM_TOP - 0.02), (xb, CK_Y, CK_TOP), 'navy', 0.03, 'navydark',
            [((s, 0, 0), 'stencil'), ((0, 0, 1), 'gunlight')])
        for y in (-0.22, 0.22):
            bolt(b, (s * (CK_X0 + CK_X1) / 2, y, CK_TOP), (0, 0, 1), 0.016, 0.012)
        for y in (-0.1, 0.1):
            bolt(b, (s * CR_X, y, 0.52), (s, 0, 0), 0.016, 0.012)
    # the outer ring: navy faces, gunmetal rims; bolted joint plates
    ring_xz(b, R1 - T1 / 2, R1 + T1 / 2, W1, 'navy', 'gundark', 'gun')
    for d in JOINTS:
        a = math.radians(d)
        rad = Vector((math.cos(a), 0, math.sin(a))); tan = Vector((-math.sin(a), 0, math.cos(a)))
        c = Vector((0, 0, H))
        obox(b, c, rad, (0, 1, 0), tan, (JR0, JR1), (-JW, JW), (-0.065, 0.065), 'gunlight', 0.012)
        for s in (-1, 1):
            bolt(b, c + rad * (JR0 + JR1) / 2 + Vector((0, s * JW, 0)), (0, s, 0), 0.016, 0.012)
    # the bearing hubs (outside the ring at +-X), caps, bolts; the pins through to the inner ring's bosses
    for s in (-1, 1):
        ax = Vector((s, 0, 0)); c = Vector((0, 0, H))
        nprism(b, c, ax, 0.13, R1 + T1 / 2 - 0.01, R1 + T1 / 2 + 0.06, 8, 'gundark', 'gunlight')
        nprism(b, c, ax, 0.08, R1 + T1 / 2 + 0.055, R1 + T1 / 2 + 0.095, 8, 'navy', 'gunlight')
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            bolt(b, c + ax * (R1 + T1 / 2 + 0.06) + Vector((0, 0.105 * math.cos(a), 0.105 * math.sin(a))), ax, 0.015, 0.012)
        nprism(b, c, ax, 0.05, R2 + T2 / 2 - 0.01, R1 - T1 / 2 + 0.01, 8, 'steel')
    return b

# ---------------------------------------------------------------- pitch: inner ring, clamps, bosses (the cannon is its own)

def ring_z(b, seg=SEG):
    """The inner ring round the Z axis (pitch frame): inner rim, top and bottom faces, the outer rim as two lips with a
    channel (recessed floor) between them."""
    r0, r1 = R2 - T2 / 2, R2 + T2 / 2
    for j in range(seg):
        a0, a1 = 2 * math.pi * j / seg, 2 * math.pi * (j + 1) / seg
        def P(r, a, z): return Vector((r * math.cos(a), r * math.sin(a), z))
        am = (a0 + a1) / 2; rad = Vector((math.cos(am), math.sin(am), 0))
        F(b, [P(r0, a0, -W2), P(r0, a1, -W2), P(r0, a1, W2), P(r0, a0, W2)], 'gundark', -rad)
        for z, n in ((W2, 1), (-W2, -1)):
            F(b, [P(r0, a0, z), P(r1, a0, z), P(r1, a1, z), P(r0, a1, z)], 'gun', Vector((0, 0, n)))
            zc = n * CH_W
            F(b, [P(r1, a0, zc), P(r1, a1, zc), P(r1, a1, z), P(r1, a0, z)], 'gunlight', rad)                   # a lip
            F(b, [P(CH_R0, a0, zc), P(r1, a0, zc), P(r1, a1, zc), P(CH_R0, a1, zc)], 'gundark', Vector((0, 0, -n)))  # its wall
        F(b, [P(CH_R0, a0, -CH_W), P(CH_R0, a1, -CH_W), P(CH_R0, a1, CH_W), P(CH_R0, a0, CH_W)], 'recess', rad)


def inner():
    b = mulib.Builder()
    ring_z(b)
    for s in (-1, 1):
        nprism(b, (0, 0, 0), (s, 0, 0), 0.09, R2 - T2 / 2 - 0.02, R2 + T2 / 2 + 0.003, 8, 'gun', 'navy')
    # the clamp where the ring crosses the rails (round their first clamp), bolted
    zb = C.BORE_Z
    blk(b, (-0.235, R2 - 0.104, -0.155), (0.235, R2 + 0.104, 0.155), 'gunlight', 0.045, 'gundark', [((0, 0, 1), 'navy'), ((0, 0, -1), 'navy')])
    for x in (-0.14, 0.14):
        for y in (R2 - 0.055, R2 + 0.055):
            bolt(b, (x, y, 0.155), (0, 0, 1)); bolt(b, (x, y, -0.155), (0, 0, -1))
    for s in (-1, 1):
        for y in (R2 - 0.05, R2 + 0.05):
            bolt(b, (s * 0.235, y, 0), (s, 0, 0))
    # the band round the breech (between the capacitor groups), bolted
    y0, y1 = -0.73, -0.50
    blk(b, (-0.27, y0, C.BR_Z0 - 0.04 - zb), (0.27, y1, C.BR_Z1 + 0.035 - zb), 'gunlight', 0.045, 'gundark',
        [((0, 0, 1), 'navy'), ((0, 0, -1), 'navy')])
    for s in (-1, 1):
        for z in (-0.12, 0.05):
            bolt(b, (s * 0.27, (y0 + y1) / 2, z), (s, 0, 0))
    return b


def glow_band(seg=SEG):
    """The glow band in the inner ring's channel (its face 1.2 cm below the lips; top and bottom inside them)."""
    b = mulib.Builder()
    ra, rb, w = CH_R0 - 0.005, CH_R0 + 0.012, CH_W + 0.002
    for j in range(seg):
        a0, a1 = 2 * math.pi * j / seg, 2 * math.pi * (j + 1) / seg
        def P(r, a, z): return Vector((r * math.cos(a), r * math.sin(a), z))
        am = (a0 + a1) / 2; rad = Vector((math.cos(am), math.sin(am), 0))
        F(b, [P(rb, a0, -w), P(rb, a1, -w), P(rb, a1, w), P(rb, a0, w)], 'glow', rad)
        F(b, [P(ra, a0, -w), P(ra, a1, -w), P(ra, a1, w), P(ra, a0, w)], 'glow', -rad)
        for z, n in ((w, 1), (-w, -1)):
            F(b, [P(ra, a0, z), P(rb, a0, z), P(rb, a1, z), P(ra, a1, z)], 'glow', Vector((0, 0, n)))
    return b

# ---------------------------------------------------------------- clearance

def samples(obs, step=0.04):
    """Points along every edge of these mesh objects (in the pitch frame)."""
    pts = []
    for ob, m in obs:
        me = ob.data
        for e in me.edges:
            a = m @ me.vertices[e.vertices[0]].co; c = m @ me.vertices[e.vertices[1]].co
            n = max(1, int((c - a).length / step))
            pts += [a + (c - a) * (i / n) for i in range(n + 1)]
    return pts


def inside_static(p, m=0.01):
    """Which static or yawing solid (if any) the turret-frame point p is in (margin m)."""
    r = math.hypot(p.x, p.y)
    if r < BASE_R + m and p.z < BASE_H + 0.03 + m: return 'base'
    if r < DRUM_R + 0.025 + m and p.z < DRUM_TOP + m: return 'drum'
    if abs(p.x) < CR_X + m and abs(p.y) < CR_Y + m and p.z < CR_TOP + m: return 'cradle'
    if abs(p.x) < BR_X + m and abs(p.y) < BR_Y + m and p.z < BR_TOP + m: return 'bridge'
    if CK_X0 - m < abs(p.x) < CK_X1 + m and abs(p.y) < CK_Y + m and p.z < CK_TOP + 0.015 + m: return 'cheeks'
    rr = math.hypot(p.x, p.z - H)
    if abs(p.y) < W1 + m and R1 - T1 / 2 - m < rr < R1 + T1 / 2 + m: return 'outer ring'
    if abs(p.y) < JW + m and JR0 - m < rr < JR1 + m: return 'joint plates'
    return None


def check(pts):
    worst = {}
    lowest = (1e9, None)
    for deg in range(PITCH[0], PITCH[1] + 1):
        rot = Matrix.Rotation(math.radians(deg), 3, 'X')
        for p in pts:
            q = rot @ p + Vector((0, 0, H))
            hit = inside_static(q)
            if hit:
                if hit not in worst: print('first hit', hit, deg, tuple(round(x, 3) for x in p), flush=True)
                worst.setdefault(hit, []).append(deg)
            r = math.hypot(q.x, q.y)
            top = (CR_TOP if (abs(q.x) < CR_X and abs(q.y) < CR_Y) else CK_TOP if (CK_X0 < abs(q.x) < CK_X1 and abs(q.y) < CK_Y)
                   else DRUM_TOP if r < DRUM_R else BASE_H + 0.03 if r < BASE_R else 0)
            if q.z - top < lowest[0]: lowest = (q.z - top, deg)
    return worst, lowest


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    mat, glow = C.material(out, 'GaussTurret')
    model = mulib.root('model')
    b = base(); tris = b.tris()
    bob = C.mesh('base', b, mat, model)
    yaw = mulib.empty('yawTransform', model, (0, 0, 0))
    y = yoke(); tris += y.tris()
    yob = C.mesh('yoke', y, mat, yaw)
    pitch = mulib.empty('pitchTransform', yaw, (0, 0, H))
    i = inner(); tris += i.tris()
    iob = C.mesh('innerRing', i, mat, pitch)
    rg = mulib.empty('ringGlow', pitch, (0, 0, 0))
    g = glow_band(); tris += g.tris()
    C.mesh('ringGlowBand', g, mat, rg)
    sh = Vector((0, -DY, -C.BORE_Z))
    gun, rail_glow, t = C.build_gun(pitch, mat, 'cannon', with_saddle=False, location=tuple(sh), stencil=False); tris += t
    mulib.empty('fireTransform', pitch, tuple(C.MUZZLE + sh))
    # Colliders: base and drum (static), the cradle and cheeks (yaw), the cannon in its clamps (pitch).
    pts = [Vector((r * math.cos(a), r * math.sin(a), z)) for a in [2 * math.pi * k / 16 for k in range(16)]
           for r, z in ((BASE_R, 0), (BASE_R, 0.12), (DECK_R, BASE_H), (DRUM_R, DRUM_TOP))]
    mulib.hull_collider(model, pts, 'baseCollider')
    mulib.box_collider(yaw, (-CK_X1, -CK_Y, DRUM_TOP), (CK_X1, CK_Y, CR_TOP), 'cradleCollider')
    mulib.box_collider(pitch, (-0.27, C.BR_Y0 - 0.09 + sh.y, C.BR_Z0 - 0.05 + sh.z),
                       (0.27, C.RAIL_Y1 + sh.y, C.BUS_Z1 + 0.02 + sh.z), 'cannonCollider')
    # Clearance over the pitch range.
    mv = samples([(gun, Matrix.Translation(sh)), (rail_glow, Matrix.Translation(sh)), (iob, Matrix.Identity(4))])
    hits, (low, at) = check(mv)
    import bpy
    bpy.context.view_layer.update()
    allv = [ob.matrix_world @ v.co for ob in bpy.data.objects if ob.type == 'MESH' and not ob.hide_render for v in ob.data.vertices]
    lo = Vector([min(p[k] for p in allv) for k in range(3)]); hi = Vector([max(p[k] for p in allv) for k in range(3)])
    print(f'Gauss turret: {tris} triangles (base {C.tris(bob)}, yoke {C.tris(yob)}, inner {C.tris(iob)}, cannon {t}); '
          f'extents x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f} (at rest); pivot {H} m, '
          f'cannon {C.BR_Y0 - 0.09 + sh.y:.2f}..{C.RAIL_Y1 + sh.y:.2f} m along it; fire at {tuple(round(x, 3) for x in C.MUZZLE + sh)} '
          f'in pitch frame.')
    print(f'Clearance, pitch {PITCH[0]}..{PITCH[1]} deg, {len(mv)} sample points: '
          + (f'HITS {", ".join(f"{k} at {min(v)}..{max(v)} deg" for k, v in hits.items())}' if hits else 'no hits')
          + f'; least height over base/drum/cradle/cheek tops {low * 100:.1f} cm (at {at} deg)', flush=True)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        C.preview_glow(mat, glow)
        def pose(yw, pt):
            def f():
                yaw.rotation_euler = (0, 0, math.radians(yw)); pitch.rotation_euler = (math.radians(pt), 0, 0)
            return f
        t = (0, 0.3, 1.0)
        mulib.render_previews(o['preview'], [
            ('turret-rest.png', (5.0, 5.6, 3.2), pose(0, 0), t),
            ('turret-rest-side.png', (8.0, 0.3, 1.4), pose(0, 0), t),
            ('turret-rest-rear.png', (-4.6, -5.4, 3.0), pose(0, 0), t),
            ('turret-aim.png', (5.4, 4.2, 2.6), pose(30, 40), (0, 0.3, 1.3)),
            ('turret-aim-side.png', (7.5, -1.5, 1.6), pose(0, 50), (0, 0, 1.2)),
            ('turret-aim-low.png', (7.5, -1.5, 1.6), pose(0, -5), (0, 0, 1.2)),
            ('turret-close.png', (2.6, 1.2, 2.3), pose(0, 0), (0, -0.3, 1.25)),
        ])


if __name__ == '__main__':
    main()
