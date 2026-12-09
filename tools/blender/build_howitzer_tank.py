"""The howitzer tank (GAME_BIBLE 8.13 and 8.23; plan B4 stand-in 1; v0.1.2 vehiclelook). Our own design, built in code on
vehicle_kit.py in the Ox's way: a hull, a turret that turns on it and the gun that pitches in the turret, plus a damaged
hull and a wreck. Straight into the game (the owner, board q16: no sheets first).

Run headless, one job at a time, through the cutoff (Cycles is never used here; everything is painted on the processor):
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_howitzer_tank.py -- build

build: assets/models/howitzer_tank_hull.glb, howitzer_tank_hull_damaged.glb, howitzer_tank_turret.glb, howitzer_tank_gun.glb,
       howitzer_tank_wreck.glb, their .body.json, howitzer_tank.vehicle.json, and the maps in assets/textures/models/<file>/body/.

Shape (Blender metres: X the front, Y the left, Z up; the game gets X front, Y up, Z right):
- Hull 7.0 long, 3.4 over the skirts (7.2 with the tow hooks). Five double road wheels a side, the sprocket in front, the
  idler behind, three return rollers; 0.6 m tracks whose links run (vehicle_tracks.py). A short sloped nose with the
  orange plate on it, the driver's hatch beside it, two headlamps on the fenders. Skirts of four strips a side to the
  axles. Behind the turret a back deck with a rack of twelve shells between two folding seats; two exhausts at the back.
- Turret: a square box on a ring 0.2 m ahead of the middle, its front plate sloped back, side walls stepping down to the
  back, a short roof over the front only (the orange roof plate on it), and NO back wall: the crew stand in it and the
  loaders take shells from the deck rack straight into the breech. Four ready shells stand inside each wall.
- Gun: the pit's howitzer: breech block, cradle, two recoil cylinders over the barrel, a mantlet, a ringed barrel and a
  slotted muzzle brake, the muzzle 4.63 m ahead of the trunnion. It pitches from 5 degrees down to 50 up.
- Little armour: thin plates everywhere, which is what the open back says.
Paint zones (vehicle_kit "machine"): plates (none), coat R (skirts), panel G (the number plate on the nose), accent B
(the orange plates), band A (the turret's side stripe and the back plate's). The gun is iron: no paint.
"""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402
import vehicle_kit as vk  # noqa: E402
import vehicle_tracks as vt  # noqa: E402
from vehicle_kit import Piece, game  # noqa: E402

vt.patch_kit(vk)

# ---- Dimensions -------------------------------------------------------------------------------------------------
HALF_L = 3.5
DECK = 1.35
BELLY = 0.42
CORE_Y = 0.98
SPONSON_Y = 1.62
SKIRT_Y = 1.70
GLACIS_X = 2.1
NOSE = (3.5, 0.85)
TRACK_Y, TRACK_W = 1.32, 0.6
ROAD = [-2.3, -1.15, 0.0, 1.15, 2.3]
ROAD_R, ROAD_Z = 0.34, 0.36
SPROCKET = (3.12, 0.62, 0.29)
IDLER = (-3.18, 0.55, 0.27)
ROLLERS = [(-1.6, 0.86, 0.07), (0.0, 0.86, 0.07), (1.6, 0.86, 0.07)]
TURRET_AT = Vector((0.2, 0.0, DECK))
GUN_AT = Vector((0.75, 0.0, 0.62))
MUZZLE_X = 4.63
DOWN, UP = 5.0, 50.0
RACK = (-3.3, -2.05)   # the shell rack's x on the back deck
BUDGETS = {"howitzer_tank_hull": (40000, 12000), "howitzer_tank_hull_damaged": (40000, 12000), "howitzer_tank_turret": (12000, 3000),
           "howitzer_tank_gun": (6000, 1500), "howitzer_tank_wreck": (36000, 10000)}
NUMBER = [0.0, 0.65, 0.4, 0.16]
SOOT = [((-1.0, -1.65, 1.2), 1.3), ((-3.2, 0.0, 1.3), 1.4), ((1.4, 1.65, 1.0), 1.0), ((-2.6, -0.8, 1.45), 1.0)]


def rz(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


def ry(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Y")


# ---- The track --------------------------------------------------------------------------------------------------
def track_loop():
    """The links' centre line round the wheels (x, z), counter-clockwise (the bottom run forwards, the top backwards),
    as ((x, z), (tx, tz)) at even steps; the step (m)."""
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
    count = round(total / 0.16)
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


# ---- Hull -------------------------------------------------------------------------------------------------------
def shell(p, at, axis, length=0.72, r=0.075, live=True):
    """One of the pit's shells lying along axis: a dark body, a copper band, a pale nose."""
    a = Vector(axis).normalized()
    c = Vector(at)
    p.cyl(c, a, r, length * 0.72, "rocket", "s", seg=10)
    p.cyl(c - a * length * 0.3, a, r * 1.04, 0.04, "iron", "d", seg=10)
    if live:
        p.cyl(c + a * (length * 0.36 + 0.06), a, r * 0.72, 0.12, "pale", "s", seg=10)
        p.cyl(c + a * (length * 0.36 + 0.15), a, r * 0.36, 0.06, "pale", "d", seg=8)


def build_hull(state="repaired"):
    """state: repaired, damaged (two skirt strips gone, holes, the rack spilled, the left track's back links broken),
    wreck (a burnt Piece: links burnt through, the right track thrown off its front, skirts gone, the rack empty)."""
    burnt = state == "wreck"
    p = Piece("howitzer_tank_" + ("wreck_hull" if burnt else "hull_damaged" if state == "damaged" else "hull"), burnt=burnt)
    rng = random.Random(23)
    tip_x, tip_z = NOSE
    # The core between the tracks, the sponsons over them.
    p.side_prism([(-HALF_L + 0.05, BELLY), (-HALF_L + 0.05, DECK), (GLACIS_X, DECK), (tip_x - 0.04, tip_z - 0.03), (3.3, BELLY)], -CORE_Y, CORE_Y, "plates", bevel=0.02)
    for s in (-1, 1):
        y0, y1 = sorted((s * CORE_Y, s * SPONSON_Y))
        p.side_prism([(-HALF_L + 0.05, 1.0), (-HALF_L + 0.05, DECK), (GLACIS_X, DECK), (3.05, 1.0)], y0, y1, "plates", bevel=0.015)
    # Deck plates in three strips, the nose plate, the panel lines.
    for y0, y1 in ((-1.66, -0.56), (-0.58, 0.58), (0.56, 1.66)):
        p.slab([(-HALF_L, y0, DECK), (GLACIS_X, y0, DECK), (GLACIS_X, y1, DECK), (-HALF_L, y1, DECK)], 0.04, "plates", bevel=0.01)
        outer = abs(y0) > 1.0 or abs(y1) > 1.0
        end = 3.05 if outer else tip_x
        p.slab([(GLACIS_X, y0, DECK), (end, y0, glacis_z(end)), (end, y1, glacis_z(end)), (GLACIS_X, y1, DECK)], 0.04, "plates", bevel=0.01)
        for x in np.arange(-3.3, GLACIS_X - 0.1, 0.55):
            for y in (y0 + 0.05, y1 - 0.05):
                p.bolt((x, y, DECK + 0.002), (0, 0, 1))
    nose_n = Vector((DECK - tip_z, 0, tip_x - GLACIS_X)).normalized()
    # The orange plate on the front, on four bolts; the white number plate on the lower front.
    p.slab([(2.45, -0.62, glacis_z(2.45) + 0.012), (3.15, -0.62, glacis_z(3.15) + 0.012), (3.15, 0.62, glacis_z(3.15) + 0.012), (2.45, 0.62, glacis_z(2.45) + 0.012)], 0.02, "accent", bevel=0.005)
    for x in (2.52, 3.08):
        for y in (-0.55, 0.55):
            p.bolt((x, y, glacis_z(x) + 0.016), nose_n, "accent", 0.04)
    p.slab([(3.46, -0.24, 0.56), (3.46, 0.24, 0.56), (3.46, 0.24, 0.76), (3.46, -0.24, 0.76)], 0.02, "panel", bevel=0.004, up=(1, 0, 0))
    # Driver's hatch (front left of the turret), two hinges, his slit; two headlamps on the fenders with their guards.
    p.box((1.75, 0.62, DECK + 0.04), (0.55, 0.55, 0.05), "plates", bevel=0.01)
    for dy in (-0.17, 0.17):
        p.hinge((1.46, 0.62 + dy, DECK + 0.07), "y", 0.12)
    p.box((2.08, 0.62, DECK + 0.06), (0.08, 0.34, 0.05), "dark", "s")
    for s in (-1, 1):
        lamp = Vector((2.95, s * 1.36, 1.13))
        p.cyl(lamp, "x", 0.10, 0.16, "iron", seg=12)
        p.cyl(lamp + Vector((0.085, 0, 0)), "x", 0.082, 0.012, "glass", seg=12)
        p.span(lamp + Vector((0.05, 0, 0.13)), lamp + Vector((0.12, 0, -0.1)), 0.018, "iron", "d")
        p.box((2.95, s * 1.36, 1.0), (0.06, 0.06, 0.12), "iron", "d")
    # Tow hooks front and back.
    for x, d in ((3.45, 1), (-3.52, -1)):
        for y in (-0.7, 0.7):
            p.box((x + d * 0.06, y, 0.62), (0.14, 0.1, 0.08), "iron", "d")
    # The back plate and its band, the exhausts, the back deck's rack of twelve shells and two folding seats.
    p.box((-HALF_L - 0.005, 0, 1.18), (0.012, 1.9, 0.1), "band", "s")
    for s in (-1, 1):
        x = -3.15
        p.cyl((x, s * 1.28, DECK + 0.16), "x", 0.12, 0.6, "iron", seg=12)
        p.tube([(x - 0.3, s * 1.28, DECK + 0.16), (-3.62, s * 1.28, DECK + 0.16), (-3.66, s * 1.28, DECK + 0.32)], 0.05, "dark", "s", seg=8)
    x0, x1 = RACK
    for y in (-0.62, 0.62):
        p.box(((x0 + x1) / 2, y, DECK + 0.22), (x1 - x0, 0.05, 0.44), "iron", "s")
    for x in (x0, (x0 + x1) / 2, x1):
        p.box((x, 0, DECK + 0.03), (0.05, 1.3, 0.05), "iron", "s")
        p.box((x, 0, DECK + 0.42), (0.05, 1.3, 0.04), "iron", "d")
    left = 0 if burnt else 12
    if state == "damaged":
        left = 7
    k = 0
    for row in range(2):
        for i in range(6):
            if k < left:
                shell(p, (x0 + 0.12 + i * (x1 - x0 - 0.24) / 5, 0, DECK + 0.1 + row * 0.17), (0, 1, 0), 1.1)
            k += 1
    if state == "damaged":   # spilled on the deck
        for i, (x, y, a) in enumerate(((-2.4, 1.05, 20), (-2.9, -1.1, -35), (-1.7, -1.25, 70))):
            shell(p, (x, y, DECK + 0.08), (math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
    for s in (-1, 1):
        seat = Vector((-2.4, s * 1.25, DECK + 0.42))
        p.box(seat, (0.36, 0.34, 0.05), "wood", "s")
        p.box(seat + Vector((-0.18, 0, 0.22)), (0.04, 0.34, 0.4), "wood", "s")
        for dx in (-0.14, 0.14):
            p.span((seat.x + dx, seat.y, DECK), (seat.x + dx, seat.y, seat.z - 0.03), 0.03, "iron", "s")
    # Grab rails along the sponsons; a tool box on the right.
    for s in (-1, 1):
        for x in (-1.6, 0.6):
            p.span((x - 0.4, s * 1.58, DECK + 0.1), (x + 0.4, s * 1.58, DECK + 0.1), 0.025, "iron", "s")
    p.box((-0.9, -1.4, DECK + 0.14), (0.9, 0.3, 0.26), "plates", bevel=0.01)
    # Skirts: four strips a side on two bolts each, their cut edges show.
    for s in (-1, 1):
        p.box((0.0, s * 1.665, 1.02), (6.5, 0.1, 0.05), "coat", "s")
        xs = np.linspace(-3.2, 3.0, 5)
        for k in range(4):
            if (state == "damaged" and (s, k) in ((-1, 1), (1, 3))) or (burnt and (s, k) != (1, 1)):
                continue
            a, b = xs[k] + 0.03, xs[k + 1] - 0.03
            p.box(((a + b) / 2, s * SKIRT_Y, 0.74), (b - a, 0.03, 0.52), "coat", bevel=0.006, cut=True)
            for x in (a + 0.15, b - 0.15):
                p.bolt((x, s * (SKIRT_Y + 0.016), 0.96), (0, s, 0), "coat", 0.055)
    # The running gear: double road wheels, sprocket, idler, rollers, and the links.
    loop, step = track_loop()
    for s in (-1, 1):
        y = s * TRACK_Y
        out = s
        for x in ROAD:
            for dy in (-0.17, 0.17):
                p.cyl((x, y + dy, ROAD_Z), "y", ROAD_R, 0.2, "rubber", seg=18)
                p.cyl((x, y + dy, ROAD_Z), "y", 0.25, 0.22, "iron", seg=12)
            p.cyl((x, y + out * 0.3, ROAD_Z), "y", 0.09, 0.04, "iron", seg=10)
            for k in range(5):
                a = 2 * math.pi * k / 5
                p.bolt((x + 0.07 * math.cos(a), y + out * 0.32, ROAD_Z + 0.07 * math.sin(a)), (0, out, 0), "iron", 0.025)
            p.span((x, y - out * 0.3, ROAD_Z), (x + 0.35, y - out * 0.42, ROAD_Z + 0.42), 0.06, "iron", "s")   # the arm up to the hull
        for cx, cz, r in (SPROCKET, IDLER):
            p.cyl((cx, y, cz), "y", 0.15, 0.58, "iron", seg=12)
            for dy in (-0.16, 0.16):
                p.cyl((cx, y + dy, cz), "y", r - 0.04, 0.09, "iron", seg=16)
                if cx > 0:
                    for k in range(12):
                        a = 2 * math.pi * (k + (0.5 if dy > 0 else 0)) / 12
                        p.box((cx + (r - 0.02) * math.cos(a), y + dy, cz + (r - 0.02) * math.sin(a)), (0.07, 0.08, 0.06), "iron", "d", Matrix.Rotation(-a, 3, "Y"))
        for cx, cz, r in ROLLERS:
            p.cyl((cx, y, cz), "y", r, 0.42, "iron", seg=10)
        for (x, z), (tx, tz) in loop:
            if burnt and (rng.random() < 0.14 or (s < 0 and z < 0.12 and x > 0.3)):
                continue
            if state == "damaged" and s > 0 and z < 0.3 and x < -2.0 and rng.random() < 0.55:
                continue
            c = Vector((x, y, z))
            t, n = Vector((tx, 0, tz)), Vector((tz, 0, -tx))
            vt.add_link(p, c, t, n, Vector((0, 1, 0)), step, TRACK_W, 0.05, s)
            m = Matrix((t, Vector((0, 1, 0)), n)).transposed()
            p.box(c - n * 0.05, (0.05, 0.06, 0.06), "iron", "d", m)   # the guide tooth
    if state == "damaged":
        for k, (at, n) in enumerate((((0.4, -SPONSON_Y - 0.004, 1.2), (0, -1, 0)), ((-1.8, -SPONSON_Y - 0.004, 1.15), (0, -1, 0)),
                                     ((2.7, 0.3, glacis_z(2.7) + 0.05), (nose_n.x, 0, nose_n.z)), ((-HALF_L + 0.04, -0.6, 1.0), (-1, 0, 0)),
                                     ((1.2, SPONSON_Y + 0.004, 1.15), (0, 1, 0)))):
            p.hole(at, n, 0.08 + 0.03 * (k % 3), seed=90 + k)
    return p, loop, step


# ---- Turret -----------------------------------------------------------------------------------------------------
def wall_top(x):
    """The side walls' top: 1.1 at the front plate, stepping down to 0.85 at the open back."""
    return 1.1 if x > 0.3 else 0.85 + 0.25 * max(0.0, (x + 1.15) / 1.45)


def build_turret(state="repaired", damaged=False):
    burnt = state == "wreck"
    p = Piece("howitzer_tank_" + ("wreck_turret" if burnt else "turret"), burnt=burnt)
    p.cyl((0, 0, 0.04), "z", 1.06, 0.08, "iron", "s", seg=32)                                         # the ring
    p.box((-0.05, 0, 0.1), (2.3, 2.0, 0.04), "plates")                                                 # the floor
    # The front plate, sloped back, with the gun's slot under the mantlet.
    front = [(1.12, -1.02, 0.1), (1.12, 1.02, 0.1), (0.9, 1.0, 1.12), (0.9, -1.0, 1.12)]
    p.slab(front, 0.05, "plates", bevel=0.01, up=(1, 0, 0.2))
    # Side walls stepping down to the open back, their cut edges showing; the band along them.
    for s in (-1, 1):
        prof = [(-1.15, 0.1), (1.1, 0.1), (0.92, 1.1), (0.3, 1.1), (-1.15, 0.85)]
        y0, y1 = sorted((s * 0.96, s * 1.0))
        p.side_prism(prof, y0, y1, "plates", bevel=0.006)
        p.box((-0.2, s * 1.006, 0.78), (1.6, 0.006, 0.09), "band", "s")
        for x in np.arange(-1.0, 0.9, 0.35):
            p.bolt((x, s * 1.003, 0.2), (0, s, 0), "plates", 0.04)
        p.weld((1.1, s * 1.005, 0.12), (0.92, s * 1.005, 1.08), (0.6, s, 0.1))
        p.span((-1.15, s * 0.98, wall_top(-1.15)), (-1.15, s * 0.98, 0.12), 0.05, "plates", "s")       # the back post
        # Four ready shells standing in a clip inside each wall.
        for i in range(4):
            if burnt or (damaged and s < 0 and i < 2):
                continue
            shell(p, (-0.55 + i * 0.2, s * 0.86, 0.5), (0, 0, 1), 0.7, 0.07)
        p.box((-0.25, s * 0.86, 0.32), (0.9, 0.18, 0.04), "iron", "s")
        p.box((-0.25, s * 0.86, 0.62), (0.9, 0.18, 0.03), "iron", "d")
    # A short roof over the front only, the orange roof plate on it; the sight hood on the left.
    p.slab([(0.3, -1.0, 1.1), (0.92, -1.0, 1.1), (0.92, 1.0, 1.1), (0.3, 1.0, 1.1)], 0.04, "plates", bevel=0.008)
    p.slab([(0.4, -0.45, 1.115), (0.85, -0.45, 1.115), (0.85, 0.45, 1.115), (0.4, 0.45, 1.115)], 0.015, "accent", bevel=0.004)
    p.box((0.62, 0.72, 1.2), (0.3, 0.2, 0.16), "plates", bevel=0.01)
    p.box((0.78, 0.72, 1.2), (0.02, 0.16, 0.08), "glass", "s")
    # A grab rail across the open back at hip height, two folding seats at the front for the commander and the layer.
    p.span((-1.15, -0.96, 0.62), (-1.15, 0.96, 0.62), 0.03, "iron", "s")
    for s in (-1, 1):
        seat = Vector((0.3, s * 0.6, 0.48))
        p.box(seat, (0.32, 0.3, 0.05), "wood", "s")
        p.span((seat.x, seat.y, 0.12), (seat.x, seat.y, seat.z - 0.03), 0.04, "iron", "s")
    return p


# ---- Gun --------------------------------------------------------------------------------------------------------
def build_gun(burnt=False):
    """The pit's howitzer: its trunnion at the origin, the bore along +X."""
    p = Piece("howitzer_tank_" + ("wreck_gun" if burnt else "gun"), burnt=burnt)
    p.cyl((0, 0, 0), "y", 0.09, 1.5, "iron", "s", seg=12)                                             # trunnions
    p.box((-0.55, 0, 0.0), (0.8, 0.42, 0.42), "iron", bevel=0.012)                                     # the breech block
    p.cyl((-0.98, 0.0, 0.0), "x", 0.09, 0.06, "iron", "s", seg=12)
    p.span((-0.95, 0.12, 0.12), (-1.1, 0.22, -0.08), 0.025, "iron", "d")                              # the breech lever
    p.box((0.4, 0, -0.04), (1.6, 0.32, 0.3), "iron", bevel=0.01)                                       # the cradle
    for y in (-0.13, 0.13):
        p.cyl((0.75, y, 0.21), "x", 0.07, 1.9, "iron", "s", seg=10)                                    # recoil cylinders
        p.cyl((1.72, y, 0.21), "x", 0.045, 0.1, "iron", "d", seg=8)
    p.box((0.42, 0, 0.0), (0.1, 1.1, 0.86), "iron", bevel=0.015)                                       # the mantlet
    for s in (-1, 1):
        for z in (-0.3, 0.0, 0.3):
            p.bolt((0.475, s * 0.44, z), (1, 0, 0), "iron", 0.04)
    p.cyl((0.95, 0, 0), "x", 0.145, 0.9, "iron")                                                       # the jacket
    p.cyl((2.75, 0, 0), "x", 0.105, 3.5, "iron")                                                        # the barrel, into the brake
    for x in (1.5, 2.7, 3.7):
        p.cyl((x, 0, 0), "x", 0.128, 0.07, "iron", "s", seg=16)                                        # rings
    p.box((4.43, 0, 0), (0.4, 0.3, 0.27), "iron", bevel=0.01)                                           # the muzzle brake
    for s in (-1, 1):
        for x in (4.33, 4.5):
            p.box((x, s * 0.151, 0), (0.07, 0.004, 0.17), "dark", "d")
    p.cyl((4.632, 0, 0), "x", 0.085, 0.006, "dark", seg=12)                                            # the bore
    return p


PIVOTS = {"turret": TURRET_AT, "gun": TURRET_AT + GUN_AT}


# ---- Build ------------------------------------------------------------------------------------------------------
def build():
    common.reset_scene()
    tris = {}
    hull, loop, step = build_hull()
    tris["howitzer_tank_hull"] = vk.make_model(hull.finish(), "howitzer_tank_hull", 211, 0.0, BUDGETS["howitzer_tank_hull"][1], BUDGETS["howitzer_tank_hull"])
    vk.write_body("howitzer_tank_hull", 1.6, 3.7, NUMBER)
    damaged, _, _ = build_hull("damaged")
    tris["howitzer_tank_hull_damaged"] = vk.make_model(damaged.finish(), "howitzer_tank_hull_damaged", 218, 0.0, BUDGETS["howitzer_tank_hull_damaged"][1], BUDGETS["howitzer_tank_hull_damaged"], soot=SOOT)
    vk.write_body("howitzer_tank_hull_damaged", 1.6, 3.7, NUMBER)
    tris["howitzer_tank_turret"] = vk.make_model(build_turret().finish(), "howitzer_tank_turret", 225, TURRET_AT.z, BUDGETS["howitzer_tank_turret"][1], BUDGETS["howitzer_tank_turret"])
    vk.write_body("howitzer_tank_turret", 1.3, 1.6)
    tris["howitzer_tank_gun"] = vk.make_model(build_gun().finish(), "howitzer_tank_gun", 232, TURRET_AT.z + GUN_AT.z, BUDGETS["howitzer_tank_gun"][1], BUDGETS["howitzer_tank_gun"], tex=512)
    vk.write_body("howitzer_tank_gun", 0.5, 4.8, painted=False)
    # The wreck: one burnt file, the turret slewed, the gun down on the deck, a little lower on broken tracks.
    w_hull, _, _ = build_hull("wreck")
    slew = rz(-38)
    turret = vk.place(build_turret("wreck").finish(), Matrix.Translation(TURRET_AT) @ slew)
    gun = vk.place(build_gun(True).finish(), Matrix.Translation(TURRET_AT) @ slew @ Matrix.Translation(GUN_AT) @ ry(9))
    wreck = vk.join([w_hull.finish(), turret, gun], "howitzer_tank_wreck")
    vk.shift(wreck, (0, 0, -0.07))
    tris["howitzer_tank_wreck"] = vk.make_model(wreck, "howitzer_tank_wreck", 239, 0.0, BUDGETS["howitzer_tank_wreck"][1], BUDGETS["howitzer_tank_wreck"])
    vk.write_body("howitzer_tank_wreck", 2.4, 4.0, painted=False)
    spec(loop, step, tris)
    whole = [sum(tris[n][i] for n in ("howitzer_tank_hull", "howitzer_tank_turret", "howitzer_tank_gun")) for i in (0, 1)]
    print(f"the whole howitzer tank: {whole[0]} triangles at LOD0, {whole[1]} at LOD1 (the Ox's budget 40000 / 12000)")
    if whole[0] > 40000 or whole[1] > 12000:
        raise ValueError("the whole howitzer tank is over the Ox's budget")
    common.save_work("howitzer_tank")


def spec(loop, step, tris):
    bottom = sorted(x for (x, z), _ in loop if z < 0.05)
    xs = np.linspace(bottom[0] + 0.1, bottom[-1] - 0.1, 7)
    seat_face = lambda y: [1.0, 0.0, 0.0]  # noqa: E731
    # v0.1.6 (crews): the crew's order (BattleSim.GunCrew.cs): commander, layer, loader, ammo carrier; at the floor + 0.45 (the game takes 0.45 off)
    seats = [{"at": game((-0.9, 0.55, 0.57)), "face": seat_face(0.55), "_": "the commander, standing at the open back on the left, watching where the shells fall (v0.1.6 crews: place 0 of the crew)"},
             {"at": game((0.3, 0.6, 0.57)), "face": seat_face(0.6), "_": "the layer, on the left folding seat under the sight hood"},
             {"at": game((-0.45, -0.45, 0.57)), "face": game((0.25, 0.45, 0.0)), "_": "the loader, standing right of the breech, turned to it"},
             {"at": game((-0.95, -0.55, 0.57)), "face": game((0.6, -0.4, 0.0)), "_": "the ammo carrier, at the back right, turned to the ready shells in the right wall"}]
    for s in seats:
        f = Vector(s["face"]).normalized()
        s["face"] = [round(f.x, 4), round(f.y, 4), round(f.z, 4)]
    common.write_json("howitzer_tank.vehicle.json", {
        "_": "The howitzer tank (v0.1.2 vehiclelook; tools/blender/build_howitzer_tank.py; GAME_BIBLE 8.13, 8.23). Three bodies like the Ox: the hull (origin on the ground under its middle), the turret riding it at turret_at (hull frame, game axes: X front, Y up, Z right) and the gun at gun_at in the turret's frame, pitching about its Z: down to gun_pitch.down degrees, up to gun_pitch.up. muzzle is in the gun's frame. The crew's four seats are in the TURRET's frame (seats_on): the turret is open at the back and they turn with it.",
        "kind": "tracked", "sink": 0.03,
        "pieces": {"Hull": "howitzer_tank_hull", "Turret": "howitzer_tank_turret", "Gun": "howitzer_tank_gun"},
        "turret": "Turret", "gun": "Gun",
        "turret_at": game(TURRET_AT), "gun_at": game(GUN_AT),
        "gun_pitch": {"down": DOWN, "up": UP},
        "muzzle": [MUZZLE_X, 0.0, 0.0],
        "seats": seats, "seats_on": "turret",
        "variants": {"repaired": "howitzer_tank_hull", "damaged": "howitzer_tank_hull_damaged", "wreck": "howitzer_tank_wreck",
                     "_": "The damaged hull (its turret and gun ride it) below war.json vehicleLooks.damagedBelow; a dead one is drawn as the wreck (one burnt file)."},
        "smoke": {"at": game((-2.9, 0.0, 1.7)), "_": "over the engine deck at the back"},
        "exhaust": [game((-3.66, 1.28, DECK + 0.32)), game((-3.66, -1.28, DECK + 0.32))], "exhaust_dir": [-0.3, 0.6, 0.0],
        "headlamps": [game((3.05, 1.36, 1.13)), game((3.05, -1.36, 1.13))],
        "contacts": [game((x, s * TRACK_Y, 0.0)) for s in (1, -1) for x in xs],
        "wheels": {}, "tracks": [], "track_y": TRACK_Y, "track_width": TRACK_W,
        "track_uv": vt.sidecar(step),
        "springs": {"bogies": ROAD, "track_y": TRACK_Y, "wheel_r": ROAD_R,
                    "travel": 0.15, "springHz": 1.5, "damping": 0.55, "pitchPerAccel": 0.024, "rollPerSide": 0.014, "jolt": 0.05,
                    "_": "Picture only: the road wheels' x along each track (m, hull frame) on their own springs: travel (m), frequency (Hz), damping (share of critical), the hull's nose-up per m/s2 of braking and lean per m/s2 sideways (radians), the jolt (m/s) off a lip."},
        "size": {"long": 7.2, "wide": 3.4, "high": 2.6, "gun_out": round(TURRET_AT.x + GUN_AT.x + MUZZLE_X - HALF_L, 3)},
        "paint": {"zones": "machine", "front plate and roof plate": "accent (blue): orange in the default scheme", "number plate on the nose": "panel (green)",
                  "skirts": "coat (red)", "turret's side stripe, back plate's stripe": "band (alpha)", "everything else painted": "plates", "gun": "iron, unpainted", "wreck": "no paint at all"},
        "triangles": {k: list(v) for k, v in tris.items()},
        "collision": [
            {"node": "Hull", "centre": game((0.0, 0.0, 0.88)), "half": [3.5, 0.47, 1.7], "rotation": [0, 0, 0, 1]},
            {"node": "Turret", "centre": game((TURRET_AT.x, 0.0, DECK + 0.6)), "half": [1.15, 0.6, 1.02], "rotation": [0, 0, 0, 1]},
            {"node": "Gun", "centre": game((TURRET_AT.x + GUN_AT.x + 2.3, 0.0, DECK + GUN_AT.z)), "half": [2.4, 0.15, 0.15], "rotation": [0, 0, 0, 1]},
        ],
    })


if __name__ == "__main__":
    mode = (common.script_args() or ["build"])[0]
    {"build": build}[mode]()
    print("build_howitzer_tank done:", mode)
