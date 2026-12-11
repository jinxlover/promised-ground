# v0.3.8 ground (issue #9)

Branch `upstairs/v038-ground`, worktree `E:/Dirtside-data/wt/v038-ground`. Plan `E:/Dirtside-data/v038-prep/plan-v038-ground.md`.
**Based on the contract branch** (`upstairs/v038-contract`, PR #12), because the contract was not yet merged into main when this started. Once PR #12
merges, this branch goes onto main as it is (it has the contract's commits underneath).

## State
All three items built. Release build: 0 errors. Every shader compiled fresh in both variants without the card (223: the contract's 221 plus
`ground_near.frag` twice); broken on purpose once inside the near-only code, and only `ground_near.frag` failed, so the far shader really has none of it.
No game run (the lead's crash check, captures and benches come at the join). Checked, then pushed: **PR #13** (review not awaited; the merger merges in order, after #12).

## After the checker
- **Fixed: far off was calm only in the middle distance.** The far land map (`Ground/LandMap.cs`, made once at the start) kept the full living/dead
  gap, so where the near ground hands over to it (0.9-5 m a pixel: d12, the top of tilted 300 m views) the harsh contrast came back. The map now takes
  the same `farCalm` share away (life mixed toward half), so the hand-over is seamless and far off stays calm. The number is read once per game, as
  the map is made, so no rebuild is needed. Release build 0 errors.
- **For the lead, at the merge (not a defect of this branch): the shore track built its own close-up pipeline** (`ground_mirror.frag`, its own
  split in `GroundPass.Land` and its own `ShaderLoader` edit) on the same lines. Whichever merges second conflicts, and if both stayed a near square
  would get the relief or the mirror, never both. Suggested: shore adds `#define NEAR_MIRROR` (inside `#ifdef RT`) to `ground_near.frag`, keeps one
  split and one loader edit, and the near reach becomes the larger of `nearDepth` and the mirror's reach, each feature fading inside its own.

## G13: ground blotches
- **Which mask made e12's stairs: not confirmed by eye** (the plan's test copy needs the game run, which agents don't do). Both suspects are fixed:
  the land's kinds (`kind`, which also decides living or dead: the 3-5x lilac/ash edge) and the change layer's soil. From half a metre a pixel they are
  read through a smooth B-spline (four linear reads, as the fog grid is), and the wander that hid the grid no longer stops at 1.6 m: one broader read
  takes over from 0.8 m. The cuts read from them (living/dead, roads and ruts, the shore, and `over()` for mat/earth, mud and tephra) are kept at least
  1.5 pixels wide, measured per pixel at either shading rate.
- **Far colours (the owner's Q2, "calmer far off"):** `farGrassDark/Light` could not do it: the lilac/ash gap is a ratio applied on top of them.
  So a new number, `look.soil.farCalm` 0.5: from about 4 cm a pixel that share of the living/dead gap goes, toward the mix of the two (no new tint).
  Up close the full contrast stays. No colour in planet.json changed.

## G17: wet ground shines in its pits
- Soaked soil darkens the way porous soil does: pale, rough ash most (to about 0.34x), dark slick mud least (about 0.72x), a little richer in colour;
  `wetDark` 1 scales it. (The plan's `albedo^(1+wet)` would darken dark soil most, the wrong way round, so this follows its intent instead.)
- Roughness falls to `wetGloss` 0.2 only where a film of water lies: none while merely damp, then the slot's low parts first. Same rule for the ring
  round standing water (was held at 0.60) and blood-soaked soil. The film is never glossier than the pixel can hold (rises from about 3 cm a pixel),
  so far ground cannot sparkle even before the light track's G10. No `lighting.glsl` edit. Trenches use the same `wetten()`.

## G23: ground with real depth close up
- `shaders/ground_near.frag` = `#define NEAR_DEPTH` + `ground.frag`; the far pipeline compiles without it. Another close-up define (the shore's mirror,
  G19b) joins by adding its line there; the lead names it. `Gfx/ShaderLoader.cs`: an included whole shader drops its own `#version` line (one line).
- `GroundPass`: `_colourNear` (and a rate-image twin), used for the squares within `nearDepth` of the eye while `frame.hero.x > 0` (never on Low).
  The reach reaches the shader as `pc.misc.w` (nothing read it before).
- The march: clods with mud or tephra over them, 6 steps Normal / 9 High, up to 12 at a grazing look, jittered start, one secant refine; 4 steps
  toward the sun for each lump's own shadow, into `lightingSunOcclusion` (the light track multiplies it in) and a third of it into the occlusion. All
  reads at the pixel's own gradients. Fades out by 1.5-4 cm a pixel, by 0.55-0.8 of the reach, under the living mat and on steep faces; not on water.
- **It shows only in views under about 20 m and in first person** (the eye stands about 1.8x the view width back). d05 at 25 m will not show it.

## New numbers (planet.json `look.soil`, settings "Ground up close")
parallax 1, nearDepth 40, wetGloss 0.2, wetDark 1, farCalm 0.5. Slots: `lookSoil` = (parallax, wetGloss, wetDark, farCalm).

## For the lead to capture and measure
- e12 and d12 at night (200% edge crops), a day shot at 300 m; H2 crater water at 15 m day and dusk, H4 blood pools 12 m, a 2 s pan (dark glossy
  rings, no sparkle); d07 at 12 m, H2 at 8 m at dusk, H6 first person looking down.
- Ground pass ms at 12, 30, 80 and 300 m views: past 40 m it must equal the base (the near pipeline is off there); the far reads add a little from
  half a metre a pixel (B-spline: 8 more reads there).

## Files
`shaders/ground.frag` (ground section and helpers above `main`), `ground_near.frag` (new), `ground_surface.glsl`, `ground_common.glsl` (`livingSum`,
the push comment), `Ground/GroundPass.cs`, `Gfx/ShaderLoader.cs` (one line), `Render/LookSlots.Soil.cs`, `PlanetLook.Soil.cs`, planet.json "soil",
settings "Ground up close", `docs/ART.md` (one line).
