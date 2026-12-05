"""Signal Scrambler, "phased array + antennas": an olive military box (bevelled edges, ribs down its sides), mounted by
its back. Its outward face is a flat phased-array panel: a 5 x 4 grid of square raised tiles ("array", a faint
blue-white glow while jamming) on a dark panel. Along the face's bottom edge, four chunky amber lamps in dark bezels
("statusLights", blinking while it jams) and a stencil. Three stubby antennas stand on its top edge.

Run with tools/model.py SignalScrambler. Writes model.mu, SignalScrambler.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its back, at the origin, and stands out of the hull along +Z; its top is +Y.
"array" and "statusLights" are static meshes with their origins at the part's origin. Texture (1024 x 1024): u 0-0.5,
v 0.5-1 the face (painted: the array's dark panel, the stencil); u 0.5-0.75, v 0.75-1 an array tile (painted, glowing);
u 0.75-1, v 0.75-1 a lamp lens (radial, glowing amber); v 0-0.25 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box

W, H, D = 0.8, 0.7, 0.17             # the box: across (x), tall (y, along the hull), out from the hull (z)
BEV = 0.03                           # its edges' bevel
COLS, ROWS = 5, 4
TILE, PITCH, TILE_H = 0.1, 0.122, 0.014     # array tiles: size, spacing, how far they stand off the face
TILE_CH = 0.008                      # the chamfer round a tile's top
ARRAY_Y = 0.055                      # the array's centre (y) on the face
PANEL_M = 0.022                      # the dark panel's margin round the tiles
LAMPS_Y = -0.265                     # the lamps' row
LAMPS_X = [-0.31, -0.21, -0.11, -0.01]
LAMP_R = 0.03                        # a lamp's lens radius (its bezel is wider)
ANTENNAS = [(-0.27, 0.2), (0.0, 0.27), (0.27, 0.2)]     # (x, height above the top) on the top edge, at z = D / 2
ANT_R = 0.032
SW = {'olive': 0, 'dark': 1, 'rubber': 2, 'metal': 3, 'black': 4, 'panel': 5}
OLIVE = np.array([0.33, 0.35, 0.27]); DARK = np.array([0.14, 0.15, 0.14]); RUBBER = np.array([0.07, 0.07, 0.075])
PANEL = np.array([0.1, 0.11, 0.12])
AMBER = (255 / 255, 170 / 255, 40 / 255); BLUE = (150 / 255, 200 / 255, 255 / 255)


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def face_uv(x, y): return (0.01 + (x + W / 2) / W * 0.48, 0.51 + (y + H / 2) / H * 0.48)
def tile_uv(s, t): return (0.505 + 0.24 * s, 0.755 + 0.24 * t)          # s, t 0-1 across the tile's top
def lamp_uv(dx, dz): return (0.875 + dx * 0.12, 0.875 + dz * 0.12)      # dx, dz -1..1


def tile_centres():
    return [((c - (COLS - 1) / 2) * PITCH, ARRAY_Y + (r - (ROWS - 1) / 2) * PITCH) for r in range(ROWS) for c in range(COLS)]

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.3, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 50, 41)
    # The face, in box coordinates.
    face = (u < 0.5) & (v >= 0.5)
    fx = (u - 0.01) / 0.48 * W - W / 2; fy = (v - 0.51) / 0.48 * H - H / 2
    alb[face] = OLIVE * (0.93 + 0.1 * grain[face, None])
    hx = COLS / 2 * PITCH - (PITCH - TILE) / 2 + PANEL_M; hy = ROWS / 2 * PITCH - (PITCH - TILE) / 2 + PANEL_M
    panel = face & (np.abs(fx) < hx) & (np.abs(fy - ARRAY_Y) < hy)
    alb[panel] = PANEL * (0.95 + 0.08 * grain[panel, None]); gl[panel] = 0.45
    frame = face & ~panel & (np.abs(fx) < hx + 0.012) & (np.abs(fy - ARRAY_Y) < hy + 0.012)
    alb[frame] = OLIVE * 0.55; hg[frame] = -1.5
    # Dark shadow squares where the tiles stand (so the gaps read even under the tiles' edges).
    for cx, cy in tile_centres():
        m = face & (np.abs(fx - cx) < TILE / 2 + 0.004) & (np.abs(fy - cy) < TILE / 2 + 0.004)
        alb[m] = PANEL * 0.6
    # The lamps' strip: darker olive, the stencil to the lamps' right.
    strip = face & (np.abs(fy - LAMPS_Y) < 0.048) & (fx > LAMPS_X[0] - 0.06) & (fx < W / 2 - 0.05)
    alb[strip] = OLIVE * 0.62
    img = alb[512:, :512]
    def col(x): return int(round((0.01 + (x + W / 2) / W * 0.48) * N))
    def row(y): return int(round((0.01 + (y + H / 2) / H * 0.48) * N))
    cell = 0.0065
    mulib.stencil(img, 'ECM-7', col(0.07), row(LAMPS_Y), cell * 0.48 * N / W, cell * 0.48 * N / H, (0.88, 0.86, 0.7))
    # An array tile (u 0.505-0.745, v 0.755-0.995): a dark blue-grey radiator with a square patch element in a ring.
    tl = (u >= 0.5) & (u < 0.75) & (v >= 0.75)
    ts = (u - 0.505) / 0.24 * 2 - 1; tt = (v - 0.755) / 0.24 * 2 - 1           # -1..1
    m = np.maximum(np.abs(ts), np.abs(tt))
    tc = np.zeros((N, N, 3), np.float32); tc[:] = (0.2, 0.22, 0.26)
    tc[m > 0.84] = (0.13, 0.14, 0.16)                                         # (the chamfer)
    patch = m < 0.5
    tc[patch] = (0.45, 0.5, 0.56)
    ring = (m > 0.6) & (m < 0.7)
    tc[ring] = (0.32, 0.36, 0.42)
    alb[tl] = tc[tl]; gl[tl] = 0.65
    hg[tl & patch] = 1.0
    e = np.zeros((N, N, 3), np.float32)
    e[patch] = 0.75; e[ring] = 0.45
    em[tl] = e[tl]
    # A lamp lens (u 0.755-0.995, v 0.755-0.995, radial): amber, brighter in the middle, a ribbed ring.
    lp = (u >= 0.75) & (v >= 0.75)
    lx = (u - 0.875) / 0.12; lz = (v - 0.875) / 0.12
    lr = np.hypot(lx, lz)
    core = np.clip(1 - lr, 0, 1)
    lc = np.stack([0.8 + 0.2 * core, 0.36 + 0.2 * core, 0.03 + 0.05 * core], -1)
    rib = (np.sin(lr * 30) > 0.3) & (lr > 0.45)
    lc[rib] *= 0.8
    alb[lp] = lc[lp]; gl[lp] = 0.9
    le = np.ones((N, N, 3), np.float32) * (0.75 + 0.25 * core)[..., None]
    le[lr > 1.02] = 0
    em[lp] = le[lp]
    # Swatches.
    w = N // 8
    for nm, c, g in (('olive', OLIVE, 0.3), ('dark', DARK, 0.35), ('rubber', RUBBER, 0.2), ('metal', (0.5, 0.5, 0.52), 0.6),
                     ('black', (0.04, 0.04, 0.045), 0.5), ('panel', (0.2, 0.22, 0.26), 0.5)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.93 + 0.1 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    main = mulib.save_png('SignalScrambler', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('SignalScrambler_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('SignalScrambler_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def merge(b, other, mat=None):
    if mat is not None:
        bmesh.ops.transform(other.bm, matrix=mat, verts=list(other.bm.verts))
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def facing_z(x, y, z0):
    """Geometry built along +Y (revolve's) turned to stand out of the face along +Z, moved to (x, y, z0)."""
    return Matrix.Translation((x, y, z0)) @ Matrix.Rotation(math.pi / 2, 4, 'X')


def body(b):
    """The box (bevelled; the face carries the painted panel), ribs down both sides, rubber feet on the back corners."""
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
            l[uv].uv = face_uv(co.x, co.y) if f.normal.z > 0.9 else sw('olive', (co.x + co.y) / 1.4 + 0.5, co.z / D)
    me = bpy.data.meshes.new('tmp'); nb.to_mesh(me); nb.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)
    # Ribs down both sides (chunky).
    for sx in (-1, 1):
        for k in range(4):
            y = -H / 2 + 0.14 + k * 0.125
            box(b, (sx * (W / 2 + 0.008), y, D / 2), (0.022, 0.04, D - 0.06), sw('olive', 0.3))
    # Two carrying handles on the top, between the antennas.
    for x in (-0.135, 0.135):
        box(b, (x - 0.06, H / 2 + 0.025, D / 2), (0.03, 0.05, 0.04), sw('dark'))
        box(b, (x + 0.06, H / 2 + 0.025, D / 2), (0.03, 0.05, 0.04), sw('dark'))
        box(b, (x, H / 2 + 0.055, D / 2), (0.15, 0.03, 0.04), sw('dark'))


def lamp_bezels(b):
    """The lamps' bezels (dark, chunky), standing off the face; the lens sits in each one's mouth."""
    for x in LAMPS_X:
        k = mulib.Builder()
        rb = LAMP_R + 0.012
        prof = [(-0.003, rb), (0.014, rb), (0.02, rb - 0.006), (0.02, LAMP_R), (0.012, LAMP_R)]
        rings = revolve(k, prof, sw_any('dark'), False, seg=16)
        cap(k, rings[-1], (0, 0.012, 0), sw('black'), Vector((0, 1, 0)))
        cap(k, rings[0], (0, -0.003, 0), sw('dark'), Vector((0, -1, 0)))
        merge(b, k, facing_z(x, LAMPS_Y, D))


def antennas(b):
    """Three stubby antennas on the top edge: a base boss, a thick mast, a rounded rubber tip."""
    for x, h in ANTENNAS:
        k = mulib.Builder()
        y0 = H / 2 - 0.004
        def uvf(y, a, h=h): return sw('dark' if y < y0 + 0.04 else ('rubber' if y > y0 + h - 0.05 else 'olive'), a / (2 * math.pi), 0.5)
        prof = [(y0, 0.05), (y0 + 0.03, 0.05), (y0 + 0.04, ANT_R + 0.004), (y0 + 0.045, ANT_R), (y0 + h - 0.05, ANT_R),
                (y0 + h - 0.05, ANT_R + 0.006), (y0 + h - 0.015, ANT_R + 0.006), (y0 + h, ANT_R * 0.55)]
        rings = revolve(k, prof, uvf, False, 0, 0, 14)
        cap(k, rings[0], (0, y0, 0), sw('dark'), Vector((0, -1, 0)))
        cap(k, rings[-1], (0, y0 + h + 0.004, 0), sw('rubber'), Vector((0, 1, 0)))
        merge(b, k, Matrix.Translation((x, 0, D / 2)))


def array():
    """The tiles: chamfered square blocks standing TILE_H off the face, their tops mapped onto the tile texture."""
    b = mulib.Builder()
    z0, z1 = D - 0.002, D + TILE_H
    hs, ht = TILE / 2, TILE / 2 - TILE_CH
    for cx, cy in tile_centres():
        top = [(-ht, -ht), (ht, -ht), (ht, ht), (-ht, ht)]
        bot = [(-hs, -hs), (hs, -hs), (hs, hs), (-hs, hs)]
        vt = [b.v((cx + x, cy + y, z1)) for x, y in top]
        vm = [b.v((cx + x, cy + y, z1 - TILE_CH * 0.7)) for x, y in bot]
        vb = [b.v((cx + x, cy + y, z0)) for x, y in bot]
        def tuv(x, y): return tile_uv(0.5 + x / TILE, 0.5 + y / TILE)
        b.face(vt, [tuv(x, y) for x, y in top], False, Vector((0, 0, 1)))
        for i in range(4):
            i2 = (i + 1) % 4
            mid = Vector((cx + (bot[i][0] + bot[i2][0]) / 2, cy + (bot[i][1] + bot[i2][1]) / 2, 0)) - Vector((cx, cy, 0))
            out = (mid + Vector((0, 0, 0.5 * mid.length))).normalized()
            b.face([vt[i], vt[i2], vm[i2], vm[i]], [tuv(*top[i]), tuv(*top[i2]), tuv(*bot[i2]), tuv(*bot[i])], False, out)
            b.face([vm[i], vm[i2], vb[i2], vb[i]], [sw('panel')] * 4, False, mid)
    return b


def lamps():
    """The lamp lenses: low domes in the bezels' mouths, mapped radially onto the lamp texture."""
    b = mulib.Builder()
    for x in LAMPS_X:
        k = mulib.Builder()
        seg, n = 16, 3
        y = 0.012
        rings = []
        for i in range(n):
            s = i / n
            rings.append([k.v(Vector((LAMP_R * math.cos(s * math.pi / 2) * math.cos(t), y + 0.022 * math.sin(s * math.pi / 2),
                                      LAMP_R * math.cos(s * math.pi / 2) * math.sin(t)))) for t in [2 * math.pi * j / seg for j in range(seg)]])
        tip = k.v(Vector((0, y + 0.022, 0)))
        def luv(vv): return lamp_uv(vv.co.x / LAMP_R, vv.co.z / LAMP_R)
        for i in range(n):
            for j in range(seg):
                j2 = (j + 1) % seg
                if i + 1 < n:
                    q = [rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]]
                else:
                    q = [rings[i][j], tip, rings[i][j2]]
                c = sum((vv.co for vv in q), Vector()) / len(q) - Vector((0, y, 0))
                k.face(q, [luv(vv) for vv in q], True, c)
        merge(b, k, facing_z(x, LAMPS_Y, D))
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
    mat = mulib.ksp_material('SignalScrambler', tex, nrm, glow, spec=0.3, shininess=0.3)
    m_array = mulib.ksp_material('ScramblerArray', tex, nrm, glow, spec=0.45, shininess=0.45)
    m_lamps = mulib.ksp_material('ScramblerLamps', tex, nrm, glow, spec=0.6, shininess=0.7)
    model = mulib.root('model')
    b = mulib.Builder(); body(b); lamp_bezels(b); antennas(b)
    tris = b.tris()
    mulib.mesh_object('ScramblerBody', b.bm, mat, model)
    a = array(); tris += a.tris()
    mulib.mesh_object('array', a.bm, m_array, model)
    l = lamps(); tris += l.tris()
    mulib.mesh_object('statusLights', l.bm, m_lamps, model)
    print(f'Signal scrambler: {tris} triangles.')
    mulib.box_collider(model, (-W / 2, -H / 2, 0), (W / 2, H / 2, D + TILE_H))
    mulib.box_collider(model, (-0.32, H / 2, D / 2 - 0.05), (0.32, H / 2 + max(h for _, h in ANTENNAS), D / 2 + 0.05), 'collider_ant')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        preview_glow(m_array, glow, BLUE, 1.2)
        preview_glow(m_lamps, glow, AMBER, 2.0)
        # (preview: stood upright, its face towards the light from -Y)
        model.rotation_euler = (math.radians(90), 0, 0)
        mulib.render_previews(o['preview'], [
            ('scrambler-front.png', (1.0, -3.0, 1.0), None, (0, -0.1, 0.05)),
            ('scrambler-side.png', (2.8, -1.2, 0.6), None, (0, -0.1, 0.05)),
            ('scrambler-lamps.png', (0.1, -1.1, 0.0), None, (-0.15, -0.17, -0.2)),
        ])


main()
