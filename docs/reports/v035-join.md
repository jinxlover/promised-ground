# v0.3.5 join (The Siege)

Joiner's report. Order from contract.md section 1: shipai, siege, bugs, orders, raid, hand.
Before the first merge: every track had commits (3 to 8 each, review fixes included) and every worktree was clean.
No tests written or run; the game was not run. Version not bumped, nothing deployed or pushed, worktrees left in place.

| Track | Merge commit | Conflicts | Release build |
|---|---|---|---|
| shipai | Join track/v035-shipai | none | 0 errors, 22 old warnings |
| siege | Join track/v035-siege | none | 0 errors, 22 old warnings |
| bugs | Join track/v035-bugs | none (V035Data.cs, war.json, settings.json merged by git) | 0 errors, 22 old warnings |
| orders | Join track/v035-orders | none | 0 errors, 22 old warnings |
| raid | c89d63ce | war.json, check_assets.py (both kept, below) | 0 errors, 22 old warnings |
| hand | Join track/v035-hand | none (WarBar.cs merged by git beside siege's PlateHand) | 0 errors, 22 old warnings |

**Conflicts and how they were settled**
- `data/battle/war.json`: bugs' `carcass` line (with its review number `lies` 1200) and raid's `raid` line (with its nine added numbers). Both kept whole. war.json and settings.json parse.
- `tools/blender/check_assets.py`: siege's plated crib block and raid's cradle block. Both kept.

**After the last join**
- Icon sheet remade (`make_icons.py`: 283 on the sheet); `--check` passes (218 names). New on it: `call.plug`, `order.recrew`, `order.take_alive`, the Plated wall's and the cradle's cards.
- `check_assets.py` flagged the cradle (ours) for using bug layers (its young's paste and sap). That is the design (our crate holding their young), so the check now lets `cradle` hold bug layers (`OURS_HOLDING_BUGS`). The other 64 failures in that tool are older and name nothing new in v0.3.5.
- Scanned every added C# line for code swallowed by a mid-line `//`: none found.
- `server/src` unchanged by any track (the contract's protocol 6 stands). No View.cs/SideView.cs change; bugs added `WreckView.Half` at the end of WarView.cs's record (line in bugs' report and ONLINE.md 13).
- Seat keys checked: no two constants share a value (KeyWallTower 10961, KeyPlateWall 10990).
- Every new file the game opens is tracked and present (release_needs.d: siege, orders, raid).

**Seams for the lead**
- shipai's `PlatingOver` and siege's `PlatePrice` give the same sum by two routes; either may be dropped later.
- A Plug-blown hole's own fallen-in crater is marked as the bugs' (`BlownIn`), so Masons don't heal it; the Plug's blast crater is healed.
- Crash check wants (from the track reports): computer player's walls, towers and plating; a building burning and beaten out; carcass blocks and healing Masons; Fire here (with a Shift-queued order and on a band); Crew it again panel; Plug call; Take alive through to the study; both maps as humans and as bugs; build pages at Age 1. Old v0.3.4 saves must not crash (CrateLift gained a field).
- `tools/release_needs.d/v035-*.txt` are still to be folded into `tools/release_needs.txt` by the lead.
