"""TB-Y Beam Splitter: forks the superlaser's beam into two half-power beams, 45 degrees either side of its axis (a Y).

A size-3 base collar (3.75 m, like the guide coil: pale grey rim, a glowing channel packed with 36 copper winding bars in
its bottom face, round the 2.4 m beam intake) carries a faceted prism housing: a triangular block, its edges bevelled,
its corners cut back by the facets of a 16-sided column so it sits on the collar. Out of its two upper sloping faces
come the two output arms, each a 2.4 m tube with a copper winding band (a glowing slit round its middle, six dark
straps across it) and a heavy pale mouth collar whose face has a glowing groove round the flared 1.9 m bore. The arms
meet in a saddle over the top, so nothing faces straight ahead (+Y). Inside, the intake and the two bores open into a
2.6 m spherical splitting chamber, dark-lined, with a glowing band round it below the split point; hanging from its
ceiling in the crotch between the bores is the splitter prism, a glowing crystal blade (purely decorative: it stops
0.65 m above the split point, outside the beam). The bores have two glowing guide grooves each, the intake one.
The flat panels either side carry chevrons pointing up each arm and bolts; the -Y panel (KSP -Z) the stencilled
"TB-Y BEAM SPLITTER" plate.

Run with tools/model.py SuperlaserSplitter. Writes model.mu, SuperlaserSplitter.png (+_NRM, _Emissive). Uses
models/SuperlaserShaft/slkit.py (the shared kit for the beam-path superlaser parts).

Axes (Blender; KSP/Unity swaps Y and Z): the beam comes up Blender +Z (KSP +Y) from the input face at z = -0.75 (the
bottom stack node) to the split point at the origin and leaves along (-0.7071, 0, 0.7071) and (+0.7071, 0, 0.7071)
(KSP (-+0.7071, 0.7071, 0)): the fork lies in the Blender X-Z plane (KSP X-Y). The arm mouths are 2.2 m out along them
(KSP (-+1.5556, 1.5556, 0)). Nothing comes within BEAM_CLEAR of the input segment or of either output ray out to 30 m
(checked when built: beam_checks).
Transforms: "model" (root) > "SuperlaserSplitter" (the static mesh), "coil" (the glow group: an empty at the origin)
> "coilGlow" (the channel floor, the arms' slits and mouth grooves, the bore grooves, the chamber band and the prism).
Colliders: sector hulls round the intake and each arm's bore, two slabs either side of the chamber and a block in the
crotch over it, so the beam's path stays open.
Texture (1024 x 1024, slkit's atlas): v 0-0.5 swatches; v 0.5-0.75 the code plate.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserShaft'))
import bmesh
import bpy
import slkit as S
from slkit import K, mulib, D, P, radial, tangent
from ammokit import F
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

PART = 'SuperlaserSplitter'
Z0 = -0.75                      # the input face (bottom stack node)
COLLAR_TOP = Z0 + 0.47
R_IN = 1.2                      # the intake bore (apothem)
R_CH = 1.3                      # the splitting chamber
R_ARM, R_BORE = 1.2, 0.95       # the arms' body and bore (apothems)
MOUTH = 2.2                     # the arm mouths' distance from the split point
NA = 48                         # facets round the arms
L_FACE = 1.15 * math.sqrt(2)    # the housing's arm faces: |x| + z = L_FACE (perpendicular to the arms, 1.15 m out)
HY, BEV = 1.5, 0.08             # the housing's half thickness (y) and its bevel
COL_R = 1.8                     # the 16-sided column clipping the housing's corners (apothem)
ARMS = [(s, Vector((s * math.sqrt(0.5), 0, math.sqrt(0.5)))) for s in (-1, 1)]
BEAM_CLEAR = 0.6


class One:
    """Every swatch into one builder (a closed solid for the booleans; glow faces are sorted out afterwards)."""
    def __init__(self, b): self.b = b
    def __getitem__(self, name): return self.b


def lathe_solid(prof, n, M=None, rot=None):
    b = mulib.Builder()
    S.zlathe(One(b), prof, n, rot)
    if M is not None: bmesh.ops.transform(b.bm, matrix=M, verts=list(b.bm.verts))
    return b


def arm_matrix(s):
    return Matrix.Rotation(s * math.pi / 4, 4, 'Y')       # Blender +Z onto the arm's direction


def hull_solid(pts, pick):
    """A convex hull of the points, coplanar triangles merged, each face mapped on the swatch pick(normal)."""
    bm = bmesh.new()
    for p in pts: bm.verts.new(p)
    res = bmesh.ops.convex_hull(bm, input=list(bm.verts))
    drop = list({v for v in res['geom_interior'] + res['geom_unused'] if isinstance(v, bmesh.types.BMVert)})
    if drop: bmesh.ops.delete(bm, geom=drop, context='VERTS')
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.2), verts=list(bm.verts), edges=list(bm.edges))
    c = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
    out = mulib.Builder()
    for f in bm.faces:
        f.normal_update()
        ps = [v.co.copy() for v in f.verts]
        nrm = f.normal.copy()
        if nrm.dot(f.calc_center_median() - c) < 0: nrm = -nrm
        K.poly(out, ps, pick(nrm), nrm)
    bm.free()
    return out


def offset_poly(pol, d):
    """A convex anticlockwise polygon [(x, z)] moved in by d."""
    n = len(pol); lines = []
    for i in range(n):
        a, b = Vector(pol[i]), Vector(pol[(i + 1) % n])
        t = (b - a).normalized(); nn = Vector((t.y, -t.x))        # outward (anticlockwise polygon)
        lines.append((a - nn * d, t))
    out = []
    for i in range(n):
        (p, t), (q, u) = lines[i - 1], lines[i]
        den = t.x * u.y - t.y * u.x
        k = ((q.x - p.x) * u.y - (q.y - p.y) * u.x) / den
        out.append(tuple(p + t * k))
    return out


HOUSING = [(-1.85, -0.30), (1.85, -0.30), (1.85, L_FACE - 1.85), (0.12, L_FACE - 0.12), (-0.12, L_FACE - 0.12),
           (-1.85, L_FACE - 1.85)]


def housing():
    inner = offset_poly(HOUSING, BEV)
    pts = [Vector((x, y, z)) for x, z in HOUSING for y in (-HY + BEV, HY - BEV)]
    pts += [Vector((x, y, z)) for x, z in inner for y in (-HY, HY)]
    def pick(n):
        if abs(n.y) > 0.95: return 'panel'
        if abs(n.y) > 0.3: return 'trimdark'
        return 'hull'
    return hull_solid(pts, pick)


def column():
    return lathe_solid([(-0.4, 0.0, 'hull'), (-0.4, COL_R, 'hull'), (1.7, COL_R, 'hull'), (1.7, 0.0)], 16)


def collar():
    return lathe_solid([(Z0, 0.0, 'hull', 3), (Z0, 1.31, 'recess'), (Z0 + 0.045, 1.31, 'glow'), (Z0 + 0.045, 1.59, 'recess'),
                        (Z0, 1.59, 'hull', 3), (Z0, 1.80, 'trimdark', 3), (Z0 + 0.075, 1.875, 'trim', 3),
                        (Z0 + 0.40, 1.875, 'trimdark', 3), (COLLAR_TOP, 1.80, 'hull', 3), (COLLAR_TOP, 0.0)], 72)


ARM_PROFILE = [(0.40, 0.0, 'hull'), (0.40, R_ARM, 'hull', 4), (1.28, R_ARM, 'trimdark', 2), (1.32, 1.26, 'trim', 2),
               (1.42, 1.26, 'trimdark', 2), (1.45, 1.23, 'copper', 2), (1.60, 1.23, 'recess'), (1.60, 1.19, 'glow'),
               (1.66, 1.19, 'recess'), (1.66, 1.23, 'copper', 2), (1.81, 1.23, 'trimdark', 2), (1.84, 1.30, 'trimdark', 3),
               (1.88, 1.42, 'trim', 3), (2.14, 1.42, 'trimdark', 3), (MOUTH, 1.36, 'hull', 3), (MOUTH, 1.30, 'recess'),
               (2.15, 1.30, 'glow'), (2.15, 1.14, 'recess'), (MOUTH, 1.14, 'hull', 3), (MOUTH, 0.0)]


def groove(z, r, w=0.05, depth=0.035):
    """Cutter profile steps for a glowing groove sunk into a bore wall (r) from z to z + w."""
    return [(z, r, 'recess'), (z, r + depth, 'glow'), (z + w, r + depth, 'recess'), (z + w, r, 'liner', 2)]


def cutters():
    intake = lathe_solid([(-1.0, 0.0, 'liner'), (-1.0, R_IN, 'liner', 2)] + groove(-0.64, R_IN) +
                         [(0.2, R_IN, 'liner'), (0.2, 0.0)], NA)
    # The chamber: a sphere of revolution round Z, a narrow band (z -0.30..-0.22) on the glow swatch.
    zs = [R_CH * math.sin(D(a)) for a in (-90, -72, -54, -36, -18)] + [-0.30, -0.22, 0.0] + \
         [R_CH * math.sin(D(a)) for a in (18, 36, 54, 72, 90)]
    prof = []
    for z in zs:
        r = math.sqrt(max(R_CH * R_CH - z * z, 0.0))
        prof.append((z, 0.0 if abs(abs(z) - R_CH) < 1e-6 else r, 'glow' if abs(z + 0.30) < 1e-6 else 'liner'))
    chamber = lathe_solid(prof, 24)
    bores = [lathe_solid([(0.30, 0.0, 'liner'), (0.30, R_BORE, 'liner', 2)] + groove(1.25, R_BORE) + groove(1.70, R_BORE) +
                         [(2.12, R_BORE, 'trimdark', 2), (2.26, R_BORE + 0.14, 'liner'), (2.26, 0.0)], NA, arm_matrix(s))
             for s, _ in ARMS]
    return [intake, chamber] + bores


def boolean(target, ops, m, g):
    """target (a closed solid builder) combined in turn with [(operation, builder)] by Blender's exact boolean (UVs
    carried over); the result's faces are added unwelded to m, those on the glow swatch to g."""
    def obj(name, bld):
        bmesh.ops.remove_doubles(bld.bm, verts=list(bld.bm.verts), dist=1e-5)
        me = bpy.data.meshes.new(name); bld.bm.to_mesh(me)
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        return ob
    t = obj('boolTarget', target)
    others = []
    for i, (op, b) in enumerate(ops):
        c = obj(f'boolOp{i}', b); others.append(c)
        mod = t.modifiers.new(f'op{i}', 'BOOLEAN')
        mod.operation = op; mod.solver = 'EXACT'; mod.object = c
    deps = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(t.evaluated_get(deps))
    tmp = bmesh.new(); tmp.from_mesh(me)
    bmesh.ops.dissolve_degenerate(tmp, dist=1e-5, edges=list(tmp.edges))
    bmesh.ops.split_edges(tmp, edges=list(tmp.edges))
    uv = tmp.loops.layers.uv['UV']
    gr = K.REG['glow']
    for f in tmp.faces:
        c = sum((l[uv].uv for l in f.loops), Vector((0, 0))) / len(f.loops)
        into = g if (gr[0] <= c.x <= gr[2] and gr[1] <= c.y <= gr[3]) else m
        nf = into.bm.faces.new([into.v(v.co) for v in f.verts]); nf.smooth = False
        for l0, l1 in zip(f.loops, nf.loops): l1[into.uv].uv = l0[uv].uv
        nf.normal_update()
    tmp.free()
    for ob in [t] + others:
        me_ = ob.data; bpy.data.objects.remove(ob); bpy.data.meshes.remove(me_)
    bpy.data.meshes.remove(me)


def windings(bs):
    for i in range(36):
        a0 = D(10 * i + 2); a1 = D(10 * i + 8)
        S.sector(bs, 1.305, 1.595, Z0 + 0.013, Z0 + 0.05, a0, a1, bot='copper', side='copperdark', skip=('in', 'out', 'top'))


def arm_details(s):
    """Straps over the copper band and bolts round the mouth collar, built round Z and turned onto the arm."""
    b = mulib.Builder()
    for k in range(6):
        a = D(30 + 60 * k)
        S.obox(b, radial(a) * 1.245 + Vector((0, 0, 1.63)), radial(a), (0, 0, 1), 0.055, 0.19, 0.022, 'hulldark',
               ch=0.012)
    for k in range(12):
        a = D(15 + 30 * k)
        K.bolt(b, radial(a) * (1.42 * 1.0) + Vector((0, 0, 2.01)), radial(a), 0.022, 0.016)
    bmesh.ops.transform(b.bm, matrix=arm_matrix(s), verts=list(b.bm.verts))
    return b


def panels(b, chev=1, plate=True):
    """Chevrons up each arm on both flat faces (chev = -1: pointing down them instead), bolts, the code plate on -Y."""
    for sy in (-1, 1):
        w = Vector((0, sy, 0))
        for s, d in ARMS:
            for k, off in enumerate((0.0, 0.17)):
                c = Vector((s * 0.72, sy * HY, 0.10)) + d * off
                S.chevron(b, c, w, d * chev, 0.12, 0.06, 0.05, 0.012, 'hull' if sy < 0 else 'trim')
        for x, z in ((-0.98, -0.16), (0.98, -0.16), (0.0, 1.22)):
            K.bolt(b, Vector((x, sy * HY, z)), w, 0.024, 0.016)
    if plate: S.obox(b, Vector((0, -HY, 0.55)), Vector((0, -1, 0)), (0, 0, 1), 0.40, 0.15, 0.02, 'trimdark', 'stencil', ch=0.012)


# The splitter prism: a crystal blade along Y hanging in the crotch, its lower edge 0.92 m above the split point.
PRISM = [(0.0, 0.92), (0.2, 1.2), (0.2, 1.38), (-0.2, 1.38), (-0.2, 1.2)]


def prism(g):
    pol = [(x, z) for x, z in reversed(PRISM)]
    K.loft(g, [Vector((x * 0.8, -0.62, z + 0.03)) for x, z in pol], [Vector((x, -0.5, z)) for x, z in pol], 'glow')
    K.loft(g, [Vector((x, -0.5, z)) for x, z in pol], [Vector((x, 0.5, z)) for x, z in pol], 'glow', caps=False)
    K.loft(g, [Vector((x, 0.5, z)) for x, z in pol], [Vector((x * 0.8, 0.62, z + 0.03)) for x, z in pol], 'glow')


def colliders(model):
    for i in range(8):                                    # the collar round the intake
        a0, a1 = 2 * math.pi * i / 8, 2 * math.pi * (i + 1) / 8
        mulib.hull_collider(model, [P(r, a0 + (a1 - a0) * t / 4, z) for r in (R_IN, 1.9) for t in range(5)
                                    for z in (Z0, COLLAR_TOP)])
    for s, d in ARMS:                                     # the arms round their bores
        M = arm_matrix(s)
        for i in range(8):
            a0, a1 = 2 * math.pi * i / 8, 2 * math.pi * (i + 1) / 8
            mulib.hull_collider(model, [M @ P(r, a0 + (a1 - a0) * t / 4, z) for r in (R_BORE, 1.45) for t in range(5)
                                        for z in (1.15, MOUTH)])
    for sy in (-1, 1):                                    # the slabs either side of the chamber
        mulib.hull_collider(model, [Vector((x, sy * y, z)) for x, z in HOUSING for y in (R_CH + 0.02, HY)])
    mulib.hull_collider(model, [Vector((x, y, z)) for x, z in ((0, 1.40), (-0.35, 1.75), (0.35, 1.75)) for y in (-1.2, 1.2)])


def beam_checks(bms, lines=None, part=PART):
    """Nothing within BEAM_CLEAR of the beam: the input segment (0,0,Z0)..origin and each output ray out to 30 m.
    (1) The exact nearest-surface distance sampled every 1 cm along each line; (2) bundles of rays along each line at
    0, BEAM_CLEAR / 2 and BEAM_CLEAR off it (8 round at each), counting hits on the mesh."""
    trees = [BVHTree.FromBMesh(bm) for bm in bms]
    lines = lines or [('input', Vector((0, 0, Z0)), Vector((0, 0, 1)), -Z0)] + \
            [(f'arm {"-X" if s < 0 else "+X"}', Vector(), d, 30.0) for s, d in ARMS]
    total = 0
    for name, o, d, L in lines:
        best = 99.0
        for i in range(int(L / 0.01) + 1):
            p = o + d * (i * 0.01)
            for t in trees:
                h = t.find_nearest(p, 2.0)
                if h[0] is not None: best = min(best, h[3])
        u = (Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))).cross(d).normalized(); v = d.cross(u)
        hits = 0
        for r in (0.0, BEAM_CLEAR / 2, BEAM_CLEAR):
            for k in range(8 if r else 1):
                a = 2 * math.pi * k / 8
                o2 = o + (u * math.cos(a) + v * math.sin(a)) * r - d * 0.001
                hits += sum(1 for t in trees if t.ray_cast(o2, d, L + 0.001)[0] is not None)
        total += hits + (best < BEAM_CLEAR)
        print(f'{part}: beam {name}: nearest geometry {best:.3f} m (needs >= {BEAM_CLEAR}); ray bundle hits {hits}')
    print(f'{part}: beam clearance problems: {total} (should be 0)')


def beam_rod(name, p0, p1, mat, r=0.04):
    p0, p1 = Vector(p0), Vector(p1); d = p1 - p0
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=r, radius2=r, depth=d.length)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    ob.matrix_world = Matrix.Translation((p0 + p1) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    return ob


def build_geometry(bs, chev=1, plate=True, part=PART):
    """The whole visible model into bs (S.Builders), in the splitter's frame: the housing (clipped by the column), the
    collar and arms added and the beam's path cut out, then the details and the prism. chev, plate: see panels."""
    # The housing (clipped by the column), then the collar and arms added and the beam's path cut out.
    h = mulib.Builder(); boolean(housing(), [('INTERSECT', column())], h, h)
    boolean(h, [('UNION', collar())] + [('UNION', lathe_solid(ARM_PROFILE, NA, arm_matrix(s))) for s, _ in ARMS] +
            [('DIFFERENCE', c) for c in cutters()], bs.m, bs.g)
    windings(bs)
    for s, _ in ARMS:
        ad = arm_details(s)
        for f in ad.bm.faces:
            nf = bs.m.bm.faces.new([bs.m.v(v.co) for v in f.verts]); nf.smooth = False
            for l0, l1 in zip(f.loops, nf.loops): l1[bs.m.uv].uv = l0[ad.uv].uv
            nf.normal_update()
        ad.bm.free()
    panels(bs.m, chev, plate)
    pg = mulib.Builder(); prism(pg)
    mt = BVHTree.FromBMesh(bs.m.bm)
    def crossings(p, d):
        n, o = 0, p
        while True:
            hit = mt.ray_cast(o, d, 20.0)
            if hit[0] is None: return n
            n += 1; o = hit[0] + d * 1e-4
    top = [v.co for v in pg.bm.verts if v.co.z > 1.3]
    out_ = sum(1 for p in top if all(crossings(p, d) % 2 == 0 for d in (Vector((0, 0, 1)), Vector((0.3, 0.2, 0.93)).normalized(),
                                                                        Vector((-0.2, 0.3, 0.93)).normalized())))
    print(f'{part}: prism top corners outside the housing: {out_} of {len(top)} (should be 0)')
    for f in pg.bm.faces:
        nf = bs.g.bm.faces.new([bs.g.v(v.co) for v in f.verts]); nf.smooth = False
        for l0, l1 in zip(f.loops, nf.loops): l1[bs.g.uv].uv = l0[pg.uv].uv
        nf.normal_update()


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.8, 0.3), [('TB-Y', 0.11, 0.66), ('BEAM SPLITTER', 0.05, 0.25)], seed=47)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders(); build_geometry(bs)
    beam_checks([bs.m.bm, bs.g.bm])
    hull = K.mesh(PART, bs.m, mat, model)
    gl = K.mesh('coilGlow', bs.g, mat, mulib.empty('coil', model, (0, 0, 0)))
    K.report(PART, [hull, gl])
    colliders(model)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        views = [
            ('split-three-quarter.png', (9, -11, 6), (0, 0, 0.7), False),
            ('split-glow.png', (-8, -10, 4), (0, 0, 0.7), True),
            ('split-front.png', (0.01, -14, 0.9), (0, 0, 0.9), True),
            ('split-below.png', (1.2, -2.5, -10), (0, 0, 0), True),
            ('split-mouth.png', (7.5, -1.6, 7.5), (0, 0, 0.3), True),
            ('split-top.png', (0.5, -6, 11), (0, 0, 1.0), False),
            ('split-plate.png', (0.3, -5.5, 0.9), (0, -1.5, 0.5), False),
        ]
        K.previews(o['preview'], mat, glow, (1, 1, 1), views)
        nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
        # Extra back-face views (magenta still on): into the chamber from below and down an arm.
        tot = 0
        for name, cam, tgt in (('backfaces-below.png', (1.2, -2.5, -10), (0, 0, 0)),
                               ('backfaces-mouth.png', (7.5, -1.6, 7.5), (0, 0, 0.3)),
                               ('backfaces-top.png', (0.5, -6, 11), (0, 0, 1.0))):
            mulib.render_previews(o['preview'], [(name, cam, None, tgt)], size=400, samples=8)
            import numpy as np
            img = bpy.data.images.load(os.path.join(o['preview'], name))
            px = np.array(img.pixels[:]).reshape(-1, 4)
            mag = int(((px[:, 0] > 0.6) & (px[:, 1] < 0.25) & (px[:, 2] > 0.6)).sum()); tot += mag
            print(f'Back-face check {name}: {mag} magenta pixels')
        print(f'Back-face check (extra views) total: {tot} magenta pixels')
        # The beam (preview only): glowing rods along the input and both outputs.
        nt.links.new(bsdf.outputs[0], nt.nodes['Material Output'].inputs['Surface'])
        bsdf.inputs['Emission Strength'].default_value = 3.0
        bm_ = bpy.data.materials.new('beam'); bm_.use_nodes = True
        bb = bm_.node_tree.nodes['Principled BSDF']
        bb.inputs['Emission Color'].default_value = (1.0, 0.3, 0.2, 1); bb.inputs['Emission Strength'].default_value = 8
        beam_rod('beamIn', (0, 0, -3), (0, 0, 0), bm_)
        for s, d in ARMS: beam_rod('beamOut', (0, 0, 0), d * 5, bm_)
        sc = bpy.context.scene; sc.cycles.samples = 48; sc.cycles.use_denoising = True
        mulib.render_previews(o['preview'], [('split-beam.png', (0.01, -14, 1.0), None, (0, 0, 1.0)),
                                             ('split-beam-below.png', (2.0, -4.5, -9), None, (0, 0, 0.3))])


if __name__ == '__main__':
    main()
