"""v0.1.2 (economy W1): the homes (Home, Bunkhouse, Block) and the piles of goods on the ground, as .place models, each home with its own ruin, and their card pictures.

    blender -b --factory-startup --python tools/blender/war/build_homes.py -- build [kind ...] [--out DIR]
    blender -b --factory-startup --python tools/blender/war/build_homes.py -- card [kind ...] [--pics DIR]

build  writes <kind>.place (and <kind>_ruin.place for the homes), three levels each, into DIR (default this repo's assets/places), and checks them against
       the place budgets (tools/blender/check_assets.py, the homes as medium and large buildings, the piles as small pieces).
card   each one's card picture, building.<kind>.png (768 px) into DIR (default assets/ui/cards), as build_war.py does: front three-quarter, plain even light.

Register rows (docs/design/GAME_BIBLE.md 8.16) come first: Home (the old house, recoloured to our palette: poured grey foot and walls, black plate roof,
amber windows, one orange panel; no brown plate), Bunkhouse (a long low concrete hall, a row of narrow arched amber windows, four stove pipes, a riveted
roof, doors at both ends), Block (four storeys of stacked concrete bays on buttressed feet, rows of arched windows, iron straps, a bell on the roof), and a
pile for each good (what labourers carry, set down on the ground: sacks, bundles, boxes, shells, rockets, a gun on its carry frame). A pile fills as it
holds more (the STACK part, the game's Full). Sizes come from data/battle/war.json; the walls stay inside the footprint. Front is +Z. Nothing here holds
game numbers. The homes' windows glow with how full the population is (the rules set Busy; PlacesPart lights the glass by it).
"""
import math, os, random, sys
import bpy  # noqa: F401  (Blender's own: the pictures)

HERE = os.path.dirname(os.path.abspath(__file__)); HUMANS = os.path.join(os.path.dirname(HERE), "humans"); sys.path.insert(0, HUMANS); sys.path.insert(0, os.path.dirname(HERE))
import kit  # noqa: E402
from kit import Kit, V, at, rot, STACK  # noqa: E402
import build_bastion as bb  # noqa: E402
import build_war as bw  # noqa: E402  (its parts: shell, roof, chimney, door, band, valve, the ruins' helpers, the card stage; v0.1.2: the insides' parts)
import rooms as RM  # noqa: E402  (tools/blender/rooms.py, v0.1.2 warrenart)
import check_assets as ca  # noqa: E402

SIZE = bw.SIZE; KINDS = {}   # name -> [build, ruin or None]
GOODS = ["cartridges", "shells", "iron", "copper", "coal", "food", "howitzer", "mortar", "iron_ore", "rockets", "steel", "stone"]   # v0.3.4 (v034-stores): stone


def build(name):
    def wrap(f): KINDS.setdefault(name, [None, None])[0] = f; return f
    return wrap


def ruin(name):
    def wrap(f): KINDS.setdefault(name, [None, None])[1] = f; return f
    return wrap


# ------------------------------------------------------------------------------------------------ the homes

@build("home")
def home(k):
    """Home: beds for six. The old house in our colours: a poured grey foot and walls, a black plate roof, amber windows in iron frames,
    an iron stove pipe, one orange panel by the door, the white band over it."""
    k.box((0, .25, 0), (7.4, .5, 5.8), "concrete", .05, sides="xXYzZ")
    with k.under(at(0, .5, 0)): bb.gabled(k, 6.8, 5.2, 3.3, 5.2, "concrete", "plate"); bb.door(k, at(0, 0, 2.6), 1.05, 2.15, "plate")
    for x in (-2.2, 2.2):
        for z, yaw in ((2.6, 0), (-2.6, 180)):
            with k.under(at(x if yaw == 0 else -x, 2.7, z) @ rot("Y", yaw)):
                k.box((0, 0, .03), (1.25, 1.35, .12), "iron", .02); k.box((0, 0, .10), (.95, 1.05, .02), "glow", sides="Z"); k.bar((0, -.5, .12), (0, .5, .12), .06, .04, "iron"); k.box((0, -.76, .12), (1.45, .12, .3), "concrete", .02); k.light((0, 0, .6), .4, 2.4, .5)
    for x in (-3.4, 3.4):
        for z in (-2.6, 2.6): k.box((x, 2.0, z), (.45, 3.4, .45), "concrete", .03, sides="xXzZY")
    k.lathe([(.16, 0), (.14, 2.0), (.24, 2.05), (.2, 2.2), (0, 2.4)], (1.6, 4.4, -.9), (0, 1, 0), "iron", 10); k.smoke((1.6, 6.9, -.9), .16, .4)
    f = at(0, .5, 2.6); bw.band(k, f, 0, 2.45, 1.6, .22); bw.valve(k, f, 1.15, 1.35)
    if k.d < 2: k.lamp((-.95, 2.6, 2.95), .5)


@ruin("home")
def home_ruin(k):
    """Its own ruin: the walls down to their sills but one gable end, the roof plates in the rubble, the stove pipe lying across it."""
    hw, hd, h = SIZE["home"]; r = random.Random(601); bw.rpad(k, 3.6, 2.8)
    bw.walls_down(k, r, 3.4, 2.6, 1.0, keep={"back": [(-2.5, 2.5)]}); k.box((0, 1.6, -2.55), (5.0, 2.6, .3), "concrete", .03, sides="xXyYzZ")
    bw.slab(k, .6, .5, .6, 4.2, 2.8, .05, 18, -6, 10); bw.slab(k, -1.2, .4, -.6, 3.0, 2.0, .05, -12, 9, -20)
    k.cyl((-1.8, .35, 1.6), (1.6, .25, -.4), .15, "iron", 8); bw.heap(k, r, 1.4, .8, 1.3, .6); bw.scatter(k, r, 3.6, 2.8, 10)


@build("bunkhouse")
def bunkhouse(k):
    """Bunkhouse: beds for twenty-four. A long low concrete hall, a row of narrow arched amber windows down each side, a rank of four
    iron stove pipes through the riveted roof, a door at each end under its white band, one orange panel."""
    hw, hd, h = SIZE["bunkhouse"]; HW, HD, eh = hw - .5, hd - .55, 3.2; bw.pad(k, hw, hd); bay = 2 * HW / 6
    narrow = lambda L: [(-L + 2 * L / 6 * (i + .5), .55, .9, 2.0, 2.7) for i in range(6)]
    ends = [(0, 1.3, .3, 1.9, 2.6)]
    bw.shell(k, HW, HD, eh, bay=bay, given={"front": narrow(HW), "back": narrow(HW), "left": ends, "right": ends}, backs={"left": None, "right": None}, piers="long", pd=.5, pw=.4)
    bw.roof(k, HW, HD, eh, h - .25, o=.3, finials=False, strap=1.8)
    for sx in (-1, 1):
        f = at(sx * HW, 0, 0) @ rot("Y", 90 * sx); bw.door(k, f, 0, 1.2, 2.2); bw.band(k, f, 0, 2.75, 1.5, .2)
        if k.d < 2: k.lamp((sx * (HW + .3), 2.5, .9), .5)
    for i in range(4):
        x = -HW + 2 * HW * (i + .5) / 4; y = bw.roof_y(HD, eh, h - .25, -1.0)
        if k.d < 2: k.lathe([(.15, 0), (.13, 2.3), (.22, 2.35), (.18, 2.5), (0, 2.65)], (x, y - .4, -1.0), (0, 1, 0), "iron", 8)
        else: k.box((x, y + .9, -1.0), (.28, 2.6, .28), "iron", 0, sides="xXYzZ")
        k.smoke((x, y + 2.4, -1.0), .15, .35)
    bw.valve(k, at(0, 0, HD), -HW + .9)
    if k.d < 2:
        for i in range(6): x = -HW + 2 * HW / 6 * (i + .5); k.light((x, 1.6, HD + .5), .35, 2.2, .5)


@ruin("bunkhouse")
def bunkhouse_ruin(k):
    """Its own ruin: the long walls down to the sills, one end standing with its door, roof plates fallen in along the hall, two pipes in the rubble."""
    hw, hd, h = SIZE["bunkhouse"]; HW, HD = hw - .5, hd - .55; r = random.Random(611); bw.rpad(k, hw, hd)
    bw.walls_down(k, r, HW, HD, 1.1, keep={"left": [(-HD, HD)]}); k.box((-HW, 1.7, 0), (.4, 3.0, 2 * HD), "concrete", .03, sides="xXyYzZ")
    for i in range(3): bw.slab(k, -HW + 2.5 + i * 4.0, .45, r.uniform(-.8, .8), 3.6, 2.8, .05, r.uniform(-15, 15), r.uniform(-8, 8), r.uniform(-20, 20))
    for i in range(2): k.cyl((r.uniform(-4, 4), .3, -1.6), (r.uniform(-4, 4), .2, 1.4), .13, "iron", 8)
    bw.heap(k, r, 2.0, .3, 1.6, .7); bw.irons(k, r, HW, HD, 3); bw.scatter(k, r, hw, hd, 14)


STOREY = 3.3


@build("block")
def block(k):
    """Block: beds for seventy-two. Four storeys of stacked concrete bays on buttressed feet, rows of arched amber windows, iron straps between
    the storeys, a riveted plate roof and a bell in an iron cage on it (it calls a shift without power), one orange panel, the white band over the door."""
    hw, hd, h = SIZE["block"]; HW, HD = hw - .7, hd - .7; bw.pad(k, hw, hd); bay = 2 * HW / 6; top = .3 + 4 * STOREY; storeys = []
    for s in range(4):
        y0 = .3 + s * STOREY; y1 = y0 + STOREY
        def row(L, skip=()): return [(-L + 2 * L / round(2 * L / bay) * (i + .5), .7, y0 + .5, y0 + 2.0, y0 + 2.6) for i in range(round(2 * L / bay)) if i not in skip]
        given = {"front": row(HW, (2, 3) if s == 0 else ()), "back": row(HW), "left": row(HD), "right": row(HD)}; storeys.append((y0, y1, given))
        for nm, f, L in bw.sides(HW, HD):
            bw.wall(k, f, L, y0, y1, given[nm], "concrete", None, segs=3 if k.d == 0 else 1)   # v0.1.2 (warrenart): the windows open, men fire from them
            if s == 0:
                for x in bw.joints(L, bay if nm in ("front", "back") else 2 * L / 2): bw.pier(k, f, x, STOREY * 1.6, .75, 1.0, tip=False) # the buttressed feet
        if k.d == 0 and s > 0:
            for sz in (-1, 1): k.box((0, y0, sz * (HD + .06)), (2 * HW + .25, .18, .12), "iron", .01, sides="xXyYzZ")
            for sx in (-1, 1): k.box((sx * (HW + .06), y0, 0), (.12, .18, 2 * HD + .25), "iron", .01, sides="xXyYzZ")
        if k.d == 0:
            for i in range(round(2 * HW / bay)): x = -HW + 2 * HW / round(2 * HW / bay) * (i + .5); k.light((x, y0 + 1.6, HD + .5), .35, 2.4, .45)
    f = at(0, 0, HD); bw.door(k, f, 0, 2.0, 2.6); bw.band(k, f, 0, 3.0, 3.0, .26); bw.valve(k, f, 1.9)
    block_inside(k, HW, HD, top, bay, storeys)
    bw.roof(k, HW, HD, top, h - .9, o=.3, finials=False, strap=2.2)
    if k.d < 2: k.lamp((-1.4, 2.7, HD + .32), .6)
    # the bell in its iron cage on the ridge
    y = h - .9; k.box((0, y + .1, 0), (1.4, .2, 1.4), "iron", .01)
    for sx in (-1, 1):
        for sz in (-1, 1): k.bar((sx * .6, y + .1, sz * .6), (sx * .35, y + 1.6, sz * .35), .08, .08, "iron")
    k.box((0, y + 1.65, 0), (.9, .1, .9), "iron", .01)
    if k.d < 2: k.lathe([(0, 0), (.12, .02), (.2, .25), (.42, .75), (.46, .85), (0, .85)], (0, y + .7, 0), (0, 1, 0), "brass", 12)
    chimney_x = HW - 1.4; bw.chimney(k, chimney_x, -HD + 1.2, bw.roof_y(HD, top, h - .9, -HD + 1.2) - .4, h + .1, .3)


PART = 2.77   # the Block's inner walls stand on the bay joints either side of its middle bay (x = +-PART)


def block_inside(k, HW, HD, top, bay, storeys):
    """v0.1.2 (warrenart, plan B17 5): the Block inside. Every storey: a room at each end and a stair hall in the middle, inner walls on
    the bay joints with a doorway each, floors between the storeys, a switchback of iron stairs up the hall, the walls' inner faces;
    its rooms file from the same run (tools/blender/rooms.py)."""
    M = RM.at(k); halls = []; rooms = []
    flights = [((-1.2 if s % 2 == 0 else 1.2), (2.4, -2.4) if s % 2 == 0 else (-2.4, 2.4)) for s in range(3)]
    for s, (y0, y1, given) in enumerate(storeys):
        fl = M.floor(y0); cy = y1 - (.25 if s < 3 else 0)
        if k.d < 2:
            for nm, f, L in bw.sides(HW, HD): bw.inner_face(k, f, L, y0, y1, given[nm], segs=3 if k.d == 0 else 1)
            for sx in (-1, 1):   # the inner walls, a doorway in each
                x = sx * PART
                for z0, z1 in ((-HD + .32, -.6), (.6, HD - .32)): k.box((x, (y0 + cy) / 2, (z0 + z1) / 2), (.2, cy - y0, z1 - z0), "concrete", 0, sides="xXzZ")
                k.box((x, (y0 + 2.2 + cy) / 2, 0), (.2, cy - y0 - 2.2, 1.2), "concrete", 0, sides="xXyzZ")
            if s > 0:   # this storey's floor, the stair's well cut out of it
                sx, (za, zb) = flights[s - 1]; z0, z1 = min(za, zb), max(za, zb); t = .25
                for xa, xb, zz in ((-HW + .32, sx - .6, None), (sx + .6, HW - .32, None), (sx - .6, sx + .6, (-HD + .32, z0)), (sx - .6, sx + .6, (z1, HD - .32))):
                    za_, zb_ = zz or (-HD + .32, HD - .32); k.box(((xa + xb) / 2, y0 - t / 2, (za_ + zb_) / 2), (xb - xa, t, zb_ - za_), "concrete", 0, sides="yY")
            if s < 3: sx, (za, zb) = flights[s]; bw.iron_stair(k, (sx, y0, za), (sx, y0 + STOREY, zb), 1.0)
            for x in (-5.5, 0, 5.5): k.light((x, y0 + 2.5, 0), .45, 5.0, .5)
        W = M.room("room", fl, (-(HW + PART) / 2, y0, 0), bw.rect(-HW + .35, -PART - .12, -HD + .35, HD - .35))
        hall = M.room("hall", fl, (0, y0, 0), bw.rect(-PART + .12, PART - .12, -HD + .35, HD - .35))
        E = M.room("room", fl, ((HW + PART) / 2, y0, 0), bw.rect(PART + .12, HW - .35, -HD + .35, HD - .35)); halls.append(hall); rooms.append((W, hall, E))
        for r_, x in ((W, -PART), (E, PART)):
            M.door(r_, hall, (x, y0, 0), 1.2, 2.2); M.slot(r_, (x - (.8 if x < 0 else -.8), y0, 1.0), math.pi / 2 if x > 0 else -math.pi / 2, "door")
        M.slot(hall, (-PART + .7, y0, -1.2), math.pi / 2, "door"); M.slot(hall, (PART - .7, y0, 1.2), -math.pi / 2, "door")
        for r_, x0, x1 in ((W, -HW + .35, -PART - .12), (E, PART + .12, HW - .35)): bw.corners(M, r_, x0, x1, -HD + .35, HD - .35, y0)
        sa = [(nm, f, L, given[nm]) for nm, f, L in bw.sides(HW, HD)]
        for r_, test in ((W, lambda nm, x, f: (f @ V((x, 0, 0))).x < -PART), (hall, lambda nm, x, f: abs((f @ V((x, 0, 0))).x) < PART), (E, lambda nm, x, f: (f @ V((x, 0, 0))).x > PART)):
            bw.windows_of(M, r_, sa, y0, lambda sl, y0=y0: sl - y0, keep=test)
        if s > 0: sx, (za, zb) = flights[s - 1]; M.stair(halls[s - 1], hall, [(sx, storeys[s - 1][0], za), (sx, (storeys[s - 1][0] + y0) / 2, (za + zb) / 2), (sx, y0, zb)])
    M.door(halls[0], -1, (0, .3, HD), 2.0, 2.6)
    if k.d < 2: k.face([(-HW, top - .02, HD), (HW, top - .02, HD), (HW, top - .02, -HD), (-HW, top - .02, -HD)], "concrete")   # the top storey's ceiling


@ruin("block")
def block_ruin(k):
    """Its own ruin: the ground storey standing on its feet, a corner up to the second, floors fallen in as slabs, the bell lying in the rubble."""
    hw, hd, h = SIZE["block"]; HW, HD = hw - .7, hd - .7; r = random.Random(621); bw.rpad(k, hw, hd)
    bw.walls_down(k, r, HW, HD, STOREY * .8, keep={"front": [(HW - 3.0, HW)], "right": [(HD - 3.0, HD)]})
    k.box((HW - 1.5, STOREY + 1.0, HD - .2), (3.0, 2 * STOREY - 2.0, .4), "concrete", .03, sides="xXyYzZ"); k.box((HW - .2, STOREY + 1.0, HD - 1.5), (.4, 2 * STOREY - 2.0, 3.0), "concrete", .03, sides="xXyYzZ")
    for i in range(4): bw.slab(k, r.uniform(-HW + 2, HW - 2), .5 + i * .25, r.uniform(-HD + 2, HD - 2), 4.5, 3.5, .18, r.uniform(-14, 14), r.uniform(-10, 10), r.uniform(-30, 30), "concrete")
    if k.d < 2: k.lathe([(0, 0), (.12, .02), (.2, .25), (.42, .75), (.46, .85), (0, .85)], (1.2, .45, -1.0), (1, 0, 0), "brass", 12)
    bw.heap(k, r, -2.0, .5, 2.6, 1.4); bw.heap(k, r, 3.0, -2.5, 2.0, 1.0); bw.irons(k, r, HW, HD, 6); bw.scatter(k, r, hw, hd, 22)


# ------------------------------------------------------------------------------------------------ the piles: what labourers set down, one model a good

def sack(k, x, y, z, yaw, layer="burlap", s=1.0):
    """A filled sack lying on its side, tied at one end."""
    with k.under(at(x, y, z) @ rot("Y", yaw)):
        k.lathe([(0, -.42 * s), (.16 * s, -.4 * s), (.24 * s, -.25 * s), (.26 * s, 0), (.24 * s, .25 * s), (.14 * s, .4 * s), (.05 * s, .46 * s), (0, .5 * s)], (0, .22 * s, 0), (1, 0, 0), layer, 8 if k.d < 2 else 5)


def bundle(k, x, y, z, yaw, layer, n=6, length=1.2):
    """Bars strapped in a bundle: two layers, two iron straps."""
    with k.under(at(x, y, z) @ rot("Y", yaw)):
        for i in range(n): k.box((0, .07 + (i // 3) * .13, (i % 3 - 1) * .14), (length, .12, .12), layer, .01)
        if k.d < 2:
            for sx in (-.35, .35): k.box((sx * length, .14, 0), (.05, .3, .46), "iron", .005)


def ammo_box(k, x, y, z, yaw, s=1.0):
    """A box of laser cartridges: dark plate with an orange band and a carrying handle."""
    with k.under(at(x, y, z) @ rot("Y", yaw)):
        k.box((0, .16 * s, 0), (.55 * s, .32 * s, .32 * s), "plate", .02); k.box((0, .2 * s, 0), (.57 * s, .06 * s, .34 * s), "orange", .005)
        if k.d < 2: k.bar((-.12 * s, .34 * s, 0), (.12 * s, .34 * s, 0), .03, .03, "iron")


def shell_pair(k, x, y, z, yaw):
    """Two shells in their wooden carry frame."""
    with k.under(at(x, y, z) @ rot("Y", yaw)):
        k.box((0, .06, 0), (.9, .08, .5), "timber", .01)
        for sz in (-.12, .12): k.lathe([(0, 0), (.075, 0), (.075, .45), (.06, .58), (0, .72)], (-.36, .16, sz), (1, 0, 0), "steel", 10 if k.d < 2 else 6); k.cyl((-.42, .16, sz), (-.36, .16, sz), .08, "brass", 8)


def rocket_pair(k, x, y, z, yaw):
    """Two rockets lashed together, orange noses."""
    with k.under(at(x, y, z) @ rot("Y", yaw)):
        for sz in (-.09, .09): k.cyl((-.7, .1, sz), (.5, .1, sz), .07, "iron", 8); k.lathe([(.07, 0), (.04, .16), (0, .22)], (.5, .1, sz), (1, 0, 0), "orange", 8)
        if k.d < 2:
            for sx in (-.4, .2): k.box((sx, .1, 0), (.05, .18, .34), "burlap", .005)


def carry_frame(k, L, W):
    """Two poles and two crossbars: what a team carries a gun on."""
    if k.d == 2:
        for sz in (-W / 2, W / 2): k.box((0, .25, sz), (L, .1, .1), "timber", 0, sides="xXyYzZ")
        return
    for sz in (-W / 2, W / 2): k.bar((-L / 2, .25, sz), (L / 2, .25, sz), .09, .09, "timber")
    for sx in (-L / 2 + .4, L / 2 - .4): k.bar((sx, .25, -W / 2), (sx, .25, W / 2), .08, .08, "timber")
    for sx in (-L / 2 + .4, L / 2 - .4):
        for sz in (-W / 2, W / 2): k.box((sx, .12, sz), (.12, .25, .12), "timber", .01)


def pile_items(name):
    """(builder, many): how a pile of this good lies, one item at a time, so it fills as it holds more."""
    r = random.Random(hash(name) & 0xffff)
    def spot(i, n, rad):
        a = i * 2.39996 + r.uniform(-.2, .2); d = rad * math.sqrt((i + .5) / n); return d * math.cos(a), d * math.sin(a), r.uniform(0, 180)
    if name in ("coal", "iron_ore", "food"):
        layer = {"coal": "lumps", "iron_ore": "lumps", "food": "burlap"}[name]
        def item(k, i, n): x, z, yaw = spot(i, n, .8); sack(k, x, (i // 6) * .28, z, yaw, "burlap" if name == "food" or i % 3 else layer)
        return item, 12
    if name in ("iron", "copper", "steel"):
        layer = {"iron": "iron", "copper": "brass", "steel": "steel"}[name]
        def item(k, i, n): bundle(k, (i % 2 - .5) * .3, (i // 2) * .3, (i % 3 - 1) * .1, 90 * (i // 2 % 2) + r.uniform(-6, 6), layer, 6, 1.3)
        return item, 6
    if name == "cartridges":
        def item(k, i, n): ammo_box(k, (i % 3 - 1) * .6, (i // 6) * .34, (i // 3 % 2 - .5) * .4, r.uniform(-8, 8))
        return item, 6
    if name == "shells":
        def item(k, i, n): shell_pair(k, (i % 2 - .5) * .6, (i // 4) * .2, (i // 2 % 2 - .5) * .55, r.uniform(-5, 5) + 90 * (i // 4 % 2))
        return item, 8
    if name == "rockets":
        def item(k, i, n): rocket_pair(k, 0, (i // 3) * .2, (i % 3 - 1) * .4, r.uniform(-6, 6))
        return item, 6
    if name == "stone":   # v0.3.4 (v034-stores): cut grey blocks in a squat stack, two courses
        def item(k, i, n): c = i % 6; x, z = (c % 3 - 1) * .58, (c // 3 - .5) * .5; k.box((0, .2, 0), (.54, .4, .44), "concrete", .03, at(x, (i // 6) * .41, z) @ rot("Y", r.uniform(-7, 7)))
        return item, 12
    return None, 0


def gun_pile(gun, L, W, back=0.0):
    """A gun on its carry frame, its trails along the frame (back: how far behind the axle the gun's middle lies)."""
    def f(k):
        carry_frame(k, L, W); k.moving(STACK); bb.stack(k, 0, 1)
        if k.d < 2:
            with k.under(at(-back, .32, 0) @ rot("Y", -90)): bb.KINDS[gun][0](k)
        else: k.box((0, .32 + W * .45, 0), (L * .8, W * .9, W * .8), "steel", 0, sides="xXYzZ") # far: the gun as one block on its frame
        k.still()
    return f


FAR_LAYER = {"cartridges": "plate", "shells": "steel", "iron": "iron", "copper": "brass", "coal": "lumps", "food": "burlap", "iron_ore": "lumps", "rockets": "iron", "steel": "steel", "stone": "concrete"}


def make_pile(name):
    if name == "howitzer": return gun_pile("gun_howitzer", 6.0, 2.5, 1.9)
    if name == "mortar": return gun_pile("gun_mortar", 1.8, 1.2, 0.2)
    item, n = pile_items(name)
    def f(k):
        k.box((0, .02, 0), (1.9, .04, 1.9), "earth", 0, sides="Y")  # the trodden patch it lies on
        k.moving(STACK)
        for i in range(n):
            bb.stack(k, i, n)
            if k.d < 2: item(k, i, n)
            else: a = i * 2.39996; d = .75 * math.sqrt((i + .5) / n); k.box((d * math.cos(a), .14 + (i // 6) * .26, d * math.sin(a)), (.6, .26, .4), FAR_LAYER[name], 0, sides="xXYzZ") # far: a box an item
        k.still()
    return f


for g in GOODS: build("pile_" + g)(make_pile(g))


@build("pile")
def pile(k):
    """The plain pile (goods of no pile of their own): a sack, a box and a bundle."""
    k.box((0, .02, 0), (1.9, .04, 1.9), "earth", 0, sides="Y"); k.moving(STACK)
    for i, f in enumerate([lambda: sack(k, -.4, 0, .2, 30), lambda: ammo_box(k, .4, 0, -.3, -10), lambda: bundle(k, 0, .3, 0, 75, "iron", 6, 1.1), lambda: sack(k, .3, .28, .4, 120)]): bb.stack(k, i, 4); f()
    k.still()


# ------------------------------------------------------------------------------------------------ checks, pictures

HOMES = ["home", "bunkhouse", "block"]
ca.PLACE_CLASS.update({"home": "medium", "bunkhouse": "medium", "block": "large"})   # this run's budgets (check_assets' own table is the warart track's this wave)
PILE_BUDGET = (3000, 900, 250)   # a pile is a small piece; a gun on its frame is the largest


def check(names):
    bad = ca.check_places(kit.PLACES, only=[n for n in names if n in HOMES] + [n + "_ruin" for n in names if n in HOMES])
    for n in names:
        if n in HOMES: continue
        try: head, _ = ca.read_place(os.path.join(kit.PLACES, n + ".place"))
        except Exception as e: bad.append(f"{n}.place: unreadable: {e}"); continue
        tris = [lv["indices"] // 3 for lv in head["levels"]]
        if len(tris) != 3 or any(t > c for t, c in zip(tris, PILE_BUDGET)) or not tris[0] >= tris[1] >= tris[2]: bad.append(f"{n}.place: triangles {tris}, budget {PILE_BUDGET}")
    for p in bad: print("FAIL", p, flush=True)
    return not bad


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    what = argv[0] if argv else "build"; names = [a for a in argv if a in KINDS] or list(KINDS)
    if what == "build":
        bad_rooms = []
        for n in names:
            f, fr = KINDS[n]; kits = kit.write(n, f, {"stack": True} if n.startswith("pile") else None)
            if n == "block": bad_rooms += RM.write(n, kits[0], os.path.join(kit.PLACES, "rooms"))   # v0.1.2 (warrenart): its rooms file
            if fr: kit.write(n + "_ruin", fr)
        ok = check(names) and not bad_rooms; sys.stdout.flush(); os._exit(0 if ok else 1)
    pics = opt("--pics", os.path.join(kit.ROOT, "assets", "ui", "cards")); os.makedirs(pics, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "card":
        cam = bw.card_stage(); mats = bb.materials()
        for n in names:
            k = bw.kit_of(KINDS[n][0]); lo, hi = bw.bounds(k)
            if n.startswith("pile"): k.faces = [f for f in k.faces]  # full: every item shows (the card's level is near, all steps)
            o = bw.to_mesh(k, n, mats); w = max(math.hypot(hi.x - lo.x, hi.z - lo.z), (hi.y - lo.y) * 1.3, 3.0) * 1.08
            bw.shoot(cam, os.path.join(pics, f"building.{n}.png"), ((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2), 32, 24, w, (768, 768)); bpy.data.objects.remove(o)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
