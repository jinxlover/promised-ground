"""v0.3.10 (hand, issue 90): the small signs of a hangar's bays (bay.*, one for each BayState, read at 17 points in the hangar's panel). Drawn from shapes like the rest of the sheet (make_icons.py).
The aircraft, their loads, their calls and the five research cards of the air are the aircraft art's (v0310air.py)."""
import math


def icons(k):
    SOOT, BONE = (30, 30, 32), k.BONE

    # ---- The bays: bold, as they stand 17 points high beside a word.

    def lamp(p, lit):
        p.box(48, 4, 80, 22, k.DARK, r=3); p.disc(64, 68, 42, k.FIRE if lit else SOOT, lit=lit); p.ring(64, 68, 42, k.IRON, 9)
        if lit: p.disc(64, 68, 18, k.WHITE, lit=False)

    def ready(p): lamp(p, True)
    def empty(p): lamp(p, False)

    def out(p): p.poly([(10, 118), (10, 70), (30, 70), (30, 98), (98, 98), (98, 70), (118, 70), (118, 118)], k.IRON); p.poly([(64, 6), (98, 46), (76, 46), (76, 84), (52, 84), (52, 46), (30, 46)], BONE)

    def loading(p): p.poly([(48, 4), (80, 4), (80, 34), (104, 34), (64, 70), (24, 34), (48, 34)], k.YELLOW); p.box(8, 78, 120, 98, k.IRON, r=3); p.wheel(34, 108, 15); p.wheel(94, 108, 15)

    def mending(p): p.bar(30, 110, 82, 42, 16, k.WOOD); p.poly([(48, 30), (70, 8), (118, 44), (98, 70)], k.STEEL)

    def building(p):
        for i in range(8): a = math.radians(i * 45); p.bar(64 + math.cos(a) * 30, 64 + math.sin(a) * 30, 64 + math.cos(a) * 58, 64 + math.sin(a) * 58, 22, k.STEEL)
        p.disc(64, 64, 42, k.STEEL, lit=False); p.disc(64, 64, 17, SOOT, lit=False)

    def waiting(p):
        p.poly([(26, 14), (102, 14), (72, 64), (102, 114), (26, 114), (56, 64)], BONE); p.poly([(44, 108), (64, 80), (84, 108)], k.ORANGE, lit=False); p.poly([(46, 34), (82, 34), (64, 60)], k.ORANGE, lit=False)
        p.box(16, 4, 112, 18, k.DARK, r=3); p.box(16, 110, 112, 124, k.DARK, r=3)

    return {"bay.empty": empty, "bay.building": building, "bay.ready": ready, "bay.out": out, "bay.loading": loading,
            "bay.mending": mending, "bay.waiting": waiting}
