# b5-liquid-look: blood and bug juice in the picture (Build 5, wave 3, item 1)

Branch `track/b5-liquid-look`, worktree `E:/Dirtside-data/wt/b5-liquid-look`, cut from `build5` after the wave 2 join (3ac8c36). The worktree did not exist when this run began (the last run stopped before it); it was made now. Done.

## What I did
- **The card's own flow** (`Liquid/LiquidGpu.cs`, `shaders/liquid_flow.comp`): quarter-metre cells in a 256 m window round the camera, run in 16 m blocks that are wet. Virtual pipes over the real ground (with trenches cut in, from the Earth), two small steps a frame (one when it took over 1 ms), thickening as it ages (`setsFrom`, `setsAfter`, `setFlow`), a film that stays put. Each metre is nudged toward the rules' volume (added at the lowest cells), so it finds the true crater and trench floor and never drifts. State kept frame to frame. Recorded in C0's `BeforeGround` hook: no frame late.
- **The surface** (`liquid_surface.vert/.frag`): drawn after the ground, level where it stands, rippling where it runs, opaque when deep, so pools in craters, trenches filling and a flooded trench (0.5 m) read. Soft cut edge.
- **Red and purple, everywhere** (`shaders/liquid_look.glsl`): one look for every bug fluid. Bug juice is purple, metallic, shimmering (a thin-film stand-in shifts the reflection's tint with angle and thickness); it sets (rougher, half the shimmer) and dries to graphite-violet with metal flecks, never matte. Human blood is red, dries to a matte brown-black crust. Where they meet: marbled streaks, never brown. Changed to it: gore drops, strings, sheets, mist, pieces' wet coat, stains (`gore_*`), and wounds on bodies (`crowd.frag`: bug wounds keep their metal, also on the dead).
- **Colours from data only:** a new `planet.json` `look.liquid` block (with `look.blood`, `look.juice`, `look.juiceMetal`), read by `Liquid/LiquidColours.cs` into the frame block. A missing key stops the game with its name.
- **The ground** (`ground.frag`): soil the liquid soaked into is darker, glossier and faintly tinted (red-brown, violet for juice); dried stains from the rules' copy, broken up; from afar (outside the card's window) the pools tint the ground.
- **River plume:** where blood or juice ran into a river or lake (rules' `CopyPlumes`), a short red or purple plume leans out from the bank into the water, streaks and fades (`plumeSeconds`, `plumeLong`). Drawn on the water.
- **Fog** (`Liquid/LiquidSeen.cs`): the picture keeps its own copy of the rules' liquid, refreshed only in 8 m groups our side watches now. Live flow runs only in watched blocks; elsewhere pools, stains and soaked soil stay as last seen; never-seen fights show nothing.
- **Removed:** the fake `Pool` and `Trickle` stamps in `GorePart.cs` (and their 5 callers). Splats, smears, drops stay as stains.

## Joints and files outside the list (one line each)
- `src/Dirtside.Sim/War/Build5Data.cs`: `PlanetLook` gains `Liquid` (a new `LiquidLook` record, no defaults in code).
- `src/Dirtside/Render/FrameLighting.cs` + `shaders/lighting.glsl`: 9 vec4s appended to the frame block (`LookBloodDeep` .. `LookFilm`).
- `src/Dirtside/Render/FrameRenderer.cs`: one line in `LookConstants` calls `LiquidColours.Fill`.
- `src/Dirtside/Ground/GroundPass.cs`: makes `LiquidGpu`, its set is the ground's set 2 (layout, bind, dispose). look-wire W4 also edits `ground.frag`: my parts are marked "liquid-look W3".
- View.cs, WarView.cs, Orders.cs, PlayPart.cs: not changed.

## Data keys added
- `planet.json` `look.liquid`: colours `bloodDeep`, `bloodDry`, `bloodThrough`, `juiceDeep`, `juiceDry`, `juiceThrough`, `soakBlood`, `soakJuice`; numbers `bloodRough`, `bloodDryRough`, `juiceRough`, `juiceSetRough`, `juiceDryMetal`, `shimmer`, `shimmerSet`, `filmScale`, `soakDarken`, `soakTint`, `plumeStrength`, each number with a `settings.json` line (Planet tab, "How blood and bug juice look").

## Checks (`tests/Dirtside.Tests/B5LiquidLookTests.cs`), each seen failing once
- Colours load from data, blood red, juice purple and metallic; a missing key fails loudly by name. Broken by letting missing keys fall back to 0: failed "No exception was thrown".
- The liquid's shaders and every changed gore/ground/crowd shader compile. Broken with a syntax error in `liquid_flow.comp`: failed.
- Headless graphics card (`tools/run.py --gpu`): the pass builds its pipelines (flow and surface) and records its flow with 0 tiles and with 1,024 tiles (all 256 blocks flowing and drawn), allocating nothing per frame. Broken by an array made each frame: failed "Expected: 0". The surface's draw itself is recorded only in the game (it needs the scene's targets); its pipeline is built here.
- Also run: SettingsTests and B5ContractsTests (frame block size). All pass. Solution builds, no new warnings.

## Could not do / notes
- I could not look at it: running the game is the owner's. Colours are first numbers; the planet look (black ash, fungus) isn't wired yet (look-wire W4), so "reads on ash and fungus" is by design (dark glossy tint, saturated red) and needs your eye.
- The flow ignores what stands on the ground (bodies, wrecks): only the ground's shape, as the rules.

## Please try this in the game
1. A big fight on open ground: red and purple pools form, run downhill in the first minutes, stop, and leave a darker soaked patch and a stain.
2. Look close at bug juice, running and still: purple, metallic, shimmering. Where red and purple meet: streaks, not mud.
3. A fight in front of a trench: it fills from where they fall, along the floor, then up; at 0.5 m the trench reads as flooded.
4. Fight beside a river: a short coloured plume where it runs in.
5. Fight where none of your men can see, then walk there: you see the stains as they are once you look; walk away and they stay as you last saw them.
6. Frame rate in the biggest fight you can make, close to the ground.

## Questions for the owner
1. With gore set to Off, the liquid (pools, flooded trenches) still shows, because it is part of the rules (a flooded trench gives no cover). Should Off hide it too?

## Review (adversarial pass, wave 3)
Read the whole track against U 3D, steps 7-10, check-U, Z5-critic section 2 (U) and C3, and the owner's words. Fixed:
1. **New flowing blocks never started from the rules' copy.** `RecordFlow` set every run entry's "new" mark back to 0 right after recording, but that list is mapped memory the card reads only when the frame runs, so the card always saw 0. A block coming into the window kept whatever the slot last held (liquid from another place, 256 m away) until the nudge wore it off. The clearing is removed; `Frame` writes the list whole each frame.
2. **Only one river plume per rules step.** Every inflow of one step has the same time, and the "already taken" test used `<=` after moving the mark on the first, so a fight along a bank showed one plume. Now all inflows newer than the last step are taken.
3. **An allocation each rules step:** `LiquidSeen.Update` went over the rules' tiles with `foreach` on `IReadOnlyList` (a boxed enumerator, twice a step). Now by index.
Left as is (noted): the depth step reads neighbours' juice share and age while they are being written (a small race between workgroups); it can only nudge colour mixing at block edges, never depth or a crash. Gore level Off still shows pools (question 1 stands).
Build clean (0 errors); B5LiquidLookTests run once after the fixes: 3 passed.
