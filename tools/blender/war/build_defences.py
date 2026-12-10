"""v0.1.2 (warart; plan B10 models, GAME_BIBLE 8.19): the line defences' models. No power: the spotlight carries its own lamp.

    blender -b --factory-startup --python tools/blender/war/build_defences.py -- build [name ...] [--out DIR]
    blender -b --factory-startup --python tools/blender/war/build_defences.py -- card [--pics DIR]
    blender -b --factory-startup --python tools/blender/war/build_defences.py -- render --pics DIR [--round N]

build   writes into DIR (default assets/places):
          spotlight.place, spotlight_ruin.place   the riveted iron tower (7 m), ladder, sandbag lip, the switch box with its orange panel; and its ruin
          spotlight_yoke.place                    the yoke that turns on the platform's ring (pivot: its origin; it stands at the tower's "yokeAt")
          spotlight_lamp.place                    the drum lamp under its hood (pivot: the trunnions, its origin; at the yoke's "lampAt"), lamp ahead (+Z)
          spotlight_shutters.place                the slatted iron shutters, closed, in the lamp's frame (drawn while a blast is near)
          barbed_wire_whole / _sagging / _cut / _flat.place   one 3 m piece (wire.every) along X from -1.5 to 1.5 in each of its four states:
                                                  two coils below, one on top, a corkscrew picket at -1.5 (the next piece's picket closes it)
          barbed_wire_picket.place                the corkscrew picket alone, for the end of a line
          tank_traps_standing.place               the existing tank_trap model on a small iron foot
          tank_traps_thrown.place                 one thrown aside: on its side out of the row, a rail bent, its foot torn
          v0.3.2 (v032-field, GAME_BIBLE 8.33):
          land_mine_armed.place                   a dished iron mine 0.33 m across, its cap and three prongs, an orange band, sunk in a ring of turned earth
          land_mine_found.place                   the same mine with the earth clawed back on one side, scratch grooves, a spill of crumbs (the bugs know of it)
          land_mine_hole.place                    the empty scrape a Biter leaves, its earth thrown out one way
          fallback_flag.place                     our fall-back flag: a 3 m iron stake at a lean, our flag strip flying from it (it swings), a weight bar at its foot
          flare_rising.place                      a flare going up: the iron canister, its tail a burning white star on a short streak (glows by the instance's light)
          flare_hanging.place                     a flare hanging: the canister on four cords under a small round chute of pale cloth, the star burning under it
        The spotlight's head names its pieces and pivots ("pieces", "yokeAt", "lampAt"); the wire's and traps' pieces name their states.
card    building.spotlight.png, building.barbed_wire.png, building.tank_traps.png, building.land_mines.png into DIR (default assets/ui/cards), as build_war.py card.
render  shape renders on grey ground (front34, and the stages row for the spotlight), as build_war.py render.

Space as every place: metres, X right, Y up, Z out of the front (+Z). Budgets: tools/blender/check_assets.py PLACE_CLASS.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(os.path.dirname(HERE), "humans")); sys.path.insert(0, os.path.dirname(HERE))
import build_war as bw  # noqa: E402
import check_assets as ca  # noqa: E402
import kit  # noqa: E402
from kit import Kit, V, at, rot, SWING  # noqa: E402
from mathutils import Matrix  # noqa: E402

near = bw.near
LEGS_FOOT, LEGS_TOP, DECK = 1.2, .5, 5.9        # the tower: half spread at the foot and at the deck, deck height
YOKE_AT = (0.0, DECK + .22, 0.0); LAMP_AT = (0.0, .86, 0.0)   # the yoke on the ring; the lamp's trunnions on the yoke (both pivots)


# ------------------------------------------------------------------------------------------------ the spotlight

def leg(y): return LEGS_FOOT + (LEGS_TOP - LEGS_FOOT) * y / DECK


def tower(k, top=DECK, broken=None):
    """Four splayed angle-iron legs on poured feet, girts and crossed braces on every face, riveted gussets."""
    for sx in (-1, 1):
        for sz in (-1, 1):
            k.box((sx * LEGS_FOOT, .2, sz * LEGS_FOOT), (.5, .4, .5), "concrete", .03, sides="xXYzZ")
            if broken and (sx, sz) in broken: continue
            k.bar((sx * LEGS_FOOT, .3, sz * LEGS_FOOT), (sx * leg(top), top, sz * leg(top)), .13, .13, "iron", .01)
    levels = [y for y in (.45, 2.2, 4.0, DECK) if y <= top + .01]
    for i, y in enumerate(levels):
        s = leg(y)
        for f in range(4):
            a = [(-1, 1), (1, 1), (1, -1), (-1, -1)][f]; b = [(-1, 1), (1, 1), (1, -1), (-1, -1)][(f + 1) % 4]
            if broken and (a in broken or b in broken): continue
            k.bar((a[0] * s, y, a[1] * s), (b[0] * s, y, b[1] * s), .08, .08, "iron")
            if i and k.d < 2:
                y0 = levels[i - 1]; s0 = leg(y0)
                k.bar((a[0] * s0, y0, a[1] * s0), (b[0] * s, y, b[1] * s), .05, .05, "iron"); k.bar((b[0] * s0, y0, b[1] * s0), (a[0] * s, y, a[1] * s), .05, .05, "iron")
        if k.d == 0:
            for sx in (-1, 1):
                for sz in (-1, 1):
                    if broken and (sx, sz) in broken: continue
                    k.rivets([V((sx * (s + .07), y, sz * (s - .12))), V((sx * (s - .12), y, sz * (s + .07)))], (sx, 0, 0), .025)


def ladder(k, top=DECK + .9):
    """Up the front face, leaning with it, its rails running on past the deck for a handhold."""
    def face(y): return leg(min(y, DECK)) + .12
    for x in (-.2, .2): k.bar((x, 0, face(0)), (x, top, face(top)), .05, .04, "iron")
    if k.d == 2: return
    y = .3
    while y < top - .2: k.bar((-.2, y, face(y)), (.2, y, face(y)), .03, .03, "iron"); y += .3


def deck(k):
    """The deck: a grate on an iron frame, a sandbag lip round it (a gap over the ladder), the ring the yoke turns on."""
    s = LEGS_TOP + .38; k.box((0, DECK + .05, 0), (2 * s, .1, 2 * s), "grate", sides="xXyYzZ"); k.box((0, DECK - .02, 0), (2 * s + .08, .08, 2 * s + .08), "iron", .01, sides="xXyzZ")
    r = random.Random(17); n = near(k, 5, 4, 1)
    for row in range(near(k, 2, 2, 1)):
        y = DECK + .17 + row * .15
        for side in range(4):
            for i in range(n):
                t = -s + .2 + (2 * s - .4) * (i + .5 * (row % 2)) / max(1, n - (row % 2) * 0) if n > 1 else 0
                if t > s - .2: continue
                if side == 0 and abs(t) < .35: continue   # over the ladder
                m = rot("Y", 90 * side) @ at(t, y, s - .14) @ rot("Y", r.uniform(-8, 8))
                k.box((0, 0, 0), (.36 if k.d < 2 else 2 * s - .2, .15, .25), "burlap", near(k, .05, .02, 0), m)
                if k.d == 2: break
    k.cyl((0, DECK + .1, 0), (0, YOKE_AT[1], 0), .38, "iron", near(k, 16, 10, 6), bevel=.02)


def switch_box(k):
    """The switch box on the front right leg at the foot, its orange panel, a cable up the leg."""
    x, z = leg(1.2) - .05, leg(1.2) + .1; k.box((x - .1, 1.2, z + .05), (.42, .55, .24), "iron", .02)
    k.box((x - .1, 1.25, z + .18), (.3, .26, .02), "orange", .005, sides="xXyYZ")
    if k.d < 2: k.cyl((x - .1, 1.48, z + .05), (x - .1, 1.6, z + .05), .03, "iron", 6); k.bar((x, 1.6, z), (leg(DECK) + .05, DECK, leg(DECK) + .05), .04, .04, "rust")


def spotlight(k):
    tower(k); ladder(k); deck(k); switch_box(k)


def spotlight_yoke(k):
    """The yoke: a turntable, a cross beam and two arms up to the trunnions either side of the 1.4 m drum."""
    k.cyl((0, 0, 0), (0, .1, 0), .36, "iron", near(k, 16, 10, 6), bevel=.015); k.box((0, .16, 0), (1.86, .12, .24), "iron", .02)
    for sx in (-1, 1):
        k.box((sx * .87, .5, 0), (.1, .78, .2), "iron", .015); k.cyl((sx * .82, LAMP_AT[1], 0), (sx * .95, LAMP_AT[1], 0), .1, "steel", near(k, 10, 8, 5))
        k.rivets([V((sx * .925, y, 0)) for y in (.3, .6)], (sx, 0, 0), .025)


def spotlight_lamp(k):
    """The drum lamp, 1.4 m across: a riveted drum, a domed back, an iron rim round the glass, a hood over the top like an eave,
    the guide rails for the shutters, a handle behind to aim it by."""
    r = .7; n = near(k, 20, 12, 7)
    k.cyl((0, 0, -.45), (0, 0, .35), r, "plate", n, caps=False, bevel=.0); k.lathe([(r, 0), (r * .8, -.14), (r * .4, -.22), (0, -.24)][::-1], (0, 0, -.45), (0, 0, 1), "plate", n)
    k.cyl((0, 0, .33), (0, 0, .44), r + .05, "iron", n, caps=False); k.lathe([(r + .05, 0), (r - .04, 0)], (0, 0, .44), (0, 0, 1), "iron", n)
    k.lathe([(0, 0), (r - .04, 0)][::-1], (0, 0, .42), (0, 0, -1), "glow", n)   # the glass faces ahead
    for a0, a1, rad, flip in ((math.pi - 1.3, math.pi + 1.3, r + .11, False), (math.pi - 1.3, math.pi + 1.3, r + .09, True)):
        prof = [(rad, 0), (rad + .03, .55), (rad + .14, 1.0)]; k.lathe(prof[::-1] if flip else prof, (0, 0, -.1), (0, 0, 1), "sheet", n, arc=(a0, a1))
    for sx in (-1, 1): k.bar((sx * (r + .02), -.66, .5), (sx * (r + .02), .66, .5), .04, .05, "iron")
    for sx in (-1, 1): k.cyl((sx * r, 0, 0), (sx * (r + .1), 0, 0), .12, "steel", near(k, 10, 8, 5))
    if k.d < 2: k.bar((0, -.25, -.7), (0, .25, -.7), .05, .05, "iron"); k.bar((0, -.25, -.7), (0, -.25, -.55), .04, .04, "iron"); k.bar((0, .25, -.7), (0, .25, -.55), .04, .04, "iron")
    if k.d == 0:
        for ring in (-.3, .15):
            k.rivets([V((r * math.cos(a), r * math.sin(a), ring)) for a in [i * math.pi / 6 for i in range(12)]], (0, 0, 1), .02)
    k.light((0, 0, .55), 1.0, 6.0, 0.0)


def spotlight_shutters(k):
    """The slatted iron shutters, closed over the glass: seven slats between the guide rails."""
    for i in range(7):
        y = -.6 + i * .2; k.box((0, 0, 0), (1.42, .21, .025), "plate", .005, at(0, y, .5) @ rot("X", 18))


def spotlight_whole(k):
    """The spotlight as it stands, for its card: tower, yoke, lamp tipped a little down."""
    spotlight(k)
    with k.under(at(*YOKE_AT)):
        spotlight_yoke(k)
        with k.under(at(*LAMP_AT) @ rot("X", 8)): spotlight_lamp(k)


def spotlight_ruin(k):
    """Its own ruin: the tower down to a crooked stump with one leg torn off, the deck fallen beside it on its edge with the bags
    spilled, the drum lamp on its side in the dirt with its glass broken out, the yoke thrown."""
    r = random.Random(23); k.soot = .6
    with k.under(rot("Z", 6)): tower(k, 3.1, broken={(1, -1)})
    k.bar((LEGS_FOOT, .3, -LEGS_FOOT), (1.6, .5, -2.3), .13, .13, "iron"); k.bar((1.0, 3.0, -1.0), (2.3, .15, -2.0), .13, .13, "iron")
    with k.under(at(-1.8, .55, .6) @ rot("Z", 74) @ rot("Y", 20)):
        s = LEGS_TOP + .38; k.box((0, 0, 0), (2 * s, .1, 2 * s), "grate", sides="xXyYzZ"); k.box((0, -.07, 0), (2 * s + .08, .08, 2 * s + .08), "iron", .01, sides="xXyzZ")
    for i in range(near(k, 10, 5, 2)): k.box((0, 0, 0), (.36, .15, .25), "burlap", near(k, .05, .02, 0), at(r.uniform(-2.6, -.6), .08, r.uniform(-1.4, 2.4)) @ rot("Y", r.uniform(0, 180)))
    with k.under(at(1.4, .75, 1.6) @ rot("Y", 140) @ rot("Z", 92)):
        rr = .7; n = near(k, 16, 10, 7); k.cyl((0, 0, -.45), (0, 0, .35), rr, "plate", n, caps=False); k.lathe([(rr, 0), (rr * .8, -.14), (0, -.24)][::-1], (0, 0, -.45), (0, 0, 1), "plate", n)
        k.cyl((0, 0, .33), (0, 0, .44), rr + .05, "iron", n, caps=False); k.lathe([(rr + .05, 0), (rr - .04, 0)], (0, 0, .44), (0, 0, 1), "iron", n)
        k.lathe([(.7, 0), (.4, .06), (0, .08)], (0, 0, .1), (0, 0, 1), "glow", n)
    with k.under(at(-.4, .12, 2.3) @ rot("Y", 35) @ rot("Z", 175)): spotlight_yoke(k)
    switch_box(k); k.soot = .3
    if k.d < 2:
        for i in range(near(k, 14, 6, 0)): k.box((0, 0, 0), (r.uniform(.05, .14), .01, r.uniform(.04, .1)), "glow", 0, at(r.uniform(.4, 2.6), .02, r.uniform(.4, 2.8)) @ rot("Y", r.uniform(0, 180)))
    bw.irons(k, r, 1.6, 1.6, 3); bw.scatter(k, r, 1.6, 1.6, 6, ("concrete", "lumps"), .4)


# ------------------------------------------------------------------------------------------------ barbed wire

def strand(k, pts, r=.006, layer="steel"):
    """A thin wire through points: three sides, smooth, open ends."""
    if len(pts) < 2: return
    pts = [V(p) for p in pts]; rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]); t = t.normalized() if t.length > 1e-9 else V((1, 0, 0))
        u = (V((0, 1, 0)) if abs(t.y) < .9 else V((1, 0, 0))).cross(t).normalized(); w = t.cross(u)
        rings.append([(u * math.cos(a) + w * math.sin(a)) for a in (0, 2.094, 4.189)])
    for i in range(len(pts) - 1):
        for j in range(3):
            a, b = rings[i][j], rings[i][(j + 1) % 3]; c, d = rings[i + 1][(j + 1) % 3], rings[i + 1][j]
            k.face([pts[i] + a * r, pts[i] + b * r, pts[i + 1] + c * r, pts[i + 1] + d * r], layer, .3, normals=[a, b, c, d], split=False)


def barbs(k, pts, every=.16, layer="steel"):
    """Four-point barbs twisted round the wire: two small crossed quads each (near level only)."""
    if k.d: return
    run = 0.0; nxt = every * .5
    for p, q in zip(pts, pts[1:]):
        p, q = V(p), V(q); seg = (q - p).length
        while nxt <= run + seg and seg > 1e-9:
            c = p.lerp(q, (nxt - run) / seg); t = (q - p).normalized(); u = (V((0, 1, 0)) if abs(t.y) < .9 else V((1, 0, 0))).cross(t).normalized(); w = t.cross(u)
            for e in (u + w * .3, w - u * .3):
                e = e.normalized() * .028; f = t * .006
                k.face([c - e - f, c + e - f, c + e + f, c - e + f], layer, .3, split=False); k.face([c - e + f, c + e + f, c + e - f, c - e - f], layer, .3, split=False)
            nxt += every
        run += seg


def coil(k, x0, x1, cy, cz, r, sag=.04, rough=0.0, seed=1, squash=1.0, spread=1.0, curl=(False, False)):
    """A concertina coil along X: loops every 0.2 m, sagging between the pickets; rough loosens the loops; squash/spread press it
    flat; curl: the cut end(s) spring outwards and curl back."""
    rr = random.Random(seed); L = x1 - x0; loops = max(2, round(L / (.2 if k.d < 2 else .45))); per = near(k, 14, 8, 4); n = loops * per; pts = []
    for i in range(n + 1):
        t = i / n; a = t * loops * 2 * math.pi; rad = r * (1 + rough * (rr.random() - .5)); x = x0 + t * L + .05 * math.sin(a)
        for end, on in ((t, curl[0]), (1 - t, curl[1])):
            if on and end < .12:
                u = 1 - end / .12; rad *= 1 + 1.4 * u * u; x += (.3 * u * u) * (1 if end == t else -1)
        y = cy + rad * math.cos(a) * squash - sag * math.sin(math.pi * t); z = cz + rad * math.sin(a) * spread
        pts.append((x, max(.012, y), z))
    strand(k, pts, near(k, .006, .009, .014)); barbs(k, pts)


def picket(k, x, z=0.0, lean=0.0, bent=0.0, h=1.15):
    """A corkscrew picket: the screw foot turned into the ground (its top turns show), an iron bar up, eyes for the wire."""
    with k.under(at(x, 0, z) @ rot("Z", lean)):
        turns, foot = 2.5, .28; n = near(k, 10, 6, 0) * 3
        if n: strand(k, [(.05 * math.cos(i / n * turns * 2 * math.pi), foot * i / n, .05 * math.sin(i / n * turns * 2 * math.pi)) for i in range(n + 1)], .012, "iron")
        hinge = h * .35
        if bent:
            k.bar((0, foot, 0), (0, hinge, 0), .035, .035, "iron")
            with k.under(at(0, hinge, 0) @ rot("Z", bent)): k.bar((0, 0, 0), (0, h - hinge, 0), .035, .035, "iron")
        else: k.bar((0, foot, 0), (0, h, 0), .035, .035, "iron")
        if k.d == 0 and not bent:
            for y in (.45, .8, 1.08): strand(k, [(.0, y + .04 * math.cos(a), .04 * math.sin(a) + .03) for a in [i * math.pi / 4 for i in range(9)]], .007, "iron")


def tie(k, x0, x1, y, z=0.0, sag=.05, cut=None):
    """A straight wire from picket to picket along the top; cut: the gap's (x, x) with curled ends."""
    spans = [(x0, x1)] if not cut else [(x0, cut[0]), (cut[1], x1)]
    for i, (a, b) in enumerate(spans):
        n = near(k, 12, 6, 2); pts = [(a + (b - a) * j / n, y - sag * math.sin(math.pi * j / n), z) for j in range(n + 1)]
        if cut:
            e = pts[-1] if i == 0 else pts[0]; s = -1 if i == 0 else 1; curlp = [(e[0] + s * .08 * math.sin(q) - s * .0, e[1] - .08 * (1 - math.cos(q)), e[2] + .03 * q) for q in [j * .5 for j in range(1, 7)]]
            pts = pts + curlp if i == 0 else curlp[::-1] + pts
        strand(k, pts, near(k, .006, .009, .014)); barbs(k, pts, .25)


LOW, TOP = (.3, .34), (.27, .78)   # coil radius and middle height: two below at z -/+ .34, one on top


def barbed_wire_whole(k):
    picket(k, -1.5)
    for s in (-1, 1): coil(k, -1.5, 1.5, LOW[1], s * .34, LOW[0], seed=3 + s)
    coil(k, -1.5, 1.5, TOP[1], 0, TOP[0], .05, seed=7); tie(k, -1.5, 1.5, 1.1)


def barbed_wire_sagging(k):
    picket(k, -1.5, lean=-13)
    for s in (-1, 1): coil(k, -1.5, 1.5, LOW[1] - .03, s * .36, LOW[0] * 1.04, .12, .22, seed=11 + s, squash=.9)
    coil(k, -1.5, 1.5, TOP[1] - .22, .12, TOP[0], .28, .3, seed=17, squash=.85); tie(k, -1.5, 1.5, 1.0, sag=.35)


def barbed_wire_cut(k):
    picket(k, -1.5); g0, g1 = -.45, .45
    for s in (-1, 1):
        coil(k, -1.5, g0, LOW[1], s * .34, LOW[0], .02, .1, seed=21 + s, curl=(False, True)); coil(k, g1, 1.5, LOW[1], s * .34, LOW[0], .02, .1, seed=25 + s, curl=(True, False))
    coil(k, -1.5, g0 - .1, TOP[1] - .08, 0, TOP[0], .04, .15, seed=27, curl=(False, True)); coil(k, g1 + .1, 1.5, TOP[1] - .08, 0, TOP[0], .04, .15, seed=29, curl=(True, False))
    tie(k, -1.5, 1.5, 1.1, cut=(g0 + .05, g1 - .05))
    r = random.Random(31)
    for i in range(near(k, 5, 2, 0)):
        x, z = r.uniform(g0, g1), r.uniform(-.6, .6); a = r.uniform(0, math.pi); pts = [(x + .25 * math.cos(a) * t + .05 * math.sin(t * 9), .015, z + .25 * math.sin(a) * t) for t in [j / 8 for j in range(9)]]
        strand(k, pts); barbs(k, pts)


def barbed_wire_flat(k):
    picket(k, -1.5, bent=-78)
    for s in (-1, 1): coil(k, -1.5, 1.5, .09, s * .42, LOW[0] * 1.1, 0, .25, seed=41 + s, squash=.22, spread=1.3)
    coil(k, -1.5, 1.5, .16, .05, TOP[0] * 1.1, 0, .3, seed=47, squash=.2, spread=1.4)
    r = random.Random(49); pts = [(-1.5 + 3 * j / 10, .02, .7 + .1 * math.sin(j)) for j in range(11)]; strand(k, pts); barbs(k, pts, .25)


def barbed_wire_picket(k):
    picket(k, 0)


def wire_line(k):
    """For the card: one whole piece and the closing picket, so the coils read."""
    barbed_wire_whole(k); picket(k, 1.5)


# ------------------------------------------------------------------------------------------------ tank traps

def trap_faces(tris):
    """The existing tank_trap model (tools/blender/build_obstacles.py) as plain triangles in game space, standing on the ground."""
    return bw.bb.library("tank_trap", tris)


def feet_of(faces):
    """The three ends it stands on: the lowest points, grouped by direction from the middle."""
    P = [p for pts, *_ in faces for p in pts]; c = sum(P, V((0, 0, 0))) / len(P); low = [p for p in P if p.y < .08]; groups = []
    for p in low:
        a = math.atan2(p.z - c.z, p.x - c.x)
        for g in groups:
            if abs(math.atan2(math.sin(a - g[0]), math.cos(a - g[0]))) < .6: g[1].append(p); break
        else: groups.append([a, [p]])
    return [sum(g[1], V((0, 0, 0))) / len(g[1]) for g in sorted(groups, key=lambda g: -len(g[1]))[:3]]


def foot(k, ends, torn=None):
    """The small iron foot: a plate bolted under each end, flat bars between them."""
    for i, e in enumerate(ends):
        if torn == i: continue
        k.box((e.x, .02, e.z), (.26, .04, .26), "iron", .01, sides="xXYzZ"); k.rivets([V((e.x + sx * .09, .045, e.z + sz * .09)) for sx in (-1, 1) for sz in (-1, 1)], (0, 1, 0), .018)
    for i in range(3):
        if torn in (i, (i + 1) % 3): continue
        a, b = ends[i], ends[(i + 1) % 3]; k.bar((a.x, .03, a.z), (b.x, .03, b.z), .08, .02, "iron", up=(0, 0, 1) if abs(b.x - a.x) > abs(b.z - a.z) else (1, 0, 0))


def put_trap(k, m, tris, bend=None):
    """The trap's triangles through m; bend (angle): the rail with the farthest end is bent at a third of its length."""
    faces = trap_faces(tris); P = [p for pts, *_ in faces for p in pts]; c = sum(P, V((0, 0, 0))) / len(P)
    if bend:
        tip = max(P, key=lambda p: (p - c).length); u = (tip - c).normalized(); ax = u.cross(V((0, 1, 0))); ax = ax.normalized() if ax.length > 1e-6 else V((1, 0, 0)); hinge = c + u * .32
        R = Matrix.Rotation(math.radians(bend), 3, ax)
        def move(p):
            t = (p - c).dot(u); off = (p - c - u * t).length
            if t <= .32 or off > .14: return p
            s = min(1.0, (t - .32) / .25); return hinge + (Matrix.Rotation(math.radians(bend * s), 3, ax) @ (p - hinge))
    else: move = lambda p: p
    with k.under(m):
        for pts, ns, uv, mat in faces: k.face([move(p) for p in pts], "rust", .6, uv=uv, split=False)
    return faces


def tank_traps_standing(k):
    tris = near(k, 1444, 300, 80); faces = trap_faces(tris); ends = feet_of(faces) if k.d == 0 else feet_of(trap_faces(1444))
    foot(k, ends); put_trap(k, at(0, .04, 0), tris)


def tank_traps_thrown(k):
    """Levered out of the row: on its side, one rail bent, its foot torn off one end and twisted."""
    tris = near(k, 1444, 300, 80); ends = feet_of(trap_faces(1444))
    with k.under(at(.35, 0, .55) @ rot("Y", 35) @ rot("Z", 18)): foot(k, ends, torn=1)
    put_trap(k, at(-.2, .55, -.2) @ rot("Y", 20) @ rot("X", 62), tris, bend=38)


def traps_rows(k):
    """For the card: two staggered rows, one thrown aside."""
    for x, z in ((-3.0, -1.25), (0.0, -1.25), (3.0, -1.25), (-1.5, 1.25), (1.5, 1.25)):
        with k.under(at(x, 0, z) @ rot("Y", x * 25)): tank_traps_standing(k)
    with k.under(at(3.7, 0, 1.4) @ rot("Y", -30)): tank_traps_thrown(k)


# ------------------------------------------------------------------------------------------------ v0.3.2 (v032-field): land mines, the fall-back flag, flares

def mine_disc(k, lift=0.0, tilt=0.0):
    """The mine: a dished iron disc 0.33 m across, its top 3.5 cm over the ground (sunk two thirds), a pressure cap with three short prongs, an orange arming band."""
    n = near(k, 18, 12, 7)
    with k.under(at(0, lift, 0) @ rot("X", tilt)):
        k.lathe([(0, -.06), (.15, -.06), (.165, -.045), (.165, .005), (.14, .03), (.05, .027), (.045, .035)], (0, 0, 0), (0, 1, 0), "iron", n)
        k.lathe([(.1665, -.02), (.1665, -.003)], (0, 0, 0), (0, 1, 0), "orange", n)
        if k.d < 2:
            k.cyl((0, .03, 0), (0, .052, 0), .038, "steel", near(k, 10, 8, 5))
            for i in range(3):
                a = i * 2 * math.pi / 3; k.cyl((math.cos(a) * .018, .05, math.sin(a) * .018), (math.cos(a) * .022, .08, math.sin(a) * .022), .005, "steel", 4)
        if k.d == 0: k.rivets([V((math.cos(a) * .12, .03, math.sin(a) * .12)) for a in [i * math.pi / 3 for i in range(6)]], (0, 1, 0), .01)


def earth_ring(k, inner=.17, arc=None):
    """The ring of turned earth round a sunk mine (arc: only part of it, the rest clawed away)."""
    k.lathe([(.42, 0), (.33, .02), (.24, .045), (inner, .035), (inner - .003, .005)], (0, 0, 0), (0, 1, 0), "earth", near(k, 18, 12, 7), arc=arc)


def crumbs(k, seed, cx, cz, spread, many):
    r = random.Random(seed)
    for _ in range(near(k, many, many // 2, 2)):
        x, z = cx + r.uniform(-spread, spread), cz + r.uniform(-spread * .6, spread * .6); s = r.uniform(.025, .06)
        k.box((x, s * .4, z), (s, s * .8, s * 1.1), "earth", 0, rot("Y", r.uniform(0, 90)))


def land_mine_armed(k):
    earth_ring(k); mine_disc(k)


def land_mine_found(k):
    """Found: the earth clawed back on one side (+X), the disc lifted a little and tipped, deep scratch grooves and a spill of crumbs."""
    earth_ring(k, arc=(math.pi * .35, math.pi * 1.65)); mine_disc(k, lift=.02, tilt=8)
    k.soot = .85
    for i in range(near(k, 4, 3, 1)):
        z = -.09 + i * .06; k.box((.36, .006, z), (.34, .012, .018), "earth", 0, rot("Y", 6 - i * 4))   # the scratches, dark fresh earth
    k.soot = 0; crumbs(k, 3, .5, 0, .14, 10)


def land_mine_hole(k):
    """The empty scrape: a dark dished patch where it lay, the ring broken where it came out, its earth thrown out one way (+X)."""
    k.soot = .9; k.lathe([(.2, 0), (0, .004)], (0, .004, 0), (0, 1, 0), "earth", near(k, 14, 10, 6))   # the dark scrape, fresh earth
    if k.d < 2:
        for i in range(3): k.box((.3, .006, -.06 + i * .06), (.3, .012, .016), "earth", 0, rot("Y", -5 + i * 5))
    k.soot = 0; earth_ring(k, inner=.2, arc=(math.pi * .4, math.pi * 1.6)); crumbs(k, 5, .45, .05, .18, 14)


FLAG_TOP = (.35, 3.0, 0.0)


def fallback_flag(k):
    """Our fall-back flag: a 3 m iron stake driven in at a lean, our flag strip (black, a white band, an orange edge, as our_flag on the stacks) flying from its top, a small iron weight
    bar at its foot. The strip swings about the stake."""
    k.cyl((-.03, -.3, 0), FLAG_TOP, .035, "iron", near(k, 8, 6, 4)); k.cyl((-.04, 0, 0), (-.03, .12, 0), .06, "iron", near(k, 8, 6, 4))   # the stake and the collar it was driven by
    k.box((.25, .04, .12), (.36, .06, .07), "iron", .01, rot("Y", 25)); k.box((.0, .02, 0), (.5, .04, .5), "earth", 0)   # the weight bar; the trodden earth
    k.moving(SWING, FLAG_TOP, (.11, 1, 0), .55, .22)
    n = near(k, 10, 5, 2); w = .36; L = 1.5; x0 = FLAG_TOP[0]; y0 = FLAG_TOP[1] - .04
    for i in range(n):
        a0, a1 = L * i / n, L * (i + 1) / n; s0, s1 = .09 * math.sin(i * 1.1) * i / n, .09 * math.sin((i + 1) * 1.1) * (i + 1) / n; d0, d1 = -.05 * a0, -.05 * a1   # it droops and ripples to its end
        for b0, b1, lay in ((0, .05, "orange"), (.05, .15, "belt"), (.15, .21, "bone"), (.21, .31, "belt"), (.31, w, "orange")):
            q = [V((x0 + a0, y0 - b0 + d0, s0)), V((x0 + a1, y0 - b0 + d1, s1)), V((x0 + a1, y0 - b1 + d1, s1)), V((x0 + a0, y0 - b1 + d0, s0))]
            k.face(q, lay, 0.0, uv=[(a0, b0), (a1, b0), (a1, b1), (a0, b1)], normals=[V((0, 0, 1))] * 4)
            k.face(q[::-1], lay, 0.0, uv=[(a0, b1), (a1, b1), (a1, b0), (a0, b0)], normals=[V((0, 0, -1))] * 4)
    k.still()


def flare_star(k, y, r):
    """The burning star: a white self-lit ball (the glow layer shines by the instance's light)."""
    k.lathe([(0, -r), (r * .7, -r * .7), (r, 0), (r * .7, r * .7), (0, r)], (0, y, 0), (0, 1, 0), "glow", near(k, 10, 8, 5))


def flare_rising(k):
    """A flare going up (+Y): the canister, its burning tail and a short bright streak under it."""
    k.cyl((0, 0, 0), (0, .25, 0), .035, "iron", near(k, 10, 8, 5)); k.cyl((0, .25, 0), (0, .27, 0), .03, "steel", near(k, 8, 6, 4))
    flare_star(k, -.05, .1); k.lathe([(0, -1.6), (.05, -.6), (.07, -.1), (0, -.02)], (0, 0, 0), (0, 1, 0), "glow", near(k, 8, 6, 4))


def flare_hanging(k):
    """A flare hanging: the canister on four cords under a small round chute of pale cloth (seen from below too), the star burning under it."""
    k.cyl((0, 0, 0), (0, .25, 0), .035, "iron", near(k, 10, 8, 5)); flare_star(k, -.06, .12)
    prof = [(.65, 1.15), (.55, 1.35), (.33, 1.5), (0, 1.55)]; nn = near(k, 14, 10, 6)
    k.lathe(prof, (0, 0, 0), (0, 1, 0), "bone", nn); k.lathe([(r, t - .01) for r, t in prof][::-1], (0, 0, 0), (0, 1, 0), "bone", nn)   # its top, and its inside seen from the ground
    for i in range(4):
        a = i * math.pi / 2 + math.pi / 4; k.bar((0, .26, 0), (math.cos(a) * .62, 1.15, math.sin(a) * .62), .008, .008, "belt")


def mines_belt(k):
    """For the card: a short staggered double row on a strip of turned earth, one mine half dug out."""
    k.box((0, .01, 0), (3.0, .02, 1.8), "earth", 0)   # the mines drawn larger than life (1.7x) so they read on a card
    for x, z, found in ((-1.0, -.42, False), (.55, -.42, False), (-.25, .45, False), (1.15, .45, True)):
        with k.under(at(x, .02, z) @ rot("Y", x * 40) @ Matrix.Scale(1.7, 4)): (land_mine_found if found else land_mine_armed)(k)


# ------------------------------------------------------------------------------------------------ writing, cards

PLACES = {"spotlight": (spotlight, {"pieces": {"yoke": "spotlight_yoke", "lamp": "spotlight_lamp", "shutters": "spotlight_shutters"}, "yokeAt": list(YOKE_AT), "lampAt": list(LAMP_AT),
                                    "_": "v0.1.2 (warart): the yoke turns about Y at yokeAt; the lamp tilts about X at lampAt in the yoke's frame; the shutters sit in the lamp's frame"}),
          "spotlight_ruin": (spotlight_ruin, None), "spotlight_yoke": (spotlight_yoke, None), "spotlight_lamp": (spotlight_lamp, None), "spotlight_shutters": (spotlight_shutters, None),
          "barbed_wire_whole": (barbed_wire_whole, {"state": 0, "length": 3.0}), "barbed_wire_sagging": (barbed_wire_sagging, {"state": 1, "length": 3.0}),
          "barbed_wire_cut": (barbed_wire_cut, {"state": 2, "length": 3.0}), "barbed_wire_flat": (barbed_wire_flat, {"state": 3, "length": 3.0}), "barbed_wire_picket": (barbed_wire_picket, None),
          "tank_traps_standing": (tank_traps_standing, {"state": 0}), "tank_traps_thrown": (tank_traps_thrown, {"state": 1}),
          # v0.3.2 (v032-field): the mines' three states (the rules' piece states 1-2, 8, 7), the fall-back flag, the flare rising and hanging
          "land_mine_armed": (land_mine_armed, {"state": 1}), "land_mine_found": (land_mine_found, {"state": 8}), "land_mine_hole": (land_mine_hole, {"state": 7}),
          "fallback_flag": (fallback_flag, None), "flare_rising": (flare_rising, None), "flare_hanging": (flare_hanging, None)}
bw.KINDS["spotlight"] = [spotlight_whole, spotlight_ruin]
CARDS = {"building.spotlight": "spotlight", "building.barbed_wire": "_wire_line", "building.tank_traps": "_traps_rows", "building.land_mines": "_mines_belt"}
bw.KINDS["_wire_line"] = [wire_line, None]; bw.KINDS["_traps_rows"] = [traps_rows, None]; bw.KINDS["_mines_belt"] = [mines_belt, None]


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
        for kind in ("spotlight", "_wire_line", "_traps_rows"): bw.front34(cam, mats, kind, os.path.join(pics, f"{kind.strip('_')}_r{rnd}_front34.png"))
        bw.stages(cam, mats, "spotlight", os.path.join(pics, f"spotlight_r{rnd}_stages.png"))
        for i, n in enumerate(("barbed_wire_whole", "barbed_wire_sagging", "barbed_wire_cut", "barbed_wire_flat", "tank_traps_standing", "tank_traps_thrown")):
            bw.to_mesh(bw.kit_of(PLACES[n][0]), n, mats, ((i % 4) * 4.0 - 6, 0, (i // 4) * -4.0))
        bw.shoot(cam, os.path.join(pics, f"lines_r{rnd}_states.png"), (0, .5, -2), 25, 35, 18, (1800, 1000))
    elif what == "fieldrender":   # v0.3.2 (v032-field): the field pieces side by side for a look (mines close up, the flag, the flares)
        cam = bw.stage(); mats = bw.bb.materials(); rnd = opt("--round", "1")
        for i, n in enumerate(("land_mine_armed", "land_mine_found", "land_mine_hole")): bw.to_mesh(bw.kit_of(PLACES[n][0]), n, mats, (i * 1.0 - 1.0, 0, 0))
        bw.shoot(cam, os.path.join(pics, f"mines_r{rnd}_states.png"), (0, .05, 0), 30, 35, 3.4, (1400, 800))
        for o in [o for o in bpy.data.objects if o.name in ("land_mine_armed", "land_mine_found", "land_mine_hole")]: bpy.data.objects.remove(o)
        for i, n in enumerate(("fallback_flag", "flare_rising", "flare_hanging")): bw.to_mesh(bw.kit_of(PLACES[n][0]), n, mats, (i * 2.6 - 2.6, 0, 0))
        bw.shoot(cam, os.path.join(pics, f"flag_flares_r{rnd}.png"), (0, 1.5, 0), 30, 12, 8.5, (1400, 900))
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
