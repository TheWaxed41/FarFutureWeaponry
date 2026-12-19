"""BW-1 Cloaking Device, after BDArmory Extended's cloaking device (its layout and spin; built here from scratch, cleaner
and more modern): a 1.25 m stack part, 2.0 m tall. Two white end collars, each with a recessed graphite belt and a cyan
line, capped by a graphite end plate (a faint etched hex pattern, a recessed glowing cyan emitter ring, a raised hub).
Between them a bulging, faceted cage of six bevelled white ribs, each with a glowing cyan groove down its face, girdled
at the equator by a white hoop with its own cyan groove. Inside, a graphite core with two bands of cyan light strips,
and two counter-rotating assemblies on it:
- "SpinnyGizmo": a hub ring at the core's waist, two spokes, a thin outer ring and two large hex-panel pods that sweep
  just inside the ribs.
- "SpinnyWidget": hub rings above and below, each with two arms to a hex-panel pod (four pods, in two columns, turned
  90 deg from the gizmo's) that run close round the core.

Run with tools/model.py CloakingDevice. Writes model.mu, CloakingDevice.png (+_NRM, _Emissive).

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y): the part is centred on the origin, its end faces at
z = +-1.0 (the stack nodes). Radial attach is on the side at KSP z = -0.625 (Blender y = -0.625): a collar's side.
Transforms: "Frame" (the static mesh), "SpinnyGizmo" and "SpinnyWidget" (mesh objects; each mesh is built round its
local +Y axis and the object turned +90 deg about Blender X, so local +Y = Unity local +Z points up the stack axis).
ModuleFFWStateGlow spins them about local Unity Z (spinAxis 0,0,1 and 0,0,-1: they counter-rotate). Colliders:
"Collider" (the 1.25 m x 2.0 m cylinder) and "Collider_2" (the cage, 1.9 m across, 1.4 m tall).
Texture (1024 x 1024): v 0-0.125 swatches, 8 columns (SW); v 0.125-0.375 the core's wall (u round it, v along it);
v 0.5-1, u 0-0.5 the end plate (planar); v 0.75-1, u 0.5-0.75 / 0.75-1 the gizmo's / widget's hex panels.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import numpy as np
from mathutils import Matrix, Vector

import mulib

SEG = 48
TEX = 1024
SW = {'white': 0, 'grey': 1, 'graphite': 2, 'dark': 3, 'cyan': 4, 'steel': 5, 'mid': 6, 'cyandim': 7}
WHITE = np.array([0.84, 0.85, 0.87]); GREY = np.array([0.62, 0.63, 0.66]); GRAPHITE = np.array([0.15, 0.16, 0.18])
DARK = np.array([0.07, 0.075, 0.085]); STEEL = np.array([0.48, 0.5, 0.53]); MID = np.array([0.34, 0.35, 0.38])
CYAN = np.array([0.32, 0.82, 1.0]); GLOW = np.array([0.35, 0.85, 1.0])      # (the emissive texture's own colour)

# The top collar's profile (z, r, swatch of the band that starts there); the bottom one is its mirror image.
# 'plate': the end plate's planar-mapped area.
COLLAR = [
    (0.700, 0.300, 'graphite'), (0.700, 0.540, 'grey'), (0.730, 0.625, 'white'), (0.800, 0.625, 'grey'),
    (0.800, 0.603, 'graphite'), (0.825, 0.603, 'cyan'), (0.855, 0.603, 'graphite'), (0.880, 0.603, 'grey'),
    (0.880, 0.625, 'white'), (0.968, 0.625, 'white'), (1.000, 0.593, 'grey'), (1.000, 0.565, 'grey'),
    (0.980, 0.565, 'plate'), (0.980, 0.380, 'plate'), (0.962, 0.380, 'plate'), (0.962, 0.290, 'plate'),
    (0.980, 0.290, 'plate'), (0.980, 0.130, 'plate'), (0.994, 0.130, 'plate'), (0.994, 0.0, None),
]
PLATE_R = 0.565
# The core (top half, z, r; mirrored): a waist band, then the strip bands up into the collar.
CORE = [(0.0, 0.355), (0.115, 0.355), (0.150, 0.320), (0.720, 0.320)]
STRIPS = (0.20, 0.62)       # |z| of the core's light strip bands
NSTRIP = 12
# The ribs: their inner face's path (r, z), top half, mirrored; cross-section (s across, n out) with a cyan groove.
NRIB = 6
RIB_PATH = [(0.545, 0.80), (0.615, 0.665), (0.835, 0.335), (0.860, 0.0)]
RIB_W, RIB_D = 0.19, 0.07
RIB_SEC = [(-0.095, 0.0, 'graphite'), (-0.095, 0.046, 'grey'), (-0.072, 0.07, 'white'), (-0.022, 0.07, 'graphite'),
           (-0.022, 0.056, 'cyan'), (0.022, 0.056, 'graphite'), (0.022, 0.07, 'white'), (0.072, 0.07, 'grey'),
           (0.095, 0.046, 'graphite')]
# The equator hoop (z, r, swatch), a closed section.
HOOP = [(-0.055, 0.928, 'grey'), (-0.055, 0.952, 'grey'), (-0.040, 0.966, 'white'), (-0.013, 0.966, 'graphite'),
        (-0.013, 0.957, 'cyan'), (0.013, 0.957, 'graphite'), (0.013, 0.966, 'white'), (0.040, 0.966, 'grey'),
        (0.055, 0.952, 'graphite'), (0.055, 0.928, 'graphite')]
# Spinners.
G_HUB = (0.362, 0.405, 0.03)         # gizmo hub ring: r in, r out, half height
G_RING = (0.595, 0.625, 0.02)        # its outer ring
G_POD = (0.615, 0.775, 0.28, 0.17)   # its pods: r in, r out, width, half height
W_HUB = (0.322, 0.372, 0.43, 0.028)  # widget hubs: r in, r out, |z|, half height
W_POD = (0.440, 0.560, 0.200, 0.085, 0.465)   # its pods: r in, r out, width, z from, z to


def sw(name):
    return ((SW[name] + 0.5) / 8, 0.0625)


# ---------------------------------------------------------------- texture

def hex_edges(x, y, a):
    """Distance-like edge measure of a pointy hex grid (cell circumradius a): 0 on the cell borders."""
    w, h = math.sqrt(3) * a, 3 * a
    ds = []
    for ox, oy in ((0, 0), (w / 2, h / 2)):
        i0 = np.floor((x - ox) / w); j0 = np.floor((y - oy) / h)
        for di in (0, 1):
            for dj in (0, 1):
                cx = (i0 + di) * w + ox; cy = (j0 + dj) * h + oy
                ds.append(np.hypot(x - cx, y - cy))
    ds = np.sort(np.stack(ds), axis=0)
    return ds[1] - ds[0]


def hex_panel(aw, ah, n, count=1):
    """A hex panel n x n: a light bevelled frame round a grey face with count glowing honeycomb hexagons stacked up it.
    aw x ah: the face's size (m), so the hexagons stay regular. Returns albedo, gloss, height, emissive."""
    yy, xx = np.mgrid[0:n, 0:n]
    x = ((xx + 0.5) / n - 0.5) * aw; y = ((yy + 0.5) / n - 0.5) * ah
    alb = np.empty((n, n, 3), np.float32); gl = np.full((n, n), 0.55, np.float32)
    hg = np.zeros((n, n), np.float32); em = np.zeros((n, n, 3), np.float32)
    # Frame: a 1.4 cm bevel band round the face.
    edge = np.minimum(aw / 2 - np.abs(x), ah / 2 - np.abs(y))
    alb[:] = MID
    frame = edge < 0.014
    alb[frame] = WHITE * 0.92; hg[frame] = 1.0
    # A flat-topped hexagon (circumradius R) centred on the face.
    cell = ah / count
    R = 0.43 * min(aw, cell * 1.1547)
    y = (y + ah / 2) % cell - cell / 2          # (each hexagon in its own cell)
    ax_, ay_ = np.abs(x), np.abs(y)
    hexd = np.maximum(ay_ * 1.1547, ax_ + ay_ * 0.57735)       # = R on a flat-topped hexagon's border
    rim = (hexd < R * 1.14) & (hexd >= R)
    alb[rim] = DARK; hg[rim] = -0.6
    inside = hexd < R
    cells = hex_edges(x, y, R / 4.2)
    lines = np.clip(1 - cells / 0.004, 0, 1)
    glow = 0.62 + 0.38 * (1 - hexd / R) - 0.35 * lines
    alb[inside] = (CYAN * (0.55 + 0.45 * glow[..., None]))[inside]
    em[inside] = (GLOW * glow[..., None])[inside]
    gl[inside] = 0.92; hg[inside] = -0.3 - 0.3 * lines[inside]
    return alb, gl, hg, em


def texture(out):
    N = TEX
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.5, np.float32)
    hg = np.zeros((N, N), np.float32); em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 48, 11)
    # Swatches (v 0-0.125).
    s = N // 8; h = N // 8
    for nm, c, g, e in (('white', WHITE, 0.55, None), ('grey', GREY, 0.5, None), ('graphite', GRAPHITE, 0.6, None),
                        ('dark', DARK, 0.4, None), ('cyan', CYAN, 0.95, GLOW), ('steel', STEEL, 0.75, None),
                        ('mid', MID, 0.5, None), ('cyandim', CYAN * 0.4, 0.9, GLOW * 0.45)):
        k = SW[nm]
        alb[:h, k * s:(k + 1) * s] = c * (0.96 + 0.06 * grain[:h, k * s:(k + 1) * s, None])
        gl[:h, k * s:(k + 1) * s] = g
        if e is not None: em[:h, k * s:(k + 1) * s] = e
    # The core's wall (v 0.125-0.375): u round, v along z from -0.72 to 0.72. Graphite; in two bands, NSTRIP recessed
    # glowing strips (each in a dark frame), a slightly brighter centre line.
    v0, v1 = int(0.125 * N), int(0.375 * N)
    yy, xx = np.mgrid[v0:v1, 0:N]
    u = (xx + 0.5) / N; z = -0.72 + 1.44 * ((yy + 0.5) / N - 0.125) / 0.25
    reg = np.zeros((v1 - v0, N, 3), np.float32); reg[:] = GRAPHITE
    rgl = np.full((v1 - v0, N), 0.6, np.float32); rh = np.zeros((v1 - v0, N), np.float32); rem = np.zeros_like(reg)
    az = np.abs(z)
    band = (az > STRIPS[0]) & (az < STRIPS[1])
    ph = (u * NSTRIP) % 1
    frame = band & (ph > 0.18) & (ph < 0.82)
    strip = band & (ph > 0.25) & (ph < 0.75) & (az > STRIPS[0] + 0.025) & (az < STRIPS[1] - 0.025)
    reg[frame] = DARK; rh[frame] = -0.5
    along = np.clip(1 - np.abs(ph - 0.5) / 0.25, 0, 1)
    lvl = 0.75 + 0.25 * along
    reg[strip] = (CYAN * (0.6 + 0.4 * lvl[..., None]))[strip]; rgl[strip] = 0.95
    rem[strip] = (GLOW * lvl[..., None])[strip]; rh[strip] = -0.8
    waist = az < 0.15
    reg[waist] = MID * 0.8; rgl[waist] = 0.55
    ring = (az > 0.04) & (az < 0.07)      # (a thin cyan line round the waist, under the gizmo's hub's edges)
    reg[ring] = CYAN * 0.4; rem[ring] = GLOW * 0.35
    alb[v0:v1] = reg; gl[v0:v1] = rgl; hg[v0:v1] = rh; em[v0:v1] = rem
    # The end plate (u 0-0.5, v 0.5-1): planar, x, y = (uv - centre) / 0.245 * PLATE_R.
    n = N // 2
    yy, xx = np.mgrid[0:n, 0:n]
    x = ((xx + 0.5) / n - 0.5) / 0.49 * PLATE_R; y = ((yy + 0.5) / n - 0.5) / 0.49 * PLATE_R
    r = np.hypot(x, y)
    pa = np.zeros((n, n, 3), np.float32); pa[:] = GRAPHITE
    pg = np.full((n, n), 0.6, np.float32); ph_ = np.zeros((n, n), np.float32); pe = np.zeros_like(pa)
    cells = hex_edges(x, y, 0.045)
    etch = np.clip(1 - cells / 0.005, 0, 1) * ((r > 0.15) & (r < 0.275) | (r > 0.395) & (r < 0.545))
    pa += (np.array([0.06, 0.065, 0.075]) * etch[..., None]).astype(np.float32)
    ph_ -= 0.5 * etch
    emit = (r > 0.29) & (r < 0.38)       # the emitter groove
    t = 1 - np.abs(r - 0.335) / 0.045
    pa[emit] = (CYAN * (0.55 + 0.45 * t[..., None]))[emit]; pg[emit] = 0.95
    pe[emit] = (GLOW * (0.6 + 0.4 * t[..., None]))[emit]
    hub = r < 0.13
    pa[hub] = MID; pg[hub] = 0.7
    dot = r < 0.045
    pa[dot] = CYAN; pe[dot] = GLOW * 0.9
    lip = r > PLATE_R - 0.012
    pa[lip] = GREY
    alb[n:, :n] = pa; gl[n:, :n] = pg; hg[n:, :n] = ph_; em[n:, :n] = pe
    # Hex panels (v 0.75-1): u 0.5-0.75 the gizmo pods' faces, u 0.75-1 the widget pods'.
    q = N // 4
    for k, ((aw, ah), cnt) in enumerate(((gizmo_face(), 1), (widget_face(), 2))):
        a, g_, hh, e = hex_panel(aw, ah, q, cnt)
        alb[3 * q:, 2 * q + k * q:3 * q + k * q] = a; gl[3 * q:, 2 * q + k * q:3 * q + k * q] = g_
        hg[3 * q:, 2 * q + k * q:3 * q + k * q] = hh; em[3 * q:, 2 * q + k * q:3 * q + k * q] = e
    hg += grain * 0.25
    main = mulib.save_png('CloakingDevice', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('CloakingDevice_NRM', mulib.normal_map(hg, 1.2), out, data=True)
    glow = mulib.save_png('CloakingDevice_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return main, nrm, glow


def plate_uv(co):
    return (0.25 + 0.245 * co.x / PLATE_R, 0.75 + 0.245 * co.y / PLATE_R)


def core_uv(a, z):
    return (a / (2 * math.pi), 0.125 + 0.25 * (z + 0.72) / 1.44)

# ---------------------------------------------------------------- geometry (Blender coordinates, Z up)

def lathe(b, prof, uvf, closed=False, seg=SEG):
    """Bands through a profile [(z, r, tag)] round the Z axis. Each band has its own rings (hard corners between bands,
    smooth round). Faces point to the right of the profile's direction in the (r, z) plane (away from the axis while z
    increases, down while r grows). uvf(tag, co, a) -> uv (a: the angle, continuous within a face)."""
    n = len(prof) if closed else len(prof) - 1
    th = [2 * math.pi * j / seg for j in range(seg + 1)]
    for i in range(n):
        (z0, r0, tag), (z1, r1, _) = prof[i], prof[(i + 1) % len(prof)]
        if tag is None: continue
        if r1 < 1e-6:
            c = b.v((0, 0, z0))
            ring = [b.v((r0 * math.cos(t), r0 * math.sin(t), z0)) for t in th[:-1]]
            for j in range(seg):
                f = b.face([c, ring[j], ring[(j + 1) % seg]], [uvf(tag, c.co, 0)] * 3, False, Vector((0, 0, math.copysign(1, z0))))
                for l in f.loops: l[b.uv].uv = uvf(tag, l.vert.co, 0)
            continue
        ra = [b.v((r0 * math.cos(t), r0 * math.sin(t), z0)) for t in th[:-1]]
        rb = [b.v((r1 * math.cos(t), r1 * math.sin(t), z1)) for t in th[:-1]]
        dz, dr = z1 - z0, r1 - r0
        smooth = abs(dz) > 1e-6
        for j in range(seg):
            j2 = (j + 1) % seg
            tm = (th[j] + th[j + 1]) / 2
            out = Vector((math.cos(tm) * dz, math.sin(tm) * dz, -dr))
            vs = [ra[j], rb[j], rb[j2], ra[j2]]
            angs = [th[j], th[j], th[j + 1], th[j + 1]]
            b.face(vs, [uvf(tag, v.co, a) for v, a in zip(vs, angs)], smooth, out)


def sweep(b, a, path, section, swf, scales=None, caps=True):
    """A section [(s, n, tag)] (s across, n out from the path; each edge takes the tag of its first point) swept along a
    path [(r, z)] in the vertical plane at angle a round the Z axis, mitred at its corners. scales: per path point,
    shrinking the section about its middle (chamfered ends). Flat-shaded; normals made consistent afterwards."""
    e = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0)); Z = Vector((0, 0, 1))
    P = [e * r + Z * z for r, z in path]
    segn = []
    for i in range(len(P) - 1):
        d = (P[i + 1] - P[i]).normalized()
        nn = d.cross(side).normalized()           # in the plane, perpendicular to the path
        if nn.dot(e) < 0 and abs(nn.dot(e)) > 1e-6: nn = -nn
        if abs(nn.dot(e)) <= 1e-6: nn = e.copy()
        segn.append(nn)
    norms = []
    for i in range(len(P)):
        if i == 0: norms.append(segn[0])
        elif i == len(P) - 1: norms.append(segn[-1])
        else:
            n1, n2 = segn[i - 1], segn[i]
            norms.append((n1 + n2) / (1 + n1.dot(n2)))
    smid = sum(s for s, n, _ in section) / len(section); nmid = sum(n for s, n, _ in section) / len(section)
    rings = []
    for i, p in enumerate(P):
        k = scales[i] if scales else 1.0
        rings.append([b.v(p + side * (smid + (s - smid) * k) + norms[i] * (nmid + (n - nmid) * k)) for s, n, _ in section])
    faces = []
    m = len(section)
    for i in range(len(P) - 1):
        for j in range(m):
            j2 = (j + 1) % m
            tag = section[j][2]
            f = b.face([rings[i][j], rings[i][j2], rings[i + 1][j2], rings[i + 1][j]], [(0, 0)] * 4, False)
            for l in f.loops: l[b.uv].uv = swf(tag, j, i, l.vert.co)
            faces.append(f)
    if caps:
        for ring in (rings[0], rings[-1]):
            f = b.face(ring, [sw('graphite')] * m, False)
            tri = bmesh.ops.triangulate(b.bm, faces=[f])['faces']
            for t in tri:
                for l in t.loops: l[b.uv].uv = sw('grey')
            faces += tri
    bmesh.ops.recalc_face_normals(b.bm, faces=faces)
    for f in faces: f.normal_update()


def frame():
    b = mulib.Builder()
    def cuv(tag, co, a):
        return plate_uv(co) if tag == 'plate' else sw(tag)
    # Top collar, then the bottom one as its mirror image.
    lathe(b, COLLAR, cuv)
    top = list(b.bm.faces)
    geom = bmesh.ops.duplicate(b.bm, geom=list(b.bm.verts) + list(b.bm.edges) + top)['geom']
    vs = [g for g in geom if isinstance(g, bmesh.types.BMVert)]
    for v in vs: v.co.z = -v.co.z
    newf = [g for g in geom if isinstance(g, bmesh.types.BMFace)]
    bmesh.ops.reverse_faces(b.bm, faces=newf)
    # Core.
    prof = [(-z, r, 'core') for z, r in reversed(CORE)] + [(z, r, 'core') for z, r in CORE[1:]]
    lathe(b, prof, lambda tag, co, a: core_uv(a, co.z))
    # Ribs.
    path = [(r, -z) for r, z in RIB_PATH] + [(r, z) for r, z in reversed(RIB_PATH[:-1])]
    for k in range(NRIB):
        sweep(b, 2 * math.pi * (k + 0.5) / NRIB, path, RIB_SEC, lambda tag, j, i, co: sw(tag))
    # Equator hoop.
    lathe(b, HOOP, lambda tag, co, a: sw(tag), closed=True, seg=64)
    return b


def ring_band(b, r0, r1, hz, z=0.0, tag_out='grey', tag_in='graphite', tag_top='white', seg=SEG):
    lathe(b, [(z - hz, r0, tag_out), (z - hz, r1, tag_out), (z + hz, r1, tag_top), (z + hz, r0, tag_in)], lambda t, co, a: sw(t), closed=True, seg=seg)


def pod(b, a, r0, r1, w, z0, z1, face_uv):
    """A chamfered pod: section in (s, n) swept up from z0 to z1 (path at radius r0), its ends chamfered; the outer face's
    middle stretch maps onto a hex panel (face_uv(s01, t01))."""
    d = r1 - r0; c = 0.025
    sec = [(-w / 2, 0.0, 'graphite'), (-w / 2, d - c, 'grey'), (-w / 2 + c, d, 'face'), (w / 2 - c, d, 'grey'), (w / 2, d - c, 'graphite')]
    zs = [z0, z0 + c, z1 - c, z1]
    sc = [1 - 2 * c / w, 1, 1, 1 - 2 * c / w]
    e = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0))
    def swf(tag, j, i, co):
        if tag == 'face' and i == 1:
            s = co.dot(side); return face_uv((s + w / 2 - c) / (w - 2 * c), (co.z - zs[1]) / (zs[2] - zs[1]))
        return sw('white' if tag == 'face' else tag)
    sweep(b, a, [(r0, z) for z in zs], sec, swf, sc)


def gizmo_face():
    w, (z) = G_POD[2], G_POD[3]
    return w - 0.05, 2 * z - 0.05


def widget_face():
    return W_POD[2] - 0.05, (W_POD[4] - W_POD[3]) - 0.05


def gizmo():
    b = mulib.Builder()
    ring_band(b, G_HUB[0], G_HUB[1], G_HUB[2], tag_out='white', tag_top='grey')
    ring_band(b, G_RING[0], G_RING[1], G_RING[2], tag_out='white', tag_top='grey', seg=64)
    for k in range(2):
        a = math.pi * k
        e = Vector((math.cos(a), math.sin(a), 0))
        mulib.bar(b, e * (G_HUB[1] - 0.01), e * (G_RING[0] + 0.01), 0.05, 0.03, sw('steel'))
        pod(b, a, G_POD[0], G_POD[1], G_POD[2], -G_POD[3], G_POD[3],
            lambda s, t: (0.5 + 0.25 * (0.02 + 0.96 * s), 0.75 + 0.25 * (0.02 + 0.96 * t)))
    return b


def widget():
    b = mulib.Builder()
    for sgn in (1, -1):
        ring_band(b, W_HUB[0], W_HUB[1], W_HUB[3], sgn * W_HUB[2], tag_out='white', tag_top='grey')
        for k in range(2):
            a = math.pi / 2 + math.pi * k
            e = Vector((math.cos(a), math.sin(a), 0))
            zc = sgn * W_HUB[2]
            mulib.bar(b, e * (W_HUB[1] - 0.01) + Vector((0, 0, zc)), e * (W_POD[0] + 0.03) + Vector((0, 0, zc)), 0.07, 0.04, sw('steel'))
            z0, z1 = (W_POD[3], W_POD[4]) if sgn > 0 else (-W_POD[4], -W_POD[3])
            pod(b, a, W_POD[0], W_POD[1], W_POD[2], z0, z1,
                lambda s, t: (0.75 + 0.25 * (0.02 + 0.96 * s), 0.75 + 0.25 * (0.02 + 0.96 * t)))
    return b


def spinner(name, b, mat, parent):
    """A mesh object turned +90 deg about X (local +Y = up the stack axis = its spin axis, Unity local +Z)."""
    bmesh.ops.rotate(b.bm, verts=list(b.bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(-math.pi / 2, 3, 'X'))
    ob = mulib.mesh_object(name, b.bm, mat, parent)
    ob.rotation_euler = (math.pi / 2, 0, 0)
    return ob


def triangulate(b):
    for f in bmesh.ops.triangulate(b.bm, faces=[f for f in b.bm.faces if len(f.verts) > 4])['faces']:
        f.normal_update()


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('CloakingDevice', tex, nrm, glow, spec=0.45, shininess=0.55)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (0.8, 0.9, 1.0, 1)      # (FFW drives it; lit in the editor too)
    model = mulib.root('CloakingDevice')
    tris = 0
    parts = []
    for name, fn in (('Frame', frame), ('SpinnyGizmo', gizmo), ('SpinnyWidget', widget)):
        b = fn(); triangulate(b); tris += b.tris()
        parts.append(mulib.mesh_object(name, b.bm, mat, model) if name == 'Frame' else spinner(name, b, mat, model))
    print(f'Cloaking device: {tris} triangles.')
    # Colliders: the stack cylinder and the cage.
    cyl = [Vector((0.625 * math.cos(t), 0.625 * math.sin(t), z)) for t in [2 * math.pi * k / 24 for k in range(24)] for z in (-1.0, 1.0)]
    mulib.hull_collider(model, cyl, 'Collider')
    cage = [Vector((r * math.cos(t), r * math.sin(t), z)) for t in [2 * math.pi * k / 16 for k in range(16)]
            for r, z in ((0.70, -0.70), (0.90, -0.34), (0.965, 0.0), (0.90, 0.34), (0.70, 0.70))]
    mulib.hull_collider(model, cage, 'Collider_2')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        def glow_on(): bsdf.inputs['Emission Strength'].default_value = 2.5
        def glow_off(): bsdf.inputs['Emission Strength'].default_value = 0.0
        mulib.render_previews(o['preview'], [
            ('cloak-side.png', (0.4, -6.0, 0.4), glow_off),
            ('cloak-three-quarter.png', (3.6, -4.4, 2.4), glow_off),
            ('cloak-end.png', (0.02, -0.9, 6.0), glow_off),
            ('cloak-glow.png', (3.6, -4.4, 2.4), glow_on),
            ('cloak-close.png', (1.3, -2.3, 0.9), glow_on, (0, 0, 0.1)),
            ('cloak-low.png', (2.8, -4.6, -2.2), glow_on),
        ])


main()
