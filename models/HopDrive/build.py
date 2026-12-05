"""Alcubierre Micro-Hop Drive: a 1 m dark gunmetal pod, tapered at both ends with violet tips, held
off the hull by two streamlined struts on a low fairing plate. Round its middle, a thick glowing violet warp ring rides
in a collar track (two flanges on the body): four chunky spokes run from a hub band in the track out to the ring and
turn with it, and dark clamps where they meet the ring show the spin. Near each end of the pod, a recessed band shows a
glowing violet core through four slots between ribs.

Run with tools/model.py HopDrive. Writes model.mu, HopDrive.png (+_NRM, _Emissive).

Transforms:
- "warpRing": the ring, its spokes, clamps and hub band; origin on the pod's axis at the ring's centre, unrotated.
  It spins about the pod's axis: Blender +Y = Unity +Z (either sign).
- "warpCore": the two glowing core bands in the slots (static).
Both glow by ModuleFFWStateGlow (_EmissiveColor on instanced materials); their _Emissive areas are bright, all else is
black.

Axes (Blender): the part attaches by its plate, flat on z = 0 at the origin, and stands out of the hull along +Z; the
pod's axis runs along +Y (the part's "top") at z = AXIS_Z. The axis sits higher than 0.3 m so the 0.32 m ring clears the
plate. Texture (1024 x 1024): v 0.5-1 the pod body (u along the pod, -Y to +Y; v round it from the top), v 0-0.25
swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import mulib
from mulib import revolve, cap, box, bar

# Sizes (m).
AXIS_Z = 0.38                  # the pod's axis above the hull
POD_L, POD_R = 1.0, 0.15       # pod length (y -0.5 to 0.5) and radius
RING_R, RING_T = 0.275, 0.045  # the warp ring: centre-line radius and tube radius (outer radius 0.32)
FLANGE_Y0, FLANGE_Y1, FLANGE_R = 0.045, 0.068, 0.186    # the collar's two flanges (|y| from-to) and radius
HUB_Y, HUB_R0, HUB_R1 = 0.035, 0.153, 0.172             # the ring's hub band in the track
GROOVE_Y0, GROOVE_Y1, CORE_R = 0.17, 0.26, 0.125        # the core slots' band (|y|) and its floor radius
RIB_W = 0.065                  # the ribs between the slots (across)
STRUT_Y = (0.10, 0.38)         # the struts' span (|y|)
PLATE = (0.07, 0.44, 0.03)     # the fairing plate: half-width, half-length, height
SEG = 40
SW = {'gun': 0, 'dark': 1, 'violet': 2, 'metal': 3, 'ring': 4, 'core': 5, 'pylon': 6, 'clamp': 7}
GUN = np.array([0.25, 0.26, 0.29]); VIOLET = np.array([0.45, 0.25, 0.7]); GLOW = np.array([170, 90, 255]) / 255

# The pod's outline [(y, r)], from the back (-Y) to the front; the collar and the slot bands are cut out of it below.
HALF = [(0.5, 0.03), (0.485, 0.06), (0.46, 0.085), (0.42, 0.11), (0.37, 0.13), (0.32, 0.142), (0.26, 0.148)]


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def body_uv(y, a): return (0.005 + 0.99 * (y + 0.5), 0.505 + 0.49 * a / (2 * math.pi))

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.35, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    body = v >= 0.5
    py = (u - 0.005) / 0.99 - 0.5                  # the pod's y
    pa = (v - 0.505) / 0.49 * 2 * math.pi          # angle from the top
    ay = np.abs(py)
    grain = mulib.value_noise(N, N, 40, 7)
    # Broad plating: a tone per section along the pod and per quarter round it (no seams, no small patches).
    sect = np.digitize(py, [-0.32, -0.17, -FLANGE_Y1, FLANGE_Y1, 0.17, 0.32])
    quarter = np.floor(((pa + math.pi / 4) % (2 * math.pi)) / (math.pi / 2))
    tone = 0.92 + 0.07 * ((sect * 3 + quarter * 2) % 3) / 2
    col = GUN[None, None, :] * (tone * (0.95 + 0.08 * grain))[..., None]
    alb[body] = col[body]
    hg[body] = 0.6 * ((sect + quarter) % 2)[body]
    # Violet: the tips and the collar flanges.
    vio = body & ((ay > 0.43) | ((ay > FLANGE_Y0 - 0.002) & (ay < FLANGE_Y1 + 0.002)))
    alb[vio] = VIOLET * (0.95 + 0.08 * grain[vio, None]); gl[vio] = 0.55
    # The track floor between the flanges and the slot bands' walls: dark.
    dark = body & ((ay < FLANGE_Y0 - 0.002) | ((ay > GROOVE_Y0 - 0.003) & (ay < GROOVE_Y1 + 0.003)))
    alb[dark] = (0.08, 0.08, 0.09)
    gl[body & ~vio] = 0.4
    # Swatches (v 0-0.25).
    w = N // 8
    for nm, c, g in (('gun', GUN, 0.4), ('dark', (0.08, 0.08, 0.09), 0.4), ('violet', VIOLET, 0.55), ('metal', (0.45, 0.45, 0.48), 0.6),
                     ('ring', (0.62, 0.45, 0.92), 0.8), ('core', (0.62, 0.45, 0.9), 0.7), ('pylon', GUN * 1.3, 0.35), ('clamp', (0.13, 0.13, 0.15), 0.5)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.95 + 0.08 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    for nm in ('ring', 'core'):
        k = SW[nm]; em[:N // 4, k * w:(k + 1) * w] = GLOW
    main = mulib.save_png('HopDrive', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('HopDrive_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png('HopDrive_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def pod(b):
    """The body: back tip, slot band, collar, slot band, front tip (one profile, the slot floors left out for the core)."""
    back = [(-y, r) for y, r in HALF]
    front = [(y, r) for y, r in reversed(HALF)]
    collar = [(FLANGE_Y1, POD_R), (FLANGE_Y1, FLANGE_R - 0.008), (FLANGE_Y1 - 0.008, FLANGE_R), (FLANGE_Y0, FLANGE_R), (FLANGE_Y0, POD_R)]
    # Profile pieces from -Y to +Y; each slot band: wall down to CORE_R, (the core: separate), wall back up.
    pieces = [
        back + [(-GROOVE_Y1, CORE_R)],
        [(-GROOVE_Y0, CORE_R), (-GROOVE_Y0, POD_R), (-0.12, POD_R)] + [(-y, r) for y, r in collar]
        + [(y, r) for y, r in reversed(collar)] + [(0.12, POD_R), (GROOVE_Y0, POD_R), (GROOVE_Y0, CORE_R)],
        [(GROOVE_Y1, CORE_R)] + front,
    ]
    for prof in pieces:
        rings = revolve(b, prof, body_uv, True, 0, AXIS_Z, SEG)
        if prof[0][0] == -0.5: cap(b, rings[0], (0, -0.5, AXIS_Z), body_uv(-0.5, 0), Vector((0, -1, 0)))
        if prof[-1][0] == 0.5: cap(b, rings[-1], (0, 0.5, AXIS_Z), body_uv(0.5, 0), Vector((0, 1, 0)))
    # Ribs across the slot bands (bottom, sides, top): the gaps between them are the slots.
    for s in (-1, 1):
        yc = s * (GROOVE_Y0 + GROOVE_Y1) / 2
        for th in (-math.pi / 2, 0, math.pi / 2, math.pi):
            out = Vector((math.cos(th), 0, math.sin(th))); side = Vector((-math.sin(th), 0, math.cos(th)))
            r0, r1 = CORE_R - 0.01, 0.149
            box(b, Vector((0, yc, AXIS_Z)) + out * ((r0 + r1) / 2), (r1 - r0, GROOVE_Y1 - GROOVE_Y0 + 0.004, RIB_W),
                sw('gun'), (out, Vector((0, 1, 0)), side))


def core():
    """The two glowing bands at the slots' floor (origin at the part's origin)."""
    b = mulib.Builder()
    for s in (-1, 1):
        y0, y1 = sorted((s * GROOVE_Y0, s * GROOVE_Y1))
        revolve(b, [(y0 - 0.002, CORE_R), (y1 + 0.002, CORE_R)], sw_any('core'), True, 0, AXIS_Z, SEG)
    return b


def pylon(b):
    """A low fairing plate on the hull (rounded ends, chamfered top edge) and two streamlined struts up into the pod."""
    hw, hl, h = PLATE
    def outline(inset):
        pts = []
        for end in (1, -1):              # a stadium: straight sides, round ends
            for k in range(9):
                a = math.pi * k / 8
                pts.append(Vector(((hw - inset) * math.cos(a) * end, end * (hl - hw) + (hw - inset) * math.sin(a) * end, 0)))
        return pts
    lo = outline(0); top = outline(0.02)
    bot_r = [b.v(p) for p in lo]
    mid_r = [b.v(p + Vector((0, 0, h * 0.4))) for p in lo]
    top_r = [b.v(p + Vector((0, 0, h))) for p in top]
    n = len(lo)
    for i in range(n):
        j = (i + 1) % n
        c = (lo[i] + lo[j]) / 2
        b.face([bot_r[i], bot_r[j], mid_r[j], mid_r[i]], [sw('pylon')] * 4, False, c)
        b.face([mid_r[i], mid_r[j], top_r[j], top_r[i]], [sw('pylon')] * 4, False, c + Vector((0, 0, 1)))
    for ring, z in ((top_r, 1), (bot_r, -1)):
        f = b.face(ring, [sw('pylon', 0.5 + p.co.x / 0.3, 0.5 + p.co.y / 1.0) for p in ring], False, Vector((0, 0, z)))
        for t in bmesh.ops.triangulate(b.bm, faces=[f])['faces']: t.normal_update()
    # Struts: a six-sided aerofoil section, narrower at the top, from the plate up inside the pod.
    for s in (-1, 1):
        ya, yb = STRUT_Y
        yc, hlen = s * (ya + yb) / 2, (yb - ya) / 2
        def sect(z, half_w, half_l):
            return [Vector((0, yc - half_l, z)), Vector((half_w, yc - half_l * 0.4, z)), Vector((half_w, yc + half_l * 0.3, z)),
                    Vector((0, yc + half_l, z)), Vector((-half_w, yc + half_l * 0.3, z)), Vector((-half_w, yc - half_l * 0.4, z))]
        if s < 0:
            sect0 = sect
            def sect(z, half_w, half_l): return [Vector((p.x, 2 * yc - p.y, p.z)) for p in sect0(z, half_w, half_l)][::-1]
        z0, z1 = h - 0.005, AXIS_Z - 0.115
        a = [b.v(p) for p in sect(z0, 0.032, hlen)]
        c = [b.v(p) for p in sect(z1, 0.022, hlen * 0.85)]
        m = len(a)
        for i in range(m):
            j = (i + 1) % m
            mid = (a[i].co + a[j].co + c[i].co + c[j].co) / 4
            b.face([a[i], a[j], c[j], c[i]], [sw('pylon', i / m, 0), sw('pylon', (i + 1) / m, 0), sw('pylon', (i + 1) / m, 1), sw('pylon', i / m, 1)],
                   False, mid - Vector((0, yc, mid.z)))
        for ring, d in ((a, -1), (c, 1)):
            f = b.face(ring, [sw('pylon')] * m, False, Vector((0, 0, d)))
            for t in bmesh.ops.triangulate(b.bm, faces=[f])['faces']: t.normal_update()


def ring():
    """The warp ring (local frame: origin at its centre on the pod's axis; the axis along +Y): a torus, four spokes from
    a hub band in the collar track, dark clamps where the spokes meet the ring."""
    b = mulib.Builder()
    nmaj, nmin = 48, 12
    Y = Vector((0, 1, 0))
    def pt(i, k):
        ph = 2 * math.pi * i / nmaj; ps = 2 * math.pi * k / nmin
        rad = Vector((math.cos(ph), 0, math.sin(ph)))
        return rad * RING_R + (rad * math.cos(ps) + Y * math.sin(ps)) * RING_T
    vs = [[b.v(pt(i, k)) for k in range(nmin)] for i in range(nmaj)]
    for i in range(nmaj):
        i2 = (i + 1) % nmaj
        for k in range(nmin):
            k2 = (k + 1) % nmin
            q = [vs[i][k], vs[i2][k], vs[i2][k2], vs[i][k2]]
            ph = 2 * math.pi * (i + 0.5) / nmaj
            centre = Vector((math.cos(ph), 0, math.sin(ph))) * RING_R
            uvs = [sw('ring', i / nmaj * 4 % 1, k / nmin), sw('ring', i / nmaj * 4 % 1 + 1 / nmaj * 4, k / nmin),
                   sw('ring', i / nmaj * 4 % 1 + 1 / nmaj * 4, (k + 1) / nmin), sw('ring', i / nmaj * 4 % 1, (k + 1) / nmin)]
            b.face(q, uvs, True, sum((v.co for v in q), Vector()) / 4 - centre)
    # The hub band riding in the track (a closed rectangular section).
    revolve(b, [(-HUB_Y, HUB_R0), (-HUB_Y, HUB_R1), (HUB_Y, HUB_R1), (HUB_Y, HUB_R0), (-HUB_Y, HUB_R0)], sw_any('clamp'), False, 0, 0, SEG)
    for th in (math.pi / 4, 3 * math.pi / 4, 5 * math.pi / 4, 7 * math.pi / 4):
        out = Vector((math.cos(th), 0, math.sin(th))); side = Vector((-math.sin(th), 0, math.cos(th)))
        bar(b, out * (HUB_R1 - 0.006), out * (RING_R - RING_T + 0.012), 0.04, 0.04, sw('metal'))
        box(b, out * RING_R, (2 * RING_T + 0.024, 2 * RING_T + 0.024, 0.06), sw('clamp'), (out, Y, side))
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('HopDrive', tex, nrm, glow, spec=0.45, shininess=0.4)
    model = mulib.root('model')
    b = mulib.Builder(); pod(b); pylon(b)
    tris = b.tris()
    mulib.mesh_object('HopDrive', b.bm, mat, model)
    c = core(); tris += c.tris()
    mulib.mesh_object('warpCore', c.bm, mat, model)
    r = ring(); tris += r.tris()
    ring_ob = mulib.mesh_object('warpRing', r.bm, mat, model)
    ring_ob.location = (0, 0, AXIS_Z)
    print(f'Hop drive: {tris} triangles; {AXIS_Z + RING_R + RING_T:.3f} m tall.')
    # Colliders: the pod, the ring's disc, the plate and struts.
    pts = [Vector((r_ * math.cos(a), y, AXIS_Z + r_ * math.sin(a))) for y, r_ in HALF + [(-y, r_) for y, r_ in HALF]
           for a in [2 * math.pi * k / 12 for k in range(12)]]
    mulib.hull_collider(model, pts)
    rr = RING_R + RING_T
    mulib.hull_collider(model, [Vector((rr * math.cos(a), y, AXIS_Z + rr * math.sin(a))) for a in [2 * math.pi * k / 16 for k in range(16)]
                                for y in (-RING_T, RING_T)], 'collider_ring')
    mulib.box_collider(model, (-PLATE[0], -PLATE[1], 0), (PLATE[0], PLATE[1], AXIS_Z - 0.1), 'collider_pylon')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        def glow_on(k):
            return lambda: bsdf.inputs['Emission Strength'].__setattr__('default_value', k)
        ring_ob.rotation_euler = (0, math.radians(20), 0)
        aim = (0, 0, AXIS_Z - 0.05)
        mulib.render_previews(o['preview'], [
            ('hopdrive-off.png', (2.0, -1.9, 1.5), glow_on(0), aim),
            ('hopdrive-on.png', (2.0, -1.9, 1.5), glow_on(2.5), aim),
            ('hopdrive-side.png', (2.8, -0.3, 0.5), glow_on(2.5), aim),
            ('hopdrive-front.png', (0.5, -2.8, 0.9), glow_on(2.5), aim),
        ])


main()
