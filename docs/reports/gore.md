# Track gore: report

**State: works, 4 December 2026.** Pictures in `E:/Dirtside-data/out/gore/`: `close.png`, `medium.png`, `wide.png`, `burst_1.5s_sheet.jpg` (one burst,
a frame every 1/6 s), `dry.png` (left 200 s old, right 4 s old), `deaths.png` (left fell whole, middle torn, right half torn), `level1.png`.
They were taken in a throwaway copy with `ground`, `crowd` and the bug models joined in. The bugs and the grass are theirs.

## What it does (`src/Dirtside/Gore/`, `shaders/gore_*`)
| File | What |
|---|---|
| `GorePart` | The live part "gore". Turns Hit, PartOff, Death, Blast and Ground into the rest. Wounds drip, stumps spurt in beats |
| `GoreFluid` | Drops, strings, sheets: solid, with depth, velocity and shadow. Paths are closed form. Only the mist blends |
| `GorePieces`, `PieceShapes` | Rigid pieces against the real ground, then still in one ring of 65,536. Blasts and new craters move them again |
| `GoreStains`, `StainList` | Every splash remembered (32 for each 2 x 2 m, 65,000 square metres), drawn into three layers round the camera (2.5 cm, 10 cm, 50 cm), shown by depth. Runs downhill, stands in hollows, dries to tar in about 2 to 7 minutes. Craters wipe it |
| `GoreHeights` | Half-metre copy of `ISimView.Ground` round the camera |

- **Deaths.** Below 0.35: shot through, a pool wells up for 12 s. 0.35 to 0.8: opened; lumps, guts, shell, a limb or two. **Above 0.8: the whole animal flies apart.**
  The crowd hides the body at the same 0.8 (`CrowdPart`); keep the two numbers equal.
- **Level:** `GorePart.Level` 0, 1, 2, starting from the variable `DIRTSIDE_GORE`. 2 is the default.
- **Pieces** come from `<kind>.gore.glb`, wearing `textures/models/<kind>/<set>`. A kind without a file gets code-made pieces.
- **Looking at one death:** `DIRTSIDE_GORE_DEMO="0.5,-25,0,0,1"` (time, x, z, kind, torn; more after `;`) with `--bugs 1 --men 1`.

## Measured
RTX 3060, 1920x1080, 70 m view, gore + ground + crowd, **about 110 deaths a second** (twice the budget's 50), other agents running on the processor.
- **Card: 2.5 ms** (9.80 with gore, 7.27 without). A later, lighter build was not compared again.
- **Processor: 0.23 ms a frame, plus 1.5 ms on each simulation tick** (20 a second, worst 5.5). On a frame with a tick that is over the 1 ms budget at this load. Not measured at exactly 50.
- Card memory: about 125 MB, nearly all stain layers.

## Edits outside my files
- `Gfx/Pipelines.cs`: one blend mode, `Gather`.
- `Render/FrameRenderer.cs`: a list `Before` of things recorded after the shadows (6 lines). Joins with `ground` without conflict.
- New test `tests/Dirtside.Tests/StainListTests.cs` (passes). No other tests were run.

## For whoever joins the tracks
- **Haze:** in `gore_common.glsl`, `goreAir` must return `hazed(c, p)` once ground's `lighting.glsl` is in. One line.
- `ground` and `crowd` conflict with each other in `LiveRun.cs`, not with this.

## Stand-ins and unfinished
- The open trunk and the guts are code-made for every kind, also where files exist. A `carcass` node in the gore files would look better.
- A shell among 40 bugs still makes a thicket of strings for half a second, seen close.
- Standing water from `ground` takes stains as flat spots and doesn't turn red. Walls are stained only to about knee height.
- Stains don't ride on moving bodies; the crowd paints its own. Fluid doesn't run off bodies.
- Where a part breaks off is a guess from the body's heading: the pose isn't known here.
- Real pieces are thinned for distance by a simple method; fine from afar, not checked close up.
- **Vulkan validation was not run: the layer isn't installed on this PC.**
- Human blood is red, short and without pieces. Not looked at closely.
