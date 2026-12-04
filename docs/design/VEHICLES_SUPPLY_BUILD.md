# VEHICLES AND SUPPLY: THE BUILDER'S SHEET
4 December 2026. For whoever builds [VEHICLES.md](VEHICLES.md) and [SUPPLY.md](SUPPLY.md). The owner doesn't need to read it. Everything is a proposal, and every number a first guess. This is the old sections 9 and 10 of VEHICLES and 11 of SUPPLY, joined and corrected, so that those two stay short.
**Numbers to copy into `data/battle`:** [drafts/vehicles.json](drafts/vehicles.json), [drafts/supply.json](drafts/supply.json). Units as in `weapons.json`. Use tonnes for vehicle mass, as ARTILLERY.md 8 asks. **If a number here and there differ, the two documents win.**
**What is built when** stands at the top of both documents, and the steps below follow it.
## 1. Vehicles
**What the sums say,** with the rule in today's code (share of damage = `0.5 + 0.8 x (pen - armour)`, kept between 0 and 1, and **a front plate met at an angle counts thicker:** +16% at 20 degrees, +31% at 40). A hit on a leg does two thirds.

| Pierce, penetration **11.5,** damage 2,400: shells to kill | Straight on | 20° | 30° | 40° |
|---|---|---|---|---|
| Iron Shield bug · heavy-ore Shield bug | 1 · 1 | 1 · 1 | 1 · 1 | 1 · **bounces** |
| Iron Truck bug · heavy-ore Truck bug | 2 · 2 | 2 · 2 | 2 · 2 | 2 · 3 |
- **Burst** goes by the blast rule, which forgets which way a bug faces: **three kill an iron Shield bug from any side.** Hopeless on a Truck bug (about 260 of 3,740 each).
- **Scatter** is **one flat sweep by rule:** at 60 m it is 17 m wide, seven balls to a metre. An iron Blade bug needs five, a plain one four. So the front rank goes down, and those behind it mostly don't.
- **Autocannon** (5.6): nothing on an iron Shield bug's front, everything on its side. **So the Badger has to go round, and you see it doing so.**
- **Machine gun** (4.4): nothing on an Ox's roof or side, hardly anything on the slot. On shut lids, 13 a hit of 240. On a Badger's side or a Mule, nearly everything.
- **Blade bug** (2.5): nothing on tracks or plate; eyes and hull guns, yes. **Shield bug** (4.0) on a track: half of 85 every 1.4 s. **Biter** (6.0) on an Ox's side: 25 a second.
- **Three Oxen against 3,000:** they bring and fetch 120 Pierce, and three in four hit. That kills about 70 of the 280 or so big bodies there (255 Shield, 24 Truck). **So a quarter is an honest wish,** not half. Launchers and guns do the rest.
- **Ground pressure:** Litter 29 kPa, Badger 44, Bull 57, Ox 62. So the Litter goes almost anywhere, and the Bull's tracks must be 1.0 m wide.

**Moving wide and heavy things**
- **Trenches are 1.7 m wide at the top.** Tracks cross at a third of their speed. Wheels need boards. **An Ox, Span or Bull caves in 4 m of plain trench.** Timbered trench carries 30 tonnes, so a Badger does no harm. People in that bay move away first. On *At all costs* the driver doesn't wait for them.
- **Craters.** Pestle holes are nothing. In Drum holes (2.6 m) wheels stop and tracks slow to half. **A Great shell's hole (4.7 m) hides an Ox to the turret:** the best firing place on the map, and a glue trap.
- **Bodies.** Small bugs go under. A live Shield bug costs an Ox half its speed. A Truck bug stops all but a Bull. Heaps over 0.8 m count as a slope. **Walls, wire, hedges, trees** go down before an Ox or Bull. A Badger breaks wire and fences. A lane used ten times is mud, and slows wheels.
- **A group's route** is found for its widest member. Vehicles keep 15 m apart. One that waited 5 s backs off. Narrow lanes are one way at a time. **Gates:** 4.5 m clear for the Bull. I haven't measured today's gate model.

**New items and fits.** *Proposals for `data/build_recipes.py`. Old recipes stay. SUPPLY.md 3.2 owns shells and belts.*

| Makes | From | Seconds | Stage | Study |
|---|---|---|---|---|
| **8 Light track** · **1 Rail truck** | 2 Rail, 2 Boards · 8 Steel, 2 Cog, 2 Shell plate | 60 · 160 | 2 | **New: Field rails.** 100 Field, 100 Works. Needs **Track and trains, Shell plate.** Also gives **Burst shell, Scatter shell** |
| **1 Autocannon** | 6 Steel, 3 Cog, 1 Spares | 160 | 3 | Infantry carriers, with Cannon belt |
| **1 Pannier** | 1 Engine, 8 Steel, 4 Shell plate, 2 Rubber, 1 Machine gun | 300 | 3 | Armoured ambulance, with the Litter |
| **1 Thatch** | 2 Engine, 6 Steel, 6 Shell plate, 2 Rubber, **3 Autocannon,** 1 Machine gun | 440 | 3 | **New: Guns against the sky.** 100 Field, 100 Works. Needs Infantry carriers |
| **1 Bull** | 2 Heavy engine, 16 Tank plate, 1 Gun barrel, 10 Steel, 8 Rubber, 1 Sight, 1 Radio, 1 Motor, 3 Machine gun | 1440 | 5 | **New: Breaking guns.** 280 of the first four. Needs Battle tanks |
| **1 Span** | 1 Heavy engine, 4 Tank plate, 16 Steel, 6 Rubber, 4 Cog | 960 | 5 | **New: Bridge tanks.** The same |

**What today's battle code can't do yet** *(read in `E:/Dirtside-data/wt/join`; V0 and V1 work, not small)*
1. **Cave-ins.** `Footing.cs` works out all trench routes once, and nothing can remove a link. Mark a link as shut and redo the routes, at most once every few ticks.
2. **Boxes.** Every body is one circle, and anything over 2 m radius is checked by every moving body each tick. A vehicle is **three circles of 2 m or less in a row,** in the ordinary table. A coarse 4 m grid says how wide, heavy and deep-wading a thing must be to pass.
3. **Lane wear.** Ruts soak up after about one pass. Keep a small count for each 4 m square.
4. **Riding** is tied to the Truck bug's kind, height and six seats.
5. **Damage.** Rounds on humans ignore armour, and a "human" vehicle would bleed. Vehicles need their own path from the first step. *Scatter is one event for the picture, not 120: the list holds 768 a tick.*
6. **The picture.** `View.cs` needs gun dip (`AimPitch`), parts that are hurt and not only lost, door and lids open, glue on each track. Bugs on top use `Carrier`, as Riders do now.

**The steps**

| Step | Build | Done when |
|---|---|---|
| **V0. Grey boxes** *(W2)* | An Ox and a Mule as boxes with the right size, weight and sound, the wide grid, Move and Face, ruts. One Ox shooting. *Needs the battle in a window, as ARTILLERY.md step A* | **The user drives one for ten minutes.** If the thump isn't good with a grey box, a model won't help |
| **V1. The Ox** *(W2)* | Side view to scale, the neck test, the model, six parts, seats, three shells, climbing, glue, getting out, wreck | The bad minute happens by itself in an AI battle |
| **V2. The Mule** *(W2)* | The model, loads you can see, road, dump, filling an Ox, with W2, 4 in section 2. Then the Pannier, if there is time | An Ox goes quiet when its Mule doesn't come, and the player knows why |
| **V3. Together** *(W2)* | Escort and its four rules, Fire from here, trips for shells, washing, the squad engineer and the track. **The Lych (Pit bug) in the same step,** to answer a parked tank | A tank with people clearly outlives a lone one |
| **V4** *(W3)* | **Rail truck first** (cheap), Badger, Litter, Hound, the Plough with the Engineers. Other parts, the card, stripping | Squads are set down and fetched. A colony has a gun truck by day 20 |
| **V5, V6** | Thatch, with the Mourner. Then fire fit, Bull, Verger, Span, missiles | |

*Why these two first: the Ox holds every hard part, and the Mule is everything it isn't. The shells on its bed are the Ox's shells. The film needs V1 to V3, a Badger, and best of all one Bull opening its lid.*
**Models.** Parts under an empty `LOD0` and a `<kind>.vehicle.json`, paint zones `machine`, `paint.png` from the first (BODIES.md). Bit order: `track_l, track_r, engine, gun, turret, eyes, mg_1, mg_2, skirt_l, skirt_r, door, fuel` (on wheels, `track_l` is that side's wheels). The Ox has one extra node, `neck`. **Pannier and Thatch share one lower half.**
**The look check. At 60 pixels, in the approved wide view, among Truck and Shield bugs, in smoke, and in a repainted army.** Somebody who hasn't read this must find both tanks in two seconds and say which way they point. Outlines: *split gable* (Ox), *stepped block with a mouth* (Bull), *long ridge* (Badger), *low shelves* (Pannier), *hand* (Litter), *wheel* (Plough), *slats* (Thatch), *ring* (Hound), *bed* (Mule), *small box* (Rail truck), *folded bridge* (Span).

**Headless, inside the testing rule** ✔: only for a finished step, scenes under 10 s each, `python tools/run.py --max 20 -- ...`. Each is broken on purpose once.

| Scene | Pass |
|---|---|
| Move and stop on grass, 20 times | Ox at full speed in 4 to 5 s, stops within 3 m of the mark |
| Ox against an iron Shield bug and an iron Truck bug, **at 0, 20, 30 and 40 degrees** | The crew choose Pierce. One body hit, and two |
| **Lone Ox attacking a fixed place,** 60 Blade bugs, 3 Glue bugs | Stopped in 9 of 10, in 30 to 90 s |
| The same with a squad and a second Ox | Both moving after two minutes in 7 of 10 |
| **Ox on Escort, squad pinned, four Glue bugs** | Still moving after 60 s in 7 of 10. *Break it: let it stand* |
| Moving past one Glue bug | Never stuck |
| **Two Oxen wash each other for 20 s** | Two panes at most, no hull gun, no track |
| **Ox down to 5 shells behind a trench** | Uses the crossing, fills, is back at its order with no click. No trench broken. With no crossing it stays and says so |
| Thrown track, squad engineer near, quiet | Moving within 70 s |
| Crew out of a burning Ox, friendly trench 25 m away | At least two reach it, on average |
| Gas on a stopped Ox | Nobody sits there to be taken, unless on *At all costs* |
| Ten vehicles through one gate, both ways | None stuck over 5 s. None drives over a friend, unless ordered |
| Direct order over a trench with people in it | Bay empty before it crosses, 4 m caved in |
| Left for 15 minutes of play, bugs holding the ground *(W3, sped up)* | Over 60% of a stopped Ox gone home. A burned one under 30% |
| Same seed, 1 thread and 10 | Same battle. No memory taken each tick |

**Two paired runs** for V3, about 8 minutes each by estimate, five seeds. **One:** 300 against 3,000, with and without 3 Oxen and 3 Badgers *(in W2, the Oxen alone)*. *Wanted:* vehicles kill 15 to 25 in 100 bugs and **a quarter to a third of the big bodies,** and infantry losses drop by a fifth. If they drop by half, vehicles are too strong. **Two: is parking too good?** Two Oxen parked all battle behind the line, against the same two in short sallies. *Wanted:* sallies kill more big bodies, and by the third use of one firing place something is under the hull. **If parking still wins, the Engraver (Acid bug) comes forward.**
## 2. Supply: rules, joining the factory, build order, tests
**Cheap with thousands**
- **Counts, not objects.** A pit is a sort and some counts. A squad has one number for each thing it carries, plus the rounds in each man's weapon, which the battle already counts. A box is a body's load only while somebody carries it. Dropped, it is a small place with a count.
- **Carriers are real people and real trucks,** 40 to 60 in a big battle. **Thinking once a second,** not every tick: each low unit looks at its shelf, the Panniers, then the dumps, and takes the nearest with something. About 30 units by 10 dumps.
- **Roads** use the paths that exist. Danger goes up when a carrier is lost and fades in ten minutes. **Far away,** a truck is a time of arrival, and becomes a truck when anybody could see it.
- **No dice in handing out:** lowest first, then by number. Nothing allocated each tick. Bugs: one filling number for each thrower, one sap number for each household, and a Porter's `Load` as now.
- **Plenty** is one bit for each dump, copied to the squads it serves. **A charged dump** is one bit and the number of the person who holds the wire. The hive keeps one count of charged dumps it has met.

**What bug weapons are filled with**

| Weapon | Filled with | Lasts *(as in ARTILLERY 8)* | Who brings it |
|---|---|---|---|
| **Paling (Nail bug)** | 6 shell's worth of claws | 6 fans | 1 Porter. Most is picked up again |
| **Stoup (Flood bug)** | 18 cubic metres of water, or resin | 9 skins | 2 Casks in 3 minutes, so **within about 60 m of water by my sum,** or a row passing it on. Its place can be guessed from a map |
| **Vigil (Gas bug)** · **Engraver (Acid bug)** | 1 Cask of water, 4 salt · 4 salt, 1 copper | 4 breaths · 8 strings | 1 Cask, 1 Porter · 1 Porter |
| **Crucible (Oven bug)** | 24 ore, 6 coal | 4 bursts. **Cold in a minute if unfed** | 4 Porters |
| **Censer (Glue bug)** | 4 sap | **12 sprays** *(new. Today it never runs out)* | 1 Porter |
| **Blade, Shield, Truck bugs** | Sap only. A claw doesn't run out | | |

**Joining the battle and the factory** *(W3)*. `World.cs` was written for it: one world, bodies that can be claimed and released.
1. **One kind of store,** a place and a count of each item, in `Dirtside.Sim`, used by chests and pits.
2. **One book.** `Ledger` gets two columns, **Fired** and **Taken,** in rounds, 1,800 a crate. *Made = in store + on the road + in pouches + fired + burned + taken,* always.
3. **Soldiers fill their pouches** at the armoury when they are claimed for a battle. What is left goes back.
4. **Trucks** are the factory's hauling, with wheels and a longer road. **A belt into a gun pit** is an ordinary arm whose chest is the gun's racks.
5. **The picture** needs little: places already show how full they are and of what, `Loaded`, `Unloaded`, `Fire` and `Blast` exist, a squad's ammunition is in `GroupView.A`. The sign needs one more bit, *is somebody coming.*

Before W3 a battle begins with a **declared** stock at the map's edge, written in the set-up and never topped up from nowhere.

| | Build | Done when |
|---|---|---|
| **W2, 1** | Honest boxes. Rockets and grenades too. Every gun's shells come from its own pit | The count adds up after every battle |
| **W2, 2** | Saving, sharing, the dead, the hopeless shot, **plenty.** The sign | A watcher can hear a squad run low, and hear one that has plenty |
| **W2, 3** | Pits of one sort, fire and explosions. Shelves. Several dumps, the dial that draws its own pits | One hit loses one pit |
| **W2, 4** | One road, Mules from the map's edge, **the Ox filling at the dump** *(with V2 and V3 above)* | Guns and tanks fire on after their first load is gone |
| **W2, 5** | Bugs: fillings, Porters and Casks feeding, sprays that run out, taking boxes home. Both computers by SUPPLY.md 9 | Cut the feeders, and a battery stops |
| **W2, if there is time** | The Pannier. The charge in a dump | Somebody blows one up on purpose and laughs |
| **W3** | The join. New recipes. Fuel. Belt or rails into a gun pit. Larders | **Only what was made is fired.** A garrison is fed by its own colony for ten days |
| **W4** | Promises between colonies, the train, railheads, pipelines of fuel, cut lines both ways | *A cut line hurts, both ways* |
| **LATER** | Air, drones, orbit by lift, brass, dry stores, captured fuel, the bug player's own hand on larders | |

**If time runs short** in W2, the Pannier and the charge go first, then plenty. Never the shelves, and never the honest count.

| Scene | Pass |
|---|---|
| **The books** | Rounds made or declared = fired + held + lost + taken. To the round, in five battles. *Break it: let a box hand out one magazine too many* |
| A squad told to hold, with a shelf · the same without, dump 120 m away | Never below 0.12 for more than 20 s while the shelf has a box · clearly worse. If it isn't, shelves are pointless: say so |
| Low squads | Stop advancing. Fire less than a third as fast. Kill more for each round |
| **Plenty, against the same line without** | Bugs in front are kept down clearly longer. Rounds go up to twice as fast. It ends at half |
| A thick shield straight ahead, rifles only | Under one shot in twenty at its front |
| **The three marks** for the force in SUPPLY.md 5 | 4, 9 and 7 pits dug with no further click. A large attack asks for a second dump |
| One shell into a dump of six pits | One pit gone in nine cases out of ten. Nobody within 15 m after the warning unless pinned |
| **A charged dump, looters inside** | Blows only when ordered. The third time, the hive sends a few first |
| Road cut, two roads | Trucks use the other within a minute. With one road, the sign is crossed and the reason is right |
| A loose, rich dump | Bugs come for it, and leave when loaded, with people still in sight |
| Feeders shot | A Crucible is cold in about 60 s, a Paling silent after six fans |
| Speed | All of supply under 0.1 ms a tick at 300 and 3,000, measured on a quiet PC |

**One paired run,** about 8 minutes: ten seeds, 300 against 3,000, 15 simulated minutes, with resupply and with it switched off. *Wanted:* guns still firing in the last third, no squad empty for more than a minute unless its road was cut, 5 to 15 carriers lost. Fewer, and the road isn't dangerous. More, and nobody would walk it.
## 3. What changed since this morning's first versions
Two reviewers, a player and an engineer, read them. These are our own drafts of the same day, kept in `docs/old/VEHICLES_before_joining.md` and `docs/old/SUPPLY_before_joining.md`. Changes to things that existed **before** stand in each document.

| VEHICLES: what it was | What it is now | Why it had to |
|---|---|---|
| 10 Pierce, 20 Burst, 10 Scatter | **20, 10, 10,** and the crew adjusts it | One household has ten Shield bugs and a Truck bug. Ten Pierce were gone in 70 seconds |
| Pierce penetration 9.0 | **11.5,** for this shell only | The code thickens slanted plate. At 9.0 it bounced off an iron Shield bug from 25 degrees |
| Vehicles kill over half the big bodies | A quarter to a third | Three Oxen can't carry that many shells |
| Parts had one armour value | Two: claws, and bullets | Friendly washing would have shot off hull guns and tracks |
| Escort waits for its squad, whatever is near | Moving wins near Glue bugs | The order the game teaches killed the tank |
| Turret 0.8 m back, nose at 25 degrees, door 1.1 m | 0.3 m, 18 degrees, 0.9 m | The drawing didn't close: the nose ended below the belly, and nobody could sit on the deck |
| Bull: 8 shells, one in 90 s, guns on its "shoulders" | 12, one in 50 s, guns at the rear corners | A Mason mends one hit in 90 s, so it could never win. The shoulders were too near the Bastion |
| Thatch: four barrels on the Badger's hull, 16 belts | Three, on the Pannier's hull, 15 belts | Four barrels on the carrier's hull is Warhammer's Hydra |
| Burst and Scatter with Infantry carriers. Rail truck in V6 | With Field rails, and the truck in V4 | They had no user for a year, and an early tank can't come last |
| Mule loaded 9 t | 6.8 t | 40 spaces weigh 1.7 t |
| *A day's fuel*, *within the hour* | *Each time out*, *15 minutes of play* | A day is 40 minutes, so fuel could fall due in mid-battle |

| SUPPLY: what it was | What it is now | Why it had to |
|---|---|---|
| 50 fuel to a space | **5.** So 500 spaces of barrels hold 2,500, the same as a tank wagon | At 50, a goods wagon held ten tank wagons, and nobody would build one or a pipeline |
| A large attack had 8 tanks, 320 tank shells, 954 spaces | 3 Oxen, 240 shells, 970 spaces | Two files had two armies. One Ox for 100 people is the one that stands |
| Pannier 24 spaces, Badger 6 belts, Ox 1 crate and 21 spaces | 30, 8, and 3 crates and 23 spaces | VEHICLES.md's numbers win, as this file always said |
| One click gives three pits. *An attack* in one dump | Four (three until there is fuel), two of them half size. More draw themselves. Guns have their own. An attack is shared | Four sorts don't fit in three pits, and an attack doesn't fit in twelve |
| A Mule loads in 60 s, whoever is there | 60 s with eight people, 4 minutes with two | One box every second and a half isn't possible for two |
| A Great shell takes 4 spaces | 5 | It weighs 230 kg |
| A tank keeps four of each shell | Sign at 12, gone by 5 | The two files had two rules for one thing |
| Burst and Scatter with the first carrier, stage 3 | With *Field rails,* stage 2 | Nothing could fire them for a year |
| "Forgetting the shelf is a classic mistake" | Squads that hold always make one | A hole to remember for every squad is a chore |
## 4. What must change in other files
One list for both documents. Not ours to edit, and other work is open in some of them now.

| File | What |
|---|---|
| `data/build_recipes.py`, then `FACTORY_TABLES.md` | **Twelve recipes.** SUPPLY 3.2 and 3.3: burst shell, scatter shell, cannon belt, mine, field works kit. Section 1 above: Light track, Rail truck, Autocannon, Pannier, Thatch, Bull, Span. Year three: about 190 field shells a day, not 60. New goal: *three Oxen, one battle: 120 Tank shell, 60 Burst, 60 Scatter.* Note: *1 crate = 1,800 rounds, two boxes* |
| `data/build_research.py`, then `RESEARCH_TABLES.md` | **Four studies:** Field rails, Guns against the sky, Breaking guns, Bridge tanks. Pannier with *Armoured ambulance.* Autocannon and Cannon belt with *Infantry carriers.* Mines with *Mortars.* Works kit with *Steelmaking.* **Battle tanks also needs Great mortars and Field rails.** The count of studies changes wherever it is written |
| `GAME_BIBLE.md` 5.3, 8.7, 8 | Rows for the Rail truck, fire fit, shelf (*the walk in the worst minute must be short; a thinner back wall*), larder pit (*a belly holds two days; it can be found*). The Ox's neck **only after its test.** "Straight plates along the hull, never across" as a rule. The Bull's reason and gun. The Thatch on the Pannier's hull, its dish LATER. Sheet `04_vehicles` shows size and kind only. Our name for a larder: *food hole* |
| `DESIGN.md` 4, 12.2, 12.3, 18 | Point here for dumps, Pannier, fuel, vehicles. *Face* by dragging. *Lock or burn.* Fits at the vehicle shed. Taking a seat stays P3 |
| `ENGINEERS.md` 2 and 5 | The shelf for the squad engineer. Dumps, **strong crossings** (boards on timber, carry an Ox) and Light track for Engineers. Laying a charge in a dump for both. **His board worn on the back should be looked at again:** the user has rejected a board on a soldier's back |
| `ARMS_AND_ARMOUR.md` | The bearer's boxes: 400 rounds in belts when he fights, one 900-round box when he fetches. Crew clothing (VEHICLES 4) |
| `ARTILLERY.md` 3, 4, 5, 8 | A shell pit of 40 behind each gun. The kept third may be spent when there is plenty. The Stoup within about 60 m of water or a row of Casks. **A Bull's shell counts as a good hit on a tower** |
| `TACTICS.md` B6, E1, H1, step 6 | **E1: waits for its people, but never stands near a Glue bug.** Washing each other down, the four rules near Glue bugs, pairs 30 to 60 m apart, leaving a stopped tank in gas. H1 points to SUPPLY 4, 5, 9. **Step 6 starts with the Ox, the Mule and the Lych,** then the Badger |
| `RAILWAYS.md` 3, 5, 6 | *Spaces* for items, 5 fuel to a space. A dump can hold a promise. A Flat takes two vehicles, or one Bull |
| `BUG_INDUSTRY.md` 4, `BUG_LESSONS.md`, `DOCTRINE.md` 5 | The larder pit. *Stopping engines* makes glue count half as much again. Bugs learn the charged dump after two |
| `BODIES.md`, `asset-conventions.md`, `check_assets.py` | Budgets and part names (section 1), the node `neck`, new model names |
| `PLAN.md` | W2, W3 and W4 as in the table at the top. The Rail truck in W3 |
| `src/Dirtside.Sim` and `View.cs` | Sections 1 and 2 above |
