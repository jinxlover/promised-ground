using System.Numerics;

namespace Dirtside.Sim;

/// <summary>What a place is to somebody who has to cross it or hold it.</summary>
public enum GroundKind : byte
{
    Open,
    /// <summary>Trees stand close: slow, and nobody sees far.</summary>
    Wood,
    /// <summary>The flank of a hill or a range: very slow.</summary>
    Steep,
    /// <summary>Nobody walks here.</summary>
    Water,
    /// <summary>A stony shallow across a river.</summary>
    Ford,
    /// <summary>The low place in a mountain range.</summary>
    Pass,
}

/// <summary>A mountain range: its crest as a line with a height at every point. It is lowest at its passes.</summary>
public sealed record Ridge(Vector2[] Points, float[] Height, float Half);

/// <summary>Still water.</summary>
public sealed record Lake(float X, float Z, float Radius, float Level);

/// <summary>
/// A planet's untouched ground: plains, rolling hills and gullied uplands, rivers in flat valleys with fords, lakes, mountain ranges with passes, woods, and bare stony ground over ore.
/// Every point is worked out when asked for, from the number and a short list of large things (ranges, lakes, fords, fields); nothing is stored by place. Safe to ask from many threads.
/// </summary>
public sealed class PlanetLand : ILand
{
    private const float Bank = 1.7f; private const double Square = 512; private const int Around = 1024; private const float RidgeReach = 1450;
    private readonly uint _s; private readonly Battle.BattleData.LandData _d; private readonly double _ux, _uz, _every, _shift; private readonly int _side; private readonly List<int>?[] _ridgeAt, _lakeAt, _fordAt, _oreAt;
    private readonly List<(Vector2 A, Vector2 B, float Ha, float Hb, float Half)> _crest = []; private readonly List<Vector3> _ore = [];
    public readonly List<Ridge> Ridges = []; public readonly List<Lake> Lakes = []; public readonly List<Vector2> Fords = [], Passes = [];

    public ulong Seed { get; }
    public double HalfSize { get; }
    /// <summary>Where the two sides stand: level, open ground.</summary>
    public Vector2 Ship { get; } public Vector2 Hive { get; }

    internal PlanetLand(ulong seed, double half, Vector2 ship, Vector2 hive, double riverEvery, double riverLie, double riverShift, Battle.BattleData.LandData d)
    {
        Seed = seed; HalfSize = half; Ship = ship; Hive = hive; _d = d; _s = (uint)Dice.Mix(seed + 77); _ux = Math.Cos(riverLie); _uz = Math.Sin(riverLie); _every = riverEvery; _shift = riverShift; _side = (int)Math.Ceiling(2 * (half + Around) / Square); var n = _side * _side; _ridgeAt = new List<int>?[n]; _lakeAt = new List<int>?[n]; _fordAt = new List<int>?[n]; _oreAt = new List<int>?[n];
    }

    // ---- The large things, put in while the planet is being made.

    private int At(double x, double z) { int i = (int)Math.Floor((x + HalfSize + Around) / Square), j = (int)Math.Floor((z + HalfSize + Around) / Square); return (uint)i < (uint)_side && (uint)j < (uint)_side ? j * _side + i : -1; }
    private void Enter(List<int>?[] into, int number, float x0, float z0, float x1, float z1)
    {
        int C(double v) => Math.Clamp((int)Math.Floor((v + HalfSize + Around) / Square), 0, _side - 1); for (var j = C(z0); j <= C(z1); j++) for (var i = C(x0); i <= C(x1); i++) (into[j * _side + i] ??= []).Add(number);
    }
    internal void Add(Ridge r)
    {
        Ridges.Add(r); for (var i = 0; i + 1 < r.Points.Length; i++) { var (a, b) = (r.Points[i], r.Points[i + 1]); _crest.Add((a, b, r.Height[i], r.Height[i + 1], r.Half)); var lo = Vector2.Min(a, b) - new Vector2(RidgeReach); var hi = Vector2.Max(a, b) + new Vector2(RidgeReach); Enter(_ridgeAt, _crest.Count - 1, lo.X, lo.Y, hi.X, hi.Y); }
    }
    internal void Add(Lake l) { var r = l.Radius * 1.5f + 420; Enter(_lakeAt, Lakes.Count, l.X - r, l.Z - r, l.X + r, l.Z + r); Lakes.Add(l); }
    internal void AddFord(Vector2 p) { var r = _d.FordHalf * 3; Enter(_fordAt, Fords.Count, p.X - r, p.Y - r, p.X + r, p.Y + r); Fords.Add(p); }
    internal void AddOre(float x, float z, float radius) { var r = radius * 1.6f; Enter(_oreAt, _ore.Count, x - r, z - r, x + r, z + r); _ore.Add(new Vector3(x, z, radius)); }

    // ---- Asking

    private Vector3 Noise(double x, double z, int layer) => Land.Noise(_s, x, z, layer);
    private static float Smooth(float a, float b, float v) => Land.Smooth(a, b, v);
    private static float Far(Vector2 p, double x, double z) { var dx = x - p.X; var dz = z - p.Y; return (float)Math.Sqrt(dx * dx + dz * dz); }

    /// <summary>Metres across the rivers' general direction, bent by noise. A river runs wherever this is a multiple of the distance between rivers, so none ends and none can be walked round.</summary>
    public double Across(double x, double z, out double slope)
    {
        var a = Noise(x / 4100, z / 4100, 11); var b = Noise(x / 1300 + 5.3, z / 1300, 12); var c = Noise(x / 390, z / 390 + 9.1, 13);
        var gx = _ux + 1900 * a.Y / 4100 + 430 * b.Y / 1300 + 75 * c.Y / 390; var gz = _uz + 1900 * a.Z / 4100 + 430 * b.Z / 1300 + 75 * c.Z / 390;
        slope = Math.Sqrt(gx * gx + gz * gz); return x * _ux + z * _uz + 1900 * a.X + 430 * b.X + 75 * c.X + _shift;
    }
    /// <summary>About how far the nearest river's middle is.</summary>
    public float River(double x, double z) { var a = Across(x, z, out var slope); return (float)(Math.Abs(a - _every * Math.Round(a / _every)) / Math.Max(slope, 0.3)); }
    /// <summary>Between which two rivers a place lies. Two places with different numbers have water between them.</summary>
    public int BankOf(double x, double z) => (int)Math.Floor(Across(x, z, out _) / _every);
    internal float FordCost => _d.FordCost;
    internal (double Ux, double Uz, double Every, double Shift) Rivers => (_ux, _uz, _every, _shift);

    /// <summary>The valley floor far round, so slow that water looks level.</summary>
    internal float Level(double x, double z) => 34f * Noise(x / 9000, z / 9000, 1).X;

    /// <summary>How thick the wood stands, 0..1. Elsewhere only single trees.</summary>
    public float Wood(double x, double z) => Smooth(0.12f - 0.13f * Wooded, 0.29f - 0.13f * Wooded, 0.75f * Noise(x / 4300, z / 4300, 33).X + 0.5f * Noise(x / 1500, z / 1500, 31).X + 0.28f * Noise(x / 330, z / 330, 32).X) * Smooth(450, 900, MathF.Min(Far(Ship, x, z), Far(Hive, x, z)));

    /// <summary>0..1: how much of a ford this is.</summary>
    private float Ford(double x, double z, float wide = 1)
    {
        var at = At(x, z); if (at < 0 || _fordAt[at] is not { } l) return 0; var d = 1e9f; foreach (var i in l) d = MathF.Min(d, Far(Fords[i], x, z)); return 1 - Smooth(_d.FordHalf * 0.7f * wide, _d.FordHalf * 1.3f * wide, d);
    }

    /// <summary>Metres a mountain range adds here. Wobble: so that no flank is straight.</summary>
    private float Crest(double x, double z, float wobble)
    {
        var at = At(x, z); if (at < 0 || _ridgeAt[at] is not { } l) return 0; var p = new Vector2((float)x, (float)z); var best = 0f; foreach (var i in l)
        {
            var (a, b, ha, hb, half) = _crest[i]; var ab = b - a; var t = Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0, 1); var d = Vector2.Distance(p, a + ab * t) / half; if (d >= 2.6f) continue; var core = MathF.Max(0, 1 - d * (1 + 0.7f * Math.Clamp(wobble, -0.5f, 0.9f))); best = MathF.Max(best, (ha + (hb - ha) * t) * (0.72f * core * MathF.Sqrt(MathF.Sqrt(core)) + 0.28f * (1 - Smooth(0, 2.6f, d))));
        }
        return best;
    }

    public float Height(double x, double z) => Sample(x, z, out _, false);
    public float Sample(double x, double z, out LandKind kind) => Sample(x, z, out kind, true);

    private float Sample(double x, double z, out LandKind kind, bool wantKind)
    {
        var level = Level(x, z); var river = River(x, z); double rx = 0.848 * x + 0.53 * z, rz = 0.848 * z - 0.53 * x, sx = 0.39 * x - 0.921 * z, sz = 0.39 * z + 0.921 * x; // turned lattices: no pattern lines up with the map
        var home = Smooth(260, 1100, MathF.Min(Far(Ship, x, z), Far(Hive, x, z))); var rolling = Smooth(-0.14f - 0.15f * Rugged, 0.30f - 0.15f * Rugged, Noise(x / 5200 + 8.1, z / 5200, 14).X); // the rest are plains
        // Uplands: each octave is held back where the ones before it are steep, which leaves valleys and spurs instead of lumps.
        var up = Smooth(-0.02f - 0.2f * Rugged, 0.45f - 0.2f * Rugged, Noise(x / 6100 + 3.7, z / 6100, 2).X) * home; var ridge = 0f;
        if (up > 0.001f)
        {
            double px = x / 2600, pz = z / 2600; float amp = 1, dx = 0, dz = 0; for (var i = 0; i < 6; i++) { var n = Noise(px, pz, 20 + i); dx += n.Y * 0.9f; dz += n.Z * 0.9f; ridge += amp * n.X / (1 + dx * dx + dz * dz); amp *= 0.5f; (px, pz) = (1.62 * px + 1.18 * pz, -1.18 * px + 1.62 * pz); }
            ridge = Math.Max(0, ridge + 0.34f) * 190f * up;
        }
        var n620 = Noise(x / 640, z / 640, 3).X; var n210 = Noise(rx / 205 + 0.3, rz / 205, 4).X; var n70 = Noise(sx / 71, sz / 71 + 0.7, 5).X; var n23 = Noise(rx / 23.7, rz / 23.7, 6).X; var n8 = Noise(sx / 8.3, sz / 8.3, 7).X;
        var hills = (n620 * 26f + 11f) * (0.2f + 0.8f * home) * (0.22f + 0.78f * rolling) + n210 * 6.5f * (0.35f + 0.65f * home) * (0.35f + 0.65f * rolling); var crest = Crest(x, z, 0.9f * n620 + 1.1f * n210 + 0.35f * n70) * home; crest *= 1 + 0.3f * n210 + 0.1f * n70;
        var h = ridge + hills + 5f + n70 * 1.05f + crest; h = h > 2 ? h : 2 * MathF.Exp((h - 2) / 2); h *= 0.015f + 0.985f * Smooth(30, 560, river); h += n23 * 0.26f + n8 * 0.09f + Noise(x / 3.1, z / 3.1, 8).X * 0.025f;
        // The river's bed is its surface, and so is a lake's: nobody in the rules wades, except at fords, where the stones lie as high as the water.
        var edge = river + n23 * 5f + n8 * 1.4f; // To a ford the banks go down gently.
        var shore = Smooth(_d.RiverHalf - 0.5f, _d.RiverHalf + 5f + (edge < _d.RiverHalf + 40 ? 34 * Ford(x, z, 1.6f) : 0), edge); h = level + (Bank + h) * shore - 0.02f; var water = _d.RiverHalf - edge;
        var at = At(x, z); if (at >= 0 && _lakeAt[at] is { } lakes) foreach (var i in lakes)
        {
            var l = Lakes[i]; var d = Far(new Vector2(l.X, l.Z), x, z) + (n620 * 0.55f + n210 * 0.22f) * l.Radius + n23 * 4 + n8; if (d > l.Radius + 400) continue; h = l.Level - 0.02f + (h - l.Level) * Smooth(l.Radius + 2, l.Radius + 400, d) + 1.2f * Smooth(l.Radius - 0.5f, l.Radius + 12, d) * (1 - Smooth(l.Radius + 200, l.Radius + 400, d)); water = MathF.Max(water, l.Radius - d);
        }
        kind = default; if (!wantKind) return h;
        var hollow = Smooth(0.12f, 0.42f, -n70 - 0.5f * n210 - 0.25f * n23) * (1 - Smooth(0.0f, 0.5f, up) * 0.6f); var wet = Math.Max(hollow * 0.85f, (1 - Smooth(4, 115, -water)) * (0.55f + 0.5f * n23)); var thin = Noise(rx / 47 + 2.2, rz / 47, 9).X; var bare = Smooth(0.28f, 0.55f, thin + 0.35f * n8 + 0.35f * up * Smooth(40, 140, ridge));
        var tall = Smooth(25, 110, crest); bare = MathF.Max(bare, tall * (0.75f + 0.6f * n70)); wet *= 1 - tall; var (dry, damp) = Tint(Look(x, z)); bare = MathF.Min(1, bare + dry * Smooth(-0.35f, 0.3f, thin)); wet = MathF.Min(1, wet + damp * Smooth(-0.2f, 0.3f, n70 + 0.5f * n23));
        if (at >= 0 && _oreAt[at] is { } ores) foreach (var i in ores) { var o = _ore[i]; var d = Far(new Vector2(o.X, o.Y), x, z) / o.Z + 0.5f * n23 + 0.25f * n8; var on = 1 - Smooth(0.75f, 1.1f, d); bare = MathF.Max(bare, on); wet *= 1 - on; }
        // Nobody wades: four metres from the bank the water is as deep as LandKind can say.
        var w = 0.5f + (water > 0 ? 4 * water : water) / LandKind.WaterReach; if (w > 0.45f && Ford(x, z) is > 0 and var f) { w = MathF.Min(w, w + (0.46f - w) * MathF.Min(1, 2 * f)); bare = MathF.Max(bare, f); wet *= 1 - f; }
        kind = new LandKind(0, w, wet, bare); return h;
    }

    /// <summary>What a place is, and how many times as long crossing it takes as level open ground (0: it can't be crossed). About three times the price of a height.</summary>
    public GroundKind Lie(double x, double z, out float cost, float step = 8) => Lie(x, z, out cost, out _, out _, step);

    internal GroundKind Lie(double x, double z, out float cost, out float height, out float slope, float step = 8)
    {
        height = Sample(x, z, out var k); slope = 0; if (k.Water > 0.5f) { cost = 0; return GroundKind.Water; }
        var gx = (Height(x + step, z) - Height(x - step, z)) / (2 * step); var gz = (Height(x, z + step) - Height(x, z - step)) / (2 * step); slope = MathF.Sqrt(gx * gx + gz * gz); cost = 1 + slope * _d.SlopeCost; if (Ford(x, z) > 0.5f && River(x, z) < _d.RiverHalf + 8) { cost = _d.FordCost; return GroundKind.Ford; }
        if (slope > _d.Steep) { cost = _d.SteepCost; return GroundKind.Steep; } foreach (var p in Passes) if (Far(p, x, z) < 130) return GroundKind.Pass; if (Wood(x, z) > 0.5f) { cost *= _d.WoodCost; return GroundKind.Wood; } return GroundKind.Open;
    }

    // ---- Regions: ten kinds of landscape, each somewhere else on every planet. Looks only; no rule may ask for them.

    public static readonly string[] Looks = ["Meadow", "Grassland", "Dead forest", "Wetland", "Stone fields", "Dark hills", "Desert", "Jungle", "Pale ground", "Volcanic"];
    /// <summary>v0.1.2 (maps W2, B9 critic 7): the bigger planets have many regions (planet.json sizes.regions), so each square of a coarse grid keeps the few that can be nearest there.</summary>
    internal Vector3[] Regions { get => _regions; set { _regions = value; Grid(); } }
    private Vector3[] _regions = []; private int[][] _near = []; private int _cells; private double _from, _cell;
    /// <summary>What this planet has more or less of: about -1 to 1. Set before anybody asks.</summary>
    internal float Wooded, Rugged;
    /// <summary>Which of <see cref="Looks"/>.</summary>
    public int Look(double x, double z)
    {
        var r = _regions; if (r.Length == 0) return 0; var (wx, wz) = Warp(x, z); var best = 0; var bd = double.MaxValue;
        int ci = (int)Math.Floor((wx - _from) / _cell), cj = (int)Math.Floor((wz - _from) / _cell);
        if ((uint)ci < (uint)_cells && (uint)cj < (uint)_cells) { foreach (var i in _near[cj * _cells + ci]) { var dx = wx - r[i].X; var dz = wz - r[i].Y; var d = dx * dx + dz * dz; if (d < bd) { bd = d; best = i; } } }
        else for (var i = 0; i < r.Length; i++) { var dx = wx - r[i].X; var dz = wz - r[i].Y; var d = dx * dx + dz * dz; if (d < bd) { bd = d; best = i; } }
        return (int)r[best].Z;
    }

    /// <summary>Region borders wander: the place whose nearest region is asked.</summary>
    internal (double X, double Z) Warp(double x, double z) => (x + 2600 * Noise(x / 3300 + 1.7, z / 3300, 41).X, z + 2600 * Noise(x / 3300, z / 3300 + 6.1, 42).X);

    /// <summary>For each square: every region whose nearest point of the square is no further than the nearest of the regions' furthest points. Exactly the answer of asking them all,
    /// in the same order, so the same planet looks the same.</summary>
    private void Grid()
    {
        var r = _regions; if (r.Length == 0) { _near = []; _cells = 0; return; } _from = -HalfSize - 4000; _cells = Math.Clamp((int)Math.Ceiling(2 * (HalfSize + 4000) / 1500), 1, 96); _cell = 2 * (HalfSize + 4000) / _cells; _near = new int[_cells * _cells][]; var keep = new List<int>(r.Length);
        for (var j = 0; j < _cells; j++) for (var i = 0; i < _cells; i++)
        {
            double x0 = _from + i * _cell, z0 = _from + j * _cell, x1 = x0 + _cell, z1 = z0 + _cell; var worst = double.MaxValue;
            foreach (var g in r) { var fx = Math.Max(Math.Abs(g.X - x0), Math.Abs(g.X - x1)); var fz = Math.Max(Math.Abs(g.Y - z0), Math.Abs(g.Y - z1)); worst = Math.Min(worst, fx * fx + fz * fz); }
            keep.Clear(); for (var k = 0; k < r.Length; k++) { var nx = Math.Max(0, Math.Max(x0 - r[k].X, r[k].X - x1)); var nz = Math.Max(0, Math.Max(z0 - r[k].Y, r[k].Y - z1)); if (nx * nx + nz * nz <= worst) keep.Add(k); } _near[j * _cells + i] = [.. keep];
        }
    }
    private static (float Dry, float Damp) Tint(int look) => look switch { 2 => (0.2f, 0), 3 => (0, 0.4f), 4 => (0.4f, 0), 6 => (0.6f, 0), 7 => (0, 0.15f), 8 => (0.35f, 0), 9 => (0.5f, 0), _ => (0, 0) };

    /// <summary>v0.3.10 (v0310-bugs): a wood stands in this square, not only a lone tree: Trees would put some there by the square's own wood (it counts as Trees does).</summary>
    internal bool Grows(int cellX, int cellZ) => (int)(Wood((cellX + 0.5) * ILand.TreeCell, (cellZ + 0.5) * ILand.TreeCell) * 30) > 0;
    /// <summary>v0.3.10 (v0310-bugs): how many times as long crossing a wood takes as the same ground without trees (Lie).</summary>
    internal float WoodSlow => MathF.Max(1, _d.WoodCost);

    public void Trees(int cellX, int cellZ, List<LandTree> into)
    {
        double cx = (cellX + 0.5) * ILand.TreeCell, cz = (cellZ + 0.5) * ILand.TreeCell; var d = new Dice(Seed ^ ((ulong)(uint)cellX << 32 | (uint)cellZ)); var wood = Wood(cx, cz); var n = (int)(wood * 30) + (d.Chance(0.25f) ? 1 : 0);
        for (var i = 0; i < n; i++)
        {
            double x = (cellX + d.Unit()) * ILand.TreeCell, z = (cellZ + d.Unit()) * ILand.TreeCell; var s = d.Range(0.7f, 1.25f); var yaw = d.Unit() * MathF.Tau; var kind = (byte)d.Below(8); if (MathF.Min(Far(Ship, x, z), Far(Hive, x, z)) < 180) continue;
            var at = At(x, z); if (at >= 0 && _oreAt[at] is { } ores) { var on = false; foreach (var o in ores) on |= Far(new Vector2(_ore[o].X, _ore[o].Y), x, z) < _ore[o].Z * 1.1f; if (on) continue; } Sample(x, z, out var k); if (k.Water > 0.45f) continue; into.Add(new LandTree(x, z, s, yaw, kind));
        }
    }
}
