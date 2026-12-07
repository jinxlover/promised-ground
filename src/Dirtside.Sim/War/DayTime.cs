namespace Dirtside.Sim.Battle;

/// <summary>
/// v0.1.2 (C0; B10 2, B4 5): the time of day, worked out from the tick and planet.json look.day alone. Pure: no state, nothing allocated, safe from any thread.
/// The day is look.day.length seconds of war time long and begins at look.day.start (a share of the day; 0 midnight, 0.5 noon). The sun climbs to look.day.noonHeight
/// degrees at noon and is under the horizon for look.day.night of the day, its middle at midnight. <see cref="Night"/> is a smooth step from the SUN's height (never the
/// moon's): 0 while the sun is above <see cref="TwilightHigh"/> degrees, 1 below <see cref="TwilightLow"/>. A length of 0 or less means no night at all (noon all war).
/// The rules (night W1, defences W3) and the picture (DayClock, the dial) both ask it, so they never disagree. Outside a war <see cref="IWar.Night"/> is 0.
/// </summary>
public static class DayTime
{
    /// <summary>The sun's height (degrees) from which night begins to fall, and below which it is full night.</summary>
    public const float TwilightHigh = 4, TwilightLow = -8;

    /// <summary>The share of the day (0 midnight .. 1) at a tick. No night (length 0 or less): always the start.</summary>
    public static double DayShare(double tick, BattleData.DayLook day)
    {
        var start = Frac(day.Start); if (!(day.Length > 0) || !double.IsFinite(tick)) return start;
        return Frac(start + tick / ISimView.TicksPerSecond / day.Length);
    }

    /// <summary>The hour (0..24) at a tick.</summary>
    public static float Hour(double tick, BattleData.DayLook day) => (float)(DayShare(tick, day) * 24);

    /// <summary>The sun's height above the horizon (degrees; below 0 under it) at a tick: noonHeight at noon, 0 at sunrise and sunset, lowest at midnight.</summary>
    public static float SunHeight(double tick, BattleData.DayLook day)
    {
        var noon = float.IsFinite(day.NoonHeight) ? day.NoonHeight : 30; if (!(day.Length > 0)) return noon;
        var night = Math.Clamp(float.IsFinite(day.Night) ? day.Night : 0, 0, 0.98f);
        var edge = -Math.Cos(Math.PI * night); // cos of the day angle at sunrise and sunset (night centred on midnight)
        var c = Math.Cos(2 * Math.PI * (DayShare(tick, day) - 0.5)); // 1 at noon, -1 at midnight
        return (float)(noon * (c - edge) / Math.Max(1e-6, 1 - edge));
    }

    /// <summary>How dark it is, 0 day .. 1 full night: a smooth step from the sun's height. No night (length 0 or less): 0.</summary>
    public static float Night(double tick, BattleData.DayLook day)
    {
        if (!(day.Length > 0)) return 0; var h = SunHeight(tick, day); var t = Math.Clamp((TwilightHigh - h) / (TwilightHigh - TwilightLow), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static double Frac(double v) { if (!double.IsFinite(v)) return 0; v -= Math.Floor(v); return v >= 1 ? 0 : v; }
}
