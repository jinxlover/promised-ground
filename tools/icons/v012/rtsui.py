"""v0.1.2 (rtsui W4): the idle buttons by the small map (B13 gap 31): a resting rifle squad and a resting Engineer team, each with a small clock of waiting.
Drawn from shapes like the rest of the sheet (make_icons.py)."""


def icons(k):
    def helmet(p, x, y, c):
        """A soldier's head and shoulders from the front: the shoulders, the face, a round helmet."""
        p.box(x - 16, y + 10, x + 16, y + 34, c, r=6); p.disc(x, y + 2, 9, k.BONE); p.poly([(x - 14, y + 2), (x - 11, y - 10), (x, y - 14), (x + 11, y - 10), (x + 14, y + 2)], c)

    def waiting(p):
        """A clock face at the top right: they wait for an order."""
        p.disc(100, 28, 18, k.WHITE); p.ring(100, 28, 18, k.DARK, 4); p.line([(100, 28), (100, 16)], k.DARK, 4, ink=False); p.line([(100, 28), (110, 32)], k.DARK, 4, ink=False)

    def idle_squad(p):
        """Idle squad: three riflemen standing at ease, rifles slung, and the clock."""
        k._ground(p, 112)
        for x, y in ((32, 62), (64, 56), (96, 66)): helmet(p, x, y, k.OLIVE)
        p.bar(22, 100, 44, 70, 5, k.DARK); p.bar(54, 94, 76, 64, 5, k.DARK); waiting(p)

    def idle_engineers(p):
        """Idle Engineers: two helmets beside a shovel stuck in the ground, and the clock."""
        k._ground(p, 112)
        for x, y in ((36, 60), (72, 64)): helmet(p, x, y, k.OLIVE_D)
        p.bar(104, 110, 104, 56, 5, k.WOOD); p.poly([(94, 104), (114, 104), (110, 120), (98, 120)], k.IRON); waiting(p)

    return {"idle.squad": idle_squad, "idle.engineers": idle_engineers}
