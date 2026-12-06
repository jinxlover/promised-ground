# Credits and licences

## Textures (Poly Haven, CC0, downloaded 2026-11-28, 2K JPG)
snow_02, snow_field_aerial, brown_mud_leaves_01, brown_mud_03, weathered_brown_planks
https://polyhaven.com

## Base human mesh (CC0, downloaded 2026-11-28 with the user's OK)
Blender Studio "Human Base Meshes" bundle v1.4.1 (https://studio.blender.org). Used: only the object
"GEO-body_male_realistic" (asset "Body Male - Realistic"), author **Dan Ulrich**, asset licence **CC0** (the bundle
README: "All provided assets are public domain under the CC0 license"). Its base level is the starting surface of the
soldiers (soldier_*.glb): clothes, boots, kit, rifle, rig and poses are built by tools/blender/build_soldier.py. The
bundle stays on E: (E:\Dirtside-data\downloads\human-base), never in the project.

## Made for this project (no third-party content)
- Textures paint, cloth, skin, leather: generated from seeded noise by tools/blender/build_textures.py.
- tank.glb: an invented vehicle built from primitives by tools/blender/build_tank.py (invented faction marks).
- Textures bark, burlap, metal: generated from seeded noise by tools/blender/build_textures.py.
- Texture twig_card: rendered in Blender from procedural twig geometry by tools/blender/build_trees.py.
- Every model in assets/models: built in Blender by tools/blender/build_*.py. Models reuse the Poly Haven
  textures above (planks, snow, earth) through the game's material library.

## BRUTAL (BRUTAL License v1.0, Copyright (c) 2024 Ahwoo Limited)
This slice is for local use. If it is ever distributed to players, the licence requires: the copyright notice in
the credits, the BRUTAL logo (ahwoo.com/brutal-branding) before gameplay, and NOTICE.txt shipped alongside.

<!-- apply_votes.py begin -->
## Sound, Build 5: the owner's picks from the listening board (`tools/audio/apply_votes.py`)
The owner kept or dropped every take on the listening board (E:\Dirtside-data\build5-prep\soundboard\votes.json).
Each row's kept game takes and kept Freesound files are cut, faded and levelled into one group (`<row>_pick`); small
one-shot pools are filled with tape-speed copies of the kept takes. Pump and belt sounds removed (the owner).
Freesound files (downloaded 2026-12-05 with the owner's OK; all CC0 1.0, https://creativecommons.org/publicdomain/zero/1.0/ ,
no attribution required, given anyway; the list with links: Desktop\AI STUFF\Sounds\Freesound\LICENSES.csv):
- Freesound 68471: "Excavator work.wav" by Ohrwurm, https://freesound.org/people/Ohrwurm/sounds/68471/ (CC0)
- Freesound 88422: "construction equipment tracked.wav" by cognito perceptu, https://freesound.org/people/cognito%20perceptu/sounds/88422/ (CC0)
- Freesound 88461: "FuiteDeGaz.wav" by davidou, https://freesound.org/people/davidou/sounds/88461/ (CC0)
- Freesound 128160: "Diesel Truck Idling Front.wav" by ibirdfilm, https://freesound.org/people/ibirdfilm/sounds/128160/ (CC0)
- Freesound 165199: "Construction_Bulldozer_Diesel.wav" by Rincewind87, https://freesound.org/people/Rincewind87/sounds/165199/ (CC0)
- Freesound 171246: "MetalClank2" by Oddworld, https://freesound.org/people/Oddworld/sounds/171246/ (CC0)
- Freesound 182359: "MrM_Gas_Steam_Escape.wav" by mrmccormack, https://freesound.org/people/mrmccormack/sounds/182359/ (CC0)
- Freesound 192146: "Bone Crunch Fast.wav" by BrassKnucklesFilms, https://freesound.org/people/BrassKnucklesFilms/sounds/192146/ (CC0)
- Freesound 209769: "Explosion Distant" by Johnnyfarmer, https://freesound.org/people/Johnnyfarmer/sounds/209769/ (CC0)
- Freesound 234782: "Steam/hiss" by wubitog, https://freesound.org/people/wubitog/sounds/234782/ (CC0)
- Freesound 240914: "Wheat in the Wind" by bdvictor, https://freesound.org/people/bdvictor/sounds/240914/ (CC0)
- Freesound 241840: "Incoming mortar 1" by Zagge28, https://freesound.org/people/Zagge28/sounds/241840/ (CC0)
- Freesound 244926: "fire-whoosh.wav" by hnhnh, https://freesound.org/people/hnhnh/sounds/244926/ (CC0)
- Freesound 260555: "Basic Fire Whoosh 2" by LookIMadeAThing, https://freesound.org/people/LookIMadeAThing/sounds/260555/ (CC0)
- Freesound 272224: "egg shell crunch crack" by spanrucker, https://freesound.org/people/spanrucker/sounds/272224/ (CC0)
- Freesound 320788: "distant explosions" by Kostrava, https://freesound.org/people/Kostrava/sounds/320788/ (CC0)
- Freesound 329800: "t26_moving_01.wav" by greatmganga, https://freesound.org/people/greatmganga/sounds/329800/ (CC0)
- Freesound 363092: "Fire Crackle and Flames 002" by TheWoodlandNomad, https://freesound.org/people/TheWoodlandNomad/sounds/363092/ (CC0)
- Freesound 405086: "truck large diesel or military tank APC armored personnel carrier accelerate big rev and pull away (Saravena, Colombia 2016).flac" by kyles, https://freesound.org/people/kyles/sounds/405086/ (CC0)
- Freesound 406885: "truck diesel start idle nearby and pull away slow Gaza 2016.wav" by kyles, https://freesound.org/people/kyles/sounds/406885/ (CC0)
- Freesound 453769: "blood squirt gob splash sponge.flac" by kyles, https://freesound.org/people/kyles/sounds/453769/ (CC0)
- Freesound 459476: "Hissing Cockroach" by Spoxe, https://freesound.org/people/Spoxe/sounds/459476/ (CC0)
- Freesound 463593: "1920 Klaxon" by groupe1bts, https://freesound.org/people/groupe1bts/sounds/463593/ (CC0)
- Freesound 477846: "short-gas-leak.wav" by Astounded, https://freesound.org/people/Astounded/sounds/477846/ (CC0)
- Freesound 483323: "R30-09-Fires Burns Wood and Metal Crackling.wav" by craigsmith, https://freesound.org/people/craigsmith/sounds/483323/ (CC0)
- Freesound 486026: "R12-28-Cannon Shot and Whistling.wav" by craigsmith, https://freesound.org/people/craigsmith/sounds/486026/ (CC0)
- Freesound 550342: "Foley_Stones_Falls_Debris_Stereo_DR05.wav" by Nox_Sound, https://freesound.org/people/Nox_Sound/sounds/550342/ (CC0)
- Freesound 626405: "Heavy, wet impact.wav" by puppetmaster685719, https://freesound.org/people/puppetmaster685719/sounds/626405/ (CC0)
- Freesound 675690: "S24-15 Hand Cranked siren.wav" by craigsmith, https://freesound.org/people/craigsmith/sounds/675690/ (CC0)
- Freesound 675982: "S31-18 Riveting gun.wav" by craigsmith, https://freesound.org/people/craigsmith/sounds/675982/ (CC0)
- Freesound 697217: "Looping Gentle Wind Ambience on an Open Desert Plain.wav" by dhallcomposer, https://freesound.org/people/dhallcomposer/sounds/697217/ (CC0)
- Freesound 707535: "Shovel in dirt (angry).wav" by LiezelDippenaar, https://freesound.org/people/LiezelDippenaar/sounds/707535/ (CC0)
- Freesound 761559: "crab walking" by stuniverso, https://freesound.org/people/stuniverso/sounds/761559/ (CC0)

| File | Kind | Made from | Source | Size |
|---|---|---|---|---|
| alarm_pick__0.wav | recording, cut | Freesound 675690 "S24-15 Hand Cranked siren.wav" by craigsmith (CC0, https://freesound.org/people/craigsmith/sounds/675690/), from 39.69 s | https://freesound.org/people/craigsmith/sounds/675690/ | 651 KB |
| alarm_pick__1.wav | recording, cut | Freesound 675690 "S24-15 Hand Cranked siren.wav" by craigsmith (CC0, https://freesound.org/people/craigsmith/sounds/675690/), from 39.69 s, tape speed -1.50 semitones | https://freesound.org/people/craigsmith/sounds/675690/ | 710 KB |
| alarm_pick__2.wav | recording, cut | Freesound 675690 "S24-15 Hand Cranked siren.wav" by craigsmith (CC0, https://freesound.org/people/craigsmith/sounds/675690/), from 39.69 s, tape speed +1.50 semitones | https://freesound.org/people/craigsmith/sounds/675690/ | 598 KB |
| blast_155_pick__0.wav | recording, cut | Freesound 209769 "Explosion Distant" by Johnnyfarmer (CC0, https://freesound.org/people/Johnnyfarmer/sounds/209769/), from 0.33 s | https://freesound.org/people/Johnnyfarmer/sounds/209769/ | 648 KB |
| blast_155_pick__1.wav | recording, cut | Freesound 209769 "Explosion Distant" by Johnnyfarmer (CC0, https://freesound.org/people/Johnnyfarmer/sounds/209769/), from 4.82 s | https://freesound.org/people/Johnnyfarmer/sounds/209769/ | 527 KB |
| blast_155_pick__2.wav | recording, cut | Freesound 320788 "distant explosions" by Kostrava (CC0, https://freesound.org/people/Kostrava/sounds/320788/), from 30.50 s | https://freesound.org/people/Kostrava/sounds/320788/ | 654 KB |
| blast_155_pick__3.wav | recording, cut | Freesound 320788 "distant explosions" by Kostrava (CC0, https://freesound.org/people/Kostrava/sounds/320788/), from 34.67 s | https://freesound.org/people/Kostrava/sounds/320788/ | 649 KB |
| blast_155_pick__4.wav | recording, cut | Freesound 320788 "distant explosions" by Kostrava (CC0, https://freesound.org/people/Kostrava/sounds/320788/), from 42.10 s | https://freesound.org/people/Kostrava/sounds/320788/ | 650 KB |
| blast_155_pick__5.wav | recording, cut | Freesound 209769 "Explosion Distant" by Johnnyfarmer (CC0, https://freesound.org/people/Johnnyfarmer/sounds/209769/), from 0.33 s, tape speed -1.50 semitones | https://freesound.org/people/Johnnyfarmer/sounds/209769/ | 706 KB |
| body_thud_pick__0.wav | recording, cut | Freesound 626405 "Heavy, wet impact.wav" by puppetmaster685719 (CC0, https://freesound.org/people/puppetmaster685719/sounds/626405/), from 0.16 s | https://freesound.org/people/puppetmaster685719/sounds/626405/ | 30 KB |
| body_thud_pick__1.wav | recording, cut | Freesound 626405 "Heavy, wet impact.wav" by puppetmaster685719 (CC0, https://freesound.org/people/puppetmaster685719/sounds/626405/), from 0.16 s, tape speed -1.50 semitones | https://freesound.org/people/puppetmaster685719/sounds/626405/ | 32 KB |
| body_thud_pick__2.wav | recording, cut | Freesound 626405 "Heavy, wet impact.wav" by puppetmaster685719 (CC0, https://freesound.org/people/puppetmaster685719/sounds/626405/), from 0.16 s, tape speed +1.50 semitones | https://freesound.org/people/puppetmaster685719/sounds/626405/ | 27 KB |
| body_thud_pick__3.wav | recording, cut | Freesound 626405 "Heavy, wet impact.wav" by puppetmaster685719 (CC0, https://freesound.org/people/puppetmaster685719/sounds/626405/), from 0.16 s, tape speed -3.00 semitones | https://freesound.org/people/puppetmaster685719/sounds/626405/ | 35 KB |
| body_thud_pick__4.wav | recording, cut | Freesound 626405 "Heavy, wet impact.wav" by puppetmaster685719 (CC0, https://freesound.org/people/puppetmaster685719/sounds/626405/), from 0.16 s, tape speed +3.00 semitones | https://freesound.org/people/puppetmaster685719/sounds/626405/ | 25 KB |
| boiler_pick__0.wav | recording, cut and looped | Freesound 182359 "MrM_Gas_Steam_Escape.wav" by mrmccormack (CC0, https://freesound.org/people/mrmccormack/sounds/182359/), loop from 7.00 s | https://freesound.org/people/mrmccormack/sounds/182359/ | 562 KB |
| bug_chitter_pick__0.wav | recording, cut | game take bug_chitter__1.wav (80 CC0 creature SFX: bug_02.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 24 KB |
| bug_chitter_pick__1.wav | recording, cut | Freesound 459476 "Hissing Cockroach" by Spoxe (CC0, https://freesound.org/people/Spoxe/sounds/459476/), from 7.20 s | https://freesound.org/people/Spoxe/sounds/459476/ | 65 KB |
| bug_chitter_pick__2.wav | recording, cut | Freesound 761559 "crab walking" by stuniverso (CC0, https://freesound.org/people/stuniverso/sounds/761559/), from 0.27 s | https://freesound.org/people/stuniverso/sounds/761559/ | 61 KB |
| bug_chitter_pick__3.wav | recording, cut | Freesound 761559 "crab walking" by stuniverso (CC0, https://freesound.org/people/stuniverso/sounds/761559/), from 0.65 s | https://freesound.org/people/stuniverso/sounds/761559/ | 65 KB |
| bug_chitter_pick__4.wav | recording, cut | Freesound 761559 "crab walking" by stuniverso (CC0, https://freesound.org/people/stuniverso/sounds/761559/), from 1.05 s | https://freesound.org/people/stuniverso/sounds/761559/ | 64 KB |
| bug_chitter_pick__5.wav | recording, cut | game take bug_chitter__1.wav (80 CC0 creature SFX: bug_02.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed -1.50 semitones | game take (see its row above) | 27 KB |
| bug_death_mass_pick__0.wav | recording, cut | Freesound 626405 "Heavy, wet impact.wav" by puppetmaster685719 (CC0, https://freesound.org/people/puppetmaster685719/sounds/626405/), from 0.16 s | https://freesound.org/people/puppetmaster685719/sounds/626405/ | 30 KB |
| bug_death_mass_pick__1.wav | recording, cut | Freesound 453769 "blood squirt gob splash sponge.flac" by kyles (CC0, https://freesound.org/people/kyles/sounds/453769/), from 0.10 s | https://freesound.org/people/kyles/sounds/453769/ | 90 KB |
| bug_death_mass_pick__2.wav | recording, cut | Freesound 626405 "Heavy, wet impact.wav" by puppetmaster685719 (CC0, https://freesound.org/people/puppetmaster685719/sounds/626405/), from 0.16 s, tape speed -1.50 semitones | https://freesound.org/people/puppetmaster685719/sounds/626405/ | 32 KB |
| bug_death_pick__0.wav | recording, cut | Freesound 272224 "egg shell crunch crack" by spanrucker (CC0, https://freesound.org/people/spanrucker/sounds/272224/), from 0.03 s | https://freesound.org/people/spanrucker/sounds/272224/ | 120 KB |
| bug_death_pick__1.wav | recording, cut | Freesound 272224 "egg shell crunch crack" by spanrucker (CC0, https://freesound.org/people/spanrucker/sounds/272224/), from 1.05 s | https://freesound.org/people/spanrucker/sounds/272224/ | 114 KB |
| bug_death_pick__2.wav | recording, cut | Freesound 192146 "Bone Crunch Fast.wav" by BrassKnucklesFilms (CC0, https://freesound.org/people/BrassKnucklesFilms/sounds/192146/), from 0.10 s | https://freesound.org/people/BrassKnucklesFilms/sounds/192146/ | 52 KB |
| bug_death_pick__3.wav | recording, cut | Freesound 453769 "blood squirt gob splash sponge.flac" by kyles (CC0, https://freesound.org/people/kyles/sounds/453769/), from 0.10 s | https://freesound.org/people/kyles/sounds/453769/ | 90 KB |
| bug_death_pick__4.wav | recording, cut | Freesound 272224 "egg shell crunch crack" by spanrucker (CC0, https://freesound.org/people/spanrucker/sounds/272224/), from 0.03 s, tape speed -1.50 semitones | https://freesound.org/people/spanrucker/sounds/272224/ | 131 KB |
| bug_death_pick__5.wav | recording, cut | Freesound 272224 "egg shell crunch crack" by spanrucker (CC0, https://freesound.org/people/spanrucker/sounds/272224/), from 1.05 s, tape speed -1.50 semitones | https://freesound.org/people/spanrucker/sounds/272224/ | 124 KB |
| bug_gas_pick__0.wav | recording, cut | Freesound 88461 "FuiteDeGaz.wav" by davidou (CC0, https://freesound.org/people/davidou/sounds/88461/), from 1.39 s | https://freesound.org/people/davidou/sounds/88461/ | 210 KB |
| bug_gas_pick__1.wav | recording, cut | Freesound 477846 "short-gas-leak.wav" by Astounded (CC0, https://freesound.org/people/Astounded/sounds/477846/), from 0.70 s | https://freesound.org/people/Astounded/sounds/477846/ | 146 KB |
| bug_gas_pick__2.wav | recording, cut | Freesound 88461 "FuiteDeGaz.wav" by davidou (CC0, https://freesound.org/people/davidou/sounds/88461/), from 1.39 s, tape speed -1.50 semitones | https://freesound.org/people/davidou/sounds/88461/ | 229 KB |
| built_ours_pick__0.wav | recording, cut | Freesound 675982 "S31-18 Riveting gun.wav" by craigsmith (CC0, https://freesound.org/people/craigsmith/sounds/675982/), from 0.99 s | https://freesound.org/people/craigsmith/sounds/675982/ | 186 KB |
| built_ours_pick__1.wav | recording, cut | Freesound 675982 "S31-18 Riveting gun.wav" by craigsmith (CC0, https://freesound.org/people/craigsmith/sounds/675982/), from 2.38 s | https://freesound.org/people/craigsmith/sounds/675982/ | 188 KB |
| built_ours_pick__2.wav | recording, cut | Freesound 675982 "S31-18 Riveting gun.wav" by craigsmith (CC0, https://freesound.org/people/craigsmith/sounds/675982/), from 21.54 s | https://freesound.org/people/craigsmith/sounds/675982/ | 88 KB |
| built_ours_pick__3.wav | recording, cut | Freesound 171246 "MetalClank2" by Oddworld (CC0, https://freesound.org/people/Oddworld/sounds/171246/), from 0.02 s | https://freesound.org/people/Oddworld/sounds/171246/ | 62 KB |
| built_ours_pick__4.wav | recording, cut | Freesound 675982 "S31-18 Riveting gun.wav" by craigsmith (CC0, https://freesound.org/people/craigsmith/sounds/675982/), from 0.99 s, tape speed -1.50 semitones | https://freesound.org/people/craigsmith/sounds/675982/ | 203 KB |
| debris_after_pick__0.wav | recording, cut | Freesound 550342 "Foley_Stones_Falls_Debris_Stereo_DR05.wav" by Nox_Sound (CC0, https://freesound.org/people/Nox_Sound/sounds/550342/), from 0.02 s | https://freesound.org/people/Nox_Sound/sounds/550342/ | 357 KB |
| debris_after_pick__1.wav | recording, cut | Freesound 550342 "Foley_Stones_Falls_Debris_Stereo_DR05.wav" by Nox_Sound (CC0, https://freesound.org/people/Nox_Sound/sounds/550342/), from 10.24 s | https://freesound.org/people/Nox_Sound/sounds/550342/ | 367 KB |
| debris_after_pick__2.wav | recording, cut | Freesound 550342 "Foley_Stones_Falls_Debris_Stereo_DR05.wav" by Nox_Sound (CC0, https://freesound.org/people/Nox_Sound/sounds/550342/), from 15.25 s | https://freesound.org/people/Nox_Sound/sounds/550342/ | 374 KB |
| debris_after_pick__3.wav | recording, cut | Freesound 550342 "Foley_Stones_Falls_Debris_Stereo_DR05.wav" by Nox_Sound (CC0, https://freesound.org/people/Nox_Sound/sounds/550342/), from 17.46 s | https://freesound.org/people/Nox_Sound/sounds/550342/ | 375 KB |
| dig_pick__0.wav | recording, cut | Freesound 707535 "Shovel in dirt (angry).wav" by LiezelDippenaar (CC0, https://freesound.org/people/LiezelDippenaar/sounds/707535/), from 0.10 s | https://freesound.org/people/LiezelDippenaar/sounds/707535/ | 109 KB |
| dig_pick__1.wav | recording, cut | Freesound 707535 "Shovel in dirt (angry).wav" by LiezelDippenaar (CC0, https://freesound.org/people/LiezelDippenaar/sounds/707535/), from 0.71 s | https://freesound.org/people/LiezelDippenaar/sounds/707535/ | 109 KB |
| dig_pick__2.wav | recording, cut | Freesound 707535 "Shovel in dirt (angry).wav" by LiezelDippenaar (CC0, https://freesound.org/people/LiezelDippenaar/sounds/707535/), from 1.31 s | https://freesound.org/people/LiezelDippenaar/sounds/707535/ | 109 KB |
| dig_pick__3.wav | recording, cut | Freesound 707535 "Shovel in dirt (angry).wav" by LiezelDippenaar (CC0, https://freesound.org/people/LiezelDippenaar/sounds/707535/), from 2.15 s | https://freesound.org/people/LiezelDippenaar/sounds/707535/ | 109 KB |
| dig_pick__4.wav | recording, cut | Freesound 707535 "Shovel in dirt (angry).wav" by LiezelDippenaar (CC0, https://freesound.org/people/LiezelDippenaar/sounds/707535/), from 2.83 s | https://freesound.org/people/LiezelDippenaar/sounds/707535/ | 108 KB |
| dig_pick__5.wav | recording, cut | Freesound 707535 "Shovel in dirt (angry).wav" by LiezelDippenaar (CC0, https://freesound.org/people/LiezelDippenaar/sounds/707535/), from 3.91 s | https://freesound.org/people/LiezelDippenaar/sounds/707535/ | 106 KB |
| distant_battle_pick__0.wav | recording, cut and looped | game take war_far__0.wav (Free Firearm Sound Library: 1917/B_24P.wav; Free Firearm Sound Library: AK-47/C_28P.wav; Free Firearm Sound Library: Mosin Nagant/M_21P.wav; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 1875 KB |
| distant_battle_pick__1.wav | recording, cut and looped | game take war_far__1.wav (Free Firearm Sound Library: 1917/B_24P.wav; Free Firearm Sound Library: AK-47/C_28P.wav; Free Firearm Sound Library: Mosin Nagant/M_21P.wav; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 1875 KB |
| distant_battle_pick__2.wav | recording, cut and looped | Freesound 320788 "distant explosions" by Kostrava (CC0, https://freesound.org/people/Kostrava/sounds/320788/), loop from 25.50 s | https://freesound.org/people/Kostrava/sounds/320788/ | 1875 KB |
| distant_battle_pick__3.wav | recording, cut and looped | Freesound 209769 "Explosion Distant" by Johnnyfarmer (CC0, https://freesound.org/people/Johnnyfarmer/sounds/209769/), loop from 0.00 s | https://freesound.org/people/Johnnyfarmer/sounds/209769/ | 1875 KB |
| fire_loop_pick__0.wav | recording, cut and looped | Freesound 363092 "Fire Crackle and Flames 002" by TheWoodlandNomad (CC0, https://freesound.org/people/TheWoodlandNomad/sounds/363092/), loop from 12.50 s | https://freesound.org/people/TheWoodlandNomad/sounds/363092/ | 562 KB |
| fuel_burst_pick__0.wav | recording, cut | Freesound 244926 "fire-whoosh.wav" by hnhnh (CC0, https://freesound.org/people/hnhnh/sounds/244926/), from 0.18 s | https://freesound.org/people/hnhnh/sounds/244926/ | 168 KB |
| fuel_burst_pick__1.wav | recording, cut | Freesound 244926 "fire-whoosh.wav" by hnhnh (CC0, https://freesound.org/people/hnhnh/sounds/244926/), from 2.21 s | https://freesound.org/people/hnhnh/sounds/244926/ | 148 KB |
| fuel_burst_pick__2.wav | recording, cut | Freesound 260555 "Basic Fire Whoosh 2" by LookIMadeAThing (CC0, https://freesound.org/people/LookIMadeAThing/sounds/260555/), from 0.29 s | https://freesound.org/people/LookIMadeAThing/sounds/260555/ | 162 KB |
| fuel_burst_pick__3.wav | recording, cut | Freesound 244926 "fire-whoosh.wav" by hnhnh (CC0, https://freesound.org/people/hnhnh/sounds/244926/), from 0.18 s, tape speed -1.50 semitones | https://freesound.org/people/hnhnh/sounds/244926/ | 183 KB |
| furnace_pick__0.wav | recording, cut and looped | Freesound 483323 "R30-09-Fires Burns Wood and Metal Crackling.wav" by craigsmith (CC0, https://freesound.org/people/craigsmith/sounds/483323/), loop from 50.50 s | https://freesound.org/people/craigsmith/sounds/483323/ | 562 KB |
| glue_splash_pick__0.wav | recording, cut | game take glue_splash__2.wav (80 CC0 creature SFX: burble_01.ogg; 80 CC0 creature SFX: eat_03.ogg; Kenney Sci-fi Sounds: slime_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 125 KB |
| glue_splash_pick__1.wav | recording, cut | game take glue_splash__2.wav (80 CC0 creature SFX: burble_01.ogg; 80 CC0 creature SFX: eat_03.ogg; Kenney Sci-fi Sounds: slime_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed -1.50 semitones | game take (see its row above) | 136 KB |
| glue_splash_pick__2.wav | recording, cut | game take glue_splash__2.wav (80 CC0 creature SFX: burble_01.ogg; 80 CC0 creature SFX: eat_03.ogg; Kenney Sci-fi Sounds: slime_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed +1.50 semitones | game take (see its row above) | 115 KB |
| glue_splash_pick__3.wav | recording, cut | game take glue_splash__2.wav (80 CC0 creature SFX: burble_01.ogg; 80 CC0 creature SFX: eat_03.ogg; Kenney Sci-fi Sounds: slime_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed -3.00 semitones | game take (see its row above) | 149 KB |
| glue_splash_pick__4.wav | recording, cut | game take glue_splash__2.wav (80 CC0 creature SFX: burble_01.ogg; 80 CC0 creature SFX: eat_03.ogg; Kenney Sci-fi Sounds: slime_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed +3.00 semitones | game take (see its row above) | 105 KB |
| glue_spray_pick__0.wav | recording, cut | game take glue_spray__2.wav (80 CC0 creature SFX: spit_03.ogg; Kenney Sci-fi Sounds: slime_000.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 49 KB |
| glue_spray_pick__1.wav | recording, cut | game take glue_spray__2.wav (80 CC0 creature SFX: spit_03.ogg; Kenney Sci-fi Sounds: slime_000.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed -1.50 semitones | game take (see its row above) | 53 KB |
| glue_spray_pick__2.wav | recording, cut | game take glue_spray__2.wav (80 CC0 creature SFX: spit_03.ogg; Kenney Sci-fi Sounds: slime_000.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed +1.50 semitones | game take (see its row above) | 45 KB |
| glue_spray_pick__3.wav | recording, cut | game take glue_spray__2.wav (80 CC0 creature SFX: spit_03.ogg; Kenney Sci-fi Sounds: slime_000.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed -3.00 semitones | game take (see its row above) | 58 KB |
| glue_spray_pick__4.wav | recording, cut | game take glue_spray__2.wav (80 CC0 creature SFX: spit_03.ogg; Kenney Sci-fi Sounds: slime_000.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed +3.00 semitones | game take (see its row above) | 42 KB |
| hit_body_pick__0.wav | recording, cut | game take hit_flesh__0.wav (80 CC0 creature SFX: eat_01.ogg; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 25 KB |
| hit_body_pick__1.wav | recording, cut | game take hit_flesh__0.wav (80 CC0 creature SFX: eat_01.ogg; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed -1.50 semitones | game take (see its row above) | 27 KB |
| hit_body_pick__2.wav | recording, cut | game take hit_flesh__0.wav (80 CC0 creature SFX: eat_01.ogg; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed +1.50 semitones | game take (see its row above) | 22 KB |
| hit_body_pick__3.wav | recording, cut | game take hit_flesh__0.wav (80 CC0 creature SFX: eat_01.ogg; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed -3.00 semitones | game take (see its row above) | 29 KB |
| hit_body_pick__4.wav | recording, cut | game take hit_flesh__0.wav (80 CC0 creature SFX: eat_01.ogg; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed +3.00 semitones | game take (see its row above) | 21 KB |
| hit_body_pick__5.wav | recording, cut | game take hit_flesh__0.wav (80 CC0 creature SFX: eat_01.ogg; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)), tape speed -0.75 semitones | game take (see its row above) | 26 KB |
| horn_pick__0.wav | recording, cut | Freesound 463593 "1920 Klaxon" by groupe1bts (CC0, https://freesound.org/people/groupe1bts/sounds/463593/), from 13.86 s | https://freesound.org/people/groupe1bts/sounds/463593/ | 292 KB |
| horn_pick__1.wav | recording, cut | Freesound 463593 "1920 Klaxon" by groupe1bts (CC0, https://freesound.org/people/groupe1bts/sounds/463593/), from 16.69 s | https://freesound.org/people/groupe1bts/sounds/463593/ | 278 KB |
| horn_pick__2.wav | recording, cut | Freesound 463593 "1920 Klaxon" by groupe1bts (CC0, https://freesound.org/people/groupe1bts/sounds/463593/), from 18.37 s | https://freesound.org/people/groupe1bts/sounds/463593/ | 285 KB |
| howitzer_fire_pick__0.wav | recording, cut | game take gun_howitzer_near__0.wav (Free Firearm Sound Library: Savage 10 .300 Blackout/T_17P.wav; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 252 KB |
| howitzer_fire_pick__1.wav | recording, cut | game take gun_howitzer_near__1.wav (Free Firearm Sound Library: 1917/B_16P.wav; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 268 KB |
| howitzer_fire_pick__2.wav | recording, cut | game take gun_howitzer_near__2.wav (Free Firearm Sound Library: Mosin Nagant/M_26P.wav; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 272 KB |
| howitzer_fire_pick__3.wav | recording, cut | game take gun_howitzer_near__3.wav (Free Firearm Sound Library: Tikka/W_24P.wav; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 260 KB |
| howitzer_fire_pick__4.wav | recording, cut | Freesound 486026 "R12-28-Cannon Shot and Whistling.wav" by craigsmith (CC0, https://freesound.org/people/craigsmith/sounds/486026/), from 0.19 s | https://freesound.org/people/craigsmith/sounds/486026/ | 442 KB |
| plough_pick__0.wav | recording, cut and looped | Freesound 165199 "Construction_Bulldozer_Diesel.wav" by Rincewind87 (CC0, https://freesound.org/people/Rincewind87/sounds/165199/), loop from 41.50 s | https://freesound.org/people/Rincewind87/sounds/165199/ | 562 KB |
| plough_pick__1.wav | recording, cut and looped | Freesound 68471 "Excavator work.wav" by Ohrwurm (CC0, https://freesound.org/people/Ohrwurm/sounds/68471/), loop from 53.50 s | https://freesound.org/people/Ohrwurm/sounds/68471/ | 562 KB |
| plough_pick__2.wav | recording, cut and looped | Freesound 88422 "construction equipment tracked.wav" by cognito perceptu (CC0, https://freesound.org/people/cognito%20perceptu/sounds/88422/), loop from 19.50 s | https://freesound.org/people/cognito%20perceptu/sounds/88422/ | 562 KB |
| shell_flight_pick__0.wav | recording, cut | Freesound 241840 "Incoming mortar 1" by Zagge28 (CC0, https://freesound.org/people/Zagge28/sounds/241840/), from 0.07 s | https://freesound.org/people/Zagge28/sounds/241840/ | 143 KB |
| shell_flight_pick__1.wav | recording, cut | Freesound 241840 "Incoming mortar 1" by Zagge28 (CC0, https://freesound.org/people/Zagge28/sounds/241840/), from 0.07 s, tape speed -1.50 semitones | https://freesound.org/people/Zagge28/sounds/241840/ | 156 KB |
| shell_flight_pick__2.wav | recording, cut | Freesound 241840 "Incoming mortar 1" by Zagge28 (CC0, https://freesound.org/people/Zagge28/sounds/241840/), from 0.07 s, tape speed +1.50 semitones | https://freesound.org/people/Zagge28/sounds/241840/ | 131 KB |
| shell_flight_pick__3.wav | recording, cut | Freesound 241840 "Incoming mortar 1" by Zagge28 (CC0, https://freesound.org/people/Zagge28/sounds/241840/), from 0.07 s, tape speed -3.00 semitones | https://freesound.org/people/Zagge28/sounds/241840/ | 170 KB |
| smoke_burst_pick__0.wav | recording, cut | Freesound 477846 "short-gas-leak.wav" by Astounded (CC0, https://freesound.org/people/Astounded/sounds/477846/), from 0.70 s | https://freesound.org/people/Astounded/sounds/477846/ | 146 KB |
| smoke_burst_pick__1.wav | recording, cut | Freesound 234782 "Steam/hiss" by wubitog (CC0, https://freesound.org/people/wubitog/sounds/234782/), from 0.54 s | https://freesound.org/people/wubitog/sounds/234782/ | 79 KB |
| smoke_burst_pick__2.wav | recording, cut | Freesound 477846 "short-gas-leak.wav" by Astounded (CC0, https://freesound.org/people/Astounded/sounds/477846/), from 0.70 s, tape speed -1.50 semitones | https://freesound.org/people/Astounded/sounds/477846/ | 159 KB |
| smoke_burst_pick__3.wav | recording, cut | Freesound 234782 "Steam/hiss" by wubitog (CC0, https://freesound.org/people/wubitog/sounds/234782/), from 0.54 s, tape speed -1.50 semitones | https://freesound.org/people/wubitog/sounds/234782/ | 86 KB |
| steam_engine_pick__0.wav | recording, cut and looped | game take steam_engine__0.wav (Kenney Sci-fi Sounds: engineCircular_000.ogg; Kenney Sci-fi Sounds: thrusterFire_003.ogg (cut, pitched and layered by tools/audio/make_takes.py)) | game take (see its row above) | 562 KB |
| tank_engine_pick__0.wav | recording, cut and looped | Freesound 329800 "t26_moving_01.wav" by greatmganga (CC0, https://freesound.org/people/greatmganga/sounds/329800/), loop from 3.00 s | https://freesound.org/people/greatmganga/sounds/329800/ | 562 KB |
| tank_engine_pick__1.wav | recording, cut and looped | Freesound 405086 "truck large diesel or military tank APC armored personnel carrier accelerate big rev and pull away (Saravena, Colombia 2016).flac" by kyles (CC0, https://freesound.org/people/kyles/sounds/405086/), loop from 11.00 s | https://freesound.org/people/kyles/sounds/405086/ | 562 KB |
| tank_engine_pick__2.wav | recording, cut and looped | Freesound 88422 "construction equipment tracked.wav" by cognito perceptu (CC0, https://freesound.org/people/cognito%20perceptu/sounds/88422/), loop from 19.50 s | https://freesound.org/people/cognito%20perceptu/sounds/88422/ | 562 KB |
| truck_pick__0.wav | recording, cut and looped | Freesound 128160 "Diesel Truck Idling Front.wav" by ibirdfilm (CC0, https://freesound.org/people/ibirdfilm/sounds/128160/), loop from 27.00 s | https://freesound.org/people/ibirdfilm/sounds/128160/ | 562 KB |
| truck_pick__1.wav | recording, cut and looped | Freesound 406885 "truck diesel start idle nearby and pull away slow Gaza 2016.wav" by kyles (CC0, https://freesound.org/people/kyles/sounds/406885/), loop from 7.00 s | https://freesound.org/people/kyles/sounds/406885/ | 562 KB |
| truck_pick__2.wav | recording, cut and looped | Freesound 405086 "truck large diesel or military tank APC armored personnel carrier accelerate big rev and pull away (Saravena, Colombia 2016).flac" by kyles (CC0, https://freesound.org/people/kyles/sounds/405086/), loop from 11.00 s | https://freesound.org/people/kyles/sounds/405086/ | 562 KB |
| wind_pick__0.wav | recording, cut and looped | Freesound 697217 "Looping Gentle Wind Ambience on an Open Desert Plain.wav" by dhallcomposer (CC0, https://freesound.org/people/dhallcomposer/sounds/697217/), loop from 0.00 s | https://freesound.org/people/dhallcomposer/sounds/697217/ | 1500 KB |
| wind_pick__1.wav | recording, cut and looped | Freesound 240914 "Wheat in the Wind" by bdvictor (CC0, https://freesound.org/people/bdvictor/sounds/240914/), loop from 47.50 s | https://freesound.org/people/bdvictor/sounds/240914/ | 1500 KB |
| wrecked_pick__0.wav | recording, cut | Freesound 550342 "Foley_Stones_Falls_Debris_Stereo_DR05.wav" by Nox_Sound (CC0, https://freesound.org/people/Nox_Sound/sounds/550342/), from 0.02 s | https://freesound.org/people/Nox_Sound/sounds/550342/ | 576 KB |
| wrecked_pick__1.wav | recording, cut | Freesound 550342 "Foley_Stones_Falls_Debris_Stereo_DR05.wav" by Nox_Sound (CC0, https://freesound.org/people/Nox_Sound/sounds/550342/), from 15.25 s | https://freesound.org/people/Nox_Sound/sounds/550342/ | 576 KB |
| wrecked_pick__2.wav | recording, cut | Freesound 171246 "MetalClank2" by Oddworld (CC0, https://freesound.org/people/Oddworld/sounds/171246/), from 0.02 s | https://freesound.org/people/Oddworld/sounds/171246/ | 62 KB |
<!-- apply_votes.py end -->

## Sound, Build 4 (downloaded 2026-12-05 with the owner's OK; raw packs kept on E:\Dirtside-data\audio, never in the project)
Every file below is cut, pitched, faded and layered from real recordings and recorded packs by `tools/audio/make_takes.py`
(nothing synthesised from scratch, no paid or AI generation). One audition reel per group: E:\Dirtside-data\audio\reels.
Licence files checked: the Kenney packs ship License.txt (CC0 1.0); the firearm and creature packs have no file inside the
archive, and their OpenGameArt pages give CC0 (checked 2026-12-05). All four: CC0 1.0, https://creativecommons.org/publicdomain/zero/1.0/ ;
no attribution required, given anyway.
- **The Free Firearm Sound Library** (again; "Prepared SFX Library.7z", 194 MB), by Ben Jaszczak, Brian Nelson, Kevin Heras
  and Matthew Nanney: https://opengameart.org/content/the-free-firearm-sound-library . Used: 1917, AK-47, Arisaka, Mosin Nagant,
  SKS, Tikka, Savage 10, Marlin 336, Model 1894, Mossberg, Nova, Model 12 (rifles, machine gun, and pitched far down for the
  howitzer, mortar, tank gun, launcher and blast cracks; tiny grains of their tails for fire crackle).
- **Kenney, Sci-Fi Sounds** (sci-fi_sounds.zip, 5.9 MB), by Kenney (www.kenney.nl): https://opengameart.org/content/sci-fi-sounds
  (also https://kenney.nl/assets/sci-fi-sounds). Used: lowFrequency_explosion, explosionCrunch, thrusterFire, spaceEngine*,
  engineCircular, impactMetal, forceField, slime, computerNoise.
- **Kenney, Interface Sounds** (kenney_interfaceSounds.zip, 0.8 MB), by Kenney: https://opengameart.org/content/interface-sounds
  (also https://kenney.nl/assets/interface-sounds). Used: click, select, switch, toggle, confirmation, drop, scratch, glass, bong.
- **80 CC0 creature SFX** (80-CC0-creature-SFX_0.zip, 1.9 MB), by rubberduck: https://opengameart.org/content/80-cc0-creature-sfx .
  Used: bug, alien, misc, eat, spit, hurt, burble, breath, monster, weird (bugs, pitched down for size; wet hits).
- Not downloaded: Freesound (needs an account only the owner may make), Sonniss (not approved).

| File | Kind | Made from | Source | Size |
|---|---|---|---|---|
| shot_rifle_near__0.wav | recording, cut and layered | Free Firearm Sound Library: Mosin Nagant/M_26P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 73 KB |
| shot_rifle_near__1.wav | recording, cut and layered | Free Firearm Sound Library: Arisaka/E_18P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 74 KB |
| shot_rifle_near__2.wav | recording, cut and layered | Free Firearm Sound Library: 1917/B_16P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 74 KB |
| shot_rifle_near__3.wav | recording, cut and layered | Free Firearm Sound Library: SKS/U_19P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 73 KB |
| shot_rifle_near__4.wav | recording, cut and layered | Free Firearm Sound Library: Tikka/W_24P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 74 KB |
| shot_rifle_near__5.wav | recording, cut and layered | Free Firearm Sound Library: Savage 10 .300 Blackout/T_17P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 63 KB |
| shot_rifle_near__6.wav | recording, cut and layered | Free Firearm Sound Library: Marlin 336/I_17P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 74 KB |
| shot_rifle_near__7.wav | recording, cut and layered | Free Firearm Sound Library: Model 1894/L_17P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 76 KB |
| shot_rifle_far__0.wav | recording, cut and layered | Free Firearm Sound Library: Mosin Nagant/M_21P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 63 KB |
| shot_rifle_far__1.wav | recording, cut and layered | Free Firearm Sound Library: 1917/B_24P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 81 KB |
| shot_rifle_far__2.wav | recording, cut and layered | Free Firearm Sound Library: SKS/U_14P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 66 KB |
| shot_rifle_far__3.wav | recording, cut and layered | Free Firearm Sound Library: Tikka/W_29P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 93 KB |
| shot_rifle_far__4.wav | recording, cut and layered | Free Firearm Sound Library: Arisaka/E_25P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 91 KB |
| shot_mg_auto__0.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_27P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 24 KB |
| shot_mg_auto__1.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_27P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 24 KB |
| shot_mg_auto__2.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_27P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 24 KB |
| shot_mg_auto__3.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_27P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 24 KB |
| shot_mg_auto__4.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_34P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 24 KB |
| shot_mg_auto__5.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_34P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 24 KB |
| shot_mg_auto__6.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_34P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 24 KB |
| shot_mg_auto__7.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_34P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 24 KB |
| shot_mg_far__0.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_28P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 45 KB |
| shot_mg_far__1.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_28P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 45 KB |
| shot_mg_far__2.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_31P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 58 KB |
| shot_mg_far__3.wav | recording, cut and layered | Free Firearm Sound Library: AK-47/C_31P.wav | https://opengameart.org/content/the-free-firearm-sound-library | 59 KB |
| gun_howitzer_far__0.wav | recording, cut and layered | Free Firearm Sound Library: 1917/B_16P.wav ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 336 KB |
| gun_howitzer_far__1.wav | recording, cut and layered | Free Firearm Sound Library: Savage 10 .300 Blackout/T_17P.wav ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 340 KB |
| gun_howitzer_far__2.wav | recording, cut and layered | Free Firearm Sound Library: Mosin Nagant/M_26P.wav ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 307 KB |
| gun_mortar__0.wav | recording, cut and layered | Free Firearm Sound Library: Mossberg/N_26P.wav ; Kenney Sci-fi Sounds: impactMetal_004.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 151 KB |
| gun_mortar__1.wav | recording, cut and layered | Free Firearm Sound Library: Nova/O_17P.wav ; Kenney Sci-fi Sounds: impactMetal_003.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 201 KB |
| gun_mortar__2.wav | recording, cut and layered | Free Firearm Sound Library: Model 12/K_17P.wav ; Kenney Sci-fi Sounds: impactMetal_002.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 208 KB |
| gun_mortar__3.wav | recording, cut and layered | Free Firearm Sound Library: Mossberg/N_26P.wav ; Kenney Sci-fi Sounds: impactMetal_004.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 153 KB |
| gun_mortar_far__0.wav | recording, cut and layered | Free Firearm Sound Library: Nova/O_17P.wav ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 196 KB |
| gun_mortar_far__1.wav | recording, cut and layered | Free Firearm Sound Library: Model 12/K_17P.wav ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 190 KB |
| tank_cannon__0.wav | recording, cut and layered | Free Firearm Sound Library: Savage 10 .300 Blackout/T_17P.wav ; Kenney Sci-fi Sounds: impactMetal_003.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 209 KB |
| tank_cannon__1.wav | recording, cut and layered | Free Firearm Sound Library: Tikka/W_24P.wav ; Kenney Sci-fi Sounds: impactMetal_002.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 210 KB |
| tank_cannon__2.wav | recording, cut and layered | Free Firearm Sound Library: 1917/B_16P.wav ; Kenney Sci-fi Sounds: impactMetal_002.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 210 KB |
| tank_cannon__3.wav | recording, cut and layered | Free Firearm Sound Library: Arisaka/E_18P.wav ; Kenney Sci-fi Sounds: impactMetal_003.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 215 KB |
| tank_cannon_far__0.wav | recording, cut and layered | Free Firearm Sound Library: Savage 10 .300 Blackout/T_17P.wav ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 211 KB |
| tank_cannon_far__1.wav | recording, cut and layered | Free Firearm Sound Library: 1917/B_16P.wav ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 259 KB |
| launch_rocket__0.wav | recording, cut and layered | Free Firearm Sound Library: Mossberg/N_26P.wav ; Kenney Sci-fi Sounds: thrusterFire_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 117 KB |
| launch_rocket__1.wav | recording, cut and layered | Free Firearm Sound Library: Nova/O_17P.wav ; Kenney Sci-fi Sounds: thrusterFire_001.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 120 KB |
| launch_rocket__2.wav | recording, cut and layered | Free Firearm Sound Library: Model 12/K_17P.wav ; Kenney Sci-fi Sounds: thrusterFire_002.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 115 KB |
| launch_rocket__3.wav | recording, cut and layered | Free Firearm Sound Library: Mossberg/N_26P.wav ; Kenney Sci-fi Sounds: thrusterFire_003.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 121 KB |
| launch_rocket__4.wav | recording, cut and layered | Free Firearm Sound Library: Nova/O_17P.wav ; Kenney Sci-fi Sounds: thrusterFire_004.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 116 KB |
| rocket_burn__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: thrusterFire_001.ogg | https://opengameart.org/content/sci-fi-sounds | 375 KB |
| rocket_burn__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: thrusterFire_003.ogg | https://opengameart.org/content/sci-fi-sounds | 375 KB |
| exp_crack__0.wav | recording, cut and layered | Free Firearm Sound Library: Mossberg/N_26P.wav ; Kenney Sci-fi Sounds: explosionCrunch_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 40 KB |
| exp_crack__1.wav | recording, cut and layered | Free Firearm Sound Library: Nova/O_17P.wav ; Kenney Sci-fi Sounds: explosionCrunch_001.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 40 KB |
| exp_crack__2.wav | recording, cut and layered | Free Firearm Sound Library: Model 12/K_17P.wav ; Kenney Sci-fi Sounds: explosionCrunch_002.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 40 KB |
| exp_crack__3.wav | recording, cut and layered | Free Firearm Sound Library: Savage 10 .300 Blackout/T_17P.wav ; Kenney Sci-fi Sounds: explosionCrunch_003.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 41 KB |
| exp_crack__4.wav | recording, cut and layered | Free Firearm Sound Library: 1917/B_16P.wav ; Kenney Sci-fi Sounds: explosionCrunch_004.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 40 KB |
| exp_crack__5.wav | recording, cut and layered | Free Firearm Sound Library: Tikka/W_24P.wav ; Kenney Sci-fi Sounds: explosionCrunch_000.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 40 KB |
| exp_81_body__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_003.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds | 282 KB |
| exp_81_body__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_004.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds | 319 KB |
| exp_81_body__2.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_000.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds | 226 KB |
| exp_81_body__3.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_001.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds | 284 KB |
| exp_155_far__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_002.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds | 422 KB |
| exp_155_far__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_003.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds | 448 KB |
| exp_155_far__2.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_004.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds | 552 KB |
| exp_81_far__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_002.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds | 309 KB |
| exp_81_far__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_003.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds | 338 KB |
| exp_81_far__2.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_004.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/sci-fi-sounds | 404 KB |
| debris_dirt__0.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: spit_02.ogg ; 80 CC0 creature SFX: spit_03.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_001.ogg ; Kenney Interface Sounds: scratch_002.ogg ; Kenney Interface Sounds: scratch_003.ogg ; Kenney Interface Sounds: scratch_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 233 KB |
| debris_dirt__1.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: spit_01.ogg ; 80 CC0 creature SFX: spit_02.ogg ; 80 CC0 creature SFX: spit_03.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_001.ogg ; Kenney Interface Sounds: scratch_002.ogg ; Kenney Interface Sounds: scratch_003.ogg ; Kenney Interface Sounds: scratch_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 234 KB |
| debris_dirt__2.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: spit_01.ogg ; 80 CC0 creature SFX: spit_02.ogg ; 80 CC0 creature SFX: spit_03.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_001.ogg ; Kenney Interface Sounds: scratch_002.ogg ; Kenney Interface Sounds: scratch_003.ogg ; Kenney Interface Sounds: scratch_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 236 KB |
| debris_dirt__3.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: spit_01.ogg ; 80 CC0 creature SFX: spit_02.ogg ; 80 CC0 creature SFX: spit_03.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_001.ogg ; Kenney Interface Sounds: scratch_002.ogg ; Kenney Interface Sounds: scratch_003.ogg ; Kenney Interface Sounds: scratch_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 234 KB |
| exp_grenade__0.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: spit_01.ogg ; 80 CC0 creature SFX: spit_03.ogg ; Free Firearm Sound Library: Mossberg/N_26P.wav ; Kenney Sci-fi Sounds: explosionCrunch_000.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: scratch_001.ogg ; Kenney Interface Sounds: scratch_003.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 117 KB |
| exp_grenade__1.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: spit_02.ogg ; 80 CC0 creature SFX: spit_03.ogg ; Free Firearm Sound Library: Nova/O_17P.wav ; Kenney Sci-fi Sounds: explosionCrunch_001.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_001.ogg ; Kenney Interface Sounds: scratch_002.ogg ; Kenney Interface Sounds: scratch_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 99 KB |
| exp_grenade__2.wav | recording, cut and layered | 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: spit_01.ogg ; 80 CC0 creature SFX: spit_02.ogg ; Free Firearm Sound Library: Model 12/K_17P.wav ; Kenney Sci-fi Sounds: explosionCrunch_002.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_001.ogg ; Kenney Interface Sounds: scratch_002.ogg ; Kenney Interface Sounds: scratch_003.ogg ; Kenney Interface Sounds: scratch_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 113 KB |
| exp_grenade__3.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: spit_01.ogg ; 80 CC0 creature SFX: spit_02.ogg ; Free Firearm Sound Library: Savage 10 .300 Blackout/T_17P.wav ; Kenney Sci-fi Sounds: explosionCrunch_003.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_002.ogg ; Kenney Interface Sounds: scratch_003.ogg ; Kenney Interface Sounds: scratch_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 107 KB |
| exp_grenade_far__0.wav | recording, cut and layered | 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: spit_02.ogg ; 80 CC0 creature SFX: spit_03.ogg ; Free Firearm Sound Library: Mossberg/N_26P.wav ; Kenney Sci-fi Sounds: explosionCrunch_000.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_001.ogg ; Kenney Interface Sounds: scratch_002.ogg ; Kenney Interface Sounds: scratch_003.ogg ; Kenney Interface Sounds: scratch_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 144 KB |
| exp_grenade_far__1.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: spit_01.ogg ; Free Firearm Sound Library: Nova/O_17P.wav ; Kenney Sci-fi Sounds: explosionCrunch_001.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: scratch_001.ogg ; Kenney Interface Sounds: scratch_002.ogg ; Kenney Interface Sounds: scratch_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/the-free-firearm-sound-library | 136 KB |
| body_thud__0.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 33 KB |
| body_thud__1.wav | recording, cut and layered | 80 CC0 creature SFX: eat_02.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 34 KB |
| body_thud__2.wav | recording, cut and layered | 80 CC0 creature SFX: eat_03.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 31 KB |
| body_thud__3.wav | recording, cut and layered | 80 CC0 creature SFX: eat_04.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 36 KB |
| body_thud__4.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 33 KB |
| bug_chitter__0.wav | recording, cut and layered | 80 CC0 creature SFX: bug_01.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 38 KB |
| bug_chitter__1.wav | recording, cut and layered | 80 CC0 creature SFX: bug_02.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 25 KB |
| bug_chitter__2.wav | recording, cut and layered | 80 CC0 creature SFX: bug_03.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 37 KB |
| bug_chitter__3.wav | recording, cut and layered | 80 CC0 creature SFX: bug_04.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 44 KB |
| bug_chitter__4.wav | recording, cut and layered | 80 CC0 creature SFX: alien_01.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 30 KB |
| bug_chitter__5.wav | recording, cut and layered | 80 CC0 creature SFX: alien_04.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 42 KB |
| bug_chitter__6.wav | recording, cut and layered | 80 CC0 creature SFX: alien_05.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 38 KB |
| bug_chitter__7.wav | recording, cut and layered | 80 CC0 creature SFX: alien_06.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 37 KB |
| bug_chitter__8.wav | recording, cut and layered | 80 CC0 creature SFX: misc_06.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 34 KB |
| bug_chitter__9.wav | recording, cut and layered | 80 CC0 creature SFX: misc_07.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 29 KB |
| bug_chitter__10.wav | recording, cut and layered | 80 CC0 creature SFX: eat_03.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 21 KB |
| bug_chitter__11.wav | recording, cut and layered | 80 CC0 creature SFX: monster_05.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 31 KB |
| bug_death__0.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: hurt_01.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 77 KB |
| bug_death__1.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: hurt_02.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 75 KB |
| bug_death__2.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: hurt_03.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 67 KB |
| bug_death__3.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: hurt_04.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 70 KB |
| bug_death__4.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: hurt_05.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 75 KB |
| bug_death__5.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: hurt_01.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 77 KB |
| bug_death__6.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: hurt_02.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 75 KB |
| bug_death_mass__0.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: hurt_01.ogg ; 80 CC0 creature SFX: hurt_02.ogg ; 80 CC0 creature SFX: hurt_03.ogg ; 80 CC0 creature SFX: hurt_04.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 225 KB |
| bug_death_mass__1.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; 80 CC0 creature SFX: eat_01.ogg ; 80 CC0 creature SFX: eat_02.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: eat_04.ogg ; 80 CC0 creature SFX: hurt_01.ogg ; 80 CC0 creature SFX: hurt_02.ogg ; 80 CC0 creature SFX: hurt_04.ogg ; 80 CC0 creature SFX: hurt_05.ogg | https://opengameart.org/content/80-cc0-creature-sfx | 211 KB |
| bug_swarm_bed__0.wav | recording, cut and layered | 80 CC0 creature SFX: alien_01.ogg ; 80 CC0 creature SFX: alien_04.ogg ; 80 CC0 creature SFX: alien_05.ogg ; 80 CC0 creature SFX: alien_06.ogg ; 80 CC0 creature SFX: bug_01.ogg ; 80 CC0 creature SFX: bug_02.ogg ; 80 CC0 creature SFX: bug_03.ogg ; 80 CC0 creature SFX: bug_04.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: misc_06.ogg ; 80 CC0 creature SFX: misc_07.ogg ; 80 CC0 creature SFX: monster_05.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Sci-fi Sounds: spaceEngineLow_000.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 1,125 KB |
| bug_swarm_bed__1.wav | recording, cut and layered | 80 CC0 creature SFX: alien_01.ogg ; 80 CC0 creature SFX: alien_04.ogg ; 80 CC0 creature SFX: alien_05.ogg ; 80 CC0 creature SFX: alien_06.ogg ; 80 CC0 creature SFX: bug_01.ogg ; 80 CC0 creature SFX: bug_02.ogg ; 80 CC0 creature SFX: bug_03.ogg ; 80 CC0 creature SFX: bug_04.ogg ; 80 CC0 creature SFX: eat_03.ogg ; 80 CC0 creature SFX: misc_06.ogg ; 80 CC0 creature SFX: misc_07.ogg ; 80 CC0 creature SFX: monster_05.ogg ; Kenney Sci-fi Sounds: slime_001.ogg ; Kenney Sci-fi Sounds: spaceEngineLow_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 1,125 KB |
| link_tone__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: forceField_000.ogg ; Kenney Sci-fi Sounds: spaceEngineLow_002.ogg | https://opengameart.org/content/sci-fi-sounds | 937 KB |
| link_tone__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: forceField_001.ogg ; Kenney Sci-fi Sounds: spaceEngineLow_003.ogg | https://opengameart.org/content/sci-fi-sounds | 937 KB |
| glue_spray__0.wav | recording, cut and layered | 80 CC0 creature SFX: spit_01.ogg ; Kenney Sci-fi Sounds: slime_000.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 49 KB |
| glue_spray__1.wav | recording, cut and layered | 80 CC0 creature SFX: spit_02.ogg ; Kenney Sci-fi Sounds: slime_000.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 78 KB |
| glue_spray__2.wav | recording, cut and layered | 80 CC0 creature SFX: spit_03.ogg ; Kenney Sci-fi Sounds: slime_000.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 56 KB |
| glue_spray__3.wav | recording, cut and layered | 80 CC0 creature SFX: spit_01.ogg ; Kenney Sci-fi Sounds: slime_000.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 56 KB |
| glue_spray__4.wav | recording, cut and layered | 80 CC0 creature SFX: spit_02.ogg ; Kenney Sci-fi Sounds: slime_000.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 70 KB |
| glue_splash__0.wav | recording, cut and layered | 80 CC0 creature SFX: burble_01.ogg ; 80 CC0 creature SFX: eat_01.ogg ; Kenney Sci-fi Sounds: slime_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 125 KB |
| glue_splash__1.wav | recording, cut and layered | 80 CC0 creature SFX: burble_02.ogg ; 80 CC0 creature SFX: eat_02.ogg ; Kenney Sci-fi Sounds: slime_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 103 KB |
| glue_splash__2.wav | recording, cut and layered | 80 CC0 creature SFX: burble_01.ogg ; 80 CC0 creature SFX: eat_03.ogg ; Kenney Sci-fi Sounds: slime_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 126 KB |
| glue_splash__3.wav | recording, cut and layered | 80 CC0 creature SFX: burble_02.ogg ; 80 CC0 creature SFX: eat_04.ogg ; Kenney Sci-fi Sounds: slime_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 103 KB |
| glue_splash__4.wav | recording, cut and layered | 80 CC0 creature SFX: burble_01.ogg ; 80 CC0 creature SFX: eat_01.ogg ; Kenney Sci-fi Sounds: slime_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 126 KB |
| heave__0.wav | recording, cut and layered | 80 CC0 creature SFX: monster_04.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg ; Kenney Sci-fi Sounds: slime_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 242 KB |
| heave__1.wav | recording, cut and layered | 80 CC0 creature SFX: monster_07.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg ; Kenney Sci-fi Sounds: slime_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 210 KB |
| heave__2.wav | recording, cut and layered | 80 CC0 creature SFX: weird_04.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg ; Kenney Sci-fi Sounds: slime_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 209 KB |
| heave__3.wav | recording, cut and layered | 80 CC0 creature SFX: weird_05.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_000.ogg ; Kenney Sci-fi Sounds: slime_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/sci-fi-sounds | 190 KB |
| hit_shell__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_000.ogg ; Kenney Interface Sounds: glass_001.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 31 KB |
| hit_shell__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_001.ogg ; Kenney Interface Sounds: glass_002.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 20 KB |
| hit_shell__2.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_002.ogg ; Kenney Interface Sounds: glass_003.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 22 KB |
| hit_shell__3.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_003.ogg ; Kenney Interface Sounds: glass_004.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 32 KB |
| hit_shell__4.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_004.ogg ; Kenney Interface Sounds: glass_005.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 14 KB |
| hit_shell__5.wav | recording, cut and layered | Kenney Sci-fi Sounds: explosionCrunch_000.ogg ; Kenney Interface Sounds: glass_006.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 15 KB |
| kit_fall__0.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; Kenney Sci-fi Sounds: impactMetal_000.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg ; Kenney Interface Sounds: drop_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 30 KB |
| kit_fall__1.wav | recording, cut and layered | 80 CC0 creature SFX: eat_02.ogg ; Kenney Sci-fi Sounds: impactMetal_001.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg ; Kenney Interface Sounds: drop_002.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 35 KB |
| kit_fall__2.wav | recording, cut and layered | 80 CC0 creature SFX: eat_03.ogg ; Kenney Sci-fi Sounds: impactMetal_002.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg ; Kenney Interface Sounds: drop_003.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 29 KB |
| kit_fall__3.wav | recording, cut and layered | 80 CC0 creature SFX: eat_04.ogg ; Kenney Sci-fi Sounds: impactMetal_003.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg ; Kenney Interface Sounds: drop_004.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 44 KB |
| kit_fall__4.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; Kenney Sci-fi Sounds: impactMetal_004.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg ; Kenney Interface Sounds: drop_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 22 KB |
| dig__0.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds | 69 KB |
| dig__1.wav | recording, cut and layered | 80 CC0 creature SFX: eat_02.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: scratch_002.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds | 68 KB |
| dig__2.wav | recording, cut and layered | 80 CC0 creature SFX: eat_03.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_003.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds | 57 KB |
| dig__3.wav | recording, cut and layered | 80 CC0 creature SFX: eat_04.ogg ; Kenney Interface Sounds: drop_001.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_004.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds | 67 KB |
| dig__4.wav | recording, cut and layered | 80 CC0 creature SFX: eat_01.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_005.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds | 69 KB |
| dig__5.wav | recording, cut and layered | 80 CC0 creature SFX: eat_02.ogg ; Kenney Interface Sounds: drop_002.ogg ; Kenney Interface Sounds: drop_003.ogg ; Kenney Interface Sounds: drop_004.ogg ; Kenney Interface Sounds: scratch_001.ogg | https://opengameart.org/content/80-cc0-creature-sfx, https://opengameart.org/content/interface-sounds | 67 KB |
| thump__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: impactMetal_001.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds | 87 KB |
| thump__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: impactMetal_001.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds | 87 KB |
| thump__2.wav | recording, cut and layered | Kenney Sci-fi Sounds: impactMetal_001.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds | 87 KB |
| thump__3.wav | recording, cut and layered | Kenney Sci-fi Sounds: impactMetal_001.ogg ; Kenney Sci-fi Sounds: lowFrequency_explosion_001.ogg | https://opengameart.org/content/sci-fi-sounds | 87 KB |
| tank_engine__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: engineCircular_001.ogg ; Kenney Sci-fi Sounds: spaceEngineLow_000.ogg ; Kenney Sci-fi Sounds: spaceEngine_003.ogg | https://opengameart.org/content/sci-fi-sounds | 562 KB |
| tank_engine__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: engineCircular_001.ogg ; Kenney Sci-fi Sounds: spaceEngineLow_004.ogg ; Kenney Sci-fi Sounds: spaceEngine_003.ogg | https://opengameart.org/content/sci-fi-sounds | 562 KB |
| steam_engine__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: engineCircular_000.ogg ; Kenney Sci-fi Sounds: thrusterFire_003.ogg | https://opengameart.org/content/sci-fi-sounds | 562 KB |
| steam_engine__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: engineCircular_000.ogg ; Kenney Sci-fi Sounds: thrusterFire_001.ogg | https://opengameart.org/content/sci-fi-sounds | 563 KB |
| horn__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: forceField_002.ogg ; Kenney Interface Sounds: bong_001.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 188 KB |
| horn__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: forceField_003.ogg ; Kenney Interface Sounds: bong_001.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 187 KB |
| ui_click__0.wav | recording, cut and layered | Kenney Interface Sounds: click_001.ogg | https://opengameart.org/content/interface-sounds | 9 KB |
| ui_click__1.wav | recording, cut and layered | Kenney Interface Sounds: click_004.ogg | https://opengameart.org/content/interface-sounds | 2 KB |
| ui_click__2.wav | recording, cut and layered | Kenney Interface Sounds: select_001.ogg | https://opengameart.org/content/interface-sounds | 3 KB |
| ui_click__3.wav | recording, cut and layered | Kenney Interface Sounds: select_002.ogg | https://opengameart.org/content/interface-sounds | 3 KB |
| ui_click__4.wav | recording, cut and layered | Kenney Interface Sounds: select_007.ogg | https://opengameart.org/content/interface-sounds | 5 KB |
| ui_click__5.wav | recording, cut and layered | Kenney Interface Sounds: select_008.ogg | https://opengameart.org/content/interface-sounds | 5 KB |
| ui_order__0.wav | recording, cut and layered | Kenney Sci-fi Sounds: computerNoise_000.ogg ; Kenney Interface Sounds: switch_002.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 14 KB |
| ui_order__1.wav | recording, cut and layered | Kenney Sci-fi Sounds: computerNoise_001.ogg ; Kenney Interface Sounds: switch_004.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 15 KB |
| ui_order__2.wav | recording, cut and layered | Kenney Sci-fi Sounds: computerNoise_002.ogg ; Kenney Interface Sounds: toggle_001.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 11 KB |
| ui_order__3.wav | recording, cut and layered | Kenney Sci-fi Sounds: computerNoise_003.ogg ; Kenney Interface Sounds: toggle_003.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 11 KB |
| ui_order__4.wav | recording, cut and layered | Kenney Sci-fi Sounds: computerNoise_000.ogg ; Kenney Interface Sounds: switch_006.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 14 KB |
| ui_order__5.wav | recording, cut and layered | Kenney Sci-fi Sounds: computerNoise_001.ogg ; Kenney Interface Sounds: toggle_002.ogg | https://opengameart.org/content/interface-sounds, https://opengameart.org/content/sci-fi-sounds | 11 KB |
| ui_done__0.wav | recording, cut and layered | Kenney Interface Sounds: confirmation_001.ogg | https://opengameart.org/content/interface-sounds | 26 KB |
| ui_done__1.wav | recording, cut and layered | Kenney Interface Sounds: confirmation_002.ogg | https://opengameart.org/content/interface-sounds | 47 KB |
| ui_done__2.wav | recording, cut and layered | Kenney Interface Sounds: confirmation_003.ogg | https://opengameart.org/content/interface-sounds | 29 KB |
| ui_done__3.wav | recording, cut and layered | Kenney Interface Sounds: confirmation_004.ogg | https://opengameart.org/content/interface-sounds | 44 KB |
| smoke_burst__0.wav | recording, cut and layered | Free Firearm Sound Library: Nova/O_21P.wav ; Kenney Sci-fi Sounds: thrusterFire_000.ogg | https://opengameart.org/content/the-free-firearm-sound-library, https://opengameart.org/content/sci-fi-sounds | 127 KB |
| smoke_burst__1.wav | recording, cut and layered | Free Firearm Sound Library: Mossberg/N_30P.wav ; Kenney Sci-fi Sounds: thrusterFire_001.ogg | https://opengameart.org/content/the-free-firearm-sound-library, https://opengameart.org/content/sci-fi-sounds | 127 KB |
| smoke_burst__2.wav | recording, cut and layered | Free Firearm Sound Library: Model 12/K_22P.wav ; Kenney Sci-fi Sounds: thrusterFire_002.ogg | https://opengameart.org/content/the-free-firearm-sound-library, https://opengameart.org/content/sci-fi-sounds | 127 KB |
| smoke_burst__3.wav | recording, cut and layered | Free Firearm Sound Library: Nova/O_21P.wav ; Kenney Sci-fi Sounds: thrusterFire_003.ogg | https://opengameart.org/content/the-free-firearm-sound-library, https://opengameart.org/content/sci-fi-sounds | 120 KB |
| bug_gas__0.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; Kenney Sci-fi Sounds: thrusterFire_002.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/80-cc0-creature-sfx | 469 KB |
| bug_gas__1.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; Kenney Sci-fi Sounds: thrusterFire_003.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/80-cc0-creature-sfx | 432 KB |
| bug_gas__2.wav | recording, cut and layered | 80 CC0 creature SFX: breath.ogg ; Kenney Sci-fi Sounds: thrusterFire_004.ogg | https://opengameart.org/content/sci-fi-sounds, https://opengameart.org/content/80-cc0-creature-sfx | 428 KB |

## Sound (task 8a, downloaded 2026-11-30; raw packs kept on E:\Dirtside-data\audio, never in the project)
Every older file in assets/audio is listed below (the Build 4 section above lists the rest; 349 files, 65.7 MB in all,
mono 16-bit 48 kHz). "recording" = sliced from a real recording; "made" = synthesised by this project's code
(src/Dirtside/Audio/SoundBuild.cs, Dirtside --build-sounds), some with a real recording mixed in as a layer.
The bank is rebuilt from the staged sources with tools/audio/stage_sources.sh and Dirtside --build-sounds.

Sources (all CC0 1.0, https://creativecommons.org/publicdomain/zero/1.0/ ; no attribution required, given anyway):
- **The Free Firearm Sound Library** ("Prepared SFX Library.7z", 194 MB), by Ben Jaszczak, Brian Nelson, Kevin Heras
  and Matthew Nanney: https://opengameart.org/content/the-free-firearm-sound-library . Used: AR-15, AK-47,
  Springfield 1917 (.30-06), Mosin Nagant, Carl Gustav M45, Colt 1911 (near and mid-distance takes).
- **Kenney, Impact Sounds** (kenney_impact-sounds.zip, 0.8 MB): https://kenney.nl/assets/impact-sounds . Used:
  footstep_snow_000-004, impactMetal_*, impactSoft_medium_* (as layers).
- **25 CC0 bang / firework SFX** (25-CC0-bang-sfx.zip, 1.4 MB): https://opengameart.org/content/25-cc0-bang-firework-sfx .
  Used: bang_01-10 (cook-off pops), cannon_01-05 (layers in blasts and the tank gun).
- **Muffled Distant Explosion** by NenadSimic (0.9 MB): https://opengameart.org/content/muffled-distant-explosion .
  Used as a layer in one far 155 mm blast.
- Downloaded and checked but not shipped: "150 Combat Sound Effects" (CC0 compilation, mostly game/magic sounds):
  https://opengameart.org/content/150-combat-sound-effects .

Sound output: OpenAL Soft (OpenAL32.dll from the Ahwoo.Brutal.OpenAl.Native package; LGPL 2.1, loaded as a separate
library; its licence files ship in the package's LICENSES folder) through the BRUTAL OpenAl bindings.

| File | Kind | What | Source | Size |
|---|---|---|---|---|
| shot_556_near__0.wav | recording | Free Firearm Sound Library: AR-15 (5.56x45), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_556_near__1.wav | recording | Free Firearm Sound Library: AR-15 (5.56x45), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_556_auto__0.wav | recording | Free Firearm Sound Library: AR-15 (5.56x45), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_556_auto__1.wav | recording | Free Firearm Sound Library: AR-15 (5.56x45), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_556_far__0.wav | recording | Free Firearm Sound Library: AR-15 (5.56x45), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 114 KB |
| shot_556_far__1.wav | recording | Free Firearm Sound Library: AR-15 (5.56x45), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 225 KB |
| shot_556_far__2.wav | recording | Free Firearm Sound Library: AR-15 (5.56x45), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 114 KB |
| shot_762x39_near__0.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_762x39_near__1.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_762x39_near__2.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_762x39_near__3.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_762x39_auto__0.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_762x39_auto__1.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_762x39_auto__2.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_762x39_auto__3.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_762x39_far__0.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 225 KB |
| shot_762x39_far__1.wav | recording | Free Firearm Sound Library: AK-47 (7.62x39), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 225 KB |
| shot_3006_near__0.wav | recording | Free Firearm Sound Library: Springfield 1917 (.30-06), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_3006_near__1.wav | recording | Free Firearm Sound Library: Springfield 1917 (.30-06), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_3006_auto__0.wav | recording | Free Firearm Sound Library: Springfield 1917 (.30-06), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_3006_auto__1.wav | recording | Free Firearm Sound Library: Springfield 1917 (.30-06), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_3006_far__0.wav | recording | Free Firearm Sound Library: Springfield 1917 (.30-06), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 113 KB |
| shot_3006_far__1.wav | recording | Free Firearm Sound Library: Springfield 1917 (.30-06), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 225 KB |
| shot_3006_far__2.wav | recording | Free Firearm Sound Library: Springfield 1917 (.30-06), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 114 KB |
| shot_762r_near__0.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_762r_near__1.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_762r_near__2.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_762r_near__3.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_762r_auto__0.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_762r_auto__1.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_762r_auto__2.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_762r_auto__3.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_762r_far__0.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 118 KB |
| shot_762r_far__1.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 120 KB |
| shot_762r_far__2.wav | recording | Free Firearm Sound Library: Mosin Nagant (7.62x54R), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 120 KB |
| shot_9mm_near__0.wav | recording | Free Firearm Sound Library: Carl Gustav M45 (9 mm), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_9mm_near__1.wav | recording | Free Firearm Sound Library: Carl Gustav M45 (9 mm), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_9mm_near__2.wav | recording | Free Firearm Sound Library: Carl Gustav M45 (9 mm), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_9mm_auto__0.wav | recording | Free Firearm Sound Library: Carl Gustav M45 (9 mm), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_9mm_auto__1.wav | recording | Free Firearm Sound Library: Carl Gustav M45 (9 mm), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_9mm_auto__2.wav | recording | Free Firearm Sound Library: Carl Gustav M45 (9 mm), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_9mm_far__0.wav | recording | Free Firearm Sound Library: Carl Gustav M45 (9 mm), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 119 KB |
| shot_9mm_far__1.wav | recording | Free Firearm Sound Library: Carl Gustav M45 (9 mm), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 119 KB |
| shot_9mm_far__2.wav | recording | Free Firearm Sound Library: Carl Gustav M45 (9 mm), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 225 KB |
| shot_45_near__0.wav | recording | Free Firearm Sound Library: Colt 1911 (.45), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_45_near__1.wav | recording | Free Firearm Sound Library: Colt 1911 (.45), near | https://opengameart.org/content/the-free-firearm-sound-library | 80 KB |
| shot_45_auto__0.wav | recording | Free Firearm Sound Library: Colt 1911 (.45), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_45_auto__1.wav | recording | Free Firearm Sound Library: Colt 1911 (.45), near, tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 23 KB |
| shot_45_far__0.wav | recording | Free Firearm Sound Library: Colt 1911 (.45), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 113 KB |
| shot_45_far__1.wav | recording | Free Firearm Sound Library: Colt 1911 (.45), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 113 KB |
| shot_45_far__2.wav | recording | Free Firearm Sound Library: Colt 1911 (.45), mid distance, low-passed with added echo | https://opengameart.org/content/the-free-firearm-sound-library | 165 KB |
| shot_50_near__0.wav | recording | made from the .30-06 recording (slowed) + synthesised thump | https://opengameart.org/content/the-free-firearm-sound-library | 108 KB |
| shot_50_auto__0.wav | recording | made from the .30-06 recording (slowed), tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 28 KB |
| shot_50_near__1.wav | recording | made from the .30-06 recording (slowed) + synthesised thump | https://opengameart.org/content/the-free-firearm-sound-library | 108 KB |
| shot_50_auto__1.wav | recording | made from the .30-06 recording (slowed), tail shortened | https://opengameart.org/content/the-free-firearm-sound-library | 28 KB |
| shot_50_far__0.wav | recording | made from the .30-06 mid-distance recording (slowed) | https://opengameart.org/content/the-free-firearm-sound-library | 137 KB |
| shot_50_far__1.wav | recording | made from the .30-06 mid-distance recording (slowed) | https://opengameart.org/content/the-free-firearm-sound-library | 280 KB |
| clip_ping__0.wav | made | synthesised | made for this project | 47 KB |
| clip_ping__1.wav | made | synthesised | made for this project | 47 KB |
| strike_snow__0.wav | made | synthesised | made for this project | 11 KB |
| strike_snow__1.wav | made | synthesised | made for this project | 11 KB |
| strike_snow__2.wav | made | synthesised | made for this project | 11 KB |
| strike_snow__3.wav | made | synthesised | made for this project | 11 KB |
| exp_155_near__0.wav | made | synthesised + fireworks-cannon recording (slowed) as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 516 KB |
| exp_155_near__1.wav | made | synthesised + fireworks-cannon recording (slowed) as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 516 KB |
| exp_155_near__2.wav | made | synthesised + fireworks-cannon recording (slowed) as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 516 KB |
| exp_81_near__0.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 244 KB |
| exp_81_near__1.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 244 KB |
| exp_81_near__2.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 244 KB |
| exp_tankhe_near__0.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 375 KB |
| exp_tankhe_near__1.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 375 KB |
| exp_grenade_near__0.wav | made | synthesised + fireworks bang recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 150 KB |
| exp_grenade_near__1.wav | made | synthesised + fireworks bang recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 150 KB |
| exp_grenade_near__2.wav | made | synthesised + fireworks bang recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 150 KB |
| exp_mine_near__0.wav | made | synthesised | made for this project | 516 KB |
| exp_mine_near__1.wav | made | synthesised | made for this project | 516 KB |
| exp_delay_near__0.wav | made | synthesised | made for this project | 422 KB |
| exp_delay_near__1.wav | made | synthesised | made for this project | 422 KB |
| exp_airburst_near__0.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 422 KB |
| exp_airburst_near__1.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 422 KB |
| exp_airburst_far__0.wav | made | synthesised | made for this project | 422 KB |
| exp_30mm_hit__0.wav | made | synthesised + fireworks bang recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 103 KB |
| exp_30mm_hit__1.wav | made | synthesised + fireworks bang recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 103 KB |
| exp_30mm_hit__2.wav | made | synthesised + fireworks bang recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 103 KB |
| exp_rpg_hull__0.wav | made | synthesised + Kenney metal impact (CC0) as a layer | made here + https://kenney.nl/assets/impact-sounds | 206 KB |
| exp_rpg_hull__1.wav | made | synthesised + Kenney metal impact (CC0) as a layer | made here + https://kenney.nl/assets/impact-sounds | 206 KB |
| debris_earth__0.wav | made | synthesised grit + Kenney soft impacts (CC0) | made here + https://kenney.nl/assets/impact-sounds | 263 KB |
| debris_earth__1.wav | made | synthesised grit + Kenney soft impacts (CC0) | made here + https://kenney.nl/assets/impact-sounds | 263 KB |
| debris_earth__2.wav | made | synthesised grit + Kenney soft impacts (CC0) | made here + https://kenney.nl/assets/impact-sounds | 263 KB |
| debris_metal__0.wav | made | Kenney metal impacts (CC0) scattered + synthesised grit | made here + https://kenney.nl/assets/impact-sounds | 206 KB |
| debris_metal__1.wav | made | Kenney metal impacts (CC0) scattered + synthesised grit | made here + https://kenney.nl/assets/impact-sounds | 206 KB |
| debris_metal__2.wav | made | Kenney metal impacts (CC0) scattered + synthesised grit | made here + https://kenney.nl/assets/impact-sounds | 206 KB |
| snow_whumpf__0.wav | made | synthesised | made for this project | 66 KB |
| snow_whumpf__1.wav | made | synthesised | made for this project | 66 KB |
| gun_tank_near__0.wav | made | synthesised + fireworks-cannon recording (slowed) as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 422 KB |
| gun_tank_near__1.wav | made | synthesised + fireworks-cannon recording (slowed) as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 422 KB |
| gun_tank_far__0.wav | made | synthesised | made for this project | 469 KB |
| rocket_launch__0.wav | made | synthesised | made for this project | 150 KB |
| rocket_launch__1.wav | made | synthesised | made for this project | 150 KB |
| rocket_flight__0.wav | made | synthesised | made for this project | 234 KB |
| engine_tank__0.wav | made | synthesised | made for this project | 375 KB |
| engine_truck__0.wav | made | synthesised | made for this project | 375 KB |
| tracks__0.wav | made | synthesised + Kenney metal impacts (CC0) slowed | made here + https://kenney.nl/assets/impact-sounds | 281 KB |
| tyres_snow__0.wav | made | synthesised | made for this project | 281 KB |
| fire__0.wav | made | synthesised | made for this project | 563 KB |
| cookoff_pop__0.wav | recording | 25 CC0 bang/firework SFX: bang_01 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 97 KB |
| cookoff_pop__1.wav | recording | 25 CC0 bang/firework SFX: bang_02 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 84 KB |
| cookoff_pop__2.wav | recording | 25 CC0 bang/firework SFX: bang_03 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 102 KB |
| cookoff_pop__3.wav | recording | 25 CC0 bang/firework SFX: bang_04 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 102 KB |
| cookoff_pop__4.wav | recording | 25 CC0 bang/firework SFX: bang_05 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 104 KB |
| cookoff_pop__5.wav | recording | 25 CC0 bang/firework SFX: bang_06 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 128 KB |
| cookoff_pop__6.wav | recording | 25 CC0 bang/firework SFX: bang_07 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 86 KB |
| cookoff_pop__7.wav | recording | 25 CC0 bang/firework SFX: bang_08 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 82 KB |
| cookoff_pop__8.wav | recording | 25 CC0 bang/firework SFX: bang_09 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 104 KB |
| cookoff_pop__9.wav | recording | 25 CC0 bang/firework SFX: bang_10 (recording) | https://opengameart.org/content/25-cc0-bang-firework-sfx | 129 KB |
| cookoff_crackle__0.wav | made | synthesised | made for this project | 23 KB |
| cookoff_crackle__1.wav | made | synthesised | made for this project | 23 KB |
| cookoff_crackle__2.wav | made | synthesised | made for this project | 23 KB |
| cookoff_crackle__3.wav | made | synthesised | made for this project | 23 KB |
| cookoff_crackle__4.wav | made | synthesised | made for this project | 23 KB |
| cookoff_crackle__5.wav | made | synthesised | made for this project | 23 KB |
| cookoff_secondary__0.wav | made | synthesised + Kenney metal impacts (CC0) | made here + https://kenney.nl/assets/impact-sounds | 563 KB |
| cookoff_secondary__1.wav | made | synthesised + Kenney metal impacts (CC0) | made here + https://kenney.nl/assets/impact-sounds | 563 KB |
| smoke_pop__0.wav | made | synthesised | made for this project | 19 KB |
| smoke_hiss__0.wav | made | synthesised | made for this project | 281 KB |
| wind__0.wav | made | synthesised | made for this project | 1,125 KB |
| wind__1.wav | made | synthesised | made for this project | 1,125 KB |
| step_snow__0.wav | recording | Kenney Impact Sounds: footstep_snow_000 (recording) | https://kenney.nl/assets/impact-sounds | 35 KB |
| step_snow__1.wav | recording | Kenney Impact Sounds: footstep_snow_001 (recording) | https://kenney.nl/assets/impact-sounds | 35 KB |
| step_snow__2.wav | recording | Kenney Impact Sounds: footstep_snow_002 (recording) | https://kenney.nl/assets/impact-sounds | 35 KB |
| step_snow__3.wav | recording | Kenney Impact Sounds: footstep_snow_003 (recording) | https://kenney.nl/assets/impact-sounds | 35 KB |
| step_snow__4.wav | recording | Kenney Impact Sounds: footstep_snow_004 (recording) | https://kenney.nl/assets/impact-sounds | 35 KB |
| crawl_snow__0.wav | made | synthesised | made for this project | 42 KB |
| crawl_snow__1.wav | made | synthesised | made for this project | 42 KB |
| crawl_snow__2.wav | made | synthesised | made for this project | 42 KB |

## Ground (made for this project)
`textures/ground/*` come from `tools/textures/build_ground.py`: grass, clods, chalk and noise are drawn from seeded noise; mud and planks are the Poly Haven sets listed above, repacked. `models/dead_tree_*.glb` come from `tools/blender/build_dead_trees.py`.
- `assets/textures/places`: made by `tools/blender/humans/make_materials.py`; its timber, burlap and earth layers are resized from the sets credited above.
