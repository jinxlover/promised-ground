namespace Dirtside.Tests;

public class CliTests
{
    [Fact]
    public void Capture_defaults()
    {
        var o = Cli.ParseCapture(["--capture", "a.png"])!;
        Assert.Equal((1920, 1080, "wide", 0f, "normal"), (o.Width, o.Height, o.View, o.TimeSeconds, o.Quality));
    }

    [Fact]
    public void No_capture_flag_means_window() => Assert.Null(Cli.ParseCapture([]));

    [Fact]
    public void Capture_options_are_read()
    {
        var o = Cli.ParseCapture(
            ["--width", "640", "--height", "360", "--capture", "b.png", "--view", "close", "--time", "2.5", "--quality", "high"]);
        Assert.Equal(new CaptureOptions("b.png", 640, 360, "close", 2.5f, "high"), o);
    }

    [Fact]
    public void Focus_option_reads_a_ground_point_and_width()
    {
        Assert.Null(Cli.ParseCapture(["--capture", "a.png"])!.Focus);
        Assert.Equal(new System.Numerics.Vector3(-12.5f, 4f, 8f), Cli.ParseCapture(["--capture", "a.png", "--focus", "-12.5,4,8"])!.Focus);
        Assert.Equal(180f, Cli.ParseCapture(["--capture", "a.png", "--focus", "1,2,8,180"])!.FocusYawDeg);
        Assert.Throws<ArgumentException>(() => Cli.ParseCapture(["--capture", "a.png", "--focus", "1,2"]));
        Assert.Throws<ArgumentException>(() => Cli.ParseCapture(["--capture", "a.png", "--focus", "1,2,0"]));
    }

    [Fact]
    public void Soldiers_option_sets_the_crowd_size()
    {
        Assert.Equal(0, Cli.ParseCapture(["--capture", "a.png"])!.Soldiers);
        Assert.Equal(120, Cli.ParseCapture(["--capture", "a.png", "--soldiers", "120"])!.Soldiers);
        Assert.Equal(120, Cli.ParseLive(["--bench", "--soldiers", "120"]).Soldiers);
        Assert.Throws<ArgumentException>(() => Cli.ParseLive(["--soldiers", "120"]));
        Assert.Throws<ArgumentException>(() => Cli.ParseCapture(["--capture", "a.png", "--soldiers", "0"]));
        Assert.Equal(Cli.LineupSoldiers, Cli.ParseCapture(["--capture", "a.png", "--soldiers", "lineup"])!.Soldiers);
    }

    [Fact]
    public void Pan_sequence_options_are_read()
    {
        var o = Cli.ParseCapture(["--capture", "pan.png", "--pan", "10.9375", "--seconds", "5", "--fps", "30"])!;
        Assert.Equal((10.9375f, 5f, 30), (o.PanMetres, o.Seconds, o.Fps));
        var d = Cli.ParseCapture(["--capture", "a.png"])!;
        Assert.Equal((0f, 5f, 30), (d.PanMetres, d.Seconds, d.Fps));
    }

    [Fact]
    public void Volume_options_are_read()
    {
        var o = Cli.ParseCapture(["--capture", "c.png", "--clip", "4.5", "--fps", "24", "--blasts", "8", "--time", "-0.5"])!;
        Assert.Equal((4.5f, 24, 8, -0.5f), (o.ClipSeconds, o.Fps, o.Blasts, o.TimeSeconds));
        var d = Cli.ParseCapture(["--capture", "a.png"])!;
        Assert.Equal((0f, 0), (d.ClipSeconds, d.Blasts));
    }

    [Fact]
    public void Particles_are_on_unless_switched_off()
    {
        Assert.True(Cli.ParseCapture(["--capture", "a.png"])!.Particles);
        Assert.False(Cli.ParseCapture(["--capture", "a.png", "--particles", "off"])!.Particles);
        Assert.True(Cli.ParseCapture(["--capture", "a.png", "--particles", "on"])!.Particles);
    }

    [Fact]
    public void Validation_is_off_unless_asked_for_by_flag_or_environment()
    {
        Assert.False(Cli.TakeValidate([], null).Validate);
        Assert.False(Cli.TakeValidate(["--quality", "low"], "0").Validate);
        Assert.False(Cli.TakeValidate([], "").Validate);
        var (on, rest) = Cli.TakeValidate(["--capture", "a.png", "--validate", "--view", "wide"], null);
        Assert.True(on);
        Assert.Equal(["--capture", "a.png", "--view", "wide"], rest);
        Assert.True(Cli.TakeValidate(["--smoke-test"], "1").Validate);
        Assert.True(Cli.TakeValidate([], " TRUE ").Validate);
        Assert.Equal(new LiveOptions(LiveMode.SmokeTest), Cli.ParseLive(Cli.TakeValidate(["--validate", "--smoke-test"], null).Remaining));
    }

    [Fact]
    public void Without_capture_the_window_bench_and_smoke_test_are_picked()
    {
        Assert.Equal(new LiveOptions(LiveMode.Window), Cli.ParseLive([]));
        Assert.Equal(new LiveOptions(LiveMode.Window, "low"), Cli.ParseLive(["--quality", "low"]));
        Assert.Equal(new LiveOptions(LiveMode.Bench, Frames: 60), Cli.ParseLive(["--bench", "--frames", "60"]));
        Assert.Equal(new LiveOptions(LiveMode.SmokeTest), Cli.ParseLive(["--smoke-test"]));
    }

    [Theory]
    [InlineData("--bench", "--smoke-test")]
    [InlineData("--frames", "10")]
    [InlineData("--view", "wide")]
    [InlineData("--quality")]
    [InlineData("--bench", "--frames", "0")]
    public void Bad_live_command_line_is_refused(params string[] args) =>
        Assert.Throws<ArgumentException>(() => Cli.ParseLive(args));

    [Fact]
    public void Worst_one_percent_is_the_mean_of_the_slowest_frames()
    {
        var frames = Enumerable.Repeat(10.0, 297).Concat([40.0, 30.0, 20.0]).ToArray();
        Assert.Equal(30.0, Dirtside.Bench.Worst(frames), 9); // 1% of 300 frames = the slowest 3
        Assert.Equal(5.0, Dirtside.Bench.Worst([1.0, 5.0])); // fewer than 100 frames: the slowest one
    }

    [Theory]
    [InlineData(1920, 1080, 1920, 1080, 0, 0, 1920, 1080)]
    [InlineData(1920, 1080, 1280, 720, 0, 0, 1280, 720)]
    [InlineData(1920, 1080, 801, 333, 104, 0, 696, 333)]  // a wide window: bars left and right
    [InlineData(1920, 1080, 800, 900, 0, 225, 800, 675)]  // a tall window: bars top and bottom
    public void The_render_fills_the_window_with_its_aspect_kept(int sw, int sh, int dw, int dh, int x0, int y0, int x1, int y1) =>
        Assert.Equal((x0, y0, x1, y1), Dirtside.Gfx.Swapchain.Letterbox(sw, sh, dw, dh));

    [Theory]
    [InlineData("--capture", "a.png", "--particles", "maybe")]
    [InlineData("--capture", "a.png", "--clip", "0")]
    [InlineData("--capture", "a.png", "--clip", "2", "--pan", "5")]
    [InlineData("--capture", "a.png", "--blasts", "17")]
    [InlineData("--capture", "a.png", "--blasts", "x")]
    [InlineData("--capture", "a.png", "--fps", "0")]
    [InlineData("--capture", "a.png", "--seconds", "-1")]
    [InlineData("--capture", "a.png", "--pan", "far")]
    [InlineData("--capture")]
    [InlineData("--capture", "--width", "10")]
    [InlineData("--capture", "a.png", "--width", "0")]
    [InlineData("--capture", "a.png", "--height", "tall")]
    [InlineData("--capture", "a.png", "--time", "soon")]
    [InlineData("--capture", "a.png", "--widht", "10")]
    [InlineData("--width", "10")]
    public void Bad_command_line_is_refused(params string[] args) =>
        Assert.Throws<ArgumentException>(() => Cli.ParseCapture(args));

    /// <summary>Build 4 item 14: the old/new switches are gone, so their flags are unknown options now.</summary>
    [Theory]
    [InlineData("--optimisations", "off")]
    [InlineData("--optimisations", "on")]
    [InlineData("--weapons", "merged")]
    [InlineData("--weapons", "split")]
    [InlineData("--animated", "off")]
    [InlineData("--animated", "on")]
    public void Removed_switches_are_unknown_options(string flag, string value)
    {
        var e = Assert.Throws<ArgumentException>(() => Cli.ParseCapture(["--capture", "a.png", flag, value]));
        Assert.Contains("Unknown option", e.Message);
    }

    [Fact]
    public void Velocity_off_is_gone_but_debug_stays()
    {
        Assert.Throws<ArgumentException>(() => Cli.ParseCapture(["--capture", "a.png", "--velocity", "off"]));
        Assert.Equal("debug", Cli.ParseCapture(["--capture", "a.png", "--velocity", "debug"])!.Velocity);
    }
}
