"""The Orbital Kinetic Rods (shared by models/KineticRod and models/KineticRodThrust).

The design: "a simple dark grey rod about 5 m long and 0.25 m in diameter, with small fins on the end"; after the
"rods from God" (Project Thor) concept art: a long tungsten penetrator. The user's choices: a long sharp cone, four
small swept fins in an X, faint white Bobrigh markings and band seams; two rings of four small attitude-thruster
blocks (near the nose and ahead of the fins, also in an X), each with an "rcsPort" point where ModuleFFWRod puffs
when it corrects its course. The tip carries faint temper colours (straw to blue) from re-entry heat.

The boosted rod adds four antimatter boosters between the fins (top, bottom and both sides), in Far Future
Technologies' antimatter-tank look: a dark octagonal tank (charcoal panels alternating with crinkled gold foil) inside
an exposed truss cage (four longerons, zig-zag diagonals) between five chunky light grey rings, a light grey nose and a
band behind it with a strip of indicator lights (lit while the boosters burn),
each with a long magnetic-confinement nozzle in Sterling Systems' Immolator style: a light grey collar with bronze
coil blocks, six dark grey angular vanes in an open cage, two thick rings round them with ribbed bronze edges, and a
violet bell inside that glows while it burns (ModuleFFWArmGlow). Each is its own "boosterTransform" with a "boostExhaust" point: BDArmory drops them when the
burn ends. The rail lugs sit on the top booster.

Axes (Blender): +Y forward, +Z up (the rail). Texture (2048 x 2048): v 0-0.5 the rod (u along it, v round it from the
top), v 0.5-0.75 a booster (the same), v 0.75-1 swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Vector

import mulib
from mulib import P, revolve, cap, fin, box

R = 0.125
Y_TAIL, Y_CONE, Y_TIP = -2.5, 1.25, 2.5
Y_TEX0, L_TEX = -2.55, 5.1
SEAMS = (-1.9, -0.6, 0.55)
RCS_Y = (1.0, -1.72)                      # the two rings of thruster blocks
X = [math.radians(45 + 90 * k) for k in range(4)]
# Boosters.
BR = 0.075
BD = R + BR + 0.02                        # their axes from the rod's (the nozzle cages clear the rod by 5 mm)
BY_NOSE, BY_BODY, BY_AFT, BY_THROAT, BY_EXIT = 0.05, -0.1, -1.75, -1.88, -2.56
# The Immolator-style nozzle (after Sterling Systems'): a light grey collar with coil blocks, six dark angular vanes
# in an open cage, two thick rings round them with ribbed bronze edges, a violet bell inside.
NSEG = 18                                 # segments round every nozzle part
RINGS = (-2.08, -2.38)                    # the rings' centres
RING_RI, RING_RO, RING_H = 0.073, 0.09, 0.028
BY0, BL = -1.9, 2.0                       # the booster texture's start and length
# The booster's body, in Far Future Technologies' antimatter-tank look: a dark octagonal tank (charcoal panels and
# gold foil, alternating between the cage's members) inside a truss cage, between chunky light grey rings; a solid
# band behind the nose carries a strip of indicator lights. Rings: (y0, y1); two carry the rail lugs and the struts.
B_RINGS = ((-1.75, -1.64), (-1.36, -1.24), (-0.89, -0.81), (-0.46, -0.34), (-0.18, BY_BODY))
B_BAYS = ((-1.64, -1.36), (-1.24, -0.89), (-0.81, -0.46))         # the caged bays between them
B_BAND = (-0.34, -0.18)
STRUT_Y = (-1.3, -0.4)                    # (the lug rings)
RING_R = 0.0825                           # the rings' outside (BR + 10%)
TANK_R = 0.055                            # the tank inside the cage (octagonal: its corners at this radius)
CAGE_R0, CAGE_R1 = 0.061, 0.081           # the cage's members, inside to outside
LIGHTS_UV = (100 / 2048, 990 / 2048, 400 / 2048, 1018 / 2048)    # the light strip's face in the texture (u0, v0, u1, v1)
SEG = 40
SW = {'dark': 0, 'fin': 1, 'rcs': 2, 'port': 3, 'coil': 4, 'nozzle': 5, 'glow': 6, 'metal': 7}
TUNGSTEN = np.array([0.2, 0.21, 0.23]); PANEL = np.array([0.8, 0.81, 0.82]); GOLD = np.array([0.78, 0.58, 0.2])
VIOLET = np.array([0.75, 0.42, 1.0])


def body_uv(y, a): return ((y - Y_TEX0) / L_TEX, 0.01 + a / (2 * math.pi) * 0.47)
def booster_uv(y, a): return ((y - BY0) / BL, 0.51 + a / (2 * math.pi) * 0.23)
def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.77 + 0.21 * min(1, max(0, t)))
def sw_any(name, y0=Y_TAIL, y1=Y_TIP): return lambda y, a: sw(name, a / (2 * math.pi), (y - y0) / (y1 - y0))


def r_at(y):
    if y >= Y_CONE:
        t = min(1.0, (y - Y_CONE) / (Y_TIP - Y_CONE))
        return max(0.003, R * (1 - t) ** 0.9)
    return R

# ---------------------------------------------------------------- texture

def texture(out, name, designation):
    N = 2048
    alb = np.zeros((N, N, 3), np.float32); gl = np.zeros((N, N), np.float32); hg = np.zeros((N, N), np.float32); em = np.zeros((N, N, 3), np.float32)
    px_u, px_v = N / L_TEX, 0.47 * N / (2 * math.pi * R)
    def col(y): return int(round((y - Y_TEX0) / L_TEX * N))
    def row(theta):
        a = (theta - math.pi / 2) % (2 * math.pi)
        return int(round((0.01 + a / (2 * math.pi) * 0.47) * N))
    rod = alb[:1024]; rod[:] = TUNGSTEN; gl[:1024] = 0.55
    # Brushed along its length.
    streak = mulib.value_noise(1024, 64, 8, 31)
    rod *= (0.94 + 0.1 * np.repeat(streak, N // 64, axis=1))[..., None]
    # Temper colours towards the tip (re-entry heat): straw, bronze, blue.
    u = (np.arange(N) / N) * L_TEX + Y_TEX0
    k = np.clip((u - 1.9) / (Y_TIP - 1.9), 0, 1)
    straw, bronze, blue = np.array([0.42, 0.36, 0.22]), np.array([0.4, 0.24, 0.2]), np.array([0.2, 0.24, 0.42])
    tint = np.where(k[:, None] < 0.5, straw * (k[:, None] * 2) + TUNGSTEN * (1 - k[:, None] * 2),
                    bronze * (1 - (k[:, None] - 0.5) * 2) + blue * ((k[:, None] - 0.5) * 2))
    rod[:] = rod * (1 - 0.6 * k[None, :, None]) + tint[None, :, :] * 0.6 * k[None, :, None]
    for y in SEAMS + (Y_CONE,):
        c = col(y); hg[:1024, c - 2:c + 2] -= 2; rod[:, c - 2:c + 2] *= 0.55
    rod[:, :col(Y_TAIL + 0.04)] *= 0.7
    # The markings, faint white, on both sides, ahead of where the boosters reach.
    for theta, flip in ((0.0, False), (math.pi, True)):
        mulib.stencil(rod, 'BOBRIGH', col(0.5), row(theta), 0.011 * px_u, 0.011 * px_v, (0.62, 0.63, 0.64), flip)
        mulib.stencil(rod, designation, col(0.08), row(theta), 0.011 * px_u, 0.011 * px_v, (0.62, 0.63, 0.64), flip)
    # The booster (rows 1024-1535): the rings, band and nose light grey panels; the tank in the bays charcoal panels
    # and crinkled gold foil, alternating every quarter turn (the cage's longerons stand at 45 + 90k degrees from the
    # top, between them); a dark band at the nose.
    bst = alb[1024:1536]; bh = hg[1024:1536]; bg = gl[1024:1536]
    bst[:] = PANEL; bg[:] = 0.45
    bu = lambda y: int(round((y - BY0) / BL * N))
    crinkle = mulib.value_noise(512, N, 90, 7) * 0.6 + mulib.value_noise(512, N, 220, 8) * 0.4
    vrow = ((np.arange(512) + 1024) / N - 0.51) / 0.23 * 2 * math.pi      # (each row's angle from the top)
    quarter = np.floor(((vrow - math.pi / 4) % (2 * math.pi)) / (math.pi / 2)).astype(int)
    foil = (quarter % 2 == 0)[:, None]
    for y0, y1 in B_BAYS:
        c0, c1 = bu(y0 - 0.012), bu(y1 + 0.012)
        sl = slice(c0, c1)
        gold = GOLD * (0.7 + 0.5 * crinkle[:, sl, None])
        dark = np.array([0.16, 0.165, 0.18]) * (0.9 + 0.2 * crinkle[:, sl, None] * 0.3)
        bst[:, sl] = np.where(foil[..., None], gold, dark)
        bh[:, sl] += np.where(foil, crinkle[:, sl] * 6, 0)
        bg[:, sl] = np.where(foil, 0.85, 0.5)
        # (a panel seam across the charcoal, halfway along the bay)
        cm = bu((y0 + y1) / 2); bst[:, cm - 3:cm + 3] = np.where(foil[..., None], bst[:, cm - 3:cm + 3], bst[:, cm - 3:cm + 3] * 0.6)
    for y0, y1 in B_RINGS:
        c0, c1 = bu(y0), bu(y1)
        bst[:, c0:c1] = PANEL * 0.92
        e = max(2, bu(y0 + 0.008) - c0)                   # (the chamfers a shade darker)
        bst[:, c0:c0 + e] *= 0.8; bst[:, c1 - e:c1] *= 0.8
    c = bu(sum(B_BAND) / 2); bh[:, c - 1:c + 2] -= 2; bst[:, c - 1:c + 2] *= 0.6     # (a seam round the band)
    bst[:, bu(-0.08):bu(-0.04)] = (0.15, 0.15, 0.16)
    bst *= (0.95 + 0.08 * mulib.value_noise(512, N, 30, 9))[..., None]
    # The light strip (in a spare strip above the rod's area): a dark housing, four lights, green to red.
    u0, v0, u1, v1 = (int(x * N) for x in LIGHTS_UV)
    alb[v0:v1, u0:u1] = (0.08, 0.08, 0.09); gl[v0:v1, u0:u1] = 0.7; hg[v0:v1, u0:u1] = 0
    lw = (u1 - u0) // 4
    for i, c in enumerate(((0.3, 1.0, 0.45), (0.3, 1.0, 0.45), (1.0, 0.7, 0.15), (1.0, 0.25, 0.2))):
        x0 = u0 + i * lw + lw // 6; x1 = u0 + (i + 1) * lw - lw // 6
        alb[v0 + 6:v1 - 6, x0:x1] = c; em[v0 + 6:v1 - 6, x0:x1] = c; gl[v0 + 6:v1 - 6, x0:x1] = 0.9
    # Swatches.
    w = N // 8
    for nm, c, g in (('dark', TUNGSTEN, 0.55), ('fin', TUNGSTEN * 0.85, 0.5), ('rcs', (0.3, 0.31, 0.33), 0.55),
                     ('port', (0.3, 0.31, 0.33), 0.55), ('coil', (0.8, 0.5, 0.22), 0.8), ('nozzle', (0.25, 0.25, 0.27), 0.6),
                     ('glow', VIOLET * 0.5, 0.3), ('metal', (0.45, 0.46, 0.47), 0.6)):
        kk = SW[nm]; alb[1536:, kk * w:(kk + 1) * w] = c; gl[1536:, kk * w:(kk + 1) * w] = g
    # A thruster's face: a dark round port in the middle.
    kk = SW['port']; yy, xx = np.mgrid[0:512, 0:w]
    # (the face is 6 x 10 cm over 205 x 430 px of the swatch: a 4 cm port is an ellipse 68 x 86 px in radius)
    d = np.sqrt(((xx - w / 2) / 68) ** 2 + ((yy - 256) / 86) ** 2)
    port = alb[1536:, kk * w:(kk + 1) * w]
    port[d < 1] = (0.05, 0.05, 0.05); port[(d >= 1) & (d < 1.25)] = (0.16, 0.16, 0.17)
    # The bronze: ribbed round (the swatch's u is the angle round a ring: 36 ribs).
    kk = SW['coil']; x = np.arange(w)
    rib = 0.5 + 0.5 * np.cos(2 * np.pi * 36 * (x / w - 0.1) / 0.8)
    alb[1536:, kk * w:(kk + 1) * w] *= (0.7 + 0.4 * rib)[None, :, None]; hg[1536:, kk * w:(kk + 1) * w] += rib[None, :] * 3
    kk = SW['glow']; em[1536:, kk * w:(kk + 1) * w] = VIOLET
    main = mulib.save_png(name, np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png(name + '_NRM', mulib.normal_map(hg, 0.3), out, data=True)
    glow = mulib.save_png(name + '_Emissive', em, out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def rod_body(b):
    ys = [Y_TAIL, Y_TAIL + 0.015] + [Y_TAIL + 0.015 + (Y_CONE - Y_TAIL - 0.015) * k / 12 for k in range(1, 13)] + \
         [Y_CONE + (Y_TIP - 0.003 - Y_CONE) * k / 24 for k in range(1, 25)]
    prof = [(y, R - 0.015 if y == Y_TAIL else r_at(y)) for y in ys]
    rings = revolve(b, prof, body_uv, True, seg=SEG)
    cap(b, rings[-1], (0, Y_TIP, 0), body_uv(Y_TIP - 0.01, 0.1), Vector((0, 1, 0)))
    cap(b, rings[0], (0, Y_TAIL, 0), sw('dark'), Vector((0, -1, 0)))
    side = lambda y, r: sw('fin', (y - Y_TAIL) / 0.6, (r - R) / 0.15)
    for th in X:
        fin(b, th, [(Y_TAIL + 0.02, R - 0.003), (-2.0, R - 0.003)], [(-2.2, R + 0.14), (-2.44, R + 0.14)], 0.014, side, sw('fin'))


def rcs(b, model):
    """The thruster blocks: 12 cm along, 7 cm across, standing 3 cm proud; the outer face shows the port."""
    for y in RCS_Y:
        for th in X:
            out = Vector((math.cos(th), 0, math.sin(th))); along = Vector((0, 1, 0)); across = out.cross(along).normalized()
            c = out * (R + 0.012) + Vector((0, y, 0))
            box(b, c, (0.07, 0.12, 0.036), sw('rcs'), (across, along, out))
            f = out * (R + 0.0325) + Vector((0, y, 0))     # (the port 2.5 mm proud of the block's face)
            q = [f + across * sa * 0.03 + along * sb * 0.05 for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            b.face([b.v(p) for p in q], [sw('port', 0, 0), sw('port', 1, 0), sw('port', 1, 1), sw('port', 0, 1)], False, out)
            mulib.empty('rcsPort', model, tuple(out * (R + 0.031) + Vector((0, y, 0))))


def lugs(b, top):
    for y in ((-1.3, -0.4) if top > R + 0.01 else (-0.6, 0.6)):
        box(b, (0, y, top + 0.012), (0.06, 0.08, 0.03), sw('metal'))


def strut(b, a, c, half_y, half_w):
    u = (c - a).normalized(); w = Vector((0, 1, 0)).cross(u).normalized(); yv = Vector((0, 1, 0))
    corners = [p + yv * sy * half_y + w * sw_ * half_w for p in (a, c) for sy in (-1, 1) for sw_ in (-1, 1)]
    centre = (a + c) / 2
    for f in ((0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)):
        q = [corners[i] for i in f]
        b.face([b.v(x) for x in q], [sw('metal')] * 4, False, sum(q, Vector()) / 4 - centre)


def booster(th):
    """One booster round its own axis at angle th (built in the rod's frame)."""
    b = mulib.Builder()
    cx, cz = BD * math.cos(th), BD * math.sin(th)
    # The nose (light grey), from the front ring forward.
    nose = [(BY_BODY + (BY_NOSE - BY_BODY) * math.sin(math.pi / 2 * k / 6), BR * (0.25 + 0.75 * math.cos(math.pi / 2 * k / 6))) for k in range(7)]
    rings = revolve(b, nose, booster_uv, True, cx, cz, 20)
    cap(b, rings[-1], (cx, BY_NOSE, cz), booster_uv(BY_NOSE, 0.1), Vector((0, 1, 0)))
    # The tank: octagonal, flat-sided, right through the cage and the rings (its corners at 45-degree steps, so the
    # longerons stand on corners and each pair of faces between them is one foil or charcoal panel).
    tank = revolve(b, [(B_RINGS[0][0] + 0.01, TANK_R), (B_RINGS[-1][0] + 0.01, TANK_R)], booster_uv, False, cx, cz, 8)
    # The solid band behind the nose ring.
    revolve(b, [(B_BAND[0], BR), (B_BAND[1], BR)], booster_uv, True, cx, cz, 20)
    # The chunky rings: chamfered, standing out to RING_R; their faces close down onto the tank.
    for y0, y1 in B_RINGS:
        e = 0.008
        revolve(b, [(y0, TANK_R - 0.006), (y0, RING_R - e), (y0 + e, RING_R), (y1 - e, RING_R), (y1, RING_R - e),
                    (y1, TANK_R - 0.006)], booster_uv, False, cx, cz, 12)
    # The cage round each bay: four longerons (at 45 + 90k degrees from the booster's own outward direction) and a
    # diagonal across each quarter, zig-zagging from bay to bay.
    cage = sw('metal')
    outward = Vector((math.cos(th), 0, math.sin(th)))
    for i, (y0, y1) in enumerate(B_BAYS):
        for k in range(4):
            a = th + math.radians(45 + 90 * k)
            o = Vector((math.cos(a), 0, math.sin(a))); along = Vector((0, 1, 0)); across = o.cross(along).normalized()
            rm = (CAGE_R0 + CAGE_R1) / 2
            box(b, P((y0 + y1) / 2, rm, a, cx, cz), (0.032, y1 - y0 + 0.016, CAGE_R1 - CAGE_R0), cage, (across, along, o))
            a0, a1 = (a, a + math.pi / 2) if (i + k) % 2 == 0 else (a + math.pi / 2, a)
            n = 3
            pts = [P(y0 + 0.012 + (y1 - y0 - 0.024) * j / n, rm - 0.001, a0 + (a1 - a0) * j / n, cx, cz) for j in range(n + 1)]
            mulib.tube(b, pts, 0.013, cage, sides=4)
    # The light strip on the band, facing out: a housing with four lights on its face.
    o = outward; along = Vector((0, 1, 0)); across = o.cross(along).normalized()
    yc = sum(B_BAND) / 2 - 0.01
    box(b, Vector((cx, yc, cz)) + o * (BR + 0.002), (0.034, 0.11, 0.016), sw('metal'), (across, along, o))
    f = Vector((cx, yc, cz)) + o * (BR + 0.0105)
    q = [f + across * sa * 0.015 + along * sb * 0.05 for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    u0, v0, u1, v1 = LIGHTS_UV
    b.face([b.v(p) for p in q], [(u0, v0), (u0, v1), (u1, v1), (u1, v0)], False, o)
    # The collar: light grey, a step out from the body, its aft face dark round the throat.
    metal = sw_any('metal', BY_THROAT, BY_AFT)
    revolve(b, [(BY_THROAT, 0.062), (BY_THROAT, 0.081), (BY_AFT, 0.081), (BY_AFT, TANK_R - 0.006)], metal, False, cx, cz, NSEG)
    revolve(b, [(BY_THROAT, 0.03), (BY_THROAT, 0.062)], sw_any('nozzle'), False, cx, cz, NSEG)
    # Coil blocks round it, between the vanes.
    for k in range(6):
        a = th + math.radians(30 + 60 * k)
        out = Vector((math.cos(a), 0, math.sin(a))); along = Vector((0, 1, 0)); across = out.cross(along).normalized()
        box(b, P((BY_AFT + BY_THROAT) / 2, 0.089, a, cx, cz), (0.018, 0.09, 0.034), sw('coil', 0.5, 0.5), (out, along, across))
    # The bell: violet, flaring back from the throat (both faces), closed at the throat.
    bell = [(BY_THROAT, 0.03), (-2.1, 0.036), (-2.45, 0.046)]
    glow = sw_any('glow', -2.45, BY_THROAT)
    rings = revolve(b, bell, glow, True, cx, cz, NSEG)
    revolve(b, bell[::-1], glow, True, cx, cz, NSEG)
    cap(b, rings[0], (cx, BY_THROAT - 0.002, cz), sw('glow'), Vector((0, -1, 0)))
    # Six long angular vanes, their inner edges clear of the bell, their outer edges sunk into the rings.
    for k in range(6):
        a = th + math.radians(60 * k)
        fin(b, a, [(BY_EXIT, 0.052), (BY_THROAT, 0.052)],
            [(BY_THROAT, 0.07), (-1.98, 0.08), (-2.48, 0.08), (BY_EXIT, 0.066)], 0.016,
            lambda y, r: sw('nozzle', (y - BY_EXIT) / (BY_THROAT - BY_EXIT), (r - 0.05) / 0.03), sw('nozzle'), cx, cz)
    # Two thick rings round them: dark, with ribbed bronze rims and faces.
    for yc in RINGS:
        y0, y1 = yc - RING_H, yc + RING_H
        bronze = sw_any('coil', y0, y1); dark = sw_any('nozzle', y0, y1)
        e = 0.006
        revolve(b, [(y0, RING_RO - e), (y0 + e, RING_RO), (y0 + 0.012, RING_RO)], bronze, False, cx, cz, NSEG)
        revolve(b, [(y0 + 0.012, RING_RO), (y1 - 0.012, RING_RO)], dark, True, cx, cz, NSEG)
        revolve(b, [(y1 - 0.012, RING_RO), (y1 - e, RING_RO), (y1, RING_RO - e)], bronze, False, cx, cz, NSEG)
        revolve(b, [(y1, RING_RO - e), (y1, RING_RI)], bronze, False, cx, cz, NSEG)          # front face
        revolve(b, [(y0, RING_RI), (y0, RING_RO - e)], bronze, False, cx, cz, NSEG)          # back face
        revolve(b, [(y1, RING_RI), (y0, RING_RI)], dark, True, cx, cz, NSEG)                 # inside
    # Struts to the rod.
    toward = Vector((-cx, 0, -cz)).normalized()
    for y in STRUT_Y:
        base = Vector((cx, y, cz))
        strut(b, base + toward * (RING_R - 0.01), base + toward * (BD - R + 0.01), 0.04, 0.018)
    return b


def collider(model):
    pts = [P(y, r_at(min(y, Y_TIP - 0.01)) + 0.003, 2 * math.pi * j / 10) for y in [Y_TAIL + k * (Y_TIP - Y_TAIL) / 20 for k in range(21)] for j in range(10)]
    mulib.hull_collider(model, pts)


def build(name, designation, boosted):
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out, name, designation)
    mat = mulib.ksp_material(name, tex, nrm, glow, spec=0.5, shininess=0.45)
    model = mulib.root('model')
    b = mulib.Builder(); rod_body(b); rcs(b, model)
    top = BD + BR if boosted else R
    lugs(b, top)
    tris = b.tris()
    mulib.mesh_object(name, b.bm, mat, model)
    if boosted:
        for th in (0.0, math.pi / 2, math.pi, 1.5 * math.pi):
            centre = Vector((BD * math.cos(th), (BY_NOSE + BY_EXIT) / 2, BD * math.sin(th)))
            holder = mulib.empty('boosterTransform', model, tuple(centre))
            bb = booster(th); tris += bb.tris()
            ob = mulib.mesh_object('booster', bb.bm, mat, holder)
            for v in ob.data.vertices: v.co -= centre
            mulib.empty('boostExhaust', holder, (0, BY_EXIT - centre.y, 0), (math.radians(90), 0, 0))
    for nm in ('boostTransform', 'exhaustTransform'):
        mulib.empty(nm, model, (0, Y_TAIL - 0.02, 0), (math.radians(90), 0, 0))
    collider(model)
    print(f'{name}: {tris} triangles; rail lugs at {top + 0.027:.3f} m up.')
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 4.0 if boosted else 0
        p = name.lower()
        mulib.render_previews(o['preview'], [
            (p + '-side.png', (8.5, 0.0, 1.2), None, (0, 0, 0)),
            (p + '-nose.png', (1.5, 3.6, 0.9), None, (0, 1.6, 0)),
            (p + '-tail.png', (1.4, -4.0, 1.1), None, (0, -1.9, 0)),
        ] + ([(p + '-booster.png', (1.0, -0.2, 0.75), None, (0.05, -0.95, 0.12))] if boosted else []))
