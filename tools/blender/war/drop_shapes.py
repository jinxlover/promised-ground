"""v0.3.2 (v032-orbit, G01): the shapes of the two drops from orbit, shared by build_drops.py (the places they stand as: assets/places) and build_orbit.py (the falling
models: assets/models/round_drop_crate.glb, round_kit_crate.glb), so the thing that falls is the thing that stands.

Each shape is a list of plain pieces in the place's space (metres, X right, Y up, Z out of the front; the foot at Y 0):
    ("box", (cx, cy, cz), (sx, sy, sz), layer, yaw_degrees)
    ("cyl", (ax, ay, az), (bx, by, bz), radius, layer)
Layers are the places' material layers (tools/blender/humans/kit.py NAMES): plate (black iron, the ship's), iron, steel, orange, bone, brass, sheet, timber, rust.

The look (docs/ART.md 3, GAME_BIBLE 8.5, 8.6, 8.35): the ship's family, black iron with soot, a worn bone inside, one orange block, rivets and hoops; heat-blackened where it met
the air. Squat and upright: never long, narrow and lidded (the owner rejected drop coffins).
"""
import json, math, os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
WAR = json.load(open(os.path.join(ROOT, "data", "battle", "war.json"), encoding="utf-8"))
SIZE = {b["name"]: (float(b["halfWide"]), float(b["halfDeep"]), float(b["height"])) for b in WAR["buildings"]}

# ---- the ammunition drop: the ammo crate's three bays in a ribbed iron cradle on a thick blunt cast base with crush skids
DROP_HW, DROP_HD, DROP_H = SIZE.get("drop_crate", (0.8, 0.5, 0.9))
BASE_H = 0.14                      # the cast base the drop lands on (its bays stand on it)
CHAMFER = 0.16                     # the corners cut off: eight-sided in plan
RIB_W = 0.05                       # the cradle's ribs
BAY_SCALE = (0.90, 0.86)           # the ammo crate's bays (build_crate.py), drawn this much narrower inside the cradle
HANDLES = [[sx * (DROP_HW + .03), .55, sz * .26] for sx in (-1, 1) for sz in (-1, 1)]   # where the four carriers' hands go (as the crate's)

# ---- the weapon drop: a squat eight-sided iron rack on the same kind of base, guns and tubes strapped upright round a central post, in three rows
KIT_HW, KIT_HD, KIT_H = SIZE.get("kit_crate", (0.9, 0.9, 1.4))
KIT_R = min(KIT_HW, KIT_HD) * 0.96  # the base's outer radius (eight-sided)
KIT_POST = 0.07


def octagon(hw, hd, chamfer):
    """The eight corners of a rectangle with its corners cut off, counter-clockwise seen from above (x, z)."""
    c = chamfer
    return [(hw - c, -hd), (hw, -hd + c), (hw, hd - c), (hw - c, hd), (-hw + c, hd), (-hw, hd - c), (-hw, -hd + c), (-hw + c, -hd)]


def drop_crate_shell():
    """The ammunition drop's iron: base, skids, the cradle's ribs and top rim, the orange block, the heat shield's lip. Not its bays (build_crate.py's, scaled)."""
    hw, hd, h = DROP_HW, DROP_HD, DROP_H; p = []
    p.append(("box", (0, BASE_H / 2 + .02, 0), (2 * hw - .02, BASE_H - .04, 2 * hd - .02), "iron", 0))          # the cast base (chamfered by the kit)
    for z in (-hd * .55, hd * .55): p.append(("box", (0, .02, z), (2 * hw - .12, .04, .12), "iron", 0))          # crush skids under it
    top = h - .04
    for x in (-hw + .03, -hw * .33, hw * .33, hw - .03):                                                           # ribs up the long sides
        for z in (-hd + .03, hd - .03): p.append(("box", (x, (BASE_H + top) / 2, z), (RIB_W, top - BASE_H, RIB_W), "plate", 0))
    for z in (-hd * .33, hd * .33):                                                                                 # ribs up the ends
        for x in (-hw + .03, hw - .03): p.append(("box", (x, (BASE_H + top) / 2, z), (RIB_W, top - BASE_H, RIB_W), "plate", 0))
    for y in (BASE_H + .22, top - .02):                                                                            # two hoops round it
        p.append(("box", (0, y, hd - .03), (2 * hw - .02, .05, .03), "iron", 0)); p.append(("box", (0, y, -hd + .03), (2 * hw - .02, .05, .03), "iron", 0))
        p.append(("box", (hw - .03, y, 0), (.03, .05, 2 * hd - .02), "iron", 0)); p.append(("box", (-hw + .03, y, 0), (.03, .05, 2 * hd - .02), "iron", 0))
    p.append(("box", (0, h - .03, 0), (.36, .06, .22), "orange", 0))                                               # the orange block on top, over the middle bay's rail
    p.append(("box", (0, h - .05, 0), (2 * hw - .3, .03, .05), "iron", 0))                                         # the rail it sits on
    return p


def drop_crate_falling():
    """What falls: the iron above, and its bays seen from outside as three full blocks (brass cartridges, shells, rockets), the heat-blackened base first."""
    hw, hd, h = DROP_HW, DROP_HD, DROP_H; p = drop_crate_shell(); w = 2 * hw * BAY_SCALE[0]; d = 2 * hd * BAY_SCALE[1]; inner = h - BASE_H - .1
    for i, layer in enumerate(("sheet", "brass", "steel")):
        x = -w / 2 + w / 6 + i * w / 3; p.append(("box", (x, BASE_H + inner / 2 + .02, 0), (w / 3 - .03, inner, d), layer, 0))
    return p


def kit_crate_shell():
    """The weapon drop's iron: the eight-sided base and its skids, the post, three rings of straps, the top cap and its orange block."""
    r, h = KIT_R, KIT_H; p = []
    p.append(("box", (0, BASE_H / 2 + .02, 0), (2 * r * .92, BASE_H - .04, 2 * r * .92), "iron", 0))
    p.append(("box", (0, BASE_H / 2 + .02, 0), (2 * r * .92, BASE_H - .04, 2 * r * .92), "iron", 45))
    for a in (0, 90): p.append(("box", (0, .02, 0), (2 * r * .8, .04, .12), "iron", a))
    p.append(("cyl", (0, BASE_H, 0), (0, h - .06, 0), KIT_POST, "plate"))
    for y in (.38, .78, 1.15):                                                                                    # the straps' rings, eight-sided
        for k in range(8):
            a = math.radians(k * 45 + 22.5); ro = .42; x, z = ro * math.cos(a), ro * math.sin(a); L = 2 * ro * math.tan(math.radians(22.5))
            p.append(("box", (x, y, z), (.04, .05, L + .02), "iron", -math.degrees(a)))
        for k in range(4): a = math.radians(k * 90 + 22.5); p.append(("box", (.21 * math.cos(a), y, .21 * math.sin(a)), (.42, .035, .035), "iron", -math.degrees(a)))
    p.append(("cyl", (0, h - .1, 0), (0, h - .02, 0), .26, "plate"))                                              # the top cap
    p.append(("box", (0, h + .02, 0), (.26, .08, .18), "orange", 0))
    return p


def kit_crate_load(rows=3):
    """The kit strapped round the post, each as ("box"/"cyl", ..., row): row 0 the bottom (emptied last). Machine guns (barrel and box), launcher tubes, burners (tank and nozzle)."""
    out = []
    for k in range(8):
        a = math.radians(k * 45); x, z = .46 * math.cos(a), .46 * math.sin(a); kind = k % 3; row = k % rows
        if kind == 0:   # a machine gun standing on its butt: receiver box, barrel up, a drum
            out.append((("box", (x, .5, z), (.09, .36, .12), "plate", -math.degrees(a)), row)); out.append((("cyl", (x, .68, z), (x, 1.22, z), .025, "steel"), row))
            out.append((("cyl", (x - .06 * math.sin(a), .52, z + .06 * math.cos(a)), (x + .06 * math.sin(a), .52, z - .06 * math.cos(a)), .07, "iron"), row))
        elif kind == 1:  # a launcher tube, olive with an orange-banded mouth
            out.append((("cyl", (x, BASE_H + .05, z), (x, 1.25, z), .065, "plate"), row)); out.append((("cyl", (x, 1.18, z), (x, 1.25, z), .07, "orange"), row))
        else:            # a burner: its fuel tank and the nozzle beside it
            out.append((("cyl", (x, BASE_H + .05, z), (x, .9, z), .09, "sheet"), row)); out.append((("cyl", (x + .1 * math.cos(a), .3, z + .1 * math.sin(a)), (x + .1 * math.cos(a), 1.05, z + .1 * math.sin(a)), .022, "brass"), row))
    return out


def kit_crate_falling():
    return kit_crate_shell() + [piece for piece, _ in kit_crate_load()]
