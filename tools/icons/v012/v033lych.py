"""v0.3.3 (track v033-pit, H06): the Lych's pictures, drawn from shapes in the sheet's own style (make_icons.py), in the bugs' own look as v021bugui.py: pale ribbed shell, dark
chitin, earth below, nothing glows. order.lych (Grow a Lych): a Lych side-on, lid low, rakes folded under its front, a bud of fresh earth behind it and the badge that says one more.
order.pit (Lie in wait): a cut through the ground, the lid flush with the surface and cracked round, the bug under it. lesson.pits: a boot stepping on cracked earth over a lid."""
import math


def icons(k):
    SHELL = (196, 178, 144); SHELL_D = (150, 132, 104); CHITIN = (66, 48, 50); CHITIN_L = (104, 80, 78); SAP = (196, 140, 40)
    EARTH = (110, 86, 64); EARTH_D = (52, 40, 30); EARTH_L = (138, 110, 82); BOOT = (54, 50, 44); BOOT_L = (84, 78, 66)

    def lid(p, x0, x1, y, h, c=SHELL):
        """The lid from the side: a low lens of overlapping plates, soil in the grooves."""
        n = 20; top = [(x0 + (x1 - x0) * i / n, y - h * (1 - abs(2 * i / n - 1) ** 1.6)) for i in range(n + 1)]
        p.poly(top + [(x1 - 4, y + 4), (x0 + 4, y + 4)], c)
        for i in (1, 2, 3, 4):                                                     # the plates' back edges
            t = i / 5; x = x0 + (x1 - x0) * t; yy = y - h * (1 - abs(2 * t - 1) ** 1.6)
            p.line([(x, yy + 1), (x - 4, y + 2)], k.shade(c, 0.70)[:3], 3, ink=False)
        for i in range(5):                                                          # soil caked along the grooves
            t = 0.15 + i * 0.17; x = x0 + (x1 - x0) * t; yy = y - h * (1 - abs(2 * t - 1) ** 1.6) * 0.55
            p.line([(x - 6, yy), (x + 6, yy - 1)], EARTH, 3, ink=False)

    def rake(p, x, y, s=1.0):
        """A rake of five curved tines, from the side: fanned, curling back."""
        for i in range(5):
            a = math.radians(-20 + i * 14); L = (16 - abs(i - 2) * 1.5) * s
            p.line([(x, y), (x + math.cos(a) * L, y + math.sin(a) * L * 0.6 + L * 0.5)], k.shade(SHELL_D, 0.9)[:3], 3)

    def lych(p, x, y, s=1.0):
        """A Lych side-on, facing right: the wide flat lid, the wedge head under its front, the rake folded down, short legs splayed."""
        for dx in (-34, -16, 10, 26):
            p.line([(x + dx * s, y + 2 * s), (x + (dx - 6) * s, y + 14 * s)], CHITIN, 5)
        p.poly([(x + 26 * s, y - 2 * s), (x + 44 * s, y + 2 * s), (x + 46 * s, y + 10 * s), (x + 30 * s, y + 10 * s)], k.shade(CHITIN, 1.2)[:3])   # the low wedge head
        p.disc(x + 38 * s, y + 3 * s, 2 * s, (20, 16, 16), lit=False)
        rake(p, x + 34 * s, y + 8 * s, 0.8 * s)
        lid(p, x - 48 * s, x + 40 * s, y + 2 * s, 22 * s)

    def grow(p):
        """Grow a Lych: a Lych side-on, a heap of fresh earth behind it, and the badge that says one more."""
        p.poly([(4, 110), (124, 110), (124, 124), (4, 124)], EARTH_D, lit=False)
        p.poly([(6, 110), (14, 94), (26, 90), (36, 98), (40, 110)], EARTH_L)                                   # the heap it was grown from
        for x, y in ((18, 98), (28, 96)): p.disc(x, y, 3, EARTH, lit=False)
        lych(p, 72, 88, 0.95)
        p.disc(102, 26, 16, SAP, lit=False); p.line([(93, 26), (111, 26)], k.WHITE, 5, ink=False); p.line([(102, 17), (102, 35)], k.WHITE, 5, ink=False)

    def pit(p):
        """Lie in wait: a cut through the ground; the lid flush with the surface and cracked round it, the Lych under it, its rakes folded."""
        p.poly([(4, 30), (124, 30), (124, 124), (4, 124)], EARTH_D, lit=False)                                   # the earth, cut through
        p.poly([(4, 30), (124, 30), (124, 40), (4, 40)], EARTH)                                                   # the worn surface
        for x in (14, 40, 96, 118): p.line([(x, 31), (x + 3, 34)], EARTH_L, 2, ink=False)
        p.poly([(34, 46), (94, 46), (98, 62), (88, 74), (40, 74), (30, 62)], k.shade(EARTH_D, 1.35)[:3], lit=False)  # its hollow
        for dx in (-22, -8, 10, 22):
            p.line([(64 + dx, 62), (64 + dx * 1.4, 72)], CHITIN, 4)
        p.poly([(86, 50), (98, 54), (98, 62), (88, 62)], k.shade(CHITIN, 1.2)[:3])
        rake(p, 92, 58, 0.55)
        p.poly([(30, 32), (98, 32), (96, 40), (78, 46), (50, 46), (32, 40)], SHELL)                               # the lid, its top the ground's own level
        for x in (40, 52, 64, 76, 88): p.line([(x, 33), (x - 2, 44)], k.shade(SHELL, 0.7)[:3], 3, ink=False)
        p.line([(36, 32), (92, 32)], EARTH, 3, ink=False)                                                         # soil over it
        for x0, x1, y in ((22, 30, 26), (98, 108, 26), (16, 24, 22), (104, 112, 21)): p.line([(x0, y + 4), (x1, y)], EARTH_D, 3, ink=False)   # cracks round it

    def lesson(p):
        """Pit bugs (the lesson): a boot coming down on cracked earth, a ring of cracks round the lid under it."""
        p.poly([(4, 82), (124, 82), (124, 124), (4, 124)], EARTH, lit=False)
        p.poly([(24, 82), (104, 82), (98, 94), (30, 94)], SHELL_D)                                                # the lid, flush
        for x in (38, 54, 70, 86): p.line([(x, 83), (x - 2, 93)], k.shade(SHELL_D, 0.7)[:3], 3, ink=False)
        for i in range(10):                                                                                       # the ring of cracks
            a = math.pi * (0.06 + i * 0.098); cx, cy = 64 + math.cos(a) * 46, 88 + math.sin(a) * 9
            p.line([(cx, cy), (cx + math.cos(a) * 9, cy + math.sin(a) * 3 + 2)], EARTH_D, 3, ink=False)
        p.poly([(44, 20), (72, 20), (74, 60), (92, 64), (96, 74), (40, 74), (40, 58)], BOOT)                      # the boot, coming down
        p.poly([(40, 70), (96, 70), (96, 76), (40, 76)], BOOT_L)
        p.line([(48, 26), (68, 26)], BOOT_L, 3, ink=False)

    return {"order.lych": grow, "order.pit": pit, "lesson.pits": lesson}
