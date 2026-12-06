# Join Wave 1 into build5

Joined into `build5` (worktree `E:/Dirtside-data/wt/build5`), on top of 3edc932 (b5-contracts).

| Track | Result |
|---|---|
| `track/b5-select` (8 commits) | Merged with `--no-ff`, **no conflicts**. 21 files, the new `CommandPanel.cs`, `B5DetachTests`, `B5PanelTests`. |

- Art branches (`art/b5-*`) are not joined here: the lead joins them after the owner says yes.
- **Doc lines:** b5-select's report lists its joint lines (Orders.cs `ManInfo.Ammo`, WarView.cs `BuildingInfo.BuiltBy`, PlayPart.cs `Builder`/`PanelAsks`, war.json `builtBy` on `bank` and `trench_line`). They came in with the merge. Its doc changes (CONTROLS.md, HOW TO PLAY, the tutorial's "bottom left" line) are marked for Wave 5, so this join did not apply them. Carry them to the W5 brief.
- **Build:** `dotnet build -c Release` on `Dirtside.sln`: 0 errors, no new warnings.
- **Checks:** none run. No conflict forced any logic to be rewritten, and b5-select ran its own checks (B5DetachTests, B5PanelTests, SaveTests), each broken once on purpose.
- **For later tracks:** fp W1 (T takes the picked man), men W2 (the rules for forced orders), sower W3 (the fire mission's rules), W5 (tutorial and docs). The lead's PlaySmoke scripts that click one soldier will now move only that man.
- **Questions for the owner:** b5-select's 4 questions (the header name, no Build on guns, workers as one, riding men) still stand.
