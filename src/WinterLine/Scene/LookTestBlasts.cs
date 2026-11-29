using System.Numerics;

namespace WinterLine.Scene;

/// <summary>
/// Explosions and smoke for the look test, placed after screenshot 1: a big hero blast at the lower centre-left of the
/// wide view, a second blast up by the trench and trees, smaller and older ones around it, and white smoke clouds.
/// The two baked assets are reused with different yaw, mirror, scale, start and speed so no copy reads as a clone.
/// Times are scene seconds; the default capture time 0 shows the hero blast 0.42 s into its sequence: a white-hot core,
/// orange fire showing between dark lumps and dirt sprays still flying.
/// </summary>
public static class LookTestBlasts
{
    public const string Blast = "blast_ground";
    public const string Smoke = "smoke_white";

    /// <summary>The hero blast's ground position (x, z) and its timing.</summary>
    public static readonly Vector2 HeroXZ = new(-9f, 9f);
    public const float HeroScale = 1.25f;
    public const float HeroYaw = 0.4f;
    public const float HeroStart = -0.6f;
    public const float HeroSpeed = 0.7f;

    private readonly record struct Spec(string Asset, float X, float Z, float Yaw, float Scale, float Start, float Speed, bool Mirror, int Seed, bool Crater = true);

    private static readonly Spec[] Specs =
    [
        new(Blast, HeroXZ.X, HeroXZ.Y, HeroYaw, HeroScale, HeroStart, HeroSpeed, false, 1),
        // Up by the trench bend, a fresh blast (ss1's top-right fireball).
        new(Blast, 13f, -15f, 2.1f, 0.95f, -0.30f, 1.10f, true, 2),
        // Among the trees on the right, cooling to embers.
        new(Blast, 25f, 1f, 5.2f, 0.72f, -0.95f, 1.15f, true, 3),
        // Near the bottom, just bursting.
        new(Blast, 11f, 21f, 3.3f, 0.6f, -0.12f, 1.30f, false, 4),
        // Old dark column by the tank at the upper left.
        // No crater: it would reach under the tank's tail (its tracks must stay bedded on the rutted snow).
        new(Blast, -21f, -13f, 4.0f, 0.8f, -2.55f, 1.0f, false, 5, Crater: false),
        // White smoke: a cloud at the top and one drifting low on the right of the field.
        new(Smoke, -3f, -21f, 1.0f, 0.95f, -2.2f, 0.6f, false, 6),
        new(Smoke, 9f, -2f, 2.6f, 0.62f, -3.8f, 0.5f, true, 7),
    ];

    /// <summary>Radius of the scorched crater a ground blast of this scale leaves (metres).</summary>
    public static float CraterRadius(float scale) => 1.6f * scale;

    /// <summary>
    /// Digs a crater under every ground blast (not under white smoke, nor the old column at the tank's tail). Call it on the terrain before the scenery and
    /// units are placed and before <see cref="Build"/>, so everything stands on the ground that is drawn.
    /// </summary>
    public static void DigCraters(Terrain terrain)
    {
        foreach (var s in Specs.Where(HasCrater))
            terrain.AddCrater(new Vector2(s.X, s.Z), CraterRadius(s.Scale));
    }

    private static bool HasCrater(Spec s) => s.Asset == Blast && s.Crater;

    /// <summary>Ground positions (x, z) of the blasts that dig a crater.</summary>
    public static IEnumerable<Vector2> CraterCentres => Specs.Where(HasCrater).Select(s => new Vector2(s.X, s.Z));

    public static IReadOnlyList<VolumeInstance> Build(Func<float, float, float> ground) =>
        Specs.Select(s => new VolumeInstance(s.Asset, new Vector3(s.X, ground(s.X, s.Z) - 0.15f * s.Scale, s.Z), s.Yaw,
            s.Scale, s.Start, s.Speed, s.Mirror) { Seed = s.Seed }).ToList();

    /// <summary>The timing test scene: <paramref name="count"/> hero-sized blasts on a grid, all burning at once.</summary>
    public static IReadOnlyList<VolumeInstance> Bench(Func<float, float, float> ground, int count)
    {
        var list = new List<VolumeInstance>();
        for (var i = 0; i < count; i++)
        {
            var x = -24f + (i % 4) * 16f;
            var z = -10f + (i / 4) * 18f - (i % 2) * 4f;
            list.Add(new VolumeInstance(Blast, new Vector3(x, ground(x, z) - 0.2f, z), i * 0.83f, 1.1f, -0.5f - 0.04f * i, 1f, i % 2 == 1)
            { Seed = 11 + i });
        }
        return list;
    }

    /// <summary>World position of the hero box's +X face centre at height <paramref name="y"/> (for the edge-on view).</summary>
    public static Vector3 HeroSide(float boxHalfWidth, float y)
    {
        var dir = Vector3.Transform(Vector3.UnitX, Matrix4x4.CreateRotationY(HeroYaw));
        return new Vector3(HeroXZ.X, y, HeroXZ.Y) + dir * boxHalfWidth * HeroScale;
    }
}
