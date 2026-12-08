"""v0.1.2 (crates W2): the squad panel's Get crate and the ammo crate's three switches (laser cartridges, shells, rockets). Drawn from shapes like the rest of the sheet
(make_icons.py). Unload shares the transport's order.unload (one key, two meanings), drawn in make_icons.py already."""


def icons(k):
    def crate(p, x0, y0, x1, y1):
        """A wooden ammo crate seen from the front: planks, an iron band at each end, a rope handle at each top corner."""
        for x in (x0 + 6, x1 - 6): p.ring(x, y0 - 4, 6, k.BONE, 3)
        p.box(x0, y0, x1, y1, k.WOOD, r=3)
        for y in (y0 + (y1 - y0) * 0.36, y0 + (y1 - y0) * 0.68): p.line([(x0 + 4, y), (x1 - 4, y)], k.shade(k.WOOD, 0.62)[:3], 2, ink=False)
        for x in (x0 + 10, x1 - 16): p.box(x, y0 - 2, x + 6, y1 + 2, k.IRON, r=1)

    def getcrate(p):
        """Get crate: a crate just off the ground, an arrow up."""
        p.poly([(8, 110), (120, 110), (120, 120), (8, 120)], (110, 86, 64), lit=False)
        p.d.ellipse([30 * k.S, 102 * k.S, 98 * k.S, 112 * k.S], fill=(40, 34, 28, 140))
        crate(p, 22, 56, 106, 96)
        k._arrow(p, 64, 46, 64, 6, k.YELLOW, 12, 22)

    def switch(good):
        """A crate's switch: the good itself, standing in the front plank of an open crate."""
        def draw(p):
            k.GOODS[good](p); p.box(10, 92, 118, 122, k.WOOD, r=3); p.box(24, 90, 30, 124, k.IRON, r=1); p.box(98, 90, 104, 124, k.IRON, r=1)
        draw.__doc__ = f"The crate takes {good}: {good} in an open crate."
        return draw

    return {"order.getcrate": getcrate, "crate.takes.ammo": switch("cartridges"), "crate.takes.shells": switch("shells"), "crate.takes.rockets": switch("rockets")}
