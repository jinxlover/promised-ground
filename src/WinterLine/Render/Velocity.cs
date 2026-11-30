using System.Numerics;

namespace WinterLine.Render;

/// <summary>
/// The screen-space velocity target (SceneTargets.Velocity): for every pixel covered by something that moves (the
/// skinned soldiers), the offset in pixels from where its surface is now to where it was last frame (previous minus
/// now, unjittered, x right and y down as on screen). Pixels nothing moving covers hold <see cref="None"/>; TAA
/// reprojects those by depth and the camera as before (terrain, scenery, volumes, particles).
/// shaders/skinned_velocity.frag computes the same thing per pixel; this is its CPU reference.
/// </summary>
public static class Velocity
{
    /// <summary>The clear value of the velocity target's x channel: "no moving surface here".</summary>
    public const float None = 30000f;

    /// <summary>Previous minus current screen position (pixels) of a point now at <paramref name="world"/> and last
    /// frame at <paramref name="previousWorld"/>, seen through this and last frame's unjittered view-projection.</summary>
    public static Vector2 ScreenOffset(Vector3 world, Vector3 previousWorld, Matrix4x4 viewProj, Matrix4x4 previousViewProj,
        int width, int height)
    {
        var now = Vector4.Transform(new Vector4(world, 1f), viewProj);
        var before = Vector4.Transform(new Vector4(previousWorld, 1f), previousViewProj);
        var a = new Vector2(now.X / now.W, now.Y / now.W);
        var b = new Vector2(before.X / before.W, before.Y / before.W);
        return (b - a) * 0.5f * new Vector2(width, height);
    }
}
