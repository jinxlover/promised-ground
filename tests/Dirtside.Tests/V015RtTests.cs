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

    /// <summary>The plain variant of every shader but the ray-only ones compiles, at v0.1.4's target (SPIR-V 1.0), under v0.1.4's kept names.</summary>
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
            // kept by v0.1.4's own names: the key is v0.1.4's formula over the plain source (no target in it), so the plain copy reads what v0.1.4 kept
            var v014 = all.Except(ShaderLoader.RaysOnly).Select(file => V014Key(file, ShaderLoader.Preprocess(Path.Combine(ShaderLoader.Folder, file), Stage(file), rays: false)) + ".spv").Order().ToArray();
            Assert.Equal(v014, made.Select(f => Path.GetFileName(f)!).Order().ToArray());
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
        }
        // the plain sun is the cascades again where v0.1.4 had them
        Assert.Contains("cascadeSunShadow(p, geometricNormal, noise) * volumeSunTransmittance(p) * cloudShade(p)", Kept(ShaderLoader.Preprocess(Path.Combine(ShaderLoader.Folder, "crowd.frag"), "STAGE_FRAGMENT", rays: false)));
        Assert.Contains("float sunAt(vec3 p)", Kept(ShaderLoader.Preprocess(Path.Combine(ShaderLoader.Folder, "ground_grass.vert"), "STAGE_VERTEX", rays: false)));
        Assert.Contains("cascadeSunShadow(p, vec3(0.0, 1.0, 0.0), 0.5)", Kept(ShaderLoader.Preprocess(Path.Combine(ShaderLoader.Folder, "fx.comp"), "STAGE_COMPUTE", rays: false)));
    }

    private static string Kept(string source) => Variant(source, rays: false);

    private static string V014Key(string file, string source)
    {
        var kind = (Path.GetExtension(file) switch { ".vert" => Brutal.ShaderCApi.ShaderKind.VertexShader, ".frag" => Brutal.ShaderCApi.ShaderKind.FragmentShader, _ => Brutal.ShaderCApi.ShaderKind.ComputeShader }).ToString(); // as v0.1.4: the enum's own name
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{typeof(Brutal.ShaderCApi.ShaderC).Assembly.FullName} {kind} {source}")))[..40];
    }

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
        // and the renderer goes by the plan: what it makes and what it records (it opens the card, so its code is read here, not run)
        var code = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(B5ContractsTests.Repo(), "src", "Dirtside", "Render", "FrameRenderer.cs")), @"\s+", " ");
        Assert.Contains("_shadow = new ShadowPass(gpu, Plan.ShadowMapResolution);", code);
        Assert.Contains("if (Plan.Rays) { _ambient = new Rt.RtAmbientPass(gpu, _frame, Scene);", code);
        Assert.Contains("_rays = new Rt.RayScene(gpu); _frame.Bind(_shadow.Map, _ambient.Output, _rays, _ambient.Bounce, VkImageLayout.General);", code);
        Assert.Contains("if (Plan.Ssao) { _ssao = new SsaoPass(gpu, _frame, Scene) { Samples = quality.SsaoSamples }; _frame.Bind(_shadow.Map, _ssao.Output); }", code);
        Assert.Contains("if (Plan.DrawsCascades) { _shadow.Record(commands, cascades, Casters);", code);
        Assert.Contains("if (Plan.Ssao) { _ssao!.Record(commands, enabled: true);", code);
        foreach (var made in new[] { "new Rt.RayScene(", "new Rt.RtAmbientPass(", "new SsaoPass(", "new ShadowPass(", "_shadow.Record(commands, cascades", "_ssao!.Record(", "_ambient!.Record(" })
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(code, System.Text.RegularExpressions.Regex.Escape(made)));
        // --pretend noray: RtPlumbingTests.A_card_without_ray_queries_is_told_apart (one class changes GpuContext.Pretend, so classes running side by side never race on it)
    }

    /// <summary>Nothing a player can see speaks of a ray-traced copy: the refusal is gone, and no game file outside the film tool (Live/Showcase*) speaks of a copy
    /// of the game, a plain or ray-traced one, or of needing rays; nor does the usage text name the film tool. Whole files are read, comments too (a "//" in a
    /// string hides nothing), and the game's data with them.</summary>
    [Fact]
    public void No_player_text_speaks_of_a_ray_traced_copy()
    {
        var copy = new System.Text.RegularExpressions.Regex(@"ray[- ]?traced (copy|version|build)|cannot do ray|can't do ray|needs? ray|copy of the game|this copy|plain copy|rt copy|Dirtside --showcase",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var src = Path.Combine(B5ContractsTests.Repo(), "src", "Dirtside");
        var files = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => !(Path.GetFileName(Path.GetDirectoryName(f)) == "Live" && Path.GetFileName(f).StartsWith("Showcase", StringComparison.Ordinal)))
            .Concat(Directory.EnumerateFiles(Path.Combine(B5ContractsTests.Repo(), "data"), "*.json", SearchOption.AllDirectories)).ToList();
        Assert.True(files.Count > 100, $"{files.Count} files");
        foreach (var file in files)
        {
            var at = 0;
            foreach (var line in File.ReadLines(file)) { at++; Assert.False(copy.IsMatch(line), $"{file}:{at}: {line.Trim()}"); }
        }
    }
}
