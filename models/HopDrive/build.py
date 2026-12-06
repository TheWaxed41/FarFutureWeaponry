"""Alcubierre Micro-Hop Drive, after Blueshift's gravimetric displacement generators: a squat twelve-sided generator
standing on a chamfered base flange. Charcoal and mid-grey panels: three recessed bays round the sides show a stack of
electric blue coil units on a metal spindle; between them, louvred vent panels and armour plates with pipe runs. On top, a
toothed coil crown: an outer rim with gear teeth round it, a ring of tilted turbine-like blades over a glowing electric blue
floor, and a central hub. A slim electric blue warp ring circles the body at mid-height, held by three static C-clamps on
short pylons; the ring spins through the clamps' open jaws without touching them.

Run with tools/model.py HopDrive. Writes model.mu, HopDrive.png (+_NRM, _Emissive).

Transforms:
- "warpRing": the ring and its emitter nodes. Its mesh is built round its local +Y axis (origin on that axis at the
  ring's centre), and the object is turned +90 deg about Blender X so local +Y points up the body's axis (Blender +Z).
  ModuleFFWStateGlow spins it about local Unity +Z (= local Blender +Y; spinAxis = 0, 0, 1), i.e. about the body's
  axis. The pylons and clamps are static (main mesh).
- "warpCore": the glowing parts on the body: the coil units in the bays, the crown's blades and its glowing floor.
Both glow by ModuleFFWStateGlow (_EmissiveColor on instanced materials); only their _Emissive areas are bright.

Axes (Blender): the part attaches by its flange, flat on z = 0 at the origin, and stands out of the hull along +Z; the
body's axis is the Z axis. Texture (1024 x 1024): v 0-0.5 swatches, 8 columns x 2 rows (see SW); the rest unused.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import mulib
from mulib import revolve, box, tube

# Sizes (m).
N = 12                                  # the body's facets
HALF = math.pi / N
APO = 0.25                              # the main wall's apothem
FLANGE = (0.30, 0.035, 0.05)            # base flange: apothem, height of its side, height of its chamfered top
SKIRT = (0.265, 0.11)                   # the lower skirt band: apothem, top
WALL_Z = (0.11, 0.40)                   # the main wall
COLLAR = (0.265, 0.44)                  # the upper collar band under the crown: apothem, top
BAYS = (3, 7, 11)                       # bay facets (facet k faces angle 30k deg from +X): +Y, 210, 330 deg
PYLONS = (1, 5, 9)                      # pylon facets
VENTS = (2, 6, 10)
PLATES = (0, 4, 8)
BAY_T, BAY_Z, BAY_D = 0.048, (0.13, 0.37), 0.08     # bay opening half-width, z range, depth
COIL_A, COIL_R, COIL_H, COIL_N = 0.21, 0.04, 0.032, 5   # coil units: apothem of their axis, radius, height, count
RIM = (0.245, 0.27, 0.53)               # crown rim: inner and outer apothem, top
BLADES, BLADE_R = 18, (0.105, 0.252)    # crown blades: count, radial span (roots in the hub, tips in the rim)
HUB = (0.115, 0.56)                     # hub: apothem, top
RING_Z = 0.27                           # the warp ring's centre height
RING_R = (0.335, 0.375, 0.018)          # inner, outer radius, half-height
CLAMP_GAP = 0.012                       # clearance round the ring in the clamps
ACC_P = 0.003                           # the clamp jaws' accent caps stand this proud of the grey
SEG = 48
SW = {'charcoal': 0, 'mid': 1, 'light': 2, 'dark': 3, 'metal': 4, 'ring': 5, 'core': 6, 'blade': 7,
      'vent': 8, 'bolt': 9, 'accent': 10, 'pipe': 11, 'node': 12}
COLS = {'charcoal': ((0.17, 0.175, 0.19), 0.35), 'mid': ((0.36, 0.37, 0.39), 0.4), 'light': ((0.47, 0.48, 0.5), 0.4),
        'dark': ((0.07, 0.07, 0.08), 0.3), 'metal': ((0.55, 0.56, 0.58), 0.65), 'ring': ((0.3, 0.6, 1.0), 0.8),
        'core': ((0.3, 0.58, 0.95), 0.7), 'blade': ((0.21, 0.21, 0.23), 0.5), 'vent': ((0.05, 0.05, 0.06), 0.25),
        'bolt': ((0.6, 0.6, 0.62), 0.6), 'accent': ((0.17, 0.3, 0.48), 0.5), 'pipe': ((0.28, 0.29, 0.31), 0.55),
        'node': ((0.13, 0.13, 0.15), 0.5)}
GLOWS = ('ring', 'core')
GLOW = np.array([60, 150, 255]) / 255           # electric blue
Z = Vector((0, 0, 1))


def sw(name, s=0.5, t=0.5):
    k = SW[name]; col, row = k % 8, k // 8
    return ((col + 0.1 + 0.8 * min(1, max(0, s))) / 8, row * 0.25 + 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def fn(k): a = 2 * HALF * k; return Vector((math.cos(a), math.sin(a), 0))      # facet k's normal
def ft(k): a = 2 * HALF * k; return Vector((-math.sin(a), math.cos(a), 0))     # ...and its tangent
def corner(j, apo, z): a = 2 * HALF * j - HALF; r = apo / math.cos(HALF); return Vector((r * math.cos(a), r * math.sin(a), z))

# ---------------------------------------------------------------- texture

def texture(out):
    S = 1024
    alb = np.zeros((S, S, 3), np.float32); gl = np.full((S, S), 0.35, np.float32); hg = np.zeros((S, S), np.float32)
    em = np.zeros((S, S, 3), np.float32)
    grain = mulib.value_noise(S, S, 40, 17)
    w, h = S // 8, S // 4
    for nm, k in SW.items():
        c, g = COLS[nm]
        r0, c0 = (k // 8) * h, (k % 8) * w
        blk = (slice(r0, r0 + h), slice(c0, c0 + w))
        alb[blk] = np.array(c) * (0.94 + 0.09 * grain[blk][..., None])
        gl[blk] = g
        if nm in GLOWS: em[blk] = GLOW
    hg += grain * 0.4
    main = mulib.save_png('HopDrive', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('HopDrive_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('HopDrive_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry helpers

def prism(b, prof, names, facets=range(N)):
    """Flat-faceted bands round the Z axis through a profile [(z, apothem)] (outside on the right going along it:
    up the walls, inwards across tops). names(k, i): the swatch of facet k's band i. apothem 0 closes to the axis."""
    for k in facets:
        n = fn(k)
        for i in range(len(prof) - 1):
            (z0, a0), (z1, a1) = prof[i], prof[i + 1]
            out = n * (z1 - z0) - Z * (a1 - a0)
            q = [corner(k, a0, z0), corner(k + 1, a0, z0), corner(k + 1, a1, z1), corner(k, a1, z1)]
            uv = sw(names(k, i))
            if a1 == 0: q = q[:3]; q[2] = Vector((0, 0, z1))
            elif a0 == 0: q = [Vector((0, 0, z0)), q[2], q[3]]
            b.face([b.v(p) for p in q], [uv] * len(q), False, out)


def box6(b, centre, size, uvs, axes):
    """A box like mulib.box, a uv per face: (+z, -z, -y, +y, -x, +x) of its own axes."""
    c = Vector(centre)
    corners = [c + axes[0] * (sx * size[0] / 2) + axes[1] * (sy * size[1] / 2) + axes[2] * (sz * size[2] / 2)
               for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
    for f, uv in zip(((4, 5, 7, 6), (0, 1, 3, 2), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)), uvs):
        q = [corners[i] for i in f]
        b.face([b.v(x) for x in q], [uv] * 4, False, sum(q, Vector()) / 4 - c)


def ngon_prism(b, centre, axis, side, r, z0, z1, n, uv_side, uv_cap):
    """A closed n-sided prism along unit `axis` from centre + axis*z0 to + axis*z1 (corner radius r)."""
    third = axis.cross(side)
    pts = [side * math.cos(2 * math.pi * (j + 0.5) / n) * r + third * math.sin(2 * math.pi * (j + 0.5) / n) * r for j in range(n)]
    lo = [b.v(centre + axis * z0 + p) for p in pts]; hi = [b.v(centre + axis * z1 + p) for p in pts]
    for j in range(n):
        j2 = (j + 1) % n
        b.face([lo[j], lo[j2], hi[j2], hi[j]], [uv_side] * 4, False, pts[j] + pts[j2])
    for ring, d in ((lo, -axis), (hi, axis)):
        f = b.face(ring, [uv_cap] * n, False, d)
        for t in bmesh.ops.triangulate(b.bm, faces=[f])['faces']: t.normal_update()

# ---------------------------------------------------------------- the body

def P(k, t, z, d=0.0, apo=APO):
    """A point on facet k's plane (apothem apo): t along it, height z, d in from its face."""
    return fn(k) * (apo - d) + ft(k) * t + Z * z


def body(b):
    tone = lambda k, i: 'charcoal' if k % 2 else 'mid'
    # Flange, skirt (below the wall), collar and top (above it).
    prism(b, [(-0.01, 0), (-0.01, FLANGE[0])], lambda k, i: 'dark')
    prism(b, [(-0.01, FLANGE[0]), (FLANGE[1], FLANGE[0]), (FLANGE[2], FLANGE[0] - 0.02), (FLANGE[2], SKIRT[0]),
              (SKIRT[1], SKIRT[0]), (SKIRT[1], APO)], lambda k, i: 'mid' if i < 2 else ('light' if i < 4 else 'mid'))
    prism(b, [(WALL_Z[1], APO), (WALL_Z[1], COLLAR[0]), (COLLAR[1], COLLAR[0]), (COLLAR[1], 0)],
          lambda k, i: 'charcoal' if i < 2 else 'dark')
    # The main wall: whole facets, or a frame round a bay opening with the recess behind it.
    z0, z1 = WALL_Z
    hw = APO * math.tan(HALF)
    for k in range(N):
        uv = sw(tone(k, 0)); n = fn(k)
        if k not in BAYS:
            q = [P(k, -hw, z0), P(k, hw, z0), P(k, hw, z1), P(k, -hw, z1)]
            b.face([b.v(p) for p in q], [uv] * 4, False, n)
            continue
        t, (bz0, bz1), D = BAY_T, BAY_Z, BAY_D
        for q in ([P(k, -hw, z0), P(k, hw, z0), P(k, hw, bz0), P(k, -hw, bz0)],
                  [P(k, -hw, bz1), P(k, hw, bz1), P(k, hw, z1), P(k, -hw, z1)],
                  [P(k, -hw, bz0), P(k, -t, bz0), P(k, -t, bz1), P(k, -hw, bz1)],
                  [P(k, t, bz0), P(k, hw, bz0), P(k, hw, bz1), P(k, t, bz1)]):
            b.face([b.v(p) for p in q], [sw('light')] * 4, False, n)
        hole = P(k, 0, (bz0 + bz1) / 2, D / 2)
        for q in ([P(k, -t, bz0), P(k, t, bz0), P(k, t, bz0, D), P(k, -t, bz0, D)],
                  [P(k, -t, bz1), P(k, t, bz1), P(k, t, bz1, D), P(k, -t, bz1, D)],
                  [P(k, -t, bz0), P(k, -t, bz1), P(k, -t, bz1, D), P(k, -t, bz0, D)],
                  [P(k, t, bz0), P(k, t, bz1), P(k, t, bz1, D), P(k, t, bz0, D)],
                  [P(k, -t, bz0, D), P(k, t, bz0, D), P(k, t, bz1, D), P(k, -t, bz1, D)]):
            c = sum(q, Vector()) / 4
            b.face([b.v(p) for p in q], [sw('dark')] * 4, False, hole - c)
        # A raised frame lip round the opening (1.8 cm), and the coil units' spindle.
        L = 0.018
        for cz, hz in ((bz0 - L / 2, L), (bz1 + L / 2, L)):
            box(b, P(k, 0, cz, -0.008), (2 * (t + L), 0.016, hz), sw('mid'), (ft(k), n, Z))
        for s in (-1, 1):
            box(b, P(k, s * (t + L / 2), (bz0 + bz1) / 2, -0.008), (L, 0.016, bz1 - bz0), sw('mid'), (ft(k), n, Z))
        ngon_prism(b, P(k, 0, 0, APO - COIL_A), Z, ft(k), 0.014, bz0 - 0.001, bz1 + 0.001, 8, sw('metal'), sw('metal'))


def coils(b):
    """The coil units in each bay: octagonal discs on the spindle, glowing round their sides (warpCore)."""
    bz0, bz1 = BAY_Z
    step = (bz1 - bz0 - 0.01) / COIL_N
    for k in BAYS:
        c = P(k, 0, 0, APO - COIL_A)
        for i in range(COIL_N):
            zc = bz0 + 0.005 + step * (i + 0.5)
            ngon_prism(b, c, Z, ft(k), COIL_R, zc - COIL_H / 2, zc + COIL_H / 2, 8, sw('core'), sw('blade'))


def side_details(b):
    """Vent panels (louvres), armour plates with bolt heads and pipe runs on the non-bay, non-pylon facets."""
    for k in VENTS:
        n, t = fn(k), ft(k)
        box(b, P(k, 0, 0.255, -0.008), (0.1, 0.016, 0.2), sw('charcoal'), (t, n, Z))
        box(b, P(k, 0, 0.255, -0.014), (0.078, 0.01, 0.17), sw('vent'), (t, n, Z))     # (3 mm proud of the frame)
        for i in range(5):
            zc = 0.185 + i * 0.035
            box6(b, P(k, 0, zc, -0.026), (0.07, 0.02, 0.014),
                 [sw('mid'), sw('vent'), sw('vent'), sw('mid'), sw('vent'), sw('vent')], (t, n, Z))
    for k in PLATES:
        n, t = fn(k), ft(k)
        box(b, P(k, -0.012, 0.255, -0.009), (0.075, 0.018, 0.25), sw('light'), (t, n, Z))
        box(b, P(k, -0.012, 0.255, -0.02), (0.05, 0.01, 0.17), sw('mid'), (t, n, Z))
        for tz in (0.15, 0.36):
            for tt in (-0.04, 0.016):
                box(b, P(k, tt, tz, -0.021), (0.014, 0.008, 0.014), sw('bolt'), (t, n, Z))
        # A pipe up the facet's +t edge, held off by two brackets.
        x = 0.045
        pts = [P(k, x, z, -0.022) for z in (SKIRT[1] - 0.01, 0.2, 0.31, WALL_Z[1] + 0.01)]
        tube(b, pts, 0.011, sw('pipe'), sides=6, caps=True)
        for bz in (0.17, 0.34):
            box(b, P(k, x, bz, -0.012), (0.034, 0.024, 0.02), sw('charcoal'), (t, n, Z))
    # A steel-blue accent band on the collar above each bay (half sunk into it: no shared planes).
    for k in BAYS:
        box(b, P(k, 0, 0.42, -0.003, COLLAR[0]), (0.1, 0.012, 0.022), sw('accent'), (ft(k), fn(k), Z))


def crown(b, g):
    """The toothed coil crown on top: rim (with gear teeth outside), hub (main mesh b); blades and floor (glow g)."""
    ai, ao, top = RIM
    zb = COLLAR[1]
    prism(b, [(zb, ao), (top - 0.012, ao), (top, ao - 0.012), (top, ai), (zb + 0.01, ai)], lambda k, i: 'charcoal' if i < 2 else 'mid')
    # Gear teeth round the rim: two per facet.
    for k in range(N):
        for tt in (-0.034, 0.034):
            box(b, P(k, tt, (zb + top) / 2 - 0.004, -0.012, ao), (0.034, 0.024, top - zb - 0.03), sw('blade'), (ft(k), fn(k), Z))
    # Hub: a chamfered twelve-sided drum with a raised boss.
    ah, ht = HUB
    prism(b, [(zb + 0.01, ah), (ht - 0.015, ah), (ht, ah - 0.015), (ht, 0.06), (ht + 0.025, 0.05), (ht + 0.025, 0)],
          lambda k, i: ('charcoal', 'mid', 'light', 'dark', 'metal')[i])
    for k in range(0, N, 3):
        box(b, P(k, 0, ht - 0.03, -0.006, ah), (0.05, 0.014, 0.04), sw('accent'), (ft(k), fn(k), Z))
    # Glowing floor between hub and rim (warpCore), and the tilted blades over it.
    prism(g, [(zb + 0.01, ai + 0.002), (zb + 0.01, ah - 0.002)], lambda k, i: 'core')
    r0, r1 = BLADE_R
    tilt = math.radians(35)
    for i in range(BLADES):
        a = 2 * math.pi * (i + 0.5) / BLADES
        out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0))
        s2 = side * math.cos(tilt) + Z * math.sin(tilt); u2 = -side * math.sin(tilt) + Z * math.cos(tilt)
        # faces: +z(u2) top, -z, -y(-out: the inner end, glowing), +y, -x, +x
        box6(g, out * (r0 + r1) / 2 + Z * (zb + 0.04), (0.018, r1 - r0, 0.055),
             [sw('blade'), sw('blade'), sw('core'), sw('blade'), sw('core'), sw('blade')], (s2, out, u2))

# ---------------------------------------------------------------- the warp ring and its clamps

def ring():
    """The warp ring, local frame: its axis along +Y through the origin. A chamfered flat band, emitter nodes on its
    outer face."""
    b = mulib.Builder()
    ri, ro, h = RING_R
    c = 0.007
    prof = [(-h, ri + c), (-h, ro - c), (-h + c, ro), (h - c, ro), (h, ro - c), (h, ri + c), (h - c, ri), (-h + c, ri), (-h, ri + c)]
    revolve(b, prof, sw_any('ring'), False, 0, 0, SEG)
    Y = Vector((0, 1, 0))
    for i in range(8):
        a = 2 * math.pi * (i + 0.5) / 8
        out = Vector((math.cos(a), 0, math.sin(a))); side = Vector((-math.sin(a), 0, math.cos(a)))
        box(b, out * (ro + 0.006), (0.024, 2 * h - 0.008, 0.05), sw('node'), (out, Y, side))
    return b


def clamps(b):
    """Three static pylons from the body, each ending in a C-clamp: a web inside the ring and two jaws reaching out
    over and under it, CLAMP_GAP clear of the ring (and of its nodes) all round."""
    ri, ro, h = RING_R
    web_o = ri - CLAMP_GAP                 # the web's outer face
    jaw_o = ro + 0.035                     # the jaws' reach
    jz0, jz1 = RING_Z + h + CLAMP_GAP, RING_Z + h + CLAMP_GAP + 0.03
    for k in PYLONS:
        n, t = fn(k), ft(k)
        a0 = APO - 0.01
        box(b, n * ((a0 + web_o - 0.02) / 2) + Z * RING_Z, (0.06, web_o - 0.02 - a0, 0.06), sw('charcoal'), (t, n, Z))
        box(b, n * (APO + 0.004) + Z * RING_Z, (0.1, 0.012, 0.12), sw('mid'), (t, n, Z))       # (its foot plate)
        # (the web 2 mm narrower and shorter than the jaws, the jaws starting 2 mm into it: no shared planes)
        box(b, n * (web_o - 0.012) + Z * RING_Z, (0.066, 0.024, jz1 - (2 * RING_Z - jz1) - 0.004), sw('mid'), (t, n, Z))
        for s in (-1, 1):
            zc = RING_Z + s * (jz0 + jz1 - 2 * RING_Z) / 2
            box(b, n * ((web_o - 0.022 + jaw_o) / 2) + Z * zc, (0.07, jaw_o - web_o + 0.022, jz1 - jz0), sw('mid'), (t, n, Z))
            # (the accent cap on the jaw's tip: ACC_P proud of the jaw's end and outer faces, 2 mm each side)
            z_in, z_out = jz0 - 0.008, jz1 + ACC_P             # (from the ring's side outwards, for s = +1)
            box(b, n * (jaw_o - 0.012 + ACC_P / 2) + Z * (RING_Z + s * ((z_in + z_out) / 2 - RING_Z)),
                (0.074, 0.024 + ACC_P, z_out - z_in), sw('accent'), (t, n, Z))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('HopDrive', tex, nrm, glow, spec=0.4, shininess=0.4)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(GLOW * 0.4), 1)     # (reads in the editor; FFW drives it)
    model = mulib.root('model')
    b = mulib.Builder(); g = mulib.Builder()
    body(b); side_details(b); crown(b, g); clamps(b); coils(g)
    tris = b.tris() + g.tris()
    mulib.mesh_object('HopDrive', b.bm, mat, model)
    mulib.mesh_object('warpCore', g.bm, mat, model)
    r = ring(); tris += r.tris()
    ring_ob = mulib.mesh_object('warpRing', r.bm, mat, model)
    ring_ob.location = (0, 0, RING_Z)
    ring_ob.rotation_euler = (math.pi / 2, 0, 0)          # local +Y (its axis) -> world +Z
    top = HUB[1] + 0.025
    print(f'Hop drive: {tris} triangles; {2 * (RING_R[1] + 0.006):.3f} m across the ring, {top:.3f} m tall.')
    # Colliders: the body (flange to crown) and the ring's disc.
    rv = FLANGE[0] / math.cos(HALF)
    pts = [corner(j, FLANGE[0], z) for j in range(N) for z in (-0.01, FLANGE[2])]
    pts += [corner(j, RIM[1], z) for j in range(N) for z in (RIM[2],)] + [Vector((0, 0, top))]
    mulib.hull_collider(model, pts)
    rr = RING_R[1] + 0.035
    mulib.hull_collider(model, [Vector((rr * math.cos(a), rr * math.sin(a), RING_Z + z)) for a in [2 * math.pi * k / 16 for k in range(16)]
                                for z in (-0.045, 0.045)], 'collider_ring')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        def glow_on(k):
            return lambda: bsdf.inputs['Emission Strength'].__setattr__('default_value', k)
        aim = (0, 0, 0.27)
        mulib.render_previews(o['preview'], [
            ('hopdrive-off.png', (1.7, -1.6, 1.4), glow_on(0), aim),
            ('hopdrive-on.png', (1.7, -1.6, 1.4), glow_on(2.5), aim),
            ('hopdrive-side.png', (2.3, 0.4, 0.45), glow_on(2.5), aim),
            ('hopdrive-bay.png', (0.3, 2.2, 0.7), glow_on(2.5), aim),
            ('hopdrive-top.png', (0.5, -0.7, 2.3), glow_on(2.5), (0, 0, 0.4)),
        ])


main()
