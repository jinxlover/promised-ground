using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Dirtside.Assets;

/// <summary>
/// A baked smoke/fire simulation: <see cref="FrameCount"/> frames of DimX*DimY*DimZ voxels, each voxel two bytes
/// (density, temperature), X fastest, then Y (up), then Z. Byte b maps to b/255*DensityMax (or TemperatureMax);
/// see tools/blender/export_wlvol.py for what the scales mean. The box's world size is Dim*VoxelMetres.
/// </summary>
public sealed record VolumeSequence(
    int DimX, int DimY, int DimZ, int FrameCount, float Fps, float VoxelMetres,
    float DensityMax, float TemperatureMax, ReadOnlyMemory<byte> Data, int Halvings = 0)
{
    public int VoxelCount => DimX * DimY * DimZ;
    public int FrameBytes => VoxelCount * 2;

    /// <summary>The same with half as many voxels each way, each the mean of eight. The same one if it can't be halved and keep its mips (sides must stay multiples of 8).</summary>
    public VolumeSequence Halved()
    {
        if (DimX % 16 != 0 || DimY % 16 != 0 || DimZ % 16 != 0) return this; int w = DimX / 2, h = DimY / 2, d = DimZ / 2, bytes = w * h * d * 2; var to = new byte[(long)bytes * FrameCount];
        Parallel.For(0, FrameCount, f =>
        {
            var s = Frame(f); var o = to.AsSpan(f * bytes, bytes); var row = DimX * 2; var layer = row * DimY; var n = 0;
            for (var z = 0; z < d; z++) for (var y = 0; y < h; y++) { var i = z * 2 * layer + y * 2 * row; for (var x = 0; x < w; x++, i += 4) for (var c = 0; c < 2; c++) { var k = i + c; o[n++] = (byte)((s[k] + s[k + 2] + s[k + row] + s[k + row + 2] + s[k + layer] + s[k + layer + 2] + s[k + layer + row] + s[k + layer + row + 2] + 4) >> 3); } }
        });
        return this with { DimX = w, DimY = h, DimZ = d, VoxelMetres = VoxelMetres * 2, Data = to, Halvings = Halvings + 1 };
    }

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
        try
        {
            using Stream stream = new FileInfo(path).Length <= AssetFiles.MostVolume ? new MemoryStream(AssetFiles.Read(path), writable: false) : new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read); // v0.3.11 (load): a packed one comes ready read
            var header = new byte[HeaderBytes];
            var got = stream.ReadAtLeast(header, HeaderBytes, throwOnEndOfStream: false);
            if (got < HeaderBytes)
                throw new AssetException(path, $"too short for a .wlvol header ({got} bytes)");
            var packed = Encoding.ASCII.GetString(header, 0, 4) == PackedMagic;
            if (packed)
                Encoding.ASCII.GetBytes("WLVL").CopyTo(header, 0);
            var (dx, dy, dz, frames, fps, voxel, densityMax, temperatureMax, expected) = ParseHeader(path, header);
            if (packed)
            {
                var small = new byte[stream.Length - HeaderBytes];
                stream.ReadExactly(small);
                var all = new byte[expected];
                if (!BrotliDecoder.TryDecompress(small, all, out var wrote) || wrote != expected)
                    throw new AssetException(path, "the packed voxel data is damaged");
                return new VolumeSequence(dx, dy, dz, frames, fps, voxel, densityMax, temperatureMax, all);
            }
            // The header is checked before the voxel data is read, so a damaged header cannot ask for gigabytes.
            var actual = stream.Length - HeaderBytes;
            if (actual != expected)
                throw new AssetException(path,
                    $"voxel data is {actual} bytes, expected {expected} ({(actual < expected ? "truncated" : "extra bytes")})");
            var data = new byte[expected];
            AssetFiles.Turn(expected, () => stream.ReadExactly(data)); // v0.3.11 (load)
            return new VolumeSequence(dx, dy, dz, frames, fps, voxel, densityMax, temperatureMax, data);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new AssetException(path, $"cannot read volume file ({e.Message})", e);
        }
    }

    /// <summary>The public download's volumes: the same header with this in place of "WLVL", then the voxels packed with Brotli (nothing is lost; about 3% of the size, and faster than reading them all).</summary>
    public const string PackedMagic = "WLVB";

    /// <summary>Packs a .wlvol, and reads it back to be sure.</summary>
    public static void Pack(string from, string to)
    {
        var raw = File.ReadAllBytes(from); var was = Load(from); var room = new byte[BrotliEncoder.GetMaxCompressedLength(raw.Length - HeaderBytes)];
        if (!BrotliEncoder.TryCompress(raw.AsSpan(HeaderBytes), room, out var n, 9, 24)) throw new IOException($"{from} could not be packed"); Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(to))!);
        using (var s = new FileStream(to, FileMode.Create, FileAccess.Write)) { s.Write(Encoding.ASCII.GetBytes(PackedMagic)); s.Write(raw.AsSpan(4, HeaderBytes - 4)); s.Write(room.AsSpan(0, n)); }
        if (!Load(to).Data.Span.SequenceEqual(was.Data.Span)) throw new IOException($"{to} didn't come back as it was");
    }

    /// <summary>Writes <paramref name="seq"/> in the format <see cref="Load"/> reads (via a temporary file, so a cut-off
    /// write never leaves a damaged file under the real name).</summary>
    public static void Save(string path, VolumeSequence seq)
    {
        var header = new byte[HeaderBytes];
        var h = header.AsSpan();
        Encoding.ASCII.GetBytes("WLVL").CopyTo(h);
        BinaryPrimitives.WriteUInt32LittleEndian(h[4..], Version);
        BinaryPrimitives.WriteUInt32LittleEndian(h[8..], (uint)seq.DimX);
        BinaryPrimitives.WriteUInt32LittleEndian(h[12..], (uint)seq.DimY);
        BinaryPrimitives.WriteUInt32LittleEndian(h[16..], (uint)seq.DimZ);
        BinaryPrimitives.WriteUInt32LittleEndian(h[20..], (uint)seq.FrameCount);
        BinaryPrimitives.WriteSingleLittleEndian(h[24..], seq.Fps);
        BinaryPrimitives.WriteSingleLittleEndian(h[28..], seq.VoxelMetres);
        BinaryPrimitives.WriteSingleLittleEndian(h[32..], seq.DensityMax);
        BinaryPrimitives.WriteSingleLittleEndian(h[36..], seq.TemperatureMax);
        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write))
        {
            stream.Write(header);
            stream.Write(seq.Data.Span);
        }
        File.Move(temp, path, overwrite: true);
    }

    static (int, int, int, int, float, float, float, float, long) ParseHeader(string path, byte[] bytes)
    {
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

        return ((int)dx, (int)dy, (int)dz, (int)frames, fps, voxel, densityMax, temperatureMax, expected);
    }

    static bool Positive(float f) => float.IsFinite(f) && f > 0f;
}
