using Brutal;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Dirtside.Gfx;

/// <summary>An RGBA8 colour image that is rendered into without a window and read back to the CPU.</summary>
public sealed unsafe class OffscreenTarget : IDisposable
{
    public const VkFormat Format = VkFormat.R8G8B8A8UNorm;

    // Explicit counts: the "remaining levels/layers" values from Subresources.Full are not valid in a copy.
    private static readonly VkImageSubresourceRange ColorRange = Subresources.Single(VkImageAspectFlags.ColorBit);

    private readonly GpuContext _gpu;
    private readonly VmaAllocation _allocation;
    private bool _rendered;

    public int Width { get; }
    public int Height { get; }
    public VkImage Image { get; }
    public VkImageView View { get; }
    public VkExtent2D Extent => new(Width, Height);

    /// <summary>A clear colour that is stored in the image as exactly these 8-bit values.</summary>
    public static float4 Rgb(byte r, byte g, byte b) => new(r / 255f, g / 255f, b / 255f, 1f);

    public OffscreenTarget(GpuContext gpu, int width, int height)
    {
        _gpu = gpu;
        Width = width;
        Height = height;

        var result = gpu.Allocator.CreateImage(
            new VkImageCreateInfo
            {
                ImageType = VkImageType._2D,
                Format = Format,
                Extent = new VkExtent3D { Width = width, Height = height, Depth = 1 },
                MipLevels = 1,
                ArrayLayers = 1,
                Samples = VkSampleCountFlags._1Bit,
                Tiling = VkImageTiling.Optimal,
                Usage = VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.TransferSrcBit,
                SharingMode = VkSharingMode.Exclusive,
                InitialLayout = VkImageLayout.Undefined,
            },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice },
            out VkImage image,
            out VmaAllocation allocation,
            out VmaAllocationInfo _
        );
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create a {width}x{height} render target: {result}");
        Image = image;
        _allocation = allocation;

        View = gpu.Device.CreateImageView(
            new VkImageViewCreateInfo
            {
                Image = image,
                ViewType = VkImageViewType._2D,
                Format = Format,
                SubresourceRange = ColorRange,
            },
            null
        );
    }

    /// <summary>
    /// Clears the image, lets <paramref name="draw"/> record draws inside the same dynamic rendering pass,
    /// and leaves the image ready to be read back.
    /// </summary>
    public void Render(float4 clearColor, Action<CommandBuffer>? draw = null) =>
        _gpu.SubmitAndWait(commands => Record(commands, clearColor, draw));

    /// <summary>Same as <see cref="Render"/>, but recorded into a command buffer the caller submits.</summary>
    public void Record(CommandBuffer commands, float4 clearColor, Action<CommandBuffer>? draw = null)
    {
        {
            // Undefined as the old layout discards the previous frame, which the clear replaces anyway.
            // The source stage is Transfer so a new frame waits for an earlier readback of this image.
            Transition(commands,
                VkImageLayout.Undefined, VkImageLayout.ColorAttachmentOptimal,
                VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.ColorAttachmentOutputBit,
                VkAccessFlags.None, VkAccessFlags.ColorAttachmentWriteBit);

            var colorAttachment = new VkRenderingAttachmentInfo
            {
                ImageView = View,
                ImageLayout = VkImageLayout.ColorAttachmentOptimal,
                LoadOp = VkAttachmentLoadOp.Clear,
                StoreOp = VkAttachmentStoreOp.Store,
                ClearValue = new VkClearColorValue { Float32 = clearColor },
            };
            commands.BeginRendering(
                new VkRenderingInfo
                {
                    RenderArea = new VkRect2D(Extent),
                    LayerCount = 1,
                    ColorAttachmentCount = 1,
                    ColorAttachments = &colorAttachment,
                }
            );
            draw?.Invoke(commands);
            commands.EndRendering();

            Transition(commands,
                VkImageLayout.ColorAttachmentOptimal, VkImageLayout.TransferSrcOptimal,
                VkPipelineStageFlags.ColorAttachmentOutputBit, VkPipelineStageFlags.TransferBit,
                VkAccessFlags.ColorAttachmentWriteBit, VkAccessFlags.TransferReadBit);
        }
        _rendered = true;
    }

    /// <summary>The last rendered frame as tightly packed RGBA bytes, top row first.</summary>
    public byte[] ReadRgba8()
    {
        if (!_rendered)
            throw new InvalidOperationException("Nothing has been rendered into this target yet.");

        var pixels = new byte[checked(Width * Height * 4)];
        var size = ByteSize.Of<byte>() * pixels.Length;

        var result = _gpu.Allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.TransferDstBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessRandomBit | VmaAllocationCreateFlags.MappedBit,
            },
            out var buffer,
            out var allocation,
            out var allocationInfo
        );
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create the readback buffer: {result}");

        try
        {
            _gpu.SubmitAndWait(commands =>
            {
                commands.CopyImageToBuffer(Image, VkImageLayout.TransferSrcOptimal, buffer,
                [
                    new VkBufferImageCopy
                    {
                        ImageSubresource = ColorRange.ToLayers(),
                        ImageExtent = new VkExtent3D { Width = Width, Height = Height, Depth = 1 },
                    },
                ]);
                // Makes the copied bytes visible to the CPU.
                commands.PipelineBarrier(
                    VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.HostBit, VkDependencyFlags.None,
                    [
                        new VkMemoryBarrier
                        {
                            SrcAccessMask = VkAccessFlags.TransferWriteBit,
                            DstAccessMask = VkAccessFlags.HostReadBit,
                        },
                    ],
                    [], []);
            });

            // Needed on memory that is not host-coherent; does nothing on memory that is.
            var invalidated = _gpu.Allocator.InvalidateAllocation(allocation, ByteSize.Zero, size);
            if (invalidated != VkResult.Success)
                throw new InvalidOperationException($"Could not read the GPU's pixels: {invalidated}");

            new ReadOnlySpan<byte>((void*)allocationInfo.PMappedData, pixels.Length).CopyTo(pixels);
        }
        finally
        {
            _gpu.Allocator.DestroyBuffer(buffer, allocation);
        }

        return pixels;
    }

    // The film's readback (Live/ShowcaseRun.cs): one buffer kept for the life of the target, so 2,700 frames make no garbage and no new card memory.
    private VkBuffer _staging; private VmaAllocation _stagingAllocation; private nint _stagingAt; private bool _hasStaging;

    /// <summary>The last rendered frame as tightly packed RGBA bytes, top row first, into <paramref name="pixels"/> (at least Width x Height x 4). The same picture
    /// as <see cref="ReadRgba8()"/>, through one staging buffer that is made on the first call and reused.</summary>
    public void ReadRgba8(Span<byte> pixels)
    {
        if (!_rendered)
            throw new InvalidOperationException("Nothing has been rendered into this target yet.");
        var bytes = checked(Width * Height * 4);
        if (pixels.Length < bytes)
            throw new ArgumentException($"The frame needs {bytes} bytes; {pixels.Length} were given.");
        var size = ByteSize.Of<byte>() * bytes;
        if (!_hasStaging)
        {
            var result = _gpu.Allocator.CreateBuffer(
                new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.TransferDstBit },
                new VmaAllocationCreateInfo
                {
                    Usage = VmaMemoryUsage.Auto,
                    Flags = VmaAllocationCreateFlags.HostAccessRandomBit | VmaAllocationCreateFlags.MappedBit,
                },
                out _staging,
                out _stagingAllocation,
                out var info
            );
            if (result != VkResult.Success)
                throw new InvalidOperationException($"Could not create the readback buffer: {result}");
            _stagingAt = (nint)info.PMappedData; _hasStaging = true;
        }
        var buffer = _staging;
        _gpu.SubmitAndWait(commands =>
        {
            commands.CopyImageToBuffer(Image, VkImageLayout.TransferSrcOptimal, buffer,
            [
                new VkBufferImageCopy
                {
                    ImageSubresource = ColorRange.ToLayers(),
                    ImageExtent = new VkExtent3D { Width = Width, Height = Height, Depth = 1 },
                },
            ]);
            // Makes the copied bytes visible to the CPU.
            commands.PipelineBarrier(
                VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.HostBit, VkDependencyFlags.None,
                [
                    new VkMemoryBarrier
                    {
                        SrcAccessMask = VkAccessFlags.TransferWriteBit,
                        DstAccessMask = VkAccessFlags.HostReadBit,
                    },
                ],
                [], []);
        });
        var invalidated = _gpu.Allocator.InvalidateAllocation(_stagingAllocation, ByteSize.Zero, size);
        if (invalidated != VkResult.Success)
            throw new InvalidOperationException($"Could not read the GPU's pixels: {invalidated}");
        new ReadOnlySpan<byte>((void*)_stagingAt, bytes).CopyTo(pixels);
    }

    private void Transition(
        CommandBuffer commands,
        VkImageLayout from,
        VkImageLayout to,
        VkPipelineStageFlags srcStage,
        VkPipelineStageFlags dstStage,
        VkAccessFlags srcAccess,
        VkAccessFlags dstAccess
    ) =>
        commands.PipelineBarrier(
            srcStage, dstStage, VkDependencyFlags.None, [], [],
            [
                new VkImageMemoryBarrier
                {
                    SrcAccessMask = srcAccess,
                    DstAccessMask = dstAccess,
                    OldLayout = from,
                    NewLayout = to,
                    SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                    DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                    Image = Image,
                    SubresourceRange = ColorRange,
                },
            ]
        );

    public void Dispose()
    {
        if (_hasStaging) _gpu.Allocator.DestroyBuffer(_staging, _stagingAllocation);
        _gpu.Device.DestroyImageView(View, null);
        _gpu.Allocator.DestroyImage(Image, _allocation);
    }
}
