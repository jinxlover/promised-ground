# v0.3.4 join

All seven v0.3.4 tracks are joined into main-dirtside in the contract's order: stores, garrison, walls, hive, sky, thatch, hand.
I built after each join. No tests were written or run, and the game was not run.

| Track | Commits | Join | Conflicts | Build |
|---|---|---|---|---|
| stores | 9 | 89a83253 | none | 0 errors |
| garrison | 8 | e289caa5 | war.json rows, build_war.py | 0 errors |
| walls | 12 | 294807ff | check_assets.py | 0 errors |
| hive | 8 | 4e965618 | war.json, HiveOpen.cs, War.View.cs | 0 errors |
| sky | 6 | 009b5a35 | war.json, settings.json, WarLook.cs, check_assets.py, build_war.py | 0 errors |
| thatch | 18 | d239d2d7 | war.json, settings.json | 0 errors |
| hand | 5 | 24521dbc | CommandPanel.cs, CommandsIntent.cs | 0 errors |

Final full rebuild (`--no-incremental`): 0 errors and 22 warnings. All 22 warnings were already there (Blueprint.cs, Ui.cs).

## How the conflicts were settled (both sides kept every time)
- **war.json and settings.json:** settled line by line. Every track flipped its own rows to `canBuild: true`, and every one of those flips is kept.
  A data check confirms every value each track changed reached main: war.json 101 values, settings.json 419, plus bodies, drive, armour, works, planet,
  bug_names and interface. Nothing is missing, no two tracks changed the same value, and there are no page/slot clashes on the build list.
- **HiveOpen.cs:** hive's mend checks (`BugMending`, `MendPaid`, `MendBugWork`) kept, together with walls' Ridge front (`AtGrowth`, `GrowSeconds`, `RidgeGrown`).
- **War.View.cs (top-bar stock):** hive's Cistern room and stores' Magazine ammunition are both counted.
- **WarLook.cs letters:** stores' Q and Ma, and sky's S and N.
- **build_war.py:** the stores, garrison and sky blocks all kept. Garrison's `INFO`/`PIECES` are used together with sky's `SKY_INFO`/`SKY_PIECES`/`SKY_WHOLE`.
  `ORDER` lists every new kind.
- **check_assets.py:** the garrison, walls and sky classes all kept.
- **CommandPanel.cs:** hand's Mend on K and stores' "Back to the ship" both kept.
- **CommandsIntent.cs SendsTroops:** hand's Burrow meeting point and garrison's Muster hall and Quarters both kept.

## Seams closed at the join
- **Ridge mending (hive and walls):** the hive's Mason mend now mends a Ridge piece by piece through walls' `MendPieces`, which was the plan's seam
  (`BattleSim.War.Housing.cs` `MendBugWork`). Sap is paid only for the health actually mended.
- **Thatch by hand (thatch and sky):** the Thatch now turns through sky's `SkyTurn` instead of thatch's hand-written copy. The rule is the same, and thatch's report
  asked for this swap.
- **Icon sheet:** remade once (278 on the sheet). `make_icons.py --check` passes.

## For the lead
- **v034-sky has no review-fix commit.** Its review result came back empty. Its code joined as built (6 commits).
- server/src is unchanged by every track (the contract already set PROTOCOL 5), so there was no tsc run.
- Run the one crash check from contract section 10. Every track's report lists its own crash-check items.
- View.cs, WarView.cs and SideView.cs: no changes at the join.
