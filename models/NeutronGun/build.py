"""Neutron Gun, a "gravity lens stack": gravitational field manipulation accelerates neutrons (it was meant for
radiotherapy). A clinical white emitter block with pale blue-grey chamfers and a big radiation trefoil on each side,
on a saddle and a pylon on the hull; a slim barrel forward from it threaded through three evenly spaced "gravity lens"
discs (chunky pale blue-grey rims, glowing electric-blue rings recessed in both faces), then a short flared muzzle tip
with a glowing core.

Transforms (a fixed gun, BDArmory ModuleWeapon):
- "fireTransform" (empty, identity, child of the model root): 3 cm in front of the muzzle, on the barrel axis.
- "lenses" (empty at the origin, child of the model root): the glow group for ModuleFFWStateGlow (suggested colour
  electric blue (60, 150, 255)): mesh "lensGlow", the three discs' glowing rings (both faces) and the muzzle core.

Run with tools/model.py NeutronGun. Writes model.mu, NeutronGun.png (+_NRM, _Emissive).

Axes (Blender): the part attaches by its saddle at the origin (under roughly the centre of mass) and stands out of the
hull along +Z; it fires along +Y. Texture (1024 x 1024): u 0-0.5, v 0.5-1 the block's sides (white, the radiation
trefoil on a yellow disc; both sides share it); u 0.5-1, v 0.5-0.75 the block's top (the BOBRIGH stencil along it);
v 0-0.25 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box

# Sizes (m), along +Y (forward), Z up; the origin is at the hull under roughly the centre of mass.
AX = 0.36                              # the barrel axis' height
B0, B1 = -0.7, -0.1                    # the emitter block (back, front)
BW, BH, BC = 0.25, 0.225, 0.06         # its half width, half height, chamfer
SAD = (-0.66, -0.12, 0.3, 0.22)        # the saddle under the block: y from, to, half width at the hull, at the top
PYL = (-0.2, 0.1, 0.09)                # the pylon up to the barrel: y from, to, half width
FOOT = (-0.72, 0.14, 0.33)             # the foot plate on the hull: y from, to, half width
BAR_R = 0.11                           # the barrel
DISC_Y = (0.25, 0.7, 1.15)             # the gravity lenses' centres
DR, DT = 0.275, 0.05                   # a lens' outer radius, half thickness
RIM_IN, HUB_R, HUB_T, GLOW_D = 0.2, 0.135, 0.045, 0.025   # rim inner radius, hub, hub half thickness, glow floor depth
MZ0, MZ1, MZ_R, CORE_R = 1.5, 1.7, 0.15, 0.075             # the muzzle tip (from, to, outer, core radius)
SEG = 40
SW = {'white': 0, 'trim': 1, 'dark': 2, 'black': 3, 'metal': 4, 'glow': 5, 'base': 6, 'yellow': 7}
WHITE = np.array([0.9, 0.91, 0.92]); TRIM = np.array([0.62, 0.68, 0.75]); DARK = np.array([0.12, 0.13, 0.15])
BASE = np.array([0.5, 0.54, 0.58])
GLOW = np.array([60, 150, 255]) / 255


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5 + 0.45 * math.sin(4 * y))   # (UVs that vary both ways: sound tangents)
def flat(name):
    """A prism uvf: the swatch, with UVs projected along the face so they vary both ways (sound tangents)."""
    def f(p, n):
        a = max(range(3), key=lambda i: abs(n[i])); i, j = [k for k in range(3) if k != a]
        return sw(name, 0.5 + 0.4 * math.sin(2 * p[i]), 0.5 + 0.4 * math.sin(2 * p[j]))
    return f
K = 0.8                                # uv per metre on the painted block faces
def side_uv(y, z): return (0.01 + K * (y - B0), 0.75 + K * (z - AX))
def top_uv(x, y): return (0.51 + K * (y - B0), 0.625 - K * x)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 40, 21)
    # The block's sides: white, a big trefoil (black on a yellow disc with a black ring) in the middle.
    sd = (u < 0.5) & (v >= 0.5)
    alb[sd] = (WHITE * (0.96 + 0.05 * grain[..., None]))[sd]; gl[sd] = 0.45
    cu, cv = 0.01 + K * 0.3, 0.75                     # the side's centre
    R = K * 0.155                                     # the disc's radius (uv)
    dx, dy = (u - cu) / R, (v - cv) / R
    r = np.hypot(dx, dy); ang = np.degrees(np.arctan2(dy, dx)) % 360
    blade = np.zeros_like(r, bool)
    for a0 in (90, 210, 330):
        d = np.abs((ang - a0 + 180) % 360 - 180)
        blade |= (d < 30) & (r > 0.27) & (r < 0.8)
    sign = sd & (r < 1.0)
    alb[sign] = (0.95, 0.78, 0.1)
    alb[sd & (r >= 0.88) & (r < 1.0)] = (0.06, 0.06, 0.07)
    alb[sd & ((r < 0.17) | blade)] = (0.06, 0.06, 0.07)
    # The block's top: white, BOBRIGH along it (read from the +X side).
    tp = (u >= 0.5) & (v >= 0.5) & (v < 0.75)
    alb[tp] = (WHITE * (0.96 + 0.05 * grain[..., None]))[tp]; gl[tp] = 0.45
    cell = 0.013 * K * N
    text = 'BOBRIGH'
    w = (len(text) * 6 - 1) * cell
    mulib.stencil(alb, text, (0.51 + K * 0.3) * N - w / 2, 0.625 * N, cell, cell, (0.3, 0.36, 0.45))
    # Swatches (v 0-0.25).
    sw_w = N // 8
    for nm, c, g in (('white', WHITE, 0.45), ('trim', TRIM, 0.5), ('dark', DARK, 0.3), ('black', (0.02, 0.02, 0.025), 0.1),
                     ('metal', (0.55, 0.57, 0.6), 0.7), ('glow', (0.3, 0.6, 1.0), 0.9), ('base', BASE, 0.4),
                     ('yellow', (0.95, 0.78, 0.1), 0.4)):
        k = SW[nm]
        alb[:N // 4, k * sw_w:(k + 1) * sw_w] = np.array(c) * (0.96 + 0.06 * grain[:N // 4, k * sw_w:(k + 1) * sw_w, None])
        gl[:N // 4, k * sw_w:(k + 1) * sw_w] = g
    g = (v < 0.25) & (u >= SW['glow'] / 8) & (u < (SW['glow'] + 1) / 8)
    em[g] = 1.0
    main = mulib.save_png('NeutronGun', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('NeutronGun_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('NeutronGun_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry helpers

def prism(b, poly, x0, x1, uvf, mat=None):
    """A solid: the convex polygon [(y, z)] extruded along x from x0 to x1; uvf(point, normal) gives each corner's UV
    (in the final frame); mat (a rotation + translation) places it."""
    M = mat or Matrix.Identity(4); R3 = M.to_3x3()
    n = len(poly)
    cy = sum(p[0] for p in poly) / n; cz = sum(p[1] for p in poly) / n
    def put(q, nv):
        q = [M @ p for p in q]; nv = (R3 @ nv).normalized()
        b.face([b.v(p) for p in q], [uvf(p, nv) for p in q], False, nv)
    for x, s in ((x0, -1), (x1, 1)):
        c = Vector((x, cy, cz)); ring = [Vector((x, y, z)) for y, z in poly]
        for j in range(n):
            put([c, ring[j], ring[(j + 1) % n]], Vector((s, 0, 0)))
    for j in range(n):
        (ya, za), (yb, zb) = poly[j], poly[(j + 1) % n]
        put([Vector((x0, ya, za)), Vector((x0, yb, zb)), Vector((x1, yb, zb)), Vector((x1, ya, za))],
            Vector((0, (ya + yb) / 2 - cy, (za + zb) / 2 - cz)))


def chamfered(y0, y1, z0, z1, c):
    return [(y0 + c, z0), (y1 - c, z0), (y1, z0 + c), (y1, z1 - c), (y1 - c, z1), (y0 + c, z1), (y0, z1 - c), (y0, z0 + c)]


ALONG_Y = Matrix.Rotation(-math.pi / 2, 4, 'Z')    # a prism built along x, turned to run along +Y (its y becomes x)

# ---------------------------------------------------------------- the body

def body():
    b = mulib.Builder()
    # The foot plate on the hull, the saddle under the block, the pylon up to the barrel.
    prism(b, chamfered(-FOOT[2], FOOT[2], -0.01, 0.035, 0.015), -FOOT[1], -FOOT[0], flat('base'), ALONG_Y)
    prism(b, [(-SAD[2], 0.03), (SAD[2], 0.03), (SAD[3], AX - BH + 0.01), (-SAD[3], AX - BH + 0.01)], -SAD[1], -SAD[0],
          flat('trim'), ALONG_Y)
    prism(b, [(PYL[0], 0.03), (PYL[1], 0.03), (PYL[1] - 0.08, AX - BAR_R + 0.03), (PYL[0], AX - BAR_R + 0.03)],
          -PYL[2], PYL[2], flat('trim'))
    # The emitter block: white faces, pale blue-grey chamfers, the trefoil sides, the stencilled top.
    def block_uv(p, n):
        if abs(n.x) > 0.9: return side_uv(p.y, p.z)
        if n.z > 0.9: return top_uv(p.x, p.y)
        if n.z < -0.9: return flat('dark')(p, n)
        if abs(n.y) > 0.9: return flat('white')(p, n)
        return flat('trim')(p, n)
    prism(b, chamfered(-BW, BW, AX - BH, AX + BH, BC), -B1, -B0, block_uv, ALONG_Y)
    # A cable box on its back (dark), a trim plate behind it.
    box(b, (0, B0 - 0.03, AX), (0.34, 0.06, 0.28), sw('trim'))
    box(b, (0, B0 - 0.08, AX - 0.02), (0.2, 0.06, 0.16), sw('dark'))
    # The collar where the barrel leaves the block.
    revolve(b, [(B1 - 0.01, 0.19), (B1 + 0.05, 0.19), (B1 + 0.09, 0.15), (B1 + 0.09, BAR_R - 0.005)], sw_any('trim'), False, 0, AX, SEG)
    # The barrel, from the collar to the muzzle.
    revolve(b, [(B1 + 0.05 + (MZ0 - B1 - 0.03) * k / 8, BAR_R) for k in range(9)],
            lambda y, a: sw('white', a / (2 * math.pi), (y - B1) / (MZ0 - B1)), True, 0, AX, 24)
    # The gravity lenses' bodies: hub, recessed faces (the glow rings, built apart), chunky rims, dark inner walls.
    for yc in DISC_Y:
        P = lambda y, r: (yc + y, r)
        revolve(b, [P(-HUB_T, BAR_R - 0.005), P(-HUB_T, HUB_R), P(-GLOW_D, HUB_R)], sw_any('trim'), False, 0, AX, SEG)
        revolve(b, [P(-GLOW_D, RIM_IN), P(-DT, RIM_IN)], sw_any('dark'), False, 0, AX, SEG)
        revolve(b, [P(-DT, RIM_IN), P(-DT, DR - 0.025), P(-DT + 0.025, DR), P(DT - 0.025, DR), P(DT, DR - 0.025), P(DT, RIM_IN)],
                sw_any('trim'), False, 0, AX, SEG)
        revolve(b, [P(DT, RIM_IN), P(GLOW_D, RIM_IN)], sw_any('dark'), False, 0, AX, SEG)
        revolve(b, [P(GLOW_D, HUB_R), P(HUB_T, HUB_R), P(HUB_T, BAR_R - 0.005)], sw_any('trim'), False, 0, AX, SEG)
    # The muzzle tip: a flare, a lip and a dark throat down to the glowing core.
    revolve(b, [(MZ0, BAR_R - 0.005), (MZ0 + 0.05, MZ_R), (MZ1 - 0.04, MZ_R), (MZ1, MZ_R - 0.03), (MZ1, CORE_R + 0.01)],
            sw_any('trim'), False, 0, AX, SEG)
    revolve(b, [(MZ1, CORE_R + 0.01), (MZ1, CORE_R), (MZ1 - 0.05, CORE_R)], sw_any('dark'), False, 0, AX, SEG)
    return b


def glow_parts():
    b = mulib.Builder()
    g = sw_any('glow')
    for yc in DISC_Y:
        revolve(b, [(yc - GLOW_D, HUB_R - 0.005), (yc - GLOW_D, RIM_IN + 0.005)], g, False, 0, AX, SEG)   # (faces back)
        revolve(b, [(yc + GLOW_D, RIM_IN + 0.005), (yc + GLOW_D, HUB_R - 0.005)], g, False, 0, AX, SEG)   # (faces forward)
    rings = revolve(b, [(MZ1 - 0.05, CORE_R + 0.005), (MZ1 - 0.05, 0.03)], g, False, 0, AX, SEG)
    cap(b, rings[-1], (0, MZ1 - 0.05, AX), sw('glow'), Vector((0, 1, 0)))
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('NeutronGun', tex, nrm, glow, spec=0.5, shininess=0.55)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(GLOW * 0.4), 1)
    model = mulib.root('model')
    bd = body(); tris = bd.tris()
    lo = Vector([min(v.co[i] for v in bd.bm.verts) for i in range(3)]); hi = Vector([max(v.co[i] for v in bd.bm.verts) for i in range(3)])
    mulib.mesh_object('gun', bd.bm, mat, model)
    grp = mulib.empty('lenses', model, (0, 0, 0))
    gp = glow_parts(); tris += gp.tris()
    mulib.mesh_object('lensGlow', gp.bm, mat, grp)
    mulib.empty('fireTransform', model, (0, MZ1 + 0.03, AX))
    print(f'Neutron gun: {tris} triangles; x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f}; '
          f'lowest disc edge {AX - DR:.3f} m above the hull.')
    # Colliders: the block and its saddle; the barrel with its lenses.
    mulib.hull_collider(model, [Vector((sx * FOOT[2], y, -0.01)) for sx in (-1, 1) for y in (FOOT[0], FOOT[1])] +
                        [Vector((sx * BW, y, AX + sz * BH)) for sx in (-1, 1) for y in (B0 - 0.1, B1 + 0.09) for sz in (-1, 1)])
    mulib.hull_collider(model, [Vector((DR * math.cos(a), y, AX + DR * math.sin(a))) for a in [2 * math.pi * k / 12 for k in range(12)]
                                for y in (DISC_Y[0] - DT, MZ1)], 'barrelCollider')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*GLOW, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def glow_on(k): return lambda: bsdf.inputs['Emission Strength'].__setattr__('default_value', k)
        aim = (0, 0.4, 0.3)
        mulib.render_previews(o['preview'], [
            ('neutron-side.png', (6.2, 0.4, 0.6), glow_on(2.0), aim),
            ('neutron-three-quarter.png', (3.6, 4.4, 2.2), glow_on(2.0), aim),
            ('neutron-back.png', (-3.4, -3.6, 2.0), glow_on(0), aim),
            ('neutron-muzzle.png', (1.0, 3.4, 0.9), glow_on(2.0), (0, 1.2, AX)),
        ])


main()
