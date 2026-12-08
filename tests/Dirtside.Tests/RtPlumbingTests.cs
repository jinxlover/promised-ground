using System.Numerics;
using System.Text.RegularExpressions;
using Brutal.VulkanApi;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Render.Rt;
using Xunit;

namespace Dirtside.Tests;

/// <summary>Ray tracing showcase, T1 (docs/rt/PLAN.md): the plumbing holds. No graphics card: numbers, text and the shader compile.</summary>
public class RtPlumbingTests
{
    private const int FrameConstantsBytes = 13360; // as at 3eac95e (v0.1.4), before ray tracing

    [Fact]
    public void An_instance_places_its_mesh_where_the_matrix_does()
    {
        var world = Matrix4x4.CreateScale(1.5f, 2f, 0.5f) * Matrix4x4.CreateFromYawPitchRoll(0.7f, -0.3f, 1.1f) * Matrix4x4.CreateTranslation(12f, -3f, 40f);
        var instance = RtInstance.Make(0x1234_5678_9ABCul, world, RayScene.Rigid | RayScene.CutAway, 70_000);
        foreach (var p in new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new Vector3(-2f, 5f, 0.25f) })
        {
            var want = Vector3.Transform(p, world); var got = instance.Place(p);
            Assert.True(Vector3.Distance(want, got) < 1e-4f, $"{p}: {got}, not {want}");
        }
        Assert.Equal(64, System.Runtime.CompilerServices.Unsafe.SizeOf<RtInstance>());
        Assert.Equal(64, System.Runtime.CompilerServices.Unsafe.SizeOf<VkAccelerationStructureInstanceKHR>());
        Assert.Equal(70_000, instance.Custom); Assert.Equal(RayScene.Rigid | RayScene.CutAway, instance.Mask);
        Assert.Equal(1u << 24, instance.OffsetAndFlags); // both faces count
        Assert.Equal(0x1234_5678_9ABCul, instance.Blas);
        Assert.Equal(56, (int)System.Runtime.InteropServices.Marshal.OffsetOf<RtInstance>(nameof(RtInstance.Blas)));
    }

    [Fact]
    public void Every_shader_is_made_460_with_ray_queries_and_no_file_is_edited()
    {
        foreach (var (file, stage) in new[] { ("fx.comp", "STAGE_COMPUTE"), ("crowd.frag", "STAGE_FRAGMENT"), ("crowd.vert", "STAGE_VERTEX") })
        {
            var path = Path.Combine(ShaderLoader.Folder, file);
            var lines = ShaderLoader.Preprocess(path, stage).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("//")).ToArray();
            Assert.Equal("#version 460", lines[0]);
            Assert.Equal("#extension GL_EXT_ray_query : require", lines[1]);
            Assert.Equal("#define RT 1", lines[2]); // v0.1.5: the ray-traced lines of a file are its #ifdef RT ones
            Assert.Equal($"#define {stage} 1", lines[3]);
            Assert.DoesNotContain(lines, l => l.StartsWith("#version 450"));
            Assert.Contains("#version 450", File.ReadAllText(path));
        }
        // lighting.glsl brings rt.glsl, so what includes it can trace
        var lit = ShaderLoader.Preprocess(Path.Combine(ShaderLoader.Folder, "crowd.frag"), "STAGE_FRAGMENT");
        Assert.Contains("uniform accelerationStructureEXT sceneTlas;", lit); Assert.Contains("bool rtHit(", lit); Assert.Contains("bool rtClosest(", lit);
    }

    [Fact]
    public void The_kept_shader_is_not_the_plain_games()
    {
        const string source = "#version 450\nvoid main() {}\n";
        var plain = ShaderLoader.Key("FragmentShader", source, target: "");
        Assert.NotEqual(plain, ShaderLoader.Key("FragmentShader", source));
        Assert.Equal(ShaderLoader.Key("FragmentShader", source), ShaderLoader.Key("FragmentShader", source, ShaderLoader.Target));
        Assert.Contains("spv1.6", ShaderLoader.Target); Assert.Contains("rt", ShaderLoader.Target);
        // the plain game's key, as it has always been made
        var old = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
            $"{typeof(Brutal.ShaderCApi.ShaderC).Assembly.FullName} FragmentShader {source}")))[..40];
        Assert.Equal(old, plain);
    }

    [Fact]
    public void The_lighting_set_has_eleven_bindings_and_the_frame_block_is_as_it_was()
    {
        var b = FrameLighting.Bindings;
        Assert.Equal(11, b.Length);
        Assert.Equal(VkDescriptorType.AccelerationStructureKHR, b[7].Type);
        Assert.Equal(VkDescriptorType.CombinedImageSampler, b[8].Type);
        Assert.Equal(VkDescriptorType.UniformBuffer, b[9].Type);
        Assert.Equal(VkDescriptorType.StorageBuffer, b[10].Type);
        Assert.Equal(FrameConstantsBytes, System.Runtime.CompilerServices.Unsafe.SizeOf<FrameConstants>());

        var glsl = File.ReadAllText(Path.Combine(ShaderLoader.Folder, "rt.glsl"));
        Assert.Matches(@"binding = 7\) uniform accelerationStructureEXT sceneTlas", glsl);
        Assert.Matches(@"binding = 8\) uniform sampler2D rtBounce", glsl);
        Assert.Matches(@"binding = 9\) uniform RtUniforms", glsl);
        Assert.Matches(@"binding = 10\) readonly buffer RtInstances", glsl);
        // the block the shaders read is the block RayScene writes: 4 x vec4
        Assert.Equal(64, System.Runtime.CompilerServices.Unsafe.SizeOf<RtUniforms>());
        var block = Regex.Match(glsl, @"uniform RtUniforms\s*\{(.*?)\}", RegexOptions.Singleline).Groups[1].Value;
        Assert.Equal(4, Regex.Matches(block, @"^\s*vec4 \w+;", RegexOptions.Multiline).Count);
        var u = RtUniforms.From(new RayBudget(), 7, 123);
        Assert.Equal(new Vector4(600f, 2f, 40f, 150f), u.Distances); Assert.Equal(new Vector4(7f, 123f, 0f, 0f), u.Frame);
        // the mask bits are the same on both sides
        foreach (var (name, bit) in new[] { ("STATIC", RayScene.Static), ("RIGID", RayScene.Rigid), ("PROXY", RayScene.Proxy), ("HERO", RayScene.Hero), ("CUTAWAY", RayScene.CutAway) })
            Assert.Equal(bit, uint.Parse(Regex.Match(glsl, $@"#define RT_{name}\s+(\d+)u").Groups[1].Value));
        Assert.Contains("#include \"rt.glsl\"", File.ReadAllText(Path.Combine(ShaderLoader.Folder, "lighting.glsl")));
    }

    /// <summary>v0.1.5: a card without ray queries is no longer refused: it is lit plainly (V015RtTests has the rest).</summary>
    [Fact]
    public void A_card_without_ray_queries_is_told_apart()
    {
        var was = GpuContext.Pretend;
        try
        {
            GpuContext.Pretend = "";
            Assert.False(GpuContext.LacksRays(extensions: true, features: true));
            Assert.True(GpuContext.LacksRays(extensions: false, features: true));
            Assert.True(GpuContext.LacksRays(extensions: true, features: false));
            GpuContext.Pretend = "noray";
            Assert.True(GpuContext.LacksRays(extensions: true, features: true));
            Assert.Equal("good, no ray queries (plain lighting)", GpuContext.Verdict(acted: false, [], rays: false));
            Assert.Equal("good, ray queries", GpuContext.Verdict(false, [], rays: true));
            Assert.Equal("lacks dynamicRendering", GpuContext.Verdict(false, ["dynamicRendering"], rays: false));
        }
        finally { GpuContext.Pretend = was; }
    }

    /// <summary>Every shader compiles for Vulkan 1.3 and SPIR-V 1.6 with the ray query extension, the ones that discard included (the variant for a card with rays).</summary>
    [Fact]
    public void Every_shader_compiles_at_the_new_target()
    {
        var all = Directory.EnumerateFiles(ShaderLoader.Folder).Count(f => Path.GetExtension(f) is ".vert" or ".frag" or ".comp");
        Assert.True(Directory.EnumerateFiles(ShaderLoader.Folder).Count(f => Path.GetExtension(f) == ".frag" && File.ReadAllText(f).Contains("discard")) > 10);
        var to = Path.Combine(Path.GetTempPath(), "dirtside-rt-shaders-" + Environment.ProcessId);
        try
        {
            Assert.Equal(all, ShaderLoader.CompileAll(to, rays: true, fresh: true)); Assert.True(all > 90, $"{all} shaders");
            var made = Directory.GetFiles(to, "*.spv"); Assert.Equal(all, made.Length);
            // SPIR-V 1.6: the second word of each file is the version
            foreach (var f in made) { var bytes = File.ReadAllBytes(f); Assert.Equal(0x07230203u, BitConverter.ToUInt32(bytes, 0)); Assert.Equal(0x00010600u, BitConverter.ToUInt32(bytes, 4)); }
        }
        finally { if (Directory.Exists(to)) Directory.Delete(to, true); }
    }
}
