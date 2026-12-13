using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Dirtside.Assets;

/// <summary>
/// v0.3.11 (load): reads the kind of PNG all our pictures are (8 bits a channel, not interlaced, no palette), about twice as fast as stb. The pixels are the very same: compared on all 930 pictures
/// of v0.3.10. Anything else, and anything damaged, is null, and stb reads it and says what is wrong (<see cref="TextureLoad.Decode"/>).
/// </summary>
public static unsafe class PngFast
{
    private const int MostSide = 16384;

    public static DecodedImage? Read(byte[] file)
    {
        var s = file.AsSpan(); if (s.Length < 57 || BinaryPrimitives.ReadUInt64BigEndian(s) != 0x89504E470D0A1A0A || BinaryPrimitives.ReadUInt32BigEndian(s[12..]) != 0x49484452) return null;
        int w = BinaryPrimitives.ReadInt32BigEndian(s[16..]), h = BinaryPrimitives.ReadInt32BigEndian(s[20..]); if (s[24] != 8 || s[26] != 0 || s[27] != 0 || s[28] != 0 || w is <= 0 or > MostSide || h is <= 0 or > MostSide) return null;
        var channels = s[25] switch { 0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => 0 }; if (channels == 0) return null;
        var row = w * channels; var all = (long)(row + 1) * h; if (all > int.MaxValue / 2) return null;
        var packed = ArrayPool<byte>.Shared.Rent(file.Length); var raw = ArrayPool<byte>.Shared.Rent((int)all);
        try
        {
            int at = 33, size = 0; var ended = false;
            while (!ended && at + 12 <= s.Length)
            {
                var n = BinaryPrimitives.ReadInt32BigEndian(s[at..]); var type = BinaryPrimitives.ReadUInt32BigEndian(s[(at + 4)..]); if (n < 0 || at + 12L + n > s.Length) return null;
                if (type == 0x49444154) { s.Slice(at + 8, n).CopyTo(packed.AsSpan(size)); size += n; } // IDAT
                else if (type == 0x74524E53) return null; // tRNS: a colour that is clear
                else ended = type == 0x49454E44; // IEND
                at += 12 + n;
            }
            using (var z = new ZLibStream(new MemoryStream(packed, 0, size, false), CompressionMode.Decompress)) if (z.ReadAtLeast(raw.AsSpan(0, (int)all), (int)all, throwOnEndOfStream: false) != all) return null;
            var to = PixelRoom.Take(checked(w * h * 4));
            fixed (byte* r = raw, t = to, none = new byte[row + 16])
                for (var y = 0; y < h; y++)
                {
                    var line = r + (long)y * (row + 1) + 1; if (!Undo(line[-1], line, y == 0 ? none : line - (row + 1), row, channels)) return null;
                    Spread(line, t + (long)y * w * 4, w, channels);
                }
            return new DecodedImage(w, h, to);
        }
        catch (InvalidDataException) { return null; }
        finally { ArrayPool<byte>.Shared.Return(packed); ArrayPool<byte>.Shared.Return(raw); }
    }

    /// <summary>A line of a PNG is kept as what it differs by from its neighbours: left (1), above (2), their mean (3), or the likeliest of three (4).</summary>
    private static bool Undo(byte how, byte* c, byte* up, int n, int px)
    {
        switch (how)
        {
            case 0: return true;
            case 1: for (var i = px; i < n; i++) c[i] += c[i - px]; return true;
            case 2:
            {
                var i = 0; for (; i + Vector<byte>.Count <= n; i += Vector<byte>.Count) Unsafe.WriteUnaligned(c + i, Unsafe.ReadUnaligned<Vector<byte>>(c + i) + Unsafe.ReadUnaligned<Vector<byte>>(up + i));
                for (; i < n; i++) c[i] += up[i]; return true;
            }
            case 3:
                if (Sse2.IsSupported && px >= 3) { Mean(c, up, n, px); return true; }
                for (var i = 0; i < n; i++) c[i] += (byte)(((i < px ? 0 : c[i - px]) + up[i]) >> 1); return true;
            case 4:
                if (Sse41.IsSupported && px >= 3) { Likeliest(c, up, n, px); return true; }
                for (var i = 0; i < n; i++)
                {
                    int a = i < px ? 0 : c[i - px], b = up[i], d = i < px ? 0 : up[i - px], pa = Math.Abs(b - d), pb = Math.Abs(a - d), pc = Math.Abs(a + b - 2 * d);
                    c[i] += (byte)(pa <= pb && pa <= pc ? a : pb <= pc ? b : d);
                }
                return true;
            default: return false;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)] private static uint Get(byte* p, int px) => px == 4 ? Unsafe.ReadUnaligned<uint>(p) : (uint)(Unsafe.ReadUnaligned<ushort>(p) | p[2] << 16);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Put(byte* p, uint v, int px) { if (px == 4) { Unsafe.WriteUnaligned(p, v); return; } Unsafe.WriteUnaligned(p, (ushort)v); p[2] = (byte)(v >> 16); }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Mean(byte* c, byte* up, int n, int px)
    {
        var a = Vector128<byte>.Zero; var one = Vector128.Create((byte)1);
        for (var i = 0; i < n; i += px)
        {
            var b = Vector128.CreateScalar(Get(up + i, px)).AsByte(); var x = Vector128.CreateScalar(Get(c + i, px)).AsByte();
            a = Sse2.Add(x, Sse2.Subtract(Sse2.Average(a, b), Sse2.And(Sse2.Xor(a, b), one))); Put(c + i, a.AsUInt32().ToScalar(), px); // Average rounds up; PNG rounds down
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Likeliest(byte* p, byte* up, int n, int px)
    {
        var a = Vector128<short>.Zero; var c = Vector128<short>.Zero;
        for (var i = 0; i < n; i += px)
        {
            var b = Sse41.ConvertToVector128Int16(Vector128.CreateScalar(Get(up + i, px)).AsByte()); var x = Vector128.CreateScalar(Get(p + i, px)).AsByte();
            var pa = Sse2.Subtract(b, c); var pb = Sse2.Subtract(a, c); var pc = Ssse3.Abs(Sse2.Add(pa, pb)).AsInt16(); pa = Ssse3.Abs(pa).AsInt16(); pb = Ssse3.Abs(pb).AsInt16(); var least = Sse2.Min(pc, Sse2.Min(pa, pb));
            var near = Sse41.BlendVariable(Sse41.BlendVariable(c.AsByte(), b.AsByte(), Sse2.CompareEqual(least, pb).AsByte()), a.AsByte(), Sse2.CompareEqual(least, pa).AsByte()).AsInt16();
            var sum = Sse2.Add(x, Sse2.PackUnsignedSaturate(near, near)); Put(p + i, sum.AsUInt32().ToScalar(), px); c = b; a = Sse41.ConvertToVector128Int16(sum);
        }
    }

    /// <summary>One line to RGBA: grey three times over, alpha full where there is none (as stb gives it).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Spread(byte* f, byte* t, int w, int channels)
    {
        var x = 0;
        switch (channels)
        {
            case 4: Buffer.MemoryCopy(f, t, w * 4L, w * 4L); return;
            case 3:
                if (Ssse3.IsSupported)
                {
                    var pick = Vector128.Create((byte)0, 1, 2, 255, 3, 4, 5, 255, 6, 7, 8, 255, 9, 10, 11, 255); var full = Vector128.Create(0xFF000000u).AsByte();
                    for (; x + 6 <= w; x += 4) Sse2.Store(t + x * 4, Sse2.Or(Ssse3.Shuffle(Sse2.LoadVector128(f + x * 3), pick), full));
                }
                for (; x < w; x++) { t[x * 4] = f[x * 3]; t[x * 4 + 1] = f[x * 3 + 1]; t[x * 4 + 2] = f[x * 3 + 2]; t[x * 4 + 3] = 255; }
                return;
            case 2: for (; x < w; x++) { t[x * 4] = t[x * 4 + 1] = t[x * 4 + 2] = f[x * 2]; t[x * 4 + 3] = f[x * 2 + 1]; } return;
            default: for (; x < w; x++) { t[x * 4] = t[x * 4 + 1] = t[x * 4 + 2] = f[x]; t[x * 4 + 3] = 255; } return;
        }
    }
}

/// <summary>v0.3.11 (load): the room pictures are unpacked into, used again for the next ones (a battle unpacks some 3 GB, 16 MB at a time, and Windows hands out and clears every page of new memory).</summary>
public static class PixelRoom
{
    private const int Big = 1 << 20, Most = 48;
    private static readonly Dictionary<int, Stack<byte[]>> Free = []; private static int _held;

    /// <summary>Room for this many bytes, whatever was in it.</summary>
    public static byte[] Take(int bytes)
    {
        if (bytes >= Big) lock (Free) if (Free.TryGetValue(bytes, out var s) && s.TryPop(out var b)) { _held--; return b; }
        return GC.AllocateUninitializedArray<byte>(bytes);
    }

    /// <summary>Nobody uses it any more.</summary>
    public static void Give(byte[] room)
    {
        if (room.Length < Big) return;
        lock (Free) { if (_held >= Most) return; if (!Free.TryGetValue(room.Length, out var s)) Free[room.Length] = s = []; s.Push(room); _held++; }
    }

    public static void Clear() { lock (Free) { Free.Clear(); _held = 0; } }
}
