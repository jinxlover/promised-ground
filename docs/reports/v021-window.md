# v021-window: window modes (v0.2.1)

**Done.** Graphics page: "Window" with three tabs, Windowed / Borderless / Full screen, and a dim line "F11: windowed and back".
F11 swaps between windowed and the full-screen kind last chosen (Borderless or Full screen; Full screen until one is chosen).

- `PlaySettings.cs`: the positional `FullScreen` is gone. New `Window` ("windowed", "borderless", "full") and `FullKind` ("borderless", "full").
  An old play.json's `"FullScreen": true` is read once on load (gives "full"); nothing writes it again. `GraphicsWas` keeps `Full` and adds `Window`; `Mode` puts back the right one for old and new files.
- `PlayApp.cs` (only the brief's lines): `SetWindow(mode)` replaces `SetFullScreen`; `GoWindow(mode)` replaces `GoFull`, remembers the mode shown, does nothing if already shown.
  Windowed: edges on, restored, 80% of the work area, maximized. Borderless: edges off, restored first, then the whole primary monitor (taskbar too), not maximized. Full: full screen (as before).
  Start shows the saved mode after maximizing. A card-failure start (`Before`) drops to windowed and keeps the earlier mode; `GoodStart` puts it back. Nothing changes with a script.
- `PlayMenu.cs`: Graphics page only. `docs/CONTROLS.md`: the F11 line. `KeysPage.cs`: one comment's wording.
- No sim files, no View.cs/WarView.cs/SideView.cs/Orders.cs, no data, no shaders, no icons (nothing makeable), no sounds.

**Build:** `dotnet build Dirtside.sln -c Release` succeeds; a full rebuild shows no new warnings (review fix: `OldFull` reads "FullScreen"u8, clearing BRUTALCORE0011; the CS8602 at PlayApp.cs:487 was already on main-dirtside). No tests written or run, the game not run (testing rule).
**For the owner to try:** each of the three modes from the Graphics page, F11 from each, quitting in Borderless and starting again.
**Joiner:** PlayApp.cs hunks are at `Before`/`GoodStart` (~139-152), the window made (~178), `SetWindow`/`GoWindow` (~259-283) and F11 (~460); v021-side's lines are untouched.
