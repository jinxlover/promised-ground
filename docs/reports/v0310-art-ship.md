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

**On a slope too, after a second look** (`RunLevel` in `BattleSim.War.Overhead.cs`). First a bomb's height was measured from where it *lands* and the craft's from where the line *starts*, so they parted on a slope. Mending
only that left a worse fault: the fall still took the time for flat ground, so on a run uphill the bombs rose through the craft first. Now:
- **The craft fly the whole bombing part at one level:** `flightHeight` over the line's start, or 20 m over the highest ground they cross there if that is more. They don't follow hills up and down while bombing: a craft
  diving down a slope would meet its own bombs. Behind a range they bomb from higher (a made-up 310 m range right behind the line: about 240 m up).
- **All bombs of a run fall equally long:** a plain drop to the highest landing place. None can leave upward. One for lower ground is pushed down a little (2 m/s on 10 m of slope, 11 on 40 m), and they leave evenly.
  A time of its own for each bomb was considered: on a steep run downhill two bombs would then leave in the same moment, inside each other.
- **It leaves level, as it hung,** and its fins turn it along its way in half a second (`FxRounds.Settled`). Pushed hard and turned at once, its tail would have gone into the bay's roof.
- The rules work the level and the fall out once, when the smoke stands, keep them in the call and tell them (`CallNow.Height`, now metres on the map, and `CallNow.Fall`). The picture no longer does the sum a second time.
- A run that starts at the map's edge: its bombs now leave from the craft out there, not from the edge.
- When and where a bomb lands is unchanged. Worked out on level, rising, falling and rough ground (`work/runs.py`): no bomb rises. Finished files, pushed at 0 to 22 m/s: no crossings with hull or doors.

Small and left: each bomb hangs on its own hook, up to 0.8 m from the one place the rules let all of them go from, so it shifts that far in the frame it leaves.

## Code: more than one place had to change
`FxRounds` draws two levels, has no army paint and no moving parts. The pass made for our aircraft has all three, so the craft is drawn there now:
- **New `src/Dirtside/Flight/AirPart.Ship.cs`**: the old drawing, moved out of `FxRounds.cs`, with doors and hung bombs. Places, axis and hooks come from `flight_craft.vehicle.json`.
- `FxRounds.cs`: `flight_craft` out of the list, so the Mourner's stone is number 10 (was 11). `AirPart.cs`: two calls. `AirModel.V` and `RoundsPart.Turn` are now `internal`.
- **The doors** open over 100 m before the first bomb, shut after the last. Four bombs hang inside and go one by one.
- **The way down and up is a curve now.** It was a straight slope, and the craft snapped from nose down to level in one frame.
- It fades when it would pass through the commander's eye, as our other aircraft do (plan 8.2). Its shadow stays.
- `View.cs` unchanged. `WarView.cs`: `CallNow.Fall` is new, `CallNow.Height` is the height on the map, `BombRun.Ease`. Same protocol (9, not out yet). No number in `data/` changed. Saves hold two more numbers for each call.

## For somebody else
- **The plan (8.2) has this craft bombing from 45 m; `war.json` still says `flightHeight` 70.** Not changed here: it is the rules' number.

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
One run up a hill too.
