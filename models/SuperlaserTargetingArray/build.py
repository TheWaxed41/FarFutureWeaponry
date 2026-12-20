"""TB-T Targeting Array: the superlaser's aimable beam-shaft end. A BDArmory turret that sits on the end of a 3.75 m
tributary beam shaft and sends the beam out wherever it aims.

A 3.75 m round base drum, 1.0 m tall (bottom flange, a panelled wall with twelve ribs, vent grilles and hazard
bands, a stencilled TB-T plate on its -Y bay), with a 2.4 m opening in its middle where the beam comes up: its
floor (z = 0.25) is an annulus round a 1.8 m beam intake hole straight through to the bottom face (glowing green
rings round the opening's rim, in a groove round the hole's rim and round the hole's wall). The beam rises up the
axis from the bottom node to the pitch pivot, then leaves along fireTransform. On it a turntable carrying
two heavy armoured cheeks with bearing hubs, and between them, on trunnions, the targeting head: a central emitter
barrel (1.6 m across, 3.05 m long) with three copper winding packs between steel clamp rings and a flared emitter
collar round a glowing green lens, ringed by four targeting coil pods (0.4 m, on the diagonals, strapped to the
barrel) with copper windings, a glowing band and a glowing tip each. Under the barrel, the beam intake: a glowing
channel between two raised rails along the barrel's bottom line, round its back taper and up its back cap to the
centre, so the beam line up the axis meets it at every pitch (the belly at pitch 0, the cap's centre at 90).

Run with tools/model.py SuperlaserTargetingArray. Writes model.mu, SuperlaserTargetingArray.png (+_NRM, _Emissive).

Axes (Blender): the part attaches by the bottom of the drum, at the origin, and stands out along +Z (the stack axis,
KSP +Y; the stack node is at the origin pointing -Z); the head points along +Y (Unity forward) at rest.
Transforms (BDArmory ModuleTurret, as the HeavyLaser):
- "yawTransform" (empty at the origin, identity, turns about +Z): the turntable, the cheeks and their hubs.
- "pitchTransform" (empty at (0, 0, PIVOT_Z) on the trunnion axis, child of yawTransform, identity; tilts about its
  local X, + lifts the front): the head and its trunnion stubs.
- "fireTransform" (empty at (0, 2.05, 0) in the pitch frame, identity, child of pitchTransform): 5 cm in front of the
  emitter mouth (the collar's front face, y = 2.0) on the barrel's axis;
  its +Y (Unity +Z, forward) is the head's forward.
- Glow groups (empties with their meshes under them): "emitter" (the lens and the beam intake's channel) and
  "coils" (the pods' bands and tips),
  children of pitchTransform; "base" (the rings round the opening and the intake hole), a child of the model root.
Colliders: sector hulls round the hole (the drum) and the turntable's ring, so the axis stays clear; boxes round the
cheeks; one hull round the head.
Texture (1024 x 1024): v 0-0.5 swatches (slkit_arrays.NAMES), v 0.5-0.75 the TB-T plate; see slkit_arrays.
"""
import math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Matrix, Vector

import slkit_arrays as S
from slkit_arrays import K, mulib, ylathe, xlathe, oblk, bolt_ring, sweep, F

PART = 'SuperlaserTargetingArray'
CODE, NAME = 'TB-T', 'TARGETING ARRAY'
PIVOT_Z = 2.62                         # the trunnion axis
CHEEK_X0, CHEEK_X1 = 1.42, 1.70        # the cheeks' inner and outer faces
BAR_R = 0.80                           # the barrel (apothem)
BAR_Y0, BAR_Y1 = -1.05, 2.0            # its back and front (pitch frame)
LENS_TIP = 1.93                        # the lens's tip
POD_D, POD_R = 1.08, 0.20              # the pods' distance from the barrel's axis and their radius
POD_Y0, POD_Y1 = 0.45, 2.25
PITCH = (-8, 90)


def barrel(b):
    prof = [(BAR_Y0, 0.0), (BAR_Y0, 0.42), (BAR_Y0 + 0.08, 0.6), (-0.8, BAR_R), (0.15, BAR_R),
            (0.15, 0.86), (0.25, 0.86), (0.25, 0.82), (0.65, 0.82), (0.65, 0.86), (0.75, 0.86), (0.75, 0.82),
            (1.15, 0.82), (1.15, 0.86), (1.25, 0.86), (1.25, 0.82), (1.65, 0.82), (1.65, 0.86), (1.75, 0.86),
            (1.85, 0.92), (BAR_Y1, 0.92), (BAR_Y1, 0.66), (1.82, 0.66), (1.82, 0.0)]
    names = ['hulldark', 'hull', 'trim', 'panel', 'hulldark', 'steel', 'hulldark', 'coil', 'hulldark', 'steel',
             'hulldark', 'coil', 'hulldark', 'steel', 'hulldark', 'coil', 'hulldark', 'steel', 'trim', 'hull',
             'hulldark', 'recess', 'recess']
    ylathe(b, prof, 32, 'hull', names=names)
    # Rear: the cap's bolt ring (less the two the beam intake's channel runs over).
    for k in range(8):
        a = math.pi / 8 + 2 * math.pi * k / 8
        x, z = 0.33 * math.cos(a), 0.33 * math.sin(a)
        if z < 0 and abs(x) < INTAKE_RAIL[1] + 0.03: continue
        K.bolt(b, (x, BAR_Y0, z), (0, -1, 0), 0.028, 0.0196)
    # Barrel bolts on the clamp rings.
    for y in (0.2, 0.7, 1.2, 1.7):
        for k in range(8):
            a = 2 * math.pi * (k + 0.5) / 8
            K.bolt(b, (0.86 * math.cos(a), y, 0.86 * math.sin(a)), (math.cos(a), 0, math.sin(a)), 0.022, 0.014)
    # Trunnion stubs (along X) with copper collars.
    for s in (-1, 1):
        xa = s * (BAR_R - 0.05)
        prof = [(0, 0), (0, 0.30), (0.25, 0.30), (0.25, 0.34), (0.4, 0.34), (0.4, 0.30), (CHEEK_X0 - BAR_R + 0.05 - 0.005, 0.30),
                (CHEEK_X0 - BAR_R + 0.05 - 0.005, 0)]
        nm = ['hulldark', 'steel', 'copperdark', 'copper', 'copperdark', 'steel', 'hulldark']
        L = prof[-1][0]
        if s < 0:
            prof = [(L - h, r) for h, r in reversed(prof)]; nm = list(reversed(nm))
            xlathe(b, prof, 24, 'steel', c=(-CHEEK_X0 + 0.005, 0, 0), names=nm)
        else:
            xlathe(b, prof, 24, 'steel', c=(xa, 0, 0), names=nm)
    # A spine on top and a keel under the rear body (sensor housings).
    oblk(b, None, (-0.18, -0.85, 0.74), (0.18, 0.1, 0.9), 'hull', 0.05, 'panel')
    oblk(b, None, (-0.1, -0.7, 0.88), (0.1, -0.1, 0.93), 'hulldark', 0.02, special=[((0, 0, 1), 'vent')])


# The beam intake: where the beam line (up the stack axis to the pivot) meets the head. In the pitch frame that line
# comes in towards the pivot from the direction (0, -sin p, -cos p): straight up into the belly at pitch 0, into the
# middle of the back cap at pitch 90. So the intake is a glowing channel along the barrel's lower-rear outline (its
# bottom line, in the plane x = 0) from in front of the pitch -8 entry point, round the back taper, up the back cap
# to just past its centre, between two raised rails with dark inner walls.
INTAKE_PATH = [(0.42, -BAR_R), (-0.8, -BAR_R), (BAR_Y0 + 0.08, -0.6), (BAR_Y0, -0.42), (BAR_Y0, 0.16)]
INTAKE_HW = 0.12                       # the glowing channel's half width
INTAKE_RAIL = (INTAKE_HW, 0.22)        # the rails' inner and outer x
INTAKE_RAIL_UP = 0.09                  # how far the rails stand out of the barrel


def intake_line():
    """The channel's centre line (pitch frame, x = 0) and the outward normal at each point."""
    P = [Vector((0, y, z)) for y, z in INTAKE_PATH]
    segn = []
    for i in range(len(P) - 1):
        d = (P[i + 1] - P[i]).normalized()
        segn.append(Vector((0, -d.z, d.y)))              # d turned +90 deg in the YZ plane: away from the barrel
    N = [segn[0]] + [(segn[i - 1] + segn[i]).normalized() for i in range(1, len(segn))] + [segn[-1]]
    return P, N


def intake(b, g):
    P, N = intake_line()
    X = Vector((1, 0, 0))
    # The glowing floor: a strip 6 mm proud of the barrel's facets.
    for i in range(len(P) - 1):
        a, c = P[i] + N[i] * 0.006, P[i + 1] + N[i + 1] * 0.006
        q = [a - X * INTAKE_HW, a + X * INTAKE_HW, c + X * INTAKE_HW, c - X * INTAKE_HW]
        F(g, q, 'emit', (N[i] + N[i + 1]) / 2)
    # The rails (sunk 5 cm into the barrel), dark walls facing the channel.
    x0, x1 = INTAKE_RAIL; xc, hw = (x0 + x1) / 2, (x1 - x0) / 2
    lo, hi = -0.05, INTAKE_RAIL_UP
    for s in (-1, 1):
        pts = [p + X * s * xc + n * (lo + hi) / 2 for p, n in zip(P, N)]
        pts = [pts[0] - (P[1] - P[0]).normalized() * 0.06] + pts[1:-1] + [pts[-1] + (P[-1] - P[-2]).normalized() * 0.06]
        def nf(n, c, s=s):
            if n.x * s < -0.6: return 'recess'
            if n.x * s > 0.6: return 'hulldark'
            return 'trim'
        sweep(b, pts, X, [hw] * len(pts), [(hi - lo) / 2] * len(pts), nf)


def pods(b, g):
    for k in range(4):
        a = math.radians(45 + 90 * k)
        cx, cz = POD_D * math.cos(a), POD_D * math.sin(a)
        prof = [(POD_Y0, 0.0), (POD_Y0, 0.13), (POD_Y0 + 0.1, POD_R), (0.72, POD_R), (0.72, 0.235), (0.8, 0.235),
                (0.8, 0.22), (1.3, 0.22), (1.3, 0.235), (1.38, 0.235), (1.38, 0.22), (1.82, 0.22), (1.82, 0.235),
                (1.9, 0.235), (1.9, POD_R), (2.1, POD_R), (POD_Y1, 0.165), (POD_Y1, 0.115), (POD_Y1 - 0.08, 0.115),
                (POD_Y1 - 0.08, 0.0)]
        names = ['hulldark', 'trim', 'hull', 'hulldark', 'steel', 'hulldark', 'coil', 'hulldark', 'steel', 'hulldark',
                 'coil', 'hulldark', 'steel', 'hulldark', 'hull', 'trim', 'hulldark', 'recess', 'recess']
        ylathe(b, prof, 16, 'hull', cx=cx, cz=cz, names=names)
        # Mounting saddles to the barrel's clamp rings (radial blocks).
        rad = Vector((math.cos(a), 0, math.sin(a)))
        for y0, y1 in ((0.65, 0.75), (1.65, 1.75)):
            M = Matrix.Rotation(-(a - math.pi / 2), 4, 'Y')       # local +Z -> rad
            oblk(b, M, (-0.09, y0 - 0.01, 0.84), (0.09, y1 + 0.01, POD_D - 0.15), 'hulldark', 0.02)
        # Glow: a band round the pod and the tip's lens.
        ylathe(g, [(1.98, POD_R - 0.01), (1.98, POD_R + 0.008), (2.05, POD_R + 0.008), (2.05, POD_R - 0.01)], 16, 'glow',
               cx=cx, cz=cz)
        ylathe(g, [(POD_Y1 - 0.075, 0.12), (POD_Y1 - 0.02, 0.1), (POD_Y1 + 0.02, 0.0)], 16, 'emit', cx=cx, cz=cz)


def emitter(g):
    ylathe(g, [(1.825, 0.67), (1.835, 0.6), (1.87, 0.25), (LENS_TIP, 0.0)], 32, 'emit', names=['emit', 'lens', 'emit'])
    ylathe(g, [(1.95, 0.663), (1.95, 0.68), (1.985, 0.68), (1.985, 0.663), (1.95, 0.663)], 32, 'glow')


def yoke(b):
    S.turntable(b)
    for s in (-1, 1):
        S.cheek(b, CHEEK_X0, CHEEK_X1, PIVOT_Z + 0.55, 0.6, 0.5, PIVOT_Z, 0.42, s)
        S.cheek_plate(b, CHEEK_X1, s, TT_PLATE[0], TT_PLATE[1], 0.86)


TT_PLATE = (1.52, 1.90)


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


def beam_checks(bb, yb, bg, hb, eg, cg):
    """The beam's path: the line from the origin up the axis to the pivot must miss everything that is not the head
    at every yaw (rays at the axis and 10 cm round it; turning the rays = turning the yoke), and at every pitch the
    line, coming in from below, must meet the head first at the intake's glowing floor."""
    from mathutils.bvhtree import BVHTree
    static = [BVHTree.FromBMesh(bb.bm), BVHTree.FromBMesh(bg.bm)]
    yoke_t = BVHTree.FromBMesh(yb.bm)
    hits = 0
    for yaw in range(0, 360, 10):
        for k in range(9):
            if k == 8: off = Vector((0, 0, 0))
            else:
                a = math.radians(45 * k + yaw); off = Vector((0.10 * math.cos(a), 0.10 * math.sin(a), 0))
            for t in static + [yoke_t]:
                loc, *_ = t.ray_cast(off + Vector((0, 0, -0.01)), Vector((0, 0, 1)), PIVOT_Z + 0.01)
                if loc is not None: hits += 1
    print(f'{PART}: beam path origin -> pivot: {hits} hits on non-head geometry (should be 0)')
    head_t, glow_t = BVHTree.FromBMesh(hb.bm), [BVHTree.FromBMesh(eg.bm), BVHTree.FromBMesh(cg.bm)]
    bad = []
    for deg in range(PITCH[0], PITCH[1] + 1, 2):
        d = rot_x(Vector((0, 0, -1)), -deg)                # world down, in the pitch frame
        o = d * 3.0
        dh = head_t.ray_cast(o, -d, 3.0)[3]
        dg = min((x for x in (t.ray_cast(o, -d, 3.0)[3] for t in glow_t) if x is not None), default=None)
        if dg is None or (dh is not None and dh < dg): bad.append(deg)
        if deg in (-8, 0, 46, 90): print(f'  pitch {deg}: the beam line meets the intake glow {3 - dg:.3f} m from the pivot')
    print(f'{PART}: pitches where the beam line meets bare hull before the intake glow: {bad or "none"}')


def count_magenta(folder, names):
    total = 0
    for n in names:
        img = bpy.data.images.load(os.path.join(folder, n))
        import numpy as np
        px = np.array(img.pixels[:]).reshape(-1, 4)
        mag = int(((px[:, 0] > 0.6) & (px[:, 1] < 0.25) & (px[:, 2] > 0.6)).sum())
        total += mag
        print(f'Back-face check {n}: {mag} magenta pixels')
    print(f'Back-face check (extra views) total: {total} magenta pixels')


def beam_rod(name, p0, p1, mat, r=0.035):
    """Preview only (made after the export): a thin glowing rod from p0 to p1."""
    import bmesh
    p0, p1 = Vector(p0), Vector(p1); d = p1 - p0
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=r, radius2=r, depth=d.length)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    ob.matrix_world = Matrix.Translation((p0 + p1) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    return ob


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    S.setup()
    tex, nrm, glow = S.texture(PART, out, S.plate_spec(CODE, NAME, (0.86, 0.38)), seed=21)
    mat = K.material(PART, tex, nrm, glow, S.GREEN)
    model = mulib.root('model')
    bb = mulib.Builder(); S.drum(bb); S.drum_plate(bb, (0.86, 0.38), (0.31, 0.69))
    yb = mulib.Builder(); yoke(yb)
    hb = mulib.Builder(); barrel(hb)
    cg = mulib.Builder(); pods(hb, cg)
    eg = mulib.Builder(); emitter(eg); intake(hb, eg)
    bg = mulib.Builder(); S.drum_glow(bg)
    hverts = [v.co.copy() for bld in (hb, cg, eg) for v in bld.bm.verts]
    # Clearance over the pitch range, and sideways against the cheeks (leaving out the trunnion stubs).
    worst = (9, None)
    for deg in range(PITCH[0], PITCH[1] + 1, 2):
        for co in hverts:
            w = rot_x(co, deg); w.z += PIVOT_Z
            d = w.z - floor_at(w)
            if d < worst[0]: worst = (d, deg, tuple(round(c, 2) for c in co))
    side = max(abs(c.x) for c in hverts if not (abs(c.y) < 0.36 and abs(c.z) < 0.36))
    print(f'{PART}: clearance over pitch {PITCH}: {worst[0] * 100:.1f} cm at {worst[1]} deg (vertex {worst[2]}); '
          f'head half width {side:.3f} m vs cheeks at {CHEEK_X0}; head y {min(c.y for c in hverts):.2f}..'
          f'{max(c.y for c in hverts):.2f}, z {min(c.z for c in hverts):.2f}..{max(c.z for c in hverts):.2f} (pitch frame)')
    beam_checks(bb, yb, bg, hb, eg, cg)
    base = K.mesh('drum', bb, mat, model)
    bge = mulib.empty('base', model, (0, 0, 0))
    base_glow = K.mesh('baseGlow', bg, mat, bge)
    yaw = mulib.empty('yawTransform', model, (0, 0, 0))
    yo = K.mesh('yoke', yb, mat, yaw)
    pitch = mulib.empty('pitchTransform', yaw, (0, 0, PIVOT_Z))
    ho = K.mesh('head', hb, mat, pitch)
    ce = mulib.empty('coils', pitch, (0, 0, 0)); co_ = K.mesh('coilGlow', cg, mat, ce)
    ee = mulib.empty('emitter', pitch, (0, 0, 0)); eo = K.mesh('emitterGlow', eg, mat, ee)
    mulib.empty('fireTransform', pitch, (0, BAR_Y1 + 0.05, 0))
    obs = [base, base_glow, yo, ho, co_, eo]
    print(f'  names: base mesh "{base.name}", base glow empty "{bge.name}"')
    K.report(PART, obs)
    # Colliders: the drum (static); the turntable and a box round each cheek (turn); the head's hull (tilts).
    S.base_collider(model)
    S.turntable_collider(yaw)
    for s in (-1, 1):
        x0, x1 = sorted((s * CHEEK_X0, s * (CHEEK_X1 + 0.15)))
        mulib.box_collider(yaw, (x0, -0.6, S.TT_TOP), (x1, 0.6, PIVOT_Z + 0.55), 'collider')
    mulib.hull_collider(pitch, [c for c in hverts if abs(c.x) <= 1.1])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        def pose(p):
            def f(): pitch.rotation_euler = (math.radians(p), 0, 0); yaw.rotation_euler = (0, 0, 0)
            return f
        views = [('ta-three-quarter.png', (9.0, 10.5, 5.8), (0, 0.6, 2.0), True),
                 ('ta-side.png', (14.0, 0.5, 2.2), (0, 0.5, 2.0), True),
                 ('ta-front.png', (2.5, 13.5, 3.5), (0, 0, 2.0), True),
                 ('ta-rear-plate.png', (-4.5, -11.5, 4.0), (0, 0, 1.6), True),
                 ('ta-top.png', (2.0, -6.0, 14.0), (0, 0.3, 1.5), True),
                 ('ta-off.png', (9.0, 10.5, 5.8), (0, 0.6, 2.0), False)]
        K.previews(o['preview'], mat, glow, S.GREEN, views, strength=3.0)
        # Posed: pitched up 45 and 90 degrees, yawed.
        nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
        def posed(p, y):
            def f():
                pitch.rotation_euler = (math.radians(p), 0, 0); yaw.rotation_euler = (0, 0, math.radians(y))
                bsdf.inputs['Emission Strength'].default_value = 3.0
            return f
        mulib.render_previews(o['preview'], [
            ('ta-pitch45.png', (9.0, 10.5, 6.0), posed(45, 30), (0, 0.5, 2.8)),
            ('ta-pitch90.png', (10.0, 6.5, 5.0), posed(90, 0), (0, 0, 2.8)),
            ('ta-pitch-10.png', (11.0, 4.5, 2.5), posed(-8, 0), (0, 0.5, 2.0)),
            # The beam intake: from straight below, from below at an angle, the head's belly and back.
            ('ta-below.png', (0.6, -1.2, -12.0), posed(0, 0), (0, 0, 1.0)),
            ('ta-hole.png', (7.5, -8.0, -4.5), posed(0, 0), (0, 0, 0.6)),
            ('ta-belly.png', (5.5, -6.5, -1.0), posed(0, 0), (0, -0.2, 1.9)),
            ('ta-belly-pitch45.png', (6.0, -7.0, 0.5), posed(45, 0), (0, -0.4, 2.0)),
            ('ta-back-pitch90.png', (6.0, -6.5, 0.0), posed(90, 0), (0, 0, 1.7)),
        ])
        count_magenta(o['preview'], ['ta-below.png', 'ta-hole.png', 'ta-belly.png', 'ta-belly-pitch45.png',
                                     'ta-back-pitch90.png', 'ta-pitch45.png', 'ta-pitch90.png', 'ta-pitch-10.png'])
        # The intended beam line (preview-only rods, never exported): origin -> pivot -> fireTransform -> 6 m on.
        bm_ = bpy.data.materials.new('beamPreview'); bm_.use_nodes = True
        bn = bm_.node_tree.nodes['Principled BSDF']
        bn.inputs['Base Color'].default_value = (0.6, 1.0, 1.0, 1)
        bn.inputs['Emission Color'].default_value = (0.6, 1.0, 1.0, 1); bn.inputs['Emission Strength'].default_value = 25
        fire = bpy.data.objects['fireTransform']
        rods = []
        def beam(p, yw=0):
            def f():
                for r in rods: bpy.data.objects.remove(r)
                rods.clear()
                pitch.rotation_euler = (math.radians(p), 0, 0); yaw.rotation_euler = (0, 0, math.radians(yw))
                bsdf.inputs['Emission Strength'].default_value = 3.0
                bpy.context.view_layer.update()
                pv = pitch.matrix_world.translation.copy(); fp = fire.matrix_world.translation.copy()
                fd = (fire.matrix_world.to_3x3() @ Vector((0, 1, 0))).normalized()
                rods.extend([beam_rod('beamA', (0, 0, 0), pv, bm_), beam_rod('beamB', pv, fp, bm_),
                             beam_rod('beamC', fp, fp + fd * 6.0, bm_)])
            return f
        mulib.render_previews(o['preview'], [
            ('ta-beam-p0.png', (11.0, -6.0, 4.0), beam(0), (0, 0.8, 2.0)),
            ('ta-beam-p0-below.png', (8.0, -7.5, -3.0), beam(0), (0, 0.3, 1.2)),
            ('ta-beam-p45.png', (11.0, -6.0, 4.0), beam(45), (0, 0.8, 2.6)),
            ('ta-beam-p45-below.png', (8.0, -7.5, -3.0), beam(45), (0, 0.3, 1.5)),
            ('ta-beam-p90.png', (11.0, -6.0, 4.0), beam(90), (0, 0, 3.0)),
            ('ta-beam-p90-below.png', (8.0, -7.5, -3.0), beam(90), (0, 0, 1.5)),
        ])

main()
