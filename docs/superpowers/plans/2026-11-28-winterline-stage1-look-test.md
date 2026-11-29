# Winter Line Stage 1 (Look Test) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A patch of winter trench running in BRUTAL, with one tank, a few soldiers, a looping volumetric explosion and a smoke cloud, shown to the user side by side with Defilade at three zoom levels.

**Architecture:** A C# app owns a small Vulkan renderer (dynamic rendering, HDR, one sun) that draws either to a window or offscreen to PNG. All assets come from scripted headless Blender: meshes as `.glb`, smoke and fire simulations as `.wlvol` voxel sequences that the game ray-marches. Maths that can be wrong without looking wrong (camera, terrain height, file parsing) is unit tested; the picture is judged from captured sheets.

**Tech Stack:** .NET 10, BRUTAL NuGet packages, Vulkan 1.3, GLSL compiled with ShaderC, Blender 4.2.16 (Mantaflow, bundled pyopenvdb 11 and numpy), xUnit, ffmpeg (installed).

**Spec:** `docs/2026-11-28-winterline-design.md` (read it with this plan).

## Global Constraints

- Project root: `C:\Users\Comrade Worldpeace\Desktop\AI STUFF\Games\WinterLine`. Keep it under about 5 GB.
- Large caches, sim output, Blender work files and reference images: `E:\WinterLine-data\` (up to about 30 GB). Never in the project.
- Never put Defilade assets, textures, sounds, logo or name into the project or the game. Reference images are for looking at and for comparison sheets only; sheets live on E:.
- Local use only: no publishing, no git remote, no push. Local git commits are part of this plan.
- Ask the user before every download, naming each file, its source and its size. This includes NuGet restores.
- CC0 first; free attribution licences are acceptable and recorded in `assets\CREDITS.md`. Nothing bought, no ripped assets, no paid generation.
- Check `Desktop\AI STUFF\Tools` before making an asset from code.
- Test invisibly and muted: capture runs use no window. Open a window only when the user asks to try it; close only what you opened.
- Before a simulation bake or long render, check GPU use with `nvidia-smi`. Every long command gets a timeout.
- Look beats speed. Normal setting targets 60 fps at 1920x1080 on the RTX 3060; every sheet is labelled with setting and measured fps.
- Package versions: `Ahwoo.Brutal.Core` 2026.10.4, `.Glfw` 2026.10.5, `.Vulkan` / `.Vulkan.Abstractions` / `.Vulkan.Vma` / `.ShaderC` 2026.10.3, `.Memory` / `.Numerics` / `.Strings` / `.Collections` 2026.10.2. `Ahwoo.Brutal.Gltf` and `.Stb`: newest version compatible with these.
- API reference: the BRUTAL source at `E:\WinterLine-data\ref\BRUTAL` (commit `c4c62f5`, downloaded with the user's OK), starting at `samples\Demo\DemoVulkan.cs` (window, device, swapchain, VMA buffer, ShaderC). Read the real signatures; do not guess them. Its readme says project files are not there yet, so the app builds against the NuGet packages.
- BRUTAL License v1.0 (`LICENSE.txt` there): a product **distributed to end users** must show the copyright notice in credits, show the BRUTAL logo before gameplay and ship `NOTICE.txt`. This slice is local only. Record these duties in `assets\CREDITS.md` so they are not missed if that ever changes.
- World units are metres, Y up. Patch size for stage 1: 100 x 70 m.
- Never report "matches 1:1". Show the sheets and say what still differs.
- Stage 1 ends after one pass and at most two rounds of fixes, then stop for the user.

## Review Focus

1. Camera at either zoom limit or at steep angles: no clipping into ground or trees, no shadow popping or swimming (Tasks 2, 4).
2. Camera inside or edge-on to an explosion volume: no box edges, hard slices or banding (Task 8).
3. Explosion loop restarting: no visible snap, and two copies side by side do not read as clones (Task 8).
4. Missing or damaged asset file: the app names the file and exits cleanly instead of crashing in the driver (Tasks 5, 7).
5. Window resized, minimised or alt-tabbed: it keeps running and recovers (Task 10).

## File Structure

```
src/WinterLine/            app
  Program.cs               command line: window or --capture
  Gfx/                     GpuContext, Frame targets, pipelines, uploads, readback
  Render/                  TerrainPass, MeshPass, ShadowPass, PostPass, VolumePass, ParticlePass
  Scene/                   OrbitCamera, Terrain, LookTestScene
  Assets/                  GlbLoader, VolumeFile, TextureLoad
  shaders/                 GLSL
tests/WinterLine.Tests/    xUnit, no GPU needed
tools/blender/             build_*.py, bake_blast.py, export_wlvol.py, check_assets.py
tools/sheets.py            makes comparison sheets with ffmpeg
assets/                    built .glb, textures, .wlvol, CREDITS.md
art/                       STYLE_ANCHOR.png (only after approval)
```

---

### Task 1: Scaffold and offscreen render to PNG

**Files:** Create `WinterLine.sln`, `src/WinterLine/{WinterLine.csproj,Program.cs}`, `src/WinterLine/Gfx/{GpuContext.cs,OffscreenTarget.cs,PngWriter.cs}`, `tests/WinterLine.Tests/{WinterLine.Tests.csproj,CliTests.cs}`, `.gitignore`.

**Interfaces:**
- Produces: `record CaptureOptions(string OutPath, int Width, int Height, string View, float TimeSeconds, string Quality)`; `static CaptureOptions? Cli.ParseCapture(string[] args)`; `GpuContext.CreateHeadless()`; `OffscreenTarget.ReadRgba8() : byte[]`.

- [ ] **Step 1: List the NuGet packages (including native sub-packages and xUnit) with sizes, and ask the user to approve the restore.** Do not restore before a yes.
- [ ] **Step 2: `git init`; ignore `bin/`, `obj/`, `*.blend1`.**
- [ ] **Step 3: Write failing tests** in `CliTests.cs`:

```csharp
[Fact] public void Capture_defaults() {
    var o = Cli.ParseCapture(["--capture", "a.png"])!;
    Assert.Equal((1920, 1080, "wide", 0f, "normal"), (o.Width, o.Height, o.View, o.TimeSeconds, o.Quality));
}
[Fact] public void No_capture_flag_means_window() => Assert.Null(Cli.ParseCapture([]));
```

- [ ] **Step 4: `dotnet test`** — expect FAIL (types missing).
- [ ] **Step 5: Implement** the parser, a headless Vulkan 1.3 device (validation layers on when installed) and an offscreen clear to RGB (40, 60, 90), read back and saved as PNG.
- [ ] **Step 6: Verify:** `dotnet test` passes; `dotnet run --project src/WinterLine -- --capture E:\WinterLine-data\out\t1.png` writes a 1920x1080 image of that colour, opens no window and prints no validation errors. Look at the image.
- [ ] **Step 7: Commit** `feat: headless BRUTAL renderer writes a PNG`.

### Task 2: Camera, terrain shape and reference sheets

**Files:** Create `Scene/OrbitCamera.cs`, `Scene/Terrain.cs`, `Render/TerrainPass.cs`, `shaders/terrain.{vert,frag}`, `tools/sheets.py`, `tests/.../{CameraTests.cs,TerrainTests.cs}`.

**Interfaces:**
- Produces: `OrbitCamera { Vector3 Focus; float YawDeg; float PitchDeg; float ViewWidthMetres; void Zoom(float factor); Matrix4x4 ViewProj(float aspect); Vector3 Position(float aspect); static OrbitCamera Preset(string view) }` with presets `wide` (90 m), `medium` (40 m), `extreme` (12 m); vertical FOV 18°, pitch 40°.
- Produces: `Terrain.Generate(int seed) : Terrain`; `float Height(float x, float z)`; `Vector4 Masks(float x, float z)` (r=trench mud, g=wheel rut, b=crater/scorch, a=furrow strength); `void AddCrater(Vector2 centre, float radius)`.

- [ ] **Step 1: Failing tests:** zoom clamps to `[12, 150]`; `Position(16f/9).Y >= Terrain.Height + 3` at both limits with pitch clamped to `[25, 65]`; the same seed gives equal heights; height at the trench centreline is 1.4–2.0 m below the ground 3 m to either side; `AddCrater((0,0), 3)` lowers the centre by at least 0.5 m and raises a rim.
- [ ] **Step 2: Run, expect FAIL.**
- [ ] **Step 3: Implement.** Trench: a spline with zig-zag traverses and steep walls. Grid no coarser than 0.25 m, finer around the trench. Draw with flat sun shading for now.
- [ ] **Step 4: Run tests, expect PASS.**
- [ ] **Step 5: Reference images.** Ask the user to approve downloading Steam screenshot 1 and screenshot 3 (1920x1080 JPG, state sizes from a HEAD request) to `E:\WinterLine-data\reference\`; for the extreme view, ask to save one frame of the third description clip there. `tools/sheets.py --ref X --ours Y --label "view | quality | fps" --out Z` makes a labelled side-by-side PNG.
- [ ] **Step 6: Match camera.** Capture `wide`, compare angle, framing and trench placement against screenshot 1, adjust presets. Look at the sheet.
- [ ] **Step 7: Commit** `feat: camera, trench terrain, comparison sheets`.

### Task 3: Snow, mud and ground detail

**Files:** Modify `shaders/terrain.frag`, `Render/TerrainPass.cs`; create `Assets/TextureLoad.cs`, `assets/textures/`, `assets/CREDITS.md`.

**Interfaces:** Consumes `Terrain.Masks`. Produces `Texture TextureLoad.FromFile(GpuContext, string path, bool srgb)` (mipmapped, anisotropic).

- [ ] **Step 1:** Pick CC0 snow, snow-with-soil, mud and trench-wall-wood sets (Poly Haven first). List files and sizes; ask before downloading.
- [ ] **Step 2:** Implement material blending driven by masks plus slope: furrow rows with dirt specks about 1.2 m apart, ruts, wet dark trench cut with a broken snow lip, dirt thrown around craters, small snow sparkle, no visible tiling at `wide`.
- [ ] **Step 3: Verify:** capture all three views and make sheets. At `extreme`, texture detail stays sharp (at least 256 texels per metre) and the trench wall has real geometry, not only a picture.
- [ ] **Step 4: Commit** `feat: snow and trench materials`.

### Task 4: Light, shadows and film look

**Files:** Create `Render/{ShadowPass,PostPass}.cs`, `shaders/{shadow.vert,lighting.glsl,ssao.comp,bloom.comp,dof.comp,taa.comp,grade.frag}`, `tests/.../ShadowCascadeTests.cs`.

**Interfaces:** Produces `struct SunLight { Vector3 Direction; Vector3 Colour; Vector3 SkyColour; }`; `static Matrix4x4[] ShadowCascades.Fit(OrbitCamera cam, float aspect, SunLight sun, int count)`; `lighting.glsl` function `vec3 shade(Surface s, vec3 worldPos)` used by every lit pass; HDR scene colour plus depth for later passes.

- [ ] **Step 1: Failing tests:** 4 cascades cover every corner of the view at all three presets; moving the camera focus by 0.01 m shifts each cascade only by whole shadow texels.
- [ ] **Step 2: Run, expect FAIL.**
- [ ] **Step 3: Implement:** low warm sun (about 18° elevation, long shadows toward screen lower right as in the reference), cool sky fill, soft shadows, SSAO, physically based shading, bloom, filmic tone map with a muted grade, temporal anti-aliasing, depth of field that is off at `wide` and visible at `extreme`.
- [ ] **Step 4: Verify:** tests pass; sheets for three views; a 5 s camera pan captured as frames and joined with ffmpeg shows no shadow swimming.
- [ ] **Step 5: Commit** `feat: sun, shadows and grade`.

### Task 5: Asset pipeline and scenery

**Files:** Create `tools/blender/{common.py,build_trees.py,build_obstacles.py,build_trenchkit.py,check_assets.py}`, `Assets/GlbLoader.cs`, `Render/MeshPass.cs`, `shaders/mesh.{vert,frag}`, `Scene/LookTestScene.cs`, `tests/.../GlbLoaderTests.cs`.

**Interfaces:**
- Produces: `Model GlbLoader.Load(string path)` (throws `AssetException(path, reason)`); `MeshPass.Draw(Model, ReadOnlySpan<Matrix4x4> instances)`; `LookTestScene.Build(Terrain, int seed)` returning placed instances; Blender `common.export_glb(objects, path, max_tris)`.
- Node names: `LOD0`, `LOD1`.

- [ ] **Step 1: Failing tests:** missing file and truncated file each throw `AssetException` whose message contains the path; a one-triangle fixture `.glb` loads with 3 vertices.
- [ ] **Step 2: Run, expect FAIL.**
- [ ] **Step 3: Implement loader and instanced pass** (alpha-tested twigs, shadow casting). `Program` prints an `AssetException` and exits with code 2.
- [ ] **Step 4: Build in Blender:** at least 4 frosted bare tree variants, 3 bushes, tank traps, barbed wire coils, trench wall boards and sandbags, power pole with wires, debris and snow clumps. Budgets: tree LOD0 up to 60k triangles; small props up to 3k.
- [ ] **Step 5: `check_assets.py`** fails on triangle budget, loose vertices, non-unit scale or missing normals and UVs. Run it: expect all pass.
- [ ] **Step 6: Verify:** sheets for three views; the tree line should read like the reference's right side.
- [ ] **Step 7: Commit** `feat: Blender scenery pipeline`.

### Task 6: Tank and soldiers

**Files:** Create `tools/blender/{build_tank.py,build_soldier.py}`; source `.blend` files on E:; modify `LookTestScene.cs`.

**Interfaces:** Consumes `common.export_glb`. Produces `tank.glb` (nodes `Hull`, `Turret`, `Gun`, `TrackL`, `TrackR`) and `soldier_<pose>.glb` for poses `run`, `kneel_aim`, `prone`, `crouch_walk`.

- [ ] **Step 1:** Check `Desktop\AI STUFF\Tools` and CC0 sources for a base human and vehicle parts. List candidates with licence and size; ask before downloading.
- [ ] **Step 2:** Build an invented-design tracked fighting vehicle, up to 80k triangles, with 2K textures and snow and grime.
- [ ] **Step 3:** Build one soldier with winter-war gear (helmet, vest, pouches, pack, rifle), up to 30k triangles, on a standard humanoid rig kept in the `.blend` so motion capture can be applied in stage 2. Export the four poses as static meshes. Two faction colour sets.
- [ ] **Step 4:** `check_assets.py` passes. Beauty-render both in Blender and inspect up close before importing.
- [ ] **Step 5: Verify** in game: sheets at `medium` and `extreme`. Write down what still looks weaker than the reference.
- [ ] **Step 6: Commit** `feat: tank and posed soldiers`.

### Task 7: Explosion simulation to game volumes

**Files:** Create `tools/blender/{bake_blast.py,export_wlvol.py}`, `Assets/VolumeFile.cs`, `tests/.../VolumeFileTests.cs`.

**Interfaces:**
- `.wlvol` little-endian: ASCII `WLVL`; u32 version=1; u32 dimX, dimY, dimZ; u32 frameCount; f32 fps; f32 voxelMetres; f32 densityMax; f32 temperatureMax; then each frame as dimX*dimY*dimZ pairs of bytes (density, temperature), X fastest, Y up.
- Produces: `record VolumeSequence(int DimX,int DimY,int DimZ,int FrameCount,float Fps,float VoxelMetres,float DensityMax,float TemperatureMax, ReadOnlyMemory<byte> Data)`; `static VolumeSequence VolumeFile.Load(string path)`; `ReadOnlySpan<byte> Frame(int index)`.

- [ ] **Step 1: Failing tests:** a 2x2x2, 2-frame fixture round-trips and `Frame(1)` has 16 bytes with the expected first pair; wrong magic, version 2, truncated data and zero dimensions each throw `AssetException` containing the path.
- [ ] **Step 2: Run, expect FAIL.**
- [ ] **Step 3: Implement the loader. Run, expect PASS.**
- [ ] **Step 4: Prove the bake path cheaply:** bake a 48³, 20-frame Mantaflow fire-and-smoke blast headless to OpenVDB on E:, export with `export_wlvol.py` (pyopenvdb to numpy, remap to Y up), and check that mass rises over time and no frame is empty or clipped at the box faces. Stop and report if Blender cannot do this headless.
- [ ] **Step 5: Tune and bake** one hero ground blast (white-orange core, thrown dirt columns, lumpy brown-black smoke) and one white smoke cloud, target 128³ source stored at up to 96x128x96, about 90 frames. Render Blender previews and look before exporting. Record bake time and file sizes.
- [ ] **Step 6: Commit** `feat: Mantaflow to wlvol pipeline`.

### Task 8: Volumetric rendering

**Files:** Create `Render/VolumePass.cs`, `shaders/{volume.comp,volume_light.comp,volume_composite.comp}`, `Scene/VolumeInstance.cs`, `tests/.../VolumeInstanceTests.cs`.

**Interfaces:** Consumes `VolumeSequence`, `SunLight`, scene depth, shadow cascades. Produces `record VolumeInstance(string Asset, Vector3 Position, float YawRad, float Scale, float StartTime, float Speed, bool MirrorX)`; `bool TryFrame(float time, int frameCount, float fps, out int frameA, out int frameB, out float blend, out float fade)`.

- [ ] **Step 1: Failing tests:** before start returns false; midway between frames gives `blend == 0.5`; the last 20% of life fades `fade` from 1 to 0, so a looping instance ends invisible.
- [ ] **Step 2: Run, expect FAIL. Implement. Expect PASS.**
- [ ] **Step 3: Implement the ray march:** frame blending, edge fade at box faces, detail noise to sharpen close views, jitter with temporal filtering, stop at scene depth, correct when the camera is inside, sun self-shadow from a per-volume light volume, fire glow colour from temperature, shadow cast onto terrain and meshes, and a flickering point light from the blast onto snow.
- [ ] **Step 4: Verify:** sheets at all views against the reference blast; captures with the camera inside, edge-on and above show no box edges or banding; two instances with different yaw, mirror, scale and speed do not read as clones; GPU time for 8 blasts at 1080p is printed.
- [ ] **Step 5: Commit** `feat: ray-marched explosions and smoke`.

### Task 9: Debris, sparks and falling snow

**Files:** Create `Render/ParticlePass.cs`, `shaders/particle.{comp,vert,frag}`, `Scene/Emitters.cs`, `tests/.../EmitterTests.cs`.

**Interfaces:** Produces `static Particle[] Emitters.BlastDebris(Vector3 origin, int seed)`; `Vector3 Emitters.PositionAt(Particle p, float age)` (closed form, so any capture time is repeatable).

- [ ] **Step 1: Failing tests:** same seed gives equal particles; all start within 0.5 m of origin moving upward; `PositionAt(p, 0) == p.Start`.
- [ ] **Step 2: Run, expect FAIL. Implement. Expect PASS.**
- [ ] **Step 3: Render** velocity-stretched dirt and spark streaks, tumbling clods, snow spray, soft falling snow with near-camera blur, and a scorch crater under the blast.
- [ ] **Step 4: Verify** with sheets; the blast silhouette should show the reference's spiky dirt fingers.
- [ ] **Step 5: Commit** `feat: debris and snowfall`.

### Task 10: Window, performance and the user's verdict

**Files:** Create `Gfx/Swapchain.cs`, `Scene/CameraInput.cs`, `tools/make_review.ps1`, `Play.cmd`, `README.md`; modify `Program.cs`.

**Interfaces:** Consumes everything above. Window controls: WASD or edge pan, Q/E rotate, wheel zoom, 1/2/3 presets, Space replay blast, P pause.

- [ ] **Step 1:** Implement the window with swapchain rebuild on resize; skip drawing while minimised.
- [ ] **Step 2:** Add `--bench`: 300 offscreen frames at 1920x1080 with the look-test scene, and a second run with 8 blasts; print mean and worst-1% frame times. Check `nvidia-smi` first and report anything else using the GPU.
- [ ] **Step 3:** `make_review.ps1` makes three labelled sheets and a 10 s clip per view into `E:\WinterLine-data\review\<date>\`.
- [ ] **Step 4:** Fresh-eyes review of the sheets by a reviewer who did not build them, asked only "what gives ours away?". Fix obvious defects (at most two rounds).
- [ ] **Step 5:** Hand the user the sheets and clips, the measured frame rates, an honest list of differences, and what is a stand-in (static soldiers, no trails, no battle).
- [ ] **Step 6:** On approval only, save the approved frame as `art\STYLE_ANCHOR.png`. Commit `docs: stage 1 look test`. Do not start stage 2.
