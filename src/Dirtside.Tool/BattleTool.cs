using System.Diagnostics;
using System.Globalization;
using System.Text;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tool;

/// <summary>What a watcher would call stupid or broken: people who walk or run for 20 s without getting anywhere, and bodies that jump.</summary>
internal sealed class Watch(BattleSim sim)
{
    private sealed class One { public double X0, Z0, X1, Z1; public int Going, N; public double X, Z; public long At; public bool Lost, Seen; } private readonly Dictionary<int, One> _of = [];
    public int Nowhere, NowhereBugs, Jumps; public double Longest; public readonly List<string> First = [], FirstBugs = [];
    public void Tick()
    {
        foreach (ref readonly var b in sim.Bodies)
        {
            if (!_of.TryGetValue(b.Id, out var o)) _of[b.Id] = o = new One { X0 = 1e9, Z0 = 1e9, X1 = -1e9, Z1 = -1e9 }; if (b.Act == Act.Dead) { o.Seen = false; continue; }
            if (o.Seen && o.At == sim.Tick - 1) { var d = Math.Sqrt((b.X - o.X) * (b.X - o.X) + (b.Z - o.Z) * (b.Z - o.Z)); if (d > 1.5) { Jumps++; if (d > Longest) { Longest = d; if (First.Count < 12) First.Add($"jump {d:F1} m at {sim.Tick / 20.0:F1} s: {sim.Describe(b.Id)}"); } } } o.X = b.X; o.Z = b.Z; o.At = sim.Tick; o.Seen = true;
            if (sim.Tick % 20 != 0) continue; o.N++; if (b.Act is Act.Walk or Act.Run or Act.Carry or Act.Emerge) o.Going++; /* the wounded crawl slowly and mean to */ o.X0 = Math.Min(o.X0, b.X); o.X1 = Math.Max(o.X1, b.X); o.Z0 = Math.Min(o.Z0, b.Z); o.Z1 = Math.Max(o.Z1, b.Z); if (o.N < 20) continue;
            var lost = o.Going >= 18 && o.X1 - o.X0 + o.Z1 - o.Z0 < 14; if (lost && !o.Lost) { if (b.Side == Side.Bugs) { NowhereBugs++; if (NowhereBugs % 12 == 1 && FirstBugs.Count < 14) FirstBugs.Add($"nowhere at {sim.Tick / 20.0:F0} s: {sim.Describe(b.Id)}"); } else { Nowhere++; if (First.Count < 12) First.Add($"nowhere at {sim.Tick / 20.0:F0} s: {sim.Describe(b.Id)}"); } } o.Lost = lost; o.N = o.Going = 0; o.X0 = o.Z0 = 1e9; o.X1 = o.Z1 = -1e9;
        }
    }
    public override string ToString() => $"getting nowhere for 20 s: {Nowhere} men, {NowhereBugs} bugs; jumps over 1.5 m: {Jumps}, longest {Longest:F1} m";
}

/// <summary>Battles without a picture: maps, loss curves, timing, the same-battle check.</summary>
internal static class BattleTool
{
    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        const string usage = """
            Dirtside.Tool battle --battle-map <folder> [--seconds S] [--every S] [--focus X,Z,WIDTH] [--log <file.jsonl>] [--who ID,ID]   pictures from above, and a line every so often
            Dirtside.Tool battle --curves N [--seconds S]                                                                  losses over time for seeds 1..N
            Dirtside.Tool battle --bench [--seconds S]                                                                     milliseconds a tick and bytes a tick
            Dirtside.Tool battle --hash [--seconds S]                                                                      the battle's number at 1, 3 and all threads
            Dirtside.Tool battle --smooth [--seconds S]                                                                    how calmly bodies move
            Dirtside.Tool battle --moments WIDTH [--seconds S]                                                             where and when most happens at once
            All: [--seed N] [--bugs N] [--men N] [--threads N] [--flat|--country] [--gathered] [--data <folder>]   --every also sets how often a line is printed
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i < args.Length; i++) { if (args[i] is "--gathered" or "--bench" or "--hash" or "--smooth" or "--held" or "--flat" or "--country") o[args[i]] = ""; else if (i + 1 < args.Length) { o[args[i]] = args[i + 1]; i++; } else { Console.Error.WriteLine(usage); return 1; } }
        if (args.Length == 0) { Console.Error.WriteLine(usage); return 1; }
        double Num(string k, double d) => o.TryGetValue(k, out var v) ? double.Parse(v) : d; var seconds = Num("--seconds", 300); var every = Num("--every", 30); var ticksAll = (int)(seconds * ISimView.TicksPerSecond);
        BattleSim Make(ulong seed, int threads) => new(new BattleSetup(seed, (int)Num("--bugs", 3000), (int)Num("--men", 300), o.ContainsKey("--flat") ? Flat() : o.ContainsKey("--country") ? BattleField.Country(new Earth(new Land(seed)), seed, (int)Num("--men", 300)) : BattleField.Barrows(seed), threads) { Gathered = o.ContainsKey("--gathered"), Data = o.TryGetValue("--data", out var d) ? BattleData.Load(d) : null });
        // Something like the look-test ground: nearly level, one winding trench, no second line.
        static BattleField Flat() => new() { Surface = (x, z) => 0.3f * MathF.Sin(x / 19) * MathF.Cos(z / 23), Trenches = [Enumerable.Range(0, 60).Select(i => new System.Numerics.Vector2(8 + 10 * MathF.Sin(i / 4f) + i * 0.6f, -295 + i * 10)).ToArray()], SectorHalf = 90 };
        var seed = (ulong)Num("--seed", 1); var threads = (int)Num("--threads", 0);

        if (o.ContainsKey("--hash"))
        {
            // Compared every five seconds, so the moment where two runs part is known.
            var first = new List<ulong>(); var same = true; foreach (var t in (int[])[1, 3, 0]) { using var s = Make(seed, t); var w = Stopwatch.StartNew(); var k = 0; var parted = -1; for (var i = 1; i <= ticksAll; i++) { s.Step(); if (i % 100 != 0 && i != ticksAll) continue; var h = s.Hash(); if (t == 1) first.Add(h); else if (parted < 0 && first[k] != h) parted = i; k++; } same &= parted < 0; Console.WriteLine($"{s.Threads} threads: {s.Hash():X16} in {w.Elapsed.TotalSeconds:F1} s{(parted < 0 ? "" : $", PARTED by tick {parted}")}"); }
            Console.WriteLine(same ? "same battle" : "DIFFERENT"); return same ? 0 : 1;
        }
        if (o.TryGetValue("--curves", out var n))
        {
            var seeds = int.Parse(n); var marks = (int)(seconds / 60) + 1; var lines = new string[seeds]; Console.WriteLine("seed | men standing/down, bugs, at each minute | lost men, bugs; carried home; result");
            Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = 5 }, k =>
            {
                using var s = Make((ulong)k + 1, 2); var eye = new Watch(s); var b = new StringBuilder($"{k + 1,4} |"); for (var i = 0; i < ticksAll; i++) { if (i % 1200 == 0 && i > 0) b.Append($" {s.Tally.Men}/{s.Tally.Down},{s.Tally.Bugs}"); s.Step(); eye.Tick(); }
                var t = s.Tally; b.Append($" | -{t.MenLost} -{t.BugsLost}; home {t.CarriedHome} (ours {t.PeopleCarried}); went down {t.WentDown}: bandaged {t.Bandaged}, finished off {t.DownKilled}, bled {t.Bled}; rounds {t.Shots}, shells {t.ShellsLeft} left, by rounds/blast/blade {t.ByRounds}/{t.ByBlast}/{t.ByBlade}, own fire {t.FriendlyHits}, attacks {t.Choices[(int)Choice.Attack] + t.Choices[(int)Choice.Flank]}, pulled back {t.Choices[(int)Choice.PullBack]}, held up {t.StuckMen}/{t.StuckBugs}; {eye}"); lines[k] = b.ToString();
            });
            foreach (var l in lines) Console.WriteLine(l); return 0;
        }
        if (o.TryGetValue("--moments", out var wide))
        {
            // Where and when the most happens at once, for pictures and films: shells just burst, bugs close to people, in a circle this wide.
            using var s = Make(seed, threads); var r = float.Parse(wide) / 2; var bursts = new List<(double T, double X, double Z, float Kg)>(); var found = new List<(double Score, double T, double X, double Z, string Why)>();
            for (var i = 1; i <= ticksAll; i++)
            {
                s.Step(); var t = i / 20.0; foreach (ref readonly var h in s.Happenings) if (h.Kind == HappeningKind.Blast) bursts.Add((t, h.X, h.Z, h.Size)); bursts.RemoveAll(b => b.T < t - 2.5); if (i % 10 != 0) continue;
                for (var z = -90; z <= 90; z += 10) for (var x = -60; x <= 10; x += 10)
                {
                    double fire = 0; int bugs = 0, men = 0, big = 0; foreach (var b in bursts) if (t - b.T > 0.1 && (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z) < r * r * 0.7) { fire += Math.Sqrt(Math.Min(b.Kg, 10)); if (b.Kg > 3) big++; }
                    foreach (ref readonly var b in s.Bodies) if (b.Act != Act.Dead && (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z) < r * r) { if (b.Side == Side.Bugs) bugs++; else men++; }
                    found.Add((fire * 6 + Math.Min(bugs, 250) * 0.12 + Math.Min(men, 40) * 0.5, t, x, z, $"{big} heavy, fire {fire:F0}, {bugs} bugs, {men} people"));
                }
            }
            var said = new List<(double T, double X, double Z)>(); foreach (var m in found.OrderByDescending(m => m.Score)) { if (said.Any(q => Math.Abs(q.T - m.T) < 4 && Math.Abs(q.X - m.X) + Math.Abs(q.Z - m.Z) < r * 2)) continue; said.Add((m.T, m.X, m.Z)); Console.WriteLine($"--from {m.T:F1} --focus {m.X:F0},{m.Z:F0},{wide}   score {m.Score:F0}: {m.Why}"); if (said.Count == 12) break; }
            return 0;
        }
        if (o.ContainsKey("--smooth"))
        {
            // How calmly bodies move: turns and about-faces from one tick to the next, by what they are doing.
            using var s = Make(seed, threads); var was = new Dictionary<int, BodyView>(); var seen = new Dictionary<(string, Act), (long N, long Turns, long Flips, long Acts)>();
            for (var i = 0; i < ticksAll; i++) { s.Step(); foreach (ref readonly var b in s.Bodies) { if (b.Act != Act.Dead && was.TryGetValue(b.Id, out var p)) { var key = (s.Kinds[b.Kind].Name, b.Act); var v = seen.GetValueOrDefault(key); v.N++; if (Math.Abs(MathF.IEEERemainder(b.Yaw - p.Yaw, MathF.Tau)) > 0.28f) v.Turns++; if (System.Numerics.Vector2.Dot(b.Velocity, p.Velocity) < -0.02f) v.Flips++; if (b.Act != p.Act) v.Acts++; seen[key] = v; } was[b.Id] = b; } }
            foreach (var (k, v) in seen.OrderBy(k => k.Key.Item1).ThenByDescending(k => k.Value.N)) if (v.N > 2000) Console.WriteLine($"{k.Item1,-15} {k.Item2,-10} {v.N / 20,8} s: sharp turns {v.Turns * 20.0 / v.N:F3}, about-faces {v.Flips * 20.0 / v.N:F3}, new acts {v.Acts * 20.0 / v.N:F3} a second"); return 0;
        }
        using var sim = Make(seed, threads); Console.WriteLine($"seed {seed}: {sim.Bodies.Length} bodies, {sim.Threads} threads");
        if (o.ContainsKey("--bench"))
        {
            for (var i = 0; i < 400; i++) sim.Step(); GC.Collect(); var ms = new double[ticksAll]; var before = GC.GetTotalAllocatedBytes(true); var w = new Stopwatch(); for (var i = 0; i < ticksAll; i++) { w.Restart(); sim.Step(); ms[i] = w.Elapsed.TotalMilliseconds; } var bytes = GC.GetTotalAllocatedBytes(true) - before;
            var sorted = ms.Order().ToArray(); Console.WriteLine($"{sim.Tally.Men + sim.Tally.Down} men, {sim.Tally.Bugs} bugs left: {ms.Average():F2} ms a tick, half under {sorted[sorted.Length / 2]:F2}, 99 in 100 under {sorted[sorted.Length * 99 / 100]:F2}, worst {sorted[^1]:F2}; {bytes} bytes allocated in {ticksAll} ticks"); Console.WriteLine(sim.Timings()); return 0;
        }
        var folder = o.GetValueOrDefault("--battle-map"); if (folder is not null) Directory.CreateDirectory(folder); var focus = o.TryGetValue("--focus", out var fv) ? fv.Split(',').Select(float.Parse).ToArray() : [-70f, 0f, 400f];
        using var log = o.TryGetValue("--log", out var lp) ? new StreamWriter(lp) : null; var choices = new Decision[4096]; var map = new BattleMap(sim, focus[0], focus[1], focus[2]); var watch = Stopwatch.StartNew(); var eye = new Watch(sim); var fell = new int[8, 9]; var kindOf = new Dictionary<int, int>();
        for (var i = 1; i <= ticksAll; i++)
        {
            var held = sim.Tally.StuckBugs; sim.Step(); eye.Tick(); if (o.ContainsKey("--held") && sim.Tally.StuckBugs > held && sim.Tally.StuckBugs % 40 == 0) Console.WriteLine(sim.Describe(sim.Tally.LastStuck)); map.Tick(); if (i == 1) foreach (ref readonly var b in sim.Bodies) kindOf[b.Id] = b.Kind; foreach (var h in sim.Happenings) if (h.Kind == HappeningKind.Death) fell[kindOf[h.Body], Math.Clamp((int)((10 - h.X) / 20), 0, 8)]++; if (log is not null) { var c = sim.CopyDecisions(choices); for (var k = 0; k < c; k++) { var d = choices[k]; log.WriteLine($"{{\"t\":{d.Tick / 20.0:F2},\"who\":\"{(d.Group ? d.Side == Side.Bugs ? "household " : "squad " : "")}{d.Who}\",\"side\":\"{d.Side}\",\"what\":\"{d.What}\",\"why\":\"{d.Why}\",\"x\":{d.X:F1},\"z\":{d.Z:F1},\"other\":{d.Other}}}"); } }
            if (i % (int)(every * 20) != 0) continue; var t = sim.Tally; Console.WriteLine($"{i / 20,4} s: men {t.Men}+{t.Down} down, dead {t.MenLost}; bugs {t.Bugs}, dead {t.BugsLost}, home {t.CarriedHome}; rounds {t.Shots}, hit {t.RoundsHit}, bounced {t.Bounced}; shells left {t.ShellsLeft}; by round/blast/blade {t.ByRounds}/{t.ByBlast}/{t.ByBlade}; {map.Plans()}");
            if (folder is not null) map.Save(Path.Combine(folder, $"s{seed}_{i / 20:D4}.png"));
        }
        if (o.TryGetValue("--who", out var who)) foreach (var w in who.Split(',')) Console.WriteLine(sim.Describe(int.Parse(w)));
        Console.WriteLine(eye); foreach (var l in eye.First.Concat(eye.FirstBugs)) Console.WriteLine("  " + l);
        for (var k = 0; k < 8; k++) Console.WriteLine($"{sim.Kinds[k].Name,-15} fell at the line, then every 20 m out: {string.Join(" ", Enumerable.Range(0, 9).Select(q => $"{fell[k, q],5}"))}");
        Console.WriteLine($"{seconds} s of battle in {watch.Elapsed.TotalSeconds:F1} s; held up over 5 s: {sim.Tally.StuckMen} men, {sim.Tally.StuckBugs} bugs ({string.Join(" ", sim.Tally.StuckBy)}); choices: {string.Join(", ", Enum.GetValues<Choice>().Where(c => sim.Tally.Choices[(int)c] > 0).Select(c => $"{c} {sim.Tally.Choices[(int)c]}"))}"); return 0;
    }
}
