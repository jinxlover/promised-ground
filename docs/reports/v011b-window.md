# v0.1.1b window track

Branch `track/v011b-window`, worktree `E:/Dirtside-data/wt/v011b-window`, cut from `v011b` (c6cb8b4).
Notes from `E:/Dirtside-data/v011-play/tutorial-run/NOTES.md`: 2, 3, 4, 5, 6, 7, 10, 11, 12, 17, 20, 23, 25, 28, 37 (13 cleared).

## State
Done. Solution builds, 0 errors, 49 warnings (all old, the same count as v0.1.1). `View.cs` not changed.

| Note | What was done |
|---|---|
| 2 Minimap | The camera's view is drawn bright white on a dark edge; when it is too small to read, four white corners mark it. The ship's mark is drawn last (nothing hides it) and "Ship" sits on whichever side stays inside the frame (`WarMap.cs`). |
| 3 Squad cards | Each card has a small picture of what it is (rifle squad: the one-rifleman card picture; Engineers, Construction Vehicle, Sower, Ox, howitzer tank, guns their own). The red dot is now the Hold fire icon. Cards are 72 wide (`interface.json strip.cellWide`). |
| 4 Men in the panel | Each man's card shows his job as a picture from the sheet (rifleman, medic's stretcher, machine gun, rounds for the gunner's mate, launcher, flamer, short gun, marksman, Engineer, worker, driver's truck, officer); a sergeant is a rifleman with an amber chevron. The tip still names the job. |
| 5 Cut-off buttons | Three buttons to a row, 120 points wide: every word whole ("Attack move", "Deconstruct", "Back to work", "Commander"). Formation buttons sized to their words ("Column" whole). |
| 6, 37 Squad label | "Squad 1: 11/11, green. Holding": no "hold fire", "/" for "of", ", 3 squads" for joined. It stands just over the highest man's head, not on the men. Hold fire shows as the lit Hold fire button and the icon on the card. |
| 6 Squads start on Hold fire | **Not an owner rule** (checked DEMO, CONTROLS, LOOP, PLAN). In a normal war squads start free to fire (`BattleSim.War.cs` sets `HoldFire = false`). Only the tutorial holds every squad's fire until its own Hold fire step (`Tutorial.cs` `_holding`, set at start and on Restart). That file is the tutorial track's: **the lead or the tutorial track should drop `_holding = true`** in `Tutorial.cs` (start and `Restart`), leaving the step that teaches F. |
| 7 Hint line | No keys in it: "Right click: go there.  Right-drag: line them up"; guns "Right click: a short fire mission there"; one man "One man.  Right click: go there"; nothing in hand "Click or drag a box to select". Keys stay on the buttons. `docs/CONTROLS.md` line 198 still quotes the old "One man. Ctrl+1 to 9" line (docs). |
| 10 Panel off the window | Its height is worked out from its rows (not last frame's), it never starts below the window or above the top bar, and the men's cards above it take only the room there is (the rest is "+n"). Checked at five window sizes, every kind, and one Engineer alone. |
| 11 Build menu | Tile names take two lines, never cut ("Ammunition works", "Hand furnace"). The cost card stands on top of the menu against its right edge; with no room above, beside it at its bottom, never mid-screen. |
| 12 Placing ghost | **Cause not found by reading.** The hand ghost's whole path (WarBar FreeGhost, GhostHand, PlacesPart.DrawGhosts, GhostPass) is unchanged since v0.1 (f1a2d2d); the only shader change (bugwire) touches grown bug works only; hospital.place is unchanged. Face-on the ghost was only 16% opaque and 60% tint, which from above reads as a flat green box over the footprint lines. Now `interface.json ghost.opacity` 0.6 (was 0.35) and `mix` 0.45 (was 0.6): the building's own light and dark show through. **Owner to confirm in play.** |
| 17 Ship panel | Officer and Construction Vehicle pictures were there but greyed to near black while locked; now only a little faded. "Construction Vehicle" in two lines. Gone: "Queue (click to cancel):", "Nothing queued", "Nothing being researched", "New people go there." (the fitting hall's too). |
| 20 Esc | Esc first closes the Supply panel, then lets go of what is in hand and closes the building's panel; only then the menu. |
| 23 Build menu order | Always war.json's order (no "most used first"): a button and its letter never move. |
| 25 Stale panel | Men, a squad or trucks taken into the hand by any way (card, number key, idle keys, Tab, box) close the building's panel and its label. |
| 28 Top bar | Icons drawn 1.6x brighter on a faint light plate (`interface.json cards.topBright`, `topPlate`); the tip's first line is the good's name alone. |

## Files
`Play/CommandPanel.cs`, `CommandsDraw.cs`, `Commands.cs`, `WarBar.cs`, `WarMap.cs`, `HudStrip.cs`, `CostCard.cs`, `Ui.cs` (a card above a panel), `WarPanels.cs` (ship panel and fitting hall lines, Esc closes Supply; the supply panels' contents untouched), `UiStyle.cs`, `InterfaceData.cs`; `data/interface.json` (strip.cellWide 72, ghost opacity and mix, cards.topBright and topPlate: look numbers, no F1 line, like `bugWorks`). No sim file, no `View.cs`. No per-frame garbage added (no SortedSet walks; tile names and formation widths kept once made).

## Checks (`python tools/run.py --max 3`)
- New `V011bWindowTests` (5): panel and block inside the window at 1000x640 to 3200x1800 for every kind and one man; every button word fits at 11 points; every building, make and recipe name fits a tile in two lines uncut; the build menu keeps war.json's order after buildings are ordered and it reopens; Esc and a new selection close what was open, and with nothing in hand Esc stays the menu's; the hint line names no keys and the label has no "hold fire". **Each broken once:** four to a row (word cut), the panel 30 points low (outside 1000x640), the menu reversed, the Esc line off, "hold fire" back in the label, one line for tile names, a key back in the hint line. All failed; all put back.
- Passed: `B5PanelTests`, `V011SelectTests`, `V011IconTests`, `V011CardTests`, `V011BuildBarTests`, `CommandTests`, `B3HudUiTests`, `V011OwedWindowTests`, window `V011CrashTests`, `B5TutorialTests`.
- `CommandTests` artillery check now expects the guns' hint without "G:" (note 7).
- **Old failure, not this track's:** `B5GhostTests.EveryKindOfBuildingHasAGhost` fails "Mine has no ghost": its made-up kind is named "Mine" and Windows finds `mine.place` whatever the case, so WarYard shapes no stand-in boxes. WarYard and the ghost code are untouched here.

## For the lead
- `Tutorial.cs`: squads held on Hold fire in the tutorial (note 6, above).
- How the ghost, the view box, the role pictures and the brighter top bar look is the owner's call in play.
