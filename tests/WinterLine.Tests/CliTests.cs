namespace WinterLine.Tests;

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
}
