"""v0.3.10: the Snuffer's drawn pictures (GAME_BIBLE 8.55), in the sheet's own style (make_icons.py) and the bugs' look: dark chitin, pale stalks, amber, green only in seams.

    mark.snuffer    the sighting mark on both maps (our men's Rocket bug): the bug from the side, low plates, legs, head down, and four tall blunt stalks standing at its back end
    mark.dart       one stalk ready (its panel counts them): a whole stalk, slanted, dark blunt tip with its pit, red strip down its side, folded fins, the torn end of its stem
    mark.dart_grow  one growing: the red bud low in the stem's cup, the stalk still to come only an outline above it
The cards (card.bug.snuffer, card.make.snuffer) are rendered from the model: tools/blender/cards/v012_v0310snuffer.py."""


def icons(k):
    WAX = (232, 216, 180); WAX_D = (176, 150, 112); TIP = (70, 52, 44); CHITIN = (84, 60, 48); CHITIN_L = (128, 94, 72); SEAM = (86, 150, 118); SAP = (222, 152, 44); FLESH = (128, 30, 44); RED = (168, 52, 52)

    def turned(pts, a, c=(64, 64)):
        """Points turned by a degrees round a middle."""
        import math
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a)); return [(c[0] + (x - c[0]) * ca - (y - c[1]) * sa, c[1] + (x - c[0]) * sa + (y - c[1]) * ca) for x, y in pts]

    def mark_snuffer(p):
        for x, y0 in ((14, 9), (32, 5), (50, 7), (68, 12)):                                                                        # the stalks: at the back end, blunt, no points
            p.poly([(x - 6, 74), (x - 6, y0 + 7), (x - 3, y0), (x + 3, y0), (x + 6, y0 + 7), (x + 6, 74)], WAX); p.poly([(x - 6, y0 + 13), (x - 6, y0 + 7), (x - 3, y0), (x + 3, y0), (x + 6, y0 + 7), (x + 6, y0 + 13)], TIP, lit=False)
        for a, b, c in (((24, 92), (12, 104), (8, 122)), ((46, 94), (42, 108), (34, 122)), ((76, 94), (80, 108), (74, 122)), ((94, 92), (104, 106), (102, 122))): p.line([a, b, c], CHITIN_L, 9)
        p.poly([(3, 92), (8, 76), (30, 67), (62, 66), (92, 73), (100, 86), (92, 98), (20, 100)], CHITIN)                          # low back, in plates
        p.poly([(90, 76), (106, 78), (122, 92), (124, 104), (114, 108), (98, 100), (88, 92)], CHITIN_L)                           # the head, carried low
        for x in (32, 54, 76): p.line([(x, 70), (x - 5, 96)], SEAM, 4, ink=False)
        p.disc(112, 94, 4, (20, 14, 12), lit=False)

    def mark_dart(p):
        t = lambda *v: turned(v, 38)
        p.poly(t((47, 102), (49, 124), (79, 124), (81, 102)), CHITIN); p.line(t((51, 115), (77, 115)), SEAM, 4, ink=False)        # a short stub of its stem
        for s in (-1, 1): p.poly(t((64 + s * 13, 66), (64 + s * 25, 96), (64 + s * 24, 108), (64 + s * 12, 98)), WAX_D)           # two fins, folded back along it
        p.poly(t((50, 106), (50, 16), (54, 6), (60, 1), (68, 1), (74, 6), (78, 16), (78, 106)), WAX)
        p.poly(t((50, 24), (50, 16), (54, 6), (60, 1), (68, 1), (74, 6), (78, 16), (78, 24)), TIP, lit=False)
        p.line(t((72, 30), (72, 100)), RED, 7, ink=False); p.disc(*t((70, 15))[0], 4.5, (14, 10, 9), lit=False)

    def mark_dart_grow(p):
        # the stalk to come, in dashes
        for a, b in (((47, 70), (47, 22)), ((81, 70), (81, 22))):
            for i in range(3): t0, t1 = i / 3 + .04, i / 3 + .24; p.line([(a[0], a[1] + (b[1] - a[1]) * t0), (a[0], a[1] + (b[1] - a[1]) * t1)], WAX, 6, ink=False)
        p.line([(48, 17), (53, 9), (59, 5)], WAX, 6, ink=False); p.line([(69, 5), (75, 9), (80, 17)], WAX, 6, ink=False)
        p.poly([(48, 100), (47, 84), (52, 72), (60, 66), (68, 66), (76, 72), (81, 84), (80, 100)], (176, 40, 52)); p.poly([(57, 72), (61, 66), (67, 66), (71, 72), (64, 79)], WAX, lit=False)
        p.poly([(34, 92), (44, 99), (84, 99), (94, 92), (88, 124), (40, 124)], CHITIN); p.line([(43, 111), (85, 111)], SEAM, 5, ink=False)   # the cup of its stem

    return {"mark.snuffer": mark_snuffer, "mark.dart": mark_dart, "mark.dart_grow": mark_dart_grow}
