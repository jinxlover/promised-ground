# v0.3.10 clips (issue 72)

Branch `upstairs/v0310-clips`. Fifteen new moves for the air and ground crews, the ropes and the stretcher at the ramp: 57 clip files. Release build: 0 errors, the 18 old warnings.
Each passed the converter's number checks and was looked at in strips of pictures outside the game. **Nothing has been seen in the running game.** The rules set none of these acts yet.

## For the code tracks
Place each man with his feet's middle at the clip's origin. All places are metres in his own frame: **ahead, up, right** (minus: left). Pace only where he walks.

| Act | Clip | Length | Pace | Loops | Who has it | What it is for, and where his hands are |
|---|---|---|---|---|---|---|
| `Pilot` | `pilot` | 5.00 s | - | yes | all | Flying, seated. Right fist on the stick at (0.42, 0.80, 0.02), left on a lever at (0.22, 0.68, -0.30); eyes go round |
| `GunSeat` | `gun_seat` | 4.00 s | - | yes | all | A gunner in his seat, sweeping about 8 degrees each way. Two upright grips at (0.50, 0.98, 0.11 each side) |
| `DoorGun` | `door_gun` | 4.00 s | - | yes | all | Standing at the door gun, sweeping. Two upright grips at (0.50, 1.14, 0.11 each side) |
| `DoorGunFire` | `door_gun_fire` | 0.40 s | - | yes | all | The same, the gun shaking in his hands |
| `HangBomb` | `bomb_hang` | 4.77 s | - | no | worker | One of **two men facing each other, 0.8 m apart**, both playing it at once. Takes the bomb at 0.6 s (0.72 up), has it at the rail at 2.0 s (1.76 up), pins it 2.3 to 3.6 s, lets go at 3.9 s. The bomb's middle: 0.40 ahead, 0.17 each side |
| `PushTrolley` | `trolley_push` | 0.97 s | 1.362 m/s | yes | worker | Walking behind a trolley, hands on a bar at (0.56, 0.98, 0.24 each side) |
| `TurnWinch` | `winch` | 1.80 s | - | yes | worker | One turn of the crank for each loop. Hub at (0.49, 1.02), handle 0.22 from it, over the top away from him; the handle is 0.3 wide |
| `PinPlank` | `plank_pin` | 4.00 s | - | yes | all | Kneeling, three blows and the next spike. Blows land at **0.82, 1.57 and 2.32 s**. Right fist at (0.44, 0.34, 0.18) as it lands, the hammer's head about 0.3 further ahead |
| `RopeOut` | `rope_out` | 1.30 s | - | no | soldier | At the door he takes the rope and swings on. Both hands on it from 0.5 s, feet off the floor from 0.5 s. The rope is 0.47 ahead when he takes it and 0.33 at the end: move him 0.14 m ahead between 0.6 and 1.2 s |
| `RopeSlide` | `rope_slide` | 1.60 s | down: the rules' | yes | soldier | Sliding. The rope runs straight down 0.33 m ahead of him; his boots' toes are his lowest point |
| `RopeLand` | `rope_land` | 1.27 s | - | no | soldier | Start it when his toes touch. Lowest at 0.4 s, hands off the rope by 1.0 s, standing at the end. The next man can follow from about 0.9 s if this one steps off first |
| `BearWait` | `bear_wait` | 4.00 s | - | yes | soldier | Standing with a stretcher: for both bearers, as `BearFront`/`BearBack`. Poles at (0.02, 0.92, 0.28 each side) |
| `StretcherPush` | `stretcher_push` | 2.77 s | - | no | soldier | From carrying: lifts his end by 0.8 s, slides it 0.5 m away from him by 1.5 s, sets it down at 1.8 s, lets go at 2.0 s |
| `StretcherTake` | `stretcher_take` | 2.57 s | - | no | soldier | Reaches out, has the poles at 0.5 s, draws them 0.5 m towards him from 0.75 to 1.6 s, ends holding them as he carries |
| `StretcherHeld` | `stretcher_held` | 2.20 s | - | yes | all | The man on it while it is lifted in or out: flat, both hands on the poles, head up, rocked a little. `OnStretcher` again once it is in its rack |

"All": the four soldier families (and the kinds that wear them) and the labourer. `soldier`: those four only.

**A stretcher in at the ramp:** the two bearers **face each other** over it. The man outside plays `StretcherPush`, the man inside `StretcherTake`, started together; the stretcher goes 0.5 m between 0.8 and 1.5 s. **Out again** is the same with the two swapped: the one inside pushes, the one outside takes, and he is then ready to carry.

**Already there, for the same jobs:** sitting in a seat `Ride`; walking with a stretcher, up a ramp too, `BearFront`/`BearBack` (1.30 m/s at its own pace); two men with a plank `CrateLift`, `CrateCarry`, `CrateLower`; shells, belts and coal by hand `Carry`, `Load`, `SetDown`; mending `Work`; climbing aboard `Board`.

## For the model tracks: what the hands reach
| Model | Height or place |
|---|---|
| Trolley's push bar | 0.98 up, 0.5 wide or more; cradle for a bomb 0.72 up |
| Winch crank | hub 1.02 up, handle 0.22 out from it and 0.3 wide |
| Sparrow's bomb rail | the bomb's underside 1.76 up from the plank. If the wing is higher or lower, change `1.76` in `bomb_hang` (`clips.json`) and convert it again |
| Pilot's and gunner's seat | cushion about 0.45 over the floor under his boots (his hips 0.63) |
| Door gun's grips | 1.14 over the deck, 0.22 apart, 0.5 from his feet's middle |
| Ramp's edge and stretcher rack | 0.67 to 0.75 over where he stands (poles 0.92 to 1.00 up; the stretcher's poles are 0.25 over its feet) |

## Where they come from
All stand on Mixamo stances already on this PC; no sign-in was needed. Nothing raw is in the repo.
- Mixamo's own walk: `trolley_push` (0994, a full wheelbarrow), its arms put on the bar.
- Mixamo's stance, the rest by keys: pilot and gunner 0730, door gun and winch 0928, plank 0617, rope, bomb and waiting 0987, stretcher 0717, the man on it 0401. **Mixamo has no crank, hammer, bomb, stretcher or sliding down a rope**; its two rope clips only climb.
- New in `tools/blender/mixamo_clips.py`: `keyed_moves` (the comment over it lists the keys). It puts a closed fist on a place, keeps the wrist within what a wrist does, and the elbow on one side.

## Checked
Planted feet slide 0.2 cm at most; nothing under the ground; hands within 0.1 cm of their grips (the seated gunner 2.8); loops close; no knee or elbow backwards; no arm turns more than 30 degrees in a frame.
**Faults the strips and numbers showed, put right:** a left forearm wrung half round, an elbow swapping sides in the hammer's swing, a fist folded back on its wrist, a bearer looking over both shoulders while holding a stretcher, the rope 3 cm off between sliding and landing.

## Changes outside my own files
- `View.cs`: 15 names at the end of `enum Act`, nothing else. A body file that names an act the enum lacks won't load, so they come together. **For the contract (#74):** put any new act after `StretcherHeld`. No act here is ever sent until a track sets one, so protocol 8 is untouched.
- `CrowdKind.cs`: what a kind without the clip plays instead. `CrowdPart.cs`: his rifle is put away in all of them.
- 19 body files: the new acts only. `release_needs.txt`: 57 lines.

| New array kept by slot | Kept by | Line that clears it |
|---|---|---|
| none | - | - |

## Left
- **No hammer or spike is drawn:** `held_tool` (the folding tool) can stand in his right hand for `PinPlank`, or a hammer is made. That is the picture track's (#89), as are the rope, the bomb and the gun in his hands.
- `bomb_hang` is for the small bombs, two men. The 250 kg bomb needs the trolley's own lift.
- One frame of the trolley walk turns a straight knee quickly, as the old carrying walk does.
- Which people fly was not settled, so both soldiers and labourers have the crews' clips.
