"""v0.3.2 (v032-workers): the idle labourers button by the small map (G03), the labourers' Back to work (G02) and the Engineers' Mend box (G24).
Drawn from shapes like the rest of the sheet (make_icons.py). The labourer reads as GAME_BIBLE's: a close knit cap with a rolled cuff, a pale canvas smock, no helmet, no gun."""


def icons(k):
    SMOCK = (196, 186, 160); CAP = (92, 84, 70); CUFF = (120, 110, 92)

    def labourer(p, x, y):
        """A labourer's head and shoulders from the front: the pale smock over the shoulders, the orange left shoulder, the face, a knit cap with its rolled cuff."""
        p.box(x - 16, y + 10, x + 16, y + 34, SMOCK, r=6); p.box(x + 8, y + 11, x + 16, y + 19, k.ORANGE, r=2)
        p.disc(x, y + 2, 9, k.BONE); p.poly([(x - 10, y - 2), (x - 9, y - 12), (x, y - 16), (x + 9, y - 12), (x + 10, y - 2)], CAP); p.box(x - 11, y - 4, x + 11, y + 1, CUFF, r=2)

    def waiting(p):
        """A clock face at the top right: they wait for work (as the other idle buttons' clock)."""
        p.disc(100, 28, 18, k.WHITE); p.ring(100, 28, 18, k.DARK, 4); p.line([(100, 28), (100, 16)], k.DARK, 4, ink=False); p.line([(100, 28), (110, 32)], k.DARK, 4, ink=False)

    def idle_labourers(p):
        """Idle labourers: two labourers standing with empty hands, a sack set down beside them, and the clock."""
        k._ground(p, 112)
        for x, y in ((30, 64), (64, 70)): labourer(p, x, y)
        p.poly([(88, 112), (90, 90), (97, 82), (108, 84), (116, 94), (116, 112)], (176, 150, 104)); p.line([(96, 86), (110, 88)], k.WOOD, 3); waiting(p)

    def order_work(p):
        """Back to work: a labourer's knit cap over an arrow that turns back on itself."""
        p.arc(64, 82, 32, 200, 520, k.DARK, 9); p.arc(64, 82, 32, 200, 520, (150, 190, 90), 6)
        p.poly([(22, 70), (44, 64), (34, 88)], (150, 190, 90))
        p.poly([(36, 50), (40, 22), (64, 12), (88, 22), (92, 50)], CAP); p.box(32, 44, 96, 56, CUFF, r=3)

    def order_mend(p):
        """The Mend box: a cracked wall plate with a riveted patch over the crack, a hammer across it."""
        p.box(12, 52, 108, 118, (150, 140, 124), r=3); p.line([(30, 60), (44, 78), (38, 92), (56, 108)], k.DARK, 3, ink=False)
        p.box(58, 66, 100, 104, k.IRON, r=2)
        for x, y in ((64, 72), (94, 72), (64, 98), (94, 98)): p.disc(x, y, 3, k.STEEL, lit=False)
        p.bar(30, 110, 92, 26, 9, k.WOOD); p.poly([(72, 18), (102, 6), (116, 28), (86, 42)], k.IRON)

    return {"idle.labourers": idle_labourers, "order.work": order_work, "order.mend": order_mend}
