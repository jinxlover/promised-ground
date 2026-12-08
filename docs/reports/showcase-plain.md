# Showcase film, plain copy (no ray tracing)

Copy: `E:\Dirtside-data\wt\raster-v014`, branch `showcase/raster-v014`. Task S of `rt-v014\docs\rt\PLAN.md` (T6 minus ray tracing).
This copy keeps cascaded shadows and SSAO exactly as they are. The RT copy merges this branch later.

## State
- [x] Code (commit ef29d26): `Live\ShowcaseRun.cs`, `ShowcaseShots.cs`, `FpsStamp.cs`, `ShowcaseGovernor.cs`, `OffscreenTarget.ReadRgba8(Span)`, Program.cs dispatch
- [x] `tests\Dirtside.Tests\ShowcaseTests.cs`: 20 pass (with CliTests 62 pass). Broken on purpose once: the panel made to write one pixel outside its box, the test named the pixel; restored. Two tests also failed honestly on first run and found a real fault (the cues were made before the film's length was known, so no shells fell during the film).
- [ ] Stills run (`--showcase --stills`), every still looked at
- [ ] One `--showcase --bench`, table below
- Not done here on purpose: the final film (a later step films both copies).

## What it is
`Dirtside --showcase [--out film.mp4] [--bench | --stills] [--keep-frames] [--seed N] [--bugs 2500] [--men 300] [--fps 60] [--scale 0.77] [--seconds S] [--mute]`
- A real battle (the rules' `BattleSim`, every live part, drawn as `--live battle` draws it), 28 s played before frame 0, shells and flame bugs scripted so the action is where the camera is.
- 45 s, 2,700 frames, 8 shots: wide, along the trench, zoom 1 (blast, 0.2x), one bug followed, zoom 2 (flame bugs, 0.25x), the machine gun, zoom 3 (barrage, 0.3x), pull out. 12 hidden frames at every cut.
- Top right on every saved frame: fps (mean of the last 20 frames' time on the clock), `frame .. ms   card .. ms`, and `slow motion 0.25x` while it lasts. Written on the processor into the bytes.
- Governor: before frame 0 it looks at both ends of every shot; above 14.5 ms on the card (or 16.4 ms a frame) it takes the next step and the picture is made again. This copy's ladder: render scale 0.77 -> 0.70 -> 0.64, then bugs 2500 -> 1500. Those can't change while the film runs, so during the film it only counts.
- Stats text says `copy: plain`. Output: `E:\Dirtside-data\out\showcase\plain\` (`film.mp4` + `film.txt`, `bench.txt`, `stills\`).
- No sound is ever made in this mode (it never opens the sound engine); no window.

## For the RT copy (merge notes)
- `ShowcaseRun.Copy` / `CopySays`: set your own word. `ShowcaseRun.MoreSteps`: your governor steps, put before render scale. `MoreStats`: extra lines. `AfterFrame`: called after every measured frame.
- `GovernorStep(Name, Live, Card, Down, Up)`: `Live` true = may change between frames of the film.

## Next
Stills run is going; then look at each still, fix in one batch, then one bench.
