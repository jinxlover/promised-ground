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

    /// <summary>v0.1.4: fire lights its own smoke from inside. The light grid gathers the flames' light dimmed by the smoke between,
    /// and the march colours it by strength and flickers it unevenly. The game's build refuses to finish without both (Dirtside.csproj).</summary>
    [Fact]
    public void Fire_lights_its_own_smoke_from_inside()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "Dirtside.sln"))) d = d.Parent;
        var shaders = Path.Combine(d!.FullName, "src", "Dirtside", "shaders");
        var light = File.ReadAllText(Path.Combine(shaders, "volume_light.comp"));
        var march = File.ReadAllText(Path.Combine(shaders, "volume.comp"));
        Assert.Contains("gather += glow * exp(-tau)", light);
        Assert.Contains("vec3 fire = fireColour * fireLit", march);
        Assert.DoesNotContain("blackbody(2100.0) * lg.b", march);
    }
}
