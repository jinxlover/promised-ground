# b5-look-sheet (Build 5, wave 1, item 32): report

Branch `track/b5-look-sheet` (code, script) in `E:/Dirtside-data/wt/b5-look-sheet`. Art branch `art/b5-look` in `E:/Dirtside-data/wt/b5-look-sheet-art` (the track's commits plus the new palette in planet.json; NOT approved). Renders: `E:/Dirtside-data/build5-prep/look-renders` (OWNER_LOOP.md round 1).

## Done
- [x] 1. Every look value from data. planet.json "look" now holds the sun, sky, haze, grade, water, liquids, and every colour the shaders and minimap held as constants (sky glow, cloud shades, haze tint, grade cool/warm/toe, crater wall light, grass, far grass, pressed stems, earth, mud, chalk, scorch, char, ash, dug, far land, shallow water, unseen ground, grass blades, clods, stones, minimap). Shaders read them as `LOOK(LOOK_*)` slots of a new `lookColour[48]` array in the frame block (FrameLighting.cs / lighting.glsl). On build5 they are TODAY's values: nothing changes on screen. 12 more slots for the new planet (fungus mat/flesh/caps, spores, spires, ribs, basalt, glow, trodden, tephra, wild ash, drifts) hold today's nearest colours and nothing draws them yet (look-wire W4).
- Every key is required: a missing one stops the load naming it (System.Text.Json required properties); a colour without 3 numbers is refused by name. `PlanetLook` moved to `src/Dirtside.Sim/War/PlanetLook.cs`; `BattleData.GameLook` reads the built-in one (minimap, renderer default).
- `OpenAir.Clear` and `SunLight.Dirtside` removed; LensTests and B5ContractsTests read the look from data.
- [x] 2. `Dirtside.Tool heights --seed N --out FILE [--size] [--at ship|hive|front|wild|X,Z] [--across] [--step]`: FILE.bin (64-byte head, float32 heights, byte layers kind/water/wet/bare/road/wood) and FILE.json (head, the game's trees).
- [x] 3. `tools/blender/build_looksheet.py`: builds the land, renders A-D and insets in Blender (CPU Cycles), lays out `look_sheet_r1.png` beside 60_approved_wide.jpg and ring_open.webp. Whole run 395 s under `python tools/run.py --max 20 -- python tools/blender/build_looksheet.py`.

## Files touched outside the owned list (no wave 1 clash)
ground.frag, ground_common.glsl, ground_grass.vert, ground_stones.vert (constants to LOOK slots only; look-wire W4 owns them next), Ground/LandMap.cs (minimap colours from the look), War/Build5Data.cs (record moved out), tests B5ContractsTests.cs (one line). View.cs untouched.

## Checks (tests/Dirtside.Tests/LookSheetTests.cs), each seen failing once
- The look loads; removing sun, haze, grassDamp, stoneChalk or mapWater fails naming the key; a 2-number colour fails naming it. Broken by dropping `JsonRequired` from Sun: failed.
- Shader slots match the data (LOOK_SLOTS, every define's number and name). Broken by swapping LOOK_ASH and LOOK_DUG: failed.
- Heights writes 64 + 31*31*10 bytes for a small seed. Broken by dropping the wood layer: failed.
- LensTests read data: broken by removing sunToward from planet.json: failed. Shaders compile (B5Contracts check) and settings descriptions (ChangeTests) pass.

## Could not do / left for others
- Nothing in game changes until the owner's yes; drawing fungus, spires, cracks, black-glass water in the game is look-wire W4.
- The sheet's soldiers wear a stand-in paint laid on by height (the game's paint masks are a texture); buildings are boxes.

## Please try (owner)
1. Look at `look_sheet_r1.png`: does the planet read as hellish and alien? What to change?
2. Insets: can you pick the soldier and the bug on ash and on fungus?
3. D: is the bug juice clearly different from the blood and from the fungus?

## Questions for the owner
1. I made the sun whiter than the plan's guess (amber light turned the fungus brown) and the horizon darker (far land washed out). Keep that?
2. Render A uses a low film tilt so the sky shows; the player's camera looks down too steeply to see sky. Fine?
3. The plan's landing ring had cooling glow cracks; your rule (no glow within 1.5 km of a start) wins, so they are dark. Right?

## Review (wave 1 review, 5 Dec)
Read the whole diff against build5, the renders and OWNER_LOOP.md. Step 1 (all of AC section 1's constants now come from planet.json "look", today's values, missing keys fail by name, `OpenAir.Clear`/`SunLight.Dirtside` gone), step 2's palette (art branch), the heights command and renders A-D (spoil bank and foxholes in B, red blood beside purple juice in D) hold up.
Fixed:
- **Missing: AC step 2's far smoke columns in the sky.** Nothing drew them in the game (only the Blender sheet had them). Added to `ground_sky.frag`: up to 8 columns on fixed bearings, leaning and widening as they climb, noise read only inside a column. Driven by a new look slot `skySmoke` [how many, how high, how dark] (`LOOK_SKY_SMOKE` 47, `PlanetLook.SkySmoke`, required). build5: 0 columns, nothing changes on screen. Art branch: 5 columns (merged track into art/b5-look, the art palette kept).
- **The sheet always saved as `look_sheet_r1.png`**, so round 2 would overwrite round 1 (OWNER_LOOP: never overwrite). Now it takes the next free round number (or `--round N`) and refuses an existing one before rendering.
Checks run once after the fix: LookSheetTests, LensTests, the shader-compile check: 7 passed.
For look-wire (not this track's files): the flooded-trench water colour is still a constant in `ground_trench.frag:17` (`0.060, 0.048, 0.034`, brown); it should read black glass like `look.water`.
