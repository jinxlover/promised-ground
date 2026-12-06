# b4-ground: ground that shelling wears down, but never digs into a pit (item 7)

Branch `track/b4-ground`, worktree `E:/Dirtside-data/wt/b4-ground`, cut from `build4` (52eae98). Plan P steps 2-10, critic 2.5. Done.

## What was built
- **Floor under every crater.** Each spot has a floor 2.5 m (`maxDepth`) below the lower of: the untouched land there, or the lowest dry ground within 512 m (`lowReach`). On a planet this comes from the overview. In a battle or on the proving ground it comes from the land itself, more coarsely. On a plain, holes stop at a man's height. A hill can be worn down to its foot. Only `Earth.Crater` (and ruts) lower the ground, and both obey the floor. The floor map comes from the seed, so it isn't saved and is rebuilt after loading.
- **Worn ground.** "Lowered" is how far the ground has worn down overall (the 16 m copies). The 12 % rule now measures against it, so a worn hill digs as well as fresh ground. Trench floors measure from it too, so a trench dug in worn ground is still 1.7 m deep (Earth.Height, TrenchWorks).
- **Hills wear down.** On a crest, part of the lip falls away downhill (`peakLoss` 0.8 × `levelling` 1). This is the real-scale rate you picked. A `levelling` over 1 also sinks the ground round each hole. Ground worn down past `wornBare` (0.5 m) turns to bare earth.
- **Slump.** After each crater, earth slides off any step steeper than `talus`. Earth only moves; none is made or lost, and none goes below the floor. At most 16 slumps run per tick (`slumpPerTick`); the rest wait in a fixed ring of 512. The waiting ones are done each tick, then Footing re-reads its heights and the long routes are told. The ring is emptied before a save (`Earth.BeforeSave`).
- **Long routes (step 9, built).** Once a second, WayMaps re-costs a few 64 m squares where shells fell, using the slope of the worn ground. Fine pieces there are rebuilt, and routes are re-planned within a few minutes (same timing as roads). The refreshed costs are saved and put back on load. The planet's `Overview.Cost` stays as the seed made it (it is marked "made from the seed"). WayMaps keeps the refreshed cost instead and uses it wherever it used `Overview.Cost`.
- **CraterAt** (BattleSim.Crater.cs): sets the ground numbers on the Earth, runs waiting slumps, and digs the crater.
- **Picture.** ground.frag now judges a hole against the ground 6 m round it. A worn hill is ground, not one big puddle; craters on flat ground look as in Build 3. Shading already followed the ground's slope (no change needed). Trees now stand on the ground as it is: the background-thread planting path is fixed (TrenchWorks.cs:202), and trees are re-placed when shelling changes the ground (at most every 2 s). Trench walls and floors are rebuilt a square further out, because floors follow worn ground.

## Numbers changed from C0's block
- `talus` 1.4 -> **2.5**. A single crater's lip is already up to 2.2 steep, cell to cell, so 1.4 would have reshaped every crater. At 2.5, one crater keeps its shape (within 4 mm) and only overlapping holes slide.
- `slumpPerTick` 32 -> **16**. A slump costs about 0.2 ms in a dense barrage, so the worst tick adds about 3 ms.

The same two defaults are changed in `War/Build4Data.cs` (C0's file, two numbers) so code and data agree. Settings lines were updated for levelling, peakLoss, talus, lowReach (`acts: new`) and wornBare (now in metres).

## Files outside my list
`War/Build4Data.cs` (two defaults, above). New test files `tests/Dirtside.Sim.Tests/B4GroundTests.cs`, `tests/Dirtside.Tests/B4GroundShaderTests.cs`. No joint file changed (View.cs, Orders.cs, WarView.cs, PlayPart.cs untouched). PlanetMap.cs needed no change: the floor map lives in Earth.

## Checks (each seen failing once)
Each check run once through `tools/run.py --max 20`; the game was never run.
- `HolesStopAtTheFloor`: 500 heavy craters on one spot never go below the floor. Broken by removing the clamp: 57 m below the floor, failed.
- `AHillKeepsWearingDown`: 2,500 heavy craters on a 10 m hill bring its top down more than 3.5 m, and never below the floor. Broken by giving each spot its own floor (land - 2.5 m): top dropped only 2.06 m, failed.
- `TheFloorIsTheSameAfterLoading`: a real planet war, a barrage that leaves slumps waiting, save, load, step both. Floors and heights match. Broken by emptying BeforeSave: heights differed, failed.
- `TheGroundShaderCompiles` (ground.frag, no graphics card). Broken with a syntax error: failed.
- Also run once: SaveTests.EverythingIsSavedOrMarked, the settings tests, the existing EarthTests: pass. Solution builds, 0 errors, no warnings in the changed files.

## Not done / limits
- Mountain ranges (300 m) only lose their crests at real scale, as you chose. Rise is still stored as half floats; past about 30 m of wear the ground would show steps. That needs a large `levelling` to reach.
- In the old battle mode (no war), waiting slumps run at the next blast, not every tick.
- Holes near rivers hold water in the picture only (as before).

## Please try this in the game
1. Put six heavy guns on one patch of open ground and fire for five minutes. Does the hole stop at about a man's height and spread into a wide churned field?
2. Shell a small hilltop for 20 minutes. Is it visibly lower and flatter, with no deep pit in it?
3. Dig a trench across that worn hilltop. Is it a full trench, with timber on the walls?
4. Look at the worn hill from far and near: no lake of puddles, no stripes or steps? Do trees there stand on the ground, not float?
5. Watch the frame rate during the heaviest barrage you can manage.
6. After heavy shelling of a hill, do trucks and squads take a route over it that they avoided before?

## Lines for b4-docs
- Shell holes stop at about a man's height below the low ground round them. Hills can be shelled lower and flatter, all the way down to their foot.
- Settings > Artillery > "Shell holes and the ground": deepest hole (m), how fast shelling wears hills down.

## Questions for the owner
- I read "can't exceed it" as: a hole can't go deeper than 2.5 m below the **low ground near it** (within 512 m). So on gently rolling land, a rise a few metres above a nearby hollow can be worn down to the hollow's level less 2.5 m, but only by spreading shellfire; slump stops it becoming a narrow pit. Say if you meant 2.5 m below each spot's own starting height instead.

## Review (wave 1)
Read the whole track against P, check-P, Z4 2.5 and the owner's notes. It is built in full: floor, wear, slump with its own Resample and WayMaps call, long routes re-costed, data and settings lines, save marks, the aside tree path. Two defects fixed:
- **The deepest-hole reach could be ignored.** The floor map was made once, with whatever numbers the Earth held. Craters dug before the first shell (burrow mouths at the start, old craters) and the first one after loading used the files' first numbers, so a changed "floor looks for low ground within" never took hold. The floor map is now made again when the war's number differs (Earth.cs). New check `TheFloorFollowsTheWarsReach`, seen failing once with the fix taken out.
- **Trench timber and floors near a worn patch could be left stale.** A 16 m copy reaches 24 m past a change; TrenchWorks only looked 17 m out. Now 25 m.
Checks run once after the fixes: the four ground checks and SaveTests.EverythingIsSavedOrMarked pass; the renderer builds with 0 errors.
Left as is (noted, not defects): before the first shell of a war or after loading, ruts and waiting slumps use the files' first ground numbers until a shell lands (only matters if the owner changes them); earth thrown off a crest is lost rather than laid downhill (the real-scale rate the owner chose).
