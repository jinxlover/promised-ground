# v0.1.1 owed rules (track/v011-owed-rules)

Worktree `E:/Dirtside-data/wt/v011-owed-rules`, from `v011` at ddb5d13. Done. Nothing pushed.

| # | Item | What was done |
|---|---|---|
| 1 | Idle workers at the start | The game was wrong. The kit's crews (farm 3, two mines 8, hand furnace 3, ammo works 6 = 20) took all 20 landing workers. Now `war.json starterKit.workers` (20, F1 line "Workers landing for the starter kit") land as well, so `start.workers` stay idle: 20 idle, enough for Engineers (4) and a Rifle squad (11) at once. |
| 2 | Tank researches need Steel | `howitzer_tank` needs `artillery` + `steelmaking`; `tanks` needs `howitzer_tank` + `steelmaking`. Everything that costs steel (Construction Vehicle, Ox, howitzer tank) now sits behind Steel. |
| 3 | "Waiting for Engineers" for a Construction Vehicle | An outline given to a Construction Vehicle, or any outline when no Engineers are left but a vehicle is, says "Waiting for Construction Vehicle" (`BattleSim.WaitingForPlough`). No allocation: a loop over squads once a second per waiting outline. |
| 4 | Team numbers after a load | The rules keep them now: `Squad.Team`, given in `RaiseSquad` from `WarState.TeamsMade` (both saved). The window reads `GroupInfo.Team` and lost its own count. |
| 5 | Filled bug hole drawn as blown in | `PlaceView.Closed` (`HoleClosed.Open/BlownIn/Filled`). A filled hole stays as a ruin that fades over `ruins.fade` (it vanished at once before). The window draws `bug_hole_filled.place` for it (`PlaceFiles.FilledOf`, `PlacesPart.Filled`), sinking as it fades; blown in keeps `bug_hole_ruin`. |
| 6 | Five old WarBuildTests | All five pass. See below. |

## The five WarBuildTests
- `WithNoEngineersNothingRises`: **the game was wrong** (item 1: 0 idle workers, so new Engineers never came). Passes with the fix, test unchanged.
- `GunWorksHowitzerPitAndThePitGivesItsGunBack`: **stale test.** Build 5 (item 9, the owner): an outline is paid when its builders start, not when placed. The gun now leaves the stock when the pit is built; the test checks it there.
- `ASquadsEngineerHeapsBanksWhereItStandsAndNothingElse`: **stale test.** Build 5 item 33 / v0.1.1 item 17 (the owner): a squad that stops digs its own foxholes first (about a minute, its engineer too), then heaps its 8 banks (all 8 by about 100 s). The test now waits up to 180 s for the 8. The "7 of 8" was pace, not a lost bank.
- `TwoTeamsBuildNear...`: **stale test.** Build 5 C6 (the owner's build zone): mines, works and depots stand only inside our influence, so "nowhere for a mine" 6 km out is right. The test checks that refusal, then sends the teams 6 km out with what may stand outside it (a bunker and a trench line).
- `ShellsAndRiflesBringDownBuildings...`: **stale test.** v0.1.1 A6.1 (the owner): attacking the Hive turns it, and a nest of about 120 comes out and can kill all three squads. Who wins is balance, not this check. Our men can't die in that part now (the `OursLive` cheat), so it checks only that rifles bring a building down.

## Joint files (lines for the lead)
- `View.cs`: `PlaceView.Closed` and `enum HoleClosed` added at the end (item 5).
- `Orders.cs`: `GroupInfo.Team` added last, default 0 (item 4).
- Also changed: `War/BattleSim.War.View.cs` (fills `Closed`), `Battle/State.cs` (`Squad.Team`), `CommandsDraw.cs` / `Commands.cs` (names from `Team`), `PlacesPart.cs` (the filled model).
- Docs: `CONTRACTS.md` (members and data keys), `PATCH_NOTES_v0.1.1.md`, `BUILD011_TRY.md`, `V011_TRY.md`, `PLAN.md` (owed list shortened).

## Checks (each with `python tools/run.py --max 3`)
- Build: Release, 0 errors, 49 warnings, the same 49 as before (none new).
- New `Dirtside.Sim.Tests.V011OwedRulesTests` (5): idle workers at the start and Engineers + Rifle squad made; everything that costs steel needs Steel; "Waiting for Construction Vehicle"; team numbers 1-4 kept through a save and load, the next is 5; a hole filled reads `Filled`, a blown one `BlownIn`, the filled scar fades. **Each broken once:** `starterKit.workers` 0 ("0 idle workers, 15 wanted"); howitzer_tank without steelmaking; the word back to "Waiting for Engineers"; `TeamsMade` not saved; the filled hole gone at once. All put back.
- New `Dirtside.Tests.V011OwedTests`: `bug_hole_filled` is picked and loads. **Broken once:** the `_filled` name misspelt.
- `B4ResearchTests` updated (tanks now bring the steel line into the queue) and passes.
- Also passed: the five WarBuildTests, `V011BugRulesTests`, `V011CrashTests` (rules), `V011SteelTests`, `B5BuildersTests.AMakeNeedsIdleWorkers...`, `V011SelectTests`, `SettingsTests`.

## Found, not fixed (not mine)
- A building taken down or never finished in the first `ruins.fade` seconds of a war (120 s) gets a negative `RuinAt`, which `RuinAge` reads as "never fades", so its ruin stays. Small; `BattleSim.War.cs` `Wreck` (`quiet` path). **Fixed in review (below).**

## Questions for the owner
- In `BUILD011_TRY.md`: the filled hole's look, and "Waiting for Construction Vehicle". Both have a working default.

## Review (6 Dec 2026)
Checked all six items against the code. Steel, the kit workers, the waiting words, saving of team numbers and the five WarBuildTests hold. Fixed:
- **Split-off Engineers had a stale or no number.** Detach (`NewSquad`, `Battle/BattleSim.Detach.cs`) copied the trade but not a team number, so men split off a team showed the number of whoever last used that squad slot, or plain "Engineer team". The old window counted them as a new team. Now they get the next number from `TeamsMade`.
- **Early quiet ruins never faded** (the builder's find). `Wreck` now gives a quiet or unfinished ruin `RuinAt = LongFaded` (far below any tick), and `RuinAge` reads only -1 as "not fallen". `BattleSim.War.cs`.
- **A filled hole's label said "in ruins".** `BuildingNow.Closed` added last in `WarView.cs` (line in CONTRACTS); the label now says "Bug hole, filled". `View.cs` not changed by the review.
- Checks: `V011OwedRulesTests` now 7 (new: split-off team number; early quiet ruin gone; the label's `Closed`). Each of the three failed once with its fix taken out, and passes now; `B5DetachTests` and `V011OwedTests` pass. Release build 0 errors, no warnings in the touched files.
