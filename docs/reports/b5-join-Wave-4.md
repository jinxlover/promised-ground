# Join Wave 4 into build5

Joined into `build5` (worktree `E:/Dirtside-data/wt/build5`), on top of 9bbb6a0 (Wave 3 join). Art branches (`art/b5-*`) are not joined here.

| Track | Result |
|---|---|
| `track/b5-vehicles-wire` (5 commits) | Merged, no conflicts. Bench seats, wrecks that free their place, models picked by health, riders seated, the Plough driven by T. |
| `track/b5-plough` (13 commits) | **Conflict in `Crowd/CrowdKind.cs`**: both tracks loaded the Plough. Kept one loader, as the plough report asked (see below). |
| `track/b5-commander` (8 commits) | Merged, no conflicts. |
| `track/b5-buildings-wire` (5 commits) | Merged, no conflicts. |
| `track/b5-look-wire` (20 commits, with look-sheet's) | **Conflicts in `War/Build5Data.cs` and `data/battle/planet.json`** (the look block). |

## What the join changed
- **One Plough loader.** The plough track's `CrowdPlough.cs` loads the Plough: its hull, the chain of five pieces, the arm and the dig cycle, or the stand-in boxes. `CrowdKind.Load` sends "plough" there first. It now takes the assets folder (so vehicles-wire's checks can point it at a test folder) and reads the sidecar's variants (the wreck) through vehicles-wire's `Vehicle` reader.
  - Removed from vehicles-wire: its second chain reader (`ChainLink`, `Chain`, `ChainStowed`, `Tip`, `DigCycle`, `DigKey`), its reshaped Plough stand-in, and `DrawnAs["plough"]`. `Vehicle` no longer reads the turret and gun from a sidecar that has a chain, so the Plough's pieces are not overwritten. `Vehicle` returns nothing now.
  - `TruckModelTests` (picture): the Plough's fixture sidecar now has a dig cycle (the plough loader needs one). It expects 5 pieces, the stick's stowed angle from `Arm.Stowed`, and the "BROKEN FILE for the Plough" line. The art-files check reads `Arm.Keys`.
- **A driven Plough:** both tracks stopped it digging. Kept vehicles-wire's line (it also stands still) and dropped the plough track's second line. The comment now covers both.
- **The look:** `PlanetLook` lives in `War/PlanetLook.cs` (look-wire). The plough track had added its own `look.dust` (ash grey [0.20, 0.19, 0.18]) and `DustOr`. Look-wire has a required `dust` slot: the earth thrown up from open ground, at today's colour. Now there is one slot. The Plough's earth at the bite and the dump uses it (`EffectsPart.Dust` = `Earth`), so it changes with the planet's look when the owner approves it. planet.json's note says so.
- **Doc lines:** the commander's CONTROLS line is added to the "Hand to the commander" row (a base line all round the base; Advance leaves a quarter at home). Its GAME_BIBLE row ("Base line") was already in 8.14. The other tracks wrote their own docs on their branches. The rest go to the W5 docs brief: HOW TO PLAY for the commander, VEHICLES/GAME_BIBLE lines for wrecks (vehicles-wire), and T for the Plough.

## Build and checks
- `dotnet build Dirtside.sln -c Release`: 0 errors after each join.
- Checks run once (`--max 3`), only where the join changed how things work:
  - Dirtside.Tests TruckModelTests and PloughDrawTests passed (4). Broke them once on purpose by removing the wreck read from the Plough loader: `Missing_or_broken_files_fall_back_without_throwing` failed. Then restored.
  - Dirtside.Sim.Tests TruckModelTests and B5PloughTests passed (7).
  - LookSheetTests, LookWireTests and PloughDrawTests passed (7).
- **View.cs joint line:** the plough track appends `HappeningKind.Plough` and a line on `BodyView.AimPitch` (the Plough's arm: NaN when stowed). The other four tracks did not touch View.cs.

## Loose ends (for integration)
- Vehicles-wire: smoke over a damaged truck and over a new wreck (W 7.8) is still not wired. `EffectsPart.cs` is free now.
- Vehicles-wire's art test (`DIRTSIDE_ART_ASSETS`) now goes through the plough loader. Run it once against art/b5-vehicles when that branch is joined.
- The plough track's `plough.crew` settings line is no longer read (plough question 4).

## Questions for the owner
These still stand from the track reports: vehicles-wire 1-3, plough 1-4, commander 1-3, buildings-wire 1-2, look-wire 1-3. One more from this join:
1. The Plough's thrown earth is now the same colour as the earth any shell throws up: today's brown, and whatever the approved planet look makes it. The plough track had chosen ash grey. Default: one colour for both.
