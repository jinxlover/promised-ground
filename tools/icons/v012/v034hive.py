"""v0.3.4 (track v034-hive, B25): the lesson "loads" (shown "Wide baskets", hive.json lessons), drawn from shapes in the sheet's own style (make_icons.py) in the bugs' own look as
v021bugui.py and v033bomber.py: pale ribbed shell, dark chitin, earth below, nothing that glows. A Basket bug side on, its basket of curved back-spines spread wide and heaped high with ore
lumps, beside a small one carrying the old load. The four new Grow cards (card.building.warren_low, .warren_tall, .cistern, .listening_floor) are rendered from their grown models by
tools/blender/cards/v012_v021bugui.py (every bug row that may be grown)."""


def icons(k):
    SHELL = (206, 192, 160); CHITIN = (66, 48, 50); CHITIN_L = (104, 80, 78); ORE = (120, 96, 84); ORE_D = (84, 66, 60); EARTH = (110, 86, 64)

    def porter(p, x, y, s=1.0, wide=1.0, heap=1.0):
        """A Basket bug side on, facing right: six legs, a low body, the head and jaws ahead, its basket of curved spines on its back, the load heaped in it."""
        for dx in (-10, 0, 10): p.line([(x + dx * s, y), (x + (dx - 4) * s, y + 12 * s), (x + (dx - 7) * s, y + 14 * s)], CHITIN, max(2, round(3 * s)))   # the legs
        p.poly([(x - 18 * s, y - 2 * s), (x + 14 * s, y - 4 * s), (x + 18 * s, y + 3 * s), (x - 16 * s, y + 5 * s)], CHITIN)                                          # the body
        p.disc(x + 22 * s, y - 1 * s, 6 * s, k.shade(CHITIN, 1.25)[:3], lit=False); p.line([(x + 26 * s, y + 2 * s), (x + 32 * s, y + 5 * s)], CHITIN_L, max(2, round(2.5 * s)))   # head, jaw
        w = 20 * s * wide; h = 26 * s * heap; top = y - 4 * s
        for i in range(5):                                                                                                                                                  # the basket's spines, curving up and out
            t = i / 4; bx = x - 14 * s + 26 * s * t; out = (t - 0.5) * w * 0.9
            p.line([(bx, top), (bx + out * 0.4, top - h * 0.45), (bx + out, top - h * 0.75)], SHELL, max(2, round(2.6 * s)))
        lumps = [(-0.45, 0.55, 0.30), (-0.05, 0.62, 0.34), (0.38, 0.55, 0.30), (-0.25, 0.85, 0.30), (0.18, 0.88, 0.32), (0.0, 1.08, 0.28)]
        for i, (lx, ly, lr) in enumerate(lumps):                                                                                                                            # the heap of ore lumps
            if ly > 0.6 + 0.5 * heap: continue
            p.disc(x - 1 * s + lx * w, top - ly * h, lr * min(w, 14 * s * wide + 6 * s), ORE if i % 2 == 0 else ORE_D)

    def lesson_loads(p):
        """Wide baskets: a Basket bug with its basket spread wide and heaped high, a small one behind it with the old load."""
        p.poly([(4, 116), (124, 116), (124, 126), (4, 126)], EARTH)
        porter(p, 30, 104, 0.6, wide=0.8, heap=0.55)
        porter(p, 74, 98, 1.25, wide=1.3, heap=1.1)

    return {"lesson.loads": lesson_loads}
