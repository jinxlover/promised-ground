"""v0.3.5 (v035-orders, GAME_BIBLE 8.51): the Plug call's tile on the call bar ("call.plug", Play/CallMarks.cs) and the Crew it again button ("order.recrew", a silent Sky gun's or Gun
nest's panel). Drawn from shapes like the rest of the sheet (make_icons.py): the ship's black iron, steel, one orange band or plate; no lettering, no emblem. Fire here (Ctrl+right-click)
has no button and so no icon."""
import math


def icons(k):
    BLACK = (46, 46, 50); SOOT = (30, 30, 32); EARTH = (112, 92, 70); EARTH_D = (84, 68, 52); SACK = (150, 136, 104)

    def ring(p, x, y, rx, ry):
        """The orange ring on the ground where a call lands (as the other calls' tiles)."""
        p.d.ellipse([(x - rx) * k.S, (y - ry) * k.S, (x + rx) * k.S, (y + ry) * k.S], outline=k.INK, width=int(7 * k.S))
        p.d.ellipse([(x - rx) * k.S, (y - ry) * k.S, (x + rx) * k.S, (y + ry) * k.S], outline=k.shade(k.ORANGE, 1), width=int(4 * k.S))

    def plug(p):
        """Plug: the bore charge driven nose first into a slumped mound inside the orange ring, cracks running out from it, its pale streak behind."""
        ring(p, 62, 104, 52, 15)
        p.poly([(18, 106), (38, 86), (62, 80), (88, 86), (108, 106), (62, 112)], EARTH)                       # the mound, slumping in
        p.poly([(44, 98), (62, 90), (80, 98), (62, 104)], EARTH_D, lit=False)                                  # the hole it fell into
        for pts in (((62, 98), (40, 104), (30, 101)), ((64, 98), (84, 105), (96, 101)), ((62, 100), (60, 109))): p.line(list(pts), SOOT, 2)   # cracks
        p.d.line(p.p([(124, 0), (96, 42)]), fill=k.shade(k.WHITE, 1)[:3] + (150,), width=int(7 * k.S))   # the streak
        p.d.line(p.p([(124, 0), (96, 42)]), fill=k.shade(k.FIRE, 1)[:3] + (200,), width=int(3 * k.S))
        a = math.radians(124); dx, dy = math.cos(a), math.sin(a); nx, ny = -dy, dx; L = 60; w = 7
        tail = (80 - dx * L / 2, 66 - dy * L / 2); nose = (80 + dx * L / 2, 66 + dy * L / 2)
        def at(t, s=0.0): return (tail[0] + dx * L * t + nx * s, tail[1] + dy * L * t + ny * s)
        p.poly([at(0, w), at(0.7, w), at(0.7, -w), at(0, -w)], BLACK)                                         # the body
        p.poly([at(0.7, w + 1), at(0.76, w + 1), at(0.76, -w - 1), at(0.7, -w - 1)], k.STEEL)                  # the collar
        p.poly([at(0.76, w - 1), at(1.0, 0), at(0.76, -w + 1)], k.STEEL)                                      # the hardened point
        for t in (0.82, 0.89): p.line([at(t, w * (1 - (t - 0.76) / 0.24) - 1), at(t + 0.04, -w * (1 - (t - 0.72) / 0.24) + 1)], k.IRON, 1.5, ink=False)   # its flutes
        p.poly([at(0.44, w + 0.5), at(0.56, w + 0.5), at(0.56, -w - 0.5), at(0.44, -w - 0.5)], k.ORANGE)       # the orange band
        for t in (0.18, 0.62): p.poly([at(t, w + 1.5), at(t + 0.04, w + 1.5), at(t + 0.04, -w - 1.5), at(t, -w - 1.5)], k.IRON)   # hoops
        for side in (-1, 1): p.poly([at(0, w * side), at(-0.02, (w + 9) * side), at(0.16, w * side)], SOOT)   # fins

    def recrew(p):
        """Crew it again: a helmeted man running from the left toward a silent gun behind its ring of sacks, an orange arrow between them."""
        p.poly([(56, 112), (124, 112), (120, 118), (60, 118)], k.DARK, lit=False)                              # the ground
        for i, x in enumerate((62, 78, 94, 110)): p.box(x - 8, 88 - (i % 2) * 2, x + 8, 108, SACK, r=4)        # the sacks
        p.bar(86, 104, 86, 72, 5, k.IRON)                                                                      # the post
        p.bar(70, 70, 118, 58, 6, BLACK); p.box(78, 62, 96, 78, k.IRON, r=2); p.box(82, 66, 92, 74, k.ORANGE, r=1)   # the gun, its body, the orange plate on it
        p.poly([(14, 112), (34, 112), (30, 118), (18, 118)], k.DARK, lit=False)
        p.poly([(18, 112), (22, 86), (34, 86), (36, 112), (30, 112), (28, 98), (24, 112)], k.OLIVE)            # legs at a run
        p.poly([(16, 88), (20, 62), (38, 62), (40, 88)], k.OLIVE)                                              # the body
        p.disc(29, 52, 9, k.BONE, lit=False)                                                                    # the face
        p.d.chord([(18 * k.S), (38 * k.S), (40 * k.S), (60 * k.S)], 180, 360, fill=k.shade(k.OLIVE_D, 1), outline=k.INK, width=k.OUTLINE)   # the helmet: a plain dome, no brim
        p.line([(40, 70), (56, 66)], k.OLIVE, 5)                                                               # an arm reaching forward
        p.poly([(44, 44), (60, 44), (60, 38), (72, 50), (60, 62), (60, 56), (44, 56)], k.ORANGE)               # the arrow toward the gun

    return {"call.plug": plug, "order.recrew": recrew}
