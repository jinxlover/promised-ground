# v011-bugart (v0.1.1, wave 1, ART track): report

Item 1 (bug building art), A1 owner answers 1-11, A6.7 builder bugs in the growth renders.
**Nothing here is approved.** The lead shows the renders to the owner and merges `art/v011-bugs` only after a yes.

## Where things are
- Worktree `E:/Dirtside-data/wt/v011-bugart`, branch `art/v011-bugs` (cut from `v011` at 10879f3, after C0). Scripts and art on this one
  branch (the brief's choice; Build 5 split them).
- Scripts: `tools/blender/bugworks/` (new; not `bugs/`, whose `kit.py` is the bug-body kit):
  - `grown.py`: tubes, mounds, plates, terraces, ribs, pods, ground-following skins; loads `humans/kit.py` by its path; writes the
    `.place` with each vertex's code byte in **Spare = growth << 3 | optional** (growth 0 frame .. 31 life; optional 0 always,
    1-7 groups the instance seed may leave out). The rules' heap (`hive.json burrowHeap`) and crater (`war.json ground`) shapes.
  - `build_works.py`: one function per kind, named as the kind, and `<kind>_ruin`; modes `build`, `render`, `anchor`, `scene`,
    `spires`, `hole`, `preview`. Sizes from war.json and hive.json.
  - `pictures.py`: renders read the written `.place` files (so pictures show what the game loads), imitate growth, hurt and seed.
- Game files: `assets/places/{hive,hive_pit,hive_garden,bug_burrow,psy_tower,bug_hole}{,_ruin}.place` and `bug_hole_filled.place`
  (the hole shovelled shut by our men: a piece, no ruin of its own); 7 new layers after the 18: turf, paste, shell, copperrib,
  resin, sap, blackglass (`make_materials.py`, `humans/kit.py` NAMES, `assets/textures/places/18..24_*.png`, `layers.json`),
  committed together with the `.place` files.
- Renders and `OWNER_LOOP.md`: `E:/Dirtside-data/v011-prep/bug-building-renders/round-<n>/`.

## What each work is (A1 2, with the owner's answers)
- **Psy tower (Comb):** a bundle of upright paste tubes laid in courses (the organ-pipe mud dauber's trade), gaps between them,
  copper ribs on their faces (green only in the seams), a turf collar with roots and two small vents. Main mass inside 14 m; the
  centre tube's thin spine and two copper tips rise past (answer 2). Far level: one solid copper-dark spindle.
- **Burrow:** a thin turf skin over the rules' exact heap (bodies walk through), shell plates set in it, a dark round throat in the
  mouth crater under a paste hood, a resin-set shell collar with copper stubs, a packed apron, the stone plug beside it, three
  low chimneys on the back mound. Ruin: skin torn and sagging, throat half filled, plug broken, mouth open (never raised again).
- **Hive (Great Comb):** the same from every side (answer 8): a broad turfed household mound, five Combs grown into one on its
  crown, a Mason's path winding up, four gates (dark throat, resin ring, stone plug), six chimneys; round the foot the nursery
  domes, the store of slabs, the Turning place (a planted spiral, the dead in rows, ours beside theirs) and the Name wall
  (curved resin bank, fine marks). Pale cells and resin stores lie under the turf for hurt to show. Ruin: mound split, Combs
  snapped, lengths lying down the mound, the path broken; the spiral of the dead whole.
- **Dig:** cut into the ground about 2 m (answer 7): spiral shelves, the ore's own colour on the step faces (`lumps`, which the
  game tints by what the work holds), a pale paste rim where the diggers work, one ramp, broken ore set out. Ruin: rim broken,
  a black-glass pool on the lowest step.
- **Sap garden:** flat-based curved terraces stepping down from the middle, black-glass water along each step, curved rows of
  amber sap pods (the crop, not the wild cap). Ruin: pods burst, a terrace dropped, the low steps flooded, a spill.
- **Bug hole:** the Underminer's spiral bore with its paste lining, shaped for the rules' crater, a dark bore, raw thrown earth
  round it, no turf, no glow. Open until closed (answer 10): `bug_hole_filled` (tamped earth to the brim, spade marks, spoil: a
  man-made scar) and `bug_hole_ruin` (blown in: the wider crater, the pale lining broken in it). No sealed lid.
- No bug trails anywhere (answer 6); no husks carried home (answer 4): the fallen state is the last state; no char patch on
  any model (answer 5: the char is the ground's, drawn only for a work our flame killed); no bug trenches (A6.7).
- Growth stages show one or two builder bugs at work (answer 3, A6.7); grown, hurt and fallen show none.

## Checks (crash and break only; each run with `tools/run.py --max 3`)
- `check_assets.py --bugs-only [--selftest]` (new `check_bug_places`, also inside `run()`): every layer a `.place` uses is in
  layers.json; bug works use only bug and shared layers (earth, lumps), ours no bug layer; growth orders spread; near level at
  most 70% wild ground (turf, earth); at most 6% of the area above the war.json height (thin tips only, measured from the land
  round it: the head's `ground`); size-0 kinds inside their hive.json reach (burrow heap, hole lot 2.2 r); every bug kind has
  model and ruin; near level under PlaceTests' 25,000. `PLACE_CLASS` has the six kinds (hive ship; tower, dig, burrow medium;
  garden large; hole small) so the Build 5 place check (levels, budgets, footprint, ruins) covers them; `PLACE_PIECES` lets
  `bug_hole_filled` stand without a ruin. **Each broken once** in the selftest: layer past the table, our layer on a bug work,
  a bug layer on ours, growth not spread, all wild ground, a mass above the height, a burrow past its reach, a missing ruin,
  a near level past the cap. All caught; the real files pass. `build` runs the same checks on what it writes.
- `PlaceTests`: the tile table reads its layer count from layers.json (was a fixed 18). New `EveryBugWorkHasItsOwnGrownModelAndRuin`:
  six bug kinds, own model and ruin chosen, both load with three levels, no moving parts, more than one growth order, the burrow
  chosen with no names.json line (the plain battle mode draws it the same way). Broken once (bug_hole_ruin moved away: failed
  on "bug_hole_ruin" expected); passes. `EveryPlaceLoadsWithThreeShrinkingLevels` caught the first Hive (45,184 triangles, over
  its 25,000): cut to 24,912.
- **Not mine, failing before this track:** `EveryWarBuildingHasItsOwnModelAndRuin` fails on `advanced_furnace` (C0 added it and
  `crate` as human kinds with no model yet; their stand-ins belong to wave tracks).
- Solution builds; no new warnings from the test change.

## Lines outside my files
- None.

## For the lead and tracks bugwire / bugrules (not the owner)
- **Origin:** each bug `.place` sits as the game sets a work, at the ground under its middle *as the rules leave it*: the burrow on
  its heap, the hole on its crater's floor, the dig on the bottom of its cut. The head says where the surrounding land lies
  (`"ground"`), and carries `"grown": true`, `"spare"` and `"vents"` (= smokes: pale mist by day, faint glow at night).
- **`founded()` must skip grown works** (`place_common.glsl:74` lowers every vertex below 0.004 by 1.2 m): bug works go below
  their origin by design (the heap's skirts, the crater, the dig). With Light.W = 1 ("grown", W1) skip it.
- **The dig needs the rules' cut** (bugrules, answer 7): about 2 m (`hive_pit` height x 0.67), shelves on a spiral to the radius
  0.84 x halfWide, so the middle's ground is the bottom of the cut. Without it the dig floats 2 m high.
- **Mouth distance:** 5.2 m from a burrow's middle to its mouth is in code (`BattleSim.War.cs`, `Muster.cs`), not data;
  `grown.MOUTH_AHEAD` mirrors it. Worth a `burrowHeap.mouthAhead` key so rules and art read one number.
- **Throat darkness** is the `blackglass` layer; W3's black-glass branch should keep it dark and still (it doubles as water).
- Hole states: open `bug_hole.place`, shovelled shut `bug_hole_filled.place` (Engineers), blown in `bug_hole_ruin.place`
  (explosives). The wiring picks the piece by how it was closed.
- names.json has no bug lines, so `<kind>.place` is picked up with no lookup change.
- BUG_INDUSTRY 4's Comb row now says the vents glow faintly at night (answer 9); it said "No glow" (fixed in review).

## Questions for the owner
1. **Builder bug stand-in:** the growth pictures show the Porter's body, splashed grey, as the builder (the opening track's
   stand-in may differ). Fine for the pictures?
2. **The garden's beds** are packed paste (pale) under the amber pods, so it doesn't read as wild ground. Or turf beds?
3. **Ours on the Turning place** are shown wrapped in paste, narrower than theirs (no colours of ours). Enough, or too subtle?

## Please try (the owner, after the art is merged and wired)
1. Watch a new place grow (builders at it), and listen to it.
2. Shell a psy tower to half, then down; it should strip to its tubes, not crumble like stone.
3. Look at the Hive from the top camera, the closest, and at night (faint glow in the vents).
4. Close one bug hole with Engineers and blow in another.
5. Say if anything reads gothic, ours, or another game's.

## Status
- Done: layers, scripts, all `.place` files, checks, docs (GAME_BIBLE 8.15 rows, Comb 30 copper and 500 m in 8.11 and BUG_INDUSTRY 4).
- Rounds: see `OWNER_LOOP.md` in the renders folder.
- **All rounds rendered**, 92 pictures, every one listed in `OWNER_LOOP.md` and checked present:
  - round 1 (12): the burrow and the psy tower together (game camera 115/400/1,100 m, front three-quarter, a quarter, half and
    three quarters grown with builder bugs, hurt, fallen, dusk, night, beside today's boxes);
  - round 2 (10): the Hive, every view. Its gates sat buried in the mound; fixed, and
  - round 4 (10): the Hive again with its four gates standing out;
  - round 3 (59): the sap garden, dig, bug hole, burrow and psy tower each with every view (game camera at three widths at the
    detail level the game draws, front three-quarter, stages incl. fallen, dusk, night, beside its box, silhouettes at real
    size at 400 and 1,100 m), four seeds of the burrow, tower and garden, the tower beside spire_a and spire_stump, the hole
    open / shovelled shut / blown in, and one whole new place alone and beside our base;
  - round 5 (1): the hole's stages again without builder bugs (round 3's row wrongly had two; a hole opens at once).
- Known in the pictures: at 1,100 m across the works are a few pixels (that is their real size there; the far levels carry the
  dark mass). The garden and dig have no vents, so no night glow.

## Review (adversarial pass, 6 Dec 2026)
Read the whole diff against v011, the scripts, checks, PlaceTests, layers and the pictures. Layers, sizes (1024), the renderer's
layer table (reads layers.json, so 25 layers load), the 30 copper and 500 m, answers 1-11 and A6.7 all hold. Fixed:
1. **A vent breathing in mid-air.** The burrow's third chimney and two of the Hive's six were optional pieces (group 6) but their
   vents (smokes) were not: a seed that left the chimney out kept its mist by day and its glow at night floating above the turf
   (round 1's night shows it). Chimneys that carry a vent now always grow (`build_works.py`).
2. **Fallen works still breathed.** `hive_ruin` and `psy_tower_ruin` carried 6 and 2 smokes/vents: a dead work misting and
   glowing. `grown.write` now writes no smokes or vents for any `_ruin` (the fallen state is the last state, answer 4).
3. New check in `check_bug_places`: a ruin with vents fails; broken once in the selftest ("a ruin with vents": caught). Bug
   selftest run once (`--bugs-only --selftest`, 0.7 s): all caught, the real files pass.
4. Rebuilt bug_burrow, hive, hive_ruin, psy_tower_ruin (build is deterministic: an unchanged rebuild matched the committed files
   byte for byte first). Round 6 re-renders the anchor place, the burrow and the Hive (33 pictures, in OWNER_LOOP.md).
5. BUG_INDUSTRY 4 Comb row: "No glow" changed to the faint night glow in its vents (answer 9).
Left for the owner (art, not a defect I may decide): the Hive's crown of Combs and the tower rise tall and stepped; the brief
says "low ... never gothic" and the height check passes, but the owner should say whether the Great Comb reads too much like a
spire (question 4). Labels in the pictures show a soft shadow copy on the ground (picture only).

## Questions for the owner (added in review)
4. Do the Hive's Combs and the psy tower read too tall or spire-like (round 6 night and front three-quarter)?
