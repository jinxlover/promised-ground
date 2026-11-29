namespace WinterLine.Render;

/// <summary>
/// Tileable 3D detail noise for the volumes, made on the CPU from a fixed seed (the same bytes every run).
/// RGBA8, <see cref="Size"/>^3, X fastest: R = billowy Perlin-Worley (4 cells per tile), G/B/A = inverted Worley fbm at
/// 8, 16 and 32 cells per tile (cauliflower crinkle at three scales).
/// </summary>
public static class VolumeNoise
{
    public const int Size = 64;

    public static byte[] Generate(int seed = 7)
    {
        var data = new byte[Size * Size * Size * 4];
        var w8 = Cells(8, seed + 1);
        var w16 = Cells(16, seed + 2);
        var w32 = Cells(32, seed + 3);
        var w4 = Cells(4, seed + 4);
        var grads = Gradients(8, seed + 5);
        Parallel.For(0, Size, z =>
        {
            for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size, v = (y + 0.5f) / Size, w = (z + 0.5f) / Size;
                var perlin = 0f;
                var amp = 0.5f;
                for (var o = 0; o < 3; o++, amp *= 0.5f)
                    perlin += amp * Perlin(grads, 8, u * (1 << o), v * (1 << o), w * (1 << o));
                perlin = perlin * 0.5f / 0.875f + 0.5f; // about 0..1
                var worley4 = 1f - Worley(w4, 4, u, v, w);
                var pw = Math.Clamp(Remap(perlin, worley4 - 1f, 1f, 0f, 1f), 0f, 1f);

                var c8 = 1f - Worley(w8, 8, u, v, w);
                var c16 = 1f - Worley(w16, 16, u, v, w);
                var c32 = 1f - Worley(w32, 32, u, v, w);
                var g = c8 * 0.625f + c16 * 0.25f + c32 * 0.125f;
                var b = c16 * 0.625f + c32 * 0.375f;
                var a = c32;

                var i = ((z * Size + y) * Size + x) * 4;
                data[i] = ToByte(pw);
                data[i + 1] = ToByte(g);
                data[i + 2] = ToByte(b);
                data[i + 3] = ToByte(a);
            }
        });
        return data;
    }

    static byte ToByte(float f) => (byte)Math.Clamp((int)MathF.Round(f * 255f), 0, 255);

    static float Remap(float v, float l0, float h0, float l1, float h1) => l1 + (v - l0) * (h1 - l1) / MathF.Max(h0 - l0, 1e-5f);

    // One feature point per cell, jittered, deterministic.
    static float[] Cells(int n, int seed)
    {
        var rng = new Random(seed);
        var p = new float[n * n * n * 3];
        for (var i = 0; i < p.Length; i++)
            p[i] = (float)rng.NextDouble();
        return p;
    }

    // Distance to the nearest feature point, in cell units, wrapped so the tile repeats; about 0..1.
    static float Worley(float[] cells, int n, float u, float v, float w)
    {
        float px = u * n, py = v * n, pz = w * n;
        int cx = (int)MathF.Floor(px), cy = (int)MathF.Floor(py), cz = (int)MathF.Floor(pz);
        var best = float.MaxValue;
        for (var dz = -1; dz <= 1; dz++)
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            int ix = cx + dx, iy = cy + dy, iz = cz + dz;
            int wx = ((ix % n) + n) % n, wy = ((iy % n) + n) % n, wz = ((iz % n) + n) % n;
            var k = ((wz * n + wy) * n + wx) * 3;
            float fx = ix + cells[k] - px, fy = iy + cells[k + 1] - py, fz = iz + cells[k + 2] - pz;
            var d = fx * fx + fy * fy + fz * fz;
            if (d < best)
                best = d;
        }
        return Math.Clamp(MathF.Sqrt(best), 0f, 1f);
    }

    static float[] Gradients(int n, int seed)
    {
        var rng = new Random(seed);
        var g = new float[n * n * n * 3];
        for (var i = 0; i < n * n * n; i++)
        {
            float x, y, z, l;
            do
            {
                x = (float)rng.NextDouble() * 2f - 1f;
                y = (float)rng.NextDouble() * 2f - 1f;
                z = (float)rng.NextDouble() * 2f - 1f;
                l = x * x + y * y + z * z;
            } while (l > 1f || l < 1e-4f);
            l = MathF.Sqrt(l);
            g[i * 3] = x / l;
            g[i * 3 + 1] = y / l;
            g[i * 3 + 2] = z / l;
        }
        return g;
    }

    // Tileable gradient noise; frequency multiples wrap because the lattice index is taken modulo n.
    static float Perlin(float[] g, int n, float u, float v, float w)
    {
        float px = u * n, py = v * n, pz = w * n;
        int x0 = (int)MathF.Floor(px), y0 = (int)MathF.Floor(py), z0 = (int)MathF.Floor(pz);
        float fx = px - x0, fy = py - y0, fz = pz - z0;
        float Dot(int ix, int iy, int iz, float dx, float dy, float dz)
        {
            int wx = ((ix % n) + n) % n, wy = ((iy % n) + n) % n, wz = ((iz % n) + n) % n;
            var k = ((wz * n + wy) * n + wx) * 3;
            return g[k] * dx + g[k + 1] * dy + g[k + 2] * dz;
        }
        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        float ux = Fade(fx), uy = Fade(fy), uz = Fade(fz);
        var x00 = Lerp(Dot(x0, y0, z0, fx, fy, fz), Dot(x0 + 1, y0, z0, fx - 1, fy, fz), ux);
        var x10 = Lerp(Dot(x0, y0 + 1, z0, fx, fy - 1, fz), Dot(x0 + 1, y0 + 1, z0, fx - 1, fy - 1, fz), ux);
        var x01 = Lerp(Dot(x0, y0, z0 + 1, fx, fy, fz - 1), Dot(x0 + 1, y0, z0 + 1, fx - 1, fy, fz - 1), ux);
        var x11 = Lerp(Dot(x0, y0 + 1, z0 + 1, fx, fy - 1, fz - 1), Dot(x0 + 1, y0 + 1, z0 + 1, fx - 1, fy - 1, fz - 1), ux);
        return Lerp(Lerp(x00, x10, uy), Lerp(x01, x11, uy), uz) * 1.6f;
    }
}
