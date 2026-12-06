# b5-docs (Build 5 / v0.1, wave 5): player docs, the play sheet, the Sower name check

Branch `track/b5-docs`, worktree `E:/Dirtside-data/wt/b5-docs`, cut from `build5` at 73144f8 (after the wave 4 join). The worktree did not exist when this run began; it was made here. Done.

## Done
- [x] **`docs/BUILD5_TRY.md`**: the owner's play sheet, 92 short numbered lines grouped by items 1-36, then the answers (repair depot, vehicle repair, crews, wrecks, ruins). Taken from every plan's "Please try" and every track report, including the art tracks' unmerged reports. Lines that need unapproved art say *(after the art)*.
- [x] **`docs/CONTROLS.md`**: a Build 5 "Built" line. Section 1d is rewritten: selecting (single men, splitting on an order, Ctrl+number, Ctrl+click, double-click follow, forced double right-click, ring drag), the command panel and Build above it, building (ghost colours, R / Shift+R, drag rows, waiting ghosts, influence, "Needs research", U Deconstruct with the drag-start rule, the hammer), vehicles (Sower fire mission on G, the wrench), first person. Section 1b: gun truck to the Sower (its aim view, Space legs, hold left), the Plough can be driven, sights and slide. Section 1c: R / Shift+R and Deconstruct; "Take down a pole" removed. The orders table, the mouse table (single men, wreck, hammer, wrench) and the Plough line are updated.
- [x] **`HOW TO PLAY.md`**: Engineers and the Build menu, reach and far jobs, waiting ghosts, influence, Deconstruct, the Plough, digging and foxholes, crews from workers, wounded and hospitals, the Sower and rockets, the repair depot, wrecks and ruins, self-care, poses, Hold and forced orders, flooding, the commander's base line, research Find. Keys tables updated. "Not in yet" says which art waits on the owner.
- [x] **`docs/PLAN.md` section 1**: the Build 5 / v0.1 entry. It has the built line for items 1-36, what waits on the owner (every art loop, with folders), and that releasing v0.1 waits for the owner, with no date.
- [x] **`docs/design/GAME_BIBLE.md`**: 8.14 rows fixed to what was built. These are the base line, foxholes, repair depot, Sower, Plough, truck, ruins, first person (no Kimodo used), poses, Deconstruct and waiting ghosts. 5.4 and 8.5: the old towed 24-rocket Sower rake is marked replaced by the rocket truck.
- [x] **`docs/design/VEHICLES.md`**: the Mule (cargo truck) is 7.2, 2.5, 3.05 m in the roster. A paragraph covers the truck as built (benches, wrecks, repair). A new "The Sower: the rocket truck" section was added. The shared carriers table is untouched (the plough track had already fixed its Plough column).
- [x] **`docs/design/ENGINEERS.md`**: arms changed to inserters. Takedowns and wrecks are now the workers' job. A "Build 5, as built" paragraph covers reach, the hammer, job order, stretches and 4 workers a team. The squad engineer's Trench and foxholes are added.
- [x] **`docs/TACTICS.md`**: B1's status row now has the commander's **base line** in depth.
- [x] **`docs/reports/b5-sower-name.md`**: the name check. It lists 9 searches across the web, tabletop games (BoardGameGeek, Warhammer, BattleTech, Warmachine) and Steam, plus the earlier ARTILLERY.md check. **Nearest clash: the Sowers, a playable machine faction in Endless Space (Amplitude, 2012).** No game, tabletop game or real army uses "Sower" for a vehicle or unit that I found. "Sower of Corpses" turns up only in a fan Death Guard rules document. This is not a trademark check. Nothing was renamed.

## Checks
- Word test `B5ContractsTests.Players_read_inserter_and_supply_depot` (it reads HOW TO PLAY.md). It caught a real fault of mine first: "first-person arms" in HOW TO PLAY counts as the forbidden "arms". I fixed the line to "hands, rifle and legs" and ran it again. My lines pass.
- **It still fails on two lines outside my files, already on build5 from the plough track:** settings.json `groups[3].numbers.reachMost.means` ("How far its arm digs ...") and `War/BattleSim.War.Plough.cs:18` ("Bugs near: holding, arm stowed"). For the lead or gaps: say "boom" (or "digging arm" with a test exception). I did not edit them: they are not my files.
- Test project builds, 0 warnings. Nothing else was run (docs only).

## For the lead
- **Art-track code branches are not on build5:** `track/b5-fp`, `track/b5-sound`, `track/b5-vehicle-models`, `track/b5-building-models`. That includes the code-only fixes in track/b5-fp: the long dark streaks (CrowdSeam), the grey boxes over Alerts (DirectHud.Rifle), recoil, sights, slide and legs. The streak and grey-box fixes are bug fixes that don't need art. Consider joining track/b5-fp's code now, ahead of art/b5-fp. PLAN and BUILD5_TRY say these wait with the art.
- track/b5-fp's report also adds GAME_BIBLE rows (folding entrenching tool, Engineers' kit) and ENGINEERS lines. They will meet my ENGINEERS.md edit at that join (different paragraphs).
- BUILD5_TRY line 47 (tutorial) and 48-50 (sounds) depend on wave 5's tutorial and sound-final tracks.

## Questions for the owner
1. The Sower name: the nearest clash is Endless Space's Sowers (a machine faction in a sci-fi strategy game). Keep "the Sower"?
2. VEHICLES' shared carriers table still says a Mule "tows a Drum or Sower of about 3 t" (the old towed Sower). I left it because my brief limits that table to the Plough column. Should it go?

## Review (wave 5 reviewer)
Read the whole diff against build5 and checked the docs' numbers and words against data and code (panel buttons, reach 150 m, influence 200 m, Sower and repair depot numbers, research chain, foxholes, word strings). Fixed:
- **Stale after the wave 5 join:** PLAN and BUILD5_TRY said the first-person code, the Engineers' kit and the kept sound picks wait on the art. `track/b5-gaps` joins track/b5-fp's code (streaks, grey boxes, sights, recoil, slide, legs, plain-box kit, folding shovel; his own body stands in) and `track/b5-sound-final` joins track/b5-sound (kept takes, pump and belt silent). Only the fp art and the new sounds wait. Item 5, 12 and 18 headers and PLAN's waiting line fixed; PLAN says "arms and legs" (the owner's words; the word test reads only HOW TO PLAY).
- **Missing from the play sheet:** the commander's Sowers (critic answer 6: fire only at seen bugs well beyond the base line). Added as line 59; later lines renumbered. Item 21 named with 25 (its replacement).
- **Name check:** the lore asks for books as well; added a book search (nothing found for a weapon or unit). Still not a trademark check.
- Left for the lead: the ammunition works' "means" in war.json still says "rounds or shells" (rockets too after Rocketry); the "arm" lines in settings.json and the Plough status (word test) stay with their owners.
- Docs only: no checks run (the word test reads HOW TO PLAY, which this review did not change).
