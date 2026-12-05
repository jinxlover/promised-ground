# RAILWAYS AND TRADE

How a planet 32 km wide becomes one economy. Part of [COLONIES.md](COLONIES.md); distances are in [PLANET.md](PLANET.md). All proposals, numbers first guesses.

**The rules that shape this** ✔
- The map is large and walking takes days, so **your far reach is as long as your railway.**
- **Trains are not needed early** (the user, 4 December 2026). Basic resources are near the start. Only advanced ones are far.
- **You never need dozens of trains.** A few good ones do the work.

---

## 1. Why colonies need each other

Every resource can appear anywhere, but no place has everything. Tested on 400 generated planets, a good colony site reaches **about three of the seven** things in the ground. Iron, copper, coal and stone are at your start. **Crude lies 9 to 15 km away, and heavy ore 14 to 21.**

| Typical colony | Has | Must bring in |
|---|---|---|
| First Field | **People,** iron, copper, coal, stone, fields | Nothing for the first month or so. Then crude, later heavy ore |
| A crude field | Crude, coal | Iron, food, stone |
| A far pit | Heavy ore, stone | Almost everything |

**So towns specialise because of what lies near them,** and it is different on every planet. Six colonies reach every resource on 99 planets out of 100.

**Refine where you dig.** Ore becomes metal, crude becomes wax, gum and tar, and about 40% of the bulk never needs to travel. Deciding what to make where is the long game.

---

**When you first want a train:** around day 25 to 40, when the two early science packs have taken you as far as they go and the third one needs crude. Until then, belts, carts and Mules are enough. A player who hates trains can lay an 11 km **pipeline** to the crude instead, and use Mules and aircraft for the rest.

---

## 2. Track

| | |
|---|---|
| **Pieces** | 10 m each: straight, curve, slope, points, crossing, bridge, tunnel |
| **Made from** | Steel and boards with stone, at home from the start. Cheaper with tar or resin later |
| **Laid by** | A gang of eight: 1.5 km a day. The **track train** (research): 4.5 km a day, carrying its own rail |
| **Ground** | Follows the land gently. Cuttings, banks and tunnels for the rest |
| **To a second colony,** 9 km | 900 pieces. 6 days by hand |
| **To the great court,** 18 km | 1,800 pieces. 12 days by hand, 4 with the track train |
| **A six-colony web** | About 45 km, 4,500 pieces |

Laying track is a campaign in itself. The **railhead** is a moving town: gang, guards, kitchen, spare rail. It is where your soldiers sleep, and what the bugs come for.

---

## 3. Trains

Built piece by piece, as in the great factory games: engine, then any wagons in any order.

| Wagon | Holds |
|---|---|
| **Goods** | 500 items of any kinds |
| **Tank** | 2,500 of one liquid |
| **Coach** | 20 people |
| **Hospital** | 8 beds and a medic |
| **Flat** | Two vehicles, or a field gun that can fire from it |
| **Armoured** | Machine gun and 12 soldiers |
| **Coffin** | Twelve of the dead, with dignity. Runs slowly. Other trains wait |

A standard train is one engine and four wagons at 20 metres a second. Heavier trains start and climb slowly; add engines. They burn coal, then fuel.

**How many?** From a simulation on 200 planets (`data/trade_sim.py`):

| | Year three, six colonies | A full planet, nine colonies |
|---|---|---|
| Goods moved a day | 7,500 | about 34,000 |
| **Trains, all working** | **3** (1 to 5) | **18** |
| On the busiest line, a day | 2 | 10 |

**One train and one line will do for a long time.** Signals matter only when several trains share track, which is late. Players who want a great network can build one, but the game never demands it.

### 3.1 Signals and stations
The same logic players already know and love:
- **Block signals** keep one train to a stretch. **Path signals** let trains cross junctions without meeting.
- **Stations have names.** Two with one name share the work. Trains wait for *full*, *empty*, *so long*, or a rule from a ledger.
- **Loading** by arms, belts and pumps you lay out yourself. A good station is as satisfying as a good smelter.
- The game shows blocks in colours, and says in words why a train has stopped.

---

## 4. Liquids: pipes

✔ **Liquids work as they do in Factorio** (the user, 4 December 2026).

- **Twelve liquids and gases:** water, crude, light oil, rock gas, light gas, brine, tar, resin, acid, spirit, resin fuel, lift fuel.
- They move only in **pipes, tanks, tank wagons and barrels,** never loose on a belt.
- **Machines have ports.** A still has one in and several out. **If one output fills up, the machine stops:** so crude's four products must all be used, stored or turned into each other.
- **Underground pipes, pumps, valves, tanks.** Long pipes need pumps. One pipe, one liquid; connecting two kinds is refused, not punished.
- **Pipelines** between colonies are possible: steady, silent, slow to build, and easy to cut.
- Full tanks near fighting are a danger to everybody.

---

## 5. Trade: promises

There is no money between your own colonies. There are **promises.**

> *Keep **400 steel** at **Crude Field**. From anywhere. Important.*

You say what should be in store and how much it matters. The network does the rest.

| You set | The network works out |
|---|---|
| What, where, how many **days of use** to keep | Who can spare it |
| How important: **life, war, work, comfort** | Which train, which route, what else fits in it |
| Never below this much at home | What to send back, so wagons don't return empty |
| Who may not send it | Warnings, days before a store runs out |

- **Two ways to play it.** Promises run by themselves using shared trains. Or run your own trains by hand with stations and timetables. Mix them freely.
- **People are a promise too.** *Keep 50 at Far Pit:* new hands ride out from the headquarters in coaches ([PEOPLE.md](PEOPLE.md) 6).
- **Nothing is hidden.** Every late promise has a plain reason: *no train free; line cut at kilometre 7; Far Pit is keeping its last 50.*
- **Order under strain:** life first (food, medicine, coffins), then war, then work, then comfort.
- **The trade page** shows each colony in one line: what it gives, what it needs, days in hand, and who depends on it.

### 5.1 How many days to keep
The busiest line is cut and stores fall. Simulated:

| You keep | Cut for 1 day | Cut for 3 days | Cut for 6 days |
|---|---|---|---|
| **2 days** | Down to 1 | **Empty** | Empty for four days |
| **4 days** | Down to 3 | Down to 1 | Empty for two days |
| **8 days** | Down to 7 | Down to 5 | Down to 2 |

Four days is a sensible start. Eight costs a large yard full of goods, and bugs notice large yards. Two is for people who trust their fences.

### 5.2 Towns have opinions
Because colonies are people ([PEOPLE.md](PEOPLE.md) 7), trade is remembered.
- A town that sent its last medicine in a bad winter expects the same.
- Promises broken for long make a town **estranged.** It starts keeping more for itself.
- A colony known for something is proud of it. Glass from the old works at First Field is asked for by name.
- Letters travel by train. **A cut line is also silence.**

### 5.3 Between players
In co-op, each player may run their own colonies. Promises between players are offers the other accepts. Track can be shared, lent or closed. Trains carry their owner's colours.

---

## 6. Other ways to carry

| Way | Carries | Good for | Comes |
|---|---|---|---|
| **By hand** | 1 each | The first day | Start |
| **Mule** | 40 | First roads, the last kilometre | Early |
| **Barge** | 300, slow | Anywhere with a river | Early |
| **Cableway** | A steady trickle | Cliffs, swamps, ground you don't want to hold | Middle |
| **Pipeline** | Liquids, for ever | Crude | Middle |
| **Dray aircraft** | 60, fast | Medicine, people, emergencies | Late |
| *Something after that* | | | **Reserved. Not in yet** |

---

## 7. The war for the line

**Bugs don't hate trains. They hate the noise, the trench through their ground, and what is in the wagons.**

| They do | When | Answer |
|---|---|---|
| Walk into it by accident | Always | Fences, horns |
| Take away ballast under the rails | Early | Inspection crews, timbered beds |
| Stop trains to reach the dead aboard | Early. They are careful with them | Guards. Or let them. Nobody in command will suggest it |
| **Pick the one bridge everything crosses** | After learning *the iron road* from builders | Two ways round, Pickets at bridges |
| Change the signals | After learning from signallers | Wired telephones, guards at boxes |
| Resin in the points | After learning from crews | Repair trains |

**What you can do with a railway in war**
- Move a garrison 18 km in fifteen minutes.
- Bring guns that fire from the line.
- Put a bakery, a workshop and a hospital a kilometre behind a trench.
- Retreat with everyone, including the dead, and drop every bridge behind you.
- Keep a battery in shells. A lively battle uses 200 to 300, and the line decides whether they are there ([ARTILLERY.md](ARTILLERY.md) 3).
- Leave a spur unfinished, pointing at someone.

**Building toward the great court is the war, seen from above.** Each few kilometres: lay, hold, build a Picket, store, sleep, go on. It may take twenty days. They will know exactly when you are coming. Behind you lies a strip of grey ground with a fence on both sides.

---

## 8. Building it
| Step | What exists |
|---|---|
| **P1** | Hand carts and Mules only, and water in pipes |
| **P2 Demo** | Track, one or two trains, stations, promises between colonies, the first cut line |
| **P3** | Signals, all wagons, tank trains, crude and its pipes, track train, barges, guns on rails |
| **P4** | Cableways, long pipelines, aircraft routes, town opinions about trade |

**Tests to run every night**
- 20 trains for ten days with no deadlock on the standard junctions, and 60 as a stress test.
- Every promise is either kept or has a reason.
- Cutting any single line never empties a *life* store in under three days at the default setting.

**P2 passes if** testers, after the first cut line, build a second way round without being told to.

## 9. For the user to decide
| | Question | Recommendation |
|---|---|---|
| 1 | Promises as the normal way, hand-run trains for those who want them | Yes |
| 2 | No money between your own colonies | Yes |
| 3 | A few large trains, not many small ones | ✔ The user's decision |
| 4 | Coffin trains, which others wait for | Yes |
