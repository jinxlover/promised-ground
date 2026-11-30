using System.Numerics;

namespace WinterLine.Scene;

/// <summary>
/// The look-test scene's script. The first seven are the approved stage 1 blasts and smoke, kept exactly (named
/// authored cases: same asset, turn, size, start and speed, so a capture at t = 0 is the approved look): a big hero
/// blast at the lower centre-left of the wide view, a second blast up by the trench and trees, smaller and older ones
/// around it, and white smoke clouds. After them the battle goes on through the loop: mortar bombs, an airburst, a
/// grenade, autocannon hits, a delay-fuzed shell, the tank's main gun and its HE round, a smoke grenade, and an RPG
/// that kills the troop carrier, which then burns with ammunition cooking off and a black smoke column.
/// </summary>
public static class LookTestEvents
{
    static TimelineEvent Stage1(string name, string munition, float x, float z, AuthoredPlacement p, float start, int seed) =>
        new(start, EventKind.ShellImpact, new Vector3(x, 0f, z), Vector3.Zero, 1f, seed)
        {
            Name = name, Munition = munition, Authored = p, Life = 90f / 24f / p.Speed,
        };

    static TimelineEvent Shell(float t, Munition m, float x, float z, int seed, Fuze fuze = Fuze.PointDetonating,
        Vector3? dir = null, Surface surface = Surface.SnowOverSoil, string? name = null) =>
        new(t, EventKind.ShellImpact, new Vector3(x, 0f, z), dir ?? Vector3.Zero, 1f, seed)
        {
            Munition = m.Id, Fuze = fuze, Surface = surface, Name = name,
        };

    /// <summary>Where the carrier is hit (time); <see cref="KillAt"/> it catches fire.</summary>
    public const float RpgHitAt = 13.9f, KillAt = 14.3f, TankMainGunAt = 11.0f;
    public static readonly Vector3 RpgFrom = new(-24f, 0.9f, 20f);
    /// <summary>Where the RPG strikes the carrier's side (it stands still there from about 11 s).</summary>
    public static readonly Vector3 CarrierHit = new(-12.4f, 1.2f, 1.5f);
    /// <summary>Launch time: the rocket's real flight time before the hit (boost, coast, sustainer; Rocket.Pg7).</summary>
    public static readonly float RpgLaunchAt = RpgHitAt - Rocket.Pg7.TimeTo(Vector3.Distance(CarrierHit, RpgFrom));
    /// <summary>Two rockets from the trench that miss the vehicles and fly on west, leaving long trails over the field
    /// (as in screenshot 1): launch time, launcher (on the parapet behind the trench, kneeling) and the point aimed at.</summary>
    public static readonly (float At, Vector3 From, Vector3 Toward)[] MissedRockets =
    [
        (4.1f, new Vector3(13.4f, 0.9f, 4.2f), new Vector3(-21f, 4.8f, 8.5f)),   // at the carrier: high over its roof
        (8.6f, new Vector3(9.0f, 0.9f, -10.6f), new Vector3(-18f, 0.9f, -16.8f)),  // at the tank: wide past its nose
    ];
    public static readonly Vector2 TankTarget = new(1.8f, -16.5f);

    public static IEnumerable<TimelineEvent> All()
    {
        var b = LookTestBlasts.Blast;
        var s = LookTestBlasts.Smoke;
        var h = LookTestBlasts.HeroXZ;
        // The approved stage 1 set (do not change: the t = 0 still is the approved look).
        yield return Stage1("hero", Munitions.Howitzer155.Id, h.X, h.Y,
            new(b, LookTestBlasts.HeroYaw, LookTestBlasts.HeroScale, LookTestBlasts.HeroSpeed, false), LookTestBlasts.HeroStart, 1);
        yield return Stage1("trench_bend", Munitions.Howitzer155.Id, 13f, -15f, new(b, 2.1f, 0.95f, 1.10f, true), -0.30f, 2);
        yield return Stage1("trees_embers", Munitions.Howitzer155.Id, 25f, 1f, new(b, 5.2f, 0.72f, 1.15f, true), -0.95f, 3);
        yield return Stage1("bottom_burst", Munitions.TankHe.Id, 11f, 21f, new(b, 3.3f, 0.6f, 1.30f, false), -0.12f, 4);
        // No crater: it would reach under the tank's tail (its tracks must stay bedded on the rutted snow).
        yield return Stage1("tank_column", Munitions.Howitzer155.Id, -21f, -13f, new(b, 4.0f, 0.8f, 1.0f, false, Crater: false), -2.55f, 5);
        yield return Stage1("smoke_top", Munitions.Smoke81.Id, -3f, -21f, new(s, 1.0f, 0.95f, 0.6f, false, Crater: false), -2.2f, 6);
        yield return Stage1("smoke_right", Munitions.Smoke81.Id, 9f, -2f, new(s, 2.6f, 0.62f, 0.5f, true, Crater: false), -3.8f, 7);

        // The battle goes on (steep mortar fire, a gun line to the west for flat fire).
        yield return Shell(3.0f, Munitions.Mortar81, 4f, 15f, 21);
        yield return Shell(3.7f, Munitions.Mortar81, 7.5f, 18f, 22);
        yield return Shell(5.4f, Munitions.Howitzer155, 18f, -5f, 23, Fuze.Airburst, new Vector3(-0.6f, -0.8f, 0f));
        yield return Shell(6.8f, Munitions.Grenade, -1.5f, -11f, 24);
        for (var i = 0; i < 4; i++)
            yield return Shell(8.0f + 0.13f * i, Munitions.Autocannon30, 19f + 1.6f * i, 9f - 0.7f * i, 30 + i,
                dir: new Vector3(-1f, -0.15f, 0.2f));
        yield return Shell(9.5f, Munitions.Howitzer155, 28f, -14f, 25, Fuze.Delay, new Vector3(0.5f, -0.86f, 0f));
        // The tank's main gun: muzzle blast at the barrel, the HE round lands along the trench to the north.
        yield return new TimelineEvent(TankMainGunAt, EventKind.TankFire, Vector3.Zero, Vector3.Zero, 1f, 26) { Attach = "tank.muzzle", Munition = Munitions.TankHe.Id };
        yield return Shell(TankMainGunAt + 0.15f, Munitions.TankHe, TankTarget.X, TankTarget.Y, 27, dir: new Vector3(1f, -0.06f, -0.16f));
        yield return new TimelineEvent(12.5f, EventKind.SmokeGrenade, new Vector3(-14f, 0f, -5f), Vector3.Zero, 1f, 28)
        { Munition = Munitions.SmokeGrenade.Id, Life = 11f };
        // An RPG from the south-west kills the carrier (stopped since ~11 s); it burns to the end of the loop.
        var flight = Vector3.Normalize(CarrierHit - RpgFrom);
        for (var i = 0; i < MissedRockets.Length; i++)
        {
            var (at, from, toward) = MissedRockets[i];
            yield return new TimelineEvent(at, EventKind.RocketLaunch, from, Vector3.Normalize(toward - from), 1f, 47 + i)
            { Munition = Munitions.Rpg.Id, Name = $"rpg_miss_{i + 1}" };
        }
        yield return new TimelineEvent(RpgLaunchAt, EventKind.RocketLaunch, RpgFrom, flight, 1f, 40) { Munition = Munitions.Rpg.Id };
        yield return new TimelineEvent(RpgHitAt, EventKind.ShellImpact, new Vector3(0f, 1.3f, 0f), flight, 1f, 41)
        { Munition = Munitions.Rpg.Id, Surface = Surface.VehicleHull, Attach = "carrier", Name = "rpg_hit" };
        yield return new TimelineEvent(KillAt, EventKind.VehicleKill, new Vector3(0f, 0.8f, 0f), Vector3.Zero, 1f, 42)
        { Munition = Munitions.FuelFire.Id, Attach = "carrier", Name = "carrier_kill" };
        yield return Shell(16.6f, Munitions.Mortar81, -4f, 21f, 43);
        yield return Shell(19.0f, Munitions.Mine, 31f, -8f, 44, Fuze.Delay);
        yield return Shell(21.2f, Munitions.Howitzer155, 22f, 15f, 45, dir: new Vector3(0.6f, -0.8f, 0f));
        yield return Shell(23.6f, Munitions.Mortar81, 14f, -20f, 46);
    }
}

/// <summary>Stage 1 names and the hero blast's placement (soldiers and cameras refer to it).</summary>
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

    /// <summary>Radius of the scorched crater a stage 1 ground blast of this scale leaves (metres).</summary>
    public static float CraterRadius(float scale) => 1.6f * scale;

    private static IEnumerable<TimelineEvent> Dug(Timeline timeline) =>
        timeline.Events.Where(e => e.Authored is { Crater: true } a && a.Asset == Blast);

    /// <summary>
    /// Digs the stage 1 craters (the approved ground; task 7 makes craters appear when their shell lands). Call it on
    /// the terrain before the scenery and units are placed.
    /// </summary>
    public static void DigCraters(Terrain terrain)
    {
        foreach (var e in Dug(Timeline.Default()))
            terrain.AddCrater(new Vector2(e.Position.X, e.Position.Z), CraterRadius(e.Authored!.Scale));
    }

    /// <summary>Ground positions (x, z) of the blasts that dig a crater.</summary>
    public static IEnumerable<Vector2> CraterCentres => Dug(Timeline.Default()).Select(e => new Vector2(e.Position.X, e.Position.Z));

    /// <summary>The approved stage 1 blasts and smoke (the named authored events), placed as before.</summary>
    public static IReadOnlyList<VolumeInstance> Build(Func<float, float, float> ground)
    {
        var t = Timeline.Default();
        return Impacts.Build(t.With(t.Events.Where(e => e.Authored is not null)), ground, _ => 90f / 24f, debris: false).Volumes;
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
