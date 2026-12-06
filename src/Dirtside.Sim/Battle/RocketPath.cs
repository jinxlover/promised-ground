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

    /// <summary>The unit direction for yaw and pitch (radians; yaw 0 is +Z).</summary>
    public static Vector3 Along(float yaw, float pitch) => new(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
}
