"""Shared kit for the four beam-path superlaser parts: SuperlaserShaft, SuperlaserFocusCoil, SuperlaserChamber and
SuperlaserGuideCoil (their models/<Part>/build.py import it from this folder).

Built on models/TachyonCell/ammokit.py (a swatch atlas: every flat face maps onto a whole swatch, whose worn lighter
rim and bevel follow the face's outline, so faceted bands read as plating with panel lines), adding pieces for bodies
round the stack axis:
- zlathe: a faceted body of revolution round Blender Z (the stack axis, KSP/Unity Y) from a profile
  [(z, r, swatch[, span])]: r is the apothem (the flats sit at r, the corners a little further out); span groups that
  many facets of a band into one panel (one swatch across them);
- sector: an annular-sector block (r0..r1, z0..z1, angles a0..a1), its faces on chosen swatches, any of them left out;
- obox: an oriented box (a plate or pad standing on a curved wall), its front face on any region;
- chevron: a raised arrow (a chevron in two convex halves) pointing along a given direction;
- ring_colliders: a ring of convex sector hulls round the open bore (the bore stays open).
Faces on the 'glow' swatch go into a separate builder (Builders.g), which becomes the glow group's mesh.

Shared style: charcoal-gunmetal hull (0.18, 0.19, 0.21), pale grey trim (0.55, 0.57, 0.60), copper windings
(0.74, 0.44, 0.26), black recesses, a darker bore liner, and neutral glow strips: the 'glow' swatch is a light grey
(0.72, 0.74, 0.76) in the albedo and white (GLOW) in the emissive map, so the strips read pale grey unlit and take
their colour at runtime from the plugin (the fitted amplification crystal's colour; light grey with no crystal) through
the material's _EmissiveColor (a dim white by default, which ModuleFFWStateGlow drives).
Atlas (1024 x 1024): v 0-0.5 the swatches (SWATCHES, 8 columns x 2 rows); v 0.5-0.75 the stencilled code plate.
Angles: measured from +X towards +Y (Blender), so -Y (KSP -Z) is 270 deg.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'TachyonCell'))
sys.path.insert(0, os.path.join(HERE, '..'))
import bpy
from mathutils import Vector

import mulib
import ammokit as K
from ammokit import F

R_OUT, R_BORE = 1.875, 1.2
GLOW = (1.0, 1.0, 1.0)              # the glow swatch's emissive colour (tinted at runtime)
Z = Vector((0, 0, 1))
D = math.radians

SWATCHES = ['hull', 'hulldark', 'trim', 'trimdark', 'copper', 'copperdark', 'recess', 'liner',
            'bolt', 'glow', 'panel']
EXTRA = {'stencil': (0.004, 0.504, 0.996, 0.746)}
SPEC = {'hull': ((0.18, 0.19, 0.21), 1.75, 0.45), 'hulldark': ((0.12, 0.125, 0.14), 1.6, 0.4),
        'trim': ((0.55, 0.57, 0.60), 1.15, 0.55), 'trimdark': ((0.34, 0.35, 0.38), 1.35, 0.5),
        'copper': ((0.74, 0.44, 0.26), 1.2, 0.8), 'copperdark': ((0.50, 0.29, 0.16), 1.3, 0.65),
        'recess': ((0.03, 0.032, 0.036), 1.0, 0.15), 'liner': ((0.075, 0.08, 0.09), 2.0, 0.35),
        'bolt': ((0.42, 0.43, 0.46), 1.2, 0.6), 'glow': ((0.72, 0.74, 0.76), 1.0, 0.6),
        'panel': ((0.215, 0.225, 0.25), 1.6, 0.45)}


def texture(part, out, size, lines, seed=0):
    """The atlas, with the code plate (size: (w, h) m; lines: [(text, letter height m, centre height 0-1)])."""
    K.setup(SWATCHES, EXTRA)
    ink = (0.84, 0.86, 0.88)
    plates = [dict(reg=EXTRA['stencil'], size=size, bg=(0.085, 0.09, 0.10), border=(0.55, 0.57, 0.60), border_w=0.012,
                   lines=[(t, h, m, ink) for t, h, m in lines], bar=(0.45, 0.008, (0.62, 0.64, 0.67)))]
    return K.texture(part, out, SPEC, {'glow': GLOW}, plates, seed=seed)


def material(part, tex, nrm, glow):
    return K.material(part, tex, nrm, glow, (1, 1, 1), idle=0.4)


class Builders:
    """The part's main mesh (m) and its glow group's mesh (g); b['glow'] is g, any other swatch m."""
    def __init__(self):
        self.m = mulib.Builder(); self.g = mulib.Builder()

    def __getitem__(self, name):
        return self.g if name == 'glow' else self.m


def P(r, a, z):
    return Vector((r * math.cos(a), r * math.sin(a), z))


def radial(a): return Vector((math.cos(a), math.sin(a), 0))


def tangent(a): return Vector((-math.sin(a), math.cos(a), 0))


def zlathe(bs, prof, n, rot=None):
    """
    A faceted body of revolution round Z: profile [(z, r, swatch[, span])], each entry naming the band from it to the
    next. Faces point away from the axis while z increases along the profile (so walk an annulus anticlockwise in
    (r, z): up the outside, inward across the top, down the bore, out across the bottom); at a constant z they face
    -Z when r grows and +Z when it shrinks. rot: the first corner's angle (default pi/n: flats centred on 0, 90 deg...).
    """
    rot = math.pi / n if rot is None else rot
    k = 1 / math.cos(math.pi / n)
    for i in range(len(prof) - 1):
        z0, r0, nm = prof[i][:3]
        span = prof[i][3] if len(prof[i]) > 3 else 1
        z1, r1 = prof[i + 1][:2]
        dz, dr = z1 - z0, r1 - r0
        if abs(dz) < 1e-9 and abs(dr) < 1e-9: continue
        b = bs[nm]
        for j0 in range(0, n, span):
            js = range(j0, min(j0 + span, n))
            quads = []
            for j in js:
                a0 = rot + 2 * math.pi * j / n; a1 = a0 + 2 * math.pi / n
                q = [P(r0 * k, a0, z0), P(r1 * k, a0, z1), P(r1 * k, a1, z1), P(r0 * k, a1, z0)]
                if r0 < 1e-9: q = q[1:]
                elif r1 < 1e-9: q = [q[0], q[2], q[3]]
                quads.append((q, a0 + math.pi / n))
            am = rot + 2 * math.pi * (j0 + len(js) / 2) / n
            along = (radial(am) * dr + Z * dz).normalized()
            frame = (tangent(am), along)
            allp = [p for q, _ in quads for p in q]
            for q, a in quads:
                F(b, q, nm, radial(a) * dz - Z * dr, allp, frame)


def mirror_profile(prof):
    """A closed zlathe profile (last point = first) mirrored through z = 0, still facing outward."""
    pts = [(-p[0], p[1]) for p in reversed(prof)]
    L = len(prof)
    out = []
    for j in range(L):
        seg = prof[L - 2 - j] if j < L - 1 else prof[-1]
        out.append(pts[j] + tuple(seg[2:]))
    return out


def sector(bs, r0, r1, z0, z1, a0, a1, out='hull', inn='hull', top='hull', bot='hull', side='hulldark', skip=(),
           step=D(3.75)):
    """An annular-sector block. skip: faces to leave out ('out', 'in', 'top', 'bot', 's0', 's1'). Its curved faces
    have corners on the circles r0 and r1 (chords), each face one panel."""
    m = max(1, math.ceil((a1 - a0) / step - 1e-6))
    angs = [a0 + (a1 - a0) * i / m for i in range(m + 1)]
    am = (a0 + a1) / 2
    def curved(r, nm, sgn):
        qs = [[P(r, angs[i], z0), P(r, angs[i + 1], z0), P(r, angs[i + 1], z1), P(r, angs[i], z1)] for i in range(m)]
        allp = [p for q in qs for p in q]
        for i, q in enumerate(qs):
            F(bs[nm], q, nm, radial((angs[i] + angs[i + 1]) / 2) * sgn, allp, (tangent(am), Z))
    def flat(z, nm, sgn):
        qs = [[P(r0, angs[i], z), P(r1, angs[i], z), P(r1, angs[i + 1], z), P(r0, angs[i + 1], z)] for i in range(m)]
        allp = [p for q in qs for p in q]
        for q in qs:
            F(bs[nm], q, nm, Z * sgn, allp, (tangent(am), radial(am)))
    if 'out' not in skip: curved(r1, out, 1)
    if 'in' not in skip: curved(r0, inn, -1)
    if 'top' not in skip: flat(z1, top, 1)
    if 'bot' not in skip: flat(z0, bot, -1)
    for key, a, sgn in (('s0', a0, -1), ('s1', a1, 1)):
        if key in skip: continue
        F(bs[side], [P(r0, a, z0), P(r1, a, z0), P(r1, a, z1), P(r0, a, z1)], side, tangent(a) * sgn,
          frame=(radial(a), Z))


def frame_on(w, up):
    """(right, up) seen from outside a face whose outward normal is w."""
    w = Vector(w).normalized(); up = Vector(up)
    fv = (up - w * up.dot(w)).normalized()
    return fv.cross(w), fv, w


def obox(b, c, w, up, hu, hv, hw, name, front=None, ch=0.0, back=True):
    """A box centred on c: half sizes hu across, hv along `up`, hw along its outward normal w; edges along w
    chamfered by ch. front: the region its front face maps onto (seen upright from outside, `up` up)."""
    fu, fv, w = frame_on(w, up)
    c = Vector(c)
    pol = K.cham(-hu, hu, -hv, hv, ch)
    rb = [c + fu * x + fv * y - w * hw for x, y in pol]
    rf = [c + fu * x + fv * y + w * hw for x, y in pol]
    n = len(pol)
    for i in range(n):
        q = [rb[i], rb[(i + 1) % n], rf[(i + 1) % n], rf[i]]
        F(b, q, name, sum(q, Vector()) / 4 - c)
    K.poly(b, rf, front or name, w, (fu, fv))
    if back: K.poly(b, rb, name, -w, (fu, fv))


def chevron(b, c, w, up, s, h, d, depth, name):
    """A raised chevron (an arrow head pointing along `up`), 2s wide, 2h tall, its arms d thick, standing `depth` off
    the surface (and sunk 0.4 depth into it) at c, w outward."""
    fu, fv, w = frame_on(w, up)
    c = Vector(c)
    for half in ([(-s, -h - d), (0, h - d), (0, h), (-s, -h)], [(0, h - d), (s, -h - d), (s, -h), (0, h)]):
        K.loft(b, [c + fu * x + fv * y - w * depth * 0.4 for x, y in half],
               [c + fu * x + fv * y + w * depth for x, y in half], name)


def bolt_ring(b, r, z, normal, count, rb=0.03, hb=0.022, off=0.0):
    for i in range(count):
        a = off + 2 * math.pi * i / count
        K.bolt(b, P(r, a, z), normal, rb, hb)


def ring_colliders(parent, r0, r1, z0, z1, n=8, extra=None):
    """n convex sector hulls round the bore (extra: {index: [points]} added to that sector's hull)."""
    r1 = r1 / math.cos(math.pi / 48)
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        pts = [P(r, a0 + (a1 - a0) * t / 4, z) for r in (r0, r1) for t in range(5) for z in (z0, z1)]
        pts += (extra or {}).get(i, [])
        mulib.hull_collider(parent, pts, 'collider')


def glow_preview(mat, glow_img, strength):
    """Hook the emissive map into a material's preview nodes (lit by `strength`)."""
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    te = nt.nodes.new('ShaderNodeTexImage'); te.image = glow_img
    nt.links.new(te.outputs['Color'], bsdf.inputs['Emission Color'])
    bsdf.inputs['Emission Strength'].default_value = strength
