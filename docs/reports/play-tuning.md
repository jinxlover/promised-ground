# Playable build: the SETTINGS part (the balance panel)

**Contracts changed:**
- `IUi` has one more member, `SliderOwn`: a slider with the game's own value marked in the middle, orange when changed, with an arrow back. It has a plain fallback in the interface, so any other `IUi` still builds. The real one is in `Ui.cs`.
- New, small: `IChanging` (in `BattleSim.Change.cs`): `Data` and `Change(numbers)`, called between steps. `BattleSim` has it. If somebody wraps the battle, the panel finds it through `Live.Sim`.

**State: done.**

Branch `play/tuning`, copy `E:\Dirtside-data\wt\play-tuning`. **`play/window` (38b7090) and `play/orders` (00593d6) are merged in**, so window, orders and balance already run together here.

## For the player
- **F1** opens the panel, the battle goes on. Tabs: Soldiers, Weapons, Artillery, Bugs, How they behave, Battle size. A search box looks through all of them.
- At the top, six quick changes that move many numbers together (guns, tough bugs, speed, explosions, courage, how many bugs). The + beside each shows every number it moves.
- Nearly everything acts **at once**. `+` behind a name: when he next loads. `*`: needs a new battle; **Start again with these** does that with the same battle number.
- **Hold F2**: the game's own numbers act until you let go.
- Save as (with a note), Load, Reset this tab, Reset all, Copy my changes (a readable list for the clipboard). **Counts** shows killed by what, lost by kind, shells used, minutes.
- Kept in `%APPDATA%\Dirtside`: `presets\*.json`, `last.json`. What was used last is back next time, also in the first battle.

## For builders
- `data/battle/settings.json` describes every number once. **Add a number to weapons, bodies or tactics and a test fails until it is described there** (or listed as `internal` or `unused`). The test also fails if no record takes it. A new `data/battle/*.json` file is checked too.
- `BattleSim.Change`: rules read nearly every number where they use it. If you copy one at the start of a battle, let `Change` carry it over, or mark it `"acts": "new"`.
- `unused` hides numbers no player could feel: nine the rules don't read, Basket bugs' blows (they never fight), and scouting and probing (battles begin with the bugs gathered, so it never happens).
- ORDERS' new numbers (drawn fire, smoke, squads under command) are described too and have sliders.
- With ORDERS merged the battle has six howitzers and four mortars, as its file always said. My own part alone left the battle exactly as it was (compared with the old build on three battles).

## Edits in WINDOW's files
`PlayPart.cs` and `Ui.cs` (`SliderOwn`), `PlayApp.cs` (three lines: the first battle takes the last used numbers; the test script keeps its own folder and leaves the clipboard alone), `PlaySmoke.cs` (one word and one call; the script itself is in `PlaySmoke.Settings.cs`).

## Checked
- Each number was pushed to its ends in the middle of small battles, once, to see whether the battle takes a different course. That is how the `unused` list came about. A few only show in rare moments (dragging a wounded man, a box from the store, nests that go round the side after a failed attack); for those I read the code.
- Tests: `ChangeTests` (a change acts, no change gives the same battle, the description check seen failing on purpose), `SettingsTests` (the panel played without a window: live change, compare, handles, search, save, load, reset, start again; the counts agree with the rules' own).
- The real window, hidden and silent: 82 checks, 0 wrong, the panel among them (typed number, dragged handle, F2, reset). Pictures: `E:/Dirtside-data/play-tuning-smoke/balance.png` and `balance-changed.png`.

## Honest gaps
- Every slider was put at both ends, and the handles, to see that nothing crashes. Not for sense: some ends look silly.
- Fire hurts nobody yet, so "how they burn" is only for the eye. The panel says so.
- Sizes of bodies are under More and need a new battle; the models don't grow with them.
