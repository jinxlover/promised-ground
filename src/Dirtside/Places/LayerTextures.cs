using System.Text.Json;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Assets;
using Dirtside.Gfx;

namespace Dirtside.Places;

/// <summary>The places' shared materials (tools/blender/humans/make_materials.py) as two texture arrays with mip chains: one layer a
/// material, so any place is one draw. Colour + roughness, and normal xy + occlusion + metal.</summary>
public sealed unsafe class LayerTextures : IDisposable
{
    private readonly GpuContext _gpu; private readonly List<(VkImage Image, VmaAllocation Memory, VkImageView View)> _images = [];
    public float[] Tiles { get; }
    public VkSampler Sampler { get; }
    public VkImageView Colour => _images[0].View;
    public VkImageView Detail => _images[1].View;

    public LayerTextures(GpuContext gpu)
    {
        _gpu = gpu; var folder = Path.Combine(AssetFolder.Find(), "textures", "places"); using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "layers.json")));
        var size = json.RootElement.GetProperty("size").GetInt32(); var layers = json.RootElement.GetProperty("layers").EnumerateArray().Select(l => (Name: l.GetProperty("name").GetString()!, Tile: l.GetProperty("tile").GetSingle())).ToArray(); Tiles = layers.Select(l => l.Tile).ToArray();
        Sampler = gpu.Device.CreateSampler(new VkSamplerCreateInfo
        {
            MagFilter = VkFilter.Linear, MinFilter = VkFilter.Linear, MipmapMode = VkSamplerMipmapMode.Linear, AddressModeU = VkSamplerAddressMode.Repeat, AddressModeV = VkSamplerAddressMode.Repeat, AddressModeW = VkSamplerAddressMode.Repeat,
            AnisotropyEnable = true, MaxAnisotropy = MathF.Min(8f, gpu.PhysicalDevice.GetProperties().Limits.MaxSamplerAnisotropy), MaxLod = 16f,
        }, null);
        try
        {
            foreach (var map in new[] { "c", "d" })
            {
                var pixels = new byte[layers.Length][];
                Parallel.For(0, layers.Length, i =>
                {
                    var path = Path.Combine(folder, $"{i:D2}_{layers[i].Name}.{map}.png"); var d = TextureLoad.Decode(path);
                    if (d.Width != size || d.Height != size) throw new AssetException(path, $"it must be {size} x {size}"); pixels[i] = d.Rgba;
                });
                _images.Add(Upload(_gpu, pixels, size, map == "c" ? VkFormat.R8G8B8A8SRGB : VkFormat.R8G8B8A8UNorm));
            }
        }
        catch { Dispose(); throw; }
    }

    /// <summary>A texture array with mip chains, one layer a picture.</summary>
    internal static (VkImage, VmaAllocation, VkImageView) Upload(GpuContext _gpu, byte[][] pixels, int size, VkFormat format)
    {
        var levels = TextureLoad.MipLevelCount(size, size); var bytes = (long)size * size * 4; var count = pixels.Length;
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
        _images.Clear(); _gpu.Device.DestroySampler(Sampler, null);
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
