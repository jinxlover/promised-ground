using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class CameraInputTests
{
    private static readonly Vector2 Window = new(1600f, 900f);
    private static readonly Vector2 Middle = Window / 2f;

    private static CameraControls Keys(float x = 0f, float y = 0f, float rotate = 0f, float wheel = 0f, Vector2? cursor = null) =>
        new(x, y, rotate, wheel, cursor ?? Middle, Window);

    [Fact]
    public void D_pans_right_on_screen_at_every_yaw()
    {
        foreach (var yaw in new[] { 0f, 90f, 200f })
        {
            var camera = new OrbitCamera { YawDeg = yaw, ViewWidthMetres = 40f };
            CameraInput.Apply(camera, Keys(x: 1f), 0.1f);
            var moved = camera.Focus;
            Assert.Equal(40f * CameraInput.PanViewsPerSecond * 0.1f, moved.Length(), 3);
            Assert.True(Vector3.Dot(Vector3.Normalize(moved), camera.Right) > 0.999f, $"yaw {yaw}");
        }
    }

    [Fact]
    public void W_pans_away_from_the_camera_along_the_ground()
    {
        var camera = new OrbitCamera { YawDeg = 0f, ViewWidthMetres = 40f };
        CameraInput.Apply(camera, Keys(y: 1f), 0.1f);
        Assert.True(camera.Focus.Z < -2f, $"{camera.Focus}"); // yaw 0: the camera sits on +Z, so away is -Z
        Assert.Equal(0f, camera.Focus.X, 4);
        Assert.Equal(0f, camera.Focus.Y, 4);
    }

    [Fact]
    public void Pan_speed_follows_the_zoom()
    {
        var near = new OrbitCamera { ViewWidthMetres = 12f };
        var far = new OrbitCamera { ViewWidthMetres = 120f };
        CameraInput.Apply(near, Keys(x: 1f), 0.05f);
        CameraInput.Apply(far, Keys(x: 1f), 0.05f);
        Assert.Equal(10f, far.Focus.Length() / near.Focus.Length(), 3);
    }

    [Fact]
    public void Diagonal_pan_is_not_faster()
    {
        var camera = new OrbitCamera { ViewWidthMetres = 40f };
        CameraInput.Apply(camera, Keys(x: 1f, y: 1f), 0.1f);
        Assert.Equal(40f * CameraInput.PanViewsPerSecond * 0.1f, camera.Focus.Length(), 3);
    }

    [Theory]
    [InlineData(2f, 450f, -1f, 0f)]
    [InlineData(1599f, 450f, 1f, 0f)]
    [InlineData(800f, 0f, 0f, 1f)]
    [InlineData(800f, 899f, 0f, -1f)]
    [InlineData(800f, 450f, 0f, 0f)]
    [InlineData(-30f, 450f, 0f, 0f)] // outside the window: no pan
    public void Screen_edges_pan_toward_that_edge(float x, float y, float ex, float ey)
    {
        Assert.Equal(new Vector2(ex, ey), CameraInput.EdgeDirection(new Vector2(x, y), Window));
    }

    [Fact]
    public void No_cursor_means_no_edge_pan()
    {
        Assert.Equal(Vector2.Zero, CameraInput.EdgeDirection(null, Window));
        var camera = new OrbitCamera();
        CameraInput.Apply(camera, new CameraControls(0f, 0f, 0f, 0f, null, Window), 0.1f);
        Assert.Equal(Vector3.Zero, camera.Focus);
    }

    [Fact]
    public void Focus_stays_over_the_patch()
    {
        var camera = new OrbitCamera { ViewWidthMetres = 150f };
        for (var i = 0; i < 200; i++)
            CameraInput.Apply(camera, Keys(x: 1f, y: -1f), 0.1f);
        Assert.Equal(CameraInput.FocusLimit.X, camera.Focus.X, 3);
        Assert.Equal(CameraInput.FocusLimit.Y, camera.Focus.Z, 3);
    }

    [Fact]
    public void Q_and_E_rotate_and_wrap()
    {
        var camera = new OrbitCamera { YawDeg = 3f };
        CameraInput.Apply(camera, Keys(rotate: -1f), 0.1f);
        Assert.Equal(3f - CameraInput.RotateDegPerSecond * 0.1f + 360f, camera.YawDeg, 3);
        CameraInput.Apply(camera, Keys(rotate: 1f), 0.1f);
        Assert.Equal(3f, camera.YawDeg, 3);
    }

    [Fact]
    public void Wheel_up_zooms_in_and_down_zooms_out_within_limits()
    {
        var camera = new OrbitCamera { ViewWidthMetres = 40f };
        CameraInput.Apply(camera, Keys(wheel: 1f), 0.016f);
        Assert.Equal(40f / CameraInput.ZoomPerTick, camera.ViewWidthMetres, 3);
        CameraInput.Apply(camera, Keys(wheel: -2f), 0.016f);
        Assert.Equal(40f * CameraInput.ZoomPerTick, camera.ViewWidthMetres, 3);
        CameraInput.Apply(camera, Keys(wheel: 100f), 0.016f);
        Assert.Equal(OrbitCamera.MinViewWidth, camera.ViewWidthMetres);
    }

    [Fact]
    public void A_long_stall_does_not_throw_the_camera_across_the_map()
    {
        var camera = new OrbitCamera { ViewWidthMetres = 40f };
        CameraInput.Apply(camera, Keys(x: 1f), 5f);
        Assert.Equal(40f * CameraInput.PanViewsPerSecond * 0.1f, camera.Focus.Length(), 3);
        CameraInput.Apply(camera, Keys(x: 1f), float.NaN);
        Assert.Equal(40f * CameraInput.PanViewsPerSecond * 0.1f, camera.Focus.Length(), 3);
    }
}

public class SceneClockTests
{
    [Fact]
    public void Starts_at_the_replay_time_and_runs_with_real_time()
    {
        var clock = new SceneClock(-4f, 6f, -0.9f);
        Assert.Equal(-0.9f, clock.Time);
        clock.Advance(0.05f);
        clock.Advance(0.05f);
        Assert.Equal(-0.8f, clock.Time, 4);
    }

    [Fact]
    public void Pause_freezes_time_and_replay_jumps_back_and_plays()
    {
        var clock = new SceneClock(-4f, 6f, -0.9f);
        for (var i = 0; i < 30; i++) clock.Advance(0.1f);
        clock.Paused = true;
        var held = clock.Time;
        clock.Advance(0.1f);
        Assert.Equal(held, clock.Time);
        clock.Replay();
        Assert.Equal(-0.9f, clock.Time);
        Assert.False(clock.Paused);
    }

    [Fact]
    public void A_stall_moves_the_scene_at_most_one_step()
    {
        var clock = new SceneClock(-4f, 6f, 0f);
        clock.Advance(3f);
        Assert.Equal(SceneClock.MaxStep, clock.Time, 4);
        clock.Advance(float.NaN);
        clock.Advance(-1f);
        Assert.Equal(SceneClock.MaxStep, clock.Time, 4);
    }

    [Fact]
    public void Wraps_to_the_loop_start_after_the_end()
    {
        var clock = new SceneClock(-4f, 6f, 5.95f);
        clock.Advance(0.1f);
        Assert.Equal(-3.95f, clock.Time, 4);
    }

    [Fact]
    public void The_loop_is_empty_at_both_ends_for_the_look_test_blasts()
    {
        var blasts = LookTestBlasts.Build((_, _) => 0f);
        const float life = 90f / 24f;
        var clock = SceneClock.For(blasts, _ => life, LookTestBlasts.HeroStart);
        foreach (var v in blasts)
        {
            Assert.False(v.TryFrame(clock.LoopStart, 90, 24f, out _, out _, out _, out _), "something burns at the loop start");
            Assert.False(v.TryFrame(clock.LoopEnd - 0.001f, 90, 24f, out _, out _, out _, out _), "something burns at the loop end");
        }
        Assert.Equal(LookTestBlasts.HeroStart - 0.3f, clock.ReplayAt, 4);
        // The hero is the first thing the player sees: it goes off 0.3 s after the window opens.
        Assert.Equal(clock.ReplayAt, clock.Time);
    }

    [Fact]
    public void Rejects_a_broken_loop()
    {
        Assert.Throws<ArgumentException>(() => new SceneClock(1f, 1f, 1f));
        Assert.Throws<ArgumentException>(() => new SceneClock(0f, 5f, 7f));
        Assert.Throws<ArgumentException>(() => new SceneClock(float.NaN, 5f, 1f));
    }
}

public class ShadowCacheTests
{
    private static readonly Matrix4x4[] Cascades = [Matrix4x4.CreateScale(0.1f), Matrix4x4.CreateScale(0.05f)];

    [Fact]
    public void The_first_frame_draws_and_an_unchanged_frame_keeps()
    {
        var cache = new WinterLine.Render.ShadowCache();
        Assert.True(cache.NeedsRedraw(Cascades, [1L, 7L]));
        Assert.False(cache.NeedsRedraw(Cascades.ToArray(), [1L, 7L]));
    }

    [Fact]
    public void A_moved_cascade_or_a_changed_caster_redraws()
    {
        var cache = new WinterLine.Render.ShadowCache();
        cache.NeedsRedraw(Cascades, [1L, 7L]);
        var moved = Cascades.ToArray();
        moved[1].M41 += 1e-6f; // one cascade shifted by a hair: not the same map
        Assert.True(cache.NeedsRedraw(moved, [1L, 7L]));
        Assert.True(cache.NeedsRedraw(moved, [1L, 8L]));
        Assert.True(cache.NeedsRedraw(moved, [1L]));
        Assert.False(cache.NeedsRedraw(moved, [1L]));
        cache.Invalidate();
        Assert.True(cache.NeedsRedraw(moved, [1L]));
    }
}

public class PresetFramingTests
{
    private const float Wide = 16f / 9f;

    private static Vector2 Ndc(OrbitCamera camera, Vector3 point)
    {
        var clip = Vector4.Transform(new Vector4(point, 1f), camera.ViewProj(Wide));
        return new Vector2(clip.X / clip.W, clip.Y / clip.W);
    }

    [Fact]
    public void Medium_view_holds_the_hero_blast_near_the_centre_like_screenshot_3()
    {
        // ss3_snow_road: the big blast sits at the centre of the frame, a little below the middle.
        var camera = OrbitCamera.Preset("medium");
        var hero = new Vector3(LookTestBlasts.HeroXZ.X, 3f, LookTestBlasts.HeroXZ.Y);
        var ndc = Ndc(camera, hero);
        Assert.InRange(ndc.X, -0.2f, 0.2f);
        Assert.InRange(ndc.Y, -0.25f, 0.35f);
        Assert.Equal(40f, camera.ViewWidthMetres);
    }

    [Fact]
    public void Number_keys_pick_the_three_look_test_views()
    {
        Assert.Equal("wide", LiveViews.ForKey(1));
        Assert.Equal("medium", LiveViews.ForKey(2));
        Assert.Equal("extreme", LiveViews.ForKey(3));
        Assert.Null(LiveViews.ForKey(4));
    }
}
