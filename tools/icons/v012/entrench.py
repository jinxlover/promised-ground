"""v0.1.2 (entrench W2): the Entrench button and the three stance buttons (stand, crouch, lie down), drawn from shapes in the sheet's own style (make_icons.py)."""


def icons(k):
    EARTH = (110, 86, 64); EARTH_D = (52, 40, 30); SPOIL = (132, 104, 74)

    def soldier(p, parts):
        """A soldier from parts: (kind, ...) in order, back to front. Helmet and coat dark, the colony's orange on the left shoulder."""
        for part in parts:
            kind = part[0]
            if kind == "bar": p.bar(*part[1:5], part[5], part[6])
            elif kind == "poly": p.poly(part[1], part[2])
            elif kind == "disc": p.disc(*part[1:4], part[4])

    def entrench(p):
        """Dig in here: a trench cut at the men's feet, the spoil thrown up in front, a helmet in it and the folding tool stuck in the spoil."""
        p.poly([(4, 70), (34, 70), (40, 108), (88, 108), (94, 70), (124, 70), (124, 124), (4, 124)], EARTH)
        p.poly([(34, 70), (94, 70), (88, 108), (40, 108)], EARTH_D, lit=False)
        p.poly([(70, 70), (82, 52), (104, 46), (124, 58), (124, 70)], SPOIL)                       # the spoil bank, the enemy's side
        p.disc(56, 72, 15, k.DARK); p.box(40, 72, 72, 80, k.DARK, r=3)                              # a helmet just over the lip
        p.bar(98, 50, 112, 14, 6, k.WOOD); p.poly([(106, 12), (122, 6), (124, 20), (110, 26)], k.IRON)  # the entrenching tool

    def stand(p):
        """Stand: a soldier upright, rifle held across him."""
        soldier(p, [("bar", 54, 82, 50, 120, 12, k.DARK), ("bar", 74, 82, 78, 120, 12, k.DARK),
                    ("poly", [(46, 40), (82, 40), (86, 88), (42, 88)], k.OLIVE_D), ("poly", [(44, 40), (58, 40), (56, 54), (44, 54)], k.ORANGE),
                    ("bar", 30, 76, 100, 46, 7, k.DARK), ("disc", 64, 26, 14, k.BONE), ("poly", [(48, 22), (80, 22), (84, 30), (44, 30)], k.DARK)])

    def crouch(p):
        """Crouch: down on one knee, rifle up."""
        soldier(p, [("poly", [(50, 92), (86, 92), (92, 118), (78, 118), (74, 104), (58, 104)], k.DARK), ("bar", 44, 96, 40, 120, 12, k.DARK),
                    ("poly", [(42, 56), (74, 50), (82, 94), (44, 98)], k.OLIVE_D), ("poly", [(40, 56), (54, 54), (54, 68), (42, 70)], k.ORANGE),
                    ("bar", 50, 74, 120, 58, 7, k.DARK), ("disc", 60, 40, 14, k.BONE), ("poly", [(44, 36), (76, 34), (80, 42), (40, 44)], k.DARK)])

    def prone(p):
        """Lie down: flat on the ground, rifle forward."""
        p.poly([(6, 106), (122, 106), (122, 116), (6, 116)], EARTH, lit=False)
        soldier(p, [("bar", 10, 100, 40, 96, 11, k.DARK), ("bar", 12, 92, 40, 90, 10, k.DARK),
                    ("poly", [(38, 82), (84, 80), (86, 102), (38, 104)], k.OLIVE_D), ("poly", [(70, 80), (84, 80), (84, 90), (70, 90)], k.ORANGE),
                    ("bar", 78, 94, 124, 86, 7, k.DARK), ("disc", 98, 80, 13, k.BONE), ("poly", [(84, 74), (112, 72), (114, 80), (84, 82)], k.DARK)])

    return {"order.entrench": entrench, "order.stand": stand, "order.crouch": crouch, "order.prone": prone}
