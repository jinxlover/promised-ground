# v0.1.2 cutaway (wave 3): seeing inside buildings

Branch `track/v012-cutaway`, worktree `E:/Dirtside-data/wt/v012-cutaway`, cut from `v012` after the wave 2 join (a6a82cd). Done.

## Done (B17 3.5 and the owner's decisions)
- **One model per building, cut by a height.** `PlaceInstance` grows one vec4 `Cut` (x the height in the model's own metres, y the dithered band, z 1 cut; all 0 = whole, so every older instance stays whole). Its twin is `iCut` at location 11 in `place_common.glsl`; `PlacePass.InstanceVectors` lays out the attributes from the struct's size. `placeCutAway` drops everything above the height in a thin band dithered on a 4x4 grid, in the prepass, velocity and colour passes alike (push `misc.w` 1). The shadow cascades push 0: **shadows keep the whole building**, so the rooms stay in the shade of their upper floors. The place pipelines were already no-cull for every instance, so cut walls show their inner faces; with a cut on, the **back faces (looking down into the wall's thickness) draw dark**: solid wall tops.
- **When it cuts** (`Places/CutAway.cs`, `Places/PlacesPart.Cut.cs`): camera nearer than `interface.json cutaway.from` (140 m) to the building, **in sight now** (ours always; a bug building only where `WatchedAt` is true and `BuildingNow.Known && !LastSeen`: **never in fog**), and **our men inside** (bodies of ours with `Where` 6 in it, or `BuildingNow.Inside` on ours) **or picked** (the chosen building, or under the mouse with Alt). The cut sits `cutaway.above` (2.2 m) over the highest floor with our men (the ground floor when only picked), never into the floor above, eased over `cutaway.ease` (0.3 s). Ruins are open: never cut. A Warren's crown mist and vent glow stop while it is cut.
- **Floor up / Floor down** (C0's deeds, PageUp / PageDown): `CutAwayKeys` (a play part) steps the cut while a building is chosen, from the ground floor to the whole building; a new choice starts again where it would sit.
- **Men and bugs inside draw at their floor**: a body with `Where` 6 is drawn at the building's foot + its `Lift`, upright, and is **not drawn when above the cut** (`CutAway.Room`, a small hook in `Crowd/CrowdPart.cs`).
- **The flag** (`our_flag`, warrenart's model) hangs from every flag point of the rooms file (top hole or windows, rod turned along `out`) while `BuildingNow.Flag`.
- **Eggs and young** (`warren_eggs`, `warren_young`) at the rooms file's egg points, whole, or their `_broken` pieces once their bit is in `BuildingNow.EggsGone`.
- **The Hive's heart** at `heart.at` in its chamber: whole, hurt, torn, dead by the Hive's health.
- Pieces are cut with their building; their kept shadows are redrawn only when what stands in the rooms changes. Until rooms W4 lands `Flag`, `EggsGone` and `Where` 6 are 0: the eggs stand whole, no flag, nobody in rooms; the cut still works for a picked building.
- The bunker's roof piece is untouched. `data/interface.json` gains `cutaway` {from, ease, above, band} (`InterfaceData.Cutaway`).

## Checks (`CutAwayTests`, each run with `run.py --max 3`, each seen failing once: all four broken together, all four failed)
- `TheCutHeightEasesAndClamps`: eases all the way in 0.3 s, never jumps in a frame, never outside 0..top, never into the floor above; NaN and infinity safe. Broken: the ease factor.
- `ABuildingInFogNeverCuts`: not watched never cuts, whatever else; close, ours or picked cuts; far or ruin doesn't. Broken: `Shows` ignoring sight.
- `ThePlaceInstanceMatchesItsShaderTwinAndTheShadersCompile`: one vec4 field per `in vec4 i*` from location 6 in order, size agrees; the five place shaders compile (no GPU). Broken: the `iCut` line taken out.
- `AskingForABodyInARoomAllocatesNothing`: 200,000 body lookups, eases and instances allocate nothing. Broken: an allocation in `Room`.
- Release build: no new warnings.

## For the join and later tracks
- **View.cs**: not changed.
- **`Crowd/CrowdPart.cs`** (kills owns it in W3): three small lines marked `cutaway W3` (Slot fields `InRoom/RoomOf/RoomLift`, the floor height in `Stand`, the skip in `PlaceOne`). Keep them when joining.
- **Contract for rooms W4:** a body in a room has `Where` 6, `Within` = the building's Number, `Lift` = his floor's height above the building's foot (the rooms file's floor, times the model's size: 1 for every model today). Fill `BuildingNow.Flag`, `EggsGone`, `Inside`; keep `Known`/`LastSeen` for bug buildings.
- `BuildingNow.Cut` is not filled: the rules can't know what the picture cuts. The picture's answer is `CutAway.IsCut(number)` (main thread); rooms or rts-ui may use it for labels.
- `Render/MeshPass.cs` needed no change (the places have their own pass).
- No human clips needed by this track.

## Could not do here
- Bolts, blood and burns landing on the floors inside (B17 3.5 "Inside") are the rules' and the effects' (rooms W4 with lasers and gore): the picture draws them where they land.
- The heart has no health of its own yet (it follows the Hive's); rooms W4 may give it one.

## Please try (owner)
1. Pick one of our Blocks or works close up: it opens to the ground floor; PageUp shows each floor above, then the whole building; PageDown goes back down.
2. Hold Alt and move the mouse over a building close up: it opens under the mouse.
3. Pull the camera out past about 140 m: the building closes again, smoothly.
4. A Warren in fog never opens; one our men can see opens when picked.
5. Once rooms are in: send a squad into a Warren; the cut follows them up, the eggs break as they clear the bottom rooms, the flag hangs when it is secured.

## Questions for the owner
1. Alt with the mouse over a building opens it too (the plan's wording); your words were "our men inside or the building picked". Keep Alt, or only a click?
2. The flag hangs from every flag point the Warren's model has (its top and windows). One flag, or all?
3. The heart shows hurt, torn and dead by the Hive's own health. Should it have its own?

## Review (wave 3)
- **Fixed, a real bug:** the rules' buildings were never copied. The quarter-second throttle did `Tick - _cutCopied < 5` with `_cutCopied = long.MinValue` meaning "copy now"; that subtraction wraps, so it always skipped. Result: no Warren was ever "watched" (so none could be cut), and the flag and the broken eggs would never show once rooms W4 fills them. Now `CutAway.CopyDue` (copy at once after the table is made, then every 5 ticks, and again if the clock goes back). Check added in `ABuildingInFogNeverCuts`; seen failing with the old sum, passing with the fix.
- **Fixed, speed:** the eggs, young and the Hive's heart were drawn (with shadows) in every Warren on the map all the time, behind closed walls. Now only within `cutaway.from` of the camera, where a cut can show them. The flag hangs outside and is always drawn.
- Checked and fine: the instance struct and its shader twin (location 11), shaders' cut test only in fragment stages, shadows push `misc.w` 0 (whole), prepass and colour use the same dither, PageUp/PageDown not taken by anything else, `CutAwayKeys` picked up by the play-part scan, id spaces (PlaceView.Id = BuildingNow.Number = BodyView.Within), second Warren model and its rooms file chosen the same way, all piece models exist, no player text added.
- Left as is: a building that falls is marked open until the places change; ruins are not rebuilt today, so it can't show.
