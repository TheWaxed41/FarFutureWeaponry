"""Point-Defense Laser Array: "one point-defense laser won't handle a missile swarm; how about 50 of 'em? With a little
duct tape...". A flat off-white emitter box carrying a 5 x 4 grid of magenta laser lenses on a dark face plate (two
5 x 2 modules, a wide band of silver duct tape wrapped round the box between them), a power box with four big cooling
fins on its back, on a simple swivel and hinge: a static base plate on the hull, a swivel drum with a two-arm fork,
and the box hung between the arms on trunnions.

BDArmory ModuleTurret / ModuleWeapon transforms:
- "yawTransform" (empty at the origin, identity, child of the model root): the swivel drum and the fork (mesh
  "swivel"). Turns about Blender +Z.
- "pitchTransform" (empty at (0, 0, PIVOT_Z) on the hinge axis, identity, child of yawTransform): the emitter box
  (mesh "emitterHead"). Turns about its local X; positive pitch lifts the face (+Y) up. Range -15 to +90 checked.
- 20 x "fireTransform" (empties, identity, children of pitchTransform, 6 cm in front of each lens). Blender names them
  fireTransform.001 ...; io_object_mu's strip_nnn drops the ".nnn" on export, so all 20 are "fireTransform" in the .mu.
- "lenses" (empty at the pivot, child of pitchTransform): the 20 lens discs (mesh "lensGlass"), the glow group for
  ModuleFFWStateGlow (suggested colour magenta (255, 60, 220)).

Run with tools/model.py PointDefenseLaser. Writes model.mu, PointDefenseLaser.png (+_NRM, _Emissive).

Axes (Blender): the part stands out of the hull along +Z (it attaches by its base, at the origin); forward is +Y.
Texture (1024 x 1024): u 0-0.25, v 0.75-1 the lens (painted disc: magenta, bright centre, dark edge; glows in the
emissive map); u 0.25-1, v 0.75-1 the box's top panel (off-white, the BOBRIGH stencil); v 0-0.25 swatches in eight
columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box

# Sizes (m). The mount in the model's frame (Z up); the head in the pitch frame (origin on the hinge axis).
BASE_R, BASE_H = 0.52, 0.06            # the static base plate
DRUM_R, DRUM_TOP = 0.36, 0.22          # the swivel drum
BAR_X, BAR_D, BAR_Z0, BAR_Z1 = 0.76, 0.3, 0.2, 0.34   # the fork's crossbar (half length, depth, bottom, top)
ARM_X0, ARM_X1, ARM_D = 0.69, 0.77, 0.32               # the fork's arms (inner, outer face, depth)
HUB_R, HUB_X1 = 0.12, 0.80             # the trunnion hubs on the arms' outsides
PIVOT_Z = 1.0                          # the hinge axis
BOX_X, BOX_Y0, BOX_Y1, BOX_Z, BOX_C = 0.645, -0.2, 0.2, 0.56, 0.045   # the emitter box (half width, back, front, half height, chamfer)
PLATE_X, PLATE_Z, PLATE_Y1 = 0.615, 0.535, 0.23        # the dark face plate (proud of the box front)
COLS = [-0.49, -0.245, 0.0, 0.245, 0.49]
ROWS = [-0.4, -0.15, 0.15, 0.4]        # two 5 x 2 modules, the tape between them
CUP_R, LENS_R, CUP_Y1, LENS_Y = 0.1, 0.084, 0.28, 0.255  # cup bezel (outer r, lens r, lip, lens face)
FIRE_Y = 0.34                          # fireTransforms: 6 cm in front of the cups' lips
PBOX_X, PBOX_Y0, PBOX_Z = 0.42, -0.36, 0.36             # the power box on the back
FIN_X, FIN_T, FIN_Y0, FIN_Z = (-0.3, -0.1, 0.1, 0.3), 0.05, -0.48, 0.3   # cooling fins (x, thickness, back edge, half height)
TAPE_W, TAPE_T = 0.08, 0.012           # the duct tape band (z +- TAPE_W/2), its thickness
PITCH_MIN, PITCH_MAX = -15, 90
SW = {'white': 0, 'light': 1, 'face': 2, 'base': 3, 'tape': 4, 'metal': 5, 'black': 6, 'cup': 7}
WHITE = np.array([0.8, 0.8, 0.76]); LIGHT = np.array([0.66, 0.67, 0.66]); FACE = np.array([0.1, 0.1, 0.11])
BASE = np.array([0.3, 0.31, 0.31]); TAPE = np.array([0.62, 0.63, 0.65]); CUP = np.array([0.2, 0.2, 0.22])
GLOW = np.array([255, 60, 220]) / 255


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5 + 0.45 * math.sin(4 * y))   # (UVs that vary both ways: sound tangents)
def flat(name):
    """A prism uvf: the swatch, with UVs projected along the face so they vary both ways (sound tangents)."""
    def f(p, n):
        a = max(range(3), key=lambda i: abs(n[i])); i, j = [k for k in range(3) if k != a]
        return sw(name, 0.5 + 0.4 * math.sin(2 * p[i]), 0.5 + 0.4 * math.sin(2 * p[j]))
    return f
def lens_uv(dx, dz): return (0.125 + dx / LENS_R * 0.11, 0.875 + dz / LENS_R * 0.11)
def top_uv(x, y): return (0.255 + 0.74 * (x + BOX_X) / (2 * BOX_X), 0.755 + 0.24 * (y - BOX_Y0) / (BOX_Y1 - BOX_Y0))

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 40, 11)
    # The lens: magenta glass, a hot pale centre, darker towards the edge, a dark rim; glows (white: the module tints it).
    ln = (u < 0.25) & (v >= 0.75)
    lx = (u - 0.125) / 0.11; lz = (v - 0.875) / 0.11
    lr = np.hypot(lx, lz)
    hot = np.clip(1 - lr / 0.3, 0, 1) ** 2
    edge = np.clip((lr - 0.3) / 0.6, 0, 1)
    col = GLOW * (1 - 0.55 * edge[..., None]) + (np.array([1, 0.6, 0.95]) - GLOW) * hot[..., None]
    col[lr > 0.9] = (0.06, 0.05, 0.06)
    alb[ln] = col[ln]; gl[ln] = 0.95
    e = np.clip(1.0 - 0.45 * edge, 0, 1)[..., None] * np.ones(3)
    e[lr > 0.9] = 0
    em[ln] = e[ln]
    # The top panel: off-white, a light-grey border, the BOBRIGH stencil (upright seen from the front).
    tp = (u >= 0.25) & (v >= 0.75)
    alb[tp] = (WHITE * (0.95 + 0.07 * grain[..., None]))[tp]; gl[tp] = 0.35
    brd = tp & ((u < 0.27) | (u > 0.98) | (v < 0.77) | (v > 0.98))
    alb[brd] = LIGHT
    px_m = 0.74 * N / (2 * BOX_X)                     # pixels per metre along x (and about the same along y)
    py_m = 0.24 * N / (BOX_Y1 - BOX_Y0)               # pixels per metre along y
    cell = 0.025                                      # one font pixel (m)
    text = 'BOBRIGH'
    w = (len(text) * 6 - 1) * cell * px_m
    mulib.stencil(alb, text, 0.625 * N - w / 2, 0.875 * N, cell * px_m, cell * py_m, (0.16, 0.17, 0.18), flip=True)
    # Swatches (v 0-0.25).
    sw_w = N // 8
    for nm, c, g in (('white', WHITE, 0.35), ('light', LIGHT, 0.4), ('face', FACE, 0.5), ('base', BASE, 0.4),
                     ('tape', TAPE, 0.75), ('metal', (0.45, 0.46, 0.47), 0.6), ('black', (0.025, 0.025, 0.028), 0.1),
                     ('cup', CUP, 0.5)):
        k = SW[nm]
        alb[:N // 4, k * sw_w:(k + 1) * sw_w] = np.array(c) * (0.95 + 0.08 * grain[:N // 4, k * sw_w:(k + 1) * sw_w, None])
        gl[:N // 4, k * sw_w:(k + 1) * sw_w] = g
    # Duct tape: crinkled (in the normal map).
    tape = (v < 0.25) & (u >= SW['tape'] / 8) & (u < (SW['tape'] + 1) / 8)
    cr = mulib.value_noise(N, N, 90, 5)
    hg[tape] = (cr[tape] - 0.5) * 5
    alb[tape] *= (0.9 + 0.2 * cr[tape])[:, None]
    main = mulib.save_png('PointDefenseLaser', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('PointDefenseLaser_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('PointDefenseLaser_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry helpers

def upright(bm):
    """Turn geometry built round the Y axis (revolve's) to stand along +Z: y becomes z, z becomes -y."""
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def merge(b, other, mat=None):
    """Copy another builder's mesh (with UVs) into b, transformed by mat first (a mirroring mat flips the faces back)."""
    if mat is not None:
        bmesh.ops.transform(other.bm, matrix=mat, verts=list(other.bm.verts))
        if mat.to_3x3().determinant() < 0: bmesh.ops.reverse_faces(other.bm, faces=list(other.bm.faces))
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def cylinder(b, y0, y1, r, uv, seg=16, cx=0.0, cz=0.0, uv_cap=None):
    """A closed cylinder along Y."""
    rings = revolve(b, [(y0, r), (y1, r)], lambda y, a: uv, False, cx, cz, seg)
    cap(b, rings[0], (cx, y0, cz), uv_cap or uv, Vector((0, -1, 0)))
    cap(b, rings[-1], (cx, y1, cz), uv_cap or uv, Vector((0, 1, 0)))


def prism(b, poly, x0, x1, uvf):
    """A solid: the convex polygon [(y, z)] extruded along x from x0 to x1; uvf(point, normal) gives each corner's UV."""
    n = len(poly)
    cy = sum(p[0] for p in poly) / n; cz = sum(p[1] for p in poly) / n
    for x, s in ((x0, -1), (x1, 1)):
        nv = Vector((s, 0, 0))
        c = Vector((x, cy, cz)); ring = [Vector((x, y, z)) for y, z in poly]
        for j in range(n):
            q = [c, ring[j], ring[(j + 1) % n]]
            b.face([b.v(p) for p in q], [uvf(p, nv) for p in q], False, nv)
    for j in range(n):
        (ya, za), (yb, zb) = poly[j], poly[(j + 1) % n]
        nv = Vector((0, (ya + yb) / 2 - cy, (za + zb) / 2 - cz)).normalized()
        q = [Vector((x0, ya, za)), Vector((x0, yb, zb)), Vector((x1, yb, zb)), Vector((x1, ya, za))]
        b.face([b.v(p) for p in q], [uvf(p, nv) for p in q], False, nv)


def chamfered(y0, y1, z0, z1, c):
    return [(y0 + c, z0), (y1 - c, z0), (y1, z0 + c), (y1, z1 - c), (y1 - c, z1), (y0 + c, z1), (y0, z1 - c), (y0, z0 + c)]


def disc(b, cx, cz, y, r, seg, uvf):
    """A flat disc facing +Y at y, centred on (cx, cz); uvf(dx, dz) gives each point's UV."""
    centre = b.v(Vector((cx, y, cz)))
    pts = [(r * math.cos(2 * math.pi * j / seg), r * math.sin(2 * math.pi * j / seg)) for j in range(seg)]
    ring = [b.v(Vector((cx + dx, y, cz + dz))) for dx, dz in pts]
    for j in range(seg):
        j2 = (j + 1) % seg
        b.face([centre, ring[j], ring[j2]], [uvf(0, 0), uvf(*pts[j]), uvf(*pts[j2])], False, Vector((0, 1, 0)))

# ---------------------------------------------------------------- the static base, the swivel (yawTransform)

def base():
    b = mulib.Builder()
    prof = [(-0.01, BASE_R), (BASE_H * 0.6, BASE_R), (BASE_H, BASE_R - 0.04), (BASE_H, 0.0001)]
    rings = revolve(b, prof, sw_any('base'), False, 0, 0, 40)
    cap(b, rings[0], (0, -0.01, 0), sw('base'), Vector((0, -1, 0)))
    # Eight chunky bolts round the rim.
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        box(b, ((BASE_R - 0.075) * math.cos(a), BASE_H + 0.012, (BASE_R - 0.075) * math.sin(a)), (0.06, 0.03, 0.06), sw('metal'))
    upright(b.bm)
    return b


def swivel():
    """The drum and the fork, in the yaw frame (origin at the base, Z up)."""
    b = mulib.Builder()
    t = mulib.Builder()
    prof = [(BASE_H - 0.005, DRUM_R), (DRUM_TOP - 0.03, DRUM_R), (DRUM_TOP, DRUM_R - 0.03), (DRUM_TOP, 0.0001)]
    revolve(t, prof, sw_any('light'), False, 0, 0, 40)
    # A darker band round the drum's foot (the bearing).
    revolve(t, [(BASE_H - 0.005, DRUM_R + 0.025), (BASE_H + 0.05, DRUM_R + 0.025), (BASE_H + 0.05, DRUM_R - 0.01)],
            sw_any('base'), False, 0, 0, 40)
    upright(t.bm)
    merge(b, t)
    # The crossbar on the drum, out to the arms.
    prism(b, chamfered(-BAR_D / 2, BAR_D / 2, BAR_Z0, BAR_Z1, 0.04), -BAR_X, BAR_X, flat('white'))
    # The arms: from the crossbar up to a round top round the hinge axis.
    h = ARM_D / 2
    poly = [(-h, BAR_Z0 + 0.01), (h, BAR_Z0 + 0.01)] + [(h * math.cos(math.pi * k / 10), PIVOT_Z + h * math.sin(math.pi * k / 10)) for k in range(11)]
    for s in (-1, 1):
        x0, x1 = (ARM_X0, ARM_X1) if s > 0 else (-ARM_X1, -ARM_X0)
        prism(b, poly, x0, x1, flat('white'))
        # The trunnion hub on the arm's outside, with a cap.
        hb = mulib.Builder()
        cylinder(hb, ARM_X1 - 0.01, HUB_X1, HUB_R, sw('light'), 24)
        cylinder(hb, HUB_X1, HUB_X1 + 0.02, 0.07, sw('metal'), 16)
        mat = Matrix.Translation((0, 0, PIVOT_Z)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z')
        if s < 0: mat = Matrix.Scale(-1, 4, (1, 0, 0)) @ mat
        merge(b, hb, mat)
    return b

# ---------------------------------------------------------------- the emitter head (pitchTransform)

def head():
    """The box, face plate, cups, power box, fins, tape, trunnion stubs (pitch frame: origin on the hinge axis)."""
    b = mulib.Builder()
    def box_uv(p, n):
        if n.z > 0.9: return top_uv(p.x, p.y)
        return flat('white')(p, n)
    prism(b, chamfered(BOX_Y0, BOX_Y1, -BOX_Z, BOX_Z, BOX_C), -BOX_X, BOX_X, box_uv)
    # The dark face plate.
    prism(b, [(BOX_Y1 - 0.01, -PLATE_Z), (PLATE_Y1, -PLATE_Z), (PLATE_Y1, PLATE_Z), (BOX_Y1 - 0.01, PLATE_Z)],
          -PLATE_X, PLATE_X, flat('face'))
    # The cups (bezels) round the lenses: out from the plate, a lip, the inner wall down to the lens.
    for x in COLS:
        for z in ROWS:
            revolve(b, [(PLATE_Y1 - 0.005, CUP_R), (CUP_Y1, CUP_R), (CUP_Y1, LENS_R), (LENS_Y - 0.001, LENS_R)],
                    sw_any('cup'), False, x, z, 20)
    # The power box on the back and its fins.
    prism(b, chamfered(PBOX_Y0, BOX_Y0 + 0.01, -PBOX_Z, PBOX_Z, 0.03), -PBOX_X, PBOX_X, flat('light'))
    for x in FIN_X:
        prism(b, chamfered(FIN_Y0, PBOX_Y0 + 0.01, -FIN_Z, FIN_Z, 0.04), x - FIN_T / 2, x + FIN_T / 2, flat('light'))
    # The duct tape: one wide band wrapped round the box between the two modules (over the plate, round the sides,
    # in to the power box and round it).
    tz = TAPE_W / 2; t = TAPE_T
    tape = lambda p, n: sw('tape', 0.5 + 0.45 * math.sin(1.2 * (p.x + p.y)), (p.z + tz) / TAPE_W)
    def slab(lo, hi): prism(b, [(lo[1], -tz), (hi[1], -tz), (hi[1], tz), (lo[1], tz)], lo[0], hi[0], tape)
    slab((-BOX_X - t, PLATE_Y1), (BOX_X + t, PLATE_Y1 + t))                    # over the face plate
    for s in (-1, 1):
        xo = (BOX_X, BOX_X + t) if s > 0 else (-BOX_X - t, -BOX_X)
        slab((xo[0], BOX_Y0 - t), (xo[1], PLATE_Y1 + t))                         # the box's sides
        xb = (PBOX_X, BOX_X + t) if s > 0 else (-BOX_X - t, -PBOX_X)
        slab((xb[0], BOX_Y0 - t), (xb[1], BOX_Y0))                               # the box's back
        xp = (PBOX_X, PBOX_X + t) if s > 0 else (-PBOX_X - t, -PBOX_X)
        slab((xp[0], PBOX_Y0 - t), (xp[1], BOX_Y0))                              # the power box's sides
    slab((-PBOX_X - t, PBOX_Y0 - t), (PBOX_X + t, PBOX_Y0))                    # the power box's back
    # The trunnion stubs out to the arms (over the tape).
    for s in (-1, 1):
        st = mulib.Builder()
        cylinder(st, BOX_X - 0.02, ARM_X0 + 0.005, 0.085, sw('metal'), 20)
        cylinder(st, BOX_X - 0.025, BOX_X + 0.03, 0.12, sw('light'), 24)     # (its inner cap clear of the stub's)
        mat = Matrix.Rotation(-math.pi / 2, 4, 'Z')
        if s < 0: mat = Matrix.Scale(-1, 4, (1, 0, 0)) @ mat
        merge(b, st, mat)
    return b


def lenses():
    b = mulib.Builder()
    for x in COLS:
        for z in ROWS:
            disc(b, x, z, LENS_Y, LENS_R, 20, lens_uv)
    return b


def clearance(pts):
    """The least gap between the head (inside the fork) and the crossbar over the pitch range, and where."""
    worst = (9, None)
    for deg in range(PITCH_MIN, PITCH_MAX + 1):
        a = math.radians(deg); c, s = math.cos(a), math.sin(a)
        zmin = min(PIVOT_Z + p.y * s + p.z * c for p in pts if abs(p.x) < ARM_X0 + 0.001)
        if zmin - BAR_Z1 < worst[0]: worst = (zmin - BAR_Z1, deg)
    return worst


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('PointDefenseLaser', tex, nrm, glow, spec=0.4, shininess=0.45)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(GLOW * 0.4), 1)
    model = mulib.root('model')
    bs = base(); tris = bs.tris()
    mulib.mesh_object('base', bs.bm, mat, model)
    yaw = mulib.empty('yawTransform', model, (0, 0, 0))
    sv = swivel(); tris += sv.tris()
    mulib.mesh_object('swivel', sv.bm, mat, yaw)
    pitch = mulib.empty('pitchTransform', yaw, (0, 0, PIVOT_Z))
    hd = head(); tris += hd.tris()
    pts = [v.co.copy() for v in hd.bm.verts]
    xmax_head = max(abs(p.x) for p in pts if math.hypot(p.y, p.z) > 0.125)     # (outside the stubs)
    mulib.mesh_object('emitterHead', hd.bm, mat, pitch)
    glow_grp = mulib.empty('lenses', pitch, (0, 0, 0))
    ln = lenses(); tris += ln.tris()
    mulib.mesh_object('lensGlass', ln.bm, mat, glow_grp)
    for x in COLS:
        for z in ROWS:
            mulib.empty('fireTransform', pitch, (x, FIRE_Y, z))
    gap, at = clearance(pts)
    top = PIVOT_Z + BOX_Z
    print(f'Point-defense laser: {tris} triangles; {2 * HUB_X1 + 0.04:.2f} m wide (box {2 * BOX_X:.2f}), '
          f'{top:.2f} m tall at rest, {FIN_Y0 - TAPE_T:.2f} to {FIRE_Y:.2f} m deep; head out to |x| {xmax_head:.3f} '
          f'(arms from {ARM_X0}); least gap to the crossbar over pitch {PITCH_MIN}..{PITCH_MAX}: {gap * 100:.1f} cm at {at} deg.')
    # Colliders: the base and drum (static), the fork (turns), the head (tilts).
    mulib.hull_collider(model, [Vector((r * math.cos(a), r * math.sin(a), z)) for a in [2 * math.pi * k / 16 for k in range(16)]
                                for r, z in ((BASE_R, 0), (BASE_R, BASE_H), (DRUM_R, DRUM_TOP))])
    mulib.box_collider(yaw, (-BAR_X, -BAR_D / 2, BAR_Z0), (BAR_X, BAR_D / 2, BAR_Z1), 'forkCollider')
    for s in (-1, 1):
        mulib.box_collider(yaw, (min(s * ARM_X0, s * HUB_X1), -ARM_D / 2, BAR_Z1), (max(s * ARM_X0, s * HUB_X1), ARM_D / 2, PIVOT_Z + ARM_D / 2), 'armCollider')
    mulib.box_collider(pitch, (-BOX_X, FIN_Y0, -BOX_Z), (BOX_X, CUP_Y1, BOX_Z), 'headCollider')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*GLOW, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def pose(yaw_deg, pitch_deg, g):
            def f():
                yaw.rotation_euler = (0, 0, math.radians(yaw_deg))
                pitch.rotation_euler = (math.radians(pitch_deg), 0, 0)
                bsdf.inputs['Emission Strength'].default_value = g
            return f
        aim = (0, 0, 0.8)
        mulib.render_previews(o['preview'], [
            ('pdl-rest.png', (3.2, 4.6, 2.2), pose(0, 0, 1.2), aim),
            ('pdl-pitch60.png', (3.2, 4.6, 2.2), pose(0, 60, 1.2), aim),
            ('pdl-front.png', (0.3, 5.5, 1.1), pose(0, 0, 1.2), aim),
            ('pdl-back.png', (-3.4, -4.4, 2.4), pose(0, 0, 0), aim),
            ('pdl-side-pitch90.png', (5.5, 0.3, 1.0), pose(0, 90, 1.2), aim),
            ('pdl-side-pitch-15.png', (5.5, 0.3, 1.0), pose(0, -15, 1.2), aim),
        ])


main()
