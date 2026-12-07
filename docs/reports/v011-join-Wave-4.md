# v011 join, Wave 4

Joined into `v011`, in order:
1. `track/v011-textsweep` (5 commits): player text cut short across menus, tutorial, panels, map, data; `V011TextTests`. Merged clean.
2. `track/v011-docs` (15 commits): patch notes v0.1.1, HOW TO PLAY, CONTROLS 1e, PLAN section 1, CONTRACTS, GAME_BIBLE, SUPPLY, LOOP, DEMO, itch readme, `BUILD011_TRY.md`. Merged clean.

## Doc lines applied
- The docs track asked the lead to check its quotes against the text sweep (`docs/reports/v011-text-before-after.md`). Every quoted string in the changed docs was checked against `src/` and `data/`. Two had changed and were fixed:
  - "There is no ore here" is now "No ore here" (BUILD011_TRY, CONTROLS, PATCH_NOTES_v0.1.1).
  - "Battle tank lost: its crew got out" is now "Battle tank crew got out" (BUILD011_TRY).
- The rest of the quotes the docs use ("Fetching ammo", "A bug colony is awake", "Waiting for workers/steel/shells/a belt", "No shells near", "On iron ore", "Engineer team N") are in the code as written. The other unmatched quotes are owner quotes or older doc history, not game text.
- No View.cs lines in either report.

## Build
`dotnet build Dirtside.sln`: 0 errors. No conflicts, no logic rewritten, so no checks run.

## For the lead
- The text sweep reports `WarBuildTests.WithNoEngineersNothingRises` already failing on `v011` before its changes (a new Engineers team builds nothing in 6000 ticks). Not from this join; not run here.
- The docs' art section assumes `art/v011-bugs` is merged after the owner's yes. If it is not, the patch notes need the stand-in line back (docs report, question 2).

## Questions for the owner
None new; see `docs/reports/v011-textsweep.md` and `docs/BUILD011_TRY.md`.
