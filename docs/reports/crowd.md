# Track crowd: report

**State: works.** 10,000 living bugs, 200 soldiers and 2,000 dead at 58 to 73 fps on the RTX 3060 with sun shadows; 3,000 bugs at 85 to 104 fps.
Seen in stills and a short 60-a-second clip. **Not seen yet together with the effects, gore and new ground tracks.**

## Numbers (1920x1080, normal, `--live standin --parts crowd --bench`, 200 soldiers, up to 2,000 dead)
| Card and frame in ms | Frame | Card | Shadows | Depth + velocity | Colour | Crowd, each tick | Crowd, each frame |
|---|---|---|---|---|---|---|---|
| Empty field | 7.6 | 7.3 | 0 | 0.2 | 0 | | |
| 1,000 bugs, 110 m wide | 10.4 (96 fps) | 8.1 | 0.5 | 0.3 | 0.6 | 1.6 | 1.0 |
| 3,000 bugs, 110 m wide | 10.1 (99 fps) | 8.8 | 0.7 | 0.6 | 1.7 | 0.8 | 0.4 |
| 3,000 bugs, default view, 70 m | 9.6 (104 fps) | 8.5 | 0.9 | 0.5 | 1.5 | 0.7 | 0.3 |
| 10,000 bugs, 110 m wide | 13.6 (73 fps) | 10.9 | 1.7 | 1.5 | 3.9 | 1.5 | 0.6 |
| 10,000 bugs, 45 m, dense | 13.9 (72 fps) | 10.8 | 3.4 | 1.0 | 3.2 | 1.8 | 0.7 |

- The same with the real Hurrier and soldiers borrowed from their tracks: card 8.8 ms at 3,000 and 11.0 to 12.0 at 10,000; frames 101 / 85 fps and 58 / 60 fps.
- Other agents used the processor meanwhile, so its times move a lot between runs (the 1,000 row above is such a run). The card's don't.
- **Worst frames (slowest 1%): 17 to 60 ms.** They are frames that hold a simulation step: step, crowd tick and drawing run one after another. Moving the step to its own thread (`LiveRun`) would end that.
- Who is drawn is chosen on the processor, in parallel: 0.3 to 0.7 ms for all five views. Compute was not tried: too little left to win.

**What was slow and is gone:** every shadow map drew everybody (now a map skips whoever a smaller one covers; the picture is the same to the last bit); detail was
picked by the reach of the longest pose, so far too fine; the ground's height was asked three to five times a body each tick (now about one and a half).

## What it does
- One 112-byte record a body; clips baked once; skinned on the card; three levels of detail a kind.
- Placed between ticks by Id, clips blended, walks driven by ground covered (test: a planted foot slides under 4%). Tilts with the ground, big ones slowly.
- Shell looks, mud, blood, dust on the long dead, glow. Lost parts vanish; a bug that loses legs sags, then drags its belly; the dead come down onto what is left.
- Riders keep a seat on the carrier's back. Loads are heaps coloured by item name.
- **`--live yard --out x.png --parts crowd`**: every kind on parade (acts, shells, lost parts, dead, loads, riders). Any kind with a `.body.json` joins by itself. Use it to judge models.
- A broken file is named at start-up and the stand-in is drawn. Tried with a cut-off `.glb`.

## For the other tracks
- `CrowdPart.Current.TryPart(bodyId, part, ...)`: where a part is as last drawn, to start a flying piece. `TrySocket(bodyId, "muzzle", ...)` for flashes.
- **Gore:** a death with `Size` above 0.8 takes the body away when the gore part is running (it throws the whole animal). Without gore, or with it left out by `--parts`, a shredded trunk stays. With the gore slider fully off the body would simply vanish: for the integrator. Not tried together yet.
- **Bugs:** the shell's mean brightness in `Diffuse.png` becomes the look's colour; texels from 1.35 times the mean turn to `wear`. Paint pale rims about twice the mean.
- `body.json` may give an act `"others": [clips]`, and a point with a socket's name, as the humans track does. A look without `shell` leaves the textures alone. A one-off clip repeats unless it says `hold`.
- `glow` shows through soft, sunken surface (shell mask 0, cavity dark), full while working or striking. No kind has used it yet.
- **Battle, ground:** `ISimView.Ground` is called from many threads at once, between steps.

## Stand-ins and unfinished
- The insects, the load heap and the vehicle box are made in code: good enough to see a crowd, not for the look gate. Soldiers without files use WinterLine's man.
- `AimYaw` turns the whole soldier, not his upper body. Sideways steps slide. Feet don't reach for uneven ground one by one. A clip change during a blend jumps.
- No Vulkan validation layer is on this PC, so none of this ran under it.

## Edits outside my files
`Live/LiveRun.cs`: one line, the `"yard"` battle. New: `tests/Dirtside.Tests/CrowdTests.cs` (5 tests, pass).
Pictures in `E:\Dirtside-data\out\crowd`: `r6`, `r5`, `r4_0011` real Hurrier among stand-ins; `e1`, `d2` all stand-ins; `y4` riders; `r3` shells; `r7` real Hurrier and Shoveller on parade.
