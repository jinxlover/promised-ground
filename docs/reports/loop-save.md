# Saving and loading (loop/save)

**State: done for the war as it stands on loop/base.** A war can be saved at any moment and goes on exactly the same. Builders: read `docs/SAVING.md` (one page, almost nothing to do).

**In the game:** Load and Save in the menu (name, date, hours played, small picture, how the war stands), **Ctrl+S** quick save, **F9** back to it (F5 belongs to the saved views in CONTROLS.md), a save by itself every 5 minutes into five places that take turns, and one on leaving the war or the game. A loaded war begins paused, with the camera, number groups and F1 numbers as they were. Files: `%APPDATA%\Dirtside\saves` (the name comes from `SettingsState.Usual`, nowhere else).

## Proved
- Saved in the middle of a fight (shells in the air, people falling and down, a depot half built), then 2,000 ticks: same number and **every saved field equal**, on 1 and 10 threads. Also from another process.
- A war that goes on while it is written is saved as it was at the moment of saving.
- Older saves open when things were only added; otherwise they are refused in plain words, and so are damaged files. A failed save leaves the old one whole.
- The check fails for what can't be saved. Broken on purpose: a `Timer` in the war, a forgotten `Touch`, the war's dice marked `[Made]`: each was caught.
- In the hidden window: quick save, named save, automatic save, save on leaving, load, groups back, and a problem report of a loaded war played back to the same numbers. The old battle's number is unchanged (00C820229EDFF447).

## Measured (10,000 bugs, 40 squads, 4 threads, PC in use by others)
| | Ground of a few minutes (about 2,000 pieces) | Ground of a long war (16,000 pieces) |
|---|---|---|
| The game stands still | 14 to 25 ms | 18 to 24 ms |
| Written beside the game | 0.4 to 0.7 s | 3.3 s |
| File | 15 MB | 128 MB |
| Loading the rules (not the picture) | 1.3 to 2.6 s | 2.4 s |
Ticks while writing are as long as before. Without `WarSave.Prepare` at the start of a war the first save takes 260 ms.

## How
`SavedState.Take` copies everything between two steps, by walking the fields of the real types; ground pages stay behind and are taken a little later (or just before they are changed). Loading builds the world from its seed and fills it in.

## For the joiner
- **After joining run `EverythingIsSavedOrMarked`.** With loop/scale expect lines of `Marks.cs` for `Footing` and `WayMaps` to be stale (delete them) and new marks: `Footing._gate` (locks), `_spare`, `_spareWalls` (empty pages). Pages with `Seen` in them are history and must stay unmarked.
- With loop/map: `PlanetMap` should be `[Made("from the seed")]` except what is dug out of the fields. `WarSetup` needs nothing.
- `PlayApp` is `partial` now; mine is `SavesApp.cs`, with one-word hooks in `PlayApp.cs` (`LeaveWar`, `SaveWork`, `SaveKeys`, `AskShot`, `TookShot`, `SaveWords`, `Arrived`, `Balance`). Whoever rewrites `Show` keeps `Arrived(c, from)` as its last step. Menu: pages `Load` and `Save`.
- View's moving origin: the camera is saved as `Focus` in metres of the map; check that after joining.
- Contracts changed: `PlaySetup.Save`, `PlaySettings.Autosave`, `[Kept]` for fields of window parts, `Earth.Page : SlowPage`, `BattleTape.Read(text, battle, save)`. `View.cs` and `WarView.cs` unchanged.

## Not done
- Never run with the Vulkan checks on (they aren't installed here): the small picture copies the window image before the panels are drawn.
- Not measured on the 32 km planet, which isn't on this branch. What isn't in pages is copied while the game stands still: about 1 ms for each MB.
- Leaving a very long war waits up to 3 s for its last save without saying so.
- Only wars can be saved, not the old battle.
