"""The Lifter Mach 1, our lifter (v0.3.10; GAME_BIBLE 8.55; E:/Dirtside-data/v0310-prep/20-aircraft-plan.md 2.3). Called by build_air.py.

15.0 m long, 11.0 m across the fans, 4.2 m tall. Origin on the ground under its weight. A square box with rounded shoulders, a fan in a ring at each corner with its own engine on
the shoulder beside it, a wide sliding door each side with two rope drums over it and the medics' white square and orange open hand on it, a ramp at the back, twelve seats, four
stretcher racks, a winch and a rail over the ramp, a gun in each door, coal bunkers low along the sides, broad plank skids.
"""
import math

import numpy as np
from mathutils import Matrix, Vector

import air_break as br
import air_kit as ak
import air_parts as ap
from air_kit import Part

# x, half width, bottom, top, the shoulder's roundness, the lower corner
HULL = [(7.28, 0.74, 1.20, 1.98, 0.16, 0.18), (7.02, 1.00, 0.92, 2.20, 0.22, 0.24), (6.15, 1.28, 0.68, 2.56, 0.34, 0.26), (5.10, 1.42, 0.60, 2.96, 0.48, 0.20), (4.40, 1.44, 0.58, 3.02, 0.50, 0.16),
        (-5.30, 1.44, 0.58, 3.02, 0.50, 0.16), (-6.98, 1.22, 2.28, 3.02, 0.36, 0.10), (-7.58, 0.96, 2.66, 2.96, 0.14, 0.06)]
FLOOR, ROOF, WALL = 0.80, 2.74, 1.20                   # the hold: floor, ceiling, half width
DOOR = (1.08, -1.08, 2.56)                             # x from, x to, head (the sill is the floor)
RAMP = Vector((-5.32, 0.0, 0.74))
ARMS = {"f": Vector((4.10, 1.50, 3.00)), "b": Vector((-4.10, 1.50, 3.00))}
OUT = 2.30                                             # from the arm's turning point to the hub
R_OUT, R_IN, HIGH, FAN_Z = 1.70, 1.53, 0.64, 0.07
POST, SWING = Vector((0.88, 1.20, 1.66)), Vector((0.28, 0.32, 0.0))   # the gun's post on the door's sill, and the end of the arm on it that swings the gun out and back in (the arm at 0). The post is to the side of the
                                                       # gun's line, or the gunner stands with his leg in it
GUN = Vector((POST.x - SWING.y, POST.y + SWING.x, POST.z))   # the gun's pivot, swung out
ROPES = [(0.30, 1.96, 2.86), (-0.74, 1.96, 2.86)]
WINCH, HOOK = Vector((4.02, 0.0, 1.34)), Vector((-6.30, 0.0, 2.56))
PILOT, MATE = Vector((5.45, 0.52, 1.02)), Vector((5.45, -0.52, 1.02))
SEATS = [3.40, 2.60, 1.80, -1.95, -2.70, -3.45]
BENCHES = ((3.80, 1.36), (-1.57, -3.83))                # the aft ones end short of the men who hang the stretchers: they stand at -1.23 and -4.17, their knees 0.33 ahead
STRETCH = (-2.70, 0.66, (FLOOR + 0.52, FLOOR + 1.24))  # as far from the wall as their elbows need
CRATES = [(-3.35, 0, FLOOR + 0.03), (-0.20, 0, FLOOR + 0.03)]
CLINKER = Vector((-4.35, 0.0, 0.575))


def hull_at(x):
    return ap.table(HULL, x)


def ring_of(x, w, zb, zt, r, c):
    """A box with rounded shoulders and cut lower corners."""
    half = [(w - c, zb), (w, zb + c)] + [(w - r + r * math.cos(math.radians(a)), zt - r + r * math.sin(math.radians(a))) for a in (0, 22, 45, 68, 90)]
    return [(x, y, z) for y, z in half] + [(x, -y, z) for y, z in half[::-1]]


def shell(G, whole=False, burnt=False):
    p = Part("hull_shell", G["hull"])
    p.loft([ring_of(*row) for row in HULL], "plates")
    cuts = []
    c = Part("hold", G["hold"])
    c.box(((4.22 - 5.36) / 2, 0, (FLOOR + ROOF) / 2), (4.22 + 5.36, 2 * WALL, ROOF - FLOOR), "bone")
    cuts.append(c)
    c = Part("mouth")
    prof = [(-5.30, 0.45), (-5.30, ROOF), (-6.62, ROOF), (-6.95, 2.30), (-7.05, 2.10)]
    c.side_prism(prof, -1.06, 1.06, "bone")
    cuts.append(c)
    c = Part("doors")
    x0, x1, z1 = DOOR
    z0 = FLOOR + 0.045
    c.prism([(x0, -2, z0), (x1, -2, z0), (x1, -2, z1 - 0.14), (x1 + 0.14, -2, z1), (x0 - 0.14, -2, z1), (x0, -2, z1 - 0.14)], [(x0, 2, z0), (x1, 2, z0), (x1, 2, z1 - 0.14), (x1 + 0.14, 2, z1), (x0 - 0.14, 2, z1), (x0, 2, z1 - 0.14)], "iron")
    cuts.append(c)
    c = Part("cock")
    c.loft([[(x, y, z) for y, z in ((-w, zb), (w, zb), (w, zt - 0.36), (w - 0.30, zt), (-w + 0.30, zt), (-w, zt - 0.36))] for x, w, zb, zt in ((6.72, 0.92, 1.06, 2.22), (6.10, 1.16, 1.02, 2.44), (5.10, 1.28, 1.02, 2.82), (4.46, 1.28, 1.02, 2.84))], "bone")
    cuts.append(c)
    c = Part("way")   # from the cockpit into the hold
    c.box((4.34, 0, 1.78), (0.40, 0.62, 1.52), "iron")
    cuts.append(c)
    for x, z, sx, sy, sz in ((6.68, 2.20, 1.3, 1.50, 0.24), (5.72, 1.98, 1.02, 4.0, 0.28)):      # the wide slit ahead, the slits beside them
        c = Part("slit")
        c.box((x, 0, z), (sx, sy, sz), "iron")
        cuts.append(c)
    c = Part("slit")                                                                             # and down, past their feet
    c.box((6.52, 0, 1.16), (0.46, 4.0, 0.24), "iron")
    cuts.append(c)
    for x in (3.45, 2.25, -2.0, -3.4):
        c = Part("port")
        c.rod((x, -2, 2.02), (x, 2, 2.02), 0.13, "iron", "z", 12)
        cuts.append(c)
    if burnt:
        cuts.append(roof_hole())
    o = ak.edges(ak.cut(p, cuts), 0.014, 34)
    return o if whole else ak.half(o)


ROOF_HOLE = Vector((-1.9, 0.0, 2.9))


def roof_hole():
    """Where the fire went out through the roof of a wreck."""
    c = Part("burnt")
    ring = br.outline(1.02, 77, 30)
    c.loft([[(ROOF_HOLE.x + q * math.cos(t), q * k * math.sin(t), z) for t, q in ring] for z, k in ((3.6, 1.0), (2.99, 1.0), (2.97, 1.05), (2.3, 1.05))], "dark", "s", zones=lambda i, _: "iron" if i == 0 else None)
    return c


def glass():
    p = Part("glass")
    for z0, z1, w in ((2.08, 2.32, 0.73),):
        x = [7.02 + (6.15 - 7.02) * (z - 2.20) / (2.56 - 2.20) if z > 2.2 else 7.02 + (7.28 - 7.02) * (2.20 - z) / (2.20 - 1.98) for z in (z0, z1)]
        p.slab([(x[0] - 0.07, -w, z0), (x[0] - 0.07, w, z0), (x[1] - 0.07, w, z1), (x[1] - 0.07, -w, z1)], 0.035, "glass", up=(1, 0, 1))
    for s in (-1, 1):
        a, b = hull_at(6.21)[0] - 0.035, hull_at(5.23)[0] - 0.035
        p.slab([(6.21, s * a, 1.85), (5.23, s * b, 1.85), (5.23, s * b, 2.11), (6.21, s * a, 2.11)], 0.03, "glass", up=(0, s, 0))
        a, b = hull_at(6.74)[0] - 0.035, hull_at(6.30)[0] - 0.035
        p.slab([(6.74, s * a, 1.05), (6.30, s * b, 1.05), (6.30, s * b, 1.27), (6.74, s * a, 1.27)], 0.03, "glass", up=(0, s, 0))
        for x in (3.45, 2.25, -2.0, -3.4):
            p.rod((x, s * 1.36, 2.02), (x, s * 1.39, 2.02), 0.128, "glass", "s", 12)
    return p


def engine(p, G, x, key):
    """One engine on the shoulder beside its fan: cowl, grid, hoops, the shaft's hump to the arm, the pipe bent up and back."""
    at = Vector((x, 1.04, 3.16))
    p.group(G["engine_" + key])
    p.lathe(at, "x", [(0.0, 0.66, "dark"), (0.215, 0.66, "iron"), (0.225, 0.86, "steel"), (0.258, 0.90, "steel"), (0.290, 0.84, "plates"), (0.325, 0.60, "plates"), (0.335, 0.10, "plates"), (0.325, -0.55, "plates"),
                      (0.270, -0.86, "plates"), (0.20, -0.98, "iron"), (0.0, -1.0, "iron")], 24)
    p.group(0)
    for k in range(4):
        p.rod(at + Vector((0.87, (k - 1.5) * 0.10, -0.2)), at + Vector((0.87, (k - 1.5) * 0.10, 0.2)), 0.010, "iron", "s", 6)
    for dx, r in ((0.52, 0.330), (-0.44, 0.328)):
        p.lathe(at, "x", [(r - 0.02, dx - 0.035, "iron"), (r + 0.018, dx - 0.03, "iron"), (r + 0.018, dx + 0.03, "iron"), (r - 0.02, dx + 0.035, "iron")], 24)
    for k in range(5):
        p.box(at + Vector((0.26 - 0.10 * k, -0.02, 0.333)), (0.065, 0.26, 0.026), "dark", "s", Matrix.Rotation(math.radians(20), 3, "Y"))
    p.loft([[(at.x + a, y, z) for a, z in ((0.34 * k, 2.88), (0.26 * k, 3.12), (-0.26 * k, 3.12), (-0.34 * k, 2.88), (-0.20, 2.80), (0.20, 2.80))] for y, k in ((1.10, 1.15), (1.49, 0.95))], "plates")   # the shaft's hump
    for dx in (0.34, -0.34):
        p.box(at + Vector((dx, -0.02, -0.26)), (0.10, 0.50, 0.20), "iron", bevel=0.01)
    for k in range(3):
        a = at + Vector((-0.48 - 0.13 * k, -0.20, 0.10))
        p.tube([a, a + Vector((-0.02, -0.14, 0.06)), a + Vector((-0.10, -0.20, 0.07))], 0.042, "hot", "z", 8)
    p.tube([at + Vector((-0.44, -0.415, 0.17)), at + Vector((-0.86, -0.42, 0.17)), at + Vector((-1.12, -0.42, 0.24)), at + Vector((-1.28, -0.42, 0.38))], 0.085, "hot", "z", 14)
    p.lathe(at + Vector((-1.28, -0.42, 0.38)), Vector((-0.75, 0, 0.66)), [(0.085, -0.01, "hot"), (0.108, 0.02, "hot"), (0.114, 0.16, "hot"), (0.096, 0.17, "dark"), (0.082, 0.04, "dark"), (0, 0.03, "dark")], 14)
    p.tube([at + Vector((0.40, -0.30, -0.10)), at + Vector((0.30, -0.42, -0.14)), at + Vector((-0.2, -0.44, -0.15)), at + Vector((-0.4, -0.36, -0.10))], 0.022, "brass", "s", 8)


def side(G):
    """What stands on the left side, and turned over on the right."""
    p = Part("side")
    engine(p, G, 4.10, "f")
    engine(p, G, -4.10, "b")
    for key, a in ARMS.items():   # the bearings the arms turn in
        p.lathe((a.x, 1.47, a.z), "y", [(0.25, -0.03, "iron"), (0.25, 0.005, "iron"), (0.20, 0.03, "iron"), (0.18, 0.03, "steel"), (0, 0.032, "steel")], 24)
    # the bunkers low along the side, their hatches and drain cocks
    p.group(G["bunker"])
    for x0, x1 in ((4.55, 1.45), (-1.45, -4.95)):
        w = 0.30
        p.loft([[(x, 1.40 + y, z) for y, z in ((0, 0.66), (w - 0.08, 0.66), (w, 0.76), (w, 1.08), (w - 0.14, 1.24), (0, 1.30))] for x in (x0, x1)], "plates")
    p.group(0)
    for x0, x1 in ((4.55, 1.45), (-1.45, -4.95)):
        for k in range(3):
            x = ap.lerp(x0, x1, (k + 0.5) / 3)
            q = [(x + 0.28, 1.585, 1.225), (x - 0.28, 1.585, 1.225), (x - 0.28, 1.505, 1.268), (x + 0.28, 1.505, 1.268)]
            p.slab([Vector(v) + Vector((0, 0.008, 0.012)) for v in q], 0.016, "iron", bevel=0.004, up=(0, 0.3, 1))
            p.hinge((x, 1.50, 1.285), "x", 0.30, 0.013)
            p.rod((x, 1.70, 0.92), (x, 1.725, 0.92), 0.05, "iron", "s", 10)
    # the door's rails, the two beams over it with their drums of rope, hand holds, the step
    for z, y in ((2.63, 1.475), (0.705, 1.475)):
        p.box((-1.08, y, z), (4.50, 0.05, 0.05), "iron", bevel=0.006)
        for x in np.linspace(1.0, -3.2, 8):
            p.rod((x, y + 0.02, z), (x, y + 0.038, z), 0.014, "steel", "d", 6)
    for x, y, z in ROPES:
        p.side_prism([(x - 0.045, 2.90), (x + 0.045, 2.90), (x + 0.045, 3.04), (x - 0.045, 3.04)], 1.15, y + 0.06, "iron", bevel=0.008)
        p.span((x, 1.42, 2.70), (x, y - 0.12, 2.92), 0.045, "iron", "s")
        c = Vector((x, 1.64, 3.17))
        for d in (-0.15, 0.15):
            p.lathe(c + Vector((d, 0, 0)), "x", [(0, -0.012, "iron"), (0.19, -0.012, "iron"), (0.19, 0.012, "iron"), (0, 0.012, "iron")], 18)
            p.box(c + Vector((d * 1.12, 0, -0.11)), (0.018, 0.16, 0.20), "iron", "s")
        p.lathe(c, "x", [(0.10, -0.14, "rope")] + [(0.135 + 0.011 * (k % 2), -0.13 + 0.26 * k / 12, "rope") for k in range(13)] + [(0.10, 0.14, "rope")], 18)
        p.lathe((x, y, z + 0.10), "x", [(0, -0.03, "steel"), (0.065, -0.03, "steel"), (0.045, 0.0, "steel"), (0.065, 0.03, "steel"), (0, 0.03, "steel")], 14)
        p.tube([c + Vector((0, 0.13, 0.03)), Vector((x, y - 0.05, z + 0.165)), Vector((x, y + 0.045, z + 0.13)), Vector((x, y + 0.05, z + 0.02))], 0.022, "rope", "s", 8)
    p.box((0.0, 1.58, 0.60), (2.0, 0.24, 0.03), "iron", bevel=0.006)
    for x in (-0.85, 0.0, 0.85):
        p.span((x, 1.60, 0.60), (x, 1.36, 0.70), 0.032, "iron", "s")
    for x in (1.16, -1.16):
        p.tube([(x, 1.44, 1.35), (x, 1.52, 1.40), (x, 1.52, 1.90), (x, 1.44, 1.95)], 0.014, "steel", "d", 6)
    # the gun's post in the door's front corner
    p.rod((POST.x, POST.y, FLOOR), (POST.x, POST.y, POST.z - 0.355), 0.046, "iron", "z", 12)
    p.lathe((POST.x, POST.y, FLOOR), "z", [(0.13, 0, "iron"), (0.13, 0.060, "iron"), (0.06, 0.085, "iron")], 12)
    p.span((POST.x, POST.y, FLOOR + 0.35), (POST.x + 0.18, POST.y - 0.08, FLOOR + 0.02), 0.035, "iron", "s")
    # skids
    ap.skid(p, 1.16, -3.95, 3.85, 0.0, 0.25, legs=(3.30, 0.0, -3.40), top=0.66, inner=0.98, curl=0.42)
    # plates bolted over the cheeks, an access door behind the cockpit, steps up to it
    for x0, x1, z0, z1 in ((6.02, 5.16, 0.98, 1.74), (5.10, 4.44, 0.98, 1.74)):
        a, b = hull_at(x0)[0], hull_at(x1)[0]
        p.slab([(x0, a + 0.028, z0), (x1, b + 0.028, z0), (x1, b + 0.028, z1), (x0, a + 0.028, z1)], 0.028, "plates", bevel=0.007, up=(0.1, 1, 0))
    p.slab([(4.30, 1.456, 1.42), (3.80, 1.456, 1.42), (3.80, 1.456, 2.16), (4.30, 1.456, 2.16)], 0.016, "coat", bevel=0.004, up=(0, 1, 0))
    for z in (1.55, 2.02):
        p.hinge((3.79, 1.462, z), "z", 0.10, 0.014)
    for x in (3.0, -2.6, -4.6):
        p.slab([(x + 0.22, 1.452, 1.46), (x - 0.22, 1.452, 1.46), (x - 0.22, 1.452, 1.76), (x + 0.22, 1.452, 1.76)], 0.012, "iron", bevel=0.003, up=(0, 1, 0))
        for k in range(4):
            p.box((x - 0.15 + 0.10 * k, 1.472, 1.61), (0.06, 0.022, 0.22), "dark", "d", Matrix.Rotation(math.radians(22), 3, "Z"))
    # the roof: a walkway strip, rails, two round hatches
    p.box((0.4, 0.42, 3.024), (6.4, 0.34, 0.012), "rubber", bevel=0.003)
    for x0, x1 in ((2.9, 0.9), (-0.9, -2.9)):
        p.tube([(x0, 0.74, 3.0), (x0 - 0.04, 0.74, 3.10), (x1 + 0.04, 0.74, 3.10), (x1, 0.74, 3.0)], 0.014, "steel", "s", 6)
    p.rod((7.02, 0.60, 1.36), (7.14, 0.64, 1.35), 0.10, "iron", "z", 16)
    p.rod((7.13, 0.64, 1.35), (7.145, 0.645, 1.35), 0.086, "glass", "s", 16)
    # inside: benches of canvas on iron, their belts, the straps for stretchers, ribs
    for x in (3.9, 3.15, 1.35, -1.105, -2.0, -2.75, -3.5, -4.52, -5.0):   # none over or behind the men at the racks' ends
        p.box((x, WALL - 0.025, (FLOOR + ROOF) / 2), (0.055, 0.05, ROOF - FLOOR), "iron", "s")
        p.box((x, WALL / 2, ROOF - 0.025), (0.055, WALL, 0.05), "iron", "s")
    for x0, x1 in BENCHES:
        p.box(((x0 + x1) / 2, 0.93, FLOOR + 0.425), (x0 - x1, 0.40, 0.030), "canvas", bevel=0.010)
        for y in (0.735, 1.125):
            p.rod((x0, y, FLOOR + 0.43), (x1, y, FLOOR + 0.43), 0.020, "steel", "s", 8)
        n = max(2, int((x0 - x1) / 0.75) + 1)
        for k in range(n):
            x = ap.lerp(x0 - 0.03, x1 + 0.03, k / (n - 1))
            p.span((x, 0.745, FLOOR + 0.42), (x, 0.80, FLOOR), 0.026, "iron", "s")
            p.span((x, 0.745, FLOOR + 0.42), (x, WALL - 0.02, FLOOR + 0.12), 0.020, "iron", "d")
        p.box(((x0 + x1) / 2, 1.165, FLOOR + 0.80), (x0 - x1, 0.018, 0.50), "canvas", bevel=0.006)
        for z in (0.58, 0.80, 1.02):
            p.strip((x0, 1.152, FLOOR + z), (x1, 1.152, FLOOR + z), (0, -1, 0), 0.008, 0.045, "olive", "s")
    for x in SEATS:
        for d in (-0.14, 0.14):
            p.strip((x + d, 1.145, FLOOR + 1.04), (x + d * 0.6, 1.04, FLOOR + 0.455), (0, -1, 0.3), 0.006, 0.04, "canvas", "d")
    x, y, zs = STRETCH
    for dx in (-1.11, 1.11):
        for z, w in zip(zs, (-0.35, 0.22)):   # the low rack is a bar from the wall under both poles; the high one only an arm under the outer pole, or who hangs the low stretcher bows his head into it
            p.box((x + dx, (y + w + WALL) / 2, z - 0.035), (0.05, WALL - y - w, 0.035), "iron", bevel=0.005)
            for d in (-0.32, 0.32) if w < 0 else (0.32,):
                p.box((x + dx, y + d, z + 0.0), (0.05, 0.02, 0.06), "iron", "d")
        p.strip((x + dx, y - 0.28, ROOF - 0.04), (x + dx, y - 0.28, zs[1] - 0.02), (1, 0, 0), 0.006, 0.045, "canvas", "s")   # the inner pole hangs in a strap from the roof
        p.box((x + dx, y - 0.28, zs[1] - 0.035), (0.05, 0.075, 0.025), "iron", "s")
    for k in range(3):   # rollers let into the floor, for crates
        for x in np.linspace(3.6, -5.0, 22):
            p.rod((x, 0.20 + 0.16 * (k == 1), FLOOR + 0.004), (x, 0.30 + 0.16 * (k == 1), FLOOR + 0.004), 0.018, "steel", "d", 6) if k < 2 else None
    p.box((-0.6, 0.33, FLOOR + 0.004), (9.3, 0.34, 0.010), "iron", bevel=0.002)
    for x in (2.4, -1.3, -4.2):
        p.lathe((x, 0.35, ROOF - 0.05), (0, 0, -1), [(0.075, 0, "iron"), (0.08, 0.05, "iron"), (0.066, 0.055, "glass"), (0, 0.075, "glass")], 12, "s")
    # the tail: half the plane and one fin
    p.group(G["tail"])
    prof = [(-6.62, 0.0), (-6.66, 0.05), (-6.84, 0.08), (-7.30, 0.06), (-7.66, 0.022), (-7.66, -0.022), (-7.30, -0.06), (-6.84, -0.08), (-6.66, -0.05)]
    p.loft([[(a, yy, 2.95 + b) for a, b in prof] for yy in (0.0, 2.02)], "plates")
    o = [(-6.28, 2.70), (-6.24, 3.04), (-6.72, 4.06), (-6.86, 4.20), (-7.50, 4.20), (-7.62, 4.08), (-7.70, 2.92), (-7.60, 2.56), (-7.2, 2.44), (-6.52, 2.44)]
    c = (sum(a for a, _ in o) / 10, sum(b for _, b in o) / 10)
    sm = [(c[0] + (a - c[0]) * 0.85, c[1] + (b - c[1]) * 0.89) for a, b in o]
    p.loft([[(a, 2.04 + d, b) for a, b in q] for d, q in ((-0.075, sm), (-0.045, o), (0.045, o), (0.075, sm))], "plates")
    p.group(0)
    p.span((-6.6, 0.95, 2.62), (-6.95, 1.75, 2.92), 0.05, "iron", "s")
    p.rod((-7.66, 2.04, 3.9), (-7.72, 2.04, 3.9), 0.032, "glass", "s", 10)
    for z in (2.85, 3.75):
        p.rod((-7.16, 1.94, z), (-7.16, 2.14, z), 0.03, "steel", "d", 8)
    # the ramp's rams and the mouth's frame
    p.span((-5.62, 1.02, 2.50), (-5.95, 1.02, 1.60), 0.05, "iron", "s")
    p.box((-5.31, 1.11, 1.70), (0.06, 0.10, 1.80), "iron", bevel=0.008)
    return p


def belly(p, G):
    """The underside, the side the men see: plates bolted on in two rows with a rubbing strake between them (it slides on these when a skid is gone), the legs' mounting plates, ash and
    oil hatches, drains, rings to tie it down by, the bunkers' dump doors."""
    down = (0, 0, -1)
    p.group(G["belly"])
    xs = [4.34, 3.62, 2.98, 2.16, 1.26, 0.36, -0.42, -1.30, -2.16, -3.04, -3.76, -4.16]
    for k, (a, b) in enumerate(zip(xs, xs[1:])):
        for j, (y0, y1) in enumerate(((0.035, 0.585), (0.675, 1.205))):
            if (k, j) in ((2, 0), (7, 0)):
                continue   # the hatches are here
            z = "coat" if (k * 3 + j * 2) % 5 == 1 else "plates"
            ap.belly_plate(p, [(a - 0.02, y0, 0.58), (a - 0.02, y1, 0.58), (b + 0.02, y1, 0.58), (b + 0.02, y0, 0.58)], down, z, 0.020 + 0.006 * ((k + j) % 2), 3 if a - b > 0.7 else 2)
    # thick plates under the nose, where what is thrown up hits first
    for a, b in ((6.10, 5.14), (5.08, 4.40)):
        za, zb = hull_at(a)[1], hull_at(b)[1]
        ap.belly_plate(p, [(a, 0.04, za), (a, hull_at(a)[0] - 0.36, za), (b, hull_at(b)[0] - 0.36, zb), (b, 0.04, zb)], (0.07, 0, -1), "plates", 0.030, 4)
    p.group(0)
    for x0, x1 in ((4.30, 0.10), (-0.10, -4.14)):
        p.box(((x0 + x1) / 2, 0.63, 0.552), (x0 - x1, 0.055, 0.058), "iron", bevel=0.010)
    for x in (3.30, 0.0, -3.40):   # what the legs are bolted to
        p.box((x, 0.955, 0.548), (0.40, 0.34, 0.030), "iron", bevel=0.008)
        for dx in (-0.15, 0.15):
            p.bolts((x + dx, 0.82, 0.534), (x + dx, 1.10, 0.534), down, 3, "steel", 0.021, 0.018)
    ap.hatch(p, (2.57, 0.31, 0.578), down, (0.62, 0.44))
    ap.hatch(p, (-1.73, 0.31, 0.578), down, (0.62, 0.44))
    for x in (2.05, -0.05, -2.6):
        ap.drain(p, (x, 0.50, 0.558), down)
    for x in (3.98, -3.95):
        ap.tie_ring(p, (x, 0.95, 0.556), down)
    for x in (3.05, -3.25):   # the bunkers' dump doors: burning coal is let go here
        ap.hatch(p, (x, 1.50, 0.66), down, (0.86, 0.19))


def middle(p):
    """What stands on the middle line or on one side only."""
    for f in (PILOT, MATE):
        ap.seat(p, f, 1, 0.84)
        ap.stick(p, f + Vector((0.36, 0, 0)), f + Vector((0.295, 0, 0.40)), f + Vector((0.28, 0, 0.50)), f + Vector((0.275, 0, 0.61)), 0.017)
        y = 0.325                                                                                # the lever is at the left hand of both, or the mate's knee is on it and his fist on nothing
        p.rod((f.x + 0.36, f.y + y, f.z), (f.x + 0.28, f.y + y, f.z + 0.50), 0.018, "steel", "s", 8)
        p.rod((f.x + 0.28, f.y + y, f.z + 0.49), (f.x + 0.275, f.y + y, f.z + 0.61), 0.024, "wood", "s", 8)
        for y, z, r in ((-0.24, 0.66, 0.06), (0.0, 0.68, 0.075), (0.24, 0.66, 0.06), (-0.14, 0.50, 0.045), (0.14, 0.50, 0.045)):
            p.lathe((6.10, f.y + y, f.z + z), (-1, 0, 0), [(r, 0, "brass"), (r, 0.016, "brass"), (r * 0.82, 0.016, "glass"), (0, 0.010, "glass")], 12, "s")
    p.box((6.15, 0, 1.58), (0.08, 2.0, 0.44), "iron", bevel=0.012)
    p.box((5.75, 0, 1.28), (0.70, 0.22, 0.50), "iron", bevel=0.012)
    for k in range(4):
        p.rod((5.95 - 0.13 * k, 0, 1.53), (5.98 - 0.13 * k, 0, 1.68), 0.012, "orange" if k == 3 else "steel", "s", 6)
    # the winch's frame on the front wall, its cable along the roof to the rail over the ramp
    for y in (-0.36, 0.36):
        p.box((WINCH.x, y, WINCH.z - 0.22), (0.34, 0.04, 0.72), "iron", bevel=0.008)
    p.rod((WINCH.x - 0.05, 0.05, WINCH.z + 0.17), (3.90, 0.05, ROOF - 0.12), 0.012, "steel", "d", 6)
    p.rod((3.90, 0.05, ROOF - 0.12), (-6.0, 0.0, ROOF - 0.10), 0.012, "steel", "d", 6)
    p.box((-3.4, 0, ROOF - 0.05), (6.0, 0.10, 0.10), "iron", bevel=0.010)
    p.box((HOOK.x, 0, ROOF - 0.10), (0.26, 0.18, 0.10), "iron", bevel=0.012)
    # the nose's number, the towing eye, the probe; the orange plate on the roof; hatches; the wireless mast
    p.box((7.29, 0, 1.60), (0.02, 0.56, 0.29), "panel", bevel=0.004)
    p.bolts((7.298, -0.25, 1.48), (7.298, 0.25, 1.48), (1, 0, 0), 2, "steel", 0.013, 0.008)
    p.rod((7.1, -0.30, 1.02), (7.1, -0.16, 1.02), 0.03, "iron", "s", 8)
    p.rod((7.0, 0.80, 1.90), (7.62, 0.84, 1.94), 0.015, "steel", "d", 8)
    p.box((0.0, 0, 3.036), (1.05, 0.48, 0.024), "accent", bevel=0.005)
    for x in (-0.42, 0.42):
        p.bolts((x, -0.18, 3.048), (x, 0.18, 3.048), (0, 0, 1), 3, "steel", 0.017)
    for x in (2.05, -2.35):
        p.lathe((x, 0, 3.015), "z", [(0.30, 0, "iron"), (0.30, 0.04, "iron"), (0.27, 0.055, "plates"), (0, 0.07, "plates")], 20)
        p.tube([(x + 0.10, -0.06, 3.07), (x + 0.10, -0.06, 3.12), (x + 0.10, 0.06, 3.12), (x + 0.10, 0.06, 3.07)], 0.012, "steel", "d", 6)
    p.rod((-3.0, -0.2, 3.02), (-3.2, -0.2, 3.95), 0.013, "iron", "d", 6)
    # the belly: keel plates, the clinker chute
    p.box((0.1, 0, 0.560), (8.4, 0.050, 0.044), "iron", bevel=0.008)
    p.box((CLINKER.x - 0.46, 0, 0.60), (0.03, 0.36, 0.05), "iron", "s")


def arm(G, key):
    """A left arm: collar, boom, ring, spokes, the gearbox under the hub. At rest the fan looks straight up."""
    p = Part("arm")
    a = ARMS[key]
    hub = a + Vector((0, OUT, 0))
    p.lathe(a, "y", [(0, 0.035, "iron"), (0.22, 0.035, "iron"), (0.22, 0.12, "iron"), (0.19, 0.13, "iron")], 22)
    for k in range(8):
        t = 2 * math.pi * k / 8
        p.rod(a + Vector((0.18 * math.cos(t), 0.12, 0.18 * math.sin(t))), a + Vector((0.18 * math.cos(t), 0.15, 0.18 * math.sin(t))), 0.017, "steel", "d", 6)
    p.loft([[(a.x + x * k, y, a.z + z * k) for x, z in ((0.22, 0), (0.15, 0.13), (-0.15, 0.13), (-0.24, 0), (-0.15, -0.13), (0.15, -0.13))] for y, k in ((a.y + 0.13, 0.9), (hub.y - R_IN - 0.08, 1.3))], "plates")
    ap.ring(p, hub, R_OUT, R_IN, HIGH, G["ring"], 48)
    z = -0.17
    for ang, w in ((-90, 0.16), (30, 0.10), (150, 0.10)):
        t = math.radians(ang)
        d, n = Vector((math.cos(t), math.sin(t), 0)), Vector((-math.sin(t), math.cos(t), 0))
        rings = []
        for r, k in ((0.16, 1.25), (R_IN + 0.06, 1.0)):
            c = hub + d * r + Vector((0, 0, z))
            rings.append([c + n * (w * k * u) + Vector((0, 0, v * k)) for u, v in ((0.5, 0.02), (0.28, 0.075), (-0.28, 0.075), (-0.5, 0.02), (-0.36, -0.06), (0.36, -0.06))])
        p.loft(rings, "plates")
    p.lathe(hub, "z", [(0, -0.40, "iron"), (0.10, -0.395, "iron"), (0.19, -0.33, "iron"), (0.215, -0.22, "iron"), (0.215, -0.09, "iron"), (0.19, -0.075, "iron"), (0, -0.074, "iron")], 18)
    for k in range(6):
        t = math.radians(60 * k + 30)
        d = Vector((math.cos(t), math.sin(t), 0))
        p.box(hub + d * (R_OUT + 0.012) + Vector((0, 0, 0.02)), (0.03, 0.13, 0.42), "iron", bevel=0.006, rot=Matrix.Rotation(t, 3, "Z"))
    p.rod(hub + Vector((0, R_OUT - 0.01, 0.12)), hub + Vector((0, R_OUT + 0.05, 0.12)), 0.045, "glass", "s", 12)
    return p


def fan(key):
    return ak.move(ap.blades(6, 0.17, R_IN - 0.035, 0.40, 1, 0.045).finish(), Matrix.Translation(ARMS[key] + Vector((0, OUT, FAN_Z))))


def door():
    """The left door, shut: it hangs outside on its rails and slides back. The medics' white square and orange hand are painted on it."""
    p = Part("door")
    y = 1.492
    x0, x1 = DOOR[0] + 0.05, DOOR[1] - 0.05
    p.box(((x0 + x1) / 2, y, 1.67), (x0 - x1, 0.034, 1.82), "plates", bevel=0.007)
    p.box(((x0 + x1) / 2, y - 0.024, 1.67), (x0 - x1 - 0.14, 0.018, 1.66), "bone", bevel=0.004)
    for x in (x0 - 0.06, 0, x1 + 0.06):
        p.box((x, y - 0.036, 1.67), (0.05, 0.03, 1.74), "iron", "s")
    for x in (x0 - 0.22, x1 + 0.22):
        p.box((x, y + 0.030, 2.60), (0.16, 0.05, 0.12), "iron", bevel=0.008)
        p.box((x, y + 0.026, 0.74), (0.16, 0.04, 0.08), "iron", bevel=0.006)
    p.box((x0 - 0.14, y + 0.030, 1.50), (0.05, 0.03, 0.26), "steel", bevel=0.005)
    p.rod((x1 + 0.17, y + 0.015, 2.10), (x1 + 0.17, y + 0.03, 2.10), 0.10, "glass", "s", 14)
    return p


def ramp():
    """The ramp, shut: the sloping underside of the tail. Treads, two side rails, a claw's lip."""
    p = Part("ramp")
    d = Vector((-1.66, 0, 1.60)).normalized()
    n = Vector((d.z, 0, -d.x)).normalized()          # into the hold when shut (up when it lies down)
    if n.x < 0:
        n = -n
    ln = 2.26
    m = Matrix((d, Vector((0, 1, 0)).cross(d).cross(d).normalized() * 0 + Vector((0, 1, 0)), n)).transposed()

    def at(s, y, h):
        return RAMP + d * s + Vector((0, y, 0)) + n * h
    p.box(at(ln / 2, 0, -0.005), (ln, 2.06, 0.05), "plates", bevel=0.008, rot=m)
    p.box(at(ln / 2, 0, 0.030), (ln - 0.12, 1.90, 0.020), "bone", bevel=0.004, rot=m)
    for k in range(11):
        p.box(at(0.18 + 0.19 * k, 0, 0.046), (0.045, 1.80, 0.014), "iron", "s", m)
    for y in (-1.0, 1.0):
        p.box(at(ln / 2, y, 0.06), (ln - 0.04, 0.05, 0.11), "iron", bevel=0.008, rot=m)
        p.box(at(ln / 2, y * 0.5, -0.045), (ln - 0.2, 0.10, 0.04), "iron", bevel=0.008, rot=m)
    for y in (-0.85, -0.28, 0.28, 0.85):
        p.rod(at(0, y - 0.10, 0), at(0, y + 0.10, 0), 0.034, "steel", "s", 10)
    for s0, s1 in ((0.10, 0.78), (0.82, 1.50), (1.54, 2.20)):   # plates bolted under it: it is dropped on stones
        for y0, y1 in ((-0.94, -0.57), (-0.43, 0.43), (0.57, 0.94)):
            ap.belly_plate(p, [at(s0, y0, -0.030), at(s0, y1, -0.030), at(s1, y1, -0.030), at(s1, y0, -0.030)], -n, "coat" if (s0 < 0.2) == (y0 > 0) else "plates", 0.012, 2, edge=0.004)
    p.box(at(ln + 0.03, 0, -0.012), (0.10, 1.96, 0.022), "steel", bevel=0.005, rot=m)
    return p


def winch():
    p = Part("winch")
    p.lathe(WINCH, "y", [(0, -0.33, "iron"), (0.20, -0.33, "iron"), (0.20, -0.30, "iron"), (0.115, -0.295, "steel")] + [(0.135 + 0.010 * (k % 2), -0.28 + 0.56 * k / 22, "steel") for k in range(23)] + [(0.115, 0.295, "iron"), (0.20, 0.30, "iron"), (0.20, 0.33, "iron"), (0, 0.33, "iron")], 20)
    for k in range(4):
        t = math.pi / 2 * k
        p.rod(WINCH + Vector((0.15 * math.cos(t), 0.325, 0.15 * math.sin(t))), WINCH + Vector((0.15 * math.cos(t), 0.37, 0.15 * math.sin(t))), 0.02, "steel", "s", 8)
    return p


def gun_arm():
    """The arm on the post in the door: at 0 it points ahead. It carries the gun out past the door's edge and back in behind it."""
    p = Part("gun_arm")
    o = POST
    d = SWING.normalized()
    n, long = Vector((-d.y, d.x, 0)), SWING.length

    def at(x, y, z):
        return o + d * x + n * y + Vector((0, 0, z))
    p.lathe(o + Vector((0, 0, -0.41)), "z", [(0.048, 0, "iron"), (0.072, 0, "iron"), (0.072, 0.11, "iron"), (0.052, 0.12, "steel"), (0, 0.122, "steel")], 14)
    p.prism([at(*v) for v in ((0.05, -0.040, -0.382), (long - 0.04, -0.030, -0.352), (long - 0.04, 0.030, -0.352), (0.05, 0.040, -0.382))],
            [at(*v) for v in ((0.05, -0.040, -0.290), (long - 0.04, -0.030, -0.290), (long - 0.04, 0.030, -0.290), (0.05, 0.040, -0.290))], "iron", bevel=0.006)
    p.lathe(o + SWING + Vector((0, 0, -0.365)), "z", [(0, 0, "iron"), (0.055, 0, "iron"), (0.058, 0.10, "iron"), (0.045, 0.14, "iron"), (0.045, 0.245, "steel"), (0, 0.245, "steel")], 14)   # the arm lies low, clear of the shield of a gun pointed down
    p.rod(at(0.12, -0.03, -0.335), at(0.12, -0.10, -0.335), 0.012, "steel", "s", 6)   # the pin that locks it, in or out
    p.lathe(at(0.12, -0.10, -0.335), -n, [(0, 0, "orange"), (0.022, 0.004, "orange"), (0.022, 0.02, "orange"), (0, 0.026, "orange")], 8, "s")
    return p


CABLE_TOP = HOOK + Vector((0, 0, 0.04))


def cable():
    """Eight metres of wire hanging from the rail's end, six strands twisted: drawn shorter by squeezing it along its length, as the ropes are."""
    p = Part("cable")
    rings = []
    for i in range(49):
        d = ROPE_LONG * i / 48
        rings.append([CABLE_TOP + Vector((math.cos(d * 5 + math.pi * j / 3), math.sin(d * 5 + math.pi * j / 3), 0)) * (0.0155 if j % 2 else 0.0125) - Vector((0, 0, d)) for j in range(6)])
    p.loft(rings, "steel", "s")
    return p


def hook():
    """The hook on its block, under the rail's end; it hangs on the cable."""
    p = Part("hook")
    p.box(HOOK + Vector((0, 0, -0.06)), (0.10, 0.17, 0.20), "iron", bevel=0.02)
    p.rod(HOOK + Vector((0, -0.10, -0.05)), HOOK + Vector((0, 0.10, -0.05)), 0.03, "steel", "s", 10)
    p.strip(HOOK + Vector((0.052, -0.07, -0.06)), HOOK + Vector((0.052, 0.07, -0.06)), (1, 0, 0), 0.003, 0.08, "orange", "s")
    pts = [HOOK + Vector((0, 0.11 * math.sin(math.radians(a)) + 0.02, -0.30 - 0.10 * math.cos(math.radians(a)) * -1 - 0.10)) for a in range(-20, 235, 25)]
    p.tube([HOOK + Vector((0, 0, -0.15)), HOOK + Vector((0, 0, -0.24))] + [HOOK + Vector((0, 0.085 * math.sin(math.radians(a)), -0.33 + 0.085 * math.cos(math.radians(a)))) for a in range(30, 290, 32)], 0.026, "steel", "s", 10)
    return p


ROPE_LONG = 8.0


def rope():
    """Eight metres of rope as thick as a wrist hanging straight from its drum's end, a knot every half metre (men with 45 kg on them can't hold a smooth one). Drawn shorter,
    while it runs out, by squeezing it along its length; the weight is a piece of its own."""
    p = Part("rope")
    x, y, z = ROPES[0]
    rings, down = [], []
    for i in range(16):
        down += [(0.5 * i + 0.02, 1.0), (0.5 * i + 0.21, 1.0), (0.5 * i + 0.235, 1.75), (0.5 * i + 0.265, 1.95), (0.5 * i + 0.295, 1.7), (0.5 * i + 0.32, 1.0)]
    for d, k in down + [(ROPE_LONG, 1.0)]:
        turn = d * 7.0
        rings.append([Vector((x, y, z - d)) + Vector((math.cos(turn + 2 * math.pi * j / 6), math.sin(turn + 2 * math.pi * j / 6), 0)) * k * (0.029 if j % 2 else 0.022) for j in range(6)])
    p.loft(rings, "rope", "s")
    return p


def rope_end():
    p = Part("rope_end")
    x, y, z = ROPES[0]
    p.lathe((x, y, z), (0, 0, -1), [(0, -0.05, "rope"), (0.034, -0.05, "rope"), (0.040, 0.0, "iron"), (0.052, 0.01, "iron"), (0.052, 0.20, "iron"), (0.035, 0.235, "iron"), (0, 0.24, "iron")], 12, "s")
    for k in range(7):
        t = 2 * math.pi * k / 7
        p.rod((x + 0.02 * math.cos(t), y + 0.02 * math.sin(t), z - 0.23), (x + 0.05 * math.cos(t), y + 0.05 * math.sin(t), z - 0.34), 0.008, "rope", "d", 5)
    return p


def clinker_flap():
    p = Part("clinker")
    p.box((CLINKER.x - 0.21, 0, CLINKER.z - 0.012), (0.42, 0.32, 0.022), "iron", bevel=0.005)
    p.hinge((CLINKER.x, 0, CLINKER.z), "y", 0.30, 0.020)
    return p


def groups():
    g = ak.group
    return {"hull": g(kind="hull", xs=[6.5, 5.14, 4.42, 3.3, 2.2, 1.18, 0.0, -1.18, -2.2, -3.2, -4.2, -5.24, -6.1, -6.9], zs=[1.30, 1.80, 2.46], ys=[0.0, 0.80]),
            "hold": g(kind="hull", xs=[3.5, 2.4, 1.2, 0.0, -1.2, -2.4, -3.6, -4.8], zs=[1.72], ys=[0.0, 0.66]), "bunker": g(kind="hull", xs=[2.48, 3.52, -2.62, -3.78], zs=[], ys=[]),
            "engine_f": g(kind="spin", at=(4.10, 1.04, 3.16), n=5, xs=[0.22, -0.75]), "engine_b": g(kind="spin", at=(-4.10, 1.04, 3.16), n=5, xs=[0.22, -0.75]),
            "tail": g(kind="hull", xs=[-7.16], zs=[2.9, 3.5], ys=[1.1]), "belly": g(kind="hull", xs=[], zs=[], ys=[0.31, 0.94]), "ring": g(kind="ring", at=ARMS["f"] + Vector((0, OUT, 0)), n=12, zs=[-0.10, 0.17])}


def medic(p, n):
    """The white square on the doors."""
    return (p[:, 1] > 1.46) & (np.abs(n[:, 1]) > 0.8) & (np.abs(p[:, 0] - 0.0) < 0.50) & (np.abs(p[:, 2] - 1.68) < 0.50) & (p[:, 1] > 1.500)


def medic_hand(p, n):
    u, v = p[:, 0] * -1.0, p[:, 2] - 1.70
    return medic(p, n) & ap.hand((u, v), (0.0, 0.0), 1.12)


def marks(p, n):
    ay = np.abs(p[:, 1])
    band = (p[:, 0] < -5.52) & (p[:, 0] > -5.95) & (ay > 0.9) & (np.abs(n[:, 0]) < 0.7) & (p[:, 2] > 0.5) & (ay < 1.5)
    band |= (p[:, 0] < -5.52) & (p[:, 0] > -5.95) & (n[:, 2] > 0.5) & (p[:, 2] > 2.9) & (ay < 1.5)
    hub = np.array(ARMS["f"] + Vector((0, OUT, 0)), np.float32)
    q = p - hub
    a = np.degrees(np.arctan2(q[:, 1], q[:, 0]))
    r = np.hypot(q[:, 0], q[:, 1])
    lip = (r > R_OUT - 0.14) & (r < R_OUT + 0.02) & (p[:, 1] > 2.0) & (q[:, 2] > -0.22) & ((np.abs(a - 45) < 8) | (np.abs(a + 45) < 8) | (np.abs(a - 135) < 8) | (np.abs(a + 135) < 8))
    fin = (ay > 1.9) & (ay < 2.2) & (p[:, 0] < -6.2) & (p[:, 2] > 3.40) & (p[:, 2] < 3.74)
    return band | lip | fin


def stripe(p, n):
    ay = np.abs(p[:, 1])
    m = (p[:, 0] < -5.40) & (p[:, 0] > -5.50) & ((ay > 0.9) | (n[:, 2] > 0.5)) & (np.abs(n[:, 0]) < 0.7) & (ay < 1.5) & ((p[:, 2] > 2.9) | (ay > 1.2))
    m |= (ay > 1.9) & (ay < 2.2) & (p[:, 0] < -6.2) & (p[:, 2] > 3.28) & (p[:, 2] < 3.37)
    return m


def grey(p, n):
    ay = np.abs(p[:, 1])
    m = (p[:, 2] > 2.9) & (n[:, 2] > 0.4) & (ay < 1.2) & (((p[:, 0] > 1.18) & (p[:, 0] < 2.2)) | ((p[:, 0] < -2.2) & (p[:, 0] > -3.2)))
    m |= (ay > 1.40) & (ay < 1.46) & (p[:, 0] < 3.3) & (p[:, 0] > 2.2) & (p[:, 2] > 1.3) & (p[:, 2] < 1.8)
    m |= (ay > 1.40) & (ay < 1.46) & (p[:, 0] < -3.2) & (p[:, 0] > -4.2) & (p[:, 2] > 1.8) & (p[:, 2] < 2.46)
    return m


SOOT = [((2.80, 0.62, 3.55), (0.6, 0.70, 3.05), 0.55, 0.85, 0.75), ((-5.40, 0.62, 3.55), (-7.6, 0.7, 3.1), 0.55, 0.85, 0.95), ((3.6, 0.62, 3.2), (2.6, 0.62, 3.2), 0.30, 0.45, 0.9), ((-4.6, 0.62, 3.2), (-5.6, 0.62, 3.2), 0.30, 0.45, 0.9),
        ((-4.4, 0, 0.56), (-5.3, 0, 0.60), 0.30, 0.45, 0.95), ((4.0, 1.56, 1.26), (1.6, 1.60, 1.20), 0.16, 0.20, 0.7), ((-2.0, 1.56, 1.26), (-4.8, 1.60, 1.20), 0.16, 0.20, 0.7), ((-5.4, 1.9, 3.5), (-7.6, 2.0, 3.6), 0.4, 0.7, 0.4)]

# place, which way it faces, radius. None where a door slides over it, none on a pane.
HOLES = [((2.85, -1.452, 2.26), (0, -1, 0), 0.25), ((-4.75, 1.452, 1.72), (0, 1, 0), 0.32), ((0.95, -0.75, 3.03), (0, 0, 1), 0.30), ((-4.5, -1.452, 2.2), (0, -1, 0), 0.24), ((1.7, 0.35, 0.55), (0, 0, -1), 0.30), ((-3.7, -1.715, 0.92), (0, -1, 0), 0.17),
         ((5.6, 1.40, 1.36), (0.1, 1, 0), 0.27), ((-7.0, 2.125, 3.66), (0, 1, 0), 0.24), ((4.3, -1.04, 3.50), (0, -0.3, 1), 0.21)]
HITS = []


def body(state="whole"):
    G = groups()
    p = Part("mid")
    middle(p)
    left = side(G)
    belly(left, G)
    if state == "hurt":
        out, HITS[:] = br.pierce_all(ak.join([shell(G, whole=True), br.both(left), p], "hurt"), HOLES, 40)
        out.name = "lifter_hull"
        return out, G
    return ak.join([shell(G), ak.twin(left), p], "lifter_hull"), G


def pieces():
    hull, G = body()
    f = ARMS["f"]
    post = Matrix.Translation(POST)
    out = {"lifter_hull": {"obj": hull, "caps": (30000, 6200, 1000)}, "lifter_glass": {"obj": glass(), "caps": (800, 120)},
           "lifter_arm_l": {"obj": arm(G, "f"), "pivot": f, "caps": (3600, 700, 140), "mirror": "lifter_arm_r"}, "lifter_fan_l": {"obj": fan("f"), "pivot": f + Vector((0, OUT, FAN_Z)), "caps": (1300, 260, 70), "mirror": "lifter_fan_r"},
           "lifter_door_l": {"obj": door(), "pivot": (0, 1.492, 1.67), "caps": (500, 110, 24), "mirror": "lifter_door_r"}, "lifter_ramp": {"obj": ramp(), "pivot": RAMP, "caps": (2000, 260, 30)},
           "lifter_winch": {"obj": winch(), "pivot": WINCH, "caps": (2200, 170, 40)}, "lifter_hook": {"obj": hook(), "pivot": HOOK, "caps": (500, 140)}, "lifter_cable": {"obj": cable(), "pivot": CABLE_TOP, "caps": (700, 100, 24)},
           "lifter_rope": {"obj": rope(), "pivot": ROPES[0], "caps": (1200, 420, 24)}, "lifter_rope_end": {"obj": rope_end(), "pivot": ROPES[0], "caps": (400, 80)}, "lifter_clinker": {"obj": clinker_flap(), "pivot": CLINKER, "caps": (300, 60)},
           "lifter_door_gun": {"obj": ak.move(ap.door_gun().finish(), post), "pivot": POST, "caps": (3600, 360, 90)}, "lifter_gun_arm": {"obj": gun_arm(), "pivot": POST, "caps": (600, 90, 24), "mirror": "lifter_gun_arm_r"}}
    return out


ORDER = ["lifter_hull", "lifter_glass", "lifter_arm_l", "lifter_fan_l", "lifter_door_l", "lifter_ramp", "lifter_winch", "lifter_hook", "lifter_cable", "lifter_rope", "lifter_rope_end", "lifter_clinker", "lifter_door_gun", "lifter_gun_arm"]


def share(i, c, n, zone):
    """How much of the picture a face gets: the nose, the sides, the doors, the ramp and the hold's floor most, what nobody sees little."""
    name = ORDER[i]
    if name != "lifter_hull":
        return {"lifter_arm_l": 0.80, "lifter_fan_l": 0.62, "lifter_door_gun": 0.62, "lifter_winch": 0.5, "lifter_glass": 0.6, "lifter_ramp": 1.45 if zone == "bone" else 0.9, "lifter_door_l": 0.6 if zone == "bone" else 1.1}.get(name, 0.8)
    if -5.45 < c.x < 4.3 and abs(c.y) < WALL + 0.02 and FLOOR - 0.01 < c.z < ROOF + 0.02:
        return 1.75 if zone == "bone" and n.z > 0.7 else 0.85 if n.z > 0.7 and c.z < FLOOR + 0.1 else 0.42
    if 4.2 < c.x < 6.85 and abs(c.y) < 1.2 and 0.9 < c.z < 2.85 and zone in ("bone", "iron", "canvas"):
        return 0.55
    return 0.72 if c.z > 3.0 else 1.0


SEED, NUMBER = 91, [0.0, 1.60, 0.48, 0.21]
HURT_CAPS, WRECK_CAPS = (26000, 6200, 1000), (24000, 6000, 1100)
HOW = {"soot": SOOT, "decals": [("coat", grey), ("band", marks), ("accent", stripe), ("white", medic), ("orange", medic_hand)], "leading": 0.30, "dust": 0.7, "scrapes": 1.0, "mud": 0.72, "share": share}
HURT = dict(HOW, worn=0.06)


def wreck():
    """Flat on its belly, the back broken behind the doors, the front left ring thrown clear, the others hanging, the roof burnt through and hanging in."""
    G = groups()
    p = Part("mid")
    middle(p)

    def burnt_out(c):
        return math.hypot(c.x - ROOF_HOLE.x, c.y) < 0.95 and c.z > 2.6
    q = side(G)
    belly(q, G)
    q, p = br.cut_big(q.finish(), roof_hole, burnt_out), br.cut_big(p.finish(), roof_hole, burnt_out)
    left, p, rp, one = ak.lay_out([ak.join([shell(G, burnt=True), q], "wl"), p, ramp(), ak.join([arm(G, "f"), fan("f")], "wa")], 1024, {"bone": 0.4, "iron": 0.85})
    hull = br.soften(ak.join([left, ak.mirrored(left, "wr"), p, rp], "w1"))
    br.sag(hull, ROOF_HOLE, (2.9, 1.35), 0.42, 2.45)
    ap.crumple(hull, 0.12, 1.0, 4)
    ap.crumple(hull, 0.26, 1.8, 9, lambda c: np.clip((c[:, 0] - 5.2) / 1.6, 0, 1))
    ap.bend(hull, (-1.6, 0, 0.6), (0, 1, 0), -13, (-1, 0, 0), 1.0)
    ap.bend(hull, (-1.6, 0, 1.6), (0, 0, 1), 10, (-1, 0, 0), 1.0)
    ak.move(hull, Matrix.Translation((0, 0, -0.62)) @ Matrix.Rotation(math.radians(-4), 4, "X") @ Matrix.Rotation(math.radians(3), 4, "Y"))
    rings = []
    for key, sgn, m in (("f", 1, Matrix.Translation((1.5, 2.6, -2.62)) @ Matrix.Rotation(math.radians(7), 4, "X")), ("f", -1, Matrix.Translation((-0.1, 0.10, -1.05)) @ Matrix.Rotation(math.radians(24), 4, "X")),
                        ("b", 1, Matrix.Translation((-0.1, -0.62, -1.0)) @ Matrix.Rotation(math.radians(-27), 4, "X")), ("b", -1, Matrix.Translation((0.1, -0.46, -1.02)) @ Matrix.Rotation(math.radians(23), 4, "X") @ Matrix.Rotation(math.radians(-5), 4, "Y"))):
        o = ak.copy_of(one, f"wa{key}{sgn}", Matrix.Translation(ARMS[key] - ARMS["f"]))
        if sgn < 0:
            o = ak.move(o, Matrix.Scale(-1, 4, (0, 1, 0)))
        ap.crumple(o, 0.12, 1.1, 5 + 7 * len(rings))
        a = ARMS[key]
        c = Vector((a.x, sgn * a.y, 0))
        o = ak.move(o, Matrix.Translation(c) @ m @ Matrix.Translation(-c)) if key == "b" or sgn < 0 else ak.move(o, m)
        rings.append(ak.tag(o, "bit", 1 + len(rings)))
    out = ak.join([hull] + rings, "lifter_wreck")
    for v in out.data.vertices:
        if v.co.z < -0.12:
            v.co.z = -0.12 + (v.co.z + 0.12) * 0.12
    return br.settle(out)


THROWN = {"debris_lifter_ring": lambda c, bit: bit == 1, "debris_lifter_tail": lambda c, bit: bit == 0 and c.x < -6.5 and c.z > 1.2 and abs(c.y) < 3.2}


GUN_TURN = (-70, 70)      # on the arm's end, the arm out: how far the gun turns before it meets the hull
GUN_LIMITS = {"rows": [{"arm": [-35, 10], "turn": [-30, 30], "lift": 0}], "ropes_down": [-70, 10],
              "_": "The gun's line is clear of our own rings when its turn is inside 'turn' (whatever the lift) or its lift is at or under 'lift' (whatever the turn), at every tilt of the fans' arms in 'arm'. With ropes let down the left gun keeps its turn inside 'ropes_down' (the right gun: the same, signs changed), or it fires through the men on them."}


def places():
    g = ak.game
    X, Y, Z = [1.0, 0.0, 0.0], [0.0, 1.0, 0.0], [0.0, 0.0, 1.0]

    def flip(v):
        v = Vector(v)
        return Vector((v.x, -v.y, v.z))

    def turn(piece, at, axis, lo, hi, what, **more):
        d = {"piece": piece, "at": g(Vector(at)), "axis": axis, "from": lo, "to": hi, "_": what}
        d.update(more)
        return d
    hub = Vector((0, OUT, FAN_Z))
    moving = {}
    for key, name in (("f", "front"), ("b", "back")):
        a = ARMS[key]
        moving[f"arm_l{key}"] = turn("lifter_arm_l", a, Z, -35, 10, f"the {name} left fan's arm; 0 blows straight down (hover), negative tilts it ahead")
        moving[f"arm_r{key}"] = turn("lifter_arm_r", flip(a), Z, -35, 10, f"the {name} right fan's arm")
        moving[f"fan_l{key}"] = turn("lifter_fan_l", hub, Y, 0, 360, "spins, about 800 turns a minute in the air", on=f"arm_l{key}", spins=1)
        moving[f"fan_r{key}"] = turn("lifter_fan_r", flip(hub), Y, 0, 360, "spins the other way", on=f"arm_r{key}", spins=-1)
    moving.update({
        "door_l": {"piece": "lifter_door_l", "at": g((0, 1.492, 1.67)), "slide": [-1.0, 0.0, 0.0], "from": 0, "to": 2.18, "_": "slides back (metres); shut at 0"},
        "door_r": {"piece": "lifter_door_r", "at": g((0, -1.492, 1.67)), "slide": [-1.0, 0.0, 0.0], "from": 0, "to": 2.18, "_": "as door_l"},
        "ramp": turn("lifter_ramp", RAMP, Z, 0, 120, "0 shut; 44 level; 63 its lip on the ground. 120 only in the air: it hangs down out of the hook's way"), "winch": turn("lifter_winch", WINCH, Z, 0, 360, "turns as the cable runs: 0.14 m of radius"),
        "hook": {"piece": "lifter_hook", "at": g(HOOK), "slide": [0.0, -1.0, 0.0], "from": 0, "to": 8.0, "_": "comes down (metres) on the cable from the rail's end over the ramp: 1.6 with the ramp at 63; further only in the air with the ramp at 120"},
        "clinker": turn("lifter_clinker", CLINKER, Z, 0, 65, "the flap in the belly drops open"),
        "door_arm_l": turn("lifter_gun_arm", POST, Y, 180, 90, "the left gun's arm: 180 stowed (the gun inside the door, along the hold), 90 swung out into the doorway", rest=180),
        "door_turn_l": turn(None, SWING, Y, GUN_TURN[0], GUN_TURN[1], "the left gun turns on its arm's end: 0 straight out to the left with the arm out, straight back along the hold with it stowed; positive toward the tail", on="door_arm_l", rest=0),
        "door_gun_l": turn("lifter_door_gun", (0, 0, 0), Z, -60, 15, "and lifts", on="door_turn_l", rest=0),
        "door_arm_r": turn("lifter_gun_arm_r", flip(POST), Y, -180, -90, "the right gun's arm: -180 stowed, -90 swung out", rest=-180),
        "door_turn_r": turn(None, flip(SWING), Y, -GUN_TURN[1], -GUN_TURN[0], "the right gun turns: 0 straight out with the arm out, negative toward the tail", on="door_arm_r", rest=0),
        "door_gun_r": turn("lifter_door_gun", (0, 0, 0), Z, -60, 15, "the same file", on="door_turn_r", rest=0)})
    x, y, zs = STRETCH
    order = [(v, s) for v in SEATS for s in (1, -1)]
    return {
        "_": "The Lifter Mach 1 (v0.3.10, tools/blender/build_air.py; GAME_BIBLE 8.55). Game axes: X front, Y up, Z right; metres; origin on the ground under its weight. Every piece is modelled at 0 with its origin at 'at': in the hull's frame, or in the frame of the piece named in 'on'. A piece with 'slide' moves along it in metres instead of turning. 'rest' is where it stands when nobody moves it (0 if not said).",
        "kind": "lifter", "size": {"long": 15.0, "wide": 11.0, "high": 4.2}, "middle": g((0, 0, 1.9)),
        "pieces": {"Hull": "lifter_hull", "Glass": "lifter_glass"},
        "glass": {"piece": "lifter_glass", "at": [0, 0, 0], "_": "The panes. Leave them out (or draw them clear) when near: the crew sit behind them."},
        "moving": moving,
        "ropes": [g((rx, s * ry, rz)) for s in (1, -1) for rx, ry, rz in ROPES],
        "rope": {"piece": "lifter_rope", "long": ROPE_LONG, "end": "lifter_rope_end", "_": "Four places, two over each door. Draw lifter_rope there with its Y scaled by the length let out over 8 m, and lifter_rope_end unscaled at its foot. Open the doors first. Not drawn when wound in: the drums show it."},
        "cable": {"piece": "lifter_cable", "at": g(CABLE_TOP), "long": ROPE_LONG, "hook": "hook", "_": "The wire the hook hangs on. Draw lifter_cable here with its Y scaled by the hook's slide over 8 m; not drawn at 0. It stays put: only the hook comes down."},
        "door_guns": {"stow": {"door_arm_l": 180, "door_turn_l": 0, "door_gun_l": 0, "door_arm_r": -180, "door_turn_r": 0, "door_gun_r": 0}, "out": {"door_arm_l": 90, "door_turn_l": 0, "door_gun_l": -12, "door_arm_r": -90, "door_turn_r": 0, "door_gun_r": -12},
                      "_": "Two poses for each side. The side doors may only shut with their gun stowed (arm, turn and lift all at 'stow'), and the gun may only swing out when its door is all the way back (2.18): open, swing out, fire; swing in, shut. A gun turns and lifts only with its arm out."},
        "gun_limits": GUN_LIMITS,
        "door_muzzle": {"on": ["door_gun_l", "door_gun_r"], "at": g((1.12, 0, 0.052))},
        "seats": [{"at": g((v, s * 0.93, FLOOR)), "face": [0.0, 0.0, 1.0 if s > 0 else -1.0], "seat": 0.44} for v, s in order],
        "seats_": "Twelve, from the front: the floor under the bench, left then right, each man looking at the middle. The last six (aft of the doors) are under the stretcher racks: with stretchers hung, only the first six are used.",
        "stretchers": [{"at": g((x, s * y, z)), "along": X} for z in zs for s in (1, -1)], "stretchers_": "Four racks, low ones first: where the middle of a stretcher's poles lies (2.6 m long, as the men's).",
        "crates": [g(c) for c in CRATES], "crates_": "Two places on the floor's rollers, the aft one first: the middle of a crate's underside.",
        "hold": {"from": g((-5.3, WALL, FLOOR)), "to": g((4.2, -WALL, ROOF))}, "ramp_foot": g((-7.4, 0, 0)), "door_out": [g((0, 1.9, 0)), g((0, -1.9, 0))],
        "clinker_at": g((CLINKER.x - 0.2, 0, 0.55)),
        "crew": [{"at": g(PILOT), "face": X, "seat": 0.43, "_": "the pilot: the floor under his seat; seat: the cushion's height over it"}, {"at": g((GUN.x, GUN.y - ap.GRIPS - ap.STANDS, FLOOR)), "face": [0.0, 0.0, -1.0], "kneels": False, "_": "the left door's gunner, 0.40 behind the grips, where his fists are (his gun swung out; the clip door_gun)"},
                 {"at": g((GUN.x, -GUN.y + ap.GRIPS + ap.STANDS, FLOOR)), "face": [0.0, 0.0, 1.0], "kneels": False, "_": "the right door's gunner"}, {"at": g(MATE), "face": X, "seat": 0.43, "_": "a second seat beside the pilot, empty with a crew of three"}],
        "wind": [{"on": f"arm_{'l' if s > 0 else 'r'}{k}", "at": g(hub if s > 0 else flip(hub)), "radius": R_IN} for k in "fb" for s in (1, -1)],
        "exhaust": [g((v - 1.36, s * 0.62, 3.62)) for v in (4.10, -4.10) for s in (1, -1)], "exhaust_dir": [-0.75, 0.66, 0.0], "smoke": {"at": g((-4.4, 0.8, 3.5))},
        "lamps": {"nose_l": g((7.15, 0.64, 1.35)), "nose_r": g((7.15, -0.64, 1.35)), "tail_l": g((-7.72, 2.04, 3.9)), "tail_r": g((-7.72, -2.04, 3.9)), "hold": [g((v, 0, ROOF - 0.12)) for v in (2.4, -1.3, -4.2)]},
        "contacts": [g((v, s * 1.16, 0)) for s in (1, -1) for v in (3.9, 0.0, -4.0)], "belly": 0.55,
        "variants": {"repaired": "lifter_hull", "damaged": "lifter_hull_damaged", "wreck": "lifter_wreck"},
        "bands": {"damaged": "the craft's own health share in the rules (craft.json)", "wreck": "lost: drawn where it came down"},
        "thrown": list(THROWN),
        "collision": [{"node": "Hull", "centre": g((-0.1, 0, 1.8)), "half": [7.2, 1.25, 1.45], "rotation": [0, 0, 0, 1]}, {"node": "Hull", "centre": g((4.1, 0, 3.0)), "half": [1.7, 0.33, 5.5], "rotation": [0, 0, 0, 1]},
                      {"node": "Hull", "centre": g((-4.1, 0, 3.0)), "half": [1.7, 0.33, 5.5], "rotation": [0, 0, 0, 1]}],
    }


SPIN = {"fan_lf": 11, "fan_rf": 40, "fan_lb": 25, "fan_rb": 5}
GUNS_OUT = {"door_arm_l": 90, "door_gun_l": -12, "door_arm_r": -90, "door_gun_r": -12}
OPEN = dict(SPIN, **GUNS_OUT, door_l=2.18, door_r=2.18, ramp=63)


def _hero(b, sc):
    b.stand("lifter", dict(OPEN, ramp=0))
    b.man((1.6, 4.6, 0), -110)
    b.camera((15.5, 12.0, 3.8), (0.9, 0.5, 1.9), 43)


def _side(b, sc):
    b.stand("lifter", dict(SPIN))
    b.man((-6.8, 3.2, 0), 90)
    b.sun(50)
    b.camera((0, 50, 2.1), (-0.2, 0, 2.1), wide=16.5)


def _front(b, sc):
    b.stand("lifter", dict(SPIN))
    b.camera((50, 0, 2.1), (0, 0, 2.1), wide=13)


def _top(b, sc):
    b.stand("lifter", dict(SPIN))
    b.camera((0, 0, 70), (0.001, 0, 0), wide=24)


def _belly(b, sc):
    r = b.stand("lifter", dict(OPEN, arm_lf=-15, arm_rf=-15, arm_lb=-15, arm_rb=-15), at=(0, 0, 25), roll=-16, pitch=-5, yaw=25)
    b.sun(-40)
    b.camera((12, -10, 15.5), (0, 0, 26.6), 44)


def _close(b, sc):
    b.stand("lifter", dict(OPEN, ramp=20))
    b.camera((4.4, 7.4, 2.3), (0.1, 0.9, 1.75), 42)


def _nose(b, sc):
    b.stand("lifter", dict(SPIN))
    b.camera((10.6, 4.6, 2.3), (5.6, 0.5, 1.75), 48)


def _hold(b, sc):
    b.stand("lifter", dict(OPEN, ramp=63))
    b.sun(170)
    b.camera((-9.6, 1.3, 2.0), (-4.2, 0.0, 1.25), 34)


def _hook(b, sc):
    b.stand("lifter", dict(OPEN, ramp=120, hook=3.2, arm_lf=0), at=(0, 0, 8))
    b.sun(150)
    b.camera((-14.5, 6.5, 7.4), (-4.9, 0.0, 8.3), 46)


def _hurt2(b, sc):
    b.stand("lifter", dict(SPIN), state="hurt")
    b.camera((-11.5, 7.2, 3.2), (-4.6, 1.2, 2.0), 52)


def _thrown(b, sc):
    for k, (n, z) in enumerate((("debris_lifter_tail", 1.0), ("debris_lifter_ring", 1.9))):
        o = b.ak.bring(n)
        o.matrix_world = Matrix.Translation((0.0, 2.4 - 4.8 * k, z)) @ Matrix.Rotation(math.radians(50 if k else 150), 4, "Z" if not k else "Y") @ o.matrix_world
    b.camera((9.5, 2.5, 4.2), (0, 0, 1.1), 42)


def _back(b, sc):
    b.stand("lifter", dict(OPEN))
    b.sun(150)
    b.camera((-12.5, 4.0, 2.6), (-3.0, 0.1, 1.75), 46)


def _hurt(b, sc):
    b.stand("lifter", SPIN, state="hurt")
    b.sun(-50)
    b.camera((9.5, -12.5, 4.6), (0.2, 0, 1.9), 46)


def _wreck(b, sc):
    b.ak.bring("lifter_wreck")
    b.camera((13.5, 11.0, 6.2), (0.2, 0.8, 0.7), 42)


AIR = dict(SPIN, arm_lf=-22, arm_rf=-22, arm_lb=-22, arm_rb=-22)


def _far(b, sc):
    b.far("lifter", dict(SPIN))


def _crew(b, sc):
    b.stand("lifter", dict(OPEN), glass=False)
    b.people("lifter")
    b.camera((5.6, 8.2, 2.5), (1.6, 0.4, 1.7), 40)


VIEWS = {"hero": _hero, "side": _side, "front": _front, "top": _top, "belly": _belly, "close": _close, "back": _back, "hurt": _hurt, "wreck": _wreck, "far": _far, "crew": _crew, "nose": _nose, "hold": _hold, "hook": _hook, "hurt2": _hurt2, "thrown": _thrown}
