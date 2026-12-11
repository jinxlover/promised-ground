# v0.3.4 contract (wave 0): "The base building"

The shared ground for the seven v0.3.4 tracks (stores, garrison, walls, hive, sky, thatch, hand), built on `main-dirtside` (v0.3.3, `445cf3c7`). The full contract, with names,
signatures, owners, hooks, keys, icons and the join order, is `E:/Dirtside-data/v034-prep/contract.md`; it wins over a plan.

**What it is:** every shared enum value, data record, state field, view field, hook, data row and block, settings line, bug word and wire field the plans need, put in once, so the tracks
build side by side without editing the same lines. Nothing is filled: every hook is an empty partial method, every helper answers what v0.3.3 answered, every new row has `canBuild: false`.
Three things show before any track joins: the four new research rows are on the tree (they do nothing yet), the ship's computer player learns three of them, and the Hive may learn
"Wide baskets" (nothing reads it yet).

**Build:** Release, 0 errors, no new warnings; `server`: `npx tsc --noEmit` clean. No tests, the game not run (the owner's rule). A static check of the data: every number has its settings line.

**Online:** protocol 4 to 5 (`Wire.Protocol`, `server/src/common.ts PROTOCOL`), written in `docs/ONLINE.md` section 12 first. New panels Mounts and SkyRings. The lobby must be redeployed
with PROTOCOL 5 at release. Nobody raises it again.

**View border changes (the rule's report lines):**
- `src/Dirtside.Sim/WarView.cs`: `Good.Stone`; `Purpose` + Wall, Gate, GunNest, SkyGun, Muster, Magazine, Ridge, Feeler, Cistern; `IsLine` + Wall, Ridge; `IsSolidLine`; `Cost.Stone`;
  `BuildingInfo` + Eye, Page, Slot, SkyReach, Fire, FireLeast, Arc, OnWall, Digs, Fixed; `MakeInfo.Where`; `BuildingNow.Housing`; `BuildGuess` + Place, Key, Share, Snapped, SnapX,
  SnapZ, SnapYaw; `WreckKind` + Thatch, Ruin; `MountView`, `IWar.CopyMounts`.
- `src/Dirtside.Sim/View.cs`: `RoundKind.Sky`; `PlaceView.Open`.
- `src/Dirtside.Sim/SideView.cs`: `BugNow.TakeBack`; `PlaceNow` + Gardens, GardensMost, Warrens, WarrenRoom, Feeler, Cistern; `SkyRingNow`, `IBugWar.CopySkyRings`.
- `src/Dirtside.Sim/Orders.cs`: `SteerNow.Fuze`, `Mode` 3 (doc). New public `src/Dirtside.Sim/WallMath.cs` (walls fills, the hand's ghost reads).

**Changes to the plans** (23, each with its reason, in contract.md section 9). The biggest: no `Purpose.Quarry` (a mine row that digs stone), no `OrderKind.Sleep` (Labour Dir 4),
one `MountView` list for sky and garrison, the thatch plan's sky mount signature, the computer player's Sky guns are thatch's, `gardensMost` is hive's, the Magazine shows no ring.

**Commits:** `d506baae` (rules), `2f8588aa` (window and online), `fcf0c89e` (data and docs), `62a05df8` (StepHive034), `e8c9883a` (Patch.Eaten), and this report's commit (the BugPanels
hook). **Every track branches from this report's commit, the tip of `main-dirtside` after the contract.**

**For the joiner:** join order stores, garrison, walls, hive, sky, thatch, hand; build after each. `make_icons.py --check` fails until every track has drawn its icons; remake the sheet
once after the last join. Then the lead's one crash check (contract.md section 10).
