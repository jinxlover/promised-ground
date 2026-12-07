# v0.1.1 track: opening (wave 1)

Worktree `E:/Dirtside-data/wt/v011-opening`, branch `track/v011-opening`, cut from `v011` at 10879f3. Done.

## Done
- **Colonies with the map (A6.2).** `PlanetMap.Attempt` picks them with the map's own dice (same planet, same colonies): fields with at least `colonies.fieldLeast` ore, no starting field, `fromShip`, `fromHive` and `apart` away; the richest first, no count. A colony's nests follow its field (`bugsPerOre`, between `nestsLeast` and `nestsMost`); the Hive's later places (`Spread`) size their room the same way. At the landing each stands whole: burrow, dig on its field, psy tower, two sap gardens, nests resting at home; its field is known to the Hive. Places 1..n. On the standard planet the first numbers give 5 to 9 colonies of 2 to 6 nests (seeds 3, 7, 11).
- **Waking one place at a time.** A sting at a colony nest, a colony work hurt, or our men seen within `opening.near` wakes that colony only ("A bug colony is awake"): the nests nearest the trouble at once, all within `wakeLocal` seconds; it defends itself and borrows from nobody (A6.4).
- **The Hive turns to war (A6.1)** by three rules: we go for the fortress (a sting at its own place, a Hive work hurt, our men seen within `hiveNear` and nearer the Hive than our landing), `colonyShare` of all colonies that ever stood are lost, or `patience` (120) minutes from the landing. Fighting a colony never touches the clock. After the turn: today's war, unchanged. `hive.grace` calm unchanged. Sectors are filled before the turn.
- **A colony cleared (A6.3):** "A bug colony is gone", its field shown and found (fog lifted), a weaker Hive. No loot.
- **Watchers (A6.6):** 3 groups of 12 (Psybugs among them) from the colony nearest what the Hive knows of us (the Hive's own place only if no colony stands), on the highest of a few spots about `watchAt` m from the nearest of ours it knows, facing us, a new look every `watchEvery` s. Shot at: they go home and wake nothing. A lost group is replaced (the first three free, later ones paid at nest price times 12/125). They don't count as holding their colony. The Hive knows the ship and the starter kit from the landing; everything else only from what its bodies saw.
- **Builder bugs (A6.7, A1.3):** `masons.perNest` Builder bugs in every nest of 60 or more (`Role.Mason`; stand-in: the Basket bug's body in its own pale clay look, `CrowdKind.BuilderLook`; "Builder bug" in the inspect lines). A bug work raised in the war grows only while builders work at it within `masons.reach`, `masons.build` of its pace each, at most `masons.most`; the Hive walks the nearest free builders there; with none it waits. Landing works are whole; bug holes are made whole.
- **Listening Post dots (A6.5):** no free markers (the Hive's own orbit circle stays). Every `listen.every` s each standing post hears bug groups (small dot) and colonies and the Hive (larger dot) within `listen.hear`; `CopyHeard`, `WarNow.Heard`; the small and big map draw them, legend "Heard: bugs, a colony".
- **Starter kit (item 14):** every war (tutorial included) lands with `starterKit`: mines on the nearest coal and iron fields, a hand furnace, a farm, a supply depot, an ammunition works, each where a player's own building may stand (`CanBuild`), at spots from the seed's dice, built and crewed by the landing workers. The furnace makes iron (checked). The New war page lost "A small base is unpacked already" (the kit is always there).
- **Small map (notes 17, 18):** a press uses `c.Jump`; the ship's mark larger with a white rim; our buildings and found ore at larger least sizes (`interface.json smallMap`).
- **Coal (note 19):** every lump wears its ore's `glint` on top (coal pale grey) and every found field has a faint ring at its edge (`planet.json oreLook`). Picture only.
- **Tools:** HiveTool's quiet-war check allows only the 2-hour turn and counts the landing's colonies; PlanetTool says why the Hive turned; WholeTool has a line on `War.Awake`.

## Data keys
Changed first numbers (my own keys): `colonies.fieldLeast` 180000, `bugsPerOre` 0.002, `apart` 4000 (C0's 25000 / 0.01 / 2500 gave 40 colonies of 6 nests: 30,000 extra bugs). `opening.wakeLocal` is read as seconds (the plan's reading); its doc and settings line say so. No new keys.

## Lines outside my files (smallest change each)
- `WarView.cs` (joint): `WarSetup.Colonies` (init, -1); `Works` now means the starter kit and `Standard` lands with it.
- `War/BattleSim.War.View.cs`: `WarNow.Heard` filled.
- `War/BattleSim.War.Build.cs`: bug works grow by `GrowBugWorks()`; a hurt bug work calls `WorkHurt` (its place wakes) instead of `Woken`.
- `Battle/BattleSim.Muster.cs`: `Role.Mason` gets the Basket bug's body. `Battle/BattleSim.cs`: a Mason's `BodyView.Look` is 255 (the last look). `Battle/BattleSim.Debug.cs`: "Builder bug".
- `War/V011Data.cs`, `data/battle/hive.json`, `data/battle/settings.json`: the numbers and wakeLocal lines above.
- `View.cs`: unchanged (C0's `CopyHeard` member is implemented in `BattleSim.War.Listen.cs`).

## Checks (`tests/Dirtside.Sim.Tests/V011OpeningTests.cs`, 9, about 45 s together) and how each was broken
Kit stands and smelts (broken: no hand furnace). Colonies whole and sized by field (broken: no second garden). Same planet, same colonies (broken: luck from a fresh dice). A colony wakes alone (broken: every sting turns the Hive). Each turn rule (broken: the clock rule taken out). Builders (broken: works grow with nobody). Watchers within watchAt plus or minus 60 m, from a colony (broken: sent from the Hive). Listening post hears a colony and nothing beyond (broken: hears everything). Save and load mid-opening (broken: `AwakeAt` marked not saved). All seen failing, then passing.
Also kept true: WarTests (its stale `ANewPlaceHasItsOwnBurrow` reflection call fixed: it failed on v011 before this track), SleepAndSquadTests, WarHiveTests. WarBuildTests got `Works = false, Colonies = 0` on its standard war; four of its checks (`GunWorksHowitzerPit...`, `ShellsAndRifles...`, `WithNoEngineersNothingRises`, `TwoTeamsBuildNear...`) fail the same way on v011 without this track (checked on a clean copy): not from here, left for integration.
Found and fixed on the way: a line comment I added had cut off the bugs' gnawing at walls (WarTests caught it).

## Not done
Nothing in the brief left out. Bug trenches are not in v0.1.1 (the owner). Docs and HOW TO PLAY are the docs track's.

## Please try this in the game
1. Land on the standard planet: the starter kit stands by the ship and starts working; coal lumps show pale tops and a ring.
2. Build a Listening Post (research Listening): red dots for bug groups, larger ones for colonies.
3. Look about 320 m out from the base: three small groups on high ground facing you. Shoot one: it walks home, nothing else wakes.
4. Attack a colony: only it fights ("A bug colony is awake"). Clear it: "A bug colony is gone", its field is yours.
5. Clear half of them, or go near the Hive, or wait two hours: "The Hive is awake", and today's war begins.
6. Watch a new bug work rise: pale Builder bugs stand at it; kill them and it stops.
7. Press on the small map while following a squad: the view goes there and stays.

## Questions for the owner
1. **Hive near rule:** our men count only when the Hive's bugs see them and they are nearer the Hive than our landing (on the tiny test ground the two stand 600 m apart). Fine?
2. **Colony count:** 5 to 9 on the standard planet with the first numbers (rich fields of 180,000 ore, 4 km apart). More or fewer? (F1: "How a war opens", "Colonies".)
3. **The Hive knows the kit:** it saw the ship come down with the starter kit, so the watchers keep 320 m from the kit too. Fine?
4. **Builder bug look:** the Basket bug's body in a pale clay shell, labelled "Builder bug". Name slot is yours.

## Review (6 Dec 2026)
Read the whole track against the brief, A6 and A3 notes 17-19 and item 14. Found and fixed:
- **The starter kit could stand on the guns and the people.** It was placed before the howitzer and mortar pits, the squads, engineers, trucks and workers, at random spots within 220 m, so a kit building could cover a gun pit or bury men in a solid footprint. Now it is placed after them, and a spot with anybody of ours on it is refused (`PeopleUnder`, `War/BattleSim.War.cs`). New check `TheStarterKitStandsOnNobodyAndOnNoGunPit` (8 seeds; broken once by putting the kit back first: failed; fixed: passes, with the kit-and-iron check).
- **Note 18 was half done:** the ship's mark had no word beside it on the small map. It now says "Ship" (`WarMap.cs`).
- **The map's key box was too short** for the new "Heard" line (its last line ran out of the frame): 20 points taller.
Looked at and fine: the three turn rules, colony waking alone, watchers, builders, listening dots, saves, no per-tick allocation, player text.
