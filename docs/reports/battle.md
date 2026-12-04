# Track battle

**State: works.** The rules of battle run, both sides are played by the computer, `--live battle` uses them. No picture parts of mine.

## What is there
- `src/Dirtside.Sim/Battle`: `BattleSim` (an `ISim`). `BattleSetup(seed, bugs, men, field, threads) { Gathered }`. `BattleField` = ground heights, trench lines, blocks; `BattleField.Barrows` is the headless map with folds, barrows and two trenches.
- `data/battle/{weapons,bodies,tactics}.json`: every number, built into the library (`--data <folder>` tries other numbers without building).
- `src/Dirtside.Tool battle`: `--battle-map` (pictures from above; **blue ground = dead ground**), `--curves N`, `--bench`, `--hash`, `--smooth`, `--log` (every choice: time, who, what, why), `--who` (one body in words).
- **People:** squads with leaders and heirs, outposts that fall back by bounds, machine-gun arcs, reloads, grenades, launchers, pinned and broken men, rescue, dragging, treating, ammunition fetched from a dump, reserves that reinforce or counter-attack along the trenches, guns and mortars that find the range, shift, and stop near friends.
- **Bugs:** 24 households. Scouts' news counts only if they get home. Beadles hear neighbours and agree; they gather in dead ground, go together, near ones first; Shovellers lead and throw up banks, Hurriers follow behind them or go from hole to hole, drop into the trench and roll it up, break-ins call others, too many losses send them back. Dead are carried home, ours too.
- Nobody is spawned, healed or removed except the dead who are carried home.

## Measured (i5-10600K, other agents also running)
| | |
|---|---|
| 300 + 3,000 | **1.1 ms a tick** (99 in 100 under 4.6). Budget 12 |
| 300 + 9,700 | **3.1 ms** (99 in 100 under 12, worst 28). Budget 35 |
| Allocation | 1.7 KB in a whole run however long, so none per tick |
| Same battle at 1, 3, 10 threads | yes (150 s); the test fails when broken on purpose, as does the allocation test |
| 300 men, trenches, 10 seeds, 7 min | men dead 21 to 174 (average 101), line always held in the end; bugs dead about 2,550 |
| 200 men, level ground, one trench (as `--live`), 10 seeds | men dead 58 to 184; **the line falls in 5 of 10** |
| Held up over 5 s | people none or nearly; bugs a few hundred moments, nearly all queueing in a crowd |

## For the others
- Kinds 0 to 4 are the stand-in's. New: `bug_beadle`, `bug_censer`, `bug_porter` (no models yet; `crowd` draws stand-ins). Places: `gun_howitzer`, `gun_mortar` (**no models exist**), `store_shells`, `coffin_closed`.
- `Blast.What` = index into `BattleSim.Munitions`; `Shot.Other` = body hit or -1; `Shot.From` is a direction of length 1. `Spray` with Body -1 is the splash. Tick 1 reports the old shell holes. `Carrier` is set for riders and carried dead, not for the dragged wounded.
- Crater shape: `Earth.Dig` (0.3 r deep, raised rim); banks: `Earth.Heap`. `ground` should draw these or call `sim.Ground`.
- `--live battle`: use 200 men; the thick of it is `--from 130` to `240`.

## Edits outside my files
`LiveRun.cs` (one switch line, one function, dispose), `Dirtside.Sim.csproj` (carries the data), `Dirtside.sln`, `src/Dirtside.Tool` (laid out like `factory`'s: keep both lines in `Program.cs`).

## Honest gaps
- Bugs lose about 80 % when they attack: they pull back, but late, and the main fight lasts about 3 minutes. W2 wants 15.
- Shell holes don't cave trenches in, nobody digs during the battle, walls can't be broken, no smoke, no vehicles, no flyers, no tunnels.
- Rescue works in lulls; in a break-in most of the fallen are finished off.
- Own lookouts stand for squads' eyes (64 places); single men check their own line only when they aim. Balance is first guesses.
