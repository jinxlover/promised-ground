# Ray tracing showcase: build plan

Copy: `E:\Dirtside-data\wt\rt-v014`, branch `showcase/rt-v014` (from v0.1.4 work at `3eac95e`).
One change only: ray tracing everywhere except reflections in liquids. Then one film of a big battle.
All paths below are under `E:\Dirtside-data\wt\rt-v014\src\Dirtside\` unless they start with `tests\`, `docs\` or `tools\`.
Every millisecond figure marked (est.) is a guess from reading code. Nothing here has been run.

---

## 1. Approach

- Vulkan ray query (no ray tracing pipelines). One scene tree (TLAS) rebuilt every frame at the top of the frame's
  command buffer; shape trees (BLAS) built once at load for anything rigid, refitted for dug ground, rebuilt each frame
  only for a few close-up "hero" bodies.
- The TLAS is set 0 binding 7 of the shared lighting set, so every shader that includes `lighting.glsl` can trace.
- **Sun shadows and light shadows are traced inline** in `shade()` (one ray per visible pixel; the depth prepass means no
  overdraw; the real surface normal is there; TAA already averages 1-ray noise). The four-cascade shadow pass is no
  longer recorded.
- **AO and one-bounce GI are one half-res compute pass** in the place SSAO runs today (same output image on binding 3,
  plus a new irradiance image on binding 8), with temporal accumulation and the existing depth-aware upsample.
- Bounce hits have no material data, so each TLAS instance carries a flat colour + glow in a small table indexed by
  `InstanceCustomIndex`. Fire and explosion light bounces because hits run the existing point-light list.
- Things made in vertex shaders with no buffers (grass, stones, plants, gore drops/webs/mist, particles, smoke/fire
  volumes, liquid surface) **receive** ray traced light but do not **cast**. Most of them cast nothing today either.
- Nothing is deleted from the old path (files, tests, cascade maths stay); it is simply no longer called. That keeps
  the later merge of final v0.1.4 small. No on/off switch: this copy is ray-traced only and refuses to start, with a
  plain message, on a card without ray queries.
- 60 fps is held by numbers, not switches: render scale, ray counts, distances and crowd proxies, moved by a governor
  that reads the measured card time.

### Frame budget, RTX 3060, 1920x1080 out, target 16.6 ms

Known today (docs/reports/render-perf.md:51-54, scene `--live gate --bugs 3400 --men 200`, quality normal):
card 18.47 ms at render scale 1.0, 13.35 ms at scale 0.77. Whole-frame fps there is set by the CPU (gore, crowd ticks).
So full-res 1080p is already over budget before ray tracing. Plan: render at scale ~0.77 (1478x832), TAA up to 1080p.

| Item | ms at scale 0.77 | Note |
|---|---|---|
| Raster today, all passes | 13.35 measured | includes cascades and SSAO |
| minus cascade shadow pass | -1.5 to -3.0 (est.) | crowd report: crowd shadows alone 1.7-3.4 at 10k bugs; ground redraw 1.9 on camera moves |
| minus SSAO | -0.25 measured | replaced |
| **Raster left** | **about 10.5-11.5** | |
| TLAS rebuild, 6k-12k instances | 0.7-1.5 (est.) | PreferFastBuild, every frame |
| Ground chunk refits (<=4 a frame) | 0.1-0.3 (est.) | 2k triangles each |
| Hero bodies: one BLAS rebuild, <=60k tris | 0.8-1.5 (est.) | CPU-skinned on worker threads; 0 when no close-up |
| Sun shadow rays inline, 1 per pixel (1.23 M) | 1.0-1.6 (est.) | terminate on first hit |
| AO + GI pass, half res (739x416): 1 AO ray + 1 bounce ray + 1 sun ray at the hit | 0.9-1.4 (est.) | plus temporal + upsample 0.2 |
| Point/bolt light shadows, <=2 rays per lit pixel | 0.3-0.9 (est.) | only pixels a light reaches |
| Fog froxels (128x72x64 = 590k), particles, fx | 0.3-0.6 (est.) | static-only mask, no jitter |
| **Ray tracing total** | **4.1-7.8** | |
| **Frame on the card** | **14.6-19.3** | middle of the range is right at 16.6 |

What scales down, in the order the governor uses it (each is a number in `RtUniforms`, section T5/T6):

1. AO/GI ray distance (GI 40 m -> 20 m; AO 2 m -> 1.2 m) and GI every other half-res pixel (checkerboard, temporal fills).
2. Light shadows: 2 strongest lights per pixel -> 1 chosen at random per frame; bolt-light shadows off beyond 25 m.
3. Fog froxel sun rays: every second slice, reuse neighbour.
4. Hero triangle budget 60k -> 30k -> 0 (all bodies use pose proxies).
5. Crowd proxies beyond 120 m dropped from the TLAS; small rigid props (radius < 0.3 m) never enter.
6. Sun shadow rays capped at 600 m; beyond 150 m only the static mask (ground, buildings) is tested.
7. Render scale 0.77 -> 0.70 -> 0.64 (the game already supports this; TAA rebuilds to output size).
8. Last resort, chosen before the film, not during: fewer bugs in the wide shots (2500 -> 1500).

CPU side is as tight as the card: instance fill 0.2-0.4 ms, hero skinning 0.3-0.6 ms on workers, ground chunk
vertices on the main thread (Earth is not thread safe) <= 0.3 ms. The film's wide shots are sized for the CPU too.

---

## 2. Tasks (in this order; they share files, so one worker at a time)

Every task ends with: `dotnet build E:\Dirtside-data\wt\rt-v014\src\Dirtside -c Release` clean (0 warnings new), the
named unit tests passing with `dotnet test E:\Dirtside-data\wt\rt-v014\tests\Dirtside.Tests --filter <name>`, and the
existing all-shaders compile test passing (`ShaderLoader.CompileAll`, used by RenderPerfTests.cs:15 and
B5ContractsTests.cs:71; it needs no graphics card). Each new check is broken on purpose once and seen to fail.
New code goes in new files under `Render\Rt\` and `shaders\rt_*.glsl|.comp` wherever possible; edits to existing
files are small, marked `// RT:` and listed here.

### T1. Plumbing (no picture change)

Modify:
- `Gfx\GpuContext.cs`
  - after :201: probe `VK.KHR_ACCELERATION_STRUCTURE_EXTENSION_NAME`, `VK.KHR_RAY_QUERY_EXTENSION_NAME`,
    `VK.KHR_DEFERRED_HOST_OPERATIONS_EXTENSION_NAME` and `GetFeatures2` chain Vulkan12Features ->
    AccelerationStructureFeaturesKHR -> RayQueryFeaturesKHR (copy SkyRun `Gfx\GpuContext.cs:183-214`); add the three
    extensions.
  - :204 `features13 = { DynamicRendering, ShaderTerminateInvocation, ShaderDemoteToHelperInvocation }`,
    `features13.Next = &features12 { BufferDeviceAddress } -> accel { AccelerationStructure } -> rayQuery { RayQuery }`.
    Structs made with `new T { }` so BRUTAL sets sType.
  - :228 allocator `Flags = VmaAllocatorCreateFlags.BufferDeviceAddressBit`.
  - `PickDevice` :335: add "ray queries" to `missing` (so the existing PlainTrouble message says why). New
    `GpuContext.Pretend = "noray"` case for the test hook at :76.
  - new `public ulong ScratchAlignment` (from `MinAccelerationStructureScratchOffsetAlignment`, default 128); startup
    log line :250 gains "ray queries on".
- `Gfx\ShaderLoader.cs`
  - :52-54 add `options.SetTargetEnv(TargetEnv.Vulkan, (uint)EnvVersion.Vulkan_1_3); options.SetTargetSpirv(SpirvVersion._1_6);`
  - :48 add the text `vk1.3 spv1.6 rt` to the hashed key string (the cache folder `%LOCALAPPDATA%\Promised Ground\shaders`
    is shared with the real game; without this the two copies poison each other).
  - `Preprocess` :134-142: rewrite the top `#version 450` to `#version 460` and insert
    `#extension GL_EXT_ray_query : require` on the next line. No shader file's version line is edited by hand.
  - If SPIR-V 1.6 breaks any of the 27 shaders that `discard`: fall back to `SpirvVersion._1_5`, say so in the report.
- `Gfx\Descriptors.cs`: add `WriteAccelerationStructure(int set, int binding, VkAccelerationStructureKHR accel)`
  (copy SkyRun `Gfx\Descriptors.cs:78-92`).
- `Render\FrameLighting.cs` :214-223: append bindings **7** `AccelerationStructureKHR` (sceneTlas), **8**
  `CombinedImageSampler` (rtBounce, RGBA16F), **9** `UniformBuffer` (RtUniforms), **10** `StorageBuffer`
  (RtInstances). `Bind(...)` :254 gains the writes. `FrameConstants` is NOT changed (tests pin its shape).
- `Render\FrameRenderer.cs`: own a `RayScene`; call `_rays.Record(commands)` first thing in the frame lambda (:352),
  then `_timer.Mark(commands, "rt build")`. Until T5, binding 8 points at a 1x1 black image.
- `shaders\lighting.glsl` near :148-153: `#include "rt.glsl"` only.

Create:
- `Gfx\AccelStructure.cs`, ported from SkyRun `Gfx\AccelStructure.cs` with these changes:
  - buffer class renamed `RtBuffer` (Dirtside already has a different `GpuBuffer`): `Create(gpu, size, usage, mapped)`,
    `Address`, `Mapped`.
  - `AccelBuild.Record` barrier dst stages = AccelerationStructureBuild | Compute | **Fragment | Vertex** shader.
  - `Blas.Build(gpu, ReadOnlySpan<float> positions, ReadOnlySpan<uint> indices, bool allowUpdate)` and
    `Blas.BuildMany(gpu, IReadOnlyList<BlasSource>)` = all builds in ONE submit (load time);
    `Blas.RecordRebuild(commands, ...)` and `Blas.RecordRefit(commands)` for use inside the frame's command buffer
    (AllowUpdate + Mode Update; new code, not proven on this PC).
  - `Tlas(gpu, int capacity)`; `VkAccelerationStructureInstanceKHR* Instances` (mapped, 64 B each);
    `Record(commands, int liveCount)` sets `PrimitiveCount = liveCount` (0 is legal). Sized once for capacity 32,768.
    No per-frame allocation.
- `Render\Rt\RayScene.cs`:
  ```
  public sealed class RayScene : IDisposable {
      public const uint Static = 1, Rigid = 2, Proxy = 4, Hero = 8, CutAway = 16;   // instance mask bits
      public int Add(Blas blas, in Matrix4x4 world, uint mask, Vector3 albedo, float glow = 0); // returns custom index
      public Span<RtInstance> Reserve(int count, out int first);   // bulk, thread-safe by index (crowd)
      public void QueueBuild(Blas blas); public void QueueRefit(Blas blas);   // recorded before the TLAS
      public void Begin(Vector3 origin);  public void Record(CommandBuffer commands);
      public int Count { get; }  public VkAccelerationStructureKHR Handle { get; }
  }
  ```
  Instance transform = transpose of the row-vector `Matrix4x4` (as SkyRun :279-284), flags TriangleFacingCullDisable.
  Also owns the `RtInstances` buffer (vec4 albedo.rgb + glow per custom index, host mapped) and `RtUniforms`
  (4 x vec4: ray distances, counts, biases, frame index; filled from a `RayBudget` record).
- `shaders\rt.glsl`: declarations for bindings 7-10 and
  `bool rtHit(vec3 origin, vec3 dir, float tMin, float tMax, uint mask)` (opaque, terminate on first hit) and
  `bool rtClosest(vec3 o, vec3 d, float tMin, float tMax, uint mask, out float t, out int custom)`.
- `tests\Dirtside.Tests\RtPlumbingTests.cs`: instance matrix transpose; Preprocess output starts `#version 460` +
  extension; cache key differs from the old key for the same source; FrameLighting binding count is 11 and
  FrameConstants size unchanged; `Pretend = "noray"` gives the plain "lacks ray queries" message.

Accept: build clean; RtPlumbingTests pass; CompileAll compiles all 125+ shaders at the new target (this is the
check that SPIR-V 1.6 + `discard` works; break it once by leaving a ray query in a file with the extension line removed).

### T2. Still and rigid world into the TLAS; ray traced sun shadows

Create:
- `Render\Rt\RtGround.cs`: land as CPU height-field chunks from `Earth.Height(x,z)` (Dirtside.Sim/Earth/Earth.cs:146:
  craters AND open trenches in one surface, so the trench mesh and the `discard` trench cut need no BLAS).
  Rings round the camera focus: 16 m chunks at 0.5 m step (33x33) to 96 m; 32 m at 2 m to 400 m; 128 m at 8 m to
  1.5 km. Vertices chunk-local (y absolute), TLAS transform = translation(corner - Origin), so origin moves are free.
  One shared index buffer per step. BLAS `PreferFastTrace | AllowUpdate`. A cursor over `earth.Changes`
  (same pattern as `Ground\TrenchWorks.cs:39-47`) marks chunks dirty on `Height` changes; per frame, on the MAIN
  thread: <= 4 refits + <= 2 new chunks (first frame, or a frame with `t == previous`, builds all).
  Pure function `RtGround.Fill(Span<float> positions, Func<double,double,float> height, ...)` for tests.
- `Render\Rt\RtShapes.cs`: shared unit box BLAS (12 tris; x,z in [-1,1], y in [0,1]) and one unit lump BLAS (80 faces).

Modify (each a few lines calling `RayScene`):
- `Render\MeshPass.cs` `Upload` :319-365: build one BLAS per Model from the coarsest LOD's CPU arrays, alpha-tested
  parts left out; in `Prepare`, `Add` every `Entry.Instances[i].Model` within RT range, skipping `Entry.NoShadow`.
  Mask Static. Albedo = material tint average (one colour per model, computed at upload).
- `Places\PlacePass.cs` `Add` :95: BLAS per kind from `Levels[1]`, indices `[0, StillIndices)`, with `founded()`
  applied on the CPU (y < 0.004 && Part == 0 && !Grown -> y -= 1.2). Moving twins: BLAS of the full range.
  Instance = Scale(Light.Z) * RotationY(Place.W) * Translation(Place.xyz); skip State.X < 0.35; mask
  Static, or `CutAway` alone when Cut.Z > 0.5 (sun rays see it, AO/GI rays do not).
- `Places\BoxPass.cs`: one instance per box in `Lots` when `CastsShadows` (unit box or lump, scaled); `Loose` and
  `HoleDraw._heavePass` left out.
- `Ground\GroundPass.cs`: own `RtGround`, call it from `Prepare` (:159).
- `Render\FrameRenderer.cs`: `_shadow.Record` (:355) no longer called; `ShadowCascades.FitDetailed` (:299) stays so
  `FrameInfo.Cascades` and culling keep working; `ShadowPass` is built at 16 texels so bindings 1-2 stay valid.
  Quality record (:16-28): shadow sizes become unused numbers; leave them.
- `shaders\rt.glsl`: `float rtSunShadow(vec3 p, vec3 n, vec2 noise)` = one ray, direction jittered in the cone
  `tan = frame.sunDirection.w`, origin `p + n * (rtBias + 0.0015 * distance to camera)`, tMax from RtUniforms, mask all.
  Globals `float rtBias = 0.03; bool rtSkip = false;` set by callers before `shade()`.
- `shaders\lighting.glsl` :483-486 `sunShadow()`: `cascadeSunShadow(...)` -> `rtSunShadow(...)`; keep
  `* volumeSunTransmittance(p) * cloudShade(p)`. Keep `cascadeShadow`/`cascadeSunShadow`, `shadowBlockers`,
  `shadowTaps` declared (four other shaders assign them; tests pin text).
- `shaders\fx.comp:67`, `shaders\particle.comp:31`: `cascadeSunShadow` -> `rtHit` toward the sun, unjittered, mask
  Static|Rigid. `shaders\fog_inject.comp:90-93`: same, Static only (590k froxels).
- `shaders\ground_grass.vert:18-27` `sunAt()`: stop sampling `shadowMapCompare`; pass the unshadowed sun term to
  `ground_grass.frag`, which multiplies by one `rtSunShadow` ray at the pixel (grass is in the depth prepass, so no
  overdraw). Never trace per grass vertex.
- `shaders\crowd.frag:245`: held view (material flag 32) sets `rtSkip = true`. `shaders\ground.frag`,
  `ground_trench.frag`, `terrain.frag`: set `rtBias` larger beyond the 0.5 m ring (the drawn ground is LOD-morphed;
  the traced ground is not).
- `tests\Dirtside.Tests\RtGroundTests.cs`: chunk fill matches a height function; chunk rings cover the range with no
  gaps; a change rectangle marks exactly the chunks it touches; box/lump BLAS triangle counts.

Accept: build clean; RtGroundTests + ShadowCascadeTests + B4GroundShaderTests + CutAwayTests pass; CompileAll passes;
grep shows no remaining `shadowMapCompare` sample outside `cascadeShadow` in lighting.glsl.

### T3. Moving things into the TLAS every frame (crowds of 2000, bugs, vehicles, gore)

Create:
- `Render\Rt\RtCrowd.cs`
  - Rigid kinds (`kind.Joints == 1`: vehicle hulls, turrets, guns, wheels, wrecks, goods): one static BLAS per kind
    from `CrowdKind.Lods[min(1,last)]` CPU arrays. Instance = Scale(Place.W) * Rotation(Turn) * Translation(Place.xyz),
    mask Rigid. Kinds with radius < 0.3 m (rank bars, kit, cartridges) never enter.
  - Skinned kinds (soldiers 39 joints, bugs 40): **pose cache**. At load, per kind, every Kth baked frame of every
    clip (<= 200 poses a kind), CPU-skinned with `CrowdKind.Posed` (CrowdKind.cs:442) at LOD2 (200-950 tris), stump
    cap triangles (Part >= 16) left out; all built with `Blas.BuildMany` in one submit. About 15 kinds x 200 poses,
    about 60 MB (est.). Per body per frame: nearest pose of the current clip frame (the old clip while Pose.z > 0.5,
    as the shader does), mask Proxy; dead bodies get a Y squash toward ground height in the transform.
  - **Hero bodies** (for the zooms and slow motion): nearest N living skinned bodies to the camera under a triangle
    budget (`RayBudget.HeroTriangles`, default 60,000) at the LOD the camera drew. CPU-skinned each frame on the
    existing worker threads into one host-mapped `RtBuffer` (blend of two frames + clip crossfade, lost parts
    collapsed to a point, same sinking), then `Blas.RecordRebuild` once inside the frame. Mask Hero; those bodies
    are taken out of the proxy path that frame. No per-body allocation: fixed arrays sized for the budget.
    A pure function `RtCrowd.SkinPoint(...)` is tested against `CrowdKind.Posed` and against the numbers
    `crowd_common.glsl` `crowdPose` gives for a hand-made two-joint case.
- `Render\Rt\RtGore.cs`: BLAS per `PieceShape` at level 1, built where `GorePieces.For` (:63-67) uploads. Instances for
  flying pieces and lying pieces with radius >= 0.15 m within 60 m, cap 2,000, from a new CPU mirror of At/Turn/Size
  (never read `_gpu.Data` back: that is card memory and cost 7 ms once). Mask Rigid.

Modify:
- `Crowd\CrowdPass.cs` `Place` :180-198: keep a body when any view sees it OR it is within `RayBudget.CrowdRange` of the
  camera (sphere test); record kind per body index; after `Finish` (:225) hand the list to `RtCrowd`. The Body is
  still written to the card only when a draw view sees it.
- `Crowd\CrowdKind.cs`: expose what `RtCrowd` needs (rows, clips) if not already public. `Gore\GorePieces.cs`: the CPU
  mirror arrays. `Crowd\CrowdPart.cs`, `Gore\GorePart.cs`: pass the `RayScene` through.
- `shaders\crowd.frag`: `rtBias = 0.07` for skinned bodies (proxy and drawn surface differ by centimetres);
  `shaders\gore_piece_body.glsl`: `rtBias = 0.04`. `shaders\gore_mist.vert:18`: keeps `sunShadow` (one ray per puff,
  <= 1,024).
- Left out on purpose: gore drops/strings/sheets/mist, particles, beams, belts, ghosts, held first-person arms,
  `SkinnedMeshPass` (not in the live game).
- `tests\Dirtside.Tests\RtCrowdTests.cs`: pose pick = nearest baked frame; SkinPoint equals Posed; hero choice respects
  the triangle budget and is stable frame to frame (no flicker between hero and proxy at the edge: hysteresis);
  range test keeps an off-screen body 20 m behind the camera; instance count never exceeds TLAS capacity (extra
  bodies dropped farthest first, counted, reported).

Accept: build clean; RtCrowdTests + CrowdTests + CrowdSeamTests + PoseTests pass; CompileAll passes.

### T4. Ray traced ambient occlusion in place of SSAO

Create:
- `Render\Rt\RtAmbientPass.cs` (takes the place of `SsaoPass` in `FrameRenderer`; `SsaoPass.cs` and `ssao.comp` stay
  on disk, unused). Layout `[frame.Layout, own set]`; own set: b0 scene depth, b1 half-res trace image RGBA16F
  (rgb bounce, a AO), b2 half-res history x2 (ping-pong) with linear depth in a second R16F pair, b3 full-res AO out
  (R32F, same role as `SsaoPass.Output` -> set 0 b3), b4 full-res bounce out (RGBA16F -> set 0 b8), b5 velocity.
  `Record(commands, in FrameInfo)` at FrameRenderer.cs:379: trace (half res) -> temporal (reproject with
  `frame.prevViewProj` + velocity, depth reject, history weight 0.9, reset on `ResetHistory`) -> depth-aware 4x4
  upsample. Timer marks "rt ambient".
- `shaders\rt_ambient.comp` (modes 0 trace, 1 temporal, 2 upsample): world position from depth; normal from depth
  neighbours (as ssao.comp:75-83); T4 writes AO only: `RtUniforms.aoRays` (default 1) cosine rays of
  `aoDistance` (2 m), tMin `0.05 + 0.002 * distance`, mask Static|Rigid|Proxy|Hero (not CutAway). Held-view depth
  range is skipped (AO 1).
- Modify `Render\FrameRenderer.cs` (:216 Bind, :379 record, quality record: SSAO sample counts unused).

Accept: build clean; CompileAll passes; a new `RtAmbientTests.cs` checks the pure helpers (half-res size rounding,
history reject rule on a depth jump, upsample weights sum to 1); the six readers of binding 3 are unchanged
(grep: lighting.glsl:602, gore_piece_body.glsl:32, gore_stain.frag:83, ground_grass.frag:9, liquid_surface.frag:25,
crowd.frag:245).

### T5. Light shadows for explosions, bolts and fire; one-bounce GI

Modify:
- `shaders\rt_ambient.comp` mode 0: add one long cosine ray per half-res pixel (`giDistance` 40 m, checkerboard when
  `giEvery == 2`). Hit: `albedo, glow = RtInstances[custom]`; hit normal = geometric guess (ground: up blended with
  -ray; others: -ray); light at hit = `sunColour * rtHit(toward sun)` + sky colour by normal +
  the existing point-light loop at the hit (`pointLightsAt(hit)`, lighting.glsl:156-169, unshadowed) + glow.
  Miss: `skyRadiance(dir)` (lighting.glsl:321-328). Output to the bounce image; temporal + upsample as AO.
- `shaders\lighting.glsl` :546-547: ambient = `texture(rtBounce, uv).rgb` (already AO-weighted by ray visibility)
  blended with the old two-colour hemisphere by `RtUniforms.bounceShare` (a number, default 1.0); fragment stage
  only; vertex/compute callers keep the hemisphere.
- `shaders\lighting.glsl` :557-574 point lights: after the range test, for the `lightShadows` (default 2) strongest
  contributions at this pixel, `rtHit(p + n*rtBias, toward light, tMax = dist - 0.15)`. With `lightShadows == 1`:
  one light picked by `lightingNoise` weighted by contribution, result scaled (TAA averages). Light order changes
  every frame (PointLightTiles.Bin compacts), so no per-light history is kept anywhere.
- `shaders\lighting.glsl` :579-595 bolt lights: shadow ray toward `boltNearest(l, p)` for the strongest bolt light
  only, within `boltShadowRange`.
- `Render\Rt\RayScene.cs`: fill albedo/glow per instance (ground from the LOOK ground colour; men, bugs, vehicles,
  buildings from their kind tone; burning places and wrecks get glow).
- `shaders\volume_light.comp` / `volume.comp`: not touched (build guard strings at Dirtside.csproj:47-52 must stay).
- NOT done, by the user's words: reflections in liquids. `liquid_look.glsl` only gets the new sun shadow through
  `sunShadow()` and nothing else.
- Tests: extend `RtAmbientTests.cs` (instance table packing; checkerboard covers every pixel in 2 frames);
  `LookWireTests`, `B5LiquidLookTests`, `DayClockTests` still pass.

Accept: build clean; CompileAll passes; tests above pass; grep confirms `liquid_look.glsl` has no `rtClosest`.

### T6. `--showcase`: the battle film

Create:
- `Live\ShowcaseRun.cs`, dispatched from `Program.cs` next to `--live` (:78):
  `Dirtside --showcase --out E:/Dirtside-data/out/rt-showcase/film.mp4 [--seed N] [--bugs 2500] [--men 300] [--fps 60] [--keep-frames] [--bench]`.
  Built on the real game path (`Live\LiveRun.cs`: `FrameRenderer` on the planet, every `ILivePart`), not `--capture`.
  - Battle: `new BattleSim(new BattleSetup(seed, bugs, men, BattleField.Country(earth, seed, men)) { Gathered = true, SpareBugs = 600, SpareMen = 60 })`;
    cheats ArtilleryNow, EndlessAmmo, NoPanic before the first step; 25-30 s played before frame 0 so craters, stains,
    smoke, fires and bodies exist. Scripted events on a table (sim time -> `Cheat(Burst ...)`, `Cheat(Put ...)`,
    `Order(Fire, howitzers/mortars ...)`) so the action is where the camera is.
  - `Live\ShowcaseShots.cs`: the shot table (pure data + easing, unit tested): about 45 s, 2,700 frames:
    wide establishing (width 150) -> push-in along the trench -> ZOOM 1 hero blast at 0.2x -> low tracking shot of
    one bug -> ZOOM 2 flame bugs at the wire at 0.25x -> machine-gun nest close-up down the bolts -> ZOOM 3 barrage
    at 0.3x -> pull-out. Own `OrbitCamera { LowestPitch = 3, MinWidth = 4 }`. Every cut: `MarkCut()`,
    `ResetHistory()`, 12 hidden frames with `t == previous` (tiles, TAA, RT history and ground chunks fill), not
    saved, not timed.
  - Slow motion: per output frame `simT += speed(videoT) / 60`; all parts already read `c.Time`. 0.25 s ramps;
    never below 0.2x; at most 4 s a shot.
  - `Live\FpsStamp.cs`: top-right panel drawn on the CPU into the RGBA bytes with `Play\Font.cs` (zero card cost,
    shows this very frame). Big number = 1000 / mean of the last 20 frames' wall time of `Draw()` (sim wait + parts +
    recording + SubmitAndWait; readback and encoding are outside the stopwatch). Second line
    `frame 15.8 ms  card 13.2 ms` where card = sum of `renderer.LastTimings` (GPU timestamp queries). Third line
    `slow motion 0.25x` while speed < 1. Never hidden, on every saved frame.
  - `Render\Rt\RayGovernor.cs`: reads card ms of the last 10 frames; above 14.5 steps down the ladder of section 1,
    below 12.0 steps up; one step per 20 frames; changes only numbers in `RayBudget`.
  - Output: new `OffscreenTarget.ReadRgba8(Span<byte>)` with one reused staging buffer (`Gfx\OffscreenTarget.cs:119`);
    frames piped as raw RGBA to a hidden `ffmpeg -f rawvideo -pix_fmt rgba -s 1920x1080 -r 60 -i - -c:v libx264 -preset veryfast -crf 14 -threads 3 -pix_fmt yuv420p`
    (ffmpeg 9.0.1 is on PATH); `--keep-frames` also writes `film_0000.png ...` with `PngWriter`. At the end a text
    file beside the film: mean fps, worst 1%, share of frames at 60 or better, card ms per pass, governor steps, and
    how many crowd bodies were proxies vs heroes vs dropped.
  - `--bench`: same film, nothing saved, prints the same table (used by T7).
- `Render\FrameRenderer.cs`: timer marks "rt build", "rt ambient" present; total marks stay under 32.
- `tests\Dirtside.Tests\ShowcaseTests.cs`: shot table is continuous and ends at the stated length; speed curve
  integrates to the expected sim time; governor steps down and up on fed numbers and never oscillates on a flat
  input; FpsStamp writes inside the top-right box only and leaves the rest of the buffer untouched; CLI parse.

Accept (no game run): build clean; ShowcaseTests + CliTests pass.
Then, and only in T6/T7, the card runs (one job each, hidden, silent, <= 20 minutes, never split into legs):
1. `python tools/run.py --gpu --max 20 -- src\Dirtside\bin\Release\net10.0\Dirtside.exe --showcase --bench --seconds 10`
   with `VK_LAYER_PATH=E:\Epic Games\UE_5.9\Engine\Binaries\ThirdParty\Vulkan\Win64` and `DIRTSIDE_VALIDATE=1`:
   the log must say validation is on and "ray queries on"; break one thing on purpose once (drop the AS build
   barrier) and see it reported, then restore.
2. Six still frames, one per shot type (`--showcase --stills`), looked at by the worker before any film run.
3. The film run (T7 does the final one).

### T7. Speed pass and the final film

- Run `--showcase --bench`, read ms per pass, set the starting `RayBudget` numbers and bug count so the governor
  rarely has to act; fix the worst pass; repeat at most three times (lore "Ten rebuilds": batch fixes, do not loop).
- Check card memory before each run (`nvidia-smi`): other programs held 2.1 GB when this was planned (lore "The 40 GB
  shot run").
- Final film run once; copy `film.mp4` + the stats text to `E:\Dirtside-data\out\rt-showcase\`; report the honest
  numbers, including any shot that fell below 60.
- Files: only numbers in `Render\Rt\RayBudget.cs`, `Live\ShowcaseShots.cs`, and fixes found by the runs.

Accept: film exists, plays, 1920x1080 at 60, counter visible top-right on every frame; stats text beside it;
`docs\reports\rt-v014.md` has the per-pass table and what was scaled down.

---

## 3. Rules for workers

- Read `E:\Dirtside-data\wt\rt-v014\CLAUDE.md` and the lore index
  (`C:\Users\Comrade Worldpeace\Desktop\AI STUFF\AAAGENTSLOOKHEREFIRST\lore\INDEX.md`) first. Stories that apply:
  the borrowed commit, the clean check that checked nothing, the 40 GB shot run, ten rebuilds, the hijacked desktop.
- Work only in `E:\Dirtside-data\wt\rt-v014`. Never touch another folder under `E:\Dirtside-data\wt\`,
  `Games\WinterLine` or `E:\WinterLine-data`. Full paths or `git -C` in every command. No junctions or symlinks.
- Stage your own files by name (never `git add -A`). Commit small and often. Never push.
- Commit message last line: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` (this project's CLAUDE.md line;
  it takes priority over any other attribution line a harness suggests).
- Report file `E:\Dirtside-data\wt\rt-v014\docs\reports\rt-v014.md`: write it at the start of T1, one screen, keep it
  current after every task (what is done, what is next, numbers measured, anything replaced and why). A worker who
  finds earlier commits reads the report and continues.
- No setting, flag or define that switches between the old and the new picture. This copy is ray-traced only.
  A card without ray queries gets the plain start-up message and nothing else. Numbers (`RayBudget`) are fine.
- Build on what exists: add calls, do not rewrite passes. Do not delete old shadow/SSAO files or their tests.
- The renderer must not allocate per body or per frame (fixed arrays, mapped buffers). The simulation is not changed;
  `src\Dirtside.Sim\View.cs` is not touched (if it must be, one line in the report).
- T1-T5: no game runs at all. Only `dotnet build` and the named unit tests. Break each new check once on purpose.
- T6-T7: card runs only through `python tools/run.py --gpu --max 20 -- <command>`, one at a time, hidden, silent,
  no window, no sound, 20-minute cutoff, never split into legs, never quietly rerun a cut-off run. Design each run
  for under 15 minutes. No `tail -f` or watch loops left behind.
  Note for the orchestrator: CLAUDE.md says game runs are requests to the owner. The owner asked for this film, which
  cannot exist without running the game, so this plan treats the T6/T7 runs as covered by that request. If the
  owner would rather run them, T6/T7 end by handing over the exact commands above instead.
- Do not edit `shaders\volume_light.comp` / `volume.comp` lines the build guard checks (Dirtside.csproj:47-52).
- Nothing downloaded or installed. No new NuGet packages are needed.

---

## 4. Merge note: bringing in final v0.1.4 later

Direction: merge branch `v014` INTO `showcase/rt-v014`, never the other way. The showcase never goes back to the game.

Kept small on purpose: all new code is in `Render\Rt\`, `Gfx\AccelStructure.cs`, `Live\Showcase*.cs`,
`shaders\rt.glsl`, `shaders\rt_ambient.comp`; old files get short `// RT:` edits.

Where the five v0.1.4 tracks are likely to meet these edits:

| Track | Likely files | Our edits there | Risk |
|---|---|---|---|
| lasers | `Effects\FxBolts.cs`, `Effects\FxBeams.cs`, `Render\BoltLights.cs`, `shaders\bolts.comp`, `beam.vert/.frag`, `Render\PostPass.cs`, `shaders\lighting.glsl` bolt block :576-595 and `hazed()` :342-350 | T5 bolt shadow ray inside :579-595 | **highest**: keep our bolt edit to one inserted call `* rtBoltShadow(l, p)` so a rewritten loop re-takes it in one line |
| trench | `Ground\TrenchWorks.cs`, `Ground\GroundPass.cs`, `Ground\WarGround.cs`, `shaders\ground_trench.frag`, `ground_depth_cut.frag`, `shadow.frag`, `Dirtside.Sim\Earth\Earth.cs` | `GroundPass.Prepare` one call; `rtBias` line in ground_trench.frag | medium; RtGround reads `Earth.Height`, so new trench shapes arrive by themselves. If trenches gain roofs/dugouts that are meshes, they need a `RayScene.Add` |
| tracks hud | `Play\Ui.cs`, `Play\UiPass.cs`, `shaders\ui.*`, `Play\PlayApp.cs` | none (FpsStamp is CPU-only, separate) | low |
| orders | `Dirtside.Sim\Battle\*Orders*`, `Play\*` | none; ShowcaseRun calls `Order(...)`/`Cheat(...)`: re-check the record's fields after merge | low, compile-time |
| storage | `Places\PlacesPart.cs`, `Places\PlacePass.cs`, `Places\BoxPass.cs`, `assets\places\*.place`, `OreYard.cs` | `PlacePass.Add` BLAS build + instance emit; `BoxPass` instance emit | medium: new kinds get a BLAS for free through `Add`; conflicts are textual only |

Shared hot spots whatever the track: `Render\FrameRenderer.cs` (lambda :352-380, ctor :216), `Render\FrameLighting.cs`
:214-223 (if v0.1.4 adds a set 0 binding it will want 7: renumber OURS upward, in `rt.glsl` and `FrameLighting`
together), `shaders\lighting.glsl` (`sunShadow` :483, ambient :546, light loops :557-595), `Gfx\GpuContext.cs` :198-235,
`Gfx\ShaderLoader.cs` :48-58, `Crowd\CrowdPass.cs` `Place` :180-198, `Program.cs` mode dispatch.
After the merge: build, run CompileAll and the Rt*/Showcase tests, then one `--showcase --bench`.

---

## 5. Honest risks

1. **60 may not hold in the wide shots.** The plain game is 18.5 ms on the card at full 1080p in the gate scene and
   CPU-bound besides. This plan reaches about 14.6-19.3 ms (est.) only at render scale 0.77. Fallback ladder:
   section 1, steps 1-8. If it still misses, the counter will say so; it is never faked. The film is 60 fps by
   construction (frames are rendered one by one); only the counter is evidence of real speed.
2. **Every RT number is a guess until T6's first bench.** TLAS rebuild with 10k+ instances, BLAS refit and
   capacity-sized TLAS are new code never run on this PC (SkyRun proved only a fixed small TLAS in one compute shader).
3. **SPIR-V 1.6 for 125 shaders is unproven** (`discard` handling). Caught without a card by CompileAll; fallback 1.5.
4. **No validation layer installed.** Only the Unreal 5.9 copy via `VK_LAYER_PATH`; how well it checks acceleration
   structures is unknown. A wrong usage may show only as a crash or lost device in T6.
5. **Ground mismatch.** Drawn ground is LOD-morphed in the vertex shader; traced ground is a plain grid. Expect
   shadow acne or light leaks at mid distance; cure is distance-scaled bias, which thins contact shadows far away.
6. **Crowd proxies are not exact** (nearest pose, LOD2, lost limbs still cast, corpses approximated). Close-ups use
   hero bodies; if the hero skin drifts from the drawn body there is acne on exactly the zoom shots. Fallback: larger
   crowd bias, or hero budget 0 and keep the camera a little wider.
7. **Half-built, ruined and half-grown buildings cast whole-building shadows; moving machine parts, twig cards,
   grass, stones, plants, gore drops and smoke cast no traced shadow.** Smoke keeps its own (non-RT) sun shadow.
8. **AO/GI use depth-derived normals** (no normal buffer exists): faceted, noisy over grass. Temporal filtering
   hides most of it but ghosts on fast zooms; cuts need the 12 hidden settle frames.
9. **GI is coarse**: flat colour per object, guessed hit normal, light from fires only through the point-light list
   (the visible flame is a volume and cannot be hit). It will read as soft coloured fill, not film-grade GI.
10. **Daylight only.** `--live` has no day clock; fire light and its shadows read weaker by day. Setting dusk would be
    a second visible change; ask the owner before doing it.
11. **Slow motion shows the 20 ticks a second**: bodies move in straight pieces between ticks below about 0.25x.
12. **Memory**: pose cache about 60 MB, model/place BLAS unknown, on a 12 GB card with 2 GB already used by other
    programs. Measured in T6; fallback is coarser LODs and fewer poses.
13. **Shared GPU lock and 20-minute cutoff**: the showcase queues behind other tracks' jobs; a 45 s film with raw
    frames piped to ffmpeg should fit one run, a longer film will not.
