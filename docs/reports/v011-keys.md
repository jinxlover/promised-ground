# v0.1.1 keys (wave 1): done

Branch `track/v011-keys` (worktree `E:/Dirtside-data/wt/v011-keys`), cut from `v011` 10879f3. Items 6, 8, 9, 10 (the page part), 5 note 20.

## Done
- **Camera control** (item 6): the tabs and the "Classic again" / "WASD again" buttons are gone. One line "Camera control:" with two clickable key pictures (the four arrow keys; W A S D), the one in use lit. Picking one switches the layout as before. The first-start question uses the same two pictures under "Camera control:" (its explaining lines are gone).
- **"Reset to default keys"** at the bottom: every key back to the defaults of the layout in use, the layout itself stays.
- **Only rebindable keys on the page** (item 9): `PlayApp.AllKeys` and its drawing gone; `IPlayPart.Keys` and every part's `Keys` list gone (they only fed that page); `CommandsOrders.KeyList` gone. The "Keys, how to play" menu button is now "Keys"; the page's explaining line at the top is gone.
- **Direct control group** (item 10, page part): C0's `direct.*` deeds listed under "Direct control", saved in the same key file. Esc, P, Pause, F9, F11, F12 can't be taken by them, nor the "direct" and "hide" keys (and those two can't take a direct key). `KeyMap.DirectKeys` is now the direct defaults plus Esc: no 1-9. (DirectPart reading `c.Map["direct.*"]` and dropping 1-9 is the direct track's, W2; `DirectPart.Own` is left for them.)
- **Short labels** (item 8): C0 made them; every label checked at 4 words or fewer. Refusal lines shortened ("X is the game's own key.", "Function keys only: F3 to F8, F10.").
- **Panning speed** (note 20): "Panning speed (%)" slider, 25 to 200, saved as `PanSpeed` in play.json, clamped on load (a "NaN" or a file without it gives the start value). Starts at `interface.json` `camera.panSpeedStart` (60). `PlayCamera` takes `panWidthsPerSecond` / `panFastWidthsPerSecond` from `camera` and scales arrows, W A S D and the screen edge alike.

## Lines outside my files (smallest change each)
- `PlayPart.cs` (joint): `IUi.Keycaps(name, top, bottom, lit)` added (word fallback: a button of that name); `IPlayPart.Keys` removed.
- `Ui.cs`: `Keycaps` draws the key-cap picture (arrows drawn as chevrons), registers its name for the smoke test.
- One line removed in each: `Commands.cs`, `DevPart.cs`, `DirectPart.cs`, `SettingsPart.cs`, `WarBar.cs` (its multi-line list), `WarLabels.cs`, `WarMap.cs`, `WarPanels.cs`, `WarSight.cs`; `CommandsOrders.cs` lost `KeyList`.
- `PlayMenu.cs`: button "Keys", page intro line gone. `PlaySmoke.cs`, `PlaySmoke.Panels.cs`, `tools/*.smoke.txt`: clicks use the new names.
- Not changed, for docs W4: `docs/CONTROLS.md` (the first-start buttons, the keys page), `tools/itch_readme.txt` ("Keys, how to play").

## Checks (`tests/Dirtside.Tests/V011KeysTests.cs`, run with `--max 3`, pass)
Each broken once and seen failing: page draws in both layouts and after a reset (broken: Reset kept the changed keys); every label at most 4 words (broken: "Fire the launcher tube now"); PanSpeed 999 / "NaN" / missing loads clamped (broken: no clamp); every `direct.*` deed on the page (broken: Direct group not drawn). Also passed: `V011ContractsTests`, `B4GapsUiTests`, `KeyMapTests`. Build: no new warnings.

## Please try this in the game
1. First start: two key pictures under "Camera control:"; click one and the view moves with those keys.
2. Menu, Keys: the lit picture is the one in use; click the other, then "Reset to default keys" after changing a key.
3. Change "Forward" under Direct control, drive a man (after the direct track lands it reads the new key).
4. Move "Panning speed (%)" and pan with the keys and the screen edge.

## Questions for the owner
1. Direct control keys may share a key with a commander key (they act only while driving), but not with Esc, P, F9, F11, F12, the hide key or the Direct control key. Fine?
2. The page has a small "Direct control" heading over its keys; the commander keys have none. Say if you want one.

## Review
- Found: the page learnt only letters, digits, signs and function keys. Direct control's Sprint (Shift) and Vault (Space) could never be given back after a change (only by "Reset to default keys"), and Ctrl, Tab, Home and the like could never be chosen, so "rebindable" was half done. Fixed: `KeysPage.PressedKey` also takes Space, Shift, Ctrl, Alt, Tab, Backspace, Home, End, Insert, Delete, PageUp, PageDown and the arrows. The commander's deeds refuse Shift, Ctrl, Alt and the arrows (added to `KeyMap.Reserved`: modifiers are gestures, arrows move the view). Esc while listening now cancels, as the old page said it did.
- Check added to `Every_direct_control_deed_is_on_the_page` (Sprint given back to Shift through the page; "move" refuses Shift and Up); seen failing once with the old key reading. V011KeysTests and KeyMapTests pass.
- Read and found sound: camera pictures and lit state, reset (keeps the layout, clears every key incl. direct), reference lists gone, Direct control group in the same key file, PanSpeed clamp/NaN/missing, pan scaling of arrows, W A S D and edge alike, no other game named, labels at most 4 words.
- Not this track's, for the lead: `PlayApp.Keys` still takes Home for `GoHome()` while C0 put "Headquarters" (ship) on Home; in a war the ship deed takes it first, in a battle Home still goes to the fighting.
