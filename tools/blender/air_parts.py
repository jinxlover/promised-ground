"""Pieces more than one of our aircraft carries (v0.3.10, build_air.py): the wing's section, wheels, seats, the door gun, lamps, skids, ringed fans, the medics' hand, shot holes.
Blender metres, X the front, Y the craft's left, Z up."""
import math
import random

import numpy as np
from mathutils import Matrix, Vector

import air_kit as ak
from air_kit import Part

UP = [(0.0, 0.03), (0.008, 0.16), (0.028, 0.28), (0.065, 0.39), (0.13, 0.47), (0.24, 0.50), (0.42, 0.49), (0.70, 0.41), (1.0, 0.27)]
LOW = [(1.0, -0.20), (0.70, -0.32), (0.42, -0.39), (0.24, -0.39), (0.13, -0.35), (0.065, -0.28), (0.028, -0.19), (0.008, -0.09)]


def foil(lead, chord, thick, mid, upper=UP, lower=LOW):
    """A wing's section as (x, z): blunt in front, square where the flap begins."""
    return [(lead - c * chord, mid + t * thick) for c, t in upper + lower]


def lerp(a, b, t):
    return a + (b - a) * t


def table(rows, x):
    """Straight lines between rows [(x, a, b, ...)] (x falling); the values at x."""
    if x >= rows[0][0]:
        return rows[0][1:]
    for p, q in zip(rows, rows[1:]):
        if p[0] >= x >= q[0]:
            t = (p[0] - x) / (p[0] - q[0])
            return tuple(lerp(a, b, t) for a, b in zip(p[1:], q[1:]))
    return rows[-1][1:]


def wheel(r=0.40, w=0.30):
    """A fat soft tyre on a solid iron disc, its axle along Y, the outer face at +Y."""
    p = Part("wheel")
    h = w / 2
    seg = 28
    tyre = [(r * 0.56, -h * 0.80, "rubber"), (r * 0.80, -h, "rubber"), (r * 0.93, -h * 0.90, "rubber"), (r * 0.985, -h * 0.62, "rubber"), (r, -h * 0.36, "rubber"),
            (r * 0.965, -h * 0.34, "rubber"), (r * 0.965, -h * 0.22, "rubber"), (r, -h * 0.20, "rubber"), (r, h * 0.20, "rubber"), (r * 0.965, h * 0.22, "rubber"),
            (r * 0.965, h * 0.34, "rubber"), (r, h * 0.36, "rubber"), (r * 0.985, h * 0.62, "rubber"), (r * 0.93, h * 0.90, "rubber"), (r * 0.80, h, "rubber"), (r * 0.56, h * 0.80, "rubber")]
    p.lathe((0, 0, 0), "y", tyre, seg, closed=True)
    disc = [(0, -h * 0.55, "iron"), (r * 0.50, -h * 0.55, "iron"), (r * 0.58, -h * 0.86, "iron"), (r * 0.62, -h * 0.80, "iron"), (r * 0.62, h * 0.80, "iron"), (r * 0.58, h * 0.88, "iron"),
            (r * 0.53, h * 0.80, "iron"), (r * 0.42, h * 0.42, "iron"), (r * 0.24, h * 0.46, "steel"), (r * 0.20, h * 0.80, "steel"), (0, h * 0.84, "steel")]
    p.lathe((0, 0, 0), "y", disc, 20)
    for k in range(8):
        a = 2 * math.pi * k / 8
        c = Vector((math.cos(a) * r * 0.335, h * 0.42, math.sin(a) * r * 0.335))
        p.rod(c, c + Vector((0, 0.022, 0)), 0.017, "steel", "d", 6)
    return p


def leg(length, r=0.07, side=0, fork=True, w=0.30):
    """A short leg from its trunnion (origin) straight down to the axle at (0, 0, -length): an oil strut, its scissors, a fork round the wheel. side: +1 the outer arm is at +Y only
    (a half fork), 0 both."""
    p = Part("leg")
    p.rod((0, -0.17, 0), (0, 0.17, 0), r * 0.95, "iron", "z", 14)
    for y in (-0.17, 0.17):
        p.rod((0, y * 0.95, 0), (0, y * 1.12, 0), r * 1.35, "steel", "s", 12)
    top = length * 0.50
    p.lathe((0, 0, 0), (0, 0, -1), [(0, -r * 0.6, "iron"), (r * 1.1, -r * 0.6, "iron"), (r * 1.15, r, "iron"), (r, r * 1.2, "iron"), (r, top - 0.05, "iron"), (r * 1.18, top - 0.045, "iron"),
                                    (r * 1.18, top, "steel"), (r * 0.72, top + 0.004, "steel"), (r * 0.72, length * 0.70, "steel")], 16)
    yoke = length * 0.70 if fork else length
    hw = w / 2 + 0.055
    z0 = -length * 0.66
    p.box((0, 0, z0), (0.15, 2 * hw if side == 0 else hw + 0.06, 0.09), "iron", bevel=0.015) if side == 0 else p.box((0, side * (hw / 2 - 0.02), z0), (0.15, hw + 0.06, 0.09), "iron", bevel=0.015)
    for s in ((-1, 1) if side == 0 else (side,)):
        low = [(0.065, s * hw - 0.022, z0), (-0.065, s * hw - 0.022, z0), (-0.065, s * hw + 0.022, z0), (0.065, s * hw + 0.022, z0)]
        end = [(0.05, s * hw - 0.022, -length - 0.05), (-0.05, s * hw - 0.022, -length - 0.05), (-0.05, s * hw + 0.022, -length - 0.05), (0.05, s * hw + 0.022, -length - 0.05)]
        p.prism(end, low, "iron", bevel=0.008)
        p.rod((0, s * (hw + 0.02), -length), (0, s * (hw + 0.055), -length), 0.045, "steel", "s", 10)
    p.rod((0, -hw if side <= 0 else -0.02, -length), (0, hw if side >= 0 else 0.02, -length), 0.035, "steel", "s", 10)
    # the scissors that stop it turning, the brake's pipe
    knee = Vector((r + 0.15, 0, -(top + length * 0.66) / 2))
    for y in (-0.035, 0.035):
        p.span((r * 0.9, y, -top + 0.03), knee + Vector((0, y, 0)), 0.026, "iron", "s")
        p.span(knee + Vector((0, y, 0)), (0.07, y, z0), 0.026, "iron", "s")
    p.rod(knee + Vector((0, -0.06, 0)), knee + Vector((0, 0.06, 0)), 0.02, "steel", "d", 8)
    p.tube([(-r - 0.02, 0.05, -0.05), (-r - 0.05, 0.05, -top * 0.6), (-r - 0.06, 0.05, -top - 0.06), (-0.06, 0.08, z0 + 0.03)], 0.011, "rubber", "d", 6)
    return p


def seat(p, at, face=1, high=0.95, cushion="canvas"):
    """An iron bucket with a canvas pad and belts; at: the floor under it, in the middle; face: +1 looks ahead, -1 back, "l"/"r" to a side."""
    turn = {1: 0, -1: 180, "l": 90, "r": -90}[face]
    m = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(turn), 4, "Z")
    r3 = m.to_3x3()

    def box(c, s, zone, kind="z", bevel=0.0, tip=0.0):
        p.box(m @ Vector(c), s, zone, kind, r3 @ Matrix.Rotation(math.radians(tip), 3, "Y"), bevel)
    box((0.02, 0, 0.36), (0.46, 0.46, 0.05), "iron", bevel=0.008)
    box((0.02, 0, 0.405), (0.42, 0.40, 0.06), cushion, bevel=0.015)
    box((-0.25, 0, 0.36 + high * 0.40), (0.05, 0.48, high * 0.82), "iron", bevel=0.01, tip=-7)
    box((-0.215, 0, 0.36 + high * 0.40), (0.05, 0.38, high * 0.66), cushion, bevel=0.015, tip=-7)
    for s in (-1, 1):
        box((-0.06, s * 0.235, 0.45), (0.34, 0.025, 0.16), "iron", "s")
        p.span(m @ Vector((0.18, s * 0.18, 0)), m @ Vector((0.10, s * 0.18, 0.35)), 0.035, "iron", "s")
        p.span(m @ Vector((-0.2, s * 0.18, 0)), m @ Vector((-0.12, s * 0.18, 0.35)), 0.035, "iron", "s")
        p.strip(m @ Vector((-0.17, s * 0.10, 0.36 + high * 0.72)), m @ Vector((-0.02, s * 0.13, 0.445)), r3 @ Vector((1, 0, 0.6)), 0.008, 0.045, "canvas", "d")


def door_gun():
    """The gun in our aircraft's doors, on its own post top (origin: the pivot). It looks along +X; it turns about Z and lifts about Y. Origin to muzzle 1.12 m."""
    p = Part("door_gun")
    p.rod((0, 0, -0.16), (0, 0, -0.04), 0.035, "steel", "s", 12)
    p.lathe((0, 0, -0.08), "z", [(0, 0, "iron"), (0.075, 0, "iron"), (0.08, 0.02, "iron"), (0.08, 0.035, "iron"), (0, 0.04, "iron")], 14)
    for s in (-1, 1):
        p.box((0.02, s * 0.068, 0.02), (0.16, 0.016, 0.17), "iron", bevel=0.004)
    p.rod((0, -0.09, 0.035), (0, 0.09, 0.035), 0.016, "steel", "d", 8)
    p.box((-0.03, 0, 0.045), (0.52, 0.098, 0.135), "iron", bevel=0.010)
    p.box((-0.02, 0, 0.122), (0.30, 0.088, 0.030), "iron", bevel=0.008)        # the feed cover
    p.hinge((0.14, 0, 0.128), "y", 0.10, 0.014)
    p.box((-0.315, 0, 0.045), (0.06, 0.085, 0.11), "steel", bevel=0.008)
    # the barrel in its holed sleeve, the mouth
    p.lathe((0.22, 0, 0.052), "x", [(0, 0, "iron"), (0.042, 0, "iron"), (0.047, 0.02, "iron"), (0.047, 0.50, "iron"), (0.040, 0.52, "iron"), (0.021, 0.525, "steel"), (0.021, 0.80, "steel"),
                                    (0.034, 0.805, "steel"), (0.034, 0.885, "steel"), (0.030, 0.90, "dark"), (0.014, 0.90, "dark"), (0.014, 0.84, "dark"), (0, 0.84, "dark")], 14)
    for k in range(6):
        for a in range(6):
            t = 2 * math.pi * (a + 0.5 * (k % 2)) / 6
            d = Vector((0, math.cos(t), math.sin(t)))
            p.rod(Vector((0.28 + 0.07 * k, 0, 0.052)) + d * 0.046, Vector((0.28 + 0.07 * k, 0, 0.052)) + d * 0.0485, 0.013, "dark", "d", 6)
    p.box((0.66, 0, 0.115), (0.02, 0.012, 0.07), "steel", "d")
    p.box((-0.18, 0, 0.155), (0.03, 0.05, 0.05), "iron", "d")
    # spade grips, the belt box at its side with the belt climbing in, the spent cases' bag
    for s in (-1, 1):
        p.rod((-0.34, s * 0.075, 0.00), (-0.43, s * 0.075, -0.005), 0.012, "iron", "s", 8)
        p.rod((-0.43, s * 0.075, -0.065), (-0.43, s * 0.075, 0.095), 0.019, "wood", "s", 10)
    p.rod((-0.34, -0.085, 0.0), (-0.34, 0.085, 0.0), 0.012, "iron", "d", 8)
    p.box((-0.03, 0.185, -0.055), (0.26, 0.15, 0.20), "olive", bevel=0.010)
    p.box((-0.03, 0.185, 0.052), (0.27, 0.16, 0.016), "olive", "s")
    p.strip((0.10, 0.262, -0.02), (-0.16, 0.262, -0.02), (0, 1, 0), 0.004, 0.035, "orange", "s")
    for k in range(8):
        t = k / 7
        c = Vector((-0.02, 0.17 - 0.115 * t, 0.075 + 0.055 * math.sin(math.pi * (0.25 + 0.7 * t))))
        p.rod(c + Vector((-0.062, 0, 0)), c + Vector((0.055, 0, 0)), 0.0105, "brass", "d", 6)
    p.box((-0.02, -0.115, -0.04), (0.22, 0.10, 0.17), "canvas", bevel=0.025)
    # a bent shield in two leaves, its slot over the barrel
    for s in (-1, 1):
        q = [(0.20, s * 0.065, -0.20), (0.13, s * 0.36, -0.16), (0.13, s * 0.36, 0.30), (0.20, s * 0.065, 0.34)]
        p.slab(q, 0.012, "plates", bevel=0.003, up=(1, 0, 0))
        p.bolts((0.196, s * 0.10, -0.15), (0.144, s * 0.32, -0.13), (1, 0, 0), 3, "steel", 0.011, 0.008)
        p.span((0.02, s * 0.075, 0.02), (0.185, s * 0.14, 0.08), 0.02, "iron", "d")
    return p


def lamp(r=0.13):
    """A search lamp on a fork: looks along +X, turns about Z, lifts about Y; origin where the fork turns."""
    p = Part("lamp")
    p.rod((0, 0, 0.06), (0, 0, 0.0), 0.035, "steel", "s", 10)
    p.box((0, 0, -0.01), (0.07, 2 * r + 0.07, 0.025), "iron", "s")
    for s in (-1, 1):
        p.box((0, s * (r + 0.028), -0.01 - r * 0.55), (0.05, 0.014, r * 1.2), "iron", "s")
    c = Vector((0.02, 0, -r - 0.045))
    p.lathe(c, "x", [(0, -r * 1.05, "iron"), (r * 0.55, -r * 0.98, "iron"), (r * 0.90, -r * 0.45, "iron"), (r, 0.0, "iron"), (r, r * 0.55, "iron"), (r * 1.07, r * 0.56, "steel"), (r * 1.07, r * 0.72, "steel"),
                     (r * 0.95, r * 0.72, "glass"), (0, r * 0.60, "glass")], 20)
    for k in range(3):
        p.rod(c + Vector((r * 0.75, -r * 0.9, (k - 1) * r * 0.5)), c + Vector((r * 0.75, r * 0.9, (k - 1) * r * 0.5)), 0.007, "steel", "d", 5)
    for k in range(4):
        p.lathe(c, "x", [(r * 0.97 - 0.03 * k, -r * (0.12 + 0.2 * k), "iron"), (r * 1.06 - 0.03 * k, -r * (0.14 + 0.2 * k), "iron"), (r * 1.06 - 0.03 * k, -r * (0.18 + 0.2 * k), "iron"),
                         (r * 0.97 - 0.03 * k, -r * (0.2 + 0.2 * k), "iron")], 16, "d")
    return p


def ring(p, at, r_out, r_in, high, grp, seg=44, zone="plates", band=None):
    """A fan's ring: a thick round-lipped duct standing about Z at its middle height; the inside is worn iron where the blades run."""
    t = r_out - r_in
    h = high / 2
    z = [(r_in, -h * 0.72, "iron"), (r_in, h * 0.45, zone), (r_in + t * 0.10, h * 0.78, zone), (r_in + t * 0.32, h * 0.97, zone), (r_in + t * 0.58, h, zone), (r_in + t * 0.84, h * 0.88, zone),
         (r_out, h * 0.60, band or zone), (r_out, h * 0.26, zone), (r_out - t * 0.05, -h * 0.55, zone), (r_in + t * 0.50, -h * 0.97, "iron"), (r_in + t * 0.28, -h, "iron"), (r_in + t * 0.08, -h * 0.94, "iron")]
    p.group(grp)
    p.lathe(at, "z", z, seg, closed=True)
    p.group(0)


def blades(n, r_root, r_tip, chord, hand=1, thick=0.035, z=0.0):
    """The fan's blades on their hub, origin at the hub's middle, turning about Z (hand +1: the pitch for turning the way Y goes to X seen from above is left to the code: it only
    sets which edge is up)."""
    p = Part("fan")
    p.lathe((0, 0, 0), "z", [(0, 0.24, "iron"), (0.05, 0.235, "iron"), (0.12, 0.19, "iron"), (0.165, 0.10, "iron"), (0.175, 0.02, "iron"), (0.175, -0.12, "iron"), (0.14, -0.14, "iron"), (0, -0.14, "iron")], 20)
    for k in range(n):
        a = 2 * math.pi * k / n
        turn = Matrix.Rotation(a, 4, "Z")
        rings = []
        for i, (f, pitch, c) in enumerate(((0.0, 42, 0.62), (0.12, 38, 0.86), (0.4, 28, 1.0), (0.7, 21, 1.0), (0.93, 17, 0.94), (1.0, 16, 0.80))):
            r = r_root + (r_tip - r_root) * f
            w = chord * c
            t = thick * (1 - 0.45 * f)
            m = turn @ Matrix.Translation((r, 0, z)) @ Matrix.Rotation(math.radians(hand * pitch), 4, "X")
            rings.append([m @ Vector(q) for q in ((0, -w * 0.5, -t * 0.10), (0, -w * 0.30, t * 0.45), (0, w * 0.08, t * 0.5), (0, w * 0.5, t * 0.06), (0, w * 0.5, -t * 0.06), (0, w * 0.05, -t * 0.42), (0, -w * 0.32, -t * 0.42))])
        p.loft(rings, "coat", zones=lambda i, k: "band" if i == 4 else None)
        p.rod(turn @ Vector((0.14, 0, z)), turn @ Vector((r_root + 0.06, 0, z)), 0.045, "steel", "s", 8)
    return p


def skid(p, y, x0, x1, z=0.0, wide=0.16, legs=(), top=0.8, inner=None, curl=0.30):
    """A broad plank skid with its nose turned up, on two bent legs to the body (legs: x places; top, inner: where they meet it)."""
    prof = [(x1 + curl, z + curl * 0.75), (x1 + curl * 0.75, z + curl * 0.36), (x1 + curl * 0.35, z + curl * 0.09), (x1, z), (x0, z), (x0 - 0.12, z + 0.05)]
    th = 0.045
    low = [Vector((x, 0, q)) for x, q in prof]
    rings = [[c + Vector((0, y - wide / 2, 0)), c + Vector((0, y + wide / 2, 0)), c + Vector((0, y + wide / 2, th)), c + Vector((0, y - wide / 2, th))] for c in low]
    p.loft(rings, "iron")
    p.loft([[q + Vector((0, (0.045 if k in (0, 3) else -0.045), 0)) + Vector((0, 0, th * 0.9)) for k, q in enumerate(r)] for r in rings[2:5]], "iron")
    s = 1 if y > 0 else -1
    inner = abs(y) * 0.55 if inner is None else inner
    for x in legs:
        a, k, b = Vector((x, y, z + 0.06)), Vector((x, y - s * 0.02, z + (top - z) * 0.45)), Vector((x, s * inner, top))
        p.box(a + Vector((0, 0, 0.03)), (0.24, wide * 0.9, 0.05), "iron", "s")
        p.tube([a, k, lv(k, b, 0.5) + Vector((0, s * 0.04, 0.03)), b], 0.052, "iron", "z", 10)
        p.rod(k + Vector((0, 0, -0.10)), k + Vector((0, 0, 0.10)), 0.068, "steel", "s", 10)
    if len(legs) > 1:
        p.rod((legs[0], y, z + 0.16), (legs[-1], y, z + 0.16), 0.028, "iron", "s", 8)


def lv(a, b, t):
    return Vector(a).lerp(Vector(b), t)


def hand(p2, c, size):
    """The medics' open hand: a mask over points (u, v) on a face, in a square of this size about c: palm, thumb and four fingers (the worn_medic's shape)."""
    u, v = (p2[0] - c[0]) / size, (p2[1] - c[1]) / size
    m = (np.abs(u) < 0.135) & (v > -0.33) & (v < -0.05)
    m |= (u > 0.12) & (u < 0.27) & (np.abs(v + 0.18 - (u - 0.12) * 0.55) < 0.05)
    for x, top in ((-0.104, 0.16), (-0.035, 0.27), (0.035, 0.29), (0.104, 0.22)):
        m |= (np.abs(u - x) < 0.027) & (v >= -0.06) & (v < top)
    return m


def digits(u, v, text, high):
    """Plain stencil numbers on a face: (u, v) metres from the middle, high the figures' height. A mask."""
    segs = {"0": "abcdef", "1": "bc", "2": "abged", "3": "abgcd", "4": "fgbc", "5": "afgcd", "6": "afgedc", "7": "abc", "8": "abcdefg", "9": "abcdfg"}
    w, t = high * 0.5, high * 0.16
    out = np.zeros(len(u), bool)
    step = w + high * 0.22
    for i, ch in enumerate(text):
        x = u - (i - (len(text) - 1) / 2) * step
        h = high / 2
        bar = {"a": (np.abs(x) < w / 2) & (np.abs(v - h + t / 2) < t / 2), "d": (np.abs(x) < w / 2) & (np.abs(v + h - t / 2) < t / 2), "g": (np.abs(x) < w / 2) & (np.abs(v) < t / 2),
               "b": (np.abs(x - w / 2 + t / 2) < t / 2) & (v > 0) & (v < h), "c": (np.abs(x - w / 2 + t / 2) < t / 2) & (v < 0) & (v > -h),
               "f": (np.abs(x + w / 2 - t / 2) < t / 2) & (v > 0) & (v < h), "e": (np.abs(x + w / 2 - t / 2) < t / 2) & (v < 0) & (v > -h)}
        for s in segs.get(ch, ""):
            out |= bar[s]
    return out & (np.abs(np.abs(v) - high * 0.25) > high * 0.025)   # the stencil's bridges


def torn(p, at, normal, r=0.16, seed=0):
    """A hole where something went through: a black gap, its skin bent out in leaves of bare iron."""
    n = Vector(normal).normalized()
    a = n.orthogonal().normalized()
    b = n.cross(a)
    rng = random.Random(seed)
    seg = 10
    edge = [(math.cos(2 * math.pi * k / seg), math.sin(2 * math.pi * k / seg), r * rng.uniform(0.65, 1.0)) for k in range(seg)]
    at = Vector(at)
    inner = [at + n * 0.006 + (a * c + b * s) * q for c, s, q in edge]
    p.prism([q - n * 0.004 for q in inner], inner, "dark", "s")
    for k in range(seg):
        if rng.random() < 0.12:
            continue
        k1 = (k + 1) % seg
        u, v = inner[k], inner[k1]
        out = ((u + v) / 2 - at).normalized()
        tip = (u + v) / 2 + out * r * rng.uniform(0.30, 0.75) + n * r * rng.uniform(0.20, 0.75)
        lift = n * 0.006
        p.solid([u, v, tip, u + lift, v + lift, tip + lift], [[0, 2, 1], [3, 4, 5], [0, 1, 4, 3], [1, 2, 5, 4], [2, 0, 3, 5]], "steel", "s")


def crumple(obj, amount, scale=1.6, seed=0, weight=None):
    """Bends a burnt shell: its points pushed about by slow noise (weight(co): how much of it, 0 to 1)."""
    co = np.zeros(len(obj.data.vertices) * 3, np.float32)
    obj.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    d = np.stack([ak.fbm(co * scale + 10 * k + seed, 3) - 0.5 for k in range(3)], -1) * 2 * amount
    if weight is not None:
        d *= weight(co)[:, None]
    obj.data.vertices.foreach_set("co", (co + d).ravel())
    obj.data.update()
    return obj


def bend(obj, at, axis, deg, side, soft=0.5):
    """Breaks a shell at a line: everything on one side of the plane through at (side: its normal, toward what turns) turns about axis there, the skin between stretched over soft
    metres."""
    at, axis, side = Vector(at), Vector(axis).normalized(), Vector(side).normalized()
    for v in obj.data.vertices:
        s = (v.co - at).dot(side)
        t = min(max(s / soft, 0.0), 1.0)
        if t > 0:
            v.co = at + Matrix.Rotation(math.radians(deg) * t * t * (3 - 2 * t), 3, axis) @ (v.co - at)
    obj.data.update()
    return obj
