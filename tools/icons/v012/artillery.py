"""v0.1.2 (artillery W2): the gun pit's Pack up and Set up buttons and the vehicles' Tow button. Drawn from shapes like the rest of the sheet (make_icons.py)."""
import math


def icons(k):
    def _field_gun(p, x, y, c=None, lowered=False):
        """Our field gun from the side, wheels on the ground at y: barrel, shield, one big wheel, the trail behind."""
        c = c or k.OLIVE
        if lowered:  # packed for the road: barrel down and forward, trail closed
            p.bar(x - 6, y - 26, x + 46, y - 22, 9, k.IRON); p.box(x + 40, y - 30, x + 50, y - 18, k.DARK, r=2)
        else:        # laid: barrel up
            p.bar(x - 4, y - 26, x + 40, y - 56, 9, k.IRON); p.box(x + 34, y - 62, x + 46, y - 52, k.DARK, r=2)
        p.poly([(x - 16, y - 40), (x + 8, y - 44), (x + 10, y - 14), (x - 14, y - 10)], c)       # the shield
        p.bar(x - 6, y - 10, x - 48, y + 2, 7, k.OLIVE_D)                                          # the trail
        p.wheel(x, y - 12, 14)

    def _ground(p, y=112):
        p.poly([(6, y), (122, y), (122, y + 10), (6, y + 10)], (110, 86, 64), lit=False)

    def _arrow(p, x0, y0, x1, y1, c, w=10, head=18):
        a = math.atan2(y1 - y0, x1 - x0); bx, by = x1 - math.cos(a) * head, y1 - math.sin(a) * head
        p.bar(x0, y0, bx, by, w, c); n = (-math.sin(a), math.cos(a))
        p.poly([(x1, y1), (bx + n[0] * head * 0.7, by + n[1] * head * 0.7), (bx - n[0] * head * 0.7, by - n[1] * head * 0.7)], c)

    def packup(p):
        """The gun lifted out of its dug pit, barrel lowered for the road, an arrow up out of the pit."""
        p.poly([(10, 104), (118, 104), (108, 120), (20, 120)], (84, 64, 46), lit=False)            # the pit left behind
        for x in (14, 30, 98, 114): p.box(x - 7, 96, x + 7, 106, k.BONE, r=3)                    # its sandbags
        _field_gun(p, 70, 84, lowered=True)
        _arrow(p, 26, 82, 26, 26, k.ORANGE)

    def setup(p):
        """The gun laid, barrel up, its trail spade dug in, an arrow down into the ground."""
        _ground(p); _field_gun(p, 74, 112)
        p.poly([(18, 112), (30, 112), (26, 122), (20, 122)], k.STEEL)                            # the spade in the earth
        _arrow(p, 23, 22, 23, 84, k.ORANGE)

    def tow(p):
        """A vehicle pulling the packed gun on a short bar: the hitch between them."""
        _ground(p)
        p.box(56, 60, 118, 96, k.OLIVE, r=4); p.box(92, 42, 118, 64, k.OLIVE_D, r=3); p.box(98, 46, 114, 58, k.BLUE, r=2)   # the vehicle, cab in front
        p.wheel(70, 100, 11); p.wheel(104, 100, 11)
        p.bar(50, 92, 58, 90, 5, k.DARK); p.disc(52, 92, 5, k.ORANGE)                            # the hitch
        p.bar(46, 94, 20, 96, 6, k.OLIVE_D)                                                       # the gun's trail on it
        p.bar(10, 78, 40, 82, 7, k.IRON); p.poly([(14, 70), (30, 68), (32, 92), (14, 94)], k.OLIVE); p.wheel(22, 100, 11)   # the gun, barrel back

    return {"order.packup": packup, "order.setup": setup, "order.tow": tow}
