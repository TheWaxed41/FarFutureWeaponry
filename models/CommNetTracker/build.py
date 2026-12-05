"""CommNet Signal Tracker, after an AN/PRC-style military field radio: an olive-grey ruggedised box (bevelled edges,
black rubber corner guards, side ribs), mounted by its back. A small front panel near the top carries two knobs and a
green screen; the rest of the front is a ribbed battery cover with a latch. On top, a folding whip antenna on a
hinge (leaning back) and a small Yagi on a short mast that turns to point at the target ("yagiPivot":
ModuleFFWSensor, round the mast).

Run with tools/model.py CommNetTracker. Writes model.mu, CommNetTracker.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its back, at the origin, and stands out of the hull along +Z; its top is +Y. Texture
(1024 x 1024): u 0-0.5, v 0.5-1 the front (painted: the panel, screen, battery cover), v 0-0.25 swatches in eight
columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box, bar

W, H, D = 0.26, 0.36, 0.13           # the box: across (x), tall (y), out from the hull (z)
BEV = 0.012                          # its edges' bevel
PANEL_Y0 = 0.04                      # the panel (painted) covers the front's top part, from this y up
KNOBS = [(-0.07, 0.115), (-0.02, 0.115)]   # (x, y) on the front: the two dials
SCREEN = (0.03, 0.095, 0.1, 0.06)          # (x0, y0, width, height): painted, glowing
MAST = (0.07, -0.02)                       # the Yagi mast's (x, z) on top
WHIP = (-0.08, 0.0)
SW = {'olive': 0, 'rubber': 1, 'dark': 2, 'metal': 3, 'knob': 4, 'antenna': 5}
OLIVE = np.array([0.33, 0.35, 0.27]); RUBBER = np.array([0.07, 0.07, 0.075])


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def front_uv(x, y): return (0.01 + (x + W / 2) / W * 0.48, 0.51 + (y + H / 2) / H * 0.48)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.3, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    # The front (u 0.01-0.49, v 0.51-0.99) in box coordinates.
    fx = (u - 0.01) / 0.48 * W - W / 2; fy = (v - 0.51) / 0.48 * H - H / 2
    front = (u < 0.5) & (v >= 0.5)
    grain = mulib.value_noise(N, N, 50, 21)
    alb[front] = OLIVE * (0.93 + 0.1 * grain[front, None])
    # The panel: darker, with a raised frame.
    panel = front & (fy > PANEL_Y0) & (np.abs(fx) < W / 2 - 0.02) & (fy < H / 2 - 0.02)
    alb[panel] = OLIVE * 0.55
    edge = panel & ~((np.abs(fx) < W / 2 - 0.028) & (fy > PANEL_Y0 + 0.008) & (fy < H / 2 - 0.028))
    hg[edge] = 1.5; alb[edge] = OLIVE * 0.8
    # The screen: dark green glass with glowing green lines of text and a little bar graph.
    x0, y0, sw_, sh = SCREEN
    scr = front & (fx > x0) & (fx < x0 + sw_) & (fy > y0) & (fy < y0 + sh)
    alb[scr] = (0.03, 0.08, 0.04); gl[scr] = 0.9
    rows = np.floor((fy - y0) / sh * 5)
    char = (np.floor((fx - x0) / sw_ * 14) + rows * 3) % 5
    lit = scr & ((fy - y0) / sh * 5 % 1 > 0.3) & ((fy - y0) / sh * 5 % 1 < 0.75) & ((fx - x0) / sw_ * 14 % 1 < 0.7) & (char != 0) & (rows > 1)
    bars = scr & (rows <= 1) & ((fx - x0) / sw_ < 0.15 + 0.6 * np.abs(np.sin((fx - x0) * 90))) & ((fy - y0) / sh * 5 % 1 > 0.2)
    green = np.array([0.35, 1.0, 0.35])
    em[lit | bars] = green; alb[lit | bars] = green * 0.6
    em[scr & ~(lit | bars)] = green * 0.06
    rim = front & ~scr & (fx > x0 - 0.005) & (fx < x0 + sw_ + 0.005) & (fy > y0 - 0.005) & (fy < y0 + sh + 0.005)
    alb[rim] = (0.05, 0.05, 0.05)
    # Labels (white stencil) and the knobs' scales (ticks round them).
    for kx, ky in KNOBS:
        r = np.hypot(fx - kx, fy - ky); a = np.arctan2(fy - ky, fx - kx)
        ticks = front & (r > 0.021) & (r < 0.027) & (np.abs(((a + np.pi) / (2 * np.pi) * 10) % 1 - 0.5) < 0.12) & (np.sin(a) > -0.5)
        alb[ticks] = (0.85, 0.85, 0.8)
    px = 0.48 * N / W
    img = alb[512:, :512]
    def col(x): return int(round((0.01 + (x + W / 2) / W * 0.48) * N))
    def row(y): return int(round((0.01 + (y + H / 2) / H * 0.48) * N))        # (in the front's own rows, from v 0.5)
    mulib.stencil(img, 'BOBRIGH', col(-0.095), row(0.066), 0.0032 * px, 0.0032 * px, (0.85, 0.85, 0.8))
    # The battery cover below: horizontal ribs, and a latch.
    cover = front & (fy < PANEL_Y0 - 0.015) & (np.abs(fx) < W / 2 - 0.025) & (fy > -H / 2 + 0.025)
    rib = np.sin((fy - PANEL_Y0) * 2 * np.pi / 0.022)
    hg[cover] += rib[cover] * 1.2; alb[cover] *= (0.9 + 0.1 * rib[cover])[:, None]
    seam = front & ~cover & (np.abs(fx) < W / 2 - 0.02) & (fy < PANEL_Y0 - 0.01) & (fy > -H / 2 + 0.02)
    alb[seam] *= 0.5; hg[seam] -= 1
    latch = front & (np.abs(fx) < 0.03) & (np.abs(fy - (-H / 2 + 0.04)) < 0.012)
    alb[latch] = (0.5, 0.5, 0.52); gl[latch] = 0.6
    # Swatches.
    w = N // 8
    for nm, c, g in (('olive', OLIVE, 0.3), ('rubber', RUBBER, 0.2), ('dark', (0.12, 0.12, 0.12), 0.35),
                     ('metal', (0.5, 0.5, 0.52), 0.6), ('knob', (0.09, 0.09, 0.1), 0.45), ('antenna', (0.16, 0.17, 0.15), 0.4)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.93 + 0.1 * grain[:N // 4, k * w:(k + 1) * w, None]); gl[:N // 4, k * w:(k + 1) * w] = g
    main = mulib.save_png('CommNetTracker', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('CommNetTracker_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('CommNetTracker_Emissive', np.clip(em, 0, 1), out)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def body(b):
    """The box: bevelled edges; the front face carries the painted panel; side ribs; rubber guards on its eight corners."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=(W, H, D), verts=list(bm.verts))
    bmesh.ops.translate(bm, vec=(0, 0, D / 2), verts=list(bm.verts))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=BEV, segments=1, affect='EDGES')
    me = bpy.data.meshes.new('tmp'); bm.to_mesh(me); bm.free()
    nb = bmesh.new(); nb.from_mesh(me); bpy.data.meshes.remove(me)
    uv = nb.loops.layers.uv.new('UV')
    for f in nb.faces:
        f.normal_update()
        for l in f.loops:
            co = l.vert.co
            l[uv].uv = front_uv(co.x, co.y) if f.normal.z > 0.9 else sw('olive', (co.x + co.y) / 0.6 + 0.5, co.z / D)
    me = bpy.data.meshes.new('tmp'); nb.to_mesh(me); nb.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)
    # Rubber corner guards: an L-shaped block over each of the eight corners.
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z in (0.022, D - 0.022):
                c = Vector((sx * (W / 2 - 0.012), sy * (H / 2 - 0.012), z))
                box(b, c, (0.05, 0.05, 0.05), sw('rubber'))
    # Ribs down both sides.
    for sx in (-1, 1):
        for k in range(4):
            y = -H / 2 + 0.07 + k * 0.06
            box(b, (sx * (W / 2 + 0.004), y, D / 2), (0.012, 0.02, D - 0.06), sw('olive'))


def knobs(b):
    for x, y in KNOBS:
        k = mulib.Builder()
        prof = [(D, 0.02), (D + 0.012, 0.02), (D + 0.012, 0.016), (D + 0.024, 0.016)]
        rings = revolve(k, prof, sw_any('knob'), False, 0, 0, 12)
        cap(k, rings[-1], (0, D + 0.024, 0), sw('knob'), Vector((0, 1, 0)))
        # (built along y: turn so it stands out of the front, along +z, at (x, y))
        bmesh.ops.rotate(k.bm, verts=list(k.bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
        bmesh.ops.translate(k.bm, vec=(x, y, 0), verts=list(k.bm.verts))
        # A pointer on the knob.
        box(k, (x, y + 0.008, D + 0.026), (0.006, 0.016, 0.006), sw('metal'))
        merge(b, k)


def merge(b, other):
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def tube_y(b, x, z, y0, y1, r, name, seg=12, caps=True):
    """A round post along +Y at (x, z)."""
    rings = revolve(b, [(y0, r), (y1, r)], sw_any(name), True, x, z, seg)
    if caps:
        cap(b, rings[0], (x, y0, z), sw(name), Vector((0, -1, 0)))
        cap(b, rings[-1], (x, y1, z), sw(name), Vector((0, 1, 0)))


def whip(b):
    """The folding whip: a base on the top, a hinge, then the whip leaning back (towards the hull) and to the side."""
    x, z = WHIP
    top = H / 2
    tube_y(b, x, z, top - 0.005, top + 0.04, 0.02, 'dark', 14)
    box(b, (x, top + 0.05, z), (0.03, 0.025, 0.03), sw('metal'))           # the hinge
    a = Vector((x, top + 0.055, z)); d = Vector((-0.25, 1, -0.3)).normalized()
    pts = [a + d * (0.42 * k / 6) for k in range(7)]
    mulib.tube(b, pts, 0.012, sw('antenna'), sides=8)
    mulib.tube(b, [pts[-1], pts[-1] + d * 0.02], 0.016, sw('rubber'), sides=8)   # a tip cap


def yagi():
    """The Yagi on its mast (pivot frame: origin on the box's top at the mast; the beam looks along +Y = the pivot's
    forward)... built with Z as the mast, and turned below so its frame matches the pivot's."""
    b = mulib.Builder()
    # Mast: along Z here.
    rings = revolve(b, [(0, 0.014), (0.13, 0.014)], sw_any('metal'), True, 0, 0, 10)
    cap(b, rings[-1], (0, 0.13, 0), sw('metal'), Vector((0, 1, 0)))
    bmesh.ops.rotate(b.bm, verts=list(b.bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
    zt = 0.13
    # The boom (along +Y) and four elements across it (along X), longest at the back.
    bar(b, (0, -0.07, zt), (0, 0.2, zt), 0.016, 0.016, sw('antenna'))
    for y, half in ((-0.06, 0.1), (0.0, 0.09), (0.08, 0.08), (0.16, 0.07)):
        bar(b, (-half, y, zt + 0.012), (half, y, zt + 0.012), 0.012, 0.012, sw('metal'))
    box(b, (0, 0.0, zt - 0.005), (0.035, 0.04, 0.03), sw('dark'))           # the feed box on the boom
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('CommNetTracker', tex, nrm, glow, spec=0.3, shininess=0.3)
    model = mulib.root('model')
    b = mulib.Builder(); body(b); knobs(b); whip(b)
    tris = b.tris()
    mulib.mesh_object('radio', b.bm, mat, model)
    # The Yagi turns round its mast. The pivot's frame (Unity): up along the mast (Blender +Y, the box's top), forward
    # (Blender +Z) out of the hull. A Blender empty with that frame: its Z along +Y, its Y along +Z, its X along -X.
    mount = mulib.empty('yagiMount', model, (MAST[0], H / 2, MAST[1]))
    mount.rotation_euler = Matrix(((-1, 0, 0), (0, 0, 1), (0, 1, 0))).to_euler()
    pivot = mulib.empty('yagiPivot', mount, (0, 0, 0))
    y = yagi(); tris += y.tris()
    mulib.mesh_object('yagi', y.bm, mat, pivot)
    print(f'CommNet tracker: {tris} triangles.')
    pts = [Vector((sx * W / 2, sy * H / 2, z)) for sx in (-1, 1) for sy in (-1, 1) for z in (0, D)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 3.0
        # (preview: stood upright, its front towards the light, which comes from -Y; the Yagi turned a little)
        model.rotation_euler = (math.radians(90), 0, 0)
        pivot.rotation_euler = (0, 0, math.radians(35))
        mulib.render_previews(o['preview'], [
            ('radio-front.png', (0.7, -2.2, 0.8), None, (0, -0.06, 0.12)),
            ('radio-side.png', (1.9, -0.9, 0.5), None, (0, -0.06, 0.12)),
            ('radio-panel.png', (0.25, -0.9, 0.45), None, (0, -0.1, 0.13)),
        ])


main()
