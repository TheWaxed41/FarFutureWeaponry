"""PLAS-45 Plasma Cannon (Bobleft Weaponry Co.): a plasma gun after Helldivers 2's "Epoch" (the part above its grip line:
no pistol grip, trigger, front grip or stock), scaled up to ~3.6 m, on a carriage like an old cannon's: two tall cheek
plates holding the gun on side trunnions, on a round turntable.

- Static ("base"): a 16-sided armoured base on the hull (1.25 m across): skirt, chamfer band, eight bolted armour blocks,
  a bearing race on its deck.
- "yawTransform" (empty at the origin, identity; BDArmory turns it about +Z), mesh "carriage": a 16-sided turntable drum
  (framed vents, a lip), two tall cheek plates (BOBLEFT plates on their outer faces, bearing hubs at the trunnions,
  cap squares on top, gussets at their feet), a front transom between them with a hazard strip.
- "pitchTransform" (empty at (0, 0, H), identity, child of yawTransform; pitches about its X, +pitch lifts the front),
  meshes "gun" and "trunnions" (the pins into the cheeks' bearings). The gun, along +Y:
  - the rear armoured section: a dark chamfered box with four padded armour cushions (two a side, light tabs), a
    breech housing and low blocks on top, a stepped butt plate with three cables looping into the housing;
  - the trunnion band (a heavier chamfered collar round the body, bolted trunnion collars on its sides);
  - the front section: six ribbed copper coils on sockets along the top, angled up and back; on +X a copper coolant pipe
    (coupler, valve box, manifold, clamps), on -X a PLAS-45 plate and a framed charge window; vertical pins with clamp
    blocks along the lower front on both sides; a keel rail underneath;
  - the muzzle: a collar, a ribbed bronze cone (glowing grooves) and a bore with a glowing plasma disc.
- Glow group "plasma" (empty under pitchTransform, mesh "plasmaGlow"): the coils' tips (a band under each cap and a
  dome through it), the muzzle cone's grooves, the bore disc and the charge window's strip. Suggested colour GLOW.
- "fireTransform" (identity, under pitchTransform) just in front of the muzzle, on the bore.
- Colliders: base + drum (static), the carriage (yaw), the gun body and its coil row (pitch).

main() checks the clearance of everything that pitches (except the trunnion pins, which run into the bearings) against
the base and carriage over PITCH, by BVH overlap and nearest distance (1 cm margin).

Run with tools/model.py PlasmaCannon. Writes model.mu, PlasmaCannon.png (+_NRM, _Emissive).
Axes (Blender): +Z out of the hull, +Y forward (the bore at rest). Texture (1024): v 0-0.5 sixteen swatches (8 x 2);
v 0.5-0.75 the BOBLEFT plate (u 0-0.5) and the PLAS-45 plate (u 0.5-1). Each flat face maps onto a whole swatch.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib

GLOW = (150, 110, 255)
PITCH = (-10, 60)

# ---------------------------------------------------------------- sizes (m)
BASE_R, BASE_H, DECK_R = 0.625, 0.14, 0.59       # the static base (16-gon circumradius, deck height, deck radius)
TT_R, TT_LIP, T = 0.53, 0.55, 0.275             # the turntable drum, its lip, its deck top (yaw)
H = 1.40                                        # the trunnion axis height (pitch pivot)
CK_X0, CK_X1, CK_Y = 0.30, 0.38, 0.40           # the cheeks: inner face, outer face, half length at the foot
CK_TOP = H + 0.27
# the gun, in the pitch frame (origin on the trunnion axis)
BORE_Z = -0.02
RE_Y0, RE_Y1, RE_X, RE_Z0, RE_Z1 = -1.05, -0.22, 0.20, -0.28, 0.26      # rear armoured section
BD_Y0, BD_Y1, BD_X, BD_Z0, BD_Z1 = -0.22, 0.22, 0.215, -0.31, 0.29      # trunnion band
FR_Y0, FR_Y1, FR_X, FR_Z0, FR_Z1 = 0.22, 2.10, 0.19, -0.27, 0.23        # front section
COILS = [(0.07 * (1 if i % 2 == 0 else -1), 0.70 + 0.23 * i) for i in range(6)]   # (x, y) of each coil's foot
COIL_TILT = math.radians(35)                    # back from vertical
SOCK_Z = FR_Z1 + 0.05                           # the coil sockets' top (coil origin)
PINS_Y = (1.15, 1.45, 1.75)
MZ_Y0 = 2.16                                    # the muzzle cone's back
SEG_COIL, SEG_MZ = 12, 16

# ---------------------------------------------------------------- atlas

SW = {'gun': 0, 'gunlight': 1, 'gundark': 2, 'char': 3, 'pad': 4, 'steel': 5, 'copper': 6, 'recess': 7,
      'glow': 8, 'bronze': 9, 'bolt': 10, 'plate': 11, 'base': 12, 'coil': 13, 'cable': 14, 'hazard': 15}


def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


REG = {k: slot_rect(i) for k, i in SW.items()}
REG['stencil'] = (0.005, 0.505, 0.495, 0.745)
REG['stencil2'] = (0.505, 0.505, 0.995, 0.745)


def mid(name):
    r = REG[name]; return ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)

# ---------------------------------------------------------------- geometry helpers (after GaussCannon/cannon.py)

def newell(pts):
    n = Vector()
    for i, p in enumerate(pts):
        q = pts[(i + 1) % len(pts)]
        n += Vector(((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y)))
    return n.normalized()


def frame_for(n):
    up = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((0, 1, 0))
    v = (up - n * up.dot(n)).normalized()
    return v.cross(n), v


def F(b, pts, name, outward, bounds=None, frame=None, smooth=False):
    """A face through pts (flipped to face `outward`), mapped onto the whole of region `name`."""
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
    pts = [Vector(p) for p in pts]
    if len(pts) <= 4: return F(b, pts, name, outward, frame=frame)
    c = sum(pts, Vector()) / len(pts)
    for i in range(len(pts)):
        F(b, [c, pts[i], pts[(i + 1) % len(pts)]], name, outward, pts, frame)


def loft(b, r0, r1, name, caps=True, capname=None, special=()):
    r0 = [Vector(p) for p in r0]; r1 = [Vector(p) for p in r1]
    c = (sum(r0, Vector()) + sum(r1, Vector())) / (2 * len(r0))
    def pick(pts, default):
        n = newell(pts)
        if n.dot(sum(pts, Vector()) / len(pts) - c) < 0: n = -n
        for d, reg in special:
            if n.dot(Vector(d).normalized()) > 0.9: return reg
        return default
    n = len(r0)
    for i in range(n):
        q = [r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]]
        F(b, q, pick(q, name), sum(q, Vector()) / 4 - c)
    if caps:
        for ring in (r0, r1):
            poly(b, ring, pick(ring, capname or name), sum(ring, Vector()) / n - c)


def cham(x0, x1, z0, z1, c):
    c = min(c, 0.4 * min(x1 - x0, z1 - z0))
    if c <= 0: return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
    return [(x0 + c, z0), (x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c)]


def prism(b, pol, y0, y1, name, capname=None, special=()):
    """A prism along Y through the polygon pol [(x, z)] from y0 to y1."""
    loft(b, [Vector((x, y0, z)) for x, z in pol], [Vector((x, y1, z)) for x, z in pol], name, True, capname, special)


def blk(b, lo, hi, name, ch=0.0, capname=None, special=()):
    """A box from lo to hi, its edges along Y chamfered by ch."""
    prism(b, cham(lo[0], hi[0], lo[2], hi[2], ch), lo[1], hi[1], name, capname, special)


def xblk(b, lo, hi, name, ch=0.0, capname=None, special=()):
    """A box from lo to hi, its edges along X chamfered by ch."""
    pol = cham(lo[1], hi[1], lo[2], hi[2], ch)
    xprism(b, pol, lo[0], hi[0], name, capname, special)


def xprism(b, pol, x0, x1, name, capname=None, special=()):
    """A prism along X through the polygon pol [(y, z)] from x0 to x1."""
    loft(b, [Vector((x0, y, z)) for y, z in pol], [Vector((x1, y, z)) for y, z in pol], name, True, capname, special)


def axes_for(axis):
    a = Vector(axis).normalized()
    u = Vector((1, 0, 0)) if abs(a.x) < 0.9 else Vector((0, 1, 0))
    u = (u - a * u.dot(a)).normalized(); v = a.cross(u)
    return a, u, v


def nprism(b, c, axis, r, h0, h1, n, name, capname=None, rot=None):
    a, u, v = axes_for(axis)
    rot = math.pi / n if rot is None else rot
    ring = [u * (r * math.cos(rot + 2 * math.pi * k / n)) + v * (r * math.sin(rot + 2 * math.pi * k / n)) for k in range(n)]
    c = Vector(c)
    loft(b, [c + a * h0 + p for p in ring], [c + a * h1 + p for p in ring], name, True, capname)


def bolt(b, c, normal, r=0.016, h=0.013):
    """A hex bolt head standing on a surface at c (sunk 2 mm into it), facing `normal`."""
    nprism(b, c, normal, r, -0.002, h, 6, 'bolt')


def lathe(b, c, axis, prof, n, rot=None, endcaps=(True, True)):
    """A closed solid of revolution: prof [(h, r, name)] along the unit axis through c (name: the band from this point
    to the next; the end caps take the first and last names). n flat sides. Faces point out of the solid when the
    profile runs with the solid on its inside going forwards (bores: run back)."""
    a, u, v = axes_for(axis)
    c = Vector(c)
    rot = math.pi / n if rot is None else rot
    th = [rot + 2 * math.pi * k / n for k in range(n)]
    def P(h, r, t): return c + a * h + (u * math.cos(t) + v * math.sin(t)) * r
    for i in range(len(prof) - 1):
        (h0, r0, nm), (h1, r1, _) = prof[i], prof[i + 1]
        for j in range(n):
            t0, t1 = th[j], th[(j + 1) % n]
            tm = t0 + math.pi / n
            rad = u * math.cos(tm) + v * math.sin(tm)
            out = a * (-(r1 - r0)) + rad * (h1 - h0)
            F(b, [P(h0, r0, t0), P(h0, r0, t1), P(h1, r1, t1), P(h1, r1, t0)], nm, out)
    if endcaps[0]:
        h, r, nm = prof[0]; poly(b, [P(h, r, t) for t in th], nm, -a)
    if endcaps[1]:
        h, r, _ = prof[-1]; poly(b, [P(h, r, t) for t in th], prof[-2][2] if len(prof[-1]) < 3 else prof[-1][2], a)


def obox(b, c, u, v, w, ur, vr, wr, name, ch=0.0, special=()):
    """A box in the frame (u, v, w) at c: u in ur, v in vr, w in wr (its edges along v chamfered by ch)."""
    c, u, v, w = Vector(c), Vector(u), Vector(v), Vector(w)
    pol = cham(ur[0], ur[1], wr[0], wr[1], ch)
    loft(b, [c + u * x + v * vr[0] + w * z for x, z in pol], [c + u * x + v * vr[1] + w * z for x, z in pol], name, True,
         None, special)


def ngon(r, n, z, rot=None):
    rot = math.pi / n if rot is None else rot
    return [Vector((r * math.cos(rot + 2 * math.pi * k / n), r * math.sin(rot + 2 * math.pi * k / n), z)) for k in range(n)]


def mesh(name, b, mat, parent, location=(0, 0, 0)):
    """mulib.mesh_object with n-gons triangulated (io_object_mu exports no tangents for n-gons)."""
    ng = [f for f in b.bm.faces if len(f.verts) > 4]
    if ng: bmesh.ops.triangulate(b.bm, faces=ng)
    ob = mulib.mesh_object(name, b.bm, mat, parent)
    ob.location = location
    return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)

# ---------------------------------------------------------------- texture

def texture(out, name):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, 41); fine = mulib.value_noise(N, N, 160, 42)
    spec = {'gun': ((0.37, 0.38, 0.41), 1.35, 0.45), 'gunlight': ((0.48, 0.49, 0.52), 1.28, 0.45),
            'gundark': ((0.30, 0.31, 0.33), 1.45, 0.4), 'char': ((0.28, 0.28, 0.30), 1.45, 0.35),
            'pad': ((0.27, 0.27, 0.28), 1.25, 0.2), 'steel': ((0.62, 0.64, 0.67), 1.15, 0.7),
            'copper': ((0.72, 0.42, 0.25), 1.18, 0.8), 'recess': ((0.05, 0.05, 0.06), 1.0, 0.15),
            'glow': ((0.72, 0.62, 1.0), 1.0, 0.9), 'bronze': ((0.56, 0.40, 0.24), 1.25, 0.7),
            'bolt': ((0.52, 0.53, 0.56), 1.2, 0.6), 'plate': ((0.33, 0.34, 0.37), 1.4, 0.45),
            'base': ((0.30, 0.31, 0.33), 1.4, 0.4), 'coil': ((0.33, 0.22, 0.16), 1.3, 0.5),
            'cable': ((0.10, 0.10, 0.11), 1.6, 0.3), 'hazard': ((0.86, 0.68, 0.12), 0.9, 0.5)}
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
        if nm == 'hazard':
            black = ((s * 3 + t * 1.2) % 1.0) < 0.5
            col[black] = np.array((0.06, 0.06, 0.065))
        col = col * (1 + (rim - 1) * np.clip(wear, 0, 1)[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g * (1 + 0.3 * edge)
        hg[y0:y1, x0:x1] = np.clip(d / (0.14 if nm == 'pad' else 0.08), 0, 1) * 3 + grain[y0:y1, x0:x1] * 0.5
        if nm == 'glow':
            em[y0:y1, x0:x1] = np.array((0.92, 0.9, 1.0)) * (0.85 + 0.15 * (1 - edge))[..., None]
    # The two stencil plates (v 0.5-0.75): charcoal with a worn gunmetal border, the text in pale grey, a bar under it.
    H2, Q = N // 2, N // 4
    for k, (text, cx, cy, ty) in enumerate((('BOBLEFT', 10.0, 17, 150), ('PLAS-45', 9.0, 19, 140))):
        st = np.zeros((Q, H2, 3), np.float32)
        yy, xx = np.mgrid[0:Q, 0:H2]
        s = (xx + 0.5) / H2; t = (yy + 0.5) / Q
        d = np.minimum(np.minimum(s * 2, (1 - s) * 2), np.minimum(t, 1 - t))
        u0 = k * H2
        st[:] = np.array(spec['char'][0]) * (0.92 + 0.12 * grain[H2:H2 + Q, u0:u0 + H2, None])
        border = d < 0.07
        st[border] = (np.array(spec['gun'][0]) * (1.1 + 0.3 * fine[H2:H2 + Q, u0:u0 + H2, None]))[border]
        w = (len(text) * 6 - 1) * cx
        mulib.stencil(st, text, (H2 - w) / 2, ty, cx, cy, (0.74, 0.76, 0.80))
        st[44:56, 48:H2 - 48] = spec['copper'][0]
        alb[H2:H2 + Q, u0:u0 + H2] = st; gl[H2:H2 + Q, u0:u0 + H2] = 0.5
        hg[H2:H2 + Q, u0:u0 + H2] = np.clip(d / 0.07, 0, 1) * 3
    alb[H2 + Q:] = spec['gun'][0]
    main = mulib.save_png(name, np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png(name + '_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png(name + '_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow


def material(out, name):
    tex, nrm, glow = texture(out, name)
    mat = mulib.ksp_material(name, tex, nrm, glow, spec=0.45, shininess=0.5)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor':
            it.value = (0.4 * GLOW[0] / 255, 0.4 * GLOW[1] / 255, 0.4 * GLOW[2] / 255, 1)
    return mat, glow


def preview_glow(mat, glow, strength=1.4):
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
    mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
    mix.inputs[2].default_value = (GLOW[0] / 255, GLOW[1] / 255, GLOW[2] / 255, 1)
    nt.links.new(te.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = strength

# ---------------------------------------------------------------- static base

def base():
    b = mulib.Builder()
    r0, r1, r2 = ngon(BASE_R, 16, -0.01), ngon(BASE_R, 16, 0.085), ngon(DECK_R, 16, BASE_H)
    loft(b, r0, r1, 'gundark', False)
    loft(b, r1, r2, 'gun', False)
    poly(b, r2, 'plate', Vector((0, 0, 1)))
    poly(b, r0, 'base', Vector((0, 0, -1)))
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        rad = Vector((math.cos(a), math.sin(a), 0)); tan = Vector((-math.sin(a), math.cos(a), 0))
        obox(b, (0, 0, 0), rad, tan, (0, 0, 1), (0.545, 0.655), (-0.075, 0.075), (0.03, BASE_H + 0.025), 'gundark', 0.02)
        bolt(b, rad * 0.60 + Vector((0, 0, BASE_H + 0.025)), (0, 0, 1))
    return b

# ---------------------------------------------------------------- yaw: turntable, cheeks, transom

def cheek_profile():
    """The cheek plate's outline [(y, z)] in the yaw frame (convex)."""
    return [(-CK_Y, T - 0.01), (CK_Y, T - 0.01), (0.34, H - 0.50), (0.27, H + 0.17), (0.16, CK_TOP),
            (-0.16, CK_TOP), (-0.27, H + 0.17), (-0.33, H - 0.40)]


PLATE_Y, PLATE_Z = (-0.29, 0.29), (0.52, 0.81)   # the BOBLEFT plate on each cheek's outer face (2:1)


def carriage():
    b = mulib.Builder()
    # the turntable drum: 16 sides, a lip round its top, eight framed vents
    nprism(b, (0, 0, 0), (0, 0, 1), TT_R, BASE_H - 0.01, T - 0.03, 16, 'gundark', 'gunlight')
    nprism(b, (0, 0, 0), (0, 0, 1), TT_LIP, T - 0.045, T, 16, 'gunlight', 'plate')
    ap = TT_R * math.cos(math.pi / 16)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        rad = Vector((math.cos(a), math.sin(a), 0)); tan = Vector((-math.sin(a), math.cos(a), 0))
        obox(b, (0, 0, 0), rad, tan, (0, 0, 1), (ap - 0.004, ap + 0.006), (-0.075, 0.075), (0.165, 0.215), 'recess')
        for tt in (-0.09, 0.09):
            obox(b, (0, 0, 0), rad, tan, (0, 0, 1), (ap - 0.004, ap + 0.018), (tt - 0.015, tt + 0.015), (0.155, 0.225), 'gun', 0.004)
    for k in range(16):
        a = 2 * math.pi * k / 16
        bolt(b, (0.50 * math.cos(a), 0.50 * math.sin(a), T), (0, 0, 1), 0.014, 0.011)
    # the cheeks
    for s in (-1, 1):
        xa, xb = sorted((s * CK_X0, s * CK_X1))
        xprism(b, cheek_profile(), xa, xb, 'gundark', 'gun')
        # BOBLEFT plate (outer face), its frame
        xo = s * CK_X1
        def xs(p, q): return tuple(sorted((xo + s * p, xo + s * q)))
        xa, xb = xs(-0.004, 0.014)
        xblk(b, (xa, PLATE_Y[0], PLATE_Z[0]), (xb, PLATE_Y[1], PLATE_Z[1]), 'char', 0.0, None, [((s, 0, 0), 'stencil')])
        for (y0, y1, z0, z1) in ((PLATE_Y[0] - 0.035, PLATE_Y[1] + 0.035, PLATE_Z[0] - 0.035, PLATE_Z[0]),
                                 (PLATE_Y[0] - 0.035, PLATE_Y[1] + 0.035, PLATE_Z[1], PLATE_Z[1] + 0.035),
                                 (PLATE_Y[0] - 0.035, PLATE_Y[0], PLATE_Z[0], PLATE_Z[1]),
                                 (PLATE_Y[1], PLATE_Y[1] + 0.035, PLATE_Z[0], PLATE_Z[1])):
            xa, xb = xs(-0.004, 0.028)
            xblk(b, (xa, y0, z0), (xb, y1, z1), 'gunlight', 0.008)
        for y in (PLATE_Y[0] - 0.0175, PLATE_Y[1] + 0.0175):
            for z in (PLATE_Z[0] - 0.0175, PLATE_Z[1] + 0.0175):
                bolt(b, (xo + s * 0.028, y, z), (s, 0, 0), 0.013, 0.01)
        # the bearing hub at the trunnion (outer face): housing, cap, bolts; a bearing ring on the inner face
        c = Vector((0, 0, H)); ax = Vector((s, 0, 0))
        nprism(b, c, ax, 0.19, CK_X1 - 0.01, CK_X1 + 0.06, 8, 'gunlight', 'gun')
        nprism(b, c, ax, 0.11, CK_X1 + 0.055, CK_X1 + 0.10, 8, 'gundark', 'bronze')
        for k in range(6):
            a = k * math.pi / 3
            bolt(b, c + ax * (CK_X1 + 0.06) + Vector((0, 0.15 * math.cos(a), 0.15 * math.sin(a))), ax, 0.016, 0.013)
        nprism(b, c, ax, 0.165, CK_X0 - 0.018, CK_X0 + 0.01, 12, 'gunlight', 'gundark')
        # the cap square over the trunnion (old carriages' iron strap), two bolts
        xa, xb = sorted((s * (CK_X0 - 0.012), s * (CK_X1 + 0.012)))
        blk(b, (xa, -0.20, CK_TOP - 0.05), (xb, 0.20, CK_TOP + 0.05), 'gunlight', 0.02, 'gundark')
        for y in (-0.13, 0.13):
            bolt(b, (s * (CK_X0 + CK_X1) / 2, y, CK_TOP + 0.05), (0, 0, 1))
        # foot gussets outside (clear of the BOBLEFT plate) and a foot rail along the cheek's base
        xa, xb = sorted((s * (CK_X1 - 0.005), s * (CK_X1 + 0.05)))
        blk(b, (xa, -CK_Y + 0.02, T - 0.01), (xb, CK_Y - 0.02, T + 0.05), 'gunlight', 0.01)
        for y in (-0.24, 0.0, 0.24):
            ya, yb = y - 0.02, y + 0.02
            xi, xo2 = s * (CK_X1 - 0.005), s * (CK_X1 + 0.12)
            loft(b, [Vector((xi, ya, T + 0.04)), Vector((xo2, ya, T + 0.04)), Vector((xi, ya, T + 0.20))],
                 [Vector((xi, yb, T + 0.04)), Vector((xo2, yb, T + 0.04)), Vector((xi, yb, T + 0.20))], 'gun')
        for y in (-0.12, 0.12):
            bolt(b, (s * (CK_X1 + 0.025), y, T + 0.05), (0, 0, 1), 0.014, 0.011)
    # the front transom between the cheeks, a hazard strip on its front
    blk(b, (-CK_X0 - 0.01, 0.20, T - 0.01), (CK_X0 + 0.01, 0.38, T + 0.26), 'gun', 0.03, 'gundark',
        [((0, 0, 1), 'gunlight')])
    xblk(b, (-0.22, 0.376, T + 0.13), (0.22, 0.392, T + 0.20), 'hazard')
    for x in (-0.20, 0.20):
        bolt(b, (x, 0.38, T + 0.07), (0, 1, 0))
    return b

# ---------------------------------------------------------------- the gun (pitch frame)

def rear(b):
    # the armoured section: charcoal sides, gunmetal top
    blk(b, (-RE_X, RE_Y0, RE_Z0), (RE_X, RE_Y1, RE_Z1), 'char', 0.06, 'gundark',
        [((0, 0, 1), 'gun'), ((0, 0, -1), 'gundark')])
    # padded armour cushions, two a side, each a bevelled slab with a light tab
    for s in (-1, 1):
        for y0, y1 in ((-0.99, -0.635), (-0.595, -0.26)):
            z0, z1, bev = -0.205, 0.185, 0.03
            xi, xo = s * (RE_X - 0.006), s * (RE_X + 0.035)
            r0 = [Vector((xi, y, z)) for y, z in ((y0, z0), (y1, z0), (y1, z1), (y0, z1))]
            r1 = [Vector((xo, y, z)) for y, z in ((y0 + bev, z0 + bev), (y1 - bev, z0 + bev), (y1 - bev, z1 - bev), (y0 + bev, z1 - bev))]
            loft(b, r0, r1, 'pad', True, 'pad')
            xa, xb = sorted((s * (RE_X + 0.03), s * (RE_X + 0.045)))
            ym = (y0 + y1) / 2
            blk(b, (xa, ym - 0.05, -0.14), (xb, ym + 0.05, -0.095), 'gunlight', 0.004)
        # a seam strap between the cushions
        xa, xb = sorted((s * (RE_X - 0.006), s * (RE_X + 0.02)))
        blk(b, (xa, -0.63, -0.235), (xb, -0.60, 0.215), 'gundark', 0.006)
        for z in (-0.19, 0.17):
            bolt(b, (s * (RE_X + 0.02), -0.615, z), (s, 0, 0), 0.012, 0.01)
    # the breech housing and low blocks on top
    blk(b, (-0.13, -1.00, RE_Z1 - 0.01), (0.13, -0.72, RE_Z1 + 0.10), 'gun', 0.035, 'gundark', [((0, 0, 1), 'gunlight')])
    for y0, y1 in ((-0.68, -0.48), (-0.44, -0.26)):
        blk(b, (-0.11, y0, RE_Z1 - 0.01), (0.11, y1, RE_Z1 + 0.045), 'gunlight', 0.02, 'gundark')
    for x in (-0.09, 0.09):
        bolt(b, (x, -0.86, RE_Z1 + 0.10), (0, 0, 1), 0.014, 0.011)
    # the butt plate (stepped), bolts, a hex socket
    blk(b, (-0.17, RE_Y0 - 0.045, -0.23), (0.17, RE_Y0 + 0.005, 0.21), 'gundark', 0.045, 'plate')
    blk(b, (-0.11, RE_Y0 - 0.075, -0.16), (0.11, RE_Y0 - 0.04, 0.02), 'gunlight', 0.025, 'gundark')
    nprism(b, (0, RE_Y0 - 0.07, -0.07), (0, -1, 0), 0.05, -0.003, 0.025, 6, 'steel', 'recess')
    for x in (-0.135, 0.135):
        for z in (-0.19, 0.17):
            bolt(b, (x, RE_Y0 - 0.045, z), (0, -1, 0), 0.013, 0.011)
    # three cables from the butt plate, looping up into the breech housing's back
    for x in (-0.07, 0.0, 0.07):
        pts = mulib.bezier(Vector((x, RE_Y0 - 0.03, 0.10)), Vector((x, RE_Y0 - 0.16, 0.10)),
                           Vector((x, RE_Y0 - 0.12, 0.34)), Vector((x, -0.98, 0.32)), 9)
        mulib.tube(b, pts, 0.017, mid('cable'), 8)


def band(b):
    blk(b, (-BD_X, BD_Y0, BD_Z0), (BD_X, BD_Y1, BD_Z1), 'gunlight', 0.07, 'gundark', [((0, 0, 1), 'gun')])
    for s in (-1, 1):
        c = Vector((s * BD_X, 0, 0)); ax = Vector((s, 0, 0))
        nprism(b, (0, 0, 0), ax, 0.15, BD_X - 0.01, BD_X + 0.025, 12, 'gun', 'gundark')
        for k in range(6):
            a = k * math.pi / 3 + math.pi / 6
            bolt(b, c + Vector((0, 0.185 * math.cos(a), 0.185 * math.sin(a))), ax, 0.013, 0.011)
    for x in (-0.10, 0.10):
        for y in (-0.14, 0.14):
            bolt(b, (x, y, BD_Z1), (0, 0, 1))


def coil(b, g, x, y):
    """One coil: a socket on the body's top, then a collar, a ribbed copper core, a dark cap; its glow (g) is a band in
    the groove under the cap and a dome through the cap."""
    blk(b, (x - 0.10, y - 0.10, FR_Z1 - 0.01), (x + 0.10, y + 0.10, SOCK_Z), 'gun', 0.025, 'gundark', [((0, 0, 1), 'gunlight')])
    for bx in (-0.075, 0.075):
        bolt(b, (x + bx, y + 0.075, SOCK_Z), (0, 0, 1), 0.012, 0.01)
    c = Vector((x, y, SOCK_Z)); d = Vector((0, -math.sin(COIL_TILT), math.cos(COIL_TILT)))
    prof = [(-0.07, 0.085, 'gunlight'), (0.05, 0.085, 'gunlight'), (0.05, 0.058, 'coil')]
    h = 0.08
    prof.append((h, 0.058, 'copper'))
    for k in range(6):
        prof += [(h, 0.08, 'copper'), (h + 0.024, 0.08, 'copper'), (h + 0.024, 0.058, 'coil')]
        h += 0.046
        if k < 5: prof.append((h, 0.058, 'copper'))
    end = h - 0.046 + 0.024
    prof += [(0.37, 0.058, 'gundark'), (0.37, 0.074, 'gundark'), (0.415, 0.074, 'gundark'), (0.43, 0.06, 'gundark')]
    lathe(b, c, d, prof, SEG_COIL)
    lathe(g, c, d, [(end - 0.008, 0.066, 'glow'), (0.378, 0.066, 'glow')], SEG_COIL)
    lathe(g, c, d, [(0.405, 0.045, 'glow'), (0.445, 0.045, 'glow'), (0.46, 0.028, 'glow')], SEG_COIL)


def pipe_side(b):
    """+X: coupler block, copper pipe up into a valve box, on into a manifold; clamps."""
    X0 = FR_X - 0.005
    px = FR_X + 0.045                              # pipe centre x
    blk(b, (X0, 0.28, -0.22), (FR_X + 0.075, 0.40, -0.10), 'gun', 0.015, 'gundark')
    blk(b, (X0, 0.58, -0.07), (FR_X + 0.08, 0.82, 0.13), 'gunlight', 0.02, 'gundark', [((1, 0, 0), 'plate')])
    blk(b, (FR_X + 0.075, 0.62, 0.02), (FR_X + 0.088, 0.78, 0.10), 'hazard')
    blk(b, (X0, 1.28, -0.03), (FR_X + 0.075, 1.42, 0.15), 'gun', 0.015, 'gundark')
    for y in (0.61, 0.79):
        for z in (-0.04, 0.10):
            bolt(b, (FR_X + 0.08, y, z), (1, 0, 0), 0.012, 0.01)
    r = 0.034
    def bend(p0, p1, p2, n=4):        # a rounded corner from p0 via p1 to p2
        return mulib.bezier(p0, p0 + (p1 - p0) * 0.66, p2 + (p1 - p2) * 0.66, p2, n)
    V = lambda y, z: Vector((px, y, z))
    mulib.tube(b, [V(0.39, -0.16), V(0.46, -0.16)] + bend(V(0.46, -0.16), V(0.53, -0.16), V(0.53, -0.09))[1:] + [V(0.53, -0.05)], r, mid('copper'), 8)
    mulib.tube(b, [V(0.81, 0.03), V(1.29, 0.03)], r, mid('copper'), 8)
    # (pipe 1 ends inside the valve box's bottom; pipe 2 starts inside its front and ends inside the manifold)
    for y, z in ((0.44, -0.16), (0.95, 0.03), (1.15, 0.03)):
        blk(b, (X0, y - 0.028, z - 0.05), (px + r + 0.012, y + 0.028, z + 0.05), 'gundark', 0.008)
        bolt(b, (px + r + 0.012, y, z), (1, 0, 0), 0.011, 0.009)


def plate_side(b, g):
    """-X: the PLAS-45 plate (framed) and the charge window (a recess with a glowing strip behind bars)."""
    xo = -FR_X
    y0, y1, z0, z1 = 0.34, 1.02, -0.15, 0.09
    blk(b, (xo - 0.014, y0, z0), (xo + 0.004, y1, z1), 'char', 0.0, None, [((-1, 0, 0), 'stencil2')])
    for (a0, a1, c0, c1) in ((y0 - 0.03, y1 + 0.03, z0 - 0.03, z0), (y0 - 0.03, y1 + 0.03, z1, z1 + 0.03),
                             (y0 - 0.03, y0, z0, z1), (y1, y1 + 0.03, z0, z1)):
        blk(b, (xo - 0.026, a0, c0), (xo + 0.004, a1, c1), 'gunlight', 0.006)
    for y in (y0 - 0.015, y1 + 0.015):
        for z in (z0 - 0.015, z1 + 0.015):
            bolt(b, (xo - 0.026, y, z), (-1, 0, 0), 0.011, 0.009)
    # the charge window: frame, dark recess, glowing strip, bars
    wy0, wy1, wz0, wz1 = 1.12, 1.92, 0.02, 0.13
    blk(b, (xo - 0.004, wy0, wz0), (xo + 0.004, wy1, wz1), 'recess')
    for (a0, a1, c0, c1) in ((wy0 - 0.03, wy1 + 0.03, wz0 - 0.03, wz0), (wy0 - 0.03, wy1 + 0.03, wz1, wz1 + 0.03),
                             (wy0 - 0.03, wy0, wz0, wz1), (wy1, wy1 + 0.03, wz0, wz1)):
        blk(b, (xo - 0.03, a0, c0), (xo + 0.004, a1, c1), 'gun', 0.006)
    n = 6
    for i in range(1, n):
        yc = wy0 + (wy1 - wy0) * i / n
        blk(b, (xo - 0.022, yc - 0.012, wz0 - 0.002), (xo + 0.002, yc + 0.012, wz1 + 0.002), 'gundark', 0.004)
    blk(g, (xo - 0.012, wy0 - 0.005, wz0 + 0.012), (xo - 0.002, wy1 + 0.005, wz1 - 0.012), 'glow')


def pins(b):
    """Vertical pins with clamp blocks along the lower front, both sides."""
    for s in (-1, 1):
        for y in PINS_Y:
            x = s * (FR_X + 0.032)
            nprism(b, (x, y, 0), (0, 0, 1), 0.017, -0.215, -0.065, 8, 'steel')
            for z0, z1 in ((-0.235, -0.195), (-0.085, -0.045)):
                xa, xb = sorted((s * (FR_X - 0.005), s * (FR_X + 0.058)))
                blk(b, (xa, y - 0.035, z0), (xb, y + 0.035, z1), 'gundark', 0.008, 'gun')
            bolt(b, (s * (FR_X + 0.058), y, -0.215), (s, 0, 0), 0.011, 0.009)


def front(b, g):
    blk(b, (-FR_X, FR_Y0 - 0.02, FR_Z0), (FR_X, FR_Y1, FR_Z1), 'gun', 0.05, 'gundark',
        [((0, 0, 1), 'gunlight'), ((0, 0, -1), 'gundark')])
    # the keel rail underneath
    blk(b, (-0.11, 0.30, FR_Z0 - 0.04), (0.11, 2.00, FR_Z0 + 0.01), 'gundark', 0.02, 'gun')
    for y in (0.45, 1.0, 1.55):
        for x in (-0.07, 0.07):
            bolt(b, (x, y, FR_Z0 - 0.04), (0, 0, -1), 0.012, 0.01)
    for x, y in COILS: coil(b, g, x, y)
    pipe_side(b)
    plate_side(b, g)
    pins(b)


def muzzle(b, g):
    c = Vector((0, 0, BORE_Z)); a = Vector((0, 1, 0))
    nprism(b, c, a, 0.215, FR_Y1 - 0.02, FR_Y1 + 0.03, SEG_MZ, 'gunlight', 'gundark')
    nprism(b, c, a, 0.185, FR_Y1 + 0.025, MZ_Y0 + 0.005, SEG_MZ, 'gundark', 'gun')
    for k in range(8):
        t = 2 * math.pi * (k + 0.5) / 8
        bolt(b, c + Vector((0.19 * math.cos(t), FR_Y1 + 0.03, 0.19 * math.sin(t))), a, 0.012, 0.01)
    # the ribbed cone: five bronze ribs, coil-brown grooves between (glow bands in them)
    prof = []
    h = MZ_Y0 - 0.01
    rib_r = lambda y: 0.17 - (y - MZ_Y0) * 0.27
    grooves = []
    for k in range(5):
        r1, r2 = rib_r(h), rib_r(h + 0.04)
        prof += [(h, r1, 'bronze'), (h + 0.04, r2, 'bronze'), (h + 0.04, r2 - 0.035, 'coil')]
        if k < 4:
            prof.append((h + 0.07, r2 - 0.035 - 0.01, 'coil'))
            grooves.append((h + 0.04, h + 0.07, r2 - 0.035))
        h += 0.07
    hf = h - 0.07 + 0.04          # the front face
    prof = prof[:-1]
    rlip = rib_r(hf) - 0.005
    prof += [(hf, rlip, 'bronze'), (hf + 0.02, rlip - 0.008, 'gundark'), (hf + 0.02, 0.045, 'recess'),
             (hf - 0.04, 0.045, 'recess')]
    lathe(b, c, a, prof, SEG_MZ)
    for y0, y1, rf in grooves:
        lathe(g, c, a, [(y0 - 0.006, rf - 0.012, 'glow'), (y0 - 0.006, rf + 0.012, 'glow'), (y1 + 0.006, rf + 0.004, 'glow'),
                        (y1 + 0.006, rf - 0.02, 'glow')], SEG_MZ)
    nprism(g, c, a, 0.043, hf - 0.034, hf - 0.026, SEG_MZ, 'glow')
    return hf + 0.02


def gun():
    b, g = mulib.Builder(), mulib.Builder()
    rear(b); band(b); front(b, g)
    tip = muzzle(b, g)
    return b, g, tip


def trunnions():
    b = mulib.Builder()
    for s in (-1, 1):
        nprism(b, (0, 0, 0), (s, 0, 0), 0.11, BD_X + 0.02, CK_X0 + 0.04, 12, 'steel', 'steel')
    return b

# ---------------------------------------------------------------- clearance

def world_tris(ob):
    me = ob.data; m = ob.matrix_world
    return [m @ v.co for v in me.vertices], [tuple(p.vertices) for p in me.polygons]


def edge_samples(ob, step=0.03):
    me = ob.data; m = ob.matrix_world; pts = []
    for e in me.edges:
        a = m @ me.vertices[e.vertices[0]].co; c = m @ me.vertices[e.vertices[1]].co
        n = max(1, int((c - a).length / step))
        pts += [a + (c - a) * (i / n) for i in range(n + 1)]
    return pts


def clearance(moving, fixed, step=1):
    from mathutils.bvhtree import BVHTree
    fv, ff = [], []
    for ob in fixed:
        v, f = world_tris(ob); o = len(fv); fv += v; ff += [tuple(i + o for i in p) for p in f]
    ft = BVHTree.FromPolygons(fv, ff)
    mv, mf, pts = [], [], []
    for ob in moving:
        v, f = world_tris(ob); o = len(mv); mv += v; mf += [tuple(i + o for i in p) for p in f]
        pts += edge_samples(ob)
    piv = Vector((0, 0, H))
    worst = (9.0, None, None); bad = []
    for deg in range(PITCH[0], PITCH[1] + 1, step):
        R = Matrix.Rotation(math.radians(deg), 3, 'X')
        mt = BVHTree.FromPolygons([R @ (p - piv) + piv for p in mv], mf)
        if mt.overlap(ft): bad.append(deg)
        for p in pts:
            q = R @ (p - piv) + piv
            hit = ft.find_nearest(q, 0.25)
            if hit[0] is not None and hit[3] < worst[0]: worst = (hit[3], deg, tuple(round(x, 3) for x in q))
    return worst, bad


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    mat, glow = material(out, 'PlasmaCannon')
    model = mulib.root('model')
    counts = {}
    b = base(); counts['base'] = b.tris(); bob = mesh('base', b, mat, model)
    yaw = mulib.empty('yawTransform', model, (0, 0, 0))
    c = carriage(); counts['carriage'] = c.tris(); cob = mesh('carriage', c, mat, yaw)
    pitch = mulib.empty('pitchTransform', yaw, (0, 0, H))
    gb, gg, tip = gun(); counts['gun'] = gb.tris(); counts['glow'] = gg.tris()
    gob = mesh('gun', gb, mat, pitch)
    pl = mulib.empty('plasma', pitch, (0, 0, 0))
    glo = mesh('plasmaGlow', gg, mat, pl)
    t = trunnions(); counts['trunnions'] = t.tris(); tob = mesh('trunnions', t, mat, pitch)
    fire = mulib.empty('fireTransform', pitch, (0, tip + 0.03, BORE_Z))
    # colliders
    pts = [Vector((r * math.cos(a), r * math.sin(a), z)) for a in [2 * math.pi * k / 16 for k in range(16)]
           for r, z in ((BASE_R, 0), (BASE_R, 0.085), (TT_LIP, T))]
    mulib.hull_collider(model, pts, 'baseCollider')
    mulib.box_collider(yaw, (-CK_X1 - 0.1, -CK_Y, T), (CK_X1 + 0.1, CK_Y, CK_TOP + 0.05), 'carriageCollider')
    mulib.box_collider(pitch, (-0.24, RE_Y0 - 0.08, BD_Z0), (0.24, tip, BD_Z1), 'gunCollider')
    mulib.box_collider(pitch, (-0.17, 0.42, FR_Z1), (0.17, 1.95, 0.72), 'coilCollider')
    bpy.context.view_layer.update()
    total = sum(counts.values())
    allv = [ob.matrix_world @ v.co for ob in bpy.data.objects if ob.type == 'MESH' and not ob.hide_render for v in ob.data.vertices]
    lo = Vector([min(p[k] for p in allv) for k in range(3)]); hi = Vector([max(p[k] for p in allv) for k in range(3)])
    print(f'Plasma cannon: {total} triangles {counts}; extents x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, '
          f'z {lo.z:.3f}..{hi.z:.3f}; pivot z {H}; fire at {tuple(round(x, 3) for x in fire.location)} (pitch frame)')
    (dist, at, where), bad = clearance([gob, glo], [bob, cob])
    print(f'Clearance pitch {PITCH[0]}..{PITCH[1]}: least {dist * 100:.1f} cm at {at} deg ({where}); '
          + (f'OVERLAPS at {bad}' if bad else 'no overlaps'), flush=True)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        preview_glow(mat, glow)
        def pose(yw, pt):
            def f():
                yaw.rotation_euler = (0, 0, math.radians(yw)); pitch.rotation_euler = (math.radians(pt), 0, 0)
            return f
        tg = (0, 0.65, 1.15)
        views = [
            ('rest.png', (5.4, 5.4, 3.2), pose(0, 0), tg),
            ('rest-left.png', (-5.4, 5.4, 3.2), pose(0, 0), tg),
            ('side-right.png', (6.6, 0.6, 1.3), pose(0, 0), tg),
            ('side-left.png', (-6.6, 0.6, 1.3), pose(0, 0), tg),
            ('rear.png', (-4.0, -4.8, 2.8), pose(0, 0), tg),
            ('rear-right.png', (4.0, -4.8, 2.8), pose(0, 0), tg),
            ('top.png', (0.01, 0.6, 7.5), pose(0, 0), (0, 0.6, 1.0)),
            ('max-elev.png', (7.0, 1.0, 1.9), pose(0, PITCH[1]), (0, 0.1, 1.75)),
            ('max-elev-34.png', (5.2, 4.6, 3.0), pose(30, PITCH[1]), (0, 0.2, 1.9)),
            ('min-elev.png', (6.6, 1.0, 1.8), pose(0, PITCH[0]), (0, 0.3, 1.1)),
            ('close-coils.png', (1.9, 2.7, 2.6), pose(0, 0), (0, 1.25, 1.65)),
            ('close-yoke.png', (2.4, -1.5, 1.6), pose(0, 0), (0.3, 0.0, 1.0)),
            ('close-muzzle.png', (1.3, 3.9, 1.7), pose(0, 0), (0, 2.25, 1.38)),
            ('close-plate.png', (-2.6, 1.5, 1.5), pose(0, 0), (-0.2, 0.9, 1.3)),
            ('close-rear.png', (-2.2, -2.6, 2.2), pose(0, 0), (0, -0.7, 1.4)),
        ]
        mulib.render_previews(o['preview'], views, size=900, samples=40)


if __name__ == '__main__':
    main()
