# b4-belt-bugs (Build 4, item 8: what bugs and blasts do to the factory)

Branch `track/b4-belt-bugs`, worktree `E:/Dirtside-data/wt/b4-belt-bugs`, cut from `build4` after the wave 4 join (f9e6b23). The game was never run.

## Done (built in, no switch; "we burn, they recycle")
- **Blasts break belts and arms** (ours and theirs, anything that calls `Blast`), through the `BreakWorks` hook (`War/BattleSim.War.BreakWorks.cs`, the C0 file for this hook). Within `works.bugs.break` x the blast's torn-to-pieces radius, every standing belt tile and arm becomes a **wreck**: what rode on the tile **falls** and lies with the wreck; a **ghost** of it waits where it stood, already paid for, and **Engineers mend it** like any ghost. Poles there fall too (the power track's `CutPolesNear`). News, at most every 30 s: "A blast broke belts in a yard: Engineers will mend them".
- **Mended:** the wreck goes, and what fell there is picked up and goes back to the ship (also if the player takes the ghost up).
- **Porters raid belts.** Every 5 s the Hive notes loaded belts (one tile in the middle of each loaded run, up to 64). Once the calm is over, a Porter with empty claws within `works.bugs.reach` of its burrow is sent to the nearest one where nothing was fired lately (at most `works.bugs.porters` to one belt). There it lifts what rides on that tile into its load (up to `hive.basket` of one kind), waits for more if the tile is empty, and walks home with it; the Hive gets it. Goes on while the belt carries anything. News, at most once a minute: "Bugs are carrying goods off our belts".
- **Bug carriers take wrecks home as iron:** any worker bug (a Porter, or a worker at home) goes to the nearest unclaimed wreck within reach, pulls it apart (`works.bugs.pull` s), and carries its iron plus everything that fell there home as iron. Then nothing is left to mend; the belt must be laid again. Wrecks come before belts.
- **Threads:** the Hive decides once a second on one thread (`WorkHive`); bug steps only walk (`Toils`, any thread) and ask by deed (`FxKind.Toil`); lifting and taking are done when the deed is handled, on one thread. Nothing allocated per tick.
- **Numbers** (`data/battle/works.json` `works.bugs`, each with a settings line under War > Factory): reach 1500 m, lift 0.5 s, pull 6 s, break 1 (share of the radius), porters 2.
- **Saved:** wrecks live in `YardBook` (fixed arrays, saved with the war); the list of loaded belts is scratch, marked `[Made]`, made again every 5 s.

## Files outside my list (smallest change each)
- `War/BattleSim.War.BreakWorks.cs`: the C0 hook file `Fight.cs` calls; my brief named the hook, so I filled it there (Fight.cs unchanged).
- `War/Build4Data.cs`: `WorksData` gains `BeltBugsData? Bugs = null` at the end, and the record.
- `data/battle/works.json`, `data/battle/settings.json`: the `bugs` block and its five lines.
- No joint changed (`View.cs`, `WarView.cs`, `Orders.cs`, `PlayPart.cs` untouched).

## Checks (`B4BeltBugsTests`, each seen failing once)
1. `ABlastBreaksTilesAndDropsItems`: a 5 kg blast on a loaded belt; tiles stand no more, ghosts wait, items fell into wrecks; mended, wrecks go and the ship gets the fallen ore. Broken by not spilling the tile: failed ("0 items fell").
2. `APorterOnABeltLiftsAnItem`: a Porter sent to a loaded belt walks there and lifts ore; the belt has that much less. Broken by `LiftFrom` lifting nothing: failed.
3. `BugsAreSentToBeltsAndWrecks`: the Hive sends Porters to a loaded belt by itself (at most 2), and a blast's wreck draws a carrier. Broken by `Raids` refusing: failed.
Also run once: `EverythingIsSavedOrMarked`, `EveryNumberIsDescribed...`, `SettingsTests`, `B4YardsTests` (6): all pass. Solution builds; no new warnings.

## For other tracks
- **yards-look / docs:** a wreck shows today as the belt's ghost (Built 0). A wreck mark (scrap on the tile) would need a view: `YardBook.WreckUsed/WreckX/WreckZ` hold it; not in the joint yet.
- `BreakGridNear` in Yards.cs (takes up, items to the ship) is no longer what blasts use; left as is.

## Please try this in the game
1. Lay a loaded belt, then shell it with your own mortar: do tiles turn to ghosts, does the news say so, do Engineers mend them, and does the ore that fell come back?
2. Leave a loaded belt unguarded after the calm: do Porters walk up, lift goods and carry them away? Put a squad there: do they stop?
3. Break a belt and leave it: do bugs come for the wreck, and is the ghost gone afterwards?

## Questions for the owner
1. A blast also cuts power poles in the same radius (no ghost; lay them again). Fine?
2. Mending is free (Engineers' time only); if bugs take the wreck first you pay again. Fine?
3. (Answered in review: taking up a broken belt's ghost now pays back as one that stood, not the full price.)
4. Porters walk up to 1500 m from their burrow for belts and wrecks. Is that the leak you want?

## Review (wave 5)
Read the whole diff against build4. Built as asked: blasts break belts and arms into wrecks with ghosts Engineers mend, items fall, Porters lift from belts by deed on one thread, bug carriers take wrecks home as iron; numbers in `works.bugs` with settings lines; wrecks saved, scratch marked; no switch, no per-tick allocation. Fixed:
1. **Breaking your own belts made iron.** Taking up a wreck's ghost paid back the full price of a fresh ghost, though it was never paid for again (a standing belt pays back `builders.takenDown`). Now a wreck's ghost pays back as one that stood (`IsWreck` in BreakWorks.cs; one word in `TakeUpGridAt`, Yards.cs). New check `ATakenUpWreckPaysBackAsOneThatStood`; seen failing once with the fix taken out ("paid back 1 iron; one that stood pays back 0").
2. **Raiders under fire kept raiding.** Bugs were only sent where nothing was fired lately, but once there they stayed while a squad shot at them. Now a raid with empty claws ends when something is fired there (`QuietAt` in `RaidGoesOn`); a bug already carrying goes home.
Checks run once after the fixes: `B4BeltBugsTests` (4) pass. Not run: the game (the owner plays it).
