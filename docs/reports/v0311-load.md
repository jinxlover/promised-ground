# v0.3.11, lane load: a shorter start

Branch `upstairs/v0311-load`. The owner: *"the game i checked it out is laggin and performing roughly, fix that in the next update"*. His start: 19 s before there was a window, then 121.6 s, then 31.0 s for Spectate.
**The game's window and picture were never run.** (The checker once started `Dirtside.exe` by mistake instead of the trial program, twice: it didn't know the argument, printed its usage and ended.) Times marked *measured* come from a small program outside the repo that did the same reading, unpacking and baking with the game's own code, the owner's v0.3.10 against this branch, while other agents built. What the card does was only read.

## What was wrong
| Where | What it cost | Why |
|---|---|---|
| **Bodies** | 22.7 and 27.9 s of one thread (measured), even from memory | The bounding spheres posed all 46,000 points of each first-person body through some 6,000 frames, one by one, and the bodies were loaded one after another |
| **Models' pictures** | 28 s in his log | One set at a time (three files on twelve threads), and each body's colour picture unpacked a second time, alone, for its brightness (6 to 7 s, measured) |
| **Smoke volumes** | most of the 38.6 s after the rays, and of the 14.3 s in Spectate | **His build has them raw: 1.3 GB read at every battle.** The public download has them packed (33 MB). Two or more read at once get 41 MB/s from his disk, one alone 71 |
| **Sounds** | 15 to 19 s before the card was even found | 803 files read first thing, on the main thread |
| **The disk** | | The game stands on a **USB hard disk** (WD Elements). Each small file costs about 8 ms whatever its size |

**Cold or not:** his 121.6 s was a cold read (it fits the disk's own speed). v0.3.8's 45.6 s was partly one. v0.3.1 on the same PC: 82.8 s, and 33.1 s four minutes later. Windows keeps the files: 664 MB came in 12.3 s, then in 0.3 s.
**Grown since v0.3.8:** models' pictures 514 to 664 MB, models 188 to 226, sounds 495 files to 803, clips 660 to 893; clips a soldier 136 to 187 (204 for a rifleman).

## What changed (same picture, nothing left out)
- **Spheres** (`Crowd/BodySpan.cs`): many points at once. Compared with the old sums on 61 kinds: no difference (for six of the eight first-person bodies only their first 40 clips).
- **Bodies** made beside the land (`CrowdAhead`). A clip is read once. Bodies with the same poses share them: 221 MB instead of 593, here and on the card.
- **Pictures** unpacked on every thread while the main one sends them, four sets a submit (`PicturesAhead`, `MeshPass.LoadSets`). Own PNG reader (`PngFast`), twice as fast as stb: the same pixels on all 930 pictures; what it doesn't know goes to stb.
- **Kept on the card between battles:** materials and models' sets (`Gfx/CardKeep.cs`). What the new battle didn't ask for goes once it stands, or sooner if memory runs short.
- **Files** (`AssetFiles`): one at a time, and one thread reads ahead in the order of the last start (`%LOCALAPPDATA%\Promised Ground\read order.txt`). Sounds load beside the rest.
- **Slow drive:** when the game's drive gave under 120 MB/s for more than 6 s, isn't the cache's drive, and 15 GB stay free, **one copy of the files (1.4 GB) is written to the cache folder** 20 s after the first picture, slowly. The next start reads that. Each file counts only with the same size, date and checksum. It is written through one buffer, so it leaves nothing for the memory's tidying while somebody plays (2 MB of new memory for 1.4 GB, measured; the first version made 1.4 GB). A half-written one goes at the next start; one another copy of the game is writing, or has locked, stays. Tried: damaged, cut off, changed, nonsense, locked: each time the game's own file is read. Files that didn't change in an update still count.
- **`tools/publish_play.py` packs the volumes** (new `--pack-volumes`, no card): the owner's build is 1.6 GB smaller. Packed once into `E:/Dirtside-data/cache/volumes-packed`.
- **The log:** one line a picture, `Loading the picture: 12.3 s: land and sky .., materials .., bodies .., bodies' pictures .., ...`, then what was read, from where, and how many sets were still on the card.

## Measured, without the card
| | v0.3.10 | now |
|---|---|---|
| From memory, all steps | 44.9 s (checked again: 42.6) | 8.9 s, later runs 6.8 to 8.6 (checked again: 8.2, 7.7) |
| The PC's memory at most | 6.5 GB | 4.0 GB |
| of it 61 bodies | 27.9 s | 2.6 s |
| of it 60 sets and their brightness | 11.7 s | 1.4 s |
| Partly cold / cold | 68.7 s (volumes already in memory) | 11.9 s cold, and 7.7 s more for the sounds |
Sending to the card, rays and pipelines come on top, so his start will be longer than this. The new log line will say.

## Files other lanes may touch
`Render/MeshPass.cs`, `Gfx/GpuContext.cs` (2 lines), `Crowd/CrowdPass.cs`, `CrowdPart.cs`, `CrowdKind.cs`, `CrowdPaint.cs`, `Ground/GroundPass.cs` (3 lines), `Flight/AirPart.cs`, `AirPass.cs`, `Effects/LiveVolumes.cs`, `Play/PlayApp.cs` (6 small places), `Play/Picture.cs`, `Live/LiveRun.cs`. A trial merge with the six other v0311 branches as committed had no conflict.

## Open
- **Never run.** The one crash check should do: start, menu, Spectate, back, a war, quit; and once change the graphics quality.
- The owner's first start of v0.3.11 is still a cold one, and writes the copy. Is 1.4 GB on C: fine with him? (125 GB free.) It is made only for a game on a slow drive.
- If that first start reads faster than the sounds come, the battle waits for them (7.7 s in the cold trial, before they were let go as soon as the picture stands). The window says "Loading the sounds" meanwhile, and the log has a line. Letting the menu come without them is possible, but the line of `PlayApp.Work` that uses `_sound` lies beside one lane frame changed: do it after the merge.
- **The copy is never made by the crash check** (scripts don't make one): only the owner's own first start tries it inside the game.
- `tools/publish_play.py` wasn't run. The owner's build now has only the nine volumes a battle uses (as the public download): the old film modes run from the repo only.
- Volumes are still unpacked for every battle (1 to 2 s). Keeping them on the card is easy, **but lane card's `VolumeAsset.TakeBlocks` gives its data away once:** it must keep it first.
- The menu still waits for the battle behind it, as before.

## For DEV_NOTES
- The owner's game stands on a USB hard disk: never read several files at once there; read big files through `AssetFiles.Read`, long ones in `AssetFiles.Turn`.
- `Loading the picture:` in the log says where a start's time went. Time your own step with `LoadTimes.Lap("name")` on the main thread.
- A pass that needs models' pictures calls `MeshPass.LoadSets` for all of them first; `Resolve` alone loads one set at a time.
- MeshPass no longer destroys its textures: it gives them to `GpuContext.Kept`. Whoever makes a picture calls `Kept.Clear()` when it stands.
- `AnimClip`s and a `CrowdKind`'s `Rows` are shared between kinds: never write to one.
- Pixels of `TextureLoad.Decode` may come from `PixelRoom`: give them back only when nobody reads them any more.
- In a cold trial read a checkout nobody has opened lately: a second run reads from memory.
