"""Cloaking Device, a "prism ring emitter": a dark bevelled hexagonal base carrying a raised octagonal plinth, on which
eight pale blue-grey crystal prisms (triangular, pointed, leaning outwards) stand in gunmetal sockets round a central
lens emitter in a collar. The prisms glow faint blue while the cloak is on and the lens pulses (ModuleFFWStateGlow on
"prisms" and "emitter").

Run with tools/model.py CloakingDevice. Writes model.mu, CloakingDevice.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its base, at the origin, and stands out of the hull along +Z; its top (along the hull)
is +Y. Transforms: "prisms" (empty at the origin holding the eight prism meshes), "emitter" (the lens, origin at the
centre of its foot on the hub). Texture (1024 x 1024): u 0-0.5, v 0.5-1 a crystal face (painted: across the face, up
it); u 0.5-1, v 0.5-1 the lens (painted, the dome mapped from above); u 0-1, v 0.25-0.5 the plinth's top (painted:
panel seams; mapped from above); v 0-0.25 swatches in eight columns (see SW).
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
HEX_R = 0.30                    # the hexagonal base: corner radius (0.52 m across the flats, 0.6 m across corners)
HEX_H, HEX_TOP = 0.045, 0.065   # its upright sides, then a bevel up to its top
HEX_IN = 0.27                   # the bevel's inner edge
OCT_R, OCT_TOP = 0.235, 0.09    # the octagonal plinth (corner radius) on the base
PRISM_R = 0.175                 # the prisms' feet (from the axis)
PRISM_H, PRISM_TIP = 0.115, 0.05   # a prism's straight sides, then its pointed tip
PRISM_OUT, PRISM_IN, PRISM_W = 0.04, 0.025, 0.036   # its triangle: apex out, back corners in, half-width
LEAN = math.radians(20)         # outwards
HUB_R, HUB_TOP = 0.1, 0.115     # the collar round the lens
LENS_R, LENS_H = 0.078, 0.05    # the lens dome (in the collar, its foot at HUB_TOP - 0.012)
LENS_Z = HUB_TOP - 0.012
SEG = 40
SW = {'charcoal': 0, 'gunmetal': 1, 'dark': 2, 'steel': 3, 'socket': 4, 'yellow': 5}
CHARCOAL = np.array([0.13, 0.135, 0.145]); GUNMETAL = np.array([0.26, 0.275, 0.29])
CRYSTAL = np.array([0.56, 0.66, 0.8])
GLOW = np.array([120, 180, 255]) / 255


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def top_uv(x, y): return (0.5 + x / (2 * OCT_R) * 0.98, 0.375 + y / (2 * OCT_R) * 0.235)   # (the plinth's top, squashed)
def crystal_uv(s, t): return (0.02 + 0.46 * s, 0.52 + 0.46 * t)
def lens_uv(f, a): return (0.75 + 0.235 * f * math.sin(a), 0.75 + 0.235 * f * math.cos(a))

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 40, 71)
    # A crystal face (u 0-0.5, v 0.5-1): pale blue-grey, lighter up it, broad clouded bands (inclusions) slanting
    # across; it glows most at its edges and towards the tip.
    cr = (u < 0.5) & (v >= 0.5)
    s = np.clip((u - 0.02) / 0.46, 0, 1); t = np.clip((v - 0.52) / 0.46, 0, 1)
    cloud = mulib.value_noise(N, N, 6, 72)
    band = 0.5 + 0.5 * np.sin((s * 1.3 + t * 2.2) * 2 * math.pi + cloud * 3)
    col = CRYSTAL * (0.78 + 0.22 * t)[..., None] * (0.9 + 0.12 * band)[..., None]
    edge = np.clip(1 - np.minimum(s, 1 - s) / 0.12, 0, 1)
    col = col + (np.array([0.92, 0.96, 1.0]) - col) * (0.5 * edge)[..., None]
    alb[cr] = col[cr]; gl[cr] = 0.9
    glow = np.clip(0.45 + 0.25 * band + 0.35 * edge + 0.25 * t, 0, 1)
    em[cr] = (np.array([0.85, 0.92, 1.0]) * glow[..., None])[cr]
    # The lens (u 0.5-1, v 0.5-1): a glassy blue-white dome, concentric rings, a bright core.
    ln = (u >= 0.5) & (v >= 0.5)
    lr = np.hypot(u - 0.75, v - 0.75) / 0.235
    ring = (np.abs(lr - 0.45) < 0.06) | (np.abs(lr - 0.75) < 0.06)
    lc = np.array([0.55, 0.68, 0.85]) * (1.1 - 0.5 * lr)[..., None]
    lc[ring] = (0.32, 0.4, 0.52)
    lc[lr < 0.2] = (0.9, 0.95, 1.0)
    alb[ln] = np.clip(lc, 0, 1)[ln]; gl[ln] = 0.95
    lg = np.clip(1.15 - 0.75 * lr, 0.25, 1)
    lg = np.where(ring, lg * 0.45, lg)
    em[ln] = (np.array([0.9, 0.95, 1.0]) * lg[..., None])[ln]
    # The plinth's top (v 0.25-0.5): gunmetal, eight panels (one under each prism) in two tones, a darker ring round
    # the collar.
    pt = (v >= 0.25) & (v < 0.5)
    px_ = (u - 0.5) / 0.98 * 2 * OCT_R; py_ = (v - 0.375) / 0.235 * 2 * OCT_R
    sector = np.floor((np.arctan2(py_, px_) / (2 * np.pi) * 8 + 0.5) % 8)
    tone = np.where(sector % 2 == 0, 1.0, 0.82)
    alb[pt] = (GUNMETAL * (tone * (0.92 + 0.12 * grain))[..., None])[pt]; gl[pt] = 0.5
    inner = pt & (np.hypot(px_, py_) < HUB_R + 0.03)
    alb[inner] = CHARCOAL; hg[inner] = -1
    # Swatches.
    w = N // 8
    for nm, c, g in (('charcoal', CHARCOAL, 0.35), ('gunmetal', GUNMETAL, 0.5), ('dark', (0.07, 0.07, 0.08), 0.4),
                     ('steel', (0.5, 0.52, 0.55), 0.6), ('socket', (0.2, 0.21, 0.23), 0.55), ('yellow', (0.8, 0.62, 0.12), 0.4)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.92 + 0.12 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    hg += grain * 0.6
    main = mulib.save_png('CloakingDevice', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('CloakingDevice_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('CloakingDevice_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def upright(bm):
    """Turn geometry built round the Y axis (revolve's) to stand along +Z: y becomes z, z becomes -y."""
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def merge(b, other):
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def base():
    """The hex base, the octagonal plinth and the lens collar (static). Built along Y, turned upright."""
    b = mulib.Builder()
    rings = revolve(b, [(0.0, HEX_R), (HEX_H, HEX_R)], sw_any('charcoal'), False, 0, 0, 6)
    cap(b, rings[0], (0, 0, 0), sw('dark'), Vector((0, -1, 0)))
    rings = revolve(b, [(HEX_H, HEX_R), (HEX_TOP, HEX_IN)], sw_any('gunmetal'), False, 0, 0, 6)   # (the bevel; welded below)
    # The hex top between the bevel and the plinth: a flat ring from the hexagon in to the octagon.
    hexring = rings[-1]
    octp = [(HEX_TOP, OCT_R), (OCT_TOP - 0.01, OCT_R), (OCT_TOP, OCT_R - 0.012)]
    th = [2 * math.pi * (j + 0.5) / 8 for j in range(8)]          # (the octagon's corners between the prisms)
    oct_rings = [[b.v(mulib.P(y, r, a)) for a in th] for y, r in octp]
    for i in range(len(octp) - 1):
        for j in range(8):
            j2 = (j + 1) % 8
            b.face([oct_rings[i][j], oct_rings[i + 1][j], oct_rings[i + 1][j2], oct_rings[i][j2]], [sw('gunmetal', j / 8)] * 4, False,
                   mulib.P(0, 1, (th[j] + th[j2]) / 2) if i == 0 else Vector((0, 1, 0)) + mulib.P(0, 1, (th[j] + th[j2]) / 2))
    # The flat between hexagon and octagon: fill with triangles fanned from each corner (a bridge of two rings).
    ring_fill(b, hexring, oct_rings[0], HEX_TOP, sw('charcoal'))
    # The plinth's top: from the octagon in to the collar, painted panels.
    hub_th = [2 * math.pi * j / SEG for j in range(SEG)]
    hub0 = [b.v(mulib.P(OCT_TOP, HUB_R, a)) for a in hub_th]
    ring_fill(b, oct_rings[-1], hub0, OCT_TOP, None)
    # The collar up round the lens, its lip inwards and down to the lens's foot.
    collar = [(OCT_TOP, HUB_R), (HUB_TOP, HUB_R), (HUB_TOP, LENS_R + 0.006), (LENS_Z, LENS_R + 0.006)]
    cr = revolve(b, collar, sw_any('socket'), False, 0, 0, SEG)
    cap(b, cr[-1], (0, LENS_Z, 0), sw('dark'), Vector((0, 1, 0)))
    upright(b.bm)
    # Its first ring duplicates hub0 (same places): weld them.
    bmesh.ops.remove_doubles(b.bm, verts=list(b.bm.verts), dist=1e-5)
    # Gunmetal sockets under the prisms, down over the plinth's edge.
    for k in range(8):
        a = 2 * math.pi * k / 8
        box(b, (PRISM_R * math.cos(a), PRISM_R * math.sin(a), OCT_TOP + 0.0075), (0.08, 0.1, 0.045), sw('socket'), radial(a))
    return b


def radial(a):
    return (Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0)), Vector((0, 0, 1)))


def ring_fill(b, outer, inner, y, uv):
    """A flat ring at height y (before upright: facing +Y) between two closed loops of verts, any counts; uv None:
    mapped from above as the plinth's top (in the upright frame: x, -z before turning = y after)."""
    def uvf(v): return uv if uv is not None else top_uv(v.co.x, -v.co.z)
    def ang(v): return math.atan2(v.co.z, v.co.x) % (2 * math.pi)
    pts = sorted([(ang(v), 0, v) for v in outer] + [(ang(v), 1, v) for v in inner], key=lambda p: p[0])
    # Walk round, making a triangle whenever either loop advances.
    o = sorted(outer, key=ang); i_ = sorted(inner, key=ang)
    no, ni = len(o), len(i_)
    io = ii = 0
    while io < no or ii < ni:
        ao = ang(o[(io + 1) % no]) + (2 * math.pi if io + 1 >= no else 0)
        ai = ang(i_[(ii + 1) % ni]) + (2 * math.pi if ii + 1 >= ni else 0)
        if (ao <= ai and io < no) or ii >= ni:
            tri = [o[io % no], o[(io + 1) % no], i_[ii % ni]]; io += 1
        else:
            tri = [o[io % no], i_[(ii + 1) % ni], i_[ii % ni]]; ii += 1
        b.face(tri, [uvf(v) for v in tri], False, Vector((0, 1, 0)))


def prism(a):
    """One crystal prism at angle a round the axis: a triangle (apex out) drawn up into a point, leaning outwards."""
    b = mulib.Builder()
    out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0)); up = Vector((0, 0, 1))
    lean = Matrix.Rotation(LEAN, 3, side)                           # (tips its top outwards: side x up = out)
    tri = [(PRISM_OUT, 0.0), (-PRISM_IN, PRISM_W), (-PRISM_IN, -PRISM_W)]
    foot = out * PRISM_R + up * (OCT_TOP + 0.005)
    def Q(r, s, z): return foot + lean @ (out * r + side * s + up * z)
    lo = [b.v(Q(r, s, -0.03)) for r, s in tri]
    hi = [b.v(Q(r, s, PRISM_H)) for r, s in tri]
    tip = b.v(Q(0.004, 0, PRISM_H + PRISM_TIP))
    t_sh = PRISM_H / (PRISM_H + PRISM_TIP)
    centre = foot + lean @ (up * PRISM_H * 0.5)
    for k in range(3):
        k2 = (k + 1) % 3
        q = [lo[k], lo[k2], hi[k2], hi[k]]
        b.face(q, [crystal_uv(0, 0), crystal_uv(1, 0), crystal_uv(1, t_sh), crystal_uv(0, t_sh)], False,
               sum((v.co for v in q), Vector()) / 4 - centre)
        t = [hi[k], hi[k2], tip]
        b.face(t, [crystal_uv(0, t_sh), crystal_uv(1, t_sh), crystal_uv(0.5, 1)], False,
               sum((v.co for v in t), Vector()) / 3 - centre)
    b.face(lo, [crystal_uv(0.5, 0)] * 3, False, -(lean @ up))
    return b


def lens():
    """The lens dome (frame: origin at its foot's centre, on the axis): a short rim, then a dome."""
    b = mulib.Builder()
    prof = [(0.0, LENS_R), (0.008, LENS_R)] + [(0.008 + LENS_H * math.sin(math.pi / 2 * k / 6), LENS_R * math.cos(math.pi / 2 * k / 6))
                                              for k in range(1, 6)]
    ytop = 0.008 + LENS_H
    def uvf(y, a):
        r = dict(prof).get(y, LENS_R)
        return lens_uv(r / LENS_R, a)
    rings = revolve(b, prof, uvf, True, 0, 0, SEG)
    cap(b, rings[-1], (0, ytop, 0), lens_uv(0, 0), Vector((0, 1, 0)))
    for f in b.bm.faces: f.smooth = True
    upright(b.bm)
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('CloakingDevice', tex, nrm, glow, spec=0.45, shininess=0.55)
    model = mulib.root('model')
    b = base(); tris = b.tris()
    mulib.mesh_object('base', b.bm, mat, model)
    prisms = mulib.empty('prisms', model, (0, 0, 0))
    for k in range(8):
        p = prism(2 * math.pi * k / 8); tris += p.tris()
        mulib.mesh_object(f'prism{k}', p.bm, mat, prisms)
    ln = lens(); tris += ln.tris()
    mulib.mesh_object('emitter', ln.bm, mat, model).location = (0, 0, LENS_Z)
    top = OCT_TOP + 0.005 + (PRISM_H + PRISM_TIP) * math.cos(LEAN)
    print(f'Cloaking device: {tris} triangles; {top:.3f} m tall, {2 * HEX_R:.2f} m across the corners.')
    pts = [Vector((HEX_R * math.cos(a), HEX_R * math.sin(a), z)) for a in [2 * math.pi * k / 6 for k in range(6)] for z in (0, HEX_H)]
    rt = PRISM_R + (PRISM_H + PRISM_TIP) * math.sin(LEAN)
    pts += [Vector((rt * math.cos(a), rt * math.sin(a), top)) for a in [2 * math.pi * k / 8 for k in range(8)]]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*GLOW, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def glow_on(): bsdf.inputs['Emission Strength'].default_value = 3.0
        def glow_off(): bsdf.inputs['Emission Strength'].default_value = 0.0
        mulib.render_previews(o['preview'], [
            ('cloak-off.png', (0.9, -1.6, 1.0), glow_off, (0, 0, 0.1)),
            ('cloak-on.png', (0.9, -1.6, 1.0), glow_on, (0, 0, 0.1)),
            ('cloak-side.png', (1.6, -0.7, 0.35), glow_on, (0, 0, 0.1)),
            ('cloak-top.png', (0.15, -0.35, 1.5), glow_off, (0, 0, 0.1)),
        ])


main()
