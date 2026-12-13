"""v0.3.10: the Snuffer's drawn pictures (GAME_BIBLE 8.55), in the sheet's own style (make_icons.py) and the bugs' look: dark chitin, pale stalks, amber, green only in seams.

    mark.snuffer    the sighting mark on both maps (our men's Rocket bug): four pale candles on a low dark back, plain enough for 16 px
    mark.dart       one stalk ready (its panel counts them): a pale stalk standing in its cup
    mark.dart_grow  one growing: the red bud in the cup, the part still to come only an outline
The cards (card.bug.snuffer, card.make.snuffer) are rendered from the model: tools/blender/cards/v012_v0310snuffer.py."""


def icons(k):
    WAX = (232, 216, 180); WAX_D = (176, 150, 112); TIP = (70, 52, 44); CHITIN = (84, 60, 48); CHITIN_L = (128, 94, 72); SEAM = (86, 150, 118); SAP = (222, 152, 44); FLESH = (128, 30, 44); RED = (168, 52, 52)

    def stalk(p, x, y0, y1, w):
        """A stalk standing from y1 (its foot) up to y0: pale, ringed, its blunt tip dark with a dry pit."""
        p.poly([(x - w, y1), (x - w, y0 + w * 1.6), (x - w * 0.6, y0 + w * 0.5), (x, y0), (x + w * 0.6, y0 + w * 0.5), (x + w, y0 + w * 1.6), (x + w, y1)], WAX)
        p.poly([(x - w * 0.86, y0 + w * 1.9), (x - w * 0.5, y0 + w * 0.7), (x, y0 + w * 0.3), (x + w * 0.5, y0 + w * 0.7), (x + w * 0.86, y0 + w * 1.9)], TIP, lit=False)

    def mark_snuffer(p):
        for x in (25, 51, 77, 103): stalk(p, x, 8, 78, 8.5)
        p.poly([(4, 104), (14, 82), (34, 72), (94, 72), (114, 82), (124, 104), (112, 114), (16, 114)], CHITIN)                    # the low back they stand on
        p.line([(16, 92), (40, 84), (88, 84), (112, 92)], SEAM, 4, ink=False)
        for x in (25, 51, 77, 103): p.disc(x, 76, 7, SAP)                                                                          # the bladders at their roots

    def cup(p):
        p.poly([(40, 122), (46, 96), (36, 78), (92, 78), (82, 96), (88, 122)], CHITIN); p.line([(47, 98), (81, 98)], SEAM, 4, ink=False); p.line([(45, 110), (83, 110)], SEAM, 4, ink=False)
        for s in (-1, 1): p.line([(64 + s * 24, 84), (64 + s * 30, 70), (64 + s * 22, 58)], CHITIN_L, 7)                            # its grips

    def mark_dart(p):
        stalk(p, 64, 4, 92, 17)
        for y in (46, 62): p.arc(64, y - 22, 22, 55, 125, WAX_D, 4)                                                                # its growth rings, curved round it
        for s in (-1, 1): p.disc(64 + s * 8, 24, 3.4, (20, 14, 12), lit=False)                                                     # the two dry pits
        cup(p)

    def mark_dart_grow(p):
        for a, b in (((47, 70), (47, 30)), ((81, 70), (81, 30)), ((47, 30), (64, 6)), ((81, 30), (64, 6))):                        # the stalk to come, in dashes
            for i in range(0, 4): t0, t1 = i / 4 + 0.03, i / 4 + 0.17; p.line([(a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0), (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)], WAX_D, 5, ink=False)
        p.poly([(46, 90), (46, 70), (54, 56), (64, 46), (74, 56), (82, 70), (82, 90)], FLESH); p.poly([(56, 60), (64, 46), (72, 60), (64, 66)], WAX); p.line([(64, 68), (64, 80)], RED, 4, ink=False); cup(p)

    return {"mark.snuffer": mark_snuffer, "mark.dart": mark_dart, "mark.dart_grow": mark_dart_grow}
