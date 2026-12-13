# v0.3.10 the bugs' half of picture and hand, second part: what is touched (issue 112)

The first part, what is seen: `v0310-bugs-seen.md`.
**Built and read, never run:** nobody has looked at any of this in the game. Until hangar (77) is in there is no aircraft to click on.

| What | How | Where |
|---|---|---|
| Rocket bugs on both maps | Picture and dashed ring, from `IWar.CopyRocketMarks`; fainter with age (never under 0.3). Only heard: fewer dashes, "near here". The Bugs layer hides them | `Play/WarMap.Rockets.cs`, one line in `WarMap.cs` |
| His own Rocket bug's reach | A dashed ring on the land and on both maps while its household is in hand | `Play/CommandsSnuffer.cs`, `WarMap.Rockets.cs` |
| "That aircraft first" | With it in hand, an aircraft under the mouse gets an orange ring and "That one first". The right click sends `Attack` with the aircraft's Number in `What` to every household in hand that has one. Nobody walks. Only aircraft his bugs know of can be clicked | `CommandsSnuffer.cs`; a new `Want.Craft` |
| Its panel | The line from issue 80, and under it a missile's picture for each one ready and one for the next | `CommandsSnuffer.cs` |
| F12 Thoughts | Its stage, its missiles and why none grows, what it would fire at, how far off, and whether he asked for it | `Play/DevThink.Snuffer.cs`, `War/BattleSim.War.SnufferThink.cs` |
| Make tile, Field book page, hover words | Were there already: the tile and words from issues 80 and 66; the book makes its page from the data | nothing changed |

## Left for 89 and 90 (upstairs)
Plan 20, 6.7 also wants, for the bug player, **an arrow at the screen's edge and a mark on the map for an aircraft his bugs see**, and an orange edge on the sign of a household under a line. Issue 112 doesn't name them and they are about aircraft, so they are not made. `CopyCraft` already gives the bug player only what his bugs know.

## Changed in shared files
`WarMap.cs` (one line), `CommandsDraw.cs` (one call), `CommandsIntent.cs` (`Want.Craft`: the list, the cursor, the hover, the click, the badge), `CommandsOrders.cs` (the right button), `DevThink.cs` (one line), `bug_names.json` (`hint.craft`).

## Every new array, and the line that clears it
None is kept by body, squad, building or aircraft.

| Array | Kept by what | Cleared by |
|---|---|---|
| `_rocketsOnMap` (16), `_craftSeen` (64) | nothing: filled afresh at each use | written over by `CopyRocketMarks` and `CopyCraft`; only the first n are read |
| `_rocketSaid` (16) | place in this frame's list | made again when the seconds or "only heard" differ from the mark now in that place |
