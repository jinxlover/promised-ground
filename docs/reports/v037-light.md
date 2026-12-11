# v0.3.7 track: light

Items: F04, F01, F05, F51, F46, F50, F48. All done. No tests written or run; the game was not run. Built clean (0 errors).
Every shader was also compiled offline with the game's own compiler (all 221, both variants), since the build does not compile them.

## What changed
- **F04 grain stripes.** `grade.frag`, `ssao.comp`, `rt_ambient.comp`: the `fract(sin(...))` hash, fed the frame count, is now the whole-number hash (as `lighting.glsl` volumeGrad), seeded by the frame as a whole number. Grain strength and its shadow fade unchanged.
- **F01 night.** `planet.json`: moon 0.03 -> **0.15** (the owner); sky fill doubled at night, before dawn and nightfall. Exposure 3.0 and the day unchanged. Dated line in the `day` note.
  For the owner: the lingering haze at night is lit by the moon and sky (`fog_inject.comp:118-119`), so it is brighter too. The Brightness setting (`Play/PlayMenu.cs:124`) cannot fix night alone.
- **F05 red wash.** `planet.json` bolts `airMost` 0.25 -> **0.06** (first number); `nightAir` kept at 0.64. Cause chain: `lighting.glsl:191-195` (cap = airMost / exposure), `:359-367`, `:456`; `Effects/FxBolts.cs:146` (`air + nightAir * night`). Near machine guns at dusk and night the glow hit the cap on every pixel.
- **F51 blocky smoke.** Cause found by measuring e07 and reading: the blocks are **not** on any fixed screen grid (edge positions tested against 6-25 px periods, the fog grid's 12.5 px cells included: no match), so not the fog grid. They are 8-20 px flat patches with 2-3 px steps. The chimney and vent smoke (`place_smoke.frag`) shaped each puff by a threshold on *value* noise; value noise's edges follow its lattice (the repo's own lesson, `lighting.glsl` volumeGrad), and that lattice lies along each puff's screen axes, at a different offset per puff. Now gradient noise with the same mean and spread (0.5, 0.185, worked out on the CPU). `place_smoke.frag` was in no track's list; I took it.
- **F46 headless exposure.** `Live/LiveRun.cs`, `Live/ShowcaseRun.cs`: exposure = the hour's (`Renderer.Day`), else the look's, as `Play/Picture.cs`. Note: these runs never set the hour, so they draw at the look's noon and 0.68 is what the look says; nothing looks different today, but the two can no longer disagree.
- **F50 plant specks.** New look number `plantDay` (first number **0.6**) in `planet.json` look, settings line in "The planet's look". Path: `PlanetLook.cs` optional `PlantDay = 1` (old files load) -> `FrameRenderer.cs` puts it in the w of the `fungusCap` slot -> `ground_plants.frag` multiplies the plants' colour. Their night glow is untouched. No slot added; `FrameLighting.cs` untouched.
- **F48 WinterLine leftovers deleted** (the owner's yes). 96 files, 27 MB: `soldier_de_*`, `soldier_us_*`, `weapon_kar98k*`, `weapon_m1*`, `weapon_rpzb54*`, `debris_truck_*`, the 8 old posed `soldier_crouch_walk/kneel_aim/prone/run(_b).glb`, and their textures. 16 unused real-weapon sound keys removed from `data/audio.json` (the critic's nine, `kar98k`, and the same kind: `m1918_bar`, `m2hb`, `m1911`, `mg34`, `stielhandgranate`, `grenade_mk2`). Nothing in `src/` or `data/` read any of them; the release list names none.
  Kept: `soldier_skinned.glb`, `soldier_skinned_b.glb` (the look test loads both), `snow_clump_*`.
  Left as is: `tools/blender/build_looksheet.py` (an old look-sheet tool) used the 4 posed men; rerun, it would need other stand-ins. `tools/mixamo/make_rig.py` (a finished one-off) still names old files. The `*_1944.py` scripts stay: current tools import them.

View.cs, WarView.cs, SideView.cs: untouched.

## For the lead
Capture: F04 d09, d12, e11, e13 (no hatching; d12/e13 median vs early-run); F01 e11-e13, d08-d14 night ground median (was 7-15, about 30-40 expected), day e02, e10, e14 unchanged; F05 d05, d06 (no even red); F51 e07 crop (380,180)-(780,420) vs `scratch/critic/e07_smoke.png`; F50 e02, e04, e05 plants; one close night shot on the bug line.
Crash check: start a war, draw by day and by night, save, load, draw (the 5 changed shaders); the look test / bench start (soldier models, sounds with the keys gone).
