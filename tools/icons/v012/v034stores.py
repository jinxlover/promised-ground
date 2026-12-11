"""v0.3.4 (v034-stores): stone (good.stone, and its small top bar picture, made by make_icons from the same drawer), the research Extra carry weight (war.json makes
extra_carry, icon "extra_carry") and the labourers' Back to the ship (order.sleep). Drawn from shapes like the rest of the sheet (make_icons.py). GAME_BIBLE 8.44.
Our own shapes: cut grey blocks, a labourer's load, the ship's hull; no cart, no frame, no shovel."""


def icons(k):
    STONE = (150, 146, 138); STONE_D = (112, 108, 102); SMOCK = (196, 186, 160); CAP = (92, 84, 70); CUFF = (120, 110, 92); BLACK = (46, 46, 50); AMBER = (236, 176, 70)

    def block(p, x0, y0, x1, y1, c=STONE):
        """A cut block seen from a little above: its face and its lit top, a chisel line across."""
        t = (y1 - y0) * 0.3; p.poly([(x0, y0 + t), (x0 + t, y0), (x1, y0), (x1, y1 - t), (x1 - t, y1), (x0, y1)], STONE_D)
        p.poly([(x0, y0 + t), (x0 + t, y0), (x1, y0), (x1 - t, y0 + t)], k.shade(c, 1.15)[:3]); p.box(x0, y0 + t, x1 - t, y1, c, r=1)
        p.line([(x0 + 4, y0 + t + (y1 - y0 - t) * 0.55), (x1 - t - 6, y0 + t + (y1 - y0 - t) * 0.45)], STONE_D, 2, ink=False)

    def good_stone(p):
        """Stone: three cut grey blocks, two below and one on top."""
        block(p, 8, 64, 66, 112); block(p, 62, 66, 120, 114); block(p, 30, 22, 94, 72)

    def extra_carry(p):
        """Research Extra carry weight: a labourer from the side, bent a little, two courses of cut blocks lashed on his back where he carried one; an arrow up."""
        k._ground(p, 116); x, y = 84, 40
        p.bar(x - 4, y + 60, x - 10, y + 76, 8, CAP); p.bar(x + 8, y + 60, x + 14, y + 76, 8, CAP)                                   # legs
        p.box(x - 16, y + 10, x + 16, y + 64, SMOCK, r=7); p.box(x - 6, y + 11, x + 8, y + 21, k.ORANGE, r=2)                         # smock, orange shoulder
        p.disc(x + 6, y, 12, k.BONE); p.poly([(x - 6, y - 5), (x - 5, y - 17), (x + 6, y - 22), (x + 18, y - 17), (x + 19, y - 5)], CAP); p.box(x - 8, y - 7, x + 20, y - 1, CUFF, r=2)
        block(p, x - 58, y + 36, x - 16, y + 64); block(p, x - 58, y + 8, x - 16, y + 36)                                            # the two courses on his back
        p.line([(x - 14, y + 14), (x - 36, y + 8)], k.WOOD, 4); p.line([(x - 14, y + 56), (x - 36, y + 64)], k.WOOD, 4)                # the lashings
        p.poly([(20, 44), (20, 28), (10, 28), (28, 8), (46, 28), (36, 28), (36, 44)], k.GREEN)                                       # more: an arrow up

    def order_sleep(p):
        """Back to the ship: the ship's black hull with its lit door and the arrow into it."""
        p.poly([(10, 112), (10, 60), (26, 44), (118, 44), (118, 112)], BLACK)
        for i in range(4): x = 40 + i * 20; p.d.rectangle([(x - 2) * k.S, 56 * k.S, (x + 2) * k.S, 60 * k.S], fill=k.shade(AMBER, 1))
        p.box(84, 70, 110, 112, AMBER, r=2); p.box(108, 50, 116, 58, k.ORANGE, r=1)
        p.poly([(18, 84), (54, 84), (54, 74), (78, 92), (54, 110), (54, 100), (18, 100)], k.GREEN)

    return {"good.stone": good_stone, "extra_carry": extra_carry, "order.sleep": order_sleep}
