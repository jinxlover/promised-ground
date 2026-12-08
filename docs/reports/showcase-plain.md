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
- [x] Stills round 2 (13:2x, my run 1): the tall bars were gone (meshes pass 17.5 -> 1.8 ms; they came with endless ammo / guns-now, which 41de2e0 took out; a pass-by-pass probe was taken and then removed). 48 fps mean. Still wrong: 'along the trench' looked through the rifles' smoke (nothing seen, card 28 ms); zoom 1 all flash. Kept in `stills\round2\`.
- [x] Fixes (commit after round 2): 'along the trench' from 4 -> 2.5 m up, pitch 30 -> 22, wider; zoom 1 wider (44 -> 26 m), still at 3.4 s, its shell 25 -> 14 kg.
- [x] Stills round 3 (my run 2, the last allowed): in `out\showcase\plain\stills\`. Every still looked at: panel readable top right on all eight. Wide, trench, one bug, machine gun, pull-out: battle clear, action in frame. Flame bugs: bugs in frame, half hidden in smoke. Zoom 1 and barrage: big close blasts, fire fills much of the picture (the bugs hard to make out in zoom 1). No more rounds (limit 3).
- [x] Bench (my run 3), `out\showcase\plain\bench.txt`, 152 s:

| shot | fps | worst 1% | at 60+ | frame ms | card ms |
|---|---|---|---|---|---|
| wide | 59.1 | 36 | 57% | 16.9 | 13.8 |
| along the trench | 75.2 | 52 | 96% | 13.3 | 11.1 |
| zoom 1 (0.2x) | 61.4 | 32 | 64% | 16.3 | 13.8 |
| one bug | 63.8 | 46 | 74% | 15.7 | 12.5 |
| zoom 2 flame bugs (0.25x) | 40.9 | 30 | 0% | 24.5 | 22.2 |
| machine gun | 39.9 | 25 | 0% | 25.1 | 21.9 |
| zoom 3 barrage (0.3x) | 58.8 | 39 | 42% | 17.0 | 14.7 |
| pull out | 69.2 | 46 | 85% | 14.5 | 11.8 |
| **whole film** | **55.9** | 29 | 52% | 17.9 | 15.2 |

Card per pass (mean ms): terrain 3.37, volumes 3.34, volume light 1.82, post 1.75, meshes 1.64, shadows 1.06, prepass 0.97, particles 0.82, fog 0.30, ssao 0.12. Governor took every step before frame 0 (scale 0.70, 0.64, bugs 2500 -> 1500); the ladder is empty, so 60 is not held in zoom 2 and the machine gun (about 40 fps, card 22 ms: smoke and flame close to the lens).
- Not done: Vulkan validation run with a deliberate break (not in this task's steps; no card run spent on it). The final film (a later step).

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
Owner decision: accept about 40 fps in zoom 2 and the machine gun, or allow more (smaller smoke near the lens in those two shots, or a lower render scale than 0.64). Then the film run.
