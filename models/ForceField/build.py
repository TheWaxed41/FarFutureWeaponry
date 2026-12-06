"""Force Field Generator, after BDArmory Extended's radial repulsorlift (its shape only; built here from scratch): a low,
wide disc. A dark drum on the hull carries a hazard band; over it a light-grey housing ring flares out, its side cut
into twelve recessed pockets between angled buttress ribs (with gussets under the skirt), a rim on top. Inside, a
stepped bowl holds a glowing electric-blue "liquid" annulus round a raised central collar, and out of the collar rises
a faceted electric-blue emitter crystal held by four clamps.

Run with tools/model.py ForceField. Writes model.mu, ForceField.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its base, at the origin, and stands out of the hull along +Z; its top (along the hull)
is +Y (the part is round, so that hardly matters).
Transforms: "crystal" (the emitter crystal, origin on the axis at its widest band; ModuleFFWStateGlow spins it about its
local +Z = Unity up and drives its glow), with "fieldRing" under it (the glowing bowl annulus, round, so it turns with
the crystal and glows with it: its swirl pattern drifts round as the crystal spins).
Texture (1024 x 1024): v 0.75-1 the drum's side (u round it: the hazard band); v 0.5-0.75 the bowl liquid (u round,
v across it, swirl bands; emissive); v 0.25-0.5 the crystal's tones (each facet a small triangle along it); v 0-0.25
swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box

SEG = 48                    # segments round (a multiple of RIBS)
RIBS = 12
# The housing's profile (z, r), from the hull up, over the rim, down the bowl, up the collar and into its well; each
# entry names the swatch of the band that starts there ('drum' = the painted hazard band).
PROFILE = [
    (0.000, 0.232, 'drumdark'), (0.010, 0.245, 'drum'), (0.070, 0.245, 'mid'),     # the drum (chamfered foot)
    (0.095, 0.322, 'housing'), (0.105, 0.322, 'recess'),                          # skirt underside, its edge
    (0.105, 0.278, 'recess'), (0.170, 0.278, 'mid'),                              # pocket floor, back wall
    (0.170, 0.302, 'housing'), (0.198, 0.302, 'housing'), (0.212, 0.290, 'housing'),  # band underside, face, chamfer
    (0.212, 0.262, 'mid'), (0.195, 0.262, 'mid'), (0.195, 0.245, 'recess'),       # rim top, bowl step
    (0.168, 0.245, 'recess'), (0.168, 0.140, 'collar'),                           # bowl wall, floor (under the liquid)
    (0.222, 0.140, 'collar'), (0.235, 0.128, 'collar'), (0.235, 0.105, 'recess'),  # collar side, chamfer, top
    (0.180, 0.105, 'recess'), (0.180, 0.000, None),                               # its well
]
LIQ = [(0.245, 0.174), (0.195, 0.169), (0.140, 0.176)]      # the liquid annulus (r, z): a shallow dish
# The crystal (z relative to its origin, r, angle offset in steps of half a segment): octagonal, antiprism facets.
CRYSTAL_Z = 0.24
CRYSTAL = [(-0.065, 0.0, 0), (-0.032, 0.058, 0), (0.0, 0.085, 1), (0.02, 0.085, 1), (0.047, 0.05, 0), (0.08, 0.0, 0)]
CSIDES = 8
SW = {'housing': 0, 'mid': 1, 'recess': 2, 'drumdark': 3, 'bolt': 4, 'collar': 5, 'steel': 6, 'blue': 7}
HOUSING = np.array([0.62, 0.63, 0.65]); MID = np.array([0.46, 0.47, 0.49]); RECESS = np.array([0.15, 0.155, 0.165])
YELLOW = np.array([0.86, 0.66, 0.1]); BLACK = np.array([0.06, 0.06, 0.07])
GLOW = np.array([80, 170, 255]) / 255


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 40, 81)
    # The drum (v 0.75-1): a hazard band (24 diagonal stripes round), dark edges top and bottom.
    dr = v >= 0.75
    t = (v - 0.75) / 0.25
    hatch = ((u * 24 + t * 0.5) % 1) < 0.5
    col = np.where(hatch[..., None], YELLOW, BLACK)
    edge = (t < 0.12) | (t > 0.88)
    col = np.where(edge[..., None], np.array([0.24, 0.25, 0.26]), col) * (0.92 + 0.12 * grain[..., None])
    alb[dr] = col[dr]; gl[dr] = 0.35
    # The liquid (v 0.5-0.75): u round, s across from the rim (0) to the collar (1). A bright band at the rim and a
    # thinner one at the collar, slow swirl arms between (periodic in u, so no seam).
    lq = (v >= 0.5) & (v < 0.75)
    s = (v - 0.5) / 0.25
    swirl = 0.5 + 0.5 * np.sin(2 * math.pi * (6 * u + 1.4 * s))
    rim = np.exp(-((s - 0.1) / 0.09) ** 2); inner = np.exp(-((s - 0.92) / 0.06) ** 2)
    b = np.clip(0.35 + 0.3 * swirl + 0.9 * rim + 0.5 * inner, 0, 1.4)
    deep = np.array([0.02, 0.12, 0.45]); bright = np.array([0.22, 0.6, 1.0])
    c = deep + (bright - deep) * np.clip(b, 0, 1)[..., None]
    alb[lq] = c[lq]; gl[lq] = 0.95
    e = np.array([0.55, 0.8, 1.0]) * np.clip(0.25 + 0.6 * b, 0, 1)[..., None]
    em[lq] = e[lq]
    # The crystal (v 0.25-0.5): tones from deep to bright electric blue along u.
    cr = (v >= 0.25) & (v < 0.5)
    h = (v - 0.25) / 0.25
    col = deep + (bright - deep) * (u * (0.85 + 0.15 * h))[..., None]
    alb[cr] = col[cr]; gl[cr] = 0.95
    e = np.array([0.4, 0.72, 1.0]) * (0.55 + 0.45 * u * (0.8 + 0.2 * h))[..., None]
    em[cr] = e[cr]
    # Swatches.
    w = N // 8
    for nm, c, g in (('housing', HOUSING, 0.4), ('mid', MID, 0.4), ('recess', RECESS, 0.3), ('drumdark', (0.24, 0.25, 0.26), 0.4),
                     ('bolt', (0.3, 0.31, 0.33), 0.6), ('collar', (0.55, 0.56, 0.58), 0.5), ('steel', (0.7, 0.72, 0.75), 0.7),
                     ('blue', (0.15, 0.4, 0.8), 0.8)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.9 + 0.15 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    hg += grain * 0.6
    main = mulib.save_png('ForceField', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('ForceField_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('ForceField_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def upright(bm):
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def prism(b, a, poly, width, uv):
    """A slab in the radial plane at angle a round the Z axis: poly [(r, z)] (convex), width across."""
    out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0)); up = Vector((0, 0, 1))
    def Q(r, z, s): return out * r + up * z + side * (s * width / 2)
    for s in (1, -1):
        f = b.face([b.v(Q(r, z, s)) for r, z in poly], [uv] * len(poly), False, side * s)
        if len(poly) > 4:          # (no n-gons: io_object_mu skips tangents for them)
            for t in bmesh.ops.triangulate(b.bm, faces=[f])['faces']: t.normal_update()
    n = len(poly)
    mid = sum((Q(r, z, 0) for r, z in poly), Vector()) / n
    for i in range(n):
        (ra, za), (rb, zb) = poly[i], poly[(i + 1) % n]
        q = [b.v(Q(ra, za, 1)), b.v(Q(rb, zb, 1)), b.v(Q(rb, zb, -1)), b.v(Q(ra, za, -1))]
        b.face(q, [uv] * 4, False, (Q(ra, za, 0) + Q(rb, zb, 0)) / 2 - mid)


def housing():
    """The housing: the profile revolved band by band (built along Y, turned upright; each band smooth round but hard
    at the profile's corners), then the ribs, gussets, clamps and bolts."""
    b = mulib.Builder()
    last = None
    for i in range(len(PROFILE) - 1):
        (z0, r0, name), (z1, r1, _) = PROFILE[i], PROFILE[i + 1]
        if r1 < 1e-6:                  # (the well's floor: a cap on the last ring)
            cap(b, last, (0, z0, 0), sw(name), Vector((0, 1, 0)))
            continue
        if name == 'drum':
            uvf = lambda y, a: (a / (2 * math.pi), 0.752 + 0.246 * (y - 0.010) / 0.06)
        else:
            uvf = sw_any(name)
        rings = revolve(b, [(z0, r0), (z1, r1)], uvf, abs(z1 - z0) > 1e-6, 0, 0, SEG)
        if i == 0:
            cap(b, rings[0], (0, 0, 0), sw('drumdark'), Vector((0, -1, 0)))      # (the foot, on the hull)
        last = rings[-1]
    upright(b.bm)
    for k in range(RIBS):
        a = 2 * math.pi * (k + 0.5) / RIBS
        # A buttress rib across the pocket band: its face sloping in from the skirt's edge to the band above.
        prism(b, a, [(0.272, 0.103), (0.330, 0.103), (0.308, 0.172), (0.272, 0.172)], 0.046, sw('housing', 0.3))
        # Its gusset under the skirt, down to the drum.
        prism(b, a, [(0.240, 0.014), (0.252, 0.014), (0.318, 0.090), (0.318, 0.100), (0.240, 0.072)], 0.034, sw('mid', 0.6))
        # A bolt head on the rim over it.
        box(b, Vector((math.cos(a), math.sin(a), 0)) * 0.276 + Vector((0, 0, 0.218)), (0.022, 0.022, 0.014), sw('bolt'),
            (Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0)), Vector((0, 0, 1))))
    for k in range(4):
        # Four clamps on the collar holding the crystal (clear of it by a centimetre as it turns).
        a = 2 * math.pi * k / 4 + math.pi / 4
        prism(b, a, [(0.096, 0.232), (0.142, 0.232), (0.142, 0.250), (0.110, 0.268), (0.096, 0.268)], 0.034, sw('steel'))
    return b


def crystal():
    """The emitter crystal (frame: origin on the axis at its widest band): rings of eight, alternate rings turned half a
    side (antiprism facets), flat-shaded; each facet maps a small triangle at its own place along the tone strip."""
    b = mulib.Builder()
    rings = []
    for z, r, off in CRYSTAL:
        if r == 0: rings.append(b.v((0, 0, z))); continue
        rings.append([b.v((r * math.cos(2 * math.pi * (j + 0.5 * off) / CSIDES), r * math.sin(2 * math.pi * (j + 0.5 * off) / CSIDES), z))
                      for j in range(CSIDES)])
    rng = np.random.default_rng(17)
    def facet(vs, centre):
        t = rng.uniform(0.04, 0.96); h = rng.uniform(0.3, 0.45)
        uvs = [(t - 0.01, h - 0.01), (t + 0.01, h - 0.01), (t + 0.01, h + 0.01), (t - 0.01, h + 0.01)][:len(vs)]
        f = b.face(vs, uvs, False)
        if f.normal.dot(f.calc_center_median() - centre) < 0: f.normal_flip()
    for i in range(len(rings) - 1):
        A, B = rings[i], rings[i + 1]
        zc = (CRYSTAL[i][0] + CRYSTAL[i + 1][0]) / 2
        centre = Vector((0, 0, zc))
        if not isinstance(A, list):
            for j in range(CSIDES): facet([A, B[j], B[(j + 1) % CSIDES]], centre)
        elif not isinstance(B, list):
            for j in range(CSIDES): facet([A[j], A[(j + 1) % CSIDES], B], centre)
        elif CRYSTAL[i][2] == CRYSTAL[i + 1][2]:
            for j in range(CSIDES): facet([A[j], A[(j + 1) % CSIDES], B[(j + 1) % CSIDES], B[j]], centre)
        else:
            # Antiprism: which ring is turned by half a side decides the zigzag.
            sa, sb = CRYSTAL[i][2], CRYSTAL[i + 1][2]
            for j in range(CSIDES):
                if sb > sa:     # B[j] sits between A[j] and A[j+1]
                    facet([A[j], A[(j + 1) % CSIDES], B[j]], centre)
                    facet([B[j], A[(j + 1) % CSIDES], B[(j + 1) % CSIDES]], centre)
                else:           # A[j] sits between B[j] and B[j+1]
                    facet([B[j], B[(j + 1) % CSIDES], A[j]], centre)
                    facet([A[j], B[(j + 1) % CSIDES], A[(j + 1) % CSIDES]], centre)
    return b


def liquid():
    """The glowing bowl annulus (in the crystal's frame, so it can turn with it): a shallow dish, its UVs u round and
    v across into the liquid strip."""
    b = mulib.Builder()
    prof = [(z - CRYSTAL_Z, r) for r, z in LIQ]
    span = LIQ[0][0] - LIQ[-1][0]
    # revolve() takes (y, r) along Y; build along Y with the profile running inward (faces then point +Y = up).
    rings = revolve(b, prof, lambda y, a: (0, 0), True, 0, 0, SEG)
    for f in b.bm.faces:     # (UVs from the vertices: u round, v across)
        for l in f.loops:
            co = l.vert.co
            r = math.hypot(co.x, co.z)
            ang = (math.atan2(co.z, co.x) - math.pi / 2) % (2 * math.pi)
            l[b.uv].uv = (ang / (2 * math.pi), 0.5 + 0.25 * (0.02 + 0.96 * (LIQ[0][0] - r) / span))
        # (fix the seam: a face straddling angle 0 gets u past 1 on its far side)
        us = [l[b.uv].uv[0] for l in f.loops]
        if max(us) - min(us) > 0.5:
            for l in f.loops:
                if l[b.uv].uv[0] < 0.5: l[b.uv].uv = (l[b.uv].uv[0] + 1, l[b.uv].uv[1])
    upright(b.bm)
    for f in b.bm.faces:
        f.normal_update()
        if f.normal.z < 0: f.normal_flip()
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('ForceField', tex, nrm, glow, spec=0.5, shininess=0.6)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(GLOW * 0.4), 1)     # (reads in the editor; FFW drives it)
    model = mulib.root('model')
    h = housing(); tris = h.tris()
    mulib.mesh_object('housing', h.bm, mat, model)
    c = crystal(); tris += c.tris()
    cob = mulib.mesh_object('crystal', c.bm, mat, model); cob.location = (0, 0, CRYSTAL_Z)
    l = liquid(); tris += l.tris()
    mulib.mesh_object('fieldRing', l.bm, mat, cob)
    top = CRYSTAL_Z + CRYSTAL[-1][0]
    print(f'Force field: {tris} triangles; {top:.3f} m tall, {2 * 0.33:.2f} m across the ribs.')
    pts = [Vector((r * math.cos(a), r * math.sin(a), z)) for a in [2 * math.pi * k / 24 for k in range(24)]
           for r, z in ((0.232, 0), (0.33, 0.1), (0.302, 0.2), (0.29, 0.212))]
    pts += [Vector((0, 0, top))] + [Vector((0.085 * math.cos(a), 0.085 * math.sin(a), CRYSTAL_Z + 0.02)) for a in [2 * math.pi * k / 8 for k in range(8)]]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*GLOW, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def glow_on(): bsdf.inputs['Emission Strength'].default_value = 2.0
        def glow_off(): bsdf.inputs['Emission Strength'].default_value = 0.0
        mulib.render_previews(o['preview'], [
            ('field-off.png', (1.0, -2.0, 1.1), glow_off, (0, 0, 0.13)),
            ('field-on.png', (1.0, -2.0, 1.1), glow_on, (0, 0, 0.13)),
            ('field-side.png', (2.2, -0.6, 0.35), glow_on, (0, 0, 0.14)),
            ('field-top.png', (0.15, -0.3, 2.2), glow_on, (0, 0, 0.12)),
            ('field-close.png', (0.55, -0.9, 0.75), glow_on, (0, 0, 0.17)),
        ])


main()
