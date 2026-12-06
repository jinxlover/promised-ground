using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>
/// A rocket's motor (PG-7V class; weapons.json launcher "rocket"): the launch charge throws it out of the tube at <see cref="Boost"/> m/s; it coasts <see cref="Coast"/> metres
/// without smoke, then the sustainer burns for <see cref="Burn"/> seconds, speeding it up evenly to <see cref="Sustain"/> m/s and laying the smoke trail; after that it flies on
/// unpowered until it strikes or bursts in the air after <see cref="MaxSeconds"/>. Moved down from the look test's Scene/TrailEmitter.cs (Build 4, N-rockets.md 4.1), so rules
/// and picture share one copy of the maths.
/// </summary>
public readonly record struct RocketMotor(float Boost, float Coast, float Sustain, float Burn, float MaxSeconds)
{
    public static readonly RocketMotor Pg7 = new(115f, 11f, 295f, 0.4f, 4.5f);

    public float CoastSeconds => Coast / MathF.Max(0.01f, Boost);
    public float Acceleration => Burn <= 0 ? 0 : (Sustain - Boost) / Burn;
    /// <summary>Distance flown when the sustainer burns out (m).</summary>
    public float BurnEndMetres => Coast + 0.5f * (Boost + Sustain) * Burn;

    /// <summary>Distance flown along the line after <paramref name="t"/> seconds.</summary>
    public float DistanceAt(float t)
    {
        if (t <= 0f) return 0f;
        if (t <= CoastSeconds) return Boost * t;
        var b = MathF.Min(t - CoastSeconds, Burn); var s = Coast + Boost * b + 0.5f * Acceleration * b * b;
        return t - CoastSeconds > Burn ? s + Sustain * (t - CoastSeconds - Burn) : s;
    }

    /// <summary>Speed along the line at <paramref name="t"/>.</summary>
    public float SpeedAt(float t) => t <= CoastSeconds ? Boost : Boost + Acceleration * MathF.Min(t - CoastSeconds, Burn);

    /// <summary>Seconds to fly <paramref name="metres"/> along the line (the inverse of <see cref="DistanceAt"/>).</summary>
    public float TimeTo(float metres)
    {
        if (metres <= Coast) return metres / MathF.Max(0.01f, Boost);
        if (metres <= BurnEndMetres && Acceleration > 0)
        {
            var a = Acceleration; var b = (-Boost + MathF.Sqrt(Boost * Boost + 2f * a * (metres - Coast))) / a; // Coast + v0 b + a b^2 / 2 = metres
            return CoastSeconds + b;
        }
        return CoastSeconds + Burn + (metres - BurnEndMetres) / MathF.Max(0.01f, Sustain);
    }

    public float MaxMetres => DistanceAt(MaxSeconds);

    /// <summary>The motor from the rules' numbers (weapons.json launcher "rocket").</summary>
    public static RocketMotor Of(BattleData.RocketData? r) => r is null ? Pg7 : new(r.Boost, r.Coast, r.Sustain, r.Burn, r.MaxSeconds);
}

/// <summary>
/// Where a flying rocket is: it leaves <c>From</c> along the unit direction <c>Dir</c> (the tube's, already raised by the gunner) and gravity (8.83 m/s2) pulls it down:
/// <c>From + Dir * DistanceAt(t) - (0, g t^2 / 2, 0)</c>. The rules step a rocket with this and nothing else, and the picture draws it with this and the Shot happening (W = 2:
/// To is the tube's mouth, From is Dir), so the drawn missile meets the blast. The gunner raises his aim by <see cref="Raise"/> so it comes back onto the line at the target.
/// </summary>
public static class RocketPath
{
    /// <summary>Where the rocket is <paramref name="t"/> seconds after it left <paramref name="from"/> along <paramref name="dir"/>.</summary>
    public static Vector3 At(in RocketMotor m, Vector3 from, Vector3 dir, float t) => from + dir * m.DistanceAt(t) - new Vector3(0, 0.5f * global::Dirtside.Sim.Planet.Gravity * t * t, 0);

    /// <summary>How much higher than the straight line (radians) the tube must point for the rocket to come back onto it <paramref name="metres"/> away.</summary>
    public static float Raise(in RocketMotor m, float metres)
    {
        if (metres <= 0) return 0; var t = m.TimeTo(metres); return MathF.Asin(Math.Clamp(0.5f * global::Dirtside.Sim.Planet.Gravity * t * t / metres, 0, 0.9f));
    }

    /// <summary>Build 5 (the Sower): the height above the rack (m) at which a rocket raised by <paramref name="pitch"/> passes <paramref name="metres"/> away along the ground; NaN past its time aloft.</summary>
    public static float HeightAt(in RocketMotor m, float pitch, float metres)
    {
        var c = MathF.Cos(pitch); if (c < 1e-3f) return float.NaN; var along = metres / c; var t = m.TimeTo(along); if (t > m.MaxSeconds) return float.NaN;
        return MathF.Sin(pitch) * along - 0.5f * global::Dirtside.Sim.Planet.Gravity * t * t;
    }

    /// <summary>Build 5 (the Sower): the rack's elevation (radians, between <paramref name="least"/> and <paramref name="most"/>) that brings the rocket down <paramref name="metres"/> away
    /// along the ground and <paramref name="rise"/> metres above the rack (the low arc). Below least it lands further (least is returned); out of reach, most. Bisection, nothing allocated.</summary>
    public static float Elevation(in RocketMotor m, float metres, float rise, float least, float most)
    {
        if (metres <= 0.5f) return least; static bool Over(in RocketMotor m, float p, float metres, float rise) { var h = HeightAt(m, p, metres); return float.IsFinite(h) && h >= rise; }
        if (Over(m, least, metres, rise)) return least; float a = least, b = float.NaN; const int Steps = 24; // up from least: the first elevation that carries it there is just past the low arc
        for (var k = 1; k <= Steps && float.IsNaN(b); k++) { var p = least + (most - least) * k / Steps; if (Over(m, p, metres, rise)) b = p; else a = p; }
        if (float.IsNaN(b)) return most;
        for (var k = 0; k < 18; k++) { var mid = (a + b) / 2; if (Over(m, mid, metres, rise)) b = mid; else a = mid; }
        return (a + b) / 2;
    }

    /// <summary>Build 5 (the Sower): how far along the ground (m) a rocket raised by <paramref name="pitch"/> comes down to <paramref name="rise"/> metres above the rack, on its way down;
    /// at most <paramref name="most"/>. Bisection, nothing allocated.</summary>
    public static float Range(in RocketMotor m, float pitch, float rise, float most)
    {
        static bool Above(in RocketMotor m, float p, float d, float rise) { var h = HeightAt(m, p, d); return float.IsFinite(h) && h >= rise; }
        if (Above(m, pitch, most, rise)) return most; float a = -1, b = most; const int Steps = 32; // from far to near: the first place it is still above is just before it comes down
        for (var k = Steps - 1; k >= 1 && a < 0; k--) { var d = most * k / Steps; if (Above(m, pitch, d, rise)) { a = d; b = most * (k + 1) / Steps; } }
        if (a < 0) return 1;
        for (var k = 0; k < 20; k++) { var mid = (a + b) / 2; if (Above(m, pitch, mid, rise)) a = mid; else b = mid; }
        return (a + b) / 2;
    }

    /// <summary>The unit direction for yaw and pitch (radians; yaw 0 is +Z).</summary>
    public static Vector3 Along(float yaw, float pitch) => new(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
}
