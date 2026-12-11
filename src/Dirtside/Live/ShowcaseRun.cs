using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using Dirtside.Gfx;
using Dirtside.Ground;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Live;

/// <summary>What <c>--showcase</c> was asked for.</summary>
/// <param name="Taken">Governor steps taken by an earlier making of this same run (see <see cref="ShowcaseRun"/>), in its own words; "" for none.</param>
/// <param name="Spent">Seconds this run had already taken when this process was started.</param>
public sealed record ShowcaseOptions(string Out, ulong Seed, int Bugs, int Men, int Fps, bool KeepFrames, bool Bench, bool Stills, float Seconds, float Scale, string Quality, int W, int H, double MaxMinutes, string Taken = "", double Spent = 0);

/// <summary>
/// --showcase: the battle film. A real battle (the rules' own <see cref="BattleSim"/>, every part of the live picture, as <see cref="LiveRun"/> puts them together) with
/// scripted shells so the action is where the camera is; about 45 s of shots (<see cref="ShowcaseShots"/>) with three slow-motion zooms; the measured frame rate in the top
/// right corner of every frame (<see cref="FpsStamp"/>); frames piped raw to a hidden ffmpeg. No window, no sound. --bench: the same film, nothing saved, the table
/// printed. --stills: the same film, one picture a shot.
/// </summary>
public static class ShowcaseRun
{
    public const string Usage =
        "usage: Dirtside --showcase [--out <film.mp4>] [--bench | --stills] [--keep-frames] [--seed N] [--bugs 1500] [--men 300] [--fps 60] [--scale 0.64] [--quality normal]\n" +
        "                [--seconds S] [--width 1920] [--height 1080] [--max-minutes 14] [--mute]\n" +
        "  the battle film: about 45 s, hidden and silent (this mode never makes sound; --mute is taken and changes nothing)\n" +
        "  --bench        the same film, no frames saved: prints the table and writes bench.txt beside --out\n" +
        "  --stills       the same film, one picture a shot into the folder 'stills' beside --out\n" +
        "  --keep-frames  also film_0000.png ... beside the film\n" +
        "  --seconds      only the first S seconds of the film";

    /// <summary>Which copy of the game made a film; written into the stats text so films can be told apart. A copy that draws differently sets its own word.</summary>
    public static string Copy { get; set; } = "plain";
    /// <summary>One line under the title of the stats text: what this copy draws with.</summary>
    public static string CopySays { get; set; } = "no ray tracing: cascaded shadow maps and SSAO, as on a card without ray queries";
    /// <summary>Steps another copy puts on the governor's ladder before render scale and bug count.</summary>
    public static Func<ShowcaseBudget, IEnumerable<GovernorStep>>? MoreSteps { get; set; }
    /// <summary>Lines another copy adds to the stats text.</summary>
    public static Func<IEnumerable<string>>? MoreStats { get; set; }
    /// <summary>Told after every measured frame (the film's frame number, or -1 while the film is being sized), for a copy that keeps its own counts.</summary>
    public static Action<LiveContext, int>? AfterFrame { get; set; }
    /// <summary>v0.1.5: what a card with rays adds to the film (ShowcaseRt), set up once the card is known; a card without rays films as the plain copy.</summary>
    public static Action? WithRays { get; set; }

    /// <summary>Where a run starts when --scale and --bugs are not given. Set from the plain copy's bench (2026-12-08): the governor took scale 0.70, 0.64 and bugs 2500 to 1500
    /// before frame 0 on every run, one fresh process each, so the film starts there and sizing takes nothing. A copy with other costs sets its own.</summary>
    public static float StartScale { get; set; } = 0.64f;
    public static int StartBugs { get; set; } = 1500;

    public static string DefaultOut { get; set; } = "E:/Dirtside-data/out/showcase/plain/film.mp4"; // RT: a property, so the ray-traced copy sets its own folder (ShowcaseRt)
    /// <summary>RT: the note after the crowd's count in the stats text; a copy with proxies, heroes and dropped bodies says how many.</summary>
    public static Func<string>? CrowdNote { get; set; }

    public static ShowcaseOptions Parse(string[] args)
    {
        var o = new ShowcaseOptions(DefaultOut, 1, StartBugs, 300, ShowcaseShots.Fps, false, false, false, 0, StartScale, "normal", 1920, 1080, 14);
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--showcase": case "--mute": continue;
                case "--bench": o = o with { Bench = true }; continue;
                case "--stills": o = o with { Stills = true }; continue;
                case "--keep-frames": o = o with { KeepFrames = true }; continue;
            }
            if (i + 1 >= args.Length) throw new ArgumentException($"{args[i]} needs a value.\n{Usage}");
            var (flag, v) = (args[i], args[++i]);
            float Number(float least, float most) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) && float.IsFinite(f) && f >= least && f <= most ? f : throw new ArgumentException($"{flag}: '{v}' isn't a number from {least} to {most}.\n{Usage}");
            switch (flag)
            {
                case "--out": o = o with { Out = v }; break;
                case "--seed": o = o with { Seed = ulong.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var s) ? s : throw new ArgumentException($"--seed: '{v}' isn't a whole number.\n{Usage}") }; break;
                case "--bugs": o = o with { Bugs = (int)Number(100, 6000) }; break;
                case "--men": o = o with { Men = (int)Number(40, 480) }; break;
                case "--fps": o = o with { Fps = (int)Number(10, 120) }; break;
                case "--scale": o = o with { Scale = Number(0.5f, 1) }; break;
                case "--quality": o = o with { Quality = v }; break;
                case "--seconds": o = o with { Seconds = Number(0.1f, 600) }; break;
                case "--width": o = o with { W = (int)Number(320, 3840) & ~1 }; break;
                case "--height": o = o with { H = (int)Number(180, 2160) & ~1 }; break;
                case "--max-minutes": o = o with { MaxMinutes = Number(0.5f, 20) }; break;
                case "--taken": o = o with { Taken = v }; break; // the run's own: what the governor took before it started this process
                case "--spent": o = o with { Spent = Number(0, 1200) }; break;
                default: throw new ArgumentException($"Unknown option {flag}.\n{Usage}");
            }
        }
        if (o.Bench && o.Stills) throw new ArgumentException($"--bench and --stills are two runs.\n{Usage}");
        if (!o.Out.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException($"--out is the film's file and ends in .mp4.\n{Usage}");
        return o;
    }

    private static void Say(FormattableString s) => Console.WriteLine(FormattableString.Invariant(s));

    public static int Run(string[] args)
    {
        var o = Parse(args); var quality = Quality.Parse(o.Quality); var began = Stopwatch.GetTimestamp() - (long)(o.Spent * Stopwatch.Frequency); var clock = new RunClock(began);
        // v0.1.5: the card is known first, so a card without rays films plain lighting under the plain copy's word, folder and ladder.
        var gpu = GpuContext.CreateHeadless(); int? code = null; ShowcaseBudget budget; ShowcaseGovernor governor;
        try
        {
            if (gpu.HasRays && WithRays is { } rays) { rays(); if (!args.Contains("--out")) o = o with { Out = DefaultOut }; }
            budget = new ShowcaseBudget { Scale = o.Scale, Bugs = o.Bugs }; governor = ShowcaseGovernor.For(budget, MoreSteps?.Invoke(budget), !o.Taken.Contains("bugs ", StringComparison.Ordinal));
            Say($"Showcase ({Copy}): {(o.Bench ? "bench" : o.Stills ? "stills" : "film")}, {o.W}x{o.H} at {o.Fps} a second, seed {o.Seed}, {o.Bugs} bugs, {o.Men} men, render scale {o.Scale:0.00}. Governor's ladder: {string.Join("; ", governor.Ladder.Select(s => s.Name))}");
            Say($"Card: {gpu.DeviceName}; validation {(gpu.ValidationEnabled ? "on" : "off")}");
            using var w = new World(gpu, o, quality, budget); w.PreRoll();
            if (!w.Size(governor)) code = w.Film(governor, clock);
        }
        finally { gpu.Dispose(); }
        if (gpu.ValidationErrorCount > 0) { Console.Error.WriteLine($"{gpu.ValidationErrorCount} Vulkan validation error(s)."); return 1; }
        return code ?? Again(args, o, budget, governor, clock);
    }

    /// <summary>Seconds since the run began, counted through every process it started.</summary>
    public sealed class RunClock(long began) { public double Seconds => Stopwatch.GetElapsedTime(began).TotalSeconds; public double Minutes => Seconds / 60; }

    /// <summary>
    /// The governor took a step that needs the picture made again (render scale, fewer bugs). It is made again in a fresh, hidden process of this same program rather than
    /// in this one: a second picture on a card this process has already used starts from memory that is not clean. This process waits, passes on what the other says,
    /// and ends with its answer. Still one run: the clock and the cutoff carry over.
    /// </summary>
    private static int Again(string[] args, ShowcaseOptions o, ShowcaseBudget budget, ShowcaseGovernor governor, RunClock clock)
    {
        var taken = string.Join(" | ", new[] { o.Taken }.Concat(governor.Log.Select(l => l.What)).Where(t => t != ""));
        Say($"Making the picture again for: {governor.Now} ({clock.Seconds:F0} s into the run)");
        var info = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException("This program can't find itself to start again.")) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
        for (var i = 0; i < args.Length; i++) { if (args[i] is "--scale" or "--bugs" or "--taken" or "--spent") { i++; continue; } info.ArgumentList.Add(args[i]); }
        foreach (var a in (string[])["--scale", budget.Scale.ToString("0.00", CultureInfo.InvariantCulture), "--bugs", budget.Bugs.ToString(CultureInfo.InvariantCulture), "--taken", taken, "--spent", clock.Seconds.ToString("0.0", CultureInfo.InvariantCulture)]) info.ArgumentList.Add(a);
        using var p = Process.Start(info) ?? throw new InvalidOperationException("The program did not start again.");
        p.OutputDataReceived += (_, e) => { if (e.Data is not null) Console.WriteLine(e.Data); }; p.ErrorDataReceived += (_, e) => { if (e.Data is not null) Console.Error.WriteLine(e.Data); }; p.BeginOutputReadLine(); p.BeginErrorReadLine(); p.StandardInput.Close();
        var left = Math.Max(30, (o.MaxMinutes + 1.5) * 60 - clock.Seconds);
        if (!p.WaitForExit(TimeSpan.FromSeconds(left))) { try { p.Kill(true); } catch (InvalidOperationException) { } Say($"CUT OFF: the second making did not end in time"); return 1; }
        p.WaitForExit(); return p.ExitCode;
    }

    private struct Spot { public double X, Z; public int Id; public float Aim; public bool Set; public Vector2 Eased; }

    /// <summary>One making of the battle and its picture. Made again when the governor changes a number that can't change while it stands (render scale, bugs).</summary>
    private sealed class World : IDisposable
    {
        private const double Tick = 1.0 / ISimView.TicksPerSecond;
        private readonly ShowcaseOptions _o; private readonly ShowcaseBudget _budget; private readonly GpuContext _gpu; private readonly BattleSim _sim; private readonly Earth _earth; private readonly FrameRenderer _renderer; private readonly MeshPass _meshes;
        private readonly OrbitCamera _camera; private readonly LiveContext _c; private readonly GroundDressing _dressing; private readonly List<ILivePart> _parts = []; private readonly int _rw, _rh; private readonly float _scale; private readonly int _bugs;
        private readonly Spot[] _spots = new Spot[Enum.GetValues<Anchor>().Length]; private readonly GroupInfo[] _groups = new GroupInfo[2048]; private int _cue; private readonly Stopwatch _watch = new();
        private long _told, _blasts; private Task? _ahead; private double _next = -1, _simT, _previous, _zero; private int _index; private double _waitedForRules;

        public World(GpuContext gpu, ShowcaseOptions o, Quality quality, ShowcaseBudget budget)
        {
            _o = o; _budget = budget; _gpu = gpu; _scale = budget.Scale; _bugs = budget.Bugs; var land = new Earth(new Land(o.Seed));
            _sim = new BattleSim(new BattleSetup(o.Seed, _bugs, o.Men, BattleField.Country(land, o.Seed, o.Men)) { Gathered = true, SpareBugs = 600, SpareMen = 60 }); _earth = _sim.Earth;
            // Before the first step: nobody breaks and runs. (The plan also had the guns never waiting and cartridges without end: the first stills showed fifteen bursts a
            // second, the battle hidden in smoke and the card at 35 ms. The battle is fought with what it has.)
            _sim.Do(new Cheat(CheatKind.NoPanic, 1));
            _rw = Math.Max(16, (int)(o.W * _scale) & ~1); _rh = Math.Max(16, (int)(o.H * _scale) & ~1);
            try
            {
                _renderer = new FrameRenderer(gpu, _rw, _rh, _earth, quality, o.W, o.H);
                _meshes = new MeshPass(gpu, _renderer.Lighting) { LodPixels = quality.LodPixels }; _renderer.Opaque.Add(_meshes); _renderer.Casters.Add(_meshes); _renderer.Ground!.Tiles.SetOrigin(0, 0);
                _camera = new OrbitCamera { LowestPitch = 3, MinWidth = 4, Focus = new Vector3(0, _earth.Roofed(0, 0), 0), ViewWidthMetres = 150, YawDeg = 62, PitchDeg = 30, Ground = (x, z) => _earth.Roofed(x, z) };
                _c = new LiveContext { Gpu = gpu, Renderer = _renderer, Meshes = _meshes, Sim = _sim, Camera = _camera, Quality = quality, Width = _rw, Height = _rh, OriginX = 0, OriginZ = 0 };
                _dressing = new GroundDressing(_meshes, _renderer.Ground); LiveRun.Make(_c, null, null, _parts);
            }
            catch { Dispose(); throw; }
            // While the card draws, the next tick is worked out on another thread (nothing reads the battle then), as in LiveRun.
            gpu.WhileWaiting = () => { if (_ahead is null && _next >= 0 && Need(_next) > _told) _ahead = Task.Run(_sim.Step); };
            Say($"Battle: {_sim.Bodies.Length} bodies ({_bugs} bugs asked), drawn at {_rw}x{_rh} (render scale {_scale:0.00})");
        }

        public void Dispose()
        {
            _gpu.WhileWaiting = null; try { _ahead?.GetAwaiter().GetResult(); } catch (Exception) { /* the run is over either way */ }
            _gpu.Settle(); // v0.2 (frames): the frames on the card finish first
            for (var i = _parts.Count - 1; i >= 0; i--) _parts[i].Dispose(); _parts.Clear(); _meshes?.Dispose(); _renderer?.Dispose(); _sim.Dispose();
        }

        private static long Need(double t) => (long)Math.Floor(t / Tick + 1e-9) + 1;

        /// <summary>The battle stands still and nothing steps it: safe to read it and to tell it things.</summary>
        private void Quiet() { _ahead?.GetAwaiter().GetResult(); }

        private void Reach(double t)
        {
            var need = Need(t); Quiet();
            while (_told < need) { if (_sim.Tick == _told) _sim.Step(); _ahead = null; _told++; _c.TickTime = (_told - 1) * Tick; foreach (ref readonly var h in _sim.Happenings) if (h.Kind == HappeningKind.Blast) _blasts++; foreach (var p in _parts) p.OnTick(_c); }
            _c.Blend = (float)Math.Clamp((t - _c.TickTime) / Tick, 0, 1); _c.Between = _c.Blend; /* v0.3.3 (v033-perf 4a) */
        }

        /// <summary>One frame of the picture, exactly as LiveRun draws it. <paramref name="before"/>: after the battle has reached this moment and before anything reads the
        /// camera. <paramref name="then"/>: the next frame's time, so its tick can be worked out while the card draws (-1: none).</summary>
        private void Draw(double t, double previous, double then, Action? before)
        {
            _next = -1; var w = Stopwatch.GetTimestamp(); Quiet(); _waitedForRules = Stopwatch.GetElapsedTime(w).TotalMilliseconds;
            _c.PreviousTime = previous; _c.Time = t; _c.FrameIndex = _index; Reach(t); before?.Invoke();
            foreach (var p in _parts) p.Frame(_c);
            _renderer.Ground!.Tiles.Budget = _index > 20 && t != previous ? 10 : int.MaxValue;
            var post = FrameRenderer.SettingsFor(_camera, _c.Aspect, _renderer.Output.Height, _c.Quality.DofTaps) with { ShadowCool = 0.45f, Saturation = 0.92f, Exposure = _renderer.Day?.Exposure ?? _renderer.Look.Exposure, Contrast = 0.42f }; post = post with { DofPixels = post.DofPixels * 0.4f }; /* v0.3.7 (F46): the hour's exposure, as Play/Picture.cs (no fixed 0.68) */
            _dressing.Frame(_camera.Focus, _camera.ViewWidthMetres * 1.2f / MathF.Sin(Math.Max(_camera.PitchDeg - 6, 6) * MathF.PI / 180));
            _next = then; _renderer.Render(_camera, (float)t, _index, post); _next = -1; _index++;
        }


        // ---- What the film makes happen

        /// <summary>Cues due by this moment of the film (seconds; below 0 before the first frame). The battle must stand still.</summary>
        private void Due(double filmSeconds)
        {
            var cues = ShowcaseShots.Cues;
            for (; _cue < cues.Length && cues[_cue].At <= filmSeconds; _cue++)
            {
                var q = cues[_cue]; ref var a = ref Find(q.On, false); float x = (float)(a.X + q.X), z = (float)(a.Z + q.Z);
                switch (q.Kind)
                {
                    case FilmCueKind.Burst: _sim.Do(new Cheat(CheatKind.Burst, X: x, Z: z, Size: q.Size)); break;
                    case FilmCueKind.Put: Say($"  cue {q.At:F1} s: {_sim.Do(new Cheat(CheatKind.Put, q.What, q.Many, x, z))} at {x:F0}, {z:F0}"); break;
                    case FilmCueKind.Switch: Say($"  cue {q.At:F1} s: {(CheatKind)q.What} {_sim.Do(new Cheat((CheatKind)q.What, q.Many))}"); break;
                    case FilmCueKind.Fire:
                        var n = _sim.CopyGroups(_groups);
                        for (var i = 0; i < n; i++) if (_groups[i] is { Side: Side.Humans, Kind: GroupKind.Howitzers or GroupKind.Mortars } g)
                        {
                            var order = new Order(OrderKind.Fire, g.Number, x, z - q.Size, x, z + q.Size, (int)FireSize.Full); var guess = _sim.Guess(order); _sim.Give(order);
                            Say($"  cue {q.At:F1} s: {g.Kind} told to fire at {x:F0}, {z:F0}: {(guess.Can ? FormattableString.Invariant($"{guess.Shells} shells, the first in {guess.Seconds:F1} s") : guess.Why)}");
                        }
                        break;
                }
            }
        }

        /// <summary>Where an anchor is in the battle. Found the first time it is asked for; <paramref name="again"/>: found afresh (a shot begins).</summary>
        private ref Spot Find(Anchor on, bool again)
        {
            ref var s = ref _spots[(int)on]; if (s.Set && !again) return ref s;
            var b = _sim.Bodies; var kinds = _sim.Kinds; var was = s; s = new Spot { Id = -1, Set = true };
            switch (on)
            {
                case Anchor.Front: break; // the trench runs through the map's middle
                case Anchor.BugMass: case Anchor.Barrage:
                {
                    // The fullest 10 m square of living bugs before the trench.
                    float from = on == Anchor.BugMass ? -72 : -95, to = on == Anchor.BugMass ? -16 : -32; const int cell = 10, across = 12, deep = 10; Span<int> count = stackalloc int[across * deep];
                    foreach (ref readonly var v in b) { if (v.Side != Side.Bugs || v.Act == Act.Dead || v.X < from || v.X >= to || Math.Abs(v.Z) >= across * cell / 2) continue; var i = Math.Min(deep - 1, (int)((v.X - from) / cell)) * across + (int)((v.Z + across * cell / 2) / cell); count[i]++; }
                    var best = -1; for (var i = 0; i < count.Length; i++) if (count[i] > 0 && (best < 0 || count[i] > count[best])) best = i;
                    if (best < 0) { s.X = (from + to) / 2; s.Z = 0; } else { s.X = from + (best / across + 0.5) * cell; s.Z = (best % across + 0.5) * cell - across * cell / 2; }
                    break;
                }
                case Anchor.TrackBug:
                {
                    // A walking bug in the open, the bigger the better, the nearer the middle the better.
                    var best = float.MinValue;
                    foreach (ref readonly var v in b)
                    {
                        if (v.Side != Side.Bugs || v.Act == Act.Dead || v.Lift > 0.3f) continue; var open = v.X is > -70 and < -18 && Math.Abs(v.Z) < 50; var score = (open ? 100 : 0) + (v.Velocity.Length() > 0.6f ? 40 : 0) + Math.Min(kinds[v.Kind].Radius, 1.2f) * 30 - (float)(Math.Abs(v.X + 38) + Math.Abs(v.Z)) * 0.3f;
                        if (score > best) { best = score; (s.X, s.Z, s.Id) = (v.X, v.Z, v.Id); }
                    }
                    if (s.Id < 0) (s.X, s.Z) = (-35, 0);
                    break;
                }
                case Anchor.FlameBugs:
                {
                    // Where the living flame bugs nearest our trench stand together; with none, where they were put.
                    double x = 0, z = 0; var n = 0; foreach (ref readonly var v in b) if (v.Side == Side.Bugs && v.Act != Act.Dead && kinds[v.Kind].Name == "bug_taper" && v.X > -45 && Math.Abs(v.Z - 16) < 40) { x += v.X; z += v.Z; n++; }
                    if (n > 0) { s.X = x / n; s.Z = z / n; } else { s.X = -10; s.Z = 16; } Say($"  flame bugs in the shot: {n}");
                    break;
                }
                case Anchor.Nest:
                {
                    // The same gunner as before if he lives; else a living machine gunner in the front trench, firing if one is, near the middle.
                    var best = float.MinValue;
                    foreach (ref readonly var v in b)
                    {
                        if (v.Side != Side.Humans || v.Act == Act.Dead || v.Health <= 0 || !kinds[v.Kind].Name.Contains("gunner", StringComparison.Ordinal) || v.X > 20) continue;
                        var score = (v.Id == was.Id && was.Set ? 1000 : 0) + (v.Act is Act.Fire or Act.Aim ? 60 : 0) - (float)Math.Abs(v.Z) - (float)Math.Abs(v.X) * 2;
                        if (score > best) { best = score; (s.X, s.Z, s.Id, s.Aim) = (v.X, v.Z, v.Id, v.AimYaw); }
                    }
                    if (s.Id < 0) s.Aim = -MathF.PI / 2; // nobody: the trench, looking west at the bugs
                    else if (MathF.Sin(s.Aim) > 0.2f) s.Aim = -MathF.PI / 2; // he looks back over his shoulder just now: the bugs are west
                    break;
                }
            }
            s.Eased = new Vector2((float)s.X, (float)s.Z); return ref s;
        }

        /// <summary>The camera for a moment of a shot. The battle must have reached the frame's time.</summary>
        private void Place(int shot, float local)
        {
            var s = ShowcaseShots.Table[shot]; ref var a = ref _spots[(int)s.On]; var p = ShowcaseShots.PoseAt(shot, local);
            if (s.Follow && a.Id >= 0)
            {
                // Where the body is drawn this frame (between its last two ticks), eased so a stumble doesn't shake the picture.
                foreach (ref readonly var v in _sim.Bodies) if (v.Id == a.Id) { var back = (float)Tick * (1 - _c.Blend); (a.X, a.Z) = (v.X - v.Velocity.X * back, v.Z - v.Velocity.Y * back); break; }
                a.Eased += (new Vector2((float)a.X, (float)a.Z) - a.Eased) * 0.18f;
            }
            else a.Eased = new Vector2((float)a.X, (float)a.Z);
            float x = a.Eased.X, z = a.Eased.Y, yaw = p.Yaw;
            if (s.AlongAim) { float sin = MathF.Sin(a.Aim), cos = MathF.Cos(a.Aim); x += sin * p.X + cos * p.Z; z += cos * p.X - sin * p.Z; yaw += a.Aim * 180 / MathF.PI + 180; } else { x += p.X; z += p.Z; }
            _camera.Focus = new Vector3(x, _earth.Roofed(x, z) + p.Lift, z); _camera.ViewWidthMetres = p.Width; _camera.YawDeg = yaw; _camera.PitchDeg = p.Pitch;
        }

        /// <summary>A cut to a shot: the anchor found afresh, history dropped, and frames thrown away while time stands still.</summary>
        private void Cut(int shot, float local)
        {
            Quiet(); Find(ShowcaseShots.Table[shot].On, true); _camera.MarkCut(); _renderer.ResetHistory();
            for (var i = 0; i < ShowcaseShots.SettleFrames; i++) Draw(_simT, _simT, -1, () => Place(shot, local));
        }

        /// <summary>The battle before the film: played through tick by tick, nothing drawn until the end.</summary>
        public void PreRoll()
        {
            var w = Stopwatch.StartNew();
            for (var t = 0.0; t < ShowcaseShots.PreRoll; t += Tick) { Due(t - ShowcaseShots.PreRoll); Reach(t); }
            _simT = _previous = _zero = ShowcaseShots.PreRoll; Place(0, 0); for (var i = 0; i < 16; i++) Draw(_simT, _simT, -1, null);
            var bugs = 0; var men = 0; var dead = 0; foreach (ref readonly var v in _sim.Bodies) { if (v.Act == Act.Dead) dead++; else if (v.Side == Side.Bugs) bugs++; else if (v.Side == Side.Humans) men++; }
            Say($"Before the film: {ShowcaseShots.PreRoll:0} s of battle in {w.Elapsed.TotalSeconds:F1} s; {bugs} bugs and {men} of ours alive, {dead} dead on the field");
        }

        /// <summary>One timed frame at the battle's own speed (or slower). Says the frame's time on the clock, the card's own time and the wait for the card, in ms.</summary>
        private (double Frame, double Card, double Wait) Timed(float speed, Action before)
        {
            var wait0 = _gpu.WaitMs; var t0 = Stopwatch.GetTimestamp(); var step = speed / _o.Fps;
            Draw(_simT, _previous, _simT + step, before);
            var frame = Stopwatch.GetElapsedTime(t0).TotalMilliseconds; var card = 0.0; foreach (var (_, ms) in _renderer.LastTimings) card += ms;
            _previous = _simT; _simT += step; return (frame, card, _gpu.WaitMs - wait0);
        }

        /// <summary>Sizes the film before frame 0: looks at the start and the end of every shot for a moment and feeds the governor. True: it took a step that needs the
        /// picture made again (the caller throws this one away).</summary>
        public bool Size(ShowcaseGovernor governor)
        {
            var w = Stopwatch.StartNew(); double worstCard = 0, worstFrame = 0; var worst = ""; governor.NeverUp = true;
            for (var shot = 0; shot < ShowcaseShots.Table.Length; shot++)
                foreach (var local in (ReadOnlySpan<float>)[0, ShowcaseShots.Table[shot].Seconds])
                {
                    Cut(shot, local); double card = 0, frame = 0; const int n = 24;
                    for (var i = 0; i < n; i++)
                    {
                        var m = Timed(1, () => Place(shot, local)); card += m.Card / n; frame += m.Frame / n; AfterFrame?.Invoke(_c, -1);
                        var v = governor.Feed(m.Card, m.Frame, m.Wait, true);
                        if (v.Move == GovernorMove.Down && !governor.Ladder[v.Step].Live) { Say($"Sizing, shot '{ShowcaseShots.Table[shot].Name}': {governor.Log[^1].What}"); return true; }
                    }
                    if (frame > worstFrame) (worstCard, worstFrame, worst) = (card, frame, ShowcaseShots.Table[shot].Name);
                }
            Array.Clear(_spots); _zero = _simT; governor.NeverUp = false; governor.Forget();
            Say($"Sized in {w.Elapsed.TotalSeconds:F1} s: heaviest look '{worst}', frame {worstFrame:F1} ms, card {worstCard:F1} ms; {governor.Now}");
            return false;
        }

        // ---- The film

        public int Film(ShowcaseGovernor governor, RunClock clock)
        {
            var o = _o; var all = ShowcaseShots.Frames(o.Fps); var frames = o.Seconds > 0 ? Math.Min(all, Math.Max(1, (int)MathF.Round(o.Seconds * o.Fps))) : all;
            var folder = Path.GetDirectoryName(Path.GetFullPath(o.Out))!; var stem = Path.Combine(folder, Path.GetFileNameWithoutExtension(o.Out)); Directory.CreateDirectory(folder);
            var stills = Path.Combine(folder, "stills"); if (o.Stills) Directory.CreateDirectory(stills); var save = !o.Bench && !o.Stills;
            var pixels = new byte[o.W * o.H * 4]; var stamp = new FpsStamp(o.W, o.H); using var film = save ? new Encoder(o) : null;
            var wall = new double[frames]; var card = new double[frames]; var of = new int[frames]; var passes = new Dictionary<string, double>(); double inView = 0, clouds = 0; var deaths0 = Dead();
            var shot = -1; var cutOff = ""; var done = 0; var sim0 = _simT; var blasts0 = _blasts;
            for (var f = 0; f < frames; f++)
            {
                var film_t = f / (double)o.Fps; var (now, local) = ShowcaseShots.Where(film_t); var speed = ShowcaseShots.Speed(film_t);
                if (now != shot) { Quiet(); Due(film_t); Cut(now, local); shot = now; Say($"  {film_t,5:F1} s  shot {now + 1} '{ShowcaseShots.Table[now].Name}'  ({clock.Seconds:F0} s into the run)"); }
                var m = Timed(speed, () => { Due(film_t); Place(now, local); });
                wall[f] = m.Frame; card[f] = m.Card; of[f] = now; stamp.Frame(m.Frame); governor.Feed(m.Card, m.Frame, m.Wait, false); AfterFrame?.Invoke(_c, f);
                foreach (var (name, ms) in _renderer.LastTimings) passes[name] = passes.GetValueOrDefault(name) + ms;
                inView += Crowd.CrowdPart.Current?.InView ?? 0; clouds += Effects.EffectsPart.Current?.VolumesNow ?? 0; done = f + 1;
                var still = o.Stills && f == (int)MathF.Round((ShowcaseShots.Start(now) + ShowcaseShots.Table[now].StillAt) * o.Fps);
                if (save || still)
                {
                    _renderer.Output.ReadRgba8(pixels); stamp.Draw(pixels, m.Frame, m.Card, speed);
                    film?.Write(pixels); if (save && o.KeepFrames) PngWriter.Save(FormattableString.Invariant($"{stem}_{f:D4}.png"), o.W, o.H, pixels);
                    if (still) { var file = Path.Combine(stills, FormattableString.Invariant($"still_{now + 1}_{ShowcaseShots.Table[now].Name.Replace(' ', '_').Replace(":", "")}.png")); PngWriter.Save(file, o.W, o.H, pixels); Say($"  wrote {file}"); }
                }
                // The run stops itself, cleanly, before anything has to kill it (lore: the 40 GB shot run).
                if (clock.Minutes > o.MaxMinutes) { cutOff = FormattableString.Invariant($"CUT OFF at frame {done} of {frames}: the run passed {o.MaxMinutes:0.#} minutes"); break; }
                if ((f & 63) == 0 && Environment.WorkingSet > 12L << 30) { cutOff = FormattableString.Invariant($"CUT OFF at frame {done} of {frames}: the run held more than 12 GB of memory"); break; }
            }
            Quiet(); var encoded = film?.Finish() ?? "";
            var text = Stats(o, governor, wall.AsSpan(0, done), card.AsSpan(0, done), of.AsSpan(0, done), passes, inView / Math.Max(1, done), clouds / Math.Max(1, done), Dead() - deaths0, _blasts - blasts0, _simT - sim0, frames, cutOff, encoded, save, clock);
            Console.WriteLine(text);
            var stats = o.Bench ? Path.Combine(folder, "bench.txt") : o.Stills ? Path.Combine(stills, "stills.txt") : stem + ".txt"; File.WriteAllText(stats, text); Say($"Wrote {stats}");
            if (save && cutOff == "" && encoded == "") Say($"Wrote {Path.GetFullPath(o.Out)}");
            foreach (var p in _parts) if (p.Summary is { } s) Console.WriteLine($"{p.Name}: {s}");
            return cutOff != "" || encoded != "" ? 1 : 0;
        }

        private int Dead() { var n = 0; foreach (ref readonly var v in _sim.Bodies) if (v.Act == Act.Dead) n++; return n; }

        private string Stats(ShowcaseOptions o, ShowcaseGovernor governor, ReadOnlySpan<double> wall, ReadOnlySpan<double> card, ReadOnlySpan<int> of, Dictionary<string, double> passes, double inView, double clouds, int died, long blasts, double simSeconds, int asked, string cutOff, string encoded, bool saved, RunClock clock)
        {
            var t = new StringBuilder(); var inv = CultureInfo.InvariantCulture; void Line(FormattableString s) => t.Append(s.ToString(inv)).Append("\r\n"); var n = wall.Length; var budget = 1000.0 / o.Fps;
            static double Mean(ReadOnlySpan<double> v) { if (v.Length == 0) return 0; var s = 0.0; foreach (var x in v) s += x; return s / v.Length; }
            static double Worst(ReadOnlySpan<double> v) { if (v.Length == 0) return 0; var a = v.ToArray(); Array.Sort(a); var k = Math.Max(1, a.Length / 100); var s = 0.0; for (var i = a.Length - k; i < a.Length; i++) s += a[i]; return s / k; }
            double Share(ReadOnlySpan<double> v) { if (v.Length == 0) return 0; var k = 0; foreach (var x in v) if (x <= budget) k++; return 100.0 * k / v.Length; }
            Line($"Dirtside showcase film");
            Line($"copy: {Copy}  ({CopySays})");
            Line($"run: {(o.Bench ? "bench (no frames saved)" : o.Stills ? "stills (one picture a shot)" : "film")}; game {GameVersion.Number}; card {_gpu.DeviceName}");
            if (cutOff != "") Line($"{cutOff}");
            if (encoded != "") Line($"THE FILM FILE IS NOT GOOD: {encoded}");
            Line($"film: {n} of {asked} frames, {n / (double)o.Fps:F1} s at {o.Fps} a second, {o.W}x{o.H} (drawn at {_rw}x{_rh}, render scale {_scale:0.00}), quality {o.Quality}, seed {o.Seed}, {_bugs} bugs and {o.Men} men at the start; {simSeconds:F1} s of battle (slow motion takes the rest)");
            Line($"frame rate: mean {1000 / Math.Max(1e-6, Mean(wall)):F1} fps (frame {Mean(wall):F2} ms); worst 1% of frames {Worst(wall):F2} ms = {1000 / Math.Max(1e-6, Worst(wall)):F0} fps; {Share(wall):F1}% of frames at {o.Fps} or better");
            Line($"graphics card: mean {Mean(card):F2} ms a frame, worst 1% {Worst(card):F2} ms");
            Line($"how the frame is timed: the clock round one whole frame (waiting for the rules, every part, writing commands, the card until it has finished); reading the picture back and encoding are outside it. Card: the sum of the GPU's own timestamps.");
            Line($"");
            Line($"by shot:");
            Line($"  {"shot",-24} {"s",5} {"fps",7} {"worst 1%",9} {"at " + o.Fps + "+",8} {"frame ms",9} {"card ms",8}");
            for (var s = 0; s < ShowcaseShots.Table.Length; s++)
            {
                int a = 0; while (a < n && of[a] != s) a++; var b = a; while (b < n && of[b] == s) b++; if (b == a) continue; var ws = wall[a..b]; var slow = ShowcaseShots.Table[s].Slow < 1 ? FormattableString.Invariant($"  slow motion {ShowcaseShots.Table[s].Slow:0.00}x") : "";
                Line($"  {ShowcaseShots.Table[s].Name,-24} {(b - a) / (double)o.Fps,5:F1} {1000 / Math.Max(1e-6, Mean(ws)),7:F1} {1000 / Math.Max(1e-6, Worst(ws)),9:F0} {Share(ws),7:F1}% {Mean(ws),9:F2} {Mean(card[a..b]),8:F2}{slow}");
            }
            Line($"");
            Line($"card ms per pass (mean): {string.Join(", ", passes.Select(p => FormattableString.Invariant($"{p.Key} {p.Value / Math.Max(1, n):F2}")))}");
            Line($"governor: taken before frame 0: {(o.Taken == "" ? "nothing" : o.Taken)}; ladder left [{string.Join("; ", governor.Ladder.Select(s => s.Name))}]; steps during the film: {(governor.Log.Count == 0 ? "none" : string.Join(" | ", governor.Log.Select(l => l.What)))}; asked {governor.Held} time(s) during the film for a step that can only be taken before it; asked {governor.NoneLeft} time(s) during the film with no step left to take; {governor.Over} of {governor.FilmFrames} film frames over budget (card above {ShowcaseGovernor.CardHigh} ms or frame above {ShowcaseGovernor.FrameHigh} ms)");
            Line($"crowd: {inView:F0} bodies in the picture on average, all drawn as they are {CrowdNote?.Invoke() ?? "(this copy has no proxies, heroes or dropped bodies)"}; {clouds:F1} marched clouds alive on average; {died} died and {blasts} shells, grenades and bugs burst during the film ({blasts / Math.Max(0.1, simSeconds):F1} a second of battle)");
            foreach (var more in MoreStats?.Invoke() ?? []) t.Append(more).Append("\r\n");
            Line($"the run took {clock.Seconds:F0} s{(saved ? "; frames went raw to a hidden ffmpeg (libx264, crf 14)" : "")}");
            return t.ToString();
        }
    }

    /// <summary>A hidden ffmpeg that takes raw RGBA frames on its standard input.</summary>
    private sealed class Encoder : IDisposable
    {
        private readonly Process _p; private readonly Stream _in; private readonly StringBuilder _said = new(); private bool _finished; private string _trouble = "";

        public Encoder(ShowcaseOptions o)
        {
            var info = new ProcessStartInfo("ffmpeg") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (var a in (string[])["-hide_banner", "-loglevel", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgba", "-s", $"{o.W}x{o.H}", "-r", o.Fps.ToString(CultureInfo.InvariantCulture), "-i", "-", "-an", "-c:v", "libx264", "-preset", "veryfast", "-crf", "14", "-threads", "3", "-pix_fmt", "yuv420p", "-movflags", "+faststart", Path.GetFullPath(o.Out)]) info.ArgumentList.Add(a);
            try { _p = Process.Start(info) ?? throw new InvalidOperationException("ffmpeg did not start."); }
            catch (System.ComponentModel.Win32Exception e) { throw new FileNotFoundException($"The film needs ffmpeg on the PATH: {e.Message}"); }
            _p.ErrorDataReceived += (_, e) => { if (e.Data is { Length: > 0 } line) lock (_said) _said.AppendLine(line); }; _p.OutputDataReceived += (_, _) => { }; _p.BeginErrorReadLine(); _p.BeginOutputReadLine(); _in = _p.StandardInput.BaseStream;
        }

        public void Write(ReadOnlySpan<byte> frame)
        {
            if (_trouble != "") return;
            try { _in.Write(frame); } catch (IOException e) { _trouble = $"ffmpeg stopped taking frames: {e.Message}"; }
        }

        /// <summary>Closes the film. "" if ffmpeg said it went well, else what went wrong.</summary>
        public string Finish()
        {
            if (_finished) return _trouble; _finished = true;
            try { _in.Flush(); _in.Close(); } catch (IOException e) { if (_trouble == "") _trouble = e.Message; }
            if (!_p.WaitForExit(120_000)) { try { _p.Kill(true); } catch (InvalidOperationException) { } if (_trouble == "") _trouble = "ffmpeg did not finish in two minutes and was stopped"; }
            else if (_p.ExitCode != 0 && _trouble == "") _trouble = $"ffmpeg ended with {_p.ExitCode}";
            lock (_said) if (_said.Length > 0 && _trouble != "") _trouble += ": " + _said.ToString().Trim();
            return _trouble;
        }

        public void Dispose() { if (!_finished) { try { _in.Close(); } catch (IOException) { } try { if (!_p.WaitForExit(5000)) _p.Kill(true); } catch (InvalidOperationException) { } } _p.Dispose(); }
    }
}
