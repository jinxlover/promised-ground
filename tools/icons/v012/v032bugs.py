"""v0.3.2 (track v032-bugs, G05): the bug player's Summon button (order.summon), drawn from shapes in the sheet's own style (make_icons.py), in the bugs' own look as
v021bugui.py: pale ribbed shell, dark chitin, copper green only in seams, earth below. A Beadle side-on, reared on its hind legs, the comb over its neck fanned tall,
both feelers straight up with short strokes where they quiver; in front of it the ground cracks and lifts. Nothing glows. (order.patrol is the sheet's own.)"""
import math


def icons(k):
    SHELL = (206, 192, 160); CHITIN = (66, 48, 50); CHITIN_L = (104, 80, 78); SEAM = (86, 150, 118); EARTH = (110, 86, 64); EARTH_D = (52, 40, 30)

    def summon(p):
        """Summon: a Beadle reared up, comb fanned, feelers raised and quivering; the ground before it heaving open."""
        # The ground in front heaves: a lifted lump of earth, cracked across, a dark mouth showing.
        p.poly([(4, 112), (34, 112), (50, 100), (70, 94), (92, 98), (110, 108), (124, 112), (124, 124), (4, 124)], EARTH_D, lit=False)
        p.poly([(52, 102), (70, 88), (92, 92), (108, 106), (80, 110)], EARTH)
        for a, b in (((62, 96), (70, 104)), ((76, 90), (80, 101)), ((90, 95), (96, 103))): p.line([a, b], EARTH_D, 3, ink=False)
        p.disc(80, 106, 7, CHITIN, lit=False)
        # The Beadle, side-on, facing right: abdomen low behind, forebody reared high on the hind legs.
        p.line([(28, 98), (18, 114)], CHITIN, 6); p.line([(38, 98), (44, 114)], CHITIN, 6)                                          # hind legs planted
        p.poly([(6, 100), (18, 86), (40, 84), (48, 94), (32, 106), (10, 108)], CHITIN)                                             # the abdomen, down
        for x in (16, 25, 34): p.line([(x, 89), (x - 2, 104)], CHITIN_L, 3, ink=False)
        p.poly([(38, 94), (44, 64), (54, 50), (66, 54), (58, 74), (50, 98)], CHITIN)                                                 # the reared body
        p.line([(50, 74), (70, 84)], CHITIN_L, 6); p.line([(70, 84), (76, 94)], CHITIN_L, 5)                                        # a front leg lifted off the ground
        p.line([(58, 60), (80, 52)], CHITIN, 6); p.line([(80, 52), (86, 66)], CHITIN, 5); p.line([(86, 66), (94, 58)], CHITIN_L, 4)  # the sickle held open
        # The comb over its neck: broad pale blades fanned tall behind the head.
        for i in range(5):
            a = math.radians(98 + i * 17); L = 40 - abs(i - 2) * 6; x0, y0 = 50, 58; x1, y1 = x0 + math.cos(a) * L, y0 - math.sin(a) * L; nx, ny = -math.sin(a), -math.cos(a)
            p.poly([(x0 + nx * 3, y0 + ny * 3), (x1 + nx * 5, y1 + ny * 5), (x1 - nx * 5, y1 - ny * 5), (x0 - nx * 3, y0 - ny * 3)], SHELL)
            p.line([(x0, y0), (x0 + (x1 - x0) * 0.8, y0 + (y1 - y0) * 0.8)], k.shade(SHELL, 0.72)[:3], 2, ink=False)
        p.disc(66, 46, 10, k.shade(CHITIN, 1.25)[:3])                                                                                 # the head, tilted up
        p.disc(70, 44, 3, SEAM, lit=False)
        # Both feelers straight up from the head, spread a little, with short strokes where they shake.
        for dx, top in ((-8, 6), (10, 4)):
            x0, y0, x1, y1 = 66 + dx * 0.3, 38, 66 + dx, top; p.line([(x0, y0), (x1, y1)], CHITIN_L, 5)
            for t in (0.3, 0.55, 0.8):
                xm, ym = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t; side = 1 if dx > 0 else -1
                p.line([(xm + side * 5, ym - 1), (xm + side * 12, ym - 4)], CHITIN_L, 3, ink=False)

    return {"order.summon": summon}
