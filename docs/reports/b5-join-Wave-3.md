# Join Wave 3 into build5

Joined into `build5` (worktree `E:/Dirtside-data/wt/build5`), on top of 3ac8c36 (Wave 2 join). Art branches (`art/b5-*`) are not joined here.

| Track | Result |
|---|---|
| `track/b5-place-rules` (8 commits) | Merged, no conflicts. Influence, waiting ghosts, smart Deconstruct and Mend, the one Intent cursor. |
| `track/b5-ghosts` (6 commits) | **Conflict in `Play/WarBar.cs`** (two lines). Kept both: place-rules' DeconstructTool marks, and ghosts' waiting icon, drag rows and influence edge. The fields that each track removed (`_turning`, `_takeFrom`) were dropped. |
| `track/b5-liquid-look` (4 commits) | Merged, no conflicts. |
| `track/b5-sower` (7 commits) | **Conflict in `War/BattleSim.War.Build.cs`** (order dispatch). Kept the Sower's `FireMission` and place-rules' `MendOrder`, which covers the old inline Mend and also handles workers and ghosts. |

- **Fixes the join needed:**
  - `BattleSim.War.View.cs` set `PlaceView.Waiting` and `Short` twice, once from each track. Removed the second copy; the result is the same.
  - **Nobody filled `BuildGuess.Blocker`.** Ghosts expected place-rules to fill it, and place-rules did not. Without it, the red outline round whatever blocks a placement never showed. Now every refusal for standing on or too near a building names that building, including the ground's "Something stands there" (`BlockerNear`).
  - `Orders.cs` comment on `Deconstruct`: corrected as place-rules' review asked. It is a comment only.
- **Check:** `B5PlaceRulesTests.ARefusalNamesTheBuildingInTheWay`. It failed once (the ground's refusal gave -1), then passed. All 5 B5PlaceRulesTests pass (`--max 3`).
- **Build:** `dotnet build -c Release` on `Dirtside.sln`, 0 errors, after each join.
- **View.cs joint line:** the Sower appends `BodyView.Rockets` and `BodyView.Legs`. Place-rules and ghosts fill `PlaceView.Waiting` and `Short` in `BattleSim.War.View.cs`, now once.
- **Doc lines:** none to apply now. Carry these to the W5 docs brief: the CONTROLS and HOW TO PLAY rows for drag rows, R and Shift+R, waiting ghosts, Deconstruct, the hammer and wrench cursor, and the Sower (with its name check). The Sower's sounds (`sowerRipple`, `sowerHowl`) go to sound-final W5.
- **Not done here (for the whole-suite run at integration):** place-rules warns that older checks will now fail by design. These are checks that place buildings more than about 200 m out, such as B4BeltBugsTests' yard, or that expect payment at the moment of ordering. Move them inside the influence, or step them until the building is paid. Sower retired WarArmedTests.
- **Loose ends:** belt, inserter and pole ghosts wait for goods, but their views have no waiting flag, so no "!" shows over them. Some comments and the PlaySmoke script still say "gun truck".
- **Questions for the owner:** these still stand from the track reports: place-rules 3, ghosts 2, plus any from liquid-look and sower.
