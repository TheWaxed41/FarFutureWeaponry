"""TB-PY Power Conduit Merger and TB-HY Thermal Conduit Merger: a Y that joins two conduits into one, dressed as the TB-P Power
Conduit or the TB-H Thermal Conduit (whose build scripts it imports). The thermal one's script (models/SuperlaserThermalMerger)
runs this one with its own part name.

Run with tools/model.py SuperlaserPowerMerger. Writes model.mu, <Part>.png (+_NRM, _Emissive).
Axes (Blender): the hub is at the origin; the one conduit goes on up Z (KSP/Unity Y), its end at z = 1.0; the two come in from
below at 45 degrees either side in the XZ plane (KSP XY), their ends 1.0 m from the hub: (+-0.7071, 0, -0.7071).
Glow group "flow" (the strips). Collider: one for each arm.
"""
import importlib.util, math, os

HERE = os.path.dirname(os.path.abspath(__file__))


def load(part):
    s = importlib.util.spec_from_file_location(part + '_build', os.path.join(HERE, '..', part, 'build.py'))
    m = importlib.util.module_from_spec(s); s.loader.exec_module(m); return m


import bpy
from mathutils import Matrix, Vector

RCOL, RC, NECK, SPH = 0.345, 0.3125, 0.25, 0.42


def arms():
    yield Matrix.Identity(4)
    for s in (1, -1): yield Matrix.Rotation(s * 3 * math.pi / 4, 4, 'Y')


def build(part, thermal):
    B = load('SuperlaserThermalConduit' if thermal else 'SuperlaserConduit')
    S, K, mulib, zlathe, ring = B.S, B.K, B.mulib, B.zlathe, B.ring
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    if thermal:
        tex, nrm, glow = B.texture(out, 73, part, (('TB-HY', 0.055, 0.66), ('THERMAL MERGER', 0.018, 0.28)))
        plate, fit, fitdark, skin, hub, band = 'plateH', 'fitting', 'fittingdark', 'jacket', 'jacket', 'heat'
    else:
        S.setup(B.EXTRA)
        tex, nrm, glow = S.texture(part, out, [('plateP', (0.24, 0.15), [('TB-PY', 0.055, 0.66), ('POWER MERGER', 0.018, 0.28)])], seed=74)
        plate, fit, fitdark, skin, hub, band = 'plateP', 'trim', 'hulldark', 'panel', 'hull', 'copper'
    mat = S.material(part, tex, nrm, glow)
    model = mulib.root('model')
    b, g = mulib.Builder(), mulib.Builder()
    prof = [(0.0, 0.0), (0.0, NECK), (0.44, NECK), (0.44, RCOL), (0.50, RCOL), (0.50, RC), (0.53, RC), (0.53, B.RGAP)]
    names = ['recess', 'steel', fitdark, fit, fitdark, band, fitdark]
    (B.corrugate if thermal else B.ribs)(prof, names, 0.53, 0.83, 7 if thermal else 4)
    prof += [(0.83, RC), (0.87, RC), (0.87, RCOL), (0.98, RCOL), (1.0, 0.30), (1.0, 0.0)]
    names += [fitdark, skin, fitdark, fit, fit, fitdark]
    for i, M in enumerate(arms()):
        zlathe(b, prof, 16, 'hull', names, M=M)
        S.placed(b, lambda q: (S.bolts_side(q, 0.47, RCOL, 8, size=0.016, h=0.01, phase=math.pi / 8), S.bolts_side(q, 0.925, RCOL, 8, size=0.018, h=0.01, phase=math.pi / 8)), M)
        for s in (-1, 1):
            def strip(q, s=s):
                y0, y1 = sorted((s * (B.RRIB - 0.012), s * (B.RRIB + 0.022))); K.blk(q, (-0.06, y0, 0.535), (0.06, y1, 0.825), fit, 0.012)
            def lit(q, s=s):
                y0, y1 = sorted((s * (B.RRIB + 0.018), s * (B.RRIB + 0.027))); K.blk(q, (-0.03, y0, 0.555), (0.03, y1, 0.805), 'glow', 0.004)
            S.placed(b, strip, M); S.placed(g, lit, M)
    # the hub: a faceted drum across the Y, capped both sides
    MY = Matrix.Rotation(math.pi / 2, 4, 'X')
    lat = [-90, -72, -54, -36, -18, 0, 18, 36, 54, 72, 90]
    zlathe(b, [((SPH + 0.02) * math.sin(math.radians(a)), (SPH + 0.02) * math.cos(math.radians(a))) for a in lat], 20, hub, M=MY)
    for s in (-1, 1):
        z0, z1 = sorted((s * 0.33, s * 0.445)); ring(b, z0, z1, 0.0, 0.25, 20, fit, top=fitdark, bottom=fitdark, M=MY)
        z0, z1 = sorted((s * 0.30, s * 0.355)); ring(g, z0, z1, 0.262, 0.292, 24, 'glow', M=MY)
        for k in range(8):
            t = math.pi * (k + 0.5) / 4; K.bolt(b, (0.215 * math.cos(t), -s * 0.445, 0.215 * math.sin(t)), (0, -s, 0), 0.016, 0.01)
    K.blk(b, (-0.12, -0.462, -0.075), (0.12, -0.44, 0.075), fitdark, special=[((0, -1, 0), plate)])
    hull = K.mesh(part, b, mat, model); go = K.mesh('flowGlow', g, mat, mulib.empty('flow', model, (0, 0, 0)))
    K.report(part, [hull, go])
    for M in arms():
        mulib.hull_collider(model, [M @ Vector((RCOL * math.cos(k * math.pi / 5), RCOL * math.sin(k * math.pi / 5), z)) for k in range(10) for z in (0.0, 1.0)])
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        nt = mat.node_tree; te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
        nt.links.new(te.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Emission Color']); nt.nodes['Principled BSDF'].inputs['Emission Strength'].default_value = 1.5
        mulib.render_previews(o['preview'], [('a.png', (2.6, -4.6, 1.8), None, (0, 0, 0.05)), ('b.png', (0.3, -5.4, 0.1), None, (0, 0, 0.05))], size=520, samples=16)


if __name__ == '__main__':
    build('SuperlaserPowerMerger', False)
