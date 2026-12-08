using System.Text.RegularExpressions;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Render.Rt;
using Xunit;

namespace Dirtside.Tests;

/// <summary>Ray tracing showcase, T4 (docs/rt/PLAN.md): ambient occlusion by rays in the place of SSAO. No graphics card: the pass's own
/// arithmetic, and that the shader has the same rules. (That the shader compiles is RenderPerfTests.Every_shader_compiles.)</summary>
public class RtAmbientTests
{
    private static string Shader => File.ReadAllText(Path.Combine(ShaderLoader.Folder, "rt_ambient.comp"));
    private static string Flat(string s) => Regex.Replace(s, @"\s+", " ");

    [Fact]
    public void Half_size_rounds_up_so_every_pixel_has_a_sample()
    {
        Assert.Equal(739, RtAmbientPass.Half(1478)); Assert.Equal(416, RtAmbientPass.Half(832)); // render scale 0.77 of 1920x1080
        Assert.Equal(961, RtAmbientPass.Half(1921)); Assert.Equal(1, RtAmbientPass.Half(1)); Assert.Equal(8, RtAmbientPass.Half(16));
        foreach (var full in new[] { 1, 2, 3, 16, 17, 831, 832, 1478, 1921 })
        {
            var half = RtAmbientPass.Half(full);
            Assert.True((full - 1) / 2 < half, $"{full}: the last pixel's sample {(full - 1) / 2} is outside {half}"); // the sample at or before the last pixel
            Assert.True((half - 1) * 2 <= full - 1, $"{full}: sample {half - 1} stands at pixel {(half - 1) * 2}, off the picture");
            Assert.True(RtAmbientPass.Groups(half) * 8 >= half && (RtAmbientPass.Groups(half) - 1) * 8 < half);
        }
        // the shader takes sample q at pixel 2q, as the sizes above assume
        Assert.Contains("ivec2 ambFull(ivec2 hp, ivec2 size) { return min(hp * 2, size - 1); }", Shader);
    }

    [Fact]
    public void A_depth_jump_drops_what_the_frames_before_had()
    {
        Assert.True(RtAmbientPass.HistoryFits(20f, 20f, 4f));
        Assert.True(RtAmbientPass.HistoryFits(20.9f, 20f, 4f));   // the same slope, a little further on
        Assert.False(RtAmbientPass.HistoryFits(26f, 20f, 4f));    // the ground behind a man who stood here
        Assert.False(RtAmbientPass.HistoryFits(14f, 20f, 4f));    // a man in front of the ground that is here now
        Assert.False(RtAmbientPass.HistoryFits(20f, 20f, 0f));    // never traced there (the sky, the held view, the first frame)
        Assert.False(RtAmbientPass.HistoryFits(0f, 0f, 4f));
        // the edge is where the number says
        Assert.True(RtAmbientPass.HistoryFits(100f * (1f + RtAmbientPass.RejectShare) - 0.01f, 100f, 1f));
        Assert.False(RtAmbientPass.HistoryFits(100f * (1f + RtAmbientPass.RejectShare) + 0.01f, 100f, 1f));

        // a spot just uncovered takes the new frame whole, then half, then settles at nine tenths of the old
        Assert.Equal(0f, RtAmbientPass.Keep(0f)); Assert.Equal(0.5f, RtAmbientPass.Keep(1f)); Assert.Equal(0.75f, RtAmbientPass.Keep(3f));
        Assert.Equal(0.9f, RtAmbientPass.Keep(9f), 5); Assert.Equal(RtAmbientPass.MostHistory, RtAmbientPass.Keep(64f));
        for (var n = 0f; n < 70f; n++) Assert.True(RtAmbientPass.Keep(n + 1f) >= RtAmbientPass.Keep(n));

        // the shader has the same two rules, with the pass's numbers
        var glsl = Flat(Shader);
        Assert.Contains("if (abs(was.r - expected) > pc.params.z * expected || was.g < 0.5) continue;", glsl);
        Assert.Contains("float keep = min(n / (n + 1.0), pc.params.w);", glsl);
        Assert.Contains("if (pc.params.y < 0.5)", glsl); // a cut: no frames before
    }

    [Fact]
    public void The_rebuild_weights_sum_to_one_and_keep_to_their_side_of_an_edge()
    {
        Span<float> depths = stackalloc float[16], w = stackalloc float[16];
        // level ground: every parity of pixel; the sample nearest the pixel weighs most
        foreach (var (x, y) in new[] { (100, 60), (101, 60), (100, 61), (101, 61), (0, 0), (1, 1) })
        {
            depths.Fill(35f);
            var (bx, by) = RtAmbientPass.RebuildWeights(x, y, depths, 35f, w);
            Assert.Equal((x / 2 - 1, y / 2 - 1), (bx, by));
            Assert.Equal(1f, Sum(w), 4);
            var most = 0; for (var i = 1; i < 16; i++) if (w[i] > w[most]) most = i;
            Assert.Equal((x / 2, y / 2), (bx + most % 4, by + most / 4)); // sample q stands at pixel 2q
            foreach (var v in w) Assert.True(v >= 0f);
        }
        // a trench edge down the middle: the pixel is on the near side, and the far side gives it nothing
        for (var i = 0; i < 16; i++) depths[i] = i % 4 < 2 ? 35f : 41f;
        RtAmbientPass.RebuildWeights(100, 60, depths, 35f, w);
        Assert.Equal(1f, Sum(w), 4);
        float far = 0f; for (var i = 0; i < 16; i++) if (i % 4 >= 2) far += w[i];
        Assert.True(far < 1e-4f, $"the far side weighs {far}");
        // a thin pole: no sample at its depth, so the nearest in depth has it all
        depths.Fill(80f); depths[9] = 31f;
        RtAmbientPass.RebuildWeights(100, 60, depths, 12f, w);
        Assert.Equal(1f, Sum(w), 4); Assert.Equal(1f, w[9]);

        var glsl = Flat(Shader);
        Assert.Contains("float w = exp(-gap / pc.more.x) * exp(-pc.more.y * dot(d, d));", glsl);
        Assert.Contains("vec4 result = weight > 1e-4 ? sum / weight : bestValue;", glsl);
        Assert.Contains("vec2 at = vec2(px) * 0.5; ivec2 base = ivec2(floor(at)) - 1;", glsl);
        static float Sum(ReadOnlySpan<float> v) { var s = 0f; foreach (var x in v) s += x; return s; }
    }

    [Fact]
    public void The_rays_are_the_budgets_and_miss_what_the_cut_away_view_hides()
    {
        var glsl = Flat(Shader);
        Assert.Contains("int count = int(rt.counts.x + 0.5);", glsl);                       // RayBudget.AoRays
        Assert.Contains("if (rtHit(o, d, 0.02, rt.distances.y, RT_ALL))", glsl);             // RayBudget.AoDistance; still, rigid, crowd and close-up bodies
        Assert.DoesNotContain("RT_CUTAWAY", Shader);
        Assert.Single(Regex.Matches(Shader, @"\brtHit\("));                                  // one kind of ray: T4 writes occlusion only
        Assert.DoesNotContain("rtClosest", Shader);
        var budget = new RayBudget(); Assert.Equal(1, budget.AoRays); Assert.Equal(2f, budget.AoDistance);
        var u = RtUniforms.From(budget, 0, 0); Assert.Equal(1f, u.Counts.X); Assert.Equal(2f, u.Distances.Y);
        // the held view's stretch of depth is skipped (open), by the held view's own number
        Assert.Contains("bool ambOpen(float depth) { return depth <= 0.0 || depth > pc.more.z; }", glsl);
        Assert.Equal(0.995f, HeldView.Sliver);
        // rays start further off with distance, and not at all where the traced ground is coarsest
        Assert.Contains("vec3 o = p + n * (max(ground, rt.biases.x) + pc.more.w * length(eye));", glsl);
        Assert.Contains("if (ambOpen(depth) || count <= 0 || ground > 1.0)", glsl);
        Assert.Equal(0.002f, RtAmbientPass.BiasPerMetre);
    }

    [Fact]
    public void What_read_the_old_pass_reads_this_one_unchanged()
    {
        // the pass writes the same kind of picture to the same place: one number a pixel, full size
        Assert.Matches(@"binding = 3, r32f\) uniform writeonly image2D ambAoOut", Shader);
        Assert.Matches(@"binding = 4, rgba16f\) uniform writeonly image2D ambBounceOut", Shader);
        Assert.Contains("layout(set = 0, binding = 3) uniform sampler2D ambientOcclusionMap;", File.ReadAllText(Path.Combine(ShaderLoader.Folder, "lighting.glsl")));
        const string read = "texture(ambientOcclusionMap, gl_FragCoord.xy * frame.screen.zw).r";
        var readers = Directory.EnumerateFiles(ShaderLoader.Folder).Where(f => File.ReadAllText(f).Contains(read)).Select(Path.GetFileName).Order().ToArray();
        Assert.Equal(new[] { "gore_piece_body.glsl", "gore_stain.frag", "ground_grass.frag", "lighting.glsl", "liquid_surface.frag" }, readers);
        // the old pass is still on disk, as the plan says
        Assert.True(File.Exists(Path.Combine(ShaderLoader.Folder, "ssao.comp")));
    }
}
