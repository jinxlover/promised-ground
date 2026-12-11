# v0.3.6 contract (wave 0): report

> **11 December 2026: most of this contract was taken out** (the owner: fixes only, no game enders). What stays and what went: `docs/reports/v036-strip.md`.

Work on `main-dirtside` in the main checkout. Plan: `E:/Dirtside-data/v036-prep/plan-v036-contract.md`. The full contract (names, hooks, who owns what, join order, changes to the
plans): `E:/Dirtside-data/v036-prep/contract.md`. Every track branches from the tip of `main-dirtside` after this report's commit.

## Done
- **D01** (crash fix): the building list is walked by index where a loop can add a building: Deconstruct gangs (the real crash), bug works growing, kit fitting, blasts on walls,
  a section landing, and five more as free safety. The house rule is written beside `Place`.
- **D02**: the crash check's script waits for the rules before it reads them.
- **Shared ground for five tracks**: one contract file (`Battle/BattleSim.V036.cs`) with every hook written at its call site and left empty; new order, purpose, lesson, ground op and
  liquid kind; the bore and legs view records; the idle flag on groups (filled for squads); the Hive's record counters; the saved state; the data rows and numbers with a settings
  line each; the fourth build page's name; online protocol 7 (game and lobby) with two new panels, the deep crater and the flood op, written in docs/ONLINE.md section 14 first.
- **Nothing new is offered yet**: the Bore rig can't be built, the research and the Hive's lesson are hidden by row flags, until the bore track flips them.
- Docs: CONTROLS 1l (keys settled, one heading per track), GAME_BIBLE 8.53 (empty, for borelook), the v0.3.5 release lists folded into `tools/release_needs.txt`.

## Report lines (View/WarView/Orders changes)
- `Sim/Orders.cs`: OrderKind.Bore; GroupInfo.Idle (last field). `Sim/WarView.cs`: Purpose.Bore; BoreNow, BoreInfo, LegNow; IWar CopyBores, BoreInfo, CopyLegs (defaults).
- `Net/FrameWriter.cs`: panels Bores, Legs; HeadNow.Bore. Protocol 7.

## Choices made (no owner question; reasons in contract.md section 9)
- New rows hidden by row flags (canBuild, canMake, canLearn), so the game plays as v0.3.5 until each track flips its own.
- The households' order line is `bugPlayer.houseOrders` (the plan's `queueMost` already existed for something else).
- Households' "arrived" is checked once a second from one place (there is no arrival point in a war's household step).

## Build
Release: 0 errors, 22 warnings (all old). Server type check clean. No tests run, the game not run (the owner's rule). A static data check found no new fault.

## Not done
- Nothing from the contract plan. The Great Works row in GAME_BIBLE is left to borelook (it says "built").
