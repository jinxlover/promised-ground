using System.Numerics;
using System.Text.Json;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Assets;
using Dirtside.Gfx;

namespace Dirtside.Places;

/// <summary>The places' shared materials (tools/blender/humans/make_materials.py) as texture arrays with mip chains: one layer a
/// material, so any place is one draw. Colour + roughness, and normal xy + occlusion + metal. v0.3.8 (places track): a third array, each layer's height
/// (R8, G22's relief up close), the close-up detail kinds (tools/textures/make_detail.py, G26) and a small table per layer for place.frag.</summary>
public sealed unsafe class LayerTextures : IDisposable
{
    /// <summary>v0.3.8: place.frag's table (binding 5): the most layers it holds, and the detail kinds after them. Keep in step with place.frag's LayerTable.</summary>
    public const int MaxLayers = 32, MaxDetails = 8;
    private readonly GpuContext _gpu; private readonly List<(VkImage Image, VmaAllocation Memory, VkImageView View)> _images = [];
    public float[] Tiles { get; }
    public VkSampler Sampler { get; }
    public VkImageView Colour => _images[0].View;
    public VkImageView Detail => _images[1].View;
    /// <summary>v0.3.8 (G22): each layer's height, R8 (1 the highest), over the depth in <see cref="Table"/>.</summary>
    public VkImageView Height => _images[2].View;
    /// <summary>v0.3.8 (G26): the close-up detail kinds, RGBA8 (normal xy, roughness change).</summary>
    public VkImageView Close => _images[3].View;
    /// <summary>v0.3.8: place.frag's table, a uniform buffer of MaxLayers + MaxDetails vec4s: per layer x relief depth (m), y tile (m), z detail kind
    /// (-1 none), w detail strength; then per detail kind x its tile (m).</summary>
    public GpuBuffer Table { get; }
    public long TableBytes => (MaxLayers + MaxDetails) * 16L;

    public LayerTextures(GpuContext gpu)
    {
        _gpu = gpu; var folder = Path.Combine(AssetFolder.Find(), "textures", "places"); using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "layers.json")));
        var size = json.RootElement.GetProperty("size"u8).GetInt32(); var layers = json.RootElement.GetProperty("layers"u8).EnumerateArray().Select(l => (Name: l.GetProperty("name"u8).GetString()!, Tile: l.GetProperty("tile"u8).GetSingle(),
            Depth: l.TryGetProperty("depth"u8, out var dp) ? dp.GetSingle() : 0f, Detail: l.TryGetProperty("detail"u8, out var dk) && dk.ValueKind == JsonValueKind.String ? dk.GetString() : null,
            Strength: l.TryGetProperty("detailStrength"u8, out var ds) ? ds.GetSingle() : 0f)).ToArray(); Tiles = layers.Select(l => l.Tile).ToArray();
        if (layers.Length > MaxLayers) throw new AssetException(Path.Combine(folder, "layers.json"), $"it has {layers.Length} layers; place.frag's table holds {MaxLayers}");
        using var detailJson = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "detail.json")));
        var detailSize = detailJson.RootElement.GetProperty("size"u8).GetInt32(); var kinds = detailJson.RootElement.GetProperty("kinds"u8).EnumerateArray().Select(k => (Name: k.GetProperty("name"u8).GetString()!, Tile: k.GetProperty("tile"u8).GetSingle())).ToArray();
        if (kinds.Length is 0 or > MaxDetails) throw new AssetException(Path.Combine(folder, "detail.json"), $"it must have 1 to {MaxDetails} kinds");
        Sampler = gpu.Device.CreateSampler(new VkSamplerCreateInfo
        {
            MagFilter = VkFilter.Linear, MinFilter = VkFilter.Linear, MipmapMode = VkSamplerMipmapMode.Linear, AddressModeU = VkSamplerAddressMode.Repeat, AddressModeV = VkSamplerAddressMode.Repeat, AddressModeW = VkSamplerAddressMode.Repeat,
            AnisotropyEnable = true, MaxAnisotropy = MathF.Min(8f, gpu.PhysicalDevice.GetProperties().Limits.MaxSamplerAnisotropy), MaxLod = 16f,
        }, null);
        try
        {
            foreach (var map in new[] { "c", "d", "h" })
            {
                var pixels = new byte[layers.Length][]; var one = map == "h";
                Parallel.For(0, layers.Length, i =>
                {
                    var path = Path.Combine(folder, $"{i:D2}_{layers[i].Name}.{map}.png"); var d = TextureLoad.Decode(path);
                    if (d.Width != size || d.Height != size) throw new AssetException(path, $"it must be {size} x {size}");
                    if (!one) { pixels[i] = d.Rgba; return; }
                    var r = new byte[size * size]; for (var k = 0; k < r.Length; k++) r[k] = d.Rgba[k * 4]; pixels[i] = r; // v0.3.8: height is grey, one byte a pixel
                });
                _images.Add(Upload(_gpu, pixels, size, map == "c" ? VkFormat.R8G8B8A8SRGB : one ? VkFormat.R8UNorm : VkFormat.R8G8B8A8UNorm, one ? 1 : 4));
            }
            var close = new byte[kinds.Length][];
            Parallel.For(0, kinds.Length, i =>
            {
                var path = Path.Combine(folder, $"detail_{i:D2}_{kinds[i].Name}.png"); var d = TextureLoad.Decode(path);
                if (d.Width != detailSize || d.Height != detailSize) throw new AssetException(path, $"it must be {detailSize} x {detailSize}"); close[i] = d.Rgba;
            });
            _images.Add(Upload(_gpu, close, detailSize, VkFormat.R8G8B8A8UNorm));
            var table = new Vector4[MaxLayers + MaxDetails];
            for (var i = 0; i < layers.Length; i++)
            {
                var k = layers[i].Detail is { } name ? Array.FindIndex(kinds, q => q.Name == name) : -1;
                if (layers[i].Detail is not null && k < 0) throw new AssetException(Path.Combine(folder, "layers.json"), $"layer {layers[i].Name} names the detail \"{layers[i].Detail}\", which detail.json does not have");
                table[i] = new Vector4(MathF.Max(layers[i].Depth, 0f), layers[i].Tile, k, k < 0 ? 0f : layers[i].Strength);
            }
            for (var i = 0; i < kinds.Length; i++) table[MaxLayers + i] = new Vector4(kinds[i].Tile, 0, 0, 0);
            Table = GpuBuffer.CreateStatic<Vector4>(_gpu, table, VkBufferUsageFlags.UniformBufferBit);
        }
        catch { Dispose(); throw; }
    }

    /// <summary>A texture array with mip chains, one layer a picture of <paramref name="pixelBytes"/> bytes a pixel (v0.3.8: 1 for the heights).</summary>
    internal static (VkImage, VmaAllocation, VkImageView) Upload(GpuContext _gpu, byte[][] pixels, int size, VkFormat format, int pixelBytes = 4)
    {
        var levels = TextureLoad.MipLevelCount(size, size); var bytes = (long)size * size * pixelBytes; var count = pixels.Length;
        if (_gpu.Allocator.CreateImage(new VkImageCreateInfo
            {
                ImageType = VkImageType._2D, Format = format, Extent = new VkExtent3D { Width = size, Height = size, Depth = 1 }, MipLevels = levels, ArrayLayers = count, Samples = VkSampleCountFlags._1Bit, Tiling = VkImageTiling.Optimal,
                Usage = VkImageUsageFlags.TransferSrcBit | VkImageUsageFlags.TransferDstBit | VkImageUsageFlags.SampledBit, SharingMode = VkSharingMode.Exclusive, InitialLayout = VkImageLayout.Undefined,
            }, new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice }, out VkImage image, out VmaAllocation memory, out VmaAllocationInfo _) != VkResult.Success) throw new InvalidOperationException("Could not create the places' texture array");
        using var staging = new MappedBuffer(_gpu, VkBufferUsageFlags.TransferSrcBit); staging.Ensure(bytes * count);
        for (var i = 0; i < count; i++) pixels[i].CopyTo(new Span<byte>(staging.Data + bytes * i, (int)bytes));
        staging.Flush(bytes * count);
        VkImageSubresourceRange Range(int level, int n) => new() { AspectMask = VkImageAspectFlags.ColorBit, BaseMipLevel = level, LevelCount = n, BaseArrayLayer = 0, LayerCount = count };
        VkImageSubresourceLayers Layers(int level) => new() { AspectMask = VkImageAspectFlags.ColorBit, MipLevel = level, BaseArrayLayer = 0, LayerCount = count };
        _gpu.SubmitAndWait(commands =>
        {
            void Barrier(VkImageSubresourceRange range, VkImageLayout from, VkImageLayout to, VkPipelineStageFlags a, VkPipelineStageFlags b, VkAccessFlags x, VkAccessFlags y) =>
                commands.PipelineBarrier(a, b, VkDependencyFlags.None, [], [], [new VkImageMemoryBarrier { SrcAccessMask = x, DstAccessMask = y, OldLayout = from, NewLayout = to, SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED, DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED, Image = image, SubresourceRange = range }]);
            Barrier(Range(0, levels), VkImageLayout.Undefined, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
            commands.CopyBufferToImage(staging.Buffer, image, VkImageLayout.TransferDstOptimal, [new VkBufferImageCopy { ImageSubresource = Layers(0), ImageExtent = new VkExtent3D { Width = size, Height = size, Depth = 1 } }]);
            for (int l = 1, s = size; l < levels; l++, s = Math.Max(1, s / 2))
            {
                Barrier(Range(l - 1, 1), VkImageLayout.TransferDstOptimal, VkImageLayout.TransferSrcOptimal, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.TransferReadBit);
                var blit = new VkImageBlit { SrcSubresource = Layers(l - 1), DstSubresource = Layers(l) }; var n = Math.Max(1, s / 2);
                blit.SrcOffsets[0] = new VkOffset3D(); blit.SrcOffsets[1] = new VkOffset3D { X = s, Y = s, Z = 1 }; blit.DstOffsets[0] = new VkOffset3D(); blit.DstOffsets[1] = new VkOffset3D { X = n, Y = n, Z = 1 };
                commands.BlitImage(image, VkImageLayout.TransferSrcOptimal, image, VkImageLayout.TransferDstOptimal, [blit], VkFilter.Linear);
            }
            Barrier(Range(0, levels - 1), VkImageLayout.TransferSrcOptimal, Texture.Layout, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.TransferReadBit, VkAccessFlags.ShaderReadBit);
            Barrier(Range(levels - 1, 1), VkImageLayout.TransferDstOptimal, Texture.Layout, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
        });
        return (image, memory, _gpu.Device.CreateImageView(new VkImageViewCreateInfo { Image = image, ViewType = VkImageViewType._2DArray, Format = format, SubresourceRange = Range(0, levels) }, null));
    }

    public void Dispose()
    {
        foreach (var (image, memory, view) in _images) { _gpu.Device.DestroyImageView(view, null); _gpu.Allocator.DestroyImage(image, memory); }
        _images.Clear(); Table?.Dispose(); _gpu.Device.DestroySampler(Sampler, null);
    }
}

/// <summary>A host-visible, mapped buffer that grows. v0.2 (frames): only for one-off uploads (LayerTextures.Upload, waited for); what the
/// processor writes every frame is an UploadBuffer.</summary>
internal sealed unsafe class MappedBuffer(GpuContext gpu, VkBufferUsageFlags usage) : IDisposable
{
    public VkBuffer Buffer; private VmaAllocation _memory; public byte* Data; public long Capacity;

    /// <summary>True when it was made anew: descriptors must be written again.</summary>
    public bool Ensure(long bytes)
    {
        if (bytes <= Capacity && Data != null) return false;
        Dispose(); var size = Math.Max(4096L, (long)System.Numerics.BitOperations.RoundUpToPowerOf2((ulong)bytes));
        var r = gpu.Allocator.CreateBuffer(new VkBufferCreateInfo { Size = (ByteSize)size, Usage = usage }, new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.Auto, Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit }, out Buffer, out _memory, out var info);
        if (r != VkResult.Success) throw new InvalidOperationException($"Could not create a buffer of {size} bytes for places: {r}");
        Data = (byte*)info.PMappedData; Capacity = size; return true;
    }

    public void Flush(long bytes) { if (bytes > 0) gpu.Allocator.FlushAllocation(_memory, ByteSize.Zero, (ByteSize)bytes); }
    public void Dispose() { if (Data == null) return; gpu.Allocator.DestroyBuffer(Buffer, _memory); Data = null; Capacity = 0; }
}
