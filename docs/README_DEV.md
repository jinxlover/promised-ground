# Dirtside (working title)

A strategy game on a bug planet: build colonies and factories, and fight for the ground. Drawn by our own renderer on BRUTAL, begun from WinterLine's code.

**Nothing to play yet.** Start with `docs/PLAN.md`. Agents: `CLAUDE.md`.

| | |
|---|---|
| `docs/` | Plan, art, bug industry, film, engine. `docs/design/` is the game design. `docs/engine-notes/` is from WinterLine |
| `src/Dirtside.Sim` | The rules |
| `src/Dirtside` | The picture and sound |
| `data/` | Recipes, research, and the programs that make and check them |
| `art/concept/` | Approved and target pictures |
| `E:\Dirtside-data` | Captures, caches, working copies |

A picture of the running battle: `python tools/run.py --gpu --max 5 -- src/Dirtside/bin/Release/net10.0/Dirtside.exe --live standin --out E:/Dirtside-data/out/a.png`

The explosion volumes (`assets/volumes`, 0.8 GB) aren't in git: copy them, or rebuild with `python tools/blender/build_volumes.py all --no-preview`. The live battle's own (`burst_1..3`, `blaze`) come from `tools/blender/live_volumes.py`.
