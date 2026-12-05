"""Living Flesh Missile: the MM-40 Exocet anti-ship missile from North Kerbin Dynamics Renewed (model by Harpwner,
CC BY-SA 4.0; its shape unchanged), skinned in living flesh, as the design asks ("the same model from another
missile; make all the textures look like living flesh"): wet dark-red skin with paler patches, dark purple veins that
glow faintly (the emissive map), pores and bumps. A little of the Exocet's own shading (its panel lines and bands)
shows through, so it still reads as a missile. Five "tendril" points (three round the tail, two under the wing
roots) are where ModuleFFWTendrils grows its long trailing tendrils; its old particle exhaust is replaced by
boostTransform and exhaustTransform points at the tail.

Run with tools/model.py LivingFleshMissile. Needs NKDR 0.1.1 unpacked next to BDArmory Lite (as
tools/import_assets.py). Writes model.mu, LivingFlesh.png (+_NRM, _Emissive): the growths the missile leaves on
craft and the tendrils use the same textures.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..'))
import bpy
import numpy as np
import mulib

EXOCET = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', 'BDArmory Lite', 'North_Kerbin_Dynamic_Renewed-0.1.1',
                                       'gameData', 'NKDR', 'parts', 'Exocet'))
# The tendrils' roots (Blender: +Y forward, +Z up): (y, r, angle from +X towards +Z, degrees). The tail between the
# fins (both sides and underneath: none on top, where the rail is), and under the body by the lower wings' roots.
TENDRILS = [(-2.2, 0.17, 0), (-2.2, 0.17, 180), (-2.2, 0.17, 270), (-1.35, 0.16, 250), (-1.35, 0.16, 290)]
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
        # (preview only, after the export: the tendrils as they stream back in flight, ModuleFFWTendrils' work in game)
        from mathutils import Vector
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
        ])


main()
