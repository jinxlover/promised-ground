# b4-tankmodel: the Ox, the battle tank, as a Blender model

Branch `track/b4-tankmodel`, worktree `E:/Dirtside-data/wt/b4-tankmodel`, cut from `build4` (52eae98). Wave 1. Not wired into the game (b4-ox does that in wave 3).

## Done
- `tools/blender/build_ox.py` (new): the whole Ox from code, our own design to VEHICLES.md "The Ox". `-- build` exports, `-- render` renders. Each run about 45 s and 2 min, through `tools/run.py --max 20`, Cycles on the processor (40 samples, denoised).
- Shape: hull 7.2 x 3.6 (skirts outside), long low nose (2.1 m, 18 degrees, tip 0.87 m), turret centre 0.3 m behind the hull's, a six-sided turret slab 3.0 x 3.6 x 1.15 m. Two roof halves of four lapped slates each slope outwards from a 0.7 m slot along the whole length, overhanging the walls 15 cm. The gun's back lies in the slot flush with the roof; at 22 degrees down it rises about 0.6 m out (the neck). 110 mm gun, two iron rings, pale ring at the mouth, ends 0.8 m past the nose. Coax gun, a machine gun in the turret's back, six smoke tins, slits behind iron lids, rider deck 1.5 m deep with a rail, back door of two leaves 0.9 m high, five skirt strips a side on two bolts each, toothed combs before both tracks, bolts in even rows. Slates run along the hull, never across. Nothing round but wheels, barrel and tins.
- Three pieces, each its own crowd kind (`assets/models/ox_hull.glb`, `ox_turret.glb`, `ox_gun.glb`, LOD0 + LOD1; the crowd makes LOD2). Triangles: hull 12,988 / 5,788, turret about 2,000 / 1,200, gun 696 / 524 (truck budget 40k / 12k).
  Pivots: hull origin on the ground under its middle; turret origin = ring centre on the deck, at `turret_at` [-0.3, 1.55, 0] in the hull (game axes); gun origin = trunnion, at `gun_at` [1.5, 0.6, 0] in the turret, pitches down 22 / up 12.
- `ox_hull/ox_turret/ox_gun.body.json` (crowd format: no acts, paint block) and `ox.vehicle.json` (VehicleSpec format, plus pieces, turret_at, gun_at, gun_pitch, neck_rise, rear_gun, deck seats for six, door, exits, size, collision boxes).
- Paint masks as BODIES.md says: Diffuse neutral grey (sRGB 128) where painted with alpha 1, real colour with alpha 0 elsewhere (iron, rubber, pale muzzle ring, slits); `paint.png` 1024 (the size every mask must share): plates = black, R coat = skirts and rails, G panel = white nose number plate and the gun's back, B accent = orange roof plate, A band = back door and the turret's rear band. Default Registry Issue gives black, white and orange. `arm.png` alpha = chip order. In `assets/textures/models/ox_hull|ox_turret|ox_gun/body/`.
- The gun's back is painted panel colour (pale), so the neck reads at game height (VEHICLES.md: "make the neck taller and paler").
- Renders in `E:/Dirtside-data/build4-prep/tank-renders/`: ox_front34, ox_side (orthographic, to scale, a 1.8 m figure), ox_rear34, ox_top, plus the two small neck-test pictures VEHICLES.md asks for (ox_neck_level, ox_neck_dipped, a bank and a bug). For the lead to show the owner.
- `.blend` kept at `E:/Dirtside-data/blender/ox.blend`.

## Files outside my list (unavoidable, smallest change)
- `tools/blender/check_assets.py`: one line, `ox_*` models get the truck's budget (40k / 12k) instead of "everything else" 3k.
- `assets/textures/models/ox_*/body/*`: the textures must live there (the loader looks there).
- `tests/Dirtside.Tests/OxModelTests.cs` (new): my crash check.

## For b4-ox (wave 3)
- The body.json paint says `"zones": "machine"`. `CrowdKind.FromFiles` reads paint only for `"soldier"`, so today the Ox would draw grey. Make it accept `machine` (same channels) and, in crowd.frag, do not split the accent by side for machines (the roof plate is orange on both halves). Until then, writing "soldier" also works but colours only the left half of the roof plate.
- The hull's chest-number place is set on the nose plate (`number` [0, 1.01, 0.42, 0.2]).

## Checks (crash checks only; the game was never run)
- `OxModelTests`: the three pieces load through `CrowdKind.Load` from their files (no BROKEN, not a stand-in, at least two levels, right length, own set with paint.png); `ox.vehicle.json` loads through `VehicleSpec.Load`. 4 cases, under a second. Seen failing: once by mistake (my turret length range left out the rear machine gun; range fixed to 4.5-5.0 m) and once on purpose (removed `acts` from ox_hull.body.json: the loader said BROKEN and fell back to a stand-in, the check failed; file restored, passes).
- `tools/blender/check_assets.py`: the three Ox pieces pass. 8 other failures (dead trees, soldiers, truck, total texture VRAM 1.73 GB against 0.8) were there before this track; the Ox sets add about 0.05 GB.
- The solution builds; the new test file adds no warnings.

## Please try this in the game (after b4-ox wires it)
- Make an Ox at the gun works and look at it from the normal camera: front (white plate, pale gun ring), back (pale doors, open slot), orange roof plate.
- Aim the gun down at something close: the pale back should rise out of the roof.

## Questions for the owner
- Are the renders right? Shape and colours are waiting for your yes.
- I painted the gun's back pale (white) so the "neck" shows when the gun dips. The plan called it the gun's "iron back"; say if you want it black like the rest.
- "1.5 m across" orange plate: read as 1.5 m across not counting the slot (so the plate is about 2.2 m with the slot in the middle) and 1.5 m long.

## Review (wave 1 reviewer, 5 Dec)
Read build_ox.py, the sidecars, the test and the six renders against VEHICLES.md "The Ox". Pivots, axes (Blender to game), neck sum (back rises 0.62 m at 22 degrees, clears the slot floor at +12), muzzle, coax, rear gun, collision boxes, number place, paint channels against crowd.frag and schemes.json, the PNG writer and the UV flip all check out. No code changed, so no checks were run.
Left for the next round, not fixed here (the model is in the owner's render loop, `tank-renders/OWNER_LOOP.md`; changing it now would skip that loop):
- **Neck test picture misreads the plan.** The plan says "gun down over a bank, a bug below": the tank should stand on the bank's top with the bug at its foot. `bank_and_bug()` puts a rising bank in front like a wall and the bug 1 m off the nose, inside the Ox's "can't see or hit within 6 m". Fix in the next round: tank on a plateau whose edge drops about 2.5 m ahead, bug about 11 m out at the bottom.
- **The pale line on cut plate edges is missing** (VEHICLES.md section 2, "plates that are half bug", owner said yes). Belongs with the owner's "more detail" in round 2.
- **Riders and the rear gun:** the rear gun's barrel runs 0.3 m from the right-hand seats at hip height. Round 2 moves the gun onto the rail; check the seats again then.
- `exhaust_dir` points forward and up although the comment says the exhausts blow sideways (one direction serves both pipes). Harmless.
For b4-ox (wave 3), besides the "machine" paint zones above:
- `CrowdPart.Step` gives every human-side body its own size (0.97 to 1.03). Hull, turret and gun are three bodies, so pin the turret's and gun's size to the hull's, or the pieces slip up to 10 cm apart.
- Bodies of radius 0.85 m or more push each other aside unless they ride a carrier: the turret and gun must ride (Carrier set), or they shove off the hull.
