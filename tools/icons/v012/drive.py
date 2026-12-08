"""v0.1.2 (drive W3): the vehicles' Reverse and Face buttons. Drawn from shapes like the rest of the sheet (make_icons.py). Unload shares order.unload,
drawn in make_icons.py already (one key, two meanings)."""
import math


def icons(k):
    def transport(p, x0, y):
        """The CX-12 seen from the side, nose to the right: the cab, the covered bed, three wheels."""
        p.box(x0 + 4, y - 30, x0 + 58, y, k.OLIVE_D, r=3); p.box(x0 + 58, y - 24, x0 + 82, y, k.OLIVE, r=3); p.box(x0 + 64, y - 20, x0 + 78, y - 12, k.BLUE, r=1)
        for x in (x0 + 16, x0 + 36, x0 + 70): p.wheel(x, y + 4, 9)

    def reverse(p):
        """Reverse: the transport with its nose to the right, a yellow arrow going back the way it came."""
        k._ground(p, 112); transport(p, 34, 98); k._arrow(p, 56, 40, 6, 40, k.YELLOW, 12, 22)

    def face(p):
        """Face: a hull from above, a yellow arrow swinging round its nose towards a red mark."""
        p.box(30, 54, 74, 112, k.OLIVE_D, r=6); p.box(38, 70, 66, 96, k.OLIVE, r=10); p.bar(52, 72, 52, 40, 7, k.IRON)
        pts = [(52 + 34 * math.cos(math.radians(a)), 84 - 34 * math.sin(math.radians(a))) for a in range(160, 40, -12)]
        p.line(pts[:-1], k.YELLOW, 6); (ax, ay), (bx, by) = pts[-3], pts[-1]; k._arrow(p, ax, ay, bx + (bx - ax) * 0.6, by + (by - ay) * 0.6, k.YELLOW, 6, 16)
        p.ring(104, 30, 12, k.RED, 4); p.disc(104, 30, 4, k.RED, lit=False)

    return {"order.reverse": reverse, "order.face": face}
