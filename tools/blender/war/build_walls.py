"""v0.3.4 (v034-walls; plan E:/Dirtside-data/v034-prep/plan-v034-walls.md 6, GAME_BIBLE 8.46): the wall, its posts and breaches, the gate, its leaves and its ruin.
The old bastion kit (build_bastion.py: riveted iron, the caged lamp, castle scale) stays for TestBastion; these are ours at a man's scale, from the same parts.

    blender -b --factory-startup --python tools/blender/war/build_walls.py -- build [name ...] [--out DIR]
    blender -b --factory-startup --python tools/blender/war/build_walls.py -- card [--pics DIR]
    blender -b --factory-startup --python tools/blender/war/build_walls.py -- render --pics DIR [--round N]

build   writes into DIR (default assets/places):
          wall_crib.place            one 3 m crib (walls.every) along X from -1.5 to 1.5, 1.2 m thick (walls.half), 2.2 m high (walls.height), its outside face +Z: two grey
                                     riveted sheets braced apart by tie rods, packed earth at the top under a rolled lip, a row of sacking bags on the outside edge, two patched
                                     plates, the earth trodden against its inner foot
          wall_crib_dented.place     the same hurt: sheets pushed in, a plate hanging, gouges, earth trickling out of a split
          wall_crib_breached.place   the crib torn open: the outer sheets bent outward like opened tins, the earth spilt out and down into the ditch (+Z), the inner sheet sagging
          wall_crib_plated.place     v0.3.5 (v035-siege, C14; GAME_BIBLE 8.50): the crib with a second skin on its outer face: four steel plates lapped one over the next, bolted
                                     through two flat bars to the crib's stiffeners, a heavier rolled lip, the earth still showing at the top
          wall_crib_plated_dented.place   the same hurt: one plate sprung at its corner and hanging by a bolt, two bolts sheared, bite gouges where the plate is gone
          wall_crib_plated_breached.place the crib torn open as a plain breach, its plates folded back with the sheets, one plate flat in the spilt earth
          wall_post.place            the H-section iron post that stands at every joint and at a run's end (its foot plate, a cap)
          gate.place, gate_ruin.place   two riveted box posts 8.4 m apart (halfWide 4.2) under an iron lintel, pin hinges, a small caged lamp, one orange plate; the gate's head
                                     names its hinges ("hingeAt": x either side, y, z) for the leaves; and its ruin (a post stump, the lintel down, a leaf flat)
          gate_leaf.place            one leaf, 3.4 m along +X from its hinge (its origin), 3.0 m high, braced and riveted on both faces (the window draws it twice, the second turned)
          gate_leaf_bent.place       the same leaf bent and torn (below half health it hangs crooked)
card    building.wall.png, building.gate.png, building.plated_wall.png (v0.3.5) into DIR (default assets/ui/cards), as build_war.py card.
render  shape renders on grey ground for a look (the crib's three states and its post, the gate open, its leaf, its ruin).

Space as every place: metres, X right, Y up, Z out of the front (+Z). No brown plate, no shovel shapes, no stone blocks: grey iron, raw earth, sacking (ART.md, CLAUDE.md).
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(os.path.dirname(HERE), "humans")); sys.path.insert(0, os.path.dirname(HERE))
import build_war as bw  # noqa: E402
import check_assets as ca  # noqa: E402
import kit  # noqa: E402
from kit import V, at, rot  # noqa: E402
from mathutils import Matrix  # noqa: E402

near = bw.near


def about(c, m):
    """The turn m about the point c (kit.box turns its centre with it, so a box turned in place needs this)."""
    return at(*c) @ m @ at(-c[0], -c[1], -c[2])


L, T, H = 1.5, .6, 2.2           # the crib: half length (walls.every / 2), half thickness (walls.half), height (walls.height)
GATE_HW, POST, LEAF, LEAF_H = 4.2, .8, 3.4, 3.0   # the gate: half width (war.json gate.halfWide), post size, a leaf's length and height
HINGE = (GATE_HW - POST - .0, .12, 0.0)   # the leaves' hinges: x either side (the posts' inner faces), y above the ground, z


# ------------------------------------------------------------------------------------------------ the crib

def sheet(k, z, y0, y1, x0=-L, x1=L, out=1, dents=(), layer="iron"):
    """One riveted iron sheet in the XY plane at z, its face out (+Z when out > 0): panels between vertical stiffeners every 1.5 m, horizontal seams with rivets.
    dents: [(x, y, r, depth)] pushed in (the near level shows them as tilted panels)."""
    t = .04; zf = z + out * t / 2
    for i in range(2):   # two panels a crib, each its own plate (you can see the join)
        a, b = x0 + (x1 - x0) * i / 2 + .02, x0 + (x1 - x0) * (i + 1) / 2 - .02; mx = (a + b) / 2; m = Matrix.Identity(4)
        for dx, dy, r, d in dents:
            if a <= dx <= b and k.d < 2: m = at(mx, (y0 + y1) / 2, z) @ rot("Y", d * 14 * (1 if dx > mx else -1)) @ rot("X", d * 6) @ at(-mx, -(y0 + y1) / 2, -z) @ at(0, 0, -out * d * .06)
        k.box((mx, (y0 + y1) / 2, z), (b - a, y1 - y0, t), layer, .01, m)
        if k.d == 0:
            k.rivets([m @ V((x, y, zf + out * .005)) for x in (a + .05, b - .05) for y in k.line((0, y0 + .1, 0), (0, y1 - .1, 0), .3) for y in [y.y]], (0, 0, out), .03)
    if k.d < 2:
        for x in (x0 + .02, 0.0, x1 - .02): k.box((x, (y0 + y1) / 2, z + out * .06), (.12, y1 - y0, .08), "iron", .01)   # the channel stiffeners
        for y in (y0 + .45, (y0 + y1) / 2 + .2): k.box((0, y, z + out * .04), (x1 - x0, .07, .05), "steel", .005)   # the seam straps


def tie_rods(k, y_rows=(.55, 1.45)):
    """Tie rods through both sheets, a square nut plate on each face (the cribs are braced apart; earth between)."""
    if k.d == 2: return
    for x in (-.75, .75):
        for y in y_rows:
            k.cyl((x, y, -T - .08), (x, y, T + .08), .025, "steel", near(k, 6, 5, 4), caps=False)
            for s in (-1, 1): k.box((x, y, s * (T + .07)), (.14, .14, .03), "iron", .005)


def lip(k):
    """The top: packed earth between the sheets (raw, a little heaped), the rolled iron lip on the outside edge, a row of sacking bags behind it."""
    k.box((0, H - .1, 0), (2 * L - .06, .16, 2 * T - .08), "earth", 0, sides="xXYzZ")
    k.cyl((-L, H + .02, T), (L, H + .02, T), .07, "iron", near(k, 10, 6, 4), caps=k.d == 2)
    r = random.Random(41); n = near(k, 5, 3, 1)
    for i in range(n):
        x = -L + (i + .5) * 2 * L / n; m = at(x, H + .05, T - .32) @ rot("Y", r.uniform(-7, 7))
        k.box((0, 0, 0), (2 * L / n - .06 if k.d < 2 else 2 * L - .1, .18, .34), "burlap", near(k, .05, .02, 0), m, wear=.15)   # sacking: soft edges, not worn bright


def inner_foot(k):
    """The earth trodden against the inner foot (the fire step's edge reaches up to it)."""
    if k.d == 2: return
    k.face([(-L, 0, -T - .02), (L, 0, -T - .02), (L, .5, -T - .02), (-L, .5, -T - .02)][::-1], "earth", 0)
    k.face([(-L, .5, -T - .02), (L, .5, -T - .02), (L, 0, -T - .55), (-L, 0, -T - .55)], "earth", 0)


def ends(k):
    """The crib's open ends, closed by plates (each crib stands on its own; a post covers the joint)."""
    for s in (-1, 1): k.box((s * (L - .02), H / 2, 0), (.04, H, 2 * T), "iron", 0, sides="xX")


def patches(k):
    """Two smaller plates riveted over old holes on the outside face."""
    if k.d == 2: return
    for x, y, w, h in ((-.6, 1.25, .55, .4), (.95, .55, .4, .35)):
        k.box((x, y, T + .045), (w, h, .02), "steel", .005)
        if k.d == 0: k.rivets([V((x + sx * (w / 2 - .04), y + sy * (h / 2 - .04), T + .06)) for sx in (-1, 1) for sy in (-1, 1)], (0, 0, 1), .022)


def wall_crib(k):
    sheet(k, T, 0, H, out=1); sheet(k, -T, 0, H, out=-1); ends(k); tie_rods(k); lip(k); patches(k); inner_foot(k)


def wall_crib_dented(k):
    """Hurt: the sheets pushed in, a plate hanging off one rivet, bite gouges (dark earth showing), earth trickling from a split."""
    dents = ((-.7, 1.2, .5, 1.0), (.8, .8, .4, .7)); sheet(k, T, 0, H, out=1, dents=dents); sheet(k, -T, 0, H, out=-1); ends(k); tie_rods(k); lip(k); inner_foot(k)
    if k.d < 2:
        k.box((.95, .45, T + .12), (.4, .35, .02), "steel", .005, at(.95, .62, T + .1) @ rot("Z", 38) @ at(-.95, -.62, -T - .1))   # the patch hanging
        k.soot = .7
        for i in range(near(k, 5, 3, 0)): c = (-.2 + i * .18, 1.5 - i * .14, T + .05); k.box(c, (.05, .45, .03), "earth", 0, about(c, rot("Z", 18)))   # gouges
        k.soot = 0
        for i in range(near(k, 4, 2, 0)): c = (.3 + i * .12, .12, T + .25 + i * .1); k.box(c, (.3, .14 + .04 * (3 - i), .3), "earth", 0, about(c, rot("Y", i * 20)))   # the trickle at its foot


def wall_crib_breached(k):
    """Cut: torn open from outside. The outer sheets bent outward like opened tins, the earth spilt down into the ditch (+Z), the top bags thrown, the inner sheet sagging in."""
    sheet(k, -T, 0, H * .78, out=-1)
    for s in (-1, 1):   # the two outer panels, torn from the middle and bent out about their outer stiffener
        with k.under(at(s * L, 0, T) @ rot("Y", -s * 62) @ rot("X", -12) @ at(-s * L, 0, -T)):
            k.box((s * L * .5, H * .42, T), (L - .05, H * .84, .04), "iron", .01)
            if k.d == 0: k.rivets([V((s * L * .5 + dx, y, T + .03)) for dx in (-.55, .55) for y in (.4, 1.0, 1.6)], (0, 0, 1), .03)
            if k.d < 2: k.box((s * L * .5, H * .42 + .2, T + .05), (L - .1, .07, .05), "steel", .005)
    for s in (-1, 1): k.box((s * (L - .1), .7, T + .06), (.12, 1.4, .08), "iron", .01)   # the stiffener stubs at the ends
    for s in (-1, 1): k.box((s * (L - .02), H * .4, 0), (.04, H * .8, 2 * T), "iron", 0, sides="xX")
    k.soot = .35   # the spilt earth: a fan out of the gap, down the slope into the ditch
    r = random.Random(7)
    for i in range(near(k, 14, 7, 3)):
        a = r.uniform(-.9, .9); d = r.uniform(.2, 2.2); s = r.uniform(.45, .9) * (1.3 - d / 3); y = max(.05, .9 - d * .42)
        c = (math.sin(a) * d * .7, y * .5, T + math.cos(a) * d * .9); k.box(c, (s, max(.12, y), s * 1.2), "earth", 0, about(c, rot("Y", r.uniform(0, 90))) if k.d < 2 else None)
    k.soot = 0
    for i in range(near(k, 3, 2, 1)):   # bags thrown down
        c = (-.8 + i * .7, .12, T + 1.1 + i * .3); k.box(c, (.55, .18, .34), "burlap", .02, about(c, rot("Y", 30 + i * 40)), wear=.15)
    k.box((0, .45, 0), (2 * L - .1, .9, 2 * T - .1), "earth", 0, sides="Y")   # what earth is left in the crib
    if k.d < 2:
        for x in (-.75, .75): k.cyl((x, .55, -T), (x + .3, .7, T + .5), .025, "steel", 5, caps=False)   # a tie rod pulled through


# ------------------------------------------------------------------------------------------------ v0.3.5 (v035-siege, C14; GAME_BIBLE 8.50): the plated crib

PZ = T + .2                      # the plates' face: in front of the sheet (T), its stiffeners (to T + .10) and the flat bars (to T + .155)
PLATES = 4                       # plates across a crib, lapped one over the next
PW = 2 * L / PLATES + .1         # a plate's width (0.1 m of lap)
P0, P1 = .06, H - .16            # a plate's foot and head (the lip above stays clear)


def flat_bars(k, gone=()):
    """The two flat bars across the outer face, bolted to the crib's stiffeners: what the plates are bolted to. gone: bars left out (a breach)."""
    if k.d == 2: return
    for i, y in enumerate((.5, 1.62)):
        if i in gone: continue
        k.box((0, y, T + .13), (2 * L - .06, .12, .05), "iron", .005)
        if k.d == 0: k.rivets([V((x, y, T + .158)) for x in (-L + .04, 0.0, L - .04)], (0, 0, 1), .028)


def plate(k, i, m=None, bolts=True, sheared=()):
    """Plate i (0 at -X) of the skin: steel, lapped over plate i - 1 (turned a little about Y so its -X edge sits under the last one's +X edge), a folded edge at its head, four
    bolts through the flat bars (sheared: their places left empty, the stubs dark). m: a turn of its own (a plate sprung or folded back)."""
    x = -L + (i + .5) * (2 * L / PLATES); lap = at(x, 0, PZ) @ rot("Y", -3.5) @ at(-x, 0, -PZ); mm = lap if m is None else m @ lap
    k.box((x, (P0 + P1) / 2, PZ), (PW, P1 - P0, .03), "steel", .006, mm, wear=.6)
    if k.d < 2: k.box((x, P1 - .03, PZ + .025), (PW - .04, .06, .03), "steel", .004, mm, wear=.9)   # the head turned out: rain off, a blade turned aside
    if k.d == 0 and bolts:
        pts = [V((x + dx, y, PZ + .02)) for j, (dx, y) in enumerate(((-PW / 2 + .1, .5), (PW / 2 - .1, .5), (-PW / 2 + .1, 1.62), (PW / 2 - .1, 1.62))) if j not in sheared]
        k.rivets([mm @ q for q in pts], tuple((mm.to_3x3() @ V((0, 0, 1))).normalized()), .034, "steel")
        for j in sheared:   # the sheared bolts: a dark stub where each was
            dx, y = ((-PW / 2 + .1, .5), (PW / 2 - .1, .5), (-PW / 2 + .1, 1.62), (PW / 2 - .1, 1.62))[j]; k.soot = .9; k.box((x + dx, y, PZ + .02), (.05, .05, .02), "iron", 0, mm); k.soot = 0


def heavy_lip(k):
    """The heavier lip of a plated crib: a second rolled iron lip in front of the old one, on the plates' heads."""
    k.cyl((-L, H - .06, PZ + .02), (L, H - .06, PZ + .02), .09, "iron", near(k, 10, 6, 4), caps=k.d == 2)
    if k.d < 2: k.box((0, H - .15, (T + PZ) / 2 + .02), (2 * L - .04, .1, PZ - T), "iron", .005, sides="xXyYZ")   # its strap back to the old lip


def wall_crib_plated(k):
    sheet(k, T, 0, H, out=1); sheet(k, -T, 0, H, out=-1); ends(k); tie_rods(k); lip(k); inner_foot(k); flat_bars(k)
    for i in range(PLATES): plate(k, i)
    heavy_lip(k)


def wall_crib_plated_dented(k):
    """Hurt: plate 1 sprung at its foot and hanging off one top bolt, the crib's sheet bitten behind it (gouges, earth showing); plate 3 dented in, two of its bolts sheared."""
    dents = ((-.4, 1.0, .5, .9),); sheet(k, T, 0, H, out=1, dents=dents); sheet(k, -T, 0, H, out=-1); ends(k); tie_rods(k); lip(k); inner_foot(k); flat_bars(k)
    plate(k, 0)
    hinge = (-L + 1.5 * (2 * L / PLATES) - PW / 2 + .1, 1.62, PZ)   # plate 1 hangs off its top left bolt, swung out at the foot
    plate(k, 1, about(hinge, rot("Z", -24) @ rot("X", 16)), sheared=(0, 1, 3))
    plate(k, 2)
    plate(k, 3, about((L - (2 * L / PLATES) / 2, 1.0, PZ), rot("Y", 7) @ at(0, 0, -.04)), sheared=(1, 3))
    if k.d < 2:
        k.soot = .7
        for i in range(near(k, 5, 3, 0)): c = (-.95 + i * .16, 1.25 - i * .13, T + .05); k.box(c, (.05, .42, .03), "earth", 0, about(c, rot("Z", 18)))   # gouges where the plate is gone
        k.soot = 0
        for i in range(near(k, 3, 2, 0)): c = (-.6 + i * .14, .12, T + .3 + i * .1); k.box(c, (.28, .13 + .04 * (2 - i), .28), "earth", 0, about(c, rot("Y", i * 25)))   # earth trickling from a split
    heavy_lip(k)


def wall_crib_plated_breached(k):
    """Cut: the plain breach (the outer sheets bent out like opened tins, the earth spilt into the ditch), its plates folded back with the sheets, one plate flat in the earth."""
    wall_crib_breached(k)
    for s in (-1, 1):   # the plates on each torn panel go with it, bent out about the outer stiffener
        with k.under(at(s * L, 0, T) @ rot("Y", -s * 62) @ rot("X", -12) @ at(-s * L, 0, -T)):
            for i in ((0, 1) if s < 0 else (2, 3)):
                if i in (1, 2) and k.d < 2: plate(k, i, about((-L + (i + .5) * (2 * L / PLATES), P1, PZ), rot("X", -14)), sheared=(0, 2))   # the inner two crumpled over at the head
                else: plate(k, i, bolts=k.d == 0)
            if k.d < 2: k.box((s * L * .5, 1.62, T + .13), (L - .06, .12, .05), "iron", .005)   # its piece of flat bar
    with k.under(at(.5, .08, T + 1.7) @ rot("Y", 23) @ rot("X", -86) @ at(0, -(P0 + P1) / 2, -PZ)): plate(k, 2, bolts=False)   # one torn off, flat in the spilt earth


def wall_post(k):
    """The H-section post at a joint: two flanges and a web, a foot plate bolted down, a cap; 2.45 m (it stands over the crib's lip)."""
    h = H + .25
    for s in (-1, 1): k.box((0, h / 2, s * (T + .1)), (.3, h, .05), "iron", .01)
    k.box((0, h / 2, 0), (.05, h, 2 * T + .2), "iron", .005)
    k.box((0, .03, 0), (.5, .06, 2 * T + .5), "iron", .01); k.box((0, h + .03, 0), (.36, .06, 2 * T + .3), "iron", .01)
    if k.d == 0:
        k.rivets([V((sx * .18, .065, sz * (T + .18))) for sx in (-1, 1) for sz in (-1, 1)], (0, 1, 0), .03)
        k.rivets([V((0, y, s * (T + .13))) for s in (-1, 1) for y in (.5, 1.2, 1.9)], (0, 0, 1), .028)


# ------------------------------------------------------------------------------------------------ the gate

def gate_post(k, s, h=3.6, broken=None):
    """A riveted box post, 0.8 m square, on a poured foot; the hinge pins on its inner face; a stub of crib on its outer side so the wall meets it."""
    x = s * (GATE_HW - POST / 2); top = broken or h
    k.box((x, .15, 0), (POST + .3, .3, POST + .3), "concrete", .03, sides="xXYzZ")
    k.box((x, top / 2 + .15, 0), (POST, top - .3, POST), "iron", .02, sides="xXYzZ" if broken is None else "xXYzZ")
    if k.d < 2:
        for y in (.9, 1.9, 2.9):
            if y > top: continue
            k.box((x, y, 0), (POST + .06, .1, POST + .06), "steel", .01)
            if k.d == 0: k.rivets([V((x + dx, y, POST / 2 + .04)) for dx in (-.25, 0, .25)] + [V((x + dx, y, -POST / 2 - .04)) for dx in (-.25, 0, .25)], (0, 0, 1), .03)
        if broken is None:
            for y in (.5, 2.6):
                k.cyl((x - s * (POST / 2), y - .25, 0), (x - s * (POST / 2), y + .25, 0), .05, "steel", near(k, 8, 6, 4))   # the pins
                k.box((x - s * (POST / 2 + .06), y, 0), (.12, .14, .22), "iron", .01)


def lintel(k):
    """The plain iron lintel across the posts, one orange plate on its outside, a small caged lamp under it."""
    k.box((0, 3.75, 0), (2 * GATE_HW, .3, .6), "iron", .02); k.box((0, 3.95, 0), (2 * GATE_HW + .2, .1, .7), "iron", .01)
    if k.d < 2:
        k.box((0, 3.75, .31), (1.0, .22, .02), "orange", .005, sides="xXyYZ")
        if k.d == 0: k.rivets([V((x, 3.75, .31)) for x in k.line((-3.9, 0, 0), (3.9, 0, 0), .45) for x in [x.x] if abs(x) > .6], (0, 0, 1), .03)
        k.bar((0, 3.6, .1), (0, 3.38, .1), .05, .05, "iron"); k.lamp((0, 2.98, .1), .8, .8)


def gate(k):
    for s in (-1, 1): gate_post(k, s)
    lintel(k)
    k.box((0, .02, 0), (2 * (GATE_HW - POST) - .1, .04, 1.4), "earth", 0, sides="Y")   # the trodden causeway


def gate_ruin(k):
    """A post stands to its second band, the other a stump; the lintel down at a slant from the standing post; one leaf flat on the causeway, the other gone; rubble."""
    gate_post(k, -1); gate_post(k, 1, broken=1.1)
    with k.under(at(-GATE_HW + POST, 3.0, 0) @ rot("Z", -28) @ at(GATE_HW - POST, -3.75, 0)): k.box((0, 3.75, 0), (2 * GATE_HW - .9, .3, .6), "iron", .02)
    with k.under(at(-1.8, .07, 1.5) @ rot("Y", 12) @ rot("X", -90)): leaf_body(k, bent=True)   # one leaf flat on the causeway
    r = random.Random(3)
    for i in range(near(k, 8, 4, 2)): c = (r.uniform(1, 3.8), .1, r.uniform(-.8, .8)); k.box(c, (r.uniform(.2, .5), .2, r.uniform(.2, .4)), "iron" if i % 2 else "concrete", .02, about(c, rot("Y", r.uniform(0, 90))))


def leaf_body(k, bent=False):
    """One leaf from its hinge (x 0) to the middle (x LEAF), 3.0 m high, 0.12 thick: a riveted frame, a diagonal brace and vertical slats on both faces (the window turns it)."""
    w = .12
    def P(x): return at(LEAF * .55, 0, 0) @ rot("Y", -16) @ at(-LEAF * .55, 0, 0) if bent and x > LEAF * .55 else Matrix.Identity(4)
    k.box((.06, LEAF_H / 2, 0), (.12, LEAF_H, w + .04), "iron", .01)   # the hinge stile
    for half in (0, 1):
        x0, x1 = (0.12, LEAF * .55) if half == 0 else (LEAF * .55, LEAF - .04); m = P(x1)
        with k.under(m):
            k.box(((x0 + x1) / 2, LEAF_H / 2, 0), (x1 - x0, LEAF_H - .1, w * .5), "iron", .01)   # the sheet
            for y in (.15, LEAF_H / 2, LEAF_H - .15): k.box(((x0 + x1) / 2, y, 0), (x1 - x0, .12, w + .04), "iron", .01)   # the rails
            if k.d < 2:
                n = max(1, round((x1 - x0) / .32))
                for i in range(n): x = x0 + (i + .5) * (x1 - x0) / n; k.box((x, LEAF_H / 2, 0), (.06, LEAF_H - .3, w + .02), "steel", .005)
            if k.d == 0: k.rivets([V((x, y, s * (w / 2 + .02))) for s in (-1, 1) for y in (.15, LEAF_H / 2, LEAF_H - .15) for x in k.line((x0, 0, 0), (x1, 0, 0), .35) for x in [x.x]], (0, 0, 1), .025)
    k.box((LEAF - .06, LEAF_H / 2, 0), (.12, LEAF_H, w + .04), "iron", .01, P(LEAF))   # the meeting stile
    if k.d < 2: k.bar((.2, .3, 0), (LEAF - .2, LEAF_H - .3, 0), .14, w + .06, "steel", .01, up=(0, 0, 1))   # the brace, from the hinge's foot up to the middle's head
    for y in (.5, 2.6): k.box((.3, y, 0), (.6, .1, w + .08), "iron", .01)   # the hinge straps
    if bent and k.d < 2:
        k.soot = .5; k.box((LEAF - .4, .35, 0), (.6, .5, w + .1), "iron", .01, at(LEAF - .4, .35, 0) @ rot("Z", 22) @ at(-LEAF + .4, -.35, 0)); k.soot = 0   # the lower corner crumpled


def gate_leaf(k): leaf_body(k)
def gate_leaf_bent(k): leaf_body(k, bent=True)


# ------------------------------------------------------------------------------------------------ cards (a short run of wall as the game lays it)

def _wall_run(k):
    """For the card: two cribs and their posts on the trodden ground, the fire step heaped inside (-Z), the raw ditch outside (+Z)."""
    for x in (-L, L):
        with k.under(at(x, 0, 0)): wall_crib(k)
    for x in (-2 * L, 0, 2 * L):
        with k.under(at(x, 0, 0)): wall_post(k)
    k.soot = .2
    for i in range(6): c = (-2.6 + i * 1.04, .55, -1.5); k.box(c, (1.1, 1.1, 1.4), "earth", 0, about(c, rot("Y", (i % 2) * 6)))   # the step
    k.soot = .45; k.box((0, -.02, 2.4), (6.2, .04, 1.6), "earth", 0, sides="Y"); k.soot = 0   # the ditch, dark raw earth
    for s in (-1, 1): c = (0, .06, 2.4 + s * 1.05); k.box(c, (6.2, .14, .45), "earth", 0, about(c, rot("X", s * 18)))


def _plated_wall_run(k):
    """For the card (v0.3.5): the wall run with its cribs plated, the step and the ditch as the plain wall's card."""
    for x in (-L, L):
        with k.under(at(x, 0, 0)): wall_crib_plated(k)
    for x in (-2 * L, 0, 2 * L):
        with k.under(at(x, 0, 0)): wall_post(k)
    k.soot = .2
    for i in range(6): c = (-2.6 + i * 1.04, .55, -1.5); k.box(c, (1.1, 1.1, 1.4), "earth", 0, about(c, rot("Y", (i % 2) * 6)))   # the step
    k.soot = .45; k.box((0, -.02, 2.4), (6.2, .04, 1.6), "earth", 0, sides="Y"); k.soot = 0   # the ditch, dark raw earth
    for s in (-1, 1): c = (0, .06, 2.4 + s * 1.05); k.box(c, (6.2, .14, .45), "earth", 0, about(c, rot("X", s * 18)))


def _gate_run(k):
    """For the card: the gate with its leaves half open (inward) and a crib either side."""
    gate(k)
    for s in (-1, 1):
        with k.under(at(s * (GATE_HW - POST + .02), HINGE[1], 0) @ rot("Y", 180 - 50 if s > 0 else 50)): leaf_body(k)   # half open, inward (-Z), as the window turns them
        with k.under(at(s * (GATE_HW + L), 0, 0)): wall_crib(k)


PLACES = {"wall_crib": (wall_crib, {"length": 2 * L, "state": 1}), "wall_crib_dented": (wall_crib_dented, {"length": 2 * L, "state": 2}),
          "wall_crib_breached": (wall_crib_breached, {"length": 2 * L, "state": 3}), "wall_post": (wall_post, None),
          "wall_crib_plated": (wall_crib_plated, {"length": 2 * L, "state": 1}), "wall_crib_plated_dented": (wall_crib_plated_dented, {"length": 2 * L, "state": 2}),
          "wall_crib_plated_breached": (wall_crib_plated_breached, {"length": 2 * L, "state": 3}),
          "gate": (gate, {"hingeAt": list(HINGE), "pieces": {"leaf": "gate_leaf", "bent": "gate_leaf_bent"},
                          "_": "v0.3.4 (v034-walls): two leaves turn about Y at hingeAt (x either side); the left runs along +X from its hinge, the right is turned half round; both swing inward (-Z) by PlaceView.Open (100 degrees)"}),
          "gate_ruin": (gate_ruin, None), "gate_leaf": (gate_leaf, None), "gate_leaf_bent": (gate_leaf_bent, None)}
bw.KINDS["gate"] = [gate, gate_ruin]; bw.KINDS["_wall_run"] = [_wall_run, None]; bw.KINDS["_gate_run"] = [_gate_run, None]; bw.KINDS["_plated_wall_run"] = [_plated_wall_run, None]
CARDS = {"building.wall": "_wall_run", "building.gate": "_gate_run", "building.plated_wall": "_plated_wall_run"}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    what = argv[0] if argv else "build"
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    if what == "build":
        import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
        names = [a for a in argv if a in PLACES] or list(PLACES)
        for n in names: f, info = PLACES[n]; kit.write(n, f, info)
        bad = ca.check_places(kit.PLACES, only=names)
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(1 if bad else 0)
    pics = opt("--pics") or os.path.join(kit.ROOT, "assets", "ui", "cards"); os.makedirs(pics, exist_ok=True)
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "card":
        cam = bw.card_stage(); mats = bw.bb.materials()
        for card, kind in CARDS.items(): bw.front34(cam, mats, kind, os.path.join(pics, card + ".png"), card=True)
    elif what == "render":
        cam = bw.stage(); mats = bw.bb.materials(); rnd = opt("--round", "1")
        for i, n in enumerate(("wall_crib", "wall_crib_dented", "wall_crib_breached", "wall_post")): bw.to_mesh(bw.kit_of(PLACES[n][0]), n, mats, (i * 4.0 - 6, 0, 0))
        bw.shoot(cam, os.path.join(pics, f"walls_r{rnd}_states.png"), (0, 1, 0), 25, 22, 17, (1800, 900))
        for o in [o for o in bpy.data.objects if o.name.startswith("wall_")]: bpy.data.objects.remove(o)
        for i, n in enumerate(("wall_crib_plated", "wall_crib_plated_dented", "wall_crib_plated_breached")): bw.to_mesh(bw.kit_of(PLACES[n][0]), n, mats, (i * 4.5 - 4.5, 0, 0))   # v0.3.5
        bw.shoot(cam, os.path.join(pics, f"walls_r{rnd}_plated.png"), (0, 1, 0), 25, 22, 15, (1800, 900))
        for o in [o for o in bpy.data.objects if o.name.startswith("wall_")]: bpy.data.objects.remove(o)
        for i, n in enumerate(("_gate_run", "gate_ruin")): bw.to_mesh(bw.kit_of(bw.KINDS[n][0] if n in bw.KINDS else PLACES[n][0]), n, mats, (i * 16.0 - 8, 0, 0))
        bw.shoot(cam, os.path.join(pics, f"gate_r{rnd}.png"), (0, 1.5, 0), 25, 20, 30, (1800, 900))
        for o in [o for o in bpy.data.objects if o.name in ("_gate_run", "gate_ruin")]: bpy.data.objects.remove(o)
        bw.to_mesh(bw.kit_of(_wall_run), "_wall_run", mats); bw.shoot(cam, os.path.join(pics, f"wallrun_r{rnd}.png"), (0, 1, 0), 35, 25, 11, (1400, 900))
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
