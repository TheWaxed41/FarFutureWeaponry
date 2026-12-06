"""The Gauss cannon itself, shared by models/GaussCannon (the fixed gun) and models/GaussTurret (the same gun in a
gyroscope gimbal).

The design (the user's choice): a twin-rail railgun. A chamfered gunmetal breech box at the back, navy-blue panels on
its sides (the Bobrigh name on them) and a low capacitor block on top; from its front two flat parallel rails (0.1 m
thick, 0.15 m tall, 0.1 m apart) run 2.35 m to the muzzle, their ends chamfered. Four chunky clamp collars wrap the
pair; between them the gap is open above and below, and down it runs a glowing blue core ("railGlow"), recessed 3 cm.
The fixed gun sits on a low saddle (a slab under the breech and a sloped block under the rails' roots).
The "Hidden" variant is a smooth fairing over all of it (a rounded box, tapering forward, open at the muzzle where the
rail ends show) on the same saddle.

Axes (Blender, the cannon's own frame): +Y forward (the bore), +Z up (away from the hull), origin at the attach point on
the hull, under the gun's centre of mass. The bore (the middle of the rail gap) is at z = BORE_Z.

Texture (1024 x 1024): u 0-1, v 0.5-0.75 the breech side panel (u along the gun, v up it); v 0.25-0.5 the fairing
(u along it, v round it from the top); v 0.75-1 unused; v 0-0.25 swatches in eight columns (see SW). The emissive map is
black except the 'glow' swatch (white: ModuleFFWStateGlow multiplies it by its colour).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib

# Sizes (m), the cannon's frame.
BR_Y0, BR_Y1 = -1.25, -0.35            # the breech box (back, front)
BR_X = 0.20                            # its half width
BR_Z0, BR_Z1 = 0.10, 0.44              # its bottom and top
BR_CH = 0.04                           # its chamfer
CAP_Y0, CAP_Y1, CAP_X, CAP_Z1 = -1.10, -0.50, 0.13, 0.50   # the capacitor block on top
RAIL_X0, RAIL_X1 = 0.05, 0.15          # each rail's inner and outer face
RAIL_Z0, RAIL_Z1 = 0.225, 0.375        # rails' bottom and top
RAIL_Y0, RAIL_Y1 = -0.40, 1.95         # from inside the breech to the muzzle
RAIL_CH = 0.04                         # the chamfer on the rail ends (top and bottom)
BORE_Z = (RAIL_Z0 + RAIL_Z1) / 2       # 0.30
GLOW_X, GLOW_Z0, GLOW_Z1 = 0.049, 0.255, 0.345   # the glowing core in the gap (3 cm below the rails' top and bottom)
GLOW_Y0, GLOW_Y1 = -0.36, 1.90
CLAMPS = (0.45, 0.95, 1.45, 1.80)      # clamp collars (centre y)
CL_X, CL_Z0, CL_Z1, CL_L, CL_CH = 0.19, 0.19, 0.41, 0.14, 0.03
SAD_X, SAD_Y0, SAD_Y1, SAD_Z1 = 0.17, -1.20, -0.30, 0.11    # the saddle slab under the breech
SUP_X, SUP_Y0, SUP_Y1, SUP_Z1, SUP_TOPY = 0.13, -0.40, 0.42, 0.24, 0.20   # the sloped support under the rails
MUZZLE = Vector((0, RAIL_Y1 + 0.03, BORE_Z))   # fireTransform
HOUSING_MOUTH = 1.80                   # where the fairing ends
GLOW = (80, 160, 255)                  # suggested glow colour (0-255)

SW = {'gun': 0, 'dark': 1, 'navy': 2, 'steel': 3, 'black': 4, 'glow': 5, 'base': 6, 'lnavy': 7}
GUN = np.array([0.22, 0.23, 0.25]); DARK = np.array([0.12, 0.125, 0.135]); NAVY = np.array([0.09, 0.15, 0.34])
STEEL = np.array([0.42, 0.44, 0.47]); BASE = np.array([0.17, 0.18, 0.2]); LNAVY = np.array([0.16, 0.26, 0.5])
GLOW_ALB = np.array([0.3, 0.6, 1.0])


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)


def panel_uv(y, z, flip=False):
    """The breech's side panel: y along it, z up it (flip: backwards along it, for the -X side, so the name reads)."""
    s = (y - (BR_Y0 + BR_CH)) / (BR_Y1 - BR_Y0 - 2 * BR_CH); t = (z - (BR_Z0 + BR_CH)) / (BR_Z1 - BR_Z0 - 2 * BR_CH)
    return (0.005 + 0.99 * (1 - s if flip else s), 0.505 + 0.24 * t)


H_Y0, H_Y1 = -1.38, HOUSING_MOUTH
def housing_uv(y, a): return (0.005 + 0.99 * (y - H_Y0) / (H_Y1 - H_Y0), 0.255 + 0.24 * a / (2 * math.pi))

# ---------------------------------------------------------------- texture

def texture(out, name):
    """Paint the atlas; returns (main, normal, emissive) images, saved as <name>.png, <name>_NRM.png, <name>_Emissive.png."""
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.45, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 40, 23)
    tone = (0.93 + 0.1 * grain)[..., None]
    alb[:] = GUN * tone
    # The breech side panel (v 0.5-0.75): a navy panel inset 6 cm from a gunmetal frame, BOBRIGH on it.
    pan = (v >= 0.5) & (v < 0.75)
    py = BR_Y0 + BR_CH + (u - 0.005) / 0.99 * (BR_Y1 - BR_Y0 - 2 * BR_CH)          # (m)
    pz = BR_Z0 + BR_CH + (v - 0.505) / 0.24 * (BR_Z1 - BR_Z0 - 2 * BR_CH)
    m = 0.06
    inner = pan & (py > BR_Y0 + BR_CH + m) & (py < BR_Y1 - BR_CH - m) & (pz > BR_Z0 + BR_CH + m * 0.6) & (pz < BR_Z1 - BR_CH - m * 0.6)
    alb[inner] = (NAVY * tone)[inner]; gl[inner] = 0.55
    hg[inner] = 1.0
    px_y = 0.99 * N / (BR_Y1 - BR_Y0 - 2 * BR_CH); px_z = 0.24 * N / (BR_Z1 - BR_Z0 - 2 * BR_CH)
    cell = 0.014                                                       # one font pixel (m): letters ~10 cm tall
    text = 'BOBRIGH'
    tw = len(text) * 6 * cell
    x0 = (0.005 + 0.99 * ((BR_Y0 + BR_Y1) / 2 - tw / 2 - (BR_Y0 + BR_CH)) / (BR_Y1 - BR_Y0 - 2 * BR_CH)) * N
    ym = (0.505 + 0.24 * ((BR_Z0 + BR_Z1) / 2 - (BR_Z0 + BR_CH)) / (BR_Z1 - BR_Z0 - 2 * BR_CH)) * N
    mulib.stencil(alb, text, x0, ym, cell * px_y, cell * px_z, (0.62, 0.66, 0.72))
    # The fairing (v 0.25-0.5): gunmetal, a broad navy stripe along each side, a darker belly.
    hs = (v >= 0.25) & (v < 0.5)
    ang = (v - 0.255) / 0.24 * 2 * math.pi                             # from the top
    side = hs & (np.abs(np.abs(ang - math.pi) - math.pi / 2) < 0.42)
    alb[side] = (NAVY * tone)[side]; gl[side] = 0.55
    belly = hs & (np.abs(ang - math.pi) < 0.55)
    alb[belly] = (DARK * 1.4 * tone)[belly]
    hy = H_Y0 + (u - 0.005) / 0.99 * (H_Y1 - H_Y0)
    band = hs & (np.abs(hy - 0.3) < 0.07)                              # a light navy band round it near the middle
    alb[band] = (LNAVY * tone)[band]
    # Swatches (v 0-0.25).
    w = N // 8
    for nm, c, g in (('gun', GUN, 0.45), ('dark', DARK, 0.4), ('navy', NAVY, 0.55), ('steel', STEEL, 0.65),
                     ('black', (0.03, 0.03, 0.035), 0.2), ('glow', GLOW_ALB, 0.3), ('base', BASE, 0.4), ('lnavy', LNAVY, 0.55)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * tone[:N // 4, k * w:(k + 1) * w]
        gl[:N // 4, k * w:(k + 1) * w] = g
    k = SW['glow']
    em[:N // 4, k * w:(k + 1) * w] = 1.0
    hg += grain * 0.5
    main = mulib.save_png(name, np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png(name + '_NRM', mulib.normal_map(hg, 0.5), out, data=True, shrink_by=2)
    glow = mulib.save_png(name + '_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow


def material(out, name):
    """The part's one material (KSP/Emissive/Bumped Specular), its _EmissiveColor at 0.4 of the glow colour so the glow
    reads in the editor before the plugin drives it. Returns (material, emissive image)."""
    tex, nrm, glow = texture(out, name)
    mat = mulib.ksp_material(name, tex, nrm, glow, spec=0.45, shininess=0.45)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor':
            it.value = (0.4 * GLOW[0] / 255, 0.4 * GLOW[1] / 255, 0.4 * GLOW[2] / 255, 1)
    return mat, glow


def preview_glow(mat, glow, strength=2.0):
    """Light the glow in the Cycles previews (the emissive map times the glow colour)."""
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
    mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
    mix.inputs[2].default_value = (GLOW[0] / 255, GLOW[1] / 255, GLOW[2] / 255, 1)
    nt.links.new(te.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = strength

# ---------------------------------------------------------------- geometry helpers

def cbox(b, lo, hi, ch, uvf, ch_end=None):
    """A box from lo to hi with its edges chamfered by ch (the four along Y by ch, the end edges by ch_end, default ch).
    uvf(normal, point) gives each corner's UV (so a face can map a painted region)."""
    ce = ch if ch_end is None else ch_end
    x0, y0, z0 = lo; x1, y1, z1 = hi
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    def octo(ax, az, c):
        if c <= 1e-6: return [(ax, az), (-ax, az), (-ax, -az), (ax, -az)]
        return [(ax, az - c), (ax - c, az), (-ax + c, az), (-ax, az - c), (-ax, -az + c), (-ax + c, -az), (ax - c, -az), (ax, -az + c)]
    ax, az = (x1 - x0) / 2, (z1 - z0) / 2
    full = octo(ax, az, ch)
    inset = octo(ax - ce, az - ce, max(ch - ce, 0.25 * ch)) if ce > 0 else full
    rings = []
    for y, prof in ((y0, inset), (y0 + ce, full), (y1 - ce, full), (y1, inset)) if ce > 0 else ((y0, full), (y1, full)):
        rings.append([b.v(Vector((cx + px, y, cz + pz))) for px, pz in prof])
    c = Vector(((x0 + x1) / 2, (y0 + y1) / 2, cz))
    def face(vs):
        pts = [v.co.copy() for v in vs]
        mid = sum(pts, Vector()) / len(pts)
        f = b.bm.faces.new(vs); f.smooth = False; f.normal_update()
        if f.normal.dot(mid - c) < 0: f.normal_flip()
        for loop in f.loops: loop[b.uv].uv = uvf(f.normal, loop.vert.co)
    for i in range(len(rings) - 1):
        k = len(rings[i])
        for j in range(k):
            j2 = (j + 1) % k
            face([rings[i][j], rings[i][j2], rings[i + 1][j2], rings[i + 1][j]])
    face(rings[0]); face(rings[-1])


def uv_by(main, **faces):
    """A cbox uvf: the swatch `main`, or per-face swatches for faces pointing along +x/-x/+y/-y/+z/-z (keys px, nx...)."""
    def f(n, p):
        for k, ax, s in (('px', 0, 1), ('nx', 0, -1), ('py', 1, 1), ('ny', 1, -1), ('pz', 2, 1), ('nz', 2, -1)):
            if k in faces and n[ax] * s > 0.9:
                r = faces[k]
                return r(n, p) if callable(r) else sw(r)
        return sw(main)
    return f


def xprism(b, poly, x0, x1, uv_side, uv_edge):
    """A plate: the convex polygon [(y, z)] extruded along x from x0 to x1. uv_side, uv_edge: callables (n, p) -> uv."""
    n = len(poly)
    cy = sum(p[0] for p in poly) / n; cz = sum(p[1] for p in poly) / n
    c = Vector(((x0 + x1) / 2, cy, cz))
    def face(pts, uvf):
        f = b.bm.faces.new([b.v(p) for p in pts]); f.smooth = False; f.normal_update()
        if f.normal.dot(sum(pts, Vector()) / len(pts) - c) < 0: f.normal_flip()
        for loop in f.loops: loop[b.uv].uv = uvf(f.normal, loop.vert.co)
    for x in (x0, x1):
        face([Vector((x, y, z)) for y, z in poly], uv_side)
    for j in range(n):
        (ya, za), (yb, zb) = poly[j], poly[(j + 1) % n]
        face([Vector((x0, ya, za)), Vector((x0, yb, zb)), Vector((x1, yb, zb)), Vector((x1, ya, za))], uv_edge)


def S(name): return lambda n, p: sw(name)

# ---------------------------------------------------------------- the gun

def saddle(b):
    """The low saddle on the hull: a slab under the breech, a sloped block under the rails' roots (1 cm into the hull)."""
    cbox(b, (-SAD_X, SAD_Y0, -0.01), (SAD_X, SAD_Y1, SAD_Z1), 0.03, uv_by('base'))
    xprism(b, [(SUP_Y0, -0.01), (SUP_Y1, -0.01), (SUP_TOPY, SUP_Z1), (SUP_Y0, SUP_Z1)], -SUP_X, SUP_X, S('base'), S('dark'))


def rails(b, y0=RAIL_Y0):
    """The two rails (outer faces gunmetal, top and bottom steel, inner faces dark), their ends chamfered."""
    poly = [(y0, RAIL_Z0), (RAIL_Y1 - RAIL_CH, RAIL_Z0), (RAIL_Y1, RAIL_Z0 + RAIL_CH), (RAIL_Y1, RAIL_Z1 - RAIL_CH),
            (RAIL_Y1 - RAIL_CH, RAIL_Z1), (y0, RAIL_Z1)]
    def edge(n, p): return sw('steel') if abs(n.z) > 0.9 else sw('dark')
    for s in (-1, 1):
        x0, x1 = (RAIL_X0, RAIL_X1) if s > 0 else (-RAIL_X1, -RAIL_X0)
        def side(n, p, s=s): return sw('gun') if n.x * s > 0 else sw('dark')
        xprism(b, poly, x0, x1, side, edge)


def gun(with_saddle=True):
    """The bare gun (no glow) as a Builder, in the cannon's frame."""
    b = mulib.Builder()
    # The breech: navy panels on its sides, a navy back, a dark front.
    side = lambda n, p: panel_uv(p.y, p.z, n.x < 0)
    cbox(b, (-BR_X, BR_Y0, BR_Z0), (BR_X, BR_Y1, BR_Z1), BR_CH, uv_by('gun', px=side, nx=side, ny='navy', py='dark'))
    # The capacitor block on top (navy top), and a back plate (a chunky rim round the breech's back end).
    cbox(b, (-CAP_X, CAP_Y0, BR_Z1 - 0.02), (CAP_X, CAP_Y1, CAP_Z1), 0.025, uv_by('dark', pz='lnavy'))
    cbox(b, (-BR_X - 0.02, BR_Y0 - 0.02, BR_Z0 - 0.01), (BR_X + 0.02, BR_Y0 + 0.1, BR_Z1 + 0.02), 0.04, uv_by('dark', ny='navy'))
    # A collar where the rails leave the breech.
    cbox(b, (-CL_X - 0.01, BR_Y1 - 0.02, CL_Z0 - 0.01), (CL_X + 0.01, BR_Y1 + 0.1, CL_Z1 + 0.01), 0.035, uv_by('dark'))
    rails(b)
    for y in CLAMPS:
        cbox(b, (-CL_X, y - CL_L / 2, CL_Z0), (CL_X, y + CL_L / 2, CL_Z1), CL_CH, uv_by('gun', pz='navy', nz='navy'))
    if with_saddle: saddle(b)
    return b


def glow_core():
    """The glowing core down the rail gap (its own object, 'railGlow')."""
    b = mulib.Builder()
    cbox(b, (-GLOW_X, GLOW_Y0, GLOW_Z0), (GLOW_X, GLOW_Y1, GLOW_Z1), 0.0, uv_by('glow'))
    return b


def housing():
    """The 'Hidden' fairing: a rounded box lofted over the breech and rails, open at the muzzle (dark inside, the rail
    ends showing), on the same saddle."""
    b = mulib.Builder()
    seg = 32
    # (y, half width, half height, centre z)
    secs = [(-1.38, 0.10, 0.08, 0.27), (-1.35, 0.18, 0.15, 0.27), (-1.29, 0.225, 0.195, 0.27), (-1.18, 0.245, 0.215, 0.27),
            (-0.35, 0.245, 0.215, 0.27), (0.25, 0.235, 0.19, 0.28), (0.9, 0.225, 0.165, 0.295), (1.5, 0.22, 0.155, 0.30),
            (HOUSING_MOUTH - 0.03, 0.218, 0.152, 0.30)]
    lip = [(HOUSING_MOUTH - 0.03, 0.218, 0.152, 0.30), (HOUSING_MOUTH, 0.205, 0.14, 0.30), (HOUSING_MOUTH, 0.19, 0.125, 0.30)]
    inside = [(HOUSING_MOUTH, 0.19, 0.125, 0.30), (HOUSING_MOUTH - 0.12, 0.19, 0.125, 0.30)]
    th = [2 * math.pi * j / seg for j in range(seg)]
    def se(c): return math.copysign(abs(c) ** 0.5, c)
    def ring(s): y, a, h, zc = s; return [b.v(Vector((a * se(math.cos(t)), y, zc + h * se(math.sin(t))))) for t in th]
    def loft(sections, uvf, smooth, outward_sign):
        rings = [ring(s) for s in sections]
        for i in range(len(sections) - 1):
            y0, y1 = sections[i][0], sections[i + 1][0]
            for j in range(seg):
                j2 = (j + 1) % seg
                a0 = (th[j] - math.pi / 2) % (2 * math.pi); a1 = a0 + 2 * math.pi / seg
                q = [rings[i][j], rings[i][j2], rings[i + 1][j2], rings[i + 1][j]]
                mid = sum((v.co for v in q), Vector()) / 4
                axis = Vector((0, mid.y, sections[i][3]))
                b.face(q, [uvf(y0, a0), uvf(y0, a1), uvf(y1, a1), uvf(y1, a0)], smooth, (mid - axis) * outward_sign
                       if (mid - axis).length > 1e-4 else Vector((0, -1, 0)))
        return rings
    rs = loft(secs, housing_uv, True, 1)
    cap(b, rs[0], Vector((0, secs[0][0] - 0.005, secs[0][3])), sw('dark'), Vector((0, -1, 0)))
    # The lip: faces forward (the outward hint: forward).
    rl = [ring(s) for s in lip]
    for i in range(2):
        for j in range(seg):
            j2 = (j + 1) % seg
            b.face([rl[i][j], rl[i][j2], rl[i + 1][j2], rl[i + 1][j]], [sw('dark')] * 4, False, Vector((0, 1, 0.0)) if i else
                   Vector((0, 0.5, 0)) + (rl[i][j].co - Vector((0, rl[i][j].co.y, 0.30))).normalized())
    ri = loft(inside, sw_any('black'), True, -1)
    cap(b, ri[-1], Vector((0, inside[-1][0], 0.30)), sw('black'), Vector((0, 1, 0)))
    # The rail ends at the mouth, a dark filler in the gap between them.
    rails(b, y0=HOUSING_MOUTH - 0.14)
    cbox(b, (-GLOW_X, HOUSING_MOUTH - 0.12, GLOW_Z0), (GLOW_X, RAIL_Y1 - 0.05, GLOW_Z1), 0.0, uv_by('navy'))
    saddle(b)
    return b


def cap(b, ring, centre, uv, outward):
    c = b.v(Vector(centre))
    n = len(ring)
    for j in range(n):
        b.face([c, ring[j], ring[(j + 1) % n]], [uv] * 3, False, outward)


def mesh(name, b, mat, parent):
    """mulib.mesh_object, n-gons triangulated first (io_object_mu exports no tangents for a mesh with n-gons, and the
    bumped shaders need them)."""
    ng = [f for f in b.bm.faces if len(f.verts) > 4]
    if ng: bmesh.ops.triangulate(b.bm, faces=ng)
    return mulib.mesh_object(name, b.bm, mat, parent)


def body_points():
    """Corner points of the bare gun (for colliders and clearance checks), in the cannon's frame."""
    pts = []
    for lo, hi in (((-BR_X - 0.02, BR_Y0 - 0.02, BR_Z0 - 0.01), (BR_X + 0.02, BR_Y1 + 0.1, CAP_Z1)),
                   ((-CL_X, BR_Y1, CL_Z0), (CL_X, RAIL_Y1, CL_Z1))):
        pts += [Vector((x, y, z)) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]
    return pts


def build_gun(parent, mat, name='Body', with_saddle=True, location=(0, 0, 0)):
    """The bare gun as a mesh object `name` under parent (at location), with 'railGlow' as its child.
    Returns (gun object, glow object, triangles)."""
    g = gun(with_saddle); c = glow_core(); tris = g.tris() + c.tris()
    gob = mesh(name, g, mat, parent); gob.location = location
    glow = mesh('railGlow', c, mat, gob)
    return gob, glow, tris
