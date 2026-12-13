"""The Sparrow, our strike craft (v0.3.10; GAME_BIBLE 8.55; E:/Dirtside-data/v0310-prep/20-aircraft-plan.md 2.1). Called by build_air.py.

12.0 m long (the barrels' mouths to the fins), 10.5 m across, 3.8 m tall on its wheels. Origin on the ground under its weight. A blunt eight-sided hull with thick plates bolted
over its nose, two crew one behind the other under an iron hood with slits of thick glass, short straight thick wings with a bomb rail each and flaps their whole length, one fat
engine standing on its back, twin fins either side of its breath, two plate air brakes on the tail, three short legs whose tyres fold only half away, a belly bay for the big bomb.
"""
import math

import numpy as np
from mathutils import Matrix, Vector

import air_break as br
import air_kit as ak
import air_parts as ap
from air_kit import Part, eight

# x, half width, bottom, top, lower corners, upper corners
HULL = [(5.55, 0.40, 1.24, 1.92, 0.16, 0.16), (5.30, 0.60, 1.10, 2.08, 0.24, 0.24), (4.30, 0.74, 0.99, 2.20, 0.30, 0.30), (3.40, 0.80, 0.95, 2.28, 0.33, 0.32), (1.00, 0.86, 0.95, 2.36, 0.36, 0.34),
        (-1.00, 0.86, 0.95, 2.36, 0.36, 0.34), (-3.00, 0.64, 1.14, 2.28, 0.27, 0.26), (-4.80, 0.42, 1.46, 2.16, 0.18, 0.17), (-5.72, 0.30, 1.62, 2.06, 0.13, 0.13)]
HINGE, FLAP, TIP = -0.72, 0.56, 5.05                         # the flaps' hinge line (x), their chord, the wing's end before its plate
ENGINE = Vector((0.0, 0.0, 3.00))                            # the engine's middle line
MAIN, NOSE_LEG = Vector((-0.42, 1.30, 1.20)), Vector((4.55, 0.0, 1.20))
LEG, WHEEL = 0.76, 0.44                                      # trunnion to axle, the tyre
BAY = (-1.86, 0.36, 0.36)                                    # x from, x to, half width
BRAKE = Vector((-3.10, 0.645, 1.78))
CLINKER = Vector((-4.28, 0.0, 1.375))
RACK_Y = (2.00, 2.75, 3.50)                                  # three hooks on each wing's rail
RACK_Z = 1.17
GUNS_Y, GUNS_Z = 0.30, 1.33
PILOT, GUNNER = Vector((2.62, 0.0, 1.38)), Vector((1.46, 0.0, 1.45))   # 3 cm of room over a helmet under the hood


def hull_at(x):
    return ap.table(HULL, x)


def wing_at(y):
    """lead, chord to the hinge, thickness, middle height at a place along the span."""
    t = (abs(y) - 0.6) / (TIP - 0.6)
    return ap.lerp(1.14, 0.96, t), ap.lerp(1.14, 0.96, t) - HINGE, ap.lerp(0.42, 0.31, t), ap.lerp(1.52, 1.63, t)


def wing_ring(y, grow=0.0):
    a, c, t, m = wing_at(y)
    return [(x, y, z) for x, z in ap.foil(a + grow, c + grow, t + 2 * grow, m)]


def well_cutter(y):
    p = Part("well")
    p.side_prism([(0.82, 0.90), (0.82, 1.64), (-0.06, 1.66), (-0.30, 1.50), (-0.66, 1.46), (-0.66, 0.90)], y - 0.25, y + 0.25, "bone")
    return p


def shell(state, G):
    """The hull's skin with everything cut out of it."""
    p = Part("hull_shell", G["hull"])
    p.loft([eight(x, w, zb, zt, cb, ct) for x, w, zb, zt, cb, ct in HULL], "plates")
    cock = Part("c1")
    cock.loft([[(x, y, z) for y, z in ((-w, zb), (w, zb), (w, 2.5), (-w, 2.5))] for x, w, zb in ((3.42, 0.40, 1.64), (3.21, 0.455, 1.62), (3.17, 0.465, 1.38), (1.02, 0.485, 1.38))], "bone")   # a level floor under the pilot's boots, a step over the nose leg's well; well inside the hood's own foot, or the skin shows a notch beside it
    nose = Part("c2")
    nose.box((4.00, 0, 1.12), (1.56, 0.50, 0.94), "bone")
    bay = Part("c3")
    bay.box(((BAY[0] + BAY[1]) / 2, 0, 1.18), (BAY[1] - BAY[0], 2 * BAY[2], 0.94), "bone")
    chute = Part("c4")
    chute.box((CLINKER.x - 0.25, 0, 1.50), (0.46, 0.30, 0.50), "iron")
    cuts = [cock, nose, bay, chute]
    for s in (-1, 1):
        g = Part("gun")   # the barrels lie in troughs cut into the nose
        g.box((5.30, s * GUNS_Y, GUNS_Z), (0.9, 0.15, 0.15), "iron")
        cuts.append(g)
    return ak.edges(ak.cut(p, cuts), 0.016)


def canopy(G):
    """The hood over the crew: a thick iron lid on a sloped frame, slits of glass along its sides, a wide one in front."""
    rows = [(3.78, 0.50, 0.40, 2.12, 2.27), (3.20, 0.57, 0.40, 2.12, 2.80), (2.95, 0.58, 0.41, 2.12, 2.88), (1.10, 0.58, 0.41, 2.12, 2.94), (0.62, 0.54, 0.36, 2.12, 2.68), (0.30, 0.46, 0.30, 2.12, 2.34)]

    def rings(inset, low):
        out = []
        for x, wb, wt, zb, zt in rows:
            zt = zt - inset * 1.1
            knee = zt - 0.22 * (zt - 2.2)
            out.append([(x - inset * (1.2 if x > 3 else -1.2 if x < 1 else 0), y, z) for y, z in ((wb - inset, low), (ap.lerp(wb, wt, 0.75) - inset, knee), (wt - 0.10, zt), (-wt + 0.10, zt), (-ap.lerp(wb, wt, 0.75) + inset, knee), (-wb + inset, low))])
        return out
    p = Part("canopy", G["hood"])
    p.loft(rings(0, 2.12), "plates")
    inside = Part("k1")
    inside.loft(rings(0.055, 2.0), "bone")
    cuts = [inside]
    front = Part("k2")   # the front slit: a level slot through the sloping plate, wide, not tall
    front.box((3.36, 0, 2.565), (0.9, 0.66, 0.20), "iron")
    cuts.append(front)
    for x0, x1 in ((3.02, 2.10), (1.94, 1.10)):
        side = Part("k3")
        side.box(((x0 + x1) / 2, 0, 2.565), (x0 - x1, 1.6, 0.20), "iron")
        cuts.append(side)
    return ak.edges(ak.cut(p, cuts), 0.010)


def glass():
    """The slits' thick panes, a piece of their own so that a close view may leave them out or draw them clear."""
    p = Part("glass")
    p.slab([(3.485, -0.33, 2.455), (3.485, 0.33, 2.455), (3.315, 0.33, 2.675), (3.315, -0.33, 2.675)], 0.035, "glass", up=(1, 0, 0.6))
    for s in (-1, 1):
        for x0, x1 in ((3.02, 2.10), (1.94, 1.10)):
            p.slab([(x0, s * 0.515, 2.46), (x1, s * 0.515, 2.46), (x1, s * 0.465, 2.67), (x0, s * 0.465, 2.67)], 0.03, "glass", up=(0, s, 0.2))
    return p


def wing(G, s, stub=False):
    end = TIP if not stub else 1.9
    p = Part("wing", G["wing"])
    ys = [0.62, 1.7, end] if not stub else [0.62, end]
    p.loft([wing_ring(s * y) for y in ys], "plates")
    w = ak.edges(ak.cut(p, [well_cutter(s * MAIN.y)]), 0.008, 50)
    q = Part("wing2", G["wing"])
    if not stub:
        # the squared end plate with its lamp and guard
        cap = [wing_ring(s * (TIP - 0.01), 0.035), wing_ring(s * (TIP + 0.13), 0.035), wing_ring(s * (TIP + 0.19), -0.01)]
        q.loft(cap, "plates")
        a, c, t, m = wing_at(TIP)
        q.rod((a - 0.10, s * (TIP + 0.12), m + t * 0.5 + 0.02), (a - 0.10, s * (TIP + 0.12), m + t * 0.5 + 0.10), 0.05, "glass", "s", 12)
        q.lathe((a - 0.10, s * (TIP + 0.12), m + t * 0.5 + 0.015), "z", [(0.075, 0, "iron"), (0.075, 0.03, "iron"), (0.052, 0.035, "iron")], 12, "s")
        # the flap hinges standing under the skin, three to a wing
        for y in (0.98, 2.55, 4.35):
            a, c, t, m = wing_at(y)
            q.side_prism([(HINGE + 0.36, m - 0.36 * t), (HINGE + 0.10, m - 0.62 * t), (HINGE - 0.16, m - 0.46 * t), (HINGE - 0.10, m - 0.12 * t), (HINGE + 0.36, m - 0.2 * t)], s * y - 0.035, s * y + 0.035, "iron", bevel=0.006)
        # walkway strip by the root, filler caps, tie-down rings
        a, c, t, m = wing_at(1.15)
        q.box((0.15, s * 1.18, m + 0.5 * t + 0.004), (1.0, 0.42, 0.012), "rubber", bevel=0.003)
        for y, x in ((2.1, 0.35), (3.4, 0.30)):
            a, c, t, m = wing_at(y)
            q.rod((x, s * y, m + 0.49 * t), (x, s * y, m + 0.49 * t + 0.018), 0.075, "iron", "z", 14)
            q.rod((x, s * y, m + 0.5 * t), (x, s * y, m + 0.5 * t + 0.03), 0.02, "steel", "d", 6)
    # the pod the leg folds into
    p = Part("pod", G["pod"])
    p.loft([eight(x, w_, zb, 1.52, cb, 0.06, s * MAIN.y) for x, w_, zb, cb in ((1.42, 0.17, 1.30, 0.06), (1.22, 0.30, 1.13, 0.11), (0.86, 0.36, 1.05, 0.12), (-0.80, 0.36, 1.05, 0.12), (-1.06, 0.26, 1.22, 0.08), (-1.25, 0.12, 1.38, 0.03))], "plates")
    pod = ak.edges(ak.cut(p, [well_cutter(s * MAIN.y)]), 0.010)
    return [w, q, pod]


def rail(p, s):
    """The bomb rail: a deep iron beam across under the wing on three posts, three hooks with their sway braces."""
    y0, y1 = RACK_Y[0] - 0.30, RACK_Y[2] + 0.30
    p.loft([[(0.16, s * y, z) for y, z in ((y0, 1.275), (y1, 1.295), (y1, 1.375), (y0, 1.355))], [(-0.10, s * y, z) for y, z in ((y0, 1.275), (y1, 1.295), (y1, 1.375), (y0, 1.355))]], "iron")
    for y in RACK_Y:
        a, c, t, m = wing_at(y)
        top = m - 0.36 * t
        p.side_prism([(0.34, top + 0.03), (0.13, 1.36), (-0.08, 1.36), (-0.22, top + 0.03)], s * y - 0.045, s * y + 0.045, "iron", bevel=0.008)
        p.box((0.03, s * y, 1.255), (0.36, 0.085, 0.05), "steel", bevel=0.006)
        for dx in (0.15, -0.10):
            for d in (-1, 1):
                p.span((dx, s * y + d * 0.03, 1.262), (dx, s * y + d * 0.115, 1.205), 0.018, "iron", "d")
                p.rod((dx, s * y + d * 0.115, 1.215), (dx, s * y + d * 0.115, 1.185), 0.018, "steel", "d", 8)
    p.tube([(0.10, s * (y0 + 0.02), 1.38), (0.12, s * (y0 - 0.25), 1.36), (0.12, s * (MAIN.y + 0.34), 1.28)], 0.014, "rubber", "d", 6)


def engine(p, G, burnt=False):
    """The engine on its back: a thick-lipped mouth with bars across it, the fan behind, three hoops round the cowl, louvres, the scorched pipe, the pedestal it stands on."""
    cx = ENGINE
    p.group(G["engine"])
    p.lathe(cx, "x", [(0.0, -0.42, "dark"), (0.41, -0.42, "iron"), (0.43, 0.05, "iron"), (0.46, 0.28, "steel"), (0.50, 0.34, "steel"), (0.545, 0.35, "steel"), (0.585, 0.30, "plates"), (0.615, 0.12, "plates"),
                      (0.635, -0.40, "plates"), (0.64, -1.10, "plates"), (0.625, -1.95, "plates"), (0.575, -2.65, "plates"), (0.50, -3.15, "plates"), (0.475, -3.22, "iron"), (0.44, -3.24, "hot"), (0.41, -3.55, "hot"),
                      (0.36, -3.95, "hot"), (0.335, -3.96, "hot"), (0.345, -3.60, "dark"), (0.36, -3.30, "dark"), (0.0, -3.28, "dark")], 32)
    p.group(0)
    for k in range(13):   # the fan's blades, seen through the bars
        a = 2 * math.pi * k / 13
        d, t = Vector((0, math.cos(a), math.sin(a))), Vector((0, -math.sin(a), math.cos(a)))
        c = cx + Vector((-0.25, 0, 0))
        q = [c + d * 0.10 + t * 0.03 + Vector((0.05, 0, 0)), c + d * 0.40 + t * 0.07 + Vector((0.02, 0, 0)), c + d * 0.40 - t * 0.07 + Vector((-0.08, 0, 0)), c + d * 0.10 - t * 0.05 + Vector((-0.08, 0, 0))]
        p.slab(q, 0.008, "steel", "s", up=(1, 0, 0))
    p.lathe(cx, "x", [(0.12, -0.36, "steel"), (0.125, -0.15, "steel"), (0.09, -0.02, "steel"), (0.0, 0.05, "steel")], 16)
    for k in range(5):   # bars keep stones out
        y = (k - 2) * 0.165
        z = math.sqrt(max(0.49 ** 2 - y * y, 0.01))
        p.rod(cx + Vector((0.30, y, -z)), cx + Vector((0.30, y, z)), 0.014, "iron", "s", 6)
    p.rod(cx + Vector((0.31, -0.49, 0)), cx + Vector((0.31, 0.49, 0)), 0.014, "iron", "s", 6)
    for x, r in ((-0.55, 0.638), (-1.95, 0.628), (-3.02, 0.53)):
        p.lathe(cx, "x", [(r - 0.02, x - 0.045, "iron"), (r + 0.022, x - 0.04, "iron"), (r + 0.022, x + 0.04, "iron"), (r - 0.02, x + 0.045, "iron")], 32)
        for a in (50, -50):
            d = Vector((0, math.sin(math.radians(a)), math.cos(math.radians(a))))
            p.box(cx + Vector((x, 0, 0)) + d * (r + 0.035), (0.11, 0.06, 0.05), "steel", "d", Matrix.Rotation(math.radians(-a), 3, "X"))
    # the orange plate, bent over the top: how our own guns know us
    p.arc_plate(cx, (1, 0, 0), 0.632, -38, 38, -1.78, -0.74, 0.020, "accent", seg=8)
    for s in (-1, 1):
        for x in (-0.80, -1.26, -1.72):
            d = Vector((0, s * math.sin(math.radians(33)), math.cos(math.radians(33))))
            p.rod(cx + Vector((x, 0, 0)) + d * 0.650, cx + Vector((x, 0, 0)) + d * 0.664, 0.020, "steel", "d", 6)
        # louvres on the cowl's sides, hot air's way out
        for k in range(6):
            x = -2.12 - 0.105 * k
            for a in (78, 100):
                d = Vector((0, s * math.sin(math.radians(a)), math.cos(math.radians(a))))
                r = 0.615 - 0.075 * k * 0.6 / 0.6 * 0.10 - max(0, (k - 4)) * 0.012
                p.box(cx + Vector((x, 0, 0)) + d * (r + 0.004), (0.07, 0.15, 0.022), "dark" if a == 78 else "iron", "s", Matrix.Rotation(math.radians(-s * a), 3, "X") @ Matrix.Rotation(math.radians(16), 3, "Y"))
        # steam and oil pipes from the hull into its flank
        p.tube([(-0.35, s * 0.50, 2.30), (-0.35, s * 0.56, 2.48), (-0.48, s * 0.585, 2.62), (-0.80, s * 0.60, 2.72), (-1.30, s * 0.605, 2.74)], 0.040, "iron", "z", 8)
        p.tube([(-0.98, s * 0.46, 2.30), (-1.0, s * 0.54, 2.46), (-1.18, s * 0.59, 2.60), (-1.75, s * 0.60, 2.66), (-2.4, s * 0.54, 2.68)], 0.026, "brass", "z", 8)
        for x, z in ((-0.80, 2.72), (-1.30, 2.74), (-1.75, 2.66)):
            p.lathe((x, s * 0.60, z), (1, 0, 0), [(0.045, -0.02, "steel"), (0.056, -0.015, "steel"), (0.056, 0.015, "steel"), (0.045, 0.02, "steel")], 10, "d")
    # the pedestal
    p.group(G["pod"])
    p.loft([[(x, y, z) for y, z in ((-w, 2.22), (w, 2.22), (w * 0.72, 2.66), (-w * 0.72, 2.66))] for x, w in ((0.22, 0.10), (-0.15, 0.34), (-2.35, 0.34), (-3.05, 0.08))], "plates")
    p.group(0)


def tail(p, G):
    """The tailplane and the two fins at its ends, squared like everything else."""
    p.group(G["tail"])
    prof = [(-4.72, 0.0), (-4.76, 0.045), (-4.92, 0.075), (-5.45, 0.06), (-5.86, 0.022), (-5.86, -0.022), (-5.45, -0.06), (-4.92, -0.075), (-4.76, -0.045)]
    p.loft([[(x, y, 1.98 + z) for x, z in prof] for y in (-2.12, -0.2, 0.2, 2.12)], "plates")
    for s in (-1, 1):
        y = s * 2.12
        out = [(-4.46, 1.72), (-4.40, 2.02), (-4.86, 3.66), (-4.98, 3.80), (-5.74, 3.80), (-5.86, 3.70), (-6.00, 2.10), (-5.92, 1.62), (-5.55, 1.48), (-4.80, 1.48)]
        mid = [(-4.62 if x > -4.7 else x + 0.10 if x > -5.0 else x - 0.0, z) for x, z in out]
        # thick in the middle, thin at the edge
        c = (sum(x for x, _ in out) / len(out), sum(z for _, z in out) / len(out))
        small = [(c[0] + (x - c[0]) * 0.84, c[1] + (z - c[1]) * 0.90) for x, z in out]
        p.loft([[(x, y - 0.075, z) for x, z in small], [(x, y - 0.045, z) for x, z in out], [(x, y + 0.045, z) for x, z in out], [(x, y + 0.075, z) for x, z in small]], "plates")
        # the rudder's hinge line: two dark joints and the push rod
        for z in (1.95, 2.75, 3.45):
            p.rod((-5.36, y - 0.095, z), (-5.36, y + 0.095, z), 0.030, "steel", "d", 8)
        p.span((-5.05, y - s * 0.09, 2.20), (-5.50, y - s * 0.10, 2.20), 0.018, "steel", "d")
        p.rod((-5.92, y, 3.50), (-5.98, y, 3.50), 0.035, "glass", "s", 10)
    p.group(0)
    for s in (-1, 1):   # struts from the hull to the tailplane
        p.span((-5.0, s * 0.30, 1.58), (-5.15, s * 1.15, 1.94), 0.055, "iron", "s")


def noseplates(G, s):
    """Thick plates bolted over the nose, each with its own edge: they take what is thrown up from below and in front."""
    p = Part("plates", G["nose"])
    th = 0.030

    def skin(x, k):
        w, zb, zt, cb, ct = ap.table(HULL, x)
        o = eight(x, w, zb, zt, cb, ct)
        return Vector(o[k])
    order = {1: (5, 4), 2: (4, 3), 3: (6, 5)}   # strips of the section on the craft's right; the left is the mirror
    for xs in ((5.28, 4.42), (4.36, 3.52)):
        for strip, (a, b) in order.items():
            q = [skin(xs[0], a), skin(xs[0], b), skin(xs[1], b), skin(xs[1], a)]
            mid = (q[0] + q[1] + q[2] + q[3]) / 4
            q = [mid + (v - mid) * 0.965 for v in q]
            n = (q[1] - q[0]).cross(q[3] - q[0]).normalized()
            if n.y * 1 > 0:
                n = -n
            q = [v + n * th for v in q]
            if s > 0:
                q = [Vector((v.x, -v.y, v.z)) for v in q][::-1]
                n = Vector((n.x, -n.y, n.z))
            p.slab(q, th, "plates", bevel=0.007, up=n)
    return p


def inside(p):
    """What the slits, the open bay and the wells show."""
    p.box((GUNNER.x, 0, GUNNER.z - 0.03), (0.95, 0.90, 0.05), "iron", "s")                  # the boards under the gunner's seat
    ap.seat(p, PILOT, 1, 0.80)
    ap.seat(p, GUNNER, 1, 0.80)
    for f, hood in ((PILOT, 0.62), (GUNNER, 0.60)):
        x = f.x + hood
        p.box((x, 0, f.z + 0.56), (0.07, 0.86, 0.40), "iron", bevel=0.012)
        for k, (y, z, r) in enumerate(((-0.28, 0.64, 0.055), (-0.14, 0.64, 0.055), (0.14, 0.64, 0.055), (0.28, 0.64, 0.055), (0.0, 0.62, 0.075), (-0.21, 0.49, 0.045), (0.21, 0.49, 0.045))):
            c = Vector((x - 0.036, y, f.z + z))
            p.lathe(c, (-1, 0, 0), [(r, 0, "brass"), (r, 0.016, "brass"), (r * 0.82, 0.016, "glass"), (0, 0.010, "glass")], 12, "s")
        ap.stick(p, f + Vector((0.36, 0, 0)), f + Vector((0.295, 0, 0.40)), f + Vector((0.28, 0, 0.49)), f + Vector((0.275, 0, 0.58)), 0.017)
        p.box((f.x + 0.16, 0.38, f.z + 0.36), (0.30, 0.08, 0.12), "iron", "s")               # the lever where his left fist is: 0.26 ahead, 0.33 to the left (the clips pilot and gun_seat)
        p.rod((f.x + 0.22, 0.37, f.z + 0.42), (f.x + 0.26, 0.335, f.z + 0.60), 0.012, "orange", "s", 6)
    p.box((3.08, 0, 2.46), (0.10, 0.16, 0.10), "iron", "s")                                  # the gunsight on the coaming
    p.box((2.02, 0, 2.06), (0.04, 0.99, 0.86), "iron", "s")                                  # the plate between the two
    # the bay's ribs, cradle and lamp
    for x in np.linspace(BAY[0] + 0.16, BAY[1] - 0.16, 6):
        for s in (-1, 1):
            p.box((x, s * 0.335, 1.28), (0.05, 0.05, 0.66), "iron", "s")
        p.box((x, 0, 1.615), (0.05, 0.72, 0.06), "iron", "s")
    p.box((-0.75, 0, 1.56), (1.30, 0.12, 0.07), "iron", bevel=0.008)
    for x in (-0.40, -1.10):
        p.box((x, 0, 1.515), (0.06, 0.44, 0.05), "iron", bevel=0.006)
        for s in (-1, 1):
            p.rod((x, s * 0.19, 1.50), (x, s * 0.165, 1.455), 0.022, "steel", "d", 8)
    p.tube([(BAY[0] + 0.1, 0.30, 1.56), (-0.9, 0.30, 1.56), (BAY[1] - 0.1, 0.30, 1.56)], 0.02, "brass", "s", 6)


def outside(p, G, state):
    """Everything bolted on."""
    # the two barrels, in their troughs
    for s in (-1, 1):
        p.lathe((4.95, s * GUNS_Y, GUNS_Z), "x", [(0, 0, "iron"), (0.055, 0, "iron"), (0.055, 0.42, "iron"), (0.040, 0.46, "steel"), (0.033, 0.48, "steel"), (0.031, 0.86, "steel"), (0.047, 0.865, "steel"),
                                                  (0.047, 1.02, "steel"), (0.040, 1.05, "steel"), (0.018, 1.05, "dark"), (0.016, 0.9, "dark"), (0, 0.9, "dark")], 14)
        p.box((5.56, s * GUNS_Y, GUNS_Z + 0.115), (0.14, 0.24, 0.035), "iron", bevel=0.006)
        for k in range(3):
            p.rod((5.83 + 0.045 * k, s * GUNS_Y - 0.048, GUNS_Z), (5.83 + 0.045 * k, s * GUNS_Y + 0.048, GUNS_Z), 0.011, "dark", "d", 6)
    # the white number plate on the nose's face, the lamp under it, tow eye
    p.box((5.565, 0, 1.66), (0.02, 0.46, 0.24), "panel", bevel=0.004)
    p.bolts((5.574, -0.20, 1.565), (5.574, 0.20, 1.565), (1, 0, 0), 2, "steel", 0.012, 0.008)
    p.lathe((5.53, 0, 1.40), "x", [(0.10, 0, "iron"), (0.10, 0.07, "iron"), (0.085, 0.075, "glass"), (0, 0.055, "glass")], 16)
    p.rod((5.30, 0.0, 1.08), (5.30, 0.0, 1.00), 0.035, "iron", "s", 8)
    # steps and handles up the left side, the crew's way in; the hood's rails and handles
    for x, z in ((1.75, 1.30), (1.55, 1.62), (2.75, 1.30), (2.90, 1.62)):
        w = hull_at(x)[0]
        p.box((x, w + 0.055, z), (0.24, 0.11, 0.022), "iron", "s")
        p.span((x - 0.10, w + 0.10, z), (x - 0.10, w, z - 0.10), 0.016, "iron", "d")
    for x in (2.55, 1.50):
        for s in (-1, 1):
            p.tube([(x + 0.14, s * 0.35, 2.885), (x + 0.12, s * 0.35, 2.955), (x - 0.12, s * 0.35, 2.955), (x - 0.14, s * 0.35, 2.885)], 0.011, "steel", "d", 6)
        p.box((x, 0, 2.925 if x > 2 else 2.945), (0.74, 0.52, 0.03), "plates", bevel=0.010)
        p.hinge((x - 0.38, 0, 2.95), "y", 0.40, 0.018)
    p.box((2.02, 0, 2.93), (0.10, 0.80, 0.035), "iron", bevel=0.006)
    # an air probe on the left wing, the wireless wire from hood to fin, belly aerial, drain pipes
    a, c, t, m = wing_at(4.2)
    p.rod((a - 0.1, 4.2, m), (a + 0.52, 4.2, m), 0.016, "steel", "s", 8)
    p.rod((0.52, 0.22, 2.60), (0.42, 0.22, 3.05), 0.010, "iron", "d", 6)
    p.rod((-2.45, 0, 1.12), (-2.62, 0, 0.82), 0.012, "iron", "d", 6)
    for s in (-1, 1):
        p.tube([(-2.2, s * 0.42, 1.10), (-2.3, s * 0.42, 0.98), (-2.42, s * 0.42, 0.95)], 0.020, "iron", "s", 8)
        # the coal hatches behind the cockpit, where the bunkers are filled, with black round them
        p.box((0.36, s * 0.64, 2.24), (0.46, 0.30, 0.03), "iron", bevel=0.008, rot=Matrix.Rotation(math.radians(-s * 45), 3, "X"))
        p.rod((0.36, s * 0.66, 2.25), (0.36, s * 0.70, 2.29), 0.03, "steel", "d", 8)
    # belly plates aft of the bay, and the keel strips it can slide home on
    for s in (-1, 1):
        p.loft([[(x, s * y + d, z) for d, z in ((-0.035, zb + 0.02), (0.035, zb + 0.02), (0.035, zb - 0.045), (-0.035, zb - 0.045))] for x, y, zb in ((3.10, 0.40, 0.955), (0.6, 0.44, 0.95), (-1.0, 0.44, 0.95), (-2.9, 0.33, 1.13))], "iron")
    p.box((-2.42, 0, 1.075), (0.80, 0.42, 0.022), "plates", bevel=0.006, rot=Matrix.Rotation(math.radians(5.4), 3, "Y"))
    # the chute's lip and the cinders caught on it
    p.box((CLINKER.x - 0.50, 0, 1.415), (0.03, 0.36, 0.05), "iron", "s")
    for k in range(5):
        p.rod((CLINKER.x - 0.10 - 0.07 * k, 0.11 - 0.05 * (k % 3), 1.52 + 0.02 * (k % 2)), (CLINKER.x - 0.06 - 0.07 * k, 0.08 - 0.05 * (k % 3), 1.56), 0.03, "ash", "d", 5)
    # the legs' trunnion brackets in their wells
    for at in (Vector((MAIN.x, MAIN.y, MAIN.z)), Vector((MAIN.x, -MAIN.y, MAIN.z)), NOSE_LEG):
        for s in (-1, 1):
            p.box(at + Vector((0, s * 0.225, 0.06)), (0.16, 0.03, 0.24), "iron", "s")


def belly(p, G):
    """The left half of the underside, the side the men see: plates over the flat floor, thicker ones along the lower slopes, plates and covers under the wing, a pad for the jack,
    drains and rings."""
    down = (0, 0, -1)
    p.group(G["belly"])

    def two(x, k):
        w, zb, zt, cb, ct = hull_at(x)
        return ((x, 0.035, zb), (x, w - cb - 0.10, zb)) if k == 0 else ((x, w - cb + 0.03, zb + 0.03), (x, w - 0.03, zb + cb - 0.03))
    for i, (a, b) in enumerate(((3.10, 2.28), (2.24, 1.36), (1.32, 0.46), (-2.92, -3.50), (-3.54, -4.10))):
        (q0, q1), (q2, q3) = two(a, 0), two(b, 0)
        if a < 0:
            q1, q3 = (a, hull_at(a)[0] - hull_at(a)[3] - 0.02, hull_at(a)[1]), (b, hull_at(b)[0] - hull_at(b)[3] - 0.02, hull_at(b)[1])
        ap.belly_plate(p, [q0, q1, q3, q2], (0.17 if a < 0 else 0, 0, -1), "coat" if i in (1, 3) else "plates", 0.018, 3 if a > 0 else 2)
    for i, (a, b) in enumerate(((3.38, 2.50), (2.46, 1.54), (1.50, 0.62), (0.58, -0.30), (-0.34, -1.22), (-1.26, -1.98), (-2.02, -2.90), (-2.96, -3.90))):
        (q0, q1), (q2, q3) = two(a, 1), two(b, 1)
        ap.belly_plate(p, [q0, q1, q3, q2], (0.1 if a < -1 else 0, 1, -1), "coat" if i in (2, 5) else "plates", 0.016 + 0.006 * (i % 2), 3)
    for i, (y0, y1) in enumerate(((1.74, 2.60), (2.64, 3.56), (3.60, 4.36))):   # bolted over the spars, between the rail and the flap, and ahead of the rail
        for x0, x1, zone in ((0.72, 0.40, "plates"), (-0.22, -0.40, "coat" if i == 1 else "plates")):
            q = []
            for x, y in ((x0, y0), (x0, y1), (x1, y1), (x1, y0)):
                lead, c, t, m = wing_at(y)
                q.append((x, y, m + t * ap.table([(1.0, -0.20), (0.70, -0.32), (0.42, -0.39), (0.24, -0.39), (0.13, -0.35), (0.065, -0.28)], (lead - x) / c)[0]))
            ap.belly_plate(p, [q[0], q[3], q[2], q[1]], (0.15, 0, -1), zone, 0.012, 0)
            n = Vector((0.10, 0, -1)).normalized()
            for e in ((0, 1), (3, 2)):
                a, b = Vector(q[e[0]]), Vector(q[e[1]])
                p.bolts(a + n * 0.010, b + n * 0.010, n, 3, "iron", 0.019, 0.013)
    p.group(0)
    for y in (2.38, 3.12, 4.62):   # round covers: a hand goes in here to the flap's rods
        lead, c, t, m = wing_at(y)
        p.lathe((0.26, y, m - 0.375 * t), (0.04, 0, -1), [(0.085, -0.01, "iron"), (0.085, 0.012, "iron"), (0.070, 0.018, "iron"), (0.030, 0.018, "steel"), (0, 0.018, "steel")], 12)
    lead, c, t, m = wing_at(1.86)
    p.box((-0.05, 1.86, m - 0.39 * t - 0.008), (0.22, 0.22, 0.03), "iron", bevel=0.006)      # the jack's pad
    for x in (2.72, 0.60):
        ap.drain(p, (x, 0.30, 0.932), down)
    ap.tie_ring(p, (3.18, 0.30, 0.955), down)
    ap.tie_ring(p, (-3.98, 0.12, 1.31), (0.17, 0, -1))
    ap.hatch(p, (1.80, 0.19, 0.932), down, (0.40, 0.24))


def broken_engine(G):
    """The engine as it is found by a wreck, or flying from one: torn off behind its last hoop and holed in its flank, so the casing, the burner cans, the blades and the shaft show."""
    p = Part("we")
    engine(p, G)
    cowl, rest = br.biggest(p.finish())
    c0 = ENGINE
    seg = 36
    rim = [-2.16 + 0.34 * float(v) for v in (ak.fbm(np.array([[math.cos(2 * math.pi * k / seg) * 1.7, math.sin(2 * math.pi * k / seg) * 1.7, 3.0] for k in range(seg)], np.float32), 4, 0.75) - 0.5) * 3.2]

    def way(k):
        t = 2 * math.pi * k / seg
        return Vector((0, math.cos(t), math.sin(t)))

    def behind():
        q = Part("behind")
        rows = [(0.0, lambda k: -2.16), (0.30, lambda k: rim[k]), (1.7, lambda k: rim[k]), (1.7, lambda k: -6.0), (0.0, lambda k: -6.0)]
        vs = [[q.bm.verts.new(c0 + Vector((-2.16 if i == 0 else -6.0, 0, 0)))] * seg if r == 0 else [q.bm.verts.new(c0 + Vector((x(k), 0, 0)) + way(k) * r) for k in range(seg)] for i, (r, x) in enumerate(rows)]
        q.skin(vs, lambda i, k: "iron", "s")
        return q
    hollow = Part("hollow")
    hollow.lathe(c0, "x", [(0, -0.47, "iron"), (0.555, -0.47, "iron"), (0.578, -1.1, "iron"), (0.565, -1.95, "iron"), (0.50, -2.65, "iron"), (0.40, -3.1, "iron"), (0, -3.1, "iron")], 24, "s")
    cowl = ak.cut(cowl, [hollow, behind()])
    cowl, _ = br.pierce(cowl, c0 + Vector((-1.36, -0.64, 0.10)), (0, -1, 0.1), 0.40, 5, deep=0.05, inside=False)
    rest = br.cut_big(rest, behind, lambda v: v.x < -2.10)
    q = Part("core")
    q.lathe(c0, "x", [(0, -0.46, "iron"), (0.28, -0.46, "iron"), (0.33, -0.80, "iron"), (0.30, -1.20, "hot"), (0.24, -1.75, "hot"), (0.30, -2.10, "iron"), (0.28, -2.36, "iron"), (0.12, -2.42, "steel"), (0.075, -2.46, "steel"), (0.070, -2.96, "steel"), (0, -2.93, "steel")], 14, "s")
    for x, n, lean in ((-0.72, 14, 0.06), (-0.98, 14, 0.06), (-2.02, 14, -0.07), (-2.28, 14, -0.07)):
        for k in range(n):
            a = 2 * math.pi * k / n + x
            if x < -2.2 and k in (3, 4, 9):
                continue   # these are gone
            d, t = Vector((0, math.cos(a), math.sin(a))), Vector((0, -math.sin(a), math.cos(a)))
            tip = 0.565 if x > -2.2 else 0.50 - 0.06 * (k % 3)
            b = c0 + Vector((x, 0, 0))
            off = Vector((-0.10 if x < -2.2 and k % 4 == 1 else 0, 0, 0))
            q.slab([b + d * 0.27 + Vector((0.045, 0, 0)), b + d * tip + t * lean + Vector((0.035, 0, 0)) + off, b + d * tip - t * lean * 0.2 + Vector((-0.045, 0, 0)) + off, b + d * 0.27 + Vector((-0.045, 0, 0))], 0.010, "steel", "s", up=(1, 0, 0))
    for k in range(7):   # the burner cans
        a = 2 * math.pi * k / 7
        d = Vector((0, math.cos(a), math.sin(a)))
        q.rod(c0 + Vector((-1.22, 0, 0)) + d * 0.43, c0 + Vector((-1.80, 0, 0)) + d * 0.40, 0.085, "hot", "s", 8, 0.070)
        q.span(c0 + Vector((-1.12, 0, 0)) + d * 0.28, c0 + Vector((-1.12, 0, 0)) + d * 0.585, 0.035, "iron", "s")
    for a, r, z in ((0.6, 0.50, "brass"), (2.3, 0.46, "iron"), (4.4, 0.50, "brass")):   # pipes pulled out with it
        d, t = Vector((0, math.cos(a), math.sin(a))), Vector((0, -math.sin(a), math.cos(a)))
        q.tube([c0 + Vector((-1.75, 0, 0)) + d * r, c0 + Vector((-2.2, 0, 0)) + d * r, c0 + Vector((-2.55, 0, 0)) + d * (r - 0.06) + t * 0.10, c0 + Vector((-2.74, 0, 0)) + d * (r + 0.06) + t * 0.22], 0.026, z, "s", 7)
        q.span(c0 + Vector((-1.85, 0, 0)) + d * 0.26, c0 + Vector((-1.85, 0, 0)) + d * 0.57, 0.03, "iron", "s")
    import random
    rng = random.Random(12)
    k = 0
    while k < seg:
        w = rng.choice((1, 2, 2, 3))
        if rng.random() < 0.8:
            a, b = [c0 + Vector((rim[j % seg], 0, 0)) + way(j) * ap.table([(-1.1, 0.625), (-1.95, 0.61), (-2.65, 0.56), (-3.15, 0.49)], rim[j % seg])[0] for j in (k, k + w)]
            if (b - a).length > 0.03:
                d = way(k + w / 2)
                br.leaf(q, a, b, Vector((-1, 0, 0)), d * rng.choice((1, 1, -0.5)), rng.uniform(0.10, 0.30), rng, "iron", 0.012)
        k += w
    return ak.join([cowl, rest, q], "we")


def flap(G, s):
    p = Part("flap", G["wing"])
    up = [(0.0, 0.02), (0.03, 0.23), (0.14, 0.27), (0.55, 0.15), (1.0, 0.025)]
    low = [(1.0, -0.025), (0.5, -0.10), (0.12, -0.19), (0.03, -0.16)]
    rings = []
    for y in (0.90, 2.9, 5.0):
        a, c, t, m = wing_at(y)
        rings.append([(HINGE - 0.012 - cx * FLAP, s * y, m + tz * t) for cx, tz in up + low])
    p.loft(rings, "plates")
    for y in (0.98, 2.55, 4.35):
        a, c, t, m = wing_at(y)
        p.side_prism([(HINGE - 0.05, m - 0.15 * t), (HINGE - 0.05, m - 0.30 * t), (HINGE - 0.30, m - 0.12 * t)], s * y - 0.022, s * y + 0.022, "iron", "s")
    return p


def brake(s):
    """One of the two plates on the tail, shut against its side; hinged along its front edge."""
    p = Part("brake")
    w1 = hull_at(-4.22)[0] + 0.012
    w0 = BRAKE.y
    q = [(BRAKE.x, s * w0, 1.50), (-4.22, s * w1, 1.58), (-4.22, s * w1, 2.03), (BRAKE.x, s * w0, 2.04)]
    n = Vector((-(w0 - w1), s * (BRAKE.x + 4.22), 0)).normalized()
    out = Vector((n.x, n.y, 0))
    p.slab([Vector(v) + out * 0.034 for v in q], 0.030, "plates", bevel=0.007, up=out)
    a, b = Vector((BRAKE.x, s * w0, 0)), Vector((-4.22, s * w1, 0))
    for i in range(5):
        for j in range(2):
            c = a.lerp(b, 0.22 + 0.16 * i) + Vector((0, 0, 1.68 + 0.20 * j)) + out * 0.033
            p.lathe(c, out, [(0.046, 0, "iron"), (0.046, 0.007, "iron"), (0.034, 0.007, "dark"), (0, 0.002, "dark")], 10, "s")
    for z in (1.58, 1.80, 1.97):
        p.hinge((BRAKE.x, s * (w0 + 0.02), z), "z", 0.10, 0.026)
    p.span(a.lerp(b, 0.1) + Vector((0, 0, 1.80)), a.lerp(b, 0.75) + Vector((0, 0, 1.80)), 0.03, "iron", "s")
    return p


def bay_door(s):
    """One long half of the bay's floor, hinged along its outer edge; shut it lies flush under the belly."""
    p = Part("door")
    x0, x1, w = BAY
    p.box(((x0 + x1) / 2, s * w / 2, 0.938), (x1 - x0 - 0.02, w - 0.012, 0.024), "plates", bevel=0.005)
    p.box(((x0 + x1) / 2, s * w / 2, 0.957), (x1 - x0 - 0.10, w - 0.08, 0.016), "bone", bevel=0.004)
    for x in np.linspace(x0 + 0.2, x1 - 0.2, 5):
        p.box((x, s * w / 2, 0.977), (0.04, w - 0.08, 0.03), "iron", "s")
        p.hinge((x, s * (w - 0.005), 0.955), "x", 0.12, 0.018)
    return p


def clinker_flap():
    p = Part("clinker")
    p.box((CLINKER.x - 0.235, 0, CLINKER.z + 0.040), (0.46, 0.29, 0.022), "iron", bevel=0.005, rot=Matrix.Rotation(math.radians(10.0), 3, "Y"))
    p.hinge((CLINKER.x, 0, CLINKER.z), "y", 0.28, 0.020)
    p.rod((CLINKER.x - 0.40, 0, CLINKER.z + 0.045), (CLINKER.x - 0.40, 0, CLINKER.z - 0.005), 0.016, "steel", "d", 6)
    return p


def groups():
    g = ak.group
    return {"hull": g(kind="hull", xs=[4.85, 4.05, 3.45, 2.6, 1.8, 0.75, -0.1, -0.95, -2.05, -2.9, -3.75, -4.75, -5.3], zs=[1.62, 1.98], ys=[0.25]),
            "wing": g(kind="wing", ys=[0.95, 1.75, 2.5, 3.2, 3.9, 4.5], xs=[0.72, 0.1, -0.42]), "hood": g(kind="hull", xs=[2.02], zs=[], ys=[]),
            "pod": g(kind="hull", xs=[0.75, -0.2, -0.85, -1.6, -2.4], zs=[], ys=[]), "engine": g(kind="spin", at=ENGINE, n=6, xs=[-0.2, -1.25, -2.45]),
            "tail": g(kind="hull", xs=[-5.36, -4.85], zs=[2.3, 2.9, 3.4], ys=[0.7, 1.5]), "nose": g(kind="hull", xs=[], zs=[], ys=[]), "belly": g(kind="hull", xs=[], zs=[], ys=[])}


def flanks(p, G):
    """What breaks up the long sides: hatches on hinges, a vent with slats, hand holds, the fuse of pipes under the wing."""
    for s in (-1, 1):
        def on(x, z):
            w = hull_at(x)[0]
            return Vector((x, s * w, z))

        def plate(x0, x1, z0, z1, zone="coat", th=0.014, bevel=0.004):
            q = [on(x0, z0), on(x1, z0), on(x1, z1), on(x0, z1)]
            p.slab([v + Vector((0, s * th, 0)) for v in q], th, zone, bevel=bevel, up=(0, s, 0))
        plate(4.02, 3.62, 1.44, 1.90)
        plate(0.62, -0.02, 1.86, 2.02, "iron")
        for k in range(5):
            x = 0.56 - 0.125 * k
            a = on(x, 1.94)
            p.box(a + Vector((0, s * 0.022, 0)), (0.085, 0.02, 0.13), "iron", "d", Matrix.Rotation(math.radians(s * 24), 3, "Z"))
        plate(-1.30, -1.95, 1.50, 1.96)
        for x, z in ((4.02, 1.55), (4.02, 1.80), (-1.30, 1.60), (-1.30, 1.86)):
            p.hinge(on(x, z) + Vector((0, s * 0.018, 0)), "z", 0.09, 0.013)
        for x, z in ((3.68, 1.67), (-1.88, 1.73)):
            p.box(on(x, z) + Vector((0, s * 0.024, 0)), (0.05, 0.02, 0.09), "steel", "d")
        for x in (2.25, -2.65):
            a = on(x, 1.98)
            p.tube([a + Vector((0.13, 0, 0)), a + Vector((0.11, s * 0.05, 0)), a + Vector((-0.11, s * 0.05, 0)), a + Vector((-0.13, 0, 0))], 0.012, "steel", "d", 6)
        # a patch riveted over an old hole
        plate(-0.42, -0.80, 2.02 - 0.10 * (s > 0), 1.78 - 0.10 * (s > 0), "iron", 0.010)


def marks(p, n):
    """White bands, the number on the fins; the orange plate is a plate of its own (the engine's back)."""
    ax, ay, az = np.abs(p[:, 1]), np.abs(n[:, 1]), np.abs(n[:, 2])
    band = (p[:, 0] < -2.12) & (p[:, 0] > -2.52) & (p[:, 2] < 2.45) & (ax < 1.0) & (np.abs(n[:, 0]) < 0.6)
    band |= (ax > 4.50) & (ax < 4.86) & (az > 0.5) & (p[:, 0] > -1.4)
    fin = (ax > 1.9) & (p[:, 0] < -4.3) & (ay > 0.7) & (p[:, 2] > 2.62) & (p[:, 2] < 3.30)
    u = -(p[:, 0] + 5.30) * np.sign(n[:, 1])
    v = p[:, 2] - 2.96
    num = ap.digits(u, v, "07", 0.36)
    return band | (fin & (np.abs(p[:, 0] + 5.32) < 0.47) & ~num)


def stripe(p, n):
    """A thin orange line ahead of each white band, and round the gun troughs."""
    ax, az = np.abs(p[:, 1]), np.abs(n[:, 2])
    m = (p[:, 0] < -1.99) & (p[:, 0] > -2.09) & (p[:, 2] < 2.45) & (ax < 1.0) & (np.abs(n[:, 0]) < 0.6)
    return m | ((ax > 4.40) & (ax < 4.47) & (az > 0.5) & (p[:, 0] > -1.4))


def grey(p, n):
    """Soot-grey coat on the plates that are changed most: the wings' walkways, the cowl's back half, the hood's roof."""
    ax = np.abs(p[:, 1])
    m = (p[:, 2] > 2.5) & (p[:, 0] < -1.95) & (p[:, 0] > -3.02) & (ax < 0.75)
    m |= (ax > 0.95) & (ax < 1.75) & (n[:, 2] > 0.5) & (p[:, 0] > -0.72) & (p[:, 2] < 2.0)
    m |= (ax > 2.5) & (ax < 3.2) & (n[:, 2] < -0.5) & (p[:, 2] < 1.8) & (p[:, 0] > -0.72)
    return m


SOOT = [((-3.1, 0, 3.0), (-5.0, 0, 2.95), 0.60, 1.0, 0.9), ((-2.0, 0, 2.5), (-5.7, 0, 2.05), 0.45, 0.65, 0.75), ((-2.2, 0.55, 2.9), (-3.4, 0.5, 2.9), 0.35, 0.3, 0.6), ((-2.2, -0.55, 2.9), (-3.4, -0.5, 2.9), 0.35, 0.3, 0.6),
        ((-5.0, 2.05, 2.9), (-6.0, 2.05, 3.0), 0.55, 0.6, 0.35), ((-5.0, -2.05, 2.9), (-6.0, -2.05, 3.0), 0.55, 0.6, 0.35), ((6.0, 0.3, 1.33), (4.3, 0.36, 1.32), 0.16, 0.30, 0.9), ((6.0, -0.3, 1.33), (4.3, -0.36, 1.32), 0.16, 0.30, 0.9),
        ((-4.2, 0, 1.40), (-5.7, 0, 1.60), 0.26, 0.40, 0.95), ((0.36, 0.66, 2.24), (-0.6, 0.72, 2.0), 0.32, 0.4, 0.7), ((0.36, -0.66, 2.24), (-0.6, -0.72, 2.0), 0.32, 0.4, 0.7)]

# place, which way it faces, radius. None on a pane.
HOLES = [((1.55, -0.862, 1.72), (0, -1, 0), 0.23), ((-1.60, 0.80, 1.66), (0.1, 1, 0), 0.28), ((0.2, 3.1, 1.80), (0, 0, 1), 0.29), ((-0.25, -2.3, 1.775), (0, 0, 1), 0.21), ((2.42, 0.82, 1.55), (0, 1, 0), 0.20), ((-1.4, 0.45, 3.45), (0, 0.7, 0.7), 0.25),
         ((-0.42, -3.35, 1.45), (0, 0, -1), 0.16), ((-5.3, -2.20, 2.32), (0, -1, 0), 0.21), ((-3.4, -0.16, 1.20), (0.17, 0, -1), 0.17)]
HITS = []


def body(state="whole"):
    """The hull and all that never moves. state: whole, hurt (torn skin, a missing plate and flap hinge, the left fin's top gone)."""
    G = groups()
    hurt = state == "hurt"
    half = [shell(state, G), canopy(G), noseplates(G, 1)]
    objs = [ak.join(half, "skin") if hurt else ak.half(ak.join(half, "half"))]
    p = Part("rest")
    engine(p, G)
    tail(p, G)
    inside(p)
    outside(p, G, state)
    flanks(p, G)
    objs.append(p)
    r = Part("rail")
    rail(r, 1)
    b = Part("belly")
    belly(b, G)
    left = ak.join(wing(G, 1) + [r, b], "wing_l")
    if hurt:
        out, HITS[:] = br.pierce_all(ak.join(objs + [br.both(left)], "hurt"), HOLES, 60)
        out.name = "sparrow_hull"
        return out, G
    return ak.join(objs + [ak.twin(left)], "sparrow_hull"), G


def dirt(co):
    return 0.30 if co.z < -0.5 else 0.0


def pieces():
    hull, G = body()
    out = {"sparrow_hull": {"obj": hull, "caps": (24500, 5200, 800)}, "sparrow_glass": {"obj": glass(), "caps": (600,)}}
    a, c, t, m = wing_at(2.9)
    out["sparrow_flap_l"] = {"obj": flap(G, 1), "pivot": (HINGE, 2.95, m), "caps": (700, 160, 40), "mirror": "sparrow_flap_r"}
    out["sparrow_brake_l"] = {"obj": brake(1), "pivot": (BRAKE.x, BRAKE.y, BRAKE.z), "caps": (1200, 120, 24), "mirror": "sparrow_brake_r"}
    out["sparrow_door_l"] = {"obj": bay_door(1), "pivot": ((BAY[0] + BAY[1]) / 2, BAY[2], 0.955), "caps": (700, 100, 24), "mirror": "sparrow_door_r"}
    out["sparrow_clinker"] = {"obj": clinker_flap(), "pivot": CLINKER, "caps": (300, 60)}
    out["sparrow_leg"] = {"obj": ak.move(ap.leg(LEG, 0.08, w=0.36).finish(), Matrix.Translation((MAIN.x, MAIN.y, MAIN.z))), "pivot": MAIN, "caps": (1500, 260, 40), "dirt": dirt}
    out["sparrow_wheel"] = {"obj": ak.move(ap.wheel(WHEEL, 0.36).finish(), Matrix.Translation((MAIN.x, MAIN.y, WHEEL))), "pivot": (MAIN.x, MAIN.y, WHEEL), "caps": (1600, 280, 50), "dirt": lambda co: 0.45}
    return out


HOW = {"soot": SOOT, "decals": [("coat", grey), ("band", marks), ("accent", stripe)], "leading": 0.35, "dust": 0.9, "scrapes": 0.9, "mud": 0.66}
HURT = dict(HOW, worn=0.06)


def wreck():
    """Burnt out where it came down: the nose stove in, the left wing off at its root and lying by it, the tail broken down behind the engine, the engine rolled off its pedestal."""
    G = groups()
    f0 = ak.join([shell("wreck", G), canopy(G), noseplates(G, 1)], "w1")
    f0 = ak.half(f0)
    q = Part("w2")
    tail(q, G)
    inside(q)
    outside(q, G, "wreck")
    r = Part("rr")
    rail(r, 1)
    b = Part("belly")
    belly(b, G)
    f0, q, eng, lw, stub, b = ak.lay_out([f0, q, broken_engine(G), ak.join(wing(G, 1) + [r], "wl"), ak.join(wing(G, 1, stub=True), "ws"), br.cut_big(b.finish(), lambda: br.jag((0, 1.5, 1.4), (0, 1, 0), (0, 0, 1), 4, 2, 0.1, 2), lambda c: c.y > 1.5)], 1024, {"bone": 0.4, "iron": 0.8})
    right = ak.mirrored(lw, "wr")
    lw = br.cut_big(lw, lambda: br.jag((0, 2.02, 1.55), (0, -1, 0), (0, 0, 1), 4, 2, 0.30, 5), lambda c: c.y < 1.98)     # the left one snapped off outside its wheel
    stub = br.cut_big(stub, lambda: br.jag((0, 1.74, 1.55), (0, 1, 0), (0, 0, 1), 4, 2, 0.22, 11), lambda c: c.y > 1.74)
    whole = br.soften(ak.join([f0, ak.mirrored(f0, "w1r"), q, right, stub, b, ak.mirrored(b, "br")], "wh"))
    ap.crumple(whole, 0.10, 1.3, 3)
    ap.crumple(whole, 0.16, 2.2, 8, lambda c: np.clip((c[:, 0] - 3.6) / 1.5, 0, 1))
    for v in whole.data.vertices:   # the nose pushed back into itself
        if v.co.x > 4.2:
            v.co.x = 4.2 + (v.co.x - 4.2) * 0.55
    ap.bend(whole, (-2.7, 0, 1.2), (0, 1, 0), -15, (-1, 0, 0), 0.9)
    ap.bend(whole, (-2.7, 0, 1.6), (0, 0, 1), 11, (-1, 0, 0), 0.9)
    ak.move(whole, Matrix.Translation((0, 0, -0.86)) @ Matrix.Rotation(math.radians(5), 4, "X") @ Matrix.Rotation(math.radians(3), 4, "Y"))
    ak.tag(eng, "bit", 1)
    ak.tag(br.soften(lw), "bit", 2)
    ap.crumple(eng, 0.05, 1.5, 5)
    ak.move(eng, Matrix.Translation((-0.9, -1.15, 1.02)) @ Matrix.Rotation(math.radians(-16), 4, "Z") @ Matrix.Rotation(math.radians(-74), 4, "X") @ Matrix.Rotation(math.radians(6), 4, "Y") @ Matrix.Translation((0.6, 0, -3.0)))
    ap.crumple(lw, 0.09, 1.2, 12)
    ak.move(lw, Matrix.Translation((-1.1, 1.0, -1.05)) @ Matrix.Rotation(math.radians(24), 4, "Z") @ Matrix.Rotation(math.radians(-3), 4, "X"))
    objs = [whole, eng, lw]
    out = ak.join(objs, "sparrow_wreck")
    for v in out.data.vertices:   # what would be under the ground lies on it
        if v.co.z < -0.12:
            v.co.z = -0.12 + (v.co.z + 0.12) * 0.12
    return br.settle(out)


def places():
    a, c, t, m = wing_at(2.9)
    g = ak.game

    def turn(piece, at, axis, lo, hi, what):
        return {"piece": piece, "at": g(at), "axis": axis, "from": lo, "to": hi, "_": what}
    X, Y, Z = [1.0, 0.0, 0.0], [0.0, 1.0, 0.0], [0.0, 0.0, 1.0]
    return {
        "_": "The Sparrow (v0.3.10, tools/blender/build_air.py; GAME_BIBLE 8.55). Game axes: X front, Y up, Z right; metres; origin on the ground under its weight. Every piece is modelled at rest (angle 0) with its origin at 'at' in the hull's frame. Turns are about 'axis' in the hull's frame, right-handed, in degrees.",
        "kind": "strike", "size": {"long": 12.0, "wide": 10.5, "high": 3.8}, "middle": g((-0.1, 0, 1.7)),
        "pieces": {"Hull": "sparrow_hull", "Glass": "sparrow_glass"},
        "glass": {"piece": "sparrow_glass", "at": [0, 0, 0], "_": "The slits' panes. Leave them out (or draw them clear) when near: the crew sit behind them."},
        "moving": {
            "flap_l": turn("sparrow_flap_l", (HINGE, 2.95, m), Z, 0, 40, "down is positive; 20 to leave, 40 to land"), "flap_r": turn("sparrow_flap_r", (HINGE, -2.95, m), Z, 0, 40, "as flap_l"),
            "brake_l": turn("sparrow_brake_l", (BRAKE.x, BRAKE.y, BRAKE.z), Y, 0, -60, "swings out to the left"), "brake_r": turn("sparrow_brake_r", (BRAKE.x, -BRAKE.y, BRAKE.z), Y, 0, 60, "swings out to the right"),
            "door_l": turn("sparrow_door_l", ((BAY[0] + BAY[1]) / 2, BAY[2], 0.955), X, 0, 95, "the bay's left door, down and out"), "door_r": turn("sparrow_door_r", ((BAY[0] + BAY[1]) / 2, -BAY[2], 0.955), X, 0, -95, "the bay's right door"),
            "clinker": turn("sparrow_clinker", CLINKER, Z, 0, 65, "the flap under the tail drops open"),
            "leg_l": turn("sparrow_leg", MAIN, Z, 0, 92, "folds ahead; the tyre stands half out below"), "leg_r": turn("sparrow_leg", (MAIN.x, -MAIN.y, MAIN.z), Z, 0, 92, "as leg_l, the same file"),
            "leg_nose": turn("sparrow_leg", NOSE_LEG, Z, 0, -92, "folds back, the same file")},
        "wheels": {"piece": "sparrow_wheel", "radius": WHEEL, "axis": Z, "on_leg": g((0, 0, -LEG)), "at": {"leg_l": g((MAIN.x, MAIN.y, MAIN.z - LEG)), "leg_r": g((MAIN.x, -MAIN.y, MAIN.z - LEG)), "leg_nose": g((NOSE_LEG.x, 0, NOSE_LEG.z - LEG))},
                   "_": "on_leg: the axle in its leg's frame (a wheel folds with its leg). Rolling ahead turns it by -distance / radius about Z."},
        "muzzles": [g((5.99, GUNS_Y, GUNS_Z)), g((5.99, -GUNS_Y, GUNS_Z))],
        "racks": [g((0.03, s * y, RACK_Z)) for y in (RACK_Y[2], RACK_Y[1], RACK_Y[0]) for s in (1, -1)],
        "racks_": "Six hooks under the wings, outer pair first, left then right: where the top of what hangs there is (each load's own 'hang' says how far its middle is below).",
        "bay": {"at": g((-0.75, 0, 1.455)), "_": "The cradle in the belly: where the top of the big bomb is. Doors open before it goes."},
        "clinker_at": g((-4.55, 0, 1.35)),
        "crew": [{"at": g(PILOT), "face": X, "seat": 0.43, "_": "the pilot: the floor under his seat; seat: the cushion's height over it"}, {"at": g(GUNNER), "face": X, "seat": 0.43, "_": "the gunner, behind him"}],
        "exhaust": [g((-3.98, 0, 3.0))], "exhaust_dir": [-1.0, 0.0, 0.0], "intake": g((0.35, 0, 3.0)), "smoke": {"at": g((-2.6, 0, 3.2)), "_": "black smoke when it is hurt"},
        "lamps": {"nose": g((5.62, 0, 1.40)), "tip_l": g((0.86, TIP + 0.12, 1.86)), "tip_r": g((0.86, -TIP - 0.12, 1.86)), "tail_l": g((-5.98, 2.12, 3.5)), "tail_r": g((-5.98, -2.12, 3.5))},
        "contacts": [g((MAIN.x, MAIN.y, 0)), g((MAIN.x, -MAIN.y, 0)), g((NOSE_LEG.x, 0, 0))], "belly": 0.80,
        "variants": {"repaired": "sparrow_hull", "damaged": "sparrow_hull_damaged", "wreck": "sparrow_wreck"},
        "bands": {"damaged": "the craft's own health share in the rules (craft.json)", "wreck": "lost: drawn where it came down"},
        "thrown": ["debris_sparrow_wing", "debris_sparrow_engine"],
        "collision": [{"node": "Hull", "centre": g((0, 0, 1.75)), "half": [5.8, 0.8, 0.9], "rotation": [0, 0, 0, 1]}, {"node": "Hull", "centre": g((-0.05, 0, 1.6)), "half": [1.3, 0.25, 5.25], "rotation": [0, 0, 0, 1]}],
    }


SEED, NUMBER = 51, [0.0, 1.66, 0.40, 0.17]
HURT_CAPS, WRECK_CAPS = (20000, 5000, 800), (17000, 5000, 800)
THROWN = {"debris_sparrow_wing": lambda c, bit: bit == 2, "debris_sparrow_engine": lambda c, bit: bit == 1}   # the wing lying by it, the engine
FLYING = {"leg_l": 92, "leg_r": 92, "leg_nose": -92}


def _hero(b, sc):
    b.stand("sparrow", {"flap_l": 20, "flap_r": 20})
    b.man((3.4, 4.2, 0), -100)
    b.camera((13.5, 9.5, 3.4), (0.6, 0.2, 1.55), 52)


def _side(b, sc):
    b.stand("sparrow")
    b.man((-3.0, 2.6, 0), 90)
    b.sun(50)
    b.camera((0, 40, 1.9), (0, 0, 1.9), wide=13.5)


def _front(b, sc):
    b.stand("sparrow", {"flap_l": 40, "flap_r": 40, "brake_l": -60, "brake_r": 60})
    b.camera((40, 0, 1.9), (0, 0, 1.9), wide=12.5)


def _top(b, sc):
    b.stand("sparrow")
    b.camera((0, 0, 60), (0.001, 0, 0), wide=21)


def _belly(b, sc):
    b.stand("sparrow", dict(FLYING, door_l=95, door_r=-95, clinker=60), at=(0, 0, 25), roll=-24, pitch=6, yaw=25, loads={"racks": "round_air_bomb", "bay": "round_air_bigbomb"})
    b.sun(-40)
    b.camera((9, -8, 16.5), (0, 0, 26.4), 42)


def _close(b, sc):
    b.stand("sparrow")
    b.camera((8.2, 4.6, 2.9), (2.6, 0.3, 2.0), 60)


def _back(b, sc):
    b.stand("sparrow", {"brake_l": -55, "brake_r": 55, "flap_l": 40, "flap_r": 40, "clinker": 50})
    b.sun(140)
    b.camera((-11.5, 6.0, 4.6), (-1.8, 0.2, 2.1), 50)


def _hurt(b, sc):
    b.stand("sparrow", state="hurt")
    b.sun(-50)
    b.camera((11.0, -10.0, 4.6), (0, 0, 1.6), 52)


def _wreck(b, sc):
    b.ak.bring("sparrow_wreck")
    b.camera((10.5, 9.5, 5.2), (-0.8, 0.8, 0.6), 48)


AIR = dict(FLYING)


def _hurt2(b, sc):
    b.stand("sparrow", state="hurt")
    b.camera((-8.5, 8.6, 3.9), (-0.9, 1.2, 2.0), 50)


def _thrown(b, sc):
    for k, (n, z) in enumerate((("debris_sparrow_engine", 1.6), ("debris_sparrow_wing", 1.5))):
        o = b.ak.bring(n)
        o.matrix_world = Matrix.Translation((0.0, 2.2 - 4.4 * k, z)) @ Matrix.Rotation(math.radians(155 if k == 0 else -20), 4, "Z") @ Matrix.Rotation(math.radians(-20), 4, "Y") @ o.matrix_world
    b.camera((8.5, 2.5, 4.2), (0, 0, 1.3), 42)


def _far(b, sc):
    b.far("sparrow")


def _crew(b, sc):
    b.stand("sparrow", {}, glass=False)
    b.people("sparrow")
    b.camera((6.5, 5.0, 3.9), (2.2, 0.0, 2.3), 62)


VIEWS = {"hero": _hero, "side": _side, "front": _front, "top": _top, "belly": _belly, "close": _close, "back": _back, "hurt": _hurt, "wreck": _wreck, "far": _far, "crew": _crew, "hurt2": _hurt2, "thrown": _thrown}
