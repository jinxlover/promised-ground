# Showcase film, plain copy (no ray tracing)

Copy: `E:\Dirtside-data\wt\raster-v014`, branch `showcase/raster-v014`. Task S of `rt-v014\docs\rt\PLAN.md` (T6 minus ray tracing).
This copy keeps cascaded shadows and SSAO exactly as they are. The RT copy merges this branch later.

## State
- [x] Code (commit ef29d26): `Live\ShowcaseRun.cs`, `ShowcaseShots.cs`, `FpsStamp.cs`, `ShowcaseGovernor.cs`, `OffscreenTarget.ReadRgba8(Span)`, Program.cs dispatch
- [x] `tests\Dirtside.Tests\ShowcaseTests.cs`: 20 pass (with CliTests 62 pass). Broken on purpose once: the panel made to write one pixel outside its box, the test named the pixel; restored. Two tests also failed honestly on first run and found a real fault (the cues were made before the film's length was known, so no shells fell during the film).
- [x] The cut-off worker's uncommitted fixes after stills round 1 committed as 41de2e0 (fewer scripted shells, no endless ammo / guns-now, a flame-bug cue with bugs that can't die for 8 s, re-making the picture in a fresh hidden process).
- [x] v0.1.4 merged (affcc71, `main-dirtside` 0fc5691): no conflicts. Release build clean (only old warnings). ShowcaseTests + CliTests + V014CrashTests: 64 pass (Dirtside.Tests), V014CrashTests 2 pass (Dirtside.Sim.Tests).
- [x] Stills round 1 (earlier worker, 11:08, before the fixes above): kept in `out\showcase\plain\stills\round1\`. 26 fps mean, card 35 ms at scale 0.64 and 1500 bugs (governor took every step). Seen by me: tall red/purple/dark vertical bars rising from the battle in wide, barrage and pull-out (a drawing fault, not smoke); smoke fills the lens in 'along the trench' and 'one bug'; 'flame bugs' looks into a dark wall; barrage hidden in fire. Panel readable top right on all.
- [x] Stills round 2 (13:2x, my run 1): the tall bars were gone (meshes pass 17.5 -> 1.8 ms; they came with endless ammo / guns-now, which 41de2e0 took out; a pass-by-pass probe was taken and then removed). 48 fps mean. Still wrong: 'along the trench' looked through the rifles' smoke (nothing seen, card 28 ms); zoom 1 all flash. Kept in `stills\round2\`.
- [x] Fixes (commit after round 2): 'along the trench' from 4 -> 2.5 m up, pitch 30 -> 22, wider; zoom 1 wider (44 -> 26 m), still at 3.4 s, its shell 25 -> 14 kg.
- [x] Stills round 3 (my run 2, the last allowed): in `out\showcase\plain\stills\`. Corrected after review: panel readable top right on all eight, the tall bars of round 1 gone. Read well: along the trench, one bug, the machine gun. Usable: flame bugs (half hidden in smoke). Not good enough: zoom 1 is mostly white flash, no bugs or ground (the round-2 fix did not solve it); zoom 3 is a fireball against white haze, no bugs or ground; pull-out is about half white smoke and haze; wide is about a third white cloud, and has a dark, stair-stepped vertical shaft at the right (x 1650-1720, y 100-600: looks like a low-resolution volume-light shadow from the tower). No more rounds without the owner's OK (limit 3 used).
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
- [x] Review fixes (commit 54516ce): governor now counts film frames over budget and asks with no step left (stats line); the film starts at render scale 0.64 and 1500 bugs (`ShowcaseRun.StartScale/StartBugs`; the bug step never goes below 1500), so sizing takes nothing; zoom 1 wider (56 -> 38 m) and steeper (26 -> 21), its shell 10 kg and 14 m beyond the bugs; zoom 3 wider and steeper, shells smaller and beyond the focus; pull-out steeper (26 -> 44). These shot changes are not yet seen in stills: round 4 needs the owner's OK. Smoke near the lens not touched (owner decision, below).
- Note: merge commit affcc71 has no `Co-Authored-By` line (the rules want it on every commit). History not rewritten; later merges use `git merge -m` with the full message.
- [x] Validation (review run 1-3, `--showcase --bench --seconds 10`, Unreal 5.9 layer, `DIRTSIDE_VALIDATE=1`; logs in `out\showcase\plain\validate\`). Log line: "Vulkan validation: on (synchronization validation on, including shader accesses)". First run: 18 errors, all one old fault: `liquid_flow.comp` read the liquid's data as set 1, but its pipeline layout has it as set 0 (every flow dispatch invalid), and `liquid_surface.vert` had a writable buffer a vertex stage may not have. Fixed in 3ec200e (the same fault is in `main-dirtside`, from b5-liquid-look). Second run: 0 errors (warnings only: unused shader outputs). Break on purpose: the colour-to-copy barrier before the readback made to wait on nothing; validation reported 10 "WRITE_AFTER_WRITE hazard" errors; restored (file back as committed) and rebuilt.
- [x] Bench after the review fixes (review run 4), `out\showcase\plain\bench.txt` (the old one kept as `bench_before_review.txt`): 82 s, no sizing (starts at 0.64 / 1500 bugs, ladder empty). Whole film 57.1 fps, worst 1% 32, 57% of frames at 60+, card 14.8 ms. Wide 58.5, trench 73.1, zoom 1 70.9 (was 61.4: the new framing), one bug 63.8, zoom 2 38.5 (0% at 60, card 23.6 ms), machine gun 44.9 (1%, card 19.2), zoom 3 60.4, pull-out 68.6. Card per pass: terrain 3.40, volumes 3.00, volume light 1.83, post 1.69, meshes 1.58, shadows 1.00, prepass 0.90, particles 0.72, before the ground 0.30 (the liquid flow, now really running), fog 0.27, ssao 0.12. Governor: asked 74 times with no step left; 1248 of 2700 film frames over budget.
- Not done: stills round 4 to see the new zoom 1, zoom 3 and pull-out framing (needs the owner's OK). The volume-light shaft in the wide shot: to check in round 4 or the film frames; if it shows, move the wide shot's yaw or soften the shaft's upsample. The final film (a later step).

- [x] Second review (2026-12-08): no code change was needed or possible without the owner (below). Build current; ShowcaseTests + CliTests 63 pass.
  - Film path checked end to end (review run 5): `--showcase --seconds 3 --out ...\validate\pipe3s.mp4 --mute` through `run.py --gpu --max 20`, Unreal 5.9 layer, `DIRTSIDE_VALIDATE=1`. Log: "Vulkan validation: on (synchronization validation on, including shader accesses)"; 0 errors (exit 0; the run returns 1 on any), warnings only (unused shader outputs, as before). The ffmpeg pipe and `ReadRgba8` (staging copy + host barrier) ran for 180 frames. ffprobe: h264, 1920x1080, yuv420p, 60/1, 180 frames, 3.000 s. 44 s run. Its fps (36, wide shot) is with validation on: frame 27.5 ms against card 14.1 ms, so not a speed number. Log, stats and two frames pulled from the mp4 in `out\showcase\plain\validate\` (`pipe3s.*`, `crop_shaft.png`, `crop_pool.png`).
  - Wide shot, seen in those frames (the first 3 s; no other shot was drawn): the dark stair-stepped shaft at the right is still there (x 1630-1720, y 200-560), beside a pale distant spire. It barely moves with the shot's yaw (62 -> 74 degrees moves it about 50 px), so a yaw change can't take it out of frame without a different shot. It looks like the sun's shadow of that spire in the fog grid (coarse cells), not smoke volume light; softening it is a change to the game's shared fog/volume shaders: owner decision.
  - Liquids (3ec200e) seen for the first time: the purple pools are now flat bright magenta patches with blotchy edges (round-3 still, before the fix: dark purple stains). This is the game's own liquid look, running at last; the same fault (and fix) is needed in `main-dirtside`. Panel top right on every frame.

## What it is
`Dirtside --showcase [--out film.mp4] [--bench | --stills] [--keep-frames] [--seed N] [--bugs 2500] [--men 300] [--fps 60] [--scale 0.77] [--seconds S] [--mute]`
- A real battle (the rules' `BattleSim`, every live part, drawn as `--live battle` draws it), 28 s played before frame 0, shells and flame bugs scripted so the action is where the camera is.
- 45 s, 2,700 frames, 8 shots: wide, along the trench, zoom 1 (blast, 0.2x), one bug followed, zoom 2 (flame bugs, 0.25x), the machine gun, zoom 3 (barrage, 0.3x), pull out. 12 hidden frames at every cut.
- Top right on every saved frame: fps (mean of the last 20 frames' time on the clock), `frame .. ms   card .. ms`, and `slow motion 0.25x` while it lasts. Written on the processor into the bytes.
- Governor: before frame 0 it looks at both ends of every shot; above 14.5 ms on the card (or 16.4 ms a frame) it takes the next step and the picture is made again. This copy's ladder: render scale 0.77 -> 0.70 -> 0.64, then bugs 2500 -> 1500 (never below 1500). Since the review the film starts at 0.64 and 1500 (`ShowcaseRun.StartScale/StartBugs`), so the ladder is empty and sizing takes nothing; the stats count film frames over budget either way. Those can't change while the film runs, so during the film it only counts.
- Stats text says `copy: plain`. Output: `E:\Dirtside-data\out\showcase\plain\` (`film.mp4` + `film.txt`, `bench.txt`, `stills\`).
- No sound is ever made in this mode (it never opens the sound engine); no window.

## For the RT copy (merge notes)
- `ShowcaseRun.Copy` / `CopySays`: set your own word. `StartScale` / `StartBugs`: this copy starts at 0.64 / 1500; set your own (the plan's 0.77 start) or pass `--scale`. `ShowcaseRun.MoreSteps`: your governor steps, put before render scale. `MoreStats`: extra lines. `AfterFrame`: called after every measured frame.
- `GovernorStep(Name, Live, Card, Down, Up)`: `Live` true = may change between frames of the film.

## Next (owner decisions)
0. Tell the owner: `main-dirtside` has the liquid fault fixed here in 3ec200e (flow read set 1, its layout has only set 0; a writable buffer in a vertex stage); the game needs the same fix, and the liquid then looks as in `validate\crop_pool.png`.
1. OK for one more stills round (round 4) to check the new zoom 1, zoom 3, pull-out and flame-bug framing, before any film run? If zoom 1 or zoom 3 is still mostly white, the next step is to aim them at ground and bugs with the burst to the side, or cut the blast's bright part on those cues. Command: `python tools\run.py --gpu --max 20 -- src\Dirtside\bin\Release\net10.0\Dirtside.exe --showcase --stills --mute`.
1b. The wide shot's shaft (fog shadow of a distant spire): accept it, change the wide shot (a different place, not just yaw), or soften the game's fog shadow (a game-wide look change)?
2. Zoom 2 (38.5 fps) and the machine gun (44.9 fps) stay below 60: accept that, or allow a cut (smaller or thinner smoke and flame near the lens in those two shots; volumes 3.0 ms and volume light 1.8 ms are the biggest passes after terrain), or a render scale below 0.64. A cut could be a governor step that thins the smoke while the film runs, so this copy's governor acts instead of only counting. Then one film run (T7); nothing is filmed before these answers.
