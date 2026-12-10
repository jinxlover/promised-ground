using System.Numerics;
using Brutal;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Dirtside.Gfx;

/// <summary>
/// The HDR scene: linear RGBA16F colour plus a 32-bit float depth buffer with reversed Z (cleared to 0, nearer is
/// larger, compare with GreaterOrEqual).
/// Per frame: <see cref="BeginDepthPrepass"/> (every opaque caster writes depth) -> <see cref="EndDepthPrepass"/>
/// (depth becomes readable: SSAO) -> <see cref="Begin"/> (colour; depth attached read-only, test only: opaque
/// shading, then volumes and particles) -> <see cref="End"/> (colour and depth readable by post passes).
/// </summary>
public sealed unsafe class SceneTargets : IDisposable
{
    public const VkFormat ColorFormat = VkFormat.R16G16B16A16SFloat;
    public const VkFormat DepthFormat = VkFormat.D32SFloat;

    /// <summary>Layout of the colour image after <see cref="End"/>.</summary>
    public const VkImageLayout ColorReadLayout = VkImageLayout.ShaderReadOnlyOptimal;
    /// <summary>Layout of depth from <see cref="EndDepthPrepass"/> on: sampleable and usable as a read-only depth attachment.</summary>
    public const VkImageLayout DepthReadLayout = VkImageLayout.DepthStencilReadOnlyOptimal;

    private static readonly VkImageSubresourceRange ColorRange = Subresources.Single(VkImageAspectFlags.ColorBit);
    private static readonly VkImageSubresourceRange DepthRange = Subresources.Single(VkImageAspectFlags.DepthBit);

    private readonly GpuContext _gpu;
    private readonly VmaAllocation _colorAllocation;
    private readonly VmaAllocation _depthAllocation;

    public int Width { get; }
    public int Height { get; }
    /// <summary>The size TAA rebuilds the picture at (the window's), at least the render size: what comes after TAA (depth of field, bolts,
    /// bloom, the grade) works at this size.</summary>
    public int OutputWidth { get; }
    public int OutputHeight { get; }
    public VkExtent2D Extent => new(Width, Height);
    public VkImage Color { get; }
    public VkImageView ColorView { get; }
    public VkImage Depth { get; }
    public VkImageView DepthView { get; }

    public SceneTargets(GpuContext gpu, int width, int height, int outputWidth = 0, int outputHeight = 0)
    {
        _gpu = gpu;
        Width = width;
        Height = height;
        OutputWidth = Math.Max(width, outputWidth);
        OutputHeight = Math.Max(height, outputHeight);

        (Color, _colorAllocation) = CreateImage(ColorFormat,
            VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.StorageBit
            | VkImageUsageFlags.TransferSrcBit);
        (Depth, _depthAllocation) = CreateImage(DepthFormat,
            VkImageUsageFlags.DepthStencilAttachmentBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferSrcBit);
        ColorView = CreateView(Color, ColorFormat, ColorRange);
        DepthView = CreateView(Depth, DepthFormat, DepthRange);
        VolumeDepth = new GpuImage(gpu, width, height, VkFormat.R32G32B32A32SFloat,
            VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit);
        Particles = new GpuImage(gpu, width, height, VkFormat.R32UInt, VkImageUsageFlags.StorageBit | VkImageUsageFlags.TransferDstBit);
        for (var i = 0; i < 2; i++)
            Velocity[i] = new GpuImage(gpu, width, height, VelocityFormat,
                VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit
                | VkImageUsageFlags.TransferSrcBit);
        // Both start as "nothing moved" in their read layout, so the first frame's TAA can read last frame's target.
        gpu.SubmitAndWait(commands =>
        {
            var clear = new VkClearColorValue { Float32 = new float4(Render.Velocity.None, 0f, 0f, 0f) };
            foreach (var v in Velocity)
            {
                v.Transition(commands, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit,
                    VkAccessFlags.None, VkAccessFlags.TransferWriteBit, discard: true);
                commands.ClearColorImage(v.Image, VkImageLayout.TransferDstOptimal, &clear, [v.FullRange]);
                v.Transition(commands, VelocityReadLayout, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.ComputeShaderBit,
                    VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
            }
        });
    }

    /// <summary>Screen-space velocity of moving surfaces (Render/Velocity.cs), two targets used in turn: this frame's
    /// and last frame's (TAA reads both). Written in the depth prepass, then in <see cref="VelocityReadLayout"/>.</summary>
    public GpuImage[] Velocity { get; } = new GpuImage[2];
    public const VkFormat VelocityFormat = VkFormat.R16G16SFloat;
    public const VkImageLayout VelocityReadLayout = VkImageLayout.ShaderReadOnlyOptimal;
    private int _velocitySlot = -1;

    /// <summary>
    /// After the still casters' prepass (<see cref="BeginDepthPrepass"/>): closes it and opens a scope with the same
    /// depth (loaded) plus velocity target <paramref name="slot"/> cleared to <see cref="Render.Velocity.None"/>, for the
    /// moving casters. <see cref="EndDepthPrepass"/> closes it.
    /// </summary>
    public void BeginVelocityPrepass(CommandBuffer commands, int slot)
    {
        commands.EndRendering();
        // The still casters' depth writes come before the moving casters' tests and writes.
        Barrier(commands, Depth, DepthRange,
            VkImageLayout.DepthStencilAttachmentOptimal, VkImageLayout.DepthStencilAttachmentOptimal,
            VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkAccessFlags.DepthStencilAttachmentWriteBit,
            VkAccessFlags.DepthStencilAttachmentReadBit | VkAccessFlags.DepthStencilAttachmentWriteBit);
        var velocity = Velocity[slot];
        // Last read by TAA two frames ago (compute); its contents are replaced.
        velocity.Transition(commands, VkImageLayout.ColorAttachmentOptimal, VkPipelineStageFlags.ComputeShaderBit,
            VkPipelineStageFlags.ColorAttachmentOutputBit, VkAccessFlags.None,
            VkAccessFlags.ColorAttachmentWriteBit | VkAccessFlags.ColorAttachmentReadBit, discard: true);
        _velocitySlot = slot;

        var colorAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = velocity.View,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.Store,
            ClearValue = new VkClearColorValue { Float32 = new float4(Render.Velocity.None, 0f, 0f, 0f) },
        };
        var depthAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = DepthView,
            ImageLayout = VkImageLayout.DepthStencilAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.Store,
        };
        commands.BeginRendering(new VkRenderingInfo
        {
            RenderArea = new VkRect2D(Extent),
            LayerCount = 1,
            ColorAttachmentCount = 1,
            ColorAttachments = &colorAttachment,
            DepthAttachment = &depthAttachment,
        });
        SetViewport(commands);
    }

    /// <summary>
    /// Reversed-Z depth where the explosion volumes become mostly opaque (0 = no volume), General layout. TAA and depth
    /// of field use max(scene depth, this) so smoke is reprojected and focused like a surface. G and B: where smoke
    /// that is not glowing reaches 15% and 65% opacity (0 = never); particles fade behind those, so sparks inside a
    /// blast show through its hot core but not through dark smoke in front of them.
    /// </summary>
    public GpuImage VolumeDepth { get; }

    /// <summary>
    /// What the live particles (fx.frag) tell TAA about each pixel, General layout, cleared to 0 each frame with <see cref="VolumeDepth"/>. One uint, the
    /// largest written wins (imageAtomicMax): bits 25-31 how little TAA may trust the pixel's history (0..127: glowing streaks most, solid lumps
    /// least), bit 24 a solid particle covers it, bits 12-23 and 0-11 its motion in pixels (x, y; previous minus now, 1/16 pixel steps, 2048 = none).
    /// </summary>
    public GpuImage Particles { get; }

    /// <summary>Clears <see cref="VolumeDepth"/> (and <see cref="Particles"/>) to 0 (each frame, before the volumes and particles write them).</summary>
    public void ClearVolumeDepth(CommandBuffer commands)
    {
        if (VolumeDepth.Layout != VkImageLayout.General)
            VolumeDepth.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit,
                VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
        else
            // Last frame's readers (TAA, depth of field: compute; particles: fragment) and the composite's writes.
            Sync.Memory(commands, VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.FragmentShaderBit,
                VkPipelineStageFlags.TransferBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit,
                VkAccessFlags.TransferWriteBit);
        if (Particles.Layout != VkImageLayout.General)
            Particles.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit,
                VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
        var clear = new VkClearColorValue { Float32 = new float4(0f, 0f, 0f, 0f) };
        commands.ClearColorImage(VolumeDepth.Image, VkImageLayout.General, &clear, [VolumeDepth.FullRange]);
        var none = new VkClearColorValue { Uint32 = new uint4(0u, 0u, 0u, 0u) };
        commands.ClearColorImage(Particles.Image, VkImageLayout.General, &none, [Particles.FullRange]);
        // The clear is visible to whoever comes next: the volume composite (compute write), or - when no volume is
        // active and the composite does not run - TAA and depth of field (compute) and particles (fragment) reading it.
        Sync.Memory(commands, VkPipelineStageFlags.TransferBit,
            VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.FragmentShaderBit,
            VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
    }

    /// <summary>Clears depth and opens a depth-only scope (viewport and scissor set) for the prepass.</summary>
    public void BeginDepthPrepass(CommandBuffer commands)
    {
        Barrier(commands, Depth, DepthRange,
            VkImageLayout.Undefined, VkImageLayout.DepthStencilAttachmentOptimal,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit
            | VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkAccessFlags.None, VkAccessFlags.DepthStencilAttachmentWriteBit | VkAccessFlags.DepthStencilAttachmentReadBit);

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
            DepthAttachment = &depthAttachment,
        });
        SetViewport(commands);
    }

    /// <summary>Closes the prepass; depth becomes readable by shaders and by read-only depth tests.</summary>
    public void EndDepthPrepass(CommandBuffer commands)
    {
        commands.EndRendering();
        Barrier(commands, Depth, DepthRange,
            VkImageLayout.DepthStencilAttachmentOptimal, DepthReadLayout,
            VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit
            | VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkAccessFlags.DepthStencilAttachmentWriteBit,
            VkAccessFlags.ShaderReadBit | VkAccessFlags.DepthStencilAttachmentReadBit);
        if (_velocitySlot >= 0)
        {
            Velocity[_velocitySlot].Transition(commands, VelocityReadLayout, VkPipelineStageFlags.ColorAttachmentOutputBit,
                VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.ColorAttachmentWriteBit, VkAccessFlags.ShaderReadBit);
            _velocitySlot = -1;
        }
    }

    /// <summary>
    /// Clears colour and opens the shading scope with the prepass depth attached read-only (pipelines test with
    /// GreaterOrEqual and do not write depth). Viewport and scissor are set.
    /// </summary>
    public void Begin(CommandBuffer commands, float4 clearColor) => Begin(commands, clearColor, default, 0);

    /// <summary>
    /// v0.3.3 (v033-perf 2d): the shading scope with a rate image (<paramref name="rateView"/>, one texel per <paramref name="texel"/> pixels a side, in
    /// FragmentShadingRateAttachmentOptimalKHR): only pipelines made with GraphicsOptions.RateImage may draw in it (the land). <see cref="Again"/> then reopens the scope
    /// without it for everything else. A null view: the plain scope, as before.
    /// </summary>
    public void Begin(CommandBuffer commands, float4 clearColor, VkImageView rateView, int texel)
    {
        // Undefined discards last frame's contents; the source stages make this frame wait for any earlier
        // pass that sampled the colour image.
        Barrier(commands, Color, ColorRange,
            VkImageLayout.Undefined, VkImageLayout.ColorAttachmentOptimal,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.TransferBit,
            VkPipelineStageFlags.ColorAttachmentOutputBit,
            VkAccessFlags.None, VkAccessFlags.ColorAttachmentWriteBit | VkAccessFlags.ColorAttachmentReadBit);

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
            ImageLayout = DepthReadLayout,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.None,
        };
        var rate = new VkRenderingFragmentShadingRateAttachmentInfoKHR
        {
            ImageView = rateView,
            ImageLayout = VkImageLayout.FragmentShadingRateAttachmentOptimalKHR,
            ShadingRateAttachmentTexelSize = new VkExtent2D { Width = Math.Max(1, texel), Height = Math.Max(1, texel) },
        };
        commands.BeginRendering(new VkRenderingInfo
        {
            Next = rateView.IsNull() ? null : &rate,
            RenderArea = new VkRect2D(Extent),
            LayerCount = 1,
            ColorAttachmentCount = 1,
            ColorAttachments = &colorAttachment,
            DepthAttachment = &depthAttachment,
        });
        SetViewport(commands);
    }

    /// <summary>
    /// v0.3.3 (v033-perf 2d): closes the shading scope begun with a rate image and opens it again without one (colour kept, depth read-only), after the land: the rest of
    /// the scene draws here as before. Close it with <see cref="End"/>.
    /// </summary>
    public void Again(CommandBuffer commands)
    {
        commands.EndRendering();
        Barrier(commands, Color, ColorRange,
            VkImageLayout.ColorAttachmentOptimal, VkImageLayout.ColorAttachmentOptimal,
            VkPipelineStageFlags.ColorAttachmentOutputBit, VkPipelineStageFlags.ColorAttachmentOutputBit,
            VkAccessFlags.ColorAttachmentWriteBit, VkAccessFlags.ColorAttachmentWriteBit | VkAccessFlags.ColorAttachmentReadBit);
        var colorAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = ColorView,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.Store,
        };
        var depthAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = DepthView,
            ImageLayout = DepthReadLayout,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.None,
        };
        commands.BeginRendering(new VkRenderingInfo
        {
            RenderArea = new VkRect2D(Extent),
            LayerCount = 1,
            ColorAttachmentCount = 1,
            ColorAttachments = &colorAttachment,
            DepthAttachment = &depthAttachment,
        });
        SetViewport(commands);
    }

    /// <summary>Closes the shading scope and makes colour readable by fragment and compute shaders.</summary>
    public void End(CommandBuffer commands)
    {
        commands.EndRendering();
        Barrier(commands, Color, ColorRange,
            VkImageLayout.ColorAttachmentOptimal, ColorReadLayout,
            VkPipelineStageFlags.ColorAttachmentOutputBit,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ColorAttachmentWriteBit, VkAccessFlags.ShaderReadBit);
    }

    /// <summary>After <see cref="End"/>: colour goes to General so compute passes (volumes) can read and write it.</summary>
    public void ColorToGeneral(CommandBuffer commands) =>
        Barrier(commands, Color, ColorRange, ColorReadLayout, VkImageLayout.General,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);

    /// <summary>Back from General (after compute writes) to <see cref="ColorReadLayout"/>, as <see cref="End"/> leaves it.</summary>
    public void ColorFromGeneral(CommandBuffer commands) =>
        Barrier(commands, Color, ColorRange, VkImageLayout.General, ColorReadLayout,
            VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit);

    /// <summary>
    /// Reopens the shading scope after <see cref="End"/> without clearing (particles after volumes): colour loaded,
    /// depth attached read-only. Close it with <see cref="End"/>.
    /// </summary>
    public void Resume(CommandBuffer commands)
    {
        Barrier(commands, Color, ColorRange, ColorReadLayout, VkImageLayout.ColorAttachmentOptimal,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.ColorAttachmentOutputBit,
            VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit,
            VkAccessFlags.ColorAttachmentWriteBit | VkAccessFlags.ColorAttachmentReadBit);
        var colorAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = ColorView,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.Store,
        };
        var depthAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = DepthView,
            ImageLayout = DepthReadLayout,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.None,
        };
        commands.BeginRendering(new VkRenderingInfo
        {
            RenderArea = new VkRect2D(Extent),
            LayerCount = 1,
            ColorAttachmentCount = 1,
            ColorAttachments = &colorAttachment,
            DepthAttachment = &depthAttachment,
        });
        SetViewport(commands);
    }

    private void SetViewport(CommandBuffer commands)
    {
        commands.SetViewport(0, [new VkViewport { Width = Width, Height = Height, MinDepth = 0f, MaxDepth = 1f }]);
        commands.SetScissor(0, [new VkRect2D(Extent)]);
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

    /// <summary>Velocity target <paramref name="slot"/> after a frame (checks): x, y in pixels per texel, row by row.</summary>
    public Vector2[] ReadVelocity(int slot)
    {
        var v = Velocity[slot];
        var bytes = Read(v.Image, VelocityReadLayout, VkImageAspectFlags.ColorBit, 4);
        var result = new Vector2[Width * Height];
        for (var i = 0; i < result.Length; i++)
            result[i] = new Vector2((float)BitConverter.ToHalf(bytes, i * 4), (float)BitConverter.ToHalf(bytes, i * 4 + 2));
        return result;
    }

    /// <summary>The depth buffer after a frame (checks): reversed Z per texel, row by row.</summary>
    public float[] ReadDepth()
    {
        var bytes = Read(Depth, DepthReadLayout, VkImageAspectFlags.DepthBit, 4);
        var result = new float[Width * Height];
        Buffer.BlockCopy(bytes, 0, result, 0, bytes.Length);
        return result;
    }

    /// <summary>Copies a whole image (in <paramref name="layout"/>, last used by shaders or depth tests) to the CPU and
    /// leaves it in that layout. Between frames only.</summary>
    private byte[] Read(VkImage image, VkImageLayout layout, VkImageAspectFlags aspect, int bytesPerTexel)
    {
        var size = (ByteSize)(Width * Height * bytesPerTexel);
        var result = _gpu.Allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.TransferDstBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessRandomBit | VmaAllocationCreateFlags.MappedBit,
            },
            out var buffer, out var allocation, out var info);
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create the readback buffer: {result}");
        var range = Subresources.Single(aspect);
        var all = VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit
            | VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit;
        try
        {
            _gpu.SubmitAndWait(commands =>
            {
                Barrier(commands, image, range, layout, VkImageLayout.TransferSrcOptimal, all, VkPipelineStageFlags.TransferBit,
                    VkAccessFlags.None, VkAccessFlags.TransferReadBit);
                commands.CopyImageToBuffer(image, VkImageLayout.TransferSrcOptimal, buffer,
                [
                    new VkBufferImageCopy
                    {
                        ImageSubresource = range.ToLayers(),
                        ImageExtent = new VkExtent3D { Width = Width, Height = Height, Depth = 1 },
                    },
                ]);
                Barrier(commands, image, range, VkImageLayout.TransferSrcOptimal, layout, VkPipelineStageFlags.TransferBit, all,
                    VkAccessFlags.None, VkAccessFlags.ShaderReadBit);
                commands.PipelineBarrier(VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.HostBit, VkDependencyFlags.None,
                    [new VkMemoryBarrier { SrcAccessMask = VkAccessFlags.TransferWriteBit, DstAccessMask = VkAccessFlags.HostReadBit }], [], []);
            });
            _gpu.Allocator.InvalidateAllocation(allocation, ByteSize.Zero, size);
            var bytes = new byte[Width * Height * bytesPerTexel];
            new ReadOnlySpan<byte>((void*)info.PMappedData, bytes.Length).CopyTo(bytes);
            return bytes;
        }
        finally
        {
            _gpu.Allocator.DestroyBuffer(buffer, allocation);
        }
    }

    public void Dispose()
    {
        VolumeDepth?.Dispose();
        Particles?.Dispose();
        foreach (var v in Velocity)
            v?.Dispose();
        _gpu.Device.DestroyImageView(ColorView, null);
        _gpu.Device.DestroyImageView(DepthView, null);
        _gpu.Allocator.DestroyImage(Color, _colorAllocation);
        _gpu.Allocator.DestroyImage(Depth, _depthAllocation);
    }
}
