using Brutal;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace WinterLine.Gfx;

/// <summary>
/// The HDR scene: linear RGBA16F colour plus a 32-bit float depth buffer with reversed Z (cleared to 0,
/// nearer is larger, compare with GreaterOrEqual). Opaque passes draw between <see cref="Begin"/> and
/// <see cref="End"/>; afterwards both images can be sampled by later passes (volumes, particles, TAA, depth of
/// field, bloom, grade) and the final pass writes the LDR <see cref="OffscreenTarget"/>.
/// </summary>
public sealed unsafe class SceneTargets : IDisposable
{
    public const VkFormat ColorFormat = VkFormat.R16G16B16A16SFloat;
    public const VkFormat DepthFormat = VkFormat.D32SFloat;

    /// <summary>Layout of the colour image after <see cref="End"/>.</summary>
    public const VkImageLayout ColorReadLayout = VkImageLayout.ShaderReadOnlyOptimal;
    /// <summary>Layout of the depth image after <see cref="End"/>: sampleable, and usable as a read-only depth attachment.</summary>
    public const VkImageLayout DepthReadLayout = VkImageLayout.DepthStencilReadOnlyOptimal;

    private static readonly VkImageSubresourceRange ColorRange = Subresources.Single(VkImageAspectFlags.ColorBit);
    private static readonly VkImageSubresourceRange DepthRange = Subresources.Single(VkImageAspectFlags.DepthBit);

    private readonly GpuContext _gpu;
    private readonly VmaAllocation _colorAllocation;
    private readonly VmaAllocation _depthAllocation;

    public int Width { get; }
    public int Height { get; }
    public VkExtent2D Extent => new(Width, Height);
    public VkImage Color { get; }
    public VkImageView ColorView { get; }
    public VkImage Depth { get; }
    public VkImageView DepthView { get; }

    public SceneTargets(GpuContext gpu, int width, int height)
    {
        _gpu = gpu;
        Width = width;
        Height = height;

        (Color, _colorAllocation) = CreateImage(ColorFormat,
            VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.StorageBit
            | VkImageUsageFlags.TransferSrcBit);
        (Depth, _depthAllocation) = CreateImage(DepthFormat,
            VkImageUsageFlags.DepthStencilAttachmentBit | VkImageUsageFlags.SampledBit);
        ColorView = CreateView(Color, ColorFormat, ColorRange);
        DepthView = CreateView(Depth, DepthFormat, DepthRange);
    }

    /// <summary>Clears colour and depth and opens a rendering scope with the viewport and scissor set.</summary>
    public void Begin(CommandBuffer commands, float4 clearColor)
    {
        // Undefined discards last frame's contents; the source stages make this frame wait for any earlier
        // pass that sampled these images.
        Barrier(commands, Color, ColorRange,
            VkImageLayout.Undefined, VkImageLayout.ColorAttachmentOptimal,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.TransferBit,
            VkPipelineStageFlags.ColorAttachmentOutputBit,
            VkAccessFlags.None, VkAccessFlags.ColorAttachmentWriteBit | VkAccessFlags.ColorAttachmentReadBit);
        Barrier(commands, Depth, DepthRange,
            VkImageLayout.Undefined, VkImageLayout.DepthStencilAttachmentOptimal,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit
            | VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkAccessFlags.None, VkAccessFlags.DepthStencilAttachmentWriteBit | VkAccessFlags.DepthStencilAttachmentReadBit);

        var colorAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = ColorView,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.Store,
            ClearValue = new VkClearColorValue { Float32 = clearColor },
        };
        var depthAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = DepthView,
            ImageLayout = VkImageLayout.DepthStencilAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.Store,
            ClearValue = new VkClearDepthStencilValue { Depth = 0f },
        };
        commands.BeginRendering(new VkRenderingInfo
        {
            RenderArea = new VkRect2D(Extent),
            LayerCount = 1,
            ColorAttachmentCount = 1,
            ColorAttachments = &colorAttachment,
            DepthAttachment = &depthAttachment,
        });

        commands.SetViewport(0, [new VkViewport { Width = Width, Height = Height, MinDepth = 0f, MaxDepth = 1f }]);
        commands.SetScissor(0, [new VkRect2D(Extent)]);
    }

    /// <summary>Closes the rendering scope and makes colour and depth readable by fragment and compute shaders.</summary>
    public void End(CommandBuffer commands)
    {
        commands.EndRendering();
        Barrier(commands, Color, ColorRange,
            VkImageLayout.ColorAttachmentOptimal, ColorReadLayout,
            VkPipelineStageFlags.ColorAttachmentOutputBit,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ColorAttachmentWriteBit, VkAccessFlags.ShaderReadBit);
        Barrier(commands, Depth, DepthRange,
            VkImageLayout.DepthStencilAttachmentOptimal, DepthReadLayout,
            VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit
            | VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkAccessFlags.DepthStencilAttachmentWriteBit,
            VkAccessFlags.ShaderReadBit | VkAccessFlags.DepthStencilAttachmentReadBit);
    }

    private (VkImage, VmaAllocation) CreateImage(VkFormat format, VkImageUsageFlags usage)
    {
        var result = _gpu.Allocator.CreateImage(
            new VkImageCreateInfo
            {
                ImageType = VkImageType._2D,
                Format = format,
                Extent = new VkExtent3D { Width = Width, Height = Height, Depth = 1 },
                MipLevels = 1,
                ArrayLayers = 1,
                Samples = VkSampleCountFlags._1Bit,
                Tiling = VkImageTiling.Optimal,
                Usage = usage,
                SharingMode = VkSharingMode.Exclusive,
                InitialLayout = VkImageLayout.Undefined,
            },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice },
            out VkImage image,
            out VmaAllocation allocation,
            out VmaAllocationInfo _);
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create a {Width}x{Height} {format} scene image: {result}");
        return (image, allocation);
    }

    private VkImageView CreateView(VkImage image, VkFormat format, VkImageSubresourceRange range) =>
        _gpu.Device.CreateImageView(
            new VkImageViewCreateInfo { Image = image, ViewType = VkImageViewType._2D, Format = format, SubresourceRange = range },
            null);

    private static void Barrier(
        CommandBuffer commands, VkImage image, VkImageSubresourceRange range,
        VkImageLayout from, VkImageLayout to,
        VkPipelineStageFlags srcStage, VkPipelineStageFlags dstStage,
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
        _gpu.Device.DestroyImageView(ColorView, null);
        _gpu.Device.DestroyImageView(DepthView, null);
        _gpu.Allocator.DestroyImage(Color, _colorAllocation);
        _gpu.Allocator.DestroyImage(Depth, _depthAllocation);
    }
}
