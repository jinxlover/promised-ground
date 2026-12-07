# v0.1.1 join, Wave 1

**Done.** All five code tracks joined into `v011`, in order, each with `--no-ff`. The solution builds (no errors; old warnings only).

| Track | Joined | Conflicts |
|---|---|---|
| track/v011-icons | yes | none |
| track/v011-supply | yes | none |
| track/v011-opening | yes | none |
| track/v011-keys | yes | `src/Dirtside/Play/Ui.cs`: icons added Icon/Price/Tile/Card, keys added Keycaps at the same spot. Both kept, one after the other. No logic changed. |
| track/v011-trenches | yes | none |

Art branches (`art/v011-*`) not joined, as asked.

## Checks
None run: the only conflict was two added blocks side by side, no logic rewritten. Each track's own checks passed on its branch.

## Doc lines
- icons: its `docs/ART.md` icon rule came in with the branch. CLAUDE.md line is for docs W4.
- supply: `HOW TO PLAY.md` (trucks carry everything) left for docs W4, as its report says.
- keys: `docs/CONTROLS.md` and `tools/itch_readme.txt` left for docs W4, as its report says.
- opening, trenches: no doc lines for the lead.

## Joint files (from the track reports)
- `WarView.cs`: supply adds `LineNow.Men`; opening adds `WarSetup.Colonies`, `Works` means the starter kit.
- `PlayPart.cs`: keys adds `IUi.Keycaps`, removes `IPlayPart.Keys`.
- `View.cs`: unchanged.

## Left for integration
- opening report: four `WarBuildTests` checks (`GunWorksHowitzerPit...`, `ShellsAndRifles...`, `WithNoEngineersNothingRises`, `TwoTeamsBuildNear...`) already failed on v011 before any track. Not from this join.
- keys report: `PlayApp.Keys` still takes Home for `GoHome()`; C0 put Headquarters on Home. In a war the ship deed takes it first (owner A3.2: Home goes to HQ). In a battle Home still goes to the fighting.

## Questions for the owner
None from the join. Each track's report has its own.
