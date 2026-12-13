"""v0.3.9 (track v039-signs, G1): the five words over a chosen squad (status.*) and the call for a medic (mark.medic), drawn from shapes in the sheet's own style (make_icons.py).
They are read at 15 to 18 points, so each is one bold shape: rounds over a helmet, a man under a bar, a drooping flag, two marks pointing back, a drop of blood, the medic's square."""


def icons(k):
    def helmet(p, x, y, s, ink):
        p.poly([(x - 30 * s, y), (x - 26 * s, y - 20 * s), (x - 12 * s, y - 32 * s), (x + 12 * s, y - 32 * s), (x + 26 * s, y - 20 * s), (x + 30 * s, y)], ink); p.bar(x - 36 * s, y, x + 36 * s, y, 9 * s, ink)

    def under_fire(p):   # rounds go over his helmet
        helmet(p, 64, 106, 1.15, k.STEEL)
        for y, x in ((22, 14), (44, 34), (22, 72), (44, 92)): p.bar(x, y, x + 26, y, 11, k.ORANGE)

    def pinned(p):   # pressed down flat: a weight on him
        p.poly([(64, 70), (30, 36), (50, 36), (50, 10), (78, 10), (78, 36), (98, 36)], k.ORANGE); p.bar(12, 80, 116, 80, 9, k.STEEL); helmet(p, 64, 114, 0.7, k.STEEL)

    def broken(p):   # the squad's flag, its pole snapped
        p.bar(38, 118, 38, 66, 11, k.STEEL); p.bar(44, 58, 84, 22, 11, k.STEEL); p.poly([(58, 46), (84, 22), (116, 58), (104, 70), (96, 62), (84, 78)], k.ORANGE)

    def routed(p):   # running away: two arrows back
        for x in (6, 58): p.poly([(x + 44, 18), (x + 60, 18), (x + 30, 64), (x + 60, 110), (x + 44, 110), (x, 64)], k.RED)

    def wounded(p):   # a drop of blood
        p.poly([(64, 10), (90, 52), (98, 80), (88, 104), (64, 116), (40, 104), (30, 80), (38, 52)], k.RED)

    def medic(p):   # the medic's square, as he wears it (worn_medic): white cloth, the open hand in our orange. Never a red cross: that sign is protected by law
        p.poly([(8, 8), (120, 8), (120, 120), (8, 120)], k.WHITE)
        for x0, y0, x1, y1 in ((46, 58, 44, 34), (59, 56, 58, 26), (72, 56, 73, 28), (85, 60, 88, 38)): p.line([(x0, y0), (x1, y1)], k.ORANGE, 11, ink=False)
        p.line([(48, 84), (30, 64)], k.ORANGE, 12, ink=False); p.poly([(41, 56), (91, 56), (90, 88), (78, 106), (54, 106), (42, 90)], k.ORANGE, lit=False)

    return {"status.under_fire": under_fire, "status.pinned": pinned, "status.broken": broken, "status.routed": routed, "status.wounded": wounded, "mark.medic": medic}
