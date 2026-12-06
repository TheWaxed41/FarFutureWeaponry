"""B.U.T.T.O.N. (self-destruct): a big, cartoonish, glossy red dome button in a black bezel on a squat chamfered box
painted in bold yellow-and-black hazard stripes. A clear safety cover (a glass box-lid with a black rim and a red
lift tab) is flipped open behind it on a hinge at the box's back edge. A big triangular warning sign (yellow, black
border, black "!") on the front; "B.U.T.T.O.N." stencilled on black plates on both sides.

Run with tools/model.py SelfDestructButton. Writes model.mu, SelfDestructButton.png (+_NRM, _Emissive, _Glass).

Axes (Blender): it attaches by its base, at the origin (the bottom centre), and stands out of the hull along +Z.
Front (the warning sign) is +Y; the hinge is at the back (-Y).
Transforms: "button" (the red dome; origin on the axis at its base, in the bezel; it glows red where _Emissive is
painted: the glow group for the countdown pulse), "cover" (an empty on the hinge axis, along X, turned 110 deg about
X: open. Rotation 0 closes it over the button. Under it "coverGlass" (KSP/Alpha/Translucent Specular) and
"coverFrame" (its rim, hinge knuckle and lift tab)).
Texture (1024 x 1024): u 0-0.5, v 0.5-1 the hazard stripes (box faces are projected onto it at 0.6 m across, so
stripes run on at the same size on every face); u 0.5-0.75, v 0.75-1 the warning sign (the triangular plate's
front); u 0.75-1, v 0.75-1 the button dome, seen from above; u 0.5-1, v 0.5-0.625 the side label plate; v 0-0.25
swatches in eight columns (see SW).
"""
import math, os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import bmesh
import numpy as np
from mathutils import Matrix, Vector

import mulib
from mulib import revolve, cap, box, tube

W, D, H, C = 0.5, 0.42, 0.22, 0.028        # the box: width (x), depth (y), height (z), edge chamfer
STRIPE = 0.12                              # one yellow + one black stripe
BEZEL = [(H - 0.004, 0.185), (H + 0.022, 0.185), (H + 0.034, 0.172), (H + 0.034, 0.152), (H + 0.012, 0.152)]  # (z, r)
BTN_Z, BTN_R, BTN_WALL, BTN_DOME = H + 0.012, 0.142, 0.04, 0.075   # the button: base, radius, wall, dome height
HINGE = Vector((0, -0.225, H + 0.012))     # the hinge axis (along X)
OPEN = 110                                 # the cover's angle, open (deg about X)
LID_X, LID_Y0, LID_Y1, LID_Z0, LID_Z1, LID_T = 0.205, 0.02, 0.43, -0.01, 0.14, 0.008   # the lid, in the hinge's frame
RIM_O = 0.003                              # the lid's rim stands this far proud of the glass (no coplanar faces)
SIGN_H, SIGN_T, SIGN_Z = 0.16, 0.014, 0.112    # the warning triangle: height, thickness, centre height
LABEL = (0.30, 0.075, 0.01)                # the side plates: length, height, thickness
SW = {'black': 0, 'metal': 1, 'red': 2, 'white': 3, 'yellow': 4, 'dark': 5, 'tab': 6, 'bolt': 7}
YELLOW = np.array([0.95, 0.74, 0.08]); BLACK = np.array([0.05, 0.05, 0.055]); RED = np.array([0.85, 0.06, 0.04])
GLOW = np.array([255, 40, 25]) / 255


def sw(name, s=0.5, t=0.5): return ((SW[name] + 0.1 + 0.8 * min(1, max(0, s))) / 8, 0.02 + 0.21 * min(1, max(0, t)))
def sw_any(name): return lambda y, a: sw(name, a / (2 * math.pi), 0.5)
def hz(a, b): return (0.005 + 0.49 * (a + 0.3) / 0.6, 0.505 + 0.49 * (b + 0.3) / 0.6)     # hazard region, metres
def sign_uv(x, z): return (0.5 + 0.25 * (x / 0.2 + 0.5), 0.75 + 0.25 * (z / 0.2 + 0.5))   # sign region: 0.2 m square
def label_uv(a, b): return (0.5 + 0.5 * (a / LABEL[0] + 0.5), 0.5 + 0.125 * (b / LABEL[1] + 0.5))
def dome_uv(x, y): return (0.875 + 0.12 * x / 0.15, 0.875 + 0.12 * y / 0.15)


def tri_poly():
    """The warning triangle (x, z about its centre), corners cut."""
    s = SIGN_H / math.cos(math.pi / 6)
    apex, bl, br = Vector((0, SIGN_H * 2 / 3)), Vector((-s / 2, -SIGN_H / 3)), Vector((s / 2, -SIGN_H / 3))
    pts, k = [], 0.016
    for p, q, r in ((apex, bl, br), (bl, br, apex), (br, apex, bl)):   # (each corner: cut towards its neighbours)
        pts += [p + (r - p).normalized() * k, p + (q - p).normalized() * k]
    pts = [pts[1], pts[0], pts[5], pts[4], pts[3], pts[2]]
    return [(p.x, p.y) for p in pts]

# ---------------------------------------------------------------- texture

def texture(out):
    N = 1024
    alb = np.zeros((N, N, 3), np.float32); gl = np.full((N, N), 0.6, np.float32); hg = np.zeros((N, N), np.float32)
    em = np.zeros((N, N, 3), np.float32)
    yy, xx = np.mgrid[0:N, 0:N]
    u = (xx + 0.5) / N; v = (yy + 0.5) / N
    grain = mulib.value_noise(N, N, 40, 7)
    # Hazard stripes (u 0-0.5, v 0.5-1), at 45 degrees, in metres.
    reg = (u < 0.5) & (v >= 0.5)
    a = (u - 0.005) / 0.49 * 0.6 - 0.3; b = (v - 0.505) / 0.49 * 0.6 - 0.3
    st = (((a + b) / STRIPE) % 1) < 0.5
    col = np.where(st[..., None], YELLOW, BLACK) * (0.93 + 0.1 * grain[..., None])
    alb[reg] = col[reg]; gl[reg] = 0.6
    # The warning sign (u 0.5-0.75, v 0.75-1): yellow, a thick black border, a chunky "!".
    reg = (u >= 0.5) & (u < 0.75) & (v >= 0.75)
    x = ((u - 0.5) / 0.25 - 0.5) * 0.2; z = ((v - 0.75) / 0.25 - 0.5) * 0.2
    poly = tri_poly()
    # distance inside the triangle (min over its three long edges: the plain triangle's edges)
    s = SIGN_H / math.cos(math.pi / 6)
    tri = [Vector((0, SIGN_H * 2 / 3)), Vector((-s / 2, -SIGN_H / 3)), Vector((s / 2, -SIGN_H / 3))]
    dist = np.full(x.shape, 1.0)
    for i in range(3):
        p, q = tri[i], tri[(i + 1) % 3]
        e = (q - p).normalized(); n = Vector((e.y, -e.x))       # (outward for this winding? fixed below by the centre)
        if n.dot(-p) < 0: n = -n                                  # (n points inwards)
        dist = np.minimum(dist, (x - p.x) * n.x + (z - p.y) * n.y)
    col = np.where((dist > 0.014)[..., None], YELLOW, BLACK)
    bar = (np.abs(x) < 0.0085 + 0.004 * (z + 0.03) / 0.06) & (z > -0.028) & (z < 0.032)
    dot = (np.abs(x) < 0.011) & (z > -0.057) & (z < -0.037)
    col = np.where((bar | dot)[..., None], BLACK, col) * (0.95 + 0.06 * grain[..., None])
    alb[reg] = col[reg]; gl[reg] = 0.55
    # The button dome (u 0.75-1, v 0.75-1): glossy red, lighter to the top, a soft highlight; its glow brighter in the
    # middle.
    reg = (u >= 0.75) & (v >= 0.75)
    dx = (u - 0.875) / 0.12; dy = (v - 0.875) / 0.12; rr = np.hypot(dx, dy)
    hl = np.exp(-(((dx + 0.3) ** 2 + (dy - 0.35) ** 2) / 0.04))
    col = RED * (0.75 + 0.35 * np.clip(1 - rr, 0, 1))[..., None] + np.array([1, 0.75, 0.7]) * (0.35 * hl)[..., None]
    col = np.where((rr > 0.93)[..., None], RED * 0.45, col)
    alb[reg] = col[reg]; gl[reg] = 0.95
    e = np.array([1, 0.3, 0.22]) * np.clip(0.55 + 0.45 * (1 - rr), 0.4, 1)[..., None]
    em[reg] = e[reg]
    # The side label (u 0.5-1, v 0.5-0.625): black plate, yellow stencil "B.U.T.T.O.N.".
    reg = (u >= 0.5) & (v >= 0.5) & (v < 0.625)
    lab = np.zeros((N, N, 3), np.float32); lab[:] = BLACK
    mulib.FONT.setdefault('.', ["00000"] * 5 + ["01100", "01100"])
    text = 'B.U.T.T.O.N.'
    cx = 6.3; w_px = (len(text) * 6 - 1) * cx
    mulib.stencil(lab, text, int(0.5 * N + (0.5 * N - w_px) / 2), int(0.5625 * N), cx, 12, YELLOW)
    alb[reg] = (lab * (0.95 + 0.06 * grain[..., None]))[reg]; gl[reg] = 0.5
    # Swatches.
    w = N // 8
    for nm, c, g in (('black', (0.04, 0.04, 0.045), 0.85), ('metal', (0.5, 0.52, 0.55), 0.7), ('red', RED * 0.5, 0.8),
                     ('white', (0.9, 0.92, 0.95), 0.9), ('yellow', YELLOW, 0.6), ('dark', (0.15, 0.15, 0.16), 0.5),
                     ('tab', RED, 0.8), ('bolt', (0.32, 0.33, 0.35), 0.7)):
        k = SW[nm]
        alb[:N // 4, k * w:(k + 1) * w] = np.array(c) * (0.92 + 0.12 * grain[:N // 4, k * w:(k + 1) * w, None])
        gl[:N // 4, k * w:(k + 1) * w] = g
    hg += grain * 0.4
    main = mulib.save_png('SelfDestructButton', np.clip(alb, 0, 1), out, alpha=gl)
    nrm = mulib.save_png('SelfDestructButton_NRM', mulib.normal_map(hg, 0.3), out, data=True, shrink_by=2)
    glow = mulib.save_png('SelfDestructButton_Emissive', np.clip(em, 0, 1), out, shrink_by=2)
    glass = mulib.save_png('SelfDestructButton_Glass', np.ones((32, 32, 3), np.float32), out)
    return main, nrm, glow, glass

# ---------------------------------------------------------------- geometry

def upright(bm, verts=None):
    bmesh.ops.rotate(bm, verts=verts or list(bm.verts), cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))


def slab(b, poly, origin, eu, ev, thick, uvf, uv_side):
    """A flat plate: poly [(a, b)] (convex) at origin + eu*a + ev*b, thick along eu x ev (its front face that way,
    UVs uvf(a, b)); back and edges uv_side."""
    origin = Vector(origin); eu = Vector(eu); ev = Vector(ev); en = eu.cross(ev)
    def Q(a, b_, t): return origin + eu * a + ev * b_ + en * t
    f = b.face([b.v(Q(a, b_, thick)) for a, b_ in poly], [uvf(a, b_) for a, b_ in poly], False, en)
    g = b.face([b.v(Q(a, b_, 0)) for a, b_ in poly], [uv_side] * len(poly), False, -en)
    for t in bmesh.ops.triangulate(b.bm, faces=[x for x in (f, g) if len(x.verts) > 4])['faces']: t.normal_update()
    n = len(poly)
    mid = sum((Q(a, b_, thick / 2) for a, b_ in poly), Vector()) / n
    for i in range(n):
        (a0, b0), (a1, b1) = poly[i], poly[(i + 1) % n]
        q = [b.v(Q(a0, b0, 0)), b.v(Q(a1, b1, 0)), b.v(Q(a1, b1, thick)), b.v(Q(a0, b0, thick))]
        b.face(q, [uv_side] * 4, False, (Q(a0, b0, thick / 2) + Q(a1, b1, thick / 2)) / 2 - mid)


def hazard_box(b):
    """The chamfered box: the hull of its corners cut back by C, flat faces merged; each face projected onto the
    stripes along its main axis."""
    bm = bmesh.new()
    # (three points per corner: the box's edges cut back by C give 45-degree flats, the corners small triangles)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (0, 1):
                x, y, z = sx * W / 2, sy * D / 2, sz * H
                dz = -C if sz else C
                bm.verts.new((x, y - sy * C, z + dz)); bm.verts.new((x - sx * C, y, z + dz)); bm.verts.new((x - sx * C, y - sy * C, z))
    bmesh.ops.convex_hull(bm, input=list(bm.verts))
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(1), verts=list(bm.verts), edges=list(bm.edges))
    for v in [v for v in bm.verts if not v.link_faces]: bm.verts.remove(v)
    me = __import__('bpy').data.meshes.new('tmp'); bm.to_mesh(me); bm.free()
    b.bm.from_mesh(me); __import__('bpy').data.meshes.remove(me)
    centre = Vector((0, 0, H / 2))
    for f in b.bm.faces:
        f.normal_update()
        if f.normal.dot(f.calc_center_median() - centre) < 0: f.normal_flip()
        n = f.normal; k = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            co = l.vert.co
            l[b.uv].uv = hz(co.x, co.y) if k == 2 else hz(co.x, co.z) if k == 1 else hz(co.y, co.z)
        f.smooth = False
    tri = [f for f in b.bm.faces if len(f.verts) > 4]
    for t in bmesh.ops.triangulate(b.bm, faces=tri)['faces']: t.normal_update()


def body():
    b = mulib.Builder()
    hazard_box(b)
    # The bezel (revolved along Y, turned upright) and its floor under the button.
    c = mulib.Builder()
    for i in range(len(BEZEL) - 1):
        rings = revolve(c, [BEZEL[i], BEZEL[i + 1]], sw_any('black'), BEZEL[i][0] != BEZEL[i + 1][0], 0, 0, 48)
    cap(c, rings[-1], (0, BEZEL[-1][0], 0), sw('dark'), Vector((0, 1, 0)))
    upright(c.bm)
    merge(b, c)
    # Four big bolt heads on the top's corners (hexagonal).
    for sx in (-1, 1):
        for sy in (-1, 1):
            c = mulib.Builder()
            rr = revolve(c, [(H - 0.003, 0.02), (H + 0.012, 0.02)], sw_any('bolt'), False, 0, 0, 6)
            cap(c, rr[-1], (0, H + 0.012, 0), sw('bolt'), Vector((0, 1, 0)))
            upright(c.bm)
            bmesh.ops.translate(c.bm, verts=list(c.bm.verts), vec=(sx * 0.205, sy * 0.165, 0))
            merge(b, c)
    # The warning triangle on the front (+Y), the label plates on the sides.
    slab(b, tri_poly(), (0, D / 2 - 0.002, SIGN_Z), (-1, 0, 0), (0, 0, 1), SIGN_T, lambda a, b_: sign_uv(-a, b_), sw('black'))
    L, Hh = LABEL[0] / 2, LABEL[1] / 2
    rect = [(-L, -Hh), (L, -Hh), (L, Hh), (-L, Hh)]
    slab(b, rect, (W / 2 - 0.002, 0, H / 2), (0, 1, 0), (0, 0, 1), LABEL[2], label_uv, sw('black'))
    slab(b, rect, (-W / 2 + 0.002, 0, H / 2), (0, -1, 0), (0, 0, 1), LABEL[2], label_uv, sw('black'))
    # The hinge: two mounting blocks on the back's top edge, a knuckle on each (the cover's knuckle between them).
    for sx in (-1, 1):
        box(b, (sx * 0.15, -D / 2 - 0.01, H - 0.012), (0.07, 0.03, 0.05), sw('metal', 0.3))
        # (the knuckle 3 mm longer than its block each way: its end caps clear of the block's sides)
        tube(b, [HINGE + Vector((sx * 0.112, 0, 0)), HINGE + Vector((sx * 0.188, 0, 0))], 0.017, sw('metal', 0.7), sides=12)
    return b


def merge(b, other):
    import bpy
    me = bpy.data.meshes.new('tmp'); other.bm.to_mesh(me); other.bm.free()
    b.bm.from_mesh(me); bpy.data.meshes.remove(me)


def button():
    """The dome (frame: origin on the axis at its base): a short wall, then a squat half-ellipse; UVs from above."""
    b = mulib.Builder()
    prof = [(0.0, BTN_R), (BTN_WALL, BTN_R)]
    for k in range(1, 10):
        t = math.pi / 2 * k / 10
        prof.append((BTN_WALL + BTN_DOME * math.sin(t), BTN_R * math.cos(t)))
    rings = revolve(b, prof, lambda y, a: (0, 0), True, 0, 0, 48)
    cap(b, rings[-1], (0, BTN_WALL + BTN_DOME, 0), (0, 0), Vector((0, 1, 0)))
    upright(b.bm)
    for f in b.bm.faces:
        for l in f.loops:
            co = l.vert.co
            r = math.hypot(co.x, co.y)
            k = 1.0 if co.z <= BTN_WALL + 1e-6 else r / BTN_R
            l[b.uv].uv = dome_uv(co.x / max(r, 1e-6) * 0.15 * k * (0.97 if co.z <= BTN_WALL + 1e-6 else 0.92), co.y / max(r, 1e-6) * 0.15 * k * (0.97 if co.z <= BTN_WALL + 1e-6 else 0.92))
    return b


def cover():
    """The lid in the hinge's frame (closed: it runs along +Y from the hinge, over the button): one glass shell (outer
    and inner walls, open at the bottom, no panes overlapping); and its frame: rim bars round the open edge, standing
    RIM_O proud of the glass outside and below it (so no frame face lies in a glass face's plane), the hinge knuckle
    with its leaf, a red lift tab at the front."""
    g = mulib.Builder()
    xm, ym, zm = 0, (LID_Y0 + LID_Y1) / 2, (LID_Z0 + LID_Z1) / 2
    lx, ly, lz = 2 * LID_X, LID_Y1 - LID_Y0, LID_Z1 - LID_Z0
    uv = (0.5, 0.5)
    T = LID_T
    def shell(x, y0, y1, z1):
        """(the corners of a box x +-x, y y0-y1, z LID_Z0-z1: bottom ring then top ring)"""
        return [g.v(Vector(c)) for c in ((-x, y0, LID_Z0), (x, y0, LID_Z0), (x, y1, LID_Z0), (-x, y1, LID_Z0),
                                          (-x, y0, z1), (x, y0, z1), (x, y1, z1), (-x, y1, z1))]
    o_, i_ = shell(LID_X, LID_Y0, LID_Y1, LID_Z1), shell(LID_X - T, LID_Y0 + T, LID_Y1 - T, LID_Z1 - T)
    centre = Vector((xm, ym, zm))
    for c, sgn in ((o_, 1), (i_, -1)):     # (outer walls face out, inner ones in)
        q = [c[4], c[5], c[6], c[7]]
        g.face(q, [uv] * 4, False, Vector((0, 0, sgn)))
        for j in range(4):
            j2 = (j + 1) % 4
            q = [c[j], c[j2], c[j2 + 4], c[j + 4]]
            g.face(q, [uv] * 4, False, (sum((v.co for v in q), Vector()) / 4 - centre) * sgn)
    for j in range(4):                      # (the bottom edge, hidden in the rim)
        j2 = (j + 1) % 4
        g.face([o_[j], o_[j2], i_[j2], i_[j]], [uv] * 4, False, Vector((0, 0, -1)))
    f = mulib.Builder()
    rim, o = 0.016, RIM_O
    zr, hr = LID_Z0 - o + (rim + o) / 2, rim + o           # (the rim: from LID_Z0 - o up to LID_Z0 + rim)
    wb = rim + o                                            # (its bars' width, from o outside the glass)
    for y in (LID_Y0 - o + wb / 2, LID_Y1 + o - wb / 2):    # (back and front bars, 2 mm longer than the side bars' reach)
        box(f, (0, y, zr), (lx + 2 * o + 0.004, wb, hr), sw('black'))
    for x in (-LID_X - o + wb / 2, LID_X + o - wb / 2):
        box(f, (x, ym, zr), (wb, ly + 2 * o - 2 * wb, hr), sw('black'))
    box(f, (0, LID_Y1 + o + 0.008 - 0.005, LID_Z0 + 0.03), (0.09, 0.016, 0.05), sw('tab'))   # the lift tab (into the rim)
    tube(f, [Vector((-0.11, 0, 0)), Vector((0.11, 0, 0))], 0.017, sw('metal', 0.7), sides=12)
    box(f, (0, LID_Y0 / 2 + 0.004, 0.006), (0.2, LID_Y0 + 0.012, 0.03), sw('metal', 0.4))    # the leaf to the back pane
    return g, f


def main():
    o = mulib.args(); out = os.path.abspath(o['out']); os.makedirs(out, exist_ok=True)
    mulib.reset()
    tex, nrm, glow, glass_tex = texture(out)
    mat = mulib.ksp_material('SelfDestructButton', tex, nrm, glow, spec=0.6, shininess=0.7)
    for it in mat.mumatprop.color.properties:
        if it.name == '_EmissiveColor': it.value = (*(GLOW * 0.4), 1)     # (reads in the editor; FFW drives it)
    m_glass = mulib.glass_material('SelfDestructButtonGlass', glass_tex, (0.75, 0.88, 0.95), 0.3)
    model = mulib.root('model')
    b = body(); tris = b.tris()
    mulib.mesh_object('box', b.bm, mat, model)
    bt = button(); tris += bt.tris()
    bob = mulib.mesh_object('button', bt.bm, mat, model); bob.location = (0, 0, BTN_Z)
    hinge = mulib.empty('cover', model, tuple(HINGE), (math.radians(OPEN), 0, 0))
    g, f = cover(); tris += g.tris() + f.tris()
    mulib.mesh_object('coverGlass', g.bm, m_glass, hinge)
    mulib.mesh_object('coverFrame', f.bm, mat, hinge)
    top = BTN_Z + BTN_WALL + BTN_DOME
    # (the open lid's highest point)
    rot = Matrix.Rotation(math.radians(OPEN), 3, 'X')
    lid = [HINGE + rot @ Vector((x, y, z)) for x in (-LID_X, LID_X) for y in (LID_Y0, LID_Y1 + 0.016) for z in (LID_Z0, LID_Z1)]
    print(f'B.U.T.T.O.N.: {tris} triangles; box {W} x {D} x {H} m, button top {top:.3f} m; open cover to '
          f'z {max(p.z for p in lid):.3f}, y {min(p.y for p in lid):.3f}, lowest z {min(p.z for p in lid):.3f}.')
    pts = [Vector((sx * W / 2, sy * D / 2, z)) for sx in (-1, 1) for sy in (-1, 1) for z in (0, H)]
    pts += [Vector((BTN_R * math.cos(a), BTN_R * math.sin(a), BTN_Z + BTN_WALL)) for a in [2 * math.pi * k / 12 for k in range(12)]]
    pts.append(Vector((0, 0, top)))
    mulib.hull_collider(model, pts)
    mulib.export(model, os.path.join(out, 'model.mu'))
    if o['preview']:
        bsdf = mat.node_tree.nodes['Principled BSDF']
        te = mat.node_tree.nodes.new('ShaderNodeTexImage'); te.image = glow
        mix = mat.node_tree.nodes.new('ShaderNodeMixRGB'); mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
        mix.inputs[2].default_value = (*GLOW, 1)
        mat.node_tree.links.new(te.outputs['Color'], mix.inputs[1])
        mat.node_tree.links.new(mix.outputs[0], bsdf.inputs['Emission Color'])
        def glow(sv):
            def f(): bsdf.inputs['Emission Strength'].default_value = sv
            return f
        aim = (0, -0.02, 0.2)
        mulib.render_previews(o['preview'], [
            ('button-three-quarter.png', (1.5, 2.0, 1.25), glow(0.6), aim),
            ('button-front.png', (0.0, 2.6, 0.45), glow(0.6), aim),
            ('button-side.png', (2.6, 0.0, 0.45), glow(0.6), aim),
            ('button-rear.png', (-1.6, -1.9, 1.1), glow(0.6), aim),
            ('button-countdown.png', (1.5, 2.0, 1.25), glow(2.5), aim),
        ])


main()
