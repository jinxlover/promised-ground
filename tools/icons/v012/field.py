"""v0.3.2 (v032-field; GAME_BIBLE 8.33): the field track's icons. order.fallflag: the "Fall back here" switch on a trench line, bunker or supply depot (src/Dirtside/Play/WarPanels.Field.cs),
our flag on its leaning stake over a short trench line, a pale arrow curving back to it. item.flare: the signal flare tube (items.json item_flare) upright, its white star and a short
streak above it. The Land mines building's picture is its card (assets/ui/cards/building.land_mines.png, tools/blender/war/build_defences.py card)."""


def icons(k):
    def fallflag(p):
        p.box(8, 92, 120, 104, k.shade(k.WOOD, 0.55)[:3], r=3); p.box(8, 86, 120, 94, k.WOOD, r=2)   # the trench line, its lip
        p.bar(70, 96, 78, 14, 6, k.IRON)   # the stake, leaning
        p.poly([(78, 16), (118, 22), (114, 44), (75, 40)], k.ORANGE); p.poly([(77, 22), (116, 27), (115, 38), (76, 34)], (34, 32, 30)); p.poly([(77, 27), (115, 31), (115, 33), (76, 30)], k.BONE)
        p.arc(48, 82, 34, 190, 300, k.BONE, 6); p.poly([(58, 44), (76, 52), (60, 61)], k.BONE)   # the way back to it

    def flare(p):
        p.box(54, 64, 74, 118, k.DARK, r=3); p.box(54, 104, 74, 112, k.ORANGE, r=1); p.box(54, 70, 74, 76, k.BONE, r=1)   # the tube, its striker band and flash band
        p.line([(64, 60), (64, 30)], k.SMOKE, 5, ink=False); p.disc(64, 22, 14, k.WHITE); p.disc(64, 22, 7, k.FIRE)   # the streak and the burning star
        for a, b in (((42, 22), (50, 22)), ((78, 22), (86, 22)), ((64, 2), (64, 8)), ((48, 8), (53, 13)), ((80, 8), (75, 13))): p.line([a, b], k.WHITE, 3, ink=False)

    return {"order.fallflag": fallflag, "item.flare": flare}
