# Track battle

**State:** started 4 December 2026. Plan below; nothing works yet.

## Plan
1. `src/Dirtside.Sim/Battle`: ground (height grid, craters, trenches as a graph, what each lookout can see), worker threads, bodies.
2. Fighting: rounds as rays with spread, shell armour by side and material, parts off, wounds, blasts shielded by ground.
3. Soldiers, squads, one human commander, guns that register. Then bugs, households with Beadles, scouts, masses, attacks.
4. `src/Dirtside.Tool`: headless runs, top-down pictures, loss curves, timing, hash. Watch, fix what is stupid, repeat.
5. `--live battle`. Tests: same seed same battle at 1 and 10 threads; no allocation; speed.

## Rules I keep
Every choice has a line: who, what, why. Nobody uses what they haven't seen, heard or been told. All bugs are there from the start: no free waves.
