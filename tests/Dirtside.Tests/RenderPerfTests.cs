using Dirtside.Gfx;
using Dirtside.Render;
using Xunit;

namespace Dirtside.Tests;

/// <summary>track/render-perf (8 December 2026): crash checks for the smoke and anti-aliasing work. No graphics card: every shader compiles,
/// and the numbers the passes are made with hold.</summary>
public class RenderPerfTests
{
    [Fact]
    public void Every_shader_compiles()
    {
        var to = Path.Combine(Path.GetTempPath(), "dirtside-renderperf-shaders-" + Environment.ProcessId);
        try { Assert.True(ShaderLoader.CompileAll(to) > 50); }
        finally { if (Directory.Exists(to)) Directory.Delete(to, true); }
    }

    [Fact]
    public void Normal_marches_a_quarter_of_the_pixels_and_high_every_one()
    {
        Assert.Equal(2, Quality.Parse("normal").VolumeDivisor);
        Assert.Equal(1, Quality.Parse("high").VolumeDivisor);
        Assert.Equal(2, Quality.Parse("low").VolumeDivisor);
    }
}
