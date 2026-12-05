"""Living Flesh Missile: the Telemetry Leech's model (models/LeechMissile/build.py, unchanged geometry) skinned in
living flesh, as the design asks ("the same model from another missile; make all the textures look like living
flesh"): wet dark-red skin with paler patches, dark purple veins that glow faintly (the emissive map), pores and
bumps. The texture is uniform, so whatever part of the atlas a face maps to, it's flesh.

Run with tools/model.py LivingFleshMissile. Writes model.mu, LivingFlesh.png (+_NRM, _Emissive).
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..'))
import numpy as np
import mulib

LEECH = os.path.join(HERE, '..', 'LeechMissile', 'build.py')


def blur(a, k):
    """A box blur k pixels wide, twice (near-Gaussian), wrapping at the edges."""
    for _ in range(2):
        for ax in (0, 1):
            a = sum(np.roll(a, d, axis=ax) for d in range(-(k // 2), k // 2 + 1)) / (2 * (k // 2) + 1)
    return a


def flesh_texture(out):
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
    tex = mulib.save_png('LivingFlesh', np.clip(alb, 0, 1), out, alpha=gloss)
    nrm = mulib.save_png('LivingFlesh_NRM', mulib.normal_map(height, 0.6), out, data=True)
    glow = mulib.save_png('LivingFlesh_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    return tex, nrm, glow


# The Leech's build without running it, its texture swapped for flesh; then its main().
code = open(LEECH, encoding='utf-8').read()
assert code.rstrip().endswith('main()')
ns = {'__file__': LEECH, '__name__': 'leech'}
exec(compile(code.rstrip()[:-len('main()')], LEECH, 'exec'), ns)
ns['texture'] = flesh_texture
ns['main']()
