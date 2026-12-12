using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Gore;

namespace Dirtside.Ground;

/// <summary>A <see cref="LandMap"/> on the card, and what of it has been seen. <see cref="Record"/> sends what changed, outside any rendering.</summary>
public sealed class LandMapGpu : IDisposable
{
    /// <summary>What has been seen is kept in squares, this many along a side of the map.</summary>
    public const int SeenSide = 256; private readonly LiveBuffer<uint> _land; private readonly LiveBuffer<byte> _seen; private bool _newLand, _newSeen; private LandMap? _map; private int _version = -1;
    private readonly LiveBuffer<byte>? _glow; private bool _newGlow; private LandMap? _glowMap; private int _glowVersion = -1;
    public GpuImage Land { get; }
    public GpuImage Seen { get; }
    /// <summary>v0.3.7 (F21): where cracks glow (<see cref="LandMap.Glow"/>), its own small picture; null on a map that never shows it (the minimap).</summary>
    public GpuImage? Glow { get; }
    /// <summary>One over the map's width in metres; 0: there is no map.</summary>
    public float Scale => _map is null || _version < 1 ? 0 : (float)(0.5 / _map.Half);

    /// <param name="glow">v0.3.7 (F21): keep the glow picture too (the ground; the minimap never shows it).</param>
    public LandMapGpu(GpuContext gpu, bool glow = false)
    {
        const VkImageUsageFlags usage = VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit; Land = new GpuImage(gpu, LandMap.Side, LandMap.Side, VkFormat.R8G8B8A8UNorm, usage, mips: LandMap.Levels); Seen = new GpuImage(gpu, SeenSide, SeenSide, VkFormat.R8UNorm, usage);
        _land = new LiveBuffer<uint>(gpu, LandMap.Length, VkBufferUsageFlags.TransferSrcBit); _seen = new LiveBuffer<byte>(gpu, SeenSide * SeenSide, VkBufferUsageFlags.TransferSrcBit); _seen.Span.Fill(255); _newSeen = true;
        if (glow) { Glow = new GpuImage(gpu, GlowField.Side, GlowField.Side, VkFormat.R8UNorm, usage); _glow = new LiveBuffer<byte>(gpu, GlowField.Side * GlowField.Side, VkBufferUsageFlags.TransferSrcBit); _glow.Span.Clear(); _newGlow = true; /* nothing glows until a war says so */ }
        gpu.SubmitAndWait(c => { foreach (var i in Glow is null ? new[] { Land, Seen } : new[] { Land, Seen, Glow }) i.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.AllCommandsBit, VkAccessFlags.None, VkAccessFlags.ShaderReadBit, discard: true); });
    }

    /// <summary>Every frame: the same map, perhaps finer by now. Null: none.</summary>
    public void Set(LandMap? map)
    {
        if (map is null) { _map = null; return; }
        if (_glow is not null && (map != _glowMap || map.GlowVersion != _glowVersion)) { (_glowMap, _glowVersion) = (map, map.GlowVersion); map.Glow.CopyTo(_glow.Span); _newGlow = true; } /* v0.3.7 (F21): 64 KB, not the whole map */
        var v = map.Version; if (map == _map && v == _version) return; (_map, _version) = (map, v); if (v < 1) return; map.Pixels.CopyTo(_land.Span); _newLand = true;
    }
    public void SetSeen(ReadOnlySpan<byte> seen) { seen.CopyTo(_seen.Span); _newSeen = true; }

    public void Record(CommandBuffer c)
    {
        if (_newLand) { _newLand = false; _land.Flush(); Send(c, Land, _land.Buffer); } if (_newSeen) { _newSeen = false; _seen.Flush(); Send(c, Seen, _seen.Buffer); }
        if (_newGlow && _glow is not null && Glow is not null) { _newGlow = false; _glow.Flush(); Send(c, Glow, _glow.Buffer); }
    }
    // v0.3.8 (light, G15): the rt ambient pass's rays (compute) read the land map too, so a send waits for their last read and its new layout is ready before them.
    private static void Send(CommandBuffer c, GpuImage to, VkBuffer from)
    {
        to.Transition(c, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
        var copies = new VkBufferImageCopy[to.Mips]; long at = 0; for (var m = 0; m < to.Mips; m++) { int w = to.Width >> m, h = to.Height >> m; copies[m] = new VkBufferImageCopy { BufferOffset = new ByteSize64((ulong)at), ImageSubresource = new VkImageSubresourceLayers { AspectMask = VkImageAspectFlags.ColorBit, MipLevel = m, BaseArrayLayer = 0, LayerCount = 1 }, ImageExtent = new VkExtent3D { Width = w, Height = h, Depth = 1 } }; at += (long)w * h * 4; }
        c.CopyBufferToImage(from, to.Image, VkImageLayout.TransferDstOptimal, copies);
        to.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
    }
    public void Dispose() { _land.Dispose(); _seen.Dispose(); Land.Dispose(); Seen.Dispose(); _glow?.Dispose(); Glow?.Dispose(); }
}
