# Scale: the war on the whole planet (loop/scale)

**State: done, rules only.** Nothing has been seen on a screen. It runs on the present stand-in `Planet.cs`, whose size limit I lifted to 48 km. **The default `WarSetup` is still 2.4 km:** the planet is `new WarSetup(16000, 18000, ...)`.

**Try it:** `Dirtside.Tool planet --fight [--also] | --march | --hour | --hash [--also]`. No graphics card needed.

## Measured: 32 km across, headquarters 18 km apart, 4 threads, i5-10600K, budget 50 ms a tick
The PC had other work all the time. "Clean" is the quickest of three identical runs for each tick; "a run" is one as it came.
| | Average | 99 in 100 | Worst | Memory |
|---|---|---|---|---|
| 10,000 bugs and 605 soldiers in one place, 150 s: clean | **2.7 ms** | 3.5 | 15 | 317 MB kept |
| the same, a run | 3.4 | 9 | 31 | |
| with two more fights of 1,000 ten km away and 5,000 asleep, 300 s: clean | **3.8 ms** | 5.6 | 23 | 236 MB kept |
| the same, runs | 4.3 to 4.8 | 9 to 12 | 42 to 83 (83: the very first tick) | 282 MB in all |
| 20 squads and 1,000 bugs marching 16 km, 4,000 asleep | 0.6 to 1.2 ms | | | 438 MB in all |
| **An hour of a quiet war with 5,000 asleep** | **0.34 ms: the hour took 25 s, 146 times as fast** | | | 195 MB in all |

- **Same number on 1, 4 and 10 threads** after 150 s of three fights (3,600 bugs and 119 people dead). The old battle's two numbers are what they were before I began (00C820229EDFF447, D476C46AB27E4E82).
- **Marches, 4 planets, everybody arrived every time.** Trucks 30 min (9.1 m/s), on foot 66 to 75 min, nests 90 to 130 min. Wounded, carried and lakes were not tried: the stand-in planet has no lakes.
- **Float is enough for places.** Near the edge of 32 km the next number is 1 mm away, of 48 km 2 mm. A walker loses at most 0.6% of his pace (2% on 48 km), a crawler 3% (6%). Tested; also a fight 20 km from the middle.

## How it works now
| File | What |
|---|---|
| `Battle/Footing.Pages.cs` | Ground in pages of 32 m, made by whoever asks, let go after half a minute. They follow only from the Earth and what stands. The land is asked every 2 m (it costs 0.5 µs) |
| `Battle/Footing.Ways.cs` | Corners of buildings by districts of 128 m, not over the whole map |
| `Battle/BattleSim.Table.cs` | The table of neighbours wraps round every 1.5 km |
| `War/WayMaps.cs` | Far: 64 m squares with steepness, water, roads. Near a walker: pieces of 256 m on 8 m squares, shared |
| `War/BattleSim.War.Quiet.cs` | Squares of 256 m that know where enemies are; cheap ticks for those far from any; `Quiet`, `Run`; `WriteFar`, `ReadFar` |
| `War/BattleSim.War.Rides.cs` | Trucks for squads |
| `Earth/Earth.cs` | Where only feet have been, grass grows back once 5,000 pages are used. Craters and banks stay for ever |

- **Cheap, and exact to wake:** no group bodies. With no enemy within 256 m a walker thinks every fourth tick and goes straight on between. He is always in his real place, so waking is just the next full tick.
- **Trucks, no orders needed:** a squad told to **Move** over 400 m with no bugs near waits for an empty truck within 300 m. They get out 45 m before the place, when bugs come near, when told otherwise, and hurt if the truck is destroyed. **Attack** always goes on foot. Trucks driving the same way wear a road; on it they are up to 80% faster. All on F1, "Long ways".
- **Water** is waded slowly; more than 15 m from a shore nobody gets through.
- **Nests keep together** on a long march, as slow as their slowest. Before, one lay strung out over 4 km.

## Contract changes
- `WarView.cs`, `IWar`: `Quiet(out why)` and `Run(ticks, out why)`.
- `war.json` has `march`; `hive.most` is 20,000 (was 10,000). 80 trucks, 240 workers, 1,200 buildings (were 48, 160, 400).
- `WayMaps.Ask` also wants where the asker is (else the whole planet is worked out); `Changed(x, z, r)`; `Work` is gone.
- `_g.Solid[...]`, `NodeAt[...]`, `SeenBy[...]`, `Owner[...]` are now `Stuck(x, z)`, `NodeOn`, `Seen`, `OwnerAt`. In a war the arrays are empty.

## For the others
- **VIEW:** for fast time call `Run(n)` instead of `Step`; it stops in the very tick a fight begins or something is lost, and says why. `Happenings` then holds all n ticks. Soldiers on trucks: `Act.Ride`, `Carrier` = the truck, `Lift` 1.1. The grass that grows back comes as ordinary `Earth.Changes`.
- **SAVE:** after the Earth and the buildings (`Footing.Stand`) are back, `WriteFar`/`ReadFar` do everything hidden in the files above, tested against a war that was never saved. New fields elsewhere: `Body.Over, Far, FarAt`, `Squad.Truck`, `Household.March`. Pages, corners and neighbours need no saving.
- **MAP:** only `ILand.Height` and `Sample` are asked, from many threads. `Water` above 0.5 is wet, from 0.97 nobody gets through: **leave a way between the headquarters.** Making a war asks 2.3 million times; keep `Height` near 0.5 µs.
- **Supply:** trucks with far to go need `_task[i].Way = 1 + Ways.Ask(...)` at least every 30 s. `CanLift` says which trucks may be taken for squads.

## Limits I left
- **64 squads at once (704 soldiers and Engineers), as before,** because what is seen is one bit for each squad. One fight of 600 leaves 9 squads for everywhere else.
- After a fight is won, nests told to attack an empty place crowd there (2,000 counted as stuck). That is the stand-in Hive.
- New ground makes a few KB a tick until the stores are large enough; a quiet war allocates nothing.
