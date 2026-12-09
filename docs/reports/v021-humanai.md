# v021-humanai: the ship played by the computer (v0.2.1)

Branch `track/v021-humanai`, worktree `E:/Dirtside-data/wt/v021-humanai`. Brief: `E:/Dirtside-data/v021-prep/track-v021-humanai.md`.
Build: `dotnet build Dirtside.sln -c Release` succeeds, no new warnings. No tests written or run, the game never run (testing rule).

## Done (all steps of the brief)
1. Contract A, B, C copied byte-identically (checked against the brief and against side, bugsim and bugui: no diff). `war.json` "humanAi" (last key),
   `HumanAiData`/`HumanAiPick` (`War/V021HumanData.cs`), the load line after `GunCrew`, settings group "The ship when the computer plays it" after "The AI commander" (56 lines, every key checked by hand).
2. Hook: `StepWar` calls `StepHumanMind()` after `StepAide()` when `BugWar`. Its seat reads `war.humanAi` (`HumanSeatFromData`); every think runs inside `ViewAs(Side.Humans)` try/finally.
3. Its hand `HumanGive`: own gate (our squads, human building kinds, makes at our ship, kit at our fitting hall, recipes at our works, research, crate switches); `TakeBack` before any squad order but Auto; then the paths Give uses (vehicle orders, `CrateHeard`, `GiveWarBand`, `GiveSquad`/bands). Never `Give`; lays "asked" outlines.
4. Knowledge: our side from the rules; fields only where `Found`; bugs only from `w.Sight` and `Known` bug buildings as last seen, and the orbit guess. Rule written at the top of `BattleSim.War.HumanMind.cs`.
5. Economy (`BattleSim.War.HumanPlan.cs`): homes, labourers, Engineers, mines (+ depot towards a field outside influence, + depot beside far mines), works, recipes, research, squads and makes, guns, defences. Spiral placement through `CanBuild`.
6. Army (`BattleSim.War.HumanArmy.cs`): every fighting squad handed to the commander; Advance at `attackAt` on the nearest known bug building (else the orbit guess), Defend at `holdAt`; crate run behind the front; scout (by transport when far); kit fitting.
7. `Aide.cs`: `AideSeat(seat)` picks the humanAi seat in a bug war; the commander's think (and `GuardAide`) runs inside `ViewAs(Side.Humans)` in a bug war. A human war is unchanged.

## Choices where the brief left room (each picks what keeps the owner's answers)
- Mines list names are `Iron`, `Coal`, `Copper` (the Good names, parsed ignoring case as the brief says). Lowercase names would put their settings lines on the "Bugs" tab, because settings.json `who` has "iron" etc. for bug shells.
- Settings lines are written one per list entry (plain names) instead of `*` patterns: the `who` words for those names are wrong here ("iron-shelled bugs") and `plough` has none (a fault). Same keys covered.
- New squads are handed over in the mind's current mode (Advance with its goal while attacking), not always Defend: one Defend hand-over switches the whole commander back (`HandOver`).
- Kit: the rules fit only at the hall, so the squad is taken back, walked there, fitted, and handed back. One fitting at a time.
- It builds only what it can pay for now, one outline of a kind at a time, so its ghosts never queue for goods; the ship's people line holds at most two of its makes.
- Recipes: each works takes the first short entry no other works makes yet (else the first short one); none short: Switch -1.
- Commander.cs and Commander.Base.cs: unchanged. Checked: every read of `CopyGroups` there takes only `Side.Humans` groups.

## Files
New: `War/HumanMind.cs`, `War/BattleSim.War.HumanMind.cs`, `War/BattleSim.War.HumanPlan.cs`, `War/BattleSim.War.HumanArmy.cs`, `War/V021HumanData.cs`, contract `SideView.cs`, `War/BattleSim.War.Side.cs`.
Changed: `War/BattleSim.War.Aide.cs`, `War/BattleSim.War.cs` (one call), `Battle/BattleData.cs` (one line), `Orders.cs` (contract hunk only), `data/battle/war.json`, `data/battle/settings.json`.
View.cs, WarView.cs: not touched. SideView.cs and Orders.cs: the contract text only.

## For the joiner
- Trial merges with track/v021-side and track/v021-bugsim (as they stood) are clean.
- New saved state: `BattleSim._humans` (`HumanMindState`, plain fields and a Seat). `_humanNames` is `[Save.Made]`.
- Needs v021-side's `PlayerSideIs` to ever run; before that `BugWar` is false and nothing here runs.

## Review fixes (second pass)
- Its fixed numbers moved to `war.json` humanAi with a settings line each (25 more: goal re-aim, crate, scout and fitting waits, scouting rings, people made at once, where guns, defences, wire and buildings go). No numbers about the AI left in its code.
- The squad told Advance is never one an errand has just taken (`!OnErrand`), so a crate runner or kit squad is not handed back mid-errand.
- Kit fitting can no longer stall: the give-up wait is the seat's delay plus `fitWait`; a kit order still in the seat is dropped on give-up (`Seat.Forget`); with no fitting going on, any kit left waiting at the hall is taken off before a new one starts.
- Settings tab: the group carries `"oneTab": true`, and `Battle/BattleNumbers.cs` (one line) keeps every line of such a group on the group's tab, so the whole group is on "War", not partly "Prices". Other groups unchanged.
