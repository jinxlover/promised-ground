namespace Dirtside.Render;

/// <summary>
/// v0.3.11 (card): where a smoke file holds nothing, so the march (shaders/volume.comp) walks past it in one go. Every block of <see cref="Side"/> voxels a side of every
/// frame has one uint: the most density any read inside it can give, a byte for each pair of sizes (mips) a read may mix:
/// bits 0-7 voxels and halves, 8-15 halves and quarters, 16-23 quarters and eighths, 24-31 voxels alone.
/// It is never less than what a read gives (a filtered read is never above the largest of the texels it touches, and all of them are counted, those just outside the block too),
/// so a block called clear is clear. Before, the march felt its way through clear air next to smoke 11 cm at a time with two reads a step: most of what it did.
/// </summary>
public static class VolumeBlocks
{
    public const int Side = 4;
    /// <summary>uints before the blocks in the buffer: what the noise reaches (four floats), then four for each asset slot (where its blocks start, blocks along X, Y and Z).</summary>
    public const int Head = 4 + 4 * VolumePass.MaxAssets;

    /// <summary>Blocks of one frame.</summary>
    public static int Count(int dimX, int dimY, int dimZ) => dimX / Side * (dimY / Side) * (dimZ / Side);

    /// <summary>Fills <paramref name="to"/> (X fastest, then Y, then Z) from one frame's levels (each half the last; density is byte 0 of every <paramref name="texel"/> bytes).</summary>
    public static void Fill(byte[][] levels, int texel, int dimX, int dimY, int dimZ, Span<uint> to)
    {
        int bx = dimX / Side, by = dimY / Side, bz = dimZ / Side;
        var most = new byte[4][];
        for (var l = 0; l < 4; l++) most[l] = Most(levels[l], texel, dimX >> l, dimY >> l, dimZ >> l, l, bx, by, bz);
        for (var i = 0; i < bx * by * bz; i++)
        {
            uint a = most[0][i], b = most[1][i], c = most[2][i], d = most[3][i];
            to[i] = Math.Max(a, b) | Math.Max(b, c) << 8 | Math.Max(c, d) << 16 | a << 24;
        }
    }

    /// <summary>The largest density among the texels of one level that a read anywhere in each block can touch: one direction after the other.</summary>
    private static byte[] Most(byte[] level, int texel, int w, int h, int d, int l, int bx, int by, int bz)
    {
        var alongX = new byte[bx * h * d];
        for (int z = 0, o = 0; z < d; z++)
        for (var y = 0; y < h; y++)
        {
            var row = level.AsSpan((z * h + y) * w * texel, w * texel);
            for (var x = 0; x < bx; x++)
            {
                var (from, to) = Touched(x, l, w); byte m = 0;
                for (var i = from; i <= to; i++) m = Math.Max(m, row[i * texel]);
                alongX[o++] = m;
            }
        }
        var alongY = new byte[bx * by * d];
        for (var z = 0; z < d; z++)
        for (var y = 0; y < by; y++)
        {
            var (from, to) = Touched(y, l, h); var row = alongY.AsSpan((z * by + y) * bx, bx);
            for (var i = from; i <= to; i++) Larger(row, alongX.AsSpan((z * h + i) * bx, bx));
        }
        var all = new byte[bx * by * bz]; var sheet = bx * by;
        for (var z = 0; z < bz; z++)
        {
            var (from, to) = Touched(z, l, d); var row = all.AsSpan(z * sheet, sheet);
            for (var i = from; i <= to; i++) Larger(row, alongY.AsSpan(i * sheet, sheet));
        }
        return all;
    }

    /// <summary>The texels of level <paramref name="l"/> a smooth read in block <paramref name="block"/> can touch along one direction, kept inside the frame.</summary>
    private static (int From, int To) Touched(int block, int l, int count)
    {
        float from = block * Side / (float)(1 << l), to = (block + 1) * Side / (float)(1 << l);
        return (Math.Max(0, (int)MathF.Floor(from - 0.5f)), Math.Min(count - 1, (int)MathF.Floor(to - 0.5f) + 1));
    }

    private static void Larger(Span<byte> into, ReadOnlySpan<byte> from)
    {
        var i = 0;
        for (; i <= into.Length - System.Numerics.Vector<byte>.Count; i += System.Numerics.Vector<byte>.Count)
            System.Numerics.Vector.Max(new System.Numerics.Vector<byte>(into[i..]), new System.Numerics.Vector<byte>(from[i..])).CopyTo(into[i..]);
        for (; i < into.Length; i++) into[i] = Math.Max(into[i], from[i]);
    }
}
