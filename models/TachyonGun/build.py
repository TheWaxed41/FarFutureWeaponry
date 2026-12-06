"""Tachyon Gun, the "clockwork emitter": a fixed forward gun firing a thin bright-green pulse beam that slows time on
what it hits. It matches the Tachyon Bomb's strapped alarm clock: at the back a big brass-bezelled clock drum (its
cream dial faces the chase camera, with twin alarm bells on top), and from its front a dark-metal barrel with chunky
brass bands, two green glowing rings and a brass muzzle holding a green glowing lens. It all sits on a dark saddle
and pedestal on a base plate.

Run with tools/model.py TachyonGun. Writes model.mu, TachyonGun.png (+_NRM, _Emissive).

Axes (Blender): it attaches by its base, at the origin (under roughly its centre of mass), and stands out of the hull
along +Z; it fires along +Y. The barrel's and drum's axis is along Y at height AX.
Transforms (children of the model root, identity rotation):
- "hourHand", "minuteHand": the hands, each its own mesh, origin at the dial's centre, built pointing up (+Z) along the
  dial, a little proud of it towards -Y (the minute hand above the hour hand). FFW spins them about their local Y
  (Unity Z) while firing.
- "lens" (empty) with the muzzle lens mesh "lensGlass"; "rings" (empty) with the barrel's glow bands "ringBands":
  glow groups (green).
- "fireTransform": the muzzle, on the axis just in front of the lens.
Texture (1024 x 1024): u 0-0.5, v 0.5-1 the dial (the disc mapped onto it); v 0-0.5 swatches in eight columns (SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box

# Sizes (m).
AX = 0.36                                # the axis height
Y_BACK, Y_DIAL, Y_DF = -0.72, -0.69, -0.40      # the bezel's rear lip, the dial face (recessed), the drum's front
R_DRUM, R_BEZ, R_DIAL = 0.275, 0.29, 0.235      # the drum, the bezel's outside, the dial
R_BAR = 0.13                             # the barrel
BRASS_BANDS = ((-0.40, -0.29, 0.172), (0.17, 0.25, 0.158), (0.93, 1.01, 0.158))   # (y0, y1, r)
GLOW_BANDS = ((0.48, 0.54), (0.64, 0.70))       # green rings round the barrel
GLOW_R = 0.145
Y_MZ0, Y_MZ1, R_MZ = 1.10, 1.28, 0.172          # the brass muzzle
R_LENS, Y_LENS, LENS_BULGE = 0.112, 1.235, 0.035
FIRE_Y = Y_MZ1 + 0.03
BELL_R = 0.085                           # the alarm bells on top
SEG = 40
SW = {'dark': 0, 'brass': 1, 'brassdark': 2, 'lens': 3, 'ring': 4, 'hand': 5, 'inside': 6, 'base': 7}
DARK = np.array([0.15, 0.15, 0.16]); BRASS = np.array([0.74, 0.58, 0.26]); BRASSDARK = np.array([0.5, 0.38, 0.16])
GREEN = np.array([80, 255, 120]) / 255
CREAM = np.array([0.92, 0.88, 0.74])


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.46 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def dial_uv(x, z): return (0.25 + 0.24 * x / R_DIAL, 0.75 + 0.24 * (z - AX) / R_DIAL)

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    grain = mulib.value_noise(N, N, 40, 11)
    # The dial (u 0-0.5, v 0.5-1): cream, darkening a little to the edge, 12 big dark hour blocks (bigger at 12/3/6/9),
    # a green-tinted centre boss under the hands.
    H = N // 2
    d = alb[H:, :H]
    yy, xx = np.mgrid[0:H, 0:H]
    fx = ((xx + 0.5) / H - 0.5) / 0.48; fz = ((yy + 0.5) / H - 0.5) / 0.48        # (-1..1 over the dial's radius)
    r = np.sqrt(fx * fx + fz * fz)
    d[:] = CREAM * (1 - 0.12 * np.clip(r - 0.6, 0, 1))[..., None] * (0.96 + 0.06 * grain[H:, :H, None])
    for k in range(12):
        a = 2 * math.pi * k / 12
        along = fx * math.sin(a) + fz * math.cos(a); across = fx * math.cos(a) - fz * math.sin(a)
        big = k % 3 == 0
        m = (along > (0.62 if big else 0.68)) & (along < 0.9) & (np.abs(across) < (0.075 if big else 0.05))
        d[m] = (0.1, 0.09, 0.08)
    d[r < 0.1] = (0.12, 0.3, 0.16)
    gl[H:, :H] = 0.55
    hg[H:, :H] = np.where(r < 1, 0, 1)
    # Swatches (v 0-0.5).
    w = N // 8
    for name, c, g in (('dark', DARK, 0.35), ('brass', BRASS, 0.75), ('brassdark', BRASSDARK, 0.55), ('lens', (0.35, 0.95, 0.5), 0.95),
                       ('ring', (0.2, 0.75, 0.35), 0.8), ('hand', (0.07, 0.07, 0.075), 0.5), ('inside', (0.03, 0.04, 0.035), 0.1),
                       ('base', (0.2, 0.2, 0.21), 0.3)):
        k = SW[name]
        alb[:H, k * w:(k + 1) * w] = np.array(c) * (0.9 + 0.16 * grain[:H, k * w:(k + 1) * w, None])
        gl[:H, k * w:(k + 1) * w] = g
    for name in ('lens', 'ring'):
        k = SW[name]; em[:H, k * w:(k + 1) * w] = (0.85, 1.0, 0.88)     # (the glow module multiplies by its colour)
    hg += grain * 0.8
    main = mulib.save_png('TachyonGun', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('TachyonGun_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('TachyonGun_Emissive', np.clip(em, 0, 1), out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def seg(b, prof, name, smooth=False, n=SEG):
    return revolve(b, prof, sw_any(name), smooth, 0, AX, n)


def band(b, y0, y1, r_in, r_out, name, n=SEG):
    """A closed ring round the axis (side walls down into whatever it wraps)."""
    seg(b, [(y0, r_in), (y0, r_out), (y1, r_out), (y1, r_in)], name, False, n)


def moved(b, build, matrix):
    """Build something into b (around the origin), then turn and move just what was added."""
    b.bm.verts.ensure_lookup_table(); n0 = len(b.bm.verts)
    build()
    b.bm.verts.ensure_lookup_table()
    for v in b.bm.verts[n0:]: v.co = matrix @ v.co


def body():
    """The drum, barrel, muzzle, bells and the mount, one mesh."""
    b = mulib.Builder()
    # The drum: the brass bezel (its rear lip round the recessed dial, its inner wall facing the axis), the dark side,
    # a brass rim at the front and the front face down to the barrel.
    seg(b, [(Y_DIAL, R_DIAL), (Y_BACK, R_DIAL), (Y_BACK, R_BEZ - 0.02), (Y_BACK + 0.02, R_BEZ), (Y_BACK + 0.07, R_BEZ),
            (Y_BACK + 0.07, R_DRUM)], 'brass')
    seg(b, [(Y_BACK + 0.07, R_DRUM), (Y_DF - 0.06, R_DRUM)], 'dark', True)
    seg(b, [(Y_DF - 0.06, R_DRUM), (Y_DF - 0.06, R_BEZ), (Y_DF - 0.01, R_BEZ), (Y_DF, R_BEZ - 0.02), (Y_DF, R_BAR + 0.06)], 'brass')
    # The dial: a disc facing -Y.
    c = b.v((0, Y_DIAL, AX))
    ring = [b.v(mulib.P(Y_DIAL, R_DIAL, 2 * math.pi * j / SEG, 0, AX)) for j in range(SEG)]
    for j in range(SEG):
        q = [c, ring[j], ring[(j + 1) % SEG]]
        b.face(q, [dial_uv(v.co.x, v.co.z) for v in q], False, Vector((0, -1, 0)))
    # The barrel (dark), brass bands round it, the muzzle: a flare into a brass collar, a lip and a recess for the lens.
    seg(b, [(Y_DF, R_BAR + 0.06), (Y_DF, R_BAR), (Y_MZ0, R_BAR)], 'dark', True)
    for y0, y1, r in BRASS_BANDS: band(b, y0 - (0.02 if y0 <= Y_DF else 0), y1, R_BAR - 0.005, r, 'brass')
    seg(b, [(Y_MZ0, R_BAR), (Y_MZ0 + 0.04, R_MZ), (Y_MZ1 - 0.015, R_MZ), (Y_MZ1, R_MZ - 0.015), (Y_MZ1, R_LENS),
            (Y_LENS - 0.01, R_LENS)], 'brass')
    rr = seg(b, [(Y_LENS - 0.01, R_LENS), (Y_LENS - 0.02, R_LENS)], 'inside')
    cap(b, rr[-1], (0, Y_LENS - 0.02, AX), sw('inside'), Vector((0, 1, 0)))
    # The alarm bells on top of the drum, on posts, with the hammer between them.
    ym = (Y_BACK + Y_DF) / 2
    C = Vector((0, ym, AX))
    def bell():
        k = BELL_R / 0.04
        prof = [(0, 0.04), (0.006, 0.041), (0.02, 0.037), (0.034, 0.026), (0.042, 0.012), (0.044, 0.004)]
        rings = revolve(b, [(y * k, r * k) for y, r in prof], sw_any('brass'), True, 0, 0, 24)
        cap(b, rings[0], (0, 0, 0), sw('brassdark'), Vector((0, -1, 0)))
        cap(b, rings[-1], (0, 0.044 * k + 0.002, 0), sw('brass'), Vector((0, 1, 0)))
    for s in (-1, 1):
        a = math.radians(s * 36)
        dd = Vector((math.sin(a), 0, math.cos(a)))
        box(b, C + dd * (R_DRUM + 0.02), (0.05, 0.05, 0.06), sw('dark'), (Vector((0, 1, 0)).cross(dd), Vector((0, 1, 0)), dd))
        moved(b, bell, Matrix.Translation(C + dd * (R_DRUM + 0.045)) @ Matrix.Rotation(a, 4, 'Y') @ Matrix.Rotation(math.radians(90), 4, 'X'))
    box(b, C + Vector((0, 0, R_DRUM + 0.05)), (0.04, 0.04, 0.1), sw('dark'))           # the hammer's arm
    box(b, C + Vector((0, 0, R_DRUM + 0.115)), (0.1, 0.06, 0.06), sw('brassdark'))       # its head, between the bells
    # The mount: a base plate, a saddle under the drum and a pedestal under the barrel.
    box(b, (0, -0.08, 0.03), (0.42, 1.3, 0.06), sw('base'))
    box(b, (0, (Y_DIAL + 0.03 + Y_DF) / 2, 0.12), (0.36, Y_DF - Y_DIAL - 0.03, 0.14), sw('dark'))     # (clear of the dial)
    box(b, (0, (Y_DF + 0.56) / 2, 0.17), (0.18, 0.56 - Y_DF, 0.24), sw('dark'))
    box(b, (0, (Y_DF + 0.56) / 2, 0.08), (0.26, 0.56 - Y_DF - 0.1, 0.06), sw('brassdark'))  # (a brass step along its foot)
    return b


def lens():
    """The muzzle lens: a shallow dome filling the recess."""
    b = mulib.Builder()
    n = 8
    prof = [(Y_LENS - 0.012 + LENS_BULGE * math.sin(math.pi / 2 * i / n), R_LENS * math.cos(math.pi / 2 * i / n * 0.92)) for i in range(n + 1)]
    rings = seg(b, prof, 'lens', True, SEG)
    cap(b, rings[-1], (0, prof[-1][0] + 0.002, AX), sw('lens'), Vector((0, 1, 0)))
    return b


def glow_rings():
    b = mulib.Builder()
    for y0, y1 in GLOW_BANDS: band(b, y0, y1, R_BAR - 0.005, GLOW_R, 'ring')
    return b


def hands(model, mat):
    """The hands: each a flat spade (built in the dial's plane, pointing up +Z), its own object, origin at the dial's
    centre, identity rotation; the minute hand longer and further proud. A hub boss on the minute hand."""
    obs = []
    for name, length, width, y0, y1 in (('hourHand', 0.135, 0.042, -0.004, -0.012), ('minuteHand', 0.2, 0.032, -0.014, -0.022)):
        hb = mulib.Builder()
        outline = [(-width / 2, -0.035), (width / 2, -0.035), (width / 2, length * 0.72), (0, length), (-width / 2, length * 0.72)]
        back = [hb.v((x, y0, z)) for x, z in outline]; front = [hb.v((x, y1, z)) for x, z in outline]
        for f in ((0, 1, 2, 4), (2, 3, 4)):         # (triangles and quads only, so tangents export)
            hb.face([front[i] for i in f], [sw('hand')] * len(f), False, Vector((0, -1, 0)))
            hb.face([back[i] for i in f], [sw('hand')] * len(f), False, Vector((0, 1, 0)))
        mid = Vector((0, (y0 + y1) / 2, length * 0.35))
        for i in range(5):
            i2 = (i + 1) % 5
            q = [back[i], back[i2], front[i2], front[i]]
            hb.face(q, [sw('hand')] * 4, False, sum((v.co for v in q), Vector()) / 4 - mid)
        if name == 'minuteHand':
            rr = revolve(hb, [(y0 + 0.01, 0.03), (y1, 0.03), (y1 - 0.008, 0.022)], sw_any('brass'), False, 0, 0, 16)
            cap(hb, rr[-1], (0, y1 - 0.008, 0), sw('brass'), Vector((0, -1, 0)))
        ob = mulib.mesh_object(name, hb.bm, mat, model)
        ob.location = (0, Y_DIAL, AX)
        obs.append(ob)
    return obs


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('TachyonGun', tex, nrm, glow, spec=0.5, shininess=0.5)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(GREEN * 0.4), 1)      # (reads in the editor; FFW drives it)
    model = mulib.root('model')
    b = body(); tris = b.tris()
    mulib.mesh_object('TachyonGun', b.bm, mat, model)
    lg = mulib.empty('lens', model, (0, 0, 0))
    l = lens(); tris += l.tris()
    mulib.mesh_object('lensGlass', l.bm, mat, lg)
    rg = mulib.empty('rings', model, (0, 0, 0))
    r = glow_rings(); tris += r.tris()
    mulib.mesh_object('ringBands', r.bm, mat, rg)
    for ob in hands(model, mat): tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
    mulib.empty('fireTransform', model, (0, FIRE_Y, AX))
    top = AX + R_DRUM + 0.045 + 0.044 * BELL_R / 0.04 * math.cos(math.radians(36)) + BELL_R * math.sin(math.radians(36))
    print(f'Tachyon gun: {tris} triangles; {Y_BACK:.2f} to {Y_MZ1:.2f} m along Y ({Y_MZ1 - Y_BACK:.2f} m), '
          f'{2 * R_BEZ:.2f} m wide, ~{top:.2f} m tall.')
    pts = [mulib.P(y, R_BEZ, 2 * math.pi * k / 16, 0, AX) for y in (Y_BACK, Y_DF) for k in range(16)]
    pts += [mulib.P(y, R_MZ, 2 * math.pi * k / 12, 0, AX) for y in (Y_DF, Y_MZ1) for k in range(12)]
    pts += [Vector((x, y, 0)) for x in (-0.21, 0.21) for y in (-0.73, 0.57)]
    pts += [Vector((0, (Y_BACK + Y_DF) / 2, top)), Vector((0.2, (Y_BACK + Y_DF) / 2, top - 0.05)), Vector((-0.2, (Y_BACK + Y_DF) / 2, top - 0.05))]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*GREEN, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        hh = bpy_objects()
        def pose(k, hour, minute):
            def f():
                bsdf.inputs['Emission Strength'].default_value = k
                hh['hourHand'].rotation_euler = (0, math.radians(hour), 0)
                hh['minuteHand'].rotation_euler = (0, math.radians(minute), 0)
            return f
        mid = (0, 0.2, AX)
        mulib.render_previews(o['preview'], [
            ('tachyon-gun-back.png', (1.6, -3.4, 1.6), pose(3, 0, 0), (0, -0.1, AX)),
            ('tachyon-gun-dial.png', (0.5, -2.0, 0.65), pose(3, 120, 240), (0, Y_BACK, AX)),
            ('tachyon-gun-side.png', (4.2, 0.25, 0.8), pose(3, 0, 0), mid),
            ('tachyon-gun-front.png', (2.0, 3.6, 1.3), pose(3, 0, 0), mid),
        ])


def bpy_objects():
    import bpy
    return bpy.data.objects


main()
