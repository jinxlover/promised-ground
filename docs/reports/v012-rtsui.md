# v0.1.2 rtsui (wave 4, window)

Branch `track/v012-rtsui`, worktree `E:/Dirtside-data/wt/v012-rtsui`, cut from `v012` after the W3 join (07617cb).
Status: done. Builds with no new warnings; the 5 checks in `V012RtsUiTests` pass, and each was seen failing once (all five broken on purpose in one run, then put back).

Not built, per the owner: 22 (per-kit buttons), 28 (Tab stays as now), 37 and 55 (no alarms), 58 (no goal card).

## Done
- **Hover says what a man is doing** (`HoverLabel.cs`, new): the mouse on one of our men shows his job in a few words (`interface.json` jobs: "Hauling iron", "Crew: Ore Mine", "Stuck"). With no job set it falls back to his squad's state, then to how he moves. With nothing in hand the hint line shows the same words; it no longer explains how to select (issue 16).
- **Inspect a bug** (gap 33): rest the mouse on a bug we can see, or click it, to get a card with its name, health bar and what it is doing ("Carries orders" for a running Psybug). It uses `IWar.InspectBug` only. Esc or another click closes it.
- **Health bars** (gap 30) over vehicles, guns and squads when hurt, selected or hovered; with Alt held, over all of them. Strip cards also show a thin line for how many men are still standing.
- **Alt overview** (gap 23): every group's path, its queued waypoints and its patrol loop.
- **Group numbers** (gap 32): shown on the labels of selected and hovered groups ("[3] ...") and in amber beside their map sign.
- **Idle buttons with counts** (gap 31), under the small map: idle squads and idle Engineers. Click picks the next one; Ctrl+click or Ctrl+the idle key picks all of them. Grey at 0. Real icons are in `tools/icons/v012/rtsui.py` and the sheet has been rebuilt.
- **Buildings on number keys** (gap 24): Ctrl+number with a building selected saves it there; the number opens its panel, twice looks at it. Home opens the ship's panel; twice only looks. Alt+number moves a group onto that number and takes it off all others (gap 27). Building keys are saved with the war.
- **All of a kind** (gaps 25, 26): Ctrl+click one of our buildings picks every one of that kind on screen (`PlayContext.ChosenBuildings`; uibuild's panel applies its actions to all of them). Ctrl+click a strip card or a map sign picks every group of that kind on the whole map.
- **Card narrowing** (gap 29): Ctrl+click a man's card keeps only men with his job; Ctrl+Shift+click drops them.
- **Machine cards** (gap 34): one card per vehicle or gun above the panel, before its crew. Each shows picture, name, health, shells, "Crew 3 of 4", modules that are out (from armour's `VehicleNow` and the names in `armour.json`), and a red "Stuck" or "Empty". Click a card to take just that machine.
- **Camera**: the camera keys are deeds that can be rebound (gap 35): turn left/right, Reset view, Look at selected (gap 36), Follow, and camera spots 1-4. Ctrl+F5-F8 saves a spot with its place, zoom and turn, and spots are saved with the war (gap 40). The small map has a compass that turns with the view; clicking it resets the view (gap 39).
- **Edge pan kept in the window** (gap 38, `EdgeLock.cs`): the pointer is held inside the window while a war runs. It is released on Esc/the menu, Alt+Tab, direct control, war end and close. There is an "Edge panning" on/off option on the Keys page.
- **Look speed, invert look, zoom speed and small-map size** (gaps 41, 43) are on the Keys page. Small-map size is `interface.json` smallMap.size times Small/Usual/Large.
- **Map layers** (gap 41): Ore, Lines, Ours and Bugs toggles on the big map, saved in the player's settings.
- **Seen before vs in sight now** (gap 42): land never seen stays dark at every zoom. Land seen before but not watched now is lightly dimmed (`interface.json` sight).
- **Small-map orders** (gap 16) follow the same rules as ground clicks. An armed order (Move, Attack-move, Patrol, Reverse) can be given with a left or right click on the map, and Shift queues it.
- **Waypoint editing** (gap 17): right-click a numbered waypoint to strike it out, or right-drag it to move it. The new "Drop last waypoint" key (Enter) strikes out the last waiting order of each group or man in hand. The rules side is the new `OrderKind.Waypoint`.
- **Patrol through several points** (gap 18): press P, then Shift+click to add points. Releasing Shift, or a plain click, sends the group round a loop from where it stands. Loops are saved with the war; any other order ends one.
- **Many squads, one click**: several whole rifle or Engineer squads sent with one plain right click stand in one line across their path. Each squad sits beside the next at its own width plus `rts.lineGap`, facing the way they move (`SquadLine.Lay`). A drag still draws the line by hand. Column and Ring keep the old spread.
- **Labels that don't pile up** (issue 13): a label that is blocked moves a label's size plus `rts.labelStep`, and there are more places to try. A moved label keeps a clear leader line with a dot. Map signs keep their area clear of labels.
- **Damaged buildings** (issue 14): below 97% health (`rts.damaged`) a building's label reads "Damaged", and close up it gets the small "!".

## Joint files touched (for the join)
- `src/Dirtside.Sim/Orders.cs`: new `OrderKind.Waypoint`, appended at the end. Handled first thing in `BattleSim.Give`; `EditQueue` lives in `BattleSim.Hands.cs`.
- `KeyMap.cs`: new deed `waypoint.drop` (Enter in both layouts).
- `PlayPart.cs` (PlayContext): ChosenBuildings, Prefs, Armed, Remember, Hand, HoverJob, KeyOf.
- `data/interface.json`: new `sight` and `rts` blocks, and `smallMap.size`.
- `View.cs`: not changed.
- Outside my file list, in small marked edits: `WarSight.cs` (seen-before shading; the Headquarters key and F5-F8 moved to `CommandsCamera.cs`), `WarMarks.cs` (signs keep their area clear; number keys), `Labels.cs` (step, leader line), `WarLabels.cs` (Damaged), `PlaySettings.cs`, `PlayApp.cs` (EdgeLock, camera prefs, `c.Hand`), `DirectPart.cs` (look speed, invert), `KeysPage.cs` (one line: `CameraPrefs.Draw`).
- `assets/ui/icons/atlas.*` was rebuilt with `make_icons.py`. Other tracks' new icons were drawn into it too, but only my two PNGs are committed. **At the join, run `python tools/icons/make_icons.py` again.**

## Could not do / for the join
- **Keys page "Camera" heading**: the brief gives this to uibuild. Until it lands, the camera deeds work and can be rebound in settings but don't appear on the Keys page. If uibuild didn't add it, the join needs one line in KeysPage: `ui.Text("Camera", Ui.Dim, 14); Group(ui, map, KeyMap.Camera);`.
- **Many squads**: the squads W4 entry point wasn't on this branch, so the window lays the line itself through the rules' line order (Move What=1). If squads made their own call, the join can swap `LineUp` over to it.
- **Machine cards**: module names come from `armour.json` armour.kinds[].modules, read loosely: `kind`, `body` or `name` for the kind; `shown` or `name` for each module. Empty on this branch until armour lands, so no modules show as out yet.
- **No new human moves**, so no Mixamo clips are needed from this track.

## Please try (the owner)
1. Hover over labourers and soldiers: the hint line and a small label say what each is doing.
2. Select three squads and right-click once: they form one line, side by side, facing the way they go.
3. Press A, then click on the small map: an attack-move goes there. Shift+right-click on the small map queues a move.
4. Shift+right-click a few moves, then right-click one numbered waypoint (it goes), drag another (it moves), and press Enter (the last one goes).
5. Press P, then Shift+click three points, then let go of Shift: the squad loops round them.
6. Ctrl+click a furnace: every furnace on screen is selected. Ctrl+1 saves it; press 1 to open it, and 1 twice to look at it.
7. Hold Alt: health bars, paths and queues for everyone.
8. In a window, rest the pointer at the screen edge: it stays in and pans. Esc frees it. Turn "Edge panning" off on the Keys page.
9. Select a tank: its card shows health, crew, shells and parts out.
10. Ctrl+F5 saves a camera spot and F5 goes back to it. Click the compass on the small map to reset the view.

## Questions for the owner
1. I read "Drop last waypoint" as needing its own key, so it is on Enter. Is Enter fine?
2. The hint line is now empty when nothing is selected and the mouse is not on one of our men. Is that fine, or should it keep a short line early in a war?

## Review (wave 4 review)
Fixed:
- **Keys and clicks went dead** (`Commands.cs`): a `//` comment had swallowed `Press(c, input); _want = Want.None; if (strip) { OneHand(c); return; }`. That stopped every key the hands read: numbers, letters, Esc, idle, waypoint drop, camera deeds. A click on the strip, cards, idle buttons or machine cards also fell through to the ground. Now a `/* */` comment.
- **Building labels lost their lines** (`WarLabels.cs`): the same mistake after "Damaged" dropped what a building is doing, its extra line and its store. Put back. `hurt` now reads `rts.damaged` from data, not a 0.97 in code.
- **Squad cards lost their nerve bar** (`CommandsDraw.cs`): the same mistake after the new "how many stand" line. Put back.
- **Machine cards made garbage each frame** when more machines were in hand than shown ("+N" text). Now made only when it changes.
Checked and fine: hover words for every job, crew building names (JobOf is the building's kind), Waypoint order in the rules, saving routes, spots and building keys ([Kept] JSON), edge lock releases, many-squad line facing, small-map attack-move, player text is short labels.
Builds; the 5 rtsui checks pass (one run after the fixes).
