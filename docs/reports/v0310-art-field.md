# v0.3.10 art: the airstrip and its hangar (issue 5, `models-strip`)

Worktree `E:/Dirtside-data/wt/v0310-art-field`, branch `upstairs/v0310-art-field`. Plan 20, sections 4 and 8.4. Nothing pushed, no game run.
Built by `tools/blender/war/build_strip.py` and `build_hangar.py`; looked at with `field_look.py` (Blender on the processor, weathering copied from `place.frag`).
A rebuild gives the same files. Register: GAME_BIBLE 8.57. Review sheets: `E:/Dirtside-data/v0310-art/field/sheets/1..4`.

## Where things go
All are `.place` files: metres, Y up. **Every floor is at 0.12 m over the levelled plane** (the head's `deckY`), so nothing steps from strip to bay. Strip's frame: it runs along
+Z, home end first. Yaw is the game's (a place at yaw 0 faces +Z).

| Thing | Middle across the strip (right side; left is the same with a minus) | Yaw |
|---|---|---|
| Piece | 0, every 30 m | 0; the far end is `strip_end` at 180 |
| Lane | 25 | -90 (left +90) |
| Apron | 42 | -90, `strip_apron_2` (left +90, `strip_apron`): the lines must curve toward home |
| Hangar | 63 | -90 (left +90) |
| Link from lane to strip | in the home piece's own frame | 0; `strip_link` right, `strip_link_2` left |

## Files (triangles near / middle / far)
| File (`assets/places/`) | True size, m | Triangles | Places and moving parts |
|---|---|---|---|
| `strip_a` `_b` `_c` `_d` | 30 long, 24 planks, 36 levelled | 1592 / 290 / 24 | Head: `lampsAt` (two, x 12.85, modelled in: the instance's lamp light lights them), `crossingAt` (x 17.3, z 6) |
| `strip_end` | and 5 m of stone run-out past z -15 | 3296 / 893 / 52 | The band, eight bars, eight end lamps |
| `strip_earth`, `strip_stone` | a piece | 1308, 1404 / 217 / 10 | Stages 1 and 2 |
| `strip_laying` | a piece | 3956 / 454 / 16 | Stage 3: 1 STACK part, planks come one by one from home with `Full` 0 to 1 |
| `strip_broken`, `_lifted`, `_mended` | a piece | 9554, 6348, 4244 / 1927 / 296 | Fixed holes: for a first version or far off only. Near, use the cells |
| `strip_cell`, `_hole`, `_torn`, `_torn_end`, `_gone`, `_mended`, `_mended_2`, `_lifted` | 6 x 6 | 40 to 1428 / 256 / 54 | None. See "A broken piece" |
| `strip_side`, `strip_side_hole` | 6 x 6 of shoulder, planks at -X | 154, 430 / 138 / 78 | Half round for the left side |
| `strip_lamp` | 0.8 wide, 0.45 high | 168 / 66 / 2 | For a piece drawn in cells: at `lampsAt` |
| `strip_crossing` | 3.0 high | 514 / 207 / 159 | Lamp faces both ways along X; board: OPEN, +Y, 0 to 1.35 m with `Busy` |
| `strip_lane` | 30 x 14.5, 12 m of planks | 506 / 113 / 18 | - |
| `strip_link`, `_2` | x 12 to 20.2, z -14 to -1 | 368 / 88 / 44 | Its deck is at 0.165 |
| `strip_apron`, `_2` | 30 x 20 | 1432 / 140 / 22 | Head: `bays` |
| `hangar` | 30 wide, 22 deep, 8.9 with lamps | 24958 / 5746 / 1494 | Head below. 8 parts: coal (HEAP), shells, rockets, bombs (STACK) for each bay, all by `Full` |
| `hangar_hurt`, `hangar_burnt` | same | 24587, 15689 / 5901 / 1500 | Same head; `_hurt` keeps the 8 parts, `_burnt` has none |
| `hangar_stage_1`, `_2`, `hangar_ruin` | same | 4814, 15453, 9755 / 2240 / 641 | None |
| `hangar_winch` | 2.0 x 1.2 high | 1608 / 362 / 184 | Drum and cranks: SPIN about X at y 0.50, rate 1/0.26, so **the phase is metres of cable**. Head: `cableFrom`, `menAt` |
| `hangar_lamp` | 0.8 high | 486 / 91 / 91 | The instance's lamp light: 1 ready, blinking loading, 0 out |
| `hangar_trolley_bombs`, `_bigbomb`, `_coal`, `_belts`, `_rockets` | 2.8 to 3.3 x 1.2 | up to 3264 / 772 / 299 | Two axles: SPIN about X, rate 1/0.21, **the phase is metres rolled**. Load: STACK (coal HEAP) by `Full`. +Z is the way it is pulled. Head: `pullAt`, `pushAt` |

**The hangar's head** (its own frame, bay 0 at -X with one roof bar, bay 1 at +X with two): `bays` x -7.3 and 7.3; `noseZ` 8.5; `parkZ` the craft's origin along z; `winchAt` z -7.6;
`lampAt` y 8.48, z 4.3; `trolleyAt` two a bay; `coalAt`, `shellsAt`, `rocketsAt`, `bombsAt` where a man stands to take; `crewAt`; `fillAt` behind the bank, where carriers tip.

## Do they fit? Measured on the aircraft's own models (branch `upstairs/v0310-art-air`)
`build_hangar.py -- fit --craft ROOT`: every point of every piece, arms level, against the near hangar.

| | Origin at z | Across, long, tall | Nearest it comes to anything |
|---|---|---|---|
| Sparrow | 2.50 | 10.49, 12.00, 3.80 | 0.86 m, wing tip to wall |
| Billygoat | 3.35 | 9.61, 10.99, 3.40 | 1.47 m |
| Lifter Mach 1 | 0.88 | 11.10, 15.34, 4.20 | 0.77 m, tail to the lower roof |

Each stands 4 m out past the roof. The craft face +X in their files: turn them -90 to face the hangar's +Z. Fans stay level and doors shut inside; no check was made of a craft turning on the apron.

## A broken piece
Near, draw it as 6 by 5 cells of 6 m (middles x -15 to 15, z -12 to 12): `strip_side` in the outer two columns, deck cells in the four between, two `strip_lamp`.
- A hole under about 2 m: `strip_cell_hole`. A big one: no cell (or `_gone`, if the ground shows no crater) in the middle and the four beside it torn: `_torn` has the hole on its +Z,
  `_torn_end` on its +X; turn half round for the other two. Chewer bugs: `_lifted`. Filled: `_mended`, `_mended_2`.
- The white dash is not in the cells.

## For the code tracks (not done here)
1. **Slope.** Places only turn about Y. A strip may lie 1.5 in 100 along: 0.45 m a piece. Shift each vertex by slope x z in `StripDraw`, or there is a step at every joint.
2. **Crossing lamp is red.** `place.frag` lights all glass amber; it needs a tint for this kind. The orange board says the same by day.
3. **Strip lamps must not become lights.** Files with lamps list them in `lights` (that bakes their glow): skip these for `strip_*`.
4. `war.json` has no `hangar` row yet. Its half sizes must be 15 and 11, height 9; `check_assets.py` then checks the foot too.
5. The last cut of `strip_laying` at `Full` 1 has no edge iron or lamps: change to the finished look then.

## Shared files touched
- `make_materials.py`, `layers.json`, `kit.py`: three new surface layers at the end, 25 `plank`, 26 `plankwhite`, 27 `ballast`. About 38 MB more on the card. 28 of 32 places used.
- `place.frag`: mud and damp don't climb layers 25 to 27 (they are the ground; everything under a metre was painted brown). `PlacePass.LayerTone`: their bounce tones.
- `check_assets.py`: budgets. `release_needs.txt`: 56 files. Icon sheet made again: `card.building.airstrip`, `card.building.hangar`, `strip.airstrip`, `strip.cut`, `strip.mend`,
  `strip.hangar`. **The sheet clashes with the air and bug art branches: run `make_icons.py` once after they are joined.**

## Checks
`check_assets.py --places-only` passes. Release build 0 errors, 18 older warnings. All 233 shaders compile without the card; broken once on purpose, caught. Seen only in Blender, not in the game.

## Differences from the plan
- A fifth trolley, for the big bomb. Near strip piece 1592 triangles, not 1500. Lane planks 12 m of its 14.
- Buildings have no paint masks in this game (places use shared layers), so these have none: the orange and white don't follow a player's colours.
