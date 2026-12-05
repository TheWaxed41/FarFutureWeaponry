"""Living Flesh Missile: a plain missile, BDArmory Lite's AIM-120 AMRAAM (its model unchanged), skinned in living
flesh, as the design asks ("the same model from another missile; make all the textures look like living flesh"):
wet dark-red skin with paler patches, dark purple veins that glow faintly (the emissive map), pores and bumps. A
little of the AMRAAM's own shading (its panel lines and bands) shows through, so it still reads as a missile.

Run with tools/model.py LivingFleshMissile. Needs BDArmory 1.13.1 unpacked next to BDArmory Lite (as
tools/import_assets.py). Writes model.mu, LivingFlesh.png (+_NRM, _Emissive): the growths the missile leaves on
craft use the same textures.
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..'))
import bpy
import numpy as np
import mulib

AMRAAM = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', 'BDArmory Lite', 'BDArmory-1.13.1', 'BDArmory',
                                       'Distribution', 'GameData', 'BDArmory', 'Parts', 'aim-120'))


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
    src = bpy.data.images.load(os.path.join(AMRAAM, 'texture.png'))
    w, h = src.size
    px = np.array(src.pixels[:], np.float32).reshape(h, w, 4)
    luma = px[..., 0] * 0.3 + px[..., 1] * 0.59 + px[..., 2] * 0.11
    plain, skin, nrm, glow = flesh_texture(out, luma)
    mat = mulib.ksp_material('LivingFleshMissile', skin, nrm, glow, spec=0.6, shininess=0.55)

    from io_object_mu.import_mu import import_mu
    collection = bpy.context.view_layer.active_layer_collection.collection
    model, _ = import_mu(collection, os.path.join(AMRAAM, 'model.mu'), True, False, False)
    meshes = 0
    for ob in [model] + list(model.children_recursive):
        if ob.type == 'MESH' and len(ob.data.materials) > 0:      # (renderers only: colliders have none)
            ob.data.materials.clear(); ob.data.materials.append(mat); meshes += 1
    print(f'Living Flesh: AMRAAM model, {meshes} mesh(es) re-skinned.')
    mulib.export(model, os.path.join(out, 'model.mu'))
    for leftover in ('texture',):
        p = os.path.join(out, leftover + '.png')
        if os.path.exists(p): os.remove(p)
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mat.node_tree.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 2.0
        mulib.render_previews(o['preview'], [
            ('flesh-side.png', (5.0, 0.0, 1.0), None, (0, 0, 0)),
            ('flesh-front.png', (1.4, 2.6, 0.7), None, (0, 1.0, 0)),
            ('flesh-rear.png', (-1.4, -2.8, 0.8), None, (0, -1.0, 0)),
        ])


main()
