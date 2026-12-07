# v0.1.2 kills (wave 3): kill moves, knocks, the Tunnel bug's charge

Worktree `E:/Dirtside-data/wt/v012-kills`, branch `track/v012-kills`, cut from `v012` after the Wave 2 join (a6a82cd). In progress.

## Plan of work
1. Data: kills.json in full (every fighting bug's moves, the Biter's and the Hive guard's, jaw moves for men in trenches, torn in two, the charge, spacing), settings lines.
2. Rules: BattleSim.Kills.cs (grab, save window, beats, release, knocks, burning), the busy gate, spacing, the charge.
3. Checks: V012KillTests.
4. Picture: kill clips by name, the held man placed by his killer, knocked falls, gore beats, direct control.
5. Bug kill clips (tools/blender/bugs, numpy, CPU) from kills.json's times.
6. tools/killbake and RagdollBake pins, tears, motors (the humans track runs it).

## Status
Started.
