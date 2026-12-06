# v0.1.1 track supply (wave 1): report

Branch `track/v011-supply`, worktree `E:/Dirtside-data/wt/v011-supply`, cut from `v011` at 10879f3.
Plan: `A2-supply-crates.md` with the owner's answers 1-7 and the follow-up, EXEC011 sections 0 and 7 (q12, q14, q15).

## Status: done

## Done
- **Trucks carry no ammunition.** The ammunition half of the truck planning is gone (depots no longer fill each other; `Haulage.Extra` gone). Trucks keep ore, food, iron, coal, works inputs and finished guns.
- **Works to supply depot.** Where an inserter takes from the works (a yard), belts carry it. Where none does, idle workers carry it by hand (`supply.handRounds/handShells/handRockets` a trip, at `carryPace`) to the emptiest supply depot by share of room, the nearest on a tie; the ship counts as one. Rockets reach the repair depots the same way. Planned once a second beside the trucks (`PlanCarries`, fixed arrays).
  - A carrier is never taken mid-trip: checked in `FreeHand`, `IdleWorker`/`TakeIdleWorkers`, crewing in `Workers()`, `IdleHand`, `GoingHome`. Nobody goes home while ammunition waits for a supply depot with room. With nobody free on the field, one comes out of the ship.
  - A works full of ammunition says "Waiting for workers", or "Waiting for a belt" when an inserter takes from it.
- **Runners fill ammo crates.** A rifle squad (not moving, not in melee, not short itself) whose nearest crate within `crateReach` is under `crateLow` full sends its runner to the nearest supply depot or the ship. He takes what the crate lacks of each kind (`runnerRounds/Shells/Rockets`), walks back at `carryPace`, fills it and rejoins. A squad short of ammunition sends its runner to the nearest store, so a crate near the line wins.
  - Runners never leave while their squad is in melee (a bug among them or at arm's length).
  - Promises are freed when the runner dies, is broken or taken off, or when the crate or supply depot falls or is marked for Deconstruct. A marked crate gets nothing more. A dead runner's load is lost and counted as spent.
- **Gun pits.** A man of the gun's crew fetches `runnerShells` from the nearest supply depot, the ship or an ammo crate within `gunStackFrom`. He stacks them by the gun, up to `gunStack` (10; research can raise it under the name "supply.gunStack"). The gun loads only from its stack. While shells remain, two men stay at the gun. The stack is the gun pit's own store, shown as a pile of shell boxes beside it (the existing stand-in piles). Words: "No shells near", "Waiting for shells".
- **The ammo crate** counts as a store for squads, bunker runners, the Ox, the howitzer tank and gun crews. It also counts in `DepotFor` (reach `crateReach`), the Sower's rockets, the top strip and the reach ring when placing one. It is not a store for trucks, works, prices, a gun put away, yards or fall back. When destroyed it loses its contents and its ground is scorched (as for every building).
  - Who can build it: Engineers, the Construction Vehicle, workers (a Build order given to workers puts a gang round it), and a rifle squad through its own engineer: its Build order, or an outline within 40 m of a holding squad.
  - Look: olive-drab box with a darker lid, no door path. Map letter "C". Label "Ammo crate" with a fill bar, and red "Empty".
- **Panels.** The supply depot panel shows name, health and what it holds with the most it holds ("Rounds 120 / 200", ammunition red at 0), nothing else. The ammo crate panel shows the same plus Deconstruct. In the Supply panel, the walks show as lines ("Ammo works to supply depot: on its way, 2 carrying"); the "trucks fill it" sentence is gone.
- **Map.** Carry walks are supply lines, drawn red for `cutFor` where a man carrying was lost lately (picture only; sending goes on).
- **Words** for a squad short of ammunition: "Fetching ammo", "No ammo near", "Ammo crate empty", "Supply depot empty", "No ammo in the ship".
- **Tools:** `SupplyTool --chain` kills a man carrying ammunition instead of a truck. `WholeTool` no longer puts a supply depot First. One old warning in `SupplyTool` is fixed.

## Not done
- Nothing in the track is left. Not mine: the AI commander placing crates (on hold); the tutorial steps (tutorial W3); icons (cards W3); docs (`HOW TO PLAY.md:27` still says trucks carry everything: docs/textsweep W4).

## Joint lines and lines outside my files
- `WarView.cs`: `LineNow` gains `bool Men = false` at the end (a walk of men on foot; `Trucks` then counts the men).
- `BattleSim.War.RepairDepot.cs` `RocketsNear`: an ammo crate gives the Sower rockets (EXEC011 q14).
- `Places/WarYard.cs`: the crate's box with a darker lid, and no door path in front of a crate.
- `Play/WarBar.cs:351`: the reach ring is drawn for a crate too.
- `tests/.../WarBuildTests.cs` (not mine): the pit's words are now "No shells near". The two-howitzer part now passes when the Hive is down to half: crews carry the shells, so it is slower. The rifle part passes at 150 or less of 1,500: it now stops at 17, because the war around it moves differently.

## Data keys
I used the keys C0 added and added none: `supply.crate*`, `runner*`, `hand*`, `carryPace`, `gunStack`, `gunStackFrom`.

## Checks and how each was broken (each run with `tools/run.py --max 3`)
`tests/Dirtside.Sim.Tests/V011CrateTests.cs`:
1. Works to a supply depot by workers, never by truck. Broken: trucks were allowed to take ammunition, and the check failed ("a truck carries ammunition"). Broken again: supply depots were left out as a home, and it failed (the emptiest depot was not chosen).
2. A runner fills a crate from a supply depot, and the squad draws from it. Broken: the crate was left out of `Draw`, and it failed.
3. A runner killed mid-trip, then his squad killed: no crash, promises freed, load counted. Broken: promises not freed, and it failed.
4. A crate marked or destroyed while a runner walks. Broken: the Deconstruct mark was ignored, and it failed.
5. No runner goes while his squad is in melee. Broken: the melee test was dropped, and it failed.
6. A gun crew stacks shells up to 10, and the gun fires from them. Broken: the cap was raised by 4, and it failed ("14 shells stacked by one gun"). The first version passed while broken, so it now watches one more minute after the stack is full.
7. Save and load mid-carry. Broken: the runs were not saved, and it failed.
8. 30 squads drawing for 2,000 ticks: the carrying's own work allocates nothing. Broken: an array was made each tick, and it failed (80,000 bytes).
   Note: stepping the whole war allocates even with no crates (about 300 KB in 2,000 ticks, from way maps), so only this track's own work is measured.

Also: `WarSupplyTests.AFullDepotStillTakesShells` is rewritten (shells now come by hand into a supply depot full of ore; it failed with supply depots left out as a home). `B5SupplyTests` now also checks that an ammo crate gives the Sower rockets.
Final run: V011CrateTests 8/8, WarSupplyTests, B5SupplyTests 6/6, V011ContractsTests, the WarBuildTests check, and B5ContractsTests and V011ContractsTests in the window tests: all pass. The solution builds with no new warnings.

## Please try this in the game
1. Start a war. Build an ammo works away from any belt. Watch workers carry boxes to the emptiest supply depot (the Supply panel lists "... carrying").
2. Put a rifle squad on hold. Order an ammo crate near it (or with the squad's Build, once the command panel of select W2 has it). The squad's engineer puts it up. The runner fills it from a supply depot and comes back. Click the crate: "Rounds 1 / 24" and so on.
3. Let bugs reach the squad. The runner stays while they are in melee.
4. Build a howitzer pit near a supply depot with shells. One of the crew carries shells and stacks them by the gun (up to 10), and the gun fires from them.
5. Mark a crate for Deconstruct while a runner walks to it. He turns back, and nobody else is sent.
6. With every worker crewing, ammunition waits at the works ("Waiting for workers") until you make more workers.

## Questions for the owner
1. **The ship as a supply depot.** For choosing the emptiest, I measured the ship against one supply depot's room. So a new supply depot fills before the ship.
2. **Crews come first.** Workers fill crews before they carry. With every worker crewing, ammunition waits at the works until you make more workers.
3. **A crate trip.** A runner goes when his squad's nearest crate (within 60 m) is under half full. He takes up to 1 box of rounds, 4 shells and 2 rockets in one trip, from the nearest supply depot or the ship, however far.
4. **Two at the gun.** While shells are stacked, a crew man fetches more only if two others stay at the gun.
5. **The word "Rounds".** The depot and crate panels say "Rounds" (your example). The top strip still says "Ammunition" for the same good.
6. **A runner whose crate is marked or falls while he carries** loses his load (counted as spent). He doesn't bring it back.

## Review (wave 1 review, 6 Dec 2026)
Read the whole track diff against the owner's answers 1-7, the follow-up and the brief. Found and fixed (all in `BattleSim.War.Haul.cs`):
1. **Workers pulled out of the ship for nothing.** One came out every second whenever the free men on the field were all used up exactly, even with every carry taken. Over a long war that could empty the ship of waiting workers. Now one comes out only when a carry found nobody free.
2. **Gun stack stopped short of the cap.** A crew man went only when a whole load (4) fitted, so with nothing firing the stack stopped at 8 of 10. Now the last trip carries what fits, so it fills to `gunStack`.
3. **Gun crews left in melee.** The owner's runner rule (none goes while his squad is in melee) covered rifle runners but not the gun crew's shell carrier. It now covers both.
4. **Promises to a supply depot marked for Deconstruct.** A runner on his way to a marked supply depot kept his trip, and new trips could pick a marked one. Now his trip is given up (promises freed). Neither runners nor gun crews choose a marked store.
Checked and found right: trucks carry no ammunition, and depots no longer fill each other. A carrier is never taken mid-trip: every place that picks workers checks it. Runners' promises are freed on death, a squad order, a fallen or marked crate, or a fallen supply depot. The depot panel shows only name, health and "Rounds n / most", with no First, Deconstruct or ship lines. The crate panel has Deconstruct. A crate holds all three kinds. Squads, workers, Engineers and the plough put up crates. A crate may stand outside the border (C0). The words are short.
Re-run once after the fixes: V011CrateTests 8/8 pass.
