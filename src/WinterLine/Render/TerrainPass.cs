using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using WinterLine.Assets;
using WinterLine.Gfx;
using WinterLine.Scene;

namespace WinterLine.Render;

/// <summary>
/// The ground: the terrain mesh with the trenches cut out of it, then the trench mesh (floors and walls), with the
/// textured snow, mud and wood materials in shaders/terrain.frag, lit by lighting.glsl's shade().
/// <see cref="DrawDepth"/> feeds the shadow cascades and the depth prepass; <see cref="Draw"/> shades (between
/// SceneTargets.Begin and End, after the prepass).
/// </summary>
public sealed unsafe class TerrainPass : IDepthCaster, IDisposable
{
    /// <summary>Push constants of terrain.vert, trench.vert and terrain.frag (80 bytes).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Push
    {
        public Matrix4x4 ViewProj;
        /// <summary>x <see cref="Terrain.TrenchFloorHalfWidth"/>, y <see cref="Terrain.TrenchTopHalfWidth"/>, z <see cref="Terrain.TrenchDepth"/>.</summary>
        public Vector4 Trench;
    }

    /// <summary>Push constants of shadow.vert / shadow.frag (80 bytes).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DepthPush
    {
        public Matrix4x4 ViewProj;
        /// <summary>x mode (0 ground, 1 trench, 2 solid), y floor half width, z top half width, w depth.</summary>
        public Vector4 Params;
    }

    /// <summary>
    /// Texture sets in binding order; each set is albedo (sRGB), normal (OpenGL convention) and AO/rough/metal.
    /// The shader's TEX_* indices follow this order.
    /// </summary>
    public static readonly string[] MaterialSets =
        ["snow_02", "snow_field_aerial", "brown_mud_03", "brown_mud_leaves_01", "weathered_brown_planks"];
    public static readonly (string File, bool Srgb)[] MapsPerSet = [("Diffuse.jpg", true), ("nor_gl.jpg", false), ("arm.jpg", false)];
    public static int TextureCount => MaterialSets.Length * MapsPerSet.Length;

    private static readonly Vector4 TrenchParams =
        new(Terrain.TrenchFloorHalfWidth, Terrain.TrenchTopHalfWidth, Terrain.TrenchDepth, 0f);

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly List<Texture> _textures = [];
    private readonly DescriptorSets? _materials;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipelineLayout _depthLayout, _groundDepthLayout;
    private readonly GroundMarksGpu? _marks;
    private readonly VkPipeline _groundPipeline, _trenchPipeline;
    private readonly VkPipeline _groundShadow, _trenchShadow, _groundPrepass, _trenchPrepass;
    private GpuBuffer? _groundVertices, _groundIndices, _trenchVertices, _trenchIndices;
    private int _groundIndexCount, _trenchIndexCount;
    private MeshChunk[] _groundChunks = [], _trenchChunks = [];
    private readonly List<(int First, int Count)> _runs = [];
    /// <summary>Ground cells (metres) for frustum culling.</summary>
    public const float ChunkMetres = 8f;

    public int TriangleCount => (_groundIndexCount + _trenchIndexCount) / 3;

    /// <summary>Changes when the ground meshes are rebuilt or a crater changes the ground (see
    /// <see cref="IDepthCaster.ShadowVersion"/>); footprints, ruts, scorch and melt only change the shading.</summary>
    public long ShadowVersion => _meshVersion + (_marks?.HeightVersion ?? 0);
    private long _meshVersion;

    /// <summary>The battle's marks drawn on the ground (null: none). Set once the scene's marks are known.</summary>
    public GroundMarks? Marks
    {
        get => _marksSource;
        set
        {
            _marksSource = value;
            _marks?.SetMarks(value);
        }
    }
    private GroundMarks? _marksSource;

    /// <summary>Texels of the marks uploaded for the last frame.</summary>
    public long LastMarksUploadTexels => _marks?.LastUploadTexels ?? 0;

    /// <summary>Loads the ground textures from <c>assets/textures</c>; a missing or broken file throws, naming it.</summary>
    public TerrainPass(GpuContext gpu, FrameLighting frame, Terrain terrain)
    {
        _gpu = gpu;
        _frame = frame;
        var device = gpu.Device;
        try
        {
            var folder = Path.Combine(AssetFolder.Find(), "textures");
            foreach (var set in MaterialSets)
            foreach (var (file, srgb) in MapsPerSet)
                _textures.Add(TextureLoad.FromFile(gpu, Path.Combine(folder, set, file), srgb));

            _materials = new DescriptorSets(gpu,
                [new Binding(VkDescriptorType.CombinedImageSampler, TextureCount, VkShaderStageFlags.FragmentBit)]);
            for (var i = 0; i < TextureCount; i++)
                _materials.WriteImage(0, 0, VkDescriptorType.CombinedImageSampler, _textures[i].View, Texture.Layout,
                    _textures[i].Sampler, i);

            _marks = new GroundMarksGpu(gpu);
            _layout = device.CreatePipelineLayout(
                [frame.Layout, _materials.Layout, _marks.Layout],
                [PushRange(ByteSize.Of<Push>())],
                null);
            _depthLayout = device.CreatePipelineLayout([], [PushRange(ByteSize.Of<DepthPush>())], null);
            _groundDepthLayout = device.CreatePipelineLayout([_marks.Layout], [PushRange(ByteSize.Of<DepthPush>())], null);

            var groundInput = new VertexInput(1, 4)
                .AddBinding(0, ByteSize.Of<TerrainVertex>(), VkVertexInputRate.Vertex)
                .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Position)))
                .AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Normal)))
                .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Masks)))
                .AddAttribute(3, 0, VkFormat.R32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.TrenchDistance)));
            _groundPipeline = Pipelines.CreateGraphics(gpu, _layout, "terrain.vert", "terrain.frag", groundInput,
                SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit, GraphicsOptions.TestOnly);

            var trenchInput = new VertexInput(1, 6)
                .AddBinding(0, ByteSize.Of<TrenchVertex>(), VkVertexInputRate.Vertex)
                .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Position)))
                .AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Normal)))
                .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Tangent)))
                .AddAttribute(3, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Uv)))
                .AddAttribute(4, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Cut)))
                .AddAttribute(5, 0, VkFormat.R32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Kind)));
            _trenchPipeline = Pipelines.CreateGraphics(gpu, _layout, "trench.vert", "terrain.frag", trenchInput,
                SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit, GraphicsOptions.TestOnly);

            // Depth only: position plus cut distances (location 1).
            var groundDepthInput = new VertexInput(1, 2)
                .AddBinding(0, ByteSize.Of<TerrainVertex>(), VkVertexInputRate.Vertex)
                .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Position)))
                .AddAttribute(1, 0, VkFormat.R32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.TrenchDistance)));
            var trenchDepthInput = new VertexInput(1, 2)
                .AddBinding(0, ByteSize.Of<TrenchVertex>(), VkVertexInputRate.Vertex)
                .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Position)))
                .AddAttribute(1, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Cut)));
            _groundShadow = Pipelines.CreateGraphics(gpu, _groundDepthLayout, "terrain_depth.vert", "shadow.frag", groundDepthInput,
                VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions);
            _trenchShadow = Pipelines.CreateGraphics(gpu, _depthLayout, "shadow.vert", "shadow.frag", trenchDepthInput,
                VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions);
            _groundPrepass = Pipelines.CreateGraphics(gpu, _groundDepthLayout, "terrain_depth.vert", "shadow.frag", groundDepthInput,
                VkFormat.Undefined, SceneTargets.DepthFormat, VkCullModeFlags.BackBit);
            _trenchPrepass = Pipelines.CreateGraphics(gpu, _depthLayout, "shadow.vert", "shadow.frag", trenchDepthInput,
                VkFormat.Undefined, SceneTargets.DepthFormat, VkCullModeFlags.BackBit);

            Upload(terrain);
            Marks = terrain.Marks;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static VkPushConstantRange PushRange(ByteSize size) => new()
    {
        StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit,
        Offset = (ByteSize)0,
        Size = size,
    };

    /// <summary>Rebuilds both meshes after the terrain changed (for example after <see cref="Terrain.AddCrater"/>).</summary>
    public void Rebuild(Terrain terrain)
    {
        _gpu.Device.WaitIdle();
        DisposeMeshes();
        Upload(terrain);
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind)
    {
        var shadow = kind == DepthPassKind.Shadow;
        var push = new DepthPush { ViewProj = viewProj };
        var stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;

        Span<Vector4> planes = stackalloc Vector4[6];
        MeshPass.FrustumPlanes(viewProj, planes);

        push.Params = new Vector4(0f, TrenchParams.X, TrenchParams.Y, TrenchParams.Z);
        commands.BindPipeline(VkPipelineBindPoint.Graphics, shadow ? _groundShadow : _groundPrepass);
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _groundDepthLayout, 0, [_marks!.Set], []);
        commands.PushConstants(_groundDepthLayout, stages, ByteSize.Zero, push);
        DrawGround(commands, planes);

        push.Params.X = 1f;
        commands.BindPipeline(VkPipelineBindPoint.Graphics, shadow ? _trenchShadow : _trenchPrepass);
        commands.PushConstants(_depthLayout, stages, ByteSize.Zero, push);
        DrawTrench(commands, planes);
    }

    public void Draw(CommandBuffer commands, Matrix4x4 viewProj)
    {
        var push = new Push { ViewProj = viewProj, Trench = TrenchParams };
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set, _materials![0], _marks!.Set], []);
        commands.PushConstants(_layout, VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, ByteSize.Zero, push);

        Span<Vector4> planes = stackalloc Vector4[6];
        MeshPass.FrustumPlanes(viewProj, planes);
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _groundPipeline);
        DrawGround(commands, planes);
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _trenchPipeline);
        DrawTrench(commands, planes);
    }

    /// <summary>Triangles drawn by the last call that drew the ground and trenches (culled by cell).</summary>
    public long LastTriangles { get; private set; }

    private void DrawGround(CommandBuffer commands, ReadOnlySpan<Vector4> planes)
    {
        commands.BindVertexBuffers(0, [_groundVertices!.Buffer], [new ByteSize64(0)]);
        commands.BindIndexBuffer(_groundIndices!.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        LastTriangles = DrawRuns(commands, _groundChunks, planes);
    }

    private void DrawTrench(CommandBuffer commands, ReadOnlySpan<Vector4> planes)
    {
        commands.BindVertexBuffers(0, [_trenchVertices!.Buffer], [new ByteSize64(0)]);
        commands.BindIndexBuffer(_trenchIndices!.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        LastTriangles += DrawRuns(commands, _trenchChunks, planes);
    }

    /// <summary>Set false to draw every cell (for proving culling changes no pixel).</summary>
    public bool Culling { get; set; } = true;

    private long DrawRuns(CommandBuffer commands, MeshChunk[] chunks, ReadOnlySpan<Vector4> planes)
    {
        if (Culling)
            MeshChunks.VisibleRuns(chunks, planes, _runs);
        else
        {
            _runs.Clear();
            if (chunks.Length > 0)
                _runs.Add((0, chunks[^1].FirstIndex + chunks[^1].IndexCount));
        }
        long indices = 0;
        foreach (var (first, count) in _runs)
        {
            commands.DrawIndexed(count, 1, first, 0, 0);
            indices += count;
        }
        return indices / 3;
    }

    /// <summary>Brings the marks to the frame's time on the CPU (before the frame is recorded).</summary>
    public void PrepareMarks(float time) => _marks?.Prepare(time);

    /// <summary>Uploads what changed in the marks (first in the frame, outside any rendering scope).</summary>
    public void RecordMarks(CommandBuffer commands) => _marks?.Record(commands);

    private void Upload(Terrain terrain)
    {
        _meshVersion++;
        // Both meshes are split into ground cells so each pass draws only what its frustum holds.
        var ground = TerrainMesh.Build(terrain);
        var (groundIndices, groundChunks) = MeshChunks.Build(i => ground.Vertices[i].Position, ground.Indices, ChunkMetres);
        _groundVertices = GpuBuffer.CreateStatic<TerrainVertex>(_gpu, ground.Vertices, VkBufferUsageFlags.VertexBufferBit);
        _groundIndices = GpuBuffer.CreateStatic<uint>(_gpu, groundIndices, VkBufferUsageFlags.IndexBufferBit);
        _groundIndexCount = groundIndices.Length;
        _groundChunks = groundChunks;

        var trench = TrenchMesh.Build(terrain);
        var (trenchIndices, trenchChunks) = MeshChunks.Build(i => trench.Vertices[i].Position, trench.Indices, ChunkMetres);
        _trenchVertices = GpuBuffer.CreateStatic<TrenchVertex>(_gpu, trench.Vertices, VkBufferUsageFlags.VertexBufferBit);
        _trenchIndices = GpuBuffer.CreateStatic<uint>(_gpu, trenchIndices, VkBufferUsageFlags.IndexBufferBit);
        _trenchIndexCount = trenchIndices.Length;
        _trenchChunks = trenchChunks;
    }

    private void DisposeMeshes()
    {
        _groundVertices?.Dispose();
        _groundIndices?.Dispose();
        _trenchVertices?.Dispose();
        _trenchIndices?.Dispose();
        _groundVertices = _groundIndices = _trenchVertices = _trenchIndices = null;
    }

    public void Dispose()
    {
        var device = _gpu.Device;
        DisposeMeshes();
        foreach (var p in new[] { _trenchPrepass, _groundPrepass, _trenchShadow, _groundShadow, _trenchPipeline, _groundPipeline })
            if (!p.IsNull()) device.DestroyPipeline(p, null);
        if (!_depthLayout.IsNull()) device.DestroyPipelineLayout(_depthLayout, null);
        if (!_groundDepthLayout.IsNull()) device.DestroyPipelineLayout(_groundDepthLayout, null);
        _marks?.Dispose();
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _materials?.Dispose();
        foreach (var texture in _textures)
            texture.Dispose();
        _textures.Clear();
    }
}
