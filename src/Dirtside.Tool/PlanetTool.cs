using System.Diagnostics;
using System.Globalization;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tool;

/// <summary>The whole planet under load, without a picture: great fights anywhere, marches from one headquarters to the other, time run fast, and the same war on any number of threads.</summary>
internal static class PlanetTool
{
    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; const string usage = """
            Dirtside.Tool planet --fight [--also]   10,000 bugs against 600 soldiers at one place; with --also two other fights of 1,000 ten kilometres away, and 5,000 asleep at the Hive
            Dirtside.Tool planet --march            squads in trucks and on foot, and nests, all the way from one headquarters to the other, time run fast
            Dirtside.Tool planet --hour             an hour of a quiet war as fast as it goes
            Dirtside.Tool planet --hash [--also]    the fight's number at 1, 4 and 10 threads
            --march --where: where those still on the way are, every ten minutes
            All: [--seed N] [--half M] [--apart M] [--threads N] [--seconds S] [--bugs N] [--squads N]
            --again N: the same fight N times, and for each tick the quickest, so that what else the PC does counts less
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i < args.Length; i++) { if (args[i] is "--fight" or "--also" or "--march" or "--hour" or "--hash" or "--where") o[args[i]] = ""; else if (i + 1 < args.Length) { o[args[i]] = args[i + 1]; i++; } } if (args.Length == 0) { Console.Error.WriteLine(usage); return 1; }
        double Num(string k, double d) => o.TryGetValue(k, out var v) ? double.Parse(v) : d; var seed = (ulong)Num("--seed", 7); float half = (float)Num("--half", 16000), apart = (float)Num("--apart", half >= 8000 ? half >= 16000 ? half >= 24000 ? 27000 : 18000 : 9000 : 1600); var also = o.ContainsKey("--also"); var threads = (int)Num("--threads", 4);
        BattleSim Make(int squads, int bugs, int on) => BattleSim.NewWar(seed, new WarSetup(half, apart, squads, bugs), null, on);
        if (o.ContainsKey("--hash"))
        {
            ulong first = 0; foreach (var t in (int[])[1, 4, 10]) { using var s = Make(0, also ? 5000 : 0, t); Fights(s, also); for (var i = 0; i < Num("--seconds", 60) * 20; i++) s.Step(); var h = s.Hash(); Console.WriteLine($"{t,2} threads: {h:X16}, {s.Tally.BugsLost} bugs and {s.Tally.MenLost} people lost"); if (first == 0) first = h; else if (first != h) { Console.WriteLine("DIFFERENT"); return 1; } } Console.WriteLine("same war"); return 0;
        }
        var made = Stopwatch.StartNew(); if (o.ContainsKey("--fight"))
        {
            var n = (int)(Num("--seconds", 120) * 20); double[]? least = null; for (var again = 0; again < Num("--again", 1); again++)
            {
                using var s = Make(0, also ? 5000 : 0, threads); Fights(s, also); Console.WriteLine($"made in {made.Elapsed.TotalSeconds:F1} s"); var r = new Times(s); for (var i = 1; i <= n; i++) { r.Step(); if ((i % 400 == 0 || i == n) && again == 0) r.Line(); } r.End(); if (least is null) least = r.All; else for (var i = 0; i < n; i++) least[i] = Math.Min(least[i], r.All[i]);
            }
            Console.WriteLine($"the quickest of the runs for each tick (the PC had other work too): {Times.Say(least!)}; the dearest ticks: {string.Join(", ", least!.Select((t, i) => (t, i)).OrderByDescending(x => x.t).Take(5).Select(x => $"{x.i + 1} ({x.t:F0} ms)"))}"); return 0;
        }
        if (o.ContainsKey("--march")) { Where = o.ContainsKey("--where"); using var s = Make((int)Num("--squads", 20), (int)Num("--bugs", 5000), threads); March(s, Num("--seconds", 7200)); return 0; }
        if (o.ContainsKey("--hour"))
        {
            using var s = Make((int)Num("--squads", 10), (int)Num("--bugs", 5000), threads); Console.WriteLine($"made in {made.Elapsed.TotalSeconds:F1} s"); var w = Stopwatch.StartNew(); var all = (int)(Num("--seconds", 3600) * 20); var done = 0; var worst = 0.0; var stops = 0; while (done < all) { var t = Stopwatch.GetTimestamp(); var n = s.Run(Math.Min(20, all - done), out var why); done += n; worst = Math.Max(worst, Stopwatch.GetElapsedTime(t).TotalMilliseconds / n); if (why != "" && stops++ < 5) Console.WriteLine($"stopped at {done / 20} s: {why}"); }
            var sec = w.Elapsed.TotalSeconds; Console.WriteLine($"{done / 20} s of war in {sec:F1} s: {done / 20 / sec:F0} times as fast; {sec * 1000 / done:F2} ms a tick, the worst second {worst:F1} a tick; {s.Timings()}"); new Times(s).End(); return 0;
        }
        Console.Error.WriteLine(usage); return 1;
    }

    /// <summary>Puts a great fight half way between the headquarters and to one side, and two smaller ones ten kilometres from it.</summary>
    internal static void Fights(BattleSim s, bool also)
    {
        s.Do(new Cheat(CheatKind.CommandBugs, 1)); var mixedBugs = Index(s, "Bugs, mixed"); var mixedMen = Index(s, "Soldiers, mixed"); Place(0, 3000, also ? 594 : 605, also ? 9950 : 10000); if (also) { Place(2000, -7000, 44, 960); Place(-9000, 9000, 33, 960); }
        void Place(float x, float z, int men, int bugs)
        {
            // The open, level ground nearest to that place, with room for a great fight.
            if (s.Map is { } map) { var o = map.Overview; var best = 1e18f; float gx = x, gz = z; for (var c = 0; c < o.Cost.Length; c++) { var p = o.Middle(c); var d = (p.X - x) * (p.X - x) + (p.Y - z) * (p.Y - z); if (d >= best || MathF.Abs(p.X) > o.Half - 1500 || MathF.Abs(p.Y) > o.Half - 1500) continue; var free = true; for (var j = -6; j <= 6 && free; j += 2) for (var i = -10; i <= 2 && free; i += 2) { var k = o.At(p.X + i * 64, p.Y + j * 64); free = o.Cost[k] > 0 && o.Ground[k] is GroundKind.Open or GroundKind.Wood; } if (free) { best = d; gx = p.X; gz = p.Y; } } x = gx; z = gz; Console.WriteLine($"a fight of {men} and {bugs} at {x:F0}, {z:F0}"); }
            var q = 0; for (var left = men; left > 0; left -= 11, q++) s.Do(new Cheat(CheatKind.Put, mixedMen, Math.Min(11, left), x + q / 14 * 16, z + (q % 14 - 6.5f) * 22)); var before = Houses(s); for (var left = bugs; left > 0; left -= 125, q++) { var k = (bugs - left) / 125; s.Do(new Cheat(CheatKind.Put, mixedBugs, Math.Min(125, left), x - 260 - k / 10 * 55, z + (k % 10 - 4.5f) * 62)); }
            foreach (var h in Houses(s)) if (!before.Contains(h)) s.Give(new Order(OrderKind.Attack, h, x + 12, z + (h % 10 - 4.5f) * 26));
        }
    }
    private static bool Where; private static int Index(BattleSim s, string name) { for (var i = 0; i < s.Puttable.Count; i++) if (s.Puttable[i].Name == name) return i; return -1; }
    private static GroupInfo[] Groups(BattleSim s) { var g = new GroupInfo[1024]; return g[..s.CopyGroups(g)]; }
    private static HashSet<int> Houses(BattleSim s) => Groups(s).Where(g => g.Kind == GroupKind.Household && g.Able > 0).Select(g => g.Number).ToHashSet();

    /// <summary>Half the squads by truck, half on foot, and eight nests the other way, on lines that keep apart.</summary>
    private static void March(BattleSim s, double seconds)
    {
        s.Building(s.War.Ours, out var ship); s.Building(s.War.Theirs, out var hive); var way = new System.Numerics.Vector2(hive.X - ship.X, hive.Z - ship.Z); var far = way.Length(); way /= far; var side = new System.Numerics.Vector2(-way.Y, way.X); s.Do(new Cheat(CheatKind.CommandBugs, 1)); var make = s.Makes.First(m => m.Made == Made.Truck).Number; for (var i = 0; i < 12; i++) s.Give(new Order(OrderKind.Make, s.War.Ours, What: make));
        var groups = Groups(s); var squads = groups.Where(g => g.Kind == GroupKind.Squad).ToArray(); var nests = groups.Where(g => g.Kind == GroupKind.Household).Take(8).ToArray(); var goal = new Dictionary<int, (System.Numerics.Vector2 To, System.Numerics.Vector2 From)>(); for (var i = 0; i < 20 * 420; i++) s.Step(); // the trucks are made
        for (var k = 0; k < squads.Length; k++) { var g = squads[k]; var to = new System.Numerics.Vector2(hive.X, hive.Z) - way * 1600 + side * (1500 + k % 10 * 30); goal[g.Number] = (to, new(g.X, g.Z)); s.Give(new Order(k % 2 == 0 ? OrderKind.Move : OrderKind.Attack, g.Number, to.X, to.Y)); }
        for (var k = 0; k < nests.Length; k++) { var g = nests[k]; var to = new System.Numerics.Vector2(ship.X, ship.Z) + way * 1600 - side * (2000 + k * 70); goal[g.Number] = (to, new(g.X, g.Z)); s.Give(new Order(OrderKind.Move, g.Number, to.X, to.Y)); }
        Console.WriteLine($"headquarters {far / 1000:F1} km apart; {squads.Length} squads (every second told to move, so by truck; {s.War.Trucks} trucks) and {nests.Length} nests set out"); var there = new Dictionary<int, double>(); var start = s.Tick; var w = Stopwatch.StartNew(); var r = new Times(s); var slow = 0L; var last = 0L; while (s.Tick - start < seconds * 20 && there.Count < goal.Count)
        {
            var n = s.Run(20, out var why); if (n == 1 && why != "") slow++; var t = (s.Tick - start) / 20.0; foreach (var g in Groups(s)) if (goal.TryGetValue(g.Number, out var q) && !there.ContainsKey(g.Number) && System.Numerics.Vector2.Distance(new(g.X, g.Z), q.To) < 60) { there[g.Number] = t; var d = System.Numerics.Vector2.Distance(q.From, q.To); Console.WriteLine($"  {t / 60,5:F1} min: {g.Kind} {g.Number} is there with {g.Able} of {g.Full}, {d / 1000:F1} km as the crow flies, {d / t:F1} m/s"); }
            if ((s.Tick - start) / 12000 == last) continue; if (Where) s.ShowAll = true; if (Where) foreach (var g in Groups(s)) if (goal.ContainsKey(g.Number) && !there.ContainsKey(g.Number) && g.Able > 0) { var held = 0; float hx = 0, hz = 0; foreach (ref readonly var b in s.Bodies) if (b.Act != Act.Dead && s.GroupOf(b.Id) == g.Number && b.Velocity.LengthSquared() < 0.04f) { held++; hx = (float)b.X; hz = (float)b.Z; } var k = s.Map is { } m ? m.Land.Lie(g.X, g.Z, out _).ToString() : ""; Console.WriteLine($"      {g.Kind} {g.Number}: {g.Able} at {g.X:F0}, {g.Z:F0} ({k}), {g.Doing}, {held} stand still, one at {hx:F0}, {hz:F0} {(s.Map is { } map && held > 0 ? map.Land.Lie(hx, hz, out _) : "")}"); } last = (s.Tick - start) / 12000; Console.WriteLine($"  {t / 60,5:F0} min in {w.Elapsed.TotalSeconds:F0} s ({t / w.Elapsed.TotalSeconds:F0} times as fast), {why} | " + string.Join(", ", Groups(s).Where(g => goal.ContainsKey(g.Number) && !there.ContainsKey(g.Number)).Take(6).Select(g => $"{g.Number} {g.Doing} {System.Numerics.Vector2.Distance(new(g.X, g.Z), goal[g.Number].To) / 1000:F1} km")));
        }
        var sec = w.Elapsed.TotalSeconds; var ticks = s.Tick - start; Console.WriteLine($"{there.Count} of {goal.Count} there; {ticks / 20 / 60} min of war in {sec:F0} s, {ticks / 20 / sec:F0} times as fast, {sec * 1000 / ticks:F2} ms a tick, {slow} steps alone; stuck {s.Tally.StuckMen} people, {s.Tally.StuckBugs} bugs; lost {s.Tally.MenLost} and {s.Tally.BugsLost}"); r.End();
    }

    /// <summary>How long each tick takes, and what the worst of them did.</summary>
    private sealed class Times(BattleSim s)
    {
        private readonly List<double> _all = [], _now = []; private readonly double[] _was = new double[5], _is = new double[5], _worst = new double[5]; private double _most; private long _at; private readonly long _bytes = GC.GetTotalAllocatedBytes();
        public void Step() { s.CopyClock(_was); var w = Stopwatch.GetTimestamp(); s.Step(); var t = Stopwatch.GetElapsedTime(w).TotalMilliseconds; _all.Add(t); _now.Add(t); if (t <= _most) return; _most = t; _at = s.Tick; s.CopyClock(_is); for (var i = 0; i < 5; i++) _worst[i] = _is[i] - _was[i]; }
        public double[] All => _all.ToArray(); public static string Say(IReadOnlyCollection<double> l) { var a = l.ToArray(); Array.Sort(a); return $"{a.Average(),6:F2} ms a tick, 99 in 100 under {a[a.Length * 99 / 100],6:F1}, worst {a[^1],6:F1}"; }
        public void Line() { var n = s.War; Console.WriteLine($"{s.Tick / 20,5} s: {Say(_now)} | {n.Soldiers} soldiers, {n.Bugs} bugs, lost {s.Tally.MenLost}/{s.Tally.BugsLost}, rounds {s.Tally.Shots}, {s.Ground()}"); _now.Clear(); }
        public void End()
        {
            if (_all.Count > 0) { Console.WriteLine($"all: {Say(_all)}; {s.Timings()}; the worst, tick {_at}: table {_worst[0]:F1}, groups {_worst[1]:F1}, bodies {_worst[2]:F1}, results {_worst[3]:F1}, view {_worst[4]:F1}"); }
            Console.WriteLine($"{s.Ground()}; {(GC.GetTotalAllocatedBytes() - _bytes) / Math.Max(1, _all.Count)} bytes a tick; kept {GC.GetTotalMemory(true) / 1048576} MB, the program has {Environment.WorkingSet / 1048576} MB; deeds lost {s.DeedsLost}, shells lost {s.ShellsLost}; stuck {s.Tally.StuckMen} people, {s.Tally.StuckBugs} bugs");
        }
    }
}
