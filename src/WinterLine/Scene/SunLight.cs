using System.Numerics;

namespace WinterLine.Scene;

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

    /// <summary>Unit vector toward a sun at this elevation, from the horizontal direction (x, z) toward it.</summary>
    public static Vector3 FromElevation(float elevationDeg, Vector2 towardSunXz)
    {
        var e = elevationDeg * MathF.PI / 180f;
        var h = Vector2.Normalize(towardSunXz) * MathF.Cos(e);
        return new Vector3(h.X, MathF.Sin(e), h.Y);
    }
}
