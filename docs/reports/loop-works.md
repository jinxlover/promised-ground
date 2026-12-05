# WORKS (loop/works): real supply on the planet

**State:** done and proved headless; nothing seen in a window. `Dirtside.Tests` (the window) still builds; settings tests pass. Branch `loop/works` from `d1f91c3`.

## What there is now
- **Every building keeps its own store.** Mines and farms dig into theirs (a mine digs faster on a richer field: `supply.digRich`, `digMost`); works make from what is in theirs and into it. Full store: it stops and says "waiting for a truck".
- **Workers walk by themselves** to mines, farms and works that need them, nearest first, the building put first first. Fewer than the crew: slower, and it says so.
- **Trucks with nobody's orders** (`BattleSim.War.Haul.cs`), planned once a second on one thread:
  - *Ammunition* goes outward: each depot is filled from the nearest depot (or the ship) nearer to the ship, which asks for the depots behind it too. So a chain makes itself and a truck drives only its stretch. Rounds and shells have half a depot each.
  - *Ore* goes the short way: a works takes its inputs from the nearest store that has them, any direction. What no nearer works wants goes home, store by store, as far as there is room. What works make goes to the ship.
  - *Shells first:* ore lies in a depot only in the room ammunition leaves; ore that lies where shells should is carried away right after ammunition, and shells still come.
  - The building put first is served first. Smallest load worth a drive: `supply.least`. A mine waits for half a truckload.
  - A truck that dies loses its load, and its line is cut for `supply.cutFor` s: no truck drives it meanwhile, and the line shows red where it happened. Then trucks try again.
  - A truck taken for a squad's ride gives up its errand. 80 trucks at most: the ship's panel says "Most trucks: 80 of 80".
- `CopyLines` and `CopyLineWay` show the real lines and the way a loaded truck drives. `WhyShort` is one plain sentence (also "Ore fills this depot"). New in `WarView.cs` (added only): `IWar.FightLeft(depot)`, minutes of fighting the squads round it have.
- **Humans burn:** every `supply.scorchEvery` s of work a mine or works scorches and wears another patch of its yard, for good. Roads still wear with `fades: true`.
- **The armed vehicle** takes ammunition like a squad: `Rearms(...)` in `Supply.cs`, for hands to call from its tick (see `CONTRACTS.md`). Only bodies of kind `truck` haul, so it needs a kind of its own.
- Numbers (all in `war.json` and on F1): truck carries 200 (`supply.truckCarries`, the name research raises), 0.1 s a piece, depot holds 400, ship 20,000, works and mines 200, least 25, cut 120 s. `walkBeside` and `carryMen` are gone (nobody read them).

## Joint edits and shared files
- `BattleSim.War.cs`: none. `View.cs`: none. `Orders.cs`: none.
- `BattleSim.War.Build.cs` (build's): one line in `WhyNot`, the 80 trucks.
- `WarView.cs`: one member added, `FightLeft`. `WarData.cs`: `SupplyData` changed (truckHolds became truckCarries, new numbers). `PlanetTool.cs`: `--age --depots KM`.

## Measured (i5-10600K, 4 threads, other tracks running)
- `supply --chain` (planet 7, orders only): two mines and a works by the ship, depots at 2.7, 5.3 and 8.0 km (the last two once iron allowed, at 16 min), a squad sent 8 km out. **Crates at the 8 km depot after 45 min** of war; then the works was switched to shells and they walked outward too. 40 s of PC time.
- `supply --far`: iron 3.9 km out, a works beside the mine: line mine -> works moving, rounds made at 18 min (workers walk 17 min). Passed.
- Truck killed on the line ship -> depot: line Cut at once, Moving again after 118 s. Passed.
- Save while 3 lines haul, loaded, 100 s on: the same war. Passed.
- 1 and 4 threads, 30 min of the chain: 286B9502FD8F73E2 both. Passed.
- Quiet war with 6 trucks driving: 0.44 ms a tick, 500 to 1,600 bytes a tick. The runtime's samples name only new ground pages (`UInt32[]` of Earth) and way pieces as roads are first worn; nothing from supply. Over hours it falls: see `--age`.
- `AFullDepotStillTakesShells`: broken on purpose (ore counted against shells' room): it failed; restored: passes. `EverythingIsSavedOrMarked` and the War and Save tests: 14 pass.
- Old battle: 152ACD31E475A493.
- `planet --age --hours 5 --depots 7.5` (depots 2.5 and 7.5 km out, 7 trucks): **cut off at 20 min, after hour 4.** Last line: `4  564 MB kept  626 MB  pages 5677, earth 5095, ways 222  save 14.6 MB (14 ms still)  4.49 ms a tick  11 times as fast  110 bytes a tick`. Earth stays at 5,000 to 5,095 pages from hour 1 (bounded); bytes a tick 4,668, 1,002, 82, 110. A tick grows 1.55 to 4.49 ms as before (base's open question; trucks add to it).

## Open
- Workers walk; a far mine waits for them (17 min for 4 km). They could ride in trucks later.
- Shells are only what the ship landed with until somebody switches a works to shells.
