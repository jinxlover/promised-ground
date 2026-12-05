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

## Sound (task 8a, downloaded 2026-11-30; raw packs kept on E:\Dirtside-data\audio, never in the project)
Every file in assets/audio is listed below: what it is, where it came from, licence and size (139 files, 24.2 MB,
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
| exp_155_far__0.wav | made | synthesised + 'Muffled Distant Explosion' recording as a layer | made here + https://opengameart.org/content/muffled-distant-explosion | 609 KB |
| exp_155_far__1.wav | made | synthesised | made for this project | 609 KB |
| exp_81_near__0.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 244 KB |
| exp_81_near__1.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 244 KB |
| exp_81_near__2.wav | made | synthesised + fireworks-cannon recording as a layer | made here + https://opengameart.org/content/25-cc0-bang-firework-sfx | 244 KB |
| exp_81_far__0.wav | made | synthesised | made for this project | 328 KB |
| exp_81_far__1.wav | made | synthesised | made for this project | 328 KB |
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
