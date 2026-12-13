# v0.3.10 art: the aircraft (Sparrow, Billygoat, Lifter Mach 1) and what they drop

Branch `upstairs/v0310-art-air`, worktree `E:/Dirtside-data/wt/v0310-art-air`. Register: GAME_BIBLE 8.55. Work files and review sheets: `E:/Dirtside-data/v0310-art/air`.
No code was touched but `tools/blender/check_assets.py` (the aircraft's budgets). No game run.

## For the code tracks: six things to know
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

6. **Loads** are rounds (`round_air_*`, `round_clinker`): point along +Z, origin in the middle, one set for all (`round_air_bigbomb`), two levels, Diffuse's alpha is the clinker's
   own light as `round.frag` reads it. To hang one: its middle goes `hang` metres (in `assets/models/round_air.json`) under the hook in the sidecar. The bay holds the big bomb;
   the six hooks hold everything else: six bombs, six baskets of four small bombs, four fire bombs or smoke tins (the outer and inner hooks), six rockets. The Billygoat's tubes show
   `round_air_rocket_tip`, the whole rocket flies. `round_air_belt` is the cannon's load on its trolley; it never falls.

Far off (third level) the hull, the arms, the fans, the flaps and the wheels are enough: leave out doors, lamps, guns and glass.

## Choices made
- **The Lifter Mach 1's arms tilt too** (35 degrees ahead). The plan has only its fans moving; without a tilt nothing would pull it along.
- **The medics' mark is theirs of v0.3.9:** white square, orange open hand. No cross, and no red: the order for this job said "red cross-free", and the hand our medics wear is orange.
- **Two kinds of leg became one:** the Sparrow's three legs and three wheels are one file each. The main legs fold ahead, the nose leg back, and all three tyres stand out below.
- **The Billygoat's doorways have no doors,** only a rolled curtain: its gunners stand there all the time.
- **The hurt hulls and the wrecks** keep to their craft's middle budget (8k, 9k, 12k), at 1024.
- Left and right of every hull share one part of the picture, so dirt is the same on both sides. That nearly doubles how sharp it is.
- **Ropes** are eight metres with a knot every half metre. While one runs out, squeeze it along its length; its weight (`lifter_rope_end`) is drawn unsqueezed at its foot.

## Icons and cards
Cards: `card.recipe.sparrow`, `.billygoat`, `.lifter` (if the rules name the recipes otherwise, rename the three pictures in `assets/ui/cards`). Icons
(`tools/icons/v012/v0310air.py`): `craft.sparrow`, `.billygoat`, `.lifter`, `.home`, `.loading`, `.ready`, `.keep_up`, `.medics`; `call.strike`, `.cover`, `.lift`; `load.cannon`, `.bombs`,
`.small_bombs`, `.fire_bombs`, `.smoke`, `.rockets`, `.big_bomb`, `.ship`, `.crew`; `lift.land`, `lift.ropes`. The sheet was made again here; whoever joins the art branches makes it
once more (`python tools/icons/make_icons.py`), it can't be merged by hand.

## Left
- **The ship's bombing craft** (`flight_craft`, 402 triangles) is not remade: it was not in this job. `air_kit.py` would do it.
- Crews, loaders and passengers are only places so far: their clips and dress are other tracks'. Plain figures were stood in every place to see that they fit.
- Nothing here was seen in the game. In Blender it was coloured by the game's own sums (`air_kit.show_material`, after `crowd.frag`).

Not modelled here: the airstrip and hangar (field track), the crews' clothes and clips, the cannon shell (a tracer needs no model).

## Checks
- `python tools/blender/check_assets.py`: every aircraft and load file passes. The failures left in it are older (the Ox, the first-person lasers, the ridge pieces, the total for
  textures, now 3.5 GB by its sum where the limit it knows is 0.8; the aircraft are about 0.3 of it).
- `make_icons.py` ran clean. No C# was changed, so nothing was compiled and no crash check was run.

## Tables (written from the files by `E:/Dirtside-data/v0310-art/air/work/tables.py`)
<!-- tables -->
### Sparrow: 12.0 m long, 10.5 m across, 3.8 m tall

| File | Size x, y, z (m) | Triangles a level | Set |
|---|---|---|---|
| `debris_sparrow_engine` | 5.85 x 1.72 x 1.92 | 1627 / 435 | sparrow_wreck |
| `debris_sparrow_wing` | 5.55 x 1.16 x 3.92 | 1210 / 436 | sparrow_wreck |
| `sparrow_brake_l` | 1.15 x 0.54 x 0.18 | 626 / 115 / 23 | sparrow_hull |
| `sparrow_brake_r` | 1.15 x 0.54 x 0.18 | 626 / 115 / 23 | sparrow_hull |
| `sparrow_clinker` | 0.48 x 0.11 x 0.29 | 82 / 38 | sparrow_hull |
| `sparrow_door_l` | 2.2 x 0.07 x 0.37 | 245 / 96 / 22 | sparrow_hull |
| `sparrow_door_r` | 2.2 x 0.07 x 0.37 | 245 / 96 / 22 | sparrow_hull |
| `sparrow_flap_l` | 0.56 x 0.31 x 4.1 | 68 | sparrow_hull |
| `sparrow_flap_r` | 0.56 x 0.31 x 4.1 | 68 | sparrow_hull |
| `sparrow_glass` | 2.38 x 0.24 x 1.03 | 60 | sparrow_hull |
| `sparrow_hull` | 12 x 2.99 x 10.49 | 13046 / 5043 / 716 | its own |
| `sparrow_hull_damaged` | 12 x 2.89 x 10.49 | 7759 / 3878 / 895 | its own |
| `sparrow_leg` | 0.4 x 0.91 x 0.58 | 642 / 252 / 47 | sparrow_hull |
| `sparrow_wheel` | 0.88 x 0.88 x 0.36 | 1372 / 270 / 48 | sparrow_hull |
| `sparrow_wreck` | 11.86 x 2.8 x 11.61 | 7759 / 3879 / 764 | its own |

| Moving part | File | Its place, in | Axis | Range | What |
|---|---|---|---|---|---|
| flap_l | `sparrow_flap_l` | (-0.72, 1.5769, -2.95), hull | Z (right) | 0 to 40 deg | down is positive; 20 to leave, 40 to land |
| flap_r | `sparrow_flap_r` | (-0.72, 1.5769, 2.95), hull | Z (right) | 0 to 40 deg | as flap_l |
| brake_l | `sparrow_brake_l` | (-3.1, 1.78, -0.645), hull | Y (up) | 0 to -60 deg | swings out to the left |
| brake_r | `sparrow_brake_r` | (-3.1, 1.78, 0.645), hull | Y (up) | 0 to 60 deg | swings out to the right |
| door_l | `sparrow_door_l` | (-0.75, 0.955, -0.36), hull | X (front) | 0 to 95 deg | the bay's left door, down and out |
| door_r | `sparrow_door_r` | (-0.75, 0.955, 0.36), hull | X (front) | 0 to -95 deg | the bay's right door |
| clinker | `sparrow_clinker` | (-4.28, 1.375, -0), hull | Z (right) | 0 to 65 deg | the flap under the tail drops open |
| leg_l | `sparrow_leg` | (-0.42, 1.2, -1.3), hull | Z (right) | 0 to 92 deg | folds ahead; the tyre stands half out below |
| leg_r | `sparrow_leg` | (-0.42, 1.2, 1.3), hull | Z (right) | 0 to 92 deg | as leg_l, the same file |
| leg_nose | `sparrow_leg` | (4.55, 1.2, -0), hull | Z (right) | 0 to -92 deg | folds back, the same file |

| Place | Where (game axes) |
|---|---|
| `wheels` | piece sparrow_wheel, radius 0.44, axis (0, 0, 1), on_leg (0, -0.76, 0), leg_l (-0.42, 0.44, -1.3), leg_r (-0.42, 0.44, 1.3), leg_nose (4.55, 0.44, 0) |
| `muzzles` | (5.99, 1.33, -0.3); (5.99, 1.33, 0.3) |
| `racks` | (0.03, 1.17, -3.5); (0.03, 1.17, 3.5); (0.03, 1.17, -2.75); (0.03, 1.17, 2.75); (0.03, 1.17, -2); (0.03, 1.17, 2) |
| `bay` | (-0.75, 1.455, 0) |
| `crew` | (2.62, 1.42, -0), face (1, 0, 0), seat 0.43; (1.46, 1.5, -0), face (1, 0, 0), seat 0.43 |
| `lamps` | nose (5.62, 1.4, 0), tip_l (0.86, 1.86, -5.17), tip_r (0.86, 1.86, 5.17), tail_l (-5.98, 3.5, -2.12), tail_r (-5.98, 3.5, 2.12) |
| `exhaust` | (-3.98, 3, 0) |
| `smoke` | (-2.6, 3.2, 0) |
| `clinker_at` | (-4.55, 1.35, 0) |
| `contacts` | (-0.42, 0, -1.3); (-0.42, 0, 1.3); (4.55, 0, 0) |
| `belly` | 0.8 |
| `middle` | (-0.1, 1.7, 0) |

### Billygoat: 11.0 m long, 9.5 m across, 3.4 m tall

| File | Size x, y, z (m) | Triangles a level | Set |
|---|---|---|---|
| `billygoat_arm_l` | 3.35 x 0.71 x 3.75 | 1958 / 873 / 163 | billygoat_hull |
| `billygoat_arm_r` | 3.35 x 0.71 x 3.75 | 1958 / 873 / 164 | billygoat_hull |
| `billygoat_clinker` | 0.43 x 0.14 x 0.29 | 68 / 40 | billygoat_hull |
| `billygoat_door_gun` | 1.57 x 0.54 x 0.72 | 1777 / 348 / 83 | billygoat_hull |
| `billygoat_fan_l` | 2.79 x 0.38 x 2.86 | 986 / 368 / 86 | billygoat_hull |
| `billygoat_fan_r` | 2.79 x 0.38 x 2.86 | 986 / 368 / 86 | billygoat_hull |
| `billygoat_glass` | 2.46 x 1.51 x 1.26 | 104 | billygoat_hull |
| `billygoat_gun` | 1.8 x 0.37 x 0.26 | 726 / 232 / 35 | billygoat_hull |
| `billygoat_hull` | 10.46 x 3.4 x 3.05 | 12038 / 4850 / 714 | its own |
| `billygoat_hull_damaged` | 10.21 x 3.4 x 3.05 | 8730 / 4365 / 879 | its own |
| `billygoat_lamp` | 0.28 x 0.42 x 0.37 | 480 / 174 / 28 | billygoat_hull |
| `billygoat_turret` | 0.56 x 0.4 x 0.56 | 396 / 163 / 38 | billygoat_hull |
| `billygoat_wreck` | 11.12 x 2.69 x 11.75 | 8730 / 4358 / 752 | its own |
| `debris_billygoat_ring` | 3.21 x 1.02 x 3.48 | 1891 / 435 | billygoat_wreck |
| `debris_billygoat_tail` | 3.55 x 2.23 x 3.53 | 526 / 400 | billygoat_wreck |

| Moving part | File | Its place, in | Axis | Range | What |
|---|---|---|---|---|---|
| arm_l | `billygoat_arm_l` | (0.15, 2.45, -1.05), hull | Z (right) | -80 to 12 deg | 0: the fan blows straight down (hover); negative tilts it ahead, -80 for speed; a few degrees back to brake |
| arm_r | `billygoat_arm_r` | (0.15, 2.45, 1.05), hull | Z (right) | -80 to 12 deg | as arm_l; a little different from it to turn on the spot |
| fan_l | `billygoat_fan_l` | (0, 0.07, -2.05), arm_l | Y (up) | 0 to 360 deg | spins, about 900 turns a minute in the air; the raised edge leads, so it turns toward plus |
| fan_r | `billygoat_fan_r` | (0, 0.07, 2.05), arm_r | Y (up) | 0 to 360 deg | spins the other way |
| turret | `billygoat_turret` | (3.72, 0.97, -0), hull | Y (up) | -110 to 110 deg | the chin gun's ball turns; positive to the left |
| gun | `billygoat_gun` | (0, -0.27, -0), turret | Z (right) | -75 to 12 deg | the gun lifts; negative points down |
| lamp_turn | none (a turn only) | (3.05, 0.9, 0.4), hull | Y (up) | -110 to 110 deg | the lamp turns |
| lamp | `billygoat_lamp` | (0, 0, 0), lamp_turn | Z (right) | -85 to 10 deg, rest -20 | the lamp lifts |
| door_turn_l | none (a turn only) | (0.78, 1.8, -0.56), hull | Y (up) | 25 to 125 deg, rest 90 | the left door's gun turns: 90 straight out to the left |
| door_gun_l | `billygoat_door_gun` | (0, 0, 0), door_turn_l | Z (right) | -60 to 15 deg, rest -12 | and lifts |
| door_turn_r | none (a turn only) | (0.78, 1.8, 0.56), hull | Y (up) | -125 to -25 deg, rest -90 | the right door's gun: -90 straight out to the right |
| door_gun_r | `billygoat_door_gun` | (0, 0, 0), door_turn_r | Z (right) | -60 to 15 deg, rest -12 | the same file |
| clinker | `billygoat_clinker` | (-2.95, 1.215, -0), hull | Z (right) | 0 to 65 deg | the flap under the tail drops open |

| Place | Where (game axes) |
|---|---|
| `muzzle` | on gun, (1.44, 0, 0) |
| `door_muzzle` | on door_gun_l; door_gun_r, (1.12, 0.052, 0) |
| `rocket_slots` | (-0.43, 1.62, -0.948); (-0.43, 1.62, 0.948); (-0.43, 1.62, -1.112); (-0.43, 1.62, 1.112); (-0.43, 1.46, -0.948); (-0.43, 1.46, 0.948); (-0.43, 1.46, -1.112); (-0.43, 1.46, 1.112); (-0.43, 1.3, -0.948); (-0.43, 1.3, 0.948); (-0.43, 1.3, -1.112); (-0.43, 1.3, 1.112) |
| `crew` | (1.95, 1.2, -0), face (1, 0, 0), seat 0.43; (3.02, 0.98, -0), face (1, 0, 0), seat 0.43; (0.78, 1.04, 0.18), face (0, 0, -1), kneels True; (0.78, 1.04, -0.18), face (0, 0, 1), kneels True |
| `lamp_at` | on lamp, (0.14, -0.195, 0), dir (1, 0, 0) |
| `lamps` | nose_l (4.26, 1.25, -0.32), nose_r (4.26, 1.25, 0.32), tail (-5.84, 3.2, 0) |
| `wind` | on arm_l, (0, 0.07, -2.05), radius 1.47; on arm_r, (0, 0.07, 2.05), radius 1.47 |
| `exhaust` | (-3.1, 2.93, -0.97); (-3.1, 2.93, 0.97) |
| `smoke` | (-1.9, 2.9, 0) |
| `clinker_at` | (-3.15, 1.18, 0) |
| `contacts` | (2.2, 0, -0.98); (0.2, 0, -0.98); (-1.8, 0, -0.98); (2.2, 0, 0.98); (0.2, 0, 0.98); (-1.8, 0, 0.98) |
| `belly` | 0.86 |
| `middle` | (0.1, 1.8, 0) |

### Lifter Mach 1: 15.0 m long, 11.0 m across, 4.2 m tall

| File | Size x, y, z (m) | Triangles a level | Set |
|---|---|---|---|
| `debris_lifter_ring` | 3.39 x 1.04 x 3.91 | 1891 / 436 | lifter_wreck |
| `debris_lifter_tail` | 2.73 x 1.91 x 4.4 | 431 | lifter_wreck |
| `lifter_arm_l` | 3.4 x 0.72 x 4.02 | 1845 / 678 / 135 | lifter_hull |
| `lifter_arm_r` | 3.4 x 0.72 x 4.02 | 1845 / 678 / 135 | lifter_hull |
| `lifter_clinker` | 0.44 x 0.04 x 0.32 | 66 / 40 | lifter_hull |
| `lifter_door_gun` | 1.57 x 0.54 x 0.72 | 1776 / 349 / 84 | lifter_hull |
| `lifter_door_l` | 2.26 x 1.96 x 0.11 | 314 / 106 / 22 | lifter_hull |
| `lifter_door_r` | 2.26 x 1.96 x 0.11 | 314 / 106 / 22 | lifter_hull |
| `lifter_fan_l` | 2.99 x 0.38 x 2.74 | 888 / 252 / 63 | lifter_hull |
| `lifter_fan_r` | 2.99 x 0.38 x 2.74 | 888 / 252 / 64 | lifter_hull |
| `lifter_glass` | 10.62 x 1.27 x 2.78 | 412 / 116 | lifter_hull |
| `lifter_hook` | 0.11 x 0.48 x 0.22 | 298 / 134 | lifter_hull |
| `lifter_hull` | 15.34 x 4.2 x 4.28 | 20510 / 6013 / 953 | its own |
| `lifter_hull_damaged` | 15.02 x 4.2 x 4.48 | 11640 / 5816 / 1088 | its own |
| `lifter_ramp` | 1.76 x 1.67 x 2.06 | 442 / 174 / 29 | lifter_hull |
| `lifter_rope` | 0.11 x 7.98 x 0.11 | 1160 / 406 / 22 | lifter_hull |
| `lifter_rope_end` | 0.11 x 0.39 x 0.11 | 211 / 76 | lifter_hull |
| `lifter_winch` | 0.4 x 0.4 x 0.7 | 1204 / 164 / 38 | lifter_hull |
| `lifter_wreck` | 15.94 x 3.22 x 14.65 | 11639 / 5779 / 1040 | its own |

| Moving part | File | Its place, in | Axis | Range | What |
|---|---|---|---|---|---|
| arm_lf | `lifter_arm_l` | (4.1, 3, -1.5), hull | Z (right) | -35 to 10 deg | the front left fan's arm; 0 blows straight down (hover), negative tilts it ahead |
| arm_rf | `lifter_arm_r` | (4.1, 3, 1.5), hull | Z (right) | -35 to 10 deg | the front right fan's arm |
| fan_lf | `lifter_fan_l` | (0, 0.07, -2.3), arm_lf | Y (up) | 0 to 360 deg | spins, about 800 turns a minute in the air |
| fan_rf | `lifter_fan_r` | (0, 0.07, 2.3), arm_rf | Y (up) | 0 to 360 deg | spins the other way |
| arm_lb | `lifter_arm_l` | (-4.1, 3, -1.5), hull | Z (right) | -35 to 10 deg | the back left fan's arm; 0 blows straight down (hover), negative tilts it ahead |
| arm_rb | `lifter_arm_r` | (-4.1, 3, 1.5), hull | Z (right) | -35 to 10 deg | the back right fan's arm |
| fan_lb | `lifter_fan_l` | (0, 0.07, -2.3), arm_lb | Y (up) | 0 to 360 deg | spins, about 800 turns a minute in the air |
| fan_rb | `lifter_fan_r` | (0, 0.07, 2.3), arm_rb | Y (up) | 0 to 360 deg | spins the other way |
| door_l | `lifter_door_l` | (0, 1.67, -1.492), hull | slides (-1, 0, 0) | 0 to 2.18 m | slides back (metres); shut at 0 |
| door_r | `lifter_door_r` | (0, 1.67, 1.492), hull | slides (-1, 0, 0) | 0 to 2.18 m | as door_l |
| ramp | `lifter_ramp` | (-5.32, 0.74, -0), hull | Z (right) | 0 to 63 deg | 0 shut; 63 its lip on the ground; 44 level |
| winch | `lifter_winch` | (4.02, 1.34, -0), hull | Z (right) | 0 to 360 deg | turns as the cable runs: 0.14 m of radius |
| hook | `lifter_hook` | (-6.3, 2.56, -0), hull | slides (0, -1, 0) | 0 to 8 m | comes down (metres) on the cable, behind the open ramp |
| clinker | `lifter_clinker` | (-4.35, 0.575, -0), hull | Z (right) | 0 to 65 deg | the flap in the belly drops open |
| door_turn_l | none (a turn only) | (0.9, 1.66, -1.3), hull | Y (up) | 30 to 150 deg, rest 90 | the left door's gun turns: 90 straight out to the left |
| door_gun_l | `lifter_door_gun` | (0, 0, -0), door_turn_l | Z (right) | -60 to 15 deg, rest -12 | and lifts |
| door_turn_r | none (a turn only) | (0.9, 1.66, 1.3), hull | Y (up) | -150 to -30 deg, rest -90 | the right door's gun: -90 straight out to the right |
| door_gun_r | `lifter_door_gun` | (0, 0, -0), door_turn_r | Z (right) | -60 to 15 deg, rest -12 | the same file |

| Place | Where (game axes) |
|---|---|
| `door_muzzle` | on door_gun_l; door_gun_r, (1.12, 0.052, 0) |
| `ropes` | (0.3, 2.86, -1.96); (-0.74, 2.86, -1.96); (0.3, 2.86, 1.96); (-0.74, 2.86, 1.96) |
| `seats` | (2.62, 0.8, -0.93), face (0, 0, 1), seat 0.44; (2.62, 0.8, 0.93), face (0, 0, -1), seat 0.44; (1.8, 0.8, -0.93), face (0, 0, 1), seat 0.44; (1.8, 0.8, 0.93), face (0, 0, -1), seat 0.44; (-1.55, 0.8, -0.93), face (0, 0, 1), seat 0.44; (-1.55, 0.8, 0.93), face (0, 0, -1), seat 0.44; (-2.3, 0.8, -0.93), face (0, 0, 1), seat 0.44; (-2.3, 0.8, 0.93), face (0, 0, -1), seat 0.44; (-3.05, 0.8, -0.93), face (0, 0, 1), seat 0.44; (-3.05, 0.8, 0.93), face (0, 0, -1), seat 0.44; (-3.8, 0.8, -0.93), face (0, 0, 1), seat 0.44; (-3.8, 0.8, 0.93), face (0, 0, -1), seat 0.44 |
| `stretchers` | (-2.7, 1.32, -0.86), along (1, 0, 0); (-2.7, 1.32, 0.86), along (1, 0, 0); (-2.7, 2.04, -0.86), along (1, 0, 0); (-2.7, 2.04, 0.86), along (1, 0, 0) |
| `crates` | (-3.35, 0.83, 0); (-0.2, 0.83, 0) |
| `crew` | (5.45, 1.02, -0.52), face (1, 0, 0), seat 0.43; (0.8, 0.8, -0.62), face (0, 0, -1), kneels False; (0.8, 0.8, 0.62), face (0, 0, 1), kneels False; (5.45, 1.02, 0.52), face (1, 0, 0), seat 0.43 |
| `lamps` | nose_l (7.15, 1.35, -0.64), nose_r (7.15, 1.35, 0.64), tail_l (-7.72, 3.9, -2.04), tail_r (-7.72, 3.9, 2.04), hold (2.4, 2.62, 0); (-1.3, 2.62, 0); (-4.2, 2.62, 0) |
| `wind` | on arm_lf, (0, 0.07, -2.3), radius 1.53; on arm_rf, (0, 0.07, 2.3), radius 1.53; on arm_lb, (0, 0.07, -2.3), radius 1.53; on arm_rb, (0, 0.07, 2.3), radius 1.53 |
| `exhaust` | (2.74, 3.62, -0.62); (2.74, 3.62, 0.62); (-5.46, 3.62, -0.62); (-5.46, 3.62, 0.62) |
| `smoke` | (-4.4, 3.5, -0.8) |
| `clinker_at` | (-4.55, 0.55, 0) |
| `contacts` | (3.9, 0, -1.16); (0, 0, -1.16); (-4, 0, -1.16); (3.9, 0, 1.16); (0, 0, 1.16); (-4, 0, 1.16) |
| `belly` | 0.55 |
| `middle` | (0, 1.9, 0) |
| `hold` | from (-5.3, 0.8, -1.2), to (4.2, 2.74, 1.2) |
| `ramp_foot` | (-7.4, 0, 0) |

### What they drop

One set for all: `round_air_bigbomb/body`, 1024. The point along +Z, Y up, origin in the middle, as every round.

| File | Long (m) | Size x, y, z | Triangles a level | Hangs under its hook by |
|---|---|---|---|---|
| `round_air_bigbomb` | 1.9 | 0.4 x 0.43 x 1.9 | 1891 / 407 | 0.216 |
| `round_air_bomb` | 1.15 | 0.28 x 0.31 x 1.15 | 1372 / 310 | 0.158 |
| `round_air_bomblet` | 0.26 | 0.12 x 0.12 x 0.26 | 272 / 106 | 0.05 |
| `round_air_basket` | 0.66 | 0.27 x 0.3 x 0.68 | 1436 / 390 | 0.155 |
| `round_air_basket_empty` | 0.66 | 0.27 x 0.3 x 0.68 | 604 / 188 | 0.155 |
| `round_air_firebomb` | 1.25 | 0.4 x 0.44 x 1.3 | 1484 / 329 | 0.228 |
| `round_air_smoke` | 0.76 | 0.26 x 0.3 x 0.78 | 1891 / 318 | 0.158 |
| `round_air_rocket` | 1.3 | 0.22 x 0.22 x 1.32 | 696 / 212 | 0.067 |
| `round_air_rocket_tip` | 0.26 | 0.11 x 0.11 x 0.26 | 154 / 58 | 0.0 |
| `round_air_belt` | 0.92 | 0.41 x 0.12 x 1 | 1940 / 386 | 0.0 |
| `round_clinker` | 0.2 | 0.2 x 0.17 x 0.22 | 254 | 0.0 |
<!-- /tables -->
