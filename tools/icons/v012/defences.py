"""v0.1.2 (defences W3): the spotlight's two buttons, Point and Sweep. Drawn from shapes like the rest of the sheet (make_icons.py): the drum lamp on its yoke atop the
iron tower's deck, and its beam: held on one spot (a ring where it falls), or swinging across its arc (a fan of light with an arrow along its edge)."""
import math

BEAM = (246, 240, 206)


def icons(k):
    def _lamp(p, x, y, aim):
        """The tower's deck at (x, y) and the drum lamp on its yoke, its glass turned towards the angle aim (radians, 0 right, up negative)."""
        p.poly([(x - 18, y + 30), (x - 6, y + 2), (x + 6, y + 2), (x + 18, y + 30)], k.DARK, lit=False)       # the splayed legs
        p.bar(x - 12, y + 18, x + 12, y + 18, 3, k.IRON)
        p.box(x - 16, y - 2, x + 16, y + 4, k.IRON, r=1)                                                    # the deck
        p.bar(x - 8, y - 2, x - 8, y - 12, 4, k.STEEL); p.bar(x + 8, y - 2, x + 8, y - 12, 4, k.STEEL)       # the yoke
        c, s = math.cos(aim), math.sin(aim); n = (-s, c)
        def at(a, b): return (x + c * a + n[0] * b, y - 14 + s * a + n[1] * b)
        p.poly([at(-12, -10), at(8, -12), at(8, 12), at(-12, 10)], k.IRON)                                  # the drum
        p.poly([at(-14, -12), at(10, -14), at(12, -10), at(-12, -9)], k.DARK)                               # its hood
        p.poly([at(8, -11), at(13, -11), at(13, 11), at(8, 11)], BEAM)                                       # the glass
        p.disc(x, y + 30, 3, k.ORANGE, lit=False)                                                            # the switch box's orange panel at its foot
        return at(13, 0), n

    def point(p):
        """The lamp's beam held on one spot: a narrow beam to a ring on the ground."""
        p.poly([(6, 118), (122, 118), (122, 124), (6, 124)], (110, 86, 64), lit=False)
        (gx, gy), n = _lamp(p, 28, 84, -0.3)
        tx, ty = 100, 52
        p.poly([(gx + n[0] * 8, gy + n[1] * 8), (gx - n[0] * 8, gy - n[1] * 8), (tx - 7, ty + 9), (tx + 7, ty - 9)], BEAM, lit=False)
        p.ring(tx, ty, 14, k.ORANGE, w=4); p.ring(tx, ty, 5, k.ORANGE, w=3)

    def sweep(p):
        """The lamp's beam swinging across its arc: a fan of light, an arrow along its far edge."""
        p.poly([(6, 118), (122, 118), (122, 124), (6, 124)], (110, 86, 64), lit=False)
        (gx, gy), _ = _lamp(p, 26, 90, -0.45)
        a0, a1 = -0.95, 0.1
        fan = [(gx, gy)] + [(gx + 68 * math.cos(a0 + (a1 - a0) * i / 8), gy + 68 * math.sin(a0 + (a1 - a0) * i / 8)) for i in range(9)]
        p.poly(fan, BEAM, lit=False)
        p.arc(gx, gy, 78, math.degrees(a0) + 4, math.degrees(a1) - 4, k.ORANGE, w=6)
        for a, sgn in ((a0, 1), (a1, -1)):  # the arrow heads at both ends: it swings to and fro
            ex, ey = gx + 78 * math.cos(a), gy + 78 * math.sin(a); t = (-math.sin(a) * sgn, math.cos(a) * sgn)
            p.poly([(ex - t[0] * 2, ey - t[1] * 2), (ex + t[0] * 14 + math.cos(a) * 8, ey + t[1] * 14 + math.sin(a) * 8), (ex + t[0] * 14 - math.cos(a) * 8, ey + t[1] * 14 - math.sin(a) * 8)], k.ORANGE)

    return {"order.point": point, "order.sweep": sweep}
