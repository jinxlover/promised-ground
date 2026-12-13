"""v0.3.10 (aircraft art): the three aircraft from above, the Sparrow's loads, and the marks the aircraft's panels and calls ask for. Drawn from shapes in the sheet's own style
(make_icons.py): black iron, bone bands, one orange plate on top. The aircraft's card pictures (card.make.sparrow, .billygoat, .lifter_mach_1) are rendered from their models
(tools/blender/cards/v012_v0310air.py).

  craft.sparrow, craft.billygoat, craft.lifter     the aircraft (signs, lists, the hangar's bays)
  call.strike, call.cover, call.lift               their tiles on the call bar
  load.cannon, .bombs, .small_bombs, .fire_bombs, .smoke, .rockets, .big_bomb, .ship, .crew     the strike's loads, from the ship, the crew's choice
  lift.land, lift.ropes                            the two ways down
  craft.home, craft.loading, craft.ready, craft.keep_up     what an aircraft is doing
  flying, lifters, gunships, heavy_bombs, ground_crews     the five pieces of research (war.json)
  craft.medics                                     a Medic team aboard (the white square with the open hand, over the Lifter Mach 1)
"""
import math


def icons(k):
    BLACK, SOOT, BONE = (46, 46, 50), (30, 30, 32), k.BONE
    OLIVE = (112, 110, 78)

    def at(x, y, s, turn):
        c, n = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        return lambda pts: [(x + (a * c - b * n) * s, y + (a * n + b * c) * s) for a, b in pts]

    def sparrow(p, x, y, s=1.0, turn=0):
        """From above, the nose up: short square wings with their white ends, the blunt hull, the fat engine behind the hood, two fins wide apart."""
        m = at(x, y, s, turn)
        for d in (-1, 1):
            p.poly(m([(d * 6, -8), (d * 50, -5), (d * 50, 16), (d * 6, 18)]), BLACK)
            p.poly(m([(d * 40, -4), (d * 47, -4), (d * 47, 15), (d * 40, 15)]), BONE, lit=False)
        p.poly(m([(-20, 46), (20, 46), (20, 55), (-20, 55)]), SOOT)
        for d in (-1, 1): p.poly(m([(d * 18, 41), (d * 22, 41), (d * 22, 58), (d * 18, 58)]), k.DARK)
        p.poly(m([(-4, -56), (4, -56), (8, -48), (9, 16), (5, 54), (-5, 54), (-9, 16), (-8, -48)]), BLACK)
        for d in (-1, 1): p.line(m([(d * 3.5, -55), (d * 3.5, -63)]), k.STEEL, max(2, 2.5 * s))
        p.poly(m([(-4.5, -33), (4.5, -33), (5.5, -10), (-5.5, -10)]), k.DARK)
        p.poly(m([(-7, -4), (7, -4), (6, 30), (-6, 30)]), k.IRON)
        p.poly(m([(-5.5, 5), (5.5, 5), (5.5, 18), (-5.5, 18)]), k.ORANGE)

    def fan(p, m, x, y, r, s):
        (cx, cy), = m([(x, y)])
        p.disc(cx, cy, r * s, SOOT, lit=False)
        for a in range(0, 180, 45):
            t = math.radians(a + 12)
            p.line([(cx - math.cos(t) * r * 0.8 * s, cy - math.sin(t) * r * 0.8 * s), (cx + math.cos(t) * r * 0.8 * s, cy + math.sin(t) * r * 0.8 * s)], k.IRON, max(2, 3.2 * s), ink=False)
        p.ring(cx, cy, r * s, k.DARK, 4.5 * s)
        p.arc(cx, cy, r * s, -70, -40, BONE, 4.5 * s)
        p.disc(cx, cy, 3.4 * s, k.IRON, lit=False)

    def billygoat(p, x, y, s=1.0, turn=0):
        """From above: the thin body, the two big ringed fans at its shoulders, the chin gun ahead."""
        m = at(x, y, s, turn)
        p.poly(m([(-26, -8), (26, -8), (26, 3), (-26, 3)]), k.DARK)
        for d in (-1, 1): fan(p, m, d * 36, -2, 21, s)
        p.line(m([(0, -44), (0, -60)]), k.STEEL, 4 * s)
        p.poly(m([(-15, 46), (15, 46), (15, 53), (-15, 53)]), SOOT)
        p.poly(m([(-4, -48), (4, -48), (8.5, -36), (9.5, 8), (4, 54), (-4, 54), (-9.5, 8), (-8.5, -36)]), BLACK)
        p.poly(m([(-5, 33), (5, 33), (4.5, 39), (-4.5, 39)]), BONE, lit=False)
        p.poly(m([(-6, -8), (6, -8), (6, 2), (-6, 2)]), k.ORANGE)

    def lifter(p, x, y, s=1.0, turn=0):
        """From above: the square box, a ringed fan at each corner."""
        m = at(x, y, s, turn)
        for dy in (-28, 26): p.poly(m([(-26, dy - 4), (26, dy - 4), (26, dy + 4), (-26, dy + 4)]), k.DARK)
        for d in (-1, 1):
            for dy in (-28, 26): fan(p, m, d * 33, dy, 17, s)
        p.poly(m([(-22, 48), (22, 48), (22, 56), (-22, 56)]), SOOT)
        p.poly(m([(-8, -56), (8, -56), (13.5, -44), (14, 46), (8, 56), (-8, 56), (-14, 46), (-13.5, -44)]), BLACK)
        p.poly(m([(-8, -50), (8, -50), (10, -44), (-10, -44)]), k.DARK)
        p.poly(m([(-13, 38), (13, 38), (12, 44), (-12, 44)]), BONE, lit=False)
        p.poly(m([(-6, -6), (6, -6), (6, 5), (-6, 5)]), k.ORANGE)

    def bomb(p, x, y, s=1.0, turn=0, fat=1.0, c=None):
        """A finned bomb, its point down at turn 0."""
        m = at(x, y, s, turn); w = 9 * fat
        p.poly(m([(-w * 1.15, -34), (w * 1.15, -34), (w * 1.15, -24), (w * 0.4, -10), (-w * 0.4, -10), (-w * 1.15, -24)]), k.DARK)
        p.poly(m([(-w * 0.45, -20), (w * 0.45, -20), (w, -6), (w, 14), (w * 0.55, 27), (0, 33), (-w * 0.55, 27), (-w, 14), (-w, -6)]), c or BLACK)
        p.poly(m([(-w, 8), (w, 8), (w * 0.94, 15), (-w * 0.94, 15)]), k.ORANGE, lit=False)
        p.line(m([(-w, -3), (w, -3)]), k.STEEL, max(2, 3 * s))

    def ring(p, x, y, rx, ry):
        p.d.ellipse([(x - rx) * k.S, (y - ry) * k.S, (x + rx) * k.S, (y + ry) * k.S], outline=k.INK, width=int(7 * k.S))
        p.d.ellipse([(x - rx) * k.S, (y - ry) * k.S, (x + rx) * k.S, (y + ry) * k.S], outline=k.shade(k.ORANGE, 1), width=int(4 * k.S))

    def cannon(p):
        for i, y in enumerate((34, 58)):
            p.bar(8, y, 60, y, 15, BLACK); p.bar(58, y, 92, y, 8, k.STEEL); p.bar(90, y, 102, y, 13, k.STEEL)
            p.poly([(104, y - 10), (122, y), (104, y + 10), (110, y)], k.FIRE, lit=False)
        for x in (26, 56, 86): p.poly([(x, 92), (x + 6, 80), (x + 12, 92), (x + 12, 116), (x, 116)], k.COPPER); p.box(x, 104, x + 12, 117, (170, 134, 62), r=1)

    def bombs(p):
        for x, y in ((26, 42), (64, 36), (102, 42), (26, 100), (64, 94), (102, 100)): bomb(p, x, y - 4, 0.70, 0)

    def small_bombs(p):
        for i in range(9):
            x, y = 20 + (i % 3) * 44 + (10 if i // 3 == 1 else 0) - (6 if i // 3 == 2 else 0), 26 + (i // 3) * 38
            bomb(p, min(x, 112), y, 0.42, (-22, 10, 26, -8, 18, -25, 12, -14, 20)[i], 1.25)

    def fire_bombs(p):
        for x, h in ((30, 40), (64, 56), (98, 38)):
            p.poly([(x - 20, 120), (x - 16, 120 - h * 0.6), (x - 6, 120 - h * 0.45), (x, 120 - h), (x + 8, 120 - h * 0.5), (x + 17, 120 - h * 0.7), (x + 20, 120)], k.ORANGE, lit=False)
            p.poly([(x - 10, 120), (x - 4, 120 - h * 0.4), (x + 2, 120 - h * 0.62), (x + 10, 120)], k.FIRE, lit=False)
        m = at(64, 36, 1.0, -24)
        p.poly(m([(-44, -15), (44, -15), (44, 15), (-44, 15)]), OLIVE)
        for x in (-30, 0, 30): p.line(m([(x, -15), (x, 15)]), k.shade(OLIVE, 0.7)[:3], 4, ink=False)
        for x in (-44, 44): p.disc(*m([(x, 0)])[0], 5, k.ORANGE)

    def smoke(p):
        for x, y, r in ((26, 62, 20), (52, 44, 26), (84, 50, 24), (106, 70, 17), (66, 72, 24), (40, 84, 18), (90, 84, 18)): p.puff(x, y, r)
        m = at(64, 104, 1.0, 8)
        p.poly(m([(-30, -11), (30, -11), (30, 11), (-30, 11)]), BLACK); p.poly(m([(-8, -11), (8, -11), (8, 11), (-8, 11)]), BONE)
        for x in (-26, -21, 21, 26): p.disc(*m([(x, 0)])[0], 2.4, SOOT, lit=False)

    def rockets(p):
        for i in range(3):
            m = at(44 + i * 24, 90 - i * 24, 0.92, 45)
            p.line(m([(-40, 0), (-62, 0)]), k.SMOKE, 8, ink=False)
            p.poly(m([(-34, -14), (-20, -6), (-20, 6), (-34, 14), (-30, 0)]), k.DARK)
            p.poly(m([(-32, -5.5), (18, -5.5), (18, 5.5), (-32, 5.5)]), BLACK); p.poly(m([(2, -5.5), (9, -5.5), (9, 5.5), (2, 5.5)]), BONE, lit=False)
            p.poly(m([(18, -5.5), (34, 0), (18, 5.5)]), k.STEEL)

    def big_bomb(p):
        ring(p, 64, 112, 46, 11); bomb(p, 64, 56, 1.55, 0, 1.15)

    def ship(p):
        """From the ship: its three small craft come down from a blunt hull high up."""
        p.poly([(10, 30), (22, 10), (106, 10), (118, 30), (106, 44), (22, 44)], BLACK); p.box(30, 20, 98, 30, k.DARK, r=2); p.box(56, 12, 72, 20, k.ORANGE, r=1)
        for x, y in ((64, 106), (30, 84), (98, 84)):
            p.line([(x, 50), (x, y - 18)], k.SMOKE, 4, ink=False); p.poly([(x - 14, y - 6), (x - 5, y - 16), (x + 5, y - 16), (x + 14, y - 6), (x + 5, y + 6), (x, y + 14), (x - 5, y + 6)], BLACK); p.box(x - 4, y - 8, x + 4, y, k.ORANGE, r=1)

    def crew(p):
        """The crew choose: the pilot's helmet, his slit, a bomb, a rocket and a shell to pick from."""
        p.poly([(30, 70), (30, 30), (42, 16), (86, 16), (98, 30), (98, 70), (84, 78), (44, 78)], BLACK); p.box(30, 34, 98, 42, BONE, r=1); p.box(40, 48, 88, 64, (196, 150, 116), r=3)
        for x in (54, 74): p.disc(x, 55, 3, k.INK[:3], lit=False)
        bomb(p, 28, 104, 0.55); p.poly([(58, 122), (58, 96), (64, 84), (70, 96), (70, 122)], k.COPPER); p.poly([(94, 122), (94, 98), (100, 84), (106, 98), (106, 122)], k.STEEL); p.box(94, 106, 106, 112, k.ORANGE, r=1)

    def strike(p):
        for i in range(6): p.line([(14 + i * 19, 112 - i * 15), (24 + i * 19, 104 - i * 15)], k.ORANGE, 5)
        sparrow(p, 60, 58, 0.92, 52)

    def cover(p):
        ring(p, 64, 100, 56, 20)
        for x, y in ((46, 102), (64, 108), (82, 102)): p.disc(x, y, 6, BONE)
        billygoat(p, 64, 50, 0.86)

    def lift(p):
        lifter(p, 50, 62, 0.95); p.poly([(90, 84), (106, 84), (106, 62), (120, 62), (98, 34), (78, 62), (90, 62)], k.YELLOW)

    def land(p):
        p.poly([(6, 104), (122, 104), (122, 120), (6, 120)], (110, 86, 64), lit=False)
        p.box(22, 40, 100, 84, BLACK, r=8); p.poly([(100, 46), (116, 62), (116, 78), (100, 84)], BLACK); p.box(50, 48, 78, 84, SOOT, r=2)
        p.box(14, 30, 50, 40, k.DARK, r=4); p.box(78, 30, 114, 40, k.DARK, r=4); p.bar(26, 98, 108, 98, 7, k.IRON)
        for x in (40, 92): p.line([(x, 84), (x, 96)], k.IRON, 5)
        for x in (58, 70): p.disc(x, 74, 5.5, BONE); p.box(x - 5, 79, x + 5, 98, k.OLIVE_D, r=2)

    def ropes(p):
        p.box(16, 14, 112, 44, BLACK, r=8); p.box(4, 10, 36, 18, k.DARK, r=3); p.box(92, 10, 124, 18, k.DARK, r=3)
        for x in (36, 92): p.line([(x, 44), (x, 112)], (196, 164, 112), 4)
        for x, y in ((36, 62), (36, 92), (92, 76)): p.disc(x, y, 7, BONE); p.box(x - 6, y + 6, x + 6, y + 24, k.OLIVE_D, r=2); p.box(x - 10, y + 6, x - 5, y + 13, k.ORANGE, r=1)
        p.poly([(8, 114), (120, 114), (120, 122), (8, 122)], (150, 140, 124), lit=False)

    def home(p):
        """Going home: the strip, and the way back to it."""
        p.poly([(16, 120), (44, 40), (60, 40), (64, 120)], (150, 140, 124)); p.line([(40, 112), (52, 46)], BONE, 4, ink=False)
        p.arc(78, 52, 34, 180, 400, k.YELLOW, 10); p.poly([(30, 46), (58, 46), (44, 68)], k.YELLOW)

    def loading(p):
        p.box(14, 88, 114, 98, k.IRON); p.wheel(34, 106, 10); p.wheel(94, 106, 10)
        m = at(64, 72, 1.15, -90); p.poly(m([(-10, -34), (10, -34), (10, -24), (4, -12), (-4, -12), (-10, -24)]), k.DARK); p.poly(m([(-4, -20), (4, -20), (10, -6), (10, 16), (5, 28), (0, 33), (-5, 28), (-10, 16), (-10, -6)]), BLACK); p.poly(m([(-10, 8), (10, 8), (9, 15), (-9, 15)]), k.ORANGE, lit=False)
        p.poly([(64, 10), (82, 32), (71, 32), (71, 48), (57, 48), (57, 32), (46, 32)], k.YELLOW)

    def ready(p):
        sparrow(p, 56, 64, 0.95); p.disc(100, 26, 16, k.FIRE); p.ring(100, 26, 22, k.YELLOW, 3)

    def medics(p):
        """The same sign as mark.medic and the doors of the craft: the whole hand orange, no ink inside it."""
        lifter(p, 46, 70, 0.86); x, y, s = 62, 4, 0.50
        p.poly([(x, y), (x + 128 * s, y), (x + 128 * s, y + 128 * s), (x, y + 128 * s)], k.WHITE, lit=False)
        def at(q): return [(x + a * s, y + b * s) for a, b in q]
        for a, b in (((46, 58), (44, 34)), ((59, 56), (58, 26)), ((72, 56), (73, 28)), ((85, 60), (88, 38))): p.line(at((a, b)), k.ORANGE, 11.5 * s, ink=False)
        p.line(at(((50, 86), (30, 64))), k.ORANGE, 12.5 * s, ink=False)
        for c in range(0, 40, 3): p.line(at(((42 + c * 0.12, 60 + c), (90 - c * 0.12, 60 + c))), k.ORANGE, 9 * s, ink=False)

    def keep_up(p):
        p.arc(64, 64, 50, 205, 515, k.YELLOW, 8); p.poly([(6, 48), (34, 52), (16, 72)], k.YELLOW); sparrow(p, 64, 66, 0.66, 20)

    def flying(p):
        """The first: a strip on bare ground, and a Sparrow climbing off it."""
        p.poly([(4, 120), (50, 78), (70, 78), (64, 120)], (150, 140, 124)); p.line([(36, 114), (56, 82)], BONE, 4, ink=False)
        sparrow(p, 74, 50, 0.86, 38)

    def lifters(p):
        """The Lifter Mach 1 over a crate on its hook."""
        lifter(p, 64, 48, 0.80); p.line([(64, 92), (64, 102)], k.STEEL, 4); p.box(44, 100, 84, 124, OLIVE, r=2); p.box(44, 108, 84, 114, k.ORANGE, r=1)

    def gunships(p):
        """The Billygoat, its rockets going ahead on both sides."""
        billygoat(p, 64, 74, 0.86)
        for x in (30, 98):
            p.line([(x, 44), (x, 30)], k.SMOKE, 6, ink=False); p.poly([(x - 5, 32), (x - 5, 16), (x, 5), (x + 5, 16), (x + 5, 32)], k.STEEL); p.box(x - 5, 22, x + 5, 27, k.ORANGE, r=1)

    def heavy_bombs(p):
        """The big bomb between two small ones: how much bigger."""
        bomb(p, 18, 92, 0.62); bomb(p, 110, 92, 0.62); bomb(p, 64, 62, 1.60, 0, 1.2)

    def ground_crews(p):
        """What the ground crews work with: a bomb on its trolley, and a spanner."""
        p.box(12, 92, 116, 101, k.IRON); p.wheel(32, 109, 10); p.wheel(96, 109, 10); bomb(p, 62, 78, 1.05, -90)
        m = at(60, 38, 0.86, 62); p.poly(m([(-6, -36), (6, -36), (6, 24), (-6, 24)]), k.STEEL)
        p.poly(m([(-15, -50), (-6, -44), (6, -44), (15, -50), (17, -38), (7, -28), (-7, -28), (-17, -38)]), k.STEEL); p.disc(*m([(0, 26)])[0], 11, k.STEEL); p.disc(*m([(0, 26)])[0], 4.5, SOOT, lit=False)

    return {"flying": flying, "lifters": lifters, "gunships": gunships, "heavy_bombs": heavy_bombs, "ground_crews": ground_crews, "craft.sparrow": lambda p: sparrow(p, 64, 64, 1.08), "craft.billygoat": lambda p: billygoat(p, 64, 66, 1.04), "craft.lifter": lambda p: lifter(p, 64, 64, 1.08),
            "call.strike": strike, "call.cover": cover, "call.lift": lift, "load.cannon": cannon, "load.bombs": bombs, "load.small_bombs": small_bombs, "load.fire_bombs": fire_bombs, "load.smoke": smoke,
            "load.rockets": rockets, "load.big_bomb": big_bomb, "load.ship": ship, "load.crew": crew, "lift.land": land, "lift.ropes": ropes, "craft.home": home, "craft.loading": loading,
            "craft.ready": ready, "craft.keep_up": keep_up, "craft.medics": medics}
