# v0.1.1 owed-window

Branch `track/v011-owed-window`, worktree `E:/Dirtside-data/wt/v011-owed-window`, from `v011` at ddb5d13. Done. Nothing merged, pushed or published.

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
- `docs/CONTRACTS.md`: the truck row of the command panel table, the `order.work` button, the two members.
- Docs: `CONTROLS.md` 1e, `PATCH_NOTES_v0.1.1.md` (Commanding; the two known gaps gone), `V011_TRY.md` (still owed), `BUILD011_TRY.md` (the two questions now say what was built).

## Checks (each with `python tools/run.py --max 3`)
- `dotnet build Dirtside.sln -c Release`: 0 errors; no warning in any file this track touched (the 49 listed are all in files it didn't).
- **New `Dirtside.Tests.V011OwedWindowTests`** (2, 3 s): a cargo truck clicked gets the Truck panel (Move, Stop, Back to work); M then a click sends it and it waits (within 12 m of the spot after 20 s); a right click sends it; Stop keeps it waiting; End frees it; T drives it, Esc lets go; a man clicked lets the truck go. One man: Move, then Shift+Move: one waits; it goes to him when he is there and he reaches the second spot, still in his squad; queued again, then Stop: the queue is gone.
- **Broken once each:** the waiting truck left in the free list (`Haul.cs`): failed "the truck is 70 m from where it was sent"; Shift ignored for one man (`CommandsQueue.cs`): failed "Expected 1, Actual 0". Both put back, both pass.
- **Passed:** `V011CrashTests`, `B5PanelTests`, `KeyMapTests`, `V011KeysTests`, `V011CardTests` (every panel button has its icon), `V011TextTests` (window); `V011CrashTests`, `SaveTests` (rules).
- **Not mine, failing on the base `ddb5d13` too** (checked in a throwaway copy, removed): `B5ContractsTests.Players_read_inserter_and_supply_depot` ("arm" in `HOW TO PLAY.md` line 40, "at arm's length") and `CommandTests.What_the_pointer_says_is_what_the_right_click_orders` (the deed after a right-click move reads "order face").

## For the lead
- `View.cs` untouched. Rules files touched: `War/BattleSim.War.TruckOrders.cs` (new), one line in `Battle/BattleSim.Orders.cs` `Give`, two conditions in `War/BattleSim.War.Haul.cs` (`Hand`, `PlanTrucks`). Haul.cs is the supply track's file: merge by hand if it moved.
- Question for the owner (in `BUILD011_TRY.md`): Move / Stop / Back to work for trucks, no Unload. Fine?

## Review (6 Dec 2026)
- **Fixed: Shift-queue for one man ran on window time.** While paused (or at slow speed) a man who stood still for 2.5 s of real time got the next order, so Shift-orders given during a pause all went one after another and he took only the last. `CommandsQueue.cs` now times "still" and "since" in the war's own seconds (`ISimView.Tick`).
- **Fixed: the idle-squad / idle-Engineers keys (comma, full stop) kept cargo trucks in hand.** The squad was taken but the panel stayed the truck's and orders went to the trucks. `CommandsOrders.cs` `Idle` now lets go of everything in hand first (`ClearAll`, which also lets go of workers and loose men).
- Checks: `V011OwedWindowTests` gained one line each (6 s paused, the queue still waits; the idle key with a truck in hand gives the Squad panel and no trucks). Both failed on the code before the fix, both pass after. `View.cs` still untouched.
- Looked at and fine: truck orders in `Give` (only Move/Stop/Hold/Auto with Group -1 are taken), a load returned to its store before `Drop` (not counted lost), free-truck list, no per-tick allocation in the rules, panel text short.
- Left as is (not defects): held trucks still drive to a repair depot when badly hurt; trucks held when the war is saved are back at work after loading (not saved, as the man's queue).
