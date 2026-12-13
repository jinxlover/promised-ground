"""v0.3.10 (hand, issue 90): the five research cards of the air (war.json icon: flying, lifters, gunships, heavy_bombs, ground_crews) and the small signs of a hangar's bays (bay.*, one for each
BayState, read at 17 points in the hangar's panel). Drawn from shapes like the rest of the sheet (make_icons.py), in the aircraft's own paint: black iron, bone bands, one orange plate.
The aircraft from above, their loads and their calls are the aircraft art's (v0310air.py); these are seen from the side, so a research never looks like an aircraft that is there."""
import math


def icons(k):
    BLACK, SOOT, BONE, EARTH, CLAY = (62, 62, 67), (30, 30, 32), k.BONE, (112, 90, 68), (84, 68, 54)

    def at(x, y, s, turn):
        c, n = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        return lambda pts: [(x + (a * c - b * n) * s, y + (a * n + b * c) * s) for a, b in pts]

    def ring(p, m, x, y, rx, ry, turn=0):
        """A ringed fan seen nearly from its edge."""
        o = [(x + math.cos(math.radians(a)) * rx, y + math.sin(math.radians(a)) * ry) for a in range(0, 360, 15)]
        p.poly(m(o), k.DARK); i = [(x + math.cos(math.radians(a)) * rx * .78, y + math.sin(math.radians(a)) * ry * .62) for a in range(0, 360, 15)]; p.poly(m(i), SOOT, lit=False)
        p.line(m([(x - rx * .7, y - ry * .1), (x + rx * .7, y + ry * .1)]), k.STEEL, 3, ink=False); p.poly(m([(x - 4, y - 4), (x + 4, y - 4), (x + 4, y + 4), (x - 4, y + 4)]), k.IRON, lit=False)

    def bomb(p, x, y, s, turn, fat=1.0):
        """A finned bomb lying along its nose: at turn 0 it points right."""
        m = at(x, y, s, turn); w = 13 * fat
        p.poly(m([(-44, -w * 1.2), (-30, -w * 1.2), (-16, -w * .5), (-16, w * .5), (-30, w * 1.2), (-44, w * 1.2), (-36, 0)]), k.DARK)
        p.poly(m([(-26, -w * .45), (-10, -w), (18, -w), (34, -w * .6), (42, 0), (34, w * .6), (18, w), (-10, w), (-26, w * .45)]), BLACK)
        p.poly(m([(2, -w), (11, -w), (11, w), (2, w)]), k.ORANGE, lit=False); p.line(m([(-8, -w * .6), (-4, -w * .6)]), k.STEEL, 3 * s, ink=False)

    def flying(p):
        """The Sparrow leaves the planks, its black smoke behind it."""
        p.poly([(2, 122), (40, 98), (126, 98), (126, 122)], (150, 144, 134)); p.poly([(18, 119), (48, 101), (126, 101), (126, 119)], (74, 74, 76), lit=False)
        for x in (44, 74, 104): p.poly([(x, 113), (x + 14, 113), (x + 16, 107), (x + 4, 107)], BONE, lit=False)
        for x, y, r in ((10, 84, 8), (24, 79, 9)): p.puff(x, y, r, (120, 108, 94))
        m = at(64, 54, 1.02, -20)
        p.poly(m([(-42, -8), (-48, -34), (-34, -34), (-22, -10)]), k.DARK); p.poly(m([(-46, -29), (-36, -29), (-34, -23), (-45, -23)]), BONE, lit=False)
        p.poly(m([(-46, -8), (-18, -15), (22, -15), (42, -8), (48, 0), (42, 9), (8, 13), (-30, 9), (-46, 3)]), BLACK)
        p.poly(m([(6, -15), (12, -25), (26, -25), (34, -13)]), k.DARK); p.line(m([(13, -20), (29, -20)]), BONE, 3, ink=False)
        p.poly(m([(-18, -15), (-4, -15), (-4, -8), (-18, -8)]), k.ORANGE, lit=False); p.line(m([(44, 4), (60, 4)]), k.STEEL, 5)
        p.poly(m([(-12, 1), (18, 1), (6, 25), (-30, 25)]), k.IRON); p.poly(m([(-27, 18), (9, 18), (6, 25), (-30, 25)]), BONE, lit=False)

    def lifters(p):
        """The Lifter Mach 1 over the ground, its ropes out and two men on them."""
        p.poly([(4, 114), (124, 114), (124, 123), (4, 123)], EARTH, lit=False); m = at(64, 40, 1.0, 0)
        p.bar(22, 34, 106, 34, 7, k.DARK); ring(p, m, -42, -10, 18, 8); ring(p, m, 42, -10, 18, 8)
        p.poly([(38, 22), (90, 22), (98, 32), (98, 58), (88, 66), (40, 66), (30, 58), (30, 32)], BLACK); p.box(42, 28, 86, 36, BONE, r=1); p.box(47, 42, 81, 64, SOOT, r=1); p.box(56, 15, 72, 23, k.ORANGE, r=1)
        for x in (50, 78): p.line([(x, 62), (x, 114)], (196, 164, 112), 3)
        for x, y in ((50, 76), (78, 88)): p.box(x - 6, y + 5, x + 6, y + 20, k.OLIVE_D, r=2); p.disc(x, y, 6.5, BONE, lit=False)

    def gunships(p):
        """The Billygoat leans over a place and fires down into it."""
        p.d.ellipse([(52 * k.S), (96 * k.S), (124 * k.S), (122 * k.S)], outline=k.INK, width=9 * k.S); p.d.ellipse([(52 * k.S), (96 * k.S), (124 * k.S), (122 * k.S)], outline=k.shade(k.ORANGE, 1), width=5 * k.S)
        for i, (x, y) in enumerate(((86, 70), (91, 84), (96, 98))): p.line([(x, y), (x + 3, y + 8)], k.FIRE, 5)
        m = at(59, 44, 1.1, 12)
        p.poly(m([(-40, -4), (-48, -26), (-38, -26), (-28, -6)]), k.DARK); p.poly(m([(-46, -22), (-37, -22), (-35, -16), (-44, -16)]), BONE, lit=False)
        p.poly(m([(-46, -6), (-10, -13), (22, -13), (40, -4), (38, 10), (18, 14), (-8, 13), (-46, 1)]), BLACK)
        p.poly(m([(20, -12), (36, -5), (34, 1), (20, -1)]), k.DARK); p.line(m([(22, -7), (34, -3)]), BONE, 3, ink=False); p.poly(m([(-22, -10), (-10, -12), (-10, -4), (-22, -3)]), k.ORANGE, lit=False)
        ring(p, m, 4, -20, 30, 9); p.bar(*m([(24, 12)])[0], *m([(40, 24)])[0], 7, k.STEEL)

    def heavy_bombs(p):
        """One big bomb goes in: cracked ground, thrown earth."""
        p.poly([(2, 96), (34, 88), (60, 100), (92, 88), (126, 96), (126, 124), (2, 124)], EARTH); p.poly([(30, 94), (60, 100), (96, 92), (86, 112), (62, 117), (40, 110)], SOOT, lit=False)
        for a, b in (((36, 106), (18, 118)), ((62, 115), (60, 124)), ((88, 106), (108, 119))): p.line([a, b], SOOT, 4, ink=False)
        for x, y, r in ((18, 78, 6), (30, 62, 5), (108, 74, 6), (98, 58, 5), (114, 54, 4)): p.poly([(x - r, y), (x, y - r), (x + r, y - 1), (x + r * .4, y + r)], CLAY)
        bomb(p, 64, 58, 1.16, 78, 1.25)

    def ground_crews(p):
        """A labourer leans into a trolley with two bombs on it."""
        p.poly([(2, 116), (126, 116), (126, 123), (2, 123)], (150, 144, 134), lit=False)
        bomb(p, 86, 62, .78, 0, 1.05); bomb(p, 84, 82, .78, 0, 1.05); p.box(50, 93, 122, 101, k.IRON, r=1); p.wheel(64, 106, 10); p.wheel(108, 106, 10); p.bar(52, 96, 40, 62, 5, k.STEEL)
        p.bar(20, 84, 8, 116, 10, k.DARK); p.bar(24, 84, 32, 116, 10, k.DARK); p.poly([(14, 86), (18, 48), (36, 46), (36, 70), (30, 88)], k.OLIVE); p.bar(30, 56, 44, 66, 8, k.OLIVE_D)
        p.disc(33, 34, 11, BONE); p.poly([(21, 32), (23, 20), (36, 17), (45, 26), (47, 32)], k.OLIVE_D)

    # ---- The bays: bold, as they stand 17 points high beside a word.

    def lamp(p, lit):
        p.box(48, 4, 80, 22, k.DARK, r=3); p.disc(64, 68, 42, k.FIRE if lit else SOOT, lit=lit); p.ring(64, 68, 42, k.IRON, 9)
        if lit: p.disc(64, 68, 18, k.WHITE, lit=False)

    def ready(p): lamp(p, True)
    def empty(p): lamp(p, False)

    def out(p): p.poly([(10, 118), (10, 70), (30, 70), (30, 98), (98, 98), (98, 70), (118, 70), (118, 118)], k.IRON); p.poly([(64, 6), (98, 46), (76, 46), (76, 84), (52, 84), (52, 46), (30, 46)], BONE)

    def loading(p): p.poly([(48, 4), (80, 4), (80, 34), (104, 34), (64, 70), (24, 34), (48, 34)], k.YELLOW); p.box(8, 78, 120, 98, k.IRON, r=3); p.wheel(34, 108, 15); p.wheel(94, 108, 15)

    def mending(p): p.bar(30, 110, 82, 42, 16, k.WOOD); p.poly([(48, 30), (70, 8), (118, 44), (98, 70)], k.STEEL)

    def building(p):
        for i in range(8): a = math.radians(i * 45); p.bar(64 + math.cos(a) * 30, 64 + math.sin(a) * 30, 64 + math.cos(a) * 58, 64 + math.sin(a) * 58, 22, k.STEEL)
        p.disc(64, 64, 42, k.STEEL, lit=False); p.disc(64, 64, 17, SOOT, lit=False)

    def waiting(p):
        p.poly([(26, 14), (102, 14), (72, 64), (102, 114), (26, 114), (56, 64)], BONE); p.poly([(44, 108), (64, 80), (84, 108)], k.ORANGE, lit=False); p.poly([(46, 34), (82, 34), (64, 60)], k.ORANGE, lit=False)
        p.box(16, 4, 112, 18, k.DARK, r=3); p.box(16, 110, 112, 124, k.DARK, r=3)

    return {"flying": flying, "lifters": lifters, "gunships": gunships, "heavy_bombs": heavy_bombs, "ground_crews": ground_crews, "bay.empty": empty, "bay.building": building, "bay.ready": ready, "bay.out": out, "bay.loading": loading,
            "bay.mending": mending, "bay.waiting": waiting}
