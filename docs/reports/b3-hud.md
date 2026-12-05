# Build 3, track hud (b3-hud): items 11, 19, 20, 3

Branch `track/b3-hud` in `E:/Dirtside-data/wt/b3-hud`, cut from `build3` at d6a3ac8. All work committed.

## Done
- **11, depot slider:** a depot's room for ammunition is now per kind (`MostOf` gives `Holds / 2`), trucks' target rounds instead of floors, the panel rounds both ways. 100 stays 100; a new depot reads 50. "Rounds: X of 200" is now true.
- **19, resource strip:** `StockNow.Ready` (what can be spent: ship and depots, less what trucks were promised) and `.Most` (their room) filled in `CopyStocks` with plain loops. New `HudStrip`: Ammunition, Shells, Iron, Copper, Coal, Food (+ Howitzers, Mortars while there are some): colour square, name, big number = ready, "/room", rate a minute (green; amber when it falls with under 5 minutes left), a fill line that turns orange at 90%. Mouse rest: a tip (`Ui.Hint`). Click: opens Supply. Supply now lists "ready of room (in all)".
- **20, lighter interface:** new `UiStyle`, every number from `data/interface.json` via `InterfaceData`. Panels are see-through glass with a hairline, titles are a capitals tab over a hairline (no dark band), words on glass get a shadow, smaller pad/rows/letters, lighter tips and label plates. Top bar: full width, 24 pt, two parts (resources, clock and counts | Pause, speeds, Menu). fps only while F12 is open. Side panels, developer panel, PAUSED, replay and CHEATS lines moved up under the bar. Narrow windows: rates go, then counts shorten, then names go. Every `time.*` button name kept.
- **3, F10:** `Bare` hides everything (panels, labels, rings, ghosts, strip, minimap, top bar, tutorial, alerts, developer panel). F10 or Esc brings it back; the war ending does too. While hidden the parts get a blank hand (no clicks, keys or wheel); camera, Space and +/- use the real one. A faint "F10: interface back" for `bare.noteSeconds`.
- **Scale:** 1.0 at 1920x1080 (`style.scaleWidth/scaleHeight`), about 12% smaller. **The last commit, alone**: revert it to undo only that.
- Checks (4, each seen failing once on purpose): `B3HudTests` (slider 0..100 and a new depot reads 50; Ready, and +200 room per depot), `B3HudUiTests` (top bar at 1280/1600/1920/3840 points stays inside the window and its own part; F10/Esc/ending/menu and the blank hand). Both files pass. Breaking them also found a real bug (the strip never asked its stocks), fixed.
- Whole solution builds; no new warnings.

## Not done
- Build bar (`WarBar.cs`) and minimap frame (`WarMap.cs`) are not my files: they get the lighter look only through `Ui` (panels, buttons); their own literals stay.
- F10 can't be rebound in Menu > Keys (the keys page only knows letters and digits).

## Joint additions
- None. Report line: `StockNow.Most` for a **depot's ammunition now means room for that one kind** (200 of 400), so the strip's room grows by 200 per depot. Files outside my list: none.

## Doc lines
- CONTROLS.md section 1, new row: `| Hide the interface for pictures | F10 (F10 or Esc brings it back) | TW uses K | New |`
- How to play (the game's keys page): "F10: hide the interface for pictures; F10 or Esc brings it back" (already in, PlayApp).

## Owner's play list
Start a new standard war and play about 10 minutes.
1. **Top bar:** slim enough? Readable over snow and in the dark?
2. **Resource strip:** watch iron. Does "ready / room" make sense when you build? Rest the mouse on a resource: useful tip? Click one: does Supply open?
3. **Full store:** let a store fill. Does the line turn orange before the mines stop?
4. **Panels:** open Research, Supply and a building. Lighter but readable?
5. **Size:** anything now too small to read? (If so we undo only the scale commit.)
6. **Depot (item 11):** click a depot, drag the slider to 100 and let go: it stays 100. Type 75: stays 75. A new depot says 50.
7. **F10 (item 3):** press F10: only the battlefield shows. Move the camera, pause with Space, take a Windows screenshot. Click a squad: nothing happens. F10 or Esc: all comes back. If anything still shows while hidden, say what.

## Questions for the owner
- Narrow windows shorten the counts to "Sol, Eng, Wrk, Trk" before dropping the goods' names. Fine?
- The tests guess letter widths; the game uses the real letters. If anything in the top bar overlaps at your window size, tell me the size.

## Review (5 December 2026)
Read the whole diff against build3, the plans (C 11 and 3, H, Z-critic 7, EXEC 4.4) and the owner's answers. Items 11, 19, 20 and 3 are done as asked; Coal is the owner's answer; the sim/renderer split, no per-tick allocation and numbers in `data/interface.json` hold; no new sim state, so no save marks needed.
Fixed:
- **The strip's mouse-rest tips flickered or never showed.** The tip's 0.35 s wait restarted whenever its words changed, and a cell's words change with its numbers (every half second at 1x, every few hundredths at 64x). `Ui.Hint` now keeps the wait when the same box asks again with new words; the tip then shows and updates live.
- **Esc with the menu open while the interface was hidden** (a failed quick load opens the menu) went to F10's mode instead of the menu. Esc is the menu's while it is open.
Left as is (not defects): the strip doesn't refresh while paused (it is asked by ticks, as the old counts were); build bar and minimap frame keep their own literals (not this track's files, noted above).
Checked: whole solution builds, no new warnings; `B3HudUiTests` passes (2 of 2).
