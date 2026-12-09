# v02-ground: the ground shader made cheaper (v0.2, Step 2: 2a, 2b, 2c)

Status: done, builds. Not run (the lead measures after the join). Every shader compiled offline in both variants (ray and plain): 217 of 217 (again after the review fixes; a planted typo was caught).

## What changed
- **2a, cancelling haze pairs.** New `hazeKeep(p)` in `lighting.glsl`: what of a colour still shows through the haze. `hazed(x) - hazed(0)` became `x * hazeKeep(p)` in `ground.frag` (puddle mirror, crack glow), `ground_plants.frag` (plant glow) and `ground_grass.vert` (sky share). Same picture.
- **2b, bolts' glow in the air worked out once.** New pass `Render/AirGlow.cs` + `shaders/air_glow.comp`, first thing in the frame. It fills a grid over the picture (256 x 144 cells, 48 slices, 2 m to 3000 m) along each cell's middle ray, the same sum the per-pixel loop made. Each slice keeps the glow up to its near side, what it adds, and where along the ray that rises and how sharply, so a pixel inside a slice gets the rise where the bolt is (exact for one bolt in a slice). Volume is 256 x 144 x 96 RGBA16F (two texels a slice), about 28 MB. `hazed()` now reads that (4 taps, the fog's smooth filter) (8 taps) instead of looping up to 16 bolts in every lit pixel of ground, men, bugs and buildings. Cap (`airMost`), width (`airWidth`/`nightAirWidth`), `soft` unchanged. A point off screen (a ray's hit) still uses the loop.
  - Not inside `fog_inject`/`fog_integrate` themselves: the fog grid runs after the scene is drawn and only when there are smoke puffs; the glow is needed before.
  - Set 0 gains one binding: 11 on a card with rays, 7 without (`FrameLighting.AirGlowBinding`).
- **2c, reads skipped where thrown away** (`ground.frag`): `mid` and `fine` noise only where not faded to 0.5; far-grass noise a/b/c the same, now with gradients inside the branch; the soil's wander not in trench floors, and faded out where a pixel is 0.8 to 1.6 m wide (skipped beyond); tussock reads not where the land map takes over (5 m a pixel). All the same picture. The puddle rim-mirror search now fades out between 0.35 and 0.7 m a pixel (see below).
- **Not done:** 2d (shading rate): wait for the measuring after Steps 2 and 3. 2e (coarser mesh): nothing shows the mesh is a real share; unmeasured. The changed-square bend and "around" reads are kept: they shape craters and puddles at every distance, so cutting them would show.

## Review fixes
- Fixed: glow bled over men in front of a bolt and faded just behind it (straight line across a 12% slice). Now the slice's rise is put back at the bolt.
- Fixed (likely issue): far bolts' cores softened and could pulse. Cells across doubled (7.5 pixels a cell at 1080p).
- Done: the changed ground's 4-read wander is skipped by pixel size too.
- Not changed: one grid makes frame N+1's air glow wait for frame N's shading. Today every frame waits for the card anyway, so nothing is lost now. When Step 1 keeps two frames in flight, the grid must get a copy per frame with the bolt buffer and frame constants.

## Visible changes to check
- Bolt glow in the air: two bolts in one cell and slice (along the ray) rise at their mean depth, not each at its own. Far cores may still be slightly softer past about 400 m.
- Far crater puddles (pixel wider than about 0.5 m) lose the faint darkening from their mirrored rim.
- Changed ground's edges past about 1 m a pixel lose their wander (straighter, at the soil map's own grain).

## Files
`src/Dirtside/shaders/lighting.glsl`, `air_glow.comp` (new), `ground.frag`, `ground_plants.frag`, `ground_grass.vert`; `src/Dirtside/Render/AirGlow.cs` (new), `FrameLighting.cs`, `FrameRenderer.cs`. View.cs not touched. No new data numbers.
