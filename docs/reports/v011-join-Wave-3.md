# v0.1.1 join, Wave 3

**Done.** Both code tracks joined into `v011`, in order, each with `--no-ff`. The solution builds (0 errors; 50 warnings, old ones).

| Track | Joined | Conflicts |
|---|---|---|
| track/v011-cards | yes | none |
| track/v011-tutorial | yes | none |

Art branches (`art/v011-*`) not joined, as asked.

## Checks
None run: no conflicts, so no logic was rewritten. Each track's own checks passed on its branch (cards: `V011CardTests` 3 of 3; tutorial: `V011TutorialTests`, `B5TutorialTests`, `B5PanelTests`).
Worth knowing at integration: cards' check 1 reads every name in `Tutorial.cs`, and the tutorial track rewrote `Tutorial.cs` (new pointers `build.crate`, `make.worker`). The tutorial track's own `B5PanelTests` name check passed on its branch, so they should agree; the full suite at integration will show it.

## Doc lines
- cards: no doc lines for the lead. Its joint lines (`WarView.cs` `MakeInfo.Crew`, `RecipeInfo.Name/Crew`; `BattleSim.War.View.cs` sets them; icon atlas rebuilt with `formation.auto`) came in with the branch.
- tutorial: none. HOW TO PLAY, CONTROLS, DEMO are the docs track's (W4).

## Joint files (from the track reports)
- `WarView.cs`: cards added init members `MakeInfo.Crew`, `RecipeInfo.Name`, `RecipeInfo.Crew` (no constructor changed).
- `View.cs`, `Orders.cs`, `PlayPart.cs`: unchanged this wave.

## Left for integration
- cards: `Tutorial.cs` lines "the button that says ..." still read right (the tiles carry the words); the fitting hall's long help line and "Waiting now (click one to take it back ...)" are old strings the docs or text pass may shorten.
- Wave 1 and 2 notes still stand.

## Questions for the owner
None from the join. Each track's report has its own (cards 4, tutorial 3).
