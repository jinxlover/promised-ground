# Render speed: smoke and anti-aliasing (track/render-perf)

The owner, 8 December 2026: "do steps 1-7" of `E:/Dirtside-data/research/aa-and-smoke.md`.
Worktree `E:/Dirtside-data/wt/render-perf`, branch `track/render-perf` from `main-dirtside` (d70506e). Renderer only; the rules are untouched
(`View.cs` not changed).

## What was done
1. **Smoke keeps its own history.** On normal and low the march fills one pixel of each 2x2 block a frame (a quarter of the rays); the rest
   come from last frame's smoke, followed by depth and held inside what the new rays round it show (`volume_composite.comp`,
   `VolumePass.cs`). The old switch to half resolution when smoke filled the screen is gone (no more jump). High marches every pixel and
   still averages over frames.
2. **Cheaper march.** (Longer steps through thin smoke were tried and taken out: in the comparison stills they smeared and blotched the clouds.) The march stops at 2% showing through (was 1.2%); far smoke reads
   density from coarser mips; the spray read is skipped for bursts and fires; the fine noise is read once; laser light in smoke is
   read again only every 60 cm (`volume.comp`).
3. **Particles tell TAA how they move.** Solid lumps, grains and earth ribbons are made again for the last frame's moment (`fx.comp`)
   and TAA follows them by their own motion; glowing streaks, flashes and puffs mark how little to trust the history
   (`SceneTargets.Particles`, written by `fx.frag`). Needs the card feature fragmentStoresAndAtomics (every desktop card has it).
4. **TAA tweaks, better sharpen.** A pan takes more of the new frame and a tighter colour box; the unsharp mask is replaced by
   contrast-adaptive sharpening (our own code), stronger when upscaling (`taa.comp`, `grade.frag`).
5. **Render smaller, rebuild full size.** TAA now writes the picture at the window's size from the smaller render (`taa.comp`); depth of
   field, the laser bolts, bloom and the grade run at the window's size. The Sharpness slider is the render share; a new PC starts on
   normal at 0.77 (`Fit.cs`). The bench takes `--scale`.
6. **SSAO at half size**, rebuilt at full size by depth (`ssao.comp`).
7. **Fog grid for far and old smoke** (`Render/FogGrid.cs`, `fog_*.comp`): 128x72x64 cells over the picture, up to 256 puffs, lit by the
   sun through the shadow cascades (shafts behind walls and wrecks), sky, fires and bolts. A marched cloud hands its smoke over as it
   fades or loses its slot; a blast no slot was worth (all 32 busy, or too small on screen) hangs there too.

## Not done / limits
- Grass still writes no motion (sway can shimmer a little under TAA).
- Textures get no sharper mip choice when upscaling (a later tweak).
- Particles in front of the fog are fine; particles behind thick fog are not dimmed by it.
- Smoke pooling in trenches (research item 8) was not in steps 1-7.

## Checks (crash checks only)
- The game builds in Release; every shader compiles (`RenderPerfTests`, broken once on purpose to prove it catches a bad shader).
- Full Dirtside.Tests suite: 781 of 805 passed first time. One failure was ours (a test that pins the frame block's shape; updated for the
  two new values). The other 23 fail identically on untouched v0.1.2 (checked in a throwaway copy of d70506e): missing sound and model
  files in a fresh worktree, the pile ruin, old panel and text checks. Not ours; left as they were.
- An independent review of the whole diff found one crash (a comment swallowed two lines in FxBolts: effects would not have started)
  and two small slips (SSAO upsample offset, a TAA weight over 1). All three fixed.
- Nothing was run on the graphics card. The owner runs the game and the bench.

## Files where the picture meets the rules
None changed. `FrameConstants` gained two vec4 at the end (`OutputSize`, `Fog`), mirrored in `lighting.glsl`.

## Asked of the owner
Run the game and play a heavy barrage. Bench, once at full size and once rebuilt from 0.77:
`Dirtside --live gate --bugs 3400 --men 200 --from 14 --focus -62,0,150,0,42 --bench`
`Dirtside --live gate --bugs 3400 --men 200 --from 14 --focus -62,0,150,0,42 --bench --scale 0.77`

## Comparison run (8 December 2026, the owner asked for it)
Same scene (`--live gate --bugs 3400 --men 200 --from 14 --focus -62,0,150,0,42`), RTX 3060, 1920x1080 normal, headless through run.py --gpu.
- v0.1.2 play copy: card 18.88 ms (volumes 2.59, ssao 0.79).
- New at scale 1: card 18.47 ms (volumes 2.65, ssao 0.25, fog 0.15). At 0.77: 13.35 ms.
- Whole-frame fps swings run to run here: the processor (gore, crowd ticks) sets it, not the card.
- Stills (`E:/Dirtside-data/render-perf-shots`): the first new build's smoke was blotchy and grainy. Bisected to the longer steps through thin
  smoke; removed. The final stills match v0.1.2's smoke; 0.77 is slightly softer, the bugs stay crisp.
Merged as v0.1.3.
