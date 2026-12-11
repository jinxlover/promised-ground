# v0.3.5 track v035-raid: C17 "Take one alive"

Worktree `E:/Dirtside-data/wt/v035-raid`, branch `track/v035-raid`, from `9b10f077`.
Plan `E:/Dirtside-data/v035-prep/plan-v035-raid.md`; design `E:/Dirtside-data/v033-prep/13-objectives.md` section 3.

## State
Done, 11 Dec 2026. Release build: 0 errors, 22 warnings (the old ones). No tests written or run, the game not run.

## What it does
- **Take alive** (squad panel, row 5's free cell, no key), then a click on a bug Warren: the squad clears it; in the nursery its first man takes one young
  instead of breaking it (the rest are broken as before). The young lies in a cradle outside the Warren's nearest way out.
- Once the squad is out and within `raid.again` m, four men lift it (the crate lift, `Young` lifts) and carry it at `raid.pace`. Never set down for danger.
  A carrier falls: set down, taken up again by itself. Unload / Get work on it as on a crate. **Unload on the ship**: studied `raid.studySeconds`;
  the ship's panel says "Study 2:10"; then it is gone and the head research gains `raid.studyShare` (held in `StudyOwed` until a paid research is at the head).
- Every `raid.callEvery` s the young calls: its colony wakes and turns toward it, the Hive learns the spot, a Psybug near men within `raid.callReach` may summon.
- Unguarded (no man within `raid.guard`): the nearest free Basket bug or Biter of its colony (within `raid.fetchReach`) fetches it home on its back; at a living Warren
  the young is whole again (egg bit cleared). Bugs never gnaw it. It can be destroyed (a ruin, the young dead); our own shells hurt it too.
- The ship's computer player raids (never before `raid.aiFrom` minutes, every `raid.aiEvery`): a Clearing squad and an escort, carried to the ship, guarded while studied;
  losing it, it calls a shelling on it. Spectate never raids.

## Choices made (nobody asks the owner)
- Three numbers of raid's own, appended to `RaidData` with settings lines: `again` 30, `fetchReach` 300, `aiMost` 8 (the design named none for these).
- The cradle waits by the Warren until its squad comes out (a carrying team picked from men still clearing could stall the clear). Any move takes them out.
- The model uses the nursery's own grub shapes (`grown.sweep`/`blob`, three young as the `warren_young` piece, half again as big), no paste hollow: the sling is the hollow.
- The ruin is `cradle_ruin.place` (the game's naming), not the plan's `cradle_broken`.
- The carriers' hover says "Carrying the cradle" / "Fetching the cradle"; the squad card says what it says today (no new squad word).
- Take alive's refusals ride `FetchWhy` (as Get crate's): "Not a warren", "No young left", "One at a time", "Too few men", "Can't go in".

## Review fixes (11 Dec 2026)
- **The study at the ship was cancelled from the broad sides** (confirmed). The cradle is set down on a ring round the ship's middle (its longer half + `raid.shipOut`),
  because a crate never stands within a building's longer half (CrateFits). The study now holds while the cradle is within that ring plus `supply.crateSetFrom` + 1 m
  (`AtShip`), the same reach Settle can move it; the box test (`ShipNear`, + `raid.shipReach`) is kept only for where an Unload click counts as on the ship.
- **The computer's raid**: stage 3 (guarding the study) now refreshes its clock while studied and, if the study breaks off, goes back to stage 2, where the cradle is
  claimed for its squad again so its team takes it up; the `raid.aiMost` give-up now applies to every stage. No raid can hold its squads forever.
- **Deconstruct on a cradle** (confirmed): the panel shows neither Deconstruct nor Store for a cradle, and the rules never mark one (click, drag, or its guess).
- **Numbers in code** (confirmed): six appended to `raid` with settings lines: `shipReach` 6, `shipOut` 3.5, `doorOut` 2.5, `wishSeconds` 30, `aiTell` 20, `fetchMore` 150.
- **Not confirmed note** (men in rooms near the cradle): made sure regardless. A cradle whose squad is still inside its Warren counts as guarded, so bugs never fetch it
  while the clear goes on.
- Left as is: `BuildingKind`'s small closure before CradleKind is cached (once per war, not per tick).
- Shared files touched for these: `War/BattleSim.War.Deconstruct.cs` (three conditions), `Play/WarPanels.cs` (two conditions). Release build: 0 errors, 22 warnings.

## Shared files touched (outside raid's own), each a minimal hunk
- `War/BattleSim.War.HiveMail.cs` (bugs'): one `case ErrandCradle` line in `OnErrand` (the contract had none).
- `War/BattleSim.War.Build.cs`: `Gnaws` never at a cradle; `HurtWall` lets our own side hurt a cradle.
- `Play/CommandsOrders.cs`, `Play/CommandsDraw.cs` (orders'): TakeAlive's click goes to `CrateClick`; its help line.
- `Play/HoverLabel.cs`, `Crowd/CrateDraw.cs` (no owner): the carriers' words; the carried cradle drawn (new `Crowd/CradleDraw.cs`).
- `War/V035Data.cs` (contract's): three numbers appended to raid's own record. `docs/ONLINE.md` 13: one line (the cradle on the wire).
- View.cs/WarView.cs/SideView.cs: not changed. BuildingNow.Study is filled by the contract from `Structure.Study` (raid sets it on the cradle and the ship).

## For the joiner and the lead
- `LiftNow` bay shares of -1 (`BattleSim.CradleMark`) mean "a cradle".
- New files the game opens: `tools/release_needs.d/v035-raid.txt` (cradle.place, cradle_ruin.place). Card `assets/ui/cards/building.cradle.png`, icon `order.take_alive`
  (`tools/icons/v012/v035raid.py`): remake the sheet after the last join.
- Crash check: plan section 7 (Take alive, carry, Unload, Get, study, unguarded fetch, a bug war run past 30 minutes, save and load mid-carry).
