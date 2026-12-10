"""v0.3.2 (v032-orbit, G01): the two drops from orbit as they stand where they fell (GAME_BIBLE 8.35). Shapes shared with the falling models (drop_shapes.py, build_orbit.py).

    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/war/build_drops.py -- build [--out DIR]
    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/war/build_drops.py -- card [--pics DIR]
    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/war/build_drops.py -- render --pics DIR

build   writes into DIR (default assets/places):
          drop_crate.place            the ammunition drop: the ammo crate's three bays (build_crate.py's, a little narrower) in a ribbed eight-sided black iron cradle on a thick
                                      cast base with crush skids, an orange block on top (parts 1, 2, 3: cartridges, shells, rockets, STACK)
          drop_crate_box.place        the cradle and base alone, its inside worn bone; and one piece per bay in the same frame, each one STACK part:
          drop_crate_cartridges.place, drop_crate_shells.place, drop_crate_rockets.place   (Crowd/CrateDraw.cs draws a crate kind bay by bay from these)
          drop_crate_ruin.place       burst: the cradle split, its ribs bent out, boxes, shells and rockets spilled on the scorched base
          kit_crate.place             the weapon drop: a squat eight-sided iron rack on the same base, machine guns, launcher tubes and burners strapped upright round a central post
                                      (part 1, STACK: emptied row by row as the squads beside it are fitted; PlaceView.Full = sets left / sets packed)
          kit_crate_ruin.place        the post snapped and leaning, the straps burst, the kit thrown round the base
        drop_crate.place's head names the bay pieces ("bays") and the four rope handles ("handles"), as crate.place's does, so a team can carry it.
card    building.drop_crate.png, building.kit_crate.png into DIR (default assets/ui/cards), as build_war.py card (CPU).
render  shape renders on grey ground (front three-quarter and the stages row) into DIR.

Space as every place: metres, X right, Y up, Z out of the front (+Z). Budgets: tools/blender/check_assets.py PLACE_CLASS (medium).
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(os.path.dirname(HERE), "humans")); sys.path.insert(0, os.path.dirname(HERE))
import build_crate as bc  # noqa: E402  (the ammo crate's bays, its look)
import build_war as bw  # noqa: E402
import check_assets as ca  # noqa: E402
import drop_shapes as ds  # noqa: E402
import kit  # noqa: E402
from kit import V, at, rot, STACK  # noqa: E402
from mathutils import Matrix  # noqa: E402

near = bw.near


# ------------------------------------------------------------------------------------------------ helpers

def face_out(k, pts, layer, out, wear=0.0):
    """A face whose front looks along `out` (the kit wants faces counter-clockwise seen from outside): turned round if its points run the other way."""
    p = [V(q) for q in pts]; n = (p[1] - p[0]).cross(p[2] - p[0])
    k.face(p if n.dot(V(out)) >= 0 else p[::-1], layer, wear)


def prism(k, poly, y0, y1, layer, top=True, bottom=False):
    """An upright prism over a polygon (x, z): its sides, its top, its bottom if asked."""
    n = len(poly); mid = V((sum(x for x, _ in poly) / n, 0, sum(z for _, z in poly) / n))
    for i in range(n):
        (ax, az), (bx, bz) = poly[i], poly[(i + 1) % n]; out = V(((ax + bx) / 2, 0, (az + bz) / 2)) - mid
        face_out(k, [(ax, y0, az), (bx, y0, bz), (bx, y1, bz), (ax, y1, az)], layer, out, .6)
    if top: face_out(k, [(x, y1, z) for x, z in poly], layer, (0, 1, 0))
    if bottom: face_out(k, [(x, y0, z) for x, z in poly], layer, (0, -1, 0))


def pieces(k, shape, skip_first=False):
    """drop_shapes' plain pieces into the kit (boxes bevelled a little on the near level, cylinders by level)."""
    for i, p in enumerate(shape):
        if skip_first and i == 0: continue
        if k.d == 2 and (p[0] == "box" and min(p[2]) < .06 and max(p[2]) < .6 or p[0] == "cyl" and p[3] < .03): continue   # far: no straps, rails or barrels
        if p[0] == "box":
            _, c, s, layer, yaw = p; k.box((0, 0, 0), s, layer, .006 if min(s) > .03 else 0, at(*c) @ rot("Y", yaw))
        else:
            _, a, b, r, layer = p; k.cyl(a, b, r, layer, near(k, 12, 8, 6), bevel=.004 if r > .05 else 0)


def base(k, hw, hd, chamfer, soot=.6):
    """The cast base the drop lands on: eight-sided, heat-blackened under and up its sides (soot), a lip round its top, rivets."""
    was = k.soot; k.soot = soot; poly = ds.octagon(hw, hd, chamfer); prism(k, poly, .04, ds.BASE_H, "iron", top=True, bottom=True); k.soot = was
    if k.d == 0:
        inner = ds.octagon(hw - .03, hd - .03, chamfer * .8)
        for (ax, az), (bx, bz) in zip(inner, inner[1:] + inner[:1]): k.rivets([V((ax + (bx - ax) * t, ds.BASE_H - .035, az + (bz - az) * t)) for t in (.3, .7)], ((ax + bx) / 2, 0, (az + bz) / 2), .012)


# ------------------------------------------------------------------------------------------------ the ammunition drop

BAYS_AT = at(0, ds.BASE_H - bc.FLOOR + .02, 0) @ Matrix.Diagonal((ds.BAY_SCALE[0], 1, ds.BAY_SCALE[1], 1))


def drop_box(k):
    """The cradle round the bays: base and skids, the bone-lined well (floor, two dividers, end walls low), the ribs, hoops and rim, the orange block."""
    hw, hd, h = ds.DROP_HW, ds.DROP_HD, ds.DROP_H; base(k, hw, hd, ds.CHAMFER)
    sh = ds.drop_crate_shell(); pieces(k, sh, skip_first=True)
    w, d = 2 * hw * ds.BAY_SCALE[0], 2 * hd * ds.BAY_SCALE[1]
    k.box((0, ds.BASE_H + .01, 0), (w, .02, d), "bone", 0, sides="Y")                                               # the well's floor, worn white
    for x in bc.DIV: k.box((x * ds.BAY_SCALE[0], ds.BASE_H + .3, 0), (.025, .58, d - .02), "bone", .004, sides="xXYzZ")
    for sz in (-1, 1): k.box((0, ds.BASE_H + .12, sz * (d / 2 + .012)), (w, .22, .02), "plate", .004)                 # a low plate wall along each side (the ribs stand on it)
    for sx in (-1, 1): k.box((sx * (w / 2 + .012), ds.BASE_H + .12, 0), (.02, .22, d), "plate", .004)
    if k.d < 2:
        for sx in (-1, 1):
            for sz in (-1, 1): bc.rope(k, sx * (hw - .02), sz * .26, sx)                                              # the crate's rope handles, on the cradle's ends
        k.box((.0, ds.BASE_H + .17, hd + .005), (.4, .08, .012), "bone", 0, sides="Z")                                # a stencilled lot plate (no words)


def drop_bays(k, which):
    with k.under(BAYS_AT):
        {"cartridges": bc.cartridges, "shells": bc.shells, "rockets": bc.rockets}[which](k)


def drop_crate(k):
    drop_box(k)
    for b in bc.BAYS: drop_bays(k, b)


def drop_crate_ruin(k):
    """Burst: the base scorched and cracked, two ribs blown outwards, the hoops broken, the bays' contents thrown round it."""
    hw, hd, h = ds.DROP_HW, ds.DROP_HD, ds.DROP_H; r = random.Random(53); k.soot = .9; base(k, hw, hd, ds.CHAMFER, .95)
    for i, (x, z) in enumerate(((-hw + .03, -hd + .03), (hw - .03, -hd + .03), (-hw * .33, hd - .03), (hw - .03, hd * .33))):
        lean = (25 + 30 * i) * (1 if i % 2 else -1); k.box((0, 0, 0), (ds.RIB_W, h * (.5 + .1 * i), ds.RIB_W), "plate", 0, at(x, ds.BASE_H, z) @ rot("Z", lean) @ at(0, h * (.25 + .05 * i), 0))
    k.box((0, 0, 0), (2 * hw - .1, .05, .03), "iron", 0, at(0, .1, hd + .3) @ rot("Y", 12) @ rot("X", 80))
    k.box((0, 0, 0), (.36, .06, .22), "orange", 0, at(hw + .45, .04, -.3) @ rot("Y", 35) @ rot("Z", 8))
    k.soot = .4
    for i in range(near(k, 12, 5, 2)): k.box((0, 0, 0), (.17, .11, .18), "sheet", .01, at(r.uniform(-1.4, 1.4), .06, r.uniform(-1.1, 1.3)) @ rot("Y", r.uniform(0, 90)) @ rot("Z", r.uniform(-25, 25)))
    for i in range(near(k, 10, 4, 1)):
        c = V((r.uniform(-1.3, 1.3), .045, r.uniform(-.9, 1.4))); a = math.radians(r.uniform(0, 360)); d = V((math.cos(a), 0, math.sin(a)))
        k.cyl(c - d * .15, c + d * .04, .045, "brass", near(k, 8, 6, 5)); k.lathe([(.046, 0), (.03, .07), (0, .11)], c + d * .04, d, "steel", near(k, 8, 6, 5))
    for i in range(near(k, 6, 3, 1)):
        c = V((r.uniform(-1.4, 1.4), .045, r.uniform(-1.1, 1.3))); a = math.radians(r.uniform(0, 360)); d = V((math.cos(a), 0, math.sin(a)))
        k.cyl(c - d * .37, c + d * .32, .04, "steel", near(k, 8, 6, 5)); k.lathe([(.04, 0), (.028, .05), (0, .1)], c + d * .32, d, "orange", near(k, 8, 6, 5))
    bw.scatter(k, r, hw + .4, hd + .5, near(k, 5, 3, 0), ("lumps", "plate"), .2)


# ------------------------------------------------------------------------------------------------ the weapon drop

def kit_rack(k):
    """The eight-sided base, the post, the strap rings, the cap and its orange block."""
    R = ds.KIT_R; base(k, R, R, R * (1 - math.tan(math.radians(22.5))) * .98); pieces(k, ds.kit_crate_shell()[2:])
    if k.d == 0:
        for y in (.38, .78, 1.15): k.rivets([V((.42 * math.cos(math.radians(a)), y, .42 * math.sin(math.radians(a)))) for a in range(0, 360, 45)], (0, 0, 1), .01)


def kit_load(k):
    """The kit strapped round the post: one STACK part, the top row emptied first."""
    k.moving(STACK); load = ds.kit_crate_load(); rows = 3
    for piece, row in sorted(load, key=lambda pr: pr[1]):
        k.step = (row + .5) / rows; pieces(k, [piece])
    k.still()


def kit_crate(k):
    kit_rack(k); kit_load(k)


def kit_crate_ruin(k):
    """The post snapped and leaning, the strap rings burst, the kit thrown round the scorched base."""
    R = ds.KIT_R; r = random.Random(61); k.soot = .9; base(k, R, R, R * (1 - math.tan(math.radians(22.5))) * .98, .95)
    k.cyl((0, ds.BASE_H, 0), (0, .55, 0), ds.KIT_POST, "plate", near(k, 10, 8, 6)); k.cyl((.05, .5, 0), (.85, .25, .4), ds.KIT_POST, "plate", near(k, 10, 8, 6))
    for i in range(3): k.box((0, 0, 0), (.9, .04, .04), "iron", 0, at(r.uniform(-.8, .8), .04, r.uniform(-.9, .9)) @ rot("Y", r.uniform(0, 180)))
    k.soot = .5
    for piece, row in ds.kit_crate_load():
        if piece[0] != "cyl" or r.random() < .35: continue
        _, a, b, rad, layer = piece; L = (V(b) - V(a)).length; c = V((r.uniform(-1.3, 1.3), rad + .01, r.uniform(-1.3, 1.3))); ang = math.radians(r.uniform(0, 360)); d = V((math.cos(ang), 0, math.sin(ang)))
        k.cyl(c - d * L / 2, c + d * L / 2, rad, layer, near(k, 8, 6, 5))
    bw.scatter(k, r, R + .4, R + .4, near(k, 5, 3, 0), ("lumps", "plate"), .2)


# ------------------------------------------------------------------------------------------------ main

bw.KINDS["drop_crate"] = [drop_crate, drop_crate_ruin]
bw.KINDS["kit_crate"] = [kit_crate, kit_crate_ruin]
PIECES = {"drop_crate_box": drop_box, **{f"drop_crate_{b}": (lambda which: lambda k: drop_bays(k, which))(b) for b in bc.BAYS}}
INFO = {"bays": {"box": "drop_crate_box", **{b: "drop_crate_" + b for b in bc.BAYS}}, "handles": ds.HANDLES, "_": "v0.3.2 (v032-orbit): parts 1-3 are the bays: cartridges, shells, rockets (STACK, emptied from the top)"}
NAMES = ["drop_crate", "drop_crate_ruin", *PIECES, "kit_crate", "kit_crate_ruin"]


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    what = argv[0] if argv else "build"
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    if what == "build":
        kit.write("drop_crate", drop_crate, INFO); kit.write("drop_crate_ruin", drop_crate_ruin)
        for n, f in PIECES.items(): kit.write(n, f)
        kit.write("kit_crate", kit_crate, {"_": "v0.3.2 (v032-orbit): part 1 is the kit (STACK, emptied from the top as squads are fitted)"}); kit.write("kit_crate_ruin", kit_crate_ruin)
        bad = ca.check_places(kit.PLACES, only=NAMES)
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(1 if bad else 0)
    pics = opt("--pics") or os.path.join(kit.ROOT, "assets", "ui", "cards"); os.makedirs(pics, exist_ok=True)
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "card":
        cam = bw.card_stage(); mats = bw.bb.materials()
        for name in ("drop_crate", "kit_crate"): bw.front34(cam, mats, name, os.path.join(pics, f"building.{name}.png"), card=True)
    elif what == "render":
        cam = bw.stage(); mats = bw.bb.materials()
        for name in ("drop_crate", "kit_crate"): bw.front34(cam, mats, name, os.path.join(pics, f"{name}_front34.png")); bw.stages(cam, mats, name, os.path.join(pics, f"{name}_stages.png"))
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
