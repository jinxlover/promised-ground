# b5-gaps (Build 5, wave 5): what the joins left undone

Worktree `E:/Dirtside-data/wt/b5-gaps`, branch `track/b5-gaps`, cut from `build5` at 73144f8 (wave 4 join).
Read: every `docs/reports/b5-*.md`, the four join reports, EXEC5 sections 0-2 and 7 (gaps), the owner's notes.

## Gaps found (EXEC5 section 2 and every owner answer, checked against build5)
| # | Gap | Where | Why it was left | Status |
|---|---|---|---|---|
| G1 | **Wave 1's code tracks were never joined.** `track/b5-fp` (13 commits): the streak fix (item 5), the held view, arms AND legs, slide, recoil, hit and kill marks (item 5, Q9), the Engineers' compact kit and the folding tool for every digger (item 12). `track/b5-building-models` (build_war.py, place and ruin checks) and `track/b5-vehicle-models` (truck, Sower, Plough builders, variant checks). The wave 1 join took only b5-select. | build5 | join gap | **joined** |
| G2 | Smoke over a damaged truck, Sower or Plough and over a new wreck (W 7.8) | `Effects/EffectsPart.cs` | vehicles-wire could not reach EffectsPart in wave 4 | **done** |
| G3 | Belt and inserter ghosts waiting for goods had no flashing icon or hover; a building ghost's icon flashed for every unpaid ghost, even with the goods there (owner: "while goods are short") | `Play/WarBar.cs`, views | no waiting flag on grid things | **done** |
| G4 | `builders.refillReach` and `plough.crew` were read by nothing; the Plough's player words said "arm" (the contracts words check failed) | data, settings | left by men W2 and the plough join | **done** |
| G5 | T with loose men in hand took some man of their squad, not one of the men picked (item 24) | `Play/DirectPart.cs` | select W1 left it for fp W1, which never joined | **done** |
| G6 | A rocket kill gave no hit or kill mark (item 5, hit feedback) | `Play/DirectPart.cs` | fp review left it | **done** |
| G7 | **Taking a howitzer tank with T emptied its shells** (the Sower's take-over line zeroed every ride's Shells) | `Battle/BattleSim.Steer.cs` | sower W3 | **done** |
| G8 | Older checks the joins said fail by design (yard 212 m out, research count, 6 workers for two squads) | tests | wave 3 join | **done** for the three found |

## Done (each check broken once on purpose, seen failing, put back, seen passing; `python tools/run.py --max 3`)
- **G1** merged the three branches. Conflicts kept both sides: Steer `NextMan` (fp's kick reset and the commander's TakeBack), CrowdPart (vehicles-wire's variants, wrecks and Sower parts with fp's first-person models and legs; one extra body slot for the held view), DirectPart (the Sower's tremble with fp's kick, shake and kill mark), make_clips doc, check_assets (both tracks' checks; `--only` skips places). Ran: CrowdSeamTests, HeldViewTests, DirectTests, TruckModelTests, PloughDrawTests (27 pass), check_assets `--selftest` passes.
- **G2** smoke (picture only): thin grey puffs from the sidecar's smoke point (or over the stand-in's front) while a truck, Sower or Plough looks damaged, thicker and darker below `vehicleLooks.thickBelow`; a black column over a new wreck for `wreckSmoke` s (wrecks already there when a war loads don't smoke). Within `smokeSeen` m of the camera. Check `TruckModelTests.The_smoke_point_is_read_and_a_bad_one_falls_back` (broken: the point never stored).
- **G3** `YardThing.Short` and `BuildingNow.Short`: what a waiting ghost is short of now. WarBar flashes "!" over belt and inserter ghosts short of goods (one per run, not per tile) and says "Belt waits for goods: short of iron. It costs ..." on hover; a building's icon only while short ("Waiting for builders" when the goods are there). Check `B5GapsTests.WaitingGhostsSayWhatTheyAreShortOfOnlyWhileShort` (broken: Short never set).
- **G4** the two keys left war.json, the records and the settings page. "scoop stowed", "How far its scoop digs" (the contracts words check failed on build5; passes).
- **G5** `PlayContext.ChosenMan` (set by Commands). Check `DirectTests.TTakesTheLooseManInHand` (broken: the line skipped).
- **G6** the hits of a Blast that names the driven man (or his Sower) count as his: hit mark, and the kill mark when one dies. Men struck never count. Check `DirectTests.HisRocketsBlastHitsCountAsHis` (broken: blast hits dropped).
- **G7** only the Sower's own ride is reset on take-over. `SteerTests.TheHowitzerTank...` failed on build5 (checked on an untouched copy), passes; RocketTruckTests pass.
- **G8** B4BeltBugsTests (4) and `WarBuildTests.ResearchGoesOn...` failed on build5, pass.

## Joint and data lines
- `WarView.cs`: `BuildingNow` gains `Short` (last), `YardThing` gains `Short` (last). `PlayPart.cs`: `PlayContext.ChosenMan`.
- `war.json vehicleLooks`: `thickBelow` 0.3, `wreckSmoke` 60, `smokeSeen` 450 (settings lines added). Removed: `builders.refillReach`, `plough.crew` (and their settings lines).

## Lines in files other wave-5 tracks own (for the lead)
- Joining `track/b5-fp` brings its wave 1 lines in `Play/PlaySound.cs` (kill mark sound), `data/audio.json` (`kill_mark`) and `PlaySmoke.Script.cs` (`rightdown`, `rightup`), and its doc lines (PLAN, ENGINEERS, GAME_BIBLE). They are fp's wave 1 work, not new edits. sound-final may meet them at the join.
- **The lead's one hidden first-person capture** (EXEC5 section 5) needs fp's code, which was not on build5 until this join. If it was run before, it showed Build 4's first person.
- Docs track: CONTROLS/HOW TO PLAY: belts and inserters short of goods flash "!" too; vehicles smoke when damaged and their wrecks for a minute.

## Please try this in the game
1. Hit a truck with bugs until it looks damaged: grey smoke over the engine, thicker when nearly dead; its wreck smokes black for about a minute.
2. Empty the stores, lay a belt: "!" flashes over it; hover says what it is short of. Fill the stores: the "!" goes. Place a supply depot with goods in store: no "!", hover says "Waiting for builders".
3. Box-select two men, press T: you are one of them.
4. In first person fire a rocket into bugs: a hit mark, and a red kill mark when one dies.
5. Take a howitzer tank with T: it still has its shells.

## Questions for the owner
- none from this track yet
