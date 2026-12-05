"""Force Field Generator, a "caged crystal": a squat round gunmetal base with a cup on top, three thick curved steel
prongs rising from lugs on its shoulder and arching in over a big faceted electric-blue crystal (a low-poly
icosphere, flat-shaded) held between them. The crystal glows brighter while the field is up, flares when a hit is
blocked and spins slowly about its local up (ModuleFFWStateGlow on "crystal").

Run with tools/model.py ForceField. Writes model.mu, ForceField.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its base, at the origin, and stands out of the hull along +Z; its top (along the hull)
is +Y. Transforms: "crystal" (the crystal mesh, origin at the sphere's centre, spins about its local +Z = Unity up).
Texture (1024 x 1024): u 0-1, v 0.5-1 the crystal's tones (each facet maps a small triangle somewhere along it, so
facets differ); v 0.25-0.5 the base's side (painted: a band, u round it); v 0-0.25 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box

# Sizes (m).
BASE_R, BASE_TOP = 0.28, 0.13           # the base: radius at the hull, its top
CUP_R, CUP_TOP = 0.11, 0.225            # the cup under the crystal
CRYSTAL_Z, CRYSTAL_R = 0.42, 0.17       # the crystal's centre and radius
PRONG_R0, PRONG_R1 = 0.038, 0.022       # the prongs' radius at the root and the tip
# A prong's centreline (r out from the axis, z up), a Bezier from inside its lug to its tip over the crystal.
PRONG = [(0.2, 0.08), (0.27, 0.24), (0.3, 0.6), (0.075, 0.675)]
LUG_R, LUG_Z = 0.215, 0.115
SEG = 40
SW = {'base': 0, 'band': 1, 'steel': 2, 'dark': 3, 'lug': 4, 'cup': 5}
BASE = np.array([0.2, 0.21, 0.225]); STEEL = np.array([0.6, 0.62, 0.65]); BAND = np.array([0.82, 0.64, 0.14])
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
    # The crystal (v 0.5-1): tones from deep to bright electric blue along u, a little lighter up v.
    cr = v >= 0.5
    t = u; h = np.clip((v - 0.5) / 0.5, 0, 1)
    deep = np.array([0.05, 0.2, 0.6]); bright = np.array([0.45, 0.8, 1.0])
    col = deep + (bright - deep) * (t * (0.85 + 0.15 * h))[..., None]
    alb[cr] = col[cr]; gl[cr] = 0.95
    e = np.array([0.75, 0.9, 1.0]) * (0.45 + 0.55 * t * (0.8 + 0.2 * h))[..., None]
    em[cr] = e[cr]
    # The base's side (v 0.25-0.5): gunmetal, a broad yellow-and-black hazard band round its middle (v 0.32-0.43).
    bs = (v >= 0.25) & (v < 0.5)
    alb[bs] = (BASE * (0.92 + 0.12 * grain[..., None]))[bs]; gl[bs] = 0.45
    band = (v >= 0.32) & (v < 0.43)
    hatch = ((u * 20 + (v - 0.32) / 0.11 * 0.6) % 1) < 0.5
    alb[band] = np.where(hatch[..., None], BAND, np.array([0.06, 0.06, 0.07]))[band]
    gl[band] = 0.35
    # Swatches.
    w = N // 8
    for nm, c, g in (('base', BASE, 0.45), ('band', BAND, 0.35), ('steel', STEEL, 0.65), ('dark', (0.08, 0.08, 0.09), 0.4),
                     ('lug', (0.3, 0.31, 0.33), 0.5), ('cup', (0.12, 0.13, 0.15), 0.6)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.92 + 0.12 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    hg += grain * 0.6
    main = mulib.save_png('ForceField', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('ForceField_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('ForceField_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def upright(bm):
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def base():
    """The base (built along Y, turned upright): a squat drum, its side carrying the painted band, a sloped shoulder,
    then the cup."""
    b = mulib.Builder()
    side = [(0.0, BASE_R), (0.075, BASE_R)]
    rs = revolve(b, side, lambda y, a: (a / (2 * math.pi) * 0.98 + 0.01, 0.27 + y / 0.075 * 0.21), True, 0, 0, SEG)
    cap(b, rs[0], (0, 0, 0), sw('dark'), Vector((0, -1, 0)))
    revolve(b, [(0.075, BASE_R), (0.1, BASE_R - 0.02)], sw_any('base'), False, 0, 0, SEG)
    revolve(b, [(0.1, BASE_R - 0.02), (BASE_TOP, BASE_R - 0.07)], sw_any('base'), True, 0, 0, SEG)    # (the shoulder, smooth)
    revolve(b, [(BASE_TOP, BASE_R - 0.07), (BASE_TOP, CUP_R + 0.03)], sw_any('base'), False, 0, 0, SEG)
    cup = [(BASE_TOP, CUP_R + 0.03), (BASE_TOP + 0.03, CUP_R), (CUP_TOP, CUP_R), (CUP_TOP, CUP_R - 0.02), (CUP_TOP - 0.025, CUP_R - 0.045)]
    rc = revolve(b, cup, sw_any('lug'), False, 0, 0, SEG)
    cap(b, rc[-1], (0, CUP_TOP - 0.025, 0), sw('cup'), Vector((0, 1, 0)))
    upright(b.bm)
    return b


def prong_pts(a):
    out = Vector((math.cos(a), math.sin(a), 0))
    c = [out * r + Vector((0, 0, z)) for r, z in PRONG]
    return mulib.bezier(c[0], c[1], c[2], c[3], 14)


def tapered(b, pts, r0, r1, uv, sides=8):
    """A round tube along a polyline, its radius going from r0 to r1, its frame carried along without twisting; capped
    (the tip end with a short point)."""
    n = len(pts)
    tang = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    up = Vector((0, 0, 1)) if abs(tang[0].z) < 0.9 else Vector((1, 0, 0))
    nrm = tang[0].cross(up).normalized()
    rings = []
    for i in range(n):
        if i: nrm = (nrm - tang[i] * nrm.dot(tang[i])).normalized()
        bi = tang[i].cross(nrm)
        r = r0 + (r1 - r0) * i / (n - 1)
        rings.append([b.v(pts[i] + (nrm * math.cos(2 * math.pi * k / sides) + bi * math.sin(2 * math.pi * k / sides)) * r) for k in range(sides)])
    for i in range(n - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            b.face(q, [uv] * 4, True, sum((v.co for v in q), Vector()) / 4 - (pts[i] + pts[i + 1]) / 2)
    cap(b, rings[0], pts[0], uv, -tang[0])
    cap(b, rings[-1], pts[-1] + tang[-1] * r1 * 1.2, uv, tang[-1])


def prongs(b):
    """Three prongs (one towards +Y, the part's top) from lugs on the base's shoulder, arching in over the crystal."""
    clear = 1.0
    for k in range(3):
        a = math.pi / 2 + 2 * math.pi * k / 3
        pts = prong_pts(a)
        tapered(b, pts, PRONG_R0, PRONG_R1, sw('steel'), sides=10)
        n = len(pts)
        for i, p in enumerate(pts):
            r = PRONG_R0 + (PRONG_R1 - PRONG_R0) * i / (n - 1)
            clear = min(clear, (p - Vector((0, 0, CRYSTAL_Z))).length - r - CRYSTAL_R)
        out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0))
        # The lug: a block on the shoulder the prong grows out of, and a collar band on the prong a little above it.
        box(b, out * LUG_R + Vector((0, 0, LUG_Z)), (0.11, 0.1, 0.07), sw('lug'), (out, side, Vector((0, 0, 1))))
        i = 4
        d = (pts[i + 1] - pts[i - 1]).normalized()
        c = mulib.Builder()
        cr = revolve(c, [(-0.02, PRONG_R0 + 0.008), (0.02, PRONG_R0 + 0.008)], sw_any('dark'), False, 0, 0, 10)
        cap(c, cr[0], (0, -0.02, 0), sw('dark'), Vector((0, -1, 0)))
        cap(c, cr[-1], (0, 0.02, 0), sw('dark'), Vector((0, 1, 0)))
        rot = Vector((0, 1, 0)).rotation_difference(d).to_matrix()
        bmesh.ops.rotate(c.bm, verts=list(c.bm.verts), cent=(0, 0, 0), matrix=rot)
        bmesh.ops.translate(c.bm, verts=list(c.bm.verts), vec=pts[i])
        merge(b, c)
    return clear


def merge(b, other):
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def crystal():
    """The crystal (frame: origin at its centre): an icosphere (two subdivisions), flat-shaded; each facet maps a small
    triangle at its own place along the tone strip."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=CRYSTAL_R)
    uv = bm.loops.layers.uv.new('UV')
    rng = np.random.default_rng(17)
    for f in bm.faces:
        f.smooth = False
        f.normal_update()
        t = rng.uniform(0.04, 0.96)
        h = 0.55 + 0.4 * (f.normal.z * 0.5 + 0.5)
        for l, (du, dv) in zip(f.loops, ((-0.01, -0.01), (0.01, -0.01), (0, 0.01))):
            l[uv].uv = (t + du, h + dv)
    b = mulib.Builder(); b.bm.free(); b.bm = bm; b.uv = uv
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('ForceField', tex, nrm, glow, spec=0.5, shininess=0.6)
    model = mulib.root('model')
    b = base(); clear = prongs(b); tris = b.tris()
    mulib.mesh_object('base', b.bm, mat, model)
    c = crystal(); tris += c.tris()
    cob = mulib.mesh_object('crystal', c.bm, mat, model); cob.location = (0, 0, CRYSTAL_Z)
    allpts = [p for k in range(3) for p in prong_pts(math.pi / 2 + 2 * math.pi * k / 3)]
    top = max(p.z for p in allpts) + PRONG_R1 * 1.2
    rmax = max(math.hypot(p.x, p.y) for p in allpts) + PRONG_R0
    print(f'Force field: {tris} triangles; {top:.3f} m tall, base {2 * BASE_R:.2f} m across, prongs out to r {rmax:.3f}; '
          f'crystal clearance {clear * 100:.1f} cm.')
    pts = [Vector((BASE_R * math.cos(a), BASE_R * math.sin(a), z)) for a in [2 * math.pi * k / 16 for k in range(16)] for z in (0, 0.075)]
    pts += [p + Vector((0, 0, PRONG_R1)) for p in allpts]
    pts += [Vector((0, 0, CRYSTAL_Z)) + Vector((math.cos(a), math.sin(a), 0)) * (CRYSTAL_R + 0.01) for a in [2 * math.pi * k / 12 for k in range(12)]]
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
            ('field-off.png', (1.0, -2.0, 1.0), glow_off, (0, 0, 0.33)),
            ('field-on.png', (1.0, -2.0, 1.0), glow_on, (0, 0, 0.33)),
            ('field-side.png', (2.1, -0.6, 0.45), glow_on, (0, 0, 0.33)),
            ('field-top.png', (0.3, -0.6, 2.0), glow_off, (0, 0, 0.3)),
        ])


main()
