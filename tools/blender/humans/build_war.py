"""Build 5 (item 8): the war buildings as gothic military-industrial models, each with its own hand-made ruin (owner, 5 Dec 2026).

    blender -b --factory-startup --python tools/blender/humans/build_war.py -- build [kind ...] [--out DIR]
    blender -b --factory-startup --python tools/blender/humans/build_war.py -- render [kind ...] --pics DIR [--round N]
    blender -b --factory-startup --python tools/blender/humans/build_war.py -- kitshot|anchor|base --pics DIR [--round N]
    blender -b --factory-startup --python tools/blender/humans/build_war.py -- card [kind ...] [--pics DIR]

build   writes <kind>.place and <kind>_ruin.place (three levels each) into DIR (default: this repo's assets/places).
render  shape renders on grey ground: <kind>_r<N>_front34.png and <kind>_r<N>_stages.png (being built at 1/4, 1/2 and 3/4 with its scaffold, built, damaged, ruin).
kitshot the existing bastion hall and chimney from the game camera (round 1, first picture).
anchor  the style anchor, the ammunition works: game camera, front three-quarter, dusk, and beside the box it replaces.
base    every building laid out together, seen from the game camera.
card    v0.1.1 (A4): each building's card picture, building.<kind>.png (768 px) into DIR (default this repo's assets/ui/cards): front34 on a
        clear background in plain even light, no man beside it. tools/icons/make_icons.py puts them on the icon sheet as card.building.<kind>.

One function per war.json kind, named exactly as the kind, so PlacesPart finds <kind>.place with no lookup. Sizes come from
data/battle/war.json (halfWide, halfDeep, height); the walls stay inside the footprint, only thin parts (chimneys, masts, horns,
pole arms) rise above or reach out. Front is +Z, yaw 0. Budgets live in tools/blender/check_assets.py (PLACE_CLASS) and are
checked here as each file is written. Nothing here holds game numbers.

Style (plan X 8.1): pointed arches in a few mould sizes, stepped buttresses on the bay joints with solid pinnacles and an iron tip,
tall narrow amber windows, iron straps, sloped riveted plate roofs, chimneys in ranks, lamps in niches, one orange panel at
shoulder height, a white band over the door, no emblem. Never crosses, saints, rose windows, gargoyles, skulls, wings, eagles,
lettering or turrets: men defend the buildings.
"""
import json, math, os, random, sys
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import kit  # noqa: E402
from kit import Kit, V, at, rot, SPIN, SWING, SLIDE, STACK  # noqa: E402
import build_bastion as bb  # noqa: E402  (the bastion kit: door, materials, scaffold, rubble, picture helpers)
import check_assets as ca  # noqa: E402  (the budgets, one table for both)

I = Matrix.Identity(4)
WAR = json.load(open(os.path.join(kit.ROOT, "data", "battle", "war.json"), encoding="utf-8"))
SIZE = {b["name"]: (float(b["halfWide"]), float(b["halfDeep"]), float(b["height"])) for b in WAR["buildings"]}
KINDS = {}   # name -> [build, ruin]


def build(name):
    def wrap(f): KINDS.setdefault(name, [None, None])[0] = f; return f
    return wrap


def ruin(name):
    def wrap(f): KINDS.setdefault(name, [None, None])[1] = f; return f
    return wrap


def near(k, *v):
    """Pick by level: near, middle, far."""
    return v[min(k.d, len(v) - 1)]


# ------------------------------------------------------------------------------------------------ parts

def pad(k, hw, hd, y=.3):
    """The poured floor it stands on, a hand inside the footprint."""
    k.box((0, y / 2 - .05, 0), (2 * hw - .1, y + .1, 2 * hd - .1), "concrete", .04, sides="xXYzZ")


def sides(HW, HD, z0=0.0):
    """Front, right, back, left walls: (name, frame with z out of the wall, half length)."""
    return [("front", at(0, 0, z0 + HD), HW), ("right", at(HW, 0, z0) @ rot("Y", 90), HD), ("back", at(0, 0, z0 - HD) @ rot("Y", 180), HW), ("left", at(-HW, 0, z0) @ rot("Y", -90), HD)]


def lancets(L, y0, y1, bay=5.0, w=1.0, skip=()):
    """One tall narrow window in every bay of a wall 2L long, from y0 to y1."""
    n = max(1, round(2 * L / bay)); b = 2 * L / n; hh = y1 - y0
    return [(-L + b * (i + .5), min(w, b * .3), y0 + .35 * hh, y0 + .70 * hh, y0 + .87 * hh) for i in range(n) if i not in skip]


def joints(L, bay=5.0):
    n = max(1, round(2 * L / bay)); return [-L + 2 * L / n * j for j in range(n + 1)]


def wall(k, f, L, y0, y1, arches, layer="concrete", back="glow", depth=.32, x0=None):
    """A flat wall in frame f with pointed openings; back None leaves them open, a list gives one per arch (left to right).
    The far level keeps flat panes."""
    x0 = -L if x0 is None else x0; arches = sorted(arches)
    if k.d == 2:
        with k.under(f):
            k.face([(x0, y0, 0), (L, y0, 0), (L, y1, 0), (x0, y1, 0)], layer)
            for i, (cx, w, sill, spring, apex) in enumerate(arches):
                b = back[i] if isinstance(back, (list, tuple)) else back; k.face([(cx - w / 2, sill, .03), (cx + w / 2, sill, .03), (cx + w / 2, (spring + apex) / 2, .03), (cx - w / 2, (spring + apex) / 2, .03)], b or "iron", split=False)
        return
    k.arch_wall(f, x0, L, y0, y1, arches, layer, depth, reveal="concrete", back=back, rim="iron", rim_w=.10, rim_out=.05)


def pinnacle(k, x, y, z, s=.5):
    """Solid concrete with an iron tip (GAME_BIBLE 8.12 row 4)."""
    k.box((x, y + s * .6, z), (s, s * 1.2, s), "concrete", .03, sides="xXYzZ")
    if k.d < 2: k.lathe([(s * .40, 0), (s * .09, s * 1.5), (0, s * 1.75)], (x, y + s * 1.2, z), (0, 1, 0), "iron", 6)


def pier(k, f, x, h, w=.6, d=.8, y0=0.0, tip=True):
    """A stepped buttress on a bay joint: two stages, an iron weathering, a strap, a pinnacle."""
    with k.under(f):
        a = y0 + (h - y0) * .55; k.box((x, (y0 + a) / 2, d / 2), (w, a - y0, d), "concrete", .04, sides="xXYZ")
        if k.d == 2: k.box((x, (a + h) / 2, d * .3), (w * .85, h - a, d * .6), "concrete", 0, sides="xXYZ"); return
        k.face([(x - w / 2 - .02, a, d + .02), (x + w / 2 + .02, a, d + .02), (x + w / 2 + .02, a + .3, d * .6), (x - w / 2 - .02, a + .3, d * .6)], "iron")
        k.box((x, (a + .3 + h) / 2, d * .3), (w * .85, h - a - .3, d * .6), "concrete", .03, sides="xXYZ"); k.box((x, h + .04, d * .3), (w * .95, .08, d * .66), "iron", .01)
        if k.d == 0: yb = y0 + (a - y0) * .5; k.box((x, yb, d / 2), (w + .05, .16, d + .05), "iron", .01, sides="xXyYZ"); k.rivets(k.line((x - w / 2, yb, d + .03), (x + w / 2, yb, d + .03), .22), (0, 0, 1), .03)
        if tip: pinnacle(k, x, h + .08, d * .3, w * .7)


def shell(k, HW, HD, h, y0=.3, z0=0.0, bay=5.0, given=None, backs=None, piers="long", layer="concrete", pw=.6, pd=.8, tips=True):
    """Four walls of a hall. given: {side: arches} replaces a side's windows, backs: {side: back} their backs; piers 'long'
    (front and back bay joints, and the corners) or 'all' or ''; tips: {side: False} drops the pinnacles on a side."""
    given = given or {}; backs = backs or {}
    for nm, f, L in sides(HW, HD, z0):
        arches = given[nm] if nm in given else lancets(L, y0, h, bay)
        wall(k, f, L, y0, h, arches, layer, backs.get(nm, "glow")); tip = tips if isinstance(tips, bool) else tips.get(nm, True)
        if piers == "all" or (piers == "long" and nm in ("front", "back")):
            for x in joints(L, bay): pier(k, f, x, h * .92, pw, pd, tip=tip)
        elif piers == "long":
            for x in (-L, L): pier(k, f, x, h * .92, pw, pd, tip=tip)


def inner(k, HW, HD, y0, h, z0=0.0, which=("back", "left", "right"), layer="concrete"):
    """Inside faces of the walls, for halls one can see into (not on the far level)."""
    if k.d == 2: return
    for nm, f, L in sides(HW, HD, z0):
        if nm in which:
            with k.under(f): k.face([(L, y0, -.32), (-L, y0, -.32), (-L, h, -.32), (L, h, -.32)], layer)


def roof(k, HW, HD, ey, ry, z0=0.0, o=.35, layer="plate", finials=True, strap=2.5, gable_layer="concrete"):
    """A steep riveted plate roof, ridge along X, overhanging eaves, gable ends in concrete with coping and a pinnacle."""
    s = (ry - ey) / HD; e = ey - o * s; X, Z = HW + o, HD + o
    k.face([(-X, e, z0 + Z), (X, e, z0 + Z), (X, ry, z0), (-X, ry, z0)], layer)
    k.face([(X, e, z0 - Z), (-X, e, z0 - Z), (-X, ry, z0), (X, ry, z0)], layer)
    for sx in (-1, 1):
        t = [(sx * HW, ey, z0 + HD), (sx * HW, ey, z0 - HD), (sx * HW, ry, z0)]; k.face(t if sx > 0 else t[::-1], gable_layer)
        if k.d < 2:
            for sz in (-1, 1): k.bar((sx * (HW + .02), e + .1, z0 + sz * Z), (sx * (HW + .02), ry + .12, z0), .34, .3, gable_layer, up=(1, 0, 0))
        if finials: pinnacle(k, sx * HW, ry + .05, z0, .55)
    if k.d < 2:
        k.bar((-X, ry + .06, z0), (X, ry + .06, z0), .24, .16, "iron")
        for sz in (-1, 1): k.bar((-X, e - .05, z0 + sz * Z), (X, e - .05, z0 + sz * Z), .16, .14, "iron")
    if k.d == 0:
        n = max(1, round(2 * X / strap))
        for i in range(1, n):
            x = -X + 2 * X * i / n
            for sz in (-1, 1): k.bar((x, e + .05, z0 + sz * Z), (x, ry + .05, z0), .09, .06, "iron")


def roof_y(HD, ey, ry, z, z0=0.0):
    return ey + (ry - ey) * (1 - abs(z - z0) / HD)


def chimney(k, x, z, y0, top, r=.5):
    """A brick stack on a square foot with iron bands, sooty crown, and its smoke."""
    b = r * 2.5; k.box((x, y0 + .5, z), (b, 1.0, b), "brick", .03, sides="xXYzZ"); k.soot = .35
    k.lathe([(r * 1.08, 0), (r, top - y0 - 1.55)], (x, y0 + 1.0, z), (0, 1, 0), "brick", 10)
    k.soot = .9; k.lathe([(r, 0), (r * 1.3, .15), (r * 1.3, .5), (r * .9, .55), (r * .82, .2)], (x, top - .55, z), (0, 1, 0), "brick", 10)
    if k.d < 2:
        y = y0 + 2.2
        while y < top - 1.2: k.cyl((x, y, z), (x, y + .12, z), r * 1.07, "iron", 10); y += 2.4
    k.soot = 0; k.smoke((x, top + .2, z), r * 1.1, 1.0)


def door(k, f, x, w, h, y0=.3, layer="plate"):
    bb.door(k, f @ at(x, y0, 0), w, h, layer)


def band(k, f, x, y, w, h=.32):
    """The white number band over a door (no number until the colony's emblem is chosen)."""
    with k.under(f): k.box((x, y, .05), (w, h, .1), "bone", .01, sides="xXyYZ")


def valve(k, f, x, y=1.5):
    """One orange panel at shoulder height: the fire valve."""
    with k.under(f):
        k.box((x, y, .05), (.46, .56, .1), "orange", .01, sides="xXyYZ")
        if k.d == 0: k.cyl((x, y, .1), (x, y, .16), .14, "iron", 8)


def crate(k, x, y, z, s=1.0, yaw=0.0, layer="timber"):
    m = at(x, y, z) @ rot("Y", yaw); k.box((0, .35 * s, 0), (1.0 * s, .7 * s, .8 * s), layer, .02, m)
    if k.d < 2:
        for t in (-.3, .3): k.box((t * s, .35 * s, 0), (.08 * s, .72 * s, .82 * s), "iron", 0, m, sides="xXYzZ")


def crates(k, x0, z0, nx, nz, layers=2, s=1.0, yaw=0.0):
    """Goods that fill with what the place holds (a STACK part)."""
    k.moving(STACK); n = nx * nz * layers; i = 0
    for ly in range(layers):
        for iz in range(nz):
            for ix in range(nx): k.step = (i + .5) / n; crate(k, x0 + ix * 1.1 * s, ly * .72 * s, z0 + iz * .9 * s, s, yaw + (i * 37 % 9 - 4)); i += 1
    k.still()


def rockets(k, x, z, n=8, rows=2, yaw=0.0, length=2.4, stack=True):
    """Rockets on an iron rack: a grey tube, orange nose, fins. Racked lying down along local X, so they show from above."""
    with k.under(at(x, 0, z) @ rot("Y", yaw)):
        wz = n * .26 / 2 + .1; top = .3 + rows * .32
        for sx in (-1, 1):
            for sz in (-1, 1): k.bar((sx * length * .32, 0, sz * wz), (sx * length * .32, top, sz * wz), .07, .07, "iron")
            for y in range(rows): k.box((sx * length * .32, .26 + y * .32, 0), (.1, .05, 2 * wz), "iron", 0)
        if stack: k.moving(STACK)
        t = 0
        for y in range(rows):
            for i in range(n):
                k.step = (t + .5) / (n * rows); t += 1; c = V((0, .36 + y * .32, (i - (n - 1) / 2) * .26))
                if k.d == 2:
                    if i == 0: k.box((0, .36 + y * .32, 0), (length, .2, n * .26), "steel", 0)
                    continue
                k.cyl(c - V((length / 2, 0, 0)), c + V((length / 2 - .35, 0, 0)), .1, "steel", near(k, 8, 6, 5))
                k.lathe([(.1, 0), (.08, .2), (0, .35)], c + V((length / 2 - .35, 0, 0)), (1, 0, 0), "orange", near(k, 8, 6, 5))
                if k.d == 0:
                    for a in (0, 90): k.box((0, 0, 0), (.3, .02, .3), "iron", 0, at(c.x - length / 2 + .15, c.y, c.z) @ rot("X", a + 45))
        if stack: k.still()


def bags(k, x0, x1, z, rows=2, yaw=0.0, x=0.0, zz=0.0):
    """A low wall of sandbags."""
    with k.under(at(x, 0, zz) @ rot("Y", yaw)):
        n = max(1, round((x1 - x0) / .6))
        for j in range(rows):
            for i in range(n - j % 2): k.box((x0 + (i + .5 + .5 * (j % 2)) * (x1 - x0) / n, .15 + j * .28, z), (.62, .3, .42), "burlap", near(k, .06, 0, 0))


def legs_tank(k, x, z, y, r=.9, h=1.6):
    """A water tank on four iron legs."""
    for sx in (-1, 1):
        for sz in (-1, 1): k.bar((x + sx * r * .7, 0, z + sz * r * .7), (x + sx * r * .6, y, z + sz * r * .6), .12, .12, "iron")
    if k.d < 2: k.bar((x - r * .7, y * .5, z - r * .7), (x + r * .7, y * .5, z + r * .7), .06, .06, "iron"); k.bar((x + r * .7, y * .5, z - r * .7), (x - r * .7, y * .5, z + r * .7), .06, .06, "iron")
    k.cyl((x, y, z), (x, y + h, z), r, "rust", near(k, 14, 10, 6), bevel=.03); k.lathe([(r, 0), (r * .2, .4), (0, .45)], (x, y + h, z), (0, 1, 0), "plate", near(k, 14, 10, 6))


def lattice(k, x, z, h, b0, b1, layer="iron", braces=None):
    """A square iron lattice mast tapering from b0 to b1 across."""
    P = lambda sx, sz, y: V((x + sx * (b0 + (b1 - b0) * y / h) / 2, y, z + sz * (b0 + (b1 - b0) * y / h) / 2)); c = ((-1, -1), (1, -1), (1, 1), (-1, 1))
    for sx, sz in c: k.bar(P(sx, sz, 0), P(sx, sz, h), .12, .12, layer)
    if k.d == 2: return
    n = braces or max(2, round(h / 1.6))
    for i in range(n):
        y0, y1 = h * i / n, h * (i + 1) / n
        for j in range(4):
            (ax, az), (bx, bz) = c[j], c[(j + 1) % 4]; k.bar(P(ax, az, y0), P(bx, bz, y1), .05, .05, layer)
            if k.d == 0: k.bar(P(ax, az, y1), P(bx, bz, y1), .05, .05, layer)


def gabled(k, x, z, w, d, eh, rh, yaw=0.0, wins=True, layer="concrete", rl="plate", y0=.0):
    """A small gothic house (hut, winding house, ward end): walls, lancets, steep roof."""
    with k.under(at(x, 0, z) @ rot("Y", yaw)):
        HW, HD = w / 2, d / 2
        for nm, f, L in sides(HW, HD):
            wall(k, f, L, y0, eh, lancets(L, y0, eh, 2.6, .55) if wins and L > 1.1 else [], layer)
        roof(k, HW, HD, eh, rh, o=.25, layer=rl, finials=False, strap=1.6)


# ------------------------------------------------------------------------------------------------ ruins

def rpad(k, hw, hd, y=.25):
    k.soot = .75; pad(k, hw, hd, y)


def stumps(k, r, f, x0, x1, hmax, t=.4, gaps=.25, y0=.25, layer="concrete"):
    """What is left of a wall from x0 to x1: broken lengths of uneven height, some with a tilted chunk still on top."""
    with k.under(f):
        x = x0
        while x < x1 - .15:
            seg = min(r.uniform(.7, 1.9) if k.d < 2 else r.uniform(2.2, 3.6), x1 - x)
            if r.random() > gaps:
                h = y0 + (hmax - y0) * r.random() ** 1.5; k.box((x + seg / 2, h / 2, -t / 2), (seg - .04, h, t), layer, .05, sides="xXYzZ")
                if k.d < 2 and r.random() < .45: k.box((0, 0, 0), (seg * .5, .28, t * .9), layer, .03, at(x + seg * r.uniform(.3, .7), h + .08, -t / 2) @ rot("Z", r.uniform(-28, 28)))
            x += seg


def walls_down(k, r, HW, HD, hmax, z0=0.0, keep=None, t=.4):
    """Stumps on all four sides; keep: {side: [(x0, x1)]} gaps left for what still stands."""
    keep = keep or {}
    for nm, f, L in sides(HW, HD, z0):
        x = -L
        for a, b in sorted(keep.get(nm, [])): stumps(k, r, f, x, a, hmax, t); x = b
        stumps(k, r, f, x, L, hmax, t)


def pier_stumps(k, r, HW, HD, h, z0=0.0, bay=5.0, w=.6, d=.8):
    for nm, f, L in sides(HW, HD, z0):
        if nm not in ("front", "back"): continue
        for x in joints(L, bay):
            if r.random() < .75:
                with k.under(f): hh = r.uniform(.6, h); k.box((x, hh / 2, d / 2), (w, hh, d), "concrete", .04, sides="xXYZ")


def arch_left(k, f, x, w, h, t=.45, keep=1.0, y0=.25):
    """A pointed arch still standing in a fallen wall (keep < 1: one side has broken off)."""
    with k.under(f):
        spring = y0 + (h - y0) * .62; o = k.lancet(x, w, y0, spring, h, near(k, 7, 3, 2)); top = o[1:-1]; n = max(2, int(len(top) * keep))
        for s, foot in ((-1, o[0]), (1, o[-1])):
            if s > 0 and keep < 1: k.box((foot.x + t / 2, (y0 + spring * .45) / 2, -t / 2), (t, spring * .45 - y0, t), "concrete", .04); continue
            k.box((foot.x + s * t / 2, (y0 + spring) / 2, -t / 2), (t, spring - y0, t), "concrete", .04)
        for a, b in zip(top[:n - 1], top[1:n]):
            side = V((-1 if a.x < x else 1, 0, 0)) * t / 2; k.bar(a + side + V((0, 0, -t / 2)), b + side + V((0, 0, -t / 2)), t, t, "concrete", up=(0, 0, 1))


def heap(k, r, x, z, rad, h, n=None, layers=("concrete", "concrete", "brick", "plate")):
    """A mound of broken stuff with lumps on it."""
    k.lathe([(rad, 0), (rad * .72, h * .45), (rad * .3, h * .9), (0, h)], (x, -.02, z), (0, 1, 0), "lumps", near(k, 10, 7, 5))
    for i in range(n if n is not None else near(k, 9, 4, 0)):
        a = r.uniform(0, 6.28); d = r.uniform(0, rad * .85); s = r.uniform(.25, .7); y = h * (1 - d / rad) * .75
        k.box((0, 0, 0), (s * r.uniform(1, 1.8), s * .5, s), r.choice(layers), .03, at(x + d * math.cos(a), y + s * .12, z + d * math.sin(a)) @ rot("Y", r.uniform(0, 360)) @ rot("X", r.uniform(-35, 35)))


def scatter(k, r, hw, hd, n, layers=("concrete", "plate", "brick"), smax=.8, cx=0.0, cz=0.0):
    for i in range(n if k.d == 0 else n // 3 if k.d == 1 else 0):
        s = r.uniform(.2, smax); k.box((0, 0, 0), (s * r.uniform(1, 2.2), s * .45, s), r.choice(layers), .02, at(cx + r.uniform(-hw, hw) * .9, s * .2, cz + r.uniform(-hd, hd) * .9) @ rot("Y", r.uniform(0, 360)) @ rot("X", r.uniform(-20, 20)))


def irons(k, r, hw, hd, n, cx=0.0, cz=0.0):
    """Bent iron: straps and rods sticking up out of the wreck."""
    for i in range(n if k.d < 2 else 0):
        p = V((cx + r.uniform(-hw, hw) * .8, .1, cz + r.uniform(-hd, hd) * .8)); q = p + V((r.uniform(-1.2, 1.2), r.uniform(.4, 1.5), r.uniform(-1.2, 1.2)))
        q.x = max(cx - hw * .95, min(cx + hw * .95, q.x)); q.z = max(cz - hd * .95, min(cz + hd * .95, q.z)); k.bar(p, q, .07, .07, "iron")
        e = q + V((r.uniform(-.8, .8), -r.uniform(.1, q.y - .1), r.uniform(-.8, .8))); e.x = max(cx - hw * .95, min(cx + hw * .95, e.x)); e.z = max(cz - hd * .95, min(cz + hd * .95, e.z)); k.bar(q, e, .07, .07, "iron")


def slab(k, x, y, z, w, d, t=.1, tx=0.0, tz=0.0, yaw=0.0, layer="plate"):
    """A fallen roof plate or floor slab, tilted."""
    k.box((0, 0, 0), (w, t, d), layer, .01, at(x, y, z) @ rot("Y", yaw) @ rot("X", tx) @ rot("Z", tz))


def stump_chimney(k, r, x, z, h, rad=.5, y0=.25):
    k.box((x, y0 + .4, z), (rad * 2.5, .8, rad * 2.5), "brick", .03, sides="xXYzZ"); k.soot = .95
    k.lathe([(rad * 1.08, 0), (rad * 1.02, h - .8), (rad * .8, h - .8)], (x, y0 + .8, z), (0, 1, 0), "brick", near(k, 10, 7, 5)); k.soot = .75
    if k.d < 2:
        for i in range(3): a = r.uniform(0, 6.28); k.box((0, 0, 0), (.5, .3, .35), "brick", .02, at(x + rad * .8 * math.cos(a), y0 + h - .1, z + rad * .8 * math.sin(a)) @ rot("Y", r.uniform(0, 90)) @ rot("Z", r.uniform(-30, 30)))


def fallen_chimney(k, r, x, z, length, yaw, rad=.5):
    """A stack that came down whole and broke in three on the ground."""
    d = V((math.cos(math.radians(yaw)), 0, math.sin(math.radians(yaw)))); p = V((x, rad, z)); k.soot = .8
    for i in range(3):
        seg = length / 3 - .4; a = p + d * (i * length / 3); b = a + d * seg; k.lathe([(rad, 0), (rad * .96, seg)], a + V((0, .03 * i, 0)), b - a, "brick", near(k, 10, 7, 5))
        if k.d < 2: k.cyl(a + d * seg * .4, a + d * (seg * .4 + .12), rad * 1.06, "iron", 8)
        d = (Matrix.Rotation(math.radians(r.uniform(-14, 14)), 3, "Y") @ d).normalized()
    k.soot = .75


# ------------------------------------------------------------------------------------------------ the buildings (plan X 8.6 order)

@build("ammo_works")
def ammo_works(k):
    """The style anchor. A hall of three bays: shells go out of the pointed loading door in front, coal and powder come in at
    the hopper on the right end; two chimneys in rank; a louvred lantern on the ridge lets the fumes out."""
    hw, hd, h = SIZE["ammo_works"]; HW, HD, eh, ry = hw - .9, hd - .9, 4.4, h - .65; b = 2 * HW / 3
    pad(k, hw, hd); win = lambda c: (c, 1.0, 1.6, 3.15, 3.95)
    shell(k, HW, HD, eh, given={"front": [win(-b), (0, 2.8, .3, 2.0, 3.9), win(b)]}, backs={"front": ["glow", "plate", "glow"]})
    roof(k, HW, HD, eh, ry)
    k.box((0, ry + .25, 0), (8.0, .6, 1.0), "sheet", .02, sides="xXYzZ"); k.box((0, ry + .6, 0), (8.4, .1, 1.4), "plate", .01)
    if k.d == 0:
        for sz in (-1, 1):
            for i in range(14): k.box((-3.75 + i * .577, ry + .25, sz * .52), (.06, .45, .05), "iron")
    for x in (-3.4, 3.4): z = -2.9; chimney(k, x, z, roof_y(HD, eh, ry, z) - .6, 11.6, .5)
    f = at(0, 0, HD); band(k, f, 0, 4.18, 3.4); valve(k, f, 2.0)
    for s in (-1, 1): k.lamp((s * 1.95, 3.05, HD + .22), .8); k.bar((s * 1.95, 3.0, HD), (s * 1.95, 3.0, HD + .22), .07, .07, "iron")
    crates(k, -6.0, HD + .45, 3, 1, 2); bags(k, 3.0, 6.4, HD + .5, 3)
    # the hopper and its chute on the right end, on iron legs
    x0 = HW + .45
    for sz in (-1, 1): k.bar((x0, 0, -1.5 + sz * .55), (x0, 2.6, -1.5 + sz * .55), .1, .1, "iron")
    k.box((x0, 3.1, -1.5), (.8, 1.0, 1.4), "iron", .03); k.lathe([(.55, 0), (.2, .55)], (x0, 2.6, -1.5), (0, -1, 0), "iron", 4)
    k.bar((x0, 3.7, -1.5), (HW - .1, 3.9, -1.5), .5, .3, "rust")


@ruin("ammo_works")
def ammo_works_ruin(k):
    """Its own ruin: the loading door's arch still standing in the front wall, one stack still up and one lying across the
    floor, the roof down in plates, burst crates in front."""
    hw, hd, h = SIZE["ammo_works"]; HW, HD = hw - .9, hd - .9; r = random.Random(11); rpad(k, hw, hd)
    walls_down(k, r, HW, HD, 1.5, keep={"front": [(-1.9, 1.9)]}); arch_left(k, at(0, 0, HD), 0, 2.8, 3.9, .5)
    pier_stumps(k, r, HW, HD, 3.0, bay=5.0)
    stump_chimney(k, r, -3.4, -2.9, 3.8); fallen_chimney(k, r, 2.6, -3.8, 7.2, 172)
    heap(k, r, -2.4, .4, 2.6, 1.3); heap(k, r, 3.6, 1.4, 2.0, 1.0)
    slab(k, -4.2, .7, -1.2, 3.6, 2.6, .08, 16, 0, 8); slab(k, 1.0, .55, 2.0, 4.0, 2.4, .08, -12, 5, -6); slab(k, 4.6, .4, -2.0, 2.8, 2.2, .08, 9, -7, 20, "sheet")
    for i in range(5): crate(k, -6 + i * .9 + r.uniform(-.2, .2), 0, HD + .3 + r.uniform(-.2, .3), .9, r.uniform(-40, 40), "timber")
    irons(k, r, HW, HD, 6); scatter(k, r, HW, HD, 18)


HULL = [(-5.0, 0), (5.0, 0), (8.8, 4.0), (8.2, 10.5), (4.6, 14.2), (-4.6, 14.2), (-8.2, 10.5), (-8.8, 4.0)]
RINGS = [(-22.4, .9, .9), (-21.0, 1, 1), (15.5, 1, 1), (20.5, .74, .8)]


def hull_point(j, z, sx, sy): x, y = HULL[j % 8]; return V((x * sx, y * sy, z))


def flank(side):
    """A frame on the ship's flank face (x along the hull, y up the face, z out): right side +1, left -1."""
    a, b = V((8.8 * side, 4.0, 0)), V((8.2 * side, 10.5, 0)); up = (b - a).normalized(); n = V((up.y * side, -up.x * side, 0)); t = up.cross(n)
    return a, up, n, t


@build("ship")
def ship(k):
    """The headquarters (GAME_BIBLE, the headquarters): a blunt eight-sided iron hull lying in the ring it burned, four great
    plates let down round it, black outside and white inside, one tall lit arch at the front, rows of drawers with a lamp on
    each that is full, the warming room leaning on the left flank, the board, the hoist with its orange block, the mast."""
    for (za, ax, ay), (zb, bx, by) in zip(RINGS, RINGS[1:]):
        for j in range(8): k.face([hull_point(j, za, ax, ay), hull_point(j + 1, za, ax, ay), hull_point(j + 1, zb, bx, by), hull_point(j, zb, bx, by)], "plate")
    z, ax, ay = RINGS[-1]; k.face([hull_point(j, z, ax, ay) for j in range(8)], "plate"); z, ax, ay = RINGS[0]; k.face([hull_point(j, z, ax, ay) for j in range(8)][::-1], "plate")
    if k.d < 2:
        for zz in [-21.0 + 4.0 * i for i in range(10)]:
            for j in range(8): k.bar(hull_point(j, zz, 1.004, 1.004), hull_point(j + 1, zz, 1.004, 1.004), .34, .14, "iron", up=(0, 0, 1))
        for j in range(8): k.bar(hull_point(j, -21.0, 1.006, 1.006), hull_point(j, 15.5, 1.006, 1.006), .3, .14, "iron", up=(0, 0, 1))
    if k.d == 0:
        for zz in [-21.0 + 4.0 * i for i in range(10)]:
            for j in range(8):
                p, q = hull_point(j, zz, 1.01, 1.01), hull_point(j + 1, zz, 1.01, 1.01); n = V((p.y - q.y, q.x - p.x, 0)).normalized(); n = n if n.dot(V(((p.x + q.x) / 2, (p.y + q.y) / 2 - 7, 0))) > 0 else -n
                k.rivets([p.lerp(q, t) + n * .07 for t in (.2, .4, .6, .8)], n, .1)
    # the front: one tall pointed arch, lit and pale inside, a ramp as wide as a cart, the white band, the hoist
    zf = RINGS[-1][0] + .02; o = k.lancet(0, 3.6, 0, 5.4, 8.6, near(k, 9, 4, 2)); k.face([p + V((0, 0, zf)) for p in o][::-1], "glow", split=False)
    if k.d < 2: k.arch_rim([p + V((0, 0, zf)) for p in o], .45, .2, "iron")
    k.light((0, 3.5, zf + 1.5), 1.2, 9, .2); k.box((0, 0, 0), (3.8, .25, 2.8), "plate", .02, at(0, .3, zf + 1.35) @ rot("X", 11))
    k.box((0, 9.4, zf + .04), (5.4, .75, .1), "bone", .01)
    k.bar((-1.6, 10.9, zf - 1.5), (-1.6, 10.9, zf + 3.1), .32, .4, "iron"); k.bar((-1.6, 9.0, zf), (-1.6, 10.7, zf + 1.7), .18, .18, "iron")
    k.chain((-1.6, 10.8, zf + 2.9), (-1.6, 7.6, zf + 2.95), .02, .2); k.box((-1.6, 7.3, zf + 2.95), (.55, .65, .45), "orange", .03)
    for s in (-1, 1): k.lamp((s * 2.55, 4.4, zf + .3), 1.2)
    # the board: a black iron wall of white tags beside the door
    k.box((6.0, 1.35, zf + 1.4), (2.8, 2.4, .16), "iron", .03)
    for sz in (-1, 1): k.bar((6.0 + sz * 1.3, 0, zf + 1.4), (6.0 + sz * 1.3, 2.6, zf + 1.4), .14, .14, "iron")
    if k.d == 0:
        for i in range(7):
            for j in range(5): k.box((4.95 + i * .35, .5 + j * .4, zf + 1.5), (.18, .26, .03), "bone", 0)
    # engines it landed on, now cold, at the back
    k.soot = .9
    for x, y in ((0, 5.2), (-4.4, 4.4), (4.4, 4.4)): k.lathe([(1.0, 0), (1.25, .5), (1.45, 1.2)], (x, y, RINGS[0][0]), (0, 0, -1), "steel", near(k, 16, 10, 6))
    k.soot = 0
    # the four plates let down
    for sx in (-1, 1):
        for c in (10.0, -12.0):
            g, t = V((13.2 * sx, 0, c)), V((8.55 * sx, 9.2, c)); k.bar(g, t, .35, 8.0, "iron", up=(0, 0, 1)); xdir = V((-9.2 * sx, -4.65, 0)).normalized() * .19
            q = [g + V((0, 0, -3.9)), g + V((0, 0, 3.9)), t + V((0, 0, 3.9)), t + V((0, 0, -3.9))]; q = [p + xdir for p in q]; k.face(q if sx > 0 else q[::-1], "bone")
            k.box((13.0 * sx, .35, c), (1.3, .7, 8.4), "concrete", .04, sides="xXYzZ")
            if k.d == 0: k.rivets([g.lerp(t, a) + V((0, 0, zz)) + (-xdir).normalized() * .2 for a in (.15, .5, .85) for zz in (-3.2, 0, 3.2)], -xdir, .16)
    # the drawers: rows of small square doors up both flanks, a lamp on each that is full
    rnd = random.Random(4)
    for side in (1, -1):
        a, up, n, t = flank(side); zs = [z for z in [-20.2 + 1.25 * i for i in range(30)] if not (5.6 < z < 14.4 or -16.4 < z < -7.6) and not (side < 0 and -4.6 < z < 2.6)]
        if k.d == 2:
            for row in (.25, .55, .85): p = a + up * 6.5 * row + n * .05; k.face([p + V((0, -.35, zs[0])), p + V((0, -.35, zs[-1])), p + V((0, .35, zs[-1])), p + V((0, .35, zs[0]))][::side], "glow" if row < .5 else "iron", split=False)
            continue
        m3 = Matrix((t, up, n)).transposed()
        for row in (.14, .33, .52, .71, .9):
            for z in zs:
                m = m3.to_4x4(); m.translation = a + up * 6.5 * row + V((0, 0, z)); k.box((0, 0, .04), (.72, .72, .08), "plate", .012, m, sides="xXyYZ")
                if rnd.random() < .62:
                    with k.under(m): k.face([(.18, .18, .09), (.32, .18, .09), (.32, .32, .09), (.18, .32, .09)][::1], "glow", split=False)
    # the warming room: a low iron shed leaning on the left flank, two short stacks and a steam vent
    k.box((-10.6, 1.4, -1.0), (3.6, 2.8, 6.8), "sheet", .03, sides="xXYzZ"); k.face([(-12.5, 2.75, 2.6), (-8.6, 4.2, 2.6), (-8.6, 4.2, -4.6), (-12.5, 2.75, -4.6)], "plate")
    for z in (-3.2, 1.0): chimney(k, -11.0, z, 2.8, 6.4, .32)
    k.cyl((-9.8, 3.2, -1.1), (-9.8, 4.6, -1.1), .2, "brass", 8); k.smoke((-9.8, 4.8, -1.1), .5, .7)
    # the mast, with stay-wires to the four plates
    k.lathe([(.32, 0), (.12, 12.0)], (0, 14.2, -3.0), (0, 1, 0), "iron", near(k, 8, 6, 5)); k.bar((-1.4, 24.0, -3.0), (1.4, 24.0, -3.0), .12, .12, "iron")
    if k.d < 2:
        for sx in (-1, 1):
            for c in (10.0, -12.0): k.bar((0, 25.6, -3.0), (9.0 * sx, 9.0, c), .04, .04, "iron")
    k.light((0, 26.2, -3.0), .6, 3, 1.0)


@ruin("ship")
def ship_ruin(k):
    """Its own ruin: the hull burst open down to its ribs, white lining showing, the front arch still standing alone, two
    plates fallen flat white side up, one still leaning, the mast across the ground, the engine bells tipped."""
    r = random.Random(21)
    zs = [-21.0 + 2.0 * i for i in range(19)]; tops = [r.uniform(3.2, 8.5) for _ in zs]
    for side in (1, -1):
        for i in range(len(zs) - 1):
            za, zb = zs[i], zs[i + 1]; ya, yb = tops[i], tops[i + 1]
            pa = lambda z, y: V((side * (8.8 - .6 * max(0, y - 4) / 6.5) if y > 4 else side * (5.0 + 3.8 * y / 4), y, z))
            q = [pa(za, 0), pa(zb, 0), pa(zb, min(4, yb)), pa(za, min(4, ya))]; k.face(q if side > 0 else q[::-1], "plate")
            if ya > 4 or yb > 4: q = [pa(za, 4), pa(zb, 4), pa(zb, max(4, yb)), pa(za, max(4, ya))]; k.face(q if side > 0 else q[::-1], "plate")
            if k.d < 2:
                q = [pa(za, .2) - V((side * .2, 0, 0)), pa(za, min(4, ya)) - V((side * .2, 0, 0)), pa(zb, min(4, yb)) - V((side * .2, 0, 0)), pa(zb, .2) - V((side * .2, 0, 0))]; k.face(q if side > 0 else q[::-1], "bone")
            if k.d < 2 and i % 2 == 0: k.bar(pa(za, 0) + V((side * .1, 0, 0)), pa(za, ya + .6) + V((side * .1, 0, 0)), .3, .3, "iron")
    k.face([(-5.0, .05, -21.0), (5.0, .05, -21.0), (5.0, .05, 15.0), (-5.0, .05, 15.0)][::-1], "bone")
    arch_left(k, at(0, 0, 20.5), 0, 3.6, 8.6, .7, 1.0, 0); slab(k, 2.0, .12, 18.0, 5.4, .8, .08, 0, 0, 25, "bone")
    for sx, c, lie in ((1, 10.0, True), (-1, -12.0, True), (1, -12.0, False), (-1, 10.0, False)):
        if lie: slab(k, 11.2 * sx, .25, c, 4.2, 8.0, .3, 0, sx * 4, 0, "iron"); slab(k, 11.2 * sx, .42, c, 3.9, 7.6, .04, 0, sx * 4, 0, "bone")
        else: g, t = V((13.0 * sx, 0, c)), V((10.6 * sx, 6.2, c)); k.bar(g, t, .35, 7.6, "iron", up=(0, 0, 1))
    k.bar((-6.0, .3, -14.0), (6.5, .3, -4.0), .32, .32, "iron"); k.soot = .9
    for x, a in ((-2.0, 30), (3.5, -50)): k.lathe([(1.0, 0), (1.25, .5), (1.45, 1.2)], (x, 1.3, -22.0), (math.sin(math.radians(a)), .3, -math.cos(math.radians(a))), "steel", near(k, 14, 9, 5))
    k.soot = .7
    for c in (-8.0, 2.0, 12.0): heap(k, r, r.uniform(-2.5, 2.5), c, 3.4, 2.2)
    for i in range(near(k, 26, 8, 0)): k.box((0, 0, 0), (.72, .72, .08), "plate", .01, at(r.uniform(-12, 12), .06, r.uniform(-20, 20)) @ rot("Y", r.uniform(0, 360)) @ rot("X", r.uniform(-12, 12)))
    irons(k, r, 9, 20, 10); scatter(k, r, 12, 22, 26, ("plate", "iron", "concrete"), 1.2)


@build("mine")
def mine(k):
    """A headframe over the shaft with its wheel turning, a pointed iron arch braced into it, the winding house behind with
    its stack, the ore hopper and its heap to the right."""
    hw, hd, h = SIZE["mine"]; pad(k, hw, hd); zc = 1.0
    for x, z, w, d in ((0, zc + 1.2, 2.8, .45), (0, zc - 1.2, 2.8, .45), (1.2, zc, .45, 2.0), (-1.2, zc, .45, 2.0)): k.box((x, .55, z), (w, .5, d), "concrete", .03, sides="xXYzZ")
    k.face([(-.98, .4, zc + .98), (.98, .4, zc + .98), (.98, .4, zc - .98), (-.98, .4, zc - .98)], "grate")
    top = 10.2
    for sx in (-1, 1):
        for sz in (-1, 1): k.bar((sx * 1.5, .3, zc + sz * 1.3), (sx * .7, top, zc + sz * .45), .22, .22, "iron")
        k.bar((sx * .7, top - .3, zc - .45), (sx * 1.5, 2.6, -1.95), .2, .2, "iron")
        if k.d < 2:
            for y in (3.2, 6.2): f = (y - .3) / (top - .3); k.bar((sx * (1.5 - .8 * f), y, zc - 1.3 + .85 * f), (sx * (1.5 - .8 * f), y, zc + 1.3 - .85 * f), .1, .1, "iron")
    if k.d < 2:
        for sz in (-1, 1):
            o = k.lancet(0, 2.4, 3.0, 5.6, 8.6, near(k, 7, 3)); zz = zc + sz * .95
            for a, b in zip(o[1:-2], o[2:-1]): k.bar(a + V((0, 0, zz)), b + V((0, 0, zz)), .14, .14, "iron", up=(0, 0, 1))
            for y in (3.0, 6.2): k.bar((-1.25, y, zz), (1.25, y, zz), .12, .12, "iron")
    k.box((0, top + .05, zc), (2.0, .16, 1.4), "grate"); pinnacle(k, -.9, top + .1, zc + .6, .3); pinnacle(k, .9, top + .1, zc + .6, .3)
    k.moving(SPIN, (0, top + 1.3, zc), (1, 0, 0), 1.1)
    k.lathe([(1.3, -.07), (1.3, .07), (1.15, .07), (1.15, -.07), (1.3, -.07)], (0, top + 1.3, zc), (1, 0, 0), "steel", near(k, 20, 12, 6))
    k.cyl((-.2, top + 1.3, zc), (.2, top + 1.3, zc), .18, "iron", 8)
    if k.d < 2:
        for i in range(6): a = i * math.pi / 3; k.bar((0, top + 1.3, zc), (0, top + 1.3 + 1.18 * math.sin(a), zc + 1.18 * math.cos(a)), .06, .06, "iron")
    k.still(); k.bar((0, top + 2.5, zc), (0, 3.9, -2.0), .05, .05, "iron")
    gabled(k, 0, -3.35, 6.4, 2.6, 2.8, 4.4); chimney(k, 2.4, -3.6, 4.0, 8.2, .3)
    with k.under(at(0, 0, -3.35 + 1.3)): door(k, I, 0, .9, 1.9, 0)
    for sz in (-1, 1):
        for sx in (-1, 1): k.bar((3.3 + sx * .6, 0, 2.6 + sz * .55), (3.3 + sx * .6, 2.0, 2.6 + sz * .55), .1, .1, "iron")
    k.box((3.3, 2.6, 2.6), (1.5, 1.2, 1.4), "iron", .03); k.lathe([(.6, 0), (.25, .6)], (3.3, 2.0, 2.6), (0, -1, 0), "iron", 4); k.bar((3.3, 1.7, 3.0), (3.3, 1.1, 4.2), .4, .2, "rust")
    heap(k, random.Random(3), 3.3, 3.9, 1.0, .7, layers=("lumps",))
    for s in (-1, 1): k.bar((s * .45, .32, zc + 1.4), (3.0 + s * .45, .32, 2.2), .06, .06, "steel")
    k.lamp((-1.9, 2.4, zc + 1.4), .7); k.bar((-1.9, 0, zc + 1.4), (-1.9, 2.4, zc + 1.4), .08, .08, "iron")


@ruin("mine")
def mine_ruin(k):
    """Its own ruin: the headframe fallen across the yard with its wheel flat on the ground, the shaft open, the winding
    house down to its sills, its stack broken off."""
    hw, hd, h = SIZE["mine"]; r = random.Random(31); rpad(k, hw, hd); zc = 1.0
    for x, z, w, d in ((0, zc + 1.2, 2.8, .45), (1.2, zc, .45, 2.0), (-1.2, zc, .45, 2.0)): k.box((x, .5, z), (w, .4, d), "concrete", .03, sides="xXYzZ")
    k.face([(-.98, .3, zc + .98), (.98, .3, zc + .98), (.98, .3, zc - .98), (-.98, .3, zc - .98)], "lumps")
    for sx in (-1, 1):
        k.bar((sx * .8 - 1.0, .35, zc + 1.0), (sx * .9 + 2.6, .4, -3.4), .22, .22, "iron"); k.bar((sx * 1.5, .3, zc - 1.3), (sx * 1.3, 1.6, zc - .8), .22, .22, "iron")
    for i in range(near(k, 5, 2, 0)): t = .15 + i * .17; k.bar((-1.0 + 3.6 * t, .38, zc + 1.0 - 4.4 * t), (1.0 + 3.6 * t, .38, zc + 1.0 - 4.4 * t), .1, .1, "iron")
    with k.under(at(3.2, .25, -3.6) @ rot("X", 6)): k.lathe([(1.3, -.07), (1.3, .07), (1.15, .07), (1.15, -.07), (1.3, -.07)], (0, 0, 0), (0, 1, 0), "steel", near(k, 18, 10, 6))
    walls_down(k, r, 3.2, 1.3, 1.0, z0=-3.35, t=.3); stump_chimney(k, r, 2.4, -3.6, 2.2, .3)
    slab(k, -1.6, .5, -3.2, 3.0, 1.6, .06, 20, 0, 0); heap(k, r, 3.3, 3.6, 1.2, .7, layers=("lumps", "iron"))
    k.box((0, 0, 0), (1.5, 1.2, 1.4), "iron", .03, at(3.0, .6, 2.2) @ rot("Z", 70)); irons(k, r, hw, hd, 4); scatter(k, r, hw, hd, 10)


@build("farm")
def farm(k):
    """Ground cut straight into furrows, two long low sheds with pointed windows, drying racks, a water tank on legs, and the
    stumps of what grew there before, in rows."""
    hw, hd, h = SIZE["farm"]
    k.face([(.2, .02, hd - .2), (hw - .2, .02, hd - .2), (hw - .2, .02, -hd + .2), (.2, .02, -hd + .2)], "earth")
    for i in range(10): k.box((0, 0, 0), (.32, .32, 2 * hd - 1.2), "earth", 0, at(.65 + i * .75, 0, 0) @ rot("Z", 45), sides="xXYzZ")
    for z in (3.8, -.6): gabled(k, -4.4, z, 6.6, 3.0, 1.4, 2.4); k.box((-4.4, .1, z), (6.9, .2, 3.3), "concrete", .02, sides="xXYzZ")
    with k.under(at(-4.4, 0, 3.8 + 1.5)): door(k, I, 0, .8, 1.2, 0, "timber")
    for i in range(3):
        x = -6.6 + i * 1.6
        for sz in (-1, 1): k.bar((x, 0, -4.6 + sz * 1.2), (x, 1.9, -4.6 + sz * 1.2), .1, .1, "timber")
        k.bar((x, 1.8, -5.8), (x, 1.8, -3.4), .08, .08, "timber")
        if k.d < 2:
            for j in range(4): z = -5.6 + j * .65; k.face([(x - .02, 1.78, z), (x - .02, 1.78, z + .5), (x - .02, .9, z + .5), (x - .02, .9, z)][::-1], "burlap"); k.face([(x + .02, 1.78, z), (x + .02, 1.78, z + .5), (x + .02, .9, z + .5), (x + .02, .9, z)], "burlap")
    legs_tank(k, -6.6, -7.0, 2.6, .7, 1.2)
    for i in range(near(k, 8, 4, 0)):
        for j in range(2): k.cyl((1.2 + i * .85, 0, -hd + .5 + j * .7), (1.2 + i * .85, .32, -hd + .5 + j * .7), .17, "timber", 6)
    for s in (-1, 1): k.box((-4.4 + s * 3.8, .9, hd - .3), (.3, 1.8, .3), "concrete", .02)
    k.lamp((-4.4 + 3.8, 1.95, hd - .3), .6)


@ruin("farm")
def farm_ruin(k):
    """Its own ruin: the furrows burnt black, the sheds down on their sills with their roofs lying in them, the racks
    fallen, the tank on its side."""
    hw, hd, h = SIZE["farm"]; r = random.Random(41); k.soot = .95
    k.face([(.2, .02, hd - .2), (hw - .2, .02, hd - .2), (hw - .2, .02, -hd + .2), (.2, .02, -hd + .2)], "earth")
    for i in range(10): k.box((0, 0, 0), (.28, .28, 2 * hd - 1.2), "earth", 0, at(.65 + i * .75, 0, 0) @ rot("Z", 45), sides="xXYzZ")
    k.soot = .75
    for z in (3.8, -.6): walls_down(k, r, 3.3, 1.5, .8, z0=z, t=.25); slab(k, -4.4 + r.uniform(-.5, .5), .35, z, 5.5, 1.8, .05, r.uniform(-15, 15), 4, r.uniform(-8, 8))
    for i in range(3): x = -6.6 + i * 1.6; k.bar((x - .6, .1, -5.8), (x + .7, .1, -3.6), .08, .08, "timber"); k.bar((x, .1, -5.9), (x + .3, .5, -3.5), .1, .1, "timber")
    k.cyl((-6.4, .7, -7.2), (-4.6, .7, -6.5), .7, "rust", near(k, 14, 8, 6)); k.bar((-7.0, 0, -6.2), (-6.0, 1.4, -6.8), .12, .12, "iron")
    heap(k, r, -3.0, 1.6, 1.2, .5); irons(k, r, hw * .5, hd, 4, cx=-4.0); scatter(k, r, hw * .45, hd * .9, 8, cx=-4.2)


@build("depot")
def depot(k):
    """The Supply depot: an open-fronted shed of three pointed arches, its crates of ammunition stacked inside and in front,
    and the rockets racked beside it under their own lean-to, so both goods show from above."""
    hw, hd, h = SIZE["depot"]; HW, HD, z0, eh, ry = 3.3, 2.9, -.75, 2.5, h; pad(k, hw, hd); b = 2 * HW / 3
    arcade = [(-b, 1.85, .3, 1.3, 2.3), (0, 1.85, .3, 1.3, 2.3), (b, 1.85, .3, 1.3, 2.3)]
    shell(k, HW, HD, eh, z0=z0, bay=2 * HW / 3, given={"front": arcade}, backs={"front": None}, pd=.4, pw=.3, tips={"front": False})
    inner(k, HW, HD, .3, eh, z0); roof(k, HW, HD, eh, ry, z0, o=.12, finials=False, strap=1.6)
    if k.d < 2: k.face([(-HW, eh - .02, z0 - HD), (HW, eh - .02, z0 - HD), (HW, eh - .02, z0 + HD), (-HW, eh - .02, z0 + HD)], "timber")
    crates(k, -2.6, z0 - 1.9, 5, 2, 2, .95); crates(k, -3.1, hd - .55, 3, 1, 1, .9)
    f = at(0, 0, z0 + HD); band(k, f, 0, 2.38, 4.2, .24); valve(k, f, b + 1.05, 1.35)
    # the rockets' lean-to on the right end
    for sz in (-1, 1): k.bar((4.75, 0, z0 + sz * 2.4), (4.75, 2.1, z0 + sz * 2.4), .14, .14, "iron")
    k.face([(HW + .05, 2.45, z0 + 2.6), (4.95, 2.0, z0 + 2.6), (4.95, 2.0, z0 - 2.6), (HW + .05, 2.45, z0 - 2.6)], "sheet")
    rockets(k, 4.15, z0, 6, 3, 90, 2.2)
    if k.d < 2: k.lamp((-1.5, 1.8, z0 + HD + .32), .55)


@ruin("depot")
def depot_ruin(k):
    """Its own ruin: one arch of the front still up, the roof fallen into the shed, crates burst, rockets thrown about and
    their rack on its side."""
    hw, hd, h = SIZE["depot"]; HW, HD, z0 = 3.3, 2.9, -.75; r = random.Random(51); rpad(k, hw, hd); b = 2 * HW / 3
    walls_down(k, r, HW, HD, 1.0, z0=z0, keep={"front": [(-b - 1.1, -b + 1.1)]}); arch_left(k, at(0, 0, z0 + HD), -b, 1.75, 2.15, .35)
    slab(k, .4, .55, z0 - .4, 5.6, 2.8, .06, 14, -5, 4); slab(k, -1.0, .35, z0 + 1.0, 3.2, 1.8, .06, -10, 8, -12, "sheet")
    for i in range(7): crate(k, r.uniform(-2.8, 2.8), 0, r.uniform(z0 - 2.2, hd - .6), .85, r.uniform(0, 90))
    k.box((0, 0, 0), (2.2, .7, 1.4), "iron", .01, at(4.1, .4, z0 - .5) @ rot("Z", 75))
    for i in range(near(k, 9, 4, 0)): a = r.uniform(0, 360); c = V((r.uniform(3.3, 4.6), .12, r.uniform(-3.4, 3.2))); d = V((math.cos(math.radians(a)), 0, math.sin(math.radians(a)))) * .9; k.cyl(c - d, c + d, .1, "steel", 6)
    heap(k, r, -1.5, z0, 1.4, .6); irons(k, r, HW, HD, 3, cz=z0); scatter(k, r, hw, hd, 8)


@build("repair_depot")
def repair_depot(k):
    """The repair depot (owner, 5 Dec 2026): a gantry hall. An open bay on the left, through from front to back, wide and
    long enough for the truck (7.2 x 3.05 m), with a crane running on two girders carried on pointed iron arches; racks of
    rockets at the back of the bay; the workshop on the right under a steep roof, with its forge stack."""
    hw, hd, h = SIZE["repair_depot"]; pad(k, hw, hd); xl, xr, top = -6.45, -1.7, 4.7
    k.box((-4.1, .31, 0), (1.0, .03, 6.5), "grate", sides="Y")
    for x in (xl, xr):
        cs = [-4.6, -1.55, 1.55, 4.6]
        for z in cs: k.bar((x, .2, z), (x, top, z), .3, .3, "iron"); k.box((x, .3, z), (.6, .6, .6), "concrete", .02, sides="xXYzZ")
        k.bar((x, top + .15, -4.85), (x, top + .15, 4.85), .3, .5, "iron")
        if k.d < 2:
            for za, zb in zip(cs, cs[1:]):
                o = k.lancet((za + zb) / 2, zb - za - .3, 0, 0, 1.0, near(k, 7, 3))
                for a, bq in zip(o[1:-2], o[2:-1]): k.bar(V((x, top - 1.2 + a.y, a.x)), V((x, top - 1.2 + bq.y, bq.x)), .12, .12, "iron", up=(1, 0, 0))
        pinnacle(k, x, top + .4, -4.6, .35); pinnacle(k, x, top + .4, 4.6, .35)
    k.moving(SLIDE, (-4.1, top + .5, 0), (0, 0, 1), .15, 3.2)
    k.bar((xl - .1, top + .55, 0), (xr + .1, top + .55, 0), .35, .4, "iron"); k.box((-4.1, top + .3, 0), (.7, .5, .6), "iron", .02)
    k.chain((-4.1, top + .05, 0), (-4.1, 3.85, .02), .02, .18); k.box((-4.1, 3.6, 0), (.5, .55, .4), "orange", .02); k.still()  # hook block clears the 3.05 m truck
    for z in (-3.7, -1.5): rockets(k, -5.95, z, 3, 3, 90, 2.0)
    # the workshop
    with k.under(at(2.45, 0, 0)):
        HW, HD = 3.6, 4.0; shell(k, HW, HD, 3.3, bay=2.6, given={"left": [(-1.2, 1.4, .3, 1.6, 2.5), (1.8, 1.4, .3, 1.6, 2.5)]}, backs={"left": "plate"}, pd=.75, pw=.5)
        roof(k, HW, HD, 3.3, h, o=.3); chimney(k, 2.2, -2.0, roof_y(HD, 3.3, h, -2.0) - .5, 8.4, .32)
        f = at(0, 0, HD); door(k, f, 0, 1.3, 2.1); band(k, f, 0, 2.75, 2.2, .24); valve(k, f, 1.4)
        for i in range(near(k, 3, 2, 0)): k.cyl((-2.6 + i * .7, .3, HD + .45), (-2.6 + i * .7, 1.2, HD + .45), .28, "rust", 10)


@ruin("repair_depot")
def repair_depot_ruin(k):
    """Its own ruin: the gantry down, one column still up holding a bent girder, the crane across the bay floor, the racks
    tipped and their rockets thrown, the workshop down to its sills and its stack broken."""
    hw, hd, h = SIZE["repair_depot"]; r = random.Random(61); rpad(k, hw, hd); xl, xr = -6.45, -1.7
    for x in (xl, xr):
        for z in (-4.6, -1.55, 1.55, 4.6): k.box((x, .3, z), (.6, .6, .6), "concrete", .02, sides="xXYzZ")
    k.bar((xr, .2, 1.55), (xr, 4.2, 1.55), .3, .3, "iron"); k.bar((xr, 4.3, 1.55), (xr - 1.3, .3, -3.8), .3, .5, "iron")
    k.bar((xl, .3, -4.8), (xl + .6, .35, 3.6), .3, .5, "iron"); k.bar((xl - .1, .4, -.4), (xr + .1, .5, .6), .35, .4, "iron"); k.box((-3.6, .3, .1), (.5, .55, .4), "orange", .02)
    for i in range(3): k.bar((xl + .3 + i * .2, .2, -4.6 + i * 3), (xl + 1.7 + i * .3, .25, -3.0 + i * 3.2), .3, .3, "iron")
    k.box((0, 0, 0), (2.0, .8, 1.0), "iron", .01, at(-5.6, .5, -2.4) @ rot("Z", 80))
    for i in range(near(k, 8, 3, 0)): a = r.uniform(0, 360); c = V((r.uniform(-6.4, -2.0), .12, r.uniform(-4.6, 0))); d = V((math.cos(math.radians(a)), 0, math.sin(math.radians(a)))) * .85; k.cyl(c - d, c + d, .1, "steel", 6)
    with k.under(at(2.45, 0, 0)):
        walls_down(k, r, 3.6, 4.0, 1.2, keep={"front": [(-.9, .9)]}); arch_left(k, at(0, 0, 4.0), 0, 1.3, 2.5, .35, .6)
        stump_chimney(k, r, 2.2, -2.0, 2.4, .32); slab(k, -.5, .45, -.8, 5.0, 3.0, .06, 12, -6, 5); heap(k, r, .6, 1.4, 1.5, .7)
    irons(k, r, hw, hd, 5); scatter(k, r, hw, hd, 12)


@build("hand_furnace")
def hand_furnace(k):
    """A brick bottle bound in iron hoops; fire in its pointed mouth, the neck rising as its own stack, coal at its foot."""
    hw, hd, h = SIZE["hand_furnace"]; pad(k, hw, hd, .2); prof = [(1.75, 0), (1.8, 1.0), (1.55, 2.1), (1.0, 2.9), (.55, 3.4), (.48, 4.9), (.6, 5.05), (.6, 5.3), (.46, 5.3), (.42, 4.9)]
    k.soot = .3; k.lathe(prof, (0, .2, -.2), (0, 1, 0), "brick", near(k, 18, 10, 6)); k.soot = 0
    for y, rr in ((.6, 1.79), (1.4, 1.74), (2.2, 1.45)): k.cyl((0, .2 + y, -.2), (0, .2 + y + .14, -.2), rr + .04, "iron", near(k, 18, 10, 6))
    k.box((0, .85, 1.45), (1.2, 1.3, .7), "brick", .03, sides="xXYzZ"); o = k.lancet(0, .7, .25, .75, 1.25, near(k, 6, 3, 2)); k.face([p + V((0, 0, 1.81)) for p in o][::-1], "fire", split=False)
    if k.d < 2: k.arch_rim([p + V((0, 0, 1.81)) for p in o], .1, .05, "iron")
    k.light((0, .8, 2.1), 1.0, 3.5, .2); k.smoke((0, 5.6, -.2), .45, .8)
    heap(k, random.Random(7), 1.45, 1.6, .55, .4, n=near(k, 4, 2, 0), layers=("lumps",)); k.bar((-1.3, .2, 1.5), (-1.0, 1.6, 1.9), .05, .05, "iron")


@ruin("hand_furnace")
def hand_furnace_ruin(k):
    """Its own ruin: the bottle split open to its hearth, its hoops sprung and lying round it, bricks everywhere."""
    hw, hd, h = SIZE["hand_furnace"]; r = random.Random(71); rpad(k, hw, hd, .2); k.soot = .9
    k.lathe([(1.75, 0), (1.8, 1.0), (1.7, 1.5)], (0, .2, -.2), (0, 1, 0), "brick", near(k, 16, 9, 6), arc=(.9, 5.6)); k.soot = .75
    k.face([p + V((0, .22, -.2)) for p in [V((1.6 * math.cos(a), 0, 1.6 * math.sin(a))) for a in [i * math.pi / 4 for i in range(8)]]][::-1], "fire")
    for i in range(2): c = V((r.uniform(-1, 1), .06, r.uniform(-1, 1))); k.lathe([(1.7, -.04), (1.7, .04), (1.6, .04), (1.6, -.04), (1.7, -.04)], c, (r.uniform(-.2, .2), 1, r.uniform(-.2, .2)), "iron", near(k, 14, 8, 5))
    heap(k, r, .8, 1.2, 1.1, .6, layers=("brick", "brick", "lumps")); scatter(k, r, hw, hd, 10, ("brick",), .5)


def slit_wall(k, a, b, h, t, slits, door=None):
    """A poured wall from a to b (ground points; the outside is on the left looking down from a to b): shuttered slits
    [(along, width)] at shoulder height, door (along, width, height) or None; inside faces and the top, for a roof that comes off."""
    a, b = V(a), V(b); x = (b - a).normalized(); n = x.cross(V((0, 1, 0))); m = Matrix((x, V((0, 1, 0)), n)).transposed().to_4x4(); m.translation = a; L = (b - a).length
    holes = sorted([(c - w / 2, c + w / 2, 1.15, 1.5) for c, w in slits] + ([(door[0] - door[1] / 2, door[0] + door[1] / 2, 0, door[2])] if door else []))
    with k.under(m):
        for z, flip, layer in ((0, False, "concrete"), (-t, True, "concrete")):
            q = lambda x0, x1, y0, y1: k.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)][::-1 if flip else 1], layer)
            x0 = 0
            for h0, h1, y0, y1 in holes:
                q(x0, h0, 0, h); q(h0, h1, 0, y0) if y0 > 0 else None; q(h0, h1, y1, h); x0 = h1
            q(x0, L, 0, h)
        k.face([(0, h, 0), (L, h, 0), (L, h, -t), (0, h, -t)], "concrete")
        for h0, h1, y0, y1 in holes:
            k.face([(h0, y1, 0), (h1, y1, 0), (h1, y1, -t), (h0, y1, -t)][::-1], "concrete"); k.face([(h0, y0, -t), (h1, y0, -t), (h1, y0, 0), (h0, y0, 0)][::-1], "concrete")
            k.face([(h0, y0, 0), (h0, y1, 0), (h0, y1, -t), (h0, y0, -t)][::-1], "concrete"); k.face([(h1, y0, -t), (h1, y1, -t), (h1, y1, 0), (h1, y0, 0)][::-1], "concrete")
            if y0 > 0 and k.d < 2: k.box(((h0 + h1) / 2, y1 + .12, .1), (h1 - h0 + .2, .06, .3), "iron", .01, at(0, 0, 0)); k.box(((h0 + h1) / 2, y1 + .3, .05), (h1 - h0 + .3, .36, .06), "plate", .01)
        if door: k.box((door[0], door[2] / 2, -t + .08), (door[1], door[2], .08), "steel", .01); k.rivets([V((door[0] + sx * door[1] * .35, door[2] * yy, -t + .03)) for sx in (-1, 1) for yy in (.3, .7)], (0, 0, -1), .03)


BUNKER = [(-4.0, 3.45), (4.0, 3.45), (4.95, 2.45), (4.95, -3.45), (-4.95, -3.45), (-4.95, 2.45)]


@build("bunker")
def bunker(k):
    """The bunker without its roof (bunker_roof.place is its own piece, so the roof can come off near the camera): poured
    walls with shuttered slits on the ports in war.json, the corners cut for the machine guns, a steel door at the back;
    inside a firing step and the floor."""
    hw, hd, h = SIZE["bunker"]; wh, t = h - .4, .5; ports = {p["name"]: p for p in WAR["buildings"][[b["name"] for b in WAR["buildings"]].index("bunker")]["ports"]}
    P = [V((x, 0, z)) for x, z in BUNKER]; segs = list(zip(P, P[1:] + P[:1]))
    for a, b in segs:
        x = (b - a).normalized(); L = (b - a).length; sl = []; dr = None
        for p in ports.values():
            q = V((p["x"], 0, p["z"])); u = (q - a).dot(x); off = (q - a - x * u).length
            if 0 < u < L and off < .8 and p["kind"] in ("mg", "rifle"): sl.append((u, 1.1 if p["kind"] == "mg" else .8))
            if p["kind"] == "door" and 0 < u < L and off < .3: dr = (u, 1.1, 1.95)
        slit_wall(k, a, b, wh, t, sl, dr)
    k.face([(-4.5, .05, -3.0), (4.5, .05, -3.0), (4.5, .05, 3.0), (-4.5, .05, 3.0)][::-1], "concrete")
    k.box((0, .25, 2.75), (7.6, .5, .5), "timber", .02); k.box((-4.25, .25, -.3), (.5, .5, 4.2), "timber", .02); k.box((4.25, .25, -.3), (.5, .5, 4.2), "timber", .02)
    for s in (-1, 1): k.box((s * 4.1, 1.05, 2.6), (.3, .12, .3), "iron", .01)
    k.lamp((0, 1.7, -2.8), .5)


@build("bunker_roof")
def bunker_roof(k):
    """The bunker's roof slab, drawn over bunker.place and lifted off near the camera: poured, chamfered, earth heaped on it,
    sandbags round its edge, a periscope."""
    hw, hd, h = SIZE["bunker"]; y0, y1 = h - .4, h; P = [V((x * 1.03, 0, z * 1.03)) for x, z in BUNKER]
    k.face([p + V((0, y1, 0)) for p in P], "concrete"); k.face([p + V((0, y0, 0)) for p in P][::-1], "concrete")
    for a, b in zip(P, P[1:] + P[:1]): k.face([a + V((0, y0, 0)), a + V((0, y1, 0)), b + V((0, y1, 0)), b + V((0, y0, 0))][::-1], "concrete")
    k.lathe([(3.2, 0), (2.4, .25), (1.0, .4), (0, .45)], (0, y1 - .02, -.2), (0, 1, 0), "earth", near(k, 12, 8, 5))
    if k.d < 2:
        for a, b in zip(P, P[1:] + P[:1]):
            d = (b - a); n = max(1, round(d.length / .7))
            for i in range(n): c = a.lerp(b, (i + .5) / n) * .93; k.box((0, 0, 0), (.6, .22, .34), "burlap", 0, at(c.x, y1 + .11, c.z) @ rot("Y", -math.degrees(math.atan2(d.z, d.x))))
    k.cyl((1.6, y1, -1.4), (1.6, y1 + .7, -1.4), .08, "steel", 6); k.box((1.6, y1 + .75, -1.35), (.16, .14, .3), "iron", .01)


@ruin("bunker")
def bunker_ruin(k):
    """Its own ruin: the walls cracked down to the slits, the roof slab fallen in and lying tilted on what is left, rods
    sticking out of the broken concrete, sandbags thrown round."""
    hw, hd, h = SIZE["bunker"]; r = random.Random(81); P = [V((x, 0, z)) for x, z in BUNKER]
    for a, b in zip(P, P[1:] + P[:1]):
        x = (b - a).normalized(); n = V((x.z, 0, -x.x))
        f = Matrix((x, V((0, 1, 0)), x.cross(V((0, 1, 0))))).transposed().to_4x4(); f.translation = a; stumps(k, r, f, 0, (b - a).length, 1.45, .5, .12, 0)
    k.box((0, 0, 0), (9.0, .4, 6.0), "concrete", .04, at(.4, .9, -.3) @ rot("X", 9) @ rot("Z", -6))
    k.box((0, 0, 0), (3.0, .4, 2.4), "concrete", .04, at(-3.4, .5, 2.2) @ rot("Z", 28) @ rot("Y", 20))
    irons(k, r, 4.6, 3.2, 8); heap(k, r, 2.8, 1.8, 1.3, .7)
    for i in range(near(k, 10, 4, 0)): k.box((0, 0, 0), (.6, .22, .34), "burlap", 0, at(r.uniform(-4.6, 4.6), .11, r.uniform(-3.2, 3.2)) @ rot("Y", r.uniform(0, 180)))


def hand(k, x, y, z, s=1.0):
    """The orange open hand (GAME_BIBLE: the hospital's sign, never a red cross): a palm, four fingers apart, the thumb out."""
    with k.under(at(x, y, z)):
        k.box((0, 0, .2 * s), (1.45 * s, .04, 1.5 * s), "orange", 0, sides="Y")
        for i, (fx, ln, a) in enumerate(((-.55, 1.05, -8), (-.18, 1.25, -3), (.2, 1.2, 3), (.56, .95, 9))):
            k.box((0, 0, 0), (.3 * s, .04, ln * s), "orange", 0, at(fx * s, 0, -.55 * s) @ rot("Y", a) @ at(0, 0, -ln * s / 2), sides="Y")
        k.box((0, 0, 0), (.32 * s, .04, .9 * s), "orange", 0, at(-.72 * s, 0, .55 * s) @ rot("Y", 50) @ at(0, 0, -.45 * s), sides="Y")


@build("hospital")
def hospital(k):
    """A long low ward: a row of pointed windows, a flat roof behind a parapet with the white square and the orange open
    hand on it, a pointed porch, a stove pipe."""
    hw, hd, h = SIZE["hospital"]; HW, HD, eh = hw - .7, hd - .75, 2.6; pad(k, hw, hd)
    shell(k, HW, HD, eh, bay=2.2, given={"front": [a for a in lancets(HW, .3, eh, 2.2, .6) if abs(a[0]) > 1.0]}, piers="long", pd=.6, pw=.45, tips=False)
    k.box((0, eh + .15, 0), (2 * HW + .3, .3, 2 * HD + .3), "concrete", .03, sides="xXyYzZ")
    for x, z, w, d in ((0, HD + .02, 2 * HW + .3, .25), (0, -HD - .02, 2 * HW + .3, .25), (HW + .02, 0, .25, 2 * HD + .3), (-HW - .02, 0, .25, 2 * HD + .3)):
        k.box((x, eh + .5, z), (w, .45, d), "concrete", .02, sides="xXYzZ"); k.box((x, eh + .76, z), (w + .06, .07, d + .1), "iron", .01)
    k.box((0, eh + .32, 0), (4.4, .04, 4.4), "bone", 0, sides="Y"); hand(k, 0, eh + .35, .1, 1.25)
    with k.under(at(0, 0, HD)):
        for s in (-1, 1): k.box((s * .95, 1.2, .4), (.32, 2.4, .32), "concrete", .02)
        k.arch_wall(at(0, 0, .58), -1.12, 1.12, .3, 2.9, [(0, 1.5, .3, 1.7, 2.55)], "concrete", .22, back=None, rim="iron" if k.d < 2 else None)
        k.face([(-1.2, 2.9, .6), (1.2, 2.9, .6), (1.2, 2.9, -.05), (-1.2, 2.9, -.05)][::-1], "plate"); door(k, I, 0, 1.1, 2.0)
    chimney(k, HW - 1.0, -HD + .6, eh + .1, 4.6, .2); k.box((HW - 1.4, .55, HD + .3), (1.6, .25, .45), "timber", .02)


@ruin("hospital")
def hospital_ruin(k):
    """Its own ruin: the ward down to its window sills, the roof slab broken in three, the white square with part of the
    orange hand lying on its fallen piece, the iron frames of beds."""
    hw, hd, h = SIZE["hospital"]; HW, HD = hw - .7, hd - .75; r = random.Random(91); rpad(k, hw, hd)
    walls_down(k, r, HW, HD, 1.2, keep={"front": [(-1.4, 1.4)]}); arch_left(k, at(0, 0, HD + .58), 0, 1.5, 2.55, .3, .55, .3)
    with k.under(at(-1.6, .7, -.4) @ rot("X", 8) @ rot("Z", -7)):
        k.box((0, 0, 0), (5.0, .3, 4.6), "concrete", .02); k.box((.6, .17, .2), (3.0, .04, 3.4), "bone", 0, sides="Y"); hand(k, .7, .2, .5, 1.0)
    slab(k, 3.4, .6, .8, 3.2, 3.6, .3, -10, 9, 15, "concrete"); slab(k, 4.2, .4, -2.2, 2.0, 1.8, .3, 6, -4, 40, "concrete")
    for i in range(near(k, 5, 2, 0)):
        x, z, a = r.uniform(-4.5, 4.5), r.uniform(-2.5, 2.5), r.uniform(0, 180); m = at(x, .35, z) @ rot("Y", a) @ rot("Z", r.uniform(-15, 15))
        with k.under(m):
            for s in (-1, 1): k.bar((-.95, 0, s * .4), (.95, 0, s * .4), .05, .05, "iron")
            k.bar((-.95, 0, -.4), (-.95, 0, .4), .05, .05, "iron"); k.bar((.95, 0, -.4), (.95, .4, .4), .05, .05, "iron")
    irons(k, r, HW, HD, 4); scatter(k, r, HW, HD, 12)


@build("gun_works")
def gun_works(k):
    """A tall hall of four bays with a great pointed door; a travelling crane runs out over the yard in front on a girder
    carried by iron columns; finished barrels wait on trestles; three chimneys in rank and a lantern on the ridge."""
    hw, hd, h = SIZE["gun_works"]; HW, HD, z0, eh, ry = hw - .9, 5.0, -1.1, 5.6, h - .6; pad(k, hw, hd); b = 2 * HW / 4
    front = [(-1.5 * b, 1.1, 2.0, 4.0, 5.0), (-.5 * b - .9, .9, 2.0, 4.0, 4.9), (0, 4.4, .3, 3.5, 5.15), (.5 * b + .9, .9, 2.0, 4.0, 4.9), (1.5 * b, 1.1, 2.0, 4.0, 5.0)]
    shell(k, HW, HD, eh, z0=z0, bay=b, given={"front": front}, backs={"front": ["glow", "glow", "plate", "glow", "glow"]}, tips={"front": False})
    roof(k, HW, HD, eh, ry, z0); k.box((0, ry + .25, z0), (12.0, .6, 1.2), "sheet", .02, sides="xXYzZ"); k.box((0, ry + .6, z0), (12.4, .1, 1.6), "plate", .01)
    for x in (-5.2, 0, 5.2): z = z0 - 3.4; chimney(k, x, z, roof_y(HD, eh, ry, z, z0) - .6, 13.0, .55)
    zf = z0 + HD; f = at(0, 0, zf); band(k, f, 0, 5.5, 5.0, .36); valve(k, f, 3.0)
    for s in (-1, 1): k.lamp((s * 2.9, 3.6, zf + .25), .9)
    zg = hd - .45
    for x in (-8.6, -2.9, 2.9, 8.6): k.bar((x, 0, zg), (x, 6.2, zg), .3, .3, "iron"); k.box((x, .3, zg), (.6, .6, .6), "concrete", .02, sides="xXYzZ")
    k.bar((-9.4, 6.4, zg), (9.4, 6.4, zg), .35, .5, "iron"); k.bar((-9.4, 6.4, zf + .9), (9.4, 6.4, zf + .9), .3, .45, "iron")
    for x in (-8.6, 8.6): k.bar((x, 6.4, zg), (x, 6.4, zf + .9), .25, .3, "iron")
    if k.d < 2:
        for xa, xb in ((-8.6, -2.9), (-2.9, 2.9), (2.9, 8.6)):
            o = k.lancet((xa + xb) / 2, xb - xa - .3, 0, 0, 1.0, near(k, 7, 3))
            for a, c in zip(o[1:-2], o[2:-1]): k.bar(V((a.x, 5.15 + a.y, zg)), V((c.x, 5.15 + c.y, zg)), .14, .14, "iron", up=(0, 0, 1))
    k.moving(SLIDE, (0, 6.8, (zg + zf) / 2), (1, 0, 0), .12, 6.0)
    k.bar((0, 6.8, zf + .7), (0, 6.8, zg + .2), .35, .4, "iron"); k.box((0, 6.55, (zg + zf + .9) / 2), (.7, .5, .6), "iron", .02)
    k.chain((0, 6.3, (zg + zf + .9) / 2), (0, 3.2, (zg + zf + .9) / 2 + .02), .02, .2); k.box((0, 2.9, (zg + zf + .9) / 2), (.55, .6, .45), "orange", .02); k.still()
    for x in (-7.6, -4.6, 4.6, 7.6): k.box((x, .35, zf + 1.45), (.3, .7, 1.4), "timber", .02)
    k.moving(STACK)
    for i, (xa, xb) in enumerate(((-8.2, -3.6), (3.6, 8.2))):
        for j in range(2): k.step = (i * 2 + j + .5) / 4; z = zf + 1.1 + j * .65; k.lathe([(.28, 0), (.3, 1.2), (.2, 1.5), (.17, 4.6), (.12, 4.6), (.1, 4.3)], (xa, .95, z), (1, 0, 0), "steel", near(k, 12, 8, 5))
    k.still()


@ruin("gun_works")
def gun_works_ruin(k):
    """Its own ruin: the great door's arch still up between broken walls, two crane columns standing with the girder hanging
    between them and the ground, barrels scattered, one stack standing and two down."""
    hw, hd, h = SIZE["gun_works"]; HW, HD, z0 = hw - .9, 5.0, -1.1; r = random.Random(101); rpad(k, hw, hd); zf, zg = z0 + HD, hd - .45
    walls_down(k, r, HW, HD, 1.8, z0, keep={"front": [(-2.7, 2.7)]}); arch_left(k, at(0, 0, zf), 0, 4.4, 5.15, .6)
    pier_stumps(k, r, HW, HD, 3.6, z0, 2 * HW / 4)
    stump_chimney(k, r, 0, z0 - 3.4, 5.0, .55); fallen_chimney(k, r, -6.0, z0 - 3.6, 8.0, 15, .55); stump_chimney(k, r, 5.2, z0 - 3.4, 1.6, .55)
    for x in (-8.6, 8.6): k.bar((x, 0, zg), (x, 6.2, zg), .3, .3, "iron")
    k.bar((-8.6, 6.2, zg), (2.0, .3, zg - .6), .35, .5, "iron"); k.bar((2.9, .3, zg), (4.4, 1.0, zg - 2.6), .3, .3, "iron")
    for i in range(4): a = r.uniform(-30, 30); c = V((r.uniform(-7, 7), .3, r.uniform(zf + .6, zg - .4))); d = V((math.cos(math.radians(a)), 0, math.sin(math.radians(a)))) * 2.3; k.cyl(c - d, c + d, .26, "steel", near(k, 10, 7, 5), r2=.17)
    for x, z in ((-4.0, -.5), (4.5, -2.0), (0, -3.5)): heap(k, r, x, z, 2.4, 1.3)
    slab(k, -2.0, .9, -2.4, 5.0, 3.4, .08, 14, -6, 4); slab(k, 6.4, .6, 0, 4.0, 2.8, .08, -10, 8, -10)
    irons(k, r, HW, HD, 7, cz=z0); scatter(k, r, HW, HD, 20, cz=z0)


def pit_wall(k, rad, a0, a1, n, h, t=.7, layer="earth"):
    """Earth in timber boxes round a pit, from angle a0 to a1 (degrees from the front, +Z)."""
    for i in range(n):
        a = math.radians(a0 + (a1 - a0) * (i + .5) / n); L = 2 * rad * math.sin(math.radians(abs(a1 - a0) / n / 2)) + .05; m = at(rad * math.sin(a), 0, rad * math.cos(a)) @ rot("Y", math.degrees(a))
        k.box((0, h / 2, 0), (L, h, t), layer, .04, m, sides="xXYzZ")
        if k.d < 2: k.box((0, h / 2, -t / 2 - .03), (L, h, .06), "timber", 0, m, sides="xXyYz")


@build("howitzer_pit")
def howitzer_pit(k):
    """A dug gun pit: timbered earth round the back and sides, an iron hood over the back, the dead fan of ground in front."""
    hw, hd, h = SIZE["howitzer_pit"]; k.face([V((2.3 * math.sin(a), .03, 2.3 * math.cos(a))) for a in [i * math.pi / 8 for i in range(16)]], "earth")
    pit_wall(k, 2.45, 45, 315, near(k, 10, 7, 5), .95)
    k.box((0, 0, 0), (3.6, .08, 1.7), "plate", .01, at(0, 1.35, -1.75) @ rot("X", -12))
    for s in (-1, 1): k.bar((s * 1.6, 0, -1.2), (s * 1.6, 1.3, -1.2), .1, .1, "iron")
    k.soot = .85; k.face([(-2.6, .025, 2.95), (2.6, .025, 2.95), (.8, .025, 2.3), (-.8, .025, 2.3)], "lumps"); k.soot = 0
    for s in (-1, 1):
        k.box((s * 2.0, .3, -.6), (.7, .6, .9), "timber", .02)
        for i in range(near(k, 3, 2, 0)): k.lathe([(0, 0), (.08, 0), (.08, .45), (0, .62)], (s * 2.0 + (i - 1) * .2, .6, -.6), (0, 1, 0), "orange" if i == 1 else "iron", 6)


@ruin("howitzer_pit")
def howitzer_pit_ruin(k):
    """Its own ruin: the timbered walls burst outwards, the hood twisted on its back, shells strewn, the floor cratered."""
    r = random.Random(111); k.soot = .9; k.face([V((2.3 * math.sin(a), .03, 2.3 * math.cos(a))) for a in [i * math.pi / 8 for i in range(16)]], "earth"); k.soot = .7
    for i in range(near(k, 8, 5, 3)):
        a = math.radians(45 + 270 * (i + .5) / 8 + r.uniform(-8, 8)); rr = 2.4 + r.uniform(-.2, .3); k.box((0, 0, 0), (r.uniform(.6, 1.1), r.uniform(.25, .5), .6), "earth", .04, at(rr * math.sin(a), .15, rr * math.cos(a)) @ rot("Y", math.degrees(a) + r.uniform(-25, 25)) @ rot("X", r.uniform(-15, 15)))
    k.lathe([(1.2, 0), (.9, .25), (.5, .15), (0, .05)], (.4, 0, .3), (0, 1, 0), "lumps", near(k, 10, 7, 5))
    k.box((0, 0, 0), (3.2, .08, 1.5), "plate", .01, at(-.5, .5, -1.8) @ rot("X", 35) @ rot("Z", 18))
    for i in range(near(k, 6, 2, 0)): c = V((r.uniform(-2, 2), .09, r.uniform(-2, 2))); k.lathe([(0, 0), (.08, 0), (.08, .45), (0, .62)], c, (r.uniform(-1, 1), .05, r.uniform(-1, 1)), "iron", 6)


@build("mortar_pit")
def mortar_pit(k):
    """A ring of sandbags round a shallow pit, open at the back, a bomb niche in the wall."""
    k.face([V((1.2 * math.sin(a), .03, 1.2 * math.cos(a))) for a in [i * math.pi / 6 for i in range(12)]], "earth")
    for row in range(3):
        n = near(k, 12, 8, 5)
        for i in range(n):
            a = math.radians(30 + 300 * (i + .5 * (row % 2) + .25) / n)
            if math.degrees(a) > 330: continue
            k.box((0, 0, 0), (.6, .22, .32), "burlap", near(k, .04, 0, 0), at(1.35 * math.sin(a), .11 + row * .22, 1.35 * math.cos(a)) @ rot("Y", math.degrees(a)))
    k.box((-1.0, .25, -.6), (.4, .4, .5), "timber", .02)


@ruin("mortar_pit")
def mortar_pit_ruin(k):
    """Its own ruin: the bags blown outwards round a crater."""
    r = random.Random(121); k.soot = .9; k.lathe([(1.4, 0), (1.0, .2), (.5, .1), (0, .02)], (0, 0, 0), (0, 1, 0), "lumps", near(k, 10, 7, 5)); k.soot = .6
    for i in range(near(k, 16, 7, 3)): a = r.uniform(0, 6.28); d = r.uniform(.9, 1.5); k.box((0, 0, 0), (.6, .22, .32), "burlap", 0, at(d * math.sin(a), .11, d * math.cos(a)) @ rot("Y", r.uniform(0, 180)) @ rot("Z", r.uniform(-15, 15)))


@build("fitting_hall")
def fitting_hall(k):
    """Where squads are fitted with kit: a hall open at the front through three pointed arches, an orange counter bar across
    each, racks of kit along the back wall inside."""
    hw, hd, h = SIZE["fitting_hall"]; HW, HD, eh = hw - .9, hd - .9, 3.5; pad(k, hw, hd); b = 2 * HW / 3
    arcade = [(c, 2.6, .3, 2.2, 3.2) for c in (-b, 0, b)]
    shell(k, HW, HD, eh, bay=b, given={"front": arcade}, backs={"front": None}, pd=.75)
    inner(k, HW, HD, .3, eh); roof(k, HW, HD, eh, h)
    if k.d < 2: k.face([(-HW, eh - .02, -HD), (HW, eh - .02, -HD), (HW, eh - .02, HD), (-HW, eh - .02, HD)], "timber")
    for c in (-b, 0, b): k.box((c, 1.05, HD - .5), (2.4, .14, .4), "orange", .01); k.box((c, .65, HD - .5), (2.3, .7, .3), "timber", .01)
    for i in range(near(k, 5, 3, 1)):
        x = -HW + 1.0 + i * (2 * HW - 2) / 4
        k.box((x, 1.3, -HD + .45), (1.5, 2.0, .5), "iron", .01, sides="xXYZ")
        if k.d < 2:
            for y in (.6, 1.2, 1.8):
                for j in range(3): k.box((x - .45 + j * .45, y + .14, -HD + .5), (.32, .22, .3), "burlap" if (i + j) % 2 else "plate", .01)
    chimney(k, -HW + 1.4, -2.0, roof_y(HD, eh, h, -2.0) - .5, 7.4, .28)
    f = at(0, 0, HD); band(k, f, 0, eh - .05, 2 * HW - 1.0, .26); valve(k, f, HW - .55)


@ruin("fitting_hall")
def fitting_hall_ruin(k):
    """Its own ruin: the arcade down but for one arch, its counter bar bent across the rubble, the kit racks toppled."""
    hw, hd, h = SIZE["fitting_hall"]; HW, HD = hw - .9, hd - .9; r = random.Random(131); rpad(k, hw, hd); b = 2 * HW / 3
    walls_down(k, r, HW, HD, 1.3, keep={"front": [(b - 1.6, b + 1.6)]}); arch_left(k, at(0, 0, HD), b, 2.6, 3.2, .45, .7)
    k.bar((-b - 1.2, .4, HD - .3), (0, .9, HD - 1.4), .14, .4, "orange"); k.bar((0, .9, HD - 1.4), (1.0, .2, HD - .8), .14, .4, "orange")
    for i in range(3): k.box((0, 0, 0), (1.5, .5, 2.0), "iron", .01, at(-4 + i * 2.6, .3, -HD + 1.3) @ rot("Y", r.uniform(-20, 20)) @ rot("X", 80))
    slab(k, 1.6, .7, -.8, 5.0, 3.0, .08, 12, -8, 6); heap(k, r, -2.4, .4, 1.8, .9); irons(k, r, HW, HD, 4); scatter(k, r, HW, HD, 14, ("concrete", "plate", "burlap"))


@build("listening_post")
def listening_post(k):
    """An iron lattice mast with two ear-horns turning slowly at the top, its stays to the corners, a small pointed hut at
    its foot for the man who listens."""
    hw, hd, h = SIZE["listening_post"]; pad(k, hw, hd, .2); mx, mz, mh = 1.0, 1.0, 11.2
    lattice(k, mx, mz, mh, 1.2, .42)
    gabled(k, -.55, -.8, 2.2, 1.7, 2.2, 3.2, y0=.2); chimney(k, -1.2, -1.1, 2.6, 4.2, .12)
    with k.under(at(-.55, 0, -.8 + .85)): door(k, I, .4, .7, 1.7, .2, "timber")
    if k.d < 2:
        for sx, sz in ((-1, 1), (1, -1), (1, 1)): k.bar((mx, mh * .9, mz), (sx * 1.85, .2, sz * 1.85), .03, .03, "iron")
        k.bar((mx, 3.0, mz), (-.2, 2.6, -.4), .03, .03, "iron")
    k.moving(SPIN, (mx, mh, mz), (0, 1, 0), .25)
    k.cyl((mx, mh, mz), (mx, mh + .5, mz), .22, "iron", 8); k.bar((mx - .9, mh + .3, mz), (mx + .9, mh + .3, mz), .1, .1, "iron")
    for s in (-1, 1): k.lathe([(.05, 0), (.14, .45), (.42, .95), (.46, 1.0)], (mx + s * .5, mh + .3, mz), (s, 0, 0), "brass", near(k, 12, 8, 5))
    k.still(); pinnacle(k, mx, mh + .55, mz, .18)


@ruin("listening_post")
def listening_post_ruin(k):
    """Its own ruin: the mast buckled a man's height up, its top folded over to the ground, the horns lying in the dirt,
    the hut down to its sills."""
    hw, hd, h = SIZE["listening_post"]; r = random.Random(141); rpad(k, hw, hd, .2); mx, mz = 1.0, 1.0
    lattice(k, mx, mz, 2.2, 1.2, 1.05)
    with k.under(at(mx, 2.2, mz) @ rot("Z", -118)): lattice(k, 0, 0, 2.4, 1.1, .8)
    with k.under(at(-.55, 0, 0)): walls_down(k, r, 1.1, .85, .7, z0=-.8, t=.25)
    for s in (-1, 1): k.lathe([(.05, 0), (.14, .45), (.42, .95), (.46, 1.0)], (-.6 + s * .7, .4, 1.2), (s * .7, -.3, .6), "brass", near(k, 10, 7, 5))
    scatter(k, r, hw, hd, 6)


@build("offshore_pump")
def offshore_pump(k):
    """A pump house on the water's edge: a poured block, a little pointed house over the motor, the suction column going
    down into the water in front, the main going back to the works."""
    hw, hd, h = SIZE["offshore_pump"]; k.box((0, .2, -.2), (1.9, .4, 2.5), "concrete", .03, sides="xXYzZ")
    gabled(k, 0, -.55, 1.5, 1.3, 1.25, 1.95, wins=False, y0=.4)
    with k.under(at(0, 0, -.55 + .65)): door(k, I, 0, .6, .8, .4, "plate")
    k.cyl((0, -.6, 1.05), (0, 1.0, 1.05), .28, "rust", near(k, 12, 8, 6)); k.cyl((0, .95, 1.05), (0, 1.05, 1.05), .38, "iron", near(k, 12, 8, 6))
    k.pipe([(0, .75, 1.05), (0, .75, .35)], .14, "rust", near(k, 8, 6, 5)); k.pipe([(.4, .6, -1.2), (.4, .6, -1.5)], .14, "rust", near(k, 8, 6, 5))
    if k.d < 2: k.lathe([(.18, 0), (.2, .03), (.2, .06), (.16, .04)], (.42, 1.15, 1.05), (1, 0, 0), "orange", 10)


@ruin("offshore_pump")
def offshore_pump_ruin(k):
    """Its own ruin: the block cracked, the house gone to a corner, the column snapped and lying on the block."""
    r = random.Random(151); k.soot = .8; k.box((0, .18, -.2), (1.9, .36, 2.5), "concrete", .03, sides="xXYzZ"); k.soot = .7
    with k.under(at(0, 0, -.55)): walls_down(k, r, .75, .65, .7, t=.2)
    k.cyl((-.5, .5, .6), (.6, .55, -.3), .28, "rust", near(k, 10, 7, 5)); scatter(k, r, .9, 1.4, 5)


@build("boiler")
def boiler(k):
    """A riveted drum over a brick firebox with fire in its pointed door, its stack rising behind, steam dome and valve."""
    hw, hd, h = SIZE["boiler"]; k.box((0, .5, 0), (2.7, 1.0, 4.2), "brick", .03, sides="xXYzZ")
    o = k.lancet(0, .7, .15, .5, .85, near(k, 6, 3, 2)); k.face([p + V((0, 0, 2.11)) for p in o][::-1], "fire", split=False); k.light((0, .5, 2.5), .9, 3, .2)
    k.cyl((0, 1.85, -1.75), (0, 1.85, 1.75), .82, "rust", near(k, 16, 10, 6))
    for s in (-1, 1): k.lathe([(.82, 0), (.6, .22), (0, .3)], (0, 1.85, s * 1.75), (0, 0, s), "iron", near(k, 16, 10, 6))
    if k.d < 2:
        for z in (-1.1, 0, 1.1): k.cyl((0, 1.85, z), (0, 1.85, z + .1), .85, "iron", near(k, 16, 10))
    k.cyl((0, 2.6, .5), (0, 3.0, .5), .25, "iron", 8); k.cyl((.3, 2.6, -.6), (.3, 2.95, -.6), .07, "brass", 6); k.smoke((.3, 3.1, -.6), .2, .3)
    chimney(k, 0, -1.6, 1.0, 6.4, .3); k.pipe([(.5, 2.8, .5), (1.2, 2.8, .5), (1.2, 2.8, 1.9)], .1, "rust", 8)


@ruin("boiler")
def boiler_ruin(k):
    """Its own ruin: the firebox broken, the drum rolled off it and split, the stack down in three."""
    r = random.Random(161); k.soot = .85; k.box((0, .3, 0), (2.7, .6, 4.2), "brick", .03, sides="xXYzZ"); k.soot = .7
    k.lathe([(.82, 0), (.82, 3.0)], (1.0, .8, -1.2), (.2, -.05, 1), "rust", near(k, 14, 9, 6), arc=(.8, 5.4)); fallen_chimney(k, r, -.9, -1.9, 3.6, 120, .3)
    scatter(k, r, 1.4, 2.0, 8, ("brick",), .5)


@build("steam_engine")
def steam_engine(k):
    """A horizontal engine on a poured bed: the cylinder and its valve chest in front, the crosshead guides, the flywheel
    turning at the back, the governor's brass balls spinning on top."""
    hw, hd, h = SIZE["steam_engine"]; k.box((0, .3, 0), (3.6, .6, 7.0), "concrete", .04, sides="xXYzZ")
    k.cyl((-.6, 1.4, .8), (-.6, 1.4, 3.1), .55, "iron", near(k, 14, 9, 6), bevel=.03); k.box((-.6, 2.05, 1.95), (.6, .4, 1.8), "plate", .02)
    for z in (.75, 3.15): k.cyl((-.6, 1.4, z - .05), (-.6, 1.4, z + .05), .62, "iron", near(k, 14, 9, 6))
    for y in (1.2, 1.6): k.bar((-.6, y, .7), (-.6, y, -1.4), .12, .1, "steel")
    k.bar((-.6, 1.4, 2.0), (-.6, 1.4, -1.4), .06, .06, "steel")
    k.moving(SPIN, (.75, 1.95, -2.2), (1, 0, 0), 2.0)
    k.lathe([(1.5, -.12), (1.5, .12), (1.3, .12), (1.3, -.12), (1.5, -.12)], (.75, 1.95, -2.2), (1, 0, 0), "iron", near(k, 24, 14, 8))
    k.cyl((.55, 1.95, -2.2), (.95, 1.95, -2.2), .2, "steel", 8)
    if k.d < 2:
        for i in range(6): a = i * math.pi / 3; k.bar((.75, 1.95, -2.2), (.75, 1.95 + 1.32 * math.sin(a), -2.2 + 1.32 * math.cos(a)), .1, .07, "iron")
    k.still(); k.bar((-.6, 1.95, -2.2), (.75, 1.95, -2.2), .15, .15, "steel")
    for s in (-1, 1): k.box((s * .4 + .2, .9, -2.2), (.3, .6, .6), "iron", .02)
    k.moving(SPIN, (-.6, 2.6, 1.6), (0, 1, 0), 3.0); k.cyl((-.6, 2.25, 1.6), (-.6, 2.9, 1.6), .04, "brass", 6)
    for s in (-1, 1): k.lathe([(0, -.1), (.1, 0), (0, .1)], (-.6 + s * .22, 2.6, 1.6), (0, 1, 0), "brass", 8)
    k.still(); k.pipe([(-.6, 2.25, 2.4), (-.6, 2.7, 2.4), (1.6, 2.7, 2.4), (1.6, .6, 2.4)], .12, "rust", 8)


@ruin("steam_engine")
def steam_engine_ruin(k):
    """Its own ruin: the bed cracked, the cylinder thrown off, half the flywheel standing in its pit, the rest broken off."""
    r = random.Random(171); k.soot = .8; k.box((0, .3, 0), (3.6, .6, 7.0), "concrete", .04, sides="xXYzZ"); k.soot = .7
    k.cyl((-1.2, .55, 1.0), (-.9, .55, 3.2), .55, "iron", near(k, 12, 8, 6))
    k.lathe([(1.5, -.12), (1.5, .12), (1.3, .12), (1.3, -.12), (1.5, -.12)], (.75, 1.95, -2.2), (1, 0, 0), "iron", near(k, 18, 10, 6), arc=(math.pi * .9, math.pi * 1.9))
    k.bar((.2, .7, -.6), (1.4, .7, 1.4), .12, .1, "steel"); scatter(k, r, 1.6, 3.2, 8, ("iron", "concrete"))


def insulator(k, x, y, z, s=1.0):
    if k.d == 2: return
    k.lathe([(.05 * s, 0), (.1 * s, .05 * s), (.1 * s, .1 * s), (.07 * s, .13 * s), (.1 * s, .17 * s), (.04 * s, .26 * s), (0, .27 * s)], (x, y, z), (0, 1, 0), "bone", near(k, 8, 6, 5))


@build("small_pole")
def small_pole(k):
    """A timber pole with a crossarm and two insulators."""
    hw, hd, h = SIZE["small_pole"]; k.cyl((0, 0, 0), (0, h - .1, 0), .14, "timber", near(k, 8, 6, 5), r2=.11)
    k.bar((-.62, h - .45, 0), (.62, h - .45, 0), .12, .12, "timber"); k.bar((-.4, h - .5, 0), (0, h - 1.2, 0), .05, .05, "iron")
    for s in (-1, 1): insulator(k, s * .52, h - .39, 0)


@ruin("small_pole")
def small_pole_ruin(k):
    """Its own ruin: snapped at a man's height, the top lying beside it with its arm."""
    h = SIZE["small_pole"][2]; k.soot = .7; k.cyl((0, 0, 0), (0, 1.3, 0), .14, "timber", near(k, 8, 6, 5), r2=.13)
    k.cyl((.1, .15, .2), (.9, .2, 1.3), .12, "timber", near(k, 8, 6, 5)); k.bar((.2, .1, 1.0), (1.0, .12, .4), .1, .1, "timber")


@build("medium_pole")
def medium_pole(k):
    """An iron pole, tapered, two crossarms of insulators, a lamp on a bracket."""
    hw, hd, h = SIZE["medium_pole"]; k.box((0, .25, 0), (.58, .5, .58), "concrete", .03, sides="xXYzZ"); k.lathe([(.2, 0), (.1, h - .5)], (0, .5, 0), (0, 1, 0), "iron", near(k, 8, 6, 5))
    for y, w in ((h - .4, .95), (h - 1.3, .75)):
        k.bar((-w, y, 0), (w, y, 0), .1, .1, "iron")
        for s in (-1, 1): insulator(k, s * (w - .12), y + .05, 0)
    k.bar((0, h - 3, 0), (0, h - 3, .7), .05, .05, "iron"); k.lamp((0, h - 3.3, .7), .5); pinnacle(k, 0, h - .1, 0, .14)


@ruin("medium_pole")
def medium_pole_ruin(k):
    """Its own ruin: bent over at its foot, the top folded down beside the base."""
    h = SIZE["medium_pole"][2]; k.soot = .6; k.box((0, .25, 0), (.58, .5, .58), "concrete", .03, sides="xXYzZ"); k.lathe([(.2, 0), (.18, 1.4)], (0, .5, 0), (0, 1, 0), "iron", near(k, 8, 6, 5))
    k.bar((0, 1.9, 0), (.4, .3, 1.4), .14, .14, "iron"); k.bar((-.5, .15, 1.5), (.9, .15, 1.2), .08, .08, "iron")


@build("big_pole")
def big_pole(k):
    """A lattice tower for the big lines, its arms reaching out with hanging strings of insulators."""
    hw, hd, h = SIZE["big_pole"]; lattice(k, 0, 0, h - .6, 1.1, .35); pinnacle(k, 0, h - .6, 0, .3)
    for y, w in ((h - 1.2, 1.9), (h - 3.0, 1.5)):
        k.bar((-w, y, 0), (w, y, 0), .14, .14, "iron")
        if k.d < 2:
            for s in (-1, 1): k.bar((s * .3, y - .8, 0), (s * w, y, 0), .06, .06, "iron")
        for s in (-1, 1):
            for i in range(near(k, 2, 1, 1)): insulator(k, s * (w - .15), y - .3 - .27 * i, 0, .9)
    for s in (-1, 1):
        for t in (-1, 1): k.box((s * .42, .18, t * .42), (.36, .36, .36), "concrete", .02, sides="xXYzZ")


@ruin("big_pole")
def big_pole_ruin(k):
    """Its own ruin: the lattice buckled a few metres up, the top hanging folded down its own side."""
    h = SIZE["big_pole"][2]; k.soot = .6; lattice(k, 0, 0, 3.0, 1.1, .95)
    with k.under(at(0, 3.0, 0) @ rot("Z", 150)): lattice(k, 0, 0, 2.8, .95, .7)
    for s in (-1, 1):
        for t in (-1, 1): k.box((s * .42, .18, t * .42), (.36, .36, .36), "concrete", .02, sides="xXYzZ")


@build("electric_mine")
def electric_mine(k):
    """An electric drill: a poured footing, an iron frame braced with pointed arches over the bore, the drill head turning,
    the motor in its box with its insulators, ore going down a chute in front."""
    hw, hd, h = SIZE["electric_mine"]; pad(k, hw, hd, .3); k.box((0, .7, -.4), (3.2, .8, 2.8), "concrete", .03, sides="xXYzZ")
    for sx in (-1, 1):
        for sz in (-1, 1): k.bar((sx * 1.2, 1.1, -.4 + sz * 1.0), (sx * .9, 4.2, -.4 + sz * .7), .16, .16, "iron")
    if k.d < 2:
        for sz in (-1, 1):
            o = k.lancet(0, 1.9, 1.1, 2.6, 3.9, near(k, 7, 3)); zz = -.4 + sz * .85
            for a, b in zip(o[1:-2], o[2:-1]): k.bar(a + V((0, 0, zz)), b + V((0, 0, zz)), .1, .1, "iron", up=(0, 0, 1))
    k.box((0, 4.25, -.4), (2.0, .2, 1.6), "plate", .02); pinnacle(k, 0, 4.35, -.4, .3)
    k.moving(SPIN, (0, 2.5, -.4), (0, 1, 0), 1.6); k.cyl((0, 1.1, -.4), (0, 4.1, -.4), .16, "steel", 8); k.cyl((0, 3.3, -.4), (0, 3.8, -.4), .35, "iron", 8)
    for i in range(3): a = i * 2.09; k.bar((0, 3.55, -.4), (.5 * math.cos(a), 3.55, -.4 + .5 * math.sin(a)), .08, .08, "iron")
    k.still(); k.box((1.6, 1.6, -1.2), (.9, .8, 1.0), "iron", .03)
    for z in (-1.5, -1.2, -.9): insulator(k, 1.6, 2.0, z, .8)
    k.bar((0, 1.1, .9), (0, .3, 2.1), .5, .1, "rust"); heap(k, random.Random(5), 0, 1.75, .45, .3, n=near(k, 3, 1, 0), layers=("lumps",))


@ruin("electric_mine")
def electric_mine_ruin(k):
    """Its own ruin: the frame collapsed across the footing, the drill rod bent, the motor box on its side."""
    hw, hd, h = SIZE["electric_mine"]; r = random.Random(181); rpad(k, hw, hd, .3); k.box((0, .6, -.4), (3.2, .6, 2.8), "concrete", .03, sides="xXYzZ")
    for i in range(4): k.bar((r.uniform(-1.4, 1.4), .95, r.uniform(-1.6, .8)), (r.uniform(-1.4, 1.4), r.uniform(.95, 1.8), r.uniform(-1.6, .8)), .16, .16, "iron")
    k.bar((0, 1.0, -.4), (.8, 2.2, -.1), .16, .16, "steel"); k.box((0, 0, 0), (.9, .8, 1.0), "iron", .03, at(1.5, .7, 1.2) @ rot("Z", 80)); scatter(k, r, hw, hd, 6)


@build("electric_furnace")
def electric_furnace(k):
    """A brick furnace with a glowing pointed mouth, three electrode columns through its roof in brass clamps, the bus bar
    on insulators, a short stack."""
    hw, hd, h = SIZE["electric_furnace"]; pad(k, hw, hd, .2); k.soot = .25; k.box((0, 1.45, -.2), (3.4, 2.5, 3.0), "brick", .04, sides="xXYzZ"); k.soot = 0
    k.box((0, 2.82, -.2), (3.6, .24, 3.2), "iron", .02, sides="xXyYzZ"); k.box((0, .75, 1.32), (1.1, 1.1, .2), "brick", .02)
    o = k.lancet(0, .7, .3, .75, 1.2, near(k, 6, 3, 2)); k.face([p + V((0, 0, 1.43)) for p in o][::-1], "fire", split=False); k.light((0, .8, 1.9), .9, 3, .2)
    for i in range(3): x = -.9 + i * .9; k.cyl((x, 2.9, -.3), (x, 4.6, -.3), .17, "iron", near(k, 8, 6, 5)); k.cyl((x, 3.4, -.3), (x, 3.6, -.3), .25, "brass", near(k, 8, 6, 5)); insulator(k, x, 2.95, -1.1, .9)
    k.bar((-1.1, 4.4, -.3), (1.1, 4.4, -.3), .12, .12, "brass"); chimney(k, 1.25, -1.2, 2.9, 5.2, .2)
    for sx in (-1, 1): pinnacle(k, sx * 1.6, 2.95, 1.2, .26)


@ruin("electric_furnace")
def electric_furnace_ruin(k):
    """Its own ruin: the brick box split open on its hearth, the electrodes fallen across it."""
    hw, hd, h = SIZE["electric_furnace"]; r = random.Random(191); rpad(k, hw, hd, .2)
    with k.under(at(0, 0, -.2)): walls_down(k, r, 1.7, 1.5, 1.3, t=.45)
    k.face([(-1.3, .25, 1.1), (1.3, .25, 1.1), (1.3, .25, -1.5), (-1.3, .25, -1.5)], "fire")
    for i in range(3): k.cyl((-1.4 + i * .9, .6 + i * .15, -1.4), (-.6 + i * .7, .4, 1.2), .17, "iron", near(k, 8, 6, 5))
    heap(k, r, .6, -.4, 1.0, .5, layers=("brick", "lumps")); scatter(k, r, hw, hd, 6, ("brick",), .5)


@build("sonic_fence")
def sonic_fence(k):
    """A fence post: a poured foot, an iron column, the two brass horns that sound down the line either way, a band that
    glows when it is live."""
    hw, hd, h = SIZE["sonic_fence"]; k.box((0, .25, 0), (1.1, .5, 1.1), "concrete", .03, sides="xXYzZ")
    k.lathe([(.28, 0), (.2, .4), (.15, h - 1.3)], (0, .5, 0), (0, 1, 0), "iron", near(k, 10, 8, 5)); k.cyl((0, h - .95, 0), (0, h - .8, 0), .22, "glow", near(k, 10, 8, 5))
    k.box((0, h - .55, 0), (.5, .5, .5), "iron", .03)
    for s in (-1, 1): k.lathe([(.08, 0), (.14, .4), (.38, .85), (.42, .9)], (s * .25, h - .55, 0), (s, 0, 0), "brass", near(k, 12, 8, 5))
    pinnacle(k, 0, h - .3, 0, .2)
    for i in range(near(k, 2, 1, 0)): insulator(k, 0, 1.6 + .3 * i, .22, .7)


@ruin("sonic_fence")
def sonic_fence_ruin(k):
    """Its own ruin: the column snapped above the foot, the head and its horns lying beside it."""
    h = SIZE["sonic_fence"][2]; k.soot = .7; k.box((0, .25, 0), (1.1, .5, 1.1), "concrete", .03, sides="xXYzZ"); k.lathe([(.28, 0), (.2, .4), (.18, 1.1)], (0, .5, 0), (0, 1, 0), "iron", near(k, 10, 8, 5))
    k.cyl((.2, .2, .2), (.4, .3, 1.3), .15, "iron", 8); k.box((0, 0, 0), (.5, .5, .5), "iron", .03, at(-.4, .25, .9) @ rot("Y", 30))
    k.lathe([(.08, 0), (.14, .4), (.38, .85), (.42, .9)], (-.3, .3, .5), (-.6, .2, .8), "brass", near(k, 10, 7, 5))


@build("pipe")
def pipe(k):
    """One length of pipe, repeated down a pipe line: a flanged iron pipe on a concrete saddle."""
    hw, hd, h = SIZE["pipe"]; k.box((0, .08, 0), (.55, .16, .3), "concrete", .02, sides="xXYzZ")
    k.cyl((0, .33, -hd), (0, .33, hd), .2, "rust", near(k, 12, 8, 6), caps=False); k.cyl((0, .33, -hd), (0, .33, -hd + .06), .26, "iron", near(k, 12, 8, 6)); k.box((0, .2, 0), (.5, .08, .18), "iron", .01)


@ruin("pipe")
def pipe_ruin(k):
    """Its own ruin: the length burst and dropped off its saddle."""
    hw, hd, h = SIZE["pipe"]; k.soot = .7; k.box((0, .08, 0), (.55, .16, .3), "concrete", .02, sides="xXYzZ")
    k.lathe([(.2, 0), (.2, .55)], (.05, .2, -.27), (.15, -.15, 1), "rust", near(k, 10, 7, 5), arc=(.6, 5.2))


# ------------------------------------------------------------------------------------------------ writing and checking

EXTRA = {"bunker_roof"}   # pieces that are not war kinds of their own


def budget(name):
    """Triangles per level (near, middle, far) from check_assets.PLACE_CLASS: the plan X 8.5 budgets; ruins half."""
    return ca.place_budget(name)


def check_written(names):
    """Fails the run if any written file breaks the place check (the same one check_assets runs)."""
    bad = ca.check_places(kit.PLACES, only=[n for n in names] + [n + "_ruin" for n in names if KINDS[n][1]])
    for p in bad: print("FAIL", p, flush=True)
    return not bad


# ------------------------------------------------------------------------------------------------ pictures (Cycles on the processor, shapes on grey)

def merge(dst, src, m):
    r = m.to_3x3()
    for pts, layer, wear, uv, normals, part, step, soot, turn in src.faces: dst.faces.append(([m @ p for p in pts], layer, wear, uv, None if normals is None else [(r @ n).normalized() for n in normals], part, step, soot, turn))


def kit_of(fn, d=0):
    k = Kit(d); fn(k); return k


def whole(name):
    """The near level as the game draws it: the bunker with its roof on."""
    k = kit_of(KINDS[name][0])
    if name == "bunker": merge(k, kit_of(KINDS["bunker_roof"][0]), I)
    return k


def bounds(k):
    P = [p for f in k.faces for p in f[0]]; return V([min(p[i] for p in P) for i in range(3)]), V([max(p[i] for p in P) for i in range(3)])


def rising(k, built):
    """What the shader shows while it goes up (place_common.glsl placeThere): courses below Built of the height, the work's
    scaffold round it as high as the work (PlacesPart.Extras)."""
    lo, hi = bounds(k); top = built * hi.y; out = Kit(0)
    for f in k.faces:
        c = sum(f[0], V((0, 0, 0))) / len(f[0])
        if c.y <= top: out.faces.append(f)
    sc = kit_of(bb.KINDS["bastion_scaffold"][0]); w, d = hi.x - lo.x, hi.z - lo.z; nx, nz, ny = max(1, int(w / 2.5)), max(1, int(d / 2.5)), max(1, math.ceil((min(hi.y, top + 2) - .8) / 2)); mid = (lo + hi) / 2
    for y in range(ny):
        for i in range(nx): x = mid.x + (i - (nx - 1) / 2) * 2.5; merge(out, sc, at(x, y * 2, hi.z + .15)); merge(out, sc, at(x, y * 2, lo.z - .15) @ rot("Y", 180))
        for i in range(nz): z = mid.z + (i - (nz - 1) / 2) * 2.5; merge(out, sc, at(hi.x + .15, y * 2, z) @ rot("Y", 90)); merge(out, sc, at(lo.x - .15, y * 2, z) @ rot("Y", -90))
    return out


def broken(k, seed=3):
    """Half health as the shader shows it: broken from the top down in crooked blocks, scorched, rubble at its foot."""
    lo, hi = bounds(k); r = random.Random(seed); out = Kit(0); H = hi.y
    for f in k.faces:
        c = sum(f[0], V((0, 0, 0))) / len(f[0]); cut = H * (.55 + .14 * math.sin(c.x * .8 + 1) + .1 * math.sin(c.z * 1.3)) - .5 * (int(c.x / 1.6) % 2)
        if c.y > cut or (c.y > H * .3 and r.random() < .06): continue
        pts, layer, wear, uv, normals, part, step, soot, turn = f; out.faces.append((pts, layer, max(wear, .75) if c.y > max(cut - 1.2, H * .45) else wear, uv, normals, part, step, soot, turn))
    if H > 4:
        rb = kit_of(bb.KINDS["bastion_rubble"][0]); n = max(1, int((hi.x - lo.x) / 5))
        for i in range(n): merge(out, rb, at((i - (n - 1) / 2) * 4.6, 0, hi.z * .6) @ rot("Y", i * 70))
    return out


def stage(dusk=False):
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 16; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 3
    sc.render.threads_mode = "FIXED"; sc.render.threads = 8; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
    w = bpy.data.worlds.new("sky"); w.use_nodes = True; bg = w.node_tree.nodes["Background"]; bg.inputs[0].default_value = (.20, .21, .26, 1) if dusk else (.55, .56, .58, 1); bg.inputs[1].default_value = .35 if dusk else .8; sc.world = w
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 1.4 if dusk else 4.2; sun.data.color = (1, .55, .32) if dusk else (1, .97, .92); sun.data.angle = .02
    sun.rotation_euler = (math.radians(84 if dusk else 55), 0, math.radians(-120 if dusk else 40)); sc.collection.objects.link(sun)
    bpy.ops.mesh.primitive_plane_add(size=600); g = bpy.context.active_object; gm = bpy.data.materials.new("grey"); gm.use_nodes = True; gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.30, .30, .30, 1); gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .95; g.data.materials.append(gm)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; return cam


def clear(keep):
    for o in list(bpy.context.scene.objects):
        if o.name not in keep: bpy.data.objects.remove(o)


def label(text, x, y, size=1.0):
    cu = bpy.data.curves.new("t", "FONT"); cu.body = text; cu.size = size; cu.align_x = "CENTER"; o = bpy.data.objects.new("t:" + text, cu); o.location = (x, y, .03)
    m = bpy.data.materials.new("lab"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (.95, .95, .92, 1); b.inputs["Emission Color"].default_value = (1, 1, 1, 1); b.inputs["Emission Strength"].default_value = .6
    cu.materials.append(m); bpy.context.scene.collection.objects.link(o); return o


def lamps(k, at_=(0, 0, 0), scale=1.0):
    for x, y, z, s, rad, _ in k.lights:
        l = bpy.data.objects.new("lamp", bpy.data.lights.new("lamp", "POINT")); l.data.energy = 600 * s * scale; l.data.color = (1, .62, .3); l.data.shadow_soft_size = .15
        l.location = (x + at_[0], -(z + at_[2]), y + at_[1]); bpy.context.scene.collection.objects.link(l)


def man(x, z):
    bpy.ops.mesh.primitive_cylinder_add(radius=.22, depth=1.8, vertices=12, location=(x, -z, .9)); return bpy.context.active_object


def rts(cam, focus, width=115.0, res=(1600, 900)):
    """The game's normal battle view (PlayApp LineWidth 115 m; PlayCamera 46 degrees down at that width; 18 degree lens)."""
    pitch = 42 + math.log(width / 70) / math.log(1100 / 70) * 22; fov = math.radians(18); aspect = res[0] / res[1]; dist = width / 2 / (math.tan(fov / 2) * aspect)
    h = V((11.5, -9.5, 0)).normalized(); f = V((focus[0], -focus[2], focus[1])); cam.location = f + h * dist * math.cos(math.radians(pitch)) + V((0, 0, dist * math.sin(math.radians(pitch))))
    cam.rotation_euler = (f - cam.location).to_track_quat("-Z", "Y").to_euler(); cam.data.sensor_fit = "VERTICAL"; cam.data.sensor_height = 24.0; cam.data.lens = 12.0 / math.tan(fov / 2); cam.data.clip_end = 3000
    sc = bpy.context.scene; sc.render.resolution_x, sc.render.resolution_y = res


def snap(path):
    bpy.context.scene.render.filepath = path; bpy.ops.render.render(write_still=True); print("render:", path, flush=True)


def shoot(cam, path, target, az, el, width, res):
    cam.data.sensor_fit = "AUTO"; bb.shoot(cam, path, target, az, el, width, res); print("render:", path, flush=True)


def front34(cam, mats, name, path, card=False):
    """Front three-quarter, a little from above. card (v0.1.1): square, the whole building in the frame, no man beside it (card_stage gives the clear background)."""
    k = whole(name); lo, hi = bounds(k); o = to_mesh(k, name, mats); m = None if card else man(hi.x + .8, hi.z - .3)
    if card: w = max(math.hypot(hi.x - lo.x, hi.z - lo.z), (hi.y - lo.y) * 1.3, 3.0) * 1.08; shoot(cam, path, ((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2), 32, 24, w, (768, 768))
    else: w = max(hi.x - lo.x + 3, (hi.z - lo.z) * .9, (hi.y - lo.y) * 1.5, 4.0) * 1.12; shoot(cam, path, ((lo.x + hi.x) / 2, (lo.y + hi.y) / 2 * .8, (lo.z + hi.z) / 2), 32, 24, w, (1200, 860))
    bpy.data.objects.remove(o)
    if m: bpy.data.objects.remove(m)


def card_stage():
    """v0.1.1 (A4): the cards' stage. No ground, a see-through background and plain even light, so the shape reads (the owner, 6 Dec 2026)."""
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 16; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 3; sc.render.film_transparent = True
    sc.render.threads_mode = "FIXED"; sc.render.threads = 8; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
    w = bpy.data.worlds.new("even"); w.use_nodes = True; bg = w.node_tree.nodes["Background"]; bg.inputs[0].default_value = (.8, .8, .8, 1); bg.inputs[1].default_value = 1.1; sc.world = w
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 2.6; sun.data.color = (1, .98, .95); sun.data.angle = math.radians(2); sun.rotation_euler = (math.radians(40), 0, math.radians(30)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; return cam


def to_mesh(k, name, mats, at_=(0, 0, 0)):
    return bb.to_mesh(k, name, mats, at_)


def stages(cam, mats, name, path):
    """Being built (a quarter, half and three quarters up, scaffold round it: plan X 8.4), built, damaged (half health), and its
    own ruin, side by side and labelled."""
    k = whole(name); lo, hi = bounds(k); w = max(hi.x - lo.x, hi.z - lo.z, 3.0) + 3.5; made = []
    ruin_k = kit_of(KINDS[name][1]) if KINDS[name][1] else Kit(0)
    row = (("built 1/4", rising(k, .25)), ("built 1/2", rising(k, .5)), ("built 3/4", rising(k, .75)), ("built", k), ("damaged", broken(k)), ("ruin", ruin_k))
    for i, (txt, kk) in enumerate(row):
        x = (i - (len(row) - 1) / 2) * w; made.append(to_mesh(kk, f"{name}{i}", mats, (x, 0, 0))); made.append(label(txt, x, -(hi.z + 1.6), max(.6, w * .07)))
    shoot(cam, path, (0, (hi.y - lo.y) * .32, 0), 18, 30, max(len(row) * w + 1, 3.4 * hi.y), (2400, 560))
    for o in made: bpy.data.objects.remove(o)


def standin(hw, hd, h, x=0.0):
    """WarYard's box for the kind (a pad and one coloured box), for 'beside the box it replaces'."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, 0, h / 2)); b = bpy.context.active_object; b.scale = (2 * hw * .95, 2 * hd * .95, h)
    m = bpy.data.materials.new("box"); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.36, .30, .22, 1); b.data.materials.append(m); return b


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    pics = opt("--pics"); rnd = opt("--round", "1"); what = argv[0] if argv else "build"; names = [a for a in argv if a in KINDS] or [n for n in ORDER if n in KINDS]
    if what == "card" and not pics: pics = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(HERE))), "assets", "ui", "cards")
    if what == "build":
        for n in names:
            f, fr = KINDS[n]; kit.write(n, f)
            if fr: kit.write(n + "_ruin", fr)
            if n == "bunker": kit.write("bunker_roof", KINDS["bunker_roof"][0])
        ok = check_written([n for n in names if n not in EXTRA]); sys.stdout.flush(); os._exit(0 if ok else 1)
    os.makedirs(pics, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "kitshot":
        cam = stage(); mats = bb.materials(); objs = []
        for nm, x, z in (("bastion_hall", 0, 0), ("bastion_chimney", 6.5, -6.0)): objs.append(to_mesh(kit_of(bb.KINDS[nm][0]), nm, mats, (x, 0, z)))
        man(4, 3); rts(cam, (2, 2, -4)); snap(os.path.join(pics, f"r{rnd}_kit_rtscam.png")); rts(cam, (2, 3, -4), 40); snap(os.path.join(pics, f"r{rnd}_kit_rtscam_close.png"))
    elif what == "anchor":
        n = "ammo_works"; hw, hd, h = SIZE[n]; cam = stage(); mats = bb.materials(); k = kit_of(KINDS[n][0]); o = to_mesh(k, n, mats); man(hw + 1, hd - .5)
        rts(cam, (0, 2, 0)); snap(os.path.join(pics, f"{n}_r{rnd}_rtscam.png")); rts(cam, (0, 3, 0), 45); snap(os.path.join(pics, f"{n}_r{rnd}_rtscam_close.png"))
        shoot(cam, os.path.join(pics, f"{n}_r{rnd}_front34.png"), (0, 3.6, 0), 32, 22, 26, (1400, 1000))
        b = standin(hw, hd, h, 22.0); shoot(cam, os.path.join(pics, f"{n}_r{rnd}_beside_box.png"), (11, 3, 0), 20, 26, 46, (1800, 900)); bpy.data.objects.remove(b)
        bpy.ops.wm.read_factory_settings(use_empty=True); cam = stage(True); mats = bb.materials(); to_mesh(k, n, mats); lamps(k); man(hw + 1, hd - .5)
        for m in mats:
            nd = m.node_tree.nodes.get("Principled BSDF")
            if m.name in ("glow", "fire"): nd.inputs["Emission Strength"].default_value = 6.0
        shoot(cam, os.path.join(pics, f"{n}_r{rnd}_dusk.png"), (0, 3.6, 0), 28, 16, 28, (1400, 1000))
    elif what == "render":
        cam = stage(); mats = bb.materials()
        for n in names:
            if n in EXTRA: continue
            front34(cam, mats, n, os.path.join(pics, f"{n}_r{rnd}_front34.png")); stages(cam, mats, n, os.path.join(pics, f"{n}_r{rnd}_stages.png"))
            if n == "ship": o = to_mesh(kit_of(KINDS[n][0]), n, mats); rts(cam, (0, 4, 0)); snap(os.path.join(pics, f"{n}_r{rnd}_rtscam.png")); bpy.data.objects.remove(o)
    elif what == "card":
        cam = card_stage(); mats = bb.materials()
        for n in names:
            if n not in EXTRA: front34(cam, mats, n, os.path.join(pics, f"building.{n}.png"), card=True)
    elif what == "base":
        cam = stage(); mats = bb.materials(); x = z = 0.0; row = 0.0; at_ = {}
        for n in [m for m in ORDER if m != "ship" and m in KINDS]:
            hw, hd, h = SIZE[n]
            if x + 2 * hw > 70: x = 0.0; z += row + 6; row = 0.0
            at_[n] = (x + hw - 35, 0, -(z + hd) + 22); x += 2 * hw + 5; row = max(row, 2 * hd)
        for n, p in at_.items(): to_mesh(kit_of(KINDS[n][0]), n, mats, p)
        to_mesh(kit_of(KINDS["ship"][0]), "ship", mats, (55, 0, -5)); rts(cam, (12, 3, -8), 115); snap(os.path.join(pics, f"base_r{rnd}_rtscam.png")); rts(cam, (-15, 3, 5), 60); snap(os.path.join(pics, f"base_r{rnd}_rtscam_close.png"))
    sys.stdout.flush(); os._exit(0)


ORDER = ["ammo_works", "ship", "mine", "farm", "depot", "repair_depot", "hand_furnace", "bunker", "hospital", "gun_works", "howitzer_pit", "mortar_pit", "fitting_hall",
         "listening_post", "offshore_pump", "boiler", "steam_engine", "small_pole", "medium_pole", "big_pole", "electric_mine", "electric_furnace", "sonic_fence", "pipe"]

if __name__ == "__main__": main()
