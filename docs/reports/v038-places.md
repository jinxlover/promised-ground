# v0.3.8 places track (issue #10): building surfaces

Plan: `E:/Dirtside-data/v038-prep/plan-v038-places.md`. Items G12, G22, G25 (velvet), G26. Branch `upstairs/v038-places`, worktree
`E:/Dirtside-data/wt/v038-places`. PR #17. Main (contract, speed, light, air, ground) merged in without conflicts; the light track now reads
`lightingFuzz` and `lightingSunOcclusion`, so turf velvet and the depth self-shadow show.

## Done
- **G12 texture round** (`tools/blender/humans/make_materials.py`). Ship plate: each plate its own gloss (roughness .40-.62), a 1-2 degree dish
  and a slight lean (in the normal only), a 1.5 cm lap step at each plate's lower edge, weld beads on some upright seams, chips kept to edges,
  rivets, laps and handled places (mid-plate share 5.6% -> 0.9%), grime held in the seams by a millimetre cavity shade, dark oily gloss weeping
  under some rivets. Turf: cushions of 6-15 cm, 2-3 cm proud, merged into one mat, each its own shade, pores and fibres. Paste (**owner's Q1:
  smoother bands**): nine courses 12-30 cm, each swelling and thinning, some pinching out, rounded and hand-smoothed, joints damp only in places.
  Turf and paste kept at v0.3.7's mean colour; plate is 8% darker on average, so `PlacePass.LayerTone` gives plate its own bounce tone.
- **Whole-plate shifts between buildings** (`place.vert`): by the building's seed, whole plates on plate, whole boards up concrete, any texel on
  turf and paste. Other layers untouched (their seams follow the models).
- **Turf against its 4 m grid** (`place.frag`): turf read a second time, turned and moved, blended by a slow world noise; grown works' normal
  strength and gloss vary in world space too.
- **G22 relief**: every layer's height `NN_name.h.png` (photo layers from their normals, broad swell removed) with its depth in `layers.json`;
  loaded as an R8 array (**set 1 binding 3**). `place.frag` marches below `placeNear` 1.5 cm a pixel (8 steps Normal, 12 High, x hero share,
  jittered, one refine), one offset step to 3 cm, nothing beyond or on Low; 4-step sun self-shadow into `lightingSunOcclusion`. Skips insides,
  glass, fire. Colour and detail are read once (plainly, or where the ray landed).
- **G25**: turf sets `lightingFuzz = look.walls.turfFuzz` (0 elsewhere, every path) and lets light through (0.35).
- **G26 detail**: `tools/textures/make_detail.py` makes 8 kinds at 512 (paint, cast, felt, scratch, soil, grain, pores, grit) and `detail.json`;
  `layers.json` names each layer's kind and strength. Array at **binding 4**, a per-layer table (depth, tile, kind, strength) as a uniform at
  **binding 5** (`LayerTextures.Table`). Blended below `detailNear` 1 cm, full at half, x hero share.
- Numbers: `look.walls` placeDepth 1, placeNear 0.015, detailNear 0.01, turfFuzz 0.5, each with a "Building surfaces" settings line.
- `tools/release_needs.d/v038-places.txt`: the 25 heights, 8 detail pictures and detail.json (fold into the list).
- VRAM added: heights about 35 MB, detail about 11 MB, table 640 bytes.

## Checker's fixes
- Turf relief and self-shadow now march the same blend of the two copies the colour and normal show (`placeBelow`, each copy read only where
  it shows), so up close the cushions no longer slide or shadow beside themselves.
- Wide view (hero 0): turf reads only the second colour (+1 read, as planned); its normal and cavity ease in with the zoom (no pop). The grown
  works' gloss and relief strength use the existing `big` noise (as planned), so no extra noise on bug works. Wide view cost against v0.3.6:
  +1 colour read and 1 noise on turf pixels only, nothing elsewhere.
- No double reads up close: colour and detail are read once per pixel.

## Answers
- e08's pale wedges: **not the texture.** Paste faces on the Warrens whose UVs collapse to one row (v = -3.3 on all three corners), so one row is
  smeared across them. warren_mid: 49 faces, about 1 m2 (rings at 3, 8, 10, 12 m); warren_tall: 98 faces, 2.75 m2. The rings of radius about
  7 m (10 m up on mid; 10, 14, 18 m on tall) are the drum caps' rims: the wedges in e08. A fix in the bug works' builder, not this track's files.
  Found with `E:/Dirtside-data/v038-prep/scratch/places/wedges.py`.
- Owner's sheet: `E:/Dirtside-data/v038-prep/scratch/places/sheet-g12.png` (plate, turf, paste, 2x2 tiles, v0.3.7 left, v0.3.8 right).

## Checks
Release build 0 errors (18 older warnings, none in these files). All shaders compiled fresh in both variants without the card (broken once on
purpose: caught; 227 after the merge with main). `check_assets.py --places-only` passes (`--bugs-only` ridge_piece fail is older). The generator reproduces every unchanged layer
byte for byte. No game run.

## For the lead
Capture: the sheet; e01, e02, e07, e08 at their distance and half; e01 and e04 at 12 m; H6 first person at the ship's side (200% crop);
e07 and a dusk Hive at 30 m into the sun. Measure the place pass at 12, 40, 150 m and H6 on High (planned up to about 0.5 ms).
