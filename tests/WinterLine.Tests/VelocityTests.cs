using System.Numerics;
using WinterLine.Anim;
using WinterLine.Assets;
using WinterLine.Render;
using WinterLine.Scene;

namespace WinterLine.Tests;

/// <summary>Screen-space velocity (what the velocity target holds) and the time-derived motion of the animated squad.</summary>
public class VelocityTests
{
    const int W = 1920, H = 1080;
    const float Aspect = W / (float)H;

    static OrbitCamera Wide() => OrbitCamera.Preset("wide");

    [Fact]
    public void A_still_object_under_a_still_camera_has_zero_velocity()
    {
        var vp = Wide().ViewProj(Aspect);
        foreach (var p in new[] { Vector3.Zero, new Vector3(-12f, 0.8f, 7f), new Vector3(20f, 3f, -15f) })
            Assert.Equal(Vector2.Zero, Velocity.ScreenOffset(p, p, vp, vp, W, H));
    }

    [Fact]
    public void A_one_metre_move_across_the_screen_matches_the_projected_pixel_offset()
    {
        // The wide view spans 70 m across at its focus, so 1 m to the right there is 1920 / 70 pixels.
        var camera = Wide();
        var vp = camera.ViewProj(Aspect);
        var expected = W / camera.ViewWidthMetres;
        var now = camera.Focus + camera.Right;
        var offset = Velocity.ScreenOffset(now, camera.Focus, vp, vp, W, H);
        // Velocity points from where the point is now back to where it was (prev - now): 1 m right means x is negative.
        Assert.True(MathF.Abs(offset.X + expected) < 0.5f, $"x offset {offset.X:F2} px, expected {-expected:F2}");
        Assert.True(MathF.Abs(offset.Y) < 0.5f, $"y offset {offset.Y:F2} px");
    }

    [Fact]
    public void A_one_metre_move_toward_the_camera_matches_two_projections()
    {
        var camera = Wide();
        var vp = camera.ViewProj(Aspect);
        var before = new Vector3(-6f, 0.9f, 5f);
        var now = before + new Vector3(0f, 0f, 1f); // toward the camera (yaw 0 looks along -Z)
        var offset = Velocity.ScreenOffset(now, before, vp, vp, W, H);
        Vector2 Pixel(Vector3 p)
        {
            var c = Vector4.Transform(new Vector4(p, 1f), vp);
            return new Vector2((c.X / c.W * 0.5f + 0.5f) * W, (c.Y / c.W * 0.5f + 0.5f) * H);
        }
        var expected = Pixel(before) - Pixel(now);
        Assert.True(Vector2.Distance(offset, expected) < 0.5f, $"offset {offset}, expected {expected}");
        Assert.True(offset.Y < -5f, $"moving toward the camera moves down the screen: {offset}");
    }

    [Fact]
    public void A_still_object_under_a_moving_camera_moves_like_the_camera_reprojection()
    {
        // TAA reprojects still pixels with prevViewProj; the velocity of a still object must agree with it.
        var camera = Wide();
        var previous = camera.ViewProj(Aspect);
        camera.Focus += camera.Right; // pan 1 m right: the scene slides left on screen
        var now = camera.ViewProj(Aspect);
        var offset = Velocity.ScreenOffset(Vector3.Zero, Vector3.Zero, now, previous, W, H);
        Assert.True(MathF.Abs(offset.X - W / camera.ViewWidthMetres) < 0.5f, $"x offset {offset.X:F2} px");
    }
}
