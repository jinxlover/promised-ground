using System.Numerics;

namespace WinterLine.Scene;

/// <summary>
/// A rocket's motor (public figures for the PG-7V class; task 8 report): the launch charge throws it out of the tube at
/// <see cref="BoostSpeed"/>; it coasts <see cref="CoastMetres"/> without smoke, then the sustainer burns for
/// <see cref="BurnSeconds"/>, speeding it up evenly to <see cref="SustainSpeed"/> and laying the smoke trail; after
/// that it flies on unpowered (no trail) until it strikes or self-destructs after <see cref="MaxSeconds"/>.
/// </summary>
public sealed record Rocket(float BoostSpeed, float CoastMetres, float SustainSpeed, float BurnSeconds, float MaxSeconds)
{
    public static readonly Rocket Pg7 = new(115f, 11f, 295f, 0.4f, 4.5f);

    public float CoastSeconds => CoastMetres / BoostSpeed;
    public float Acceleration => (SustainSpeed - BoostSpeed) / BurnSeconds;
    /// <summary>Distance flown when the sustainer burns out (m).</summary>
    public float BurnEndMetres => CoastMetres + 0.5f * (BoostSpeed + SustainSpeed) * BurnSeconds;

    /// <summary>Distance flown along the line after <paramref name="t"/> seconds.</summary>
    public float DistanceAt(float t)
    {
        if (t <= 0f)
            return 0f;
        if (t <= CoastSeconds)
            return BoostSpeed * t;
        var b = MathF.Min(t - CoastSeconds, BurnSeconds);
        var s = CoastMetres + BoostSpeed * b + 0.5f * Acceleration * b * b;
        return t - CoastSeconds > BurnSeconds ? s + SustainSpeed * (t - CoastSeconds - BurnSeconds) : s;
    }

    /// <summary>Speed along the line at <paramref name="t"/>.</summary>
    public float SpeedAt(float t) =>
        t <= CoastSeconds ? BoostSpeed : BoostSpeed + Acceleration * MathF.Min(t - CoastSeconds, BurnSeconds);

    /// <summary>Seconds to fly <paramref name="metres"/> along the line (inverse of <see cref="DistanceAt"/>).</summary>
    public float TimeTo(float metres)
    {
        if (metres <= CoastMetres)
            return metres / BoostSpeed;
        if (metres <= BurnEndMetres)
        {
            // CoastMetres + v0 b + a b^2 / 2 = metres
            var a = Acceleration;
            var b = (-BoostSpeed + MathF.Sqrt(BoostSpeed * BoostSpeed + 2f * a * (metres - CoastMetres))) / a;
            return CoastSeconds + b;
        }
        return CoastSeconds + BurnSeconds + (metres - BurnEndMetres) / SustainSpeed;
    }

    public float MaxMetres => DistanceAt(MaxSeconds);
}

/// <summary>
/// One rocket's flight: launched at <see cref="LaunchTime"/> from <see cref="From"/> toward <see cref="Aim"/> (unit), flying
/// <see cref="Range"/> metres along that line to where it strikes (<see cref="Hits"/>) or self-destructs. The flight is
/// an arc: it was aimed above the line by just enough for gravity to bring it back onto it at the end.
/// </summary>
public sealed record Trail(float LaunchTime, Vector3 From, Vector3 Aim, float Range, bool Hits, int Seed, Rocket Rocket)
{
    /// <summary>Distance at which the arc comes back onto the line (the range the gunner aimed for): the strike for a
    /// hit; for a miss the target it passed, after which it drops below the line.</summary>
    public float ArcMetres { get; init; } = Range;
    /// <summary>Seconds from launch to the end of the flight.</summary>
    public float FlightSeconds => Rocket.TimeTo(Range);
    public Vector3 End => From + Aim * Range;
}

/// <summary>One puff of a trail at a time: centre, radius (m), opacity (0..1), its age (s) and a 0..1 variation.</summary>
public readonly record struct TrailPoint(Vector3 Position, float Radius, float Opacity, float Age, float Variation);

/// <summary>
/// Rocket trails as pure functions of time (task 8): the head follows the arc; the sustainer leaves a puff every
/// <see cref="Spacing"/> metres while it burns; each puff drifts on the wind, rises a little, widens and thins with age,
/// and curls as the slow eddies along the trail grow, until it is gone after <see cref="SmokeLife"/>. Nothing exists
/// before the launch. The launch also throws a backblast cloud out of the back of the tube.
/// </summary>
public static class TrailEmitter
{
    public const float Spacing = 0.25f, SmokeLife = 10f, BackblastLife = 5.5f;
    /// <summary>The range a missing rocket was aimed for (it passes its target at about this distance).</summary>
    public const float MissArcMetres = 45f;
    /// <summary>The scene's wind at trail height (m/s), toward +X as in the baked smoke.</summary>
    public static readonly Vector3 Wind = new(0.75f, 0f, 0.22f);

    private static float Hash(int a, int b)
    {
        var h = (uint)a * 2654435761u ^ (uint)b * 40503u;
        h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12;
        return (h & 0xffffff) / 16777216f;
    }

    /// <summary>Where the rocket is <paramref name="age"/> seconds after launch (held at the ends of its flight).</summary>
    public static Vector3 PositionAt(Trail trail, float age)
    {
        var t = Math.Clamp(age, 0f, trail.FlightSeconds);
        // Aimed high by g T^2 / 8 at the middle of the aimed range: gravity brings it back onto the line there.
        var lift = 0.5f * Emitters.Gravity * t * (trail.Rocket.TimeTo(trail.ArcMetres) - t);
        return trail.From + trail.Aim * trail.Rocket.DistanceAt(t) + new Vector3(0f, lift, 0f);
    }

    /// <summary>Whether the rocket is in flight (launched and not yet ended) at scene <paramref name="time"/>.</summary>
    public static bool InFlight(Trail trail, float time) => time >= trail.LaunchTime && time < trail.LaunchTime + trail.FlightSeconds;

    /// <summary>Whether the sustainer is burning at scene <paramref name="time"/>.</summary>
    public static bool Burning(Trail trail, float time)
    {
        var age = time - trail.LaunchTime;
        return age >= trail.Rocket.CoastSeconds && age < MathF.Min(trail.Rocket.CoastSeconds + trail.Rocket.BurnSeconds, trail.FlightSeconds);
    }

    /// <summary>Every visible puff of the trail at scene <paramref name="time"/> (closed form; empty before the launch).</summary>
    public static TrailPoint[] PointsAt(Trail trail, float time)
    {
        var age = time - trail.LaunchTime;
        if (!(age > 0f))
            return [];
        var list = new List<TrailPoint>();
        var r = trail.Rocket;
        var last = MathF.Min(r.BurnEndMetres, trail.Range);
        var count = (int)MathF.Floor((last - r.CoastMetres) / Spacing);
        var phase = Hash(trail.Seed, 1) * MathF.Tau;
        for (var i = 0; i <= count; i++)
        {
            var s = r.CoastMetres + i * Spacing;
            var born = r.TimeTo(s);
            var a = age - born;
            if (a < 0f)
                break; // the head has not got there yet
            if (a >= SmokeLife)
                continue;
            var k = trail.Seed * 4096 + i;
            var v = Hash(k, 2);
            var start = PositionAt(trail, born);
            // Thrown out of the nozzle a little, then slowed: lumpy, never a perfect line.
            var jitter = new Vector3(Hash(k, 3) - 0.5f, Hash(k, 4) - 0.5f, Hash(k, 5) - 0.5f) * (0.35f * (1f - MathF.Exp(-a * 4f)));
            // Eddies along the trail grow with age: it bends into slow curls (about 18 m and 60 m long) with smaller
            // kinks on them, instead of staying a straight rod.
            var curl = 1 - MathF.Exp(-a / 2.8f);
            var eddy = (new Vector3(
                            MathF.Sin(s * 0.35f + phase + 0.2f * a),
                            0.5f * MathF.Sin(s * 0.29f + 2.1f * phase + 0.15f * a),
                            MathF.Cos(s * 0.33f + 0.5f * phase - 0.18f * a)) * 1.1f
                        + new Vector3(MathF.Sin(s * 0.105f + 1.7f * phase), 0f, MathF.Cos(s * 0.083f + phase)) * 1.4f
                        + new Vector3(MathF.Sin(s * 0.9f + 3.1f * phase), MathF.Sin(s * 1.1f + phase), MathF.Cos(s * 0.8f)) * 0.25f) * curl;
            var drift = Wind * a + new Vector3(0f, 0.16f * a, 0f);
            // Lumpy: puffs of uneven size, gathered in beads along the trail (the motor's smoke comes in gusts).
            var bead = 0.5f + 0.5f * MathF.Sin(s * 1.7f + 4f * phase + 2.3f * MathF.Sin(s * 0.45f));
            var radius = (0.26f + 0.16f * v + 0.12f * bead) * (1f + 1.5f * (1f - MathF.Exp(-a / 2.5f)) + 0.05f * a);
            var fadeIn = Math.Clamp(a / 0.05f, 0f, 1f);
            var opacity = fadeIn * MathF.Pow(1f - a / SmokeLife, 1.2f) * (0.55f + 0.45f * bead) * (0.75f + 0.25f * Hash(k, 6));
            list.Add(new TrailPoint(start + jitter + eddy + drift, radius, opacity, a, v));
        }
        return list.ToArray();
    }

    /// <summary>The backblast cloud (dust, smoke and snow thrown out of the back of the tube) at scene
    /// <paramref name="time"/>; empty before the launch and after <see cref="BackblastLife"/>.</summary>
    public static TrailPoint[] BackblastAt(Trail trail, float time)
    {
        var age = time - trail.LaunchTime;
        if (!(age > 0f) || age >= BackblastLife)
            return [];
        var back = -trail.Aim;
        var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, back));
        var list = new List<TrailPoint>(40);
        for (var i = 0; i < 40; i++)
        {
            var k = trail.Seed * 977 + i;
            var spread = (Hash(k, 1) - 0.5f) * 1.1f;
            var dir = Vector3.Normalize(back + side * spread + new Vector3(0f, (Hash(k, 2) - 0.25f) * 0.5f, 0f));
            var speed = 6f + 22f * Hash(k, 3);
            const float drag = 3.2f;
            var life = BackblastLife * (0.55f + 0.45f * Hash(k, 4));
            if (age >= life)
                continue;
            var p = trail.From - trail.Aim * 0.7f + dir * speed * ((1f - MathF.Exp(-drag * age)) / drag)
                    + (Wind * 0.8f + new Vector3(0f, 0.25f, 0f)) * age;
            var radius = (0.35f + 0.3f * Hash(k, 5)) * (1f + 3.2f * (1f - MathF.Exp(-age / 0.9f)));
            var opacity = 0.75f * Math.Clamp(age / 0.03f, 0f, 1f) * MathF.Pow(1f - age / life, 1.3f);
            list.Add(new TrailPoint(p, radius, opacity, age, Hash(k, 6)));
        }
        return list.ToArray();
    }

    /// <summary>
    /// The rockets of a timeline: each <see cref="EventKind.RocketLaunch"/> (position on the ground, Y above it; its
    /// direction the aim). It strikes at the first later impact of the same munition along its line; without one it
    /// flies until it self-destructs.
    /// </summary>
    public static IReadOnlyList<Trail> FromTimeline(Timeline timeline, Func<float, Func<float, float, float>> heightAt)
    {
        var list = new List<Trail>();
        foreach (var e in timeline.Events.Where(e => e.Kind == EventKind.RocketLaunch))
        {
            var from = new Vector3(e.Position.X, heightAt(e.Time)(e.Position.X, e.Position.Z) + e.Position.Y, e.Position.Z);
            var aim = Vector3.Normalize(e.Direction);
            Trail? trail = null;
            foreach (var hit in timeline.Events.Where(h => h.Kind == EventKind.ShellImpact && h.Munition == e.Munition && h.Time > e.Time))
            {
                var at = new Vector3(hit.Position.X, heightAt(hit.Time)(hit.Position.X, hit.Position.Z) + hit.Position.Y, hit.Position.Z);
                var line = at - from;
                // Along its line, and when a rocket fired then would get there.
                if (line.Length() < 1f || Vector3.Dot(Vector3.Normalize(line), aim) < 0.97f
                    || MathF.Abs(hit.Time - e.Time - Rocket.Pg7.TimeTo(line.Length())) > 0.15f)
                    continue;
                trail = new Trail(e.Time, from, Vector3.Normalize(line), line.Length(), true, e.Seed, Rocket.Pg7);
                break;
            }
            list.Add(trail ?? new Trail(e.Time, from, aim, Rocket.Pg7.MaxMetres, false, e.Seed, Rocket.Pg7) { ArcMetres = MissArcMetres });
        }
        return list;
    }
}
