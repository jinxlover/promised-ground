using Brutal;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using WinterLine.Gfx;
using WinterLine.Scene;

namespace WinterLine.Render;

/// <summary>
/// The battle's ground marks on the GPU: a height texture (R32F, one texel per vertex of the terrain mesh's 0.125 m
/// patch grid, read with texelFetch by terrain.vert and terrain_depth.vert) and a mask texture (RGBA8, 0.0625 m, read
/// filtered by terrain.frag), both over the 100 x 70 m patch (shaders/ground_marks.glsl). Each frame
/// <see cref="Prepare"/> brings the <see cref="GroundCanvas"/> to the frame's time and <see cref="Record"/> copies the
/// rectangles that changed; nothing else is rebuilt. Set 0 of <see cref="DepthLayout"/>-style pipelines or set 2 of
/// the shading layout is <see cref="Set"/>.
/// </summary>
public sealed unsafe class GroundMarksGpu : IDisposable
{
    private readonly GpuContext _gpu;
    private readonly GpuImage _height, _mask;
    private readonly VkSampler _nearest, _linear;
    private readonly VkBuffer _staging;
    private readonly VmaAllocation _stagingAllocation;
    private readonly nint _mapped;
    private readonly ulong _maskOffset;
    private readonly DescriptorSets _sets;
    private GroundCanvas? _canvas;
    private bool _heightChanged, _maskChanged;

    private static readonly GroundGrid Hg = GroundMarks.HeightGrid, Mg = GroundMarks.MaskGrid;

    public VkDescriptorSetLayout Layout => _sets.Layout;
    public VkDescriptorSet Set => _sets[0];
    /// <summary>Changes whenever the height texture changes (the terrain's shadow version follows it).</summary>
    public long HeightVersion { get; private set; }
    /// <summary>Texels uploaded by the last frame (checks and timing).</summary>
    public long LastUploadTexels { get; private set; }

    public GroundMarksGpu(GpuContext gpu)
    {
        _gpu = gpu;
        var usage = VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit;
        _height = new GpuImage(gpu, Hg.Width, Hg.Height, VkFormat.R32SFloat, usage);
        _mask = new GpuImage(gpu, Mg.Width, Mg.Height, VkFormat.R8G8B8A8UNorm, usage);
        _nearest = Sync.CreateSampler(gpu, VkFilter.Nearest);
        _linear = Sync.CreateSampler(gpu, VkFilter.Linear);

        var heightBytes = (ulong)(Hg.Width * Hg.Height * 4);
        _maskOffset = heightBytes;
        var size = new ByteSize64((ulong)(heightBytes + (ulong)(Mg.Width * Mg.Height * 4)));
        var result = gpu.Allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.TransferSrcBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit,
            },
            out var buffer, out var allocation, out var info);
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create the ground marks staging buffer: {result}");
        _staging = buffer;
        _stagingAllocation = allocation;
        _mapped = (nint)info.PMappedData;

        var stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
        _sets = new DescriptorSets(gpu,
        [
            new Binding(VkDescriptorType.CombinedImageSampler, 1, stages),
            new Binding(VkDescriptorType.CombinedImageSampler, 1, stages),
        ]);
        _sets.WriteImage(0, 0, VkDescriptorType.CombinedImageSampler, _height.View, VkImageLayout.ShaderReadOnlyOptimal, _nearest);
        _sets.WriteImage(0, 1, VkDescriptorType.CombinedImageSampler, _mask.View, VkImageLayout.ShaderReadOnlyOptimal, _linear);

        // Both start empty (no marks) and readable.
        gpu.SubmitAndWait(commands =>
        {
            var clear = new VkClearColorValue { Float32 = new float4(0f, 0f, 0f, 0f) };
            foreach (var image in new[] { _height, _mask })
            {
                image.Transition(commands, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit,
                    VkAccessFlags.None, VkAccessFlags.TransferWriteBit, discard: true);
                commands.ClearColorImage(image.Image, VkImageLayout.TransferDstOptimal, &clear, [image.FullRange]);
                image.Transition(commands, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit,
                    VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit,
                    VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
            }
        });
    }

    /// <summary>Which marks to draw (null: none). The next frame starts from nothing.</summary>
    public void SetMarks(GroundMarks? marks)
    {
        _canvas = marks is null ? null : new GroundCanvas(marks);
        if (marks is null)
            return;
        _canvas!.Update(float.NegativeInfinity); // everything zero, full upload on the first frame
        _pendingFull = true;
    }

    private bool _pendingFull;

    /// <summary>Brings the marks to <paramref name="time"/> on the CPU and writes what changed into the staging
    /// buffer (before the frame is recorded; frames are submitted and waited one at a time).</summary>
    public void Prepare(float time)
    {
        _heightChanged = _maskChanged = false;
        LastUploadTexels = 0;
        if (_canvas is not { } canvas)
            return;
        canvas.Update(time);
        if (_pendingFull)
        {
            canvas.DirtyHeight.Clear();
            canvas.DirtyHeight.Add(new GroundRect(0, 0, Hg.Width, Hg.Height));
            canvas.DirtyMask.Clear();
            canvas.DirtyMask.Add(new GroundRect(0, 0, Mg.Width, Mg.Height));
            _pendingFull = false;
        }
        _heightChanged = canvas.DirtyHeight.Count > 0;
        _maskChanged = canvas.DirtyMask.Count > 0;
        if (_heightChanged)
            HeightVersion++;
        fixed (float* h = canvas.Height)
            foreach (var r in canvas.DirtyHeight)
                CopyRows(r, (byte*)h, 0, Hg.Width);
        fixed (uint* m = canvas.Mask)
            foreach (var r in canvas.DirtyMask)
                CopyRows(r, (byte*)m, _maskOffset, Mg.Width);
        if (_heightChanged || _maskChanged)
            _gpu.Allocator.FlushAllocation(_stagingAllocation, ByteSize.Zero, (ByteSize)(int)(_maskOffset + (ulong)(Mg.Width * Mg.Height * 4)));
    }

    private void CopyRows(GroundRect r, byte* source, ulong offset, int width)
    {
        var rowBytes = (r.X1 - r.X0) * 4;
        for (var j = r.Z0; j < r.Z1; j++)
        {
            var at = (ulong)((j * width + r.X0) * 4);
            Buffer.MemoryCopy(source + at, (byte*)_mapped + offset + at, rowBytes, rowBytes);
        }
        LastUploadTexels += r.Area;
    }

    /// <summary>Records the copies of what <see cref="Prepare"/> found changed (outside any rendering scope).</summary>
    public void Record(CommandBuffer commands)
    {
        if (_canvas is not { } canvas)
            return;
        if (_heightChanged)
            Upload(commands, _height, canvas.DirtyHeight, 0, Hg.Width);
        if (_maskChanged)
            Upload(commands, _mask, canvas.DirtyMask, _maskOffset, Mg.Width);
    }

    private void Upload(CommandBuffer commands, GpuImage image, List<GroundRect> rects, ulong offset, int width)
    {
        var readers = VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit;
        image.Transition(commands, VkImageLayout.TransferDstOptimal, readers, VkPipelineStageFlags.TransferBit,
            VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
        var regions = rects.Select(r => new VkBufferImageCopy
        {
            BufferOffset = new ByteSize64((ulong)(offset + (ulong)((r.Z0 * width + r.X0) * 4))),
            BufferRowLength = width,
            BufferImageHeight = 0,
            ImageSubresource = new VkImageSubresourceLayers { AspectMask = VkImageAspectFlags.ColorBit, MipLevel = 0, BaseArrayLayer = 0, LayerCount = 1 },
            ImageOffset = new VkOffset3D { X = r.X0, Y = r.Z0, Z = 0 },
            ImageExtent = new VkExtent3D { Width = r.X1 - r.X0, Height = r.Z1 - r.Z0, Depth = 1 },
        }).ToArray();
        commands.CopyBufferToImage(_staging, image.Image, VkImageLayout.TransferDstOptimal, regions);
        image.Transition(commands, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit, readers,
            VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
    }

    public void Dispose()
    {
        _sets?.Dispose();
        if (!_staging.IsNull())
            _gpu.Allocator.DestroyBuffer(_staging, _stagingAllocation);
        if (!_linear.IsNull()) _gpu.Device.DestroySampler(_linear, null);
        if (!_nearest.IsNull()) _gpu.Device.DestroySampler(_nearest, null);
        _mask?.Dispose();
        _height?.Dispose();
    }
}
