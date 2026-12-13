# v0.3.10 art: the aircraft (Sparrow, Billygoat, Lifter Mach 1) and what they drop

Branch `upstairs/v0310-art-air`, worktree `E:/Dirtside-data/wt/v0310-art-air`. Register: GAME_BIBLE 8.55. Work files and review sheets: `E:/Dirtside-data/v0310-art/air`.
No code was touched but `tools/blender/check_assets.py` (the aircraft's budgets). No game run.

## For the code tracks: five things to know
1. **One craft, one texture set.** Every piece wears its hull's maps: its material is `own.body@sparrow_hull` (the loader knows this already, `MeshPass.OwnSetFolder`). Good for speed
   and for the 160 sets `MeshPass.MaxOwnSets` allows. **But `CrowdPass.cs` `Material()` gives the army's paint only to names without an `@`** (`var body = !name.Contains('@')`), so drawn that
   way the pieces come out grey. Whoever draws aircraft must give the pieces the hull's `paint.png` layer and coat too. Only the hulls' `.body.json` have a `paint` block; a piece's
   says `"wears": "sparrow_hull"`.
2. **Everything is in the sidecar**, `assets/models/<craft>.vehicle.json`: every moving piece with its file, place, axis and range, the seats, muzzles, hooks, ropes, racks, lamps. Read
   it; don't copy numbers into code. `on` means the place is in that piece's frame. `tools/blender/build_air.py` `stand()` is a working reader to copy from.
3. **Axes:** X front, Y up, Z right, metres, origin on the ground under the weight. Turns are right-handed about the axis, in degrees. Roll and pitch the craft about `middle`.
4. **The glass is a piece of its own** (`<craft>_glass`): leave it out, or draw it clear, when near, and the crew show behind the slits. Far off draw it.
5. **The hurt hull** takes the hull's place and all pieces ride it as before. **The wreck** is one file with everything in it, no pieces, origin where the craft's was: stand it on the
   ground. Thrown pieces are the `debris_` files, origin in their middle.

Not modelled here: the airstrip and hangar (field track), the crews' clothes and clips, the cannon shell (a tracer needs no model).

## Checks
CHECKS

## Tables (written from the files by `E:/Dirtside-data/v0310-art/air/work/tables.py`)
<!-- tables -->
<!-- /tables -->
