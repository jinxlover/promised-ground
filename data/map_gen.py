"""Semi-random planet maps for Dirtside. Run: python data/map_gen.py [how many seeds]
Same seed, same map. A layout that breaks a fairness rule is thrown away and the next try for that seed is used.
This proves the RULES (distances, starting pools, fairness). It is not terrain art."""
import random, math, sys, json
from collections import Counter, defaultdict
from statistics import mean
KM, CELL = 32, 4; N = KM // CELL                      # 8 x 8 districts of 4 km
LOOKS = ["Farmland", "Grassland", "Dead forest", "Wetland", "Stone fields", "Dark hills", "Desert", "Jungle", "Snow", "Volcanic"]   # LOOKS ONLY: no effect on resources, research, building or fighting
#               chance in each 4 km district, amount, nothing nearer than this many km to a start
ORES = {"Iron ore": (.25, 30000, 2.5), "Copper ore": (.21, 30000, 2.5), "Coal": (.20, 30000, 2.5), "Stone": (.17, 28000, 2.5), "Barrow earth": (.27, 32000, 2.5), "Crude": (.17, 90000, 9), "Heavy ore": (.16, 30000, 14)}
ADVANCED = {"Crude", "Heavy ore"}                        # kept far from the HUMAN start, so nobody needs them, or trains, early
LIVING = {"Barrow earth"}
HUMAN_POOL = {"Iron ore": 90000, "Copper ore": 50000, "Coal": 50000, "Stone": 50000}     # all within 0.8 km, with water, trees and fields
BUG_POOL = {"Barrow earth": 45000}                                                       # around the great court, with garden ground
dist = lambda a, b: math.hypot(a[0] - b[0], a[1] - b[1])

def attempt(rng):
    side = rng.randrange(4); u, v = rng.uniform(5, KM - 5), rng.uniform(2.5, 5)
    human = [(u, v), (u, KM - v), (v, u), (KM - v, u)][side]
    for _ in range(200):                                # the great court
        court = (rng.uniform(4, KM - 4), rng.uniform(4, KM - 4))
        if 15 <= dist(human, court) <= 22: break
    else: return None
    centres = [(rng.uniform(0, KM), rng.uniform(0, KM)) for _ in LOOKS]; names = LOOKS[:]; rng.shuffle(names)
    grid = {(x, y): names[min(range(len(names)), key=lambda i: dist(((x + .5) * CELL, (y + .5) * CELL), centres[i]) + rng.uniform(0, 1.5))] for x in range(N) for y in range(N)}
    patches = []                                        # (thing, x, y, amount, why)
    def near(o, lo, hi):
        for _ in range(200):
            a, r = rng.uniform(0, 2 * math.pi), rng.uniform(lo, hi); p = (o[0] + r * math.cos(a), o[1] + r * math.sin(a))
            if .2 < p[0] < KM - .2 and .2 < p[1] < KM - .2: return p
    for pool, o in ((HUMAN_POOL, human), (BUG_POOL, court)):
        for t, q in pool.items(): patches.append((t, *near(o, .2, .8), q * rng.uniform(.9, 1.1), "start"))
    hills = near(human, 1.2, 2.0); patches.append(("Barrow earth", *hills, 14000 * rng.uniform(.9, 1.1), "hills"))     # the first rich ground
    for x in range(N):
        for y in range(N):
            for t, (chance, amount, clear) in ORES.items():
                if rng.random() > chance: continue
                p = ((x + rng.uniform(.05, .95)) * CELL, (y + rng.uniform(.05, .95)) * CELL); d = min(dist(p, human), dist(p, court))
                if (dist(p, human) if t in ADVANCED else d) >= clear and d >= 2.5: patches.append((t, *p, amount * rng.uniform(.6, 1.5) * (1 + d / 6) ** 1.2, "wild"))
    return dict(human=human, court=court, hills=hills, grid=grid, patches=patches)

def wild(m, o, r, kind=None): return [p for p in m["patches"] if p[4] == "wild" and dist(p[1:3], o) <= r and (kind is None or (p[0] in LIVING) == kind)]
def nearest(m, o, t): return min((dist(p[1:3], o) for p in m["patches"] if p[0] == t and p[4] == "wild"), default=99)
def sites(m, reach=2.5, apart=5):
    """places worth a colony: the richest mixes, greedily, never two close together"""
    out = [(m["human"], {p[0] for p in m["patches"] if dist(p[1:3], m["human"]) <= reach})]; c = [p[1:3] for p in m["patches"] if p[4] == "wild"]
    mix = {o: {p[0] for p in m["patches"] if dist(p[1:3], o) <= reach} for o in c}
    while True:
        seen = set().union(*(s for _, s in out)); ok = [o for o in c if all(dist(o, q) >= apart for q, _ in out) and dist(o, m["court"]) > 5]
        if not ok or len(out) == 9: return out
        o = max(ok, key=lambda o: 3 * len(mix[o] - seen) + len(mix[o]) - .22 * min(dist(o, q) for q, _ in out)); out.append((o, mix[o]))
def judge(m):
    h, b = m["human"], m["court"]; eh, eb = sum(p[3] for p in wild(m, h, 9, False)), sum(p[3] for p in wild(m, b, 9, True))
    if eh < 230000 or eb < 80000: return "poor first expansion for one side"
    if not 1.6 <= eh / eb <= 6.5: return "one side expands far more easily"        # humans need four common things, bugs one, so about 3.5 to 1 is level
    if nearest(m, h, "Iron ore") > 8: return "no second iron near the humans"
    if max(nearest(m, h, t) for t in ("Copper ore", "Coal", "Stone")) > 12: return "more of a basic ore is too far for the humans"
    if nearest(m, b, "Barrow earth") > 8: return "no second barrow near the bugs"
    if nearest(m, h, "Crude") > 15: return "crude too far for the humans"
    if not 14 <= nearest(m, h, "Heavy ore") <= 21: return "heavy ore too far for the humans"
    return None
def make(seed):
    why = Counter()
    for k in range(4000):
        m = attempt(random.Random(seed * 100003 + k))
        w = "could not place everything" if m is None else judge(m)
        if w is None: m["tries"] = k + 1; return m, why
        why[w] += 1
    raise SystemExit("seed %d never gave a fair map: %s" % (seed, why))

if __name__ == "__main__":
    n = int(sys.argv[1]) if len(sys.argv) > 1 else 300; why, S, first, iron = Counter(), defaultdict(list), Counter(), []
    for s in range(1, n + 1):
        m, w = make(s); why += w; h, b = m["human"], m["court"]; assert make(s)[0]["patches"] == m["patches"] if s <= 5 else True
        S["tries"].append(m["tries"]); S["court km"].append(dist(h, b)); S["hills km"].append(dist(h, m["hills"])); S["patches"].append(len(m["patches"]))
        S["human/bug first expansion"].append(sum(p[3] for p in wild(m, h, 9, False)) / sum(p[3] for p in wild(m, b, 9, True)))
        for t in ORES: S["humans to more " + t].append(nearest(m, h, t))
        S["bugs to more Barrow earth"].append(nearest(m, b, "Barrow earth")); z = sites(m)
        for o, s in z[1:]: S["kinds in reach of a colony"].append(len(s)); first[len(s)] += 1
        seen, k = set(), 0
        for o, s in z:
            seen |= s; k += 1
            if len(seen) == len(ORES): break
        S["colonies needed for all 7"].append(k); S["most any single colony has"].append(max(len(s) for _, s in z[1:]))
        for p in m["patches"]:
            if p[0] == "Iron ore": S["iron near" if min(dist(p[1:3], h), dist(p[1:3], b)) < 8 else "iron far"].append(p[3])
    print(n, "seeds, all fair. Thrown away first:", dict(why.most_common()))
    for k, v in S.items(): print("  %-28s average %8.1f   lowest %8.1f   highest %8.1f" % (k, mean(v), min(v), max(v)))
    print("  how many of the 7 kinds a colony can reach:", dict(sorted(first.items())))
    try:
        from PIL import Image, ImageDraw, ImageFont
    except ImportError: raise SystemExit
    COL = dict(zip(LOOKS, ["#c9a45c", "#9db66b", "#9a958c", "#7fa9b0", "#a58a74", "#77748c", "#dfc98a", "#5f9466", "#e6ebee", "#8c5a50"]))
    OC = {"Iron ore": "#2f5fa8", "Copper ore": "#d8651b", "Coal": "#111111", "Stone": "#ffffff", "Barrow earth": "#b0179a", "Crude": "#00c2b8", "Heavy ore": "#f2e200"}
    W, T = 620, 46; f = lambda z: ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", z); im = Image.new("RGB", (W * 4 + 50, W + T + 120), "#e6ddd2"); d = ImageDraw.Draw(im)
    for i, s in enumerate((1, 2, 3, 4)):
        m, _ = make(s); ox, oy, z = 10 + i * (W + 10), T, W / KM
        for (x, y), c in m["grid"].items(): d.rectangle([ox + x * CELL * z, oy + y * CELL * z, ox + (x + 1) * CELL * z, oy + (y + 1) * CELL * z], fill=COL[c])
        for t, x, y, q, w in m["patches"]:
            r = 3 + (q / 12000) ** .5 * 1.7; d.ellipse([ox + x * z - r, oy + y * z - r, ox + x * z + r, oy + y * z + r], fill=OC[t], outline="#2b211b")
        for p, l in ((m["human"], "US"), (m["court"], "COURT")):
            X, Y = ox + p[0] * z, oy + p[1] * z; d.ellipse([X - 15, Y - 15, X + 15, Y + 15], outline="#b01010", width=5); d.text((X, Y - 28), l, font=f(19), fill="#000", anchor="mm", stroke_width=4, stroke_fill="#fff")
        d.text((ox, 12), "Seed %d: %.0f km apart" % (s, dist(m["human"], m["court"])), font=f(22), fill="#2b211b")
    for i, (c, k) in enumerate(OC.items()): X = 14 + i * 350; d.ellipse([X, oy + W + 16, X + 22, oy + W + 38], fill=k, outline="#2b211b"); d.text((X + 32, oy + W + 17), c, font=f(21), fill="#2b211b")
    d.text((14, oy + W + 58), "Background colours are only how the land looks. They change nothing else. Bigger dots are richer patches.", font=f(21), fill="#2b211b"); im.save("docs/map_examples.png")
