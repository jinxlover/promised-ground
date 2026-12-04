# Playable build: the DEVELOPER panel (F12)

**State: done.** Branch `play/dev`, copy `E:\Dirtside-data\wt\play-dev`. It holds the newest window, orders and balance parts too. Keys: [play-dev-howto.md](play-dev-howto.md). Pictures: `play-dev/`.

## What works
- **Cheats** go through one door, `ICheatable.Do` (`Dirtside.Sim/Cheats.cs`, `BattleSim.Cheats.cs`), as `Cheat` records between steps. Same seed, orders, cheats and numbers at the same ticks: same battle, with 1 or 10 threads. All in the brief are there. New bodies go into places kept free from the start (3000 bugs, 220 people); after that it says "Full".
- **Looking inside** (`BattleSim.Debug.cs`, `DevDraw.cs`): everything in the brief, each a switch; click a body to read about it and follow it.
- **The recording** (`BattleTape.cs`) stands at the battle's door (`IDoor`) and writes down every order, cheat and changed number, and the battle's hash every 100 ticks. `--play --replay report.zip` plays it in the window and stops at the end; `--play --replay report.zip --check` does it in seconds without a window and says whether it is the same battle.
- **Log** (`GameLog.cs`): `%APPDATA%\Dirtside\logs`, one a session, newest twenty, at most 32 MB, written on its own thread. It replaces `dirtside-log.txt` beside the program. `--log` starts with everything written down.
- **Reports** (`ProblemReport.cs`): `%APPDATA%\Dirtside\reports`. A crash makes one too, without a picture.

## Evidence
- The whole window script, hidden, with this panel in it: 145 checks, 0 wrong. A battle with orders, 40 cheats and a changed number, saved and played back in the window: tick 854, hash `FE3EF0EC3749C7A3` both times, all 9 checks agree. A recording with one number changed is noticed (`TapeTests`).
- A crash made on purpose: the log has the stack and what led up to it, and the zip is there.
- `CheatTests`, `TapeTests`, `CommandTests`, `OrderTests`, `ChangeTests`, `BattleTests`, `SettingsTests` pass. The whole suite wasn't run: that belongs to the join.

## Contracts changed (all with defaults, nothing else has to change)
- `PlayContext`: `Chosen` (groups in hand, set by Commands) and `Watch`. `PlaySetup.Replay`. `IUi.Cheat`: a toggle that is orange while on.
- `BattleSetup.SpareMen`, `SpareBugs` (0: the battle is what it was). `BattleEnd.Won`, `Lost`. `BattleData.Changed`.

## Not done, or to know
- Never run in a visible window: the real session's log, the crash message box and "Show the file" are untested there.
- A replay needs the same build and the same battle files; the report names the build it came from. A replay in the window goes a tick or two past the end before it stops.
- The bugs' orders are move, attack, hold, fall back and back to the computer. They have no guns to command.
- "Nobody panics" also keeps households from giving up because of losses.
- The card's memory is shown only for the effects' clouds.
- The howitzers and mortars are 6 and 4 again in `tactics.json`, as the orders part says; the first balance commit had made them 5 and 5.
