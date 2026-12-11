# THE LOOP: the war on the whole planet (the next demo)

**What the user asked for** ✔: *"get a demo of the real game loop in to my hands next"* · *"the next demo needs to feature the full map and map generation, resources and resource generation on top of the other requirements pre established"* · *"2 hours would be considered short, think about how long it takes to beat vanilla factorio"*. This page says how it plays. ✔ is the user's; everything else is a first choice, and every number is on F1. Where longer designs say otherwise, this page wins for this demo.

**v0.1.2 and later (to v0.3.2): wins over everything below.** Labourers carry every good on foot; trucks carry no goods (the CX-12 Troop Transport carries one squad); belts, inserters, poles and power are gone. Tanks, playing the bugs and online wars exist.

**v0.1.1 (6 December 2026): what changed in the loop. Wins over the lines below.**
- **Landing:** a starter kit stands near the ship (farm, coal mine, iron mine, hand furnace, supply depot, ammunition works), crewed.
- **The opening:** the bugs defend and watch. Colonies sit on rich ore fields, sized by the field; each wakes alone when attacked and fights alone. Watcher groups come only from a colony within about 3.5 km of the base, and colonies stand at least that far out, so on most maps none come (v0.3.7: corrected). Clearing a colony frees its field and weakens the Hive. **The Hive turns to war** when you go for it, when half its colonies are lost, or after two hours. A Listening Post shows bugs and colonies as red dots on the small map.
- **Supply:** trucks carry no ammunition. Labourers carry it from the works to the supply depot; runners carry it to ammo crates near the line; gun crews stack 10 shells by each gun. No "minutes of fighting" number.
- **Late game:** steel from the advanced furnace (after the research Steel) pays for the Construction Vehicle, the Ox and the howitzer tank.
- Bug buildings grow only while Builder bugs work at them; bug holes stay open until blown in or filled by Engineers.

## The loop
**Dig, make, carry, reach out, fight, run short, build the road, push, win or lose.** You destroy their headquarters or they destroy yours ✔. Nothing else ends a war.

| | What you do | What pulls you on |
|---|---|---|
| **First hour** | You land with your squads, two teams of Engineers, one CX-12 Troop Transport and crates, and a starter kit already built by the ship: a farm, coal, iron and copper mines, a hand furnace, an ammunition works, two depots and homes, worked by its labourers. Order people. Send squads to look round; the map is dark until somebody has been there | Iron trickles in and everything costs iron. Copper, for artillery, lies a walk away |
| **First evening** (about 4 hours) | Research artillery, gun works, howitzers; then bigger trucks or officers. A second camp on a field 3 to 6 km out, a depot on the way, a road that the trucks wear by themselves. Somebody of yours shoots at a line of bugs walking past ✔, and the Hive wakes for good | Fields near home let only a few mines stand on them. Far ones are larger, richer and dig faster. The Hive is taking them |
| **Tenth hour** | Three to six camps, a front of some kilometres held by trenches and bunkers, listening posts, guns carried forward pit by pit. Bugs have a dozen nests over the planet, each with tower, diggers and fighters. You cut one out of the link, take its field, hold it | Each nest you leave alone feeds the attack you get later. Each one you take shortens the way to the Hive |
| **The end** (20 hours and more) | A chain of depots to within 2 km of the Hive, thousands of shells saved up, the largest battle of the war | 400,000 health and armour: rifles hardly scratch it |

**Played once by orders** (`reports/loop-whole.md`, standard planet, seed 1). First hour: base standing 0:01, artillery 0:22, a howitzer 0:26. First evening: Hive woken 1:08, its attack 2:36 to 3:48, held. Tenth hour: not like the table: the depot chain stood 0.9 km from the Hive at 3:52, and after the one attack only some 50 bugs were left anywhere. The end: the Hive fell at 15:57 to eight howitzers, without a battle. Lost by doing nothing: 2:32. 0.4 to 1.1 ms a tick, 45 to 120 times as fast, memory level at 475 to 494 MB kept from hour 4. **The demo isn't ready: the Hive doesn't make the war of this table.**

**Quiet time runs fast.** 16 and 64 times are asked for, and it stops by itself the moment a fight begins or something of yours is hurt. How fast it really goes depends on the PC and the size of the war; the top bar shows the real speed. In a full war it is well short of 16x, so a march over the planet still takes minutes (v0.3.7: corrected; the frame rate may drop to about 40 a second in fast time to give the rules more time).

## The planet
Made from a name or number: 32 km as standard, headquarters 15 to 22 km apart ✔, small and vast in the menu. Rivers nobody crosses except at fords, ranges with passes, woods, lakes. **So fords and passes are where wars happen,** and the map shows them once somebody has been there. Ore as in Factorio: a starting pool beside each side, the rest by chance, richer further out, hidden until found ✔. Iron, nitre and copper only; coal, stone, crude and heavy ore wait in the data for later works.

**Why reach out, in rules:** a mine needs 25 m to the next one, so a field has room for as many as it is wide: three or four at home, ten on a great one. A mine digs faster where more lies in the ground. Howitzers, shells and research need more each minute than home can dig.

## Making and carrying: no chore ✔
- **Soldiers arrive armed** ✔. Made: rounds (one crate fills everything a squad carries), shells, howitzers, mortars. **Artillery needs research, then its building, then iron and copper** ✔.
- **You decide three things:** where depots stand, what comes **first**, how many trucks there are. Everything else goes by itself: trucks, refilling, loading, mending.
- **A chain makes itself.** Every depot is filled with ammunition from the nearest store that lies nearer to home and has more than it keeps. Put one every 2 to 4 km and crates walk forward from one to the next; a truck drives its stretch, not the planet.
- **Ore goes the short way.** A works takes what it needs from the nearest store that has it, in any direction, so a works beside a far mine is a short chain. Ore goes back towards home only as far as the nearest works that wants it.
- **Shells first.** A depot keeps ammunition first; ore lies in it only in the room left over, so ore never pushes shells out. When it happens anyway, the depot's sentence says so.
- **Roads** are what wheels have worn. On them trucks are up to 80% faster. The shortest way over a ford becomes the road, and the place to guard.
- **Trucks are real:** kill one, and its load and driver are gone, and the line shows red where it happened. No trucks go into a cut line for two minutes, then they try again. A squad beside the road keeps it open.
- **Squads ride** in the CX-12 transport (one squad at a time) when told to move far. Squads and guns draw from a depot within 250 m by themselves. Whoever is short has one sign and one plain sentence why.
- *(Gone in v0.1.1: the "minutes of fighting" number.)* The Supply panel shows what is running low and which routes are held up or cut.

## Building, people, research
Engineers build everything; you draw outlines and choose what is first ✔. They ride, build and mend by themselves and can be sent by hand. **Defences too:** a trench line drawn like a line of banks, and a bunker, both plain stand-ins with the same outline rules ✔ (*"build defences and works"*). Every squad has one engineer of its own who heaps banks where it stands and builds nothing else ✔.
The ship has **two lines**: one makes squads, new men for thin ones, Engineers, workers, trucks and officers, several queued; the other researches, one thing at a time. Both for a price ✔. A gun pit taken down gives its gun back whole: that is how artillery moves.
**Research** is five entries, spaced by price, and most open something new: artillery (gun works and pits), bigger trucks, officers, the listening post (sees far), deeper mines (dig half as much again). The list can grow at its end.
**Limits** of one war, on F1 and greyed out with the count where they bite: 128 squads (Engineers count as squads), 48 howitzers and 48 mortars, 80 trucks, 240 workers, 1,200 buildings (a ruin gives its place when the war is full), 20,000 bugs.

## Soldiers
Green ones open fire early, far and badly. Veterans, and squads with an officer in them or near, let them come closer and hit more ✔. Experience comes from living through fights. They take cover, help each other, fetch ammunition and shoot by themselves ✔. Classic orders, ghosts that tell the truth, formations ✔: `CONTROLS.md`.

## The Hive
- **Passive until your side attacks** ✔ *(v0.1.1: each colony wakes on its own; the Hive turns to war when attacked, when half its colonies fall, or after two hours)*. It digs, carries, grows and walks past. Its carriers cross your ground; that is how wars begin. **Not too soon:** for the first while (`hive.grace`, on F1) its carriers and new places keep away from those of your buildings it knows of; while it knows of none, this changes nothing (v0.3.7: corrected). (v0.1.1b: the tutorial no longer holds your squads on hold fire.)
- **It spreads over the planet.** Each nest place is a whole: tower, pit on a field, gardens, burrows, its own fighters. When one is full and food is left, its workers walk out, mostly towards the richest field that the link can reach, and raise the next. Now (v0.3.7: corrected): the planet starts with its colonies already filled, about 17,700 bugs at landing on the Standard planet, close to the 20,000 that fit. **It is full within about 20 minutes** and grows again only when bugs die.
- **The link** ✔: 2 km round the Hive, 500 m round a tower, a Psybug carries a little of it. Outside every circle bugs lose heart and run wild. So it reaches you by towers, and a fallen tower is a hole in its reach.
- **Awake, it makes war like somebody,** not in waves: it keeps a share at home, knows only what its bodies have seen, and sends force where it pays: roads, lone depots, mines, then camps, the ship when it is strong. It gathers out of sight, comes by more than one way when there is one, calls attacks back, carries its dead home and lives from them. Between great attacks it needs time, and you get it. Every body was grown from what it dug: **no free waves.**
- **It wants what you want.** A field you don't hold is one it will.
- **It changes a little** (stand-in for the arms race ✔, a question to the owner): new nests lean towards the shell that has done best against what kills them most. F12 says so in plain words; `hive.change` on F1 and in the menu ("how fast they change"); 0 is off.

## By hand, and by itself
If you do nothing, the base runs, squads defend themselves and quiet stays quiet. The computer never builds for you and never starts the war for you.

## The whole war, played once before the user gets it
After the tracks are joined, before the breaking test: **one scripted war on the standard planet, headless and in fast time, made only from player orders.** It lands, builds mines, works, depots and a trench with Engineers, researches, makes a howitzer, wakes the Hive by shooting, holds at least one attack, pushes a depot chain to within 2 km of the Hive and brings the Hive down. It writes the game time of each step beside the table above. A step that can't be reached by orders means the demo isn't ready. It fits in 15 minutes.

## What already stands
The planet, ways over it, saving at any moment, the window from a soldier to the whole planet, what our side knows: `reports/loop.md`. 10,000 bugs and 600 soldiers fight anywhere on it while two other fights go on: 4.4 ms a tick of the 50 there are.

## Not in this demo
Long recipes, trains, a full arms race, balance rounds. (Belts and power came and went again in v0.1.2; tanks, playing the bugs and other players are in.)
