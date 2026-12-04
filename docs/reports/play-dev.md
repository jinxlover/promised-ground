# Playable build: the DEVELOPER panel (F12)

**State: done.** Branch `play/dev`, copy `E:\Dirtside-data\wt\play-dev`. It holds the joined build `play/base` as of a673544 (window, orders, balance, soldiers, repaired rules). Keys: [play-dev-howto.md](play-dev-howto.md). Pictures: `play-dev/`.

## What works
- **Cheats** go through one door, `ICheatable.Do` (`Dirtside.Sim/Cheats.cs`, `BattleSim.Cheats.cs`), as `Cheat` records between steps. Same seed, orders, cheats and numbers at the same ticks: same battle, with 1 or 10 threads. All in the brief are there. New bodies go into places kept free from the start (3000 bugs, 220 people); after that it says "Full".
- **Looking inside** (`BattleSim.Debug.cs`, `DevDraw.cs`): everything in the brief, each a switch; click a body to read about it and follow it.
- **The recording** (`BattleTape.cs`) stands at the battle's door (`IDoor`) and writes down every order, cheat and changed number, and the battle's hash every 100 ticks. `--play --replay report.zip` plays it in the window and stops at the end; `--play --replay report.zip --check` does it in seconds without a window and says whether it is the same battle.
- **Log** (`GameLog.cs`): `%APPDATA%\Dirtside\logs`, one a session, newest twenty, at most 32 MB, written on its own thread. It replaces `dirtside-log.txt` beside the program. `--log` starts with everything written down.
- **Reports** (`ProblemReport.cs`): `%APPDATA%\Dirtside\reports`. A crash makes one too, without a picture.

## Evidence
- On the joined build, this panel's part of the window script, hidden: 67 checks, 0 wrong. A battle with 3 orders, 44 cheats and a changed number, saved and played back in the window: tick 854, hash `6898E2F907AE0124` both times, all 9 checks agree; `--check` without a window says the same. (The file: `E:\Dirtside-data\play-dev-smokealanceeports`.) The whole window script ran before the join: 145 checks, 0 wrong. A recording with one number changed is noticed (`TapeTests`).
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

## To join it (play/base had uncommitted work in PlayApp.cs and PlaySmoke.cs when this was finished, so it was left alone)
Merge `play/dev` into `play/base`. The rules merge by themselves. Where the two meet:
- `PlayApp.cs`, `StartLog`: take this side. The session logs replace `dirtside-log.txt`, so `dirtside-log-before.txt` isn't needed. Anything that looks for `dirtside-log.txt` beside the program must look in `%APPDATA%\Dirtside\logs`.
- `PlayApp.cs`, `Start`: keep both sets of options; `new PlaySmoke(folder!, minutes) { Only = only }`.
- `PlaySmoke.cs`, `Attach`: `if (Only == "dev") ... else if (Only == "crash") ... else if (!Long) Write();`. The script ends with `Developer();` before Escape and Quit; let it take 22000 frames.
