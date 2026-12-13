"""Single source of truth for Dirtside items and recipes. Run: python data/build_recipes.py
Checks the whole tree, then writes data/recipes.json, data/goals.json and docs/design/FACTORY_TABLES.md. Edit the text below, never the outputs."""
import json, re, sys
from collections import defaultdict
from math import ceil
DAY = 2400       # seconds in a game day
SLOW = 4         # basic machines take this many times the seconds written below (better machines win it back)
DIG = 1 / 3      # basic extractors give this share of the rate written below

# name | tier | living(L) or mineral(M) | extractor | per minute per extractor
RAW = """
Water|0|F|Pump|120
Grain|0|F|Field plot|12
Flax|0|F|Field plot|8
Timber|1|L|Cutter|24
Iron ore|1|M|Drill|30
Copper ore|1|M|Drill|30
Coal|1|M|Drill|30
Stone|1|M|Drill|30
Barrow earth|2|L|Scraper|30
Crude|3|M|Well|30
Heavy ore|4|M|Drill|15
"""

# stage | machine | seconds | inputs -> outputs | note    (first output names the recipe; ~ marks a poorer stand-in recipe)
REC = """
# ---------- 1 FOOTING: everything here comes from the starting zone
1|Furnace|12|4 Iron ore -> 3 Iron, 1 Slag|~straight from the ground
1|Furnace|12|4 Copper ore -> 3 Copper, 1 Slag|~straight from the ground
1|Crusher|6|2 Stone -> 1 Limestone, 1 Sand|
1|Washer|8|2 Stone, 1 Water -> 2 Clay, 1 Sand|
1|Kiln|8|3 Clay -> 2 Brick|
1|Kiln|20|4 Offcuts -> 3 Charcoal|
1|Kiln|20|4 Coal -> 2 Charcoal|~
1|Press|4|1 Iron -> 4 Nails|
1|Press|6|2 Iron -> 1 Cog|
1|Press|6|2 Iron -> 2 Pipe|
1|Crusher|6|2 Limestone -> 2 Lime|
1|Mixer|8|1 Lime, 1 Slag, 1 Water -> 3 Mortar|
1|Mill|5|2 Grain -> 1 Flour|
1|Oven|20|3 Flour, 1 Water -> 5 Bread|
1|Still|30|6 Grain, 2 Water -> 2 Spirit|
1|Loom|8|2 Flax -> 1 Linen|
1|Loom|6|1 Flax -> 1 Rope|
1|Assembler|10|1 Linen, 1 Spirit -> 3 Dressing|
1|Assembler|5|1 Cog, 1 Iron -> 2 Belt|
1|Assembler|8|2 Cog, 1 Iron, 1 Boards -> 1 Arm|
1|Assembler|12|3 Cog, 4 Iron, 2 Pipe -> 1 Machine frame|
1|Assembler|10|1 Iron, 1 Boards -> 1 Tools|
1|Grower|60|3 Grain, 1 Lime, 2 Water -> 2 Nitre|~slow garden beds
1|Mixer|10|3 Nitre, 1 Charcoal -> 3 Powder|~weak, smoky
1|Press|3|1 Iron -> 2 Casing|~iron, jams more
1|Press|3|1 Iron -> 3 Shot|
1|Press|60|20 Casing, 10 Powder, 5 Shot -> 1 Service rounds|one crate = 10 loads
1|Assembler|30|4 Iron, 2 Cog, 2 Boards -> 1 Service rifle|
1|Assembler|25|4 Iron, 3 Linen, 1 Rope -> 1 Infantry kit|a recruit's: thin iron helmet, chest, shins and one shoulder
1|Assembler|12|1 Iron, 1 Cog -> 1 Sergeant's pistol|for sergeants and machine gunners
1|Assembler|15|1 Casing, 2 Powder, 2 Iron -> 2 Grenade|
1|Assembler|40|6 Boards, 12 Nails, 1 Linen -> 1 Plain coffin|accepted, not loved
1|Assembler|20|2 Linen, 1 Boards, 1 Rope -> 1 Bedding|
1|Assembler|4|4 Boards, 2 Rope, 3 Nails -> 2 Trench set|timbering and wire posts, 2 m each
1|Assembler|10|1 Cog, 1 Linen, 1 Brick -> 2 Field study|research
# ---------- 2 WORKS
# refining: the same few things from the ground, taken further each time
2|Washer|10|5 Iron ore, 2 Water -> 5 Washed iron, 1 Nickel dust|
2|Furnace|12|4 Washed iron -> 5 Iron, 1 Slag|more metal from the same ore
2|Washer|10|5 Copper ore, 2 Water -> 5 Washed copper, 1 Rare dust|
2|Furnace|12|4 Washed copper -> 5 Copper, 1 Sulphur|
2|Washer|10|4 Barrow earth, 2 Water -> 3 Shell, 3 Barrow salt, 1 Barrow resin|
2|Mill|8|2 Timber, 1 Water -> 3 Pulp|
2|Grower|60|3 Grain, 4 Water -> 6 Fish|a pond
2|Grower|60|4 Grain, 2 Water -> 3 Wool|a pen
2|Grower|60|1 Lime, 2 Water, 1 Nitre -> 2 Bloom|medicine beds
2|Mill|10|4 Grain, 1 Water -> 2 Sugar|
2|Assembler|14|2 Steel, 1 Copper -> 3 Spares|fine parts
2|Mixer|15|2 Barrow resin, 1 Spirit -> 2 Keeping balm|food lasts, and the dead can wait without shame
2|Press|30|2 Barrow resin, 1 Shell plate -> 1 Black shell|the Sextons' own hard shell
# the soldier (ARMS_AND_ARMOUR.md). Paint is never an item
2|Assembler|60|1 Infantry kit, 5 Shell plate, 3 Wool cloth, 1 Tar -> 1 Trench suit|the line soldier's thick plate and quilted coat
2|By hand|5|1 Trench suit -> 1 Recovered suit|taken off the dead before burial. Comes back on the empty ammunition cart
2|Assembler|20|1 Recovered suit, 1 Shell plate -> 1 Trench suit|~one plate instead of a whole suit. The old number is struck out
2|Assembler|40|2 Black shell, 1 Trench suit -> 1 Black kit|veterans' armour, the best a Dirt can wear
2|Assembler|30|1 Service rifle, 1 Pipe, 1 Glass -> 1 Marksman's rifle|longer, with a tube sight
2|Assembler|25|2 Steel, 1 Cog, 1 Boards -> 1 Short gun|three barrels. For Engineers, and whatever climbs out of a hole
2|Assembler|30|2 Steel, 2 Pipe, 1 Cog -> 1 Launcher|
2|Press|15|1 Steel, 1 Pipe, 4 Powder, 1 Casing -> 2 Launcher rocket|one man can stop a great body
2|Assembler|40|2 Steel, 3 Pipe, 1 Cog, 1 Shell plate, 1 Wool cloth -> 1 Flame set|thrower, bottle, visor and apron
2|Mixer|10|2 Tar, 1 Spirit -> 4 Flame fill|ten seconds of fire each
2|Assembler|12|1 Tar, 1 Powder, 1 Casing -> 2 Smoke tin|thrown by hand
3|Assembler|20|1 Black shell, 2 White metal -> 1 Smooth bearing|machines that never wear out
2|Still|12|3 Barrow resin -> 2 Resin|what the Sextons keep their dead with
2|Press|20|4 Shell, 1 Resin -> 2 Shell plate|light, strong. The better armour for people
2|Press|8|2 Shell -> 1 Horn pane|windows. A comfort
2|Kiln|10|1 Shell, 2 Clay -> 4 Roof tile|dry, quiet, fireproof homes
2|Assembler|8|2 Belt, 1 Shell plate -> 2 Buried belt|runs under roads, trenches and walls
2|Assembler|10|2 Steel, 1 Mortar, 1 Resin -> 2 Pile|foundations for soft ground
2|Assembler|12|2 Cog, 1 Steel, 1 Resin -> 1 Fast fitting|machine upgrade
2|Assembler|12|1 Cog, 2 Shell plate -> 1 Thrift fitting|machine upgrade: wastes less
2|Assembler|30|1 Machine frame, 3 Steel, 2 Shell plate -> 1 Works frame|machines twice as fast
2|Assembler|40|1 Wagon, 4 Shell plate, 1 Machine gun -> 1 Armoured wagon|
2|Assembler|8|2 Steel, 1 Boards, 1 Resin -> 2 Rail|~costly sleepers
2|Assembler|12|4 Steel, 1 Boards, 2 Limestone -> 2 Rail|~iron sleepers on stone, possible anywhere
2|Assembler|40|1 Machine frame, 8 Steel -> 1 Works frame|~heavy
2|Assembler|30|2 Linen, 1 Tools, 1 Spirit -> 1 Survey set|~hand-drawn
1|Saw|6|2 Timber -> 4 Boards, 1 Offcuts|
2|Furnace|16|4 Iron, 1 Charcoal -> 3 Steel, 1 Slag|
2|Crusher|8|3 Barrow salt -> 4 Nitre|
2|Mixer|10|4 Nitre, 1 Charcoal, 1 Sulphur -> 8 Powder|
2|Press|3|1 Copper -> 6 Casing|
2|Furnace|14|4 Sand, 1 Lime -> 3 Glass|
2|Still|20|4 Timber -> 2 Charcoal, 2 Tar|
2|Press|10|3 Pulp, 1 Water -> 4 Paper|
3|Oven|20|3 Fish, 1 Salt -> 4 Salt fish|
3|Evaporator|20|6 Brine -> 2 Salt|
2|Assembler|30|4 Steel, 3 Cog, 2 Pipe -> 1 Engine|
2|Assembler|20|3 Steel, 2 Cog, 1 Boards -> 1 Machine gun|
2|Assembler|60|1 Engine, 6 Steel, 6 Boards, 2 Cog -> 1 Mule|
2|Assembler|8|2 Steel, 1 Boards, 1 Tar -> 2 Rail|
2|Assembler|60|4 Engine, 10 Steel, 8 Pipe -> 1 Locomotive|
2|Assembler|30|4 Steel, 6 Boards, 2 Cog -> 1 Wagon|
2|Press|12|2 Steel, 4 Powder, 1 Casing -> 2 Mortar bomb|
2|Assembler|40|4 Steel, 2 Pipe, 1 Cog -> 1 Mortar|
2|Assembler|12|1 Tar, 1 Powder, 1 Casing -> 2 Smoke head|screwed onto a bomb or shell at the gun
2|Assembler|12|1 Fire bomb, 1 Tar, 1 Casing -> 2 Fire head|screwed on at the gun. Nothing burned goes home
2|Assembler|60|8 Steel, 6 Pipe, 2 Cog, 4 Boards -> 1 Sower|24 rockets on a towed trailer
2|Press|15|2 Steel, 2 Pipe, 7 Powder -> 2 Sower rocket|24 to a salvo, gone in six seconds
2|Assembler|15|4 Paper, 1 Glass -> 1 Survey set|opens a new district
3|Assembler|12|1 Bread, 1 Salt fish, 1 Paper -> 2 Field ration|
2|Assembler|15|2 Steel, 1 Paper, 1 Tar -> 2 Crate|
# useful things that need few materials, so every find is worth something at once
2|Oven|15|3 Fish, 1 Coal -> 4 Smoked fish|keeps for weeks
2|Assembler|15|1 Glass, 1 Boards -> 2 Window|light and warmth indoors
2|Assembler|10|2 Glass, 1 Smoked fish -> 2 Preserves|a welcome change
2|Loom|10|2 Flax, 1 Rope -> 2 Matting|firm footing on soft ground
2|Assembler|60|10 Boards, 4 Iron, 2 Matting -> 1 Barge|
2|Assembler|30|4 Pipe, 2 Cog, 2 Matting -> 1 Tide wheel|power
2|Loom|10|2 Wool cloth, 1 Linen -> 2 Blanket|
2|Press|10|2 Wool -> 2 Felt|
2|Assembler|10|1 Felt, 1 Boards -> 1 Quiet floor|machines standing on it make less Noise
3|Assembler|60|8 Linen, 10 Light gas, 2 Rope -> 1 Watch balloon|sees a whole district
2|Assembler|30|4 Steel, 2 Cog, 2 Rope, 1 Felt -> 1 Cableway tower|crosses what roads can't
3|Assembler|20|3 Nickel steel -> 1 Hard drill head|extractors a third faster
5|Assembler|60|12 Fire brick, 6 Steel -> 1 Hot furnace|furnaces that run on Kiln heat
5|Assembler|30|2 Fire brick, 4 Pipe -> 1 Heat main|carries heat like water
5|Assembler|20|1 Fire brick, 2 Iron -> 1 House stove|
5|Press|40|2 Heavy steel, 1 Cog -> 1 Gun barrel|
5|Assembler|60|1 Gun barrel, 6 Steel, 2 Boards -> 1 Siege mortar|slow, very heavy
5|Press|60|6 Steel, 20 Powder, 4 Casing -> 1 Great shell|for the siege mortar. Roofs, towers, great bodies
3|Mixer|20|3 Gum, 1 Charcoal -> 2 Rubber|~soft, wears out
3|Assembler|10|1 Rubber, 1 Linen -> 2 Hose|
3|Assembler|20|2 Hose, 1 Pipe, 1 Cog -> 1 Fire pump|puts out fires, drains trenches
3|Assembler|20|2 Rubber, 1 Iron -> 2 Tyre|faster trucks
2|Mixer|12|1 Sugar, 1 Spirit, 1 Bloom -> 3 Tonic|for long nights
2|Assembler|30|6 Copper, 4 Pipe -> 1 Boiler|steam power
2|Assembler|30|3 Copper, 2 Brick -> 1 Sun still|clean water from brine, and power by day
2|Mixer|10|1 Sulphur, 1 Spirit -> 2 Fire bomb|
3|Evaporator|20|2 Salt, 1 Grain -> 3 Pickles|keeps for months
3|Press|8|1 Wax, 1 Rope -> 4 Candle|
3|Loom|10|1 Linen, 1 Wax -> 1 Waxed cloth|
3|Assembler|12|1 Cold light, 1 Wax -> 2 Cold lamp|light with no flame, no smoke
3|Assembler|20|1 Crystal, 2 Steel -> 1 Crystal bit|cuts rock and fused shell
3|Assembler|15|2 Waxed cloth, 1 Boards -> 1 Dry store|powder kept safe in the wet
2|Assembler|12|2 Spares, 1 Copper, 1 Boards -> 1 Field telephone|orders along a wire, can't be copied
2|Assembler|30|3 Spares, 3 Steel -> 1 Engine|~rebuilt
2|Assembler|50|1 Engine, 4 Spares, 2 Steel -> 1 Hound|fast scout car
2|Assembler|12|1 Spares, 1 Tools -> 2 Repair kit|crews mend twice as fast
3|Assembler|30|1 Rare metal, 2 Copper, 2 Cog -> 1 Dynamo|power
2|Assembler|14|1 Copper, 1 Steel, 1 Nitre -> 2 Works study|research
3|Mixer|12|3 Sulphur, 1 Iron, 6 Water -> 6 Acid|chemistry starts here
3|Mixer|14|3 Rare dust, 2 Acid -> 3 Rare metal|
3|Furnace|16|3 Steel, 1 Nickel -> 3 Nickel steel|
3|Furnace|14|3 Copper, 1 Nickel -> 3 White metal|springs, bearings, instrument cases
3|Press|10|1 Nickel steel -> 2 Barrel|carries any liquid by belt or truck
3|Assembler|40|2 Wagon, 4 Nickel steel, 4 Pipe -> 1 Tank wagon|
3|Assembler|20|2 Cog, 2 Pipe, 1 White metal -> 1 Pump|
# ---------- 3 LINES
3|Still|16|6 Crude -> 2 Tar, 2 Light oil, 2 Rock gas, 2 Brine|the great splitter: use all four or choke
3|Still|12|3 Light oil -> 2 Raw wax|
3|Mixer|12|2 Rock gas, 1 Light oil -> 3 Gum|
3|Still|12|3 Rock gas -> 2 Light gas, 1 Sulphur|
3|Evaporator|40|4 Sand, 1 Salt, 2 Water -> 1 Crystal|grown, not found
3|Grower|60|2 Barrow earth, 2 Water -> 2 Cold light|glowing threads from their soil
3|Assembler|16|1 Shell plate, 1 Rubber, 1 Wax -> 2 Line study|research
3|Still|12|3 Tar -> 2 Resin|
3|Mixer|15|3 Gum, 1 Sulphur -> 3 Rubber|
3|Still|20|3 Resin, 1 Spirit -> 5 Resin fuel|
2|Still|30|2 Bloom, 1 Spirit -> 2 Medicine|
3|Assembler|12|1 Medicine, 1 Glass, 1 Rubber -> 2 Injector|
3|Oven|20|1 Sugar, 2 Flour -> 3 Sweet bread|
2|Loom|12|3 Wool -> 2 Wool cloth|
3|Assembler|20|2 Wool cloth, 1 Rubber -> 1 Winter kit|
3|Mixer|12|3 Raw wax -> 2 Wax|
3|Assembler|50|3 Steel, 4 Boards, 1 Wax, 1 Wool cloth -> 1 Coffin|sealed and lined
3|Assembler|90|1 Engine, 6 Steel, 4 Shell plate, 2 Rubber, 1 Machine gun -> 1 Litter|
3|Assembler|110|2 Engine, 8 Steel, 6 Shell plate, 2 Rubber, 2 Machine gun -> 1 Badger|
3|Assembler|12|2 Steel, 3 Powder, 1 Resin -> 1 Demolition charge|
3|Assembler|90|2 Engine, 10 Steel, 4 Cog, 2 Rubber -> 1 Plough|
# ---------- 4 WIRES
4|Press|4|1 Copper -> 3 Wire|
4|Assembler|6|3 Wire, 1 Wax -> 3 Sealed wire|
4|Press|12|2 Glass, 1 Crystal -> 2 Lens|
4|Assembler|14|1 Lens, 1 Spares -> 1 Sight|
4|Mixer|15|2 Cold light, 1 Glass -> 2 Cold cell|lamp and battery
4|Assembler|18|3 Sealed wire, 1 Rare metal, 1 Crystal, 2 Acid -> 1 Ledger board|control logic
4|Assembler|25|1 Ledger board, 2 Sealed wire, 1 Cold cell -> 1 Radio|
4|Assembler|20|4 Sealed wire, 2 Iron, 1 Cog -> 1 Motor|
4|Assembler|30|1 Motor, 1 Ledger board, 1 Lens, 1 Rubber -> 1 Midge|
4|Assembler|35|1 Midge, 1 Demolition charge -> 1 Wren|
4|Assembler|50|1 Machine gun, 1 Motor, 1 Ledger board, 1 Sight -> 1 Gun turret|
4|Assembler|80|8 Steel, 2 Cog, 1 Sight, 2 Rubber -> 1 Field gun|
4|Press|15|2 Steel, 5 Powder, 2 Casing -> 2 Field shell|
4|Assembler|60|1 Motor, 1 Cold cell, 2 Ledger board, 2 Shell plate -> 1 Hauling drone|
4|Assembler|50|1 Works frame, 1 Motor, 1 Ledger board -> 1 Line frame|machines four times as fast
4|Assembler|15|2 Rubber, 1 Wool cloth, 1 Resin -> 1 Quiet fitting|machine upgrade: less Noise
4|Assembler|18|1 Motor, 1 Cold cell, 1 Paper -> 2 Wire study|research
# ---------- 5 HEAVY
5|Washer|16|4 Heavy ore, 2 Water -> 3 Heavy concentrate, 1 Tailings|
5|Mixer|12|2 Clay, 1 Tailings -> 2 Fire clay|
5|Assembler|20|1 Heavy steel, 1 Nickel, 1 Fire brick -> 1 Heavy study|research
5|Furnace|30|3 Heavy concentrate, 2 Steel -> 2 Heavy steel, 1 Slag|
2|Furnace|20|3 Nickel dust -> 2 Nickel|
5|Kiln|12|3 Fire clay -> 2 Fire brick|
5|Press|30|2 Heavy steel, 2 Shell plate, 1 Fire brick -> 2 Tank plate|
5|Assembler|60|2 Engine, 2 Spares, 2 Nickel steel, 1 White metal -> 1 Heavy engine|
5|Assembler|240|1 Heavy engine, 10 Tank plate, 6 Rubber, 2 Sight, 1 Radio, 6 Sealed wire -> 1 Ox|main battle tank
5|Press|20|2 Heavy steel, 6 Powder, 2 Casing -> 2 Tank shell|
5|Mixer|20|4 Light gas, 1 Resin fuel -> 3 Lift fuel|
5|Furnace|30|2 Nickel, 2 Rare metal, 1 Light gas -> 2 Air alloy|
5|Assembler|240|2 Heavy engine, 8 Air alloy, 4 Motor, 1 Radio, 4 Rubber -> 1 Lifter Mach 1|
5|Assembler|200|2 Heavy engine, 8 Air alloy, 2 Motor, 1 Sight, 2 Machine gun -> 1 Billygoat|
5|Assembler|60|4 Cold cell, 2 Crystal, 1 Ledger board, 1 Heavy steel -> 1 Ward|
5|Assembler|60|2 Heavy steel, 12 Powder, 1 Ledger board -> 2 Tender shell|fired from orbit by calls
5|Assembler|40|10 Lift fuel, 1 Crate, 1 Ledger board -> 1 Lift charge|sends one load to the Tender
# ---------- 6 GREAT WORKS
6|Heavy works|300|20 Heavy steel, 4 Heavy engine, 6 Motor, 20 Fire brick -> 1 Bore section|
6|Heavy works|300|20 Air alloy, 6 Motor, 10 Ledger board, 20 Sealed wire -> 1 Lift ring|
6|Heavy works|300|60 Mortar, 20 Heavy steel, 20 Brick, 2 Motor -> 1 Dam gate|
6|Heavy works|600|100 Powder, 20 Heavy steel, 10 Ledger board, 10 Ward -> 1 Deep charge|
6|Heavy works|200|20 Brick, 10 Glass, 6 Paper, 4 Pipe, 2 Linen -> 1 Return yard|gives matter back. No Registry plan exists for it
"""
# Things used directly by people, building, war or research, so they need no recipe that consumes them
END = set("""Belt;Arm;Machine frame;Brick;Mortar;Bread;Sweet bread;Dressing;Bedding;Trench set;Plain coffin;Service rounds;Service rifle;Infantry kit;Grenade;Field ration;
Mule;Rail;Locomotive;Wagon;Mortar bomb;Mortar;Survey set;Winter kit;Coffin;Injector;Litter;Badger;Plough;Wren;Gun turret;Field gun;Field shell;Hauling drone;Ox;Tank shell;Lifter Mach 1;Billygoat;
Tender shell;Lift charge;Bore section;Lift ring;Dam gate;Deep charge;Return yard;Field study;Works study;Line study;Wire study;Heavy study;Horn pane;Roof tile;Buried belt;Pile;Fast fitting;Thrift fitting;Quiet fitting;Line frame;Armoured wagon;Keeping balm;Black kit;Smooth bearing;Barrel;Tank wagon;Pump;Smoked fish;Window;Preserves;Barge;Tide wheel;Blanket;Quiet floor;Watch balloon;Cableway tower;Hard drill head;Hot furnace;Heat main;House stove;Siege mortar;Fire pump;Tyre;Tonic;Boiler;Sun still;Fire bomb;Pickles;Candle;Cold lamp;Crystal bit;Dry store;Field telephone;Hound;Repair kit;Dynamo;Smoke head;Fire head;Sower;Sower rocket;Great shell;Sergeant's pistol;Marksman's rifle;Short gun;Launcher;Launcher rocket;Flame set;Flame fill;Smoke tin""".replace("\n", "").split(";"))

LIQUID = set("Water;Crude;Light oil;Rock gas;Light gas;Brine;Tar;Spirit;Resin;Resin fuel;Lift fuel;Acid".split(";"))   # liquids and gases: pipes, tanks and barrels, never loose on a belt
raw = {}
for l in RAW.strip().splitlines():
    n, c, k, e, r = l.split("|"); raw[n] = dict(tier=int(c), kind=k, extractor=e, rate=round(float(r) * DIG, 2))
def side(s): return {m[1].strip(): int(m[0]) for m in (x.strip().split(" ", 1) for x in s.split(","))}
recs, names, err = [], {1: "Footing", 2: "Works", 3: "Lines", 4: "Wires", 5: "Heavy", 6: "Great Works"}, []
for l in REC.strip().splitlines():
    if l.startswith("#") or not l.strip(): continue
    st, m, t, io, note = l.split("|"); a, b = io.split("->")
    recs.append(dict(stage=int(st), machine=m, time=int(t) * SLOW, inputs=side(a), outputs=side(b), poor=note.startswith("~"), note=note.lstrip("~")))
for x in recs: x["main"] = next(iter(x["outputs"]))
# "Mortar" is both a building paste and a weapon: rename the weapon everywhere
for x in recs:
    if x["main"] == "Mortar" and x["stage"] == 2: x["main"] = "Mortar tube"; x["outputs"] = {"Mortar tube": 1}
END.add("Mortar tube")

made = defaultdict(list)
for x in recs:
    for o in x["outputs"]: made[o].append(x)
items = list(raw) + [i for i in made if i not in raw]; used = {i for x in recs for i in x["inputs"]}
for x in recs:
    for i in x["inputs"]:
        if i not in raw and i not in made: err.append("%s needs unknown %s" % (x["main"], i))
for i in items:
    if i not in used and i not in END: err.append("dead end: " + i)
for e in END:
    if e not in made: err.append("end item never made: " + e)
first = {i: 0 for i in raw}
for i in made: first[i] = min(x["stage"] for x in made[i])
for x in recs:
    late = [i for i in x["inputs"] if first.get(i, 0) > x["stage"]]
    if late: err.append("%s (stage %d) needs later %s" % (x["main"], x["stage"], late))
def closure(have):
    have = set(have)
    while True:
        new = {o for x in recs if set(x["inputs"]) <= have for o in x["outputs"]} - have
        if not new: return have
        have |= new
POOL = {i for i in raw if raw[i]["tier"] <= 1}          # what every starting zone holds
home = closure(POOL); s1 = {i for i in first if first[i] == 1}
BASIC = {'Rail', 'Locomotive', 'Wagon', 'Mule', 'Survey set', 'Works frame', 'Service rounds', 'Machine gun', 'Mortar bomb', 'Plain coffin', 'Steel', 'Engine', 'Field study'}
if BASIC - home: err.append('the starting zone alone must be able to make: %s' % sorted(BASIC - home))
if s1 - home: err.append("stage 1 not possible in the starting zone: %s" % sorted(s1 - home))
if set(items) - closure(raw): err.append("impossible: %s" % sorted(set(items) - closure(raw)))

def best(i): return min((x for x in made[i] if i == x["main"] or True), key=lambda x: (x["poor"], i != x["main"], x["stage"]))
def cost(i, n=1.0, acc=None, mach=None, path=(), pick=best):
    """raw materials and machine-seconds for n of i. By-products are not credited, so this is the upper limit."""
    acc = defaultdict(float) if acc is None else acc; mach = defaultdict(float) if mach is None else mach
    if i in raw: acc[i] += n; return acc, mach
    if i in path: err.append("loop: " + " > ".join(path + (i,))); return acc, mach
    x = pick(i); k = n / x["outputs"][i]; mach[(x["machine"], x["main"])] += k * x["time"]
    for j, q in x["inputs"].items(): cost(j, q * k, acc, mach, path + (i,), pick)
    return acc, mach
def homepick(i): return min((x for x in made[i] if set(x["inputs"]) <= home), key=lambda x: (x["stage"], i != x["main"]))
def mats(i): return sorted(cost(i)[0])
if err: print("FAILED", *sorted(set(err)), sep="\n  "); sys.exit(1)     # a wrong name must stop here, before the sums
for i in items: cost(i)
if err: print("FAILED", *sorted(set(err)), sep="\n  "); sys.exit(1)

def need(goal, per_day, pick=best):
    a, m = defaultdict(float), defaultdict(float)
    for g, q in goal.items(): cost(g, q * per_day, a, m, (), pick)
    return a, m
def show(title, goal, pick=best):
    a, m = need(goal, 1, pick)
    ex = {r: ceil(v / (raw[r]["rate"] * DAY / 60) - 1e-9) for r, v in a.items()}
    mm = defaultdict(int)
    for (k, it), s in m.items(): mm[k] += ceil(s / DAY - 1e-9)
    return title, goal, dict(a), ex, dict(mm), {k: s / DAY for k, s in m.items()}
GROW = {"Belt": 200, "Arm": 40, "Machine frame": 16, "Brick": 300, "Trench set": 40}
MOUTHS = lambda n: {"Bread": 2 * n, "Dressing": n // 10, "Bedding": max(1, n // 60)}
ALL = ["Field study", "Works study", "Line study", "Wire study", "Heavy study"]
goals = [
 show("Day 10: 60 people, growing, 20 Dirts", {**MOUTHS(60), **GROW, "Field study": 60, "Service rounds": 6, "Grenade": 10, "Plain coffin": 1}, homepick),
 show("A garrison of 100, one hard night", {"Service rounds": 30, "Mortar bomb": 60, "Grenade": 60, "Dressing": 60, "Field ration": 200}),
 show("One battle for a garrison's guns (ARTILLERY.md 3)", {"Field shell": 250, "Sower rocket": 48, "Smoke head": 20}),
 show("One Ox tank a day", {"Ox": 1}),
 show("One sealed coffin a day", {"Coffin": 1}),
 show("Ten new soldiers in trench suits, with their weapons", {"Trench suit": 10, "Service rifle": 8, "Machine gun": 1, "Sergeant's pistol": 2, "Launcher": 1, "Grenade": 20, "Smoke tin": 10}),
 show("Year three: 600 people, three garrisons, steady research, two tanks a day", {**MOUTHS(600), **{k: 3 * v for k, v in GROW.items()}, **{s: 300 for s in ALL[:4]}, "Service rounds": 90, "Mortar bomb": 180, "Grenade": 180, "Field ration": 600, "Field shell": 60, "Rail": 120, "Ox": 2, "Tank shell": 60, "Coffin": 4, "Injector": 40}),
 show("A full planet: 1,500 people, six garrisons, all research, orbit, air", {**MOUTHS(1500), **{k: 8 * v for k, v in GROW.items()}, **{s: 1000 for s in ALL}, "Service rounds": 180, "Mortar bomb": 360, "Grenade": 360, "Field ration": 1200, "Field shell": 300, "Rail": 200, "Ox": 6, "Tank shell": 300, "Lifter Mach 1": 1, "Billygoat": 1, "Tender shell": 60, "Lift charge": 20, "Trench suit": 30, "Coffin": 12, "Injector": 200, "Hauling drone": 10, "Gun turret": 6}),
]
json.dump({n.split(":")[0]: {k: round(v) for k, v in a_.items()} for n, g, a_, *_ in goals}, open("data/goals.json", "w"), indent=1)
json.dump(dict(day_seconds=DAY, liquids=sorted(LIQUID), raw=raw, recipes=recs, end_items=sorted(END)), open("data/recipes.json", "w"), indent=1)

f = lambda d: ", ".join("%d %s" % (q, i) for i, q in d.items())
o = ["# Factory tables", "", "**Made by `data/build_recipes.py`. Edit that file, not this one.** It checks that every item can be made, nothing is a dead end, no recipe needs something from a later stage, nothing loops, and everything in stage 1, and the first trains and guns, can be made from the starting zone alone. All numbers are first guesses.", "",
     "**%d items:** %d raw, %d made. **%d recipes** on %d kinds of machine. A day is %d seconds." % (len(items), len(raw), len(items) - len(raw), len(recs), len({x["machine"] for x in recs} - {"By hand"}), DAY), "",
     "## Raw materials", "", "Any of these can turn up anywhere on the planet. *Tier* says how rare and how far, see PLANET.md. *Living* things also cost Hunger. *Farmed* things cost only land and work.", "", "| Material | Tier | Kind | Dug by | A minute, each |", "|---|---|---|---|---|"]
K = {"L": "**Living**", "M": "Mineral", "F": "Farmed"}
o += ["| %s | %s | %s | %s | %g |" % (n, "start" if r["tier"] < 2 else r["tier"], K[r["kind"]], r["extractor"], r["rate"]) for n, r in raw.items()]
for s in names:
    o += ["", "## Stage %d: %s" % (s, names[s]), "", "| Makes | From | Machine | Seconds | Raw materials behind it | Note |", "|---|---|---|---|---|---|"]
    for x in recs:
        if x["stage"] != s: continue
        cs = {r for i in x["inputs"] for r in cost(i)[0]}
        o.append("| **%s**%s | %s | %s | %d | %s | %s |" % (f(x["outputs"]), " *(made good)*" if "Recovered suit" in x["inputs"] else " *(poor)*" if x["poor"] else "", f(x["inputs"]), x["machine"], x["time"], len(cs), x["note"]))
o += ["", "## What real goals cost", "", "Whole machines, working all day, with no credit for by-products. Power and fuel are extra."]
for t, g, a, ex, mm, _ in goals:
    o += ["", "### " + t, "", "- **Goal:** " + ", ".join("%g %s" % (q, i) for i, q in g.items()), "- **Raw a day:** " + ", ".join("%d %s" % (ceil(v), r) for r, v in sorted(a.items(), key=lambda z: -z[1])),
          "- **Extractors:** %d in all (%s)" % (sum(ex.values()), ", ".join("%d %s" % (v, r) for r, v in ex.items())), "- **Machines:** %d in all (%s)" % (sum(mm.values()), ", ".join("%d %s" % (v, k) for k, v in sorted(mm.items(), key=lambda z: -z[1]))),
          "- **Different raw materials:** %d" % len(a)]
open("docs/design/FACTORY_TABLES.md", "w", encoding="utf8", newline="\n").write("\n".join(o) + "\n")
print(len(items), "items,", len(raw), "raw,", len(recs), "recipes,", len({x["machine"] for x in recs} - {"By hand"}), "machine kinds; from the starting zone alone:", len(home))
print("raw materials by tier:", {k: [r for r in raw if raw[r]["tier"] == k] for k in range(6)})
print("new items by stage:", {s: sum(1 for i in made if first[i] == s) for s in names})
for i in ("Ox", "Coffin", "Lifter Mach 1", "Radio", "Trench suit", "Locomotive"): print(i, "needs", len(mats(i)), "raw materials")
for t, g, a, ex, mm, mf in goals: print("%-76s extractors %3d machines %3d raw/day %6d of %d kinds" % (t[:76], sum(ex.values()), sum(mm.values()), sum(a.values()), len(a)))
if LIQUID - set(items): print("WARNING unknown liquids", LIQUID - set(items))
print("liquids:", len(LIQUID), "| recipes using a liquid:", sum(1 for x in recs if (set(x["inputs"]) | set(x["outputs"])) & LIQUID), "| most liquid ports on one recipe:", max(len((set(x["inputs"]) | set(x["outputs"])) & LIQUID) for x in recs))
late = {r: len(closure(raw)) - len(closure(set(raw) - {r})) for r in raw if raw[r]["tier"] > 1}
print("items lost if a material runs out everywhere:", dict(sorted(late.items(), key=lambda z: -z[1])))
