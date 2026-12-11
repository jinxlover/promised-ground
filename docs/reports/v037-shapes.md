# v0.3.7 track: shapes

Fixes how the bug works, plants and round parts are shaped and how their textures lie on them.
Items: F11, F12, F14, F28, F29, F30, F36, F37, F38, F39. Branch `track/v037-shapes`. All done; every place rebuilt.

## Done
- **F11 crack down domes and tubes:** the wobble goes round the circle (cos, sin) in domes, tubes, the pit rim and rim ellipses, and in
  three ground skins with the same fault (Cistern berm, Listening floor rim, blown bug hole). Loops (pit rim, resin rings, Turning place
  rim, Cistern lip, moulds) are real closed loops now: no cap, no seam. Measured step at the wrap: under 0.000001 mm.
- **F12 domes stretched, with a seam:** domes and lumps are mapped as round shapes: one width round (whole tiles), and up the dome by
  distance over radius. No seam, no one-way stretch, no shear. Dome tops close on one point (they made a star of creases); the ring round
  a top is mapped flat across it. Flat lumps (cakes, turf on a wall) are mapped across their wide sides.
- **F14 square patches:** Warren bands keep their layer; turf is soft lumps (lichen, kept off holes and throats). The Hive's worn crown is
  cut through the facets along a lumpy edge, with extra rings where the edge lies.
- **F28 Hive path:** the ribbon lies along the slope, edges sunk, ends narrowing into the mound; paste courses run along it. The Hive
  ruin's path, comb stumps and snapped lengths hung in the air over the slumped mound: they now lie and stand on it.
- **F29 crates:** the store is stacks of low rounded cakes (Hive, Hive ruin, store rooms in Warrens and the Hive).
- **F30 far colours:** colour shift near to far: Hive 47 -> 20, Psybug tower 66 -> 15, Hive ruin 48 -> 23 (all under 25). The ruin's far
  level showed a whole tower: now its stumps.
- **F36 fronds:** 9 of 15 segments in the curl (was 4 of 14). Triangles 392 -> 420 (budget 600).
- **F38 Warren bands:** whole tiles round, v by distance up the bulging wall. Inner hall walls and the Hive's ring walls wrap whole too.
- **F39 Hive turf:** mapped round and down the slope; streaking (area median) 1.66 -> 1.07, worst tenth 4.1 -> 1.1.
- **F37 round parts:** each lathe one round piece (no jump at each ring, no shear on cones), pipes whole tiles, every face's UVs moved by
  whole 24 m steps toward 0 (largest Hive UV 112 -> 20; Warrens 87 -> 16).

## Why not exactly the plan
- "Each ring its own width" was built first and measured: it shears the texture on the back of every dome and cone (5x on Warren crowns).
  The round (conformal) map gives no seam and no stretch without shear. Warren bands use one width per band (they bulge 7-9%).

## Rebuild check (every .place diffed against what shipped)
- All 179 of ours: same geometry, UVs only. Kept as shipped: the ten `pile_*` (build_homes.py no longer makes what shipped, even before
  my change). `bastion_tower`'s `idle` head line is not written by its builder: put back by hand.
- Bug works: triangles within 10% of shipped, except the Hive ruin's far level (88 -> 56, the stumps). Footprints the same (Turning place
  0.6 m narrower: its rim's wobble). Rooms files unchanged. `check_assets.py`: the same 64 failures as shipped (VRAM, thatch, ridge pieces),
  none new.

## For the lead
- The places were built with the contract's tiles (plate 8, turf 4). `kit.py` now reads tiles only from `layers.json` (the second copy is
  gone, after review), so **do not rebuild places in this worktree before materials joins**: its `layers.json` still says plate 4, turf 2.
  After the join they match. If materials ever ships other sizes, rerun the bug works.
- The 24 m UV shift is safe only while every layer tile divides 24 m and `place.frag` samples at uv/tile (as today). `kit.py` now stops
  with a clear message if a tile does not divide it (tried once on purpose with 20 m: it stopped on lumps 1.5 m).

## Review (all nits, kit.py)
- Fixed: the contract tiles copied in `kit.py` (deleted; `layers.json` is the one place). Fixed: no check that tiles divide 24 m (added).
- Kept: thin rounds (plate under about 0.64 m radius, turf under 0.32 m, 2 m layers under 0.16 m) still show one seam. Closing them needs
  the texture squeezed more than 2x round, which looks worse than the seam, or more geometry and another full rebuild. Better than shipped.
- Capture: e08 Warren (no line down the crown, no grey squares on the band, courses ring the crown); e07/e13 Hive (no stepped crown, no
  brim, no hairy path, no crates); e09 and `to hive 2500` (no colour jump); d05 fronds; `to hive 30` by day; a chimney close up.
- Crash check: load every place (all 223 rebuilt); a Warren and one of our buildings destroyed (ruins load); the Hive ruin if it can be
  loaded; save, load, draw.
