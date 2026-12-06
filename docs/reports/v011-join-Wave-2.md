# v0.1.1 join, Wave 2

**Done.** All six code tracks joined into `v011`, in order, each with `--no-ff`. The solution builds (0 errors; old warnings only).

| Track | Joined | Conflicts |
|---|---|---|
| track/v011-steel | yes | none |
| track/v011-buildbar | yes | `src/Dirtside/Play/WarBar.cs`, 3 hunks. Steel had added the advanced furnace to the Works tab and given the Construction Vehicle the Engineers' tabs; buildbar removed the tabs (one list). Took buildbar's one list (its `IsGrid`/`IsPowered` already hold the advanced furnace; `IsWorks` and `_tab` gone). Kept steel's intent: the Construction Vehicle's menu still has Deconstruct (`_for is "engineers" or "plough" or "workers"`). |
| track/v011-bugrules | yes | none (its `BattleSim.War.Build.cs` lines merged cleanly with buildbar's) |
| track/v011-bugwire | yes | none |
| track/v011-direct | yes | `BattleSim.Steer.cs`, one line of words. Kept steel's Construction Vehicle words ("build by themselves", "it works only when let go") and direct's cargo truck words ("It can't be driven"). |
| track/v011-select | yes | `tests/Dirtside.Tests/B5PanelTests.cs`, a comment on the same line. Kept one. |

Art branches (`art/v011-*`) not joined, as asked.

## Checks
None run: no conflict made me rewrite logic (one list taken whole from buildbar, one words line, one comment). Each track's own checks passed on its branch.

## Doc lines
- steel, buildbar: `HOW TO PLAY.md`, `docs/CONTROLS.md` (rows, tabs, steel) left for the docs track (W4), as their reports say.
- direct: its `docs/CONTROLS.md` fix (no 1-9 men) came in with the branch.
- select: its `docs/CONTRACTS.md` panel table came in with the branch.
- bugrules, bugwire: no doc lines for the lead.

## Joint files (from the track reports)
- `Orders.cs`: select fills the `Order.Man` comment and adds `ICommanded.ManHoldsFire(body)` (default false).
- `PlayPart.cs`: direct changed a comment only (`PlayContext.Direct`).
- `View.cs`, `WarView.cs`: unchanged this wave.

## Left for integration
- buildbar question 2 (one Engineer given a building is split off first) is settled by select: men are no longer split off except by Ctrl+number, so the site goes to his squad.
- bugwire: a hole shovelled shut still draws as blown in; the view has no "how it closed" field (one View line, if wanted). bugrules says a filled hole is simply gone, so this may not be needed.
- Wave 1's notes still stand (four old `WarBuildTests` failures; Home and `GoHome()`).

## Questions for the owner
None from the join. Each track's report has its own (steel 3, buildbar 3, bugrules 3, bugwire 1, direct 3, select 4).
