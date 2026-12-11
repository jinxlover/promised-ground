"""v0.3.5 (track v035-raid, C17): the squad panel's Take alive (order.take_alive), drawn from shapes in the sheet's own style (make_icons.py): two iron poles with rope at their
grips, a sacking sling sagging between them, a coarse rope net under it, and a pale curled young lying in it, its dark head tucked in; one orange strip on a pole (ours).
The cradle's own card (card.building.cradle) is rendered from its model (tools/blender/war/build_crate.py card-cradle)."""
import math


def icons(k):
    SACK = (150, 128, 96); SACK_D = (104, 88, 64); ROPE = (176, 150, 104); PALE = (226, 216, 192); HEAD = (120, 84, 40)

    def take_alive(p):
        p.poly([(6, 112), (122, 112), (122, 122), (6, 122)], (110, 86, 64), lit=False)                                     # the ground
        p.d.ellipse([22 * k.S, 104 * k.S, 106 * k.S, 116 * k.S], fill=(40, 34, 28, 140))                                   # its shadow
        # the sling: a deep belly between the poles
        top, low = 50, 92; pts = [(20 + 88 * i / 16, top + (low - top) * math.sin(math.pi * i / 16) ** 0.8) for i in range(17)]
        p.poly([(20, top)] + pts + [(108, top)], SACK)
        for i in range(1, 5): x = 20 + 88 * i / 5; p.line([(x, top + 2), (x, top + (low - top) * math.sin(math.pi * i / 5) ** 0.8 - 2)], SACK_D, 2, ink=False)   # the net's cords
        for f in (0.35, 0.7):
            p.line([(20 + 88 * i / 16, top + (low - top) * f * math.sin(math.pi * i / 16) ** 0.8) for i in range(1, 16)], SACK_D, 2, ink=False)
        # the young, curled in it, pale and ringed, its dark head tucked in
        cx, cy, r = 62, 72, 17; arc = [(cx + r * math.cos(math.radians(a)), cy + r * 0.75 * math.sin(math.radians(a))) for a in range(215, -75, -10)]
        p.line(arc, PALE, 13); p.line(arc, PALE, 9, ink=False)
        for a in range(200, -60, -30):                                                                                   # its rings: short creases across the body
            c, s_ = math.cos(math.radians(a)), math.sin(math.radians(a)); x, y = cx + r * c, cy + r * 0.75 * s_
            p.line([(x - c * 4.5, y - s_ * 3.4), (x + c * 4.5, y + s_ * 3.4)], k.shade(PALE, 0.7)[:3], 2, ink=False)
        hx, hy = arc[-1]; p.disc(hx + 1, hy + 3, 6, HEAD)
        # the two poles, rope at the grips, one orange strip
        for y in (top - 2, top + 6):
            p.bar(6, y, 122, y, 5, k.STEEL)
            for x0, x1 in ((8, 22), (106, 120)): p.bar(x0, y, x1, y, 7, ROPE)
        p.bar(76, top - 2, 84, top - 2, 7, k.ORANGE)
        for x in (12, 116): p.line([(x, top + 8), (x + (-4 if x < 64 else 4), 110)], k.IRON, 3)                      # its short legs

    return {"order.take_alive": take_alive}
