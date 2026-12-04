using System.Numerics;
using System.Runtime.CompilerServices;

namespace Dirtside.Sim;

/// <summary>What grows or lies on a spot of untouched land. Distances are packed so they stay sharp when drawn from coarse samples.</summary>
/// <param name="Road">1 on a road's middle, falling to 0 at <see cref="RoadReach"/> metres from it.</param>
/// <param name="Water">0.5 at the water's edge, above it in the river, 1/<see cref="WaterReach"/> a metre.</param>
/// <param name="Wet">0 dry .. 1 bog: river flats and hollows.</param>
/// <param name="Bare">0 thick grass .. 1 stony bare ground.</param>
public readonly record struct LandKind(float Road, float Water, float Wet, float Bare)
{
    public const float RoadReach = 8f, WaterReach = 32f;
    public uint Pack() => B(Road) | B(Water) << 8 | B(Wet) << 16 | B(Bare) << 24;
    private static uint B(float v) => (uint)(Math.Clamp(v, 0f, 1f) * 255f + 0.5f);
}

public readonly record struct LandTree(double X, double Z, float Scale, float Yaw, byte Kind);

/// <summary>
/// Untouched land: height and kind at any point, always the same for the same seed. Safe to ask from many threads.
/// A map made another way only has to answer these.
/// </summary>
public interface ILand
{
    ulong Seed { get; }
    /// <summary>Half the width of the square map, in metres. The land goes on beyond it, so there is always a horizon.</summary>
    double HalfSize { get; }
    float Height(double x, double z);
    float Sample(double x, double z, out LandKind kind);
    /// <summary>Dead trees standing in the square of <see cref="TreeCell"/> metres with this index (x = cell * size and on).</summary>
    void Trees(int cellX, int cellZ, List<LandTree> into);
    const double TreeCell = 64;
}

/// <summary>
/// A simple planet (until W4 makes real maps): gullied uplands, low rolling hills, a slow river in a flat valley, wet hollows, and
/// tracks running out from a gentle middle where the first battle stands.
/// </summary>
public sealed class Land : ILand
{
    public const float RiverHalf = 13f, Bank = 1.7f, RoadHalf = 2.4f;
    private readonly uint _s; private readonly double _riverShift, _ux, _uz; private readonly float _bend1, _bend2, _draw;
    private readonly Dictionary<(int, int), List<(Vector2 A, Vector2 B)>> _roads = [];
    private const double RoadCell = 128;

    public ulong Seed { get; }
    public double HalfSize { get; }

    public Land(ulong seed, double halfSize = 16000)
    {
        Seed = seed; HalfSize = halfSize; _s = (uint)Dice.Mix(seed + 77);
        // The river keeps about a kilometre from the middle: near enough to be seen, never through the first battle.
        var lie = new Dice(seed + 9).Unit() * Math.Tau; _ux = Math.Cos(lie); _uz = Math.Sin(lie); var at = RiverNoise(0, 0, out _); _riverShift = 950 - at;
        var f = new Dice(seed + 21); _bend1 = f.Range(0, 6.28f); _bend2 = f.Range(0, 6.28f); _draw = f.Range(-55, 55); LayRoads(new Dice(seed + 4));
    }

    private void LayRoads(Dice d)
    {
        var turn = d.Unit() * MathF.Tau;
        for (var r = 0; r < 4; r++)
        {
            var way = turn + r * MathF.Tau / 4 + d.Range(-0.35f, 0.35f); var bend = 0f; var p = new Vector2(MathF.Cos(way), MathF.Sin(way)) * 34f + new Vector2(22, 0);
            for (var i = 0; i < HalfSize / 8 && Math.Max(Math.Abs(p.X), Math.Abs(p.Y)) < HalfSize; i++)
            {
                bend = bend * 0.94f + d.Range(-0.02f, 0.02f); way += bend * 0.5f; var q = p + new Vector2(MathF.Cos(way), MathF.Sin(way)) * 12f; var m = (p + q) / 2;
                for (var z = -1; z <= 1; z++) for (var x = -1; x <= 1; x++)
                {
                    var c = ((int)Math.Floor((m.X + x * 16) / RoadCell), (int)Math.Floor((m.Y + z * 16) / RoadCell));
                    if (!_roads.TryGetValue(c, out var list)) _roads[c] = list = [];
                    if (list.Count == 0 || list[^1] != (p, q)) list.Add((p, q));
                }
                p = q;
            }
        }
    }

    public float RoadDistance(double x, double z)
    {
        if (!_roads.TryGetValue(((int)Math.Floor(x / RoadCell), (int)Math.Floor(z / RoadCell)), out var list)) return 1000f;
        var p = new Vector2((float)x, (float)z); var best = 1e6f;
        foreach (var (a, b) in list) { var ab = b - a; var t = Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0, 1); best = Math.Min(best, Vector2.DistanceSquared(p, a + ab * t)); }
        return MathF.Sqrt(best);
    }

    /// <summary>
    /// Old dry stream beds west of the middle, where the first battle stands: two long winding folds across the way to the line, about 88 and 138 m out,
    /// and three draws that join them and run on towards it. Deep enough that a crowd in one can't be seen from the line. Metres below the rest.
    /// </summary>
    private float Folds(double wx, double wz)
    {
        if (wx < -200 || wx > -24 || Math.Abs(wz) > 340) return 0; var x = (float)wx; var z = (float)wz; static float Bell(float t) => MathF.Exp(-t * t);
        var one = 3.3f * Bell((x + 88 + 11 * MathF.Sin(z / 47 + _bend1) + 4 * MathF.Sin(z / 19 + _bend2)) / 12.5f); var two = 3.6f * Bell((x + 140 + 15 * MathF.Sin(z / 61 + _bend2) + 4 * MathF.Sin(z / 23 + _bend1)) / 15f);
        var along = Smooth(-150, -120, x) * (1 - Smooth(-66, -34, x)); var draws = 0f; for (var k = -1; k <= 1; k++) draws = MathF.Max(draws, 2.5f * along * Bell((z - _draw - k * 92 - 13 * MathF.Sin(x / 31 + _bend1 + k)) / 8));
        return (MathF.Max(MathF.Max(one, two), draws) + 0.25f * MathF.Min(MathF.Min(one, two), draws)) * (1 - Smooth(250, 340, MathF.Abs(z)));
    }

    public float Height(double x, double z) => Sample(x, z, out _, false);
    public float Sample(double x, double z, out LandKind kind) => Sample(x, z, out kind, true);

    /// <summary>Metres across the rivers' general direction, bent by noise: a river runs wherever this is a multiple of <see cref="RiverEvery"/>, so none ends or closes on itself.</summary>
    private double RiverNoise(double x, double z, out double slope)
    {
        var a = Noise(x / 4100, z / 4100, 11); var b = Noise(x / 1300 + 5.3, z / 1300, 12); var c = Noise(x / 390, z / 390 + 9.1, 13);
        var gx = _ux + 1900 * a.Y / 4100 + 430 * b.Y / 1300 + 75 * c.Y / 390; var gz = _uz + 1900 * a.Z / 4100 + 430 * b.Z / 1300 + 75 * c.Z / 390;
        slope = Math.Sqrt(gx * gx + gz * gz); return x * _ux + z * _uz + 1900 * a.X + 430 * b.X + 75 * c.X;
    }
    public const double RiverEvery = 9500;

    private float Sample(double x, double z, out LandKind kind, bool wantKind)
    {
        var level = 34f * Noise(x / 9000, z / 9000, 1).X;                       // the valley floors, so slow that water looks level
        var across = RiverNoise(x, z, out var slope) + _riverShift; var river = (float)(Math.Abs(across - RiverEvery * Math.Round(across / RiverEvery)) / Math.Max(slope, 0.3));
        double rx = 0.848 * x + 0.53 * z, rz = 0.848 * z - 0.53 * x, sx = 0.39 * x - 0.921 * z, sz = 0.39 * z + 0.921 * x;   // turned lattices: no pattern lines up with the map
        var home = Smooth(260, 1100, (float)Math.Sqrt(x * x + z * z));

        // Uplands: each octave is held back where the ones before it are steep, which leaves valleys and spurs instead of lumps.
        var up = Smooth(-0.22f, 0.42f, Noise(x / 6100 + 3.7, z / 6100, 2).X) * (0.1f + 0.9f * home);
        var ridge = 0f;
        if (up > 0.001f)
        {
            double px = x / 2600, pz = z / 2600; float amp = 1, dx = 0, dz = 0;
            for (var i = 0; i < 6; i++)
            {
                var n = Noise(px, pz, 20 + i); dx += n.Y * 0.9f; dz += n.Z * 0.9f; ridge += amp * n.X / (1 + dx * dx + dz * dz); amp *= 0.5f;
                (px, pz) = (1.62 * px + 1.18 * pz, -1.18 * px + 1.62 * pz);
            }
            ridge = Math.Max(0, ridge + 0.34f) * 235f * up;
        }
        var flat = Smooth(40, 560, river); var road = RoadDistance(x, z); var even = 0.15f + 0.85f * Smooth(2.5f, 9f, road);
        var n620 = Noise(x / 640, z / 640, 3).X; var n210 = Noise(rx / 205 + 0.3, rz / 205, 4).X; var n70 = Noise(sx / 71, sz / 71 + 0.7, 5).X;
        var hills = (n620 * 24f + 11f) * (0.2f + 0.8f * home) + n210 * 6.5f * (0.35f + 0.65f * home);
        var h = ridge + hills + 5f + n70 * 1.05f * (0.6f + 0.4f * even);
        h = h > 2 ? h : 2 * MathF.Exp((h - 2) / 2);                              // never below the valley floor
        h *= 0.06f + 0.94f * flat;
        // Small unevenness: tussocks, old furrows, trodden humps.
        var n23 = Noise(rx / 23.7, rz / 23.7, 6).X; var n8 = Noise(sx / 8.3, sz / 8.3, 7).X;
        h += (n23 * 0.26f + n8 * 0.09f + Noise(x / 3.1, z / 3.1, 8).X * 0.025f) * even;
        // The river's bed is its surface: nothing in the rules wades yet.
        var edge = river + n23 * 5f + n8 * 1.4f; var shore = Smooth(RiverHalf - 0.5f, RiverHalf + 5f, edge);
        var fold = Folds(x, z); h = level + (Bank + h) * shore - 0.02f - fold;
        if (road < 6) h -= 0.10f * (1 - Smooth(1.6f, 3.6f, road)) + 0.07f * MathF.Max(0, 1 - MathF.Abs(road - 0.85f) / 0.32f);
        kind = default;
        if (wantKind)
        {
            var hollow = Smooth(0.12f, 0.42f, -n70 - 0.5f * n210 - 0.25f * n23) * (1 - Smooth(0.0f, 0.5f, up) * 0.6f);
            var wet = Math.Max(hollow * 0.85f, (1 - Smooth(RiverHalf + 4, 130, edge)) * (0.55f + 0.5f * n23));
            wet = Math.Max(wet, 0.55f * Smooth(1.6f, 3.4f, fold + 0.6f * n23)); var thin = Noise(rx / 47 + 2.2, rz / 47, 9).X; var bare = Smooth(0.28f, 0.55f, thin + 0.35f * n8 + 0.35f * up * Smooth(40, 140, ridge));
            kind = new LandKind(1 - road / LandKind.RoadReach, 0.5f + (RiverHalf - edge) / LandKind.WaterReach, wet, bare);
        }
        return h;
    }

    public void Trees(int cellX, int cellZ, List<LandTree> into)
    {
        double cx = (cellX + 0.5) * ILand.TreeCell, cz = (cellZ + 0.5) * ILand.TreeCell;
        var wood = Smooth(0.16f, 0.5f, Noise(cx / 760, cz / 760, 31).X + 0.35f * Noise(cx / 170, cz / 170, 32).X);
        var d = new Dice(Seed ^ ((ulong)(uint)cellX << 32 | (uint)cellZ)); var n = (int)(wood * 26) + (d.Chance(0.3f) ? 1 : 0);
        for (var i = 0; i < n; i++)
        {
            double x = (cellX + d.Unit()) * ILand.TreeCell, z = (cellZ + d.Unit()) * ILand.TreeCell;
            var s = d.Range(0.7f, 1.25f); var yaw = d.Unit() * MathF.Tau; var kind = (byte)d.Below(8);
            if (x * x + z * z < 120 * 120 && !d.Chance(0.25f)) continue;          // the first battle keeps its view
            Sample(x, z, out var k); if (k.Water > 0.45f || k.Road > 0.3f) continue;
            into.Add(new LandTree(x, z, s, yaw, kind));
        }
    }

    internal static float Smooth(float a, float b, float v) { var t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>Gradient noise, about -0.7..0.7, with its slope (Y along x, Z along z).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private Vector3 Noise(double x, double z, int layer)
    {
        var fx = Math.Floor(x); var fz = Math.Floor(z); int ix = (int)fx, iz = (int)fz; float tx = (float)(x - fx), tz = (float)(z - fz); var s = _s + (uint)layer * 0x9E3779B9u;
        var a = Grad(ix, iz, s); var b = Grad(ix + 1, iz, s); var c = Grad(ix, iz + 1, s); var d = Grad(ix + 1, iz + 1, s);
        var va = a.X * tx + a.Y * tz; var vb = b.X * (tx - 1) + b.Y * tz; var vc = c.X * tx + c.Y * (tz - 1); var vd = d.X * (tx - 1) + d.Y * (tz - 1);
        var ux = tx * tx * tx * (tx * (tx * 6 - 15) + 10); var uz = tz * tz * tz * (tz * (tz * 6 - 15) + 10);
        var dux = 30 * tx * tx * (tx * (tx - 2) + 1); var duz = 30 * tz * tz * (tz * (tz - 2) + 1); var k = va - vb - vc + vd;
        var gx = a.X + ux * (b.X - a.X) + uz * (c.X - a.X) + ux * uz * (a.X - b.X - c.X + d.X) + dux * (uz * k + vb - va);
        var gz = a.Y + ux * (b.Y - a.Y) + uz * (c.Y - a.Y) + ux * uz * (a.Y - b.Y - c.Y + d.Y) + duz * (ux * k + vc - va);
        return new Vector3(va + ux * (vb - va) + uz * (vc - va) + ux * uz * k, gx, gz);
    }

    private static readonly Vector2[] Dirs = Enumerable.Range(0, 64).Select(i => new Vector2((float)Math.Cos(i * Math.Tau / 64), (float)Math.Sin(i * Math.Tau / 64))).ToArray();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector2 Grad(int x, int z, uint s)
    {
        var h = ((uint)x * 0x8DA6B343u) ^ ((uint)z * 0xD8163841u) ^ s; h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
        return Dirs[h & 63];
    }
}
