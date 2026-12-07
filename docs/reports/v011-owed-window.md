# v0.1.1 owed-window

Branch `track/v011-owed-window`, worktree `E:/Dirtside-data/wt/v011-owed-window`, from `v011` at ddb5d13. In progress.

## 1. Cargo trucks: selectable, their own panel (A3.3)
- A click on a cargo truck takes it; Shift+click adds or takes it out; Ctrl+click every cargo truck on screen; a box over trucks and nothing else of ours takes them; a double click follows it. Trucks are a hand of their own, like workers: taking anything else lets them go. A white ring marks each truck in hand.
- Panel "Cargo truck" ("Cargo truck, waiting" when it waits on your word; "3 cargo trucks"): **Move** (M, or a right click on the ground), **Stop** (S; H does the same), **Back to work** (new key deed `work`, End). T drives the first truck in hand.
- Move: the truck drives there and waits; Stop: it waits where it stands. Waiting trucks take no loads. A load on it when told goes back to the store it came from. Back to work: the rules' hauling again.
- Icon `order.work` drawn in `tools/icons/make_icons.py` (a truck with a crate, a green arrow); sheet rebuilt (only the new icon changed).
- Number: `data/interface.json` `trucks.gap` 9 (metres between trucks sent together; look only, like the other interface.json numbers, no F1 line).

## 2. Shift+order to one man queues (A3.1)
- Window side only (`src/Dirtside/Play/CommandsQueue.cs`). An order with Shift to a man told alone waits while he is on his way and goes to him once he is within 3 m of his spot or has stood still 2.5 s. Without Shift his queue is gone; an order to his whole squad takes him back and drops his queue. Patrol and Follow never end (as squads). Up to 8 waiting a man; the men in hand show their queue as numbered lines, like squads.
- Not saved with the war (it is the hands', not the rules').

## Rules (sim) change, kept small
- New file `src/Dirtside.Sim/War/BattleSim.War.TruckOrders.cs`: the truck orders and `ITruckHands.TruckWaits(body)` (an interface beside the rules, as `IChanging`, so the window can ask without touching `View.cs`).
- Hooks: `Battle/BattleSim.Orders.cs` `Give` (one line, first: an order with Group -1 and Man = a truck's body); `War/BattleSim.War.Haul.cs` (two conditions: a waiting truck drives to its spot like one going to be mended; it is no free truck).
- The order is `Order(Move/Stop/Hold/Auto, Group: -1, Man: truck body)`: no new OrderKind, `Orders.cs` untouched. `View.cs` untouched.

## Joint files
- `KeyMap.cs`: deed `work` ("Back to work", End, both layouts) added at the end of `All`.
- `InterfaceData.cs`: `Trucks` (`TrucksLook.Gap`).
- `docs/CONTRACTS.md`: the truck row of the command panel table.

## Checks
(to come)
