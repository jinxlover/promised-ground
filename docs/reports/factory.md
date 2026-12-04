# Track factory

**State:** started 4 December 2026. Plan below; nothing works yet.

## Plan
1. **Shared seam** (`Factory/World.cs`): bodies, places, dice, ground, time, happenings. Everything else hangs on it, so the battle rules can use the same one.
2. **Works** (humans): tile map of 1.5 m, belts in segments that store gaps, splitters, bridges, arms, machines with any of the 190 recipes, fuel, power grid, pipes, stores, ledger.
3. **People**: names, five needs, day plan, jobs, carrying, building by hand from real stock.
4. **Steward**: the human computer player. A main belt road with works in columns on both sides.
5. **Household** (bugs): trades and chambers as data, trails that wear in, matter counted exactly. **Accord**: their computer player.
6. `src/Dirtside.Tool`: ten-day runs, pictures from above, speed test. Look, repair, repeat. Then `--live factory`.
