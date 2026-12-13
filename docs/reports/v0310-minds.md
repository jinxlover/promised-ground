# v0.3.10 bugs and minds (issue 85)

Plan: `docs/v0310/20-aircraft-plan.md` sections 6.6, 6.8, 7.3. **Finished. Built and read, never run:** no test and no game run, as the rules say. First numbers only.

| File (`src/Dirtside.Sim/War/`) | What |
|---|---|
| `BattleSim.War.Woods.cs` | Burnt woods (first part, #111); calls the Hive's step each tick |
| `BattleSim.War.HiveAir.cs` | The Hive's answers to aircraft |
| `BattleSim.War.CraftBitten.cs` | Bugs at an aircraft on the ground |
| `BattleSim.War.HumanAir.cs` | The computer's humans: strip, hangars, aircraft, calls |
| `MindsAirData.cs` | The numbers: `hive.json` `hiveAir` (31), `war.json` `humanAi.air` (39), each with its settings line |

## The Hive
It knows only what its linked bugs see. No new lesson.

| When | What |
|---|---|
| Our aircraft kill its bugs | It remembers where, 900 s. It knows then that there are aircraft, also if none was seen |
| Bombed, a Hearth stands, fewer than three Rocket bugs | Ordinary nests leave the price of one in the store for up to 300 s, once for each it may grow, from the bombing or from when the next may be grown if that is later. Before, they took the copper first |
| It sees laid planks of a strip | Known by piece, as it is hundreds of metres long. Aimed at where planks lie whole |
| It sees an aircraft in the open | Counts as a few of ours on wheels: defence and attacks go there. Men in an aircraft overhead no longer count as men on the ground there |
| It knows a hangar or strip | Worth 6 and 5 to its ground attacks, 2 more while a bombing is fresh. Bomber bugs fly at them before a gun as far off |
| An attack stands at a strip | Its Chewer bugs lift planks once nobody of ours is near. Done when no sound planks lie round the aim, or after 90 s; then on to what is next, and that strip is worth nothing for 1,200 s. Taken down meanwhile: it learns that there |
| A strip with nobody known near | Every 600 s a nest with Chewer bugs walks to 220 m from it, waits 240 s while they fetch planks, and goes home; at once if shot at |
| An aircraft flies out of sight, away from them | Scouts go on along that way (1,500 m), while no hangar or strip is known |
| A push bombed lately | Waits for the dark, if that comes within 480 s. By day its nests gather under trees |

**Any nest, a bug player's too, by itself:** one that stands waiting beside an open hole goes down it while a marked line or a Billygoat is over it and comes up out of the same hole. Any order brings it up at once, also when all of it is below; told to stay there, it may go down again 4 s later. Glue bugs throw smoke over their own under a Billygoat;
bugs with nobody to fight bite an aircraft that stands within 10 m, 25 m in an attack. A lifter standing in the field can be lost that way (about 40 blows of a Blade bug).
Scattering off a marked line was there already.

## The computer's humans
Where no person plays the ship: against a person who plays the bugs, and when a far player has left. Own orders through its seat and gate, a person's checks, no AI commander.

- **It lives first.** Nothing unless five rifle squads stand and so much stays in the stores (120 iron, 40 copper, 60 coal, 15 steel, 60 stone) after what its outlines are owed.
- **Research:** the five are back in its list, in the order of `v0310-hand.md`.
- **Medic team aboard** only once it has two Lifter Mach 1s (plan 20, 5.7).
- **Strip:** one team stays on it while another outline waits; the rest are sent there. Two places each thought, 144 a round, the least work wins, rather not toward the bugs, room for two hangars. Every second round a short one. Then 300 s of rest, drawn or not.
- **Hangars:** two; a third with 160 people and every bay taken. The row `hangar` left `humanAi.works`.
- **Aircraft:** up to 3 Sparrows, 2 Lifter Mach 1s, 1 Billygoat; the one it has fewest of first. One in hand at a time, 60 s apart, 300 s after a loss. One nobody can pay for in 120 s leaves the line.
- **Strike:** a line its sergeant asks for; a known Rocket bug with two Sparrows; a crowd of 20. Never with ours inside: asked when it decides and again as the order lands. Orbital shelling goes for a Rocket bug our people see.
- **Cover:** for the sergeant who asks, else the squad with most bugs for each man. Not inside a known ring. After 60 s with no bugs near, the Billygoat is called home.
- **Lift:** one supply route to the furthest depot over 600 m off, or to a sergeant who asks for rounds or has wounded. `RingAt` first. The outpost gone: called home.
- **Keep up** one Sparrow with 400 coal in store. **One Medic team** goes aboard a lifter without a route.

**Waits for others:** Cover and Lift for `canCall` (hand); asked lines and Keep up for asks (84); the Medic team going aboard for the medics' lifter (83): until that is in, the order is a plain walk to the hangar, three times, then not for 15 minutes.

## Burnt woods
| When | What |
|---|---|
| A fire burns in a 64 m square of wood | Each second counts, whoever lit it. Two fires in a square burn it no faster. Times with no fire between don't put it back |
| 30 s in all (`woods.burns`) | The square is burnt, for good |
| A burnt square | Those who choose a way count it as open ground. It hides nobody from the air |

A lone tree on open ground is no wood: such a square never burns down. **picture:** `Ground/TrenchWorks.cs` `Wood` must stand dead trunks in `CopyBurntWoods`' squares.

## After the review (nine findings, all real, all fixed)
| Fault | Now |
|---|---|
| A nest all down its hole was told to go home, and most of it never came back | It keeps its plan, as does one in an ordinary tunnel or answering a summons |
| A hiding nest couldn't be ordered out (a person's, the Hive's) | `HideEnds`, from `GiveHouse`, so every order ends it: one climbs out at once and takes the order, the rest follow. "Busy" is now only for a tunnel trip or a summons |
| The Hive took a nest down a hole for dead: attack ended, its job kept for ever | An attack counts those below (`FightersIn`); orders due then are kept; ending an attack frees them too |
| The nest sent for planks could be forgotten and stand there for good | Known by its place and its job alone, waited for while it is underground; weak nests don't join it |
| The strip held all three Engineers teams | One is enough while another outline waits (`HumanStripSpares`) |
| Medics took the first and only lifter | Two lifters first |

Found while fixing: a nest in the field whose Psybugs went down first would have gone wild after 15 s (`HomeBeadles` counts them now); a basket of goods was lost in the hole (it keeps it); a colony with a nest half below counted too few bugs and would have raised one nest too many; a founding nest all in a tunnel counted as lost, and an order was lost when a pair was cut with the whole nest inside (both old).

## Report lines (files of others)
| File | What |
|---|---|
| `Battle/BattleSim.Houses.cs`, `Battle/BattleSim.Cheats.cs` | One line each: a nest underground keeps its plan; `GiveHouse` ends the hiding |
| `HiveHand.cs`, `HiveMail.cs`, `HiveProbe.cs`, `HiveLearn.cs`, `BugHand.cs`, `HumanBuilders.cs`, `Regroup.cs`, `Strays.cs` | One test each (three in `HiveLearn.cs` and `BugHand.cs`): those below are alive, such a nest takes orders, nobody joins the plank nest |
| `HiveWar.cs` | Seven calls: what it sees, worth, gathering, waiting, done, scouts; and its books count those below |
| `Mourner.cs`, `MournerHive.cs` | Bombed (one call); parked aircraft, hangars and strips as marks |
| `HiveGrow.cs`, `HiveDig.cs`, `BugRules.cs` | One call each: saving up, the hole to hide in, a bite. The first two also: those below count, a founding nest underground isn't lost, an order outlives a cut tunnel |
| `Battle/BattleSim.Bugs.cs` | One line after `Gnaws` |
| `Strip.cs`, `AirstripHurt.cs` | Chewer bugs of an attack on a strip may lift planks |
| `HiveState.cs`, `State.cs`, `Think.cs`, `DevThink.cs` | `HiveMind.Robbing` (10), `Why.ForPlanks` and its F12 words |
| `HumanCalls.cs`, `HumanMind.cs` (both), `HumanPlan.cs`, `HangarMind.cs` | A line for each call kind; the check as a strike lands; one call; the hangar's price |
| `Muster.cs` | An aircraft in a hangar's line doesn't count as people being made, or it would hold them up |
| `BattleData.cs`, `war.json`, `hive.json`, `settings.json`, `docs/ONLINE.md` 16.2 | Numbers; a line |

The first part also changed `WayMaps.cs` and `PlanetLand.cs`. `WarView.cs`, `View.cs`, `Orders.cs`, `Wire.cs`: not touched. Protocol 9; nothing new is sent.

## Every new array, and the line that clears it
| Array | Kept by what | Cleared by |
|---|---|---|
| `_smoulders` (128) | a square of the map | `StepWoods`, as it burns down. Full: the oldest is written over |
| `_airHits` (16) | a place | never: counts for `remember` s, the oldest is written over |
| `_craftTrack` (64) | aircraft slot | `MindClears`, Craft; `CraftTracks` when it is out of sight |
| `_humans.CalmAt` (64) | aircraft slot | `MindClears`, Craft; `HumanCoversOver` when it has no circle or bugs are near |
| `_stripVisits` (8) | a strip's Number, never used again | the oldest is written over |
| `_planks` (one) | household slot + 1 | `MindClears`, House; `StepPlanks`: other work, dead, done |
| `_push` (one) | the attack's number, never used again; a strip's Number | written whole for the next attack (`AirWaits`, `AirDone`) |
| `_hideHole`, `_hideUntil` | household slot; names a pair of holes | `MindClears`, House; `HideEnds` at any order; `HideNests` when it is over or the nest is dead; `HidesIn` when the pair is cut or the nest goes wild |
| bodies in a pair's ring (old) | pair | `Pour`, `Cut`, as before |
| `_trail...`, `_airSaves`, `_bittenAt` | nothing: a time | too old, or written over |
| `_airDanger` (24), `_craftDown` (64) | nothing | made again each second, each tick |
| the fields in `HumanMindState` | nothing: times and one place on the map | `HumanStrip` at the end of a round; the rest are times |

## Checked
Release build, whole, after the review's fixes: 0 errors, the 18 old warnings. Number check: the same 266 old faults, none about this. Save check: the one old fault (`s_postsFull`). **Not run:** tests, the game, saving with a nest down a hole, anything online. Whether a war saved before this still loads was not tried.
**Garbage:** by reading, none a tick; two lists by household are made once; words when something is decided.
**Cost:** with no aircraft, a look through 64 places a tick. Each awake bug asks how far the aircraft on the ground are. The computer's strip reads some 4,000 heights a thought while it looks for a place, at most about 2.5 minutes, then rests.

## After the whole-release review
All seven faults it found here are mended. **Not run.**
1. **The nest sent for planks** was given up before its order reached it, and the order then landed all the same. Its time on the way counts from when the order reaches it (`PlanksGo`), and is never shorter than half as long again as
   the way takes. An order that is lost with its messenger, or takes longer than `plankOrder` (new, 1,800 s), ends it. An order given on the spot now voids what is still in the mail for that nest (`DropMail`, from `FlushHand`).
   Found with it: a scouting nest of a colony was called home before its order had come, and left only because the late letter still landed. Now it waits for the letter, and comes home when it has looked.
2. **Saving for a Rocket bug** holds ordinary nests back only while one could be grown but for the goods (`SnufferMay`, shared with `SnufferGrow`), and only over goods a nest takes.
   The 300 s count from when the next one may be grown, if that is later than the bombing (`SavesFrom`): the first is grown 480 s after an aircraft was first seen, so counted from the bombing nothing was ever saved for it.
3. The computer's humans end Keep up when they have too few rifle squads.
4. A Tunnel bug chosen for a tunnel doesn't hide in a hole while its order is on the way.
5. Aircraft up because of Bomber bugs go home, too, when a Rocket bug's ring reaches the ship.
6. Nests hide from a marked line whatever it carries, smoke too.
7. A dead nest's letters go when its place is used again (`MindClears`).

Lines in others' files: `Snuffer.cs`, `CraftKeep.cs`, `HiveMail.cs`, `HiveHand.cs`, `HiveDig.cs`, `HiveWar.cs` (one each). No new array: `PlankParty` has two more fields, emptied with it.

## Left
- **Spectate (93):** the battle there is a script on both sides, so neither mind plays. Biting and smoke work in it; hiding doesn't come up, as its nests are always attacking.
- **Waits for hand:** `canCall` false out of the Cover and Lift rows in `war.json`. Until then the computer calls neither.
- **Waits for asks (84) and medics (83),** as above. Look at these again once all are in one tree.
- A nest told only to hold beside an open hole under a Billygoat goes down again after 4 s. If the bug player should be able to forbid it, that is a new choice for the owner.
- Digging, summoning: a nest all down its hole still answers "Busy" to those two. They need the bug above ground.
- The computer lays one strip and never lengthens or moves it. It lifts no squads into battle: the plan names only the route.

## For DEV_NOTES
- **`Household.Able` is 0 while a whole nest is underground** (tunnel, summons, hiding from aircraft). It isn't dead: ask `Held(h.I)` too, count with `FightersIn`, `HomeBeadles`, `BelowIn`. Every "Able == 0, so it is lost" is a trap.
- Every order to a nest ends in `GiveHouse`. What an order must end belongs there, not in each caller.
- A nest's first body is no name for it: its Id changes when others join. Use the household's slot and clear it in the `House` hook.
- The computer Hive and a strip: it never falls, so "done" for an attack can't be "it fell" (`AirDone`). Its place in the Hive's list is a piece seen whole, not its middle.
- A bug at rest is stepped one tick in sixteen (`Still`, `Bugs.cs`): never gate its own thought by `_tick % n`, or it may never come up. Use its dice.
- A deed on an aircraft is an `FxKind.Wall` with P below nought (-1 - its place in the list).
- A settings key is the field's name in `BattleData`: a block in a data file must have the same name as its field, and no number may be called `looks` (the check skips that word).
- What the computer's humans spend on anything that isn't life goes through `HumanSpares`, not `HumanAfford`.
- An order of the computer's lands 2.5 s after it was decided. What must hold then is asked in `HumanMay`, through our side's eyes (`Through`).
- `PeopleWaiting` counts every line of ours: leave out a new kind of make that isn't people.
