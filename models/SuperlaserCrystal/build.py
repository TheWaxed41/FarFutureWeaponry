"""TB-K Amplification Crystal: the superlaser's amplification crystal, a separate part placed into the Amplification
Chamber (SuperlaserChamber) on the chamber's central node.

A large green crystal: a hexagonal prism with pointed hexagonal-pyramid ends, 2.0 m long, 1.0 m across its corners
(0.866 m across its flats). Round it, where the chamber's two hexagonal clamp collars grip it (z = +-0.28), sit two
metal ferrules: a dark hexagonal sleeve (z +-0.205..+-0.355) between two pale bolted lips (0.035 m tall, standing proud of
the sleeve), so the collar closes on the sleeve between the lips and its six jaws bear on the sleeve's corners.

Run with tools/model.py SuperlaserCrystal. Writes model.mu, SuperlaserCrystal.png (+_NRM, _Emissive) and
SuperlaserCrystalMount.png (+_NRM). Uses models/SuperlaserShaft/slkit.py (the beam-path superlaser parts' kit).

Axes (Blender): the crystal's long axis is Blender Z (KSP/Unity Y), centred on the origin: tips at z = +-1.0, the
straight prism from z = -0.4 to 0.4 (corner radius 0.5, apothem 0.433), its corners at 0, 60, 120... deg from +X.
The ferrules: sleeve apothem 0.45 (corner radius 0.520), lips apothem 0.485 (corner radius 0.560) at z +-0.17..+-0.205
and +-0.355..+-0.39. Attach node (config): at the origin, pointing KSP -Y; surface attach at the origin.
Transforms: "model" (root) > "SuperlaserCrystal" (the static mesh: the two ferrules), "crystal" (glow group and the
crystal's switch: an empty at the origin, identity) > "crystalGem" (the gem only). Collider: "collider" (convex, the
gem and the ferrules' lips).
Materials: "SuperlaserCrystal" on the gem (KSP/Emissive/Bumped Specular, a pale near-white texture tinted green by
_Color (0.45, 1.0, 0.55, 1) and _EmissiveColor (0.21, 0.6, 0.27, 1), so code can recolour it by setting those two;
the texture (256 x 256) maps onto every facet whole: faint streaks along the crystal, brighter facet edges).
"SuperlaserCrystalMount" on the ferrules (KSP/Bumped Specular, slkit's swatch atlas, 1024 x 1024).

Importable (the chamber's assembly preview uses build_crystal and backface_check); main() runs only as a script.
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserShaft'))
import bpy
import numpy as np
import slkit as S
from slkit import K, mulib
from mathutils import Vector

PART = 'SuperlaserCrystal'
MOUNT = 'SuperlaserCrystalMount'
TINT = (0.45, 1.0, 0.55)
EMISSIVE = (0.35 * 0.6, 1.0 * 0.6, 0.45 * 0.6)
CRYSTAL = [(-1.0, 0.0), (-0.62, 0.34), (-0.40, 0.5), (0.40, 0.5), (0.62, 0.34), (1.0, 0.0)]   # (z, corner radius)
HEX = math.cos(math.pi / 6)
GRIP = 0.28                                     # the chamber's clamp collars' centres (|z|)
AI, AS, AL = 0.42, 0.45, 0.485                  # ferrule apothems: bore (inside the gem), sleeve, lips
LIPS = (0.17, 0.205, 0.355, 0.39)               # ferrule (|z|): lip, sleeve from, sleeve to, lip


def crystal_texture(out):
    n = 256
    yy, xx = np.mgrid[0:n, 0:n]
    s = (xx + 0.5) / n; t = (yy + 0.5) / n
    d = np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t))
    edge = np.clip(1 - d / 0.07, 0, 1) ** 2
    streak = mulib.value_noise(n, n, 6, 77)[:, :] * 0.6 + mulib.value_noise(n, n, 24, 78) * 0.4
    streak = np.repeat(streak[n // 2:n // 2 + 1, :], n, axis=0) * 0.7 + mulib.value_noise(n, n, 10, 79) * 0.3
    alb = np.zeros((n, n, 3), np.float32)
    v = 0.72 + 0.18 * streak + 0.12 * edge
    alb[:] = v[..., None] * np.array((0.96, 1.0, 0.97)) if TINT[1] == 1.0 else v[..., None]
    em = np.clip(0.45 + 0.35 * streak + 0.5 * edge, 0, 1)[..., None] * np.ones(3)
    gloss = np.full((n, n), 0.95, np.float32)
    hg = np.clip(d / 0.03, 0, 1) * 2
    tex = mulib.save_png(PART, np.clip(alb, 0, 1), out, alpha=gloss)
    nrm = mulib.save_png(PART + '_NRM', mulib.normal_map(hg, 0.5), out, data=True)
    glow = mulib.save_png(PART + '_Emissive', em.astype(np.float32), out)
    return tex, nrm, glow


def crystal_material(out):
    tex, nrm, glow = crystal_texture(out)
    mat = mulib.ksp_material(PART, tex, nrm, glow, spec=0.9, shininess=0.9)
    for it in mat.mumatprop.color.properties:
        if it.name == '_Color': it.value = (*TINT, 1)
        if it.name == '_EmissiveColor': it.value = (*EMISSIVE, 1)
    # previews: the texture times the tint, glowing
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    tn = [n for n in nt.nodes if n.type == 'TEX_IMAGE' and n.image == tex][0]
    mix = nt.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
    mix.inputs[2].default_value = (*TINT, 1)
    nt.links.new(tn.outputs['Color'], mix.inputs[1]); nt.links.new(mix.outputs[0], bsdf.inputs['Base Color'])
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
    m2 = nt.nodes.new('ShaderNodeMixRGB'); m2.blend_type = 'MULTIPLY'; m2.inputs[0].default_value = 1
    m2.inputs[2].default_value = (*[e / 0.6 for e in EMISSIVE], 1)
    nt.links.new(te.outputs['Color'], m2.inputs[1]); nt.links.new(m2.outputs[0], bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = 1.2
    bsdf.inputs['Roughness'].default_value = 0.08
    bsdf.inputs['Metallic'].default_value = 0.0
    return mat


def mount_material(out):
    """The ferrules' plain metal: slkit's swatches (no plate, no glow) on KSP/Bumped Specular."""
    K.setup(S.SWATCHES, S.EXTRA)
    tex, nrm, _ = K.texture(MOUNT, out, S.SPEC, {}, seed=51)
    return mulib.ksp_material(MOUNT, tex, nrm, None, spec=0.45, shininess=0.5)


def gem():
    bs = S.Builders()
    K.REG['gem'] = (0.0, 0.0, 1.0, 1.0)
    S.zlathe(bs, [(z, r * HEX, 'gem') for z, r in CRYSTAL], 6, rot=0.0)
    return bs.m


def ferrules():
    """The two ferrules (closed hexagonal rings, corners on the gem's corners)."""
    bs = S.Builders()
    z0, z1, z2, z3 = LIPS
    top = [(z0, AL, 'trim'), (z1, AL, 'trim'), (z1, AS, 'trimdark'), (z2, AS, 'trim'), (z2, AL, 'trim'),
           (z3, AL, 'trim'), (z3, AI, 'hulldark'), (z0, AI, 'trim'), (z0, AL)]
    S.zlathe(bs, top, 6, rot=0.0)
    S.zlathe(bs, S.mirror_profile(top), 6, rot=0.0)
    for k in range(6):                                   # a bolt on each lip's every flat
        a = math.radians(30 + 60 * k)
        for z in ((z0 + z1) / 2, (z2 + z3) / 2):
            for s in (-1, 1):
                K.bolt(bs.m, S.P(AL - 0.001, a, s * z), S.radial(a), 0.011, 0.008)
    return bs.m


def collider_points():
    pts = [Vector((0, 0, -1.0)), Vector((0, 0, 1.0))]
    for k in range(6):
        a = math.radians(60 * k)
        for z, r in CRYSTAL[1:-1]:
            pts.append(S.P(r, a, z))
        for z in (-LIPS[3], -LIPS[0], LIPS[0], LIPS[3]):
            pts.append(S.P(AL / HEX, a, z))
    return pts


def build_crystal(parent, out):
    """The crystal's objects under parent (the static mesh, the "crystal" glow empty with the gem). Writes its
    textures to out. Returns (static mesh, gem mesh, gem material, mount material)."""
    cmat = crystal_material(out)
    mmat = mount_material(out)
    hull = K.mesh(PART, ferrules(), mmat, parent)
    gm = K.mesh('crystalGem', gem(), cmat, mulib.empty('crystal', parent, (0, 0, 0)))
    return hull, gm, cmat, mmat


def backface_check(folder, views, mats):
    """Render views (file, camera, target) with back faces magenta on every material in mats and count the magenta
    pixels (should be 0). Leaves the materials' outputs on the magenta mix."""
    for mat in mats:
        nt = mat.node_tree; out = nt.nodes['Material Output']; bsdf = nt.nodes['Principled BSDF']
        geo = nt.nodes.new('ShaderNodeNewGeometry')
        em = nt.nodes.new('ShaderNodeEmission'); em.inputs['Color'].default_value = (1, 0, 1, 1)
        em.inputs['Strength'].default_value = 1
        ms = nt.nodes.new('ShaderNodeMixShader')
        nt.links.new(geo.outputs['Backfacing'], ms.inputs[0]); nt.links.new(bsdf.outputs[0], ms.inputs[1])
        nt.links.new(em.outputs[0], ms.inputs[2]); nt.links.new(ms.outputs[0], out.inputs['Surface'])
    total = 0
    for f, cam, tgt in views:
        name = 'backfaces-' + f.replace('.png', '') + '.png'
        mulib.render_previews(folder, [(name, cam, None, tgt)], size=400, samples=8)
        img = bpy.data.images.load(os.path.join(folder, name))
        px = np.array(img.pixels[:]).reshape(-1, 4)
        mag = int(((px[:, 0] > 0.6) & (px[:, 1] < 0.25) & (px[:, 2] > 0.6)).sum())
        total += mag
        print(f'Back-face check {name}: {mag} magenta pixels')
    print(f'Back-face check total: {total} magenta pixels')
    return total


def clear_lights():
    """Remove the preview lights and cameras (each render_previews call adds a sun)."""
    for ob in list(bpy.data.objects):
        if ob.type in ('LIGHT', 'CAMERA'): bpy.data.objects.remove(ob)


def recolour(part, tint, emissive):
    """Another colour of the same crystal, a part of its own (SuperlaserCrystalBlue, SuperlaserCrystalRed)."""
    global PART, MOUNT, TINT, EMISSIVE
    PART, MOUNT, TINT, EMISSIVE = part, part + 'Mount', tint, tuple(e * 0.6 for e in emissive)


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    model = mulib.root('model')
    hull, gm, cmat, mmat = build_crystal(model, out)
    K.report(PART, [hull, gm])
    mulib.hull_collider(model, collider_points())
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0)
        views = [('crystal-three-quarter.png', (3.6, -4.2, 2.4), t, False),
                 ('crystal-side.png', (0.05, -7.0, 0.2), t, False),
                 ('crystal-ferrule-close.png', (1.3, -1.6, 0.9), (0.3, -0.2, 0.3), False),
                 ('crystal-end.png', (0.4, -0.6, 6.5), t, False)]
        K.previews(o['preview'], mmat, None, (1, 1, 1), views, backface=False)
        clear_lights()
        backface_check(o['preview'], [(f, c, g) for f, c, g, _ in views[:2]] +
                       [('_bf_under.png', (2.2, 4.2, -2.4), t)], [cmat, mmat])


if __name__ == '__main__':
    main()
