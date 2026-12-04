# Playable build: the WINDOW part

**State: done.** Branch `play/window`, copy `E:\Dirtside-data\wt\play-window`. Start it with `Dirtside.exe --play` (from a Release build). Pictures of the window's own frames: `docs/reports/play-window/`.

## Contract changes (all in `PlayPart.cs`, nothing in `Orders.cs`)
- **One unit on the window: points.** `PlayInput.Mouse`, `Ground`, `Pick` and everything in `IUi` mean the same (x, y). No part converts.
- `Pick` gives the body's **`Id`** (living bodies only).
- `PlayContext.Live` can be set: the picture is made again when the player changes the graphics. Ask `c.Live` each time, don't keep it.
- `IPlayPart.Keys` (optional): what your keys do, for the menu's page "How to play".

## What works
- **Loop.** Ticks at 1/4, 1/2, 1, 2, 4x or paused, frames between ticks. The next tick is worked out while the card draws. A PC that can't keep up plays slower; it never jumps. Parts run only between steps.
- **Camera.** WASD, arrows, edges, Q/E, wheel towards the cursor, middle drag (Alt: turn and tilt), Home to where the fighting is. 12 m to 1,100 m.
- **Interface.** `IUi` in full, drawn at the window's own resolution. This Stb has **no TrueType functions**, so `Font.cs` reads a Windows font (Bahnschrift) itself at run time; nothing is copied into the project.
- **Menu, top line, the three endings** (trench fallen, every bug dead, bugs going home). Settings are kept in `%LOCALAPPDATA%\Dirtside\play.json`.
- **Sound** from what happens in the battle: rifles, machine guns, rockets, mortars, howitzers, blasts by size, falling earth, hits, wind. Later and duller with distance. **The bugs are silent.** There are no sci-fi weapon sounds yet; these are WinterLine's.
- **Trouble.** A message box in plain words, and `dirtside-log.txt` next to the program. Changed numbers a battle can't use: it says so and plays with the game's own.

## Changed outside `Play/`
- `ShaderLoader` keeps compiled shaders in `%LOCALAPPDATA%\Dirtside\shaders`, by their contents. Loading a battle fell from 33 to 87 s (busy PC) to 8 to 10 s. The first start ever still takes about half a minute and says so.
- `Swapchain` can be drawn into; `Mixer` and `LiveAudio` take sounds as they happen; `LiveRun.Make` is shared; `BattleSim.End` (new file) tells how a battle stands.

## Proved
`Dirtside --play-smoke <folder>`: hidden window, no speaker, its own settings file. Scripts mouse and keys through menu, new battle, camera, picking, pause, speeds, a test panel, graphics, resize, minimise, a battle to its end, "Again", quit. **64 checks, none wrong, also with Vulkan validation on (synchronisation included).** 33 sound and command tests pass.

## Not seen, only the user's first start can show it
- The real window: it was never shown, so real mouse and keys, full screen, the message box and the sound in a real speaker are untested.
- Only two endings' words were not triggered by the script (trench fallen, every bug dead).

## Known limits
- Resizing keeps the old picture, scaled to fill the window, until Graphics, "Use these".
- Changing graphics loses blood and pieces on the ground.
- Close inside several smoke clouds the frame rate fell to about 20 at 1600x900 (the PC was busy, so not a measurement). "Low" or less sharpness helps.
- Without ORDERS merged, a stand-in takes orders and does nothing.
