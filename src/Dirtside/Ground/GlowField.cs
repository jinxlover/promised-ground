using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Ground;

/// <summary>
/// Where the planet's cracks glow (item 32, look-wire W4): a few remote volcanic districts on dead ground, from the land's seed, in squares of the whole map. Never within
/// look "ground" startClear of a start (our landing, and the circle orbit saw the Hive in), never inside our influence, never on living ground. The land map carries it to
/// the ground shader in its alpha (<see cref="LandMap.Keep"/>); the shader draws thin, sparse, dull deep-red lines inside it. Tunnel cracks and heaves never glow: only
/// these districts do. The picture only.
/// </summary>
public static class GlowField
{
    /// <summary>Squares along a side of the map.</summary>
    public const int Side = 256;
    /// <summary>Most volcanic districts on a planet.</summary>
    public const int MostDistricts = 8;

    /// <summary>A place to keep clear: x, z and a radius beyond which the clearance starts (0 for a point; the Hive's guessed circle has its radius).</summary>
    public readonly record struct Start(float X, float Z, float R);

    /// <summary>Picks the districts: centre and radius each, the same for the same land and starts. How many were written.</summary>
    public static int Districts(ILand land, double half, in GroundNumbers g, ReadOnlySpan<Start> starts, Span<Vector3> into)
    {
        var n = 0; var r = g.DistrictRadius; var seed = (uint)(land.Seed ^ land.Seed >> 32) ^ 0xC4A5u;
        for (var k = 0u; k < 96 && n < Math.Min(g.Districts, into.Length); k++)
        {
            float x = (float)((Living.Hash(seed + k * 2654435761u) * 2 - 1) * half * 0.88), z = (float)((Living.Hash(seed + k * 2654435761u + 7u) * 2 - 1) * half * 0.88);
            var ok = true; foreach (var s in starts) if (Far(x, z, s) < g.DistrictFar + r) { ok = false; break; }
            for (var i = 0; i < n && ok; i++) if (Vector2.Distance(new Vector2(x, z), new Vector2(into[i].X, into[i].Y)) < 2.2f * r) ok = false;
            if (!ok) continue; var h = land.Sample(x, z, out var kind); if (kind.Water > 0.4f || Living.At(x, z, h, kind, g.Alive) > 0.35f) continue;
            into[n++] = new Vector3(x, z, r * (0.75f + 0.5f * Living.Hash(seed + k * 31u + 3u)));
        }
        return n;
    }

    /// <summary>Fills <paramref name="cells"/> (<see cref="Side"/> squared, row j at z = (j + 0.5) squares from the map's low edge, as the land map's rows) with how strongly each square glows, 0..255.
    /// <paramref name="edgeDepth"/>: metres from a point to our influence's edge, above 0 inside (null: none yet). How many squares glow.</summary>
    public static int Make(ILand land, double half, in GroundNumbers g, ReadOnlySpan<Vector3> districts, ReadOnlySpan<Start> starts, Func<float, float, float>? edgeDepth, byte[] cells)
    {
        Array.Clear(cells); var cell = (float)(2 * half / Side); var margin = cell * 0.75f + cell / 8 * 1.5f; var lit = 0; // half a square's diagonal, and the land map's own pixel blur
        foreach (var d in districts)
        {
            int i0 = Math.Max(0, (int)((d.X - d.Z + half) / cell) - 1), i1 = Math.Min(Side - 1, (int)((d.X + d.Z + half) / cell) + 1);
            int j0 = Math.Max(0, (int)((d.Y - d.Z + half) / cell) - 1), j1 = Math.Min(Side - 1, (int)((d.Y + d.Z + half) / cell) + 1);
            for (var j = j0; j <= j1; j++) for (var i = i0; i <= i1; i++)
            {
                float x = (float)((i + 0.5) * cell - half), z = (float)((j + 0.5) * cell - half); var q = Vector2.Distance(new Vector2(x, z), new Vector2(d.X, d.Y)) / d.Z; if (q >= 1) continue;
                var v = (1 - q * q) * Smooth(0.35f, 0.6f, Living.Noise(x, z, 160, 0x77u) * 0.7f + Living.Noise(x, z, 47, 0x78u) * 0.3f + 0.12f * (1 - q));
                if (v <= 0.02f) continue;
                var clear = false; foreach (var s in starts) if (Far(x, z, s) < g.StartClear + margin) { clear = true; break; } if (clear) continue;
                if (edgeDepth is not null && edgeDepth(x, z) > -margin) continue;
                var h = land.Sample(x, z, out var kind); v *= 1 - Living.At(x, z, h, kind, g.Alive); if (kind.Water > 0.45f) v = 0;
                var b = (byte)Math.Clamp(v * 255 + 0.5f, 0, 255); if (b == 0 || b <= cells[j * Side + i]) continue; if (cells[j * Side + i] == 0) lit++; cells[j * Side + i] = b;
            }
        }
        return lit;
    }

    private static float Far(float x, float z, in Start s) => MathF.Max(0, Vector2.Distance(new Vector2(x, z), new Vector2(s.X, s.Z)) - s.R);
    private static float Smooth(float a, float b, float v) { var t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
}
