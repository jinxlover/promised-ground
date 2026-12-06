using System.Numerics;
using Dirtside.Render;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Ground;

/// <summary>
/// How the ground varies over the planet (item 32, look-wire W4), from planet.json "look" "ground". The picture only. Every key is needed: a missing one stops the picture
/// with its name. The frame block carries the shaders' share (lighting.glsl lookGround, lookTufts, lookCracks); the land map, the motes and the vents read the rest here.
/// </summary>
public readonly record struct GroundNumbers(float Alive, float Flesh, float Caps, float Drifts, float BasaltSteep, float AshTufts, float TuftHeight, float TuftCurl,
    float CrackWidth, float CrackEvery, float CrackDark, int Districts, float DistrictRadius, float DistrictFar, float StartClear, int Spores, int Embers, float MoteReach, int Vents)
{
    /// <summary>Most motes drawn at once (spores and embers together; plan AC section 5).</summary>
    public const int MostMotes = 600;
    private static BattleData.PlanetLook? _last; private static GroundNumbers _cached; private static readonly object Gate = new();
    private static readonly Lazy<BattleData.PlanetLook> Game = new(() => BattleData.Load().Look);

    /// <summary>The numbers of a look. A look without a "ground" block (a test scene's empty look) takes the game's own planet.json.</summary>
    /// <exception cref="InvalidDataException">planet.json lacks a key, named in the message.</exception>
    public static GroundNumbers From(BattleData.PlanetLook look)
    {
        var g = look.Ground ?? Game.Value.Ground ?? throw Missing("ground");
        static float N(float? v, string key) => v is { } f && float.IsFinite(f) ? f : throw Missing(key);
        static int I(int? v, string key) => v is { } i ? i : throw Missing(key);
        return new GroundNumbers(Math.Clamp(N(g.Alive, "alive"), 0, 1), N(g.Flesh, "flesh"), N(g.Caps, "caps"), N(g.Drifts, "drifts"), N(g.BasaltSteep, "basaltSteep"), N(g.AshTufts, "ashTufts"),
            N(g.TuftHeight, "tuftHeight"), N(g.TuftCurl, "tuftCurl"), MathF.Max(0.01f, N(g.CrackWidth, "crackWidth")), MathF.Max(1, N(g.CrackEvery, "crackEvery")), N(g.CrackDark, "crackDark"),
            Math.Clamp(I(g.Districts, "districts"), 0, GlowField.MostDistricts), MathF.Max(50, N(g.DistrictRadius, "districtRadius")), N(g.DistrictFar, "districtFar"), N(g.StartClear, "startClear"),
            Math.Clamp(I(g.Spores, "spores"), 0, MostMotes), Math.Clamp(I(g.Embers, "embers"), 0, MostMotes - Math.Clamp(I(g.Spores, "spores"), 0, MostMotes)), N(g.MoteReach, "moteReach"), Math.Clamp(I(g.Vents, "vents"), 0, 2));
    }

    private static InvalidDataException Missing(string key) => new($"planet.json \"look\" \"ground\": the key \"{key}\" is missing or not a number. How the ground varies is read from there only.");

    /// <summary>The numbers of the look, worked out again only when the look changes.</summary>
    public static GroundNumbers Of(BattleData.PlanetLook k) { lock (Gate) { if (!ReferenceEquals(k, _last)) { _cached = From(k); _last = k; } return _cached; } }

    /// <summary>Into the frame block, each frame (nothing allocated per frame).</summary>
    public static void Fill(ref FrameConstants c, BattleData.PlanetLook k)
    {
        var g = Of(k); var glow = k.GlowCrack is { Length: 3 } a && a[0] + a[1] + a[2] > 0 ? 1f : 0f;
        c.LookGround = new Vector4(g.Alive, g.Flesh, g.Caps, g.Drifts); c.LookTufts = new Vector4(g.BasaltSteep, g.AshTufts, g.TuftHeight, g.TuftCurl);
        c.LookCracks = new Vector4(g.CrackWidth, g.CrackEvery, g.CrackDark, glow);
    }
}

/// <summary>
/// Where the planet is alive at landing (item 32): the same sum the shaders make (ground_common.glsl <c>living</c>), so the near ground, the far land map, the motes and the
/// volcanic districts agree. From the land only (the seed makes the map), so it gives nothing away about the Hive. Wet valleys, river banks and lakes are alive; high and dry
/// ground is ash. Nothing grows back: what humans kill stays dead (that is the soil, not this).
/// </summary>
public static class Living
{
    /// <summary>The hash the shaders use (ground_grass.vert <c>hash</c>), 0..1.</summary>
    public static float Hash(uint n) { n ^= n >> 16; n *= 0x7feb352du; n ^= n >> 15; n *= 0x846ca68bu; n ^= n >> 16; return (n >> 8) / 16777216f; }

    /// <summary>Smooth value noise over cells of <paramref name="size"/> metres (ground_common.glsl <c>lifeNoise</c>).</summary>
    public static float Noise(float x, float z, float size, uint salt)
    {
        x /= size; z /= size; float fx = MathF.Floor(x), fz = MathF.Floor(z), tx = x - fx, tz = z - fz; int ix = (int)fx, iz = (int)fz;
        tx = tx * tx * (3 - 2 * tx); tz = tz * tz * (3 - 2 * tz);
        float C(int i, int j) => Hash(unchecked((uint)(ix + i) * 73856093u ^ (uint)(iz + j) * 19349663u ^ salt));
        return Lerp(Lerp(C(0, 0), C(1, 0), tx), Lerp(C(0, 1), C(1, 1), tx), tz);
    }
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    private static float Smooth(float a, float b, float v) { var t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>0 dead (ash, basalt), 1 alive (fungus). <paramref name="share"/>: look "ground" "alive", about half. Height in metres, the land's kind at the point.</summary>
    public static float At(float x, float z, float height, in LandKind kind, float share)
    {
        float wide = Noise(x, z, 1900, 0x51u), mid = Noise(x, z, 420, 0xA3u), high = Math.Clamp((height + 20) / 190, 0, 1), shore = (kind.Water - 0.5f) * 32;
        var life = 0.5f + (wide - 0.5f) * 1.1f + (mid - 0.5f) * 0.45f + kind.Wet * 0.45f + 0.35f * Smooth(-14, -4, shore) - (high - 0.35f) * 0.7f + (share - 0.5f) * 1.6f;
        return Smooth(0.42f, 0.58f, life);
    }
}
