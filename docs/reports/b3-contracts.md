# Build 3: contracts step (b3-contracts)

Branch `build3`, worktree `E:/Dirtside-data/wt/build3`, cut from main-dirtside 26d14ea.
The job: every shared ("joint") change the later tracks need, written once with default bodies (EXEC.md section 3).

## Done
- A. Nitre renamed Coal (code, data keys, shown names, tools, planet ore, SUPPLY.md line). Own commit.
- B to I, all joints below, with default bodies: the game builds and plays as before except the rename, trench iron 0,
  the bigger bunker box (5 x 3.5 m), the Hive thinking every second (hive.json think 10 -> 1, as EXEC says) and the new
  buildings/makes/researches that can be built or bought but do nothing yet (hospital, fitting hall, Plough, kits).
- Whole solution builds (renderer, tool, both test projects). SaveTests and ChangeTests pass (10 of 10).
- The settings check was broken on purpose once (oreLook.rim line removed: it failed naming it), then put back.

## Not done
- Nothing from section 3. Stubs do nothing on purpose; their tracks fill them.

## Joint additions (every joint file changed)
- `Orders.cs`: OrderKind Join, Part (routed in Give before the war branch, to an empty GiveBand); Move/Attack What 2, Auto, Rally, Make docs; GroupKind.Plough; GroupInfo Squads, Level, ToNext, Kits, Aide, Asleep; CoverLevel; PostGuess.Level; EnterGuess; ICommanded CopyGoing, CanEnter, CopyBand (default bodies).
- `View.cs` (report line): HappeningKind.Gas; BodyView Within, Where, By, Level, Asleep, Slot, Role; PlaceView.Inside. Filled in BattleSim.cs and BattleSim.War.View.cs.
- `WarView.cs`: Purpose Hospital, Fitting; Made Plough, Kit; BuildingInfo.Room; BuildingNow RallyOn, Teams, Gain, Inside, Room; StockNow Ready, Most (0); WarNow AideMode, AideState, AideWhy; AideLineNow, KitInfo; IWar CopyAideLines, CopyKits (=> 0); new Bunker text.
- `PlayPart.cs`: IUi.Hint(at, size, text) default method.
- `Battle/State.cs`: Body Gassed, Xp, Asleep, Marked, Within/Port/By ([Starts(-1)]), Where, Level, Kit; Squad Band, Enter, CoverSeen, IdleSince, Aide; Snap/Near Inside; Cloud.Kind; Role Taper, Flamer, Shortgun, Marksman; FxKind.Flame; Trade.Plough.
- `War/BattleSim.War.cs`: Structure RallyOn, Held, Teams, Machine, GainNow, Men; WarState.CoverVersion; RaiseHand takes the body kind. `Rides.cs`: Ride Plough, Holds ([Starts(-1)]). `HiveState.cs`: Known = 1, MeleeLost, MeleeWon, HumansHome; enum Lesson.
- `BattleSim.cs`: TaperKind = 10, BugSmoke = 7, BugGas = 8.
- Stubs: `BattleSim.Score.cs`, `BattleSim.Bands.cs`, `War/BattleSim.War.Garrison.cs`, `War/BattleSim.War.Medics.cs`, `War/BattleSim.War.Plough.cs`, hooked where EXEC says.
- Data: weapons, bodies, tactics, hive, war, planet (oreLook), settings.json lines for every number; new `data/interface.json` and `src/Dirtside/Play/InterfaceData.cs`.

## Joint changes that differ from EXEC.md
- Body kind numbers: 8 truck, 9 worker, so TaperKind = 10 (bug_taper appended), plough = 11. Munition 6 is SmokeShell, so BugSmoke = 7, BugGas = 8 (as A guessed).
- Bands: Join/Part go to an empty `GiveBand` in a new file `Battle/BattleSim.Bands.cs` (owner: the bands track), so nobody edits BattleSim.Orders.cs for it.
- `Role >= Hand` tests (Men.cs, Quiet.cs) became `Role is Hand or Driver`, since kit roles now come after Driver.
- Bunker ports sit in settings.json's "unused" list (negative numbers can't take the default slider, and nothing reads them yet). The bunkers track moves them when it reads them.
- planet.json oreLook: read as `PlanetData.OreLook` (nullable), use `PlanetData.Look` for the defaults.
- war.buildings.*.room is "acts": "new" (it sizes Structure.Men).

## Doc lines
- SAVING.md: Build 2 saves are refused (Nitre renamed Coal); fine until 1.0. (Put in.)
- SUPPLY.md: "Coal (was Nitre) is the powder for ammunition (owner, 5 Dec 2026)." (Put in.)

## Owner's play list
- Nothing new to play yet. Ammunition powder now reads Coal; trenches cost no iron; bunkers are a bigger box.

## Questions for the owner
- None.
