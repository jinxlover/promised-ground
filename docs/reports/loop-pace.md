# LOOP-PACE: a long war must not slow down

**State: done.** Branch `loop/pace` from `loop/base` d1f91c3.

**The problem:** `Dirtside.Tool planet --age` (seed 7, 38 squads, one in eight sent somewhere every 10 game minutes, 5,000 bugs asleep) went 1.13, 2.30, 2.70, 3.84, 4.81 ms a tick over hours 1 to 5; fast time fell from 44x to 10x.

## What it really was (measured, every part of a tick timed and counted every 10 game minutes)
1. **Not the squads walking, mostly.** Squads' thinking, sight, rides, supply and long ways stay small and flat. Lookouts and the ground they need grow a little in hour 1 as squads spread out.
2. **The Hive wakes at about 1:15.** A squad sent across meets a nest, there is a small fight, and the Hive's stand-in wakes every nest and sends three at the ship again and again. From then 5,000 bugs walk.
3. **The war is lost at about 3:20.** The nests reach the ship and wreck it. After that 4,140 bugs crowd the wreck for ever, every one thinking in full every tick (2.4 microseconds each). Hours 4 and 5 measured a war that was over.
So the age run was never a quiet war after hour 1. What could be made cheaper:
- **Feet** (`Tread`, one thread): every 32nd body that moves presses the grass; 5,000 marching bugs made 155 a tick, 0.7 to 1.1 ms.
- **Ground pages made again and again:** 3 to 4 a tick at 0.2 ms each (the planet's noise), three of four made before. Mostly squads standing calm far away: each looked about once a minute, which made its ~130 pages again (they are let go after 38 s).
- Tried and dropped: keeping pages five minutes while there are fewer than 12,000. Pages filled to 12,000 in half an hour and page making fell only a little.

## Changed
- `BattleSim.cs` `Tread`: in a war at most 24 tramples a tick, starting each tick somewhere else in the list. No new state. The old battle treads as before.
- `BattleSim.War.Quiet.cs` `ChooseEyes` (far stepping): a squad that stands where it last looked, with no enemy within 256 m, looks again every 10 minutes instead of every minute. When an enemy comes near it looks at once, as before.
- `Dirtside.Tool planet --age`: says when the Hive wakes and when the war is over, marks those hours, `--parts` gives where each 10 minutes' time went (not the average since the start), `--keep FILE` saves the war every hour, `--from FILE` begins from a save.
- Not changed: `View.cs`, `BattleSim.War.cs`, WayMaps, Footing.

## Measured after (4 threads, other tracks' programs on the PC too)
- Instrumented run before the last clean one (5 hours): 1.03, 1.72, 1.72, 2.87, 3.53 ms a tick. Hours 2 and 3 (Hive awake, marching) are level; before they went 2.03 -> 3.41. Feet 0.77 -> 0.16 ms; page making by lookouts about halved. Hour 4 holds the fight at the ship and the loss; hour 5 is the lost war, level within itself.
- **Proof run** (`planet --age --hours 5 --parts`, clean build, 11.5 minutes): **0.81, 1.36, 1.39, 2.52, 3.44 ms a tick** (62, 37, 36, 20, 15 times as fast); before: 1.13, 2.30, 2.70, 3.84, 4.81. The Hive woke by 1:20 and the war was lost by 3:20; the tool said both. Every 10 minutes is level within each state of the war: hours 2 and 3 (5,000 bugs marching) 1.36 and 1.39; from 3:50 to 5:00 (the lost war) bodies 2.55 ms each 10 minutes. Ground stays within its limit (5,072), memory 446 -> 554 MB kept, a save stands still 10 ms, 112 to 147 bytes a tick once the Hive is up. What still grows a little in hour 1 is lookouts and their ground as squads spread (table and prepare 0.41 -> 0.67 ms).
- Same war on 1, 4 and 10 threads: 145BF373B593E9AD (as loop/base). Old battle: same number as loop/base built from d1f91c3 (`battle --hash --country`: 7AF4A401445AFBE1 on both). 39 rule tests pass (Save, War, Planet, Far, Battle, Order), `EverythingIsSavedOrMarked` among them.
- A quiet hour (`planet --hour`): 131 times as fast, 0.38 ms a tick, 0 bytes a tick.

## For whoever is next
- **The Hive track:** after the ship falls, nests keep running at its middle for ever (4,140 bugs, 10 ms of work a tick). And the stand-in wakes all 5,000 at the first fight. Both are its file.
- **The age run itself** wakes the Hive at 1:15 and loses the war at 3:20 every time (seed 7). If it should stay a quiet war, squads must not be sent into nests; I left it as it is and made it say so.
