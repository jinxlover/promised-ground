using System.Numerics;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 4, b4-lens: the camera's lens and eye override for direct control. Crash-and-break checks only.</summary>
public class LensTests
{
    private const float Wide = 16f / 9f;

    /// <summary>Build 3's orbit matrices, written out by hand: the commander's picture must not move by a single bit.</summary>
    private static Matrix4x4 Build3ViewProj(OrbitCamera c, float aspect)
    {
        static float R(float d) => d * MathF.PI / 180f;
        var yaw = R(c.YawDeg); var pitch = R(c.PitchDeg);
        var back = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var distance = c.ViewWidthMetres / 2f / (MathF.Tan(R(18f) / 2f) * aspect);
        var view = Matrix4x4.CreateLookAt(c.Focus + back * distance, c.Focus, Vector3.UnitY);
        var f = 1f / MathF.Tan(R(18f) / 2f);
        var projection = new Matrix4x4(f / aspect, 0f, 0f, 0f, 0f, -f, 0f, 0f, 0f, 0f, 0f, -1f, 0f, 0f, 0.5f, 0f);
        return view * projection;
    }

    [Fact]
    public void Default_orbit_matrices_are_exactly_build_3s_and_come_back_after_direct_control()
    {
        foreach (var name in new[] { "wide", "medium", "extreme", "treeline", "above" })
        {
            var camera = OrbitCamera.Preset(name);
            var before = camera.ViewProj(Wide);
            Assert.Equal(Build3ViewProj(camera, Wide), before);
            Assert.Equal(Lens.Orbit, camera.Lens);

            // T: first person, over the shoulder, back to the commander, each from one frame to the next.
            var cut = camera.Cut;
            camera.Lens = Lens.Direct(70, 1200); camera.SetEye(new Vector3(3, 1.65f, 4), new Vector3(0, 0, -1));
            Assert.NotEqual(before, camera.ViewProj(Wide));
            var first = camera.Cut; camera.SetEye(new Vector3(3.01f, 1.65f, 4.01f), new Vector3(0, 0, -1)); Assert.Equal(first, camera.Cut); // walking: no cut
            camera.Lens = Lens.Direct(72, 1200); Assert.Equal(first, camera.Cut); // a lens eased a little: no cut
            camera.SetEye(new Vector3(3.6f, 2.05f, 6.2f), new Vector3(0, -0.1f, -1)); Assert.True(camera.Cut > first); // to the shoulder: a cut
            var width = camera.ViewWidthMetres; camera.ViewWidthMetres = 12; Assert.Equal(0f, FrameRenderer.SettingsFor(camera, Wide, 1080, 8).DofPixels); camera.ViewWidthMetres = width; // no film blur at a driven eye
            camera.ClearEye(); camera.Lens = Lens.Orbit;
            Assert.True(camera.Cut > cut);
            Assert.Equal(before, camera.ViewProj(Wide));
            Assert.Equal(Build3ViewProj(camera, Wide), camera.ViewProj(Wide));
        }

        // The passes' pixels per radian through the default frame are Build 3's to the bit.
        var info = new FrameInfo(Matrix4x4.Identity, Vector3.Zero, 0, 0, new CascadeSet([], [], [], 16), 1080);
        Assert.Equal(1080 / 2f / MathF.Tan(18f * MathF.PI / 360f), info.PixelsPerRadian);
        Span<Vector4> planes = stackalloc Vector4[6]; planes[4] = new Vector4(1, 2, 3, 4);
        info.ClampFar(planes); Assert.Equal(new Vector4(1, 2, 3, 4), planes[4]);
    }

    [Fact]
    public void The_eye_override_looks_along_the_forward_it_is_given()
    {
        var camera = OrbitCamera.Preset("medium");
        var steer = BattleData.Load().Steer;
        camera.Lens = Lens.Direct(steer.Fov, steer.FarClamp);
        Assert.Equal((70f, Lens.DirectNear, steer.FarClamp), (camera.FovDeg, camera.Near, camera.Far));
        // v0.1.5 (fp; Build 5 note 5: things past 1200 m vanished): a driven view sees to the far side of the largest planet.
        var most = BattleData.Load().Planet.Sizes.Max(z => z.Across) * MathF.Sqrt(2); Assert.True(camera.Far >= most, $"a driven view draws {camera.Far:0} m, the largest planet is {most:0} m corner to corner");

        var eye = new Vector3(10, 1.65f, -4); var forward = Vector3.Normalize(new Vector3(1, -0.2f, 2));
        camera.SetEye(eye, forward * 3);
        Assert.Equal(eye, camera.Position(Wide));
        Assert.True(Vector3.Distance(forward, camera.Forward) < 1e-5f);
        Assert.True(MathF.Abs(Vector3.Dot(camera.Right, forward)) < 1e-5f && camera.Right.Y == 0);
        Assert.True(Vector3.Cross(camera.Right, camera.Forward).Y > 0); // the right stays on the right: up is up

        // A point straight ahead lands in the middle of the picture, in front of the near plane.
        var clip = Vector4.Transform(new Vector4(eye + forward * 50, 1), camera.ViewProj(Wide));
        Assert.True(clip.W > 0 && MathF.Abs(clip.X / clip.W) < 1e-4f && MathF.Abs(clip.Y / clip.W) < 1e-4f);
        // The 70 degree lens: a point 35 degrees up from the axis lies on the top edge of the picture.
        var up = Vector3.Cross(camera.Right, camera.Forward);
        var edge = Vector4.Transform(new Vector4(eye + (forward + up * MathF.Tan(35f * MathF.PI / 180f)) * 20, 1), camera.ViewProj(Wide));
        Assert.Equal(-1f, edge.Y / edge.W, 3);

        // Straight down, nothing, or no number at all: a usable view, never NaN.
        foreach (var odd in new[] { -Vector3.UnitY, Vector3.Zero, new Vector3(float.NaN, 0, 1) })
        {
            camera.SetEye(eye, odd);
            var m = camera.ViewProj(Wide);
            Assert.False(float.IsNaN(m.M11 + m.M22 + m.M33 + m.M43 + m.M41 + m.M42));
        }

        // The far limit (steer.json farClamp): things past it are left out, things inside are kept.
        camera.SetEye(eye, forward);
        var info = new FrameInfo(camera.ViewProj(Wide), eye, 0, 0, new CascadeSet([], [], [], 16), 1080, Far: camera.Far, Forward: camera.Forward, FovDeg: camera.FovDeg);
        Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(info.ViewProj, planes); info.ClampFar(planes);
        Assert.True(MeshPass.SphereVisible(planes, eye + forward * camera.Far * 0.9f, 5));
        Assert.False(MeshPass.SphereVisible(planes, eye + forward * camera.Far * 1.1f, 5));
        Assert.True(info.Beyond(eye + forward * camera.Far * 1.1f, 5) && !info.Beyond(eye + forward * camera.Far * 0.9f, 5));

        // Shadow cascades fitted to a driven lens stop at its far limit (the sun is the planet's, read from planet.json "look"). The ray-traced
        // build traces the sun instead and no longer draws the cascades (FrameRenderer); the fit is still made, so it is still checked.
        camera.Lens = Lens.Direct(70, 1200);
        var sun = SunLight.From(Dirtside.Sim.Battle.BattleData.Load().Look);
        var fit = ShadowCascades.FitDetailed(camera, Wide, sun, 4, 2048, (2f, 8000f));
        Assert.All(fit.Radius, r => Assert.True(float.IsFinite(r) && r > 0));
        camera.Lens = Lens.Direct(70, 100000);
        var open = ShadowCascades.FitDetailed(camera, Wide, sun, 4, 2048, (2f, 8000f));
        Assert.True(fit.Radius[3] < open.Radius[3] * 0.5f);
    }

    [Fact]
    public void Switching_lens_and_eye_each_frame_allocates_nothing()
    {
        var camera = OrbitCamera.Preset("wide");
        var direct = Lens.Direct(70, 1200); var scope = Lens.Direct(15, 1200);
        Span<Vector4> planes = stackalloc Vector4[6];
        void Frame(int i, Span<Vector4> planes)
        {
            if (i % 3 == 0) { camera.ClearEye(); camera.Lens = Lens.Orbit; }
            else { camera.Lens = i % 3 == 1 ? direct : scope; camera.SetEye(new Vector3(i, 1.65f, 0), new Vector3(MathF.Sin(i), -0.1f, MathF.Cos(i))); }
            var m = camera.ViewProj(Wide); var e = camera.Position(Wide); _ = camera.Right; _ = camera.Forward; _ = camera.Distance(Wide);
            var info = new FrameInfo(m, e, 0, i, null!, 1080, Far: camera.Far, Forward: camera.Forward, FovDeg: camera.FovDeg);
            MeshPass.FrustumPlanes(m, planes); info.ClampFar(planes); _ = info.PixelsPerRadian; _ = info.Beyond(e, 1);
        }
        for (var i = 0; i < 50; i++) Frame(i, planes);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 2000; i++) Frame(i, planes);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
