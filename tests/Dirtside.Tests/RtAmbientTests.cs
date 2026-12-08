using System.Numerics;
using System.Text.RegularExpressions;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Render.Rt;
using Dirtside.Scene;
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
            var (bx, by) = RtAmbientPass.RebuildWeights(x, y, 739, 416, depths, 35f, w);
            Assert.Equal((x / 2 - 1, y / 2 - 1), (bx, by));
            Assert.Equal(1f, Sum(w), 4);
            var most = 0; for (var i = 1; i < 16; i++) if (w[i] > w[most]) most = i;
            Assert.Equal((x / 2, y / 2), (Math.Max(bx + most % 4, 0), Math.Max(by + most / 4, 0))); // sample q stands at pixel 2q (off the picture: the one on its edge)
            foreach (var v in w) Assert.True(v >= 0f);
        }
        // a trench edge down the middle: the pixel is on the near side, and the far side gives it nothing
        for (var i = 0; i < 16; i++) depths[i] = i % 4 < 2 ? 35f : 41f;
        RtAmbientPass.RebuildWeights(100, 60, 739, 416, depths, 35f, w);
        Assert.Equal(1f, Sum(w), 4);
        float far = 0f; for (var i = 0; i < 16; i++) if (i % 4 >= 2) far += w[i];
        Assert.True(far < 1e-4f, $"the far side weighs {far}");
        // a thin pole: no sample at its depth, so the nearest in depth has it all
        depths.Fill(80f); depths[9] = 31f;
        RtAmbientPass.RebuildWeights(100, 60, 739, 416, depths, 12f, w);
        Assert.Equal(1f, Sum(w), 4); Assert.Equal(1f, w[9]);
        // the picture's border: a sample off it is the one on its edge, so it weighs what that one weighs (the shader clamps, then measures)
        depths.Fill(35f);
        RtAmbientPass.RebuildWeights(0, 0, 739, 416, depths, 35f, w);                       // first sample at (-1, -1)
        Assert.Equal(w[5], w[0], 6); Assert.Equal(w[5], w[1], 6); Assert.Equal(w[5], w[4], 6); Assert.Equal(w[6], w[2], 6); Assert.Equal(w[9], w[8], 6);
        Assert.True(w[5] > w[6] && w[6] > w[7]);
        RtAmbientPass.RebuildWeights(1477, 831, 739, 416, depths, 35f, w);                  // last pixel: samples 737..740 by 414..417, the last at (738, 415)
        Assert.Equal(1f, Sum(w), 4); Assert.Equal(w[5], w[6], 6); Assert.Equal(w[5], w[7], 6); Assert.Equal(w[5], w[9], 6); Assert.Equal(w[5], w[15], 6);
        Assert.True(w[5] > w[4] && w[5] > w[1]);
        RtAmbientPass.RebuildWeights(100, 60, 739, 416, depths, 35f, w);                    // away from the border nothing is clamped
        Assert.True(w[0] < w[5] && w[15] < w[10]);

        var glsl = Flat(Shader);
        Assert.Contains("float w = exp(-gap / pc.more.x) * exp(-pc.more.y * dot(d, d));", glsl);
        Assert.Contains("vec4 result = weight > 1e-4 ? sum / weight : bestValue;", glsl);
        Assert.Contains("vec2 at = vec2(px) * 0.5; ivec2 base = ivec2(floor(at)) - 1;", glsl);
        Assert.Matches(@"ivec2 q = clamp\(base \+ ivec2\(x, y\), ivec2\(0\), halfSize - 1\);.*?vec2 d = vec2\(q\) - at;", glsl); // the distance is from the clamped place
        static float Sum(ReadOnlySpan<float> v) { var s = 0f; foreach (var x in v) s += x; return s; }
    }

    [Fact]
    public void A_still_surface_is_found_in_last_frame_at_its_depth_in_metres()
    {
        const float aspect = 1478f / 832f;
        var camera = OrbitCamera.Preset("wide");
        var vp = camera.ViewProj(aspect); Assert.True(Matrix4x4.Invert(vp, out var inverse));
        var eye = camera.Position(aspect); var forward = Vector3.Normalize(camera.Focus - eye);
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY)); var up = Vector3.Cross(right, forward);
        foreach (var metres in new[] { 35f, 4f, 180f })
        foreach (var side in new[] { 0f, 0.1f, -0.07f })
        {
            // a point so many metres in front of the lens, as the depth picture holds it
            var point = eye + forward * metres + right * (side * metres) + up * (side * 0.5f * metres);
            var clip = Vector4.Transform(new Vector4(point, 1f), vp);
            var uv = new Vector2(clip.X, clip.Y) / clip.W * 0.5f + new Vector2(0.5f);
            var depth = clip.Z / clip.W;
            Assert.Equal(metres, camera.Near / depth, 2); // what the shader's ambLinear gives: the depth the history keeps

            // a still camera: the same spot, the same depth, and last frame's sample there fits
            var (was, expected) = RtAmbientPass.Before(uv, depth, inverse, vp);
            Assert.True(Vector2.Distance(uv, was) < 1e-3f, $"{metres} m: {uv} became {was}");
            Assert.True(MathF.Abs(expected - metres) < 0.002f * metres, $"{metres} m: expected depth {expected}");
            Assert.True(RtAmbientPass.HistoryFits(metres, expected, 4f));

            // last frame the lens stood 3 m further back along its own line: the point was 3 m deeper, and nearer the middle of the picture
            var back = Matrix4x4.CreateTranslation(forward * 3f) * vp;
            (was, expected) = RtAmbientPass.Before(uv, depth, inverse, back);
            Assert.True(MathF.Abs(expected - (metres + 3f)) < 0.002f * metres + 0.01f, $"{metres} m, 3 m back: expected depth {expected}");
            if (side != 0f) Assert.True(Vector2.Distance(was, new Vector2(0.5f)) < Vector2.Distance(uv, new Vector2(0.5f)));
            Assert.True(RtAmbientPass.HistoryFits(metres + 3f, expected, 4f));
            Assert.False(RtAmbientPass.HistoryFits(metres * 1.5f + 3f, expected, 4f));
        }
        // behind last frame's lens: nothing fits
        var behind = Matrix4x4.CreateTranslation(forward * -50f) * vp;
        var near = Vector4.Transform(new Vector4(eye + forward * 35f, 1f), vp);
        Assert.False(RtAmbientPass.HistoryFits(35f, RtAmbientPass.Before(new Vector2(0.5f), near.Z / near.W, inverse, behind).Depth, 4f));

        // the shader does the same: a point in metres before last frame's lens, and its w is the depth compared
        var glsl = Flat(Shader);
        Assert.Contains("vec4 world = frame.invViewProjNoJitter * vec4(uv * 2.0 - 1.0, depth, 1.0); world /= world.w;", Regex.Replace(glsl, @" //[^;]*?(?= vec4 prev)", ""));
        Assert.Matches(@"world /= world\.w;.*?vec4 prev = frame\.prevViewProj \* world; prevUv = prev\.xy / max\(prev\.w, 1e-6\) \* 0\.5 \+ 0\.5; expected = min\(prev\.w, AMB_FAR\);", glsl);
        Assert.Contains($"#define AMB_FAR {RtAmbientPass.Far:0.0}", Shader);
        Assert.Contains("float ambLinear(float d) { return frame.skyColour.w / max(d, 1e-7); }", glsl); // skyColour.w is the near plane (FrameRenderer)
    }

    [Fact]
    public void The_frames_before_are_forgotten_whenever_the_post_pass_forgets()
    {
        Assert.False(RtAmbientPass.Forgets(false, false)); Assert.True(RtAmbientPass.Forgets(true, false));
        Assert.True(RtAmbientPass.Forgets(false, true)); Assert.True(RtAmbientPass.Forgets(true, true));
        // the renderer hands the pass the very flag the post pass gets, and the pass sends the shader what Forgets says
        var renderer = Flat(File.ReadAllText(Path.Combine(B5ContractsTests.Repo(), "src", "Dirtside", "Render", "FrameRenderer.cs")));
        Assert.Contains("var settings = reset ? post with { TaaReset = true } : post;", renderer);
        Assert.Contains("_ambient!.Record(commands, info, _post.NextSlot, settings.TaaReset);", renderer);
        var pass = Flat(File.ReadAllText(Path.Combine(B5ContractsTests.Repo(), "src", "Dirtside", "Render", "Rt", "RtAmbientPass.cs")));
        Assert.Contains("var forget = Forgets(frame.Cut, taaReset);", pass);
        Assert.Contains("new Vector4(mode, forget ? 1f : 0f, RejectShare, MostHistory)", pass);
    }

    [Fact]
    public void The_rays_are_the_budgets_and_miss_what_the_cut_away_view_hides()
    {
        var glsl = Flat(Shader);
        Assert.Contains("int count = int(rt.counts.x + 0.5);", glsl);                       // RayBudget.AoRays
        Assert.Contains("if (rtHit(o, d, 0.02, rt.distances.y, RT_ALL))", glsl);             // RayBudget.AoDistance; still, rigid, crowd and close-up bodies
        Assert.Single(Regex.Matches(Shader, @"\brtHit\("));                                  // one kind of short ray
        // T5: what the cut-away view hides is asked only by the sun's ray from a thing the bounce ray found (its rooms stay in its shade)
        Assert.Single(Regex.Matches(Shader, "RT_CUTAWAY").Select(m => Shader[..m.Index].Count(c => c == '\n')).Distinct());
        Assert.Contains("uint mask = rtNearFocus(hit) ? (RT_ALL | RT_CUTAWAY) : (RT_STATIC | RT_CUTAWAY);", glsl); // rt-prove: from where the camera looks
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

    // ---- T5: one-bounce light, shadows of lights ----

    [Fact]
    public void The_table_tells_a_bounce_ray_what_it_found()
    {
        // colour kept within 0 to 1, glow never below 0 for a thing: below 0 is the land's mark
        Assert.Equal(new Vector4(0.2f, 0.3f, 0.4f, 0f), RayScene.Pack(new Vector3(0.2f, 0.3f, 0.4f)));
        Assert.Equal(new Vector4(1f, 0f, 0.5f, 2.5f), RayScene.Pack(new Vector3(7f, -1f, 0.5f), 2.5f));
        Assert.Equal(0f, RayScene.Pack(Vector3.One, -3f).W); Assert.Equal(0f, RayScene.Pack(Vector3.One, float.NaN).W);
        var land = RayScene.PackGround(new Vector3(0.13f, 0.115f, 0.11f));
        Assert.True(land.W < 0f); Assert.Equal(new Vector3(0.13f, 0.115f, 0.11f), new Vector3(land.X, land.Y, land.Z));
        Assert.Equal(16ul * RayScene.Capacity, RayScene.ColourBytes); // one vec4 for each instance the scene can hold
        // a box's own light is as bright in the bounce as box.frag draws it (9 times its colour for each unit); a dark box with no light gives none
        Assert.Equal(9f * 0.5f * (0.3f * 1f + 0.6f * 0.5f + 0.1f * 0.2f), RayScene.PackBox(new Vector3(1f, 0.5f, 0.2f), 0.5f).W, 5);
        Assert.Equal(0f, RayScene.PackBox(new Vector3(1f, 0.5f, 0.2f), 0f).W);
        Assert.Contains("outColour = vec4(shade(s, worldPosition) + colour.rgb * size.w * 9.0, 1.0);", File.ReadAllText(Path.Combine(ShaderLoader.Folder, "box.frag")));

        // the shader reads the same: below 0 the land (faces up), else how strongly it burns
        var glsl = Flat(Shader);
        Assert.Contains("vec4 tone = rtInstances.colour[custom]; bool ground = tone.a < 0.0;", glsl);
        Assert.Contains("vec3 colour = tone.rgb * light + AMB_GLOW * max(tone.a, 0.0);", glsl);
        Assert.Contains("layout(std430, set = 0, binding = 10) readonly buffer RtInstances { vec4 colour[]; } rtInstances;", File.ReadAllText(Path.Combine(ShaderLoader.Folder, "rt.glsl")));

        // who fills it: the land in the look's ground colour, places by kind with their fires, boxes with their light (lumps of ore have none)
        string Code(params string[] path) => Flat(File.ReadAllText(Path.Combine([B5ContractsTests.Repo(), "src", "Dirtside", .. path])));
        Assert.Contains("var tone = RayScene.PackGround(scene.Ground);", Code("Render", "Rt", "RtGround.cs"));
        Assert.Contains("if (Ground is not null && _rays is not null) _rays.Ground = new Vector3(Look.Bounce[0], Look.Bounce[1], Look.Bounce[2]);", Code("Render", "FrameRenderer.cs"));
        Assert.Contains("RayScene.Pack(k.RayTone, RayGlow(t));", Code("Places", "PlacePass.cs"));
        Assert.Contains("RayScene.PackBox(new Vector3(b.Colour.X, b.Colour.Y, b.Colour.Z), _lumps ? 0 : b.Half.W);", Code("Places", "BoxPass.cs"));
        Assert.Contains("Colours(first, 1)[0] = Pack(albedo, glow);", Code("Render", "Rt", "RayScene.cs"));

        // a place: our fires glow while it stands; a grown work's second light number is its breathing, a wrecked place's fire is out
        var place = new Dirtside.Places.PlaceInstance { State = new Vector4(1f, 0.9f, 0f, 0f), Light = new Vector4(0f, 0.5f, 1f, 0f) };
        Assert.Equal(0.5f * RayScene.PlaceFire, Dirtside.Places.PlacePass.RayGlow(place), 5);
        Assert.Equal(0f, Dirtside.Places.PlacePass.RayGlow(place with { Light = new Vector4(0f, 0.5f, 1f, 1f) }));
        Assert.Equal(0f, Dirtside.Places.PlacePass.RayGlow(place with { State = new Vector4(1f, 0.2f, 0f, 0f) }));
        Assert.Equal(0f, Dirtside.Places.PlacePass.RayGlow(place with { Light = new Vector4(1f, 0f, 1f, 0f) })); // lamps are not fires
        // a kind's tone is its points' layers mixed
        var iron = Dirtside.Places.PlacePass.LayerTone(1); var stone = Dirtside.Places.PlacePass.LayerTone(0);
        var points = new Dirtside.Places.PlaceVertex[4]; points[0].Layer = 1; points[1].Layer = 1; points[2].Layer = 1; points[3].Layer = 0;
        var mixed = Dirtside.Places.PlacePass.RayTone(points, false);
        Assert.True(Vector3.Distance(mixed, (iron * 3f + stone) / 4f) < 1e-6f, $"{mixed}");
        Assert.Equal(Dirtside.Places.PlacePass.GrownTone, Dirtside.Places.PlacePass.RayTone(points, true));
        Assert.Equal(Dirtside.Places.PlacePass.RayColour, Dirtside.Places.PlacePass.RayTone([], false));
    }

    [Fact]
    public void The_chessboard_gives_every_pixel_a_bounce_ray_in_two_frames()
    {
        for (var frame = 0; frame < 5; frame++)
        {
            var sent = 0;
            for (var y = 0; y < 9; y++)
            for (var x = 0; x < 11; x++)
            {
                Assert.True(RtAmbientPass.BounceHere(x, y, frame, 1));                                                        // every pixel, every frame
                Assert.True(RtAmbientPass.BounceHere(x, y, frame, 2) ^ RtAmbientPass.BounceHere(x, y, frame + 1, 2), $"{x},{y} frame {frame}"); // one frame in two, never neither
                if (RtAmbientPass.BounceHere(x, y, frame, 2))
                {
                    sent++;
                    // its four neighbours wait this frame (so a waiting pixel with nothing remembered has four that sent one: ambBeside)
                    Assert.False(RtAmbientPass.BounceHere(x + 1, y, frame, 2)); Assert.False(RtAmbientPass.BounceHere(x, y + 1, frame, 2));
                }
            }
            Assert.InRange(sent, 49, 50); // half of 99
        }
        var glsl = Flat(Shader);
        Assert.Contains("bool ambBounceHere(ivec2 hp) { return rt.counts.y < 1.5 || ((hp.x + hp.y + int(rt.frame.x)) & 1) == 0; }", glsl);
        // the frame number the shader reads goes up by one each frame, and the budget's number is the one it reads
        Assert.Equal(7f, RtUniforms.From(new RayBudget(), 7, 0).Frame.X);
        Assert.Equal(2f, RtUniforms.From(new RayBudget { GiEvery = 2 }, 0, 0).Counts.Y); Assert.Equal(1, new RayBudget().GiEvery);
        Assert.Contains("_uniforms.As<RtUniforms>()[0] = RtUniforms.From(Budget, _frame++, count, Focus);", Flat(File.ReadAllText(Path.Combine(B5ContractsTests.Repo(), "src", "Dirtside", "Render", "Rt", "RayScene.cs"))));
        // a pixel that waits keeps what it remembered whole, or takes its neighbours'; one with a ray blends as the occlusion does
        Assert.Contains("result.rgb = now.r >= 0.0 ? mix(now.rgb, lit / litWeight, keep) : lit / litWeight;", glsl);
        Assert.Contains("if (result.r < 0.0) result.rgb = ambBeside(hp, halfSize);", glsl);
        Assert.Contains("#define AMB_NONE -1.0", Shader);
    }

    [Fact]
    public void The_bounce_ray_is_the_first_occlusion_ray_gone_further()
    {
        var glsl = Flat(Shader);
        var budget = new RayBudget(); Assert.Equal(40f, budget.GiDistance); Assert.Equal(1f, budget.BounceShare);
        var u = RtUniforms.From(budget, 0, 0); Assert.Equal(40f, u.Distances.Z); Assert.Equal(1f, u.Biases.Z);
        Assert.Contains("if (!rtClosest(o, d, 0.02, rt.distances.z, RT_ALL, far, custom))", glsl);   // RayBudget.GiDistance; not what the cut-away view hides
        Assert.Single(Regex.Matches(Shader, @"\brtClosest\("));
        Assert.Contains("bounce = ambBounce(o, ambRay(n, t, b, u1, u2, 0), far); if (far < rt.distances.y) hits += 1.0; first = 1;", glsl);
        Assert.Contains("for (int i = first; i < count; i++)", glsl);
        // a ray that finds nothing brings the sky's fill light, as shade() always counted it: the sky as drawn is far darker than that
        Assert.Contains("far = 1e9; return ambSky(d);", glsl);
        Assert.Contains("vec3 ambSky(vec3 d) { return mix(frame.groundColour.rgb, frame.skyColour.rgb, smoothstep(-0.15, 0.0, d.y)); }", glsl);
        Assert.DoesNotContain("skyRadiance(", Regex.Replace(Shader, @"//[^\n]*", ""));
        // what it finds is lit by the sun (one ray), the sky, the point lights unshadowed, and its own fire; and one ray never leaves a white speck
        Assert.Contains("for (uint bits = pointLightsAt(hit); bits != 0u; bits &= bits - 1u)", glsl);
        Assert.Contains("rtSunPlain(hit + back * 0.05 + (ground ? vec3(0.0, 0.05, 0.0) : vec3(0.0)), mask)", glsl);
        Assert.Contains("return min(colour, vec3(6.0 / max(frame.lookFog.z, 0.1)));", glsl);
        // out: how far the light is to be believed, none where nothing was traced, fading towards where rays stop being sent
        Assert.Contains("imageStore(ambBounceOut, px, vec4(0.0));", glsl);
        Assert.Contains("float believed = bounce.r >= 0.0 ? 1.0 - smoothstep(AMB_FADE_FROM, AMB_FADE_TO, max(from.x, from.y)) : 0.0;", glsl);
        Assert.Contains("#define AMB_FADE_TO 384.0", Shader);
        Assert.Contains("return m < 96.0 ? 0.05 : m < 384.0 ? 0.3 : 1.2;", File.ReadAllText(Path.Combine(ShaderLoader.Folder, "rt.glsl"))); // the same 384 m: past it no ray is sent
        var pass = Flat(File.ReadAllText(Path.Combine(B5ContractsTests.Repo(), "src", "Dirtside", "Render", "Rt", "RtAmbientPass.cs")));
        Assert.Contains("Clear(commands, Bounce, 0f, 0f);", pass);
    }

    [Fact]
    public void Surfaces_take_the_bounce_light_and_lights_cast_shadows_but_liquids_do_not_mirror()
    {
        var folder = ShaderLoader.Folder;
        // v0.1.5: the ray-traced lines of each file (a card without rays has v0.1.4's: V015RtTests)
        var lighting = Flat(V015RtTests.Variant(File.ReadAllText(Path.Combine(folder, "lighting.glsl")), rays: true)); var rt = Flat(V015RtTests.Variant(File.ReadAllText(Path.Combine(folder, "rt.glsl")), rays: true));
        // ambient: the traced light where a drawn pixel has it, by the budget's share; other stages and the held view keep the two-colour sky
        Assert.Contains("colour += diffuseColour * rtAmbient(irradiance, occlusion, s.occlusion, n, normalize(s.geometricNormal));", lighting);
        Assert.Matches(@"vec3 rtAmbient\(vec3 hemisphere, float occlusion, float own, vec3 n, vec3 ng\) \{ #ifdef STAGE_FRAGMENT if \(!rtSkip && rt\.biases\.z > 0\.0\)", rt);
        Assert.Contains("return mix(hemisphere * occlusion, bounce.rgb * (own * bumps), clamp(rt.biases.z * bounce.a, 0.0, 1.0));", rt);
        Assert.Contains("#endif return hemisphere * occlusion; }", rt);
        // point lights: the strongest two (RayBudget.LightShadows), or one by chance standing for all; bolts: the strongest, near the camera
        var budget = new RayBudget(); Assert.Equal(2, budget.LightShadows); Assert.Equal(25f, budget.BoltShadowRange);
        var u = RtUniforms.From(budget, 0, 0); Assert.Equal(2f, u.Counts.Z); Assert.Equal(25f, u.Counts.W);
        Assert.Contains("rtLightsBegin(int(rt.counts.z + 0.5), rt.counts.z < 1.5);", lighting);
        Assert.Contains("colour += adds; rtLightNote(adds, lp.xyz, rtLightStop(lp.w), noise);", lighting);
        Assert.Contains("rtLightsBegin(dot(frame.camera.xyz - p, frame.camera.xyz - p) < rt.counts.w * rt.counts.w ? 1 : 0, false);", lighting);
        Assert.Contains("colour += adds; rtLightNote(adds, d + p, 0.15, noise);", lighting);
        Assert.Equal(2, Regex.Matches(lighting, @"colour -= rtLightsBack\(p, s\.geometricNormal\);").Count);
        Assert.Contains("rtLightRays = rtSkip ? 0 : clamp(rays, 0, 2);", rt);                                            // the held view traces nothing
        Assert.Contains("if (fract(noise * 7.31 + rtLightSeen * 0.618034) * rtLightWeighAll < weigh)", rt);             // by chance: by its share of all so far
        Assert.Contains("if (rtLightByChance) return rtLightStopped(o, rtLightAtA, mask) ? rtLightSum : back;", rt);     // stopped: all that was noted goes back
        Assert.Contains("if (rtLightRays > 1 && rtLightWeighB > 0.0 && rtLightStopped(o, rtLightAtB, mask)) back += rtLightAddB;", rt);
        Assert.Contains("return far - at.w > 0.05 && rtHit(o, d / far, 0.0, far - at.w, mask);", rt);                    // the ray stops short of the light
        Assert.Contains("float rtLightStop(float reach) { return clamp(0.06 * reach, 0.15, 1.0); }", rt);

        // not done, by the owner's words: reflections in liquids. The liquid's look has the traced sun shadow and nothing else of this.
        var liquid = File.ReadAllText(Path.Combine(folder, "liquid_look.glsl"));
        Assert.Contains("float shadow = sunShadow(p, geo, noise);", liquid);
        foreach (var word in new[] { "rtClosest", "rtBounce", "rtAmbient", "rtLight", "rtHit", "rayQuery" }) Assert.DoesNotContain(word, liquid);
        foreach (var file in Directory.EnumerateFiles(folder, "liquid*"))
            Assert.DoesNotContain("rtClosest", File.ReadAllText(file));
        // only the ambient pass asks what a ray found
        var askers = Directory.EnumerateFiles(folder).Where(f => Path.GetFileName(f) != "rt.glsl" && Regex.IsMatch(File.ReadAllText(f), @"\brtClosest\(")).Select(Path.GetFileName).ToArray();
        Assert.Equal(new[] { "rt_ambient.comp" }, askers);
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
