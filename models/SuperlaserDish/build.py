"""TB-K Focusing Dish: where the tributary beams converge and combine into the superlaser's one beam.

A concave parabolic dish 10 m across (rim radius 5 m, focal length 8 m: the surface is z = r^2 / 32, 0.78 m deep at
the rim), 0.32 m thick, its face plated in rings of panels with four sunken glowing grooves (r = 4.6, 3.6, 2.6 and
1.6 m; the outermost is the ring the tributary beams leave from) and a fifth round the centre, where a low glowing
lens cone sits (0.2 m high). Round it a heavy box-section rim (r 4.7-6.0 m, 1.25 m deep): a pale bevel with a glowing
strip facing the focus, a top face with a glowing groove and a ring of bolts, an outer wall in plated segments with
sixteen bolted brackets and, on -Y and +Y (KSP -Z / +Z), the stencilled "TB-K FOCUSING DISH" plates. Behind: sixteen
radial ribs from the armoured back hub to the rim, and the hub itself (3.9 m across, 2.2 m deep: a copper winding band,
sixteen bolted armour blocks, a pale stack collar and a recessed port in its back face).

Nothing rises more than 0.4 m above the paraboloid (extended over the rim): the space in front of the dish stays clear
for the tributary beams, which run from round the r = 4.6 m ring to the focal point, and for the combined beam, which
forms at the focal point and fires up the axis (checked when built: clearance_checks).

Run with tools/model.py SuperlaserDish. Writes model.mu, SuperlaserDish.png (+_NRM, _Emissive). Uses
models/SuperlaserShaft/slkit.py (the shared kit for the beam-path superlaser parts).

Axes (Blender; KSP/Unity swaps Y and Z): the dish faces Blender +Z (KSP +Y); its vertex is at the origin, the focal
point at (0, 0, 8) (KSP (0, 8, 0)). The hub's back face, the stack / surface attach node, is at z = -2.2 (KSP y -2.2).
Transforms: "model" (root) > "SuperlaserDish" (the static mesh), "dish" (the glow group: an empty at the origin)
> "dishGlow" (the face grooves, the centre lens, the rim's groove and bevel strip), "focusTransform" (an empty at the
focal point turned like the tributary array's fireTransform: its +Y (Unity +Z, forward) points up the axis, KSP +Y).
Colliders: 8 x 3 convex sector hulls over the dish (r 1-3, 3-5 and the rim 5-6, sunk 2 cm under the face) and one
round the hub and the centre.
Texture (1024 x 1024, slkit's atlas): v 0-0.5 swatches; v 0.5-0.75 the code plate.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserShaft'))
import bmesh
import bpy
import numpy as np
import slkit as S
from slkit import K, mulib, D, P, radial
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

PART = 'SuperlaserDish'
FOCAL = 8.0
R_DISH, R_RIM, R_IN = 5.0, 6.0, 4.7     # the dish's edge, the rim's outer wall, the rim's inner (back) wall
THICK = 0.32                            # the dish shell
RIM_TOP, RIM_BOT = 1.10, -0.15
HUB_R, HUB_BACK, HUB_TOP = 1.95, -2.2, -0.12
GROOVES = [4.6, 3.6, 2.6, 1.6]          # glowing grooves on the face (centre radii)
GW, GD = 0.09, 0.05                     # their width and depth
NS, NH = 64, 32                         # facets round the dish and the hub
RIB_PHI = [22.5 * k for k in range(16)]
RIB_R0, RIB_R1, RIB_HT = 1.6, 4.75, 0.08
TRIB_R = 4.6                            # the tributary beams' ring (for the checks and the beam preview)
ENVELOPE = 0.4                          # nothing above the paraboloid by more than this
CLEAR = 1.0


def s(r): return r * r / (4 * FOCAL)


def back(r): return s(r) - THICK


def lathe(bs, prof, n, rot=None):
    """slkit.zlathe, skipping bands that run along the axis (r = 0 at both ends)."""
    part = []
    for p in prof:
        if part and part[-1][1] < 1e-9 and p[1] < 1e-9:
            if len(part) > 1: S.zlathe(bs, part, n, rot)
            part = []
        part.append(p)
    if len(part) > 1: S.zlathe(bs, part, n, rot)


def face_profile():
    """The dish face from the edge (r = 5) inward to the centre lens: panel rings, the grooves, the lens."""
    out = []
    def plain(r0, r1):                    # panel bands of at most 0.5 m from r0 down to r1
        k = max(1, math.ceil((r0 - r1) / 0.5 - 1e-6))
        for i in range(k):
            r = r0 - (r0 - r1) * i / k
            out.append((s(r), r, 'panel' if (i + len(out)) % 2 == 0 else 'hull'))
    def groove(g):
        a, b = g + GW / 2, g - GW / 2
        out.append((s(a + 0.06), a + 0.06, 'trimdark'))
        out.append((s(a), a, 'recess')); out.append((s(a) - GD, a, 'glow'))
        out.append((s(b) - GD, b, 'recess')); out.append((s(b), b, 'trimdark'))
    cur = R_DISH
    for g in GROOVES:
        plain(cur, g + GW / 2 + 0.06); groove(g); cur = g - GW / 2 - 0.06
    plain(cur, 1.06)
    # The centre: a groove round the lens collar, the collar, the lens cone.
    out += [(s(1.06), 1.06, 'trimdark'), (s(0.98), 0.98, 'recess'), (s(0.98) - GD, 0.98, 'glow'),
            (s(0.90) - GD, 0.90, 'recess'), (s(0.90), 0.90, 'trim'), (0.07, 0.82, 'recess'), (0.07, 0.78, 'hulldark'),
            (0.04, 0.74, 'glow'), (0.20, 0.0)]
    return out


def shell_profile():
    """The dish and its rim, one solid (anticlockwise in (r, z)): the back from the axis out, the rim (inner wall,
    bottom, outer wall, top with its groove, the bevel with its glow strip), the face back in to the axis."""
    prof = [(back(0), 0.0, 'hulldark'), (back(1.0), 1.0, 'hulldark', 2), (back(2.0), 2.0, 'hull', 2),
            (back(2.9), 2.9, 'hull', 2), (back(3.8), 3.8, 'hull', 2), (back(R_IN), R_IN, 'hulldark', 2),
            (-0.05, R_IN, 'trimdark', 2), (RIM_BOT, R_IN + 0.1, 'hulldark', 2), (RIM_BOT, 5.8, 'trimdark', 2),
            (0.0, R_RIM, 'hull', 2), (0.95, R_RIM, 'trim', 2), (RIM_TOP, 5.85, 'hull', 2),
            (RIM_TOP, 5.66, 'recess'), (RIM_TOP - 0.05, 5.66, 'glow'), (RIM_TOP - 0.05, 5.50, 'recess'),
            (RIM_TOP, 5.50, 'hull', 2)]
    for t, nm in ((0.0, 'trim'), (0.42, 'glow'), (0.58, 'trim')):      # the bevel down to the dish's edge
        prof.append((RIM_TOP - (RIM_TOP - s(R_DISH)) * t, 5.30 - 0.30 * t, nm, 2))
    return prof + face_profile()


HUB_PROFILE = [(HUB_BACK + 0.05, 0.0, 'recess'), (HUB_BACK + 0.05, 0.6, 'trimdark'), (HUB_BACK, 0.6, 'hulldark', 2),
               (HUB_BACK, 1.30, 'trimdark', 2), (HUB_BACK + 0.08, 1.38, 'trim', 2), (-1.90, 1.38, 'hulldark', 2),
               (-1.90, 1.60, 'trimdark', 2), (-1.82, 1.68, 'hull', 2), (-1.15, 1.68, 'trimdark', 2),
               (-1.10, 1.74, 'copper', 2), (-0.80, 1.74, 'trimdark', 2), (-0.75, 1.80, 'hull', 2),
               (-0.30, HUB_R, 'hull', 2), (HUB_TOP, HUB_R, 'hulldark'), (HUB_TOP, 0.0)]


def ribs(b):
    """Sixteen radial ribs under the dish, from inside the hub to inside the rim (their top edge a chord inside the
    shell, their underside rising from 1.1 m deep at the hub to the rim's bottom)."""
    z0, z1 = back(RIB_R0) + 0.1, back(RIB_R1) + 0.1
    pol = [(RIB_R0, -1.10), (RIB_R1, 0.0), (RIB_R1, z1), (RIB_R0, z0)]
    for phi in RIB_PHI:
        M = Matrix.Rotation(D(phi), 4, 'Z')
        K.prism(b, pol, -RIB_HT, RIB_HT, 'hulldark', 'panel', M)


def rib_bottom(r):
    return -1.10 + (r - RIB_R0) * 1.10 / (RIB_R1 - RIB_R0)


def details(b):
    # Brackets round the rim's outer wall (on its flats), the code plates on -Y and +Y.
    for k in range(16):
        a = D(22.5 * k); w = radial(a)
        if k in (4, 12):
            S.obox(b, w * (R_RIM + 0.03) + Vector((0, 0, 0.48)), w, (0, 0, 1), 0.50, 0.20, 0.07, 'trimdark', 'stencil',
                   ch=0.012)
            continue
        c = w * (R_RIM + 0.04) + Vector((0, 0, 0.475))
        S.obox(b, c, w, (0, 0, 1), 0.22, 0.42, 0.07, 'hulldark', 'trimdark', ch=0.03)
        for dz in (-0.3, 0.3):
            K.bolt(b, c + w * 0.07 + Vector((0, 0, dz)), w, 0.035, 0.025)
    S.bolt_ring(b, 5.76, RIM_TOP, Vector((0, 0, 1)), 32, 0.035, 0.025, D(5.625))
    # Armour blocks round the hub between the ribs.
    for k in range(16):
        a = D(11.25 + 22.5 * k); w = radial(a)
        c = w * (1.68 + 0.02) + Vector((0, 0, -1.485))
        S.obox(b, c, w, (0, 0, 1), 0.13, 0.30, 0.05, 'hull', 'hulldark', ch=0.025)
        for dz in (-0.2, 0.2):
            K.bolt(b, c + w * 0.05 + Vector((0, 0, dz)), w, 0.028, 0.02)


def colliders(model):
    def front(r):
        if r <= R_DISH: return s(r) - 0.02
        return min(RIM_TOP, s(R_DISH) + (r - R_DISH) * (RIM_TOP - s(R_DISH)) / 0.3) - 0.02
    def bottom(r):
        if r >= R_IN: return RIM_BOT
        return min(back(r), rib_bottom(r)) if r >= RIB_R0 else back(r)
    for ra, rb in ((1.0, 3.0), (3.0, R_DISH), (R_DISH, R_RIM)):
        rs = [ra, (ra + rb) / 2, rb] if rb != R_RIM else [ra, 5.3, rb]
        for i in range(8):
            a0, a1 = 2 * math.pi * i / 8, 2 * math.pi * (i + 1) / 8
            pts = []
            for r in rs:
                for t in range(5):
                    a = a0 + (a1 - a0) * t / 4
                    pts += [P(r, a, front(r)), P(r, a, bottom(r))]
            mulib.hull_collider(model, pts)
    pts = [P(HUB_R, D(360 * j / 16), z) for j in range(16) for z in (HUB_BACK, HUB_TOP)]
    pts += [P(1.0, D(360 * j / 16), s(1.0) - 0.06) for j in range(16)] + [Vector((0, 0, 0.18))]
    mulib.hull_collider(model, pts)


def clearance_checks(bms):
    """(1) Every vertex within ENVELOPE of the paraboloid's front (extended over the rim). (2) The combined beam's
    axis, z 3..30: the nearest geometry (sampled every 1 cm) at least CLEAR away and no ray of a bundle (on the axis
    and 8 round it at CLEAR / 2 and CLEAR) hits. (3) The tributary lines from 8 points on the r = 4.6 ring at the dish
    surface to the focal point: a ray along each hits nothing; a bundle round each (from 1 m along) hits nothing; and
    every sample point p along it is at least min(CLEAR, e(p) - ENVELOPE) from any geometry, e(p) its distance to the
    paraboloid (so nothing but the dish's own face is near a line's start, and nothing within CLEAR further out)."""
    worst = -9.0
    for bm in bms:
        for v in bm.verts:
            r = math.hypot(v.co.x, v.co.y)
            worst = max(worst, v.co.z - (s(r) + ENVELOPE))
    print(f'{PART}: highest point over the paraboloid + {ENVELOPE} m envelope: {worst:+.3f} m (should be <= 0)')
    trees = [BVHTree.FromBMesh(bm) for bm in bms]
    F_ = Vector((0, 0, FOCAL))

    def nearest(p):
        best = 99.0
        for t in trees:
            h = t.find_nearest(p, 3.0)
            if h[0] is not None: best = min(best, h[3])
        return best

    def bundle(o, d, L, radii):
        u = (Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))).cross(d).normalized(); v = d.cross(u)
        hits = 0
        for r in radii:
            for k in range(8 if r else 1):
                a = 2 * math.pi * k / 8
                o2 = o + (u * math.cos(a) + v * math.sin(a)) * r
                hits += sum(1 for t in trees if t.ray_cast(o2, d, L)[0] is not None)
        return hits

    def para_dist(p):
        rho, z = math.hypot(p.x, p.y), p.z
        rr = np.linspace(0, R_RIM + 0.2, 1240)
        return float(np.min(np.hypot(rr - rho, rr * rr / (4 * FOCAL) - z)))

    problems = 0
    best = min(nearest(Vector((0, 0, 3 + i * 0.01))) for i in range(2701))
    hits = bundle(Vector((0, 0, 3.0)), Vector((0, 0, 1)), 27.0, (0.0, CLEAR / 2, CLEAR))
    problems += hits + (best < CLEAR)
    print(f'{PART}: combined beam axis z 3..30: nearest geometry {best:.3f} m (needs >= {CLEAR}); ray bundle hits {hits}')
    for k in range(8):
        a = D(45 * k)
        S0 = Vector((TRIB_R * math.cos(a), TRIB_R * math.sin(a), s(TRIB_R)))
        d = (F_ - S0); L = d.length; d.normalize()
        ray = sum(1 for t in trees if t.ray_cast(S0 + d * 0.002, d, L)[0] is not None)
        bh = bundle(S0 + d * 1.0, d, L - 1.0, (CLEAR / 2, CLEAR))
        short, far = 0, 99.0
        for i in range(int(L / 0.01) + 1):
            p = S0 + d * (i * 0.01)
            g, e = nearest(p), para_dist(p)
            if g < min(CLEAR, e - ENVELOPE) - 1e-4: short += 1
            if e > CLEAR + ENVELOPE: far = min(far, g)
        problems += ray + bh + short
        print(f'{PART}: tributary line {45 * k:3d} deg (from {tuple(round(c, 3) for c in S0)}): ray hits {ray}, '
              f'bundle hits {bh}, samples too close {short}; nearest geometry once {CLEAR + ENVELOPE} m off the dish: '
              f'{far:.3f} m')
    print(f'{PART}: clearance problems: {problems + (worst > 1e-6)} (should be 0)')


def beam_rod(name, p0, p1, mat, r=0.06):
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
    tex, nrm, glow = S.texture(PART, out, (1.0, 0.4), [('TB-K', 0.15, 0.66), ('FOCUSING DISH', 0.065, 0.25)], seed=59)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders()
    lathe(bs, shell_profile(), NS)
    lathe(bs, HUB_PROFILE, NH)
    ribs(bs.m)
    details(bs.m)
    clearance_checks([bs.m.bm, bs.g.bm])
    hull = K.mesh(PART, bs.m, mat, model)
    gl = K.mesh('dishGlow', bs.g, mat, mulib.empty('dish', model, (0, 0, 0)))
    mulib.empty('focusTransform', model, (0, 0, FOCAL), (math.pi / 2, 0, 0))
    K.report(PART, [hull, gl])
    colliders(model)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        views = [
            ('dish-three-quarter.png', (17, -20, 17), (0, 0, 0.0), True),
            ('dish-back.png', (15, -18, -12), (0, 0, -0.6), False),
            ('dish-front.png', (0.01, -0.6, 34), (0, 0, 0.3), True),
            ('dish-side.png', (30, -0.5, 0.4), (0, 0, -0.5), False),
            ('dish-off.png', (17, -20, 17), (0, 0, 0.0), False),
            ('dish-rim.png', (6, -12, 5), (2.2, -5.2, 0.7), True),
            ('dish-plate.png', (0.4, -11.5, 1.6), (0, -6, 0.45), False),
            ('dish-hub.png', (5, -8, -6.5), (0, 0, -1.3), False),
        ]
        K.previews(o['preview'], mat, glow, (1, 1, 1), views)
        nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
        tot = 0
        for name, cam, tgt in (('backfaces-front.png', (0.01, -0.6, 34), (0, 0, 0.3)),
                               ('backfaces-side.png', (30, -0.5, 0.4), (0, 0, -0.5)),
                               ('backfaces-hub.png', (5, -8, -6.5), (0, 0, -1.3)),
                               ('backfaces-rim.png', (6, -12, 5), (2.2, -5.2, 0.7))):
            mulib.render_previews(o['preview'], [(name, cam, None, tgt)], size=400, samples=8)
            px = np.array(bpy.data.images.load(os.path.join(o['preview'], name)).pixels[:]).reshape(-1, 4)
            mag = int(((px[:, 0] > 0.6) & (px[:, 1] < 0.25) & (px[:, 2] > 0.6)).sum()); tot += mag
            print(f'Back-face check {name}: {mag} magenta pixels')
        print(f'Back-face check (extra views) total: {tot} magenta pixels')
        # The beams (preview only): the tributaries from the r = 4.6 ring to the focal point, the combined beam on.
        nt.links.new(bsdf.outputs[0], nt.nodes['Material Output'].inputs['Surface'])
        bsdf.inputs['Emission Strength'].default_value = 3.0
        # The back lit by the sun: the model turned over (the sun shines from above).
        def turned(on):
            def f(): model.rotation_euler = (math.pi, 0, 0) if on else (0, 0, 0)
            return f
        mulib.render_previews(o['preview'], [('dish-back-lit.png', (15, 18, 12), turned(True), (0, 0, 0.6)),
                                             ('dish-hub-lit.png', (5, 8, 6.5), None, (0, 0, 1.3))])
        turned(False)()
        bm_ = bpy.data.materials.new('beam'); bm_.use_nodes = True
        bb = bm_.node_tree.nodes['Principled BSDF']
        bb.inputs['Emission Color'].default_value = (1.0, 0.3, 0.2, 1); bb.inputs['Emission Strength'].default_value = 8
        for k in range(8):
            a = D(45 * k)
            beam_rod('trib', (TRIB_R * math.cos(a), TRIB_R * math.sin(a), s(TRIB_R)), (0, 0, FOCAL), bm_)
        beam_rod('main', (0, 0, FOCAL), (0, 0, 24), bm_, 0.25)
        sc = bpy.context.scene; sc.cycles.samples = 48; sc.cycles.use_denoising = True
        mulib.render_previews(o['preview'], [('dish-beams.png', (26, -30, 12), None, (0, 0, 5.5))])


if __name__ == '__main__':
    main()
