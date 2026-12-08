"""v0.1.2 (ui-build W4): the build menu's Copy, Undo and Save layout, Same building, the make tile's loop mark (repeat), Improve, and the idle building count.
Drawn from shapes like the rest of the sheet (make_icons.py)."""
import math


def icons(k):
    def hut(p, x0, y0, w, h, c, roof):
        """A small building seen a little from the side: walls and a pitched roof."""
        p.box(x0, y0 + h * 0.35, x0 + w, y0 + h, c, r=2); p.poly([(x0 - 4, y0 + h * 0.38), (x0 + w / 2, y0), (x0 + w + 4, y0 + h * 0.38)], roof)

    def copy(p):
        """Copy: two plans of the same small yard, one over the other, the front one lit."""
        p.box(14, 14, 82, 82, k.BONE, r=6); p.box(42, 42, 112, 112, k.WHITE, r=6)
        for x, y in ((52, 54), (80, 54), (52, 82)): p.box(x, y, x + 20, y + 18, k.ORANGE, r=2)
        p.line([(52, 104), (104, 104)], k.OLIVE, 4)

    def undo(p):
        """Undo: an arrow turning back on itself over a ghost outline of a building."""
        p.d.rounded_rectangle([40 * k.S, 58 * k.S, 104 * k.S, 110 * k.S], radius=4 * k.S, outline=k.shade(k.BLUE, 1), width=4 * k.S)
        pts = [(72 + 36 * math.cos(math.radians(a)), 52 - 30 * math.sin(math.radians(a))) for a in range(0, 200, 12)]
        p.line(pts, k.YELLOW, 9); (ax, ay), (bx, by) = pts[-2], pts[-1]; k._arrow(p, ax, ay, bx + (bx - ax) * 1.2, by + (by - ay) * 1.2 + 8, k.YELLOW, 9, 22)

    def layout(p):
        """Save layout: a folded plan sheet with three buildings on it, a pin through its corner."""
        p.poly([(14, 24), (64, 14), (114, 24), (114, 110), (64, 100), (14, 110)], k.BONE); p.line([(64, 16), (64, 100)], k.SMOKE, 3)
        for x, y in ((26, 40), (74, 34), (36, 70)): p.box(x, y, x + 22, y + 18, k.ORANGE, r=2)
        p.line([(80, 74), (104, 90)], k.OLIVE, 4); p.disc(104, 24, 9, k.RED)

    def pipette(p):
        """Same building: a building with a bright copy lifting off it."""
        k._ground(p, 106); hut(p, 18, 58, 50, 48, k.RUST, k.DARK)
        p.d.rounded_rectangle([62 * k.S, 22 * k.S, 112 * k.S, 70 * k.S], radius=3 * k.S, outline=k.shade((150, 230, 150), 1), width=4 * k.S)
        k._arrow(p, 56, 62, 82, 40, (150, 230, 150), 7, 16)

    def repeat(p):
        """Repeat: a closed loop of two arrows chasing each other."""
        p.arc(64, 64, 40, 200, 340, k.ORANGE, 12); p.arc(64, 64, 40, 20, 160, k.ORANGE, 12)
        p.poly([(100, 44), (118, 66), (90, 70)], k.ORANGE); p.poly([(28, 84), (10, 62), (38, 58)], k.ORANGE)

    def improve(p):
        """Improve: a small home and, behind it, a taller one rising on the same ground, a yellow arrow up."""
        k._ground(p, 110); hut(p, 60, 26, 52, 84, k.IRON, k.DARK); hut(p, 14, 66, 42, 44, k.RUST, k.DARK)
        k._arrow(p, 36, 58, 36, 14, k.YELLOW, 9, 18)

    def idle_building(p):
        """Idle building: a works with a cold chimney and a pale question in its smoke's place."""
        k._ground(p, 110); p.box(18, 60, 92, 110, k.IRON, r=3); p.box(70, 22, 86, 60, k.DARK, r=2); p.box(30, 76, 48, 110, k.DARK, r=1)
        p.ring(104, 34, 14, k.YELLOW, 5); p.disc(104, 34, 4, k.YELLOW, lit=False)

    return {"order.copy": copy, "order.undo": undo, "order.layout": layout, "order.pipette": pipette, "order.repeat": repeat, "order.improve": improve, "order.idle_building": idle_building}
