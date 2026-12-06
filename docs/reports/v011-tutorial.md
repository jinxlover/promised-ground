# v0.1.1 track: tutorial (wave 3)

Worktree `E:/Dirtside-data/wt/v011-tutorial`, branch `track/v011-tutorial`, cut from `v011` at 6f4e192 (after the wave 2 join).

## Status: done

## Done (`src/Dirtside/Play/Tutorial.cs`)
- **Item 14, starter kit.** The old steps "mine", "place mine", "works", "coal", "farm" are gone. New step "kit": the view takes in the ship and the kit, and the lit place moves in turn over the iron mine, coal mine, hand furnace, farm, ammunition works and supply depot. Then Engineers, Build, and a **hospital** (something the kit lacks) teach the build bar. The **"wait" step now waits for that hospital**, so it can finish (checked in a rules-only war).
- **Item 16, no AI-isms.** Cut: "rockets" (where the Sower fills up), "think" (soldiers look after themselves), "green" (how green and veteran men shoot). Every step is shorter; none restates a rule.
- **A2 2.7 (no bearers):** "depot" shows the kit's supply depot; "crate": build an ammo crate near the lit squad; "chain": one short step (works, workers or belts, supply depot, runners, ammo crate; the view takes the three in); "read": "Click your supply depot."
- **A6 5:** attack has no hold ("press A, then click the ground"); hold fire: "A bug colony fights back when shot; the Hive comes later."
- **Notes:** 4 (Home, read from the key map, and the view glides home when "look" ends), 5 (Q and E), 6 (strip held up during "select"), 17 ("near the ship" steps move the view home first), 21 (the owner's words), 22 (every step end asks for 1x; a step done at once stays `leastSeconds`), 23, 25 (done only on a real "make squad"; while Rifle squad is grey for idle workers it points at Workers), 29 (hospital: "A yellow outline is waiting for goods."), 30 (view to `squadWidth` at a lit squad; ring the squad's own size), 32 (arrow only to targets whole on the window and under no panel, else the place in words; land targets move the view), 33 ("Click Next").
- **A3.4:** the box sits top middle under the resource bar, `interface.json tutorial` `top`, `width`.
- 31 steps (were 37). Step numbers changed (no save work).

## Lines outside my files (smallest change each)
- `CommandsDraw.cs`: `HoldStrip` is static, so the tutorial (another part) can set it.
- `PlayApp.cs`: the SlowDown line moved into a small method `SlowDown(c)` so the check can call it. Same behaviour.
- No joint file changed. No data keys added (C0's `tutorial` block used).

## Checks (each seen failing once, then passing; run with `--max 3`)
- `V011TutorialTests.Every_step_can_pass_in_a_tutorial_war`: a small tutorial war with the kit, walked step by step by deeds and orders (about 6 s). Broken: "wait" waiting for a listening post: failed at step 12.
- `V011TutorialTests.Time_goes_back_to_1x...`: 16x, step ends, 1x; pause and unpause 1x; also paused at 16x. Broken: Advance not asking for 1x: failed.
- `B5TutorialTests` (pointers are real names; now also `build.crate` and `make.worker`). Broken: `make.workers`: failed.
- Also kept passing: `B5PanelTests.Every_name_the_tutorial_points_at_still_exists` (it failed once on a bare `"formation"` string in my code; fixed).
- Build: no new warnings.
- `PlaySmoke.Panels.cs` walks the new steps (the owner's smoke script; not run).

## Please try this in the game
1. Start the tutorial. Step 2 says Home; press it after moving away: the view comes home. Step 3 also passes with Q or E.
2. Step 5: the squad cards stay up at the bottom while the step waits.
3. Step 7 shows the kit, each building lit in turn. Then Engineers, Build, Hospital near the ship. Click 16x: the step after it ends by itself and time drops to 1x.
4. Step 16 with no idle workers: the arrow is on Workers. Order Workers, then Rifle squad: only then it moves on.
5. The ammo crate step: the view goes close to the squad; the ring is the squad's size.
6. Open a panel over a lit button: the arrow goes and the box names the place.

## Not done
Nothing of the track left. Docs (HOW TO PLAY, CONTROLS, DEMO) are the docs track's.

## Questions for the owner
1. The build bar is taught with a **hospital** (the kit lacks one). Fine, or another building?
2. Steps "rockets", "think" and "green" were cut as rule-restating (item 16). Say if any should come back in short words.
3. Note 25 reads "idle" in the rules' grey reason ("Needs 11 idle workers"). If the text sweep drops the word "idle", the arrow stays on Rifle squad.

## Review (wave 3 review)
Read the whole diff against the plan notes, A2 2.7, A6 5, item 14, A3.4 and the owner's answers. Found and fixed:
1. **Note 25 could pass without a squad ordered.** Ctrl+number also records "make squad" (`Commands.cs:435`), so the Rifle squad step passed on a Ctrl+number. Now only the ship's button counts (`make squad` beyond `group save`). Check added in `Every_step_can_pass_in_a_tutorial_war`; seen failing with the old test, then passing.
2. **A3.4 "a little narrower":** the box was `min(400, 0.4 x window)`, wider than before (460, 0.32) on windows under about 1280 px. Now `min(400, 0.3 x window)`: narrower at every size.
Checked and fine: every pointer is a real name (`make.worker`, `build.crate`, `panel.supply`, `map.hive`); the hospital (30 iron, 10 food) is payable from the start stock, so "wait" ends; the amber ghost is the yellow outline of note 29; HoldStrip is read in `StripTick`; SlowDown also lowers the speed a pause comes back to; attack step has no hold; no "guns", "rockets", "think", "green" steps.
Checks run once after the fix (`--max 3`): V011TutorialTests and B5TutorialTests, 3 passed.
