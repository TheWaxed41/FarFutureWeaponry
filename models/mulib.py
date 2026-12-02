"""Shared helpers for the part-model scripts (run inside Blender by tools/model.py).

Each model is a Python script, models/<Part>/build.py, that builds its meshes with bmesh, paints its textures with
numpy, and calls these helpers to export a KSP .mu (io_object_mu add-on) and render previews. Nothing is modelled by
hand, so a model can be rebuilt, tweaked and re-exported from the command line.

Coordinates: Blender's Z is KSP's (Unity's) Y, and Blender's Y is Unity's Z; io_object_mu converts on export.
"""
import math, os, sys

import addon_utils
import bpy
import bmesh
import numpy as np
from mathutils import Vector


def args():
    """--out <folder for model.mu and textures>, --preview <folder for preview renders or empty>."""
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opts = {'out': None, 'preview': None}
    for i, k in enumerate(a):
        if k in ('--out', '--preview') and i + 1 < len(a):
            opts[k[2:]] = a[i + 1]
    return opts


def reset():
    """The io_object_mu add-on on, and an empty scene (no default cube, light or camera)."""
    addon_utils.enable('io_object_mu', default_set=True)
    if not hasattr(bpy.types.Material, 'mumatprop'):
        sys.exit('The io_object_mu add-on is not installed in this Blender. Put it in Blender\'s add-ons folder '
                 '(Linux: ~/.config/blender/4.5/scripts/addons; Windows: %APPDATA%\\Blender Foundation\\Blender\\4.5\\scripts\\addons) '
                 'from https://github.com/taniwha/io_object_mu and try again.')
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.cameras, bpy.data.lights):
        for item in list(coll):
            coll.remove(item)


# ---- Textures (numpy arrays, row 0 = the bottom of the image, i.e. v = 0) ----

def shrink(a, k):
    """Average k x k blocks (a texture k times smaller each way)."""
    if k <= 1: return a
    h, w = a.shape[0] // k * k, a.shape[1] // k * k
    a = a[:h, :w]
    return a.reshape(h // k, k, w // k, k, *a.shape[2:]).mean(axis=(1, 3))


def save_png(name, rgb, folder, alpha=None, data=False, shrink_by=1):
    """
    Write an H x W x 3 float array (0-1) as <folder>/<name>.png and return the Blender image; shrink_by > 1 saves it that
    many times smaller each way (maps with little detail: emissive masks, flat colours). Normal maps are renormalised.
    """
    if shrink_by > 1:
        rgb = shrink(rgb, shrink_by)
        if alpha is not None: alpha = shrink(alpha, shrink_by)
        if data:
            n = rgb * 2 - 1
            n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6)
            rgb = n * 0.5 + 0.5
    h, w, _ = rgb.shape
    img = bpy.data.images.new(name, w, h, alpha=alpha is not None)
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = np.clip(rgb, 0, 1)
    if alpha is not None:
        px[..., 3] = np.clip(alpha, 0, 1)
    img.pixels.foreach_set(px.ravel())
    if data:
        img.colorspace_settings.is_data = True
    img.filepath_raw = os.path.join(folder, name + '.png')
    img.file_format = 'PNG'
    img.save()
    return img


def normal_map(height, strength):
    """Tangent-space normal map (OpenGL/Unity: +Y up) from a height map in pixels."""
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * strength
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * strength
    n = np.dstack([-gx, -gy, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def value_noise(h, w, cells, seed):
    """Smooth noise in [0, 1], tiling horizontally."""
    rng = np.random.default_rng(seed)
    cy, cx = max(2, cells * h // w), cells
    g = rng.random((cy + 1, cx))
    y = np.linspace(0, cy, h, endpoint=False)
    x = np.linspace(0, cx, w, endpoint=False)
    y0 = np.floor(y).astype(int); x0 = np.floor(x).astype(int)
    fy = (y - y0)[:, None]; fx = (x - x0)[None, :]
    fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
    a = g[y0][:, x0]; b = g[y0][:, (x0 + 1) % cx]; c = g[y0 + 1][:, x0]; d = g[y0 + 1][:, (x0 + 1) % cx]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


# ---- Materials ----

def ksp_material(name, main, nrm=None, emissive=None, spec=0.3, shininess=0.25, preview_glow=None):
    """
    A KSP/Emissive/Bumped Specular (or Bumped Specular) material for export, with a Principled node set-up for the
    preview renders. preview_glow: emission colour for the previews (None = dark).
    """
    m = bpy.data.materials.new(name)
    p = m.mumatprop
    p.shaderName = 'KSP/Emissive/Bumped Specular' if emissive else ('KSP/Bumped Specular' if nrm else 'KSP/Specular')

    def colour(k, v):
        it = p.color.properties.add(); it.name = k; it.value = v

    def flt(k, v):
        it = p.float3.properties.add(); it.name = k; it.value = v

    def tex(k, img, normal=False):
        it = p.texture.properties.add(); it.name = k; it.tex = img.name + '.png'; it.type = normal

    colour('_Color', (1, 1, 1, 1))
    colour('_SpecColor', (spec, spec, spec, 1))
    flt('_Shininess', shininess)
    tex('_MainTex', main)
    if nrm: tex('_BumpMap', nrm, True)
    if emissive:
        tex('_Emissive', emissive)
        colour('_EmissiveColor', (0, 0, 0, 1))      # dark until the plugin lights it

    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes['Principled BSDF']
    bsdf.inputs['Roughness'].default_value = 0.55
    bsdf.inputs['Metallic'].default_value = 0.35
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = main
    main.alpha_mode = 'CHANNEL_PACKED'     # (its alpha is KSP's gloss: the previews mustn't darken the colour by it)
    nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
    if nrm:
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = nrm; nrm.colorspace_settings.is_data = True
        nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(tn.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    if emissive and preview_glow:
        te = nt.nodes.new('ShaderNodeTexImage'); te.image = emissive
        nt.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
        bsdf.inputs['Emission Strength'].default_value = preview_glow
    return m


def glass_material(name, tex, tint, alpha, spec=0.9, shininess=0.9):
    """KSP/Alpha/Translucent Specular: see-through glass (tint and alpha in _Color), with a Blender preview set-up."""
    m = bpy.data.materials.new(name)
    p = m.mumatprop
    p.shaderName = 'KSP/Alpha/Translucent Specular'
    for k, v in (('_Color', (tint[0], tint[1], tint[2], alpha)), ('_SpecColor', (spec, spec, spec, 1))):
        it = p.color.properties.add(); it.name = k; it.value = v
    it = p.float3.properties.add(); it.name = '_Shininess'; it.value = shininess
    it = p.texture.properties.add(); it.name = '_MainTex'; it.tex = tex.name + '.png'
    m.use_nodes = True
    bsdf = m.node_tree.nodes['Principled BSDF']
    bsdf.inputs['Base Color'].default_value = (tint[0], tint[1], tint[2], 1)
    bsdf.inputs['Alpha'].default_value = alpha
    bsdf.inputs['Roughness'].default_value = 0.05
    try: m.blend_method = 'BLEND'
    except (AttributeError, TypeError): pass
    return m


# ---- Objects ----

def mesh_object(name, bm, material, parent):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    return ob


def root(name):
    ob = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(ob)
    ob.muproperties.modelType = 'PART'
    return ob


def sphere_collider(parent, radius, centre=(0, 0, 0)):
    ob = bpy.data.objects.new('collider', None)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    ob.location = centre
    ob.muproperties.collider = 'MU_COL_SPHERE'
    ob.muproperties.radius = radius
    return ob


def box_collider(parent, lo, hi, name='collider'):
    """A convex mesh collider: the box from lo to hi."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co = Vector([lo[i] + (hi[i] - lo[i]) * (v.co[i] + 0.5) for i in range(3)])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    ob.muproperties.collider = 'MU_COL_MESH'
    ob.muproperties.isConvex = True
    ob.hide_render = True
    return ob


def export(root_obj, path):
    from io_object_mu.export_mu import export_object
    mu = export_object(root_obj, path)
    for m in mu.messages:
        print('io_object_mu:', m)
    print('Exported', path)


# ---- Previews ----

def render_previews(folder, views, size=900, samples=48, target=(0, 0, 0)):
    """views: list of (file name, camera position, emission on) -- emission toggled by the caller's callback."""
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.render.resolution_x = sc.render.resolution_y = size
    sc.render.film_transparent = False
    world = bpy.data.worlds.new('preview')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.05, 0.06, 0.08, 1)
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = 1.0
    sc.world = world
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 4
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.lens = 70
    sc.collection.objects.link(cam)
    sc.camera = cam
    os.makedirs(folder, exist_ok=True)
    for view in views:
        name, pos, before = view[:3]
        aim = view[3] if len(view) > 3 else target
        if before: before()
        cam.location = pos
        d = Vector(aim) - Vector(pos)
        cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(folder, name)
        bpy.ops.render.render(write_still=True)
        print('Rendered', sc.render.filepath)


# ---- Geometry helpers (bodies of revolution along +Y, fins, boxes, bars, hull colliders) ----

class Builder:
    """A bmesh with one UV layer; faces get their normal at once (a new face has none until asked), so an
    `outward` hint can flip them the right way."""
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UV')

    def v(self, co):
        return self.bm.verts.new(co)

    def face(self, verts, uvs, smooth, outward=None):
        f = self.bm.faces.new(verts)
        f.smooth = smooth
        f.normal_update()
        for loop, uv in zip(f.loops, uvs): loop[self.uv].uv = uv
        if outward is not None and f.normal.dot(outward) < 0: f.normal_flip()
        return f

    def tris(self):
        return sum(len(f.verts) - 2 for f in self.bm.faces)


def P(y, r, th, cx=0.0, cz=0.0):
    """A point at distance r from an axis along Y through (cx, cz), at angle th (from +X towards +Z)."""
    return Vector((cx + r * math.cos(th), y, cz + r * math.sin(th)))


def revolve(b, prof, uvf, smooth=True, cx=0.0, cz=0.0, seg=48):
    """
    Bands through a profile [(y, r)] round an axis along Y; shared rings (smooth along it). Faces point away from the
    axis while y increases along the profile (reverse it for inner walls); at a constant y they face back (-Y) when r
    grows, forward when it shrinks. uvf(y, a): a = angle from the top (+Z), continuous within each face.
    """
    th = [2 * math.pi * j / seg for j in range(seg)]
    rings = [[b.v(P(y, r, t, cx, cz)) for t in th] for y, r in prof]
    for i in range(len(prof) - 1):
        (y0, _), (y1, _) = prof[i], prof[i + 1]
        for j in range(seg):
            j2 = (j + 1) % seg
            a0 = (th[j] - math.pi / 2) % (2 * math.pi); a1 = a0 + 2 * math.pi / seg
            b.face([rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]],
                   [uvf(y0, a0), uvf(y1, a0), uvf(y1, a1), uvf(y0, a1)], smooth)
    return rings


def cap(b, ring, centre, uv, outward):
    c = b.v(centre)
    n = len(ring)
    for j in range(n):
        b.face([c, ring[j], ring[(j + 1) % n]], [uv] * 3, False, outward)


def fin(b, th, root, tip, thick, uv_side, uv_edge, cx=0.0, cz=0.0):
    """
    A flat fin at angle th round the axis through (cx, cz): its root [(y, r)] along the body (it may follow a curve), its
    tip [(y, r)] from the leading edge back; thinner towards the tip; sides triangulated. uv_side(y, r) for the sides.
    """
    out = Vector((math.cos(th), 0, math.sin(th))); side = Vector((-math.sin(th), 0, math.cos(th)))
    pts = list(root) + list(tip)
    rmax = max(r for _, r in pts); rmin = min(r for _, r in root)
    def Q(y, r, s): return Vector((cx, y, cz)) + out * r + side * (s * thick / 2 * (1 - 0.5 * (r - rmin) / max(1e-3, rmax - rmin)))
    faces = [b.face([b.v(Q(y, r, s)) for y, r in pts], [uv_side(y, r) for y, r in pts], False, side * s) for s in (1, -1)]
    for f in bmesh.ops.triangulate(b.bm, faces=faces)['faces']: f.normal_update()
    n = len(pts)
    mid = sum((Q(y, r, 0) for y, r in pts), Vector()) / n
    for i in range(n):
        (ya, ra), (yb, rb) = pts[i], pts[(i + 1) % n]
        q = [b.v(Q(ya, ra, 1)), b.v(Q(yb, rb, 1)), b.v(Q(yb, rb, -1)), b.v(Q(ya, ra, -1))]
        b.face(q, [uv_edge] * 4, False, -out if i < len(root) - 1 else (Q(ya, ra, 0) + Q(yb, rb, 0)) / 2 - mid)


def box(b, centre, size, uv, axes=None):
    """A box at centre, size (along its x, y, z), turned to axes (three unit vectors, default the world's)."""
    ax = axes or (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
    c = Vector(centre)
    corners = [c + ax[0] * (sx * size[0] / 2) + ax[1] * (sy * size[1] / 2) + ax[2] * (sz * size[2] / 2)
               for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
    for f in ((4, 5, 7, 6), (0, 1, 3, 2), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)):
        q = [corners[i] for i in f]
        b.face([b.v(x) for x in q], [uv] * 4, False, sum(q, Vector()) / 4 - c)


def bar(b, a, c, w, d, uv):
    """A rectangular bar from a to c, w wide and d deep."""
    a, c = Vector(a), Vector(c)
    u = (c - a).normalized()
    ref = Vector((0, 0, 1)) if abs(u.z) < 0.9 else Vector((1, 0, 0))
    s1 = u.cross(ref).normalized(); s2 = u.cross(s1)
    box(b, (a + c) / 2, ((c - a).length, w, d), uv, (u, s1, s2))


def tube(b, pts, radius, uv, sides=8, caps=True):
    """A round tube along a polyline (a wire, a pipe), its frame carried along without twisting; ends capped."""
    n = len(pts)
    tang = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    up = Vector((0, 0, 1)) if abs(tang[0].z) < 0.9 else Vector((1, 0, 0))
    nrm = tang[0].cross(up).normalized()
    rings = []
    for i in range(n):
        if i: nrm = (nrm - tang[i] * nrm.dot(tang[i])).normalized()
        bi = tang[i].cross(nrm)
        rings.append([b.v(pts[i] + (nrm * math.cos(2 * math.pi * k / sides) + bi * math.sin(2 * math.pi * k / sides)) * radius) for k in range(sides)])
    for i in range(n - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            b.face(q, [uv] * 4, True, sum((v.co for v in q), Vector()) / 4 - (pts[i] + pts[i + 1]) / 2)
    if caps:
        cap(b, rings[0], pts[0], uv, -tang[0]); cap(b, rings[-1], pts[-1], uv, tang[-1])


def bezier(p0, p1, p2, p3, n):
    return [p0 * (1 - t) ** 3 + p1 * 3 * t * (1 - t) ** 2 + p2 * 3 * t * t * (1 - t) + p3 * t ** 3 for t in (i / n for i in range(n + 1))]


def hull_collider(parent, points, name='collider'):
    """A convex mesh collider round these points."""
    bm = bmesh.new()
    for p in points: bm.verts.new(p)
    bmesh.ops.convex_hull(bm, input=list(bm.verts))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    ob.muproperties.collider = 'MU_COL_MESH'; ob.muproperties.isConvex = True
    ob.hide_render = True
    return ob


def empty(name, parent, loc, rot=(0, 0, 0)):
    ob = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent; ob.location = loc; ob.rotation_euler = rot
    return ob


# ---- Stencils: a 5x7 pixel font (rows top to bottom) ----

FONT = {
    'A': ["01110", "10001", "10001", "11111", "10001", "10001", "10001"], 'B': ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    'C': ["01110", "10001", "10000", "10000", "10000", "10001", "01110"], 'D': ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    'E': ["11111", "10000", "10000", "11110", "10000", "10000", "11111"], 'F': ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    'G': ["01110", "10001", "10000", "10111", "10001", "10001", "01111"], 'H': ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
    'I': ["11111", "00100", "00100", "00100", "00100", "00100", "11111"], 'K': ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
    'L': ["10000", "10000", "10000", "10000", "10000", "10000", "11111"], 'M': ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
    'N': ["10001", "11001", "10101", "10011", "10001", "10001", "10001"], 'O': ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    'P': ["11110", "10001", "10001", "11110", "10000", "10000", "10000"], 'Q': ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
    'J': ["00111", "00010", "00010", "00010", "00010", "10010", "01100"], 'R': ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    'S': ["01111", "10000", "10000", "01110", "00001", "00001", "11110"], 'T': ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    'U': ["10001", "10001", "10001", "10001", "10001", "10001", "01110"], 'V': ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
    'W': ["10001", "10001", "10001", "10101", "10101", "10101", "01010"], 'X': ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
    'Y': ["10001", "10001", "01010", "00100", "00100", "00100", "00100"], 'Z': ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
    '0': ["01110", "10001", "10011", "10101", "11001", "10001", "01110"], '1': ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
    '2': ["01110", "10001", "00001", "00010", "00100", "01000", "11111"], '3': ["11110", "00001", "00001", "01110", "00001", "00001", "11110"],
    '4': ["00010", "00110", "01010", "10010", "11111", "00010", "00010"], '5': ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
    '6': ["00110", "01000", "10000", "11110", "10001", "10001", "01110"], '7': ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
    '8': ["01110", "10001", "10001", "01110", "10001", "10001", "01110"], '9': ["01110", "10001", "10001", "01111", "00001", "00010", "01100"],
    '-': ["00000", "00000", "00000", "11111", "00000", "00000", "00000"], ' ': ["00000"] * 7, '!': ["00100"] * 5 + ["00000", "00100"],
}


def stencil(img, text, x0, ymid, cell_x, cell_y, colour, flip=False):
    """Paint text into an image array (row 0 at the bottom): letters advance along +x, upright along +y (flip: turned
    half round, for the other side of a body). cell_x/cell_y: pixels per font pixel."""
    n = len(text)
    for i, ch in enumerate(text):
        for r_, line in enumerate(FONT.get(ch, FONT[' '])):
            for c_, bit in enumerate(line):
                if bit != '1': continue
                gx, gy = i * 6 + c_, 6 - r_
                if flip: gx, gy = n * 6 - 2 - gx, 6 - gy
                u0 = int(x0 + gx * cell_x); v0 = int(ymid + (gy - 3.5) * cell_y)
                img[max(v0, 0):v0 + int(math.ceil(cell_y)), max(u0, 0):u0 + int(math.ceil(cell_x))] = colour
