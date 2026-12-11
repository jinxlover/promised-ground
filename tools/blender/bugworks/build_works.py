"""v0.1.1 (track bugart, plan A1): the bug works, grown, packed and resin-set, and their ruins.

    blender -b --factory-startup --python tools/blender/bugworks/build_works.py -- build [kind ...] [--out DIR]
    blender -b --factory-startup --python tools/blender/bugworks/build_works.py -- render KIND [--pics DIR] [--places DIR] [--round N]
    blender -b --factory-startup --python tools/blender/bugworks/build_works.py -- anchor|scene|spires|hole [--pics DIR] [--places DIR] [--round N]

build   writes <kind>.place and <kind>_ruin.place (three levels each; bug_hole also bug_hole_filled.place) into DIR
        (default this repo's assets/places), then runs the bug place checks of tools/blender/check_assets.py on them.
render  one kind from its written file: the game camera at 115, 400 and 1,100 m across with the camera's own pitch, front three
        quarter, the stages (1/4, 1/2, 3/4 with builder bugs at work, grown, hurt, fallen), dusk, night (the vent glow), beside
        today's box, and its silhouette at its real size.
anchor  round 1: a burrow and a psy tower together as the rules raise them (the same views).
scene   one new place as the rules raise it, and that place beside our base from the top camera.
spires  the psy tower and its ruin beside spire_a and spire_stump.
hole    the bug hole open, closed by our men (tamped earth), and blown in.

One function per war.json kind, named exactly as the kind (PlacesPart finds <kind>.place with no lookup). Sizes come from
data/battle/war.json and hive.json; no game numbers live here. Front is +Z, yaw 0. Every face carries its growth order and
optional group (grown.py). The art waits for the owner's yes: nothing here is approved.

The rule (CLAUDE.md, ART.md 0, DOCTRINE 3, A1 2.0): low, round, ribbed, sitting in the land, nothing square or straight, no metal
but copper in a body (green only in its seams), never gothic, no flesh walls, no orange, no glowing green, no bug trails, and
every kind one mark that is not wild ground, carried at the far level as one mass of tone.
"""
import math, os, struct, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import grown as gr  # noqa: E402
from mathutils import Matrix  # noqa: E402
from grown import V, grow, det, dome, tube, sweep, blob, plate, terrace, field, polar, wob, rnd, SIZE, HIVE  # noqa: E402

KINDS = {}   # name -> [build, ruin]
EXTRA = {"bug_hole_filled": None}   # pieces that are not war kinds of their own: name -> build


def build(name):
    def wrap(f): KINDS.setdefault(name, [None, None])[0] = f; return f
    return wrap


def ruin(name):
    def wrap(f): KINDS.setdefault(name, [None, None])[1] = f; return f
    return wrap


def ring(n, r, a0=0.0, y=0.0):
    return [(math.cos(a0 + 2 * math.pi * i / n) * r, y, math.sin(a0 + 2 * math.pi * i / n) * r) for i in range(n)]


# ================================================================================================ the Comb (psy tower)

def comb_tubes(hw, h, s=1.0, seed=7):
    """The bundle: (x, z, foot y, top y, r foot, r top, lean x, lean z, optional). Main mass to h; the central tube's tip goes past."""
    out = [(0.0, 0.0, 0.0, h * .97, .62 * s, .42 * s, 0, 0, 0)]
    for i in range(5):
        a = i * 2 * math.pi / 5 + .3; r = 1.08 * s; top = h * (.70 + .14 * rnd(seed, i)); out.append((math.cos(a) * r, math.sin(a) * r, 0.0, top, .52 * s, .34 * s, -math.cos(a) * .35 * s, -math.sin(a) * .35 * s, 0))
    for i in range(7):
        a = i * 2 * math.pi / 7 + .9; r = 1.95 * s; top = h * (.30 + .22 * rnd(seed, 10 + i)); out.append((math.cos(a) * r, math.sin(a) * r, 0.0, top, .46 * s, .32 * s, -math.cos(a) * .3 * s, -math.sin(a) * .3 * s, 1 if i in (2, 5) else 0))
    return out


def comb(k, h, hw, s=1.0, seed=7, g_top=.62, at=(0, 0, 0), tips=True, ribs=True, n=10, inner=1.0, rib_every=1, course=1.1):
    """Upright tubes of packed paste laid in rings, copper set in their seams, gaps between them for the wind (A1 2.1)."""
    ox, oy, oz = at; tubes = comb_tubes(hw, h, s, seed)
    if k.d == 2:   # far: one solid spindle of the tubes' own paste carries the mark (v0.3.7, F30: it kept the near colour)
        grow(k, .3); k.lathe([(0, 0), (2.25 * s, 0), (1.9 * s, h * .25), (1.2 * s, h * .6), (.55 * s, h * .92), (0, h)], (ox, oy, oz), (0, 1, 0), "paste", 8); return
    for i, (x, z, y0, y1, r0, r1, lx, lz, opt) in enumerate(tubes):
        tube(k, (ox + x, oy + y0, oz + z), (ox + x + lx, oy + y1, oz + z + lz), r0, r1, "paste", seed=seed + i, courses=max(3, int((y1 - y0) / course)), n=n, g0=.02, g1=g_top * y1 / h, opt=opt, inner=inner)
    if ribs:   # copper ribs set into each tube's outer face, up the seams of its courses: green only in the seam (the texture)
        for i, (x, z, y0, y1, r0, r1, lx, lz, opt) in enumerate(tubes):
            if i % rib_every: continue
            out = math.atan2(z, x) if i else 0.0
            for j, da in enumerate((-.55, .55) if i else (0.0, 2.1, 4.2)):
                a = out + da; d = V((math.cos(a), 0, math.sin(a))); pts = []
                for t in (0, .3, .6, .88):
                    c = V((ox + x + lx * t, oy + y0 + (y1 - y0) * t, oz + z + lz * t)); pts.append(c + d * ((r0 + (r1 - r0) * t) * 1.06 + .04))
                sweep(k, pts, .1 * s, .06 * s, "copperrib", n=5, g0=.7, g1=.8, opt=2 if (i + j) % 4 == 3 else 0, flat=.7)
    if tips:   # thin tips may rise past the height (owner answer 2): the central tube's spine and two of the inner ring
        x, z, y0, y1, r0, r1, lx, lz, _ = tubes[0]; sweep(k, [(ox + lx, oy + y1, oz + lz), (ox + .1, oy + y1 + 1.0 * s, oz), (ox + .25, oy + h * 1.1, oz - .1)], .16 * s, .02, "paste", n=5, g0=g_top, g1=g_top + .05)
        for x, z, y0, y1, r0, r1, lx, lz, _ in tubes[1:3]: sweep(k, [(ox + x + lx, oy + y1, oz + z + lz), (ox + x + lx * 1.3, oy + y1 + 1.6 * s, oz + z + lz * 1.3)], .1 * s, .015, "copperrib", n=4, g0=.78, g1=.82, opt=3)


def collar(k, r, h=.85, seed=3, at=(0, 0, 0)):
    """Turf collar and roots at a tower's foot (it holds the tower; roots hold the ground)."""
    ox, oy, oz = at; dome(k, (ox, oy, oz), r, r, h, "turf", seed=seed, lump=.07, n=22, rings=4, g0=.55, g1=.72, base=.3)
    if k.d < 2:
        for i in range(7):
            a = i * 2 * math.pi / 7 + .2 + .2 * rnd(seed, i); sweep(k, [(ox + math.cos(a) * r * .6, oy + .5, oz + math.sin(a) * r * .6), (ox + math.cos(a) * r * .9, oy + .25, oz + math.sin(a) * r * .9), (ox + math.cos(a + .1) * r * 1.0, oy + .02, oz + math.sin(a + .1) * r * 1.0)], .14, .04, "turf", n=4, g0=.6, g1=.7, opt=3 if i % 2 else 0, flat=.6)
        for i in range(2):   # small earth chimneys in the collar: mist out, faint glow at night
            a = 1.1 + i * 3.3; x, z = math.cos(a) * r * .72, math.sin(a) * r * .72; tube(k, (ox + x, oy + .2, oz + z), (ox + x, oy + .95, oz + z), .26, .16, "paste", seed=40 + i, courses=2, n=7, g0=.6, g1=.8, inner=.4)
            if k.d == 0: k.smoke((ox + x, oy + .95, oz + z), .16, .4)


@build("psy_tower")
def psy_tower(k):
    hw, hd, h = SIZE["psy_tower"]; collar(k, hw * .93); comb(k, h, hw)


@ruin("psy_tower")
def psy_tower_ruin(k):
    """Tubes broken in a ring, copper ribs lying in the turf collar, the paste core: its own marks, never a stump (A1 2.1)."""
    hw, hd, h = SIZE["psy_tower"]; collar(k, hw * .93, h=.6)
    for i, (x, z, y0, y1, r0, r1, lx, lz, opt) in enumerate(comb_tubes(hw, h)):
        top = (1.0 + 2.6 * rnd(11, i)) if i else 3.4; t = top / y1
        tube(k, (x, 0, z), (x + lx * t, top, z + lz * t), r0, r0 + (r1 - r0) * t, "paste", seed=i, courses=max(2, int(top / 1.1)), n=det(k, 9), g0=.02, g1=.3, lip=False, inner=.5)
    if k.d < 2:
        for i in range(6):   # ribs fallen outward into the collar
            a = i * 1.05 + .4; sweep(k, [(math.cos(a) * .9, .7, math.sin(a) * .9), (math.cos(a + .15) * 2.2, .35, math.sin(a + .15) * 2.2), (math.cos(a + .2) * 3.6, .08, math.sin(a + .2) * 3.6)], .085, .05, "copperrib", n=4, g0=.7, g1=.8, opt=2 if i % 3 == 2 else 0)
        for i in range(4):   # broken tube lengths lying in the collar
            a = i * 1.6 + 1.0; c = (math.cos(a) * 2.6, .35, math.sin(a) * 2.6); d = (math.cos(a + 1.2) * 1.3, .1, math.sin(a + 1.2) * 1.3)
            tube(k, (c[0] - d[0], c[1], c[2] - d[2]), (c[0] + d[0], c[1] + .1, c[2] + d[2]), .4, .35, "paste", seed=60 + i, courses=2, n=8, g0=.1, g1=.3, inner=.4, lip=False)


# ================================================================================================ the burrow

def heap_h(H0, lift):
    return lambda x, z: gr.burrow_ground(x, z) - H0 + lift


def mouth_s(x, z):
    return math.hypot(x, z - gr.MOUTH_AHEAD) / HIVE["burrowHeap"]["mouth"]


def throat(k, H0, open_=1.0, plug_broken=False, seed=5):
    """The gate in the mouth crater: a dark round throat going under the heap, its hood of paste, a resin-set shell collar with copper rib
    stubs, the packed apron on the crater's slopes, and the stone plug beside it (8.11 Gate; the guards at it are bugs, not plates)."""
    m = HIVE["burrowHeap"]; mz = gr.MOUTH_AHEAD; M = m["mouth"]; R = M * .5; gy = lambda x, z: gr.burrow_ground(x, z) - H0
    # the dark throat: the mark from far off as one mass of tone
    polar(k, lambda r, a: gy(math.cos(a) * r, mz + math.sin(a) * r) + .07, 0, R * (.55 if open_ < 1 else 1.0), det(k, 3, 1), det(k, 18, 8), lambda r, a, y, s: ("blackglass", .12, 0), c=(0, 0, mz))
    if open_ < 1: polar(k, lambda r, a: gy(math.cos(a) * r, mz + math.sin(a) * r) + .12 + .25 * (1 - r / R), R * .55, R * 1.05, 2, det(k, 18, 8), lambda r, a, y, s: ("earth", .3, 0), c=(0, 0, mz))   # half filled
    # the hood over its back half: the throat goes in under the heap
    n = det(k, 12, 5); pts = [(math.cos(a) * R * 1.05, gy(math.cos(a) * R * 1.05, mz + math.sin(a) * R * 1.05) + .15 + 1.0 * math.sin((a - math.pi) / math.pi * math.pi) ** .6 * (1 if open_ >= 1 else .5), mz + math.sin(a) * R * 1.05) for a in [math.pi + i * math.pi / n for i in range(n + 1)]]
    sweep(k, pts, .55, .55, "paste", n=6, g0=.08, g1=.22, flat=1.4)
    # the packed apron on the crater's slopes
    polar(k, lambda r, a: gy(math.cos(a) * r, mz + math.sin(a) * r) + .09, R * 1.25, M * 1.02, det(k, 3, 1), det(k, 32, 10), lambda r, a, y, s: ("paste", .3, 0), c=(0, 0, mz))
    # the collar: shell plates round the throat, set in resin, copper stubs between them
    n = det(k, 9, 5)
    for i in range(n):
        a = i * 2 * math.pi / n + .2; ca, sa = math.cos(a), math.sin(a); x, z = ca * R * 1.45, mz + sa * R * 1.45; y = gy(x, z) + .18
        plate(k, (x, y + .2, z), (ca * .8, 1, sa * .8), 1.2, .9, "shell", bow=.14, g=.45, opt=4 if i % 4 == 3 else 0, n=3, yaw=a)
        if k.d < 2:
            b = a + math.pi / n; x2, z2 = math.cos(b) * R * 1.3, mz + math.sin(b) * R * 1.3; sweep(k, [(x2, gy(x2, z2) + .05, z2), (math.cos(b) * R * 1.55, gy(x2, z2) + .7, mz + math.sin(b) * R * 1.55)], .11, .05, "copperrib", n=4, g0=.72, g1=.8, opt=2 if i % 3 == 0 else 0)
    if k.d < 2:
        sweep(k, [(math.cos(a) * R * 1.12, gy(math.cos(a) * R * 1.12, mz + math.sin(a) * R * 1.12) + .1, mz + math.sin(a) * R * 1.12) for a in [i * 2 * math.pi / 20 for i in range(21)]], .17, .17, "resin", n=5, g0=.48, g1=.5, closed=True)
    # the stone plug beside the gate, ready to be rolled across
    px, pz = R * 2.3, mz - .6; py = gy(px, pz) + .5
    if plug_broken:
        blob(k, (px, py - .25, pz), .7, .45, .55, "earth", g=.3, n=8, seed=21, yaw=.4); blob(k, (px + .9, py - .3, pz + .6), .5, .35, .45, "earth", g=.3, n=7, seed=22)
    else:
        blob(k, (px, py, pz), .95, .8, .5, "earth", g=.3, n=10, seed=21, yaw=.3)
        if k.d == 0: sweep(k, [(px - .6, py + .1, pz + .45), (px, py + .55, pz + .5), (px + .6, py + .1, pz + .45)], .07, .07, "resin", n=4, g0=.5, g1=.5)


def burrow_skin(k, H0, slump=0.0, torn=0.0):
    """A thin skin over the rules' exact heap (bodies walk through it): turf, its edge going under the land, shell plates set in it here
    and there; the mouth crater left to the gate."""
    R = gr.burrow_reach() + .6; cell = (.55, 1.1, 2.2)[k.d]; reach = gr.burrow_reach() + .8
    def h(x, z):
        base = gr.burrow_ground(x, z); e = min(1.0, base / .5); return base - H0 + (.16 - .12 * slump) * e - .35 * (1 - e)   # fallen: the skin sags onto the heap
    def pick(x, z, y):
        base = gr.burrow_ground(x, z)
        if base < .02 or mouth_s(x, z) < 1.0 or max(abs(x), abs(z)) > reach: return None
        if torn and wob(17, x * .5, z * .5) > 1 - torn * 2: return None
        return ("turf", .55 + .2 * min(1, base / 2.3), 0)
    field(k, h, -R, R, -R, R, cell, pick)
    if k.d < 2:
        for i in range(det(k, 9 if slump else 12, 5)):
            a = i * 2.39996 + 1; rr = 1.5 + 5.5 * gr.rnd(9, i); x, z = math.cos(a) * rr, math.sin(a) * rr - .5
            if mouth_s(x, z) < 1.6 or gr.burrow_ground(x, z) < .5: continue
            e = .05; nx = gr.burrow_ground(x - e, z) - gr.burrow_ground(x + e, z); nz = gr.burrow_ground(x, z - e) - gr.burrow_ground(x, z + e)
            plate(k, (x, h(x, z) - .02, z), (nx / (2 * e), 1, nz / (2 * e)), 1.3, 1.0, "shell", bow=.12, g=.5, opt=5 if i % 3 else 0, n=2, yaw=a)


def chimneys(k, H0, spots, g=.75):
    for i, (x, z) in enumerate(spots):
        y = gr.burrow_ground(x, z) - H0; tube(k, (x, y - .3, z), (x + .1, y + .9, z), .34, .2, "paste", seed=30 + i, courses=2, n=8, g0=g - .1, g1=g, inner=.4)   # a chimney with a vent is never left out (the vent would breathe in mid-air)
        if k.d == 0: k.smoke((x + .1, y + .9, z), .2, .5)


BURROW_CHIMNEYS = ((-2.6, -2.2), (2.2, -3.4), (.4, -4.6))   # on the back mound, away from where bodies walk to the mouth


@build("bug_burrow")
def bug_burrow(k):
    H0 = gr.burrow_ground(0, 0); burrow_skin(k, H0); throat(k, H0); chimneys(k, H0, BURROW_CHIMNEYS)


@ruin("bug_burrow")
def bug_burrow_ruin(k):
    """Mound slumped, throat half filled, plug broken; the mouth stays open. Burrows are never raised again, so this is the last state."""
    H0 = gr.burrow_ground(0, 0); burrow_skin(k, H0, slump=.25, torn=.25); throat(k, H0, open_=.5, plug_broken=True)
    if k.d < 2:
        for i in range(6): a = i * 1.1; r = 2 + 3 * rnd(4, i); x, z = math.cos(a) * r, math.sin(a) * r - 1; blob(k, (x, gr.burrow_ground(x, z) * .75 - H0 + .1, z), .5, .14, .7, "shell", g=.45, n=6, seed=50 + i, yaw=a)


# ================================================================================================ the dig (Seam)

def dig_depth():
    return min(2.0, SIZE["hive_pit"][2] * .67)   # owner answer 7: cut in about 2 m; the work's 3 m height is the rim and spoil


def dig_h(R, broken=False):
    """A spiral of steps down into the earth: shelves along a spiral arm, about a third of a metre each (A1 2.4)."""
    D = dig_depth(); turns = 2.2
    def h(r, a):
        if r > R: return .0
        q = ((R - r) / R) * turns + (a % (2 * math.pi)) / (2 * math.pi) / turns * .9; q = min(q, turns)
        step = math.floor(q * 3) / (3 * turns); return -D * min(1.0, step * 1.08) - (.05 if broken else 0)
    return h


@build("hive_pit")
def hive_pit(k):
    hw, hd, h = SIZE["hive_pit"]; R = hw * .84; D = dig_depth(); f = dig_h(R); k.m = Matrix.Translation((0, D, 0))   # its middle stands on the bottom of the cut
    def pick(r, a, y, slope):
        g = .2 + .6 * min(1, -y / D)
        return ("lumps", g, 0) if slope > .8 else ("earth", g, 0) if r > R * .2 else ("paste", g, 0)   # ore's own colour on the step faces (the game tints lumps by what it holds)
    polar(k, f, .0, R, det(k, 26, 5), det(k, 80, 14), pick)
    # the pale paste rim: the working face, where the diggers stand (they dig from outside it, HiveGrow)
    n = det(k, 40, 12); pts = [(math.cos(a) * (R + .35), .15 + .12 * wob(3, math.cos(a) * 2, math.sin(a) * 2), math.sin(a) * (R + .35)) for a in [i * 2 * math.pi / n for i in range(n + 1)]]
    sweep(k, pts, .48, .48, "paste", n=7, g0=.0, g1=.18, flat=1.25, closed=True)
    # the one ramp down: a sloped tongue of packed paste on the spiral's first arm
    grow(k, .9)
    if k.d < 2:
        sweep(k, [(R + .2, .1, -.3), (R * .8, -D * .18, -R * .45), (R * .45, -D * .45, -R * .7)], .5, .45, "paste", n=5, g0=.88, g1=.92, flat=1.8)
        for i in range(5): a = .7 + i * 1.2; blob(k, (math.cos(a) * (R + .8), .25, math.sin(a) * (R + .8)), .5, .3, .4, "lumps", g=.85, n=6, seed=70 + i, opt=1 if i % 2 else 0)   # broken ore set out on the rim


@ruin("hive_pit")
def hive_pit_ruin(k):
    """Rim broken, a black-glass pool on the lowest step (A1 2.4)."""
    hw, hd, h = SIZE["hive_pit"]; R = hw * .84; D = dig_depth(); f = dig_h(R, broken=True); k.m = Matrix.Translation((0, D, 0))
    polar(k, f, .0, R, det(k, 22, 5), det(k, 64, 12), lambda r, a, y, s: ("lumps", .4, 0) if s > .8 else ("earth", .4, 0))
    grow(k, .5); polar(k, lambda r, a: -D * .72, 0, R * .5, det(k, 4, 2), det(k, 24, 8), lambda r, a, y, s: ("blackglass", .9, 0))
    n = det(k, 40, 12)
    for seg in range(4):   # the rim in broken lengths
        a0 = seg * math.pi / 2 + .3; a1 = a0 + math.pi / 2 - .6
        sweep(k, [(math.cos(a) * (R + .35), .1, math.sin(a) * (R + .35)) for a in [a0 + (a1 - a0) * i / max(2, n // 4) for i in range(max(2, n // 4) + 1)]], .4, .3, "paste", n=6, g0=.0, g1=.18, flat=1.2)
    if k.d < 2:
        for i in range(6): a = i * 1.04 + .5; blob(k, (math.cos(a) * (R - .4), -.2, math.sin(a) * (R - .4)), .5, .3, .35, "paste", g=.2, n=6, seed=80 + i, yaw=a)


# ================================================================================================ the sap garden

GARDEN_STEPS = 5


def garden_bands(R):
    """(r0, r1, height) of each curved terrace, the top one in the middle: water runs down step by step (8.11 Gardens)."""
    H = SIZE["hive_garden"][2] * .9; out = []; w = R / (GARDEN_STEPS + .4)
    for i in range(GARDEN_STEPS): out.append((i * w + (0 if i == 0 else 0), (i + 1) * w, H * (1 - i / GARDEN_STEPS)))
    return out


def garden_arcs(i):
    """Each terrace is cut into curved lengths with gaps where the water drops to the next."""
    n = (1, 3, 4, 5, 6)[i]; gap = (0, .35, .3, .25, .22)[i]; off = i * .7
    return [(off + j * 2 * math.pi / n + gap / 2, off + (j + 1) * 2 * math.pi / n - gap / 2) for j in range(n)] if n > 1 else [(0, 2 * math.pi)]


@build("hive_garden")
def hive_garden(k, ruined=False):
    """Flat-based curved terraces, black-glass water along each step, curved rows of amber sap pods: the tended crop (A1 2.5)."""
    hw, hd, h = SIZE["hive_garden"]; R = hw * .96
    for i, (r0, r1, y) in enumerate(garden_bands(R)):
        for j, (a0, a1) in enumerate(garden_arcs(i)):
            if ruined and (i + j) % 3 == 1: y_ = y * .35
            else: y_ = y
            terrace(k, (0, 0, 0), max(r0, .01), r1, a0, a1, y_, "paste", g=.05 + .1 * i, n=det(k, int(10 + 5 * i), 4), opt=0)
            if k.d < 2 and r1 - r0 > .5:   # the water channel along the back of the step, under the riser above
                grow(k, .82); terrace(k, (0, -.02, 0), r0 + .05, r0 + .45, a0, a1, y_ + .04, "blackglass", g=.82, n=det(k, int(8 + 5 * i), 4), lip=0)
            if not ruined or (i + j) % 2 == 0:   # crop: rows of amber pods along the step, curved
                rows = 1 if r1 - r0 < 1.4 else 2
                for row in range(rows):
                    rr = r0 + .7 + (r1 - r0 - .9) * (row + .5) / rows; L = (a1 - a0) * rr; m = max(1, int(L / (1.0 if k.d == 0 else 2.2)))
                    for p in range(m):
                        a = a0 + (a1 - a0) * (p + .5) / m; x, z = math.cos(a) * rr, math.sin(a) * rr; s = .75 + .4 * rnd(i * 31 + j, p)
                        if ruined and rnd(5, p + 7 * i) < .6: blob(k, (x, y_ + .05, z), .4 * s, .06, .4 * s, "sap", g=.95, n=6, seed=p)   # burst
                        elif k.d == 2: blob(k, (x, y_ + .3, z), .45, .32, .45, "sap", g=.95, n=4, seed=p)
                        else: blob(k, (x, y_ + .34 * s, z), .33 * s, .36 * s, .33 * s, "sap", g=.9 + .08 * rnd(p, i), n=8, seed=p + i * 7, opt=7 if rnd(9, p * 3 + i) < .25 else 0); sweep(k, [(x, y_, z), (x, y_ + .12, z)], .07, .05, "turf", n=4, g0=.6, g1=.6) if k.d == 0 else None
    if ruined:   # flooded: black water on the low steps, a broken terrace spilt outward
        r0, r1, y = garden_bands(R)[-1]; grow(k, .9); polar(k, lambda r, a: y + .12, r0 - .4, r1 - .2, 1, det(k, 48, 12), lambda r, a, yy, s: ("blackglass", .9, 0) if math.sin(a * 3) > -.3 else None)
        for i in range(5): a = 2.2 + i * .25; blob(k, (math.cos(a) * (R - .2), .2, math.sin(a) * (R - .2)), .8, .3, .6, "paste", g=.1, n=6, seed=90 + i, yaw=a)


@ruin("hive_garden")
def hive_garden_ruin(k):
    """Trampled, flooded steps (A1 2.5)."""
    hive_garden(k, ruined=True)


# ================================================================================================ the bug hole

def hole_r():
    return HIVE["tunnel"]["hole"]


def from_floor(k, fallen=False):
    """The game sets a work at the ground height of its middle: for a hole, the crater's floor (the rules dig it as the hole opens)."""
    k.m = Matrix.Translation((0, -gr.hole_ground(0, 0, fallen), 0))


def hole_lining(k, fallen=False):
    """The Underminer's spiral bore, its paste lining begun at once, shaped for the rules' crater; raw thrown earth round it (A1 2.6)."""
    r = hole_r(); lip = .08
    def h(rr, a): return gr.hole_ground(math.cos(a) * rr, math.sin(a) * rr) + lip + .07 * math.sin(a * 2 - rr * 3.2)   # the bore's spiral ridges
    polar(k, h, r * .38, r * .96, det(k, 6, 2), det(k, 28, 8), lambda rr, a, y, s: ("paste", .1 + .2 * (1 - rr / r), 0))
    polar(k, lambda rr, a: h(rr, a) + .02, 0, r * .42, det(k, 2, 1), det(k, 16, 8), lambda rr, a, y, s: ("blackglass", .05, 0))   # the dark bore going down


def thrown_earth(k, n, r0, r1, seed=1, g=.2):
    for i in range(det(k, n, 4)):
        a = i * 2.39996 + rnd(seed, i); rr = r0 + (r1 - r0) * rnd(seed + 1, i) ** .7; x, z = math.cos(a) * rr, math.sin(a) * rr; s = 1.2 - .7 * (rr - r0) / (r1 - r0)
        blob(k, (x, gr.hole_ground(x, z) + .05, z), .55 * s, .3 * s, .45 * s, "earth", g=g, n=6, seed=seed * 13 + i, yaw=a, opt=1 if i % 4 == 3 else 0)


@build("bug_hole")
def bug_hole(k):
    """Open: it stays open until our Engineers shovel it shut or explosives close it (owner answer 10)."""
    from_floor(k); r = hole_r(); hole_lining(k); thrown_earth(k, 16, r * 1.05, r * 2.1)


@ruin("bug_hole")
def bug_hole_ruin(k):
    """Blown in by explosives: the bore caved, a sunken scar shaped for the rules' larger crater (1.6 r), broken lining in it."""
    from_floor(k, True); r = hole_r() * 1.6
    def h(rr, a): return gr.hole_ground(math.cos(a) * rr, math.sin(a) * rr, fallen=True) + .06 + .1 * wob(5, math.cos(a) * 3, math.sin(a) * 3, rr)
    polar(k, h, 0, r * .9, det(k, 5, 2), det(k, 22, 8), lambda rr, a, y, s: ("earth", .15 + .3 * rr / r, 0))
    for i in range(det(k, 20, 6)):   # the broken pale lining caved in: its mark
        a = i * 2.39996; rr = r * (.1 + .66 * rnd(3, i)); x, z = math.cos(a) * rr, math.sin(a) * rr; plate(k, (x, gr.hole_ground(x, z, True) + .14, z), (math.sin(a) * .35, 1, math.cos(a) * .25), 2.3, 1.6, "paste", bow=.1, g=.05 + .2 * i / 20, n=2, yaw=a)
    thrown_earth(k, 8, r * .9, r * 1.35, seed=4, g=.6)


def bug_hole_filled(k):
    """Closed by our men: tamped raw earth to the brim, spade marks, spoil round it: a man-made scar, ours (owner answer 10)."""
    from_floor(k); r = hole_r()
    def h(rr, a): return max(gr.hole_ground(math.cos(a) * rr, math.sin(a) * rr) + .1, .05 + .03 * math.sin(a * 9 + rr * 2)) if rr < r * .95 else gr.hole_ground(math.cos(a) * rr, math.sin(a) * rr) + .06
    polar(k, h, 0, r * 1.2, det(k, 5, 2), det(k, 24, 8), lambda rr, a, y, s: ("earth", .5, 0))
    if k.d < 2:
        for i in range(10): a = i * .63; x, z = math.cos(a) * r * .55, math.sin(a) * r * .55; blob(k, (x, .1, z), .35, .05, .12, "earth", g=.5, n=4, seed=i, yaw=a + 1.57)   # spade cuts
    for i in range(det(k, 10, 3)): a = i * .628 + .3; x, z = math.cos(a) * r * 1.25, math.sin(a) * r * 1.25; blob(k, (x, .1, z), .5, .22, .35, "earth", g=.5, n=6, seed=40 + i, yaw=a)


EXTRA["bug_hole_filled"] = bug_hole_filled


# ================================================================================================ the Hive (the Great Comb)

def hive_parts(k, fallen=False):
    hw, hd, H = SIZE["hive"]; R = hw * .74; Hm = H * .3
    # the household mound: under its turf the pale cells and stores lie ready to show when it is torn (hurt to the frame)
    if k.d < 2:
        for i in range(det(k, 22, 8)):
            a = i * 2.39996; t = (i % 5) / 5; rr = R * (.55 + .32 * t); y = Hm * (.25 + .5 * (1 - t) * rnd(2, i))
            blob(k, (math.cos(a) * rr, y, math.sin(a) * rr), 1.3, 1.0, 1.3, "shell" if i % 3 else "resin", g=.3, n=8, seed=i, yaw=a)
    i0 = len(k.faces)
    if fallen:   # split: two halves slumped apart, the cells showing between
        for side in (-1, 1):
            dome(k, (side * 3.0, -.5, 0), R * .62, R * .95, Hm * .7, "turf", seed=11 + side, lump=.14, n=26, rings=7, g0=.45, g1=.7, base=.4)
    else:
        dome(k, (0, 0, 0), R, R, Hm, "turf", seed=11, lump=.08, n=40, rings=9, g0=.45, g1=.7, base=.5)
    mound = (i0, len(k.faces))
    if k.d == 2:   # far: the mound, and the Great Comb as one mass of its paste (v0.3.7, F30); fallen, only its snapped stumps stand
        grow(k, .3)
        if fallen: h_ = gr.lying_on(k, *mound)(0, 0); k.lathe([(0, 0), (6.5, 0), (5.6, 4.0), (0, 4.6)], (0, (h_[0].y if h_ else Hm * .6) - .5, 0), (0, 1, 0), "paste", 10)
        else: k.lathe([(0, 0), (6.5, 0), (5.2, H * .45), (3.4, H * .8), (1.2, H * .98), (0, H)], (0, Hm * .8, 0), (0, 1, 0), "paste", 10)
        return
    # the Great Comb: several Combs grown into one on the crown (8.11), the same from every side (owner answer 8)
    top = Hm * .92
    if fallen:   # v0.3.7: the stumps and the snapped lengths stand and lie on the slumped mound (they stood at the whole mound's height, in the air)
        on = gr.lying_on(k, *mound); at_ = lambda x, z, d: (on(x, z)[0].y if on(x, z) else d)
        for i, (x, z) in enumerate([(0, 0)] + [(math.cos(a) * 4.6, math.sin(a) * 4.6) for a in (0, 1.57, 3.14, 4.71)]):
            for j, (tx, tz, y0, y1, r0, r1, lx, lz, opt) in enumerate(comb_tubes(3, 10, 1.6 if i == 0 else 1.25, seed=20 + i)):
                stub = 1.5 + 5 * rnd(i, j); foot = at_(x + tx, z + tz, top) - .5; tube(k, (x + tx, foot, z + tz), (x + tx, foot + .5 + stub, z + tz), r0, r0 * .9, "paste", seed=j, courses=max(2, int(stub)), n=8, g0=.02, g1=.3, lip=False, inner=.6)
        for i in range(5):   # snapped lengths lying down the mound
            a = i * 1.26 + .3; p0, p1 = (math.cos(a) * 7, math.sin(a) * 7), (math.cos(a + .1) * 13, math.sin(a + .1) * 13)
            c0 = V((p0[0], at_(*p0, Hm * .65) + .55, p0[1])); c1 = V((p1[0], at_(*p1, Hm * .2) + .45, p1[1]))
            tube(k, c0, c1, .9, .7, "paste", seed=70 + i, courses=4, n=9, g0=.1, g1=.3, lip=False, inner=.6)
    else:
        comb(k, H - top, 3, s=1.6, seed=20, g_top=.62, at=(0, top - .6, 0), n=8, inner=0, course=2.2)
        for i, a in enumerate((0.0, 1.5708, 3.1416, 4.7124)):
            comb(k, (H - top) * .72, 3, s=1.25, seed=21 + i, g_top=.6, at=(math.cos(a + .78) * 4.8, top - 1.2, math.sin(a + .78) * 4.8), tips=i % 2 == 0, n=7, inner=0, rib_every=2, course=2.6)
    # the Mason's path winding up (paste, packed by feet): a flat ribbon lying along the mound, its edges sunk in it (v0.3.7, F28; fallen, it
    # lies on the slumped halves, where the old one hung in the air over them)
    n = det(k, 60, 20); pts = []
    for i in range(n + 1):
        t = i / n; a = t * 2 * math.pi * 1.25 + .4; rr = R * (.97 - .7 * t); pts.append((math.cos(a) * rr, math.sin(a) * rr))
    if fallen: pts = pts[:n // 3] + [None] + pts[n // 3 + 4: 2 * n // 3] + [None] + pts[2 * n // 3 + 3:]
    gr.path_on(k, gr.lying_on(k, *mound), pts, .55, .45, "paste", .15, n=5, g0=.1, g1=.3, flat=2.2)
    # four gates, one to each side: a low round throat set in resin, a stone plug beside it; the guards at it are bugs, not plates
    for i in range(4):
        a = i * math.pi / 2 + .78; ca, sa = math.cos(a), math.sin(a); gx, gz = ca * R * 1.0, sa * R * 1.0   # at the mound's foot, standing out of it
        tube(k, (gx - ca * 4, .3, gz - sa * 4), (gx + ca * .8, 1.0, gz + sa * .8), 1.9, 1.75, "paste", seed=100 + i, courses=3, n=12, g0=.1, g1=.25, lip=False, inner=0)
        blob(k, (gx + ca * .55, 1.0, gz + sa * .55), .18, 1.5, 1.55, "blackglass", g=.2, n=10, seed=105 + i, yaw=-a)   # the dark throat
        sweep(k, [(gx + ca * .9 + math.cos(b) * (-sa) * 1.95, 1.0 + math.sin(b) * 1.95 * .9, gz + sa * .9 + math.cos(b) * ca * 1.95) for b in [j * math.pi / 8 for j in range(9)]], .3, .3, "resin", n=6, g0=.5, g1=.55)
        px, pz = gx + ca * 1.4 - sa * 2.9, gz + sa * 1.4 + ca * 2.9; blob(k, (px, .7, pz), 1.0, .85, .55, "earth", g=.3, n=10, seed=110 + i, yaw=a)
    # earth chimneys on the shoulder: mist by day, a faint breathing glow at night
    for i in range(6):
        a = i * 1.047 + .4; rr = R * .62; y = Hm * (1 - (.62) ** 2) ** .5; x, z = math.cos(a) * rr, math.sin(a) * rr
        tube(k, (x, y - .6, z), (x * 1.02, y + 1.6, z * 1.02), .7, .42, "paste", seed=120 + i, courses=3, n=9, g0=.6, g1=.8, inner=.6)   # never left out: it carries a vent
        if k.d == 0: k.smoke((x * 1.02, y + 1.6, z * 1.02), .4, .7)
    # round the foot, inside the footprint: the nursery, the store, the Turning place and the Name wall
    for q in range(4):
        a = q * math.pi / 2; ca, sa = math.cos(a), math.sin(a)
        if q == 0:   # nursery domes (small round rooms off a warm passage)
            for j in range(5): b = a - .35 + j * .18; rr = R + 1.8 + .9 * (j % 2); dome(k, (math.cos(b) * rr, 0, math.sin(b) * rr), 1.5, 1.5, 1.3, "paste", seed=130 + j, lump=.06, n=12, rings=4, g0=.5, g1=.75, base=.2)
        elif q == 1:   # the store: slabs stacked by kind, a path between
            for j in range(3):
                b = a - .22 + j * .22; rr = R + 2.6; cx, cz = math.cos(b) * rr, math.sin(b) * rr
                for s in range(4 - j % 2): blob(k, (cx, .14 + s * .27, cz), 1.0 - .06 * s, .15, .7 - .04 * s, ("shell", "paste", "shell")[j], g=.4, n=8, seed=160 + j * 4 + s, lump=.1, yaw=b + s * .1, opt=5 if s == 3 else 0)   # v0.3.7 (F29): rounded cakes, nothing square
        elif q == 2:   # the Turning place: a shallow planted spiral, the dead laid in rows, ours beside theirs (8.11)
            c = V((ca * (R + 3.0), 0, sa * (R + 3.0)))
            for j in range(det(k, 14, 6)):
                t = j / 14; b = t * 2 * math.pi * 1.3; rr = 3.4 - 2.6 * t; p = c + V((math.cos(b) * rr, .08, math.sin(b) * rr)); ours = j % 3 == 1
                blob(k, p, (.28 if ours else .45), .16, (.95 if ours else 1.35), "paste" if ours else "shell", g=.5, n=6, seed=140 + j, yaw=-b)
            polar(k, lambda r_, a_: .04, .2, 3.9, det(k, 3, 1), det(k, 24, 8), lambda r_, a_, y, s: ("turf", .7, 0) if math.sin(a_ + r_ * 2.4) > .2 else None, c=c)
        else:   # the Name wall: a long curved bank of smooth set resin, fine marks cut all over it
            rr = R + 3.2; a0, a1 = a - .28, a + .28; nn = det(k, 18, 6)
            surface_pts = lambda u, v: (math.cos(a0 + (a1 - a0) * u) * (rr + .6 * (1 - v)), 1.6 * math.sin(v * math.pi / 2) * (1 - .3 * abs(2 * u - 1) ** 3), math.sin(a0 + (a1 - a0) * u) * (rr + .6 * (1 - v)))
            gr.surface(k, surface_pts, nn, det(k, 4, 2), "resin", g=lambda v: .78, wrap=False, out=(0, .8, 0))
            if k.d == 0:
                for j in range(40):
                    u = (j + .5) / 40; b = a0 + (a1 - a0) * u; y = .35 + 1.0 * rnd(7, j); rr2 = rr + .6 * (1 - (y / 1.6)) + .03
                    k.face([V((math.cos(b) * rr2, y, math.sin(b) * rr2)), V((math.cos(b + .004) * rr2, y, math.sin(b + .004) * rr2)), V((math.cos(b + .004) * rr2, y + .18, math.sin(b + .004) * rr2)), V((math.cos(b) * rr2, y + .18, math.sin(b) * rr2))][::-1], "paste", 0.0)


@build("hive")
def hive(k):
    """v0.1.2 (warrenart): the Hive is built to scale and enterable by hive_inside.py (write_all hands it over, with its rooms file)."""
    import hive_inside; hive_inside.hive_inside(k)


@ruin("hive")
def hive_ruin(k):
    """War won, it stays: towers snapped, the mound split showing pale empty cells and the store; the spiral of the dead whole."""
    hive_parts(k, fallen=True)


# ================================================================================================ v0.3.3 (v033-ages, H02): the Hive's grown works
# The Hive's mirror of our ages (GAME_BIBLE 8.40): it does not research, it grows three works in the open beside the Great Comb, out of its stock and its dead carried home. Our soldiers
# call them the Meat pile, the Smoke hole and the Cocoon shed. Low, round, ribbed, sitting in the land; copper only in ribs, green only in their seams; nothing square, no orange, no glow
# but the Hearth's dull slow breath at night (its vents). Every face carries its growth order (frame first, the life last), so the outline rises in the right order as the Masons raise it.

def ellipse(rx, rz, n, y=0.0, a0=0.0, a1=2 * math.pi, wobble=0.0, seed=1):
    return [(math.cos(a) * rx * (1 + wobble * wob(seed, math.cos(a), math.sin(a))), y, math.sin(a) * rz * (1 + wobble * wob(seed, math.cos(a), math.sin(a)))) for a in [a0 + (a1 - a0) * i / n for i in range(n + 1)]]


def wrapped(k, c, yaw, length, width, ours, g, seed, opt=0):
    """One of the dead, laid out and wrapped: theirs a broad shape with the hint of legs folded under, wrapped in pale paste and glazed with sap; ours a narrow plain one."""
    x, y, z = c
    if ours: blob(k, (x, y + .2, z), width * .45, .22, length * .5, "paste", g=g, n=7, seed=seed, yaw=yaw, opt=opt); return
    blob(k, (x, y + .28, z), width * .5, .3, length * .5, "paste", g=g, n=8, seed=seed, yaw=yaw, opt=opt)
    if k.d == 0:
        blob(k, (x, y + .52, z), width * .12, .07, length * .4, "resin", g=min(1, g + .04), n=6, seed=seed + 1, yaw=yaw, opt=opt)   # the resin seam it is sealed with
        for s in (-1, 1): blob(k, (x + math.cos(yaw) * s * width * .5, y + .15, z - math.sin(yaw) * s * width * .5), .16, .12, length * .3, "paste", g=g, n=5, seed=seed + 2 + s, yaw=yaw, opt=opt)   # the folded legs


def turning_place_parts(k, fallen=False):
    """The Turning place (Meat pile): a low sunken oval ring of packed earth and resin, the dead laid in rows in it (a few of ours among them, plain wrapped shapes), small keeper
    mounds on its rim, a quiet low dome at one end. No glow. Fallen: the rim broken, the dome slumped open, the rows scattered."""
    hw, hd, h = SIZE["turning_place"]; RX, RZ = hw * .86, hd * .84
    # the sunken floor: packed earth, a little below the land, paste paths between the rows
    grow(k, .05); field(k, lambda x, z: -.35 + .3 * ((x / RX) ** 2 + (z / RZ) ** 2) ** 2, -RX, RX, -RZ, RZ, (1.1, 2.2, 5.0)[k.d],
                        lambda x, z, y: None if (x / RX) ** 2 + (z / RZ) ** 2 > 1 else ("paste" if abs((z / 1.9) % 1 - .5) > .38 else "earth", .1, 0))
    # the rim: a bank of paste set with resin, in broken lengths when fallen
    n = det(k, 48, 14); rim = ellipse(RX + .4, RZ + .4, n, .1, wobble=.04, seed=3)
    if fallen:
        for s in range(4):
            part = rim[s * n // 4 + 2: (s + 1) * n // 4 - 1]
            if len(part) > 2: sweep(k, part, .7, .6, "paste", n=6, g0=.0, g1=.2, flat=1.5)
    else:
        sweep(k, rim, .8, .8, "paste", n=7, g0=.0, g1=.2, flat=1.6, closed=True)
        if k.d < 2: sweep(k, [(x, y + .55, z) for x, y, z in ellipse(RX + .4, RZ + .4, n, .1, wobble=.04, seed=3)], .2, .2, "resin", n=5, g0=.22, g1=.25, closed=True)
    # copper ribs over the rim, holding the bank, green in their seams
    if k.d < 2:
        for i in range(det(k, 18, 8)):
            a = i * 2 * math.pi / det(k, 18, 8) + .1; ca, sa = math.cos(a), math.sin(a)
            if fallen and i % 3 == 1: continue
            sweep(k, [(ca * (RX - .6), -.2, sa * (RZ - .6)), (ca * (RX + .4), .95, sa * (RZ + .4)), (ca * (RX + 1.3), -.1, sa * (RZ + 1.1))], .14, .08, "copperrib", n=4, g0=.25, g1=.32, opt=3 if i % 2 else 0)
    # the quiet low dome at its west end, where they are turned: shell over a paste mound, a dark low door facing the rows
    dx = -RX * .72
    if fallen:
        dome(k, (dx, -.4, 0), 3.0, 3.6, 2.0, "paste", seed=21, lump=.16, n=20, rings=5, g0=.3, g1=.6, base=.3)
        for i in range(det(k, 7, 3)): a = i * .9; plate(k, (dx + math.cos(a) * 3.4, .3, math.sin(a) * 3.9), (math.cos(a), .4, math.sin(a)), 1.6, 1.2, "shell", bow=.2, g=.5, n=2, yaw=a)
    else:
        dome(k, (dx, 0, 0), 3.4, 4.0, 4.6, "paste", seed=21, lump=.07, n=24, rings=7, g0=.3, g1=.62, base=.3)
        if k.d < 2:
            for i in range(det(k, 10, 5)):
                a = i * 2 * math.pi / det(k, 10, 5); ca, sa = math.cos(a), math.sin(a)
                sweep(k, [(dx + ca * 3.5, 0, sa * 4.1), (dx + ca * 2.6, 3.0, sa * 3.0), (dx + ca * .4, 4.6, sa * .5)], .16, .07, "copperrib", n=4, g0=.6, g1=.7)
            for j in range(det(k, 8, 4)):
                a = j * 2 * math.pi / det(k, 8, 4) + .3; plate(k, (dx + math.cos(a) * 2.6, 2.6, math.sin(a) * 3.0), (math.cos(a), .8, math.sin(a)), 1.8, 1.4, "shell", bow=.16, g=.66, n=2, yaw=a, opt=4 if j % 3 == 2 else 0)
        tube(k, (dx + 2.4, .2, 0), (dx + 3.6, 1.0, 0), 1.0, .95, "paste", seed=25, courses=2, n=10, g0=.6, g1=.66, lip=True, inner=.6)
        blob(k, (dx + 3.65, 1.0, 0), .12, .8, .8, "blackglass", g=.66, n=8, seed=26)
    # keeper mounds on the rim
    for i in range(det(k, 6, 4)):
        a = .6 + i * 2 * math.pi / 6; x, z = math.cos(a) * (RX + .9), math.sin(a) * (RZ + .9)
        if x < dx + 3.5: continue
        dome(k, (x, 0, z), 1.3, 1.1, 1.4 * (.5 if fallen else 1), "turf" if i % 2 else "paste", seed=30 + i, lump=.12, n=12, rings=4, g0=.75, g1=.85, base=.2)
    # the dead in rows, heads to the dome; a few of ours among them
    rows = 5; per = det(k, 9, 4); r = 0
    for row in range(rows):
        z = -RZ * .62 + row * (RZ * 1.24) / (rows - 1)
        for i in range(per):
            x = dx + 4.8 + i * (RX - dx - 6.0) / max(1, per - 1); s = rnd(row * 17 + i, 3); ours = rnd(row * 5 + i, 11) < .16
            if (x / RX) ** 2 + (z / RZ) ** 2 > .8: continue
            yaw = math.pi / 2 + (s - .5) * .2 + ((rnd(row, i) - .5) * 1.8 if fallen else 0); y = -.3
            if fallen and rnd(i, row + 40) < .35: continue
            wrapped(k, (x + ((rnd(i, row) - .5) * 1.5 if fallen else 0), y, z), yaw, 2.6 if not ours else 1.9, 1.0 if not ours else .5, ours, .82 + .1 * s, 200 + r, opt=6 if s > .8 else 0); r += 1


@build("turning_place")
def turning_place(k):
    turning_place_parts(k)


@ruin("turning_place")
def turning_place_ruin(k):
    turning_place_parts(k, fallen=True)


def hearth_parts(k, fallen=False):
    """The Hearth (Smoke hole): a rib-vaulted chimney mound, the tallest of their works, a ring of squat crucible pots round its foot with moulds cut in the ground beside them;
    a dull deep-red slow glow breathes in the pots' mouths and the chimney at night (its vents), never orange. Fallen: the chimney fallen in, the pots broken and cold."""
    hw, hd, H = SIZE["hearth"]; R = hw * .62
    # the mound it stands in: turf over packed paste
    grow(k, 0)
    dome(k, (0, 0, 0), R, R, 3.6 * (.7 if fallen else 1), "turf", seed=41, lump=.1, n=32, rings=6, g0=.0, g1=.25, base=.4)
    polar(k, lambda r, a: .06, R * .98, hw * .95, det(k, 2, 1), det(k, 40, 12), lambda r, a, y, s: ("paste", .1, 0) if math.sin(a * 5 + r) > -.6 else None)
    # the chimney: packed paste tapering up, ribbed in copper from its foot to near its top
    top = H - .5 if not fallen else H * .45
    tube(k, (0, 2.0, 0), (0, top, 0), 3.0, 1.3, "paste", seed=42, courses=10 if not fallen else 4, n=16, g0=.25, g1=.6, lip=not fallen, inner=1.6)
    if not fallen:
        if k.d < 2:
            for i in range(det(k, 8, 4)):
                a = i * 2 * math.pi / det(k, 8, 4) + .2; ca, sa = math.cos(a), math.sin(a)
                sweep(k, [(ca * (R - 1.0), 1.6, sa * (R - 1.0)), (ca * 3.6, 4.2, sa * 3.6), (ca * 2.4, 9.0, sa * 2.4), (ca * 1.55, top - 1.4, sa * 1.55)], .3, .14, "copperrib", n=5, g0=.6, g1=.72)
        k.smoke((0, top + .3, 0), 1.0, 1.0)   # the chimney breathes: a dark plume by day, a dull glow at night
    else:
        tube(k, (2.0, top * .55, -1.0), (9.0, .6, -3.5), 1.6, 1.1, "paste", seed=43, courses=4, n=12, g0=.3, g1=.45, lip=False, inner=.6)   # its upper part fallen down the mound
    # the crucible pots round its foot, mouths dark, the moulds cut beside them
    n = 7
    for i in range(n):
        a = i * 2 * math.pi / n + .35; ca, sa = math.cos(a), math.sin(a); x, z = ca * (R + 1.4), sa * (R + 1.4)
        if fallen and i % 2:
            for j in range(3): b = a + (j - 1) * .5; plate(k, (x + math.cos(b) * .9, .3, z + math.sin(b) * .9), (math.cos(b), .7, math.sin(b)), 1.0, .8, "shell", bow=.2, g=.55, n=2, yaw=b)
            continue
        tube(k, (x, -.2, z), (x, 1.9 if not fallen else 1.1, z), 1.25, .85, "paste", seed=50 + i, courses=3, n=12, g0=.5, g1=.65, lip=True, inner=.9)
        if k.d < 2: sweep(k, [(x + math.cos(b) * 1.05, 1.35, z + math.sin(b) * 1.05) for b in [j * 2 * math.pi / 12 for j in range(13)]], .12, .12, "resin", n=4, g0=.66, g1=.68, closed=True)
        if not fallen: k.smoke((x, 2.0, z), .5, .55)   # a pot's breath: a faint red at night
        mx, mz = ca * (R + 3.6), sa * (R + 3.6)   # its mould: an oval cut in the ground, black where it is filled
        polar(k, lambda r_, a_: .03, 0, 1.0, 1, det(k, 12, 6), lambda r_, a_, y, s: ("blackglass", .8, 0), c=(mx, 0, mz))
        if k.d < 2: sweep(k, [(mx + x_, .06, mz + z_) for x_, _, z_ in ellipse(1.1, 1.1, det(k, 12, 6))], .12, .12, "paste", n=4, g0=.78, g1=.8, closed=True)


@build("hearth")
def hearth(k):
    hearth_parts(k)


@ruin("hearth")
def hearth_ruin(k):
    hearth_parts(k, fallen=True)


COCOONS = ("lumps", "copperrib", "blackglass", "shell")   # each rank one material: iron grey, copper, coal black, pale shell


def moulting_parts(k, fallen=False):
    """The Moulting hall (Cocoon shed): the biggest and lowest of their works, ranks of cocoons under a long ribbed shell roof, each rank the colour of one material, some split open.
    Fallen: the roof down in plates, the cocoons torn."""
    hw, hd, H = SIZE["moulting_hall"]; L = hw * .9; W = hd * .78
    grow(k, 0); field(k, lambda x, z: .02, -L - 1, L + 1, -W - 1, W + 1, (1.4, 2.8, 6.0)[k.d], lambda x, z, y: ("paste", .05, 0) if (x / (L + 1)) ** 2 + (z / (W + 1)) ** 2 <= 1 + .12 * wob(9, x * .3, z * .3) else None)   # the trodden floor, an oval
    # the ribs: copper arches across it every few metres, set in paste feet
    nr = det(k, 9, 4)
    for i in range(nr):
        x = -L + .8 + i * (2 * L - 1.6) / (nr - 1)
        if fallen and i % 2: continue
        pts = [(x, -.2 + (H - 1.0) * math.sin(t) ** .8, -W * math.cos(t)) for t in [j * math.pi / 10 for j in range(11)]]
        if fallen: pts = pts[:3 + i % 3]   # snapped: a stub of each rib still stands
        sweep(k, pts, .3, .3, "copperrib", n=5, g0=.0, g1=.2); blob(k, (x, .2, -W), .7, .5, .7, "paste", g=.05, n=8, seed=60 + i); blob(k, (x, .2, W), .7, .5, .7, "paste", g=.05, n=8, seed=70 + i)
    # the shell roof over the ribs' tops, its eaves lifted so the ranks show beneath
    if not fallen:
        def P(u, v):
            t = math.pi * (.22 + .56 * v); x = -L + 2 * L * u; return (x, (H - .8) * math.sin(t) ** .8 + .15 * math.sin(u * nr * math.pi) ** 2, -(W + .2) * math.cos(t))
        gr.surface(k, P, det(k, 36, 10), det(k, 8, 3), "shell", g=lambda v: .42 + .1 * abs(v - .5), wrap=False, out=(0, -6, 0))
        if k.d == 0:
            for i in range(30): u = rnd(81, i); v = rnd(82, i); x, y, z = P(u, v); plate(k, (x, y + .1, z), (0, 1, -z * .2), 1.3, 1.0, "shell", bow=.14, g=.55, n=2, yaw=u * 9, opt=5 if i % 3 else 0)
    else:
        for i in range(det(k, 14, 6)):
            x = -L + rnd(91, i) * 2 * L; z = (rnd(92, i) - .5) * 2 * W * .9; plate(k, (x, .3 + rnd(93, i) * .6, z), (rnd(94, i) - .5, 1, rnd(95, i) - .5), 2.4, 1.8, "shell", bow=.2, g=.45, n=2, yaw=rnd(96, i) * 6)
    # the ranks of cocoons along its length, one material to a rank; some split open, wet sap inside
    per = det(k, 13, 5); ranks = len(COCOONS)
    for rk, layer in enumerate(COCOONS):
        z = -W * .7 + rk * (W * 1.4) / (ranks - 1)
        for i in range(per):
            x = -L + 1.6 + i * (2 * L - 3.2) / (per - 1); s = rnd(rk * 31 + i, 5); split = s > (.55 if fallen else .82)
            h_ = 1.1 + .35 * rnd(rk, i + 9)
            if split:
                for side in (-1, 1): blob(k, (x + side * .3, h_ * .55, z), .38, h_ * .9, .62, layer, g=.85, n=8, seed=300 + rk * 40 + i + side, yaw=side * .5)
                if k.d < 2: blob(k, (x, .35, z), .35, .25, .45, "sap", g=.95, n=6, seed=400 + rk * 40 + i)
            else:
                blob(k, (x, h_, z), .62, h_, .66, layer, g=.8 + .1 * s, n=10, seed=300 + rk * 40 + i, opt=7 if s < .12 else 0)
                if k.d == 0: sweep(k, [(x, 0, z), (x, h_ * .4, z + .5), (x + .1, h_ * 1.5, z + .2)], .07, .04, "resin", n=4, g0=.9, g1=.92)   # the thread it hangs by


@build("moulting_hall")
def moulting_hall(k):
    moulting_parts(k)


@ruin("moulting_hall")
def moulting_hall_ruin(k):
    moulting_parts(k, fallen=True)


# ================================================================================================ v0.3.4 (v034-hive): the Cistern and the Listening floor

def cistern_parts(k, fallen=False):
    """The Cistern (B16; our soldiers' "Cask pit"): a grown, ribbed bowl sunk in the ground: a berm of packed earth and paste ribbed in pale shell, a resin lip round a dark pool,
    swollen Casks (amber, see-through bellies) hanging in a ring from the lip, half in the water, drinking and filling. No metal, no orange. Fallen: the berm broken in lengths,
    the pool drained to a black skin, the Casks burst flat, shell plates thrown out."""
    hw, hd, H = SIZE["cistern"]; R = hw * .96; Rp = R * .62; top = min(H * .38, 1.5) * (.55 if fallen else 1)
    # the berm: an earthen ring rising from the land to the lip, its inner face dropping to the pool
    def berm(r, a):
        if r <= Rp: return .22
        if r <= Rp + .5: return .22 + (top - .22) * (r - Rp) / .5
        q = (r - Rp - .5) / max(.01, R - Rp - .5); slump = .2 + .8 * min(1, max(0, (.55 - math.sin(a * 5 + .4)) * 3)) if fallen else 1   # fallen: breached where it slumped
        return top * slump * (1 - q * q) + .08 * wob(5, math.cos(a) * 3, math.sin(a) * 3)
    def berm_pick(r, a, y, s):
        return ("turf", .05, 0) if r > R * .88 else ("paste", .1 + .15 * (r - Rp) / max(.01, R - Rp), 0)
    grow(k, 0); polar(k, berm, Rp, R, det(k, 10, 4), det(k, 56, 16), berm_pick)
    # the pool: black water level with the berm's foot, drained to a skin when it fell
    grow(k, .35); polar(k, lambda r, a: .2 if not fallen else .1, 0, Rp, det(k, 4, 2), det(k, 40, 12), lambda r, a, y, s: ("blackglass", .35, 0) if not fallen or r < Rp * .55 else ("paste", .3, 0))
    # pale shell ribs over the berm's outer face, from the land to the lip
    if k.d < 2:
        n = det(k, 14, 7)
        for i in range(n):
            a = i * 2 * math.pi / n + .1; ca, sa = math.cos(a), math.sin(a)
            if fallen and i % 3 == 1: continue
            sweep(k, [(ca * (R - .2), .05, sa * (R - .2)), (ca * (R * .8), top * .7, sa * (R * .8)), (ca * (Rp + .8), top + .05, sa * (Rp + .8))], .22, .15, "shell", n=5, g0=.45, g1=.55)
    # the resin lip round the pool
    n = det(k, 48, 14); lip = [(math.cos(a) * (Rp + .35), top + .02, math.sin(a) * (Rp + .35)) for a in [i * 2 * math.pi / n for i in range(n + 1)]]
    if fallen: lip = lip[: n // 3]
    sweep(k, lip, .32, .3 if fallen else .32, "resin", n=6, g0=.6, g1=.62, flat=1.3, closed=not fallen)
    # the Casks: swollen amber bellies hung from the lip by their heads, half in the water
    m = 8
    for i in range(m):
        a = i * 2 * math.pi / m + .35; ca, sa = math.cos(a), math.sin(a); x, z = ca * (Rp - .9), sa * (Rp - .9)
        if fallen:
            blob(k, (x, .15, z), 1.0, .12, .9, "sap", g=.85, n=6, seed=120 + i, yaw=a)   # burst, flat on the drained floor
            if k.d < 2: plate(k, (x + ca * .6, .25, z + sa * .6), (ca, .6, sa), .7, .5, "shell", bow=.2, g=.8, n=2, yaw=a)
            continue
        grow(k, .75); blob(k, (x, .75, z), .85, 1.0, .85, "sap", g=.75 + .02 * i, n=det(k, 12, 6), seed=100 + i, lump=.05, opt=7 if i % 4 == 3 else 0)   # the belly, half under the pool's face
        blob(k, (ca * (Rp - .15), top - .05, sa * (Rp - .15)), .42, .32, .4, "shell", g=.8, n=det(k, 8, 5), seed=110 + i, yaw=a)   # its head, gripping the lip
        if k.d < 2: sweep(k, [(ca * (Rp - .2), top - .2, sa * (Rp - .2)), (ca * (Rp - .6), 1.3, sa * (Rp - .6)), (x, 1.55, z)], .14, .2, "shell", n=4, g0=.78, g1=.8)   # its neck
    # copper only where the link runs: a thin green seam in the lip's ribs at four points
    if k.d == 0 and not fallen:
        for i in range(4):
            a = i * math.pi / 2 + .7; sweep(k, [(math.cos(a) * (Rp + .2), top + .2, math.sin(a) * (Rp + .2)), (math.cos(a) * (Rp + .9), top + .1, math.sin(a) * (Rp + .9))], .07, .05, "copperrib", n=4, g0=.9, g1=.92)
    if fallen and k.d < 2:   # the berm's fallen lengths spilt outward
        for i in range(5): a = .4 + i * 1.25; blob(k, (math.cos(a) * (R - .6), .3, math.sin(a) * (R - .6)), 1.1, .35, .7, "paste", g=.15, n=6, seed=130 + i, yaw=a)


@build("cistern")
def cistern(k):
    cistern_parts(k)


@ruin("cistern")
def cistern_ruin(k):
    cistern_parts(k, fallen=True)


def listening_parts(k, fallen=False):
    """The Listening floor (B26; our soldiers' "Feeler pit"): a shallow round floor of packed paste inside a low rim of packed earth, three rings of fine upright feeler stalks
    (pale shell, copper-green at the tip: copper carries the link) round a sunken drum of shell stretched over the middle. It feels the ground; it never looks up.
    Fallen: the rim trodden flat in places, the stalks snapped short, the drum split."""
    hw, hd, H = SIZE["listening_floor"]; R = hw * .95; Ri = R * .78; rim = min(.8, H * .55) * (.6 if fallen else 1)
    def ground(r, a):
        if r <= Ri: return .06
        q = (r - Ri) / max(.01, R - Ri); return rim * math.sin(math.pi * min(1, q * 1.4)) * (1 if q < .72 else max(0, (1 - q) / .28)) + .04 * wob(9, math.cos(a) * 4, math.sin(a) * 4)
    def pick(r, a, y, s):
        if fallen and r > Ri and math.sin(a * 4 + 1) > .6: return ("earth", .05, 0)
        return ("paste", .1, 0) if r <= Ri else ("turf", .02, 0) if r > R * .9 else ("earth", .05, 0)
    grow(k, 0); polar(k, ground, 0, R, det(k, 10, 4), det(k, 48, 14), pick)
    # the drum: a low dome of shell stretched over the middle, ribbed
    grow(k, .3); dome(k, (0, .05, 0), 1.1, 1.1, .45 if not fallen else .2, "shell", seed=61, lump=.05, n=det(k, 20, 8), rings=det(k, 5, 2), g0=.3, g1=.45)
    if fallen: plate(k, (.4, .3, .2), (.5, 1, .2), .9, .6, "shell", bow=.25, g=.5, n=2, yaw=.4)
    # the feeler stalks, in three rings, leaning a little outward, each a thin pale stalk with a green tip
    if k.d < 2:
        for ring_i, (rr, many, tall) in enumerate(((1.7, 9, .9), (2.6, 13, 1.15), (3.4, 17, 1.35))):
            nn = det(k, many, max(4, many // 2))
            for j in range(nn):
                a = j * 2 * math.pi / nn + ring_i * .23; ca, sa = math.cos(a), math.sin(a); t = tall * (.85 + .3 * rnd(ring_i * 17 + j, 3))
                if fallen: t *= .25 + .3 * rnd(ring_i, j)
                x, z = ca * rr, sa * rr; lean = .12 + .05 * ring_i
                sweep(k, [(x, .04, z), (x + ca * lean * .4, t * .6, z + sa * lean * .4), (x + ca * lean, t, z + sa * lean)], .06, .025, "shell", n=4, g0=.55 + .1 * ring_i, g1=.6 + .1 * ring_i, opt=7 if (j + ring_i) % 7 == 3 else 0)
                if k.d == 0 and not fallen: blob(k, (x + ca * lean, t + .03, z + sa * lean), .05, .07, .05, "copperrib", g=.9, n=5, seed=j)
    elif not fallen:   # far: the rings as one low mass of tone
        for rr in (1.7, 2.6, 3.4): sweep(k, [(math.cos(a) * rr, .45, math.sin(a) * rr) for a in [i * 2 * math.pi / 10 for i in range(11)]], .35, .35, "shell", n=4, g0=.6, g1=.6, closed=True)


@build("listening_floor")
def listening_floor(k):
    listening_parts(k)


@ruin("listening_floor")
def listening_floor_ruin(k):
    listening_parts(k, fallen=True)


ORDER = ["bug_burrow", "psy_tower", "hive", "hive_garden", "hive_pit", "bug_hole", "turning_place", "hearth", "moulting_hall", "cistern", "listening_floor"]   # v0.3.3 (v033-ages): the grown works; v0.3.4 (v034-hive): the Cistern, the Listening floor


# ================================================================================================ writing and checking

def check(folder):
    """The bug place checks of tools/blender/check_assets.py on the written files."""
    ca = gr._load("check_assets", os.path.join(gr.BLENDER, "check_assets.py"))
    bad = ca.check_bug_places(folder) + ca.check_places(folder, only=[n for k in ca.BUG_KINDS for n in (k, k + "_ruin")])
    for p in bad: print("FAIL", p, flush=True)
    return not bad


def write_all(names, folder):
    for n in names:
        f, fr = KINDS[n]
        if n == "hive": import hive_inside; hive_inside.write_hive(folder)   # v0.1.2 (warrenart): the model and its rooms file together
        else: gr.write(n, f, ground_info(n), folder=folder)
        if fr: gr.write(n + "_ruin", fr, ground_info(n + "_ruin"), folder=folder)
        if n == "bug_hole": gr.write("bug_hole_filled", EXTRA["bug_hole_filled"], ground_info("bug_hole_filled"), folder=folder)


def ground_info(name):
    """The head says where the land round the work lies in the model's own frame (0 at the ground under its middle, as the game sets it)."""
    return {"ground": round(-setting(name)[0], 3)}


# ================================================================================================ pictures

def setting(name):
    """Where a kind's model stands on the rules' ground: (its height there, the ground under it h(x, z) or None, a hole cut in the ground)."""
    if name.startswith("bug_burrow"): return gr.burrow_ground(0, 0), gr.burrow_ground, None
    if name.startswith("bug_hole"): fallen = name.endswith("_ruin"); return gr.hole_ground(0, 0, fallen), (lambda x, z: gr.hole_ground(x, z, fallen)), None
    if name.startswith("hive_pit"): R = SIZE["hive_pit"][0] * .84; return -dig_depth(), None, R + .3
    return 0.0, None, None


def put(P, name, folder, mats, at=(0, 0, 0), yaw=0.0, level=0, built=1.0, health=1.0, seed=1, ground=True, kind="fungus"):
    """A work on its own patch of the rules' ground."""
    place = P.placed(folder, name); y0, h, cut = setting(name); objs = []
    if ground and h: P.GROUNDS.append((h, at, yaw, max(10.0, P.radius_of(place[0]) * 1.3)))
    if ground and cut: P.HOLES.append((at[0], at[2], cut))
    objs.append(P.to_mesh(place, name, mats, (at[0], at[1] + y0, at[2]), yaw, level, built, health, seed)); return place, objs, y0


def builders(P, at, r, n=2, seed=1):
    """Builder bugs at a growing work (owner answers 3, A6.7): an existing bug body as the stand-in, splashed grey (the Mason)."""
    out = []
    for i in range(n): a = 2.2 + i * 1.3 + gr.rnd(seed, i); out += P.glb("bug_porter", (at[0] + math.cos(a) * r, at[1], at[2] + math.sin(a) * r), yaw=-a + math.pi / 2, colour=(.46, .44, .40))
    return out


def size_marks(P, at, r):
    """A rifleman and a Biter beside it, for size."""
    P.glb("soldier_rifle", (at[0] + r + 1.5, at[1], at[2] + 2), yaw=.6); P.glb("bug_biter", (at[0] + r + 3.5, at[1], at[2] - 1.5), yaw=2.0)


def views(P, name, folder, pics, tag, focus_y=None, only=None):
    """The views every kind gets, written as <tag>_<view>.png."""
    out = []; head = P.placed(folder, name)[0]; lo, hi = V(head["min"]), V(head["max"]); r = P.radius_of(head); hw, hd, h = SIZE.get(name, (r, r, hi.y))
    fy = focus_y if focus_y is not None else (lo.y + hi.y) / 2 * .6
    def path(v): p = os.path.join(pics, f"{tag}_{v}.png"); out.append(p); return p
    want = lambda v: only is None or v == only
    for wdt in ((115, 400, 1100) if want("rtscam") else ()):   # the game camera, the level the game would draw
        cam = P.stage(); mats = P.materials(); lv = P.level_for(head, wdt); put(P, name, folder, mats, level=lv)
        if wdt == 115: size_marks(P, (0, 0, 0), r)
        P.rts(cam, (0, fy, 0), wdt); P.snap(path(f"rtscam{wdt}_level{lv}"))
    w = max(hi.x - lo.x, hi.z - lo.z, (hi.y - lo.y) * 1.3) * 1.25 + 4
    if want("front34"): cam = P.stage(res=(1400, 1000)); mats = P.materials(); put(P, name, folder, mats); size_marks(P, (0, 0, 0), r); P.shoot(cam, (0, fy, 0), 32, 24, w, (1400, 1000)); P.snap(path("front34"))
    if not want("stages"): return out
    # stages: a quarter, half and three quarters grown with builder bugs at work, grown, hurt, fallen
    cam = P.stage(res=(2600, 640)); mats = P.materials(); step = max(hi.x - lo.x, hi.z - lo.z) + 6; row = (("1/4", .25, 1), ("1/2", .5, 1), ("3/4", .75, 1), ("grown", 1, 1), ("hurt", 1, .45), ("fallen", None, 1))
    for i, (txt, b, hl) in enumerate(row):
        x = (i - 2.5) * step; nm = name + "_ruin" if b is None else name
        put(P, nm, folder, mats, at=(x, 0, 0), built=b or 1, health=hl)
        if b is not None and b < 1 and not name.startswith("bug_hole"): builders(P, (x, 0, 0), r * .75, 2 if b < .6 else 1, seed=i)   # a hole opens at once: no builders
        P.label(txt, x, hi.z + 3.5, max(1.2, step * .09))
    P.shoot(cam, ((0, (hi.y - lo.y) * .3, 0)), 0, 26, 6 * step + 4, (2600, 640)); P.snap(path("stages"))
    if only: return out
    # dusk and night (the faint breathing glow in the vents)
    for light in ("dusk", "night"):
        cam = P.stage(light, res=(1400, 1000)); mats = P.materials(); place, objs, y0 = put(P, name, folder, mats)
        if light == "night": P.glow(place, (0, y0, 0))
        P.shoot(cam, (0, fy, 0), 28, 18, w, (1400, 1000)); P.snap(path(light))
    # beside today's box
    cam = P.stage(res=(1800, 900)); mats = P.materials(); put(P, name, folder, mats); bx = max(hw, 3) * 2 + 6; P.box(max(hw, 3), max(hd, 3), max(h, 1.5), (bx, 0, 0))
    P.shoot(cam, (bx / 2, fy, 0), 20, 26, bx * 2 + 10, (1800, 900)); P.snap(path("beside_box"))
    # its silhouette at the size the game really shows it (the game camera, 400 and 1,100 m across)
    for wdt in (400, 1100):
        cam = P.stage("white", ground=False); mats = P.materials(); put(P, name, folder, mats, level=P.level_for(head, wdt), ground=False); P.silhouettes(); P.rts(cam, (0, fy, 0), wdt); P.snap(path(f"silhouette{wdt}"))
    return out


def seeds_row(P, name, folder, pics, tag, n=4):
    """Each one different: the same kind with four seeds (the seed leaves out optional pieces)."""
    head = P.placed(folder, name)[0]; lo, hi = V(head["min"]), V(head["max"]); step = max(hi.x - lo.x, hi.z - lo.z) + 4
    cam = P.stage(res=(2400, 700)); mats = P.materials()
    for i in range(n): put(P, name, folder, mats, at=((i - (n - 1) / 2) * step, 0, 0), seed=i * 7 + 3)
    P.shoot(cam, (0, (hi.y - lo.y) * .3, 0), 10, 28, n * step + 2, (2400, 700)); p = os.path.join(pics, f"{tag}_seeds.png"); P.snap(p); return [p]


# where the parts of the anchor place stand (the burrow and the psy tower, as the Hive raises a new place: DigBurrow, then Mend's tower)
ANCHOR = {"bug_burrow": ((0, 0, 0), 0.4), "psy_tower": ((-15, 0, -9), 0.0)}


def anchor(P, folder, pics, tag):
    """Round 1: a burrow and a psy tower together, as the rules raise them."""
    out = []
    def path(v): p = os.path.join(pics, f"{tag}_{v}.png"); out.append(p); return p
    def scene(cam, mats, built=1.0, health=1.0, light="day", level_w=None, figures=True):
        objs = []
        for n, (at, yaw) in ANCHOR.items():
            lv = P.level_for(P.placed(folder, n)[0], level_w) if level_w else 0
            place, o, y0 = put(P, n, folder, mats, at=at, yaw=yaw, level=lv, built=built, health=health)
            if light == "night": P.glow(place, (at[0], at[1] + y0, at[2]), yaw)
            if built < 1: builders(P, at, 5.0, 2, seed=len(n))
        if figures: size_marks(P, (0, 0, 2), 6)
    for wdt in (115, 400, 1100):
        cam = P.stage(); mats = P.materials(); scene(cam, mats, level_w=wdt, figures=wdt == 115); P.rts(cam, (-7, 2, -4), wdt); P.snap(path(f"rtscam{wdt}"))
    cam = P.stage(res=(1600, 1000)); mats = P.materials(); scene(cam, mats); P.shoot(cam, (-7, 4, -4), 32, 22, 46, (1600, 1000)); P.snap(path("front34"))
    for b, txt in ((.25, "quarter"), (.5, "half"), (.75, "three_quarters")):
        cam = P.stage(res=(1600, 1000)); mats = P.materials(); scene(cam, mats, built=b); P.shoot(cam, (-7, 3, -4), 32, 22, 46, (1600, 1000)); P.snap(path(f"growing_{txt}"))
    cam = P.stage(res=(1600, 1000)); mats = P.materials(); scene(cam, mats, health=.45); P.shoot(cam, (-7, 3, -4), 32, 22, 46, (1600, 1000)); P.snap(path("hurt"))
    cam = P.stage(res=(1600, 1000)); mats = P.materials()
    for n, (at, yaw) in ANCHOR.items(): put(P, n + "_ruin", folder, mats, at=at, yaw=yaw)
    P.shoot(cam, (-7, 2, -4), 32, 22, 46, (1600, 1000)); P.snap(path("fallen"))
    for light in ("dusk", "night"):
        cam = P.stage(light, res=(1600, 1000)); mats = P.materials(); scene(cam, mats, light=light, figures=False); P.shoot(cam, (-7, 4, -4), 28, 16, 46, (1600, 1000)); P.snap(path(light))
    cam = P.stage(res=(1800, 900)); mats = P.materials(); scene(cam, mats, figures=False); P.box(6, 6, 2.5, (16, 0, 0)); P.box(3, 3, 14, (16, 0, -14))
    P.shoot(cam, (2, 4, -6), 20, 26, 64, (1800, 900)); P.snap(path("beside_boxes"))
    return out


def spires(P, folder, pics, tag):
    """The psy tower and its ruin beside spire_a and spire_stump: never the woods' own shape (A1 2.1)."""
    cam = P.stage(res=(2000, 900)); mats = P.materials(); put(P, "psy_tower", folder, mats, at=(-12, 0, 0)); put(P, "psy_tower_ruin", folder, mats, at=(-4, 0, 0))
    P.glb("spire_a", (5, 0, 0)); P.glb("spire_stump", (13, 0, 0)); P.glb("soldier_rifle", (-8, 0, 3))
    for t, x in (("psy tower", -12), ("its ruin", -4), ("spire", 5), ("spire stump", 13)): P.label(t, x, 6, 1.0)
    P.shoot(cam, (0, 6, 0), 10, 14, 38, (2000, 900)); p = os.path.join(pics, f"{tag}_beside_spires.png"); P.snap(p); return [p]


def holes(P, folder, pics, tag):
    """The bug hole open, closed by our men (tamped earth), and blown in by explosives."""
    cam = P.stage(res=(2200, 800)); mats = P.materials(); r = HIVE["tunnel"]["hole"]
    for i, (n, t) in enumerate((("bug_hole", "open"), ("bug_hole_filled", "closed by our men"), ("bug_hole_ruin", "blown in"))):
        x = (i - 1) * r * 5.2; put(P, n, folder, mats, at=(x, 0, 0)); P.label(t, x, r * 2.6, 1.6)
    P.glb("soldier_rifle", (r * 2.2, 0, r * 1.8), .5); P.shoot(cam, (0, 0, 0), 0, 38, r * 16, (2200, 800)); p = os.path.join(pics, f"{tag}_open_closed_blown.png"); P.snap(p)
    cam = P.stage(res=(1400, 1000)); mats = P.materials(); put(P, "bug_hole_filled", folder, mats); P.glb("soldier_rifle", (r * 1.6, 0, r), .5); P.shoot(cam, (0, 0, 0), 30, 30, r * 6, (1400, 1000)); q = os.path.join(pics, f"{tag}_closed_front34.png"); P.snap(q)
    return [p, q]


NEW_PLACE = [("bug_burrow", (0, 0, 0), .4), ("psy_tower", (-15, 0, -9), 0), ("hive_pit", (14, 0, -24), 0), ("hive_garden", (-24, 0, 14), .3), ("hive_garden", (4, 0, 24), 1.1)]
OUR_BASE = [("ship", (150, 0, 10), 0), ("depot", (118, 0, -22), 0), ("farm", (120, 0, 40), 0), ("mine", (182, 0, -30), 0), ("hand_furnace", (176, 0, 48), 0), ("ammo_works", (112, 0, 10), 1.57)]


def scene(P, folder, pics, tag):
    """One place as the rules raise it (a burrow, its tower, a dig, two gardens), and that place beside our base from the top camera:
    whose ground is it? Our base stands on the burnt ash ring; their place sits in the living ground."""
    out = []
    for wdt, focus, ours in ((115, (-4, 2, -2), False), (400, (60, 2, 0), True), (1100, (60, 2, 0), True)):
        cam = P.stage(); mats = P.materials()
        for i, (n, at, yaw) in enumerate(NEW_PLACE):
            lv = P.level_for(P.placed(folder, n)[0], wdt); put(P, n, folder, mats, at=at, yaw=yaw, level=lv, seed=i + 1)
        if ours:
            P.patch(95, (150, 0, 10), P.LOOK["ash"], "ash")
            for n, at, yaw in OUR_BASE:
                if os.path.exists(os.path.join(P.ROOT, "assets", "places", n + ".place")):
                    pl = P.read_place(os.path.join(P.ROOT, "assets", "places", n + ".place")); P.to_mesh(pl, n, mats, at, yaw, P.level_for(pl[0], wdt))
        P.rts(cam, focus, wdt); p = os.path.join(pics, f"{tag}_rtscam{wdt}.png"); P.snap(p); out.append(p)
    return out


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    folder = os.path.abspath(opt("--out") or opt("--places") or gr.kit.PLACES); pics = opt("--pics"); rnd_ = opt("--round", "1"); what = argv[0] if argv else "build"
    names = [a for a in argv if a in KINDS] or ORDER
    if what == "build":
        write_all(names, folder); ok = check(folder); sys.stdout.flush(); os._exit(0 if ok else 1)
    import pictures as P  # noqa: E402 (needs bpy)
    P.SAMPLES = int(opt("--samples", "14")); os.makedirs(pics, exist_ok=True); tag = lambda n: f"r{rnd_}_{n}"
    if what == "render":
        for n in names:
            views(P, n, folder, pics, tag(n))
            if n in ("bug_burrow", "psy_tower", "hive_garden"): seeds_row(P, n, folder, pics, tag(n))
    elif what == "stages":   # just the stages row of the kinds named
        for n in names: views(P, n, folder, pics, tag(n), only="stages")
    elif what == "anchor": anchor(P, folder, pics, tag("anchor"))
    elif what == "spires": spires(P, folder, pics, tag("psy_tower"))
    elif what == "hole": holes(P, folder, pics, tag("bug_hole"))
    elif what == "scene": scene(P, folder, pics, tag("place"))
    elif what == "preview":   # a working look: one kind and its ruin, low samples (not for the owner)
        for n in names:
            head = P.placed(folder, n)[0]; lo, hi = V(head["min"]), V(head["max"]); w = max(hi.x - lo.x, hi.z - lo.z) + 4
            cam = P.stage(res=(1400, 700), samples=6); mats = P.materials(); put(P, n, folder, mats, at=(-w / 2, 0, 0)); put(P, n + "_ruin", folder, mats, at=(w / 2, 0, 0)); P.glb("soldier_rifle", (0, 0, w / 3))
            P.shoot(cam, (0, (hi.y - lo.y) * .3, 0), 30, 26, 2 * w + 2, (1400, 700)); P.snap(os.path.join(pics, f"preview_{n}.png"))
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
