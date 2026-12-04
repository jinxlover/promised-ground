using System.Diagnostics;
using System.Globalization;
using Dirtside.Sim;
using Dirtside.Sim.Factory;

namespace Dirtside.Tool;

/// <summary>factory run: days of both computer players, with pictures, books and timing. factory speed: how fast a great factory ticks. factory why: the reason for every building.</summary>
public static class FactoryTool
{
    private const string Usage = "factory run [--seed N] [--days N] [--out folder] [--at 1,3,10] [--only humans|bugs] [--why] | factory speed [--machines N]";

    public static int Run(string[] a)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; string? V(string k) { var i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        if (a.Length == 0) { Console.Error.WriteLine(Usage); return 2; }
        if (a[0] == "speed") return Speed(int.Parse(V("--machines") ?? "10000"));
        if (a[0] != "run") { Console.Error.WriteLine(Usage); return 2; }
        return Days(ulong.Parse(V("--seed") ?? "1"), double.Parse(V("--days") ?? "10"), V("--out") ?? "E:/Dirtside-data/out/factory", (V("--at") ?? "0.7,2.7,9.7").Split(',').Select(double.Parse).ToArray(), V("--only"), a.Contains("--why"));
    }

    private static int Days(ulong seed, double days, string folder, double[] at, string? only, bool why)
    {
        var sim = new FactorySim(seed, null, only != "bugs", only != "humans"); var day = (long)(People.DaySeconds * World.Second); var end = (long)(days * day); var watch = Stopwatch.StartNew(); double worst = 0; var wrong = 0; long hash = 17; var slow = new int[4]; var one = new Stopwatch();
        var stem = Path.Combine(folder, $"seed{seed}"); var gc = 0L; var lastDay = watch.Elapsed;
        for (long t = 1; t <= end; t++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread(); one.Restart(); Step(sim); var ms = one.Elapsed.TotalMilliseconds; worst = Math.Max(worst, ms); if (ms > 1) slow[0]++; if (ms > 3) slow[1]++; if (ms > 10) slow[2]++; gc += GC.GetAllocatedBytesForCurrentThread() - before;
            if (t % 2000 == 0 && sim.Rules.Audit() is { } bad) { if (wrong++ < 5) Console.WriteLine($"  WRONG at tick {t}: {bad}"); }
            if (t % (day / 2) == 0) foreach (ref readonly var b in sim.Bodies) hash = hash * 31 + BitConverter.DoubleToInt64Bits(b.X) + b.Id + (int)b.Act;
            if (t % day == day / 4 && sim.Rules.People is { } pp) Console.WriteLine($"    hands at {pp.Hour:F0} s: " + string.Join(", ", pp.All.Where(q => !q.Dead).GroupBy(q => q.Job).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()} ({string.Join(" ", g.GroupBy(q => q.Doing).Select(e => $"{e.Key} {e.Count()}"))})")));
            if (t == end - 2 * day && sim.Rules.Works is { } early) _before = early.Machines.ToArray();
            foreach (var d in at) if (t == Math.Min(end, (long)(d * day)) ) Pictures(sim, stem + FormattableString.Invariant($"_day{d:0.##}"), only);
            if (t % day == 0) { Report(sim, (int)(t / day), (watch.Elapsed - lastDay).TotalMilliseconds / day); lastDay = watch.Elapsed; }
        }
        Console.WriteLine($"seed {seed}: {days} days in {watch.Elapsed.TotalSeconds:F0} s = {watch.Elapsed.TotalMilliseconds / end:F3} ms a tick, worst {worst:F1} ms (over 1/3/10 ms: {slow[0]}/{slow[1]}/{slow[2]} ticks), {gc / (double)end:F0} bytes a tick, books wrong {wrong} times, hash {hash:x}"); string[] part = ["steward", "works", "people", "elders", "household"]; Console.WriteLine("  average and worst ms, ticks over 5 ms: " + string.Join(", ", part.Select((n, i) => $"{n} {_sum[i] / end:F4}/{Worst[i]:F1}/{_slow[i]}")));
        if (sim.Rules.Steward is { } s) { File.WriteAllLines(stem + "_steward.txt", s.Log.Concat(sim.Rules.People!.Chronicle).Concat(s.Plans.Log)); Books(sim, stem); }
        if (sim.Rules.Household is { } jam) foreach (var g in jam.Bugs.ToArray().Where(b => !b.Dead).GroupBy(b => (b.Task, b.Leg)).OrderByDescending(g => g.Count()).Take(12)) { var b = g.First(); var v = sim.World.Bodies.Of(b.Body); var c = jam.Chambers[b.Chamber]; var q = jam.Chambers[b.Goal]; Console.WriteLine($"  {g.Count(),4} bugs {g.Key.Task} {g.Key.Leg}: one at {v.X:F1},{v.Z:F1} by the {c.Kind.Name} {c.X:F0},{c.Z:F0} r{c.R} going to {b.Tx:F1},{b.Tz:F1} at the {q.Kind.Name} {q.X:F0},{q.Z:F0}, hunger {b.Hunger:F1}"); }
        if (why && sim.Rules.Works is { } w) File.WriteAllLines(stem + "_why.txt", Enumerable.Range(0, w.Count).Where(i => !w.Things[i].Gone && w.Of(i).Does is not (Does.Belt or Does.Pipe)).Select(w.Explain));
        if (sim.Rules.Household is { } hh) File.WriteAllLines(stem + "_household.txt", hh.Log.Concat(hh.Chambers.Select(c => $"{c.Kind.Name} at {c.X:F0},{c.Z:F0}: {c.Kind.Why}; {c.Why}; made {c.Made}, holds {c.Total}/{c.Kind.Holds}, standing {c.Standing}/{c.Post.Length}, used {100 * c.Use:F0}% and choked {100 * c.Choked:F0}% of the last day, {Trails(sim, c)} pieces of trail within 10 m of its wall")));
        static int Trails(FactorySim sim, Chamber c) { var kind = sim.Catalog.Kind("bug_trail"); var n = 0; foreach (ref readonly var p in sim.Places) if (p.Kind == kind && Math.Sqrt((p.X - c.X) * (p.X - c.X) + (p.Z - c.Z) * (p.Z - c.Z)) < c.R + 10) n++; return n; }
        return wrong == 0 ? 0 : 1;
    }

    private static Machine[] _before = []; public static readonly double[] Worst = new double[6]; private static readonly double[] _sum = new double[6]; private static readonly int[] _slow = new int[6];
    /// <summary>The same step as the simulation's own, with a clock between the parts.</summary>
    private static void Step(FactorySim sim)
    {
        var r = sim.Rules; sim.World.Begin(); var t = Stopwatch.GetTimestamp(); r.Steward?.Think(); Lap(0); r.Works?.Step(); Lap(1); r.People?.Step(); Lap(2); r.Elders?.Think(); Lap(3); r.Household?.Step(); Lap(4);
        void Lap(int k) { var ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds; _sum[k] += ms; Worst[k] = Math.Max(Worst[k], ms); if (ms > 5) _slow[k]++; t = Stopwatch.GetTimestamp(); }
    }
    private static void Pictures(FactorySim sim, string stem, string? only)
    {
        if (only != "bugs") { TownPicture.Save(sim, stem + "_town.png", (Site.RoadX + 60) * 1.5 - 384, (Site.RoadZ + 14) * 1.5 - 384, 440, 2400, 1500); }
        if (only != "humans") TownPicture.Save(sim, stem + "_household.png", Site.HeartX * 1.5 - 384, Site.HeartZ * 1.5 - 384, 330, 1800, 1500);
    }

    private static void Report(FactorySim sim, int day, double ms)
    {
        if (sim.Rules.Works is { } w)
        {
            int work = 0, starved = 0, full = 0, dark = 0; foreach (ref var m in w.Machines) switch (m.State) { case Doing.Working: work++; break; case Doing.Starved: starved++; break; case Doing.Full: full++; break; default: dark++; break; }
            var p = sim.Rules.People!; var s = sim.Rules.Steward!; var mood = p.All.Where(q => !q.Dead).Average(q => q.Mood); var items = w.Cat; long L(long[] a, string n) => a[items.Item(n)];
            Console.WriteLine($"day {day}: {p.Living} people (mood {mood:F0}, {p.All.Count(q => q.Rifle && !q.Dead)} armed), {w.LiveCount} things live, backlog {s.Backlog}; machines {w.Machines.Length} (working {work}, starved {starved}, full {full}, dark {dark}), {w.Extractors.Length} extractors; power {w.PowerAsked:F0}/{w.PowerSupply:F0} kW; " +
                $"made iron {L(w.Ledger.Made, "Iron")}, cogs {L(w.Ledger.Made, "Cog")}, belts {L(w.Ledger.Made, "Belt")}, bread {L(w.Ledger.Made, "Bread")}, brick {L(w.Ledger.Made, "Brick")}, studies {L(w.Ledger.Made, "Field study")}, rifles {L(w.Ledger.Made, "Service rifle")}, rounds {L(w.Ledger.Made, "Service rounds")}, steel {L(w.Ledger.Made, "Steel")}, MGs {L(w.Ledger.Made, "Machine gun")}; studied {s.Studied.Count}, now {s.Studying}; {ms:F3} ms a tick" + Environment.NewLine + "    waiting for: " + s.Waiting());
        }
        if (sim.Rules.Line() is { } l) Console.WriteLine($"day {day}: {l}");
    }

    private static void Books(FactorySim sim, string stem)
    {
        var w = sim.Rules.Works!; var l = w.Ledger; var lines = new List<string> { "item,brought,dug,made,used,eaten or issued,burned,built in,lost,still there" };
        for (var i = 1; i < w.Cat.Items.Count; i++) if (l.Brought[i] + l.Dug[i] + l.Made[i] > 0) lines.Add($"{w.Cat.Items[i]},{l.Brought[i]},{l.Dug[i]},{l.Made[i]},{l.Used[i]},{l.Eaten[i]},{l.Burned[i]},{l.BuiltIn[i]},{l.Lost[i]},{l.Should(i)}");
        File.WriteAllLines(stem + "_books.csv", lines); var by = new SortedDictionary<string, (int N, double Work, double Starved, double Full, double Dark)>();
        for (var i = 0; i < w.Machines.Length; i++) { var m = w.Machines[i]; if (i < _before.Length) { m.Worked -= _before[i].Worked; m.Starved -= _before[i].Starved; m.Full -= _before[i].Full; m.Dark -= _before[i].Dark; } var t = Math.Max(1.0, m.Worked + m.Starved + m.Full + m.Dark); var k = w.Cat.Recipes[m.Recipe].Name; var o = by.GetValueOrDefault(k); by[k] = (o.N + 1, o.Work + m.Worked / t, o.Starved + m.Starved / t, o.Full + m.Full / t, o.Dark + m.Dark / t); }
        File.WriteAllLines(stem + "_machines.txt", by.Select(b => $"{b.Key,-18} x{b.Value.N,-2} worked {100 * b.Value.Work / b.Value.N,4:F0}%  starved {100 * b.Value.Starved / b.Value.N,4:F0}%  full {100 * b.Value.Full / b.Value.N,4:F0}%  dark {100 * b.Value.Dark / b.Value.N,4:F0}%"));
    }

    /// <summary>Rows of furnaces fed by belts of ore and coal, all built at once, then timed. Every machine, arm and item is real.</summary>
    private static int Speed(int machines)
    {
        var cat = new Catalog(); var n = (int)(Math.Sqrt(machines / 2.0 * 3 * 16) + 40); var world = new World(1, n * 0.75); var map = new Map(n); var w = new Works(world, cat, map); int ore = cat.Item("Iron ore"), coal = cat.Item("Coal"), iron = cat.Recipe("Iron~").Index; var put = 0; var riders = 0;
        var furnace = cat.Building("furnace"); var belt = cat.Building("belt"); var arm = cat.Building("arm"); var chest = cat.Building("chest"); void P(Building b, int x, int z, int d, int param) { w.Finish(w.Plan(b, x, z, d, param, 0, "speed test")); put++; }
        var heap = cat.Building("heap"); w.FreePower = true;
        for (var z = 4; z + 18 < n && w.Machines.Length < machines; z += 16)
        {
            for (var x = 4; x < n - 8; x++) { P(belt, x, z, 0, -1); P(belt, x, z + 12, 2, -1); P(belt, x, z + 6, 0, -1); }   // ore and coal go round above and below, iron runs out between
            for (var q = z; q < z + 12; q++) { if (q == z + 6) { continue; } P(belt, n - 4, q, 1, -1); }
            for (var x = n - 8; x < n - 4; x++) { P(belt, x, z, 0, -1); if (x != n - 4) P(belt, x, z + 12, 2, -1); }
            P(belt, n - 4, z + 6, 1, -1); P(belt, n - 4, z + 12, 2, -1); P(heap, n - 8, z + 6, 0, -1); for (var q = z + 12; q > z; q--) P(belt, 3, q, 3, -1); P(belt, 3, z, 0, -1);
            for (var x = 5; x + 3 < n - 9 && w.Machines.Length < machines; x += 3) { P(furnace, x, z + 2, 0, iron); P(arm, x + 1, z + 1, 1, -1); P(arm, x + 1, z + 5, 1, -1); }
            for (var x = 5; x + 3 < n - 9 && w.Machines.Length < machines; x += 3) { P(furnace, x, z + 8, 0, iron); P(arm, x + 1, z + 11, 3, -1); P(arm, x + 1, z + 7, 3, -1); }
        }
        var g = new Stopwatch(); world.Begin(); w.Step();
        for (var r = 0; r < 4000 && (r % 10 != 0 || w.BeltItems < 206000); r++) { var any = 0; for (var t = 0; t < w.BeltTiles; t++) if (w.Load(t, r & 1, r % 8 < 6 ? ore : coal)) { riders++; any++; } if (any == 0 && r > 100) break; world.Begin(); w.Step(); }
        foreach (ref var m in w.Machines) { m.In[0] = 8; m.Fuel = 3; m.FuelItem = coal; w.Ledger.Brought[ore] += 8; w.Ledger.Brought[coal] += 3; }
        for (var i = 0; i < 200; i++) { world.Begin(); w.Step(); }
        g.Restart(); var worst = 0.0; var before = GC.GetAllocatedBytesForCurrentThread(); const int ticks = 2000; for (var i = 0; i < ticks; i++) { var t = Stopwatch.GetTimestamp(); world.Begin(); w.Step(); worst = Math.Max(worst, Stopwatch.GetElapsedTime(t).TotalMilliseconds); }
        var working = 0; foreach (ref var m in w.Machines) if (m.State == Doing.Working) working++; var alloc = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"{w.Machines.Length} machines ({working} working), {w.Arms.Length} arms, {w.BeltTiles} belt tiles in {w.Runs} runs, {w.BeltItems} items riding: {g.Elapsed.TotalMilliseconds / ticks:F3} ms a tick, worst {worst:F2} ms, {alloc} bytes allocated in {ticks} ticks"); return 0;
    }
}
