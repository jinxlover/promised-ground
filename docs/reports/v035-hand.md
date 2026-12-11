# v0.3.5 track: hand (C05, C06, C07)

Picture only: nothing in `src/Dirtside.Sim`, no data, no numbers, no icons, no models, no register lines. No tests written or run; the game was not run.
Worktree `E:/Dirtside-data/wt/v035-hand`, branch `track/v035-hand` from 9b10f077. Build: Release, 0 errors (warnings as before).

## Done
- **C05** `Play/WarMarks.cs` `AideLines`: returns at once (and empties `_aideN`) when the bugs are played (`BugUi.Playing(c)`, the test `Rally` uses). Spectate and the humans still see the lines.
- **C06** `Play/WarMap.cs`:
  - Both keys list Iron, Copper, Coal, **Stone** (fixed list; the bugs' line in their words through `BugUi.Good`). Our key's box 470 to 490 points; the bugs' fits in 330.
  - Every ore mark in both keys has a pale rim behind it (`smallMap.oreRim`, as the New Game key), so coal shows.
  - On the map, grey ore (stone) gets the pale rim coal has (`IsGrey`: the three channels within 0.08, sum under 1.6). No new number.
  - The ore loop body is now `DrawField`. The found fields that touch our Ship mark are drawn over it, once: `FindShip` finds the mark before the fields, the first pass skips
    those fields (`OnShip`), and `FieldsOnShip` draws them. Big map: our Ship first, then those fields, then every other building (a mine stays over its field), then all the
    names last (the Ship's included). Small map: inside `ShipOnTop` after its boxes and before its word. `smallMap.across` unchanged (the owner's number).
  - Review fixes (both nits taken): the big map wrote "Ship" before the fields went over it, and the fields by the Ship were drawn twice (heavier rim, label twice). Both gone.
- **C07** `Play/WarBar.cs`: a locked kind's square stays dark with no picture, name or letter, and says "Needs Research" in `Ui.Dim` at 11 points, centred; on two lines ("Needs" /
  "Research") when one line won't fit (measured, so the 72-point tile at any interface size gets two lines and never overflows). An empty square stays plain. Bug pages unchanged.
  `WarPanels.MakeBar.cs`: `NeedsResearch` is `internal` (one line) and used for the words. Comments at the `_lay` note and the panel line updated.
- **Docs** `docs/CONTROLS.md`: 1k.6 written; the v0.3.4 sentence on the build list now says the dark square says Needs Research.

## Choices and deviations
- **C06 fields redrawn only where they touch the Ship mark, not every field over every building** (plan item 5 said all). Why: the code shows a field's least size (3.5 points small,
  5 big) is larger than a building's (3 small, 3 x 1.6 big), so redrawing every field over the buildings would hide our mines and mine sites standing in them. Only the Ship mark is
  drawn larger than life and covers starting fields; that is what P8 saw.
- Online: nothing new on the wire; the guest draws from its own copies.
- No View.cs/WarView.cs/SideView.cs changes.

## For the joiner and lead
- Joins last; touches only `WarMarks.cs`, `WarMap.cs`, `WarBar.cs` (the tile loop and comments, not siege's `Over`/`Improves`), the one `MakeBar.cs` line, CONTROLS 1k.6 and line 603.
- Crash check should: open the big and small map as humans and as bugs; open the build list's three pages at Age 1 (dark squares with words); draw a few seconds.
