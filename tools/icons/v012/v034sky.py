"""v0.3.4 (track v034-sky, B03): the research "Guns against the sky" (war.json makes "sky_guns", icon "sky_guns"), drawn in the sheet's own style (make_icons.py):
two short barrels side by side rising steeply out from under a hood of iron slats, against a pale sky with two black puffs of air bursts high up. Our iron and plate,
one orange plate on the hood; nothing of the bugs is shown. The Sky gun's and the Gun nest's own cards (card.building.sky_gun, card.building.gun_nest) are rendered
from their models (tools/blender/humans/build_war.py card)."""
import math


def icons(k):
    SKY = (196, 206, 214)

    def sky_guns(p):
        p.poly([(6, 8), (122, 8), (122, 98), (6, 98)], SKY, lit=False)                                         # the pale sky behind
        p.puff(104, 22, 9, (40, 38, 36)); p.puff(112, 52, 6, (52, 50, 48))                                    # the bursts high up
        cx, cy = 52, 100
        for i in range(7):                                                                                    # the hood: seven slats over an arch, the middle one short
            a0 = math.pi * (1 - i / 7) - 0.03; a1 = math.pi * (1 - (i + 1) / 7) + 0.03; r0, r1 = 33, 44
            pts = [(cx + r0 * math.cos(a), cy - r0 * math.sin(a) * 1.15) for a in (a0, a1)] + [(cx + r1 * math.cos(a), cy - r1 * math.sin(a) * 1.15) for a in (a1, a0)]
            if i != 3: p.poly(pts, k.IRON)
        a = math.pi * 0.78; p.box(cx + 38.5 * math.cos(a) - 6, cy - 38.5 * math.sin(a) * 1.15 - 3, cx + 38.5 * math.cos(a) + 6, cy - 38.5 * math.sin(a) * 1.15 + 3, k.ORANGE, r=1)   # the one orange plate
        for dx in (-5, 5): p.bar(52 + dx, 72, 84 + dx, 20, 6, k.STEEL)                                        # the twin barrels, rising out through the slot
        for dx in (-5, 5): p.box(80 + dx, 15, 89 + dx, 23, k.DARK, r=2)                                      # their muzzle brakes
        p.poly([(4, 96), (124, 96), (124, 122), (4, 122)], (104, 86, 66))                                     # the earth rim of the pit
        for x in range(10, 124, 22): p.box(x, 99, x + 18, 117, (122, 102, 78), r=2)                         # its baskets of earth

    return {"sky_guns": sky_guns}
