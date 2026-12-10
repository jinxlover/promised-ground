# v0.3.3 track: panel (H05 panels, H10 Make bar, P2 call key, P3 call tiles)

Plan: `E:/Dirtside-data/v033-prep/plan-v033-panel.md`. Contract: `E:/Dirtside-data/v033-prep/contract.md`. Branch `track/v033-panel` from `2afece53`.
Testing: build only (Release, 0 errors, no new warnings); no tests, the game not run (the owner's rule). The lead runs one crash check after the join.

## Status
Done. Everything in the plan is built; nothing left for later.

## What changed for the player
- **Command panels (H05).** Three to a row; every order keeps its place (row 1 Move, Attack move, Stop; an empty cell where a kind has no Attack move). Switches (stances,
  formations, crate kinds, the Ox's shells) moved to slim rows under the grid behind a hairline, lighter, keys on hover. Rifle squad: 21 grid buttons to 14, same height.
  One word, **Fire**, for G (button, what it says, Keys page).
- **Real bug fixed:** a squad's Build list was never drawn (`WarBar.Bar` returned for squads) yet held `BarOpen`, so every order key (and the calls key) died while it was "open".
  Now one **Build (B)** for every builder; a squad's opens its own list ("Build: rifle squad") with the trench line already in hand. Trench button gone.
- **C and V** with only guns in hand (nothing aimed): Walk / Hold line, as the corner letters say. Only Sowers and howitzer tanks: V arms Hold line.
- **Keys page:** short headed groups (Orders, Squads, Guns and calls, Building, Finding, Pages, More) and a read-only "Fixed keys" list.
- **Make bar (H10):** top left; one tile per ship make (nothing locked), a gap, one per gun works. Ship tiles: the ship panel's clicks from the same code (`MakeClicks`).
  Works tiles: click takes it in hand, double click goes there. No key, humans only. The ship panel now underlines the make being made.
- **Call bar (P2, P3).** Real cause of P2: nothing but the calls key put the lit bar out, so after one Y the bar stayed lit all war and 1 to 4 were calls, not groups (the
  second Y put it out, so the 1 went to the group key); its lit look (a thin bone frame) was too faint to see. Also, an open (or the hidden squad) build list swallowed Y.
  Now: lit for one pick; out on a pick, Y, Esc (taken), any click off the calls, G, or 6 s (`calls.litSeconds`). 1 to 9 pick (only as many as there are calls).
  Lit look: orange frames, larger orange numbers, an orange "Calls (Y)" label. Caps Lock (W A S D) goes the same path. Each call shows its name and price under its tile.
  `CallMarks.Order` 58 to 48: a click on a call never also places a building in hand under it.

## Files
`Play/Ui.cs` (add-only: `SwitchButton`, `Rule`, `Square`), `Play/CommandPanel.cs`, `Play/WarBar.cs`, `Play/PlayPart.cs` (`PlayContext.TakeBuilding`, doc lines),
`Play/KeyMap.cs`, `Play/KeysPage.cs`, `Play/CommandsWalk.cs`, `Play/CommandsCalls.cs`, `Play/CallMarks.cs` (`CallAim.LitFor`), `Play/Commands.cs` (`CallBarOut` in Press,
`TakeBuilding` in the constructor), `Play/WarPanels.cs` (Draw's MakeBar line, `MakeClicks` use, `Loop` size), new `Play/WarPanels.MakeBar.cs`; `docs/CONTROLS.md` (1i.2 and the
old lines the plan named), `docs/CONTRACTS.md` (panel table, new members).
Kept the contract's household cells (CLych, CPit), the Nest and Flight rows, the KindNow Flight branch, NestWords/NestLit/NestLine hooks.

## View border
No `View.cs`, `WarView.cs` or `SideView.cs` change. Nothing new on the wire, no save field, no Sim change, no data number added (the contract put them in).

## Choices (nobody asked; reasons)
- Switch words at rest use a quiet bone (not the grey of a can't-press button), so a switch never looks disabled.
- The calls key now works with a build list open (the bar's letters never include it). Fits "one dead key less" and the RTS norm.
- The lit bar also goes out whenever it can't be seen (big map, research tree, first person).
- A call's whole cell (tile, name, price) takes the click, not only the tile.

## Review fixes (all three findings confirmed and fixed)
1. A squad's list stayed open after its trench tool was put back, holding G H M F Z X C V and eating the next right click. Now right click or Esc that puts the tool back
   also closes a squad's list (`WarBar.PutBack`); engineers' lists stay open as before (plan choice 6).
2. A click that the build tool (or a panel, or the small map) took first never reached `CallBarOut`, so the lit bar stayed lit. New `PlayInput.Clicked` (set by `Hands`,
   never cleared by users; `Bare` blanks it) is what `CallBarOut` reads now. CONTROLS 1i.2 line reworded to match.
3. The F1 "This battle so far" panel first opens below the Make bar (`WarPanels.MakeBarBottom`), not under it.

## Commits
`053b6006` code; the docs commit after it (see git log).
