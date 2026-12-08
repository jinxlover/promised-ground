# Showcase film, plain copy (no ray tracing)

Copy: `E:\Dirtside-data\wt\raster-v014`, branch `showcase/raster-v014`. Task S of `rt-v014\docs\rt\PLAN.md` (T6 minus ray tracing).
This copy keeps cascaded shadows and SSAO exactly as they are. The RT copy merges this branch later.

## State
- [x] Code (commit ef29d26): `Live\ShowcaseRun.cs`, `ShowcaseShots.cs`, `FpsStamp.cs`, `ShowcaseGovernor.cs`, `OffscreenTarget.ReadRgba8(Span)`, Program.cs dispatch
- [x] `tests\Dirtside.Tests\ShowcaseTests.cs`: 20 pass (with CliTests 62 pass). Broken on purpose once: the panel made to write one pixel outside its box, the test named the pixel; restored. Two tests also failed honestly on first run and found a real fault (the cues were made before the film's length was known, so no shells fell during the film).
- [x] The cut-off worker's uncommitted fixes after stills round 1 committed as 41de2e0 (fewer scripted shells, no endless ammo / guns-now, a flame-bug cue with bugs that can't die for 8 s, re-making the picture in a fresh hidden process).
- [x] v0.1.4 merged (affcc71, `main-dirtside` 0fc5691): no conflicts. Release build clean (only old warnings). ShowcaseTests + CliTests + V014CrashTests: 64 pass (Dirtside.Tests), V014CrashTests 2 pass (Dirtside.Sim.Tests).
- [x] Stills round 1 (earlier worker, 11:08, before the fixes above): kept in `out\showcase\plain\stills\round1\`. 26 fps mean, card 35 ms at scale 0.64 and 1500 bugs (governor took every step). Seen by me: tall red/purple/dark vertical bars rising from the battle in wide, barrage and pull-out (a drawing fault, not smoke); smoke fills the lens in 'along the trench' and 'one bug'; 'flame bugs' looks into a dark wall; barrage hidden in fire. Panel readable top right on all.
ound1\`. 26 fps mean, card 35 ms at scale 0.64 and 1500 bugs (governor took every step). Seen by me: tall red/purple/dark vertical bars rising from the battle in wide, barrage and pull-out (a drawing fault, not smoke); smoke fills the lens in 'along the trench' and 'one bug'; 'flame bugs' looks into a dark wall; barrage hidden in fire. Panel readable top right on all.
- [ ] Stills round 2: with a probe (wide and pull-out drawn again once without each solid pass) to find the pass that draws the bars.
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
Stills round 2 (card run), look at each still and the probe pictures, fix in one batch, round 3 if needed (max 3 rounds in all), then one bench.
