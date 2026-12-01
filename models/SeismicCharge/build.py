"""Seismic Charge: after Star Wars' Void-7 seismic charge: a barrel-shaped canister (0.7 m long, 0.38 m across: built at 1.4 m, then halved) with a
bulging, ribbed middle in dark gunmetal-bronze, collar bands, and at each end a ring of glowing amber slots (louvre ribs
over a glowing core) round a recessed end face; on its underside a node that crackles with blue arcs once armed
(ModuleFFWArcs; the amber glow brightens: ModuleFFWArmGlow).

Run with tools/model.py SeismicCharge. Axes (Blender): +Y forward, +Z up (the rail). Texture (2048 x 2048): v 0-0.5 the
body (u along it, v round it from the top), v 0.5-0.75 the end faces (a square at the left), v 0.75-1 swatches.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
import bmesh
from mathutils import Vector, Matrix

import mulib
from mulib import P, revolve, cap, box, tube

SCALE = 0.5                      # (everything below is at full size; the finished mesh is scaled by this)
Y_END = 0.7
R_MID, R_SIDE, R_SLOT_IN, R_SLOT_OUT = 0.38, 0.34, 0.29, 0.33
Y_COLLAR = (0.43, 0.47)          # a collar band either side of the middle
Y_SLOTS = (0.49, 0.67)           # the slotted rings
SLOTS = 18
Y_TEX0, L_TEX = -0.75, 1.5
SEG = 54
SW = {'bronze': 0, 'dark': 1, 'amber': 2, 'metal': 3, 'edge': 4}
BRONZE = np.array([0.27, 0.23, 0.19]); DARK = np.array([0.12, 0.11, 0.1]); AMBER = np.array([1.0, 0.58, 0.18])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))
def face_uv(x, z): return (0.01 + 0.115 * (x + 1) / 2, 0.51 + 0.23 * (z + 1) / 2)       # (x, z in -1..1 on an end face)


def mid_r(y):
    return R_SIDE + (R_MID - R_SIDE) * math.cos(math.pi / 2 * y / Y_COLLAR[0])


def texture(out):
    N = 2048
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32); em = np.zeros((N, N, 3), np.float32)
    px_v = 0.47 * N / (2 * math.pi * R_MID)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    body = alb[:1024]; bh = hg[:1024]
    body[:] = BRONZE * (0.85 + 0.3 * mulib.value_noise(1024, N, 24, 31))[..., None]; gl[:1024] = 0.55
    # The middle: long ribs round it (grooves every 10 degrees), a few panel joints across.
    v = (np.arange(1024)[:, None] / N - 0.01) / 0.47 * 2 * math.pi
    rib = (np.cos(v * 36) > 0.75)
    m0, m1 = col(-Y_COLLAR[0]), col(Y_COLLAR[0])
    bh[:, m0:m1][np.broadcast_to(rib, (1024, m1 - m0))] = -2.5
    body[:, m0:m1] *= np.where(rib, 0.6, 1.0)[..., None] if rib.ndim == 2 else 1
    for y in (-0.2, 0.2):
        c = col(y); bh[:, c - 1:c + 2] -= 2; body[:, c - 1:c + 2] *= 0.7
    for a, b in (Y_COLLAR, (-Y_COLLAR[1], -Y_COLLAR[0])): body[:, col(a):col(b)] = DARK
    # The end faces: concentric rings and a hub (rows 1024-1535, left square).
    s0, c0, n = 1024 + 20, 20, 235
    fy, fx = np.mgrid[0:n * 2, 0:n]
    x, z = (fx + 0.5) / n * 2 - 1, (fy + 0.5) / (n * 2) * 2 - 1
    r = np.sqrt(x * x + z * z)
    face = alb[s0:s0 + n * 2, c0:c0 + n]
    face[:] = DARK
    for r0, r1, c in ((0.95, 1.0, BRONZE * 1.3), (0.7, 0.76, BRONZE), (0.45, 0.5, BRONZE), (0.0, 0.28, BRONZE * 1.1)):
        face[(r >= r0) & (r < r1)] = c
    hg[s0:s0 + n * 2, c0:c0 + n] = np.where((r > 0.7) & (r < 0.76), 2, 0) + np.where((r > 0.45) & (r < 0.5), 2, 0)
    w = N // 8
    for name, c, g in (('bronze', BRONZE, 0.55), ('dark', DARK, 0.4), ('amber', AMBER * 0.6, 0.3), ('metal', (0.4, 0.38, 0.35), 0.6), ('edge', BRONZE * 1.5, 0.7)):
        k = SW[name]; alb[1536:, k * w:(k + 1) * w] = c; gl[1536:, k * w:(k + 1) * w] = g
    k = SW['amber']; em[1536:, k * w:(k + 1) * w] = AMBER
    main = mulib.save_png('SeismicCharge', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('SeismicCharge_NRM', mulib.normal_map(hg, 0.35), out, data=True)
    glow = mulib.save_png('SeismicCharge_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow


def end(b, s):
    """One end (s = +1 front, -1 back): the slotted ring, its rim, the recessed face and its hub."""
    def Y(y): return s * y
    def prof(points):           # (profiles are written for the front; mirrored for the back, reversed to keep facing)
        p = [(Y(y), r) for y, r in points]
        return p if s > 0 else p[::-1]
    u = lambda name: (lambda y, a: sw(name, a / 6.3, 0.5))
    # The glowing core under the slots, and the step out to the collar.
    revolve(b, prof([(Y_COLLAR[1], R_SLOT_IN), (Y_SLOTS[1] + 0.01, R_SLOT_IN)]), u('amber'), True, seg=SEG)
    revolve(b, prof([(Y_COLLAR[1], R_SIDE + 0.012), (Y_COLLAR[1], R_SLOT_IN)]) if s > 0 else [(Y(Y_COLLAR[1]), R_SLOT_IN), (Y(Y_COLLAR[1]), R_SIDE + 0.012)],
            u('dark'), False, seg=SEG)
    # The louvres: ribs round the ring with gaps between them where the core shows.
    for k in range(SLOTS):
        th = 2 * math.pi * (k + 0.5) / SLOTS
        out = Vector((math.cos(th), 0, math.sin(th))); side = Vector((-math.sin(th), 0, math.cos(th)))
        rmid = (R_SLOT_IN + R_SLOT_OUT) / 2
        box(b, Vector((0, Y((Y_SLOTS[0] + Y_SLOTS[1]) / 2), 0)) + out * rmid,
            (Y_SLOTS[1] - Y_SLOTS[0], 2 * math.pi * R_SLOT_OUT / SLOTS * 0.55, R_SLOT_OUT - R_SLOT_IN + 0.004), sw('bronze'), (Vector((0, 1, 0)), side, out))
    # The rim (a band at the slots' ends), then the lip in to the recessed face.
    revolve(b, prof([(Y_SLOTS[1], R_SLOT_OUT), (Y_END, R_SLOT_OUT)]), u('edge'), True, seg=SEG)
    revolve(b, prof([(Y_SLOTS[0] - 0.02, R_SLOT_OUT), (Y_SLOTS[0], R_SLOT_OUT)]), u('edge'), True, seg=SEG)
    lip = [(Y(Y_END), R_SLOT_OUT), (Y(Y_END), 0.27)] if s > 0 else [(Y(Y_END), 0.27), (Y(Y_END), R_SLOT_OUT)]
    revolve(b, lip, u('edge'), False, seg=SEG)
    wall = [(Y(Y_END), 0.27), (Y(Y_END - 0.05), 0.27)] if s > 0 else [(Y(Y_END - 0.05), 0.27), (Y(Y_END), 0.27)]
    revolve(b, wall, u('dark'), True, seg=SEG)                # (into the recess: faces in)
    ring = [b.v(P(Y(Y_END - 0.05), 0.27, 2 * math.pi * j / SEG)) for j in range(SEG)]
    c = b.v((0, Y(Y_END - 0.05), 0))
    fuv = lambda v: face_uv(v.co.x / 0.27, v.co.z / 0.27)
    for j in range(SEG):
        b.face([c, ring[j], ring[(j + 1) % SEG]], [fuv(c), fuv(ring[j]), fuv(ring[(j + 1) % SEG])], False, Vector((0, s, 0)))
    hub = revolve(b, prof([(Y_END - 0.05, 0.07), (Y_END - 0.015, 0.07)]), u('metal'), True, seg=24)
    cap(b, hub[-1] if s > 0 else hub[0], (0, Y(Y_END - 0.015), 0), sw('metal'), Vector((0, s, 0)))


def node(b):
    """The arc node on the underside: a base, a dome and three prongs."""
    base_z = -mid_r(0)
    def part():
        rings = revolve(b, [(0, 0.07), (0.03, 0.07), (0.03, 0.05), (0.055, 0.035), (0.07, 0.006)],
                        lambda y, a: sw('metal', a / 6.3, 0.5), True, seg=20)
        cap(b, rings[-1], (0, 0.072, 0), sw('metal'), Vector((0, 1, 0)))
    b.bm.verts.ensure_lookup_table(); n0 = len(b.bm.verts)
    part()
    b.bm.verts.ensure_lookup_table()
    turn = Matrix.Translation((0, 0, base_z + 0.01)) @ Matrix.Rotation(math.radians(-90), 4, 'X')     # (local +Y -> down)
    for v in b.bm.verts[n0:]: v.co = turn @ v.co
    for k in range(3):
        a = 2 * math.pi * k / 3
        root = Vector((0.04 * math.cos(a), 0.04 * math.sin(a), base_z - 0.03))
        tube(b, [root, root + Vector((0.025 * math.cos(a), 0.025 * math.sin(a), -0.06))], 0.006, sw('edge'), 6)


def build(b):
    ys = [-Y_COLLAR[0] + 2 * Y_COLLAR[0] * k / 16 for k in range(17)]
    revolve(b, [(y, mid_r(y)) for y in ys], body_uv, True, seg=SEG)
    for s in (1, -1):
        a, c = (Y_COLLAR[0], Y_COLLAR[1]) if s > 0 else (-Y_COLLAR[1], -Y_COLLAR[0])
        # The collar: a dark band from the middle's edge to the slotted ring.
        revolve(b, [(a, R_SIDE + 0.012), (c, R_SIDE + 0.012)], body_uv, True, seg=SEG)
        step = [(Y_COLLAR[0] * s, R_SIDE), (Y_COLLAR[0] * s, R_SIDE + 0.012)]
        revolve(b, step if s > 0 else step[::-1], lambda y, a_: sw('dark', a_ / 6.3, 0.5), False, seg=SEG)
        end(b, s)
    node(b)
    for y in (-0.28, 0.28): box(b, (0, y, mid_r(y) + 0.012), (0.08, 0.06, 0.04), sw('metal'))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('SeismicCharge', tex, nrm, glow, spec=0.6, shininess=0.45)
    model = mulib.root('model')
    b = mulib.Builder(); build(b)
    bmesh.ops.scale(b.bm, vec=(SCALE, SCALE, SCALE), verts=list(b.bm.verts))
    print(f'Seismic charge: {b.tris()} triangles.')
    mulib.mesh_object('SeismicCharge', b.bm, mat, model)
    # The arcs leap from here (its up, Blender's +Z: pointing down, away from the hull).
    mulib.empty('arcNode', model, (0, 0, (-mid_r(0) - 0.065) * SCALE), (math.radians(180), 0, 0))
    pts = [P(y, (mid_r(y) if abs(y) < Y_COLLAR[0] else R_SLOT_OUT) + 0.005, 2 * math.pi * j / 12) * SCALE for y in [-Y_END + k * 2 * Y_END / 10 for k in range(11)] for j in range(12)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        def g(k): return lambda: bsdf.inputs['Emission Strength'].__setattr__('default_value', k)
        mulib.render_previews(o['preview'], [(n, tuple(c * SCALE for c in at), f, tuple(c * SCALE for c in t)) for n, at, f, t in
                                             (('seismic-reference.png', (1.6, 1.9, 0.9), g(3), (0, 0, 0)),
                                              ('seismic-end.png', (0.4, 2.0, 0.3), g(3), (0, 0.5, 0)),
                                              ('seismic-under.png', (1.3, 0.6, -1.4), g(3), (0, 0, -0.2)))])


main()
