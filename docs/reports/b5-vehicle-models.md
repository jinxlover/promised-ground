# b5-vehicle-models (Build 5, wave 1, art track): the truck, the Sower, the Plough

Status (5 Dec 2026): round 1 made, exported and rendered for all three. **Nothing is approved; only the owner approves.**
The lead shows the renders; the art branch waits for the owner's yes.

## Where things are
- Scripts (branch `track/b5-vehicle-models`, worktree `E:/Dirtside-data/wt/b5-vehicle-models`): `tools/blender/vehicle_kit.py` (new; helpers copied out of `build_ox.py`, which is untouched), `tools/blender/build_truck.py` (rewritten: the truck and the Sower), `tools/blender/build_plough.py` (new), `tools/blender/check_assets.py` (variant check, see Checks).
- Art (branch `art/b5-vehicles`, worktree `E:/Dirtside-data/wt/b5-vehicle-models-art`; the scripts are merged in too): 17 GLBs, their `.body.json`, `truck.vehicle.json`, `sower.vehicle.json`, `plough.vehicle.json`, their maps in `assets/textures/models/<file>/body/`, and `tests/Dirtside.Tests/VehicleModelsTests.cs`.
- Renders: `E:/Dirtside-data/build5-prep/truck-renders/` (truck_r1_*, sower_r1_*) and `E:/Dirtside-data/build5-prep/plough-renders/` (plough_r1_*), each with `OWNER_LOOP.md` (round 1 listed; the lead writes the owner's words). Drafts (round 0) live in `E:/Dirtside-data/blender/previews/b5` and are never shown as a round.
- How to run: set `DIRTSIDE_ASSETS_ROOT=E:/Dirtside-data/wt/b5-vehicle-models-art`, then `python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_truck.py -- build truck|sower` or `-- render <round> truck|sower`, and `build_plough.py -- build` or `-- render <round>`. Renders refuse to overwrite an earlier round.

## Done
- **The truck (item 7)**, our Mule, to scale: 7.2 x 2.5 m, 3.05 m over the tarp. High blunt nose with no grille, six disc wheels, half-doors, two small panes under iron shutters, coal-gas drum behind the cab, orange plate on the roof, black bolted plates. Bed 3.8 x 2.3 m, floor 1.40; two benches (left 6, right 5, the sergeant last on the right by the back) sized for our 1.85 m soldiers (renders show 11 seated stand-ins fitting). Five hoops; the tarp over them takes the scheme's **coat** (mask red, cloth roughness, woven normal map), sides down and tied, front closed, back flap rolled up and open. No cut-away. Three files: `truck` (repaired), `truck_damaged` (right fender and door bent, holes in cab and bed side, a shutter hanging, front right tyre flat, tarp torn with a hanging flap, soot on the right), `truck_wreck` (burnt black and rust, no glass, doors off, one hoop gone and the rest bent, rags of tarp, benches charred and broken, on its rims 0.23 m lower; unpainted). No MG gun truck.
- **The Sower (item 20)** on the same chassis: 16 rockets in two decks of eight open troughs (the upper deck's sheet shields the lower) on a turntable mount on the bed behind the cab, **pointing forward over the cab**, raised by screw jacks 0-50 degrees (travel 6). Back-blast out behind over an iron blast floor; a slatted iron blast shield over the cab and a plate behind it; two stabiliser legs at the back (fold forward under the bed); the band round the rack's mouth is the scheme's **band**, not fixed orange. Rockets dark, stubby, ring-finned, fat-nosed: one model drawn per loaded slot (16 slots in firing order in the sidecar). Files: `sower_hull`, `sower_hull_damaged`, `sower_wreck` (one file, the rack slumped), pieces `sower_mount` (Turret), `sower_rack` (Gun), `sower_legs`, `sower_rocket`.
- **The Plough (item 35)**, remade: tracks, a turning deck with a squared cab (slits under iron lids, overhanging roof with the orange plate), engine house, counterweight with its white number, coal drum, timber rack; a 5.8 m bent boom (white: panel), a 3.0 m stick (black: plates, a band at its pin), a 1.24 m toothed scoop (six pale teeth), a rear blade (looks and steadying). Pieces with pivots, each a crowd kind: `plough_hull`, `plough_cab` (slew), `plough_boom`, `plough_stick`, `plough_bucket`, `plough_blade`. `plough.vehicle.json` holds the `chain` (piece, parent, at, axis, min, max), the two lengths, the scoop's `tip`, the stowed pose and the `dig_cycle` keys (reach, bite, scoop, lift, swing, dump: tip position, curl, slew, and the two-link answer). Spoil is dumped 90 degrees to the base side (renders show the bank behind the trench, toward base). `plough_wreck`: burnt, links gone, the arm slumped. No damaged model (damage is scorch, the picture's job).
- **Sidecars**: each lists `variants` (repaired, damaged, wreck; the Plough repaired and wreck) and `bands` naming the data keys (`war.json vehicleLooks.damagedBelow`, `vehicleLooks.wreckAt`), pieces and pivots, seats (truck: 11 bench seats with facing, driver, mate), exits, the load box, smoke point, exhausts, contacts, wheels (with the damaged and wreck radii and the wreck's drop), collision boxes, paint channels. The Sower and Plough hulls also keep the Ox's `Turret`/`Gun` keys, so today's `CrowdKind.Ride` already hangs the mount and rack on `sower_hull`, and the cab and boom on `plough_hull` (the test shows it).
- **Replaced, and why**: the old `build_truck.py` and `truck.glb` were WinterLine's 1944 GMC CCKW copy, which cannot ship as ours. Its six texture sets under `assets/textures/models/truck/` (bed, burnt_bed, burnt_body, canvas, cargo, wheel) are removed on the art branch (nothing else used them; the `debris_truck_*` pieces keep their own sets and still pass).

## Budgets and VRAM
- Triangles, LOD0 / LOD1: truck 11.2k / 5.5k, truck_damaged 11.9k / 5.5k, truck_wreck 5.6k / 3.9k (plan 22k / 6k, wreck 16k / 5k). Sower hull 7.5k / 4.0k, damaged 8.1k / 4.0k, wreck 8.0k / 4.6k, mount 0.5k, rack 1.2k, legs 0.15k, rocket 0.44k / 0.13k: a loaded Sower is 16.5k at LOD0. The whole Plough 6.4k / 4.2k (plan about 21k / 7k), its wreck 6.0k / 4.0k.
- **VRAM line**: the truck, Sower and Plough add **257 MB** of maps (16 sets at 1024, the rocket at 256; one size because the crowd's paint masks are one texture array). Removing the old truck's six sets frees about 375 MB, so the whole-game estimate on the art branch is **1.60 GB** (limit 0.8 GB; it was already failing before this track).

## Checks (crash checks only; each seen failing once)
- `python tools/blender/check_assets.py --only truck,sower,plough` (art worktree): 17 assets, 0 failing. New in the checker: every vehicle sidecar's `variants` and `pieces` must exist (.glb and .body.json), each non-repaired variant needs its health band, a `chain` may name only its own pieces; a truck variant may share its family's sidecar; the crowd-drawn truck has no texel floor (as the Ox); `--only` checks one family (the whole-game VRAM total is then a note with the family's share). **Broken once**: `truck_damaged.glb` moved away gave "FAIL variants truck.vehicle.json: variant damaged: truck_damaged.glb is missing", 1 failing; put back, 0 failing. `--selftest` passes, with four new cases (missing variant, missing piece, a chain naming a piece it has not, a wreck without a band), each caught.
- `VehicleModelsTests` (art branch): every variant and piece of the three families loads through `CrowdKind.Load` from its files with no "BROKEN" line, two LODs; the hulls bring their two riding pieces; each sidecar reads through `VehicleSpec.Load`. 3 passed. **Broken once**: `sower_rack.glb` moved away, 1 failed; put back, 3 passed.
- The solution builds with 0 errors; the new test file adds no warnings.

## Joint files and others' files
- No joint file touched (View.cs, Orders.cs, WarView.cs, PlayPart.cs). `tools/blender/check_assets.py` (C0's) changed as above.

## Could not do / left for others
- Wiring belongs to vehicles-wire (W4) and plough (W4): picking the variant by health, drawing the chain pieces (stick, bucket, blade), the legs and the loaded rockets, posing the arm from the dig cycle. Today's `CrowdPieces` draws two pieces only.
- The detail is a shape round's; later rounds follow the owner's words, lit with the approved planet look.
- Nothing was rendered in the game (the rule); the renders are Blender's preview of what `crowd.frag` does with the masks.

## Please try (the owner, on the renders)
1. Truck: `truck_r1_front34`, `rear34`, `rear_men`, `side`: does it read as our army truck, to scale with the man? Does the tarp feel right? It takes your coat colour (dark grey in Registry Issue).
2. `truck_r1_seated_fit34` and `seated_fit_top`: 11 seated (the roof cut in the picture only). `truck_r1_states`, `damaged_close`, `wreck_close`: are the three states clear?
3. Sower: `sower_r1_front34_travel`, `front34_firing`, `side_firing`, `rear34_firing`, `rack_close`, `states`: does it look fun to use? Rack over the cab, legs down, 6 of 16 fired.
4. Plough: `plough_r1_front34`, `side`, `reach`, `cycle` (six poses), `dig_scene` (spoil bank toward base), `wreck`.
5. `*_rtscam` and `*_rtscam_zoom`: do all three read at the game's camera?

## Questions for the owner
1. **The Plough's stick colour.** You said "white boom and black stick". I put the stick on the scheme's plates (black in Registry Issue). C0's note put it on accent, which is orange in Registry Issue. Default kept: black (plates). One line to change (`STICK_ZONE`).
2. **"Spoil at the back, toward base."** Read as: behind the trench on the base side (a parados), the arm swinging 90 degrees to that side to dump. Not behind the machine itself.
3. **"Sides stay down"** (truck): read as the tarp's sides hanging down and tied, closed; only the back flap open.
4. **The Sower's legs** fold forward under the bed; its blast shield is fixed over the cab (always up, no moving part). Say if you want the shield to rise before firing.
5. Branch note for the lead: the brief's setup line named the script branch `art/b5-vehicle-models`; I followed the main brief (`track/b5-vehicle-models` for scripts, `art/b5-vehicles` for art).

## Review (5 Dec 2026, adversarial pass)
Read against the owner's notes, W, Z5 item 20, AD and their checks; looked at the round 1 renders. The owner's asks are all there in full
(truck to scale with 11 seats, back flap open, sides down, no cut-away, coat-coloured tarp, three states, no gun truck; the Sower's 16
rockets over the cab with shield, legs, band colour and both rack poses; the Plough's arm, scoop, pivots, back blade, spoil toward base, wreck).
Fixed:
1. **check_assets.py crashed** (AttributeError) on any sidecar whose `pieces` is a list, which the Build 4 truck's is: on the scripts branch
   (joined before the art) the whole check died. Sidecars without `variants` are now skipped; malformed ones are reported, not crashed on
   (new selftest case). Shown: the old function crashes on `track/b5-vehicle-models`'s assets; the new one passes; selftest passes.
2. **The Sower's sidecar said the rockets clear the cab "at every pitch from 0"; they don't.** Worked out from the model, the lower deck
   hits the plate behind the cab below about 6.7 degrees (the travel rest is 6). `build_truck.py` now computes `gun_pitch.fire_least`
   (8 degrees, one to spare) and the art sidecar carries it. vehicles-wire / sower: never let a salvo leave below it.
Checks after the fix: `check_assets.py --only truck,sower,plough` on the art branch 17 assets, 0 failing; `--selftest` passed.
Left as they were (choices already asked above): stick on plates (black), spoil behind the trench toward base, fixed shield.
