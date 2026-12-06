# b5-contracts (C0): Build 5 / v0.1 contracts

Branch `build5`, worktree `E:/Dirtside-data/wt/build5`, cut from `main-dirtside` 2832bea. Brief: EXEC5.md section 6.
This run was cut off once after step 4 (step 5 was in the tree, uncommitted); the second run picked it up from there.

## Status
- [x] 1 Removals and words (85e9ac6)
- [x] 2 Version 0.1.0 (d6a1bff)
- [x] 3 Joint files (a67fb66)
- [x] 4 State fields (727c9b8)
- [x] 5 Stubs and hooks (abcca81)
- [ ] 6 FrameRenderer hooks
- [ ] 7 Paint table
- [ ] 8 Keys
- [ ] 9 Data and settings
- [ ] 10 Docs
- [ ] 11 Checks

## Joint-file lines
- `View.cs`: `BodyPose` (Stand, Crouch, Prone), `BodyView.Pose`, `BodyView.Broken`, `PlaceView.RuinAge`, `PlaceView.Waiting` and `Short`. Defaults: Stand, false, 0, false.
- `WarView.cs`: `Good.Rockets` at the end, `Cost.Rockets` (last, default 0), `Purpose.RepairDepot`, `Made.Sower` (was the gun truck's make), `Made.Refill` gone, `HeaveView`, `WreckView`/`WreckKind`, `BuildGuess.Blocker`/`Outside`, `AideLinePart`, `BuildingNow` Flooded/LastSeen/Dug/Waiting/Doomed; `IWar` `CopyHeaves`, `CopyWrecks`, `InInfluence` (true), `EdgeDepth` (1e6), `InfluenceEdge` (1e5), `InfluenceVersion` (0).
- `Orders.cs`: `OrderKind` Detach, Repair, Deconstruct, FireMission appended (Mend kept); `Order.Force`; `SteerKeys.Slide` and `Legs`; `SteerNow` rocket fields; `ManInfo`, `CopyMan`, `CopyMade`, `DetachWhy`.
- `PlayPart.cs`: nothing new (only `c.Direct` reads elsewhere).

## Removals
- Fill a squad: make row, `Made.Refill`, `Refill()`, `RaiseInto`, slider, panel and bar buttons, tutorial line, refill tests (B3KitTests, WarBuildTests), docs lines.
- Yard box: `Purpose.YardBox`, war.json row, works.json key, research words. Supply depot keeps `goodsRoom` 200 for factory goods apart from ammunition.
- Words: arm(s) to inserter(s), "Take up belts and arms" to Deconstruct, Depot to Supply depot, "First: ..." to "Needs research: ...", the commander's ring to base line in player text.
- First person hides side panels, build bar, map and orders panel; T brings them back.

## State (saved or marked)
Body.Heavy, Pose, PoseAt; Squad.Forced, AnchorX/Z; Structure Doomed, Edge, Waiting, Short, RuinAt, Claims[64], Dug mask, bug building's seen copy; Ride Legs, RocketsLeft, Rippling, AimYaw/AimPitch (NaN), ArmPhase; AideRole.Garrison; WarState.Wrecks with working AddWreck/ClearWreck/WreckNear/CopyWrecks (`War/BattleSim.War.Wrecks.cs`; belt wrecks' own is now ClearBeltWreck). The wound roll is real: light (medics.light 0.4) or heavy.

## Stubs (which track fills them)
- `War/BattleSim.War.Crews.cs` (builders W2): `CrewOf`, `TakeIdleWorkers` (true), `GiveBackWorkers`. Called by the make line (squad, Engineers, Plough, Sower) and the gun works' Sower.
- `War/BattleSim.War.Cover.cs` (builders W2): `IsDug` (today's dug test), `IsFlooded`. `Battle/Footing.cs` (liquid-sim W2): `Flooded` (false).
- `War/BattleSim.War.DigIn.cs` (builders W2): `StepDigIn` once a second.
- `Battle/BattleSim.Pose.cs` (men W2): `PoseAim`, `PoseHide` (1), used in Shot spread, Round, spray and splinters.
- `War/BattleSim.War.Influence.cs` (place-rules W3): `InInfluence`, `EdgeDepth`, `InfluenceEdge`, `InfluenceVersion`, `NeedsInfluence`, `OutsideWords`. CanBuild order: lock, poles, influence, grid and ground; lines skip it.
- `War/BattleSim.War.Deconstruct.cs` (place-rules W3): `MarkDeconstruct` no-op; OrderKind.Deconstruct routed to it.
- `War/BattleSim.War.RepairDepot.cs` (supply W2): `StepRepairDepots` once a second, `TakeRockets` (0).
- `Battle/BattleSim.Detach.cs` (select W1): `Detach` refuses "Not built yet"; Detach orders routed first in `Give`.
- `Play/CommandsIntent.cs` (place-rules W3): `IntentCursor` (Hammer, Wrench, Enter, Attack, Clear) and `CursorNow`.

## New data keys
(step 9; records already in `War/Build5Data.cs`, read with defaults when a block is missing)

## Checks (and how each was broken)

## Questions for the owner
