# Track factory

**State:** both sides build themselves up for ten days on every seed tried, books exact. Finished as a first version. Pictures, logs and books: `E:\Dirtside-data\out\factory\seed*`.

**Try it:** `Dirtside.Tool factory run --seed 1 --days 10 --why` (25 s) · `factory speed` · `Dirtside --live factory` (runs; nothing is drawn until the parts for it are joined).

## What works (`src/Dirtside.Sim/Factory`, numbers in `data/factory`)
- **Works:** two-lane belts in runs that store gaps, splitters, bridges, buried and faster belts, arms, chests, sheds, heaps; any of the 190 recipes; fire, steam, posts; pipes as shared levels, with outputs that choke.
- **People:** names, needs, meals, sleep, jobs, houses, ships, accidents, graves. Everything built is carried from a real store and worked on.
- **Steward:** a belt road, works in columns both sides, then widens whatever never rests. **Household and Elders:** trades, seams, worn trails with traffic on the right, Hearth, cocoons in ranks of material, gardens, the dead opened and given back.
- **`Works.Explain`** answers "why is it there" for every thing (`seed*_why.txt`); chambers in `seed*_household.txt`.

## Ten days, both sides together (seeds 1, 2, 3)
| | 1 | 2 | 3 |
|---|---|---|---|
| People, machines, extractors | 57, 78, 27 | 60, 83, 25 | 61, 81, 24 |
| Machines working / starved / full at the end | 51 / 5 / 21 | 47 / 14 / 22 | 48 / 13 / 20 |
| Iron; rifles, crates of rounds, machine guns made | 10,485; 26, 7, 13 | 10,326; 17, 4, 4 | 10,563; 37, 8, 11 |
| Bugs, of them fighters | 492, 220 | 491, 218 | 497, 217 |
| Weight dug and brought = weight found | 19,947 | 20,014 | 19,827 |
| A tick | 0.05 ms | 0.05 ms | 0.05 ms |

- Books checked every 2,000 ticks: wrong 0 times. Humans alone on seeds 1 to 6: 79 to 86 machines, 23 to 41 rifles.
- Nothing from the landing crates can reach a machine, so all arms made are from dug ore. Bugs brought 40 iron slabs and have melted over 3,600.
- **Bottlenecks:** days 1 to 4 belts and arms (cogs); later nitre, so powder: rounds are few and grenades almost none. Idle: nails, saws, tools (one machine is already too many).
- **Speed test:** 10,000 machines, 20,000 arms, 252,000 items: **0.84 ms a tick**, nothing allocated. Growing towns allocate about 55 bytes a tick, when something is planned or born.
- About 10 to 40 ticks in ten days take over 10 ms (worst seen about 30). Not tracked down: every part shows them, so partly the busy PC, partly long path searches.

## Seams for the battle rules (`World.cs`)
`World` = time, dice, ground, bodies, places, happenings. `FactoryRules` hangs on one and can share it. Battle takes a body with `Claim`, gives it back with `Release`, ends it with `Kill`; the factory buries or melts it (tested). `Works.Riders` gives every item on a belt.

## Not there, or stand-in
Trains, promises, second colony, barrow earth for humans, fittings, pipeline pumps, night shift, wrecked buildings, Noise, learning from human dead, heat and damp. Crude and heavy recipes run in the engine but the steward doesn't use them. No queues or pushing between bodies. Bugs' old dead teach three lessons only. The tool is drawn for judging layouts.

## Choices I made
Tile 1.5 m. Belt bridges early (the tables need shell for buried belts). Landing crates bigger than the story's four. Charcoal from coal, so saws can't choke. Weavers tend gardens; moulting runs twice as fast as the table.

## Outside my files
`Live/LiveRun.cs` (the "factory" switch), `tests/Dirtside.Sim.Tests/FactoryTests.cs`, `src/Dirtside.Tool` (the battle track has the same project: keep theirs and add the one `factory` line from my `Program.cs`; `FactoryTool.cs` and `TownPicture.cs` drop in). `View.cs` untouched.
