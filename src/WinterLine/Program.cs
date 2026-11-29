using System.Globalization;
using WinterLine;
using WinterLine.Assets;
using WinterLine.Gfx;
using WinterLine.Render;
using WinterLine.Scene;

const string Usage =
    "usage: WinterLine --capture <out.png> [--width N] [--height N] [--view NAME] [--time SECONDS] [--quality NAME]\n" +
    "                  [--pan METRES [--seconds S] [--fps N]]   (pan: writes out_0000.png... while the camera pans right)\n" +
    "                  [--clip SECONDS [--fps N]]               (clip: out_0000.png... from --time, each a full capture)\n" +
    "                  [--blasts N]                             (N hero blasts at once instead of the look-test set)\n" +
    "                  [--particles on|off]                     (debris, sparks and snow; default on)";

CaptureOptions? capture;
try
{
    capture = Cli.ParseCapture(args);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine(Usage);
    return 2;
}

if (capture is null)
{
    Console.Error.WriteLine("The window mode is not built yet.");
    Console.Error.WriteLine(Usage);
    return 2;
}

OrbitCamera camera;
Quality quality;
try
{
    camera = OrbitCamera.Preset(capture.View);
    quality = Quality.Parse(capture.Quality);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}

// Top-level error path: a missing or damaged model exits 2, any other startup or render failure exits 1, each
// with one clear message instead of a crash inside the driver.
try
{
    return Run(capture, camera, quality);
}
catch (AssetException e)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}
catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or InvalidDataException)
{
    // A missing or damaged texture or shader file: the message names it.
    Console.Error.WriteLine(e.Message);
    return 1;
}
catch (Exception e)
{
    Console.Error.WriteLine($"Winter Line stopped: {e.Message}");
    return 1;
}

static int Run(CaptureOptions capture, OrbitCamera camera, Quality quality)
{
    var terrain = LookTest.CreateTerrain();
    camera.Ground = terrain.Height;
    var aspect = capture.Width / (float)capture.Height;

    // Scenery is read before the GPU starts, so a bad model file stops the run straight away.
    var scene = LookTestScene.Build(terrain, LookTest.Seed);
    var modelFolder = Path.Combine(AssetFolder.Find(), "models");
    var models = scene.ModelNames.Concat(LookTestScene.Revetments).Append("duckboard").Distinct()
        .ToDictionary(n => n, n => GlbLoader.Load(Path.Combine(modelFolder, n + ".glb")));
    var dressing = TrenchDressing.Build(terrain, LookTestScene.Revetments.Select(n => models[n]).ToList(), models["duckboard"], LookTest.Seed);
    var wires = LookTestScene.WireModel(scene.Wires);

    // Explosion volumes are read and checked before the GPU starts too (a bad .wlvol: AssetException, exit 2).
    var volumeFolder = Path.Combine(AssetFolder.Find(), "volumes");
    var volumeAssets = new List<(string, string, VolumeSequence)>();
    foreach (var name in new[] { LookTestBlasts.Blast, LookTestBlasts.Smoke })
    {
        var path = Path.Combine(volumeFolder, name + ".wlvol");
        volumeAssets.Add((name, path, VolumeAsset.Read(path)));
    }
    var blasts = capture.Blasts > 0
        ? LookTestBlasts.Bench(terrain.Height, capture.Blasts)
        : LookTestBlasts.Build(terrain.Height);

    var gpu = GpuContext.CreateHeadless();
    try
    {
        using var renderer = new FrameRenderer(gpu, capture.Width, capture.Height, terrain, quality);
        using var volumes = new VolumePass(gpu, renderer.Lighting, renderer.Scene, volumeAssets, quality.VolumeDivisor);
        volumeAssets.Clear(); // the voxel data now lives on the GPU
        volumes.Instances.AddRange(blasts);
        renderer.Volumes = volumes;
        using var meshes = new MeshPass(gpu, renderer.Lighting) { LodPixels = quality.LodPixels };
        foreach (var group in scene.Placements.GroupBy(p => p.Model))
            meshes.Draw(models[group.Key], group.Select(p => p.Transform).ToArray(), LookTestScene.FadesNearCamera(group.Key));
        meshes.Draw(dressing, [System.Numerics.Matrix4x4.Identity]);
        meshes.Draw(wires, [System.Numerics.Matrix4x4.Identity]);
        renderer.Opaque.Add(meshes);
        renderer.Casters.Add(meshes);
        using var particles = new ParticlePass(gpu, renderer.Lighting, renderer.Scene) { Camera = camera, Aspect = aspect };
        if (capture.Particles)
        {
            particles.AddBlasts(volumes, terrain.Height);
            renderer.Particles = particles;
        }
        var post = FrameRenderer.SettingsFor(camera, aspect, capture.Height, quality.DofTaps);
        // Explosion inspection views judge the effect itself, so depth of field is off there.
        if (OrbitCamera.IsVolumeInspection(capture.View))
            post = post with { DofPixels = 0f };
        var volumeTime = capture.TimeSeconds; // the time of the last frame drawn (for the summary line)
        // GPU timing: steady state with the real-time TAA blend, after a warm-up. Timestamps, not wall clock.
        renderer.ResetHistory();
        var sums = new Dictionary<string, double>();
        const int warmup = 8, timed = 24;
        for (var i = 0; i < warmup + timed; i++)
        {
            renderer.Render(camera, capture.TimeSeconds, i, post);
            if (i < warmup)
                continue;
            foreach (var (name, ms) in renderer.LastTimings)
                sums[name] = sums.GetValueOrDefault(name) + ms / timed;
        }
        var frameMs = sums.Values.Sum();

        if (capture.PanMetres > 0f)
        {
            // A pan as a player would see it: TAA running at its real-time blend, the camera moving right at a steady
            // speed. Frames are numbered from 0000 next to the given path.
            var frames = Math.Max(2, (int)MathF.Round(capture.Seconds * capture.Fps));
            var start = camera.Focus;
            var right = camera.Right;
            var stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(capture.OutPath))!,
                Path.GetFileNameWithoutExtension(capture.OutPath));
            renderer.ResetHistory();
            for (var i = 0; i < FrameRenderer.TaaJitterPhases; i++) // settle TAA before the first saved frame
                renderer.Render(camera, capture.TimeSeconds, i, post);
            for (var f = 0; f < frames; f++)
            {
                camera.Focus = start + right * (capture.PanMetres * f / frames);
                renderer.Render(camera, capture.TimeSeconds + f / (float)capture.Fps, FrameRenderer.TaaJitterPhases + f, post);
                PngWriter.Save(FormattableString.Invariant($"{stem}_{f:D4}.png"), capture.Width, capture.Height,
                    renderer.Output.ReadRgba8());
            }
            Console.WriteLine(FormattableString.Invariant(
                $"Pan: {frames} frames, {capture.PanMetres} m to the right over {capture.Seconds} s ({capture.PanMetres / frames * capture.Width / camera.ViewWidthMetres:F3} px per frame at the focus)"));
            camera.Focus = start;
        }
        else if (capture.ClipSeconds > 0f)
        {
            // A clip of the explosions over time: every frame is a full still capture at its own time, so the frames
            // (and a video joined from them) are the same every run.
            var frames = Math.Max(1, (int)MathF.Round(capture.ClipSeconds * capture.Fps));
            var stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(capture.OutPath))!,
                Path.GetFileNameWithoutExtension(capture.OutPath));
            for (var f = 0; f < frames; f++)
            {
                volumeTime = capture.TimeSeconds + f / (float)capture.Fps;
                Accumulate(renderer, camera, volumeTime, post);
                PngWriter.Save(FormattableString.Invariant($"{stem}_{f:D4}.png"), capture.Width, capture.Height,
                    renderer.Output.ReadRgba8());
            }
            Console.WriteLine(FormattableString.Invariant(
                $"Clip: {frames} frames at {capture.Fps} fps from t = {capture.TimeSeconds} s"));
        }
        else
        {
            Accumulate(renderer, camera, capture.TimeSeconds, post);
            PngWriter.Save(capture.OutPath, capture.Width, capture.Height, renderer.Output.ReadRgba8());
        }

        var position = camera.Position(aspect);
        var cascades = renderer.LastCascades!;
        Console.WriteLine(FormattableString.Invariant(
            $"View {capture.View}: width {camera.ViewWidthMetres} m, pitch {camera.PitchDeg} deg, yaw {camera.YawDeg} deg, camera at ({position.X:F1}, {position.Y:F1}, {position.Z:F1}); quality {quality.Name}"));
        Console.WriteLine(FormattableString.Invariant(
            $"Shadow cascades ({quality.ShadowResolution} px): texel {string.Join(" / ", Enumerable.Range(0, cascades.Radius.Length).Select(c => $"{cascades.TexelSize(c) * 100f:F1}"))} cm; depth of field {(post.DofPixels > 0 ? $"{post.DofPixels:F0} px per relative depth" : "off")}"));
        Console.WriteLine(FormattableString.Invariant(
            $"Volumes: {volumes.ActiveCount} of {volumes.Instances.Count} drawn at t = {volumeTime} s, {volumes.LastLights} blast lights, march 1/{volumes.Divisor} res; volume GPU memory {volumes.Bytes / 1048576.0:F0} MB (+ light grids {renderer.Lighting.VolumeLight.Bytes / 1048576.0:F0} MB; assets {string.Join(", ", volumes.Assets.Select(a => $"{a.Name} {a.Bytes / 1048576.0:F0} MB {(a.Burns ? "RG8" : "R8")}"))})"));
        Console.WriteLine(capture.Particles
            ? FormattableString.Invariant($"Particles: {particles.LastDebris} debris from {particles.Blasts.Count} blasts + {ParticlePass.MaxSnow} snow flakes; buffers {particles.Bytes / 1048576.0:F1} MB")
            : "Particles: off");
        Console.WriteLine(FormattableString.Invariant(
            $"Ground: {renderer.Terrain.TriangleCount} triangles; scenery {meshes.InstanceCount} instances, {meshes.LastTriangles} mesh triangles drawn. GPU frame time {frameMs:F2} ms = {1000.0 / frameMs:F0} fps at {capture.Width}x{capture.Height} ({string.Join(", ", sums.Select(p => $"{p.Key} {p.Value:F2}"))})"));
    }
    finally
    {
        // Disposed before the error count is read, so messages raised during teardown are counted too.
        gpu.Dispose();
    }

    if (gpu.ValidationErrorCount > 0)
    {
        Console.Error.WriteLine($"{gpu.ValidationErrorCount} Vulkan validation error(s).");
        return 1;
    }

    Console.WriteLine(capture.PanMetres > 0f
        ? $"Wrote the pan frames next to {Path.GetFullPath(capture.OutPath)} ({capture.Width}x{capture.Height})"
        : $"Wrote {Path.GetFullPath(capture.OutPath)} ({capture.Width}x{capture.Height})");
    return 0;
}

// The capture: TAA accumulates 16 jittered frames at exactly this time, averaging them evenly, so a single
// offscreen frame is anti-aliased, the explosions are caught at one instant (not smeared over a run-up), and the
// result is the same every run.
static void Accumulate(FrameRenderer renderer, OrbitCamera camera, float time, PostSettings post)
{
    renderer.ResetHistory();
    const int accumulate = FrameRenderer.TaaJitterPhases;
    for (var i = 0; i < accumulate; i++)
        renderer.Render(camera, time, i, post with { TaaBlend = MathF.Max(1f / (i + 1), 1f / accumulate) });
}

namespace WinterLine
{
    public static class LookTest
    {
        /// <summary>The terrain seed every look-test capture uses, so sheets stay comparable.</summary>
        public const int Seed = 1;

        /// <summary>The look-test ground: <see cref="Terrain.Generate"/> plus a crater under every ground blast.</summary>
        public static Terrain CreateTerrain()
        {
            var terrain = Terrain.Generate(Seed);
            LookTestBlasts.DigCraters(terrain);
            return terrain;
        }
    }

    /// <summary>What one offscreen capture should render. With <see cref="PanMetres"/> above 0 it renders a
    /// panning sequence of <see cref="Seconds"/> at <see cref="Fps"/> instead of one frame.</summary>
    /// <para>With <see cref="ClipSeconds"/> above 0 it renders that many seconds at <see cref="Fps"/> from
    /// <see cref="TimeSeconds"/>, each frame a full 16-frame capture (repeatable). <see cref="Blasts"/> above 0 replaces
    /// the look-test explosions with that many hero-sized blasts burning at once (GPU timing).</para>
    public record CaptureOptions(string OutPath, int Width, int Height, string View, float TimeSeconds, string Quality,
        float PanMetres = 0f, float Seconds = 5f, int Fps = 30, float ClipSeconds = 0f, int Blasts = 0, bool Particles = true);

    public static class Cli
    {
        /// <summary>
        /// Returns null when there are no arguments, which means "open the window".
        /// Throws <see cref="ArgumentException"/> for a command line it does not fully understand.
        /// </summary>
        public static CaptureOptions? ParseCapture(string[] args)
        {
            if (args.Length == 0)
                return null;

            string? outPath = null;
            var options = new CaptureOptions("", 1920, 1080, "wide", 0f, "normal");

            for (var i = 0; i < args.Length; i += 2)
            {
                var flag = args[i];
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException($"{flag} needs a value.");
                var value = args[i + 1];

                switch (flag)
                {
                    case "--capture": outPath = value; break;
                    case "--width": options = options with { Width = Pixels(flag, value) }; break;
                    case "--height": options = options with { Height = Pixels(flag, value) }; break;
                    case "--view": options = options with { View = value }; break;
                    case "--time": options = options with { TimeSeconds = Seconds(flag, value) }; break;
                    case "--quality": options = options with { Quality = value }; break;
                    case "--pan": options = options with { PanMetres = NonNegative(flag, value) }; break;
                    case "--seconds": options = options with { Seconds = Positive(flag, value) }; break;
                    case "--fps": options = options with { Fps = WholePositive(flag, value, 240) }; break;
                    case "--clip": options = options with { ClipSeconds = Positive(flag, value) }; break;
                    case "--blasts": options = options with { Blasts = WholePositive(flag, value, 16) }; break;
                    case "--particles": options = options with { Particles = value switch
                    {
                        "on" => true,
                        "off" => false,
                        _ => throw new ArgumentException($"--particles must be on or off, not '{value}'."),
                    } }; break;
                    default: throw new ArgumentException($"Unknown option {flag}.");
                }
            }

            if (options.ClipSeconds > 0f && options.PanMetres > 0f)
                throw new ArgumentException("--clip and --pan cannot be used together.");
            return outPath is null
                ? throw new ArgumentException("These options only work with --capture <out.png>.")
                : options with { OutPath = outPath };
        }

        // 16384 is a sanity limit well above any capture we need, and keeps the byte count inside an int.
        private static int Pixels(string flag, string value) => WholePositive(flag, value, 16384);

        private static int WholePositive(string flag, string value, int max) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 && n <= max
                ? n
                : throw new ArgumentException($"{flag} must be a whole number from 1 to {max}, not '{value}'.");

        private static float Seconds(string flag, string value) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var t) && float.IsFinite(t)
                ? t
                : throw new ArgumentException($"{flag} must be a number of seconds, not '{value}'.");

        private static float NonNegative(string flag, string value) =>
            Seconds(flag, value) is var v and >= 0f ? v : throw new ArgumentException($"{flag} must not be negative, not '{value}'.");

        private static float Positive(string flag, string value) =>
            Seconds(flag, value) is var v and > 0f ? v : throw new ArgumentException($"{flag} must be above 0, not '{value}'.");
    }
}
