# v0.3.8 speed back: ground track

Branch `upstairs/v038-speedback-ground`, worktree `E:/Dirtside-data/wt/ground`.
Study: `E:/Dirtside-data/v038-prep/speed-back-study.json` (areas ground and meshes).

## Status
Built, Release build clean, all 231 shaders compile fresh on the processor (one broken on purpose first: caught). Not run on the card (the lead measures).

## Built
- **P1** near ground only where it can show. Three near shaders now: relief alone (`ground_relief.frag`), traced mirror alone (`ground_water.frag`), both (`ground_near.frag`). Land sorts its squares in one walk. A square counts as "may hold water" only if its own land can (kinds as before), or it has a change page and is steep (slope over 0.12 anywhere) or was dug deeper than 0.25 m under it or within a metre. Steep untouched squares take the mirror only inside the relief's reach, as on main. Footprints on flat ground no longer count. Flags are set after the frame's copies. Sceptic's corrections in.
- **P2** the water's sky and mirror, the moon on it, the cracks' glow, the far wall's light and the unseen fade's weights are worked out before `shade()`; only their sum and two numbers cross it. Full move in every build.
- **P4** smoke-column loop skipped at or above the columns' height (its mix was by 0).
- **P5** (sceptic's form) no `textureSize` on every pixel (grid sizes and the noise size passed in; the game stops at load if `noise.png` is not 512 wide); no plain mask read where the smooth read has the whole say.
- **P8 stones**: far stones under `look.frames.stoneHull` (3) pixels wide are an 8-triangle hull of six of their twelve corners. Between 3 and 4.5 px the full lump folds into that hull (each dropped corner slides onto a neighbour; the whole grows 1.339 so it covers as many pixels on average), so at the switch the two are the same shape: no pop. Decided per stone, not per cell (a cell's largest stone is never under 3 px).

## Left out
- P3, P6: refuted by the sceptic.
- P5 (d): no gain (compiler already folds it).
- P8 gore pieces: track bodies.

## Outside my files
`FrameRenderer.cs` (one line: pass the number), `PlanetLook.cs` (FramesLook.StoneHull), `planet.json` and `settings.json` (stoneHull). No View.cs change.

## Small picture notes
- P1 (c), fixed after the sceptic's second look: my first version made every steep untouched square a water square out to 120 m. That changed the picture (hillside puddles gained the mirror past the relief's reach) and cost speed on hills (most hillside squares ran the heavier mirror shader). Now slope is its own flag (BaseSteep): it counts only inside the relief's reach or on changed ground, exactly where main drew the mirror. Main's picture is back, including main's hillside-puddle seam at the relief's edge (the owner's look call, with the question below).
- P2: three adds summed before shade(): rounding only.

## Question for the owner
On steep bare slopes the crater-water term goes to 0 instead of strongly negative, so the noise alone can make small puddles on hillsides. Is that wanted? If not, it is a look change (hole -1 where the ground is not flat), not a speed one; not changed here.
