"""v0.3.2 (v032-orbit, G01): the four calls from orbit, one tile each on the call bar beside the small map (Play/CallMarks.cs: "call.<war.json calls name>").
Drawn from shapes like the rest of the sheet (make_icons.py): the ship's black iron, bone and one orange block; the orange ring is where it lands."""


def icons(k):
    BLACK = (46, 46, 50); SOOT = (30, 30, 32)

    def ring(p, x, y, rx, ry):
        """The orange ring on the ground where a call lands (a flat ellipse)."""
        p.d.ellipse([(x - rx) * k.S, (y - ry) * k.S, (x + rx) * k.S, (y + ry) * k.S], outline=k.INK, width=int(7 * k.S))
        p.d.ellipse([(x - rx) * k.S, (y - ry) * k.S, (x + rx) * k.S, (y + ry) * k.S], outline=k.shade(k.ORANGE, 1), width=int(4 * k.S))

    def streak(p, x0, y0, x1, y1):
        """The pale trail of something falling from the ship (its bearing: from the top right)."""
        p.d.line(p.p([(x0, y0), (x1, y1)]), fill=k.shade(k.WHITE, 1)[:3] + (150,), width=int(7 * k.S))
        p.d.line(p.p([(x0, y0), (x1, y1)]), fill=k.shade(k.FIRE, 1)[:3] + (200,), width=int(3 * k.S))

    def shell(p, x, y, s=1.0):
        """An orbital shell falling nose first towards the bottom left: a long iron slug, three hoops, four fins, one orange plate."""
        import math
        a = math.radians(125); dx, dy = math.cos(a), math.sin(a); nx, ny = -dy, dx; L = 46 * s; w = 9 * s
        tail = (x - dx * L / 2, y - dy * L / 2); nose = (x + dx * L / 2, y + dy * L / 2)
        p.bar(tail[0], tail[1], nose[0], nose[1], 2 * w, BLACK)
        for t in (0.25, 0.45, 0.65):
            cx, cy = tail[0] + dx * L * t, tail[1] + dy * L * t; p.bar(cx - dx * 2, cy - dy * 2, cx + dx * 2, cy + dy * 2, 2 * w + 4, k.IRON)
        cx, cy = tail[0] + dx * L * 0.82, tail[1] + dy * L * 0.82; p.bar(cx - dx * 4, cy - dy * 4, cx + dx * 4, cy + dy * 4, 2 * w - 2, k.ORANGE)
        for side in (-1, 1): p.poly([(tail[0] + nx * w * side, tail[1] + ny * w * side), (tail[0] + nx * (w + 9) * side - dx * 6, tail[1] + ny * (w + 9) * side - dy * 6), (tail[0] + dx * 10 + nx * w * side, tail[1] + dy * 10 + ny * w * side)], SOOT)

    def orbital(p):
        """Orbital shelling: a shell from orbit coming down inside the orange ring, its streak behind it."""
        ring(p, 60, 102, 50, 16); streak(p, 122, 4, 74, 66); shell(p, 66, 70, 1.0)
        for x, y in ((34, 104), (84, 98), (58, 110)): p.disc(x, y, 3, SOOT, lit=False)

    def craft(p, x, y, s):
        """A bombing craft seen from above: a blunt eight-sided hull, short swept fins, the engine pod on its back, an orange block on its tail."""
        hw, hl = 8 * s, 20 * s
        p.poly([(x - hw * 0.6, y - hl), (x + hw * 0.6, y - hl), (x + hw, y - hl * 0.55), (x + hw, y + hl * 0.7), (x + hw * 0.5, y + hl), (x - hw * 0.5, y + hl), (x - hw, y + hl * 0.7), (x - hw, y - hl * 0.55)], BLACK)
        for side in (-1, 1): p.poly([(x + side * hw, y - hl * 0.1), (x + side * (hw + 13 * s), y + hl * 0.55), (x + side * (hw + 13 * s), y + hl * 0.8), (x + side * hw, y + hl * 0.55)], SOOT)
        p.box(x - 3.5 * s, y - hl * 0.25, x + 3.5 * s, y + hl * 0.55, k.IRON, r=3 * s); p.box(x - 3 * s, y + hl * 0.78, x + 3 * s, y + hl * 0.98, k.ORANGE, r=1)

    def bombing(p):
        """Bombing run: three craft in a vee going up the tile along a dashed line."""
        for i in range(6): y = 118 - i * 19; p.line([(64, y), (64, y - 9)], k.ORANGE, 4)
        craft(p, 64, 38, 1.15); craft(p, 32, 70, 0.95); craft(p, 96, 70, 0.95)

    def crate(p, x0, y0, x1, y1):
        """The ammunition drop: the ammo crate's bays in a ribbed black iron cradle on a thick cast base, an orange block on top."""
        p.box(x0 - 4, y1 - 10, x1 + 4, y1 + 4, SOOT, r=3)
        p.box(x0, y0, x1, y1 - 8, BLACK, r=3)
        w = (x1 - x0 - 16) / 3
        for i, c in enumerate((k.BRASS, k.SHELL, k.IRON)):
            bx = x0 + 6 + i * (w + 2); p.box(bx, y0 + 6, bx + w, y0 + 20, c, r=1)
        for x in (x0 + 4, (x0 + x1) / 2 - 3, x1 - 10): p.box(x, y0 - 2, x + 6, y1 - 6, k.IRON, r=1)
        p.box((x0 + x1) / 2 - 10, y0 - 10, (x0 + x1) / 2 + 10, y0 - 1, k.ORANGE, r=2)

    def rack(p, x0, y0, x1, y1):
        """The weapon drop: a squat eight-sided iron rack on the same base, guns and tubes strapped upright round its post, an orange block on top."""
        mx = (x0 + x1) / 2
        p.box(x0 - 4, y1 - 10, x1 + 4, y1 + 4, SOOT, r=3)
        p.bar(mx, y1 - 8, mx, y0 - 4, 8, k.IRON)
        for i, x in enumerate((x0 + 6, x0 + 18, mx + 6, x1 - 6)):
            if i % 2 == 0: p.bar(x, y1 - 12, x, y0 + 4, 6, BLACK); p.box(x - 5, y0 + 18, x + 5, y0 + 30, k.STEEL_BLUE, r=1)
            else: p.bar(x, y1 - 12, x, y0 + 2, 9, k.OLIVE)
        for y in (y0 + 12, y1 - 18): p.box(x0, y, x1, y + 5, k.IRON, r=1)
        p.box(mx - 9, y0 - 12, mx + 9, y0 - 4, k.ORANGE, r=2)

    def ammo_drop(p):
        """Ammunition drop: the drop crate coming down on its streak."""
        ring(p, 60, 112, 40, 9); streak(p, 124, 0, 86, 46); crate(p, 30, 54, 94, 100)

    def weapon_drop(p):
        """Weapon drop: the weapon rack coming down on its streak."""
        ring(p, 60, 114, 40, 9); streak(p, 124, 0, 88, 40); rack(p, 34, 40, 88, 104)

    return {"call.orbital": orbital, "call.bombing": bombing, "call.ammo_drop": ammo_drop, "call.weapon_drop": weapon_drop}
