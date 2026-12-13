"""v0.1.2 (warart; plan B2 "Model", B4 stand-in 2): the ammo crate. It holds ten times as much inside but keeps its outside size
(war.json crate: 1.6 x 1.0 x 0.8 m), so it is packed full: an open wooden crate with three bays, laser cartridge boxes on the left,
shells standing in the middle, rockets lying across on the right, each bay a STACK part that empties from the top.

    blender -b --factory-startup --python tools/blender/war/build_crate.py -- build [--out DIR]
    blender -b --factory-startup --python tools/blender/war/build_crate.py -- card [--pics DIR]
    blender -b --factory-startup --python tools/blender/war/build_crate.py -- render --pics DIR [--round N]
    blender -b --factory-startup --python tools/blender/war/build_crate.py -- cradle [--out DIR]          v0.3.5 (v035-raid): cradle.place, cradle_ruin.place
    blender -b --factory-startup --python tools/blender/war/build_crate.py -- card-cradle [--pics DIR]    building.cradle.png
    blender -b --factory-startup --python tools/blender/war/build_crate.py -- render-cradle --pics DIR [--round N]
    blender -b --factory-startup --python tools/blender/war/build_crate.py -- stretcher [--out DIR]       v0.3.9 (v039-medics): stretcher.place
    blender -b --factory-startup --python tools/blender/war/build_crate.py -- render-stretcher --pics DIR [--round N]

build   writes into DIR (default assets/places):
          crate.place          the crate with all three bays (parts 1, 2, 3: cartridges, shells, rockets), drawn by PlacesPart today with Full
          crate_ruin.place     burst and scorched, its boxes, shells and rockets spilled round it
          crate_box.place      the empty crate (planks, bands, rope handles), and one piece per bay in the same frame, each one STACK part:
          crate_cartridges.place, crate_shells.place, crate_rockets.place
        The pieces let the crates track draw each bay by its own kind's share (a kind switched off shows an empty bay) and the carried crate
        from LiftNow with the same model. crate.place's head names them ("bays") and gives the four rope handles ("handles", game metres).
card    building.crate.png into DIR (default assets/ui/cards): front three-quarter on a clear background, as build_war.py card.
render  shape renders on grey ground (front34 and the stages row), as build_war.py render.

Space as every place: metres, X right, Y up, Z out of the front (+Z). Budgets: tools/blender/check_assets.py PLACE_CLASS.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(os.path.dirname(HERE), "humans")); sys.path.insert(0, os.path.dirname(HERE))
import build_war as bw  # noqa: E402  (the war buildings: helpers, KINDS, pictures)
import check_assets as ca  # noqa: E402
import kit  # noqa: E402
from kit import V, at, rot, STACK, SWING  # noqa: E402

HW, HD, H = bw.SIZE["crate"]            # half wide, half deep, height: the outside size, kept (the owner)
WALL, FLOOR = .05, .1                   # plank thickness, floor top
X0, X1 = -HW + WALL + .015, HW - WALL - .015; Z0, Z1 = -HD + WALL + .015, HD - WALL - .015
DIV = (-.26, .24)                        # the two dividers between the bays
BAYS = ["cartridges", "shells", "rockets"]
HANDLES = [[sx * (HW + .07), .5, sz * .3] for sx in (-1, 1) for sz in (-1, 1)]   # where the four carriers' hands go


def near(k, *v): return bw.near(k, *v)


# ------------------------------------------------------------------------------------------------ the crate itself

def boards(k, a, b, y0, y1, n, layer="timber"):
    """A wall of planks from ground point a to b (x, z), full thickness WALL, n boards with thin gaps (one board far off)."""
    a, b = V((a[0], 0, a[1])), V((b[0], 0, b[1])); d = b - a; L = d.length; d.normalize(); mid = (a + b) / 2; yaw = math.degrees(math.atan2(d.x, d.z)) - 90
    n = n if k.d == 0 else 1; h = (y1 - y0) / n
    for i in range(n): k.box((0, 0, 0), (L, h - (.012 if n > 1 else 0), WALL), layer, .008, at(mid.x, y0 + h * (i + .5), mid.z) @ rot("Y", yaw))


def rope(k, x, z, sx):
    """A rope handle through two holes in the end wall, hanging in a loop."""
    if k.d == 2: return
    o = x + sx * .005; pts = [(o, .6, z - .08), (o + sx * .05, .55, z - .07), (o + sx * .075, .47, z - .02), (o + sx * .075, .47, z + .02), (o + sx * .05, .55, z + .07), (o, .6, z + .08)]
    for p, q in zip(pts, pts[1:]): k.cyl(p, q, .017, "burlap", near(k, 6, 5, 5), caps=False)


def crate_box(k):
    """The open crate: floor on two skids, plank walls, two dividers, iron bands round the ends and the corners, four rope handles,
    an orange plate on the front."""
    for z in (-.33, .33): k.box((0, .03, z), (2 * HW - .06, .06, .12), "timber", .01, sides="xXYzZ")
    k.box((0, .08, 0), (2 * HW, .04, 2 * HD), "timber", .01, sides="xXyYzZ")
    boards(k, (-HW, HD - WALL / 2), (HW, HD - WALL / 2), FLOOR, H, 3); boards(k, (HW, -HD + WALL / 2), (-HW, -HD + WALL / 2), FLOOR, H, 3)
    boards(k, (HW - WALL / 2, HD - WALL), (HW - WALL / 2, -HD + WALL), FLOOR, H, 3); boards(k, (-HW + WALL / 2, -HD + WALL), (-HW + WALL / 2, HD - WALL), FLOOR, H, 3)
    for x in DIV: k.box((x, FLOOR + .3, 0), (.03, .6, 2 * HD - 2 * WALL), "timber", .005, sides="xXYzZ")
    if k.d == 2: return
    for sx in (-1, 1):
        for sz in (-1, 1):
            cx, cz = sx * (HW + .006), sz * (HD + .006)
            k.box((cx - sx * .04, H / 2 + .04, cz), (.09, H - .06, .014), "iron", 0, sides="xXyYzZ"); k.box((cx, H / 2 + .04, cz - sz * .04), (.014, H - .06, .09), "iron", 0, sides="xXyYzZ")
        for y in (.24, .66):   # bands on the outside of the front and back only (a bar through the crate crossed the bays)
            for sz in (-1, 1): k.box((sx * .58, y, sz * (HD + .006)), (.07, .05, .014), "iron", 0, sides="xXyYzZ")
        for sz in (-1, 1): k.rivets([V((sx * .58, y, sz * (HD + .014))) for y in (.24, .66)], (0, 0, sz), .014)
        for sz in (-1, 1): rope(k, sx * HW, sz * .3, sx)
    k.box((-.35, .45, HD + .006), (.22, .14, .012), "orange", 0, sides="Z"); k.box((.18, .45, HD + .006), (.5, .1, .012), "bone", 0, sides="Z")


# ------------------------------------------------------------------------------------------------ what it holds (each bay a STACK, emptied from the top)

def cartridges(k):
    """Laser cartridge boxes: tin boxes with a brass catch, two across, four along, four high."""
    k.moving(STACK); x0, x1 = X0, DIV[0] - .02; w = (x1 - x0) / 2; d = (Z1 - Z0) / 4; n = 32
    if k.d == 2:
        for ly in range(4): k.step = (ly + .5) / 4; k.box(((x0 + x1) / 2, FLOOR + .065 + ly * .13, 0), (x1 - x0 - .02, .125, Z1 - Z0 - .02), "sheet", 0)
        k.still(); return
    for i in range(n):
        ly, j = divmod(i, 8); k.step = (i + .5) / n; x = x0 + w * (j % 2 + .5); z = Z0 + d * (j // 2 + .5); y = FLOOR + .065 + ly * .13; turn = (i * 37 % 7 - 3) * .8
        m = at(x, y, z) @ rot("Y", turn); k.box((0, 0, 0), (w - .02, .12, d - .02), "sheet", .01, m)
        if k.d == 0: k.box((0, 0, 0), (w - .01, .015, d - .01), "iron", 0, m @ at(0, .055, 0), sides="xXyYzZ"); k.box((0, 0, 0), (.04, .035, .01), "brass", 0, m @ at(0, .02, (d - .02) / 2 + .004))
    k.still()


def shells(k):
    """Shells standing in two tiers on a board, brass case and grey head."""
    k.moving(STACK); x0, x1 = DIV[0] + .02, DIV[1] - .02; nx, nz = 4, 7; dx, dz = (x1 - x0) / nx, (Z1 - Z0) / nz; n = 2 * nx * nz; r = min(dx, dz) * .42
    if k.d == 2:
        for t in range(2): k.step = (t + .5) / 2; k.box(((x0 + x1) / 2, FLOOR + .15 + t * .32, 0), (x1 - x0 - .02, .3, Z1 - Z0 - .02), "brass", 0)
        k.still(); return
    for i in range(n):
        t, j = divmod(i, nx * nz); k.step = (i + .5) / n; x = x0 + dx * (j % nx + .5); z = Z0 + dz * (j // nx + .5); y = FLOOR + t * .32
        if t == 1 and j == 0: k.box(((x0 + x1) / 2, FLOOR + .305, 0), (x1 - x0 - .01, .02, Z1 - Z0 - .01), "timber", 0)
        k.cyl((x, y, z), (x, y + .19, z), r, "brass", near(k, 8, 6, 5), caps=False); k.lathe([(r * 1.02, 0), (r * .8, .07), (r * .3, .11), (0, .115)], (x, y + .19, z), (0, 1, 0), "steel", near(k, 8, 6, 5))
    k.still()


def rockets(k):
    """Rockets lying across the crate in six layers: grey tube, orange nose, crossed fins."""
    k.moving(STACK); x0, x1 = DIV[1] + .02, X1; nx, layers = 5, 6; dx = (x1 - x0) / nx; r = dx * .42; n = nx * layers; z0, z1 = Z0 + .02, Z1 - .02
    if k.d == 2:
        for ly in range(3): k.step = (ly + .5) / 3; k.box(((x0 + x1) / 2, FLOOR + .1 + ly * .2, 0), (x1 - x0 - .02, .19, z1 - z0), "steel", 0)
        k.still(); return
    for i in range(n):
        ly, j = divmod(i, nx); k.step = (i + .5) / n; x = x0 + dx * (j + .5) + (.012 if ly % 2 else -.012)
        y = FLOOR + r + ly * r * 1.85; nose = z1 if (i % 2) == 0 else z0; tail = z0 if nose == z1 else z1; s = 1 if nose > tail else -1
        k.cyl((x, y, tail), (x, y, nose - s * .1), r, "steel", near(k, 8, 6, 5)); k.lathe([(r, 0), (r * .7, .05), (0, .1)], (x, y, nose - s * .1), (0, 0, s), "orange", near(k, 8, 6, 5))
        if k.d == 0:
            for a in (45, 135): k.box((0, 0, 0), (r * 2.3, .006, .08), "iron", 0, at(x, y, tail + s * .05) @ rot("Z", a), sides="yY")
    k.still()


def crate(k):
    crate_box(k); cartridges(k); shells(k); rockets(k)


# ------------------------------------------------------------------------------------------------ the ruin

def crate_ruin(k):
    """Burst and scorched: the floor charred, the front side blown flat outwards, the right end knocked over, the back and left
    standing broken; cartridge boxes thrown about, shells rolled out, rockets scattered."""
    r = random.Random(41); k.soot = .85
    for z in (-.33, .33): k.box((0, .03, z), (2 * HW - .1, .06, .12), "timber", .01, sides="xXYzZ")
    k.box((0, .08, 0), (2 * HW, .04, 2 * HD), "timber", .01, sides="xXyYzZ")
    for i, h in enumerate((.55, .38, .62, .2)):   # the back side, boards broken off at uneven heights
        x = -HW + (i + .5) * 2 * HW / 4; k.box((x, FLOOR + h / 2, -HD + WALL / 2), (2 * HW / 4 - .02, h, WALL), "timber", .008)
    k.box((-HW + WALL / 2, FLOOR + .22, 0), (WALL, .44, 2 * HD - .1), "timber", .008, at(0, 0, 0) @ rot("Z", -6))
    k.box((0, 0, 0), (2 * HW, .03, H - .1), "timber", .008, at(0, .07, HD + .45) @ rot("X", 4))                        # the front, blown flat
    k.box((0, 0, 0), (2 * HD - .1, H - .2, .04), "timber", .008, at(HW + .35, .05, 0) @ rot("Y", 90) @ rot("X", -84))  # the right end, on its back
    for x in DIV: k.box((0, 0, 0), (.03, .3, 2 * HD - .2), "timber", .005, at(x + r.uniform(-.1, .1), .2, r.uniform(-.1, .1)) @ rot("Z", r.uniform(-50, 50)))
    if k.d < 2:
        for i in range(4): k.bar((r.uniform(-.9, .9), .06, r.uniform(-.8, 1.1)), (r.uniform(-.9, .9), .08, r.uniform(-.8, 1.1)), .08, .02, "timber")
        for i in range(2): k.box((0, 0, 0), (.6, .05, .015), "iron", 0, at(r.uniform(-1, 1), .03, r.uniform(-.6, 1.2)) @ rot("Y", r.uniform(0, 180)) @ rot("X", 70))
    k.soot = .4
    for i in range(near(k, 14, 6, 2)): k.box((0, 0, 0), (.19, .12, .2), "sheet", .01, at(r.uniform(-1.6, 1.5), .06, r.uniform(-1.2, 1.4)) @ rot("Y", r.uniform(0, 90)) @ rot("Z", r.uniform(-25, 25)))
    for i in range(near(k, 12, 5, 1)):
        c = V((r.uniform(-1.4, 1.4), .045, r.uniform(-.9, 1.6))); a = math.radians(r.uniform(0, 360)); d = V((math.cos(a), 0, math.sin(a)))
        k.cyl(c - d * .15, c + d * .04, .045, "brass", near(k, 8, 6, 5)); k.lathe([(.046, 0), (.03, .07), (0, .11)], c + d * .04, d, "steel", near(k, 8, 6, 5))
    for i in range(near(k, 8, 4, 1)):
        c = V((r.uniform(-1.6, 1.6), .045, r.uniform(-1.2, 1.5))); a = math.radians(r.uniform(0, 360)); d = V((math.cos(a), 0, math.sin(a)))
        k.cyl(c - d * .37, c + d * .32, .04, "steel", near(k, 8, 6, 5)); k.lathe([(.04, 0), (.028, .05), (0, .1)], c + d * .32, d, "orange", near(k, 8, 6, 5))
    bw.scatter(k, r, HW + .5, HD + .6, near(k, 6, 3, 0), ("lumps", "timber"), .25)


# ------------------------------------------------------------------------------------------------ v0.3.5 (v035-raid, C17): the cradle, a young taken alive (GAME_BIBLE 8.52)
# Two iron poles along X (its long side, as the crate's), 1.4 m apart, resting 0.5 m up on four short legs, rope wound where the four men's hands go (war.json crateCorners: 1.15 along,
# 0.85 across, as the crate's handles); a sacking sling laced between them in a deep belly, a coarse rope net under it, and in the belly one pale young, curled, stirring (a SWING part,
# moving always: the head's "idle" 1). One strip of orange tape on a pole. Its ruin: a pole snapped, the sling torn flat and empty on the ground, a dark stain of sap.

CHW, CHD, CH = bw.SIZE["cradle"]           # 1.4 x 0.8 x 1.0 (war.json)
POLE_Y, POLE_Z, POLE_R = .5, .7, .035      # the poles: height on their legs, half the gap between them, radius
SL_X, SL_Z, SL_TOP, SL_LOW = .95, .62, .46, .1   # the sling: half length and half width, its edge's height, its belly's lowest point
CRADLE_HANDLES = [[sx * 1.15, POLE_Y, sz * .85] for sx in (-1, 1) for sz in (-1, 1)]


def sling_y(x, z):
    """The sling's height at x, z: flat at its edges by the poles, sagging to its belly in the middle."""
    u = min(1.0, abs(z) / SL_Z); v = min(1.0, abs(x) / SL_X); return SL_TOP - (SL_TOP - SL_LOW) * (1 - u * u) * (1 - v ** 6)


def sling(k, nx, nz, layer="burlap", drop=0.0, skip=None):
    """The sacking between the poles, both sides (a grid nx by nz); skip(i, j): leave that cell out (torn)."""
    xs = [-SL_X + 2 * SL_X * i / nx for i in range(nx + 1)]; zs = [-SL_Z + 2 * SL_Z * j / nz for j in range(nz + 1)]
    P = lambda i, j: (xs[i], sling_y(xs[i], zs[j]) - drop, zs[j])
    for i in range(nx):
        for j in range(nz):
            if skip and skip(i, j): continue
            q = [P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)]; k.face(q[::-1], layer, .3, split=False); k.face(q, layer, .3, split=False)


def rope_along(k, pts, r=.012, layer="burlap"):
    for a, b in zip(pts, pts[1:]): k.cyl(a, b, r, layer, near(k, 5, 4, 3), caps=False)


def pole(k, z, a=-CHW, b=CHW, y=POLE_Y):
    """One pole along X with rope wound at both grips and caps on its ends."""
    k.cyl((a, y, z), (b, y, z), POLE_R, "steel", near(k, 10, 6, 4))
    for sx in (-1, 1):
        g0, g1 = sx * .98, sx * 1.34
        if min(a, b) <= min(g0, g1) and max(a, b) >= max(g0, g1): k.cyl((min(g0, g1), y, z), (max(g0, g1), y, z), POLE_R + .012, "burlap", near(k, 10, 6, 4))


_GROWN = []


def grown():
    """The bug works' own shapes (tools/blender/bugworks/grown.py), loaded once: the young are made as the Warren's nursery piece makes them."""
    if not _GROWN:
        import importlib.util
        spec = importlib.util.spec_from_file_location("grown", os.path.join(os.path.dirname(HERE), "bugworks", "grown.py")); m = importlib.util.module_from_spec(spec); sys.modules["grown"] = m; spec.loader.exec_module(m); _GROWN.append(m)
    return _GROWN[0]


def young(k):
    """The young: the Warren's nursery piece's three pale grubs (warren_young, tools/blender/bugworks/stacks.py young), half again as big, curled together in the belly of the
    sling, each with its dark wet head. They stir: the whole clutch rocks slowly about the long axis (SWING)."""
    gr = grown(); S = 1.5; k.moving(SWING, (0, SL_TOP, 0), (1, 0, 0), .35, .09); first = len(k.faces)
    for i in range(3):
        a = i * 2 * math.pi / 3 + .4; cx, cz = math.cos(a) * .2 * S * 1.2, math.sin(a) * .2 * S * .7
        pts = []
        for s_ in (0, .25, .5, .75, 1.0):
            x, z = cx + math.cos(a + s_ * 2.4) * .2 * S, cz + math.sin(a + s_ * 2.4) * .2 * S * .7; pts.append((x, SL_LOW + .09 * S + .3 * (sling_y(x, z) - SL_LOW) + .02 * s_, z))   # lying in the belly
        gr.sweep(k, pts, .11 * S, .06 * S, "paste", n=gr.det(k, 6, 4), g0=.75, g1=.8); gr.blob(k, pts[0], .1 * S, .09 * S, .1 * S, "sap", g=.85, n=6, seed=30 + i)
    k.faces[first:] = [f[:6] + (0.0,) + f[7:] for f in k.faces[first:]]   # the grown shapes' growth bytes off: here they are a still part of one of our places
    k.still()


def cradle(k):
    for z in (-POLE_Z, POLE_Z): pole(k, z)
    for sx in (-1, 1):
        k.cyl((sx * 1.24, POLE_Y, -POLE_Z), (sx * 1.24, POLE_Y, POLE_Z), .022, "steel", near(k, 8, 5, 3))   # the spreaders that hold the poles apart
        for sz in (-1, 1): k.cyl((sx * 1.22, POLE_Y, sz * POLE_Z), (sx * 1.3, 0, sz * .78), .02, "iron", near(k, 6, 4, 3)); k.box((sx * 1.3, .01, sz * .78), (.09, .02, .09), "iron", 0) if k.d < 2 else None   # four short legs
    k.cyl((.22, POLE_Y, POLE_Z), (.36, POLE_Y, POLE_Z), POLE_R + .009, "orange", near(k, 10, 6, 4), caps=False)   # the army's orange tape: all that marks it ours
    nx, nz = near(k, 12, 6, 3), near(k, 8, 4, 2); sling(k, nx, nz)
    if k.d < 2:
        for x in [-.8 + .4 * i for i in range(5)]:   # the lacing, edge to pole
            for sz in (-1, 1): k.cyl((x, sling_y(x, sz * SL_Z), sz * SL_Z), (x, POLE_Y - .02, sz * (POLE_Z - .01)), .011, "burlap", 4, caps=False)
        xs = [-SL_X + 2 * SL_X * i / nx for i in range(nx + 1)]; zs = [-SL_Z + 2 * SL_Z * j / nz for j in range(nz + 1)]   # the net under it, on the sling's own grid lines
        for j in range(1, nz, 2): rope_along(k, [(x, sling_y(x, zs[j]) - .03, zs[j]) for x in xs])
        for i in range(2, nx, 3): rope_along(k, [(xs[i], sling_y(xs[i], z) - .03, z) for z in zs])
    young(k)


def cradle_ruin(k):
    """One pole snapped, the other thrown down; the sling torn open and slumped flat and empty on the ground, the net trailing; a dark stain of sap under it."""
    r = random.Random(53)
    k.face([(-.75, .006, -.45), (.1, .006, -.6), (.8, .006, -.2), (.6, .006, .5), (-.2, .006, .55), (-.85, .006, .15)][::-1], "sap", 0, split=False)   # the stain
    k.cyl((-1.35, .04, -.62), (1.38, .05, -.5), POLE_R, "iron", near(k, 10, 6, 4))                                                                    # one pole, thrown down whole
    for g in (-1, 1): k.cyl((g * 1.0 - .02, .04, -.62 + (g + 1) * .06), (g * 1.32, .045, -.6 + (g + 1) * .06), POLE_R + .012, "burlap", near(k, 8, 5, 3))
    k.cyl((-1.4, .04, .72), (.05, .06, .6), POLE_R, "iron", near(k, 10, 6, 4))                                                                        # the other, snapped in two
    k.cyl((.12, .05, .66), (1.36, .42, .74), POLE_R, "iron", near(k, 10, 6, 4))                                                                       # its end still up on a leg
    k.cyl((1.3, 0, .8), (1.34, .42, .74), .02, "iron", near(k, 6, 4, 3)); k.cyl((-1.2, .02, .9), (-.9, .03, 1.05), .02, "iron", 4)                   # a leg standing, a leg lying
    k.cyl((.04, .06, .6), (.13, .05, .66), POLE_R * .7, "steel", 5, caps=False)                                                                       # the bright break
    k.cyl((.22, .052, .58), (.34, .054, .6), POLE_R + .009, "orange", near(k, 10, 6, 4), caps=False)
    nx, nz = near(k, 10, 5, 3), near(k, 6, 3, 2); xs = [-.9 + 1.8 * i / nx for i in range(nx + 1)]; zs = [-.55 + 1.1 * j / nz for j in range(nz + 1)]
    torn = {(i, j) for i in range(nx) for j in range(nz) if r.random() < .25} if k.d == 0 else set()
    for i in range(nx):
        for j in range(nz):
            if (i, j) in torn: continue
            q = [(xs[i], .02 + .02 * r.random(), zs[j]), (xs[i + 1], .02 + .02 * r.random(), zs[j]), (xs[i + 1], .02 + .02 * r.random(), zs[j + 1]), (xs[i], .02 + .02 * r.random(), zs[j + 1])]
            k.face(q[::-1], "burlap", .5, split=False); k.face(q, "burlap", .5, split=False)
    if k.d < 2:
        for i in range(near(k, 5, 3, 0)): k.bar((r.uniform(-1, 1), .015, r.uniform(-.7, .9)), (r.uniform(-1.3, 1.3), .015, r.uniform(-.8, 1.1)), .02, .015, "burlap")   # the net, trailing
    bw.scatter(k, r, CHW, CHD, near(k, 3, 1, 0), ("lumps", "earth"), .2)


# ------------------------------------------------------------------------------------------------ v0.3.9 (v039-medics, G5): the stretcher (GAME_BIBLE 8.4)
# Two ash poles along Z (the way it is carried), 0.56 m apart, longer than the sacking so a bearer stands between them at each end; the sacking slung a hand lower, so the man lies low and
# doesn't roll; four bent iron feet that keep him off the mud; two iron spreaders. Same at both ends. The medics' white square with the orange hand hangs on both sides.

ST_LONG, ST_HALF, ST_BED, ST_POLE = 1.3, .28, .12, .25   # half the poles' length, half the gap between them, the bed's height above the feet, the poles' height (src/Dirtside/Crowd/StretcherDraw.cs: BedUp)


def stretcher(k):
    for sx in (-1, 1):
        x = sx * ST_HALF; k.cyl((x, ST_POLE, -ST_LONG), (x, ST_POLE, ST_LONG), .022, "timber", near(k, 10, 6, 4))
        for sz in (-1, 1):
            k.cyl((x, ST_POLE, sz * (ST_LONG - .24)), (x, ST_POLE, sz * (ST_LONG - .02)), .028, "burlap", near(k, 10, 6, 4), caps=False)   # the wound grips
            if k.d < 2: k.cyl((x, ST_POLE, sz * .78), (x + sx * .03, .02, sz * .8), .013, "iron", near(k, 6, 4, 3)); k.box((x + sx * .03, .01, sz * .8), (.05, .02, .11), "iron", 0)   # the feet
    for sz in (-1, 1): k.cyl((-ST_HALF, ST_POLE, sz * .86), (ST_HALF, ST_POLE, sz * .86), .012, "iron", near(k, 6, 4, 3))   # the spreaders
    n, m = near(k, 10, 5, 2), near(k, 8, 4, 2); L = .92; xs = [-ST_HALF + 2 * ST_HALF * i / m for i in range(m + 1)]; zs = [-L + 2 * L * j / n for j in range(n + 1)]
    def y(x, z): u = abs(x) / ST_HALF; return ST_BED + (ST_POLE - ST_BED) * u ** 4 + .015 * (abs(z) / L) ** 4   # flat in the middle, up to the poles at its edges
    for i in range(m):
        for j in range(n):
            q = [(xs[a], y(xs[a], zs[b]), zs[b]) for a, b in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]; k.face(q[::-1], "burlap", .3, split=False); k.face(q, "burlap", .3, split=False)
    if k.d == 2: return
    for sx in (-1, 1):
        x = sx * (ST_HALF + .026); k.box((x, .13, 0), (.006, .2, .2), "bone", 0, sides="xXyYzZ"); o = x + sx * .005   # the square, and on it the open hand: a palm, four fingers, a thumb
        k.box((o, .105, 0), (.004, .065, .07), "orange", 0, sides="xXyYzZ")
        for f in range(4): k.box((o, .165 + (.008 if f in (1, 2) else 0), -.027 + f * .018), (.004, .06, .012), "orange", 0, sides="xXyYzZ")
        k.box((0, 0, 0), (.004, .05, .014), "orange", 0, at(o, .115, .05) @ rot("X", 40), sides="xXyYzZ")


bw.KINDS["crate"] = [crate, crate_ruin]
bw.KINDS["cradle"] = [cradle, cradle_ruin]   # v0.3.5 (v035-raid)
bw.KINDS["stretcher"] = [stretcher, None]   # v0.3.9 (v039-medics)
PIECES = {"crate_box": crate_box, "crate_cartridges": cartridges, "crate_shells": shells, "crate_rockets": rockets}
INFO = {"bays": {"box": "crate_box", **{b: "crate_" + b for b in BAYS}}, "handles": HANDLES, "_": "v0.1.2 (warart): parts 1-3 are the bays: cartridges, shells, rockets (STACK, emptied from the top)"}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    what = argv[0] if argv else "build"
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    if what == "cradle":   # v0.3.5 (v035-raid): the cradle and its ruin only
        kit.write("cradle", cradle, {"handles": CRADLE_HANDLES, "idle": 1, "_": "v0.3.5 (v035-raid): part 1 is the young, stirring (SWING); idle 1: it moves standing too"}); kit.write("cradle_ruin", cradle_ruin)
        bad = ca.check_places(kit.PLACES, only=["cradle", "cradle_ruin"])
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(1 if bad else 0)
    if what == "stretcher":   # v0.3.9 (v039-medics): drawn on its own between its bearers (a piece: it has no ruin)
        kit.write("stretcher", stretcher, {"_": "v0.3.9 (v039-medics): along Z; the bed is 0.12 above its feet"}); bad = ca.check_places(kit.PLACES, only=["stretcher"])
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(1 if bad else 0)
    if what == "build":
        kit.write("crate", crate, INFO); kit.write("crate_ruin", crate_ruin)
        for n, f in PIECES.items(): kit.write(n, f)
        bad = ca.check_places(kit.PLACES, only=["crate", "crate_ruin", *PIECES])
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(1 if bad else 0)
    pics = opt("--pics") or os.path.join(kit.ROOT, "assets", "ui", "cards"); os.makedirs(pics, exist_ok=True)
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "card": cam = bw.card_stage(); mats = bw.bb.materials(); bw.front34(cam, mats, "crate", os.path.join(pics, "building.crate.png"), card=True)
    elif what == "card-cradle": cam = bw.card_stage(); mats = bw.bb.materials(); bw.front34(cam, mats, "cradle", os.path.join(pics, "building.cradle.png"), card=True)   # v0.3.5 (v035-raid)
    elif what == "render-cradle":
        cam = bw.stage(); mats = bw.bb.materials(); rnd = opt("--round", "1")
        bw.front34(cam, mats, "cradle", os.path.join(pics, f"cradle_r{rnd}_front34.png")); bw.stages(cam, mats, "cradle", os.path.join(pics, f"cradle_r{rnd}_stages.png"))
    elif what == "render-stretcher": cam = bw.card_stage(); mats = bw.bb.materials(); bw.front34(cam, mats, "stretcher", os.path.join(pics, f"stretcher_r{opt('--round', '1')}_front34.png"), card=True)
    elif what == "render":
        cam = bw.stage(); mats = bw.bb.materials(); rnd = opt("--round", "1")
        bw.front34(cam, mats, "crate", os.path.join(pics, f"crate_r{rnd}_front34.png")); bw.stages(cam, mats, "crate", os.path.join(pics, f"crate_r{rnd}_stages.png"))
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
