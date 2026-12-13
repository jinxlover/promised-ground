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
| `strip_crossing` | 3.0 high | 570 / 227 / 179 | Red lamp faces both ways along X; board: OPEN, +Y, 0 to 1.35 m with `Busy` |
| `strip_lane` | 30 x 15.7, 12 m of planks | 586 / 131 / 18 | Its stone lies over the strip's shoulder: draw it at x 25 exactly |
| `strip_link`, `_2` | x 12 to 20.2, z -14 to -1 | 368 / 88 / 44 | Its deck is at 0.165 |
| `strip_apron`, `_2` | 30 x 20 | 1432 / 140 / 22 | Head: `bays` |
| `hangar` | 30 wide, 22 deep (the coal stair stands 0.57 past the back), 8.9 with lamps | 29981 / 6704 / 1316 | Head below. 8 parts: coal (HEAP), shells, rockets, hanging loads (STACK) for each bay, all by `Full` |
| `hangar_hurt`, `hangar_burnt` | same | 29970, 16335 / 7104 / 1402 | Same head; `_hurt` keeps the 8 parts, `_burnt` has none |
| `hangar_stage_1`, `_2`, `hangar_ruin` | same | 4682, 18291, 10396 / 2672 / 506 | None |
| `hangar_winch` | 2.0 x 1.4 high | 1744 / 382 / 184 | Drum and cranks: SPIN about X at y 1.02, rate 1/0.26, so **the phase is metres of cable**. Head: `menAt` (feet x, y, z, way he faces), `hubY`, `arm`, `cableFrom` |
| `hangar_lamp` | 0.8 high | 486 / 91 / 91 | The instance's lamp light: 1 ready, blinking loading, 0 out |
| `hangar_trolley_bombs` | 4.0 x 1.6 | 3492 / 882 / 160 | Two axles: SPIN about X, rate 1/0.21, **the phase is metres rolled**. Its six bombs: STACK by `Full`. Head: `loadAt`, `loadUp`, `pullAt`, `pushAt` |
| `hangar_trolley_coal`, `_belts`, `_rockets` | 2.7 to 3.0 x 1.2 | up to 2810 / 978 / 153 | The same axles; coal HEAP, the others STACK, by `Full`. Head: `pullAt`, `pushAt` |
| `hangar_trolley_bigbomb` | 4.3 x 1.2, the bomb's top 0.75 up | 2798 / 807 / 148 | Axles 1/0.15. Two screw jacks: 3 OPEN parts, +Y, 0.24, 0.47 and 0.71 m at `Busy` 1; saddles and bomb ride the last. The bomb goes when `Full` is under 0.5. Head: `lift`, `bombAt`, `pushAt`, `crankAt` |

+Z is the way a trolley is pulled. **`pushAt` is now the feet of the man who pushes** (he faces +Z; the bar is 1.00 up and 0.56 ahead of him, as `PushTrolley` wants). `pullAt` is the draw bar's handle, also 1.00 up.

**The hangar's head** (its own frame, bay 0 at -X with one roof bar, bay 1 at +X with two): `bays` x -7.3 and 7.3; `noseZ` 8.5; `parkZ` the craft's origin along z; `winchAt` z -7.6;
`lampAt` y 8.48, z 4.3; `trolleyAt` two a bay (z 6.5 and 1.9, 5 m out from the bay's line, pointing as the craft does); `coalAt`, `shellsAt`, `rocketsAt`, `bombsAt`, `bigBombAt` where a man stands to take;
`crewAt` two a bay, **before the middle wall's end** (the old places were in the path of the wings); `fillWay` a coal carrier's way for each bay: foot of the stair, its head, where he tips (facing +Z). It replaces `fillAt`.

**The winch.** Both men stand **behind** it, side by side, and look at the craft. Both cranks point the same way, so both play `TurnWinch` from the same `ActTime`. With the phase at 0 the handles are straight ahead of them,
as the clip begins; one turn (1.8 s) is 1.63 m of cable, so add 0.908 to the phase each second.

**The wing trolley** carries anything that hangs under a wing. `Full` shows its own six bombs. For any other load set `Full` 0 and draw the real rounds (`round_air_firebomb`, `_smoke`, `_basket`) at `loadAt`, their middles `loadUp` over it.

**The big bomb.** The trolley's middle stands below the craft's `bay`, pointing as the craft does: bay doors open first, roll in from behind, `Busy` 0 to 1 lifts the bomb's middle to 1.24 m, where the hook has it; then `Full` 0 and `Busy` back to 0.
Nobody can stand upright under the tail: the man lets go of the bar about 5 m behind the bay, and the last of it is shoved from beside.

## Do they fit? Measured on the aircraft's own models (branch `upstairs/v0310-art-air`)
`build_hangar.py -- fit --craft ROOT`: every point of every piece, both ways, against the near hangar **with its winches, lamps, the longest trolley at every `trolleyAt`, and men at `crewAt` and the winch**. Both bays are the same.

| | Origin at z | Across, long, tall | As parked | Its worst pose on the ground | Rolling out to the lane | To a craft in the next bay |
|---|---|---|---|---|---|---|
| Sparrow | 2.50 | 10.49, 12.00, 3.80 | 0.57 m, wing to a trolley's bar | 0.37 m, flaps down, bay and brakes open | 0.47 m | 3.96 m |
| Billygoat | 3.35 | 9.61, 10.99, 3.40 | 1.14 m | 0.54 m, arms 80 ahead | 1.12 m | 4.27 m |
| Lifter Mach 1 | 0.88 | 11.10, 15.34, 4.20 | 0.77 m, tail to the lower roof | 0.44 m, ramp level; 0.66 ramp down, side doors back | 0.75 m | 3.50 m |

- "Rolling out" is the whole way from the bay along the painted line into the lane, to either side, every 0.8 m. The tightest place is always still in the bay: the turn itself begins 14 m past the walls' ends.
- In the hurt hangar they still fit (0.20 m at the tightest: a Sparrow's wing over the slumped earth).
- The big bomb's trolley under a Sparrow with its bay open: 0.08 m on its way in under the tail, 0.10 m standing there; the lifted bomb's lug is 0.03 m from its hook.
- Each stands 4 m out past the roof. The craft face +X in their files: turn them -90 to face the hangar's +Z.

## A broken piece
Near, draw it as 6 by 5 cells of 6 m (middles x -15 to 15, z -12 to 12): `strip_side` in the outer two columns, deck cells in the four between, two `strip_lamp`.
- A hole under about 2 m: `strip_cell_hole`. A big one: no cell (or `_gone`, if the ground shows no crater) in the middle and the four beside it torn: `_torn` has the hole on its +Z,
  `_torn_end` on its +X; turn half round for the other two. Chewer bugs: `_lifted`. Filled: `_mended`, `_mended_2`.
- The white dash is not in the cells.

## For the code tracks (not done here)
1. **Slope.** Places only turn about Y. A strip may lie 1.5 in 100 along: 0.45 m a piece. Shift each vertex by slope x z in `StripDraw`, or there is a step at every joint.
2. **The crossing lamp is red now**, in the model and `place.frag`: glass modelled with full wear is red. Nothing to do but light it.
3. **Strip lamps must not become lights.** Files with lamps list them in `lights` (that bakes their glow): skip these for `strip_*`.
4. `war.json` has no `hangar` row yet. Its half sizes must be 15 and 11, height 9; `check_assets.py` then checks the foot too.
5. The last cut of `strip_laying` at `Full` 1 has no edge iron or lamps: change to the finished look then.

## Shared files touched
- `place_common.glsl`: what lies on an OPEN part with a step goes with `Full`, as on a pile (no older file has such a step). `place.frag`: soot of 1 is burnt black all over (no older file goes past 0.95); sacking with soot over
  0.9 turns grey (none older has it); red glass. All three were checked over every `.place` file.
- `kit.py` and `build_bastion.py` `to_mesh`: soot may be one number a corner. Older files come out the same.
- `make_materials.py`, `layers.json`, `kit.py`: three new surface layers at the end, 25 `plank`, 26 `plankwhite`, 27 `ballast`. About 38 MB more on the card. 28 of 32 places used.
- `place.frag`: mud and damp don't climb layers 25 to 27 (they are the ground; everything under a metre was painted brown). `PlacePass.LayerTone`: their bounce tones.
- `check_assets.py`: budgets. `release_needs.txt`: 56 files. Icon sheet made again: `card.building.airstrip`, `card.building.hangar`, `strip.airstrip`, `strip.cut`, `strip.mend`,
  `strip.hangar`. **The sheet clashes with the air and bug art branches: run `make_icons.py` once after they are joined.**

## Checks
`check_assets.py --places-only` passes. **The ruin checks itself** each time it is built (`stands()`): every fallen rib, the beam and every leaning plate must touch what it lies on (within 5 cm) on two sides of its middle, or the
build fails. It failed once for real, on a plate whose rib was too high. Release build 0 errors, 18 older warnings. All 233 shaders compile without the card; broken once on purpose, caught. Seen only in Blender, not in the game.

## After the review: 16 points, all taken
Three were done another way than asked:
- **The carriers' steps.** Laid on the bank's own slope they would climb at 55 degrees and end under the roof's edge, where nobody can stand. So a flight runs along the bank's back to a landing behind the hopper.
- **The bomb's hoist** is OPEN parts (with `Busy`), not SLIDE: a SLIDE part follows the phase, and here the phase turns the wheels.
- **Strip and lane:** no second shoulder. The lane's stone now lies over the shoulder's ragged edge and runs under its surface, so any look of any piece meets it.

The push bar is at 1.00 m, not 0.98: the clip was made again for the draw bar's height after the review's numbers were taken. Found on the way and put right: the hurt hangar's middle wall vanished far off; the crew's places were in the
wings' path; fallen roof sheets lay where the aircraft stand.

## Left
- The fire bomb's drum is olive in its own file. No place layer is olive, so the two in each store are dark drab brown. On a trolley the real one is drawn.
- No clip for working the jacks' crank or for pulling by the draw bar (the push clip fits its handle).

## Differences from the plan
- A fifth trolley, for the big bomb. Near strip piece 1592 triangles, not 1500. Lane planks 12 m of its 14.
- Buildings have no paint masks in this game (places use shared layers), so these have none: the orange and white don't follow a player's colours.
