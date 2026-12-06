using System.Numerics;

namespace Dirtside.Scene;

/// <summary>Open air: the sky that is seen and mirrored, the haze that far things fade into, and cloud shadows.</summary>
/// <param name="Horizon">Radiance just above the horizon.</param>
/// <param name="Haze">Share of light lost a metre, at height 0 (0.0001 = half gone at 7 km).</param>
/// <param name="HazeHeight">Metres up in which the haze thins to a third.</param>
/// <param name="Clouds">How dark cloud shadows are, 0..1.</param>
public sealed record OpenAir(Vector3 Horizon, Vector3 Zenith, float Haze, float HazeHeight, float Clouds)
{
    /// <summary>The open air of the planet's look (planet.json "look"): the only place it comes from.</summary>
    public static OpenAir From(Dirtside.Sim.Battle.BattleData.PlanetLook k) => new(new Vector3(k.Horizon[0], k.Horizon[1], k.Horizon[2]), new Vector3(k.Zenith[0], k.Zenith[1], k.Zenith[2]), k.Haze, k.HazeHeight, k.Clouds);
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

    /// <summary>The planet's sun and sky fill (planet.json "look"): the only place Dirtside's day comes from.</summary>
    public static SunLight From(Dirtside.Sim.Battle.BattleData.PlanetLook k) => new(FromElevation(k.SunElevation, new Vector2(k.SunToward[0], k.SunToward[1])), new Vector3(k.Sun[0], k.Sun[1], k.Sun[2]), new Vector3(k.Sky[0], k.Sky[1], k.Sky[2]));

    /// <summary>Unit vector toward a sun at this elevation, from the horizontal direction (x, z) toward it.</summary>
    public static Vector3 FromElevation(float elevationDeg, Vector2 towardSunXz)
    {
        var e = elevationDeg * MathF.PI / 180f;
        var h = Vector2.Normalize(towardSunXz) * MathF.Cos(e);
        return new Vector3(h.X, MathF.Sin(e), h.Y);
    }
}
