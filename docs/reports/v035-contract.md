# v0.3.5 contract (wave 0): "The Siege"

The shared ground for the six v0.3.5 tracks (shipai, siege, bugs, orders, raid, hand), built on `main-dirtside` (v0.3.4, `b9958f73`). The full contract, with names, signatures,
owners, hooks, keys, icons and the join order, is `E:/Dirtside-data/v035-prep/contract.md`; it wins over a plan.

**What it is:** every shared enum value, view field, state field, data record, hook, data row and block, settings line, bug word and wire change the plans need, put in once, so the
tracks build side by side without editing the same lines. Nothing is filled: every hook is an empty partial method, `HumanAfford` is the store alone, `IsCarcass` is false, the new
building rows have `canBuild: false` and the Plug row `canCall: false`. The game plays as v0.3.4.

**Build:** Release, 0 errors, 22 warnings (all old, none in a contract line); `server`: `npx tsc --noEmit` clean. No tests, the game not run (the owner's rule). A static data check: every
number in war.json and hive.json has a settings line and sits inside its range.

**Online:** protocol 5 to 6 (`Wire.Protocol`, `server/src/common.ts PROTOCOL`), written in `docs/ONLINE.md` section 13 first. New orders FireAt, Recrew, TakeAlive (the host's filter has
their lines). The lobby must be redeployed with PROTOCOL 6 at release. Nobody raises it again.

**View border changes (the rule's report lines):**
- `src/Dirtside.Sim/Orders.cs`: `OrderKind` + FireAt, Recrew, TakeAlive; `GroupInfo` + FireX, FireZ (NaN: none).
- `src/Dirtside.Sim/WarView.cs`: `Purpose.Cradle`, `CallKind.Plug`, `WreckKind.Carcass`; `BuildingNow` + Alight, Burnt, Study; `PieceView.Plated`.
- `src/Dirtside.Sim/View.cs`: `RoundKind.Plug`; `PlaceView.Charred`. `SideView.cs`: unchanged.
- Filled by the contract: BuildingNow Alight/Burnt/Study and PlaceView.Charred (`War/BattleSim.War.View.cs`), GroupInfo FireX/FireZ (through the hook `FireHereAt`).

**Choices made (nobody asked the owner; reasons in contract.md section 9):** Stone second in the computer's mine list is shipai's line (it changes play); the Plug row is in data but
held off the bar by a row flag `canCall` (as canBuild) until orders flips it; Fire here goes to orders through hooks at GiveSquad's first line (so it never moves Engineers off their site);
a third panel hook `StudyLine` keeps raid out of WarPanels.cs; the plan's settings lines went into new group lines, one owner each; who lines added for the new rows and for ten v0.3.4 rows
that had none (a BattleNumbers fault).

**Commits:** `0c6da1b6` (rules and online), `722a9c90` (data and docs), and this report's commit. **Every track branches from this report's commit, the tip of `main-dirtside` after the
contract.**

**For the joiner:** join order shipai, siege, bugs, orders, raid, hand; build after each. `make_icons.py --check` fails until siege, orders and raid have drawn their icons and cards; remake
the sheet once after the last join. Then the lead's one crash check (contract.md section 10).
