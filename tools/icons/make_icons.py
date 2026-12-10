"""Every icon and picture the interface draws, in one sheet (v0.1.1, A4). Drawn here from shapes (no downloads, no generation).

    python tools/icons/make_icons.py                 writes assets/ui/icons/<name>.png and assets/ui/icons/atlas.png + atlas.json
    python tools/icons/make_icons.py --check         only checks that everything has its icon or picture (writes nothing)
    python tools/icons/make_icons.py --war W --out D another war.json, another folder (for tools/test_icons.py)

What is on the sheet, by name:
  research icons   by war.json's "icon" (artillery, steelmaking, ...), 128 px
  good.<good>      every Good in src/Dirtside.Sim/WarView.cs (good.iron, good.iron_ore, good.steel), 128 px, and small.good.<good> drawn straight at 32 px for the top bar
  mark.<mark>      clock, crew, power, free
  kit.<kit>        every kit in war.json
  order.<deed>     every button of the command panel (docs/CONTRACTS.md, and any "order.x" the code names); formation.<shape> the same
  card.<what>      the rendered pictures in assets/ui/cards (tools/blender/render_cards.py, build_war.py card): card.building.<kind>,
                   card.make.<make>, card.recipe.<recipe> for the works' vehicles; stored at 256 px

THE RULE: the run stops and names what is missing if any humans building, make, kit, recipe, good or command panel order has
no icon or picture. A recipe that makes a good uses that good's icon. Add the drawing (a function below, named in its set) or the
render in the same change.

Our own look: chunky shaded objects with a dark outline and a soft drop shadow, seen a little from the side. Each icon is
drawn at 4x and shrunk, so the edges are smooth. Places are 16 px apart (8 px round each), so at the smallest of the 4 mip
levels the game uses (1/8) they are still 2 px apart; atlas.json says the gap and the levels. Needs Pillow.
"""
import json, math, os, re, sys
from PIL import Image, ImageDraw, ImageFilter

S = 4                       # drawn at this many times the size
CELL = 128                  # one icon in the atlas, in pixels
W = CELL * S
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "assets", "ui", "icons")
CARDS = os.path.join(ROOT, "assets", "ui", "cards")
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

    def done(self, size=CELL):
        im = self.im.resize((size, size), Image.LANCZOS); k = size / CELL
        a = im.split()[3]; sh = Image.new("RGBA", im.size, (0, 0, 0, 0)); sh.putalpha(a.point(lambda v: int(v * 0.55)))
        sh = sh.filter(ImageFilter.GaussianBlur(max(0.6, 2.5 * k))); out = Image.new("RGBA", im.size, (0, 0, 0, 0)); out.alpha_composite(sh, (max(1, round(3 * k)), max(1, round(4 * k)))); out.alpha_composite(im)
        return out


# ---- One function per icon. Coordinates are in a 128 x 128 square.

def artillery(p):
    p.bar(50, 72, 112, 26, 11, IRON); p.box(102, 26, 116, 36, DARK, r=2)
    p.poly([(28, 78), (70, 60), (80, 84), (36, 98)], OLIVE); p.bar(40, 86, 10, 112, 7, OLIVE_D); p.bar(60, 86, 92, 114, 7, OLIVE_D)
    p.wheel(52, 94, 18); p.box(42, 62, 66, 76, OLIVE_D, r=2)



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


def tanks(p):
    _tank_body(p, 82, OLIVE, OLIVE_D); p.poly([(34, 74), (42, 50), (82, 48), (92, 74)], OLIVE_D)
    p.bar(84, 60, 124, 56, 8, IRON); p.box(118, 52, 126, 64, DARK, r=1); p.box(48, 40, 62, 50, DARK, r=2)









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




def steelmaking(p):
    """v0.1.1 (A5): the advanced furnace's steel: a squat converter tipped, pouring white-hot metal into a blue-grey bar."""
    p.box(14, 30, 70, 92, STEEL, r=10); p.box(22, 40, 62, 56, DARK, r=4); p.box(10, 58, 74, 66, IRON, r=2)
    p.poly([(60, 34), (78, 26), (84, 36), (66, 44)], DARK); p.line([(80, 34), (88, 60)], FIRE, 5, ink=False)
    _ingot(p, 50, 78, 120, 108, STEEL_BLUE, bright=True); p.bolt(26, 104, 0.7)


# ---- Goods (v0.1.1, A4): bold and simple, they must read at 16 to 18 points.

LASER_BLUE = (90, 170, 255); STEEL_BLUE = (118, 140, 162); BRASS = (206, 164, 74); ORE = (104, 88, 76); TIN = (172, 168, 150); SHELL = (88, 104, 60)


def _ingot(p, x0, y0, x1, y1, c, bright=False):
    """A cast bar seen from the front and a little above: the top face, then the sloped front."""
    d = (y1 - y0) * 0.38; s = (x1 - x0) * 0.12
    p.poly([(x0 + s, y0), (x1 - s, y0), (x1, y0 + d), (x0, y0 + d)], shade(c, 1.25)[:3], lit=False)
    p.poly([(x0, y0 + d), (x1, y0 + d), (x1 - s * 0.4, y1), (x0 + s * 0.4, y1)], c, lit=False)
    if bright: p.line([(x0 + 3, y0 + d), (x1 - 3, y0 + d)], (236, 244, 252), 3, ink=False)


def good_iron(p):
    _ingot(p, 34, 58, 118, 92, IRON); _ingot(p, 10, 72, 94, 108, IRON); _ingot(p, 26, 34, 104, 66, shade(IRON, 1.1)[:3])


def good_copper(p):
    _ingot(p, 34, 58, 118, 92, COPPER); _ingot(p, 10, 72, 94, 108, COPPER); _ingot(p, 26, 34, 104, 66, shade(COPPER, 1.1)[:3])


def good_steel(p):
    _ingot(p, 34, 58, 118, 92, STEEL_BLUE, True); _ingot(p, 10, 72, 94, 108, STEEL_BLUE, True); _ingot(p, 26, 34, 104, 66, shade(STEEL_BLUE, 1.1)[:3], True)


def _lump(p, x, y, r, c, k=0):
    pts = [(x + math.cos(a) * r * (0.75 + 0.25 * math.sin(a * 3 + k)), y + math.sin(a) * r * (0.7 + 0.3 * math.cos(a * 2 + k))) for a in [i * math.tau / 7 for i in range(7)]]
    p.poly(pts, c)


def good_coal(p):
    # v0.1.8 round 2 (item 9): near black on the dark panels it vanished: a pale rim round the heap, the lumps a shade lighter and their glints brighter.
    lumps = ((40, 86, 26, 0), (86, 88, 24, 1.3), (62, 56, 26, 2.1))
    for x, y, r, k in lumps:
        pts = [(x + math.cos(a) * (r + 5) * (0.75 + 0.25 * math.sin(a * 3 + k)), y + math.sin(a) * (r + 5) * (0.7 + 0.3 * math.cos(a * 2 + k))) for a in [i * math.tau / 7 for i in range(7)]]
        p.d.polygon(p.p(pts), fill=(176, 172, 164, 255))
    for x, y, r, k in lumps: _lump(p, x, y, r, (66, 64, 72), k)
    for x, y in ((34, 76), (80, 80), (56, 46)): p.line([(x, y), (x + 9, y - 3)], (190, 190, 204), 3, ink=False)


def good_food(p):
    """A ration tin: a short drum with a label band and a lid."""
    p.box(26, 40, 102, 108, TIN, r=6); p.box(26, 62, 102, 88, OLIVE, r=2); p.box(48, 68, 80, 82, BONE, r=2)
    p.d.ellipse([26 * S, 30 * S, 102 * S, 50 * S], fill=shade(TIN, 1.2), outline=INK, width=OUTLINE); p.d.ellipse([36 * S, 34 * S, 92 * S, 46 * S], outline=shade(TIN, 0.75), width=3 * S)


def good_iron_ore(p):
    _lump(p, 64, 68, 56, ORE, 0.4)
    for x, y, r in ((42, 52, 9), (76, 44, 7), (86, 80, 10), (50, 90, 7), (66, 66, 6)): p.disc(x, y, r, (196, 202, 210), lit=False)


def good_cartridges(p):
    """v0.1.2 (lasers): laser cartridges in an open box: three fat square packs of pressed iron standing in it (GAME_BIBLE 8.20), each with the pressed cross
    and the narrow window glowing the rifle's blue."""
    for x in (20, 50, 80):
        p.box(x, 16, x + 28, 74, IRON, r=3)
        p.line([(x + 6, 22), (x + 22, 38)], shade(IRON, 0.7), 2, ink=False); p.line([(x + 22, 22), (x + 6, 38)], shade(IRON, 0.7), 2, ink=False)
        p.box(x + 9, 42, x + 19, 56, LASER_BLUE, r=2); p.line([(x + 12, 45), (x + 12, 53)], WHITE, 2, ink=False)
    p.box(12, 60, 116, 114, OLIVE, r=4); p.box(12, 60, 116, 70, OLIVE_D, r=2); p.box(50, 82, 78, 94, YELLOW, r=2)


def good_shells(p):
    """v0.1.6 (shells): one Drum shell standing, as the round seen in flight (GAME_BIBLE 8.26, tools/blender/war/build_rounds.py): a black iron body, the copper driving
    band near its base, the orange band at the shoulder, a blunt ogive and the steel nose fuze."""
    body = (48, 50, 54)
    p.box(44, 44, 84, 118, body, r=3); p.box(42, 98, 86, 107, COPPER, r=1); p.box(44, 52, 84, 60, ORANGE, r=1)
    p.poly([(44, 46), (47, 32), (54, 22), (60, 19), (68, 19), (74, 22), (81, 32), (84, 46)], body); p.poly([(58, 21), (60, 9), (68, 9), (70, 21)], STEEL)


def good_rockets(p):
    """One rocket, nose up and to the right: a grey tube, an orange nose, three fins."""
    p.poly([(14, 112), (8, 96), (30, 98)], DARK); p.poly([(14, 112), (30, 118), (28, 96)], DARK)
    p.bar(20, 106, 96, 30, 16, IRON); p.poly([(90, 24), (118, 8), (104, 38)], ORANGE); p.line([(36, 92), (46, 82)], RED, 3, ink=False)


def good_howitzer(p):
    """A field howitzer from the side, small: a long barrel on a shield and one wheel."""
    p.bar(36, 74, 120, 36, 12, IRON); p.box(110, 32, 124, 42, DARK, r=2); p.poly([(30, 56), (64, 50), (68, 88), (34, 92)], OLIVE)
    p.bar(40, 92, 6, 116, 8, OLIVE_D); p.wheel(54, 96, 20)


def good_mortar(p):
    """A mortar: a short fat tube on a baseplate, held up by a bipod."""
    p.poly([(14, 110), (60, 98), (72, 112), (24, 120)], DARK); p.bar(40, 104, 92, 22, 18, IRON); p.disc(92, 22, 9, DARK, lit=False)
    p.bar(76, 54, 96, 112, 5, OLIVE_D); p.bar(76, 54, 62, 112, 5, OLIVE_D); p.box(68, 50, 86, 60, OLIVE, r=2)


GOODS = {f.__name__[5:]: f for f in [good_cartridges, good_shells, good_iron, good_copper, good_coal, good_food, good_howitzer, good_mortar, good_iron_ore, good_rockets, good_steel]}


# ---- Marks: what goes in a price besides goods.

def mark_clock(p):
    p.disc(64, 66, 48, BONE, lit=False); p.ring(64, 66, 42, DARK, 3)
    for i in range(12): a = math.radians(i * 30); p.line([(64 + math.sin(a) * 34, 66 - math.cos(a) * 34), (64 + math.sin(a) * 40, 66 - math.cos(a) * 40)], DARK, 3, ink=False)
    p.line([(64, 66), (64, 34)], DARK, 6, ink=False); p.line([(64, 66), (86, 78)], DARK, 6, ink=False); p.disc(64, 66, 6, ORANGE, lit=False)


def mark_crew(p):
    """A worker, head and shoulders, in his cap."""
    p.poly([(18, 124), (24, 92), (46, 78), (82, 78), (104, 92), (110, 124)], OLIVE); p.box(54, 70, 74, 84, BONE, r=3)
    p.disc(64, 50, 24, BONE); p.poly([(36, 46), (40, 26), (64, 18), (88, 26), (92, 46)], OLIVE_D); p.box(30, 42, 98, 50, OLIVE_D, r=2)



def mark_free(p):
    """A price tag with a green tick."""
    p.poly([(24, 40), (84, 20), (116, 70), (56, 118), (12, 86)], BONE); p.disc(40, 52, 7, DARK, lit=False)
    p.line([(48, 76), (64, 92), (96, 52)], GREEN, 9)


MARKS = {f.__name__[5:]: f for f in [mark_clock, mark_crew, mark_free]}


# ---- Kits: the gear itself, as it is fitted to a squad (the research that opens it shows the same gear).

def kit_gun(p):
    _gun(p, 60); p.bar(52, 74, 40, 112, 4, DARK); p.bar(64, 74, 76, 112, 4, DARK)
    for i in range(7): p.box(26 + i * 6, 70 + i * 4, 32 + i * 6, 78 + i * 4, BRASS, r=1)


def kit_launcher(p):
    p.bar(14, 86, 110, 40, 16, OLIVE); p.bar(100, 44, 120, 34, 10, RUST); p.poly([(118, 30), (126, 33), (120, 40)], RED)
    p.box(50, 70, 60, 92, DARK, r=2); p.box(30, 80, 42, 96, DARK, r=2)


KITS = {"kit_gun": kit_gun, "kit_burner": burners, "kit_short_guns": short_guns, "kit_basket": baskets, "kit_launcher": kit_launcher, "kit_marksman": marksmen,
        "kit_plate": shell_plate, "kit_stretcher": stretchers, "kit_charges": charges, "kit_smoke": smoke_tins}


# ---- The command panel's buttons (docs/CONTRACTS.md): an icon beside the word, so they read alike in every panel.

GO = (150, 190, 90); HOT = (220, 70, 40)


def _arrow(p, x0, y0, x1, y1, c, w=14, head=26):
    a = math.atan2(y1 - y0, x1 - x0); bx, by = x1 - math.cos(a) * head, y1 - math.sin(a) * head
    p.bar(x0, y0, bx, by, w, c); n = (-math.sin(a), math.cos(a))
    p.poly([(x1, y1), (bx + n[0] * head * 0.7, by + n[1] * head * 0.7), (bx - n[0] * head * 0.7, by - n[1] * head * 0.7)], c)


def _ground(p, y=110):
    p.poly([(8, y), (120, y), (120, y + 10), (8, y + 10)], (110, 86, 64), lit=False)


def order_move(p):
    _ground(p); _arrow(p, 16, 96, 108, 30, GO)


def order_attack(p):
    _ground(p); _arrow(p, 12, 98, 92, 42, HOT)
    for a in range(0, 360, 45): r = math.radians(a); p.line([(104 + math.cos(r) * 8, 28 + math.sin(r) * 8), (104 + math.cos(r) * 20, 28 + math.sin(r) * 20)], FIRE, 4)


def order_stop(p):
    pts = [(64 + math.cos(math.radians(22.5 + i * 45)) * 50, 64 + math.sin(math.radians(22.5 + i * 45)) * 50) for i in range(8)]
    p.poly(pts, RED); p.box(34, 56, 94, 72, WHITE, r=3)


def order_hold(p):
    """Hold the ground: a stake driven in, a ring round its foot."""
    _ground(p, 100); p.d.ellipse([22 * S, 92 * S, 106 * S, 112 * S], outline=shade(YELLOW, 1), width=5 * S)
    p.bar(64, 104, 64, 20, 12, WOOD); p.poly([(64, 18), (100, 30), (64, 44)], YELLOW)


def order_holdfire(p):
    p.bar(14, 82, 110, 52, 8, DARK); p.poly([(14, 78), (6, 98), (32, 92), (36, 80)], WOOD); p.box(52, 60, 70, 72, WOOD, r=2)
    p.ring(64, 64, 50, RED, 7); p.line([(30, 30), (98, 98)], RED, 7, ink=False)


def order_patrol(p):
    p.arc(64, 64, 38, 200, 340, GO, 11); p.arc(64, 64, 38, 20, 160, GO, 11)
    p.poly([(98, 46), (118, 64), (88, 70)], GO); p.poly([(30, 82), (10, 64), (40, 58)], GO)


def order_back(p):
    for k, x in enumerate((70, 98)): p.poly([(x, 24), (x - 34, 64), (x, 104), (x - 14, 104), (x - 48, 64), (x - 14, 24)], YELLOW if k else BONE)


def order_trench(p):
    """A trench cut into the ground, sandbags along its lip."""
    p.poly([(6, 58), (40, 58), (48, 104), (80, 104), (88, 58), (122, 58), (122, 122), (6, 122)], (110, 86, 64))
    p.poly([(40, 58), (88, 58), (80, 104), (48, 104)], (52, 40, 30), lit=False)
    for x in (8, 26, 92, 110): p.box(x, 44, x + 18, 58, (170, 150, 104), r=5)


def order_build(p):
    """A hammer over a block."""
    p.box(16, 84, 84, 116, (150, 140, 124), r=2); p.bar(46, 110, 96, 32, 10, WOOD); p.poly([(70, 20), (104, 6), (120, 30), (86, 46)], IRON)


def order_join(p):
    _arrow(p, 12, 26, 58, 60, GO, 10, 18); _arrow(p, 12, 102, 58, 68, GO, 10, 18); p.disc(84, 64, 22, BONE)


def order_part(p):
    p.disc(36, 64, 22, BONE); _arrow(p, 62, 56, 112, 22, GO, 10, 18); _arrow(p, 62, 72, 112, 106, GO, 10, 18)


def order_commander(p):
    """The commander takes the squad: a star in a ring."""
    p.disc(64, 64, 50, OLIVE_D, lit=False)
    star = [(64 + math.cos(math.radians(-90 + i * 36)) * (36 if i % 2 == 0 else 15), 66 + math.sin(math.radians(-90 + i * 36)) * (36 if i % 2 == 0 else 15)) for i in range(10)]
    p.poly(star, YELLOW)


def order_deconstruct(p):
    """A wall taken apart: blocks, one coming off, and a bar levering it."""
    for x, y in ((10, 92), (44, 92), (78, 92), (26, 66), (60, 66)): p.box(x, y, x + 32, y + 24, (150, 140, 124), r=2)
    p.poly([(84, 40), (114, 30), (120, 52), (92, 62)], (150, 140, 124)); p.bar(56, 74, 112, 14, 7, RUST)


def order_unload(p):
    """A crate coming down off a truck's bed."""
    p.box(6, 80, 74, 96, OLIVE_D); p.wheel(22, 100, 10); p.wheel(60, 100, 10)
    p.box(26, 46, 56, 76, WOOD, r=2); _arrow(p, 96, 20, 96, 110, YELLOW, 12, 22)



def order_firemission(p):
    """The Sower's rockets: a ripple leaving the rack in an arc."""
    p.box(4, 100, 60, 118, OLIVE_D, r=3); p.poly([(10, 100), (46, 70), (58, 82), (22, 108)], OLIVE)
    for k in range(2): p.line([(46 + k * 10, 74 - k * 4), (76 + k * 12, 44 - k * 10)], SMOKE, 7, ink=False)
    for x, y in ((80, 40), (100, 26)): p.bar(x - 10, y + 10, x + 10, y - 10, 9, IRON); p.poly([(x + 8, y - 12), (x + 20, y - 22), (x + 14, y - 6)], RED)


def order_fire(p):
    """A gun's shell in its arc, landing in a burst."""
    p.bar(6, 118, 40, 84, 14, IRON); p.wheel(18, 112, 10)
    for i in range(1, 6): t = i / 6; x = 40 + t * 62; y = 80 - math.sin(t * math.pi) * 62 + t * 22; p.disc(x, y, 6, BONE, lit=False)
    p.disc(108, 104, 13, FIRE, lit=False)
    for a in range(0, 360, 40): r = math.radians(a); p.line([(108 + math.cos(r) * 12, 104 + math.sin(r) * 12), (108 + math.cos(r) * 24, 104 + math.sin(r) * 24)], ORANGE, 6)


def _men(p, pts):
    for x, y in pts: p.disc(x, y, 12, BONE)


def formation_line(p): _men(p, [(16 + i * 24, 64) for i in range(5)])
def formation_loose(p): _men(p, [(20, 30), (60, 62), (100, 26), (106, 92), (24, 98), (64, 108)])
def formation_column(p): _men(p, [(64, 16 + i * 24) for i in range(5)])
def formation_ring(p): _men(p, [(64 + math.cos(i * math.tau / 7) * 44, 64 + math.sin(i * math.tau / 7) * 44) for i in range(7)])
def formation_auto(p):
    """They pick their own shape: a few men and a turning arrow round them."""
    p.arc(64, 64, 50, 200, 330, GO, 9); p.poly([(104, 30), (120, 56), (92, 52)], GO); _men(p, [(46, 52), (82, 52), (64, 84)])


ORDERS = {f.__name__.replace("_", ".", 1): f for f in [order_move, order_attack, order_stop, order_hold, order_holdfire, order_patrol, order_back, order_trench, order_build,
                                                     order_join, order_part, order_commander, order_deconstruct, order_unload, order_firemission, order_fire,
                                                     formation_line, formation_loose, formation_column, formation_ring, formation_auto]}


ICONS = {f.__name__: f for f in [artillery, officers, listening, deeper_mines, ploughs, field_kit, second_gun, burners, short_guns, baskets, second_launcher,
                                 marksmen, shell_plate, stretchers, charges, smoke_tins, tanks, rocketry, repair_depot, steelmaking, unknown]}

PICTURE = 256   # a card picture on the sheet
SMALL = 32      # a good drawn straight for the top bar
GAP = 16        # between places; 8 round each, so 2 px at the smallest level
LEVELS = 4      # the most mip levels the game makes of the sheet (full, 1/2, 1/4, 1/8)
SIZES = ((2048, 2048), (4096, 2048), (4096, 4096))


def snake(name):
    """IronOre -> iron_ore."""
    return "".join(("_" + c.lower()) if c.isupper() and i else c.lower() for i, c in enumerate(name))


def goods_in_code():
    """Every Good but None, from the enum in src/Dirtside.Sim/WarView.cs, so a new good is caught by the rule."""
    src = open(os.path.join(ROOT, "src", "Dirtside.Sim", "WarView.cs"), encoding="utf-8").read()
    m = re.search(r"enum Good\s*:\s*byte\s*\{([^}]*)\}", src)
    if not m: sys.exit("make_icons: can't find enum Good in src/Dirtside.Sim/WarView.cs")
    return [snake(n.strip().split("=")[0].strip()) for n in m.group(1).split(",") if n.strip() and n.strip() != "None"]


def orders_in_use():
    """Every command panel button: the table in docs/CONTRACTS.md, and any "order.x" or "formation.x" the code names."""
    names = set()
    try: names |= set(re.findall(r"`((?:order|formation)\.[a-z_]+)`", open(os.path.join(ROOT, "docs", "CONTRACTS.md"), encoding="utf-8").read()))
    except OSError: pass
    for d, _, files in os.walk(os.path.join(ROOT, "src", "Dirtside")):
        for f in files:
            if f.endswith(".cs"): names |= set(re.findall(r"\"((?:order|formation)\.[a-z_]+)\"", open(os.path.join(d, f), encoding="utf-8").read()))
    names.discard("formation.shape"); return sorted(names)


def wanted(war):
    """What the rule asks for: name on the sheet -> what it is, for the message."""
    want = {}
    humans = {b["name"] for b in war["buildings"] if b.get("side") == "humans"}
    for m in war["makes"]:
        if m.get("made") == "research": want[m.get("icon") or "?" + m["name"]] = f"research {m['name']}"
        elif m.get("at") in humans: want["card.make." + m["name"]] = f"make {m['name']}"
    for b in war["buildings"]:
        if b.get("side") == "humans": want["card.building." + b["name"]] = f"building {b['name']}"
    for r in war["recipes"]:
        if r.get("makes", "none") == "none": want["card.recipe." + r["name"]] = f"recipe {r['name']}"
        else: want["good." + r["makes"]] = f"recipe {r['name']}"
    for k in war["kits"]: want["kit." + k["name"]] = f"kit {k['name']}"
    for c in war.get("calls", []): want["call." + c["name"]] = f"call {c['name']}"  # v0.3.2 (v032-orbit): every call from orbit has its tile picture
    for g in goods_in_code(): want["good." + g] = f"good {g}"
    for k in MARKS: want["mark." + k] = f"mark {k}"
    for o in orders_in_use(): want[o] = f"button {o}"
    # v0.2.1 (v021-bugui): the bug player's screen. The bugs' buildings that may be grown (and the Great Comb, for the field book), the household make, every lesson of
    # hive.json and every shell of bodies.json (the household's seams among them; tactics.json household.seams).
    for b in war["buildings"]:
        if b.get("side") == "bugs" and (b.get("canBuild") or b.get("does") == "headquarters"): want["card.building." + b["name"]] = f"bug building {b['name']}"
    for m in war["makes"]:
        if m.get("made") == "nest": want["card.make." + m["name"]] = f"bug make {m['name']}"
    data = os.path.join(ROOT, "data", "battle")
    try:
        for l in json.load(open(os.path.join(data, "hive.json"), encoding="utf-8"))["hive"].get("lessons", []): want["lesson." + l["name"]] = f"lesson {l['name']}"
        shells = {s["name"] for s in json.load(open(os.path.join(data, "bodies.json"), encoding="utf-8")).get("shells", [])}
        shells |= set(json.load(open(os.path.join(data, "tactics.json"), encoding="utf-8"))["household"].get("seams", []))
        for s in sorted(shells): want["shell." + s] = f"shell {s}"
    except (OSError, KeyError, ValueError) as e: sys.exit(f"make_icons: can't read the bug data for the bug player's icons: {e}")
    return want


def drawn():
    """Every drawn icon by its name on the sheet."""
    out = dict(ICONS)
    for k, f in GOODS.items(): out["good." + k] = f
    for k, f in MARKS.items(): out["mark." + k] = f
    for k, f in KITS.items(): out["kit." + k] = f
    out.update(ORDERS)
    for n, f in v012_icons().items():
        if n in out: sys.exit(f"make_icons: {n} from tools/icons/v012 is drawn here already")
        out[n] = f
    return out


# ---- v0.1.2 (C0): each track draws its own icons in tools/icons/v012/<track>.py. A module there defines icons(k), k being this module (its Pen helpers and colours),
# and returns {sheet name: drawer}, e.g. {"order.entrench": entrench}. Every module in the folder is loaded; a name drawn twice stops the run.
def v012_icons():
    import importlib.util
    folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "v012"); out = {}
    if not os.path.isdir(folder): return out
    for f in sorted(os.listdir(folder)):
        if not f.endswith(".py") or f.startswith("_"): continue
        spec = importlib.util.spec_from_file_location("v012_" + f[:-3], os.path.join(folder, f)); mod = importlib.util.module_from_spec(spec); spec.loader.exec_module(mod)
        for n, fn in (mod.icons(sys.modules[__name__]) if hasattr(mod, "icons") else {}).items():
            if n in out: sys.exit(f"make_icons: {n} is drawn twice in tools/icons/v012")
            out[n] = fn
    return out


def pictures(folder):
    """The rendered card pictures: card.<file name> for every PNG in assets/ui/cards (building.mine.png is card.building.mine)."""
    if not os.path.isdir(folder): return {}
    return {"card." + f[:-4]: os.path.join(folder, f) for f in sorted(os.listdir(folder)) if f.endswith(".png")}


def missing(war, cards_folder):
    have = set(drawn()) | set(pictures(cards_folder)); return {n: why for n, why in wanted(war).items() if n not in have}


def cut_out(path):
    """A render to a square of PICTURE px: cropped to what isn't clear, centred, a small margin."""
    im = Image.open(path).convert("RGBA"); box = im.split()[3].point(lambda v: 255 if v > 8 else 0).getbbox()
    if box: im = im.crop(box)
    room = PICTURE - 12; k = min(room / im.width, room / im.height); im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    out = Image.new("RGBA", (PICTURE, PICTURE), (0, 0, 0, 0)); out.alpha_composite(im, ((PICTURE - im.width) // 2, (PICTURE - im.height) // 2)); return out


def pack(items):
    """Shelves, tallest first, on the smallest sheet that holds them all. Each place is GAP/2 in from its cell on every side; cells start on multiples of 8."""
    items = sorted(items, key=lambda it: (-it[1].height, it[0]))
    for w, h in SIZES:
        x = y = 0; row = 0; at = {}
        for name, im in items:
            cw, ch = im.width + GAP, im.height + GAP
            if x + cw > w: x = 0; y += row; row = 0
            if y + ch > h: break
            at[name] = (x + GAP // 2, y + GAP // 2); x += cw; row = max(row, ch)
        if len(at) == len(items): return (w, h), at
    sys.exit(f"make_icons: {len(items)} pictures don't fit a {SIZES[-1][0]} x {SIZES[-1][1]} sheet")


def main(argv=None):
    a = sys.argv[1:] if argv is None else argv
    opt = lambda k, d: a[a.index(k) + 1] if k in a else d
    war_path = opt("--war", os.path.join(ROOT, "data", "battle", "war.json")); out = opt("--out", OUT); cards = opt("--cards", CARDS)
    war = json.load(open(war_path, encoding="utf-8")); gone = missing(war, cards)
    if gone:
        print("make_icons: these have no icon or picture (THE RULE: draw it here, or render it with tools/blender/render_cards.py or build_war.py card):", file=sys.stderr)
        for n, why in sorted(gone.items()): print(f"  {n}  ({why})", file=sys.stderr)
        sys.exit(1)
    if "--check" in a: print(f"make_icons: everything has its icon or picture ({len(wanted(war))} names)"); return
    os.makedirs(out, exist_ok=True); items = []
    for n, f in drawn().items():
        p = Pen(); f(p); im = p.done(); im.save(os.path.join(out, n + ".png")); items.append((n, im))
        if n.startswith("good."): p = Pen(); f(p); items.append(("small." + n, p.done(SMALL)))
    for n, path in pictures(cards).items(): items.append((n, cut_out(path)))
    (w, h), at = pack(items); atlas = Image.new("RGBA", (w, h), (0, 0, 0, 0)); places = {}
    for n, im in items:
        x, y = at[n]; atlas.alpha_composite(im, (x, y)); places[n] = [x / w, y / h, (x + im.width) / w, (y + im.height) / h]
    atlas.save(os.path.join(out, "atlas.png"))
    json.dump({"_": "Made by tools/icons/make_icons.py: each picture's place in atlas.png as u0, v0, u1, v1. Don't edit by hand.", "width": w, "height": h, "gap": GAP, "levels": LEVELS,
               "cell": CELL, "picture": PICTURE, "icons": dict(sorted(places.items()))}, open(os.path.join(out, "atlas.json"), "w", encoding="utf-8", newline="\n"), indent=1)
    print(f"make_icons: {len(items)} on the sheet ({len(pictures(cards))} card pictures), {w} x {h} in {out}")


if __name__ == "__main__":
    main()
