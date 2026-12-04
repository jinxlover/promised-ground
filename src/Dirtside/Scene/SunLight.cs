using System.Numerics;

namespace Dirtside.Scene;

/// <summary>Open air: the sky that is seen and mirrored, the haze that far things fade into, and cloud shadows.</summary>
/// <param name="Horizon">Radiance just above the horizon.</param>
/// <param name="Haze">Share of light lost a metre, at height 0 (0.0001 = half gone at 7 km).</param>
/// <param name="HazeHeight">Metres up in which the haze thins to a third.</param>
/// <param name="Clouds">How dark cloud shadows are, 0..1.</param>
public sealed record OpenAir(Vector3 Horizon, Vector3 Zenith, float Haze, float HazeHeight, float Clouds)
{
    public static OpenAir Clear => new(new Vector3(2.30f, 2.30f, 2.20f), new Vector3(0.55f, 0.85f, 1.50f), 0.00011f, 420f, 0.50f);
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
    public static SunLight Dirtside => new(FromElevation(24f, new Vector2(-0.55f, -0.83f)), new Vector3(13.5f, 10.9f, 7.4f), new Vector3(1.05f, 1.22f, 1.50f));

    /// <summary>Unit vector toward a sun at this elevation, from the horizontal direction (x, z) toward it.</summary>
    public static Vector3 FromElevation(float elevationDeg, Vector2 towardSunXz)
    {
        var e = elevationDeg * MathF.PI / 180f;
        var h = Vector2.Normalize(towardSunXz) * MathF.Cos(e);
        return new Vector3(h.X, MathF.Sin(e), h.Y);
    }
}
