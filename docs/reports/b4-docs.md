# b4-docs: the player's docs for Build 4

Track b4-docs, wave 5. Worktree `E:/Dirtside-data/wt/b4-docs`, branch `track/b4-docs`, cut from `build4` at f9e6b23 (after the wave 4 join). Docs only.

## Done
- **docs/CONTROLS.md:** new section 1b, Direct control (T cycles first person, over the shoulder, back; what can't be taken; infantry keys; gun truck and Ox: W A S D, mouse, right scope, left fire; the howitzer tank's aim view with right-drag and fire only when stopped; while driving: 1x, P pauses, the cursor). New section 1c: research tree on I, build bar tabs Buildings / Works / Power, belt drag, R turns grid things, take-up tool, poles click or drag, take down a pole, power view (automatic, or Alt), sonic fence, hide key rebindable, gore and sound menus. A "Built (Build 4)" line at the top; "left out on purpose" now says "when commanding"; Space vaults and P pauses in direct control. Fall back on O was already there (C0).
- **HOW TO PLAY.md:** iron ore and the hand furnace, workers' look and going home, power and belts like Factorio, everyone digs, research tree, direct control, worn ground, flying rockets and thrown bodies; a new "The bugs dig and probe" part (tunnels, the sonic fence, probes); keys T, I, F10 and the build bar tabs; a direct-control key table; the gore and sound menus; "Not in yet" brought up to date.
- **docs/BUILD4_TRY.md (new):** one numbered line per item 1-14 and per owner answer (15-28), built from every report's "Please try this in the game"; wave-5 pieces (painted belts, broken belts and Basket bugs, the fence on power) from their plans and briefs. Then "Not built, or only part", every "Questions for the owner" from all reports (24, grouped), and the play request (what to run, Ctrl+F12, where the logs are, what to tell back).
- **docs/PLAN.md section 1:** "Build 4 built" (what was built, wave 5 alongside, what is not built).
- **docs/design/GAME_BIBLE.md (fixes only):** checked every new thing against 8.13. All have rows (howitzer tank, Ox, back-blast, worker, trench shovel, thump post, bug hole, hand furnace, pump, pipe, boiler, steam engine, poles, electric mine and furnace, belt, arm, yard box; the research tree needs none, it isn't modelled). Fixed: the Ox row says round 2 approved, the rail gun with its box and belt, crew on the deck; the howitzer tank row says built.

## Not done
- Wave 5's own reports (yards-look, belt-bugs, fence) had only "report started" when I finished, so their lines in BUILD4_TRY (8, 9, 22, 23) come from plans Q 3.6-3.8, R 5 and EXEC4's briefs. **At the wave 5 join:** check those lines against what was built, and add their "Questions for the owner" to the list at the end of BUILD4_TRY.md.
- The tutorial's missing hand furnace step, the "Digs iron" label and iron ore on the resource strip are code (other tracks' files): listed as not built, not fixed.

## Files outside my list
None.

## Checks
Docs only. The solution builds (`dotnet build Dirtside.sln` through `tools/run.py --max 20`): 0 errors; the warnings are the old ones (no code changed). No tests run: nothing in code changed, so nothing to break. The game was never run.

## Please try this in the game
Everything is in `docs/BUILD4_TRY.md`. For the docs themselves: open CONTROLS 1b next to the game and check every key there does what it says.

## Questions for the owner
- The play sheet is long (28 lines). Fine, or would you rather have the ten most important first?
- All other questions are gathered at the end of `docs/BUILD4_TRY.md`.
