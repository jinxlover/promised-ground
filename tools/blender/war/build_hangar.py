"""v0.3.10 (art-field; plan E:/Dirtside-data/v0310-prep/20-aircraft-plan.md 4.5, GAME_BIBLE 8.57): the hangar, true size, and what moves in it.

    blender -b --factory-startup --python tools/blender/war/build_hangar.py -- build [name ...] [--out DIR]
    blender -b --factory-startup --python tools/blender/war/build_hangar.py -- fit [--craft ROOT]          each aircraft's own models (--craft: the copy of the project they are in): the room left in its bay, on its way out, over the big bomb's trolley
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
from kit import V, at, rot, STACK, HEAP, SPIN, OPEN  # noqa: E402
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
            for s in (-1, 1): k.rivets([V((x + s * .03, line(z) + e * (t(z) - .14), z)) for z in [a + (b - a) * (i + .5) / max(1, round((b - a) / 4.0)) for i in range(max(1, round((b - a) / 4.0)))] for e in (-1, 1)], (s, 0, 0), .04)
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
    if k.d == 0: k.rivets(k.line((x0, high(z) - .06, z + .09), (x1, high(z) - .06, z + .09), 2.4), (0, 0, 1), .035)


def beam(k, x0=-14.7, x1=14.7):
    """The one great beam under the ribs, from wall to wall."""
    y = line(BEAM) - DEEP / 2 - .4; bw.girder(k, (x0, y, BEAM), (x1, y, BEAM), .8, .42)
    if k.d == 0:
        for x in RIBS: k.box((x, y, BEAM), (.06, .66, .38), "iron", 0, sides="xXzZ") if x0 <= x <= x1 else None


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


def sooted(k, f, z):
    """Sets the soot at z along a wall when a burnt state gives it as f(z)."""
    if f: k.soot = f(z)


def crib(k, x, face, z0, z1, top, dents=0.0, y0=0.0, soot=None, cope=True):
    """One plated face of an earth wall (its outside toward face: -1 or 1 along x): riveted plates between iron channels, two flat bars, the ends of the ties that hold the two
    faces together, an angle iron along the crest over the plates' and channels' ends. soot: f(z)."""
    n = max(1, round((z1 - z0) / near(k, 1.55, 4.65, 18.6))); L = (z1 - z0) / n; was = k.soot
    for i in range(n):
        a, b = z0 + L * i, z0 + L * (i + 1); sooted(k, soot, (a + b) / 2)
        o = dents * math.sin(i * 2.7) * .12; q = [V((x + face * o, y0, a)), V((x + face * o, y0, b)), V((x, top(b), b)), V((x, top(a), a))]; nrm = (q[1] - q[0]).cross(q[3] - q[0]); k.face(q if nrm.x * face > 0 else q[::-1], "plate")
        if k.d < 2:
            with whole(k): k.box((x + face * .05, (top(a) + y0) / 2, a), (.12, top(a) - y0, .16), "iron", 0, sides="XzZ" if face > 0 else "xzZ")
            if k.d == 0:
                for y in (1.1, 2.5):
                    if y < top(b) - .2: whole_bar(k, (x + face * .03, y, (a + b) / 2), (.05, .10, L - .16), ("X" if face > 0 else "x") + "yY"); k.box((x + face * .08, y, (a + b) / 2), (.05, .18, .18), "iron", 0, sides=("X" if face > 0 else "x") + "YzZ")
    if cope and k.d < 2:
        zs = [z0] + [c for c in (-2.6,) if z0 + .1 < c < z1 - .1] + [z1]
        for a, b in zip(zs, zs[1:]):
            sooted(k, soot, (a + b) / 2)
            with whole(k): k.box((0, 0, 0), (.24, .10, math.hypot(b - a, top(b) - top(a)) + .02), "iron", 0, at(x + face * .02, (top(a) + top(b)) / 2 + .02, (a + b) / 2) @ rot("X", -math.degrees(math.atan2(top(b) - top(a), b - a))), sides="xXyYzZ" if k.d == 0 else "xXY")
    k.soot = was


def crest(x0, x1, top, z, i=0): return top(z) + .16 + .07 * math.sin(i * 1.9 + x0)


def earth_top(k, x0, x1, z0, z1, top, soot=None):
    """Earth heaped between the two faces. Returns the crest's height at both ends."""
    n = max(1, round((z1 - z0) / near(k, 1.55, 4.65, 9.3))); xm = (x0 + x1) / 2; P = lambda i: (z0 + (z1 - z0) * i / n, crest(x0, x1, top, z0 + (z1 - z0) * i / n, i)); was = k.soot
    for i in range(n):
        (a, ha), (b, hb) = P(i), P(i + 1); sooted(k, soot, (a + b) / 2); k.face(up([(x0, top(a) - .01, a), (x0, top(b) - .01, b), (xm, hb, b), (xm, ha, a)]), "earth", split=False); k.face(up([(xm, ha, a), (xm, hb, b), (x1, top(b) - .01, b), (x1, top(a) - .01, a)]), "earth", split=False)
    k.soot = was; return P(0)[1], P(n)[1]


BAG = (.86, .44, .21)      # a filled sack lying: long, wide, high above what it has sunk into


def bag(k, m, burst=1.0, seed=0):
    """One earth-filled sack lying down (m: its frame, long way Z, its underside's middle at the origin): fat and sagged in the middle, pinched flat at its sewn ends, sunk a
    little where it lies. Only what can be seen of it: no underside."""
    L, W, H = BAG; rings = ((-.50, .52, .10), (-.36, .93, .74), (0.0, 1.0, .93 * burst), (.36, .95, .80), (.50, .56, .12)); arc = near(k, 5, 3); G = []
    for i, (t, w, h) in enumerate(rings):
        row = []
        for j in range(arc + 1): a = math.pi * (-.10 + 1.20 * j / arc); row.append(m @ V((W / 2 * w * math.copysign(abs(math.cos(a)) ** .8, math.cos(a)) + .012 * math.sin(i * 2.3 + seed), H * h * (math.copysign(abs(math.sin(a)) ** .85, math.sin(a))), L * t)))
        G.append(row)
    nr = lambda i, j: (G[min(i + 1, 4)][j] - G[max(i - 1, 0)][j]).cross(G[i][max(j - 1, 0)] - G[i][min(j + 1, arc)]).normalized(); N = [[nr(i, j) for j in range(arc + 1)] for i in range(5)]; mid = m @ V((0, .05, 0))
    if (G[2][arc // 2] - mid).dot(N[2][arc // 2]) < 0: N = [[-n for n in r] for r in N]
    for i in range(4):
        for j in range(arc):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; p = [G[a][b] for a, b in q]; n = (p[1] - p[0]).cross(p[2] - p[0]); q = q if n.dot(N[2][j]) > 0 else q[::-1]
            k.face([G[a][b] for a, b in q], "burlap", 0, uv=[(L * rings[a][0] + seed * .37, .62 * b / arc + seed * .19) for a, b in q], normals=[N[a][b] for a, b in q], split=False)


SACK = .95                 # soot on the sacking: it has lain under a coal fire's smoke, so it is grey-black, not gold


def bag_row(k, r, x, z0, z1, top, props=(-2.9, 3.7), burnt=False):
    """Sacks end over end along a wall's crest, set into its earth, a second row over them by the props' feet. burnt: what is left of them, a low black ridge."""
    if k.d: return
    was, k.soot = k.soot, SACK; n = max(1, round((z1 - z0) / .75)); d = (z1 - z0) / n
    def lay(z, y, i): s = math.degrees(math.atan2(top(z - .3) - top(z + .3), .6)); bag(k, at(x + .03 * math.sin(i * 2.1), top(z) + y, z) @ rot("X", s + 3.5) @ rot("Y", r.uniform(-7, 7)), r.uniform(.9, 1.08), i)
    if burnt:
        k.soot = 1.0
        for i in range(n):
            z = z0 + d * (i + .5)
            if i % 3 != 1: k.lathe([(.30, 0), (.17, .09), (0, .13)], (x + r.uniform(-.06, .06), top(z) + .0, z), (0, 1, 0), "lumps", 6)
        k.soot = was; return
    for i in range(n): lay(z0 + d * (i + .5), .02, i)
    for p in props:
        for e in (-.95, .95):
            if z0 + .5 < p + e < z1 - .5: lay(z0 + d * round((p + e - z0) / d), .16, round(p * 10 + e * 7))
    k.soot = was


def butt(k, x, w, h=3.35, burnt=False):
    """The poured end of a wall, where wings and trolleys pass: rounded off, a white band under its top, an orange panel at a man's shoulder on the middle one."""
    z0, z1, c = WALL1 - .05, WALL1 + .9, .3; a, b = x - w / 2, x + w / 2; k.box((x, .3, (z0 + z1) / 2 + .05), (w + .16, .64, z1 - z0 + .14), "concrete", .05, sides="xXYzZ")
    poly = [(a, z0), (a, z1 - c), (a + c, z1), (b - c, z1), (b, z1 - c), (b, z0)]
    for (xa, za), (xb, zb) in zip(poly, poly[1:] + poly[:1]): k.face([(xb, .5, zb), (xa, .5, za), (xa, h, za), (xb, h, zb)][::-1], "concrete")
    k.face(up([(p[0], h, p[1]) for p in poly]), "concrete", split=False)
    if h > 3: k.box((x, h + .05, (z0 + z1) / 2), (w - .3, .12, z1 - z0 - .25), "iron", .02, sides="xXYzZ")
    elif k.d == 0:   # broken off: lumps of it on its top, two of its irons bent out
        stones(k, random.Random(int(x) + 3), 7, a + .2, b - .2, z0 + .2, z1 - .2, h, .14, .3, "concrete")
        for s in (-1, 1): k.bar((x + s * w * .22, h - .1, z0 + .5), (x + s * w * .34, h + .42, z0 + .62), .05, .05, "rust")
    if h >= 2 and not burnt: k.box((x, min(2.55, h - .35), z1 + .02), (w - 2 * c, .36, .05), "bone", .01, sides="xXyYZ")


G0, G1 = -1.95, 2.95       # the hurt hangar's split in the middle wall, along z: between the prop's two feet


def land(k, xs, zs, H, layer, floor_=None):
    """Heaped earth as a height field H(x, z), smooth; squares that lie under floor_ are left out."""
    P = [[V((x, H(x, z), z)) for z in zs] for x in xs]; e = .12; nr = lambda x, z: V((H(x - e, z) - H(x + e, z), 2 * e, H(x, z - e) - H(x, z + e))).normalized()
    for i in range(len(xs) - 1):
        for j in range(len(zs) - 1):
            q = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
            if floor_ is not None and max(P[a][b].y for a, b in q) < floor_: continue
            for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3])) if k.d < 2 else (q,): k.face([P[a][b] for a, b in t], layer, 0, normals=[nr(xs[a], zs[b]) for a, b in t], split=False)


def skin(k, G, layer):
    """A smooth earth surface through a grid of points, its outside up."""
    n, m = len(G), len(G[0])
    def nr(i, j): v = (G[min(i + 1, n - 1)][j] - G[max(i - 1, 0)][j]).cross(G[i][min(j + 1, m - 1)] - G[i][max(j - 1, 0)]); return (v if v.y > 0 else -v).normalized()
    for i in range(n - 1):
        for j in range(m - 1):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3])): p = [G[a][b] for a, b in t]; c = (p[1] - p[0]).cross(p[2] - p[0]); t = t if c.y >= 0 else t[::-1]; k.face([G[a][b] for a, b in t], layer, 0, normals=[nr(a, b) for a, b in t], split=False)


def spill(k, r, top, caps):
    """The middle wall's plates torn out on the bay's side: its earth slumped from the plates that still stand down and out over the floor in one slope, the raw cut at each end."""
    zc, hl = (G0 + G1) / 2, (G1 - G0) / 2 - .55; rough = lambda x, z: .07 * math.sin(x * 3.1 + z * 2.3) + .05 * math.sin(z * 5.3 - x * 1.7)
    def H(x, z):
        out = max(0.0, x - MID); d = math.hypot(out, max(0.0, abs(z - zc) - hl)); y = 2.25 - d * .80 + rough(x, z) + max(0.0, MID - x) * .76
        return max(y, DECK - .12)
    was, k.soot = k.soot, .3; zs = [G0 + (G1 - G0) * i / near(k, 7, 2, 1) for i in range(near(k, 7, 2, 1) + 1)]; land(k, near(k, (-MID, -.27, .27, MID), (-MID, 0, MID), (-MID, MID)), zs, H, "earth")
    land(k, near(k, [MID + i * .46 for i in range(8)], [MID, 2.0, 3.6], [MID, 3.4]), near(k, [G0 - 2.3, G0 - 1.5, G0 - .7], [G0 - 1.8], []) + zs + near(k, [G1 + .7, G1 + 1.5, G1 + 2.3], [G1 + 1.8], []), H, "earth", DECK)
    k.soot = .5
    for z, f, h in ((G0, 1, caps[0]), (G1, -1, caps[1])):
        q = [V((-MID, H(-MID, z), z)), V((0, H(0, z), z)), V((MID, H(MID, z), z)), V((MID, top(z) - .01, z)), V((0, h, z)), V((-MID, top(z) - .01, z))]; n = (q[1] - q[0]).cross(q[3] - q[0]); k.face(q if n.z * f > 0 else q[::-1], "earth", split=False)
        for i in range(5 if k.d == 0 else 0): x_, z_ = r.uniform(MID + .1, MID + 1.2), z + f * r.uniform(-.5, .6); stones(k, r, 1, x_, x_, z_, z_, H(x_, z_) - .03, .12, .28, "earth")
    k.soot = .6; k.face([(-MID + .03, H(-MID, G0) - .2, G0), (-MID + .03, H(-MID, G1) - .2, G1), (-MID + .03, top(G1), G1), (-MID + .03, top(G0), G0)][::-1], "rust", split=False)   # the inside of the plates that stand
    if k.d < 2:
        k.soot = .4; s = math.degrees(math.atan(.80)); m = at(2.25, H(2.25, .9) + .10, .9) @ rot("Z", -s) @ rot("Y", 16); k.box((0, 0, 0), (1.9, .05, 1.5), "plate", .01, m); k.soot = SACK   # a plate that slid down with it, and sacks
        for i, (x, z, y) in enumerate(((1.35, 2.3, 40), (2.7, -.9, -25), (3.3, 2.6, 70))): bag(k, at(x, H(x, z) - .03, z) @ rot("Z", -s * .8) @ rot("Y", y), 1.0, i)
    k.soot = was


def walls(k, r, hurt=False, burnt=None):
    """The three earth walls. burnt: f(z), how black they are along their length."""
    top = wall_top; a0 = BACK - .3
    was = k.cell; k.cell = 2.2 if k.d == 0 else was
    for x, f in ((-MID, -1), (MID, 1), (-SIDE, 1), (SIDE, -1), (-HW + .02, -1), (HW - .02, 1)):
        for a, b in ((a0, G0), (G1, WALL1)) if hurt and x == MID else ((a0, WALL1),): crib(k, x, f, a, b, top, 1.0 if hurt else 0.0, soot=burnt)
    k.cell = was
    for x0, x1 in ((-MID, MID), (-HW, -SIDE), (SIDE, HW)):
        xb = x0 + .33 if x0 + x1 > -1 else x1 - .33
        if hurt and x0 == -MID:
            _, h0 = earth_top(k, x0, x1, a0, G0, top); h1, _ = earth_top(k, x0, x1, G1, WALL1, top); spill(k, r, top, (h0, h1))
            for a, b in ((a0 + .3, G0 - .3), (G1 + .3, WALL1 - .05)): bag_row(k, r, xb, a, b, top)
        else: earth_top(k, x0, x1, a0, WALL1, top, burnt); bag_row(k, r, xb, a0 + .3, WALL1 - .05, top, burnt=bool(burnt))
    for x, w in ((0, 1.9), (-14.4, 1.2), (14.4, 1.2)): sooted(k, burnt, WALL1); butt(k, x, w, burnt=bool(burnt))
    if burnt: k.soot = 1.0; k.box((0, 1.45, WALL1 + .95), (.46, .56, .08), "rust", .01, sides="xXyYZ")   # the fire valve's panel: its paint is gone
    else: bw.valve(k, at(0, 0, WALL1 + .9), 0, 1.45)


HOPPERS = tuple(b + s * 4.3 for b, s in zip(BAYS, (-1, 1)))   # the coal hoppers' middles along x, and the bins' under them
HOLE = (.5, 3.12, 3.92)                                       # each one's way through the back wall: half its width, its sill, its head
TIP = 3.95                                                    # the planks the carriers tip from, behind the hoppers
STAIR = 5.2                                                   # the flight's length along the bank


def bank_y(x, z):
    """The rear bank's height at z, as bank() lays it."""
    P = ((-10.95, 1.5), (-10.35, 2.55), (-9.75, 3.75), (-9.0, 4.35))
    for (a, ya), (b, yb) in zip(P, P[1:]):
        if a <= z <= b: return ya + (yb - ya) * (z - a) / (b - a)
    return 0.0 if z < -10.95 else 4.35


def coal_way(k, x, s):
    """How coal comes in. A flight of timber steps along the bank's back to a landing of planks on posts, an iron hopper in the crest before it, an iron-framed hole through the back
    wall with its flap hung open, and the chute from the hole's sill down to the bin."""
    w, sill, head = HOLE; was = k.soot
    # the hopper: four plates round a floor that falls to a dark throat
    k.soot = max(was, .25)
    for e in (-1, 1): web(k, x + e * .74, [(-10.20, 2.6), (-8.95, 4.1), (-8.95, 5.07), (-10.20, 5.07)], .06, "plate")
    for z, y0 in ((-10.20, 2.6), (-8.97, 4.5)): k.box((x, (y0 + 5.07) / 2, z), (1.54, 5.07 - y0, .06), "plate", 0)
    if k.d == 0: [k.box((x + e * .74, 5.07, -9.58), (.09, .05, 1.3), "iron", 0, sides="xXyYzZ") for e in (-1, 1)]; k.box((x, 5.07, -10.2), (1.57, .05, .09), "iron", 0, sides="xXyYzZ")
    k.soot = max(was, .6); k.face(up([(x - .72, 4.72, -10.17), (x - .72, 4.26, -9.2), (x + .72, 4.26, -9.2), (x + .72, 4.72, -10.17)]), "rust", split=False); k.soot = max(was, .95); k.face(up([(x - .72, 4.26, -9.2), (x - .72, 4.06, -9.0), (x + .72, 4.06, -9.0), (x + .72, 4.26, -9.2)]), "lumps", split=False); k.soot = was
    if k.d == 2: k.box((x, 2.3, -8.1), (1.0, 1.9, .5), "rust", 0, sides="xXZ"); k.box((x, TIP - .1, -10.9), (1.6, .2, 1.2), "timber", 0, sides="xXYz"); k.bar((x - s * .8, TIP, -11.3), (x - s * (.8 + STAIR), .1, -11.3), .5, .12, "timber", turn=True); return
    # the hole through the wall: its iron frame, the throat rising back into the dark, the flap
    if k.d == 0:
        for e in (-1, 1): k.box((x + e * (w + .06), (sill + head) / 2, BACK + .05), (.12, head - sill + .24, .14), "iron", .01)
        for y in (sill - .06, head + .06): k.box((x, y, BACK + .05), (2 * w, .12, .14), "iron", .01)
        k.rivets([V((x + e * (w + .06), y, BACK + .12)) for e in (-1, 1) for y in (sill + .1, (sill + head) / 2, head - .1)], (0, 0, 1), .025, "steel")
    k.soot = max(was, .9); zb = BACK - .42
    for e in (-1, 1): q = [V((x + e * w, sill, BACK)), V((x + e * w, sill + .5, zb)), V((x + e * w, head + .1, zb)), V((x + e * w, head, BACK))]; n = (q[1] - q[0]).cross(q[2] - q[0]); k.face(q if n.x * e < 0 else q[::-1], "iron", split=False)
    k.face([(x - w, sill, BACK), (x + w, sill, BACK), (x + w, sill + .5, zb), (x - w, sill + .5, zb)], "rust", split=False); k.face([(x - w, head, BACK), (x + w, head, BACK), (x + w, head + .1, zb), (x - w, head + .1, zb)][::-1], "iron", split=False); k.face([(x - w, sill + .4, zb), (x + w, sill + .4, zb), (x + w, head + .1, zb), (x - w, head + .1, zb)], "lumps", split=False); k.soot = max(was, .3)
    with k.under(at(x, head + .10, BACK + .14) @ rot("X", -62)): k.box((0, -.36, 0), (2 * w + .1, .72, .035), "plate", .006); k.box((0, -.62, .03), (.3, .04, .04), "steel", 0) if k.d == 0 else None
    # the chute: floor and two sides ending at the frame, its lip in the bin's mouth
    A, B = (BACK + .06, sill + .01), (BACK + .86, 1.52); d = V((0, B[1] - A[1], B[0] - A[0])).normalized(); side = .27
    k.face(up([(x - w, A[1], A[0]), (x - w, B[1], B[0]), (x + w, B[1], B[0]), (x + w, A[1], A[0])]), "rust", split=False); k.face(up([(x - w, A[1] - .04, A[0]), (x - w, B[1] - .04, B[0]), (x + w, B[1] - .04, B[0]), (x + w, A[1] - .04, A[0])])[::-1], "iron", split=False)
    k.box((x, B[1] - .02, B[0]), (2 * w + .08, .05, .05), "iron", 0)
    for e in (-1, 1): web(k, x + e * w, [(A[0], A[1] - .04), (B[0], B[1] - .04), (B[0] + .02, B[1] + side * .9), (A[0] + .26, A[1] + .34), (A[0], A[1] + .46)], .045, "rust", .5)
    if k.d == 0:
        for e in (-1, 1): k.bar((x + e * (w - .06), 1.75, BACK + .02), (x + e * (w - .06), 1.95, BACK + .55), .06, .06, "iron")
    # the carriers' way: the flight, the landing on its posts
    k.soot = max(was, .55); z0, z1 = -11.56, -10.28; xe = x - s * .80
    for i in range(near(k, 4, 1)): n = near(k, 4, 1); dz = (z1 - z0) / n; k.box((x, TIP - .04, z0 + dz * (i + .5)), (1.60, .08, dz - .02), "timber", 0, sides="xXyYzZ")
    for ex in (-.7, .7):
        k.box((x + ex, TIP / 2 - .05, -11.50), (.12, TIP - .1, .12), "timber", 0, sides="xXzZ", turn=True); k.box((x + ex, 3.2, -10.40), (.12, 1.4, .12), "timber", 0, sides="xXzZ", turn=True); k.box((x + ex, TIP - .13, (z0 + z1) / 2), (.10, .12, z1 - z0 - .06), "timber", 0, sides="xXyzZ", turn=True)
    ft = V((xe - s * STAIR, 0, 0)); hd = V((xe, TIP, 0)); n = 13
    for z in (-11.53, -11.13): k.bar(ft + V((s * .05, .02, z)), hd + V((0, -.14, z)), .05, .20, "timber", turn=True)
    for i in range(n if k.d == 0 else 0): t = (i + .6) / n; k.box((ft.x + (hd.x - ft.x) * t, TIP * t + .02, -11.33), (.30, .05, .46), "timber", 0, sides="xXyYz")
    if k.d == 0:   # a rail on the side that drops, and a stay under the flight's middle
        for t in (.12, .52): p = ft.lerp(hd, t); k.box((p.x, p.y + .45, -11.57), (.07, 1.1, .05), "timber", 0, sides="xXYzZ", turn=True)
        k.box((x - s * .72, TIP + .46, -11.55), (.07, 1.0, .05), "timber", 0, sides="xXYzZ", turn=True); k.box((x + s * .72, TIP + .46, -11.55), (.07, 1.0, .05), "timber", 0, sides="xXYzZ", turn=True)
        k.bar(ft.lerp(hd, .12) + V((0, .96, -11.57)), V((x - s * .72, TIP + .94, -11.57)), .05, .08, "timber", turn=True); k.bar((x - s * .72, TIP + .94, -11.57), (x + s * .76, TIP + .94, -11.57), .05, .08, "timber", turn=True); p = ft.lerp(hd, .55); k.box((p.x, p.y / 2 - .1, -11.33), (.10, p.y - .2, .34), "timber", 0, sides="xXzZ", turn=True)
    k.soot = was


def bank(k, r, share=1.0, burnt=False):
    """The rear bank: an iron revetment, raw earth over it, the poured back wall it leans on, sacks along its crest, the way the coal comes in."""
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
    back_wall(k, burnt)
    for x, s in zip(HOPPERS, (-1, 1)): coal_way(k, x, s)
    if k.d == 0:
        was, k.soot = k.soot, 1.0 if burnt else SACK
        for a, b in zip(RIBS, RIBS[1:]):
            x0, x1 = a + .44, b - .44
            for h in HOPPERS:
                if a < h < b: x1 = h - .84 if h < 0 else x1; x0 = h + .84 if h > 0 else x0
            n = max(1, round((x1 - x0) / .76))
            for i in range(n):
                x = x0 + (x1 - x0) * (i + .5) / n
                if burnt: k.lathe([(.30, 0), (.17, .09), (0, .13)], (x, 4.27, -9.16), (0, 1, 0), "lumps", 6) if i % 2 else None
                else: bag(k, at(x, 4.22 + .02 * math.sin(i * 2), -9.17) @ rot("Y", 90 + r.uniform(-7, 7)) @ rot("X", 3), 1.0, i)
        k.soot = was; stones(k, r, 18, -14.6, 14.6, -10.2, -9.9, 2.95, .12, .3, "earth")


def back_wall(k, burnt=False):
    """The poured wall the bank leans on, with its two holes for coal. burnt: black fans over the coal and the shells, where they burned."""
    w, sill, head = HOLE; X = SIDE + .2; was = k.soot
    if burnt and k.d < 2: k.soot = .6
    if k.d == 2: k.box((0, 2.3, (BACK - 9.0) / 2), (2 * X, 4.6, .4), "concrete", 0, sides="YZz"); return
    k.box((0, 2.3, (BACK - 9.0) / 2), (2 * X, 4.6, .4), "concrete", 0, sides="Y"); cuts = [-X] + [c for h in HOPPERS for c in (h - w, h + w)] + [X]
    q = lambda a, b, c, d: k.face([(a, c, BACK), (b, c, BACK), (b, d, BACK), (a, d, BACK)], "concrete")
    for i in range(0, 6, 2): q(cuts[i], cuts[i + 1], 0, 4.6)
    for i in (1, 3): q(cuts[i], cuts[i + 1], 0, sill); q(cuts[i], cuts[i + 1], head, 4.6)
    k.soot = was
    if not burnt: return
    ny = near(k, 6, 3)
    for x0, wide in [(h, 1.5) for h in HOPPERS] + [(b - s * 2.55, 1.15) for b, s in zip(BAYS, (-1, 1))]:   # thin sheets over the wall, their black drawn corner by corner
        f = lambda x, y: max(0.0, min(1.0, 1.75 - 1.35 * abs(x - x0) / (wide * (.62 + .22 * y)))); g = lambda x, y: .6 + .4 * f(x, y); span = wide * 1.9; m = near(k, 8, 4)
        for i in range(m):
            for j in range(ny):
                a, b, c, d = x0 - span + 2 * span * i / m, x0 - span + 2 * span * (i + 1) / m, DECK + 4.4 * j / ny, DECK + 4.4 * (j + 1) / ny
                if x0 in HOPPERS and not (b <= x0 - w or a >= x0 + w) and d > sill: continue
                k.soot = [g(a, c), g(b, c), g(b, d), g(a, d)]; k.face([(a, c, BACK + .012), (b, c, BACK + .012), (b, d, BACK + .012), (a, d, BACK + .012)], "concrete", split=False)
    k.soot = was


def low_roof(k, x0=-14.9, x1=14.9, z0=-9.35, z1=-2.7, soot=0.0):
    """The lower roof, stopped short round each hopper with an iron edge."""
    cut = [(max(x0, h - .82), min(x1, h + .82)) for h in HOPPERS if h + .82 > x0 and h - .82 < x1]; a = x0
    for c, d in cut:
        if c > a: roof_plate(k, a, c, z0, z1, low, soot=soot)
        roof_plate(k, c, d, -8.92, z1, low, soot=soot); k.box(((c + d) / 2, low(-8.92) + .03, -8.90), (d - c, .16, .06), "iron", 0, sides="yYzZ") if k.d < 2 else None; a = d
    if a < x1: roof_plate(k, a, x1, z0, z1, low, soot=soot)


def gutter(k):
    """The rain's way: a trough along the lower roof's back edge, broken at the hoppers, its pipes at the ends of its runs."""
    if k.d == 2: return
    y = low(-9.35) - .05; a = -14.8
    for h in HOPPERS + (None,): b = h - .86 if h is not None else 14.8; k.box(((a + b) / 2, y, -9.42), (b - a, .16, .16), "rust", .01); a = (h or 0) + .86
    for x in (-13.6, -5.0, 5.0, 13.6): k.cyl((x, y - .05, -9.45), (x, bank_y(x, -9.9) + .1, -9.9), .07, "rust", near(k, 7, 5), caps=False)


def shoes(k):
    """Where each rib goes into the bank: a poured block."""
    if k.d == 2: return
    for x in RIBS: k.box((x, 4.75, -9.35), (.72, 1.0, .9), "concrete", .04, sides="xXYzZ")


def floor(k, soot=0.0, burnt=False):
    """The bays' planks, dark under engines; a drain across the front; the white line each craft is backed along. burnt: black to the walls, the lines gone but for their outer ends."""
    for b in BAYS:
        a0, a1 = (-SIDE, -MID) if b < 0 else (MID, SIDE); o = lambda x, z: soot + .10 + .45 * math.exp(-(((x - b) / 2.0) ** 2 + ((z - 1.0) / 4.5) ** 2)) + .12 * math.exp(-((x - b) / 1.0) ** 2); sheet(k, a0, a1, BACK, HD, DECK, "plank", 0, 0, near(k, 8, 4, 1), near(k, 12, 5, 1), soot=(lambda x, z: 1.0 if z < 7 else .94) if burnt else o, turn=True)
        l0 = 8.2 if burnt else -6.6; sheet(k, b - .12, b + .12, l0, 11.0, bs.lift_of(k), "plankwhite", 0, 0, 1, near(k, 3, 1, 1), soot=lambda x, z: .9 if burnt else soot + .2, turn=True); sheet(k, b - 1.5, b + 1.5, NOSE - .15, NOSE + .15, bs.lift_of(k) + .002, "plankwhite", 0, 0, 1, 1, soot=lambda x, z: 1.0 if burnt else soot + .1, turn=True)
        if k.d == 0: sheet(k, a0, a1, 9.9, 10.3, DECK + .006, "grate", 0, 0, 6, 1); k.box(((a0 + a1) / 2, DECK + .01, 9.87), (a1 - a0, .05, .07), "iron", 0, sides="YzZ"); k.box(((a0 + a1) / 2, DECK + .01, 10.33), (a1 - a0, .05, .07), "iron", 0, sides="YzZ")
    k.box((0, DECK / 2, HD - .03), (2 * HW, DECK, .06), "iron", 0, sides="Z")
    for x in (-14.4, 0, 14.4): sheet(k, x - (.8 if x == 0 else .6), x + (.8 if x == 0 else .6), WALL1 + .8, HD, BED, "ballast")


# ---- what a craft eats: the same outlines, bands and sizes as the aircraft's own loads (tools/blender/air_drops.py, round_air_*), in this file's layers

def shell(k, x, y, z, s=1.0, n=8):
    """A 30 mm belt shell is too small to see: these are the racks' tins of them, and the rounds that stand in the open ones."""
    k.lathe([(.055 * s, 0), (.055 * s, .26 * s), (.035 * s, .34 * s), (0, .44 * s)], (x, y, z), (0, 1, 0), "brass", n)


def frame(o, x, z):
    """A frame at o with its x and z along the given ways."""
    x, z = V(x).normalized(), V(z).normalized(); y = z.cross(x); m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = o; return m


def sheetlet(k, pts, n, layer, t=.008):
    """A thin plate seen from both sides."""
    e = V(n) * t / 2; q = [V(p) for p in pts]; m = (q[1] - q[0]).cross(q[2] - q[0]); q = q if m.dot(V(n)) > 0 else q[::-1]; k.face([p + e for p in q], layer, 0, split=False); k.face([p - e for p in q[::-1]], layer, 0, split=False)


def box_tail(k, x0, x1, r0, r1, half, fins=True):
    """Four fins and the square box round their ends (under a frame whose z is the way it points)."""
    if k.d == 0 and fins:
        for i in range(4):
            t = math.pi / 4 + i * math.pi / 2; d = V((math.cos(t), math.sin(t), 0)); e = half * 1.39; P = lambda r, z: d * r + V((0, 0, z)); sheetlet(k, [P(r1, x1), P(r0, x0), P(e, x0), P(e, x1 - (x1 - x0) * .35)], (-d.y, d.x, 0), "iron")
    ln = (x1 - x0) * .42
    for i in range(4): t = i * math.pi / 2; d = V((math.cos(t), math.sin(t), 0)); s = V((-d.y, d.x, 0)); c = d * half; sheetlet(k, [c - s * half + V((0, 0, x0)), c + s * half + V((0, 0, x0)), c + s * half + V((0, 0, x0 + ln)), c - s * half + V((0, 0, x0 + ln))], d, "iron")


def turned(k, n, *parts):
    """Lathed lengths on one axis (z): (layer, [(radius, along) ...])."""
    for layer, prof in parts: k.lathe(prof, (0, 0, 0), (0, 0, 1), layer, n)


def along(k, c, axis):
    a = V(axis).normalized(); x = V((0, 1, 0)).cross(a); return k.under(frame(V(c), x, a))


def bomb(k, c, axis, fine=True):
    """The wing bomb, 1.15 m and .28 across: black, two steel hoops, an orange band behind its blunt nose, a brass fuze, a boxed tail."""
    with along(k, c, axis):
        z0, R = -.575, .130
        if k.d == 2: k.box((0, 0, .06), (.24, .24, 1.0), "iron", 0, sides="xXY"); return
        near_, n = k.d == 0 and fine, near(k, 11 if fine else 7, 12 if fine else 10); old, k.soot = k.soot, max(k.soot, .25)
        turned(k, n, ("iron", [(.045, z0 + .12), (.085, z0 + .30), (.118, z0 + .43), (R, z0 + .54), (R, z0 + .82)] if near_ else [(.045, z0 + .12), (R, z0 + .50), (R, z0 + .82)]), ("orange", [(R, z0 + .82), (R, z0 + .89)]), ("iron", [(R, z0 + .89), (.112, z0 + .98), (.07, z0 + 1.05), (.034, z0 + 1.078)] if near_ else [(R, z0 + .89), (.095, z0 + 1.01), (.03, z0 + 1.085)] if k.d == 0 or fine else [(R, z0 + .89), (.03, z0 + 1.1)]))
        if k.d == 0: turned(k, 7 if fine else 5, ("brass", [(.036, z0 + 1.07), (.034, z0 + 1.12), (0, z0 + 1.15)] if fine else [(.036, z0 + 1.07), (0, z0 + 1.15)]))
        if near_:
            for z in (.54, .70): turned(k, n, ("steel", [(R, z0 + z - .006), (R + .011, z0 + z + .022), (R, z0 + z + .050)]))
        box_tail(k, z0, z0 + .30, .03, .09, .118, fine); k.soot = old


def big_bomb(k, c, axis, fine=True):
    """The big bomb, 1.90 m and .40 across: the same family, three lugs, a solid steel point."""
    with along(k, c, axis):
        z0, R = -.95, .190
        if k.d == 2: k.box((0, 0, .1), (.36, .36, 1.6), "iron", 0, sides="xXY"); return
        n = near(k, 18 if fine else 11, 15 if fine else 12); old, k.soot = k.soot, max(k.soot, .25)
        turned(k, n, ("iron", [(.075, z0 + .18), (.130, z0 + .42), (.172, z0 + .62), (R, z0 + .78), (R, z0 + 1.28)]), ("orange", [(R, z0 + 1.28), (R, z0 + 1.38)]), ("iron", [(R, z0 + 1.38), (.178, z0 + 1.50), (.145, z0 + 1.61), (.088, z0 + 1.705)]), ("steel", [(.090, z0 + 1.70), (.062, z0 + 1.82), (.030, z0 + 1.885), (0, z0 + 1.90)]))
        if k.d == 0 and fine:
            for z in (.80, 1.12): turned(k, n, ("steel", [(R, z0 + z - .004), (R + .012, z0 + z + .006), (R + .012, z0 + z + .054), (R, z0 + z + .064)]))
            for z in (-.28, 0, .28): k.box((0, R + .012, z), (.018, .03, .07), "steel", 0, sides="xXYzZ")
        box_tail(k, z0, z0 + .46, .055, .14, .185); k.soot = old


def fire_bomb(k, c, axis, fine=True):
    """The fire bomb: a thin sheet drum of tar, 1.25 m and .40 across, rolled swages, two black straps, a brass igniter at each flat end."""
    with along(k, c, axis):
        R, h = .190, .60
        if k.d == 2: k.box((0, 0, 0), (.36, .36, 1.2), "belt", 0, sides="xXY"); return
        n = near(k, 18 if fine else 9, 12); old, k.soot = k.soot, .12; k.lathe([(0, -h), (R * .9, -h), (R, -h - .016), (R, h + .016), (R * .9, h), (0, h)] if k.d == 0 else [(0, -h), (R, -h), (R, h), (0, h)], (0, 0, 0), (0, 0, 1), "belt", n)
        if k.d == 0:
            k.soot = .3
            for z in (-.17, .17) if fine else (): turned(k, n, ("iron", [(R, z - .024), (R + .010, z - .02), (R + .010, z + .02), (R, z + .024)]))
            for s in (-1, 1) if fine else (1,): k.lathe([(.042, 0), (.040, .03), (.022, .036), (0, .052)], (.05, .05, s * h), (0, 0, s), "brass", 8)
        k.soot = old


def smoke_tin(k, c, axis, fine=True):
    """The smoke tin: a ribbed can, .76 m and .26 across, a white band round its middle."""
    with along(k, c, axis):
        R, h = .126, .38
        if k.d == 2: k.box((0, 0, 0), (.24, .24, .76), "iron", 0, sides="xXY"); return
        n = near(k, 14 if fine else 8, 12); old, k.soot = k.soot, max(k.soot, .2)
        for s in (-1, 1): k.lathe([(0, h - .01), (R * .84, h - .01), (R * .94, h), (R * .96, h - .09), (R, h - .10), (R * .96, .20), (R, .12), (R, .09)] if k.d == 0 and fine else [(0, h), (R, h), (R, .09)], (0, 0, 0), (0, 0, s), "iron", n)
        turned(k, n, ("bone", [(R, -.09), (R, .09)])); k.soot = old


def basket(k, c, axis, fine=True):
    """Four small bombs in a wire basket, .66 by .27 m."""
    with along(k, c, axis):
        x, z = .125, .33
        if k.d == 2 or k.d and not fine: k.box((0, 0, 0), (.25, .25, .66), "grate", 0, sides="xXyYzZ"); return
        for a in (-x, x):
            for b in (-x, x): k.box((a, b, 0), (.02, .02, 2 * z), "steel", 0, sides="xXyY")
        bars = near(k, 5 if fine else 3, 2)
        for i in range(bars):
            q = -z + 2 * z * i / (bars - 1)
            for a in (-x, x): k.box((a, 0, q), (.012, 2 * x, .014), "steel", 0, sides="xXzZ"); k.box((0, a, q), (2 * x, .012, .014), "steel", 0, sides="yYzZ")
        for i, (a, b, q) in enumerate(((.056, -.055, .165), (-.056, .048, .165), (.056, .048, -.155), (-.056, -.055, -.155))):
            if k.d: k.box((a, b, q), (.09, .09, .2), "iron", 0); continue
            k.lathe([(.022, -.05), (.045, 0), (.045, .06), (.02, .108), (0, .13)], (a, b, q), (0, 0, 1), "iron", 6); k.lathe([(.048, .0), (.048, .03)], (a, b, q), (0, 0, 1), "orange", 6)


def rocket(k, c, axis, fine=True):
    """The air rocket, 1.30 m and .11 across: a black tube, one white band, a steel nose with one orange ring, four fins sprung out."""
    with along(k, c, axis):
        z0, R = -.65, .055
        if k.d == 2: k.box((0, 0, 0), (.11, .11, 1.3), "iron", 0, sides="xXY"); return
        n = near(k, 10 if fine else 6, 9 if fine else 5); old, k.soot = k.soot, max(k.soot, .25)
        if fine: turned(k, n, ("iron", [(0, z0 + .02), (.046, z0), (R, z0 + .10), (R, z0 + .74)]), ("bone", [(R, z0 + .74), (R, z0 + .80)]), ("iron", [(R, z0 + .80), (R, z0 + .98)]), ("steel", [(R, z0 + .98), (.055, z0 + 1.035)]), ("orange", [(.054, z0 + 1.035), (.052, z0 + 1.10)]), ("steel", [(.052, z0 + 1.10), (.040, z0 + 1.22), (.020, z0 + 1.295), (0, z0 + 1.30)]))
        else: turned(k, n, ("iron", [(0, z0), (R, z0), (R, z0 + .98)]), ("bone", [(R + .002, z0 + .74), (R + .002, z0 + .80)]), ("orange", [(R, z0 + .98), (.052, z0 + 1.08)]), ("steel", [(.052, z0 + 1.08), (0, z0 + 1.30)]))
        if k.d == 0:
            for i in range(4): t = math.pi / 4 + i * math.pi / 2; d = V((math.cos(t), math.sin(t), 0)); P = lambda r, z: d * r + V((0, 0, z0 + z)); sheetlet(k, [P(.050, .20), P(.044, .02), P(.150, -.02), P(.155, .06)], (-d.y, d.x, 0), "steel", .006)
        k.soot = old


def belt_tray(k, c, yaw=0.0, steps=None):
    """The cannon's load: 30 mm rounds linked and folded to and fro in a flat black tray, .92 by .40 m, an orange mark on its side. steps (from, to): the rounds go with Full."""
    with k.under(at(*c) @ rot("Y", yaw)):
        if k.d == 2: k.box((0, .06, 0), (.41, .11, .93), "plate", 0, sides="xXzZ")
        else: k.box((0, .005, 0), (.40, .012, .92), "plate", 0, sides="Y")
        for s in (-1, 1) if k.d < 2 else (): k.box((s * .20, .06, 0), (.012, .11, .93), "plate", 0, sides="xXYzZ"); k.box((0, .06, s * .46), (.40, .11, .012), "plate", 0, sides="xXYzZ")
        if k.d == 0: k.box((.208, .06, 0), (.004, .06, .20), "orange", 0, sides="X"); [k.box((0, .10, s * .485), (.14, .014, .02), "steel", 0, sides="xXyYzZ") for s in (-1, 1)]
        k.moving(STACK) if steps is None else None
        if k.d:
            if steps: k.step = sum(steps) / 2
            k.box((-.03, .06, 0), (.30, .09, .86), "brass", 0, sides="Y"); k.box((.14, .055, 0), (.07, .05, .86), "steel", 0, sides="XY") if k.d == 1 else None; return
        all_ = [(-.41 + .051 * i, .033, i % 2) for i in range(17)] + [(-.385 + .051 * i, .076, (i + 1) % 2) for i in range(14)]
        for i, (z, y, f) in enumerate(all_):
            if steps: k.step = steps[0] + (steps[1] - steps[0]) * (i + .5) / len(all_)
            s = 1 if f else -1; k.lathe([(0, 0), (.021, 0), (.021, .165)], (-s * .14, y, z), (s, 0, 0), "brass", 5); k.lathe([(.0165, .165), (0, .29)], (-s * .14, y, z), (s, 0, 0), "steel", 5)


def heap(k, w, d, h, seed, n=0):
    """Coal tipped in a bin, w by d: a heap whose outline is broken by its lumps, loose ones lying on it."""
    r = random.Random(seed); nr, na = near(k, 5, 3, 2), near(k, 16, 10, 7); R = [[(i / nr) * (1 + (r.uniform(-.10, .10) if 0 < i < nr else 0)) for _ in range(na)] for i in range(nr + 1)]
    P = lambda i, j: V((w / 2 * max(-1, min(1, 1.22 * math.cos(6.2832 * j / na))) * R[i][j % na], max(0.0, h * (1 - (i / nr) ** 1.5 * .82) + rough[i][j % na]), d / 2 * max(-1, min(1, 1.22 * math.sin(6.2832 * j / na))) * R[i][j % na]))
    rough = [[r.uniform(-.07, .07) * (k.d < 2) for _ in range(na)] for _ in range(nr + 1)]; rough[0] = [0.0] * na
    for i in range(nr):
        for j in range(na):
            q = [P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j)]
            if i == 0: k.face(up([q[0], q[2], q[3]]), "lumps", 0, split=False)
            else: k.face(up(q[:3]), "lumps", 0, split=False); k.face(up([q[0], q[2], q[3]]), "lumps", 0, split=False)
    for _ in range(n if k.d == 0 else 0): a, f = r.uniform(0, 6.28), r.uniform(.15, .85); x, z = w / 2 * f * math.cos(a), d / 2 * f * math.sin(a); stones(k, r, 1, x, x, z, z, h * (1 - f ** 1.5 * .82) - .02, .08, .17, "lumps")


def coal_bin(k, x, z, w=2.5, d=1.15):
    """Three plated sides and a heap that sinks as it is used, fed down the chute from the bank's hopper (coal_way); what missed it lies on the floor."""
    y = DECK
    for s in (-1, 1): k.box((x + s * w / 2, y + .62, z), (.08, 1.24, d), "plate", 0, sides="xXYzZ")
    k.box((x, y + .28, z + d / 2), (w, .56, .08), "plate", 0, sides="xXYzZ"); k.box((x, y + .58, z + d / 2), (w + .1, .07, .14), "iron", .01)
    if k.d == 0: r = random.Random(int(x * 10)); k.soot = .75; stones(k, r, 16, x - w * .45, x + w * .45, z + d / 2 + .1, z + d / 2 + .75, y, .05, .13, "lumps"); k.soot = 0
    k.moving(HEAP, (x, y, z)); k.soot = .75
    with k.under(at(x, y, z)): heap(k, w - .1, d - .08, 1.12, 5, 12)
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
    """Twelve rockets lying along the back wall, three deep on four shelves."""
    for s in (-1, 1):
        for e in (-.34, .34): k.box((x + s * .42, DECK + .72, z + e), (.07, 1.44, .07), "iron", 0, sides="xXYzZ")
        for y in (.14, .48, .82, 1.16) if k.d < 2 else (): k.box((x + s * .42, DECK + y, z), (.07, .05, .74), "iron", 0, sides="xXYzZ")
    k.moving(STACK); t = 0
    for j in range(4):
        for i in range(3):
            k.step = (t + .5) / 12; t += 1
            if k.d == 2: k.box((x, DECK + .24 + j * .34, z), (1.3, .12, .62), "iron", 0, sides="YZ") if i == 0 else None; continue
            rocket(k, (x, DECK + .24 + j * .34, z + (i - 1) * .24), (1, 0, 0), False)
    k.still()


def bomb_rack(k, x, s, z0=-8.35):
    """Against the middle wall: a deep iron cradle in three bays. Two of bombs, a dozen in three rows; one of everything else that hangs under a wing: drums of fire, smoke tins,
    baskets. The one big bomb lies on its own timbers in front of it."""
    bays = (z0, z0 + 1.28, z0 + 2.56, z0 + 4.0); rows = (.14, .62, 1.10)
    with k.under(at(x, 0, 0)):
        for z in bays:
            for e in (.12, .86): k.box((s * e, DECK + .74, z), (.07, 1.48, .08), "iron", 0, sides="xXYzZ")
        for y in rows:
            for e in (.15, .80): k.box((s * e, DECK + y, (bays[0] + bays[-1]) / 2), (.07, .06, bays[-1] - bays[0]), "iron", 0, sides="xXYzZ" if k.d < 2 else "xXY")
            if k.d == 0: [k.box((s * .49, DECK + y, z), (.70, .05, .06), "iron", 0, sides="YzZ") for z in bays]
        k.moving(STACK); t = 0
        for j, y in enumerate(rows):
            for c in range(2):
                z = (bays[c] + bays[c + 1]) / 2
                if k.d == 2: k.step = (t + 1) / 20; t += 2; k.box((s * .49, DECK + y + .15, z), (.58, .24, 1.1), "iron", 0, sides="xXY"); continue
                for e in (.31, .65): k.step = (t + .5) / 19; t += 1; bomb(k, (s * e, DECK + y + .17, z), (0, 0, 1), False)
        z = (bays[2] + bays[3]) / 2
        for j, (f, rad, place) in enumerate(((fire_bomb, .20, ((.27, z), (.69, z))), (smoke_tin, .13, ((.31, z - .30), (.65, z - .20))), (basket, .135, ((.31, z - .25), (.65, z + .05))))):
            if k.d == 2: k.step = (t + 1) / 20; t += 2; k.box((s * .48, DECK + rows[j] + .18, z), (.66, .3, 1.2), "steel", 0, sides="xXY"); continue
            for e, q in place: k.step = (t + .5) / 19; t += 1; f(k, (s * e, DECK + rows[j] + .03 + rad, q), (0, 0, 1), False)
        zb = bays[-1] + 1.2; k.step = .99; big_bomb(k, (s * .34, DECK + .42, zb), (0, 0, 1), False); k.still()
        for z in (zb - .42, zb + .42):
            k.box((s * .34, DECK + .10, z), (.60, .2, .16), "timber", .01, sides="xXYzZ")
            if k.d == 0: [k.box((s * .34 + e * .17, DECK + .24, z), (.10, .10, .14), "timber", 0, sides="xXYzZ") for e in (-1, 1)]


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
        for z in (1.3, 1.75): k.bar((-s * .50, DECK, z), (-s * .10, DECK + 3.7, z), .05, .06, "timber", turn=True)
        for i in range(9): t = (i + .7) / 9.6; k.bar((-s * (.50 - .40 * t), DECK + 3.7 * t, 1.3), (-s * (.50 - .40 * t), DECK + 3.7 * t, 1.75), .035, .035, "timber", turn=True)
        k.lathe([(.30, -.12), (.30, -.10), (.2, -.09), (.2, .09), (.30, .10), (.30, .12), (0, .12)], (-s * .28, DECK + 1.2, 3.2), (-s, 0, 0), "iron", 14); k.lathe([(.27, -.085), (.29, 0), (.27, .085)], (-s * .28, DECK + 1.2, 3.2), (-s, 0, 0), "belt", 14)


def stores(k):
    for b, s in zip(BAYS, (-1, 1)):
        coal_bin(k, b + s * 4.3, BACK + .62); shell_rack(k, b - s * 2.55, BACK + .40); rocket_rack(k, b - s * 4.65, BACK + .48); bomb_rack(k, s * MID, s); bench(k, s * SIDE, s)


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
    low_roof(k); upper_roof(k); roof_marks(k); front_edge(k); stores(k); vents(k); lamps_in(k); gutter(k)


def hangar_stage_1(k):
    """Footings and first plates: the pad levelled and stoned, the walls' first cribs half full, the bank begun, ribs lying ready, the back wall's boards up."""
    r = random.Random(72); sheet(k, -HW, HW, BACK, HD, BED, "ballast", 0, 0, near(k, 10, 5, 1), near(k, 8, 4, 1), soot=lambda x, z: .05 + .08 * (int(x * .7 + z * .4) % 2)); bank(k, r, .42)
    k.box((0, .91, (BACK - 9.05) / 2), (2 * HW, 1.83, .46), "earth", 0, sides="xXYZ")
    top = lambda z: 1.25 if z < 2.4 else .62
    for x, f in ((-MID, -1), (MID, 1), (-SIDE, 1), (SIDE, -1), (-HW + .02, -1), (HW - .02, 1)): crib(k, x, f, BACK, 8.45, top, cope=False)
    for x0, x1 in ((-MID, MID), (-HW, -SIDE), (SIDE, HW)): earth_top(k, x0, x1, BACK, 8.45, lambda z: top(z) - .25); k.box(((x0 + x1) / 2, .3, 8.9), (x1 - x0 + .1, .62, .9), "concrete", .04, sides="xXYzZ")
    if k.d < 2:
        for i, x in enumerate((-9.6, -8.9, -8.2)):   # the ribs, lying one on the next
            with k.under(at(x, .42 + .30 * i, 1.0) @ rot("Z", 90) @ at(0, -line(0), 0) @ rot("X", 0)): k.bar((0, line(-6.5), -6.5), (0, line(6.5), 6.5), .30, DEEP, "iron");
        for x, z, a in ((6.0, -2.5, 2.0), (10.4, 3.2, 1.5), (4.2, 5.4, 1.2)): k.lathe([(a, 0), (a * .62, a * .36), (a * .22, a * .58), (0, a * .62)], (x, BED - .04, z), (0, 1, 0), "earth", near(k, 14, 9, 6)); stones(k, r, near(k, 16, 0, 0), x - a * 1.4, x + a * 1.4, z - a * 1.4, z + a * 1.4, BED, .1, .25, "earth")
        for i in range(near(k, 6, 2)): bs.stack_of(k, 7.4 + (i % 2) * 3.4, -6.6 + (i // 2) * 1.5, 8, 2 * i) if i < 2 else None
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
    low_roof(k, -14.9, -2.6); roof_plate(k, -2.5, 4.7, -9.35, -6.0, low)
    with k.under(at(7.6, .18 + .17, 3.4) @ rot("Y", 90) @ rot("Z", 90) @ rot("X", 12.4) @ at(0, -line(-1.0), 1.0)): rib(k, 0, -6.4, 4.3) if k.d < 2 else None   # the last rib, on the ground yet
    sheet(k, -SIDE, -6.0, 2.0, HD, DECK, "plank", 0, 0, near(k, 4, 2, 1), near(k, 4, 2, 1), soot=lambda x, z: .08, turn=True)
    if k.d < 2:
        k.soot = .6
        for i in range(near(k, 7, 4)):   # the staging
            x = -12.6 + i * 25.2 / (near(k, 7, 4) - 1)
            if abs(x) < 1.0: continue
            for z in (-.5, 1.5): k.box((x, 2.75, z), (.12, 5.4, .12), "timber", 0, sides="xXzZ", turn=True)
            for y in (2.2, 4.4): k.box((x, y, .5), (.08, .12, 2.3), "timber", 0)
            if k.d == 0: k.bar((x, .3, -.5), (x, 4.4, 1.5), .06, .08, "timber", turn=True)
        for s in (-1, 1):
            for z in (-.3, .15, .9, 1.3): k.box((s * 7.0, 4.50, z), (11.6, .05, .38), "timber", .005)
            for z in (-.5, 1.5): k.box((s * 7.0, 2.2, z), (11.4, .12, .06), "timber", 0)
        k.soot = 0
        for i in range(near(k, 7, 2)): k.box((0, 0, 0), (2.4, .04 if k.d == 0 else .14, 3.2), "plate", 0, at(5.6, .14 + i * (.055 if k.d == 0 else .18), 7.2) @ rot("Y", (i * 13 % 7) - 3), wear=.5)
        bs.stack_of(k, 11.0, 8.2, 10, 86)


def swung(rib_x, drops):
    """The turn a rib's broken front part has made (rib's drop), for what is still fixed to it."""
    if rib_x not in drops: return Matrix.Identity(4)
    z, deg = drops[rib_x]; return at(0, line(z), z) @ rot("X", deg) @ at(0, -line(z), -z)


def sagged(k, r, share, soot, z0, z1, y, drops=None, marks=False):
    """A roof slope with plates gone and others hanging. Every plate is fixed to one rib along one edge and reaches halfway to the next: it stays on it, bends down round that rib's
    flange and hangs there, or is gone. Past the break (drops: {rib x: (z, degrees)}) a plate goes down with its own rib, so no rib passes through one."""
    drops = drops or {}; brk = next(iter(drops.values()))[0] if drops else None; rows = ((z0, brk), (brk, z1)) if brk else ((z0, z1),); u = V((0, .2206, 1)).normalized()
    for i, R in enumerate(RIBS):
        for side in (-1, 1):
            if i in (0, 6) and side == (1 if i == 6 else -1): continue
            a, b = (-14.9, -12.0) if i == 0 else (12.0, 14.9) if i == 6 else (R - 2.4, R) if side < 0 else (R, R + 2.4)
            for j, (c, d) in enumerate(rows):
                t, ang, dark, scaled = r.random(), r.uniform(58, 84), r.uniform(.75, 1.0), r.random() < .35
                hop = y is low and any(a < h + .82 and b > h - .82 for h in HOPPERS); c = -8.92 if hop else c; fixed = i in (0, 6) or hop
                if t > share + .24 or fixed and t > share + .10: continue
                with k.under(swung(R, drops) if j else Matrix.Identity(4)):
                    top, dark = ("rust" if soot >= 1 and scaled else "plate"), (.86 if scaled else 1.0) if soot >= 1 else dark
                    if t <= share or fixed or k.d == 2:
                        roof_plate(k, a, b, c, d, y, top, soot=soot * dark)
                        for x0, x1, m0, m1, layer in ((-7.626, -6.126, -2.8, 3.6, "bone"), (6.126, 7.626, -2.8, 3.6, "bone"), (8.418, 9.918, -2.8, 3.6, "bone"), (-1.02, 1.02, -1.4, 2.2, "orange")) if marks else ():
                            if min(x1, b) - max(x0, a) > .05 and min(m1, d) - max(m0, c) > .05: mark(k, max(x0, a), min(x1, b), max(m0, c), min(m1, d), y, layer, .35)
                        continue
                    c, d = (max(c, .95), d) if j else (c, min(d, .2)); e = R + side * .18; y0 = y(c) - (0 if y is high else .02)
                    with k.under(at(e, y0, c) @ Matrix.Rotation(math.radians(-side * ang), 4, u) @ at(-e, -y0, -c)): roof_plate(k, e if side > 0 else a, b if side > 0 else e, c + .1, d - .1, y, top, soot=soot * dark)


def crumpled(k, r, x, z, w, d, yaw, y=DECK, layer="plate"):
    """A fallen roof sheet: most of it flat on the deck, one corner or side turned up where it struck, a buckle across it."""
    nx, nz = near(k, 5, 2, 1), near(k, 4, 2, 1); a, up_, b, ph = r.uniform(0, 6.28), r.uniform(.22, .55), r.uniform(.02, .06), r.uniform(0, 3)
    if k.d == 2: up_ = b = 0.0
    H = lambda u, v: up_ * max(0.0, (u * math.cos(a) + v * math.sin(a)) - .25) ** 1.7 + b * max(0.0, math.sin(2.2 * u - 1.4 * v + ph)) ** 3; m = at(x, y + .012, z) @ rot("Y", yaw); P = lambda i, j, e: m @ V((w * (i / nx - .5), H(2 * i / nx - 1, 2 * j / nz - 1) + e, d * (j / nz - .5)))
    for i in range(nx):
        for j in range(nz):
            c = ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)); uv = [(w * a_ / nx + x, d * b_ / nz + z) for a_, b_ in c]
            for t3 in ((0, 1, 2), (0, 2, 3)):
                k.face([P(*c[q], .035) for q in t3], layer, .2, uv=[uv[q] for q in t3], split=False)
                if k.d < 2 and max(P(*c[q], 0).y for q in t3) > y + .05: k.face([P(*c[q], 0) for q in t3[::-1]], "sheet" if k.d == 0 else "iron", 0, uv=[uv[q] for q in t3[::-1]], split=False)
    if k.d < 2:
        for i in range(nx):
            for j, o in ((0, 1), (nz, -1)): q = [P(i, j, 0), P(i, j, .035), P(i + 1, j, .035), P(i + 1, j, 0)]; k.face(q if o > 0 else q[::-1], "iron", .4, split=False)
        for j in range(nz):
            for i, o in ((0, -1), (nx, 1)): q = [P(i, j, 0), P(i, j, .035), P(i, j + 1, .035), P(i, j + 1, 0)]; k.face(q if o > 0 else q[::-1], "iron", .4, split=False)


def hangar_hurt(k):
    """Half gone: one rib broken and its end hanging, plates off or dangling from their ribs, the middle wall split and slumped into the second bay, black round the holes."""
    r = random.Random(74); floor(k, .18); bank(k, r); walls(k, r, True); shoes(k); beam(k); drops = {4.8: (1.3, 34)}
    for x in RIBS: rib(k, x, drop=drops.get(x) if k.d < 2 else None)
    for x in (-14.4, 0, 14.4): prop(k, x)
    low_roof(k, soot=.3); gutter(k); q = random.Random(12); sagged(k, q, .62, .5, -3.6, 4.5, high, drops, True); stores(k); vents(k); lamps_in(k)
    front_edge(k, -14.9, 2.4)
    with k.under(at(2.4, high(4.5), 4.5) @ rot("Z", -38) @ at(-2.4, -high(4.5), -4.5)): front_edge(k, 2.4, 7.4)
    for i, (x, z, a) in enumerate(((3.5, 5.9, 20), (12.7, -1.9, -35), (2.9, -3.0, 62), (-2.6, 6.2, 15))[:near(k, 4, 1, 0)]): crumpled(k, r, x, z, 2.3, 2.9, a)
    stones(k, r, near(k, 16, 8, 0), 1.2, 6.0, -3.5, 6.5, DECK, .08, .3, "earth")


def hangar_burnt(k):
    """Burnt out but standing: black from the stores forward, most of the roof dropped, the ribs bowed, the coal a heap of ash, the sacks burst into black ridges, what was painted gone."""
    r = random.Random(75); floor(k, burnt=True); k.soot = .98; bank(k, r, burnt=True); walls(k, r, burnt=lambda z: 1.0 - .0025 * max(0.0, z - 2.0)); k.soot = 1.0; shoes(k); beam(k); drops = {x: (BEAM + .4, 7 + 13 * (i % 3)) for i, x in enumerate(RIBS)}
    for x in RIBS: k.soot = .95; rib(k, x, drop=drops[x])
    k.soot = 1.0
    for x in (-14.4, 0, 14.4): prop(k, x)
    q = random.Random(8); sagged(k, q, .48, 1.0, -9.35, -2.7, low); sagged(k, q, .16, 1.0, -3.6, 4.5, high, drops); k.soot = 1.0
    for b, s in zip(BAYS, (-1, 1)):
        h = b + s * 4.3
        for t in (-1, 1): k.box((h + t * 1.25, DECK + .60, BACK + .62), (.08, 1.24, 1.15), "plate", .01, at(h + t * 1.25, DECK, 0) @ rot("Z", -t * 5) @ at(-h - t * 1.25, -DECK, 0), sides="xXYzZ")
        with k.under(at(h, DECK, BACK + .75)): heap(k, 2.9, 2.1, .42, 9, 10)                                                  # burned coal
        for e in (-1, 1): k.box((b - s * 2.55 + e * 1.05, DECK + .85, BACK + .4), (.07, 1.7, .62), "rust", 0, at(0, 0, 0), sides="xXYzZ")
        with k.under(at(b - s * 2.55, DECK + .98, BACK + .42) @ rot("Z", 13 * s)): k.box((0, 0, 0), (2.12, .05, .62), "rust", 0)   # the shell rack's shelf, down at one end
        with k.under(at(s * (MID + .5), 0, -6.0)): [k.box((s * e, DECK + .74, z), (.07, 1.48, .08), "rust", 0, sides="xXYzZ") for z in (-2.2, -.9, .35) for e in (-.35, .37)]
        for i in range(near(k, 5, 3, 1)): k.soot = (1.0, .86, 1.0)[i % 3]; crumpled(k, r, b + r.uniform(-4.0, 4.0), -5.0 + i * 2.3 + r.uniform(-.4, .4), r.uniform(1.9, 2.4), r.uniform(2.4, 3.2), r.uniform(0, 180), DECK + .012 * i, "rust" if i % 3 == 1 else "plate")
        k.soot = 1.0; stones(k, r, near(k, 26, 6, 0), b - 5, b + 5, -7, 7, DECK, .05, .16, "lumps")
    bw.irons(k, r, 12, 6, near(k, 14, 6, 0)); k.soot = 0


RUIN = {   # the walls' lengths along z: (from, to, what height stands; None: burst into a heap)
    0: ((-8.6, -5.6, 2.9), (-5.6, -2.8, 1.9), (-2.8, .3, None), (.3, 3.4, None), (3.4, 6.2, 1.1), (6.2, 9.0, None)),
    -1: ((-8.6, -5.5, 3.1), (-5.5, -2.4, 2.2), (-2.4, -.4, None), (-.4, 3.0, 2.6), (3.0, 6.0, None), (6.0, 9.0, 1.3)),
    1: ((-8.6, -5.0, 3.0), (-5.0, -2.5, None), (-2.5, .8, 1.6), (.8, 3.6, None), (3.6, 6.4, 2.1), (6.4, 9.0, None))}
REAR = (3.49, BACK + .005)                                       # the broken back wall's front edge: its height, its z
BEAM_A, BEAM_B = V((-13.8, 2.6, 1.2)), V((4.2, DECK, 1.9))        # the fallen beam's underside: on the left wall, on the deck


def beam_at(x): return BEAM_A.lerp(BEAM_B, (x - BEAM_A.x) / (BEAM_B.x - BEAM_A.x))


def track(k, name, f):
    """Builds one fallen thing and keeps which faces are its own, so that stands() can see what it lies on."""
    a = len(k.faces); f(); k.tracks = getattr(k, "tracks", []) + [(name, a, len(k.faces))]


def laid_rib(k, P, Q, over, ext, roll=0.0):
    """A fallen rib put on its two contacts: its underside's middle passes P (the rear one) and Q; over and ext: what reaches past each."""
    P, Q = V(P), V(Q); a = (Q - P).normalized(); x = V((0, 1, 0)).cross(a); s = math.atan(.2206); L = over + (Q - P).length + ext + .09; z0 = -8.4; z1 = z0 + L * math.cos(s)
    with k.under(at(0, .17 * abs(math.sin(math.radians(roll))), 0) @ frame(P - a * over, x, a) @ rot("Z", roll) @ at(0, DEEP / 2 * math.cos(s), 0) @ rot("X", math.degrees(s)) @ at(0, -line(z0), -z0)): rib(k, 0, z0, z1)


def leaning(k, C, out, w, d, soot=.4, white=False):
    """A fallen roof plate leaning on something: its lower edge on the deck, its upper edge level, resting on the point C near one end of it. out: the way from C to its foot."""
    C = V(C); out = V(out); out.y = 0; out.normalize(); h = C.y - DECK; run = math.sqrt(max(.04, d * d - h * h)); e = math.degrees(math.atan2(h, run)); g = V((out.z, 0, -out.x)); g = g if g.dot(V((C.x * -.2, 0, 1))) > 0 else -g; foot = C + out * run + g * (w / 2 - .35); k.soot = soot
    with k.under(at(foot.x, DECK, foot.z) @ rot("Y", math.degrees(math.atan2(-out.x, -out.z))) @ rot("X", -e)): k.box((0, .03, d / 2), (w, .06, d), "plate", 0); mark(k, -.75, .75, .3, d - .2, lambda z: .06, "bone", .5) if white else None


def hangar_ruin(k):
    """Fallen: the beam down at one end, ribs lying from the back wall's broken top over the bays like a ribcage, plates leaning on them, the walls burst and their earth run out,
    the bank still a bank. Every rib, the beam and every leaning plate is put by what it rests on; stands() proves it when the file is made."""
    r = random.Random(76); k.soot = .7; sheet(k, -HW + .1, HW - .1, BACK, HD - .1, DECK, "plank", 0, 0, near(k, 8, 4, 1), near(k, 6, 3, 1), soot=lambda x, z: .1 * math.sin(x + z), turn=True); k.box((0, DECK / 2, (BACK + HD) / 2 - .05), (2 * HW - .2, DECK - .01, HD - BACK - .1), "iron", 0, sides="xXZ")
    k.soot = .45; bank(k, r, .8); k.soot = .55
    k.box((0, 1.74, (BACK - 9.05) / 2), (2 * HW, 3.5, .46), "concrete", 0, sides="xXYZ"); stones(k, r, near(k, 24, 6, 0), -14.5, 14.5, -9.0, -8.75, 3.46, .12, .4, "concrete"); k.soot = .6
    for side, (x0, x1) in ((0, (-MID, MID)), (-1, (-HW, -SIDE)), (1, (SIDE, HW))):   # plates where they stand, their earth one ridge that slumps out wherever they burst
        up_ = [(a, b, h) for a, b, h in RUIN[side] if h]; xm, hw = (x0 + x1) / 2, (x1 - x0) / 2; held = lambda z: any(a + .02 < z < b - .02 for a, b, _ in up_)
        for a, b, h in up_: crib(k, x0, -1, a, b, lambda q: h, cope=False); crib(k, x1, 1, a, b, lambda q: h, cope=False)
        crown = lambda z: max([.62 + .16 * math.sin(z * 1.9 + side)] + [h - .06 - max(0.0, a - z, z - b) * 1.5 for a, b, h in up_]) + .07 * math.sin(z * 4.1 + side * 2)
        kept = lambda z: next((h - .05 for a, b, h in up_ if a + .01 < z < b - .01), 99.0)                # between plates never over them
        def H(x, z, hw=hw, xm=xm, crown=crown, kept=kept): o = abs(x - xm); return min(crown(z), kept(z)) + (.10 + .05 * math.sin(z * 3.3)) * max(0.0, 1 - (o / hw) ** 2) - max(0.0, o - hw) * (.95 + .1 * math.sin(z * 2.7 + x)) + .05 * math.sin(x * 5.1 + z * 3.7) * (o < hw * .9)
        cuts = sorted({BACK, 9.0} | {q + e for a, b, _ in up_ for q, e in ((a, -.02), (a, .02), (b, -.02), (b, .02)) if BACK < q + e < 9.0}); zs = [BACK]
        for c in cuts[1:]: n = max(1, round((c - zs[-1]) / near(k, .75, 1.6, 9.0))); c0 = zs[-1]; zs += [c0 + (c - c0) * (i + 1) / n for i in range(n)]
        land(k, near(k, [xm + hw * q for q in (-1, -.4, .3, 1)], [x0, xm, x1], [x0, x1]), zs, H, "earth")
        for s in (-1, 1):   # out over the floor, only where nothing holds it: from the ridge's edge right down to the ground, wide in the middle of a gap, nothing at its ends; outside it stays in the hangar's own ground
            out = s == side; most, ground, run = (.55, -.02, []) if out else (2.6, DECK - .02, []); Q = near(k, (0, .22, .55, 1), (0, .5, 1), (0, 1))
            for z in zs + [None]:
                if z is not None and not held(z): run.append(z); continue
                if len(run) > 1:
                    G = []
                    for z_ in run: t = min(1.0, min(z_ - run[0], run[-1] - z_) / .8); y0 = H(xm + s * hw, z_); w = .03 + min(most, (y0 - ground) * 1.15) * math.sqrt(t); G.append([V((xm + s * (hw + w * q), y0 + (ground - y0) * q ** .85 + .06 * math.sin(z_ * 5.1 + q * 7) * (0 < q < 1), z_)) for q in Q])
                    skin(k, G, "earth")
                run = []
        if k.d == 0: [stones(k, r, 1, *(2 * [x]), *(2 * [z]), H(x, z) - .03, .12, .28, "earth") for x, z in ((r.uniform(x0 + .1, x1 - .1), r.uniform(BACK + .2, 8.8)) for _ in range(14))]
    yb, zb = REAR; bx = (BEAM_B - BEAM_A).normalized(); mid = line(BEAM) - DEEP / 2 - .8; bt = lambda x: beam_at(x) + V((0, .80, -.20))
    def fallen_beam():
        m = frame(BEAM_A, bx, bx.cross(V((0, 1, 0)))) ; L = (BEAM_B - BEAM_A).length
        with k.under(m @ at(14.7 - .75, -mid, -BEAM)): beam(k, -14.7, -14.7 + .75 + L)
    track(k, "beam", fallen_beam)
    R = (("rib 1, its back half", (-10.4, yb, zb), (-9.2, DECK, -1.4), .7, 0.0, 0), ("rib 1, its front half", (-6.9, DECK, 2.9), (-5.6, DECK, 8.0), 0.0, 0.0, 90), ("rib 2, on the beam", (-4.8, yb, zb), tuple(bt(-3.7)), .8, 1.5, 0),
         ("rib 3, on the beam", (2.2, yb, zb), tuple(bt(2.7)), .6, 2.3, 0), ("rib 4", (6.4, yb, zb), (5.6, DECK, 3.6), .9, 0.0, 0), ("rib 5", (11.2, yb, zb), (8.9, DECK, 4.4), .7, 0.0, 0))
    for name, P, Q, over, ext, roll in R: track(k, name, lambda: laid_rib(k, P, Q, over, ext, roll))
    c = beam_at(-12.2); track(k, "plate on the beam", lambda: leaning(k, c + V((0, .79, .24)), (0, 0, 1), 4.6, 4.5, white=True))
    for i, side, h, w, d in ((2, -1, 3.1, 2.4, 3.7), (3, 1, 2.2, 2.6, 3.0), (4, 1, 2.5, 2.5, 3.1), (5, 1, 2.1, 2.4, 2.9))[:near(k, 4, 4, 2)]:
        P, Q = V(R[i][1]), V(R[i][2]); a = (Q - P).normalized(); x = V((0, 1, 0)).cross(a); u = a.cross(x); t = (h - P.y - .832 * u.y) / a.y; track(k, f"plate on {R[i][0][:5]}", lambda: leaning(k, P + a * t + u * .832 + x * side * .17, x * side, w, d))
    k.soot = .5
    for i, (x, z, y) in enumerate(((-11.4, -4.6, 30), (-7.3, -3.2, -40), (-2.8, 6.6, 12), (2.6, 7.4, -30), (9.6, 7.6, 70), (12.0, -5.2, 8), (10.9, -1.6, -50), (3.6, -5.4, 80), (-12.2, 8.6, 55), (6.6, 6.2, 20))[:near(k, 10, 6, 3)]): crumpled(k, r, x, z, r.uniform(2.1, 3.0), r.uniform(1.9, 2.8), y, DECK + .01 * (i % 3))
    k.soot = .6
    for x, w in ((0, 1.9), (14.4, 1.2)): butt(k, x, w, 2.4 if x else 1.5)
    bw.irons(k, r, 13, 7, near(k, 26, 8, 0)); bw.scatter(k, r, 13.5, 9.5, 40, ("plate", "iron", "concrete", "earth")); stones(k, r, near(k, 60, 14, 0), -14, 14, -8, 10, DECK, .1, .35, "earth"); k.soot = 0


def stands(k):
    """The ruin's fallen things, each against all the rest: where it touches (within 5 cm) and how far apart its touches are. One that has not two touches on two sides of its own
    middle hangs in the air: a fault."""
    from mathutils.bvhtree import BVHTree
    bad = []
    for name, a, b in k.tracks:
        own = k.faces[a:b]; vs, fs = [], []
        for i, f in enumerate(k.faces):
            if not a <= i < b: n = len(vs); vs += [tuple(p) for p in f[0]]; fs.append(list(range(n, len(vs))))
        tree = BVHTree.FromPolygons(vs, fs); S = []
        for f in own:
            p = f[0]; e, g = (p[1] - p[0]), (p[-1] - p[0]); n, m = max(1, int(e.length / .06)), max(1, int(g.length / .06)); n, m = min(n, 60), min(m, 60)
            if len(p) == 4: S += [p[0].lerp(p[1], i / n).lerp(p[3].lerp(p[2], i / n), j / m) for i in range(n + 1) for j in range(m + 1)]
            else: S += list(p)
        c = sum(S, V((0, 0, 0))) / len(S); far = max(S, key=lambda p: (p - c).length); ax = (far - c).normalized(); hit = [p for p in S if (tree.find_nearest(p)[3] or 9) < .05]; t = [(p - c).dot(ax) for p in hit]; lowest = min(S, key=lambda p: p.y); ok = bool(t) and min(t) < -.15 and max(t) > .15
        print(f"  {name:24s} lowest point {lowest.y - DECK:5.2f} m over the deck; touches from {min(t, default=0):6.2f} to {max(t, default=0):5.2f} m along it, heights {min((p.y for p in hit), default=0):.2f} to {max((p.y for p in hit), default=0):.2f}: {'lies' if ok else 'HANGS IN THE AIR'}", flush=True)
        if not ok: bad.append(f"hangar_ruin: {name} has nothing under it")
    return bad


# ------------------------------------------------------------------------------------------------ what moves

DRUM = .26
HUB, ARM, GRIP = 1.02, .22, (.70, 1.00)      # the crank as the men's clip turns it (TurnWinch, docs/reports/v0310-clips.md): the hub's height, the handle's throw, the handle from and to along x
STAND = .49                                  # how far behind the hub they stand


def hangar_winch(k):
    """The hand winch: a cable drum low between two iron cheeks tall enough to put the crank at a man's belt, a big gear and a small one, a crank on each side with its handle turned
    outward, a brake lever, bolted to a timber bed. Both men stand behind it and look at what they pull."""
    for x in (-.48, .48): k.box((x, .07, .04), (.22, .14, 1.24), "timber", .01)
    for s in (-1, 1):
        web(k, s * .46, [(-.46, .14), (.46, .14), (.15, HUB + .16), (-.15, HUB + .16)], .05); k.box((s * .46, .17, 0), (.16, .06, 1.02), "iron", .01)
        if k.d < 2: k.cyl((s * .42, HUB, 0), (s * .54, HUB, 0), .10, "steel", near(k, 10, 12))
    for z in (-.36, .36): k.bar((-.46, .34, z), (.46, .34, z), .05, .05, "iron")
    if k.d == 0: k.bar((-.56, .20, .3), (-.56, 1.12, .52), .04, .05, "iron"); k.box((-.56, 1.16, .53), (.06, .16, .06), "orange", .01); k.rivets([V((s * .46, .205, z)) for s in (-1, 1) for z in (-.42, .42)], (0, 1, 0), .035, "steel"); k.rivets([V((s * .49, y, z)) for s in (-1, 1) for y, z in ((.30, -.3), (.30, .3), (.62, -.2), (.62, .2))], (1, 0, 0), .028, "steel")
    k.moving(SPIN, (0, HUB, 0), (1, 0, 0), 1 / DRUM)
    with k.under(at(0, HUB, 0)):
        n = near(k, 16, 10, 6); k.lathe([(0, -.42), (.36, -.42), (.36, -.38), (DRUM - .06, -.37), (DRUM - .06, .37), (.36, .38), (.36, .42), (0, .42)], (0, 0, 0), (1, 0, 0), "iron", n, wear=[0, .6, .2, 0, .2, .6, 0])
        k.lathe([(DRUM - .05, -.36)] + ([(DRUM + .0 + .02 * (i % 2), -.36 + .72 * i / 18) for i in range(1, 18)] if k.d == 0 else [(DRUM, 0)]) + [(DRUM - .05, .36)], (0, 0, 0), (1, 0, 0), "steel", n)
        if k.d == 0:
            for i in range(20): a = i * math.pi / 10; k.box((0, 0, 0), (.04, .05, .06), "steel", 0, at(.40, .385 * math.cos(a), .385 * math.sin(a)) @ rot("X", math.degrees(a)), sides="xXYzZ")
        for s in (-1, 1):   # both cranks point the same way, so both men turn in step: straight ahead of them (+z) when the phase is nought, as the clip begins
            if k.d == 2: k.bar((s * .42, 0, 0), (s * GRIP[1], 0, ARM), .06, .06, "steel"); continue
            k.cyl((s * .42, 0, 0), (s * .66, 0, 0), .03, "steel", near(k, 8, 10)); k.bar((s * .66, 0, -.05), (s * .66, 0, ARM + .04), .05, .03, "steel"); k.cyl((s * .64, 0, ARM), (s * GRIP[1], 0, ARM), .022, "timber", near(k, 8, 10))
    k.still()
    if k.d < 2: k.cyl((0, HUB - DRUM - .01, .04), (0, .20, .62), .016, "steel", near(k, 6, 5), caps=False); k.cyl((-.2, .17, .62), (.2, .17, .62), .04, "steel", near(k, 8, 10)); k.lathe([(.07, -.02), (.10, 0), (.07, .02), (.045, 0), (.07, -.02)], (0, .17, .75), (0, 1, 0), "iron", 10)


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
BAR, REACH = 1.00, .56                       # a bar for PushTrolley's hands: its height, and how far ahead of the man's feet


def wheels(k, zs, x, R=WHEEL, w=.10):
    """Pairs of small iron wheels on axles at zs, their middles x to each side: each pair a SPIN part whose phase is the metres rolled."""
    for z in zs:
        k.moving(SPIN, (0, R, z), (1, 0, 0), 1 / R); n = near(k, 12, 16, 18); h = w / 2; k.cyl((-x + .04, R, z), (x - .04, R, z), .025, "steel", near(k, 6, 10), caps=False) if k.d < 2 else None
        for s in (-1, 1): k.box((s * x, R, z), (w, 1.7 * R, 1.7 * R), "iron", 0, sides="xXYzZ") if k.d == 2 else k.lathe([(0, -h), (R * .33, -h), (R * .38, -.02), (R * .81, -.02), (R * .86, -h), (R, -h), (R, h), (R * .86, h), (R * .81, .02), (R * .38, .02), (R * .33, h), (0, h)] if k.d == 0 else [(0, -h), (R, -h), (R, h), (0, h)], (s * x, R, z), (1, 0, 0), "iron", n, wear=[0, .3, 0, 0, .6, .9, .6, 0, 0, .3, 0] if k.d == 0 else None)
        if k.d == 0:
            for s in (-1, 1):
                for a in (0, 120, 240): k.box((0, 0, 0), (w * .5, R * .15, w * .5), "steel", 0, at(s * x, R, z) @ rot("X", a) @ at(0, R * .58, 0), sides="xXzZyY")
        k.still()


def push_bar(k, z, foot, w=.64):
    """The bar a man pushes by, behind: on two uprights from the frame's end. foot: (x, y, z) of one upright's foot."""
    if k.d == 2: k.box((0, BAR, z), (w, .05, .05), "timber", 0, sides="yYzZ"); k.bar((0, foot[1], foot[2]), (0, BAR, z), 2 * foot[0], .04, "iron"); return
    for s in (-1, 1): k.bar((s * foot[0], foot[1], foot[2]), (s * foot[0], BAR, z), .045, .045, "iron")
    k.cyl((-w / 2, BAR, z), (w / 2, BAR, z), .022, "timber", near(k, 8, 10, 10))
    if k.d == 0: k.box((0, (foot[1] + BAR) / 2 + .1, (foot[2] + z) / 2 - .01), (2 * foot[0], .04, .04), "iron", 0)


def trolley(k, L=2.1, W=1.0, bed_y=.52):
    """The frame a hand trolley has: two long irons, cross irons, four small iron wheels, a draw bar with a cross handle at +Z, a bar to push by at the back, both at a man's waist."""
    k.soot = .4
    for s in (-1, 1): k.box((s * (W / 2 - .06), bed_y - .05, 0), (.08, .12, L), "iron", .01)
    for z in (-L / 2 + .1, 0, L / 2 - .1) if k.d < 2 else (): k.box((0, bed_y - .05, z), (W - .1, .09, .08), "iron", 0)
    k.bar((0, .40, L / 2), (0, BAR, L / 2 + .95), .05, .05, "iron"); k.cyl((-.32, BAR, L / 2 + .95), (.32, BAR, L / 2 + .95), .022, "timber", near(k, 8, 10, 10)) if k.d < 2 else k.box((0, BAR, L / 2 + .95), (.64, .05, .05), "timber", 0, sides="yYzZ"); k.box((0, bed_y - .05, L / 2 + .02), (.16, .16, .10), "orange", 0, sides="xXYzZ")
    push_bar(k, -L / 2 - .16, (.27, bed_y - .06, -L / 2 + .02))
    if k.d < 2:
        for z in (-L / 2 + .35, L / 2 - .35):
            for s in (-1, 1): k.box((s * (W / 2 - .06), .32, z), (.06, .30, .12), "iron", 0)
    wheels(k, (-L / 2 + .35, L / 2 - .35), W / 2 + .06)


LOAD = [[x, .60, z] for z in (.67, -.67) for x in (-.44, 0.0, .44)]                     # the wing trolley's six places: the underside of what lies there
RADIUS = {"bomb": .13, "firebomb": .20, "smoke": .13, "basket": .135, "rocket": .055}   # how far each load's own middle lies over them


def hangar_trolley_bombs(k):
    """A flat bed for anything that hangs under a wing, three across and two long, a low batten between each: here with its six bombs."""
    trolley(k, 2.8, 1.36)
    for z in (1.06, .28, -.28, -1.06) if k.d < 2 else (): k.box((0, .56, z), (1.32, .08, .12), "timber", 0, sides="xXYzZ")
    for x in (-.22, .22) if k.d < 2 else (): k.box((x, .62, 0), (.05, .05, 2.5), "timber", 0, sides="xXYzZ")
    if k.d == 2: k.box((0, .56, 0), (1.32, .08, 2.6), "timber", 0, sides="xXYzZ")
    for s in (-1, 1) if k.d < 2 else (): k.box((s * .67, .65, 0), (.03, .16, 2.6), "iron", 0); k.box((s * .655, .74, 0), (.05, .03, 2.62), "iron", 0) if k.d == 0 else None
    k.moving(STACK)
    for t, (x, y, z) in enumerate(LOAD): k.step = (t + .5) / 6; bomb(k, (x, y + RADIUS["bomb"], z), (0, 0, 1))
    k.still()


BIG = {"wheel": .15, "y": .53, "lift": .71, "bar": -2.35}         # the big bomb's trolley: its wheels, the bomb's middle as it rolls, how far the jacks lift it, where its push bar is


def hangar_trolley_bigbomb(k):
    """The big bomb's own trolley, low enough to roll in under the Sparrow: a dropped frame between its wheels, the bomb in two iron saddles on two screw jacks in three lengths that
    lift it up into the bay (OPEN parts: with Busy), a crank at its side. The draw bar lies flat ahead; the push bar stands far back, where the belly has risen."""
    R, y, up_, bar = BIG["wheel"], BIG["y"], BIG["lift"], BIG["bar"]; k.soot = .4
    for s in (-1, 1): k.box((s * .29, .20, 0), (.06, .10, 2.3), "iron", .008)
    for z in (-1.10, -.66, .66, 1.10) if k.d < 2 else (): k.box((0, .18, z), (.58, .07, .07), "iron", 0)
    for z in (-.42, .42) if k.d < 2 else (): k.box((0, .085, z), (.56, .03, .20), "iron", 0, sides="xXyYzZ"); k.lathe([(.085, .07), (.085, .10), (.068, .12), (.068, .30), (0, .30)], (0, 0, z), (0, 1, 0), "iron", near(k, 12, 10, 12), wear=[.4, .5, .1, .7])
    if k.d < 2:
        for z in (-.88, .88):
            for s in (-1, 1): k.box((s * .34, .17, z), (.10, .08, .12), "iron", 0)
        k.cyl((0, .145, -.42), (0, .145, .42), .022, "steel", near(k, 8, 5), caps=False); k.box((.36, .20, -.42), (.10, .12, .12), "iron", .01); k.cyl((.0, .20, -.42), (.50, .20, -.42), .018, "steel", near(k, 8, 10), caps=False)   # the shaft that turns both screws, the crank's gear
        k.bar((.50, .20, -.42), (.50, .38, -.42), .035, .025, "steel"); k.cyl((.49, .37, -.42), (.66, .37, -.42), .020, "timber", near(k, 8, 10))
    k.box((0, .20, 1.17), (.16, .12, .06), "orange", .008); k.bar((0, .20, 1.18), (0, .23, 1.95), .045, .045, "iron"); k.box((0, .23, 1.95), (.44, .04, .04), "timber", 0)
    push_bar(k, bar, (.29, .22, -1.12)); wheels(k, (-.88, .88), .50, R, .08)
    for i, r_ in enumerate((.054, .042, .030)):   # the screws, length in length; the last carries the saddles and the bomb
        k.moving(OPEN, (0, 0, 0), (0, 1, 0), 1.0, round(up_ * (i + 1) / 3, 4)); k.soot = .2
        for z in (-.42, .42) if k.d < 2 or i == 2 else (): k.cyl((0, .06, z), (0, .305 + .006 * i, z), r_, "steel", near(k, 10, 10), caps=k.d == 0) if k.d < 2 else k.box((0, .18, z), (.06, .25, .06), "steel", 0, sides="xXzZ")
    for z in (-.42, .42) if k.d < 2 else ():
        k.box((0, .315, z), (.26, .022, .16), "iron", 0)
        for s in (-1, 1): k.box((0, 0, 0), (.16, .022, .14), "iron", 0, at(s * .165, .375, z) @ rot("Z", s * 43)); k.box((0, 0, 0), (.05, .012, .15), "belt", 0, at(s * .115, .358, z) @ rot("Z", s * 36)) if k.d == 0 else None
    k.box((0, .308, 0), (.05, .02, .80), "iron", 0, sides="xXy"); k.step = .5; big_bomb(k, (0, y, 0), (0, 0, 1)); k.still(); k.soot = 0


def hangar_trolley_coal(k):
    """A tipping bin of coal."""
    trolley(k, 1.8, 1.0); P = lambda y, e: [(-.36 - e, y, -.55 - e), (.36 + e, y, -.55 - e), (.36 + e, y, .55 + e * .8), (-.36 - e, y, .55 + e * .8)]; a, b = P(.56, 0), P(1.08, .16)
    for i in range(4): j = (i + 1) % 4; k.face([a[i], b[i], b[j], a[j]][::1], "rust"); k.face([a[j], b[j], b[i], a[i]], "iron")
    k.face(a[::1], "iron"); [k.bar(b[i], b[(i + 1) % 4], .06, .06, "iron") for i in range(4 if k.d < 2 else 0)]
    for s in (-1, 1) if k.d < 2 else (): k.cyl((s * .40, .80, 0), (s * .56, .80, 0), .05, "steel", near(k, 8, 5, 5)); k.box((s * .53, .66, 0), (.05, .36, .16), "iron", 0)
    k.moving(HEAP, (0, .60, 0)); k.soot = .75
    with k.under(at(0, .86, 0)): heap(k, .86, 1.22, .42, 11, 14)
    k.soot = 0; k.still()


def hangar_trolley_belts(k):
    """Two of the cannon's belt trays, one for each gun, on a plain bed."""
    trolley(k, 1.5, 1.0); k.box((0, .54, 0), (.96, .03, 1.4), "timber", 0); k.moving(STACK)
    for t, x in enumerate((-.23, .23)): k.step = 0; belt_tray(k, (x, .555, 0), 0.0, (t / 2, (t + 1) / 2))
    k.still()


def hangar_trolley_rockets(k):
    """Six rockets in two rows on slatted racks, noses to the draw bar."""
    trolley(k, 1.7, 1.0)
    for z in (-.42, .34) if k.d < 2 else ():
        for s in (-1, 1): k.box((s * .44, .76, z), (.05, .48, .06), "iron", 0)
        for y in (.60, .86): k.box((0, y, z), (.88, .05, .07), "timber", 0)
    k.moving(STACK); t = 0
    for y in (.69, .95):
        for x in (-.27, 0, .27): k.step = (t + .5) / 6; t += 1; rocket(k, (x, y, 0), (0, 0, 1))
    k.still()


TROLLEYS = {"hangar_trolley_bombs": 2.8, "hangar_trolley_coal": 1.8, "hangar_trolley_belts": 1.5, "hangar_trolley_rockets": 1.7}   # how long each one's bed is
HEAD = {"deckY": DECK, "noseZ": NOSE, "bays": [[b, DECK, 0.0] for b in BAYS], "bayWide": SIDE - MID, "parkZ": PARK, "crewAt": [[[s * x, DECK, 10.5] for x in (.35, .95)] for s in (-1, 1)], "winchAt": [[b, DECK, BACK + 1.0] for b in BAYS], "lampAt": [[b, round(high(4.4) + .02, 3), 4.3] for b in BAYS],
        "trolleyAt": [[[b + s * 5.0, DECK, z] for z in (6.5, 1.9)] for b, s in zip(BAYS, (-1, 1))], "coalAt": [[b + s * 4.3, DECK, BACK + 2.2] for b, s in zip(BAYS, (-1, 1))],
        "shellsAt": [[b - s * 2.55, DECK, BACK + 1.2] for b, s in zip(BAYS, (-1, 1))], "rocketsAt": [[round(b - s * 4.65, 3), DECK, BACK + 1.4] for b, s in zip(BAYS, (-1, 1))], "bombsAt": [[s * (MID + 1.4), DECK, -6.4] for s in (-1, 1)], "bigBombAt": [[s * (MID + 1.4), DECK, -3.15] for s in (-1, 1)],
        "fillWay": [[[round(h - s * (.8 + STAIR + .3), 3), 0.0, -11.33], [round(h - s * .7, 3), TIP, -11.33], [h, TIP, -10.75]] for h, s in zip(HOPPERS, (-1, 1))], "pieces": {"winch": "hangar_winch", "lamp": "hangar_lamp"},
        "_": "v0.3.10 (art-field): a craft stands nose out, its nose at noseZ over a bay's line; bay 0 is -X (one bar on the roof), bay 1 +X (two bars); sockets are the floor points where men stand or things are put; "
             "crewAt: before the middle wall's end, clear of every wing that rolls past; trolleyAt: a trolley's middle, pointing as the craft does; fillWay: a coal carrier's way for each bay, the flight's foot, its head, where he stands to tip (facing +Z)"}
PLACES = {"hangar": hangar, "hangar_stage_1": hangar_stage_1, "hangar_stage_2": hangar_stage_2, "hangar_hurt": hangar_hurt, "hangar_burnt": hangar_burnt, "hangar_ruin": hangar_ruin, "hangar_winch": hangar_winch,
          "hangar_lamp": hangar_lamp, "hangar_trolley_bombs": hangar_trolley_bombs, "hangar_trolley_bigbomb": hangar_trolley_bigbomb, "hangar_trolley_coal": hangar_trolley_coal, "hangar_trolley_belts": hangar_trolley_belts,
          "hangar_trolley_rockets": hangar_trolley_rockets}
INFO = {**{n: HEAD for n in ("hangar", "hangar_hurt", "hangar_burnt")}, "hangar_winch": {"drum": DRUM, "hubY": HUB, "arm": ARM, "menAt": [[s * sum(GRIP) / 2, 0.0, -STAND, 0.0] for s in (-1, 1)], "cableFrom": [0.0, .17, .78], "_": "menAt: x, y, z of his feet and the way he faces, degrees (0 is +Z)"},
        **{n: {"wheel": WHEEL, "pullAt": [0.0, BAR, round(L / 2 + .95, 3)], "pushAt": [0.0, 0.0, round(-L / 2 - .16 - REACH, 3)], "_": "pullAt: the draw bar's handle. pushAt: the feet of the man who pushes, facing +Z; his hands are on the bar, 1.00 up and 0.56 ahead"} for n, L in TROLLEYS.items()},
        "hangar_trolley_bigbomb": {"wheel": BIG["wheel"], "lift": BIG["lift"], "bombAt": [0.0, BIG["y"], 0.0], "pushAt": [0.0, 0.0, round(BIG["bar"] - REACH, 3)], "crankAt": [1.05, 0.0, -.42, -90.0],
                                   "_": "the bomb rises with Busy, lift metres at 1, and goes with Full under .5 (then it hangs in the craft's bay). Under a Sparrow the trolley's middle stands below the craft's bay, pointing as it does"}}
INFO["hangar_trolley_bombs"] = {**INFO["hangar_trolley_bombs"], "loadAt": LOAD, "loadUp": RADIUS, "_": INFO["hangar_trolley_bombs"]["_"] + ". loadAt: the underside of each of six loads; its middle lies loadUp over it. The bombs are the file's own (Full); anything else is drawn there, at Full 0"}


def craft_points(objs, step=.06):
    """A craft's points (game space), thinned to one in each small cube."""
    seen = {}
    for o in objs:
        for v in o.data.vertices: p = o.matrix_world @ v.co; q = V((p.x, p.z, -p.y)); seen.setdefault((round(q.x / step), round(q.y / step), round(q.z / step)), (q, o.name))
    return list(seen.values())


def tree_of(faces=None, objs=None):
    from mathutils.bvhtree import BVHTree
    vs, fs = [], []
    for f in faces or ():
        n = len(vs); vs += [tuple(p) for p in f[0]]; fs.append(list(range(n, len(vs))))
    for o in objs or ():
        n = len(vs); vs += [(p.x, p.z, -p.y) for p in (o.matrix_world @ v.co for v in o.data.vertices)]; fs += [[n + i for i in f.vertices] for f in o.data.polygons]
    return BVHTree.FromPolygons(vs, fs), vs


POSES = {   # the parts each craft moves while it stands here: (what, {part: degrees or metres})
    "sparrow": (("as parked", {}), ("bay doors, flaps and brakes open", {"door_l": 95, "door_r": -95, "flap_l": 40, "flap_r": 40, "brake_l": -60, "brake_r": 60, "clinker": 65})),
    "billygoat": (("as parked", {}), ("arms 12 back", {"arm_l": 12, "arm_r": 12}), ("arms 40 ahead", {"arm_l": -40, "arm_r": -40}), ("arms 80 ahead, clinker flap open", {"arm_l": -80, "arm_r": -80, "clinker": 65})),
    "lifter": (("as parked", {}), ("side doors back, ramp down, arms 10 back", {"door_l": 2.18, "door_r": 2.18, "ramp": 63, "arm_lf": 10, "arm_rf": 10, "arm_lb": 10, "arm_rb": 10}), ("side doors back, ramp level, arms 35 ahead", {"door_l": 2.18, "door_r": 2.18, "ramp": 44, "arm_lf": -35, "arm_rf": -35, "arm_lb": -35, "arm_rb": -35}))}


def way_out(b, way):
    """How a craft's wheels go from its bay to the lane: up the painted line, round into the lane toward home (way: +1 or -1 along x). [(x, z), heading in degrees from +Z]."""
    K = [(b, 0.0), (b, 12.0), (b, 23.0), (b + way * .35, 25.4), (b + way * 1.5, 27.6), (b + way * 3.3, 29.6), (b + way * 6.2, 31.9), (b + way * 10.4, 34.6), (b + way * 15.5, 37.2), (b + way * 21.0, 38.0), (b + way * 28.0, 38.0)]; out = []
    for i in range(1, len(K) - 2):
        p0, p1, p2, p3 = (V((x, 0, z)) for x, z in K[i - 1:i + 3]); n = max(1, round((p2 - p1).length / .8))
        for j in range(n): t = j / n; out.append(.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    return [(p, math.degrees(math.atan2((out[i + 1] - p).x, (out[i + 1] - p).z))) for i, p in enumerate(out[:-1])]


def fit_models(root):
    """Do they really fit? Every craft's own model (root: the copy of the project they are in), in every pose it takes on the ground, in both bays of the hangar as it stands: winches,
    lamps, a trolley of the longest kind at every trolleyAt, men at crewAt and at the winch. Then each craft rolled out along its painted line to the lane with another in the next
    bay. Then the big bomb's trolley under a Sparrow with its bay open. Prints the least room each time; fails under 30 cm (10 for the trolley)."""
    import field_look as fl, bpy
    k = kit.Kit(0); placed(k, "hangar_trolley_bombs"); men(k); solid = [f for f in k.faces if min(p.y for p in f[0]) > DECK + .1 or max(p.y for p in f[0]) > DECK + .25]; tree, hv = tree_of(solid); ok = True; parked = {}
    hv = [V(p) for p in {tuple(round(c, 2) for c in p) for p in hv} if p[1] > DECK + .3]

    def least(pts, t, floor_=DECK + .3):
        d, n, at_ = 99, None, None
        for q, nm in pts:
            if q.y > floor_:
                h = t.find_nearest(q, d)
                if h[0] is not None and h[3] < d: d, n, at_ = h[3], nm, q
        return d, n, at_
    for name in ("sparrow", "billygoat", "lifter"):
        for what, pose in POSES[name]:
            for bay, b in enumerate(BAYS):
                objs = fl.craft(name, (b, DECK, PARK[name]), 0.0, root, wear=False, pose=pose); pts = craft_points(objs); d, n, p = least(pts, tree); mine, _ = tree_of(objs=objs); back, _, q = least([(v, "") for v in hv if abs(v.x - b) < 7], mine)
                if back < d: d, n, p = back, "its side", q
                lo, hi = [min(q[i] for q, _ in pts) for i in range(3)], [max(q[i] for q, _ in pts) for i in range(3)]
                print(f"{name:10s} bay {bay}, {what}: {hi[0] - lo[0]:.2f} across, {hi[2] - lo[2]:.2f} long, {hi[1] - DECK:.2f} tall; nearest {d:.2f} m ({n} at {p.x - b:.2f}, {p.y:.2f}, {p.z:.2f} of the bay)", flush=True); ok &= d > .3
                if not pose: parked[name, bay] = (pts, mine)
                for o in objs: bpy.data.objects.remove(o)
    h = kit.Kit(0); hangar_hurt(h); torn, _ = tree_of([f for f in h.faces if min(p.y for p in f[0]) > DECK + .1 or max(p.y for p in f[0]) > DECK + .25])
    for name in ("sparrow", "billygoat", "lifter"):
        d = [least(parked[name, b][0], torn) for b in (0, 1)]; print(f"{name:10s} in the hurt hangar: " + "; ".join(f"bay {b} {q[0]:.2f} m ({q[1]} at {tuple(round(c, 1) for c in q[2])})" for b, q in enumerate(d)), flush=True); ok &= min(q[0] for q in d) > .15
    walls_ = tree
    for name in ("sparrow", "billygoat", "lifter"):
        for bay, b in enumerate(BAYS):
            pts0 = [(q - V((b, 0, PARK[name])), n) for q, n in parked[name, bay][0]]
            for way in (-1, 1):
                best = (99, None, None); other = (99, None, None)
                for p, yaw in [(V((b, 0, PARK[name] + .8 * i)), 0.0) for i in range(int((12 - PARK[name]) / .8))] + way_out(b, way):
                    m = at(p.x, 0, p.z) @ rot("Y", yaw); P = [(m @ q, n) for q, n in pts0]
                    d = least(P, walls_); best = min(best, (d[0], round(yaw), p.z), key=lambda t: t[0])
                    if (bay == 0) == (way > 0):   # only this way does it pass the other bay
                        for o in ("sparrow", "billygoat", "lifter"): d = least(P, parked[o, 1 - bay][1]); other = min(other, (d[0], o, round(yaw)), key=lambda t: t[0])
                print(f"{name:10s} rolls out of bay {bay} and {'right' if way > 0 else 'left'}: least {best[0]:.2f} m to the hangar, its trolleys and men (its wheels at z {best[2]:.1f}, turned {best[1]})" + (f"; {other[0]:.2f} m to a {other[1]} in the next bay (turned {other[2]})" if other[1] else ""), flush=True); ok &= best[0] > .3 and other[0] > .3
    objs = fl.craft("sparrow", (0, 0, 0), 0.0, root, wear=False, pose={"door_l": 95, "door_r": -95}); pts = craft_points(objs, .03); mine, _ = tree_of(objs=objs)
    for what, busy, zs in (("rolling in under the tail", 0.0, [-.75 - .25 * i for i in range(1, 28)]), ("under the bay", 0.0, [-.75]), ("the bomb lifted to its hook", 1.0, [-.75])):
        best = (99, None)
        for z in zs:
            k = kit.Kit(0)
            with k.under(at(0, 0, z)): hangar_trolley_bigbomb(k)
            F = [([p + V((0, busy * k.parts[f[5] - 1]["amp"], 0)) for p in f[0]],) for f in k.faces if f[5] and k.parts[f[5] - 1]["type"] == OPEN] + [f for f in k.faces if not (f[5] and k.parts[f[5] - 1]["type"] == OPEN)]; t, v = tree_of(F); d = min(least(pts, t, -.1), least([(V(p), "trolley") for p in v], mine, .03), key=lambda q: q[0]); best = min(best, (d[0], z, d[1], d[2]), key=lambda q: q[0])
        print(f"big bomb's trolley, {what}: least {best[0]:.2f} m to the Sparrow ({best[2]}, at {tuple(round(c, 2) for c in best[3])}, the trolley's middle at z {best[1]:.2f})", flush=True); ok &= busy > 0 or best[0] > .05
    return ok


def men(k):
    """A man's bulk at every place a man stands."""
    for a in HEAD["crewAt"]:
        for x, y, z in a: k.box((x, y + .9, z), (.6, 1.8, .5), "belt", 0)
    for x, y, z in HEAD["winchAt"]:
        for u, _, w, _ in INFO["hangar_winch"]["menAt"]: k.box((x + u, y + .9, z + w), (.5, 1.8, .35), "belt", 0)


def placed(k, kind=None):
    """The hangar as it stands: with its winches, its lamps and a trolley at every stand (kind: all of that one)."""
    hangar(k); four = iter((hangar_trolley_bombs, hangar_trolley_belts, hangar_trolley_coal, hangar_trolley_rockets))
    for b, w, l, t in zip(BAYS, HEAD["winchAt"], HEAD["lampAt"], HEAD["trolleyAt"]):
        with k.under(at(*w)): hangar_winch(k)
        with k.under(at(*l)): hangar_lamp(k)
        for p in t:
            f = next(four)
            with k.under(at(*p)): (PLACES[kind] if kind else f)(k)


def eye_marks(k):
    """Where the clips put the men's hands at the winch, as small bright balls, to see that they meet the handles."""
    for x, y, z, _ in INFO["hangar_winch"]["menAt"]:
        for e in (-.1, .1): k.lathe([(0, -.04), (.04, 0), (0, .04)], (x + e, HUB, z + .49 + ARM), (0, 1, 0), "orange", 8)


def pictures(pics, only=None, root=None):
    """The hangar looked at from every side, its stages and states, for correcting it and for the review sheet."""
    import bpy
    import field_look as fl
    global CRAFT_ROOT; CRAFT_ROOT = root; want = lambda n: only is None or n in only.split(","); R = os.path.join(pics, "hangar_")
    if any(want(n) for n in ("front34", "front", "side", "back", "top", "in", "hero", "under", "carriers", "bags", "chute", "rack")):
        inner = {"in", "under", "hero", "chute", "rack"}; names = [n for n in ("front34", "front", "side", "back", "top", "carriers", "bags", "in", "hero", "under", "chute", "rack") if want(n)]
        fl.clear(); cam = fl.stage(sun=(30, 35)); mats = fl.materials(); fl.show(placed, mats, full=.95); fl.show(bs.strip_apron, mats, (0, 0, 21)); fl.show(bs.strip_lane, mats, (0, 0, 38)); fl.soldier(-3.2, 9.6, 20, y=DECK); fl.soldier(9.5, 8.0, 160, y=DECK); fl.soldier(5.6, -5.4, 90, y=DECK); fl.soldier(HOPPERS[1], -10.75, 180, y=TIP)
        def light(inside): o = bpy.data.objects["sun"]; o.rotation_euler = (math.radians(90 - (20 if inside else 30)), 0, math.radians(8 if inside else 35)); bpy.context.scene.view_settings.exposure = .9 if inside else 0.0   # a low sun straight in, the eye used to the dark
        for n in names:
            light(n in inner)
            if n == "front34": fl.look(cam, R + "front34.png", (0, 3.2, 1.5), 32, 24, 46, (1600, 1000))
            if n == "front": fl.look(cam, R + "front.png", (0, 4.0, 0), 0, 6, 36, (1600, 700))
            if n == "side": fl.look(cam, R + "side.png", (0, 4.0, 0), 90, 6, 32, (1400, 700))
            if n == "back": fl.look(cam, R + "back.png", (0, 3.6, 0), 205, 26, 44, (1600, 900))
            if n == "top": fl.look(cam, R + "top.png", (0, 0, 6), 0, 88, 46, (1300, 1200))
            if n == "carriers": fl.look(cam, R + "carriers.png", (9.6, 2.9, -10.4), 150, 24, 11, (1600, 900))
            if n == "bags": fl.look(cam, R + "bags.png", (0.2, 3.7, 4.6), 30, 22, 6.5, (1600, 900))
            if n == "in": fl.from_eye(cam, R + "in.png", (11.6, 1.9, 5.2), (4.4, 1.3, -8), (1600, 900), 68)
            if n == "hero": fl.from_eye(cam, R + "hero.png", (-11.8, 1.75, 12.8), (-3.2, 3.0, 0), (1600, 1000), 66)
            if n == "under": fl.from_eye(cam, R + "under.png", (-7.3, 1.75, 7.0), (2, 6.2, -5), (1600, 900), 75)
            if n == "chute": fl.from_eye(cam, R + "chute.png", (8.9, 1.8, -3.6), (11.7, 1.9, -8.6), (1600, 900), 60)
            if n == "rack": fl.from_eye(cam, R + "rack.png", (4.9, 1.75, -3.0), (1.6, .9, -6.6), (1600, 900), 64)
        bpy.context.scene.view_settings.exposure = 0.0
    if want("fit"):
        fl.clear(); cam = fl.stage(sun=(30, 35)); mats = fl.materials(); fl.show(placed, mats, full=.95); fl.show(bs.strip_apron, mats, (0, 0, 21)); fl.show(bs.strip_lane, mats, (0, 0, 38)); fl.craft("sparrow", (BAYS[0], DECK, PARK["sparrow"]), 0, CRAFT_ROOT); fl.craft("lifter", (BAYS[1], DECK, PARK["lifter"]), 0, CRAFT_ROOT, pose=POSES["lifter"][1][1]); fl.soldier(-2.6, 10.2, 20, y=DECK); fl.look(cam, R + "fit.png", (0, 3.0, 3.5), 24, 16, 38, (1600, 900)); fl.from_eye(cam, R + "fit_eye.png", (-12.6, 1.75, 15.5), (-5.2, 2.6, 2), (1600, 900), 62); fl.look(cam, R + "fit_top.png", (0, 0, 6), 0, 88, 46, (1300, 1200))
    if want("stages"):
        fl.clear(); cam = fl.stage(sun=(30, 35)); mats = fl.materials()
        for i, f in enumerate((hangar_stage_1, hangar_stage_2, hangar)): fl.show(f, mats, ((i - 1) * 34, 0, 0), full=.95)
        fl.look(cam, R + "stages.png", (0, 2, 0), 18, 30, 108, (2000, 760))
    if any(want(n) for n in ("states", "hurt", "burnt", "ruin")):
        fl.clear(); cam = fl.stage(sun=(30, 35)); mats = fl.materials()
        for i, f in enumerate((hangar_hurt, hangar_burnt, hangar_ruin)): fl.show(f, mats, ((i - 1) * 34, 0, 0), full=.3)
        for i in range(3): fl.soldier((i - 1) * 34 - 2.6, 10.6, 20, y=DECK)
        if want("states"): fl.look(cam, R + "states.png", (0, 2, 0), 18, 30, 108, (2000, 760))
        if want("hurt"): fl.look(cam, R + "hurt.png", (-34, 3, 1), 30, 22, 34, (1600, 900)); fl.from_eye(cam, R + "hurt_eye.png", (-34 + 9.2, 1.8, 5.6), (-34 + .8, 2.4, .4), (1600, 900), 66)
        if want("burnt"): fl.look(cam, R + "burnt.png", (0, 3, 1), 24, 24, 36, (1600, 900)); fl.from_eye(cam, R + "burnt_eye.png", (4.2, 1.8, 13.5), (7.5, 3.0, -2), (1600, 900), 70)
        if want("ruin"): fl.from_eye(cam, R + "ruin_eye.png", (34 + 6, 2, 15), (34 - .5, 1.9, -4), (1600, 900), 66); fl.look(cam, R + "ruin.png", (34, 1.5, -1), 20, 24, 34, (1600, 900)); fl.look(cam, R + "ruin_side.png", (34 + 3, 1.5, -2), 78, 7, 24, (1600, 800))
    if want("pieces"):
        fl.clear(); cam = fl.stage(sun=(34, 35)); mats = fl.materials(); x = -8.6
        for f, w in ((hangar_winch, 2.1), (hangar_lamp, 1.3), (hangar_trolley_bombs, 2.4), (hangar_trolley_bigbomb, 2.0), (hangar_trolley_coal, 2.0), (hangar_trolley_belts, 2.0), (hangar_trolley_rockets, 2.0)): x += w / 2; fl.show(f, mats, (x, 0, 0)); x += w / 2 + .1
        fl.look(cam, R + "pieces.png", (-1.1, .5, .2), 28, 26, 16, (2000, 800))
    if want("loads"):   # the wing trolley with the aircraft's own loads on its bed, and the winch with a man at each crank
        fl.clear(); cam = fl.stage(sun=(34, 35)); mats = fl.materials(); fl.show(hangar_winch, mats, (-3.0, 0, 0)); fl.show(eye_marks, mats, (-3.0, 0, 0)); fl.show(hangar_trolley_bombs, mats, (0, 0, 0), full=0); fl.show(hangar_trolley_bigbomb, mats, (2.6, 0, 0))
        for (x, _, z, yaw) in INFO["hangar_winch"]["menAt"]: fl.soldier(-3.0 + x, z, yaw)
        for (x, y, z), n in zip(LOAD, ("firebomb", "basket", "smoke", "firebomb", "bomb", "bomb")): fl.load("round_air_" + n, (x, y + RADIUS[n], z), root)
        fl.look(cam, R + "loads.png", (-.4, .7, 0), 30, 24, 8.6, (2000, 900))
    if want("bay"):     # the big bomb on its trolley under the Sparrow, its jacks down and up
        fl.clear(); cam = fl.stage(sun=(20, 14)); mats = fl.materials()
        for dx, up_ in ((0, 0.0), (13.0, 1.0)):
            fl.craft("sparrow", (dx, 0, 0), 0, root, pose={"door_l": 95, "door_r": -95}); fl.show(hangar_trolley_bigbomb, mats, (dx, 0, -.75), busy=up_)
        bpy.context.scene.view_settings.exposure = .7
        for n, dx in (("down", 0), ("up", 13.0)): fl.from_eye(cam, R + f"bay_{n}.png", (dx + 1.05, .62, 2.7), (dx - .05, .82, -.75), (1200, 800), 52)
        fl.from_eye(cam, R + "bay_tail.png", (2.4, 1.5, -8.6), (0, .7, -1.5), (1200, 800), 40)
    if want("levels"):
        fl.clear(); cam = fl.stage(sun=(30, 35)); mats = fl.materials()
        for i in range(3): fl.show(hangar, mats, ((i - 1) * 34, 0, 0), d=i, full=.95)
        fl.look(cam, R + "levels.png", (0, 2, 0), 18, 30, 108, (2000, 760))


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d; what = argv[0] if argv else "build"
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "build":
        names = [a for a in argv if a in PLACES] or list(PLACES)
        bad = []
        for n in names:
            k = kit.write(n, PLACES[n], INFO.get(n))[0]
            if n == "hangar_ruin": bad += stands(k)
        bad += ca.check_places(kit.PLACES, only=names)
        for n in names:   # war.json has no hangar row yet: the same rule, with the plan's own size
            if n.startswith("hangar") and n in ("hangar", "hangar_stage_1", "hangar_stage_2", "hangar_hurt", "hangar_burnt", "hangar_ruin"):
                head, pts = ca.read_place(os.path.join(kit.PLACES, n + ".place")); out = max(max(abs(x) - HW, abs(z) - HD) for x, y, z in pts); tall = max(y for x, y, z in pts)
                if out > .6 or tall > H + .3: bad.append(f"{n}.place: {out:.2f} m past its 30 x 22 m, {tall:.2f} m tall")
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(1 if bad else 0)
    if what == "fit": ok = fit_models(opt("--craft", kit.ROOT)); sys.stdout.flush(); os._exit(0 if ok else 1)
    if what == "card":
        pics = opt("--pics") or os.path.join(kit.ROOT, "assets", "ui", "cards"); import field_look as fl; cam = bw.card_stage(); mats = fl.materials(); bw.KINDS["_hangar"] = [placed, None]; bw.front34(cam, mats, "_hangar", os.path.join(pics, "building.hangar.png"), card=True)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
