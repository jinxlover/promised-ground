# v0.3.2 track: field (done)

Items: G10 land mines, G15 fall-back flag, G16 flares at night, G19 depot running short, G14 drill names, smoke when pinned.
Plan: E:/Dirtside-data/v032-prep/plan-v032-field.md. Contract: E:/Dirtside-data/v032-prep/contract.md. Worktree E:/Dirtside-data/wt/v032-field, branch track/v032-field
from 5acdd415. Release build: 0 errors, 22 warnings (same as before the track). No tests written or run; the game was never run.

## What is in
- **Land mines:** Engineers, Build, Land mines (Research: charges), drawn like wire. Mines are piece kind 3 in the DefenceBook, hidden from the bugs (SideSight, the Hive's Know,
  CopyPieces for bug eyes show only found ones, no worn patch). A bug of weight treading on one sets it off (our burst; never the next mine). The belt within mines.tell becomes
  found. Biters sniff mines out, are sent once a second to dig found ones out (not from patrols, answers, attacks or wild nests; never with our men within mines.calm), carry the
  mine home in their jaws and it becomes iron in the Hive. Shells break mines quietly. Engineers mend belts. Computer player lays two belts (humanAi.minesOut).
- **Fall back here:** panel switch on our trench line, bunker, depot. BackTo (O, own fall back, rally, gun crews) goes there first when safe. Flag model by the building, a pennant
  on its map sign. Computer player flags the bunker nearest its squads' middle on the ship's side.
- **Flares:** sergeant (2 in his loadout, takes more from our dead) fires over bugs heard or barely seen at night; never under Hold fire. Lit circle in the rules (Night.cs
  LitFlare), rising and hanging models, hard white point light after the spotlights, smoke trail. Mixamo clip `flare` (0865) for every soldier family; tube in his right hand.
- **Running short:** depot stock and state once a second; stock bar on its map sign (bone, amber, red), "Running short" / "No ammunition" on its panel.
- **Drill words** on the squad card; **smoke when pinned** then break away (FallBackNow "pinned"); a squad on Hold smokes and stays.

## Files touched outside the field list (small hunks)
Build.cs (one line: "Too many mines"), War.cs (Solid; no ground wear under a belt), HiveGrow.cs (Toiled ends the errand), Regroup.cs (Clean clears `_salvage`), Squads.cs (See:
HeardX/Z), Orders.cs (DrillWord line after "Running (forced)"), Kit.cs (flare branch, Why.Pinned), Night.cs (LitFlare), Inventory.cs, CrowdPart.cs (Slot.Job, mine in jaws, flare
prop), PlacesPart.cs (AddLights: flares), LineDraw.cs (mine ghost), WarMarks.cs, build_held.py, build_items.py, mixamo_clips.py (ACTS map), 18 soldier body.json (Flare act added by
hand: running `mixamo_clips.py acts` would overwrite the first-person files' fp_reload, so I did not). No View.cs / WarView.cs / SideView.cs changes.

## For the joiner
- New files the game opens: tools/release_needs.d/v032-field.txt. Icon sheet remade (order.fallflag, item.flare; card.building.land_mines from its card).
- Crash check should touch: a belt with bugs crossing (burst, found, a Biter carrying one home), a flag then O, a night with heard bugs (a flare), a depot emptied, a pinned squad.
