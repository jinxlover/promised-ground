using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class ShadowCascadeTests
{
    private const float Wide = 16f / 9f;
    private const int Count = 4;

    public static TheoryData<string> Presets => new() { "wide", "medium", "extreme" };

    // Camera ray through a screen point (sx, sy in [-1, 1], +sy up) hitting the horizontal plane y = height.
    private static Vector3 ScreenToPlane(OrbitCamera camera, float aspect, float sx, float sy, float height)
    {
        var eye = camera.Position(aspect);
        var forward = -camera.Backward;
        var right = camera.Right;
        var up = Vector3.Cross(right, forward);
        var tanHalf = MathF.Tan(OrbitCamera.VerticalFovDeg * MathF.PI / 360f);
        var dir = Vector3.Normalize(forward + right * (sx * tanHalf * aspect) + up * (sy * tanHalf));
        var t = (height - eye.Y) / dir.Y;
        Assert.True(t > 0f, "screen ray does not reach the plane");
        return eye + dir * t;
    }

    private static Vector3 ToCascade(Matrix4x4 m, Vector3 p)
    {
        var c = Vector4.Transform(new Vector4(p, 1f), m);
        return new Vector3(c.X, c.Y, c.Z) / c.W;
    }

    // What lighting.glsl can actually use: a cascade counts only where max(|x|, |y|) < UsableEdge, and the lookup
    // is first lifted by the normal offset (1.5 texels along the normal + 0.5 toward the sun = at most 2 texels).
    private static readonly float ShaderMargin = 1f - ShadowCascades.UsableEdge + 2f * 2f / ShadowCascades.Resolution;

    private static bool Inside(Vector3 ndc, float margin = 0f) =>
        MathF.Abs(ndc.X) <= 1f - margin && MathF.Abs(ndc.Y) <= 1f - margin && ndc.Z >= 0f && ndc.Z <= 1f;

    [Theory]
    [MemberData(nameof(Presets))]
    public void Fit_returns_the_requested_number_of_cascades(string preset)
    {
        var cascades = ShadowCascades.Fit(OrbitCamera.Preset(preset), Wide, SunLight.LookTest, Count);
        Assert.Equal(Count, cascades.Length);
    }

    [Theory]
    [MemberData(nameof(Presets))]
    public void Four_cascades_cover_every_corner_and_every_point_of_the_view(string preset)
    {
        var camera = OrbitCamera.Preset(preset);
        var cascades = ShadowCascades.Fit(camera, Wide, SunLight.LookTest, Count);

        // From the bottom of the receiver slab (deep crater) through the trench floor and the ground to its top
        // (sandbags, a tank): both ends of the split range must be reached.
        foreach (var height in new[] { -ShadowCascades.ReceiverBelow, -Terrain.TrenchDepth - 0.1f, 0f, 2.5f, ShadowCascades.ReceiverAbove })
        for (var iy = 0; iy <= 8; iy++)
        for (var ix = 0; ix <= 8; ix++)
        {
            var p = ScreenToPlane(camera, Wide, ix / 4f - 1f, iy / 4f - 1f, height);
            Assert.True(cascades.Any(m => Inside(ToCascade(m, p), ShaderMargin)),
                $"{preset}: screen ({ix / 4f - 1f:F2}, {iy / 4f - 1f:F2}) at y={height} -> {p} is in no cascade");
        }
    }

    [Theory]
    [MemberData(nameof(Presets))]
    public void Tall_casters_up_sun_of_a_covered_point_are_inside_the_depth_range(string preset)
    {
        var camera = OrbitCamera.Preset(preset);
        var sun = SunLight.LookTest;
        var cascades = ShadowCascades.Fit(camera, Wide, sun, Count);

        foreach (var (sx, sy) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f), (0f, 0f) })
        {
            var receiver = ScreenToPlane(camera, Wide, sx, sy, 0f);
            // The top of a 20 m tree or smoke column whose shadow falls on the receiver.
            var caster = receiver + sun.Direction * (20f / sun.Direction.Y);
            var cascade = cascades.First(m => Inside(ToCascade(m, receiver), ShaderMargin));
            var z = ToCascade(cascade, caster).Z;
            Assert.True(z is >= 0f and <= 1f, $"{preset}: caster above ({sx}, {sy}) has cascade depth {z}");
        }
    }

    [Theory]
    [MemberData(nameof(Presets))]
    public void Moving_the_focus_by_a_centimetre_moves_each_cascade_by_whole_texels(string preset)
    {
        var sun = SunLight.LookTest;
        foreach (var step in new[] { new Vector3(0.01f, 0f, 0f), new Vector3(0f, 0f, 0.01f), new Vector3(0.01f, 0f, -0.007f) })
        {
            var a = OrbitCamera.Preset(preset);
            var b = OrbitCamera.Preset(preset);
            b.Focus += step;
            var before = ShadowCascades.Fit(a, Wide, sun, Count);
            var after = ShadowCascades.Fit(b, Wide, sun, Count);

            for (var i = 0; i < Count; i++)
            {
                Vector2? shift = null;
                foreach (var p in new[] { Vector3.Zero, new Vector3(30f, 0f, -20f), new Vector3(-12f, 2f, 9f), a.Focus })
                {
                    var d = ToCascade(after[i], p) - ToCascade(before[i], p);
                    var texels = new Vector2(d.X, d.Y) * (ShadowCascades.Resolution / 2f);
                    Assert.True(MathF.Abs(texels.X - MathF.Round(texels.X)) < 0.02f
                                && MathF.Abs(texels.Y - MathF.Round(texels.Y)) < 0.02f,
                        $"{preset} cascade {i}: step {step} moved the map by {texels} texels (not whole)");
                    // The same shift everywhere: size and orientation did not change.
                    shift ??= texels;
                    Assert.True(Vector2.Distance(shift.Value, texels) < 0.02f,
                        $"{preset} cascade {i}: shift {texels} differs from {shift} elsewhere (scale changed)");
                }
            }
        }
    }

    [Fact]
    public void Look_test_sun_is_low_and_shadows_fall_toward_the_lower_right_of_the_default_view()
    {
        var sun = SunLight.LookTest;
        var elevation = MathF.Asin(sun.Direction.Y) * 180f / MathF.PI;
        Assert.InRange(elevation, 15f, 21f);
        Assert.Equal(1f, sun.Direction.Length(), 3);
        // Default view: +X is screen right, +Z is toward the camera (screen bottom). Shadows run away from the sun.
        var shadow = -sun.Direction;
        Assert.True(shadow.X > 0f && shadow.Z > 0f, $"shadow direction {shadow}");
    }

    [Fact]
    public void Shader_uses_the_same_usable_cascade_edge_as_the_fit()
    {
        string? path = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null && path is null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "WinterLine", "shaders", "lighting.glsl");
            if (File.Exists(candidate)) path = candidate;
        }
        var shader = File.ReadAllText(path ?? throw new FileNotFoundException("lighting.glsl"));
        var edge = ShadowCascades.UsableEdge.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains($"#define CASCADE_USABLE_EDGE {edge}", shader);
        Assert.DoesNotContain("0.96", shader.Replace($"#define CASCADE_USABLE_EDGE {edge}", ""));
    }

    [Fact]
    public void Fit_rejects_a_cascade_count_below_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ShadowCascades.Fit(OrbitCamera.Preset("wide"), Wide, SunLight.LookTest, 0));
    }
}
