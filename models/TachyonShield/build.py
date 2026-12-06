"""Tachyon Shield, the "Tachyon-B-Gone": a cheap and slightly tacky consumer canister lying along the hull on a low
grey saddle. All in greys: a mid-grey body, two darker grey end caps with knobs, and a sunken window band round its
middle where a glowing green coil ("coil", lit by ModuleFFWStateGlow) is wound on a dark grey core, packed between two
dark flanges (the coil sits on the core; its ends run smoothly into the flanges: nothing floats, no cut ends). A light grey sticker wrapped
round one side (+X), across the window band, reads TACHYON / B-GONE in big dark letters.

Run with tools/model.py TachyonShield. Writes model.mu, TachyonShield.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its saddle, at the origin, and stands out of the hull along +Z; the canister's axis
runs along +Y (along the hull, the part's top) at height AXIS_Z. Transforms: "coil" (the coil only, origin on
the canister's axis at its middle; it could spin about its local +Y). Texture (1024 x 1024): u 0-1, v 0.5-1 the
sticker (painted: u along the canister, v round it); v 0-0.25 swatches in eight columns (see SW).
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
AXIS_Z = 0.145                          # the canister's axis above the hull
BODY_R, CAP_R = 0.105, 0.112            # the cream body, the lime caps
WIN_Y, WIN_R = 0.045, 0.07              # the window band: half its length, the sunk floor's radius
CREAM_Y = 0.15                          # the body runs to +-CREAM_Y, then the caps
DOME_Y, KNOB_Y = 0.192, 0.205           # the caps' domed ends, the knobs on them
CORE_R = 0.0765                         # the core the coil is wound on (static, dark grey)
FLANGE_Y0, FLANGE_R = 0.036, 0.1        # the flanges at each end of the coil pack: |y| from FLANGE_Y0 to WIN_Y, radius
COIL_R, COIL_T, COIL_TURNS = 0.086, 0.011, 2.5   # the coil: radius round the axis, wire radius, turns
STK_Y, STK_A = 0.12, 0.46               # the sticker: half its length, half its angle round (rad, about +X)
STK_R0, STK_R1 = 0.103, 0.109           # its inner and outer radius
PLATE = (0.16, 0.3, 0.02)               # the saddle plate (x, y, z)
CRADLE_Y = 0.1                          # the cradle blocks' y (either side)
SEG = 40
SW = {'cream': 0, 'lime': 1, 'dark': 2, 'grey': 3, 'coil': 4, 'core': 5, 'sticker': 6, 'bolt': 7}
CREAM = np.array([0.52, 0.53, 0.54]); LIME = np.array([0.31, 0.32, 0.33]); ORANGE = np.array([0.78, 0.78, 0.77])
# (greys now: CREAM = the body, LIME = the end caps, ORANGE = the sticker; the names are historical)
LABEL_INK = np.array([0.13, 0.13, 0.14])
GLOW = np.array([90, 255, 120]) / 255


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def sticker_uv(y, th): return (0.5 + y / STK_Y * 0.49, 0.75 + th / STK_A * 0.245)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 40, 91)
    # The sticker (v 0.5-1): orange, a darker orange margin, the name in two cream lines, a dark drop shadow.
    st = alb[N // 2:, :]
    st[:] = ORANGE
    H, W = st.shape[:2]
    m = 0.012                                                   # (the margin, m)
    px_u = W * 0.98 / (2 * STK_Y)                               # pixels per metre along
    px_v = H * 0.98 / (2 * STK_A * STK_R1)                      # ...and round
    mu_, mv_ = int(m * px_u), int(m * px_v)
    edge = np.ones((H, W), bool); edge[mv_ + 6:H - mv_ - 6, mu_ + 6:W - mu_ - 6] = False
    st[edge] = ORANGE * 0.72
    cap_h = 0.03                                                # (the letters' cap height, m)
    cv = cap_h / 7 * px_v; cu = cap_h / 7 * px_u
    for text, vmid in (('TACHYON', 0.5 + 0.63 * cap_h * px_v / H), ('B-GONE', 0.5 - 0.63 * cap_h * px_v / H)):
        width = (len(text) * 6 - 1) * cu
        x0 = (W - width) / 2
        mulib.stencil(st, text, x0, vmid * H, cu, cv, LABEL_INK)
    gl[N // 2:, :] = 0.55
    # Swatches.
    w = N // 8
    for nm, c, g in (('cream', CREAM, 0.6), ('lime', LIME, 0.7), ('dark', (0.12, 0.12, 0.13), 0.4), ('grey', (0.4, 0.41, 0.43), 0.45),
                     ('coil', (0.3, 0.9, 0.4), 0.8), ('core', (0.17, 0.17, 0.18), 0.5), ('sticker', ORANGE * 0.72, 0.5),
                     ('bolt', (0.62, 0.62, 0.64), 0.6)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.94 + 0.08 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    em[:N // 4, SW['coil'] * w:(SW['coil'] + 1) * w] = (0.85, 1.0, 0.88)
    hg += grain * 0.4
    main = mulib.save_png('TachyonShield', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('TachyonShield_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('TachyonShield_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def bands(b, groups, cz):
    """Revolve a profile in groups round the axis along Y at height cz: [(points [(y, r)], smooth, swatch)], each
    group starting where the last ended (hard edges between groups)."""
    out = []
    for pts, smooth, name in groups:
        out.append(revolve(b, pts, sw_any(name), smooth, 0, cz, SEG))
    return out


def canister(b):
    """The body, caps and the window band's sunk floor and walls."""
    def end(s):
        """A lime cap at the +Y (s = 1) or -Y (s = -1) end, listed from the body outwards."""
        return [([(s * CREAM_Y, BODY_R), (s * CREAM_Y, CAP_R)], False, 'lime'),
                ([(s * CREAM_Y, CAP_R), (s * 0.175, CAP_R), (s * 0.186, 0.103), (s * DOME_Y, 0.08)], True, 'lime'),
                ([(s * DOME_Y, 0.08), (s * DOME_Y, 0.045)], False, 'lime'),
                ([(s * DOME_Y, 0.045), (s * KNOB_Y, 0.04)], True, 'lime')]
    def rev(groups):
        """(the -Y end's groups, reversed so y increases along each)"""
        return [([p for p in reversed(pts)], sm, nm) for pts, sm, nm in reversed(groups)]
    groups = rev(end(-1)) + [
        ([(-CREAM_Y, BODY_R), (-WIN_Y, BODY_R)], True, 'cream'),
        ([(-WIN_Y, BODY_R), (-WIN_Y, WIN_R)], False, 'dark'),
        ([(-WIN_Y, WIN_R), (WIN_Y, WIN_R)], True, 'dark'),
        ([(WIN_Y, WIN_R), (WIN_Y, BODY_R)], False, 'dark'),
        ([(WIN_Y, BODY_R), (CREAM_Y, BODY_R)], True, 'cream')] + end(1)
    rings = bands(b, groups, AXIS_Z)
    cap(b, rings[0][0], (0, -KNOB_Y, AXIS_Z), sw('lime'), Vector((0, -1, 0)))
    cap(b, rings[-1][-1], (0, KNOB_Y, AXIS_Z), sw('lime'), Vector((0, 1, 0)))
    # The core the coil sits on (its ends inside the flanges), and a flange at each end of the coil pack (closed
    # sections standing on the window floor, against the band's walls).
    revolve(b, [(-WIN_Y + 0.002, CORE_R), (WIN_Y - 0.002, CORE_R)], sw_any('core'), True, 0, AXIS_Z, SEG)
    for s in (-1, 1):
        y0, y1 = s * FLANGE_Y0, s * (WIN_Y + 0.001)
        prof = [(y0, WIN_R - 0.002), (y0, FLANGE_R - 0.004), (y0 + s * 0.004, FLANGE_R), (y1, FLANGE_R), (y1, WIN_R - 0.002), (y0, WIN_R - 0.002)]
        if s < 0: prof = [(y, r) for y, r in reversed(prof)]
        revolve(b, prof, sw_any('dark'), False, 0, AXIS_Z, SEG)


def sticker(b):
    """The sticker: a curved slab round the +X side, across the window band (closed: inner face and edges too)."""
    nu, nt = 12, 8
    ys = [-STK_Y + 2 * STK_Y * i / nu for i in range(nu + 1)]
    ts = [-STK_A + 2 * STK_A * j / nt for j in range(nt + 1)]
    def P(y, t, r): return Vector((r * math.cos(t), y, AXIS_Z + r * math.sin(t)))
    o = [[b.v(P(y, t, STK_R1)) for t in ts] for y in ys]
    n = [[b.v(P(y, t, STK_R0)) for t in ts] for y in ys]
    for i in range(nu):
        for j in range(nt):
            mid = P((ys[i] + ys[i + 1]) / 2, (ts[j] + ts[j + 1]) / 2, 1) - Vector((0, (ys[i] + ys[i + 1]) / 2, AXIS_Z))
            q = [o[i][j], o[i + 1][j], o[i + 1][j + 1], o[i][j + 1]]
            b.face(q, [sticker_uv(ys[i], ts[j]), sticker_uv(ys[i + 1], ts[j]), sticker_uv(ys[i + 1], ts[j + 1]), sticker_uv(ys[i], ts[j + 1])],
                   True, mid)
            q = [n[i][j], n[i + 1][j], n[i + 1][j + 1], n[i][j + 1]]
            b.face(q, [sw('sticker')] * 4, True, -mid)
    for i in range(nu):         # (the long edges)
        for j, s in ((0, -1), (nt, 1)):
            q = [o[i][j], o[i + 1][j], n[i + 1][j], n[i][j]]
            b.face(q, [sw('sticker')] * 4, False, Vector((-math.sin(ts[j]), 0, math.cos(ts[j]))) * s)
    for j in range(nt):         # (the ends)
        for i, s in ((0, -1), (nu, 1)):
            q = [o[i][j], o[i][j + 1], n[i][j + 1], n[i][j]]
            b.face(q, [sw('sticker')] * 4, False, Vector((0, s, 0)))


def saddle(b):
    """The saddle: a plate on the hull, two cradle blocks up into the canister's underside."""
    box(b, (0, 0, PLATE[2] / 2), PLATE, sw('grey'))
    zt = AXIS_Z - 0.06
    for s in (-1, 1):
        box(b, (0, s * CRADLE_Y, (PLATE[2] + zt) / 2), (0.14, 0.045, zt - PLATE[2]), sw('grey'))


def coil():
    """The coil (frame: origin on the axis at the canister's middle; the axis along +Y): a helix whose wire sits on the
    core (inner radius COIL_R - COIL_T just inside CORE_R). At each end the last part of the helix steepens and runs
    smoothly into the flange's face and on through it, so its capped end lies hidden inside the canister's body (past
    the flange and the band's wall, under the body's shell): no cut end shows anywhere."""
    b = mulib.Builder()
    half = FLANGE_Y0 - COIL_T + 0.002          # the helix proper: y from -half to +half
    turn = 2 * math.pi * COIL_TURNS
    dy = 2 * half / turn                       # (y per radian along the helix)
    da, y_end = 0.45 * math.pi, WIN_Y + 0.017   # the run-in at each end: angle swept, end's |y| (inside the body)
    m = 9
    def run(u):
        """(angle past the helix's end, y past it) at u in 0-1: the helix's slope at u = 0, steepening to the end."""
        return da * u, dy * da * u + (y_end - half - dy * da) * u * u
    n = int(COIL_TURNS * 20)
    pts = []
    for i in range(m, 0, -1):                  # (the -Y run-in, from its buried end)
        a, y = run(i / m)
        pts.append(Vector((COIL_R * math.cos(-a), -half - y, COIL_R * math.sin(-a))))
    for k in range(n + 1):
        a = turn * k / n
        pts.append(Vector((COIL_R * math.cos(a), -half + 2 * half * k / n, COIL_R * math.sin(a))))
    for i in range(1, m + 1):                  # (the +Y run-in)
        a, y = run(i / m)
        pts.append(Vector((COIL_R * math.cos(turn + a), half + y, COIL_R * math.sin(turn + a))))
    mulib.tube(b, pts, COIL_T, sw('coil'), sides=8)
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('TachyonShield', tex, nrm, glow, spec=0.4, shininess=0.55)
    model = mulib.root('model')
    b = mulib.Builder(); canister(b); sticker(b); saddle(b); tris = b.tris()
    mulib.mesh_object('canister', b.bm, mat, model)
    c = coil(); tris += c.tris()
    mulib.mesh_object('coil', c.bm, mat, model).location = (0, 0, AXIS_Z)
    print(f'Tachyon shield: {tris} triangles; {2 * KNOB_Y:.3f} m long, {2 * CAP_R:.3f} m across, {AXIS_Z + CAP_R:.3f} m tall.')
    pts = [Vector((CAP_R * math.cos(a), y, AXIS_Z + CAP_R * math.sin(a))) for a in [2 * math.pi * k / 12 for k in range(12)]
           for y in (-DOME_Y, DOME_Y)]
    pts += [Vector((sx * PLATE[0] / 2, sy * PLATE[1] / 2, 0)) for sx in (-1, 1) for sy in (-1, 1)]
    pts += [Vector((0, s * KNOB_Y, AXIS_Z)) for s in (-1, 1)]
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
            ('shield-on.png', (1.4, -1.0, 0.9), glow_on, (0, 0, 0.12)),
            ('shield-off.png', (1.4, -1.0, 0.9), glow_off, (0, 0, 0.12)),
            ('shield-sticker.png', (1.3, -0.15, 0.35), glow_on, (0, 0, 0.13)),
            ('shield-top.png', (-0.5, -0.6, 1.3), glow_on, (0, 0, 0.12)),
        ])


main()
