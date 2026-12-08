"""The Mule (our army truck) and the Sower (our rocket truck on the same chassis), Build 5 items 7 and 20. Our own
designs, built in code (plans: build5-prep/W-truck.md sections 3-6 as corrected by check5-W, Z5 item 20 section 3
with the rack over the cab, EXEC5 Q5/Q6, the owner's answers in build5-notes).

Replaced, and why: the old build_truck.py built WinterLine's 1944 truck, a copy of a real US 6x6 (GMC CCKW-353), which
cannot ship as ours. The new geometry is the Mule of VEHICLES.md: high blunt nose with no grille, six disc wheels,
half-doors, a coal-gas drum behind the cab, an orange plate on the cab roof, black bolted plates. Its states are
whole files (truck, truck_damaged, truck_wreck) rather than swapped parts: crowd bodies draw one mesh, and hidden parts
would cost their triangles on every one of up to 80 trucks.

Run headless, one job at a time, through the cutoff (Cycles on the processor), with the art worktree as the output
(DIRTSIDE_ASSETS_ROOT=E:/Dirtside-data/wt/b5-vehicle-models-art in the environment):
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_truck.py -- build truck
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_truck.py -- build sower
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_truck.py -- render 1 truck
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_truck.py -- render 1 sower

build truck: truck.glb, truck_damaged.glb, truck_wreck.glb (each LOD0 + LOD1, marker nodes Cab, Hood, Bed, Canvas,
             Tailgate, Wheel_L1..3, Wheel_R1..3 under LOD0), their body.json, truck.vehicle.json (variants and their
             health bands' data keys, wheels, 11 bench seats, driver and mate, the bed, exits, smoke, paint channels),
             textures in assets/textures/models/<file>/body/.
build sower: sower_hull, sower_hull_damaged, sower_wreck, and the pieces sower_mount (turns), sower_rack (pitches),
             sower_legs (fold), sower_rocket (one rocket, drawn once per loaded slot), sower.vehicle.json.
render <round> <truck|sower>: the exported files coloured as crowd.frag reads them, into
             E:/Dirtside-data/build5-prep/truck-renders/<truck|sower>_r<round>_*.png (never overwritten).

The truck, to scale (owner: 7.2 x 3.05 m): 7.2 long, 2.5 wide, 2.63 to the cab roof, 3.05 over the tarp. Six singles,
tyre radius 0.55, axles at +2.35, -1.25, -2.65, track 2.0. Cab X +0.85..+2.25, floor 1.15. Bed inside 3.8 x 2.3, floor
1.40. Two benches, seat 0.45 over the floor, pitch 0.6: left 6, right 5 (stops short of the tailgate to climb in);
the sergeant last on the right by the back. Five bows to 1.65 over the floor. The tarp is cloth in the scheme's COAT
(mask red, cloth roughness, woven normal map), sides down, front closed, the back flap rolled up and tied: men are
seen through the open back. No cut-away.
States: repaired; damaged (right fender and door bent, holes through cab and bed side, a windscreen shutter hanging,
the front right tyre flat, the tarp torn with a hanging flap, soot on the right); wreck (burnt black and rust, no
glass, doors off, one bow gone and the rest bent, rags of tarp, benches charred, tyres burnt to the rims so it sits
0.23 m lower). Trucks never mend themselves; the picture picks the file by health (data: war.json vehicleLooks).

The Sower: the same chassis, cab and nose; low bed sides, no bows. A rack of 16 rockets in two decks of eight open
troughs, the upper deck's sheet shielding the lower, sits on a turntable mount on the bed behind the cab and points
FORWARD OVER THE CAB, raised by screw jacks (0 to 50 degrees; travel 6). The truck faces the target to fire; the
back-blast goes out behind over the bed, onto an iron blast floor. A slatted iron blast shield over the cab roof and a
plate behind it protect the cab. Two stabiliser legs fold down at the back. The band round the rack's mouth is the
scheme's BAND (mask alpha), never fixed orange. Rockets: dark, stubby, ring-finned, a fat nose.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402
import vehicle_kit as vk  # noqa: E402
from vehicle_kit import Piece, game  # noqa: E402

RENDERS = os.path.join(vk.PREP, "truck-renders")

# ---- Dimensions (Blender metres) --------------------------------------------------------------------------------
WHEEL_R, RIM_R, TYRE_IN, TYRE_W = 0.55, 0.32, 0.36, 0.36
AXLES = (2.35, -1.25, -2.65)
TRACK_Y = 1.0
WRECK_DROP = WHEEL_R - RIM_R           # tyres burnt to the rims: everything else sits this much lower
CAB_X0, CAB_X1, CAB_Y, CAB_FLOOR, CAB_ROOF = 0.85, 2.25, 1.15, 1.15, 2.55
NOSE_X1, NOSE_Y = 3.5, 0.8
BED_X0, BED_X1, BED_Y, BED_FLOOR = -3.55, 0.25, 1.22, 1.40
SIDE_TOP = 1.95
BOWS_X = (0.18, -0.75, -1.70, -2.65, -3.50)
BOW_SIDE, BOW_TOP = 2.85, 3.05        # straight sides to 1.45 over the floor, a low arch to 1.65 (3.05 overall)
SEAT_Z = BED_FLOOR + 0.45
SEAT_PITCH = 0.6
LEFT_SEATS = [-0.05 - SEAT_PITCH * k for k in range(6)]
RIGHT_SEATS = [-0.05 - SEAT_PITCH * k for k in range(5)]
BENCH_Y = 0.95
BUDGET = (22000, 6000)
WRECK_BUDGET = (16000, 5000)
# The Sower
MOUNT_AT = Vector((-1.85, 0.0, BED_FLOOR))          # the turntable's centre on the bed (hull frame)
GUN_AT = Vector((-0.55, 0.0, 1.15))                 # the rack's trunnion in the mount's frame
RACK_X0, RACK_X1 = -0.25, 2.35
DECKS = (0.085, 0.375)                              # floor of each deck in the rack's frame
TROUGH_R = 0.10
ROCKET_R, ROCKET_LEN = 0.075, 1.85
ROCKET_TAIL_X = 0.30
RACK_REST, RACK_UP = 6.0, 50.0
LEGS_AT = Vector((-3.30, 0.0, 0.95))
LEG_Y, LEG_LONG = 0.68, 0.92
LEGS_UP = 88.0


def rz(deg):
    return Matrix.Rotation(math.radians(deg), 3, "Z")


def ry(deg):
    return Matrix.Rotation(math.radians(deg), 3, "Y")


def rx(deg):
    return Matrix.Rotation(math.radians(deg), 3, "X")


def about(p, pivot, m):
    return Vector(pivot) + m @ (Vector(p) - Vector(pivot))


class State:
    def __init__(self, name):
        self.name = name
        self.damaged = name == "damaged"
        self.wreck = name == "wreck"


# ---- Shared chassis ---------------------------------------------------------------------------------------------
def wheels(st, seed=3):
    """Six disc wheels on their own piece (a wreck's are rims on the ground, so they are not lowered)."""
    w = Piece("wheels", burnt=st.wreck)
    rng = random.Random(seed)
    for i, x in enumerate(AXLES):
        for s in (1, -1):
            y = s * TRACK_Y
            out = s * (TYRE_W / 2 + 0.005)
            if st.wreck:   # the tyre burnt away: a rim, its bead and a few wires
                c = Vector((x, y, RIM_R))
                w.ring(c, "y", RIM_R, RIM_R - 0.05, TYRE_W * 0.8, "iron", "s", seg=18)
                w.cyl(c, "y", RIM_R - 0.05, 0.06, "plates", "s", seg=14)
                w.cyl(c + Vector((0, out * 0.4, 0)), "y", 0.12, 0.16, "iron", "s", seg=10)
                for k in range(3):
                    a = rng.uniform(0, 2 * math.pi)
                    p = c + Vector((math.cos(a) * RIM_R, 0, math.sin(a) * RIM_R))
                    w.span(p, p + Vector((rng.uniform(-.15, .15), s * 0.05, rng.uniform(-.1, .1))), 0.012, "iron", "d")
                continue
            flat = st.damaged and i == 0 and s == -1
            cz = WHEEL_R - (0.09 if flat else 0.0)
            c = Vector((x, y, cz))
            w.ring(c, "y", WHEEL_R, TYRE_IN, TYRE_W, "rubber", "s", seg=22, flat_below=0.04 if flat else None)
            for k in range(22):     # tread lugs across the tyre (left out at LOD1)
                a = 2 * math.pi * (k + 0.5) / 22
                n = Vector((math.cos(a), 0, math.sin(a)))
                p = c + n * (WHEEL_R + 0.012)
                if flat and p.z < 0.06:
                    continue
                m = Matrix((Vector((-n.z, 0, n.x)), Vector((0, 1, 0)), n)).transposed()
                w.box(p, (0.07, TYRE_W * 0.9, 0.025), "rubber", "d", m)
            w.cyl(c + Vector((0, s * 0.02, 0)), "y", TYRE_IN, 0.10, "plates", "s", seg=18)    # the disc
            w.cyl(c + Vector((0, out * 0.55, 0)), "y", 0.14, 0.12, "iron", "s", seg=12)     # hub
            for k in range(8):
                a = 2 * math.pi * k / 8
                w.bolt(c + Vector((math.cos(a) * 0.22, out * 0.45, math.sin(a) * 0.22)), (0, s, 0), "iron", 0.04)
    return w


def wheel_piece(flat=False):
    """v0.1.2 (vehiclelook, plan B12 2.8): one left wheel as its own model, its hub at the origin and its axle along Y, so the
    game draws it at each wheel's place and spins and steers it (a right wheel is the same model turned half round).
    flat: the damaged front right's flat tyre (it rides 0.09 lower and doesn't roll its flat spot round)."""
    w = Piece("truck_wheel_flat" if flat else "truck_wheel")
    s = 1
    out = s * (TYRE_W / 2 + 0.005)
    cz = WHEEL_R - (0.09 if flat else 0.0)
    c = Vector((0, 0, 0))
    floor = 0.04 - cz   # the ground under the hub
    w.ring(c, "y", WHEEL_R, TYRE_IN, TYRE_W, "rubber", "s", seg=22, flat_below=floor if flat else None)
    for k in range(22):     # tread lugs across the tyre (left out at LOD1)
        a = 2 * math.pi * (k + 0.5) / 22
        n = Vector((math.cos(a), 0, math.sin(a)))
        p = c + n * (WHEEL_R + 0.012)
        if flat and p.z < floor + 0.02:
            continue
        m = Matrix((Vector((-n.z, 0, n.x)), Vector((0, 1, 0)), n)).transposed()
        w.box(p, (0.07, TYRE_W * 0.9, 0.025), "rubber", "d", m)
    w.cyl(c + Vector((0, s * 0.02, 0)), "y", TYRE_IN, 0.10, "iron", "s", seg=18)    # the disc
    w.cyl(c + Vector((0, out * 0.55, 0)), "y", 0.14, 0.12, "iron", "s", seg=12)     # hub
    for k in range(8):
        a = 2 * math.pi * k / 8
        w.bolt(c + Vector((math.cos(a) * 0.22, out * 0.45, math.sin(a) * 0.22)), (0, s, 0), "iron", 0.04)
    w.box(c + Vector((0.27, out * 0.42, 0)), (0.08, 0.02, 0.05), "pale", "d")      # a pale mark on the rim, so the turning reads
    return w


def door(p, s, st):
    """A half-door (lower half only; the cab is open above), hinged at the front post."""
    if st.wreck:
        return
    hinge = Vector((2.10, s * (CAB_Y - 0.02), 0))
    ang = 28.0 if (st.damaged and s < 0) else 0.0
    m = rz(ang)
    corners = [Vector((1.0, s * (CAB_Y - 0.02), 1.85)), Vector((2.10, s * (CAB_Y - 0.02), 1.85)),
               Vector((2.10, s * (CAB_Y - 0.02), 1.20)), Vector((1.0, s * (CAB_Y - 0.02), 1.20))]
    if st.damaged and s < 0:
        corners[0] += Vector((0, 0.06, -0.08))   # the bent corner
    top = [about(c, hinge, m) for c in corners]
    p.slab(top, 0.04, "plates", up=(0, s, 0))
    n = m @ Vector((0, s, 0))
    for z in (1.30, 1.75):
        p.hinge(about((2.08, s * (CAB_Y + 0.01), z), hinge, m), "z", 0.12)
    p.line(about((1.05, s * (CAB_Y + 0.005), 1.52), hinge, m), about((2.05, s * (CAB_Y + 0.005), 1.52), hinge, m), n)
    p.box(about((1.12, s * (CAB_Y + 0.03), 1.62), hinge, m), (0.14, 0.03, 0.04), "iron", "d", m)   # handle


def cab(p, st, sower=False):
    rng = random.Random(7)
    p.box(((CAB_X0 + CAB_X1) / 2, 0, CAB_FLOOR + 0.02), (CAB_X1 - CAB_X0, 2 * CAB_Y, 0.05), "plates")
    p.box((CAB_X1 - 0.03, 0, 1.55), (0.06, 2 * CAB_Y, 0.8), "plates", bevel=0.01)
    p.box((CAB_X1 - 0.03, 0, 2.45), (0.06, 2 * CAB_Y, 0.2), "plates", bevel=0.01)
    for yc, wd in ((-1.05, 0.2), (0.0, 0.24), (1.05, 0.2)):
        p.box((CAB_X1 - 0.03, yc, 2.15), (0.06, wd, 0.4), "plates")
    if not st.wreck:
        for s in (1, -1):
            p.box((CAB_X1 - 0.05, s * 0.535, 2.15), (0.01, 0.83, 0.4), "glass")
    # iron shutters over the two small panes, hinged at the top, propped forward (the Sower's are shut for firing)
    for s in (1, -1):
        if st.wreck and s < 0:
            continue
        hinge = Vector((CAB_X1 + 0.01, s * 0.535, 2.37))
        if sower and not (st.damaged and s < 0):
            m = ry(0.0)
        elif st.damaged and s < 0:
            m = rx(14) @ ry(-4)     # hanging by one hinge
        elif st.wreck:
            m = rx(-20) @ ry(-10)
        else:
            m = ry(-35)
        c = about(hinge + Vector((0.02, 0, -0.23)), hinge, m)
        p.box(c, (0.035, 0.86, 0.46), "plates", rot=m, cut=True)
        p.hinge(hinge + Vector((0.0, -0.3, 0.0)), "y", 0.16)
        p.hinge(hinge + Vector((0.0, 0.3, 0.0)), "y", 0.16)
        for dy in (-0.35, 0.35):
            p.bolt(about(hinge + Vector((0.04, dy, -0.38)), hinge, m), m @ Vector((1, 0, 0)))
    p.box((CAB_X0 + 0.03, 0, 1.85), (0.06, 2 * CAB_Y, 1.4), "plates", bevel=0.01)
    p.box((CAB_X0 - 0.005, 0.0, 2.25), (0.01, 0.5, 0.12), "dark")      # back slit
    for s in (1, -1):
        p.box((CAB_X0 + 0.07, s * (CAB_Y - 0.03), 1.85), (0.14, 0.06, 1.4), "plates")
        p.box((CAB_X1 - 0.08, s * (CAB_Y - 0.03), 1.85), (0.14, 0.06, 1.4), "plates")
        p.box(((CAB_X0 + CAB_X1) / 2, s * (CAB_Y - 0.03), 2.50), (CAB_X1 - CAB_X0, 0.06, 0.1), "plates")
        door(p, s, st)
        p.box((1.55, s * 1.27, 0.95), (0.6, 0.25, 0.04), "iron", "s")    # step
        p.span((1.3, s * 1.2, 0.95), (1.3, s * 1.0, 1.15), 0.04, "iron", "d")
        p.span((1.8, s * 1.2, 0.95), (1.8, s * 1.0, 1.15), 0.04, "iron", "d")
    p.box((1.575, 0, CAB_ROOF + 0.04), (1.65, 2.5, 0.08), "plates", bevel=0.012, cut=True)
    if not sower:
        p.box((1.55, 0, CAB_ROOF + 0.095), (1.0, 0.8, 0.03), "accent", bevel=0.006)    # the orange roof plate
    for x in (0.85, 1.55, 2.25):
        for s in (1, -1):
            p.bolt((x, s * 1.15, CAB_ROOF + 0.085), (0, 0, 1))
    for s in (1, -1):   # inside: two seats, a wheel
        if st.wreck:
            p.span((1.15, s * 0.5, 1.2), (1.35, s * 0.5, 1.42), 0.04, "iron", "s")
            continue
        p.box((1.25, s * 0.5, 1.45), (0.45, 0.5, 0.12), "sack", "s", bevel=0.02)
        p.box((1.02, s * 0.5, 1.75), (0.08, 0.5, 0.5), "sack", "s")
        p.span((1.25, s * 0.5, 1.2), (1.25, s * 0.5, 1.39), 0.06, "iron", "s")
    if not st.wreck:
        p.ring((1.85, 0.5, 1.85), Vector((0.45, 0, 1)), 0.2, 0.17, 0.03, "iron", "s", seg=14)
    p.span((2.15, 0.5, 1.4), (1.88, 0.5, 1.82), 0.04, "iron", "s")
    if st.damaged or st.wreck:      # holes through the cab
        for i, (x, z) in enumerate(((1.35, 1.50), (1.70, 1.62), (0.95, 2.05))):
            p.hole((x, -(CAB_Y + 0.001), z), (0, -1, 0), 0.07 + 0.02 * rng.random(), i)
        p.hole((CAB_X1 + 0.001, 0.7, 1.45), (1, 0, 0), 0.08, 9)


def nose(p, st):
    prof = [(CAB_X1, 0.95), (NOSE_X1, 0.95), (NOSE_X1, 1.70), (CAB_X1, 1.75)]
    p.side_prism(prof, -NOSE_Y, NOSE_Y, "plates", bevel=0.015)
    p.box((NOSE_X1 + 0.03, 0, 1.29), (0.06, 1.72, 0.88), "plates", bevel=0.01, cut=True)       # the flat front plate
    p.box((NOSE_X1 + 0.065, 0, 1.03), (0.02, 1.0, 0.12), "dark")                                # one low air slot
    if not st.wreck:
        p.box((NOSE_X1 + 0.065, 0, 1.45), (0.015, 0.6, 0.24), "panel")                           # the white number plate
    for z in (0.88, 1.69):
        for y in [-0.78 + 0.26 * k for k in range(7)]:
            p.bolt((NOSE_X1 + 0.06, y, z), (1, 0, 0))
    for s in (1, -1):
        for k in range(4):
            x = 2.65 + 0.18 * k
            p.line((x, s * (NOSE_Y + 0.001), 1.28), (x, s * (NOSE_Y + 0.001), 1.55), (0, s, 0), 0.03)
        p.cyl((NOSE_X1 + 0.02, s * 0.66, 1.56), "x", 0.09, 0.12, "iron", "s", seg=12)            # lamps
        if not st.wreck:
            p.cyl((NOSE_X1 + 0.085, s * 0.66, 1.56), "x", 0.07, 0.02, "pale", "s", seg=12)
        p.box((NOSE_X1 + 0.22, s * 0.55, 0.72), (0.12, 0.06, 0.12), "iron", "s")               # tow hooks
    p.line((CAB_X1 + 0.05, 0, 1.752), (NOSE_X1 - 0.05, 0, 1.702), (0, 0, 1), 0.02)
    p.box((NOSE_X1 + 0.12, 0, 0.72), (0.12, 2.3, 0.16), "iron", "s", bevel=0.01)                # bumper
    p.box((2.9, 0, 0.8), (1.1, 1.2, 0.3), "iron", "s")                                          # sump
    for s in (1, -1):   # front fenders
        top = [Vector((1.85, s * 0.82, 1.24)), Vector((3.15, s * 0.82, 1.02)), Vector((3.15, s * 1.24, 1.02)), Vector((1.85, s * 1.24, 1.24))]
        apron = [Vector((3.15, s * 0.82, 1.02)), Vector((3.15, s * 1.24, 1.02)), Vector((3.15, s * 1.24, 0.80)), Vector((3.15, s * 0.82, 0.80))]
        if (st.damaged and s < 0) or st.wreck:
            piv = Vector((1.85, s * 0.82, 1.24))
            m = rx(22) @ rz(-6) if s < 0 else rx(8) @ rz(-3)
            top = [about(c, piv, m) for c in top]
            apron = [about(c, piv, m) for c in apron]
            top[2] += Vector((0, 0, -0.07))
        p.slab(top, 0.035, "plates")
        p.slab(apron, 0.035, "plates", up=(1, 0, 0))
        for t in (0.2, 0.5, 0.8):
            p.bolt(top[0].lerp(top[3], 0.5).lerp(top[1].lerp(top[2], 0.5), t) + Vector((0, 0, 0.01)), (0, 0, 1))


def frame_and_tanks(p, st):
    for s in (1, -1):
        p.box((0.0, s * 0.5, 0.85), (6.8, 0.1, 0.26), "iron", "s")
        p.box((-3.2, s * 1.0, 0.5), (0.02, 0.4, 0.5), "rubber", "s")                           # mudflaps
        p.cyl((-3.58, s * 1.0, 1.25), "x", 0.05, 0.05, "pale" if not st.wreck else "dark", "s", seg=8)   # tail lamps
    for x in AXLES:
        p.cyl((x, 0, WHEEL_R if not st.wreck else RIM_R + WRECK_DROP), "y", 0.08, 2 * TRACK_Y - 0.2, "iron", "s", seg=10)
    p.cyl((1.4, -0.95, 0.85), "x", 0.2, 0.9, "iron", "s", seg=14)                               # fuel tank
    p.cyl((0.95, -1.24, 1.95), "z", 0.06, 1.8, "iron", "s", seg=10)                             # exhaust stack
    p.cyl((0.95, -1.24, 2.88), "z", 0.075, 0.06, "dark", "s", seg=10)
    # the coal-gas drum behind the cab (left), its pipe forward to the engine, two sacks on the right
    p.cyl((0.55, 0.72, 1.62), "z", 0.27, 1.25, "iron", "s", seg=18)
    p.cyl((0.55, 0.72, 2.27), "z", 0.2, 0.05, "plates", "s", seg=14)
    p.tube([(0.55, 0.72, 2.2), (0.55, 0.95, 2.35), (0.82, 1.18, 2.35), (2.2, 1.18, 2.35), (2.35, 0.85, 1.65)], 0.045, "iron", "s")
    for k in range(3):
        p.box((0.55, 0.72 + 0.28, 1.15 + 0.4 * k), (0.06, 0.03, 0.03), "iron", "d")
    if not st.wreck:
        for k, (y, z) in enumerate(((-0.55, 1.18), (-0.62, 1.43))):
            p.box((0.55, y, z), (0.45, 0.62, 0.24), "sack", "s", rot=rz(8 * k - 4), bevel=0.04)


def bed(p, st, side_slats, rng):
    xc, xl = (BED_X0 + BED_X1) / 2, BED_X1 - BED_X0
    p.box((xc, 0, BED_FLOOR - 0.04), (xl, 2 * BED_Y, 0.08), "plates", cut=True)
    for s in (1, -1):
        p.box((xc, s * 0.5, 1.17), (xl, 0.12, 0.3), "iron", "s")
    for k in range(6):
        p.box((BED_X0 + 0.2 + 0.68 * k, 0, 1.26), (0.1, 2.3, 0.12), "iron", "s")
    p.box((BED_X1 - 0.03, 0, 1.80), (0.06, 2 * BED_Y, 0.80), "plates", bevel=0.008)               # headboard
    zs = [1.49, 1.69, 1.88][:side_slats]
    for s in (1, -1):
        for zc in zs:
            if st.wreck and rng.random() < 0.3:   # a slat burnt through: two charred stubs
                p.box((BED_X1 - 0.5, s * (BED_Y - 0.025), zc), (1.0, 0.05, 0.13), "plates")
                p.box((BED_X0 + 0.6, s * (BED_Y - 0.025), zc - 0.03), (1.2, 0.05, 0.11), "plates")
                continue
            p.box((xc, s * (BED_Y - 0.025), zc), (xl, 0.05, 0.13), "plates", cut=True)
        top = zs[-1] + 0.07
        for x in BOWS_X:
            p.box((x, s * (BED_Y + 0.02), (BED_FLOOR + top) / 2), (0.07, 0.04, top - BED_FLOOR + 0.05), "iron", "s")
        for k in range(8):
            p.box((BED_X0 + 0.25 + 0.47 * k, s * (BED_Y + 0.02), BED_FLOOR + 0.07), (0.05, 0.04, 0.05), "iron", "d")   # rope hooks
    for j, zc in enumerate(zs):     # the tailgate (up), one slat the band
        zone = "band" if j == len(zs) // 2 else "plates"
        p.box((BED_X0 - 0.025, 0, zc), (0.05, 2 * BED_Y, 0.13), zone, cut=zone == "plates")
    for y in (-0.9, 0.9):
        p.hinge((BED_X0 - 0.04, y, BED_FLOOR + 0.02), "y", 0.18)
    top = zs[-1] + 0.07
    for s in (1, -1):
        p.tube([(BED_X0 - 0.03, s * 1.15, top - 0.02), (BED_X0 + 0.05, s * 1.2, top - 0.2), (BED_X0 + 0.15, s * 1.25, top - 0.05)], 0.012, "iron", "d", seg=4)
    p.tube([(BED_X0 - 0.06, -0.4, top), (BED_X0 - 0.12, -0.4, top + 0.06), (BED_X0 - 0.12, 0.4, top + 0.06), (BED_X0 - 0.06, 0.4, top)], 0.018, "iron", "s")   # grab handle
    p.box((BED_X0 - 0.17, 0, 0.95), (0.25, 0.6, 0.04), "iron", "s")                         # step
    for y in (-0.25, 0.25):
        p.span((BED_X0 - 0.17, y, 0.95), (BED_X0 - 0.05, y, 1.3), 0.03, "iron", "d")
    if st.damaged or st.wreck:
        for i, (x, z) in enumerate(((-1.3, 1.70), (-2.1, 1.52), (-0.6, zs[-1]))):
            p.hole((x, -(BED_Y + 0.001), z), (0, -1, 0), 0.08, 20 + i)


# ---- The troop truck --------------------------------------------------------------------------------------------
def arch_z(y, side=BOW_SIDE, top=BOW_TOP, half=1.18):
    return side + (top - side) * (1 - min(1.0, (y / half) ** 2))


def benches(p, st):
    for s, x_end in ((1, -3.45), (-1, -2.85)):
        x0, x1 = 0.20, x_end
        if st.wreck and s > 0:
            x1 = -1.9           # the back half burnt away
        parts = [(x0, x1, 0.0)]
        if st.wreck and s < 0:  # broken in the middle, the back half sagging
            parts = [(x0, -1.25, 0.0), (-1.35, x1, -12.0)]
        for a, b, tilt in parts:
            m = ry(tilt)
            c = Vector(((a + b) / 2, s * BENCH_Y, SEAT_Z - 0.025))
            piv = Vector((a, s * BENCH_Y, SEAT_Z))
            p.box(about(c, piv, m), (abs(a - b), 0.40, 0.05), "wood", rot=m)
        for x in [x for x in (0.05, -1.2, -2.4, -3.3) if x >= x1 - 0.05]:
            p.span((x, s * BENCH_Y, BED_FLOOR), (x, s * BENCH_Y, SEAT_Z - 0.05), 0.05, "iron", "s")
        if not st.wreck:
            p.box(((x0 + x1) / 2, s * 1.16, SEAT_Z + 0.32), (abs(x0 - x1), 0.04, 0.12), "wood")   # backrest slat


def bows(p, st, rng):
    for i, x in enumerate(BOWS_X):
        if st.wreck and i == 2:
            continue            # one bow gone
        pts = [(x, 1.18, SIDE_TOP - 0.02), (x, 1.18, BOW_SIDE)]
        pts += [(x, y, arch_z(y)) for y in [1.18 - 2.36 * k / 10 for k in range(1, 10)]]
        pts += [(x, -1.18, BOW_SIDE), (x, -1.18, SIDE_TOP - 0.02)]
        if st.wreck:            # bent in the heat: the top sags to one side
            bend = rng.uniform(0.15, 0.45)
            lean = rng.uniform(-0.12, 0.12)
            pts = [(px + lean * max(0, pz - 2.2), py, pz - (bend * max(0.0, 1 - abs(py + 0.4) / 1.4) if pz > 2.4 else 0.0)) for px, py, pz in pts]
        p.tube(pts, 0.025, "iron", "s", seg=6)


def tarp_profile():
    """Points across the tarp, from the left hem up, over the arch, down to the right hem (y, z)."""
    half = BED_Y + 0.025
    side = [(half, 1.86 + (BOW_SIDE + 0.03 - 1.86) * k / 5) for k in range(6)]
    arch = [(half - 2 * half * k / 14, arch_z(half - 2 * half * k / 14, BOW_SIDE + 0.03, BOW_TOP + 0.03, half)) for k in range(1, 14)]
    return side + arch + [(-y, z) for y, z in reversed(side)]


def tarp(p, st):
    """The cloth over the bows: sides down and tied, front closed, the back flap rolled up. Sags between bows."""
    prof = tarp_profile()
    x_front, x_back = BED_X1 + 0.02, BED_X0 + 0.02
    rows = 26
    xs = [x_front + (x_back - x_front) * i / (rows - 1) for i in range(rows)]
    stops = sorted([x_front] + list(BOWS_X) + [x_back], reverse=True)

    def sag(x):
        for a, b in zip(stops, stops[1:]):
            if b <= x <= a and a - b > 1e-6:
                return math.sin(math.pi * (a - x) / (a - b))
        return 0.0
    grid = []
    for x in xs:
        s = sag(x)
        row = []
        for y, z in prof:
            roof = z > BOW_SIDE + 0.02
            yy = y - (math.copysign(0.035 * s * min(1.0, (z - 1.86) / 0.6), y) if not roof else 0.0)
            zz = z - (0.05 * s if roof else 0.0)
            row.append((x, yy, zz))
        grid.append(row)
    keep = None
    if st.damaged:
        holes = {(i, j) for i in range(9, 12) for j in range(16, 19)} | {(i, j) for i in range(17, 19) for j in range(2, 4)}
        keep = lambda i, j: (i, j) not in holes   # noqa: E731
        a, b = grid[9][16], grid[12][16]           # a flap hanging out of the right roof hole
        flap = []
        for k in range(4):
            t = k / 3
            flap.append([(a[0] + (b[0] - a[0]) * u / 3, a[1] - 0.05 - 0.25 * t, a[2] - 0.05 - 0.55 * t - 0.05 * math.sin(u)) for u in range(4)])
        p.sheet(flap, 0.012, "tarp")
    p.sheet(grid, 0.015, "tarp", keep)
    front = [(y, z) for y, z in prof if z > 2.21]      # the front closed: one panel from the headboard up
    front = [(front[0][0], 2.20)] + front + [(front[-1][0], 2.20)]
    p.prism([(x_front + 0.005, y, z) for y, z in front], [(x_front + 0.022, y, z) for y, z in front], "tarp")
    roll = [(x_back - 0.06, y * 0.98, z + 0.03) for y, z in prof if z > 2.6]      # the back flap rolled up and tied
    p.tube(roll, 0.085, "tarp", "z", seg=8)
    for y in (-0.6, 0.6):
        p.box((x_back - 0.09, y, arch_z(y) - 0.12), (0.02, 0.05, 0.3), "dark", "d")
    for s in (1, -1):   # ties along the hems
        for k in range(8):
            x = x_front - 0.2 - 0.47 * k
            p.span((x, s * (BED_Y + 0.04), 1.87), (x, s * (BED_Y + 0.045), BED_FLOOR + 0.08), 0.018, "dark", "d")


def rags(p, rng):
    """What is left of the tarp on a wreck: charred rags hanging from two bows."""
    for x in (BOWS_X[1], BOWS_X[3]):
        y0 = rng.uniform(-0.6, 0.4)
        grid = []
        for k in range(3):
            grid.append([(x + 0.03 + 0.02 * k + rng.uniform(-0.02, 0.02), y0 + 0.18 * u, arch_z(y0 + 0.18 * u) - 0.32 * k - rng.uniform(0, 0.08) * k) for u in range(4)])
        p.sheet(grid, 0.01, "tarp")


def troop_truck(st):
    rng = random.Random(11)
    p = Piece("truck_" + st.name, burnt=st.wreck)
    cab(p, st)
    nose(p, st)
    frame_and_tanks(p, st)
    bed(p, st, 3, rng)
    benches(p, st)
    bows(p, st, rng)
    if st.wreck:
        rags(p, rng)
    else:
        tarp(p, st)
    body = p.finish()
    if st.wreck:
        vk.shift(body, (0, 0, -WRECK_DROP))
        return vk.join([body, wheels(st).finish()], "truck_" + st.name)
    return body   # v0.1.2 (vehiclelook): the wheels are their own pieces (wheel_piece), drawn, spun and steered by the game


def markers(st, sower=False):
    """Named part markers (check_assets.py PARTS["truck"]) at their pivots."""
    dz = -WRECK_DROP if st.wreck else 0.0
    m = {"Cab": (1.55, 0, CAB_FLOOR + dz), "Hood": (CAB_X1, 0, 1.75 + dz), "Bed": ((BED_X0 + BED_X1) / 2, 0, BED_FLOOR + dz),
         "Tailgate": (BED_X0, 0, BED_FLOOR + dz)}
    if not sower and not st.wreck:
        m["Canvas"] = ((BED_X0 + BED_X1) / 2, 0, BOW_SIDE)
    for i, x in enumerate(AXLES):
        for s, side in ((1, "L"), (-1, "R")):
            m[f"Wheel_{side}{i + 1}"] = (x, s * TRACK_Y, RIM_R if st.wreck else WHEEL_R)
    return m


# ---- The Sower --------------------------------------------------------------------------------------------------
def sower_hull(st):
    rng = random.Random(13)
    p = Piece("sower_" + st.name, burnt=st.wreck)
    cab(p, st, sower=True)
    nose(p, st)
    frame_and_tanks(p, st)
    bed(p, st, 2, rng)
    # the blast shield over the cab: four posts, five slats like louvres, a plate behind the cab; the orange plate on it
    for x in (CAB_X0 + 0.02, CAB_X1 + 0.08):
        for s in (1, -1):
            p.box((x, s * 1.2, CAB_ROOF + 0.2), (0.06, 0.06, 0.3), "iron", "s")
    for k in range(5):
        x = CAB_X0 + 0.15 + 0.31 * k
        m = ry(-24)
        if st.wreck and k == 3:
            m = ry(-60) @ rx(10)
        p.box((x, 0, CAB_ROOF + 0.33), (0.32, 2.48, 0.03), "plates", rot=m, cut=True)
        p.bolt((x, 1.18, CAB_ROOF + 0.36), (0, 0, 1))
        p.bolt((x, -1.18, CAB_ROOF + 0.36), (0, 0, 1))
    p.box((CAB_X0 + 0.15, 0, CAB_ROOF + 0.395), (0.3, 0.9, 0.025), "accent", rot=ry(-24))
    p.box((CAB_X0 - 0.04, 0, CAB_ROOF + 0.22), (0.05, 2.44, 0.5), "plates", cut=True)
    for y in [-1.0 + 0.4 * k for k in range(6)]:
        p.bolt((CAB_X0 - 0.07, y, CAB_ROOF + 0.38), (-1, 0, 0))
    p.box((-3.05, 0, BED_FLOOR + 0.01), (0.95, 2.3, 0.03), "iron")        # the blast floor behind the mount
    for k in range(4):
        p.line((-3.45 + 0.27 * k, -1.1, BED_FLOOR + 0.027), (-3.45 + 0.27 * k, 1.1, BED_FLOOR + 0.027), (0, 0, 1), 0.02)
    p.box((-0.35, 0.8, BED_FLOOR + 0.12), (0.5, 0.5, 0.24), "plates", "s", bevel=0.01)   # the layer's tool box
    p.box((MOUNT_AT.x, 0, BED_FLOOR + 0.02), (1.9, 1.9, 0.04), "iron", "s")             # the turntable's seat
    return p


def mount(burnt=False):
    """The turntable and the rack's two A-frame brackets (origin: the turntable's centre on the bed)."""
    p = Piece("sower_mount", burnt)
    p.cyl((0, 0, 0.05), "z", 0.72, 0.10, "iron", "s", seg=24)
    p.box((-0.25, 0, 0.14), (1.5, 1.9, 0.06), "plates", cut=True)
    for s in (1, -1):
        top = GUN_AT + Vector((0, s * 1.10, 0))
        p.span((0.45, s * 1.05, 0.15), top, 0.12, "plates", "s")
        p.span((-1.05, s * 1.05, 0.15), top, 0.12, "plates", "s")
        p.slab([Vector((0.35, s * 1.07, 0.17)), Vector((-0.95, s * 1.07, 0.17)), top + Vector((-0.1, -s * 0.03, -0.2)), top + Vector((0.05, -s * 0.03, -0.2))], 0.03, "plates", up=(0, s, 0))
        p.cyl(top + Vector((0, s * 0.03, 0)), "y", 0.10, 0.12, "iron", "s", seg=12)
        p.span((0.35, s * 0.55, 0.15), (0.30, s * 0.55, 1.0), 0.09, "iron", "s")              # screw jack
        p.cyl((0.30, s * 0.55, 0.78), "z", 0.025, 0.5, "pale", "d", seg=6)
        for k in range(4):
            a = 2 * math.pi * k / 4
            p.bolt((0.62 * math.cos(a), 0.62 * math.sin(a) * s, 0.105), (0, 0, 1))
    p.ring(GUN_AT + Vector((0.25, 1.22, -0.25)), "y", 0.16, 0.13, 0.03, "iron", "s", seg=12)     # elevation handwheel
    return p


def trough(p, x0, x1, y, zc, r=TROUGH_R):
    outer = [(y + r * math.cos(math.pi + math.pi * k / 6), zc + r * math.sin(math.pi + math.pi * k / 6)) for k in range(7)]
    inner = [(y + (r - 0.012) * math.cos(math.pi + math.pi * k / 6), zc + (r - 0.012) * math.sin(math.pi + math.pi * k / 6)) for k in range(7)]
    prof = outer + list(reversed(inner))
    p.prism([(x0, a, b) for a, b in prof], [(x1, a, b) for a, b in prof], "iron", "s")


def fire_least(spare=1.0):
    """The lowest rack pitch (whole degrees, with `spare` to spare) at which the lower deck's rockets, flying straight on
    along their troughs, pass over the plate behind the cab, the louvred shield and its posts (the review, 5 Dec: they do
    not clear at every pitch from 0; at 6 degrees the lower deck hits the plate)."""
    pivot_x, pivot_z = MOUNT_AT.x + GUN_AT.x, MOUNT_AT.z + GUN_AT.z
    under = DECKS[0] + 0.012          # a lower-deck rocket's underside in the rack's frame (it lies in its trough)
    pts = [(x, CAB_ROOF + 0.47) for x in (CAB_X0 - 0.065, CAB_X0 - 0.015)]                  # the plate behind the cab
    pts += [(x, CAB_ROOF + 0.35) for x in (CAB_X0 + 0.02, CAB_X1 + 0.08)]                   # the posts
    def slat(cx, cz, lx, lz, deg):
        a = math.radians(deg)
        return [(cx + sx * lx / 2 * math.cos(a) + sz * lz / 2 * math.sin(a), cz - sx * lx / 2 * math.sin(a) + sz * lz / 2 * math.cos(a))
                for sx in (-1, 1) for sz in (-1, 1)]
    for k in range(5):
        pts += slat(CAB_X0 + 0.15 + 0.31 * k, CAB_ROOF + 0.33, 0.32, 0.03, -24)
    pts += slat(CAB_X0 + 0.15, CAB_ROOF + 0.395, 0.3, 0.025, -24)
    for tenth in range(0, int(RACK_UP * 10) + 1):
        a = math.radians(tenth / 10)
        if all(not ((x - pivot_x) * math.cos(a) + (z - pivot_z) * math.sin(a) > ROCKET_TAIL_X
                    and -(x - pivot_x) * math.sin(a) + (z - pivot_z) * math.cos(a) > under) for x, z in pts):
            return float(math.ceil(tenth / 10 + spare))
    raise ValueError("the rockets never clear the cab: move the rack or lower the shield")


def rocket_slots():
    """Where each rocket's tail lies in the rack's frame (Blender axes), in firing order: upper deck first, from the
    outside in, left and right in turn."""
    order = [0, 7, 1, 6, 2, 5, 3, 4]
    out = []
    for d in (1, 0):
        zc = DECKS[d] + TROUGH_R
        for k in order:
            out.append(Vector((ROCKET_TAIL_X, -0.875 + 0.25 * k, zc - (TROUGH_R - 0.012) + ROCKET_R)))
    return out


def rack(burnt=False):
    """The rack: two decks of eight open troughs (origin: the trunnion; +X along the rockets, toward the cab)."""
    p = Piece("sower_rack", burnt)
    xc, xl = (RACK_X0 + RACK_X1) / 2, RACK_X1 - RACK_X0
    for zf in DECKS:
        p.box((xc, 0, zf - 0.015), (xl, 2.0, 0.03), "plates", cut=True)
        for k in range(8):
            trough(p, RACK_X0 + 0.05, RACK_X1 - 0.05, -0.875 + 0.25 * k, zf + TROUGH_R)
        for s in (1, -1):
            p.box((xc, s * 1.03, zf + 0.03), (xl, 0.06, 0.08), "plates", "z")
    for x in (RACK_X0 + 0.05, 1.05, RACK_X1 - 0.15):
        for s in (1, -1):
            p.box((x, s * 1.03, 0.24), (0.07, 0.06, 0.42), "iron", "s")
    # the band round the rack's mouth (the scheme's band)
    p.box((RACK_X1 - 0.05, 0, DECKS[0] - 0.015), (0.1, 2.08, 0.05), "band")
    p.box((RACK_X1 - 0.05, 0, DECKS[1] - 0.015), (0.1, 2.08, 0.05), "band")
    for s in (1, -1):
        p.box((RACK_X1 - 0.05, s * 1.045, 0.24), (0.1, 0.05, 0.46), "band")
        p.cyl((0, s * 1.0, 0), "y", 0.09, 0.1, "iron", "s", seg=12)                 # trunnion pins
        p.box((0.85, s * 0.55, -0.03), (0.2, 0.14, 0.1), "iron", "s")             # jack sleeves
    p.cyl((RACK_X0 + 0.05, 0, DECKS[1] + 0.2), "y", 0.025, 2.0, "iron", "s", seg=6)  # tail rail
    for k in range(6):                                                           # elevation marks
        p.box((0.2 + 0.12 * k, 1.065, 0.38), (0.01, 0.005, 0.05 if k % 2 else 0.09), "pale", "d")
    return p


def rocket_piece(burnt=False):
    """One rocket (origin: its tail; +X to the nose): stubby, dark, a fat nose, a ring fin."""
    p = Piece("sower_rocket", burnt)
    body = 1.25
    p.cyl((body / 2, 0, 0), "x", ROCKET_R, body, "rocket", "z", seg=12)
    nose_pts = [(body, 0.095), (body + 0.18, 0.105), (body + 0.42, 0.09), (body + 0.55, 0.05), (ROCKET_LEN, 0.012)]
    rings = [[Vector((x, r * math.cos(2 * math.pi * k / 12), r * math.sin(2 * math.pi * k / 12))) for k in range(12)] for x, r in nose_pts]
    for a, b in zip(rings, rings[1:]):
        p.prism(a, b, "rocket", "z")
    p.cyl((body + 0.01, 0, 0), "x", 0.098, 0.03, "pale", "s", seg=12)            # pale band where the head starts
    p.ring((0.07, 0, 0), "x", 0.11, 0.098, 0.13, "rocket", "s", seg=12)          # the ring fin
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        p.box((0.07, math.cos(a) * 0.088, math.sin(a) * 0.088), (0.13, 0.008, 0.03), "rocket", "s", rot=rx(math.degrees(a)))
    p.cyl((-0.005, 0, 0), "x", 0.05, 0.02, "dark", "s", seg=10)                  # nozzle
    return p


def legs(burnt=False):
    """Two stabiliser legs (origin: their hinge under the bed's back; exported down, foot pads on the ground)."""
    p = Piece("sower_legs", burnt)
    p.cyl((0, 0, 0), "y", 0.05, 2 * LEG_Y + 0.2, "iron", "s", seg=10)
    for s in (1, -1):
        p.span((0, s * LEG_Y, 0.02), (0, s * LEG_Y, -LEG_LONG + 0.06), 0.11, "plates", "s")
        p.cyl((0, s * LEG_Y, -0.55), "z", 0.035, 0.5, "pale", "d", seg=6)
        p.box((0, s * LEG_Y, -LEG_LONG + 0.02), (0.36, 0.36, 0.04), "plates", cut=True)
        p.span((0.0, s * LEG_Y, -0.2), (0.0, 0.0, -0.45), 0.05, "iron", "s")
    return p


def sower_wreck():
    """The burnt Sower as one file: the hull on its rims, the rack slumped askew on its mount, a leg half down."""
    st = State("wreck")
    hull = sower_hull(st).finish()
    m_mount = Matrix.Translation(MOUNT_AT) @ rz(9).to_4x4() @ rx(4).to_4x4()
    mo = vk.place(mount(True).finish(), m_mount)
    m_rack = m_mount @ Matrix.Translation(GUN_AT) @ ry(14).to_4x4() @ rx(-11).to_4x4() @ Matrix.Translation((0, 0, -0.12))
    ra = vk.place(rack(True).finish(), m_rack)
    le = vk.place(legs(True).finish(), Matrix.Translation(LEGS_AT) @ ry(-40).to_4x4())
    rocks = [vk.place(rocket_piece(True).finish(), Matrix.Translation((x, y, BED_FLOOR + ROCKET_R + 0.02)) @ rz(a).to_4x4())
             for x, y, a in ((-2.9, 0.6, 20), (-0.8, -0.7, -35))]
    body = vk.join([hull, mo, ra, le] + rocks, "sower_wreck_body")
    vk.shift(body, (0, 0, -WRECK_DROP))
    return vk.join([body, wheels(st).finish()], "sower_wreck")


# ---- Sidecars ---------------------------------------------------------------------------------------------------
def seats():
    """Bench seats, game axes: seat 0 the sergeant's (last on the right, by the back), then the right bench from the
    front, then the left. 'at' is on the seat's top, 'face' the way he looks (toward the bed's middle), yaw =
    atan2(face.z, face.x) in game axes."""
    out = []
    right = [(x, -BENCH_Y) for x in RIGHT_SEATS]
    left = [(x, BENCH_Y) for x in LEFT_SEATS]
    for x, y in [right[-1]] + right[:-1] + left:
        face = game((0, -1 if y > 0 else 1, 0))
        out.append({"at": game((x, y, SEAT_Z)), "face": face, "yaw": round(math.atan2(face[2], face[0]), 4)})
    return out


def common_spec(files, sower=False):
    contacts = [game((x, s * TRACK_Y, 0.0)) for x in AXLES for s in (1, -1)]
    wheels_r = {f"Wheel_{side}{i + 1}": WHEEL_R for i in range(3) for side in "LR"}
    return {
        "kind": "wheeled", "sink": 0.02,
        "variants": dict(zip(("repaired", "damaged", "wreck"), files)),
        "bands": {"_": "Health shares that pick the variant (rules data, not here): below damaged -> the damaged model, at wreck (dead) -> the wreck. Trucks never mend themselves.",
                  "damaged": "data/battle/war.json vehicleLooks.damagedBelow", "wreck": "data/battle/war.json vehicleLooks.wreckAt"},
        "contacts": contacts, "wheels": wheels_r,
        "wheel_side": {f"Wheel_{side}{i + 1}": ("left" if side == "L" else "right") for i in range(3) for side in "LR"},
        "steer": {"Wheel_L1": 1.0, "Wheel_R1": 1.0}, "wheelbase": round(AXLES[0] - (AXLES[1] + AXLES[2]) / 2, 3),
        "variant_wheels": {"damaged": {"Wheel_R1": round(WHEEL_R - 0.09, 3)}, "wreck": {k: RIM_R for k in wheels_r}},
        "wreck_drop": round(WRECK_DROP, 3),
        "driver": {"at": game((1.25, 0.5, 1.51)), "face": [1.0, 0.0, 0.0]},
        "mate": {"at": game((1.25, -0.5, 1.51)), "face": [1.0, 0.0, 0.0]},
        "exits": [game((1.55, 1.7, 0.0)), game((1.55, -1.7, 0.0)), game((BED_X0 - 0.8, 0.0, 0.0))],
        "exhaust": [game((0.95, -1.24, 2.9))], "exhaust_dir": [0.0, 1.0, 0.0],
        "headlamps": [game((NOSE_X1 + 0.08, s * 0.66, 1.56)) for s in (1, -1)],
        "smoke": {"at": game((2.9, 0.0, 1.8)), "variants": ["damaged", "wreck"], "_": "Thin grey over the engine when damaged (thicker lower down the band), black for the wreck's first minute: the numbers are rules data."},
        "size": {"long": 7.2, "wide": 2.5, "high": 2.95 if sower else 3.05, "cab_roof": CAB_ROOF + 0.08},
        "collision": [
            {"node": "Cab", "centre": game((1.55, 0, 1.85)), "half": [0.72, 0.72, 1.18], "rotation": [0, 0, 0, 1]},
            {"node": "Hood", "centre": game((2.9, 0, 1.25)), "half": [0.7, 0.5, 0.9], "rotation": [0, 0, 0, 1]},
            {"node": "Bed", "centre": game(((BED_X0 + BED_X1) / 2, 0, 1.6 if sower else 1.9)), "half": [1.9, 0.5 if sower else 1.15, 1.25], "rotation": [0, 0, 0, 1]},
            {"node": "Bed", "centre": game((0, 0, 0.6)), "half": [3.5, 0.5, 1.2], "rotation": [0, 0, 0, 1]},
        ],
    }


def wheel_spec():
    """v0.1.2 (vehiclelook): the wheel pieces and the springs (picture only) for the truck's and the Sower's sidecars."""
    at = {f"Wheel_{side}{i + 1}": game((x, s * TRACK_Y, WHEEL_R)) for i, x in enumerate(AXLES) for s, side in ((1, "L"), (-1, "R"))}
    return {
        "wheel_pieces": {"whole": "truck_wheel", "flat": "truck_wheel_flat", "at": at, "radius": WHEEL_R, "flat_radius": round(WHEEL_R - 0.09, 3),
                         "flat_in": {"damaged": ["Wheel_R1"]}, "steered": ["Wheel_L1", "Wheel_R1"],
                         "_": "Each wheel is drawn as its own model at 'at' (hull frame, the hub at rest), the left model turned half round on the right. It turns by the distance its side runs / radius and the steered ones turn by BodyView.Steer. A damaged model rides the flat model at the wheels in flat_in, at flat_radius, not turning its flat spot round."},
        "springs": {"travel": 0.2, "springHz": 1.7, "damping": 0.45, "pitchPerAccel": 0.02, "rollPerSide": 0.022, "jolt": 0.09,
                    "_": "Picture only: how far a wheel may rise or drop (m), the spring's frequency (Hz) and damping (share of critical); the body's nose-up per m/s2 of braking (radians), its lean per m/s2 sideways (radians), and the jolt (m/s) when a wheel drops off a lip."},
    }


def truck_spec():
    spec = {"_": "The Mule, the army truck (Build 5 item 7; tools/blender/build_truck.py). Axes as every vehicle: X front, Y up, Z right, origin on the ground under the middle. Three files, one per state, all with the same nodes and frame; the picture draws one by health (variants, bands). Seats are on the bench tops; 11 riders, seat 0 the sergeant's.",
            **common_spec(["truck", "truck_damaged", "truck_wreck"])}
    spec.update(wheel_spec())
    spec["seats"] = seats()
    spec["bed"] = {"centre": game(((BED_X0 + BED_X1) / 2, 0, BED_FLOOR)), "half": [1.85, 0.0, 0.3],
                   "_": "The load box: crates between the benches, two rows (only an empty truck takes a squad)."}
    spec["door"] = {"at": game((BED_X0, 0.0, BED_FLOOR)), "out": [-1.0, 0.0, 0.0], "_": "Men board and leave over the tailgate, by the step under it."}
    spec["paint"] = {"zones": "machine", "tarp": "coat (mask red): cloth, rough, woven normal map", "nose number plate": "panel (green)",
                     "cab roof plate": "accent (blue)", "tailgate's middle slat": "band (alpha)", "everything else painted": "plates (no mask)",
                     "unpainted": "iron, rubber, wood benches, glass, sacks", "wreck": "no paint at all"}
    common.write_json("truck.vehicle.json", spec)


def sower_spec():
    slots = rocket_slots()
    spec = {"_": "The Sower, the rocket truck (Build 5 item 20; tools/blender/build_truck.py). The Mule's chassis. pieces: the hull (one file per state), the mount (Turret: it turns on the bed, turret_at in the hull's frame), the rack (Gun: it pitches about its trunnion, gun_at in the mount's frame; +X along the rockets, toward the cab: it FIRES OVER THE CAB), the legs (fold about legs.at), and one rocket model drawn once per loaded slot. The wreck is one file with everything slumped in it. Axes as every vehicle: X front, Y up, Z right.",
            **common_spec(["sower_hull", "sower_hull_damaged", "sower_wreck"], sower=True)}
    spec.update(wheel_spec())
    spec.update({
        "pieces": {"Hull": "sower_hull", "Turret": "sower_mount", "Gun": "sower_rack", "Legs": "sower_legs", "Rocket": "sower_rocket"},
        "turret": "Turret", "gun": "Gun",
        "turret_at": game(MOUNT_AT), "gun_at": game(GUN_AT),
        "gun_pitch": {"down": 0.0, "up": RACK_UP, "rest": RACK_REST, "fire_least": fire_least(),
                      "_": "Degrees, + raises the rack's mouth. down..up: the rack's travel; rest: travelling. fire_least: the lowest pitch a salvo may leave at, so the lower deck's rockets fly clear of the plate behind the cab and the shield over it (worked out from the model, with a degree to spare); below it they would pass through the cab."},
        "traverse": "the rules' data (rocketTruck); the model turns freely",
        "muzzle": game((RACK_X1, 0.0, (DECKS[0] + DECKS[1]) / 2 + TROUGH_R)),
        "rockets": {"count": len(slots), "model": "sower_rocket", "slots": [game(s) for s in slots], "dir": [1.0, 0.0, 0.0], "length": ROCKET_LEN,
                    "_": "Tail of each rocket in the rack's frame, in firing order (upper deck first, outside in, left and right in turn). Draw sower_rocket at a slot for every rocket still loaded."},
        "back_blast": {"from": game((RACK_X0, 0.0, 0.25)), "dir": [-1.0, 0.0, 0.0], "_": "In the rack's frame: out behind the rack over the bed and its blast floor. Cone and harm are rules data (weapons.json salvo)."},
        "legs": {"piece": "sower_legs", "at": game(LEGS_AT), "axis": [0.0, 0.0, 1.0], "down": 0.0, "up": LEGS_UP, "feet": [game((LEGS_AT.x, s * LEG_Y, 0.0)) for s in (1, -1)],
                 "_": "Exported down (feet on the ground). Degrees about the hull's Z (+ swings the feet forward): up folds them under the bed."},
        "shield": "fixed: a slatted iron blast shield over the cab roof and a plate behind the cab (no piece)",
        "crew": {"driver": game((1.25, 0.5, 1.51)), "layer": game((1.25, -0.5, 1.51)), "loader": game((-0.35, 0.8, BED_FLOOR + 0.24))},
        "paint": {"zones": "machine", "rack's mouth band": "band (alpha): the scheme's band, never fixed orange", "nose number plate": "panel (green)",
                  "shield's orange plate": "accent (blue)", "everything else painted": "plates", "rockets": "unpainted", "wreck": "no paint at all"},
    })
    common.write_json("sower.vehicle.json", spec)


# ---- Build ------------------------------------------------------------------------------------------------------
NUMBER = [0.0, 1.45, 0.5, 0.2]   # the nose's white plate: [towards its left, up, wide, high]
SOOT = [((2.6, -1.0, 1.6), 1.3), ((-1.3, -1.25, 1.8), 1.1), ((1.4, -1.2, 2.3), 0.9)]   # the damaged right side


def build_truck():
    common.reset_scene()
    totals = {}
    for k, (name, file) in enumerate((("repaired", "truck"), ("damaged", "truck_damaged"), ("wreck", "truck_wreck"))):
        st = State(name)
        budget = WRECK_BUDGET if st.wreck else BUDGET
        totals[file] = vk.make_model(troop_truck(st), file, 31 + 7 * k, 0.0, budget[1], budget, markers(st), soot=SOOT if st.damaged else ())
        vk.write_body(file, 2.75 if st.wreck else 3.05, 3.75, NUMBER, painted=not st.wreck)
    for k, flat in enumerate((False, True)):   # v0.1.2 (vehiclelook): the wheel pieces
        name = "truck_wheel_flat" if flat else "truck_wheel"
        totals[name] = vk.make_model(wheel_piece(flat).finish(), name, 53 + k, WHEEL_R, 160, (1400, 200), None, 256)
        vk.write_body(name, 1.1, 0.6, painted=False, note="A truck's wheel (v0.1.2, tools/blender/build_truck.py): the hub at the origin, the axle along Z (the model's left is its outside).")
    truck_spec()
    print("truck family:", totals)
    common.save_work("truck")


def build_sower():
    common.reset_scene()
    totals = {}
    for k, (name, file) in enumerate((("repaired", "sower_hull"), ("damaged", "sower_hull_damaged"))):
        st = State(name)
        obj = sower_hull(st).finish()   # v0.1.2 (vehiclelook): the wheels are the truck's wheel pieces
        totals[file] = vk.make_model(obj, file, 61 + 7 * k, 0.0, BUDGET[1], BUDGET, None, soot=SOOT if st.damaged else ())
        vk.write_body(file, 2.95, 3.75, NUMBER)
    totals["sower_wreck"] = vk.make_model(sower_wreck(), "sower_wreck", 83, 0.0, WRECK_BUDGET[1], WRECK_BUDGET)
    vk.write_body("sower_wreck", 2.9, 3.75, painted=False)
    for k, (name, make, lift, cap, budget, height, radius, tex) in enumerate((
            ("sower_mount", mount, MOUNT_AT.z, 1000, (3000, 1000), 1.3, 1.3, vk.TEX),
            ("sower_rack", rack, MOUNT_AT.z + GUN_AT.z, 1800, (6000, 1800), 0.6, 2.4, vk.TEX),
            ("sower_legs", legs, LEGS_AT.z, 400, (1500, 400), 0.95, 0.8, vk.TEX),
            ("sower_rocket", rocket_piece, 2.8, 150, (700, 150), 0.22, 1.0, 256))):
        totals[name] = vk.make_model(make().finish(), name, 91 + 5 * k, lift, cap, budget, None, tex)
        vk.write_body(name, height, radius, painted=name != "sower_rocket")
    sower_spec()
    whole = sum(totals[n][0] for n in ("sower_hull", "sower_mount", "sower_rack", "sower_legs")) + 16 * totals["sower_rocket"][0]
    print("sower family:", totals, f"whole loaded Sower at LOD0: {whole} triangles")
    common.save_work("sower")


# ---- Render -----------------------------------------------------------------------------------------------------
def seated_squad():
    for x, y in [(x, -BENCH_Y) for x in RIGHT_SEATS] + [(x, BENCH_Y) for x in LEFT_SEATS]:
        vk.stand_in_man((x, y, SEAT_Z), seated=True, facing=-math.pi / 2 if y > 0 else math.pi / 2)


def squad(at, n=11, colour="6B6A62"):
    for k in range(n):
        vk.stand_in_man((at[0] + (k % 4) * 1.1, at[1] + (k // 4) * 1.2, 0), facing=0.4, colour=colour)


def import_ox(at, yaw=0.0):
    hull = vk.import_model("ox_hull")
    turret = vk.import_model("ox_turret")
    gun = vk.import_model("ox_gun")
    turret.parent, gun.parent = hull, turret
    turret.location = (-0.3, 0, 1.55)
    gun.location = (1.5, 0, 0.6)
    hull.location = at
    hull.rotation_euler = (0, 0, yaw)
    return hull


def place_sower(at, yaw=0.0, pitch=RACK_REST, legs_down=False, loaded=16, hull="sower_hull"):
    h = vk.import_model(hull)
    h.location, h.rotation_euler = at, (0, 0, yaw)
    mo = vk.import_model("sower_mount")
    mo.parent = h
    mo.location = MOUNT_AT
    ra = vk.import_model("sower_rack")
    ra.parent = mo
    ra.location = GUN_AT
    ra.rotation_euler = (0, -math.radians(pitch), 0)
    le = vk.import_model("sower_legs")
    le.parent = h
    le.location = LEGS_AT
    le.rotation_euler = (0, 0 if legs_down else -math.radians(LEGS_UP), 0)
    proto = vk.import_model("sower_rocket")
    proto.hide_render = True
    for s in rocket_slots()[16 - loaded:]:      # fired in slot order: the last `loaded` slots still hold rockets
        r = proto.copy()
        bpy.context.scene.collection.objects.link(r)
        r.hide_render = False
        r.parent = ra
        r.location = s
    return h


def clear_props():
    for o in list(bpy.data.objects):
        if o.name != "ground" and o.type not in ("LIGHT", "CAMERA"):
            bpy.data.objects.remove(o)


def render_truck(round_no):
    common.reset_scene()
    sc = vk.scene_setup(grey=True, samples=32 if round_no else 12)
    shots = vk.Shots(RENDERS, f"truck_r{round_no}_", round_no)
    vk.import_model("truck")
    seated_squad()
    vk.stand_in_man((-4.6, -2.3, 0))
    c = Vector((0, 0, 1.5))
    shots.shoot(sc, vk.camera("front34", (11.5, -9.5, 5.0), c, 40), "front34", (1600, 1000))
    shots.shoot(sc, vk.camera("rear34", (-10.5, 6.5, 3.6), (-1.6, 0, 2.0), 40), "rear34", (1600, 1000))
    shots.shoot(sc, vk.camera("rear_close", (-7.6, 1.4, 2.9), (-1.2, 0, 2.2), 32), "rear_men", (1400, 1000))
    shots.shoot(sc, vk.camera("side", (-0.3, -30, 1.55), (-0.3, 0, 1.55), ortho=8.6), "side", (1600, 900))
    top = vk.camera("top", (-0.3, 0, 30), (-0.3, 0, 0), ortho=8.4)
    top.rotation_euler = (0, 0, 0)
    shots.shoot(sc, top, "top", (1500, 900))
    clear_props()                       # the fit check: the tarp's roof cut away in the picture only (no cut-away in the model)
    vk.cut_above(vk.import_model("truck"), 2.6, BED_X1 + 0.1)
    seated_squad()
    fit = vk.camera("seated_fit", (-0.3, 0, 30), (-0.3, 0, 0), ortho=8.4)
    fit.rotation_euler = (0, 0, 0)
    shots.shoot(sc, fit, "seated_fit_top", (1500, 900))
    shots.shoot(sc, vk.camera("seated_fit34", (-5.5, -7.5, 7.5), (-1.6, 0, 1.8), 38), "seated_fit34", (1600, 1000))
    clear_props()
    vk.import_model("truck").location = (0, 6.0, 0)        # the three states side by side
    vk.import_model("truck_damaged")
    vk.import_model("truck_wreck").location = (0, -6.0, 0)
    shots.shoot(sc, vk.camera("states", (17, -19, 9.5), (0, 0, 1.2), 38), "states", (1800, 1000))
    shots.shoot(sc, vk.camera("damaged_close", (7.5, -6.2, 2.9), (1.2, -0.6, 1.6), 38), "damaged_close", (1600, 1000))
    shots.shoot(sc, vk.camera("wreck_close", (7.0, -12.5, 3.4), (0.0, -6.0, 1.3), 36), "wreck_close", (1600, 1000))
    import_ox((-2.0, 16.0, 0), yaw=0.3)                    # the game's camera: one truck of each state, an Ox, a squad
    squad((6.0, -14.0))
    path = shots.shoot(sc, vk.rts_camera("rtscam", (0.0, 0.0, 0.8)), "rtscam", (1920, 1080))
    shots.zoom(path, "rtscam_zoom", (840, 440, 1080, 640), 5)
    vk.owner_loop(RENDERS, "The truck (the Mule) and the Sower", "truck", "tools/blender/build_truck.py", round_no, [
        f"the truck, shape round on grey (Build 5 item 7; files truck_r{round_no}_*)",
        "- `front34`, `rear34` (back flap rolled up, 11 stand-in men seated on the benches), `rear_men` (closer, through the open back), `side` (orthographic, a 1.85 m man), `top`.",
        "- `seated_fit_top` and `seated_fit34`: a fit check only: the tarp's roof and the bows' tops are cut away IN THE PICTURE (the model has no cut-away): 11 stand-in men seated, 6 on the left bench, 5 on the right, the sergeant last on the right by the back.",
        "- `states`: the wreck nearest (left), damaged in the middle, repaired furthest (right). `damaged_close` (the bent fender and door, the hanging shutter, the flat tyre, holes, the torn tarp), `wreck_close`.",
        "- `rtscam` and `rtscam_zoom`: the game's camera (115 m across, 46 degrees down): one truck of each state, an Ox and a squad for scale.",
        "- To scale: 7.2 m long, 3.05 m over the tarp. The tarp is in the scheme's coat colour (Registry Issue's coat is dark grey; another scheme recolours it). Paint shown: Registry Issue.",
    ])
    print("rendered:", shots.made)


def render_sower(round_no):
    common.reset_scene()
    sc = vk.scene_setup(grey=True, samples=32 if round_no else 12)
    shots = vk.Shots(RENDERS, f"sower_r{round_no}_", round_no)
    place_sower((0, 0, 0), pitch=RACK_REST, legs_down=False, loaded=16)
    vk.stand_in_man((-4.6, -2.3, 0))
    shots.shoot(sc, vk.camera("travel", (11.5, -9.5, 5.2), (0, 0, 1.8), 40), "front34_travel", (1600, 1000))
    clear_props()
    place_sower((0, 0, 0), pitch=40, legs_down=True, loaded=10)
    vk.stand_in_man((-4.6, -2.3, 0))
    shots.shoot(sc, vk.camera("firing", (12.5, -8.5, 6.5), (-0.5, 0, 2.6), 40), "front34_firing", (1600, 1000))
    shots.shoot(sc, vk.camera("side", (-0.6, -30, 2.4), (-0.6, 0, 2.4), ortho=9.4), "side_firing", (1600, 1000))
    shots.shoot(sc, vk.camera("rear", (-11.0, 7.5, 5.5), (-1.5, 0, 2.3), 40), "rear34_firing", (1600, 1000))
    shots.shoot(sc, vk.camera("rack", (-6.2, 3.4, 5.6), (-1.0, 0, 3.1), 35), "rack_close", (1500, 1000))
    clear_props()
    place_sower((0, 6.5, 0), pitch=RACK_REST, loaded=16)                                    # states
    place_sower((0, 0, 0), pitch=40, legs_down=True, loaded=10, hull="sower_hull_damaged")
    vk.import_model("sower_wreck").location = (0, -6.5, 0)
    shots.shoot(sc, vk.camera("states", (19, -18, 10.5), (0, 0, 1.5), 36), "states", (1800, 1000))
    import_ox((-4.0, 18.0, 0), yaw=0.3)
    vk.import_model("truck").location = (8.0, 14.0, 0)
    squad((7.0, -14.0))
    path = shots.shoot(sc, vk.rts_camera("rtscam", (0.0, 2.0, 0.8)), "rtscam", (1920, 1080))
    shots.zoom(path, "rtscam_zoom", (840, 420, 1080, 640), 5)
    vk.owner_loop(RENDERS, "The truck (the Mule) and the Sower", "truck", "tools/blender/build_truck.py", round_no, [
        f"the Sower, shape round on grey (Build 5 item 20; files sower_r{round_no}_*)",
        "- `front34_travel`: rack down for travel, legs up, 16 rockets loaded.",
        "- `front34_firing`, `side_firing` (orthographic, a 1.85 m man), `rear34_firing`: rack raised 40 degrees over the cab, legs down, 10 left (6 fired). It fires over the cab: the truck faces the target; the back-blast goes out behind over the bed's iron blast floor; the slatted shield covers the cab.",
        "- `rack_close`: the rack from behind: two decks of eight open troughs, the band round the mouth in the scheme's band colour.",
        "- `states`: the wreck nearest (left), damaged in the middle (firing), repaired furthest (right, travelling).",
        "- `rtscam` and `rtscam_zoom`: the game's camera with a truck, an Ox and a squad.",
    ])
    print("rendered:", shots.made)


if __name__ == "__main__":
    args = common.script_args() or ["build", "truck"]
    if args[0] == "build":
        what = args[1] if len(args) > 1 else "truck"
        if what in ("truck", "all"):
            build_truck()
        if what in ("sower", "all"):
            build_sower()
    elif args[0] == "render":
        round_no = int(args[1]) if len(args) > 1 else 1
        {"truck": render_truck, "sower": render_sower}[args[2] if len(args) > 2 else "truck"](round_no)
    print("build_truck done:", args)
