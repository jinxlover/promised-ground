# v0.3.10 art: the aircraft (Sparrow, Billygoat, Lifter Mach 1) and what they drop

Branch `upstairs/v0310-art-air`, worktree `E:/Dirtside-data/wt/v0310-art-air`. Register: GAME_BIBLE 8.55. Work files and review sheets: `E:/Dirtside-data/v0310-art/air`.
No code was touched but `tools/blender/check_assets.py` (the aircraft's budgets). No game run.

## For the code tracks: nine things to know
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
7. **Door guns and doors (Lifter Mach 1).** The gun stands on a short arm (`door_arm_l`, `door_arm_r`). At rest it is **stowed**: swung in, pointing back along the hold, and the doors can shut.
   Order: door all the way back (2.18), arm out, fire; arm in, door shut. `door_guns` in the sidecar has both poses. `door_turn_l` and `_r` are now counted **from the arm** (0 = straight
   on from it), so with the arm out the gun's angle from the nose is arm + turn. The right arm is a file of its own (`lifter_gun_arm_r`). The Billygoat has no doors and no arm: its
   `door_turn` is still 90 straight out, and as one man serves both guns its `door_guns` says how the other one stands: pointed 45 down, or its grips are in his back.
8. **Door guns and our own fans.** The rings tilt into the door guns' way. `gun_limits` in both sidecars says what is clear at each tilt: inside `turn` at any lift, or at `lift` and under at any
   turn. On the Billygoat with its arms at -45 that is a turn of 30 to 65, or a lift of -25 and under; from -30 down everything is clear at every tilt. On the Lifter Mach 1 a lift of 0 and
   under is always clear. With ropes down its guns also stay inside `ropes_down`.
9. **The winch's wire** is a piece now: `lifter_cable`, drawn at `cable.at`, its Y scaled by the hook's slide over 8 m (as the ropes are). With the ramp at 63 the hook comes down 1.6 m to it.
   To let it further down, in the air only, hang the ramp to 120 first: that takes it out of the hook's way.

Far off (third level) the hull, the arms, the fans, the flaps and the wheels are enough: leave out doors, lamps, guns and glass.

## Choices made
- **The Lifter Mach 1's arms tilt too** (35 degrees ahead). The plan has only its fans moving; without a tilt nothing would pull it along.
- **The medics' mark is theirs of v0.3.9:** white square, orange open hand. No cross, and no red: the order for this job said "red cross-free", and the hand our medics wear is orange.
- **Two kinds of leg became one:** the Sparrow's three legs and three wheels are one file each. The main legs fold ahead, the nose leg back, and all three tyres stand out below.
- **The Billygoat's doorways have no doors,** only a rolled curtain: its gunners stand there all the time.
- **The Billygoat's rockets stand on its shoulders,** six in a box each side, not on the arms as the plan says: the arms tilt with the fans, so a pod there would point at the sky whenever it
  hovers. From up here nothing that moves on it ever crosses a rocket's way. `rocket_slots` moved with them.
- **The hurt hulls** are as fine as the whole ones (2048, up to 26k triangles near, the same middle and far levels) because that is the state looked at from near. Their left and right have skin of
  their own. The holes are cut through the real plates; none lies on a pane or where a door slides. **The wrecks** stay at 1024.
- **The thrown pieces** may have 4k triangles (`check_assets.py`): an engine or a ring with its fan is as big as a truck, and few fly at a time. The Sparrow's engine is the same one that lies by its wreck.
- Left and right of every hull share one part of the picture, so dirt is the same on both sides. That nearly doubles how sharp it is. Chamfers lie in the margin of the plate they belong to and the rings are rolled off flat, which gave the Lifter Mach 1 about 105
  texels a metre on its nose, sides, doors, belly and hold floor (it had 73).
- **Ropes** are eight metres with a knot every half metre. While one runs out, squeeze it along its length; its weight (`lifter_rope_end`) is drawn unsqueezed at its foot.

## Icons and cards
Cards: `card.make.sparrow`, `.billygoat`, `.lifter_mach_1`, by the rules' names for them. Icons
(`tools/icons/v012/v0310air.py`): `craft.sparrow`, `.billygoat`, `.lifter`, `.home`, `.loading`, `.ready`, `.keep_up`, `.medics`; `call.strike`, `.cover`, `.lift`; `load.cannon`, `.bombs`,
`.small_bombs`, `.fire_bombs`, `.smoke`, `.rockets`, `.big_bomb`, `.ship`, `.crew`; `lift.land`, `lift.ropes`; and the five pieces of research that had none: `flying`, `lifters`, `gunships`,
`heavy_bombs`, `ground_crews` (without them `make_icons.py` refuses to make the sheet). The sheet was made once more on top of main: every name of both is on it.

## Left
- **The ship's bombing craft** (`flight_craft`, 402 triangles) is not remade: it was not in this job. `air_kit.py` would do it.
- The crews' dress and who sits where are other tracks'. Every place in the sidecars fits the men's clips (see "The men fit").
- A door gunner walks round with his gun. Clear of everything: on the Lifter Mach 1 70 degrees toward the nose and 25 toward the tail, on the Billygoat 70 and 30. Further toward
  the tail he is in the wall or the bench ahead of the door: hold him there.
- Who hangs the low stretcher brushes the Lifter Mach 1's roof with his helmet for a moment as he stands up (under 1 cm).
- A seated soldier's pack is pressed up to 8 cm into the seat's back (it doesn't come out behind). A labourer has no pack.
- Nothing here was seen in the game. In Blender it was coloured by the game's own sums (`air_kit.show_material`, after `crowd.frag`).

Not modelled here: the airstrip and hangar (field track), the crews' clothes and clips, the cannon shell (a tracer needs no model).

## After the review (12 December 2026)
All eleven points were right, and all are mended: none was turned down.

| Point | What was done |
|---|---|
| Lifter Mach 1's guns through its shut doors | A swing arm, a stowed pose, the rule in the sidecar. Doors shut, guns stowed: no crossings (157 and 155 before) |
| Billygoat's rockets through its door guns | Boxes on the shoulders. Lines forward from all twelve tubes, at every door gun, chin gun and fan angle: none blocked |
| Door guns into our own fans | `gun_limits` by the arm's tilt, for both craft |
| The hook on nothing | `lifter_cable`; and the ramp can hang down, because the old hook would have come down through it |
| Hurt hulls like toys | Ragged holes through real plate, short bent leaves, frames and pipes behind, scorched iron with a soft edge, black drawn back, 2048 |
| Parts floating over the wreck | The shell bends with what is bolted to it, then every loose solid is brought back to it or dropped on the ground. All three wrecks |
| Loose bits by the thrown engine | Every thrown piece is one body. The engine is torn open: casing, blades, burner cans, pipes, shaft |
| Hole at the Sparrow's canopy | The cut in the hull now ends 3 to 5 cm inside the hood's foot all round |
| Plain bellies | Bolted plates, strakes, leg plates, hatches, drains, rings, scrapes, dried mud on all three |
| Soft Lifter Mach 1 | See "Choices made" |
| The black hand on `craft.medics` | The same orange hand as `mark.medic` |

The door guns' shield is 8 cm lower on both craft: lifted, it went into the Billygoat's hump.

## The men fit (second correction, 12 December 2026)
Asked by the clips' track (`v0310-clips.md`, "Asked of the model tracks"). Our soldier and our labourer were posed by the game's own clips and stood in every place of the finished files;
whatever crossed them was listed and moved. Nothing crosses them now but what they hold, sit on or lean on.

| Where | Was | Now |
|---|---|---|
| Billygoat, over the door gunner | The gearbox block hung into the cabin to 1.16 over the floor | It ends inside the roof's plate. Free to the ceiling, 1.38; his helmet reaches 1.23 |
| Billygoat, pilot and gunner | Roof 1.30 to 1.37 over their floors at their helmets (1.41, 1.38) | The roof is cut 3 cm thinner inside, the floors are 10 and 2.5 cm lower, the gunner sits 14 cm further back: 6 cm free over the pilot, 2.4 over the gunner |
| Billygoat, the gun he is not at | Its grips in his back | Points 45 down at rest |
| Sparrow, the lever | 0.08 ahead of the seat | 0.26 ahead, 0.33 left: in his fist, both seats |
| Sparrow, the hood | Helmets 1 to 2 cm into it, boots 4 cm into the floor | Both floors 4 to 5 cm lower and level: 3 cm free |
| Lifter Mach 1, rack ends | Benches from -1.16 to -4.22: shins, a rib, the wall and a lamp through the men | Benches from -1.57 to -3.83. **Seats are now three a side ahead of the doors and three behind**, so with stretchers hung the first six sit, as `craft.json` has it |
| Lifter Mach 1, racks | 0.86 from the middle: their elbows went 6 cm into the wall | 0.66. Their arms stand at the benches' ends; the high rack hangs in a strap on its inner side, as a man bows his head there |
| Lifter Mach 1, door guns | The gun's post stood where the gunner's left leg is | The post is on the sill, 0.32 ahead of the gun; the arm goes slantwise and lies lower. Out, the gun stands exactly where it did |
| Lifter Mach 1, the mate's lever | On his right | On his left, as the pilot's |
| All seats, all sticks | Hips through the bucket's sides, the stick through the left shin | Buckets 14 cm wider, the stick's foot 3 cm to the right |
| Grips against the clips | Lifter Mach 1 0.965 up, gunner 0.42 behind and 6 cm aside; Billygoat 0.865, 0.32 behind | 0.965 and 0.865, **0.40 behind and in line**, from the guns' own numbers (`air_parts.GRIPS`, `STANDS`) |

From outside nothing else changed. All three were built and painted again whole, as the pieces of one aircraft share one picture. Pictures: `E:/Dirtside-data/v0310-art/air/sheets/men_*.png`.

## Checks
- `python tools/blender/check_assets.py`: every aircraft and load file passes. The failures left in it are older (the Ox, the first-person lasers, the ridge pieces, the total for
  textures, now 3.5 GB by its sum where the limit it knows is 0.8; the aircraft are about 0.3 of it).
- Doors, guns, arms, fans, rockets, hook and ramp were turned through their ranges and the finished files looked at for crossings; every wreck and thrown piece for loose parts: none.
- Joined with main on 13 December: `make_icons.py` ran clean, every name of both sheets is there; every file this branch names in `release_needs.txt` exists; Release build 0 errors, the 18 old
  warnings. No C# was changed here and no crash check was run.

## For whoever makes the next one (put these in DEV_NOTES when the branches join)
- `air_break.py` breaks any craft: `pierce` tears a hole through the real plates, `jag` snaps a wing off, `soften` before bending a burnt shell (or the small parts come off it), `settle` after,
  `one_body` and `heal` for thrown pieces.
- A map texel that is half paint must be dark first: `crowd.frag` mixes by Diffuse's alpha, and the paint's neutral grey shows as a pale ring round every burn if colour and alpha fade together.
- Chamfers a texel wide eat the whole picture as islands of their own: `fold_slivers` lays them on their plate's edge. Rings lay out their own picture in `air_parts.ring`.
- Stand men posed by the game's clips in every place before painting: `E:/Dirtside-data/v0310-art/air/work/men/fit.py` lists every part that crosses a man, and takes pictures cut open.
- Never hang a gun in a doorway, a pod behind a gun or a hook over a ramp without turning everything through its whole range once and looking for crossings. All of ours had one.

## Tables (written from the files by `E:/Dirtside-data/v0310-art/air/work/tables.py`)
<!-- tables -->
### Sparrow: 12.0 m long, 10.5 m across, 3.8 m tall

| File | Size x, y, z (m) | Triangles a level | Set |
|---|---|---|---|
| `debris_sparrow_engine` | 3.3 x 1.52 x 2.37 | 3783 / 828 | sparrow_wreck |
| `debris_sparrow_wing` | 3.1 x 0.6 x 3.6 | 2337 / 873 | sparrow_wreck |
| `sparrow_brake_l` | 1.15 x 0.54 x 0.18 | 626 / 115 / 23 | sparrow_hull |
| `sparrow_brake_r` | 1.15 x 0.54 x 0.18 | 626 / 115 / 23 | sparrow_hull |
| `sparrow_clinker` | 0.48 x 0.11 x 0.29 | 82 / 38 | sparrow_hull |
| `sparrow_door_l` | 2.2 x 0.07 x 0.37 | 245 / 96 / 22 | sparrow_hull |
| `sparrow_door_r` | 2.2 x 0.07 x 0.37 | 245 / 96 / 22 | sparrow_hull |
| `sparrow_flap_l` | 0.56 x 0.31 x 4.1 | 68 | sparrow_hull |
| `sparrow_flap_r` | 0.56 x 0.31 x 4.1 | 68 | sparrow_hull |
| `sparrow_glass` | 2.38 x 0.24 x 1.03 | 60 | sparrow_hull |
| `sparrow_hull` | 12 x 2.99 x 10.49 | 19194 / 5044 / 703 | its own |
| `sparrow_hull_damaged` | 12 x 2.94 x 10.49 | 16941 / 4807 / 766 | its own |
| `sparrow_leg` | 0.4 x 0.91 x 0.58 | 642 / 252 / 47 | sparrow_hull |
| `sparrow_wheel` | 0.88 x 0.88 x 0.36 | 1372 / 270 / 48 | sparrow_hull |
| `sparrow_wreck` | 11.81 x 2.8 x 11.61 | 15932 / 4848 / 726 | its own |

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
| `crew` | (2.62, 1.38, -0), face (1, 0, 0), seat 0.43; (1.46, 1.45, -0), face (1, 0, 0), seat 0.43 |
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
| `billygoat_door_gun` | 1.57 x 0.47 x 0.72 | 1777 / 349 / 84 | billygoat_hull |
| `billygoat_fan_l` | 2.79 x 0.38 x 2.86 | 986 / 368 / 86 | billygoat_hull |
| `billygoat_fan_r` | 2.79 x 0.38 x 2.86 | 986 / 368 / 86 | billygoat_hull |
| `billygoat_glass` | 2.46 x 1.53 x 1.26 | 104 | billygoat_hull |
| `billygoat_gun` | 1.8 x 0.37 x 0.26 | 726 / 232 / 35 | billygoat_hull |
| `billygoat_hull` | 10.46 x 3.4 x 3.05 | 16092 / 4850 / 705 | its own |
| `billygoat_hull_damaged` | 10.46 x 3.4 x 3.05 | 19482 / 4791 / 761 | its own |
| `billygoat_lamp` | 0.28 x 0.42 x 0.37 | 480 / 174 / 28 | billygoat_hull |
| `billygoat_turret` | 0.56 x 0.4 x 0.56 | 396 / 163 / 38 | billygoat_hull |
| `billygoat_wreck` | 11.12 x 2.9 x 11.75 | 16489 / 4828 / 740 | its own |
| `debris_billygoat_ring` | 3.21 x 1.04 x 3.56 | 3782 / 873 | billygoat_wreck |
| `debris_billygoat_tail` | 2.9 x 2.17 x 3.19 | 1579 / 873 | billygoat_wreck |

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
| door_turn_l | none (a turn only) | (0.78, 1.8, -0.56), hull | Y (up) | 30 to 125 deg, rest 90 | the left door's gun turns: 90 straight out to the left; see gun_limits when the fans are tilted, and door_guns |
| door_gun_l | `billygoat_door_gun` | (0, 0, 0), door_turn_l | Z (right) | -60 to 15 deg, rest -12 | and lifts |
| door_turn_r | none (a turn only) | (0.78, 1.8, 0.56), hull | Y (up) | -125 to -30 deg, rest -90 | the right door's gun: -90 straight out to the right; see gun_limits and door_guns |
| door_gun_r | `billygoat_door_gun` | (0, 0, 0), door_turn_r | Z (right) | -60 to 15 deg, rest -45 | the same file |
| clinker | `billygoat_clinker` | (-2.95, 1.215, -0), hull | Z (right) | 0 to 65 deg | the flap under the tail drops open |

| Place | Where (game axes) |
|---|---|
| `muzzle` | on gun, (1.44, 0, 0) |
| `door_muzzle` | on door_gun_l; door_gun_r, (1.12, 0.052, 0) |
| `rocket_slots` | (0.87, 3.287, -0.864); (0.87, 3.287, 0.864); (0.87, 3.287, -0.7); (0.87, 3.287, 0.7); (0.87, 3.287, -0.536); (0.87, 3.287, 0.536); (0.87, 3.123, -0.864); (0.87, 3.123, 0.864); (0.87, 3.123, -0.7); (0.87, 3.123, 0.7); (0.87, 3.123, -0.536); (0.87, 3.123, 0.536) |
| `door_guns` | at_left door_turn_l 90, door_gun_l -12, door_turn_r -90, door_gun_r -45, at_right door_turn_l 90, door_gun_l -45, door_turn_r -90, door_gun_r -12 |
| `gun_limits` | rows arm (0, 12), turn (30, 60), lift -5; arm (-10, 0), turn (30, 60), lift -5; arm (-20, -10), turn (30, 60), lift -10; arm (-30, -20), turn (30, 60), lift -15; arm (-40, -30), turn (30, 65), lift -20; arm (-50, -40), turn (30, 65), lift -25; arm (-60, -50), turn (30, 70), lift -25; arm (-70, -60), turn (30, 75), lift -30; arm (-80, -70), turn (30, 80), lift -30 |
| `crew` | (1.95, 1.1, -0), face (1, 0, 0), seat 0.43; (2.88, 0.955, -0), face (1, 0, 0), seat 0.43; (0.78, 1.04, 0.2575), face (0, 0, -1), kneels True; (0.78, 1.04, -0.2575), face (0, 0, 1), kneels True |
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
| `debris_lifter_ring` | 3.39 x 1.04 x 4.03 | 3651 / 872 | lifter_wreck |
| `debris_lifter_tail` | 2.28 x 1.9 x 4.43 | 2312 / 873 | lifter_wreck |
| `lifter_arm_l` | 3.4 x 0.72 x 4.02 | 1845 / 678 / 135 | lifter_hull |
| `lifter_arm_r` | 3.4 x 0.72 x 4.02 | 1845 / 678 / 135 | lifter_hull |
| `lifter_cable` | 0.03 x 8 x 0.03 | 584 / 96 / 22 | lifter_hull |
| `lifter_clinker` | 0.44 x 0.04 x 0.32 | 66 / 40 | lifter_hull |
| `lifter_door_gun` | 1.57 x 0.47 x 0.72 | 1776 / 349 / 84 | lifter_hull |
| `lifter_door_l` | 2.26 x 1.96 x 0.11 | 314 / 106 / 22 | lifter_hull |
| `lifter_door_r` | 2.26 x 1.96 x 0.11 | 314 / 106 / 22 | lifter_hull |
| `lifter_fan_l` | 2.99 x 0.38 x 2.74 | 888 / 252 / 63 | lifter_hull |
| `lifter_fan_r` | 2.99 x 0.38 x 2.74 | 888 / 252 / 64 | lifter_hull |
| `lifter_glass` | 10.62 x 1.27 x 2.78 | 412 / 116 | lifter_hull |
| `lifter_gun_arm` | 0.41 x 0.29 x 0.45 | 279 / 86 / 21 | lifter_hull |
| `lifter_gun_arm_r` | 0.41 x 0.29 x 0.45 | 279 / 86 / 21 | lifter_hull |
| `lifter_hook` | 0.11 x 0.48 x 0.22 | 298 / 134 | lifter_hull |
| `lifter_hull` | 15.34 x 4.2 x 4.28 | 28276 / 6011 / 985 | its own |
| `lifter_hull_damaged` | 15.02 x 4.2 x 4.33 | 25596 / 5875 / 956 | its own |
| `lifter_ramp` | 1.76 x 1.67 x 2.06 | 1295 / 251 / 29 | lifter_hull |
| `lifter_rope` | 0.11 x 7.98 x 0.11 | 1160 / 406 / 22 | lifter_hull |
| `lifter_rope_end` | 0.11 x 0.39 x 0.11 | 211 / 76 | lifter_hull |
| `lifter_winch` | 0.4 x 0.4 x 0.7 | 1204 / 164 / 38 | lifter_hull |
| `lifter_wreck` | 15.89 x 3.22 x 14.65 | 23278 / 5726 / 1033 | its own |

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
| ramp | `lifter_ramp` | (-5.32, 0.74, -0), hull | Z (right) | 0 to 120 deg | 0 shut; 44 level; 63 its lip on the ground. 120 only in the air: it hangs down out of the hook's way |
| winch | `lifter_winch` | (4.02, 1.34, -0), hull | Z (right) | 0 to 360 deg | turns as the cable runs: 0.14 m of radius |
| hook | `lifter_hook` | (-6.3, 2.56, -0), hull | slides (0, -1, 0) | 0 to 8 m | comes down (metres) on the cable from the rail's end over the ramp: 1.6 with the ramp at 63; further only in the air with the ramp at 120 |
| clinker | `lifter_clinker` | (-4.35, 0.575, -0), hull | Z (right) | 0 to 65 deg | the flap in the belly drops open |
| door_arm_l | `lifter_gun_arm` | (0.88, 1.66, -1.2), hull | Y (up) | 180 to 90 deg, rest 180 | the left gun's arm: 180 stowed (the gun inside the door, along the hold), 90 swung out into the doorway |
| door_turn_l | none (a turn only) | (0.28, 0, -0.32), door_arm_l | Y (up) | -70 to 70 deg | the left gun turns on its arm's end: 0 straight out to the left with the arm out, straight back along the hold with it stowed; positive toward the tail |
| door_gun_l | `lifter_door_gun` | (0, 0, -0), door_turn_l | Z (right) | -60 to 15 deg | and lifts |
| door_arm_r | `lifter_gun_arm_r` | (0.88, 1.66, 1.2), hull | Y (up) | -180 to -90 deg, rest -180 | the right gun's arm: -180 stowed, -90 swung out |
| door_turn_r | none (a turn only) | (0.28, 0, 0.32), door_arm_r | Y (up) | -70 to 70 deg | the right gun turns: 0 straight out with the arm out, negative toward the tail |
| door_gun_r | `lifter_door_gun` | (0, 0, -0), door_turn_r | Z (right) | -60 to 15 deg | the same file |

| Place | Where (game axes) |
|---|---|
| `door_muzzle` | on door_gun_l; door_gun_r, (1.12, 0.052, 0) |
| `ropes` | (0.3, 2.86, -1.96); (-0.74, 2.86, -1.96); (0.3, 2.86, 1.96); (-0.74, 2.86, 1.96) |
| `cable` | piece lifter_cable, (-6.3, 2.6, -0), long 8.0, hook hook |
| `door_guns` | stow door_arm_l 180, door_turn_l 0, door_gun_l 0, door_arm_r -180, door_turn_r 0, door_gun_r 0, out door_arm_l 90, door_turn_l 0, door_gun_l -12, door_arm_r -90, door_turn_r 0, door_gun_r -12 |
| `gun_limits` | rows arm (-35, 10), turn (-30, 30), lift 0, ropes_down (-70, 10) |
| `seats` | (3.4, 0.8, -0.93), face (0, 0, 1), seat 0.44; (3.4, 0.8, 0.93), face (0, 0, -1), seat 0.44; (2.6, 0.8, -0.93), face (0, 0, 1), seat 0.44; (2.6, 0.8, 0.93), face (0, 0, -1), seat 0.44; (1.8, 0.8, -0.93), face (0, 0, 1), seat 0.44; (1.8, 0.8, 0.93), face (0, 0, -1), seat 0.44; (-1.95, 0.8, -0.93), face (0, 0, 1), seat 0.44; (-1.95, 0.8, 0.93), face (0, 0, -1), seat 0.44; (-2.7, 0.8, -0.93), face (0, 0, 1), seat 0.44; (-2.7, 0.8, 0.93), face (0, 0, -1), seat 0.44; (-3.45, 0.8, -0.93), face (0, 0, 1), seat 0.44; (-3.45, 0.8, 0.93), face (0, 0, -1), seat 0.44 |
| `stretchers` | (-2.7, 1.32, -0.66), along (1, 0, 0); (-2.7, 1.32, 0.66), along (1, 0, 0); (-2.7, 2.04, -0.66), along (1, 0, 0); (-2.7, 2.04, 0.66), along (1, 0, 0) |
| `crates` | (-3.35, 0.83, 0); (-0.2, 0.83, 0) |
| `crew` | (5.45, 1.02, -0.52), face (1, 0, 0), seat 0.43; (0.56, 0.8, -0.6625), face (0, 0, -1), kneels False; (0.56, 0.8, 0.6625), face (0, 0, 1), kneels False; (5.45, 1.02, 0.52), face (1, 0, 0), seat 0.43 |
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
