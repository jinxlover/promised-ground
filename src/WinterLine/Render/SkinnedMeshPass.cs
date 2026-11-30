using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using WinterLine.Assets;
using WinterLine.Gfx;

namespace WinterLine.Render;

/// <summary>
/// One drawn skinned model: this frame's and last frame's model matrix, the index of this frame's and last frame's
/// pose in the bone palette given to <see cref="SkinnedMeshPass.Draw(Model, ReadOnlySpan{SkinnedInstance}, ReadOnlySpan{Matrix4x4})"/>
/// (pose k = palette entries k * joints .. k * joints + joints - 1), and the mesh params (x variation 0..1, y snow
/// bias, z camera fade, 1 = solid). Last frame's matrix and pose make the velocity (TAA); give the same as this
/// frame's for no motion. <paramref name="CullCentre"/> is the point (in the model frame) the culling sphere is centred
/// on; null: <see cref="SkinnedMeshPass.CullHeight"/> above the model origin. A ragdoll keeps its fall-start model
/// matrix while the body travels metres away, so it gives its posed hips here.
/// </summary>
public readonly record struct SkinnedInstance(Matrix4x4 Model, Matrix4x4 PrevModel, int PoseIndex, int PrevPoseIndex, Vector4 Params,
    Vector3? CullCentre = null, float CullRadius = 0f)
{
    /// <summary>Radius of the culling sphere (0: <see cref="SkinnedMeshPass.CullRadius"/>, a soldier's; vehicles give their own).</summary>
    public float Radius => CullRadius > 0f ? CullRadius : SkinnedMeshPass.CullRadius;
    /// <summary>World centre of the culling sphere (every pass, shadow cascades included).</summary>
    public Vector3 CullPoint => Vector3.Transform(CullCentre ?? new Vector3(0f, SkinnedMeshPass.CullHeight, 0f), Model);
}

/// <summary>
/// GPU-skinned meshes (the soldiers): an opaque pass (shaded by skinned.frag, i.e. mesh_surface.glsl with the scenery's materials, shared with
/// <see cref="MeshPass"/>), a sun shadow caster whose <see cref="ShadowVersion"/> changes with every new set of poses,
/// and a moving pass whose camera prepass also writes the velocity target. Instances and the bone palette are given
/// each frame on the CPU before rendering (host-visible buffers: one frame in flight, so the GPU has finished with
/// last frame's when they are rewritten). Each pass draws only the instances inside its own frustum.
/// </summary>
public sealed unsafe class SkinnedMeshPass : IOpaquePass, IMovingPass, IDisposable
{
    /// <summary>A soldier is culled with a sphere this big round a point this high above his model origin (prone,
    /// kneeling with the rifle out and running all fit).</summary>
    public const float CullRadius = 2.2f, CullHeight = 0.7f;

    [StructLayout(LayoutKind.Sequential)]
    private struct GpuInstance
    {
        public Matrix4x4 Model;
        public Matrix4x4 PrevModel;
        public Vector4 Params;
        public int Bone, PrevBone, Unused0, Unused1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SkinFrame
    {
        public Matrix4x4 ViewProjNoJitter;
        public Matrix4x4 PrevViewProj;
        public Vector4 Screen;
    }

    private sealed record GpuPart(int FirstIndex, int IndexCount, int VertexOffset, int Material, MeshPass.Push Push, bool DoubleSided);

    private sealed class Entry : IDisposable
    {
        public required Model Model;
        public required GpuBuffer Vertices, Skin, Indices;
        public required GpuPart[] Parts;
        public required int Joints;
        public SkinnedInstance[] Instances = [];
        public Matrix4x4[] Palette = [];
        public int PaletteOffset;
        public void Dispose()
        {
            Vertices.Dispose();
            Skin.Dispose();
            Indices.Dispose();
        }
    }

    /// <summary>A host-visible, persistently mapped storage or uniform buffer that grows (only between frames).</summary>
    private sealed class MappedBuffer(GpuContext gpu, VkBufferUsageFlags usage) : IDisposable
    {
        public VkBuffer Buffer;
        public VmaAllocation Allocation;
        public byte* Data;
        public long Capacity;

        /// <summary>True when the buffer was (re)made and descriptors must be written again.</summary>
        public bool Ensure(long bytes)
        {
            if (bytes <= Capacity && Data != null)
                return false;
            Dispose();
            var size = Math.Max(4096L, (long)BitOperations.RoundUpToPowerOf2((ulong)Math.Max(bytes, 1)));
            var result = gpu.Allocator.CreateBuffer(
                new VkBufferCreateInfo { Size = (ByteSize)size, Usage = usage },
                new VmaAllocationCreateInfo
                {
                    Usage = VmaMemoryUsage.Auto,
                    Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit,
                },
                out var buffer, out var allocation, out var info);
            if (result != VkResult.Success)
                throw new InvalidOperationException($"Could not create a skinning buffer of {size} bytes: {result}");
            Buffer = buffer;
            Allocation = allocation;
            Data = (byte*)info.PMappedData;
            Capacity = size;
            return true;
        }

        public void Flush(long bytes)
        {
            if (bytes > 0)
                gpu.Allocator.FlushAllocation(Allocation, ByteSize.Zero, (ByteSize)bytes);
        }

        public void Dispose()
        {
            if (Data == null)
                return;
            gpu.Allocator.DestroyBuffer(Buffer, Allocation);
            Data = null;
            Capacity = 0;
        }
    }

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly MeshPass _materials;
    private readonly DescriptorSets? _skinSet;
    private readonly VkPipelineLayout _colourLayout, _depthLayout;
    private readonly VkPipeline _colour, _colourTwoSided, _shadow, _velocity, _velocityTwoSided;
    private readonly MappedBuffer _instances, _palette, _frameUniform;
    private readonly Dictionary<Model, Entry> _entries = [];
    private int _instanceCursor, _instanceCapacity;

    /// <summary>Changes with every <see cref="Draw(Model, ReadOnlySpan{SkinnedInstance}, ReadOnlySpan{Matrix4x4})"/> (new poses
    /// or positions), so ShadowPass redraws the moving casters over its kept still cascades.</summary>
    public long ShadowVersion { get; private set; }
    public bool HasContent => _entries.Values.Any(e => e.Instances.Length > 0);
    public int InstanceCount => _entries.Values.Sum(e => e.Instances.Length);
    /// <summary>Triangles drawn by the last colour pass.</summary>
    public long LastTriangles { get; private set; }

    public SkinnedMeshPass(GpuContext gpu, FrameLighting frame, MeshPass materials)
    {
        _gpu = gpu;
        _frame = frame;
        _materials = materials;
        _instances = new MappedBuffer(gpu, VkBufferUsageFlags.StorageBufferBit);
        _palette = new MappedBuffer(gpu, VkBufferUsageFlags.StorageBufferBit);
        _frameUniform = new MappedBuffer(gpu, VkBufferUsageFlags.UniformBufferBit);
        var device = gpu.Device;
        try
        {
            _skinSet = new DescriptorSets(gpu,
            [
                new Binding(VkDescriptorType.StorageBuffer, 1, VkShaderStageFlags.VertexBit),
                new Binding(VkDescriptorType.StorageBuffer, 1, VkShaderStageFlags.VertexBit),
                new Binding(VkDescriptorType.UniformBuffer, 1, VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit),
            ]);
            var push = new VkPushConstantRange
            {
                StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit,
                Offset = (ByteSize)0,
                Size = ByteSize.Of<MeshPass.Push>(),
            };
            var materialLayout = materials.MaterialSets.Layout;
            _colourLayout = device.CreatePipelineLayout([frame.Layout, materialLayout, _skinSet.Layout], [push], null);
            _depthLayout = device.CreatePipelineLayout([materialLayout, _skinSet.Layout], [push], null);

            var input = VertexLayout(depthOnly: false);
            var depthInput = VertexLayout(depthOnly: true);
            _colour = Pipelines.CreateGraphics(gpu, _colourLayout, "skinned.vert", "skinned.frag", input,
                SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit, GraphicsOptions.TestOnly);
            _colourTwoSided = Pipelines.CreateGraphics(gpu, _colourLayout, "skinned.vert", "skinned.frag", input,
                SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.TestOnly);
            _shadow = Pipelines.CreateGraphics(gpu, _depthLayout, "skinned_depth.vert", "mesh_depth.frag", depthInput,
                VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions);
            _velocity = Pipelines.CreateGraphics(gpu, _depthLayout, "skinned_velocity.vert", "skinned_velocity.frag", depthInput,
                SceneTargets.VelocityFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit);
            _velocityTwoSided = Pipelines.CreateGraphics(gpu, _depthLayout, "skinned_velocity.vert", "skinned_velocity.frag", depthInput,
                SceneTargets.VelocityFormat, SceneTargets.DepthFormat, VkCullModeFlags.None);
            EnsureBuffers(256, 1024);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Binding 0 per vertex (MeshVertex), binding 1 per vertex (SkinVertex: joints, weights). The depth passes
    /// read only the position, the UV (alpha test) and the skin.</summary>
    private static VertexInput VertexLayout(bool depthOnly)
    {
        var input = new VertexInput(2, depthOnly ? 4 : 7)
            .AddBinding(0, ByteSize.Of<MeshVertex>(), VkVertexInputRate.Vertex)
            .AddBinding(1, ByteSize.Of<SkinVertex>(), VkVertexInputRate.Vertex)
            .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Position)))
            .AddAttribute(3, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Uv)))
            .AddAttribute(5, 1, VkFormat.R16G16B16A16UInt, ByteSize.OffsetOf<SkinVertex>(nameof(SkinVertex.Joint0)))
            .AddAttribute(6, 1, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<SkinVertex>(nameof(SkinVertex.Weights)));
        if (depthOnly)
            return input;
        return input
            .AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Normal)))
            .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Tangent)))
            .AddAttribute(4, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Color)));
    }

    /// <summary>
    /// Draws <paramref name="instances"/> of the skinned <paramref name="model"/> from now on (replacing any list given
    /// before for it; an empty list stops drawing it), posed by <paramref name="bonePalette"/>: skinning matrices
    /// (Pose.SkinMatrices) of whole poses, one block of the model's joints per pose. Uploads the model the first time.
    /// Throws <see cref="AssetException"/> for a model without a skin, with a material outside the library or an own set
    /// whose maps are missing (own sets load through <see cref="MeshPass.Resolve"/>, shared with the still meshes), and
    /// <see cref="ArgumentException"/> for a palette that is not whole poses or a pose index outside it.
    /// </summary>
    public void Draw(Model model, ReadOnlySpan<SkinnedInstance> instances, ReadOnlySpan<Matrix4x4> bonePalette)
    {
        var joints = model.Skeleton?.Names.Length ?? throw new AssetException(model.Path, "the model has no skin, so it cannot be animated");
        if (bonePalette.Length % joints != 0)
            throw new ArgumentException($"The bone palette has {bonePalette.Length} matrices, not whole poses of {joints} joints.", nameof(bonePalette));
        var poses = bonePalette.Length / joints;
        foreach (var i in instances)
            if (i.PoseIndex < 0 || i.PoseIndex >= poses || i.PrevPoseIndex < 0 || i.PrevPoseIndex >= poses)
                throw new ArgumentException($"Pose {i.PoseIndex} / {i.PrevPoseIndex} is outside the palette's {poses} poses.", nameof(instances));
        if (!_entries.TryGetValue(model, out var entry))
        {
            if (instances.IsEmpty)
                return;
            entry = Upload(model, joints);
            _entries[model] = entry;
        }
        // Same instances and poses as before (a paused scene, a repeated still): the kept shadow cascades stay valid.
        if (instances.SequenceEqual(entry.Instances) && bonePalette.SequenceEqual(entry.Palette))
            return;
        entry.Instances = instances.ToArray();
        entry.Palette = bonePalette.ToArray();
        ShadowVersion++;
    }

    private Entry Upload(Model model, int joints)
    {
        var vertices = new List<MeshVertex>();
        var skin = new List<SkinVertex>();
        var indices = new List<uint>();
        var parts = new List<GpuPart>();
        foreach (var part in model.Lods[0].Parts.Where(p => p.Vertices.Length > 0 && p.Indices.Length >= 3))
        {
            var (library, push, doubleSided) = _materials.Resolve(model, part.Material);
            push.Material.Y += 8f; // flag 8: skinned (skinned.frag takes texture patterns from the bind pose)
            parts.Add(new GpuPart(indices.Count, part.Indices.Length, vertices.Count, library, push, doubleSided));
            vertices.AddRange(part.Vertices);
            skin.AddRange(part.Skin ?? throw new AssetException(model.Path, "a part has no skin data"));
            indices.AddRange(part.Indices);
        }
        if (parts.Count == 0)
            throw new AssetException(model.Path, "the skinned model has no triangles");
        var vb = GpuBuffer.CreateStatic<MeshVertex>(_gpu, vertices.ToArray(), VkBufferUsageFlags.VertexBufferBit);
        GpuBuffer? sb = null;
        try
        {
            sb = GpuBuffer.CreateStatic<SkinVertex>(_gpu, skin.ToArray(), VkBufferUsageFlags.VertexBufferBit);
            var ib = GpuBuffer.CreateStatic<uint>(_gpu, indices.ToArray(), VkBufferUsageFlags.IndexBufferBit);
            return new Entry { Model = model, Vertices = vb, Skin = sb, Indices = ib, Parts = parts.ToArray(), Joints = joints };
        }
        catch
        {
            vb.Dispose();
            sb?.Dispose();
            throw;
        }
    }

    private void EnsureBuffers(int instances, int matrices)
    {
        var changed = _instances.Ensure((long)instances * sizeof(GpuInstance));
        changed |= _palette.Ensure((long)matrices * sizeof(Matrix4x4));
        changed |= _frameUniform.Ensure(sizeof(SkinFrame));
        _instanceCapacity = (int)(_instances.Capacity / sizeof(GpuInstance));
        if (!changed)
            return;
        // Between frames (the previous one has finished), so the set is not in use.
        _skinSet!.WriteBuffer(0, 0, VkDescriptorType.StorageBuffer, _instances.Buffer, new ByteSize64((ulong)_instances.Capacity));
        _skinSet.WriteBuffer(0, 1, VkDescriptorType.StorageBuffer, _palette.Buffer, new ByteSize64((ulong)_palette.Capacity));
        _skinSet.WriteUniform(0, 2, _frameUniform.Buffer, new ByteSize64((ulong)sizeof(SkinFrame)));
    }

    public void Prepare(in FrameInfo frame)
    {
        _instanceCursor = 0;
        LastTriangles = 0;
        var matrices = 0;
        var instances = 0;
        foreach (var e in _entries.Values)
        {
            e.PaletteOffset = matrices;
            matrices += e.Palette.Length;
            instances += e.Instances.Length;
        }
        // Worst case: every instance in all four cascades, the prepass and the colour pass.
        EnsureBuffers(Math.Max(1, instances * (ShadowPass.CascadeCount + 2)), Math.Max(1, matrices));
        var palette = (Matrix4x4*)_palette.Data;
        foreach (var e in _entries.Values)
            e.Palette.CopyTo(new Span<Matrix4x4>(palette + e.PaletteOffset, e.Palette.Length));
        _palette.Flush((long)matrices * sizeof(Matrix4x4));
        *(SkinFrame*)_frameUniform.Data = new SkinFrame
        {
            ViewProjNoJitter = frame.ViewProjNoJitter,
            PrevViewProj = frame.PrevViewProj,
            Screen = new Vector4(frame.ScreenWidth, frame.ScreenHeight, 1f / frame.ScreenWidth, 1f / frame.ScreenHeight),
        };
        _frameUniform.Flush(sizeof(SkinFrame));
    }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _colourLayout, 0, [_frame.Set], []);
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _colourLayout, 2, [_skinSet![0]], []);
        LastTriangles = Record(commands, frame.ViewProj, Pass.Colour);
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind)
    {
        // The camera prepass is drawn by DrawVelocityPrepass (FrameRenderer skips moving passes here).
        if (kind != DepthPassKind.Shadow)
            return;
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _depthLayout, 1, [_skinSet![0]], []);
        Record(commands, viewProj, Pass.Shadow);
    }

    public void DrawVelocityPrepass(CommandBuffer commands, in FrameInfo frame)
    {
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _depthLayout, 1, [_skinSet![0]], []);
        Record(commands, frame.ViewProj, Pass.Velocity);
    }

    private enum Pass { Shadow, Velocity, Colour }

    private long Record(CommandBuffer commands, Matrix4x4 viewProj, Pass pass)
    {
        Span<Vector4> planes = stackalloc Vector4[6];
        MeshPass.FrustumPlanes(viewProj, planes);
        long triangles = 0;
        var layout = pass == Pass.Colour ? _colourLayout : _depthLayout;
        var materialSet = pass == Pass.Colour ? 1 : 0;
        var stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
        var data = (GpuInstance*)_instances.Data;
        var bound = -1;
        foreach (var entry in _entries.Values)
        {
            var first = _instanceCursor;
            foreach (var i in entry.Instances)
            {
                if (!MeshPass.SphereVisible(planes, i.CullPoint, i.Radius))
                    continue;
                if (_instanceCursor >= _instanceCapacity)
                    break; // cannot happen: Prepare sized the buffer for the worst case
                data[_instanceCursor++] = new GpuInstance
                {
                    Model = i.Model,
                    PrevModel = i.PrevModel,
                    Params = pass == Pass.Shadow ? i.Params with { Z = 1f } : i.Params,
                    Bone = entry.PaletteOffset + i.PoseIndex * entry.Joints,
                    PrevBone = entry.PaletteOffset + i.PrevPoseIndex * entry.Joints,
                };
            }
            var count = _instanceCursor - first;
            if (count == 0)
                continue;
            commands.BindVertexBuffers(0, [entry.Vertices.Buffer, entry.Skin.Buffer], [new ByteSize64(0), new ByteSize64(0)]);
            commands.BindIndexBuffer(entry.Indices.Buffer, new ByteSize64(0), VkIndexType.UInt32);
            foreach (var part in entry.Parts)
            {
                var which = pass switch
                {
                    Pass.Shadow => 0,
                    Pass.Velocity => part.DoubleSided ? 2 : 1,
                    _ => part.DoubleSided ? 4 : 3,
                };
                if (which != bound)
                {
                    commands.BindPipeline(VkPipelineBindPoint.Graphics, which switch
                    {
                        0 => _shadow,
                        1 => _velocity,
                        2 => _velocityTwoSided,
                        3 => _colour,
                        _ => _colourTwoSided,
                    });
                    bound = which;
                }
                commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, layout, materialSet, [_materials.MaterialSets[part.Material]], []);
                commands.PushConstants(layout, stages, ByteSize.Zero, part.Push with { ViewProj = viewProj });
                commands.DrawIndexed(part.IndexCount, count, part.FirstIndex, part.VertexOffset, first);
                triangles += (long)part.IndexCount / 3 * count;
            }
        }
        _instances.Flush((long)_instanceCursor * sizeof(GpuInstance));
        return triangles;
    }

    /// <summary>Safe after a failed constructor: frees only what exists.</summary>
    public void Dispose()
    {
        var device = _gpu.Device;
        foreach (var e in _entries.Values)
            e.Dispose();
        _entries.Clear();
        foreach (var p in new[] { _velocityTwoSided, _velocity, _shadow, _colourTwoSided, _colour })
            if (!p.IsNull()) device.DestroyPipeline(p, null);
        if (!_depthLayout.IsNull()) device.DestroyPipelineLayout(_depthLayout, null);
        if (!_colourLayout.IsNull()) device.DestroyPipelineLayout(_colourLayout, null);
        _skinSet?.Dispose();
        _instances?.Dispose();
        _palette?.Dispose();
        _frameUniform?.Dispose();
    }
}
