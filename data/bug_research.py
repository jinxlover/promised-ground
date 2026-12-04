"""Bug research: lessons learned from the dead, not packs. Run after build_research.py: python data/bug_research.py
Humans mass-produce science. Bugs can't mass-produce corpses. So a lesson needs a FEW bodies of the RIGHT kind, and repeats barely help.
Simulates both sides over 100 days and checks that bugs keep pace, can't be shut out completely, and gain little from farming bodies."""
import json, random, sys
from statistics import mean
KINDS = {  # human kinds are simply the JOB the person held for at least two days
 "Elder": "one of their own who died old", "Fallen": "one of their own who died fighting", "Stranger": "a bug of another brood",
 "Unassigned": "carries, fetches and fills in. Teaches least", "Field hand": "farms and food", "Minder": "runs machines", "Miner": "drills, wells and pits", "Builder": "crews, engineers, track layers", "Researcher": "works in a study house",
 "Medic": "medics and nurses", "Soldier": "rifle and automatic rifle", "Gunner": "machine gun, mortar, launcher and field gun", "Flame trooper": "flamethrowers and fire crews", "Signaller": "radio, telephone and balloon watchers", "Crew": "trains, vehicles and aircraft",
 "Veteran": "anyone of veteran rank, as well as their job"}
# name | depth | bodies needed | after | gives
L = """
Deep stores|1|Elder 6||Larders and stores hold half as much again
Warm nurseries|1|Elder 10||New bugs are raised a fifth faster
Breathing mounds|1|Elder 16|Deep stores|Shafts move heat twice as far
Long trails|1|Elder 24|Breathing mounds|Covered trails between mounds
Seed keeping|1|Elder 36|Warm nurseries|Gardens give a tenth more from the same ground
Standing together|1|Fallen 6||Groups hold longer before they scatter
Digging under fire|1|Fallen 15|Standing together|Moving cover is dug faster
Old roads|1|Elder 50|Long trails|Forces travel a quarter faster between mounds
What others know|2|Stranger 2||Trade and talk with the next brood
A borrowed craft|2|Stranger 6|What others know|One kind from another brood may join you
What people are|2|Unassigned 2||They tell who is dangerous from who is not
What a rifle is|2|Soldier 1||They keep low, and spread out
Waiting for the reload|2|Soldier 3|What a rifle is|They rush when a magazine runs dry
Zigzag trenches|2|Soldier 5|What a rifle is|Their own trenches, dug our way
Where food comes from|2|Field hand 1||They know which fields feed which town
Furrows|2|Field hand 3|Where food comes from|Gardens in rows, a tenth more
Fields of fire|2|Gunner 1|Waiting for the reload|They go round guns, not at them
Silencing guns|2|Gunner 3|Fields of fire|Censers aim for crews and barrels first
Opening behind a shield|2|Gunner 2|Fields of fire|A Bier opens only with a Shoveller in front
What fire wants|2|Flame trooper 1||They scatter from a flamethrower before it lights
Wet shells|2|Flame trooper 3|What fire wants|Damp coats: fire does half
Carrying the hurt|2|Medic 1||They always fetched their wounded. Now they do it low, and from behind a shield
Mending|2|Medic 3|Carrying the hurt|Half the badly hurt live
Where they fall back to|3|Soldier 8|Zigzag trenches|When gas empties a trench, a Lych already lies on the way out they used last time
Where walls fail|3|Builder 2|Zigzag trenches|Underminers find the weakest wall
The iron road|3|Builder 4|Where walls fail|They know track, points and bridges, and how to spoil them quietly
Built like ours|3|Builder 7|The iron road|Chambers braced our way: half again as strong
The heart of a works|3|Minder 2|What people are|They know which one machine stops all the others
Running by itself|3|Minder 5|The heart of a works|Covered trails that carry downhill with no one walking
Where they dig|3|Miner 1||They feel every drill within two kilometres
Richer ground|3|Miner 4|Where they dig|They find deep barrow earth we have missed
What they are asking|3|Researcher 1||They know what we are studying now
The answer first|3|Researcher 2|What they are asking|One defence against a weapon we have only just learned
How to ask|4|Researcher 4|The answer first|Every lesson settles in half the time
Listening to wires|3|Signaller 1||They feel a message pass, and know where it went
False signals|3|Signaller 3|Listening to wires|They copy flares, whistles and lamps
Knowing the stroke|3|Signaller 5|False signals|They scatter when a call is being drawn
Inside the shell|3|Crew 2|Fields of fire|They know where tanks and engines are thin
Stopping engines|3|Crew 5|Inside the shell|Resin in vents, tracks and points
Patience|3|Veteran 2|Waiting for the reload|Ambushes hold until the right moment
Drills|3|Veteran 5|Patience|They pin and go round, and break away in order
Someone's habits|4|Veteran 8|Drills|Beadles fight in the manner of soldiers you knew
Where the gun stands|4|Gunner 5|Silencing guns|A gun that fires is found one step sooner, and they walk round its numbered points
All at once|4|Gunner 7|Where the gun stands|Different batteries land in the same second
Names|4|Unassigned 6|What people are|They set up markers with our letters on them
"""
ls, err = {}, []
for l in L.strip().splitlines():
    n, d, b, a, g = l.split("|"); k, q = b.rsplit(" ", 1); ls[n] = dict(depth=int(d), kind=k, bodies=int(q), after=a, gives=g)
    if k not in KINDS: err.append("unknown kind " + k)
for n, x in ls.items():
    if x["after"] and x["after"] not in ls: err.append("%s follows unknown %s" % (n, x["after"]))
JOBS = [("Soldier", .40), ("Gunner", .13), ("Flame trooper", .05), ("Builder", .09), ("Medic", .05), ("Signaller", .05), ("Minder", .06), ("Miner", .06), ("Field hand", .04), ("Unassigned", .04), ("Researcher", .015), ("Crew", .015)]
def human_dead(d, rng):
    """who the humans lose on an average attack night, as the war grows. Most of the dead were on the line, because that is where the jobs put them"""
    out = []
    for _ in range(max(0, round(rng.gauss(2.5 + d * .09, 1.5)))):
        k = rng.choices([j for j, _ in JOBS], [w + (.05 if j == "Crew" and d > 25 else 0) for j, w in JOBS])[0]
        if d > 12 and k in ("Soldier", "Gunner", "Flame trooper", "Builder") and rng.random() < min(.35, d / 200): out.append("Veteran")
        out.append(k)
    return out
def war(taken, days=100, seed=1, every=4, turning=12):
    """taken = share of the human dead that bugs get home. Elders die at about 15 a day in a district of 750; one in three has lived long enough to teach."""
    rng = random.Random(seed); have = dict.fromkeys(KINDS, 0.0); done, curve = set(), []
    for d in range(1, days + 1):
        have["Elder"] += 5 / 6; have["Fallen"] += .5 if d % every == 0 else 0; have["Stranger"] += .12
        if d % every == 0 and d >= 8:
            for k in human_dead(d, rng): have[k] += rng.random() < taken
            have["Fallen"] += 3
        for n, x in ls.items():
            if n not in done and (not x["after"] or x["after"] in done) and have[x["kind"]] >= x["bodies"]: done.add(n)
        curve.append(len(done) / len(ls))
    return curve
def human(days=100):
    R = json.load(open("data/research.json")); total = sum(v for t in R["techs"].values() for k, v in t["cost"].items() if k != "N"); got, c = 0, []
    for d in range(1, days + 1):
        got += 0 if d < 4 else 60 * (d - 3) / 7 if d < 10 else 60 + (1200 - 60) * (d - 10) / 50 if d < 60 else 1200 + 80 * (d - 60); c.append(min(1, got / total))
    return c, total
if err: print("FAILED", *err, sep="\n  "); sys.exit(1)
H, total = human(); pts = (10, 20, 40, 60, 80, 100); avg = lambda s: [mean(war(s, seed=k)[p - 1] for k in range(60)) for p in pts]
rows = [("Humans: share of %d packs' worth of studies" % total, [H[p - 1] for p in pts])] + [("Bugs, when %d%% of our dead are carried off" % (100 * s), avg(s)) for s in (0, .1, .25, .5, 1)]
for n, v in rows: print("%-54s" % n, "  ".join("day %d: %3d%%" % (p, 100 * x) for p, x in zip(pts, v)))
a, b = avg(.5)[-2], avg(1)[-2]; print("doubling the bodies from half to all adds only %d points on day 80" % round(100 * (b - a)))
o = ["# Bug lessons", "", "**Made by `data/bug_research.py`. Edit that file, not this one.** The design is in [RESEARCH.md](RESEARCH.md) section 4. First guesses.", "", "**On the day we land they have none of these, not even the first row.** Nothing human was here before. What is theirs from the start, and is no lesson: tunnels, moving banks of earth, partners, resin, the hive's shared sight, a spare link, and carrying home their dead and hurt.", "", "## Who teaches", "", "| Kind | Is |", "|---|---|"] + ["| **%s** | %s |" % z for z in KINDS.items()]
for d, t in ((1, "From their own"), (2, "First meetings"), (3, "From people with a trade"), (4, "From those who mattered")):
    o += ["", "## Depth %d: %s" % (d, t), "", "| Lesson | Bodies needed | After | Gives |", "|---|---|---|---|"] + ["| **%s** | %d %s | %s | %s |" % (n, x["bodies"], x["kind"], x["after"] or "-", x["gives"]) for n, x in ls.items() if x["depth"] == d]
o += ["", "## Keeping pace with mass-produced science (simulated)", "", "| | " + " | ".join("Day %d" % p for p in pts) + " |", "|---|" + "---|" * len(pts)] + ["| %s | " % n + " | ".join("%d%%" % round(100 * x) for x in v) + " |" for n, v in rows]
open("docs/design/BUG_LESSONS.md", "w", encoding="utf8", newline="\n").write("\n".join(o) + "\n"); print(len(ls), "lessons")
