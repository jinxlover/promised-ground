# v0.3.2 contract (wave 0)

The shared ground for the seven v0.3.2 tracks (playtest, workers, field, guns, orbit, bugs, ragdoll), so they can build side by side.
The game plays exactly as v0.3.1 until a track fills its part. Full contract: `E:/Dirtside-data/v032-prep/contract.md` (names, owners, hooks, keys, join order).

## Done
- **Orders:** `OrderKind` Labour, Crew, FallFlag, FireHold, FireWalk, Shell, Call, Summon (appended after Chrism, in that order). Online checks for each; the computer player's gate takes Call, FallFlag and FireHold.
- **Picture border:** `Act` Flare, Summon; `BodyJob` Salvaging; `RoundKind` OrbitShell, FlightBomb, Marker, DropCrate, KitCrate (the pods stay Pod..PodResin); `HappeningKind` Marker, Dropped;
  `Purpose` Mines, KitCrate; `Cost` Cartridges, Shells; `BuildingNow` CrewMost, CrewHand, FallBack, Stock, Supply; `VehicleNow` ShellWant, Loaded; `FireNow`, `FireGuess`, `SteerNow` fields;
  CallKind, CallStage, CallInfo, CallNow, CallGuess, KitLeftNow, FlareView; `IWar` CopyCallInfos, CopyCalls, GuessCall, CallWhy, CopyCrateKits, CopyFlares (all default to nothing).
- **Rules' shared state:** Battery Hold/Walk fields, Tube hand fields, Flying.Struck1, Squad StruckAt/HeardX/HeardZ, FxKind.Flare, Choice Flare/Salvage, SteerMode Pit/Nest, Haulage ties,
  Structure CrewOff and kit-crate fields, WarState ResearchPart/ResearchPaid/FallFlag. Munitions 12-17 and errands 8-11 numbered in `Battle/BattleSim.V032.cs`.
- **Hooks** (partial methods, empty until a track fills them): `Battle/BattleSim.V032.cs` for the rules, `Play/CommandsV032.cs`, `Play/WarMapV032.cs`, `Play/WarPanelsV032.cs` for the window.
- **Data:** every new number the plans name, with their first numbers, in `data/battle/*.json`, read into records (`War/V032Data.cs` and the older records marked v0.3.2), each with a
  settings line (22 new groups, track-tagged). `data/interface.json` and `data/bug_names.json` keys. No new data files.
- **Keys:** calls Y (Classic) / Caps Lock (W A S D); aim.field Z, aim.walk C, aim.hold V (shared with the formations on purpose).
- **Online:** protocol 3 on both ends (`Wire.Protocol`, `server/src/common.ts`); panels 34 Calls, 35 CallInfos, 36 CrateKits, 37 Flares; ask 24 GuessCall. `docs/ONLINE.md` updated.
- **Docs:** CONTROLS.md 1h with a heading per track; GAME_BIBLE register sections 8.32-8.38, one per track.

## View.cs / SideView.cs / WarView.cs lines (the rule's report line)
- View.cs: 2 acts, 1 job, 5 round kinds, 2 happenings. SideView.cs: NestNow Doing 8, 9 (comment). WarView.cs: 2 purposes, IsLine takes Mines, Cost +2, BuildingNow +5, VehicleNow +2,
  BugInfo Doing 11, 12 (comment), 7 new records and enums, 6 IWar defaults.

## Commits
b2c46fbe (rules), 579c8d02 (window), 6cd15a87 (online), 72bc7a81 (docs), 5e4731e2 (Labour mask guard, HiveMind 8/9, interface.json in public releases), and this report's commit.
**Every track branches from this report's commit.** Also: the Labour order's mask is never read as a carrier's Id (Crates.cs); tools/publish_itch.py now packs data/interface.json
(the public release lacked it; the play copy always had it).

## Build
`dotnet build Dirtside.sln -c Release`: succeeded, 0 errors, no new warnings. `npx tsc --noEmit` in server: clean. No tests written or run, the game not run.

## Not done here (by design)
Behaviour, building rows (drop_crate, kit_crate, land_mines), items (the flare), models, clips, icons and their atlas: the tracks' own work.
