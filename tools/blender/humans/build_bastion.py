"""The human places: bastion kit, coffins, stores and the first machines (docs/ART.md section 3). Writes assets/places/<kind>.place.

    blender -b --factory-startup --python tools/blender/humans/build_bastion.py -- [kind ...] [--pictures DIR] [--size W,H]

The kit stands on a 5 m bay: walls run along X and face +Z, their front at z 0, their back at z -3. Buttresses stand on the joint at the
left end of each bay, a corner pier or gate closes a run. Nothing here holds game numbers; the simulation says where things stand.
"""
import math, os, sys
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import kit  # noqa: E402
from kit import Kit, V, at, rot, SPIN, SWING, SLIDE, SCROLL, HEAP, STACK, RIDE, OPEN  # noqa: E402
I = Matrix.Identity(4); KINDS = {}


def kind(name, **info):
    def wrap(f): KINDS[name] = (f, info); return f
    return wrap


def extrude(k, outline, x0, x1, layer, wear=None, ends=True, uvturn=False):
    """A profile in (z, y), counter-clockwise seen from +X, pulled along X."""
    n = len(outline)
    for i in range(n):
        (z1, y1), (z2, y2) = outline[i], outline[(i + 1) % n]
        k.face([(x1, y1, z1), (x1, y2, z2), (x0, y2, z2), (x0, y1, z1)], layer if isinstance(layer, str) else layer[i], (wear or {}).get(i, 0), turn=uvturn)
    if ends:
        la = layer if isinstance(layer, str) else layer[0]; c = [(x1, y, z) for z, y in outline]; k.face(c[::-1], la); k.face([(x0, y, z) for _, y, z in c], la)


def buttress(k, x, h, w=.95, deep=(2.1, 1.45, .85), z=0.0, tops=(.36, .68), cap=True):
    """Three stages of poured concrete, each with a sloped top, iron straps with rivets, and a pointed iron finial."""
    y0 = 0.0
    for i, d in enumerate(deep):
        y1 = h * (tops[i] if i < 2 else 1.0); slope = d * .55 if i < 2 else .45; ww = w - .10 * i; k.box((x, (y0 + y1) / 2, z + d / 2 - .2), (ww, y1 - y0, d + .4), "concrete", .05, sides="xXYzZ"); nxt = deep[i + 1] if i < 2 else 0
        a, b = y1, y1 + slope; q = [(x - ww / 2 - .04, a, z + d + .05), (x + ww / 2 + .04, a, z + d + .05), (x + ww / 2 + .04, b, z + nxt), (x - ww / 2 - .04, b, z + nxt)]; k.face(q, "iron"); k.face([q[1], (q[1][0], a, z + nxt), q[2]], "concrete"); k.face([(q[0][0], a, z + nxt), q[0], q[3]], "concrete"); k.box((x, a - .05, z + d / 2), (ww + .10, .13, d + .10), "iron", .02)
        if k.d < 2:
            for f in (.30, .72) if i == 0 else (.5,):
                yb = y0 + (y1 - y0) * f; k.box((x, yb, z + d / 2 - .1), (ww + .07, .26, d + .27), "iron", .02, sides="xXyYZ"); k.rivets(k.line((x - ww / 2, yb, z + d + .035), (x + ww / 2, yb, z + d + .035), .24), (0, 0, 1), .045)
                for s in (-1, 1): k.rivets(k.line((x + s * (ww / 2 + .035), yb, z + .1), (x + s * (ww / 2 + .035), yb, z + d), .3), (s, 0, 0), .045)
        y0 = y1
    if cap: k.box((x, h + .62, z + .12), (w * .62, .9, .62), "concrete", .04); k.lathe([(.46, 0), (.46, .10), (.30, .22), (.10, 1.35), (.15, 1.42), (.10, 1.5), (0, 1.62)], (x, h + 1.05, z + .12), (0, 1, 0), "iron", 4 * (3 if k.d == 2 else 2 if k.d else 1) if False else 8)


def cornice(k, x0, x1, y, z, h=.42, out=.22):
    k.box(((x0 + x1) / 2, y, z + out / 2 - .05), (x1 - x0, h, out + .1), "iron", .03, sides="yYZxX"); k.box(((x0 + x1) / 2, y + h / 2 + .05, z + out / 2), (x1 - x0, .10, out + .16), "iron", .02, sides="yYZxX"); k.rivets(k.line((x0, y, z + out), (x1, y, z + out), .30), (0, 0, 1), .05)
    if k.d == 0:
        for p in k.line((x0, y - h / 2 - .12, z), (x1, 0, 0), .62): k.box((p.x, y - h / 2 - .14, z + .06), (.16, .28, .22), "concrete", .02, sides="xXyZ")


def merlons(k, x0, x1, y, z, t=.55, n=2, h=1.25):
    w = (x1 - x0) / n; k.box(((x0 + x1) / 2, y + .22, z - t / 2), (x1 - x0, .45, t), "concrete", .04, sides="YzZ")
    for i in range(n):
        c = x0 + w * (i + .5); k.box((c, y + h / 2 + .4, z - t / 2), (w * .62, h - .1, t), "concrete", .05, sides="xXYzZ"); k.box((c, y + h + .38, z - t / 2), (w * .62 + .12, .12, t + .14), "iron", .02)
        if k.d < 2: k.box((c, y + h * .5 + .42, z + .02), (w * .40, h * .52, .06), "plate", .012, sides="xXyYZ"); k.rivets([V((c + sx * w * .17, y + h * .5 + .42 + sy * h * .20, z + .05)) for sx in (-1, 1) for sy in (-1, 1)], (0, 0, 1), .035)


def walkway(k, x0, x1, y, z0, z1):
    k.box(((x0 + x1) / 2, y, (z0 + z1) / 2), (x1 - x0, .10, z1 - z0), "grate", 0, sides="yYzZ"); rail = z0 + .06
    for h in (.55, 1.05): k.bar((x0, y + h, rail), (x1, y + h, rail), .05, .05, "iron")
    for p in k.line((x0, y, rail), (x1, y, rail), 1.6): k.bar(p, p + V((0, 1.08, 0)), .06, .06, "iron")


def spade_sign(k, x, y, z, s, layer="bone"):
    """The colony's mark: a spade, blade down, in relief."""
    P = lambda pts, t: (k.face([(x + a * s, y + b * s, z + t) for a, b in pts], layer, .2, split=False), [k.face([(x + a[0] * s, y + a[1] * s, z), (x + b[0] * s, y + b[1] * s, z), (x + b[0] * s, y + b[1] * s, z + t), (x + a[0] * s, y + a[1] * s, z + t)], layer, .7, split=False) for a, b in zip(pts, pts[1:] + pts[:1])])
    P([(-.28, .0), (-.27, -.30), (-.12, -.50), (0, -.58), (.12, -.50), (.27, -.30), (.28, .0)], .05); P([(-.055, .0), (.055, .0), (.055, .42), (-.055, .42)], .05); P([(-.20, .42), (.20, .42), (.20, .52), (-.20, .52)], .05)


# ------------------------------------------------------------------------------------------------ bastion

@kind("bastion_wall")
def wall(k):
    x0, x1 = -2.5, 2.5; base = [(-3.0, 0), (.62, 0), (.62, .55), (.42, .75), (.36, 1.25), (.12, 1.42), (-3.0, 1.42)]; extrude(k, base, x0, x1, "concrete", {2: .6, 4: .6})
    k.arch_wall(I, x0, x1, 1.42, 8.0, [(.45, 3.0, 1.75, 4.5, 7.35)], "concrete", .62, back="plate", rim="iron", rim_w=.22, rim_out=.10); k.box((.45, 1.70, -.10), (3.5, .16, .5), "iron", .03)
    if k.d < 2:
        for s in (-1, 1): slot(k, .45 + s * .72, 3.3, -.60)
        k.bar((.45, 1.75, -.55), (.45, 7.1, -.55), .22, .16, "iron", .03); k.rivets(k.line((.45, 1.9, -.46), (.45, 6.9, -.46), .32), (0, 0, 1), .04)
        for y in (2.6, 5.0): k.box((.45, y, -.55), (3.0 - max(0, y - 4.5) * .9, .24, .12), "iron", .02); k.rivets(k.line((-.95, y, -.49), (1.85, y, -.49), .28), (0, 0, 1), .04)
        k.lamp((.45, 5.35, -.28), 1.15); k.bar((.45, 5.30, -.55), (.45, 5.30, -.15), .10, .10, "iron")
        k.pipe([(-1.62, 1.4, .16), (-1.62, 7.0, .16), (-1.62, 7.0, -.3)], .13, "rust", 10); k.pipe([(2.2, 1.4, .14), (2.2, 6.2, .14), (2.2, 6.2, -.2)], .09, "brass", 8); k.box((2.2, 2.6, .24), (.42, .7, .28), "iron", .03); k.chain((-2.5, 7.4, .85), (.45, 7.55, .16), .7, .17); k.chain((.45, 7.55, .16), (2.5, 7.4, .85), .7, .17)
        for s in (-1, 1): k.box((.45 + s * 1.95, 4.2, .05), (.34, 1.5, .10), "plate", .02, sides="xXyYZ") if s < 0 else None
    buttress(k, -2.5, 8.0); cornice(k, x0, x1, 8.05, 0); merlons(k, x0, x1, 8.3, .16)
    k.face([(x1, 1.42, -3), (x0, 1.42, -3), (x0, 8.2, -3), (x1, 8.2, -3)], "concrete"); walkway(k, x0, x1, 8.28, -3.3, -.35); k.box((0, 8.10, -1.6), (5, .25, 3.0), "concrete", 0, sides="yYzZ")
    if k.d < 2:
        for x in (-1.6, 1.6): k.bar((x, 6.9, -3.0), (x, 8.15, -3.3), .14, .10, "iron")
        k.box((-2.5, 3.8, -3.15), (.7, 7.6, .5), "concrete", .05, sides="xXYz"); door(k, at(.6, 0, -3.0) @ rot("Y", 180), 1.1, 2.2)
    for x in (x0, x1): s = 1 if x > 0 else -1; q = [(x, 1.42, 0), (x, 1.42, -3), (x, 8.2, -3), (x, 8.2, 0)]; k.face(q if s > 0 else q[::-1], "concrete")


def slot(k, x, y, z, h=1.5, w=.26):
    """A tall lit loophole in an iron frame."""
    k.box((x, y, z + .03), (w + .22, h + .22, .10), "iron", .02, sides="xXyYZ"); k.face([(x - w / 2, y - h / 2, z + .085), (x + w / 2, y - h / 2, z + .085), (x + w / 2, y + h / 2, z + .085), (x - w / 2, y + h / 2, z + .085)], "glow", split=False); k.light((x, y, z + .45), .35, 2.2)
    if k.d == 0:
        for yy in (-.25, .25): k.box((x, y + yy * h, z + .10), (w, .05, .04), "iron")


def door(k, m, w, h, layer="iron"):
    with k.under(m):
        k.box((0, h / 2, .05), (w, h, .10), layer, .02, sides="xXYZ"); k.box((0, h + .08, .10), (w + .36, .18, .22), "concrete", .02)
        for s in (-1, 1): k.box((s * (w / 2 + .10), h / 2, .10), (.18, h, .20), "concrete", .02)
        for y in (.3, .5, .82): k.box((0, h * y, .12), (w, .09, .04), "steel", .01)
        k.rivets([V((s * w * .38, h * y, .14)) for s in (-1, 0, 1) for y in (.3, .5, .82)], (0, 0, 1), .03); k.lamp((w / 2 + .42, h * .86, .22), .6, .6)


@kind("bastion_corner")
def corner(k):
    """A square pier that ends or turns a run of wall."""
    h = 10.4; r = 2.1; c = -1.5; extrude(k, [(c - 2.75, 0), (c + 2.75, 0), (c + 2.75, .6), (c + 2.45, .9), (c + 2.35, 1.35), (c + 2.15, 1.5), (c - 2.15, 1.5), (c - 2.35, 1.35), (c - 2.45, .9), (c - 2.75, .6)], -2.45, 2.45, "concrete")
    for a in range(4):
        with k.under(at(0, 0, c) @ rot("Y", 90 * a)):
            k.arch_wall(at(0, 0, r), -r, r, 1.4, h, [(0, 1.9, 2.2, 6.6, 8.7)], "concrete", .4, back="plate", rim="iron", rim_w=.16, rim_out=.07); cornice(k, -r - .22, r + .22, h + .05, r, .5, .26)
            if k.d < 2: slot(k, 0, 5.4, r - .38, 2.2, .34); k.bar((0, 2.2, r - .33), (0, 4.1, r - .33), .5, .1, "iron", .02); k.rivets([V((s * .17, 2.4 + .3 * i, r - .28)) for s in (-1, 1) for i in range(6)], (0, 0, 1), .04)
            with k.under(at(-r, 0, r) @ rot("Y", -45)): k.box((0, h * .40, .1), (.9, h * .80, 1.0), "concrete", .06, sides="xXYZ"); k.box((0, h * .80, .1), (1.0, .16, 1.15), "iron", .02); k.box((0, h * .42, .12), (.98, .3, 1.08), "iron", .02, sides="xXyYZ"); k.lathe([(.50, 0), (.28, .5), (0, 1.9)], (0, h * .81, .1), (0, 1, 0), "iron", 8)
            merlons(k, -r, r, h + .25, r + .12, .5, 3, 1.15)
    k.box((0, h + .2, c), (4.3, .2, 4.3), "concrete", 0, sides="Y"); k.lathe([(1.15, 0), (1.15, .25), (.95, .35), (.95, 1.0), (1.2, 1.15), (.9, 1.7), (.35, 2.2), (.12, 3.0), (0, 3.3)], (0, h + .3, c), (0, 1, 0), "plate", 8, wear=[0, .6, 0, .6, 0, 0, 0, 0])
    k.light((0, h + 1, c), .3, 4)


@kind("bastion_gate")
def gate(k):
    """Two bays wide: a pointed gate with a pair of iron leaves that slide apart (Busy 0 shut, 1 open)."""
    h = 11.4
    for s in (-1, 1):
        x = s * 3.9; k.box((x, h / 2, -1.5), (2.2, h, 4.6), "concrete", .07, sides="xXYzZ"); k.box((x, .5, -1.5), (2.6, 1.0, 5.1), "concrete", .07, sides="xXYzZ"); buttress(k, x, 8.6, 1.15, (1.9, 1.3, .8), .8); k.box((x, h + .12, -1.5), (2.5, .28, 4.9), "iron", .03); k.rivets(k.line((x - 1.1, h + .12, .96), (x + 1.1, h + .12, .96), .28), (0, 0, 1), .05)
        k.lathe([(1.0, 0), (1.0, .2), (.62, .9), (.2, 2.9), (.26, 3.0), (0, 3.3)], (x, h + .25, -.6), (0, 1, 0), "plate", 8, wear=[0, .7, 0, 0, 0]); k.lamp((s * 2.62, 4.2, 1.15), 1.5, 1.2); k.bar((s * 2.62, 4.15, .8), (s * 2.62, 4.15, 1.2), .14, .14, "iron")
    o = [(0, 5.6, 0.0, 4.0, 7.6)]; k.arch_wall(at(0, 0, .55), -2.8, 2.8, 0.0, 10.2, o, "concrete", .9, reveal="concrete", back=None, rim="iron", rim_w=.34, rim_out=.14); k.arch_wall(at(0, 0, -3.4) @ rot("Y", 180), -2.8, 2.8, 0, 10.2, o, "concrete", .9, back=None, rim="iron", rim_w=.3)
    k.face([(-2.8, 10.2, .55), (2.8, 10.2, .55), (2.8, 10.2, -3.4), (-2.8, 10.2, -3.4)], "concrete"); cornice(k, -2.8, 2.8, 10.25, .55, .5, .3); merlons(k, -2.8, 2.8, 10.5, .75, .6, 3, 1.2); merlons(k, -2.8, 2.8, 10.5, -3.0, .5, 3, 1.0)
    k.box((0, 8.7, .62), (1.9, 1.7, .14), "plate", .03, sides="xXyYZ"); k.rivets([V((sx * .85, 8.7 + sy * .75, .70)) for sx in (-1, 1) for sy in (-1, 0, 1)], (0, 0, 1), .05)
    if k.d < 2: spade_sign(k, 0, 8.78, .70, 1.15, "orange")
    for s in (-1, 1):
        k.moving(OPEN, axis=(s, 0, 0), amp=2.7); k.box((s * 1.45, 3.9, -.75), (2.9, 7.8, .26), "plate", .03)
        for y in (.5, 2.6, 4.7, 6.6): k.box((s * 1.45, y, -.58), (2.85, .34, .12), "iron", .02); k.rivets(k.line((s * .1, y, -.52), (s * 2.8, y, -.52), .30), (0, 0, 1), .055)
        k.box((s * .12, 3.9, -.58), (.22, 7.6, .14), "steel", .02); k.lathe([(.34, 0), (.34, .05), (.26, .05)], (s * .55, 1.4, -.55), (0, 0, 1), "brass", 12); k.still()


@kind("bastion_tower")
def tower(k):
    """Gun tower: battered octagonal shaft, iron gallery, a turning cupola with two long guns. The turret sweeps slowly; Busy makes it quicker."""
    c = -1.5; H = 11.0; a8 = lambda r, y: [V((r * math.sin(math.pi / 8 + i * math.pi / 4), y, r * math.cos(math.pi / 8 + i * math.pi / 4) + c)) for i in range(8)]
    def ring(r0, y0, r1, y1, layer, wear=0.0):
        p, q = a8(r0, y0), a8(r1, y1)
        for i in range(8): j = (i + 1) % 8; k.face([p[i], p[j], q[j], q[i]], layer, wear)
    ring(3.9, 0, 3.9, .9, "concrete"); ring(3.9, .9, 3.5, 1.3, "concrete", .4); ring(3.5, 1.3, 2.95, H - 1.4, "concrete"); ring(3.10, H - 1.45, 3.10, H - 1.1, "iron", .2); ring(3.10, H - 1.1, 3.95, H, "concrete"); ring(3.98, H, 3.98, H + .4, "iron"); ring(3.9, H + .4, 3.9, H + 1.25, "plate"); ring(3.98, H + 1.25, 3.98, H + 1.42, "iron", .6); ring(3.98, H + 1.42, 3.60, H + 1.42, "iron"); ring(3.6, H + 1.42, 3.6, H + .42, "plate"); k.face([p for p in a8(3.6, H + .42)], "grate")
    for i in range(8):
        with k.under(at(0, 0, c) @ rot("Y", 45 * i)):
            w = 1.05; tilt = math.degrees(math.atan2(.55 * .924, H - 2.7))
            with k.under(at(0, 1.3, 3.5 * .924) @ rot("X", -tilt)):
                if i % 2 == 0:
                    k.box((0, 4.05, .16), (w * 1.9, 7.1, .42), "concrete", 0, sides="xXY"); k.arch_wall(at(0, 0, .37), -w * .95, w * .95, .5, 7.6, [(0, 1.25, 1.2, 4.9, 6.6)], "concrete", .33, back="plate", rim="iron", rim_w=.14)
                    if k.d < 2: slot(k, 0, 4.0, .06, 2.1, .34)
                else: k.box((0, 3.4, .25), (1.05, 6.8, .9), "concrete", .06, sides="xXYZ"); k.face([(-.55, 6.8, .75), (.55, 6.8, .75), (.55, 7.6, -.1), (-.55, 7.6, -.1)], "iron"); k.box((0, 3.1, .28), (1.12, .3, .96), "iron", .02, sides="xXyYZ"); k.rivets(k.line((-.5, 3.1, .77), (.5, 3.1, .77), .26), (0, 0, 1), .045)
            for s in (-.33, .33): k.box((s * 3.4, H - .35, 3.35), (.22, .7, .5), "concrete", .03, sides="xXyZ")
            k.rivets(k.line((-1.5, H + .2, 3.98 * .924), (1.5, H + .2, 3.98 * .924), .3), (0, 0, 1), .05)
    k.moving(SWING, (0, H + .5, c), (0, 1, 0), .10, .9); y = H + .5
    with k.under(at(0, y, c)):
        k.lathe([(2.35, 0), (2.35, .35), (2.1, .45), (2.2, .5), (2.2, 1.5), (1.75, 2.25), (.9, 2.65), (0, 2.7)], (0, 0, 0), (0, 1, 0), "plate", 12, wear=[0, .7, 0, 0, .0, 0, 0]); k.box((0, 1.05, 1.95), (2.0, 1.25, 1.1), "iron", .08); k.box((0, 1.05, 2.52), (1.6, .85, .16), "steel", .03); k.rivets([V((sx * .85, 1.05 + sy * .5, 2.52)) for sx in (-1, 1) for sy in (-1, 1)], (0, 0, 1), .06)
        for s in (-.42, .42): k.lathe([(.22, 0), (.22, .9), (.15, 1.0), (.13, 3.6), (.21, 3.65), (.21, 4.1), (.11, 4.1), (.10, 3.8)], (s, 1.05, 2.4), (0, 0, 1), "steel", 10)
        k.box((0, .9, -2.2), (1.7, 1.1, .8), "iron", .06); k.lathe([(.42, 0), (.42, .3), (.3, .42), (0, .45)], (-.7, 2.35, -.4), (0, 1, 0), "iron", 10); k.box((.75, 2.45, .5), (.35, .35, .5), "iron", .03)
        k.rivets([V((2.21 * math.sin(a), 1.35, 2.21 * math.cos(a))) for a in [2 * math.pi * i / 24 for i in range(24)] if abs(math.sin(a / 2)) > .48], (0, 1, 0), .05)
    k.still()


@kind("bastion_bell")
def bell(k):
    """Bell tower, 29 m: the bastion's voice. Shaft with tall lit lancets, an open belfry with a swinging bell, an iron spire."""
    c = -2.5; r = 2.7; k.box((0, 1.0, c), (6.8, 2.0, 6.8), "concrete", .1, sides="xXYzZ"); k.box((0, 2.25, c), (6.2, .5, 6.2), "concrete", .1, sides="xXYzZ")
    for a in range(4):
        with k.under(at(0, 0, c) @ rot("Y", 90 * a)):
            f = at(0, 0, r); k.arch_wall(f, -r, r, 2.4, 14.6, [(-1.15, 1.25, 4.2, 10.6, 12.6), (1.15, 1.25, 4.2, 10.6, 12.6)], "concrete", .5, back="glow", rim="iron", rim_w=.16); cornice(k, -r - .2, r + .2, 14.8, r, .6, .3)
            if k.d < 2:
                for x in (-1.15, 1.15):
                    for y in (5.4, 6.7, 8.0, 9.3, 10.6): k.box((x, y, r - .44), (1.25, .12, .10), "iron")
                    k.bar((x, 4.2, r - .42), (x, 12.2, r - .42), .12, .12, "iron"); k.light((x, 7.5, r + .3), .5, 3.5); k.box((x, 4.15, r + .05), (1.6, .18, .4), "iron", .03)
                if a == 0: door(k, at(0, .0, 3.4 - 2.7 + r), 1.5, 2.5, "plate")
            # belfry: open arches
            k.arch_wall(f, -r, r, 15.0, 21.6, [(0, 2.9, 15.6, 18.4, 20.9)], "concrete", .55, back=None, rim="iron", rim_w=.26, rim_out=.12); k.face([(r, 15, r - .55), (-r, 15, r - .55), (-r, 15.6, r - .55), (r, 15.6, r - .55)], "concrete"); cornice(k, -r - .22, r + .22, 21.7, r, .5, .32)
            # inside faces beside the opening
            o = k.lancet(0, 2.9, 15.6, 18.4, 20.9, (7, 3, 1)[k.d]); z = r - .55
            for p, q in zip(o[1:-1], o[2:-1]): k.face([(p.x, 21.6, z), (q.x, 21.6, z), (q.x, q.y, z), (p.x, p.y, z)], "concrete")
            for s in (-1, 1): e = [(s * r, 15.6, z), (s * 1.45, 15.6, z), (s * 1.45, 21.6, z), (s * r, 21.6, z)]; k.face(e if s > 0 else e[::-1], "concrete")
            with k.under(at(-r, 0, r) @ rot("Y", -45)):
                for y0, y1, d in ((0, 8, 1.3), (8, 14, .9), (14, 22.2, .5)): k.box((0, (y0 + y1) / 2, d / 2 - .3), (1.15, y1 - y0, d + .5), "concrete", .06, sides="xXYZ"); k.box((0, y1 + .04, d / 2 - .25), (1.27, .16, d + .65), "iron", .02)
                k.box((0, 4.2, .42), (1.24, .34, 1.45), "iron", .02, sides="xXyYZ"); k.lathe([(.62, 0), (.5, .25), (.2, 2.6), (.26, 2.7), (0, 3.2)], (0, 22.3, .1), (0, 1, 0), "iron", 8)
            # gable and spire face
            k.face([(-r - .1, 22.0, r + .1), (r + .1, 22.0, r + .1), (0, 29.2, 0)], "plate"); k.bar((-r - .1, 22.0, r + .1), (0, 29.25, 0), .24, .24, "iron", .03); k.face([(-1.3, 22.0, r + .16), (1.3, 22.0, r + .16), (0, 24.8, r - .1)], "concrete"); k.face([(0, 24.8, r - .1), (1.3, 22, r + .16), (0, 24.4, .9)], "iron"); k.face([(-1.3, 22, r + .16), (0, 24.8, r - .1), (0, 24.4, .9)], "iron"); k.lathe([(0, 0), (.55, 0), (.62, .08), (.55, .12)], (0, 22.95, r - .02), (0, 0, 1), "brass", 12)
    k.face([(-r, 15.0, c - r), (-r, 15.0, c + r), (r, 15.0, c + r), (r, 15.0, c - r)], "concrete"); k.lathe([(.30, 0), (.30, .2), (.10, .3), (.08, 1.6), (0, 1.65)], (0, 29.1, c), (0, 1, 0), "brass", 8)
    if k.d < 2:
        with k.under(at(0, 30.6, c)): spade_sign(k, 0, .3, -.03, 1.0, "brass")
    for s in (-1, 1): k.bar((s * 2.4, 20.6, c), (s * .55, 20.6, c), .3, .35, "timber")
    k.light((0, 17.5, c), .55, 4.0); k.moving(SWING, (0, 20.5, c), (1, 0, 0), .55, .55); k.bar((-.9, 20.5, c), (.9, 20.5, c), .26, .26, "iron", .02); k.lathe([(.0, 0), (.42, .02), (.56, .25), (.62, .9), (.74, 1.5), (1.02, 2.05), (1.10, 2.15), (1.0, 2.15), (.66, 1.4), (.5, .6)], (0, 20.25, c), (0, -1, 0), "brass", 18, wear=[0, 0, 0, 0, 0, .8, 0, 0, 0]); k.lathe([(.06, 0), (.06, 1.9), (.17, 2.0), (.17, 2.25), (0, 2.35)], (0, 20.2, c), (0, -1, 0), "iron", 8); k.still()


@kind("bastion_hall")
def hall(k):
    """Furnace hall, one 5 m bay: coal goes in by the low hatches behind, iron comes out of the mouth in front. Busy drives the glow."""
    x0, x1 = -2.5, 2.5; zf, zb = 0.0, -11.0; e = 8.6; extrude(k, [(zb - .5, 0), (zf + .5, 0), (zf + .5, .9), (zf + .1, 1.2), (zb - .1, 1.2), (zb - .5, .9)], x0, x1, "concrete")
    k.arch_wall(I, x0, x1, 1.2, e, [(.4, 2.7, 3.7, 5.9, 8.1)], "plate", .55, reveal="concrete", back="glow", rim="iron", rim_w=.2, rim_out=.1); buttress(k, -2.5, 8.2, .95, (1.9, 1.3, .8)); k.box((.4, 3.62, 0), (3.2, .2, .5), "iron", .03)
    if k.d < 2:
        for x in (-.28, .4, 1.08): k.bar((x, 3.7, -.46), (x, 7.2, -.46), .12, .14, "iron")
        for y in (4.5, 5.4, 6.3): k.box((.4, y, -.46), (2.7, .12, .12), "iron")
    # furnace mouth
    k.box((.4, 2.1, .25), (2.6, 2.2, .7), "brick", .05); k.box((.4, 3.25, .30), (2.9, .22, .95), "iron", .03); k.arch_rim([p + V((0, 0, .61)) for p in k.lancet(.4, 1.5, 1.25, 1.95, 2.75, (5, 3, 1)[k.d])], .20, .08, "iron"); o = k.lancet(.4, 1.5, 1.25, 1.95, 2.75, (5, 3, 1)[k.d]); k.face([p + V((0, 0, .615)) for p in o], "fire", split=False); k.light((.4, 1.9, 1.3), 1.4, 5.0, 0.0); k.box((.4, 1.12, .95), (1.7, .18, .9), "iron", .03); k.light((.4, 6, .6), .5, 4, .2)
    k.pipe([(2.05, 1.2, .30), (2.05, 7.6, .30), (2.05, 7.6, -.2)], .17, "rust", 12); k.pipe([(-1.45, 3.0, .28), (-1.45, 6.6, .28), (-1.45, 6.6, -.2)], .12, "brass", 10); k.lathe([(0, 0), (.30, .05), (.36, .22), (.36, 1.35), (.30, 1.52), (.12, 1.58), (.12, 1.75), (0, 1.75)], (-1.45, 1.15, .42), (0, 1, 0), "rust", 14)
    for y in (1.5, 2.3): k.cyl((-1.45, y, .42), (-1.45, y + .08, .42), .385, "iron", 14)
    k.chain((-2.5, 7.9, .95), (.4, 8.3, .30), .55, .17); k.chain((.4, 8.3, .30), (2.4, 7.9, .5), .45, .17)
    cornice(k, x0, x1, e + .05, zf, .5, .26)
    with k.under(at(0, 0, zb) @ rot("Y", 180)): k.arch_wall(I, x0, x1, 1.2, e, [(0, 2.4, 2.6, 5.6, 7.6)], "concrete", .4, back="plate", rim="iron"); cornice(k, x0, x1, e + .05, 0, .5, .26); buttress(k, 2.5, 8.2, .95, (1.6, 1.1, .7)); k.box((0, 2.0, .35), (1.6, 1.4, .8), "iron", .04); k.box((0, 2.75, .55), (1.8, .12, 1.3), "plate", .02, m=rot("X", 14))
    # riveted roof, five facets, with a raised ridge vent
    pr = [(zf + .12, e + .30), (-1.2, 10.5), (-3.6, 11.5), (-7.4, 11.5), (-9.8, 10.5), (zb - .12, e + .30)]
    for (z1, y1), (z2, y2) in zip(pr, pr[1:]): k.face([(x0, y1, z1), (x1, y1, z1), (x1, y2, z2), (x0, y2, z2)], "plate")
    for x in (-2.5, 0, 2.5):
        if k.d == 2 and x: continue
        for (z1, y1), (z2, y2) in zip(pr, pr[1:]): k.bar((x, y1 + .04, z1), (x, y2 + .04, z2), .20 if x else .12, .12, "iron"); n = V((0, abs(z2 - z1), (y1 - y2) * (-1 if z2 > z1 else 1))).normalized(); k.rivets([p + n * .10 for p in k.line((x, y1 + .04, z1), (x, y2 + .04, z2), .34)] if x else [], n, .05)
    k.box((0, 11.95, -5.5), (5, .9, 2.4), "iron", .05, sides="YzZ"); k.box((0, 12.45, -5.5), (5, .14, 2.9), "plate", .03)
    if k.d < 2:
        for p in k.line((x0, 11.95, 0), (x1, 11.95, 0), .5):
            for z in (-4.28, -6.72): k.box((p.x, 11.95, z), (.34, .55, .06), "glow", sides="zZ")
        for s in (-1, 1): k.light((0, 12, -5.5 + s * 1.9), .5, 2.6, .1)
    k.lathe([(.62, 0), (.62, .3), (.45, .5), (.45, 4.4), (.56, 4.45), (.56, 4.75), (.38, 4.75), (.36, 4.0)], (1.25, 10.4, -2.0), (0, 1, 0), "rust", 12); k.smoke((1.25, 15.2, -2.0), .5, .7)
    for x, s in ((x0, -1), (x1, 1)):
        q = [(x, 1.2, zb), (x, 1.2, zf), (x, e + .3, zf + .12)] + [(x, y, z) for z, y in pr[1:-1]] + [(x, e + .3, zb - .12)]; k.face(q[::-1] if s > 0 else q, "plate")


@kind("bastion_gable")
def gable(k):
    """The end of a furnace hall: a great lit arch over a door, stepped shoulders. Stands against a hall's side: 11 m along X, 1.2 m deep."""
    k.box((0, .6, -.2), (12.4, 1.2, 2.2), "concrete", .08, sides="xXYzZ"); k.arch_wall(I, -5.8, 5.8, 1.2, 9.2, [(-3.9, 1.5, 2.0, 5.2, 6.9), (3.9, 1.5, 2.0, 5.2, 6.9)], "concrete", .5, back="plate", rim="iron")
    n = (8, 4, 2)[k.d]; prof = [(-5.8, 9.2), (-4.4, 10.9), (-2.2, 12.4), (-1.0, 13.0), (1.0, 13.0), (2.2, 12.4), (4.4, 10.9), (5.8, 9.2)]
    for z, f in ((0, 1), (-1.2, -1)): q = [(x, y, z) for x, y in prof]; k.face(q[::-1] if f > 0 else q, "concrete")
    for (xa, ya), (xb, yb) in zip(prof, prof[1:]): k.face([(xa, ya, 0), (xb, yb, 0), (xb, yb, -1.2), (xa, ya, -1.2)], "concrete"); k.bar((xa, ya + .08, -.6), (xb, yb + .08, -.6), 1.5, .18, "iron", .03, up=(0, 0, 1))
    k.face([(5.8, 1.2, -1.2), (-5.8, 1.2, -1.2), (-5.8, 9.2, -1.2), (5.8, 9.2, -1.2)], "concrete")
    with k.under(at(0, 0, .25)): k.box((0, 6.2, -.12), (4.4, 10.0, .25), "concrete", .05, sides="xXYZ"); k.arch_rim([p + V((0, 0, .02)) for p in k.lancet(0, 3.2, 3.9, 7.4, 10.4, (8, 4, 2)[k.d])], .3, .16, "iron"); o = k.lancet(0, 3.2, 3.9, 7.4, 10.4, (8, 4, 2)[k.d]); k.face([p + V((0, 0, .03)) for p in o], "glow", split=False)
    if k.d < 2:
        for x in (-.8, 0, .8): k.bar((x, 3.9, .33), (x, 9.3 - abs(x) * .7, .33), .14, .12, "iron")
        for y in (4.9, 6.0, 7.1, 8.2): k.box((0, y, .33), (3.2 - max(0, y - 7.4) * 1.2, .14, .12), "iron")
        door(k, at(0, 0, .55), 2.0, 2.9, "plate"); k.light((0, 7, 1.4), .8, 6, .1); spade_sign(k, 0, 11.6, .05, 1.1, "bone")
    for s in (-1, 1): buttress(k, s * 5.5, 8.6, 1.1, (2.0, 1.4, .8), 0); k.lamp((s * 1.75, 3.0, .75), .9); k.rivets(k.line((s * 2.15, 1.6, .25), (s * 2.15, 10.8, .25), .4), (0, 0, 1), .05)


@kind("bastion_chimney")
def chimney(k):
    k.box((0, .5, 0), (4.0, 1.0, 4.0), "concrete", .08, sides="xXYzZ")
    for a in range(4):
        with k.under(rot("Y", 90 * a)): k.arch_wall(at(0, 0, 1.75), -1.75, 1.75, 1.0, 5.2, [(0, 1.5, 1.5, 3.1, 4.3)], "brick", .35, back="iron", rim="iron"); k.box((-1.75, 2.9, 1.75), (.7, 3.9, .7), "concrete", .05); k.lathe([(.48, 0), (.3, .25), (0, 1.2)], (-1.75, 4.85, 1.75), (0, 1, 0), "iron", 8); k.face([(-1.75, 5.2, 1.75), (1.75, 5.2, 1.75), (1.2, 6.2, 1.2), (-1.2, 6.2, 1.2)], "iron", split=True)
    k.soot = .35; k.lathe([(1.35, 0), (1.22, 4.5), (1.10, 9.0)], (0, 5.6, 0), (0, 1, 0), "brick", 16); k.soot = .85; k.lathe([(1.10, 0), (1.02, 3.6), (1.28, 4.1), (1.34, 4.5), (1.34, 5.0), (.95, 5.05), (.9, 4.0)], (0, 14.6, 0), (0, 1, 0), "brick", 16, wear=[0, 0, 0, 0, .5, 0]); k.soot = .2
    for y, r in ((6.4, 1.36), (8.6, 1.30), (10.8, 1.24), (13.0, 1.18), (15.4, 1.12), (17.6, 1.06)):
        k.cyl((0, y, 0), (0, y + .22, 0), r, "iron", 16, bevel=.02); k.rivets([V(((r + .0) * math.cos(a), y + .11, r * math.sin(a))) for a in [i * math.pi / 6 for i in range(12)]], (0, .001, 1), .0001) if False else None
    if k.d == 0:
        for i in range(36): y = 1.2 + i * .5; r = 1.62 if y > 5.5 else 2.0; k.box((0, y, -r), (.44, .035, .035), "iron")
        for s in (-.22, .22): k.bar((s, 1.0, -2.0), (s, 5.5, -2.0), .05, .05, "iron"); k.bar((s, 5.5, -1.62), (s, 19.4, -1.62), .05, .05, "iron")
    k.soot = 0; k.smoke((0, 20.1, 0), 1.15, 1.0)


@kind("bastion_pipes")
def pipes(k):
    """A 5 m length of pipe bank on iron trestles, with a valve."""
    for x in (-1.7, 1.7):
        for s in (-1, 1): k.bar((x, 0, s * .75), (x, 2.5, s * .55), .16, .16, "iron", .02)
        for y in (.55, 1.45, 2.4): k.bar((x, y, -.75), (x, y, .75), .14, .16, "iron", .02)
        k.box((x, .1, 0), (.7, .2, 2.0), "concrete", .04)
    k.pipe([(-2.5, .98, .15), (2.5, .98, .15)], .30, "rust", 14); k.pipe([(-2.5, 1.86, -.28), (2.5, 1.86, -.28)], .26, "iron", 14, band="rust"); k.pipe([(-2.5, 1.80, .36), (2.5, 1.80, .36)], .17, "brass", 12); k.pipe([(-2.5, 2.72, 0), (-.5, 2.72, 0), (-.5, 3.35, 0), (.6, 3.35, 0), (.6, 2.72, 0), (2.5, 2.72, 0)], .18, "rust", 12)
    k.cyl((0, .98, .15), (0, 1.35, .62), .12, "iron", 8)
    if k.d < 2: k.lathe([(.30, 0), (.34, .03), (.34, .07), (.30, .10), (.27, .05), (.30, 0)], (0, 1.40, .68), (0, .62, .78), "orange", 14); [k.bar((0, 1.42, .71), (.30 * math.cos(a), 1.42 + .30 * math.sin(a) * .78, .71 - .30 * math.sin(a) * .62), .03, .03, "iron") for a in (0, 1.57, 3.14, 4.71)]


@kind("bastion_lamp")
def lamp(k):
    k.box((0, .18, 0), (.75, .36, .75), "concrete", .05); k.lathe([(.24, 0), (.20, .15), (.10, .35), (.085, 4.3)], (0, .36, 0), (0, 1, 0), "iron", 8); k.pipe([(0, 4.5, 0), (0, 5.0, 0), (0, 5.0, .75), (0, 4.85, .75)], .05, "iron", 8, flanges=False); k.bar((0, 4.1, 0), (0, 4.95, .55), .05, .05, "iron"); k.cyl((0, 1.4, 0), (0, 1.5, 0), .15, "brass", 8); k.lamp((0, 4.28, .75), 1.25, 1.2)


@kind("bastion_scaffold")
def scaffold(k):
    """One 2.5 m cell of scaffolding, 2 m high, 1 m deep: the picture stacks these round anything being built."""
    for x in (-1.25, 1.25):
        for z in (0, 1.0): k.bar((x, 0, z), (x, 2.05, z), .09, .09, "timber", turn=True)
        k.bar((x, 1.9, -.1), (x, 1.9, 1.1), .10, .08, "timber", turn=True)
    for z in (0, 1.0): k.bar((-1.35, 1.82, z), (1.35, 1.82, z), .08, .10, "timber")
    k.bar((-1.25, .1, 1.0), (1.25, 1.75, 1.0), .08, .06, "timber")
    for i in range(4): k.box((0.02 * (i % 2), 1.97, .14 + i * .25), (2.6, .05, .22), "timber", .01)


@kind("bastion_rubble")
def rubble(k):
    """What a wrecked wall bay leaves at its foot: 5 m across."""
    import random
    r = random.Random(5); k.lathe([(2.9, 0), (2.2, .35), (1.2, .85), (0, 1.15)], (0, -.05, 0), (0, 1, 0), "lumps", 14)
    for i in range((34, 14, 4)[k.d]):
        a = r.uniform(0, 6.28); d = r.uniform(.2, 2.9) ** 1; s = r.uniform(.35, 1.0); y = max(0, 1.0 - d * .34); m = at(d * math.cos(a), y + s * .1, d * math.sin(a) * .8) @ rot("Y", r.uniform(0, 360)) @ rot("X", r.uniform(-40, 40)) @ rot("Z", r.uniform(-30, 30)); k.box((0, 0, 0), (s * r.uniform(.8, 1.6), s * r.uniform(.35, .7), s), r.choice(["concrete", "concrete", "plate", "brick"]), .05, m)
    for i in range((9, 4, 1)[k.d]): a = r.uniform(0, 6.28); p = V((1.6 * math.cos(a), .6, 1.3 * math.sin(a))); k.bar(p, p + V((r.uniform(-1.2, 1.2), r.uniform(.4, 1.7), r.uniform(-1, 1))), .10, .12, "iron")


# ------------------------------------------------------------------------------------------------ coffins

def hexa(w, h, y0=0.0): return [V((-w * .34, y0, 0)), V((w * .34, y0, 0)), V((w * .5, y0 + h * .66, 0)), V((w * .33, y0 + h, 0)), V((-w * .33, y0 + h, 0)), V((-w * .5, y0 + h * .66, 0))]


def coffin_shell(k, w=1.36, h=2.62, d=1.15):
    """The tube: six thick sides, open front (+Z) and back (-Z). Sides never open."""
    o = hexa(w, h); t = .14; c = V((0, h * .52, 0)); inn = [c + (p - c) * (1 - t / (w * .42)) for p in o]; z1, z0 = d / 2, -d / 2; b = .05 if k.d == 0 else 0
    for i in range(6):
        a, e = o[i], o[(i + 1) % 6]; p, q = inn[i], inn[(i + 1) % 6]; Z = lambda v, z, s=1.0: (c.x + (v.x - c.x) * s, c.y + (v.y - c.y) * s, z); s = .965
        k.face([Z(a, z1 - b), Z(a, z0 + b), Z(e, z0 + b), Z(e, z1 - b)], "iron")
        if b: k.face([Z(a, z1 - b), Z(e, z1 - b), Z(e, z1, s), Z(a, z1, s)], "bone", .9, split=False); k.face([Z(a, z0, s), Z(e, z0, s), Z(e, z0 + b), Z(a, z0 + b)], "bone", .9, split=False)
        s = s if b else 1; k.face([Z(a, z1, s), Z(e, z1, s), (q.x, q.y, z1), (p.x, p.y, z1)], "bone", .3, split=False); k.face([Z(e, z0, s), Z(a, z0, s), (p.x, p.y, z0), (q.x, q.y, z0)], "bone", .3, split=False); k.face([(p.x, p.y, z1), (q.x, q.y, z1), (q.x, q.y, z0), (p.x, p.y, z0)], "iron")
        if k.d < 2 and i != 0:  # ribs round the outside
            m = (a + e) / 2; dr = (e - a); ln = dr.length; n = V((dr.y, -dr.x, 0)).normalized()
            for z in (-.28, .28): k.bar(a + n * .03 + V((0, 0, z)), e + n * .03 + V((0, 0, z)), .07, .12, "iron", .015, up=n)
            k.rivets([a.lerp(e, f) + n * .065 + V((0, 0, z)) for f in (.2, .5, .8) for z in (-.28, .28)], n, .032)
            if i in (1, 4): k.face([a.lerp(e, .28) + n * .012 + V((0, 0, .18)), a.lerp(e, .28) + n * .012 + V((0, 0, -.18)), a.lerp(e, .72) + n * .012 + V((0, 0, -.18)), a.lerp(e, .72) + n * .012 + V((0, 0, .18))], "orange", split=False)
    for z in (-.35, .35): k.box((0, -.02, z), (w * .75, .12, .16), "steel", .02)
    k.box((0, h + .06, 0), (w * .5, .12, d * .55), "iron", .03); k.lathe([(.10, 0), (.13, .03), (.13, .09), (.09, .12)], (0, h + .11, 0), (0, 1, 0), "brass", 10)
    if k.d < 2: k.light((0, h * .78, 0), .55, 1.8); k.box((0, h * .865, 0), (.34, .05, .16), "glow"); k.box((0, h * .34, -.1), (w * .62, .05, .30), "leather" if False else "timber")


def coffin_lid(k, w=1.36, h=2.62, sign=True, t=.09):
    """A lid in its own XY plane, foot at the origin, outside towards +Z."""
    o = hexa(w * .94, h * .97, .04); c = V((0, h * .52, 0)); f = [c + (p - c) * .91 for p in o]; z = V((0, 0, t)); back = [p for p in o]; k.face([p + z for p in f], "bone", split=False); k.face(back[::-1], "iron", split=False)
    for i in range(6): a, e, g, j = o[i], o[(i + 1) % 6], f[(i + 1) % 6], f[i]; k.face([a, e, e + z * .5, a + z * .5], "iron", split=False); k.face([a + z * .5, e + z * .5, g + z, j + z], "bone", .85, split=False)
    if k.d < 2:
        for y in (.22, .78): k.box((0, h * y, t + .02), (w * (.66 if y < .5 else .80), .12, .05), "iron", .015); k.rivets([V((x * w, h * y, t + .045)) for x in (-.27, -.09, .09, .27)], (0, 0, 1), .03)
        if sign: spade_sign(k, 0, h * .52, t, .62, "orange")


@kind("coffin_closed")
def coffin_closed(k):
    coffin_shell(k)
    with k.under(at(0, 0, .575)): coffin_lid(k)
    with k.under(at(0, 0, -.575) @ rot("Y", 180)): coffin_lid(k, sign=False)
    k.smoke((0, 2.9, 0), .12, .15)


@kind("coffin_open")
def coffin_open(k):
    """Landed and used: both lids down flat on the ground."""
    coffin_shell(k)
    with k.under(at(0, .10, .60) @ rot("X", 96)): coffin_lid(k)
    with k.under(at(0, .10, -.60) @ rot("Y", 180) @ rot("X", 96)): coffin_lid(k, sign=False)


@kind("coffin_wall")
def coffin_wall(k):
    """As a wall: the front lid, hinged half way, is a breast-high shield to shoot over; the back is open. Set them side by side, 1.4 m apart."""
    coffin_shell(k); w, h = 1.36, 2.62; y = .98
    with k.under(at(0, .05, .70) @ rot("X", 13)):
        k.face([(-.56, 0, .10), (.56, 0, .10), (.70, y, .10), (-.70, y, .10)], "bone"); k.face([(.56, 0, 0), (-.56, 0, 0), (-.70, y, 0), (.70, y, 0)], "iron"); k.face([(-.70, y, .10), (.70, y, .10), (.70, y, 0), (-.70, y, 0)], "steel", .9); k.face([(.56, 0, .10), (.56, 0, 0), (.70, y, 0), (.70, y, .10)], "iron", .6); k.face([(-.56, 0, 0), (-.56, 0, .10), (-.70, y, .10), (-.70, y, 0)], "iron", .6)
        for yy in (.18, .74): k.box((0, yy, .12), (1.16 + .14 * yy, .10, .05), "iron", .015); k.rivets([V((x, yy, .145)) for x in (-.45, -.15, .15, .45)], (0, 0, 1), .032)
        if k.d < 2: k.box((0, .46, .115), (.46, .22, .03), "orange", .01)
    for s in (-1, 1): k.bar((s * .52, .75, .58), (s * .56, .70, .92), .05, .05, "steel")
    with k.under(at(0, .10, -.60) @ rot("Y", 180) @ rot("X", 97)): coffin_lid(k, sign=False)


# ------------------------------------------------------------------------------------------------ stores

def stack(k, i, n): k.step = (i + .5) / n


@kind("store_crates", stack=True)
def crates(k):
    """Crates on a pallet: the pile shows Full."""
    k.box((0, .07, 0), (2.5, .14, 2.0), "timber", .02); k.moving(STACK); n = 12
    for i in range(n):
        stack(k, i, n); lay, r = i // 6, i % 6; x = (r % 3 - 1) * .80 + (.03 if lay else 0); z = (r // 3 - .5) * .92; y = .14 + lay * .62; m = at(x, y + .30, z) @ rot("Y", (i * 37 % 9 - 4)); la = "timber"; k.box((0, 0, 0), (.74, .58, .86), la, .02, m)
        if k.d < 2:
            with k.under(m):
                for s in (-1, 1): k.box((0, s * .24, 0), (.78, .08, .90), "iron", .01); k.box((s * .30, 0, 0), (.08, .60, .89), la, .01, turn=True)
                k.box((.385, 0, 0), (.02, .20, .34), "bone" if i % 3 else "orange")
    k.still()


@kind("store_shells", stack=True)
def shells(k):
    """Big shells stood in a rack of timber: each is the height of a man's chest."""
    for s in (-1, 1): k.box((0, .10, s * .75), (3.2, .2, .22), "timber", .02); k.box((0, .62, s * .98), (3.2, .12, .10), "timber", .02); [k.bar((x, 0, s * .98), (x, 1.0, s * .98), .12, .12, "timber", turn=True) for x in (-1.55, 1.55)]
    k.moving(STACK); n = 21
    for i in range(n): stack(k, i, n); x = (i % 7 - 3) * .42; z = (i // 7 - 1) * .50; k.lathe([(.145, 0), (.16, .02), (.16, .52)], (x, .20, z), (0, 1, 0), "brass", 10); k.lathe([(.16, 0), (.165, .04), (.16, .07), (.16, .28), (.13, .46), (.075, .62), (.03, .70), (0, .71)], (x, .72, z), (0, 1, 0), "iron" if i % 5 else "orange", 10, wear=[.8, .8, 0, 0, 0, 0, .9])
    k.still()


@kind("store_drums", stack=True)
def drums(k):
    """Fuel drums, on end, two high."""
    k.box((0, .06, 0), (2.7, .12, 2.0), "timber", .02); k.moving(STACK); n = 14
    for i in range(n):
        stack(k, i, n); r, lay = (i % 8, 0) if i < 8 else (i - 8, 1); x = (r % 4 - 1.5) * .64 if not lay else (r % 3 - 1) * .64; z = (r // (4 if not lay else 3) - .5) * .70; y = .12 + lay * .90; la = ("rust", "iron", "orange", "iron", "bone")[i * 3 % 5]
        k.lathe([(0, .03), (.27, .03), (.29, 0), (.30, .02), (.285, .05), (.285, .28), (.30, .30), (.285, .32), (.285, .57), (.30, .59), (.285, .61), (.285, .84), (.30, .87), (.29, .89), (.27, .86), (0, .86)], (x, y, z), (0, 1, 0), la, 14, wear=[0, 0, .6, 0, 0, .7, .7, 0, .7, .7, 0, .6, .6, 0, 0])
        if k.d == 0: k.cyl((x + .16, y + .86, z), (x + .16, y + .90, z), .035, "brass", 8)
    k.still()


@kind("store_heap", heap=True)
def heap(k):
    """Ore, coal or stone between low walls: the heap rises with Full and takes the colour of what it is."""
    for s in (-1, 1): k.box((s * 2.35, .55, 0), (.3, 1.1, 4.2), "concrete", .05); k.box((s * 2.35, 1.14, 0), (.4, .08, 4.3), "iron", .02)
    k.box((0, .55, -2.1), (5.0, 1.1, .3), "concrete", .05); k.box((0, 1.14, -2.1), (5.0, .08, .4), "iron", .02); k.moving(HEAP, (0, .02, 0), (0, 1, 0), 0, 2.1); pile(k, 2.2, 2.0, 2.1, 7); k.still()


def pile(k, rx, rz, h, seed):
    """A lumpy heap of loose stuff, foot at y 0.02."""
    import random
    r = random.Random(seed); R = (9, 5, 2)[k.d]; n = (22, 12, 7)[k.d]; jig = [[r.uniform(-1, 1) for _ in range(n)] for _ in range(R + 1)]
    def p(i, j): j %= n; t = i / R; a = 2 * math.pi * j / n; q = 1 - t; y = h * (1 - t ** 1.45) + jig[i][j] * .07 * h * (0 < i < R); e = 1 + jig[i][j] * .06; return V((rx * t * e * math.cos(a), max(.02, y) if i < R else .0, rz * t * e * math.sin(a)))
    P = [[p(i, j) for j in range(n)] for i in range(R + 1)]
    def nn(i, j):
        if i == 0: return V((0, 1, 0))
        a, b = P[max(i - 1, 0)][j % n], P[min(i + 1, R)][j % n]; c, d = P[i][(j - 1) % n], P[i][(j + 1) % n]; v = (d - c).cross(b - a); v = v if v.y > 0 else -v; return v.normalized()
    uv = lambda v: (v.x * 1.1, v.z * 1.1 + v.y * .7)
    for i in range(R):
        for j in range(n):
            q = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]; q = q[1:] if i == 0 else q
            pts = [P[a][b % n] for a, b in q]; k.face(pts, "lumps", uv=[uv(v) for v in pts], normals=[nn(a, b) for a, b in q])
    if k.d == 0:
        for _ in range(46): a = r.uniform(0, 6.28); t = r.uniform(.25, 1.12); y = h * max(0, 1 - t ** 1.45); s = r.uniform(.10, .26); k.box((0, 0, 0), (s, s * .8, s * 1.1), "lumps", .03, at(rx * t * math.cos(a), y + s * .2, rz * t * math.sin(a)) @ rot("Y", r.uniform(0, 360)) @ rot("X", r.uniform(0, 80)))


# ------------------------------------------------------------------------------------------------ the trench, from the library's timber and sandbags

LIB = {}


def library(name, tris):
    """A model of assets/models as plain triangles (positions, normals, uv), thinned to `tris`."""
    if (name, tris) not in LIB:
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(kit.ROOT, "assets", "models", name + ".glb")); new = [o for o in bpy.data.objects if o not in before]; o = next(x for x in new if x.type == "MESH" and x.name.startswith("LOD0")); bpy.context.view_layer.objects.active = o
        m = o.modifiers.new("w", "WELD"); m.merge_threshold = .0005; n = sum(len(p.vertices) - 2 for p in o.data.polygons)
        if tris < n: d = o.modifiers.new("d", "DECIMATE"); d.ratio = tris / n
        e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = e.to_mesh(); me.calc_loop_triangles(); uv = me.uv_layers.active.data; LIB[(name, tris)] = [([V((me.vertices[i].co.x, me.vertices[i].co.z, -me.vertices[i].co.y)) for i in t.vertices], [V((me.vertices[i].normal.x, me.vertices[i].normal.z, -me.vertices[i].normal.y)) for i in t.vertices], [(uv[l].uv.x, -uv[l].uv.y) for l in t.loops], me.materials[t.material_index].name) for t in me.loop_triangles]
        e.to_mesh_clear()
        for x in new: bpy.data.objects.remove(x)
    return LIB[(name, tris)]


def reuse(k, name, m, tris=100000, layers=None, smooth=True):
    with k.under(m):
        for pts, ns, uv, mat in library(name, tris): k.face(pts, (layers or {"planks": "timber", "burlap": "burlap", "metal": "rust"})[mat.split(".")[0]], uv=uv, normals=ns if smooth else None, split=False)


def bags(k, x0, x1, y, z, rows, seed=1):
    import random
    r = random.Random(seed); names = ("sandbag_a", "sandbag_b", "sandbag_c")
    for j in range(rows):
        n = round((x1 - x0) / .56)
        for i in range(n):
            x = x0 + (i + .5 + (.5 if j % 2 else 0) * .8) * (x1 - x0) / n; x = min(x, x1 - .2)
            if k.d < 2: reuse(k, names[r.randrange(3)], at(x - .03, y + j * .115, z + r.uniform(-.03, .03)) @ rot("Y", r.uniform(-9, 9) + (180 if r.random() < .5 else 0)) @ Matrix.Scale(1.04, 4), 150 if k.d == 0 else 40)
    if k.d == 2: k.box(((x0 + x1) / 2, y + rows * .058, z), (x1 - x0, rows * .115, .3), "burlap")


@kind("trench_timber")
def trench_timber(k):
    """2.5 m of breastwork: leaning planks on posts, earth heaped against the front, sandbags along the top. Men stand behind it (-Z)."""
    if k.d < 2:
        for i in range(2): reuse(k, "revet_a", at(-1.25 + i * 1.25, -.75, -.02) @ rot("X", -9) @ Matrix.Diagonal((1.24, 1, 1, 1)), 260 if k.d == 0 else 60)
    for x in (-1.05, 0, 1.05): k.bar((x, -.4, -.06), (x, 1.32, -.30), .13, .13, "timber", .02, turn=True); k.bar((x, 0, -1.0), (x, .95, -.25), .10, .10, "timber", .01, turn=True)
    import random
    r = random.Random(3); pts = [(2.15, -.22), (1.55, .12), (1.05, .42), (.62, .74), (.28, 1.0), (.0, 1.10), (-.16, 1.06)]; n = (10, 4, 1)[k.d]; rows = len(pts); wave = lambda i, j: (.13 * math.sin(i / n * 6.283 + j * 2.1) + .10 * math.sin(i / n * 12.566 + j * 4.3) + .07 * math.sin(i / n * 18.85 + j * 1.7)) * (1 if j < 5 else .2)  # the same at both ends, so pieces join
    P = [[V((-1.29 + 2.58 * i / n, pts[j][1] + wave(i, j) * (.8 if j else .3), pts[j][0] + wave(i, j + 3) * (1.5 if j < 2 else .5))) for j in range(rows)] for i in range(n + 1)]
    def nn(i, j): a, b = P[(i - 1) % n if i in (0, n) else i - 1][j], P[(i + 1) % n if i in (0, n) else i + 1][j]; dx = V((2.58 * 2 / n, b.y - a.y, b.z - a.z)); dz = P[i][min(j + 1, rows - 1)] - P[i][max(j - 1, 0)]; v = dz.cross(dx); return (v if v.y > 0 else -v).normalized()
    for i in range(n):
        for j in range(rows - 1): q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; v = [P[a][b] for a, b in q]; k.face(v, "earth", uv=[(p.x, p.z - p.y * .9) for p in v], normals=[nn(a, b) for a, b in q] if n > 2 else None, split=False)
    if k.d == 0:
        for i in range(22): z = r.uniform(.3, 2.1); y = max(0, 1.0 - (z - .28) * .62); w = r.uniform(.10, .28); k.box((0, 0, 0), (w, w * .7, w * 1.1), "earth", .03, at(r.uniform(-1.2, 1.2), y, z) @ rot("Y", r.uniform(0, 360)) @ rot("X", r.uniform(-40, 40)), wear=0)
    bags(k, -1.25, 1.25, 1.08, -.02, 2, 7)


@kind("trench_bags")
def trench_bags(k): bags(k, -1.25, 1.25, 0, 0, 8, 11); bags(k, -1.25, 1.25, 0, -.30, 4, 5)
@kind("trench_boards")
def trench_boards(k):
    if k.d < 2: [reuse(k, "duckboard", at(-1.25 + i * 1.25, 0, 0) @ Matrix.Diagonal((1.24, 1, 1.5, 1))) for i in range(2)]
    else: k.box((0, .05, 0), (2.5, .06, .9), "timber", sides="Y")
@kind("wire_coil")
def wire(k): reuse(k, "wire_coil", at(-1.5, .25, 0), (2572, 700, 160)[k.d])
@kind("tank_trap")
def trap(k): reuse(k, "tank_trap", I, (1444, 300, 80)[k.d], smooth=False)


# ------------------------------------------------------------------------------------------------ machines

@kind("machine_belt", belt=2.0)
def belt(k):
    """Two metres of belt, running towards +Z. The load rides on it and shows Full."""
    for s in (-1, 1):
        k.box((s * .52, .62, 0), (.10, .22, 2.0), "iron", .02, sides="xXyY"); k.box((s * .56, .74, 0), (.05, .05, 2.0), "steel", .01, sides="xXyY"); k.rivets(k.line((s * .572, .62, -1), (s * .572, .62, 1), .25), (s, 0, 0), .022)
        for z in (-.5, .5): k.bar((s * .50, 0, z), (s * .50, .55, z), .12, .10, "iron", .015); k.box((s * .50, .03, z), (.26, .06, .26), "iron", .01)
    k.bar((-.5, .25, -.5), (.5, .25, -.5), .06, .06, "iron"); k.box((0, .57, 0), (.90, .03, 2.0), "belt", sides="y")
    k.moving(SPIN, (0, .60, 0), (1, 0, 0), 6.0)  # all rollers turn together about their own axes: drawn as one part each would cost more
    k.cyl((-.46, .60, 0), (.46, .60, 0), .065, "steel", 8); k.moving(SCROLL, axis=(0, 0, 1), rate=1.6); k.face([(-.45, .69, 1), (.45, .69, 1), (.45, .69, -1), (-.45, .69, -1)], "belt", uv=[(0, 1), (.9, 1), (.9, -1), (0, -1)])
    k.moving(RIDE, (0, 0, -1), (0, 0, 1), 1.6, 2.0); import random; r = random.Random(4)
    for i in range(9):
        stack(k, i, 9); z = -1 + (i * 4 % 9 + .5) * 2 / 9; s = r.uniform(.20, .30); k.box((0, 0, 0), (s, s * .75, s * 1.1), "lumps", .04, at(r.uniform(-.24, .24), .69 + s * .33, z) @ rot("Y", r.uniform(0, 360)) @ rot("X", r.uniform(-15, 15)))
    k.still()


@kind("machine_drill")
def drill(k):
    """Ore drill: a derrick over a turning bit; broken ore comes out of the chute in front (+Z)."""
    k.box((0, .25, 0), (4.4, .5, 4.4), "concrete", .06, sides="xXYzZ"); k.box((0, .55, 0), (3.8, .12, 3.8), "grate", sides="Y"); top = 7.4
    for sx in (-1, 1):
        for sz in (-1, 1): k.bar((sx * 1.75, .5, sz * 1.75), (sx * .62, top, sz * .62), .22, .22, "iron", .03); k.box((sx * 1.75, .6, sz * 1.75), (.5, .25, .5), "iron", .03)
    L_ = lambda y: 1.75 + (.62 - 1.75) * (y - .5) / (top - .5)
    for y in (2.2, 4.0, 5.7):
        e = L_(y); y2 = {2.2: 4.0, 4.0: 5.7, 5.7: 7.2}[y]; f = L_(y2)
        for a in range(4):
            with k.under(rot("Y", 90 * a)): k.bar((-e, y, e), (e, y, e), .14, .12, "iron"); k.bar((-e, y, e), (f, y2, f), .08, .08, "iron") if k.d < 2 else None; k.bar((e, y, e), (-f, y2, f), .08, .08, "iron") if k.d < 1 else None
    k.box((0, top + .15, 0), (1.7, .3, 1.7), "iron", .04); k.box((0, top + .75, 0), (1.1, .9, 1.4), "orange", .05); k.cyl((-.8, top + .75, 0), (.8, top + .75, 0), .32, "steel", 12); k.lamp((.75, top + .35, .75), .7)
    k.box((-1.55, 1.35, -1.2), (1.1, 1.5, 1.5), "plate", .05); k.pipe([(-1.55, 2.1, -1.2), (-1.55, 3.0, -1.2), (-1.55, 3.0, -.4), (-.5, 3.0, -.2)], .10, "brass", 8); k.lathe([(.14, 0), (.12, 1.4), (.17, 1.45), (.17, 1.6)], (-1.75, 2.1, -1.6), (0, 1, 0), "rust", 10); k.smoke((-1.75, 3.8, -1.6), .16, .35)
    # chute
    with k.under(at(0, 1.35, 1.35) @ rot("X", 24)): k.box((0, -.06, 1.0), (1.2, .08, 2.6), "steel", .01); [k.box((s * .62, .16, 1.0), (.08, .5, 2.6), "iron", .015) for s in (-1, 1)]; k.box((0, .05, 1.0), (1.0, .16, 2.4), "lumps", 0)
    k.bar((-.5, .3, 3.0), (-.5, .75, 3.0), .12, .12, "iron"); k.bar((.5, .3, 3.0), (.5, .75, 3.0), .12, .12, "iron"); k.box((0, 1.35, .4), (1.7, 1.5, 1.9), "iron", .06); k.box((0, 1.25, 1.38), (1.3, .5, .05), "orange", .01)
    k.moving(SPIN, (0, 0, 0), (0, 1, 0), 5.0); k.lathe([(0, 0), (.30, .2), (.34, .55), (.22, .7), (.16, .8), (.16, 5.4)], (0, 1.9, 0), (0, 1, 0), "steel", 10)
    for i in range((24, 12, 5)[k.d]): a, b = i * .8, (i + 1) * .8; y = 2.1 + i * (5.0 / (24, 12, 5)[k.d]); r = .30; dy = 5.0 / (24, 12, 5)[k.d]; q = [(0.12 * math.cos(a), y, .12 * math.sin(a)), (r * math.cos(a), y, r * math.sin(a)), (r * math.cos(b), y + dy, r * math.sin(b)), (.12 * math.cos(b), y + dy, .12 * math.sin(b))]; k.face(q, "steel", .6, split=False)
    k.moving(SLIDE, (0, 0, 0), (0, 1, 0), .35, -.45); k.box((0, 5.2, 0), (1.1, .5, .9), "iron", .05); k.box((0, 5.2, 0), (.7, .56, 1.0), "orange", .02); k.still()


@kind("machine_smelter")
def smelter(k):
    """Ore and coal go in at the hopper behind (-Z), iron runs out of the mouth in front into moulds. Busy drives the fire."""
    k.box((0, .3, 0), (5.2, .6, 4.6), "concrete", .06, sides="xXYzZ"); k.soot = .25; k.lathe([(1.75, 0), (1.80, .1), (1.62, 2.4), (1.25, 4.1), (1.0, 4.9), (1.0, 5.5)], (0, .6, 0), (0, 1, 0), "brick", 20); k.soot = 0
    for y, r in ((1.0, 1.80), (2.0, 1.72), (3.0, 1.62), (4.0, 1.42), (4.9, 1.17)): k.cyl((0, y, 0), (0, y + .20, 0), r, "iron", 20, bevel=.02)
    for a in range(8):
        t = a * math.pi / 4 + .39; k.bar((1.86 * math.cos(t), .6, 1.86 * math.sin(t)), (1.28 * math.cos(t), 4.9, 1.28 * math.sin(t)), .18, .12, "iron", .02, up=(math.cos(t), 0, math.sin(t)))
    with k.under(at(0, .6, 1.5)): k.box((0, .95, .12), (1.9, 1.9, .7), "brick", .05); k.box((0, 1.98, .15), (2.1, .18, .9), "iron", .03); n = (5, 3, 1)[k.d]; o = k.lancet(0, 1.05, .12, .75, 1.45, n); k.arch_rim([p + V((0, 0, .48)) for p in o], .17, .07, "iron"); k.face([p + V((0, 0, .485)) for p in o], "fire", split=False); k.light((0, .7, 1.1), 1.5, 4.5, 0.0)
    with k.under(at(0, .62, 2.3)): k.box((0, .06, .35), (.5, .12, 1.5), "iron", .02); k.box((0, .125, .35), (.26, .01, 1.45), "fire", sides="Y")
    for i in range(4):
        x = (i - 1.5) * .95; k.box((x, .18, 3.0), (.8, .36, 1.0), "iron", .03)
        k.box((x, .365, 3.0), (.52, .02, .78), "fire", sides="Y")
    k.light((0, .6, 3.0), .5, 2.6, 0.0)
    # hopper and ramp behind
    k.lathe([(.55, 0), (.60, .5), (1.25, 1.5), (1.32, 1.5), (1.32, 1.65), (1.2, 1.65), (.5, .6)], (0, 5.0, -1.2), (0, 1, 0), "plate", 8); k.lathe([(0, .45), (1.05, 0)], (0, 6.35, -1.2), (0, 1, 0), "lumps", 10); k.bar((0, .5, -2.6), (0, 5.4, -1.5), .16, .16, "iron")
    with k.under(at(0, 3.5, -2.2) @ rot("X", -68)): k.box((0, 0, 0), (.9, .12, 0.1), "iron")
    k.bar((-.5, .5, -2.4), (-.5, 6.3, -2.4), .14, .14, "iron", .02); k.bar((.5, .5, -2.4), (.5, 6.3, -2.4), .14, .14, "iron", .02); [k.bar((-.5, y, -2.4), (.5, y, -2.4), .08, .08, "iron") for y in (1.5, 2.6, 3.7, 4.8, 5.9)]
    k.soot = .8; k.lathe([(.50, 0), (.46, 3.6), (.60, 3.8), (.60, 4.2), (.42, 4.2), (.4, 3.4)], (.75, 5.2, .5), (0, 1, 0), "rust", 12); k.soot = 0; k.smoke((.75, 9.6, .5), .5, .9); k.pipe([(-2.2, .9, .6), (-2.2, 3.0, .6), (-1.3, 3.0, .4)], .20, "rust", 12); k.lathe([(.5, 0), (.5, 1.1), (.4, 1.25), (0, 1.3)], (-2.1, .6, -.8), (0, 1, 0), "brass", 14)
    k.moving(SLIDE, (0, 0, 0), (0, 1, 0), .12, -1.9); k.box((0, 3.2, -2.4), (.8, .55, .7), "plate", .03); k.box((0, 3.5, -2.4), (.66, .18, .56), "lumps"); k.still()


@kind("machine_works")
def works(k):
    """Shell works: bar iron goes in at the left (-X), a steam hammer beats it, finished shells stand in the tray at the right (+X) and show Full."""
    k.box((0, .25, 0), (6.4, .5, 4.0), "concrete", .06, sides="xXYzZ"); k.box((0, 1.0, 0), (2.2, 1.0, 1.9), "iron", .08); k.box((0, 1.6, 0), (1.1, .3, 1.0), "steel", .03)
    for s in (-1, 1): k.lathe([(.32, 0), (.26, .3), (.24, 3.2), (.34, 3.5)], (s * 1.0, .9, 0), (0, 1, 0), "iron", 12); k.box((s * 1.0, .75, 0), (.9, .5, 1.6), "iron", .05)
    k.box((0, 4.7, 0), (3.0, .8, 1.3), "plate", .06); k.rivets([V((x * .35, 4.7 + s * .3, .66)) for x in range(-4, 5) for s in (-1, 1)], (0, 0, 1), .04); k.lathe([(.48, 0), (.48, 1.2), (.56, 1.25), (.56, 1.4), (.2, 1.55), (.2, 1.8), (0, 1.8)], (0, 5.1, 0), (0, 1, 0), "brass", 16); k.pipe([(.5, 6.0, 0), (1.5, 6.0, 0), (1.5, 6.0, -1.3), (1.5, .6, -1.3)], .14, "rust", 10); k.lathe([(.16, 0), (.14, 2.0), (.2, 2.05), (.2, 2.3)], (-1.0, 5.1, -.3), (0, 1, 0), "rust", 10); k.smoke((-1.0, 7.5, -.3), .2, .45)
    # bars in
    k.box((-2.3, .95, 0), (1.5, .12, 1.4), "iron", .02); [k.bar((-2.95, .5, z), (-2.95, .95, z), .12, .12, "iron") for z in (-.6, .6)]
    for i in range(7): k.bar((-3.1, 1.10 + .12 * (i // 4), -.45 + .28 * (i % 4) + .14 * (i // 4)), (-1.2, 1.10 + .12 * (i // 4), -.45 + .28 * (i % 4) + .14 * (i // 4)), .11, .11, "rust", .015)
    k.box((-.2, 1.80, 0), (.9, .14, .14), "fire"); k.light((0, 2.0, .7), .8, 2.6, 0.0); k.lamp((1.6, 3.9, .5), .9); k.bar((1.3, 3.85, .2), (1.65, 3.85, .55), .08, .08, "iron")
    k.box((2.35, .72, 0), (1.5, .10, 1.9), "timber", .02)
    k.moving(SLIDE, (0, 0, 0), (0, 1, 0), 1.1, .95); k.box((0, 2.95, 0), (1.0, .95, .95), "steel", .06); k.cyl((0, 3.4, 0), (0, 4.7, 0), .16, "steel", 10)
    k.moving(SPIN, (0, 1.75, -1.65), (0, 0, 1), 4.0); k.lathe([(1.05, 0), (1.18, 0), (1.18, .22), (1.05, .22), (1.05, 0)], (0, 1.75, -1.76), (0, 0, 1), "iron", 24, wear=[.4, 0, .4, 0]); [k.bar((0, 1.75, -1.65), (1.08 * math.cos(a), 1.75 + 1.08 * math.sin(a), -1.65), .12, .10, "iron", up=(0, 0, 1)) for a in [i * math.pi / 3 for i in range(6)]]; k.cyl((0, 1.75, -1.95), (0, 1.75, -1.3), .15, "steel", 10)
    k.moving(STACK); n = 15
    for i in range(n): stack(k, i, n); x = 1.85 + (i % 3) * .46; z = (i // 3 - 2) * .38; k.lathe([(.12, 0), (.13, .02), (.13, .40), (.135, .43), (.13, .46), (.13, .62), (.06, .88), (0, .93)], (x, .77, z), (0, 1, 0), "brass" if i % 4 else "steel", 10)
    k.still()


@kind("machine_mast")
def mast(k):
    """Power mast: 14 m lattice, three arms, brown insulators. Wires are hung between masts by the picture."""
    H = 14.0; k.box((0, .25, 0), (2.4, .5, 2.4), "concrete", .06, sides="xXYzZ"); e = lambda y: .95 * (1 - y / H) + .16
    for sx in (-1, 1):
        for sz in (-1, 1): k.bar((sx * e(0), .4, sz * e(0)), (sx * e(H), H, sz * e(H)), .13, .13, "iron", .015)
    ys = [.5, 2.4, 4.2, 5.9, 7.5, 9.0, 10.4, 11.7, 12.9] if k.d < 2 else [.5, 4.2, 9.0]
    for y, y2 in zip(ys, ys[1:]):
        for a in range(4):
            with k.under(rot("Y", 90 * a)): k.bar((-e(y), y, e(y)), (e(y2), y2, e(y2)), .06, .06, "iron"); k.bar((-e(y2), y2, e(y2)), (e(y2), y2, e(y2)), .06, .06, "iron") if k.d < 2 else None
    for y, w in ((10.4, 2.1), (12.2, 1.6), (13.8, 1.1)):
        k.bar((-w, y, 0), (w, y, 0), .16, .16, "iron", .02); [k.bar((s * w * .95, y, 0), (0, y + .75, 0), .06, .06, "iron") for s in (-1, 1)]
        for s in (-1, 1): k.lathe([(.04, 0), (.12, .05), (.05, .12), (.13, .18), (.05, .25), (.13, .31), (.05, .38), (.05, .46)], (s * w, y - .08, 0), (0, -1, 0), "rust", 8)
    k.box((.0, 1.9, .95), (.6, .9, .3), "orange", .03); k.lamp((0, H + .1, 0), .7)


@kind("machine_wires")
def wires(k):
    """The wires of one 25 m span, from a mast at the origin to the next along +Z."""
    n = (14, 6, 3)[k.d]
    for y, w, sag in ((9.86, 2.1, 1.5), (11.66, 1.6, 1.3), (13.26, 1.1, 1.1)):
        for s in (-1, 1):
            p = [V((s * w, y - 4 * sag * t * (1 - t), 25 * t)) for t in [i / n for i in range(n + 1)]]
            for a, b in zip(p, p[1:]): k.bar(a, b, .035, .035, "iron")


@kind("machine_tank")
def tank(k):
    """A riveted tank, 4.5 m across: a lit gauge strip on its front, pipes in at the top and out at the foot."""
    k.box((0, .2, 0), (4.4, .4, 4.4), "concrete", .05, sides="xXYzZ"); k.lathe([(1.95, 0), (1.95, 4.2), (1.80, 4.55), (.9, 5.05), (.45, 5.15)], (0, .4, 0), (0, 1, 0), "plate", 20); k.lathe([(.45, 0), (.45, .25), (.55, .28), (.55, .38), (0, .42)], (0, 5.5, 0), (0, 1, 0), "iron", 12)
    for y in (.45, 1.75, 3.05, 4.4): k.cyl((0, y, 0), (0, y + .16, 0), 2.0, "iron", 20, bevel=.02)
    k.pipe([(0, 5.7, 0), (0, 6.2, 0), (1.9, 6.2, 0), (2.25, 6.2, 0), (2.25, .9, 0)], .14, "rust", 10); k.pipe([(0, .9, 1.8), (0, .9, 2.25), (-1.4, .9, 2.25)], .16, "brass", 10); k.box((.7, 2.4, 1.86), (.22, 3.2, .16), "iron", .02, rot("Y", 0)); k.box((.7, 2.4, 1.95), (.09, 2.9, .03), "glow"); k.light((.7, 2.4, 2.2), .35, 2.2)
    if k.d == 0:
        for i in range(13): k.box((-.9, .7 + i * .36, 1.86), (.40, .035, .035), "iron", m=I)
        for s in (-.2, .2): k.bar((-.9 + s, .5, 1.88), (-.9 + s, 5.1, 1.88), .05, .05, "iron")


@kind("machine_arm")
def arm(k):
    """A loading arm, one 1.5 m tile: swings from back to front, its claw down at each end."""
    k.box((0, .10, 0), (1.1, .2, 1.1), "iron", .03); k.lathe([(.36, 0), (.36, .25), (.26, .35), (.24, .75)], (0, .2, 0), (0, 1, 0), "plate", 12); k.box((-.42, .45, -.3), (.22, .5, .4), "orange", .02)
    k.moving(SWING, (0, 0, 0), (0, 1, 0), .33, 1.57); k.lathe([(.28, 0), (.30, .05), (.30, .25), (.2, .35), (0, .36)], (0, .95, 0), (0, 1, 0), "iron", 12); k.bar((0, 1.12, 0), (.55, 1.95, 0), .20, .17, "orange", .02, up=(0, 0, 1)); k.cyl((.55, 1.95, -.16), (.55, 1.95, .16), .13, "steel", 10); k.bar((.55, 1.95, 0), (1.35, 1.35, 0), .16, .14, "iron", .02, up=(0, 0, 1)); k.bar((.12, 1.45, .12), (.62, 1.72, .12), .06, .06, "steel")
    k.cyl((1.35, 1.40, -.12), (1.35, 1.40, .12), .09, "steel", 8); k.bar((1.35, 1.35, 0), (1.35, 1.05, 0), .09, .09, "steel")
    for s in (-1, 1): k.bar((1.35, 1.08, s * .05), (1.35, .90, s * .20), .07, .05, "iron"); k.bar((1.35, .90, s * .20), (1.35, .72, s * .12), .07, .05, "iron")
    k.still()


@kind("machine_post")
def post(k):
    """A timber post for wires, 7 m, with a lamp."""
    k.lathe([(.17, 0), (.13, 7.0), (0, 7.05)], (0, 0, 0), (0, 1, 0), "timber", 8); k.bar((-.8, 6.4, 0), (.8, 6.4, 0), .12, .14, "timber", .01); k.bar((-.5, 6.35, 0), (0, 5.8, 0), .05, .05, "iron"); k.bar((.5, 6.35, 0), (0, 5.8, 0), .05, .05, "iron")
    for x in (-.7, -.3, .3, .7): k.lathe([(.03, 0), (.06, .04), (.03, .08), (.06, .12), (0, .17)], (x, 6.46, 0), (0, 1, 0), "rust", 8)
    k.bar((0, 4.2, 0), (0, 4.25, .5), .05, .05, "iron"); k.lamp((0, 3.75, .5), .8)


def gabled(k, w, d, h, ridge, wall, roof="sheet"):
    for z, f in ((d / 2, 1), (-d / 2, -1)): q = [(-w / 2, 0, z), (w / 2, 0, z), (w / 2, h, z), (0, ridge, z), (-w / 2, h, z)]; k.face((q if f > 0 else q[::-1])[:3] + (q if f > 0 else q[::-1])[3:], wall)
    for x, f in ((w / 2, 1), (-w / 2, -1)): q = [(x, 0, d / 2), (x, 0, -d / 2), (x, h, -d / 2), (x, h, d / 2)]; k.face(q if f > 0 else q[::-1], wall)
    for f in (1, -1):
        a = V((f * (w / 2 + .35), h - .28, 0)); b = V((0, ridge + .05, 0)); n = (b - a).cross(V((0, 0, f))).normalized(); t = V((0, .07, 0)); q = [a + V((0, 0, d / 2 + .3)), a - V((0, 0, d / 2 + .3)), b - V((0, 0, d / 2 + .3)), b + V((0, 0, d / 2 + .3))]; q = q if f > 0 else q[::-1]; k.face([p + t for p in q], roof); k.face([p - t for p in q[::-1]], roof)
    k.bar((0, ridge + .12, -d / 2 - .3), (0, ridge + .12, d / 2 + .3), .35, .1, "iron", .02)


@kind("house")
def house(k):
    """A house for six: brick on a concrete foot, a tin roof, a stove pipe, lamps at the windows. 7.5 by 6 m."""
    k.box((0, .25, 0), (7.4, .5, 5.8), "concrete", .05, sides="xXYzZ")
    with k.under(at(0, .5, 0)): gabled(k, 6.8, 5.2, 3.3, 5.2, "brick"); door(k, at(0, 0, 2.6), 1.05, 2.15, "timber")
    for x in (-2.2, 2.2):
        for z, yaw in ((2.6, 0), (-2.6, 180)):
            with k.under(at(x if yaw == 0 else -x, 2.2, z) @ rot("Y", yaw)): k.box((0, 0, .03), (1.25, 1.35, .12), "timber", .02); k.box((0, 0, .10), (.95, 1.05, .02), "glow", sides="Z"); k.bar((0, -.5, .12), (0, .5, .12), .06, .04, "timber"); k.box((0, -.76, .12), (1.45, .12, .3), "concrete", .02); k.light((0, 0, .6), .4, 2.4, .5)
    for x in (-3.4, 3.4):
        for z in (-2.6, 2.6): k.box((x, 2.0, z), (.45, 3.4, .45), "concrete", .03, sides="xXzZY")
    k.lathe([(.16, 0), (.14, 2.0), (.24, 2.05), (.2, 2.2), (0, 2.4)], (1.6, 4.4, -.9), (0, 1, 0), "rust", 10); k.smoke((1.6, 6.9, -.9), .16, .4); k.box((-3.75, .65, 1.2), (.5, 1.1, 1.8), "timber", .03)


@kind("store_shed", stack=True)
def shed(k):
    """An open-fronted store, 4.5 m: what is in it shows."""
    k.box((0, .08, 0), (4.5, .16, 4.5), "concrete", .03, sides="xXYzZ"); H = 3.5
    for x in (-2.1, 0, 2.1):
        for z in (-2.1, 2.1):
            if x == 0 and z > 0: continue
            k.bar((x, .1, z), (x, H + (.6 if z > 0 else 0), z), .2, .2, "timber", .02, turn=True)
    for x, f in ((-2.15, -1), (2.15, 1)): q = [(x, .3, 2.1), (x, .3, -2.1), (x, H, -2.1), (x, H + .6, 2.1)]; k.face(q if f > 0 else q[::-1], "sheet")
    q = [(2.1, .3, -2.15), (-2.1, .3, -2.15), (-2.1, H, -2.15), (2.1, H, -2.15)]; k.face(q, "sheet"); r = [(-2.5, H + .75, 2.6), (2.5, H + .75, 2.6), (2.5, H - .02, -2.5), (-2.5, H - .02, -2.5)]; k.face(r, "sheet", turn=False); k.face([V(p) - V((0, .08, 0)) for p in r[::-1]], "timber"); k.bar((-2.2, H + .55, 2.1), (2.2, H + .55, 2.1), .22, .16, "timber"); k.lamp((1.7, 2.9, 2.35), .8); k.box((-1.6, H + .58, 2.25), (.9, .5, .06), "bone", .01)
    k.moving(STACK); n = 18
    for i in range(n): stack(k, i, n); x = (i % 3 - 1) * 1.15; z = -1.35 + (i // 3 % 2) * 1.05; y = .16 + (i // 6) * .82; k.box((0, 0, 0), (1.02, .78, .94), "timber", .02, at(x, y + .39, z) @ rot("Y", i * 31 % 7 - 3)); k.box((0, .18, 0), (1.05, .09, .97), "iron", .01, at(x, y + .39, z) @ rot("Y", i * 31 % 7 - 3)) if k.d < 2 else None
    k.still()


# ------------------------------------------------------------------------------------------------ pictures (Cycles on the processor, for judging shapes)

def materials():
    import json; info = json.load(open(os.path.join(kit.ROOT, "assets", "textures", "places", "layers.json"))); out = []
    for i, l in enumerate(info["layers"]):
        m = bpy.data.materials.new(l["name"]); m.use_nodes = True; nt = m.node_tree; N, Lk = nt.nodes, nt.links; bs = N["Principled BSDF"]; uv = N.new("ShaderNodeUVMap"); mp = N.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1 / l["tile"], -1 / l["tile"], 1); Lk.new(uv.outputs[0], mp.inputs[0]); t = []
        for c, cs in (("c", "sRGB"), ("d", "Non-Color")): n = N.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(os.path.join(kit.ROOT, "assets", "textures", "places", f"{i:02d}_{l['name']}.{c}.png")); n.image.colorspace_settings.name = cs; n.image.alpha_mode = "CHANNEL_PACKED"; Lk.new(mp.outputs[0], n.inputs[0]); t.append(n)
        vc = N.new("ShaderNodeVertexColor"); vc.layer_name = "Col"; sp = N.new("ShaderNodeSeparateColor"); Lk.new(vc.outputs[0], sp.inputs[0]); mx = N.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.inputs[7].default_value = (.36, .34, .31, 1); Lk.new(sp.outputs[2], mx.inputs[0]); Lk.new(t[0].outputs[0], mx.inputs[6]); Lk.new(mx.outputs[2], bs.inputs["Base Color"]); Lk.new(t[0].outputs[1], bs.inputs["Roughness"]); Lk.new(t[1].outputs[1], bs.inputs["Metallic"])
        sd = N.new("ShaderNodeSeparateColor"); Lk.new(t[1].outputs[0], sd.inputs[0]); cc = N.new("ShaderNodeCombineColor"); cc.inputs[2].default_value = 1.0; Lk.new(sd.outputs[0], cc.inputs[0]); Lk.new(sd.outputs[1], cc.inputs[1]); nm = N.new("ShaderNodeNormalMap"); nm.inputs["Strength"].default_value = 1; Lk.new(cc.outputs[0], nm.inputs["Color"]); Lk.new(nm.outputs[0], bs.inputs["Normal"])
        if l["name"] in ("glow", "fire"): bs.inputs["Emission Strength"].default_value = 2.2; Lk.new(t[0].outputs[0], bs.inputs["Emission Color"])
        out.append(m)
    return out


# ------------------------------------------------------------------------------------------------ guns
@kind("gun_howitzer")
def howitzer(k):
    """155 mm field gun laid high: split trails dug in, slab shield, spoked iron wheels, recoil cylinders over the barrel."""
    for x in (-1.08, 1.08):
        k.lathe([(0, -.11), (.60, -.11), (.72, -.10), (.72, .10), (.60, .11), (0, .11)], (x, .72, 0), (1, 0, 0), "iron", 20, wear=[0, .4, .9, .4, 0]); k.cyl((x - .20, .72, 0), (x + .20, .72, 0), .17, "steel", 10, bevel=.02)
        if k.d == 0:
            for i in range(8): a = i * math.pi / 4; k.bar((x + .13 * (1 if x > 0 else -1), .72 + .16 * math.sin(a), .16 * math.cos(a)), (x + .13 * (1 if x > 0 else -1), .72 + .62 * math.sin(a), .62 * math.cos(a)), .09, .05, "rust")
        s = 1 if x > 0 else -1; k.bar((s * .35, .72, -.1), (s * 1.75, .16, -4.3), .24, .30, "plate", .03); k.box((s * 1.78, .02, -4.42), (.75, .62, .12), "iron", .03); k.bar((s * 1.0, .62, -2.2), (s * 1.45, .95, -2.4), .05, .05, "steel")
    k.cyl((-1.1, .72, 0), (1.1, .72, 0), .13, "steel", 10); k.box((0, .95, -.05), (.95, .55, .9), "plate", .05)
    for x in (-.34, .34): k.box((x, 1.42, -.1), (.12, .95, .8), "plate", .03)
    for x in (-.92, .92): k.box((x, 1.42, .48), (.86, 1.35, .05), "plate", .02, m=at(x, 1.42, .48) @ rot("X", -14) @ at(-x, -1.42, -.48)); k.rivets(k.line((x - .36, 2.0, .39), (x + .36, 2.0, .39), .16) + k.line((x - .36, .90, .66), (x + .36, .90, .66), .16), (0, .24, 1))
    k.box((.92, 1.98, .345), (.86, .16, .06), "orange", .01, m=at(.92, 1.98, .345) @ rot("X", -14) @ at(-.92, -1.98, -.345))
    with k.under(at(0, 1.62, -.15) @ rot("X", -38)):
        k.lathe([(0, -.95), (.25, -.95), (.27, -.90), (.27, -.25), (.21, -.12), (.20, .9), (.155, 1.0), (.125, 4.35), (.20, 4.38), (.20, 4.80), (.13, 4.84), (.085, 4.84), (.08, 4.4)], (0, 0, 0), (0, 0, 1), "steel", 14, wear=[0, .8, .3, .5, .3, .5, .3, .2, .8, .8, .6, .5])
        k.cyl((0, .30, -.35), (0, .30, 1.65), .10, "iron", 10, bevel=.02); k.cyl((0, -.28, -.2), (0, -.28, 1.45), .08, "iron", 10, bevel=.02); k.box((0, .02, .45), (.50, .34, 1.3), "plate", .04); k.box((.30, 0, -.72), (.10, .22, .30), "brass", .02)
    k.cyl((-.50, 1.25, -.35), (-.50, 1.25, -.25), .22, "brass", 12); k.box((-1.5, .13, -1.4), (.95, .26, .60), "timber", .02)
    for i in range(3): k.lathe([(0, 0), (.078, 0), (.078, .42), (.05, .60), (0, .72)], (-1.75 + i * .24, .26, -1.4), (0, 1, 0), "orange" if i == 1 else "iron", 8)


@kind("gun_mortar")
def mortar(k):
    """81 mm mortar on its plate, two-legged, with bombs in a crate."""
    k.lathe([(0, 0), (.34, 0), (.30, .07), (.10, .12), (0, .12)], (0, .0, -.35), (0, 1, 0), "iron", 14, wear=[0, .9, .4, 0]); d = V((0, math.sin(math.radians(66)), math.cos(math.radians(66)))); a = V((0, .10, -.35)); k.lathe([(0, 0), (.07, 0), (.066, .12), (.052, .16), (.052, 1.30), (.062, 1.31), (.062, 1.36), (.043, 1.36), (.043, 1.1)], a, d, "steel", 12, wear=[0, .4, .4, .2, .6, .8, .6, 0])
    c = a + d * .92
    for s in (-1, 1): k.bar(c + V((s * .05, 0, .03)), (s * .34, .02, .62), .035, .035, "iron"); k.box((s * .34, .02, .62), (.10, .04, .10), "iron", .01)
    k.cyl(c + V((-.12, 0, .03)), c + V((.12, 0, .03)), .03, "brass", 8); k.box((.75, .14, -.25), (.62, .28, .42), "timber", .02)
    for i in range(6): k.lathe([(0, 0), (.02, .02), (.04, .12), (.04, .20), (0, .30)], (.55 + (i % 3) * .19, .24, -.34 + (i // 3) * .18), (0, 1, 0), "orange" if i % 2 else "iron", 7)


def to_mesh(k, name, mats, at_=(0, 0, 0), yaw=0.0):
    vs, fs, uvs, cols, ms = [], [], [], [], []; c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    for pts, layer, wear, uv, normals, part, step, soot, turn in k.faces:
        n = V((0, 0, 0))
        for i in range(1, len(pts) - 1): n += (pts[i] - pts[0]).cross(pts[i + 1] - pts[0])
        if n.length < 1e-10: continue
        if uv is None:
            ax = max(range(3), key=lambda i: abs(n[i])); uv = [(p.x, p.z) if ax == 1 else ((-p.z if n.x > 0 else p.z), -p.y) if ax == 0 else ((p.x if n.z > 0 else -p.x), -p.y) for p in pts]
            if turn: uv = [(-v, u) for u, v in uv]
        b = len(vs); vs += [(p.x * c + p.z * s + at_[0], -(-p.x * s + p.z * c + at_[2]), p.y + at_[1]) for p in pts]; fs.append(range(b, len(vs))); uvs += uv; cols += [(0, soot, wear)] * len(pts); ms.append((layer, normals))
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); me.uv_layers.new(name="UVMap"); me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER"); ul, cl = me.uv_layers["UVMap"], me.color_attributes["Col"]
    for m in mats: me.materials.append(m)
    for p, (la, nn) in zip(me.polygons, ms): p.material_index = la
    for i, l in enumerate(me.loops): ul.data[i].uv = uvs[l.vertex_index]; cl.data[i].color = (*cols[l.vertex_index], 1)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


def stage():
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 12; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 3; sc.render.threads_mode = "FIXED"; sc.render.threads = 8; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
    w = bpy.data.worlds.new("sky"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.60, .70, .92, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .7; sc.world = w
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 4.6; sun.data.color = (1, .88, .70); sun.data.angle = .01; sun.rotation_euler = (math.radians(62), 0, math.radians(48)); sc.collection.objects.link(sun); bpy.ops.mesh.primitive_plane_add(size=400); g = bpy.context.active_object; gm = bpy.data.materials.new("g"); gm.use_nodes = True; gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.15, .12, .08, 1); g.data.materials.append(gm)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; return cam


def shoot(cam, path, target, az, el, width, res):
    """az 0 looks from the front (+Z of the game); width = metres across the picture at the target."""
    sc = bpy.context.scene; a, e = math.radians(az), math.radians(el); t = V((target[0], -target[2], target[1])); cam.data.angle = math.radians(24); cam.data.clip_end = 1000; d = width / 2 / math.tan(math.radians(12)); cam.location = t + V((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * d; cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler(); sc.render.resolution_x, sc.render.resolution_y = res; sc.render.filepath = path; bpy.ops.render.render(write_still=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; pics = argv[argv.index("--pictures") + 1] if "--pictures" in argv else None; size = tuple(int(x) for x in argv[argv.index("--size") + 1].split(",")) if "--size" in argv else (1100, 900); names = [a for a in argv if a in KINDS] or list(KINDS)
    built = {}
    for n in names: f, info = KINDS[n]; built[n] = kit.write(n, f, info)
    if pics:
        bpy.ops.wm.read_factory_settings(use_empty=True); cam = stage(); mats = materials(); os.makedirs(pics, exist_ok=True)
        for n in names:
            k = built[n][0]; P = [p for f in k.faces for p in f[0]]; lo = [min(p[i] for p in P) for i in range(3)]; hi = [max(p[i] for p in P) for i in range(3)]; o = to_mesh(k, n, mats); man = []
            bpy.ops.mesh.primitive_cylinder_add(radius=.22, depth=1.8, vertices=12, location=(hi[0] + .7, -(hi[2] - .3), .9)); man = bpy.context.active_object
            w = max(hi[0] - lo[0] + 2.5, (hi[1] - lo[1]) * 1.25 * size[0] / size[1], 3.5) * 1.1; shoot(cam, os.path.join(pics, n + ".png"), ((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2), 32, 22, w, size); bpy.data.objects.remove(o); bpy.data.objects.remove(man)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
