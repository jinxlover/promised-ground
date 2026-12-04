"""Railways and promises, tested on real generated maps. Run after map_gen.py: python data/trade_sim.py
Takes a year-three economy, spreads it over six colonies on a generated planet, lays the shortest track that joins them,
works out the trains, then cuts the busiest line and watches the stores."""
import json, math, importlib.util as U
from collections import defaultdict
from statistics import mean
s = U.spec_from_file_location("map_gen", "data/map_gen.py"); M = U.module_from_spec(s); s.loader.exec_module(M)
DAY, SPEED, STOP = 2400, 20.0, 120                    # seconds; metres a second; seconds at each station
WAGON, TANK, CARS = 500, 2500, 4                        # what one goods wagon holds, one tank wagon, wagons to a train
NEED = json.load(open("data/goals.json"))["Year three"]   # raw materials a day
LIQ = {"Crude"}; REFINED = .6                         # works beside the mine send about six tenths of the bulk on
def plan(seed, n=6):
    m, _ = M.make(seed); z = M.sites(m)[:n]; P = [o for o, _ in z]; link = {}; inn = {0}                  # shortest joined track: nearest next
    while len(inn) < len(P):
        d, a, b = min((M.dist(P[a], P[b]) * 1.15, a, b) for a in inn for b in range(len(P)) if b not in inn); link[b] = (a, d); inn.add(b)     # track bends, so 15% longer
    def path(i):
        out = []
        while i: out.append(i); i = link[i][0]
        return out
    flow = defaultdict(float); liq = defaultdict(float); ships = 0; missing = []
    for r, q in NEED.items():
        if r in ("Water", "Grain", "Flax", "Timber"): continue
        have = [i for i in range(1, len(P)) if r in z[i][1]]; near = r in z[0][1]
        if not have and not near: missing.append(r); continue
        share = (q * .65 if near else q) / max(1, len(have))                    # the old home patch still gives a third while it lasts
        for i in have:
            for e in path(i): (liq if r in LIQ else flow)[e] += share * (1 if r in LIQ else REFINED)
            ships += share * (1 if r in LIQ else REFINED)
    back = .25 * ships / (len(P) - 1)                                            # food, parts, rounds and people going the other way
    trains = 0; load = {}
    for e, (a, km) in link.items():
        runs = flow[e] / (WAGON * CARS) + liq[e] / (TANK * CARS) + back / (WAGON * CARS) * .5; cyc = 2 * (km * 1000 / SPEED + STOP); trains += runs * cyc / DAY; load[e] = runs
    return dict(track=sum(k for _, k in link.values()), longest=max(k for _, k in link.values()), trains=trains, busiest=max(load.values()), missing=missing, kinds=[len(k) for _, k in z], ships=ships, hops=max(len(path(i)) for i in range(1, len(P))))
def full(seed):
    global NEED
    keep = NEED; NEED = json.load(open("data/goals.json"))["A full planet"]; r = plan(seed, 9); NEED = keep; return r
def cut(days_store, cut_days, reserve=1.4):
    """a promise keeps days_store in hand; the line is cut on day 10; trains can catch up at `reserve` times normal. Returns lowest store and day it is whole again"""
    st, low, whole = days_store, days_store, None
    for h in range(10 * 24, 60 * 24):
        d = h / 24; st -= 1 / 24
        if not 10 <= d < 10 + cut_days: st = min(days_store, st + reserve / 24)
        low = min(low, st)
        if d >= 10 + cut_days and whole is None and st >= days_store - .05: whole = d - 10 - cut_days
        st = max(st, 0)
    return max(low, 0), whole
R = [plan(k) for k in range(1, 201)]; A = lambda k: "average %.1f, from %.1f to %.1f" % (mean(r[k] for r in R), min(r[k] for r in R), max(r[k] for r in R))
print("200 planets, six colonies, %d raw a day" % sum(NEED.values())); ok = [r for r in R if not r["missing"]]
print("six colonies reach every resource on %d%% of planets; resources each can reach: %.1f of 7" % (100 * len(ok) / len(R), mean(mean(r["kinds"][1:]) for r in R)))
for k, n in (("track", "track km"), ("longest", "longest single line km"), ("trains", "trains needed, all working"), ("busiest", "trains a day on the busiest line")): print(" ", n + ":", A(k))
print("  goods moved a day:", round(mean(r["ships"] for r in R)), "| track pieces for the whole web:", round(mean(r["track"] for r in R) * 100))
F = [full(k) for k in range(1, 101)]; print("a full planet, nine colonies: trains %.0f, on the busiest line %.0f a day, track %.0f km" % tuple(mean(r[k] for r in F) for k in ("trains", "busiest", "track")))
out = []
for st in (2, 4, 8):
    row = [cut(st, c) for c in (1, 3, 6)]; out.append((st, row)); print("  keep %d days in store: " % st + "; ".join("cut %d days -> lowest %.1f, whole again after %s days" % (c, lo, "%.0f" % w if w is not None else "?") for c, (lo, w) in zip((1, 3, 6), row)))
json.dump(dict(track=mean(r["track"] for r in R), trains=mean(r["trains"] for r in R), busiest=mean(r["busiest"] for r in R), ships=mean(r["ships"] for r in R)), open("data/trade.json", "w"), indent=1)
