# v0.1.2 contracts (C0)

Branch `v012`, worktree `E:/Dirtside-data/wt/v012`, cut from `main-dirtside` 9e64e3f. Worked alone, before every wave. Done.

## Done
1. Version 0.1.2.
2. Removals:
   - Belts, inserters, yards, power, steam, the electric mine and furnace, the sonic fence, and their research rows.
   - The advanced furnace burns coal and is crewed by 3 labourers.
   - News (Tell, NewsKind, CopyNews) is gone. The Hive's thoughts are now `Thought(Tick, Words, X, Z)`, for the developer panel only.
   - No alarms. No tutorial.
   - Menu: New Game. New battle and Play this battle are gone.
   - "First" is gone everywhere: Research next, Needs X, Salvo in the air, Own eyes:.
   - The enemy no longer knows where we landed for free. The Tunnel bug carries no riders.
3. Renames: Laser cartridges, Labourers, CX-12 Troop Transport, Ore Mine, Tunnel bug, Stop production, Construction Vehicle steel 15. The deed "work" and One more truck are gone.
4. Enums, members, new records and IWar calls (listed below). `War/DayTime.cs` gives the sun, the hour and the night share from the tick.
5. Hooks (listed below).
6. Caps:
   - `IWar.MostBuildings` = 1200 + 4 x 100 + 768.
   - `PlanetMap.MostFields` = 2048.
   - Squads most 60 (tactics.json).
7. Keys and the command panel.
8. Data blocks, each with settings lines (42 groups, each tagged with its track).
9. Crash checks, all with `run.py --max 3`. Each was broken once on purpose and seen to fail.

## Joint files changed (one line each)
- `src/Dirtside.Sim/View.cs`: Act appended (SetDown, CrateLift, CrateCarry, CrateLower, TeamCarry, Board, Stack, EnterRoom, WindowAim, Ramp, Hand, Drag, Climb, Burrow, Charge); new enum `BodyJob`; BodyView gains Job, JobOf, Move, Killer, Steer, Slip; HappeningKind loses Alarm and Thump, gains Bolt, Breach, Secured, Burrowed.
- `src/Dirtside.Sim/WarView.cs`: Purpose loses the removed kinds, gains Pile, Home, Light, Wire, Traps, Warren; Made gains Labourers, Transport, ClearingSquad; WarNow uses Labourers, LabourersIdle and adds Population, PopulationCap, Carrying (Trucks gone); BuildingNow gains Takes, Pair, Beds, Enough, Secured, RoomsCleared, RoomsAll, Floors, Cut, EggsGone, Flag (First gone); Thought replaces News; new records LiftNow, LightView, PieceView, KitSlot, GroundView, VehicleNow, BugInfo; WreckKind loses Belt, Inserter; IWar gains Night, DayAt, CanEntrench, CopyLifts, CopyLights, CopyPieces, CopyGround, CopyKit, CopyKitOf, CopyVehicles, InspectBug, MostBuildings.
- `src/Dirtside.Sim/Orders.cs`: OrderKind loses First, gains Entrench, Stance, Fetch, Unload, Takes, Turn, Unmark, Reverse, PackUp, SetUp, Tow, Point, Sweep, Give, Share (each is refused silently until its track fills it); GroupInfo gains Carrying, Stance, HoldFire; EnterGuess gains Rooms, Windows; FireGuess gains Mark, Danger; FireNow gains Mark; new MarkShape and LandMark.
- `src/Dirtside.Sim/Battle/State.cs`: Body gains Job, JobOf, Move, Killer, MoveAt, KnockUntil, Room, FloorX, FloorZ, InvAt (0 means none, otherwise the number + 1); Squad gains the formation frame, Stance, PlanSettled, PlanSector, PlanTarget.
- `src/Dirtside.Sim/War/BattleSim.War.cs` (Structure): Pair, Takes, FoxMan, SecuredBy, Enough; First gone.
- `src/Dirtside/Play/KeyMap.cs`:
  - New deeds: entrench E, stance [ ] \, getcrate W, unload D, reverse Delete, pipette Backspace, floor up/down PageUp/PageDown, packup Insert, tow End, inventory N, idle labourers /.
  - Each has its arrows-layout key.
  - The camera deeds (Q, E, `, F3-F8) are in their own list.
  - Entrench and camera right share E on purpose.
  - "work" is gone.
- `src/Dirtside/Play/CommandPanel.cs`: the rifle squad's rows are laid out once for every track; new cells send the new orders; PanelKind.Spotlight.
- Data:
  - Changed: war.json, works.json (rewritten), weapons.json, hive.json, planet.json, bodies.json, tactics.json, settings.json, audio.json, interface.json.
  - New: kills.json, drive.json, stacks.json, items.json, armour.json.

## Members and hooks by owning track
- **night W1**
  - IWar.Night, DayAt, and DayTime.cs.
  - planet.json look.day, moon, stars, plantGlow, bugGlow.
  - `Play/DayDial.cs`: a stub, drawn from the PlayApp top bar.
- **economy W1**
  - Pile and the Home rows (home, bunkhouse, block).
  - Beds, Enough, Population, PopulationCap, Carrying.
  - Made.Labourers, Transport, ClearingSquad.
  - Data: the population and carry blocks.
- **bugs W1**
  - Pair, Burrowed, Climb, Burrow, InspectBug, BugInfo.
  - Small-map dot Kind 2 (a messenger).
  - hive.json tunnel, messenger, opening scouts.
  - bug_mason, bug_biter, bug_guard.
- **entrench W2**
  - The Entrench and Stance orders, CanEntrench, the Squad frame and Stance.
  - Hook `BattleSim.Hooks.Entrench.cs` StancePace, called in Move.cs.
  - The old digIn keys (perFoxhole etc.) are left for it to remove.
- **crates W2**: Fetch, Unload, Takes, LiftNow, CopyLifts, the crate acts, the crate supply keys.
- **lasers W2**: Weapon Bolt, HappeningKind.Bolt, look.bolts.
- **artillery W2**: PackUp, SetUp, Tow, Drag, MarkShape, LandMark, Mark, Danger, PerKm, fire.sure.
- **defences W3**
  - Light, Wire, Traps; spotlight, wire and traps data.
  - Hooks in `BattleSim.Hooks.Defences.cs`: GroundSlow (called in Move.cs) and ResinBurst (called in Fight.cs Splash).
  - Hook `WayMaps.Extra.cs` ExtraCost, called in WayMaps.SoilOf.
  - LightView, CopyLights.
- **drive W3**: Board, Reverse, a transport's Unload, Steer, Slip, drive.json, crews.transport.
- **kills W3**: Move, Killer, MoveAt, KnockUntil, Charge, kills.json.
- **rooms W4**
  - The Warren rows; Stack, EnterRoom, WindowAim, Ramp; Room, FloorX, FloorZ.
  - Breach, Secured, the rooms fields on buildings, EnterGuess Rooms and Windows, AimIn.
  - Hooks in `BattleSim.Hooks.Rooms.cs`: InsideShot (called in Men.cs) and InBuilding (called in WhereIs.cs; every Where==3 test now goes through it).
- **ui-build W4**: Turn, Unmark, the ore field look.
- **rts-ui W4**: the BodyJob labels (interface.json jobs), the camera deeds.
- **armour W4**: VehicleNow, CopyVehicles, armour.json.
- **squads W4**: squads.most.
- **sergeant W5**
  - Hand, Give, Share, Point, Sweep, InvAt.
  - KitSlot, PieceView, GroundView, CopyKit, CopyKitOf, CopyGround, CopyPieces.
  - items.json, the Squad plan fields.
- **humans W5**: the clips for the new acts.
- **Tools**
  - `tools/icons/v012/*.py`, each with icons(k).
  - `tools/blender/cards/v012_*.py`, each with cards(k).
  - `tools/release_needs.d/*.txt`.

## Removed tests
- **Files:** B4BeltBugsTests, B4FenceTests, B4PowerTests, B4YardsTests, B4YardsLookTests, B5TutorialTests, V011TutorialTests, V011bTutorialTests.
- **Methods:**
  - V011SteelTests.SteelIsMadeOnPowerAndNoneWithout
  - B5PlaceRulesTests.ADragStartingOnABeltMarksOnlyBelts
  - B5PanelTests.Every_name_the_tutorial_points_at_still_exists
  - V011bJoinTests.Tutorial_squads_do_not_start_on_hold_fire
  - V011CardTests.The_tutorials_targets_are_still_called
  - V011ContractsTests.The_version_is_0_1_1
- **Changed:**
  - V011KeysTests types 7 (N is Kit now).
  - B4ResearchTests waits for steelmaking's 240 s.
- **New: V012ContractsTests.**
  - Sim side: the war runs, every number has a settings line, no "Rounds", the day clock is finite.
  - Window side: version 0.1.2, no Rounds and no First button, the new deeds have keys with no clash.

## Not done on purpose
- No stand-in icons drawn. V011IconTests.EveryThingHasItsIconOrPicture and `make_icons.py --check` fail until these exist:
  - Building cards: home, bunkhouse, block, pile, spotlight, barbed_wire, tank_traps.
  - Make card: card.make.clearing.
  - Order icons: entrench, stand, crouch, prone, getcrate, unload, reverse, face, packup, setup, tow, point, sweep.
  - Crate icons: crate.takes ammo, shells, rockets.
- New sounds are silent "waiting" groups in audio.json. make_takes.py still names thump and steam_engine (for the sound track).
- Night colours are look keys, not shader slots: the 50 slots are full, and night W1 owns lighting.glsl.
- Wire, traps, warrens and pile can't be built until their tracks land.
- The default smoke now starts a New Game. Its battle-only checks may need the app track.
- Warnings: no new ones from this work. The four left are older: Blueprint.Mine, PlayApp line 390, Ui._world.

## Questions for the owner
1. The top bar now shows Soldiers, Engineers, Labourers and Bugs seen, with no Trucks count. Should the Troop Transports be counted there?
2. E is both Entrench and camera turn right, on purpose. Is that fine, or should Entrench move?
3. The icon check stays red until the new icons and cards are drawn. Draw stand-ins now, or wait for the art?
