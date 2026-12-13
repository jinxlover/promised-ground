"""v0.3.10 (art-field; plan E:/Dirtside-data/v0310-prep/20-aircraft-plan.md 4.5, GAME_BIBLE 8.57): the hangar, true size, and what moves in it.

    blender -b --factory-startup --python tools/blender/war/build_hangar.py -- build [name ...] [--out DIR]
    blender -b --factory-startup --python tools/blender/war/build_hangar.py -- fit [--craft ROOT]          each aircraft's box in its bay (its own models with --craft): the room left all round
    blender -b --factory-startup --python tools/blender/war/build_hangar.py -- card [--pics DIR]           building.hangar.png

Space as every place: metres, X right, Y up, Z out of the front. 30 m wide (one piece of the strip), 22 m deep, 9 m high; the front (+Z) faces the strip, its floor is level with
the planks (build_strip.DECK). Bay 0 is at -X (one bar on the roof), bay 1 at +X (two bars). A craft stands nose out with its nose at NOSE.

build writes into DIR (default assets/places):
  hangar                    whole. Full fills its store (coal heaps, shells, rockets, bombs)
  hangar_stage_1, _stage_2  being built: footings and first cribs; walls, bank, ribs and beam up, a third of the roof on
  hangar_hurt               half its health gone: plates off, one rib broken, the middle wall split
  hangar_burnt              burnt out but standing
  hangar_ruin               fallen
  hangar_winch              one for each bay (the head's winchAt): the drum and its cranks turn (a SPIN part, rate 1 / its radius, so the phase is metres of cable)
  hangar_lamp               one over each bay (lampAt): its glass burns with the instance's lamp light
  hangar_trolley_bombs, _bigbomb, _coal, _belts, _rockets   hand trolleys, +Z the way they are pulled; wheels turn (the phase is metres rolled), their load comes and goes with Full
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(os.path.dirname(HERE), "humans")); sys.path.insert(0, os.path.dirname(HERE))
import build_war as bw  # noqa: E402
import build_strip as bs  # noqa: E402
import check_assets as ca  # noqa: E402
import kit  # noqa: E402
from kit import V, at, rot, STACK, HEAP, SPIN  # noqa: E402
from mathutils import Matrix  # noqa: E402
from build_strip import up, sheet, stones, DECK, BED  # noqa: E402

near = bw.near
HW, HD, H = 15.0, 11.0, 9.0
BAYS = bs.BAYS                                     # the bays' middles (-7.3, 7.3)
MID, SIDE, BACK = .8, 13.8, -8.6                   # half the middle wall, the side walls' inner face, the back wall's inner face
WALL1 = 9.0                                        # the walls' front ends (their butts stand .9 m further)
NOSE = 8.5                                         # where every craft's nose stands
RIBS = (-14.4, -9.6, -4.8, 0.0, 4.8, 9.6, 14.4); BEAM = .5; DEEP = .85
CRAFT_ROOT = None                                  # another copy of the project to take the aircraft's models from (--craft)
PARK = {"sparrow": 2.5, "billygoat": 3.35, "lifter": .88}   # where each one's origin stands, along z (fit --craft)
CRAFT = {"Sparrow": (12.0, 10.5, 3.8), "Billygoat": (11.0, 9.5, 3.4), "Lifter Mach 1": (15.0, 11.0, 4.2)}   # long, across, tall: the plan's 2.1 to 2.3


def line(z): return 4.95 + (z + 9.6) * .2206       # the ribs' middle line: low at the back bank, 7.95 at the front edge
def low(z): return line(z) - DEEP / 2              # the lower roof hangs under the ribs
def high(z): return line(z) + DEEP / 2             # the upper roof lies on them; smoke goes out between the two
def wall_top(z): return 4.3 if z < -2.6 else 4.3 - (z + 2.6) / (WALL1 + 2.6) * 1.3


# ------------------------------------------------------------------------------------------------ parts

class whole:
    """Inside it, long faces stay in one piece (irons whose light does not change along them)."""
    def __init__(self, k): self.k = k
    def __enter__(self): self.was = self.k.cell; self.k.cell = 99.0
    def __exit__(self, *a): self.k.cell = self.was


def web(k, x, pts, t=.06, layer="iron", wear=.0):
    """A flat iron plate standing across x: its outline [(z, y)] seen from +X, both faces."""
    for s in (-1, 1): q = [V((x + s * t / 2, y, z)) for z, y in pts]; n = sum(((q[i] - q[0]).cross(q[i + 1] - q[0]) for i in range(1, len(q) - 1)), V((0, 0, 0))); k.face(q if n.x * s > 0 else q[::-1], layer, wear)


def rib(k, x, z0=-9.9, z1=4.3, drop=None):
    """One riveted plate rib, deepest over the beam: web, two flanges, stiffeners, rivets. drop (z, degrees): broken there, its front part hanging."""
    def piece(a, b):
        ya, yb = line(a), line(b); dz = .05; t = lambda z: DEEP / 2
        if k.d == 2: k.bar((x, ya, a), (x, yb, b), .3, DEEP, "iron"); return
        was, k.cell = k.cell, (4.0 if k.d == 0 else 99.0); web(k, x, [(a, ya - t(a)), (b, yb - t(b)), (b, yb + t(b)), (a, ya + t(a))])
        for s in (-1, 1): k.box((0, 0, 0), (.34, .06, math.hypot(b - a, yb - ya)), "iron", 0, at(x, (ya + yb) / 2 + s * (t(a) - .03), (a + b) / 2) @ rot("X", -math.degrees(math.atan2(yb - ya, b - a))))
        n = max(1, round((b - a) / near(k, 1.7, 3.4)))
        for i in range(n + 1): z = a + (b - a) * i / n; k.box((x, line(z), z), (.24, 2 * t(z) - .08, .05), "iron", 0, sides="xXzZ")
        if k.d == 0:
            for s in (-1, 1): k.rivets([V((x + s * .03, line(z) + e * (t(z) - .14), z)) for z in [a + (b - a) * (i + .5) / max(1, round((b - a) / 2.4)) for i in range(max(1, round((b - a) / 2.4)))] for e in (-1, 1)], (s, 0, 0), .035)
        k.cell = was
    if not drop: piece(z0, z1); return
    z, deg = drop; piece(z0, z)
    with k.under(at(0, line(z), z) @ rot("X", deg) @ at(0, -line(z), -z)): piece(z, z1)


def roof_plate(k, x0, x1, z0, z1, y, top="plate", soot=0.0, strap=2.2923, under=True):
    """One slope of roof plates, y(z) its upper face: straps over the laps, its underside, its edges."""
    k.soot = soot; q = [(x0, y(z0), z0), (x0, y(z1), z1), (x1, y(z1), z1), (x1, y(z0), z0)]; k.face(q, top, split=k.d < 2)
    if under and k.d < 2: k.face([(a, b - .07, c) for a, b, c in q[::-1]], "sheet" if k.d == 0 else "iron", split=k.d == 0)
    if k.d < 2:
        for a, b in ((0, 1), (1, 2), (2, 3), (3, 0)): p, r = V(q[a]), V(q[b]); e = V((0, -.07, 0)); k.face([r, p, p + e, r + e][::-1], "iron", .6, split=False)
    n = max(1, round((x1 - x0) / strap)) if k.d == 0 else 0; an = -math.degrees(math.atan2(y(z1) - y(z0), z1 - z0)); L = math.hypot(z1 - z0, y(z1) - y(z0))
    for i in range(1, n): k.box((0, .02, 0), (.12, .05, L), "iron", 0, at(x0 + (x1 - x0) * i / n, (y(z0) + y(z1)) / 2, (z0 + z1) / 2) @ rot("X", an), sides="xXYzZ", wear=.5)
    k.soot = 0


def mark(k, x0, x1, z0, z1, y, layer, soot=.08):
    e = (.012, .04, .08)[k.d]; k.soot = soot; k.face([(x0, y(z0) + e, z0), (x0, y(z1) + e, z1), (x1, y(z1) + e, z1), (x1, y(z0) + e, z0)], layer, split=k.d == 0); k.soot = 0


def upper_roof(k, x0=-14.9, x1=14.9, z0=-3.6, z1=4.5, soot=0.0):
    roof_plate(k, x0, x1, z0, z1, high, soot=soot)


def roof_marks(k):
    for x in (-6.876, 6.876, 9.168): mark(k, x - .75, x + .75, -2.8, 3.6, high, "bone")                   # bay 0: one bar; bay 1: two (each on one run of plates, between its straps)
    mark(k, -1.02, 1.02, -1.4, 2.2, high, "orange", .04)
    if k.d == 0: k.rivets([V((x, high(z) + .012, z)) for x in (-.9, .9) for z in (-1.25, .4, 2.05)], (0, 1, -.2), .035)


def front_edge(k, x0=-14.9, x1=14.9):
    """The front edge: a channel along the plates' ends, riveted."""
    z = 4.5; k.box(((x0 + x1) / 2, high(z) - .2, z + .04), (x1 - x0, .42, .10), "iron", .015, sides="xXyYzZ", wear=.5)
    if k.d == 0: k.rivets(k.line((x0, high(z) - .06, z + .09), (x1, high(z) - .06, z + .09), 1.2), (0, 0, 1), .035)


def beam(k, x0=-14.7, x1=14.7):
    """The one great beam under the ribs, from wall to wall."""
    y = line(BEAM) - DEEP / 2 - .4; bw.girder(k, (x0, y, BEAM), (x1, y, BEAM), .8, .42)
    if k.d == 0:
        for x in RIBS: k.box((x, y, BEAM), (.06, .66, .38), "iron", 0, sides="xXzZ")


def prop(k, x):
    """Two slanted iron legs on a wall, meeting under the beam; a gusset plate on each face."""
    y = line(BEAM) - DEEP / 2 - .78
    for z in (-2.9, 3.7): k.bar((x, wall_top(z) - .25, z), (x, y, BEAM + (z - BEAM) * .08), .34, .30, "iron", .02)
    if k.d == 2: return
    k.box((x, y + .02, BEAM), (.5, .10, 1.3), "iron", .01); web(k, x, [(BEAM - 1.1, y - .75), (BEAM + 1.1, y - .75), (BEAM + .6, y), (BEAM - .6, y)], .40)
    for z in (-2.9, 3.7): k.box((x, wall_top(z) - .12, z), (.8, .16, .9), "steel", .02)
    ya = wall_top(0) + 1.0; k.bar((x, ya + .1, -1.72), (x, ya - .1, 2.6), .12, .12, "iron")


def whole_bar(k, c, size, sides):
    with whole(k): k.box(c, size, "steel", 0, sides=sides)


def crib(k, x, face, z0, z1, top, gone=(), dents=0.0, y0=0.0):
    """One plated face of an earth wall (its outside toward face: -1 or 1 along x): riveted plates between iron channels, two flat bars, the ends of the ties that hold the two
    faces together. gone: spans (z0, z1) torn out."""
    n = max(1, round((z1 - z0) / near(k, 1.55, 4.65, 18.6))); L = (z1 - z0) / n
    for i in range(n):
        a, b = z0 + L * i, z0 + L * (i + 1)
        if any(g0 < (a + b) / 2 < g1 for g0, g1 in gone): continue
        o = dents * math.sin(i * 2.7) * .12; q = [V((x + face * o, y0, a)), V((x + face * o, y0, b)), V((x, top(b), b)), V((x, top(a), a))]; nrm = (q[1] - q[0]).cross(q[3] - q[0]); k.face(q if nrm.x * face > 0 else q[::-1], "plate")
        if k.d < 2:
            with whole(k): k.box((x + face * .05, (top(a) + y0) / 2, a), (.12, top(a) - y0, .16), "iron", 0, sides="XYzZ" if face > 0 else "xYzZ")
            if k.d == 0:
                for y in (1.1, 2.5):
                    if y < top(b) - .2: whole_bar(k, (x + face * .03, y, (a + b) / 2), (.05, .10, L - .16), ("X" if face > 0 else "x") + "yY"); k.box((x + face * .08, y, (a + b) / 2), (.05, .18, .18), "iron", 0, sides=("X" if face > 0 else "x") + "YzZ")


def earth_top(k, x0, x1, z0, z1, top, r, bags=True):
    """Earth heaped between the two faces, and sacking bags along it."""
    n = max(1, round((z1 - z0) / near(k, 1.55, 4.65, 9.3))); xm = (x0 + x1) / 2; P = lambda i: (z0 + (z1 - z0) * i / n, .16 + .07 * math.sin(i * 1.9 + x0))
    for i in range(n):
        (a, ha), (b, hb) = P(i), P(i + 1); k.face(up([(x0, top(a) - .06, a), (x0, top(b) - .06, b), (xm, top(b) + hb, b), (xm, top(a) + ha, a)]), "earth", split=False); k.face(up([(xm, top(a) + ha, a), (xm, top(b) + hb, b), (x1, top(b) - .06, b), (x1, top(a) - .06, a)]), "earth", split=False)
    if bags and k.d == 0:
        old, k.soot = k.soot, max(k.soot, .45)
        m = round((z1 - z0) / 1.05)
        for i in range(m):
            z = z0 + (z1 - z0) * (i + .5) / m
            if math.sin(i * 1.3 + x0) > -.35: k.box((0, 0, 0), (.36, .19, .62), "burlap", .05, at(x0 + .24 if x0 + x1 > -1 else x1 - .24, top(z) + .10, z) @ rot("Y", r.uniform(-9, 9)) @ rot("X", math.degrees(math.atan2(top(z - .3) - top(z + .3), .6))), wear=.1)
        k.soot = old


def butt(k, x, w, h=3.35):
    """The poured end of a wall, where wings and trolleys pass: rounded off, a white band, an orange panel at a man's shoulder on the middle one."""
    z0, z1, c = WALL1 - .05, WALL1 + .9, .3; a, b = x - w / 2, x + w / 2; k.box((x, .3, (z0 + z1) / 2 + .05), (w + .16, .64, z1 - z0 + .14), "concrete", .05, sides="xXYzZ")
    poly = [(a, z0), (a, z1 - c), (a + c, z1), (b - c, z1), (b, z1 - c), (b, z0)]
    for (xa, za), (xb, zb) in zip(poly, poly[1:] + poly[:1]): k.face([(xb, .5, zb), (xa, .5, za), (xa, h, za), (xb, h, zb)][::-1], "concrete")
    k.face(up([(p[0], h, p[1]) for p in poly]), "concrete", split=False); k.box((x, h + .05, (z0 + z1) / 2), (w - .3, .12, z1 - z0 - .25), "iron", .02, sides="xXYzZ"); k.box((x, 2.55, z1 + .02), (w - 2 * c, .36, .05), "bone", .01, sides="xXyYZ")


def walls(k, r, hurt=False):
    top = wall_top
    was = k.cell; k.cell = 2.2 if k.d == 0 else was
    for x, f, gone in ((-MID, -1, ()), (MID, 1, ((.0, 4.4),) if hurt else ()), (-SIDE, 1, ()), (SIDE, -1, ()), (-HW + .02, -1, ()), (HW - .02, 1, ())): crib(k, x, f, BACK - .3, WALL1, top, gone, 1.0 if hurt else 0.0)
    k.cell = was
    for x0, x1 in ((-MID, MID), (-HW, -SIDE), (SIDE, HW)): earth_top(k, x0, x1, BACK - .3, WALL1, (lambda z: top(z) - (1.5 * math.exp(-((z - 2.2) / 1.6) ** 2) if hurt and x0 == -MID else 0)), r)
    butt(k, 0, 1.9); butt(k, -14.4, 1.2); butt(k, 14.4, 1.2); bw.valve(k, at(0, 0, WALL1 + .9), 0, 1.45)
    if hurt and k.d < 2:
        k.soot = .4; k.lathe([(1.9, 0), (1.35, .5), (.6, 1.2), (0, 1.5)], (MID + .2, DECK - .05, 2.2), (0, 1, 0), "earth", near(k, 12, 10, 15)); k.box((0, 0, 0), (.06, 3.0, 2.0), "plate", .01, at(MID + 1.6, DECK + .35, 3.0) @ rot("Z", 72) @ rot("Y", 12)); k.soot = 0


def bank(k, r, share=1.0):
    """The rear bank: an iron revetment, raw earth over it, the poured back wall it leans on; bags along its crest."""
    ht = 4.35 * share; xs = [-HW + 30.0 * i / near(k, 14, 7, 1) for i in range(near(k, 14, 7, 1) + 1)]; wob = lambda x, a: (.10 * math.sin(x * 1.3 + a) + .07 * math.sin(x * 2.9 + a * 2)) * (k.d < 2) * (abs(x) < HW)
    prof = lambda x: [(-10.95, min(1.5, ht)), (-10.35 + wob(x, 0) * .6, min(ht, 2.55) + wob(x, 1)), (-9.75, min(ht, 3.75) + wob(x, 2)), (-9.0, ht)]
    for a, b in zip(xs, xs[1:]):
        P, Q = prof(a), prof(b)
        for (z0, y0), (z1, y1), (z2, y2), (z3, y3) in zip(P, P[1:], Q[1:], Q): k.face(up([(a, y0, z0), (a, y1, z1), (b, y2, z2), (b, y3, z3)]), "earth", split=False)
    for s in (-1, 1):
        p = prof(s * HW); q = [V((s * HW, 0, -9.0)), V((s * HW, 0, -10.95))] + [V((s * HW, y, z)) for z, y in p]; n = (q[1] - q[0]).cross(q[3] - q[0]); k.face(q if n.x * s > 0 else q[::-1], "earth", split=False)
    k.face([(HW, 0, -10.97), (-HW, 0, -10.97), (-HW, 1.55, -10.97), (HW, 1.55, -10.97)], "plate"); k.box((0, 1.55, -10.97), (30, .12, .16), "iron", .01, sides="yYzZ")
    if k.d < 2:
        for i in range(near(k, 16, 6)): x = -14.9 + 29.8 * i / (near(k, 16, 6) - 1); k.box((x, .78, -11.03), (.16, 1.6, .14), "iron", 0, sides="xXYz")
    if share < 1: return
    k.box((0, 2.3, (BACK - 9.0) / 2), (2 * SIDE + .4, 4.6, .4), "concrete", .02, sides="YZz")
    if k.d == 0:
        old, k.soot = k.soot, max(k.soot, .45)
        for i in range(26):
            x = -14.6 + i * 1.16
            if min(abs(x - q) for q in RIBS) > .5: k.box((0, 0, 0), (.64, .2, .38), "burlap", .05, at(x, 4.43, -9.28) @ rot("Y", r.uniform(-8, 8)), wear=.1)
        stones(k, r, 18, -14.6, 14.6, -10.7, -9.6, 2.6, .12, .3, "earth")
        for b, s in zip(BAYS, (-1, 1)):   # timber steps up the bank to the coal hopper
            for i in range(8): t = (i + .5) / 8; k.box((b + s * 4.3 - s * 1.45, .35 + t * 4.0, -11.15 + t * 1.9), (.9, .12, .32), "timber", 0, sides="xXYz")
        k.soot = old


def shoes(k):
    """Where each rib goes into the bank: a poured block."""
    if k.d == 2: return
    for x in RIBS: k.box((x, 4.75, -9.35), (.72, 1.0, .9), "concrete", .04, sides="xXYzZ")


def floor(k, soot=0.0):
    """The bays' planks, dark under engines; a drain across the front; the white line each craft is backed along."""
    for b in BAYS:
        a0, a1 = (-SIDE, -MID) if b < 0 else (MID, SIDE); o = lambda x, z: soot + .10 + .45 * math.exp(-(((x - b) / 2.0) ** 2 + ((z - 1.0) / 4.5) ** 2)) + .12 * math.exp(-((x - b) / 1.0) ** 2); sheet(k, a0, a1, BACK, HD, DECK, "plank", 0, 0, near(k, 8, 4, 1), near(k, 12, 5, 1), soot=o, turn=True)
        sheet(k, b - .12, b + .12, -6.6, 11.0, bs.lift_of(k), "plankwhite", 0, 0, 1, near(k, 3, 1, 1), soot=lambda x, z: soot + .2, turn=True); sheet(k, b - 1.5, b + 1.5, NOSE - .15, NOSE + .15, bs.lift_of(k) + .002, "plankwhite", 0, 0, 1, 1, soot=lambda x, z: soot + .1, turn=True)
        if k.d == 0: sheet(k, a0, a1, 9.9, 10.3, DECK + .006, "grate", 0, 0, 6, 1); k.box(((a0 + a1) / 2, DECK + .01, 9.87), (a1 - a0, .05, .07), "iron", 0, sides="YzZ"); k.box(((a0 + a1) / 2, DECK + .01, 10.33), (a1 - a0, .05, .07), "iron", 0, sides="YzZ")
    for x in (-14.4, 0, 14.4): sheet(k, x - (.8 if x == 0 else .6), x + (.8 if x == 0 else .6), WALL1 + .8, HD, BED, "ballast")


# ---- what a craft eats

def shell(k, x, y, z, s=1.0, n=8):
    """A 30 mm belt shell is too small to see: these are the racks' tins of them, and the rounds that stand in the open ones."""
    k.lathe([(.055 * s, 0), (.055 * s, .26 * s), (.035 * s, .34 * s), (0, .44 * s)], (x, y, z), (0, 1, 0), "brass", n)


def bomb(k, c, axis, L=.9, r=.095, step=None, big=False):
    """A bomb lying along axis, its middle at c: a black body, a blunt nose, one white band, four fins in a ring."""
    c, a = V(c), V(axis).normalized(); t = c - a * L / 2
    if k.d == 2: k.bar(t, t + a * L, 1.7 * r, 1.7 * r, "iron"); return
    n = 14 if big else near(k, 7, 10); k.lathe([(r * .5, 0), (r, L * .32), (r, L * .80), (r * .72, L * .93), (0, L)], t, a, "iron", n, wear=[.3, .1, .3, .4])
    k.cyl(t + a * L * .60, t + a * L * .66, r * 1.02, "bone", n, caps=False); k.cyl(t - a * L * .04, t + a * L * .10, r * .95, "plate", n, caps=False) if k.d == 0 else None
    if k.d == 0:
        u = V((0, 1, 0)).cross(a).normalized()
        for s in (u, V((0, 1, 0))): k.box((0, 0, 0), (2 * r * .95, .012, L * .14), "plate", 0, frame(t + a * L * .03, s, a), sides="yYzZ")


def frame(o, x, z):
    """A frame at o with its x and z along the given ways."""
    x, z = V(x).normalized(), V(z).normalized(); y = z.cross(x); m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = o; return m


def coal_bin(k, x, z, w=2.5, d=1.15):
    """Three plated sides and a heap that sinks as it is used, fed down a chute from a hopper on the bank's top."""
    y = DECK
    for s in (-1, 1): k.box((x + s * w / 2, y + .62, z), (.08, 1.24, d), "plate", 0, sides="xXYzZ")
    k.box((x, y + .28, z + d / 2), (w, .56, .08), "plate", 0, sides="xXYzZ"); k.box((x, y + .58, z + d / 2), (w + .1, .07, .14), "iron", .01)
    with k.under(at(x, 3.0, -8.62) @ rot("X", 66)):
        k.box((0, 0, 0), (.95, .05, 3.0), "rust", 0, sides="xXyYzZ" if k.d < 2 else "Y")
        if k.d < 2:
            for s in (-1, 1): k.box((s * .475, .16, 0), (.05, .36, 3.0), "rust", 0)
    for s in (-1, 1) if k.d < 2 else (): k.box((x + s * .7, 4.75, -9.55), (.07, .62, 1.3), "plate", 0, at(x + s * .7, 4.75, -9.55) @ rot("Z", -s * 18) @ at(-x - s * .7, -4.75, 9.55))
    k.box((x, 4.75, -10.2), (1.5, .62, .07), "plate", 0); k.box((x, 4.56, -9.6), (1.2, .04, 1.2), "rust", 0, sides="Y")
    k.moving(HEAP, (x, y, z)); k.soot = .75
    with k.under(at(x, y, z - .02) @ Matrix.Diagonal((1.14, 1.0, .5, 1.0))): k.lathe([(1.0, 0), (.96, .42), (.66, .80), (.25, 1.05), (0, 1.1)], (0, 0, 0), (0, 1, 0), "lumps", near(k, 14, 9, 6))   # as long as the bin, inside its front
    k.soot = 0; k.still()


def shell_rack(k, x, z, w=2.1):
    """Two iron shelves of open tins of belt shells, stood up."""
    for s in (-1, 1): k.box((x + s * w / 2, DECK + .85, z), (.07, 1.7, .62), "iron", .01, sides="xXYzZ")
    for y in (.16, .86): k.box((x, DECK + y, z), (w, .06, .62), "steel", 0)
    k.box((x, DECK + 1.68, z), (w + .1, .06, .66), "iron", 0); n = 6; k.moving(STACK)
    for j, y in enumerate((.19, .89)):
        if k.d == 2: k.step = (j + .5) / 2; k.box((x, DECK + y + .15, z), (w - .1, .3, .5), "plate", 0, sides="YZ"); continue
        for i in range(n):
            k.step = ((j * n + i) + .5) / (2 * n); cx = x + (i - (n - 1) / 2) * (w - .12) / n; k.box((cx, DECK + y + .15, z), (.29, .30, .52), "plate", 0, sides="xXYzZ")
            if k.d == 0:
                k.box((cx, DECK + y + .22, z + .262), (.2, .07, .01), "orange", 0, sides="Z")
                for q in range(2 if j else 0): shell(k, cx + (q - .5) * .12, DECK + y + .12, z + .13, .62, 5)
    k.still()


def rocket_rack(k, x, z):
    """Twelve rockets lying along the back wall."""
    for s in (-1, 1):
        for e in (-.28, .28): k.box((x + s * .8, DECK + .72, z + e), (.08, 1.44, .08), "iron", 0, sides="xXYzZ")
        for y in (.18, .58, .98): k.box((x + s * .8, DECK + y, z), (.09, .06, .62), "iron", 0)
    k.moving(STACK); t = 0
    for j in range(3):
        for i in range(4):
            k.step = (t + .5) / 12; t += 1; c = V((x, DECK + .30 + j * .40, z + (i - 1.5) * .15)); n = near(k, 7, 10, 10)
            if k.d == 2:
                if i == 0: k.box((x, DECK + .30 + j * .40, z), (2.1, .14, .58), "steel", 0, sides="YZ")
                continue
            k.cyl(c - V((1.05, 0, 0)), c + V((.72, 0, 0)), .062, "steel", n); k.lathe([(.07, 0), (.07, .16), (0, .36)], c + V((.72, 0, 0)), (1, 0, 0), "orange", n)
            if k.d == 0: k.box(tuple(c - V((.98, 0, 0))), (.16, .20, .012), "iron", 0, sides="zZ"); k.box(tuple(c - V((.98, 0, 0))), (.16, .012, .20), "iron", 0, sides="yY")
    k.still()


def bomb_rack(k, x, s, z0=-7.4):
    """Against the middle wall: a stepped iron cradle, two dozen bombs in three rows, and the one big bomb on its own timbers in front of it."""
    with k.under(at(x, 0, 0)):
        for z in (z0 + .1, z0 + 1.45, z0 + 2.8):
            k.box((s * .12, DECK + .78, z), (.08, 1.56, .10), "iron", 0, sides="xXYzZ"); k.box((s * .49, DECK + .72, z), (.06, 1.44, .08), "iron", 0, sides="xXYzZ")
            for y in (.22, .68, 1.14): k.box((s * .30, DECK + y, z), (.42, .05, .08), "iron", 0)
        k.moving(STACK); t = 0; rows = ((.22, 2), (.68, 2), (1.14, 1)); total = 3 * sum(n for _, n in rows)
        for y, n in rows:
            for j in range(3):
                for i in range(n):
                    k.step = (t + .5) / total; t += 1
                    if k.d < 2: bomb(k, (s * (.21 + i * .20), DECK + y + .12, z0 + .48 + j * .97), (0, 0, 1), .88, .092)
                    elif i == 0: k.box((s * .31, DECK + y + .12, z0 + .48 + j * .97), (.38, .18, .86), "iron", 0, sides="xXY")
        k.step = .9
        bomb(k, (s * .28, DECK + .42, z0 + 4.4), (0, 0, 1), 1.95, .23, big=True); k.still()
        for z in (z0 + 3.85, z0 + 4.95): k.box((s * .28, DECK + .10, z), (.52, .2, .16), "timber", .01, sides="xXYzZ")


def bench(k, x, s):
    """Along a side wall: a fitter's bench with a vice, sand buckets on hooks, a ladder, a hose reel."""
    if k.d == 2: return
    with k.under(at(x, 0, 0)):
        k.box((-s * .28, DECK + .86, -4.4), (.50, .08, 2.6), "timber", .015);
        for z in (-5.5, -3.3): k.box((-s * .28, DECK + .42, z), (.44, .84, .08), "iron", 0, sides="xXzZ")
        k.box((-s * .28, DECK + .25, -4.4), (.44, .05, 2.2), "timber", 0)
        if k.d: return
        k.box((-s * .34, DECK + 1.0, -3.6), (.16, .22, .18), "iron", .01); k.box((-s * .44, DECK + 1.05, -3.6), (.05, .12, .2), "steel", .005)
        for i, z in enumerate((-5.3, -4.9, -4.5)): k.box((-s * (.22 + .06 * (i % 2)), DECK + .97, z), (.28, .13 + .05 * i, .26), ("plate", "steel", "orange")[i], .01)
        for i in range(4): z = -1.6 + i * .42; k.lathe([(.10, 0), (.14, .28)], (-s * .2, DECK + 1.15, z), (0, 1, 0), "orange", 9, wear=[.4]); k.lathe([(.0, 0), (.13, 0)], (-s * .2, DECK + 1.36, z), (0, 1, 0), "earth", 9); k.bar((-s * .02, DECK + 1.56, z), (-s * .22, DECK + 1.56, z), .02, .02, "iron")
        for z in (1.3, 1.75): k.bar((-s * .50, DECK, z), (-s * .10, DECK + 3.7, z), .05, .06, "timber")
        for i in range(9): t = (i + .7) / 9.6; k.bar((-s * (.50 - .40 * t), DECK + 3.7 * t, 1.3), (-s * (.50 - .40 * t), DECK + 3.7 * t, 1.75), .035, .035, "timber")
        k.lathe([(.30, -.12), (.30, -.10), (.2, -.09), (.2, .09), (.30, .10), (.30, .12), (0, .12)], (-s * .28, DECK + 1.2, 3.2), (-s, 0, 0), "iron", 14); k.lathe([(.27, -.085), (.29, 0), (.27, .085)], (-s * .28, DECK + 1.2, 3.2), (-s, 0, 0), "belt", 14)


def stores(k):
    for b, s in zip(BAYS, (-1, 1)):
        coal_bin(k, b + s * 4.3, BACK + .62); shell_rack(k, b - s * 2.55, BACK + .40); rocket_rack(k, b - s * 4.95, BACK + .42); bomb_rack(k, s * MID, s); bench(k, s * SIDE, s)


def vents(k):
    """Smoke goes out between the two roofs, and a little over the coal."""
    for b in BAYS: k.smoke((b, high(-3.6) + .3, -3.4), .9, .35)


def lamps_in(k):
    """Working lamps under the beam, two to a bay."""
    for b in BAYS:
        for d in (-3.4, 3.4): y = line(BEAM) - DEEP / 2 - .8; k.bar((b + d, y, BEAM), (b + d, y - .35, BEAM), .03, .03, "iron") if k.d < 2 else None; k.lathe([(.28, 0), (.10, .16), (0, .2)], (b + d, y - .62, BEAM), (0, 1, 0), "iron", near(k, 12, 9, 0), wear=[.6, .3]) if k.d < 2 else None; k.lathe([(0, -.04), (.14, -.02), (.17, .04)], (b + d, y - .62, BEAM), (0, 1, 0), "glow", near(k, 12, 9, 0)) if k.d < 2 else None; k.light((b + d, y - .8, BEAM), 1.0, 7.0)


# ------------------------------------------------------------------------------------------------ the hangar

def hangar(k):
    r = random.Random(71); floor(k); bank(k, r); walls(k, r); shoes(k); beam(k)
    for x in RIBS: rib(k, x)
    for x in (-14.4, 0, 14.4): prop(k, x)
    roof_plate(k, -14.9, 14.9, -9.35, -2.7, low); upper_roof(k); roof_marks(k); front_edge(k); stores(k); vents(k); lamps_in(k)
    if k.d < 2:   # the rain's way: a gutter and two pipes at the back
        k.box((0, low(-9.35) - .05, -9.42), (29.6, .16, .16), "rust", .01)
        for x in (-12.2, 12.2): k.cyl((x, low(-9.35) - .1, -9.5), (x, 4.1, -10.2), .07, "rust", near(k, 8, 5), caps=False)


def hangar_stage_1(k):
    """Footings and first plates: the pad levelled and stoned, the walls' first cribs half full, the bank begun, ribs lying ready, the back wall's boards up."""
    r = random.Random(72); sheet(k, -HW, HW, BACK, HD, BED, "ballast", 0, 0, near(k, 10, 5, 1), near(k, 8, 4, 1), soot=lambda x, z: .05 + .08 * (int(x * .7 + z * .4) % 2)); bank(k, r, .42)
    k.box((0, .91, (BACK - 9.05) / 2), (2 * HW, 1.83, .46), "earth", 0, sides="xXYZ")
    top = lambda z: 1.25 if z < 2.4 else .62
    for x, f in ((-MID, -1), (MID, 1), (-SIDE, 1), (SIDE, -1), (-HW + .02, -1), (HW - .02, 1)): crib(k, x, f, BACK, 8.45, top)
    for x0, x1 in ((-MID, MID), (-HW, -SIDE), (SIDE, HW)): earth_top(k, x0, x1, BACK, 8.45, lambda z: top(z) - .25, r, False); k.box(((x0 + x1) / 2, .3, 8.9), (x1 - x0 + .1, .62, .9), "concrete", .04, sides="xXYzZ")
    if k.d < 2:
        for i, x in enumerate((-9.6, -8.9, -8.2)):   # the ribs, lying one on the next
            with k.under(at(x, .42 + .30 * i, 1.0) @ rot("Z", 90) @ at(0, -line(0), 0) @ rot("X", 0)): k.bar((0, line(-6.5), -6.5), (0, line(6.5), 6.5), .30, DEEP, "iron");
        for x, z, a in ((6.0, -2.5, 2.0), (10.4, 3.2, 1.5), (4.2, 5.4, 1.2)): k.lathe([(a, 0), (a * .62, a * .36), (a * .22, a * .58), (0, a * .62)], (x, BED - .04, z), (0, 1, 0), "earth", near(k, 14, 9, 6)); stones(k, r, near(k, 16, 0, 0), x - a * 1.4, x + a * 1.4, z - a * 1.4, z + a * 1.4, BED, .1, .25, "earth")
        for i in range(near(k, 6, 2)): bs.stack_of(k, 8.5 + (i % 2) * 1.6, -6.6 + (i // 2) * 1.5, 8, 2 * i) if i < 2 else None
    if k.d == 0:
        for x in (-HW, -SIDE, -MID, MID, SIDE, HW):
            for z in (9.8, HD): bs.stake(k, x * .985, z, 1.0, 3 * math.sin(x + z))
        k.soot = .6
        for i in range(9): x = -13.2 + i * 3.3; k.box((x, 1.75, BACK + .08), (.10, 2.6, .10), "timber", .01)   # the boards the back wall is poured against
        for j in range(5): k.box((0, 1.0 + j * .34, BACK + .02), (27.2, .30, .05), "timber", .01, sides="yYZz")
        for y in (-1.5, 1.5): k.box((-8.9, .2, 1.0 + y * 2.6), (3.6, .16, .2), "timber", .01)
        k.soot = 0


def hangar_stage_2(k):
    """The iron is up: walls and bank done, ribs, beam and props standing, the lower roof half laid, plates waiting, a timber staging along the beam."""
    r = random.Random(73); sheet(k, -SIDE, SIDE, BACK, HD, BED, "ballast", 0, 0, near(k, 10, 5, 1), near(k, 8, 4, 1), soot=lambda x, z: .05 + .08 * (int(x * .7 + z * .4) % 2)); bank(k, r); walls(k, r); shoes(k); beam(k)
    for x in RIBS[:-1]: rib(k, x)
    for x in (-14.4, 0, 14.4): prop(k, x)
    roof_plate(k, -14.9, -2.6, -9.35, -2.7, low); roof_plate(k, -2.5, 4.7, -9.35, -6.0, low)
    with k.under(at(7.6, .18 + .17, 3.4) @ rot("Y", 90) @ rot("Z", 90) @ rot("X", 12.4) @ at(0, -line(-1.0), 1.0)): rib(k, 0, -6.4, 4.3) if k.d < 2 else None   # the last rib, on the ground yet
    sheet(k, -SIDE, -6.0, 2.0, HD, DECK, "plank", 0, 0, near(k, 4, 2, 1), near(k, 4, 2, 1), soot=lambda x, z: .08, turn=True)
    if k.d < 2:
        k.soot = .6
        for i in range(near(k, 7, 4)):   # the staging
            x = -12.6 + i * 25.2 / (near(k, 7, 4) - 1)
            if abs(x) < 1.0: continue
            for z in (-.5, 1.5): k.box((x, 2.75, z), (.12, 5.4, .12), "timber", 0, sides="xXzZ")
            for y in (2.2, 4.4): k.box((x, y, .5), (.08, .12, 2.3), "timber", 0)
            if k.d == 0: k.bar((x, .3, -.5), (x, 4.4, 1.5), .06, .08, "timber")
        for s in (-1, 1):
            for z in (-.3, .15, .9, 1.3): k.box((s * 7.0, 4.50, z), (11.6, .05, .38), "timber", .005)
            for z in (-.5, 1.5): k.box((s * 7.0, 2.2, z), (11.4, .12, .06), "timber", 0)
        k.soot = 0
        for i in range(near(k, 7, 2)): k.box((0, 0, 0), (2.4, .04 if k.d == 0 else .14, 3.2), "plate", 0, at(5.6, .14 + i * (.055 if k.d == 0 else .18), 7.2) @ rot("Y", (i * 13 % 7) - 3), wear=.5)
        bs.stack_of(k, 11.0, 8.2, 10, 86)


def sagged(k, r, share, soot, z0, z1, y, cells=8):
    """A roof slope with plates gone and others hanging: in squares, each kept, bent down or gone."""
    cells = cells if k.d < 2 else 4; dx = 29.8 / cells; m = 2 if k.d < 2 else 1
    for i in range(cells):
        for j in range(m):
            a, b = -14.9 + dx * i, -14.9 + dx * (i + 1); c, d = z0 + (z1 - z0) * j / m, z0 + (z1 - z0) * (j + 1) / m; t = r.random()
            if t > share + .22: continue
            if t > share:
                with k.under(at((a + b) / 2, y(d), d) @ rot("X", -r.uniform(38, 80)) @ rot("Z", r.uniform(-14, 14)) @ at(-(a + b) / 2, -y(d), -d)): roof_plate(k, a + .05, b - .05, c + .1, d, y, soot=soot)
            else: roof_plate(k, a, b, c, d, y, soot=soot * r.uniform(.6, 1.0))


def hangar_hurt(k):
    """Half gone: one rib broken and its end hanging, plates off or dangling, the middle wall split and spilling, bags thrown, black round the holes."""
    r = random.Random(74); floor(k, .18); bank(k, r); walls(k, r, True); shoes(k); beam(k)
    for x in RIBS: rib(k, x, drop=(1.3, 34) if x == 4.8 and k.d < 2 else None)
    for x in (-14.4, 0, 14.4): prop(k, x)
    roof_plate(k, -14.9, 14.9, -9.35, -2.7, low, soot=.3); q = random.Random(5); sagged(k, q, .62, .5, -3.6, 4.5, high, 9); stores(k); vents(k); lamps_in(k)
    front_edge(k, -14.9, 2.6)
    with k.under(at(2.6, high(4.5), 4.5) @ rot("Z", -31) @ at(-2.6, -high(4.5), -4.5)): front_edge(k, 2.6, 8.6)
    for i in range(near(k, 4, 2, 0)): bw.slab(k, 5.5 + i * 1.6, DECK + .2 + .1 * i, 4.4 + (i % 2) * 2.2, 2.8, 2.2, .06, r.uniform(-12, 12), r.uniform(-14, 14), r.uniform(0, 90))
    stones(k, r, near(k, 40, 10, 0), .9, 5.0, -.5, 6.5, DECK, .08, .3, "earth")


def hangar_burnt(k):
    """Burnt out but standing: every plate sooted, most of the upper roof dropped, the ribs bowed, the stores ash, what iron was in them left."""
    r = random.Random(75); floor(k, .75); k.soot = .8; bank(k, r); k.soot = .85; walls(k, r); shoes(k); beam(k)
    for i, x in enumerate(RIBS): k.soot = .9; rib(k, x, drop=(BEAM + .4, 7 + 13 * (i % 3)))
    for x in (-14.4, 0, 14.4): prop(k, x)
    k.soot = 0; q = random.Random(8); sagged(k, q, .5, .95, -9.35, -2.7, low, 8); sagged(k, q, .12, .95, -3.6, 4.5, high, 9); k.soot = .95
    for b, s in zip(BAYS, (-1, 1)):
        for t in (-1, 1): k.box((b + s * 4.3 + t * 1.25, DECK + .62, BACK + .95), (.08, 1.24, 1.5), "plate", .01, at(b + s * 4.3, 0, 0) @ rot("Z", t * 4) @ at(-b - s * 4.3, 0, 0), sides="xXYzZ")
        for i in range(near(k, 5, 3, 1)): bw.slab(k, b + r.uniform(-4.5, 4.5), DECK + .15 + .12 * i, r.uniform(-5, 4), 3.0, 2.4, .06, r.uniform(-14, 14), r.uniform(-14, 14), r.uniform(0, 180))
        k.lathe([(2.3, 0), (1.5, .22), (.6, .42), (0, .5)], (b, DECK - .02, .5), (0, 1, 0), "lumps", near(k, 14, 9, 6))
    bw.irons(k, r, 12, 6, near(k, 14, 6, 0)); k.soot = 0


def hangar_ruin(k):
    """Fallen: the beam down at one end, ribs lying across the bays like a ribcage, plates over them, the cribs burst and the earth run out, the bank still a bank."""
    r = random.Random(76); k.soot = .7; sheet(k, -HW + .1, HW - .1, BACK, HD - .1, DECK, "plank", 0, 0, near(k, 8, 4, 1), near(k, 6, 3, 1), soot=lambda x, z: .1 * math.sin(x + z), turn=True)
    k.soot = .45; bank(k, r, .8); k.soot = .55
    k.box((0, 1.74, (BACK - 9.05) / 2), (2 * HW, 3.5, .46), "concrete", .03, sides="xXYZ"); stones(k, r, near(k, 24, 6, 0), -14.5, 14.5, -9.0, -8.7, 3.46, .12, .4, "concrete"); k.soot = .6
    for x0, x1 in ((-MID, MID), (-HW, -SIDE), (SIDE, HW)):   # the walls: lengths that stand, lengths that burst
        z = BACK
        while z < 8.6:
            L = min(r.uniform(2.2, 4.0), 9.0 - z); h = r.uniform(1.2, 3.4) * (1.0 if z < 0 else .7); stand = r.random() < .6
            if stand: crib(k, x0, -1, z, z + L, lambda q: h); crib(k, x1, 1, z, z + L, lambda q: h); k.box(((x0 + x1) / 2, h - .12, z + L / 2), (x1 - x0, .2, L), "earth", 0, sides="YzZ"); [k.box(((x0 + x1) / 2, h / 2, e), (x1 - x0, h, .06), "earth", 0, sides="zZ") for e in (z + .03, z + L - .03)]
            else: k.lathe([((x1 - x0) / 2 + (1.1 if x0 == -MID else .0), 0), ((x1 - x0) * .42, h * .34), (.2, h * .5), (0, h * .52)], ((x0 + x1) / 2, .0, z + L / 2), (0, 1, 0), "earth", near(k, 12, 8, 6))
            z += L
    for i, x in enumerate(RIBS):   # the ribs
        if i in (0, 6): continue
        yaw = (-18, 12, -7, 22, -14)[i - 1]; y = (1.5, .9, 2.0, 1.1, 1.6)[i - 1]
        with k.under(at(x, 0, 0) @ rot("Y", yaw) @ at(0, y + 1.3 - line(-8.6), 0) @ rot("X", (21, 24, 19, 24, 21)[i - 1])  @ at(-x, 0, 0)): rib(k, x, -8.4, (3.4, 1.0, 4.2, 2.0, 3.0)[i - 1])
    with k.under(at(-13.6, 3.3, 1.2) @ rot("Z", -9.5) @ rot("Y", 4) @ at(14.7, -(line(BEAM) - DEEP / 2 - .4), -BEAM)): beam(k, -14.7, 5.0)
    for i in range(near(k, 15, 9, 4)): bw.slab(k, r.uniform(-12, 12), r.uniform(.3, 1.9), r.uniform(-7.5, 6), r.uniform(2.4, 4.2), r.uniform(2.0, 3.2), .06, r.uniform(-24, 24), r.uniform(-24, 24), r.uniform(0, 180))
    with k.under(at(-7.5, 1.2, 3.6) @ rot("Y", 15) @ rot("Z", 8) @ rot("X", 5)): roof_plate(k, -3.6, 3.6, -2.2, 2.2, lambda z: 0.0, soot=.4); mark(k, -.55, .55, -2.0, 2.0, lambda z: 0.0, "bone", .5)
    for x, w in ((0, 1.9), (14.4, 1.2)): butt(k, x, w, 2.4 if x else 1.5)
    bw.irons(k, r, 13, 7, near(k, 26, 8, 0)); bw.scatter(k, r, 13.5, 9.5, 40, ("plate", "iron", "concrete", "earth")); stones(k, r, near(k, 60, 14, 0), -14, 14, -8, 10, DECK, .1, .35, "earth"); k.soot = 0


# ------------------------------------------------------------------------------------------------ what moves

DRUM = .26


def hangar_winch(k):
    """The hand winch: a cable drum between two iron cheeks, a big gear and a small one, a crank each side for two men, a brake lever, bolted to a timber bed."""
    for x in (-.55, .55): k.box((x, .07, 0), (.22, .14, 1.15), "timber", .01)
    for s in (-1, 1):
        web(k, s * .46, [(-.42, .14), (.42, .14), (.20, .92), (-.20, .92)], .05); k.box((s * .46, .17, 0), (.16, .06, .95), "iron", .01); k.cyl((s * .42, .50, 0), (s * .52, .50, 0), .10, "steel", near(k, 10, 12)) if k.d < 2 else None
    k.bar((-.46, .30, .33), (.46, .30, .33), .05, .05, "iron"); k.bar((-.46, .30, -.33), (.46, .30, -.33), .05, .05, "iron")
    if k.d == 0: k.bar((.60, .20, -.2), (.60, 1.05, -.55), .04, .05, "iron"); k.box((.60, 1.08, -.56), (.06, .16, .06), "orange", .01); k.rivets([V((s * .46, .205, z)) for s in (-1, 1) for z in (-.38, .38)], (0, 1, 0), .035, "steel")
    k.moving(SPIN, (0, .50, 0), (1, 0, 0), 1 / DRUM)
    with k.under(at(0, .50, 0)):
        n = near(k, 16, 10, 6); k.lathe([(0, -.42), (.36, -.42), (.36, -.38), (DRUM - .06, -.37), (DRUM - .06, .37), (.36, .38), (.36, .42), (0, .42)], (0, 0, 0), (1, 0, 0), "iron", n, wear=[0, .6, .2, 0, .2, .6, 0])
        k.lathe([(DRUM - .05, -.36)] + ([(DRUM + .0 + .02 * (i % 2), -.36 + .72 * i / 18) for i in range(1, 18)] if k.d == 0 else [(DRUM, 0)]) + [(DRUM - .05, .36)], (0, 0, 0), (1, 0, 0), "steel", n)
        if k.d == 0:
            for i in range(20): a = i * math.pi / 10; k.box((0, 0, 0), (.04, .05, .06), "steel", 0, at(.40, .385 * math.cos(a), .385 * math.sin(a)) @ rot("X", math.degrees(a)), sides="xXYzZ")
        for s in (-1, 1):   # the cranks, a man to each side
            if k.d == 2: k.bar((s * .42, 0, 0), (s * 1.02, s * .38, 0), .06, .06, "steel"); continue
            k.cyl((s * .42, 0, 0), (s * .66, 0, 0), .035, "steel", near(k, 8, 10)); k.bar((s * .66, 0, 0), (s * .66, s * .40, 0), .06, .035, "steel"); k.cyl((s * .66, s * .38, 0), (s * 1.02, s * .38, 0), .022, "timber", near(k, 8, 10))
    k.still()
    if k.d < 2: k.cyl((0, .50 - DRUM + .03, .02), (0, .05, 1.4), .018, "steel", near(k, 6, 5), caps=False); k.lathe([(.09, -.02), (.12, 0), (.09, .02), (.06, 0), (.09, -.02)], (0, .05, 1.5), (0, 1, 0), "iron", 10)


def hangar_lamp(k):
    """The lamp over a bay: a glass drum as big as a bucket in an iron cage on a bracket, its glass showing from above and from the front."""
    k.box((0, .04, -.05), (.5, .08, .4), "iron", .01); k.bar((0, .05, -.1), (0, .30, .10), .10, .10, "iron"); k.box((0, .30, .12), (.36, .05, .36), "iron", .01); n = near(k, 14, 10, 8)
    k.lathe([(.17, 0), (.19, .04), (.19, .30), (.13, .40), (.0, .44)], (0, .33, .12), (0, 1, 0), "glow", n); k.lathe([(.21, 0), (.215, .04), (.17, .05)], (0, .32, .12), (0, 1, 0), "iron", n, wear=[.6, .4])
    if k.d == 0:
        for i in range(6):
            a = i * math.pi / 3; c, s = .21 * math.cos(a), .21 * math.sin(a); k.bar((c, .34, .12 + s), (c, .64, .12 + s), .02, .02, "iron"); k.bar((c, .64, .12 + s), (c * .25, .80, .12 + s * .25), .02, .02, "iron")
        k.cyl((0, .77, .12), (0, .83, .12), .06, "iron", 8); k.lathe([(.205, .16), (.222, .17), (.205, .18)], (0, .33, .12), (0, 1, 0), "iron", n)
    k.light((0, .55, .12), 1.2, 6.0)


WHEEL = .21


def trolley(k, L=2.1, W=1.0, bed_y=.52):
    """The frame every trolley has: two long irons, cross irons, four small iron wheels, a draw bar with a cross handle at +Z."""
    k.soot = .4
    for s in (-1, 1): k.box((s * (W / 2 - .06), bed_y - .05, 0), (.08, .12, L), "iron", .01)
    for z in (-L / 2 + .1, 0, L / 2 - .1): k.box((0, bed_y - .05, z), (W - .1, .09, .08), "iron", .005)
    k.bar((0, .40, L / 2), (0, 1.0, L / 2 + .95), .05, .05, "iron"); k.cyl((-.32, 1.0, L / 2 + .95), (.32, 1.0, L / 2 + .95), .022, "timber", near(k, 8, 10, 10)); k.box((0, bed_y - .05, L / 2 + .02), (.16, .16, .10), "orange", .01)
    for z in (-L / 2 + .35, L / 2 - .35):
        if k.d < 2:
            for s in (-1, 1): k.box((s * (W / 2 - .06), .32, z), (.06, .30, .12), "iron", 0)
        k.moving(SPIN, (0, WHEEL, z), (1, 0, 0), 1 / WHEEL); n = near(k, 14, 18, 18); k.cyl((-W / 2 - .02, WHEEL, z), (W / 2 + .02, WHEEL, z), .025, "steel", near(k, 6, 10), caps=False) if k.d < 2 else None
        for s in (-1, 1): k.box((s * (W / 2 + .06), WHEEL, z), (.10, .36, .36), "iron", 0, sides="xXYzZ") if k.d == 2 else k.lathe([(0, -.045), (.07, -.05), (.08, -.02), (WHEEL - .04, -.02), (WHEEL - .03, -.05), (WHEEL, -.05), (WHEEL, .05), (WHEEL - .03, .05), (WHEEL - .04, .02), (.08, .02), (.07, .05), (0, .045)] if k.d == 0 else [(0, -.05), (WHEEL, -.05), (WHEEL, .05), (0, .05)], (s * (W / 2 + .06), WHEEL, z), (1, 0, 0), "iron", n, wear=[0, .3, 0, 0, .6, .9, .6, 0, 0, .3, 0] if k.d == 0 else None)
        if k.d == 0:
            for s in (-1, 1):
                for a in (0, 90, 180, 270): k.box((0, 0, 0), (.05, .03, .05), "steel", 0, at(s * (W / 2 + .06), WHEEL, z) @ rot("X", a) @ at(0, .12, 0), sides="xXzZyY")
        k.still()


def hangar_trolley_bombs(k):
    """Six small bombs in two rows of a toothed cradle."""
    trolley(k)
    for z in (-.72, .0, .72): k.box((0, .56, z), (.94, .08, .07), "timber", .01); k.box((0, .80, z), (.62, .05, .07), "timber", .01) if k.d < 2 else None
    for s in (-1, 1): k.box((s * .46, .66, 0), (.04, .22, 1.7), "iron", .005)
    k.moving(STACK); t = 0
    for y, xs in ((.70, (-.30, -.1, .1, .30)), (.91, (-.10, .10))):
        for x in xs: k.step = (t + .5) / 6; t += 1; bomb(k, (x, y, .02), (0, 0, 1), .90, .094)
    k.still()


def hangar_trolley_bigbomb(k):
    """The big bomb, chained in two iron saddles, with the hand hoist that lifts it."""
    trolley(k, 2.3, 1.0)
    for z in (-.55, .55): k.box((0, .56, z), (.80, .10, .12), "timber", .01); [k.box((s * .26, .68, z), (.10, .20, .12), "iron", .01, at(s * .26, .68, z) @ rot("Z", s * 35) @ at(-s * .26, -.68, -z)) for s in (-1, 1)]
    k.moving(STACK); k.step = .5; bomb(k, (0, .86, .0), (0, 0, 1), 1.95, .23, big=True)
    if k.d < 2:
        for z in (-.50, .50): k.lathe([(.238, -.025), (.243, 0), (.238, .025)], (0, .86, z), (0, 0, 1), "steel", near(k, 14, 9))
    k.still()


def hangar_trolley_coal(k):
    """A tipping bin of coal."""
    trolley(k, 1.8, 1.0); P = lambda y, e: [(-.36 - e, y, -.55 - e), (.36 + e, y, -.55 - e), (.36 + e, y, .55 + e * .8), (-.36 - e, y, .55 + e * .8)]; a, b = P(.56, 0), P(1.08, .16)
    for i in range(4): j = (i + 1) % 4; k.face([a[i], b[i], b[j], a[j]][::1], "rust"); k.face([a[j], b[j], b[i], a[i]], "iron")
    k.face(a[::1], "iron"); [k.bar(b[i], b[(i + 1) % 4], .06, .06, "iron") for i in range(4)]
    for s in (-1, 1): k.cyl((s * .40, .80, 0), (s * .56, .80, 0), .05, "steel", near(k, 8, 5, 5)); k.box((s * .53, .66, 0), (.05, .36, .16), "iron", 0)
    k.moving(HEAP, (0, .60, 0)); k.soot = .75; k.lathe([(.34, 0), (.46, .42), (.30, .58), (0, .70)], (0, .58, .0), (0, 1, 0), "lumps", near(k, 12, 16, 15)); k.soot = 0; k.still()


def hangar_trolley_belts(k):
    """A shallow iron tray with a belt of 30 mm shells folded in it, its end over the side ready for the nose."""
    trolley(k, 2.1, 1.0); k.box((0, .55, 0), (.96, .04, 1.9), "plate", 0)
    for s in (-1, 1): k.box((s * .46, .70, 0), (.04, .30, 1.9), "plate", .005); k.box((0, .70, s * .93), (.90, .30, .04), "plate", .005)
    k.moving(STACK); n = near(k, 28, 12, 2); rows = near(k, 3, 3, 1); t = 0
    for j in range(rows):
        for i in range(n):
            k.step = (t + .5) / (rows * n); t += 1; z = -.84 + 1.68 * (i + .5) / n; y = .60 + j * (.30 / rows) + .012 * math.sin(i * .9 + j * 2); w = 1.68 / n * .82
            if k.d == 0: k.cyl((-.36 + .02 * (j % 2), y, z), (.14, y, z), .021, "brass", 5, caps=False); k.lathe([(.021, 0), (0, .15)], (.14, y, z), (1, 0, 0), "steel", 5)
            else: k.box((-.05, y, z), (.66, .06, w), "brass", 0, sides="xXYzZ")
    for i in range(near(k, 9, 3, 0)):   # the end over the side
        k.step = .2; t_ = i / 9 if k.d == 0 else i / 3; k.box((-.50 - .06 * math.sin(t_ * 3), .86 - t_ * .5, .5), (.05, .045 if k.d == 0 else .16, .44), "brass", 0)
    k.still()


def hangar_trolley_rockets(k):
    """Six rockets, two high, noses to the draw bar."""
    trolley(k, 2.2, 1.0)
    for z in (-.7, .6):
        for s in (-1, 1): k.box((s * .40, .78, z), (.05, .52, .06), "iron", 0)
        for y in (.58, .84): k.box((0, y, z), (.80, .05, .06), "timber", 0)
    k.moving(STACK); t = 0; n = near(k, 10, 7, 5)
    for y in (.68, .94):
        for x in (-.24, 0, .24):
            k.step = (t + .5) / 6; t += 1
            if k.d == 2: k.box((x, y, -.0), (.13, .13, 2.1), "steel", 0, sides="xXY"); continue
            k.cyl((x, y, -1.0), (x, y, .72), .068, "steel", n); k.lathe([(.078, 0), (.078, .2), (.045, .36), (0, .42)], (x, y, .72), (0, 0, 1), "orange", n)
            if k.d == 0: k.box((x, y, -.92), (.22, .012, .18), "iron", 0); k.box((x, y, -.92), (.012, .22, .18), "iron", 0)
    k.still()


HEAD = {"deckY": DECK, "noseZ": NOSE, "bays": [[b, DECK, 0.0] for b in BAYS], "bayWide": SIDE - MID, "parkZ": PARK, "crewAt": [[[b + s * 1.6, DECK, 10.2], [b - s * 1.6, DECK, 10.2]] for b, s in zip(BAYS, (-1, 1))], "winchAt": [[b, DECK, BACK + 1.0] for b in BAYS], "lampAt": [[b, round(high(4.4) + .02, 3), 4.3] for b in BAYS],
        "trolleyAt": [[[b + s * 4.6, DECK, z] for z in (6.4, 3.4)] for b, s in zip(BAYS, (-1, 1))], "coalAt": [[b + s * 4.3, DECK, BACK + 2.2] for b, s in zip(BAYS, (-1, 1))],
        "shellsAt": [[b - s * 2.55, DECK, BACK + 1.2] for b, s in zip(BAYS, (-1, 1))], "rocketsAt": [[b - s * 4.95, DECK, BACK + 1.3] for b, s in zip(BAYS, (-1, 1))], "bombsAt": [[s * (MID + 1.2), DECK, -5.5] for s in (-1, 1)],
        "fillAt": [[b + s * 4.3, 0.0, -12.0] for b, s in zip(BAYS, (-1, 1))], "pieces": {"winch": "hangar_winch", "lamp": "hangar_lamp"},
        "_": "v0.3.10 (art-field): a craft stands nose out, its nose at noseZ over a bay's line; bay 0 is -X (one bar on the roof), bay 1 +X (two bars); sockets are the floor points where men stand or things are put"}
PLACES = {"hangar": hangar, "hangar_stage_1": hangar_stage_1, "hangar_stage_2": hangar_stage_2, "hangar_hurt": hangar_hurt, "hangar_burnt": hangar_burnt, "hangar_ruin": hangar_ruin, "hangar_winch": hangar_winch,
          "hangar_lamp": hangar_lamp, "hangar_trolley_bombs": hangar_trolley_bombs, "hangar_trolley_bigbomb": hangar_trolley_bigbomb, "hangar_trolley_coal": hangar_trolley_coal, "hangar_trolley_belts": hangar_trolley_belts,
          "hangar_trolley_rockets": hangar_trolley_rockets}
INFO = {**{n: HEAD for n in ("hangar", "hangar_hurt", "hangar_burnt")}, "hangar_winch": {"drum": DRUM, "menAt": [[-1.0, 0.0, 0.0], [1.0, 0.0, 0.0]], "cableFrom": [0.0, .05, 1.5]},
        **{n: {"wheel": WHEEL, "pullAt": [0.0, 1.0, round(L / 2 + .95, 3)], "pushAt": [0.0, .9, round(-L / 2 - .35, 3)]} for n, L in (("hangar_trolley_bombs", 2.1), ("hangar_trolley_bigbomb", 2.3), ("hangar_trolley_coal", 1.8), ("hangar_trolley_belts", 2.1), ("hangar_trolley_rockets", 2.2))}}


def fit():
    """Each craft's box in its bay, nose on the line: the least room on every side, measured on the near model itself (every point over the floor)."""
    k = kit.Kit(0); hangar(k); P = [(p, f[5]) for f in k.faces for p in f[0]]; bad = []
    for name, (L, W, T) in CRAFT.items():
        for b in BAYS:
            x0, x1, z0, z1 = b - W / 2, b + W / 2, NOSE - L, NOSE; over = min((p.y - DECK - T for p, _ in P if x0 < p.x < x1 and z0 < p.z < z1 and p.y > DECK + .6 + 1.4), default=99)
            zone = [p for p, _ in P if z0 < p.z < z1 and DECK + .1 < p.y < DECK + T]; inside = [p for p in zone if x0 < p.x < x1]; left = min((x0 - p.x for p in zone if p.x <= x0), default=99); right = min((p.x - x1 for p in zone if p.x >= x1), default=99)
            behind = min((z0 - p.z for p, _ in P if x0 < p.x < x1 and p.z <= z0 and DECK + .1 < p.y < DECK + T), default=99); print(f"{name:14s} bay {BAYS.index(b)}: {left:.2f} m left, {right:.2f} right, {behind:.2f} behind, {over:.2f} over, {NOSE - 4.5:.1f} m of it out past the roof", flush=True)
            if inside or min(left, right, over) < .3: bad.append((name, b, len(inside), min(inside, key=lambda p: p.y) if inside else None))
    for b in bad: print("FAIL", b, flush=True)
    return not bad


def fit_models(root):
    """The same with the aircraft's own models (root: the copy of the project they are in): every one of their points against every face of the hangar, both its ways."""
    import bpy
    import field_look as fl
    from mathutils.bvhtree import BVHTree
    k = kit.Kit(0); hangar(k); vs, fs = [], []
    for f in k.faces:
        if min(p.y for p in f[0]) > DECK + .03 or max(p.y for p in f[0]) > DECK + .25: b = len(vs); vs += [tuple(p) for p in f[0]]; fs.append(list(range(b, len(vs))))
    tree = BVHTree.FromPolygons(vs, fs); ok = True
    for name in ("sparrow", "billygoat", "lifter"):
        for bay, b in enumerate(BAYS):
            objs = fl.craft(name, (0, 0, 0), 0.0, root, wear=False); pts = [(o.matrix_world @ v.co, o.name) for o in objs for v in o.data.vertices]; nose = max(-p.y for p, _ in pts); park = (b, DECK, NOSE - nose); near_ = (99, None, None); lo = [9e9] * 3; hi = [-9e9] * 3
            for p, n in pts:
                q = V((p.x + park[0], p.z + park[1], -p.y + park[2])); lo = [min(a, c) for a, c in zip(lo, q)]; hi = [max(a, c) for a, c in zip(hi, q)]; h = tree.find_nearest(q)
                if q.y > DECK + .3 and h[3] < near_[0]: near_ = (h[3], n, tuple(round(c, 2) for c in q))
            print(f"{name:10s} bay {bay}: origin at z {park[2]:.2f}, {hi[0] - lo[0]:.2f} across, {hi[2] - lo[2]:.2f} long, {hi[1] - DECK:.2f} tall; nearest to the hangar {near_[0]:.2f} m ({near_[1]} at {near_[2]}); {min(hi[2] - 4.5, hi[2] - lo[2]):.1f} m of it out past the roof", flush=True); ok &= near_[0] > .3
            for o in objs: bpy.data.objects.remove(o)
    return ok


def placed(k):
    """The hangar as it stands: with its winches and lamps (for the card)."""
    hangar(k)
    for b, w, l in zip(BAYS, HEAD["winchAt"], HEAD["lampAt"]):
        with k.under(at(*w)): hangar_winch(k)
        with k.under(at(*l)): hangar_lamp(k)
    with k.under(at(*HEAD["trolleyAt"][0][0]) @ rot("Y", 12)): hangar_trolley_bombs(k)
    with k.under(at(*HEAD["trolleyAt"][1][0]) @ rot("Y", -30)): hangar_trolley_coal(k)


def craft_box(name, at_, yaw=0.0):
    """A craft's true outer size as a thin wire box, for the pictures of how they fit."""
    import bpy
    L, W, T = CRAFT[name]; bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.active_object; o.scale = (W, L, T); o.location = (at_[0], -at_[2], at_[1] + T / 2); m = o.modifiers.new("w", "WIREFRAME"); m.thickness = .02
    mt = bpy.data.materials.new("wire"); mt.use_nodes = True; b = mt.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (.9, .35, .05, 1); b.inputs["Emission Color"].default_value = (.9, .35, .05, 1); b.inputs["Emission Strength"].default_value = 1.2; o.data.materials.append(mt); return o


def pictures(pics, only=None, root=None):
    """The hangar looked at from every side, its stages and states, for correcting it and for the review sheet."""
    import bpy
    import field_look as fl
    global CRAFT_ROOT; CRAFT_ROOT = root; want = lambda n: only is None or n in only.split(","); R = os.path.join(pics, "hangar_")
    if any(want(n) for n in ("front34", "front", "side", "back", "top", "in", "hero", "under")):
        fl.clear(); inside = only is not None and set(only.split(",")) <= {"in", "under", "hero"}; cam = fl.stage(sun=(20, 8) if inside else (30, 35)); mats = fl.materials(); fl.show(placed, mats, full=.85); fl.show(bs.strip_apron, mats, (0, 0, 21)); fl.show(bs.strip_lane, mats, (0, 0, 38)); fl.soldier(-3.2, 9.6, 20, y=DECK); fl.soldier(9.5, 8.0, 160, y=DECK); fl.soldier(5.6, -5.4, 90, y=DECK)
        bpy.context.scene.view_settings.exposure = .9 if inside else 0.0   # a low sun straight in, the eye used to the dark
        if want("front34"): fl.look(cam, R + "front34.png", (0, 3.2, 1.5), 32, 24, 46, (1600, 1000))
        if want("front"): fl.look(cam, R + "front.png", (0, 4.0, 0), 0, 6, 36, (1600, 700))
        if want("side"): fl.look(cam, R + "side.png", (0, 4.0, 0), 90, 6, 32, (1400, 700))
        if want("back"): fl.look(cam, R + "back.png", (0, 3.6, 0), 205, 26, 44, (1600, 900))
        if want("top"): fl.look(cam, R + "top.png", (0, 0, 6), 0, 88, 46, (1300, 1200))
        if want("in"): fl.from_eye(cam, R + "in.png", (11.6, 1.9, 5.2), (4.4, 1.3, -8), (1600, 900), 68)
        if want("hero"): fl.from_eye(cam, R + "hero.png", (-11.8, 1.75, 12.8), (-3.2, 3.0, 0), (1600, 1000), 66)
        if want("under"): fl.from_eye(cam, R + "under.png", (-7.3, 1.75, 7.0), (2, 6.2, -5), (1600, 900), 75)
    if want("fit"):
        fl.clear(); cam = fl.stage(sun=(30, 35)); mats = fl.materials(); fl.show(placed, mats, full=.85); fl.show(bs.strip_apron, mats, (0, 0, 21)); fl.show(bs.strip_lane, mats, (0, 0, 38)); fl.craft("sparrow", (BAYS[0], DECK, PARK["sparrow"]), 0, CRAFT_ROOT); fl.craft("lifter", (BAYS[1], DECK, PARK["lifter"]), 0, CRAFT_ROOT); fl.soldier(-2.6, 10.2, 20, y=DECK); fl.look(cam, R + "fit.png", (0, 3.0, 3.5), 24, 16, 38, (1600, 900)); fl.from_eye(cam, R + "fit_eye.png", (-12.6, 1.75, 15.5), (-5.2, 2.6, 2), (1600, 900), 62); fl.look(cam, R + "fit_top.png", (0, 0, 6), 0, 88, 46, (1300, 1200))
    if want("stages"):
        fl.clear(); cam = fl.stage(sun=(30, 35)); mats = fl.materials()
        for i, f in enumerate((hangar_stage_1, hangar_stage_2, hangar)): fl.show(f, mats, ((i - 1) * 34, 0, 0), full=.85)
        fl.look(cam, R + "stages.png", (0, 2, 0), 18, 30, 108, (2000, 760))
    if want("states"):
        fl.clear(); cam = fl.stage(sun=(30, 35)); mats = fl.materials()
        for i, f in enumerate((hangar_hurt, hangar_burnt, hangar_ruin)): fl.show(f, mats, ((i - 1) * 34, 0, 0), full=.3)
        fl.look(cam, R + "states.png", (0, 2, 0), 18, 30, 108, (2000, 760))
    if want("pieces"):
        fl.clear(); cam = fl.stage(sun=(34, 35)); mats = fl.materials()
        for i, f in enumerate((hangar_winch, hangar_lamp, hangar_trolley_bombs, hangar_trolley_bigbomb, hangar_trolley_coal, hangar_trolley_belts, hangar_trolley_rockets)): fl.show(f, mats, ((i - 3) * 2.1, 0, 0))
        fl.look(cam, R + "pieces.png", (0, .5, .4), 28, 24, 16, (2000, 700))
    if want("levels"):
        fl.clear(); cam = fl.stage(sun=(30, 35)); mats = fl.materials()
        for i in range(3): fl.show(hangar, mats, ((i - 1) * 34, 0, 0), d=i, full=.85)
        fl.look(cam, R + "levels.png", (0, 2, 0), 18, 30, 108, (2000, 760))


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d; what = argv[0] if argv else "build"
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "build":
        names = [a for a in argv if a in PLACES] or list(PLACES)
        for n in names: kit.write(n, PLACES[n], INFO.get(n))
        bad = ca.check_places(kit.PLACES, only=names)
        for n in names:   # war.json has no hangar row yet: the same rule, with the plan's own size
            if n.startswith("hangar") and n in ("hangar", "hangar_stage_1", "hangar_stage_2", "hangar_hurt", "hangar_burnt", "hangar_ruin"):
                head, pts = ca.read_place(os.path.join(kit.PLACES, n + ".place")); out = max(max(abs(x) - HW, abs(z) - HD) for x, y, z in pts); tall = max(y for x, y, z in pts)
                if out > .6 or tall > H + .3: bad.append(f"{n}.place: {out:.2f} m past its 30 x 22 m, {tall:.2f} m tall")
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(1 if bad else 0)
    if what == "fit": ok = fit_models(opt("--craft")) if opt("--craft") else fit(); sys.stdout.flush(); os._exit(0 if ok else 1)
    if what == "card":
        pics = opt("--pics") or os.path.join(kit.ROOT, "assets", "ui", "cards"); cam = bw.card_stage(); mats = bw.bb.materials(); bw.KINDS["_hangar"] = [placed, None]; bw.front34(cam, mats, "_hangar", os.path.join(pics, "building.hangar.png"), card=True)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
