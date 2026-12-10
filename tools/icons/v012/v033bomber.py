"""v0.3.3 (track v033-bomber, H08): the bug player's Mourners tile (card.make.flight, war.json makes "flight") and the lesson's picture (lesson.sky, hive.json lessons "sky"),
drawn from shapes in the sheet's own style (make_icons.py), in the bugs' own look as v021bugui.py: pale ribbed shell, dark chitin, earth below, nothing that glows.
The Mourner as the silhouette check reads it (GAME_BIBLE 8.43): a long straight bar of wing with a small basket hanging under it. One spar along each front edge, dark hide behind
it to a straight back edge and a point: no fingers, no scallops, no feathers, no tail. The Bomber bug's own card (card.bug.mourner) is rendered from its model
(tools/blender/cards/v012_app.py)."""
import math


def icons(k):
    SHELL = (206, 192, 160); CHITIN = (66, 48, 50); CHITIN_L = (104, 80, 78); HIDE = (54, 38, 40); STONE = (98, 92, 84); STONE_D = (62, 58, 52); LICHEN = (160, 166, 140)

    def mourner(p, x, y, s=1.0, stone=True, tilt=0.0):
        """A Mourner seen from ahead and a little below, wings level: the two straight wings to their points, the body between, the cradle of legs under it (a stone in it)."""
        def at(dx, dy): c, sn = math.cos(tilt), math.sin(tilt); return (x + (dx * c - dy * sn) * s, y + (dx * sn + dy * c) * s)
        for side in (-1, 1):
            # the hide: from the root (wide) to the point, straight back edge below the spar
            p.poly([at(side * 6, -3), at(side * 58, -6), at(side * 60, -5.5), at(side * 6, 6)], HIDE)
            # the spar along the front edge: three pale-rimmed segments, knuckles at the wrist and the mid joint
            for a, b in ((6, 22), (22, 41), (41, 60)):
                p.line([at(side * a, -3.5 - (a - 6) * 0.045), at(side * b, -3.5 - (b - 6) * 0.045)], CHITIN_L, max(2, round(4 * s - (a > 30))))
            for kx in (22, 41): p.disc(*at(side * kx, -3.5 - (kx - 6) * 0.045), max(1.5, 2.6 * s), SHELL, lit=False)
            # the cradle: two legs a side curving out, down and in to meet under the stone
            for dx, out in ((4, 13), (7, 16)):
                p.line([at(side * dx, 5), at(side * out, 12), at(side * (out - 3), 25), at(side * 3, 29)], CHITIN, max(2, round(3.4 * s)))
        p.poly([at(-8, -4), at(8, -4), at(9, 6), at(4, 10), at(-4, 10), at(-9, 6)], CHITIN)                                  # the body between the wings
        p.disc(*at(0, -6), 5.5 * s, k.shade(CHITIN, 1.3)[:3]); p.disc(*at(-2.2, -7), 1.3 * s, SHELL, lit=False); p.disc(*at(2.2, -7), 1.3 * s, SHELL, lit=False)   # the low head, its eyes
        for dx in (-5, 0, 5): p.line([at(dx, -3), at(dx * 1.1, 5)], k.shade(SHELL, 0.8)[:3], max(1, round(2 * s)), ink=False)  # the flat back plates' rims
        if stone:                                                                                                         # a crusted lump, not a ball
            p.poly([at(*q) for q in ((-8, 14), (-4, 9), (3, 9.5), (8, 13), (8.5, 19), (4, 24), (-3, 24.5), (-8.5, 20))], STONE)
            p.poly([at(*q) for q in ((1, 21), (6, 17.5), (7.5, 20), (3.5, 23.5))], STONE_D, lit=False); p.disc(*at(-4, 13.5), 1.4 * s, LICHEN, lit=False)   # its shadowed underside, a speck of lichen

    def flight_tile(p):
        """The Mourners tile: one Mourner flying at us, wings level across the whole tile, a stone in its cradle."""
        mourner(p, 64, 52, 1.0)

    def lesson_sky(p):
        """The lesson: two Mourners in file high over a line of guns' smoke."""
        for i, x in enumerate((22, 46, 74, 100)): p.puff(x, 106 - (i % 2) * 4, 11 + (i % 2) * 3)
        p.bar(14, 112, 50, 100, 6, k.DARK); p.bar(70, 114, 104, 101, 6, k.DARK)                                              # the barrels behind the wire
        p.poly([(4, 118), (124, 118), (124, 126), (4, 126)], (110, 86, 64))
        mourner(p, 44, 30, 0.62, tilt=-0.05); mourner(p, 90, 50, 0.52, tilt=-0.05)

    return {"card.make.flight": flight_tile, "lesson.sky": lesson_sky}
