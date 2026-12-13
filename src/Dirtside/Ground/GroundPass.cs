using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Ground;

/// <summary>
/// The planet's ground: the land (<see cref="GroundTiles"/>), the trenches cut into it (<see cref="TrenchWorks"/>), grass, clods and
/// stones on it, and the sky behind it. A shadow caster and prepass drawer like every opaque pass; <see cref="FrameRenderer"/> runs it.
/// </summary>
public sealed unsafe class GroundPass : IDepthCaster, IDisposable
{
    // RT: the land as meshes rays can hit (Render/Rt/RtGround.cs); FrameRenderer gives the scene.
    public Dirtside.Render.Rt.RayScene? Rays { get; set; } private Dirtside.Render.Rt.RtGround? _rtGround;
    public Dirtside.Render.Rt.RtGround? TracedGround => _rtGround;
    [StructLayout(LayoutKind.Sequential)]
    private struct Push { public Matrix4x4 ViewProj; public Vector4 Origin, Misc; }

    public static readonly string[] Materials = ["grass", "clods", "chalk", "mud", "planks"];
    /// <summary>Build 5 (item 32): the new planet's textures for the same five slots (fungus mat, ash clods, pumice and tephra, wet black ash mud, planks), made by
    /// tools/textures/build_ground.py. Approved and in (6 Dec 2026); a slot whose pair is missing keeps the old texture.</summary>
    public static readonly string[] Planet = ["fungus", "ashclods", "tephra", "ashmud", "planks"];

    /// <summary>Colour-and-height and normal files for each slot, in slot order: the new planet's pair where both exist, today's otherwise.</summary>
    public static (string Colour, string Normal)[] TextureFiles(string folder)
    {
        var files = new (string, string)[Materials.Length];
        for (var i = 0; i < Materials.Length; i++)
        {
            string a = Path.Combine(folder, Planet[i] + "_a.png"), n = Path.Combine(folder, Planet[i] + "_n.png");
            files[i] = File.Exists(a) && File.Exists(n) ? (a, n) : (Path.Combine(folder, Materials[i] + "_a.png"), Path.Combine(folder, Materials[i] + "_n.png"));
        }
        return files;
    }
    private const int MaxPatches = 1 << 16, Row = GroundTiles.Quads + 1, GrassVertices = 35, StoneMost = 900;
    private const float Cell = 8f;
    /// <summary>v0.3.8 (speed back, ground P5): noise.png's width, as ground_common.glsl NOISE_TEXELS has it (checked at load).</summary>
    public const int NoiseTexels = 512;
    private const VkShaderStageFlags Stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;

    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly List<Texture> _textures = []; private readonly DescriptorSets _set = null!;
    private readonly VkSampler _nearest, _linear, _tileSampler, _noiseSampler; private readonly VkPipelineLayout _layout; private readonly List<VkPipeline> _pipelines = [];
    private readonly VkPipeline _colour, _prepass, _prepassCut, _shadow, _shadowCut, _sky, _grass, _grassPrepass, _stones, _stonesPrepass, _stonesShadow, _trench, _trenchPrepass, _trenchShadow, _plants, _plantsPrepass;
    // v0.1.2 (night W1, B4 3): the glowing plants (GlowPlants.cs): their models, and this frame's cells by level of detail and plants a species.
    private readonly GlowPlants.Meshes _plantMeshes = null!; private readonly List<PlantBatch> _plantBatches = []; private readonly List<(GroundPatch P, int Key)> _plantCells = [];
    private readonly record struct PlantBatch(int First, int Cells, int Per, int Lod);
    /// <summary>v0.1.2 (night W1): most glowing plants in an 8 m square (look.day.plants) and how far from the camera they are drawn (look.day.plantNear). FrameRenderer sets them.</summary>
    public int PlantsMost { get; set; } = 24; public float PlantsNear { get; set; } = 260;
    public int LastPlants { get; private set; }
    private readonly GpuBuffer _grid, _grassIndex, _stoneIndex; private readonly (int First, int Count)[] _strides = new (int, int)[3];
    private readonly UploadBuffer _patches = null!; private readonly GroundPatch* _patch; private int _cursor; // v0.2 (frames): copied to the card at the submit

    /// <param name="Near">Close enough for all seven blades, or for worn lumps instead of rough ones.</param>
    private readonly record struct Batch(int First, int Cells, int Count, bool Near);
    private readonly List<Batch> _grassBatches = [], _stoneBatches = []; private readonly List<(GroundPatch P, int Bucket)> _grassCells = [], _stoneCells = [];
    private float _down = 1;
    /// <summary>Processor milliseconds of the last frame: land, trenches, grass.</summary>
    public Vector3 Spent { get; private set; }
    private float _pixel = 3e-4f; private Vector3 _eye;

    /// <summary>How the land looks from very far, and what of it has been seen. Without a map the ground is only its own patterns.</summary>
    public LandMapGpu Map { get; } = null!;
    /// <summary>0..1: how much darker the land is that nobody has seen.</summary>
    public float Unseen { get; set; }
    public Earth Earth { get; } public GroundTiles Tiles { get; } public TrenchWorks Trenches { get; }
    /// <summary>Blood and bug juice on the card (liquid-look W3): the ground reads its set (set 2) for soaked soil, stains, the far view and plumes.</summary>
    public Dirtside.Liquid.LiquidGpu Liquid { get; } = null!;
    /// <summary>1 = as made; less draws fewer blades.</summary>
    public float GrassDensity { get; set; } = 1f;
    /// <summary>v0.3.8 (speed, G05, G28): what the grass needs to know of the zoom, set by FrameRenderer each frame. ViewWidth: m across (0 in first person); Hero: the close-up
    /// share (frame.hero.x); Tuft: tufts' height (look.ground.tuftHeight); Wide: from this view width grass ends where a tuft is under a pixel (look.frames.grassWide);
    /// Near: full grass this near a low camera (look.frames.grassNear).</summary>
    public readonly record struct GrassZoom(float ViewWidth, float Hero, float Tuft, float Wide, float Near);
    public GrassZoom Zoom { get; set; } = new(0, 0, 0.6f, 150, 30);
    public bool DrawGrass { get; set; } = true;
    /// <summary>v0.3.8 (speed back, ground P8): far stones under this many pixels wide are drawn as an 8-triangle hull (look.frames.stoneHull; 0: never). FrameRenderer sets it.</summary>
    public float StoneHullPixels { get; set; } = 3;
    public long LastTriangles { get; private set; } public int LastTufts { get; private set; } public int LastStones { get; private set; }
    public long ShadowVersion => Tiles.HeightVersion + Trenches.Version;

    public GroundPass(GpuContext gpu, FrameLighting frame, Earth earth)
    {
        _gpu = gpu; _frame = frame; Earth = earth; var device = gpu.Device;
        try
        {
            Map = new LandMapGpu(gpu, glow: true); Tiles = new GroundTiles(gpu, earth); Trenches = new TrenchWorks(gpu, earth); Liquid = new Dirtside.Liquid.LiquidGpu(gpu, frame, earth);
            var folder = Path.Combine(AssetFolder.Find(), "textures", "ground");
            // v0.3.11 (load): unpacked side by side and sent in one go (they were read, unpacked and waited for one after another): colour, normal, colour, normal ..., then the noise.
            string[] files = [.. TextureFiles(folder).SelectMany(t => new[] { t.Item1, t.Item2 }), Path.Combine(folder, "noise.png")];
            _textures.AddRange(TextureLoad.UploadMany(gpu, TextureLoad.DecodeAll(files), [.. files.Select((_, i) => i < files.Length - 1 && i % 2 == 0)]));
            if (_textures[^1].Width != NoiseTexels) throw new InvalidDataException($"textures/ground/noise.png is {_textures[^1].Width} texels wide; the ground shaders are made for {NoiseTexels} (ground_common.glsl NOISE_TEXELS).");
            _nearest = Sync.CreateSampler(gpu, VkFilter.Nearest); _linear = Sync.CreateSampler(gpu, VkFilter.Linear);
            // Ten look-ups a pixel under a low camera: sixteen times anisotropic would cost more than the rest of the ground together.
            VkSampler Tiling(float anisotropy) => device.CreateSampler(new VkSamplerCreateInfo { MagFilter = VkFilter.Linear, MinFilter = VkFilter.Linear, MipmapMode = VkSamplerMipmapMode.Linear, AnisotropyEnable = anisotropy > 1, MaxAnisotropy = anisotropy, MaxLod = 16f }, null);
            _tileSampler = Tiling(4); _noiseSampler = Tiling(1);
            _patches = GroundTiles.HostBuffer(gpu, (long)MaxPatches * sizeof(GroundPatch), VkBufferUsageFlags.StorageBufferBit); _patch = (GroundPatch*)_patches.Data;
            _set = new DescriptorSets(gpu,
            [
                new Binding(VkDescriptorType.CombinedImageSampler, 1, Stages), new Binding(VkDescriptorType.CombinedImageSampler, 1, Stages), new Binding(VkDescriptorType.CombinedImageSampler, 1, Stages),
                new Binding(VkDescriptorType.CombinedImageSampler, 1, Stages), new Binding(VkDescriptorType.StorageBuffer, 1, Stages), new Binding(VkDescriptorType.CombinedImageSampler, _textures.Count, Stages),
                new Binding(VkDescriptorType.CombinedImageSampler, 1, Stages), new Binding(VkDescriptorType.CombinedImageSampler, 1, Stages),
                new Binding(VkDescriptorType.CombinedImageSampler, 1, Stages), /* v0.3.7 (F21): binding 8, where cracks glow (ground_common.glsl glowMap) */
            ]);
            const VkImageLayout read = VkImageLayout.ShaderReadOnlyOptimal;
            _set.WriteSampled(0, 0, Tiles.Heights.View, _nearest, read); _set.WriteSampled(0, 1, Tiles.Kinds.View, _linear, read); _set.WriteSampled(0, 2, Tiles.Shape.View, _linear, read); _set.WriteSampled(0, 3, Tiles.Soil.View, _linear, read);
            _set.WriteBuffer(0, 4, VkDescriptorType.StorageBuffer, _patches.Buffer, new ByteSize64((ulong)MaxPatches * (ulong)sizeof(GroundPatch)));
            for (var i = 0; i < _textures.Count; i++) _set.WriteImage(0, 5, VkDescriptorType.CombinedImageSampler, _textures[i].View, Texture.Layout, i == _textures.Count - 1 ? _noiseSampler : _tileSampler, i);
            _set.WriteSampled(0, 6, Map.Land.View, _linear, read); _set.WriteSampled(0, 7, Map.Seen.View, _linear, read); _set.WriteSampled(0, 8, Map.Glow!.View, _linear, read);
            _layout = device.CreatePipelineLayout([frame.Layout, _set.Layout, Liquid.SetLayout], [new VkPushConstantRange { StageFlags = Stages, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() }], null);

            var trench = new VertexInput(1, 3).AddBinding(0, ByteSize.Of<TrenchWorks.Vertex>(), VkVertexInputRate.Vertex)
                .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TrenchWorks.Vertex>(nameof(TrenchWorks.Vertex.Position)))
                .AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TrenchWorks.Vertex>(nameof(TrenchWorks.Vertex.Normal)))
                .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<TrenchWorks.Vertex>(nameof(TrenchWorks.Vertex.Along)));
            VkPipeline Colour(string v, string f, VertexInput? input, VkCullModeFlags cull) => Keep(Pipelines.CreateGraphics(gpu, _layout, v, f, input, SceneTargets.ColorFormat, SceneTargets.DepthFormat, cull, GraphicsOptions.TestOnly));
            VkPipeline Pre(string v, string f, VertexInput? input, VkCullModeFlags cull) => Keep(Pipelines.CreateGraphics(gpu, _layout, v, f, input, VkFormat.Undefined, SceneTargets.DepthFormat, cull));
            VkPipeline Cast(string v, string f, VertexInput? input) => Keep(Pipelines.CreateGraphics(gpu, _layout, v, f, input, VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions));
            _colour = Colour("ground.vert", "ground.frag", null, VkCullModeFlags.BackBit); if (gpu.RateTexel > 0) _colourRate = Keep(Pipelines.CreateGraphics(gpu, _layout, "ground.vert", "ground.frag", null, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit, GraphicsOptions.TestOnly with { RateImage = true })); /* v0.3.3 (v033-perf 2d) */
            // v0.3.8 (G23): the near-ground pipeline (ground_near.frag: the open ground with its relief), for the land within look.soil.nearDepth of the eye; with the rate
            // image where the card has one (only such pipelines may be bound in that scope; the image keeps near ground at full rate, it coarsens only far ground).
            // v0.3.8 (speed back, ground P1): split by feature, so each near square pays only for what can show on it: ground_relief.frag (the relief alone), and on a card
            // with rays ground_water.frag (the traced mirror alone) and ground_near.frag (both). Without rays no square is drawn with the mirror (DrawLand: waterReach 0).
            VkPipeline NearColour(string f) => Colour("ground.vert", f, null, VkCullModeFlags.BackBit);
            VkPipeline NearRated(string f) => gpu.RateTexel > 0 ? Keep(Pipelines.CreateGraphics(gpu, _layout, "ground.vert", f, null, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit, GraphicsOptions.TestOnly with { RateImage = true })) : default;
            _colourRelief = NearColour("ground_relief.frag"); _colourReliefRate = NearRated("ground_relief.frag");
            if (gpu.HasRays) { _colourNear = NearColour("ground_near.frag"); _colourNearRate = NearRated("ground_near.frag"); _colourWater = NearColour("ground_water.frag"); _colourWaterRate = NearRated("ground_water.frag"); }
            _prepass = Pre("ground.vert", "ground_depth.frag", null, VkCullModeFlags.BackBit); _prepassCut = Pre("ground.vert", "ground_depth_cut.frag", null, VkCullModeFlags.BackBit);
            _shadow = Cast("ground.vert", "ground_depth.frag", null); _shadowCut = Cast("ground.vert", "ground_depth_cut.frag", null); _sky = Colour("ground_sky.vert", "ground_sky.frag", null, VkCullModeFlags.None);
            _grass = Colour("ground_grass.vert", "ground_grass.frag", null, VkCullModeFlags.None); _grassPrepass = Pre("ground_grass.vert", "ground_depth.frag", null, VkCullModeFlags.None);
            _stones = Colour("ground_stones.vert", "ground_stones.frag", null, VkCullModeFlags.None); _stonesPrepass = Pre("ground_stones.vert", "ground_depth.frag", null, VkCullModeFlags.None); _stonesShadow = Cast("ground_stones.vert", "ground_depth.frag", null);
            var plant = new VertexInput(1, 3).AddBinding(0, ByteSize.Of<GlowPlants.Vertex>(), VkVertexInputRate.Vertex)
                .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<GlowPlants.Vertex>(nameof(GlowPlants.Vertex.Position)))
                .AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<GlowPlants.Vertex>(nameof(GlowPlants.Vertex.Normal)))
                .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<GlowPlants.Vertex>(nameof(GlowPlants.Vertex.Colour)));
            _plantMeshes = new GlowPlants.Meshes(gpu, Path.Combine(AssetFolder.Find(), "models"));
            _plants = Colour("ground_plants.vert", "ground_plants.frag", plant, VkCullModeFlags.None); _plantsPrepass = Pre("ground_plants.vert", "ground_depth.frag", plant, VkCullModeFlags.None);
            _trench = Colour("ground_trench.vert", "ground_trench.frag", trench, VkCullModeFlags.None); _trenchPrepass = Pre("ground_trench.vert", "ground_depth.frag", trench, VkCullModeFlags.None); _trenchShadow = Cast("ground_trench.vert", "ground_depth.frag", trench);

            _grid = GpuBuffer.CreateStatic<uint>(gpu, GridIndices(), VkBufferUsageFlags.IndexBufferBit);
            var blades = new List<uint>(); for (uint b = 0; b < GrassVertices; b += 5) blades.AddRange([b, b + 1, b + 2, b + 2, b + 1, b + 3, b + 2, b + 3, b + 4]);
            _grassIndex = GpuBuffer.CreateStatic<uint>(gpu, blades.ToArray(), VkBufferUsageFlags.IndexBufferBit);
            _stoneIndex = GpuBuffer.CreateStatic<uint>(gpu, [0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1, 0, 12, 14, 11, 13, 12, 5, 14, 13, 12, 13, 14, 0, 14, 16, 5, 15, 14, 1, 16, 15, 14, 15, 16, 0, 16, 18, 1, 17, 16, 7, 18, 17, 16, 17, 18, 0, 18, 20, 7, 19, 18, 10, 20, 19, 18, 19, 20, 0, 20, 12, 10, 21, 20, 11, 12, 21, 20, 21, 12, 1, 15, 23, 5, 22, 15, 9, 23, 22, 15, 22, 23, 5, 13, 25, 11, 24, 13, 4, 25, 24, 13, 24, 25, 11, 21, 27, 10, 26, 21, 2, 27, 26, 21, 26, 27, 10, 19, 29, 7, 28, 19, 6, 29, 28, 19, 28, 29, 7, 17, 31, 1, 30, 17, 8, 31, 30, 17, 30, 31, 3, 32, 34, 9, 33, 32, 4, 34, 33, 32, 33, 34, 3, 34, 36, 4, 35, 34, 2, 36, 35, 34, 35, 36, 3, 36, 38, 2, 37, 36, 6, 38, 37, 36, 37, 38, 3, 38, 40, 6, 39, 38, 8, 40, 39, 38, 39, 40, 3, 40, 32, 8, 41, 40, 9, 32, 41, 40, 41, 32, 4, 33, 25, 9, 22, 33, 5, 25, 22, 33, 22, 25, 2, 35, 27, 4, 24, 35, 11, 27, 24, 35, 24, 27, 6, 37, 29, 2, 26, 37, 10, 29, 26, 37, 26, 29, 8, 39, 31, 6, 28, 39, 7, 31, 28, 39, 28, 31, 9, 41, 23, 8, 30, 41, 1, 23, 30, 41, 30, 23,
                /* v0.3.8 (speed back, ground P8): the far lump's hull, 8 triangles over corners 0, 1, 2, 3, 4 and 6 (ground_stones.vert STONE_FOLD) */ 0, 1, 6, 0, 6, 2, 1, 0, 4, 0, 2, 4, 3, 4, 2, 3, 2, 6, 3, 6, 1, 4, 3, 1], VkBufferUsageFlags.IndexBufferBit);
        }
        catch { Dispose(); throw; }
    }

    private VkPipeline Keep(VkPipeline p) { _pipelines.Add(p); return p; }

    /// <summary>The square's triangles at every step, every second and every fourth (shadow maps), each with its skirt.</summary>
    private uint[] GridIndices()
    {
        var all = new List<uint>();
        for (var l = 0; l < 3; l++)
        {
            var s = 1 << l; var first = all.Count; uint V(int i, int j) => (uint)(j * Row + i);
            for (var j = 0; j < GroundTiles.Quads; j += s) for (var i = 0; i < GroundTiles.Quads; i += s) all.AddRange([V(i, j), V(i, j + s), V(i + s, j + s), V(i, j), V(i + s, j + s), V(i + s, j)]);
            for (var side = 0; side < 4; side++) for (var i = 0; i < GroundTiles.Quads; i += s)
            {
                var a = side == 0 ? V(i, 0) : side == 1 ? V(i, Row - 1) : side == 2 ? V(0, i) : V(Row - 1, i); var b = side == 0 ? V(i + s, 0) : side == 1 ? V(i + s, Row - 1) : side == 2 ? V(0, i + s) : V(Row - 1, i + s);
                var c = (uint)(Row * Row + side * Row + i); var d = c + (uint)s;
                if (side is 0 or 3) all.AddRange([a, b, c, b, d, c]); else all.AddRange([a, c, b, b, c, d]);
            }
            _strides[l] = (first, all.Count - first);
        }
        return all.ToArray();
    }

    // ------------------------------------------------------------------------------------------------ each frame

    /// <summary>Chooses what to draw and prepares uploads (before the frame is recorded).</summary>
    public void Prepare(in FrameInfo info)
    {
        _cursor = 0; _eye = info.CameraPosition; _pixel = 2 * MathF.Tan(info.FovDeg * MathF.PI / 360f) / info.ScreenHeight; LastTriangles = 0;
        var cascades = info.Cascaded ? info.Cascades.ViewProj : []; Span<Vector4> planes /* v0.2: with rays no square is kept for the cascades alone */ = stackalloc Vector4[6 * (1 + cascades.Length)]; MeshPass.FrustumPlanes(info.ViewProj, planes[..6]);
        for (var c = 0; c < cascades.Length; c++) MeshPass.FrustumPlanes(cascades[c], planes.Slice(6 * (c + 1), 6));
        var down = Math.Clamp(info.ViewProjNoJitter.M24 == 0 ? 1 : -new Vector3(info.ViewProjNoJitter.M14, info.ViewProjNoJitter.M24, info.ViewProjNoJitter.M34).Y, 0.1f, 1); Tiles.StepPixels = 4.5f / Math.Clamp(MathF.Sqrt(down), 0.33f, 1); _down = down; Tiles.Prepare(_eye, _pixel, planes); var t = Stopwatch.GetTimestamp(); Trenches.Prepare(Tiles.OriginX, Tiles.OriginZ); if (Rays is { } rays) (_rtGround ??= new Dirtside.Render.Rt.RtGround(_gpu, Earth)).Update(rays, info, Tiles.OriginX, Tiles.OriginZ); /* RT */ var u = Stopwatch.GetTimestamp(); Scatter(planes[..6]);
        Spent = new Vector3((float)Tiles.LastMs, (float)Stopwatch.GetElapsedTime(t, u).TotalMilliseconds, (float)Stopwatch.GetElapsedTime(u).TotalMilliseconds);
    }

    /// <summary>How near and how far the camera sees ground, by feeling along fifteen of its rays; in coarse steps, so shadow maps keep
    /// their size while the camera drifts. Sky counts as 8 km: beyond that shadows drown in the haze. From high up, as far as there is land below.</summary>
    public (float Near, float Far) Seen(OrbitCamera camera, float aspect)
    {
        var reach = camera.HasEye ? 1f : camera.Distance(aspect); var most = MathF.Max(8000, reach * 1.7f); var eye = camera.Position(aspect); var forward = -camera.Backward; var right = camera.Right; var up = Vector3.Cross(right, forward); var t = MathF.Tan(camera.FovDeg * MathF.PI / 360f); float near = most, far = 1;
        for (var y = -2; y <= 2; y++) for (var x = -1; x <= 1; x++)
        {
            var ray = forward + right * (x * t * aspect) + up * (y * 0.5f * t); var d = Math.Max(camera.HasEye ? 0.5f : 1, reach * 0.15f);
            for (; d < most; d *= 1.05f) { var p = eye + ray * d; if (p.Y < 420 && p.Y < Earth.Land.Height(p.X + Tiles.OriginX, p.Z + Tiles.OriginZ)) break; }
            near = Math.Min(near, d); far = Math.Max(far, Math.Min(d, most));
        }
        static float Step(float v, float by) => MathF.Pow(1.18f, MathF.Floor(MathF.Log(v) / MathF.Log(1.18f)) + by);
        return (Math.Max(Step(near * 0.94f, 0) - 5, 0.5f), Step(far * 1.04f, 1) + 8);
    }

    private static int Bucket(float want) => Math.Max(0, (int)MathF.Ceiling(MathF.Log(Math.Max(want, 4) / 4) / MathF.Log(1.3f)));
    private static int BucketSize(int b) => (int)MathF.Ceiling(4 * MathF.Pow(1.3f, b));

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)] private void Scatter(ReadOnlySpan<Vector4> camera)
    {
        _grassCells.Clear(); _stoneCells.Clear(); _plantCells.Clear(); LastTufts = LastStones = LastPlants = 0; var plantsNear = Math.Min(PlantsNear, GrassEnd); var plantsMost = Math.Max(0, PlantsMost);
        if (DrawGrass) foreach (var n in Tiles.Nodes)
        {
            if (n.Distance > GrassEnd || n.Size > 512 || !GroundTiles.BoxVisible(camera, n.Min, n.Max)) continue;
            var cells = (int)(n.Size / Cell);
            for (var j = 0; j < cells; j++) for (var i = 0; i < cells; i++)
            {
                var ox = i * Cell; var oz = j * Cell; var min = new Vector3(n.Corner.X + ox - 0.5f, n.Min.Y + 4, n.Corner.Y + oz - 0.5f); var max = new Vector3(min.X + Cell + 1, n.Max.Y - 4, min.Z + Cell + 1);
                var d = Vector3.Distance(_eye, Vector3.Clamp(_eye, min, max)); if (d > GrassEnd || !GroundTiles.BoxVisible(camera, min, max)) continue;
                var p = n.Patch; p.Place = new Vector4(n.Corner.X + ox, n.Corner.Y + oz, Cell, 0); p.Layers.Z = ox * p.Change.W; p.Layers.W = oz * p.Change.W; p.Change.X += ox * p.Change.Z; p.Change.Y += oz * p.Change.Z;
                // Density falls as tufts shrink on screen; the last stretch thins to nothing.
                // v0.3.8 (speed, G28): a low camera used to get fewer tufts everywhere; within look.frames.grassNear of the eye it keeps them all, times the close-up share (G05): past a
                // view of look.frames.grassWide the grass ends where a middling tuft (0.39 of the tuft height) would be under one rendered pixel, eased in over a quarter of that width.
                var low = Math.Clamp(_down * 1.1f + 0.35f, 0, 1); var z = Zoom; low += (1 - low) * z.Hero * Math.Clamp((z.Near * 1.25f - d) / Math.Max(z.Near * 0.25f, 0.01f), 0, 1); var tuftPixels = 0.39f * z.Tuft / Math.Max(d * _pixel, 1e-6f); var wide = Math.Clamp((z.ViewWidth - z.Wide) / Math.Max(z.Wide * 0.25f, 0.01f), 0, 1);
                var want = 26f * Cell * Cell * MathF.Min(1, MathF.Pow(24f / Math.Max(d, 1), 1.05f)) * Math.Clamp((GrassEnd - d) / (GrassEnd * 0.45f), 0, 1) * GrassDensity * low * (1 - wide * (1 - Math.Clamp((tuftPixels - 1) * 2, 0, 1)));
                if (want >= 3) { p.Place.W = want; _grassCells.Add((p, Bucket(want) + (d < 150 ? 100 : 0))); }
                // Stones: largest first, down to about one and a half pixels.
                var smallest = d * _pixel * 1.1f; var most = smallest <= 0.014f ? StoneMost : StoneMost * (1 - MathF.Pow(Math.Clamp((smallest - 0.014f) / 0.21f, 0, 1), 1 / 7f)); if (p.Layers.Y < 0) most = Math.Min(most, 70);
                var near = d < 48;
                if (most >= 4) { p.Place.W = most; _stoneCells.Add((p, Bucket(most) + (near ? 100 : 0))); }
                // v0.1.2 (night W1): glowing plants, fewer far off, thinning to none at look.day.plantNear; the cell's living ground decides on the card which stand.
                if (d < plantsNear && plantsMost > 0)
                {
                    var per = (int)MathF.Ceiling(plantsMost / 4f * MathF.Min(1, MathF.Pow(35f / Math.Max(d, 1), 0.9f)) * Math.Clamp((plantsNear - d) / (plantsNear * 0.3f), 0, 1));
                    if (per >= 1) { p.Place.W = per; _plantCells.Add((p, per + (d < 35 ? 0 : d < 110 ? 1 : 2) * 1000)); }
                }
            }
        }
        LastTufts = Fill(_grassCells, _grassBatches); LastStones = Fill(_stoneCells, _stoneBatches); LastPlants = FillPlants();
    }

    /// <summary>v0.1.2 (night W1): the plant cells into the patch buffer, one batch for each level of detail and number of plants a species.</summary>
    private int FillPlants()
    {
        _plantBatches.Clear(); _plantCells.Sort(static (a, b) => a.Key.CompareTo(b.Key)); var total = 0;
        for (var i = 0; i < _plantCells.Count;)
        {
            var first = _cursor; var key = _plantCells[i].Key; while (i < _plantCells.Count && _plantCells[i].Key == key && _cursor < MaxPatches - 8192) _patch[_cursor++] = _plantCells[i++].P;
            if (_cursor == first) break; _plantBatches.Add(new PlantBatch(first, _cursor - first, key % 1000, key / 1000)); total += (_cursor - first) * (key % 1000) * 4;
        }
        return total;
    }

    /// <summary>v0.1.2 (night W1): the glowing plants, species by species (push misc.x: plants a species * 4 + the species, misc.y: the first cell).</summary>
    private void Plants(CommandBuffer commands, VkPipeline pipeline, Push push)
    {
        if (_plantBatches.Count == 0) return; commands.BindPipeline(VkPipelineBindPoint.Graphics, pipeline); commands.BindVertexBuffers(0, [_plantMeshes.Vertices.Buffer], [new ByteSize64(0)]);
        commands.BindIndexBuffer(_plantMeshes.Indices.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        foreach (var b in _plantBatches) for (var s = 0; s < GlowPlants.Species.Length; s++)
        {
            var (first, count, offset) = _plantMeshes.Parts[s * GlowPlants.Levels + b.Lod]; if (count == 0) continue;
            push.Misc.X = b.Per * 4 + s; push.Misc.Y = b.First; push.Misc.Z = PlantsNear; commands.PushConstants(_layout, Stages, ByteSize.Zero, push); commands.DrawIndexed(count, b.Cells * b.Per, first, offset, 0); LastTriangles += (long)count / 3 * b.Cells * b.Per;
        }
    }
    private const float GrassEnd = 420f;

    private int Fill(List<(GroundPatch P, int Bucket)> cells, List<Batch> batches)
    {
        batches.Clear(); cells.Sort(static (a, b) => a.Bucket.CompareTo(b.Bucket)); var total = 0;
        for (var i = 0; i < cells.Count;)
        {
            var first = _cursor; var b = cells[i].Bucket; while (i < cells.Count && cells[i].Bucket == b && _cursor < MaxPatches - 8192) _patch[_cursor++] = cells[i++].P;
            if (_cursor == first) break; batches.Add(new Batch(first, _cursor - first, BucketSize(b % 100), b >= 100)); total += (_cursor - first) * BucketSize(b % 100);
        }
        return total;
    }

    /// <summary>First in the frame, outside any rendering scope.</summary>
    public void Record(CommandBuffer commands) { Tiles.Record(commands); Map.Record(commands); }

    private void Bind(CommandBuffer commands, Matrix4x4 viewProj, float shadow, out Push push)
    {
        static float Wrap(double v) => (float)(v - Math.Floor(v / 512) * 512);
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set, _set[0], Liquid.Set], []);
        push = new Push { ViewProj = viewProj, Origin = new Vector4(Wrap(Tiles.OriginX), Wrap(Tiles.OriginZ), (float)Tiles.OriginX, (float)Tiles.OriginZ), Misc = new Vector4(Map.Scale, Unseen, _pixel, shadow > 0 ? shadow : LookSlots.SoilNearDepth /* v0.3.8 (G23): the near relief's reach */) };
        commands.PushConstants(_layout, Stages, ByteSize.Zero, push);
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind)
    {
        var shadow = kind == DepthPassKind.Shadow; Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(viewProj, planes); Bind(commands, viewProj, shadow ? 1 : 0, out var push);
        var texel = shadow ? 2f / MathF.Max(new Vector3(viewProj.M11, viewProj.M21, viewProj.M31).Length(), 1e-6f) / 2048f : 0f;
        Land(commands, planes, shadow ? _shadow : _prepass, shadow ? _shadowCut : _prepassCut, texel); Trenches.Draw(commands, planes, shadow ? _trenchShadow : _trenchPrepass);
        if (!shadow) { Things(commands, _grassPrepass, _grassIndex, GrassVertices / 5 * 9, _grassBatches, push); Things(commands, _stonesPrepass, _stoneIndex, 0, _stoneBatches, push); Plants(commands, _plantsPrepass, push); }
        else if (texel < 0.06f) Things(commands, _stonesShadow, _stoneIndex, 0, _stoneBatches, push);
    }

    public void Draw(CommandBuffer commands, Matrix4x4 viewProj) { DrawLand(commands, viewProj, false); DrawRest(commands); }

    /// <summary>v0.3.3 (v033-perf 2d): whether the land can be shaded by a rate image (the card can: <see cref="GpuContext.RateTexel"/>).</summary>
    public bool Rated => !_colourRate.IsNull();

    /// <summary>v0.3.3 (v033-perf 2d): the land alone, first in the shading scope. <paramref name="rated"/>: in the scope with the rate image (SceneTargets.Begin with
    /// one), with the pipeline that reads it. Then <see cref="DrawRest"/> (the bindings carry over; with a rate image after SceneTargets.Again).</summary>
    public void DrawLand(CommandBuffer commands, Matrix4x4 viewProj, bool rated)
    {
        Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(viewProj, planes); Bind(commands, viewProj, 0, out _lastPush); _planes0 = planes[0]; _planes1 = planes[1]; _planes2 = planes[2]; _planes3 = planes[3]; _planes4 = planes[4]; _planes5 = planes[5];
        var land = rated && Rated ? _colourRate : _colour;
        // v0.3.8 (G23): the squares near the eye with the near-ground pipeline (ground_near.frag: every close-up feature), while the close-up share is on (never at
        // low quality): all squares within the relief's look.soil.nearDepth (it fades out by 0.8 of that itself), and (shore, G19b), on a card with rays, the squares
        // that may hold water (GroundTiles.Node.Water) out to the traced mirror's ShoreMirror.NearReach (frame.lookShore2.z, which the mirror fades out before) or
        // where a pixel is 12 cm, past which it is gone anyway. Dry squares past the relief keep ground.frag. A near feature that joins must keep within these
        // reaches (or add its own), or it shows a line where the squares end.
        // v0.3.8 (speed back, ground P1): each near square with the pipeline of only what can show on it (relief, mirror, or both); Land sorts them.
        var hero = HeroShare.Last.X > 0; var waterReach = hero && _gpu.HasRays ? MathF.Min(Dirtside.Render.ShoreMirror.NearReach, 0.12f / _pixel) : 0; var r = rated && Rated;
        Land(commands, planes, land, land, 0, new NearLand(r ? _colourReliefRate : _colourRelief, r ? _colourWaterRate : _colourWater, r ? _colourNearRate : _colourNear), hero ? LookSlots.SoilNearDepth : 0, waterReach);
    }

    /// <summary>v0.3.3 (v033-perf 2d): everything of the ground but the land: trenches, stones, grass, plants, the sky; then the patches go to the card.</summary>
    public void DrawRest(CommandBuffer commands)
    {
        ReadOnlySpan<Vector4> planes = [_planes0, _planes1, _planes2, _planes3, _planes4, _planes5]; var push = _lastPush;
        Trenches.Draw(commands, planes, _trench);
        Things(commands, _stones, _stoneIndex, 0, _stoneBatches, push); Things(commands, _grass, _grassIndex, GrassVertices / 5 * 9, _grassBatches, push); Plants(commands, _plants, push);
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _sky); commands.Draw(3, 1, 0, 0);
        _patches.Flush((long)_cursor * sizeof(GroundPatch));
    }
    private VkPipeline _colourRate, _colourNear, _colourNearRate, _colourRelief, _colourReliefRate, _colourWater, _colourWaterRate; private Vector4 _planes0, _planes1, _planes2, _planes3, _planes4, _planes5; private Push _lastPush;

    /// <summary>v0.3.8 (speed back, ground P1): the near-ground pipelines: the relief alone, the traced mirror alone, both.</summary>
    private readonly record struct NearLand(VkPipeline Relief, VkPipeline Water, VkPipeline Both);
    /// <summary>v0.3.8 (speed back, ground P1): this frame's squares in Land, by pipeline (far, relief, water, both), cut or not and level of detail: one walk over them.</summary>
    private readonly List<GroundTiles.Node>[] _landSets = [.. Enumerable.Range(0, 4 * 2 * 3).Select(_ => new List<GroundTiles.Node>())];

    /// <summary>Draws the squares this matrix sees. In a shadow map whose texels are coarser than the grid, with fewer triangles.
    /// v0.3.8 (G23): with <paramref name="near"/> pipelines, the squares within <paramref name="nearDepth"/> m of the eye are drawn with the near ground; (shore, G19b)
    /// so are the squares that may hold water within <paramref name="waterReach"/> m. v0.3.8 (speed back, ground P1): each with the one that has only what can show on
    /// it: wet = within waterReach and may hold water (Node.Water, or steep untouched land within nearDepth, where main's near shader had the mirror on every square);
    /// the relief alone (near, not wet), the mirror alone (wet, past nearDepth), both (near and wet), else ground.frag.
    /// Past nearDepth the relief is exactly 0 (it is gone by 0.8 of it), and where no water can stand the mirror never runs, so the picture is the same.</summary>
    private void Land(CommandBuffer commands, ReadOnlySpan<Vector4> planes, VkPipeline plain, VkPipeline cut, float texel, NearLand near = default, float nearDepth = 0, float waterReach = 0)
    {
        commands.BindIndexBuffer(_grid.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        var split = (nearDepth > 0 || waterReach > 0) && !near.Relief.IsNull();
        foreach (var set in _landSets) set.Clear();
        var nodes = Tiles.Nodes;
        for (var i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            // Untouched land is smooth: every fourth step is enough to throw its shadow.
            var step = n.Size / GroundTiles.Quads; var l = texel <= 0 ? 0 : n.Patch.Layers.Y < 0 ? 2 : step >= 4 * texel ? 0 : step * 2 >= 4 * texel ? 1 : 2; if (!GroundTiles.BoxVisible(planes, n.Min, n.Max)) continue;
            var close = split && n.Distance < nearDepth; var wet = split && n.Distance < waterReach && (n.Water || n.BaseSteep && close);
            var kind = close ? wet ? 3 : 1 : wet ? 2 : 0;
            _landSets[(kind * 2 + (n.Cut ? 1 : 0)) * 3 + l].Add(n);
        }
        for (var k = 0; k < _landSets.Length; k++)
        {
            var set = _landSets[k]; var first = _cursor;
            foreach (var n in set) { if (_cursor >= MaxPatches) break; _patch[_cursor++] = n.Patch; }
            if (_cursor == first) continue;
            int kind = k / 6, which = k / 3 % 2, l = k % 3;
            commands.BindPipeline(VkPipelineBindPoint.Graphics, kind == 1 ? near.Relief : kind == 2 ? near.Water : kind == 3 ? near.Both : which == 1 ? cut : plain); commands.DrawIndexed(_strides[l].Count, _cursor - first, _strides[l].First, 0, first); LastTriangles += (long)_strides[l].Count / 3 * (_cursor - first);
        }
    }

    /// <param name="indices">0: stones, rough lumps of 20 triangles or worn ones of 80 near the camera; v0.3.8 (speed back, ground P8) far ones under
    /// <see cref="StoneHullPixels"/> wide as a hull of 8 (a second draw of the same cells: misc.w tells each stone which of the two it is in, ground_stones.vert).</param>
    private void Things(CommandBuffer commands, VkPipeline pipeline, GpuBuffer index, int indices, List<Batch> batches, Push push)
    {
        if (batches.Count == 0) return; commands.BindPipeline(VkPipelineBindPoint.Graphics, pipeline); commands.BindIndexBuffer(index.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        foreach (var b in batches)
        {
            push.Misc.X = b.Count; push.Misc.Y = b.First; var hull = indices == 0 && !b.Near ? Math.Max(StoneHullPixels, 0) : 0; if (indices == 0) push.Misc.W = hull;
            commands.PushConstants(_layout, Stages, ByteSize.Zero, push); var n = indices > 0 ? b.Near ? indices : indices * 4 / 7 / 9 * 9 : b.Near ? 240 : 60; commands.DrawIndexed(n, b.Cells * b.Count, indices > 0 || !b.Near ? 0 : 60, 0, 0); LastTriangles += (long)n / 3 * b.Cells * b.Count;
            if (hull > 0) { push.Misc.W = -hull; commands.PushConstants(_layout, Stages, ByteSize.Zero, push); commands.DrawIndexed(24, b.Cells * b.Count, 300, 0, 0); }
        }
    }

    public void Dispose()
    {
        var device = _gpu.Device; foreach (var p in _pipelines) device.DestroyPipeline(p, null);
        _pipelines.Clear(); if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _grid?.Dispose(); _grassIndex?.Dispose(); _stoneIndex?.Dispose(); _plantMeshes?.Dispose(); _set?.Dispose(); _patches?.Dispose();
        if (!_nearest.IsNull()) device.DestroySampler(_nearest, null); if (!_linear.IsNull()) device.DestroySampler(_linear, null); if (!_tileSampler.IsNull()) device.DestroySampler(_tileSampler, null); if (!_noiseSampler.IsNull()) device.DestroySampler(_noiseSampler, null);
        _rtGround?.Dispose(); // RT
        foreach (var t in _textures) t.Dispose(); _textures.Clear(); Map?.Dispose(); Trenches?.Dispose(); Tiles?.Dispose(); Liquid?.Dispose();
    }
}
