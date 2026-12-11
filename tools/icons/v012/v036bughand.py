"""v0.3.6 (track v036-bughand, D23): the bug player's idle button by the small map, idle households: three bugs from above, resting together, and the waiting clock of the
other idle buttons (rtsui.py). The bugs' own look (v021bugui.py): dark chitin, pale shell, nothing square, no orange of ours. Drawn from shapes like the rest of the sheet (make_icons.py)."""


def icons(k):
    SHELL = (206, 192, 160); CHITIN = (66, 48, 50); CHITIN_L = (104, 80, 78)

    def bug(p, x, y, s, c):
        """A small bug from above: six short legs, a body, a pale head."""
        for side in (-1, 1):
            for dy in (-6, 0, 6): p.line([(x + side * 6 * s, y + dy * s), (x + side * 15 * s, y + (dy - 4) * s)], CHITIN, 3 * s)
        p.disc(x, y, 9 * s, c); p.disc(x, y - 10 * s, 6 * s, SHELL, lit=False)

    def waiting(p):
        """A clock face at the top right: they wait for an order (as rtsui.py's)."""
        p.disc(100, 28, 18, k.WHITE); p.ring(100, 28, 18, k.DARK, 4); p.line([(100, 28), (100, 16)], k.DARK, 4, ink=False); p.line([(100, 28), (110, 32)], k.DARK, 4, ink=False)

    def idle_households(p):
        """Idle households: three bugs huddled on the ground, and the clock."""
        k._ground(p, 112)
        bug(p, 36, 80, 1.3, CHITIN); bug(p, 70, 90, 1.3, CHITIN_L); bug(p, 56, 58, 1.1, CHITIN)
        waiting(p)

    return {"idle.households": idle_households}
