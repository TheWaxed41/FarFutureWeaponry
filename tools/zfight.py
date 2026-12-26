"""Find z-fighting in built models: faces of separate pieces that lie in one plane (within TOL), face the same way,
overlap, can be seen, and show different colours. Run inside Blender (needs the io_object_mu add-on):

    blender -b -P tools/zfight.py -- [--tol 0.0015] [--shard 0/8] <Part or file.mu> ...      (default: every part in assets/Parts)

A face counts as seen if the point just in front of it (1.2 mm) is outside every solid (a signed ray-crossing count,
so solids pushed into each other count right); "different colours" compares the main texture at that point on both
faces (within 0.02: same-colour overlaps can't flicker visibly). Objects that no part variant shows together (from the part.cfg
VARIANT GAMEOBJECTS) are not compared. Prints each hit: the two objects, the face normal and up to six points.
Faces pressed together inside the model, and overlaps of one colour, are harmless and not listed.
"""
import collections, os, re, sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

SHARD = (0, 1)      # (--shard 2/8: only every eighth triangle from the third on; all eight together check it all)
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIRS = [Vector(d).normalized() for d in ((0.31, 0.52, 0.79), (-0.6, 0.2, -0.77), (0.13, -0.95, 0.28))]


def exclusive_pairs(part):
    """Pairs of object names no VARIANT of the part shows together."""
    p = os.path.join(ROOT, 'configs', 'Parts', part, 'part.cfg')
    if not os.path.exists(p): return set()
    shown = []
    for block in re.findall(r'GAMEOBJECTS\s*\{([^}]*)\}', open(p).read()):
        shown.append({k: v.strip().lower() == 'true' for k, v in re.findall(r'(\w+)\s*=\s*(\w+)', block)})
    names = set(k for s in shown for k in s)
    return {frozenset((a, b)) for a in names for b in names if a != b and not any(s.get(a) and s.get(b) for s in shown)}


def check(mu, tol, exclusive):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.preferences.addon_enable(module='io_object_mu')
    bpy.ops.import_object.ksp_mu(filepath=mu, create_colliders=False)
    images = {}

    def image_of(o, mi):
        if mi >= len(o.material_slots) or o.material_slots[mi].material is None: return None
        m = o.material_slots[mi].material
        ims = [n.image for n in (m.node_tree.nodes if m.node_tree else []) if n.type == 'TEX_IMAGE' and n.image]
        ims = [i for i in ims if not any(k in i.name.lower() for k in ('nrm', 'normal', 'emis', 'bump'))] or ims
        if not ims: return None
        im = ims[0]
        if im.name not in images:
            w, h = im.size
            images[im.name] = np.array(im.pixels[:], np.float32).reshape(h, w, im.channels)[:, :, :3] if w else None
        return im.name

    def top_object(o):
        """The object's name as part.cfg GAMEOBJECTS know it (the importer adds a suffix)."""
        return o.name.split('∧')[0].split('.')[0]

    tris = []   # (object, piece, [p0 p1 p2], normal, [uv0 uv1 uv2], image)
    for o in bpy.data.objects:
        if o.type != 'MESH' or 'col' in o.name.lower() or o.muproperties.collider not in ('MU_COL_NONE', ''): continue
        bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world)
        piece, k = {}, 0
        for f in bm.faces:               # (pieces: connected groups of faces)
            if f.index in piece: continue
            stack = [f]; piece[f.index] = k
            while stack:
                g = stack.pop()
                for e in g.edges:
                    for h in e.link_faces:
                        if h.index not in piece: piece[h.index] = k; stack.append(h)
            k += 1
        uvl = bm.loops.layers.uv.active
        names, p = [], o                 # (the object and its parents: a variant may switch any of them)
        while p is not None: names.append(top_object(p)); p = p.parent
        for t in bm.calc_loop_triangles():
            p = [np.array(l.vert.co) for l in t]
            n = np.cross(p[1] - p[0], p[2] - p[0]); ar = np.linalg.norm(n)
            if ar < 1e-9: continue
            tris.append((o.name, piece[t[0].face.index], p, n / ar,
                         [np.array(l[uvl].uv) if uvl else np.zeros(2) for l in t], image_of(o, t[0].face.material_index),
                         set(names)))
        bm.free()
    if not tris: return []
    trees = {}

    def tree(i):
        """A ray-cast tree of the faces that can be seen together with triangle i (other variants left out)."""
        away = frozenset(b for a in tris[i][6] for pair in exclusive if a in pair for b in pair if b != a)
        if away not in trees:
            V, F = [], []
            for t in tris:
                if t[6] & away: continue
                k = len(V); V += [Vector(p) for p in t[2]]; F.append((k, k + 1, k + 2))
            trees[away] = BVHTree.FromPolygons(V, F, epsilon=0.0)
        return trees[away]

    def solid_at(p, i):
        bvh, votes = tree(i), 0
        for d in DIRS:
            n, o = 0, Vector(p)
            for _ in range(400):
                loc, nn, idx, dist = bvh.ray_cast(o, d)
                if loc is None: break
                for _, fn, _, _ in bvh.find_nearest_range(loc, 2e-6):   # (every face there: same-plane faces too)
                    n += 1 if fn.dot(d) > 0 else -1
                o = loc + d * 1e-5
            votes += n > 0
        return votes >= 2

    def colour(k, q):
        A, B, C = tris[k][2]; n = np.cross(B - A, C - A); a2 = np.dot(n, n)
        w1 = np.dot(np.cross(q - A, C - A), n) / a2; w2 = np.dot(np.cross(B - A, q - A), n) / a2
        uv = (1 - w1 - w2) * tris[k][4][0] + w1 * tris[k][4][1] + w2 * tris[k][4][2]
        im = images.get(tris[k][5])
        if im is None: return np.zeros(3)
        h, w = im.shape[:2]; x = int((uv[0] % 1.0) * (w - 1)); y = int((uv[1] % 1.0) * (h - 1))
        return im[max(0, y - 1):y + 2, max(0, x - 1):x + 2].reshape(-1, 3).mean(0)

    def apart(i, j):
        return any(frozenset((a, b)) in exclusive for a in tris[i][6] for b in tris[j][6])

    G = [(u, v) for u in np.linspace(0.02, 0.96, 16) for v in np.linspace(0.02, 0.96, 16) if u + v < 0.98]

    def overlap(i, j):
        """A point on triangle i, inside triangle j (seen along their normal), in the open, where they differ."""
        (a0, a1, a2), (b0, b1, b2), n = P[i], P[j], N[i]
        for u, v in G:
            q = a0 + u * (a1 - a0) + v * (a2 - a0)
            c = [np.dot(np.cross(B - A, q - A), n) for A, B in ((b0, b1), (b1, b2), (b2, b0))]
            if not (all(x > 1e-9 for x in c) or all(x < -1e-9 for x in c)): continue
            if abs(np.dot(N[j], q) - D[j]) >= tol: continue          # (the real gap there, tilted faces too)
            if solid_at(Vector(q + n * 0.0012), i): continue
            if tris[i][5] == tris[j][5] and np.abs(colour(i, q) - colour(j, q)).max() <= 0.02: continue
            return q
        return None

    N = np.array([t[3] for t in tris]); D = np.array([np.dot(t[3], t[2][0]) for t in tris]); P = np.array([t[2] for t in tris])
    lo, hi = P.min(1), P.max(1)
    hits = collections.OrderedDict()
    for i in range(SHARD[0], len(tris), SHARD[1]):
        cand = np.where((N @ N[i] > 0.9995) & (np.abs(D - D[i]) < tol) & np.all(lo <= hi[i] + 1e-6, 1) & np.all(hi >= lo[i] - 1e-6, 1))[0]
        for j in cand:
            if j <= i or (tris[j][0] == tris[i][0] and tris[j][1] == tris[i][1]) or apart(i, j): continue
            q = overlap(i, j)
            if q is None: q = overlap(j, i)
            if q is not None:
                hits.setdefault((tris[i][0], tris[j][0], tuple(np.round(N[i], 2))), []).append(tuple(np.round(q, 3)))
    return [(k, sorted(set(v))[:6]) for k, v in hits.items()]


def main():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    tol = 0.0015
    if '--tol' in a: i = a.index('--tol'); tol = float(a[i + 1]); del a[i:i + 2]
    if '--shard' in a: i = a.index('--shard'); globals()['SHARD'] = tuple(int(x) for x in a[i + 1].split('/')); del a[i:i + 2]
    parts = a or sorted(os.listdir(os.path.join(ROOT, 'assets', 'Parts')))
    total = 0
    for part in parts:
        if part.endswith('.mu'):         # (a model file: variants from the part named like it or its folder, if any)
            name = os.path.splitext(os.path.basename(part))[0]
            ex = exclusive_pairs(name) or exclusive_pairs(os.path.basename(os.path.dirname(os.path.abspath(part))))
            hits = check(os.path.abspath(part), tol, ex); total += len(hits)
            print(f'{part}: {len(hits)} z-fighting spot(s)', flush=True)
            for (o1, o2, n), pts in hits: print(f'    {o1} / {o2}, normal {n}: {pts}', flush=True)
            continue
        d = os.path.join(ROOT, 'assets', 'Parts', part)
        if not os.path.isdir(d): print(f'{part}: no such part'); continue
        ex = exclusive_pairs(part)
        for f in sorted(os.listdir(d)):
            if not f.endswith('.mu'): continue
            hits = check(os.path.join(d, f), tol, ex)
            total += len(hits)
            print(f'{part}/{f}: {len(hits)} z-fighting spot(s)', flush=True)
            for (o1, o2, n), pts in hits: print(f'    {o1} / {o2}, normal {n}: {pts}', flush=True)
    print(f'zfight: {total} spot(s) in all')


main()
