"""Gauss Cannon Turret: "basically just the cannon on a fancy gimbal". The user picked gyro rings: the same bare
twin-rail cannon (models/GaussCannon/cannon.py, scale 1, without its hull saddle) held inside two nested gimbal rings,
like a gyroscope, on a pedestal.

- Static: a round armoured base on the hull (1.4 m across, 0.2 m tall).
- "yawTransform" (empty at the origin, identity; BDArmory turns it about +Z): a turntable drum, a cradle block with
  two cheek plates, and the OUTER ring standing in the XZ plane (axis along Y), centred on the pivot at (0, 0, H), its
  bottom sunk in the cradle. Bearing hubs and pins on it at (+-R1, 0, H).
- "pitchTransform" (empty at (0, 0, H), identity, child of yawTransform; pitches about its X, positive lifts the
  front): the INNER ring (horizontal at rest, axis Z), pinned to the outer ring by bosses at (+-R2, 0, 0), with a blue
  glow band round its outside ("ringGlow"); the cannon lies along the ring's Y diameter, its bore on the pivot,
  held by two big clamp blocks where the ring crosses it (the front one round the rails' first clamp, the back one
  round the breech). "fireTransform" (identity) 3 cm in front of the rail ends.
- Glows: "railGlow" (the core in the rail gap, child of the cannon mesh) and "ringGlow" (child of pitchTransform);
  suggested colour (80, 160, 255) for both.
- Colliders: the base (static, with the drum), the cradle (yaw), the cannon (pitch).
Pitch range -5 to +50 deg; main() checks the clearance of everything that pitches against everything static or yawing
by sampling it.

Run with tools/model.py GaussTurret. Writes model.mu, GaussTurret.png (+_NRM, _Emissive); texture layout as cannon.py.
Axes (Blender): +Z out of the hull, +Y forward (the bore at rest).
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'GaussCannon')); sys.path.insert(0, os.path.join(HERE, '..'))
import bmesh
from mathutils import Matrix, Vector

import mulib
from mulib import revolve
import cannon as C
from cannon import sw, sw_any, cbox, uv_by, xprism, cap, S

# Sizes (m), the turret's frame (Z up).
BASE_R, BASE_H = 0.70, 0.20            # the armoured base on the hull
DRUM_R, DRUM_TOP = 0.45, 0.34          # the turntable drum
H = 1.30                               # the pivot (both ring centres)
R1, T1, W1 = 0.75, 0.12, 0.07          # the outer ring: mean radius, radial thickness, half its depth (along Y)
R2, T2, W2 = 0.62, 0.10, 0.05          # the inner ring: mean radius, radial thickness, half its height (along Z)
CRADLE_X, CRADLE_Y, CRADLE_TOP = 0.26, 0.16, 0.63
CHEEK_W0, CHEEK_W1, CHEEK_TOP = 0.34, 0.17, 0.75   # the cheek plates: half width at the bottom and top, top
DY = C.CLAMPS[0] - R2                  # the cannon's shift back so its first clamp sits where the ring crosses the rails
PITCH = (-5, 50)
SEG = 48


def upright(bm):
    """Turn geometry built round the Y axis to stand along +Z (y becomes z, z becomes -y)."""
    bmesh.ops.rotate(bm, verts=list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def merge(b, other, mat=None):
    import bpy
    if mat is not None:
        bmesh.ops.transform(other.bm, matrix=mat, verts=list(other.bm.verts))
        if mat.to_3x3().determinant() < 0: bmesh.ops.reverse_faces(other.bm, faces=list(other.bm.faces))
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def cylinder(b, y0, y1, r, uv, seg=24, uv_cap=None):
    """A closed cylinder along Y."""
    rings = revolve(b, [(y0, r), (y1, r)], lambda y, a: uv, True, 0, 0, seg)
    cap(b, rings[0], (0, y0, 0), uv_cap or uv, Vector((0, -1, 0)))
    cap(b, rings[-1], (0, y1, 0), uv_cap or uv, Vector((0, 1, 0)))


def along_x(s=1):
    """A matrix turning geometry built along +Y to lie along +X (s = -1: along -X, mirrored)."""
    m = Matrix.Rotation(-math.pi / 2, 4, 'Z')
    return Matrix.Scale(-1, 4, (1, 0, 0)) @ m if s < 0 else m


def ring(b, r, t, w, uv_faces, uv_rim, seg=SEG):
    """A ring of rectangular section round the Y axis: mean radius r, radial thickness t, from y = -w to w. The front and
    back faces map uv_faces, the inner and outer rims uv_rim (flat-shaded between, smooth round)."""
    r0, r1 = r - t / 2, r + t / 2
    revolve(b, [(-w, r1), (w, r1)], lambda y, a: uv_rim, True, 0, 0, seg)        # outer rim (faces out)
    revolve(b, [(w, r0), (-w, r0)], lambda y, a: uv_rim, True, 0, 0, seg)        # inner rim (faces the axis)
    revolve(b, [(-w, r0), (-w, r1)], lambda y, a: uv_faces, False, 0, 0, seg)    # back face
    revolve(b, [(w, r1), (w, r0)], lambda y, a: uv_faces, False, 0, 0, seg)      # front face

# ---------------------------------------------------------------- static base

def base():
    b = mulib.Builder()
    prof = [(-0.01, BASE_R), (BASE_H - 0.07, BASE_R), (BASE_H, BASE_R - 0.07), (BASE_H, DRUM_R - 0.02)]
    rings = revolve(b, prof[:2], sw_any('navy'), False, 0, 0, SEG)
    revolve(b, prof[1:3], sw_any('gun'), False, 0, 0, SEG)
    rt = revolve(b, prof[2:], sw_any('base'), False, 0, 0, SEG)
    cap(b, rt[-1], (0, BASE_H, 0), sw('base'), Vector((0, 1, 0)))
    cap(b, rings[0], (0, -0.01, 0), sw('base'), Vector((0, -1, 0)))
    # Six armour blocks round the chamfer (15 cm).
    for k in range(6):
        a = 2 * math.pi * (k + 0.5) / 6
        c = Vector((math.cos(a), 0, math.sin(a))); tn = Vector((-math.sin(a), 0, math.cos(a)))
        mulib.box(b, c * (BASE_R - 0.06) + Vector((0, BASE_H - 0.02, 0)), (0.12, 0.1, 0.18), sw('dark'), (c, Vector((0, 1, 0)), tn))
    upright(b.bm)
    return b

# ---------------------------------------------------------------- yaw: drum, cradle, outer ring

def yoke():
    b = mulib.Builder()
    d = mulib.Builder()
    prof = [(BASE_H - 0.005, DRUM_R - 0.02), (BASE_H + 0.015, DRUM_R), (DRUM_TOP - 0.025, DRUM_R), (DRUM_TOP, DRUM_R - 0.03)]
    rd = revolve(d, prof, sw_any('dark'), False, 0, 0, SEG)
    cap(d, rd[-1], (0, DRUM_TOP, 0), sw('gun'), Vector((0, 1, 0)))
    cap(d, rd[0], (0, BASE_H - 0.005, 0), sw('dark'), Vector((0, -1, 0)))
    upright(d.bm); merge(b, d)
    # The cradle block, its top navy, and a cheek plate either side of the ring (front and back).
    cbox(b, (-CRADLE_X, -CRADLE_Y, DRUM_TOP - 0.02), (CRADLE_X, CRADLE_Y, CRADLE_TOP), 0.04, uv_by('gun', pz='navy'))
    for s in (-1, 1):
        ch = mulib.Builder()
        y0, y1 = (W1 + 0.005, W1 + 0.065) if s > 0 else (-W1 - 0.065, -W1 - 0.005)
        xprism(ch, [(-CHEEK_W0, CRADLE_TOP - 0.05), (CHEEK_W0, CRADLE_TOP - 0.05), (CHEEK_W1, CHEEK_TOP), (-CHEEK_W1, CHEEK_TOP)], y0, y1,
               S('navy'), S('gun'))
        merge(b, ch, Matrix.Rotation(math.pi / 2, 4, 'Z'))       # (its x becomes y: the plate stands across Y)
    # The outer ring round the pivot (axis Y): navy faces, gunmetal rims.
    o = mulib.Builder()
    ring(o, R1, T1, W1, sw('navy'), sw('gun'))
    # The bearing hubs on its sides (outside), pins through to the inner ring's bosses.
    for s in (-1, 1):
        hb = mulib.Builder()
        cylinder(hb, R1 + T1 / 2 - 0.01, R1 + T1 / 2 + 0.07, 0.13, sw('dark'), 24, sw('gun'))
        cylinder(hb, R1 + T1 / 2 + 0.07, R1 + T1 / 2 + 0.11, 0.075, sw('steel'), 16)
        cylinder(hb, R2 + T2 / 2 + 0.005, R1 - T1 / 2 + 0.01, 0.05, sw('steel'), 16)
        merge(o, hb, along_x(s))
    merge(b, o, Matrix.Translation((0, 0, H)))
    return b

# ---------------------------------------------------------------- pitch: inner ring, clamps (the cannon is its own)

def inner():
    b = mulib.Builder()
    ring(b, R2, T2, W2, sw('gun'), sw('dark'))
    upright(b.bm)
    for s in (-1, 1):
        bo = mulib.Builder()
        cylinder(bo, R2 - T2 / 2 - 0.02, R2 + T2 / 2 + 0.009, 0.09, sw('gun'), 24, sw('navy'))
        merge(b, bo, along_x(s))
    # The clamp blocks where the ring crosses the cannon: round the rails' first clamp, and round the breech.
    cz = C.CL_Z0 - C.BORE_Z
    cbox(b, (-C.CL_X - 0.045, R2 - C.CL_L / 2 - 0.025, cz - 0.04), (C.CL_X + 0.045, R2 + C.CL_L / 2 + 0.025, C.CL_Z1 - C.BORE_Z + 0.04),
         0.04, uv_by('gun', pz='navy', nz='navy'))
    cbox(b, (-C.BR_X - 0.045, -R2 - 0.08, C.BR_Z0 - C.BORE_Z - 0.04), (C.BR_X + 0.045, -R2 + 0.08, C.CAP_Z1 - C.BORE_Z + 0.03),
         0.04, uv_by('gun', pz='navy', nz='navy'))
    return b


def glow_band():
    """The glow band round the inner ring's outside (1 cm proud, 5 cm tall)."""
    b = mulib.Builder()
    r0, r1, w = R2 + T2 / 2 - 0.005, R2 + T2 / 2 + 0.007, 0.025
    revolve(b, [(-w, r1), (w, r1)], sw_any('glow'), True, 0, 0, SEG)
    revolve(b, [(-w, r0), (-w, r1)], sw_any('glow'), False, 0, 0, SEG)
    revolve(b, [(w, r1), (w, r0)], sw_any('glow'), False, 0, 0, SEG)
    upright(b.bm)
    return b

# ---------------------------------------------------------------- clearance

def samples(obs, step=0.04):
    """Points along every edge of these mesh objects (in their parent chain's frame up to pitchTransform)."""
    pts = []
    for ob, m in obs:
        me = ob.data
        for e in me.edges:
            a = m @ me.vertices[e.vertices[0]].co; c = m @ me.vertices[e.vertices[1]].co
            n = max(1, int((c - a).length / step))
            pts += [a + (c - a) * (i / n) for i in range(n + 1)]
    return pts


def inside_static(p):
    """Which static or yawing solid (if any) the turret-frame point p is in (2 cm margin)."""
    m = 0.02
    r = math.hypot(p.x, p.y)
    if r < BASE_R + m and p.z < BASE_H + m: return 'base'
    if r < DRUM_R + m and p.z < DRUM_TOP + m: return 'drum'
    if abs(p.x) < CRADLE_X + m and abs(p.y) < CRADLE_Y + m and p.z < CRADLE_TOP + m: return 'cradle'
    if abs(p.y) < W1 + 0.07 + m and p.z < CHEEK_TOP + m:
        f = min(1, max(0, (p.z - CRADLE_TOP + 0.05) / (CHEEK_TOP - CRADLE_TOP + 0.05)))
        if abs(p.x) < CHEEK_W0 + (CHEEK_W1 - CHEEK_W0) * f + m: return 'cheeks'
    if abs(p.y) < W1 + m and R1 - T1 / 2 - 0.003 < math.hypot(p.x, p.z - H) < R1 + T1 / 2 + m: return 'outer ring'
    return None


def check(pts):
    worst = {}
    lowest = (1e9, None)
    for deg in range(PITCH[0], PITCH[1] + 1):
        rot = Matrix.Rotation(math.radians(deg), 3, 'X')
        for p in pts:
            q = rot @ p + Vector((0, 0, H))
            hit = inside_static(q)
            if hit: worst.setdefault(hit, []).append(deg)
            # Clearance above the base / drum / cradle tops for points over them.
            r = math.hypot(q.x, q.y)
            top = CRADLE_TOP if (abs(q.x) < CRADLE_X and abs(q.y) < CRADLE_Y) else DRUM_TOP if r < DRUM_R else BASE_H if r < BASE_R else 0
            if q.z - top < lowest[0]: lowest = (q.z - top, deg)
    return worst, lowest


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    mat, glow = C.material(out, 'GaussTurret')
    model = mulib.root('model')
    b = base(); tris = b.tris()
    C.mesh('base', b, mat, model)
    yaw = mulib.empty('yawTransform', model, (0, 0, 0))
    y = yoke(); tris += y.tris()
    C.mesh('yoke', y, mat, yaw)
    pitch = mulib.empty('pitchTransform', yaw, (0, 0, H))
    i = inner(); tris += i.tris()
    iob = C.mesh('innerRing', i, mat, pitch)
    rg = mulib.empty('ringGlow', pitch, (0, 0, 0))
    g = glow_band(); tris += g.tris()
    C.mesh('ringGlowBand', g, mat, rg)
    gun, rail_glow, t = C.build_gun(pitch, mat, 'cannon', with_saddle=False, location=(0, -DY, -C.BORE_Z)); tris += t
    mulib.empty('fireTransform', pitch, tuple(C.MUZZLE + Vector((0, -DY, -C.BORE_Z))))
    # Colliders: base and drum (static), the cradle (yaw), the cannon in its clamps (pitch).
    pts = [Vector((r * math.cos(a), r * math.sin(a), z)) for a in [2 * math.pi * k / 16 for k in range(16)]
           for r, z in ((BASE_R, 0), (BASE_R, BASE_H - 0.07), (DRUM_R, DRUM_TOP))]
    mulib.hull_collider(model, pts, 'baseCollider')
    mulib.box_collider(yaw, (-CHEEK_W0, -CRADLE_Y, DRUM_TOP), (CHEEK_W0, CRADLE_Y, CHEEK_TOP), 'cradleCollider')
    sh = Vector((0, -DY, -C.BORE_Z))
    mulib.box_collider(pitch, (-C.BR_X - 0.05, C.BR_Y0 - 0.02 + sh.y, C.BR_Z0 - 0.05 + sh.z),
                       (C.BR_X + 0.05, C.RAIL_Y1 + sh.y, C.CAP_Z1 + 0.04 + sh.z), 'cannonCollider')
    # Clearance over the pitch range.
    mv = samples([(gun, Matrix.Translation(sh)), (rail_glow, Matrix.Translation(sh)), (iob, Matrix.Identity(4))])
    hits, (low, at) = check(mv)
    allv = [v.co for v in b_verts(model)]
    lo = Vector([min(p[k] for p in allv) for k in range(3)]); hi = Vector([max(p[k] for p in allv) for k in range(3)])
    print(f'Gauss turret: {tris} triangles; extents x {lo.x:.3f}..{hi.x:.3f}, y {lo.y:.3f}..{hi.y:.3f}, z {lo.z:.3f}..{hi.z:.3f} '
          f'(at rest); pivot {H} m, cannon {C.BR_Y0 - 0.02 - DY:.2f}..{C.RAIL_Y1 - DY:.2f} m along it.')
    print(f'Clearance, pitch {PITCH[0]}..{PITCH[1]} deg, {len(mv)} sample points: '
          + (f'HITS {", ".join(f"{k} at {min(v)}..{max(v)} deg" for k, v in hits.items())}' if hits else 'no hits')
          + f'; least height over base/drum/cradle tops {low * 100:.1f} cm (at {at} deg)', flush=True)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        C.preview_glow(mat, glow)
        def pose(yw, pt):
            def f():
                yaw.rotation_euler = (0, 0, math.radians(yw)); pitch.rotation_euler = (math.radians(pt), 0, 0)
            return f
        t = (0, 0.3, 1.0)
        mulib.render_previews(o['preview'], [
            ('turret-rest.png', (5.0, 5.6, 3.2), pose(0, 0), t),
            ('turret-rest-side.png', (8.0, 0.3, 1.4), pose(0, 0), t),
            ('turret-rest-rear.png', (-4.6, -5.4, 3.0), pose(0, 0), t),
            ('turret-aim.png', (5.4, 4.2, 2.6), pose(30, 40), (0, 0.3, 1.3)),
            ('turret-aim-side.png', (7.5, -1.5, 1.6), pose(0, 50), (0, 0, 1.2)),
            ('turret-aim-low.png', (7.5, -1.5, 1.6), pose(0, -5), (0, 0, 1.2)),
        ])


def b_verts(model):
    """Every render-mesh vertex of the model (world positions via each object's world matrix)."""
    import bpy
    bpy.context.view_layer.update()
    out = []
    for ob in bpy.data.objects:
        if ob.type == 'MESH' and not ob.hide_render:
            out += [type('V', (), {'co': ob.matrix_world @ v.co})() for v in ob.data.vertices]
    return out


if __name__ == '__main__':
    main()
