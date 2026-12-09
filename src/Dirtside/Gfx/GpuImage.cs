using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Dirtside.Gfx;

/// <summary>
/// A device-local 2D image (optionally with mips or array layers), with a view of the whole image plus one view
/// per mip and per layer. <see cref="Layout"/> tracks the layout the last recorded <see cref="Transition"/> left it
/// in; this works because every frame is recorded and submitted in order on one queue.
/// </summary>
public sealed unsafe class GpuImage : IDisposable
{
    private readonly GpuContext _gpu;
    private readonly VmaAllocation _allocation;

    public VkImage Image { get; }
    public VkFormat Format { get; }
    public int Width { get; }
    public int Height { get; }
    public int Mips { get; }
    public int Layers { get; }
    public VkImageAspectFlags Aspect { get; }
    /// <summary>All mips and layers (a 2D array view when the image has layers).</summary>
    public VkImageView View { get; }
    /// <summary>One 2D view per mip (layer 0).</summary>
    public VkImageView[] MipViews { get; }
    /// <summary>One 2D view per layer (mip 0).</summary>
    public VkImageView[] LayerViews { get; }
    public VkImageLayout Layout { get; private set; } = VkImageLayout.Undefined;
    public VkExtent2D Extent => new(Width, Height);

    public GpuImage(GpuContext gpu, int width, int height, VkFormat format, VkImageUsageFlags usage,
        int mips = 1, int layers = 1, bool arrayView = false)
    {
        _gpu = gpu;
        Width = width;
        Height = height;
        Format = format;
        Mips = mips;
        Layers = layers;
        Aspect = format is VkFormat.D32SFloat or VkFormat.D16UNorm ? VkImageAspectFlags.DepthBit : VkImageAspectFlags.ColorBit;

        var result = gpu.Allocator.CreateImage(
            new VkImageCreateInfo
            {
                ImageType = VkImageType._2D,
                Format = format,
                Extent = new VkExtent3D { Width = width, Height = height, Depth = 1 },
                MipLevels = mips,
                ArrayLayers = layers,
                Samples = VkSampleCountFlags._1Bit,
                Tiling = VkImageTiling.Optimal,
                Usage = usage,
                SharingMode = VkSharingMode.Exclusive,
                InitialLayout = VkImageLayout.Undefined,
            },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice },
            out VkImage image, out VmaAllocation allocation, out VmaAllocationInfo _);
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create a {width}x{height} {format} image: {result}");
        Image = image;
        _allocation = allocation;

        View = CreateView(arrayView || layers > 1 ? VkImageViewType._2DArray : VkImageViewType._2D, 0, mips, 0, layers);
        MipViews = new VkImageView[mips];
        for (var m = 0; m < mips; m++)
            MipViews[m] = CreateView(VkImageViewType._2D, m, 1, 0, 1);
        LayerViews = new VkImageView[layers];
        for (var l = 0; l < layers; l++)
            LayerViews[l] = CreateView(VkImageViewType._2D, 0, 1, l, 1);
    }

    public VkImageSubresourceRange FullRange => new()
    {
        AspectMask = Aspect, BaseMipLevel = 0, LevelCount = Mips, BaseArrayLayer = 0, LayerCount = Layers,
    };

    private VkImageView CreateView(VkImageViewType type, int mip, int mipCount, int layer, int layerCount) =>
        _gpu.Device.CreateImageView(
            new VkImageViewCreateInfo
            {
                Image = Image,
                ViewType = type,
                Format = Format,
                SubresourceRange = new VkImageSubresourceRange
                {
                    AspectMask = Aspect, BaseMipLevel = mip, LevelCount = mipCount, BaseArrayLayer = layer, LayerCount = layerCount,
                },
            },
            null);

    /// <summary>Moves the whole image to <paramref name="to"/>. Undefined as the old layout discards the contents.</summary>
    public void Transition(CommandBuffer commands, VkImageLayout to,
        VkPipelineStageFlags srcStage, VkPipelineStageFlags dstStage, VkAccessFlags srcAccess, VkAccessFlags dstAccess,
        bool discard = false)
    {
        commands.PipelineBarrier(srcStage, dstStage, VkDependencyFlags.None, [], [],
        [
            new VkImageMemoryBarrier
            {
                SrcAccessMask = srcAccess,
                DstAccessMask = dstAccess,
                OldLayout = discard ? VkImageLayout.Undefined : Layout,
                NewLayout = to,
                SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                Image = Image,
                SubresourceRange = FullRange,
            },
        ]);
        Layout = to;
    }

    public void Dispose()
    {
        _gpu.Settle(); // v0.2 (frames): a frame on the card may still use it
        foreach (var v in MipViews) _gpu.Device.DestroyImageView(v, null);
        foreach (var v in LayerViews) _gpu.Device.DestroyImageView(v, null);
        _gpu.Device.DestroyImageView(View, null);
        _gpu.Allocator.DestroyImage(Image, _allocation);
    }
}

/// <summary>Small barrier and sampler helpers.</summary>
public static unsafe class Sync
{
    /// <summary>A global memory dependency (for images kept in General layout between compute passes).</summary>
    public static void Memory(CommandBuffer commands, VkPipelineStageFlags src, VkPipelineStageFlags dst,
        VkAccessFlags srcAccess, VkAccessFlags dstAccess) =>
        commands.PipelineBarrier(src, dst, VkDependencyFlags.None,
            [new VkMemoryBarrier { SrcAccessMask = srcAccess, DstAccessMask = dstAccess }], [], []);

    /// <summary>Compute writes, then compute or fragment reads (General layout).</summary>
    public static void ComputeToRead(CommandBuffer commands) =>
        Memory(commands, VkPipelineStageFlags.ComputeShaderBit,
            VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.FragmentShaderBit,
            VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);

    public static VkSampler CreateSampler(GpuContext gpu, VkFilter filter, bool compare = false)
    {
        return gpu.Device.CreateSampler(
            new VkSamplerCreateInfo
            {
                MagFilter = filter,
                MinFilter = filter,
                MipmapMode = filter == VkFilter.Linear ? VkSamplerMipmapMode.Linear : VkSamplerMipmapMode.Nearest,
                AddressModeU = VkSamplerAddressMode.ClampToEdge,
                AddressModeV = VkSamplerAddressMode.ClampToEdge,
                AddressModeW = VkSamplerAddressMode.ClampToEdge,
                CompareEnable = compare,
                // Reversed Z: lit when the receiver is at least as near the sun as the stored occluder.
                CompareOp = compare ? VkCompareOp.GreaterOrEqual : VkCompareOp.Never,
                MaxLod = 16f,
            },
            null);
    }
}
