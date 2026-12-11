# v0.3.8 air (PR 3, issue #8)

Branch `upstairs/v038-air`, worktree `E:/Dirtside-data/wt/v038-air`, built on the contract branch (PR #12, not merged yet when this started).
Plan `E:/Dirtside-data/v038-prep/plan-v038-air.md`. Items G14 (e07), G07, G24.

## What it does
- **G14, smoke light in squares.** Each cloud's light grid (its own shadow, and its shadow on the ground and buildings) was 48x64x48 cells whatever
  the box's shape, read with the plain linear filter. Cells were a third to half a metre, twice as wide as tall on flat clouds, and from about 2 px
  on screen each showed as a square. Now: (1) cells near-cubic, sized by the box (the same 147,456 cells at most, so a grid costs what it did;
  room per grid 64x64x64, atlas 36 MB -> 64 MB); (2) the shadow on surfaces is read through a smooth cubic filter (8 taps) wherever a cell is 2 px
  or more on screen, one tap below that; (3) the march reads the grid at a different point within a cell every step and frame, so its history and
  TAA see it smooth. **Not confirmed on e07 (no game run).** See "For the lead".
- **G07, half grids.** A cloud narrower than `look.air.smallVolume` (8 m) or farther than `farVolume` (60 m) from the focus gets its grid made with
  an eighth of the cells (and a matching coarser read of the cloud). Kept grids keep the cells they were made with.
- **G24, shafts.** Close up, the fog grid holds a thin dust over the ground (`dust` 0.0015 a metre, thinning over `dustHeight` 6 m up, only between
  `dustNear` 0.5x and `dustFar` 2x the camera-to-focus distance, soft ends, drifting with the wind), lit by the traced sun through the shadows. It is
  times the close-up share, so past an 80 m view there is none and the fog grid stays off when there are no smoke puffs, as before.
  `fogEvery` 2: a fog cell traces its sun ray every other frame (a chessboard that swaps), between it reads its share of sun back from its kept light.
  Shafts across the view are sharp (cells 0.1-0.3 m), shafts along it soft (cells 2.4-8 m deep).

## Numbers (planet.json look.air, settings "Air")
dust 0.0015, dustHeight 6, dustNear 0.5, dustFar 2, fogEvery 2, smallVolume 8, farVolume 60. The dust takes the pale dust colour (look colour dustPale).
Volume light ms: not measured (no runs); the lead measures.

## Outside the plan's file list (say so)
- `FrameLighting.cs` LightX/Y/Z 48/64/48 -> 64/64/64 and `lighting.glsl` LIGHT_X/Y/Z (the grid's room; the plan allowed it with a line here).
- `lighting.glsl` volume-light helpers beside `volumeLightCoord` (not only lines 315-335). `volume.comp`: one line (the march's grid read).
  `volume_light.comp`: the grid in use from the push constant.
- The cells in use travel in the spare row of `frame.volumeToUnit[i]` (m[0].w, m[1].w, m[2].w); the frame block's layout is unchanged.
- `RayGovernor.cs:11` still says no shader reads FogEvery; now one does (left alone: the speed track may edit that file).
- `fogEvery` is read when the renderer starts (RayScene's budget), from the game's own planet.json.

## Checks
- Release build: 0 errors, 22 warnings (all older).
- Every shader compiled fresh, both variants, without the card (221), by a one-off harness in the scratch folder; broken once on purpose, caught.
- No game run, no tests (the lead's crash check comes at the join).

## For the lead
- e07 squares: the smoke there is the Hive's chimney puffs (`place_smoke.*`, PlaceSmokePass; no marched cloud or fog puff), and the squares lie
  along the screen's axes. A cloud's light grid turns with the cloud (random yaw), so the grid fixed here is a real flaw close up but probably
  not e07's. v0.3.7 F51 (gradient noise in the puffs) went in at 11:07 and the before shots were taken at 14:15. If e07 still shows squares,
  the next suspects, all screen-aligned and in other tracks' files: depth of field's half-size gather and merge (`dof*.comp`, the smoke takes
  the depth of the ground behind it), TAA (`taa.comp`: the chimney puffs leave no particle note), the puffs' noise lattice. Capture e07 and
  e13 crops at the same hour.
- Measure: volume light ms at d09's spot and in an 8-blast view (before/after); fog ms at 12, 40, 80 m and a calm 150 m view (must be 0 / unchanged);
  d05 or d09 at dusk with smoke, H1 (ship, dawn, 40 m) for the shafts.

## State
Done and committed locally (4 commits on the contract branch's tip 9a0f6f74, since PR #12 was still open). Not pushed, no PR yet (a checker reads it
first). Once #12 is merged: rebase onto origin/main (nothing pushed, so no force-push), build, push, open the PR for issue #8.
