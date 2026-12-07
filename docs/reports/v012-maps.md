# v0.1.2 track: maps (wave 2)

Branch `track/v012-maps`, worktree `E:/Dirtside-data/wt/v012-maps`, cut from `v012` after the W1 join (dc3a79a). Done.

## What I did
1. **Every size is more of Small** (`planet.json` sizes). Standard and Vast now use Small's scale (0.5), district (2 km) and river spacing (6 km). So fields, ranges, lakes, rivers and kinds of country are as close together as on Small, and the ground round each headquarters is exactly Small's.
   - Vast's nearest Hive distance went from 22 to 22.5 km: exactly 3 times Small.
   - Beyond the home ring (fair.reach x scale, 4.5 km), fields get richer more slowly on bigger planets (`stretch` 1/2/3, B9 critic fix). Inside the ring nothing changes.
   - Ranges across the way: 3 x stretch (Small 3, Standard 6, Vast 9), lying as close to the line as on Small.
   - Kinds of country from data (`regions` 8/32/72). A coarse grid answers "which region" with exactly the same answer as asking all 72 (checked on 3,000 points).
2. **Colony count from data.** `MostColonies` 40 is gone; `hive.json colonies.most` (100) caps it.
3. **"Bug colonies" slider** on the New Game page, under "At the start", 0 to colonies.most.
   - It starts at the planet's own count. Once moved, it keeps your number (also for the next game).
   - Fewer keeps the richest. More: colonies move closer together, down to `apartLeast`. Then they take poorer fields, down to `fieldLeastFloor`. Then it stops.
   - Only then the page says "Bug colonies: 12 of 15 fit". The preview never shows colonies.
   - The colony number is saved with the war (WarSetup), so a load remakes the same planet.
4. The map tool (`map --prove`) now also prints fields per 100 km2, bug colonies, lakes, and ranges and spurs.
5. The settings line for ore chance now says "each square of 2 km".

## Facts: `Dirtside.Tool map --prove 5` (the generator only, release build, all fair)
| | km apart (avg) | fields | fields per 100 km2 | bug colonies (own) | lakes | passes | seconds to make (avg / worst) |
|---|---|---|---|---|---|---|---|
| Small | 8.7 | 81 | 31.6 | 3.6 | 4.2 | 9.6 | 0.16 / 0.23 |
| Standard | 17.5 (2.0x) | 312 | 30.5 | 23.6 | 14.6 | 49.6 | 0.26 / 0.44 |
| Vast | 28.4 (3.3x) | 676 | 29.4 | 57.4 | 35.4 | 89.8 | 0.50 / 0.56 |

Before (v0.1.1 data): Standard 84 fields, Vast 174.

Colonies per km2 are about 1.7 times Small's on Standard and Vast. The long middle of the way is rich enough for them, and Small has little middle.

## Crash checks (`tests/Dirtside.Sim.Tests/PlanetTests.cs`; each seen failing once on purpose)
- `BiggerPlanetsAreMoreOfSmall`: distances are 2x and 3x Small's. Fields per km2 are within half to double Small's. The region count comes from data, and the grid's answer matches asking every region. Broken twice: Vast district 4000 (0.25x) and a grid that kept only one region.
- `TheColonySliderTakesWhatFits`: 0, 1, the planet's own count and colonies.most on Small. The most is capped at what fits, above the planet's own count, every colony at or above the floor and apartLeast apart. The fields are the same whatever the count. Broken: the easing steps turned off.
- `FieldsNeverPassTheMost`: more fields asked than any slider gives still stays at or under `MostFields`. Broken: cap removed (21,613 fields).
- `AVastWarWithTheMostColoniesRuns`: a Vast war with 100 colonies asked starts and steps 100 ticks. At least 1,000 building places are left. Broken: no colonies.
- The existing planet checks pass with the new data. All 12 (with `TheSamePlanetHasTheSameColonies`) ran in 24 s.
- `AdvancedOresJoinWithoutAnotherFormatAndLieFarOut` now reads its distances times the size's scale, because the home ground is Small's on every size. Those ores are unused in this demo.

## Could not do / for the join
- `WarView.cs` (joint): the comment on `WarSetup.Colonies` still says "tests only". It is now the New Game slider. Please fix that one comment at the join.
- Not changed (other owners): `BattleSim.War.HiveOpen.cs` comments that mention 40 colonies, if any; `Planet.cs` proving-ground colonies.

## Please try (the owner)
1. New Game, each size: look at the Distance line and the preview. The way should feel like Small's, only longer, with more fields and ridges in between.
2. Move "Bug colonies" up to 100 on Small. The page should say how many fit. Start the game and check the bugs are there.
3. Set "Bug colonies" to 0 and start: there should be no colonies.

## Questions for the owner
1. Standard and Vast now have about 1.7 times Small's colonies per km2. That comes from the rich middle of the long way. Reading taken: kept, and the slider lowers it. Say if you want fewer by default.
2. The slider keeps your number for later games once you move it. Reading taken: like the boldness slider.

## Review (wave 2 review)
Checked the diff against B9 2, B3 4 and the owner's decisions. Sizes, the home ring, ranges, regions, the slider and the colony easing are all there in full. Fixed:
1. **The slider now starts at the planet's own count every time the page opens** (the owner's words). Before, a number moved once was kept for every later game, so it no longer started at the planet's count. Moving it on the page still keeps it for that war. This answers question 2 above.
2. **colonies.most is held to 100** (`PlanetMap.MostColonies`): the war's building arrays (`IWar.MostBuildings`) only have room for 100 colonies. Before, raising it in F1 could overflow them.
3. **Settings lines** for `colonies.most`, `colonies.apartLeast` and `colonies.fieldLeastFloor` (they had none).
Rerun once: the slider, most-fields and Vast-war checks pass (3 of 3).
