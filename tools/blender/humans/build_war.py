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
lettering or crewless turrets: men defend the buildings (v0.3.4: the gun tower's ring has a gunner).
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


def wall(k, f, L, y0, y1, arches, layer="concrete", back="glow", depth=.32, x0=None, segs=None):
    """A flat wall in frame f with pointed openings; back None leaves them open, a list gives one per arch (left to right).
    The far level keeps flat panes."""
    x0 = -L if x0 is None else x0; arches = sorted(arches)
    if k.d == 2:
        with k.under(f):
            k.face([(x0, y0, 0), (L, y0, 0), (L, y1, 0), (x0, y1, 0)], layer)
            for i, (cx, w, sill, spring, apex) in enumerate(arches):
                b = back[i] if isinstance(back, (list, tuple)) else back; k.face([(cx - w / 2, sill, .03), (cx + w / 2, sill, .03), (cx + w / 2, (spring + apex) / 2, .03), (cx - w / 2, (spring + apex) / 2, .03)], b or "iron", split=False)
        return
    k.arch_wall(f, x0, L, y0, y1, arches, layer, depth, reveal="concrete", back=back, rim="iron", rim_w=.10, rim_out=.05, segs=segs)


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


# ------------------------------------------------------------------------------------------------ v0.1.2 (warrenart, plan B17 5): the buildings men go into
# The Block (build_homes.py), the ammunition works, gun works, fitting hall and repair depot: their windows open as loopholes (the glass gone,
# the sills down to a man's chest), the walls given their inner faces and thickness for the cutaway, iron galleries round the machines at
# the windows with iron stairs up to them. The exteriors the owner approved stay as they were otherwise. Their rooms, doorways, stairs and
# windows are named as they are built (tools/blender/rooms.py) and written as assets/places/rooms/<kind>.rooms.json by the same run.

import rooms as RM  # noqa: E402  (tools/blender/rooms.py)

ENTER = ("ammo_works", "gun_works", "fitting_hall", "repair_depot")
LOW_SILL = 1.15   # a window men fire from: its sill at a standing man's chest


def open_lancets(L, y0, y1, bay=5.0, w=1.0, skip=(), sill=LOW_SILL):
    """lancets() with the sill brought down to a man's chest: the windows of a building men go into."""
    n = max(1, round(2 * L / bay)); b = 2 * L / n; hh = y1 - y0
    return [(-L + b * (i + .5), min(w, b * .3), max(y0 + .05, sill), max(sill + .6, y0 + .70 * hh), y0 + .87 * hh) for i in range(n) if i not in skip]


def inner_face(k, f, L, y0, y1, arches, depth=.32, layer="concrete", segs=None):
    """The wall's inside face, its thickness behind the outside one, with the same openings: what the cutaway shows of a wall."""
    if k.d == 2: return
    n = (7, 3, 1)[k.d] if segs is None else max(1, min(segs, (7, 3, 1)[k.d])); arches = sorted(arches); z = -depth
    with k.under(f):
        q = lambda a, b, c, d: k.face([(b, c, z), (a, c, z), (a, d, z), (b, d, z)], layer)
        edges = [-L] + [x for c, w, *_ in arches for x in (c - w / 2, c + w / 2)] + [L]
        for i in range(0, len(edges), 2):
            if edges[i + 1] - edges[i] > 1e-4: q(edges[i], edges[i + 1], y0, y1)
        for cx, w, sill, spring, apex in arches:
            if sill > y0 + 1e-4: q(cx - w / 2, cx + w / 2, y0, sill)
            o = k.lancet(cx, w, sill, spring, apex, n)
            for a, b in zip(o[1:-1], o[2:-1]): k.face([(b.x, b.y, z), (a.x, a.y, z), (a.x, y1, z), (b.x, y1, z)], layer)


def deck(k, x0, x1, z0, z1, y, edge=True):
    """An iron grate walk at height y, its edge on an iron angle."""
    k.box(((x0 + x1) / 2, y - .03, (z0 + z1) / 2), (x1 - x0, .06, z1 - z0), "grate", 0, sides="yY")
    if edge and k.d == 0:
        for (ax, az), (bx, bz) in (((x0, z0), (x1, z0)), ((x0, z1), (x1, z1)), ((x0, z0), (x0, z1)), ((x1, z0), (x1, z1))): k.bar((ax, y - .09, az), (bx, y - .09, bz), .06, .12, "iron")


def rail(k, a, b, y):
    """A railing along a gallery's open edge: posts and two rails."""
    if k.d == 2: return
    a, b = V((a[0], y, a[1])), V((b[0], y, b[1])); n = max(1, int(round((b - a).length / 1.5)))
    for i in range(n + 1): p = a.lerp(b, i / n); k.bar(p, p + V((0, 1.0, 0)), .05, .05, "iron")
    for h in ((1.0, .5) if k.d == 0 else (1.0,)): k.bar(a + V((0, h, 0)), b + V((0, h, 0)), .05, .05, "iron")


def posts(k, pts, y0, y1):
    """Iron columns carrying a gallery."""
    for x, z in pts: k.bar((x, y0, z), (x, y1 - .1, z), .12, .12, "iron")


def iron_stair(k, a, b, w=.9):
    """An iron stair from a (its foot) up to b: treads and two stringers."""
    a, b = V(a), V(b); d = b - a; run = V((d.x, 0, d.z)); side = run.normalized().cross(V((0, 1, 0))) * (w / 2); n = max(3, int(round(d.y / .22)))
    if k.d == 2: k.bar(a, b, w, .1, "iron"); return
    for s in (-1, 1): k.bar(a + side * s, b + side * s, .06, .2, "iron")
    for i in range(1, n + 1):
        c = a + d * (i / n) - V((0, .02, 0)) - run.normalized() * (run.length / n / 2); k.box((0, 0, 0), (w, .04, run.length / n + .04), "grate", 0, Matrix.Translation(c) @ Matrix.Rotation(math.atan2(run.x, run.z), 4, "Y"), sides="yY")


def windows_of(M, room, sides_arches, floor_y, sill_of, keep=lambda nm, x, f: True, depth=.32):
    """Each window of the given walls as a window of the room: a man stands 0.6 m in from the wall's inside, the sill above his floor."""
    for nm, f, L, arches in sides_arches:
        for cx, w, sill, spring, apex in arches:
            if not keep(nm, cx, f) or sill_of(sill) < .1: continue   # an opening down to the floor is a doorway, not a window
            p = f @ V((cx, (sill + spring) / 2, -depth / 2)); o = f.to_3x3() @ V((0, 0, 1)); st = f @ V((cx, floor_y, -depth - .6))
            M.window(room, p, (o.x, o.z), sill_of(sill), 50, stand=(st.x, floor_y, st.z))


def rect(x0, x1, z0, z1): return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]


def corners(M, room, x0, x1, z0, z1, y, inset=.6):
    for x, z in ((x0 + inset, z0 + inset), (x1 - inset, z1 - inset)): M.slot(room, (x, y, z), math.atan2(-x, -z), "corner")


def inside_hall(k, HW, HD, eh, z0, arches, gy, gallery, stair, door, machines):
    """The inside of a hall men go into: inner faces, a U of iron gallery (back and both ends) at gy over the floor, an iron stair, the machines,
    lamps that light it at night; and its rooms: the floor, the gallery. arches: {side: arches}; gallery: (back depth, left end to z, right end to z);
    stair: (foot, top); door: (x, z, w, h) of its way in."""
    M = RM.at(k); y0 = .3; fl = M.floor(y0); gl = M.floor(gy); sa = [(nm, f, L, arches[nm]) for nm, f, L in sides(HW, HD, z0)]
    gd, lz, rz = gallery; bz0, bz1 = z0 - HD + .35, z0 - HD + .35 + gd
    if k.d < 2:
        for nm, f, L, arcs in sa: inner_face(k, f, L, y0, eh, arcs)
        deck(k, -HW + .35, HW - .35, bz0, bz1, gy); deck(k, -HW + .35, -HW + 1.45, bz1, lz, gy); deck(k, HW - 1.45, HW - .35, bz1, rz, gy)
        rail(k, (-HW + 1.45, bz1), (HW - 1.45, bz1), gy); rail(k, (-HW + 1.45, bz1), (-HW + 1.45, lz), gy); rail(k, (HW - 1.45, bz1), (HW - 1.45, rz), gy)
        if k.d == 0: rail(k, (-HW + .35, lz), (-HW + 1.45, lz), gy); rail(k, (HW - .35, rz), (HW - 1.45, rz), gy)
        posts(k, [(x, bz1) for x in (-HW + 1.45, -HW / 3, HW / 3, HW - 1.45)] + [(-HW + 1.45, (bz1 + lz) / 2), (-HW + 1.45, lz), (HW - 1.45, rz)], y0, gy)
        iron_stair(k, *stair); machines(k)
        for x in (-HW / 2, HW / 2): k.light((x, eh - .6, z0), .7, 7.0, .5)
        k.light((0, gy + 1.6, bz1), .5, 5.0, .5)
    floor = M.room("floor", fl, (0, y0, z0), rect(-HW + .35, HW - .35, z0 - HD + .35, z0 + HD - .35))
    gal = M.room("gallery", gl, (0, gy, (bz0 + bz1) / 2), [(-HW + .35, bz0), (HW - .35, bz0), (HW - .35, rz), (HW - 1.45, rz), (HW - 1.45, bz1), (-HW + 1.45, bz1), (-HW + 1.45, lz), (-HW + .35, lz)])
    x, z, w, h = door; M.door(floor, -1, (x, y0, z), w, h)
    M.slot(floor, (x + w / 2 + .6, y0, z - 1.0), math.pi, "door"); M.slot(floor, (x - w / 2 - .6, y0, z - 1.0), math.pi, "door")
    corners(M, floor, -HW + .35, HW - .35, z0 - HD + .35 + gd, z0 + HD - .35, y0); corners(M, gal, -HW + .35, HW - .35, bz0, bz1, gy, .45)
    windows_of(M, floor, sa, y0, lambda s: s - y0)
    def on_gallery(nm, cx, f):
        p = f @ V((cx, 0, 0))
        return nm == "back" or (nm == "left" and p.z <= lz - .3) or (nm == "right" and p.z <= rz - .3)
    windows_of(M, gal, sa, gy, lambda s: max(.9, s - gy), on_gallery)
    a, b = V(stair[0]), V(stair[1]); M.stair(floor, gal, [a, (a + b) / 2, b])
    return M


# ------------------------------------------------------------------------------------------------ the buildings (plan X 8.6 order)

@build("ammo_works")
def ammo_works(k):
    """The style anchor. A hall of three bays: shells go out of the pointed loading door in front, coal and powder come in at
    the hopper on the right end; two chimneys in rank; a louvred lantern on the ridge lets the fumes out."""
    hw, hd, h = SIZE["ammo_works"]; HW, HD, eh, ry = hw - .9, hd - .9, 4.4, h - .65; b = 2 * HW / 3
    pad(k, hw, hd); win = lambda c: (c, 1.0, LOW_SILL, 3.15, 3.95)   # v0.1.2 (warrenart): open loopholes, sills at a man's chest
    arches = {"front": [win(-b), (0, 2.8, .3, 2.0, 3.9), win(b)], "back": open_lancets(HW, .3, eh), "left": open_lancets(HD, .3, eh), "right": open_lancets(HD, .3, eh)}
    shell(k, HW, HD, eh, given=arches, backs={n: None for n in arches})
    def machines(k):   # the filling presses and the benches the shells are packed on
        for x in (-3.2, 3.2):
            k.box((x, .75, -.4), (2.4, .9, 1.0), "timber", .02); k.box((x, 1.25, -.4), (2.5, .1, 1.1), "plate", .01)
            if k.d == 0:
                for i in range(4): k.lathe([(0, 0), (.09, 0), (.09, .38), (0, .52)], (x - .9 + i * .6, 1.3, -.4), (0, 1, 0), "brass", 6)
        k.box((0, .8, -1.6), (1.4, 1.0, 1.2), "iron", .03); k.cyl((0, 1.3, -1.6), (0, 2.6, -1.6), .32, "steel", near(k, 10, 6, 4)); k.box((0, 2.75, -1.6), (1.6, .3, .5), "iron", .02)
    inside_hall(k, HW, HD, eh, 0.0, arches, 2.3, (1.1, HD - 1.6, HD - 3.6), ((HW - .9, .3, HD - .8), (HW - .9, 2.3, HD - 3.6)), (0, HD, 2.8, 3.6), machines)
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
        HW, HD = 3.6, 4.0; arches = {"left": [(-1.2, 1.4, .3, 1.6, 2.5), (1.8, 1.4, .3, 1.6, 2.5)], "front": open_lancets(HW, .3, 3.3, 2.6, skip=(1,)), "back": open_lancets(HW, .3, 3.3, 2.6), "right": open_lancets(HD, .3, 3.3, 2.6)}
        shell(k, HW, HD, 3.3, bay=2.6, given=arches, backs={n: None for n in arches}, pd=.75, pw=.5)   # v0.1.2 (warrenart): the shutters and glass open
        for nm, f, L in sides(HW, HD): inner_face(k, f, L, .3, 3.3, arches[nm])
        if k.d < 2:   # inside: the forge and anvil, a bench, and a loft over the back half on an iron stair
            k.box((1.9, .75, -2.6), (1.4, .9, 1.4), "brick", .03); k.box((1.9, 1.22, -2.6), (.9, .06, .9), "fire", 0, sides="Y"); k.box((.6, .55, -1.2), (.5, .5, .3), "iron", .02); k.box((.6, .9, -1.2), (.8, .2, .3), "steel", .01)
            k.box((-2.6, .75, 1.5), (.9, .9, 2.4), "timber", .02); deck(k, -HW + .35, HW - .35, -HD + .35, -.6, 2.35); rail(k, (-HW + .35, -.6), (HW - 1.4, -.6), 2.35)
            posts(k, [(-HW + .9, -.6), (0, -.6)], .3, 2.35); iron_stair(k, (HW - .9, .3, 2.0), (HW - .9, 2.35, -.6)); k.light((0, 2.0, 1.2), .5, 5.0, .5)
        roof(k, HW, HD, 3.3, h, o=.3); chimney(k, 2.2, -2.0, roof_y(HD, 3.3, h, -2.0) - .5, 8.4, .32)
        f = at(0, 0, HD); door(k, f, 0, 1.3, 2.1); band(k, f, 0, 2.75, 2.2, .24); valve(k, f, 1.4)
        for i in range(near(k, 3, 2, 0)): k.cyl((-2.6 + i * .7, .3, HD + .45), (-2.6 + i * .7, 1.2, HD + .45), .28, "rust", 10)
    M = RM.at(k); fl, lf = M.floor(.3), M.floor(2.35); o = at(2.45, 0, 0); sa = [(nm, o @ f, L, arches[nm]) for nm, f, L in sides(HW, HD)]
    shop = M.room("floor", fl, (2.45, .3, 0), rect(2.45 - HW + .35, 2.45 + HW - .35, -HD + .35, HD - .35)); loft = M.room("gallery", lf, (2.45, 2.35, -2.3), rect(2.45 - HW + .35, 2.45 + HW - .35, -HD + .35, -.6))
    M.door(shop, -1, (2.45, .3, HD), 1.3, 2.1)
    for z in (-1.2, 1.8): M.door(shop, -1, (2.45 - HW, .3, z), 1.4, 2.2)   # the wide hatches onto the bay
    windows_of(M, shop, sa, .3, lambda s: max(0.0, s - .3), keep=lambda nm, x, f: nm != "left"); windows_of(M, loft, sa, 2.35, lambda s: max(.3, s - 2.35), keep=lambda nm, x, f: nm == "back")
    corners(M, shop, 2.45 - HW + .35, 2.45 + HW - .35, -.2, HD - .35, .3); corners(M, loft, 2.45 - HW + .35, 2.45 + HW - .35, -HD + .35, -.6, 2.35, .4)
    M.stair(shop, loft, [(2.45 + HW - .9, .3, 2.0), (2.45 + HW - .9, 1.3, .7), (2.45 + HW - .9, 2.35, -.6)])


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
    front = [(-1.5 * b, 1.1, LOW_SILL, 4.0, 5.0), (-.5 * b - .9, .9, LOW_SILL, 4.0, 4.9), (0, 4.4, .3, 3.5, 5.15), (.5 * b + .9, .9, LOW_SILL, 4.0, 4.9), (1.5 * b, 1.1, LOW_SILL, 4.0, 5.0)]   # v0.1.2 (warrenart): open
    arches = {"front": front, "back": open_lancets(HW, .3, eh, b), "left": open_lancets(HD, .3, eh, b), "right": open_lancets(HD, .3, eh, b)}
    shell(k, HW, HD, eh, z0=z0, bay=b, given=arches, backs={n: None for n in arches}, tips={"front": False})
    def machines(k):   # the barrel lathe on its long iron bed, a gun carriage being fitted, the forge block
        k.box((0, .7, z0 - .8), (9.0, .8, 1.0), "iron", .03); k.box((-3.6, 1.35, z0 - .8), (1.2, .5, .9), "steel", .02)
        k.lathe([(.3, 0), (.32, 1.2), (.22, 1.5), (.18, 5.4), (.12, 5.4)], (-2.9, 1.4, z0 - .8), (1, 0, 0), "steel", near(k, 12, 8, 5))
        k.box((4.5, .55, z0 + 1.6), (2.2, .5, 1.4), "plate", .02); k.cyl((3.8, .55, z0 + 2.3), (5.2, .55, z0 + 2.3), .5, "iron", near(k, 12, 8, 5))
        k.box((-6.2, .8, z0 + 1.9), (1.6, 1.0, 1.4), "brick", .03); k.box((-6.2, 1.35, z0 + 1.9), (1.0, .1, .8), "fire", 0, sides="Y")
    inside_hall(k, HW, HD, eh, z0, arches, 2.9, (1.1, z0 + HD - 3.8, z0 + HD - 1.6), ((-HW + .9, .3, z0 + HD - .8), (-HW + .9, 2.9, z0 + HD - 3.8)), (0, z0 + HD, 4.0, 3.4), machines)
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
    arches = {"front": arcade, "back": open_lancets(HW, .3, eh, b), "left": open_lancets(HD, .3, eh, b), "right": open_lancets(HD, .3, eh, b)}   # v0.1.2 (warrenart): open loopholes
    shell(k, HW, HD, eh, bay=b, given=arches, backs={n: None for n in arches}, pd=.75)
    sa = [(nm, f, L, arches[nm]) for nm, f, L in sides(HW, HD)]
    for nm, f, L, arcs in sa: inner_face(k, f, L, .3, eh, arcs)
    M = RM.at(k); fl = M.floor(.3); room = M.room("floor", fl, (0, .3, 0), rect(-HW + .35, HW - .35, -HD + .35, HD - .35))
    for c in (-b, 0, b): M.door(room, -1, (c, .3, HD), 2.6, 2.9)
    windows_of(M, room, sa, .3, lambda s: max(.9, s - .3)); corners(M, room, -HW + .35, HW - .35, -HD + 1.0, HD - 1.3, .3)
    if k.d < 2: k.light((0, eh - .5, 0), .6, 6.0, .5)
    roof(k, HW, HD, eh, h)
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


@build("advanced_furnace")
def advanced_furnace(k):
    """v0.1.2 (warart; power is gone): the coal-fired steel furnace. A tall square brick furnace bound in iron, a firebox in front
    behind an iron door whose slot glows while it works, a coal chute from a hopper on the right into the firebox, a tapping spout
    on the left over the ingot trough where the steel bars stack (they show what it holds), a tall stack behind. No mast."""
    hw, hd, h = SIZE["advanced_furnace"]; pad(k, hw, hd, .2); HW, z0, z1, top = 1.45, -1.85, .75, 4.3; zc = (z0 + z1) / 2; D = z1 - z0
    k.soot = .2; k.box((0, .2 + (top - .2) / 2, zc), (2 * HW, top - .2, D), "brick", .04, sides="xXYzZ")
    k.soot = .45; k.box((0, top + .45, zc - .15), (2 * HW - .5, .9, D - .6), "brick", .03, sides="xXYzZ"); k.soot = 0
    k.box((0, top + .06, zc), (2 * HW + .14, .14, D + .14), "iron", .02, sides="xXyYzZ"); k.box((0, top + .93, zc - .15), (2 * HW - .36, .1, D - .46), "plate", .02, sides="xXyYzZ")
    # stepped buttresses on the corners, iron tie rods and corner straps
    for sx in (-1, 1):
        for sz, zz in ((-1, z0), (1, z1)):
            x = sx * HW; k.box((x + sx * .08, 1.1, zz + sz * .08), (.6, 1.8, .6), "brick", .03, sides="xXYzZ")
            if k.d == 2: continue
            k.box((x + sx * .02, 2.6, zz + sz * .02), (.46, 1.2, .46), "brick", .03, sides="xXYzZ")
            k.box((x + sx * .02, 3.28, zz + sz * .02), (.52, .16, .52), "concrete", .02, sides="xXyYzZ"); pinnacle(k, x + sx * .02, 3.36, zz + sz * .02, .3)
            k.bar((x + sx * .3, .25, zz + sz * .3), (x + sx * .26, 1.95, zz + sz * .26), .07, .07, "iron")
    for y in near(k, (1.35, 2.75, 3.75), (1.35, 3.75), ()):
        for sz, zz in ((-1, z0), (1, z1)): k.box((0, y, zz + sz * .04), (2 * HW - .7, .1, .08), "iron", .01, sides="xXyYZz")
        for sx in (-1, 1): k.box((sx * (HW + .04), y, zc), (.08, .1, D - .7), "iron", .01, sides="xXyYzZ")
        k.rivets([V((x, y, z1 + .09)) for x in (-1.0, -.35, .35, 1.0)], (0, 0, 1), .04)
    # the firebox: a brick hood out in front, its iron door, the slot that glows while it works
    k.box((0, 1.0, z1 + .3), (1.9, 1.6, .6), "brick", .03, sides="xXYZ"); k.box((0, 1.86, z1 + .32), (2.1, .14, .7), "concrete", .02, sides="xXyYzZ")
    k.box((0, .95, z1 + .63), (1.2, 1.0, .08), "plate", .01, sides="xXyYZ"); k.box((0, 1.15, z1 + .68), (.86, .13, .04), "iron", .005, sides="xXyY")
    k.face([(-.4, 1.1, z1 + .705), (.4, 1.1, z1 + .705), (.4, 1.2, z1 + .705), (-.4, 1.2, z1 + .705)], "fire", split=False)
    k.face([(-.4, .62, z1 + .675), (.4, .62, z1 + .675), (.4, .7, z1 + .675), (-.4, .7, z1 + .675)], "fire", split=False)
    for sx in (-1, 1): k.box((sx * .5, .95, z1 + .7), (.06, .8, .06), "iron", .005, sides="xXzZ"); k.cyl((sx * .64, .75, z1 + .66), (sx * .64, .75, z1 + .78), .05, "iron", 6)
    k.rivets([V((sx * .52, y, z1 + .68)) for sx in (-1, 1) for y in (.55, 1.35)], (0, 0, 1), .03); k.light((0, 1.15, z1 + 1.0), 1.0, 3.5, .15)
    band(k, at(0, 0, z1 + .61), 0, 1.6, 1.4, .2)
    # the coal chute: a hopper on legs on the right, a riveted trough down into the firebox's side
    hx, hz, hy = 1.85, .55, 2.0
    for sx in (-1, 1):
        for sz in (-1, 1): k.bar((hx + sx * .28, .2, hz + sz * .3), (hx + sx * .22, hy, hz + sz * .24), .07, .07, "iron")
    k.face([(hx - .35, hy + .7, hz - .38), (hx + .35, hy + .7, hz - .38), (hx + .1, hy, hz - .1), (hx - .1, hy, hz - .1)][::-1], "sheet")
    k.face([(hx - .35, hy + .7, hz + .38), (hx + .35, hy + .7, hz + .38), (hx + .1, hy, hz + .1), (hx - .1, hy, hz + .1)], "sheet")
    k.face([(hx + .35, hy + .7, hz - .38), (hx + .35, hy + .7, hz + .38), (hx + .1, hy, hz + .1), (hx + .1, hy, hz - .1)][::-1], "sheet")
    k.face([(hx - .35, hy + .7, hz - .38), (hx - .35, hy + .7, hz + .38), (hx - .1, hy, hz + .1), (hx - .1, hy, hz - .1)], "sheet")
    if k.d < 2: k.face([(hx - .33, hy + .55, hz - .36), (hx + .33, hy + .55, hz - .36), (hx + .33, hy + .55, hz + .36), (hx - .33, hy + .55, hz + .36)], "lumps")
    k.box((hx, hy + .72, hz), (.76, .06, .82), "iron", .01, sides="xXyYzZ")
    k.bar((hx - .05, hy - .05, hz), (.95, 1.25, z1 + .25), .34, .06, "rust", up=(0, 0, 1))
    for s in (-1, 1): k.bar((hx - .05, hy + .05, hz + s * .17), (.95, 1.35, z1 + .25 + s * .17), .05, .16, "iron", up=(0, 0, 1))
    heap(k, random.Random(9), 1.5, 1.2, .4, .4, n=near(k, 5, 2, 0), layers=("lumps",))
    valve(k, at(HW + .02, 0, -.6) @ rot("Y", 90), 0, 1.5)
    # the tapping spout on the left and the trough of steel bars (a STACK: they show what it holds)
    k.bar((-HW - .05, 1.05, .1), (-HW - .55, .78, .45), .16, .12, "iron"); k.face([(-HW - .1, 1.13, .02), (-HW - .5, .86, .38), (-HW - .56, .86, .3), (-HW - .16, 1.13, -.06)], "fire", split=False)
    k.box((-1.8, .3, 1.15), (.7, .2, 1.6), "iron", .02, sides="xXYzZ"); k.moving(STACK); n = 12
    for i in range(n):
        k.step = (i + .5) / n; ly, j = divmod(i, 4); x = -1.95 + (j % 2) * .28 + (ly % 2) * .06; z = .6 + (j // 2) * .62 + (ly % 2) * .05
        k.box((0, 0, 0), (.22, .1, .55), "steel", .015, at(x, .45 + ly * .11, z + .25) @ rot("Y", (ly % 2) * 4 - 2))
    k.still()
    # the stack behind
    chimney(k, .55, -1.25, top + .9, 9.2, .42)
    if k.d < 2: k.lamp((-1.05, 1.75, z1 + .64), .55)


@ruin("advanced_furnace")
def advanced_furnace_ruin(k):
    """Its own ruin: the brick box burst open to its hearth (the fire dead in it), a corner still standing with its strap, the
    stack fallen across the yard in three, the hopper on its side and its chute torn off, steel bars scattered."""
    hw, hd, h = SIZE["advanced_furnace"]; r = random.Random(211); rpad(k, hw, hd, .2); zc = -.55
    with k.under(at(0, 0, zc)): walls_down(k, r, 1.45, 1.3, 1.5, keep={"back": [(-1.45, -.7)]}, t=.45)
    k.soot = .9; k.box((-1.2, 1.6, zc - 1.1), (.6, 2.8, .6), "brick", .03, sides="xXYzZ"); k.bar((-1.5, .3, zc - 1.42), (-1.46, 2.6, zc - 1.38), .07, .07, "iron"); k.soot = .75
    k.face([(-1.0, .32, zc + .9), (1.0, .32, zc + .9), (1.0, .32, zc - .9), (-1.0, .32, zc - .9)], "fire")
    k.box((0, 0, 0), (1.2, 1.0, .08), "plate", .01, at(.2, .12, 1.35) @ rot("X", 84) @ rot("Z", 12))
    fallen_chimney(k, r, .6, -1.5, 3.4, 205, .42)
    k.box((0, 0, 0), (.76, .7, .8), "sheet", .01, at(1.7, .4, 1.0) @ rot("Z", 70) @ rot("Y", 20)); k.bar((1.3, .22, 1.6), (.2, .3, 1.95), .34, .06, "rust", up=(0, 1, 0))
    for i in range(near(k, 8, 4, 0)): k.box((0, 0, 0), (.22, .1, .55), "steel", .01, at(r.uniform(-2.0, -1.0), .26, r.uniform(.4, 2.0)) @ rot("Y", r.uniform(0, 180)))
    heap(k, r, .4, zc, 1.2, .8, layers=("brick", "brick", "lumps")); irons(k, r, 1.6, 1.6, 4, cz=zc); scatter(k, r, hw, hd, 10, ("brick", "brick", "concrete"), .5)


# ------------------------------------------------------------------------------------------------ v0.3.3 (v033-ages, H02): the ship's sections
# Each age step brings one section of the ship down from orbit beside it (GAME_BIBLE 8.40): the Quarters (age 2), the Foundry stack (age 3), the Mast (age 4). Pieces of the ship
# itself: the same black riveted plate, its eight-sided hull (HULL, hull_point), white lining at the cut, one orange panel, a white band over the door, amber light in narrow ports.
# Each stands on the squat retro bells it landed on, sooted; the ground under it is burnt by the rules (no pad: the landing scorched it). tools/blender/war/build_sections.py builds
# the falling models from these same functions with FALL set: the bells' mouths hot ("fire", which it paints glowing), nothing else changes, so what falls is what stands.
# Their nozzles' mouths (data/battle/planet.json look.landing.engines) are the bell spots below (BELLS), at their mouths (y 0).

FALL = False   # True while build_sections.py takes the falling model


def bell(k, x, z, top, r=1.0):
    """A squat retro engine bell standing on its mouth (y 0) up to top, sooted; its throat a short iron collar. Falling (FALL): the mouth's inside burns."""
    k.soot = .9; n = near(k, 14, 9, 6)
    k.lathe([(r, 0), (r * .93, top * .3), (r * .66, top * .72), (r * .5, top)], (x, 0, z), (0, 1, 0), "steel", n)
    k.lathe([(r * .44, top * .97), (r * .84, top * .3), (r * .92, .02)], (x, 0, z), (0, 1, 0), "fire" if FALL else "iron", n)   # the inside, facing in
    k.cyl((x, top - .05, z), (x, top + .25, z), r * .56, "iron", n)
    if k.d < 2: k.cyl((x, .02, z), (x, .14, z), r * 1.04, "iron", n, caps=False)   # the mouth's lip
    k.soot = 0


def out_face(k, pts, layer, way, wear=0.0, split=True):
    """A face turned to look along `way`."""
    p = [V(q) for q in pts]; n = (p[1] - p[0]).cross(p[2] - p[0]); k.face(p if n.dot(V(way)) >= 0 else p[::-1], layer, wear, split=split)


def octagon(hw, hd, c):
    return [(hw - c, -hd), (hw, -hd + c), (hw, hd - c), (hw - c, hd), (-hw + c, hd), (-hw, hd - c), (-hw, -hd + c), (-hw + c, -hd)]


def prism(k, poly, y0, y1, layer, top=None, bottom=True):
    """Walls round a plan polygon from y0 to y1, its roof, and its belly."""
    n = len(poly); mx = sum(x for x, _ in poly) / n; mz = sum(z for _, z in poly) / n
    for i in range(n):
        (ax, az), (bx, bz) = poly[i], poly[(i + 1) % n]; out_face(k, [(ax, y0, az), (bx, y0, bz), (bx, y1, bz), (ax, y1, az)], layer, ((ax + bx) / 2 - mx, 0, (az + bz) / 2 - mz))
    if top: out_face(k, [(x, y1, z) for x, z in poly], top, (0, 1, 0), split=k.d < 2)
    if bottom: out_face(k, [(x, y0, z) for x, z in poly], "plate", (0, -1, 0), split=False)


def wall_frame(poly, i, y=0.0):
    """A frame on side i of a plan polygon: x along it (its middle 0), y up, z out of it. Its half length."""
    (ax, az), (bx, bz) = poly[i], poly[(i + 1) % len(poly)]; d = V((bx - ax, 0, bz - az)); L = d.length / 2; x = d.normalized(); z = x.cross(V((0, 1, 0)))
    n = len(poly); mx = sum(p[0] for p in poly) / n; mz = sum(p[1] for p in poly) / n
    if z.dot(V(((ax + bx) / 2 - mx, 0, (az + bz) / 2 - mz))) < 0: x, z = -x, -z
    m = Matrix((x, V((0, 1, 0)), z)).transposed().to_4x4(); m.translation = V(((ax + bx) / 2, y, (az + bz) / 2)); return m, L


def slits(k, f, L, y0, y1, gap=1.6, w=.3, lit=.5, seed=1):
    """Narrow amber windows in a row along a wall (frame f, half length L): about `lit` of them lit, the rest dark iron."""
    r = random.Random(seed); n = max(1, int(2 * L / gap))
    with k.under(f):
        for i in range(n):
            x = -L + (i + .5) * 2 * L / n; lit_ = r.random() < lit; k.box((x, (y0 + y1) / 2, .02), (w + .12, y1 - y0 + .12, .06), "iron", .01, sides="xXyYZ")
            k.face([(x - w / 2, y0, .06), (x + w / 2, y0, .06), (x + w / 2, y1, .06), (x - w / 2, y1, .06)], "glow" if lit_ else "plate", split=False)


def stack(k, x, z, y0, top, r=.8):
    """An iron stack of the ship's: riveted plate, iron bands, a sooty crown, always smoking."""
    k.soot = .3; k.lathe([(r * 1.12, 0), (r, .6), (r, top - y0 - .7)], (x, y0, z), (0, 1, 0), "plate", near(k, 14, 9, 6))
    k.soot = .95; k.lathe([(r, 0), (r * 1.25, .2), (r * 1.25, .55), (r * .85, .6), (r * .78, .25)], (x, top - .7, z), (0, 1, 0), "iron", near(k, 14, 9, 6))
    if k.d < 2:
        y = y0 + 2.0
        while y < top - 1.4: k.cyl((x, y, z), (x, y + .16, z), r * 1.06, "iron", near(k, 14, 9, 6), caps=False); y += 2.8
    k.soot = 0; k.smoke((x, top + .3, z), r * 1.15, 1.0)


# the bells each section stands on (x, z, top, radius): the planet.json look.landing.engines are their mouths (x, 0, z)
QH = 1.5   # the Quarters' belly above the ground
BELLS = {"section_quarters": [(sx * 2.9, sz * 10.5, QH, 1.0) for sz in (-1, 1) for sx in (-1, 1)],
         "section_foundry": [(sx * 5.4, z, 1.6, 1.15) for z in (-5.4, 0.0, 5.4) for sx in (-1, 1)],
         "section_mast": [(sx * 2.7, sz * 2.7, 1.2, .85) for sz in (-1, 1) for sx in (-1, 1)]}
QZ0, QZ1, QSX, QSY = -15.4, 13.2, .74, .67   # the Quarters' hull: from the back to the front, its scale across and up (of the ship's HULL)


def qpoint(j, z, grow=1.0): return hull_point(j, z, QSX * grow, QSY * grow) + V((0, QH, 0))


@build("section_quarters")
def section_quarters(k):
    """The Quarters (age 2): a long eight-sided length of the ship's hull, cut from it and landed on four bells: black riveted plate, a white lining showing at both cut
    ends, rows of small square bunk ports up both flanks with amber light in about half, its own short ramp down from a lit door with the white band over it."""
    zs = [QZ0, QZ1]
    for j in range(8): k.face([qpoint(j, zs[0]), qpoint(j + 1, zs[0]), qpoint(j + 1, zs[1]), qpoint(j, zs[1])], "plate")
    cy = QH + 7.0 * QSY
    for z, way in ((QZ0, -1), (QZ1, 1)):   # the cut ends: the white lining round a recessed iron bulkhead
        outer = [qpoint(j, z) for j in range(8)]; inner = [V((p.x * .86, cy + (p.y - cy) * .86, z)) for p in outer]; back = [V((p.x, p.y, z - way * .45)) for p in inner]
        for j in range(8):
            q = [outer[j], outer[(j + 1) % 8], inner[(j + 1) % 8], inner[j]]; out_face(k, q, "bone", (0, 0, way), .2)
            out_face(k, [inner[j], inner[(j + 1) % 8], back[(j + 1) % 8], back[j]], "bone", (V((0, cy, z)) - (inner[j] + inner[(j + 1) % 8]) / 2) + V((0, 0, 0)), .4)
        out_face(k, back, "plate", (0, 0, way), split=k.d < 2)
        if k.d < 2:
            for j in range(8): k.bar(outer[j] + V((0, 0, way * .05)), outer[(j + 1) % 8] + V((0, 0, way * .05)), .34, .16, "iron", up=(0, 0, 1))
    if k.d < 2:   # bands round the hull every 3.6 m and the long strakes, as the ship's
        z = QZ0 + 1.8
        while z < QZ1 - 1:
            for j in range(8): k.bar(qpoint(j, z, 1.004), qpoint(j + 1, z, 1.004), .3, .12, "iron", up=(0, 0, 1))
            z += 3.6
        for j in range(8): k.bar(qpoint(j, QZ0 + .3, 1.006), qpoint(j, QZ1 - .3, 1.006), .26, .12, "iron", up=(0, 0, 1))
    if k.d == 0:
        z = QZ0 + 1.8
        while z < QZ1 - 1:
            for j in range(8):
                p, q = qpoint(j, z, 1.01), qpoint(j + 1, z, 1.01); n = V((p.y - q.y, q.x - p.x, 0)).normalized(); n = n if n.dot(V(((p.x + q.x) / 2, (p.y + q.y) / 2 - cy, 0))) > 0 else -n
                k.rivets([p.lerp(q, t) + n * .07 for t in (.25, .5, .75)], n, .09)
            z += 3.6
    # the bunk ports up both flanks: small square shutters, about half lit
    rnd = random.Random(12)
    for side in (1, -1):
        a = V((8.8 * QSX * side, 4.0 * QSY + QH, 0)); b = V((8.2 * QSX * side, 10.5 * QSY + QH, 0)); up = (b - a).normalized(); n = V((up.y * side, -up.x * side, 0)); t = up.cross(n); L = (b - a).length
        zs_ = [z for z in [QZ0 + 1.3 + 1.15 * i for i in range(30)] if z < QZ1 - 1.2]
        if k.d == 2:
            for row in (.3, .7): p = a + up * L * row + n * .06; out_face(k, [p + V((0, -.3, zs_[0])), p + V((0, -.3, zs_[-1])), p + V((0, .3, zs_[-1])), p + V((0, .3, zs_[0]))], "glow" if row < .5 else "iron", n, split=False)
            continue
        m3 = Matrix((t, up, n)).transposed()
        for row in (.22, .5, .78):
            for z in zs_:
                m = m3.to_4x4(); m.translation = a + up * L * row + V((0, 0, z)); k.box((0, 0, .035), (.62, .62, .07), "plate", .01, m, sides="xXyYZ")
                with k.under(m): k.face([(-.2, -.2, .075), (.2, -.2, .075), (.2, .2, .075), (-.2, .2, .075)], "glow" if rnd.random() < .5 else "iron", split=False)
    # the door: a lit pointed arch in the front bulkhead, the white band over it, a lamp each side, the ramp down to the ground
    zf = QZ1 - .45 + .02; o = k.lancet(0, 2.6, QH, QH + 3.0, QH + 4.4, near(k, 9, 4, 2)); out_face(k, [p + V((0, 0, zf)) for p in o], "glow", (0, 0, 1), split=False)
    if k.d < 2: k.arch_rim([p + V((0, 0, zf + .02)) for p in o], .35, .16, "iron")
    k.box((0, QH + 4.95, zf + .05), (3.6, .45, .1), "bone", .01); k.light((0, QH + 2.0, zf + 1.6), 1.0, 8, .25)
    for s in (-1, 1): k.lamp((s * 1.9, QH + 3.3, QZ1 + .1), .9)
    k.box((0, 0, 0), (2.6, .18, math.hypot(16.0 - QZ1, QH) + .2), "plate", .02, at(0, QH / 2, (QZ1 + 16.0) / 2 - .1) @ rot("X", math.degrees(math.atan2(QH, 16.0 - QZ1))))
    if k.d < 2:
        for s in (-1, 1): k.bar((s * 1.3, QH + .05, QZ1), (s * 1.3, .1, 15.9), .1, .12, "iron")
    # the belly: the four bells it came down on, their struts up into the hull
    for x, z, top, r in BELLS["section_quarters"]:
        bell(k, x, z, top, r)
        if k.d < 2:
            for dz in (-1.4, 1.4): k.bar((x, top - .1, z), (x * 1.18, QH + .02, z + dz), .16, .16, "iron")
    k.box((0, QH - .12, (QZ0 + QZ1) / 2), (5 * QSX * 2 - .6, .24, QZ1 - QZ0 - 1.0), "iron", .02, sides="xXyzZ")   # the keel plate


@ruin("section_quarters")
def section_quarters_ruin(k):
    """Its ruin: the hull burst down to its ribs, the white lining showing, the bulkheads standing alone at the ends, two bells knocked over, its plate in heaps."""
    r = random.Random(33); zs = [QZ0 + (QZ1 - QZ0) * i / 14 for i in range(15)]; tops = [r.uniform(.25, .7) for _ in zs]; cy = QH + 7.0 * QSY
    for i in range(len(zs) - 1):
        za, zb = zs[i], zs[i + 1]
        for j in (7, 0, 1):   # the lower hull stays, broken off at the flanks
            out_face(k, [qpoint(j, za), qpoint(j + 1, za), qpoint(j + 1, zb), qpoint(j, zb)], "plate", (qpoint(j, za) + qpoint(j + 1, za)) / 2 - V((0, cy, za)))
        for side, j in ((1, 2), (-1, 7)):   # the flanks broken at a ragged height, the lining showing inside
            p0, p1 = qpoint(j if side > 0 else 7, za), qpoint(3 if side > 0 else 6, za); q0, q1 = qpoint(j if side > 0 else 7, zb), qpoint(3 if side > 0 else 6, zb)
            ta, tb = tops[i], tops[i + 1]; pa, qa = p0.lerp(p1, ta), q0.lerp(q1, tb)
            out_face(k, [p0, q0, qa, pa], "plate", V((side, 0, 0)))
            if k.d < 2: out_face(k, [p0 - V((side * .2, 0, 0)), q0 - V((side * .2, 0, 0)), qa - V((side * .2, 0, 0)), pa - V((side * .2, 0, 0))], "bone", V((-side, 0, 0)))
        if k.d < 2 and i % 2 == 0:   # the ribs, bare
            for j in range(8):
                if 3 <= j <= 6 and r.random() < .6: continue
                k.bar(qpoint(j, za, .98), qpoint(j + 1, za, .98), .26, .26, "iron", up=(0, 0, 1))
    for z, way in ((QZ0, -1), (QZ1, 1)):   # the bulkheads, standing alone, scorched
        k.soot = .6; outer = [qpoint(j, z) for j in range(8)]; out_face(k, outer, "plate", (0, 0, way), split=k.d < 2); out_face(k, [p + V((0, 0, -way * .3)) for p in outer], "bone", (0, 0, -way), split=k.d < 2); k.soot = 0
    for i, (x, z, top, rr) in enumerate(BELLS["section_quarters"]):
        if i in (1, 2): k.soot = .9; k.lathe([(rr, 0), (rr * .93, top * .3), (rr * .66, top * .72), (rr * .5, top)], (x * 1.3, rr * .9, z), (math.sin(i * 2.1), .25, math.cos(i * 2.1)), "steel", near(k, 12, 8, 5)); k.soot = 0
        else: bell(k, x, z, top, rr)
    k.soot = .7
    for c in (-9.0, 0.0, 8.0): heap(k, r, r.uniform(-2.0, 2.0), c, 3.0, 2.0, layers=("plate", "plate", "iron", "bone"))
    k.soot = 0; irons(k, r, 6, 14, 8); scatter(k, r, 6.5, 15, 22, ("plate", "iron", "bone"), 1.0)


FOUNDRY = octagon(7.8, 7.8, 2.5)
FD0, FD1 = 1.6, 7.2   # the Foundry stack's deck: its belly and its roof


@build("section_foundry")
def section_foundry(k):
    """The Foundry stack (age 3): the ship's furnace deck, squat and heavy, landed on six bells; two tall stacks in a rank that never stop smoking, pipes down its side,
    one orange panel at shoulder height, narrow amber windows low down, an iron stair up to its door with the white band over it."""
    prism(k, FOUNDRY, FD0, FD1, "plate", top="plate")
    if k.d < 2:   # the bands round it and the roof's iron rim
        for y in (FD0 + .1, FD0 + 2.9, FD1 - .1):
            for i in range(8): (ax, az), (bx, bz) = FOUNDRY[i], FOUNDRY[(i + 1) % 8]; k.bar((ax * 1.004, y, az * 1.004), (bx * 1.004, y, bz * 1.004), .26, .12, "iron")
        for i in range(8):
            (ax, az) = FOUNDRY[i]; k.bar((ax * 1.004, FD0, az * 1.004), (ax * 1.004, FD1, az * 1.004), .3, .3, "iron")
    if k.d == 0:
        for i in range(8):
            f, L = wall_frame(FOUNDRY, i, 0)
            with k.under(f): k.rivets([(x, y, .08) for x in [-L + .4 + j * .8 for j in range(int(2 * L / .8))] for y in (FD0 + .35, FD1 - .35)], (0, 0, 1), .08)
    for i in range(8):   # narrow amber windows low down on every face but the door's
        f, L = wall_frame(FOUNDRY, i, 0)
        if i != 3 and L > 1.2: slits(k, f, L - .5, FD0 + .9, FD0 + 2.4, 1.5 if k.d == 0 else 3.0, .32, .55, 40 + i)
    # the door face (+Z): an iron stair up to a lit door, the white band over it, the orange valve beside it at a man's shoulder
    f, L = wall_frame(FOUNDRY, 3, 0); door(k, f, 0, 1.8, 3.0, FD0); band(k, f, 0, FD0 + 3.55, 2.6); valve(k, f, 2.6, FD0 + .4)
    k.light((0, FD0 + 1.6, 7.8 + 1.0), .9, 7, .25); iron_stair(k, (0, 0, 9.3), (0, FD0, 7.85), 1.2)
    # the two stacks in a rank, and the pipes from them down its side to the ground
    for x in (-3.0, 3.0): k.cyl((x, FD1, -2.4), (x, FD1 + .6, -2.4), 1.3, "iron", near(k, 14, 9, 6)); stack(k, x, -2.4, FD1 + .6, 24.0, .9)
    if k.d < 2:
        for s in (-1, 1): k.pipe([(s * 3.0, FD1 + 2.2, -1.5), (s * 3.0, FD1 + 2.2, 3.2), (s * 6.0, FD1 + 2.2, 3.2), (s * 8.25, FD1 - 1.0, 3.2), (s * 8.25, .25, 3.2)], .28, "rust", near(k, 12, 8, 6))
    k.box((0, FD1 + .5, 3.0), (4.0, 1.0, 2.4), "plate", .02, sides="xXYzZ"); k.box((0, FD1 + 1.05, 3.0), (4.2, .1, 2.6), "iron", .01)   # the hatch house on the roof
    for x, z, top, r in BELLS["section_foundry"]:
        bell(k, x, z, top, r)


@ruin("section_foundry")
def section_foundry_ruin(k):
    """Its ruin: the deck burst open and down at one side, both stacks fallen across it and broken, the bells under it crushed outward."""
    r = random.Random(44); top = [FD0 + r.uniform(1.0, 3.5) for _ in range(8)]
    for i in range(8):
        (ax, az), (bx, bz) = FOUNDRY[i], FOUNDRY[(i + 1) % 8]; k.soot = .55
        out_face(k, [(ax, FD0 * .5, az), (bx, FD0 * .5, bz), (bx, top[(i + 1) % 8], bz), (ax, top[i], az)], "plate", ((ax + bx) / 2, 0, (az + bz) / 2))
        if k.d < 2: out_face(k, [(ax * .97, FD0 * .5, az * .97), (bx * .97, FD0 * .5, bz * .97), (bx * .97, top[(i + 1) % 8] - .3, bz * .97), (ax * .97, top[i] - .3, az * .97)], "bone", (-(ax + bx) / 2, 0, -(az + bz) / 2))
    k.soot = .8; out_face(k, [(x, FD0 * .5 + .02, z) for x, z in FOUNDRY], "plate", (0, 1, 0), split=k.d < 2)
    fallen_chimney(k, r, -6.0, -4.0, 11.0, 15, .9); fallen_chimney(k, r, -3.0, 4.5, 9.0, -20, .9); k.soot = .7
    heap(k, r, 3.0, -2.0, 3.4, 2.4, layers=("plate", "iron", "plate", "rust")); heap(k, r, -2.0, 0.5, 2.4, 1.6, layers=("plate", "iron", "rust"))
    for i, (x, z, t, rr) in enumerate(BELLS["section_foundry"]):
        if i % 2: k.soot = .9; k.lathe([(rr, 0), (rr * .93, t * .3), (rr * .66, t * .72), (rr * .5, t)], (x * 1.15, rr * .9, z), (x / abs(x), .2, .3), "steel", near(k, 12, 8, 5)); k.soot = 0
    k.soot = 0; irons(k, r, 7, 7, 8); scatter(k, r, 8, 8, 20, ("plate", "iron", "rust"), 1.0)


MAST = octagon(4.0, 4.0, 1.3)
MD0, MD1, MTOP = 1.2, 4.4, 40.0   # the Mast's deck (belly, roof) and the tip of its lattice


@build("section_mast")
def section_mast(k):
    """The Mast (age 4): the ship's relay and lamp mast on a plated deck landed on four bells: a 40 m iron lattice, stay wires to four anchor blocks, hard bright floodlights
    on two rings, a long plain white cloth with one orange band at the top (no emblem, no lettering), a beacon at the tip."""
    prism(k, MAST, MD0, MD1, "plate", top="plate")
    if k.d < 2:
        for y in (MD0 + .1, MD1 - .1):
            for i in range(8): (ax, az), (bx, bz) = MAST[i], MAST[(i + 1) % 8]; k.bar((ax * 1.005, y, az * 1.005), (bx * 1.005, y, bz * 1.005), .22, .12, "iron")
    for i in range(8):
        f, L = wall_frame(MAST, i, 0)
        if i == 3: door(k, f, 0, 1.4, 2.4, MD0); band(k, f, 0, MD0 + 2.85, 2.0); valve(k, f, 1.25, MD0 + .3)
        elif i % 2 == 0: slits(k, f, L - .3, MD0 + .7, MD0 + 2.2, 1.4, .28, .6, 60 + i)
    iron_stair(k, (0, 0, 5.15), (0, MD0, 4.05), 1.0); k.lamp((1.0, MD0 + 2.4, 4.05), .8)
    with k.under(at(0, MD1, 0)): lattice(k, 0, 0, MTOP - MD1, 2.8, .7, "iron")
    w = lambda y: (2.8 + (.7 - 2.8) * (y - MD1) / (MTOP - MD1)) / 2   # the lattice's half width at a height
    for y, n in ((20.0, 4), (31.0, 4)):   # the two rings of floodlights: a grate ring and hard lamps facing out
        hw = w(y) + .6
        if k.d < 2:
            for i in range(4): a, b = [(-hw, -hw), (hw, -hw), (hw, hw), (-hw, hw)][i], [(-hw, -hw), (hw, -hw), (hw, hw), (-hw, hw)][(i + 1) % 4]; k.bar((a[0], y, a[1]), (b[0], y, b[1]), .08, .12, "iron")
            deck(k, -hw, hw, -hw, hw, y, edge=False)
        for i in range(n):
            a = i * math.pi / 2 + math.pi / 4; x, z = math.sin(a) * (hw + .1), math.cos(a) * (hw + .1); m = at(x, y + .45, z) @ rot("Y", math.degrees(a))
            k.box((0, 0, 0), (.7, .55, .5), "iron", .02, m); k.face([m @ V(p) for p in ((-.28, -.2, .26), (.28, -.2, .26), (.28, .2, .26), (-.28, .2, .26))], "glow", split=False)
            k.light((x + math.sin(a) * .8, y + .4, z + math.cos(a) * .8), 2.2, 26, 1.0)
    for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):   # stay wires to the anchor blocks at its corners
        ax, az = sx * 4.3, sz * 4.3; k.box((ax, .3, az), (1.0, .6, 1.0), "concrete", .04, sides="xXYzZ")
        if k.d < 2: k.bar((ax, .6, az), (sx * w(30.0), 30.0, sz * w(30.0)), .04, .04, "iron"); k.bar((ax, .6, az), (sx * w(16.0), 16.0, sz * w(16.0)), .04, .04, "iron")
    # the cloth: a yard near the top, a long plain white cloth hanging from it, one orange band across its top
    yy = MTOP - 4.0; k.bar((-w(yy), yy, 0), (3.4, yy, 0), .12, .12, "iron"); cx = 2.6
    k.box((cx, yy - .55, 0), (1.5, 1.0, .04), "orange", 0, sides="zZ"); k.box((cx, yy - 1.05 - 5.0, 0), (1.5, 10.0, .04), "bone", 0, sides="zZ")
    if k.d < 2: k.bar((cx - .75, yy - 11.1, 0), (cx + .75, yy - 11.1, 0), .06, .06, "iron")
    k.cyl((0, MTOP, 0), (0, MTOP + 1.2, 0), .12, "iron", 6); k.box((0, MTOP + 1.35, 0), (.35, .35, .35), "glow", .02); k.light((0, MTOP + 1.4, 0), 1.6, 18, 1.0)   # the beacon
    for x, z, top, r in BELLS["section_mast"]:
        bell(k, x, z, top, r)


@ruin("section_mast")
def section_mast_ruin(k):
    """Its ruin: the deck torn open, the lattice folded over at its foot and lying crumpled over the deck in bent lengths, the cloth down in the ash, the wires slack."""
    r = random.Random(55); top = [MD0 + r.uniform(.4, 2.4) for _ in range(8)]; k.soot = .55
    for i in range(8):
        (ax, az), (bx, bz) = MAST[i], MAST[(i + 1) % 8]; out_face(k, [(ax, .3, az), (bx, .3, bz), (bx, top[(i + 1) % 8], bz), (ax, top[i], az)], "plate", ((ax + bx) / 2, 0, (az + bz) / 2))
    out_face(k, [(x, .35, z) for x, z in MAST], "plate", (0, 1, 0), split=k.d < 2); k.soot = 0
    with k.under(at(0, .35, 0)): lattice(k, 0, 0, 6.0, 2.8, 2.4, "iron", 4)   # the stump
    for i, (x0, z0, yaw, tilt, L) in enumerate(((0, 0, 30, 70, 7.0), (.8, -.6, -60, 84, 6.0), (-.8, .7, 150, 80, 5.5))):   # bent lengths lying over the deck
        with k.under(at(x0, 2.0 + i * .9, z0) @ rot("Y", yaw) @ rot("X", tilt) @ at(0, -L / 2, 0)): lattice(k, 0, 0, L, 1.6, 1.2, "iron", 4)
    k.box((0, 0, 0), (1.5, .05, 7.0), "bone", 0, at(2.2, .45, -.5) @ rot("Y", 20) @ rot("Z", 6)); k.box((0, 0, 0), (1.5, .06, 1.0), "orange", 0, at(.4, .46, -3.6) @ rot("Y", 20))
    for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)): k.box((sx * 4.3, .3, sz * 4.3), (1.0, .6, 1.0), "concrete", .04, sides="xXYzZ")
    k.soot = .7; heap(k, r, -1.5, -2.0, 1.8, 1.2, layers=("plate", "iron", "plate")); k.soot = 0; irons(k, r, 4, 4, 6); scatter(k, r, 4.5, 4.5, 12, ("plate", "iron"), .8)


# ------------------------------------------------------------------------------------------------ v0.3.4 (v034-stores): the base's stores and its gatherers
# GAME_BIBLE 8.44. The Quarry, the Magazine, the Goods yard, the Deep shaft, the Ploughed farm (the stone pile is war/build_homes.py's). Our own shapes, the war kit's style:
# poured concrete and riveted iron, one orange panel, the white band, lamps; no shovels, coffins, brimmed helmets or brown plate.

def cut_blocks(k, x0, z0, nx, nz, layers=2, s=1.0, yaw=0.0):
    """Cut grey blocks stacked in courses, filling with what the place holds (a STACK part)."""
    k.moving(STACK); n = nx * nz * layers; i = 0
    for ly in range(layers):
        for iz in range(nz):
            for ix in range(nx):
                k.step = (i + .5) / n; m = at(x0 + ix * .95 * s, 0, z0 + iz * .75 * s) @ rot("Y", yaw + (i * 29 % 7 - 3)); i += 1
                k.box((0, (ly + .5) * .5 * s, 0), (.9 * s, .48 * s, .7 * s), "concrete", .04, m)
    k.still()


def girder(k, a, b, h=.5, w=.3, layer="iron"):
    """A riveted plate girder from a to b: two flanges and a web (far: one bar)."""
    a, b = V(a), V(b)
    if k.d == 2: k.bar(a, b, w, h, layer); return
    k.bar(a + V((0, h / 2 - .04, 0)), b + V((0, h / 2 - .04, 0)), w, .08, layer); k.bar(a - V((0, h / 2 - .04, 0)), b - V((0, h / 2 - .04, 0)), w, .08, layer)
    k.bar(a, b, .05, h - .1, layer, up=(0, 0, 1) if abs((b - a).normalized().y) > .9 else (0, 1, 0))
    if k.d == 0: k.rivets(k.line(a + V((0, h / 2 - .1, w / 2 + .01)), b + V((0, h / 2 - .1, w / 2 + .01)), .6), (0, 0, 1))


@build("quarry")
def quarry(k):
    """The Quarry: its front half is the pit it cuts (the rules lower that ground step by step), so nothing stands there but the gantry's reach. Behind: two
    concrete piers carrying a riveted gantry crane that reaches out over the pit with its trolley, hook and a block on the chain; a gabled cutting shed with its
    stack; a sorting grate on legs; cut blocks stacked by what it holds; iron bars and wedges."""
    hw, hd, h = SIZE["quarry"]; k.box((0, .1, -4.0), (2 * hw - .2, .3, 9.8), "concrete", .04, sides="xXYzZ")   # the poured yard: the back half only
    for sx in (-1, 1):   # the piers, behind the pit's edge
        for z in (-1.4, .9): k.box((sx * 6.1, 3.0, z), (.9, 6.0, .9), "concrete", .05, sides="xXYzZ")
        k.box((sx * 6.1, 6.25, -.25), (1.1, .5, 3.2), "concrete", .04)
        k.cyl((sx * 6.1, 6.5, -.25), (sx * 6.1, 9.2, -.25), .16, "iron", 8)   # the king post
    for sx in (-1, 1): girder(k, (sx * 4.6, 6.8, -1.6), (sx * 4.6, 6.8, 8.6), .7, .32)   # two girders, cantilevered over the pit
    girder(k, (-6.6, 6.8, -.25), (6.6, 6.8, -.25), .7, .34); girder(k, (-4.8, 6.8, 8.6), (4.8, 6.8, 8.6), .5, .26)
    for sx in (-1, 1):   # tie rods from the king posts to the girders' far ends and the back
        k.bar((sx * 6.1, 9.1, -.25), (sx * 4.6, 7.1, 8.5), .07, .07, "iron"); k.bar((sx * 6.1, 9.1, -.25), (sx * 4.6, 7.1, -1.5), .07, .07, "iron")
        if k.d < 2: k.bar((sx * 6.1, 9.1, -.25), (sx * 4.6, 7.1, 4.2), .05, .05, "iron")
    k.moving(SLIDE, (0, 6.4, 5.0), (0, 0, 1), .25, 2.4)   # the trolley runs out and back over the pit
    k.box((0, 6.35, 5.0), (9.6, .35, 1.4), "plate", .03); k.box((0, 5.8, 5.0), (1.6, .8, 1.1), "iron", .03)
    k.cyl((-.5, 5.6, 5.0), (.5, 5.6, 5.0), .32, "steel", near(k, 12, 8, 6))
    k.bar((0, 5.4, 5.0), (0, 2.6, 5.0), .05, .05, "iron"); k.box((0, 2.5, 5.0), (.5, .2, .2), "iron", .01)
    k.box((0, 1.9, 5.0), (1.3, .75, .9), "concrete", .04)   # a cut block on the chain
    if k.d < 2:
        for sx in (-1, 1): k.bar((0, 2.45, 5.0), (sx * .6, 2.3, 5.0), .04, .04, "iron")
    k.still()
    gabled(k, -2.6, -5.8, 8.2, 5.2, 3.4, 5.6); k.box((-2.6, .2, -5.8), (8.6, .4, 5.6), "concrete", .02, sides="xXYzZ")
    with k.under(at(-2.6, 0, -5.8 + 2.6)): door(k, I, 1.8, 1.4, 2.4, .3); band(k, I, 1.8, 3.05, 1.8); valve(k, I, -.6, 1.4)
    chimney(k, -5.6, -7.6, .4, 9.2, .4)
    # the sorting grate on its legs, a chute down to the stacks
    for sx in (-1, 1):
        for sz in (-1, 1): k.bar((4.2 + sx * 1.0, .3, -5.6 + sz * 1.1), (4.2 + sx * .9, 2.6, -5.6 + sz * 1.0), .12, .12, "iron")
    out_face(k, [(3.1, 2.4, -6.7), (5.3, 2.4, -6.7), (5.3, 3.2, -4.5), (3.1, 3.2, -4.5)], "grate", (0, 1, -.3))
    k.box((4.2, 2.3, -5.6), (2.2, .2, 2.4), "plate", .02, sides="xXyzZ"); k.bar((4.2, 2.2, -4.3), (4.2, 1.0, -2.8), .7, .1, "rust")
    heap(k, random.Random(84), 4.2, -8.0, .9, .6, layers=("concrete", "lumps"))
    cut_blocks(k, 1.4, -2.7, 5, 2, 2, 1.0)   # what it holds, stacked by the gate side
    cut_blocks(k, -6.2, -1.9, 2, 2, 2, .9, 90)
    if k.d < 2:   # bars and wedges by the pit's edge
        for i in range(near(k, 6, 3)): k.bar((-5.5 + i * .35, .33, 1.1), (-4.2 + i * .35, .33, 1.4), .06, .06, "steel")
        for i in range(near(k, 4, 2)): k.box((0, 0, 0), (.25, .14, .14), "iron", 0, at(-2.8 + i * .4, .32, 1.2) @ rot("Y", i * 25))
    k.lamp((6.1, 4.4, 1.36), .7); k.lamp((-6.1, 4.4, 1.36), .7)


@ruin("quarry")
def quarry_ruin(k):
    """Its own ruin: the gantry down across the yard with its trolley flat on the ground, the piers broken off, the shed to its sills, its stack snapped, the cut
    blocks thrown about. The pit stays where the rules cut it."""
    hw, hd, h = SIZE["quarry"]; r = random.Random(84); k.soot = .75; k.box((0, .1, -4.0), (2 * hw - .2, .25, 9.8), "concrete", .04, sides="xXYzZ")
    for sx in (-1, 1):
        for z in (-1.4, .9): hh = r.uniform(1.0, 2.6); k.box((sx * 6.1, hh / 2, z), (.9, hh, .9), "concrete", .05, sides="xXYzZ")
    with k.under(at(-.4, .45, -2.2) @ rot("Y", 12) @ rot("Z", 4)):   # the gantry lies over the back yard
        for sx in (-1, 1): girder(k, (sx * 4.6, 0, -2.2), (sx * 4.2, 0, 1.4), .7, .32)
        girder(k, (-6.0, .1, -.5), (6.0, .1, -.5), .7, .34)
    k.box((0, 0, 0), (9.2, .35, 1.4), "plate", .03, at(1.2, .5, -6.9) @ rot("Y", -8) @ rot("X", 9)); k.cyl((2.0, .55, -2.7), (3.0, .45, -2.2), .32, "steel", near(k, 12, 8, 6))
    walls_down(k, r, 4.1, 2.6, 1.1, z0=-5.8, t=.32); k.box((-2.6, .2, -5.8), (8.6, .4, 5.6), "concrete", .02, sides="xXYzZ"); stump_chimney(k, r, -5.6, -7.6, 2.4, .4)
    slab(k, -2.0, .55, -5.9, 6.0, 2.6, .06, 16, 6, 8)
    for i in range(near(k, 14, 6, 2)): k.box((0, 0, 0), (.9, .48, .7), "concrete", .04, at(r.uniform(-6, 6), .45, r.uniform(-8.5, 0.6)) @ rot("Y", r.uniform(0, 90)) @ rot("X", r.uniform(-20, 20)))
    k.box((0, 0, 0), (2.2, .2, 2.4), "plate", .02, at(4.4, .35, -5.4) @ rot("Z", 18)); irons(k, r, hw * .9, 4.0, 6, cz=-4.5); scatter(k, r, hw * .9, 4.2, 12, cz=-4.4)


@build("magazine")
def magazine(k):
    """The Magazine: a poured box sunk half into the ground, a raw-earth roof heaped over it, earth blast banks down both sides, two iron vents. The way in is at the
    back: a ramp cut down between concrete wing walls to an iron blast door with the white band over it and one lamp; ammunition boxes stacked at the door by what it holds."""
    hw, hd, h = SIZE["magazine"]; HW, HD = 3.6, 3.4; top = 1.9
    k.box((0, top / 2, 0), (2 * HW, top, 2 * HD), "concrete", .05, sides="xXzZ")
    k.box((0, top + .1, 0), (2 * HW + .3, .2, 2 * HD + .3), "concrete", .03)
    # the earth roof: a long low mound over the box, flush with its front and back walls; earth banks down both sides
    ry = h - .3; zf, zb, X = HD + .1, -HD - .1, HW + .2
    out_face(k, [(-X, top + .2, zf), (X, top + .2, zf), (X - .6, ry, .5), (-X + .6, ry, .5)], "earth", (0, 1, 1))
    out_face(k, [(-X, top + .2, zb), (X, top + .2, zb), (X - .6, ry, -.5), (-X + .6, ry, -.5)], "earth", (0, 1, -1))
    k.face([(-X + .6, ry, .5), (X - .6, ry, .5), (X - .6, ry, -.5), (-X + .6, ry, -.5)], "earth")
    for z in (zf - .05, zb + .05): k.box((0, top + .1, z), (2 * X, .2, .1), "concrete", .02)
    k.box((0, ry + .06, 0), (2 * X - 1.0, .12, 1.1), "concrete", .02)   # the poured coping along its top
    f = at(0, 0, HD); band(k, f, 0, 1.45, 2.6, .24)   # the front: the white band and two iron vent grilles
    for x in (-2.2, 2.2):
        with k.under(f): k.box((x, 1.2, .04), (.8, .5, .08), "iron", .01); k.box((x, 1.2, .09), (.66, .36, .04), "grate", 0, sides="Z")
    for sx in (-1, 1):
        out_face(k, [(sx * X, top + .2, zb), (sx * X, top + .2, zf), (sx * (X - .6), ry, .5), (sx * (X - .6), ry, -.5)], "earth", (sx, 1, 0))
        # the blast banks: earth from the roof's edge down to the ground at the footprint's side
        out_face(k, [(sx * X, top + .2, zb), (sx * X, top + .2, zf), (sx * (hw - .15), .02, zf), (sx * (hw - .15), .02, zb)], "earth", (sx, 1, 0))
        out_face(k, [(sx * X, top + .2, zf), (sx * (hw - .15), .02, zf), (sx * X, .02, zf)], "earth", (0, 0, 1))
        out_face(k, [(sx * X, top + .2, zb), (sx * (hw - .15), .02, zb), (sx * X, .02, zb)], "earth", (0, 0, -1))
    # the back: the ramp down to the door between wing walls (the earth bank is cut away there)
    for sx in (-1, 1):
        k.box((sx * 1.5, .9, -HD - .7), (.35, 1.8, 1.4), "concrete", .04, sides="xXYzZ")
        out_face(k, [(sx * 1.7, top + .2, zb), (sx * X, top + .2, zb), (sx * X, .02, -hd + .15), (sx * 1.7, .02, -hd + .15)], "earth", (0, 1, -1))
    k.box((0, .05, -HD - .7), (2.65, .1, 1.4), "concrete", .02, sides="Y")
    f = at(0, 0, -HD) @ rot("Y", 180); door(k, f, 0, 1.5, 1.6, .1, "plate"); band(k, f, 0, 1.82, 1.9, .22); valve(k, f, 1.15, 1.0)
    if k.d < 2:
        with k.under(f): k.rivets(k.line(V((-.7, 1.7, .08)), V((.7, 1.7, .08)), .2), (0, 0, 1)); k.rivets(k.line(V((-.7, .2, .08)), V((.7, .2, .08)), .2), (0, 0, 1))
    k.lamp((-1.2, 1.35, -HD - .15), .55)
    for x in (-2.0, 2.0):   # vents through the roof
        k.cyl((x, top + .1, .9), (x, ry + .7, .9), .14, "iron", 8); k.lathe([(.2, 0), (.26, .1), (0, .32)], (x, ry + .7, .9), (0, 1, 0), "iron", 8)
    # ammunition boxes by the door, by what it holds
    k.moving(STACK); n = 12; i = 0
    for ly in range(2):
        for iz in range(2):
            for ix in range(3):
                k.step = (i + .5) / n; i += 1; m = at(-2.6 + ix * .55 + (ly % 2) * .1, ly * .34 + .1, -HD - .55 - iz * .48) @ rot("Y", (i * 31 % 9) - 4)
                k.box((0, .15, 0), (.5, .3, .4), "plate", .01, m)
                if k.d == 0: k.box((0, .27, 0), (.51, .05, .41), "orange", 0, m, sides="xXYzZ")
    k.still()


@ruin("magazine")
def magazine_ruin(k):
    """Its own ruin: the roof slabs thrown, the box burst open from inside, a burnt hole where the middle was, the earth banks blown back and scorched, the blast
    door lying out on the ramp."""
    hw, hd, h = SIZE["magazine"]; HW, HD = 3.6, 3.4; r = random.Random(92); k.soot = .95
    k.lathe([(HW - .3, 0), (HW * .6, -.4), (HW * .3, -.7), (0, -.75)], (0, .02, 0), (0, 1, 0), "earth", near(k, 16, 10, 6))   # the burnt hole
    walls_down(k, r, HW, HD, 1.1, t=.4)
    for sx in (-1, 1): out_face(k, [(sx * (HW + .2), .7, -HD), (sx * (HW + .2), .7, HD), (sx * (hw - .15), .02, HD + .2), (sx * (hw - .15), .02, -HD - .2)], "earth", (sx, 1, 0))
    for i in range(near(k, 6, 3, 2)): slab(k, r.uniform(-4.5, 4.5), r.uniform(.3, .9), r.uniform(-4, 4), r.uniform(1.6, 2.6), r.uniform(1.0, 1.8), .2, r.uniform(-30, 30), r.uniform(-30, 30), r.uniform(0, 180), "concrete")
    k.box((0, 0, 0), (1.5, 1.6, .1), "plate", .02, at(.6, .15, -hd + .9) @ rot("Y", 25) @ rot("X", -86))
    for sx in (-1, 1): k.box((sx * 1.5, .5, -HD - .7), (.35, 1.0, 1.4), "concrete", .04, sides="xXYzZ")
    heap(k, r, 2.2, 1.8, 1.3, .6, layers=("concrete", "plate", "earth")); irons(k, r, HW, HD, 6); scatter(k, r, hw, hd, 14, ("concrete", "plate", "earth"))


@build("goods_yard")
def goods_yard(k):
    """The Goods yard: an iron palisade round the whole yard with its gate at the front; along the back, open concrete bins heaped with ore, coal and stone; plate
    and bar stacks and crates that fill with what it holds; a swing crane on a lattice mast in one corner; the yard office by the gate."""
    hw, hd, h = SIZE["goods_yard"]; pad(k, hw, hd, .25); y0 = .25; e = .35
    # the palisade: posts and three rails, a gap for the gate (front middle)
    for (ax, az), (bx, bz), gap in (((-hw + e, hd - e), (-2.2, hd - e), False), ((2.2, hd - e), (hw - e, hd - e), False), ((hw - e, hd - e), (hw - e, -hd + e), False), ((hw - e, -hd + e), (-hw + e, -hd + e), False), ((-hw + e, -hd + e), (-hw + e, hd - e), False)):
        a, b = V((ax, y0, az)), V((bx, y0, bz)); n = max(1, round((b - a).length / near(k, 1.2, 2.4, 4.8)))
        for i in range(n + 1): p = a.lerp(b, i / n); k.bar(p, p + V((0, 2.3, 0)), .1, .1, "iron"); k.lathe([(.07, 0), (0, .22)], p + V((0, 2.3, 0)), (0, 1, 0), "iron", 5) if k.d == 0 else None
        for y in ((.4, 1.3, 2.15) if k.d < 2 else (1.3,)): k.bar(a + V((0, y, 0)), b + V((0, y, 0)), .06, .1, "iron")
    for sx in (-1, 1): k.box((sx * 2.2, 1.4, hd - e), (.4, 2.8, .4), "concrete", .04)
    # the bins along the back: three walls each, heaped
    for i, (x, layer) in enumerate(((-5.4, "lumps"), (-2.4, "lumps"), (.6, "concrete"))):
        for sx in (-1, 1): k.box((x + sx * 1.4, y0 + .7, -hd + 1.9), (.3, 1.4, 2.6), "concrete", .04, sides="xXYzZ")
        k.box((x, y0 + .7, -hd + .75), (3.1, 1.4, .3), "concrete", .04, sides="xXYzZ")
        k.lathe([(1.2, 0), (.9, .6), (.4, 1.1), (0, 1.25)], (x, y0 - .02, -hd + 1.9), (0, 1, 0), layer, near(k, 10, 7, 5))
    # plate stacks and crates that fill with stock
    k.moving(STACK)
    for i in range(8): k.step = (i + .5) / 16; k.box((3.8 + (i % 2) * 1.9, y0 + .1 + (i // 2) * .2, -2.6), (1.7, .18, 2.4), "plate", .01)
    for i in range(8): k.step = (i + 8.5) / 16; crate(k, -5.6 + (i % 4) * 1.1, y0 + (i // 4) * .7, 1.2, .95, i * 7 % 11 - 5)
    k.still()
    # the swing crane: a lattice mast in the back right corner, its jib turning slowly over the yard
    with k.under(at(6.6, y0, -4.4)): lattice(k, 0, 0, 7.2, 1.3, .7, "iron")
    k.moving(SPIN, (6.6, 7.4, -4.4), (0, 1, 0), .12)
    k.cyl((6.6, 7.4, -4.4), (6.6, 7.7, -4.4), .5, "iron", 10); k.bar((6.6, 7.8, -4.4), (1.6, 7.8, -1.4), .28, .34, "iron"); k.bar((6.6, 7.8, -4.4), (8.0, 7.5, -5.3), .26, .3, "iron")
    k.box((7.9, 7.2, -5.2), (1.0, .9, 1.0), "concrete", .03); k.bar((6.6, 9.0, -4.4), (1.6, 7.95, -1.4), .05, .05, "iron"); k.cyl((6.6, 7.7, -4.4), (6.6, 9.1, -4.4), .1, "iron", 6)
    k.bar((1.7, 7.6, -1.45), (1.7, 4.0, -1.45), .04, .04, "iron"); k.box((1.7, 3.9, -1.45), (.45, .2, .2), "iron", .01)
    k.still()
    # the yard office by the gate
    gabled(k, 5.6, 3.6, 3.2, 2.6, 2.4, 3.6, y0=y0); k.box((5.6, y0 / 2, 3.6), (3.5, y0, 2.9), "concrete", .02, sides="xXYzZ")
    with k.under(at(5.6 - 1.6, 0, 3.6) @ rot("Y", -90)): door(k, I, 0, .9, 1.9, y0); band(k, I, 0, y0 + 2.15, 1.3, .22)
    valve(k, at(-2.4, 0, hd - e - .22), 0, 1.4); k.lamp((-2.2, 2.9, hd - e), .6); k.lamp((2.2, 2.9, hd - e), .6)


@ruin("goods_yard")
def goods_yard_ruin(k):
    """Its own ruin: the palisade flattened in lengths, the crane mast folded across the bins, the office down, its goods burnt in the bins."""
    hw, hd, h = SIZE["goods_yard"]; r = random.Random(77); rpad(k, hw, hd); e = .35; k.soot = .9
    for (ax, az), (bx, bz) in (((-hw + e, hd - e), (hw - e, hd - e)), ((hw - e, hd - e), (hw - e, -hd + e)), ((hw - e, -hd + e), (-hw + e, -hd + e)), ((-hw + e, -hd + e), (-hw + e, hd - e))):
        a, b = V((ax, .3, az)), V((bx, .3, bz)); n = 3
        for i in range(n):
            if r.random() < .3: continue
            p, q = a.lerp(b, i / n + .03), a.lerp(b, (i + 1) / n - .03); tilt = V((0, r.uniform(.1, .5), 0)); k.bar(p + tilt, q, .08, .1, "iron"); k.bar(p, q + tilt * 1.5, .06, .1, "iron")
            if k.d < 2:
                for j in range(3): t = p.lerp(q, (j + .5) / 3); k.bar(t, t + V((r.uniform(-.8, .8), r.uniform(.2, 1.0), r.uniform(-.8, .8))), .08, .08, "iron")
    for x in (-5.4, -2.4, .6):
        for sx in (-1, 1): hh = r.uniform(.4, 1.2); k.box((x + sx * 1.4, .25 + hh / 2, -hd + 1.9), (.3, hh, 2.6), "concrete", .04, sides="xXYzZ")
        k.lathe([(1.1, 0), (.7, .4), (0, .6)], (x, .22, -hd + 1.9), (0, 1, 0), "lumps", near(k, 10, 7, 5))
    with k.under(at(4.2, .4, -2.0) @ rot("Y", 30) @ rot("Z", 90) @ at(0, -3.4, 0)): lattice(k, 0, 0, 6.8, 1.3, .8, "iron", 4)
    walls_down(k, r, 1.6, 1.3, .8, z0=3.6, t=.25); slab(k, 5.2, .45, 3.4, 3.0, 2.2, .05, 12, 5, 20)
    for i in range(near(k, 6, 3, 0)): crate(k, r.uniform(-6.5, 0), 0, r.uniform(0, 3), .9, r.uniform(0, 90))
    irons(k, r, hw, hd, 6); scatter(k, r, hw, hd, 14)


@build("deep_shaft")
def deep_shaft(k):
    """The Deep shaft: a twin-wheel headframe 16 m high in black steel over the shaft collar, its two wheels turning; a steel winding house behind it with its stack;
    a spoil conveyor climbing back to a heap in the far corner."""
    hw, hd, h = SIZE["deep_shaft"]; pad(k, hw, hd); zc = 2.2; top = 14.2
    for x, z, w, d in ((0, zc + 1.4, 3.4, .5), (0, zc - 1.4, 3.4, .5), (1.45, zc, .5, 2.4), (-1.45, zc, .5, 2.4)): k.box((x, .6, z), (w, .6, d), "concrete", .03, sides="xXYzZ")
    k.face([(-1.2, .5, zc + 1.15), (1.2, .5, zc + 1.15), (1.2, .5, zc - 1.15), (-1.2, .5, zc - 1.15)], "grate")
    for sx in (-1, 1):   # the four legs and the two back struts that take the ropes' pull
        for sz in (-1, 1): k.bar((sx * 1.9, .3, zc + sz * 1.6), (sx * .9, top, zc + sz * .6), .3, .3, "steel")
        k.bar((sx * .9, top - .4, zc - .6), (sx * 1.8, .3, -2.6), .28, .28, "steel")
        if k.d < 2:
            for y in (3.5, 7.0, 10.5):
                f = (y - .3) / (top - .3); x = sx * (1.9 - 1.0 * f); k.bar((x, y, zc - 1.6 + 1.0 * f), (x, y, zc + 1.6 - 1.0 * f), .14, .14, "steel")
                if k.d == 0: k.bar((x, y, zc - 1.6 + 1.0 * f), (x, y + 3.5, zc + 1.6 - 1.0 * (y + 3.5 - .3) / (top - .3)), .08, .08, "steel")
    k.box((0, top + .1, zc), (2.6, .2, 1.8), "grate"); rail(k, (-1.3, zc + .9), (1.3, zc + .9), top + .2)
    for x in (-.7, .7):   # the twin wheels
        k.moving(SPIN, (x, top + 1.4, zc), (1, 0, 0), .9 if x < 0 else -.9)
        k.lathe([(1.25, -.08), (1.25, .08), (1.1, .08), (1.1, -.08), (1.25, -.08)], (x, top + 1.4, zc), (1, 0, 0), "steel", near(k, 20, 12, 6))
        if k.d < 2:
            for i in range(6): a = i * math.pi / 3; k.bar((x, top + 1.4, zc), (x, top + 1.4 + 1.12 * math.sin(a), zc + 1.12 * math.cos(a)), .06, .06, "iron")
        k.still()
    k.cyl((-1.0, top + 1.4, zc), (1.0, top + 1.4, zc), .14, "iron", 8)
    for x in (-.7, .7): k.bar((x, top + 2.55, zc), (x, 4.6, -3.1), .04, .04, "iron")   # the ropes down to the drums
    gabled(k, 0, -3.9, 7.6, 3.6, 3.6, 5.6, layer="sheet", rl="plate"); k.box((0, .15, -3.9), (8.0, .3, 4.0), "concrete", .02, sides="xXYzZ")
    with k.under(at(0, 0, -3.9 + 1.8)): door(k, I, -2.2, 1.0, 2.0, .3); band(k, I, -2.2, 2.65, 1.3); valve(k, I, 2.2, 1.4)
    chimney(k, 3.2, -5.0, .4, 9.6, .35)
    # the spoil conveyor: from the collar back up to the heap in the right rear corner
    a, b = V((1.9, 1.0, zc - .4)), V((4.4, 4.2, -4.4)); k.bar(a, b, .9, .12, "belt"); k.bar(a - V((0, .18, 0)), b - V((0, .18, 0)), 1.0, .1, "iron")
    for t in (.3, .65, .95): p = a.lerp(b, t); k.bar(V((p.x, .3, p.z)), p - V((0, .2, 0)), .14, .14, "iron")
    heap(k, random.Random(61), 4.6, -4.6, 1.3, 1.6, layers=("lumps", "concrete"))
    k.lamp((-1.9, 2.6, zc + 1.8), .7); k.bar((-1.9, 0, zc + 1.8), (-1.9, 2.6, zc + 1.8), .08, .08, "iron"); k.lamp((0, top + .3, zc + .9), .6)


@ruin("deep_shaft")
def deep_shaft_ruin(k):
    """Its own ruin: the headframe toppled forward across the yard, its two wheels flat in the ash, the winding house burst, the conveyor down on the heap."""
    hw, hd, h = SIZE["deep_shaft"]; r = random.Random(62); rpad(k, hw, hd); zc = 2.2; k.soot = .8
    for x, z, w, d in ((0, zc + 1.4, 3.4, .5), (1.45, zc, .5, 2.4), (-1.45, zc, .5, 2.4)): k.box((x, .55, z), (w, .5, d), "concrete", .03, sides="xXYzZ")
    k.face([(-1.2, .4, zc + 1.15), (1.2, .4, zc + 1.15), (1.2, .4, zc - 1.15), (-1.2, .4, zc - 1.15)], "lumps")
    for sx in (-1, 1): k.bar((sx * 1.9, .35, zc - 1.0), (sx * .9 + 1.4, .5, hd - .4), .3, .3, "steel"); k.bar((sx * 1.9, .3, zc + 1.6), (sx * 1.7, 2.4, zc + 1.2), .3, .3, "steel")
    for x in (-1.6, 1.1):
        with k.under(at(x, .3, hd - 1.6) @ rot("X", 4)): k.lathe([(1.25, -.08), (1.25, .08), (1.1, .08), (1.1, -.08), (1.25, -.08)], (0, 0, 0), (0, 1, 0), "steel", near(k, 18, 10, 6))
    walls_down(k, r, 3.8, 1.8, 1.2, z0=-3.9, t=.3); slab(k, -.6, .5, -3.8, 6.2, 2.8, .06, 14, -6, 7, "sheet"); stump_chimney(k, r, 3.2, -5.0, 2.6, .35)
    k.bar((2.2, .3, -.4), (4.2, 1.6, -4.2), .9, .12, "belt"); heap(k, r, 4.6, -4.6, 1.4, 1.4, layers=("lumps", "concrete"))
    irons(k, r, hw, hd, 6); scatter(k, r, hw, hd, 12)


@build("ploughed_farm")
def ploughed_farm(k):
    """The Ploughed farm: the ground cut into deep straight furrows to the edge, strips of burnt stubble between, a steam tractor with its plough in an open shed,
    a water tank on legs, the shed's lamp."""
    hw, hd, h = SIZE["ploughed_farm"]
    k.face([(-1.0, .02, hd - .2), (hw - .2, .02, hd - .2), (hw - .2, .02, -hd + .2), (-1.0, .02, -hd + .2)], "earth")
    bands = [(-hd + .4, -3.6, 0), (-3.6, -2.0, .95), (-2.0, 3.4, 0), (3.4, 5.2, .95), (5.2, hd - .4, 0)]   # burnt stubble strips across the furrows
    for z0, z1, soot in bands:
        k.soot = soot
        for i in range(12): k.box((0, 0, 0), (.42, .42, z1 - z0), "earth", 0, at(-.4 + i * .72, 0, (z0 + z1) / 2) @ rot("Z", 45), sides="xXYzZ" if z0 <= -hd + .5 else "xXY" if z1 < hd - .5 else "xXYZ")
    k.soot = 0
    # the open shed: posts, a sloped plate roof, a back wall
    sx0, sx1, sz0, sz1 = -7.6, -2.0, -2.6, 3.4; k.box(((sx0 + sx1) / 2, .1, (sz0 + sz1) / 2), (sx1 - sx0 + .4, .2, sz1 - sz0 + .4), "concrete", .02, sides="xXYzZ")
    for x in (sx0, (sx0 + sx1) / 2, sx1):
        for z in (sz0, sz1): k.bar((x, .2, z), (x, 2.9 if z == sz0 else 3.6, z), .16, .16, "iron")
    out_face(k, [(sx0 - .3, 3.0, sz0 - .3), (sx1 + .3, 3.0, sz0 - .3), (sx1 + .3, 3.7, sz1 + .3), (sx0 - .3, 3.7, sz1 + .3)], "plate", (0, 1, 0))
    k.box((sx0 + .1, 1.6, (sz0 + sz1) / 2), (.25, 2.8, sz1 - sz0), "concrete", .03, sides="xXYzZ")
    # the steam tractor: boiler, stack, big rear wheels, small front wheels, the cab roof, the plough frame behind
    tx, tz = -4.6, .4
    k.cyl((tx + 1.6, 1.35, tz), (tx - .4, 1.35, tz), .55, "iron", near(k, 14, 10, 6)); k.cyl((tx + 1.6, 1.35, tz), (tx + 1.72, 1.35, tz), .5, "steel", near(k, 14, 10, 6))
    k.cyl((tx + 1.3, 1.8, tz), (tx + 1.3, 3.1, tz), .14, "iron", 8); k.box((tx - .9, 1.3, tz), (1.0, 1.4, 1.5), "plate", .02)
    k.box((tx - .9, 2.45, tz), (1.3, .08, 1.7), "plate", .01); k.box((tx + .4, 1.45, tz + .58), (.4, .35, .06), "orange", 0)
    for sz in (-1, 1):
        k.cyl((tx - .9, 1.0, tz + sz * .85), (tx - .9, 1.0, tz + sz * 1.15), 1.0, "iron", near(k, 16, 10, 6))
        k.cyl((tx + 1.3, .55, tz + sz * .62), (tx + 1.3, .55, tz + sz * .82), .55, "iron", near(k, 12, 8, 6))
        if k.d < 2:
            for i in range(6): a = i * math.pi / 3; k.bar((tx - .9, 1.0, tz + sz * 1.0), (tx - .9 + .9 * math.cos(a), 1.0 + .9 * math.sin(a), tz + sz * 1.0), .07, .05, "iron")
    for sz in (-1, 1): k.bar((tx - 1.5, .7, tz + sz * .4), (tx - 3.2, .5, tz + sz * .7), .12, .12, "iron")
    for i in range(3): k.box((0, 0, 0), (.12, .6, .7), "steel", 0, at(tx - 3.0 + i * .45, .35, tz + (i - 1) * .5) @ rot("Z", 30))
    legs_tank(k, -6.6, -6.4, 2.6, .8, 1.3)
    for i in range(near(k, 6, 3, 0)): k.cyl((-7.4 + i * .5, 0, 6.8), (-7.4 + i * .5, .3, 6.8), .16, "timber", 6)   # stumps of what grew before
    k.lamp((sx1, 2.4, sz1 + .1), .6)


@ruin("ploughed_farm")
def ploughed_farm_ruin(k):
    """Its own ruin: the furrows burnt black, the shed's roof down across the tractor, the tractor on its side with a wheel off, the tank fallen."""
    hw, hd, h = SIZE["ploughed_farm"]; r = random.Random(71); k.soot = .95
    k.face([(-1.0, .02, hd - .2), (hw - .2, .02, hd - .2), (hw - .2, .02, -hd + .2), (-1.0, .02, -hd + .2)], "earth")
    for i in range(12): k.box((0, 0, 0), (.38, .38, 2 * hd - .8), "earth", 0, at(-.4 + i * .72, 0, 0) @ rot("Z", 45), sides="xXYzZ")
    k.soot = .75; k.box((-4.8, .1, .4), (6.0, .2, 6.4), "concrete", .02, sides="xXYzZ")
    for x, z in ((-7.6, -2.6), (-2.0, 3.4), (-4.8, 3.4)): hh = r.uniform(.6, 2.0); k.bar((x, .2, z), (x + r.uniform(-.3, .3), hh, z), .16, .16, "iron")
    slab(k, -4.6, .9, .3, 5.8, 6.2, .05, 10, -14, 4)
    with k.under(at(-4.2, .6, .2) @ rot("X", 80)): k.cyl((1.6, 0, 0), (-.4, 0, 0), .55, "iron", near(k, 14, 10, 6))
    k.cyl((-2.6, .1, -1.4), (-2.6, .4, -1.4), 1.0, "iron", near(k, 16, 10, 6))
    k.cyl((-6.4, .7, -6.6), (-4.8, .7, -5.9), .8, "rust", near(k, 14, 8, 6)); k.bar((-7.0, 0, -6.0), (-6.0, 1.3, -6.6), .12, .12, "iron")
    irons(k, r, 3.0, hd, 4, cx=-4.5); scatter(k, r, 3.0, hd * .8, 8, cx=-4.5)


ca.PLACE_CLASS.update({"quarry": "large", "magazine": "medium", "goods_yard": "large", "deep_shaft": "large", "ploughed_farm": "large"})   # v0.3.4 (v034-stores)
# ------------------------------------------------------------------------------------------------ v0.3.4 (v034-garrison): the gun tower, the plated bunker, the Muster hall
# GAME_BIBLE 8.45. Our own shapes: grey iron and poured concrete, one orange panel at a man's shoulder, the white band over a door, no emblem, no lettering.

TOWER_LEG, TOWER_WALL, TOWER_DECK = 2.0, 1.86, 4.6   # the legs' centres, the ground floor's plate walls, the platform's floor (war.json gun_tower ports' "y")


def notched(k, f, L, y0, low, high, notches, t=.08, w=.42, layer="plate"):
    """A parapet in frame f (z out): solid to low, then up to high with open notches [x] w wide to fire through."""
    with k.under(f):
        k.box((0, y0 + low / 2, -t / 2), (2 * L, low, t), layer, .01)
        edges = [-L] + [x for c in sorted(notches) for x in (c - w / 2, c + w / 2)] + [L]
        for i in range(0, len(edges), 2):
            a, b = edges[i], edges[i + 1]
            if b - a > .02: k.box(((a + b) / 2, y0 + low + (high - low) / 2, -t / 2), (b - a, high - low, t), layer, .01)
        if k.d == 0:
            for x in (-L + .1, L - .1): k.rivets(k.line((x, y0 + .1, .01), (x, y0 + high - .1, .01), .2), (0, 0, 1), .025)
            k.box((0, y0 + high + .03, -t / 2), (2 * L, .06, t + .06), "iron", .005)


@build("gun_tower")
def gun_tower(k):
    """A riveted iron tower: four steel legs, a ground floor of grey plate with a steel back door and a ladder inside, a platform at
    4.6 m with a waist-high slitted parapet, the ring's fixed drum in its middle (gun_tower_mount.place turns on it, at the head's
    mountAt), the roof its own piece (gun_tower_roof.place, lifted off near the camera). Spent brass at its foot under the ring."""
    hw, hd, h = SIZE["gun_tower"]; L, W, P = TOWER_LEG, TOWER_WALL, TOWER_DECK; top = h - .35
    pad(k, W + .1, W + .1, .2)
    for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        k.box((sx * L, top / 2, sz * L), (.3, top, .3), "steel", .02)
        if k.d == 0: k.rivets(k.line((sx * L + sx * .16, .4, sz * L), (sx * L + sx * .16, top - .2, sz * L), .45), (sx, 0, 0), .03)
    # the ground floor: plate walls between the legs, iron straps round them, the door at the back
    for nm, f, half in sides(W, W):
        with k.under(f):
            if nm == "back":
                for x0, x1 in ((-half, -.55), (.55, half)): k.box(((x0 + x1) / 2, .2 + (P - .4) / 2, -.05), (x1 - x0, P - .4, .1), "plate", .01)
                k.box((0, 2.4 + (P - .2 - 2.4) / 2, -.05), (1.1, P - .2 - 2.4, .1), "plate", .01); k.box((0, 1.3, -.12), (1.06, 2.2, .06), "steel", .01)
                if k.d == 0: k.rivets([V((sx * .38, y, -.08)) for sx in (-1, 1) for y in (.7, 1.9)], (0, 0, 1), .035)
            else:
                k.box((0, .2 + (P - .4) / 2, -.05), (2 * half, P - .4, .1), "plate", .01)
            if k.d < 2:
                for y in (1.4, 3.1): k.box((0, y, .02), (2 * half + .02, .14, .05), "iron", .005, sides="xXyYZ")
                if k.d == 0:
                    for y in (1.4, 3.1): k.rivets(k.line((-half + .15, y, .05), (half - .15, y, .05), .3), (0, 0, 1), .025)
    fb = at(0, 0, -W - .1) @ rot("Y", 180); band(k, fb, 0, 2.62, 1.4, .26); valve(k, fb, -1.0, 1.5); k.lamp((-.85, 2.55, -W - .3), .6)   # the panel at world x +1.0, the lamp at -0.85
    if k.d < 2: k.bar((-.85, 2.5, -W - .1), (-.85, 2.5, -W - .3), .06, .06, "iron")
    # the platform: a plate deck on knee braces, its parapet, a hatch over the ladder, the ring's drum
    k.box((0, P - .1, 0), (2 * hw, .2, 2 * hd), "plate", .02)
    if k.d < 2:
        for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            k.bar((sx * L, P - 1.1, sz * L), (sx * L * .55, P - .2, sz * L), .1, .1, "iron"); k.bar((sx * L, P - 1.1, sz * L), (sx * L, P - .2, sz * L * .55), .1, .1, "iron")
    notched(k, at(0, 0, hd - .04), hw - .2, P, .72, 1.12, (-.9, .9)); notched(k, at(0, 0, -hd + .04) @ rot("Y", 180), hw - .2, P, .72, 1.12, (0,))
    notched(k, at(hw - .04, 0, 0) @ rot("Y", 90), hd - .2, P, .72, 1.12, (0,)); notched(k, at(-hw + .04, 0, 0) @ rot("Y", -90), hd - .2, P, .72, 1.12, (0,))
    k.cyl((0, P, 0), (0, P + .22, 0), .82, "iron", near(k, 20, 12, 6))
    if k.d < 2: k.box((1.35, P + .03, -1.35), (.9, .06, .9), "steel", .01); k.box((1.35, P + .07, -1.35), (.96, .04, .06), "iron")
    # the ladder up inside
    if k.d < 2:
        for sx in (-1, 1): k.bar((1.35 + sx * .25, .2, -1.6), (1.35 + sx * .25, P - .2, -1.6), .05, .06, "iron")
        if k.d == 0:
            y = .45
            while y < P - .3: k.bar((1.1, y, -1.6), (1.6, y, -1.6), .03, .03, "iron"); y += .32
    # spent brass: a heap at its foot under the ring, and cases on the deck
    k.lathe([(.3, 0), (.24, .18), (.12, .28), (0, .31)], (.9, -.02, W + .14), (0, 1, 0), "brass", near(k, 10, 6, 5))
    if k.d == 0:
        r = random.Random(17)
        for i in range(14):
            a = r.uniform(0, 6.28); d = r.uniform(.3, .75); x, z = .9 + d * math.cos(a), W + .16 + d * .25 * math.sin(a); y = .21 if z < W + .05 else .015
            k.cyl((x, y, z), (x + .06, y + .01, z), .013, "brass", 5)
        for i in range(10): a = r.uniform(0, 6.28); d = r.uniform(.95, 1.4); x, z = d * math.cos(a), d * math.sin(a); k.cyl((x, P + .013, z), (x + .06 * math.cos(a + 1), P + .013, z + .06 * math.sin(a + 1)), .012, "brass", 5)


@build("gun_tower_roof")
def gun_tower_roof(k):
    """The gun tower's roof, drawn over gun_tower.place on the legs' tops and lifted off near the camera: one sloped riveted plate,
    high at the back, its edges rolled, straps across it."""
    hw, hd, h = SIZE["gun_tower"]; s = math.degrees(math.atan2(.42, 2 * hd + .3)); m = at(0, h - .27, 0) @ rot("X", s)
    k.box((0, 0, 0), (2 * hw + .3, .07, 2 * hd + .3), "plate", .01, m)
    if k.d < 2:
        with k.under(m):
            for sz in (-1, 1): k.box((0, -.02, sz * (hd + .15)), (2 * hw + .34, .12, .1), "iron", .01)
            for x in (-1.1, 0, 1.1): k.box((x, .05, 0), (.1, .04, 2 * hd + .3), "iron", .005)
            if k.d == 0:
                for x in (-1.1, 0, 1.1): k.rivets(k.line((x, .075, -hd), (x, .075, hd), .35), (0, 1, 0), .025)


@build("gun_tower_mount")
def gun_tower_mount(k):
    """The ring, drawn turned (its front +Z) at the tower's mountAt, on the fixed drum: an iron ring on rollers, a pintle with a cradle
    at its front where the gunner lays his own machine gun, a small curved shield with a notch for the barrel. No gun of its own."""
    k.lathe([(.8, 0), (.8, .1), (.62, .1), (.62, 0)], (0, .22, 0), (0, 1, 0), "iron", near(k, 24, 14, 8))
    if k.d == 0:
        for i in range(8): a = i * math.pi / 4; k.cyl((.71 * math.sin(a), .25, .71 * math.cos(a)), (.71 * math.sin(a), .3, .71 * math.cos(a)), .05, "steel", 6)
    k.box((0, .37, .55), (.36, .08, .5), "iron", .01); k.cyl((0, .4, .55), (0, 1.02, .55), .055, "steel", 8)
    k.box((0, 1.05, .55), (.3, .05, .18), "iron", .005)
    for sx in (-1, 1): k.box((sx * .13, 1.13, .55), (.04, .17, .18), "iron", .005)
    n = near(k, 7, 5, 3); r = .95
    for i in range(n):
        a = math.radians(-38 + 76 * (i + .5) / n); hi = 1.18 if i == n // 2 else 1.42; seg = 2 * r * math.sin(math.radians(76 / n / 2)) + .02
        k.box((0, 0, 0), (seg, hi - .5, .05), "plate", .005, at(r * math.sin(a), .5 + (hi - .5) / 2, r * math.cos(a)) @ rot("Y", math.degrees(a)))
    for sx in (-1, 1): k.bar((sx * .3, .32, .62), (sx * .45, .7, .85), .05, .05, "iron")
    if k.d == 0: k.rivets([V((r * math.sin(math.radians(a)), y, r * math.cos(math.radians(a)) + .03)) for a in (-30, -10, 10, 30) for y in (.62, 1.0)], (0, 0, 1), .022)


@ruin("gun_tower")
def gun_tower_ruin(k):
    """Its own ruin: two legs buckled a man's height up and folded out over the ground, the platform hanging from the two still
    standing, its parapet torn, the roof plate down on the dirt, the ground floor's plates burst outwards, spent brass everywhere."""
    hw, hd, h = SIZE["gun_tower"]; r = random.Random(171); L, W, P = TOWER_LEG, TOWER_WALL, TOWER_DECK; rpad(k, W + .1, W + .1, .2)
    for sz in (-1, 1): k.box((-L, P / 2, sz * L), (.3, P, .3), "steel", .02)
    for sz in (-1, 1):
        k.box((L, .8, sz * L), (.3, 1.6, .3), "steel", .02)
        with k.under(at(L, 1.6, sz * L) @ rot("Z", -62 - sz * 6)): k.box((0, .65, 0), (.3, 1.3, .3), "steel", .02)
    with k.under(at(-L, P - .2, 0) @ rot("Z", -38)):
        k.box((L, 0, 0), (2 * L + .3, .18, 2 * hd - .2), "plate", .02)
        if k.d < 2:
            for sz in (-1, 1): k.box((L, .45, sz * (hd - .2)), (2 * L * r.uniform(.4, .8), .9, .08), "plate", .01)
    for nm, f, half in sides(W, W): stumps(k, r, f, -half, half, 2.6 if nm in ("left", "back") else 1.2, .1, .3, .2, "plate")
    slab(k, .5, .35, .3, 4.4, 4.2, .07, 9, -14, 28)
    k.lathe([(.5, 0), (.3, .08), (0, .13)], (.6, .2, W + .25), (0, 1, 0), "brass", near(k, 10, 6, 5))
    if k.d == 0:
        for i in range(24): x, z = r.uniform(-2.4, 2.8), r.uniform(-2.4, 2.8); k.cyl((x, .22, z), (x + .05, .23, z + .03), .013, "brass", 5)
    heap(k, r, -.6, -.8, 1.0, .5, layers=("plate", "iron", "plate")); irons(k, r, W, W, 5)


BOLTED = .1   # how far the plates stand off the bunker's walls


@build("plated_bunker")
def plated_bunker(k):
    """The bunker's own walls and slits (its places are the bunker's), with dark plates bolted over the front and sides on standoffs,
    clear of the slits, a hood over each slit, rows of bolt heads; the back with its door left bare."""
    bunker(k); hw, hd, h = SIZE["plated_bunker"]; wh = h - .4
    ports = WAR["buildings"][[b["name"] for b in WAR["buildings"]].index("plated_bunker")]["ports"]
    P = [V((x, 0, z)) for x, z in BUNKER]
    for a, b in zip(P, P[1:] + P[:1]):
        x = (b - a).normalized(); n = x.cross(V((0, 1, 0))); Lg = (b - a).length
        if n.z < -.5: continue   # the back: the door's wall stays bare
        holes = []
        for p in ports:
            q = V((p["x"], 0, p["z"])); u = (q - a).dot(x); off = (q - a - x * u).length
            if 0 < u < Lg and off < .8 and p["kind"] in ("mg", "rifle"): holes.append((u - (.7 if p["kind"] == "mg" else .55), u + (.7 if p["kind"] == "mg" else .55)))
        m = Matrix((x, V((0, 1, 0)), n)).transposed().to_4x4(); m.translation = a + n * BOLTED
        if k.d == 2:
            with k.under(m): k.box((Lg / 2, (.15 + wh) / 2, .03), (Lg - .1, wh - .15, .06), "plate", 0, sides="xXyYZ")
            continue
        with k.under(m):
            k.box((Lg / 2, .55, .03), (Lg - .1, .8, .06), "plate", .01); k.box((Lg / 2, (1.75 + wh) / 2, .03), (Lg - .1, wh - 1.75, .06), "plate", .01)
            edges = [.05] + [e for hh in sorted(holes) for e in hh] + [Lg - .05]
            for i in range(0, len(edges), 2):
                if edges[i + 1] - edges[i] > .1: k.box(((edges[i] + edges[i + 1]) / 2, 1.35, .03), (edges[i + 1] - edges[i], .8, .06), "plate", .01)
            for h0, h1 in holes:
                k.box(((h0 + h1) / 2, 1.68, .2), (h1 - h0 + .1, .05, .36), "plate", .005, at(0, 0, 0)); k.box(((h0 + h1) / 2, 1.72, .38), (h1 - h0 + .1, .1, .05), "iron", .005)
            if k.d == 0:
                for y in (.25, .85, 1.85, wh - .12): k.rivets(k.line((.2, y, .07), (Lg - .2, y, .07), .35), (0, 0, 1), .03)
            if k.d < 2:
                for t in [.25] + [Lg * j / 4 for j in range(1, 4)] + [Lg - .25]: k.box((t, wh / 2, -BOLTED / 2), (.1, .1, BOLTED), "iron")


@build("plated_bunker_roof")
def plated_bunker_roof(k):
    """The plated bunker's roof, drawn over it and lifted off near the camera: the bunker's slab and earth, its edge armoured with
    bolted plates in place of sandbags, the periscope."""
    hw, hd, h = SIZE["plated_bunker"]; y0, y1 = h - .4, h; P = [V((x * 1.03, 0, z * 1.03)) for x, z in BUNKER]; mid = sum(P, V((0, 0, 0))) / len(P)
    for a, b in zip(P, P[1:] + P[:1]): k.face([mid + V((0, y1, 0)), a + V((0, y1, 0)), b + V((0, y1, 0))], "concrete", split=False); k.face([mid + V((0, y0, 0)), b + V((0, y0, 0)), a + V((0, y0, 0))], "concrete", split=False)
    for a, b in zip(P, P[1:] + P[:1]): k.face([a + V((0, y0, 0)), a + V((0, y1, 0)), b + V((0, y1, 0)), b + V((0, y0, 0))][::-1], "concrete")
    k.lathe([(2.9, 0), (2.2, .25), (1.0, .4), (0, .45)], (0, y1 - .02, -.2), (0, 1, 0), "earth", near(k, 12, 8, 5))
    for a, b in zip(P, P[1:] + P[:1]):
        d = b - a; nrm = d.normalized().cross(V((0, 1, 0)))
        if nrm.z < -.5: continue
        c = (a + b) / 2 + nrm * .06; yaw = -math.degrees(math.atan2(d.z, d.x))
        k.box((0, 0, 0), (d.length + .08, .62, .06), "plate", .01, at(c.x, y0 + .25, c.z) @ rot("Y", yaw))   # the edge's armour, lapping the next at the corners
        if k.d == 0: k.rivets([at(c.x, 0, c.z) @ rot("Y", yaw) @ V((t, y0 + .32, .04)) for t in [d.length * (j / 6 - .5) for j in range(1, 6)]], (nrm.x, 0, nrm.z), .03)
    k.cyl((1.6, y1, -1.4), (1.6, y1 + .7, -1.4), .08, "steel", 6); k.box((1.6, y1 + .75, -1.35), (.16, .14, .3), "iron", .01)


@ruin("plated_bunker")
def plated_bunker_ruin(k):
    """Its own ruin: the bunker's (walls cracked to the slits, the roof slab fallen in), its plates torn off and lying bent round it,
    one still hanging by its bolts."""
    bunker_ruin(k); r = random.Random(83)
    for i in range(near(k, 6, 4, 2)):
        side = i % 3
        x, z = (r.choice((-1, 1)) * r.uniform(5.1, 5.4), r.uniform(-2.8, 2.8)) if side == 0 else (r.uniform(-4.3, 4.3), r.uniform(3.6, 4.0)) if side == 1 else (r.uniform(-3.5, 3.5), r.uniform(-1.2, 1.2))
        slab(k, x, .12 + r.uniform(0, .2) + (.9 if side == 2 else 0), z, r.uniform(.9, 1.4), r.uniform(.5, .8), .06, r.uniform(-25, 25), r.uniform(-30, 30), r.uniform(0, 180))
    k.box((0, 0, 0), (1.8, .8, .06), "plate", .01, at(-2.0, .9, 3.62) @ rot("Z", 14) @ rot("X", -18))


MUSTER_Z0 = -.6   # the hall stands back from the footprint's front so its yard pad lies inside it


@build("muster_hall")
def muster_hall(k):
    """A long drill hall in the house style: tall lancets down its sides, wide double doors at the front standing open on a pale yard pad,
    inside rows of identical grey lockers down both walls and a board of plain numbered pegs (no lettering) on the back wall, a bench
    down the middle; a lamp each side of the doors, the white band over them, one orange panel; a stove's stack at the back."""
    hw, hd, h = SIZE["muster_hall"]; HW, HD, eh, z0 = hw - .9, hd - 1.5, 5.0, MUSTER_Z0; front = z0 + HD
    k.box((0, .15, z0), (2 * HW + .6, .3, 2 * HD + .6), "concrete", .04, sides="xXYzZ")
    k.box((0, .07, (front + hd - .15) / 2), (2 * HW - 1.0, .14, hd - .15 - front), "concrete", .02, sides="xXYzZ")   # the yard pad
    if k.d < 2:
        for sx in (-1, 1): k.box((sx * (HW - .5), .15, (front + hd) / 2), (.12, .14, hd - front - .3), "iron", .005)
    dw = 3.6; arches = {"front": [(-5.4, 1.0, 1.6, 3.4, 4.3), (0, dw, .3, 3.0, 4.4), (5.4, 1.0, 1.6, 3.4, 4.3)], "back": lancets(HW, .3, eh, 5.4),
                        "left": lancets(HD, .3, eh, 4.5), "right": lancets(HD, .3, eh, 4.5)}
    shell(k, HW, HD, eh, z0=z0, bay=5.4, given=arches, backs={"front": ["glow", None, "glow"]}, piers="long")
    inner(k, HW, HD, .3, eh, z0, ("back", "left", "right"))
    roof(k, HW, HD, eh, h, z0)
    if k.d < 2: k.face([(-HW, eh - .02, z0 - HD), (HW, eh - .02, z0 - HD), (HW, eh - .02, z0 + HD), (-HW, eh - .02, z0 + HD)], "timber")
    # the doors: two steel leaves standing open outwards
    for sx in (-1, 1):
        with k.under(at(sx * dw / 2, .3, front + .05) @ rot("Y", -sx * 72)):
            k.box((sx * dw / 4, 1.35, .04), (dw / 2 - .05, 2.7, .08), "steel", .01)
            if k.d == 0: k.rivets([V((sx * dw / 4 + dx, y, .09)) for dx in (-.55, .55) for y in (.5, 1.35, 2.2)], (0, 0, 1), .03)
    f = at(0, 0, front); band(k, f, 0, 4.7, 4.4); valve(k, f, -4.0, 1.5)
    for sx in (-1, 1): k.lamp((sx * 2.12, 3.2, front + .25), .7); k.bar((sx * 2.12, 3.15, front), (sx * 2.12, 3.15, front + .25), .07, .07, "iron")
    # inside: rows of identical lockers down both long walls, the board of pegs on the back wall, the bench
    if k.d < 2:
        n = near(k, 14, 7, 0)
        for sx in (-1, 1):
            for i in range(n):
                z = z0 - HD + 1.0 + i * (2 * HD - 2.6) / max(1, n - 1)
                k.box((sx * (HW - .55), 1.25, z), (.5, 1.9, .46), "iron" if i % 4 else "plate", .01, sides="xXYzZ")
                if k.d == 0: k.box((sx * (HW - .82), 1.65, z), (.02, .12, .28), "sheet", 0, sides="xX")
        k.box((0, 1.9, z0 - HD + .38), (6.0, 1.3, .08), "timber", .01)
        if k.d == 0:
            for row in range(3):
                for i in range(18):
                    x = -2.7 + i * .318; y = 2.3 - row * .4; k.box((x, y, z0 - HD + .5), (.04, .04, .16), "iron"); k.box((x, y - .1, z0 - HD + .44), (.12, .1, .02), "bone")
        k.box((0, .55, z0 + .2), (.5, .08, 2 * HD - 3.5), "timber", .01)
        for zz in (z0 - HD + 2.2, z0 + HD - 1.5): k.box((0, .3, zz), (.4, .5, .1), "iron")
        for x in (-HW / 2, HW / 2): k.light((x, eh - .6, z0), .7, 8.0, .5)
    chimney(k, HW - 1.6, z0 - HD + 1.4, roof_y(HD, eh, h, z0 - HD + 1.4, z0) - .5, h + 1.6, .3)


@ruin("muster_hall")
def muster_hall_ruin(k):
    """Its own ruin: the walls down but for the front's arched doorway, one door leaf thrown flat on the yard, the lockers toppled in a
    row, the board of pegs face down in the rubble, roof plates over the floor."""
    hw, hd, h = SIZE["muster_hall"]; HW, HD, z0 = hw - .9, hd - 1.5, MUSTER_Z0; front = z0 + HD; r = random.Random(191)
    with k.under(at(0, 0, z0)): rpad(k, HW + .3, HD + .3)
    walls_down(k, r, HW, HD, 1.6, z0=z0, keep={"front": [(-2.3, 2.3)]}); arch_left(k, at(0, 0, front), 0, 3.6, 4.4, .5, .8)
    pier_stumps(k, r, HW, HD, 3.2, z0=z0, bay=5.4)
    k.box((0, 0, 0), (1.8, .08, 2.7), "steel", .01, at(2.8, .2, front + 1.2) @ rot("Y", 30) @ rot("X", 4))
    for i in range(near(k, 8, 4, 2)): k.box((0, 0, 0), (.5, .46, 1.9), "iron" if i % 3 else "plate", .01, at(-HW + .9 + r.uniform(-.2, .3), .5, z0 - HD + 1.6 + i * .95) @ rot("Y", 90 + r.uniform(-12, 12)))
    k.box((0, 0, 0), (6.0, .08, 1.3), "timber", .01, at(1.0, .6, z0 - HD + 1.3) @ rot("X", 6) @ rot("Y", -4))
    slab(k, -2.0, .9, z0 + .2, 6.0, 3.6, .08, 14, -8, 4); slab(k, 3.6, .7, z0 - 1.6, 5.0, 3.0, .08, -10, 6, -8)
    heap(k, r, 4.2, z0 + 1.0, 2.2, 1.1); heap(k, r, -4.4, z0 - 2.0, 1.8, .9); stump_chimney(k, r, HW - 1.6, z0 - HD + 1.4, 2.6, .3)
    irons(k, r, HW, HD, 5, cz=z0); scatter(k, r, HW, HD, 16, cz=z0)
# ------------------------------------------------------------------------------------------------ v0.3.4 (track v034-sky, B03, B17; GAME_BIBLE 8.48): the Sky gun, the Gun nest
# The pits are the buildings; their turning pieces are drawn on their own (Places/MountDraw.cs): "<kind>_mount" turned at the head's "mountAt", "<kind>_barrels" pitched at
# "barrelsAt" (one moving part about -X). The sky mount itself is tools/blender/sky_mount.py (the Thatch's too). Grey iron, raw earth in iron baskets, sacking, brass; one orange
# plate (on the hood); no brown plate, no shovels.
sys.path.insert(0, os.path.dirname(HERE))
import sky_mount as sm  # noqa: E402

NEST_POST = .95; NEST_YOKE = .2   # the Gun nest's post top (mountAt) and its gun's trunnion on the yoke (barrelsAt; war.json gunNest.muzzle 1.15)


def basket(k, m, L, h, t):
    """An iron basket packed with raw earth: the earth, and (near) its iron corner posts and top band."""
    k.box((0, h / 2, 0), (L, h, t), "earth", .03, m, sides="xXYzZ")
    if k.d == 0:
        for sx in (-1, 1):
            for sz in (-1, 1): k.box((sx * (L / 2 - .02), h / 2, sz * (t / 2 + .01)), (.035, h + .02, .035), "iron", 0, m)
        for sz in (-1, 1): k.box((0, h - .03, sz * (t / 2 + .015)), (L, .04, .02), "iron", 0, m)


def disc(k, r, n, layer="earth", y=.03):
    k.face([sm.kit.V((r * math.sin(a), y, r * math.cos(a))) for a in [i * 2 * math.pi / n for i in range(n)]], layer)


def cases(k, r, x, z, rad, n):
    """Spent brass cases: a low heap and a few lying loose (near)."""
    k.lathe([(rad, 0), (rad * .6, .14), (0, .2)], (x, 0, z), (0, 1, 0), "brass", near(k, 10, 7, 5))
    for i in range(near(k, n, n // 3, 0)): a = r.uniform(0, 6.28); d = r.uniform(rad * .5, rad * 1.2); c = sm.kit.V((x + d * math.sin(a), .05, z + d * math.cos(a))); k.cyl(c, c + sm.kit.V((math.cos(a) * .22, 0, -math.sin(a) * .22)), .03, "brass", 6, caps=False)


@build("sky_gun")
def sky_gun(k):
    """The Sky gun's pit: a raw earth floor, the iron rail its hood's legs roll on, the bed the pedestal turns on, a rim of iron baskets packed with earth (a gap at the back
    to come in by), two clip racks against the rim, and the brass of every burst heaped over the back lip. The hood and the guns are the mount's (sky_gun_mount, sky_gun_barrels)."""
    disc(k, 2.3, 16); k.lathe([(sm.RAIL - .06, 0), (sm.RAIL + .06, 0), (sm.RAIL + .06, .07), (sm.RAIL - .06, .07), (sm.RAIL - .06, 0)], (0, .02, 0), (0, 1, 0), "iron", near(k, 32, 20, 12))
    k.cyl((0, 0, 0), (0, .09, 0), .62, "concrete", near(k, 16, 10, 6), bevel=.02)
    n = near(k, 16, 11, 7)
    for i in range(n):
        a = 2 * math.pi * (i + .5) / n
        if abs(math.degrees(a) - 180) < 360 / n * .75: continue   # the way in, at the back
        basket(k, at(2.12 * math.sin(a), 0, 2.12 * math.cos(a)) @ rot("Y", math.degrees(a)), 2 * 2.12 * math.sin(math.pi / n) + .02, .95, .5)
    if k.d < 2:
        for deg in (125, 235):
            a = math.radians(deg); m = at(1.82 * math.sin(a), 0, 1.82 * math.cos(a)) @ rot("Y", deg)
            k.box((0, .32, 0), (.9, .64, .3), "timber", .02, m)
            for j in range(near(k, 6, 3, 0)): k.box(((j - 2.5) * .13, .7, 0), (.08, .12, .22), "brass", 0, m)
    cases(k, random.Random(341), .55, -1.6, .45, 14)


@ruin("sky_gun")
def sky_gun_ruin(k):
    """Its own ruin: the baskets burst and slumped, the floor blackened round a crater, the hood thrown off the rail onto its side with its slats knocked loose and bent,
    the guns down across the floor with their muzzles in the dirt, brass everywhere."""
    r = random.Random(342); k.soot = .9; disc(k, 2.3, 16); k.lathe([(1.0, 0), (.7, .2), (.35, .12), (0, .04)], (-.4, 0, .5), (0, 1, 0), "lumps", near(k, 10, 7, 5)); k.soot = .6
    for i in range(near(k, 12, 7, 3)):
        a = r.uniform(0, 6.28); d = 2.1 + r.uniform(-.3, .2); basket(k, at(d * math.sin(a), 0, d * math.cos(a)) @ rot("Y", math.degrees(a) + r.uniform(-30, 30)) @ rot("X", r.uniform(-20, 20)), r.uniform(.6, 1.0), r.uniform(.3, .6), .5)
    if k.d == 2: k.box((0, 0, 0), (2.4, .2, 2.3), "plate", 0, at(.6, .9, -.6) @ rot("Y", 70) @ rot("Z", 70)); k.box((0, 0, 0), (.5, .2, 2.4), "steel", 0, at(-.6, .25, .3) @ rot("Y", -35)); return   # far: the hood on its side, the guns down
    with k.under(at(.6, .55, -.6) @ rot("Y", 70) @ rot("Z", 78) @ at(0, -1.2, 0)): sm.hood(k, 2, "pit", bent=r)
    with k.under(at(-.6, .25, .3) @ rot("Y", -35) @ rot("X", 8)): sm.guns(k, 2, moving=False)
    k.soot = 0; cases(k, r, .9, -1.5, .6, 18); cases(k, r, -1.1, .8, .4, 8)


def sky_gun_mount(k): sm.hood(k, 2, "pit")
def sky_gun_barrels(k): sm.guns(k, 2)


@build("gun_nest")
def gun_nest(k):
    """The Gun nest: a ring of filled sacks a metre high round a trodden floor, open at the back, bent iron sheet stood against its front half, the gun's iron post in the
    middle, a box of belts by it. The gun is drawn on its own (gun_nest_mount, the yoke turning on the post; gun_nest_barrels, the gun rising on the yoke)."""
    disc(k, 1.3, 12); rows = near(k, 4, 4, 2); n = near(k, 16, 10, 7)
    for row in range(rows):
        h = .96 / rows
        for i in range(n):
            a = 2 * math.pi * (i + .5 * (row % 2) + .25) / n
            if abs(math.degrees(a) - 180) < 30: continue
            k.box((0, 0, 0), (2 * 1.45 * math.sin(math.pi / n) + .06, h, .32), "burlap", near(k, .04, 0, 0), at(1.45 * math.sin(a), h / 2 + row * h, 1.45 * math.cos(a)) @ rot("Y", math.degrees(a)))
    for i in range(near(k, 5, 3, 2)):
        a = math.radians(-60 + 120 * (i + .5) / near(k, 5, 3, 2)); k.box((0, .42, 0), (2 * 1.66 * math.sin(math.radians(60 / near(k, 5, 3, 2))) + .05, .84, .035), "sheet", 0, at(1.66 * math.sin(a), 0, 1.66 * math.cos(a)) @ rot("Y", math.degrees(a)) @ rot("X", -6))
    k.cyl((0, 0, 0), (0, NEST_POST, 0), .06, "iron", near(k, 8, 6, 4)); k.box((0, .03, 0), (.4, .06, .4), "plate", .01)
    k.box((-.62, .17, -.72), (.36, .34, .24), "plate", .02)
    if k.d < 2: k.box((-.62, .35, -.72), (.3, .03, .18), "belt", 0)


@ruin("gun_nest")
def gun_nest_ruin(k):
    """Its own ruin: the sacks burst and thrown about a scorched crater, the post bent over, the gun torn off its yoke lying in the dirt, its belt spilled."""
    r = random.Random(351); k.soot = .9; k.lathe([(1.2, 0), (.8, .18), (.4, .1), (0, .03)], (0, 0, 0), (0, 1, 0), "lumps", near(k, 10, 7, 5)); k.soot = .6
    for i in range(near(k, 16, 8, 3)): a = r.uniform(0, 6.28); d = r.uniform(.9, 1.55); k.box((0, 0, 0), (.55, .22, .32), "burlap", 0, at(d * math.sin(a), .11, d * math.cos(a)) @ rot("Y", r.uniform(0, 180)) @ rot("Z", r.uniform(-20, 20)))
    k.bar((0, 0, 0), (.25, .55, .3), .07, .07, "iron")
    if k.d < 2: k.bar((.25, .55, .3), (.7, .7, .55), .07, .07, "iron")
    with k.under(at(-.4, .12, .5) @ rot("Y", 120) @ rot("Z", 80)): nest_gun(k, moving=False)
    k.soot = 0
    for i in range(near(k, 5, 2, 0)): k.box((0, 0, 0), (.04, .02, .3), "belt", 0, at(r.uniform(-.8, .8), .02, r.uniform(-.8, .8)) @ rot("Y", r.uniform(0, 180)))


def gun_nest_mount(k):
    """The yoke on the post: a turning collar and its fork, the gun's trunnion between the arms."""
    k.cyl((0, 0, 0), (0, .07, 0), .075, "iron", near(k, 10, 8, 5))
    for s in (-1, 1): k.box((s * .08, .135, 0), (.025, .17, .11), "iron", 0)


def nest_gun(k, moving=True):
    """The heavy machine gun on its trunnion: receiver, barrel sleeve and barrel to a flash hider gunNest.out ahead, spade grips at the back, its belt box on the left with
    the belt running in. moving: one turning part about -X (the place pass pitches it)."""
    if moving: k.moving(SPIN, (0, 0, 0), (-1, 0, 0), 1.0)
    k.box((0, 0, -.12), (.12, .16, .7), "steel", .015)
    if k.d == 2: k.cyl((0, 0, .23), (0, 0, 1.0), .035, "iron", 4)
    else: k.cyl((0, 0, .23), (0, 0, .55), .045, "iron", near(k, 10, 8, 5)); k.cyl((0, 0, .55), (0, 0, .92), .021, "steel", near(k, 8, 6, 4)); k.cyl((0, 0, .92), (0, 0, 1.0), .03, "iron", near(k, 8, 6, 4))
    if k.d < 2:
        for s in (-1, 1): k.bar((s * .045, -.02, -.47), (s * .06, -.11, -.58), .03, .03, "iron")
        k.box((.13, -.05, -.06), (.1, .17, .22), "plate", .01); k.box((.075, .035, -.06), (.05, .02, .14), "belt", 0); k.bar((0, .08, -.3), (0, .15, -.3), .02, .02, "iron")
    if moving: k.still()


def gun_nest_barrels(k): nest_gun(k)


# v034-sky: each kind's head (its turning pieces' joints, read by Places/MountDraw.cs) and the pieces written beside it; and how they stand on its card (whole()).
SKY_INFO = {"sky_gun": {"mountAt": [0.0, 0.0, 0.0], "barrelsAt": list(sm.PIVOT), "pieces": {"mount": "sky_gun_mount", "barrels": "sky_gun_barrels"},
                        "_": "v0.3.4 (v034-sky): the hood turns about Y at mountAt; the guns rise about -X at barrelsAt in the hood's frame (tools/blender/sky_mount.py)"},
            "gun_nest": {"mountAt": [0.0, NEST_POST, 0.0], "barrelsAt": [0.0, NEST_YOKE, 0.0], "pieces": {"mount": "gun_nest_mount", "barrels": "gun_nest_barrels"},
                         "_": "v0.3.4 (v034-sky): the yoke turns about Y at mountAt (the post's top); the gun rises about -X at barrelsAt in the yoke's frame"}}
SKY_PIECES = {"sky_gun": (("sky_gun_mount", sky_gun_mount), ("sky_gun_barrels", sky_gun_barrels)), "gun_nest": (("gun_nest_mount", gun_nest_mount), ("gun_nest_barrels", gun_nest_barrels))}
SKY_WHOLE = {"sky_gun": ((sky_gun_mount, at(0, 0, 0) @ rot("Y", 20)), (sky_gun_barrels, at(0, 0, 0) @ rot("Y", 20) @ at(*sm.PIVOT) @ rot("X", -38))),
             "gun_nest": ((gun_nest_mount, at(0, NEST_POST, 0) @ rot("Y", -15)), (gun_nest_barrels, at(0, NEST_POST, 0) @ rot("Y", -15) @ at(0, NEST_YOKE, 0) @ rot("X", -4)))}


def merge_still(dst, src, m):
    """src's faces into dst through m, as still faces (a card shows the pieces as they stand)."""
    r = m.to_3x3()
    for pts, layer, wear, uv, normals, part, step, soot, turn in src.faces: dst.faces.append(([m @ p for p in pts], layer, wear, uv, None if normals is None else [(r @ n).normalized() for n in normals], 0, step, soot, turn))


# ------------------------------------------------------------------------------------------------ writing and checking

EXTRA = {"bunker_roof", "gun_tower_roof", "gun_tower_mount", "plated_bunker_roof"}   # pieces that are not war kinds of their own
PIECES = {"bunker": ("bunker_roof",), "gun_tower": ("gun_tower_roof", "gun_tower_mount"), "plated_bunker": ("plated_bunker_roof",)}   # v0.3.4 (v034-garrison): written beside their kind
INFO = {"gun_tower": {"mountAt": [0.0, TOWER_DECK, 0.0], "_": "v0.3.4 (v034-garrison): gun_tower_mount.place turns about Y at mountAt (Places/MountDraw.cs)"}}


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
    for piece in PIECES.get(name, ()): merge(k, kit_of(KINDS[piece][0]), at(*INFO[name]["mountAt"]) if piece.endswith("_mount") else I)   # v0.3.4 (v034-garrison): roofs on, the ring at rest
    for f, m in SKY_WHOLE.get(name, ()): merge_still(k, kit_of(f), m)   # v0.3.4 (v034-sky): the mount and its guns on the card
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
        bad = []
        for n in names:
            f, fr = KINDS[n]; kits = kit.write(n, f, INFO.get(n, SKY_INFO.get(n)))   # v0.3.4: garrison's INFO and sky's SKY_INFO, the turning pieces' joints in the head
            for pn, pf in SKY_PIECES.get(n, ()): kit.write(pn, pf)   # v0.3.4 (v034-sky): the mount's turning pieces
            if n in ENTER: bad += RM.write(n, kits[0], os.path.join(os.path.dirname(kit.PLACES), "places", "rooms") if os.path.basename(kit.PLACES) == "places" else os.path.join(kit.PLACES, "rooms"))   # v0.1.2 (warrenart)
            if fr: kit.write(n + "_ruin", fr)
            for piece in PIECES.get(n, ()): kit.write(piece, KINDS[piece][0])   # v0.3.4 (v034-garrison): the roofs and the ring beside their kind
        ok = check_written([n for n in names if n not in EXTRA]) and not bad; sys.stdout.flush(); os._exit(0 if ok else 1)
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
         "listening_post", "advanced_furnace", "section_quarters", "section_foundry", "section_mast",
         "gun_tower", "plated_bunker", "muster_hall", "sky_gun", "gun_nest"]   # v0.1.2 (warart): the powered kinds went with power; the advanced furnace burns coal. v0.3.3 (v033-ages): the ship's sections
ORDER += ["quarry", "magazine", "goods_yard", "deep_shaft", "ploughed_farm"]   # v0.3.4 (v034-stores)

if __name__ == "__main__": main()
