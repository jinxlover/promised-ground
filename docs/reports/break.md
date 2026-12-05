# The breaking test (5 December 2026)

**State: done. Four runs, once each, none cut off, none crashed.** Each took about 2 minutes. Every run was stopped by the tool itself, well past unplayable (under 8 frames a second while the battle fell behind).

PC: 12 processor threads, 64 GB main memory, RTX 3060 (12 GB). Window 1600x900. Before each run nothing else was on the card
(no game, no other agent): about 1.9 GB of card memory and 4 to 15% busy, from the desktop and browsers. So the numbers are clean.

## The owner's table: units on screen (bugs + soldiers) when it gets worse

| Run | Under 60 fps | Under 30 fps | Under 15 fps (unplayable) | Battle can't keep up with real time | Crash |
|---|---|---|---|---|---|
| Close, Normal | 5,500 | 10,800 | 19,800 | 19,800 | none |
| Far, Normal | 12,100 | 22,900 | 31,800 | 31,800 | none |
| Close, Low | 5,600 | 14,000 | 20,000 | 20,000 | none |
| Far, Low | 12,100 | 22,900 | 31,900 | 31,900 | none |

In plain words: **up to about 10,000 on screen it plays well; at about 20,000 close up or 30,000 from far out it can't be played.**
The game never crashed and memory never ran short: the game used about 4.8 GB of main memory (the PC stayed at 40% full) and the card about 5.7 of its 12 GB, flat the whole time.

**What gave way: the processor, on the picture's side.** The rules were not it: at 30,000 bugs they took about 20 ms a tick, under half
their 50 ms. The card wasn't it either: it got *less* busy as it slowed, waiting for work, and Low graphics was hardly faster than Normal.
The part of the processor that gets each frame ready (moving and posing every body before it is drawn) is the wall.

## Notes
- **60 fps is the screen's limit** (the game waits for the screen), so "under 60" means the first step clearly under it (49 to 55 fps).
- **Far, Low had one stall at 4,500 on screen** (17 fps for a few seconds, the battle at 0.76x), then went back to 38 to 51 fps. Something passing, on the PC or in the game; it didn't come back. The table gives the lasting points.
- **Soldiers ran out of room at about 1,600 to 2,200.** 64 squads is the most the squads' own bit masks hold (`BattleSim.Squads.cs`), so the test made spare squads bigger instead of more. Beyond that only bugs were added. That is a limit in our code, not the PC.
- The room kept for 200,000 more bugs costs the rules about 5 ms a tick by itself, from the start. Small next to the frame times above.
- One short trial run of the tool (36 s, 2 steps) came before, to make sure it worked. It is not one of the four.

## What changed in code
- `tools/break.smoke.txt`, `tools/break-far.smoke.txt`, `src/Dirtside/Play/PlaySmoke.Break.cs`: the stepping tool (`break close|far MINUTES`).
- `BattleSetup.NoCaps` (the sim) and `PlayApp.Unbounded`: bigger spare squads and room. Only the test sets them; the game's own caps are unchanged.
- **Memory full is now a plain message, never a silent close** (`src/Dirtside/Play/Headroom.cs`): F12 "Put somebody here" refuses in plain words when main memory is 90% full or too little is free; running out anyway gives a message that says the PC ran out of memory. Proved by `tests/Dirtside.Tests/HeadroomTests.cs` (6 tests; broken on purpose once and caught).
- No faults of ours were found by the runs. View.cs untouched.

Logs: `docs/reports/break/*.log`.
