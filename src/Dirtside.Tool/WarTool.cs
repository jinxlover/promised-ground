using System.Diagnostics;
using System.Globalization;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tool;

/// <summary>Wars without a picture: how fast, whether two runs are the same, and what goes on in plain lines.</summary>
internal static class WarTool
{
    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; const string usage = """
            Dirtside.Tool war --bench [--seconds S]     milliseconds a tick in stretches of 20 s
            Dirtside.Tool war --hash [--seconds S]      the war's number at 1 and 4 threads
            Dirtside.Tool war --watch [--seconds S]     what stands, what is in store and what is said, every 30 s
            All: [--seed N] [--bugs N] [--squads N] [--half M] [--apart M] [--threads N] [--fight]   --fight: a squad shoots first and every household is sent at once
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i < args.Length; i++) { if (args[i] is "--bench" or "--hash" or "--watch" or "--fight") o[args[i]] = ""; else if (i + 1 < args.Length) { o[args[i]] = args[i + 1]; i++; } } if (args.Length == 0) { Console.Error.WriteLine(usage); return 1; }
        double Num(string k, double d) => o.TryGetValue(k, out var v) ? double.Parse(v) : d; var setup = new WarSetup((float)Num("--half", 1200), (float)Num("--apart", 1600), (int)Num("--squads", 10), (int)Num("--bugs", 4000)); var seed = (ulong)Num("--seed", 7); var ticks = (int)(Num("--seconds", 60) * ISimView.TicksPerSecond);
        BattleSim Make(int threads) { var s = BattleSim.NewWar(seed, setup, null, threads); if (o.ContainsKey("--fight")) Fight(s); return s; }
        if (o.ContainsKey("--hash"))
        {
            ulong first = 0; foreach (var t in (int[])[1, 4]) { using var s = Make(t); for (var i = 0; i < ticks; i++) s.Step(); var h = s.Hash(); Console.WriteLine($"{t} threads: {h:X16}, {s.Tally.BugsLost} bugs and {s.Tally.MenLost} people lost"); if (first == 0) first = h; else if (first != h) { Console.WriteLine("DIFFERENT"); return 1; } } Console.WriteLine("same war"); return 0;
        }
        var made = Stopwatch.StartNew(); using var sim = Make((int)Num("--threads", 0)); Console.WriteLine($"made in {made.Elapsed.TotalSeconds:F1} s, {sim.Capacity} places for bodies, {GC.GetTotalMemory(true) / 1048576} MB, {sim.Threads} threads"); var times = new List<double>(); var all = 0.0; var bytes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 1; i <= ticks; i++)
        {
            var w = Stopwatch.GetTimestamp(); sim.Step(); times.Add(Stopwatch.GetElapsedTime(w).TotalMilliseconds); all += times[^1]; var every = o.ContainsKey("--watch") ? 600 : 400; if (i % every != 0 && i != ticks) continue;
            times.Sort(); var n = sim.War; Console.WriteLine($"{i / 20,5} s: {times.Average(),6:F2} ms a tick, 99 in 100 under {times[times.Count * 99 / 100],6:F1}, worst {times[^1],6:F1} | {n.Soldiers} soldiers, {n.Bugs} bugs, lost {sim.Tally.MenLost}/{sim.Tally.BugsLost}, rounds {sim.Tally.Shots}, ship {n.OursHealth:P0}, Hive {n.TheirsHealth:P0}{(n.Awake ? ", awake" : "")}, end {sim.End}"); times.Clear();
            if (!o.ContainsKey("--watch")) continue; var stocks = new StockNow[16]; foreach (var side in (Side[])[Side.Humans, Side.Bugs]) { var k = sim.CopyStocks(side, stocks); Console.WriteLine($"        {side}: {string.Join(", ", stocks[..k].Where(s => s.Has > 0 || s.In > 0).Select(s => $"{sim.NameOf(s.Good)} {s.Has} (+{s.In:F0} -{s.Out:F0})"))}"); }
            var buildings = new BuildingNow[512]; var b = sim.CopyBuildings(buildings); foreach (var x in buildings[..b]) if (x.Why != "") Console.WriteLine($"        {sim.BuildingKinds[x.Kind].Shown} at {x.X:F0}, {x.Z:F0}: {x.Why}");
        }
        var news = new News[8]; var m = sim.CopyNews(news); foreach (var x in news[..m].Reverse()) Console.WriteLine($"  {x.Tick / 20,5} s {x.Words}"); Console.WriteLine($"{all / ticks:F2} ms a tick on average; {sim.Timings()}; {(GC.GetAllocatedBytesForCurrentThread() - bytes) / Math.Max(1, ticks)} bytes a tick on the stepping thread; deeds lost {sim.DeedsLost}, shells lost {sim.ShellsLost}; stuck {sim.Tally.StuckMen} people, {sim.Tally.StuckBugs} bugs"); return 0;
    }

    /// <summary>The heaviest case: every household marches on the ship, all soldiers stand half way.</summary>
    internal static void Fight(BattleSim s)
    {
        var groups = new GroupInfo[512]; var n = s.CopyGroups(groups); var now = s.War; s.Building(now.Ours, out var ship); s.Building(now.Theirs, out var hive); s.Do(new Cheat(CheatKind.CommandBugs, 1)); var k = 0; foreach (var g in groups[..n]) if (g.Kind == GroupKind.Squad) { s.Give(new Order(OrderKind.Move, g.Number, ship.X - 260 - k % 3 * 60, ship.Z + (k - 5) * 22)); k++; }
        foreach (var g in groups[..n]) if (g.Kind == GroupKind.Household) s.Give(new Order(OrderKind.Attack, g.Number, ship.X, ship.Z));
    }
}
