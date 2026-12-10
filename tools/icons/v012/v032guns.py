"""v0.3.2 (track v032-guns): the guns' Walk and Hold line buttons (G04) and the Ox's three shell kinds (G21). Drawn from shapes like the rest of the sheet (make_icons.py)."""
import math


def icons(k):
    def _burst(p, x, y, r):
        """A shell's burst on the ground: a fire disc and its spikes."""
        p.disc(x, y, r, k.FIRE, lit=False)
        for a in range(0, 360, 45):
            t = math.radians(a); p.line([(x + math.cos(t) * r * 0.9, y + math.sin(t) * r * 0.9), (x + math.cos(t) * r * 1.8, y + math.sin(t) * r * 1.8)], k.ORANGE, 4)

    def _soldier(p, x, y, s=1.0):
        """A small man of ours from the side, walking forward (to the right), rifle up."""
        p.disc(x, y - 30 * s, 6 * s, k.BONE, lit=False)                                                 # head
        p.poly([(x - 6 * s, y - 24 * s), (x + 6 * s, y - 24 * s), (x + 5 * s, y - 6 * s), (x - 5 * s, y - 6 * s)], k.OLIVE)   # body
        p.bar(x - 3 * s, y - 6 * s, x - 9 * s, y + 8 * s, 5 * s, k.OLIVE_D); p.bar(x + 3 * s, y - 6 * s, x + 9 * s, y + 8 * s, 5 * s, k.OLIVE_D)   # legs apart
        p.bar(x - 2 * s, y - 20 * s, x + 16 * s, y - 26 * s, 4 * s, k.DARK)                             # the rifle forward

    def _shell(p, x, nose, band, tip_sharp=False, cap=None):
        """A tall round standing upright: the case, a coloured band, the nose (sharp: a slim dart)."""
        p.box(x - 14, 64, x + 14, 116, k.COPPER, r=3)                                                   # the case
        p.box(x - 15, 110, x + 15, 118, k.DARK, r=2)                                                    # its rim
        if tip_sharp:
            p.poly([(x - 9, 64), (x + 9, 64), (x + 3, 22), (x, 10), (x - 3, 22)], k.STEEL)              # a slim steel dart
            p.poly([(x - 14, 68), (x + 14, 68), (x + 9, 58), (x - 9, 58)], k.DARK)                       # the sabot round it
        else:
            p.poly([(x - 14, 64), (x + 14, 64), (x + 11, 40), (x + 5, 28), (x - 5, 28), (x - 11, 40)], nose)
            if cap: p.box(x - 5, 22, x + 5, 30, cap, r=2)                                               # a blunt fuse
        if band: p.box(x - 14, 76, x + 14, 84, band, r=1)

    def walk(p):
        """A line of three bursts stepping forward (an arrow on), and one of ours behind it."""
        p.poly([(4, 112), (124, 112), (124, 122), (4, 122)], (110, 86, 64), lit=False)                  # the ground
        for i, x in enumerate((62, 80, 98)): _burst(p, x, 92 - i * 2, 7)
        p.line([(58, 56), (102, 56)], k.ORANGE, 6); p.poly([(102, 46), (120, 56), (102, 66)], k.ORANGE)  # the step forward
        _soldier(p, 26, 104, 1.1)

    def holdline(p):
        """A dashed trip line with two pegs, the shells' block waiting behind it."""
        p.poly([(4, 112), (124, 112), (124, 122), (4, 122)], (110, 86, 64), lit=False)
        p.box(14, 70, 70, 100, (150, 110, 40), r=3)                                                     # the laid block
        for x in (22, 38, 54): p.disc(x + 4, 85, 4, k.FIRE, lit=False)                                  # where the shells will fall
        for x0 in range(78, 120, 12): p.line([(x0, 92), (x0 + 7, 92)], k.YELLOW, 5)                     # the trip line, dashed
        for x in (82, 112): p.bar(x, 112, x, 80, 5, k.WOOD); p.disc(x, 78, 4, k.BONE, lit=False)        # its pegs
        p.line([(96, 30), (96, 60)], k.ORANGE, 5); p.poly([(88, 58), (104, 58), (96, 70)], k.ORANGE)    # they come from beyond it

    def shell_pierce(p):
        """The piercing slug: a slim steel dart on a case, black band."""
        _shell(p, 64, None, k.DARK, tip_sharp=True)

    def shell_blast(p):
        """The blast round: a blunt fuse nose, an orange band."""
        _shell(p, 64, k.OLIVE, k.ORANGE, cap=k.STEEL)

    def shell_smoke(p):
        """The smoke round: a white band, a puff over it."""
        _shell(p, 58, k.SMOKE, k.WHITE, cap=k.DARK)
        p.puff(96, 40, 18)

    return {"order.walk": walk, "order.holdline": holdline, "order.shell_pierce": shell_pierce, "order.shell_blast": shell_blast, "order.shell_smoke": shell_smoke}
