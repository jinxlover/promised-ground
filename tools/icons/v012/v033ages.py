"""v0.3.3 (v033-ages, H02): the colony's ages, one icon each: the research cards of the three steps (war.json makes age_2, age_3, age_4, by their "icon") and the top bar's
age cell ("age_1".."age_4"). Drawn from shapes like the rest of the sheet (make_icons.py): the ship's black iron, bone, one orange block, amber light in narrow ports.
No digits: the age is the count of pieces standing on the burnt ground. Age 1 the ship alone; 2 the ship and the Quarters beside it; 3 and the Foundry stack's two stacks;
4 and the Mast with its white cloth."""


def icons(k):
    BLACK = (46, 46, 50); SOOT = (30, 30, 32); AMBER = (236, 176, 70); ASH = (78, 74, 72)

    def ground(p, x0, x1, y):
        """The burnt ring they stand on: a flat dark ellipse."""
        p.d.ellipse([x0 * k.S, (y - 7) * k.S, x1 * k.S, (y + 7) * k.S], fill=k.shade(ASH, 1), outline=k.INK, width=int(4 * k.S))

    def hull(p, x0, y0, x1, y1, ports=True, ring=True):
        """A length of the ship's eight-sided hull seen from the side: black riveted plate, chamfered top, a row of small lit ports, the white lining at its cut end."""
        c = (y1 - y0) * 0.32; p.poly([(x0, y1), (x0, y0 + c), (x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1)], BLACK)
        for i in range(1, 4): x = x0 + (x1 - x0) * i / 4; p.d.line(p.p([(x, y0 + 2), (x, y1 - 2)]), fill=k.shade(k.IRON, 0.8), width=int(1.5 * k.S))
        if ports:
            n = max(2, int((x1 - x0) / 9))
            for i in range(n):
                x = x0 + 5 + i * (x1 - x0 - 10) / max(1, n - 1); y = y0 + (y1 - y0) * 0.45
                p.d.rectangle([(x - 1.6) * k.S, (y - 1.6) * k.S, (x + 1.6) * k.S, (y + 1.6) * k.S], fill=k.shade(AMBER if i % 2 == 0 else SOOT, 1))
        if ring: p.box(x1 - 4, y0 + c * 0.5, x1 + 1, y1 - 1, k.BONE, r=1)

    def ship(p, x0, y0, x1, y1):
        """The ship: the long hull lying on its plates, a lit arch at its front, the hoist's orange block, its short mast."""
        hull(p, x0, y0, x1, y1, ports=True, ring=False); h = y1 - y0
        p.box(x1 - 9, y0 + h * 0.35, x1 - 3, y1 - 1, AMBER, r=2)                                          # the lit arch at its front
        p.bar(x0 + (x1 - x0) * 0.3, y0 + 1, x0 + (x1 - x0) * 0.3, y0 - h * 0.65, 3, k.IRON)              # its mast
        p.box(x1 - 16, y0 - 6, x1 - 11, y0 + 1, k.ORANGE, r=1)                                            # the hoist's orange block
        for x in (x0 + 4, x1 - 6): p.poly([(x - 5, y1 + 3), (x + 5, y1 + 3), (x + 2, y1 - 4), (x - 2, y1 - 4)], k.BONE, lit=False)   # the plates let down

    def bells(p, x0, x1, y, n):
        for i in range(n): x = x0 + i * (x1 - x0) / max(1, n - 1); p.poly([(x - 3, y + 3), (x + 3, y + 3), (x + 1.6, y - 1), (x - 1.6, y - 1)], SOOT, lit=False)

    def quarters(p, x0, y0, x1, y1):
        """The Quarters: a hull section on its bells, its cut end white, ports lit."""
        bells(p, x0 + 4, x1 - 4, y1, 2); hull(p, x0, y0, x1, y1 - 2, ports=True, ring=True)

    def foundry(p, x0, y0, x1, y1):
        """The Foundry stack: a squat deck, two stacks in a rank smoking, one orange panel."""
        mid = (x0 + x1) / 2; top = y0 + (y1 - y0) * 0.55
        for x in (mid - 5, mid + 5): p.bar(x, top, x, y0, 5, BLACK); p.puff(x + 2, y0 - 4, 4.5)
        bells(p, x0 + 3, x1 - 3, y1, 3); p.box(x0, top, x1, y1 - 2, BLACK, r=2); p.box(x1 - 8, y1 - 9, x1 - 4, y1 - 5, k.ORANGE, r=1)
        for i in range(3): x = x0 + 4 + i * 4; p.d.rectangle([(x - 0.8) * k.S, (y1 - 9) * k.S, (x + 0.8) * k.S, (y1 - 5) * k.S], fill=k.shade(AMBER, 1))

    def mast(p, x, y0, y1, w):
        """The Mast: a lattice mast on its deck, the white cloth with its orange band, the beacon."""
        p.box(x - w, y1 - 8, x + w, y1 - 1, BLACK, r=2)
        for s in (-1, 1): p.line([(x + s * w * 0.5, y1 - 8), (x + s * 1.2, y0 + 2)], k.IRON, 2)
        for i in range(5): y = y1 - 8 - (y1 - 8 - y0) * (i + 1) / 6; hw = w * 0.5 * (1 - (i + 1) / 6) + 1.2; p.line([(x - hw, y), (x + hw, y)], k.IRON, 1.2, ink=False)
        p.box(x + 2, y0 + 6, x + 8, y0 + 9, k.ORANGE, r=0); p.box(x + 2, y0 + 9, x + 8, y0 + 26, k.BONE, r=0)   # the cloth
        p.disc(x, y0, 2.5, AMBER, lit=False)                                                                  # the beacon

    def age(n):
        def draw(p):
            ground(p, 6, 122, 110)
            if n == 1: ship(p, 14, 70, 114, 104); return
            if n == 2: ship(p, 8, 76, 72, 104); quarters(p, 74, 72, 122, 106); return
            if n == 3: foundry(p, 10, 34, 50, 84); ship(p, 6, 82, 64, 106); quarters(p, 66, 78, 122, 106); return
            foundry(p, 6, 36, 42, 82); mast(p, 104, 10, 80, 10); ship(p, 6, 84, 62, 108); quarters(p, 64, 82, 120, 108)
        draw.__doc__ = f"Age {n}: {['the ship alone', 'the ship and the Quarters', 'the ship, the Quarters and the Foundry stack', 'the ship, the Quarters, the Foundry stack and the Mast'][n - 1]} on burnt ground."
        return draw

    return {f"age_{n}": age(n) for n in (1, 2, 3, 4)}
