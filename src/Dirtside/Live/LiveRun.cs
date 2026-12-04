using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Live;

/// <summary>
/// --live: the picture of a running simulation, offscreen. A still (default), a clip (--seconds S, numbered PNGs), or timing (--bench).
/// The simulation steps in fixed ticks; frames are drawn between ticks, so the same command always gives the same pictures.
/// </summary>
public static class LiveRun
{
    public const string Usage =
        "usage: Dirtside --live battle|standin|factory|range|yard --out <file.png> [--from S] [--focus X,Z,WIDTH[,YAW[,PITCH]]] [--seconds S [--fps N]] [--drift X,Z,ZOOM,YAW]\n" +
        "                [--bugs N] [--men N] [--seed N] [--parts a,b,...] [--quality low|normal|high] [--width N] [--height N] [--bench [--frames N]]\n" +
        "  --from    seconds the battle runs before the first picture (effects are played through, not drawn)\n" +
        "  --drift   over the clip: metres east and south, zoom factor and degrees of turn";

    private sealed record Options(string Sim, string Out, double From, float X, float Z, float Width, float Yaw, float Pitch, float Seconds, int Fps, Vector4 Drift,
        int Bugs, int Men, ulong Seed, string[]? Parts, string Quality, int W, int H, bool Bench, int Frames);

    public static int Run(string[] args)
    {
        var o = Parse(args); var terrain = LookTest.CreateTerrain(); var quality = Quality.Parse(o.Quality);
        ISim sim = o.Sim switch
        {
            "standin" => new StandIn(o.Seed, o.Bugs, o.Men, (x, z) => terrain.Height((float)x, (float)z)),
            "battle" => Battle(o, terrain),
            "factory" => new Dirtside.Sim.Factory.FactorySim(o.Seed, (x, z) => terrain.Height((float)x, (float)z)),
            _ => throw new ArgumentException($"Unknown battle '{o.Sim}'."),
        };
        var gpu = GpuContext.CreateHeadless();
        try
        {
            using var renderer = new FrameRenderer(gpu, o.W, o.H, terrain, quality);
            using var meshes = new MeshPass(gpu, renderer.Lighting) { LodPixels = quality.LodPixels };
            renderer.Opaque.Add(meshes); renderer.Casters.Add(meshes);
            var camera = new OrbitCamera { Focus = new Vector3(o.X, terrain.Height(o.X, o.Z), o.Z), ViewWidthMetres = o.Width, YawDeg = o.Yaw, PitchDeg = o.Pitch, Ground = terrain.CameraHeight };
            var c = new LiveContext { Gpu = gpu, Renderer = renderer, Meshes = meshes, Sim = sim, Camera = camera, Quality = quality, Width = o.W, Height = o.H };
            var parts = Make(c, o.Parts);
            try { Play(o, c, parts, terrain); }
            finally { for (var i = parts.Count - 1; i >= 0; i--) parts[i].Dispose(); }
        }
        finally { gpu.Dispose(); (sim as IDisposable)?.Dispose(); }
        if (gpu.ValidationErrorCount > 0) { Console.Error.WriteLine($"{gpu.ValidationErrorCount} Vulkan validation error(s)."); return 1; }
        return 0;
    }

    /// <summary>The real rules on this picture's ground. The households begin gathered; on ground this level they still need
    /// about a minute and a half to come up, and the thick of it is --from 130 to 240.</summary>
    private static ISim Battle(Options o, Terrain terrain)
    {
        var d = new Dice(o.Seed ^ 0xC4A7); var old = new List<Vector3>(); while (old.Count < 45) { float x = d.Range(-170, 0), z = d.Range(-140, 140); if (terrain.DistanceToTrench(x, z) > 7) old.Add(new Vector3(x, z, d.Range(1.2f, 3f))); }
        var field = new Dirtside.Sim.Battle.BattleField { Surface = terrain.GroundHeight, Drawn = terrain.Height, Trenches = terrain.Trenches, TrenchHalf = Terrain.TrenchFloorHalfWidth, TrenchDepth = Terrain.TrenchDepth, OldCraters = old, SectorHalf = Math.Clamp(o.Men * 0.4f, 25, 120) };
        return new Dirtside.Sim.Battle.BattleSim(new Dirtside.Sim.Battle.BattleSetup(o.Seed, o.Bugs, o.Men, field) { Gathered = true });
    }

    private static List<ILivePart> Make(LiveContext c, string[]? only)
    {
        var made = new List<ILivePart>();
        var types = Assembly.GetExecutingAssembly().GetTypes().Where(t => !t.IsAbstract && typeof(ILivePart).IsAssignableFrom(t) && t.GetConstructor([typeof(LiveContext)]) is not null);
        foreach (var t in types.OrderBy(t => t.FullName, StringComparer.Ordinal))
            made.Add((ILivePart)t.GetConstructor([typeof(LiveContext)])!.Invoke([c]));
        if (only is not null) foreach (var p in made.Where(p => !only.Contains(p.Name)).ToList()) { p.Dispose(); made.Remove(p); }
        Console.WriteLine($"Parts: {(made.Count == 0 ? "none yet" : string.Join(", ", made.OrderBy(p => p.Order).Select(p => p.Name)))}");
        return made.OrderBy(p => p.Order).ToList();
    }

    private static void Play(Options o, LiveContext c, List<ILivePart> parts, Terrain terrain)
    {
        const double tick = 1.0 / ISimView.TicksPerSecond; var simMs = new List<double>(); var partMs = parts.ToDictionary(p => p.Name, _ => 0.0); var watch = new Stopwatch();
        // Sim.Tick ticks are done; tick k covers (k-1)*tick .. k*tick. A frame at time t needs tick floor(t/tick)+1 finished.
        void Reach(double t)
        {
            var need = (long)Math.Floor(t / tick + 1e-9) + 1;
            while (c.Sim.Tick < need)
            {
                watch.Restart(); c.Sim.Step(); simMs.Add(watch.Elapsed.TotalMilliseconds); c.TickTime = (c.Sim.Tick - 1) * tick;
                foreach (var p in parts) p.OnTick(c);
            }
            c.Blend = (float)Math.Clamp((t - c.TickTime) / tick, 0, 1);
        }
        void Draw(double t, double previous, int index, float? blend)
        {
            c.PreviousTime = previous; c.Time = t; c.FrameIndex = index; Reach(t);
            foreach (var p in parts) { watch.Restart(); p.Frame(c); partMs[p.Name] += watch.Elapsed.TotalMilliseconds; }
            var post = FrameRenderer.SettingsFor(c.Camera, c.Aspect, c.Height, c.Quality.DofTaps); if (blend is { } b) post = post with { TaaBlend = b };
            c.Renderer.Render(c.Camera, (float)t, index, post);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(o.Out))!); var stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(o.Out))!, Path.GetFileNameWithoutExtension(o.Out));
        Vector3 At(float x, float z) => new(x, terrain.Height(x, z), z);
        if (o.Bench)
        {
            for (var i = 0; i < 30; i++) Draw(o.From + i / 60.0, o.From + Math.Max(0, i - 1) / 60.0, i, null);
            foreach (var k in partMs.Keys.ToList()) partMs[k] = 0;
            simMs.Clear(); var wall = new double[o.Frames]; var gpu = new double[o.Frames]; var passes = new Dictionary<string, double>(); var all = new Stopwatch();
            for (var f = 0; f < o.Frames; f++)
            {
                all.Restart(); Draw(o.From + (30 + f) / 60.0, o.From + (29 + f) / 60.0, 30 + f, null); wall[f] = all.Elapsed.TotalMilliseconds;
                foreach (var (n, ms) in c.Renderer.LastTimings) { gpu[f] += ms; passes[n] = passes.GetValueOrDefault(n) + ms / o.Frames; }
            }
            static double Worst(double[] v) => v.OrderByDescending(x => x).Take(Math.Max(1, v.Length / 100)).Average();
            Say($"{c.Sim.Bodies.Length} bodies, {o.W}x{o.H} {o.Quality}: frame {wall.Average():F2} ms = {1000 / wall.Average():F0} fps, worst 1% {Worst(wall):F2} ms; graphics card {gpu.Average():F2} ms, worst 1% {Worst(gpu):F2}");
            Say($"  card: {string.Join(", ", passes.Select(p => $"{p.Key} {p.Value:F2}"))}");
            Say($"  processor: simulation {(simMs.Count > 0 ? simMs.Average() : 0):F2} ms a tick; {string.Join(", ", partMs.Select(p => $"{p.Key} {p.Value / o.Frames:F2}"))}");
        }
        else if (o.Seconds > 0)
        {
            var frames = Math.Max(1, (int)MathF.Round(o.Seconds * o.Fps)); c.Renderer.ResetHistory();
            for (var i = 0; i < 16; i++) Draw(o.From, o.From, i, null);
            for (var f = 0; f < frames; f++)
            {
                var s = f / (float)frames; c.Camera.Focus = At(o.X + o.Drift.X * s, o.Z + o.Drift.Y * s); c.Camera.ViewWidthMetres = o.Width * MathF.Pow(o.Drift.Z, s); c.Camera.YawDeg = o.Yaw + o.Drift.W * s;
                Draw(o.From + f / (double)o.Fps, o.From + Math.Max(0, f - 1) / (double)o.Fps, 16 + f, null);
                PngWriter.Save(FormattableString.Invariant($"{stem}_{f:D4}.png"), o.W, o.H, c.Renderer.Output.ReadRgba8());
            }
            Say($"Clip: {frames} frames at {o.Fps} a second beside {stem}");
        }
        else
        {
            c.Renderer.ResetHistory(); const int n = FrameRenderer.TaaJitterPhases;
            for (var i = 0; i < n; i++) Draw(o.From, o.From, i, MathF.Max(1f / (i + 1), 1f / n));
            PngWriter.Save(o.Out, o.W, o.H, c.Renderer.Output.ReadRgba8()); Say($"Wrote {Path.GetFullPath(o.Out)}");
        }
        foreach (var p in parts) if (p.Summary is { } s) Console.WriteLine($"{p.Name}: {s}");
        static void Say(FormattableString s) => Console.WriteLine(FormattableString.Invariant(s));
    }

    private static Options Parse(string[] args)
    {
        var o = new Options("", "", 8, -25, 0, 70, 0, 40, 0, 30, new Vector4(0, 0, 1, 0), 3000, 200, 1, null, "normal", 1920, 1080, false, 300);
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--bench") { o = o with { Bench = true }; continue; }
            if (i + 1 >= args.Length) throw new ArgumentException($"{args[i]} needs a value.\n{Usage}");
            var (flag, v) = (args[i], args[++i]);
            float[] Numbers(int least, int most)
            {
                var n = v.Split(',').Select(s => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) && float.IsFinite(f) ? f : throw new ArgumentException($"{flag}: '{v}' isn't numbers.\n{Usage}")).ToArray();
                return n.Length >= least && n.Length <= most ? n : throw new ArgumentException($"{flag} takes {least} to {most} numbers.\n{Usage}");
            }
            switch (flag)
            {
                case "--live": o = o with { Sim = v }; break;
                case "--out": o = o with { Out = v }; break;
                case "--from": o = o with { From = Numbers(1, 1)[0] }; break;
                case "--focus": var f = Numbers(3, 5); o = o with { X = f[0], Z = f[1], Width = f[2], Yaw = f.Length > 3 ? f[3] : o.Yaw, Pitch = f.Length > 4 ? f[4] : o.Pitch }; break;
                case "--seconds": o = o with { Seconds = Numbers(1, 1)[0] }; break;
                case "--fps": o = o with { Fps = (int)Numbers(1, 1)[0] }; break;
                case "--drift": var d = Numbers(4, 4); o = o with { Drift = new Vector4(d[0], d[1], d[2], d[3]) }; break;
                case "--bugs": o = o with { Bugs = (int)Numbers(1, 1)[0] }; break;
                case "--men": o = o with { Men = (int)Numbers(1, 1)[0] }; break;
                case "--seed": o = o with { Seed = ulong.Parse(v, CultureInfo.InvariantCulture) }; break;
                case "--parts": o = o with { Parts = v.Split(',', StringSplitOptions.RemoveEmptyEntries) }; break;
                case "--quality": o = o with { Quality = v }; break;
                case "--width": o = o with { W = (int)Numbers(1, 1)[0] }; break;
                case "--height": o = o with { H = (int)Numbers(1, 1)[0] }; break;
                case "--frames": o = o with { Frames = (int)Numbers(1, 1)[0] }; break;
                default: throw new ArgumentException($"Unknown option {flag}.\n{Usage}");
            }
        }
        return o.Out == "" && !o.Bench ? throw new ArgumentException($"--live needs --out or --bench.\n{Usage}") : o.Out == "" ? o with { Out = Path.Combine(Path.GetTempPath(), "x.png") } : o;
    }
}
