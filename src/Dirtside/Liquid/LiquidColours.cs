using System.Numerics;
using Dirtside.Render;
using Dirtside.Sim.Battle;

namespace Dirtside.Liquid;

/// <summary>
/// How blood and bug juice look, from planet.json "look" (blood, juice, juiceMetal) and its "liquid" block (Build 5, liquid-look W3). The colours live in the data file
/// only: every key is needed, and a missing one stops the picture with its name. Human blood is red; bug juice is purple, shimmering and metallic. The frame block carries
/// them to every gore, crowd, ground and liquid shader (lighting.glsl look*). v0.1.7 (item 4): how a pool lets the floor show through (absorb, a metre; murk, metres of
/// cloud that hide the floor) and its small wind ripples.
/// </summary>
public readonly record struct LiquidColours(Vector4 Blood, Vector4 Juice, Vector4 BloodDeep, Vector4 BloodDry, Vector4 BloodThrough, Vector4 JuiceDeep, Vector4 JuiceDry, Vector4 JuiceThrough,
    Vector4 SoakBlood, Vector4 SoakJuice, Vector4 Film, Vector4 PoolBlood, Vector4 PoolJuice)
{
    private static BattleData.PlanetLook? _last; private static LiquidColours _cached; private static readonly object Gate = new();
    private static readonly Lazy<BattleData.PlanetLook> Game = new(() => BattleData.Load().Look);

    /// <summary>The colours of a look. A look without a "liquid" block (a test scene's empty look) takes the game's own planet.json.</summary>
    /// <exception cref="InvalidDataException">planet.json lacks a key, named in the message.</exception>
    public static LiquidColours From(BattleData.PlanetLook look)
    {
        var l = look.Liquid ?? Game.Value.Liquid ?? throw Missing("liquid");
        if (look.Liquid is null) look = Game.Value;
        static Vector3 C(float[]? a, string key) => a is { Length: 3 } && a.All(float.IsFinite) ? new Vector3(a[0], a[1], a[2]) : throw Missing(key);
        static float N(float? v, string key) => v is { } f && float.IsFinite(f) ? f : throw Missing(key);
        return new LiquidColours(
            new Vector4(C(look.Blood, "../blood"), 0), new Vector4(C(look.Juice, "../juice"), look.JuiceMetal),
            new Vector4(C(l.BloodDeep, "bloodDeep"), N(l.BloodRough, "bloodRough")), new Vector4(C(l.BloodDry, "bloodDry"), N(l.BloodDryRough, "bloodDryRough")),
            new Vector4(C(l.BloodThrough, "bloodThrough"), N(l.SoakDarken, "soakDarken")), new Vector4(C(l.JuiceDeep, "juiceDeep"), N(l.JuiceRough, "juiceRough")),
            new Vector4(C(l.JuiceDry, "juiceDry"), N(l.JuiceDryMetal, "juiceDryMetal")), new Vector4(C(l.JuiceThrough, "juiceThrough"), N(l.JuiceSetRough, "juiceSetRough")),
            new Vector4(C(l.SoakBlood, "soakBlood"), N(l.SoakTint, "soakTint")), new Vector4(C(l.SoakJuice, "soakJuice"), N(l.PlumeStrength, "plumeStrength")),
            new Vector4(N(l.Shimmer, "shimmer"), N(l.ShimmerSet, "shimmerSet"), N(l.FilmScale, "filmScale"), N(l.Ripple, "ripple")),
            new Vector4(C(l.BloodAbsorb, "bloodAbsorb"), N(l.BloodMurk, "bloodMurk")), new Vector4(C(l.JuiceAbsorb, "juiceAbsorb"), N(l.JuiceMurk, "juiceMurk"))); // v0.1.7 (item 4)
    }

    private static InvalidDataException Missing(string key) => new($"planet.json \"look\" \"liquid\": the key \"{key}\" is missing or not a number (or an [r, g, b] colour). Blood and bug juice take their colours from there only.");

    /// <summary>Into the frame block, each frame: worked out again only when the look changes (nothing allocated per frame).</summary>
    public static void Fill(ref FrameConstants c, BattleData.PlanetLook k)
    {
        LiquidColours v;
        lock (Gate) { if (!ReferenceEquals(k, _last)) { _cached = From(k); _last = k; } v = _cached; }
        c.LookBlood = v.Blood; c.LookJuice = v.Juice; c.LookBloodDeep = v.BloodDeep; c.LookBloodDry = v.BloodDry; c.LookBloodThrough = v.BloodThrough;
        c.LookJuiceDeep = v.JuiceDeep; c.LookJuiceDry = v.JuiceDry; c.LookJuiceThrough = v.JuiceThrough; c.LookSoakBlood = v.SoakBlood; c.LookSoakJuice = v.SoakJuice; c.LookFilm = v.Film; c.LookPoolBlood = v.PoolBlood; c.LookPoolJuice = v.PoolJuice;
        var salve = k.Salve ?? Game.Value.Salve; c.LookSalve = salve is { Length: 3 } ? new Vector4(salve[0], salve[1], salve[2], MathF.Max(0.1f, k.Salve is null ? Game.Value.SalveFade : k.SalveFade)) : throw Missing("../salve"); // v0.3.1 (v031-medbug): the salve (planet.json look.salve, salveFade), from there only
        if (Gore.GorePart.Level == 0) Plain(ref c, v, k.PlainWet is { Length: 3 } w ? new Vector3(w[0], w[1], w[2]) : new Vector3(0.075f, 0.063f, 0.052f)); // v0.3.1 (v031-melee, plan 07 B.5, Q9): at gore Off the pools are real (they slow feet), so they still show, as dark wet ground
    }

    /// <summary>v0.3.1 (v031-melee): blood and bug juice at gore Off: dark wet earth (planet.json look.plainWet), no red, no purple, no shimmer. Each pool keeps its depth, roughness and murk.</summary>
    private static void Plain(ref FrameConstants c, in LiquidColours v, Vector3 wet)
    {
        static Vector3 Grey(Vector4 a) { var m = (a.X + a.Y + a.Z) / 3; return new Vector3(m, m, m); }
        c.LookBlood = new Vector4(wet, 0); c.LookJuice = new Vector4(wet, 0); c.LookBloodDeep = new Vector4(wet * 0.75f, v.BloodDeep.W); c.LookBloodDry = new Vector4(wet * 1.15f, v.BloodDry.W);
        c.LookBloodThrough = new Vector4(wet, v.BloodThrough.W); c.LookJuiceDeep = new Vector4(wet * 0.75f, v.JuiceDeep.W); c.LookJuiceDry = new Vector4(wet * 1.15f, 0); c.LookJuiceThrough = new Vector4(wet, v.JuiceThrough.W);
        c.LookSoakBlood = new Vector4(wet, v.SoakBlood.W); c.LookSoakJuice = new Vector4(wet, v.SoakJuice.W); c.LookFilm = new Vector4(0, 0, v.Film.Z, v.Film.W);
        c.LookPoolBlood = new Vector4(Grey(v.PoolBlood), v.PoolBlood.W); c.LookPoolJuice = new Vector4(Grey(v.PoolJuice), v.PoolJuice.W);
    }
}
