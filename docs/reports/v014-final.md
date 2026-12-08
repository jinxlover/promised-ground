# v0.1.4 final pass

Branch `v014`, worktree `E:/Dirtside-data/wt/v014`. All tracks joined (storage, orders, trench, hud, firelight). Not published, zipped or uploaded: the lead does that.

## Build
- `Dirtside.sln`, Release: 0 errors, 49 warnings, all older than v0.1.4 (none in v0.1.4 files).
- `assets/volumes/*.wlvol` (15, git-ignored) copied in from the main repo. `tools/release_needs.txt`: 1117 lines, all present except the two the packing makes itself (`assets/volumes/dynamic/dyn_*.wlvol`, `shaders/compiled/*.spv`). v0.1.4 opens no new files by name.

## Crash checks (each run --max 3)
- New `V014CrashTests`, both sides:
  - Rules: one war with the starter kit (whole inside the influence, copper mine), stepped 20 s. A quiet war: Engineers re-centring; goods dropped at the nearest linked depot; a works drawing from the stock; a far depot "Not connected"; a linked depot destroyed, nothing lost, room dropped; a stuck carrier giving up and free; nine squads into a bent trench (posts given and walked); a dragged line on rolling ground; trench depth from the data. Each step checked for NaN.
  - Window: 96 groups with Alt bars, spread with no overlap; trench walls, boards and the dig ghost at the data's depth.
  - Broken on purpose once each: depot room not counted (rules failed); bars not spread (window failed). Restored.
- Pass:
  - SettingsTests, ChangeTests
  - V012CrashTests, V013CrashTests (both sides)
  - V012EconomyTests, V014StorageTests, B4OreFurnaceTests, V011bSupplyTests
  - V014Kit / Trench / Hud / TrenchLook, V011TrenchTests
- Fail, older than v0.1.4, not crashes. Checked on a throwaway copy of v0.1.3 (made and removed by me): the same ones fail there.
  - `V011SteelTests` x4: "Needs homes", and a word list removed in v0.1.2. One more of them failed on v0.1.3 and passes now.
  - `B5SupplyTests` repair depot.
  - `B5ContractsTests`: "Vehicle digging arm" (the inserter it guards against is gone).
- Fixed: three settings-page labels broke the text rules ("depot" alone, "waits for"). Now "supply depot", "repair depot", "stops for".
- New code read for crash risks: FillTrench (scratch growth, stackalloc sizes, empty trench, full trench), the shared stock (slot = list index, bounds), the bars. Nothing found.
- `View.cs` is not changed.

## Notes against the owner's words
| # | Note | State |
|---|---|---|
| 1 | Dragged formations clump | Done: leash of half the gap, any cover; idle bands too |
| 2 | Laser sounds | Not this pass: the lead adds them (placeholder line in the patch notes) |
| 3 | Health bars | Done: Alt only, groups in hand, under rings, no overlap |
| 4 | Stuck haulers | Done: wall spots, stuck watch, give up, shun, free and idle |
| 5 | Starter mine too far | Done: whole inside influence, copper field and mine; kit labourers 20 -> 24 |
| 6 | Card text repeats icons | Done: wire/traps, "/10 m" "/m", sweep incl. research cards |
| 7 | Top bar labourers | Done: free / owned, Idle gone |
| 8 | Men float in trenches | Done: no lift, 1.45 m from data, ghost only uncut, 99%; heap 0.46 -> 0.12 m |
| 9 | Shared storage | Done to the owner's decision; ammunition unchanged as he said |
| 10 | Engineer reach | Done: 180 m, re-centre inside influence |
| 11 | Squads fill trench | Done: whole joined trench, bends, sorted, rest behind |
| + | Fire lights its smoke | Done; never seen on the graphics card |

Nothing partly done and nothing owed. Only the owner's play can confirm how each looks and feels.

## Questions for the owner (from the tracks)
1. A mine outside the network takes goods to the nearest store of any kind, so an unlinked depot fills its own stock. Right?
2. A cut-off depot hands its goods to the ship and starts its own stock empty. Keep what it held instead?
3. Gun works put guns straight into the stock (no carrying). Right?
4. A lone squad still squeezes into a full trench at half places before standing behind (your v0.1.3 #34). Keep for a lone squad?
5. Idle men in a trench sometimes stand (heads over the lip). Should idle men crouch?
6. Heap beside a trench is now 0.12 m so standing men see over it. Higher, with a deeper trench? (settings, War)
7. Should the Hive get a near copper field too?
8. Kit labourers 20 -> 24 to crew the copper mine. Keep?
