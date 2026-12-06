"""CommNet Manager: a cheap little grey plastic switch box, mounted by its back. Its face carries a stencilled
"COMMNET" label across the top, a big chunky toggle switch (a lever with a fat yellow knob in a round guard collar) and
a round status lamp in a bezel beside it. A short stubby antenna with a ball tip stands on top.

Run with tools/model.py CommNetManager. Writes model.mu, CommNetManager.png (+_NRM, _Emissive).

Transforms:
- "switchLever": the lever and its hinge ball; origin at the hinge, unrotated. As modelled it leans 30 deg down (-Y):
  OFF. Turned -60 deg about Blender +X (= +60 deg about Unity local +X) it leans 30 deg up: ON.
- "statusLamp": the lamp dome; origin at its centre on the face. Pale neutral, emissive white, so ModuleFFWStateGlow's
  _EmissiveColor (green on, red off) gives its colour.

Axes (Blender): it attaches by its back, flat on z = 0 at the origin, and stands out of the hull along +Z; its top is
+Y. Texture (1024 x 1024): u 0-0.5, v 0.5-1 the face (painted: the panel and label), v 0-0.25 swatches in eight columns
(see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap

W, H, D = 0.20, 0.14, 0.06           # the box: across (x), tall (y), out from the hull (z)
BEV = 0.008                          # its edges' bevel
SWITCH = (-0.048, -0.022)            # (x, y) on the face: the toggle's hinge (the collar round it)
LAMP = (0.05, -0.022)                # the status lamp
LAMP_R = 0.0125
LABEL_Y, LETTER = 0.04, 0.022        # the label's centre line and letter height
ANT = (0.068, D / 2)                 # the antenna's (x, z) on top
LEAN = 30                            # the lever's lean from the face normal (deg): down at rest, up when on
SW = {'plastic': 0, 'dark': 1, 'metal': 2, 'knob': 3, 'lamp': 4, 'rubber': 5}
BLUE = np.array([0.47, 0.48, 0.49]); PANEL = np.array([0.34, 0.35, 0.36]); WHITE = np.array([0.9, 0.92, 0.94])   # (BLUE: now a neutral grey)


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def front_uv(x, y): return (0.01 + (x + W / 2) / W * 0.48, 0.51 + (y + H / 2) / H * 0.48 * (H / W))

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.35, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    S = 0.48 / W                                     # texture units per metre (both ways)
    fx = (u - 0.01) / S - W / 2; fy = (v - 0.51) / S - H / 2
    front = (u < 0.5) & (v >= 0.5)
    grain = mulib.value_noise(N, N, 40, 5)
    alb[front] = BLUE * (0.95 + 0.07 * grain[front, None])
    # A darker inset panel with a raised rim, the label across its top.
    panel = front & (np.abs(fx) < W / 2 - 0.014) & (np.abs(fy) < H / 2 - 0.014)
    alb[panel] = PANEL * (0.95 + 0.07 * grain[panel, None]); hg[panel] = -1.5
    px = S * N
    img = alb[N // 2:, :N // 2]
    cell = LETTER / 7 * px
    text_w = (len('COMMNET') * 6 - 1) * cell
    col0 = int(round((0.01 + 0.24) * N - text_w / 2))
    mulib.stencil(img, 'COMMNET', col0, (0.01 + (LABEL_Y + H / 2) * S) * N, cell, cell, WHITE)
    # Swatches (v 0-0.25).
    w = N // 8
    for nm, c, g in (('plastic', BLUE, 0.35), ('dark', (0.12, 0.13, 0.15), 0.35), ('metal', (0.62, 0.63, 0.65), 0.7),
                     ('knob', (0.9, 0.72, 0.12), 0.5), ('lamp', (0.86, 0.86, 0.83), 0.8), ('rubber', (0.08, 0.08, 0.09), 0.25)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.95 + 0.07 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    k = SW['lamp']; em[:N // 4, k * w:(k + 1) * w] = (1, 1, 1)
    main = mulib.save_png('CommNetManager', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('CommNetManager_NRM', mulib.normal_map(hg, 0.4), out, data=True)
    glow = mulib.save_png('CommNetManager_Emissive', em, out, shrink_by=4)
    return main, nrm, glow

# ---------------------------------------------------------------- geometry

def merge(b, other):
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def out_of_face(bm, x=0.0, y=0.0):
    """Turn geometry built along +Y (revolve's axis) to stand out of the face along +Z, then move it to (x, y)."""
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
    bmesh.ops.translate(bm, vec=(x, y, 0), verts=list(bm.verts))


def body(b):
    """The bevelled box; the face (+Z) maps the painted panel, the rest the plastic swatch."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=(W, H, D), verts=list(bm.verts))
    bmesh.ops.translate(bm, vec=(0, 0, D / 2), verts=list(bm.verts))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=BEV, segments=2, affect='EDGES')
    me = bpy.data.meshes.new('tmp'); bm.to_mesh(me); bm.free()
    nb = bmesh.new(); nb.from_mesh(me); bpy.data.meshes.remove(me)
    uv = nb.loops.layers.uv.new('UV')
    for f in nb.faces:
        f.normal_update()
        for l in f.loops:
            co = l.vert.co
            l[uv].uv = front_uv(co.x, co.y) if f.normal.z > 0.99 else sw('plastic', (co.x + co.y) / 0.4 + 0.5, co.z / D)
    me = bpy.data.meshes.new('tmp'); nb.to_mesh(me); nb.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def collar(b):
    """The switch's round guard collar, a floor inside it; the lamp's bezel."""
    k = mulib.Builder()
    rings = revolve(k, [(D - 0.002, 0.03), (D + 0.012, 0.03), (D + 0.017, 0.025), (D + 0.017, 0.02), (D + 0.006, 0.02)],
                    sw_any('dark'), False, 0, 0, 24)
    cap(k, rings[-1], (0, D + 0.006, 0), sw('rubber'), Vector((0, 1, 0)))
    out_of_face(k.bm, *SWITCH); merge(b, k)
    k = mulib.Builder()
    rings = revolve(k, [(D - 0.002, 0.02), (D + 0.006, 0.02), (D + 0.009, 0.017), (D + 0.009, LAMP_R + 0.001), (D + 0.003, LAMP_R + 0.001)],
                    sw_any('metal'), False, 0, 0, 24)
    cap(k, rings[-1], (0, D + 0.003, 0), sw('dark'), Vector((0, 1, 0)))
    out_of_face(k.bm, *LAMP); merge(b, k)


def antenna(b):
    """A rubber boot on top, a stubby rod and a ball tip (along +Y)."""
    x, z = ANT
    y0 = H / 2 - 0.004
    rings = revolve(b, [(y0, 0.021), (y0 + 0.02, 0.021), (y0 + 0.026, 0.015), (y0 + 0.1, 0.015)], sw_any('rubber'), True, x, z, 16)
    cap(b, rings[0], (x, y0, z), sw('rubber'), Vector((0, -1, 0)))
    cap(b, rings[-1], (x, y0 + 0.1, z), sw('rubber'), Vector((0, 1, 0)))
    yc, r = y0 + 0.112, 0.022
    prof = [(yc - r * math.cos(math.pi * i / 10), r * math.sin(math.pi * i / 10)) for i in range(1, 10)]
    rings = revolve(b, prof, sw_any('dark'), True, x, z, 16)
    cap(b, rings[0], (x, yc - r, z), sw('dark'), Vector((0, -1, 0)))
    cap(b, rings[-1], (x, yc + r, z), sw('dark'), Vector((0, 1, 0)))


def lever():
    """The toggle (local frame: origin at the hinge): a hinge ball, a metal shaft and a fat knob, built along +Y and
    turned to lean LEAN deg down from the face's normal (+Z towards -Y)."""
    b = mulib.Builder()
    r = 0.009
    prof = [(-r * math.cos(math.pi * i / 8), r * math.sin(math.pi * i / 8)) for i in range(1, 8)]
    rings = revolve(b, prof, sw_any('metal'), True, 0, 0, 12)
    cap(b, rings[0], (0, -r, 0), sw('metal'), Vector((0, -1, 0))); cap(b, rings[-1], (0, r, 0), sw('metal'), Vector((0, 1, 0)))
    rings = revolve(b, [(0.0, 0.0065), (0.038, 0.0065)], sw_any('metal'), True, 0, 0, 12)
    cap(b, rings[0], (0, 0, 0), sw('metal'), Vector((0, -1, 0))); cap(b, rings[-1], (0, 0.038, 0), sw('metal'), Vector((0, 1, 0)))
    rings = revolve(b, [(0.036, 0.009), (0.04, 0.0135), (0.057, 0.0135), (0.063, 0.009)], sw_any('knob'), True, 0, 0, 16)
    cap(b, rings[0], (0, 0.036, 0), sw('knob'), Vector((0, -1, 0))); cap(b, rings[-1], (0, 0.063, 0), sw('knob'), Vector((0, 1, 0)))
    # +Y -> (0, -sin LEAN, cos LEAN): a turn of 90 + LEAN deg about +X.
    bmesh.ops.rotate(b.bm, verts=list(b.bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90 + LEAN), 3, 'X'))
    return b


def lamp():
    """The lamp dome (local frame: origin at the face, at the lamp's centre)."""
    b = mulib.Builder()
    r, h = LAMP_R, 0.011
    prof = [(0.002, r), (0.009, r)] + [(0.009 + h * math.sin(math.pi / 2 * i / 6), r * math.cos(math.pi / 2 * i / 6)) for i in range(1, 6)]
    rings = revolve(b, prof, sw_any('lamp'), True, 0, 0, 20)
    cap(b, rings[0], (0, 0.002, 0), sw('lamp'), Vector((0, -1, 0)))
    cap(b, rings[-1], (0, 0.009 + h, 0), sw('lamp'), Vector((0, 1, 0)))
    bmesh.ops.rotate(b.bm, verts=list(b.bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
    return b


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow = texture(out)
    mat = mulib.ksp_material('CommNetManager', tex, nrm, glow, spec=0.35, shininess=0.35)
    model = mulib.root('model')
    b = mulib.Builder(); body(b); collar(b); antenna(b)
    tris = b.tris()
    mulib.mesh_object('box', b.bm, mat, model)
    lv = lever(); tris += lv.tris()
    lever_ob = mulib.mesh_object('switchLever', lv.bm, mat, model)
    lever_ob.location = (SWITCH[0], SWITCH[1], D + 0.008)
    lp = lamp(); tris += lp.tris()
    lamp_ob = mulib.mesh_object('statusLamp', lp.bm, mat, model)
    lamp_ob.location = (LAMP[0], LAMP[1], D)
    print(f'CommNet manager: {tris} triangles.')
    mulib.box_collider(model, (-W / 2, -H / 2, 0), (W / 2, H / 2, D))
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        # The lamp gets its own preview material (emission = the white mask x the module's colour).
        lm = mat.copy(); lamp_ob.data.materials[0] = lm
        nt = lm.node_tree; bsdf = nt.nodes['Principled BSDF']
        te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs['Factor'].default_value = 1
        nt.links.new(te.outputs['Color'], mix.inputs['A']); nt.links.new(mix.outputs['Result'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = 3.0

        def state(on):
            def f():
                mix.inputs['B'].default_value = (0.2, 1, 0.25, 1) if on else (1, 0.12, 0.08, 1)
                lever_ob.rotation_euler = (math.radians(-2 * LEAN) if on else 0, 0, 0)
            return f
        # (preview: stood upright, its face towards the light, which comes from -Y)
        model.rotation_euler = (math.radians(90), 0, 0)
        aim = (0, -0.04, 0.02)
        mulib.render_previews(o['preview'], [
            ('manager-off.png', (0.35, -1.0, 0.3), state(False), aim),
            ('manager-on.png', (0.35, -1.0, 0.3), state(True), aim),
            ('manager-side.png', (0.9, -0.45, 0.25), state(True), aim),
            ('manager-far.png', (1.2, -3.2, 1.0), state(False), aim),
        ])


main()
