"""What our aircraft drop (v0.3.10; GAME_BIBLE 8.55), called by build_air.py. All of them wear one set, round_air_bigbomb's, painted at 1024.

Frame: as every round (tools/blender/war/build_rounds.py, build_orbit.py): game metres, the point along +Z, Y up, origin in the middle, true size. Diffuse's alpha is the round's own
light (255 none: only the clinker's cracks have any), vertex colour r 0, g 0, b corner shade, a 1. Built here lying along Blender's X, three times too big (so that the painter's
centimetre wear is right for small things), and turned and shrunk as they are written.

  round_air_bomb        the Sparrow's bomb, 12 kg: 1.15 m, three hoops, a boxed tail, an orange nose band
  round_air_bomblet     a small bomb: 0.26 m, its sheet tail opened
  round_air_basket      four of them in a wire basket: what hangs on a hook (it stays there, empty, as round_air_basket_empty)
  round_air_firebomb    a thin sheet drum of tar, 1.25 m, a seam down it, an igniter at each flat end
  round_air_smoke       a ribbed can, 0.76 m, holes round both ends, a white band
  round_air_rocket      1.30 m, a hard blunt point, four fins sprung out
  round_air_rocket_tip  its front 0.26 m alone: what shows in the Billygoat's tubes
  round_air_bigbomb     250 kg: 1.90 m, a solid ground point, three lugs, a boxed tail
  round_air_belt        the cannon's load as it comes on its trolley: 30 mm rounds linked and folded in a flat iron tray, 0.9 m (it never falls)
  round_clinker         a lump of hot clinker, 0.2 m, its cracks glowing
"""
import json
import math
import os
import random

from mathutils import Matrix, Vector

import air_kit as ak
import common
from air_kit import Part

BIG = 3.0


def scaled(p, outline):
    p.lathe((0, 0, 0), "x", [(r * BIG, a * BIG, z) for r, a, z in outline], p.seg)


def P(name, seg=24):
    p = Part(name)
    p.seg = seg
    return p


def hoop(pts, a, r, w=0.045, out=0.010, skin="black"):
    """Two outline points that make a band standing off the body, backward along the outline (from the tail to the point)."""
    pts += [(r, a, "steel"), (r + out, a + 0.004, "steel"), (r + out, a + w - 0.004, "steel"), (r, a + w, skin)]


def box_tail(p, x0, x1, r0, r1, half, th, n=4):
    """Four fins and the square box round their ends."""
    for k in range(n):
        t = math.pi / 4 + math.pi / 2 * k
        d, s = Vector((0, math.cos(t), math.sin(t))), Vector((0, -math.sin(t), math.cos(t)))
        e = half * math.sqrt(2) * 0.98
        q = [Vector((x1, 0, 0)) + d * r1, Vector((x0, 0, 0)) + d * r0, Vector((x0, 0, 0)) + d * e, Vector((x1 - (x1 - x0) * 0.35, 0, 0)) + d * e]
        lo, hi = [(v - s * th / 2) * BIG for v in q], [(v + s * th / 2) * BIG for v in q]
        p.prism(lo, hi, "black")
    ln = (x1 - x0) * 0.42
    for k in range(4):
        t = math.pi / 2 * k
        d, s = Vector((0, math.cos(t), math.sin(t))), Vector((0, -math.sin(t), math.cos(t)))
        c = Vector((x0 + ln / 2, 0, 0)) + d * half
        m = Matrix((Vector((1, 0, 0)), s, d)).transposed()
        p.box(c * BIG, (ln * BIG, 2 * half * BIG + th * BIG, th * BIG), "black", rot=m, bevel=0.006)


def lug(p, x, r):
    p.tube([Vector((x - 0.035, 0, r - 0.01)) * BIG, Vector((x - 0.02, 0, r + 0.022)) * BIG, Vector((x + 0.02, 0, r + 0.022)) * BIG, Vector((x + 0.035, 0, r - 0.01)) * BIG], 0.010 * BIG, "steel", "z", 8)


def bomb():
    p = P("bomb", 22)
    R, z0 = 0.130, -0.575
    pts = [(0, z0 + 0.10, "black"), (0.040, z0 + 0.10, "black"), (0.048, z0 + 0.14, "black"), (0.085, z0 + 0.30, "black"), (0.115, z0 + 0.42, "black"), (R, z0 + 0.52, "black")]
    hoop(pts, z0 + 0.54, R)
    hoop(pts, z0 + 0.70, R)
    pts += [(R, z0 + 0.82, "orange"), (R * 0.985, z0 + 0.89, "black")]
    for k in range(1, 7):
        s = k / 6
        pts.append((0.034 + (R - 0.034) * (1 - s ** 1.9) ** 0.62, z0 + 0.89 + 0.185 * s, "black"))
    pts += [(0.034, z0 + 1.078, "brass"), (0.036, z0 + 1.10, "brass"), (0.028, z0 + 1.135, "steel"), (0.012, z0 + 1.15, "steel"), (0, z0 + 1.15, "steel")]
    scaled(p, pts)
    box_tail(p, z0, z0 + 0.30, 0.03, 0.09, 0.118, 0.008)
    lug(p, 0.05, R + 0.006)
    return p


def bigbomb():
    p = P("bigbomb", 28)
    R, z0 = 0.190, -0.95
    pts = [(0, z0 + 0.16, "black"), (0.070, z0 + 0.16, "black"), (0.080, z0 + 0.20, "black"), (0.130, z0 + 0.42, "black"), (0.172, z0 + 0.62, "black"), (R, z0 + 0.78, "black")]
    hoop(pts, z0 + 0.80, R, 0.06, 0.012)
    pts.append((R, z0 + 1.00, "black"))
    hoop(pts, z0 + 1.12, R, 0.06, 0.012)
    pts += [(R, z0 + 1.28, "orange"), (R, z0 + 1.38, "black"), (R * 0.985, z0 + 1.44, "black")]
    for k in range(1, 8):
        s = k / 7
        pts.append((0.085 + (R - 0.085) * (1 - s ** 1.8) ** 0.60, z0 + 1.44 + 0.26 * s, "black"))
    pts += [(0.088, z0 + 1.705, "steel"), (0.090, z0 + 1.73, "steel"), (0.062, z0 + 1.82, "steel"), (0.030, z0 + 1.885, "steel"), (0, z0 + 1.90, "steel")]
    scaled(p, pts)
    box_tail(p, z0, z0 + 0.46, 0.055, 0.14, 0.185, 0.011)
    for x in (-0.28, 0.0, 0.28):
        lug(p, x, R + 0.004)
    for k in range(4):   # chocks welded where the case is joined
        t = math.pi / 2 * k + math.pi / 4
        d = Vector((0, math.cos(t), math.sin(t)))
        p.box((Vector((z0 + 0.95, 0, 0)) + d * (R + 0.004)) * BIG, (0.10 * BIG, 0.03 * BIG, 0.02 * BIG), "black", rot=Matrix((Vector((1, 0, 0)), Vector((0, -math.sin(t), math.cos(t))), d)).transposed(), bevel=0.006)
    return p


def bomblet(p=None, at=(0, 0, 0), turn=0.0):
    own = p is None
    p = p or P("bomblet", 14)
    z0 = -0.13
    c = Vector(at) * BIG
    R = 0.045
    out = [(0, z0 + 0.08, "black"), (0.022, z0 + 0.08, "black"), (0.036, z0 + 0.105, "black"), (R, z0 + 0.13, "orange"), (R, z0 + 0.150, "black"), (R, z0 + 0.19, "black"), (0.036, z0 + 0.222, "black"),
           (0.020, z0 + 0.238, "steel"), (0.016, z0 + 0.256, "steel"), (0, z0 + 0.26, "steel")]
    p.lathe(c, "x", [(r * BIG, a * BIG, z) for r, a, z in out], 14 if own else 10)
    for k in range(4):
        t = math.pi / 2 * k + turn
        d, s = Vector((0, math.cos(t), math.sin(t))), Vector((0, -math.sin(t), math.cos(t)))
        q = [Vector((z0 + 0.10, 0, 0)) + d * 0.018, Vector((z0, 0, 0)) + d * 0.030, Vector((z0, 0, 0)) + d * 0.058, Vector((z0 + 0.06, 0, 0)) + d * 0.044]
        p.prism([c + (v - s * 0.0015) * BIG for v in q], [c + (v + s * 0.0015) * BIG for v in q], "steel", "s")
    return p


def basket(full=True):
    p = P("basket", 12)
    hx, hy, hz = 0.33, 0.125, 0.125
    r = 0.006 * BIG

    def rod(a, b, rr=r, zone="steel"):
        p.rod(Vector(a) * BIG, Vector(b) * BIG, rr, zone, "s", 6)
    for y in (-hy, hy):
        for z in (-hz, hz):
            rod((-hx, y, z), (hx, y, z), r * 1.4)
    for k in range(7):
        x = -hx + 2 * hx * k / 6
        for a, b in (((-hy, -hz), (hy, -hz)), ((-hy, hz), (hy, hz)), ((-hy, -hz), (-hy, hz)), ((hy, -hz), (hy, hz))):
            rod((x, *a), (x, *b), r * (1.4 if k in (0, 6) else 0.8))
    for y in (0.0,):
        rod((-hx, y, -hz), (hx, y, -hz))
        for x in (-hx, hx):
            rod((x, y, -hz), (x, y, hz), r * 0.8)
    p.box((0, 0, hz * BIG), (0.40 * BIG, 0.07 * BIG, 0.020 * BIG), "black", bevel=0.01)
    lug(p, 0.0, hz + 0.008)
    if full:
        for k, (x, y, z) in enumerate(((0.165, 0.056, -0.055), (0.165, -0.056, 0.048), (-0.155, 0.056, 0.048), (-0.155, -0.056, -0.055))):
            bomblet(p, (x, y, z), 0.5 + k)
    return p


def firebomb():
    p = P("firebomb", 24)
    R, h = 0.190, 0.60
    pts = [(0, -h, "olive"), (R * 0.90, -h, "olive"), (R * 0.93, -h - 0.018, "steel"), (R, -h - 0.018, "steel"), (R, -h + 0.02, "olive")]
    for a in (-0.30, 0.0, 0.30):   # rolled swages
        pts += [(R, a - 0.025, "olive"), (R + 0.010, a, "olive"), (R, a + 0.025, "olive")]
    pts += [(R, h - 0.02, "steel"), (R, h + 0.018, "steel"), (R * 0.93, h + 0.018, "olive"), (R * 0.90, h, "olive"), (0, h, "olive")]
    scaled(p, pts)
    p.box(Vector((0, 0.0, -R - 0.001)) * BIG, (1.17 * BIG, 0.035 * BIG, 0.010 * BIG), "steel", bevel=0.006)          # the seam, soldered
    for s in (-1, 1):
        p.lathe((s * h * BIG, 0.05 * BIG, 0.05 * BIG), (s, 0, 0), [(0, 0, "orange"), (0.040 * BIG, 0, "orange"), (0.040 * BIG, 0.030 * BIG, "brass"), (0.026 * BIG, 0.034 * BIG, "brass"), (0.020 * BIG, 0.052 * BIG, "brass"), (0, 0.052 * BIG, "brass")], 14)
        p.lathe((s * h * BIG, -0.08 * BIG, -0.06 * BIG), (s, 0, 0), [(0, 0, "tar"), (0.030 * BIG, 0, "tar"), (0.030 * BIG, 0.014 * BIG, "tar"), (0, 0.016 * BIG, "tar")], 12)
    for x in (-0.17, 0.17):   # straps and the bar it hangs by
        p.lathe((x * BIG, 0, 0), "x", [((R + 0.001) * BIG, -0.022 * BIG, "black"), ((R + 0.010) * BIG, -0.020 * BIG, "black"), ((R + 0.010) * BIG, 0.020 * BIG, "black"), ((R + 0.001) * BIG, 0.022 * BIG, "black")], 24)
    p.box((0, 0, (R + 0.012) * BIG), (0.42 * BIG, 0.05 * BIG, 0.018 * BIG), "black", bevel=0.01)
    lug(p, 0.0, R + 0.016)
    return p


def smoke():
    p = P("smoke", 24)
    R, h = 0.130, 0.38
    pts = [(0, -h + 0.01, "steel"), (R * 0.82, -h + 0.01, "steel"), (R * 0.86, -h, "steel"), (R * 0.95, -h, "steel"), (R * 0.95, -h + 0.09, "black")]
    n = 4
    for k in range(n):
        a = -h + 0.10 + k * 0.045
        pts += [(R * 0.95, a, "black"), (R, a + 0.012, "black"), (R, a + 0.030, "black")]
    pts += [(R * 0.97, -0.09, "white"), (R * 0.97, 0.09, "black")]
    for k in range(n):
        a = 0.10 + k * 0.045
        pts += [(R * 0.95, a, "black"), (R, a + 0.012, "black"), (R, a + 0.030, "black")]
    pts += [(R * 0.95, h - 0.09, "steel"), (R * 0.95, h, "steel"), (R * 0.86, h, "steel"), (R * 0.82, h - 0.01, "steel"), (0, h - 0.01, "steel")]
    scaled(p, pts)
    for s in (-1, 1):
        for k in range(10):
            t = 2 * math.pi * k / 10
            d = Vector((0, math.cos(t), math.sin(t)))
            c = Vector((s * (h - 0.045), 0, 0)) + d * R * 0.95
            p.rod((c - d * 0.002) * BIG, (c + d * 0.0015) * BIG, 0.017 * BIG, "dark", "s", 10)
        p.lathe((s * (h - 0.012) * BIG, 0, 0), (s, 0, 0), [(0, 0, "brass"), (0.030 * BIG, 0, "brass"), (0.026 * BIG, 0.022 * BIG, "brass"), (0, 0.024 * BIG, "brass")], 12)
    p.box((0, 0, (R + 0.002) * BIG), (0.20 * BIG, 0.045 * BIG, 0.016 * BIG), "steel", bevel=0.008)
    lug(p, 0.0, R + 0.006)
    return p


def rocket_outline(z0, tail=True):
    R = 0.055
    pts = []
    if tail:
        pts = [(0, z0 + 0.03, "dark"), (0.034, z0 + 0.03, "dark"), (0.040, z0, "steel"), (0.046, z0, "steel"), (0.048, z0 + 0.06, "black"), (R, z0 + 0.10, "black"), (R, z0 + 0.74, "white"), (R, z0 + 0.80, "black")]
        pts += [(R, z0 + 0.98, "steel"), (R + 0.004, z0 + 0.985, "steel"), (R + 0.004, z0 + 1.02, "steel")]
    else:
        pts = [(0, z0 + 1.04, "steel"), (R, z0 + 1.04, "steel")]
    pts += [(0.053, z0 + 1.03 + 0.012, "orange"), (0.052, z0 + 1.10, "steel"), (0.048, z0 + 1.16, "steel"), (0.040, z0 + 1.22, "steel"), (0.028, z0 + 1.27, "steel"), (0.020, z0 + 1.295, "steel"), (0, z0 + 1.30, "steel")]
    return pts


def rocket():
    p = P("rocket", 16)
    z0 = -0.65
    scaled(p, rocket_outline(z0))
    for k in range(4):
        t = math.pi / 4 + math.pi / 2 * k
        d, s = Vector((0, math.cos(t), math.sin(t))), Vector((0, -math.sin(t), math.cos(t)))
        q = [Vector((z0 + 0.20, 0, 0)) + d * 0.050, Vector((z0 + 0.02, 0, 0)) + d * 0.044, Vector((z0 - 0.02, 0, 0)) + d * 0.150, Vector((z0 + 0.06, 0, 0)) + d * 0.155]
        p.prism([(v - s * 0.0028) * BIG for v in q], [(v + s * 0.0028) * BIG for v in q], "steel")
        p.rod((Vector((z0 + 0.03, 0, 0)) + d * 0.052) * BIG, (Vector((z0 + 0.19, 0, 0)) + d * 0.057) * BIG, 0.007 * BIG, "steel", "s", 6)
    for x in (0.30, -0.25):
        p.box(Vector((x, 0, 0.060)) * BIG, (0.05 * BIG, 0.022 * BIG, 0.014 * BIG), "steel", bevel=0.006)
    return p


def rocket_tip():
    p = P("tip", 12)
    scaled(p, rocket_outline(-0.65 - 0.52, False))
    return p


def belt():
    """Two layers of linked rounds folded to and fro in a flat tray, the end of the belt hanging over its lip."""
    p = P("belt")

    def box(c, s, zone, kind="z", bevel=0.0):
        p.box(Vector(c) * BIG, [a * BIG for a in s], zone, kind, bevel=bevel)
    box((0, 0, -0.085), (0.92, 0.40, 0.010), "black")
    for y in (-0.20, 0.20):
        box((0, y, -0.035), (0.92, 0.010, 0.11), "black", bevel=0.006)
    for x in (-0.46, 0.46):
        box((x, 0, -0.035), (0.010, 0.40, 0.11), "black", bevel=0.006)
        p.tube([Vector((x * 1.01, -0.07, 0.0)) * BIG, Vector((x * 1.07, -0.06, 0.012)) * BIG, Vector((x * 1.07, 0.06, 0.012)) * BIG, Vector((x * 1.01, 0.07, 0.0)) * BIG], 0.008 * BIG, "steel", "s", 6)
    box((0, 0.2065, -0.035), (0.20, 0.004, 0.06), "orange", "s")

    def shell(x, y, z, flip, tilt=0.0):
        d = Vector((0, 1 if flip else -1, tilt)).normalized()
        c = Vector((x, y, z))
        p.lathe((c - d * 0.14) * BIG, d, [(0, 0, "brass"), (0.021 * BIG, 0, "brass"), (0.021 * BIG, 0.165 * BIG, "brass"), (0.0155 * BIG, 0.18 * BIG, "steel"), (0.0155 * BIG, 0.20 * BIG, "orange"), (0.0150 * BIG, 0.212 * BIG, "steel"),
                                          (0.010 * BIG, 0.265 * BIG, "steel"), (0.003 * BIG, 0.29 * BIG, "steel"), (0, 0.29 * BIG, "steel")], 8, "s")
        for a in (-0.06, 0.03):
            box(c + d * a, (0.050, 0.016, 0.030), "steel", "s")
    for k in range(17):
        x = -0.41 + 0.051 * k
        shell(x, 0.0, -0.056, k % 2 == 0)
        if k < 14:
            shell(x + 0.025, 0.004, -0.013, k % 2 == 1)
    for k in range(3):
        shell(0.345 + 0.052 * k, 0.0, 0.004 + 0.010 * (k == 1), True)
    return p


def clinker():
    """Three lumps run together, every side broken."""
    import bmesh
    p = P("clinker")
    rng = random.Random(7)
    for c, r in (((0, 0, 0), 0.075), ((0.06, 0.035, -0.015), 0.052), ((-0.055, 0.03, 0.02), 0.048), ((0.005, -0.06, 0.012), 0.045)):
        g = bmesh.ops.create_icosphere(p.bm, subdivisions=2, radius=r * BIG)
        ph = [rng.uniform(0, 9) for _ in range(3)]
        for v in g["verts"]:
            k = 1 + 0.22 * math.sin(v.co.x * 9 + ph[0]) * math.sin(v.co.y * 11 + ph[1]) + 0.16 * math.sin(v.co.z * 15 + ph[2]) + rng.uniform(-0.10, 0.10)
            v.co = v.co * k * Vector((1.1, 1.0, 0.85)).length / 1.71 + Vector(c) * BIG
        mi = p.mat("ember", "z")
        for f in {f for v in g["verts"] for f in v.link_faces}:
            f.material_index = mi
    return p


MADE = [("round_air_bigbomb", bigbomb, (1950, 420), 0.216), ("round_air_bomb", bomb, (1450, 320), 0.158), ("round_air_bomblet", bomblet, (420, 110), 0.05), ("round_air_basket", basket, (1500, 420), 0.155),
        ("round_air_basket_empty", lambda: basket(False), (700, 200), 0.155), ("round_air_firebomb", firebomb, (1500, 340), 0.228), ("round_air_smoke", smoke, (1950, 340), 0.158),
        ("round_air_rocket", rocket, (700, 220), 0.067), ("round_air_rocket_tip", rocket_tip, (160, 60), 0.0), ("round_air_belt", belt, (2000, 420), 0.0), ("round_clinker", clinker, (1280, 254), 0.0)]


def build():
    common.reset_scene()
    owner = MADE[0][0]
    pieces = {}
    for i, (name, make, caps, hang) in enumerate(MADE):
        o = ak.move(make().finish(), Matrix.Translation((0, 10.0 * i, 0)))
        pieces[name] = {"obj": o, "pivot": (0, 10.0 * i, 0), "caps": caps, "turn": Matrix.Rotation(math.radians(-90), 4, "Z") @ Matrix.Scale(1 / BIG, 4)}
    counts = ak.make(owner, pieces, {"glow": True, "rivets": False, "masks": False, "leading": 0.2, "small": 0.03}, tex=1024, seed=17)
    facts = {"_": "The aircraft's loads (v0.3.10, tools/blender/air_drops.py): hang: how far each one's middle lies under the hook it hangs from (m); long: its length; triangles a level."}
    long = {"round_air_bigbomb": 1.90, "round_air_bomb": 1.15, "round_air_bomblet": 0.26, "round_air_basket": 0.66, "round_air_basket_empty": 0.66, "round_air_firebomb": 1.25, "round_air_smoke": 0.76, "round_air_rocket": 1.30,
            "round_air_rocket_tip": 0.26, "round_air_belt": 0.92, "round_clinker": 0.20}
    for name, _, _, hang in MADE:
        facts[name] = {"hang": hang, "long": long[name], "triangles": counts[name]}
    with open(os.path.join(common.MODELS, "round_air.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(facts, f, indent=1)


def _lineup(b, sc):
    x = -2.9
    for name, w, z in (("round_air_bigbomb", 0.62, 0.21), ("round_air_firebomb", 0.62, 0.21), ("round_air_bomb", 0.50, 0.16), ("round_air_smoke", 0.46, 0.15), ("round_air_basket", 0.46, 0.15), ("round_air_rocket", 0.40, 0.12),
                       ("round_air_belt", 0.40, 0.09), ("round_air_bomblet", 0.36, 0.06), ("round_clinker", 0.34, 0.07)):
        x += w
        b.ak.bring(name, at=(x * 1.02, 0.0, z), rot=(0, 0, 0))
        x += w * 0.25
    b.sun(-70)
    b.camera((1.9, -6.0, 3.0), (-0.02, 0.0, 0.10), 45)


def _close(b, sc):
    b.ak.bring("round_clinker", at=(0.55, -0.1, 0.07))
    b.ak.bring("round_air_bomblet", at=(0.25, -0.25, 0.06), rot=(0, 0, 60))
    b.ak.bring("round_air_rocket", at=(0.15, 0.25, 0.12), rot=(0, 0, 75))
    b.ak.bring("round_air_bomb", at=(-0.45, 0.1, 0.16), rot=(0, 0, 50))
    b.sun(-70)
    b.camera((1.0, -2.2, 1.0), (0.05, 0.0, 0.10), 60)


VIEWS = {"lineup": _lineup, "close": _close}
