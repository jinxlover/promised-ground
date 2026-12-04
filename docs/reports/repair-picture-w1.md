# Repair of W1's picture: report

Branch `join/w1`, 4 December 2026. **One repair round on the judges' findings, done.** Nobody but me has judged the result.
**Look at** `E:/Dirtside-data/out/repair/`: `s11_151_*`, `s2_169_*`, `s2_60_wide`, `stand_*` (the judges' seeds and times; `s11_151_wide` is their exact view, the others are close to theirs), `gate_scene.png`, `clip.mp4` (8 s), `clip_sheet.png`, `bugs/`, `bench.txt`, `ab.txt`.

## What changed, worst finding first
1. **Beadle and Censer have real models** from the Shoveller's kit (`tools/blender/bugs/beadle.py`, `censer.py`): comb and long feelers; spout, glands and its own spraying clip. Torn pieces and all ten clips each.
2. **Living, dead and men differ by value.** The dead go dull, dark and dusty in 10 s and sink together; torn pieces too. Living backs catch the sun. Sky light in shadows is 1.6 times what it was. Helmets are pale, the trench is lighter.
3. **Small bursts are spikes of earth** of unequal length round a hot heart, with only thin dust as a volume. **Big ones** are about a third taller, glow from the creases, throw smoking lumps.
4. **Smoke:** no stripes, never black inside, nothing before the lens, sunlit cotton with cool shade, thins to a veil; what is left hangs for about 15 s. Muzzle smoke and tracers vary and fade.
5. **Ground** (`Ground/WarGround.cs`, picture only, never height): churned belts, old paths, furrows, thrown earth round shell holes, mud where many feet go, shrubs, stumps, wire, traps, sandbags, boards; shells break them. Water is brown with wet borders.
6. **Weight** (picture only): big bodies wheel slowly, are moved apart when the rules let them overlap, small ones climb over the dead and over big backs. The dead fall at their own slant; a fifth of the legs come off.
7. **One family of shells:** every material is drawn most of the way to umber grey; rims broken by dirt. 8. **Firing line:** men an arm apart, ducking and reloading in turn, on a boarded step.

## Speed (RTX 3060, 1080p normal; **the user's Dota 2 was open all the time**, so no clean number exists)
SSAO takes 0.83 to 0.94 ms on a free card: compare it first. Old (0f03309) and new one after the other, card time:
| | Old | New |
|---|---|---|
| Seed 4, camera still (SSAO 2.0 / 2.3) | 31.8 ms | 29.5 ms |
| Seed 4, camera moving (2.6 / 1.7) | 43.8, shadows 10.4 | 23.9, **shadows 2.2** |
| 10,000 bugs (1.0 / 1.2) | 20.5 | 19.6 |

Last runs as measured: battle 44 fps, moving 41, 10,000 bugs 38, stand-in 32 (its smoke costs 8.6 ms, 3 more than before: thin smoke is marched further).
**`--live gate --bugs 3400 --men 200 --from 14 --focus -62,0,150,0,42 --bench` is the gate scene:** 4,244 bodies in view, 14 clouds, 56 deaths a second, 200 men. **37 fps, SSAO 1.63, so the gate's 45 is NOT shown.** On a free card I estimate 55 to 60. Run it again with no game open.
- Shadows: each cascade's still map is kept for itself and moves in strides. New ground squares a frame are capped. Lighter far bodies and pieces.
- The bench now prints bodies in view, clouds, deaths a second, SSAO, and what made its worst frames.

## Checks
129 tests of the touched parts pass. Vulkan validation with synchronisation found 11 errors of mine; after the fixes a battle with a moving camera shows none. Asset check passes for both new bugs (older failures remain: truck, soldiers, two trees, total texture memory).

## Not done, weak spots
- **Two frames in flight:** not done; it touches every buffer the processor writes. Frames still wait for the card. Hitches: the worst 1% is 31 to 42 ms here, mostly the card.
- Chimney smoke casts no shadow. Shell holes lie where the rules put them, all of one shape. Furrows are faint. Bushes are small dead trees.
- A body moved aside stands up to 0.6 of its height from where the rules have it; when the rules stop overlaps this does nothing.
- Turning big bodies follow the rules late, so they may walk a little sideways. Dust of a small burst still shows a round edge now and then.
- Rules findings (memory on the country map, steward spikes, hash) are the other repairer's. 7 GB of private memory and the pipeline warnings: untouched.
- Stand-ins left: factory trades, colonists, bug chambers.

Edits outside the picture: `tools/blender/check_assets.py` (budget of the two bugs). `src/Dirtside.Sim` is untouched.
