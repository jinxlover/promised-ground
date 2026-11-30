# Winter Line - stage 1 look test

A patch of winter trench, one tank, a few soldiers, looping explosions and smoke, drawn by our own small Vulkan
renderer on the BRUTAL C# framework. This stage is only about the look: there is no game yet.

## How to play

Double-click **Play.cmd**. It builds the game if anything changed (the first build takes about a minute), loads for
about 15 seconds, then opens the window. If something goes wrong, the black console window stays open and says what
to do.

- **Play low.cmd** (double-click it, or type `Play.cmd low`): the low quality setting, for when the graphics card is
  busy with something else. It renders at 1600x900 and scales up, marches the explosions at half resolution and uses
  fewer samples elsewhere. It runs at 60+ fps on this PC even while panning; normal does not always (see Speed below).

## Controls

| Key | What it does |
|---|---|
| W A S D or the arrow keys, or the mouse at a screen edge | move the camera |
| Q / E | rotate |
| Mouse wheel | zoom in and out |
| 1 / 2 / 3 | wide / medium / close view (the three comparison views) |
| Space | replay the big explosion |
| P | pause (the camera still moves) |
| [ / ] | slower / faster (0.25x, 0.5x, 1x, 2x) |
| M | sound on / off |
| - / = | sound quieter / louder (starts at 50%; remembered) |
| Esc | quit |

Sound starts at 50% volume, deliberately quiet; the = key turns it up (`WinterLine.exe --volume 70` or `--mute` from a
command line also work). The volume and mute are remembered in `%LOCALAPPDATA%\WinterLine\audio.txt`.

The window title shows the frame rate, the quality and whether time is paused. The explosions play in a loop: when
the last one has faded, the field is quiet for a second and the sequence starts again.

The window can be resized or maximised; the picture keeps its 16:9 shape (black bars fill the rest). Minimising it
pauses drawing.

## Speed (RTX 3060, 1920x1080, normal)

Measured with `WinterLine.exe --bench` while other programs (Wallpaper Engine and browsers) were using the graphics
card at about 35-40%. Average whole-frame rates: 54-76 fps with the camera still in the three views (wide is the
slowest), about 47 fps while panning, about 44 fps with eight big explosions at once (43 while panning). The slowest
1% of frames are slower: about 17-23 ms (44-57 fps) in the still views and up to 37 ms (27 fps) with eight
explosions. Low quality averages 60-127 fps in all of those (slowest 1%: 11-23 ms). Full tables are in the task 10
and final fix reports.

## Rebuilding the assets

Models, textures and explosions are all made by scripts (no downloaded game assets).

- **Explosions** (`assets\volumes\*.wlvol`, large, so not kept in git): `python tools/blender/build_volumes.py all --no-preview`
  (about 12 minutes; every preset: the stage 1 blast and smoke plus the task 6 set). The small blasts (grenade,
  autocannon, RPG, 81 mm mortar) are not files: the game simulates them at start-up (about 2-3 s) and keeps them in
  `E:\WinterLine-data\cache\dynamic` (delete that folder to make them again). It needs both a system Python 3 on PATH (the `python` command runs this script, which then drives
  Blender) and Blender 4.2 at `E:\Blender\4.2\blender.exe`.
- **Models** (`assets\models\*.glb`): the `tools\blender\build_*.py` scripts (trees, obstacles, trench kit, tank,
  soldiers), run with Blender; see the top of each script. The soldiers also need the CC0 Blender Studio Human Base
  Meshes bundle v1.4.1 unpacked on E: at `E:\WinterLine-data\downloads\human-base\unpacked\` (the body comes from it;
  it is not in git). Without it `build_soldier.py` cannot run; the soldier models already in `assets\models` still work.
- **Textures**: CC0 photos from Poly Haven plus noise textures from `tools\blender\build_textures.py`. Credits:
  `assets\CREDITS.md`.
- **Sound** (`assets\audio`): `bash tools/audio/stage_sources.sh` (converts the CC0 downloads kept in
  `E:\WinterLine-data\audio` to WAV), then `WinterLine.exe --build-sounds E:\WinterLine-data\audio\stage` (a few
  seconds). The balance is one table in `src\WinterLine\Audio\SoundTable.cs`. To hear a stretch of the scene without
  the window (and to measure it): `WinterLine.exe --audio-mix out.wav --from 0 --to 10 [--view wide]`, then
  `ffmpeg -i out.wav -af ebur128=peak=true -f null -`.

## For developers

- `dotnet test WinterLine.sln` runs the tests (no graphics card needed).
- `WinterLine.exe --capture out.png [--view wide|medium|extreme|...] [--time S]` renders one still offscreen.
  `--realtime S` writes out_0000.png... as a player sees it (real-time TAA, scene time moving, still camera);
  `--view soldiers` frames the animated squad (`soldiers_low`: the same from the lowest player pitch);
  `--soldiers 120` swaps the scripted squad for a crowd of that many (also with `--bench`), `--soldiers lineup` with
  `--view lineup` stands every kit variant in a row;
  `--focus X,Z,WIDTH[,YAW]` points the chosen view at ground point X,Z (WIDTH metres across, optionally from YAW
  degrees), e.g. to frame one ragdoll fall;
  `--animated off` leaves the squad out (the stage 1 scene, with its still soldiers);
  `--velocity off` makes TAA ignore motion vectors (stage 1 TAA, for comparison).
- `WinterLine.exe --smoke-test` runs the window code in a hidden window with scripted input, resizes and a minimise,
  and exits 0 when everything worked. It never shows a window.
- `WinterLine.exe --bench` prints frame times (300 frames per run).
- `powershell -ExecutionPolicy Bypass -File tools\make_review.ps1 [-Validate]` makes the comparison sheets and clips
  in `E:\WinterLine-data\review\<date>\`.
- Vulkan validation is **off unless asked for**, so a validation layer installed on this PC later cannot slow down or
  stop a normal Play run. Turn it on for one run with `--validate` (any mode: `--capture`, `--smoke-test`, `--bench`)
  or `WINTERLINE_VALIDATE=1`, and point `VK_LAYER_PATH` at Unreal 5.8's `Engine\Binaries\ThirdParty\Vulkan\Win64`
  (the layer used for this project). The start-up line then says `Vulkan validation: on (synchronization validation
  on, including shader accesses)`; any validation error makes the run exit 1. `make_review.ps1 -Validate` sets both.

## What is a stand-in (not the real thing yet)

- The battle is a script, not a fight: the squad, the tank (drives its ruts, aims, fires short bursts) and the troop
  carrier (moves off after the rushes) play the same moves every loop; no orders or AI yet. Vehicle ruts are the
  stage 1 ones (new ruts as vehicles drive come later).
- No missile or tracer trails (the white streaks in the reference pictures).
- No battle, no AI, no orders, no sound, no menus.
- The explosions are baked loops placed by hand; craters are dug before the blasts go off.
- One small map: a detailed 100 x 70 m patch inside coarser ground.

## Licence

The renderer uses BRUTAL (BRUTAL License v1.0, Copyright (c) 2024 Ahwoo Limited). This build is for local use only. If
it is ever given to players, the licence requires the copyright notice in the credits, the BRUTAL logo before gameplay
and `NOTICE.txt` shipped with the game (also noted in `assets\CREDITS.md`).
