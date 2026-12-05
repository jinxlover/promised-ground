using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Tests;

public class CameraTests
{
    private const float Wide = 16f / 9f;
    private static readonly Terrain Ground = Terrain.Generate(1);

    public static TheoryData<float, float> ZoomAndPitchLimits => new()
    {
        { OrbitCamera.MinViewWidth, OrbitCamera.MinPitch },
        { OrbitCamera.MinViewWidth, OrbitCamera.MaxPitch },
        { OrbitCamera.MaxViewWidth, OrbitCamera.MinPitch },
        { OrbitCamera.MaxViewWidth, OrbitCamera.MaxPitch },
    };

    [Fact]
    public void Zoom_clamps_to_12_and_1600_metres()
    {
        var camera = OrbitCamera.Preset("wide");

        camera.Zoom(1000f);
        Assert.Equal(1600f, camera.ViewWidthMetres);

        camera.Zoom(0.0001f);
        Assert.Equal(12f, camera.ViewWidthMetres);

        camera.ViewWidthMetres = 5f;
        Assert.Equal(12f, camera.ViewWidthMetres);
    }

    [Fact]
    public void Zoom_scales_the_view_width()
    {
        var camera = OrbitCamera.Preset("medium");
        camera.Zoom(1.5f);
        Assert.Equal(60f, camera.ViewWidthMetres, 3);
    }

    [Fact]
    public void Pitch_clamps_to_12_and_75_degrees()
    {
        var camera = OrbitCamera.Preset("wide");

        camera.PitchDeg = 10f;
        Assert.Equal(12f, camera.PitchDeg);

        camera.PitchDeg = 89f;
        Assert.Equal(75f, camera.PitchDeg);
    }

    [Fact]
    public void Presets_have_the_planned_widths_fov_and_pitch()
    {
        Assert.Equal(18f, OrbitCamera.VerticalFovDeg);
        Assert.Equal(40f, OrbitCamera.Preset("medium").ViewWidthMetres);
        Assert.Equal(12f, OrbitCamera.Preset("extreme").ViewWidthMetres);
        // Wide was matched to screenshot 1 (see the task 2 report), so only its range is fixed here.
        Assert.InRange(OrbitCamera.Preset("wide").ViewWidthMetres, 60f, 90f);
        foreach (var view in new[] { "wide", "medium", "extreme" })
            Assert.InRange(OrbitCamera.Preset(view).PitchDeg, OrbitCamera.MinPitch, OrbitCamera.MaxPitch);
    }

    [Fact]
    public void Unknown_preset_throws()
    {
        Assert.Throws<ArgumentException>(() => OrbitCamera.Preset("closeup"));
    }

    [Theory]
    [MemberData(nameof(ZoomAndPitchLimits))]
    public void Camera_stays_3_m_above_the_ground_at_the_zoom_and_pitch_limits(float width, float pitch)
    {
        foreach (var focus in Foci())
        foreach (var yaw in Yaws())
        {
            var camera = new OrbitCamera { Focus = focus, YawDeg = yaw, PitchDeg = pitch, ViewWidthMetres = width, Ground = Ground.Height };
            var position = camera.Position(Wide);
            Assert.True(position.Y >= Ground.Height(position.X, position.Z) + 3f,
                $"camera at {position} is below 3 m clearance (focus {focus}, yaw {yaw})");
        }
    }

    [Theory]
    [MemberData(nameof(ZoomAndPitchLimits))]
    public void Near_plane_never_cuts_into_the_ground(float width, float pitch)
    {
        foreach (var focus in Foci())
        foreach (var yaw in Yaws())
        {
            var camera = new OrbitCamera { Focus = focus, YawDeg = yaw, PitchDeg = pitch, ViewWidthMetres = width };
            foreach (var corner in camera.NearPlaneCorners(Wide))
                Assert.True(corner.Y > Ground.Height(corner.X, corner.Z) + 1f,
                    $"near-plane corner {corner} is within 1 m of the ground (focus {focus}, yaw {yaw})");
        }
    }

    [Fact]
    public void Ground_hook_pulls_the_camera_back_over_a_high_obstacle()
    {
        // A 30 m wall of "ground" everywhere: the camera must back off along its view line, not sink into it.
        var camera = new OrbitCamera
        {
            Focus = Vector3.Zero, PitchDeg = 25f, ViewWidthMetres = 12f, Ground = (_, _) => 30f,
        };
        var position = camera.Position(Wide);
        Assert.True(position.Y >= 33f, $"camera at {position}");

        var view = Vector3.Normalize(camera.Focus - position);
        var unhooked = new OrbitCamera { Focus = Vector3.Zero, PitchDeg = 25f, ViewWidthMetres = 12f };
        var expected = Vector3.Normalize(camera.Focus - unhooked.Position(Wide));
        Assert.True(Vector3.Dot(view, expected) > 0.9999f, "the view direction must not change");
    }

    [Theory]
    [InlineData("wide")]
    [InlineData("medium")]
    [InlineData("extreme")]
    public void ViewProj_puts_the_focus_in_the_centre_and_spans_the_view_width(string view)
    {
        var camera = OrbitCamera.Preset(view);
        var viewProj = camera.ViewProj(Wide);

        var centre = Project(camera.Focus, viewProj);
        Assert.Equal(0f, centre.X, 3);
        Assert.Equal(0f, centre.Y, 3);
        Assert.InRange(centre.Z, 0f, 1f);

        // The camera's right vector is horizontal; half the view width to the right lands on the screen edge.
        var yaw = camera.YawDeg * MathF.PI / 180f;
        var right = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        var edge = Project(camera.Focus + right * (camera.ViewWidthMetres / 2f), viewProj);
        Assert.Equal(1f, edge.X, 2);
    }

    [Fact]
    public void World_up_is_screen_up_and_nearer_is_larger_depth()
    {
        var camera = OrbitCamera.Preset("medium");
        var viewProj = camera.ViewProj(Wide);

        var above = Project(camera.Focus + Vector3.UnitY * 2f, viewProj);
        Assert.True(above.Y < 0f, "Vulkan NDC y points down, so a point above the focus has negative y");

        var toward = Vector3.Normalize(camera.Position(Wide) - camera.Focus);
        var nearer = Project(camera.Focus + toward * 5f, viewProj);
        var centre = Project(camera.Focus, viewProj);
        Assert.True(nearer.Z > centre.Z, "reversed Z: nearer points have larger depth");
    }

    private static Vector3 Project(Vector3 world, Matrix4x4 viewProj)
    {
        var clip = Vector4.Transform(new Vector4(world, 1f), viewProj);
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    private static IEnumerable<float> Yaws() => [0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f];

    private static IEnumerable<Vector3> Foci()
    {
        yield return Vector3.Zero;
        yield return new Vector3(Terrain.PatchHalfX, 0f, Terrain.PatchHalfZ);
        yield return new Vector3(-Terrain.PatchHalfX, 0f, -Terrain.PatchHalfZ);
        // On the trench floor: the lowest focus the scene has.
        var trench = Ground.TrenchCentreline[Ground.TrenchCentreline.Count / 2];
        yield return new Vector3(trench.X, Ground.Height(trench.X, trench.Y), trench.Y);
    }
}
