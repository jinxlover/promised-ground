"""v0.3.4 (v034-garrison, GAME_BIBLE 8.45): the two research cards of the garrison track (war.json makes gun_towers and plating, by their "icon"). Drawn from shapes like the rest
of the sheet (make_icons.py): grey iron, steel, one orange panel, bone for the band over a door. No lettering, no emblem. The three building cards (card.building.gun_tower,
.plated_bunker, .muster_hall) are rendered from the models by tools/blender/humans/build_war.py card."""


def icons(k):
    PLATE = (92, 94, 100); BOLT = (190, 194, 198)

    def gun_towers(p):
        """The gun tower: four legs, a plated ground floor with its door, the platform's slitted parapet, the sloped roof on its posts, the ring's gun barrel
        laid over the parapet, spent brass at its foot."""
        p.poly([(18, 116), (110, 116), (104, 120), (24, 120)], k.DARK, lit=False)                          # the ground
        for x in (34, 94): p.bar(x, 116, x, 26, 7, k.STEEL)                                                 # the legs
        p.box(38, 66, 90, 114, PLATE, r=1)                                                                   # the ground floor's plate
        for y in (80, 98): p.bar(38, y, 90, y, 3, k.IRON)
        p.box(58, 88, 70, 114, k.DARK, r=1); p.box(56, 82, 72, 86, k.BONE, r=0); p.box(76, 92, 82, 100, k.ORANGE, r=1)   # the door, the band over it, the orange panel
        p.box(28, 56, 100, 66, k.IRON, r=1)                                                                  # the platform
        p.box(28, 40, 100, 58, PLATE, r=1)                                                                   # the parapet
        for x in (46, 82): p.box(x - 3, 44, x + 3, 50, k.INK[:3], r=0)                                       # its slits
        p.bar(64, 38, 112, 30, 4, k.DARK); p.box(58, 34, 70, 42, k.IRON, r=1)                                # the ring's gun over the parapet
        p.poly([(22, 28), (106, 20), (108, 26), (24, 34)], k.STEEL)                                          # the sloped roof
        for x, y in ((24, 114), (30, 116), (27, 112)): p.disc(x, y, 2.2, k.YELLOW, lit=False)                 # spent brass

    def plating(p):
        """Plating: a dark plate bolted over a wall's edge, its bolt heads in rows, a slit's hood standing out."""
        p.poly([(14, 40), (100, 24), (114, 96), (28, 112)], (130, 126, 118))                                 # the wall behind
        p.poly([(22, 46), (96, 32), (108, 90), (34, 104)], PLATE)                                            # the plate
        for i in range(5):
            t = i / 4
            for (ax, ay), (bx, by) in (((28, 50), (96, 37)), ((38, 98), (104, 86))): p.disc(ax + (bx - ax) * t, ay + (by - ay) * t, 3.2, BOLT, lit=False)
        p.poly([(40, 62), (92, 52), (96, 62), (44, 72)], k.DARK); p.poly([(36, 58), (94, 46), (98, 52), (40, 64)], k.IRON)   # the slit and its hood
        p.box(84, 76, 96, 88, k.ORANGE, r=1)

    return {"gun_towers": gun_towers, "plating": plating}
