using System.Globalization;
using Brutal.Numerics;
using WinterLine;
using WinterLine.Gfx;
using WinterLine.Render;
using WinterLine.Scene;

const string Usage =
    "usage: WinterLine --capture <out.png> [--width N] [--height N] [--view NAME] [--time SECONDS] [--quality NAME]";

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
try
{
    camera = OrbitCamera.Preset(capture.View);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}

var terrain = Terrain.Generate(LookTest.Seed);
camera.Ground = terrain.Height;
var aspect = capture.Width / (float)capture.Height;

var gpu = GpuContext.CreateHeadless();
try
{
    using var target = new OffscreenTarget(gpu, capture.Width, capture.Height);
    using var scene = new SceneTargets(gpu, capture.Width, capture.Height);
    using var terrainPass = new TerrainPass(gpu, terrain);
    using var present = new PresentPass(gpu, scene);
    var viewProj = camera.ViewProj(aspect);
    var eye = camera.Position(aspect);

    // Frame order (later tasks slot in): opaque -> volumes -> particles -> TAA -> depth of field -> bloom -> grade.
    void RenderFrame()
    {
        gpu.SubmitAndWait(commands =>
        {
            scene.Begin(commands, new float4(0.55f, 0.6f, 0.68f, 1f));
            terrainPass.Draw(commands, viewProj, eye);
            scene.End(commands);
        });
        target.Render(new float4(0f, 0f, 0f, 1f), commands => present.Draw(commands, target.Extent));
    }

    RenderFrame(); // warm-up
    const int timedFrames = 20;
    var clock = System.Diagnostics.Stopwatch.StartNew();
    for (var i = 0; i < timedFrames; i++)
        RenderFrame();
    var frameMs = clock.Elapsed.TotalMilliseconds / timedFrames;

    PngWriter.Save(capture.OutPath, target.Width, target.Height, target.ReadRgba8());
    var position = camera.Position(aspect);
    Console.WriteLine(FormattableString.Invariant(
        $"View {capture.View}: width {camera.ViewWidthMetres} m, pitch {camera.PitchDeg} deg, yaw {camera.YawDeg} deg, camera at ({position.X:F1}, {position.Y:F1}, {position.Z:F1})"));
    Console.WriteLine(FormattableString.Invariant(
        $"Terrain: {terrainPass.TriangleCount} triangles. Frame (submit and wait, no window): {frameMs:F2} ms = {1000.0 / frameMs:F0} fps"));
}
catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or InvalidDataException)
{
    // A missing or damaged asset: name it and stop cleanly instead of failing inside the driver.
    Console.Error.WriteLine(e.Message);
    gpu.Dispose();
    return 1;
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

Console.WriteLine($"Wrote {Path.GetFullPath(capture.OutPath)} ({capture.Width}x{capture.Height})");
return 0;

namespace WinterLine
{
    public static class LookTest
    {
        /// <summary>The terrain seed every look-test capture uses, so sheets stay comparable.</summary>
        public const int Seed = 1;
    }

    /// <summary>What one offscreen capture should render.</summary>
    public record CaptureOptions(string OutPath, int Width, int Height, string View, float TimeSeconds, string Quality);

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
                    default: throw new ArgumentException($"Unknown option {flag}.");
                }
            }

            return outPath is null
                ? throw new ArgumentException("These options only work with --capture <out.png>.")
                : options with { OutPath = outPath };
        }

        // 16384 is a sanity limit well above any capture we need, and keeps the byte count inside an int.
        private static int Pixels(string flag, string value) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is > 0 and <= 16384
                ? n
                : throw new ArgumentException($"{flag} must be a whole number from 1 to 16384, not '{value}'.");

        private static float Seconds(string flag, string value) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var t) && float.IsFinite(t)
                ? t
                : throw new ArgumentException($"{flag} must be a number of seconds, not '{value}'.");
    }
}
