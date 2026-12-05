"""Optical Tracking Camera, after Raytheon's MTS-B (the MQ-9 Reaper's sensor ball): a grey ball on a short yoke under a
round radial mount. The ball's face is a flat dark window panel with one big lens, two medium lenses and a small laser
rangefinder. Built as BDArmory's FLIR ball is, so its targeting camera (ModuleTargetingCamera, in colour) can drive
it: "camPivot" (the yoke: the camera's eyeHolderTransform) turns round the mount's axis; "camGimbal" (static, at the
ball's centre, its forward out of the hull: the camera's gimbal reference) holds "camTransform" (the ball: the
camera's cameraTransform), which looks where the camera looks. Without the camera window open, ModuleFFWSensor turns
the same two to follow the target.

Run with tools/model.py OpticalCamera. Writes model.mu, OpticalCamera.png (+_NRM).

Axes (Blender): the part stands out of the hull along +Z (it attaches by its base, at the origin). The ball's mesh
looks along its own +Y (Unity's forward), and at rest straight out of the hull. Texture (1024 x 1024): u 0-0.5, v 0.5-1 the window panel (painted, the face disc mapped onto it);
u 0.5-1, v 0.5-1 a lens (painted, each lens's glass mapped onto it); v 0-0.25 swatches in eight columns (see SW).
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
BASE_R, BASE_H = 0.13, 0.03            # the mount plate on the hull
NECK_R, NECK_H = 0.065, 0.05           # the stem down to the yoke
HOUSE_R, HOUSE_H = 0.105, 0.05         # the yoke's turning housing
BALL_R = 0.15
BALL_Z = BASE_H + NECK_H + HOUSE_H + BALL_R + 0.012     # the ball's centre
ARM_X = BALL_R + 0.022                 # the yoke arms (either side of the ball)
FACE_Y = 0.105                         # the flat face's plane (from the ball's centre)
FACE_R = math.sqrt(BALL_R ** 2 - FACE_Y ** 2)
WIN_R = FACE_R - 0.014                 # the window inside its rim, a little sunk
# The lenses on the face: (x, z) from the ball's centre, radius.
LENSES = [((-0.028, 0.004), 0.044), ((0.047, 0.03), 0.022), ((0.047, -0.026), 0.022)]
RANGEFINDER = ((-0.022, -0.068), 0.011)          # (painted only: too small to model)
SEG = 28
SW = {'grey': 0, 'dark': 1, 'mount': 2, 'rim': 3, 'black': 4, 'bolt': 5}
GREY = np.array([0.52, 0.54, 0.56]); DARK = np.array([0.16, 0.17, 0.18]); MOUNT = np.array([0.42, 0.43, 0.45])


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)


# The window (painted) is a square texture area u 0-0.5, v 0.5-1: the face disc's (x, z) map onto it.
def win_uv(x, z): return (0.25 + x / WIN_R * 0.245, 0.75 + z / WIN_R * 0.245)
def lens_uv(dx, dz, r): return (0.75 + dx / r * 0.245, 0.75 + dz / r * 0.245)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    # (row = v * N, as the other models' textures)
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    # The window panel: dark blue-grey glass, a faint frame, the rangefinder's small port.
    win = (u < 0.5) & (v >= 0.5)
    wx = (u - 0.25) / 0.245 * WIN_R; wz = (v - 0.75) / 0.245 * WIN_R
    alb[win] = (0.09, 0.1, 0.12); gl[win] = 0.9
    rr = np.hypot(wx, wz)
    ring = win & (rr > WIN_R * 0.93)
    alb[ring] = (0.2, 0.21, 0.22)
    (rx, rz), rrad = RANGEFINDER
    d = np.hypot(wx - rx, wz - rz)
    alb[win & (d < rrad * 1.5)] = (0.25, 0.26, 0.27)
    alb[win & (d < rrad)] = (0.12, 0.02, 0.03)          # (a dark red laser window)
    # Screws round the window.
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        d = np.hypot(wx - WIN_R * 0.965 * math.cos(a), wz - WIN_R * 0.965 * math.sin(a))
        alb[win & (d < 0.0035)] = (0.45, 0.46, 0.47)
    # A lens: black glass with a blue-violet coating sheen and a highlight, inner rings.
    lens = (u >= 0.5) & (v >= 0.5)
    lx = (u - 0.75) / 0.245; lz = (v - 0.75) / 0.245
    lr = np.hypot(lx, lz)
    sheen = np.clip(1 - np.hypot(lx + 0.35, lz - 0.35) / 0.6, 0, 1)
    col = np.stack([0.03 + 0.18 * sheen, 0.03 + 0.1 * sheen, 0.06 + 0.3 * sheen], -1)
    col[lr > 0.82] = (0.06, 0.06, 0.07)
    col[(lr > 0.55) & (lr < 0.6)] = (0.12, 0.12, 0.16)
    col[np.hypot(lx + 0.3, lz - 0.32) < 0.1] = (0.85, 0.88, 0.95)          # the highlight
    alb[lens] = col[lens]; gl[lens] = 0.95
    # Swatches (v 0-0.25).
    w = N // 8
    noise = mulib.value_noise(N, N, 40, 13)
    for nm, c, g in (('grey', GREY, 0.45), ('dark', DARK, 0.5), ('mount', MOUNT, 0.4), ('rim', (0.26, 0.27, 0.28), 0.55),
                     ('black', (0.05, 0.05, 0.055), 0.6), ('bolt', (0.6, 0.6, 0.62), 0.6)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.95 + 0.08 * noise[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    hg[win] = 0; hg[ring] = 1.5
    main = mulib.save_png('OpticalCamera', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('OpticalCamera_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    return main, nrm

# ---------------------------------------------------------------- geometry

def upright(bm):
    """Turn geometry built round the Y axis (revolve's) to stand along +Z: y becomes z, z becomes -y."""
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def mount():
    """The plate on the hull and the stem (static), built along Y and turned upright."""
    b = mulib.Builder()
    prof = [(0.0, BASE_R), (BASE_H * 0.6, BASE_R), (BASE_H, BASE_R - 0.012), (BASE_H, NECK_R), (BASE_H + NECK_H, NECK_R)]
    rings = revolve(b, prof, sw_any('mount'), False, 0, 0, SEG)
    cap(b, rings[-1], (0, BASE_H + NECK_H, 0), sw('mount'), Vector((0, 1, 0)))
    cap(b, rings[0], (0, 0, 0), sw('dark'), Vector((0, -1, 0)))
    # Bolts round the plate.
    for k in range(6):
        a = 2 * math.pi * (k + 0.5) / 6
        box(b, ((BASE_R - 0.025) * math.cos(a), BASE_H - 0.002, (BASE_R - 0.025) * math.sin(a)), (0.016, 0.012, 0.016), sw('bolt'))
    upright(b.bm)
    return b


def yoke():
    """What turns: the housing under the stem and two arms down either side of the ball (pivot frame: origin at the base)."""
    b = mulib.Builder()
    z0 = BASE_H + NECK_H
    prof = [(z0 - 0.004, NECK_R + 0.006), (z0, HOUSE_R), (z0 + HOUSE_H, HOUSE_R), (z0 + HOUSE_H + 0.01, HOUSE_R - 0.03)]
    rings = revolve(b, prof, sw_any('grey'), False, 0, 0, SEG)
    cap(b, rings[0], (0, z0 - 0.004, 0), sw('dark'), Vector((0, -1, 0)))
    cap(b, rings[-1], (0, z0 + HOUSE_H + 0.01, 0), sw('dark'), Vector((0, 1, 0)))
    upright(b.bm)
    # The arms: across the housing's end, then out past the ball's centre either side of it (already upright).
    top = z0 + HOUSE_H
    for s in (-1, 1):
        box(b, (s * (ARM_X - 0.05), 0, top + 0.004), (0.12, 0.075, 0.03), sw('grey'))
        box(b, (s * ARM_X, 0, (top + BALL_Z + 0.03) / 2), (0.03, 0.075, BALL_Z + 0.03 - top), sw('grey'))
        # The trunnion hub the ball turns on.
        hb = mulib.Builder()
        hr = revolve(hb, [(ARM_X - 0.02, 0.038), (ARM_X + 0.022, 0.038)], sw_any('dark'), False, 0, 0, 16)
        cap(hb, hr[0], (0, ARM_X - 0.02, 0), sw('dark'), Vector((0, -1, 0)))
        cap(hb, hr[-1], (0, ARM_X + 0.022, 0), sw('dark'), Vector((0, 1, 0)))
        bmesh.ops.rotate(hb.bm, verts=list(hb.bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(-math.pi / 2, 3, 'Z'))
        if s < 0: bmesh.ops.scale(hb.bm, verts=list(hb.bm.verts), vec=(-1, 1, 1)); bmesh.ops.reverse_faces(hb.bm, faces=list(hb.bm.faces))
        bmesh.ops.translate(hb.bm, verts=list(hb.bm.verts), vec=(0, 0, BALL_Z))
        merge(b, hb)
    return b


def merge(b, other):
    """Copy another builder's mesh (with UVs) into b."""
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def ball():
    """The ball (tilt frame: origin at its centre, looking along +Y): grey, cut flat at the front for the window."""
    b = mulib.Builder()
    # The sphere from the back pole to the face's rim, then the rim stepping in and down to the sunk window.
    prof = [(-BALL_R * math.cos(math.pi * k / 16), BALL_R * math.sin(math.pi * k / 16)) for k in range(1, 17)]
    prof = [p for p in prof if p[0] < FACE_Y - 0.002] + [(FACE_Y, FACE_R)]
    rings = revolve(b, prof, sw_any('grey'), True, 0, 0, SEG)
    cap(b, rings[0], (0, -BALL_R, 0), sw('grey'), Vector((0, -1, 0)))
    revolve(b, [(FACE_Y, FACE_R), (FACE_Y, WIN_R), (FACE_Y - 0.006, WIN_R)], sw_any('rim'), False, 0, 0, SEG)
    # The window: a flat disc, its UVs mapping the painted panel.
    disc(b, (0, 0), FACE_Y - 0.006, WIN_R, SEG, win_uv)
    # The lenses: a black barrel standing a little proud, the glass a little sunk in it.
    for (x, z), r in LENSES:
        yb = FACE_Y - 0.006
        revolve(b, [(yb, r + 0.007), (yb + 0.014, r + 0.007), (yb + 0.014, r), (yb + 0.008, r)], sw_any('black'), False, x, z, 20)
        disc(b, (x, z), yb + 0.008, r, 20, lambda px, pz, x=x, z=z, r=r: lens_uv(px - x, pz - z, r))
    return b


def disc(b, c, y, r, seg, uvf):
    """A flat disc facing +Y at height y, centred on (x, z) = c; uvf(x, z) gives each point's UV."""
    cx, cz = c
    centre = b.v(Vector((cx, y, cz)))
    ring = [b.v(Vector((cx + r * math.cos(2 * math.pi * j / seg), y, cz + r * math.sin(2 * math.pi * j / seg)))) for j in range(seg)]
    for j in range(seg):
        j2 = (j + 1) % seg
        b.face([centre, ring[j], ring[j2]], [uvf(cx, cz), uvf(ring[j].co.x, ring[j].co.z), uvf(ring[j2].co.x, ring[j2].co.z)],
               False, Vector((0, 1, 0)))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm = texture(out)
    mat = mulib.ksp_material('OpticalCamera', tex, nrm, None, spec=0.5, shininess=0.5)
    model = mulib.root('model')
    m = mount(); tris = m.tris()
    mulib.mesh_object('mount', m.bm, mat, model)
    pivot = mulib.empty('camPivot', model, (0, 0, 0))
    y = yoke(); tris += y.tris()
    mulib.mesh_object('yoke', y.bm, mat, pivot)
    gimbal = mulib.empty('camGimbal', model, (0, 0, BALL_Z), (math.radians(90), 0, 0))    # (its +Y, Unity's forward, along +Z)
    aim = mulib.empty('camTransform', gimbal, (0, 0, 0))
    bl = ball(); tris += bl.tris()
    mulib.mesh_object('ball', bl.bm, mat, aim)
    print(f'Optical camera: {tris} triangles; {BALL_Z + BALL_R:.3f} m tall.')
    # The collider: the plate, the stem, the housing and the ball (a hull round them).
    pts = [Vector((BASE_R * math.cos(a), BASE_R * math.sin(a), z)) for a in [2 * math.pi * k / 12 for k in range(12)] for z in (0, BASE_H)]
    pts += [Vector((0, 0, BALL_Z)) + Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) * (ARM_X + 0.015)
            for a in [2 * math.pi * k / 12 for k in range(12)] for e in [math.radians(x) for x in (-80, -45, 0, 45, 80)]]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        # (preview: turned to look towards the light, which comes from -Y, and a little up)
        pivot.rotation_euler = (0, 0, math.radians(180))
        aim.rotation_euler = (math.radians(78), 0, 0)
        mulib.render_previews(o['preview'], [
            ('camera-front.png', (0.6, -1.6, 0.8), None, (0, 0, 0.22)),
            ('camera-side.png', (1.7, -0.4, 0.45), None, (0, 0, 0.22)),
            ('camera-face.png', (0.3, -0.95, 0.35), None, (0, -0.05, BALL_Z)),
        ])


main()
