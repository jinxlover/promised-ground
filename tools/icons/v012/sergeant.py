"""v0.1.2 (sergeant W5): the soldiers' kit on the icon sheet, one picture an item of data/battle/items.json ("item." and its code name without "item_"), drawn as the models
(tools/blender/items/build_items.py) look: the kit panel and the squad totals strip show them (src/Dirtside/Play/KitPanel.cs, CommandPanel.cs). A laser cartridge's band is the colour of
the bolts its weapon fires (rifles and the pistol blue, the machine gun red, the marksman and the short gun green)."""


def icons(k):
    BLUE, RED, GREEN = k.LASER_BLUE, k.RED, k.GREEN

    def cell(band, long=1.0, thick=1.0):
        """A laser cartridge lying across the picture: a dark ribbed cell, the coloured contact band, a brass tip."""
        def draw(p):
            h = 22 * thick; x0, x1 = 64 - 44 * long, 64 + 30 * long; y0, y1 = 64 - h, 64 + h
            p.box(x0, y0, x1, y1, k.DARK, r=8)
            for i in range(3): x = x0 + (x1 - x0) * (i + 1) / 4; p.line([(x, y0 + 4), (x, y1 - 4)], k.IRON, 3, ink=False)
            p.box(x1, y0 + 3, x1 + 12, y1 - 3, band, r=3); p.box(x1 + 12, 64 - h * 0.45, x1 + 20, 64 + h * 0.45, k.BRASS, r=2)
        return draw

    def drum(p):
        """The machine gun's drum cell, seen a little from above, a red ring round it and a carry loop."""
        p.d.ellipse([20 * k.S, 52 * k.S, 108 * k.S, 112 * k.S], fill=k.shade(k.DARK, 0.8), outline=k.INK, width=k.OUTLINE)
        p.box(20, 52, 108, 84, k.DARK, r=2); p.d.ellipse([20 * k.S, 30 * k.S, 108 * k.S, 74 * k.S], fill=k.shade(k.DARK, 1.15), outline=k.INK, width=k.OUTLINE)
        p.box(20, 74, 108, 84, RED, r=1); p.disc(64, 52, 9, k.BRASS); p.arc(64, 46, 22, 200, 340, k.IRON, 5)

    def short(p):
        p.box(28, 40, 100, 100, k.DARK, r=6); p.box(28, 34, 100, 44, GREEN, r=3)
        for x in (44, 64, 84): p.disc(x, 30, 6, k.BRASS)

    def fuel(p):
        p.box(16, 46, 96, 90, k.STEEL, r=18); p.box(96, 56, 110, 80, k.STEEL, r=3); p.disc(116, 68, 7, k.BRASS)
        for x in (36, 74): p.box(x, 42, x + 7, 94, k.WOOD, r=1)

    def rocket(p):
        p.bar(14, 92, 100, 36, 16, k.IRON); p.poly([(100, 36), (116, 22), (110, 44)], k.ORANGE)
        p.poly([(14, 92), (6, 84), (18, 82)], k.IRON); p.poly([(14, 92), (22, 104), (24, 92)], k.IRON)

    def grenade(p):
        p.disc(60, 72, 32, k.IRON); p.line([(34, 72), (86, 72)], k.shade(k.IRON, 0.6)[:3], 2, ink=False)
        for y in (58, 86): p.line([(32, y), (88, y)], k.shade(k.IRON, 0.7)[:3], 2, ink=False)
        p.box(28, 66, 92, 76, k.ORANGE, r=2); p.box(54, 30, 66, 42, k.STEEL, r=2); p.bar(66, 36, 90, 80, 7, k.STEEL); p.ring(48, 32, 9, k.STEEL, 4)

    def smoke(p):
        p.box(38, 26, 90, 110, k.TIN, r=6); p.box(38, 54, 90, 76, k.BONE, r=1); p.box(42, 16, 86, 28, k.BONE, r=4); p.box(58, 8, 70, 18, k.STEEL, r=2)

    def charge(p):
        p.box(14, 44, 114, 102, (150, 128, 92), r=8)
        for x in (36, 80): p.box(x, 40, x + 12, 106, k.WOOD, r=2)
        p.box(54, 28, 82, 46, k.ORANGE, r=3); p.line([(82, 36), (110, 22)], k.IRON, 3)

    def med(p):
        p.box(16, 40, 112, 104, (150, 128, 92), r=10); p.box(16, 40, 112, 66, k.shade((150, 128, 92), 0.85)[:3], r=8); p.box(56, 44, 72, 100, k.BONE, r=2)

    def shovel(p):
        p.bar(14, 100, 92, 40, 9, k.WOOD); p.poly([(70, 30), (104, 18), (116, 48), (86, 60)], k.STEEL); p.box(6, 94, 28, 112, k.WOOD, r=4)

    def tools(p):
        p.box(18, 46, 104, 92, (150, 128, 92), r=20)
        for x in (40, 80): p.box(x, 44, x + 8, 94, k.WOOD, r=2)
        p.box(100, 52, 120, 86, k.IRON, r=2); p.bar(86, 69, 102, 69, 6, k.WOOD); p.bar(4, 60, 22, 60, 8, k.STEEL); p.ring(8, 60, 8, k.STEEL, 4)

    return {"item.cartridges_rifle": cell(BLUE), "item.cartridges_gun": drum, "item.cartridges_marksman": cell(GREEN, 1.25, 0.7), "item.cartridges_short": short,
            "item.cartridges_pistol": cell(BLUE, 0.7, 0.8), "item.fuel_tank": fuel, "item.rocket": rocket, "item.grenade": grenade, "item.smoke_tin": smoke, "item.charge": charge,
            "item.med_kit": med, "item.shovel": shovel, "item.tools": tools}
