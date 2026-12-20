"""TB-Z Beam Merger: joins two superlaser beams into one, the TB-Y Beam Splitter turned round.

The splitter's model (models/SuperlaserSplitter/build.py, imported: build_geometry) turned 180 degrees about the fork
plane's normal (Blender Y, KSP/Unity Z): the two arms point down and take the beams in, the size-3 collar is on top
and lets the merged beam out. Its chevrons point from the arms toward the top port (the beams' direction of travel),
and the stencilled code plate, "TB-Z BEAM MERGER", is laid on the -Y panel (KSP -Z) after the turn so it reads upright.

Run with tools/model.py SuperlaserMerger. Writes model.mu, SuperlaserMerger.png (+_NRM, _Emissive).

Axes (Blender; KSP/Unity swaps Y and Z): the beams come in from the arm mouths at (-+1.5556, 0, -1.5556) (KSP
(-+1.5556, -1.5556, 0)) toward the merge point at the origin, along (+-0.7071, 0, 0.7071) (KSP (+-0.7071, 0.7071, 0)),
and the merged beam leaves up Blender +Z (KSP +Y) through the top port, its face at z = +0.75 (the top stack node).
Nothing comes within 0.6 m of either input line (out to 30 m beyond the mouths) or the output line (out to 30 m).
Transforms: "model" (root) > "SuperlaserMerger" (the static mesh), "coil" (the glow group: an empty at the origin)
> "coilGlow". Colliders: the splitter's, turned with it, so the beam's path stays open.
Texture (1024 x 1024, slkit's atlas): v 0-0.5 swatches; v 0.5-0.75 the code plate.
"""
import importlib.util, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserShaft'))
import bmesh
import bpy
import numpy as np
import slkit as S
from slkit import K, mulib
from mathutils import Matrix, Vector

_spec = importlib.util.spec_from_file_location('splitter_build', os.path.join(HERE, '..', 'SuperlaserSplitter', 'build.py'))
SP = importlib.util.module_from_spec(_spec); _spec.loader.exec_module(SP)    # (its main() only runs as a script)

PART = 'SuperlaserMerger'
TURN = Matrix.Rotation(math.pi, 4, 'Y')        # the splitter turned round: (x, y, z) -> (-x, y, -z)
INS = [(s, Vector((s * math.sqrt(0.5), 0, -math.sqrt(0.5)))) for s in (-1, 1)]   # from the origin out to each mouth


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = S.texture(PART, out, (0.8, 0.3), [('TB-Z', 0.11, 0.66), ('BEAM MERGER', 0.05, 0.25)], seed=53)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    bs = S.Builders()
    SP.build_geometry(bs, chev=-1, plate=False, part=PART)
    for b in (bs.m, bs.g):
        bmesh.ops.transform(b.bm, matrix=TURN, verts=list(b.bm.verts))
        for f in b.bm.faces: f.normal_update()
    # The code plate on the -Y panel where the splitter's was, turned round with it, laid upright.
    S.obox(bs.m, Vector((0, -SP.HY, -0.55)), Vector((0, -1, 0)), (0, 0, 1), 0.40, 0.15, 0.02, 'trimdark', 'stencil',
           ch=0.012)
    SP.beam_checks([bs.m.bm, bs.g.bm], [(f'input {"-X" if s < 0 else "+X"} arm', Vector(), d, 30.0) for s, d in INS] +
                   [('output', Vector(), Vector((0, 0, 1)), 30.0)], PART)
    hull = K.mesh(PART, bs.m, mat, model)
    gl = K.mesh('coilGlow', bs.g, mat, mulib.empty('coil', model, (0, 0, 0)))
    K.report(PART, [hull, gl])
    before = set(bpy.data.objects)
    SP.colliders(model)
    for ob in set(bpy.data.objects) - before:            # the colliders, turned with the model
        if ob.type == 'MESH': ob.data.transform(TURN)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        views = [
            ('merge-three-quarter.png', (9, -11, 4), (0, 0, -0.5), False),
            ('merge-glow.png', (-8, -10, 3), (0, 0, -0.5), True),
            ('merge-front.png', (0.01, -14, -0.9), (0, 0, -0.9), True),
            ('merge-above.png', (1.2, -2.5, 10), (0, 0, 0), True),
            ('merge-mouth.png', (7.5, -1.6, -7.5), (0, 0, -0.3), True),
            ('merge-bottom.png', (0.5, -6, -11), (0, 0, -1.0), False),
            ('merge-plate.png', (0.3, -5.5, -0.9), (0, -1.5, -0.5), False),
        ]
        K.previews(o['preview'], mat, glow, (1, 1, 1), views)
        tot = 0
        for name, cam, tgt in (('backfaces-above.png', (1.2, -2.5, 10), (0, 0, 0)),
                               ('backfaces-mouth.png', (7.5, -1.6, -7.5), (0, 0, -0.3)),
                               ('backfaces-bottom.png', (0.5, -6, -11), (0, 0, -1.0))):
            mulib.render_previews(o['preview'], [(name, cam, None, tgt)], size=400, samples=8)
            img = bpy.data.images.load(os.path.join(o['preview'], name))
            px = np.array(img.pixels[:]).reshape(-1, 4)
            mag = int(((px[:, 0] > 0.6) & (px[:, 1] < 0.25) & (px[:, 2] > 0.6)).sum()); tot += mag
            print(f'Back-face check {name}: {mag} magenta pixels')
        print(f'Back-face check (extra views) total: {tot} magenta pixels')
        nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
        nt.links.new(bsdf.outputs[0], nt.nodes['Material Output'].inputs['Surface'])
        bsdf.inputs['Emission Strength'].default_value = 3.0
        bm_ = bpy.data.materials.new('beam'); bm_.use_nodes = True
        bb = bm_.node_tree.nodes['Principled BSDF']
        bb.inputs['Emission Color'].default_value = (1.0, 0.3, 0.2, 1); bb.inputs['Emission Strength'].default_value = 8
        for s, d in INS: SP.beam_rod('beamIn', d * 5, (0, 0, 0), bm_)
        SP.beam_rod('beamOut', (0, 0, 0), (0, 0, 3), bm_)
        sc = bpy.context.scene; sc.cycles.samples = 48; sc.cycles.use_denoising = True
        mulib.render_previews(o['preview'], [('merge-beam.png', (0.01, -14, -1.0), None, (0, 0, -1.0)),
                                             ('merge-beam-above.png', (2.0, -4.5, 9), None, (0, 0, -0.3))])


main()
