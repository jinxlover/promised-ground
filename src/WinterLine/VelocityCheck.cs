using System.Numerics;
using WinterLine.Gfx;
using WinterLine.Render;
using WinterLine.Scene;

namespace WinterLine;

/// <summary>
/// --velocity-check: the GPU velocity target against its CPU definition (Render/Velocity.cs), offscreen. The animated
/// squad is drawn under a still camera twice at the same scene time: once with last frame = this frame (every soldier
/// pixel must read 0), once with every soldier's last-frame model matrix 1 m to the camera's left (every soldier pixel
/// must read the projected offset of its own surface point within 0.5 px). Surface points come from the depth
/// buffer, unprojected with the frame's jittered matrix. Exit 0 = both pass.
/// </summary>
public static class VelocityCheck
{
    public const float Tolerance = 0.5f;

    public static int Run(Quality quality)
    {
        var assets = LookTestAssets.Load(animated: true);
        var gpu = GpuContext.CreateHeadless();
        var failures = new List<string>();
        try
        {
            using var world = new LookTestWorld(gpu, assets, 1920, 1080, quality, particles: false);
            var camera = OrbitCamera.Preset("soldiers");
            camera.Ground = world.Terrain.CameraHeight;
            var post = FrameRenderer.SettingsFor(camera, world.Aspect, world.Height, quality.DofTaps);
            const float time = 0.5f;

            world.Renderer.ResetHistory();
            world.TestPreviousOffset = Vector3.Zero;
            world.Render(camera, time, 0, post, previousTime: time);
            Measure(world, Vector3.Zero, "still squad, still camera", failures);

            world.TestPreviousOffset = -camera.Right;
            world.Render(camera, time, 1, post, previousTime: time);
            Measure(world, -camera.Right, "squad moved 1 m to the right since last frame", failures);
        }
        finally
        {
            gpu.Dispose();
        }
        if (gpu.ValidationErrorCount > 0)
            failures.Add($"{gpu.ValidationErrorCount} Vulkan validation error(s)");
        foreach (var f in failures)
            Console.Error.WriteLine($"Velocity check failed: {f}");
        Console.WriteLine(failures.Count == 0 ? "Velocity check passed." : "Velocity check FAILED.");
        return failures.Count == 0 ? 0 : 1;
    }

    private static void Measure(LookTestWorld world, Vector3 previousOffset, string what, List<string> failures)
    {
        var renderer = world.Renderer;
        var velocity = renderer.Scene.ReadVelocity(renderer.LastVelocitySlot);
        var depth = renderer.Scene.ReadDepth();
        int w = world.Width, h = world.Height;
        var viewProj = renderer.LastViewProj; // the camera did not move: last frame's matrix is the same
        Matrix4x4.Invert(renderer.LastJitteredViewProj, out var inverse);
        var count = 0;
        var worst = 0f;
        var sum = Vector2.Zero;
        var expectedSum = Vector2.Zero;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var v = velocity[y * w + x];
            if (v.X >= Velocity.None * 0.5f)
                continue;
            var ndc = new Vector4((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h * 2f - 1f, depth[y * w + x], 1f);
            var p = Vector4.Transform(ndc, inverse);
            var surface = new Vector3(p.X, p.Y, p.Z) / p.W;
            var expected = Velocity.ScreenOffset(surface, surface + previousOffset, viewProj, viewProj, w, h);
            worst = MathF.Max(worst, Vector2.Distance(v, expected));
            sum += v;
            expectedSum += expected;
            count++;
        }
        var mean = count > 0 ? sum / count : Vector2.Zero;
        var expectedMean = count > 0 ? expectedSum / count : Vector2.Zero;
        Console.WriteLine(FormattableString.Invariant(
            $"Velocity check, {what}: {count} soldier pixels, mean ({mean.X:F2}, {mean.Y:F2}) px, expected ({expectedMean.X:F2}, {expectedMean.Y:F2}) px, worst pixel {worst:F3} px off"));
        if (count < 2000)
            failures.Add($"{what}: only {count} pixels carry a velocity (the squad should cover far more)");
        if (worst > Tolerance)
            failures.Add(FormattableString.Invariant($"{what}: a pixel is {worst:F3} px from its expected velocity (limit {Tolerance} px)"));
    }
}
