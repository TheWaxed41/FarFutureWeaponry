"""Hologram Generator, "projector dome": a low bevelled grey box on the hull with a dark collar on top and a round,
clear, faintly blue glass dome on the collar. Under the dome a turning projector head: a light-grey hub on a dark
pedestal carrying five lenses in dark barrels (one big lens on top, four smaller ones round it, tilted out). The lenses
glow blue while the holograms are out (ModuleFFWStateGlow on "lenses"), and the head turns slowly ("projectorHead",
round the part's out-of-hull axis).

Run with tools/model.py HologramGenerator. Writes model.mu, HologramGenerator.png (+_NRM, _Emissive), HologramGlass.png.

Axes (Blender): it attaches by its base, at the origin, and stands out of the hull along +Z; its top is +Y.
"projectorHead": origin on the dome's axis at the dome's floor (0, 0, FLOOR_Z), spins about its local +Z (= the part's
+Z). "lenses": its child, origin at the head's origin. Texture (1024 x 1024): u 0-0.5, v 0.5-1 the box's top (painted); u 0-0.5,
v 0.25-0.5 its -Y and +Y sides (the stencil);
u 0.5-1, v 0.5-1 a lens (radial, glowing); u 0.5-1, v 0.25-0.5 the dome's floor (radial); v 0-0.25 swatches in eight
columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap

# Sizes (m).
W, L, D = 0.5, 0.46, 0.12              # the box: across (x), along the hull (y), out from the hull (z)
BEV = 0.022                            # its edges' bevel
COLLAR_R = 0.228                       # the collar the dome sits in
COLLAR_H = 0.03                        # its height above the box
FLOOR_Z = D + COLLAR_H                 # the dome's floor (its base plane), the head's origin
DOME_R = 0.2                           # the glass's outer radius
GLASS_T = 0.004                        # its thickness (the inner wall faces in)
SEG = 40
# The head (its own frame: origin at the floor's centre, +Z out).
PED_R, PED_H = 0.05, 0.05              # the pedestal
HUB_C, HUB_R = 0.065, 0.092            # the hub: a sphere cap round (0, 0, HUB_C)
# The lenses: (tilt from +Z, azimuth, lens radius). The barrel is BARREL_T wider and stands BARREL_OUT off the hub.
LENSES = [(0.0, 0.0, 0.034)] + [(math.radians(52), math.radians(45 + 90 * k), 0.025) for k in range(4)]
BARREL_T, BARREL_OUT, LENS_SINK = 0.01, 0.022, 0.007
SW = {'grey': 0, 'dark': 1, 'light': 2, 'rim': 3, 'black': 4, 'metal': 5}
GREY = np.array([0.5, 0.52, 0.54]); DARK = np.array([0.16, 0.17, 0.18]); LIGHT = np.array([0.8, 0.81, 0.82])
GLOW = (150 / 255, 200 / 255, 255 / 255)


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def top_uv(x, y): return (0.01 + (x + W / 2) / W * 0.48, 0.51 + (y + L / 2) / L * 0.48)
def side_uv(x, z): return (0.01 + (x + W / 2) / W * 0.48, 0.26 + z / D * 0.23)
def lens_uv(dx, dz, r): return (0.75 + dx / r * 0.24, 0.75 + dz / r * 0.24)
def floor_uv(x, z): return (0.75 + x / DOME_R * 0.24, 0.375 + z / DOME_R * 0.12)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.35, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 40, 31)
    # The box's top (u 0.01-0.49, v 0.51-0.99) in box coordinates: grey, a seam round a big inset panel, a stencil.
    top = (u < 0.5) & (v >= 0.5)
    fx = (u - 0.01) / 0.48 * W - W / 2; fy = (v - 0.51) / 0.48 * L - L / 2
    alb[top] = GREY * (0.94 + 0.1 * grain[top, None])
    inset = 0.035
    seam = top & (np.maximum(np.abs(fx) - (W / 2 - inset), np.abs(fy) - (L / 2 - inset)) > -0.006) & \
        (np.maximum(np.abs(fx) - (W / 2 - inset), np.abs(fy) - (L / 2 - inset)) < 0.0)
    alb[seam] *= 0.45; hg[seam] = -1.5
    # A dark ring round the collar (its shadow line on the deck) and blue corner marks (big, simple).
    rr = np.hypot(fx, fy)
    alb[top & (rr < COLLAR_R + 0.012)] = DARK
    for sx in (-1, 1):
        for sy in (-1, 1):
            m = top & (np.abs(fx - sx * (W / 2 - 0.075)) < 0.03) & (np.abs(fy - sy * (L / 2 - 0.075)) < 0.03) & \
                (rr > COLLAR_R + 0.02)
            alb[m] = (0.2, 0.36, 0.62)
    # The box's sides along x (u 0.01-0.49, v 0.26-0.49: x across, z up): grey, a blue band, the stencil.
    side = (u < 0.5) & (v >= 0.25) & (v < 0.5)
    sx_ = (u - 0.01) / 0.48 * W - W / 2; sz = (v - 0.26) / 0.23 * D
    alb[side] = GREY * (0.94 + 0.1 * grain[side, None])
    band = side & (np.abs(sz - D * 0.5) < 0.026) & (np.abs(sx_) > 0.13) & (np.abs(sx_) < W / 2 - 0.04)
    alb[band] = (0.2, 0.36, 0.62)
    img = alb[256:512, :512]
    cx_, cy_ = 0.48 * N / W * 0.0055, 0.23 * N / D * 0.0055
    mulib.stencil(img, 'BOBRIGH', int(round((0.01 + (-7 * 6 * 0.0055 / 2 + W / 2) / W * 0.48) * N)), int(round(0.01 * N + D * 0.5 / D * 0.23 * N)),
                  cx_, cy_, (0.9, 0.9, 0.86))
    # A lens (u 0.51-0.99, v 0.51-0.99, radial): dark blue glass, a glowing core and ring, a dark rim.
    lens = (u >= 0.5) & (v >= 0.5)
    lx = (u - 0.75) / 0.24; lz = (v - 0.75) / 0.24
    lr = np.hypot(lx, lz)
    core = np.clip(1 - lr / 0.75, 0, 1)
    c = np.stack([0.08 + 0.5 * core, 0.12 + 0.6 * core, 0.2 + 0.7 * core], -1)
    ring = (lr > 0.55) & (lr < 0.68)
    c[ring] = (0.35, 0.5, 0.75)
    c[lr > 0.88] = (0.05, 0.05, 0.06)
    alb[lens] = c[lens]; gl[lens] = 0.95
    e = np.stack([0.75 + 0.25 * core, 0.85 + 0.15 * core, np.ones_like(core)], -1) * (0.55 + 0.45 * core)[..., None]
    e[ring] = (0.85, 0.92, 1.0)
    e[lr > 0.88] = 0
    em[lens] = e[lens]
    # The dome's floor (u 0.51-0.99, v 0.255-0.495, radial): dark with two lighter rings (the track the head turns in).
    fl = (u >= 0.5) & (v >= 0.25) & (v < 0.5)
    ox = (u - 0.75) / 0.24 * DOME_R; oz = (v - 0.375) / 0.12 * DOME_R
    orr = np.hypot(ox, oz)
    alb[fl] = (0.3, 0.31, 0.33)
    tr = fl & (np.abs(orr - 0.085) < 0.012)
    alb[tr] = (0.32, 0.33, 0.35); hg[tr] = 1.0
    tr2 = fl & (np.abs(orr - 0.17) < 0.01)
    alb[tr2] = (0.2, 0.34, 0.55)
    # Swatches (v 0-0.25).
    w = N // 8
    for nm, cc, g in (('grey', GREY, 0.35), ('dark', DARK, 0.45), ('light', LIGHT, 0.4), ('rim', (0.27, 0.28, 0.3), 0.5),
                      ('black', (0.05, 0.05, 0.055), 0.6), ('metal', (0.6, 0.61, 0.63), 0.65)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(cc) * (0.94 + 0.1 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    main = mulib.save_png('HologramGenerator', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('HologramGenerator_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('HologramGenerator_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def upright(bm):
    """Turn geometry built round the Y axis (revolve's) to stand along +Z: y becomes z, z becomes -y."""
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def merge(b, other, mat=None):
    if mat is not None:
        bmesh.ops.transform(other.bm, matrix=mat, verts=list(other.bm.verts))
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def frame(y_to, origin):
    """A matrix taking geometry built along +Y to point along y_to, its origin moved to origin."""
    q = Vector((0, 1, 0)).rotation_difference(Vector(y_to).normalized())
    return Matrix.Translation(Vector(origin)) @ q.to_matrix().to_4x4()


def disc(b, y, r, seg, uvf, facing=1):
    """A flat disc facing +Y (or -Y) at height y on the axis; uvf(x, z) gives each point's UV."""
    centre = b.v(Vector((0, y, 0)))
    ring = [b.v(Vector((r * math.cos(2 * math.pi * j / seg), y, r * math.sin(2 * math.pi * j / seg)))) for j in range(seg)]
    for j in range(seg):
        j2 = (j + 1) % seg
        b.face([centre, ring[j], ring[j2]], [uvf(0, 0), uvf(ring[j].co.x, ring[j].co.z), uvf(ring[j2].co.x, ring[j2].co.z)],
               False, Vector((0, facing, 0)))


def body(b):
    """The box (bevelled; its top carries the painted deck), the collar, and the dome's floor."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=(W, L, D), verts=list(bm.verts))
    bmesh.ops.translate(bm, vec=(0, 0, D / 2), verts=list(bm.verts))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=BEV, segments=1, affect='EDGES')
    me = bpy.data.meshes.new('tmp'); bm.to_mesh(me); bm.free()
    nb = bmesh.new(); nb.from_mesh(me); bpy.data.meshes.remove(me)
    uv = nb.loops.layers.uv.new('UV')
    for f in nb.faces:
        f.normal_update()
        for l in f.loops:
            co = l.vert.co
            if f.normal.z > 0.9: l[uv].uv = top_uv(co.x, co.y)
            elif abs(f.normal.y) > 0.9: l[uv].uv = side_uv(-co.x if f.normal.y > 0 else co.x, co.z)
            else: l[uv].uv = sw('grey', (co.x + co.y) / 1.0 + 0.5, co.z / D)
    me = bpy.data.meshes.new('tmp'); nb.to_mesh(me); nb.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)
    # The collar (built along Y, turned upright): up from inside the deck, a chamfer in, its top in to the glass.
    c = mulib.Builder()
    prof = [(D - 0.004, COLLAR_R), (FLOOR_Z - 0.008, COLLAR_R), (FLOOR_Z, COLLAR_R - 0.008), (FLOOR_Z, DOME_R)]
    revolve(c, prof, sw_any('rim'), False, seg=SEG)
    disc(c, FLOOR_Z, DOME_R, SEG, floor_uv)
    upright(c.bm)
    merge(b, c)


def dome():
    """The glass: a hemisphere (its base a little below the floor, inside the collar), an inner wall GLASS_T in facing
    in, and the ring between them at the base."""
    b = mulib.Builder()
    rows = 11
    base = FLOOR_Z - 0.004
    def prof(r):
        pts = [(base, r)]
        for k in range(rows):
            t = (math.pi / 2) * k / rows
            pts.append((FLOOR_Z + r * math.sin(t), r * math.cos(t)))
        return pts
    uv = lambda y, a: (0.5, 0.5)
    po = prof(DOME_R); pi_ = prof(DOME_R - GLASS_T)
    outer = revolve(b, po, uv, True, seg=SEG)
    inner = revolve(b, list(reversed(pi_)), uv, True, seg=SEG)
    cap(b, outer[-1], (0, FLOOR_Z + DOME_R, 0), (0.5, 0.5), Vector((0, 1, 0)))
    cap(b, inner[0], (0, FLOOR_Z + DOME_R - GLASS_T, 0), (0.5, 0.5), Vector((0, -1, 0)))
    for j in range(SEG):
        j2 = (j + 1) % SEG
        b.face([outer[0][j], outer[0][j2], inner[-1][j2], inner[-1][j]], [(0.5, 0.5)] * 4, False, Vector((0, -1, 0)))
    upright(b.bm)
    return b


def lens_dir(tilt, az):
    return Vector((math.sin(tilt) * math.cos(az), math.sin(tilt) * math.sin(az), math.cos(tilt)))


def head():
    """The head (its frame: origin at the floor's centre): the pedestal, the hub, the five lens barrels."""
    b = mulib.Builder()
    h = mulib.Builder()
    def hub_uv(y, a): return sw('dark' if y < PED_H + 0.002 else 'light', a / (2 * math.pi), 0.5)
    prof = [(0.0, PED_R), (PED_H, PED_R), (PED_H, HUB_R * 0.82), (HUB_C, HUB_R)]
    for k in range(1, 7):
        t = (math.pi / 2) * k / 7
        prof.append((HUB_C + HUB_R * math.sin(t), HUB_R * math.cos(t)))
    rings = revolve(h, prof, hub_uv, True, seg=28)
    for f in h.bm.faces:                         # (the pedestal and its shoulder flat-shaded)
        if min(l.vert.co.y for l in f.loops) < PED_H + 0.001: f.smooth = False
    cap(h, rings[0], (0, 0, 0), sw('dark'), Vector((0, -1, 0)))
    cap(h, rings[-1], (0, HUB_C + HUB_R, 0), sw('light'), Vector((0, 1, 0)))
    upright(h.bm)
    merge(b, h)
    for tilt, az, r in LENSES:
        d = lens_dir(tilt, az)
        rb = r + BARREL_T
        y0, y1 = HUB_R - 0.03, HUB_R + BARREL_OUT
        k = mulib.Builder()
        bp = [(y0, rb), (y1 - 0.006, rb), (y1, rb - 0.005), (y1, r), (y1 - LENS_SINK, r)]
        rr = revolve(k, bp, sw_any('dark'), False, seg=16)
        disc(k, y1 - LENS_SINK, r, 16, lambda x, z: sw('black'))     # (behind the lens: closes the barrel)
        cap(k, rr[0], (0, y0, 0), sw('dark'), Vector((0, -1, 0)))
        merge(b, k, frame(d, Vector((0, 0, HUB_C))))
    return b


def lenses():
    """The lens glasses (the head's frame): low convex discs in the barrels' mouths, mapped onto the lens texture."""
    b = mulib.Builder()
    for tilt, az, r in LENSES:
        d = lens_dir(tilt, az)
        y = HUB_R + BARREL_OUT - LENS_SINK + 0.0005
        k = mulib.Builder()
        seg, n = 16, 3
        th = [2 * math.pi * j / seg for j in range(seg)]
        rings = []
        for i in range(n):
            rr = r * (1 - i / n)
            yy = y + 0.006 * math.sin(math.pi / 2 * i / n)
            rings.append([(k.v(Vector((rr * math.cos(t), yy, rr * math.sin(t)))), rr, t) for t in th])
        tip = k.v(Vector((0, y + 0.006, 0)))
        for i in range(n):
            for j in range(seg):
                j2 = (j + 1) % seg
                a, ra, ta = rings[i][j]; bb, rb_, tb = rings[i][j2]
                if i + 1 < n:
                    c_, rc, tc = rings[i + 1][j2]; e_, re, te = rings[i + 1][j]
                    k.face([a, e_, c_, bb], [lens_uv(ra * math.cos(ta), ra * math.sin(ta), r), lens_uv(re * math.cos(te), re * math.sin(te), r),
                                             lens_uv(rc * math.cos(tc), rc * math.sin(tc), r), lens_uv(rb_ * math.cos(tb), rb_ * math.sin(tb), r)],
                           True, Vector((0, 1, 0)))
                else:
                    k.face([a, tip, bb], [lens_uv(ra * math.cos(ta), ra * math.sin(ta), r), lens_uv(0, 0, r),
                                          lens_uv(rb_ * math.cos(tb), rb_ * math.sin(tb), r)], True, Vector((0, 1, 0)))
        merge(b, k, frame(d, Vector((0, 0, HUB_C))))
    return b


def preview_glow(mat, img, colour, strength):
    nt = mat.node_tree
    bsdf = nt.nodes['Principled BSDF']
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = img
    mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
    mix.inputs['Factor'].default_value = 1.0
    nt.links.new(te.outputs['Color'], mix.inputs[6])
    mix.inputs[7].default_value = (colour[0], colour[1], colour[2], 1)
    nt.links.new(mix.outputs[2], bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = strength


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    g_tex = mulib.save_png('HologramGlass', np.ones((32, 32, 3), np.float32), out)
    mat = mulib.ksp_material('HologramGenerator', tex, nrm, glow, spec=0.35, shininess=0.35)
    m_lens = mulib.ksp_material('HologramLens', tex, nrm, glow, spec=0.6, shininess=0.7)
    m_glass = mulib.glass_material('HologramGlass', g_tex, (0.42, 0.58, 0.8), 0.32)     # (clear, faintly blue)
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    tris = b.tris()
    mulib.mesh_object('HologramBase', b.bm, mat, model)
    ph = mulib.empty('projectorHead', model, (0, 0, FLOOR_Z))
    h = head(); tris += h.tris()
    mulib.mesh_object('head', h.bm, mat, ph)
    ln = lenses(); tris += ln.tris()
    lens_ob = mulib.mesh_object('lenses', ln.bm, m_lens, ph)
    gd = dome(); tris += gd.tris()
    dome_ob = mulib.mesh_object('HologramDome', gd.bm, m_glass, model)
    print(f'Hologram generator: {tris} triangles.')
    pts = [Vector((sx * W / 2, sy * L / 2, z)) for sx in (-1, 1) for sy in (-1, 1) for z in (0, D)]
    pts += [Vector((DOME_R * math.cos(a) * math.cos(e), DOME_R * math.sin(a) * math.cos(e), FLOOR_Z + DOME_R * math.sin(e)))
            for a in [2 * math.pi * j / 12 for j in range(12)] for e in (0, 0.5, 1.0, 1.57)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        preview_glow(m_lens, glow, GLOW, 6.0)
        # (preview: stood up, its dome towards the light from -Y; the head turned a little)
        model.rotation_euler = (math.radians(90), 0, 0)
        ph.rotation_euler = (0, 0, math.radians(20))
        tgt = (0, -0.12, 0)
        mulib.render_previews(o['preview'], [
            ('holo-front.png', (0.75, -2.0, 0.75), None, tgt),
            ('holo-side.png', (2.0, -0.6, 0.35), None, (0, -0.1, 0)),
            ('holo-close.png', (0.35, -1.0, 0.4), None, (0, -0.2, 0)),
            ('holo-noglass.png', (0.35, -1.0, 0.4), lambda: setattr(dome_ob, 'hide_render', True), (0, -0.2, 0)),
        ])


main()
