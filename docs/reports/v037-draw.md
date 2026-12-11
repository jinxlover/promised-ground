# v0.3.7 draw track: report

Branch `track/v037-draw`, worktree `E:/Dirtside-data/wt/v037-draw`. Plan: `E:/Dirtside-data/v037-prep/plan-v037-draw.md`.
Fixes only: the same picture, cheaper; the stand-in heap replaced by real models.

| Item | What was done |
|---|---|
| F20 trench LOD1 | `build_trenchkit.py` writes a LOD1 for each wall module: the same boards (same random numbers) as plain boxes, a 6-sided stake. 1,750 -> 282 triangles a metre. LOD0 byte for byte as shipped. |
| F21 glow | The crack glow is its own 256x256 picture (`LandMap.Glow`, `GlowVersion`; `LandMapGpu.Glow`, set 1 binding 8 `glowMap`). A building finishing or falling sends 64 KB, not 22 MB, and no longer rebuilds the land map's mips or touches the minimap. |
| F22 one cull | `MeshPass.Prepare` walks the instances once: level, fade, camera cull, written once by level; the prepass and colour pass draw those ranges. A cascade gathers its own in one walk, only when it is drawn. Spheres kept with the instances. |
| F27 mosaic | Cause found: a 2x2-shaded tile's derivatives span two pixels, so it took a blurrier texture level and faded detail early. `ground.frag` divides them by the fragment's size (`dFdx(gl_FragCoord)`) and biases its plain reads, so both rates match. Full rate is unchanged (size 1). No new number. |
| F32 loads | Trucks' beds stack the good's own models; bugs carry bug-side forms (`bugload_*.glb`: sap pods, ore packed in paste; `tools/blender/build_bugloads.py`); a battle's "ammunition" is our cartridge box. `Heap()` is kept only as the fallback for a load with no model at all (a missing file, the developer's worlds). |
| F33 vehicle LOD2 | `vehicle_kit.lod2` (and `build_ox.py`): a 270-640 triangle far level (the far level thinned) for hulls, damaged hulls, wrecks, and the pieces whose far level is over 1,000 (Ox and howitzer turrets, Thatch hood, Sower rack). All five builders re-run: LOD0, LOD1 and every texture came out byte for byte as shipped (hashes); only the LOD2 is new. The builders rewrite four `*.vehicle.json` sidecars that had been hand-edited since: restored to the shipped ones. |
| F41 bytes | Particle events and ground patches are sent as written, not whole every frame; the crowd sends each view's used list only; MeshPass sends each pass's new bytes once. |
| F42 spheres | Dumped on the CPU (`scratch/draw/gunner_bounds2.txt`): no bad skin weight; the 18 m comes from the corrupt `killed_tunnel_furrow` clip (root jumps 95 m in a frame; ragdolls' F02 re-bake). Culling now uses a sphere per clip played (walk/idle ~1.2 m), not one round every clip. |
| F43 kept kinds | `CrowdKind.Load` keeps what it baked between battles (static, by kind and folder); only the card's copies are made again. Freed on exit. Log line: "N of M kinds kept from the last battle". A load that throws is not kept (tried again next battle). A stand-in the loader makes for a missing or broken file is kept with the lines its load wrote, and a battle that reuses it writes them again, so "BROKEN FILE" / "MISSING FILE" show in every battle's log. |
| F44 | Not done: the plan says only after a look shows a pop at 120-155 m. |

## Review fixes
- F43 log: kept stand-ins went quiet in the log from the second battle. Now their load lines are written again (`CrowdKind.Kept`).
- F33 bounds: Blender's thinning put some LOD2 corners outside the model (Thatch +0.4 m, Ox wreck 0.7 m below). `vehicle_kit.lod2` now holds every LOD2 vertex inside the far level's bounds. All five builders re-run: LOD0, LOD1 and every texture identical to before (hashes); LOD2 triangle counts unchanged, and no LOD2 now reaches past its LOD0 (was up to 0.72 m). The four hand-edited `*.vehicle.json` sidecars the builders rewrite were restored again. `check_assets.py`: the same 64 old failures, none new.
- F22 room: the instance buffer is sized for 7 lists a frame (camera, 4 cascades, and the prepass and colour pass gathering again if the picture moves between Prepare and Record), not 6, so nothing can be dropped.
- F27: kept as built, not changed. Reason: the mosaic's main cause was the fades (a 2x2 tile measured twice the ground a pixel, so its middle detail was nearly gone while its neighbour's was half there); that is gone. The extra level bias only matters for the noise reads, where the finest detail is already faded at the switch. A dithered soft band would add a 16 px checker of its own. **If e14 still shows squares, the soft band is owed.**

## View.cs / WarView.cs / SideView.cs
Not touched.

## Outside the track's files
- `tools/blender/common.py` (export name check allows LOD2), `tools/blender/check_assets.py` (LOD2 allowed for these vehicles), `tools/release_needs.txt` (the bug loads): one small hunk each.
- `CrowdPart.cs`: the load lines (185-240), `CarryGood` (3 lines: the good, not the item number), `Carry` and the new `Stack`. Nothing near the get-up lines.

## Checks run (no game run)
- `check_assets.py`: 224 checked, 64 failing, the same 64 as before the track (old rules: UV area, the 3,000 default budget, goods without UVs); the 6 bug loads pass.
- Rebuilt models compared with the shipped ones per level (`E:/Dirtside-data/v037-prep/scratch/draw/glbinfo.py`).
- The Blender work files in `E:/Dirtside-data/blender` (truck, ox, plough, thatch, howitzer tank) were saved again by the builders.

## For the lead
- Capture: e14-like far ground by day (no square mosaic); a trench at 60 m and 300 m (LOD1 planks, no gaps between modules); a Basket bug carrying (sap pods or ore in paste, no boxes); a vehicle or wreck far off; bytes a frame and the meshes pass at wide views; the log's "N of M kinds kept from the last battle" and "picture made in" for the second battle.
- Crash check: menu battle, then a war, back to the menu and a second war (kinds kept and reused); a building of ours finishing or falling (glow picture sent); panning so the cascades redraw; save and load.
- F42: the gunner's 18 m reach is the corrupt `killed_tunnel_furrow` clip (ragdolls' F02 re-bake); after their join, "reaches" in the log should drop. Nothing to fix in the soldier build.

## Build
`dotnet build Dirtside.sln -c Release`: 0 errors. All 221 shaders compile on the processor (scratch tool, broken once on purpose: caught).
