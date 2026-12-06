"""The research tree's icons, drawn here from shapes (no downloads, no generation): one per research row's "icon" in data/battle/war.json.

    python tools/icons/make_tech_icons.py            writes assets/ui/tech/<name>.png (128 px) and assets/ui/tech/atlas.png + atlas.json

Our own look in the style of a factory game's tech cards: chunky shaded objects with a dark outline and a soft drop shadow, seen a little from the side.
Each icon is drawn at 4x and shrunk, so the edges are smooth. The game reads only atlas.png and atlas.json (Play/ResearchTree.cs).
Needs Pillow. A new research row needs a new function below, named in ICONS; an icon the data names but this file lacks fails the run.
"""
import json, math, os, sys
from PIL import Image, ImageDraw, ImageFilter

S = 4                       # drawn at this many times the size
CELL = 128                  # one icon in the atlas, in pixels
W = CELL * S
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "assets", "ui", "tech")
INK = (24, 20, 16, 255)     # the outline
OUTLINE = 10                # outline width at 4x

# our palette: iron, rust, olive drab, bone, the colony's orange, bug-green for what is the bugs'
IRON = (128, 132, 136); DARK = (70, 72, 76); STEEL = (170, 176, 182); RUST = (150, 82, 40); OLIVE = (98, 104, 64); OLIVE_D = (66, 70, 42)
BONE = (214, 200, 170); ORANGE = (220, 110, 24); FIRE = (255, 170, 40); RED = (190, 46, 30); WOOD = (140, 98, 56); COPPER = (196, 110, 60)
BLUE = (90, 150, 210); SMOKE = (178, 176, 170); GREEN = (120, 170, 60); YELLOW = (236, 196, 60); WHITE = (240, 236, 226)


def shade(c, k):
    return tuple(max(0, min(255, int(v * k))) for v in c[:3]) + (255,)


class Pen:
    """Draws filled shapes with a dark outline, a lit top and a shadowed bottom."""

    def __init__(self):
        self.im = Image.new("RGBA", (W, W), (0, 0, 0, 0)); self.d = ImageDraw.Draw(self.im)

    def p(self, v):
        return [(x * S, y * S) for x, y in v]

    def poly(self, pts, c, lit=True):
        q = self.p(pts); self.d.polygon(q, fill=shade(c, 1)); self.d.line(q + [q[0]], fill=INK, width=OUTLINE, joint="curve")
        if lit:  # a thin lit edge along the upper part
            ys = [y for _, y in pts]; top = min(ys); h = max(ys) - top
            hi = [(x, y) for x, y in pts if y <= top + h * 0.25]
            if len(hi) >= 2: self.d.line(self.p(sorted(hi)), fill=shade(c, 1.35), width=OUTLINE // 2)

    def box(self, x0, y0, x1, y1, c, r=2):
        self.d.rounded_rectangle([x0 * S, y0 * S, x1 * S, y1 * S], radius=r * S, fill=shade(c, 1), outline=INK, width=OUTLINE)
        h = (y1 - y0)
        if h * S * 0.2 > OUTLINE * 1.5 and (x1 - x0) * S > OUTLINE * 3:
            self.d.rectangle([x0 * S + OUTLINE, y0 * S + OUTLINE, x1 * S - OUTLINE, (y0 + h * 0.22) * S], fill=shade(c, 1.25))
            self.d.rectangle([x0 * S + OUTLINE, (y1 - h * 0.2) * S, x1 * S - OUTLINE, y1 * S - OUTLINE], fill=shade(c, 0.72))

    def disc(self, x, y, r, c, lit=True):
        self.d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=shade(c, 1), outline=INK, width=OUTLINE)
        if lit and r > 4: self.d.ellipse([(x - r * 0.55) * S, (y - r * 0.7) * S, (x + r * 0.1) * S, (y - r * 0.15) * S], fill=shade(c, 1.3))

    def ring(self, x, y, r, c, w=3):
        self.d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], outline=shade(c, 1), width=int(w * S))

    def arc(self, x, y, r, a0, a1, c, w=3):
        self.d.arc([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], a0, a1, fill=shade(c, 1), width=int(w * S))

    def line(self, pts, c, w=4, ink=True):
        q = self.p(pts)
        if ink: self.d.line(q, fill=INK, width=int(w * S + OUTLINE), joint="curve")
        self.d.line(q, fill=shade(c, 1), width=int(w * S), joint="curve")

    def bar(self, x0, y0, x1, y1, w, c):
        """A thick bar (a barrel, a pole) from one end to the other, outlined."""
        a = math.atan2(y1 - y0, x1 - x0); nx, ny = -math.sin(a) * w / 2, math.cos(a) * w / 2
        self.poly([(x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)], c)

    def puff(self, x, y, r, c=SMOKE, a=230):
        for dx, dy, k in ((-0.6, 0.2, 0.7), (0.6, 0.25, 0.75), (0, -0.35, 0.85), (0, 0.2, 1)):
            rr = r * k; cx, cy = x + dx * r, y + dy * r
            self.d.ellipse([(cx - rr) * S, (cy - rr) * S, (cx + rr) * S, (cy + rr) * S], fill=shade(c, 1)[:3] + (a,), outline=INK, width=OUTLINE // 2)
        self.d.ellipse([(x - r * 0.5) * S, (y - r * 0.6) * S, (x + r * 0.1) * S, (y - r * 0.05) * S], fill=shade(c, 1.15)[:3] + (a,))

    def bolt(self, x, y, k=1.0):
        pts = [(0, -16), (9, -16), (3, -3), (11, -3), (-5, 18), (-1, 3), (-9, 3)]
        self.poly([(x + px * k, y + py * k) for px, py in pts], YELLOW)

    def plus(self, x, y, k=1.0):
        """The small badge that says 'one more'."""
        self.disc(x, y, 11 * k, ORANGE, lit=False); self.d.line(self.p([(x - 6 * k, y), (x + 6 * k, y)]), fill=WHITE, width=int(4 * k * S)); self.d.line(self.p([(x, y - 6 * k), (x, y + 6 * k)]), fill=WHITE, width=int(4 * k * S))

    def wheel(self, x, y, r):
        self.disc(x, y, r, DARK, lit=False); self.disc(x, y, r * 0.45, IRON, lit=False)

    def tracks(self, x0, x1, y, h):
        self.box(x0, y - h / 2, x1, y + h / 2, DARK, r=h / 2)
        n = max(3, int((x1 - x0) / (h * 0.9)))
        for i in range(n): self.wheel(x0 + h / 2 + i * (x1 - x0 - h) / (n - 1), y, h * 0.3)

    def done(self):
        im = self.im.resize((CELL, CELL), Image.LANCZOS)
        a = im.split()[3]; sh = Image.new("RGBA", im.size, (0, 0, 0, 0)); sh.putalpha(a.point(lambda v: int(v * 0.55)))
        sh = sh.filter(ImageFilter.GaussianBlur(2.5)); out = Image.new("RGBA", im.size, (0, 0, 0, 0)); out.alpha_composite(sh, (3, 4)); out.alpha_composite(im)
        return out


# ---- One function per icon. Coordinates are in a 128 x 128 square.

def artillery(p):
    p.bar(50, 72, 112, 26, 11, IRON); p.box(102, 26, 116, 36, DARK, r=2)
    p.poly([(28, 78), (70, 60), (80, 84), (36, 98)], OLIVE); p.bar(40, 86, 10, 112, 7, OLIVE_D); p.bar(60, 86, 92, 114, 7, OLIVE_D)
    p.wheel(52, 94, 18); p.box(42, 62, 66, 76, OLIVE_D, r=2)


def bigger_trucks(p):
    p.box(10, 40, 80, 88, OLIVE); p.box(80, 54, 116, 88, OLIVE_D); p.box(88, 60, 108, 72, BLUE)
    for x, y in ((16, 50), (40, 50), (16, 66), (40, 66), (58, 58)): p.box(x, y, x + 20, y + 16, WOOD)
    p.box(26, 26, 50, 42, WOOD); p.wheel(30, 92, 12); p.wheel(96, 92, 12); p.plus(108, 24)


def officers(p):
    p.poly([(24, 70), (104, 70), (110, 82), (18, 82)], OLIVE_D)  # brim
    p.poly([(30, 70), (24, 44), (64, 28), (104, 44), (98, 70)], OLIVE)
    p.box(30, 62, 98, 72, DARK, r=1)
    star = [(64 + math.cos(math.radians(-90 + i * 36)) * (12 if i % 2 == 0 else 5), 48 + math.sin(math.radians(-90 + i * 36)) * (12 if i % 2 == 0 else 5)) for i in range(10)]
    p.poly(star, YELLOW); p.bar(28, 90, 100, 90, 6, BONE)  # the sword knot's cord, under the cap


def listening(p):
    p.bar(64, 112, 64, 52, 8, IRON); p.bar(40, 114, 64, 70, 5, DARK); p.bar(88, 114, 64, 70, 5, DARK)
    p.poly([(36, 40), (64, 60), (92, 40), (64, 50)], STEEL); p.disc(64, 34, 8, STEEL)
    for r in (18, 30, 42): p.arc(64, 34, r, 200, 340, BLUE, 3)


def deeper_mines(p):
    p.poly([(8, 70), (120, 70), (120, 120), (8, 120)], (110, 86, 64))
    for x, y in ((30, 92), (84, 104), (58, 112)): p.poly([(x - 8, y), (x, y - 7), (x + 9, y - 1), (x + 4, y + 7), (x - 6, y + 6)], COPPER)
    p.bar(64, 14, 64, 60, 12, IRON); p.poly([(52, 58), (76, 58), (64, 88)], STEEL)
    p.poly([(94, 22), (110, 22), (110, 40), (118, 40), (102, 56), (86, 40), (94, 40)], ORANGE)


def ploughs(p):
    p.tracks(22, 98, 94, 20); p.box(30, 60, 86, 84, YELLOW); p.box(60, 40, 84, 62, YELLOW); p.box(64, 44, 80, 56, BLUE)
    p.poly([(8, 66), (22, 60), (28, 104), (6, 106)], STEEL); p.bar(22, 72, 34, 70, 5, DARK)
    p.puff(104, 34, 9)


def field_kit(p):
    p.box(30, 34, 98, 108, OLIVE, r=10); p.box(40, 58, 88, 88, OLIVE_D, r=6); p.box(52, 64, 76, 72, BONE, r=2)
    p.line([(44, 34), (52, 16), (76, 16), (84, 34)], OLIVE_D, 6); p.box(26, 92, 102, 102, DARK, r=3)


def _gun(p, y=64, c=DARK):
    p.box(14, y - 8, 82, y + 6, c, r=2); p.bar(80, y - 2, 120, y - 2, 6, IRON); p.poly([(14, y - 6), (4, y - 2), (4, y + 14), (22, y + 8)], WOOD)
    p.box(44, y + 4, 54, y + 22, c, r=2)


def second_gun(p):
    _gun(p, 56); p.bar(52, 78, 40, 112, 4, DARK); p.bar(64, 78, 76, 112, 4, DARK)
    for i in range(6): p.box(28 + i * 6, 66 + i * 4, 34 + i * 6, 74 + i * 4, COPPER, r=1)
    p.plus(104, 100)


def burners(p):
    for r, c, x in ((18, RED, 96), (14, ORANGE, 104), (9, FIRE, 110)): p.disc(x, 46, r, c, lit=False)
    p.bar(30, 64, 86, 50, 7, IRON); p.box(14, 66, 46, 104, RUST, r=8); p.box(20, 60, 40, 70, DARK, r=2); p.line([(46, 84), (58, 62)], DARK, 3)


def short_guns(p):
    p.bar(20, 80, 112, 48, 7, IRON); p.bar(26, 86, 104, 58, 5, DARK); p.poly([(20, 76), (6, 98), (24, 106), (40, 84)], WOOD)
    p.box(60, 60, 80, 72, WOOD, r=2)
    for i in range(3): p.box(40 + i * 12, 100, 48 + i * 12, 118, RED, r=2)


def baskets(p):
    p.poly([(18, 70), (110, 70), (98, 116), (30, 116)], WOOD)
    for i in range(1, 6): p.line([(18 + i * 15, 72), (30 + i * 11, 114)], shade(WOOD, 0.7), 2, ink=False)
    for i in range(1, 3): p.line([(22 + i * 2, 70 + i * 15), (106 - i * 2, 70 + i * 15)], shade(WOOD, 0.7), 2, ink=False)
    for x, y in ((40, 60), (64, 54), (88, 60)): p.disc(x, y, 13, OLIVE); p.box(x - 4, y - 20, x + 4, y - 11, DARK, r=1)


def second_launcher(p):
    p.bar(14, 82, 104, 40, 14, OLIVE); p.bar(96, 44, 118, 34, 9, RUST); p.poly([(116, 30), (124, 33), (118, 40)], RED)
    p.box(48, 66, 58, 86, DARK, r=2); p.plus(28, 30)


def marksmen(p):
    p.bar(8, 84, 118, 66, 6, DARK); p.poly([(8, 80), (4, 96), (34, 92), (38, 80)], WOOD); p.bar(42, 66, 74, 60, 9, IRON)
    p.ring(86, 38, 22, RED, 4); p.line([(86, 10), (86, 66)], RED, 2, ink=False); p.line([(58, 38), (114, 38)], RED, 2, ink=False)


def shell_plate(p):
    p.poly([(32, 22), (52, 30), (76, 30), (96, 22), (106, 50), (96, 110), (32, 110), (22, 50)], IRON)
    p.poly([(52, 30), (64, 40), (76, 30), (72, 56), (56, 56)], DARK)
    for x, y in ((36, 60), (92, 60), (40, 100), (88, 100)): p.disc(x, y, 3, STEEL, lit=False)
    p.line([(36, 76), (92, 76)], shade(IRON, 0.75), 3, ink=False)


def stretchers(p):
    p.bar(6, 78, 122, 62, 6, WOOD); p.bar(6, 96, 122, 80, 6, WOOD); p.poly([(26, 72), (102, 62), (104, 80), (28, 90)], BONE)
    p.box(76, 28, 112, 46, WHITE, r=6); p.line([(84, 37), (104, 37)], shade(WHITE, 0.8), 2, ink=False)
    p.bar(20, 100, 20, 116, 4, DARK); p.bar(108, 86, 108, 102, 4, DARK)


def charges(p):
    for i in range(4): p.box(26 + i * 18, 52, 44 + i * 18, 108, RED, r=6)
    p.box(22, 70, 102, 80, DARK, r=2); p.line([(60, 52), (66, 32), (88, 22), (98, 28)], DARK, 3)
    for r, c in ((7, ORANGE), (4, FIRE)): p.disc(102, 24, r, c, lit=False)


def smoke_tins(p):
    p.puff(64, 36, 22); p.puff(36, 52, 14)
    p.box(44, 62, 84, 112, OLIVE, r=6); p.box(44, 62, 84, 72, DARK, r=3); p.box(50, 82, 78, 92, WHITE, r=2)


def _tank_body(p, y, c, c2):
    p.tracks(10, 118, y + 18, 20); p.poly([(14, y + 6), (24, y - 8), (104, y - 8), (116, y + 6)], c)


def howitzer_tank(p):
    _tank_body(p, 82, OLIVE, OLIVE_D); p.bar(60, 66, 114, 18, 10, IRON); p.box(104, 16, 118, 26, DARK)
    p.poly([(30, 74), (34, 50), (84, 50), (92, 74)], OLIVE_D); p.puff(26, 34, 8)


def tanks(p):
    _tank_body(p, 82, OLIVE, OLIVE_D); p.poly([(34, 74), (42, 50), (82, 48), (92, 74)], OLIVE_D)
    p.bar(84, 60, 124, 56, 8, IRON); p.box(118, 52, 126, 64, DARK, r=1); p.box(48, 40, 62, 50, DARK, r=2)


def steam_power(p):
    p.box(14, 54, 78, 108, RUST, r=8); p.box(26, 66, 66, 96, DARK, r=4)
    for x in (34, 46, 58): p.line([(x, 72), (x, 90)], FIRE, 3, ink=False)
    p.bar(46, 54, 46, 34, 10, IRON); p.puff(46, 22, 12)
    p.box(80, 74, 118, 108, IRON, r=4); p.wheel(99, 72, 14); p.bar(78, 90, 82, 90, 6, COPPER)


def power_lines(p):
    for x, h in ((30, 24), (98, 40)):
        p.bar(x, 118, x, h, 8, WOOD); p.bar(x - 20, h + 8, x + 20, h + 8, 6, WOOD)
        for dx in (-16, 16): p.disc(x + dx, h + 3, 4, STEEL, lit=False)
    for dx in (-16, 16): p.line([(30 + dx, 30), (64 + dx * 1.1, 44), (98 + dx, 46)], COPPER, 2, ink=False)
    p.bolt(64, 86, 1.1)


def electric_mining(p):
    p.poly([(8, 86), (120, 86), (120, 120), (8, 120)], (110, 86, 64))
    p.box(22, 30, 92, 86, IRON, r=6); p.box(30, 40, 84, 60, DARK, r=3); p.poly([(46, 86), (68, 86), (57, 112)], STEEL)
    p.bolt(104, 38, 1.0)


def electric_smelting(p):
    p.box(18, 28, 96, 112, STEEL, r=6); p.box(34, 66, 80, 100, DARK, r=4)
    for r, c in ((14, ORANGE), (8, FIRE)): p.disc(57, 86, r, c, lit=False)
    p.box(30, 38, 84, 50, IRON, r=2); p.bolt(106, 38, 0.95)


def automation(p):
    p.box(30, 98, 74, 114, DARK, r=3); p.disc(52, 94, 9, IRON)
    p.bar(52, 94, 34, 50, 10, ORANGE); p.disc(34, 50, 8, IRON); p.bar(34, 50, 90, 32, 9, ORANGE); p.disc(90, 32, 7, IRON)
    p.poly([(92, 36), (110, 48), (104, 54), (88, 42)], DARK); p.poly([(86, 40), (96, 62), (88, 64), (80, 44)], DARK)
    p.box(98, 60, 114, 76, COPPER, r=2)


def logistics(p):
    pts = [(10, 92), (90, 52), (118, 66), (38, 108)]; p.poly(pts, DARK)
    for i in range(4):
        t = 0.15 + i * 0.22; x, y = 10 + (90 - 10) * t + 14, 92 + (52 - 92) * t + 7
        p.poly([(x - 7, y + 1), (x + 3, y - 6), (x + 2, y + 6)], YELLOW, lit=False)
    p.box(30, 60, 46, 76, COPPER, r=2); p.box(64, 42, 80, 58, IRON, r=2); p.plus(104, 28)


def thumpers(p):
    for r in (24, 38, 52): p.d.ellipse([(64 - r) * S, (104 - r * 0.3) * S, (64 + r) * S, (104 + r * 0.3) * S], outline=shade(ORANGE, 1)[:3] + (200,), width=3 * S)
    p.bar(64, 104, 64, 30, 12, IRON); p.box(48, 40, 80, 62, RUST, r=4); p.box(52, 18, 76, 30, DARK, r=3)
    p.puff(40, 100, 8); p.puff(90, 102, 8); p.bolt(104, 30, 0.7)


def rocketry(p):
    """Build 5: a rack of unguided rockets on a truck bed, one leaving with its trail."""
    p.box(8, 84, 92, 104, OLIVE_D, r=3); p.wheel(26, 106, 10); p.wheel(74, 106, 10)
    p.poly([(20, 84), (84, 46), (94, 60), (30, 96)], OLIVE)
    for k in range(3): p.bar(26 + k * 4, 80 - k * 7, 86 + k * 4, 46 - k * 7, 6, IRON)
    p.puff(98, 40, 7); p.line([(100, 36), (112, 18)], SMOKE, 3, ink=False); p.poly([(108, 22), (118, 8), (122, 14), (112, 26)], RED)


def repair_depot(p):
    """Build 5: an open gantry hall with a wrench, where trucks are mended for iron."""
    p.poly([(10, 112), (10, 46), (64, 22), (118, 46), (118, 112)], IRON); p.box(26, 58, 102, 112, DARK, r=2)
    p.box(38, 82, 90, 104, OLIVE, r=3); p.wheel(48, 106, 7); p.wheel(80, 106, 7)
    p.bar(70, 36, 104, 70, 7, STEEL); p.disc(70, 36, 9, STEEL, lit=False); p.disc(70, 36, 4, DARK, lit=False)


def unknown(p):
    p.disc(64, 64, 40, DARK, lit=False); p.arc(64, 52, 14, 180, 400, BONE, 7); p.line([(64, 66), (64, 76)], BONE, 7, ink=False); p.disc(64, 90, 4, BONE, lit=False)


ICONS = {f.__name__: f for f in [artillery, bigger_trucks, officers, listening, deeper_mines, ploughs, field_kit, second_gun, burners, short_guns, baskets, second_launcher,
                                 marksmen, shell_plate, stretchers, charges, smoke_tins, howitzer_tank, tanks, steam_power, power_lines, electric_mining, electric_smelting,
                                 automation, logistics, thumpers, rocketry, repair_depot, unknown]}


def main():
    war = json.load(open(os.path.join(ROOT, "data", "battle", "war.json"), encoding="utf-8"))
    wanted = [m.get("icon") for m in war["makes"] if m.get("made") == "research"]
    missing = [w for w in wanted if not w or w not in ICONS]
    if missing: sys.exit(f"make_tech_icons: no drawing for research icons {missing}: add a function and name it in ICONS")
    os.makedirs(OUT, exist_ok=True); names = list(ICONS); cols = 8; rows = (len(names) + cols - 1) // cols
    atlas = Image.new("RGBA", (cols * CELL, rows * CELL), (0, 0, 0, 0)); cells = {}
    for i, n in enumerate(names):
        p = Pen(); ICONS[n](p); im = p.done(); im.save(os.path.join(OUT, n + ".png"))
        x, y = i % cols * CELL, i // cols * CELL; atlas.alpha_composite(im, (x, y)); cells[n] = [x / atlas.width, y / atlas.height, (x + CELL) / atlas.width, (y + CELL) / atlas.height]
    atlas.save(os.path.join(OUT, "atlas.png"))
    json.dump({"_": "Made by tools/icons/make_tech_icons.py: each icon's place in atlas.png as u0, v0, u1, v1. Don't edit by hand.", "cell": CELL, "icons": cells},
              open(os.path.join(OUT, "atlas.json"), "w", encoding="utf-8", newline="\n"), indent=1)
    print(f"make_tech_icons: {len(names)} icons, atlas {atlas.width} x {atlas.height} in {OUT}")


if __name__ == "__main__":
    main()
