"""Living Flesh Missile: the MM-40 Exocet anti-ship missile from North Kerbin Dynamics Renewed (model by Harpwner,
CC BY-SA 4.0; its shape unchanged), skinned in living flesh, as the design asks ("the same model from another
missile; make all the textures look like living flesh"): wet dark-red skin with paler patches, dark purple veins that
glow faintly (the emissive map), pores and bumps. A little of the Exocet's own shading (its panel lines and bands)
shows through, so it still reads as a missile. Small fleshy bulges ("growths") and eyes in lidded sockets ("eyes",
their own material and texture after FFW's flesh eyes) sit sunk into the skin, clear of the seeker and the rail's line
on top. Ten "tendril" points (six evenly round the tail, two either side of each lower wing root, mirrored left and
right) are where ModuleFFWTendrils grows its long trailing tendrils; its old particle exhaust is replaced by
boostTransform and exhaustTransform points at the tail.

Run with tools/model.py LivingFleshMissile. Needs NKDR 0.1.1 unpacked next to BDArmory Lite (as
tools/import_assets.py). Writes model.mu, LivingFleshMissile.png, LivingFleshEye.png (+_NRM, _Emissive each),
LivingFlesh.png (+_NRM, _Emissive): the growths the missile leaves on
craft and the tendrils use the same textures.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..'))
import bpy
import numpy as np
from mathutils import Vector
import mulib

EXOCET = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', 'BDArmory Lite', 'North_Kerbin_Dynamic_Renewed-0.1.1',
                                       'gameData', 'NKDR', 'parts', 'Exocet'))
# The tendrils' roots (Blender: +Y forward, +Z up): (y, r, angle from +X towards +Z, degrees). Laid out mirrored left and
# right: six evenly round the tail cone behind the fins (none straight up, where the rail runs), and two under each
# lower wing root (either side of it).
TENDRILS = [(-2.29, 0.17, a) for a in (0, 60, 120, 180, 240, 300)] + \
           [(-1.25, 0.17, a) for a in (203, 247, 293, 337)]
# The body (the Exocet's): a 36-sided cylinder of radius 0.183 from y -2.26 to 1.97, the seeker's cone ahead of it;
# wings in an X (45, 135, 225, 315 deg) with roots from y -1.36 to -0.26, tail fins (same angles) y -2.26 to -2.05.
# The rail's node is on top (y -0.1): everything below keeps 55-125 deg (the top) clear.
BODY_R = 0.183
# Fleshy bulges: (y, angle, radius); 8-12 cm across, 4-6 cm proud, sunk into the skin.
BULGES = [(1.75, 170, 0.045), (1.05, 25, 0.05), (0.75, 205, 0.04), (0.35, 340, 0.055), (-0.05, 190, 0.04),
          (0.6, 268, 0.05), (-1.65, 270, 0.05), (-1.9, 10, 0.04), (-0.8, 180, 0.045), (1.45, 300, 0.04),
          (-1.8, 155, 0.04)]
# Eyes: (y, angle, the ball's radius); 3.6-5 cm balls in fleshy lids.
EYES = [(1.55, 15, 0.024), (1.35, 200, 0.02), (0.55, 160, 0.022), (0.2, 270, 0.025), (-0.6, 0, 0.018),
        (-1.75, 200, 0.02), (0.9, 330, 0.018)]
Y_TAIL = -2.335


def read_mbm(path):
    """KSP's own texture format: a 20-byte header (magic, width, height, type, bits), then the pixels, bottom row first."""
    raw = np.fromfile(path, np.uint8)
    w, h, bits = (int(x) for x in np.frombuffer(raw[4:20].tobytes(), '<u4')[[0, 1, 3]])
    ch = bits // 8
    return raw[20:20 + w * h * ch].reshape(h, w, ch).astype(np.float32) / 255


def blur(a, k):
    """A box blur k pixels wide, twice (near-Gaussian), wrapping at the edges."""
    for _ in range(2):
        for ax in (0, 1):
            a = sum(np.roll(a, d, axis=ax) for d in range(-(k // 2), k // 2 + 1)) / (2 * (k // 2) + 1)
    return a


def flesh_texture(out, detail=None):
    N = 1024
    n1 = mulib.value_noise(N, N, 6, 71); n2 = mulib.value_noise(N, N, 20, 72)
    n3 = blur(mulib.value_noise(N, N, 60, 73), 9); n4 = blur(mulib.value_noise(N, N, 110, 74), 7)
    # Veins: the ridges of two noises (where they cross 0.5), thin and branching.
    vein = (1 - np.abs(2 * mulib.value_noise(N, N, 14, 75) - 1)) ** 10 + 0.6 * (1 - np.abs(2 * mulib.value_noise(N, N, 34, 76) - 1)) ** 14
    vein = np.clip(vein, 0, 1)
    base, pink, veinc = np.array([0.46, 0.07, 0.08]), np.array([0.78, 0.32, 0.33]), np.array([0.30, 0.04, 0.16])
    t = np.clip((n1 * 0.6 + n2 * 0.4 - 0.35) * 2, 0, 1)
    alb = base * (1 - t)[..., None] + pink * t[..., None]
    alb = alb * (0.8 + 0.35 * n3)[..., None]
    alb = alb * (1 - vein)[..., None] + veinc * vein[..., None]
    spots = np.clip((n4 - 0.66) * 4, 0, 1) ** 1.5               # pores (soft)
    alb = alb * (1 - 0.35 * spots)[..., None]
    gloss = 0.55 + 0.35 * n2                                     # wet
    height = n3 * 3 + vein * 4 - spots * 1.2
    em = np.array([0.55, 0.04, 0.05]) * (vein * 0.8)[..., None]
    plain = mulib.save_png('LivingFlesh', np.clip(alb, 0, 1), out, alpha=gloss)     # (the growths)
    nrm = mulib.save_png('LivingFlesh_NRM', mulib.normal_map(height, 0.6), out, data=True)
    glow = mulib.save_png('LivingFlesh_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    skin = plain
    if detail is not None:
        # The missile's own light and shade (normalised), resampled to the flesh's size, darkening the flesh a little.
        h, w = detail.shape
        ys = (np.arange(N) * h // N); xs = (np.arange(N) * w // N)
        d = detail[ys][:, xs]
        d = (d - d.mean()) / max(1e-3, d.std())
        skin = mulib.save_png('LivingFleshMissile', np.clip(alb * np.clip(1 + 0.12 * d, 0.6, 1.25)[..., None], 0, 1), out, alpha=gloss)
    return plain, skin, nrm, glow


def eye_texture(out):
    """The eyeball (v = angle from the front / pi, u round it), as FFW's FleshGrowth.EyeTexture: a dark pupil, a
    yellow-to-orange streaked iris with a dark rim, a bloodshot white going pink towards the back. The emissive map
    lights the iris a little (the part's heartbeat glow)."""
    W = H = 256
    v = (np.arange(H) / (H - 1))[:, None] * np.ones((1, W)); u = np.ones((H, 1)) * (np.arange(W) / (W - 1))[None, :]
    ang = v * 180
    alb = np.zeros((H, W, 3), np.float32) + np.array([0.93, 0.88, 0.8])
    rng = np.random.default_rng(99)
    for va in rng.random(12):
        wob = va + 0.015 * np.sin(v * 40 + va * 20)
        d = np.abs(u - wob); d = np.minimum(d, 1 - d)
        vein = np.clip(1 - d * 130, 0, 1) * np.clip((ang - 40) / 50, 0, 1)
        alb = alb * (1 - 0.8 * vein[..., None]) + np.array([0.7, 0.08, 0.08]) * 0.8 * vein[..., None]
    back = np.clip((ang - 70) / 60, 0, 1)[..., None]
    alb = alb * (1 - back) + np.array([0.75, 0.35, 0.35]) * back
    k = np.clip((ang - 9) / 21, 0, 1)[..., None]
    streak = (0.8 + 0.2 * np.sin(u * np.pi * 2 * 23) * np.sin(u * np.pi * 2 * 7 + 1))[..., None]
    iris = (np.array([1, 0.75, 0.1]) * (1 - k) + np.array([0.75, 0.25, 0.02]) * k) * streak
    iris = np.where((ang > 27)[..., None], iris * 0.4, iris)
    alb = np.where((ang < 30)[..., None], iris, alb)
    alb = np.where((ang < 9)[..., None], np.array([0.02, 0.01, 0.01]), alb)
    em = np.where(((ang >= 9) & (ang < 27))[..., None], iris * 0.5, 0.0)
    tex = mulib.save_png('LivingFleshEye', np.clip(alb, 0, 1), out, alpha=np.full((H, W), 0.9, np.float32))
    nrm = mulib.save_png('LivingFleshEye_NRM', np.full((16, 16, 3), (0.5, 0.5, 1.0), np.float32), out, data=True)
    glow = mulib.save_png('LivingFleshEye_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return tex, nrm, glow


def frame(y, a):
    """The point on the skin at (y, angle a, radians) and its frame: n out of the skin, f forward along it, s across."""
    n = Vector((math.cos(a), 0, math.sin(a))); f = Vector((0, 1, 0)); s_ = n.cross(f)
    return Vector((0, y, 0)) + n * BODY_R, n, f, s_


def lump(d, seed, amp):
    """A smooth bumpy factor for direction d (a few low sine products: lumpy, not spiky)."""
    return 1 + amp * (math.sin(d.x * 5.1 + seed) * math.sin(d.y * 4.3 + seed * 1.7) * math.sin(d.z * 4.7 + seed * 0.6) +
                      0.35 * math.sin(d.x * 7.3 + seed * 2.1) * math.sin(d.y * 6.1 + seed) * math.sin(d.z * 6.7 + 1))


def ball(b, centre, axes, radii, uvf, sides=16, rings=10, bump=None):
    """A closed sphere about axes (f, s, n): n its front pole. uvf(d, th, ph) -> uv for the unit direction d (in
    (f, s, n)), th from the front, ph round it. bump(d) scales the radius."""
    f, s_, n = axes
    def pt(th, ph):
        d = Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)))
        k = bump(d) if bump else 1
        return centre + (f * d.x * radii[0] + s_ * d.y * radii[1] + n * d.z * radii[2]) * k, d
    grid = []
    for r in range(1, rings):
        th = math.pi * r / rings
        grid.append([pt(th, 2 * math.pi * j / sides) for j in range(sides)])
    vs = [[b.v(p) for p, _ in row] for row in grid]
    for r in range(rings - 2):
        for j in range(sides):
            j2 = (j + 1) % sides
            th0, th1 = math.pi * (r + 1) / rings, math.pi * (r + 2) / rings
            ph0, ph1 = 2 * math.pi * j / sides, 2 * math.pi * (j + 1) / sides
            q = [vs[r][j], vs[r + 1][j], vs[r + 1][j2], vs[r][j2]]
            uv = [uvf(grid[r][j][1], th0, ph0), uvf(grid[r + 1][j][1], th1, ph0), uvf(grid[r + 1][j2][1], th1, ph1), uvf(grid[r][j2][1], th0, ph1)]
            b.face(q, uv, True, sum((v.co for v in q), Vector()) / 4 - centre)
    for pole, row, th_p, th_r in ((0.0, 0, 0.0, math.pi / rings), (math.pi, -1, math.pi, math.pi * (rings - 1) / rings)):
        p, d = pt(pole, 0)
        c = b.v(p)
        for j in range(sides):
            j2 = (j + 1) % sides
            ph0, ph1 = 2 * math.pi * j / sides, 2 * math.pi * (j + 1) / sides
            b.face([c, vs[row][j], vs[row][j2]], [uvf(d, th_p, (ph0 + ph1) / 2), uvf(grid[row][j][1], th_r, ph0), uvf(grid[row][j2][1], th_r, ph1)],
                   True, (c.co + vs[row][j].co + vs[row][j2].co) / 3 - centre)


def flesh_uv(seed):
    """UVs for a growth: a small patch of the flesh texture, planar across the growth (a different patch each)."""
    rng = np.random.default_rng(seed)
    u0, v0 = rng.uniform(0.15, 0.85, 2)
    return lambda d, th, ph: (u0 + 0.06 * d.x, v0 + 0.06 * d.y)


def growths(b):
    """The bulges: lumpy squashed blisters, their bottoms sunk a centimetre or two into the skin."""
    for k, (y, a, r) in enumerate(BULGES):
        p, n, f, s_ = frame(y, math.radians(a))
        radii = (r * (1.05 + 0.1 * math.sin(k * 1.3)), r * (0.95 + 0.1 * math.cos(k * 2.1)), r * 0.8)
        ball(b, p + n * (r * 0.3), (f, s_, n), radii, flesh_uv(100 + k), 16, 11, lambda d, k=k: lump(d, k * 2.7, 0.2))


def eyes(fb, eb):
    """The eyes: a ball (its own material) sunk in a fleshy lid: a lumpy ring round it, its lip over the ball's edge."""
    for k, (y, a, re) in enumerate(EYES):
        p, n, f, s_ = frame(y, math.radians(a))
        c = p + n * (re * 0.2)
        # (gazing out, turned a little forward or back and sideways)
        g = (n + f * 0.25 * math.sin(k * 2.3) + s_ * 0.2 * math.cos(k * 1.7)).normalized()
        gf = (f - g * f.dot(g)).normalized(); gs = g.cross(gf)
        ball(eb, c, (gf, gs, g), (re, re, re), lambda d, th, ph: (ph / (2 * math.pi), th / math.pi), 16, 12)
        # The lid: revolved round n (profile: (distance out from the skin, radius)), lumpy round its rim.
        prof = [(-0.012, re * 1.75), (re * 0.25, re * 1.55), (re * 0.6, re * 1.25), (re * 0.8, re * 1.0),
                (re * 0.72, re * 0.86), (re * 0.45, re * 0.8)]
        seg = 16
        uvf = flesh_uv(200 + k)
        rows = []
        for h, r in prof:
            row = []
            for j in range(seg):
                ph = 2 * math.pi * j / seg
                w = 1 + 0.12 * math.sin(ph * 3 + k) * math.sin(ph * 2 + k * 0.7)
                row.append(fb.v(p + n * h + (f * math.cos(ph) + s_ * math.sin(ph)) * r * w))
            rows.append(row)
        for i in range(len(prof) - 1):
            for j in range(seg):
                j2 = (j + 1) % seg
                q = [rows[i][j], rows[i][j2], rows[i + 1][j2], rows[i + 1][j]]
                uv = [uvf((v.co - p) / (re * 2), 0, 0) for v in q]
                # (outward: away from the eye's axis on the outer slope, up on the rim, towards it under the lip)
                mid = sum((v.co for v in q), Vector()) / 4; ax = p + n * (mid - p).dot(n)
                fb.face(q, uv, True, mid - ax if i < 3 else (n if i == 3 else ax - mid))


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    px = read_mbm(os.path.join(EXOCET, 'Exocet.mbm'))
    luma = px[..., 0] * 0.3 + px[..., 1] * 0.59 + px[..., 2] * 0.11
    plain, skin, nrm, glow = flesh_texture(out, luma)
    mat = mulib.ksp_material('LivingFleshMissile', skin, nrm, glow, spec=0.6, shininess=0.55)

    from io_object_mu.import_mu import import_mu
    collection = bpy.context.view_layer.active_layer_collection.collection
    model, _ = import_mu(collection, os.path.join(EXOCET, 'model.mu'), True, False, False)
    model.location = (0, 0, 0)          # (the importer puts it off to one side)
    # Its own exhaust (old-style particles) and node marker go: FFW's exhaust points take their place.
    gone = {c.name for ob in model.children_recursive if ob.name.startswith(('exhaust', 'GameObject'))
            for c in [ob] + list(ob.children_recursive)}
    for nm in gone: bpy.data.objects.remove(bpy.data.objects[nm], do_unlink=True)
    meshes = 0
    for ob in [model] + list(model.children_recursive):
        if ob.type == 'MESH' and len(ob.data.materials) > 0:      # (renderers only: colliders have none)
            ob.data.materials.clear(); ob.data.materials.append(mat); meshes += 1
        elif ob.type == 'MESH':
            ob.hide_render = True                                         # (its collider: not in the previews)
    print(f'Living Flesh: Exocet model, {meshes} mesh(es) re-skinned.')
    etex, enrm, eglow = eye_texture(out)
    emat = mulib.ksp_material('LivingFleshEye', etex, enrm, eglow, spec=0.9, shininess=0.9)
    fb = mulib.Builder(); growths(fb); eb = mulib.Builder(); eyes(fb, eb)
    print(f'Living Flesh: growths and lids {fb.tris()} triangles, eyeballs {eb.tris()}.')
    mulib.mesh_object('growths', fb.bm, mat, model)
    mulib.mesh_object('eyes', eb.bm, emat, model)
    for nm in ('boostTransform', 'exhaustTransform'):
        mulib.empty(nm, model, (0, Y_TAIL - 0.02, 0), (math.radians(90), 0, 0))
    for y, r, a in TENDRILS:
        a = math.radians(a)
        # (its up, Unity's, along Blender's +Z turned outward)
        mulib.empty('tendril', model, (r * math.cos(a), y, r * math.sin(a)), (0, math.pi / 2 - a, 0))
    mulib.export(model, os.path.join(out, 'model.mu'))
    for leftover in ('texture', 'Exocet', 'ExpTex2', 'srbsmoke'):
        p = os.path.join(out, leftover + '.png')
        if os.path.exists(p): os.remove(p)
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 2.0
        eb_ = emat.node_tree.nodes['Principled BSDF']; eb_.inputs['Metallic'].default_value = 0.0; eb_.inputs['Roughness'].default_value = 0.2
        # (preview only, after the export: the tendrils as they stream back in flight, ModuleFFWTendrils' work in game)
        for k, (y, r, a) in enumerate(TENDRILS):
            a = math.radians(a); out_ = Vector((math.cos(a), 0, math.sin(a)))
            length = 1.5 + (k * 0.37) % 1.0
            pts = [Vector((r * math.cos(a), y, r * math.sin(a))) + out_ * 0.05]
            for i in range(1, 16):
                s_ = i / 15
                pts.append(pts[0] + Vector((0, -length * s_, 0)) + out_ * 0.25 * s_ +
                           Vector((math.sin(a) * -1, 0, math.cos(a))) * 0.18 * math.sin(s_ * 6 + k) * s_)
            for i in range(len(pts) - 1):
                tb = mulib.Builder()
                mulib.tube(tb, [pts[i], pts[i + 1]], 0.05 * (1 - 0.72 * i / 14), (0.3, 0.3), sides=10)
                mulib.mesh_object('tendril preview', tb.bm, mat, model)
        mulib.render_previews(o['preview'], [
            ('flesh-side.png', (12.0, -0.6, 1.5), None, (0, -0.6, 0)),
            ('flesh-front.png', (1.8, 3.2, 0.9), None, (0, 1.0, 0)),
            ('flesh-rear.png', (-3.0, -6.0, 1.2), None, (0, -2.4, -0.2)),
            ('flesh-under.png', (-5.0, -1.0, -6.0), None, (0, -0.3, 0)),
            ('flesh-top.png', (2.0, 0.5, 9.0), None, (0, -0.3, 0)),
            ('flesh-eye.png', (0.55, 1.2, 0.2), None, (0.15, 1.55, 0.05)),
            ('flesh-bulge.png', (0.9, -0.1, -0.35), None, (0.17, 0.35, -0.06)),
        ])


main()
