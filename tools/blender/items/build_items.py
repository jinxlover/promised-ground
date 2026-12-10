"""v0.1.2 (sergeant W5, B18 3.4): the small things a soldier carries, one model each, lying on the ground as the war draws a pile (src/Dirtside/Places/GroundItemsDraw.cs).

    blender -b --factory-startup --python tools/blender/items/build_items.py -- [build] [name ...] [--out DIR]

Writes <out>/<name>.place (default out: assets/places), three levels each (near, middle, far), as every place (tools/blender/humans/kit.py). Our own shapes; register rows:
GAME_BIBLE "Soldiers' kit". Space: metres, X right, Y up, Z out of the front; the origin on the ground under the middle. What each is (items.json names):
  item_cartridges_*         the laser cartridge of GAME_BIBLE 8.20 (one press makes them all): the fat square magazine with the pressed cross, its lit window down the side,
                            its contacts at one end; the machine gun's larger, the marksman's longer, the short gun's squat, the pistol's small
  item_fuel_tank            the flamer's refill: a dented steel bottle with a valve cage and a carry strap
  item_rocket               one launcher rocket: an iron tube, fins at the back, an orange nose
  item_grenade              a grenade: a ribbed iron body, a spoon lever and pull ring, an orange band
  item_smoke_tin            a smoke tin: a tall plain can, a pale band and a bone-coloured cap
  item_charge               a demolition charge: a canvas-wrapped block in two straps, an orange detonator box
  item_med_kit              a med kit: a flat canvas pouch with a flap and a pale band (no cross: our own mark)
  item_shovel               the folding entrenching tool: blade folded against the handle, a grip at the end
  item_tools                the engineer's tools: a rolled canvas wrap, a hammer head and a wrench showing at its ends
  item_flare                v0.3.2 (v032-field): a signal flare tube lying on its side: a dark 0.3 m tube, a striker cap with an orange band at one end, a white flash band near the other
Nothing here holds game numbers.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(os.path.dirname(HERE), "humans")); sys.path.insert(0, os.path.dirname(HERE))
import kit  # noqa: E402
from kit import at, rot  # noqa: E402


def n(k, near, mid=None, far=None):
    """Segments by level: fewer further off."""
    return (near, mid or max(6, near // 2), far or max(4, near // 3))[k.d]


def ribs(k, y0, y1, r, layer, count, axis_x=False):  # noqa: E302
    """Raised rings along a cell (not on the far level)."""
    if k.d == 2: return
    for i in range(count):
        y = y0 + (y1 - y0) * (i + .5) / count
        if axis_x: k.cyl((y - .004, r, 0), (y + .004, r, 0), r + .004, layer, n(k, 12))
        else: k.cyl((0, y - .004, 0), (0, y + .004, 0), r + .004, layer, n(k, 12))


def pack(k, w=.075, h=.034, d=.11, window="glow"):
    """The laser cartridge as GAME_BIBLE 8.20 has it: the fat square magazine with the pressed cross, lying on its side, a narrow window down its side glowing the bolt's colour
    (the colour comes from the weapon in the picture; here the window is lit), its contacts at the top end."""
    k.box((0, h / 2, 0), (w, h, d), "plate", .004); k.box((w / 2 + .001, h / 2, 0), (.002, h * .3, d * .8), window)          # the window down its side
    if k.d < 2:
        k.box((0, h + .001, 0), (w * .8, .002, .008), "iron"); k.box((0, h + .001, 0), (.008, .002, d * .8), "iron")        # the pressed cross
    k.box((0, h / 2, d / 2 + .004), (w * .6, h * .5, .008), "brass")                                                       # the contacts


def cartridge_rifle(k): pack(k)
def cartridge_gun(k): pack(k, .1, .05, .15)
def cartridge_marksman(k): pack(k, .07, .03, .13)
def cartridge_short(k): pack(k, .085, .04, .09)
def cartridge_pistol(k): pack(k, .045, .022, .07)


def fuel_tank(k):
    """The flamer's bottle lying along X, its valve cage at +X, a strap."""
    r = .07; k.cyl((-.2, r, 0), (.18, r, 0), r, "steel", n(k, 16)); k.lathe([(r, 0), (r * .6, .04), (.02, .06), (0, .06)], (.18, r, 0), (1, 0, 0), "steel", n(k, 12))
    k.cyl((.24, r, 0), (.27, r, 0), .018, "brass", n(k, 8))
    if k.d < 2:
        for a in (0, 1, 2, 3): k.box((.255, r + math.sin(a * math.pi / 2) * .028, math.cos(a * math.pi / 2) * .028), (.03, .006, .006), "iron")
    for x in (-.12, .08): k.cyl((x - .01, r, 0), (x + .01, r, 0), r + .006, "belt", n(k, 16))
    k.box((-.05, .02, -.07), (.3, .006, .014), "belt")


def rocket(k):
    r = .04; k.cyl((-.42, r, 0), (.3, r, 0), r, "iron", n(k, 12)); k.lathe([(r, 0), (.026, .1), (0, .15)], (.3, r, 0), (1, 0, 0), "orange", n(k, 12))
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4; c, s = math.cos(ang), math.sin(ang); k.box((-.38, r + s * .05, c * .05), (.08, .004 + abs(s) * .03, .004 + abs(c) * .03), "iron")


def grenade(k):
    """Standing: a ribbed iron body, the spoon down its side, the pull ring, an orange band."""
    k.lathe([(0, 0), (.026, 0), (.032, .015), (.033, .045), (.028, .068), (.016, .078), (0, .08)], (0, 0, 0), (0, 1, 0), "iron", n(k, 14)); ribs(k, .012, .065, .031, "iron", 3)
    k.cyl((0, .03, 0), (0, .038, 0), .0345, "orange", n(k, 14)); k.cyl((0, .078, 0), (0, .092, 0), .011, "steel", n(k, 8)); k.box((.02, .065, 0), (.008, .055, .016), "steel")
    if k.d < 2: k.cyl((-.012, .094, -.006), (-.012, .094, .006), .014, "steel", n(k, 8), caps=False)


def smoke_tin(k):
    k.cyl((0, 0, 0), (0, .14, 0), .032, "sheet", n(k, 14)); k.cyl((0, .05, 0), (0, .08, 0), .0335, "bone", n(k, 14)); k.cyl((0, .14, 0), (0, .155, 0), .026, "bone", n(k, 10)); k.box((.0, .16, 0), (.04, .008, .008), "steel")


def charge(k):
    k.box((0, .045, 0), (.22, .09, .12), "burlap", .01)
    for x in (-.06, .06): k.box((x, .045, 0), (.025, .096, .126), "belt")
    k.box((.03, .1, 0), (.06, .025, .04), "orange", .004); k.cyl((.06, .1, 0), (.12, .1, .04), .004, "iron", 6)


def med_kit(k):
    k.box((0, .03, 0), (.2, .06, .13), "burlap", .012); k.box((0, .062, -.025), (.2, .008, .08), "burlap", .006); k.box((0, .066, -.02), (.04, .004, .075), "bone")
    k.box((.0, .035, .067), (.16, .03, .006), "belt")


def shovel(k):
    """Folded: the blade back along the handle, lying flat."""
    k.cyl((-.28, .02, 0), (.18, .02, 0), .016, "timber", n(k, 10)); k.box((.2, .02, 0), (.05, .03, .04), "iron")
    k.box((.05, .012, 0), (.24, .006, .16), "steel", .01); k.box((-.3, .02, 0), (.05, .03, .09), "timber", .01)


def tools(k):
    k.cyl((-.16, .05, 0), (.16, .05, 0), .05, "burlap", n(k, 14))
    for x in (-.1, .1): k.cyl((x - .008, .05, 0), (x + .008, .05, 0), .053, "belt", n(k, 14))
    k.box((.2, .05, 0), (.03, .04, .09), "iron"); k.cyl((.16, .05, 0), (.2, .05, 0), .01, "timber", 6)
    k.box((-.2, .06, .01), (.06, .012, .03), "steel"); k.box((-.235, .06, .01), (.015, .02, .045), "steel")


def flare(k):
    """v0.3.2 (v032-field, GAME_BIBLE 8.33): the signal flare tube, lying along X."""
    k.cyl((-.15, .021, 0), (.13, .021, 0), .02, "plate", n(k, 12)); k.cyl((.13, .021, 0), (.16, .021, 0), .023, "steel", n(k, 12))
    k.cyl((.095, .021, 0), (.125, .021, 0), .0215, "orange", n(k, 12)); k.cyl((-.12, .021, 0), (-.09, .021, 0), .0212, "bone", n(k, 12))
    if k.d < 2: k.cyl((.16, .021, 0), (.168, .021, 0), .009, "iron", n(k, 8))


PLACES = {"item_cartridges_rifle": cartridge_rifle, "item_cartridges_gun": cartridge_gun, "item_cartridges_marksman": cartridge_marksman, "item_cartridges_short": cartridge_short,
          "item_cartridges_pistol": cartridge_pistol, "item_fuel_tank": fuel_tank, "item_rocket": rocket, "item_grenade": grenade, "item_smoke_tin": smoke_tin, "item_charge": charge,
          "item_med_kit": med_kit, "item_shovel": shovel, "item_tools": tools, "item_flare": flare}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    if opt("--out"): kit.PLACES = os.path.abspath(opt("--out"))
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
    names = [a for a in argv if a in PLACES] or list(PLACES)
    for name in names: kit.write(name, PLACES[name], {"_": "Written by tools/blender/items/build_items.py: a soldier's item lying on the ground."})
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
