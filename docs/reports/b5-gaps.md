# b5-gaps (Build 5, wave 5): what the joins left undone

Worktree `E:/Dirtside-data/wt/b5-gaps`, branch `track/b5-gaps`, cut from `build5` at 73144f8 (wave 4 join).
Read: every `docs/reports/b5-*.md`, the four join reports, EXEC5 sections 0-2 and 7, the owner's notes. Then checked items 1-36 and the answers against the code.

## Gaps found (with file and reason)
| # | Gap | Where | Why it was left | Status |
|---|---|---|---|---|
| G1 | **Wave 1's code tracks were never joined.** `track/b5-fp` (13 commits): the streak fix (item 5), the held view, arms AND legs, slide, recoil, hit and kill marks (item 5, Q9), the Engineers' compact kit and the folding tool for every digger (item 12). `track/b5-building-models` (build_war.py, place and ruin checks), `track/b5-vehicle-models` (truck, Sower, Plough builders, variant checks). The wave 1 join took only b5-select. | build5 | join gap | **joined** |
| G2 | No smoke over a damaged truck, Sower or Plough, or over a new wreck (W 7.8) | `Effects/EffectsPart.cs` | vehicles-wire could not reach EffectsPart | **done** |
| G3 | Belt and inserter ghosts waiting for goods had no flashing icon or hover; a building's icon flashed for every unpaid ghost even with the goods in store (owner: "while goods are short") | `Play/WarBar.cs`, views | no waiting flag on grid things | **done** |
| G4 | `builders.refillReach`, `plough.crew` read by nothing; the Plough's player words said "arm" (the contracts words check failed) | data, settings | men W2, plough join | **done** |
| G5 | T with loose men in hand took some man of their squad, not one of the men picked (item 24) | `Play/DirectPart.cs` | select W1 left it to fp | **done** |
| G6 | A rocket kill gave no hit or kill mark (item 5, hit feedback) | `Play/DirectPart.cs` | fp review | **done** |
| G7 | **Taking a howitzer tank with T emptied its shells** (the Sower's take-over line reset every ride) | `Battle/BattleSim.Steer.cs` | sower W3 | **done** |
| G8 | Older checks failing by design (yard 212 m out, research count, 6 workers for two squads) | tests | wave 3 join | **done** |
| G9 | The slide showed crouched legs (item 5, Q9: "legs moving with every move") | make_clips, CrowdPart | fp review (asked, not built) | **done** |
| G10 | The save's summary line counted every bug alive and the Hive's health before it was found (item 14) | `Play/Saves.cs` | fog report | **done** |
| G11 | The whole-war tool asked for the "Gun truck" recipe (now the Sower) and would throw | `Dirtside.Tool/WholeTool.cs` | sower W3 | **done** |
| G12 | SaveTests failed on build5: look-wire's static built-in look was unmarked | `War/PlanetLook.cs` | look-wire W4 | **done** |

## Done (each check broken once on purpose, seen failing, put back, seen passing; `python tools/run.py --max 3`)
- **G1** merged the three branches. Conflicts kept both sides: Steer `NextMan` (fp's kick reset and the commander's TakeBack), CrowdPart (vehicles-wire's variants, wrecks and Sower parts with fp's first-person models and legs; one body slot more for the held view), DirectPart (Sower tremble with fp's kick, shake and kill mark), make_clips doc, check_assets (both tracks' checks; `--only` skips places). Ran CrowdSeamTests, HeldViewTests, DirectTests, TruckModelTests, PloughDrawTests (27 pass), `check_assets.py --selftest` passes.
- **G2** picture only: thin grey puffs from the sidecar's smoke point (or over the stand-in's front) while a truck, Sower or Plough looks damaged, thicker and darker below `vehicleLooks.thickBelow`; a black column over a new wreck for `wreckSmoke` s (wrecks already there when a war loads don't smoke). Within `smokeSeen` m of the camera; no allocation. Check `TruckModelTests.The_smoke_point_is_read_and_a_bad_one_falls_back`.
- **G3** `YardThing.Short`, `BuildingNow.Short`: what a waiting ghost is short of now. "!" over belt and inserter ghosts short of goods (one per run, not per tile), hover "Belt waits for goods: short of iron. It costs ..."; a building's "!" only while short, else "Waiting for builders". Check `B5GapsTests.WaitingGhostsSayWhatTheyAreShortOfOnlyWhileShort`.
- **G4** the two keys left war.json, the records and the settings page; "scoop stowed", "How far its scoop digs". `B5ContractsTests` (failed on build5) passes.
- **G5** `PlayContext.ChosenMan`, set by Commands. Check `DirectTests.TTakesTheLooseManInHand`.
- **G6** the hits after a Blast that names the driven man (or his Sower) count as his; men never. Check `DirectTests.HisRocketsBlastHitsCountAsHis`.
- **G7** only a Sower's own ride is reset on take-over. `SteerTests.TheHowitzerTank...` failed on an untouched build5 copy, passes; RocketTruckTests pass.
- **G8** B4BeltBugsTests (4) and `WarBuildTests.ResearchGoesOn...` failed on build5, pass.
- **G9** `make_clips.py` makes `<soldier>_slide.wlanim` for the four soldiers (feet first: left leg out straight, right folded under, leaning back, rifle near level; into it in 0.18 s, then held). Loaded as an extra clip; the driven man plays it while the rules say he slides. Re-running make_clips changed no other file. Check `B5GapsPictureTests.Every_soldier_has_a_slide_clip` (broken: a file missing).
- **G10** the line says "Hive not found" until it is, and no bug count. Check `B5GapsPictureTests.The_save_line_tells_nothing_our_side_has_not_seen`.
- **G11** Check `B5GapsTests.TheWholeWarToolFindsTheSowerRecipe`.
- **G12** `[Made]` on `PlanetLook._gameLook`. SaveTests pass (7).
- Solution builds, 0 errors; no warnings in any file this track changed (full rebuild).

## Joint and data lines
- `WarView.cs`: `BuildingNow.Short` and `YardThing.Short` (each last). `PlayPart.cs`: `PlayContext.ChosenMan`. View.cs untouched.
- `war.json vehicleLooks`: `thickBelow` 0.3, `wreckSmoke` 60, `smokeSeen` 450, each with a settings line. Removed: `builders.refillReach`, `plough.crew` (and their settings lines).

## For the lead
- Joining `track/b5-fp` brings its wave 1 lines in `Play/PlaySound.cs` (kill mark sound), `data/audio.json` (`kill_mark`), `PlaySmoke.Script.cs` (`rightdown`, `rightup`) and its doc lines (PLAN, ENGINEERS, GAME_BIBLE). They are fp's wave 1 work, not new edits; sound-final may meet them at the join.
- **The one hidden first-person capture** needs fp's code, which was not on build5 until this join. If it was run after wave 1, it showed Build 4's first person.
- `check_assets.py` (full run) shows 9 failures on build5 already (LOD2 node names on the soldiers and worker, the dead trees, the truck, VRAM 1.79 GB of 0.8). Not from this track.
- Docs track: CONTROLS/HOW TO PLAY: belts and inserters short of goods flash "!"; vehicles smoke when damaged, wrecks for a minute; the slide.
- Not built (owner questions already asked by their tracks): vent smoke as a volume column (look-wire Q1, costs a volume slot); the rocket tube in the held view (fp Q2); first-person art for the other soldiers (art loop).

## Please try this in the game
1. Hit a truck with bugs until it looks damaged: grey smoke over the engine, thicker when nearly dead; its wreck smokes black for about a minute.
2. Empty the stores and lay a belt: "!" flashes over it, the hover says what it is short of. Fill the stores: the "!" goes. Place a supply depot with goods in store: no "!", the hover says "Waiting for builders".
3. Box-select two men, press T: you are one of them.
4. In first person, sprint and press C: you slide feet first; look down at your legs. Fire a rocket into bugs: a hit mark, and a red kill mark when one dies.
5. Take a howitzer tank with T: it still has its shells.
6. Save a war before finding the Hive: the save says "Hive not found".

## Questions for the owner
1. The slide pose is one I keyed by hand (left leg out, right folded under). Fine, or would you rather a Kimodo-made slide?
2. Smoke: thin grey over a damaged vehicle's engine, black over a wreck for 60 s (war.json vehicleLooks). Right amount?

## Review (wave 5 review pass)
Read the track's diff against build5 (the three wave 1 joins and G2-G12) for crash risks, logic bugs and owner words left short.
- **Fixed: G5 did nothing in the game.** `PlayContext.ChosenMan` was set once, in the `Commands` constructor, when nobody is in hand, so it stayed -1 and T still took the first able man of the squad. Its check set `ChosenMan` by hand, so it passed. Now `Commands.Update` keeps it current every frame (after the men are refreshed and after this frame's choosing). New check `B5PanelTests.A_loose_man_in_hand_is_the_one_T_takes` drives a real click: seen failing without the fix (ChosenMan -1), passes with it; `TTakesTheLooseManInHand` and the panel check still pass.
- Read and found sound: G2 smoke (no allocation, old wrecks don't smoke, one volume slot per wreck), G3 short-of-goods on ghosts, G6 blast hits (the following hits only until the next Blast), G7 only `Armed` rides lose their shells, G10 fog on the save line, G11, G12, the Steer merge (kick, slide and the commander's TakeBack both kept).
- Small, left as is: the yard ghosts' "short of" compares each ghost's price with the whole store, so several ghosts can each look paid for while the store covers only some; the rules pay them one at a time and the icon shows on the next ones as the store runs down.
