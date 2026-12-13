using System.Numerics;

namespace Dirtside.Render;

/// <summary>
/// v0.3.10 (v0310-picture, issue 89; docs/v0310/20-aircraft-plan.md 2.2): the air thrown down by the fans of the four aircraft nearest the middle of the view, for the grass and the glowing plants (lighting.glsl craftWind,
/// ground_common.glsl craftWash). Each: x, z in the picture, one over how far it reaches (1/m), how strong (0..1); the strongest first is not needed, but an empty one ends the list. Filled each frame by Flight/AirPart.Wash.cs,
/// read by the renderer. The picture only. Nothing allocated.
/// </summary>
public static class CraftWind
{
    public const int Most = 4;
    private static readonly Vector4[] Now = new Vector4[Most]; private static int _n;

    public static void Clear() { _n = 0; }
    /// <summary>One more; with four there, instead of the one farther from <paramref name="middle"/> than this.</summary>
    public static void Add(Vector3 at, float reach, float strong, Vector3 middle)
    {
        if (strong <= 0.01f || reach <= 0) return; var k = _n; if (k == Most) { var far = Off(new Vector4(at.X, at.Z, 0, 0), middle); k = -1; for (var i = 0; i < Most; i++) if (Off(Now[i], middle) is var off && off > far) { far = off; k = i; } if (k < 0) return; } else _n++;
        Now[k] = new Vector4(at.X, at.Z, 1 / reach, MathF.Min(1, strong));
    }
    private static float Off(Vector4 w, Vector3 middle) => (w.X - middle.X) * (w.X - middle.X) + (w.Y - middle.Z) * (w.Y - middle.Z);

    public static void Into(ref FrameConstants c) { c.CraftWind0 = At(0); c.CraftWind1 = At(1); c.CraftWind2 = At(2); c.CraftWind3 = At(3); }
    private static Vector4 At(int i) => i < _n ? Now[i] : default;
}
