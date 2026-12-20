"""TB-C Capacitor Bank: the superlaser's energy store. A 3.75 m stack part, 2.5 m long, also surface-attachable, in the
superlaser style (dark gunmetal plating, pale trim, copper bus work, glowing charge strips), with radial conduit
ports for the power conduits.

Two heavy 32-sided end plates (pale rim bands, bolt rings, a stencilled TB-C plate on each rim) and, at mid-height, a
solid mid belt (a deck from the core out to the hull, its outer face a plain 32-sided band 0.72 m tall at r = 1.875
between two pale lips at r = 1.895), which splits the bank into an upper and a lower tier. Each tier: eight armour
post halves (two with hazard-striped panels) between the plate and the belt, and eight chunky 16-sided capacitor
cans round a dark core column (copper bus rings), copper bus bars running from the core to each can's terminals.
Each can runs through the belt and carries a charge-indicator on its outer face above and below it: a black recessed
channel with three glowing segments. Nothing stands on the belt's plain face, so a conduit port can sit at any angle.

The conduit port (one, under the "port" empty; a module clones it at 360/N deg steps for N = 0..8 ports, starting
at +X): the generator's power-socket design, on +X at mid-height: a 0.68 m square bolted housing (its back buried
in the belt, its face at x = 1.92) with a pale ring and a copper collar round a sunken black port with three pins. The
mating face is the collar's face: centre (1.99, 0, 0), facing +X (the same r as the generator's sockets' collars).

Run with tools/model.py SuperlaserCapacitor. Writes model.mu, SuperlaserCapacitor.png (+_NRM, _Emissive). The
previews show 8 ports (cap8-*.png) and 3 ports (cap3-*.png): copies made in the preview step only.

Axes (Blender): the stack axis is Blender Z (KSP/Unity Y): centred on the origin, end faces at z = +-1.25 (the stack
nodes); the outer radius is 1.875 (the belt's face and the rims; the belt's lips 1.895) for node_attach on the side.
Transforms: "SuperlaserCapacitor" (the static body); glow group "charge" (an empty at the origin, identity) with the
charge strips' mesh "chargeGlow" under it; "port" (an empty at the origin, identity) with "portBody" (the port's
housing, ring, collar, pins and bolts), "portGlow" (the glowing ring round the port, on the main material) and
"collider" (convex, the housing out to the collar's face: x 1.80..1.99, y and z +-0.34) under it.
Collider: "collider" (a 24-sided convex cylinder, r 1.875, z +-1.25).
Texture (1024 x 1024): v 0-0.5 the superlaser swatches (slkit_power.NAMES); v 0.5-0.625, u 0-0.5 the TB-C plate.
Emissive: the glow swatches white (neutral (light grey unlit, white emissive), tinted at runtime with the fitted crystal's colour).
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'SuperlaserGenerator'))
import slkit_power as S
from slkit_power import K, mulib, zlathe, ring, placed, rz
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

PART = 'SuperlaserCapacitor'
R, HALF = 1.875, 1.25
PLATE_IN = 1.0                                   # the end plates' inner faces (|z|)
NCAP, CAP_R, CAP_A = 8, 1.22, 0.40              # cans: count, ring radius, apothem
CORE = 0.5
STRIP_X = CAP_R + CAP_A                         # the can's outer flat
SEGS = [(0.465, 0.54), (0.555, 0.63), (0.645, 0.72)]      # charge segments over the belt (mirrored under it)
BELT, LIP, R_LIP = 0.36, 0.42, 1.895            # the mid belt: plain face |z| < BELT (r = R), pale lips to |z| = LIP
SOCKET_X, PORT_X, PORT_H = 1.92, 1.99, 0.34    # the port: housing face, mating face (the copper collar's), half size
POST_Z = 0.38                                   # the posts' halves stop inside the belt's lips
PL = dict(w=0.62, h=0.13)
EXTRA = {'plateC': (0.004, 0.504, 0.496, 0.621)}


def end_plate(b, s):
    """The end plate at the s (+-1) end."""
    prof = [(HALF, 0.0), (HALF, 1.80), (1.19, R), (1.06, R), (PLATE_IN, 1.80), (PLATE_IN, 0.0)]
    names = ['hull', 'trim', 'trim', 'hull', 'panel']
    if s > 0:
        prof = [(z, r) for z, r in reversed(prof)]
        names = list(reversed(names))
    else:
        prof = [(-z, r) for z, r in prof]
    zlathe(b, prof, 32, 'hull', names)
    S.bolt_ring(b, s * HALF, 1.55, 24, normal_up=s > 0, size=0.035, h=0.018)
    S.bolt_ring(b, s * HALF, 0.55, 8, normal_up=s > 0, size=0.035, h=0.018, phase=math.pi / 8)


def can(b):
    """A capacitor can on +X (local frame), a flat facing out."""
    c = (CAP_R, 0, 0)
    prof = [(-PLATE_IN - 0.01, 0.0), (-PLATE_IN - 0.01, CAP_A + 0.025), (-0.90, CAP_A + 0.025), (-0.90, CAP_A),
            (0.82, CAP_A), (0.87, CAP_A - 0.06), (0.90, CAP_A - 0.06), (0.90, 0.0)]
    zlathe(b, prof, 16, 'hull', ['trim', 'trim', 'trim', 'hull', 'trim', 'trim', 'panel'], c=c)
    ring(b, -0.07, 0.07, CAP_A - 0.01, CAP_A + 0.015, 16, 'trim', c=c)
    for z0, z1 in ((-0.80, -0.72), (0.72, 0.80)):        # copper bands near the ends (over the channels' outer ends)
        ring(b, z0, z1, CAP_A - 0.01, CAP_A + 0.025, 16, 'copper', top='copperdark', bottom='copperdark', c=c)
    # Terminals on top (copper posts up to the plate) and the charge channel on the outer flat.
    for y in (-0.15, 0.15):
        K.nprism(b, (CAP_R - 0.08, y, 0.90), (0, 0, 1), 0.07, -0.005, 0.06, 10, 'copper', 'copperdark')
        K.nprism(b, (CAP_R - 0.08, y, 0.955), (0, 0, 1), 0.045, 0.0, PLATE_IN - 0.955 + 0.01, 8, 'steel')
    for s in (-1, 1):                                    # the charge channels over and under the belt
        z0, z1 = sorted((s * (SEGS[0][0] - 0.035), s * (SEGS[-1][1] + 0.04)))
        K.blk(b, (STRIP_X - 0.02, -0.075, z0), (STRIP_X + 0.012, 0.075, z1), 'trim', 0.012,
              special=[((1, 0, 0), 'recess')], axis='x')


def post(b):
    """An armour post on +X (local frame): an upper and a lower half, each from an end plate into the belt's lip."""
    for s in (-1, 1):
        z0, z1 = sorted((s * POST_Z, s * (PLATE_IN + 0.02)))
        K.blk(b, (1.56, -0.12, z0), (1.86, 0.12, z1), 'panel', 0.03, 'hull', axis='z', special=[((1, 0, 0), 'panel')])
        for z in (0.47, 0.90):
            K.bolt(b, (1.86, 0, s * z), (1, 0, 0), 0.025, 0.014)


def hazard(b):
    K.blk(b, (1.855, -0.085, 0.53), (1.866, 0.085, 0.84), 'hulldark', special=[((1, 0, 0), 'stripe')], axis='x')
    K.blk(b, (1.855, -0.085, -0.84), (1.866, 0.085, -0.53), 'hulldark', special=[((1, 0, 0), 'stripe')], axis='x')


def rim_plate(b, z):
    w, h = PL['w'], PL['h']
    K.blk(b, (R - 0.025, -w / 2, z - h / 2), (R + 0.006, w / 2, z + h / 2), 'hulldark', special=[((1, 0, 0), 'plateC')], axis='x')


def body(b):
    end_plate(b, -1); end_plate(b, 1)
    # The core column, its bus rings, and the bus bars out to the cans.
    zlathe(b, [(-PLATE_IN - 0.01, CORE), (PLATE_IN + 0.01, CORE)], 16, 'hulldark')
    for z in (-0.86, 0.86):
        ring(b, z - 0.07, z + 0.07, CORE - 0.01, CORE + 0.06, 16, 'copper', top='copperdark', bottom='copperdark')
    # The mid belt: a solid deck from the core out to the hull, its outer face plain all the way round (the ports'
    # band), pale lips standing 0.02 proud above and below it.
    zlathe(b, [(-LIP, CORE), (-LIP, R_LIP), (-BELT, R_LIP), (-BELT, R), (BELT, R), (BELT, R_LIP), (LIP, R_LIP), (LIP, CORE)],
           32, 'hull', ['hulldark', 'trim', 'trim', 'panel', 'trim', 'trim', 'hulldark'])
    for k in range(NCAP):
        t = 2 * math.pi * k / NCAP
        placed(b, can, rz(t))
        d = Vector((math.cos(t), math.sin(t), 0))
        for z in (0.86, -0.86):
            K.beam(b, d * (CORE + 0.04) + Vector((0, 0, z)), d * (CAP_R - CAP_A + 0.02) + Vector((0, 0, z)), (0, 0, 1), 0.05, 0.045, 'copper', 0.01)
        ta = t + math.pi / NCAP
        placed(b, post, rz(ta))
        if k in (1, 5): placed(b, hazard, rz(ta))
    placed(b, lambda bb: rim_plate(bb, 1.125), rz(math.radians(-67.5)))
    placed(b, lambda bb: rim_plate(bb, -1.125), rz(math.radians(112.5)))


def charge_glow():
    g = mulib.Builder()
    for k in range(NCAP):
        def segs(bb):
            for z0, z1 in SEGS:
                for s in (-1, 1):
                    za, zb = sorted((s * z0, s * z1))
                    K.blk(bb, (STRIP_X - 0.015, -0.045, za), (STRIP_X + 0.019, 0.045, zb), 'glow', 0.006, axis='x')
        placed(g, segs, rz(2 * math.pi * k / NCAP))
    return g


def port_body(b):
    """The conduit port (on +X at mid-height, facing +X), in the generator's power-socket style: a bolted housing
    (0.68 m square, its back buried in the belt), a pale ring and a copper collar round a sunken black port with three
    contact pins. The collar's face (x = PORT_X) is the mating face."""
    x0 = SOCKET_X
    K.blk(b, (1.80, -PORT_H, -PORT_H), (x0, PORT_H, PORT_H), 'hulldark', 0.05, special=[((1, 0, 0), 'hull')], axis='x')
    M = Matrix.Translation((x0, 0, 0)) @ Matrix.Rotation(math.pi / 2, 4, 'Y')       # (local Z -> +X)
    ring(b, -0.005, 0.02, 0.20, 0.25, 20, 'trim', M=M)
    ring(b, -0.005, PORT_X - x0, 0.13, 0.20, 20, 'copper', inner='recess', top='copperdark', M=M)
    K.nprism(b, (x0, 0, 0), (1, 0, 0), 0.135, -0.005, 0.012, 20, 'recess', 'recess')
    for k in range(3):                                   # contact pins in the port
        t = 2 * math.pi * k / 3 + math.pi / 2
        K.nprism(b, (x0 + 0.012, 0.06 * math.cos(t), 0.06 * math.sin(t)), (1, 0, 0), 0.022, -0.002, 0.04, 8, 'copper', 'steel')
    for y in (-0.27, 0.27):
        for z in (-0.27, 0.27):
            K.bolt(b, (x0, y, z), (1, 0, 0), 0.03, 0.016)


def port_glow():
    """A glowing ring round the port, on the housing's face."""
    g = mulib.Builder()
    n = 20
    p = lambda r, t: Vector((SOCKET_X + 0.004, r * math.cos(t), r * math.sin(t)))
    for j in range(n):
        t0, t1 = 2 * math.pi * j / n, 2 * math.pi * (j + 1) / n
        K.F(g, [p(0.26, t0), p(0.29, t0), p(0.29, t1), p(0.26, t1)], 'glow', (1, 0, 0))
    return g


def port_copies(model, port, n):
    """Preview only: n - 1 copies of the port (sharing its meshes) at 360/n deg steps, as the module makes them."""
    made = []
    for i in range(1, n):
        e = mulib.empty('portCopy', model, (0, 0, 0), (0, 0, 2 * math.pi * i / n)); made.append(e)
        for ch in port.children:
            if ch.type != 'MESH' or ch.name.startswith('collider'): continue
            c = ch.copy(); bpy.context.scene.collection.objects.link(c); c.parent = e; made.append(c)
    return made


def world_bvh(obs):
    bpy.context.view_layer.update()
    verts, polys = [], []
    for ob in obs:
        o = len(verts)
        verts += [ob.matrix_world @ v.co for v in ob.data.vertices]
        polys += [[o + i for i in p.vertices] for p in ob.data.polygons]
    return BVHTree.FromPolygons(verts, polys), verts, polys


def check_ports(model, port, hull, glow, n):
    """With n ports: no two ports touch, and a port meets the body only where its housing's back is buried in the
    belt's plain face (and never the charge glow)."""
    copies = port_copies(model, port, n)
    groups = [[c for c in port.children if c.type == 'MESH' and not c.name.startswith('collider')]]
    for e in [c for c in copies if c.type == 'EMPTY']:
        groups.append(list(e.children))
    bvh = [world_bvh(g)[0] for g in groups]
    bad = sum(len(bvh[i].overlap(bvh[j])) for i in range(n) for j in range(i + 1, n))
    tb, tv, tp = world_bvh([hull])
    cb = world_bvh([glow])[0]
    other = 0; glow_hits = 0
    for t in bvh:
        for _, f in t.overlap(tb):
            pts = [tv[i] for i in tp[f]]
            c = sum(pts, Vector()) / len(pts)
            on_belt = abs(c.z) <= BELT + 1e-4 and all(math.hypot(p.x, p.y) > R - 0.002 for p in pts)
            if not on_belt: other += 1
        glow_hits += len(t.overlap(cb))
    print(f'Port check, {n} ports: {bad} port-port overlaps, {other} body faces hit off the belt face, '
          f'{glow_hits} charge-glow hits')
    return copies


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    S.setup(EXTRA)
    tex, nrm, glow = S.texture(PART, out, [('plateC', (PL['w'], PL['h']), [('TB-C', 0.05, 0.68), ('CAPACITOR BANK', 0.028, 0.27)])], seed=22)
    mat = S.material(PART, tex, nrm, glow)
    model = mulib.root('model')
    b = mulib.Builder(); body(b)
    bo = K.mesh(PART, b, mat, model)
    gc = mulib.empty('charge', model, (0, 0, 0)); co = K.mesh('chargeGlow', charge_glow(), mat, gc)
    port = mulib.empty('port', model, (0, 0, 0))
    pb = mulib.Builder(); port_body(pb)
    po = K.mesh('portBody', pb, mat, port)
    pg = K.mesh('portGlow', port_glow(), mat, port)
    K.report(PART, [bo, co, po, pg])
    mulib.hull_collider(port, [Vector((x, y, z)) for x in (1.80, PORT_X) for y in (-PORT_H, PORT_H) for z in (-PORT_H, PORT_H)])
    pts = [Vector((R * math.cos(t), R * math.sin(t), z)) for t in [2 * math.pi * k / 24 for k in range(24)] for z in (-HALF, HALF)]
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        t = (0, 0, 0)
        for n in (3, 8):                                  # (the checks; the copies are removed again)
            for c in check_ports(model, port, bo, co, n): bpy.data.objects.remove(c)
        copies = port_copies(model, port, 8)
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('cap8-three-quarter.png', (8, -9.5, 5), t, True),
            ('cap8-side.png', (0.5, -13, 0.6), t, False),
            ('cap8-port-close.png', (4.6, -2.6, 0.9), (1.9, -0.3, 0.0), True),
            ('cap8-top.png', (2, -3, 11), t, False),
        ])
        for c in copies: bpy.data.objects.remove(c)
        nt = mat.node_tree                                # (undo the back-face set-up and the lights)
        nt.links.new(nt.nodes['Principled BSDF'].outputs[0], nt.nodes['Material Output'].inputs['Surface'])
        for ob in list(bpy.data.objects):
            if ob.type in ('LIGHT', 'CAMERA'): bpy.data.objects.remove(ob)
        port_copies(model, port, 3)
        K.previews(o['preview'], mat, glow, (1, 1, 1), [
            ('cap3-three-quarter.png', (8, -9.5, 5), t, True),
            ('cap3-side.png', (13, 0.5, 0.6), t, False),
            ('cap3-top.png', (2, -3, 11), t, False),
        ])


main()
