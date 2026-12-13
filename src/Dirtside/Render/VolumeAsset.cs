using System.Numerics;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Assets;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>
/// A .wlvol sequence resident on the GPU: one 3D image with the frames stacked along Z (frame f fills Z slices
/// f*DimZ .. f*DimZ + DimZ - 1), <see cref="MipCount"/> mips that never mix two frames (DimZ is a multiple of
/// 2^(MipCount-1)), box-filtered on the CPU. RG8 (density, temperature), or R8 when the sequence never burns (temperature then reads 0).
/// Per-frame emission totals and hot-centre positions are measured on the CPU for the blast's point light.
/// </summary>
public sealed unsafe class VolumeAsset : IDisposable
{
    public const int MipCount = 4;
    private const long StagingBytes = 48L << 20;

    private readonly GpuContext _gpu;

    public string Name { get; }
    public string Path { get; }
    public int DimX { get; }
    public int DimY { get; }
    public int DimZ { get; }
    public int FrameCount { get; }
    /// <summary>Frames in one stack along Z, and how many stacks lie beside each other along X (1 unless the card's 3D images are too short).</summary>
    public int Stacked { get; }
    public int Columns { get; }
    /// <summary>For the shader's table: the slot, the stacks beside the first, and how many mips finer the files are than this (<see cref="VolumeSequence.Halved"/>).</summary>
    public int Packed(int slot) => slot + 16 * (Columns - 1) + 4096 * _halvings;
    private readonly int _halvings;
    public float Fps { get; }
    public float VoxelMetres { get; }
    public float DensityMax { get; }
    public float TemperatureMax { get; }
    public bool Burns { get; }
    public Vector3 BoxMetres => new Vector3(DimX, DimY, DimZ) * VoxelMetres;
    public float Life => FrameCount / Fps;
    /// <summary>Per frame: sum over voxels of density * glow (0..1), in "fully glowing voxels".</summary>
    public float[] Emission { get; }
    /// <summary>Per frame: emission-weighted centre in unit box coordinates (pivot (0.5, 0, 0.5) when nothing glows).</summary>
    public Vector3[] HotCentre { get; }
    /// <summary>Per frame: the unit-box corners round everything that is not empty (six voxels of margin: the live shading reads blurred mips).</summary>
    public (Vector3 Min, Vector3 Max)[] Bounds { get; }
    /// <summary>v0.3.8 (speed back, air G): per frame, the unit-box corners round every voxel whose density is not 0, with no margin (Min above Max: none). Every mip
    /// of the frame is 0 outside it (the mips are plain means, <see cref="Halve"/>), so volume_light.comp passes over what lies farther off than a read reaches.</summary>
    public (Vector3 Min, Vector3 Max)[] Occupied { get; }
    /// <summary>The largest of <see cref="Emission"/>.</summary>
    public float PeakEmission { get; }
    public GpuVolume Volume { get; }
    public long Bytes => Volume.Bytes;
    private uint[]? _blocks;
    /// <summary>v0.3.11 (card): where the file holds nothing (<see cref="VolumeBlocks"/>), frame after frame; given once (the volume pass puts it on the card), then let go.</summary>
    public uint[] TakeBlocks() { var b = _blocks ?? []; _blocks = null; return b; }

    /// <summary>Glow of a temperature in kelvin: 0 below 900 K, 1 from 3100 K (the baked fire peaks near there) (shaders use the same curve).</summary>
    public static float Glow(float kelvin) => kelvin <= 0f ? 0f : MathF.Pow(Math.Clamp((kelvin - 900f) / 2200f, 0f, 1f), 1.4f);

    /// <summary>Reads and checks <paramref name="path"/> (throws <see cref="AssetException"/> naming it) before any GPU work.</summary>
    public static VolumeSequence Read(string path) => VolumeFile.Load(path);

    public VolumeAsset(GpuContext gpu, string name, string path, VolumeSequence seq)
    {
        _gpu = gpu;
        Name = name;
        Path = path;
        DimX = seq.DimX;
        DimY = seq.DimY;
        DimZ = seq.DimZ;
        FrameCount = seq.FrameCount;
        Fps = seq.Fps;
        _halvings = seq.Halvings;
        VoxelMetres = seq.VoxelMetres;
        DensityMax = seq.DensityMax;
        TemperatureMax = seq.TemperatureMax;

        var align = 1 << (MipCount - 1);
        if (DimX % align != 0 || DimY % align != 0 || DimZ % align != 0)
            throw new AssetException(path, $"volume {DimX}x{DimY}x{DimZ} must be a multiple of {align} on every side for its mips");
        // All frames in one stack if the card can (NVIDIA's), else in several beside each other along X.
        var limit = gpu.Longest3D;
        Stacked = Math.Min(FrameCount, limit / DimZ);
        Columns = Stacked == 0 ? 0 : (FrameCount + Stacked - 1) / Stacked;
        if (Stacked == 0 || DimX * Columns > limit || DimY > limit)
            throw new PlainTrouble("The graphics card in this PC is too old for the game's explosions.\n\n" + PlainTrouble.Driver, $"{path}: {FrameCount} frames of {DimX}x{DimY}x{DimZ} don't fit a 3D image of at most {limit} a side");

        (Emission, HotCentre, Burns, Bounds, Occupied) = Measure(seq);
        PeakEmission = MathF.Max(Emission.Max(), 1e-6f);
        var format = Burns ? VkFormat.R8G8UNorm : VkFormat.R8UNorm;
        const VkFormatFeatureFlags needed = VkFormatFeatureFlags.SampledImageFilterLinearBit | VkFormatFeatureFlags.SampledImageBit;
        if ((gpu.PhysicalDevice.GetFormatProperties(format).OptimalTilingFeatures & needed) != needed)
            throw new NotSupportedException($"This GPU cannot filter {format} images, which the volumes need.");

        Volume = new GpuVolume(gpu, DimX * Columns, DimY, DimZ * Stacked, format,
            VkImageUsageFlags.TransferDstBit | VkImageUsageFlags.SampledBit, MipCount);
        try
        {
            Upload(seq);
        }
        catch
        {
            Volume.Dispose();
            throw;
        }
    }

    private static (float[], Vector3[], bool, (Vector3, Vector3)[], (Vector3, Vector3)[]) Measure(VolumeSequence seq)
    {
        var emission = new float[seq.FrameCount];
        var centres = new Vector3[seq.FrameCount];
        var glowOfByte = new float[256];
        for (var b = 0; b < 256; b++)
            glowOfByte[b] = Glow(b / 255f * seq.TemperatureMax);
        var bounds = new (Vector3, Vector3)[seq.FrameCount]; var occupied = new (Vector3, Vector3)[seq.FrameCount];
        var size = new Vector3(seq.DimX, seq.DimY, seq.DimZ);
        Parallel.For(0, seq.FrameCount, f =>
        {
            var frame = seq.Frame(f);
            int x0 = seq.DimX, y0 = seq.DimY, z0 = seq.DimZ, x1 = -1, y1 = -1, z1 = -1;
            int ox0 = seq.DimX, oy0 = seq.DimY, oz0 = seq.DimZ, ox1 = -1, oy1 = -1, oz1 = -1; // v0.3.8 (speed back, air G): any density at all
            for (int z = 0, v = 0; z < seq.DimZ; z++)
            for (var y = 0; y < seq.DimY; y++)
            for (var x = 0; x < seq.DimX; x++, v += 2)
            {
                if (frame[v] == 0)
                    continue;
                ox0 = Math.Min(ox0, x); ox1 = Math.Max(ox1, x); oy0 = Math.Min(oy0, y); oy1 = Math.Max(oy1, y); oz0 = Math.Min(oz0, z); oz1 = Math.Max(oz1, z);
                if (frame[v] > 1)
                {
                    x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                    z0 = Math.Min(z0, z); z1 = Math.Max(z1, z);
                }
            }
            occupied[f] = ox1 < 0 ? (Vector3.One, Vector3.Zero) : (new Vector3(ox0, oy0, oz0) / size, new Vector3(ox1 + 1, oy1 + 1, oz1 + 1) / size);
            bounds[f] = x1 < 0 ? (Vector3.Zero, Vector3.Zero)
                : (Vector3.Max(new Vector3(x0 - 6, y0 - 6, z0 - 6), Vector3.Zero) / size, Vector3.Min(new Vector3(x1 + 7, y1 + 7, z1 + 7), size) / size);
        });
        var burnsIn = new bool[seq.FrameCount];
        Parallel.For(0, seq.FrameCount, f =>
        {
            var frame = seq.Frame(f);
            double sum = 0, sx = 0, sy = 0, sz = 0;
            var i = 0;
            for (var z = 0; z < seq.DimZ; z++)
            for (var y = 0; y < seq.DimY; y++)
            for (var x = 0; x < seq.DimX; x++, i += 2)
            {
                var t = frame[i + 1];
                if (t == 0)
                    continue;
                burnsIn[f] = true;
                var w = frame[i] / 255.0 * glowOfByte[t];
                sum += w;
                sx += w * x;
                sy += w * y;
                sz += w * z;
            }
            emission[f] = (float)sum;
            centres[f] = sum > 1e-6
                ? new Vector3((float)((sx / sum + 0.5) / seq.DimX), (float)((sy / sum + 0.5) / seq.DimY), (float)((sz / sum + 0.5) / seq.DimZ))
                : new Vector3(0.5f, 0f, 0.5f);
        });
        return (emission, centres, burnsIn.Contains(true), bounds, occupied);
    }

    private void Upload(VolumeSequence seq)
    {
        // Mips are box-filtered on the CPU (a GPU blit of a tall 3D image lost the device on this driver). Frame by frame,
        // so no mip mixes two frames. Staging holds a chunk of frames: all of level 0, then level 1, ...
        var texel = Burns ? 2 : 1;
        var levelBytes = new long[MipCount];
        for (var l = 0; l < MipCount; l++)
            levelBytes[l] = (long)(DimX >> l) * (DimY >> l) * (DimZ >> l) * texel;
        var frameBytes = levelBytes.Sum();
        var perChunk = (int)Math.Max(1, StagingBytes / frameBytes);
        var chunkBytes = frameBytes * Math.Min(perChunk, seq.FrameCount);

        Check(_gpu.Allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = new ByteSize((nuint)chunkBytes), Usage = VkBufferUsageFlags.TransferSrcBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit,
            },
            out var staging, out var stagingAllocation, out var stagingInfo), "volume staging buffer");
        try
        {
            var first = true;
            int blocksEach = VolumeBlocks.Count(DimX, DimY, DimZ); var blocks = _blocks = new uint[blocksEach * seq.FrameCount]; // v0.3.11 (card)
            for (int start = 0, count; start < seq.FrameCount; start += count)
            {
                count = Math.Min(Math.Min(perChunk, seq.FrameCount - start), Stacked - start % Stacked); // never over the end of a stack
                var levelOffset = new long[MipCount];
                for (var l = 1; l < MipCount; l++)
                    levelOffset[l] = levelOffset[l - 1] + levelBytes[l - 1] * count;
                // Mips are built in ordinary memory and then copied into the staging buffer: reading the previous level
                // back from the mapped (write-combined) staging memory took ~25 s at start-up. Frames are independent,
                // so they are built in parallel; the bytes are the same as before.
                var basePtr = (byte*)stagingInfo.PMappedData;
                var chunkStart = start;
                Parallel.For(0, count, f =>
                {
                    var src = seq.Frame(chunkStart + f);
                    var levels = new byte[MipCount][];
                    levels[0] = new byte[levelBytes[0]];
                    if (Burns)
                        src.CopyTo(levels[0]);
                    else
                        for (var v = 0; v < seq.VoxelCount; v++)
                            levels[0][v] = src[v * 2];
                    for (var l = 1; l < MipCount; l++)
                    {
                        levels[l] = new byte[levelBytes[l]];
                        Halve(levels[l - 1], levels[l], DimX >> (l - 1), DimY >> (l - 1), DimZ >> (l - 1), texel);
                    }
                    for (var l = 0; l < MipCount; l++)
                        levels[l].AsSpan().CopyTo(new Span<byte>(basePtr + levelOffset[l] + f * levelBytes[l], (int)levelBytes[l]));
                    VolumeBlocks.Fill(levels, texel, DimX, DimY, DimZ, blocks.AsSpan((chunkStart + f) * blocksEach, blocksEach)); // v0.3.11 (card)
                });
                Check(_gpu.Allocator.FlushAllocation(stagingAllocation, ByteSize.Zero, new ByteSize((nuint)(frameBytes * count))), "staging flush");
                var isFirst = first;
                first = false;
                var regions = new VkBufferImageCopy[MipCount];
                for (var l = 0; l < MipCount; l++)
                    regions[l] = new VkBufferImageCopy
                    {
                        BufferOffset = new ByteSize64((ulong)levelOffset[l]),
                        ImageSubresource = GpuVolume.Range(l, 1).ToLayers(),
                        ImageOffset = new VkOffset3D { X = start / Stacked * (DimX >> l), Y = 0, Z = start % Stacked * (DimZ >> l) },
                        ImageExtent = new VkExtent3D { Width = DimX >> l, Height = DimY >> l, Depth = count * (DimZ >> l) },
                    };
                _gpu.SubmitAndWait(commands =>
                {
                    if (isFirst)
                        Volume.Transition(commands, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit,
                            VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
                    commands.CopyBufferToImage(staging, Volume.Image, VkImageLayout.TransferDstOptimal, regions);
                });
            }
            _gpu.SubmitAndWait(commands =>
                Volume.Transition(commands, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit,
                    VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit));
        }
        finally
        {
            _gpu.Allocator.DestroyBuffer(staging, stagingAllocation);
        }
    }

    /// <summary>2x2x2 box filter of one frame's level into the next (rounded to nearest).</summary>
    private static void Halve(ReadOnlySpan<byte> src, Span<byte> dst, int w, int h, int d, int texel)
    {
        int nw = w / 2, nh = h / 2, nd = d / 2;
        for (var z = 0; z < nd; z++)
        for (var y = 0; y < nh; y++)
        for (var x = 0; x < nw; x++)
        for (var c = 0; c < texel; c++)
        {
            var sum = 0;
            for (var dz = 0; dz < 2; dz++)
            for (var dy = 0; dy < 2; dy++)
            for (var dx = 0; dx < 2; dx++)
                sum += src[(((z * 2 + dz) * h + y * 2 + dy) * w + x * 2 + dx) * texel + c];
            dst[((z * nh + y) * nw + x) * texel + c] = (byte)((sum + 4) / 8);
        }
    }

    private static void Check(VkResult result, string what)
    {
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create the {what}: {result}");
    }

    public void Dispose() => Volume.Dispose();
}
