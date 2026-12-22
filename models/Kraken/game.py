# The Kraken for the game (run by build.py --game): every piece in one mesh, moved by Kraken.shader. Its limbs aren't in it as shapes
# but as places along a limb (which, how far down it, how far out from its middle), so the limbs' points alone move it.
# The file: "FFWKRAK1", then, deflated: how many limbs, points of each, corners, and triangle corners in each of the 4 parts; the limbs
# (KrakenSwim.cs reads them); each corner number by number (all the x's, all the y's ...); the triangles.
import struct, zlib
KIND = {'body': 0, 'limb': 1, 'fin': 2, 'web': 3, 'heart': 4, 'eye': 5}
MAT = {'body': 0, 'arm': 1, 'tentacle': 2, 'tendril': 3, 'fin': 4, 'web': 5, 'suckers': 6, 'lid': 7, 'heart': 0, 'vein': 1, 'pulse': 1, 'eye': 0, 'halo': 0}
PART = {'heart': 1, 'vein': 1, 'pulse': 1, 'eye': 2, 'halo': 3}       # (0: its flesh)
def normals(v, f):
    n = np.zeros_like(v); a, b, c, d = (v[f[:, k]] for k in range(4)); q = np.cross(c - a, d - b)
    for k in range(4): np.add.at(n, f[:, k], q)
    # (where a ring's last side meets its first the corners are shared already)
    return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-20)
cols = []; parts = [[], [], [], []]; at = 0; tally = {}
for (name, v, f, rest, u, edge, fn), how in zip(meshes, hows):
    kind = name.rstrip('-0123456789'); n = len(v); how = how or ('body',); P = v; a4 = np.zeros((n, 4)); a4[:, 0] = KIND[how[0]]
    if how[0] == 'limb':
        _, limb, q, Q, length = how; a4[:, 1] = limb; a4[:, 2] = q; P = Q; N = normals(np.stack([Q[:, 0], Q[:, 1], Q[:, 2] + q * length], -1), f)
        out = (N[:, :2] * Q[:, :2]).sum(1).sum()
        if out < 0: N = -N
    elif how[0] == 'fin': _, side, q, U, P = how; a4[:, 1:] = np.stack([np.full(n, side), q, U], -1); N = np.tile([0.0, 1, 0], (n, 1))
    elif how[0] == 'web': _, l0, l1, q, w, U = how; a4[:, 1:] = np.stack([np.full(n, l0), q, np.full(n, l1)], -1); P = np.stack([w, U, 0 * w], -1); N = np.tile([0.0, 1, 0], (n, 1))
    else:
        N = normals(v, f); mid = v.mean(0)
        if kind in ('body', 'heart', 'eye', 'halo') and (N * (v - mid)).sum() < 0: N = -N
        if how[0] == 'eye': a4[:, 1] = how[1]
    cols.append(np.hstack([P, N, a4, rest, u[:, None], edge[:, None], np.full((n, 1), MAT[kind])]))
    t = np.vstack([f[:, [0, 1, 2]], f[:, [0, 2, 3]]]); w = v[t]; big = np.linalg.norm(np.cross(w[:, 1] - w[:, 0], w[:, 2] - w[:, 0]), axis=1) > 1e-14
    parts[PART.get(kind, 0)].append(t[big] + at); at += n; tally[kind] = tally.get(kind, 0) + int(big.sum())
C = np.vstack(cols).astype('<f4'); parts = [np.vstack(p) for p in parts]
C = (np.round(C.view('<u4').astype(np.int64) / 16) * 16).astype('<u4').view('<f4')           # (their last 4 bits are noise: smaller without)
L = b''
for l in LIMBS:
    L += struct.pack('<i', ('arm', 'tentacle', 'tendril').index(l.kind)) + struct.pack('<16d', *l.base, *l.out, l.length, l.spread, l.curl, l.hug, l.waves[0][0], l.waves[0][1], l.waves[0][2], l.waves[0][3], 0, 0)[:112] + struct.pack('<4d', *l.waves[1])
raw = struct.pack('<8i', len(LIMBS), NODES, len(C), C.shape[1], *[p.size for p in parts]) + L + C.T.tobytes() + b''.join(np.ascontiguousarray(p, '<i4').tobytes() for p in parts)
co = zlib.compressobj(9, zlib.DEFLATED, -15); data = b'FFWKRAK1' + co.compress(raw) + co.flush()
os_out = OUT; open(os_out, 'wb').write(data)
print('KRAKEN for the game:', len(C), 'corners,', sum(len(p) for p in parts), 'triangles', tally, f'{len(data) / 1e6:.1f} MB')
