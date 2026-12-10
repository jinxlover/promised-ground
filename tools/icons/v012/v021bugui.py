"""v0.2.1 (track v021-bugui): the bug player's icons, drawn from shapes in the sheet's own style (make_icons.py): the household's orders (order.psybug, order.found,
order.dig, order.swarm; v0.3.1 order.chrism, Add a Chrism), the lessons page's Learn (order.learn), one picture for each lesson of data/battle/hive.json (lesson.<name>) and a shell plate for each shell
of data/battle/bodies.json (shell.<name>) in its material's colour (docs/BUG_INDUSTRY.md 2). The bugs' own look: pale ribbed shell, dark chitin, copper green only in seams,
amber sap; nothing square, no orange of ours."""
import json, math, os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))


def icons(k):
    SHELL = (206, 192, 160); CHITIN = (66, 48, 50); CHITIN_L = (104, 80, 78); SEAM = (86, 150, 118); SAP = (214, 160, 64); EARTH = (110, 86, 64); EARTH_D = (52, 40, 30)

    def ribs(p, x0, y0, x1, y1, n, c=CHITIN):
        """Thin ribs across a shell, from the top edge to the bottom."""
        for i in range(1, n):
            t = i / n; p.line([(x0 + (x1 - x0) * t, y0 + 4), (x0 + (x1 - x0) * t + 2, y1 - 4)], c, 2, ink=False)

    def dome(p, x, y, rx, ry, c, seam=False):
        """A low ribbed dome sitting on the ground (a grown place, a bug's back)."""
        pts = [(x + math.cos(math.radians(a)) * rx, y - math.sin(math.radians(a)) * ry) for a in range(0, 181, 15)]
        p.poly(pts, c)
        for a in (40, 70, 110, 140):
            r = math.radians(a); p.line([(x + math.cos(r) * rx * 0.2, y - math.sin(r) * ry * 0.2), (x + math.cos(r) * rx * 0.92, y - math.sin(r) * ry * 0.92)], SEAM if seam else k.shade(c, 0.7)[:3], 3, ink=False)

    def beadle(p, x, y, s=1.0):
        """A Beadle: a tall pale ribbed head over a small dark body."""
        p.poly([(x - 20 * s, y + 18 * s), (x + 20 * s, y + 18 * s), (x + 14 * s, y + 34 * s), (x - 14 * s, y + 34 * s)], CHITIN)
        p.disc(x, y, 24 * s, SHELL); ribs(p, x - 20 * s, y - 20 * s, x + 20 * s, y + 18 * s, 4, k.shade(SHELL, 0.7)[:3])
        p.disc(x - 9 * s, y + 6 * s, 4 * s, SEAM, lit=False); p.disc(x + 9 * s, y + 6 * s, 4 * s, SEAM, lit=False)

    def bug(p, x, y, s=1.0, c=CHITIN):
        """A small bug from above: a body and six short legs."""
        for side in (-1, 1):
            for dy in (-6, 0, 6): p.line([(x + side * 6 * s, y + dy * s), (x + side * 15 * s, y + (dy - 4) * s)], c, 3 * s)
        p.disc(x, y, 9 * s, c); p.disc(x, y - 10 * s, 6 * s, k.shade(c, 1.25)[:3], lit=False)

    # ---- the household's orders

    def psybug(p):
        """Add a Beadle: a Beadle, and the badge that says one more."""
        beadle(p, 58, 52, 1.35)
        p.disc(100, 28, 16, SAP, lit=False); p.line([(91, 28), (109, 28)], k.WHITE, 5, ink=False); p.line([(100, 19), (100, 37)], k.WHITE, 5, ink=False)   # one more, in sap

    def chrism(p):
        """Add a Chrism (our men call it the Medbug): a small flat bug from above on long hooked legs, its crop a neon green drop, and the badge that says one more. v0.3.1."""
        SALVE = (170, 255, 40); SALVE_D = (96, 168, 22); x, y = 56, 66
        for side in (-1, 1):
            for dy, out in ((-14, 34), (14, 36)):
                kx, ky = x + side * 22, y + dy - 12; fx, fy = x + side * out, y + dy + (6 if dy > 0 else -2)
                p.line([(x + side * 8, y + dy * 0.6), (kx, ky)], CHITIN, 5); p.line([(kx, ky), (fx, fy)], CHITIN, 4); p.line([(fx, fy), (fx + side * 4, fy + 5)], CHITIN_L, 3)   # long legs, knees high, hooked feet
        p.line([(x - 6, y - 22), (x - 12, y - 34)], CHITIN_L, 4); p.line([(x + 6, y - 22), (x + 12, y - 34)], CHITIN_L, 4)                                                  # the short working limbs
        p.disc(x - 12, y - 35, 4, SALVE_D, lit=False); p.disc(x + 12, y - 35, 4, SALVE_D, lit=False)                                                                      # their pad brushes, wet
        p.disc(x, y - 22, 9, k.shade(CHITIN, 1.25)[:3])                                                                                                                  # the low wedge head
        p.disc(x, y + 14, 17, SALVE_D, lit=False); p.disc(x, y + 14, 13, SALVE, lit=False); p.disc(x - 4, y + 9, 4, (236, 255, 170), lit=False)                      # the glowing crop
        for yy, w in ((-8, 16), (2, 15), (20, 9), (30, 7)): p.poly([(x - w, y + yy), (x + w, y + yy), (x + w - 3, y + yy + 7), (x - w + 3, y + yy + 7)], SHELL)        # small pale plates, the rear ones pushed apart
        p.disc(102, 28, 16, SAP, lit=False); p.line([(93, 28), (111, 28)], k.WHITE, 5, ink=False); p.line([(102, 19), (102, 37)], k.WHITE, 5, ink=False)              # one more, in sap

    def found(p):
        """Found here: a burrow mound and a young Comb rising on an ore field."""
        for x, y, r in ((22, 108, 12), (46, 116, 9), (98, 112, 13), (116, 98, 8)): p.disc(x, y, r, k.COPPER, lit=False)
        dome(p, 50, 104, 34, 26, SHELL); p.disc(50, 96, 9, CHITIN, lit=False)
        p.poly([(84, 104), (90, 30), (96, 22), (102, 30), (108, 104)], SHELL); ribs(p, 86, 30, 106, 104, 4, SEAM)

    def dig(p):
        """Dig: the ground cut open, a tunnel going down under it and coming up further on."""
        p.poly([(4, 40), (124, 40), (124, 56), (4, 56)], EARTH)
        p.poly([(4, 56), (124, 56), (124, 124), (4, 124)], EARTH_D, lit=False)
        p.arc(64, 56, 42, 0, 180, CHITIN_L, 12)
        p.disc(22, 50, 10, CHITIN, lit=False); p.disc(106, 50, 10, CHITIN, lit=False)
        bug(p, 64, 92, 1.1, SHELL); p.poly([(98, 26), (114, 26), (106, 10)], SAP)

    def swarm(p):
        """Back to the swarm: bugs turning back into one ring."""
        p.arc(64, 64, 46, 200, 340, SAP, 8); p.poly([(104, 36), (118, 60), (92, 56)], SAP)
        for i in range(6):
            a = i * math.tau / 6 + 0.3; bug(p, 64 + math.cos(a) * 24, 72 + math.sin(a) * 24, 0.75)

    def learn(p):
        """Learn: a comb of cells, one of them filling with sap."""
        def cell(x, y, c):
            p.poly([(x + math.cos(math.radians(30 + 60 * i)) * 20, y + math.sin(math.radians(30 + 60 * i)) * 20) for i in range(6)], c)
        for x, y in ((42, 46), (86, 46), (20, 84), (64, 84), (108, 84)): cell(x, y, SHELL)
        cell(64, 84, SAP); p.disc(64, 80, 6, (250, 220, 140), lit=False)

    # ---- the lessons (hive.json "lessons"; one each, by name)

    def lesson_smoke(p):
        """Smoke: a grey cloud thrown up from a bug's back."""
        bug(p, 40, 98, 1.3); p.puff(76, 52, 30, k.SMOKE); p.puff(46, 40, 18, k.SMOKE)

    def lesson_soak(p):
        """Soaking: wave after wave of bugs breaking on a line."""
        p.bar(110, 14, 110, 120, 12, k.IRON)
        for row, x in enumerate((24, 52, 80)):
            for y in (28, 56, 84, 108): bug(p, x + (row % 2) * 6, y, 0.7)

    def lesson_flame(p):
        """Tapers: a bug that carries flame."""
        bug(p, 38, 86, 1.6)
        p.poly([(56, 66), (88, 40), (122, 50), (100, 62), (118, 80), (84, 78)], k.FIRE); p.poly([(64, 66), (90, 52), (104, 58), (86, 70)], (255, 230, 150))

    def lesson_gas(p):
        """Gas: a pale yellow-green cloud low on the ground."""
        p.puff(44, 74, 26, (186, 196, 110)); p.puff(84, 84, 30, (176, 186, 100)); p.puff(64, 50, 18, (196, 204, 124))

    def lesson_he(p):
        """Blasts: a burst."""
        pts = []
        for i in range(16):
            a = i * math.tau / 16; r = 54 if i % 2 == 0 else 26; pts.append((64 + math.cos(a) * r, 64 + math.sin(a) * r))
        p.poly(pts, k.FIRE); p.disc(64, 64, 18, (255, 230, 150), lit=False)

    def lesson_beneath(p):
        """From beneath: the ground broken open and a bug coming up through it."""
        p.poly([(4, 84), (48, 84), (56, 70), (72, 70), (80, 84), (124, 84), (124, 124), (4, 124)], EARTH)
        p.poly([(48, 84), (56, 70), (72, 70), (80, 84), (76, 110), (52, 110)], EARTH_D, lit=False)
        bug(p, 64, 58, 1.5)
        for x, y in ((30, 70), (98, 66), (40, 60), (90, 54)): p.disc(x, y, 5, EARTH, lit=False)

    def lesson_hill(p):
        """v0.3.3 (v033-hill): Hill bugs: a low hill of a bug with the living mat on its back, its V share at the ground turning a dark cut (ahead, right) back to smooth ground
        (behind it, left, the mat's colour again)."""
        MAT = (112, 96, 128); MAT_D = (84, 70, 98); CAP = (170, 156, 190)
        p.poly([(4, 92), (124, 92), (124, 124), (4, 124)], EARTH); p.poly([(4, 92), (34, 92), (30, 102), (4, 102)], MAT, lit=False)         # behind it: the ground laid back
        p.poly([(92, 92), (124, 92), (124, 104), (96, 104)], EARTH_D, lit=False)                                                          # ahead: our cut, still open
        dome(p, 56, 94, 44, 38, CHITIN); dome(p, 54, 84, 36, 26, MAT)
        for x, y in ((40, 70), (58, 64), (72, 74), (48, 80)): p.disc(x, y, 4, CAP, lit=False)
        for x, y in ((30, 92), (84, 90)): p.disc(x, y, 5, MAT_D, lit=False)                                                                # sods at its flanks
        p.poly([(92, 98), (124, 98), (98, 66), (90, 76)], SHELL); p.poly([(124, 98), (98, 66), (110, 58), (120, 70)], k.shade(SHELL, 0.75)[:3])   # the share's point at the ground, its board rising and turning out

    out = {"order.psybug": psybug, "order.chrism": chrism, "order.found": found, "order.dig": dig, "order.swarm": swarm, "order.learn": learn}
    lessons = {"smoke": lesson_smoke, "soak": lesson_soak, "flame": lesson_flame, "gas": lesson_gas, "he": lesson_he, "beneath": lesson_beneath, "hill": lesson_hill}  # v0.3.3 (v033-hill): hill
    hive = json.load(open(os.path.join(ROOT, "data", "battle", "hive.json"), encoding="utf-8"))["hive"]
    for l in hive.get("lessons", []):
        if l["name"] in lessons: out["lesson." + l["name"]] = lessons[l["name"]]

    # ---- the shells (bodies.json "shells"): a ribbed plate in the material's colour
    COLOURS = {"plain": (SHELL, CHITIN), "iron": ((128, 124, 118), (78, 74, 70)), "copper": ((176, 112, 70), SEAM), "coal": ((58, 54, 52), (30, 28, 28)),
               "stone": ((156, 146, 126), (104, 96, 84)), "crude": ((40, 34, 32), (96, 70, 120)), "heavy": ((92, 94, 98), (52, 52, 56))}

    def plate(colour, seam, thick):
        def draw(p):
            base = 98; arch = [(64 + math.cos(math.radians(a)) * 56, base - math.sin(math.radians(a)) * 66) for a in range(0, 181, 10)]
            p.poly(arch, colour)                                                                       # the plate, seen from the side: a ribbed dome
            for a in (30, 55, 80, 105, 130, 155):
                r = math.radians(a); p.line([(64 + math.cos(r) * 10, base - math.sin(r) * 12), (64 + math.cos(r) * 52, base - math.sin(r) * 62)], seam, 4, ink=False)
            p.poly([(8, base), (120, base), (114, base + thick), (14, base + thick)], k.shade(colour, 0.62)[:3], lit=False)   # its rim, thicker on a heavy shell
            p.disc(44, 50, 7, k.shade(colour, 1.35)[:3], lit=False)                                    # a glint
        draw.__doc__ = "A shell plate in its material's colour, ribs in its seam colour."
        return draw

    shells = json.load(open(os.path.join(ROOT, "data", "battle", "bodies.json"), encoding="utf-8")).get("shells", [])
    for s in shells:
        colour, seam = COLOURS.get(s["name"], (SHELL, CHITIN)); out["shell." + s["name"]] = plate(colour, seam, 24 if s["name"] == "heavy" else 16)
    return out
