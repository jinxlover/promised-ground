using System.Buffers.Binary;
using System.Text;

namespace WinterLine.Assets;

/// <summary>
/// A baked smoke/fire simulation: <see cref="FrameCount"/> frames of DimX*DimY*DimZ voxels, each voxel two bytes
/// (density, temperature), X fastest, then Y (up), then Z. Byte b maps to b/255*DensityMax (or TemperatureMax);
/// see tools/blender/export_wlvol.py for what the scales mean. The box's world size is Dim*VoxelMetres.
/// </summary>
public sealed record VolumeSequence(
    int DimX, int DimY, int DimZ, int FrameCount, float Fps, float VoxelMetres,
    float DensityMax, float TemperatureMax, ReadOnlyMemory<byte> Data)
{
    public int VoxelCount => DimX * DimY * DimZ;
    public int FrameBytes => VoxelCount * 2;

    /// <summary>One frame's voxel pairs (density, temperature).</summary>
    public ReadOnlySpan<byte> Frame(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, FrameCount);
        return Data.Span.Slice(index * FrameBytes, FrameBytes);
    }
}

/// <summary>Reads .wlvol files (little-endian; layout in <see cref="Load"/>).</summary>
public static class VolumeFile
{
    public const uint Version = 1;
    public const int HeaderBytes = 40;
    /// <summary>Largest dimension and total payload accepted, so a damaged header cannot ask for gigabytes.</summary>
    public const int MaxDim = 512;
    public const long MaxDataBytes = 1L << 30;

    /// <summary>
    /// "WLVL", u32 version (1), u32 dimX, dimY, dimZ, u32 frameCount, f32 fps, f32 voxelMetres, f32 densityMax,
    /// f32 temperatureMax, then frameCount * dimX*dimY*dimZ byte pairs. Throws <see cref="AssetException"/> naming the
    /// file for anything missing, damaged or out of range.
    /// </summary>
    public static VolumeSequence Load(string path)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new AssetException(path, $"cannot read volume file ({e.Message})", e);
        }

        if (bytes.Length < HeaderBytes)
            throw new AssetException(path, $"too short for a .wlvol header ({bytes.Length} bytes)");
        if (Encoding.ASCII.GetString(bytes, 0, 4) != "WLVL")
            throw new AssetException(path, "not a .wlvol file (magic is not WLVL)");

        var h = bytes.AsSpan();
        var version = BinaryPrimitives.ReadUInt32LittleEndian(h[4..]);
        if (version != Version)
            throw new AssetException(path, $"unsupported .wlvol version {version} (expected {Version})");

        var dx = BinaryPrimitives.ReadUInt32LittleEndian(h[8..]);
        var dy = BinaryPrimitives.ReadUInt32LittleEndian(h[12..]);
        var dz = BinaryPrimitives.ReadUInt32LittleEndian(h[16..]);
        var frames = BinaryPrimitives.ReadUInt32LittleEndian(h[20..]);
        var fps = BinaryPrimitives.ReadSingleLittleEndian(h[24..]);
        var voxel = BinaryPrimitives.ReadSingleLittleEndian(h[28..]);
        var densityMax = BinaryPrimitives.ReadSingleLittleEndian(h[32..]);
        var temperatureMax = BinaryPrimitives.ReadSingleLittleEndian(h[36..]);

        if (dx == 0 || dy == 0 || dz == 0 || frames == 0)
            throw new AssetException(path, $"empty volume ({dx}x{dy}x{dz}, {frames} frames)");
        if (dx > MaxDim || dy > MaxDim || dz > MaxDim)
            throw new AssetException(path, $"volume {dx}x{dy}x{dz} is larger than {MaxDim} per side");
        long expected = (long)dx * dy * dz * 2 * frames;
        if (expected > MaxDataBytes)
            throw new AssetException(path, $"volume data of {expected} bytes is over the {MaxDataBytes} byte limit");
        if (!(Positive(fps) && Positive(voxel) && Positive(densityMax) && Positive(temperatureMax)))
            throw new AssetException(path,
                $"bad scales (fps {fps}, voxel {voxel} m, density max {densityMax}, temperature max {temperatureMax})");

        long actual = bytes.Length - HeaderBytes;
        if (actual != expected)
            throw new AssetException(path, $"voxel data is {actual} bytes, expected {expected} ({(actual < expected ? "truncated" : "extra bytes")})");

        return new VolumeSequence((int)dx, (int)dy, (int)dz, (int)frames, fps, voxel, densityMax, temperatureMax,
            bytes.AsMemory(HeaderBytes));
    }

    static bool Positive(float f) => float.IsFinite(f) && f > 0f;
}
