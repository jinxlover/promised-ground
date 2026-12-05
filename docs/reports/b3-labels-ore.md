# Build 3: labels-ore (items 5, 13, 14)

Branch `track/b3-labels-ore`, worktree `E:/Dirtside-data/wt/b3-labels-ore`, cut from build3 c56b3c0. Renderer only; no sim, joint or data file changed.

## Done
- **Item 5, labels on hover** (`WarLabels.cs`, new `HoverRest.cs`): no building words until the mouse rests 0.4 s on a building's footprint (or within `hover.nearLabel` points of where its label stands); it hides 0.15 s after the mouse leaves; another building straight after (within 0.5 s) shows at once. Name, then what it does or what is wrong, then the store. The chosen building is always labelled. Our finished buildings with a problem carry a small amber "!" with no words (closer than 300 m view; the far signs already have one). **Hold Alt:** every label as in Build 2. Bug buildings: name only. All numbers from `interface.json` hover.
- New hover lines (read 0 until wave 2 fills them): "Engineers: 3 squads, 200%" (`Teams`, `Gain` against one team alone), "Bunker: 9 of 11" (`Inside`, `Room`), "Hospital: 3 asleep".
- **Item 13, ore you can tell apart:** one colour source, planet.json (`WarLook.Of(Good)` now reads it for iron, copper, coal). Used by the ground lumps, map, depot crates, truck signs, resource strip and labels. New `Places/OreYard.cs`: tilted (turned and half-sunk) boxes in the ore's colour on **found fields only**, denser in the middle, thinning in 8 steps as the field is dug, a few grey stones when empty (planet.json `oreLook`). Rest the mouse on a found field: "Iron ore: 27,400 left of 30,000" (the map's hover says the same). The Mine ghost adds ". On iron ore: 27,400 left of 30,000". Coal shows #161616; on the map it gets a pale rim. Tutorial: "coloured rocks on the ground, each ore its own colour".
- **Item 14, line tool** (`WarBar.cs`, new `LineDraw.cs`): click to start, each click puts a piece and the next starts at its end (the tool stays). Ends snap onto our lines of the same kind within `drawing.snap` 6 m (or 14 screen points if more), else onto a line's middle within 3 m; a ring shows the snap. **Shift:** steps of 15 degrees from the previous piece (first piece: from the screen's up). **Ctrl:** no snapping. **Right click or Esc:** first ends the chain, second puts the tool away. Snapped and chained trench joints are lengthened by `Earth.FloorHalf`. Ghost shows the length. A refused piece keeps the start. Non-line buildings keep Shift = put down more.
- Line and building tools send `Build` with the first selected Engineer **or Plough** group as `Group`, else -1.
- Minimap and map plates use the panels' style (`UiStyle` glass, rounding, hairline); the map no longer makes two arrays every frame.
- Checks (4, each seen failing once on purpose, then passing): `B3LabelsOreTests` (HoverRest timing; Snap/Straight 5 m snaps, 7 m doesn't, 80 deg gives 75; ore colours distinct by 0.25 and equal to planet.json, lumps never rise as a field is dug), `B3LineTests` (a trench piece from a dug one's end allowed at 0, 45, 90 degrees, and across its middle). Broken by: delay 0, snap reach 0, coal given iron's colour, a 400 m piece.
- Solution builds; no new warnings.

## Not done
- Bare (stony) ground under ore fields still shows whether found or not (ground shader has no free channel; a looks job).
- Lumps can only turn about the up axis (BoxPass has no tilt); they are sunk by different amounts to read as rocks.
- Alt with the build bar open: Alt still stops the bar's clicks (as before).

## Joint additions
- None. (`InterfaceData` says `nearLabel` is metres; it is used as screen points, as plan C says.)

## Doc lines
- CONTROLS.md line 79 (build bar), replace "The bar closes by itself after placing (unless Shift is held)" with: "The bar closes by itself after placing a building (unless Shift is held). **Trench lines and banks:** click where it begins, then each click puts a piece down and the next starts at its end. Ends snap onto lines of the same kind (6 m); Shift: straight on or in 15 degree steps from the piece before; Ctrl: no snapping; right click or Esc ends the line, and again puts the tool away."
- CONTROLS.md line 54, add a row: "| Show every building's label | Hold Alt | Factorio (alt-mode) | New |", and a line: "Building labels show when the mouse rests on a building; an amber ! marks ours with a problem."
- CONTROLS.md line 57: drop "Shift for straight trench lines, Alt for every building label" from "Not in Build 3".
- HOW TO PLAY: "Ore is coloured rocks on the ground, each ore its own colour (iron blue, copper orange, coal black). Rest the mouse on a field to see how much is left."

## Owner's play list (please try)
1. Place 20 bunkers. The screen stays clean. Rest the mouse on one: after a moment "Bunker / Waiting for Engineers". Sweep along the row: each shows at once. Hold Alt: all labels back.
2. A works with nothing chosen shows a small amber "!"; resting on it says why.
3. New war: zoom to the ore by the ship. Can you tell iron, copper and coal apart? Do the map colours match the ground? Rest the mouse on a field: name and amount. Pick Mine: the ghost names the ore. Later: does a mined field look thinner?
4. Trench line: click, click, click: pieces chain. Hold Shift: dead straight or clean angles. Start near an old line's end: it jumps on (ring). Ctrl: no jump. Right click once stops the chain, again puts the tool away. Do dug corners join without a gap?
5. Select Engineers, then draw a line: those Engineers dig it.

## Questions for the owner
- Hover on ore says "Iron ore" and "Copper ore" but plain "Coal". Fine?
- With Shift and a snap both possible, the snap wins (ends join even if the angle is not a clean step). Fine?
- The "!" shows only closer in (under 300 m of view); further out the signs have their own "!". Fine?

## Review (wave 1 reviewer)
- **Fixed: ore fields were drawn black on the map.** In `WarMap.cs` a `//` comment ("coal is near black: a pale rim") sat mid-line and commented out the ore's coloured fill and the dug-out cross, so every found field showed as a dark disc (coal a pale ring). Made it a `/* */` comment; the fill and the cross draw again.
- **Fixed: a crash risk at start.** `WarLook`'s ore colours are read from planet.json in a type initializer, which caught only some errors; a missing key in the data (KeyNotFoundException) would have stopped every part that colours anything. It now catches everything and keeps the old colours.
- Checked by reading, no change: hover timing and reshow, Alt, the amber "!", chosen always labelled, ore hover words, Mine ghost, line chain/snap/Shift/Ctrl/right click twice, joints lengthened by FloorHalf, Engineers or Plough as Group, map style, no per-frame arrays.
- `B3LabelsOreTests` run once after the fix: 3 of 3 pass. Built clean.
