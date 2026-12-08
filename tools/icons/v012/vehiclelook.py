"""v0.1.2 (vehiclelook): the howitzer tank's research icon, redrawn from its model (tools/blender/build_howitzer_tank.py): the low tracked hull under its skirts, the square
turret open at the back with a man in it, the pit's howitzer raised with its ringed barrel and muzzle brake, the orange plate on the front. Its card (recipe.gun_tank) is rendered
from the model itself (tools/blender/cards/v012_vehiclelook.py)."""


def icons(k):
    def howitzer_tank(p):
        """Side on, nose to the right."""
        p.tracks(8, 112, 98, 20)                                                                                   # the tracks and road wheels
        p.poly([(6, 92), (10, 74), (96, 74), (120, 88), (114, 98), (10, 98)], k.OLIVE_D)                         # the hull, its sloped nose
        p.box(14, 78, 104, 92, k.OLIVE, r=2)                                                                       # the skirts
        p.poly([(110, 80), (118, 86), (114, 92), (106, 88)], k.ORANGE)                                             # the orange plate on the front
        p.bar(70, 52, 124, 22, 7, k.IRON); p.box(114, 16, 126, 30, k.DARK, r=1)                                    # the barrel raised, its brake
        p.box(74, 46, 86, 60, k.IRON, r=2)                                                                         # the mantlet
        p.poly([(32, 74), (34, 54), (60, 50), (84, 50), (90, 74)], k.OLIVE)                                       # the turret: front plate high, sides stepping down
        p.box(36, 54, 48, 74, k.DARK, r=1)                                                                         # its open back
        p.disc(44, 44, 7, k.BONE); p.box(38, 50, 50, 62, k.OLIVE_D, r=2)                                           # a loader standing in it
        for x in (14, 20): p.box(x - 3, 64, x + 3, 74, k.BONE, r=1)                                                # shells in the deck rack

    return {"howitzer_tank": howitzer_tank}
