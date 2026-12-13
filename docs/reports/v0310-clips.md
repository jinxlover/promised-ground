# v0.3.10 clips (issue 72)

Branch `upstairs/v0310-clips`. Nineteen new moves for the air and ground crews, the ropes and the stretcher's racks: 75 clip files. Release build: 0 errors, the 18 old warnings.
Each passed the converter's number checks and was looked at in strips of pictures outside the game. **Nothing has been seen in the running game.** The rules set none of these acts yet.
**Second pass:** every height is now the one in the aircraft track's files (`assets/models/*.vehicle.json`, commit `2c83cbd8`) or the field track's (`dd68ca97`).

## For the code tracks
Places are metres in the man's own frame: **ahead, up, right** (minus: left), from the clip's origin on his floor. Pace only where he walks.

| Act | Clip | Length | Pace | Loops | Who has it | What it is for, and where his hands are |
|---|---|---|---|---|---|---|
| `Pilot` | `pilot` | 5.00 s | - | yes | all | Flying, seated. Right fist on the stick at (0.28, 0.575, 0), left on the lever at (0.26, 0.565, -0.33); eyes go round |
| `GunSeat` | `gun_seat` | 4.00 s | - | yes | all | The seated gunner, bent to his sight: the same stick and lever. **No sweep:** the gun turns, he doesn't |
| `DoorGun` | `door_gun` | 4.00 s | - | yes | all | Lifter Mach 1: standing bent at the door gun, only his eyes go round. Grips at (0.40, 0.965, 0.075 each side) |
| `DoorGunFire` | `door_gun_fire` | 0.40 s | - | yes | all | The same, the gun shaking in his hands |
| `DoorGunLow` | `door_gun_low` | 4.00 s | - | yes | all | Billygoat: the same, down on one knee. Grips at (0.40, 0.865, 0.075 each side) |
| `DoorGunLowFire` | `door_gun_low_fire` | 0.40 s | - | yes | all | The same, firing |
| `HangBomb` | `bomb_hang` | 4.77 s | - | no | worker | One of **two men down under the wing at the bomb's two ends, facing each other along it, 1.80 m apart** (0.90 each from the hook). Both play it at once. They have it at 0.6 s (underside 0.61 up), at the hook from 1.8 s (0.91), pin it 2.4 to 3.5 s, let go at 3.9 s |
| `PushTrolley` | `trolley_push` | 0.97 s | 1.362 m/s | yes | worker | Walking behind a trolley, hands on its cross handle at (0.56, 1.00, 0.24 each side) |
| `TurnWinch` | `winch` | 1.80 s | - | yes | worker | One turn of the crank for each loop. Hub at (0.49, 1.02), handle 0.22 from it, over the top away from him; the handle is 0.3 wide |
| `PinPlank` | `plank_pin` | 4.00 s | - | yes | all | Kneeling, three blows and the next spike. Blows land at 0.82, 1.57 and 2.32 s of each loop. Right fist at (0.44, 0.34, 0.18) as it lands, the hammer's head about 0.3 further ahead |
| `RopeOut` | `rope_out` | 1.30 s | - | no | soldier | Stands flat on the door's floor, takes the rope with both hands by 0.5 s, off the floor at 0.6 s. The rope is 0.47 ahead when he takes it and 0.33 at the end: move him 0.14 m ahead between 0.6 and 1.2 s |
| `RopeSlide` | `rope_slide` | 1.60 s | down: the rules' | yes | soldier | Sliding. The rope runs straight down 0.33 m ahead of him; his boots' toes are his lowest point. **Starts 0.23 m lower than `RopeOut`'s floor** (next table) |
| `RopeLand` | `rope_land` | 1.50 s | - | no | soldier | Start it when his toes touch. Lowest at 0.4 s, hands off the rope by 1.2 s. His boots stand where they came down, then he steps back from the rope: left foot 0.65 to 0.9 s, right 0.95 to 1.2 s. He ends where the clip began. The next man can land from about 1.2 s |
| `BearWait` | `bear_wait` | 4.00 s | - | yes | soldier | Standing with a stretcher: for both bearers, as `BearFront`/`BearBack`. Poles at (0.02, 0.92, 0.28 each side) |
| `StretcherOnLow` | `stretcher_on_low` | 2.57 s | - | no | soldier | Lets his end down onto the **low rack**: poles from 0.92 at 0.1 s to 0.58 at 1.1 and **0.52** at 1.35 s; lets go at 1.5 s |
| `StretcherOnHigh` | `stretcher_on_high` | 2.37 s | - | no | soldier | Lifts his end onto the **high rack**: 0.92, 0.88 at 0.3 s, 1.31 at 1.05 and **1.24** at 1.4 s; lets go at 1.55 s |
| `StretcherOffLow` | `stretcher_off_low` | 2.47 s | - | no | soldier | Takes it off the low rack: has the poles at 0.65 s, lifts from 0.9 s, at 0.92 from 2.1 s and holds it |
| `StretcherOffHigh` | `stretcher_off_high` | 2.27 s | - | no | soldier | Takes it off the high rack: has the poles at 0.5 s, lifts from 0.7 s, at 0.92 from 2.1 s and holds it |
| `StretcherHeld` | `stretcher_held` | 2.20 s | - | yes | all | The man on it while it is lifted: flat, both hands on the poles, head up, rocked a little. `OnStretcher` again once it is in its rack |

"All": the four soldier families (and the kinds that wear them) and the labourer. `soldier`: those four only.

**Times count from where?**
- **One-off clips** (Loops: no), **`TurnWinch` and `PinPlank`** run on the rules' `ActTime`. So a crank may turn by `ActTime / 1.8`, and a blow's spark or sound may fall at `ActTime` modulo 4.00.
  The last two are looped clips made to start with their act (`CrowdPart.cs`); set the act once and leave it, as starting it again doesn't start the clip again.
- **Every other looped clip** starts at a random point for each man, so `ActTime` says nothing about it. What must follow such a clip reads the man's own clip time: his crowd slot's `T1`, modulo the clip's length.

**The door guns: the gun leads, the man follows.** He no longer sweeps. Put him behind the gun so that his fists are on its grips: 0.40 m behind them, in line with the gun, turning about the pivot as it turns.
The sidecars' `crew` places are 0.14 m (Lifter Mach 1) and 0.08 m (Billygoat) nearer to it; use the grips. The heights are for the gun at rest, 12 degrees down. The grips go 9 cm lower with the gun level and 19 cm higher
with it 40 degrees down: move him with them by up to about 0.10 m, or his hands leave them.

**A stretcher into the Lifter Mach 1:** carried up the ramp on foot (`BearFront`/`BearBack`). At the rack the two men **face each other**, one at each end, each 1.47 m from its middle, his hands 0.22 m ahead of him and 0.05 m from the poles' ends.
**Both play the same clip, started together.** It goes straight up or down, not along. From `BearWait` each stands 0.20 m further back, as his hands are beside him there.

**Already there, for the same jobs:** sitting in a seat `Ride`; walking with a stretcher, up a ramp too, `BearFront`/`BearBack` (1.30 m/s at its own pace); two men with a plank `CrateLift`, `CrateCarry`, `CrateLower`; shells, belts and coal by hand `Carry`, `Load`, `SetDown`; mending `Work`; climbing aboard `Board`.

## Agreed heights: the clips against the models
| What | Model | Clip | Fits |
|---|---|---|---|
| Sparrow's six hooks | 1.17 up, a small bomb's underside 0.90 (it hangs 0.158) | underside 0.91; helmet 1.40, the wing's underside 1.42 to 1.50 there | yes |
| Lifter Mach 1's door gun | pivot 0.86 over the deck, grips 0.965 at rest, 0.15 apart | 0.965, 0.15 apart; helmet 1.74, roof 1.94 | yes |
| Billygoat's door gun, its gunner kneeling | pivot 0.76, grips 0.865 at rest | 0.865; helmet 1.23, the doorway's top 1.24 | yes, but see below |
| Lifter Mach 1's stretcher racks | poles 0.52 and 1.24 over the floor | 0.52 and 1.24 | yes |
| Lifter Mach 1's ropes | 0.47 outside the door's edge | 0.47 ahead of him, standing at the edge | yes |
| `RopeOut`'s end to `RopeSlide`'s start | - | the same pose, **0.23 m lower**: his toes hang 0.23 m under the door's floor when `RopeSlide` takes over | yes |
| Stick and lever, all three craft | stick's top 0.28 ahead, 0.60 up; lever 0.26 ahead, 0.30 to 0.33 left | on them | yes; the Sparrow's lever stands 0.18 m further back |
| Seats | cushion 0.43 to 0.44 | he sits 0.37 to 0.40, so a little into the canvas | yes |
| Trolley | cross handle 1.00 up, 0.64 wide, on its draw bar | 1.00 up, 0.48 apart | yes: he walks at the draw bar's end; `pushAt` (0.9 up, at the back) has no bar |
| Hangar's winch | hub **0.50** up, crank **0.38**, a man each side | hub 1.02, crank 0.22 | **no** |

**Asked of the model tracks:**
1. **Field: the winch.** At 0.50 and 0.38 a man bows to the floor and up again at every turn. Put the cranks on a shaft 1.02 up, 0.22 long, the handles 0.3 wide, and stand each man 0.49 in front of it, not at its end.
2. **Aircraft, Billygoat:** the engine's block comes through the cabin's ceiling, down to 1.16 over the floor where the door gunner kneels (his helmet is at 1.23; the ceiling is at 1.38). Its roof is 1.37 over both seats' floors at most: the pilot's helmet is at 1.41, the gunner's at 1.38.
3. **Aircraft, Sparrow:** the lever 0.18 m further ahead, as on the other two.
4. **Aircraft, Lifter Mach 1:** the men at the racks' ends have their shins in the ends of the benches (they reach from -1.16 to -4.22; he stands at -1.23 and -4.17).

## Where they come from
All stand on Mixamo stances already on this PC; no sign-in was needed. Nothing raw is in the repo.
- Mixamo's own walk: `trolley_push` (0994, a full wheelbarrow), its arms put on the bar. Its right leg is the left one's walk, half a cycle later: Mixamo's own jumps 0.3 m in one frame, which snapped the knee straight.
- Mixamo's stance, the rest by keys: pilot and gunner 0730, standing door gun and winch 0928, plank, bomb and kneeling door gun 0617, rope, stretcher and waiting 0987, the man on it 0401. **Mixamo has no crank, hammer, bomb, stretcher or sliding down a rope**; its two rope clips only climb.
- In `tools/blender/mixamo_clips.py`: `keyed_moves` (the comment over it lists the keys). It puts a closed fist on a place, keeps the wrist within what a wrist does, and the elbow on one side.

## Checked
Strips made from the final files, in `E:/Dirtside-data/v0310-art/clips/final`: `soldier_rifle_rope_land_side.png` (every frame from 0 to 39, the camera still), `worker_trolley_push_side.png` (every frame), `soldier_rifle_rope_out_side.png`,
`worker_bomb_hang_side.png` (with the bomb and the wing), both door guns, pilot, gunner and the four stretcher clips (with the poles at their rack).
- **Soles:** a new check in the converter follows the points of each boot that touch the ground from frame to frame, whatever the foot's speed. It failed the old `rope_land` (36.5 cm) and the old `trolley_push` (12.5 cm). Now: `rope_land` 1.5, `trolley_push` 1.2, `rope_out` 2.9 cm (a hanging boot as it passes the floor's height, past the edge), all others 0.2 at most.
- **The start check** (nobody begins over 10 cm up) runs for every clip again; `rope_out` starts at 0.0. Only the part where he hangs may go under the floor.
- Hands within 0.1 cm of their grips; loops close; no knee or elbow backwards. The trolley's knees bend at least 36 degrees; the fastest turn of any joint in it is 30 degrees a frame (the toe as it leaves the ground). No arm turns more than 33 degrees in a frame (the hammer's blow).

## Changes outside my own files
- `View.cs`: 19 names at the end of `enum Act`, nothing else. A body file that names an act the enum lacks won't load, so they come together. **For the contract (#74):** put any new act after `StretcherHeld`. No act here is ever sent until a track sets one, so protocol 8 is untouched.
- `CrowdKind.cs`: what a kind without the clip plays instead. `CrowdPart.cs`: his rifle is put away in all of them; `TurnWinch` and `PinPlank` start with their act.
- 19 body files: the new acts only. `release_needs.txt`: 75 lines. `clip_strips.py`: a side view, a still camera, every frame, and boxes to show what the hands meet.

| New array kept by slot | Kept by | Line that clears it |
|---|---|---|
| none | - | - |

## Left
- **Every man stands on his toes, in these clips and in all the old ones** (idle, aim, ride and the rest): the boots point 26 degrees down, the heel's sole 13 cm up, and the man is about 10 cm too high. It shows most where he stands still for seconds. `rope_out`, and `rope_land` until he steps back, have flat boots.
  The cause is in the retargeting, and it is **too wide for this branch**: it moves every man in the game about 10 cm down, and with him his rifle, his eyes and everything his hands meet. It needs its own issue; the cause and the way are in `docs/DEV_NOTES.md`.
- **No hammer or spike is drawn:** `held_tool` (the folding tool) can stand in his right hand for `PinPlank`, or a hammer is made. That is the picture track's (#89), as are the rope, the bomb and the gun in his hands.
- `bomb_hang` is for the small bombs, two men. The trolley can't stand between them: the bomb is in their hands from 0.6 s. The 250 kg bomb needs the trolley's own lift.
- The check on soles also shows old clips whose boots slide (`crew_load`, `strike`, the dives, the turns). It only tells of them; they were not touched.
- Which people fly was not settled, so both soldiers and labourers have the crews' clips. A soldier's pack stands 2 to 5 cm into the seat's back; a labourer has none.
