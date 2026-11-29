using System.Numerics;

namespace WinterLine.Scene;

/// <summary>What the player is doing with the camera this frame, in plain numbers (no window types), so the camera
/// rules can be tested without a GPU or a window.</summary>
/// <param name="PanX">-1 (left, A) .. +1 (right, D) from the keys.</param>
/// <param name="PanY">-1 (down the screen, S) .. +1 (up the screen, W) from the keys.</param>
/// <param name="Rotate">-1 (Q) .. +1 (E).</param>
/// <param name="WheelTicks">Mouse wheel movement since the last frame (positive = away from you = zoom in).</param>
/// <param name="Cursor">Cursor position in window pixels, or null when the cursor is outside the window or the
/// window is not focused (no edge pan then).</param>
/// <param name="WindowSize">Window content size in pixels (edge pan needs it).</param>
public readonly record struct CameraControls(float PanX, float PanY, float Rotate, float WheelTicks, Vector2? Cursor,
    Vector2 WindowSize);

/// <summary>The number keys in the live window: 1 wide, 2 medium, 3 extreme (the three comparison sheets).</summary>
public static class LiveViews
{
    public static readonly string[] Names = ["wide", "medium", "extreme"];

    public static string? ForKey(int number) => number >= 1 && number <= Names.Length ? Names[number - 1] : null;
}

/// <summary>
/// Turns <see cref="CameraControls"/> into camera movement: WASD or the screen edge pans along the ground (speed in
/// view widths, so it feels the same at every zoom), Q/E rotate, the wheel zooms. The focus stays over the detailed
/// 100 x 70 m patch.
/// </summary>
public static class CameraInput
{
    /// <summary>Pan speed: view widths per second.</summary>
    public const float PanViewsPerSecond = 0.6f;
    public const float RotateDegPerSecond = 70f;
    /// <summary>Each wheel tick zooms by this factor (in: divided, out: multiplied).</summary>
    public const float ZoomPerTick = 1.15f;
    /// <summary>The cursor within this many pixels of a window edge pans toward that edge.</summary>
    public const float EdgePixels = 6f;
    /// <summary>The focus stays within these half extents (x, z) of the patch centre (the patch is 100 x 70 m).</summary>
    public static readonly Vector2 FocusLimit = new(45f, 30f);

    /// <summary>Edge-pan direction from the cursor (x right, y up the screen), each -1, 0 or +1.</summary>
    public static Vector2 EdgeDirection(Vector2? cursor, Vector2 windowSize)
    {
        if (cursor is not { } c || windowSize.X < 1f || windowSize.Y < 1f)
            return Vector2.Zero;
        if (c.X < 0f || c.Y < 0f || c.X > windowSize.X || c.Y > windowSize.Y)
            return Vector2.Zero;
        var x = c.X <= EdgePixels ? -1f : c.X >= windowSize.X - 1f - EdgePixels ? 1f : 0f;
        var y = c.Y <= EdgePixels ? 1f : c.Y >= windowSize.Y - 1f - EdgePixels ? -1f : 0f;
        return new Vector2(x, y);
    }

    /// <summary>Moves <paramref name="camera"/> for one frame of <paramref name="seconds"/>.</summary>
    public static void Apply(OrbitCamera camera, in CameraControls controls, float seconds)
    {
        seconds = Math.Clamp(float.IsFinite(seconds) ? seconds : 0f, 0f, 0.1f);

        if (controls.WheelTicks != 0f && float.IsFinite(controls.WheelTicks))
            camera.Zoom(MathF.Pow(ZoomPerTick, -controls.WheelTicks));

        camera.YawDeg = Wrap(camera.YawDeg + Math.Clamp(controls.Rotate, -1f, 1f) * RotateDegPerSecond * seconds);

        var edge = EdgeDirection(controls.Cursor, controls.WindowSize);
        var pan = new Vector2(Math.Clamp(controls.PanX + edge.X, -1f, 1f), Math.Clamp(controls.PanY + edge.Y, -1f, 1f));
        if (pan != Vector2.Zero)
        {
            if (pan.Length() > 1f)
                pan = Vector2.Normalize(pan);
            var right = camera.Right;
            var back = camera.Backward;
            var up = Vector3.Normalize(new Vector3(-back.X, 0f, -back.Z)); // "up the screen": along the ground, away from the camera
            var step = (right * pan.X + up * pan.Y) * camera.ViewWidthMetres * PanViewsPerSecond * seconds;
            var focus = camera.Focus + step;
            camera.Focus = new Vector3(Math.Clamp(focus.X, -FocusLimit.X, FocusLimit.X), focus.Y,
                Math.Clamp(focus.Z, -FocusLimit.Y, FocusLimit.Y));
        }
    }

    private static float Wrap(float degrees)
    {
        degrees %= 360f;
        return degrees < 0f ? degrees + 360f : degrees;
    }
}
