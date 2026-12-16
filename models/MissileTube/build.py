"""LT-12 Adjustable Missile Tube (1.8.0): its texture atlas, and a placeholder model for the editor's part icon.

The tube itself is built in code (src/Core/MissileTube.cs) to the size and styles set in the editor; this paints the
one texture atlas every style uses, to the regions in that file's table (repeated below), and exports model.mu with
the default tube (0.35 m bore x 3 m, plain, hinged lid) as "placeholder" (the plugin hides it and builds its own).
placeholder.obj is that tube, written by the tests program:
    DOTNET_ROLL_FORWARD=Major dotnet run --project tests/FarFutureWeaponry.Tests.csproj -c Release -- --export-tubes build/tube_previews
(then copy build/tube_previews/placeholder.obj here). With --preview, every OBJ in build/tube_previews is rendered too.

Run with tools/model.py MissileTube. Writes model.mu, MissileTube.png (+_NRM).
Texture: 1024 x 1024, row 0 at the bottom (v = 0). Bobleft's dark palette with the BOBLEFT stencil.
"""
import glob, math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bpy
import numpy as np

import mulib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
N = 1024
SEED = 1208

# (u0, v0, u1, v1): the same table as src/Core/MissileTube.cs
REG = {
    'wall': (0.00, 0.50, 0.50, 1.00), 'rib': (0.50, 0.875, 1.00, 1.00), 'hazard': (0.50, 0.75, 1.00, 0.875),
    'armour': (0.50, 0.50, 0.75, 0.75), 'panel': (0.75, 0.50, 1.00, 0.75), 'bore': (0.00, 0.25, 0.25, 0.50),
    'hatch': (0.25, 0.25, 0.50, 0.50), 'petal': (0.50, 0.25, 0.75, 0.50), 'metal': (0.75, 0.25, 1.00, 0.50),
    'dark': (0.00, 0.00, 0.25, 0.25), 'cap': (0.25, 0.00, 0.50, 0.25), 'floor': (0.50, 0.00, 0.75, 0.25),
    'trim': (0.75, 0.00, 1.00, 0.25),
}


def px(name):
    u0, v0, u1, v1 = REG[name]
    return int(round(u0 * N)), int(round(v0 * N)), int(round(u1 * N)), int(round(v1 * N))


def texture(out):
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.4, np.float32); hg = np.zeros((N, N), np.float32)
    grain = mulib.value_noise(N, N, 48, SEED); fine = mulib.value_noise(N, N, 180, SEED + 1)
    streak = np.repeat(mulib.value_noise(64, N, 220, SEED + 2), N // 64, axis=0)   # brushing: fine across u, long along v

    def local(name):
        x0, y0, x1, y1 = px(name)
        yy, xx = np.mgrid[y0:y1, x0:x1]
        s = (xx - x0 + 0.5) / (x1 - x0); t = (yy - y0 + 0.5) / (y1 - y0)
        return (slice(y0, y1), slice(x0, x1)), s, t

    def fill(name, v, gloss, tint=(1.0, 1.0, 1.02), brushed=0.0, noise=0.08):
        sl, s, t = local(name)
        g = grain[sl]; f = fine[sl]; b = streak[sl]
        val = v * (1 - noise / 2 + noise * g) * (1 + brushed * (b - 0.5))
        alb[sl] = val[..., None] * np.array(tint, np.float32)
        gl[sl] = gloss * (0.85 + 0.3 * f)
        hg[sl] = g * 0.3 + b * brushed * 2
        return sl, s, t

    def bolt(sl, s, t, cs, ct, rad, aspect=1.0, v=0.55):
        d = np.hypot((s - cs) * aspect, t - ct)
        m = d < rad
        shade = np.clip(1.15 - 0.6 * ((s - cs) * aspect + (t - ct)) / rad, 0.6, 1.3)
        alb[sl][m] = (v * shade[m])[:, None] * np.array([1, 1, 1.02])
        hg[sl][m] = 3 + 2 * np.sqrt(np.clip(1 - (d[m] / rad) ** 2, 0, 1))
        gl[sl][m] = 0.6
        ring = (d >= rad) & (d < rad * 1.35)
        alb[sl][ring] *= 0.7

    def groove(sl, mask, depth=0.55):
        alb[sl][mask] *= depth
        hg[sl][mask] -= 2

    def stencil(sl, text, cx, cy, cell, colour, w, h):
        lay = np.zeros((h, w, 3), np.float32)
        width = (6 * len(text) - 1) * cell
        mulib.stencil(lay, text, cx * w - width / 2, cy * h, cell, cell, (1, 1, 1))
        m = lay[..., 0] > 0.5
        a = alb[sl]; a[m] = a[m] * 0.2 + np.array(colour) * 0.8; alb[sl] = a
        g = gl[sl]; g[m] = 0.3; gl[sl] = g

    # -- the wall: brushed gunmetal panels, a seam at the top and bottom with a row of rivets under it
    sl, s, t = fill('wall', 0.36, 0.45, brushed=0.18)
    groove(sl, (t < 0.012) | (t > 0.988), 0.45)
    alb[sl][(t >= 0.012) & (t < 0.02)] *= 1.15
    for k in range(16):
        for tt in (0.04, 0.96):
            bolt(sl, s, t, (k + 0.5) / 16, tt, 0.009)
    alb[sl] *= (0.9 + 0.1 * t)[..., None]       # a little grime low down

    # -- a rib: lower bevel (shadowed), face, upper bevel (lit), a bolt every eighth
    sl, s, t = fill('rib', 0.42, 0.55, brushed=0.1)
    alb[sl][t < 0.2] *= 0.7; alb[sl][t > 0.8] *= 1.18
    groove(sl, (np.abs(t - 0.2) < 0.012) | (np.abs(t - 0.8) < 0.012), 0.6)
    for k in range(8):
        bolt(sl, s, t, (k + 0.5) / 8, 0.5, 0.05, aspect=4.0)

    # -- hazard stripes: yellow and black at 45 degrees, worn at the edges
    sl, s, t = fill('hazard', 1.0, 0.35, noise=0.12)
    x = s * 512; y = t * 128
    yellow = ((x + y) // 40) % 2 == 0
    worn = fine[sl] > 0.82
    col = np.where(yellow[..., None], np.array([0.86, 0.66, 0.10]), np.array([0.07, 0.07, 0.075]))
    col = np.where(worn[..., None], np.array([0.33, 0.33, 0.34]), col)
    alb[sl] = col * (0.9 + 0.15 * grain[sl])[..., None]
    groove(sl, (t < 0.04) | (t > 0.96), 0.5)

    # -- an armour plate: raised, bevelled, four bolts
    sl, s, t = fill('armour', 0.40, 0.5, noise=0.12)
    d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
    bev = d < 0.06
    lit = (s + t) > 1
    alb[sl][bev & lit] *= 1.22; alb[sl][bev & ~lit] *= 0.72
    hg[sl] += np.clip(d / 0.06, 0, 1) * 4
    for cs in (0.12, 0.88):
        for ct in (0.12, 0.88):
            bolt(sl, s, t, cs, ct, 0.045)
    scuff = fine[sl] > 0.86
    alb[sl][scuff] *= 1.25

    # -- the canister's stencil panel: BOBLEFT over LT-12, a border line
    sl, s, t = fill('panel', 0.44, 0.45, noise=0.06)
    d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
    groove(sl, (d > 0.05) & (d < 0.065), 0.6)
    for cs in (0.08, 0.92):
        for ct in (0.08, 0.92):
            bolt(sl, s, t, cs, ct, 0.03)
    w = h = 256
    stencil(sl, 'BOBLEFT', 0.5, 0.72, 4.6, (0.80, 0.81, 0.78), w, h)
    stencil(sl, 'LT-12', 0.5, 0.42, 6.4, (0.80, 0.81, 0.78), w, h)
    stencil(sl, 'MISSILE TUBE', 0.5, 0.18, 2.6, (0.70, 0.71, 0.68), w, h)

    # -- the bore: dark, sooty, streaked
    sl, s, t = fill('bore', 0.14, 0.2, brushed=0.4, noise=0.25)
    alb[sl] *= (0.75 + 0.35 * grain[sl])[..., None]

    # -- the hatch top: a round plate in the square (corners plain), a ring of 12 bolts, a hazard ring, a cross brace
    sl, s, t = fill('hatch', 0.40, 0.5, noise=0.1)
    r = np.hypot(s - 0.5, t - 0.5)
    groove(sl, (r > 0.475) & (r < 0.49), 0.5)
    haz = (r > 0.31) & (r < 0.345)
    ang = np.arctan2(t - 0.5, s - 0.5)
    stripe = (np.floor((ang / (2 * np.pi) + 0.5) * 36 + r * 20) % 2) == 0
    hz = alb[sl]
    hz[haz & stripe] = np.array([0.86, 0.66, 0.10]); hz[haz & ~stripe] = np.array([0.07, 0.07, 0.075])
    alb[sl] = hz
    brace = ((np.abs(s - 0.5) < 0.035) | (np.abs(t - 0.5) < 0.035)) & (r < 0.29)
    alb[sl][brace] *= 1.18; hg[sl][brace] += 2
    for k in range(12):
        a = 2 * math.pi * k / 12
        bolt(sl, s, t, 0.5 + 0.41 * math.cos(a), 0.5 + 0.41 * math.sin(a), 0.022)
    bolt(sl, s, t, 0.5, 0.5, 0.06, v=0.5)

    # -- an iris petal: u across, v from the centre (0) to the rim (1); a groove down the middle, bolts by the rim
    sl, s, t = fill('petal', 0.41, 0.5, noise=0.1)
    groove(sl, np.abs(s - 0.5) < 0.008, 0.65)
    alb[sl][(t > 0.9)] *= 0.85
    for cs in (0.3, 0.5, 0.7):
        bolt(sl, s, t, cs, 0.83, 0.03)
    chev = (np.abs(np.abs(s - 0.5) - (t - 0.45) * 0.6) < 0.025) & (t > 0.45) & (t < 0.65)
    alb[sl][chev] = np.array([0.80, 0.62, 0.12])

    # -- plain steel (rails, hinges, bars), bright at the edges; dark (undersides, the base); trim (collars and lip)
    sl, s, t = fill('metal', 0.48, 0.65, brushed=0.15)
    d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
    alb[sl][d < 0.05] *= 1.15
    fill('dark', 0.19, 0.3, noise=0.15)
    fill('trim', 0.31, 0.5, brushed=0.12)

    # -- the blow-out cap: frangible, a muted orange-red with six score lines and a bolted rim
    sl, s, t = fill('cap', 0.5, 0.4, tint=(0.95, 0.42, 0.22), noise=0.12)
    r = np.hypot(s - 0.5, t - 0.5); ang = np.arctan2(t - 0.5, s - 0.5)
    for k in range(6):
        a = math.pi * k / 3
        line = (np.abs(np.sin(ang - a)) * r < 0.006) & (np.cos(ang - a) > 0) & (r < 0.4)
        groove(sl, line, 0.5)
    groove(sl, (r > 0.44) & (r < 0.455), 0.5)
    for k in range(16):
        a = 2 * math.pi * k / 16
        bolt(sl, s, t, 0.5 + 0.475 * math.cos(a), 0.5 + 0.475 * math.sin(a), 0.014)
    stencil(sl, 'BOBLEFT', 0.5, 0.5, 3.0, (0.95, 0.88, 0.75), 256, 256)

    # -- the floor's ejector pad: concentric grooves round a centre plate
    sl, s, t = fill('floor', 0.26, 0.3, noise=0.12)
    r = np.hypot(s - 0.5, t - 0.5)
    for rr in (0.12, 0.22, 0.32, 0.42):
        groove(sl, np.abs(r - rr) < 0.008, 0.55)
    alb[sl][r < 0.12] *= 1.3

    main = mulib.save_png('MissileTube', np.clip(alb, 0, 1), out, alpha=np.clip(gl, 0, 1))
    nrm = mulib.save_png('MissileTube_NRM', mulib.normal_map(hg, 0.6), out, data=True)
    return main, nrm


def import_obj(path):
    before = set(bpy.data.objects)
    bpy.ops.wm.obj_import(filepath=path, forward_axis='Y', up_axis='Z')
    return [o for o in bpy.data.objects if o not in before]


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm = texture(out)
    mat = mulib.ksp_material('MissileTube', tex, nrm, None, spec=0.35, shininess=0.4)
    model = mulib.root('model')
    obs = import_obj(os.path.join(HERE, 'placeholder.obj'))
    for ob in obs:
        ob.data.materials.clear(); ob.data.materials.append(mat)
    bpy.context.view_layer.objects.active = obs[0]
    for ob in obs: ob.select_set(True)
    bpy.ops.object.join()
    ph = bpy.context.view_layer.objects.active
    ph.name = 'placeholder'; ph.data.name = 'placeholder'
    ph.parent = model
    bpy.ops.object.shade_flat()
    mulib.box_collider(model, (-0.40, -0.40, 0), (0.40, 0.40, 3.0))
    print('placeholder tris', sum(len(p.vertices) - 2 for p in ph.data.polygons))
    mulib.export(model, os.path.join(out, 'model.mu'))

    if o['preview']:
        prev = os.path.abspath(o['preview'])
        mulib.render_previews(prev, [('placeholder.png', (4.0, -5.0, 3.5), None, (0, 0, 1.5))])
        for f in sorted(glob.glob(os.path.join(ROOT, 'build', 'tube_previews', '*.obj'))):
            name = os.path.splitext(os.path.basename(f))[0]
            for ob in list(bpy.data.objects):
                if ob.type == 'MESH' and ob.name != 'collider': bpy.data.objects.remove(ob)
            got = import_obj(f)
            for ob in got:
                ob.data.materials.clear(); ob.data.materials.append(mat)
            lo = np.min([np.array(ob.bound_box).min(0) for ob in got], 0); hi = np.max([np.array(ob.bound_box).max(0) for ob in got], 0)
            c = (lo + hi) / 2; size = float(np.max(hi - lo))
            mulib.render_previews(prev, [
                (name + '.png', tuple(c + np.array([0.9, -1.2, 0.75]) * size * 1.25), None, tuple(c)),
                (name + '_top.png', tuple(c + np.array([0.35, -0.5, 1.3]) * size * 0.9), None, (c[0], c[1], hi[2] - 0.1 * size)),
            ], size=600, samples=24)


main()
