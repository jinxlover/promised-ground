"""The Billygoat, our gunship (v0.3.10; GAME_BIBLE 8.55; E:/Dirtside-data/v0310-prep/20-aircraft-plan.md 2.2). Called by build_air.py.

11.0 m long (the chin gun's mouth to the fin), 9.5 m across the fans, 3.4 m tall. Origin on the ground under its weight, which hangs under the fans. A thin eight-sided body,
the gunner low in front and the pilot above and behind him, slits of thick glass on every side and one to look down through; two big ringed fans on arms that tilt, joined by one
shaft under a hump of sloped plate; two engines behind it, so either can turn both fans; one 30 mm gun on a ball under the chin with a lamp beside it; a gun in each open door;
a box of six rockets standing on each shoulder like a horn, over the gunners' heads; broad plank skids.
"""
import math

import numpy as np
from mathutils import Matrix, Vector

import air_break as br
import air_kit as ak
import air_parts as ap
from air_kit import Part, eight

HULL = [(4.35, 0.30, 1.22, 1.80, 0.13, 0.13), (4.10, 0.46, 1.04, 2.00, 0.20, 0.20), (3.20, 0.60, 0.90, 2.42, 0.25, 0.28), (2.00, 0.66, 0.88, 2.66, 0.26, 0.32), (0.40, 0.68, 0.88, 2.68, 0.26, 0.30),
        (-1.60, 0.66, 0.90, 2.62, 0.26, 0.30), (-2.70, 0.50, 1.14, 2.48, 0.20, 0.24), (-4.40, 0.30, 1.66, 2.34, 0.13, 0.14), (-5.60, 0.21, 1.90, 2.28, 0.09, 0.09)]
ARM = Vector((0.15, 1.05, 2.45))                    # where the left arm turns
HUB = Vector((0.15, 3.10, 2.45))                    # the middle of its ring
R_OUT, R_IN, HIGH = 1.65, 1.47, 0.62
FAN_Z = 0.07                                        # the blades' hub over the ring's middle
CHIN = Vector((3.72, 0.0, 0.97))
LAMP = Vector((3.05, -0.40, 0.90))
DOOR = (1.28, -0.16, 1.03, 2.28)                    # x from, x to, sill, head
POST = Vector((0.78, 0.56, 1.80))                   # the door gun's pivot
POD = Vector((0.25, 0.70, 3.205))                   # the rocket box's middle, on the shoulder: what it fires passes over the cockpit, the door guns and the fans
PILOT, GUNNER = Vector((1.95, 0.0, 1.10)), Vector((2.88, 0.0, 0.955))   # the roof stands 1.41 and 1.38 over these floors where their helmets are, and a little more
CLINKER = Vector((-2.95, 0.0, 1.215))


def hull_at(x):
    return ap.table(HULL, x)


def tubes():
    return [(dy, dz) for dz in (0.082, -0.082) for dy in (0.164, 0.0, -0.164)]


def shell(G):
    p = Part("hull_shell", G["hull"])
    p.loft([eight(x, w, zb, zt, cb, ct) for x, w, zb, zt, cb, ct in HULL], "plates")
    cuts = []
    c = Part("cock")
    c.loft([[(x, y, z) for y, z in ((-w + 0.20, zb), (w - 0.20, zb), (w, zb + 0.26), (w, zt - 0.24), (w - 0.24, zt), (-w + 0.24, zt), (-w, zt - 0.24), (-w, zb + 0.26))]
            for x, w, zb, zt in ((3.78, 0.42, 1.03, 2.09), (3.20, 0.53, 0.94, 2.37), (1.95, 0.59, 0.94, 2.60), (1.62, 0.59, 0.94, 2.60))], "bone")   # 4 to 6 cm inside the skin all round
    cuts.append(c)
    c = Part("cabin")
    c.box(((1.52 - 1.40) / 2, 0, 1.72), (2.92, 1.14, 1.40), "bone")
    cuts.append(c)
    c = Part("doors")
    x0, x1, z0, z1 = DOOR
    c.prism([(x0 - 0.1, -2, z0), (x1 + 0.1, -2, z0), (x1, -2, z0 + 0.12), (x1, -2, z1 - 0.16), (x1 + 0.16, -2, z1), (x0 - 0.16, -2, z1), (x0, -2, z1 - 0.16), (x0, -2, z0 + 0.12)],
            [(x0 - 0.1, 2, z0), (x1 + 0.1, 2, z0), (x1, 2, z0 + 0.12), (x1, 2, z1 - 0.16), (x1 + 0.16, 2, z1), (x0 - 0.16, 2, z1), (x0, 2, z1 - 0.16), (x0, 2, z0 + 0.12)], "iron")
    cuts.append(c)
    for x, z, sx, sy, sz in ((3.95, 2.03, 0.9, 0.56, 0.24), (2.95, 2.49, 0.70, 0.66, 0.16),            # ahead: the gunner's slit, the pilot's over his head
                             (3.25, 1.78, 0.74, 1.6, 0.20), (2.20, 2.12, 0.90, 1.6, 0.22)):            # to the sides
        w = Part("slit")
        w.box((x, 0, z), (sx, sy, sz), "iron")
        cuts.append(w)
    for s in (-1, 1):                                                                                   # and down, through the lower corners
        w = Part("slit")
        w.box((3.28, s * 0.465, 1.035), (0.62, 0.5, 0.16), "iron", rot=Matrix.Rotation(math.radians(-s * 45), 3, "X"))
        cuts.append(w)
    c = Part("chute")
    c.box((CLINKER.x - 0.22, 0, 1.36), (0.40, 0.30, 0.46), "iron")
    cuts.append(c)
    return ak.edges(ak.cut(p, cuts), 0.013)


def glass():
    p = Part("glass")

    def top(x):
        return hull_at(x)[2]
    for x0, x1, w, d in ((4.21, 4.10, 0.275, 0.045), (4.10, 3.80, 0.275, 0.045), (3.28, 2.58, 0.325, 0.028)):   # the last one is right over the gunner's helmet
        p.slab([(x0, -w, top(x0) - d), (x0, w, top(x0) - d), (x1, w, top(x1) - d), (x1, -w, top(x1) - d)], 0.035, "glass", up=(0.4, 0, 1))
    for s in (-1, 1):
        for x0, x1, z0, z1 in ((3.62, 2.88, 1.68, 1.88), (2.65, 1.75, 2.01, 2.23)):
            a, b = hull_at(x0)[0] - 0.035, hull_at(x1)[0] - 0.035
            p.slab([(x0, s * a, z0), (x1, s * b, z0), (x1, s * b, z1), (x0, s * a, z1)], 0.03, "glass", up=(0, s, 0))
        a = [Vector((x, s * (hull_at(x)[0] - 0.125 + d), hull_at(x)[1] + 0.125 + d)) + Vector((0, -s * 0.025, 0.025)) for x, d in ((3.59, -0.058), (2.97, -0.058), (2.97, 0.058), (3.59, 0.058))]
        p.slab(a, 0.03, "glass", up=(0, s, -1))
    return p


def hump(G):
    """The sloped plates over the gearboxes and the shaft between the fans."""
    p = Part("hump", G["hump"])

    def rib(y, x0, x1, z0, z1, flat):
        return [(x0, y, z0), (x0 - 0.10, y, z0 + 0.10), (x0 - (x0 - x1) * (0.5 - flat / 2), y, z1), (x1 + (x0 - x1) * (0.5 - flat / 2), y, z1), (x1 + 0.10, y, z0 + 0.10), (x1, y, z0)]
    p.loft([rib(-1.04, 0.62, -0.32, 2.16, 2.78, 0.32), rib(-0.74, 0.80, -0.50, 2.14, 2.94, 0.30), rib(-0.30, 1.02, -0.80, 2.2, 3.06, 0.30), rib(0.30, 1.02, -0.80, 2.2, 3.06, 0.30),
            rib(0.74, 0.80, -0.50, 2.14, 2.94, 0.30), rib(1.04, 0.62, -0.32, 2.16, 2.78, 0.32)], "plates")
    room = Part("room")                                                                        # nothing of it hangs into the cabin: it ends inside the roof's own plate, over the door gunner's head
    room.prism(*[[(x, y, z) for y, z in ((-0.585, 1.0), (0.585, 1.0), (0.585, 2.425), (0.50, 2.45), (-0.50, 2.45), (-0.585, 2.425))] for x in (-1.44, 1.56)], "iron")
    h = ak.edges(ak.cut(p, [room]), 0.014)
    q = Part("hump2")
    q.box((0.11, 0, 3.07), (0.56, 0.58, 0.022), "accent", bevel=0.005)                        # the orange plate
    q.bolts((0.34, -0.24, 3.08), (-0.12, -0.24, 3.08), (0, 0, 1), 3, "steel", 0.016)
    q.bolts((0.34, 0.24, 3.08), (-0.12, 0.24, 3.08), (0, 0, 1), 3, "steel", 0.016)
    for s in (-1, 1):
        for x in (0.78, -0.56):   # lifting eyes
            q.tube([(x, s * 0.16, 2.86), (x, s * 0.16, 2.97), (x, s * 0.26, 2.97), (x, s * 0.26, 2.86)], 0.016, "steel", "s", 8)
        q.lathe((ARM.x, s * 1.04, ARM.z), (0, s, 0), [(0.30, -0.03, "iron"), (0.30, 0.0, "iron"), (0.255, 0.02, "iron"), (0.235, 0.02, "steel"), (0, 0.022, "steel")], 24)   # the bearing the arm turns in
    return ak.join([h, q], "hump")


def engines(p, G, s):
    """One engine on the shoulder behind the hump: cowl, mouth with a grid, louvres, the pipe bent out and up."""
    at = Vector((-0.95, s * 0.50, 2.70))
    p.group(G["engine_l"])
    p.lathe(at, "x", [(0.0, -0.10, "dark"), (0.215, -0.10, "iron"), (0.225, 0.12, "steel"), (0.255, 0.16, "steel"), (0.285, 0.10, "plates"), (0.315, -0.12, "plates"), (0.325, -0.60, "plates"), (0.315, -1.15, "plates"),
                      (0.265, -1.55, "plates"), (0.20, -1.72, "iron"), (0.0, -1.74, "iron")], 24)
    p.group(0)
    for k in range(4):
        p.rod(at + Vector((0.13, (k - 1.5) * 0.10, -0.2)), at + Vector((0.13, (k - 1.5) * 0.10, 0.2)), 0.010, "iron", "s", 6)
    for x, r in ((-0.22, 0.322), (-1.08, 0.322)):
        p.lathe(at, "x", [(r - 0.02, x - 0.035, "iron"), (r + 0.018, x - 0.03, "iron"), (r + 0.018, x + 0.03, "iron"), (r - 0.02, x + 0.035, "iron")], 24)
    for k in range(6):
        p.box(at + Vector((-0.40 - 0.095 * k, s * 0.318, 0.02)), (0.062, 0.024, 0.20), "dark", "s", Matrix.Rotation(math.radians(s * 20), 3, "Z"))
    for a in (25, 60):
        d = Vector((0, s * math.sin(math.radians(a)), math.cos(math.radians(a))))
        p.box(at + Vector((-0.66, 0, 0)) + d * 0.330, (0.30, 0.13, 0.016), "coat", bevel=0.004, rot=Matrix.Rotation(math.radians(-s * a), 3, "X"))
    # the pipe: three stubs into a collector, bent out and up behind
    for k in range(3):
        x = -1.14 - 0.14 * k
        p.tube([at + Vector((x, s * 0.16, -0.18)), at + Vector((x - 0.02, s * 0.30, -0.23)), at + Vector((x - 0.12, s * 0.36, -0.21))], 0.045, "hot", "z", 8)
    p.tube([at + Vector((-1.10, s * 0.37, -0.21)), at + Vector((-1.55, s * 0.38, -0.20)), at + Vector((-1.80, s * 0.40, -0.10)), at + Vector((-1.98, s * 0.44, 0.08))], 0.088, "hot", "z", 14)
    e, d = at + Vector((-1.98, s * 0.44, 0.08)), Vector((-0.70, s * 0.16, 0.70)).normalized()
    p.lathe(e, d, [(0.088, -0.01, "hot"), (0.112, 0.02, "hot"), (0.118, 0.16, "hot"), (0.100, 0.17, "dark"), (0.085, 0.04, "dark"), (0, 0.03, "dark")], 14)
    p.tube([at + Vector((0.0, s * 0.10, -0.28)), at + Vector((-0.2, s * 0.30, -0.36)), at + Vector((-0.9, s * 0.30, -0.36)), at + Vector((-1.1, s * 0.12, -0.30))], 0.024, "brass", "s", 8)
    p.side_prism([(-0.75, 2.46), (-0.75, 2.62), (-2.45, 2.60), (-2.65, 2.36)], s * 0.50 - 0.16, s * 0.50 + 0.16, "plates", bevel=0.01)   # what it stands on


def pod(G, s=1):
    """Six rockets' tubes in a blunt box on a post and two braces, bolted through the sloped plate to the gearbox's own frame."""
    p = Part("pod", G["pod"])
    c = POD
    out = [(-0.255, -0.10), (-0.255, 0.10), (-0.19, 0.165), (0.19, 0.165), (0.255, 0.10), (0.255, -0.10), (0.19, -0.165), (-0.19, -0.165)]
    p.loft([[(c.x + x, s * (c.y + y * k), c.z + z * k) for y, z in out] for x, k in ((0.70, 0.94), (0.66, 1.0), (-0.60, 1.0), (-0.70, 0.86))], "plates")
    cuts = []
    for dy, dz in tubes():
        t = Part("tube")
        t.lathe((c.x + 0.72, s * (c.y + dy), c.z + dz), (-1, 0, 0), [(0, 0, "dark"), (0.066, 0, "dark"), (0.066, 1.20, "dark"), (0, 1.20, "dark")], 12)
        cuts.append(t)
    b = ak.edges(ak.cut(p, cuts), 0.010, 40)
    q = Part("stub")
    for dy, dz in tubes():
        q.lathe((c.x + 0.70, s * (c.y + dy), c.z + dz), "x", [(0.066, -0.02, "steel"), (0.066, 0.012, "steel"), (0.075, 0.012, "steel"), (0.075, -0.02, "steel")], 12, "s")
    q.loft([[(c.x + x * k - 0.09, s * (c.y + y), z) for x, y in ((0.20, 0.05), (0.15, 0.10), (-0.15, 0.10), (-0.20, 0.05), (-0.20, -0.05), (-0.15, -0.10), (0.15, -0.10), (0.20, -0.05))] for z, k in ((2.84, 1.0), (c.z - 0.15, 1.35))], "iron")
    for y in (-0.14, 0.14):
        q.span((0.52, s * (c.y + y), 2.57), (c.x + 0.50, s * (c.y + y), c.z - 0.15), 0.042, "iron", "s")
        q.span((-0.20, s * (c.y + y), 2.62), (c.x - 0.55, s * (c.y + y), c.z - 0.15), 0.042, "iron", "s")
    for x in (0.40, -0.40):
        q.box((c.x + x, s * c.y, c.z), (0.05, 0.526, 0.346), "iron", bevel=0.012)
        for y in (-0.15, 0.15):
            q.rod((c.x + x, s * (c.y + y), c.z + 0.17), (c.x + x, s * (c.y + y), c.z + 0.188), 0.018, "steel", "d", 6)
    q.tube([(c.x - 0.45, s * (c.y - 0.2), c.z - 0.13), (c.x - 0.62, s * (c.y - 0.26), c.z - 0.24), (-0.42, s * (c.y - 0.30), 2.86)], 0.013, "rubber", "s", 6)   # the firing wires
    return ak.join([b, q], "pod")


def skids(p, s=1):
    ap.skid(p, s * 0.98, -1.75, 2.15, 0.0, 0.17, legs=(1.75, -1.25), top=1.02, inner=0.56, curl=0.34)


def belly(p, G):
    """The left half of the underside: plates over the flat floor and the lower corners, the legs' mounting plates, a keel strake, hatches, drains, rings. Its gunners' feet are on it,
    and it is all the men under it ever see."""
    down = (0, 0, -1)
    p.group(G["belly"])

    def q(x0, x1, k):
        """Corners on the skin: k 0 the flat floor, 1 the lower corner."""
        def two(x):
            w, zb, zt, cb, ct = hull_at(x)
            return ((x, 0.035, zb), (x, w - cb - 0.015, zb)) if k == 0 else ((x, w - cb + 0.02, zb + 0.02), (x, w - 0.02, zb + cb - 0.02))
        (a, b), (c, d) = two(x0), two(x1)
        return [a, b, d, c]
    for i, (a, b) in enumerate(zip((2.88, 2.06, 1.22, 0.30, -0.62, -1.50), (2.10, 1.26, 0.34, -0.58, -1.46, -2.50))):
        if i != 1:
            ap.belly_plate(p, q(a, b, 0), (-0.1 * (i == 5), 0, -1), "coat" if i in (2, 4) else "plates", 0.020, 3)
    for i, (a, b) in enumerate(((2.86, 2.02), (1.50, 0.56), (0.52, -0.42), (-0.38, -1.02), (-1.50, -2.50))):
        ap.belly_plate(p, q(a, b, 1), (0, 1, -1), "coat" if i == 2 else "plates", 0.018, 3)
    for i, (a, b) in enumerate(((-3.55, -4.10), (-4.14, -4.80))):   # under the boom, where the cinders go by
        ap.belly_plate(p, [(a, 0.02, hull_at(a)[1]), (a, hull_at(a)[0] - hull_at(a)[3], hull_at(a)[1]), (b, hull_at(b)[0] - hull_at(b)[3], hull_at(b)[1]), (b, 0.02, hull_at(b)[1])], (0.3, 0, -1), "plates", 0.014, 2)
    p.group(0)
    for x in (1.75, -1.25):   # the legs' feet
        w, zb, zt, cb, ct = hull_at(x)
        c = Vector((x, w - cb / 2, zb + cb / 2))
        n = Vector((0, 1, -1)).normalized()
        m = Matrix((Vector((1, 0, 0)), n.cross(Vector((1, 0, 0))), n)).transposed()
        p.box(c + n * 0.016, (0.36, 0.30, 0.032), "iron", bevel=0.007, rot=m)
        for dx in (-0.14, 0.14):
            p.bolts(c + n * 0.032 + Vector((dx, -0.09, -0.09)), c + n * 0.032 + Vector((dx, 0.09, 0.09)), n, 3, "steel", 0.019, 0.016)
    ap.hatch(p, (1.64, 0.20, 0.884), down, (0.52, 0.27))
    for x in (2.48, -0.14):
        ap.drain(p, (x, 0.30, hull_at(x)[1] - 0.020), down)
    for x in (2.94, -1.94):
        ap.tie_ring(p, (x, hull_at(x)[0] - hull_at(x)[3] / 2 + 0.01, hull_at(x)[1] + hull_at(x)[3] / 2 - 0.01), (0, 1, -1))


def inside(p):
    ap.seat(p, PILOT, 1, 0.80)
    ap.seat(p, GUNNER, 1, 0.72)
    p.box((2.01, 0, 1.02), (0.92, 0.84, 0.16), "iron", bevel=0.01)
    for f, hood in ((PILOT, 0.60), (GUNNER, 0.56)):
        x = f.x + hood
        p.box((x, 0, f.z + 0.50), (0.06, 0.70, 0.32), "iron", bevel=0.012)
        for y, z, r in ((-0.22, 0.56, 0.055), (0.0, 0.56, 0.065), (0.22, 0.56, 0.055), (-0.12, 0.42, 0.04), (0.12, 0.42, 0.04)):
            p.lathe((x - 0.03, y, f.z + z), (-1, 0, 0), [(r, 0, "brass"), (r, 0.016, "brass"), (r * 0.82, 0.016, "glass"), (0, 0.010, "glass")], 12, "s")
        ap.stick(p, f + Vector((0.32, 0, 0.0)), f + Vector((0.275, 0, 0.40)), f + Vector((0.26, 0, 0.50)), f + Vector((0.255, 0, 0.60)))
        p.rod((f.x + 0.32, 0.33, f.z + 0.05), (f.x + 0.26, 0.33, f.z + 0.50), 0.016, "steel", "s", 8)
        p.rod((f.x + 0.26, 0.33, f.z + 0.48), (f.x + 0.255, 0.33, f.z + 0.60), 0.023, "wood", "s", 8)
    # the cabin: ribs, a bench across the back, belt boxes by each gun, straps, a lamp
    for x in (1.42, 0.55 - 0.85, -0.85):
        for s in (-1, 1):
            p.box((x, s * 0.545, 1.72), (0.05, 0.05, 1.38), "iron", "s")
        p.box((x, 0, 2.395), (0.05, 1.12, 0.05), "iron", "s")
    p.box((-1.16, 0, 1.40), (0.42, 1.0, 0.05), "iron", bevel=0.008)
    p.box((-1.15, 0, 1.445), (0.38, 0.94, 0.06), "canvas", bevel=0.015)
    for k, (x, y, z) in enumerate(((1.30, 0.30, 1.14), (1.30, -0.30, 1.14), (1.30, 0.30, 1.38), (-0.62, 0.36, 1.14), (-0.62, -0.36, 1.14))):
        p.box((x, y, z), (0.30, 0.19, 0.22), "olive", bevel=0.010)
        p.strip((x - 0.10, y, z + 0.11), (x + 0.10, y, z + 0.11), (0, 0, 1), 0.006, 0.05, "orange" if k % 2 else "white", "s")
    p.box((0.55, 0, 1.030), (1.36, 1.0, 0.018), "rubber", bevel=0.004)
    p.rod((0.4, 0, 2.40), (0.4, 0, 2.33), 0.06, "glass", "s", 12)


def outside(p, G):
    # the nose's number plate, two small lamps, a pipe for the wind's speed
    p.box((4.36, 0, 1.52), (0.02, 0.40, 0.21), "panel", bevel=0.004)
    for s in (-1, 1):
        p.lathe((4.16, s * 0.30, 1.26), (1, s * 0.25, -0.15), [(0.065, 0, "iron"), (0.072, 0.09, "iron"), (0.058, 0.095, "glass"), (0, 0.07, "glass")], 14)
        p.rod((3.95, s * 0.45, 1.72), (4.62, s * 0.50, 1.76), 0.012, "steel", "d", 6)
        # thick plates bolted on the cheeks and under the crew
        for x0, x1 in ((3.96, 3.30), (3.24, 1.50)):
            a, b = hull_at(x0)[0], hull_at(x1)[0]
            z0, z1 = 1.20, 1.60
            p.slab([(x0, s * (a + 0.026), z0 + 0.02 * (x0 > 3.5)), (x1, s * (b + 0.026), z0), (x1, s * (b + 0.026), z1 + (0.32 if x1 < 2 else 0)), (x0, s * (a + 0.026), z1 + (0.30 if x1 < 2 else 0))], 0.026, "plates", bevel=0.006, up=(0, s, 0))
        # rail over the door, the rolled curtain, the step under it, hand holds
        p.rod((1.42, s * 0.72, 2.36), (-0.30, s * 0.72, 2.36), 0.020, "iron", "s", 8)
        p.rod((1.30, s * 0.70, 2.30), (-0.18, s * 0.70, 2.30), 0.055, "canvas", "z", 10)
        for x in (1.0, 0.1):
            p.strip((x, s * 0.755, 2.36), (x, s * 0.755, 2.24), (0, s, 0), 0.004, 0.035, "canvas", "d")
        p.box((0.56, s * 0.79, 0.72), (0.70, 0.17, 0.028), "iron", bevel=0.005)
        for x in (0.28, 0.84):
            p.span((x, s * 0.79, 0.72), (x, s * 0.60, 0.98), 0.026, "iron", "s")
        p.box((0.56, s * 0.685, 1.02), (1.36, 0.05, 0.05), "iron", bevel=0.006)
        p.tube([(1.40, s * 0.70, 1.42), (1.40, s * 0.76, 1.46), (1.40, s * 0.76, 1.86), (1.40, s * 0.70, 1.90)], 0.013, "steel", "d", 6)
        # the gun's post
        p.rod((POST.x, s * POST.y, 1.02), (POST.x, s * POST.y, POST.z - 0.14), 0.045, "iron", "z", 12)
        p.lathe((POST.x, s * POST.y, 1.02), "z", [(0.12, 0, "iron"), (0.12, 0.025, "iron"), (0.05, 0.05, "iron")], 12)
        # back flank: a hatch, louvres, a step
        def on(x, z):
            return Vector((x, s * hull_at(x)[0], z))
        q = [on(-0.62, 1.86), on(-1.50, 1.86), on(-1.50, 2.22), on(-0.62, 2.22)]
        p.slab([v + Vector((0, s * 0.014, 0)) for v in q], 0.014, "coat", bevel=0.004, up=(0, s, 0))
        for x in (-0.75, -1.37):
            p.hinge(on(x, 2.22) + Vector((0, s * 0.018, 0)), "x", 0.10, 0.013)
        for k in range(5):
            p.box(on(-2.0 - 0.11 * k, 1.78) + Vector((0, s * 0.012, 0)), (0.07, 0.022, 0.24), "iron", "d", Matrix.Rotation(math.radians(s * 24), 3, "Z"))
    # the tail: plane with small cut-off ends, a tall fin, a hoop that keeps it off the ground
    p.group(G["tail"])
    prof = [(-4.72, 0.0), (-4.76, 0.04), (-4.90, 0.06), (-5.25, 0.045), (-5.55, 0.018), (-5.55, -0.018), (-5.25, -0.045), (-4.90, -0.06), (-4.76, -0.04)]
    p.loft([[(x, y, 2.10 + z) for x, z in prof] for y in (-1.45, -0.15, 0.15, 1.45)], "plates")
    for s in (-1, 1):
        o = [(-4.62, 1.92), (-4.62, 2.14), (-4.90, 2.52), (-5.56, 2.52), (-5.66, 2.40), (-5.66, 1.92), (-5.50, 1.82), (-4.78, 1.82)]
        c = (sum(a for a, _ in o) / 8, sum(b for _, b in o) / 8)
        sm = [(c[0] + (a - c[0]) * 0.84, c[1] + (b - c[1]) * 0.84) for a, b in o]
        p.loft([[(a, s * 1.47 + d, b) for a, b in q] for d, q in ((-0.055, sm), (-0.03, o), (0.03, o), (0.055, sm))], "plates")
    o = [(-4.10, 2.30), (-4.78, 3.28), (-4.92, 3.40), (-5.60, 3.40), (-5.74, 3.28), (-5.80, 2.30), (-5.62, 2.02), (-4.4, 2.1)]
    c = (sum(a for a, _ in o) / 8, sum(b for _, b in o) / 8)
    sm = [(c[0] + (a - c[0]) * 0.86, c[1] + (b - c[1]) * 0.90) for a, b in o]
    p.loft([[(a, d, b) for a, b in q] for d, q in ((-0.085, sm), (-0.05, o), (0.05, o), (0.085, sm))], "plates")
    p.group(0)
    p.rod((-5.78, 0, 3.2), (-5.84, 0, 3.2), 0.03, "glass", "s", 10)
    for z in (2.55, 3.1):
        p.rod((-5.25, -0.11, z), (-5.25, 0.11, z), 0.028, "steel", "d", 8)
    p.tube([(-4.9, 0.16, 1.82), (-5.15, 0.12, 1.36), (-5.45, 0.0, 1.28), (-5.15, -0.12, 1.36), (-4.9, -0.16, 1.82)], 0.024, "iron", "s", 8)
    p.rod((-3.2, 0, 2.42), (-3.35, 0, 3.02), 0.011, "iron", "d", 6)
    # belly: plates, the clinker chute's lip
    p.box((1.15, 0, 0.872), (3.4, 0.050, 0.052), "iron", bevel=0.008)                       # the keel strake
    p.box((-1.15, 0, 0.880), (1.0, 0.050, 0.052), "iron", bevel=0.008)
    p.box((CLINKER.x - 0.44, 0, 1.30), (0.03, 0.34, 0.06), "iron", "s")
    # what the ball and the lamp hang from
    p.lathe((CHIN.x, 0, CHIN.z + 0.02), "z", [(0.30, -0.07, "iron"), (0.33, -0.06, "iron"), (0.33, 0.0, "iron"), (0.28, 0.06, "iron")], 24)
    p.lathe((LAMP.x, LAMP.y, LAMP.z + 0.10), "z", [(0.09, -0.06, "iron"), (0.10, -0.05, "iron"), (0.10, 0.02, "iron"), (0.06, 0.05, "iron")], 12)


def arm(G):
    """The left arm: the collar it turns on, the boom, the ring, three spokes to the hub's gearbox. At rest the fan looks straight up."""
    p = Part("arm")
    a = Vector((0, 1, 0))
    p.lathe(ARM, a, [(0, 0.0, "iron"), (0.25, 0.0, "iron"), (0.25, 0.09, "iron"), (0.215, 0.10, "iron")], 24)
    for k in range(10):
        t = 2 * math.pi * k / 10
        p.rod(ARM + Vector((0.205 * math.cos(t), 0.095, 0.205 * math.sin(t))), ARM + Vector((0.205 * math.cos(t), 0.125, 0.205 * math.sin(t))), 0.018, "steel", "d", 6)
    p.loft([[(ARM.x + x * k, y, ARM.z + z * k - 0.04 * (y > 1.3)) for x, z in ((0.22, 0), (0.15, 0.14), (-0.15, 0.14), (-0.24, 0), (-0.15, -0.14), (0.15, -0.14))] for y, k in ((1.12, 0.95), (1.28, 1.05), (1.52, 1.25))], "plates")
    ap.ring(p, HUB, R_OUT, R_IN, HIGH, G["ring"], 48, band="plates")
    z = -0.17
    for ang, w in ((-90, 0.17), (30, 0.10), (150, 0.10)):
        t = math.radians(ang)
        d, n = Vector((math.cos(t), math.sin(t), 0)), Vector((-math.sin(t), math.cos(t), 0))
        rings = []
        for r, k in ((0.16, 1.25), (R_IN + 0.06, 1.0)):
            c = HUB + d * r + Vector((0, 0, z))
            rings.append([c + n * (w * k * u) + Vector((0, 0, v * k)) for u, v in ((0.5, 0.02), (0.28, 0.075), (-0.28, 0.075), (-0.5, 0.02), (-0.36, -0.06), (0.36, -0.06))])
        p.loft(rings, "plates")
    p.lathe(HUB, "z", [(0, -0.40, "iron"), (0.10, -0.395, "iron"), (0.19, -0.33, "iron"), (0.215, -0.22, "iron"), (0.215, -0.09, "iron"), (0.19, -0.075, "iron"), (0, -0.074, "iron")], 20)
    # bands on the ring: hoops of iron, the orange corner lamp, grab loops to tie it down by
    for k in range(6):
        t = math.radians(60 * k)
        d = Vector((math.cos(t), math.sin(t), 0))
        m = Matrix.Rotation(t, 3, "Z")
        p.box(HUB + d * (R_OUT + 0.012) + Vector((0, 0, 0.02)), (0.03, 0.13, 0.42), "iron", bevel=0.006, rot=m)
    p.rod(HUB + Vector((0, R_OUT - 0.01, 0.12)), HUB + Vector((0, R_OUT + 0.055, 0.12)), 0.045, "glass", "s", 12)
    p.tube([HUB + Vector((0.18, -1.80, 0.02)), HUB + Vector((0.18, -1.62, -0.16)), HUB + Vector((0.10, -1.0, -0.13)), HUB + Vector((0.06, -0.2, -0.13))], 0.018, "brass", "s", 6)
    return p


def fan():
    p = ap.blades(7, 0.17, R_IN - 0.035, 0.36, 1, 0.045)
    return ak.move(p.finish(), Matrix.Translation(HUB + Vector((0, 0, FAN_Z))))


def turret():
    """The ball under the chin: it turns about the upright; the gun's trunnions in its cheeks."""
    p = Part("turret")
    c = CHIN
    p.lathe(c, (0, 0, -1), [(0, 0.0, "iron"), (0.27, 0.0, "iron"), (0.28, 0.05, "iron"), (0.25, 0.07, "iron"), (0.20, 0.08, "iron"), (0, 0.08, "iron")], 24)
    for s in (-1, 1):
        p.loft([[(c.x + x, c.y + s * y, c.z - z) for x, z in ((0.19, 0.06), (0.17, 0.27), (0.07, 0.40), (-0.10, 0.40), (-0.20, 0.27), (-0.21, 0.06))] for y in (0.135, 0.195)], "plates")
        p.rod((c.x, s * 0.19, c.z - 0.27), (c.x, s * 0.225, c.z - 0.27), 0.07, "steel", "s", 14)
        for k in range(3):
            t = math.radians(90 + 120 * k)
            p.rod((c.x + 0.12 * math.cos(t), s * 0.195, c.z - 0.25 + 0.12 * math.sin(t)), (c.x + 0.12 * math.cos(t), s * 0.207, c.z - 0.25 + 0.12 * math.sin(t)), 0.014, "steel", "d", 6)
    return p


GUN = Vector((0.0, 0.0, -0.27))          # the trunnions in the turret's frame


def gun():
    """The 30 mm gun, lifting in the ball: breech, recoil sleeve, long barrel with a brake, the belt's chute bent up into the hull."""
    p = Part("gun")
    c = CHIN + GUN
    p.lathe(c, "y", [(0, -0.13, "iron"), (0.10, -0.13, "iron"), (0.165, -0.08, "iron"), (0.185, 0.0, "iron"), (0.165, 0.08, "iron"), (0.10, 0.13, "iron"), (0, 0.13, "iron")], 20)
    p.box(c + Vector((-0.20, 0, 0.0)), (0.34, 0.17, 0.18), "iron", bevel=0.012)
    p.lathe(c, "x", [(0.0, 0.10, "iron"), (0.085, 0.10, "iron"), (0.085, 0.42, "iron"), (0.070, 0.44, "steel"), (0.052, 0.46, "steel"), (0.050, 0.62, "steel"), (0.037, 0.65, "steel"), (0.034, 1.22, "steel"),
                     (0.052, 1.225, "steel"), (0.052, 1.40, "steel"), (0.045, 1.43, "steel"), (0.019, 1.43, "dark"), (0.017, 1.28, "dark"), (0, 1.28, "dark")], 16)
    for k in range(3):
        for s in (-1, 1):
            p.rod(c + Vector((1.26 + 0.045 * k, s * 0.045, 0)), c + Vector((1.26 + 0.045 * k, s * 0.0535, 0)), 0.013, "dark", "d", 6)
    for s in (-1, 1):
        p.rod(c + Vector((0.12, s * 0.10, 0.07)), c + Vector((0.50, s * 0.10, 0.07)), 0.022, "steel", "s", 8)
    p.box(c + Vector((0.30, 0, 0.075)), (0.06, 0.24, 0.035), "iron", "s")
    return p


def clinker_flap():
    p = Part("clinker")
    p.box((CLINKER.x - 0.21, 0, CLINKER.z + 0.055), (0.41, 0.29, 0.022), "iron", bevel=0.005, rot=Matrix.Rotation(math.radians(15.5), 3, "Y"))
    p.hinge((CLINKER.x, 0, CLINKER.z), "y", 0.28, 0.020)
    return p


def groups():
    g = ak.group
    return {"hull": g(kind="hull", xs=[3.95, 3.28, 2.75, 1.58, 1.40, -0.28, -1.0, -1.7, -2.35, -3.1, -3.8, -4.6], zs=[1.16, 1.64, 2.30], ys=[0.2]), "hump": g(kind="hull", xs=[0.11], zs=[], ys=[0.52, 0.74]),
            "engine_l": g(kind="spin", at=(-0.95, 0.50, 2.70), n=5, xs=[-0.55, -1.40]), "pod": g(kind="hull", xs=[0.25], zs=[], ys=[]), "belly": g(kind="hull", xs=[], zs=[], ys=[]), "tail": g(kind="hull", xs=[-5.25], zs=[2.75], ys=[0.8]),
            "ring": g(kind="ring", at=HUB, n=12, zs=[-0.10, 0.17])}


def marks(p, n):
    ay = np.abs(p[:, 1])
    band = (p[:, 0] < -3.42) & (p[:, 0] > -3.80) & (ay < 0.5) & (np.abs(n[:, 0]) < 0.6)
    fin = (ay < 0.12) & (p[:, 0] < -4.5) & (np.abs(n[:, 1]) > 0.7) & (p[:, 2] > 2.68) & (p[:, 2] < 3.24) & (p[:, 0] < -4.86) & (p[:, 0] > -5.66)
    num = ap.digits(-(p[:, 0] + 5.26) * np.sign(n[:, 1]), p[:, 2] - 2.96, "12", 0.30)
    # the rings: white across the outer front quarter, where the edge meets wire first
    q = p - np.array(HUB, np.float32)
    a = np.degrees(np.arctan2(q[:, 1], q[:, 0]))
    r = np.hypot(q[:, 0], q[:, 1])
    lip = (r > R_OUT - 0.14) & (r < R_OUT + 0.02) & (p[:, 1] > 1.4) & (q[:, 2] > -0.22) & ((np.abs(a - 45) < 8) | (np.abs(a + 45) < 8) | (np.abs(a - 135) < 8) | (np.abs(a + 135) < 8))
    return band | (fin & ~num) | lip


def stripe(p, n):
    ay = np.abs(p[:, 1])
    return ((p[:, 0] < -3.31) & (p[:, 0] > -3.40) & (ay < 0.5) & (np.abs(n[:, 0]) < 0.6)) | ((ay > 1.30) & (ay < 1.5) & (np.abs(p[:, 0] + 5.1) < 0.5) & (p[:, 2] > 2.36) & (p[:, 2] < 2.6))


def grey(p, n):
    ay = np.abs(p[:, 1])
    m = (p[:, 0] < -1.75) & (p[:, 0] > -2.4) & (p[:, 2] > 2.4)
    m |= (np.abs(p[:, 0] - 0.11) < 0.30) & (ay > 0.53) & (ay < 1.0) & (p[:, 2] > 2.6)
    return m


SOOT = [((-2.95, 0.95, 2.85), (-4.6, 0.75, 2.7), 0.55, 0.9, 0.9), ((-2.95, -0.95, 2.85), (-4.6, -0.75, 2.7), 0.55, 0.9, 0.9), ((-3.0, 0.25, 2.35), (-5.4, 0.1, 2.3), 0.30, 0.5, 0.75), ((-3.0, -0.25, 2.35), (-5.4, -0.1, 2.3), 0.30, 0.5, 0.75),
        ((-1.75, 0.70, 2.48), (-2.8, 0.80, 2.5), 0.22, 0.35, 0.9), ((-1.75, -0.70, 2.48), (-2.8, -0.80, 2.5), 0.22, 0.35, 0.9), ((0.98, 0.70, 3.2), (0.4, 0.70, 3.2), 0.28, 0.34, 0.7), ((-0.40, 0.70, 3.2), (-2.2, 0.62, 3.0), 0.36, 0.55, 0.9),
        ((-2.95, 0, 1.2), (-4.8, 0, 1.7), 0.26, 0.45, 0.95), ((5.1, 0, 0.7), (4.1, 0, 1.0), 0.2, 0.5, 0.45), ((HUB.x, HUB.y, 2.3), (HUB.x, HUB.y, 2.1), 0.5, 0.5, 0.4)]

# place, which way it faces, radius. None on a pane.
HOLES = [((2.35, -0.665, 1.52), (0, -1, 0), 0.24), ((-1.15, 0.685, 1.50), (0, 1, 0), 0.27), ((-2.35, 0.0, 2.55), (0, 0, 1), 0.17), ((0.62, -0.20, 0.85), (0, 0, -1), 0.17), ((-3.95, -0.345, 1.98), (0, -1, 0), 0.19),
         ((-5.08, -0.85, 2.16), (0, 0, 1), 0.17), ((-5.2, 0.092, 3.02), (0, 1, 0), 0.20), ((-1.5, 0.75, 2.85), (0, 0.85, 0.5), 0.20)]
HITS = []


def body(state="whole"):
    G = groups()
    skin = ak.join([shell(G), hump(G)], "half")
    p = Part("rest")
    inside(p)
    outside(p, G)
    e = Part("eng")
    engines(e, G, 1)
    skids(e, 1)
    belly(e, G)
    left = ak.join([e, pod(G, 1)], "left")
    if state == "hurt":
        out, HITS[:] = br.pierce_all(ak.join([skin, br.both(left), p], "hurt"), HOLES, 20)
        out.name = "billygoat_hull"
        return out, G
    return ak.join([ak.half(skin), p, ak.twin(left)], "billygoat_hull"), G


def pieces():
    hull, G = body()
    at = Matrix.Translation(Vector((POST.x, POST.y, POST.z)))
    return {"billygoat_hull": {"obj": hull, "caps": (21000, 5000, 800)}, "billygoat_glass": {"obj": glass(), "caps": (400,)},
            "billygoat_arm_l": {"obj": arm(G), "pivot": ARM, "caps": (4200, 900, 170), "mirror": "billygoat_arm_r"}, "billygoat_fan_l": {"obj": fan(), "pivot": HUB + Vector((0, 0, FAN_Z)), "caps": (1400, 380, 90), "mirror": "billygoat_fan_r"},
            "billygoat_turret": {"obj": turret(), "pivot": CHIN, "caps": (900, 170, 40)}, "billygoat_gun": {"obj": gun(), "pivot": CHIN + GUN, "caps": (1400, 240, 40)},
            "billygoat_lamp": {"obj": ak.move(ap.lamp(0.15).finish(), Matrix.Translation(LAMP)), "pivot": LAMP, "caps": (1100, 180, 30)},
            "billygoat_door_gun": {"obj": ak.move(ap.door_gun().finish(), at), "pivot": POST, "caps": (3600, 360, 90)}, "billygoat_clinker": {"obj": clinker_flap(), "pivot": CLINKER, "caps": (300, 60)}}


SEED, NUMBER = 71, [0.0, 1.52, 0.34, 0.15]
HURT_CAPS, WRECK_CAPS = (20000, 5000, 800), (17000, 5000, 800)
HOW = {"soot": SOOT, "decals": [("coat", grey), ("band", marks), ("accent", stripe)], "leading": 0.30, "dust": 0.7, "scrapes": 0.9, "mud": 0.70}
HURT = dict(HOW, worn=0.06)


def wreck():
    """On its side-slip where it fell: skids folded under, one ring torn open and thrown ahead, the other dug in, the tail snapped down, the inside burnt out."""
    G = groups()
    p = Part("rest")
    inside(p)
    outside(p, G)
    e = Part("eng")
    engines(e, G, 1)
    k = Part("sk")
    skids(k, 1)
    belly(e, G)
    left, p, g, a1, k = ak.lay_out([ak.join([ak.half(ak.join([shell(G), hump(G)], "h0")), e, pod(G, 1)], "wl"), p, ak.join([turret(), gun()], "wg"), ak.join([arm(G), fan()], "wa"), k], 1024, {"bone": 0.4, "iron": 0.85})
    hull = ak.join([left, ak.mirrored(left, "wr"), p], "w1")
    ak.move(g, Matrix.Translation(CHIN) @ Matrix.Rotation(math.radians(38), 4, "Z") @ Matrix.Rotation(math.radians(14), 4, "Y") @ Matrix.Translation(-CHIN + Vector((0, 0, 0.16))))
    hull = br.soften(ak.join([hull, g], "w1"))
    ap.crumple(hull, 0.09, 1.4, 4)
    ap.crumple(hull, 0.18, 2.0, 9, lambda c: np.clip((c[:, 0] - 2.9) / 1.2, 0, 1) * np.clip((2.2 - c[:, 2]) / 1.2, 0, 1))
    ap.bend(hull, (-2.6, 0, 1.4), (0, 1, 0), -24, (-1, 0, 0), 0.8)
    ap.bend(hull, (-2.6, 0, 1.6), (0, 0, 1), -17, (-1, 0, 0), 0.8)
    ak.move(hull, Matrix.Translation((0, 0, -0.80)) @ Matrix.Rotation(math.radians(13), 4, "X") @ Matrix.Rotation(math.radians(5), 4, "Y"))
    b1 = ak.mirrored(a1, "wb")
    ap.crumple(a1, 0.10, 1.1, 6)
    ap.crumple(b1, 0.15, 1.2, 14)
    ak.move(a1, Matrix.Translation((0.1, 0.35, -0.95)) @ Matrix.Rotation(math.radians(-17), 4, "X") @ Matrix.Translation((0, 0, 0.0)))
    b1 = ak.keep_faces(b1, lambda i, f: not (f.calc_center_median().x > 0.9 and f.calc_center_median().y < -2.2))        # a quarter of the ring is gone
    b1 = br.heal(b1, 8)
    ak.tag(b1, "bit", 2)
    ak.move(b1, Matrix.Translation((3.6, -4.3, 0.42)) @ Matrix.Rotation(math.radians(34), 4, "Z") @ Matrix.Rotation(math.radians(9), 4, "Y") @ Matrix.Translation((-HUB.x, HUB.y, -HUB.z)))
    ak.move(k, Matrix.Translation((-0.4, 1.0, 0.02)) @ Matrix.Rotation(math.radians(-12), 4, "Z") @ Matrix.Rotation(math.radians(-58), 4, "X") @ Matrix.Translation((0, -1.0, 0)))
    out = ak.join([hull, a1, b1, k], "billygoat_wreck")
    for v in out.data.vertices:
        if v.co.z < -0.12:
            v.co.z = -0.12 + (v.co.z + 0.12) * 0.12
    return br.settle(out)


THROWN = {"debris_billygoat_ring": lambda c, bit: bit == 2, "debris_billygoat_tail": lambda c, bit: bit == 0 and c.x < -3.4}


# the fans' arms tilted this far: the door guns' line clears our own ring up to this turn, or at this lift and under (worked out from the finished files, with a step to spare)
CLEAR = [(12, 0, 60, -5), (0, -10, 60, -5), (-10, -20, 60, -10), (-20, -30, 60, -15), (-30, -40, 65, -20), (-40, -50, 65, -25), (-50, -60, 70, -25), (-60, -70, 75, -30), (-70, -80, 80, -30)]
GUN_LIMITS = {"rows": [{"arm": [b, a], "turn": [30, t], "lift": q} for a, b, t, q in CLEAR],
              "_": "The fans tilt past the door guns. By the tilt of that side's arm ('arm', from and to): a gun's line is clear of our own ring when its turn (the right gun's without its minus) is inside 'turn', whatever the lift, or when its lift is at or under 'lift', whatever the turn. Shots down at the ground are always clear at -30 and under."}


def places():
    g = ak.game
    X, Y, Z = [1.0, 0.0, 0.0], [0.0, 1.0, 0.0], [0.0, 0.0, 1.0]

    def turn(piece, at, axis, lo, hi, what, **more):
        d = {"piece": piece, "at": g(at), "axis": axis, "from": lo, "to": hi, "_": what}
        d.update(more)
        return {k: v for k, v in d.items() if v is not None}
    hub = HUB - ARM + Vector((0, 0, FAN_Z))
    post = Vector((POST.x, POST.y, POST.z))
    right = Matrix.Scale(-1, 4, (0, 1, 0))
    return {
        "_": "The Billygoat (v0.3.10, tools/blender/build_air.py; GAME_BIBLE 8.55). Game axes: X front, Y up, Z right; metres; origin on the ground under its weight. Every piece is modelled at angle 0 with its origin at 'at': in the hull's frame, or in the frame of the piece named in 'on'. 'rest' is where it stands when nobody moves it (0 if not said).",
        "kind": "gunship", "size": {"long": 11.0, "wide": 9.5, "high": 3.4}, "middle": g((0.1, 0, 1.8)),
        "pieces": {"Hull": "billygoat_hull", "Glass": "billygoat_glass"},
        "glass": {"piece": "billygoat_glass", "at": [0, 0, 0], "_": "The slits' panes. Leave them out (or draw them clear) when near: the crew sit behind them."},
        "moving": {
            "arm_l": turn("billygoat_arm_l", ARM, Z, -80, 12, "0: the fan blows straight down (hover); negative tilts it ahead, -80 for speed; a few degrees back to brake"), "arm_r": turn("billygoat_arm_r", right @ ARM, Z, -80, 12, "as arm_l; a little different from it to turn on the spot"),
            "fan_l": turn("billygoat_fan_l", hub, Y, 0, 360, "spins, about 900 turns a minute in the air; the raised edge leads, so it turns toward plus", on="arm_l", spins=1), "fan_r": turn("billygoat_fan_r", right @ hub, Y, 0, 360, "spins the other way", on="arm_r", spins=-1),
            "turret": turn("billygoat_turret", CHIN, Y, -110, 110, "the chin gun's ball turns; positive to the left"), "gun": turn("billygoat_gun", GUN, Z, -75, 12, "the gun lifts; negative points down", on="turret", rest=0),
            "lamp_turn": turn(None, LAMP, Y, -110, 110, "the lamp turns"), "lamp": turn("billygoat_lamp", (0, 0, 0), Z, -85, 10, "the lamp lifts", on="lamp_turn", rest=-20),
            "door_turn_l": turn(None, post, Y, 30, 125, "the left door's gun turns: 90 straight out to the left; see gun_limits when the fans are tilted, and door_guns", rest=90), "door_gun_l": turn("billygoat_door_gun", (0, 0, 0), Z, -60, 15, "and lifts", on="door_turn_l", rest=-12),
            "door_turn_r": turn(None, right @ post, Y, -125, -30, "the right door's gun: -90 straight out to the right; see gun_limits and door_guns", rest=-90), "door_gun_r": turn("billygoat_door_gun", (0, 0, 0), Z, -60, 15, "the same file", on="door_turn_r", rest=-45),
            "clinker": turn("billygoat_clinker", CLINKER, Z, 0, 65, "the flap under the tail drops open")},
        "door_guns": {"at_left": {"door_turn_l": 90, "door_gun_l": -12, "door_turn_r": -90, "door_gun_r": -45}, "at_right": {"door_turn_l": 90, "door_gun_l": -45, "door_turn_r": -90, "door_gun_r": -12},
                      "_": "One gunner for both guns. The gun he is not at points 45 down, straight out: level, its grips are in his back. At rest he is at the left one."},
        "muzzle": {"on": "gun", "at": g((1.44, 0, 0))}, "door_muzzle": {"on": ["door_gun_l", "door_gun_r"], "at": g((1.12, 0, 0.052))}, "lamp_at": {"on": "lamp", "at": g((0.14, 0, -0.195)), "dir": X},
        "rocket_slots": [g((POD.x + 0.62, s * (POD.y + dy), POD.z + dz)) for dy, dz in tubes() for s in (1, -1)],
        "gun_limits": GUN_LIMITS,
        "rocket_slots_": "Twelve, in the two boxes on the shoulders, in firing order, left then right: where the rocket's point (round_air_rocket, its +Z turned to +X) shows in its tube's mouth.",
        "clinker_at": g((CLINKER.x - 0.2, 0, 1.18)),
        "crew": [{"at": g(PILOT), "face": X, "seat": 0.43, "_": "the pilot: the floor under his seat; seat: the cushion's height over it"}, {"at": g(GUNNER), "face": X, "seat": 0.43, "_": "the chin gun's gunner, in front and below"},
                 {"at": g((POST.x, POST.y - ap.GRIPS - ap.STANDS, 1.04)), "face": [0.0, 0.0, -1.0], "kneels": True, "_": "the door gunner at the left gun: 0.40 behind its grips, where his fists are (the clip door_gun_low)"}, {"at": g((POST.x, -POST.y + ap.GRIPS + ap.STANDS, 1.04)), "face": [0.0, 0.0, 1.0], "kneels": True, "_": "the same man at the right gun"}],
        "wind": [{"on": "arm_l", "at": g(hub), "radius": R_IN}, {"on": "arm_r", "at": g(right @ hub), "radius": R_IN}],
        "exhaust": [g((-3.10, 0.97, 2.93)), g((-3.10, -0.97, 2.93))], "exhaust_dir": [-0.7, 0.7, 0.0], "smoke": {"at": g((-1.9, 0, 2.9))},
        "lamps": {"nose_l": g((4.26, 0.32, 1.25)), "nose_r": g((4.26, -0.32, 1.25)), "tail": g((-5.84, 0, 3.2))},
        "contacts": [g((x, s * 0.98, 0)) for s in (1, -1) for x in (2.2, 0.2, -1.8)], "belly": 0.86,
        "variants": {"repaired": "billygoat_hull", "damaged": "billygoat_hull_damaged", "wreck": "billygoat_wreck"},
        "bands": {"damaged": "the craft's own health share in the rules (craft.json)", "wreck": "lost: drawn where it came down"},
        "thrown": list(THROWN),
        "collision": [{"node": "Hull", "centre": g((-0.6, 0, 1.75)), "half": [4.9, 0.95, 0.7], "rotation": [0, 0, 0, 1]}, {"node": "Hull", "centre": g((HUB.x, 0, HUB.z)), "half": [1.65, 0.35, 4.75], "rotation": [0, 0, 0, 1]}],
    }


SPIN = {"fan_l": 13, "fan_r": 37}


def _rockets(b):
    return {"rocket_slots": "round_air_rocket_tip"}


def _hero(b, sc):
    b.stand("billygoat", dict(SPIN))
    b.man((5.9, 1.2, 0), -60)
    b.camera((11.5, 9.0, 3.0), (0.5, 0.2, 1.7), 45)


def _side(b, sc):
    b.stand("billygoat", dict(SPIN))
    b.man((-3.4, 2.6, 0), 90)
    b.sun(50)
    b.camera((0, 40, 1.7), (-0.3, 0, 1.7), wide=13.0)


def _front(b, sc):
    b.stand("billygoat", dict(SPIN))
    b.camera((40, 0, 1.7), (0, 0, 1.7), wide=11.5)


def _top(b, sc):
    b.stand("billygoat", dict(SPIN))
    b.camera((0, 0, 60), (0.001, 0, 0), wide=19)


def _belly(b, sc):
    b.stand("billygoat", dict(SPIN, arm_l=-35, arm_r=-35, gun=-35, turret=-25, lamp=-40), at=(0, 0, 25), roll=-20, pitch=-8, yaw=25, loads=_rockets(b))
    b.sun(-40)
    b.camera((9, -8, 17.5), (0, 0, 26.6), 46)


def _close(b, sc):
    b.stand("billygoat", dict(SPIN, gun=-10, turret=15))
    b.camera((7.2, 4.4, 1.9), (2.1, 0.2, 1.55), 50)


def _back(b, sc):
    b.stand("billygoat", dict(SPIN, arm_l=-30, arm_r=-30))
    b.sun(140)
    b.camera((-9.5, 6.5, 4.6), (-1.0, 0.2, 1.9), 46)


def _hurt(b, sc):
    b.stand("billygoat", SPIN, state="hurt")
    b.sun(-50)
    b.camera((9.5, -8.5, 4.4), (0, 0, 1.7), 48)


def _wreck(b, sc):
    b.ak.bring("billygoat_wreck")
    b.camera((10.5, 8.5, 5.0), (0.2, -0.4, 0.6), 44)


AIR = dict(SPIN, arm_l=-45, arm_r=-45)


def _hurt2(b, sc):
    b.stand("billygoat", SPIN, state="hurt")
    b.camera((-7.5, 6.5, 3.6), (-1.6, 0.4, 1.9), 46)


def _thrown(b, sc):
    for k, (n, z) in enumerate((("debris_billygoat_tail", 1.2), ("debris_billygoat_ring", 1.9))):
        o = b.ak.bring(n)
        o.matrix_world = Matrix.Translation((0.0, 2.2 - 4.4 * k, z)) @ Matrix.Rotation(math.radians(50 if k else 150), 4, "Z" if not k else "Y") @ o.matrix_world
    b.camera((8.5, 2.5, 4.2), (0, 0, 1.1), 42)


def _shoulder(b, sc):
    b.stand("billygoat", dict(SPIN, arm_l=-40, arm_r=-40, door_gun_l=-35), loads=_rockets(b))
    b.camera((4.9, 3.9, 4.1), (0.2, 0.45, 2.7), 46)


def _far(b, sc):
    b.far("billygoat", dict(SPIN))


def _crew(b, sc):
    b.stand("billygoat", dict(SPIN), glass=False)
    b.people("billygoat")
    b.camera((6.6, 4.6, 2.9), (1.9, 0.0, 1.7), 50)


VIEWS = {"hero": _hero, "side": _side, "front": _front, "top": _top, "belly": _belly, "close": _close, "back": _back, "hurt": _hurt, "wreck": _wreck, "far": _far, "crew": _crew, "hurt2": _hurt2, "thrown": _thrown, "shoulder": _shoulder}
