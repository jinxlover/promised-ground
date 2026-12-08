"""v0.1.2 (economy W1): the population's picture for the top bar and the cards' price rows. Drawn from shapes like the rest of the sheet (make_icons.py).
The homes', piles' and the Clearing squad's pictures are rendered cards (tools/blender/war/build_homes.py card, tools/blender/cards/v012_economy.py)."""


def icons(k):
    def population(p):
        """Three people, head and shoulders, under one roof: the room our homes give."""
        p.poly([(10, 62), (64, 16), (118, 62), (106, 62), (64, 28), (22, 62)], k.DARK)            # the roof
        for x, c in ((34, k.OLIVE), (94, k.OLIVE), (64, k.OLIVE_D)):
            y = 92 if x != 64 else 84
            p.poly([(x - 22, 124), (x - 18, y + 14), (x - 8, y + 6), (x + 8, y + 6), (x + 18, y + 14), (x + 22, 124)], c); p.disc(x, y - 8, 13, k.BONE)
        p.box(56, 108, 72, 116, k.ORANGE, r=2)                                                    # the colony's orange on the middle one
    return {"population": population}
