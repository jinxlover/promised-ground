# b5-contracts (C0): Build 5 / v0.1 contracts

Branch `build5`, worktree `E:/Dirtside-data/wt/build5`, cut from `main-dirtside` 2832bea. Brief: EXEC5.md section 6.
This run was cut off once after step 4 (step 5 was in the tree, uncommitted); the second run picked it up from there.

## Status
- [x] 1 Removals and words (85e9ac6)
- [x] 2 Version 0.1.0 (d6a1bff)
- [x] 3 Joint files (a67fb66)
- [x] 4 State fields (727c9b8)
- [x] 5 Stubs and hooks (abcca81)
- [x] 6 FrameRenderer hooks (49ddc88)
- [x] 7 Paint table (4a119df)
- [x] 8 Keys (095281c)
- [x] 9 Data and settings (0ce908b)
- [x] 10 Docs (2e93a84)
- [x] 11 Checks (this commit)

## Joint-file lines
- `View.cs`: `BodyPose` (Stand, Crouch, Prone), `BodyView.Pose`, `BodyView.Broken`, `PlaceView.RuinAge`, `PlaceView.Waiting` and `Short`. Defaults: Stand, false, 0, false.
- `WarView.cs`: `Good.Rockets` at the end, `Cost.Rockets` (last, default 0), `Purpose.RepairDepot`, `Made.Sower` (was the gun truck's make), `Made.Refill` gone, `HeaveView`, `WreckView`/`WreckKind`, `BuildGuess.Blocker`/`Outside`, `AideLinePart`, `BuildingNow` Flooded/LastSeen/Dug/Waiting/Doomed; `IWar` `CopyHeaves`, `CopyWrecks`, `InInfluence` (true), `EdgeDepth` (1e6), `InfluenceEdge` (1e5), `InfluenceVersion` (0).
- `Orders.cs`: `OrderKind` Detach, Repair, Deconstruct, FireMission appended (Mend kept); `Order.Force`; `SteerKeys.Slide` and `Legs`; `SteerNow` rocket fields; `ManInfo`, `CopyMan`, `CopyMade`, `DetachWhy`.
- `PlayPart.cs`: nothing new (only `c.Direct` reads elsewhere).

## Removals
- Fill a squad: make row, `Made.Refill`, `Refill()`, `RaiseInto`, slider, panel and bar buttons, tutorial line, refill tests (B3KitTests, WarBuildTests), docs lines.
- Yard box: `Purpose.YardBox`, war.json row, works.json key, research words. Supply depot keeps `goodsRoom` 200 for factory goods apart from ammunition.
- Words: arm(s) to inserter(s), "Take up belts and arms" to Deconstruct, Depot to Supply depot, "First: ..." to "Needs research: ...", the commander's ring to base line in player text.
- First person hides side panels, build bar, map and orders panel; T brings them back.

## State (saved or marked)
Body.Heavy, Pose, PoseAt; Squad.Forced, AnchorX/Z; Structure Doomed, Edge, Waiting, Short, RuinAt, Claims[64], Dug mask, bug building's seen copy; Ride Legs, RocketsLeft, Rippling, AimYaw/AimPitch (NaN), ArmPhase; AideRole.Garrison; WarState.Wrecks with working AddWreck/ClearWreck/WreckNear/CopyWrecks (`War/BattleSim.War.Wrecks.cs`; belt wrecks' own is now ClearBeltWreck). The wound roll is real: light (medics.light 0.4) or heavy.

## Stubs (which track fills them)
- `War/BattleSim.War.Crews.cs` (builders W2): `CrewOf`, `TakeIdleWorkers` (true), `GiveBackWorkers`. Called by the make line (squad, Engineers, Plough, Sower) and the gun works' Sower.
- `War/BattleSim.War.Cover.cs` (builders W2): `IsDug` (today's dug test), `IsFlooded`. `Battle/Footing.cs` (liquid-sim W2): `Flooded` (false).
- `War/BattleSim.War.DigIn.cs` (builders W2): `StepDigIn` once a second.
- `Battle/BattleSim.Pose.cs` (men W2): `PoseAim`, `PoseHide` (1), used in Shot spread, Round, spray and splinters.
- `War/BattleSim.War.Influence.cs` (place-rules W3): `InInfluence`, `EdgeDepth`, `InfluenceEdge`, `InfluenceVersion`, `NeedsInfluence`, `OutsideWords`. CanBuild order: lock, poles, influence, grid and ground; lines skip it.
- `War/BattleSim.War.Deconstruct.cs` (place-rules W3): `MarkDeconstruct` no-op; OrderKind.Deconstruct routed to it.
- `War/BattleSim.War.RepairDepot.cs` (supply W2): `StepRepairDepots` once a second, `TakeRockets` (0).
- `Battle/BattleSim.Detach.cs` (select W1): `Detach` refuses "Not built yet"; Detach orders routed first in `Give`.
- `Play/CommandsIntent.cs` (place-rules W3): `IntentCursor` (Hammer, Wrench, Enter, Attack, Clear) and `CursorNow`.

## Renderer hooks (step 6, `Render/FrameRenderer.cs`)
- `BeforeGround`: compute after SSAO, before the ground is drawn (liquid-look W3). Not `IParticleEffect.RecordCompute`.
- `Held` (`IHeldPass`): drawn inside the scene after every opaque pass, its own lens and near plane (fp W1).
- `Overlay`: after TAA and the grade, into Output, before the window's UI (ghosts, influence line).
- `Look` (planet.json "look"): the frame block gains LookSun, LookSky, LookFog, LookAmbient, LookWater, LookGrade, LookBlood, LookJuice (`FrameConstants` and `lighting.glsl`), filled every frame. Sun, open air and the game's grade (Play/Picture.cs) now come from the look; its values are today's, so nothing changes on screen. No shader reads the new vec4s yet (look-wire W4).
- Paint (step 7): `PaintSchemes.MostKinds` 32, `CROWD_SCHEMES` 128, `PaintSchemes.CheckKinds` refuses 33 by name. Vehicle zones: tarp coat, Sower band, Plough boom panel, stick and roof accent (`CrowdPaint.cs` constants, schemes.json note).

## New data keys (step 9; each has a settings.json line unless noted)
- war.json: `liquid` (as U 6 corrected: no drink keys; wadeBlood 0.6, wadeJuice 0.8, vehicleWade 0.5, fireDries 3, plumeSeconds, plumeLong), `influence` and each building row's `influence` (ship 200, supply depot 70, works 60, ... ; repair_depot 50), `rocketTruck`, `repairDepot`, `wrecks`, `ruins.fade` 120, `crews` (4, 2, 3), `detach.mostMen` 64, `digIn`, `deconstruct`, `vehicleLooks`; additions to `builders`, `plough` (spoil array has no slider), `medics` (light, heal, heavyBleed), `commander` (Y 3 as check-Y corrected).
- war.json rows: building `repair_depot` (14 x 10 x 5, iron 40 copper 10, needs repair_depot), research `rocketry` (after artillery) and `repair_depot` (after steam power), recipe `rockets` (ammo works, iron 2 coal 2 makes 4 in 20 s, needs rocketry); the gun works' `gun_truck` recipe is shown "Sower" and needs rocketry (code name kept).
- tactics.json `poses` (calm 0.4/0.4/0.2, pressed 0/0.5/0.5, gunner prone, launcher crouch, sergeant stand, aim 1/0.8/0.65, hide 1/0.75/0.5), `selfCare`. weapons.json `salvo`; `commands` gains formSnap 10, ringLeast 4, ringMost 150, forceWindow 0.35 (the commands block lives in weapons.json, so these do too). hive.json `tunnel.rise` 0.8, `heaveSize` 6. steer.json `held` (hip and sights arrays have no slider), `rocketTruck.scopeFov`. bodies.json `litres` and `juice` on men and bugs (vehicles none). planet.json `look` (colours are arrays, no slider).
- data/interface.json (not in settings: picture only): `profile`, `ghost`, `influence`, `research`, `signs.joinBelow` 2; classes in `Play/InterfaceData.cs`.
- data/audio.json: sowerRipple, sowerHowl, sowerFar, ploughWork, ploughBite, ploughDump, heaveRumble, bugGrow at -80 dB (silent until the new sounds are approved); pump and belt at -80 dB (owner: no pump or belt sounds).

## Keys (step 8)
CONTROLS.md 1d and the mouse table: Ctrl+number on loose men (new squad), Ctrl+click and Shift+Ctrl+click (job on screen), double left-click follows, double right-click forces, R / Shift+R, U Deconstruct, slide, the Sower's Space and held left. Wired now: U, R / Shift+R (step 1), slide (`SteerKeys.Slide` on C while sprinting) and the Sower's Space (`SteerKeys.Legs`) from `Play/DirectPart.cs`. Left to select W1: the hands for Ctrl+number on men (sending Detach), Ctrl+click and the two double clicks.

## Docs (step 10)
GAME_BIBLE 8.14 (15 register rows; Arm renamed Inserter, Yard box marked removed); ART.md lines 48, 59-60, 66, 90-94 to the owner's planet answers; PLAN.md section 1 Build 5 / v0.1 line; `tools/blender/check_assets.py`: sower and plough families on the truck's budget, `check_ruins` for `<name>_ruin.place`. CLAUDE.md left alone (PLAN says nothing new about 3-minute runs).

## Checks (and how each was broken)
All run once at the end with `tools/run.py --max 3`, all pass. Each broken once on purpose (all at the same time), seen failing, then put back and seen passing:
- Whole solution builds; no new warnings (the one warning in a changed file, PlayApp.cs:394, is Build 4's).
- `SaveTests.EverythingIsSavedOrMarked`: broken by an `Action` field on Body: failed naming it.
- `ChangeTests.EveryNumberIsDescribed...` (every number has a settings line): broken by deleting the crews.sower line: failed.
- `SettingsTests`, `B4CrashTests` (both projects), `SavesTests`: pass (not broken again; Build 4's own checks).
- `KeyMapTests` and `B5ContractsTests.Build_5_keys_do_not_clash`: broken by putting Deconstruct on B: failed.
- `B5ContractsTests.Players_read_inserter_and_supply_depot` (word test): broken by showing "Depot": failed.
- `B5ContractsTests.The_version_is_0_1_0_shown_v0_1`: broken by 0.2.0 in Directory.Build.props: failed.
- `B5ContractsTests.Thirty_two_painted_kinds...`: broken by CROWD_SCHEMES 64: failed.
- `B5ContractsTests.Every_shader_compiles_with_the_look_block` (every shader compiles, the look's defaults are today's sun and air): broken by a missing semicolon in lighting.glsl: failed. Its first run caught a real crash: the game's data lacked the Build 5 blocks the loader asks for; step 9 filled them.
- `check_ruins`: run on a folder with a bad ruin file: reported it.

## Questions for the owner
1. ART.md line 48 (bug ground "greener") also contradicted "fungus replaces green", so it was rewritten with 59-60 (listed lines were 59-61). Fine?
2. The first blood and juice colours (planet.json look: blood 0.30, 0.02, 0.015; juice 0.22, 0.05, 0.30) are guesses for the liquid tracks; the look sheet will set them.
3. The Sower keeps the gun truck's code name (`gun_truck`) in the data; players read "Sower" everywhere the recipe shows. The settings line "Gun truck gunner's height" is left for the Sower track to rename.
