# Track ground: report

4 December 2026. Branch `track/ground`. Pictures: `E:/Dirtside-data/out/ground/` (`before_after.png` first; `fin_*`, `g_upland`, `g_river`).

## What works (seen)
- **Land:** 32 km from a seed (`src/Dirtside.Sim/Earth/Land.cs`, behind `ILand`): gullied uplands to 250 m, hills, an open river about 1 km from the middle, bog, tracks, dead woods.
- **Changes:** `Earth.cs` keeps craters, trenches, fills, mounds, scorches, ruts and footprints for ever. Cost depends on the change, not on how many there were.
- **Same ground for rules and picture.** `LiveRun` does each `Happening.Ground` to its `Earth`; the stand-in's `Ground()` is that object. **A game that owns an `Earth` implements `IEarthed`** (one property), calls `Earth.Apply` itself, and is drawn directly.
- **Picture:** `src/Dirtside/Ground/`. Views 12 to 1,600 m wide, pitch 12 to 75 (`LowestPitch` lets film go to 3). Sky, haze, cloud shadows. No cracks or pops seen in a zoom clip.
- **Trenches** dug along any line, with branches, dead ends, timber and boards; shells break the timber. Puddles mirror sky and rim and drain near a trench.
- Grass is real blades in wind, pressed by feet and blasts, burnt by scorch. Clods, chalk, stones.

## Measured (RTX 3060, 1080p normal, 220 shell holes; "terrain" + its prepass)
| View | Ground with grass |
|---|---|
| 70 m | 2.4 ms |
| 150 m | 3.3 ms |
| 700 m | 2.4 ms |
| 160 m wide, looking at the horizon | **4.2 ms, slightly over the 4 ms aim** |

Moving the camera redraws the shadow maps: **about 1.9 ms more** (everything's shadows). Digging at worst 1.3 ms a tick, uploads 0.5 ms a frame.
Remaking trench mesh reached 2.3 ms once. New squares during a 15 to 80 m/s pan reached 4 to 22 ms on this busy PC: **not solved.**
119 tests of the touched parts pass. Vulkan validation clean. The whole suite wasn't run.

## How to look
`Dirtside --live standin --focus X,Z,WIDTH,YAW,PITCH --torn 420 --out a.png`. `--torn N` digs a demo front line first. `--bench --drift ...` now moves the camera.

## Stand-ins and weak spots
- `Land` is simple noise until W4. The river's bed is its surface, so things walk on it, and tracks cross it without a bridge.
- Trench depth is fixed, with no half-dug stage. Water is only painted on: the rules don't know puddles.
- Grass throws no shadow. Far woods are thin sticks from straight above. Bare patches have hard edges from 700 m. Crater insides are dark.
- Earth a little red close up. The odd clod floats on a steep rim.
- 224 layers of changed ground: beyond that many changed squares in one view the rest look untouched.
- Grass uses no velocity target, so fast wind can smear slightly.

## For the integrator: edits outside my folders
- `View.cs`: comments on what each `GroundShape` means (no member changed). Trench and Rut use `From` as the vector to the piece's end.
- `FrameLighting.cs`, `lighting.glsl`: three `vec4` **at the end** of the frame constants (`horizon`, `zenith`, `world`). `shade()` now adds haze, so passes using it need nothing; others can call `hazed(colour, p)`. Rough things shine less, and there are fewer shadow samples (8 + 12).
- `mesh_surface.glsl`: no snow on meshes over the new ground. `SunLight.cs`: the new day and `OpenAir`. `ShadowCascades.cs`: asks the land how far the camera sees.
- `FrameRenderer`: `Terrain` is **null** on the new ground, use `Ground`. New constructor taking an `Earth`. The old constructor and the snow look test still work, and can go when `--inspect` moves.
- New: `tools/textures/build_ground.py`, `tools/blender/build_dead_trees.py`, `assets/textures/ground`, `dead_tree_*`. `CameraTests` changed to the new limits; `assets/CREDITS.md`.
