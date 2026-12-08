using Brutal.VulkanApi;
using Dirtside.Gfx;
using Dirtside.Render;
using Xunit;

namespace Dirtside.Tests;

/// <summary>v0.1.5 (track v015-rt): ray tracing is in the main game; a card without ray queries gets v0.1.4's plain lighting (cascades, SSAO, the
/// two-colour sky), picked by the card at start. No graphics card here: the shader compile is offline, the rest is numbers and text.</summary>
public class V015RtTests
{
    private static string[] Stages() => Directory.EnumerateFiles(ShaderLoader.Folder).Where(f => Path.GetExtension(f) is ".vert" or ".frag" or ".comp").Select(f => Path.GetFileName(f)!).ToArray();
    private static string Stage(string file) => Path.GetExtension(file) switch { ".vert" => "STAGE_VERTEX", ".frag" => "STAGE_FRAGMENT", _ => "STAGE_COMPUTE" };

    /// <summary>The plain variant of every shader but the ray-only ones compiles, at v0.1.4's target (SPIR-V 1.0), into other kept names than the ray variant's.</summary>
    [Fact]
    public void Every_shader_compiles_plain_as_v014_did()
    {
        var all = Stages(); Assert.True(all.Length > 90, $"{all.Length} shaders");
        Assert.All(ShaderLoader.RaysOnly, f => Assert.Contains(f, all));
        var to = Path.Combine(Path.GetTempPath(), "dirtside-plain-shaders-" + Environment.ProcessId);
        try
        {
            Assert.Equal(all.Length - ShaderLoader.RaysOnly.Length, ShaderLoader.CompileAll(to, rays: false, fresh: true));
            var made = Directory.GetFiles(to, "*.spv"); Assert.Equal(all.Length - ShaderLoader.RaysOnly.Length, made.Length);
            foreach (var f in made) { var bytes = File.ReadAllBytes(f); Assert.Equal(0x07230203u, BitConverter.ToUInt32(bytes, 0)); Assert.Equal(0x00010000u, BitConverter.ToUInt32(bytes, 4)); }
        }
        finally { if (Directory.Exists(to)) Directory.Delete(to, true); }
    }

    /// <summary>The plain source has no ray in it: the file's own #version, no extension, no RT, no acceleration structure, no ray query, no binding past 6 of set 0.</summary>
    [Fact]
    public void The_plain_source_has_no_rays_in_it()
    {
        foreach (var file in Stages().Except(ShaderLoader.RaysOnly))
        {
            var path = Path.Combine(ShaderLoader.Folder, file);
            var plain = ShaderLoader.Preprocess(path, Stage(file), rays: false);
            var own = File.ReadAllLines(path).First(l => l.TrimStart().StartsWith("#version", StringComparison.Ordinal)).Trim();
            Assert.Equal(own, plain.Split('\n').Select(l => l.Trim()).First(l => l.StartsWith("#version", StringComparison.Ordinal)));
            Assert.DoesNotContain("#extension GL_EXT_ray_query", plain); Assert.DoesNotContain("#define RT 1", plain);
            // what the compiler keeps once #ifdef RT is false: nothing that traces or reads the ray bindings
            var kept = Kept(plain);
            Assert.DoesNotContain("accelerationStructureEXT", kept); Assert.DoesNotContain("rayQuery", kept);
            Assert.DoesNotContain("rtSunShadow(", kept); Assert.DoesNotContain("rtSunPlain(", kept); Assert.DoesNotContain("rtAmbient(", kept); Assert.DoesNotContain("rtLights", kept);
            Assert.DoesNotMatch(@"set\s*=\s*0\s*,\s*binding\s*=\s*(7|8|9|10)\b", kept);
            var ray = ShaderLoader.Preprocess(path, Stage(file), rays: true);
            Assert.NotEqual(ShaderLoader.Key("FragmentShader", plain, ""), ShaderLoader.Key("FragmentShader", ray));
        }
        // the plain sun is the cascades again where v0.1.4 had them
        Assert.Contains("cascadeSunShadow(p, geometricNormal, noise) * volumeSunTransmittance(p) * cloudShade(p)", Kept(ShaderLoader.Preprocess(Path.Combine(ShaderLoader.Folder, "crowd.frag"), "STAGE_FRAGMENT", rays: false)));
        Assert.Contains("float sunAt(vec3 p)", Kept(ShaderLoader.Preprocess(Path.Combine(ShaderLoader.Folder, "ground_grass.vert"), "STAGE_VERTEX", rays: false)));
        Assert.Contains("cascadeSunShadow(p, vec3(0.0, 1.0, 0.0), 0.5)", Kept(ShaderLoader.Preprocess(Path.Combine(ShaderLoader.Folder, "fx.comp"), "STAGE_COMPUTE", rays: false)));
    }

    private static string Kept(string source) => Variant(source, rays: false);

    /// <summary>The lines a variant keeps after #ifdef RT / #ifndef RT / #else / #endif (only these blocks; other #if lines are kept as they are).
    /// Public: the ray checks (RtGroundTests, RtAmbientTests) read the ray-traced lines of a file through it.</summary>
    public static string Variant(string source, bool rays)
    {
        var keep = new List<string>(); var stack = new Stack<(bool Rt, bool On)>();
        bool On() => stack.All(s => s.On);
        foreach (var raw in source.Split('\n'))
        {
            var l = raw.Trim();
            if (l == "#ifdef RT") { stack.Push((true, rays)); continue; }
            if (l == "#ifndef RT") { stack.Push((true, !rays)); continue; }
            if (l.StartsWith("#if", StringComparison.Ordinal)) { stack.Push((false, true)); keep.Add(raw); continue; }
            if (l == "#else" && stack.Count > 0 && stack.Peek().Rt) { var top = stack.Pop(); stack.Push((true, !top.On)); continue; }
            if (l.StartsWith("#endif", StringComparison.Ordinal) && stack.Count > 0) { var top = stack.Pop(); if (!top.Rt) keep.Add(raw); continue; }
            if (On()) keep.Add(raw);
        }
        return string.Join('\n', keep);
    }

    /// <summary>The card picks the lighting: without rays the cascades are drawn and SSAO runs at the quality's numbers, and set 0 is v0.1.4's seven
    /// bindings; with rays neither, and the scene's four bindings. The device asks for the ray extensions only on a card that has them.</summary>
    [Fact]
    public void The_renderer_picks_the_plain_passes_when_rays_are_off()
    {
        foreach (var name in new[] { "low", "normal", "high" })
        {
            var q = Quality.Parse(name);
            Assert.Equal(new LightingPlan(Rays: false, DrawsCascades: true, Ssao: true, ShadowMapResolution: q.ShadowResolution), LightingPlan.For(false, q));
            Assert.Equal(new LightingPlan(Rays: true, DrawsCascades: false, Ssao: false, ShadowMapResolution: 16), LightingPlan.For(true, q));
        }
        var plain = FrameLighting.BindingsFor(false);
        Assert.Equal(7, plain.Length);
        Assert.DoesNotContain(plain, b => b.Type == VkDescriptorType.AccelerationStructureKHR);
        Assert.Equal(FrameLighting.Bindings[..7].Select(b => b.Type), plain.Select(b => b.Type));
        Assert.Same(FrameLighting.Bindings, FrameLighting.BindingsFor(true));
        Assert.Empty(GpuContext.DeviceExtensionsFor(false));
        Assert.Equal(3, GpuContext.DeviceExtensionsFor(true).Length);
        // --pretend noray: RtPlumbingTests.A_card_without_ray_queries_is_told_apart (one class changes GpuContext.Pretend, so classes running side by side never race on it)
    }

    /// <summary>Nothing a player can see speaks of a ray-traced copy: the refusal is gone, and no game code outside the film tool says "copy" of the game.</summary>
    [Fact]
    public void No_player_text_speaks_of_a_ray_traced_copy()
    {
        var src = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Dirtside"));
        Assert.True(Directory.Exists(src), src);
        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || Path.GetFileName(file).StartsWith("Showcase", StringComparison.Ordinal)) continue;
            foreach (var line in File.ReadLines(file))
            {
                var code = line.Contains("//") ? line[..line.IndexOf("//", StringComparison.Ordinal)] : line;
                Assert.False(code.Contains("ray-traced copy", StringComparison.OrdinalIgnoreCase) || code.Contains("cannot do ray tracing", StringComparison.OrdinalIgnoreCase), $"{file}: {line.Trim()}");
            }
        }
        foreach (var file in Directory.EnumerateFiles(Path.Combine(src, "..", "..", "data"), "*.json", SearchOption.AllDirectories))
            Assert.DoesNotContain("ray-traced copy", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);
    }
}
