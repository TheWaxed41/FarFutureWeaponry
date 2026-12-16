"""PT-5 Photon Torpedo (Bobleft Weaponry Co.): a sleek dark gunmetal torpedo, 0.625 m across and 3.0 m long, made to
fit a 0.35 m bore launch tube (nothing stands more than 0.33 m off its axis). A tangent-ogive nose with a blunted tip,
a smooth cylindrical body with subtle panel lines, a short tapered tail ending in a bell nozzle. Round the mid-body a
band of twelve open slots (two rows of six, 30 degrees wide) shows the antimatter core inside: a stack of glowing
violet-white rings held by a dark collar, in a chamber closed by bulkheads. No fins: two rings of four small RCS
thruster pods (on the ogive and on the tail taper, at 45/135/225/315 degrees round the axis, clear of the top rail
line), each with a tiny nozzle pointing radially out. Stencils "BOBLEFT" (aft) and "PT-5" (fore) in light grey on
both sides, and yellow/black hazard rings either side of the core band.

Run with tools/model.py PhotonTorpedo. Writes model.mu, PhotonTorpedo.png (+_NRM, _Emissive).

Axes (Blender; io_object_mu writes Blender (x, y, z) as Unity (x, z, y)): the centre of the body is the origin, the
nose at y = +1.5 (Unity +Z), the tail nozzle exit at y = -1.5, the top (the rail side) +Z (Unity +Y).
Hierarchy (children of the model root):
- "body": casing, slot walls, core chamber, collar, RCS pods, tail nozzle. Material "PhotonTorpedo".
- "core": the glowing ring stack (origin at the centre, identity rotation). Material "PhotonTorpedoCore"
  (KSP/Emissive/Bumped Specular, _EmissiveColor black until the plugin lights it).
- "thruster00".."thruster07": empties at the RCS nozzle mouths (00-03 the nose ring, 04-07 the tail ring, each ring at
  45, 135, 225, 315 degrees from +X towards +Z): local Blender +Y radially out, +Z forward, so in Unity local +Z points
  out of the nozzle (radially out) and local +Y towards the nose.
- "boostTransform", "exhaustTransform": at the main nozzle exit, turned as on the PhaseMissile (90 deg about X).
- "collider": one convex hull round the body.
Texture (2048 x 2048): v 0-0.5 the casing (u along it, v round it from the top), v 0.75-1 swatches in eight columns.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import P, cap

# ---------------------------------------------------------------- sizes (m)

R = 0.3125                      # casing radius
Y_TIP, Y_NOSE = 1.5, 0.75       # nose tip / the ogive starts
RN = 0.05                       # the tip's spherical blunting radius (tangent to the ogive)
Y_TAPER, Y_AFT = -0.95, -1.33   # the tail taper starts / the aft face
R_AFT = 0.19                    # casing radius at the aft face
Y_EXIT = -1.5                   # main nozzle exit
BAND = 0.345                    # core chamber: |y| < BAND
ROWS = [(-0.32, -0.03), (0.03, 0.32)]     # the slot rows
RI = 0.29                       # casing inner radius in the band
HAZ = (0.36, 0.40)              # hazard rings: |y| range
SEG = 48                        # segments round the casing; slots: segments j % 8 in SLOT_J (centres 0, 60 .. 300 deg)
SLOT_J = (6, 7, 0, 1)
CORE_Y, CORE_PITCH, CORE_N = -0.36, 0.09, 8
CORE_R0, CORE_R1 = 0.19, 0.215  # ring grooves / crowns
POD_Y = (1.05, -1.15)           # RCS rings
POD_TH = [math.radians(45 + 90 * k) for k in range(4)]
POD = (0.07, 0.11, 0.20, 0.305) # pod: tangential width, length, radial bottom, top
NOZ = 0.023                     # pod nozzle height above the pod top (mouth at r = 0.328)
Y_TEX0, L_TEX = -1.55, 3.1
TEX = 2048
VIOLET = np.array([190, 120, 255]) / 255
SW = {'pod': 0, 'dark': 1, 'inside': 2, 'metal': 3, 'nozzle': 4, 'core': 5, 'throat': 6, 'casing': 7}
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def blunt_ogive(L):
    """A tangent ogive of length L (to its virtual point) from Y_NOSE, blunted by a sphere of radius RN tangent to it:
    (ogive radius rho, sphere centre y, tangent point y)."""
    rho = (R * R + L * L) / (2 * R)
    yc = Y_NOSE + math.sqrt((rho - RN) ** 2 - (rho - R) ** 2)
    return rho, yc, yc + RN * (yc - Y_NOSE) / (rho - RN)


def _fit_ogive():
    lo, hi = Y_TIP - Y_NOSE, 2 * (Y_TIP - Y_NOSE)     # (the blunted tip lands at Y_TIP)
    for _ in range(60):
        mid = (lo + hi) / 2
        lo, hi = (mid, hi) if blunt_ogive(mid)[1] + RN < Y_TIP else (lo, mid)
    return blunt_ogive(lo)

OG_RHO, CAP_YC, Y_BLUNT = _fit_ogive()


def ogive(y):
    if y >= CAP_YC + RN: return 0.0
    if y >= Y_BLUNT: return math.sqrt(max(0.0, RN * RN - (y - CAP_YC) ** 2))
    return math.sqrt(OG_RHO ** 2 - (y - Y_NOSE) ** 2) + R - OG_RHO


def r_at(y):
    if y >= Y_NOSE: return ogive(y)
    if y >= Y_TAPER: return R
    return R + (y - Y_TAPER) / (Y_AFT - Y_TAPER) * (R_AFT - R)


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda h, r, a: sw(name, a / (2 * math.pi), 0.5)


def is_slot(ym, j):
    return any(a < ym < b for a, b in ROWS) and j % 8 in SLOT_J

# ---------------------------------------------------------------- geometry

def lathe(b, c, ax, ref, prof, uvf, seg, smooth=True, skip=None):
    """
    Bands through a profile [(h, r)] round the axis through c along ax (th = 0 along ref, growing towards ref x ax).
    Faces point away from the axis while h grows along the profile (towards it while h falls); at a constant h they
    face back (-ax) when r grows. uvf(h, r, a): a = angle from th = pi/2, continuous within each face.
    skip(hmid, j): leave that face out.
    """
    c = Vector(c); w = ref.cross(ax)
    th = [2 * math.pi * j / seg for j in range(seg)]
    rad = [ref * math.cos(t) + w * math.sin(t) for t in th]
    rings = [[b.v(c + ax * h + rad[j] * r) for j in range(seg)] for h, r in prof]
    for i in range(len(prof) - 1):
        (h0, r0), (h1, r1) = prof[i], prof[i + 1]
        for j in range(seg):
            if skip and skip((h0 + h1) / 2, j): continue
            j2 = (j + 1) % seg
            tm = th[j] + math.pi / seg
            hint = ax * (r0 - r1) + (ref * math.cos(tm) + w * math.sin(tm)) * (h1 - h0)
            a0 = (th[j] - math.pi / 2) % (2 * math.pi); a1 = a0 + 2 * math.pi / seg
            b.face([rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]],
                   [uvf(h0, r0, a0), uvf(h1, r1, a0), uvf(h1, r1, a1), uvf(h0, r0, a1)], smooth, hint)
    return rings


def casing(b):
    buv = lambda h, r, a: body_uv(h, a)
    # the tail taper and the aft face
    lathe(b, (0, 0, 0), Y, X, [(Y_AFT, 0.13), (Y_AFT, R_AFT)], sw_any('metal'), SEG, False)
    lathe(b, (0, 0, 0), Y, X, [(Y_AFT, R_AFT), (-1.14, r_at(-1.14)), (Y_TAPER, R)], buv, SEG)
    # body and ogive, with the slots left open
    ys = [Y_TAPER, -0.68, -HAZ[1], -HAZ[0], -BAND, ROWS[0][0], ROWS[0][1], ROWS[1][0], ROWS[1][1], BAND, HAZ[0], HAZ[1], 0.58, Y_NOSE]
    ys += [Y_NOSE + (Y_BLUNT - Y_NOSE) * (1 - (1 - k / 14) ** 1.3) for k in range(1, 15)]
    prof = [(y, r_at(y)) for y in ys]
    # the blunted tip: a spherical cap from the ogive's end to the tip
    f0 = math.acos((Y_BLUNT - CAP_YC) / RN)
    prof += [(CAP_YC + RN * math.cos(f0 * (1 - k / 5)), RN * math.sin(f0 * (1 - k / 5))) for k in range(1, 5)]
    rings = lathe(b, (0, 0, 0), Y, X, prof, buv, SEG, True, lambda ym, j: is_slot(ym, j))
    cap(b, rings[-1], (0, Y_TIP, 0), body_uv(Y_TIP - 0.005, 0.2), Y)
    # inside the band: the inner skin (facing in), slot walls, bulkheads
    iys = [BAND, ROWS[1][1], ROWS[1][0], ROWS[0][1], ROWS[0][0], -BAND]
    lathe(b, (0, 0, 0), Y, X, [(y, RI) for y in iys], sw_any('inside'), SEG, True, lambda ym, j: is_slot(ym, j))
    lathe(b, (0, 0, 0), Y, X, [(-BAND, RI), (-BAND, 0.12)], sw_any('inside'), SEG, False)
    lathe(b, (0, 0, 0), Y, X, [(BAND, 0.12), (BAND, RI)], sw_any('inside'), SEG, False)
    step = 2 * math.pi / SEG
    for y0, y1 in ROWS:
        for k in range(6):
            ja = 8 * k - 2; tha, thb = ja * step, (ja + 4) * step
            for t, s in ((tha, 1), (thb, -1)):
                tang = Vector((-math.sin(t), 0, math.cos(t))) * s
                q = [P(y0, R, t), P(y1, R, t), P(y1, RI, t), P(y0, RI, t)]
                b.face([b.v(p) for p in q], [sw('dark', 0, 0), sw('dark', 1, 0), sw('dark', 1, 1), sw('dark', 0, 1)], False, tang)
            for jj in range(4):
                t0, t1 = (ja + jj) * step, (ja + jj + 1) * step
                for y, n in ((y0, Y), (y1, -Y)):
                    q = [P(y, R, t0), P(y, R, t1), P(y, RI, t1), P(y, RI, t0)]
                    b.face([b.v(p) for p in q], [sw('dark', jj / 4, 0), sw('dark', (jj + 1) / 4, 0), sw('dark', (jj + 1) / 4, 1), sw('dark', jj / 4, 1)], False, n)
    # the collar behind the middle rib, holding the core
    lathe(b, (0, 0, 0), Y, X, [(-0.03, 0.205), (-0.03, 0.27), (0.03, 0.27), (0.03, 0.205), (-0.03, 0.205)], sw_any('metal'), SEG, False)


def main_nozzle(b):
    lathe(b, (0, 0, 0), Y, X, [(Y_EXIT, 0.175), (-1.44, 0.152), (-1.38, 0.133), (Y_AFT, 0.13)], sw_any('metal'), SEG)
    lathe(b, (0, 0, 0), Y, X, [(Y_EXIT, 0.158), (Y_EXIT, 0.175)], sw_any('metal'), SEG, False)
    rings = lathe(b, (0, 0, 0), Y, X, [(-1.39, 0.075), (-1.45, 0.112), (Y_EXIT, 0.158)], sw_any('nozzle'), SEG)
    cap(b, rings[0], (0, -1.39, 0), sw('throat'), -Y)


def pods(b):
    """Returns [(mouth point, outward unit vector)] for the eight thrusters."""
    mouths = []
    w, l, r0, r1 = POD
    for y in POD_Y:
        for th in POD_TH:
            u = Vector((math.cos(th), 0, math.sin(th))); t = Vector((-math.sin(th), 0, math.cos(th)))
            mulib.box(b, u * ((r0 + r1) / 2) + Y * y, (w, l, r1 - r0), sw('pod'), (t, Y, u))
            c = u * r1 + Y * y
            lathe(b, c, u, Y, [(-0.003, 0.011), (0.006, 0.011), (NOZ, 0.020)], sw_any('metal'), 12)
            lathe(b, c, u, Y, [(NOZ, 0.020), (NOZ, 0.0165)], sw_any('metal'), 12, False)
            rings = lathe(b, c, u, Y, [(NOZ, 0.0165), (0.007, 0.007)], sw_any('nozzle'), 12)
            cap(b, rings[-1], c + u * 0.007, sw('nozzle'), u)
            mouths.append((c + u * NOZ, u))
    return mouths


def core():
    b = mulib.Builder()
    prof = []
    for k in range(CORE_N):
        y = CORE_Y + CORE_PITCH * k
        prof += [(y, CORE_R0), (y + 0.015, CORE_R1), (y + CORE_PITCH - 0.015, CORE_R1)]
    prof.append((CORE_Y + CORE_PITCH * CORE_N, CORE_R0))
    uvf = lambda h, r, a: sw('core', a / (2 * math.pi), (r - CORE_R0) / (CORE_R1 - CORE_R0))
    rings = lathe(b, (0, 0, 0), Y, X, prof, uvf, 32, True)
    cap(b, rings[0], (0, prof[0][0], 0), sw('core', 0.5, 0.3), -Y)
    cap(b, rings[-1], (0, prof[-1][0], 0), sw('core', 0.5, 0.3), Y)
    return b

# ---------------------------------------------------------------- texture

def texture(out):
    N = TEX
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.45, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    px_u, px_v = N / L_TEX, 0.47 * N / (2 * math.pi * R)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    def row(a): return int(round((0.01 + a / (2 * math.pi) * 0.47) * N))
    H = N // 2
    body = alb[:H]
    casing_c = np.array([0.29, 0.30, 0.335])
    body[:] = casing_c
    body[:, :col(Y_TAPER)] = (0.24, 0.25, 0.28)                       # tail taper
    body[:, col(Y_NOSE):] = (0.20, 0.21, 0.24)                        # ogive
    body[:, col(Y_BLUNT):] = (0.15, 0.15, 0.17)                       # tip
    body[:, col(-BAND):col(BAND)] = (0.22, 0.225, 0.25)               # core band
    gl[:H, col(Y_NOSE):] = 0.6
    # hazard rings: yellow/black diagonal stripes
    yy, xx = np.mgrid[0:H, 0:N]
    stripe = (np.floor((xx / px_u + yy / px_v) / 0.035) % 2).astype(bool)
    for a, b_ in ((-HAZ[1], -HAZ[0]), (HAZ[0], HAZ[1])):
        c0, c1 = col(a), col(b_)
        s = stripe[:, c0:c1]
        body[:, c0:c1] = np.where(s[..., None], np.array([0.85, 0.66, 0.10]), np.array([0.07, 0.07, 0.075]))
        gl[:H, c0:c1] = 0.5
    # slot frames: a dark recessed rim round each opening
    fr_u, fr_v = int(0.014 * px_u), int(0.014 * px_v)
    for y0, y1 in ROWS:
        for k in range(6):
            a0 = ((8 * k - 2) * 2 * math.pi / SEG - math.pi / 2) % (2 * math.pi); a1 = a0 + math.pi / 6
            r0, r1, c0, c1 = row(a0), row(a1), col(y0), col(y1)
            body[r0 - fr_v:r1 + fr_v, c0 - fr_u:c1 + fr_u] = (0.12, 0.12, 0.135)
            hg[r0 - fr_v:r1 + fr_v, c0 - fr_u:c1 + fr_u] = -1.5
            body[r0:r1, c0:c1] = (0.05, 0.05, 0.06)
    # panel lines: rings at the joints, seams along the body at 45/135/225/315 deg
    for y in (Y_TAPER, -1.14, -0.68, 0.58, Y_NOSE, 1.12):
        c = col(y); body[:, c - 1:c + 2] *= 0.55; hg[:H, c - 1:c + 2] -= 2
    for a in (math.pi / 4, 3 * math.pi / 4, 5 * math.pi / 4, 7 * math.pi / 4):
        r = row(a)
        for y0, y1 in ((Y_TAPER, -HAZ[1]), (HAZ[1], Y_NOSE)):
            body[r - 1:r + 2, col(y0):col(y1)] *= 0.6; hg[r - 1:r + 2, col(y0):col(y1)] -= 2
    # rivet dots along the ring seams
    for y in (Y_TAPER + 0.02, Y_NOSE - 0.02, -HAZ[1] - 0.02, HAZ[1] + 0.02):
        for k in range(24):
            a = 2 * math.pi * (k + 0.5) / 24; r, c = row(a), col(y)
            body[r - 2:r + 2, c - 2:c + 2] *= 0.75; hg[r - 2:r + 2, c - 2:c + 2] += 1.2
    # stencils: BOBLEFT aft, PT-5 fore, both sides (the -X side turned half round)
    cell = 0.012
    lay = np.zeros((H, N, 3), np.float32)
    for text, yc in (('BOBLEFT', -0.67), ('PT-5', 0.57)):
        width = (6 * len(text) - 1) * cell
        x0 = (yc - width / 2 - Y_TEX0) * px_u
        mulib.stencil(lay, text, x0, row(3 * math.pi / 2), cell * px_u, cell * px_v, (1, 1, 1))
        mulib.stencil(lay, text, x0, row(math.pi / 2), cell * px_u, cell * px_v, (1, 1, 1), flip=True)
    m = lay[..., 0] > 0.5
    body[m] = body[m] * 0.2 + np.array([0.70, 0.71, 0.73]) * 0.8
    gl[:H][m] = 0.35
    body *= (0.95 + 0.08 * mulib.value_noise(H, N, 48, 75))[..., None]
    # swatches
    w = N // 8
    grain = mulib.value_noise(N - 3 * N // 4, N, 64, 76)
    for name, c, g in (('pod', (0.25, 0.26, 0.29), 0.5), ('dark', (0.13, 0.13, 0.145), 0.4), ('inside', (0.06, 0.06, 0.07), 0.25),
                       ('metal', (0.36, 0.37, 0.40), 0.6), ('nozzle', (0.09, 0.09, 0.10), 0.3), ('throat', (0.22, 0.12, 0.32), 0.5),
                       ('casing', casing_c, 0.45)):
        k = SW[name]; alb[3 * N // 4:, k * w:(k + 1) * w] = np.array(c) * (0.94 + 0.08 * grain[:, k * w:(k + 1) * w, None])
        gl[3 * N // 4:, k * w:(k + 1) * w] = g
    k = SW['core']; rows_ = N - 3 * N // 4
    t = np.clip((np.arange(rows_) / rows_ - 0.08) / 0.84, 0, 1)[:, None, None]      # 0 grooves .. 1 crowns
    white = np.array([1.0, 0.95, 1.0])
    alb[3 * N // 4:, k * w:(k + 1) * w] = VIOLET * (0.6 + 0.4 * t) * (1 - 0.2 * t) + white * 0.2 * t
    em[3 * N // 4:, k * w:(k + 1) * w] = (0.4 + 0.6 * t) * (VIOLET * (1 - 0.25 * t) + white * 0.25 * t)
    gl[3 * N // 4:, k * w:(k + 1) * w] = 0.85
    main = mulib.save_png('PhotonTorpedo', np.clip(alb, 0, 1), out, alpha=np.clip(gl, 0, 1))
    nrm = mulib.save_png('PhotonTorpedo_NRM', mulib.normal_map(hg, 0.35), out, data=True)
    glow = mulib.save_png('PhotonTorpedo_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- main

def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('PhotonTorpedo', tex, nrm, None, spec=0.45, shininess=0.5)
    gmat = mulib.ksp_material('PhotonTorpedoCore', tex, nrm, glow, spec=0.6, shininess=0.7)
    model = mulib.root('model')
    b = mulib.Builder(); casing(b); main_nozzle(b); mouths = pods(b)
    body = mulib.mesh_object('body', b.bm, mat, model)
    cob = mulib.mesh_object('core', core().bm, gmat, model)
    for i, (p, u) in enumerate(mouths):
        xl = u.cross(Y)                       # local axes: +Y = u (out of the nozzle), +Z = forward, x = y cross z
        rot = Matrix((xl, u, Y)).transposed().to_euler()
        mulib.empty(f'thruster{i:02d}', model, p, rot)
    for name in ('boostTransform', 'exhaustTransform'):
        mulib.empty(name, model, (0, Y_EXIT + 0.01, 0), (math.radians(90), 0, 0))
    pts = [P(y, r_at(y) + 0.002, 2 * math.pi * j / 16) for y in [Y_AFT + k * (Y_TIP - 0.03 - Y_AFT) / 24 for k in range(25)] for j in range(16)]
    pts += [P(Y_EXIT, 0.177, 2 * math.pi * j / 16) for j in range(16)] + [Vector((0, Y_TIP, 0))]
    pts += [p for p, u in mouths]
    col = mulib.hull_collider(model, pts)
    bpy.context.view_layer.update()
    allv = [body.matrix_world @ v.co for v in body.data.vertices] + [cob.matrix_world @ v.co for v in cob.data.vertices]
    rmax = max(math.hypot(v.x, v.z) for v in allv); cmax = max(math.hypot(v.co.x, v.co.z) for v in col.data.vertices)
    ylo = min(v.y for v in allv); yhi = max(v.y for v in allv)
    print(f'ogive: virtual rho {OG_RHO:.4f}, blunt tangent y {Y_BLUNT:.4f}, cap centre {CAP_YC:.4f}')
    print(f'Photon torpedo: {tris(body) + tris(cob)} triangles (body {tris(body)}, core {tris(cob)}); y {ylo:.4f}..{yhi:.4f}; '
          f'max radius {rmax:.4f} (collider {cmax:.4f}); collider {len(col.data.polygons)} faces')
    for i, (p, u) in enumerate(mouths):
        print(f'thruster{i:02d} at ({p.x:.4f}, {p.y:.4f}, {p.z:.4f}) out ({u.x:.3f}, {u.y:.3f}, {u.z:.3f})')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = gmat.node_tree.nodes['Principled BSDF']
        te = gmat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        gmat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 1.6
        mulib.render_previews(o['preview'], [
            ('pt-side.png', (8.5, 0.0, 1.2), None, (0, 0, 0)),
            ('pt-side-left.png', (-8.5, 0.0, 1.2), None, (0, 0, 0)),
            ('pt-front.png', (3.5, 5.5, 2.5), None, (0, 0.3, 0)),
            ('pt-rear.png', (-2.5, -5.0, -1.5), None, (0, -0.8, 0)),
            ('pt-core.png', (1.6, 0.9, 0.9), None, (0, 0, 0)),
            ('pt-tail.png', (0.9, -3.2, 0.5), None, (0, -1.3, 0)),
            ('pt-nose.png', (1.3, 2.6, 0.9), None, (0, 1.05, 0)),
        ])

main()
