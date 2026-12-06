# Join Wave 2 into build5

Joined into `build5` (worktree `E:/Dirtside-data/wt/build5`), on top of d17f693 (Wave 1 join).

| Track | Result |
|---|---|
| `track/b5-builders` (7 commits) | Merged, no conflicts. Stretches, reach, one job order, dig in, crews from workers, IsDug/IsFlooded. |
| `track/b5-liquid-sim` (4 commits) | Merged, no conflicts. Blood and juice flow, flooded works. |
| `track/b5-men` (5 commits) | Merged, no conflicts. Self-care, forced orders, medics and hospitals, fell-back. |
| `track/b5-fog` (6 commits) | **One conflict**, `War/BattleSim.War.View.cs` `Now()`. Kept fog's split (ours as is, theirs as last seen) and put liquid-sim's `Flooded: FloodedWork(s)` in both. A bug building nobody watches now shows no liquid (`Flooded: now && FloodedWork(s)`). |
| `track/b5-supply` (7 commits) | Merged, no conflicts. Rockets, Rocketry, repair depot, research Find, depot room. |

- **Fix the join needed:** builders' `IsDug` asked `Footing.DugIn`, which liquid-sim made "dug and not flooded", so `IsFlooded` (= IsDug and Flooded) could never be true: flooded trenches still counted as cover for posts, dig-in and scores. `IsDug` now asks `Footing.Dug` (the floor, flooded or not); every caller already pairs it with `!IsFlooded` where cover matters. Liquid-sim's report flagged this line.
- **Check:** `B5BuildersTests.DugPiecesInAnyOrderAndTheFloodedQuery` now pours blood into the trench and wants it flooded and still dug. Seen failing with the old line, then B5BuildersTests, B5FogTests and B5LiquidTests pass (16), `--max 3`.
- **Build:** `dotnet build -c Release` on `Dirtside.sln`: 0 errors.
- **View.cs joint line:** `BattleSim.War.View.cs` `Now()` carries both `Flooded` (liquid-sim) and `LastSeen` (fog).
- **Doc lines:** none to apply now. Men's tutorial and docs lines (hospital step, forced order, ring drag, "fell back" alert, CONTROLS and HOW TO PLAY) and fog's heave-sound routing belong to Wave 5. Carry them to the W5 brief.
- **Loose ends for later:** `war.json builders.refillReach` and its settings line are now read by nothing (men took refills to medics and hospitals). This needs removing, or a new use. Builders says that grid things (belts, inserters) need a Deconstruct mark that workers can reach, for place-rules W3. The Plough's own range goes to plough W4.
- **Questions for the owner:** these still stand from the track reports: builders 4, liquid-sim 1, men 3, fog 2, supply 4.
- Art branches (`art/b5-*`) are not joined here.
