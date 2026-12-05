# b3-join-finish-3: finishing wave 3 joined into build3

Worktree `E:/Dirtside-data/wt/build3`, branch `build3`, 5 Dec 2026. Game never run; no tests run (no conflict forced a rewrite).

## Joined (`--no-ff`, no conflicts)
- `track/b3-kit-vet` (4 commits): squad kit at the fitting hall (two slots, "Squad N must come to the fitting hall", paid once), kit and experience on the man, veterancy only from battle (Blooded, Seasoned, Veteran), the Burner, refill green in the dead man's place; `steady.kills` retired; `field_kit` research unlocked.
The track had commits.

## Checked
- Solution builds, Debug and Release: 0 errors. The only warning in a file near this join is an old one in `Dirtside.Tool/SupplyTool.cs` (not touched).
- `Body.Kit` is now a bit mask (was kit + 1): no other code in sim or renderer still reads it the old way.
- No "Not in this build" lock is left in `data/`.

## Doc lines applied
- GAME_BIBLE: Fitting hall row no longer "planned, Build 3 locked it"; 8.3 Short gunner; 8.4 Stretcher and Shell plate (kit).
- HOW TO PLAY: the Kit paragraph.
- BUILD3_TRY: play item 17 (kit and veterancy, from the track's play list); the "Not in this build" section removed, since nothing is left in it.

## Questions for the owner
Carried from b3-kit-vet (defaults kept): one kit order for a joined band fits only its first squad with room; armour divides front and side hits only; crews and Engineers earn experience but take no kit.
