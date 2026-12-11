# v0.3.7 track: shapes

Fixes how the bug works, plants and round parts are shaped and how their textures lie on them.
Items: F11, F12, F14, F28, F29, F30, F36, F37, F38, F39. Branch `track/v037-shapes`.

## Status (11 Dec 2026)
- Code for every item done and committed. Bug works and fronds rebuilt and measured. F37 (every place) rebuilding.

## Done
- **F11 crack down domes and tubes:** the wobble now goes round the circle (cos, sin), in domes, tubes, the pit rim, the rim ellipses,
  and three ground skins that had the same fault (Cistern berm, Listening floor rim, blown bug hole). Loops (pit rim, resin rings,
  Turning place rim, Cistern lip, moulds) are now real closed loops: no end cap, no seam.
- **F12 domes stretched with a seam:** domes and lumps are mapped as round shapes: one width round, a whole number of tiles, and the
  texture steps up the dome by distance over radius. No seam, no stretch one way, no shear. Flat lumps (cakes, turf pressed on a wall)
  are mapped across their wide faces.
- **F14 square patches:** Warren bands keep their own layer; the turf is soft lumps (lichen, kept off holes and throats). The Hive's worn
  crown is cut through the facets along a lumpy edge, with more rings where that edge lies.
- **F28 Hive path:** the ribbon lies along the mound's slope, its edges sunk in it; paste courses run along the path. The Hive ruin's
  path did the same wrong and also hung in the air over the slumped halves: it now lies on them.
- **F29 crates at the Hive's foot:** the store is stacks of low rounded cakes (Hive, Hive ruin, and the store rooms inside Warrens).
- **F30 far colours:** Psybug tower far comb paste (was copper); Hive far mound turf with a paste crown, comb paste. The Hive ruin's far
  level showed a whole tower: now its stumps. Colour shift near to far: Hive 47 -> 20, Psybug tower 66 -> 15, Hive ruin 48 -> 23 (all under 25).
- **F36 fronds:** 9 of 15 segments now in the curl (was 4 of 14). Triangles 392 -> 420.
- **F38 Warren bands:** width round a whole number of tiles, v the distance up the bulging wall. The hall walls inside Warrens and the
  Hive's ring walls also wrap in whole tiles now.
- **F39 Hive turf:** mapped round and down the slope (conformal), paste crown from above. Turf streaking (area median) 1.66 -> 1.07.
- **F37 round parts:** kit lathes mapped as one round piece per profile (no jump at each ring, no shear on cones), pipes whole tiles,
  and every face's UVs moved by whole 24 m steps toward 0 (Hive's largest UV 112 -> 28).

## Why not exactly the plan
- The plan said "each ring its own width". Measured, that shears the texture on the back of every dome and cone (up to 5x on the Warren
  crown). The round (conformal) map fixes the seam and the stretch without shear. Per-row width is kept nowhere.
- Warren bands use one width per band (the band bulges only 7-9%), for the same reason.

## Not done / kept as shipped
- (filled in after the F37 rebuild diff)

## For the lead
- (filled in at the end)
