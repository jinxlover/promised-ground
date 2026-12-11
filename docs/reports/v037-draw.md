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
| F33 vehicle LOD2 | `vehicle_kit.lod2` (and `build_ox.py`): a ~360-500 triangle far level for hulls, damaged hulls and wrecks; re-exported. LOD0/LOD1 and textures unchanged (checked). |
| F41 bytes | Particle events and ground patches are sent as written, not whole every frame; the crowd sends each view's used list only; MeshPass sends each pass's new bytes once. |
| F42 spheres | Dumped on the CPU (`scratch/draw/gunner_bounds2.txt`): no bad skin weight; the 18 m comes from the corrupt `killed_tunnel_furrow` clip (root jumps 95 m in a frame; ragdolls' F02 re-bake). Culling now uses a sphere per clip played (walk/idle ~1.2 m), not one round every clip. |
| F43 kept kinds | `CrowdKind.Load` keeps what it baked between battles (static, by kind and folder); only the card's copies are made again. Freed on exit. Log line: "N of M kinds kept from the last battle". |
| F44 | Not done: the plan says only after a look shows a pop at 120-155 m. |

## View.cs / WarView.cs / SideView.cs
Not touched.

## Outside the track's files
- `tools/blender/common.py` (export name check allows LOD2), `tools/blender/check_assets.py` (LOD2 allowed for these vehicles), `tools/release_needs.txt` (the bug loads): one small hunk each.
- `CrowdPart.cs`: the load lines (185-240), `CarryGood` (3 lines: the good, not the item number), `Carry` and the new `Stack`. Nothing near the get-up lines.

## Build
`dotnet build Dirtside.sln -c Release`: 0 errors. All 221 shaders compile on the processor (scratch tool, broken once on purpose: caught).
