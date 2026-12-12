using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;
using Dirtside.Render;

namespace Dirtside.Gore;

/// <summary>A buffer the processor writes in place and the card reads. v0.2 (frames): the processor writes its own copy (<see cref="Data"/>)
/// and says what changed with <see cref="Flush()"/> or <see cref="Flush(int, int)"/>; that goes to the card at the next submit
/// (Gfx/UploadBuffer.cs), so the frame still on the card never sees half-written data. Unflushed writes never reach the card.</summary>
public sealed unsafe class LiveBuffer<T> : IDisposable where T : unmanaged
{
    private readonly UploadBuffer _up;
    public VkBuffer Buffer => _up.Buffer;
    public int Length { get; }
    public T* Data => (T*)_up.Data;
    public Span<T> Span => new(Data, Length);
    public ByteSize64 Bytes => new((ulong)Length * (ulong)sizeof(T));

    /// <param name="mostRanges">See UploadBuffer: how many separate changed ranges are kept before they merge.</param>
    /// <param name="file">v0.3.8 (speed, G01): the maker's file and member, filled in by the compiler and handed on, so the uploads line names who really sends the bytes (not "GoreGpu..ctor").</param>
    public LiveBuffer(GpuContext gpu, int length, VkBufferUsageFlags usage = VkBufferUsageFlags.StorageBufferBit, int mostRanges = 32,
        [System.Runtime.CompilerServices.CallerFilePath] string file = "", [System.Runtime.CompilerServices.CallerMemberName] string member = "")
    {
        Length = length; _up = new UploadBuffer(gpu, (long)length * sizeof(T), usage, mostRanges, file, member); _up.FlushAll(); // cleared
    }

    /// <summary>All of it changed.</summary>
    public void Flush() => _up.Flush((long)Length * sizeof(T));
    /// <summary><paramref name="count"/> elements from <paramref name="first"/> changed.</summary>
    public void Flush(int first, int count) { if (count > 0) _up.Flush((long)first * sizeof(T), (long)count * sizeof(T)); }
    public void Dispose() => _up.Dispose();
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
