using System.Globalization;
using Dirtside;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;

const string Usage =
    "play:  Dirtside                                           (the battle in a window, also --play; Dirtside --play-smoke FOLDER tries it hidden and silent)\n" +
    "usage: Dirtside --window                                  (opens the old look-test window: see README.md for the controls)\n" +
    "       Dirtside --window [--quality normal|high|low]                (window at that quality)\n" +
    "       Dirtside --bench [--frames N] [--quality NAME] [--soldiers N]      (300 offscreen frames per run at 1920x1080; prints frame times)\n" +
    "       Dirtside --velocity-check                           (offscreen: GPU velocity of the animated squad vs its CPU definition; exit 0 = ok)\n" +
    "       Dirtside --smoke-test                              (scripted run in a HIDDEN window: resize, minimise, input; exit 0 = ok)\n" +
    "       Dirtside --capture <out.png> [--width N] [--height N] [--view NAME] [--time SECONDS] [--quality NAME]\n" +
    "                  [--pan METRES [--seconds S] [--fps N] [--pan-yaw DEG] [--pan-zoom FACTOR]]  (pan: out_0000.png... while the camera moves)\n" +
    "                  [--realtime SECONDS [--fps N]]           (out_0000.png... as a player sees it: real-time TAA, time moving, camera still)\n" +
    "                  [--optimisations on|off]                 (off: shadow cache and ground culling off, to compare pixels)\n" +
    "                  [--clip SECONDS [--fps N]]               (clip: out_0000.png... from --time, each a full capture)\n" +
    "                  [--blasts N]                             (N hero blasts at once instead of the look-test set)\n" +
    "                  [--particles on|off]                     (debris, sparks and snow; default on)\n" +
    "                  [--weapons split|merged]                 (soldiers as body + held rifle (default), or the merged soldier as before)\n" +
    "                  [--animated on|off]                      (the animated soldiers; off = the stage 1 scene; default on)\n" +
    "                  [--soldiers N]                           (N soldiers in a crowd instead of the scripted squad, for timing; lineup: the kit variants in a row)\n" +
    "                  [--velocity on|off|debug]                      (off: TAA ignores motion vectors, as in stage 1; debug: colour what TAA did)\n" +
    "       Dirtside [--mute] [--volume PERCENT]                 (window with the sound muted / at that volume; default 50)\n" +
    "       Dirtside --audio-mix <out.wav> [--from S] [--to S] [--view NAME | --focus X,Z,WIDTH[,YAW]] [--events NAME] [--volume PERCENT]\n" +
    "                                                            (offline sound of the scene for that time range; nothing is played)\n" +
    "       Dirtside --build-sounds <staging folder>            (rebuild assets/audio: tools/audio/README.md)\n" +
    "       Dirtside --inspect <model.glb> [--state intact|damaged|burnt] [--view close|game] [--out FOLDER]\n" +
    "                  [--width N] [--height N] [--quality NAME]  (one model on the snow field: 4 close turns or the game camera; docs/asset-conventions.md)\n" +
    "       any mode + --validate (or DIRTSIDE_VALIDATE=1)      (Vulkan validation layer on, if installed; off by default)";

// Validation is opt-in, so a validation layer installed on this PC later can never slow down or stop a normal run.
// A double-click is the game. Everything else needs to be asked for.
if (args.Length == 0 || args is ["--validate"]) args = ["--play", .. args]; else if (args[0] == "--window") args = args[1..];
(GpuContext.ValidationRequested, args) = Cli.TakeValidate(args, Environment.GetEnvironmentVariable("DIRTSIDE_VALIDATE"));

// For the public download (tools/publish_itch.py): the battle's volumes packed and the shaders compiled, without the card.
if (args is ["--pack", var packed])
    return Dirtside.Effects.LiveVolumes.Pack(packed);

// --dynamic-fx-vet [N]: simulate every dynamic blast kind with seeds 1..N (no GPU, no cache), print time and the
// straight-edge share per seed (how the seed pools in DynamicBlasts were vetted).
if (args.Length >= 1 && args[0] == "--dynamic-fx-vet")
{
    var seeds = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 6;
    foreach (var kind in DynamicBlasts.Pools.Keys)
        for (var seed = 1; seed <= seeds; seed++)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var name = $"{kind}#{seed}";
            var seq = DynamicFx.Simulate(DynamicBlasts.SpecFor(kind), seed, name);
            Console.WriteLine(FormattableString.Invariant(
                $"{name}: {watch.Elapsed.TotalSeconds:F2} s, {seq.FrameCount} frames, box {seq.DimX * seq.VoxelMetres:F1} m, edge share {DynamicFx.EdgeShare[name]:P1}"));
        }
    return 0;
}

// Sound modes (no window, no GPU, nothing played aloud): build the bank, or write the offline mix of a time range.
if (Dirtside.Audio.AudioRun.Handles(args))
{
    try
    {
        return Dirtside.Audio.AudioRun.Run(args);
    }
    catch (ArgumentException e)
    {
        Console.Error.WriteLine(e.Message);
        Console.Error.WriteLine(Usage);
        return 2;
    }
    catch (AssetException e)
    {
        Console.Error.WriteLine(e.Message);
        return 2;
    }
}

// The picture of a running simulation (Live/LiveRun.cs).
if (args.Length >= 1 && args[0] == "--live")
{
    try
    {
        return Dirtside.Live.LiveRun.Run(args);
    }
    catch (Exception e) when (e is ArgumentException or AssetException or FileNotFoundException or DirectoryNotFoundException)
    {
        Console.Error.WriteLine(e.Message);
        return 2;
    }
}

// The playable battle in a window (Play/PlayApp.cs). It says itself what goes wrong.
if (args.Length >= 1 && args[0] is ("--play" or "--play-smoke"))
    return Dirtside.Play.PlayApp.Start(args);

// The texture checker's capture: one model in the real renderer (Inspect.cs).
if (args.Length >= 1 && args[0] == "--inspect")
{
    InspectOptions inspect;
    try
    {
        inspect = Inspect.Parse(args);
    }
    catch (ArgumentException e)
    {
        Console.Error.WriteLine(e.Message);
        Console.Error.WriteLine(Usage);
        return 2;
    }
    try
    {
        return Inspect.Run(inspect);
    }
    catch (Exception e) when (e is AssetException or ArgumentException)
    {
        Console.Error.WriteLine(e.Message);
        return 2;
    }
    catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or InvalidDataException)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"Dirtside stopped: {e.Message}");
        return 1;
    }
}

CaptureOptions? capture = null;
LiveOptions? live = null;
OrbitCamera? camera = null;
Quality quality;
try
{
    if (args.Contains("--capture"))
    {
        capture = Cli.ParseCapture(args)!;
        camera = OrbitCamera.Preset(capture.View);
        if (capture.Focus is { } focus)
            camera = new OrbitCamera
            {
                MinWidth = MathF.Min(camera.MinWidth, focus.Z), Focus = new System.Numerics.Vector3(focus.X, 0f, focus.Y),
                YawDeg = capture.FocusYawDeg ?? camera.YawDeg, PitchDeg = camera.PitchDeg, ViewWidthMetres = focus.Z,
            };
        quality = Quality.Parse(capture.Quality);
    }
    else
    {
        live = Cli.ParseLive(args);
        quality = Quality.Parse(live.Quality);
    }
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine(Usage);
    return 2;
}

// Top-level error path for every mode (window, smoke test, bench, capture): a missing or damaged model or volume
// exits 2, any other startup or render failure exits 1, each with one clear message instead of a crash inside the
// driver.
try
{
    if (capture is not null)
        return CaptureRun.Run(capture, camera!, quality);
    return live!.Mode switch
    {
        LiveMode.Bench => Bench.Run(live, quality),
        LiveMode.VelocityCheck => VelocityCheck.Run(quality),
        _ => WindowApp.Run(live, quality),
    };
}
catch (AssetException e)
{
    Console.Error.WriteLine(e.Message);
    if (e.Message.Contains(".wlvol", StringComparison.OrdinalIgnoreCase))
        Console.Error.WriteLine("The explosion volumes are rebuilt with: python tools/blender/build_volumes.py (see README.md).");
    if (e.Message.Contains(".wlanim", StringComparison.OrdinalIgnoreCase) || e.Message.Contains("soldier_skinned", StringComparison.OrdinalIgnoreCase))
        Console.Error.WriteLine("The soldier clips and the skinned soldier are rebuilt with tools/blender/export_clips.py (README.md, \"Soldier clips\").");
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
    Console.Error.WriteLine($"Dirtside stopped: {e.Message}");
    return 1;
}

namespace Dirtside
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

    /// <summary>The offscreen capture modes: a still, a pan or a clip, written as PNGs.</summary>
    public static class CaptureRun
    {
        public static int Run(CaptureOptions capture, OrbitCamera camera, Quality quality)
        {
            // Scenery and volumes are read before the GPU starts, so a bad file stops the run straight away.
            var assets = LookTestAssets.Load(capture.Blasts, capture.Animated, capture.Soldiers, capture.Events, capture.Fx, capture.SplitWeapons);
            camera.Ground = assets.Terrain.CameraHeight;
            var aspect = capture.Width / (float)capture.Height;

            var gpu = GpuContext.CreateHeadless();
            try
            {
                using var world = new LookTestWorld(gpu, assets, capture.Width, capture.Height, quality, capture.Particles);
                var renderer = world.Renderer;
                // Off: every shadow cascade redrawn each frame and every ground cell drawn (to prove both change no pixel).
                renderer.ShadowCache = capture.Optimisations;
                renderer.Terrain.Culling = capture.Optimisations;
                var volumes = world.Volumes;
                var particles = world.Particles;
                var post = FrameRenderer.SettingsFor(camera, aspect, capture.Height, quality.DofTaps);
                // Explosion inspection views judge the effect itself, so depth of field is off there.
                if (OrbitCamera.IsVolumeInspection(capture.View))
                    post = post with { DofPixels = 0f };
                post = post with { TaaVelocity = capture.Velocity != "off", TaaDebug = capture.Velocity == "debug" };
                var volumeTime = capture.TimeSeconds; // the time of the last frame drawn (for the summary line)
                // GPU timing: steady state with the real-time TAA blend, after a warm-up. Timestamps, not wall clock.
                renderer.ResetHistory();
                var sums = new Dictionary<string, double>();
                const int warmup = 8, timed = 24;
                for (var i = 0; i < warmup + timed; i++)
                {
                    world.Render(camera, capture.TimeSeconds, i, post);
                    if (i < warmup)
                        continue;
                    foreach (var (name, ms) in renderer.LastTimings)
                        sums[name] = sums.GetValueOrDefault(name) + ms / timed;
                }
                var frameMs = sums.Values.Sum();

                if (capture.PanMetres > 0f || capture.Realtime)
                {
                    // A pan as a player would see it: TAA running at its real-time blend, the camera moving right at a
                    // steady speed. Frames are numbered from 0000 next to the given path.
                    var frames = Math.Max(2, (int)MathF.Round(capture.Seconds * capture.Fps));
                    var start = camera.Focus;
                    var right = camera.Right;
                    var startYaw = camera.YawDeg;
                    var startWidth = camera.ViewWidthMetres;
                    var stem = Stem(capture.OutPath);
                    renderer.ResetHistory();
                    for (var i = 0; i < FrameRenderer.TaaJitterPhases; i++) // settle TAA before the first saved frame
                        world.Render(camera, capture.TimeSeconds, i, post with { TaaDebug = false });
                    for (var f = 0; f < frames; f++)
                    {
                        camera.Focus = start + right * (capture.PanMetres * f / frames);
                        camera.YawDeg = startYaw + capture.PanYawDeg * f / frames;
                        camera.ViewWidthMetres = startWidth * MathF.Pow(capture.PanZoom, f / (float)frames);
                        // Last frame's time for the soldiers' velocity: the frame before (the settling frames hold still).
                        // The TAA debug view colours only the last frame (it would otherwise feed its colours back as history).
                        var framePost = post.TaaDebug && f < frames - 1 ? post with { TaaDebug = false } : post;
                        world.Render(camera, capture.TimeSeconds + f / (float)capture.Fps, FrameRenderer.TaaJitterPhases + f, framePost,
                            previousTime: capture.TimeSeconds + Math.Max(f - 1, 0) / (float)capture.Fps);
                        PngWriter.Save(FormattableString.Invariant($"{stem}_{f:D4}.png"), capture.Width, capture.Height,
                            renderer.Output.ReadRgba8());
                    }
                    Console.WriteLine(FormattableString.Invariant(
                        $"{(capture.Realtime ? "Real time" : "Pan")}: {frames} frames, {capture.PanMetres} m to the right over {capture.Seconds} s ({capture.PanMetres / frames * capture.Width / camera.ViewWidthMetres:F3} px per frame at the focus)"));
                    camera.Focus = start;
                    camera.YawDeg = startYaw;
                    camera.ViewWidthMetres = startWidth;
                }
                else if (capture.ClipSeconds > 0f)
                {
                    // A clip of the explosions over time: every frame is a full still capture at its own time, so the
                    // frames (and a video joined from them) are the same every run.
                    var frames = Math.Max(1, (int)MathF.Round(capture.ClipSeconds * capture.Fps));
                    var stem = Stem(capture.OutPath);
                    for (var f = 0; f < frames; f++)
                    {
                        volumeTime = capture.TimeSeconds + f / (float)capture.Fps;
                        Accumulate(world, camera, volumeTime, post);
                        PngWriter.Save(FormattableString.Invariant($"{stem}_{f:D4}.png"), capture.Width, capture.Height,
                            renderer.Output.ReadRgba8());
                    }
                    Console.WriteLine(FormattableString.Invariant(
                        $"Clip: {frames} frames at {capture.Fps} fps from t = {capture.TimeSeconds} s"));
                }
                else
                {
                    Accumulate(world, camera, capture.TimeSeconds, post);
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
                    $"Animated soldiers: {world.Skinned.InstanceCount} ({world.Skinned.LastTriangles} triangles drawn); still shadow cascades {(renderer.LastStaticShadowKept ? "kept" : "redrawn")} on the last frame"));
                Console.WriteLine(world.Meshes.TextureSummary);
                Console.WriteLine(FormattableString.Invariant(
                    $"Ground: {renderer.Terrain.TriangleCount} triangles; scenery {world.Meshes.InstanceCount} instances, {world.Meshes.LastTriangles} mesh triangles drawn. GPU frame time {frameMs:F2} ms = {1000.0 / frameMs:F0} fps at {capture.Width}x{capture.Height} ({string.Join(", ", sums.Select(p => $"{p.Key} {p.Value:F2}"))})"));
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

            Console.WriteLine(capture.PanMetres > 0f || capture.Realtime
                ? $"Wrote the frames next to {Path.GetFullPath(capture.OutPath)} ({capture.Width}x{capture.Height})"
                : $"Wrote {Path.GetFullPath(capture.OutPath)} ({capture.Width}x{capture.Height})");
            return 0;
        }

        private static string Stem(string outPath) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outPath))!,
            Path.GetFileNameWithoutExtension(outPath));

        // The capture: TAA accumulates 16 jittered frames at exactly this time, averaging them evenly, so a single
        // offscreen frame is anti-aliased, the explosions are caught at one instant (not smeared over a run-up), and the
        // result is the same every run.
        private static void Accumulate(LookTestWorld world, OrbitCamera camera, float time, PostSettings post)
        {
            world.Renderer.ResetHistory();
            const int accumulate = FrameRenderer.TaaJitterPhases;
            for (var i = 0; i < accumulate; i++)
                world.Render(camera, time, i, post with { TaaBlend = MathF.Max(1f / (i + 1), 1f / accumulate) });
        }

        /// <summary>The same 16-frame accumulation straight on a renderer whose passes already have their draws.</summary>
        public static void Accumulate(FrameRenderer renderer, OrbitCamera camera, float time, PostSettings post)
        {
            renderer.ResetHistory();
            const int accumulate = FrameRenderer.TaaJitterPhases;
            for (var i = 0; i < accumulate; i++)
                renderer.Render(camera, time, i, post with { TaaBlend = MathF.Max(1f / (i + 1), 1f / accumulate) });
        }
    }

    /// <summary>What one offscreen capture should render. With <see cref="PanMetres"/> above 0 it renders a
    /// panning sequence of <see cref="Seconds"/> at <see cref="Fps"/> instead of one frame.</summary>
    /// <para>With <see cref="ClipSeconds"/> above 0 it renders that many seconds at <see cref="Fps"/> from
    /// <see cref="TimeSeconds"/>, each frame a full 16-frame capture (repeatable). <see cref="Blasts"/> above 0 replaces
    /// the look-test explosions with that many hero-sized blasts burning at once (GPU timing).</para>
    public record CaptureOptions(string OutPath, int Width, int Height, string View, float TimeSeconds, string Quality,
        float PanMetres = 0f, float Seconds = 5f, int Fps = 30, float ClipSeconds = 0f, int Blasts = 0, bool Particles = true,
        float PanYawDeg = 0f, float PanZoom = 1f, bool Optimisations = true, bool Animated = true, bool Realtime = false, string Velocity = "on",
        int Soldiers = 0, System.Numerics.Vector3? Focus = null, float? FocusYawDeg = null, string Events = "look", BlastSystem? Fx = null,
        bool SplitWeapons = true);

    public enum LiveMode { Window, SmokeTest, Bench, VelocityCheck }

    /// <summary>The window, the hidden-window smoke test or the benchmark. <see cref="Width"/> x <see cref="Height"/>
    /// is the render size (the window scales it to fit).</summary>
    public record LiveOptions(LiveMode Mode, string Quality = "normal", int Width = 1920, int Height = 1080, int Frames = 300, int Soldiers = 0,
        bool Mute = false, float? Volume = null);

    public static class Cli
    {
        /// <summary>
        /// Whether Vulkan validation was asked for (a --validate flag anywhere, or the environment variable
        /// DIRTSIDE_VALIDATE set to 1, true, yes or on), and the arguments without the flag.
        /// </summary>
        public static (bool Validate, string[] Remaining) TakeValidate(string[] args, string? environment)
        {
            var rest = args.Where(a => a != "--validate").ToArray();
            var fromEnvironment = environment?.Trim().ToLowerInvariant() is "1" or "true" or "yes" or "on";
            return (rest.Length != args.Length || fromEnvironment, rest);
        }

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
                    case "--focus":
                        var (focusAt, focusYaw) = FocusAt(flag, value);
                        options = options with { Focus = focusAt, FocusYawDeg = focusYaw };
                        break;
                    case "--time": options = options with { TimeSeconds = Seconds(flag, value) }; break;
                    case "--quality": options = options with { Quality = value }; break;
                    case "--events": options = options with { Events = value }; break;
                    case "--fx": options = options with { Fx = value switch
                    {
                        "table" => null,
                        "dynamic" => BlastSystem.Dynamic,
                        "authored" => BlastSystem.Authored,
                        _ => throw new ArgumentException($"--fx must be table, dynamic or authored, not '{value}'."),
                    } }; break;
                    case "--pan": options = options with { PanMetres = NonNegative(flag, value) }; break;
                    case "--seconds": options = options with { Seconds = Positive(flag, value) }; break;
                    case "--fps": options = options with { Fps = WholePositive(flag, value, 240) }; break;
                    case "--clip": options = options with { ClipSeconds = Positive(flag, value) }; break;
                    case "--velocity": options = options with { Velocity = value is "on" or "off" or "debug"
                        ? value : throw new ArgumentException($"--velocity must be on, off or debug, not '{value}'.") }; break;
                    case "--realtime": options = options with { Realtime = true, Seconds = Positive(flag, value) }; break;
                    case "--pan-yaw": options = options with { PanYawDeg = Seconds(flag, value) }; break;
                    case "--pan-zoom": options = options with { PanZoom = Positive(flag, value) }; break;
                    case "--optimisations": options = options with { Optimisations = value switch
                    {
                        "on" => true,
                        "off" => false,
                        _ => throw new ArgumentException($"--optimisations must be on or off, not '{value}'."),
                    } }; break;
                    case "--blasts": options = options with { Blasts = WholePositive(flag, value, 16) }; break;
                    case "--animated": options = options with { Animated = value switch
                    {
                        "on" => true,
                        "off" => false,
                        _ => throw new ArgumentException($"--animated must be on or off, not '{value}'."),
                    } }; break;
                    case "--soldiers": options = options with { Soldiers = value == "lineup" ? LineupSoldiers : WholePositive(flag, value, 2000) }; break;
                    case "--weapons": options = options with { SplitWeapons = value switch
                    {
                        "split" => true,
                        "merged" => false,
                        _ => throw new ArgumentException($"--weapons must be split or merged, not '{value}'."),
                    } }; break;
                    case "--particles": options = options with { Particles = value switch
                    {
                        "on" => true,
                        "off" => false,
                        _ => throw new ArgumentException($"--particles must be on or off, not '{value}'."),
                    } }; break;
                    default: throw new ArgumentException($"Unknown option {flag}.");
                }
            }

            if ((options.PanYawDeg != 0f || options.PanZoom != 1f) && options.PanMetres <= 0f)
                throw new ArgumentException("--pan-yaw and --pan-zoom need --pan.");
            if (options.ClipSeconds > 0f && (options.PanMetres > 0f || options.Realtime))
                throw new ArgumentException("--clip cannot be used with --pan or --realtime.");
            if (options.Realtime && options.PanMetres > 0f)
                throw new ArgumentException("--realtime is a still camera; for a moving one use --pan.");
            return outPath is null
                ? throw new ArgumentException("These options only work with --capture <out.png>.")
                : options with { OutPath = outPath };
        }

        /// <summary>
        /// The command line without --capture: nothing (or only --quality) opens the window; --bench and --smoke-test
        /// pick those modes. Throws <see cref="ArgumentException"/> for anything else.
        /// </summary>
        public static LiveOptions ParseLive(string[] args)
        {
            var options = new LiveOptions(LiveMode.Window);
            var modes = 0;
            for (var i = 0; i < args.Length; i++)
            {
                var flag = args[i];
                switch (flag)
                {
                    case "--bench": options = options with { Mode = LiveMode.Bench }; modes++; continue;
                    case "--smoke-test": options = options with { Mode = LiveMode.SmokeTest }; modes++; continue;
                    case "--velocity-check": options = options with { Mode = LiveMode.VelocityCheck }; modes++; continue;
                    case "--mute": options = options with { Mute = true }; continue;
                }
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException($"{flag} needs a value.");
                var value = args[++i];
                options = flag switch
                {
                    "--quality" => options with { Quality = value },
                    "--width" => options with { Width = Pixels(flag, value) },
                    "--height" => options with { Height = Pixels(flag, value) },
                    "--frames" => options with { Frames = WholePositive(flag, value, 100000) },
                    "--soldiers" => options with { Soldiers = WholePositive(flag, value, 2000) },
                    "--volume" => options with { Volume = Percent(flag, value) },
                    _ => throw new ArgumentException($"Unknown option {flag} (without --capture only --quality, --width, --height, --bench, --frames, --soldiers, --mute, --volume and --smoke-test work)."),
                };
            }
            if (modes > 1)
                throw new ArgumentException("Use one of --bench, --smoke-test and --velocity-check.");
            if ((options.Frames != 300 || options.Soldiers != 0) && options.Mode != LiveMode.Bench)
                throw new ArgumentException("--frames and --soldiers only work with --bench (or --capture).");
            return options;
        }

        /// <summary>A volume from 0 to 100 (per cent) as 0..1.</summary>
        private static float Percent(string flag, string value) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= 0f && v <= 100f
                ? v / 100f
                : throw new ArgumentException($"{flag} must be a number from 0 to 100, not '{value}'.");

        /// <summary>--soldiers lineup: every kit variant in a row (<see cref="Squad.Lineup"/>).</summary>
        public const int LineupSoldiers = -1;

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

        /// <summary>"X,Z,WIDTH[,YAW]": a ground point, the view width there (metres, above 0) and optionally the yaw (degrees).</summary>
        private static (System.Numerics.Vector3, float?) FocusAt(string flag, string value)
        {
            var parts = value.Split(',');
            var v = new float[4];
            if (parts.Length is not (3 or 4) || parts.Select((p, i) => float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) && float.IsFinite(v[i])).Any(ok => !ok)
                || v[2] <= 0f)
                throw new ArgumentException($"{flag} must be X,Z,WIDTH[,YAW] (metres, width above 0; yaw in degrees), not '{value}'.");
            return (new System.Numerics.Vector3(v[0], v[1], v[2]), parts.Length == 4 ? v[3] : null);
        }

        private static float NonNegative(string flag, string value) =>
            Seconds(flag, value) is var v and >= 0f ? v : throw new ArgumentException($"{flag} must not be negative, not '{value}'.");

        private static float Positive(string flag, string value) =>
            Seconds(flag, value) is var v and > 0f ? v : throw new ArgumentException($"{flag} must be above 0, not '{value}'.");
    }
}
