# v0.3.10 art: the flyers and the hangar crew

Branch `upstairs/v0310-art-crew`, worktree `E:/Dirtside-data/wt/v0310-art-crew`. Register: GAME_BIBLE 8.58, "The men" (two small additions: the leather curtain, the smock tucked up).
Work files and review sheets: `E:/Dirtside-data/v0310-art/crew` (`sheets/flyers.jpg`, `hangar_crew.jpg`, `hangar_crew_behind.jpg`, `in_the_aircraft.jpg`, `levels.jpg`).
**Built and looked at in Blender, in the game's own clips and paint sums. Never run in the game.** No rule was changed.

## What there is
| File | Who | Triangles near / middle / far | Texels a metre |
|---|---|---|---|
| `soldier_flyer` | Pilot, gunner, door gunner: thin box helmet over a leather curtain, quilted coat cut off at the hip, collar up, broad harness with an iron ring, the orange shoulder in cloth, gloves | 7,545 / 1,529 / 188 | 607 |
| `worker_hangar` | The labourer with sacking mitts to the elbow, quilted knee pads, the orange square front and back, his smock tucked up | 7,908 / 1,781 / 212 | 589 |
| `worker_hangar.gore` | His torn pieces, as every man's | | his own |

One texture set of 2048 each, with paint masks: the orange is the army's accent, so another army's is its own colour.

## Why two bodies and not worn pieces
The worn pieces of v0.3.9 (`worn_ammo`, `worn_wire`) hang stiff on one joint. That does for a box on a back. Here it could not do: plate and a long coat have to come **off** the soldier, and a mitt and its cuff bend at the
wrist and fingers. Five stiff pieces a man would also be five more draws each. A body is one draw, and all of it comes from the soldiers' own maker (`suit.py`): the same coat, boots, face and skeleton, so **no new clip was needed**.

## For whoever draws the aircraft: one call for each man
The crews are no bodies of the rules. Ask the crowd for them each frame, from `AirPart.Frame` or `Draw`:
```
CrowdPart.Current?.Aboard(act, at, turn, was, turnWas, who);
```
| Argument | What |
|---|---|
| `act` | `Act.Pilot`, `GunSeat`, `DoorGun`, `DoorGunFire`, `DoorGunLow`, `DoorGunLowFire` |
| `at` | `craftAt + Vector3.Transform(crew.at, craftTurn)`: the sidecar's `crew` place is the clip's origin, on his floor |
| `turn` | `craftTurn * CrowdPart.Seat(crew.face)` |
| `was`, `turnWas` | The same from last frame's place and turn, as `AirPass.Add` takes them |
| `who` | `craft.Number * 4 + seat`: his paint, and where in his clip he is |

| Craft | `crew` in its `.vehicle.json`, in order |
|---|---|
| Sparrow | 0 `Pilot`, 1 `GunSeat` |
| Billygoat | 0 `Pilot`, 1 `GunSeat`, then one man at 2 (left door) **or** 3 (right), `DoorGunLow`, never both: they kneel in the same spot |
| Lifter Mach 1 | 0 `Pilot`, 3 `Pilot` (the mate), 1 and 2 `DoorGun` (left, right). Only with the gun's arm out (`door_guns.out`): stowed, the gun would be in him |

- Ask only when the craft is drawn near, with its glass left out. Behind the glass nobody sees them.
- When a door gun turns, carry its man round the pivot with it (`v0310-clips.md`, "the gun leads").
- `AirModel` doesn't read `crew` yet. At most 256 men a frame; more are left out (the call says false).
- `Aboard` works only after the crowd's own `Frame` (Order 20). `AirPart` has the usual 100, so it does.

## The labourer at a hangar
`CrowdCrews.cs`, `Hangs`: he wears the hangar's body while his job is `LoadingAircraft`; also while it is `Crew` at a hangar, and while he is `Mending` or `Running` if he had the things on already. `Crew` and `Mending` are the same man between two
jobs (`HangarHand` calls them that), and without them he would change clothes every few seconds. `Running` is the job of a man who flees from bugs: he keeps his mitts and his square on until he takes another job. Dead, he keeps what he wore. All from the job the rules send already, online too.

## They fit
Measured with the aircraft track's tool (a copy that takes these men: `crew/work/fit.py`, `fit.sh`), at twelve moments of each clip, at every crew place of the three aircraft:
- Free over the helmet: Sparrow 3.9 and 3.5 cm, Billygoat 6.9 and 3.3, its door gunner 16, Lifter Mach 1 20 to 21. That is 0.8 cm more than the rifleman has everywhere.
- They cross nothing but what they sit on, lean on or hold. Two touches are left: the pilot's sleeve brushes the lever's plate (under 2 mm), and the door gunner's boot goes 1 cm into a floor strip on the
  Lifter Mach 1, as every man's does in that clip.
- `worker_hangar` was looked at in `bomb_hang`, `trolley_push`, `winch`, `work` and `walk`, two moments of each of the first four, near and middle level, from behind, the front and the sides.
- Measured again after the review: the same clearances to the millimetre, and nothing new crosses.

## After the review (13 December 2026)
All seven points were right and all are mended, at the cause.

| Point | What was done |
|---|---|
| Hips and thighs through the smock's skirt | Every point of the skirt goes with the trousers right under it (`hang_coat`). The trousers and coat it hides are cut away but for 4.5 cm above the hem. The belt stays level with the hips: it climbed to a peak on his spine |
| Far level: the back square half covered | The square is a flat side of the body's own hull (`plates`), front and back, so nothing can lie over it. The skirt is one piece, and a neck fills the gap under the chin |
| Middle level: cracks in the square | Smock and squares are thinned as one sheet with the square's border held (`sewn_flat`). The skirt and the pads are thinned by rows and columns, so they don't tear over the thigh and knee |
| Knee pads stood off | Laid round the knee's front, eight rows over the bend. Pad and straps go with the trousers under them (`on_cloth`) |
| White web from the ribs to the arm | The inside of the sleeve is no part of the smock, and its sides don't follow the arm. The armholes are cut even, the coat under them too |
| Sleeve through the mitt's cuff | The sleeve ends 4 cm inside the cuff's mouth |
| He changed clothes when he ran | `Running` keeps what he has on (`Hangs`). Picture only |

Found on the way and mended on these two: skin of the neck through the coat's back when he bowed, two loose ends of an old chinstrap under his ears, cut-off ears, and the flyer's harness in pieces at the middle level.

## Changed in shared files
| File | What |
|---|---|
| `Crowd/CrowdPart.cs` | Six one-line hooks: load, ray meshes at load, the labourer's body, room in the list, the crews into it, the clock |
| `Crowd/CrowdKind.cs` | `SameClips`: both play the labourer's clips |
| `humans/suit.py`, `suit_paint.py`, `build_soldiers.py` | The two jobs, five cloths, the middle and far levels above. `base_head` gives whole ears, which the men in helmets leave off as before. `base_head` no longer cuts a hole in the nape (it was meant for the mouth). **No other man was built again**, so theirs still have it |
| `check_assets.py` | The two names among the men |

| New array | Kept by | Cleared by |
|---|---|---|
| `_aboard` (256) | nothing: this frame's list | `CrewsNow`, every frame |

What a labourer wears is his slot's `Kind`, which is worked out again every tick; a fresh slot starts without it.

## Cost, on paper
Two more sets of maps (about 64 MB each as the checker counts) and two kinds at the start of a war, none in a battle without a base. The flyer has seven clips only. One draw a kind and level, as for any man.

## Left
- **No line from the ring to the aircraft.** The hulls have no rail to hook it to, so the ring hangs free.
- The ordinary labourer's smock has ragged armholes and belt, a hole in his nape, cut-off ears and the loose ends under them; the hangar man's has not, as his was cut anew. Mending `worker.glb` means building him again: not this job.
- The bomb, trolley and crank in their hands are the picture track's.
- At the middle level every man's boots have no soles and the mouth is a dark smudge, these two as well: the maker's old way, seen only when the camera is made to show that level close up.
- Every man still stands on his toes (DEV_NOTES, "Left over"): these two as well.

## Checks
- With main of 13 December merged in. `check_assets.py`: all three files pass. The other 64 failures are the 64 of main.
- Release build of `Dirtside.sln`: 0 errors, the 18 old warnings. Every new file is in `tools/release_needs.txt`. No crash check was written or run.
