# v0.1.3 join

All five tracks joined into `v013`, in order: hud, orders, text, look, perf. Each was a `--no-ff` merge.

## Conflicts
- **`src/Dirtside/Play/WarBar.cs` (hud and text).** Hud (#23) removed the cost card that followed the pointer: what you are holding now shows its card on the build panel. Text (#35) changed that pointer card so a trench shows no per-metre time.
  I kept hud's change, so the pointer card stays gone. Text's trench rule now applies to the hovered tile (0 for a trench) and to the held card on the panel, which uses `TrenchSeconds`: the whole time once a line is drawn, nothing before that.
- No other file had a conflict. Files changed by more than one track merged cleanly: lighting.glsl and FrameLighting.cs (look and perf), PlacesPart, FrameRenderer, PlayApp, WarPanels, Commands, interface.json, war.json, settings.json.
  I checked by hand that the frame block in `lighting.glsl` has the same fields, in the same order, as `FrameConstants`: perf's point grid sits after the point lights, and look's `nightSeen` is last.

## Build and checks
- `Dirtside.sln` Release builds with no errors.
- WarBar was the only logic I rewrote, so I ran only the hud and text checks (V013HudTests, V013TextTests), once: 7 passed.
- `src/Dirtside.Sim/View.cs` was not touched by the join.

## Questions for the owner
- None from the join.
