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

    static AnimClip Clip(string name) => AnimClip.Load(Path.Combine(AssetFolder.Find(), "anim", name + ".wlanim"));

    [Fact]
    public void The_squad_is_a_function_of_time_only()
    {
        var run = Clip("run");
        var soldier = new AnimatedSoldier("run", new Vector2(-5f, 15f), 0.3f, 5, 0.4f);
        float Flat(float x, float z) => 0.25f;
        var a = new Pose(run.Bones.Length);
        var b = new Pose(run.Bones.Length);
        var first = AnimatedSquad.At(soldier, run, 2.3456f, Flat, a);
        AnimatedSquad.At(soldier, run, 7.1f, Flat, b); // something else in between
        var again = AnimatedSquad.At(soldier, run, 2.3456f, Flat, b);
        Assert.Equal(first, again);
        Assert.Equal(a.Root, b.Root);
        Assert.Equal(a.Local, b.Local);
    }

    [Fact]
    public void A_running_soldier_moves_at_the_clip_ground_speed_along_his_heading_with_the_hips_over_the_model_origin()
    {
        var run = Clip("run");
        var yaw = 0.3f;
        var soldier = new AnimatedSoldier("run", new Vector2(-5f, 15f), yaw, 5, 0f);
        var pose = new Pose(run.Bones.Length);
        float Flat(float x, float z) => 0.25f;
        var cycle = (run.FrameCount - 1) / run.Fps;
        var p0 = AnimatedSquad.At(soldier, run, 0.1f, Flat, pose).Model.Translation;
        Assert.True(MathF.Abs(pose.Root.X) < 1e-4f && MathF.Abs(pose.Root.Z) < 1e-4f, $"pose root {pose.Root} is not in place");
        var p1 = AnimatedSquad.At(soldier, run, 0.1f + 2f * cycle, Flat, pose).Model.Translation;
        var travel = new Vector2(p1.X - p0.X, p1.Z - p0.Z);
        var heading = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw));
        Assert.Equal(run.GroundSpeed * 2f * cycle, Vector2.Dot(travel, heading), 2);
        Assert.Equal(0.25f - Grounding.SoldierSink, p0.Y, 4);
    }

    [Fact]
    public void A_lane_wraps_after_its_cycles_and_reports_a_new_lap()
    {
        var run = Clip("run");
        var soldier = new AnimatedSoldier("run", Vector2.Zero, 0f, 5, 0f);
        var pose = new Pose(run.Bones.Length);
        float Flat(float x, float z) => 0f;
        var period = 5 * (run.FrameCount - 1) / run.Fps;
        var before = AnimatedSquad.At(soldier, run, period - 0.01f, Flat, pose);
        var after = AnimatedSquad.At(soldier, run, period + 0.01f, Flat, pose);
        Assert.NotEqual(before.Lap, after.Lap);
        Assert.True(after.Model.Translation.X < 1f, $"after the wrap he starts again ({after.Model.Translation.X:F2} m)");
        Assert.True(before.Model.Translation.X > 8f, $"just before the wrap he is near the lane end ({before.Model.Translation.X:F2} m)");
    }

    [Fact]
    public void Previous_frame_instances_come_from_the_previous_time_and_a_lap_change_stops_the_motion()
    {
        var run = Clip("run");
        var soldier = new AnimatedSoldier("run", Vector2.Zero, 0f, 5, 0f);
        var a = new Pose(run.Bones.Length);
        var b = new Pose(run.Bones.Length);
        float Flat(float x, float z) => 0f;
        var period = 5 * (run.FrameCount - 1) / run.Fps;

        var (now, previous, still) = AnimatedSquad.NowAndPrevious(soldier, run, 1.0f, 1.0f - 1f / 60f, Flat, a, b);
        Assert.False(still);
        var expected = AnimatedSquad.At(soldier, run, 1.0f - 1f / 60f, Flat, new Pose(run.Bones.Length));
        Assert.Equal(expected.Model, previous.Model);
        Assert.True(now.Model.Translation.X > previous.Model.Translation.X);

        // Across the wrap the soldier jumps back: no velocity for that frame (previous = now).
        (now, previous, still) = AnimatedSquad.NowAndPrevious(soldier, run, period + 0.005f, period - 0.012f, Flat, a, b);
        Assert.True(still);
        Assert.Equal(now.Model, previous.Model);
        Assert.Equal(a.Local, b.Local);

        // No previous time (first frame, a cut): previous = now.
        (now, previous, still) = AnimatedSquad.NowAndPrevious(soldier, run, 1.0f, null, Flat, a, b);
        Assert.True(still);
        Assert.Equal(now.Model, previous.Model);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_look_test_squad_stands_on_open_flat_ground_clear_of_trenches_and_craters(bool review)
    {
        var terrain = LookTest.CreateTerrain();
        var scene = LookTestScene.Build(terrain, LookTest.Seed);
        var squad = AnimatedSquad.LookTest(terrain, scene, review);
        Assert.InRange(squad.Count, 4, 8);
        foreach (var name in review
            ? new[] { "dive", "crouch_walk", "prone_crawl", "kneel_fire", "throw_grenade" }
            : new[] { "run", "crouch_walk", "kneel_fire", "prone_aim" })
            Assert.Contains(squad, s => s.Clip == name);
        foreach (var s in squad)
        {
            var clip = Clip(s.Clip);
            var pose = new Pose(clip.Bones.Length);
            // Sample the whole lane: every hips position is clear of trenches and craters, on gentle ground.
            var period = Math.Max(1, s.Cycles) * (clip.FrameCount - 1) / clip.Fps;
            for (var t = 0f; t < period; t += 0.1f)
            {
                var m = AnimatedSquad.At(s, clip, t - s.Phase, terrain.Height, pose).Model.Translation;
                Assert.True(terrain.DistanceToTrench(m.X, m.Z) > Terrain.TrenchTopHalfWidth + 1.5f, $"{s.Clip} near a trench at {m}");
                foreach (var (c, r) in terrain.Craters)
                    Assert.True(Vector2.Distance(c, new Vector2(m.X, m.Z)) > r * 1.3f + 1f, $"{s.Clip} in a crater at {m}");
                var slope = MathF.Abs(terrain.Height(m.X + 0.5f, m.Z) - terrain.Height(m.X - 0.5f, m.Z))
                    + MathF.Abs(terrain.Height(m.X, m.Z + 0.5f) - terrain.Height(m.X, m.Z - 0.5f));
                Assert.True(slope < 0.15f, $"{s.Clip} on rough ground at {m} ({slope:F2})");
                // Clear of the scenery that blocks soldiers (trees, bushes, poles, sandbags, traps, wire, the tank, the squads).
                foreach (var p in scene.Placements.Where(p => AnimatedSquad.Blocks(p.Model)))
                    Assert.True(Vector2.Distance(new Vector2(p.Transform.M41, p.Transform.M43), new Vector2(m.X, m.Z)) > 1.2f,
                        $"{s.Clip} at {m} runs into {p.Model}");
            }
        }
    }
}
