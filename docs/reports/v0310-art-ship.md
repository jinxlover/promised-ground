# v0.3.10 art: the ship's own bombing craft, made again

Worktree `E:/Dirtside-data/wt/v0310-art-ship`. Register: GAME_BIBLE 8.35 and 8.58. Work files: `E:/Dirtside-data/v0310-art/ship`; the review sheet is `sheets/ship_craft.jpg` there, with the old one beside the new.
**Nobody has seen it in the game.** The pictures are Blender's, coloured by the game's own paint sums. No game run, no check run.

## What it is
| File | Triangles near / middle / far | Budget (plan 8.4) |
|---|---|---|
| `flight_craft` | 10,786 / 3,491 / 560 | 12k / 4k / 600 |
| `flight_craft_door_l`, `_r` | 236 / 170 / 23 each | 500 / 200 / 30 each |

- **Size: 9.0 m long, 6.0 m across, 3.65 m from belly to tail,** as 8.35 and the old model have it. The rules fly three at a gap of 10 m across and 8 m back, so they clear each other by 4 m.
- **Axes, origin and name as before:** nose along +Z, Y up, origin in the middle of the hull, `flight_craft`.
- **One painted set of its own** (2048, 138 texels a metre; `paint.png` at 1024): black plates, grey coat, white bands, orange. It wears the army's colours like our other aircraft.
- **Not a Sparrow:** no wheels, no wide glass, no straight wing, no twin tail. One slit with a shutter, iron petals over the engine's mouth, three rocket bells, a black plated belly, three lugs the ship holds it by.
- Build: `build_air.py -- build ship` (`tools/blender/air_ship.py`). The old builder is gone from `war/build_orbit.py`.

## Where its bombs leave
**They leave the bay.** The rules let each go at the craft's own place (its origin), and the bomb's nose stands there at that moment, so its middle is 0.475 m behind: between the four hooks, inside the bay. It keeps
the craft's speed, so seen from the craft it falls straight down, through the open doors. Turned and dropped through the finished files: no crossings.

**One fault found, and mended in the rules** (`BattleSim.War.Overhead.cs`, one expression): a bomb's height was measured from the ground where it *lands*, the craft's from the ground where the line *starts*. On a slope the
bombs would have appeared over or under the craft by the difference. Now both are measured the same way. When and where a bomb lands is unchanged.

Small and left: each bomb hangs on its own hook, up to 0.8 m from the one place the rules let all of them go from, so it shifts that far in the frame it leaves.

## Code: more than one place had to change
`FxRounds` draws two levels, has no army paint and no moving parts. The pass made for our aircraft has all three, so the craft is drawn there now:
- **New `src/Dirtside/Flight/AirPart.Ship.cs`**: the old drawing, moved out of `FxRounds.cs`, with doors and hung bombs. Places, axis and hooks come from `flight_craft.vehicle.json`.
- `FxRounds.cs`: `flight_craft` out of the list, so the Mourner's stone is number 10 (was 11). `AirPart.cs`: two calls. `AirModel.V` and `RoundsPart.Turn` are now `internal`.
- **The doors** open over 100 m before the first bomb, shut after the last. Four bombs hang inside and go one by one.
- **The way down and up is a curve now.** It was a straight slope, and the craft snapped from nose down to level in one frame.
- It fades when it would pass through the commander's eye, as our other aircraft do (plan 8.2). Its shadow stays.
- `View.cs` unchanged. No number in `data/` changed.

## For somebody else
- **The plan (8.2) has this craft bombing from 45 m; `war.json` still says `flightHeight` 70.** Not changed here: it is the rules' number.
- A crater dug exactly at the start of the line during the run lowers the craft by its depth in one frame (it was so before).

## Kept arrays
| Array | Kept by | Cleared |
|---|---|---|
| `AirPart._runs` | nothing: filled afresh each frame by `CopyCalls` | not needed, only the first n are read |

## Checks
- `check_assets.py`: the three files pass. The other failures and the failing self-test (the ridge pieces) are older.
- Every solid of the near level touches the hull. In the thinned levels a few small parts (the bay's rails, the door's plates) stand a centimetre or two off: they are only drawn when the whole craft is under about 100 pixels. Doors turned from 10 to 96 degrees: no crossings. Shut, their hinges and ribs touch the hull's ribs where they meet.
- Release build of `Dirtside.sln`: 0 errors, the 18 old warnings.
- `air_kit.py` got three things that only work when asked for (`skin`, `near`, `char`): the other aircraft build as before. They were not built again.

## To ask the owner, with the next run of the game
Call a Bombing run and look at it once from near, once from far: do the craft, their open bays and the falling bombs look right?
