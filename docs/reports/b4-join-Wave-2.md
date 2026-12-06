# Build 4: Wave 2 join

Joined into `build4` (worktree `E:/Dirtside-data/wt/build4`), in order, each as its own merge commit:
1. `track/b4-workers-dig`: everyone digs, the worker's own body and clips, the shovel only while digging. Clean.
2. `track/b4-blast-rules`: rockets fly with back-blast, blasts throw bodies and limbs. Clean.
3. `track/b4-ore-furnace`: iron ore, the hand furnace, trucks feed it, idle workers go home. **One conflict**, `data/battle/war.json`: kept workers-dig's `builders.handDig` / `handsPerLine` and ore-furnace's `start.workers` 5.
4. `track/b4-sounds`: real CC0 takes, every sound group hooked. Clean.
5. `track/b4-probes`: sectors, probes, the confident offensive. Clean.
6. `track/b4-steer-look`: direct control picture and hands. Clean.

Every track had commits; none skipped. No joint file conflicts. Each track's doc lines (bible rows, ENGINEERS.md, CREDITS.md, settings lines) were already in its own commits and came in with the merge.

## Fixed in the join
- **Workers walking home ignored dig lines.** ore-furnace keeps everyone when an outline waits for crew; a trench or bank line given to workers did not count, so workers already walking to the ship were never picked to dig it. Now a workers' line short of hands (`builders.handsPerLine`) also counts as work waiting (`CrewWaits`, `BattleSim.War.Haul.cs`). Ran `B4OreFurnaceTests` and `B4DigTests` once: 6 of 6 pass.

## Build
Solution builds, 0 errors; warnings are the old ones. The game was never run.

## Left for later tracks (from the reports)
- sounds: the rocket's flight loop still follows a straight line at `hooks.rocketSpeed`; blast-rules' real `RocketPath` is now in, so the sound could follow it.
- ore-furnace: hand furnace drawn as the plain box; mine label says "Digs iron"; tutorial has no furnace step; iron ore not on the resource strip.
- probes and steer-look have "Lines for b4-docs" (HOW TO PLAY, BUILD4_TRY, CONTROLS) for the docs track.

## Questions for the owner
- Should workers sent to dig also be the first to go home when the line is done and nothing else waits? Today they stand idle 180 s, then go.
