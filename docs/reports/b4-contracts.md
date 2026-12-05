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
- [ ] 7 keys
- [ ] 8 data and settings
- [ ] 9 docs
- [ ] 10 checks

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

## New data keys
(step 8, below)

## Checks (and how each was broken once)
(step 10, below)

## Questions for the owner
