using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Dirtside.Gfx;

/// <summary>
/// A device-local 3D image with optional mips and one view of all of them. <see cref="Layout"/> tracks the layout
/// the last recorded <see cref="Transition"/> left it in (frames are recorded and submitted in order on one queue).
/// </summary>
public sealed unsafe class GpuVolume : IDisposable
{
    private readonly GpuContext _gpu;
    private readonly VmaAllocation _allocation;

    public VkImage Image { get; }
    public VkImageView View { get; }
    public VkFormat Format { get; }
    public int Width { get; }
    public int Height { get; }
    public int Depth { get; }
    public int Mips { get; }
    public long Bytes { get; }
    public VkImageLayout Layout { get; private set; } = VkImageLayout.Undefined;

    public GpuVolume(GpuContext gpu, int width, int height, int depth, VkFormat format, VkImageUsageFlags usage, int mips = 1)
    {
        _gpu = gpu;
        Width = width;
        Height = height;
        Depth = depth;
        Format = format;
        Mips = mips;
        var texel = format switch
        {
            VkFormat.R8UNorm => 1,
            VkFormat.R8G8UNorm => 2,
            VkFormat.R8G8B8A8UNorm => 4,
            VkFormat.R16G16B16A16SFloat => 8,
            _ => 4,
        };
        long bytes = 0;
        for (var m = 0; m < mips; m++)
            bytes += (long)Math.Max(1, width >> m) * Math.Max(1, height >> m) * Math.Max(1, depth >> m) * texel;
        Bytes = bytes;

        var result = gpu.Allocator.CreateImage(
            new VkImageCreateInfo
            {
                ImageType = VkImageType._3D,
                Format = format,
                Extent = new VkExtent3D { Width = width, Height = height, Depth = depth },
                MipLevels = mips,
                ArrayLayers = 1,
                Samples = VkSampleCountFlags._1Bit,
                Tiling = VkImageTiling.Optimal,
                Usage = usage,
                SharingMode = VkSharingMode.Exclusive,
                InitialLayout = VkImageLayout.Undefined,
            },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice },
            out VkImage image, out VmaAllocation allocation, out VmaAllocationInfo _);
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create a {width}x{height}x{depth} {format} volume image: {result}");
        Image = image;
        _allocation = allocation;
        try
        {
            View = gpu.Device.CreateImageView(
                new VkImageViewCreateInfo
                {
                    Image = Image,
                    ViewType = VkImageViewType._3D,
                    Format = Format,
                    SubresourceRange = Range(0, mips),
                },
                null);
        }
        catch
        {
            gpu.Allocator.DestroyImage(Image, _allocation);
            throw;
        }
    }

    public static VkImageSubresourceRange Range(int baseMip, int count) => new()
    {
        AspectMask = VkImageAspectFlags.ColorBit, BaseMipLevel = baseMip, LevelCount = count, BaseArrayLayer = 0, LayerCount = 1,
    };

    /// <summary>Moves every mip to <paramref name="to"/>.</summary>
    public void Transition(CommandBuffer commands, VkImageLayout to,
        VkPipelineStageFlags srcStage, VkPipelineStageFlags dstStage, VkAccessFlags srcAccess, VkAccessFlags dstAccess)
    {
        Barrier(commands, Image, Range(0, Mips), Layout, to, srcStage, dstStage, srcAccess, dstAccess);
        Layout = to;
    }

    /// <summary>Records that some other code moved the whole image to <paramref name="layout"/>.</summary>
    public void SetLayout(VkImageLayout layout) => Layout = layout;

    public static void Barrier(CommandBuffer commands, VkImage image, VkImageSubresourceRange range,
        VkImageLayout from, VkImageLayout to, VkPipelineStageFlags srcStage, VkPipelineStageFlags dstStage,
        VkAccessFlags srcAccess, VkAccessFlags dstAccess) =>
        commands.PipelineBarrier(srcStage, dstStage, VkDependencyFlags.None, [], [],
        [
            new VkImageMemoryBarrier
            {
                SrcAccessMask = srcAccess,
                DstAccessMask = dstAccess,
                OldLayout = from,
                NewLayout = to,
                SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                Image = image,
                SubresourceRange = range,
            },
        ]);

    public void Dispose()
    {
        _gpu.Settle(); // v0.2 (frames): a frame on the card may still use it
        _gpu.Device.DestroyImageView(View, null);
        _gpu.Allocator.DestroyImage(Image, _allocation);
    }
}
