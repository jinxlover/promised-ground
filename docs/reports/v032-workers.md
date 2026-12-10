# v0.3.2 track: workers

Plan: `E:/Dirtside-data/v032-prep/plan-v032-workers.md`. Contract: `E:/Dirtside-data/v032-prep/contract.md` (wins on names).
Branch `track/v032-workers` from `5acdd415`, worktree `E:/Dirtside-data/wt/v032-workers`. No tests written or run; the game was never run.
Release build: 0 errors, no new warnings. Icon sheet remade, `make_icons.py --check` clean.

## Done (all four items, in full)
- **G02 labourers by hand.** Click one, Shift, Ctrl (on screen), twice (follow), box (soldiers win). Right click: Take it down,
  Build this / Dig this, Work here, Carry here, Clear this wreck, Go here (a building or the ground). Hand-set jobs stay (rules: ties by
  labourer); the share never takes them; they still run from bugs and go back. Back to work button. Cards show each labourer's load;
  hover "Hauling 10 iron". Crew row "Labourers 3 of 5" with - and + on our mines, farms, furnaces, works. Labourers in hand build what
  they place (builders.handBuild), then go on to the next hand-placed outline within builders.handNext. The ship's meeting point on a
  site, store or outline sends new labourers there ("New labourers work here").
- **G03 idle labourers.** "/" next (the camera goes to him), Ctrl+/ all; a third idle button with its count; all three tips name their keys.
- **G20 research keeps its progress** (WarState.ResearchPart/Paid by make); taken out: price back, progress lost. The tree shows each bar.
- **G24 Mend box.** Mend button (Engineers, Construction Vehicle), drag, amber hammers on what it takes, "Mend 5"; Shift: after what they do.

## Files
New: `src/Dirtside.Sim/War/BattleSim.War.HandJobs.cs`, `src/Dirtside/Play/CommandsLabour.cs`, `Play/MendTool.cs`, `Play/WarPanelsCrew.cs`
(the CrewRow hook), `tools/icons/v012/workers.py`, `tools/release_needs.d/v032-workers.txt` (no new file the game opens).
Changed (own parts): War.Build, Research, View (QueueNow), Supply (crew words), Haul, Jobs, War.cs (Structure RPart/RPaid out with
`[Dropped]`; RaiseHand -> RaiseHandAt), Orders.cs (Mend doc), WarView.cs, Commands, CommandPanel, CommandsIntent, CommandsDraw,
CommandsRts, HoverLabel, KeyMap words, ResearchTree, WarBar, WarPanels (Health line), interface.json, CONTROLS 1h.2 (+ lines 206, 266,
285), GAME_BIBLE 8.32, CONTRACTS.md panel table, icon sheet.

## Report lines (View.cs / WarView.cs / SideView.cs, Orders.cs)
- `WarView.cs`: `BuildingInfo.By("workers")` = the Engineers' list or "workers" (labourers build what Engineers build). `BuildingNow.CrewMost/CrewHand`
  were the contract's, filled by `CrewNow`; `CrewFull` of our crewed sites now means the crew the player set.
- `Orders.cs`: doc only, Mend Dir 1 (the box). Labour and Crew were the contract's. View.cs, SideView.cs: untouched.

## Outside my files (minimal hunks)
- `Play/CommandsTrucks.cs:27`: `_workers = false` -> `_handsN = 0` (the field became a property).
- `Play/CommandsOrders.cs` RightDown: Labour joins the intents a right click carries (`_rWant`), with its Dir and What.
- `Play/CommandsDraw.cs`: the Mend box is drawn from `Chosen_` (my region), not `Draw` (guns edits that line).
- `CommandPanel.Cards()`: one line before the existing click logic, for labourer cards (playtest also edits Cards: keep both).

## For the joiner / lead
- `data/interface.json` rts "_" note and jobs are one-line JSON blocks; playtest edits the same rts line (compassGap): keep both notes.
- Icon sheet: take either, then rerun `python tools/icons/make_icons.py` and `--check`.
- Old saves: Structure drops RPart/RPaid (`[Dropped]`); new `BattleSim._lastPlaced`; a v0.3.1 save mid-research loses that progress.
- Crash check ideas: pick labourers (click, box, Ctrl), right click each target kind, Back to work, - and + on a mine, "/" and Ctrl+/,
  reorder research and take one out, Mend box with two Engineer teams, place a trench and a building with labourers in hand, online guest.

## Choices (plan section 7 stands); added here
- Labourers whose outline is finished go on only to outlines (not to the next thing to take down or clear).
- Hand-set crewmen count first; lowering the crew frees the later ones (labourer order).
- The Mend box closes after one square (Deconstruct's stays open): one stroke, one job.
- The human computer player keeps the automatic share (plan section 8).
