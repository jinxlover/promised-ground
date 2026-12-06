# Build 4: Wave 4 join

Joined into `build4` (worktree `E:/Dirtside-data/wt/build4`), in order, each as its own merge commit:
1. `track/b4-gore-look`: thrown bodies tumble and land in a death pose, six baked thrown falls for men, landing splat, drag smear and rest pool, men's limbs as coat-coloured stand-ins, more bug limbs the harder they are torn, remains drawn on carriers, vehicles no longer bleed. Clean.
2. `track/b4-yards`: factory yards in the war: belts and arms (Factorio's mechanics), electric mine and furnace on the war's power, war buildings as stores of the yard, Engineers build each ghost, take-up tool. Clean.
3. `track/b4-gaps`: a bunker runner fetches ammunition by the back door, idle bands take cover as one, the AI commander fills bunkers near its lines with lone squads, the hide key can be rebound (function keys only). Clean.

Every track had commits; none skipped. No conflicts, so no logic was rewritten and no checks were run. Joint-file changes (each in its report): `WarView.cs` gained `Purpose.Belt, Arm`, `YardThing.Built/X/Z` and `IWar.CopyRidersIn` (yards). gore-look and gaps changed no joint file.

## Build
Solution builds, 0 errors. The game was never run.

## Doc lines applied in the join
- CONTROLS: hide key rows and the key-precedence line now say "F10 unless changed in Menu > Keys; function keys only" (gaps). Placing a building: "Works: drag a belt piece; R turns an arm or machine; the take-up tool removes belts and arms" (yards).
- HOW TO PLAY: the bunker runner and the commander filling bunkers (Bunkers line); joined squads find cover together when idle (Trench lines line) (gaps).
- GAME_BIBLE bunker row came in with gaps' merge.

## Carried for b4-docs (wave 5)
- The "Please try this in the game" lists in b4-gore-look, b4-yards and b4-gaps feed BUILD4_TRY.
- yards' notes for yards-look and belt-bugs are in b4-yards.md ("For other tracks").

## Questions for the owner
- None new from the join. Each track's own questions are in its report (gore: men shed limbs on landing? vehicles fly?; yards: belts across yard edges, free buildings snapped?; gaps: what counts as "bunker attacked").
