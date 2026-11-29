using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class VolumeInstanceTests
{
    const int Frames = 90;
    const float Fps = 24f;
    const float Life = Frames / Fps; // 3.75 s

    static VolumeInstance At(float start, float speed = 1f, bool loop = false) =>
        new("blast_ground", Vector3.Zero, 0f, 1f, start, speed, false) { Loop = loop };

    [Fact]
    public void Before_start_returns_false()
    {
        Assert.False(At(2f).TryFrame(1.99f, Frames, Fps, out _, out _, out _, out var fade));
        Assert.Equal(0f, fade);
    }

    [Fact]
    public void Start_gives_frame_zero_fully_visible()
    {
        Assert.True(At(2f).TryFrame(2f, Frames, Fps, out var a, out var b, out var blend, out var fade));
        Assert.Equal(0, a);
        Assert.Equal(1, b);
        Assert.Equal(0f, blend, 5);
        Assert.Equal(1f, fade, 5);
    }

    [Fact]
    public void Midway_between_frames_blends_half()
    {
        // 10.5 frames after the start.
        Assert.True(At(1f).TryFrame(1f + 10.5f / Fps, Frames, Fps, out var a, out var b, out var blend, out _));
        Assert.Equal(10, a);
        Assert.Equal(11, b);
        Assert.Equal(0.5f, blend, 4);
    }

    [Fact]
    public void Speed_scales_playback()
    {
        // Half speed: 1 s of scene time is 0.5 s of sequence = frame 12.
        Assert.True(At(0f, 0.5f).TryFrame(1f, Frames, Fps, out var a, out _, out var blend, out _));
        Assert.Equal(12, a);
        Assert.Equal(0f, blend, 4);
    }

    [Fact]
    public void Last_fifth_of_life_fades_from_one_to_zero()
    {
        var v = At(0f);
        Assert.True(v.TryFrame(0.79f * Life, Frames, Fps, out _, out _, out _, out var before));
        Assert.Equal(1f, before, 5);
        Assert.True(v.TryFrame(0.9f * Life, Frames, Fps, out _, out _, out _, out var middle));
        Assert.InRange(middle, 0.05f, 0.95f);
        Assert.True(v.TryFrame(0.999f * Life, Frames, Fps, out _, out _, out _, out var end));
        Assert.InRange(end, 0f, 0.01f);

        var previous = 1f;
        for (var t = 0.8f; t < 1f; t += 0.01f)
        {
            Assert.True(v.TryFrame(t * Life, Frames, Fps, out _, out _, out _, out var f));
            Assert.True(f <= previous + 1e-6f, $"fade rose at {t:F2} of life");
            previous = f;
        }
    }

    [Fact]
    public void After_its_life_a_one_shot_instance_is_gone()
    {
        Assert.False(At(0f).TryFrame(Life + 0.01f, Frames, Fps, out _, out _, out _, out var fade));
        Assert.Equal(0f, fade);
    }

    [Fact]
    public void Frames_never_run_past_the_last()
    {
        Assert.True(At(0f).TryFrame(Life - 1e-4f, Frames, Fps, out var a, out var b, out _, out _));
        Assert.Equal(Frames - 1, a);
        Assert.Equal(Frames - 1, b);
    }

    [Fact]
    public void A_looping_instance_ends_invisible_and_restarts_at_frame_zero()
    {
        var v = At(0f, loop: true);
        Assert.True(v.TryFrame(Life - 1e-3f, Frames, Fps, out _, out _, out _, out var end));
        Assert.InRange(end, 0f, 0.01f);
        Assert.True(v.TryFrame(Life + 1f / Fps * 0.25f, Frames, Fps, out var a, out _, out _, out var again));
        Assert.Equal(0, a);
        Assert.Equal(1f, again, 5);
        // Still before its first start: nothing.
        Assert.False(At(5f, loop: true).TryFrame(4f, Frames, Fps, out _, out _, out _, out _));
    }

    [Fact]
    public void Bad_sequence_arguments_throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => At(0f).TryFrame(1f, 0, Fps, out _, out _, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => At(0f).TryFrame(1f, Frames, 0f, out _, out _, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new VolumeInstance("x", Vector3.Zero, 0f, 0f, 0f, 1f, false).TryFrame(1f, Frames, Fps, out _, out _, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new VolumeInstance("x", Vector3.Zero, 0f, 1f, 0f, -1f, false).TryFrame(1f, Frames, Fps, out _, out _, out _, out _));
    }

    static Vector3 Unit(VolumeInstance v, Vector3 box, Vector3 world) => Vector3.Transform(world, v.WorldToUnit(box));

    [Fact]
    public void World_to_unit_puts_the_pivot_at_the_bottom_face_centre()
    {
        var box = new Vector3(18f, 24f, 18f);
        var v = new VolumeInstance("a", new Vector3(5f, 1f, -3f), 0.7f, 1.5f, 0f, 1f, true);
        AssertNear(new Vector3(0.5f, 0f, 0.5f), Unit(v, box, v.Position));
        // Straight up by the scaled box height is the top-face centre.
        AssertNear(new Vector3(0.5f, 1f, 0.5f), Unit(v, box, v.Position + new Vector3(0f, 24f * 1.5f, 0f)));
    }

    [Fact]
    public void World_to_unit_follows_yaw_scale_and_mirror()
    {
        var box = new Vector3(10f, 10f, 10f);
        var plain = new VolumeInstance("a", Vector3.Zero, 0f, 1f, 0f, 1f, false);
        AssertNear(new Vector3(1f, 0f, 0.5f), Unit(plain, box, new Vector3(5f, 0f, 0f)));

        var mirrored = plain with { MirrorX = true };
        AssertNear(new Vector3(0f, 0f, 0.5f), Unit(mirrored, box, new Vector3(5f, 0f, 0f)));

        // Yaw 90 degrees: the box's +X axis points along world -Z (counter-clockwise seen from above, like Y-up rotations).
        var turned = plain with { YawRad = MathF.PI / 2f };
        AssertNear(new Vector3(1f, 0f, 0.5f), Unit(turned, box, new Vector3(0f, 0f, -5f)));

        var big = plain with { Scale = 2f };
        AssertNear(new Vector3(1f, 0f, 0.5f), Unit(big, box, new Vector3(10f, 0f, 0f)));
    }

    [Fact]
    public void World_bounds_hold_every_box_corner()
    {
        var box = new Vector3(18f, 24f, 18f);
        var v = new VolumeInstance("a", new Vector3(5f, 1f, -3f), 0.7f, 1.3f, 0f, 1f, true);
        var (min, max) = v.WorldBounds(box);
        Matrix4x4.Invert(v.WorldToUnit(box), out var toWorld);
        for (var i = 0; i < 8; i++)
        {
            var c = Vector3.Transform(new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1), toWorld);
            Assert.True(c.X >= min.X - 1e-3f && c.Y >= min.Y - 1e-3f && c.Z >= min.Z - 1e-3f, $"corner {c} below {min}");
            Assert.True(c.X <= max.X + 1e-3f && c.Y <= max.Y + 1e-3f && c.Z <= max.Z + 1e-3f, $"corner {c} above {max}");
        }
    }

    static string Shader(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "WinterLine", "shaders", name);
            if (File.Exists(candidate)) return File.ReadAllText(candidate);
        }
        throw new FileNotFoundException(name);
    }

    [Fact]
    public void Shader_volume_limits_match_the_renderer()
    {
        var lighting = Shader("lighting.glsl");
        Assert.Contains($"#define MAX_VOLUMES {WinterLine.Render.FrameLighting.MaxVolumes}\n", lighting.Replace("\r\n", "\n"));
        Assert.Contains($"#define LIGHT_X {WinterLine.Render.FrameLighting.LightX}\n", lighting.Replace("\r\n", "\n"));
        Assert.Contains($"#define LIGHT_Y {WinterLine.Render.FrameLighting.LightY}\n", lighting.Replace("\r\n", "\n"));
        Assert.Contains($"#define LIGHT_Z {WinterLine.Render.FrameLighting.LightZ}\n", lighting.Replace("\r\n", "\n"));
        // The light pass runs 4x4x4 groups over whole grids.
        Assert.Equal(0, WinterLine.Render.FrameLighting.LightX % 4 + WinterLine.Render.FrameLighting.LightY % 4 + WinterLine.Render.FrameLighting.LightZ % 4);
    }

    [Fact]
    public void Glow_curve_matches_the_shader()
    {
        Assert.Equal(0f, WinterLine.Render.VolumeAsset.Glow(0f));
        Assert.Equal(0f, WinterLine.Render.VolumeAsset.Glow(800f));
        Assert.Equal(1f, WinterLine.Render.VolumeAsset.Glow(3100f), 4);
        Assert.Contains("pow(clamp((kelvin - 900.0) / 2200.0, 0.0, 1.0), 1.4)", Shader("volume_common.glsl"));
    }

    [Fact]
    public void Light_flicker_stays_near_full_and_repeats()
    {
        for (var t = 0f; t < 5f; t += 0.013f)
        {
            var f = WinterLine.Render.VolumePass.Flicker(t, 3);
            Assert.InRange(f, 0.7f, 1.0f);
            Assert.Equal(f, WinterLine.Render.VolumePass.Flicker(t, 3));
        }
    }

    [Fact]
    public void Look_test_blasts_are_not_clones()
    {
        var list = LookTestBlasts.Build((_, _) => 0f);
        foreach (var asset in new[] { LookTestBlasts.Blast, LookTestBlasts.Smoke })
        {
            var same = list.Where(v => v.Asset == asset).ToList();
            Assert.True(same.Count >= 2);
            for (var i = 0; i < same.Count; i++)
            for (var j = i + 1; j < same.Count; j++)
            {
                var a = same[i];
                var b = same[j];
                Assert.False(MathF.Abs(a.YawRad - b.YawRad) < 0.3f && a.MirrorX == b.MirrorX, $"{i} and {j} face the same way");
                Assert.NotEqual(a.Seed, b.Seed);
                Assert.True(MathF.Abs(a.Scale - b.Scale) > 0.05f || MathF.Abs(a.StartTime - b.StartTime) > 0.2f);
            }
        }
        Assert.True(list.Count <= WinterLine.Render.FrameLighting.MaxVolumes);
    }

    static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");
    }
}
