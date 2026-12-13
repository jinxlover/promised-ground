"""v0.3.10 (art-field; plan E:/Dirtside-data/v0310-prep/20-aircraft-plan.md 4, GAME_BIBLE 8.57): the airstrip, true size, in pieces of 30 m.

    blender -b --factory-startup --python tools/blender/war/build_strip.py -- build [name ...] [--out DIR]
    blender -b --factory-startup --python tools/blender/war/build_strip.py -- card [--pics DIR]        building.airstrip.png

Space as every place: metres, X right, Y up. A strip runs along +Z: z -15 is the piece's end toward home, +15 its far end; x -12..12 the planks, 12..18 the rolled
shoulder on each side. y 0 is the levelled ground; the planks' top, the lane's, the apron's and the hangar's floor are all at DECK. The planks' picture is laid in whole
planks (0.5 m along the strip, 3 m across), so pieces, cells and looks meet plank to plank.

build writes into DIR (default assets/places):
  strip_a .. strip_d        the finished piece, four looks (the same joints, other planks and stones); edge lamps at each side's middle (the instance's lamp light lights them)
  strip_end                 the piece at an end of the strip: the white band and eight bars, a sill of lamps, the stone run-out past it. z -15 is the strip's end: turn it half round
                            for the far end
  strip_earth, strip_stone  building stages 1 and 2: cut and filled, staked; stone rolled in
  strip_laying              stage 3: the stone with planks that come one by one with Full (0 to 1), from the home end; the waiting stacks on the shoulders
  strip_broken, strip_lifted, strip_mended   whole pieces put together from the cells below (what a far view or a first version needs)
  strip_cell*, strip_side*  the same piece cut in squares of 6 m (6 across by 5 along), for drawing a broken piece exactly where it was hit: strip_cell (whole), _hole (a hole in
                            its middle, planks curled back), _torn and _torn_end (the +Z or +X edge torn by a big
                            hole whose middle is the next cell), _gone (that next cell), _mended, _mended_2, _lifted; strip_side (the shoulder, its planks at -X;
                            turn it half round for the other side), strip_side_hole
  strip_cell_bars, _2       a whole cell of the end's first and second row, with its share of the white band and bars (-Z is the end; turn it half round for the far end)
  strip_cell_line, _a, _b   a whole cell left of the middle line (-X), with its half of that line at its +X edge: all its length, its last quarter (+Z), its first; turned half round for the right
  strip_cell_lane           a whole cell of a lane's inner row, with its dash of the lane's line. On a lane every cell is drawn a quarter turn round (its planks lie across it); the dash then lies along it
  strip_lane_side           6 m of a lane's edge toward the strip, in the lane's own frame (x -3..3, z 5..8.7): the edge iron, and the stone over the strip's shoulder
  strip_sill                what lies past the end's planks: the iron sill, its eight lamps, the stone run out
  strip_lamp, strip_crossing   one edge lamp on its own; the crossing post (its lamp, and a board that slides up with Busy)
  strip_lane                30 m of the lane between the shoulder and the aprons (x -15..15 along the strip, z -7..7, +Z toward the strip)
  strip_link, _2            planks laid over the right (_2: the left) shoulder of the home end's piece, so a craft can roll between the lane and the strip
  strip_apron, _2           30 by 20 m before a hangar (x -15..15, z -10..10, +Z toward the strip); its lines curve to +X, toward home for a hangar on the strip's left (-X);
                            _2 curves the other way, for one on its right
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(os.path.dirname(HERE), "humans")); sys.path.insert(0, os.path.dirname(HERE))
import build_war as bw  # noqa: E402
import check_assets as ca  # noqa: E402
import kit  # noqa: E402
from kit import V, at, rot, STACK, OPEN  # noqa: E402

near = bw.near
LONG, HALF, WIDE, EDGE = 30.0, 15.0, 12.0, 18.0     # a piece's length, half of it, half the planks' width, half of all that is levelled
DECK = .12                                          # the planks' top above the levelled ground
BED = DECK - .05                                    # the stone between and under them
CELL = 6.0
HOME = -HALF


# ------------------------------------------------------------------------------------------------ surfaces

def up(q):
    """The corners in the order that faces them upward."""
    q = [V(p) for p in q]; n = V((0, 0, 0))
    for i in range(1, len(q) - 1): n += (q[i] - q[0]).cross(q[i + 1] - q[0])
    return q if n.y > 0 else q[::-1]


def sheet(k, x0, x1, z0, z1, y, layer, du=0.0, dv=0.0, nx=1, nz=1, soot=None, wear=None, ys=None, turn=False):
    """A level surface in nx by nz squares, its picture in plain metres moved by whole planks (du, dv). soot, wear: f(x, z) for each square; ys: f(x, z) for each corner.
    turn: the planks lie along z instead."""
    h = ys or (lambda x, z: y); old = k.soot
    for j in range(nz):
        for i in range(nx):
            a, b = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx; c, d = z0 + (z1 - z0) * j / nz, z0 + (z1 - z0) * (j + 1) / nz
            if soot: k.soot = old + soot((a + b) / 2, (c + d) / 2)
            q = [(a, c), (a, d), (b, d), (b, c)]
            k.face([(x, h(x, z), z) for x, z in q], layer, wear((a + b) / 2, (c + d) / 2) if wear else 0.0, uv=[(z + du, x + dv) if turn else (x + du, z + dv) for x, z in q], split=False)
    k.soot = old


def rubbed(x, z, seed=0):
    """Where wheels run: the middle eight metres darker with rubber and oil."""
    s = math.exp(-(x / 4.2) ** 2); return .10 + .30 * s + .05 * math.sin(z * .21 + seed) * s


def stones(k, r, n, x0, x1, z0, z1, y=.0, s0=.06, s1=.2, layer="ballast"):
    """Loose stones that rolled off: lumps of four faces, half sunk."""
    for _ in range(n):
        x, z, s, a = r.uniform(x0, x1), r.uniform(z0, z1), r.uniform(s0, s1), r.uniform(0, 6.28); top = V((x + r.uniform(-.2, .2) * s, y + s * r.uniform(.45, .8), z + r.uniform(-.2, .2) * s)); m = 4 if k.d == 0 else 3
        ring = [V((x + math.cos(a + i * 6.283 / m) * s * r.uniform(.7, 1.1), y - .02, z + math.sin(a + i * 6.283 / m) * s * r.uniform(.7, 1.1))) for i in range(m)]
        if k.d == 0 and s > .13:   # a lump: broken flat on top
            cap = [p.lerp(top, r.uniform(.45, .7)) + V((0, s * r.uniform(.12, .3), 0)) for p in ring]
            for i in range(m): j = (i + 1) % m; k.face([ring[j], ring[i], cap[i]], layer, 0, split=False); k.face([ring[j], cap[i], cap[j]], layer, 0, split=False)
            k.face(up(cap[:3]), layer, 0, split=False); k.face(up([cap[0], cap[2], cap[3]]), layer, 0, split=False); continue
        for i in range(m): k.face([ring[(i + 1) % m], ring[i], top], layer, 0, split=False)


def shoulder_y(x):
    """The rolled shoulder falls away from the edge iron to the ground."""
    t = (min(abs(x), 17.6) - WIDE) / (17.6 - WIDE); return .02 + BED * (1 - max(0.0, t) ** 1.4)


def shoulder(k, s, z0, z1, r, du=0.0, dv=0.0):
    """One side's rolled stone from the edge iron out to a ragged edge on the ground."""
    nz = max(1, round((z1 - z0) / near(k, 3.75, 7.5, 30.0))); xs = near(k, (12.0, 13.8, 15.8, 17.6), (12.0, 15.0, 17.6), (12.0, 17.6)); zs = [z0 + (z1 - z0) * j / nz for j in range(nz + 1)]
    def ragged(z): return .45 * math.sin(z * 1.7 + s) * math.sin(z * .9 + 2.0 * s) if k.d < 2 and z0 < z < z1 else 0.0
    for j in range(nz):
        for i in range(len(xs) - 1):
            a, b, c, d = xs[i], xs[i + 1], zs[j], zs[j + 1]
            e = lambda x, z: (s * (x + (ragged(z) if x == xs[-1] else 0.0)), shoulder_y(x), z); q = up([e(a, c), e(a, d), e(b, d), e(b, c)])
            k.soot = (.0, .05, .16)[min(i, 2)] if k.d < 2 else .05; k.face(q, "ballast", uv=[(p[0] + du, p[2] + dv) for p in q], split=False)
        if k.d < 2:
            o = lambda z: V((s * (xs[-1] + ragged(z)), .02, z)); w = lambda z: V((s * (xs[-1] + .35 + ragged(z)), -.02, z)); k.soot = .25; k.face(up([o(zs[j]), o(zs[j + 1]), w(zs[j + 1]), w(zs[j])]), "ballast", split=False)
    k.soot = 0.0


def edge_iron(k, s, z0, z1):
    """The angle iron along the planks' ends: 6 m lengths, each spiked down, fish plates at the joints."""
    if k.d == 2: k.box((s * (WIDE + .1), DECK * .5 + .02, (z0 + z1) / 2), (.22, DECK + .04, z1 - z0), "iron", 0, sides="xXY"); return
    n = max(1, round((z1 - z0) / 6.0)); L = (z1 - z0) / n
    for i in range(n):
        zc = z0 + L * (i + .5); k.box((s * (WIDE + .11), DECK / 2 + .02, zc), (.20, DECK + .05, L - .03), "iron", .015, sides="xXYzZ" if k.d == 0 else "xXY", wear=.7)
        if k.d == 0:
            for t in (-.33, .33): k.box((s * (WIDE + .10), DECK + .06, zc + t * L), (.06, .035, .06), "steel", 0, sides="xXYzZ")
            k.box((s * (WIDE + .215), DECK / 2 + .02, z0 + L * i), (.025, .10, .5), "steel", 0, sides="xXYzZ")


def lamp(k, x, z, y=0.0):
    """An edge lamp: a squat iron dome, slits of glass round it, knee high."""
    n = near(k, 12, 12, 0)
    if k.d == 2: k.box((x, y + .2, z), (.4, .4, .4), "glow", 0, sides="Y"); return
    k.lathe([(.42, 0), (.40, .07), (.24, .13)], (x, y, z), (0, 1, 0), "iron", n, wear=[.3, .5]); k.lathe([(.235, .12), (.235, .27)], (x, y, z), (0, 1, 0), "glow", n)
    k.lathe([(.235, .26), (.31, .28), (.22, .40), (0, .45)], (x, y, z), (0, 1, 0), "iron", n, wear=[.0, .9, .5])
    if k.d == 0:
        for i in range(3): a = i * 2.094 + .5; k.bar((x + .25 * math.cos(a), y + .10, z + .25 * math.sin(a)), (x + .25 * math.cos(a), y + .30, z + .25 * math.sin(a)), .07, .05, "iron")
    k.light((x, y + .2, z), .9, 3.2)


# ------------------------------------------------------------------------------------------------ the finished piece

LOOKS = {"a": (0.0, 0.0, 11), "b": (3.0, 2.0, 23), "c": (0.0, 4.0, 37), "d": (3.0, 5.0, 53)}   # each look's planks moved by whole planks (an even number of rows keeps the joints)


def lift_of(k): return DECK + (.004, .02, .03)[k.d]      # paint over the planks: thin near, clear of them far off where the depth is coarser


def deck(k, du, dv, z0=-HALF, z1=HALF, seed=0):
    n = near(k, 8, 4, 1); m = max(1, round((z1 - z0) / near(k, 5.0, 10.0, 30.0)))
    sheet(k, -WIDE, WIDE, z0, z1, DECK, "plank", du, dv, n, m, soot=(lambda x, z: rubbed(x, z, seed)) if k.d < 2 else (lambda x, z: .22))


def dash(k, du, dv, z0=-4.5, z1=4.5):
    """The centre line: the very planks, painted."""
    sheet(k, -.5, .5, z0, z1, lift_of(k), "plankwhite", du, dv, 1, near(k, 2, 1, 1), soot=lambda x, z: .12)


def whole(k, look="a", lamps=True, line=True):
    du, dv, seed = LOOKS[look]; r = random.Random(seed); deck(k, du, dv, seed=seed)
    if line: dash(k, du, dv)
    for s in (-1, 1):
        shoulder(k, s, -HALF, HALF, r, du=r.random() * 3, dv=r.random() * 3); edge_iron(k, s, -HALF, HALF)
        if lamps: lamp(k, s * (WIDE + .85), 0.0, shoulder_y(WIDE + .85) - .01)
        stones(k, r, near(k, 12, 4, 0), s * 15.5, s * 18.2, -HALF + .4, HALF - .4, 0, .05, .13)
    stones(k, r, near(k, 8, 0, 0), -11, 11, -14, 14, DECK, .02, .05)


def strip_a(k): whole(k, "a")
def strip_b(k): whole(k, "b")
def strip_c(k): whole(k, "c")
def strip_d(k): whole(k, "d")


def sill(k):
    """Past the end's planks: a sill of iron with lamps along it, the stone run out."""
    k.box((0, DECK / 2, HOME - .12), (2 * WIDE + .5, DECK + .03, .24), "iron", .015, sides="xXYz", wear=.7)
    n = near(k, 8, 2, 1); h = lambda z: BED * max(0.0, 1 + (z - HOME + .2) / 4.8)
    for i in range(n):
        a, b = -EDGE + 36.0 * i / n, -EDGE + 36.0 * (i + 1) / n
        for c, d in ((HOME - 2.6, HOME), (HOME - 5.0, HOME - 2.6)) if k.d < 2 else ((HOME - 5.0, HOME),): k.soot = .08; k.face([(a, h(c), c), (a, h(d), d), (b, h(d), d), (b, h(c), c)], "ballast", split=False)
    k.soot = 0
    for i in range(8):
        x = (i - 3.5) * 3.2
        if k.d < 2: lamp(k, x, HOME - .75, BED - .02)
    stones(k, random.Random(5), near(k, 20, 5, 0), -18, 18, HOME - 5.6, HOME - 3.6)


def strip_sill(k): sill(k)


def strip_end(k):
    """The end: a white band and eight bars on the planks, and what lies past them."""
    whole(k, "a", line=False); e = lift_of(k); dash(k, 0, 0, 6.0, 15.0)
    sheet(k, -WIDE, WIDE, HOME + .5, HOME + 1.5, e, "plankwhite", 0, 0, near(k, 8, 4, 1), 1, soot=lambda x, z: .10 + .15 * math.exp(-(x / 4) ** 2))
    for i in range(8): x = (i - 3.5) * 3.0; sheet(k, x - .75, x + .75, -12.5, -3.5, e, "plankwhite", 0, 0, 1, near(k, 3, 1, 1), soot=lambda x_, z: .08 + .28 * math.exp(-(x_ / 4) ** 2))
    sill(k)


# ------------------------------------------------------------------------------------------------ building it

def stake(k, x, z, h=.9, lean=0.0):
    with k.under(at(x, 0, z) @ rot("Z", lean)):
        k.box((0, h / 2 - .1, 0), (.05, h + .2, .05), "timber", 0, sides="xXzZY"); k.box((0, h - .08, 0), (.07, .16, .07), "orange", 0, sides="xXzZY")


def strip_earth(k):
    """Stage 1: the ground cut and filled to its plane, raked, the edge stakes in and a string along them, spoil left in windrows."""
    r = random.Random(3); n = near(k, 9, 5, 1); m = near(k, 8, 4, 1)
    def bump(x, z): return .035 + (.025 * math.sin(x * 2.1 + z * .3) + .02 * math.sin(z * 1.3 + x * .7) if k.d < 2 and abs(x) < EDGE - .5 and abs(z) < HALF - .1 else 0.0)
    sheet(k, -EDGE, EDGE, -HALF, HALF, .04, "earth", 0, 0, n, m, ys=bump, soot=lambda x, z: .08 + .10 * (math.sin(x * 1.9 + z * .2) > .2))
    for s in (-1, 1):
        nw = near(k, 10, 4, 1); L = 30.0 / nw; hh = lambda j: .30 + .14 * math.sin(j * 2.3 + s) if 0 < j < nw else .3
        for j in range(nw):   # the windrow at the edge
            a, b, top, w = -HALF + L * j, -HALF + L * (j + 1), s * (EDGE - .5), s * .9
            k.face(up([(top - w, .03, a), (top - w, .03, b), (top, hh(j + 1), b), (top, hh(j), a)]), "earth", split=False); k.face(up([(top, hh(j), a), (top, hh(j + 1), b), (top + w, -.02, b), (top + w, -.02, a)]), "earth", split=False)
        if k.d < 2:
            for z in (-12, -6, 0, 6, 12) if k.d == 0 else (-12, 0, 12): stake(k, s * (WIDE + .2), z, .9, r.uniform(-6, 6))
            if k.d == 0: k.bar((s * (WIDE + .2), .72, -15), (s * (WIDE + .2), .72, 15), .012, .012, "burlap")
    stones(k, r, near(k, 46, 8, 0), -17, 17, -14.5, 14.5, .03, .06, .18, "earth")
    if k.d == 0:   # a barrow run of timber planks
        k.soot = .6
        for i in range(4): k.box((0, 0, 0), (.28, .05, 3.0), "timber", .01, at(-3 + r.uniform(-.1, .1), .10, -11 + i * 3.1) @ rot("Y", r.uniform(-3, 3)))
        k.soot = 0


def roller(k, x, z, yaw):
    """A hand roller: a stone-filled iron drum in a frame with a long cross bar for six men."""
    with k.under(at(x, BED, z) @ rot("Y", yaw)):
        k.cyl((-.8, .55, 0), (.8, .55, 0), .55, "iron", near(k, 18, 14, 10), bevel=.02); k.box((-.86, .55, .5), (.06, .1, 1.5), "steel", .01); k.box((.86, .55, .5), (.06, .1, 1.5), "steel", .01); k.box((0, .55, 1.22), (1.78, .1, .08), "steel", .01)
        k.bar((0, .55, 1.25), (0, 1.0, 2.9), .08, .08, "timber"); k.cyl((-1.1, 1.0, 2.9), (1.1, 1.0, 2.9), .035, "timber", 8)
        if k.d == 0: k.box((0, 1.14, 0), (1.0, .05, .5), "timber", .01)


def bed(k):
    n = near(k, 8, 4, 1); sheet(k, -WIDE, WIDE, -HALF, HALF, BED, "ballast", 1.0, .5, n, near(k, 6, 3, 1), soot=lambda x, z: .04 + .07 * (int((x + 30) / 1.6) % 2))


def strip_stone(k):
    """Stage 2: the stone in and rolled, tips of it still waiting in heaps, the roller standing where they left it."""
    r = random.Random(9); bed(k)
    for s in (-1, 1): shoulder(k, s, -HALF, HALF, r); stones(k, r, near(k, 18, 4, 0), s * 15.5, s * 18.2, -14.6, 14.6)
    if k.d < 2:
        roller(k, 4.5, 8.5, 8)
        for x, z, a in ((-8.5, 11.0, 1.5), (-4.6, 12.4, 1.2), (-11.0, 7.4, 1.05)) if k.d == 0 else ((-8.5, 11.0, 1.5),):
            k.lathe([(a, 0), (a * .62, a * .32), (a * .22, a * .52), (0, a * .56)], (x, BED - .03, z), (0, 1, 0), "ballast", near(k, 14, 10, 8)); stones(k, r, near(k, 9, 0, 0), x - a * 1.3, x + a * 1.3, z - a * 1.3, z + a * 1.3, BED)
        if k.d == 0:
            for s in (-1, 1):
                for z in (-12, 0, 12): stake(k, s * (WIDE + .2), z, .8, 3 * s)


def stack_of(k, x, z, n, yaw=0.0):
    """A waiting stack of planks on two timbers, strapped."""
    with k.under(at(x, shoulder_y(15.0), z) @ rot("Y", yaw)):
        for q in (-.9, .9): k.box((q, .05, 0), (.12, .10, 1.2), "timber", .01)
        m = n if k.d == 0 else 1; h = .055 * n / m
        for i in range(m): k.box((0, .10 + h * (i + .5), 0), (3.0, h - .012, 1.0), "plank", 0, rot("Y", (i * 37 % 5 - 2) * .5), sides="xXYzZ")
        if k.d == 0:
            for q in (-.8, .8): k.box((q, .10 + .0275 * n, 0), (.05, .055 * n + .02, 1.04), "steel", 0, sides="xXYzZ")


def strip_laying(k):
    """Stage 3: the planks go down one by one from the home end (a STACK part: Full 0 none, 1 all), the stacks they come from wait on the shoulders."""
    r = random.Random(13); bed(k)
    for s in (-1, 1):
        shoulder(k, s, -HALF, HALF, r); stones(k, r, near(k, 4, 3, 0), s * 16, s * 18.2, -14.6, 14.6)
        if k.d < 2:
            for z in (-9, 1.5, 11): stack_of(k, s * 15.0, z, 8 if z < 5 else 13, 90 + 4 * s)
    if k.d == 0:
        k.soot = .6
        for x, z in ((-13.1, -3.5), (13.0, 5.2)): k.cyl((x, BED, z), (x, BED + .42, z), .17, "timber", 10, caps=False); k.lathe([(.17, 0), (0, .06)], (x, BED + .36, z), (0, 1, 0), "iron", 10)   # kegs of spikes
        k.soot = 0
    k.moving(STACK); rows = near(k, 60, 20, 5); dz = LONG / rows; wide = near(k, 3.0, 6.0, 24.0); all_ = []
    for j in range(rows):
        half = 1.5 if j % 2 and k.d == 0 else 0.0; x = -WIDE
        while x < WIDE - .01: b = min(WIDE, -WIDE + half + wide * (math.floor((x + WIDE - half) / wide + 1e-6) + 1)); all_.append((x, b, -HALF + dz * j, j)); x = b
    for i, (a, b, z, j) in enumerate(all_):
        k.step = (i + .5) / len(all_); q = [(a, z), (a, z + dz), (b, z + dz), (b, z)]; k.soot = .04 * ((j * 7 + int(a)) % 3); k.face([(x, DECK, z_) for x, z_ in q], "plank", 0, uv=q, split=False)
        if k.d == 0: k.face([(a, BED - .01, z + dz), (b, BED - .01, z + dz), (b, DECK, z + dz), (a, DECK, z + dz)], "iron", .4, split=False)
    k.soot = 0; k.still()


# ------------------------------------------------------------------------------------------------ hit, mended, stolen: cells of 6 m

def curl(k, r, x0, x1, zc, gone, du, dv):
    """One plank (its length along x) with what the blast left of it. gone(x, z): how far inside the hole a point is (m, under 0 outside). The ends at the hole are curled up and
    back, twisted and scorched."""
    n = max(1, round((x1 - x0) / near(k, .25, .75, 1.5))); pts = [x0 + (x1 - x0) * i / n for i in range(n + 1)]; tw = r.uniform(-.6, .6); rise = r.uniform(.45, 1.3); jag = r.uniform(-.25, .25); reach = r.uniform(.9, 1.5)
    inner = gone(x0, zc) + jag > 0 and gone(x1, zc) + jag > 0
    if inner: return
    def place(x, z):
        g = gone(x, zc) + jag; d = max(0.0, reach + g); back = d * d * .18 * rise; s = 1 if gone(x + .05, zc) > gone(x - .05, zc) else -1; return V((x - s * back, DECK + .002 + rise * d * d * .62 + (z - zc) * tw * d * (1 if d > 0 else 0), z)), d
    for a, b in zip(pts, pts[1:]):
        if gone((a + b) / 2, zc) + jag > 0: continue
        c = ((a, zc - .245), (a, zc + .245), (b, zc + .245), (b, zc - .245)); w = [place(*p) for p in c]; q = [p for p, _ in w]; dm = max(d for _, d in w); k.soot = min(.8, .2 + dm * .40); uv = [(p[0] + du, p[1] + dv) for p in c]; k.face(q, "plank", min(.45, dm * .3), uv=uv, split=False)
        if k.d == 0 and dm > .25:   # its thickness and its underside, seen where it stands up
            e = V((0, -.03, 0))
            for i, j in ((1, 2), (3, 0)): k.face([q[i] + e, q[j] + e, q[j], q[i]], "iron", .5, split=False)
            k.face([p + e for p in q[::-1]], "plank", 0, uv=uv[::-1], split=False)
    k.soot = 0


def bowl(x, z, hx, hz, rad, top=BED):
    """The stone's height in and round a big hole, the same from every cell it reaches into."""
    d = rad - math.hypot(x - hx, z - hz) + .14 * math.sin(math.atan2(z - hz, x - hx) * 6.0); return top if d <= 0 else max(-.75 - .06 * math.cos((x - hx) * 2.3) * math.cos((z - hz) * 1.9), top - d * .62)


def bowl_grid(k, x0, x1, z0, z1, hx, hz, rad, top=None):
    m = near(k, 12, 6, 2); top = top or (lambda x, z: BED); P = lambda x, z: V((x, bowl(x, z, hx, hz, rad, top(x, z)), z))
    for i in range(m):
        for j in range(m):
            a, b = x0 + (x1 - x0) * i / m, x0 + (x1 - x0) * (i + 1) / m; c, d = z0 + (z1 - z0) * j / m, z0 + (z1 - z0) * (j + 1) / m; f = [P(a, c), P(a, d), P(b, d), P(b, c)]; y = sum(p.y for p in f) / 4
            k.soot = .2 if y > 0 else .5 if y > -.45 else .68; lay = "ballast" if y > -.45 else "earth"
            if max(p.y for p in f) - min(p.y for p in f) < .01: k.face(f, lay, split=False)
            else: k.face(f[:3], lay, split=False); k.face([f[0], f[2], f[3]], lay, split=False)
    k.soot = 0


def hole_bed(k, r, x0, x1, z0, z1, hx, hz, rad, deep=.55, top=None):
    """A stone bed with a hole through it: from the cell's edge to the rim, slumping down, earth below. top(x, z): the bed's height (BED)."""
    top = top or (lambda x, z: BED); n = near(k, 20, 12, 6); R = [rad * r.uniform(.88, 1.12) for _ in range(n)]
    def reach(a):
        c, s = math.cos(a), math.sin(a); return max(0.0, min((x1 - hx) / c if c > 1e-6 else (x0 - hx) / c if c < -1e-6 else 1e9, (z1 - hz) / s if s > 1e-6 else (z0 - hz) / s if s < -1e-6 else 1e9))
    P = lambda a, f, y=None: V((hx + math.cos(a) * f, top(hx + math.cos(a) * f, hz + math.sin(a) * f) if y is None else y, hz + math.sin(a) * f))
    if not (x0 < hx < x1 and z0 < hz < z1):   # the hole's middle lies in the next cell: a grid pressed down where the hole is (bowl)
        bowl_grid(k, x0, x1, z0, z1, hx, hz, rad, top); return
    for i in range(n):
        a0, a1 = i * 2 * math.pi / n, (i + 1) * 2 * math.pi / n; ra, rb = R[i], R[(i + 1) % n]; out = [P(a0, reach(a0))]
        for cx, cz in ((x1, z1), (x0, z1), (x0, z0), (x1, z0)):
            a = math.atan2(cz - hz, cx - hx) % (2 * math.pi)
            if a0 < a < a1: out.append(V((cx, top(cx, cz), cz)))
        out.append(P(a1, reach(a1))); rim = lambda a, f: P(a, f) + V((0, .03, 0)); full = [rim(a1, rb), rim(a0, ra)] + out; k.soot = .22
        for m in range(1, len(full) - 1): k.face(up([full[0], full[m], full[m + 1]]), "ballast", split=False)
        k.soot = .5; k.face(up([rim(a0, ra), P(a0, ra * .72, -deep * .55), P(a1, rb * .72, -deep * .55), rim(a1, rb)]), "ballast", split=False)
        k.soot = .7; k.face(up([P(a0, ra * .72, -deep * .55), P(a0, ra * .4, -deep), P(a1, rb * .4, -deep), P(a1, rb * .72, -deep * .55)]), "earth", split=False); k.face(up([V((hx, -deep * 1.1, hz)), P(a0, ra * .4, -deep), P(a1, rb * .4, -deep)]), "earth", split=False)
    k.soot = 0


def rows_of(x0, x1, z0, z1, gx=0.0, gz=0.0):
    """The planks that lie in a cell: (x from, x to, middle z), cut at its sides, joints where the picture has them (gx, gz: what the picture is moved by)."""
    out = []; n = round((z1 - z0) / .5)
    for j in range(n):
        z = z0 + .5 * (j + .5); row = math.floor((z + gz) / .5); off = 1.5 * (row % 2); a = x0
        while a < x1 - .01: b = min(x1, off + 3.0 * (math.floor((a + gx - off) / 3.0 + 1e-6) + 1) - gx); out.append((a, b, z)); a = b
    return out


def flat_plank(k, a, b, z, du, dv, soot, wear=0.0, y=DECK):
    uv = [(a + du, z - .25 + dv), (a + du, z + .25 + dv), (b + du, z + .25 + dv), (b + du, z - .25 + dv)]; k.soot = soot; k.face([(a, y, z - .25), (a, y, z + .25), (b, y, z + .25), (b, y, z - .25)], "plank", wear, uv=uv, split=False); k.soot = 0


def blown_cell(k, hx, hz, rad, seed, du=3.0, dv=3.0):
    """A deck cell (6 m, its middle at the origin) with a hole at (hx, hz)."""
    r = random.Random(seed); c = CELL / 2
    def gone(x, z): return rad - math.hypot(x - hx, (z - hz) * 1.05) + .25 * math.sin(x * 3.1 + seed) * math.sin(z * 4.3 + seed)
    hole_bed(k, r, -c, c, -c, c, hx, hz, rad * .93)
    if k.d == 2:
        for x0, x1, z0, z1 in ((-c, c, -c, hz - rad * .8), (-c, c, hz + rad * .8, c), (-c, hx - rad * .8, hz - rad * .8, hz + rad * .8), (hx + rad * .8, c, hz - rad * .8, hz + rad * .8)):
            x0, x1, z0, z1 = max(x0, -c), min(x1, c), max(z0, -c), min(z1, c)
            if x1 - x0 > .1 and z1 - z0 > .1: sheet(k, x0, x1, z0, z1, DECK, "plank", du, dv, soot=lambda x, z: .35)
        return
    for a, b, z in rows_of(-c, c, -c, c, du, dv):
        if math.hypot(max(a - hx, hx - b, 0), z - hz) > rad + 1.7: flat_plank(k, a, b, z, du, dv, .22)
        else: curl(k, r, a, b, z, gone, du, dv)
    stones(k, r, near(k, 30, 8, 0), -c, c, -c, c, DECK, .04, .15)
    k.soot = .3; stones(k, r, near(k, 9, 2, 0), -c, c, -c, c, DECK, .10, .26, "earth"); k.soot = 0   # clods of what was under it


def flung(k, x, z, y, yaw, tilt, bend=.5):
    """A whole plank thrown clear, bent in the middle."""
    with k.under(at(x, y, z) @ rot("Y", yaw) @ rot("X", tilt)):
        n = near(k, 6, 3, 1); P = [V((-1.5 + 3.0 * i / n, bend * (-1.0 + 2.0 * i / n) ** 2, 0)) for i in range(n + 1)]; k.soot = .35
        for p, q in zip(P, P[1:]):
            c = [p + V((0, 0, -.25)), p + V((0, 0, .25)), q + V((0, 0, .25)), q + V((0, 0, -.25))]; u = [(v.x, v.z + .25) for v in c]; k.face(c, "plank", .3, uv=u, split=False); e = V((0, -.03, 0)); k.face([v + e for v in c[::-1]], "plank", 0, uv=u[::-1], split=False)
            if k.d == 0: k.face([c[1] + e, c[2] + e, c[2], c[1]], "iron", .5, split=False); k.face([c[3] + e, c[0] + e, c[0], c[3]], "iron", .5, split=False)
        k.soot = 0


def strip_cell(k):
    sheet(k, -3, 3, -3, 3, DECK, "plank", 3, 3, near(k, 2, 1, 1), near(k, 2, 1, 1), soot=lambda x, z: .22)
    if k.d < 2: k.box((0, .04, 0), (6, .158, 6), "iron", 0, sides="xXzZ") if k.d else k.box((0, .03, 0), (5.998, .178, 5.998), "iron", 0, sides="xXzZ")   # its edge, seen where the next cell is torn open
def painted(k, *marks):
    """A whole cell with white paint on its planks: (x0, x1, z0, z1) each."""
    strip_cell(k)
    for x0, x1, z0, z1 in marks: sheet(k, x0, x1, z0, z1, lift_of(k), "plankwhite", 3, 3, 1, 1, soot=lambda x, z: .16)
def strip_cell_bars(k): painted(k, (-3, 3, -2.5, -1.5), (-2.25, -.75, -.5, 3), (.75, 2.25, -.5, 3))
def strip_cell_bars_2(k): painted(k, (-2.25, -.75, -3, 2.5), (.75, 2.25, -3, 2.5))
def strip_cell_line(k): painted(k, (2.5, 3, -3, 3))
def strip_cell_line_a(k): painted(k, (2.5, 3, 1.5, 3))
def strip_cell_line_b(k): painted(k, (2.5, 3, -3, -1.5))
def strip_cell_lane(k): painted(k, (1.75, 2.25, -2.25, 2.25))
def strip_cell_hole(k): blown_cell(k, .1, -.15, 1.75, 4)
BIG = 4.0   # a big hole's radius: its middle is the middle of the cell that is gone
def strip_cell_torn(k): blown_cell(k, 0, CELL, BIG, 6)        # the +Z side opens into the hole next door
def strip_cell_torn_end(k): blown_cell(k, CELL, 0, BIG, 8)    # the +X side


def strip_cell_gone(k):
    """The middle of a big hole: no planks left lying, a bowl of stone and earth (over a crater the ground already shows, this one need not be drawn)."""
    r = random.Random(17); bowl_grid(k, -3, 3, -3, 3, 0, 0, BIG * .93)
    if k.d == 2: return
    for x, z, yaw, t in ((-.9, .5, 35, 14), (1.5, -1.0, -50, -12)): flung(k, x, z, -.62, yaw, t, .4)
    k.soot = .4; stones(k, r, near(k, 18, 6, 0), -2.1, 2.1, -2.1, 2.1, -.78, .12, .38, "earth"); stones(k, r, near(k, 22, 4, 0), -2.2, 2.2, -2.2, 2.2, -.78, .06, .2); k.soot = 0


def mended(k, seed, n, L0, cx=0.0, cz=0.0):
    """Filled, tamped and planked over: a square of new planks, unrubbed, not quite true, spiked through two timbers; fresh stone in the gap round it."""
    r = random.Random(seed); c = 3.0; w = n * .525 / 2
    if k.d == 2: sheet(k, -c, c, -c, c, DECK, "plank", 3, 3, soot=lambda x, z: .22); sheet(k, cx - w, cx + w, cz - L0, cz + L0, DECK + .05, "plank", 0, 1, turn=True); return
    sheet(k, -c, c, -c, c, BED, "ballast", 1, 2, near(k, 2, 1, 1), near(k, 2, 1, 1))
    for a, b, z in rows_of(-c, c, -c, c, 3, 3):
        for x0, x1 in ((a, min(b, cx - w - .05 + .25 * math.sin(z * 5))), (max(a, cx + w + .05 + .25 * math.sin(z * 4)), b)) if abs(z - cz) < L0 + .2 else ((a, b),):
            if x1 - x0 > .08: flat_plank(k, x0, x1, z, 3, 3, .22)
    for i in range(n):   # the new planks lie along the strip, across the old: quicker to lay over a hole
        x = cx - w + .2625 + i * .525 + r.uniform(-.02, .02); y = DECK + .035 + r.uniform(0, .02); m = at(x, 0, cz + r.uniform(-.12, .12)) @ rot("Y", r.uniform(-1.8, 1.8)); L = L0 + r.choice((-.05, 0, .05)); t = 1.5 * (i % 2); dv = .5 * i
        P = [m @ V(p) for p in ((-.25, y, -L), (-.25, y, L), (.25, y, L), (.25, y, -L))]; k.face(P, "plank", .3, uv=[(-L + t, dv + .5), (L + t, dv + .5), (L + t, dv), (-L + t, dv)], split=False)
        if k.d == 0:
            e = V((0, -.045, 0))
            for a, b in ((0, 1), (1, 2), (2, 3), (3, 0)): k.face([P[a] + e, P[b] + e, P[b], P[a]], "iron", .6, split=False)
            for z in (cz - L0 * .68, cz + L0 * .68): k.box((x, y + .02, z), (.07, .04, .07), "steel", 0, sides="xXYzZ")
    k.soot = .8
    for z in (cz - L0 - .13, cz + L0 + .14):
        k.box((0, 0, 0), (2 * w + .3, .10, .16), "timber", .015, at(cx, DECK + .05, z) @ rot("Y", r.uniform(-1, 1)), sides="xXYzZ", wear=.2)
        if k.d == 0:
            for q in (-.85, -.3, .35, .9): k.box((cx + q * w, DECK + .12, z), (.06, .05, .06), "steel", 0, sides="xXYzZ")
    k.soot = 0
    stones(k, r, near(k, 34, 8, 0), -2.7, 2.7, -2.7, 2.7, DECK, .03, .09)


def strip_cell_mended(k): mended(k, 12, 8, 2.0)
def strip_cell_mended_2(k): mended(k, 27, 5, 1.5, .55, -.7)


def strip_cell_lifted(k):
    """Stolen: the bed with the planks' prints in it, most of the spikes standing, one plank dropped, one not yet worked loose."""
    r = random.Random(15); c = 3.0
    if k.d == 2: sheet(k, -c, c, -c, c, BED, "ballast", 1, 2, soot=lambda x, z: .2); return
    for j in range(12): z = -c + .5 * j; s = .42 if j % 2 else .16; sheet(k, -c, c, z, z + .5, BED, "ballast", 1, 2, near(k, 4, 1, 1), 1, soot=lambda x, z_: s + .10 * ((int(x + 9) + j) % 2))
    for a, b, z in rows_of(-c, c, -c, c, 3, 3):
        if k.d == 0 and r.random() < .8:
            for x in (a + .06, b - .06):
                if abs(x) < 2.97: k.box((0, .07, 0), (.04, .17, .04), "iron", 0, at(x, BED, z + .12) @ rot("Z", r.uniform(-28, 28)) @ rot("X", r.uniform(-20, 20)), sides="xXYzZ", wear=.6)
    for x, z, yaw, t in ((-1.5, -1.75, 1.0, 0), (1.1, .7, 17, 3)):
        with k.under(at(x, BED + .04, z) @ rot("Y", yaw) @ rot("Z", t)): k.box((0, 0, 0), (2.98, .035, .49), "plank", 0)
    stones(k, r, near(k, 22, 5, 0), -2.8, 2.8, -2.8, 2.8, BED, .03, .10)


def side_cell(k, hole=False):
    """6 m of one shoulder, its planks' side at -X (x -3..3 here is 12..18 of the piece): the edge iron and the rolled stone."""
    r = random.Random(21)
    with k.under(at(-15.0, 0, 0)):
        if not hole: shoulder(k, 1, -3, 3, r, du=1, dv=1); edge_iron(k, 1, -3, 3); stones(k, r, near(k, 6, 1, 0), 15.5, 18.1, -2.8, 2.8); return
        hole_bed(k, r, 12.0, 17.95, -3, 3, 14.6, .2, 1.95, top=lambda x, z: shoulder_y(x)); stones(k, r, near(k, 26, 6, 0), 12.4, 18.2, -2.9, 2.9, .04, .05, .2)
        k.box((12.11, DECK / 2 + .02, -2.2), (.20, DECK + .05, 1.57), "iron", .015, sides="xXYzZ"); k.box((12.11, DECK / 2 + .02, 2.3), (.20, DECK + .05, 1.4), "iron", .015, sides="xXYzZ")
        k.box((0, .02, .9), (.20, DECK + .05, 1.9), "iron", .015, at(12.11, .1, -1.35) @ rot("Y", 24) @ rot("X", -24))


def strip_side(k): side_cell(k)
def strip_side_hole(k): side_cell(k, True)
def strip_lamp(k): lamp(k, 0, 0)


def pieced(k, cells, sides=None):
    """A whole piece from cells: cells {(column 0..3, row 0..4): builder}, sides {(side -1 or 1, row): builder}; the rest whole."""
    sides = sides or {}
    for c in range(4):
        for j in range(5):
            with k.under(at(-9 + 6 * c, 0, -12 + 6 * j)): cells.get((c, j), strip_cell)(k)
    for s in (-1, 1):
        for j in range(5):
            with k.under(at(s * 15, 0, -12 + 6 * j) @ rot("Y", 0 if s > 0 else 180)): sides.get((s, j), strip_side)(k)
        if (s, 2) not in sides: lamp(k, s * (WIDE + .85), 0, shoulder_y(WIDE + .85) - .01)


def turned(f):
    def g(k):
        with k.under(rot("Y", 180)): f(k)
    return g


def strip_broken(k):
    """A shell in the middle: a hole over several cells, planks curled back all round it, a few thrown clear, a smaller hole in the shoulder."""
    pieced(k, {(1, 2): strip_cell_gone, (1, 1): strip_cell_torn, (1, 3): turned(strip_cell_torn), (0, 2): strip_cell_torn_end, (2, 2): turned(strip_cell_torn_end), (3, 3): strip_cell_hole}, {(1, 0): strip_side_hole})
    flung(k, 5.5, -8.0, DECK + .06, 35, 4); flung(k, -14.5, -4.0, .1, 70, -6, .35); flung(k, 1.0, 10.5, DECK + .05, -12, 2, .7)


def strip_lifted(k):
    L = strip_cell_lifted; T = turned(L); pieced(k, {(1, 1): L, (2, 1): T, (1, 2): T, (2, 2): L, (3, 2): T, (1, 3): L}); flung(k, 14.5, 2.0, .12, 80, 3, .12)


def strip_mended(k): pieced(k, {(1, 2): strip_cell_mended, (2, 3): strip_cell_mended_2, (0, 1): turned(strip_cell_mended_2)}); dash(k, 3, 3, -15, -9)


# ------------------------------------------------------------------------------------------------ the crossing post, the lane, the link, the apron

def strip_crossing(k):
    """Where men and trucks cross: an iron post on a stone foot, a hooded lamp facing along the path both ways (x), an orange board with white edges that slides up beside it.
    Its glass is modelled with full wear, which place.frag draws red. It lists no lamp of its own: the game's baked light is amber."""
    with k.under(rot("Y", 90)):
        k.box((0, .12, 0), (.6, .34, .6), "concrete", .04, sides="xXYzZ"); k.box((0, 1.35, 0), (.12, 2.2, .12), "iron", .015); k.box((.28, 1.45, 0), (.06, 2.3, .06), "iron", .01)
        if k.d < 2:
            for y in (.45, 2.45): k.box((.14, y, 0), (.28, .06, .05), "iron", 0)
            for s in (-1, 1): k.bar((0, .26, s * .28), (0, 1.0, s * .05), .05, .05, "iron")
        k.box((0, 2.62, 0), (.34, .36, .26), "iron", .02)
        for s in (-1, 1):
            with k.under(at(0, 2.62, 0) @ rot("Y", 0 if s > 0 else 180)):
                k.lathe([(.125, 0), (.115, .05), (.07, .085), (0, .10)], (0, 0, .13), (0, 0, 1), "glow", near(k, 14, 10, 15), wear=[1, 1, 1]); k.lathe([(.14, 0), (.165, .26)], (0, 0, .12), (0, 0, 1), "iron", near(k, 14, 10, 15), wear=[.5])
        k.lathe([(.24, 0), (.10, .12), (0, .15)], (0, 2.8, 0), (0, 1, 0), "iron", 8, wear=[.5, .3])
        k.moving(OPEN, (.28, 1.0, 0), (0, 1, 0), 1.0, 1.35); k.box((.62, 1.0, 0), (.62, .46, .03), "orange", .005, wear=.6)
        for y in (.80, 1.20): k.box((.62, y, 0), (.625, .07, .036), "bone", 0)
        k.box((.28, 1.0, 0), (.10, .5, .10), "steel", .01); k.still()


def lane_line(k, pts, y, w=.3):
    """A painted line through points (x, z), its picture turned with the planks under it (laid along z)."""
    P = [V((x, y, z)) for x, z in pts]; side = []
    for i, p in enumerate(P): d = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized(); side.append(V((d.z, 0, -d.x)) * w / 2)
    for i in range(len(P) - 1): q = up([P[i] + side[i], P[i] - side[i], P[i + 1] - side[i + 1], P[i + 1] + side[i + 1]]); k.face(q, "plankwhite", uv=[(p.z, p.x) for p in q], split=False)


LANE = 25.0                 # how far the lane's middle stands from the strip's


def lane_stone(k, half=15, many=(12, 6, 1)):
    """The stone between the lane's planks and the strip's rolled shoulder is the lane's own: it lies over the shoulder's ragged outer edge and runs down under its surface well inside
    it, in a broken line. So no gap and no dip is left along the joint, whatever the two pieces' looks."""
    n = near(k, *many); zs = near(k, (5.0, 6.2, 7.35, 8.05, 8.6), (5.0, 7.35, 8.5), (5.0, 8.4)); over = lambda z: shoulder_y(LANE - z)
    def y(i, z): return BED + .02 if i == 0 else over(z) - .022 if i == len(zs) - 1 else max(over(z) + .022, BED + .02 - .022 * (z - 5.0))
    def out(x, i): return .22 * math.sin(x * 1.3) * math.sin(x * .71 + 1) if i == len(zs) - 1 and k.d < 2 and abs(x) < half - .01 else 0.0
    for i in range(len(zs) - 1):
        for j in range(n):
            a, b = -half + 2 * half * j / n, -half + 2 * half * (j + 1) / n; P = [(x, y(q, zs[q] + out(x, q)), zs[q] + out(x, q)) for x, q in ((a, i), (a, i + 1), (b, i + 1), (b, i))]
            for t in ((0, 1, 2), (0, 2, 3)) if k.d < 2 else ((0, 1, 2, 3),): k.face(up([P[q] for q in t]), "ballast", uv=None, split=False)


def strip_lane(k):
    """30 m of the lane: twelve metres of planks, open toward the aprons (-Z), its stone toward the strip (+Z) laid over the shoulder's edge, one white line down it."""
    r = random.Random(31); sheet(k, -15, 15, -7, 5, DECK, "plank", 0, 0, near(k, 6, 3, 1), near(k, 6, 4, 1), soot=lambda x, z: .10 + .28 * math.exp(-(z / 2.2) ** 2), turn=True); m = near(k, 5, 2, 1); L = 30 / m; k.soot = .04
    for i in range(5): lane_line(k, [(-15 + 6 * i + .75, 0), (-15 + 6 * i + 5.25, 0)], lift_of(k), .5)
    lane_stone(k)
    k.soot = 0
    for i in range(m): k.box((-15 + L * (i + .5), DECK / 2 + .015, 5.09), (L - .03, DECK + .04, .18), "iron", .015, sides="xXYzZ" if k.d == 0 else "YzZ" if k.d == 1 else "Y", wear=.7)
    k.box((0, DECK / 2 - .02, -7.0), (30, DECK, .06), "iron", 0, sides="z"); stones(k, r, near(k, 16, 3, 0), -14.6, 14.6, 5.6, 7.0, .06, .05, .13)


def strip_lane_side(k):
    """6 m of a lane's edge toward the strip, for a lane drawn cell by cell."""
    r = random.Random(33); k.soot = .04; lane_stone(k, 3, (3, 2, 1)); k.soot = 0; k.box((0, DECK / 2 + .015, 5.09), (5.97, DECK + .04, .18), "iron", .015, sides="xXYzZ" if k.d == 0 else "YzZ" if k.d == 1 else "Y", wear=.7); stones(k, r, near(k, 4, 1, 0), -2.7, 2.7, 5.6, 7.0, .06, .05, .13)


def link(k, s):
    """The home end's shoulder (s: which side) and the stone between it and the lane planked over, a curved white line from the lane onto the strip. x 12..20.2, z -14..-1 of the
    strip's end piece."""
    y = DECK + .045; X = 20.2; sheet(k, min(s * 12.0, s * X), max(s * 12.0, s * X), -14.0, -1.0, y, "plank", 0, 0, near(k, 3, 1, 1), near(k, 4, 2, 1), soot=lambda x, z: .16 + .22 * math.exp(-((z + 8 - (X - abs(x)) * .25) / 2.2) ** 2))
    for z in (-14.06, -.94): k.box((s * 16.1, y / 2, z), (8.3, y + .03, .14), "iron", .01, sides="xXYzZ", wear=.7)
    for x in (11.93, X + .06): k.box((s * x, y / 2 + .01, -7.5), (.22, y, 13.0), "iron", .01, sides="xXYzZ", wear=.8)
    pts = [(s * x, z) for x, z in ((X, -8.0), (18.0, -7.9), (16.0, -7.4), (14.0, -6.4), (12.1, -5.0))]; lane_line(k, pts if k.d < 2 else [pts[0], pts[-1]], y + (.004, .02, .03)[k.d], .5)


def strip_link(k): link(k, 1)
def strip_link_2(k): link(k, -1)


BAYS = (-7.3, 7.3)          # the middles of a hangar's two bays (build_hangar.py), where the apron's lines start


def apron(k, way):
    """30 by 20 m of planks before the bays, a white line out of each curving (way: to +X or -X) into the lane toward home, rings to tie a craft to, oil where engines stood, a stone edge at both ends."""
    r = random.Random(35); e = lift_of(k)
    def soot(x, z): return .12 + sum(.40 * math.exp(-(((x - b) / 1.8) ** 2 + ((z + 5.5) / 3.0) ** 2)) + .16 * math.exp(-((x - b) / 1.6) ** 2) for b in BAYS)
    sheet(k, -14.4, 14.4, -10, 10, DECK, "plank", 0, 0, near(k, 12, 6, 1), near(k, 8, 4, 1), soot=soot, turn=True)
    for b in BAYS:
        arc = [(b, -10), (b, 2.0)] + [(b + way * x, z) for x, z in ((.35, 4.4), (1.5, 6.6), (3.3, 8.6), (5.6, 10.0))]; lane_line(k, arc if k.d < 2 else [arc[0], arc[1], arc[-1]], e, .3)
        sheet(k, b - 2.4, b + 2.4, -2.3, -1.8, e + .004, "plankwhite", turn=True)                                                        # where the nose wheel stops when it is turned
        if k.d == 0:
            for sx in (-1, 1):
                for z in (-7.5, -3.0): k.box((b + sx * 4.6, DECK + .01, z), (.30, .04, .30), "steel", .005, sides="xXYzZ"); k.lathe([(.07, 0), (.10, .03), (.06, .04)], (b + sx * 4.6, DECK + .03, z), (0, 1, 0), "iron", 10)
    for s in (-1, 1):
        n = near(k, 6, 2, 1); m = near(k, 4, 2, 1); L = 20 / m
        for i in range(n): a, b = -10 + 20 * i / n, -10 + 20 * (i + 1) / n; k.face(up([(s * 14.5, BED + .03, a), (s * 14.5, BED + .03, b), (s * 15, .06, b), (s * 15, .06, a)]), "ballast", split=False)
        for i in range(m): k.box((s * 14.47, DECK / 2 + .02, -10 + L * (i + .5)), (.18, DECK + .05, L - .03), "iron", .015, sides="xXYzZ" if k.d == 0 else "xXY" if k.d == 1 else "Y", wear=.7)
        stones(k, r, near(k, 7, 2, 0), s * 14.7, s * 15.0, -9.6, 9.6, .05, .04, .12)


def strip_apron(k): apron(k, 1)
def strip_apron_2(k): apron(k, -1)


PLACES = {"strip_a": strip_a, "strip_b": strip_b, "strip_c": strip_c, "strip_d": strip_d, "strip_end": strip_end, "strip_earth": strip_earth, "strip_stone": strip_stone, "strip_laying": strip_laying,
          "strip_broken": strip_broken, "strip_lifted": strip_lifted, "strip_mended": strip_mended, "strip_cell": strip_cell, "strip_cell_hole": strip_cell_hole, "strip_cell_torn": strip_cell_torn,
          "strip_cell_torn_end": strip_cell_torn_end, "strip_cell_gone": strip_cell_gone, "strip_cell_mended": strip_cell_mended, "strip_cell_mended_2": strip_cell_mended_2, "strip_cell_lifted": strip_cell_lifted, "strip_side": strip_side, "strip_side_hole": strip_side_hole,
          "strip_cell_bars": strip_cell_bars, "strip_cell_bars_2": strip_cell_bars_2, "strip_cell_line": strip_cell_line, "strip_cell_line_a": strip_cell_line_a, "strip_cell_line_b": strip_cell_line_b, "strip_cell_lane": strip_cell_lane, "strip_lane_side": strip_lane_side, "strip_sill": strip_sill,
          "strip_lamp": strip_lamp, "strip_crossing": strip_crossing, "strip_lane": strip_lane, "strip_link": strip_link, "strip_link_2": strip_link_2,
          "strip_apron": strip_apron, "strip_apron_2": strip_apron_2}
PIECE = {"deckY": DECK, "length": LONG, "halfPlanks": WIDE, "halfLevelled": EDGE, "lampsAt": [[-(WIDE + .85), .05, 0.0], [WIDE + .85, .05, 0.0]], "crossingAt": [[-17.3, 0.0, 6.0], [17.3, 0.0, 6.0]], "_": "v0.3.10 (art-field): the strip runs along +Z"}
INFO = {**{n: PIECE for n in ("strip_a", "strip_b", "strip_c", "strip_d", "strip_end", "strip_earth", "strip_stone", "strip_laying", "strip_broken", "strip_lifted", "strip_mended")},
        **{n: {"deckY": DECK, "cell": CELL} for n in PLACES if n.startswith(("strip_cell", "strip_side"))}, "strip_lane": {"deckY": DECK, "length": LONG, "wide": 14.0}, **{n: {"deckY": DECK + .045} for n in ("strip_link", "strip_link_2")},
        **{n: {"deckY": DECK, "bays": list(BAYS)} for n in ("strip_apron", "strip_apron_2")}}


def run_of(k):
    """For the card: the home end toward the eye, and the piece after it."""
    with k.under(rot("Y", 180)):
        strip_end(k)
        with k.under(at(0, 0, 30)): strip_b(k)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d; what = argv[0] if argv else "build"
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "build":
        names = [a for a in argv if a in PLACES] or list(PLACES)
        for n in names: kit.write(n, PLACES[n], INFO.get(n))
        bad = ca.check_places(kit.PLACES, only=names)
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(1 if bad else 0)
    if what == "card":
        pics = opt("--pics") or os.path.join(kit.ROOT, "assets", "ui", "cards"); cam = bw.card_stage(); mats = bw.bb.materials(); bw.KINDS["_strip_run"] = [run_of, None]
        bw.front34(cam, mats, "_strip_run", os.path.join(pics, "building.airstrip.png"), card=True)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
