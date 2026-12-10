# v0.3.3 track: playtest (report)

Plan: `E:/Dirtside-data/v033-prep/plan-v033-playtest.md`. Contract: `E:/Dirtside-data/v033-prep/contract.md` (wins on names).
Branch `track/v033-playtest` from `2afece53`. No tests written or run; the game was never run. Release build: 0 errors, no new warnings.

## Done
| Item | What | Files |
|---|---|---|
| P10 | The smoke script's war words (`to`, `fast`, `labels`, `bugs`, `keep`, `measure`, `all`, `clock`, `f12`) with no war running write a WRONG line, not a crash | `Play/PlaySmoke.War.cs` |
| P8 | A full store says **full** in its rate's place on the top bar, and in its tip; the bug player's word is "brimming" (`strip.full`), drawn smaller if it is longer than the slot. No sound, no pulse | `Play/HudStrip.cs` |
| P5/H11 | The landing's rifle squads on key 1, Engineers on 2 (`rts.landingSquads/Engineers/Within`): once, humans only, within the first 60 s, only on keys still empty (so saves keep theirs) | `Play/CommandsLanding.cs` (new), one line in `Play/Commands.cs` Update |
| P4 | The small map opens 4 km round the view (`smallMap.across`), wheel closer to 1 km (`nearest`) or out to the whole planet; its width written under it at the left; the view box and corners drawn under buildings, squads and the ship | `Play/WarMap.cs` |
| P1/H11 | New Game: Quick battle / Standard / Long war at the top (lit when matched); Planet, Size, Difficulty; the rest under **More settings** (a fold, shut each run; shut, a "Changed: ..." line names what differs); **Play as** and **Begin** on a row of their own under the page, always in sight; difficulty opens at Normal and Begin always writes it | `Play/NewWar.cs`, `Play/Ui.cs` (`HeightOf`, add-only), `Play/PlaySmoke.Panels.cs` (opens the fold, real slider words) |
| review | The small map never shows less than twice the camera's view width (`smallMap.viewShare`), so zoomed far out the view box stays in it; wheel out goes from what it shows | `Play/WarMap.cs`, `Play/InterfaceData.cs`, `data/interface.json` |
| docs | CONTROLS 1i.1; old line "R is free in Classic" (now says what R does); the Minimap row's wheel; GAME_BIBLE 8.39 (five rows) | `docs/CONTROLS.md`, `docs/design/GAME_BIBLE.md` |
| release | `tools/release_needs.d/v033-playtest.txt`: no new files the game opens | |

## Choices (made instead of asking)
- Presets carry no difficulty; difficulty opens at Normal per run (the complaint was a stale Expert).
- Under the fold: distance, ore sliders, starting stock/squads/bugs/colonies/boldness, Both sides. Planet, Size, Difficulty stay out.
- A preset leaves out a Both sides value: it goes back to the game's own (that is what "Standard" means).
- Landing keys only for the humans (the bug player has households, a design of its own).
- The view box goes under the marks; its widths (owner's numbers) unchanged.
- Review nit 2 (Begin always writes the difficulty, so an F1 quickness between the tabs goes back to Normal's): kept. The plan asks for it ("the war gets what the tab shows"); the stale Expert was the complaint.
- "full" replaces the rate; at narrow widths (rates dropped) only the orange fill line shows, as before.

## For the joiner and lead
- No View.cs / WarView.cs / SideView.cs change. No wire, no save field, no sim change, nothing per tick.
- Shared files: `Commands.cs` (one line in Update), `Ui.cs` (one accessor after `Panels`): add-only.
- CONTROLS lines 161 and 204 are the panel track's (contract 6.1): left alone. H15's wider doc tidy runs after every join.
- Crash check: a war from each preset; the fold opened and shut; Begin from the bottom row (as humans and as bugs); the first minute's keys 1 and 2; the small map wheeled in and out; a store filled.
