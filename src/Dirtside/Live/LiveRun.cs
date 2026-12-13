using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Ground;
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
        "usage: Dirtside --live battle|gate|standin|planet|factory|range|yard|lineup --out <file.png> [--from S] [--focus X,Z,WIDTH[,YAW[,PITCH]]] [--seconds S [--fps N]] [--drift X,Z,ZOOM,YAW]\n" +
        "                [--bugs N] [--men N] [--seed N] [--parts a,b,...] [--quality low|normal|high] [--width N] [--height N] [--scale 0.5..1] [--bench [--frames N]]\n" +
        "                [--torn N]   before it starts, dig a trench line, ruts and heaps round the focus and drop N shells on it\n" +
        "                [--also \"name=X,Z,WIDTH,YAW,PITCH;...\"]   more stills of the same moment, beside the first\n" +
        "  --from    seconds the battle runs before the first picture (effects are played through, not drawn)\n" +
        "  --drift   over the clip (or the bench): metres east and south, zoom factor and degrees of turn";

    private sealed record Options(string Sim, string Out, double From, float X, float Z, float Width, float Yaw, float Pitch, float Seconds, int Fps, Vector4 Drift,
        int Bugs, int Men, ulong Seed, string[]? Parts, string Quality, int W, int H, bool Bench, int Frames, int Torn = -1, string[]? Also = null, float Scale = 1);

    /// <summary>The ground of a standard planet. Says where there is something to look at.</summary>
    private static PlanetLand Planet(ulong seed)
    {
        var m = PlanetMap.Make(seed, WarSetup.Standard); static string At(Vector2 p) => FormattableString.Invariant($"{p.X:0},{p.Y:0}"); Console.WriteLine($"planet {seed}: ship {At(m.Ship)}; Hive {At(m.Hive)}; fords {string.Join(' ', m.Land.Fords.Take(4).Select(At))}; passes {string.Join(' ', m.Land.Passes.Where(p => m.Land.River(p.X, p.Y) > 900).Take(4).Select(At))}; lakes {string.Join(' ', m.Land.Lakes.Take(3).Select(l => At(new(l.X, l.Z))))}; fields {string.Join(' ', m.Fields.Where(f => !f.Start).Take(3).Select(f => At(new(f.X, f.Z))))}"); return m.Land;
    }

    public static int Run(string[] args)
    {
        var o = Parse(args); var earth = new Earth(o.Sim == "planet" ? Planet(o.Seed) : new Land(o.Seed)); var quality = Quality.Parse(o.Quality);
        ISim sim = o.Sim switch
        {
            "planet" => new StandIn(o.Seed, 1, 1, earth.Height), // a war's planet, empty
            "standin" => new StandIn(o.Seed, o.Bugs, o.Men, earth.Height),
            "battle" => new Dirtside.Sim.Battle.BattleSim(new Dirtside.Sim.Battle.BattleSetup(o.Seed, o.Bugs, o.Men, Dirtside.Sim.Battle.BattleField.Country(earth, o.Seed, o.Men)) { Gathered = true }),
            "factory" => new Dirtside.Sim.Factory.FactorySim(o.Seed, earth.Height),
            "lineup" => new Crowd.CrowdLineup(earth.Height), // our soldiers, close
            "yard" => new Crowd.CrowdYard(earth.Height), // every kind of body on parade
            "gate" => new GateScene(o.Seed, o.Bugs, o.Men, earth.Height), // the graphics gate, the same every time
            "range" => new Effects.FxRange(o.Seed, earth.Height),
            _ => throw new ArgumentException($"Unknown battle '{o.Sim}'."),
        };
        // A game that keeps its own ground is drawn on that; for the others the picture digs along with what they say happened.
        if (sim is IEarthed e) earth = e.Earth;
        if (o.Torn >= 0) Tear(earth, o.Seed, o.X, o.Z, o.Torn);
        var gpu = GpuContext.CreateHeadless();
        try
        {
            int rw = Math.Max(16, (int)(o.W * o.Scale) & ~1), rh = Math.Max(16, (int)(o.H * o.Scale) & ~1);
            using var renderer = new FrameRenderer(gpu, rw, rh, earth, quality, o.W, o.H);
            using var meshes = new MeshPass(gpu, renderer.Lighting) { LodPixels = quality.LodPixels };
            renderer.Opaque.Add(meshes); renderer.Casters.Add(meshes);
            // The picture's (0, 0, 0) is a round map point near what is looked at, so floats stay fine anywhere on the planet.
            double ox = Math.Round(o.X / 1024) * 1024, oz = Math.Round(o.Z / 1024) * 1024; renderer.Ground!.Tiles.SetOrigin(ox, oz);
            var camera = new OrbitCamera { LowestPitch = 3, Focus = new Vector3((float)(o.X - ox), earth.Roofed(o.X, o.Z), (float)(o.Z - oz)), ViewWidthMetres = o.Width, YawDeg = o.Yaw, PitchDeg = o.Pitch, Ground = (x, z) => earth.Roofed(x + ox, z + oz) };
            var c = new LiveContext { Gpu = gpu, Renderer = renderer, Meshes = meshes, Sim = sim, Camera = camera, Quality = quality, Width = rw, Height = rh, OriginX = ox, OriginZ = oz };
            var dressing = new GroundDressing(meshes, renderer.Ground);
            var parts = Make(c, o.Parts);
            try { Play(o, c, parts, earth, dressing); }
            finally { Console.WriteLine(FormattableString.Invariant($"Frames in flight: the processor waited for the card outside a frame's turn {gpu.MidFrameWaits} times; {gpu.UploadedBytes / Math.Max(1.0, gpu.Frames) / 1048576:F2} MB a frame sent to the card")); gpu.Settle(); for (var i = parts.Count - 1; i >= 0; i--) parts[i].Dispose(); } // v0.2 (frames): the frames on the card finish first
        }
        finally { gpu.Dispose(); (sim as IDisposable)?.Dispose(); }
        if (gpu.ValidationErrorCount > 0) { Console.Error.WriteLine($"{gpu.ValidationErrorCount} Vulkan validation error(s)."); return 1; }
        return 0;
    }

    /// <param name="after">Told after each part, so a window can show that something happens.</param>
    /// <param name="into">Where they go as they are made, so the caller can dispose of them if one fails.</param>
    internal static List<ILivePart> Make(LiveContext c, string[]? only, Action? after = null, List<ILivePart>? into = null)
    {
        var made = into ?? [];
        var types = Assembly.GetExecutingAssembly().GetTypes().Where(t => !t.IsAbstract && typeof(ILivePart).IsAssignableFrom(t) && t.GetConstructor([typeof(LiveContext)]) is not null);
        // A part is called as its folder, so one that isn't wanted is never made (its passes would stay behind).
        foreach (var t in types.OrderBy(t => t.FullName, StringComparer.Ordinal).Where(t => only is null || only.Contains(t.Namespace!.Split('.')[^1].ToLowerInvariant())))
            { made.Add((ILivePart)t.GetConstructor([typeof(LiveContext)])!.Invoke([c])); LoadTimes.Lap(t.Name is "CrowdPart" ? "bodies to the card" : t.Name.Replace("Part", "").ToLowerInvariant()); /* v0.3.11 (load) */ after?.Invoke(); }
        Console.WriteLine($"Parts: {(made.Count == 0 ? "none yet" : string.Join(", ", made.OrderBy(p => p.Order).Select(p => p.Name)))}");
        var order = made.OrderBy(p => p.Order).ToList(); made.Clear(); made.AddRange(order); return made;
    }

    private static readonly Dictionary<string, double> _before = []; private static int _deaths;

    private static void Play(Options o, LiveContext c, List<ILivePart> parts, Earth earth, GroundDressing dressing)
    {
        const double tick = 1.0 / ISimView.TicksPerSecond; var simMs = new List<double>(); var digMs = new List<double>(); var partMs = parts.ToDictionary(p => p.Name, _ => 0.0); var tickMs = parts.ToDictionary(p => p.Name, _ => 0.0); var ticks = 0; var renderMs = 0.0; var waitMs = 0.0; var watch = new Stopwatch();
        // Sim.Tick ticks are done; tick k covers (k-1)*tick .. k*tick. A frame at time t needs tick floor(t/tick)+1 finished.
        // While the card draws, the next tick is worked out on other threads (nothing reads the simulation then); the parts are told of it before the frame that needs it.
        // A start days into a game (the factory's) is reached by the rules alone; the picture joins for the last minute.
        var alone = (long)((o.From - 60) * ISimView.TicksPerSecond); if (o.From > 600) { while (c.Sim.Tick < alone) { c.Sim.Step(); if (c.Sim is not IEarthed) Dig(c.Sim, earth); } Say($"Played {c.Sim.Tick} ticks alone"); }
        var told = c.Sim.Tick; Task? ahead = null; var next = -1.0; var stepWatch = new Stopwatch();
        void Step() { stepWatch.Restart(); c.Sim.Step(); simMs.Add(stepWatch.Elapsed.TotalMilliseconds); }
        long Need(double t) => (long)Math.Floor(t / tick + 1e-9) + 1;
        c.Gpu.WhileWaiting = () => { if (ahead is null && next >= 0 && Need(next) > told) ahead = Task.Run(Step); };
        void Reach(double t)
        {
            var need = Need(t); watch.Restart(); ahead?.GetAwaiter().GetResult(); waitMs += watch.Elapsed.TotalMilliseconds;
            while (told < need)
            {
                if (c.Sim.Tick == told) Step(); ahead = null; told++; foreach (ref readonly var h in c.Sim.Happenings) if (h.Kind == HappeningKind.Death) _deaths++; if (c.Sim is not IEarthed) { watch.Restart(); Dig(c.Sim, earth); digMs.Add(watch.Elapsed.TotalMilliseconds); } c.TickTime = (told - 1) * tick;
                foreach (var p in parts) { watch.Restart(); p.OnTick(c); tickMs[p.Name] += watch.Elapsed.TotalMilliseconds; } ticks++;
            }
            c.Blend = (float)Math.Clamp((t - c.TickTime) / tick, 0, 1); c.Between = c.Blend; /* v0.3.3 (v033-perf 4a): one tick a picture tick here */
        }
        void Move(float s)
        {
            ahead?.GetAwaiter().GetResult(); // the ground may be changing just now
            c.Camera.Focus = At(o.X + o.Drift.X * s, o.Z + o.Drift.Y * s); c.Camera.ViewWidthMetres = o.Width * MathF.Pow(o.Drift.Z, s); c.Camera.YawDeg = o.Yaw + o.Drift.W * s;
        }
        var lapWatch = new Stopwatch(); var laps = new Dictionary<string, double>(); // v0.3.8 (speed, G01): choosing what to draw, by step (FrameRenderer.Lap)
        void Draw(double t, double previous, int index, float? blend, double then = -1)
        {
            next = -1;
            c.PreviousTime = previous; c.Time = t; c.FrameIndex = index; Reach(t);
            foreach (var p in parts) { watch.Restart(); p.Frame(c); partMs[p.Name] += watch.Elapsed.TotalMilliseconds; }
            c.Renderer.Ground!.Tiles.Budget = index > 20 && t != previous ? 10 : int.MaxValue;
            var post = FrameRenderer.SettingsFor(c.Camera, c.Aspect, c.Renderer.Output.Height, c.Quality.DofTaps) with { ShadowCool = 0.45f, Saturation = 0.92f, Exposure = c.Renderer.Day?.Exposure ?? c.Renderer.Look.Exposure, Contrast = 0.42f }; post = post with { DofPixels = post.DofPixels * 0.4f }; /* v0.3.7 (F46): the hour's exposure, as Play/Picture.cs (no fixed 0.68) */ if (blend is { } b) post = post with { TaaBlend = b };
            dressing.Frame(c.Camera.Focus, c.Camera.ViewWidthMetres * 1.2f / MathF.Sin(Math.Max(c.Camera.PitchDeg - 6, 6) * MathF.PI / 180)); next = then; watch.Restart(); lapWatch.Restart(); c.Renderer.Render(c.Camera, (float)t, index, post); renderMs += watch.Elapsed.TotalMilliseconds; next = -1;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(o.Out))!); var stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(o.Out))!, Path.GetFileNameWithoutExtension(o.Out));
        Vector3 At(float x, float z) => c.Place(x, z) with { Y = earth.Roofed(x, z) };
        if (o.Bench)
        {
            c.Renderer.Lap = name => { laps[name] = laps.GetValueOrDefault(name) + lapWatch.Elapsed.TotalMilliseconds; lapWatch.Restart(); }; var hero = 0.0;
            for (var i = 0; i < 30; i++) Draw(o.From + i / 60.0, o.From + Math.Max(0, i - 1) / 60.0, i, null);
            laps.Clear();
            foreach (var k in partMs.Keys.ToList()) partMs[k] = tickMs[k] = 0; ticks = 0; renderMs = waitMs = 0; c.Renderer.Writing.Clear(); var (record0, card0) = (c.Gpu.RecordMs, c.Gpu.WaitMs);
            simMs.Clear(); digMs.Clear(); dressing.WorstMs = 0; var bin = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalPauseDuration().TotalMilliseconds, GC.GetTotalAllocatedBytes()); var wall = new double[o.Frames]; var what = new (string Name, double Ms)[o.Frames][]; var inView = 0.0; var least = int.MaxValue; var volumes = 0.0; var died = 0; _deaths = 0; var gpu = new double[o.Frames]; var passes = new Dictionary<string, double>(); var all = new Stopwatch(); var ground = Vector3.Zero; var groundWorst = Vector3.Zero;
            for (var f = 0; f < o.Frames; f++)
            {
                if (o.Drift != new Vector4(0, 0, 1, 0)) Move(f / (float)o.Frames);
                all.Restart(); Draw(o.From + (30 + f) / 60.0, o.From + (29 + f) / 60.0, 30 + f, null, o.From + (31 + f) / 60.0); wall[f] = all.Elapsed.TotalMilliseconds; died = _deaths; var now = Crowd.CrowdPart.Current?.InView ?? 0; inView += now / (double)o.Frames; least = Math.Min(least, now); volumes += (Effects.EffectsPart.Current?.VolumesNow ?? 0) / (double)o.Frames; what[f] = Split(); hero += HeroShare.Last.X / o.Frames; ground += c.Renderer.Ground!.Spent / o.Frames; groundWorst = Vector3.Max(groundWorst, c.Renderer.Ground.Spent);
                foreach (var (n, ms) in c.Renderer.LastTimings) { gpu[f] += ms; passes[n] = passes.GetValueOrDefault(n) + ms / o.Frames; }
            }
            // Where a frame's time went, by part, to name what made the worst ones.
            (string, double)[] Split() { var card = c.Renderer.LastTimings.Sum(p => p.Ms); var r = new (string, double)[partMs.Count * 2 + 5]; var n = 0; foreach (var (k, v) in partMs) { r[n++] = (k, v - _before.GetValueOrDefault(k)); _before[k] = v; } foreach (var (k, v) in tickMs) { r[n++] = (k + "'s tick", v - _before.GetValueOrDefault("t" + k)); _before["t" + k] = v; } r[n++] = ("waiting for the rules", waitMs - _before.GetValueOrDefault("w")); _before["w"] = waitMs; r[n++] = ("land", c.Renderer.Ground!.Spent.X); r[n++] = ("trenches and grass", c.Renderer.Ground.Spent.Y + c.Renderer.Ground.Spent.Z); var rec = c.Gpu.RecordMs; r[n++] = ("writing commands", rec - _before.GetValueOrDefault("r")); _before["r"] = rec; r[n] = ("the card", card); return r; }
            static double Worst(double[] v) => v.OrderByDescending(x => x).Take(Math.Max(1, v.Length / 100)).Average();
            Say($"{c.Sim.Bodies.Length} bodies, {o.W}x{o.H} (drawn at {c.Renderer.Scene.Width}x{c.Renderer.Scene.Height}) {o.Quality}: frame {wall.Average():F2} ms = {1000 / wall.Average():F0} fps, worst 1% {Worst(wall):F2} ms; graphics card {gpu.Average():F2} ms, worst 1% {Worst(gpu):F2}");
            Say($"  in the picture: {inView:F0} bodies on average, {least} at least; {volumes:F1} marched clouds alive; {died / (o.Frames / 60.0):F0} deaths a second; {(passes.ContainsKey("ssao") ? $"SSAO {passes["ssao"]:F2} ms (a free card: 0.83 to 0.94; more means something else is using it)" : $"ambient rays {passes.GetValueOrDefault("rt ambient"):F2} ms")}");
            var usual = what[0].Select((w, i) => what.Select(x => x[i].Ms).OrderBy(x => x).ElementAt(o.Frames / 2)).ToArray(); Say($"  worst frames: {string.Join("; ", Enumerable.Range(0, o.Frames).OrderByDescending(f => wall[f]).Take(6).Select(f => { var i = Enumerable.Range(0, usual.Length).MaxBy(k => what[f][k].Ms - usual[k]); return FormattableString.Invariant($"{wall[f]:F1} ms ({what[f][i].Name} {what[f][i].Ms:F1}, usually {usual[i]:F1})"); }))}");
            Say($"  card: {string.Join(", ", passes.Select(p => $"{p.Key} {p.Value:F2}"))}");
            Say($"  view {c.Camera.ViewWidthMetres:F0} m wide at {c.Camera.PitchDeg:F0} degrees; close-up share {hero:F2}; choosing what to draw, a frame: {string.Join(", ", laps.Select(p => $"{p.Key} {p.Value / o.Frames:F2}"))}"); // v0.3.8 (speed, G01, G03)
            Say($"  garbage: {GC.CollectionCount(0) - bin.Item1}/{GC.CollectionCount(1) - bin.Item2}/{GC.CollectionCount(2) - bin.Item3} collections, {GC.GetTotalPauseDuration().TotalMilliseconds - bin.Item4:F1} ms paused, {(GC.GetTotalAllocatedBytes() - bin.Item5) / 1024.0 / o.Frames:F0} KB a frame");
            Say($"  processor: simulation {(simMs.Count > 0 ? simMs.Average() : 0):F2} ms a tick, digging {(digMs.Count > 0 ? digMs.Average() : 0):F2} (worst {(digMs.Count > 0 ? digMs.Max() : 0):F2}); land {ground.X:F2} (worst {groundWorst.X:F2}), trenches {ground.Y:F2} ({groundWorst.Y:F2}), grass {ground.Z:F2} ({groundWorst.Z:F2}), timber {dressing.WorstMs:F2} at worst; {c.Renderer.Ground!.Tiles.Nodes.Count} squares, {c.Renderer.Ground.LastTufts} tufts, {c.Renderer.Ground.LastStones} stones, {c.Renderer.Ground.LastTriangles / 1e6:F1} M triangles; {string.Join(", ", partMs.Select(p => $"{p.Key} {p.Value / o.Frames:F2}"))}");
            Say($"  each tick: {string.Join(", ", tickMs.Select(p => $"{p.Key} {p.Value / Math.Max(1, ticks):F2}"))}; each frame: waiting for the rules {waitMs / o.Frames:F2}, drawing {renderMs / o.Frames:F2}, of which writing commands {(c.Gpu.RecordMs - record0) / o.Frames:F2} and waiting for the card {(c.Gpu.WaitMs - card0) / o.Frames:F2}; writing: {string.Join(", ", c.Renderer.Writing.Where(p => p.Value / o.Frames > 0.04).Select(p => $"{p.Key} {p.Value / o.Frames:F2}"))}");
        }
        else if (o.Seconds > 0)
        {
            var frames = Math.Max(1, (int)MathF.Round(o.Seconds * o.Fps)); c.Renderer.ResetHistory();
            for (var i = 0; i < 16; i++) Draw(o.From, o.From, i, null);
            for (var f = 0; f < frames; f++)
            {
                Move(f / (float)frames);
                Draw(o.From + f / (double)o.Fps, o.From + Math.Max(0, f - 1) / (double)o.Fps, 16 + f, null, o.From + (f + 1) / (double)o.Fps);
                PngWriter.Save(FormattableString.Invariant($"{stem}_{f:D4}.png"), o.W, o.H, c.Renderer.Output.ReadRgba8());
            }
            Say($"Clip: {frames} frames at {o.Fps} a second beside {stem}");
        }
        else
        {
            const int n = FrameRenderer.TaaJitterPhases;
            void Still(string file)
            {
                // A few frames thrown away first: the ground, the stains and the light grids round a new place are filled over several frames.
                for (var i = 0; i < 6; i++) Draw(o.From, o.From, i, null);
                c.Renderer.ResetHistory(); for (var i = 0; i < n; i++) Draw(o.From, o.From, i, MathF.Max(1f / (i + 1), 1f / n));
                PngWriter.Save(file, o.W, o.H, c.Renderer.Output.ReadRgba8()); Say($"Wrote {Path.GetFullPath(file)}");
            }
            Still(o.Out);
            foreach (var also in o.Also ?? [])
            {
                var cut = also.Split('='); var p = cut.Length == 2 ? cut[1].Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray() : []; if (p.Length is < 3 or > 5) throw new ArgumentException($"--also: '{also}' isn't name=X,Z,WIDTH,YAW,PITCH.");
                o = o with { X = p[0], Z = p[1], Width = p[2], Yaw = p.Length > 3 ? p[3] : 0, Pitch = p.Length > 4 ? p[4] : 40 }; c.Camera.PitchDeg = o.Pitch; Move(0); Still(Path.Combine(Path.GetDirectoryName(stem)!, cut[0] + ".png"));
            }
        }
        c.Gpu.WhileWaiting = null; c.Renderer.Lap = null; ahead?.GetAwaiter().GetResult();
        foreach (var p in parts) if (p.Summary is { } s) Console.WriteLine($"{p.Name}: {s}");
        static void Say(FormattableString s) => Console.WriteLine(FormattableString.Invariant(s));
    }

    /// <summary>For looking at the ground: an old front line. A zigzag trench with a branch and a dead end, ruts, heaps, burnt ground, N shell holes.</summary>
    private static void Tear(Earth earth, ulong seed, double x, double z, int shells)
    {
        var d = new Dice(seed + 500); double px = x + 6, pz = z - 70, from = -1, fz = 0;
        for (var i = 0; i < 20; i++) { var qx = x + 6 + (i % 2 == 0 ? 5 : 0) + d.Range(-1, 1); var qz = pz + 7; earth.Dig(px, pz, qx, qz); (px, pz) = (qx, qz); if (i == 10) (from, fz) = (qx, qz); }
        earth.Dig(from, fz, from + 12, fz + 4); earth.Dig(from + 12, fz + 4, from + 16, fz + 14); earth.Dig(from + 12, fz + 4, from + 30, fz - 3);
        double rx = x - 45, rz = z + 22; var way = -0.3f; for (var i = 0; i < 24; i++) { way += d.Range(-0.12f, 0.12f); var qx = rx + Math.Cos(way) * 4; var qz = rz + Math.Sin(way) * 4; for (var pass = 0; pass < 2; pass++) { earth.Rut(rx, rz, qx, qz, 0.28f); earth.Rut(rx - Math.Sin(way) * 2.1, rz + Math.Cos(way) * 2.1, qx - Math.Sin(way) * 2.1, qz + Math.Cos(way) * 2.1, 0.28f); } (rx, rz) = (qx, qz); }
        earth.Mound(x + 22, z + 16, 3.2f, 1.7f); earth.Mound(x + 26, z + 18, 2.2f, 1.1f); earth.Scorch(x - 12, z + 12, 5);
        for (var i = 0; i < shells; i++) { double a = d.Unit() * Math.Tau, r = Math.Pow(d.Unit(), 0.6) * 130; var heavy = d.Unit(); earth.Crater(x - 10 + Math.Cos(a) * r * 1.3, z + Math.Sin(a) * r, heavy < 0.75f ? d.Range(1.1f, 1.9f) : heavy < 0.96f ? d.Range(2, 3.4f) : d.Range(4, 6)); }
    }

    /// <summary>Does to the picture's ground what the battle says happened to it, and presses the grass where bodies walk.</summary>
    private static void Dig(ISim sim, Earth earth)
    {
        foreach (ref readonly var h in sim.Happenings) if (h.Kind == HappeningKind.Ground) earth.Apply(h); else if (h.Kind == HappeningKind.Built) Settle(sim.Kinds[h.What], earth, h.X, h.Z);
        if (sim.Tick <= 1 || sim.Tick == 20) foreach (ref readonly var p in sim.Places) if (p.Built >= 1 && (sim.Tick <= 1) == (p.Side == Side.Humans)) Settle(sim.Kinds[p.Kind], earth, p.X, p.Z);
        var b = sim.Bodies; for (var i = (int)(sim.Tick % 32); i < b.Length; i += 32)
            if (b[i].Lift < 0.1f && b[i].Velocity.LengthSquared() > 0.1f) earth.Trample(b[i].X, b[i].Z, Math.Clamp(sim.Kinds[b[i].Kind].Radius, 0.35f, 1.6f), 0.4f);
    }

    /// <summary>The ground round what is built is worn. v0.1.1 (A1 W6, track bugrules): nothing under a bug work: no mound (it jumped when the work finished) and no grey wear; each
    /// work stands on the rules' own ground (a burrow's heap, a dig's cut, a hole's crater).</summary>
    internal static void Settle(KindInfo k, Earth earth, double x, double z) { if (k.Side == Side.Humans) earth.Wear(x, z, 4.5f, 0.7f); }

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
                case "--also": o = o with { Also = v.Split(';', StringSplitOptions.RemoveEmptyEntries) }; break;
                case "--torn": o = o with { Torn = (int)Numbers(1, 1)[0] }; break;
                case "--frames": o = o with { Frames = (int)Numbers(1, 1)[0] }; break;
                // The scene drawn at this share of --width/--height and rebuilt full size by TAA (the game's sharpness slider), 0.5 to 1.
                case "--scale": o = o with { Scale = Math.Clamp(Numbers(1, 1)[0], 0.5f, 1f) }; break;
                default: throw new ArgumentException($"Unknown option {flag}.\n{Usage}");
            }
        }
        if (o.Sim == "battle" && !args.Contains("--men")) o = o with { Men = 300 };
        return o.Out == "" && !o.Bench ? throw new ArgumentException($"--live needs --out or --bench.\n{Usage}") : o.Out == "" ? o with { Out = Path.Combine(Path.GetTempPath(), "x.png") } : o;
    }
}
