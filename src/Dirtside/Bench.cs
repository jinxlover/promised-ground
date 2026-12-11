using System.Diagnostics;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside;

/// <summary>
/// --bench: offscreen runs of N frames (300 by default) at the render size (1920x1080), each with real-time TAA and the
/// scene clock moving at 60 fps, as a player would see it. Prints the mean and worst 1% frame time of the GPU work
/// (timestamps) and of the whole frame on the CPU clock (v0.2: two frames in flight, so the CPU clock is the processor's side; no vsync), plus the per-pass mean.
/// </summary>
public static class Bench
{
    private sealed record RunSpec(string Name, string View, int Blasts, float StartTime, float PanViewsPerSecond = 0f);

    public static int Run(LiveOptions options, Quality quality)
    {
        // v0.3.8 (speed, G01): a run is only clean on a quiet machine. The card's use before (nvidia-smi), the processor's use over the 3 s before,
        // and a processor canary (the ground and scene layout, 0.2-0.3 s on a quiet processor) say whether it was; over the limits the table says "dirty".
        var gpuBefore = PrintGpuUse();
        var cpuBefore = ProcessorUse(3000);
        Console.WriteLine(FormattableString.Invariant($"Processor use over the 3 s before the runs: {cpuBefore:F0}%"));
        var canary = Stopwatch.StartNew();
        LookTestScene.Build(LookTest.CreateTerrain(), LookTest.Seed);
        var canarySeconds = canary.Elapsed.TotalSeconds;
        Console.WriteLine(FormattableString.Invariant($"Processor canary (ground and scene layout, made once before the load): {canarySeconds:F2} s; the load's own \"ground and scene layout\" line comes after it, warm: compare this canary line across builds, not that one"));
        var dirty = new List<string>();
        if (gpuBefore > 5) dirty.Add(FormattableString.Invariant($"the card was {gpuBefore:F0}% busy before (over 5%)"));
        if (cpuBefore > 10) dirty.Add(FormattableString.Invariant($"the processor was {cpuBefore:F0}% busy before (over 10%)"));
        if (canarySeconds > 0.3) dirty.Add(FormattableString.Invariant($"the canary took {canarySeconds:F2} s (over 0.3)"));
        var assets = LookTestAssets.Load(crowd: options.Soldiers);
        var lookTestBlasts = assets.Blasts;
        var benchBlasts = LookTestBlasts.Bench(assets.Terrain.Height, 8);
        RunSpec[] runs =
        [
            new("look test, wide", "wide", 0, LookTestBlasts.HeroStart),
            new("look test, medium", "medium", 0, LookTestBlasts.HeroStart),
            new("look test, extreme", "extreme", 0, LookTestBlasts.HeroStart),
            new("8 hero blasts, wide", "wide", 8, -0.5f),
            // A player panning (half the WASD speed): the camera moves every frame, so nothing can be kept between frames.
            new("look test, wide, panning", "wide", 0, LookTestBlasts.HeroStart, 0.3f),
            new("8 hero blasts, wide, panning", "wide", 8, -0.5f, 0.3f),
        ];

        var gpu = GpuContext.CreateHeadless();
        var results = new List<string>();
        try
        {
            // Low quality renders smaller and scales up in the window; the bench measures the same size.
            var (renderWidth, renderHeight) = quality.WindowRenderSize(options.Width, options.Height);
            using var world = new LookTestWorld(gpu, assets, renderWidth, renderHeight, quality, particles: true);
            foreach (var run in runs)
            {
                world.Volumes.Instances.Clear();
                world.Volumes.Instances.AddRange(run.Blasts > 0 ? benchBlasts : lookTestBlasts);
                world.Particles.Blasts.Clear();
                if (run.Blasts > 0 || assets.Debris is null)
                    world.Particles.AddBlasts(world.Volumes, world.Terrain.Height);
                else
                    foreach (var (instance, parts, rate) in assets.Debris)
                        world.Particles.Blasts.Add(new ParticleBlast(instance, world.Volumes.AssetFor(instance).Life, parts, rate));

                var camera = OrbitCamera.Preset(run.View);
                camera.Ground = world.Terrain.CameraHeight;
                var post = FrameRenderer.SettingsFor(camera, world.Aspect, world.Height, quality.DofTaps);
                world.Renderer.ResetHistory();
                for (var i = 0; i < 20; i++) // warm-up: pipelines, caches, TAA history
                    world.Render(camera, run.StartTime, i, post);

                var gpuMs = new double[options.Frames];
                var wallMs = new double[options.Frames];
                // v0.3.8 (speed, G01): the processor's own part of each frame (the frame less its waits for the card), garbage collection pauses and mid-frame waits.
                var cpuMs = new double[options.Frames];
                var (pause0, stalls0) = (GC.GetTotalPauseDuration().TotalMilliseconds, gpu.MidFrameWaits);
                var passes = new Dictionary<string, double>();
                var watch = new Stopwatch();
                for (var f = 0; f < options.Frames; f++)
                {
                    if (run.PanViewsPerSecond > 0f)
                        camera.Focus += camera.Right * (camera.ViewWidthMetres * run.PanViewsPerSecond / 60f) * (f < options.Frames / 2 ? 1f : -1f);
                    var waited = gpu.WaitMs;
                    watch.Restart();
                    world.Render(camera, run.StartTime + f / 60f, 20 + f, post, previousTime: run.StartTime + Math.Max(f - 1, 0) / 60f);
                    wallMs[f] = watch.Elapsed.TotalMilliseconds;
                    cpuMs[f] = Math.Max(0, wallMs[f] - (gpu.WaitMs - waited));
                    foreach (var (name, ms) in world.Renderer.LastTimings)
                    {
                        gpuMs[f] += ms;
                        passes[name] = passes.GetValueOrDefault(name) + ms / options.Frames;
                    }
                }
                var (paused, stalls) = (GC.GetTotalPauseDuration().TotalMilliseconds - pause0, gpu.MidFrameWaits - stalls0);
                var line = FormattableString.Invariant(
                    $"| {run.Name} | {gpuMs.Average():F2} ms ({1000 / gpuMs.Average():F0} fps) | {Worst(gpuMs):F2} ms | {wallMs.Average():F2} ms ({1000 / wallMs.Average():F0} fps) | {Worst(wallMs):F2} ms | {cpuMs.Average():F2} ms, worst 1% {Worst(cpuMs):F2} | {paused:F1} ms | {stalls} | {string.Join(", ", passes.Select(p => $"{Short(p.Key)} {p.Value:F2}"))} |");
                results.Add(line);
                Console.WriteLine(line);
            }
        }
        finally
        {
            gpu.Dispose();
        }

        Console.WriteLine();
        Console.WriteLine(FormattableString.Invariant(
            $"Bench: {options.Frames} frames per run, rendered at {quality.WindowRenderSize(options.Width, options.Height).Width}x{quality.WindowRenderSize(options.Width, options.Height).Height} for a {options.Width}x{options.Height} window, quality {quality.Name}; worst 1% = mean of the slowest 1% of frames."));
        Console.WriteLine(FormattableString.Invariant($"Before the runs: card {gpuBefore:F0}% busy, processor {cpuBefore:F0}% busy, canary {canarySeconds:F2} s. {(dirty.Count == 0 ? "Clean." : "DIRTY: " + string.Join("; ", dirty) + ". Don't compare these numbers.")}"));
        Console.WriteLine("| Run | GPU mean | GPU worst 1% | Frame mean (CPU clock) | Frame worst 1% | Processor (frame less card waits) | GC paused | Mid-frame waits | GPU passes (mean ms) |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var line in results)
            Console.WriteLine(line);
        PrintGpuUse();
        if (gpu.ValidationErrorCount > 0)
        {
            Console.Error.WriteLine($"{gpu.ValidationErrorCount} Vulkan validation error(s).");
            return 1;
        }
        return 0;
    }

    /// <summary>Mean of the slowest 1% of frames (at least one).</summary>
    public static double Worst(IReadOnlyCollection<double> ms)
    {
        var count = Math.Max(1, ms.Count / 100);
        return ms.OrderByDescending(m => m).Take(count).Average();
    }

    private static string Short(string pass) => pass.StartsWith("post", StringComparison.Ordinal) ? "post" : pass;

    /// <summary>What else uses the GPU (nvidia-smi, if present): frame times on a shared GPU are not clean. Returns the use in % (0 when unknown).</summary>
    private static double PrintGpuUse()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=utilization.gpu,memory.used --format=csv,noheader")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            if (p is null)
                return 0;
            var text = p.StandardOutput.ReadToEnd();
            if (!p.WaitForExit(10000))
                p.Kill();
            Console.WriteLine($"GPU use (nvidia-smi: utilisation, memory): {text.Trim()}");
            var first = text.Split(',')[0].Replace("%", "").Trim();
            return double.TryParse(first, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var use) ? use : 0;
        }
        catch (Exception)
        {
            Console.WriteLine("GPU use: nvidia-smi not available.");
            return 0;
        }
    }

    /// <summary>v0.3.8 (speed, G01): how busy the whole processor was (all programs, all cores) over the next <paramref name="ms"/>, in % (Windows' own idle,
    /// kernel and user times; 0 when they can't be read).</summary>
    private static double ProcessorUse(int ms)
    {
        if (!OperatingSystem.IsWindows() || !GetSystemTimes(out var idle0, out var kernel0, out var user0)) return 0;
        Thread.Sleep(ms);
        if (!GetSystemTimes(out var idle1, out var kernel1, out var user1)) return 0;
        double idle = idle1 - idle0, all = (kernel1 - kernel0) + (user1 - user0); // kernel time includes idle time
        return all <= 0 ? 0 : Math.Clamp(100 * (1 - idle / all), 0, 100);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
}
