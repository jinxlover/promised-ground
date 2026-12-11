"""The Thatch, the anti-air vehicle (v0.3.4, v034-thatch; docs/design/VEHICLES.md "The Thatch", GAME_BIBLE 8.49). Our own design, built in
code on vehicle_kit.py in the Ox's way (build_howitzer_tank.py's pattern): a hull, the hood that turns on it, the three barrels that pitch in the
hood, plus a damaged hull and a wreck. Straight into the game (no placeholders, no sheets first).

Run headless, one job at a time, through the cutoff (everything is painted on the processor; no Cycles):
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_thatch.py -- build

build: assets/models/thatch_hull.glb, thatch_hull_damaged.glb, thatch_hood.glb, thatch_barrels.glb, thatch_wreck.glb, their .body.json,
       thatch.vehicle.json, and the maps in assets/textures/models/<file>/body/.

Shape (Blender metres: X the front, Y the left, Z up; the game gets X front, Y up, Z right):
- Hull 6.0 long, 3.0 over the skirts, low: the deck at 1.25, a short sloped nose, the driver's hatch front left. Behind the ring the deck steps
  down to a shelf at 1.0 with a rail round it: the open back, where the back gunner kneels at a machine gun on a post (as the Ox's rail gun)
  over the engine's louvres. The Ox's running gear, smaller: five double road wheels a side, the sprocket in front, the idler behind, two return
  rollers, 0.55 m tracks whose links run (vehicle_tracks.py). Skirts of four strips a side.
- The brass chute: round the ring a trough catches the spent cases; a chute runs from it down the right flank into a box that is always
  overflowing, cases heaped in it and spilled on the deck and the skirt (GAME_BIBLE 8.49: shown, never said).
- The hood (thatch_hood, the "turret"): the sky mount's (tools/blender/sky_mount.py, v034-sky's module, as the contract has it: one mount for the
  Sky gun and the Thatch) on its turret ring with three barrels' room: the trunnion cheeks, the layer's hand wheels, seven iron slats on two arches,
  the barrels' slot through the middle three, the spotter's slot low on the left, one orange plate on its back edge, the clip rack. The Thatch adds
  plate skirts closing its sides and front from the ring to the arches (the crew ride inside; the back is open, the way in), a band on their back
  edges, and the spotter's step under his slot (he kneels on it, his head at the slot).
- The barrels (thatch_barrels, the "gun"): the sky mount's guns, three of them (cradle, receivers, clips, sleeves, barrels, brakes, ring sight), the
  two side barrels splayed outward into a fan. They pitch from 5 to 85 degrees (never lower: they never point at the ground).
Paint zones (vehicle_kit "machine"): plates (none), coat R (skirts), panel G (the number plate on the nose), accent B (the orange plate on the
hood), band A (the back plate's stripe and the hood skirts' back edges). Iron, brass, the clip rack's wood and the barrels are unpainted.
Run it after v034-sky's sky_mount.py is in the tree (it is imported from beside this file).
Our own shapes: no other game's flak tank, no carrier hull (VEHICLES.md 148), no brown plate, no shovels.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402
import vehicle_kit as vk  # noqa: E402
import vehicle_tracks as vt  # noqa: E402
from vehicle_kit import Piece, game  # noqa: E402
import sky_mount as sm  # noqa: E402  (v034-sky's; it puts tools/blender/humans on the path for kit)
import kit  # noqa: E402

vt.patch_kit(vk)
# The spent cases' brass: an unpainted zone of its own, appended so every other model's swatches stay where they are.
if "brass" not in vk.ZONES:
    vk.ZONES["brass"] = (None, False, "A9873F", (169, 135, 63), 0.40, 0.85)
    vk.SWATCHED.append("brass")
    vk.BURNT["brass"] = "rust"

# ---- Dimensions -------------------------------------------------------------------------------------------------
HALF_L = 3.0
DECK = 1.25
SHELF = 1.0                 # the open back's floor
SHELF_X = -1.2              # where the deck steps down to the shelf
BELLY = 0.40
CORE_Y = 0.85
SPONSON_Y = 1.38
SKIRT_Y = 1.46
GLACIS_X = 1.9
NOSE = (3.0, 0.78)
TRACK_Y, TRACK_W = 1.13, 0.55
ROAD = [-2.0, -1.0, 0.0, 1.0, 2.0]
ROAD_R, ROAD_Z = 0.32, 0.34
SPROCKET = (2.62, 0.58, 0.27)
IDLER = (-2.66, 0.50, 0.25)
ROLLERS = [(-1.0, 0.78, 0.07), (1.0, 0.78, 0.07)]
TURRET_AT = Vector((0.15, 0.0, DECK))      # the hood's ring centre, on the deck (hull frame): the sky mount's foot
GUN_AT = Vector((sm.PIVOT[2], sm.PIVOT[0], sm.PIVOT[1]))   # the trunnions in the hood's frame (sky_mount.PIVOT, its barrelsAt)
FAN = 1.5                                 # degrees between barrels, outward (war.json thatch.mount.fan)
FAN_PIVOT = 0.2                           # kit z: a side barrel turns into the fan about its sleeve's start
SNAP_AT = 1.0                             # kit z: the wreck's left barrel ends here
DOWN, UP = -5.0, 85.0                     # gun_pitch: it never lays lower than 5 degrees up
MG_PINTLE = Vector((-2.55, 0.0, SHELF + 0.78))
RING_R = 1.25                             # the sky mount's turret ring (sky_mount.hood on="ring")
SPOT_AHEAD, SPOT_LEFT, SPOT_FEET = 0.15, 0.92, 0.65   # the spotter's feet on his step, hood frame: under the slot in the second slat on the left
KIT_ZONES = {"plate": ("plates", "z"), "orange": ("accent", "z"), "iron": ("iron", "s"), "steel": ("iron", "s"), "brass": ("brass", "s"),
             "timber": ("wood", "s"), "rust": ("rust", "s")}
BUDGETS = {"thatch_hull": (30000, 9000), "thatch_hull_damaged": (30000, 9000), "thatch_hood": (10000, 3000),
           "thatch_barrels": (5000, 1500), "thatch_wreck": (38000, 11000)}
NUMBER = [0.0, 0.62, 0.38, 0.16]
SOOT = [((-1.6, -1.35, 1.1), 1.2), ((-2.7, 0.2, 1.1), 1.2), ((1.2, 1.35, 0.95), 0.9), ((0.4, -0.9, 1.4), 1.0)]


def rz(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


def ry(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Y")


# ---- The track (the Ox's running gear: vehicle_tracks.py links) ---------------------------------------------------------
def track_loop():
    """The links' centre line round the wheels (x, z), as ((x, z), (tx, tz)) at even steps; the step (m)."""
    circles = [(x, ROAD_Z, ROAD_R) for x in ROAD] + [SPROCKET, IDLER] + ROLLERS
    pts = []
    for cx, cz, r in circles:
        for k in range(72):
            a = 2 * math.pi * k / 72
            pts.append((round(cx + (r + 0.025) * math.cos(a), 5), round(cz + (r + 0.025) * math.sin(a), 5)))
    pts = sorted(set(pts))

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lower, upper = [], []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    hull = lower[:-1] + upper[:-1]
    seg = [math.dist(hull[i], hull[(i + 1) % len(hull)]) for i in range(len(hull))]
    total = sum(seg)
    count = round(total / 0.155)
    step = total / count
    out, i, along = [], 0, 0.0
    for k in range(count):
        s = k * step
        while along + seg[i] < s:
            along += seg[i]
            i += 1
        t = (s - along) / seg[i]
        a, b = hull[i], hull[(i + 1) % len(hull)]
        out.append(((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t), ((b[0] - a[0]) / seg[i], (b[1] - a[1]) / seg[i])))
    return out, step


def glacis_z(x):
    return DECK - (x - GLACIS_X) * (DECK - NOSE[1]) / (NOSE[0] - GLACIS_X)


def case(p, at, axis, spent=True):
    """One 30 mm case: a brass body, a darker rim; spent: open at the mouth (dark), else a grey round in it."""
    a = Vector(axis).normalized()
    c = Vector(at)
    p.cyl(c, a, 0.017, 0.13, "brass", "d", seg=6)
    p.cyl(c - a * 0.068, a, 0.019, 0.012, "brass", "d", seg=6)
    if not spent:
        p.cyl(c + a * 0.1, a, 0.014, 0.07, "iron", "d", seg=6)


def heap(p, rng, centre, spread, n, low, high):
    """Spent cases lying every which way in a heap round centre (x, y), from low to high."""
    for _ in range(n):
        r = spread * math.sqrt(rng.random())
        t = rng.random() * 2 * math.pi
        x, y = centre[0] + r * math.cos(t), centre[1] + r * math.sin(t)
        z = low + (high - low) * (1 - r / max(spread, 0.01)) * rng.uniform(0.3, 1.0)
        a = rng.random() * 2 * math.pi
        tilt = rng.uniform(-0.4, 0.4)
        case(p, (x, y, z), (math.cos(a), math.sin(a), tilt))


# ---- Hull -------------------------------------------------------------------------------------------------------
def build_hull(state="repaired"):
    """state: repaired, damaged (two skirt strips gone, holes, the case box tipped and spilled, the left track's back links broken),
    wreck (a burnt Piece: links burnt through, skirts gone, the chute torn off)."""
    burnt = state == "wreck"
    p = Piece("thatch_" + ("wreck_hull" if burnt else "hull_damaged" if state == "damaged" else "hull"), burnt=burnt)
    rng = random.Random(41)
    tip_x, tip_z = NOSE
    # The core between the tracks (the deck steps down at SHELF_X to the open back's shelf), the sponsons over the tracks.
    p.side_prism([(-HALF_L + 0.05, BELLY), (-HALF_L + 0.05, SHELF), (SHELF_X, SHELF), (SHELF_X, DECK), (GLACIS_X, DECK), (tip_x - 0.04, tip_z - 0.03), (2.8, BELLY)], -CORE_Y, CORE_Y, "plates", bevel=0.02)
    for s in (-1, 1):
        y0, y1 = sorted((s * CORE_Y, s * SPONSON_Y))
        p.side_prism([(-HALF_L + 0.05, 0.92), (-HALF_L + 0.05, SHELF), (SHELF_X, SHELF), (SHELF_X, DECK), (GLACIS_X, DECK), (2.6, 0.92)], y0, y1, "plates", bevel=0.015)
    # Deck plates in three strips (front deck and nose), the shelf's floor, bolts.
    for y0, y1 in ((-1.40, -0.47), (-0.49, 0.49), (0.47, 1.40)):
        p.slab([(SHELF_X, y0, DECK), (GLACIS_X, y0, DECK), (GLACIS_X, y1, DECK), (SHELF_X, y1, DECK)], 0.04, "plates", bevel=0.01)
        outer = abs(y0) > 1.0 or abs(y1) > 1.0
        end = 2.6 if outer else tip_x
        p.slab([(GLACIS_X, y0, DECK), (end, y0, glacis_z(end)), (end, y1, glacis_z(end)), (GLACIS_X, y1, DECK)], 0.04, "plates", bevel=0.01)
        for x in np.arange(SHELF_X + 0.15, GLACIS_X - 0.1, 0.5):
            for y in (y0 + 0.05, y1 - 0.05):
                if (x - TURRET_AT.x) ** 2 + y * y > (RING_R + 0.2) ** 2:
                    p.bolt((x, y, DECK + 0.002), (0, 0, 1))
        p.slab([(-HALF_L, y0, SHELF), (SHELF_X, y0, SHELF), (SHELF_X, y1, SHELF), (-HALF_L, y1, SHELF)], 0.03, "plates", bevel=0.008)
    nose_n = Vector((DECK - tip_z, 0, tip_x - GLACIS_X)).normalized()
    # The white number plate on the nose; the driver's hatch front left with its hinges and slit; two headlamps; tow hooks.
    p.slab([(2.95, -0.22, 0.55), (2.95, 0.22, 0.55), (2.95, 0.22, 0.73), (2.95, -0.22, 0.73)], 0.02, "panel", bevel=0.004, up=(1, 0, 0))
    p.box((1.68, 0.72, DECK + 0.04), (0.42, 0.42, 0.05), "plates", bevel=0.01)
    for dy in (-0.14, 0.14):
        p.hinge((1.47, 0.72 + dy, DECK + 0.07), "y", 0.12)
    p.box((2.1, 0.72, glacis_z(2.1) + 0.04), (0.07, 0.3, 0.05), "dark", "s")
    for s in (-1, 1):
        lamp = Vector((2.5, s * 1.18, 1.05))
        p.cyl(lamp, "x", 0.09, 0.15, "iron", seg=12)
        p.cyl(lamp + Vector((0.08, 0, 0)), "x", 0.075, 0.012, "glass", seg=12)
        p.span(lamp + Vector((0.05, 0, 0.12)), lamp + Vector((0.11, 0, -0.09)), 0.018, "iron", "d")
    for x, d in ((2.95, 1), (-3.02, -1)):
        for y in (-0.6, 0.6):
            p.box((x + d * 0.05, y, 0.6), (0.13, 0.1, 0.08), "iron", "d")
    # The ring's base plate and the cases' trough round it (the hood turns above it).
    p.ring((TURRET_AT.x, 0, DECK + 0.03), "z", RING_R + 0.06, RING_R - 0.12, 0.06, "iron", "s", seg=32)
    p.ring((TURRET_AT.x, 0, DECK + 0.07), "z", RING_R + 0.12, RING_R + 0.08, 0.1, "iron", "s", seg=32)
    # The brass chute: from the trough's right rear, down onto the shelf into the case box at its right front corner; cases heaped in it and over.
    spill = state != "repaired"
    if not burnt:
        a = math.radians(-140)
        mouth = Vector((TURRET_AT.x + (RING_R + 0.1) * math.cos(a), (RING_R + 0.1) * math.sin(a), DECK + 0.1))
        end = Vector((-1.42, -1.02, SHELF + 0.42))
        t = (end - mouth).normalized()
        L = (end - mouth).length
        side = t.cross(Vector((0, 0, 1))).normalized()
        m = Matrix((t, side, t.cross(side).normalized())).transposed()
        p.box((mouth + end) / 2, (L, 0.2, 0.02), "iron", "s", m)                            # the chute's floor
        for s in (-1, 1):
            p.box((mouth + end) / 2 + side * s * 0.1 + Vector((0, 0, 0.05)), (L, 0.015, 0.1), "iron", "s", m)
        box_c = Vector((-1.5, -1.1, SHELF + 0.2))
        tip = rz(-18) if spill else Matrix.Identity(4)
        bx = Matrix.Translation(box_c) @ tip
        for (cx, cy, cz), (sx, sy, sz) in (((0, 0, -0.18), (0.5, 0.38, 0.03)), ((0, 0.18, 0), (0.5, 0.03, 0.38)), ((0, -0.18, 0), (0.5, 0.03, 0.38)),
                                          ((0.24, 0, 0), (0.03, 0.38, 0.38)), ((-0.24, 0, 0), (0.03, 0.38, 0.38))):
            p.box(bx @ Vector((cx, cy, cz)), (sx, sy, sz), "iron", "s", bx.to_3x3())
        heap(p, rng, (box_c.x, box_c.y), 0.24, 56, SHELF + 0.05, SHELF + 0.52)                    # always overflowing
        heap(p, rng, (-1.62, -0.72), 0.34, 18 if not spill else 34, SHELF + 0.03, SHELF + 0.1)    # spilled over the shelf
        heap(p, rng, (-1.3, -1.43), 0.25, 6 if not spill else 14, 0.97, 1.0)                      # and over the skirt's top
        for k in range(7):
            case(p, mouth + t * (L * (k + 0.5) / 7) + Vector((0, 0, 0.04)), (t.x, t.y + 0.4 * (k % 2 - 0.5), 0))
    # The shelf's rail, the louvres over the engine, the back plate and its band, the exhausts.
    for s in (-1, 1):
        p.span((-HALF_L + 0.08, s * 1.32, SHELF), (-HALF_L + 0.08, s * 1.32, SHELF + 0.75), 0.03, "iron", "s")
        p.span((SHELF_X - 0.05, s * 1.32, DECK), (SHELF_X - 0.05, s * 1.32, SHELF + 0.75), 0.03, "iron", "s")
        p.span((-HALF_L + 0.08, s * 1.32, SHELF + 0.75), (SHELF_X - 0.05, s * 1.32, SHELF + 0.75), 0.03, "iron", "s")
        for k in range(7):
            x = -2.75 + k * 0.2
            p.box((x, s * 0.62, SHELF + 0.02), (0.05, 0.46, 0.025), "dark", "s")
            p.box((x + 0.03, s * 0.62, SHELF + 0.035), (0.04, 0.44, 0.012), "iron", "d")
        p.cyl((-2.6, s * 1.2, SHELF + 0.18), "x", 0.1, 0.55, "iron", seg=12)
        p.tube([(-2.88, s * 1.2, SHELF + 0.18), (-3.06, s * 1.2, SHELF + 0.18), (-3.1, s * 1.2, SHELF + 0.4)], 0.045, "dark", "s", seg=8)
    p.span((-HALF_L + 0.08, -1.32, SHELF + 0.75), (-HALF_L + 0.08, 1.32, SHELF + 0.75), 0.03, "iron", "s")
    p.box((-HALF_L - 0.005, 0, 0.82), (0.012, 1.6, 0.09), "band", "s")
    # The back gun on its post at the shelf's middle, looking back (the Ox's rail gun, smaller): post, cradle, receiver, cooling sleeve, drum.
    post_low = Vector((MG_PINTLE.x, 0, SHELF))
    p.cyl((post_low + MG_PINTLE) / 2, "z", 0.04, MG_PINTLE.z - SHELF, "iron", seg=10)
    p.cyl(post_low + Vector((0, 0, 0.02)), "z", 0.14, 0.04, "iron", seg=12)
    gz = MG_PINTLE.z + 0.08
    p.box((MG_PINTLE.x + 0.05, 0, gz), (0.5, 0.1, 0.13), "iron", bevel=0.008)
    p.cyl((MG_PINTLE.x - 0.48, 0, gz), "x", 0.042, 0.5, "iron", seg=10)
    for k in range(5):
        p.cyl((MG_PINTLE.x - 0.3 - 0.08 * k, 0.0, gz + 0.04), "x", 0.012, 0.03, "dark", "d", seg=6)
    p.cyl((MG_PINTLE.x - 0.76, 0, gz), "x", 0.03, 0.08, "iron", "s", seg=8)
    p.cyl((MG_PINTLE.x + 0.05, 0.13, gz - 0.12), "y", 0.1, 0.1, "iron", "s", seg=12)
    for s in (-1, 1):
        p.span((MG_PINTLE.x + 0.28, s * 0.09, gz - 0.06), (MG_PINTLE.x + 0.36, s * 0.13, gz - 0.2), 0.022, "iron", "d")   # the grips
    # Grab rails on the sponsons, a tool box on the left.
    for s in (-1, 1):
        p.span((1.1, s * 1.34, DECK + 0.1), (1.7, s * 1.34, DECK + 0.1), 0.025, "iron", "s")
    p.box((-0.55, 1.18, DECK + 0.13), (0.8, 0.28, 0.24), "plates", bevel=0.01)
    # Skirts: four strips a side on two bolts each, their cut edges show.
    for s in (-1, 1):
        p.box((0.0, s * 1.41, 0.94), (5.6, 0.1, 0.05), "coat", "s")
        xs = np.linspace(-2.8, 2.5, 5)
        for k in range(4):
            if (state == "damaged" and (s, k) in ((-1, 0), (1, 2))) or (burnt and (s, k) != (-1, 2)):
                continue
            a, b = xs[k] + 0.03, xs[k + 1] - 0.03
            p.box(((a + b) / 2, s * SKIRT_Y, 0.68), (b - a, 0.03, 0.48), "coat", bevel=0.006, cut=True)
            for x in (a + 0.15, b - 0.15):
                p.bolt((x, s * (SKIRT_Y + 0.016), 0.88), (0, s, 0), "coat", 0.05)
    # The running gear: double road wheels, sprocket, idler, rollers, and the links.
    loop, step = track_loop()
    for s in (-1, 1):
        y = s * TRACK_Y
        out = s
        for x in ROAD:
            for dy in (-0.15, 0.15):
                p.cyl((x, y + dy, ROAD_Z), "y", ROAD_R, 0.18, "rubber", seg=18)
                p.cyl((x, y + dy, ROAD_Z), "y", 0.23, 0.2, "iron", seg=12)
            p.cyl((x, y + out * 0.27, ROAD_Z), "y", 0.08, 0.04, "iron", seg=10)
            for k in range(5):
                a = 2 * math.pi * k / 5
                p.bolt((x + 0.065 * math.cos(a), y + out * 0.29, ROAD_Z + 0.065 * math.sin(a)), (0, out, 0), "iron", 0.024)
            p.span((x, y - out * 0.27, ROAD_Z), (x + 0.32, y - out * 0.38, ROAD_Z + 0.38), 0.055, "iron", "s")
        for cx, cz, r in (SPROCKET, IDLER):
            p.cyl((cx, y, cz), "y", 0.14, 0.52, "iron", seg=12)
            for dy in (-0.14, 0.14):
                p.cyl((cx, y + dy, cz), "y", r - 0.04, 0.08, "iron", seg=16)
                if cx > 0:
                    for k in range(12):
                        a = 2 * math.pi * (k + (0.5 if dy > 0 else 0)) / 12
                        p.box((cx + (r - 0.02) * math.cos(a), y + dy, cz + (r - 0.02) * math.sin(a)), (0.065, 0.07, 0.055), "iron", "d", Matrix.Rotation(-a, 3, "Y"))
        for cx, cz, r in ROLLERS:
            p.cyl((cx, y, cz), "y", r, 0.38, "iron", seg=10)
        for (x, z), (tx, tz) in loop:
            if burnt and (rng.random() < 0.14 or (s > 0 and z < 0.12 and x > 0.2)):
                continue
            if state == "damaged" and s > 0 and z < 0.3 and x < -1.7 and rng.random() < 0.55:
                continue
            c = Vector((x, y, z))
            t, n = Vector((tx, 0, tz)), Vector((tz, 0, -tx))
            vt.add_link(p, c, t, n, Vector((0, 1, 0)), step, TRACK_W, 0.05, s)
            m = Matrix((t, Vector((0, 1, 0)), n)).transposed()
            p.box(c - n * 0.05, (0.05, 0.06, 0.06), "iron", "d", m)   # the guide tooth
    if state == "damaged":
        for k, (at, n) in enumerate((((0.3, -SPONSON_Y - 0.004, 1.12), (0, -1, 0)), ((-1.6, SPONSON_Y + 0.004, 1.1), (0, 1, 0)),
                                     ((2.3, 0.3, glacis_z(2.3) + 0.05), (nose_n.x, 0, nose_n.z)), ((-HALF_L + 0.04, -0.5, 0.8), (-1, 0, 0)))):
            p.hole(at, n, 0.08 + 0.03 * (k % 3), seed=140 + k)
    return p, loop, step


# ---- The hood and the barrels: the sky mount (tools/blender/sky_mount.py, v034-sky's; the contract: "thatch imports it") ----------------------
def from_kit(p, k, keep=None, turn=None):
    """Every face of a sky_mount kit into Piece p, in the vehicles' Blender space (kit Z ahead, X left, Y up become X, Y, Z: a turn of the axes, the
    winding kept, as sky_mount.to_bpy does), each layer to its paint zone (KIT_ZONES). keep(centroid) False: the face is left out (a snapped barrel);
    turn(centroid): a 3x3 matrix and a pivot (kit space) to turn the face about first (a barrel splayed into the fan)."""
    bm = p.bm
    for pts, layer, *_ in k.faces:
        name = kit.NAMES[layer] if isinstance(layer, int) else layer
        zone, kind = KIT_ZONES.get(name, ("iron", "s"))
        c = sum((Vector(q) for q in pts), Vector()) / len(pts)
        if keep is not None and not keep(c):
            continue
        if turn is not None and (t := turn(c)) is not None:
            m, pivot = t
            pts = [pivot + m @ (Vector(q) - pivot) for q in pts]
        vs = [bm.verts.new((q.z, q.x, q.y)) for q in pts]
        try:
            f = bm.faces.new(vs)
        except ValueError:
            continue
        f.material_index = p.mat(zone, kind)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)


def build_hood(state="repaired"):
    """The sky mount's hood (sm.hood: the turret ring, the trunnion cheeks, the layer's hand wheels, seven slats on two arches with the barrels' slot
    and the spotter's slot low on the left, one orange plate on its back edge, the loader's clip rack) with three barrels' room, and what the Thatch
    adds to it as a vehicle: plate skirts closing its sides and front from the ring up to the arches' springing line (the crew ride inside; the back
    stays open, the way in), a band on their back edges, and the spotter's step under his slot (he kneels on it, his head at the slot: crew.spotter).
    wreck: burnt, the slats knocked loose and bent (sm.hood's bent), the skirts holed."""
    burnt = state == "wreck"
    p = Piece("thatch_" + ("wreck_hood" if burnt else "hood"), burnt=burnt)
    rng = random.Random(53)
    k = kit.Kit(0)
    sm.hood(k, 3, "ring", bent=random.Random(54) if burnt else None)
    from_kit(p, k)
    # The skirts: a plate each side just outside the arches' posts, and one across the front, from the ring's top to the springing line.
    y0, y1 = sm.HOOD_Z0 + 0.25, sm.HOOD_Z1 + 0.02          # kit z: back and front of the side skirts (Blender x)
    lo, hi = 0.25, sm.HOOD_Y                               # kit y: the ring's top, the springing line (Blender z)
    side = sm.HOOD_R + 0.1                                 # clear of the arches' posts and the clip rack inside
    for s in (-1, 1):
        q = [(y0, s * side, lo), (y1, s * side, lo), (y1, s * side, hi), (y0, s * side, hi)]
        p.slab(q, 0.03, "plates", bevel=0.005, up=(0, s, 0))
        p.box(((y0 + 0.05), s * (side + 0.02), (lo + hi) / 2), (0.08, 0.02, hi - lo), "band", "s")
        for x in np.linspace(y0 + 0.2, y1 - 0.2, 4):
            for z in (lo + 0.12, hi - 0.12):
                if not burnt:
                    p.bolt((x, s * (side + 0.016), z), (0, s, 0), "plates", 0.035)
        if burnt:
            p.hole((y0 + (y1 - y0) * (0.35 if s > 0 else 0.6), s * (side + 0.016), lo + 0.5), (0, s, 0), 0.12, seed=60 + s)
    q = [(y1, -side, lo), (y1, side, lo), (y1, side, hi - 0.1), (y1, -side, hi - 0.1)]
    p.slab(q, 0.03, "plates", bevel=0.005, up=(1, 0, 0))
    if not burnt:
        for yy in np.linspace(-side + 0.15, side - 0.15, 5):
            p.bolt((y1 + 0.016, yy, lo + 0.12), (1, 0, 0), "plates", 0.035)
    # The spotter's step: an iron box on the ring under the slot (kit x SPOT_LEFT to his left, Blender y), its top where his knee and foot go.
    p.box((SPOT_AHEAD, SPOT_LEFT, (lo + SPOT_FEET) / 2), (0.55, 0.4, SPOT_FEET - lo), "iron", bevel=0.01)
    p.span((SPOT_AHEAD + 0.25, SPOT_LEFT - 0.19, SPOT_FEET + 0.02), (SPOT_AHEAD - 0.25, SPOT_LEFT - 0.19, SPOT_FEET + 0.02), 0.025, "iron", "d")
    return p


def barrel_turn(c):
    """A face of a side barrel (sleeve, barrel, brake: ahead of the receiver) is turned about its own barrel's breech into the fan (FAN degrees, outward)."""
    for s in (-1, 1):
        x = s * sm.GAP
        if abs(c.x - x) < 0.12 and c.z > 0.19:
            return Matrix.Rotation(math.radians(s * FAN), 3, "Y"), Vector((x, 0.0, FAN_PIVOT))
    return None


def build_barrels(burnt=False):
    """The sky mount's guns (sm.guns: the cradle on the trunnions, three guns each with its receiver, feed tray and clip, sleeve, barrel and brake, the
    layer's ring sight) at the trunnions (origin), the side barrels splayed into the fan. burnt: the left barrel snapped short, the stump rusted."""
    p = Piece("thatch_" + ("wreck_barrels" if burnt else "barrels"), burnt=burnt)
    k = kit.Kit(0)
    sm.guns(k, 3, moving=not burnt)
    keep = (lambda c: not (abs(c.x - sm.GAP) < 0.12 and c.z > SNAP_AT)) if burnt else None
    from_kit(p, k, keep=keep, turn=barrel_turn)
    if burnt:
        m, pivot = barrel_turn(Vector((sm.GAP, 0, 1.0)))
        at = pivot + m @ (Vector((sm.GAP, 0, SNAP_AT)) - pivot)
        p.cyl((at.z, at.x, at.y), (math.cos(math.radians(FAN)), math.sin(math.radians(FAN)), 0), 0.05, 0.04, "rust", "d", seg=7)
    return p


def muzzle(s):
    """Barrel s (-1 right, 0 middle, 1 left)'s mouth in the barrels' frame (Blender metres), turned into the fan."""
    x = s * sm.GAP
    m = Matrix.Rotation(math.radians(s * FAN), 3, "Y")
    q = Vector((x, 0.0, FAN_PIVOT)) + m @ (Vector((x, 0.0, sm.LENGTH)) - Vector((x, 0.0, FAN_PIVOT)))
    return Vector((q.z, q.x, q.y))


PIVOTS = {"hood": TURRET_AT, "barrels": TURRET_AT + GUN_AT}


# ---- Build ------------------------------------------------------------------------------------------------------
def build():
    common.reset_scene()
    tris = {}
    hull, loop, step = build_hull()
    tris["thatch_hull"] = vk.make_model(hull.finish(), "thatch_hull", 311, 0.0, BUDGETS["thatch_hull"][1], BUDGETS["thatch_hull"])
    vk.write_body("thatch_hull", 1.3, 3.1, NUMBER)
    damaged, _, _ = build_hull("damaged")
    tris["thatch_hull_damaged"] = vk.make_model(damaged.finish(), "thatch_hull_damaged", 318, 0.0, BUDGETS["thatch_hull_damaged"][1], BUDGETS["thatch_hull_damaged"], soot=SOOT)
    vk.write_body("thatch_hull_damaged", 1.3, 3.1, NUMBER)
    tris["thatch_hood"] = vk.make_model(build_hood().finish(), "thatch_hood", 325, TURRET_AT.z, BUDGETS["thatch_hood"][1], BUDGETS["thatch_hood"])
    vk.write_body("thatch_hood", 2.3, 1.4)
    tris["thatch_barrels"] = vk.make_model(build_barrels().finish(), "thatch_barrels", 332, TURRET_AT.z + GUN_AT.z, BUDGETS["thatch_barrels"][1], BUDGETS["thatch_barrels"], tex=512)
    vk.write_body("thatch_barrels", 0.3, 2.3, painted=False)
    # The wreck: one burnt file, the hood slewed and its slats bent open, the barrels dropped to the lowest, one snapped; a little lower on broken tracks.
    w_hull, _, _ = build_hull("wreck")
    slew = rz(34)
    hood = vk.place(build_hood("wreck").finish(), Matrix.Translation(TURRET_AT) @ slew)
    gun = vk.place(build_barrels(True).finish(), Matrix.Translation(TURRET_AT) @ slew @ Matrix.Translation(GUN_AT) @ ry(-5))
    wreck = vk.join([w_hull.finish(), hood, gun], "thatch_wreck")
    vk.shift(wreck, (0, 0, -0.07))
    tris["thatch_wreck"] = vk.make_model(wreck, "thatch_wreck", 339, 0.0, BUDGETS["thatch_wreck"][1], BUDGETS["thatch_wreck"])
    vk.write_body("thatch_wreck", 2.6, 3.4, painted=False)
    spec(loop, step, tris)
    whole = [sum(tris[n][i] for n in ("thatch_hull", "thatch_hood", "thatch_barrels")) for i in (0, 1)]
    print(f"the whole Thatch: {whole[0]} triangles at LOD0, {whole[1]} at LOD1 (the Ox's budget 40000 / 12000)")
    if whole[0] > 40000 or whole[1] > 12000:
        raise ValueError("the whole Thatch is over the Ox's budget")
    common.save_work("thatch")


def spec(loop, step, tris):
    bottom = sorted(x for (x, z), _ in loop if z < 0.05)
    xs = np.linspace(bottom[0] + 0.1, bottom[-1] - 0.1, 7)
    muzzles = [game(tuple(round(c, 4) for c in muzzle(s))) for s in (-1, 0, 1)]
    common.write_json("thatch.vehicle.json", {
        "_": "The Thatch (v0.3.4, v034-thatch; tools/blender/build_thatch.py; GAME_BIBLE 8.49). Three bodies like the Ox: the hull (origin on the ground under its middle), the hood riding it at turret_at (hull frame, game axes: X front, Y up, Z right) and the barrels at gun_at in the hood's frame, pitching about its Z: from gun_pitch.down (negative: it never lays below 5 degrees up) to gun_pitch.up. muzzles are the three brakes' mouths in the barrels' frame (right, middle, left, as the rules fire them); rear_gun is in the hull's. The hood and the barrels are the sky mount (tools/blender/sky_mount.py, three barrels, on its turret ring) with the Thatch's skirts. The crew ride inside under the hood; the back gunner is drawn kneeling on the shelf at his gun, the spotter kneeling on his step with his head at the slot.",
        "kind": "tracked", "sink": 0.03,
        "pieces": {"Hull": "thatch_hull", "Turret": "thatch_hood", "Gun": "thatch_barrels"},
        "turret": "Turret", "gun": "Gun",
        "turret_at": game(TURRET_AT), "gun_at": game(GUN_AT),
        "gun_pitch": {"down": DOWN, "up": UP},
        "muzzle": muzzles[1], "muzzles": muzzles,
        "rear_gun": {"piece": "Hull", "at": game((MG_PINTLE.x - 0.8, 0, MG_PINTLE.z + 0.08)), "pivot": game(MG_PINTLE), "dir": [-1.0, 0.0, 0.0], "gunner_seat": 0,
                     "_": "A machine gun on a post at the shelf's middle, looking back (as the Ox's rail gun). at: its muzzle; pivot: where it turns on the post. Fixed to the hull mesh. The crew's machine gunner works it."},
        "crew": {"inside": True, "gunner": {"at": game((-1.85, 0.0, SHELF)), "face": [-1.0, 0.0, 0.0]},
                 "spotter": {"at": game((SPOT_AHEAD, SPOT_LEFT, SPOT_FEET)), "face": [1.0, 0.0, 0.0]},
                 "_": "The crew ride inside, under the hood. Drawn: the back gunner kneeling on the shelf at his gun's grips (gunner; at: his feet, hull frame; face: the way he looks) and the spotter, the crew's leader, kneeling on his step with his head at the slot low on the hood's left (spotter; at: his feet, hood frame: he turns with it). The rest are not drawn."},
        "variants": {"repaired": "thatch_hull", "damaged": "thatch_hull_damaged", "wreck": "thatch_wreck",
                     "_": "The damaged hull (its hood and barrels ride it) below war.json vehicleLooks.damagedBelow; a dead one is drawn as the wreck (one burnt file: the slats bent open, one barrel snapped)."},
        "smoke": {"at": game((-2.4, 0.0, SHELF + 0.4)), "_": "over the engine's louvres on the shelf"},
        "exhaust": [game((-3.1, 1.2, SHELF + 0.4)), game((-3.1, -1.2, SHELF + 0.4))], "exhaust_dir": [-0.3, 0.6, 0.0],
        "headlamps": [game((2.58, 1.18, 1.05)), game((2.58, -1.18, 1.05))],
        "contacts": [game((x, s * TRACK_Y, 0.0)) for s in (1, -1) for x in xs],
        "wheels": {}, "tracks": [], "track_y": TRACK_Y, "track_width": TRACK_W,
        "track_uv": vt.sidecar(step),
        "springs": {"bogies": ROAD, "track_y": TRACK_Y, "wheel_r": ROAD_R,
                    "travel": 0.15, "springHz": 1.5, "damping": 0.55, "pitchPerAccel": 0.024, "rollPerSide": 0.014, "jolt": 0.05,
                    "_": "Picture only: the road wheels' x along each track (m, hull frame) on their own springs: travel (m), frequency (Hz), damping (share of critical), the hull's nose-up per m/s2 of braking and lean per m/s2 sideways (radians), the jolt (m/s) off a lip."},
        "size": {"long": 6.0, "wide": 2.95, "high": round(TURRET_AT.z + sm.HOOD_Y + sm.HOOD_R + 0.12, 3), "gun_out": round(TURRET_AT.x + GUN_AT.x + muzzle(0).x - HALF_L, 3)},
        "paint": {"zones": "machine", "the plate on the hood's back edge": "accent (blue): orange in the default scheme", "number plate on the nose": "panel (green)",
                  "skirts": "coat (red)", "back plate's stripe, the hood skirts' back edges": "band (alpha)", "everything else painted": "plates",
                  "barrels, back gun, chute, case box, the hood's arches and wheels": "iron, unpainted", "spent cases, the clips": "brass, unpainted", "the clip rack": "wood, unpainted", "wreck": "no paint at all"},
        "triangles": {k: list(v) for k, v in tris.items()},
        "collision": [
            {"node": "Hull", "centre": game((0.0, 0.0, 0.83)), "half": [3.0, 0.43, 1.45], "rotation": [0, 0, 0, 1]},
            {"node": "Turret", "centre": game((TURRET_AT.x + (sm.HOOD_Z0 + sm.HOOD_Z1) / 2, 0.0, DECK + 1.24)), "half": [round((sm.HOOD_Z1 - sm.HOOD_Z0) / 2, 3), 1.24, sm.HOOD_R + 0.07], "rotation": [0, 0, 0, 1]},
            {"node": "Gun", "centre": game((TURRET_AT.x + GUN_AT.x + 1.25, 0.0, DECK + GUN_AT.z)), "half": [1.15, 0.12, 0.45], "rotation": [0, 0, 0, 1]},
        ],
    })


if __name__ == "__main__":
    mode = (common.script_args() or ["build"])[0]
    {"build": build}[mode]()
    print("build_thatch done:", mode)
