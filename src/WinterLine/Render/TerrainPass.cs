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
/// Draws the ground into <see cref="SceneTargets"/> (call between Begin and End): the terrain mesh with the
/// trenches cut out of it, then the trench mesh (floors and walls), both with the textured snow, mud and wood
/// materials in shaders/terrain.frag.
/// </summary>
public sealed unsafe class TerrainPass : IDisposable
{
    /// <summary>Push constants shared with shaders/terrain.vert, trench.vert and terrain.frag (128 bytes).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Push
    {
        public Matrix4x4 ViewProj;
        /// <summary>xyz toward the sun; w = <see cref="Terrain.TrenchFloorHalfWidth"/>.</summary>
        public Vector4 SunDirection;
        /// <summary>rgb sun radiance; w = <see cref="Terrain.TrenchTopHalfWidth"/>.</summary>
        public Vector4 SunColour;
        /// <summary>rgb sky fill; w = <see cref="Terrain.TrenchDepth"/>.</summary>
        public Vector4 SkyColour;
        /// <summary>xyz camera position; w unused.</summary>
        public Vector4 Camera;
    }

    /// <summary>
    /// Texture sets in binding order; each set is albedo (sRGB), normal (OpenGL convention) and AO/rough/metal.
    /// The shader's TEX_* indices follow this order.
    /// </summary>
    public static readonly string[] MaterialSets =
        ["snow_02", "snow_field_aerial", "brown_mud_03", "brown_mud_leaves_01", "weathered_brown_planks"];
    public static readonly (string File, bool Srgb)[] MapsPerSet = [("Diffuse.jpg", true), ("nor_gl.jpg", false), ("arm.jpg", false)];
    public static int TextureCount => MaterialSets.Length * MapsPerSet.Length;

    private readonly GpuContext _gpu;
    private readonly List<Texture> _textures = [];
    private readonly VkDescriptorSetLayout _setLayout;
    private readonly VkDescriptorPool _pool;
    private readonly VkDescriptorSet _set;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _groundPipeline;
    private readonly VkPipeline _trenchPipeline;
    private GpuBuffer? _groundVertices, _groundIndices, _trenchVertices, _trenchIndices;
    private int _groundIndexCount, _trenchIndexCount;

    /// <summary>Toward the sun: low (18 degrees) from the upper left of the default view, so shadows fall to the lower right.</summary>
    public Vector3 SunDirection { get; set; } = Vector3.Normalize(new Vector3(-0.55f, 0.36f, -0.83f));
    public Vector3 SunColour { get; set; } = new(2.9f, 2.75f, 2.5f);
    public Vector3 SkyColour { get; set; } = new(0.42f, 0.48f, 0.6f);

    public int TriangleCount => (_groundIndexCount + _trenchIndexCount) / 3;

    /// <summary>Loads the ground textures from <c>assets/textures</c>; a missing or broken file throws, naming it.</summary>
    public TerrainPass(GpuContext gpu, Terrain terrain)
    {
        _gpu = gpu;
        var device = gpu.Device;
        try
        {
            var folder = Path.Combine(AssetFolder.Find(), "textures");
            foreach (var set in MaterialSets)
            foreach (var (file, srgb) in MapsPerSet)
                _textures.Add(TextureLoad.FromFile(gpu, Path.Combine(folder, set, file), srgb));

            var binding = new VkDescriptorSetLayoutBinding
            {
                Binding = 0,
                DescriptorType = VkDescriptorType.CombinedImageSampler,
                DescriptorCount = TextureCount,
                StageFlags = VkShaderStageFlags.FragmentBit,
            };
            _setLayout = device.CreateDescriptorSetLayout(
                new VkDescriptorSetLayoutCreateInfo { BindingCount = 1, Bindings = &binding }, null);

            var poolSize = new VkDescriptorPoolSize { Type = VkDescriptorType.CombinedImageSampler, DescriptorCount = TextureCount };
            _pool = device.CreateDescriptorPool(
                new VkDescriptorPoolCreateInfo { MaxSets = 1, PoolSizeCount = 1, PoolSizes = &poolSize }, null);

            var setLayout = _setLayout;
            var sets = new VkDescriptorSet[1];
            device.AllocateDescriptorSets(
                new VkDescriptorSetAllocateInfo { DescriptorPool = _pool, DescriptorSetCount = 1, SetLayouts = &setLayout },
                sets);
            _set = sets[0];

            var imageInfos = stackalloc VkDescriptorImageInfo[TextureCount];
            for (var i = 0; i < TextureCount; i++)
                imageInfos[i] = new VkDescriptorImageInfo
                {
                    Sampler = _textures[i].Sampler,
                    ImageView = _textures[i].View,
                    ImageLayout = Texture.Layout,
                };
            device.UpdateDescriptorSets(
                [
                    new VkWriteDescriptorSet
                    {
                        DstSet = _set,
                        DstBinding = 0,
                        DescriptorCount = TextureCount,
                        DescriptorType = VkDescriptorType.CombinedImageSampler,
                        ImageInfo = imageInfos,
                    },
                ],
                []);

            _layout = device.CreatePipelineLayout(
                [_setLayout],
                [
                    new VkPushConstantRange
                    {
                        StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit,
                        Offset = (ByteSize)0,
                        Size = ByteSize.Of<Push>(),
                    },
                ],
                null);

            var groundInput = new VertexInput(1, 4)
                .AddBinding(0, ByteSize.Of<TerrainVertex>(), VkVertexInputRate.Vertex)
                .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Position)))
                .AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Normal)))
                .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.Masks)))
                .AddAttribute(3, 0, VkFormat.R32SFloat, ByteSize.OffsetOf<TerrainVertex>(nameof(TerrainVertex.TrenchDistance)));
            _groundPipeline = Pipelines.CreateGraphics(gpu, _layout, "terrain.vert", "terrain.frag", groundInput,
                SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit);

            var trenchInput = new VertexInput(1, 6)
                .AddBinding(0, ByteSize.Of<TrenchVertex>(), VkVertexInputRate.Vertex)
                .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Position)))
                .AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Normal)))
                .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Tangent)))
                .AddAttribute(3, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Uv)))
                .AddAttribute(4, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Cut)))
                .AddAttribute(5, 0, VkFormat.R32SFloat, ByteSize.OffsetOf<TrenchVertex>(nameof(TrenchVertex.Kind)));
            _trenchPipeline = Pipelines.CreateGraphics(gpu, _layout, "trench.vert", "terrain.frag", trenchInput,
                SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit);

            Upload(terrain);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Rebuilds both meshes after the terrain changed (for example after <see cref="Terrain.AddCrater"/>).</summary>
    public void Rebuild(Terrain terrain)
    {
        _gpu.Device.WaitIdle();
        DisposeMeshes();
        Upload(terrain);
    }

    public void Draw(CommandBuffer commands, Matrix4x4 viewProj, Vector3 cameraPosition)
    {
        var push = new Push
        {
            ViewProj = viewProj,
            SunDirection = new Vector4(Vector3.Normalize(SunDirection), Terrain.TrenchFloorHalfWidth),
            SunColour = new Vector4(SunColour, Terrain.TrenchTopHalfWidth),
            SkyColour = new Vector4(SkyColour, Terrain.TrenchDepth),
            Camera = new Vector4(cameraPosition, 0f),
        };

        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_set], []);
        commands.PushConstants(_layout, VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, ByteSize.Zero, push);

        commands.BindPipeline(VkPipelineBindPoint.Graphics, _groundPipeline);
        commands.BindVertexBuffers(0, [_groundVertices!.Buffer], [new ByteSize64(0)]);
        commands.BindIndexBuffer(_groundIndices!.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        commands.DrawIndexed(_groundIndexCount, 1, 0, 0, 0);

        commands.BindPipeline(VkPipelineBindPoint.Graphics, _trenchPipeline);
        commands.BindVertexBuffers(0, [_trenchVertices!.Buffer], [new ByteSize64(0)]);
        commands.BindIndexBuffer(_trenchIndices!.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        commands.DrawIndexed(_trenchIndexCount, 1, 0, 0, 0);
    }

    private void Upload(Terrain terrain)
    {
        var ground = TerrainMesh.Build(terrain);
        _groundVertices = GpuBuffer.CreateStatic<TerrainVertex>(_gpu, ground.Vertices, VkBufferUsageFlags.VertexBufferBit);
        _groundIndices = GpuBuffer.CreateStatic<uint>(_gpu, ground.Indices, VkBufferUsageFlags.IndexBufferBit);
        _groundIndexCount = ground.Indices.Length;

        var trench = TrenchMesh.Build(terrain);
        _trenchVertices = GpuBuffer.CreateStatic<TrenchVertex>(_gpu, trench.Vertices, VkBufferUsageFlags.VertexBufferBit);
        _trenchIndices = GpuBuffer.CreateStatic<uint>(_gpu, trench.Indices, VkBufferUsageFlags.IndexBufferBit);
        _trenchIndexCount = trench.Indices.Length;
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
        if (!_trenchPipeline.IsNull()) device.DestroyPipeline(_trenchPipeline, null);
        if (!_groundPipeline.IsNull()) device.DestroyPipeline(_groundPipeline, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        if (!_pool.IsNull()) device.DestroyDescriptorPool(_pool, null);
        if (!_setLayout.IsNull()) device.DestroyDescriptorSetLayout(_setLayout, null);
        foreach (var texture in _textures)
            texture.Dispose();
        _textures.Clear();
    }
}
