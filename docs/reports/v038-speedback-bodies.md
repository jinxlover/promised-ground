# v0.3.8 speed back: bodies track

Branch `upstairs/v038-speedback-bodies`. Ideas from `E:/Dirtside-data/v038-prep/speed-back-study.json`. Checks: Release build, every shader compiled fresh (a broken one was caught).

## Built
- **meshes P4, in-between body level.** Bugs and men get a fourth detail level between the middle and the far one (triangles: their geometric mean, `look.frames.crowdBetween` 0.5). A body just too big for the far level no longer draws the middle level's 3-6 times the triangles. Made from the middle level by the same box-merging, but it keeps texture seams, hard edges and stump caps apart (CrowdLod.Coarser `seams`), so it is fit to be seen up to its largest size, about 40-90 pixels. It switches where today's detail rule says (0.3 triangles a square pixel), blends two frames like the middle level, and the ray-traced shadows use the level the camera drew. Load: about 0.15 s of processor time for all bodies, once (kinds are kept between battles).
- **meshes P8, gore part.** A gore piece's far level (pieces up to 20 pixels in radius) draws each repeated triangle once: about a tenth fewer, identical picture.
- **air F.** The smoke march reads its light grid at offsets from one hash per pixel and frame plus a cheap sequence per step, instead of a full hash every step.
- **air G.** The smoke's light grid skips every read before a sun ray reaches any smoke and after it leaves (those reads are exactly 0). Same steps, same sums, bit for bit. Needs each frame's "anything at all" box (VolumeAsset.Occupied).

## Left out
- P4's upper in-between level: needs a Blender decimation, as the sceptic said.
- P8's coarser gore level 3: at 3 pixels radius it changed a piece's outline by 2 px² on average (up to 14) at the switch: a visible pop.
- G as written (mip 5): the smoke files only have mips 0-3. Replaced by the exact box test above.

## Files outside the brief
VolumeAsset.cs (the box), CrowdPart.cs (one line), PlanetLook.cs + planet.json + settings.json (the number). `volumeLightScattered` in lighting.glsl is now unused (that file is another track's).
