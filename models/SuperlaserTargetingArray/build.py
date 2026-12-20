"""TB-T Targeting Array: the superlaser's aimable beam-shaft end. A BDArmory turret that sits on the end of a 3.75 m
tributary beam shaft and sends the beam out wherever it aims.

A 3.75 m round base drum, 1.0 m tall (bottom flange, a panelled wall with twelve ribs, vent grilles and hazard
bands, a stencilled TB-T plate on its -Y bay), with a 2.4 m opening in its middle where the beam comes up: its
floor (z = 0.25) is an annulus round a 1.8 m beam intake hole straight through to the bottom face (glowing
rings round the opening's rim, in a groove round the hole's rim and round the hole's wall). The beam rises up the
axis from the bottom node to the pitch pivot, then leaves along fireTransform. On it a turntable carrying
two heavy armoured cheeks with bearing hubs, and between them, on trunnions, the targeting head: a central emitter
barrel (1.6 m across, 3.05 m long) with three copper winding packs between steel clamp rings and a flared emitter
collar, ringed by four targeting coil pods (0.4 m, on the diagonals, strapped to the barrel) with copper windings, a
glowing band and a glowing tip each. The barrel is hollow so the beam can be seen going through it: a 0.94 m bore
(dark liner, three glowing guide rings) from the pivot forward and out through the open mouth, ringed by an annular
emitter on the mouth's floor; and a 0.92 m wide slot through the belly and out of the back: every point within 0.46 m
of the fan of beam lines the axis sweeps through in the head's frame over the pitch range -8..90, so its side walls
are flat but its roof behind the pivot is a half cylinder round the barrel's axis, it is spherical round the pivot
(blending into the bore) and rounded at the front of the belly opening; its lips where it leaves the belly, the
copper pack and the back taper are bevelled. Lined dark, with a glowing rim (a strip along each lip's bevel), a
glowing arc on each side wall round the bend and two glowing guide frames round the channel behind the pivot. The beam comes up through the drum's hole, in through the slot (from below at
pitch 0, from behind at 90), turns at the pivot and leaves along the bore; the build checks that a 0.7 m bundle of
rays along that path hits nothing at every pitch.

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
- Glow groups (empties with their meshes under them): "emitter" (the annular emitter and mouth ring, the slot's rim,
  the guide frames and the bore's guide rings) and
  "coils" (the pods' bands and tips),
  children of pitchTransform; "base" (the rings round the opening and the intake hole), a child of the model root.
Colliders: sector hulls round the hole (the drum) and the turntable's ring, so the axis stays clear; boxes round the
cheeks; four hulls round the head's hollow (above the bore, each side of the slot, under the bore in front of it).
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
POD_D, POD_R = 1.08, 0.20              # the pods' distance from the barrel's axis and their radius
POD_Y0, POD_Y1 = 0.45, 2.25
PITCH = (-8, 90)
BEAM_R = 0.35                          # the beam clearance radius the checks ask for
BEAM_ROD_R = 0.32                      # previews: the beam drawn ~0.65 m wide


def barrel(sb, b):
    """The barrel's solid (sb: carved by the bore and the slot afterwards) and the pieces on it (b)."""
    prof = [(BAR_Y0, 0.0), (BAR_Y0, 0.42), (BAR_Y0 + 0.08, 0.6), (-0.8, BAR_R), (0.15, BAR_R),
            (0.15, 0.86), (0.25, 0.86), (0.25, 0.82), (0.65, 0.82), (0.65, 0.86), (0.75, 0.86), (0.75, 0.82),
            (1.15, 0.82), (1.15, 0.86), (1.25, 0.86), (1.25, 0.82), (1.65, 0.82), (1.65, 0.86), (1.75, 0.86),
            (1.85, 0.92), (BAR_Y1, 0.92), (BAR_Y1, 0.66), (MOUTH_Y, 0.66), (MOUTH_Y, 0.0)]
    names = ['hulldark', 'hull', 'trim', 'panel', 'hulldark', 'steel', 'hulldark', 'coil', 'hulldark', 'steel',
             'hulldark', 'coil', 'hulldark', 'steel', 'hulldark', 'coil', 'hulldark', 'steel', 'trim', 'hull',
             'hulldark', 'recess', 'recess']
    ylathe(sb, prof, 32, 'hull', names=names)
    # Barrel bolts on the clamp rings (less those the slot cuts away).
    for y in (0.2, 0.7, 1.2, 1.7):
        for k in range(8):
            a = 2 * math.pi * (k + 0.5) / 8
            p = Vector((0.86 * math.cos(a), y, 0.86 * math.sin(a)))
            if in_slot(p, 0.05): continue
            K.bolt(b, p, (math.cos(a), 0, math.sin(a)), 0.022, 0.014)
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
    # A spine on top of the rear body (a sensor housing).
    oblk(b, None, (-0.18, -0.85, 0.74), (0.18, 0.1, 0.9), 'hull', 0.05, 'panel')
    oblk(b, None, (-0.1, -0.7, 0.88), (0.1, -0.1, 0.93), 'hulldark', 0.02, special=[((0, 0, 1), 'vent')])


# The beam's way through the head. In the pitch frame the beam line up the stack axis comes in towards the pivot from
# the direction d(p) = (0, -sin p, -cos p): straight up into the belly at pitch 0, along the barrel from behind at 90,
# a little from the front at -8. So the head is hollow:
# - a bore (BORE_R) from the pivot forward and out through the mouth;
# - the slot: every point within SLOT_R of the fan of beam lines (the rays d(p) from the pivot, p over the pitch
#   range): the convex hull of spheres of radius SLOT_R at the pivot and far out along the fan. Its side walls are
#   flat (|x| = SLOT_R) where they face the fan; everywhere else it is round: behind the pivot the channel's roof is a
#   half cylinder round the barrel's own axis (the p = 90 line), so it follows the barrel; round the pivot a sphere
#   blending into the bore; at the front of the belly opening a half cylinder round the p = -8 line;
# - a flare under it (the hull of spheres of SLOT_R along z = FLARE_Z0 and SLOT_R + FLARE_GROW along z = -1.0, from
#   the front of the belly opening to behind the back), which bevels the opening's lips where it leaves the belly, the
#   copper pack and the back taper, so the opening reads machined and rounded rather than a cut box.
BORE_R = 0.47                          # the bore (apothem)
SLOT_R = 0.46                          # the slot's radius round the beam fan (its half width)
SLOT_HW = SLOT_R
FLARE_Z0, FLARE_GROW = -0.5, 0.14      # where the lips' bevel starts (pitch frame z) and how much wider it is at z = -1
MOUTH_Y = 1.82                         # the mouth's floor: the annular emitter sits on it, round the bore
CUT_PLANES = []                        # [(normal, d)] per cutter hull: inside where n.p <= d for all


def sphere_pts(c, r, nlat=8, nlon=16):
    """A faceted sphere's points, its poles along X (so hulls of them have flat faces at x = +-r)."""
    c = Vector(c); pts = [c + Vector((r, 0, 0)), c - Vector((r, 0, 0))]
    for i in range(1, nlat):
        th = math.pi * i / nlat
        for j in range(nlon):
            ph = 2 * math.pi * j / nlon
            pts.append(c + Vector((r * math.cos(th), r * math.sin(th) * math.cos(ph), r * math.sin(th) * math.sin(ph))))
    return pts


def hull_cutter(pts, name='hulldark'):
    """A convex hull of the points as a cutter (coplanar triangles merged, faces mapped with ammokit.F); its planes are
    added to CUT_PLANES."""
    import bmesh
    bm = bmesh.new()
    for p in pts: bm.verts.new(p)
    res = bmesh.ops.convex_hull(bm, input=list(bm.verts))
    drop = list({v for v in res['geom_interior'] + res['geom_unused'] if isinstance(v, bmesh.types.BMVert)})
    if drop: bmesh.ops.delete(bm, geom=drop, context='VERTS')
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.2), verts=list(bm.verts), edges=list(bm.edges))
    c = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
    out = mulib.Builder(); planes = []
    for f in bm.faces:
        f.normal_update()
        pts_ = [v.co.copy() for v in f.verts]
        n = f.normal.copy()
        if n.dot(f.calc_center_median() - c) < 0: n = -n
        planes.append((n, n.dot(pts_[0])))
        K.poly(out, pts_, name, n) if len(pts_) > 4 else F(out, pts_, name, n)
    bm.free()
    CUT_PLANES.append(planes)
    return out


def fan_dir(p_deg):
    p = math.radians(p_deg)
    return Vector((0, -math.sin(p), -math.cos(p)))


def cutters():
    """The bore, the slot and its lip bevel as closed solids (their faces become the hollow's walls: a dark liner)."""
    CUT_PLANES.clear()
    bore = mulib.Builder()
    ylathe(bore, [(-0.02, 0.0), (-0.02, BORE_R), (BAR_Y1 + 0.3, BORE_R), (BAR_Y1 + 0.3, 0.0)], 32, 'hulldark',
           names=['hulldark', 'hulldark', 'hulldark'])
    pts = sphere_pts((0, 0, 0), SLOT_R)
    for i in range(13):
        pts += sphere_pts(fan_dir(PITCH[0] + (PITCH[1] - PITCH[0]) * i / 12) * 2.4, SLOT_R)
    slot = hull_cutter(pts)
    t0 = math.tan(math.radians(-PITCH[0]))                # the front of the fan, where it crosses z = FLARE_Z0, -1
    pts = []
    for y in (-FLARE_Z0 * t0, -1.25): pts += sphere_pts((0, y, FLARE_Z0), SLOT_R)
    for y in (1.0 * t0, -1.25): pts += sphere_pts((0, y, -1.0), SLOT_R + FLARE_GROW)
    flare = hull_cutter(pts)
    return [bore, slot, flare]


def in_slot(p, margin=0.0):
    """Is the point p (pitch frame) within `margin` of the slot or its bevel (or inside them)?"""
    return any(all(n.dot(p) <= d + margin for n, d in planes) for planes in CUT_PLANES)


def carve(sb, cuts, into):
    """Subtract the cutters from the solid sb (Blender's exact boolean, UVs carried over) and add the result to the
    builder `into` (its faces unwelded again, as every other piece)."""
    import bmesh
    def obj(name, bld):
        bmesh.ops.remove_doubles(bld.bm, verts=bld.bm.verts, dist=1e-5)
        me = bpy.data.meshes.new(name); bld.bm.to_mesh(me)
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        return ob
    target = obj('carveTarget', sb)
    cobs = [obj(f'carveCut{i}', c) for i, c in enumerate(cuts)]
    for i, c in enumerate(cobs):
        m = target.modifiers.new(f'cut{i}', 'BOOLEAN')
        m.operation = 'DIFFERENCE'; m.solver = 'EXACT'; m.object = c
    deps = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(target.evaluated_get(deps))
    tmp = bmesh.new(); tmp.from_mesh(me)
    bmesh.ops.dissolve_degenerate(tmp, dist=1e-5, edges=list(tmp.edges))    # zero-area slivers where cuts meet
    bmesh.ops.split_edges(tmp, edges=list(tmp.edges))
    uv_src = tmp.loops.layers.uv['UV']
    vmap = {}
    for f in tmp.faces:
        vs = []
        for v in f.verts:
            if v not in vmap: vmap[v] = into.v(v.co)
            vs.append(vmap[v])
        nf = into.bm.faces.new(vs); nf.smooth = False
        for l0, l1 in zip(f.loops, nf.loops): l1[into.uv].uv = l0[uv_src].uv
        nf.normal_update()
    tmp.free()
    for ob in [target] + cobs:
        me_ = ob.data; bpy.data.objects.remove(ob); bpy.data.meshes.remove(me_)
    bpy.data.meshes.remove(me)


def head_glow(g, cuts):
    """The "emitter" glow group's pieces in the hollow, laid 5 mm off the walls as built (found by casting rays at the
    cutters from outside: the first hit is the hollow's wall): the slot's glowing rim (a strip along each lip's bevel,
    from the back taper to the front of the belly opening), an arc on each flat side wall round the bend, two guide
    frames round the channel behind the pivot (round its roof and down both walls) and three guide rings in the bore."""
    from mathutils.bvhtree import BVHTree
    trees = [BVHTree.FromBMesh(c.bm) for c in cuts]
    def wall(o, d):
        """The hollow's wall met coming in from o along d, 5 mm into the hollow."""
        best = None
        for t in trees:
            hit = t.ray_cast(o, d, 10.0)
            if hit[0] is not None and (best is None or hit[3] < best[3]): best = hit
        return best[0] + d * 0.005
    def strip(rays_a, rays_b, name):
        """A strip between the two rows of hits, with skirts down into the wall all round its edge (so no gap under it
        shows its back at grazing angles)."""
        A = [wall(o, d) for o, d in rays_a]; B = [wall(o, d) for o, d in rays_b]
        A0 = [p - d * 0.008 for p, (o, d) in zip(A, rays_a)]; B0 = [p - d * 0.008 for p, (o, d) in zip(B, rays_b)]
        for i in range(len(A) - 1):
            q = [A[i], A[i + 1], B[i + 1], B[i]]
            F(g, q, name, (rays_a[i][1] + rays_a[i + 1][1]) / 2)
            m = (A[i] + A[i + 1] - B[i] - B[i + 1]) / 2
            F(g, [A[i], A[i + 1], A0[i + 1], A0[i]], name, m)
            F(g, [B[i], B[i + 1], B0[i + 1], B0[i]], name, -m)
        for i, j in ((0, 1), (-1, -2)):
            F(g, [A[i], B[i], B0[i], A0[i]], name, (A[i] + B[i]) - (A[j] + B[j]))
    X = Vector((1, 0, 0))
    for s in (-1, 1):
        # The rim: along the bevel of each lip, 3 cm wide.
        ys = [-0.75 + 0.78 * i / 16 for i in range(17)]
        strip([(Vector((s * 3, y, -0.535)), -s * X) for y in ys], [(Vector((s * 3, y, -0.565)), -s * X) for y in ys], 'emit')
        # An arc on the flat wall round the bend (polar radius 0.38..0.43 from the pivot, over the fan).
        ps = [PITCH[0] + (PITCH[1] - PITCH[0]) * i / 14 for i in range(15)]
        strip([(fan_dir(p) * 0.38 + s * 3 * X, -s * X) for p in ps], [(fan_dir(p) * 0.43 + s * 3 * X, -s * X) for p in ps],
              'glow')
    for y0 in (-0.50, -0.72):                           # guide frames: round the roof, down the walls
        def ray(a, y):
            if a <= math.pi:                             # the roof: in from above, towards the axis
                d = -Vector((math.cos(a), 0, math.sin(a)))
                return Vector((0, y, 0)) - d * 3, d
            z = -0.42 * (a - math.pi) / (0.5 * math.pi)  # the walls: in from the side
            sx = -1 if a < 1.5 * math.pi else 1
            return Vector((sx * 3, y, z)), -sx * X
        angs = [math.pi * i / 16 for i in range(17)]
        for side in (0, 1):                              # both walls, from the roof's ends down to z = -0.42
            k = [math.pi + 0.5 * math.pi * j / 4 for j in range(5)] if side == 0 else \
                [2 * math.pi - 0.5 * math.pi * j / 4 for j in range(5)]
            def wray(a, y, side=side):
                z = -0.42 * abs(a - (math.pi if side == 0 else 2 * math.pi)) / (0.5 * math.pi)
                sx = -1 if side == 0 else 1
                return Vector((sx * 3, y, z)), -sx * X
            strip([wray(a, y0) for a in k], [wray(a, y0 + 0.04) for a in k], 'glow')
        strip([ray(a, y0) for a in angs], [ray(a, y0 + 0.04) for a in angs], 'glow')
    for y0 in (0.75, 1.15, 1.55):                       # guide rings in the bore (facing the axis)
        ylathe(g, [(y0 + 0.05, BORE_R + 0.003), (y0 + 0.05, BORE_R - 0.006), (y0, BORE_R - 0.006), (y0, BORE_R + 0.003)],
               32, 'glow')                       # with front and back lips sunk into the wall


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
    """The annular emitter round the open mouth (on the mouth's floor, round the bore) and the ring in the mouth's wall."""
    ylathe(g, [(MOUTH_Y + 0.005, 0.655), (MOUTH_Y + 0.015, 0.60), (MOUTH_Y + 0.045, 0.53), (MOUTH_Y + 0.045, BORE_R + 0.012),
               (MOUTH_Y + 0.005, BORE_R + 0.012)], 32, 'emit', names=['emit', 'lens', 'emit', 'emit'])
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


def beam_checks(bb, yb, bg, head_bms):
    """The beam's path, as a bundle of rays (the line itself and 8 rays round it at BEAM_R, 8 at BEAM_R / 2): up the
    axis from the bottom node to the pivot, then from the pivot along the head's forward to fireTransform. At pitches
    across the turret's range, count the rays' hits on the head (its mesh and glow meshes, in the pitch frame), the yoke
    (turntable and cheeks) and the base drum (and its glow); yaw turns the bundle round the axis against the drum."""
    from mathutils.bvhtree import BVHTree
    world = {'base': [BVHTree.FromBMesh(bb.bm), BVHTree.FromBMesh(bg.bm)], 'yoke': [BVHTree.FromBMesh(yb.bm)]}
    head = [BVHTree.FromBMesh(m) for m in head_bms]
    def ring(r, n=8):
        return [(r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n)) for k in range(n)]
    offs = [(0.0, 0.0)] + ring(BEAM_R) + ring(BEAM_R / 2)
    pv = Vector((0, 0, PIVOT_Z))
    def hits(trees, o, d, L):
        return sum(1 for t in trees if t.ray_cast(o, d, L)[0] is not None)
    print(f'{PART}: beam clearance (rays at 0, {BEAM_R / 2:.3f} and {BEAM_R:.2f} m round the beam line; '
          f'hits on head / yoke / base):')
    total = 0
    for deg in sorted(set(list(range(PITCH[0], PITCH[1] + 1, 2)) + [PITCH[1]])):
        nh = ny = nb = 0
        for yaw in range(0, 360, 30):
            for ox, oy in offs:
                ca, sa = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
                o = Vector((ox * ca - oy * sa, ox * sa + oy * ca, -0.01))
                # Up the axis (world): the base turns against it with yaw; head and yoke are fixed to the bundle's yaw.
                nb += hits(world['base'], o, Vector((0, 0, 1)), PIVOT_Z + 0.01)
                if yaw == 0:
                    ny += hits(world['yoke'], o, Vector((0, 0, 1)), PIVOT_Z + 0.01)
                    oh = rot_x(o - pv, -deg)                 # into the pitch frame
                    nh += hits(head, oh, rot_x(Vector((0, 0, 1)), -deg), PIVOT_Z + 0.01)
                    # Pivot -> fireTransform along the head's forward (pitch frame +Y), offsets across it.
                    o2 = Vector((ox, 0.0, oy))
                    nh += hits(head, o2, Vector((0, 1, 0)), BAR_Y1 + 0.05)
                    w0 = rot_x(o2, deg) + pv; wd = rot_x(Vector((0, 1, 0)), deg)
                    ny += hits(world['yoke'], w0, wd, BAR_Y1 + 0.05)
                    nb += hits(world['base'], w0, wd, BAR_Y1 + 0.05)
        total += nh + ny + nb
        if deg in (PITCH[0], 0, 16, 30, 46, 60, 76, PITCH[1]) or nh + ny + nb:
            print(f'  pitch {deg:3d}: head {nh}, yoke {ny}, base {nb}')
    print(f'{PART}: beam clearance total over pitch {PITCH[0]}..{PITCH[1]} (every 2 deg): {total} hits (should be 0)')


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
    mat = K.material(PART, tex, nrm, glow, S.GLOW)
    model = mulib.root('model')
    bb = mulib.Builder(); S.drum(bb); S.drum_plate(bb, (0.86, 0.38), (0.31, 0.69))
    yb = mulib.Builder(); yoke(yb)
    cuts = cutters()
    eg = mulib.Builder(); emitter(eg); head_glow(eg, cuts)
    hb = mulib.Builder(); sb = mulib.Builder(); barrel(sb, hb)
    carve(sb, cuts, hb)
    cg = mulib.Builder(); pods(hb, cg)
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
    beam_checks(bb, yb, bg, [hb.bm, eg.bm, cg.bm])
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
    # The head: convex hulls round the hollow (above the bore, each side of the slot, under the bore in front of
    # the slot), so the bore and the slot stay open.
    for sel in (lambda c: c.z >= BORE_R, lambda c: c.x >= SLOT_HW, lambda c: c.x <= -SLOT_HW,
                lambda c: c.z <= -BORE_R + 0.001 and c.y >= 0.62 and abs(c.x) <= SLOT_HW + 0.001):
        mulib.hull_collider(pitch, [c for c in hverts if sel(c)])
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
        K.previews(o['preview'], mat, glow, S.GLOW, views, strength=3.0)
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
            # The hollow: from straight below, from below at an angle, the head's belly and back.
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
                rods.extend([beam_rod('beamA', (0, 0, 0), pv, bm_, BEAM_ROD_R), beam_rod('beamB', pv, fp, bm_, BEAM_ROD_R),
                             beam_rod('beamC', fp, fp + fd * 6.0, bm_, BEAM_ROD_R)])
            return f
        mulib.render_previews(o['preview'], [
            ('ta-beam-p0.png', (11.0, -6.0, 4.0), beam(0), (0, 0.8, 2.0)),
            ('ta-beam-p0-below.png', (8.0, -7.5, -3.0), beam(0), (0, 0.3, 1.2)),
            ('ta-beam-p45.png', (11.0, -6.0, 4.0), beam(45), (0, 0.8, 2.6)),
            ('ta-beam-p45-below.png', (8.0, -7.5, -3.0), beam(45), (0, 0.3, 1.5)),
            ('ta-beam-p90.png', (11.0, -6.0, 4.0), beam(90), (0, 0, 3.0)),
            ('ta-beam-p90-below.png', (8.0, -7.5, -3.0), beam(90), (0, 0, 1.5)),
            ('ta-beam-p90-back.png', (3.5, -9.0, 3.2), beam(90), (0, 0, 2.6)),
            ('ta-beam-p0-front.png', (3.0, 11.0, 3.4), beam(0), (0, 0, 2.6)),
            ('ta-beam-p-8-side.png', (12.0, -2.0, 2.0), beam(-8), (0, 0.6, 2.2)),
            ('ta-beam-p20-below.png', (6.0, -8.0, -2.0), beam(20, 30), (0, 0, 1.8)),
        ])
        # The hollow without the beam: the mouth and the bore, the slot from below, the channel from behind.
        for r in rods: bpy.data.objects.remove(r)
        rods.clear()
        mulib.render_previews(o['preview'], [
            ('ta-mouth.png', (1.2, 9.0, 2.9), posed(0, 0), (0, 1.5, 2.6)),
            ('ta-slot-low.png', (5.0, -2.5, 1.15), posed(0, 0), (0, -0.2, 2.0)),
            ('ta-back-channel-p30.png', (2.5, -8.0, 1.0), posed(30, 0), (0, -0.6, 2.3)),
            ('ta-mouth-below.png', (1.6, 7.5, 1.6), posed(0, 0), (0, 0.8, 2.55)),
            ('ta-mouth-close.png', (0.9, 5.0, 2.2), posed(0, 0), (0, 0.5, 2.6)),
            ('ta-belly-p30.png', (2.8, 6.5, 0.9), posed(30, 0), (0, 0.0, 2.3)),
            ('ta-belly-p60.png', (3.5, 5.5, 0.6), posed(60, 0), (0, -0.3, 2.4)),
        ])
        count_magenta(o['preview'], ['ta-mouth.png', 'ta-slot-low.png', 'ta-back-channel-p30.png', 'ta-mouth-below.png',
                                     'ta-mouth-close.png', 'ta-belly-p30.png', 'ta-belly-p60.png'])

main()
