"""Research tree for Dirtside. Run after build_recipes.py: python data/build_research.py
Every material can be anywhere, so studies go by stage, not by place. Checks that every recipe is unlocked exactly once and that
the tree can be finished whatever order materials are found in. Writes data/research.json and docs/design/RESEARCH_TABLES.md."""
import json, random, sys
from collections import Counter, defaultdict
from statistics import median
J = json.load(open("data/recipes.json")); raw, R = J["raw"], J["recipes"]
S = {"F": "Field study", "W": "Works study", "L": "Line study", "I": "Wire study", "H": "Heavy study"}
START = """Iron~;Copper~;Limestone;Clay;Brick;Boards;Charcoal;Charcoal~;Nails;Cog;Pipe;Lime;Mortar;Flour;Bread;Linen;Rope;Belt;Arm;Machine frame;Tools;Bedding;Plain coffin;Trench set;Field study""".split(";")
# name | theme | cost (F40 = 40 field studies, W works, L line, I wire, H heavy, N field notes) | needs | unlocks (~ the poorer recipe, *an ability)
T = """Field medicine|Living|F15||Spirit;Dressing
Garden powder|War|F20||Nitre~;Powder~;Casing~;Shot;Service rounds
Arming the militia|War|F25|Garden powder|Service rifle;Infantry kit;Sergeant's pistol;Grenade
Survey parties|Moving|F30|Field medicine|Survey set~;*Open a new district
Steelmaking|Making|F40||Steel
Plans|Making|F30||*Copy, paste and share plans
Engines|Moving|F60|Steelmaking|Engine;Mule;*Build roads
Machine guns|War|F40|Steelmaking;Arming the militia|Machine gun
Mortars|War|F60|Steelmaking;Garden powder|Mortar tube;Mortar bomb;Smoke head;Smoke tin
Launchers|War|F60|Mortars|Launcher;Launcher rocket
Track and trains|Moving|F100|Engines;Survey parties|Rail~;Locomotive;Wagon;*Stations and promises
Signals|Moving|F80|Track and trains|*Block signals, many trains on one line
Heavier machines|Making|F90|Steelmaking|Works frame~
Deep digging|War|F80|Steelmaking|Short gun;*Shallow tunnels
Track gangs|Moving|F120|Signals|*Track train: lays three times faster
Barrow salts|War|F20|Garden powder|Shell;Nitre
Horn and tile|Making|F40 W40|Mound resin|Horn pane;Roof tile
Mound resin|Making|F120 W120|Barrow salts|Resin
Shell plate|War|F100 W100|Mound resin|Shell plate
Trench suits|War|F40 W40|Shell plate;Wool;Arming the militia|Trench suit;Recovered suit;Trench suit~
Flame troops|War|F40 W40|Shell plate;Wool;Field medicine|Flame set;Flame fill
Keeping balm|Living|F40 W40|Mound resin;Field medicine|Keeping balm
Black shell|Making|F40 W40|Trench suits|Black shell;Black kit;Smooth bearing
Soft ground|Making|F40 W40|Mound resin;Steelmaking|Pile;Buried belt
Fine fittings|Making|F40 W40|Shell plate;Heavier machines|Fast fitting;Thrift fitting;Works frame
Armoured trains|War|F40 W40|Shell plate;Track and trains;Machine guns|Armoured wagon;*Guns that fire from the rails
Timber works|Making|F30|Survey parties|Pulp;Paper
Tarred track|Moving|F40 W40|Wells and crude;Timber works;Track and trains|Rail;Crate
Glassmaking|Making|F30|Survey parties|Glass;Fish;Smoked fish
Marksmen|War|F30|Glassmaking;Arming the militia|Marksman's rifle
Bright homes|Living|F40 W40|Glassmaking|Window;Preserves
Boats|Moving|F40 W40|Glassmaking|Matting;Barge;*Harbours and tide timetables
Tide power|Power|F40 W40|Boats|Tide wheel
Steam|Power|F40 W40|Copperwork|Boiler
Sun works|Power|F40 W40|Copperwork|Sun still
True powder|War|F40 W40|Ore washing;Garden powder|Powder;Fire bomb;Fire head;Sower;Sower rocket
Salted stores|Living|F40 W40|Wells and crude;Glassmaking|Pickles;Salt fish
Rebuilt engines|Making|F40 W40|Fine parts;Engines|Engine~;Hound
Good repair|Making|F40 W40|Fine parts|Repair kit
Wire talk|Power|F40 W40|Fine parts|Field telephone;Dynamo
Wax and cold light|Making|F30|Wells and crude;Barrow salts|Raw wax;Wax;Candle;Cold light;Cold lamp
Dry stores|Making|F40 W40|Wax and cold light|Waxed cloth;Dry store
Hoses|Living|F40 W40|Gum and rubber|Hose;Fire pump
Tyres|Moving|F40 W40|Gum and rubber;Engines|Tyre
Small comforts|Living|F120 W120|Medicine beds|Tonic;Sweet bread
Wool|Making|F30|Survey parties|Wool;Wool cloth;Blanket
Felt|Making|F40 W40|Wool|Felt;Quiet floor
Watch balloons|Moving|F40 W40|Wool;Wells and crude|Light gas;Watch balloon
Cableways|Moving|F40 W40|Felt;Steelmaking|Cableway tower
Hard metal|Making|F40 W40|Alloys|Hard drill head
Kiln heat|Making|F40 W40|Heavy ore|Hot furnace;Heat main
Great mortars|War|F40 W40|Heavy ore;Mortars|Gun barrel;Siege mortar;Great shell
Travelling food|Living|F40 W40|Survey parties|Field ration
Good maps|Moving|F40 W40|Timber works;Glassmaking|Survey set
Resin fuel|Making|F120 W120|Mound resin;Field medicine|Resin fuel
Demolition|War|F120 W120|Mound resin;Steelmaking|Demolition charge
Cured rubber|Making|F40 W40|Gum and rubber;Ore washing|Rubber
Great Ploughs|Moving|F120 W120|Engines;Gum and rubber|Plough
The sealed coffin|Living|F120 W120|Wax and cold light;Wool|Coffin
Winter war|War|F120 W120|Wool;Gum and rubber|Winter kit
Injectors|Living|F120 W120|Medicine beds;Gum and rubber;Glassmaking|Injector
Armoured ambulance|War|F120 W120|Shell plate;Gum and rubber;Machine guns|Litter
Infantry carriers|War|F120 W120|Armoured ambulance|Badger
Copper wire|Making|F180 W180 L180|Copperwork;Wax and cold light|Wire;Sealed wire
Optics|Making|F180 W180 L180|Glassmaking;Wax and cold light;Crystal growing|Lens;Cold cell
Gun sights|War|F180 W180 L180|Optics;Fine parts|Sight
Ledger boards|Making|F180 W180 L180|Copper wire;Acid;Crystal growing|Ledger board;*Rules for stores, belts and trains
Radio|War|F180 W180 L180|Ledger boards;Optics|Radio;*Beacon masts: orbit reaches further
Motors|Making|F180 W180 L180|Copper wire|Motor
Scouting drones|War|F180 W180 L180|Motors;Ledger boards;Optics;Gum and rubber|Midge
Attack drones|War|F180 W180 L180|Scouting drones;Demolition|Wren
Gun turrets|War|F180 W180 L180|Motors;Ledger boards;Gun sights;Machine guns|Gun turret
Field guns|War|F180 W180 L180|Gun sights;Gum and rubber;Mortars|Field gun;Field shell
Quiet works|Making|F180 W180 L180|Felt;Gum and rubber;Mound resin|Quiet fitting
Hauling drones|Moving|F180 W180 L180|Motors;Ledger boards;Optics;Shell plate|Hauling drone
Fast machines|Making|F180 W180 L180|Motors;Ledger boards;Fine fittings|Line frame
Laminated armour|War|F260 W260 L260 I260|Shell plate;Heavy ore|Tank plate;Tank shell
Great engines|Making|F260 W260 L260 I260|Engines;Fine parts;Alloys|Heavy engine
Battle tanks|War|F260 W260 L260 I260|Laminated armour;Great engines;Radio;Gun sights|Ox
Light metal|Making|F260 W260 L260 I260|Alloys;Acid;Resin fuel;Watch balloons|Air alloy;Lift fuel
Transport aircraft|Moving|F260 W260 L260 I260|Light metal;Great engines;Motors;Radio|Lifter Mach 1;*Pads, hops and air routes
Gunships|War|F260 W260 L260 I260|Transport aircraft;Gun sights|Billygoat
Wards|War|F260 W260 L260 I260|Ledger boards;Optics;Heavy ore;Crystal growing|Ward
Supplying orbit|War|F260 W260 L260 I260|Light metal;Ledger boards;Tarred track;Heavy ore|Tender shell;Lift charge;*Launch lift
Deep bores|Great Works|F500 W500 L500 I500 H500|Great engines;Motors|Bore section
The great lift|Great Works|F500 W500 L500 I500 H500|Light metal;Motors;Ledger boards|Lift ring
Dams|Great Works|F500 W500 L500 I500 H500|Motors;Heavy ore|Dam gate
The Deep Bore charge|Great Works|F500 W500 L500 I500 H500|Deep bores;Wards|Deep charge
Watching Carriers|Listening|N10|Field medicine|*Carriers are marked on the map
What the Surgeon wrote|Listening|N20|Watching Carriers|*See how much is missing from the ground
Shed shell|Listening|N30 F60|What the Surgeon wrote|*Gather living goods slowly, without Hunger
The Return yard|Listening|N60 F100 W100|Shed shell;Glassmaking;Timber works|Return yard
Opening a grave|Listening|N100|The Return yard|*Open graves, with the leave of those who knew them
Line methods|Making|F100 W100|Shell plate;Gum and rubber;Wax and cold light|Line study
Wire methods|Making|F150 W150 L150|Motors;Optics;Timber works|Wire study
Heavy methods|Making|F200 W200 L200 I200|Alloys;Heavy ore;Wire methods|Heavy study
Fine parts|Making|F30|Survey parties;Steelmaking|Spares
Gum and rubber|Making|F30|Wells and crude|Gum;Rubber~
Copperwork|Making|F30|Survey parties|Casing;Works study
Heavy ore|Making|F30|Acid;Alloys|Heavy concentrate;Fire clay;Fire brick;Heavy steel;House stove
Ore washing|Making|F60 W30|Copperwork;Steelmaking|Washed iron;Iron;Washed copper;Copper
Wells and crude|Making|F30|Ore washing;Engines|Tar;Pump;Salt;*Wells, tanks and pressure
Acid|Making|F30|Wells and crude;Ore washing|Acid;Rare metal;Barrel
Alloys|Making|F30|Ore washing;Wells and crude|Nickel;Nickel steel;White metal
Liquids by rail|Moving|F30|Alloys;Track and trains|Tank wagon
Medicine beds|Living|F30|Field medicine;Survey parties|Bloom;Medicine;Sugar
Crystal growing|Making|F30|Wells and crude|Crystal;Crystal bit;*Deep tunnels
"""
# bought again and again, each time costing half as much more: the steady drain that a big factory feeds
REPEAT = {"Better drills": "extractors +10%", "Quicker machines": "machines +10%", "Longer trains": "train loads +10%", "Straighter guns": "gun damage +5%", "Deeper healing": "recovery +10%", "Faster hands": "crews and diggers +10%"}
key = lambda x: x["main"] + ("~" if x["poor"] else ""); keys = {key(x) for x in R}; techs, err = {}, []
stage_of = {}
for x in R: stage_of[key(x)] = min(stage_of.get(key(x), 9), x["stage"])
for l in T.strip().splitlines():
    n, b, c, d, u = l.split("|"); st = max([stage_of.get(x, 1) for x in u.split(";")]); cost = {k[0]: int(k[1:]) for k in c.split()}
    if b != "Listening" and st > 2: cost = {k: {3: 100, 4: 180, 5: 280, 6: 500}[st] for k in "FWLIH"[:st - 1]}      # stage 3 costs two kinds of pack, stage 4 three, and so on
    techs[n] = dict(theme=b, cost=cost, needs=[x for x in d.split(";") if x], unlocks=u.split(";"))
for n, t in techs.items():
    err += ["%s needs unknown %s" % (n, x) for x in t["needs"] if x not in techs] + ["%s unlocks unknown %s" % (n, x) for x in t["unlocks"] if x[0] != "*" and x not in keys]
given = Counter(START) + Counter(x for t in techs.values() for x in t["unlocks"] if x[0] != "*"); err += ["recipe %s is unlocked %d times" % (k, given[k]) for k in keys if given[k] != 1]
def grow(have, open_):
    have = set(have)
    while True:
        new = {o for x in R if key(x) in open_ and set(x["inputs"]) <= have for o in x["outputs"]} - have
        if not new: return have
        have |= new
def advance(have, done, open_):
    while True:
        items = grow(have, open_)
        can = [n for n, t in techs.items() if n not in done and all(x in done for x in t["needs"]) and all(k == "N" or S[k] in items for k in t["cost"])]
        if not can: return items
        done += can; open_ |= {u for n in can for u in techs[n]["unlocks"] if u[0] != "*"}
if not err:
    rng = random.Random(7); steps = []; gate = Counter(); N = 2000; pool = [r for r in raw if raw[r]["tier"] < 2]; d0, o0 = [], set(START); i0 = advance(pool, d0, o0)
    for _ in range(N):
        o = sorted((r for r in raw if raw[r]["tier"] > 1), key=lambda r: raw[r]["tier"] + rng.uniform(0, 2.5)); have, done, open_, items = set(pool), d0[:], set(o0), set(i0)
        for r in o:
            have.add(r); a, b = len(done), len(items); items = advance(have, done, open_); steps.append(len(done) - a + len(items) - b)
        if len(done) != len(techs): err.append("stuck: never got %s" % sorted(set(techs) - set(done))); break
if err: print("FAILED", *sorted(set(err)), sep="\n  "); sys.exit(1)
tot = Counter()
for t in techs.values():
    for k, v in t["cost"].items(): tot[S.get(k, "Field Notes")] += v
txt = lambda c: ", ".join("%d %s" % (v, S.get(k, "Field Notes")) for k, v in c.items())
json.dump(dict(start=START, techs=techs, studies=S, repeat=REPEAT), open("data/research.json", "w"), indent=1)
o = ["# Research tables", "", "**Made by `data/build_research.py`. Edit that file, not this one.** It checks that every recipe is unlocked exactly once, and that the tree can be finished in %d random orders of finding materials. Costs are first guesses. The design is in [RESEARCH.md](RESEARCH.md)." % N, "", "**%d studies,** and %d that can be repeated for ever. Known at the start: %s." % (len(techs), len(REPEAT), ", ".join(s.replace("~", " (poor)") for s in START))]
for b in dict.fromkeys(t["theme"] for t in techs.values()):
    o += ["", "## " + b, "", "| Study | Costs | Needs first | Gives |", "|---|---|---|---|"]
    o += ["| **%s** | %s | %s | %s |" % (n, txt(t["cost"]), ", ".join(t["needs"]) or "-", ", ".join(("*%s*" % u[1:]) if u[0] == "*" else u.replace("Trench suit~", "Trench suit (made good)").replace("~", " (poor)") for u in t["unlocks"])) for n, t in techs.items() if t["theme"] == b]
o += ["", "## Repeated", "", "Each costs 300 of all five studies, then half as much again every time.", "", "| Study | Each time |", "|---|---|"] + ["| **%s** | %s |" % z for z in REPEAT.items()]
open("docs/design/RESEARCH_TABLES.md", "w", encoding="utf8", newline="\n").write("\n".join(o) + "\n")
steps.sort(); print(len(techs), "studies.", N, "random orders of discovery, never stuck. From the starting zone alone:", len(d0), "studies,", len(i0), "items")
print("new studies + items for each new material found: middle %d, average %.1f, nothing new %d%% of the time" % (median(steps), sum(steps) / len(steps), 100 * steps.count(1) / len(steps)))
print("cost of everything once:", dict(tot)); print("by theme:", dict(Counter(t["theme"] for t in techs.values())))
only = sum(t["cost"]["F"] for t in techs.values() if set(t["cost"]) == {"F"}); print("field-study-only part:", only, "=", round(only / 60, 1), "days at 60 a day")
