# v0.3.6 track v036-minds: the ship's computer builds what it decides; colony scouts search new ground; Masons heal our blasts in their holes

Branch `track/v036-minds` from `c4b0dd78`. Worktree `E:/Dirtside-data/wt/v036-minds`. Plan: `E:/Dirtside-data/v036-prep/plan-v036-minds.md`.
Merged `main-dirtside` at 8778cc36 (the strip: Deep Bore and new features out, fixes only) as 1c6716b7; the one conflict (war.json `humanAi._`) kept the strip's text plus this track's sentence, no bore words.
Release build after the merge and D16: 0 errors, 22 warnings (the old ones). No tests written or run, game not run (the owner's rule). Done, 11 Dec 2026.

| Item | What was done (file) |
|---|---|
| D03 its outlines get its Engineers | New `War/BattleSim.War.HumanBuilders.cs`: `HumanBuilders(n)` is HumanPlan's first line. Once a thought, one Mend decision (its own key `KeyMend` 10995; see review below). It picks its oldest own outline (Asked, unbuilt, not Doomed, not short of goods, not waiting for beds, no Plough coming, no team has it as Site), a home first while beds are short. The outline waits one seat delay after it is first seen, so the rules' own Choose/SendFar go first. Then the nearest Engineers team goes: an idle one, one on a line it did not lay (the commander's ring), or one stuck on its own outline that can't be paid. It never takes the commander's teams, a banded team, a held one, a queued one, a mending one or a vehicle job. `HumanMayMend` lets a single Mend through for our Engineers on our building. One war-log line per outline. |
| D04 no beds, no team (both players) | `Build.cs`: `NoBeds(s)` beside `WhyWaits`. `Choose` passes over a waiting outline with no beds, and `Teams` lets a team go from one. Its word stays "Needs homes". |
| D05 research, makes, kits wait | `HumanResearch` asks `HumanAfford` of what gets paid first (`FirstPaid`, which uses `Chain`'s order). The list is an order, so it waits and doesn't skip. `HumanMake` asks it too. `HumanKits` swaps `CanPay` for `HumanAfford`. `HumanSkyResearch` (`HumanSky.cs`) gets the same test, and research waits behind it. |
| D06 the quarry's price | `HumanMines`: the price is no longer tested before the fields. A field inside the edge waits for its mine's price, and no depot goes toward a farther one meanwhile. Fields that are all outside get their depot. |
| D07 wall first | `HumanPlan`: `HumanWalls(n)` now comes before `HumanGuns`, `HumanDefences` and `HumanStores`. `HumanPlates` is still last (`HumanBore` went with the strip). |
| D08 scouts turn | `HiveOpen.cs` `ScoutLeg`: the angle adds the trip (`Since / scoutEvery ticks * 2.60258`, (sqrt 2 - 1) of a turn so trips don't line up again soon; 0.9 came back round after 7 trips), guarded. A spacing angle like the 2.39996 and 1.3 beside it, so it stays in code, not data. |
| D16 Masons heal our blasts in bug holes | `BugRules.cs` `BlownIn` and `HiveDig.cs` `Crater(x, z, blown)` (FallsIn's and the cut tunnel's crater) now call `CraterNoted` after their `GroundCrater`. `whose` stays `Side.Bugs` (it picks the online seat). A hole the bugs or our shovels closed leaves no crater, so nothing new is noted for it. `Healable` still waits for quiet, no influence and no standing work near. hive.json `masons._` and BUG_INDUSTRY.md got one line each. Nothing bore-related. |
| Docs, data | CONTROLS 1l.1; the war.json `humanAi._` sentence. No new numbers, icons, models or register lines (nothing new to see or hold). |

## Choices (nobody asks the owner)
- **"Beds short" for "a home first"** uses the homes rule's own test (used + reserved + popSpare > cap), not `!PopRoom(1)`. It is the same moment the computer itself starts wanting a home.
- **First Engineers team from the plain store:** if it has no Engineers at all, `HumanMake` makes one even when its outlines are owed iron. Otherwise nothing could ever build what is owed (a freeze).
- **"Waited past its seat's delay":** outlines keep no placed time, so it remembers the outline it is looking at and when it first saw it (scratch, `[Save.Made]`).

## Findings for the joiner and lead
- **Wall vs the commander's ring (D07 watch point):** `CanBuild` for a wall line tests only influence, the landing box, Ridges and `_g.Fits` per piece. So a wall **may cross a trench outline**. A *dug* trench is ground, not a block, and `Fits`' slope test (steep x 2) will likely refuse a piece over it. `HumanWallLine` then tries other offsets and bearings. Not checked in game.
- **Seat key overlap (fixed after review):** `KeySwitch + works slot` (11000..13368) covered the contract's `KeyBuilders` 11010, so a waiting Mend and a works' Switch could overwrite each other. The contract's constants are append-only and tracks don't edit `BattleSim.V036.cs`, so HumanBuilders now uses its own `KeyMend = 10995` (free between KeyPlateWall 10990 and KeySwitch) in its own file. The contract's `KeyBuilders` is left unused; the lead may delete it or leave it.
- No View/WarView/SideView/Orders change. `HumanMind.cs` is untouched; the contract wrote the Mend arm.

## Crash check needs (from the plan)
A war played as the bugs at 4x for a few minutes should show:
- its Engineers sent by Mend, one of them pulled off the commander's ring
- a home first while beds are short
- a wall from the landing stone
- a player's gun pit with no beds left by its team
- colony scouts sent twice.
- a bug hole blown in by our charges, then later its crater filled with turf by Masons once the place is quiet (D16).

## Review fixes (11 Dec)
- Seat key overlap: own key `KeyMend` 10995 (`HumanBuilders.cs`), as above.
- `SendFar` (`Jobs.cs`) now skips an outline waiting for beds, as Choose and Teams do (D04), so no team walks out and sits idle there.
- D08's per-trip turn: 0.9 to 2.60258 (above).
- `war.json` humanAi note: the first wall comes before its gun pits, bunkers and Magazine.
- Build: Release, 0 errors, 22 warnings (same as before). No tests run, the game not run.
