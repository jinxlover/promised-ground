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
            Dirtside.Tool planet --age [--hours H] [--depots KM]  a long quiet war (10 hours): squads sent over the planet, depots built and taken down; memory, pages, save size and speed every hour
                                                    --parts: every 10 minutes where the time went; --keep FILE: the war saved every hour as FILE.hN; --from FILE: begin with a saved war; --depots KM: a chain of depots out to KM (new wars only)
            --march --where: where those still on the way are, every ten minutes
            All: [--seed N] [--half M] [--apart M] [--threads N] [--seconds S] [--bugs N] [--squads N]
            --again N: the same fight N times, and for each tick the quickest, so that what else the PC does counts less
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i < args.Length; i++) { if (args[i] is "--fight" or "--also" or "--march" or "--hour" or "--hash" or "--where" or "--age" or "--parts") o[args[i]] = ""; else if (i + 1 < args.Length) { o[args[i]] = args[i + 1]; i++; } } if (args.Length == 0) { Console.Error.WriteLine(usage); return 1; }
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
        if (o.ContainsKey("--age")) { Parts = o.ContainsKey("--parts"); KeepAs = o.GetValueOrDefault("--keep"); var loaded = o.TryGetValue("--from", out var from); using var s = loaded ? Dirtside.Sim.Save.WarSave.Load(from!, threads) : Make((int)Num("--squads", 38), (int)Num("--bugs", 5000), threads); Console.WriteLine($"made in {made.Elapsed.TotalSeconds:F1} s"); if (!loaded && o.TryGetValue("--depots", out var far)) Depots(s, float.Parse(far)); return Age(s, Num("--hours", 10), half, seed); }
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
    private static bool Where, Parts; private static string? KeepAs; private static int Index(BattleSim s, string name) { for (var i = 0; i < s.Puttable.Count; i++) if (s.Puttable[i].Name == name) return i; return -1; }
    private static GroupInfo[] Groups(BattleSim s) { var g = new GroupInfo[1024]; return g[..s.CopyGroups(g)]; }
    private static HashSet<int> Houses(BattleSim s) => Groups(s).Where(g => g.Kind == GroupKind.Household && g.Able > 0).Select(g => g.Number).ToHashSet();

    /// <summary>Half the squads by truck, half on foot, and eight nests the other way, on lines that keep apart.</summary>
    private static void March(BattleSim s, double seconds)
    {
        s.Building(s.War.Ours, out var ship); s.Building(s.War.Theirs, out var hive); var way = new System.Numerics.Vector2(hive.X - ship.X, hive.Z - ship.Z); var far = way.Length(); way /= far; var side = new System.Numerics.Vector2(-way.Y, way.X); s.Do(new Cheat(CheatKind.CommandBugs, 1)); var make = s.Makes.First(m => m.Made == Made.Transport).Number; for (var i = 0; i < 12; i++) s.Give(new Order(OrderKind.Make, s.War.Ours, What: make));
        var groups = Groups(s); var squads = groups.Where(g => g.Kind == GroupKind.Squad).ToArray(); var nests = groups.Where(g => g.Kind == GroupKind.Household).Take(8).ToArray(); var goal = new Dictionary<int, (System.Numerics.Vector2 To, System.Numerics.Vector2 From)>(); for (var i = 0; i < 20 * 420; i++) s.Step(); // the trucks are made
        for (var k = 0; k < squads.Length; k++) { var g = squads[k]; var to = new System.Numerics.Vector2(hive.X, hive.Z) - way * 1600 + side * (1500 + k % 10 * 30); goal[g.Number] = (to, new(g.X, g.Z)); s.Give(new Order(k % 2 == 0 ? OrderKind.Move : OrderKind.Attack, g.Number, to.X, to.Y)); }
        for (var k = 0; k < nests.Length; k++) { var g = nests[k]; var to = new System.Numerics.Vector2(ship.X, ship.Z) + way * 1600 - side * (2000 + k * 70); goal[g.Number] = (to, new(g.X, g.Z)); s.Give(new Order(OrderKind.Move, g.Number, to.X, to.Y)); }
        Console.WriteLine($"headquarters {far / 1000:F1} km apart; {squads.Length} squads (every second told to move, so by truck; {s.War.Labourers} labourers) and {nests.Length} nests set out"); var there = new Dictionary<int, double>(); var start = s.Tick; var w = Stopwatch.StartNew(); var r = new Times(s); var slow = 0L; var last = 0L; while (s.Tick - start < seconds * 20 && there.Count < goal.Count)
        {
            var n = s.Run(20, out var why); if (n == 1 && why != "") slow++; var t = (s.Tick - start) / 20.0; foreach (var g in Groups(s)) if (goal.TryGetValue(g.Number, out var q) && !there.ContainsKey(g.Number) && System.Numerics.Vector2.Distance(new(g.X, g.Z), q.To) < 60) { there[g.Number] = t; var d = System.Numerics.Vector2.Distance(q.From, q.To); Console.WriteLine($"  {t / 60,5:F1} min: {g.Kind} {g.Number} is there with {g.Able} of {g.Full}, {d / 1000:F1} km as the crow flies, {d / t:F1} m/s"); }
            if ((s.Tick - start) / 12000 == last) continue; if (Where) s.ShowAll = true; if (Where) foreach (var g in Groups(s)) if (goal.ContainsKey(g.Number) && !there.ContainsKey(g.Number) && g.Able > 0) { var held = 0; float hx = 0, hz = 0; foreach (ref readonly var b in s.Bodies) if (b.Act != Act.Dead && s.GroupOf(b.Id) == g.Number && b.Velocity.LengthSquared() < 0.04f) { held++; hx = (float)b.X; hz = (float)b.Z; } var k = s.Map is { } m ? m.Land.Lie(g.X, g.Z, out _).ToString() : ""; Console.WriteLine($"      {g.Kind} {g.Number}: {g.Able} at {g.X:F0}, {g.Z:F0} ({k}), {g.Doing}, {held} stand still, one at {hx:F0}, {hz:F0} {(s.Map is { } map && held > 0 ? map.Land.Lie(hx, hz, out _) : "")}"); } last = (s.Tick - start) / 12000; Console.WriteLine($"  {t / 60,5:F0} min in {w.Elapsed.TotalSeconds:F0} s ({t / w.Elapsed.TotalSeconds:F0} times as fast), {why} | " + string.Join(", ", Groups(s).Where(g => goal.ContainsKey(g.Number) && !there.ContainsKey(g.Number)).Take(6).Select(g => $"{g.Number} {g.Doing} {System.Numerics.Vector2.Distance(new(g.X, g.Z), goal[g.Number].To) / 1000:F1} km")));
        }
        var sec = w.Elapsed.TotalSeconds; var ticks = s.Tick - start; Console.WriteLine($"{there.Count} of {goal.Count} there; {ticks / 20 / 60} min of war in {sec:F0} s, {ticks / 20 / sec:F0} times as fast, {sec * 1000 / ticks:F2} ms a tick, {slow} steps alone; stuck {s.Tally.StuckMen} people, {s.Tally.StuckBugs} bugs; lost {s.Tally.MenLost} and {s.Tally.BugsLost}"); r.End();
    }

    /// <summary>A war growing old without a fight: every ten minutes about one squad in eight is sent somewhere on the planet, and a depot is put down by the ship and the one before taken down.
    /// Every hour: what is kept, how many pieces of changed ground there are, what a save weighs and how quick a tick is. Fails when the ground keeps growing in the second half.</summary>
    private static int Age(BattleSim s, double hours, float half, ulong seed)
    {
        var dice = new Random((int)seed); s.Building(s.War.Ours, out var ship); var depot = s.BuildingKinds.First(k => k.Name == "depot").Number; var last = -1; var into = new BuildingNow[2048]; var w = Stopwatch.StartNew(); var bytes = GC.GetTotalAllocatedBytes(); var ticks = 0; var pages = new List<int>(); double[] was = new double[5], now = new double[5]; string woke = "", ended = "";
        Console.WriteLine("hour  kept MB  all MB  ground                                   save MB  ms a tick  times as fast  bytes a tick");
        for (var hour = 1; hour <= hours; hour++)
        {
            var t0 = w.Elapsed.TotalSeconds; var b0 = GC.GetTotalAllocatedBytes(); var n0 = 0;
            for (var part = 0; part < 6; part++)
            {
                foreach (var g in Groups(s)) if (g.Kind == GroupKind.Squad && g.Able > 0 && dice.Next(8) == 0) s.Give(new Order(OrderKind.Move, g.Number, (float)(dice.NextDouble() * 2 - 1) * (half - 2000), (float)(dice.NextDouble() * 2 - 1) * (half - 2000)));
                if (last >= 0) s.Give(new Order(OrderKind.Remove, last)); var a = dice.NextDouble() * Math.Tau; s.Give(new Order(OrderKind.Build, s.War.Ours, ship.X + 150 * (float)Math.Cos(a), ship.Z + 150 * (float)Math.Sin(a), What: depot));
                var done = 0; while (done < 12000) { var n = s.Run(Math.Min(1200, 12000 - done), out _); done += n; n0 += n; }
                var at = $"{hour - 1}:{part + 1}0"; if (woke == "" && s.War.Awake) Console.WriteLine($"      by {at} the Hive has turned to war ({s.Hive().Turned switch { 1 => "we went for it", 2 => "its colonies were lost", 3 => "its time ran out", _ => "?" }}; colonies at the landing {s.Hive().Landed}): from here on its nests march at the ship"); if (woke == "" && s.War.Awake) woke = at; if (ended == "" && s.End != BattleEnd.None) { ended = at; Console.WriteLine($"      by {at} the war is {s.End.ToString().ToLowerInvariant()}: what follows measures a war that is over"); }
                if (Parts) { s.CopyClock(now); Console.WriteLine($"      {at}  {w.Elapsed.TotalSeconds - t0,6:F0} s  {s.Ground()}  ms a tick: table {(now[0] - was[0]) / done:F2}, groups {(now[1] - was[1]) / done:F2}, bodies {(now[2] - was[2]) / done:F2}, results {(now[3] - was[3]) / done:F2}, view {(now[4] - was[4]) / done:F2}; {s.War.Bugs} bugs, lost {s.Tally.MenLost}/{s.Tally.BugsLost}"); (was, now) = (now, was); } last = -1; var c = s.CopyBuildings(into); for (var k = 0; k < c; k++) if (into[k].Kind == depot && !into[k].Ruin && (last < 0 || into[k].Number > last)) last = into[k].Number;
            }
            ticks += n0; var sec = w.Elapsed.TotalSeconds - t0; var kept = GC.GetTotalMemory(true) / 1048576.0; var all = Process.GetCurrentProcess().WorkingSet64 / 1048576.0; var alloc = (GC.GetTotalAllocatedBytes() - b0) / (double)n0;
            var file = Path.Combine(Path.GetTempPath(), $"dirtside-age-{Environment.ProcessId}.save"); var held = Stopwatch.StartNew(); var save = Dirtside.Sim.Save.WarSave.Take(s, new Dirtside.Sim.Save.SaveInfo("", "", default, 0, "", "")); var still = held.Elapsed.TotalMilliseconds; save.Write(file); var size = new FileInfo(file).Length; if (KeepAs is not null) File.Copy(file, $"{KeepAs}.h{hour}", true); File.Delete(file); var ground = s.Ground(); pages.Add(int.Parse(ground.Split("earth ")[1].Split(',')[0]));
            Console.WriteLine($"{hour,4}  {kept,7:F0}  {all,6:F0}  {ground,-40} {size / 1048576.0,7:F1} ({still:F0} ms still)  {sec * 1000 / n0,9:F2}  {n0 / 20 / sec,13:F0}  {alloc,12:F0}{(ended != "" ? "  (war over)" : woke != "" ? "  (Hive awake)" : "")}");
        }
        var grew = pages.Count >= 4 && pages[^1] > pages[pages.Count / 2] * 1.1; Console.WriteLine(grew ? "GROWING: the ground still grows in the second half" : "the ground stays within its limit"); return grew ? 1 : 0;
    }

    /// <summary>Depots every 2.5 km towards the Hive, out to so many km, and four more trucks, so that trucks drive far all the time (supply: works).</summary>
    private static void Depots(BattleSim s, float km)
    {
        s.Building(s.War.Ours, out var ship); s.Building(s.War.Theirs, out var hive); var to = System.Numerics.Vector2.Normalize(new(hive.X - ship.X, hive.Z - ship.Z)); var kind = s.BuildingKinds.First(k => k.Name == "depot").Number; var truck = s.Makes.First(m => m.Made == Made.Transport).Number; for (var t = 0; t < 4; t++) s.Give(new Order(OrderKind.Make, s.War.Ours, What: truck));
        for (var d = 2.5f; d <= km + 0.01f; d += 2.5f) for (var r = 0f; r < 400; r += 15) { var x = ship.X + to.X * d * 1000 + r * MathF.Cos(r); var z = ship.Z + to.Y * d * 1000 + r * MathF.Sin(r); var o = new Order(OrderKind.Build, -1, x, z, What: kind); if (!s.CanBuild(o).Can) continue; s.Give(o); Console.WriteLine($"a depot {d:F1} km out"); break; }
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
