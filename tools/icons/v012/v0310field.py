"""v0.3.10 (art-field, GAME_BIBLE 8.57): the airstrip's and the hangar's small icons, drawn from shapes like the rest of the sheet (make_icons.py). Their cards (card.building.airstrip,
card.building.hangar) are renders of the models: tools/blender/war/build_strip.py card, build_hangar.py card. No lettering, no emblem, no wings."""


def icons(k):
    PLANK = (74, 74, 76); STONE = (158, 154, 146); BONE = (226, 220, 204); HOLE = (38, 33, 30); EARTH = (104, 92, 80)

    def ribbon(p, cut=None):
        """The strip running away from the eye, its stone edges, its bars and centre line. cut: where (0 near, 1 far) a hole is."""
        X = lambda t, s: 64 + s * (54 - 38 * t); Y = lambda t: 120 - 104 * t
        p.poly([(X(0, -1.12), Y(0)), (X(1, -1.2), Y(1)), (X(1, 1.2), Y(1)), (X(0, 1.12), Y(0))], STONE)
        p.poly([(X(0, -.8), Y(0)), (X(1, -.8), Y(1)), (X(1, .8), Y(1)), (X(0, .8), Y(0))], PLANK, lit=False)
        for i in range(4): s = (i - 1.5) * .4; p.poly([(X(.04, s - .11), Y(.04)), (X(.2, s - .11), Y(.2)), (X(.2, s + .11), Y(.2)), (X(.04, s + .11), Y(.04))], BONE, lit=False)
        for a, b in ((.30, .46), (.56, .69), (.78, .88)):
            if cut is None or not a - .05 < cut < b + .05: p.poly([(X(a, -.05), Y(a)), (X(b, -.05), Y(b)), (X(b, .05), Y(b)), (X(a, .05), Y(a))], BONE, lit=False)

    def airstrip(p): ribbon(p)

    def hole(p, x, y, r):
        p.poly([(x - r * 1.5, y - 2), (x - r * .7, y - r * .9), (x + r * .3, y - r * .75), (x + r * 1.4, y - r * .5), (x + r * 1.25, y + r * .5), (x + r * .2, y + r * .9), (x - r * .9, y + r * .7)], HOLE, lit=False)
        for dx, dy, tx, ty in ((-1.2, -.3, -1.9, -1.3), (-.4, -.8, -.6, -1.9), (.6, -.7, .9, -1.8), (1.2, -.1, 2.0, -.9), (-1.0, .5, -1.8, .1), (.9, .6, 1.8, .3)): p.bar(x + dx * r, y + dy * r, x + tx * r, y + ty * r, 7, k.STEEL)   # planks curled back

    def cut(p): ribbon(p, .52); hole(p, 64, 66, 17)

    def mend(p):
        """New planks laid across the hole, a maul over them."""
        ribbon(p, .5)
        for i in range(4): p.poly([(36 + i * 14, 52 + i % 2 * 2), (48 + i * 14, 52 + i % 2 * 2), (48 + i * 14, 84 - i % 2 * 2), (36 + i * 14, 84 - i % 2 * 2)], k.STEEL)
        p.bar(112, 108, 80, 44, 7, k.WOOD); p.poly([(62, 40), (90, 24), (98, 38), (70, 54)], k.DARK)

    def hangar(p):
        """From the front: two open bays between thick earth walls, the roof rising toward the eye, one orange plate between its bars, a lamp over each bay."""
        p.poly([(4, 118), (124, 118), (124, 124), (4, 124)], STONE, lit=False); p.poly([(12, 56), (116, 56), (116, 118), (12, 118)], (34, 33, 33), lit=False)
        for x0, x1 in ((6, 20), (57, 71), (108, 122)): p.poly([(x0 + 1, 64), (x1 - 1, 64), (x1, 118), (x0, 118)], EARTH); p.box(x0 + 1, 74, x1 - 1, 118, k.IRON, r=1); p.box(x0 + 3, 80, x1 - 3, 86, BONE, r=0)
        for x in (13, 64, 115): p.bar(x - 6, 66, x, 50, 5, k.DARK); p.bar(x + 6, 66, x, 50, 5, k.DARK)
        p.poly([(16, 18), (112, 18), (126, 46), (2, 46)], PLANK); p.box(2, 44, 126, 52, k.DARK, r=1)
        p.poly([(34, 23), (42, 23), (40, 41), (30, 41)], BONE, lit=False); p.poly([(56, 24), (72, 24), (74, 40), (54, 40)], k.ORANGE)
        for x in (82, 94): p.poly([(x, 23), (x + 8, 23), (x + 12, 41), (x + 2, 41)], BONE, lit=False)
        for x in (36, 92): p.disc(x, 12, 6, k.FIRE)

    return {"strip.airstrip": airstrip, "strip.cut": cut, "strip.mend": mend, "strip.hangar": hangar}
