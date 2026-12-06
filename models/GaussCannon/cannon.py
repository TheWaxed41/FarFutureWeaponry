"""The Gauss cannon itself, shared by models/GaussCannon (the fixed gun) and models/GaussTurret (the same gun in a
gyroscope gimbal), plus the geometry/texture toolkit both use.

The design (the user's choice, detailed in round 3): a twin-rail railgun.
- The breech: a chamfered gunmetal block. On top a capacitor bank (eight navy cans with banded tops and ceramic
  terminals, in two groups on a tray between frame rails); two copper bus bars run over the terminals (ceramic support
  posts with clamps between the groups), then slope down over the front collar into copper feed blocks clamped on the
  rails' roots. Its +X side carries a big framed navy plate with BOBRIGH; its -X side a framed cooling-fin stack. At the
  back a stepped rear plate with a hazard-striped strip, a power socket and two heavy cables down into a junction box.
- The rails: two copper conductor bars (inner faces 10 cm apart) in gunmetal covers. Each cover is a top and a bottom
  strip with posts between: a row of side windows through which a glowing strip shows. The gap between the rails is
  open above and below; a glowing core runs down it, 2 cm below the conductors' tops. So the charge shows from the
  top, the sides and below.
- Three rail mounting clamps (navy bands over ceramic insulator liners, bolted), a front collar where the rails leave
  the breech, and a squared muzzle block (two cheeks, top and bottom bridges, side ports, front bolts) round the rail
  ends; the conductors run on inside the bore to 2 cm short of its face.
- The fixed gun sits on a saddle: a bolted base plate, a pedestal under the breech, a strut with gussets under the
  rails' roots. The "Hidden" variant is a faceted fairing over all of it (see GaussCannon/build.py).

Axes (Blender, the cannon's own frame): +Y forward (the bore), +Z up (away from the hull), origin at the attach point on
the hull. The bore (the middle of the rail gap) is at z = BORE_Z.

Texture (1024 x 1024): v 0-0.5 sixteen swatches (8 columns x 2 rows, see SW); u 0-0.5, v 0.5-0.75 the BOBRIGH plate.
Each flat face maps onto a whole swatch (F below), whose painted rim (worn edges, a bevel in the normal map) follows the
face's outline. The emissive map lights the 'glow' swatch only (white: ModuleFFWStateGlow multiplies it by its colour).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib

# ---------------------------------------------------------------- sizes (m), the cannon's frame
BORE_Z = 0.30                                    # the bore axis height
BR_Y0, BR_Y1 = -1.25, -0.35                      # the breech block (back, front)
BR_X, BR_Z0, BR_Z1, BR_CH = 0.20, 0.10, 0.44, 0.04
COL_Y0, COL_Y1, COL_X, COL_Z0, COL_Z1 = -0.37, -0.25, 0.212, 0.185, 0.415  # the front collar (12 mm proud of the breech's sides)
RAIL_Y0, RAIL_Y1 = -0.33, 1.95                   # the rails (from inside the collar to the muzzle face)
CD_X0, CD_X1, CD_Z0, CD_Z1 = 0.05, 0.085, 0.235, 0.365    # a copper conductor bar (x: inner face, outer)
CV_X1, CV_Z0, CV_Z1, CV_CH = 0.15, 0.225, 0.375, 0.02     # its cover (outer face, bottom, top, outer chamfer)
WIN_Z0, WIN_Z1 = 0.275, 0.325                    # the side windows (between the cover strips)
GS_X0, GS_X1, GS_Z0, GS_Z1 = 0.08, 0.105, 0.27, 0.33      # the glowing strip seen through them
CORE_X, CORE_Z0, CORE_Z1 = 0.04, 0.255, 0.345    # the glowing core in the gap (half width)
CLAMPS = (0.45, 0.90, 1.35)                      # rail clamps (centre y); the turret's inner ring crosses the first
CL_X, CL_Z0, CL_Z1, CL_L = 0.185, 0.185, 0.415, 0.09      # the clamp band (half length CL_L / 2)
LN_X, LN_Z0, LN_Z1, LN_L = 0.165, 0.205, 0.395, 0.13      # its ceramic liner
MZ_Y0, MZ_Y1 = 1.76, RAIL_Y1                     # the muzzle block
MZ_X0, MZ_X1, MZ_Z0, MZ_Z1 = 0.06, 0.19, 0.185, 0.415     # its cheeks (x: inner face, outer)
MUZZLE = Vector((0, RAIL_Y1 + 0.03, BORE_Z))     # fireTransform
CANS = [(sx * 0.10, y) for y in (-1.15, -1.01, -0.58, -0.44) for sx in (-1, 1)]   # capacitor cans (x, y)
CAN_R, CAN_Z0, CAN_Z1 = 0.06, 0.46, 0.60
BUS_X, BUS_Z0, BUS_Z1 = 0.10, 0.655, 0.68        # the bus bars' run over the terminals
BUS_Y0, BUS_YB = -1.21, -0.44                    # its back end, the bend
FEED_Y0, FEED_Y1 = -0.21, -0.09                  # the feed blocks on the rails' roots
POST_Y = -0.795                                  # the bus bars' ceramic support posts (between the can groups)
SAD_Y0, SAD_Y1, SAD_X = -1.56, 0.30, 0.21        # the saddle's base plate
STRUT_Y0, STRUT_Y1, STRUT_TOP = -0.40, 0.28, 0.232
GLOW = (80, 160, 255)                            # suggested glow colour (0-255)

# ---------------------------------------------------------------- atlas regions and faces

SW = {'gun': 0, 'gunlight': 1, 'gundark': 2, 'navy': 3, 'navydark': 4, 'steel': 5, 'copper': 6, 'recess': 7,
      'glow': 8, 'insulator': 9, 'bolt': 10, 'plate': 11, 'base': 12, 'fin': 13, 'cable': 14, 'hazard': 15}


def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for k, i in SW.items()}
REG['stencil'] = (0.005, 0.505, 0.495, 0.745)


def mid(name):
    r = REG[name]; return ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)


def newell(pts):
    n = Vector()
    for i, p in enumerate(pts):
        q = pts[(i + 1) % len(pts)]
        n += Vector(((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y)))
    return n.normalized()


def frame_for(n):
    up = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((0, 1, 0))
    v = (up - n * up.dot(n)).normalized()
    return v.cross(n), v                         # (u to the viewer's right, v up, seen looking at the face)


def F(b, pts, name, outward, bounds=None, frame=None, smooth=False):
    """A face through pts (flipped to face `outward`), mapped onto the whole of region `name` by projecting bounds
    (default its own points) onto the face's plane."""
    pts = [Vector(p) for p in pts]
    n = newell(pts)
    if n.dot(outward) < 0: pts.reverse(); n = -n
    fu, fv = frame or frame_for(n)
    bp = [Vector(p) for p in (bounds or pts)]
    us = [p.dot(fu) for p in bp]; vs = [p.dot(fv) for p in bp]
    u0, u1, v0, v1 = min(us), max(us), min(vs), max(vs)
    r = REG[name]
    uvs = [(r[0] + (r[2] - r[0]) * (p.dot(fu) - u0) / max(u1 - u0, 1e-6), r[1] + (r[3] - r[1]) * (p.dot(fv) - v0) / max(v1 - v0, 1e-6)) for p in pts]
    return b.face([b.v(p) for p in pts], uvs, smooth)


def poly(b, pts, name, outward, frame=None):
    """A convex polygon: one face up to quads, else a fan from its centre (all mapped over the whole polygon)."""
    pts = [Vector(p) for p in pts]
    if len(pts) <= 4: return F(b, pts, name, outward, frame=frame)
    c = sum(pts, Vector()) / len(pts)
    for i in range(len(pts)):
        F(b, [c, pts[i], pts[(i + 1) % len(pts)]], name, outward, pts, frame)


def loft(b, r0, r1, name, caps=True, capname=None, special=()):
    """A closed solid between two rings of points (same order): side quads and end caps, faces outward from its
    centre. special: [(direction, region)]: faces whose normal is within ~25 deg of direction use that region."""
    r0 = [Vector(p) for p in r0]; r1 = [Vector(p) for p in r1]
    c = (sum(r0, Vector()) + sum(r1, Vector())) / (2 * len(r0))
    def pick(pts, default):
        n = newell(pts)
        if n.dot(sum(pts, Vector()) / len(pts) - c) < 0: n = -n
        for d, reg in special:
            if n.dot(Vector(d)) > 0.9: return reg
        return default
    n = len(r0)
    for i in range(n):
        q = [r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]]
        F(b, q, pick(q, name), sum(q, Vector()) / 4 - c)
    if caps:
        for ring in (r0, r1):
            poly(b, ring, pick(ring, capname or name), sum(ring, Vector()) / n - c)


def cham(x0, x1, z0, z1, c):
    c = min(c, 0.4 * min(x1 - x0, z1 - z0))     # (a chamfer over half the box folds its end caps over themselves)
    if c <= 0: return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
    return [(x0 + c, z0), (x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c)]


def prism(b, pol, y0, y1, name, capname=None, M=None, special=()):
    """A prism along Y through the polygon pol [(x, z)] from y0 to y1 (M: then transformed)."""
    M = M or Matrix.Identity(4)
    loft(b, [M @ Vector((x, y0, z)) for x, z in pol], [M @ Vector((x, y1, z)) for x, z in pol], name, True, capname, special)


def blk(b, lo, hi, name, ch=0.0, capname=None, special=()):
    """A box from lo to hi, its long edges along Y chamfered by ch."""
    prism(b, cham(lo[0], hi[0], lo[2], hi[2], ch), lo[1], hi[1], name, capname, None, special)


def xprism(b, pol, x0, x1, name, capname=None, special=()):
    """A prism along X through the polygon pol [(y, z)] from x0 to x1."""
    loft(b, [Vector((x0, y, z)) for y, z in pol], [Vector((x1, y, z)) for y, z in pol], name, True, capname, special)


def axes_for(axis):
    a = Vector(axis).normalized()
    u = Vector((1, 0, 0)) if abs(a.x) < 0.9 else Vector((0, 1, 0))
    u = (u - a * u.dot(a)).normalized(); v = a.cross(u)
    return a, u, v


def nprism(b, c, axis, r, h0, h1, n, name, capname=None, rot=None):
    """An n-sided prism of circumradius r along the unit `axis` through c, from c + axis h0 to c + axis h1."""
    a, u, v = axes_for(axis)
    rot = math.pi / n if rot is None else rot
    ring = [u * (r * math.cos(rot + 2 * math.pi * k / n)) + v * (r * math.sin(rot + 2 * math.pi * k / n)) for k in range(n)]
    c = Vector(c)
    loft(b, [c + a * h0 + p for p in ring], [c + a * h1 + p for p in ring], name, True, capname)


def bolt(b, c, normal, r=0.014, h=0.012):
    """A hex bolt head standing on a surface at c (sunk 2 mm into it), facing `normal`."""
    nprism(b, c, normal, r, -0.002, h, 6, 'bolt')


def beam(b, p0, p1, side, hw, ht, name, ch=0.0):
    """A bar from p0 to p1: half width hw along `side`, half thickness ht across both (ends square)."""
    p0, p1 = Vector(p0), Vector(p1)
    a = (p1 - p0).normalized(); s = Vector(side); s = (s - a * s.dot(a)).normalized(); t = a.cross(s)
    pol = cham(-hw, hw, -ht, ht, ch)
    loft(b, [p0 + s * x + t * z for x, z in pol], [p1 + s * x + t * z for x, z in pol], name)


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)

# ---------------------------------------------------------------- texture

def texture(out, name):
    """Paint the atlas; returns (main, normal, emissive) images, saved as <name>.png, <name>_NRM.png, <name>_Emissive.png."""
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, 31); fine = mulib.value_noise(N, N, 160, 32)
    # Swatches: base colour, rim factor along the face edges (wear > 1, grime < 1), gloss.
    spec = {'gun': ((0.36, 0.37, 0.40), 1.35, 0.45), 'gunlight': ((0.47, 0.48, 0.51), 1.28, 0.45),
            'gundark': ((0.25, 0.26, 0.28), 1.5, 0.4), 'navy': ((0.17, 0.26, 0.50), 1.35, 0.55),
            'navydark': ((0.12, 0.18, 0.36), 1.45, 0.5), 'steel': ((0.62, 0.64, 0.67), 1.15, 0.7),
            'copper': ((0.74, 0.44, 0.26), 1.18, 0.8), 'recess': ((0.05, 0.052, 0.058), 1.0, 0.15),
            'glow': ((0.62, 0.82, 1.0), 1.0, 0.9), 'insulator': ((0.80, 0.78, 0.72), 0.86, 0.65),
            'bolt': ((0.52, 0.53, 0.56), 1.2, 0.6), 'plate': ((0.31, 0.32, 0.35), 1.4, 0.45),
            'base': ((0.29, 0.30, 0.32), 1.4, 0.4), 'fin': ((0.44, 0.45, 0.48), 1.2, 0.5),
            'cable': ((0.09, 0.09, 0.10), 1.6, 0.3), 'hazard': ((0.86, 0.68, 0.12), 0.9, 0.5)}
    for nm, (c, rim, g) in spec.items():
        i = SW[nm]; cc, rr = i % 8, i // 8
        x0, x1, y0, y1 = cc * N // 8, (cc + 1) * N // 8, rr * N // 4, (rr + 1) * N // 4
        r = REG[nm]
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = np.clip(((xx + 0.5) / N - r[0]) / (r[2] - r[0]), 0, 1); t = np.clip(((yy + 0.5) / N - r[1]) / (r[3] - r[1]), 0, 1)
        d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
        edge = np.clip(1 - d / 0.08, 0, 1) ** 1.5
        wear = edge * (0.6 + 0.8 * fine[y0:y1, x0:x1])
        col = np.array(c) * (0.9 + 0.14 * grain[y0:y1, x0:x1, None]) * (0.96 + 0.06 * t[..., None])
        if nm == 'hazard':                       # broad diagonal yellow/black stripes
            black = ((s * 3 + t * 1.2) % 1.0) < 0.5
            col[black] = np.array((0.06, 0.06, 0.065))
        col = col * (1 + (rim - 1) * np.clip(wear, 0, 1)[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g * (1 + 0.3 * edge)
        hg[y0:y1, x0:x1] = np.clip(d / 0.08, 0, 1) * 3 + grain[y0:y1, x0:x1] * 0.5
        if nm == 'glow':
            em[y0:y1, x0:x1] = np.array((0.88, 0.94, 1.0)) * (0.85 + 0.15 * (1 - edge))[..., None]
    # The BOBRIGH plate (u 0-0.5, v 0.5-0.75): navy with a worn gunmetal border, the name in pale grey, a thin bar under.
    H, Q = N // 2, N // 4
    st = np.zeros((Q, H, 3), np.float32)
    yy, xx = np.mgrid[0:Q, 0:H]
    s = (xx + 0.5) / H; t = (yy + 0.5) / Q
    d = np.minimum(np.minimum(s * 2, (1 - s) * 2), np.minimum(t, 1 - t))
    st[:] = np.array(spec['navy'][0]) * (0.9 + 0.14 * grain[H:H + Q, :H, None])
    border = d < 0.07
    st[border] = (np.array(spec['gun'][0]) * (1.1 + 0.3 * fine[H:H + Q, :H, None]))[border]
    mulib.stencil(st, 'BOBRIGH', 44, 140, 10.5, 13, (0.72, 0.75, 0.80))
    st[52:66, 44:H - 44] = (0.55, 0.58, 0.63)
    alb[H:H + Q, :H] = st; gl[H:H + Q, :H] = 0.55
    hg[H:H + Q, :H] = np.clip(d / 0.07, 0, 1) * 3
    alb[H:H + Q, H:] = spec['gun'][0]; alb[H + Q:] = spec['gun'][0]      # (unused)
    main = mulib.save_png(name, np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png(name + '_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png(name + '_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow


def material(out, name):
    """The part's one material (KSP/Emissive/Bumped Specular), its _EmissiveColor at 0.4 of the glow colour so the glow
    reads in the editor before the plugin drives it. Returns (material, emissive image)."""
    tex, nrm, glow = texture(out, name)
    mat = mulib.ksp_material(name, tex, nrm, glow, spec=0.45, shininess=0.5)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor':
            it.value = (0.4 * GLOW[0] / 255, 0.4 * GLOW[1] / 255, 0.4 * GLOW[2] / 255, 1)
    return mat, glow


def preview_glow(mat, glow, strength=3.0):
    """Light the glow in the Cycles previews (the emissive map times the glow colour)."""
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
    mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
    mix.inputs[2].default_value = (GLOW[0] / 255, GLOW[1] / 255, GLOW[2] / 255, 1)
    nt.links.new(te.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = strength

# ---------------------------------------------------------------- the gun

def windows():
    """The side windows along each rail: [(y0, y1)] between the collar, the clamps' liners and the muzzle block."""
    edges = [COL_Y1] + [y for c in CLAMPS for y in (c - LN_L / 2, c + LN_L / 2)] + [MZ_Y0]
    out = []
    for a, c in zip(edges[0::2], edges[1::2]):
        n = max(1, round((c - a - 0.035) / 0.145))
        w = (c - a - 0.035 * (n + 1)) / n
        out += [(a + 0.035 + i * (w + 0.035), a + 0.035 + i * (w + 0.035) + w) for i in range(n)]
    return out


def rails(b, y0=RAIL_Y0, y1=MZ_Y0 + 0.02):
    """The two rails: copper conductors (to 2 cm short of the muzzle face), gunmetal covers from y0 to y1: a top and a
    bottom strip, and posts (2 mm below the strips' outer face) between the windows."""
    wins = [w for w in windows() if w[0] >= y0 and w[1] <= y1]
    for s in (-1, 1):
        def X(x): return s * x
        cd = [(X(CD_X0), CD_Z0), (X(CD_X1), CD_Z0), (X(CD_X1), CD_Z1), (X(CD_X0), CD_Z1)]
        prism(b, cd, y0, RAIL_Y1 - 0.02, 'copper')
        top = [(X(CD_X1), WIN_Z1), (X(CV_X1), WIN_Z1), (X(CV_X1), CV_Z1 - CV_CH), (X(CV_X1 - CV_CH), CV_Z1), (X(CD_X1), CV_Z1)]
        bot = [(X(CD_X1), CV_Z0), (X(CV_X1 - CV_CH), CV_Z0), (X(CV_X1), CV_Z0 + CV_CH), (X(CV_X1), WIN_Z0), (X(CD_X1), WIN_Z0)]
        for pol in (top, bot): prism(b, pol, y0, y1, 'gun', 'gundark')
        posts = []; y = y0
        for w0, w1 in wins:
            if w0 > y + 1e-4: posts.append((y, w0))
            y = w1
        if y1 > y + 1e-4: posts.append((y, y1))
        for p0, p1 in posts:
            blk(b, (min(X(CD_X1), X(CV_X1 - 0.003)), p0, WIN_Z0 - 0.002), (max(X(CD_X1), X(CV_X1 - 0.003)), p1, WIN_Z1 + 0.002), 'gundark')


def clamp(b, y):
    """A rail clamp: a navy band over a ceramic liner (showing fore and aft of it), bolts on its top and sides."""
    blk(b, (-LN_X, y - LN_L / 2, LN_Z0), (LN_X, y + LN_L / 2, LN_Z1), 'insulator', 0.02)
    blk(b, (-CL_X, y - CL_L / 2, CL_Z0), (CL_X, y + CL_L / 2, CL_Z1), 'navy', 0.035, 'navydark')
    for x in (-0.11, 0.11):
        bolt(b, (x, y, CL_Z1), (0, 0, 1))
        bolt(b, (x, y, CL_Z0), (0, 0, -1))
    for s in (-1, 1):
        for z in (BORE_Z - 0.055, BORE_Z + 0.055):
            bolt(b, (s * CL_X, y, z), (s, 0, 0))


def muzzle(b):
    """The muzzle block round the rail ends: two cheeks, top and bottom bridges, side ports, bolts on its face."""
    for s in (-1, 1):
        x0, x1 = sorted((s * MZ_X0, s * MZ_X1))
        blk(b, (x0, MZ_Y0, MZ_Z0), (x1, MZ_Y1, MZ_Z1), 'gun', 0.03, 'gunlight')
        for y0 in (MZ_Y0 + 0.035, MZ_Y0 + 0.105):                 # two side ports (dark, framed by the cheek)
            xa, xb = sorted((s * (MZ_X1 - 0.004), s * (MZ_X1 + 0.006)))
            blk(b, (xa, y0, BORE_Z - 0.05), (xb, y0 + 0.05, BORE_Z + 0.05), 'recess')
        for z in (MZ_Z0 + 0.04, MZ_Z1 - 0.04):
            bolt(b, (s * (MZ_X1 - 0.04), MZ_Y1, z), (0, 1, 0))
    blk(b, (-0.075, MZ_Y0 + 0.01, BORE_Z + 0.07), (0.075, MZ_Y1 - 0.005, MZ_Z1 + 0.006), 'gunlight', 0.012)
    blk(b, (-0.075, MZ_Y0 + 0.01, MZ_Z0 - 0.006), (0.075, MZ_Y1 - 0.005, BORE_Z - 0.07), 'gunlight', 0.012)
    blk(b, (-MZ_X1 - 0.008, MZ_Y0 - 0.025, MZ_Z0 - 0.008), (MZ_X1 + 0.008, MZ_Y0 + 0.015, MZ_Z1 + 0.008), 'gundark', 0.04)


def breech(b, stencil=True):
    # ---- the block, the front collar (bolted), the rear plate
    blk(b, (-BR_X, BR_Y0, BR_Z0), (BR_X, BR_Y1, BR_Z1), 'gun', BR_CH, 'gundark')
    blk(b, (-COL_X, COL_Y0, COL_Z0), (COL_X, COL_Y1, COL_Z1), 'gunlight', 0.045, 'gundark')
    for sx in (-1, 1):
        for z in (COL_Z0 + 0.035, COL_Z1 - 0.035):
            bolt(b, (sx * 0.17, COL_Y1, z), (0, 1, 0))
    blk(b, (-0.175, BR_Y0 - 0.04, BR_Z0 + 0.03), (0.175, BR_Y0 + 0.005, BR_Z1 - 0.03), 'gundark', 0.035, 'plate')
    blk(b, (-0.12, BR_Y0 - 0.048, 0.345), (0.12, BR_Y0 - 0.035, 0.385), 'hazard', 0.0, 'hazard')
    for sx in (-1, 1):
        for z in (0.17, 0.37):
            bolt(b, (sx * 0.145, BR_Y0 - 0.04, z), (0, -1, 0))
    # ---- the power socket and its two cables down into a junction box on the base plate (fixed gun only: see cables)
    blk(b, (-0.10, BR_Y0 - 0.09, 0.17), (0.10, BR_Y0 - 0.035, 0.32), 'gunlight', 0.02, 'gundark')
    for sx in (-1, 1):
        nprism(b, (sx * 0.05, BR_Y0 - 0.09, 0.235), (0, -1, 0), 0.04, -0.005, 0.03, 8, 'gundark')
    # ---- +X: a framed plate (BOBRIGH on the fixed gun); -X: a framed cooling-fin stack
    py0, py1, pz0, pz1 = -1.17, -0.47, 0.165, 0.375
    for s in (-1, 1):
        xo = s * BR_X
        def xs(a, c): return tuple(sorted((xo + s * a, xo + s * c)))
        for lo_y, hi_y, lo_z, hi_z in ((py0 - 0.03, py1 + 0.03, pz0 - 0.028, pz0), (py0 - 0.03, py1 + 0.03, pz1, pz1 + 0.028),
                                       (py0 - 0.03, py0, pz0, pz1), (py1, py1 + 0.03, pz0, pz1)):
            xa, xb = xs(-0.003, 0.025)
            blk(b, (xa, lo_y, lo_z), (xb, hi_y, hi_z), 'gunlight', 0.006)
        if s > 0:
            xa, xb = xs(-0.004, 0.012)
            blk(b, (xa, py0, pz0), (xb, py1, pz1), 'navy', 0.0, None, [((1, 0, 0), 'stencil' if stencil else 'navy')])
        else:
            xa, xb = xs(-0.004, 0.004)
            blk(b, (xa, py0, pz0), (xb, py1, pz1), 'recess')
            n = 9
            for i in range(n):
                yc = py0 + 0.045 + i * (py1 - py0 - 0.09) / (n - 1)
                xa, xb = xs(-0.003, 0.04)
                blk(b, (xa, yc - 0.012, pz0 + 0.01), (xb, yc + 0.012, pz1 - 0.01), 'fin', 0.004)
    # ---- the capacitor bank: a tray between two frame rails, eight cans (banded tops, ceramic terminals)
    blk(b, (-0.165, -1.23, BR_Z1 - 0.005), (0.165, -0.37, BR_Z1 + 0.025), 'gundark', 0.01, 'plate')
    for s in (-1, 1):
        xa, xb = sorted((s * 0.163, s * 0.19))
        blk(b, (xa, -1.235, BR_Z1 - 0.03), (xb, -0.365, BR_Z1 + 0.075), 'gunlight', 0.008, 'gundark')
        for y in (-1.20, -0.795, -0.40):
            bolt(b, (s * 0.1765, y, BR_Z1 + 0.075), (0, 0, 1), 0.011, 0.01)
    for x, y in CANS:
        nprism(b, (x, y, 0), (0, 0, 1), CAN_R, CAN_Z0 - 0.01, CAN_Z1, 12, 'navy', 'navydark')
        nprism(b, (x, y, 0), (0, 0, 1), CAN_R + 0.005, CAN_Z1 - 0.025, CAN_Z1 + 0.012, 12, 'gunlight', 'gundark')
        nprism(b, (x, y, 0), (0, 0, 1), 0.026, CAN_Z1 + 0.008, BUS_Z0 + 0.004, 8, 'insulator')
        if abs(y - BUS_YB) > 0.04:          # (the front cans' nuts are inside the bend blocks: their tops would z-fight)
            nprism(b, (x, y, 0), (0, 0, 1), 0.024, BUS_Z1 - 0.002, BUS_Z1 + 0.014, 6, 'bolt')
    # ---- the bus bars: along the terminals, down over the collar into the feed blocks; ceramic posts with clamps
    bz = (BUS_Z0 + BUS_Z1) / 2; ht = (BUS_Z1 - BUS_Z0) / 2
    for s in (-1, 1):
        x = s * BUS_X
        beam(b, (x, BUS_Y0, bz), (x, BUS_YB + 0.02, bz), (1, 0, 0), 0.026, ht, 'copper', 0.004)
        fz = 0.41
        beam(b, (x, BUS_YB, bz), (x, (FEED_Y0 + FEED_Y1) / 2, fz), (1, 0, 0), 0.026, ht, 'copper', 0.004)
        blk(b, (x - 0.036, BUS_YB - 0.04, BUS_Z0 - 0.012), (x + 0.036, BUS_YB + 0.04, BUS_Z1 + 0.014), 'gunlight', 0.01)
        nprism(b, (x, POST_Y, 0), (0, 0, 1), 0.03, BR_Z1 + 0.02, BUS_Z0 - 0.008, 8, 'insulator')
        for z in (0.52, 0.585):
            nprism(b, (x, POST_Y, 0), (0, 0, 1), 0.046, z - 0.012, z + 0.012, 8, 'insulator')
        blk(b, (x - 0.038, POST_Y - 0.035, BUS_Z0 - 0.018), (x + 0.038, POST_Y + 0.035, BUS_Z1 + 0.012), 'gundark', 0.01)
        bolt(b, (x, POST_Y, BUS_Z1 + 0.012), (0, 0, 1), 0.012, 0.01)
        # the feed block on the rail's root (copper, a clamp cap over the bar's end)
        xa, xb = sorted((s * (CD_X0 + 0.004), s * (CV_X1 + 0.006)))
        blk(b, (xa, FEED_Y0, CD_Z1 - 0.005), (xb, FEED_Y1, CV_Z1 + 0.025), 'copper', 0.008)
        blk(b, (x - 0.04, FEED_Y0 + 0.015, CV_Z1 + 0.02), (x + 0.04, FEED_Y1 - 0.015, CV_Z1 + 0.06), 'gunlight', 0.01, 'gundark')
        bolt(b, (x, (FEED_Y0 + FEED_Y1) / 2, CV_Z1 + 0.06), (0, 0, 1), 0.013, 0.012)


def cables(b, y_back):
    """The power cables from the rear socket down into a junction box on the base plate (fixed gun)."""
    blk(b, (-0.13, y_back - 0.20, 0.03), (0.13, y_back - 0.05, 0.13), 'gundark', 0.02, 'plate')
    blk(b, (-0.11, y_back - 0.185, 0.125), (0.11, y_back - 0.065, 0.14), 'hazard', 0.01, 'hazard')
    for sx in (-1, 1):
        x = sx * 0.05
        pts = mulib.bezier(Vector((x, y_back - 0.08, 0.235)), Vector((x, y_back - 0.2, 0.235)),
                           Vector((x, y_back - 0.11, 0.17)), Vector((x, y_back - 0.11, 0.12)), 7)
        mulib.tube(b, [Vector((x, y_back - 0.05, 0.235))] + list(pts), 0.028, mid('cable'), 8)


def saddle(b):
    """The saddle on the hull: a bolted base plate (1 cm into the hull), a pedestal under the breech, a strut with
    gussets under the rails' roots."""
    blk(b, (-SAD_X, SAD_Y0, -0.01), (SAD_X, SAD_Y1, 0.04), 'plate', 0.025, 'base')
    for x in (-0.18, 0.18):
        for y in (-1.50, -1.0, -0.55, -0.1, 0.24):
            bolt(b, (x, y, 0.04), (0, 0, 1), 0.016, 0.012)
    prism(b, [(-0.18, 0.035), (0.18, 0.035), (0.15, BR_Z0 + 0.008), (-0.15, BR_Z0 + 0.008)], -1.21, -0.39, 'gundark', 'base')
    xprism(b, [(STRUT_Y0, 0.035), (STRUT_Y1, 0.035), (STRUT_Y1 - 0.10, STRUT_TOP), (STRUT_Y0, STRUT_TOP)], -0.09, 0.09, 'gun', 'base')
    for s in (-1, 1):
        xa, xb = sorted((s * 0.088, s * 0.125))
        xprism(b, [(-0.30, 0.035), (0.16, 0.035), (-0.30, 0.19)], xa, xb, 'gundark')


def gun(with_saddle=True, stencil=True):
    """The bare gun (no glow) as a Builder, in the cannon's frame."""
    b = mulib.Builder()
    breech(b, stencil)
    rails(b)
    for y in CLAMPS: clamp(b, y)
    muzzle(b)
    if with_saddle:
        saddle(b); cables(b, BR_Y0)
    return b


def glow_core():
    """The glow group's mesh ('railGlow'): the core down the rail gap and a strip behind each rail's windows."""
    b = mulib.Builder()
    blk(b, (-CORE_X, COL_Y0 + 0.02, CORE_Z0), (CORE_X, RAIL_Y1 - 0.06, CORE_Z1), 'glow')
    for s in (-1, 1):
        xa, xb = sorted((s * GS_X0, s * GS_X1))
        blk(b, (xa, COL_Y1 - 0.02, GS_Z0), (xb, MZ_Y0 + 0.02, GS_Z1), 'glow')
    return b


def spark_radius():
    """The rails' cross-section's farthest point from the bore axis (cover corners), and the clamps' and muzzle's."""
    rails_r = max(math.hypot(x, z - BORE_Z) for x, z in ((CV_X1, CV_Z1 - CV_CH), (CV_X1 - CV_CH, CV_Z1)))
    clamp_r = max(math.hypot(x, z - BORE_Z) for x, z in ((CL_X, CL_Z1 - 0.035), (CL_X - 0.035, CL_Z1)))
    return rails_r, clamp_r


def mesh(name, b, mat, parent):
    """mulib.mesh_object, n-gons triangulated first (io_object_mu exports no tangents for a mesh with n-gons, and the
    bumped shaders need them)."""
    ng = [f for f in b.bm.faces if len(f.verts) > 4]
    if ng: bmesh.ops.triangulate(b.bm, faces=ng)
    return mulib.mesh_object(name, b.bm, mat, parent)


def build_gun(parent, mat, name='Body', with_saddle=True, location=(0, 0, 0), stencil=True):
    """The bare gun as a mesh object `name` under parent (at location), with 'railGlow' as its child.
    Returns (gun object, glow object, triangles)."""
    g = gun(with_saddle, stencil); c = glow_core(); t = g.tris() + c.tris()
    gob = mesh(name, g, mat, parent); gob.location = location
    glow = mesh('railGlow', c, mat, gob)
    return gob, glow, t
