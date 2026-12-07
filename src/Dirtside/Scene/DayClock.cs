using System.Numerics;
using Dirtside.Sim.Battle;

namespace Dirtside.Scene;

/// <summary>v0.1.2 (night W1, B4 2): the day's light for one frame, as <see cref="DayClock"/> works it out.</summary>
/// <param name="Light">The light's direction (moved in steps), colour and the sky fill: the sun by day, the moon by night, dark while they change over.</param>
/// <param name="Air">The open air at this hour (before the camera's zoom thins it).</param>
/// <param name="Exposure">The grade's exposure at this hour.</param>
/// <param name="HazeTint">The look's haze tint at this hour (look colour slot hazeTint).</param>
/// <param name="SkyGlow">The look's glow round the light at this hour (slot skyGlow: glow, halo, halo sharpness).</param>
/// <param name="Night">0 day .. 1 full night, from the SUN's height only (the same step as the rules' <see cref="DayTime.Night"/>).</param>
/// <param name="SunHeight">The sun's height (degrees), never the moon's.</param>
/// <param name="Hour">0..24.</param>
/// <param name="Moon">Unit vector toward the moon (moved in steps with the light).</param>
/// <param name="MoonShown">0..1: how much of the moon's disc shows (it fades in over the horizon and with the night).</param>
/// <param name="Stars">0..1: how many stars show.</param>
/// <param name="MoonIsLight">True while the moon is the light.</param>
public readonly record struct DayLight(SunLight Light, OpenAir Air, float Exposure, Vector3 HazeTint, Vector3 SkyGlow, float Night, float SunHeight, float Hour, Vector3 Moon, float MoonShown,
    float Stars, bool MoonIsLight);

/// <summary>
/// v0.1.2 (night W1, B4 2): turns the rules' clock into the picture's light. The time of day is the rules' (<see cref="DayTime"/>, which <c>IWar.DayAt</c> and <c>IWar.Night</c>
/// read too): the tick and planet.json look.day. So the day pauses and speeds with the war, and a loaded war comes back at the same hour. This file only says what that hour
/// looks like: where the sun or the moon stands, the colours from look.day.keys (blended, wrapping at midnight), the exposure, the stars. Pure: no graphics card, nothing kept,
/// nothing allocated; the checks call it.
/// The sun crosses the sky from one side of the map to the other, its noon toward look.sunToward; the moon stands opposite on its own lower arc (look.day.moon.height), up while
/// the sun is down. At dusk the sun's light fades to nothing, the light's direction changes over while it is dark, then the moon's light comes up: never a jump while lit.
/// The direction moves in steps (look.day.step degrees of the day's turn; coarser above 4x speed), so the kept still shadows are redrawn once a step, not every frame.
/// </summary>
public static class DayClock
{
    /// <summary>The light never comes from lower than this (degrees): a light at the horizon would draw shadows across the whole map.</summary>
    public const float LowestLight = 3;

    /// <summary>The day's light at <paramref name="tick"/> (a fraction between ticks is fine). <paramref name="speed"/>: how fast the war runs (1 normal); above 4 the light's
    /// steps grow with it. A look without "day" (or a day of length 0 or less) is noon all war: the look's own sun.</summary>
    public static DayLight At(double tick, BattleData.PlanetLook look, float speed = 1)
    {
        var day = look.Day ?? new BattleData.DayLook(Length: 0);
        if (!double.IsFinite(tick)) tick = 0;
        var toward = new Vector2(look.SunToward[0], look.SunToward[1]); if (!(toward.LengthSquared() > 1e-8f) || !float.IsFinite(toward.X + toward.Y)) toward = new Vector2(-0.55f, -0.83f); toward = Vector2.Normalize(toward);
        var noonSun = V(look.Sun);
        if (!(day.Length > 0))
        {
            var fixedLight = new SunLight(SunLight.FromElevation(Math.Clamp(Finite(look.SunElevation, 24), LowestLight, 89), toward), noonSun, V(look.Sky));
            return new DayLight(fixedLight, OpenAir.From(look), Finite(look.Exposure, 0.68f), V(look.HazeTint), V(look.SkyGlow), 0, Finite(look.SunElevation, 24), 12, -fixedLight.Direction, 0, 0, false);
        }

        // Now: the colours and how dark it is. Stepped: the light's direction.
        var share = (float)DayTime.DayShare(tick, day); var sunUp = DayTime.SunHeight(tick, day); var night = NightOf(sunUp);
        var step = Math.Clamp(Finite(day.Step, 0.25f), 0, 30) * MathF.Max(1, Finite(speed, 1) / 4); var ticksADay = (double)day.Length * Sim.ISimView.TicksPerSecond;
        var stepTicks = step > 0 ? ticksADay * step / 360 : 0; var steppedTick = stepTicks > 1e-9 ? Math.Floor(tick / stepTicks) * stepTicks : tick;
        var stepShare = (float)DayTime.DayShare(steppedTick, day); var stepSun = DayTime.SunHeight(steppedTick, day); var stepMoon = MoonHeight(steppedTick, day);
        var moonUp = MoonHeight(tick, day);

        // Where they stand: the sun's bearing turns with the hour (noon toward sunToward), the moon's opposite.
        var turn = (stepShare - 0.5f) * MathF.Tau; var (s, c) = MathF.SinCos(turn); var sunBearing = new Vector2(toward.X * c - toward.Y * s, toward.X * s + toward.Y * c);
        var sunDir = SunLight.FromElevation(Math.Max(stepSun, LowestLight), sunBearing); var moonDir = SunLight.FromElevation(Math.Max(stepMoon, LowestLight), -sunBearing);
        var moonSeen = SunLight.FromElevation(stepMoon, -sunBearing);

        // Colours from the keys.
        var keys = day.Keys;
        var sunKey = Blend(keys, share, 0, noonSun); var sky = Blend(keys, share, 1, V(look.Sky)); var horizon = Blend(keys, share, 2, V(look.Horizon)); var zenith = Blend(keys, share, 3, V(look.Zenith));
        var haze = Blend(keys, share, 4, V(look.HazeTint)); var glow = Blend(keys, share, 5, V(look.SkyGlow)); var exposure = BlendExposure(keys, share, Finite(look.Exposure, 0.68f));

        // The light: the sun's fades out just under the horizon, the moon's comes up once the night is half fallen. They change over in the dark.
        var moonIsLight = night >= 0.5f; var moon = day.Moon ?? new BattleData.MoonLook();
        Vector3 colour;
        if (!moonIsLight) colour = sunKey * Smooth(-1.5f, 3, sunUp);
        else colour = Colour3(look.Moon, new Vector3(0.75f, 0.8f, 0.9f)) * Math.Clamp(Finite(moon.Strength, 0.025f), 0, 1) * Luminance(noonSun) * Smooth(0.5f, 0.9f, night) * Smooth(-1, 4, moonUp);
        var light = new SunLight(moonIsLight ? moonDir : sunDir, Clean(colour), Clean(sky));
        var air = OpenAir.From(look) with { Horizon = Clean(horizon), Zenith = Clean(zenith) };
        return new DayLight(light, air, exposure, Clean(haze), Clean(glow), night, sunUp, share * 24, moonSeen, Smooth(0.15f, 0.6f, night) * Smooth(-2, 2, moonUp), Smooth(0.35f, 0.95f, night), moonIsLight);
    }

    /// <summary>How dark it is from the sun's height: the rules' own step (<see cref="DayTime"/>), so the picture and the rules agree.</summary>
    public static float NightOf(float sunHeight)
    {
        if (!float.IsFinite(sunHeight)) return 0; var t = Math.Clamp((DayTime.TwilightHigh - sunHeight) / (DayTime.TwilightHigh - DayTime.TwilightLow), 0, 1); return t * t * (3 - 2 * t);
    }

    /// <summary>The moon's height (degrees) at a tick: look.day.moon.height at midnight, 0 at sunset and sunrise, under the horizon by day (the sun's arc turned over).</summary>
    public static float MoonHeight(double tick, BattleData.DayLook day)
    {
        if (!(day.Length > 0)) return -90; var most = Finite(day.Moon?.Height ?? 28, 28); var share = Math.Clamp(Finite(day.Night, 0.3f), 0.02f, 0.98f);
        var edge = -Math.Cos(Math.PI * share); var c = Math.Cos(2 * Math.PI * (DayTime.DayShare(tick, day) - 0.5));
        return (float)(most * (edge - c) / Math.Max(1e-6, 1 + edge));
    }

    // ---- the keys: blended between the two either side of the hour, wrapping at midnight. Nothing allocated.
    private static Vector3 Blend(BattleData.DayKey[]? keys, float share, int what, Vector3 fallback)
    {
        if (keys is null || keys.Length == 0) return fallback; Pair(keys, share, out var a, out var b, out var t);
        return Vector3.Lerp(Of(keys[a], what, fallback), Of(keys[b], what, fallback), t);
    }
    private static float BlendExposure(BattleData.DayKey[]? keys, float share, float fallback)
    {
        if (keys is null || keys.Length == 0) return fallback; Pair(keys, share, out var a, out var b, out var t);
        var e = float.Lerp(Finite(keys[a].Exposure, fallback), Finite(keys[b].Exposure, fallback), t); return Math.Clamp(e, 0.01f, 100);
    }
    /// <summary>The key at or before <paramref name="share"/> (a), the next after it (b), and how far between them (t), wrapping round midnight.</summary>
    private static void Pair(BattleData.DayKey[] keys, float share, out int a, out int b, out float t)
    {
        a = -1; b = -1; int first = 0, last = 0;
        for (var i = 0; i < keys.Length; i++)
        {
            var at = Frac(keys[i].At); if (at < Frac(keys[first].At)) first = i; if (at > Frac(keys[last].At)) last = i;
            if (at <= share && (a < 0 || at > Frac(keys[a].At))) a = i;
            if (at > share && (b < 0 || at < Frac(keys[b].At))) b = i;
        }
        if (a < 0) a = last; if (b < 0) b = first;
        float from = Frac(keys[a].At), to = Frac(keys[b].At), span = to - from; if (span <= 0) span += 1; var into = share - from; if (into < 0) into += 1;
        t = span > 1e-6f ? Math.Clamp(into / span, 0, 1) : 0;
    }
    private static Vector3 Of(BattleData.DayKey k, int what, Vector3 fallback) => what switch
    {
        0 => Colour3(k.Sun, fallback), 1 => Colour3(k.Sky, fallback), 2 => Colour3(k.Horizon, fallback), 3 => Colour3(k.Zenith, fallback), 4 => Colour3(k.HazeTint, fallback), _ => Colour3(k.SkyGlow, fallback),
    };

    private static Vector3 V(float[] a) => new(a[0], a[1], a[2]);
    private static Vector3 Colour3(float[]? a, Vector3 fallback) => a is { Length: >= 3 } ? new Vector3(a[0], a[1], a[2]) : fallback;
    private static Vector3 Clean(Vector3 v) => new(Pos(v.X), Pos(v.Y), Pos(v.Z));
    private static float Pos(float v) => float.IsFinite(v) ? MathF.Max(0, v) : 0;
    private static float Finite(float v, float fallback) => float.IsFinite(v) ? v : fallback;
    private static float Frac(float v) { if (!float.IsFinite(v)) return 0; v -= MathF.Floor(v); return v >= 1 ? 0 : v; }
    private static float Luminance(Vector3 c) => 0.2126f * c.X + 0.7152f * c.Y + 0.0722f * c.Z;
    private static float Smooth(float a, float b, float v) { var t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
}
