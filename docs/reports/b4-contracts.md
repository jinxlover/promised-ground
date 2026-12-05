# b4-contracts (C0): report

Branch `build4`, worktree `E:/Dirtside-data/wt/build4`, cut from main-dirtside 837b772. Working alone before wave 1.
Goal: the game builds and plays as Build 3 minus the removed switches; every later track works in its own files.

## Status
- [x] 1 item 14 removals (own commit)
- [x] 2 gore level option, MusicVolume
- [x] 3 joint files
- [x] 4 hot rules types, saved/marked
- [x] 5 hooks and stubs
- [x] 6 body parts, Lost/Stowed
- [x] 7 keys
- [x] 8 data and settings
- [x] 9 docs
- [x] 10 checks

## Removed (item 14)
`hints.on` (interface.json, HintsData; tips always on, badges keep option.hints); `CoveredOn` / DIRTSIDE_CROWD_ALL_CASCADES; `LiveVolumes.Force` /
DIRTSIDE_FX_DIVISOR; `--optimisations` with `FrameRenderer.ShadowCache`, `ShadowPass.CacheEnabled`, `TerrainPass.Culling` (ShadowCacheTests kept);
`--weapons` (split only); `--animated` (animated only); `--velocity off` (debug kept); `DIRTSIDE_GORE` (now the menu option); the TACTICS.md
switch rule. CLAUDE.md gained the no-switch line.

## Joint-file changes (one line each)
- View.cs: `Act.Dig`; `BodyView.AimPitch` (filled from Body.AimPitch); `HappeningKind.Thrown, Thump, Heave, Cannon`; doc lines: Blast `Other` = struck body, Shot W = 2 = rocket (RocketPath).
- Orders.cs: `OrderKind.Research` (What = make, X 0 add / 1 front / -1 remove); `Order.Dir` (0-3, last positional, default 0); `Steer`, `SteerKeys`, `SteerNow`; `ICommanded.Steer` (no-op), `Steering()` (Nobody).
- WarView.cs: `Good.IronOre` (end; WarState.Goods 9 -> 10); `Cost.IronOre` (last, default 0); `Made.HowitzerTank, BattleTank`; Purpose `Fence, PowerPole, Pipe, Pump, Boiler, SteamEngine, HandFurnace, ElectricMine, ElectricFurnace, YardBox, BugHole`; `Purposes.IsLine/IsDug`; views `YardView, YardThing, LaneStrip, Rider, PowerPoleView, PowerLink, PowerView, SteamPiece, TremorView, FenceView` with IWar `CopyYards/YardThings/Lanes/Riders/Poles/PowerLinks/Grids/Steam/Tremors/Fence/Research` (all return 0); `MakeInfo.Needs` (list) and `Icon`.
- PlayPart.cs: `DirectView` enum (None, First, Shoulder, Aim), `PlayContext.Direct` and `DirectBody` (-1).

## Other shared changes
- "Bank or Trench" replaced: drawing and line tools use `IsLine` (WarYard, WarBar x5, WarLabels, WarMap x2, WarMarks); `Lined` = IsLine (line price); squads, Ploughs and the AI commander dig only `IsDug` (Build.cs, Aide.cs x3); Cover.cs uses IsDug.
- State.cs: `FxKind.Rocket`; `Body.VY, Air, AimPitch`. Rides: `GunTank, BattleTank`. HiveState: `Lesson.Beneath`, `Tunnels[24]` + way arrays, `Sectors` (32). Commander: `AideRole.Bunker`.
- WarState: `Yards` (YardBook, 8), `Power` (PowerNet: 2000 poles, 8000 links, 512 grids, 512 steam pieces), `Fence` (1024 bands). War/Build4State.cs. Marks: `HiveMind.Owed` grows.
- Earth: `_low` floor map ([Made] from the seed), `BeforeSave()` stub, called first in WarSave.Take.
- Blast (Fight.cs): damage and kills -> `CraterAt` -> `ThrowNear` -> `BreakWorks` -> `BlastWalls`; the crater code moved unchanged into CraterAt. Blast happening Other = struck body Id.
- Makes' `needs` are lists in war.json (all must be known); buildings and kits keep one name.
- Soldiers' body.json: parts rifle, arm_l, arm_r, leg_l, leg_r, head (make_clips.py writes them too); worker.body.json placeholder (stowed rifle; unread until worker.glb exists). Crowd: `Stowed` beside `Lost`; human hurt tint and torn shreds unchanged from Build 3.
- Gore: PlaySettings `Gore` (0..2, Full) in the Graphics page, `MusicVolume` 0.6; torn bodies hidden only when gore is on.

## Stubs and who fills them
| Stub | File | Track |
|---|---|---|
| CraterAt (today's crater) | Battle/BattleSim.Crater.cs | ground |
| ThrowNear | Battle/BattleSim.Thrown.cs | blast-rules |
| BreakWorks | War/BattleSim.War.BreakWorks.cs | belt-bugs |
| Steer, Steering, FireAlong, ShotAlong, FlameAlong, GrenadeAlong | Battle/BattleSim.Steer.cs | steer-rules (TakeBack(group) exists in Aide.cs) |
| RocketAlong | same | blast-rules |
| CannonAlong | same | steer-rules (howitzer tank), ox |
| PowerShare, PowerShareAt (1), StepPower (half second) | War/BattleSim.War.Power.cs | power |
| StepYards (each tick) | War/BattleSim.War.Yards.cs | yards |
| ResearchOrder (adds to the ship's queue) | War/BattleSim.War.Research.cs | research |
| BandBlocks (false) | War/BattleSim.War.Fence.cs | fence (tunnels call it) |
| PowerDraw, BeltDraw, FenceDraw, HoleDraw | src/Dirtside/Places | power, yards-look, fence, tunnels |
| Earth._low, BeforeSave | Earth/Earth.cs | ground |
| howitzer_tank, battle_tank box stand-ins | Crowd/CrowdKind.cs | steer-rules, ox |
| Stowed rifle while digging / tube | Crowd/CrowdPart.cs | workers-dig, rocket-look |
| VehicleWhyNot (howitzer tank and Ox recipes wait with a reason) | War/BattleSim.War.Tanks.cs | steer-rules, ox |
| HiveMind.BreachLost (need of lesson "beneath") | War/HiveState.cs | tunnels |
| KeyMap deeds direct (T) and research (I): listed, nothing reads them yet | Play/KeyMap.cs | steer-look, research |

## Keys
Direct control T, Fall back O (was T), research I, hide F10 as a deed (`Bare.Step` takes it). `KeyMap.Reserved(wasd)` lists keys no deed may take; `KeyMap.DirectKeys`
the keys direct control owns. R turns a ghost only while a building is in hand (already so). PlaySmoke presses O. CONTROLS.md rows, precedence line and the gun-aiming line
updated; HOW TO PLAY.md "S / H / O". Code comments and the trench line's text say O.

## New data keys (each with a settings.json line; loading records in War/Build4Data.cs, WarData.cs, BattleData.cs)
- `data/battle/steer.json` `steer`: crouchSpeed, proneSpeed, eye, crouchEye, proneEye, fov, adsFov, scopeFov, mouse, followFrom, adsSpread, hipSpread, predictEase, shoulderRight/Back/Up, farClamp, truck{traverse, scopeFov, steer}.
- `data/battle/works.json` `works`: handFurnace, electricMine, electricFurnace, yardBox, belt, arm (cells, prices, crew, kw, ore, coal, makes, seconds, perMinute, holds, build, speed, perLane, swing), yards{cells, most, cell}, limits{beltTiles, arms}, coalKj, farLod, idleLeave, startIronOre, mateShare. `power`: smallPole/mediumPole/bigPole {wire, supply, iron, copper, build}, poles, offshorePump, pipe, boiler, steamEngine.
- war.json: `gunTank`, `battleTank`, `ground` (CraterAt reads craterFrom, holePerRoot, holeAdd, holeMost now; same values as before), `fence`, `bunker.runnerWait` 5, `commander.bunkerReach` 40; buildings `sonic_fence` (canBuild false until the fence track), `bug_hole`; recipes `gun_tank` (raises howitzer_tank, needs research howitzer_tank) and `ox` (needs tanks); research rows howitzer_tank, tanks, steam_power, power_lines, electric_mining, electric_smelting, automation, logistics, thumpers; every research row has `needs` (a list) and `icon`. Recipes may have `needs`.
- bodies.json `thrown`; weapons.json `launcher.rocket` (boost, coast, sustain, burn, maxSeconds, backCone, backHurt, backDamage, backFear, reloadShown, aiWait, sideStep); the crate of 4 rockets already exists (`supply.rocketsPerCrate`).
- hive.json `tunnel`, `probe`, lesson `beneath` (breachLost 300, settle 240; never met until the tunnels track counts BreachLost).
- `data/audio.json` (not read yet; the audio-engine track): M's table plus groups rocket_launch, rocket_flight, thump, heave, dig, tank_engine, tank_cannon, belt, furnace, boiler, steam_engine, pump, body_thud, and the `music` block (three calm songs, one battle song with trimDb -1, fade 6, calmAfter 30, musicDb -14, menuDb -18, duckDb -3).

## Docs
GAME_BIBLE 8.13: register rows for the howitzer tank, Ox, back-blast, worker, trench shovel, thump post, bug hole, hand furnace, offshore pump, pipe, boiler, steam engine,
small/medium/big pole, electric mine, electric furnace, belt, arm, yard box. PLAN.md section 1: "Build 4 decisions" (no-switch rule, T/O/I, shovel exception).
CLAUDE.md: the no-switch line. TACTICS.md: the switch rule struck.

## Checks (and how each was broken once)
All run through `python tools/run.py --max 20`; the game was never run.
- Whole solution builds (`--no-incremental`), 0 errors.
- `SaveTests.EverythingIsSavedOrMarked`: passes. Broken by an `Action` field in PowerNet: failed. Reverted.
- Settings (`ChangeTests.EveryNumberIsDescribedAndEveryDescriptionMeansANumber`, and `SettingsTests`): pass. Broken by deleting the runnerWait line: failed. Reverted.
- `KeyMapTests` (no clash, both layouts; T/O/I/F10): pass. Broken by putting Fall back back on T: failed. Reverted.
- `CliTests` (removed flags are unknown options; velocity off gone, debug kept): pass. Broken by accepting `--weapons` again: failed. Reverted.
- `B4ContractsTests` (parts list on every soldier, tank stand-ins bake, gore/music kept and clamped) and `SoldierTests`: pass. Broken by a wrong joint name in soldier_gunner.body.json: failed. Reverted.
- `B3CrashTests` (the Build 3 war with everything in it): passes once.

## Please try this in the game (for the owner, after the waves)
- Menu > Graphics: Gore Off / Less / Full; it is remembered after a restart.
- O makes a squad fall back; T no longer does (it becomes direct control in wave 2).
- `--optimisations`, `--weapons`, `--animated`, `--velocity off` are refused as unknown options.

## Questions for the owner
- New research rows (steam power, tanks, sonic fence and the rest) show at the ship from now on, though what they unlock arrives with the later waves. The two tank recipes say "This vehicle comes in a later part of the build" until then. Taken as fine because the waves finish before you get the build.
- The trench line's text and HOW TO PLAY.md said "T" for fall back; changed to O so nothing tells you the wrong key in between.
