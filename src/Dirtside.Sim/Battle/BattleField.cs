using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>A standing thing that stops bodies and rounds: a wall, a pile of crates, a stack of sandbags.</summary>
public readonly record struct Block(string Kind, float X, float Z, float Yaw, float HalfWide, float HalfThick, float Height)
{
    /// <summary>False: only there to be seen (a lamp, a belt, wire).</summary>
    public bool Stops { get; init; } = true;
    /// <summary>v0.3.4 (v034-walls): a gate's leaves: they stop bodies while shut, but every way map and vehicle plan sees open ground there (bugs path to gates; ours walk up and so open them).</summary>
    public bool Door { get; init; }
    /// <summary>v0.3.9 (v039-temper): a low hulk: it stops rounds and sight, but bodies and wheels pass, and every way map sees open ground.</summary>
    public bool Open { get; init; }
    /// <summary>How far the middle of its box lies before its origin, along its facing.</summary>
    public float Ahead { get; init; }
    public float Busy { get; init; }
    public float Full { get; init; } = 1;
    public float Built { get; init; } = 1;
    public float Health { get; init; } = 1;
    public ushort Item { get; init; }
}

/// <summary>The ground a battle is fought on: what the picture draws, as heights, and where the trenches run.</summary>
public sealed class BattleField
{
    public float HalfSize { get; init; } = 300;
    /// <summary>The ground as if every trench were covered at its lip.</summary>
    public required Func<float, float, float> Surface { get; init; }
    /// <summary>The ground as drawn, trenches cut in. Null: <see cref="Surface"/> less a trench where one runs.</summary>
    public Func<float, float, float>? Drawn { get; init; }
    /// <summary>Centre lines. The first is the front line; a line that comes near another is joined to it.</summary>
    public IReadOnlyList<IReadOnlyList<Vector2>> Trenches { get; init; } = [];
    public float TrenchHalf { get; init; } = 0.62f;
    /// <summary>v0.1.4 (note 8): how deep its trenches are (war.json digIn.depth); the battle sets it, and its ground's, from the data before anything is asked.</summary>
    public float TrenchDepth { get; set; } = new BattleData.DigInData().Depth;
    /// <summary>The humans hold the front line between -this and +this along Z.</summary>
    public float SectorHalf { get; init; } = 120;
    public IReadOnlyList<Block> Blocks { get; init; } = [];
    /// <summary>What the blocks can hold. 1 is always ammunition.</summary>
    public IReadOnlyList<string> Items { get; init; } = ["nothing", "ammunition"];
    /// <summary>Old shell holes to dig before the first tick (they are reported as happenings of tick 1).</summary>
    public IReadOnlyList<Vector3> OldCraters { get; init; } = [];
    /// <summary>The planet's own ground, with the trenches already dug into it. Craters and banks are then made in it, so rules and picture stand on one thing.</summary>
    public Earth? Land { get; init; }
    /// <summary>The large map of a war: where the headquarters stand and the ore lies. Null: a battle on one line.</summary>
    internal Planet? Planet { get; init; }

    /// <summary>
    /// A front on the real land: a zigzag trench with a second one 60 m behind it, joined on both sides of a bastion that stands between them, and old shell holes before it.
    /// Digs the trenches into <paramref name="earth"/>.
    /// </summary>
    public static BattleField Country(Earth earth, ulong seed, int men, float half = 300)
    {
        var d = new Dice(seed ^ 0xC0127); var sector = Math.Clamp(men * 0.25f, 40, 120); var lines = new List<IReadOnlyList<Vector2>>(); var end = Math.Min(half - 8, sector + 60);
        lines.Add(Zigzag(new Vector2(3, -end), new Vector2(0, end), 8.5f, 1.9f, ref d)); lines.Add(Zigzag(new Vector2(62, -sector - 12), new Vector2(64, sector + 12), 9, 1.9f, ref d));
        foreach (var z in (ReadOnlySpan<float>)[-sector - 6, -50, 50, sector + 6]) if (Math.Abs(z) <= 50 || Math.Abs(z) > 68) lines.Add(Zigzag(new Vector2(2, z), new Vector2(62, z + d.Range(-4, 4)), 7.5f, 1.6f, ref d));
        foreach (var l in lines) for (var i = 0; i + 1 < l.Count; i++) earth.Dig(l[i].X, l[i].Y, l[i + 1].X, l[i + 1].Y);
        var old = new List<Vector3>(); // A front that has been held for weeks: shelled most 10 to 70 m before the trench, trodden to mud along it, round the bastion and on the ways between.
        while (old.Count < 260) { float u = d.Unit(), x = -7 - 170 * u * u * d.Range(0.6f, 1), z = d.Range(-sector - 70, sector + 70), q = d.Unit(), r = q < 0.7f ? d.Range(0.7f, 1.4f) : q < 0.95f ? d.Range(1.5f, 2.4f) : d.Range(2.6f, 3.4f); if (x + 2 * r < -5) old.Add(new Vector3(x, z, r)); }
        foreach (var l in lines) for (var i = 0; i + 1 < l.Count; i++) { var m = (l[i] + l[i + 1]) / 2; earth.Wear(m.X + d.Range(-2, 2), m.Y, d.Range(5, 9), d.Range(0.55f, 0.9f)); }
        for (var i = 0; i < 70; i++) { float x = d.Range(8, 42), z = d.Range(-50, 50); earth.Wear(x, z, d.Range(5, 9), d.Range(0.5f, 0.85f)); }
        for (var i = 0; i < 150; i++) { var u = d.Unit(); earth.Wear(-6 - 130 * u * u, d.Range(-sector - 60, sector + 60), d.Range(5, 14), d.Range(0.35f, 0.75f) * (1 - 0.5f * u)); }
        foreach (var z in (ReadOnlySpan<float>)[-1.1f, 1.1f]) for (var x = 5f; x < 75; x += 4) earth.Rut(x, z + MathF.Sin(x / 9) * 0.6f, x + 4, z + MathF.Sin((x + 4) / 9) * 0.6f, 0.3f);
        var (blocks, items) = Bastion();
        return new BattleField { Blocks = blocks, Items = items, HalfSize = half, Surface = (x, z) => earth.Base(x, z), Trenches = lines, OldCraters = old, SectorHalf = sector, Land = earth, TrenchHalf = Earth.FloorHalf, TrenchDepth = earth.TrenchDepth };
    }

    /// <summary>The bastion of data/battle/bastion.json: walls, gun tower, furnace hall and yard, with wire before the trench.</summary>
    private static (List<Block>, string[]) Bastion()
    {
        var j = BattleData.Read("bastion.json"); var sizes = j.GetProperty("sizes"); var blocks = new List<Block>();
        foreach (var p in j.GetProperty("places").EnumerateArray())
        {
            var kind = p[0].GetString()!; var s = sizes.GetProperty(kind); float F(int i) => p[i].GetSingle();
            blocks.Add(new Block(kind, F(1), F(2), F(3), s[0].GetSingle(), s[1].GetSingle(), s[2].GetSingle()) { Stops = s[3].GetInt32() != 0, Ahead = s[4].GetSingle(), Busy = F(4), Full = F(5), Item = (ushort)p[6].GetInt32(), Built = F(7), Health = F(8) });
        }
        return (blocks, j.GetProperty("items").EnumerateArray().Select(i => i.GetString()!).ToArray());
    }

    /// <summary>
    /// The battle's own ground for headless work: barrow country. Two long folds lie across the bugs' way, a draw leads east from them towards the
    /// line, old barrows stand between, and the human ground rises behind a zigzag front trench to a second one.
    /// </summary>
    public static BattleField Barrows(ulong seed, float half = 300)
    {
        var d = new Dice(seed ^ 0xBA22); var salt = (int)(d.Next() & 0xFFFF);
        var mounds = new Vector4[14]; for (var i = 0; i < mounds.Length; i++) mounds[i] = new Vector4(d.Range(-220, -48), d.Range(-half * 0.8f, half * 0.8f), d.Range(8, 17), d.Range(2.2f, 4.2f));
        float f1 = d.Range(0, 6.28f), f2 = d.Range(0, 6.28f), drawZ = d.Range(-60, 60), drawTurn = d.Range(0, 6.28f);
        float Surface(float x, float z)
        {
            var h = 1.5f * (Noise(x / 70, z / 70, salt) - 0.5f) + 0.7f * (Noise(x / 22, z / 22, salt + 1) - 0.5f) + 0.15f * (Noise(x / 5, z / 5, salt + 2) - 0.5f);
            h += 2.6f * Smooth((x - 20) / 70f);
            h -= 2.7f * Bell((x + 78 + 13 * MathF.Sin(z / 47 + f1)) / 11f) + 3.2f * Bell((x + 152 + 18 * MathF.Sin(z / 61 + f2)) / 17f);
            var along = Smooth((x + 160) / 25f) * Smooth((-26 - x) / 22f); h -= 2.4f * along * Bell((z - drawZ - 15 * MathF.Sin(x / 33 + drawTurn)) / 7.5f);
            foreach (var m in mounds) { var r = MathF.Sqrt((x - m.X) * (x - m.X) + (z - m.Y) * (z - m.Y)) / m.Z; if (r < 1) h += m.W * (1 - r * r) * (1 - r * r) * 1.2f; }
            return h;
        }
        var lines = new List<IReadOnlyList<Vector2>>(); const float sector = 120;
        lines.Add(Zigzag(new Vector2(4, -half + 8), new Vector2(0, half - 8), 8.5f, 1.9f, ref d)); lines.Add(Zigzag(new Vector2(60, -sector - 30), new Vector2(62, sector + 30), 9, 1.9f, ref d));
        for (var i = 0; i < 5; i++) { var z = (i - 2) * sector * 0.48f + d.Range(-8, 8); lines.Add(Zigzag(new Vector2(2, z), new Vector2(61, z + d.Range(-9, 9)), 7.5f, 1.6f, ref d)); }
        var old = new Vector3[70]; for (var i = 0; i < old.Length; i++) { float x = d.Range(-190, -8), z = d.Range(-half * 0.75f, half * 0.75f); old[i] = new Vector3(x, z, d.Range(1.3f, 3.4f)); }
        var blocks = new List<Block>();
        foreach (var side in (ReadOnlySpan<float>)[-sector - 8, sector + 8])
            for (var i = 0; i < 3; i++) blocks.Add(new Block("store_crates", 10.6f + i * 3.75f, side, 0, 1.25f, 1, 1.36f));
        return new BattleField { HalfSize = half, Surface = Surface, Trenches = lines, OldCraters = old, SectorHalf = sector, Blocks = blocks };
    }

    /// <summary>A trench line with a bend every few metres, so nobody can fire along it and a blast stays in its bay.</summary>
    private static Vector2[] Zigzag(Vector2 a, Vector2 b, float bay, float offset, ref Dice d)
    {
        var along = b - a; var n = Math.Max(2, (int)(along.Length() / bay)); along /= along.Length(); var side = new Vector2(-along.Y, along.X); var p = new Vector2[n + 1];
        for (var i = 0; i <= n; i++) p[i] = Vector2.Lerp(a, b, i / (float)n) + (i == 0 || i == n ? Vector2.Zero : side * ((i & 1) == 0 ? offset : -offset) * d.Range(0.7f, 1.2f) + along * d.Range(-0.8f, 0.8f));
        return p;
    }

    private static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    private static float Bell(float t) => MathF.Exp(-t * t);
    private static float Noise(float x, float z, int salt)
    {
        var x0 = MathF.Floor(x); var z0 = MathF.Floor(z); float u = x - x0, v = z - z0; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); int ix = (int)x0, iz = (int)z0;
        static float H(int x, int z, int s) { unchecked { var h = (uint)(x * 374761393 + z * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / 16777216f; } }
        float a = H(ix, iz, salt), b = H(ix + 1, iz, salt), c = H(ix, iz + 1, salt), e = H(ix + 1, iz + 1, salt); return a + (b - a) * u + (c - a) * v + (a - b - c + e) * u * v;
    }
}
