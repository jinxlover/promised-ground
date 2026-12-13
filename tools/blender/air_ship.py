"""The ship's own bombing craft, made again (v0.3.10; GAME_BIBLE 8.35, 8.58). Called by build_air.py: build ship, shots ship.

It is the same machine as before (tools/blender/war/build_orbit.py made the first one, 402 triangles): 9 m long, 6 m across, a blunt eight-sided hull, short swept fins, an engine in a pod on
its back, the belly bay, an orange block on the tail, the underside burnt black. It lives in the ship in orbit: no wheels, no windows but one slit, its mouth shut by petals against the fire
of coming down, iron plates as thick as a fist under it, three lugs on its back that the ship holds it by.

    flight_craft               the hull and all that never moves
    flight_craft_door_l, _r    the bay's doors, shut; origin on their hinge
    flight_craft.vehicle.json  the doors' places, axis and range, the hooks, the place its bombs leave from

Built along Blender's X as every aircraft; written as the old model was: the nose along the game's +Z, Y up, +X its left side, the origin in the middle of the hull.
"""
import json
import math
import os

import numpy as np
from mathutils import Matrix, Vector

import air_kit as ak
import air_parts as ap
import common
from air_kit import Part

NAME = "flight_craft"
TURN = Matrix.Rotation(math.radians(-90), 4, "Z")           # X (front) to the game's +Z
# x, half width, half height, the middle's height: the old hull's lines, its nose blunter, its floor level where the bay is
HULL = [(4.42, 0.42, 0.36, -0.12), (4.24, 0.62, 0.50, -0.11), (3.80, 0.84, 0.64, -0.08), (2.90, 1.07, 0.78, -0.05), (1.70, 1.28, 0.91, -0.01), (0.95, 1.38, 0.95, 0.0), (-2.15, 1.42, 0.95, 0.0),
        (-3.10, 1.34, 0.92, 0.0), (-3.85, 1.18, 0.84, 0.0), (-4.12, 1.02, 0.72, 0.0)]
BAY = (-1.90, 0.70, 0.55)                                    # x from, x to, the hinges' distance from the middle
FLOOR, SKIN = -0.95, 0.05                                    # the hull's level floor, the heat plates' thickness
POD, POD_R = Vector((0.0, 0.0, 1.42)), 0.50                  # the engine's middle line
ROOT, TIP = 1.20, 2.97                                       # the fins, from the middle
HOOKS = [(0.13, 0.24, -0.06), (0.13, -0.24, -0.06), (-1.11, 0.24, -0.06), (-1.11, -0.24, -0.06)]   # the bombs' middles as they hang
OPEN = 96
FLAT = [3.80, 3.04, 2.30, 1.52, 0.78], [-1.98, -2.72, -3.42, -4.06]                            # the joints of the heat plates: under the floor, along the lower slope
LOW = [3.80, 3.18, 2.50, 1.80, 1.10, 0.40, -0.30, -1.00, -1.70, -2.40, -3.10, -3.62, -4.06]


def hull_at(x):
    return ap.table(HULL, x)


def eight(x, w, h, m, g=0.0):
    """An eight-sided section, from the lower left corner up over the top and round (left is +Y); g: that much thicker all round."""
    c, w, h = 0.42 * h + 0.65 * g, w + g, h + g
    return [Vector((x, y, m + z)) for y, z in ((w, -c), (w, c), (0.5 * w, h), (-0.5 * w, h), (-w, c), (-w, -c), (-0.5 * w, -h), (0.5 * w, -h))]


def skin(x, g=0.0):
    return eight(x, *hull_at(x), g)


def fin_at(y):
    """lead, chord, thickness, middle height at a place along a fin."""
    t = (abs(y) - ROOT) / (TIP - ROOT)
    return ap.lerp(-0.48, -2.80, t), ap.lerp(2.85, 1.14, t), ap.lerp(0.34, 0.20, t), ap.lerp(-0.18, -0.46, t)


def fin_ring(y, grow=0.0):
    a, c, t, m = fin_at(y)
    return [(x, y, z) for x, z in ap.foil(a + grow, c + grow * 1.5, t + 2 * grow, m)]


def groups():
    g = ak.group
    return {"hull": g(kind="hull", xs=[3.35, 2.45, 1.62, 0.35, -0.55, -1.45, -2.35, -3.10], zs=[0.05], ys=[]), "brow": g(kind="hull", xs=[2.30], zs=[], ys=[]), "fin": g(kind="wing", ys=[1.75, 2.35], xs=[-1.45, -2.2, -2.75]),
            "pod": g(kind="hull", xs=[-1.75, -3.05], zs=[], ys=[]), "tail": g(kind="hull", xs=[], zs=[2.22], ys=[]), "plain": g(kind="hull", xs=[], zs=[], ys=[]), "flat": g(kind="hull", xs=FLAT[0] + FLAT[1], zs=[], ys=[]), "low": g(kind="hull", xs=LOW, zs=[], ys=[])}


# ---- The shell ----------------------------------------------------------------------------------------------------
def shell(G):
    p = Part("hull_shell", G["hull"])
    p.loft([eight(*r) for r in HULL], "plates")
    bay = Part("c1")
    bay.box(((BAY[0] + BAY[1]) / 2, 0, -0.45), (BAY[1] - BAY[0], 2 * (BAY[2] - 0.02), 1.50), "bone")   # up to 0.30
    return ak.tag(ak.edges(ak.cut(p, [bay]), 0.016), "skin", 1)


def brow(G):
    """The pilot's hood: a low iron brow with one slit in front and one at each side, cut into solid plate."""
    p = Part("brow", G["brow"])
    rows = [(3.56, 0.44, 0.40, 0.62), (3.08, 0.50, 0.37, 1.03), (2.66, 0.52, 0.38, 1.10), (1.92, 0.48, 0.36, 0.91)]
    p.loft([[(x, wb, 0.45), (x, wb, ap.lerp(0.45, zt, 0.62)), (x, wt, zt), (x, -wt, zt), (x, -wb, ap.lerp(0.45, zt, 0.62)), (x, -wb, 0.45)] for x, wb, wt, zt in rows], "plates")
    f = Part("k1")
    f.box((3.38, 0, 0.86), (0.50, 0.56, 0.105), "iron")
    cuts = [f]
    for s in (-1, 1):
        k = Part("k2")
        k.box((2.74, s * 0.53, 0.80), (0.34, 0.16, 0.09), "iron")
        cuts.append(k)
    return ak.edges(ak.cut(p, cuts), 0.010)


def nose(G):
    """The cap over the nose: one thick casting, eight-sided as the hull, its back edge standing over the first plates."""
    p = Part("nose", G["plain"])
    p.loft([eight(*r) for r in ((4.50, 0.36, 0.30, -0.12), (4.46, 0.46, 0.39, -0.12), (4.28, 0.68, 0.555, -0.11), (3.84, 0.905, 0.715, -0.08), (3.80, 0.86, 0.66, -0.08))], "iron")
    return ak.edges(p, 0.014)


def hoops(G):
    """Thick iron bands round the hull from one chine to the other over its back (the left half)."""
    p = Part("hoops", G["plain"])
    for x, wide, out in ((1.62, 0.13, 0.045), (0.26, 0.13, 0.045), (-3.48, 0.15, 0.045)):
        four = skin(x - wide / 2, -0.02), skin(x + wide / 2, -0.02), skin(x + wide / 2 - 0.012, out), skin(x - wide / 2 + 0.012, out)
        path = [[q[k] for q in four] for k in (0, 1, 2)]
        path.append([Vector((q[2].x, 0.0, q[2].z)) for q in four])
        p.loft(path, "iron")
        for k in range(3):
            a, b = (path[k][2] + path[k][3]) / 2, (path[k + 1][2] + path[k + 1][3]) / 2
            t = (b - a).normalized()
            up = Vector((0, t.z, -t.y))
            up = up if up.dot(Vector((0, a.y + b.y, a.z + b.z))) > 0 else -up
            p.bolts(a + t * 0.05, b - t * 0.05, up, 3 if k != 1 else 2, "steel", 0.022, 0.012)
    return p


# ---- What it meets the air with ------------------------------------------------------------------------------------
def heat(G):
    """The left half of the burnt side: thick iron plates with gaps between them, so that each can swell; a sill along the bay's hinge."""
    p = Part("heat", G["plain"])

    def ends(x, k):
        w, h, m = hull_at(x)
        lo, up = Vector((x, 0.5 * w, m - h)), Vector((x, w, m - 0.42 * h))
        if k == 0:
            return Vector((x, 0.010, m - h)), lo - Vector((0, 0.012, 0))
        return lo.lerp(up, 0.03), lo.lerp(up, 0.97)
    for k, rows in ((0, FLAT[0]), (0, FLAT[1]), (1, LOW)):
        p.group(G["low" if k else "flat"])   # no two plates are of one age
        for i, (a, b) in enumerate(zip(rows, rows[1:])):
            (a0, a1), (b0, b1) = ends(a - 0.010, k), ends(b + 0.010, k)
            n = (a1 - a0).cross(b0 - a0).normalized()
            n = n if n.z < 0 else -n
            t = SKIN - (0.004 * ((i * 7) % 3) if k else 0)
            p.slab([v + n * t for v in (a0, a1, b1, b0)], t + 0.015, "iron", bevel=0.010, up=n)
    p.group(G["plain"])
    y0, y1 = BAY[2] + 0.006, 0.688   # the sill: between the hinge and the slope's first plates
    p.box(((BAY[0] + BAY[1]) / 2, (y0 + y1) / 2, FLOOR - SKIN / 2 + 0.005), (BAY[1] - BAY[0] + 0.10, y1 - y0, SKIN + 0.01), "iron", bevel=0.006)
    return p


def fin(G):
    p = Part("fin", G["fin"])
    p.loft([fin_ring(y) for y in (ROOT, 1.75, 2.35, TIP - 0.10)], "plates")
    w = ak.edges(p, 0.008, 50)
    q = Part("fin2", G["plain"])
    # the leading edge: a solid bar of iron drawn over the front, in three lengths
    for y0, y1 in ((1.30, 1.84), (1.86, 2.40), (2.42, TIP - 0.10)):
        rows = []
        for y in (y0, y1):
            a, c, t, m = fin_at(y)
            rows.append([(a + 0.028 - f * c, y, m + z * t + (0.018 if z > 0.1 else -0.018 if z < -0.1 else 0)) for f, z in ((0.0, 0.03), (0.010, 0.22), (0.045, 0.40), (0.115, 0.505), (0.115, -0.395), (0.045, -0.31), (0.010, -0.13))])
        q.loft(rows, "iron")
    # the tip: a squared plate the air wears down, changed when it is thin
    q.loft([[(x, y, z) for x, _, z in fin_ring(TIP - 0.10, g)] for y, g in ((TIP - 0.11, 0.03), (TIP, 0.03), (TIP + 0.03, 0.005))], "iron")
    # the moving trailing edge: its horns, standing over it
    for y in (1.62, 2.18, 2.68):
        a, c, t, m = fin_at(y)
        x = a - 0.80 * c
        q.side_prism([(x + 0.20, m + 0.40 * t), (x + 0.05, m + 0.40 * t + 0.055), (x - 0.06, m + 0.40 * t + 0.050), (x - 0.20, m + 0.28 * t), (x, m + 0.25 * t)], y - 0.032, y + 0.032, "iron", bevel=0.006)
    # its root: a bent plate bolted over the join with the hull, above and below
    for e, f in ((1, 0.5), (-1, -0.40)):
        a, c, t, m = fin_at(1.43)
        z = m + f * t
        q.box((a - 0.46 * c, 1.43, z + e * 0.010), (c * 0.62, 0.20, 0.036), "iron", bevel=0.006)
        q.bolts((a - 0.20 * c, 1.48, z + e * 0.027), (a - 0.72 * c, 1.48, z + e * 0.027), (0, 0, e), 6, "steel", 0.022, 0.012)
    return [w, q]


# ---- The engine and the tail ---------------------------------------------------------------------------------------
def cowl_at(x, r):
    """A regular eight-sided section of this half width about the pod's line."""
    k = 0.414
    return [Vector((x, POD.y + a * r, POD.z + b * r)) for a, b in ((1, -k), (1, k), (k, 1), (-k, 1), (-1, k), (-1, -k), (-k, -1), (k, -1))]


def pod(G):
    """The cowl, as eight-sided as the hull, its saddle, and the petals that shut its mouth on the way down."""
    p = Part("pod", G["pod"])
    p.loft([cowl_at(x, r) for x, r in ((-0.78, 0.47), (-0.84, POD_R), (-3.30, POD_R), (-3.82, 0.43), (-3.96, 0.40))], "plates")
    s = Part("saddle", G["plain"])
    s.loft([[(x, a, z) for a, z in ((w, z0), (w * 0.62, z1), (-w * 0.62, z1), (-w, z0))] for x, w, z0, z1 in ((-0.40, 0.18, 0.88, 1.00), (-0.86, 0.60, 0.88, 1.22), (-3.40, 0.60, 0.80, 1.22), (-3.98, 0.40, 0.70, 1.06))], "plates")
    c = Part("petals", G["plain"])
    c.loft([cowl_at(x, r) for x, r in ((-0.79, 0.485), (-0.74, 0.485), (-0.42, 0.34), (-0.28, 0.20), (-0.26, 0.10))], "iron")
    return [ak.edges(p, 0.012), ak.edges(s, 0.012), ak.edges(c, 0.008)]


def engine(p):
    p.group(0)
    for k in range(8):   # ribs where one petal laps the next
        a = math.radians(22.5 + 45 * k)
        d = Vector((0, math.cos(a), math.sin(a)))
        e = [POD + Vector((x, 0, 0)) + d * r * 1.082 for x, r in ((-0.74, 0.485), (-0.42, 0.34), (-0.28, 0.20))]
        for u, v in zip(e, e[1:]):
            p.rod(u, v, 0.022, "iron", "s", 6)
    p.rod(POD + Vector((-0.30, 0, 0)), POD + Vector((-0.20, 0, 0)), 0.085, "steel", "s", 12)
    for x in (-1.22, -2.42, -3.24):   # hoops round the cowl
        four = cowl_at(x - 0.055, POD_R - 0.02), cowl_at(x + 0.055, POD_R - 0.02), cowl_at(x + 0.047, POD_R + 0.032), cowl_at(x - 0.047, POD_R + 0.032)
        p.loft([[q[k] for q in four] for k in range(6)], "iron")
        for s in (-1, 1):
            p.box((x, s * (POD_R + 0.055), POD.z), (0.15, 0.07, 0.10), "steel", "d")
    for s in (-1, 1):
        p.bolts((-1.44, s * 0.165, POD.z + POD_R + 0.026), (-2.20, s * 0.165, POD.z + POD_R + 0.026), (0, 0, 1), 4, "steel", 0.018, 0.010)
        # feed pipes from the hull, and the slats the hot air leaves by
        p.tube([(-0.62, s * 0.62, 0.84), (-0.66, s * 0.66, 1.12), (-0.98, s * 0.565, 1.30), (-1.55, s * 0.545, 1.32)], 0.042, "iron", "z", 8)
        p.tube([(-2.62, s * 0.66, 0.84), (-2.64, s * 0.66, 1.10), (-2.82, s * 0.56, 1.27), (-3.12, s * 0.53, 1.30)], 0.030, "brass", "z", 8)
        for k in range(5):
            p.box((-2.60 - 0.095 * k, s * (POD_R + 0.008), 1.54), (0.055, 0.03, 0.19), "dark" if k % 2 else "iron", "s", Matrix.Rotation(math.radians(s * 20), 3, "Z"))


def nozzles(p):
    """The big bell behind the pod, and the two in the tail plate that stop it over the ship and hold it on the way down."""
    def bell(at, throat, mouth, long, seg):
        """A nozzle: throat, flare, rolled lip, its inside black."""
        o = [(throat * 1.5, 0.10, "iron"), (throat * 1.5, -0.02, "iron"), (throat, -0.05, "hot"), (throat * 1.06, -0.10 * long - 0.05, "hot")]
        o += [(ap.lerp(throat, mouth, f ** 0.72), -0.05 - f * (long - 0.05), "hot") for f in (0.35, 0.62, 0.85)]
        o += [(mouth, -long + 0.035, "steel"), (mouth + 0.016, -long + 0.018, "steel"), (mouth, -long, "steel"), (mouth - 0.028, -long, "dark")]
        o += [(ap.lerp(throat, mouth, f ** 0.72) - 0.028, -0.05 - f * (long - 0.05), "dark") for f in (0.75, 0.4, 0.1)]
        p.lathe(at, "x", o + [(0.0, -0.06, "dark")], seg)
        for f in (0.30, 0.66):   # cooling rings
            r, x = ap.lerp(throat, mouth, f ** 0.72), -0.05 - f * (long - 0.05)
            p.lathe(at, "x", [(r - 0.01, x + 0.020, "iron"), (r + 0.026, x + 0.014, "iron"), (r + 0.026, x - 0.014, "iron"), (r + 0.004, x - 0.022, "iron")], seg, "s")
    bell(POD + Vector((-3.94, 0, 0)), 0.20, 0.42, 0.56, 24)
    for s in (-1, 1):
        bell(Vector((-4.10, s * 0.50, -0.02)), 0.13, 0.27, 0.40, 18)
        p.rod((-4.02, s * 0.50, -0.02), (-4.135, s * 0.50, -0.02), 0.31, "iron", "z", 18)
    ap.hatch(p, (-4.118, 0, 0.02), (-1, 0, 0), (0.34, 0.26), (0, 0, 1))      # between the bells: the ash hatch


def tail(p, G):
    """One thick fin on the pod, the orange block on its top."""
    p.group(G["tail"])
    out = [(-2.92, 1.84), (-3.46, 2.40), (-3.62, 2.50), (-4.34, 2.50), (-4.42, 2.42), (-4.22, 1.96), (-3.88, 1.80)]
    c = (-3.80, 2.10)
    small = [(c[0] + (x - c[0]) * 0.86, c[1] + (z - c[1]) * (0.90 if z > 2 else 1.0)) for x, z in out]
    p.loft([[(x, y, z) for x, z in (small if abs(y) > 0.07 else out)] for y in (-0.095, -0.055, 0.055, 0.095)], "plates")
    p.group(0)
    p.box((-3.97, 0, 2.545), (0.70, 0.21, 0.20), "accent", bevel=0.016)
    p.box((-1.82, 0, POD.z + POD_R + 0.011), (0.86, 0.40, 0.030), "accent", bevel=0.007)   # the orange plate on top: how our own guns know it
    for s in (-1, 1):
        for z in (1.98, 2.34):
            p.rod((-3.96 - 0.10 * (z > 2.2), s * 0.07, z), (-3.96 - 0.10 * (z > 2.2), s * 0.125, z), 0.030, "steel", "d", 8)
        p.bolts((-3.72, s * 0.105, 2.49), (-4.22, s * 0.105, 2.49), (0, s, 0), 3, "steel", 0.018, 0.010)
        p.strip((-3.06, s * 0.10, 1.925), (-3.86, s * 0.10, 1.925), (0, s, 0.5), 0.03, 0.09, "iron", "s")


# ---- The bay, and what is bolted on --------------------------------------------------------------------------------
def inside(p):
    """The bay: worn bone, ribs, two rails with two hooks each, a lamp, the doors' rams."""
    top = 0.30
    for x in np.linspace(BAY[0] + 0.18, BAY[1] - 0.18, 6):
        for s in (-1, 1):
            p.box((x, s * 0.505, -0.31), (0.055, 0.055, 1.17), "iron", "s")
        p.box((x, 0, top - 0.03), (0.055, 1.0, 0.06), "iron", "s")
    for s in (-1, 1):
        p.box((-0.49, s * 0.24, 0.222), (2.30, 0.085, 0.08), "iron", bevel=0.008)
        for hx, hy, _ in HOOKS:
            if hy * s < 0:
                continue
            p.box((hx, hy, 0.160), (0.30, 0.075, 0.06), "steel", "s")
            for dx in (-0.11, 0.11):   # the two claws that hold its hoops, and the stays each side
                p.box((hx + dx, hy, 0.122), (0.03, 0.05, 0.03), "steel", "s")
                for e in (-1, 1):
                    p.span((hx + dx, hy + e * 0.035, 0.175), (hx + dx, hy + e * 0.118, 0.085), 0.018, "iron", "d")
        p.tube([(BAY[0] + 0.05, s * 0.44, 0.227), (-0.6, s * 0.44, 0.227), (BAY[1] - 0.05, s * 0.44, 0.227)], 0.020, "iron", "s", 6)
        p.rod((BAY[0] + 0.025, s * 0.40, -0.10), (BAY[0] + 0.025, s * 0.43, -0.66), 0.035, "iron", "s", 8)       # the ram that swings its door
        p.rod((BAY[0] + 0.025, s * 0.43, -0.66), (BAY[0] + 0.025, s * 0.46, -0.90), 0.020, "steel", "s", 8)
    p.lathe((-0.49, 0, 0.25), (0, 0, -1), [(0.075, 0, "iron"), (0.075, 0.05, "iron"), (0.058, 0.055, "glass"), (0, 0.04, "glass")], 12, "s")


def slope(x, t):
    """A place on the left upper slope: 0 at the side's top, 1 at the roof's edge."""
    q = skin(x)
    return q[1].lerp(q[2], t)


def slope_up(x):
    d = slope(x, 1) - slope(x, 0)
    return Vector((0, d.z, -d.y)).normalized()


def on(x, t, out=0.0):
    """A place on the left side: t from -1, the lower chine, to 1, the upper."""
    w, h, m = hull_at(x)
    return Vector((x, w + out, m + 0.42 * h * t))


def jets(p, a, b, n):
    """Three small mouths in a plate from a to b: they turn it where the air is too thin for fins."""
    a, b, n = Vector(a), Vector(b), Vector(n).normalized()
    p.strip(a, b, n, 0.030, 0.22, "iron", "z")
    for f in (0.2, 0.5, 0.8):
        p.lathe(a.lerp(b, f) + n * 0.028, n, [(0.058, 0, "hot"), (0.066, 0.030, "hot"), (0.050, 0.034, "dark"), (0.030, 0.004, "dark"), (0, 0.004, "dark")], 10, "s")


def lug(p, at, n, big=1.0):
    """What the ship holds it by: a foot bolted through the skin and a ring of solid iron standing on it."""
    at, n = Vector(at), Vector(n).normalized()
    x = Vector((1, 0, 0))
    b = n.cross(x).normalized()
    m = Matrix((x, b, n)).transposed()
    p.box(at + n * 0.020, (0.46 * big, 0.26 * big, 0.05), "iron", bevel=0.008, rot=m)
    for dx in (-0.18, 0.18):
        for dy in (-0.085, 0.085):
            c = at + x * dx * big + b * dy * big + n * 0.043
            p.rod(c, c + n * 0.018, 0.024, "steel", "d", 6)
    p.box(at + n * 0.085, (0.20 * big, 0.10 * big, 0.10), "iron", "s", m)
    r = 0.105 * big
    p.lathe(at + n * (0.115 + r), b, [(r * 0.62, -0.045, "steel"), (r * 1.18, -0.045, "iron"), (r * 1.30, -0.030, "iron"), (r * 1.30, 0.030, "iron"), (r * 1.18, 0.045, "iron"), (r * 0.62, 0.045, "steel")], 16, "z", closed=True)


def outside(p):
    """The left half of what is bolted on."""
    a, b = on(2.62, 0.35), on(2.14, 0.35)
    jets(p, a, b, (-(a.y - b.y) / (a.x - b.x), 1, 0))
    jets(p, slope(-2.52, 0.42), slope(-2.98, 0.42), slope_up(-2.75))

    def plate(x0, x1, t0, t1, zone="coat", th=0.016):
        p.slab([on(x0, t0, th), on(x1, t0, th), on(x1, t1, th), on(x0, t1, th)], th + 0.004, zone, bevel=0.005, up=(0, 1, 0))
    plate(1.40, 0.50, -0.55, 0.80)                                     # the way to the bay's rams
    for t in (-0.3, 0.55):
        p.hinge(on(1.40, t, 0.022), "z", 0.10, 0.015)
    p.box(on(0.60, 0.1, 0.030), (0.05, 0.02, 0.10), "steel", "d")
    plate(-3.62, -3.80, -0.5, 0.7, "iron")
    for x in (-0.72, -1.62):                                           # hand holds over the fin: the ship's men stand on it to load
        p.tube([on(x + 0.15, 0.72), on(x + 0.13, 0.72, 0.06), on(x - 0.13, 0.72, 0.06), on(x - 0.15, 0.72)], 0.013, "steel", "d", 6)
    # on the upper slope: filler caps, a grid over the bunker
    for x in (0.86, -0.12):
        p.lathe(slope(x, 0.5), slope_up(x), [(0.105, -0.01, "iron"), (0.105, 0.016, "iron"), (0.088, 0.024, "iron"), (0.030, 0.024, "steel"), (0.026, 0.045, "steel"), (0, 0.045, "steel")], 14, "s")
    a, b, n = slope(-0.62, 0.5), slope(-1.52, 0.5), slope_up(-1.07)
    p.strip(a, b, n, 0.020, 0.42, "coat", "z")
    for k in range(6):
        c = a.lerp(b, 0.12 + 0.152 * k) + n * 0.022
        p.strip(c - Vector((0.03, 0, 0)), c + Vector((0.03, 0, 0)), n, 0.026, 0.32, "iron", "s")
    lug(p, slope(-2.14, 0.45), slope_up(-2.14))


def glass(p):
    """The slits' panes, set back in their lined cuts, and the shutter over the front one, folded up: it comes down before the fire does."""
    p.slab([(3.225, -0.278, 0.810), (3.225, 0.278, 0.810), (3.185, 0.278, 0.910), (3.185, -0.278, 0.910)], 0.03, "glass", up=(1, 0, 0.3))
    for s in (-1, 1):
        p.slab([(2.905, s * 0.468, 0.757), (2.575, s * 0.468, 0.757), (2.575, s * 0.463, 0.843), (2.905, s * 0.463, 0.843)], 0.02, "glass", up=(0, s, 0.1))
    p.box((3.168, 0, 0.970), (0.155, 0.62, 0.028), "iron", bevel=0.006, rot=Matrix.Rotation(math.radians(40.5), 3, "Y"))
    p.hinge((3.105, 0, 1.015), "y", 0.56, 0.018)
    p.rod((2.30, 0.20, 0.98), (2.30, 0.20, 1.05), 0.06, "iron", "s", 12)


def door():
    """The bay's left door, shut: two heat plates outside, worn bone and ribs inside. It hangs from its outer edge."""
    p = Part("door")
    x0, x1, w = BAY
    z, mid = FLOOR - SKIN, (x0 + x1) / 2
    for a, b in ((x0 + 0.012, mid - 0.008), (mid + 0.008, x1 - 0.012)):
        p.box(((a + b) / 2, (0.012 + w - 0.004) / 2, z + 0.022), (b - a, w - 0.016, 0.044), "iron", bevel=0.008)
    p.box((mid, w / 2, z + 0.050), (x1 - x0 - 0.08, w - 0.07, 0.022), "bone", bevel=0.004)
    for x in np.linspace(x0 + 0.18, x1 - 0.18, 6):
        p.box((x, w / 2 - 0.01, z + 0.078), (0.045, w - 0.11, 0.036), "iron", "s")
    p.box((mid, 0.055, z + 0.078), (x1 - x0 - 0.12, 0.04, 0.036), "iron", "s")
    for x in (x0 + 0.35, mid, x1 - 0.35):
        p.hinge((x, w - 0.030, z + 0.055), "x", 0.20, 0.018)
    return p


# ---- Paint ---------------------------------------------------------------------------------------------------------
def marks(p, n):
    """White: a band round the back behind the pilot, a bar across each fin, a square on the tail fin."""
    ax, ay = np.abs(p[:, 1]), np.abs(n[:, 1])
    m = (p[:, 0] > 1.04) & (p[:, 0] < 1.38) & (p[:, 2] > 0.40) & (p[:, 2] < 1.1) & (np.abs(n[:, 0]) < 0.6)
    m |= (ax > 2.42) & (ax < 2.72) & (n[:, 2] > 0.5) & (p[:, 0] < -2.3) & (p[:, 2] < 0.2)
    return m | ((p[:, 2] > 2.02) & (p[:, 2] < 2.38) & (p[:, 0] < -3.48) & (p[:, 0] > -3.86) & (ay > 0.7) & (ax < 0.12))


def stripe(p, n):
    ax = np.abs(p[:, 1])
    m = (p[:, 0] > 0.94) & (p[:, 0] < 1.00) & (p[:, 2] > 0.40) & (p[:, 2] < 1.1) & (np.abs(n[:, 0]) < 0.6)
    return m | ((ax > 2.31) & (ax < 2.37) & (n[:, 2] > 0.5) & (p[:, 0] < -2.2) & (p[:, 2] < 0.2))


def grey(p, n):
    ax = np.abs(p[:, 1])
    m = (p[:, 0] < -2.42) & (p[:, 0] > -3.24) & (p[:, 2] > 1.2) & (p[:, 2] < 1.95) & (ax > 0.22) & (ax < 0.6)
    return m | ((n[:, 2] > 0.5) & (ax > 1.45) & (ax < 1.75) & (p[:, 2] < 0.2))


def soot():
    """The fire of coming down: the whole underside black, its edge drawn up over the chines; then the bells, the jets, the slats."""
    out = []
    for y in (-0.75, 0.0, 0.75):
        out.append(((4.4, y * 0.5, -0.75), (2.6, y * 0.9, -1.05), 0.85, 1.02, 0.95))
        out += [((a, y, -1.12), (a - 2.4, y, -1.14), 1.02, 1.02, 0.98) for a in (2.6, 0.4, -1.8)]
    for s in (-1, 1):
        out += [((-0.6, s * 1.35, -0.62), (-3.3, s * 2.9, -0.95), 0.66, 0.62, 1.15), ((-1.8, s * 1.4, -0.62), (-4.0, s * 1.6, -0.75), 0.66, 0.62, 1.1), ((-3.9, s * 0.5, 0.0), (-4.8, s * 0.5, 0.0), 0.70, 0.75, 0.95),
                ((2.38, s * 1.17, 0.10), (1.5, s * 1.31, 0.12), 0.20, 0.30, 0.75), ((-2.75, s * 1.1, 0.62), (-3.5, s * 1.0, 0.62), 0.22, 0.30, 0.7), ((-2.6, s * 0.5, 1.54), (-3.9, s * 0.45, 1.55), 0.22, 0.34, 0.7)]
    return out + [((-3.55, 0, 1.42), (-4.8, 0, 1.45), 0.62, 0.85, 1.0), ((-0.1, 0, 1.40), (-1.3, 0, 1.40), 0.62, 0.72, 1.0), ((4.6, 0, -0.15), (3.7, 0, -0.05), 1.25, 1.45, 1.25), ((3.72, 0, -0.15), (4.6, 0, -0.2), 1.25, 1.2, 1.25)]


SEED, TEX = 61, 2048


def body():
    G = groups()
    mid = ak.half(ak.join([shell(G), brow(G), nose(G)] + pod(G), "half"))
    o = Part("bolted", G["plain"])
    outside(o)
    wing, bars = fin(G)
    left = ak.twin(ak.join([wing] + [ak.tag(q.finish(), "near", 1) for q in (bars, hoops(G), heat(G), o)], "left"))
    bells = Part("bells")
    nozzles(bells)
    tail(bells, G)
    p = Part("rest")
    engine(p)
    inside(p)
    glass(p)
    lug(p, (0.72, 0, 0.948), (0, 0, 1), 1.15)
    return ak.join([mid, left, bells, ak.tag(p.finish(), "near", 1)], NAME)


def build():
    common.reset_scene()
    pieces = {NAME: {"obj": body(), "caps": (11000, 3600, 580), "least": 0.20, "turn": TURN},
              NAME + "_door_l": {"obj": door(), "pivot": (0, BAY[2], FLOOR - SKIN), "caps": (500, 170, 24), "mirror": NAME + "_door_r", "turn": TURN}}
    how = {"soot": soot(), "decals": [("coat", grey), ("band", marks), ("accent", stripe)], "leading": 0.75, "dust": 0.0, "scrapes": 0.35, "char": 0.95, "small": 0.07, "less": {"bone": 0.55, "dark": 0.4}}
    counts = ak.make(NAME, pieces, how, TEX, SEED)
    common.write_json(NAME + ".body.json", {"_": "Written by tools/blender/build_air.py (v0.3.10). Faces +Z, as every round does.", "height": 3.65, "radius": 4.5, "acts": {}, "looks": {}, "glow": [0, 0, 0],
                                            "paint": {"zones": "machine", "bare": [0.20, 0.20, 0.21], "rim": [0.42, 0.40, 0.38], "number": [0, 0, 0, 0]}})

    def g(v):   # front X, left Y, up Z here: left X, up Y, front Z in the game
        return [round(v[1], 4), round(v[2], 4), round(v[0], 4)]

    def turn(s, way):
        return {"piece": NAME + "_door_" + way, "at": g((0, s * BAY[2], FLOOR - SKIN)), "axis": [0.0, 0.0, 1.0], "from": 0, "to": s * OPEN, "_": "down and out"}
    common.write_json(NAME + ".vehicle.json", {
        "_": "The ship's bombing craft (v0.3.10, tools/blender/air_ship.py; GAME_BIBLE 8.35, 8.58). Its axes are a round's, not an aircraft's: Z front, Y up, X its left; metres; origin in the middle of the hull. The doors are modelled shut with their origin on their hinge ('at', in the hull's frame); turns about 'axis', right-handed, in degrees.",
        "kind": "ship", "size": {"long": 9.0, "wide": 6.0, "high": 3.65}, "pieces": {"Hull": NAME}, "moving": {"door_l": turn(1, "l"), "door_r": turn(-1, "r")},
        "bombs": {"piece": "round_flight_bomb", "at": [g(h) for h in HOOKS], "_": "the middles of the four bombs as they hang, in the order they go"},
        "lets_go": {"at": [0.0, 0.0, 0.0], "_": "where the rules let a bomb go from: its nose stands here then, its middle 0.475 m behind, between the four hooks; it falls straight out of the open bay"},
        "triangles": {k: counts[k] for k in sorted(counts)}})


# ---- Review pictures -----------------------------------------------------------------------------------------------
def stand(at=(0, 0, 0), yaw=0.0, roll=0.0, pitch=0.0, doors=1.0, lod=0, bombs=4, scheme=None):
    """The craft as the game puts it together from its sidecar, its nose along Blender's X."""
    v = json.load(open(os.path.join(common.MODELS, NAME + ".vehicle.json"), encoding="utf-8"))
    m = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(-pitch), 4, "Y") @ Matrix.Rotation(math.radians(roll), 4, "X") @ Matrix.Rotation(math.radians(90), 4, "Z")

    def b(q):   # the game's place in the glTF importer's axes
        return Vector((q[0], -q[2], q[1]))

    def put(name, local):
        ak.bring(name, lod, scheme=scheme).matrix_world = m @ local
    put(NAME, Matrix.Identity(4))
    for k in ("door_l", "door_r"):
        d = v["moving"][k]
        put(d["piece"], Matrix.Translation(b(d["at"])) @ Matrix.Rotation(math.radians(d["to"] * doors), 4, b(d["axis"])))
    for q in v["bombs"]["at"][4 - bombs:]:
        put(v["bombs"]["piece"], Matrix.Translation(b(q)))


def _hero(b, sc):
    stand((0, 0, 1.9), doors=0)
    b.man((2.6, 4.3, 0), -100)
    b.camera((11.5, 8.0, 4.4), (0.0, 0.0, 2.35), 46)


def _side(b, sc):
    stand((0, 0, 1.8))
    b.man((-3.0, 4.2, 0), 90)
    b.sun(50)
    b.camera((0, 40, 1.9), (0, 0, 1.9), wide=11.5)


def _front(b, sc):
    stand((0, 0, 1.8))
    b.camera((40, 0, 1.9), (0, 0, 1.9), wide=8.5)


def _top(b, sc):
    stand((0, 0, 1.8), doors=0)
    b.camera((0, 0, 60), (0.001, 0, 0), wide=16)


def _belly(b, sc):
    stand((0, 0, 25), roll=-22, pitch=4, yaw=25)
    b.sun(-40)
    b.camera((7.5, -6.5, 18.0), (0, 0, 25.0), 44)


def _under(b, sc):
    stand((0, 0, 25), doors=0)
    b.sun(-40)
    b.camera((0.001, 0, 1.6), (0, 0, 25), wide=16)


def _bay(b, sc):
    stand((0, 0, 25), bombs=2)
    b.sun(-60)
    low = b.bpy.data.objects.new("fill", b.bpy.data.lights.new("fill", "AREA"))   # light off pale ground, or the bay is a black hole in the picture
    low.data.energy, low.data.size = 900, 8
    low.location, low.rotation_euler = (0.5, -2.0, 16.0), (math.radians(180), 0, 0)
    sc.collection.objects.link(low)
    b.camera((1.5, -1.5, 19.9), (-0.55, 0, 24.5), 48)


def _close(b, sc):
    stand((0, 0, 1.9), doors=0)
    b.camera((7.6, 3.6, 3.6), (2.6, 0.25, 2.2), 58)


def _back(b, sc):
    stand((0, 0, 1.9), doors=0)
    b.sun(140)
    b.camera((-9.5, 5.6, 4.9), (-1.6, 0.1, 2.3), 50)


def _levels(b, sc):
    for k in range(3):
        stand((0, 7.4 - 7.4 * k, 1.9), lod=k, yaw=-35)
    b.camera((24, 0.0, 12.0), (0, 0.6, 1.8), 36)


def _family(b, sc):
    """Beside the Sparrow, so that nobody takes one for the other."""
    stand((0, 5.2, 1.9), doors=0, yaw=-20)
    b.stand("sparrow", {}, at=(0, -5.6, 0), yaw=-20)
    b.camera((19, 2.0, 9.0), (-0.4, -0.2, 1.6), 33)


def _run(b, sc):
    """The run as the commander sees it: three craft at the rules' gap, 70 m up, their middle level, the Ox below."""
    v = json.load(open(os.path.join(common.MODELS, "ox.vehicle.json"), encoding="utf-8"))
    for piece, at in (("ox_hull", Vector()), ("ox_turret", b.blender(v["turret_at"])), ("ox_gun", b.blender(v["turret_at"]) + b.blender(v["gun_at"]))):
        ak.bring(piece, 1).matrix_world = Matrix.Translation((0, 58, 0)) @ Matrix.Translation(at)
    for y, x in ((10, -8), (0, 0), (-10, -8)):
        stand((x, y, 70), lod=1)
    b.sun(60)
    d, h = 80.0, Vector((0.66, -0.75, 0)).normalized()
    b.camera(h * d * math.cos(math.radians(46)) + Vector((0, 0, 68 + d * math.sin(math.radians(46)))), (-3, 0, 68), 52)


def falling(t, down=0.0):
    """A bomb t seconds after the craft (its origin 25 m up, its nose along Y) let it go, pushed down at `down` m/s: the rules' fall (RunLevel, RoundPath), turned as the picture turns it (FxRounds.Settled)."""
    k = min(1.0, t / 0.5)
    a = math.atan2((down + 8.83 * t) * k * k * (3 - 2 * k), 90)
    nose = Vector((0, 0, 25 - down * t - 0.5 * 8.83 * t * t))
    ak.bring("round_flight_bomb", 0).matrix_world = Matrix.Translation(nose - 0.475 * Vector((0, math.cos(a), -math.sin(a)))) @ Matrix.Rotation(math.radians(180) - a, 4, "X") @ Matrix.Rotation(math.radians(180), 4, "Y")


def _drop(b, sc):
    """Letting go on level ground, by the rules' own sums (120 m of line at 90 m/s: a bomb each third of a second): each falls straight down out of the bay, as fast ahead as the craft."""
    stand((0, 0, 25), bombs=1, yaw=90)
    for k in range(3):
        falling(0.28 + k / 3.0)
    b.sun(35)
    b.camera((15, 3.0, 20.5), (0, -0.2, 24.0), 48)


def _hill(b, sc):
    """A run up a slope of 40 m: its first bomb lands lowest and is pushed down hardest (10 m/s). One bomb, four moments a tenth of a second apart."""
    stand((0, 0, 25), bombs=3, yaw=90)
    for k in range(4):
        falling(k / 10.0, 10.0)
    b.sun(35)
    b.camera((15, 3.0, 18.5), (0, -0.2, 23.4), 48)


def _paint(b, sc):
    """Another army's colours through the same masks."""
    stand((0, 0, 1.9), doors=0, scheme={"plates": "4A5560", "coat": "39424B", "panel": "D8D2C2", "accent": "B03A2E", "band": "D9C27A"})
    b.camera((11.5, 8.0, 4.4), (0.0, 0.0, 2.35), 46)


VIEWS = {"hero": _hero, "side": _side, "front": _front, "top": _top, "belly": _belly, "under": _under, "bay": _bay, "close": _close, "back": _back, "levels": _levels, "family": _family, "run": _run, "drop": _drop, "hill": _hill, "paint": _paint}
