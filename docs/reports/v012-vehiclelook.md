# v0.1.2 track vehiclelook (wave 4)

Branch `track/v012-vehiclelook`, worktree `E:/Dirtside-data/wt/v012-vehiclelook`, cut from `v012` after the Wave 3 join (07617cb).
Plans: B12 2.8 (the picture), B4 stand-in 1 (the howitzer tank), the Ox's damaged model and wreck; notes "Vehicles feel real" and "Howitzer tank".

## Status
Done. 5 crash checks pass (`tests/Dirtside.Tests/VehicleLookTests.cs`, 4 s), each seen failing once. Release build: 0 errors, no new warnings (55 before, 55 after).

## Done
- **Vehicles ride their springs** (picture only; maths in `Crowd/CrowdRide.cs`, wiring in `Crowd/CrowdRiding.cs`).
  - Each transport or Sower wheel, and each road wheel of each track (Ox, howitzer tank, Construction Vehicle), asks the ground under it every tick (every fourth when not drawn). Each sits on its own spring and damper.
  - The hull heaves, pitches and rolls. It squats pulling away, dives braking and leans out of bends. A wheel dropping off or hitting a lip jolts it.
  - A wheel off the ground holds nothing up, so a tank's nose dips over a trench and comes back up (it asks `sim.Ground`, trenches included).
  - The hull's height and up go where every body's do, so **riders rock with it**. **Headlamps ride it**: PlacesPart reads the drawn hull, with lamp points from the sidecars.
- **Guns stay true:** turrets, the Sower's rack and its rockets are laid from the ground's plane under the hull, not from the bouncing hull. The Plough's arm rides its hull.
- **Wheels as pieces:**
  - The truck and the Sower lost their baked wheels. One wheel model (and a flat one) is drawn at each wheel, up or down by its spring.
  - Each wheel spins by the distance its side ran (the outer side further in a bend, faster with Slip). The front two turn by `BodyView.Steer`.
  - The damaged model's front right is the flat one, lower, with its flat spot kept down. `MostPieces` is 10.
- **Tracks run:**
  - The links of the Ox, the howitzer tank and the Construction Vehicle lie on two strips of their hull's texture (`tools/blender/vehicle_tracks.py`).
  - Each side's run, in links, goes to `crowd.vert` in the hull's Age bits 18-31, and the strip slides.
  - CrowdPass adds two rows per tracked kind after the paint schemes, pushed as glow.w. The Ox's deck-gun lead still slides as before.
- **Dust, mud, splash, spray, exhaust** (`Effects/VehicleKicks.cs`, one line in EffectsPart):
  - dust off dry ground, by speed;
  - clods of mud off soft ground, by speed and slip;
  - a red or purple splash through blood and juice (mud at gore Off);
  - white spray through water;
  - exhaust from the sidecar pipes, thicker under load.
  - One shared budget a tick. The numbers are in planet.json look `kicks`, with the settings group "Vehicle dust and smoke".
- **The howitzer tank's real model** (`tools/blender/build_howitzer_tank.py`):
  - Hull: tracked, 7.2 x 3.4 m, five double road wheels a side under skirts, the orange plate on the nose, lamps and exhausts. A rack of twelve shells and two seats on the back deck.
  - Turret: square and open at the back, with a short roof over the front only and the orange roof plate on it.
  - Gun: the pit's howitzer (breech, cradle, recoil cylinders, mantlet, ringed barrel, slotted brake).
  - Files: pieces `howitzer_tank_hull`, `_turret` and `_gun`, plus `howitzer_tank_hull_damaged` and `howitzer_tank_wreck`. 16.5k / 10k triangles.
  - Sidecar: turret_at, gun_at, pitch (5 down, 50 up), muzzle, smoke, exhausts, lamps, contacts, track_uv, springs. Its 4 crew seats are in the turret's frame, so the crew turn with it.
  - It is drawn through `CrowdKind.DrawnAs`, like the Ox. The boxes are only a crash guard now.
- **The Ox's damaged hull and wreck** (`build_ox.py`):
  - Damaged: three skirt strips gone, six holes, soot, broken back links.
  - Wreck: burnt, a track thrown, the turret slewed, the gun down.
  - A dead Ox or howitzer tank is drawn as its wreck, upright and not sinking.
- **Card and icon:**
  - `recipe.gun_tank` is rendered from the model (`tools/blender/cards/v012_vehiclelook.py`).
  - The research icon `howitzer_tank` is redrawn from it (`tools/icons/v012/vehiclelook.py`).
  - `make.transport` and `recipe.gun_truck` are re-rendered with their wheel pieces.
- **Smoke:** a hurt Ox or howitzer tank smokes from its sidecar's point.
- GAME_BIBLE 8.23 rows were written first. `tools/release_needs.d/vehiclelook.txt` lists every new file.

## Joint and other tracks' files touched (one line each, for the join)
- View.cs: **not changed** (Steer and Slip were C0's; drive fills them).
- `src/Dirtside.Sim/War/PlanetLook.cs`: one optional record at the end, `KicksLook? Kicks`, defined in the new `War/VehicleLookData.cs`. planet.json look gains `kicks`; settings.json gains the group "Vehicle dust and smoke" (track vehiclelook).
- `Effects/EffectsPart.cs`: one line, `VehicleKicks.Emit(...)`, after `Digging`.
- `Places/PlacesPart.cs` (night's): Headlamps uses the drawn hull when the sidecar has lamps.
- `Crowd/CrowdVehicles.cs`: every wreck variant counts as a wreck (upright); turret seats in OnBench; smoke points from the sidecars.
- `Crowd/CrowdKind.cs`: DrawnAs howitzer_tank.
- `tools/blender/render_cards.py`: the stand-in `recipe_gun_tank` removed; `wheels()` added for the Sower. `cards/v012_warart.py`: the transport card puts its wheels on.
- `tools/icons/make_icons.py`: its old `howitzer_tank` drawer removed (mine replaces it; a name drawn twice stops the run).
- `assets/ui/icons/howitzer_tank.png` redrawn. **Make the atlas again at the join** (`python tools/icons/make_icons.py`): the icon and three cards changed.
- Painted kinds: 23 -> 27 of `PaintSchemes.MostKinds` (32): the howitzer hull, its damaged hull, its turret, and the Ox's damaged hull. Watch this when the humans track adds models.
- Blender work files `E:/Dirtside-data/blender/{ox,truck,sower,plough,howitzer_tank}.blend` were saved again.

## Crash checks (`tests/Dirtside.Tests/VehicleLookTests.cs`, `run.py --max 3`, 5 pass)
1. Springs and spin at a standstill (it settles on the ground) and at absurd pull, steps and speed (all numbers, within travel and tilt). Seen failing: `Up` made NaN from a bad yaw (fixed).
2. A tank dips over a trench and comes back up. Broken once: a hanging wheel holding the hull up.
3. A sidecar missing springs and track_uv says so once for each and still loads. Broken once: the springs line not said.
4. Every vehicle model, damaged model and wreck loads with its working parts, within budget. Covered: wheels, steering, the flat, strips, turret, gun pitch, 4 turret seats, smoke, exhausts, lamps, the Ox's lead on its damaged hull. Broken once: the howitzer tank drawn as boxes.
5. crowd.vert compiles. Broken once: a syntax error.

## What I could not do
- Nothing left out. The models went in without being shown first (board q16). Only the game can show how it looks and feels: see "Please try" below.

## Clips for the humans track
- None needed: riders rock with the hull on their existing Ride clips. The howitzer tank's two loaders sit in the open turret on the ride clip (see question 1).

## Please try (the owner)
1. Drive a transport by hand over a crater field. The body should pitch and roll on its six wheels, the wheels spin and the front pair turn. The men on the benches rock.
2. Send an Ox and a howitzer tank across a trench. The nose dips, the tracks run, the gun stays pointed.
3. Drive through mud, a blood pool and water: mud clods, a red splash, white spray. Dust on dry ground; exhaust when pulling away.
4. At night, brake hard: the headlamp pools dip with the nose.
5. Build a howitzer tank: its crew stand in the open turret and turn with it. Hurt it and an Ox until they smoke, then kill them: first the damaged models, then the wrecks.

## Questions for the owner
1. The howitzer tank's loaders sit in the turret like the rest of the crew. Should they stand and pass shells from the deck rack instead? That needs a new move.
2. A dead Ox or howitzer tank is drawn as its wreck where the body lies, but unlike the trucks it isn't a clearable wreck in the rules. Should tanks also leave wrecks you can clear for iron?

## Review (wave 4 review, 7 Dec)
Read the whole diff against v012: spring, spin and steer maths (signs checked against drive's Steer and yaw: left turn = right side faster, wheels turned left, lean outward, squat nose-up), the ride pool and threads, wheel pieces, guns laid from the ground's plane, turret seats, wrecks, kicks, headlamps, sidecars, release_needs (every file there), card and icon. Builds clean.
- **Fixed: the howitzer tank's and the Plough's small parts would have changed colour as they drove.** The track strips were matched by u only, and in the kit's maps the zone swatches (wheels, rails, bolts, seats) and the cut strip sit in the same u columns (24k of the howitzer hull's points, 5k of the Plough's). crowd.vert now slides only texels inside a strip's u and v; the v extents are a third row per tracked kind (CrowdPass) from the sidecar's `track_uv` (`CrowdKind.TrackStripsV`). The Ox's strips have their own columns and were fine.
- Check 4 now also holds each strip's v extent (seen failing once with it unset). The 5 checks pass.
- Nothing else found: no item missing or cut down, no stand-in (the boxes are only a crash guard), no player text beyond the settings group's short labels.
