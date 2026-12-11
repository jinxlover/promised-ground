"""v0.3.4 (v034-walls, B07; GAME_BIBLE 8.46): the Ridge's pieces, the bugs' grown bank.

    blender -b --factory-startup --python tools/blender/bugworks/build_ridge.py -- build [name ...] [--out DIR]
    blender -b --factory-startup --python tools/blender/bugworks/build_ridge.py -- card [--pics DIR]
    blender -b --factory-startup --python tools/blender/bugworks/build_ridge.py -- render --pics DIR [--round N]

build   writes into DIR (default assets/places), each one 3 m piece of the bank (war.json ridge.every) along X from -1.5 to 1.5:
          ridge_piece.place        ribs of pale paste set over the spoil, running across the crest like the ribs of a body, a crust of lichen and shell crumbs, lumps of
                                   spoil along the top. The bank itself is the ground (the rules raise it: ridge.height 2.2, ridge.radius 2.4); the piece's origin is the bank's
                                   top at its middle, and it follows the bank's own shape down both sides (a little lower between pieces, where the banks meet)
          ridge_piece_hurt.place   the same broken: ribs snapped and slumped, cracks, spoil spilt at the foot
          ridge_charred.place      what flame leaves: a low black hump (the rules leave one 0.55 m high), charred rib stubs and burnt crust
card    building.ridge.png (a short run of bank with its pieces, the ground drawn under them) into DIR (default assets/ui/cards).
render  the three pieces on their bank, for a look.

The bug works' rule (build_works.py's head; ART.md 0, DOCTRINE): low, round, ribbed, sitting in the land, nothing square or straight, no metal, never laid in courses,
never brick-like. Drawn with the places' kit (kit.py) in the bug works' layers (paste, lumps, shell, turf, earth) as plain pieces: they are not grown like a work, the bank
rises in the ground as the Builder bugs lay it.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT_TOOLS = os.path.dirname(HERE); sys.path.insert(0, os.path.join(ROOT_TOOLS, "humans")); sys.path.insert(0, ROOT_TOOLS)
import build_war as bw  # noqa: E402
import check_assets as ca  # noqa: E402
import kit  # noqa: E402
from kit import V, at, rot  # noqa: E402

near = bw.near
H, R, HALF = 2.2, 2.4, 1.5   # the bank's height and radius (war.json ridge.height, ridge.radius), a piece's half length (ridge.every / 2)


def bank(x, z, h=H, r=R):
    """The bank's top at x, z relative to its top at the piece's middle: the rules' mound (Earth.Mounded: h (1 - s)(1 + 0.35 s), s = |z| / r), lower towards the piece's ends where
    two pieces' banks meet (their sum dips to about 0.91 of the height half way)."""
    s = min(1.0, abs(z) / r); y = h * (1 - s) * (1 + .35 * s) - h; return y - .09 * h * (x / HALF) ** 2


def rib(k, x, z0, z1, w=.24, t=.24, lift=.05, h=H, r=R * 1.09, steps=None, layer="paste", tilt=0.0):
    """One rib of paste across the bank at x, from z0 to z1, on the bank's surface (half sunk in it: the rules' bank is a little wider here and there), a little wavy,
    thinning to its ends."""
    n = steps or near(k, 9, 5, 3); pts = []
    for i in range(n + 1):
        z = z0 + (z1 - z0) * i / n; wob = .05 * math.sin(i * 1.7 + x * 3.1); pts.append(V((x + wob + tilt * (z - z0), bank(x, z, h, r) + lift, z)))
    for i, (a, b) in enumerate(zip(pts, pts[1:])): f = 1 - .45 * abs((i + .5) / n - .5) * 2; k.bar(a, b, w * f, t * f, layer, .02, up=(0, 1, 0))


def crust(k, rng, n, h=H, r=R, layer="turf", lo=.3):
    """Lichen and shell crust: small flat patches lying on the bank's slopes."""
    for i in range(n):
        x = rng.uniform(-HALF + .2, HALF - .2); z = rng.uniform(-r * .85, r * .85) * (1 if rng.random() < .5 else -1) * .9; y = bank(x, z, h, r * 1.09) + .03
        if abs(z) < lo: continue
        s = rng.uniform(.18, .42); slope = math.degrees(math.atan2(bank(x, z + .1, h, r * 1.09) - bank(x, z - .1, h, r * 1.09), .2))
        k.box((x, y, z), (s, .03, s * rng.uniform(.6, 1.2)), layer, 0, at(x, y, z) @ rot("X", -slope) @ rot("Y", rng.uniform(0, 90)) @ at(-x, -y, -z))


def lump(k, c, rx, ry, layer="earth", n=8):
    """A rounded lump of packed spoil (a squashed dome), never a block."""
    k.lathe([(0, -ry * .3), (rx, -ry * .3), (rx * .9, ry * .3), (rx * .55, ry * .75), (0, ry)], c, (0, 1, 0), layer, near(k, n, 6, 5))


def spine(k, rng, n, h=H, layer="earth"):
    """Lumps of spoil along the crest, packed and pasted, never in courses."""
    for i in range(n):
        x = -HALF + (i + .5) * 2 * HALF / n + rng.uniform(-.12, .12); z = rng.uniform(-.25, .25); s = rng.uniform(.18, .3)
        lump(k, (x, bank(x, z, h) + .02, z), s, s * .7, layer)


def ridge_piece(k):
    rng = random.Random(11); n = near(k, 6, 4, 2); k.soot = .3   # the paste is pale, never clean
    for i in range(n): x = -HALF + (i + .5) * 2 * HALF / n; rib(k, x, -R * .92, R * .92)
    k.soot = 0
    if k.d < 2:
        crust(k, rng, near(k, 14, 6, 0)); crust(k, random.Random(5), near(k, 8, 3, 0), layer="shell")
        spine(k, rng, near(k, 7, 4, 0))
    else:
        k.box((0, bank(0, 0) + .05, 0), (2 * HALF, .12, .7), "earth", 0)


def ridge_piece_hurt(k):
    """Broken: every other rib snapped on one side and slumped, cracks of dark earth along the crest, spoil spilt at the foot."""
    rng = random.Random(23); n = near(k, 6, 4, 2); k.soot = .35
    for i in range(n):
        x = -HALF + (i + .5) * 2 * HALF / n
        if i % 2: rib(k, x, -R * .92, R * .05); rib(k, x + .1, R * .25, R * .8, lift=-.02, tilt=.12)   # snapped, its far half slumped
        else: rib(k, x, -R * .92, R * .92)
    k.soot = 0
    if k.d < 2:
        crust(k, rng, near(k, 8, 4, 0)); k.soot = .8
        for i in range(near(k, 5, 3, 0)): x = -1.2 + i * .6; c = (x, bank(x, .2) + .02, .2); k.box(c, (.5, .03, .07), "earth", 0, at(*c) @ rot("Y", 20 * (i % 2) - 10) @ at(-c[0], -c[1], -c[2]))   # the cracks
        k.soot = .2
        for i in range(near(k, 6, 3, 0)): x = rng.uniform(-1.3, 1.3); z = R * rng.uniform(.85, 1.05) * (1 if i % 2 else -1); lump(k, (x, bank(x, z) + .02, z), rng.uniform(.2, .35), .2)   # spoil spilt at the foot
        k.soot = 0; spine(k, rng, near(k, 4, 2, 0))


def ridge_charred(k):
    """What flame leaves: the bank burnt down to a low hump (0.55 m, the rules' charred hump) with black rib stubs and burnt crust; nothing pale left."""
    h, r = .55, 1.7; rng = random.Random(31); k.soot = .95; n = near(k, 6, 3, 2)
    for i in range(n):
        x = -HALF + (i + .5) * 2 * HALF / n; rib(k, x, -r * rng.uniform(.3, .7), r * rng.uniform(.2, .6), w=.18, t=.16, h=h, r=r * 1.05, layer="earth", steps=near(k, 5, 3, 2))   # charred black, nothing pale left
    if k.d < 2:
        crust(k, rng, near(k, 10, 4, 0), h=h, r=r, layer="earth", lo=0)
        for i in range(near(k, 6, 3, 0)): x = rng.uniform(-1.3, 1.3); z = rng.uniform(-1.2, 1.2); lump(k, (x, bank(x, z, h, r) + .02, z), rng.uniform(.15, .25), .14, "earth", 6)
    k.soot = 0


def _ground(k, n_pieces, h=H, r=R):
    """For the card only: the bank itself as the rules raise it (there is no ground on the card stage), earth with a dusting of turf."""
    nx, nz = 10 * n_pieces, 16; x0 = -HALF * n_pieces
    def y(x, z):   # the sum of the pieces' mounds at their middles, top at height h
        lx = ((x - x0) % (2 * HALF)) - HALF; return h + bank(lx, z, h, r * 1.09)
    for i in range(nx):
        for j in range(nz):
            xa, xb = x0 + 2 * HALF * n_pieces * i / nx, x0 + 2 * HALF * n_pieces * (i + 1) / nx; za, zb = -r * 1.3 + 2.6 * r * j / nz, -r * 1.3 + 2.6 * r * (j + 1) / nz
            k.face([(xa, max(0, y(xa, za)) + .01, za), (xa, max(0, y(xa, zb)) + .01, zb), (xb, max(0, y(xb, zb)) + .01, zb), (xb, max(0, y(xb, za)) + .01, za)], "earth", 0, split=False)


def _ridge_run(k):
    """For the card: three pieces of bank, the first hurt, on their ground."""
    _ground(k, 3)
    for i, f in enumerate((ridge_piece_hurt, ridge_piece, ridge_piece)):
        with k.under(at((i - 1) * 2 * HALF, H, 0)): f(k)


PLACES = {"ridge_piece": (ridge_piece, {"length": 2 * HALF, "state": 1}), "ridge_piece_hurt": (ridge_piece_hurt, {"length": 2 * HALF, "state": 2}),
          "ridge_charred": (ridge_charred, {"length": 2 * HALF, "state": 10})}
bw.KINDS["_ridge_run"] = [_ridge_run, None]
CARDS = {"building.ridge": "_ridge_run"}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    what = argv[0] if argv else "build"
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "build":
        names = [a for a in argv if a in PLACES] or list(PLACES)
        for n in names: f, info = PLACES[n]; kit.write(n, f, info)
        bad = ca.check_places(kit.PLACES, only=names)
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(1 if bad else 0)
    pics = opt("--pics") or os.path.join(kit.ROOT, "assets", "ui", "cards"); os.makedirs(pics, exist_ok=True)
    if what == "card":
        cam = bw.card_stage(); mats = bw.bb.materials()
        for card, kind in CARDS.items(): bw.front34(cam, mats, kind, os.path.join(pics, card + ".png"), card=True)
    elif what == "render":
        cam = bw.stage(); mats = bw.bb.materials(); rnd = opt("--round", "1")
        bw.to_mesh(bw.kit_of(_ridge_run), "_ridge_run", mats)
        def charred(k): _ground(k, 1, .55, 1.7); k.m = k.m @ at(0, .55, 0); ridge_charred(k)
        bw.to_mesh(bw.kit_of(charred), "charred", mats, (0, 0, -7))
        bw.shoot(cam, os.path.join(pics, f"ridge_r{rnd}.png"), (0, 1.2, -2), 30, 28, 16, (1600, 1000))
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
