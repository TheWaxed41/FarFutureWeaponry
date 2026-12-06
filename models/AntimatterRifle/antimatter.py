"""The antimatter weapon parts (shared by models/AntimatterRifle and models/AntimatterTrap).

Both are built round the same "magnetic bottle": a drum (axis along +Y) with a window band round its middle. The band
has three windows (60 deg each, 120 deg apart: one on top, two low on the sides, so no window looks straight out of
the opposite one), each with a recessed magenta glass pane (KSP/Alpha/Translucent Specular, both sides) and deep
reveals. Behind them a short cavity: a liner on the solid parts of the band and two end walls, faintly glowing
magenta, and in its centre the antimatter "speck", a small glowing sphere (its own object, centred on its origin).
Field coils are chunky rings with dark lips and a recessed glowing magenta band.

- Antimatter-ial Rifle ("Penning-trap cannon"): the bottle as a squat chamber at the back (with rims and hazard
  bands), a short thick barrel with three field coils, a hazard band and an octagonal flared muzzle, on a saddle mount
  (base plate, a cradle under the chamber with the BOBRIGH stencil on its sides, two posts under the barrel).
- Antimatter Containment Trap: the bottle as a capsule lying along the hull (domed ends), two field coils near its
  ends and the windowed collar between them (a third ring of the same size), hazard bands between, on a base plate
  with two saddle blocks.

Axes (Blender): +Y forward, +Z out of the hull; the parts attach by the plate's bottom at the origin.
Transforms: "chamberGlow" (empty at the origin: "chamberLiner", the cavity liner, and "speck", the speck, origin at
the bottle's centre) and "coils" (empty at the origin: "coilGlow", the coils' glowing bands); the rifle also has
"fireTransform" (identity, a few cm in front of the muzzle on the barrel's axis). ModuleFFWStateGlow can drive
"chamberGlow" and "coils" (_EmissiveColor; suggested colour magenta (1.0, 0.27, 0.78)).

Texture (1024 x 1024): v 0-0.25 swatches in eight columns (see SW); v 0.25-0.5 yellow-and-black hazard stripes
(16 diagonal stripes across u: a full turn maps u 0-1 on big drums, 0-0.5 on small ones); v 0.5-0.75 the label panel
(dark grey, BOBRIGH in yellow); v 0.75-1 unused. Emissive: the liner, speck and coil-glow swatches only.
A small separate texture (<Part>_Glass.png) for the glass.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import P, revolve, cap

SW = {'black': 0, 'dark': 1, 'grey': 2, 'liner': 3, 'speck': 4, 'glow': 5, 'yellow': 6, 'bore': 7}
BLACK = np.array([0.045, 0.045, 0.05]); DARK = np.array([0.13, 0.135, 0.145]); GREY = np.array([0.27, 0.28, 0.3])
YELLOW = np.array([0.95, 0.72, 0.08])
GLOW = (1.0, 70 / 255, 200 / 255)                   # the suggested glow colour (255, 70, 200)
GLASS_TINT, GLASS_ALPHA = (0.85, 0.3, 0.72), 0.32
WINDOWS = ((60, 120), (180, 240), (300, 360))      # window arcs (deg, from +X towards +Z: 90 = top)
SEG = 48


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def hazard(y0, y1, turn=1.0):
    """uvf for a hazard band from y0 to y1; turn: how much of u a full turn covers."""
    return lambda y, a: (a / (2 * math.pi) * turn, 0.27 + 0.21 * (y - y0) / (y1 - y0))

# ---------------------------------------------------------------- texture

def texture(part, out, label_m=None):
    """label_m: (length, height) in m of the panel the label maps onto (u 0.02-0.98, v 0.52-0.73), or None."""
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.3, np.float32); em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 48, 23)
    tone = (0.93 + 0.1 * grain)[..., None]
    q = N // 4; w = N // 8
    swatches = (('black', BLACK, 0.3, 0), ('dark', DARK, 0.35, 0), ('grey', GREY, 0.45, 0),
                ('liner', (0.22, 0.03, 0.17), 0.5, 0.4), ('speck', (1.0, 0.55, 0.88), 0.9, 1.0),
                ('glow', (0.9, 0.25, 0.7), 0.7, 1.0), ('yellow', YELLOW, 0.4, 0), ('bore', (0.02, 0.02, 0.025), 0.2, 0))
    for nm, c, g, e in swatches:
        k = SW[nm]
        alb[:q, k * w:(k + 1) * w] = (np.array(c) * tone[:q, k * w:(k + 1) * w])
        gl[:q, k * w:(k + 1) * w] = g
        if e: em[:q, k * w:(k + 1) * w] = np.array((1.0, 0.8, 0.95)) * e
    # Hazard stripes (v 0.25-0.5): 16 diagonal stripes across u, slanting by 0.8 of a period across the band.
    hz = (v >= 0.25) & (v < 0.5)
    t = (v - 0.25) / 0.25
    stripe = ((u * 16 + t * 0.8) % 1) < 0.5
    col = np.where(stripe[..., None], YELLOW, BLACK * 1.2) * tone
    alb[hz] = col[hz]; gl[hz] = np.where(stripe, 0.4, 0.3)[hz]
    # Label panel (v 0.5-0.75): dark grey, BOBRIGH in yellow, letters ~6.5 cm tall.
    lb = (v >= 0.5) & (v < 0.75)
    alb[lb] = (DARK * tone)[lb]; gl[lb] = 0.35
    if label_m:
        L, H = label_m
        pu = 0.96 * N / L; pv = 0.21 * N / H                # pixels per metre
        h = 0.065
        cy = h / 7 * pv; cx = h / 7 * pu
        text = 'BOBRIGH'
        x0 = N / 2 - (len(text) * 6 - 1) * cx / 2
        mulib.stencil(alb, text, x0, int(0.625 * N), cx, cy, YELLOW * 0.95)
    hg = grain * 0.6
    main = mulib.save_png(part, np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png(part + '_NRM', mulib.normal_map(hg, 0.3), out, data=True, shrink_by=2)
    glow = mulib.save_png(part + '_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    gt = mulib.save_png(part + '_Glass', np.full((32, 32, 3), 1.0, np.float32), out)
    return main, nrm, glow, gt


def materials(part, out, label_m=None):
    tex, nrm, glow, gt = texture(part, out, label_m)
    mat = mulib.ksp_material(part, tex, nrm, glow, spec=0.35, shininess=0.35)
    for it in mat.mumatprop.color.properties:          # a moderate glow by default, so it reads in the editor
        if it.name == '_EmissiveColor': it.value = (GLOW[0] * 0.4, GLOW[1] * 0.4, GLOW[2] * 0.4, 1)
    glass = mulib.glass_material(part + 'Glass', gt, GLASS_TINT, GLASS_ALPHA)
    return mat, glass, glow

# ---------------------------------------------------------------- geometry

def merge(b, other):
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def hard(b, prof, uvf, cz, seg=SEG):
    """A profile [(y, r)] revolved round the axis (0, *, cz), each step its own band (hard edges between them)."""
    rings = []
    for i in range(len(prof) - 1):
        rings += revolve(b, prof[i:i + 2], uvf, True, 0, cz, seg)
    return rings


def in_window(j, seg=SEG):
    a = 360 * (j + 0.5) / seg
    return any(a0 < a < a1 for a0, a1 in WINDOWS)


def bottle_band(b, liner, glass, C, cz, half, r_o, r_l, uv_band):
    """The window band from y = C-half to C+half at radius r_o: solid segments (uv_band), the windows' reveals down
    to the liner radius r_l (black), glass panes (both sides, in `glass`), and the cavity liner (in `liner`: the
    inside of the solid segments and the two end walls)."""
    y0, y1 = C - half, C + half
    th = [2 * math.pi * j / SEG for j in range(SEG + 1)]
    r_g = r_o - 0.015
    for j in range(SEG):
        t0, t1 = th[j], th[j + 1]
        radial = Vector((math.cos((t0 + t1) / 2), 0, math.sin((t0 + t1) / 2)))
        a0 = (t0 - math.pi / 2) % (2 * math.pi); a1 = a0 + 2 * math.pi / SEG
        if not in_window(j):
            q = [P(y0, r_o, t0, 0, cz), P(y1, r_o, t0, 0, cz), P(y1, r_o, t1, 0, cz), P(y0, r_o, t1, 0, cz)]
            b.face([b.v(p) for p in q], [uv_band(y0, a0), uv_band(y1, a0), uv_band(y1, a1), uv_band(y0, a1)], True, radial)
            q = [P(y0, r_l, t0, 0, cz), P(y1, r_l, t0, 0, cz), P(y1, r_l, t1, 0, cz), P(y0, r_l, t1, 0, cz)]
            liner.face([liner.v(p) for p in q], [sw('liner', j / SEG, 0.2), sw('liner', j / SEG, 0.8)] * 2, True, -radial)
        else:
            for y, d in ((y0, 1), (y1, -1)):                 # the reveals' end walls, facing into the opening
                q = [P(y, r_l, t0, 0, cz), P(y, r_o, t0, 0, cz), P(y, r_o, t1, 0, cz), P(y, r_l, t1, 0, cz)]
                b.face([b.v(p) for p in q], [sw('black')] * 4, False, Vector((0, d, 0)))
            for r, d in ((r_g, 1), (r_g - 0.004, -1)):     # the pane, outside and inside
                q = [P(y0, r, t0, 0, cz), P(y1, r, t0, 0, cz), P(y1, r, t1, 0, cz), P(y0, r, t1, 0, cz)]
                glass.face([glass.v(p) for p in q], [(0.25, 0.25), (0.25, 0.75), (0.75, 0.75), (0.75, 0.25)], True, radial * d)
    for a0, a1 in WINDOWS:                                    # the reveals' side walls
        for a, d in ((a0, 1), (a1, -1)):
            t = math.radians(a)
            tang = Vector((-math.sin(t), 0, math.cos(t))) * d
            q = [P(y0, r_l, t, 0, cz), P(y0, r_o, t, 0, cz), P(y1, r_o, t, 0, cz), P(y1, r_l, t, 0, cz)]
            b.face([b.v(p) for p in q], [sw('black')] * 4, False, tang)
    # The cavity's end walls (facing in).
    for y, d in ((y0, 1), (y1, -1)):
        ring = [liner.v(P(y, r_l, t, 0, cz)) for t in th[:-1]]
        cap(liner, ring, Vector((0, y, cz)), sw('liner', 0.5, 0.5), Vector((0, d, 0)))


def speck(radius):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=radius)
    uv = bm.loops.layers.uv.new('UV')
    for f in bm.faces:
        f.smooth = True
        for l in f.loops: l[uv].uv = sw('speck', 0.5, 0.5)
    b = mulib.Builder(); b.bm.free(); b.bm = bm; b.uv = uv
    return b


def coil(b, glow, y, cz, r_in, r_out, length, lip, depth, seg=40):
    """A field coil round the axis: dark lips with chamfered outer edges, and a recessed glowing band between."""
    y0, y1 = y - length / 2, y + length / 2
    c = min(0.02, lip / 2)
    hard(b, [(y0, r_in), (y0, r_out - c), (y0 + c, r_out), (y0 + lip, r_out), (y0 + lip, r_out - depth)], sw_any('black'), cz, seg)
    hard(b, [(y1 - lip, r_out - depth), (y1 - lip, r_out), (y1 - c, r_out), (y1, r_out - c), (y1, r_in)], sw_any('black'), cz, seg)
    revolve(glow, [(y0 + lip, r_out - depth), (y1 - lip, r_out - depth)], lambda yy, a: sw('glow', a / (2 * math.pi), 0.5), True, 0, cz, seg)


def pbox(b, lo, hi, uvf):
    """An axis-aligned box from lo to hi; uvf(normal, point) gives each corner's uv."""
    lo, hi = Vector(lo), Vector(hi); c = (lo + hi) / 2
    for ax in range(3):
        for s in (-1, 1):
            n = Vector((0, 0, 0)); n[ax] = s
            o1, o2 = [k for k in range(3) if k != ax]
            pts = []
            for a, bb in ((0, 0), (1, 0), (1, 1), (0, 1)):
                p = Vector(c); p[ax] = hi[ax] if s > 0 else lo[ax]
                p[o1] = hi[o1] if a else lo[o1]; p[o2] = hi[o2] if bb else lo[o2]
                pts.append(p)
            b.face([b.v(p) for p in pts], [uvf(n, p) for p in pts], False, n)


def flat(name):
    return lambda n, p: sw(name, 0.5, 0.5)

# ---------------------------------------------------------------- the rifle

R_Z = 0.45                                  # the barrel's axis height
R_C, R_O, R_RIM, R_L, R_HALF = -0.62, 0.33, 0.35, 0.27, 0.10   # chamber centre, band radius, rims, liner, band half-width
R_BARREL = 0.15
R_COILS, R_COIL_OUT, R_COIL_L = (0.02, 0.42, 0.82), 0.26, 0.14
R_HAZ = (1.04, 1.28)                        # the hazard band behind the muzzle
R_MZ0, R_MZ1, R_BORE = 1.30, 1.58, 0.10     # the muzzle (octagonal: apothems 0.19 -> 0.235) and its bore
R_FIRE = R_MZ1 + 0.04
R_SPECK = 0.05
CRADLE = ((-0.15, R_C - 0.30, 0.05), (0.15, R_C + 0.30, 0.17))
PLATE = ((-0.24, -0.95, -0.01), (0.24, 0.40, 0.06))
POSTS = (((-0.10, -0.26, 0.05), (0.10, -0.10, 0.33)), ((-0.08, 0.16, 0.05), (0.08, 0.28, 0.33)))


def rifle_body(liner, glass, glow):
    b = mulib.Builder()
    C, Z = R_C, R_Z
    y0, y1 = C - R_HALF, C + R_HALF
    rear = hard(b, [(C - 0.34, 0.24), (C - 0.31, R_RIM), (C - 0.22, R_RIM), (C - 0.22, R_O)], sw_any('black'), Z)
    cap(b, rear[0], Vector((0, C - 0.37, Z)), sw('dark'), Vector((0, -1, 0)))
    revolve(b, [(C - 0.22, R_O), (y0, R_O)], hazard(C - 0.22, y0), True, 0, Z, SEG)
    bottle_band(b, liner, glass, C, Z, R_HALF, R_O, R_L, sw_any('dark'))
    revolve(b, [(y1, R_O), (C + 0.22, R_O)], hazard(y1, C + 0.22), True, 0, Z, SEG)
    hard(b, [(C + 0.22, R_O), (C + 0.22, R_RIM), (C + 0.31, R_RIM), (C + 0.34, 0.24), (C + 0.34, R_BARREL)], sw_any('black'), Z)
    # The barrel, its hazard band and the muzzle.
    hard(b, [(C + 0.34, R_BARREL), (R_HAZ[0], R_BARREL)], sw_any('dark'), Z, 40)
    revolve(b, [(R_HAZ[0], R_BARREL), (R_HAZ[1], R_BARREL)], hazard(*R_HAZ, 0.5), True, 0, Z, 40)
    hard(b, [(R_HAZ[1], R_BARREL), (R_MZ0 + 0.01, R_BARREL)], sw_any('dark'), Z, 40)
    for y in R_COILS:
        coil(b, glow, y, Z, R_BARREL, R_COIL_OUT, R_COIL_L, 0.03, 0.015)
    m = mulib.Builder()
    k = 1 / math.cos(math.pi / 8)
    prof = [(R_MZ0, 0.19 * k), (R_MZ0 + 0.1, 0.19 * k), (R_MZ1, 0.235 * k), (R_MZ1, R_BORE * k), (R_MZ1 - 0.16, R_BORE * k)]
    rings = revolve(m, prof, lambda y, a: sw('black'), False, 0, Z, 8)
    cap(m, rings[0], Vector((0, R_MZ0, Z)), sw('black'), Vector((0, -1, 0)))
    cap(m, rings[-1], Vector((0, R_MZ1 - 0.16, Z)), sw('bore'), Vector((0, 1, 0)))
    for f in m.bm.faces:                                    # the bore's wall: dark too
        if f.calc_center_median().y < R_MZ1 - 0.001 and (f.calc_center_median() - Vector((0, f.calc_center_median().y, Z))).length < R_BORE * k:
            for l in f.loops: l[m.uv].uv = sw('bore')
    bmesh.ops.rotate(m.bm, verts=list(m.bm.verts), cent=(0, 0, Z), matrix=Matrix.Rotation(math.pi / 8, 3, 'Y'))
    merge(b, m)
    # The mount: base plate, the cradle under the chamber (the label on its sides), two posts under the barrel.
    pbox(b, *PLATE, flat('black'))
    (x0, cy0, z0), (x1, cy1, z1) = CRADLE
    def cradle_uv(n, p):
        if abs(n.x) < 0.5: return sw('dark')
        s = (p.y - cy0) / (cy1 - cy0)
        if n.x < 0: s = 1 - s
        return (0.02 + 0.96 * s, 0.52 + 0.21 * (p.z - z0) / (z1 - z0))
    pbox(b, *CRADLE, cradle_uv)
    for lo, hi in POSTS: pbox(b, lo, hi, flat('dark'))
    return b


def build_rifle(part='AntimatterRifle'):
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    mat, glass_mat, glow_img = materials(part, out, label_m=(CRADLE[1][1] - CRADLE[0][1], CRADLE[1][2] - CRADLE[0][2]))
    model = mulib.root('model')
    liner = mulib.Builder(); glass = mulib.Builder(); glow = mulib.Builder()
    b = rifle_body(liner, glass, glow)
    s = speck(R_SPECK)
    tris = b.tris() + liner.tris() + glass.tris() + glow.tris() + s.tris()
    mulib.mesh_object('body', b.bm, mat, model)
    gob = mulib.mesh_object('chamberGlass', glass.bm, glass_mat, model)
    cg = mulib.empty('chamberGlow', model, (0, 0, 0))
    mulib.mesh_object('chamberLiner', liner.bm, mat, cg)
    sob = mulib.mesh_object('speck', s.bm, mat, cg); sob.location = (0, R_C, R_Z)
    cl = mulib.empty('coils', model, (0, 0, 0))
    mulib.mesh_object('coilGlow', glow.bm, mat, cl)
    mulib.empty('fireTransform', model, (0, R_FIRE, R_Z))
    print(f'{part}: {tris} triangles; y {R_C - 0.37:.2f} to {R_MZ1:.2f} ({R_MZ1 - R_C + 0.37:.2f} m), '
          f'x +-{R_RIM:.2f}, z 0 to {R_Z + R_RIM:.2f}; fireTransform at y {R_FIRE:.2f}, z {R_Z:.2f}.')
    # Colliders: the mount (a box) and the gun (a hull round the chamber, coils and muzzle).
    mulib.box_collider(model, (PLATE[0][0], PLATE[0][1], 0), (PLATE[1][0], PLATE[1][1], R_Z - 0.2), 'collider')
    pts = []
    for y, r in ((R_C - 0.37, 0.24), (R_C - 0.31, R_RIM), (R_C + 0.31, R_RIM), (R_COILS[0], R_COIL_OUT), (R_COILS[-1], R_COIL_OUT),
                 (R_MZ1, 0.25)):
        pts += [P(y, r, 2 * math.pi * k / 16, 0, R_Z) for k in range(16)]
    mulib.hull_collider(model, pts, 'colliderGun')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        tint(mat, glow_img)
        target = (0, 0.25, 0.4)
        mulib.render_previews(o['preview'], [
            ('rifle-side.png', (6.0, 0.25, 0.7), glow_on(mat, 1.5, gob), target),
            ('rifle-three-quarter-front.png', (3.6, 4.6, 2.2), glow_on(mat, 1.5, gob), target),
            ('rifle-three-quarter-rear.png', (3.0, -4.2, 1.9), glow_on(mat, 1.5, gob), (0, -0.3, 0.4)),
            ('rifle-chamber.png', (1.3, -1.9, 1.3), glow_on(mat, 1.5, gob), (0, R_C, R_Z)),
            ('rifle-chamber-noglass.png', (1.3, -1.9, 1.3), glow_on(mat, 1.5, gob, False), (0, R_C, R_Z)),
            ('rifle-off.png', (3.6, 4.6, 2.2), glow_on(mat, 0.0, gob), target),
        ])

# ---------------------------------------------------------------- the trap

T_Z, T_R = 0.24, 0.18                       # the capsule's axis height and radius
T_CYL = 0.28                                # the cylinder's half-length (domes beyond)
T_COILS, T_COIL_OUT, T_COIL_L = (-0.21, 0.21), 0.215, 0.09
T_HALF, T_O, T_L, T_RIM = 0.065, 0.205, 0.14, 0.215   # the windowed collar: band half-width, radius, liner, rims
T_RIM_W = 0.02
T_SPECK = 0.03
T_PLATE = ((-0.15, -0.30, 0.0), (0.15, 0.30, 0.04))
T_SADDLES = tuple(((-0.12, y - 0.03, 0.03), (0.12, y + 0.03, 0.12)) for y in (-0.125, 0.125))


def trap_body(liner, glass, glow):
    b = mulib.Builder()
    Z = T_Z
    dome = [(T_CYL, T_R), (T_CYL + 0.03, T_R - 0.015), (T_CYL + 0.055, T_R - 0.05), (T_CYL + 0.07, T_R - 0.1), (T_CYL + 0.077, 0.06)]
    c0, c1 = T_COILS[1] - T_COIL_L / 2, T_COILS[1] + T_COIL_L / 2
    r0 = T_HALF + T_RIM_W
    for s in (1, -1):
        rings = revolve(b, [(s * y, r) for y, r in dome][::s], sw_any('black'), True, 0, Z, SEG)
        cap(b, rings[-1] if s > 0 else rings[0], Vector((0, s * (T_CYL + 0.08), Z)), sw('dark'), Vector((0, s, 0)))
        revolve(b, [(s * c1, T_R), (s * T_CYL, T_R)][::s], sw_any('black'), True, 0, Z, SEG)
        lo, hi = sorted((s * r0, s * c0))
        revolve(b, [(lo, T_R), (hi, T_R)], hazard(lo, hi, 0.5), True, 0, Z, SEG)
        coil(b, glow, s * T_COILS[1], Z, T_R, T_COIL_OUT, T_COIL_L, 0.02, 0.01)
    # The windowed collar: rims and the band.
    c = 0.012
    hard(b, [(-r0, T_R), (-r0, T_RIM - c), (-r0 + c, T_RIM), (-T_HALF, T_RIM), (-T_HALF, T_O)], sw_any('black'), Z)
    bottle_band(b, liner, glass, 0.0, Z, T_HALF, T_O, T_L, sw_any('dark'))
    hard(b, [(T_HALF, T_O), (T_HALF, T_RIM), (r0 - c, T_RIM), (r0, T_RIM - c), (r0, T_R)], sw_any('black'), Z)
    # The mount: plate and two saddles (the label on the plate is skipped: too small).
    pbox(b, *T_PLATE, flat('black'))
    for lo, hi in T_SADDLES: pbox(b, lo, hi, flat('dark'))
    return b


def build_trap(part='AntimatterTrap'):
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    mat, glass_mat, glow_img = materials(part, out)
    model = mulib.root('model')
    liner = mulib.Builder(); glass = mulib.Builder(); glow = mulib.Builder()
    b = trap_body(liner, glass, glow)
    s = speck(T_SPECK)
    tris = b.tris() + liner.tris() + glass.tris() + glow.tris() + s.tris()
    mulib.mesh_object('body', b.bm, mat, model)
    gob = mulib.mesh_object('chamberGlass', glass.bm, glass_mat, model)
    cg = mulib.empty('chamberGlow', model, (0, 0, 0))
    mulib.mesh_object('chamberLiner', liner.bm, mat, cg)
    sob = mulib.mesh_object('speck', s.bm, mat, cg); sob.location = (0, 0, T_Z)
    cl = mulib.empty('coils', model, (0, 0, 0))
    mulib.mesh_object('coilGlow', glow.bm, mat, cl)
    L = T_CYL + 0.08
    print(f'{part}: {tris} triangles; y +-{L:.2f}, x +-{T_COIL_OUT:.3f}, z 0 to {T_Z + T_COIL_OUT:.3f}.')
    pts = [Vector((x, y, z)) for x in (T_PLATE[0][0], T_PLATE[1][0]) for y in (T_PLATE[0][1], T_PLATE[1][1]) for z in (0, 0.04)]
    for y, r in ((-L, 0.06), (-T_CYL, T_R), (-T_COILS[1] - T_COIL_L / 2, T_COIL_OUT), (T_COILS[1] + T_COIL_L / 2, T_COIL_OUT), (T_CYL, T_R), (L, 0.06)):
        pts += [P(y, r, 2 * math.pi * k / 16, 0, T_Z) for k in range(16)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        tint(mat, glow_img)
        target = (0, 0, 0.2)
        mulib.render_previews(o['preview'], [
            ('trap-three-quarter.png', (1.5, -1.7, 1.2), glow_on(mat, 1.5, gob), target),
            ('trap-side.png', (2.2, 0.0, 0.35), glow_on(mat, 1.5, gob), target),
            ('trap-top.png', (0.4, -0.5, 2.0), glow_on(mat, 1.5, gob), target),
            ('trap-noglass.png', (1.5, -1.7, 1.2), glow_on(mat, 1.5, gob, False), target),
            ('trap-off.png', (1.5, -1.7, 1.2), glow_on(mat, 0.0, gob), target),
        ])

# ---------------------------------------------------------------- previews

def tint(mat, glow_img):
    """The previews' emission: the emissive texture times the glow colour (as the plugin's _EmissiveColor does)."""
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow_img
    mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
    mix.inputs[2].default_value = (*GLOW, 1)
    nt.links.new(te.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])


def glow_on(mat, strength, glass, show_glass=True):
    def f():
        mat.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value = strength
        glass.hide_render = not show_glass
    return f
