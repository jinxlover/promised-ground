using System.Text.RegularExpressions;
using Dirtside.Assets;
using Dirtside.Effects;

namespace Dirtside.Tests;

public class LiveEffectsTests
{
    /// <summary>frame_time in tools/blender/live_volumes.py, which the game's FrameAt undoes.</summary>
    private static float FrameTime(float f) => (f + 0.6f) / 40f + 11.6f * MathF.Pow(f / 95f, 3);

    [Fact]
    public void FrameAtUndoesTheUnevenFrameTimes()
    {
        for (var f = 0f; f <= 95f; f += 0.5f)
            Assert.InRange(LiveVolumes.FrameAt(FrameTime(f)), f - 0.02f, f + 0.02f);
        var last = -1f;
        for (var t = 0f; t < 15f; t += 0.01f) { var f = LiveVolumes.FrameAt(t); Assert.True(f >= last); last = f; }
        Assert.Equal(0f, LiveVolumes.FrameAt(0f));
        Assert.Equal(95f, LiveVolumes.FrameAt(60f));
    }

    [Fact]
    public void TheVolumeScriptStillUsesTheseFrameTimes()
    {
        var script = File.ReadAllText(Path.Combine(AssetFolder.Find(), "..", "tools", "blender", "live_volumes.py"));
        Assert.Contains("(f + 0.6) / 40.0 + 11.6 * (f / 95.0) ** 3", script);
        Assert.Matches(new Regex(@"DIMS, VOXEL, FRAMES = \(96, 144, 96\), [0-9.]+, 96"), script);
    }
}
