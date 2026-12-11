# v0.3.6 strip: the Deep Bore and new features taken out (11 December 2026)

The owner, 11 December 2026: *"We dont need to worry about late war and megastructures or game enders or wonders ok?"* and *"focus on patches/fixes for now and no new
features unless I specifiy"*. So v0.3.6 is fixes only. This step took out of `main-dirtside` everything the v0.3.6 contract had added for the cut items. Done directly on
`main-dirtside` in the main checkout, one commit.

**Taken out**
- The Deep Bore (D09-D15, D17-D19): `OrderKind.Bore`, `Purpose.Bore`, `Lesson.Sinking`, `GroundOpKind.Flood` and the Crater op's deep bit, `Liquid.Water`, munition 22, InspectBug 22 and
  the words "Digging deep", `BoreNow`/`BoreInfo`/`HeadNow.Bore`, panel Bores, `IWar.CopyBores`/`BoreInfo`, `BoreState`, `WarState.Bores/HoldUntil/BoreWrecked`, `BoreData`
  (`V036Data.cs`), `HumanAiData.BoreWorth`, `HiveData.BoreWorth/BoreKeep`, `LiquidData.WaterDries/WaterSoaks`, every bore hook (`StepBores`, `HumanBore`, `HiveBore`, `HqHolds`,
  `BoreDangers`, `BoreClamp`, `CollapseUnder`, `BoreOrder`, `BugBore`, `HumanMayBore`, `HumanBoreAim`) and their call sites (Wreck's headquarters guard, the heart's sliver,
  HurtWall's clamp, the danger sweep, HumanPlan's last line, StepHive, HumanAttack's aims, GiveWar, BugGive, HumanMay, `Fits`), `MoreBlast`/`MoreVs` arms, `Solid`'s BugHole line,
  the `CanMake`/`CanLearn` row flags (only the bore used them), `Earth/Earth.Bore.cs`, the bore data rows (`bore_rig`, `deep_mouth`, `deep_bore`, lesson `sinking`), the `bore` block and
  every bore settings line, the fourth build page "Great works", GAME_BIBLE 8.53, the ONLINE.md bore parts, the CONTROLS bore lines.
- Legs and the households' Shift-queue (D20-D22): `LegNow`, panel Legs, `IWar.CopyLegs`, `Structure.LegX/LegZ/Legs`, `HiveMind.QueueX/QueueZ/QueueKind/QueueN`, `SizeHouseQueues`,
  `Step036`, `HouseQueued`, `HouseArrived`, `RallyLeg`, `MusterLegs`, the households' `GroupInfo.Queued`, `RaiseHouse`'s queue clear and the `HouseRaised` hook, `rally.legsMost`,
  `bugPlayer.houseOrders` and their settings lines.
- D25-D28: `BugRepeat` (BugGive's Make with Force is plain `BugMake` again), `HivePlace.Repeats`. The contract had no multi-place, Ctrl+double-click or end-panel Numbers code.
- The window's hook files `Play/WarMap.V036.cs` and `Play/WarPanels.V036.cs` and their calls; HoverLabel word 22.

**Kept**
- D01 (the index loops, BlastWalls included, and the house-rule comment beside `Place`) and D02 (the smoke script waits).
- For minds (D03-D08): `KeyBuilders`, the `HumanMayMend` hook and HumanMay's Mend case. D16 needs nothing from the contract (`CraterNoted` exists).
- For bughand (D23, D24): `GroupInfo.Idle` (filled for squads, bands, vehicles and Engineers by `IdleOf`; for households through `HouseIdleOf` and the `HouseIdle` hook), and the
  bug counters in `WarRecords` (`BugsGrown, BugsLost, HousesRaised, LoadsStripped, PlacesGrown, PlacesLost, CratersHealed`).
- `tools/release_needs.d/v035-*.txt` folded into `tools/release_needs.txt`. CONTROLS 1l with headings 1l.1 (minds) and 1l.5 (bughand) only.

**Protocol: stays 7.** `GroupInfo.Idle` grows a record the frame carries, so the wire differs from v0.3.5. `Wire.Protocol` 7 and server `PROTOCOL` 7 kept; ONLINE.md section 14 now
names only that. `WarRecords` is never sent.

**Checks:** Release build 0 errors, 22 warnings (the same old ones as the contract's). `server`: `npx tsc --noEmit` clean. No tests, the game not run (the owner's rule). With
minds and bughand unjoined the game plays as v0.3.5 plus D01 and D02 (the idle flag is filled but nothing reads it yet). View/WarView changes: `WarView.cs` back to v0.3.5;
`Orders.cs` keeps only `GroupInfo.Idle`.

**For the joiner** (both tracks branched from `c4b0dd78`, before this strip)
- **minds:** expect conflicts in `HumanPlan.cs` (its `HumanStores...` line beside the removed `HumanBore(n);` line: keep minds' line, drop `HumanBore`) and in war.json `humanAi._`
  (keep minds' sentence, drop the contract's "boreWorth ... v036-bore" part). Nothing minds uses was removed.
- **bughand:** its `BugHand036.cs` will not build as it stands: `HouseRaised` and `BugRepeat` have no declaration any more (implementing partials without one: CS0759), `HouseIdle`
  reads `m.QueueN` and `w.Bores[1]` (gone), and the D25 repeat code (`HivePlace.Repeats`, `QueueNow.Shell`, BugHand.cs's `MakeWhy`/`Repeated`) is a cut feature. Count
  `HousesRaised` with a plain `++` in `RaiseHouse` instead of the hook; drop the queue and bore tests from `HouseIdle`; take the repeat code out.
  `War.cs` `RaiseHouse` and `HiveGrow.cs` `BeginHive` may conflict where this strip took out the queue lines: keep bughand's counting lines, not the queue or hook lines.
- The lobby must be redeployed with `PROTOCOL` 7 at release (as before).

**Ideas for the owner, not done:** none new from this step.
