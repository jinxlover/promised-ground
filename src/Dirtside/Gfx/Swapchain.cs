using Brutal;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Dirtside.Gfx;

/// <summary>
/// The window's swapchain. The scene is always rendered at a fixed size (1920x1080 by default, the size of the
/// comparison sheets) into <see cref="OffscreenTarget"/>; each frame that image is scaled into the window with its
/// aspect kept (black bars fill the rest). The swapchain is rebuilt when the window size changes or the driver reports
/// it out of date; nothing is drawn while the window has no area (minimised).
/// </summary>
public sealed unsafe class Swapchain : IDisposable
{
    private static readonly VkImageSubresourceRange ColorRange = Subresources.Single(VkImageAspectFlags.ColorBit);

    private readonly GpuContext _gpu;
    private VkSwapchainKHR _swapchain;
    private VkImage[] _images = [];
    private VkImageView[] _views = [];
    private VkSemaphore[] _renderFinished = [];
    private readonly VkSemaphore[] _imageAvailable = new VkSemaphore[GpuContext.FramesInFlight]; // v0.2 (frames): one per frame slot (GpuContext.Slot)

    public VkFormat Format { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int ImageCount => _images.Length;
    public VkPresentModeKHR PresentMode { get; private set; }
    /// <summary>v0.1.2 (app): wait for the screen (the usual). Off: the next build of the swapchain presents as soon as a frame is ready.</summary>
    public bool Vsync { get; set; } = true;
    /// <summary>How many times the swapchain has been (re)built.</summary>
    public int Builds { get; private set; }
    public bool IsUsable => !_swapchain.IsNull() && Width > 0 && Height > 0;

    public Swapchain(GpuContext gpu, int width, int height)
    {
        if (gpu.Surface.IsNull())
            throw new InvalidOperationException("A swapchain needs a GPU context made for a window.");
        _gpu = gpu;
        for (var i = 0; i < _imageAvailable.Length; i++) _imageAvailable[i] = gpu.Device.CreateSemaphore(new VkSemaphoreCreateInfo(), null);
        Rebuild(width, height);
    }

    /// <summary>
    /// Rebuilds for a window of this many pixels. Returns false (and holds no swapchain) while the window has no area;
    /// call again when it has one.
    /// </summary>
    public bool Rebuild(int width, int height)
    {
        // v0.2 (frames): the frames still on the card, and a present still queued, finish first.
        _gpu.Settle(); _gpu.Device.WaitIdle();
        var physical = _gpu.PhysicalDevice;
        var surface = _gpu.Surface;
        var capabilities = physical.GetSurfaceCapabilitiesKHR(surface);

        var extent = capabilities.CurrentExtent;
        if (extent.Width == -1 && extent.Height == -1)
            extent = new VkExtent2D(
                Math.Clamp(width, capabilities.MinImageExtent.Width, capabilities.MaxImageExtent.Width),
                Math.Clamp(height, capabilities.MinImageExtent.Height, capabilities.MaxImageExtent.Height));
        if (extent.Width <= 0 || extent.Height <= 0 || width <= 0 || height <= 0)
        {
            DestroySwapchain(_swapchain);
            Width = Height = 0;
            return false;
        }

        var formats = new VkSurfaceFormatKHR[physical.GetSurfaceFormatsKHR_Count(surface)];
        physical.GetSurfaceFormatsKHR_Write(surface, formats);
        // A UNORM swapchain shows the rendered bytes as they are, exactly like the PNG captures.
        var chosen = formats.FirstOrDefault(f => f.Format == VkFormat.B8G8R8A8UNorm, formats.FirstOrDefault(f => f.Format == VkFormat.R8G8B8A8UNorm, formats[0]));
        var features = physical.GetFormatProperties(chosen.Format).OptimalTilingFeatures;
        if ((features & VkFormatFeatureFlags.BlitDstBit) == 0)
            throw new InvalidOperationException($"The window's image format {chosen.Format} cannot be drawn into by a scaled copy on this GPU.");

        // Vsync (FIFO, always supported): no tearing, and the GPU is not run flat out above the monitor's rate. v0.1.2 (app; B13 gap 60): the player may turn it off:
        // then mailbox where the card has it (no tearing, no waiting), else immediate, else FIFO after all.
        PresentMode = VkPresentModeKHR.FifoKHR;
        if (!Vsync)
        {
            var modes = new VkPresentModeKHR[physical.GetSurfacePresentModesKHR_Count(surface)]; physical.GetSurfacePresentModesKHR_Write(surface, modes);
            if (Array.IndexOf(modes, VkPresentModeKHR.MailboxKHR) >= 0) PresentMode = VkPresentModeKHR.MailboxKHR; else if (Array.IndexOf(modes, VkPresentModeKHR.ImmediateKHR) >= 0) PresentMode = VkPresentModeKHR.ImmediateKHR;
        }

        var imageCount = Math.Max(capabilities.MinImageCount, 3);
        if (capabilities.MaxImageCount > 0)
            imageCount = Math.Min(imageCount, capabilities.MaxImageCount);

        VkCompositeAlphaFlagsKHR[] alphaModes =
        [
            VkCompositeAlphaFlagsKHR.OpaqueBitKHR, VkCompositeAlphaFlagsKHR.PreMultipliedBitKHR,
            VkCompositeAlphaFlagsKHR.PostMultipliedBitKHR, VkCompositeAlphaFlagsKHR.InheritBitKHR,
        ];
        var compositeAlpha = alphaModes.First(mode => (capabilities.SupportedCompositeAlpha & mode) != 0);

        var old = _swapchain;
        _swapchain = _gpu.Device.CreateSwapchainKHR(
            new VkSwapchainCreateInfoKHR
            {
                Surface = surface,
                MinImageCount = imageCount,
                ImageFormat = chosen.Format,
                ImageColorSpace = chosen.ColorSpace,
                ImageExtent = extent,
                ImageArrayLayers = 1,
                // TransferSrc only for the smoke test's readback of what the window shows.
                ImageUsage = VkImageUsageFlags.TransferDstBit
                    | ((capabilities.SupportedUsageFlags & VkImageUsageFlags.TransferSrcBit) != 0 ? VkImageUsageFlags.TransferSrcBit : 0)
                    | VkImageUsageFlags.ColorAttachmentBit, // the playable game draws its panels straight into the window
                ImageSharingMode = VkSharingMode.Exclusive,
                PreTransform = capabilities.CurrentTransform,
                CompositeAlpha = compositeAlpha,
                PresentMode = PresentMode,
                Clipped = true,
                OldSwapchain = old,
            },
            null);
        DestroySwapchain(old);

        _images = new VkImage[_gpu.Device.GetSwapchainImagesKHR_Count(_swapchain)];
        _gpu.Device.GetSwapchainImagesKHR_Write(_swapchain, _images);
        _views = _images.Select(i => _gpu.Device.CreateImageView(new VkImageViewCreateInfo { Image = i, ViewType = VkImageViewType._2D, Format = chosen.Format, SubresourceRange = ColorRange }, null)).ToArray();
        _renderFinished = _images.Select(_ => _gpu.Device.CreateSemaphore(new VkSemaphoreCreateInfo(), null)).ToArray();
        Format = chosen.Format;
        Width = extent.Width;
        Height = extent.Height;
        Builds++;
        return true;
    }

    /// <summary>
    /// Gets the next image to draw into. False when the swapchain is out of date (rebuild, then try next frame) or
    /// there is none (minimised).
    /// </summary>
    public bool TryAcquire(out int imageIndex, out bool suboptimal)
    {
        imageIndex = -1;
        suboptimal = false;
        if (!IsUsable)
            return false;
        _gpu.BeginFrame(); // v0.2 (frames): the slot's semaphore is free once the slot's last frame has finished
        try
        {
            var result = _gpu.Device.AcquireNextImageKHR(_swapchain, unchecked((nint)5_000_000_000L), _imageAvailable[_gpu.Slot],
                VkFence.NullHandle, out imageIndex);
            if (result == VkResult.Timeout || result == VkResult.NotReady)
                return false;
            suboptimal = result == VkResult.SuboptimalKHR;
            return result is VkResult.Success or VkResult.SuboptimalKHR;
        }
        catch (VkResultError e) when (e.Result is VkResult.ErrorOutOfDateKHR or VkResult.ErrorSurfaceLostKHR)
        {
            return false;
        }
    }

    /// <summary>Semaphores for the frame that draws into <paramref name="imageIndex"/>.</summary>
    public PresentSync SyncFor(int imageIndex) =>
        new(_imageAvailable[_gpu.Slot], VkPipelineStageFlags.TransferBit, _renderFinished[imageIndex]);

    /// <summary>Shows the image. False when the swapchain needs a rebuild.</summary>
    public bool Present(int imageIndex)
    {
        var swapchain = _swapchain;
        var index = imageIndex;
        var wait = _renderFinished[imageIndex];
        try
        {
            var result = _gpu.Queue.PresentKHR(new VkPresentInfoKHR
            {
                WaitSemaphoreCount = 1,
                WaitSemaphores = &wait,
                SwapchainCount = 1,
                Swapchains = &swapchain,
                ImageIndices = &index,
            });
            return result == VkResult.Success;
        }
        catch (VkResultError e) when (e.Result is VkResult.ErrorOutOfDateKHR or VkResult.ErrorSurfaceLostKHR)
        {
            return false;
        }
    }

    /// <summary>The rectangle (x0, y0, x1, y1) a <paramref name="srcW"/> x <paramref name="srcH"/> image fills when
    /// scaled into <paramref name="dstW"/> x <paramref name="dstH"/> with its aspect kept, centred.</summary>
    public static (int X0, int Y0, int X1, int Y1) Letterbox(int srcW, int srcH, int dstW, int dstH)
    {
        if (srcW <= 0 || srcH <= 0 || dstW <= 0 || dstH <= 0)
            return (0, 0, 0, 0);
        var scale = Math.Min(dstW / (double)srcW, dstH / (double)srcH);
        var w = Math.Clamp((int)Math.Round(srcW * scale), 1, dstW);
        var h = Math.Clamp((int)Math.Round(srcH * scale), 1, dstH);
        var x = (dstW - w) / 2;
        var y = (dstH - h) / 2;
        return (x, y, x + w, y + h);
    }

    /// <summary>
    /// Records: black bars, then <paramref name="source"/> (in TransferSrcOptimal, written by earlier commands in this
    /// buffer) scaled into the image, which is left ready to present.
    /// </summary>
    /// <param name="source">Null: nothing but black.</param>
    /// <param name="over">Draws on top, in the window's own pixels (the image is a colour attachment then).</param>
    /// <param name="cover">Fill the window and cut off what doesn't fit, instead of black bars.</param>
    public void RecordBlit(CommandBuffer commands, int imageIndex, OffscreenTarget? source, Action<CommandBuffer, VkImageView>? over = null, bool cover = false)
    {
        var image = _images[imageIndex];
        // The acquire semaphore is waited at the transfer stage; Undefined discards the old contents.
        Barrier(commands, image, VkImageLayout.Undefined, VkImageLayout.TransferDstOptimal,
            VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
        var black = new VkClearColorValue { Float32 = new float4(0f, 0f, 0f, 1f) };
        commands.ClearColorImage(image, VkImageLayout.TransferDstOptimal, &black, [ColorRange]);
        Barrier(commands, image, VkImageLayout.TransferDstOptimal, VkImageLayout.TransferDstOptimal,
            VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.TransferWriteBit);

        // The scene's own copy: its last writer was the grade (colour attachment), already made visible to transfer
        // reads by OffscreenTarget's closing barrier.
        if (source is not null)
        {
            var (x0, y0, x1, y1) = cover ? (0, 0, Width, Height) : Letterbox(source.Width, source.Height, Width, Height);
            var (u0, v0, u1, v1) = cover ? Letterbox(Width, Height, source.Width, source.Height) : (0, 0, source.Width, source.Height);
            var blit = new VkImageBlit
            {
                SrcSubresource = ColorRange.ToLayers(),
                DstSubresource = ColorRange.ToLayers(),
            };
            blit.SrcOffsets[0] = new VkOffset3D { X = u0, Y = v0, Z = 0 };
            blit.SrcOffsets[1] = new VkOffset3D { X = u1, Y = v1, Z = 1 };
            blit.DstOffsets[0] = new VkOffset3D { X = x0, Y = y0, Z = 0 };
            blit.DstOffsets[1] = new VkOffset3D { X = x1, Y = y1, Z = 1 };
            var same = x1 - x0 == u1 - u0 && y1 - y0 == v1 - v0;
            commands.BlitImage(source.Image, VkImageLayout.TransferSrcOptimal, image, VkImageLayout.TransferDstOptimal, [blit],
                same ? VkFilter.Nearest : VkFilter.Linear);
        }
        if (_captureBare && !_captureBuffer.IsNull())
        {
            RecordCapture(commands, image);
            Barrier(commands, image, VkImageLayout.TransferSrcOptimal, VkImageLayout.TransferDstOptimal,
                VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.TransferReadBit, VkAccessFlags.TransferWriteBit);
        }
        if (over is not null)
        {
            Barrier(commands, image, VkImageLayout.TransferDstOptimal, VkImageLayout.ColorAttachmentOptimal, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.ColorAttachmentOutputBit,
                VkAccessFlags.TransferWriteBit, VkAccessFlags.ColorAttachmentReadBit | VkAccessFlags.ColorAttachmentWriteBit);
            over(commands, _views[imageIndex]);
            Barrier(commands, image, VkImageLayout.ColorAttachmentOptimal, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.ColorAttachmentOutputBit, VkPipelineStageFlags.TransferBit,
                VkAccessFlags.ColorAttachmentWriteBit, VkAccessFlags.TransferWriteBit);
        }

        if (_captureBuffer.IsNull() || _captureBare)
        {
            Barrier(commands, image, VkImageLayout.TransferDstOptimal, VkImageLayout.PresentSrcKHR,
                VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.BottomOfPipeBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.None);
            return;
        }

        // Copy exactly what will be shown, then hand the image to presentation.
        RecordCapture(commands, image);
        Barrier(commands, image, VkImageLayout.TransferSrcOptimal, VkImageLayout.PresentSrcKHR,
            VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.BottomOfPipeBit, VkAccessFlags.None, VkAccessFlags.None);
    }

    /// <summary>The image as it is now, from TransferDstOptimal, into the capture buffer. Leaves it in TransferSrcOptimal.</summary>
    private void RecordCapture(CommandBuffer commands, VkImage image)
    {
        Barrier(commands, image, VkImageLayout.TransferDstOptimal, VkImageLayout.TransferSrcOptimal,
            VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.TransferReadBit);
        commands.CopyImageToBuffer(image, VkImageLayout.TransferSrcOptimal, _captureBuffer,
        [
            new VkBufferImageCopy
            {
                ImageSubresource = ColorRange.ToLayers(),
                ImageExtent = new VkExtent3D { Width = Width, Height = Height, Depth = 1 },
            },
        ]);
        commands.PipelineBarrier(VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.HostBit, VkDependencyFlags.None,
            [new VkMemoryBarrier { SrcAccessMask = VkAccessFlags.TransferWriteBit, DstAccessMask = VkAccessFlags.HostReadBit }], [], []);
        _captureSize = (Width, Height);
    }

    private VkBuffer _captureBuffer;
    private VmaAllocation _captureAllocation;
    private VmaAllocationInfo _captureInfo;
    private (int W, int H) _captureSize;
    private bool _captureBare;

    /// <summary>Somebody has asked for a capture and not fetched it yet.</summary>
    public bool Capturing => !_captureBuffer.IsNull();

    /// <summary>The next <see cref="RecordBlit"/> also copies the window image to the CPU.</summary>
    /// <param name="bare">Without what is drawn over the picture (panels, words).</param>
    public void RequestCapture(bool bare = false)
    {
        ReleaseCapture();
        _captureBare = bare;
        var size = (ByteSize)((long)Width * Height * 4);
        var result = _gpu.Allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.TransferDstBit },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.Auto, Flags = VmaAllocationCreateFlags.HostAccessRandomBit | VmaAllocationCreateFlags.MappedBit },
            out _captureBuffer, out _captureAllocation, out _captureInfo);
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create the window readback buffer: {result}");
    }

    /// <summary>After the frame's submit has finished: the window image as RGBA bytes (swizzled from BGRA if needed).</summary>
    public (int Width, int Height, byte[] Rgba) TakeCapture()
    {
        if (_captureBuffer.IsNull() || _captureSize.W == 0)
            throw new InvalidOperationException("No window capture was recorded.");
        _gpu.Settle(); // v0.2 (frames): the frame that copied it has finished
        var (w, h) = _captureSize;
        var bytes = new byte[w * h * 4];
        _gpu.Allocator.InvalidateAllocation(_captureAllocation, ByteSize.Zero, (ByteSize)bytes.Length);
        new ReadOnlySpan<byte>((void*)_captureInfo.PMappedData, bytes.Length).CopyTo(bytes);
        if (Format == VkFormat.B8G8R8A8UNorm)
            for (var i = 0; i < bytes.Length; i += 4)
                (bytes[i], bytes[i + 2]) = (bytes[i + 2], bytes[i]);
        ReleaseCapture();
        return (w, h, bytes);
    }

    /// <summary>As <see cref="TakeCapture"/>, but made small: three bytes a point, the middle of the window in the shape asked for. Null: nothing was recorded.</summary>
    public byte[]? TakeSmall(int width, int height)
    {
        var (w, h) = _captureSize;
        if (_captureBuffer.IsNull() || w == 0)
        {
            ReleaseCapture();
            return null;
        }
        _gpu.Settle(); // v0.2 (frames): the frame that copied it has finished
        _gpu.Allocator.InvalidateAllocation(_captureAllocation, ByteSize.Zero, (ByteSize)((long)w * h * 4));
        var from = new ReadOnlySpan<byte>((void*)_captureInfo.PMappedData, w * h * 4);
        var small = new byte[width * height * 3];
        var step = Math.Min(w / (double)width, h / (double)height);
        double left = (w - step * width) / 2, top = (h - step * height) / 2;
        const int samples = 4; // along each side of a point: enough against flicker, and quick
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                int a = 0, b = 0, c = 0;
                for (var k = 0; k < samples * samples; k++)
                {
                    var px = Math.Clamp((int)(left + (x + (k % samples + 0.5) / samples) * step), 0, w - 1);
                    var py = Math.Clamp((int)(top + (y + (k / samples + 0.5) / samples) * step), 0, h - 1);
                    var i = (py * w + px) * 4;
                    a += from[i]; b += from[i + 1]; c += from[i + 2];
                }
                var o = (y * width + x) * 3;
                if (Format == VkFormat.B8G8R8A8UNorm)
                    (a, c) = (c, a);
                small[o] = (byte)(a / 16); small[o + 1] = (byte)(b / 16); small[o + 2] = (byte)(c / 16);
            }
        ReleaseCapture();
        return small;
    }

    private void ReleaseCapture()
    {
        if (!_captureBuffer.IsNull())
        {
            _gpu.Settle(); // a frame may still copy into it
            _gpu.Allocator.DestroyBuffer(_captureBuffer, _captureAllocation);
        }
        _captureBuffer = VkBuffer.NullHandle;
        _captureSize = (0, 0);
    }

    private static void Barrier(CommandBuffer commands, VkImage image, VkImageLayout from, VkImageLayout to,
        VkPipelineStageFlags srcStage, VkPipelineStageFlags dstStage, VkAccessFlags srcAccess, VkAccessFlags dstAccess) =>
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
                SubresourceRange = ColorRange,
            },
        ]);

    private void DestroySwapchain(VkSwapchainKHR swapchain)
    {
        foreach (var s in _renderFinished)
            _gpu.Device.DestroySemaphore(s, null);
        _renderFinished = [];
        foreach (var v in _views)
            _gpu.Device.DestroyImageView(v, null);
        _views = [];
        _images = [];
        if (!swapchain.IsNull())
            _gpu.Device.DestroySwapchainKHR(swapchain, null);
        if (swapchain.Equals(_swapchain))
            _swapchain = VkSwapchainKHR.NullHandle;
    }

    public void Dispose()
    {
        try
        {
            _gpu.Device.WaitIdle();
        }
        catch (Exception e)
        {
            // A lost device: keep tearing down so the error that caused it stays the one reported.
            Console.Error.WriteLine($"Window teardown: {e.Message}");
        }
        ReleaseCapture();
        DestroySwapchain(_swapchain);
        foreach (var s in _imageAvailable) _gpu.Device.DestroySemaphore(s, null);
    }
}
