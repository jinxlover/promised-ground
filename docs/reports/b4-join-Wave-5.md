# b4-join Wave 5

Joined into `build4` (worktree `E:/Dirtside-data/wt/build4`), in order:
1. `track/b4-yards-look`: Works tab, painted belt tiles with moving arrows, belt drag (L), R turns, take-up tool, far strips, swinging arms, machine stand-ins. Clean merge.
2. `track/b4-belt-bugs`: blasts break belts and arms into wrecks, Engineers mend, Basket bugs raid belts and carry wrecks home, `works.bugs` numbers. Clean merge.
3. `track/b4-fence`: thump-post fence on power, bands that turn tunnels, priced per metre. One conflict in `src/Dirtside/Places/WarYard.cs` `Dispose()`: yards-look added `_belts?.Dispose()`, fence added `_fence?.Dispose()`. Kept both. No logic rewritten, so no checks run.
4. `track/b4-docs`: CONTROLS, HOW TO PLAY, BUILD4_TRY, PLAN section 1, GAME_BIBLE fixes. Clean merge.

Joints: fence added `bool Broken = false` at the end of `FenceView` in `WarView.cs` (from its report). No other joint changed.

## Doc lines applied
- CONTROLS: top "Built" line no longer says the Works tab waits for wave 5; take-up drags a square, hand furnace on the Works tab; how to read a belt (amber moving, grey, dull amber, hover, Alt); the fence's ground line and caps.
- HOW TO PLAY: belt colours, broken belts and Basket bugs; the fence's ground line, caps, posts broken by blasts.
- BUILD4_TRY: lines 8 and 9 checked against what was built and filled out from the three reports' "Please try"; questions 25-27 added from the three reports.
- PLAN section 1: wave 5 marked joined.

## Build and checks
`dotnet build Dirtside.sln` through `tools/run.py --max 20`: 0 errors, only the old warnings. No checks run (the only conflict was one dispose line). The game was not run.

## Questions for the owner
None new; the wave's questions are 25-27 in `docs/BUILD4_TRY.md`.
