using System.Numerics;

namespace Dirtside.Scene;

/// <summary>Open air: the sky that is seen and mirrored, the haze that far things fade into, and cloud shadows.</summary>
/// <param name="Horizon">Radiance just above the horizon.</param>
/// <param name="Haze">Share of light lost a metre, at height 0 (0.0001 = half gone at 7 km).</param>
/// <param name="HazeHeight">Metres up in which the haze thins to a third.</param>
/// <param name="Clouds">How dark cloud shadows are, 0..1.</param>
public sealed record OpenAir(Vector3 Horizon, Vector3 Zenith, float Haze, float HazeHeight, float Clouds)
{
    public static OpenAir Clear => new(new Vector3(1.45f, 1.60f, 1.78f), new Vector3(0.46f, 0.72f, 1.20f), 0.00007f, 420f, 0.50f);
    /// <summary>The open air of planet.json "look" (Build 5); its defaults are <see cref="Clear"/>.</summary>
    public static OpenAir From(Dirtside.Sim.Battle.BattleData.PlanetLook k) => new(new Vector3(k.HorizonOr[0], k.HorizonOr[1], k.HorizonOr[2]), new Vector3(k.ZenithOr[0], k.ZenithOr[1], k.ZenithOr[2]), k.Haze, k.HazeHeight, k.Clouds);
}

/// <summary>
/// The sun and the sky fill. <see cref="Direction"/> points toward the sun (unit length). Colours are linear
/// radiance-like values in the renderer's own scale; the grade's exposure maps lit snow to near white.
/// </summary>
public readonly record struct SunLight(Vector3 Direction, Vector3 Colour, Vector3 SkyColour)
{
    public const float LookTestElevationDeg = 18f;

    /// <summary>
    /// Low warm winter sun, 18 degrees up, from the far upper left of the default view, so long shadows fall
    /// toward the lower right of the screen (as in screenshot 1); a cool blue sky fills the shadows.
    /// </summary>
    public static SunLight LookTest => new(
        FromElevation(LookTestElevationDeg, new Vector2(-0.55f, -0.83f)),
        new Vector3(7.0f, 6.4f, 5.4f),
        new Vector3(0.56f, 0.68f, 1.08f));

    /// <summary>Dirtside's day: a warm sun 24 degrees up, from the same side as ever, and cool clear sky.</summary>
    public static SunLight Dirtside => new(FromElevation(24f, new Vector2(-0.55f, -0.83f)), new Vector3(15.2f, 12.1f, 8.1f), new Vector3(2.20f, 2.46f, 2.92f));

    /// <summary>The sun of planet.json "look" (Build 5); its defaults are <see cref="Dirtside"/>.</summary>
    public static SunLight From(Dirtside.Sim.Battle.BattleData.PlanetLook k) => new(FromElevation(k.SunElevation, new Vector2(k.SunTowardOr[0], k.SunTowardOr[1])), new Vector3(k.SunOr[0], k.SunOr[1], k.SunOr[2]), new Vector3(k.SkyOr[0], k.SkyOr[1], k.SkyOr[2]));

    /// <summary>Unit vector toward a sun at this elevation, from the horizontal direction (x, z) toward it.</summary>
    public static Vector3 FromElevation(float elevationDeg, Vector2 towardSunXz)
    {
        var e = elevationDeg * MathF.PI / 180f;
        var h = Vector2.Normalize(towardSunXz) * MathF.Cos(e);
        return new Vector3(h.X, MathF.Sin(e), h.Y);
    }
}
