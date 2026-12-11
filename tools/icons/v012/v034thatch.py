"""v0.3.4 (track v034-thatch, B05): the lesson's picture (lesson.round, hive.json lessons "round", shown "Round the guns"), drawn from shapes in the sheet's own style
(make_icons.py), in the bugs' own look as v033bomber.py: pale ribbed shell, dark chitin, earth below, nothing that glows. A Sky gun's reach as a dashed ring with the gun's
three barrels under their slatted hood in the middle; a file of three Mourners flying an arc round its edge, the way they learn to go. The Thatch's own card (card.recipe.thatch)
is rendered from its model (tools/blender/cards/v012_v034thatch.py)."""
import math


def icons(k):
    SHELL = (206, 192, 160); CHITIN = (66, 48, 50); CHITIN_L = (104, 80, 78); HIDE = (54, 38, 40); EARTH = (110, 86, 64); REACH = (196, 190, 176)

    def mourner(p, x, y, s, yaw):
        """A Mourner from above, small: the two straight wings across its way, the body, the low head ahead (yaw: the way it flies, radians, 0 = up the tile)."""
        c, sn = math.cos(yaw), math.sin(yaw)
        def at(dx, dy): return (x + (dx * c - dy * sn) * s, y + (dx * sn + dy * c) * s)
        for side in (-1, 1):
            p.poly([at(side * 3, -2), at(side * 26, 1), at(side * 27, 3), at(side * 3, 5)], HIDE)
            p.line([at(side * 3, -2.2), at(side * 27, 0.8)], CHITIN_L, max(2, round(3 * s)))
        p.poly([at(-4, -6), at(4, -6), at(5, 6), at(0, 10), at(-5, 6)], CHITIN)
        p.disc(*at(0, -8), max(2.5, 3.2 * s), k.shade(CHITIN, 1.3)[:3], lit=False)
        for dx in (-2.5, 0, 2.5): p.line([at(dx, -3), at(dx, 5)], k.shade(SHELL, 0.8)[:3], max(1, round(1.6 * s)), ink=False)

    def lesson_round(p):
        cx, cy, r = 70, 74, 34
        p.poly([(4, 116), (124, 116), (124, 126), (4, 126)], EARTH)                                                       # the ground under it all
        for i in range(20):                                                                                               # the guns' reach: dashed
            a0 = i * 18; p.arc(cx, cy, r, a0, a0 + 10, REACH, 3)
        p.poly([(cx - 13, cy + 10), (cx - 9, cy - 4), (cx, cy - 9), (cx + 9, cy - 4), (cx + 13, cy + 10)], k.DARK)         # the slatted hood
        for dx in (-7, 0, 7): p.line([(cx + dx * 0.6, cy - 6), (cx + dx * 1.1, cy - 22)], k.STEEL, 3)                      # three barrels in a fan
        for sx in (-8, -3, 3, 8): p.line([(cx + sx, cy + 8), (cx + sx * 0.7, cy - 3)], k.shade(k.DARK, 0.7)[:3], 1, ink=False)   # the slats' laps
        # the file's way: from below left, round the ring's left edge, away to the top
        pts = []
        for t in range(0, 101, 5):
            a = math.radians(200 - t * 1.6)
            rr = r + 13
            pts.append((cx + rr * math.cos(a), cy - rr * math.sin(a) * 1.0))
        p.line(pts, SHELL, 2, ink=False)
        (ex, ey), (px, py) = pts[-1], pts[-3]; dx, dy = ex - px, ey - py; l = math.hypot(dx, dy) or 1; dx, dy = dx / l, dy / l      # its arrow head
        p.poly([(ex + dx * 7, ey + dy * 7), (ex - dy * 5, ey + dx * 5), (ex + dy * 5, ey - dx * 5)], SHELL, lit=False)
        for f in (0.18, 0.5, 0.82):                                                                                       # three Mourners in file along it
            i = int(f * (len(pts) - 2)); (x0, y0), (x1, y1) = pts[i], pts[i + 1]
            mourner(p, x0, y0, 0.55, math.atan2(x1 - x0, -(y1 - y0)))

    return {"lesson.round": lesson_round}
