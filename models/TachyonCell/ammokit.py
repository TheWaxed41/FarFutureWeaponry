"""Shared toolkit for the four ammo-store models (TachyonCell, GravioliumContainer, TungstenAmmoBox, GaussSlugBox).

The same approach as the guns (models/Eviscerator, GaussCannon, RepulsorBeam): every flat face maps onto a whole
swatch of the atlas, whose painted rim (worn lighter edges, a bevel in the normal map) follows the face's outline.

Atlas (1024 x 1024): v 0-0.5 sixteen swatches (8 columns x 2 rows, see Kit.sw); v 0.5-1 free for stencilled plates
and dials (regions given by each part). The emissive map lights the glow swatches (and painted dial marks).

Axes (Blender): +Y along the hull, +Z out of it; each part attaches by the bottom of its base plate at the origin.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib

N = 1024
REG = {}


def slot_rect(i, pad=0.07):
    c, r = i % 8, i // 8
    u0, v0, du, dv = c / 8, r * 0.25, 1 / 8, 0.25
    return (u0 + du * pad, v0 + dv * pad, u0 + du * (1 - pad), v0 + dv * (1 - pad))


def setup(names, extra=None):
    """names: swatch names in slot order (16 at most); extra: {name: (u0, v0, u1, v1)} plates and dials."""
    REG.clear()
    for i, k in enumerate(names): REG[k] = slot_rect(i)
    REG.update(extra or {})


def centre(name):
    r = REG[name]; return ((r[0] + r[2]) / 2, (r[1] + r[3]) / 2)

# ---------------------------------------------------------------- faces and solids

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


def F(b, pts, name, outward, bounds=None, frame=None):
    """A flat face mapped onto the whole region `name` (its bounding box in the face's own frame)."""
    pts = [Vector(p) for p in pts]
    n = newell(pts)
    if n.dot(Vector(outward)) < 0: pts.reverse(); n = -n
    fu, fv = frame or frame_for(n)
    bp = [Vector(p) for p in (bounds or pts)]
    us = [p.dot(fu) for p in bp]; vs = [p.dot(fv) for p in bp]
    u0, u1, v0, v1 = min(us), max(us), min(vs), max(vs)
    r = REG[name]
    uvs = [(r[0] + (r[2] - r[0]) * (p.dot(fu) - u0) / max(u1 - u0, 1e-6),
            r[1] + (r[3] - r[1]) * (p.dot(fv) - v0) / max(v1 - v0, 1e-6)) for p in pts]
    return b.face([b.v(p) for p in pts], uvs, False)


def poly(b, pts, name, outward, frame=None):
    pts = [Vector(p) for p in pts]
    if len(pts) <= 4: return F(b, pts, name, outward, frame=frame)
    c = sum(pts, Vector()) / len(pts)
    for i in range(len(pts)):
        F(b, [c, pts[i], pts[(i + 1) % len(pts)]], name, outward, pts, frame)


def loft(b, r0, r1, name, caps=True, capname=None, special=()):
    """A closed solid between two rings of points (same order), faces outward from its centre. special:
    [(direction, region)]: faces whose normal is within ~25 deg of direction use that region."""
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


def prism(b, pol, y0, y1, name, capname=None, M=None, special=()):
    """A prism of the (x, z) polygon `pol` from y0 to y1 (M: a matrix applied to it)."""
    M = M or Matrix.Identity(4)
    loft(b, [M @ Vector((x, y0, z)) for x, z in pol], [M @ Vector((x, y1, z)) for x, z in pol], name, True, capname, special)


def blk(b, lo, hi, name, ch=0.0, capname=None, special=(), axis='y'):
    """A box from lo to hi, its edges along `axis` chamfered by ch."""
    lo, hi = Vector(lo), Vector(hi)
    if axis == 'y':
        prism(b, cham(lo.x, hi.x, lo.z, hi.z, ch), lo.y, hi.y, name, capname, None, special)
    elif axis == 'x':                            # polygon in (y, z), extruded along x
        M = Matrix(((0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
        prism(b, cham(lo.y, hi.y, lo.z, hi.z, ch), lo.x, hi.x, name, capname, M, special)
    else:                                        # polygon in (x, y), extruded along z
        M = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
        prism(b, cham(lo.x, hi.x, lo.y, hi.y, ch), lo.z, hi.z, name, capname, M, special)


def axes_for(axis):
    a = Vector(axis).normalized()
    u = Vector((1, 0, 0)) if abs(a.x) < 0.9 else Vector((0, 1, 0))
    u = (u - a * u.dot(a)).normalized(); v = a.cross(u)
    return a, u, v


def ngon(r, n, rot=None):
    """A regular n-gon of circumradius r in (x, z) (a flat on top and underneath by default)."""
    rot = math.pi / n if rot is None else rot
    return [(r * math.cos(rot + 2 * math.pi * k / n), r * math.sin(rot + 2 * math.pi * k / n)) for k in range(n)]


def nprism(b, c, axis, r, h0, h1, n, name, capname=None, rot=None):
    """An n-sided prism of circumradius r along the unit `axis` through c, from c + axis h0 to c + axis h1."""
    a, u, v = axes_for(axis)
    rot = math.pi / n if rot is None else rot
    ring = [u * (r * math.cos(rot + 2 * math.pi * k / n)) + v * (r * math.sin(rot + 2 * math.pi * k / n)) for k in range(n)]
    c = Vector(c)
    loft(b, [c + a * h0 + p for p in ring], [c + a * h1 + p for p in ring], name, True, capname)


def bolt(b, c, normal, r=0.012, h=0.01):
    """A hex bolt head standing on a surface at c (sunk 2 mm), facing `normal`."""
    nprism(b, c, normal, r, -0.002, h, 6, 'bolt')


def beam(b, p0, p1, side, hw, ht, name, ch=0.0):
    p0, p1 = Vector(p0), Vector(p1)
    a = (p1 - p0).normalized(); s = Vector(side); s = (s - a * s.dot(a)).normalized(); t = a.cross(s)
    pol = cham(-hw, hw, -ht, ht, ch)
    loft(b, [p0 + s * x + t * z for x, z in pol], [p1 + s * x + t * z for x, z in pol], name)


def lathe(b, prof, n, name, cx=0.0, cz=0.0, rot=None, names=None):
    """
    A faceted body of revolution round an axis along Y through (cx, cz): profile [(y, apothem)], n flat sides. Faces
    point away from the axis while y increases along the profile; at a constant y they face back (-Y) when r grows,
    forward when it shrinks. names: a region per band (else `name`). Returns the rings of points.
    """
    rot = math.pi / n if rot is None else rot
    k = 1 / math.cos(math.pi / n)
    rings = [[Vector((cx + r * k * math.cos(rot + 2 * math.pi * j / n), y, cz + r * k * math.sin(rot + 2 * math.pi * j / n)))
              for j in range(n)] for y, r in prof]
    for i in range(len(prof) - 1):
        nm = names[i] if names else name
        for j in range(n):
            j2 = (j + 1) % n
            q = [rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]]
            if (q[0] - q[1]).length < 1e-7: q = [q[0], q[2], q[3]]
            elif (q[2] - q[3]).length < 1e-7: q = [q[0], q[1], q[2]]
            n_ = newell(q)
            # the winding fixes the side: these rings run anticlockwise seen from +Y, so newell points outward
            F(b, q, nm, n_)
    return rings


def disc(b, ring, name, outward, frame=None):
    poly(b, ring, name, outward, frame)


def sphere(b, r, name, rings=12, segs=24, c=(0, 0, 0)):
    """A UV sphere (axis along Y) round c, mapped onto the region `name`."""
    c = Vector(c); reg = REG[name]
    def pt(i, j):
        la = -math.pi / 2 + math.pi * i / rings; lo = 2 * math.pi * j / segs
        return c + Vector((r * math.cos(la) * math.cos(lo), r * math.sin(la), r * math.cos(la) * math.sin(lo)))
    def uv(i, j): return (reg[0] + (reg[2] - reg[0]) * j / segs, reg[1] + (reg[3] - reg[1]) * i / rings)
    rows = [[b.v(pt(i, j)) for j in range(segs)] for i in range(1, rings)]
    for i in range(len(rows) - 1):
        for j in range(segs):
            j2 = (j + 1) % segs
            q = [rows[i][j], rows[i + 1][j], rows[i + 1][j2], rows[i][j2]]
            b.face(q, [uv(i + 1, j), uv(i + 2, j), uv(i + 2, j + 1), uv(i + 1, j + 1)], True, sum((v.co for v in q), Vector()) / 4 - c)
    mulib.cap(b, rows[0], c + Vector((0, -r, 0)), centre(name), Vector((0, -1, 0)))
    mulib.cap(b, rows[-1], c + Vector((0, r, 0)), centre(name), Vector((0, 1, 0)))

# ---------------------------------------------------------------- texture

def texture(part, out, spec, glows, plates=(), dials=(), seed=0, extra=None):
    """
    spec: {swatch: (colour, rim factor (worn > 1), gloss)}; glows: {swatch: emissive colour (near white)};
    plates: [dict(reg, size=(w, h) m, bg, border, lines=[(text, letter height m, centre height 0-1, colour)],
    bar=(centre height 0-1, thickness m, colour) or None)]; dials: [dict(reg, face, ring, marks, lume)].
    extra(alb, gl, hg, em): paints anything else. Writes <part>.png, _NRM, _Emissive.
    """
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, 31 + seed); fine = mulib.value_noise(N, N, 160, 32 + seed)
    alb[:] = (0.3, 0.31, 0.33)
    for name, (c, rim, g) in spec.items():
        r = REG[name]
        i = list(REG).index(name)
        cc, rr = i % 8, i // 8
        x0, x1, y0, y1 = cc * N // 8, (cc + 1) * N // 8, rr * N // 4, (rr + 1) * N // 4
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = np.clip(((xx + 0.5) / N - r[0]) / (r[2] - r[0]), 0, 1); t = np.clip(((yy + 0.5) / N - r[1]) / (r[3] - r[1]), 0, 1)
        d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
        edge = np.clip(1 - d / 0.08, 0, 1) ** 1.5
        wear = edge * (0.6 + 0.8 * fine[y0:y1, x0:x1])
        col = np.array(c) * (0.9 + 0.14 * grain[y0:y1, x0:x1, None]) * (0.96 + 0.06 * t[..., None])
        if name == 'stripe':                     # broad diagonal stripes (yellow/charcoal or as given)
            dark = ((s * 3 + t * 1.2) % 1.0) < 0.5
            col[dark] = np.array((0.08, 0.085, 0.09))
        col = col * (1 + (rim - 1) * np.clip(wear, 0, 1)[..., None])
        alb[y0:y1, x0:x1] = col; gl[y0:y1, x0:x1] = g * (1 + 0.3 * edge)
        hg[y0:y1, x0:x1] = np.clip(d / 0.08, 0, 1) * 3 + grain[y0:y1, x0:x1] * 0.5
        if name in glows:
            em[y0:y1, x0:x1] = np.array(glows[name]) * (0.85 + 0.15 * (1 - edge))[..., None]
    for p in plates:
        r = p['reg']
        x0, x1, y0, y1 = int(r[0] * N), int(r[2] * N), int(r[1] * N), int(r[3] * N)
        W, H = x1 - x0, y1 - y0
        yy, xx = np.mgrid[0:H, 0:W]
        s = (xx + 0.5) / W; t = (yy + 0.5) / H
        w_m, h_m = p['size']
        dm = np.minimum(np.minimum(s, 1 - s) * w_m, np.minimum(t, 1 - t) * h_m)   # distance to the edge (m)
        edge = np.clip(1 - dm / 0.008, 0, 1) ** 1.5
        st = np.zeros((H, W, 3), np.float32)
        st[:] = np.array(p['bg']) * (0.92 + 0.12 * grain[y0:y1, x0:x1, None])
        border = dm < p.get('border_w', 0.006)
        st[border] = (np.array(p['border']) * (1.05 + 0.25 * fine[y0:y1, x0:x1, None]))[border]
        pu, pv = W / w_m, H / h_m                # pixels per m
        for text, lh, mid, colour in p['lines']:
            ch = lh / 7
            cw = ch * 0.9
            n = len(text); tw = (n * 6 - 1) * cw
            if tw > w_m * 0.9: cw *= w_m * 0.9 / tw; tw = w_m * 0.9
            mulib.stencil(st, text, (W - tw * pu) / 2, mid * H, cw * pu, ch * pv, colour)
        if p.get('bar'):
            bm_, bt, bc = p['bar']
            st[int((bm_ * h_m - bt / 2) * pv):int((bm_ * h_m + bt / 2) * pv), int(0.06 * W):int(0.94 * W)] = bc
        alb[y0:y1, x0:x1] = st; gl[y0:y1, x0:x1] = p.get('gloss', 0.5)
        hg[y0:y1, x0:x1] = np.clip(dm / 0.008, 0, 1) * 3
    for dd in dials:
        r = dd['reg']
        x0, x1, y0, y1 = int(r[0] * N), int(r[2] * N), int(r[1] * N), int(r[3] * N)
        W, H = x1 - x0, y1 - y0
        yy, xx = np.mgrid[0:H, 0:W]
        px = ((xx + 0.5) / W) * 2 - 1; py = ((yy + 0.5) / H) * 2 - 1
        rr = np.hypot(px, py); ang = np.arctan2(px, py)          # 0 at the top, clockwise
        st = np.zeros((H, W, 3), np.float32); st[:] = dd['face']
        st[rr > 0.9] = dd['ring']
        e = np.zeros((H, W, 3), np.float32)
        n_marks = dd.get('n', 12)
        k = np.round(ang / (2 * math.pi) * n_marks)
        da = np.abs(ang - k * 2 * math.pi / n_marks) * rr       # distance across the mark
        major = (np.mod(k, 3) == 0)
        mark = (rr > np.where(major, 0.58, 0.68)) & (rr < 0.82) & (da < np.where(major, 0.07, 0.04))
        st[mark] = dd['marks']; e[mark] = dd['lume']
        if dd.get('arc'):                                         # a glowing arc (a charge gauge) inside the marks
            a0, a1, col = dd['arc']
            arc = (rr > 0.42) & (rr < 0.5) & (ang > a0) & (ang < a1)
            st[arc] = dd['marks']; e[arc] = col
        alb[y0:y1, x0:x1] = st; gl[y0:y1, x0:x1] = 0.8; em[y0:y1, x0:x1] = e
        hg[y0:y1, x0:x1] = np.clip((0.95 - rr) * 30, 0, 3)
    if extra: extra(alb, gl, hg, em)
    main = mulib.save_png(part, np.clip(alb, 0, 1), out, alpha=np.clip(gl, 0, 1))
    nrm = mulib.save_png(part + '_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png(part + '_Emissive', np.clip(em, 0, 1), out, shrink_by=2) if glows else None
    return main, nrm, glow


def material(part, tex, nrm, glow, colour, idle=0.4):
    mat = mulib.ksp_material(part, tex, nrm, glow, spec=0.45, shininess=0.5)
    if glow is None: return mat
    for it in mat.mumatprop.color.properties:          # a moderate glow by default, so it reads in the editor
        if it.name == '_EmissiveColor': it.value = (colour[0] * idle, colour[1] * idle, colour[2] * idle, 1)
    return mat

# ---------------------------------------------------------------- objects, checks, previews

def mesh(name, b, mat, parent):
    ng = [f for f in b.bm.faces if len(f.verts) > 4]          # n-gons: triangulate, so tangents export
    if ng:
        for f in bmesh.ops.triangulate(b.bm, faces=ng)['faces']: f.normal_update()
    return mulib.mesh_object(name, b.bm, mat, parent)


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def report(part, obs):
    bpy.context.view_layer.update()
    lo = Vector((1e9,) * 3); hi = -lo
    for ob in obs:
        for v in ob.data.vertices:
            p = ob.matrix_world @ v.co
            lo = Vector(map(min, lo, p)); hi = Vector(map(max, hi, p))
    t = sum(tris(o) for o in obs)
    print(f'{part}: {t} triangles; x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}')
    return lo, hi


def previews(folder, mat, glow_img, colour, views, strength=3.0, backface=True):
    """views: [(file, camera, target, glow on)]. Also renders '<first>-backfaces.png' with back faces magenta and prints
    how many magenta pixels it found (should be ~0)."""
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    if glow_img is not None:
        te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow_img
        mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*colour, 1)
        nt.links.new(te.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
    else:
        bsdf.inputs['Emission Color'].default_value = (0, 0, 0, 1)
    def g(s):
        def f(): bsdf.inputs['Emission Strength'].default_value = s
        return f
    mulib.render_previews(folder, [(f, cam, g(strength if on else 0.0), tgt) for f, cam, tgt, on in views])
    if not backface: return
    # back faces magenta: mix the BSDF with a magenta emission by Geometry.Backfacing
    out = nt.nodes['Material Output']
    geo = nt.nodes.new('ShaderNodeNewGeometry')
    em = nt.nodes.new('ShaderNodeEmission'); em.inputs['Color'].default_value = (1, 0, 1, 1); em.inputs['Strength'].default_value = 1
    ms = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(geo.outputs['Backfacing'], ms.inputs[0]); nt.links.new(bsdf.outputs[0], ms.inputs[1])
    nt.links.new(em.outputs[0], ms.inputs[2]); nt.links.new(ms.outputs[0], out.inputs['Surface'])
    sc = bpy.context.scene; sc.cycles.samples = 8; sc.cycles.use_denoising = False
    total = 0
    for f, cam, tgt, on in views[:2] + [('_bf_under', (cam[0] * 0.6, -cam[1], -abs(cam[2])), tgt, False)
                                        for f, cam, tgt, on in views[:1]]:
        name = 'backfaces-' + f.replace('.png', '') + '.png'
        mulib.render_previews(folder, [(name, cam, g(0.0), tgt)], size=400, samples=8)
        img = bpy.data.images.load(os.path.join(folder, name))
        px = np.array(img.pixels[:]).reshape(-1, 4)
        mag = int(((px[:, 0] > 0.6) & (px[:, 1] < 0.25) & (px[:, 2] > 0.6)).sum())
        total += mag
        print(f'Back-face check {name}: {mag} magenta pixels')
    print(f'Back-face check total: {total} magenta pixels')
