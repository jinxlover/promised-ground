# v0.3.11, lane card: what the graphics card waits for and draws

Worktree `E:/Dirtside-data/wt/v0311-card`, branch `upstairs/v0311-card`. The game was never run. All 243 shaders compile fresh. "Measured" below means on the processor
with the game's own smoke files (`E:/Dirtside-data/v0311-prep/card/check`, throwaway); **no card time was measured.** The lead's run decides.

## What was wrong
- **The smoke march on high.** High marches every pixel, normal a quarter. v0.3.8's own bench on normal (1920 x 1080, 30 m view, 17 clouds) has volumes at 7.0 ms,
  3.3 at 150 m, 1.4 at 300 m. Four times the rays on high is some 25 ms close up: that is the owner's "the card 36 ms" while 32 clouds burn. The v0.3.10 proof
  ran normal at 300 m, so it never showed. Most of the march was steps of 11 cm through the clear air next to smoke, and noise read for smoke that was then carved away.
- **The whole picture waited for the window's image.** The card waits at the start of the commands, so it stood idle until the screen gave an image back.
- **A model first seen in a war** (a new building, a new craft) stopped the processor until the card had finished everything, once per buffer (the ten or so
  "Waited for the card ... SubmitAndWait" lines), and took 32 MB of card memory for one small ray mesh.

## What changed
| What | Same picture? | Proof |
|---|---|---|
| March: blocks of 4 voxels say where a file holds nothing, the ray walks past them in whole steps (`Render/VolumeBlocks.cs`, binding 29, about 43 MB) | same smoke, other sample places; see-through differs by 0.0004 at most on average | measured: smoke reads a ray at 30 m: blaze 54 to 17, burst 22 to 11 (3 s) and 30 to 18 (6 s), white 12 to 5. 800,000 random reads a frame, none above its block's number |
| March: no noise where nothing can be left; fire colour only where fire reaches; sun phase once a ray; spans clipped to the round outline | identical (outline clip: 0.0001) | measured |
| Composite and march skip 16 x 16 squares no cloud can be seen in | identical | read |
| Light grids: same noise skips | identical | read |
| Smoke's shadow on everything lit: the noise only where a cloud can be in the way | identical | measured: 53% of the points asked need no noise, 0 shadows lost of 186,087 |
| Bolts' air glow passes over bolts more than 3.4 glow widths off a ray | under 1/100,000 of a bolt's glow | read |
| Puffs read no billows past their edge | identical | read |
| Only the commands that show the picture wait for the window's image (`GpuContext.SubmitFrame`, `show`) | identical | read |
| New models' buffers and ray meshes go with the next frame (`GpuContext.Soon`); freed buffers wait their turn; scratch no larger than needed | identical | read |
| The log names who waited, not "SubmitAndWait" | - | read |

## Look at in the lead's run
- `card ms` at **quality high, scale 0.76, full screen, view 30 and 150 m** in the first five minutes: `volumes`, `volume light`, `air glow`. Not normal at 300 m.
- Validation on once: the third batch of a frame, binding 29, and a building of a new kind finished in a war (`Soon`).
- Load: the blocks cost about 0.1 s a smoke file on the processor (measured).

## Open
- **High marches four times normal's rays.** If close smoke is still over 16.7 ms, filling half the pixels a frame on high (the history that normal uses is there) would
  about halve it. That changes what "high" is: the owner's call, not done.
- Bolts, blur and smoothing run at the window's size (about 1 ms); left.
- Ground lane: `ground*.frag` gets the cheaper smoke shadow through `lighting.glsl`; nothing to change there.
- `Descriptors.WriteBuffer` still waits when a buffer grows (once in the owner's 20 minutes, tick 2200).

## For DEV_NOTES
- The card's time must be looked at on **high and close up**; normal at 300 m hides the smoke, which is most of it there.
- "The card" in a slow-frame line is how long the processor waited, not how long the card drew: it also holds waiting for the screen.
- Anything that fills a new buffer or ray mesh in play goes through `GpuContext.Soon`, never `SubmitAndWait`. Free what it fills after `FinishSoon`.
- Change what the march draws (`volumeShapeDensity`, the mips or the noise sum in `sampleVolume`) and `clearAhead` and `detailMost` in `volume.comp` must follow, or
  smoke goes missing in blocks. The shaping may only take away: never more at less noise, further out or higher up.
- The build stops if `volume.comp` loses the line `vec3 fire = fireColour * fireLit` (the owner's guard in `Dirtside.csproj`).
