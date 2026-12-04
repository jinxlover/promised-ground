using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;
using Dirtside.Render;

namespace Dirtside.Gore;

/// <summary>A buffer the processor writes in place and the card reads (in card memory where the PC allows it).
/// One frame is in flight at a time, so writing between frames is safe.</summary>
public sealed unsafe class LiveBuffer<T> : IDisposable where T : unmanaged
{
    private readonly GpuContext _gpu; private readonly VmaAllocation _allocation;
    public VkBuffer Buffer { get; }
    public int Length { get; }
    public T* Data { get; }
    public Span<T> Span => new(Data, Length);
    public ByteSize64 Bytes => new((ulong)Length * (ulong)sizeof(T));

    public LiveBuffer(GpuContext gpu, int length, VkBufferUsageFlags usage = VkBufferUsageFlags.StorageBufferBit)
    {
        _gpu = gpu; Length = length;
        var result = gpu.Allocator.CreateBuffer(new VkBufferCreateInfo { Size = (ByteSize)((long)length * sizeof(T)), Usage = usage },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice, Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit },
            out var buffer, out var allocation, out var info);
        if (result != VkResult.Success) throw new InvalidOperationException($"Could not create a gore buffer: {result}");
        Buffer = buffer; _allocation = allocation; Data = (T*)info.PMappedData; Span.Clear();
    }

    public void Flush() => _gpu.Allocator.FlushAllocation(_allocation, ByteSize.Zero, (ByteSize)((long)Length * sizeof(T)));
    public void Dispose() => _gpu.Allocator.DestroyBuffer(Buffer, _allocation);
}

/// <summary>Mirrors GoreParams in shaders/gore_common.glsl.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GoreParams
{
    /// <summary>xy: map point that is the picture's origin. z time, w time of the frame before.</summary>
    public Vector4 Origin;
    /// <summary>Stain layers, finest first: x, z of the corner (map metres), size (m), texel (m).</summary>
    public Vector4 Layer0, Layer1, Layer2;
    /// <summary>Ground heights: corner x, z, cell (m), cells a side.</summary>
    public Vector4 Heights;
    /// <summary>x pixels a metre covers one metre from the eye.</summary>
    public Vector4 View;
}

[StructLayout(LayoutKind.Sequential)]
public struct GorePush
{
    public Matrix4x4 ViewProj;
    /// <summary>xyz the eye (w 1) or the direction towards the sun (w 0).</summary>
    public Vector4 Eye;
    /// <summary>x 0 colour and prepass, 1 shadow; y grid width, z grid length, w metres a shadow texel covers.</summary>
    public Vector4 Info;
}

/// <summary>What every gore pass shares: one descriptor set with all gore buffers and images, one pipeline layout.</summary>
public sealed unsafe class GoreGpu : IDisposable
{
    public const VkShaderStageFlags Stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
    public readonly GpuContext Gpu; public readonly FrameLighting Frame;
    public readonly DescriptorSets Sets; public readonly VkPipelineLayout Layout;
    public readonly LiveBuffer<GoreParams> Params;
    private readonly VkSampler _wrap, _point; private readonly List<VkPipeline> _made = [];

    public GoreGpu(GpuContext gpu, FrameLighting frame, SceneTargets scene, VkDescriptorSetLayout materials)
    {
        Gpu = gpu; Frame = frame; Params = new LiveBuffer<GoreParams>(gpu, 1);
        var b = new Binding(VkDescriptorType.StorageBuffer, 1, Stages); var t = new Binding(VkDescriptorType.CombinedImageSampler, 1, Stages);
        Sets = new DescriptorSets(gpu, [b, b, b, b, b, b, b, t, t, t, t, b, b]);
        var push = new VkPushConstantRange { StageFlags = Stages, Offset = ByteSize.Zero, Size = ByteSize.Of<GorePush>() };
        Layout = gpu.Device.CreatePipelineLayout([frame.Layout, Sets.Layout, materials], [push], null);
        _point = Sync.CreateSampler(gpu, VkFilter.Nearest);
        _wrap = gpu.Device.CreateSampler(new VkSamplerCreateInfo
        {
            MagFilter = VkFilter.Linear, MinFilter = VkFilter.Linear, MipmapMode = VkSamplerMipmapMode.Nearest,
            AddressModeU = VkSamplerAddressMode.Repeat, AddressModeV = VkSamplerAddressMode.Repeat, AddressModeW = VkSamplerAddressMode.Repeat,
        }, null);
        Buffer(0, Params); Sets.WriteSampled(0, 10, scene.DepthView, _point, SceneTargets.DepthReadLayout);
    }

    public void Buffer<T>(int binding, LiveBuffer<T> buffer) where T : unmanaged => Sets.WriteBuffer(0, binding, VkDescriptorType.StorageBuffer, buffer.Buffer, buffer.Bytes);
    public void Image(int binding, VkImageView view) => Sets.WriteSampled(0, binding, view, _wrap, VkImageLayout.ShaderReadOnlyOptimal);

    public VkPipeline Pipeline(string vert, string frag, VkFormat colour, VkFormat depth, GraphicsOptions options, VertexInput? input = null, VkCullModeFlags cull = VkCullModeFlags.None)
    {
        var p = Pipelines.CreateGraphics(Gpu, Layout, vert, frag, input, colour, depth, cull, options); _made.Add(p); return p;
    }

    public void Bind(CommandBuffer c) => c.BindDescriptorSets(VkPipelineBindPoint.Graphics, Layout, 0, [Frame.Set, Sets[0]], []);
    public void Push(CommandBuffer c, in GorePush push) => c.PushConstants(Layout, Stages, ByteSize.Zero, push);

    public void Dispose()
    {
        foreach (var p in _made) Gpu.Device.DestroyPipeline(p, null);
        Gpu.Device.DestroyPipelineLayout(Layout, null); Sets.Dispose(); Params.Dispose();
        Gpu.Device.DestroySampler(_wrap, null); Gpu.Device.DestroySampler(_point, null);
    }
}

/// <summary>Chance for the picture only (the rules have their own): fast, repeatable.</summary>
public struct Roll(uint seed)
{
    private uint _s = seed * 2654435761u | 1u;
    public uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
    public float Unit() => (Next() >> 8) * (1f / 16777216f);
    public float Range(float a, float b) => a + (b - a) * Unit();
    /// <summary>-1..1, mostly near 0.</summary>
    public float Bell() => (Unit() + Unit() + Unit()) * (2f / 3f) - 1f;
    public bool Chance(float p) => Unit() < p;
    public int Below(int n) => (int)(Next() >> 8) % n;
    public Vector3 Ball() { while (true) { var v = new Vector3(Unit(), Unit(), Unit()) * 2f - Vector3.One; if (v.LengthSquared() is > 1e-4f and <= 1f) return v; } }
}
