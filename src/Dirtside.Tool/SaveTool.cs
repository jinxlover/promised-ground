using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Tool;

/// <summary>Saving without a window: what can't be saved, how long it takes, whether the war goes on the same.</summary>
internal static class SaveTool
{
    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; const string usage = """
            Dirtside.Tool save --faults                 what in the rules can't be saved and isn't marked
            Dirtside.Tool save --bench [--file F] [--seconds S] [--on TICKS]
                a war in full fight: after S seconds it is saved three times while it goes on, loaded, and both go on for TICKS; says how long each part took and whether they are the same
            Dirtside.Tool save --look FILE              what a save says about itself, and whether this game can open it
            Dirtside.Tool save --go FILE [--on TICKS] [--threads N]    opens a save, goes on and says the war's number
            Also: [--seed N] [--bugs N] [--squads N] [--half M] [--apart M] [--threads N] [--peace] [--worn PAGES] [--fights]   --fights: three fights far apart on a planet (with --half 16000 --apart 18000 --squads 0 --bugs 5000); --worn: the ground is shelled first until this many pieces of 16 m are changed, as after a long war
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i < args.Length; i++) { if (args[i] is "--faults" or "--bench" or "--peace" or "--fights") o[args[i]] = ""; else if (i + 1 < args.Length) { o[args[i]] = args[i + 1]; i++; } } if (o.Count == 0) { Console.Error.WriteLine(usage); return 1; }
        double Num(string k, double d) => o.TryGetValue(k, out var v) ? double.Parse(v) : d;
        if (o.ContainsKey("--faults")) { var f = SavedState.Faults(typeof(BattleSim)).Concat(SavedState.Strays(typeof(BattleSim).Assembly)).ToList(); foreach (var x in f) Console.WriteLine(x); Console.WriteLine($"{f.Count} faults in {SavedState.Kinds(typeof(BattleSim))} kinds of things"); return f.Count == 0 ? 0 : 1; }
        if (o.TryGetValue("--look", out var look)) try { var i = WarSave.Look(look); Console.WriteLine($"{i.Info}"); Console.WriteLine($"planet {i.Seed}, {i.War}"); Console.WriteLine($"changed: {string.Join(", ", i.Changed)}"); WarSave.Check(look); Console.WriteLine("this game can open it"); return 0; } catch (SaveTrouble e) { Console.WriteLine($"{e.Message}\n{e.Detail}"); return 1; }
        if (o.TryGetValue("--go", out var go)) { using var g = WarSave.Load(go, (int)Num("--threads", 0)); for (var i = 0; i < Num("--on", 400); i++) g.Step(); Console.WriteLine($"{g.Threads} threads, tick {g.Tick}: {g.Hash():X16}"); return 0; }
        var file = o.TryGetValue("--file", out var named) ? named : Path.Combine(Path.GetTempPath(), "dirtside bench.war"); var threads = (int)Num("--threads", 0); using var s = BattleSim.NewWar((ulong)Num("--seed", 7), new WarSetup((float)Num("--half", 1200), (float)Num("--apart", 1600), (int)Num("--squads", 40), (int)Num("--bugs", 10000)), null, threads); if (o.ContainsKey("--fights")) PlanetTool.Fights(s, true); else if (!o.ContainsKey("--peace")) WarTool.Fight(s);
        var dice = new Dice(5); while (s.Earth.PageCount < Num("--worn", 0)) { var r = (float)s.HalfSize - 20; s.Earth.Crater(dice.Range(-r, r), dice.Range(-r, r), dice.Range(1, 4)); } WarSave.Prepare(s); var last = 0.0; var most = 0.0; for (var i = 0; i < Num("--seconds", 120) * 20; i++) { var w = Stopwatch.GetTimestamp(); s.Step(); var ms = Stopwatch.GetElapsedTime(w).TotalMilliseconds; last += ms; if (i > Num("--seconds", 120) * 20 - 200) most = Math.Max(most, ms); } Console.WriteLine($"at {s.Tick / 20} s: {s.War.Soldiers} soldiers, {s.War.Bugs} bugs, {s.Tally.Blasts} blasts, {s.Earth.PageCount} pages of ground, {last / Math.Max(1, s.Tick):F1} ms a tick, worst of the last 10 s {most:F1}");
        ulong at = 0; for (var k = 0; k < 3; k++)
        {
            at = s.Hash(); var w = Stopwatch.GetTimestamp(); var save = WarSave.Take(s, new SaveInfo("bench", "own", DateTime.Now, s.Tick / 20.0, "", "tool")); var took = Stopwatch.GetElapsedTime(w).TotalMilliseconds; var busy = Stopwatch.StartNew(); var t = Task.Run(() => save.Write(file)); var worst = 0.0; var n = 0; var sum = 0.0;
            if (k < 2) while (!t.IsCompleted) { w = Stopwatch.GetTimestamp(); s.Step(); var ms = Stopwatch.GetElapsedTime(w).TotalMilliseconds; worst = Math.Max(worst, ms); sum += ms; n++; } t.GetAwaiter().GetResult();
            Console.WriteLine($"save {k + 1}: the game stood still for {took:F1} ms ({save.State.Copied / 1048576.0:F0} MB copied, {save.State.Pages} pages left for later); written in {busy.ElapsedMilliseconds} ms, {new FileInfo(file).Length / 1048576.0:F1} MB; meanwhile {n} ticks of {sum / Math.Max(1, n):F1} ms, worst {worst:F1}; {save.State.PagesTakenEarly} pages taken early");
        }
        var load = Stopwatch.StartNew(); using var l = WarSave.Load(file, threads); Console.WriteLine($"loaded in {load.Elapsed.TotalSeconds:F1} s"); var bad = l.DiffersFrom(s); foreach (var b in bad) Console.WriteLine("  differs: " + b); if (l.Hash() != at) { Console.WriteLine("another number at once"); return 1; }
        var on = (int)Num("--on", 400); for (var i = 0; i < on; i++) { s.Step(); l.Step(); if (s.Hash() == l.Hash()) continue; Console.WriteLine($"ANOTHER WAR after {i + 1} ticks"); foreach (var b in l.DiffersFrom(s)) Console.WriteLine("  " + b); return 1; } bad = l.DiffersFrom(s); foreach (var b in bad) Console.WriteLine("  differs afterwards: " + b); Console.WriteLine($"the same war for {on} more ticks, {l.Hash():X16}"); return bad.Count == 0 ? 0 : 1;
    }
}
