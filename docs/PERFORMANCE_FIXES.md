# Performance fixes

For the build after v0.1.7. Not part of v0.1.7. Nothing here has been changed or tried yet: this is what is slow, why, and how to fix it.

Evidence: the timer runs in `E:/Dirtside-data/perf/` (probeA = your settings: quality high, render scale 0.76, the picture drawn at 2188x1082 and shown at 2880x1424). The timers are on branch `perf/probe` (commit 4c65550a, timers only).

**Caveat:** the v0.1.7 builders were compiling on this PC during probes A, B and C. Processor times may be too high, badly so in places (see 2.4). Card (graphics) times look steady in probeA, but not in probeB: its calm ground alone (15.2 ms) is above the whole ground figure of the clean spectate2 run at the same size (11.1 ms). The earlier runs spectate1/2 had the PC to themselves and are used to check.

Line numbers are for the main code (`main-dirtside` 5688fe9a), not the probe branch, whose lines are shifted by its timers.

---

## 1. The budget, and where the time goes now

60 fps means one picture every **16.7 ms**. With vsync on (your setting), a picture that misses 16.7 ms waits for the next screen refresh. Frames of about 22 ms therefore come out as a mix of 60 and 30 fps pictures: about 45 on average, and uneven to the eye.

Today the processor and the card **take turns**: the processor prepares the frame, hands it to the card, then waits until the card is done (`GpuContext.SubmitAndWait`, `Gfx/GpuContext.cs:296`, called from `Render/FrameRenderer.cs:385`). The one thing that already runs at the same time is the rules: one rules tick a frame is worked out on a second processor thread while the card draws. So **frame = card time + the main thread's processor time**, not the larger of the two.

Your settings (probeA), mean ms per frame:

| Scene | Card total | Ground | Smoke and blasts | Post (smoothing, blur, glow) | Units and buildings | Depth prepass | Rays | Rest | Processor, main thread | Frame (fps) |
|---|---|---|---|---|---|---|---|---|---|---|
| Calm (start, dusk) | 10.5 | 4.5 | 0.0 | 1.6 | 1.3 | 1.9 | 0.8 | 0.4 | 3.1 | 16.6 (60) |
| Fight (first wave) | 15.7 | 6.8 | 2.9 | 1.8 | 1.6 | 1.0 | 0.9 | 0.7 | 5.7 | 22.0 (45) |
| Trench fight | 16.5 | 7.0 | 3.1 | 1.8 | 1.8 | 1.1 | 0.9 | 0.9 | 4.4 | 21.6 (46) |
| Night fight | 12.7 | 4.7 | 2.1 | 1.7 | 1.8 | 1.1 | 0.9 | 0.5 | 17.6 * | 34.7 (29) |
| Far view | 12.4 | 3.7 | 1.8 | 1.8 | 2.8 | 1.2 | 0.8 | 0.4 | 19.8 * | 36.4 (27) |
| 4x speed (170-335 s) | 16.3 | 6.5 | 3.0 | 1.8 | 2.1 | 1.1 | 1.0 | 0.8 | 26.6 | 44.9 (22) |
| Ox tanks drive out | 17.0 | 6.7 | 3.5 | 1.8 | 2.3 | 1.1 | 0.9 | 0.7 | 4.5 | 22.2 (45) |

"Smoke and blasts" = volume light + volumes + fog. "Rest" = stones, grass, trenches, particles, interface.
"Processor, main thread" = the sum of the probe's "frame (mean over the measure)" parts, leaving out the wait for the card and the screen, and the rules on the second thread. Check: card + this = 21.4 against a measured 22.0 in the fight, 42.9 against 44.9 at 4x. (The log's own "processor" figure is different: it is a smoothed value from the end of each measure, and it counts the second thread's rules too.)
\* Probably inflated by the compiling (2.4).

Biggest processor parts (probeA "frame (mean over the measure)" lines):
- Calm: writing commands 0.6, crowd prepare 0.45, ground prepare 0.4, crowd tick 0.35, shadow fit 0.3. (Rules 1.3, on the second thread.)
- Fight: **gore tick 2.4**, writing 0.5, ground 0.5, crowd prepare 0.35. (Rules 1.2, on the second thread.)
- 4x: **gore tick 5.9, crowd tick 5.9**, crowd prepare 3.5, rules on the main thread 2.2, ground 1.6, liquid 1.1, writing 1.1. The rules take 10.1 ms a frame in all, but about 7.9 of that is on the second thread while the card draws.

**What this says:** at calm the game makes 60 with a little room. In any fight the card alone is 15.7-17 ms, right at the limit, and the main thread's 4.4-5.7 ms is added on top, so it lands at about 22 ms. Reaching 60 in fights needs both: stop the taking turns, **and** take about 3 ms off the card. At 4x the processor side alone is about 27 ms a frame, more than the card.

**You see about 30 fps; this run measured about 45 in fights.** The gap is not explained yet. Possible reasons: your real window is bigger than the 2880x1424 picture assumed here, the real clock gives more ticks a frame than the smoke run's fixed step, or the counter you read shows something else. Run 6 in section 4 settles it.

---

## 2. The causes, biggest first

### 2.1 Processor and card take turns (costs 3-6 ms a frame at 1x; about 27 at 4x)
- Evidence: every probeA measure: frame ≈ card + main-thread processor (fight: 15.7 + 5.7 = 21.4, measured 22.0).
- Code: `Gfx/GpuContext.cs:296-314` (one command buffer, one fence, waits right after submit); called from `Render/FrameRenderer.cs:385`. Only one rules tick runs while the card works (`WhileWaiting`, `StepAhead` at `Play/PlayApp.cs:314`).
- spectate1 (small picture 1232x692, PC idle): card 6.4-9.4 ms, frames 16.5-17.6. It stays near 60 only because card + processor still fits under 16.7 at that size.

### 2.2 The ground's colour shader (4.5-7 ms of the card)
- Evidence: `terrain: land` 4.54 calm, 6.78 fight, 7.01 trench fight (probeA). The biggest single card part in every close view.
- Code: `src/Dirtside/shaders/ground.frag` with `lighting.glsl` (`shade`, `hazed`) and `ground_common.glsl`.
- What makes it heavy:
  - **About 25-60 texture reads a pixel.** On dug ground alone 14 (shape, 4 for the wander, soil, 4 for the bend, 4 for "around"), then noise 3 + 2 + 3, grass 4 + 2 + 3, bare earth 4-8, water up to 9, cracks 2-3, the land map, then lighting.
  - **Reads that are then thrown away.** `fine` and `mid` noise are read and then mixed to 0.5 far off (ground.frag:43-46). The 5-step mirror search (ground.frag:226-231) runs on every water pixel on dug ground, near or far.
  - **The bolts' glow in the air runs for every pixel on screen.** `hazed()` (lighting.glsl:332-356) loops over up to 16 bolts (`inAir` 16, data/battle/planet.json) with two `atan` and a square root each, wherever the pixel is. `shade()` calls `hazed` once (lighting.glsl:631). ground.frag calls it 4 more times on water and cracks.
  - **Pairs that cancel.** `hazed(x, p) - hazed(vec3(0), p)` (ground.frag:242, 244; ground_plants.frag:26). The sky and bolt glow cancel out and only `x` times the haze's see-through share is left. Each pair runs the 16-bolt loop twice for nothing.
  - **A fight adds up to about 50%.** The same view costs 4.5 ms calm and 6.8-7.0 in the day fights: the bolt glow, the bolt lights (up to 24 a cell), point lights, and the smoke's shadow (`volumeSunTransmittance`: 2 noise octaves and a read per smoke cloud). But the night fight costs only 4.7, so which of these carries the extra isn't known; run 2 in section 4 splits it.
- **Cost against picture size.** Fights: 1.0 million pixels → 4.4 ms (probeC), 2.4 → 6.8 (probeA), 4.1 → 15.3 (probeB) or 15.5 for the whole ground (clean spectate2). That is roughly 3-4 ms per million pixels, but not a clean line: from 1.0 to 2.4 million it grew less than the pixels (1.6x for 2.3x), from 2.4 to 4.1 more (2.3x for 1.7x). The ground mesh doubles over that same step (see 2.6), which may be why; not settled. This matters if you raise the scale.
- Quality and ray tracing make no difference here: nothing in the ground reads Quality, and the no-ray run had the same terrain time.

### 2.3 Smoke, blasts and fog (2-3.5 ms of the card in fights)
- Evidence: `volume light` 1.5-1.8, `volumes` 0.9-1.6, `fog` 0.2 (probeA fight, trench, 4x, Ox).
- Volume light: up to 9 smoke clouds a frame get their 48x64x48 light grid redone (`Effects/LiveVolumes.cs:227` `budget = 9`, line 271; `Render/VolumePass.cs:442-446`). New clouds are lit at once on top of that budget.
- Volumes on high march every pixel (`VolumeDivisor` 1, `Render/FrameRenderer.cs:22`). Normal marches a quarter of them.

### 2.4 Picture ticks on the main thread (4x, and spikes at 1x)
- Evidence at 4x (main thread, mean a frame): gore tick 5.9, crowd tick 5.9, crowd prepare 3.5, rules 2.2. Only one rules tick runs beside the card; the rest of the rules ticks, and every picture tick (gore, crowd, liquid, ground and the rest), run one after another on the main thread (`Play/PlayApp.cs:388-400` `Advance`, `Play/Picture.cs:32`).
- **Gore tick at 1x:** 2.4 ms on average in the first wave with a tick only every third frame. That makes about 7 ms on the frames that get one, enough to push them past 16.7 (`Gore/GorePart.cs:82` `OnTick`: rebuilds an id table of every body each tick, then `Land`, pieces, `Bleed`, `Slide`, every happening). Later fights cost far less (0.4-0.8 ms on average), so it follows the first wave's deaths. Your gore level is 2.
- The smoke test steps at a fixed 1/60 s, so it gives 1.33 ticks a frame at 4x. Real play at 30 fps gives about 2.7, so real 4x is worse than measured.
- **The night and far-view processor numbers in probeA are probably the compiling, not the game.** In probeA every processor part jumped together at once (crowd prepare 0.4 → 8.4, ray crowd 0.1 → 2.5, crowd tick 0.3 → 2.3) with the same body count. With the PC idle, spectate1 and spectate2 show about 3-6.5 ms of main-thread work there (counting their "outside the game" line, where that build put the crowd prepare). But the clean runs also have bad single frames at night (worst 1% of frames: 84 ms in spectate1, 163 ms in spectate2), so the night has real spikes too. Needs a clean rerun (section 4).

### 2.5 Post runs at window size (1.6-1.8 ms of the card)
- Evidence: `post (TAA, DoF, bloom, grade)` 1.5-1.6 at scale 0.5, 1.6-1.8 at scale 0.76, 1.8-1.9 at scale 1.0 (clean spectate2). The render scale barely changes it.
- Code: `Render/PostPass.cs:91-96`: the smoothing pass (TAA) rebuilds the picture at the window's size (2880x1424), and everything after it, including the 64-tap depth blur on high, works there.

### 2.6 Smaller things found in the code
- **With rays on, the shadow cascades are still worked out but never drawn.**
  - `ShadowCascades.FitDetailed` every frame: "frame ready: shadow fit" 0.27-0.57 ms (`FrameRenderer.cs:328`).
  - The crowd checks and lists every body for 5 views, 4 of them the unused cascades (`Crowd/CrowdPass.cs:58` `Views = 1 + CascadeCount`, the loop at line 194, `Finish`).
  - Ground squares seen only by the cascades are kept and loaded (`Ground/GroundTiles.cs:136-137`, fed by `GroundPass.cs:162-163`).
- **Battle hashes:** 31 in 165 s of 4x took 25 ms, about 0.8 ms each, one every 100 ticks (`Play/BattleTape.cs:115` `Stepped`). They run with the rules, mostly on the second thread, so they cost the frame rate very little; one took 10 ms in probeB. Same-war checks are no longer needed (your rule of 5 December).
- **Ray shapes for each bug kind are built the first time that kind is seen**, mid-battle: 5-12 ms each time (`Render/Rt/RtCrowd.cs:286` `BuildDue`). A short hitch each time a new kind first shows up. A `BuildAll()` that builds every kind at once already exists (RtCrowd.cs:280) and is never called.
- **The slowest frames at 4x are 170-264 ms** in probeA, named "rules 90", "card 64", "crowd prepare 44" and "crowd tick 62". The clean runs have them too: up to 634 ms in spectate1, up to 125 ms in spectate2. (The "261 m" in the log is how wide the camera's view was, in metres, not a time in the battle: when in the battle these frames came is not recorded.) Cause unknown (section 4). One known way to get one: the main thread waits for the second thread's rules tick before it starts the next one, so a single 90 ms rules tick holds the frame.
- **Stones are cheap after all.** They grow with resolution twice over (more of them, reaching further: 10k / 36k / 51k at scale 0.5 / 0.76 / 1.0, `Ground/GroundPass.cs:201-203`), but their colour pass is 0.04-0.28 ms. Low priority, against the earlier draft.
- **The ground mesh also gets finer with resolution:** one grid step every 4.5 pixels, more when looking flatter (`GroundPass.cs:164` `StepPixels`). Triangles a frame, all passes and stones included: 1.7M / 2.7M / 5.5M at scale 0.5 / 0.76 / 1.0. Its share of the ground's time isn't measured yet.
- Water plumes: up to 64 plumes looped on every water pixel (ground.frag:211). Only matters when blood runs into rivers; not measured.
- Memory tidying (garbage collection) is fine: 22 ms in total over 2276 frames.

---

## 3. The fixes, in order

The order is chosen so 60 fps at your settings comes as early as possible. Gains are **estimates** from the numbers above, until measured.

**Step 1. Let the processor and the card work at the same time (two frames in flight).** Fixes 2.1. In plain words: while the card draws one picture, the processor already prepares the next.
- Method:
  - `GpuContext` gets two command buffers, two fences and two sets of image semaphores. Submit without waiting. Before writing frame N's buffers, wait on the fence of frame N-2.
  - Every buffer the processor writes each frame needs two copies. To find them, look for every `.Flush(` and mapped write. Known so far:
    - frame constants (`_frame.Update`)
    - crowd bodies, visible list and uniform (`CrowdPass`)
    - ray instances and posed meshes (`Gfx/AccelStructure.cs:382` relies on the wait today)
    - bolt lights (`BoltLights`)
    - volume table, particles, ground patches (`GroundPass._patches`), ground marks, liquid, interface
    - the timer query pools
  - The rules tick that runs "while waiting" moves to after the submit.
- Gain: the frame becomes the **larger** of card and main-thread processor, not the sum.
  - Calm: 16.6 → about 11 ms of work (solid 60).
  - Fights: 22 → about 16-17 ms. Still on the edge, because the card alone is 15.7-17.
  - 4x: the processor side (about 27 ms) becomes the limit; Step 4 is what helps there.
- Cost and risk:
  - The most work of any fix here.
  - One frame more delay between a click and the picture (about 17 ms).
  - A little more card memory: a few MB to tens of MB for the doubled buffers.
  - If one buffer is missed, things flicker or jitter. Run validation on for the crash check.
- Do with it, small and free:
  - With rays on, skip the cascade fit and the 4 cascade views in the crowd and the ground (2.6). Keep one fixed set of cascade numbers for the frame constants: fog (`fog_inject.comp`), sparks and debris (`fx.comp`, `particle.comp`) still read them against the empty shadow map. Gain: about 0.3-0.6 ms of processor time.
  - Drop the every-100-ticks battle hash during play. Keep `Check()` for problem reports only. Gain: tiny; it removes a rare spike.

**Step 2. Make the ground shader cheaper (target: take 1-2.5 ms off the card in fights with 2a-2c, more with 2d).** Fixes 2.2.
- 2a. **Replace the cancelling pairs.** Add `vec3 hazeKeep(vec3 p)`: the `clear` term of `hazed` (1 when there is no haze). Use `x * hazeKeep(p)` in place of `hazed(x,p) - hazed(0,p)` (ground.frag:242, 244; ground_plants.frag:26). Same picture exactly. Gain: small overall (water and crack pixels only), but free.
- 2b. **Work out the bolts' glow in the air once per patch of screen, not in every surface shader.**
  - Option 1: put the bolts into the fog grid that already exists (`fog_inject.comp`, `fog_integrate.comp`). `hazed` then reads one value.
  - Option 2: one small screen pass at quarter size, read back by `hazed`.
  - Gain: estimate 0.5-1.5 ms in fights on the ground, plus some on units and buildings (their `shade` calls `hazed` too).
  - Risk: the glow may look a little softer or blockier. You check the look.
- 2c. **Skip reads whose result is thrown away.**
  - Branch on `footprint` (how much ground one pixel covers) before reading `fine`, `mid`, the far-grass noise and the tussocks. Inside such a branch use reads with the gradients the shader already has (`textureGrad`), not plain `texture`, or the edges of the cut can sparkle.
  - On far squares, use the plain change values (drop the 4-read wander, the 4-read bend and the 4-read "around" when the pixel is more than a few cm wide).
  - Run the puddle mirror search only near the camera.
  - Gain: estimate 0.5-1 ms. Risk: a faint change of look at the distance where the branch cuts in; tune the cut so it's invisible.
- 2d. If still short after Step 3: **shade the far ground at a lower rate** (variable rate shading, `VK_KHR_fragment_shading_rate`, which the RTX 3060 has).
  - Shade 2x2 pixels once where a pixel covers more than a few cm of ground; the smoothing pass evens it out.
  - Gain: estimate 1-2.5 ms. Risk: softer far ground. A new card feature path; cards without it just shade every pixel.
- 2e. Make the ground grid coarser (`StepPixels` 4.5 → 6-8) **only if** measuring shows the mesh is a real share (section 4). It may also be why the ground grows faster at scale 1.0.

**Step 3. Smoke and post (target: about 1.5-2 ms off the card).** Fixes 2.3 and 2.5.
- 3a. Volume light: redo fewer grids a frame (budget 9 → 3 or 4), or the same number at half the grid size (24x32x24).
  - Gain: estimate 0.9-1.3 ms in fights. The budget does not cover new clouds (they are always lit at once), so check the gain in a heavy barrage.
  - Risk: smoke's lighting follows the sun and blasts a few frames later.
- 3b. Post: run the depth blur at half size (it is a blur). The glow (bloom) already works on smaller copies; the smoothing pass stays at window size.
  - Gain: estimate 0.5-0.9 ms.
  - Risk: a slightly softer blur edge on things in focus next to things out of focus.
- 3c. Optional, your call: high marches the smoke at every pixel; normal marches a quarter. Using the quarter on high too would save about 0.4-0.8 ms in fights. That is a quality choice, so it's yours.

After Steps 1-3 the card in fights should be about 11-14.5 ms against the 16.7 budget: 60 at your settings, but at the top of that range with little room, in which case 2d is needed. **Estimate; measure after each step.**

**Step 4. 4x speed and spikes.** Fixes 2.4 and 2.6.
- 4a. Step all of a frame's rules ticks on the second thread beside the card, not only one (saves the 2.2 ms the main thread spends on rules at 4x, more in real play). Give the picture's gore, crowd and liquid ticks one batch per frame, not one per tick (most of the 12 ms they take at 4x).
- 4b. Gore tick: keep the body id table between ticks and update it only for bodies that came or went. Time the rest first (section 4) before changing it.
- 4c. Build the ray shapes for every bug kind while the battle loads, not when first seen: call the existing `RtCrowd.BuildAll()`. Cost: loading takes longer; the 12 kinds this battle used took 35 MB of card memory, and it would all be taken up front.
- Gain: 4x stops costing frames until the rules themselves need more than a frame's time; hitches of 5-12 ms from new kinds gone.

**Not recommended:** turning vsync off or a "late frames tear" vsync as a fix. It hides the cliff from 60 to 30 but doesn't make anything faster. Worth having only after the steps above, and it would be the vsync's normal behaviour, not a new switch.

---

## 4. What's still unmeasured, and the runs that would measure it

You run these; agents don't run the game. Each one is a single run under 15 minutes, hard cut at 20.

1. **Clean numbers.** Rerun probeA exactly, with nothing else running on the PC (no builders). It settles whether the night and far-view 8-9 ms crowd spikes are real, and gives clean card numbers too.
   ```
   cd E:/Dirtside-data/wt/perf-probe
   python tools/run.py --gpu --max 20 -- src/Dirtside/bin/Release/net10.0/Dirtside.exe --play-smoke E:/Dirtside-data/perf/probeA2 --script E:/Dirtside-data/perf/spectate_owner.txt --quality high --scale 0.76 > E:/Dirtside-data/perf/probeA2.log 2>&1
   ```
2. **Which part of the ground shader costs what.**
   - One Nsight Graphics capture of a fight frame (a free tool from NVIDIA that times every step on the card; by you), or a measuring build with built-in shader variants (measuring only, never a player setting).
   - The variants: no bolt glow in the haze; no dug-ground branch; no lights; grid at 8 pixels.
   - Each answers how much its fix in Step 2 can gain, and whether the ground's mesh (2e) matters.
3. **Gore tick split.** Timers inside `GorePart.OnTick` (the id table, `Land`, pieces, `Bleed`, `Slide`, happenings), in the same probe run.
4. **The slow frames at 4x.** In the same run, log the battle time of each slow frame (the probe only logs the view width), how many deaths, hits and happenings came in it, the longest single rules tick, and whether a building, a wreck or a new kind first appeared then.
5. **Real 4x.** The smoke steps at a fixed 1/60 s. One short run with the real clock, or the ticks-per-frame line from a normal game at 4x, shows the true cost.
6. **Your real window and screen.** What size is the game window (your settings say windowed, not full screen), and is the screen 60 Hz? The probes assumed a 2880x1620 window and a 60 Hz screen. Post (2.5) and the ground scale with this. This may also explain why you see 30 where the run saw 45.
7. **After each step in section 3**, rerun run 1 and compare the card and processor lines. It confirms each estimate before the next step.

Clean-up for whoever finishes the measuring: the probe worktree `E:/Dirtside-data/wt/perf-probe` holds a 1.6 GB copy of `assets/volumes`. Remove the worktree when the measuring is done (command in `PLAN.md`). Keep branch `perf/probe` if its timers go into the fixes build.

## 5. Done in v0.3.3 (track v033-perf)

Built, not measured (agents may not run the game for v0.3.3). The owner's one measuring run is in `docs/reports/v033-perf.md`.

- **3a, smoke light.** At most `planet.json look.frames.relight` (4) light grids redone a frame; new clouds first, biggest first, `relightNew` (2) of them on top. A new cloud left without light waits a frame unseen.
- **3b, depth blur.** Gathered at half size (depth: the farthest of each 2x2); a full-size step keeps every in-focus pixel exactly as before and mixes the blur in where it is wider.
- **2d, far ground.** On a card with `VK_KHR_fragment_shading_rate`, the land is shaded once per 2x2 pixels where a pixel covers at least `look.frames.groundCoarse` (0.2) m of ground. Only the land; the card decides, not the player. `--pretend norate` takes the old way.
- **4a, 2x and 4x.** The frame's ticks are stepped together beside the card and shown to the picture, sound and parts once (as fast time). Each picture tick knows how many ticks it covers, so clips, falls, blood, dust and wheel springs keep pace.
- **4b, gore.** The body table is kept between ticks instead of cleared each tick; stains of ticks shown together are laid on time; the gore's tick is split into parts on its line.
- **4c, ray meshes.** Every kind a body is drawn as gets its ray meshes while the battle loads, not mid-battle.
- **The ragdolls' physics** (found in v0.3.3 research) runs on its own thread beside the card; the crowd's line says how long it took and how long the frame waited.
- **Rules scans** (found in v0.3.3 research): Biters sent for found mines, labourers sent to carry, and close-sight stamps now look at far less, with the same answers.
- **Not done:** 3c (it changes how "high" looks), 2e (waits for the measuring run).
