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

    public static IReadOnlyList<VolumeInstance> Build(Func<float, float, float> ground)
    {
        VolumeInstance At(string asset, float x, float z, float yaw, float scale, float start, float speed, bool mirror, int seed) =>
            new(asset, new Vector3(x, ground(x, z) - 0.15f * scale, z), yaw, scale, start, speed, mirror) { Seed = seed };

        return
        [
            At(Blast, HeroXZ.X, HeroXZ.Y, HeroYaw, HeroScale, HeroStart, HeroSpeed, false, 1),
            // Up by the trench bend, a fresh blast (ss1's top-right fireball).
            At(Blast, 13f, -15f, 2.1f, 0.95f, -0.30f, 1.10f, true, 2),
            // Among the trees on the right, cooling to embers.
            At(Blast, 25f, 1f, 5.2f, 0.72f, -0.95f, 1.15f, true, 3),
            // Near the bottom, just bursting.
            At(Blast, 11f, 21f, 3.3f, 0.6f, -0.12f, 1.30f, false, 4),
            // Old dark column by the tank at the upper left.
            At(Blast, -21f, -13f, 4.0f, 0.8f, -2.55f, 1.0f, false, 5),
            // White smoke: a cloud at the top and one drifting low on the right of the field.
            At(Smoke, -3f, -21f, 1.0f, 0.95f, -2.2f, 0.6f, false, 6),
            At(Smoke, 9f, -2f, 2.6f, 0.62f, -3.8f, 0.5f, true, 7),
        ];
    }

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
