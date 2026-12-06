# b5-art-join (Build 5, step "wire")

Job: the owner approved art round 1 (6 Dec 2026). Make sure the game now shows the merged art, not a stand-in or a "waits" gate. `art/b5-sound` is not merged and was left alone.

## Confirmed wired (read in the code)
- **Buildings, ruins, bunker roof:** `PlaceFiles.Choose` takes the kind's own `<kind>.place` first, then names.json, then prefixes. The `steam_engine` (and `pump`) names.json lines are gone. `RuinOf`/`RoofOf` pick `<kind>_ruin` and `bunker_roof`. Every human war.json building has its model and ruin (PlaceTests).
- **First-person rifleman:** `CrowdPart` loads `soldier_rifle.fp/.legs` by name, but only if their clip count equals his. **It didn't:** his body.json gained a `Ride` act after the art was cut, so the game fell back to his own body. Fixed (sidecars synced).
- **Truck, Sower, Plough:** truck.glb plus its sidecar (damaged, wreck, 11 seats); `sower_hull` when it is there; the Plough comes from `plough_hull` plus five pieces from plough.vehicle.json. None falls back (TruckModelTests now loads the real files).
- **Planet look:** planet.json look equals the art branch's (b2049e3), with build5's `look.liquid` kept. That means the amounts are live (spores 400, embers 200, vents 2, districts 4, skySmoke 5). The four ground texture pairs exist, so `GroundPass.TextureFiles` uses them. All four spires exist, so `TreeNames` uses them, and the war's litter uses stumps.

## Changed
- e95d118 fp/legs sidecars get `Ride`. HeldViewTests now needs the files. It failed on the old sidecar.
- 9f0a0e1 PlaceTests, TruckModelTests and the spire check now need the merged files. Before, they passed when the files were missing. Each failed with a file taken away.
- dcc7696 Plough stowed pose: boom 0 / stick -150 / scoop 40 put the teeth 0.48 m under the ground (PloughDrawTests caught it). It is now 23 / -138 / 5, teeth about 0.56 m up. Changed in the sidecar and build_plough.py. VehicleModelsTests: the Plough is drawn on its 5-piece chain.
- 714a777 check_assets finds the fp/legs textures under the rifleman's folder (as `CrowdKind.ViewOf`).
- 3aeaf6b Code comments no longer say "until approved". a2191d1 docs: BUILD5_TRY, PLAN section 1, GAME_BIBLE rows.

## check_assets.py (11.8 s, no GPU)
10 fail. Before the merge it was 9. The truck no longer fails (new model). VRAM is 1.60 GB (was 1.79). The two new failures are `soldier_rifle.fp` and `.legs`, with the rifleman's own pre-existing problems (LOD2 node name; legs texel density 469 < 512, his own texture). The rest were there before: dead trees a/d (no longer drawn, the spires replace them), four soldiers and the worker (LOD2, density), VRAM. `--selftest` passes.

## Still not the approved art
- Only the rifleman has first-person art. Other soldiers use their own body: none was made.
- Sounds: not merged, by instruction.
- Nobody has seen it on screen: agents don't run the game.
