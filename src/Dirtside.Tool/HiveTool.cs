using System.Diagnostics;
using System.Globalization;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tool;

/// <summary>The Hive as somebody, proved without a picture (track hive): growing over a quiet war, sleeping beside our people until one shoots, making war against a scripted defender, falling, the same war on any number of threads and after a save.</summary>
internal static class HiveTool
{
    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; const string usage = """
            Dirtside.Tool hive --grow [--hours 10]   a quiet war on the standard planet run fast: places, burrows, bugs, memory and tick time every hour
            Dirtside.Tool hive --near                our squads stand beside its nests holding fire for 10 minutes; then one shoots
            Dirtside.Tool hive --war [--hours 2]     woken at once, against a scripted defender in two camps: its attacks, pauses and call-backs
            Dirtside.Tool hive --fall                the Hive falls: its nests go wild
            Dirtside.Tool hive --hash [--minutes 20] the awake war on 1 and 4 threads, and saved half way and loaded
            All: [--seed N] [--threads N] [--quiet] (no thoughts printed)
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i < args.Length; i++) { if (args[i] is "--siege" or "--grow" or "--alloc" or "--small" or "--far" or "--stuck" or "--near" or "--war" or "--fall" or "--hash" or "--quiet") o[args[i]] = ""; else if (i + 1 < args.Length) { o[args[i]] = args[i + 1]; i++; } }
        double Num(string k, double d) => o.TryGetValue(k, out var v) ? double.Parse(v) : d; var seed = (ulong)Num("--seed", 1); var threads = (int)Num("--threads", 4); Quiet = o.ContainsKey("--quiet");
        Keep = o.GetValueOrDefault("--keep"); From = o.GetValueOrDefault("--from");
        if (o.ContainsKey("--grow")) return Grow(seed, threads, Num("--hours", 10));
        if (o.ContainsKey("--near")) return Near(seed, threads);
        if (o.ContainsKey("--war")) return War(seed, threads, Num("--hours", 2));
        if (o.ContainsKey("--fall")) return Fall(seed, threads);
        if (o.ContainsKey("--siege")) return Siege(seed, threads);
        if (o.ContainsKey("--hash")) return Hash(seed, Num("--minutes", 20));
        if (o.ContainsKey("--alloc")) return Alloc(seed, Num("--minutes", 60));
        if (o.ContainsKey("--far")) { using var s = BattleSim.NewWar(4, new WarSetup(16000, 18000, Squads: 6, Bugs: 600), null, 3); s.Building(s.War.Ours, out var ship); s.Do(new Cheat(CheatKind.Put, Index(s, "Bugs, mixed"), 40, ship.X - 900, ship.Z)); s.Give(new Order(OrderKind.Attack, 0, ship.X - 900, ship.Z)); s.Give(new Order(OrderKind.Move, 1, ship.X - 400, ship.Z + 2500));
            var why = ""; while (s.Tick < 6000) { var n = s.Run(40, out why); if (s.Tick % 400 < 40) { var g = Groups(s); Console.WriteLine($"{s.Tick}: why '{why}' squad0 {string.Join(" ", g.Where(x => x.Number == 0 || x.Kind == GroupKind.Household && x.Able > 0 && MathF.Abs(x.X - ship.X + 900) < 300).Select(x => $"{x.Number}:{x.X:F0},{x.Z:F0},{x.Doing}"))}"); } if (why != "") break; } Thoughts(s); Console.WriteLine($"why '{why}' at {s.Tick}"); return 0; }
        if (o.ContainsKey("--stuck")) { using var s = BattleSim.NewWar(11, new WarSetup(16000, 18000, Squads: 6, Bugs: 600), null, 4); var was = 0; for (var i = 0; i < 1200; i++) { s.Step(); if (s.Tally.StuckBugs != was) { was = s.Tally.StuckBugs; Console.WriteLine($"{i}: {s.Describe(s.Tally.LastStuck)}"); } } return 0; }
        if (o.ContainsKey("--small")) { using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 5, Bugs: 600)); s.Building(s.War.Ours, out var sh); s.Building(s.War.Theirs, out var hv); Console.WriteLine($"ship {sh.X:F0},{sh.Z:F0} hive {hv.X:F0},{hv.Z:F0}"); for (var i = 0; i < 1200; i++) { s.Step(); if (s.War.Awake) { Console.WriteLine($"awake at {i}; lost {s.Tally.BugsLost}, shots {s.Tally.Shots}"); break; } } Thoughts(s); Console.WriteLine(Line(s)); foreach (var g in Groups(s)) if (g.Kind == GroupKind.Household && g.Able > 0) Console.WriteLine($"  nest {g.Number} at {g.X:F0},{g.Z:F0} {g.Doing}"); return 0; }
        Console.Error.WriteLine(usage); return 1;
    }

    private static bool Quiet; private static int _said; private static string? Keep, From; private static readonly string[] Duties = ["Hold", "Go", "Fast", "Help", "Fetch", "Rest", "Scout", "Mass", "Probe", "Attack", "Back", "Carry", "Leave", "Build"];
    private static readonly Thought[] Into = new Thought[64]; private static readonly double[] Was = new double[5], Now = new double[5];
    private static string At(long tick) { var s = tick / 20; return $"{s / 3600}:{s / 60 % 60:D2}:{s % 60:D2}"; }
    /// <summary>Its new thoughts since the last call, oldest first.</summary>
    private static void Thoughts(BattleSim s) { var n = s.CopyThoughts(Into); var fresh = new List<Thought>(); for (var k = 0; k < n; k++) { if (Into[k].Tick <= _said) break; fresh.Add(Into[k]); } fresh.Reverse(); foreach (var t in fresh) { if (!Quiet) Console.WriteLine($"   {At(t.Tick)}  {t.Words}  ({t.X:F0}, {t.Z:F0})"); _said = Math.Max(_said, t.Tick); } }
    private static string Line(BattleSim s) { var h = s.Hive(); return $"places {h.Places} (+{h.Going} going, {h.Lost} lost), burrows {h.Burrows}, nests {h.Nests}, bugs {h.Bugs}, raised {h.Raised}, carrying {h.Carrying}, wild {h.Wild}, attacks {h.Attacks} (called back {h.CalledBack}), defending {h.Defending}, knows {h.Known} buildings and {h.Squares} squares, stock iron {h.Iron} copper {h.Copper} coal {h.Coal} sap {h.Food}, back from the dead {h.Returned}"; }
    private static int Index(BattleSim s, string name) { for (var i = 0; i < s.Puttable.Count; i++) if (s.Puttable[i].Name == name) return i; return -1; }
    private static GroupInfo[] Groups(BattleSim s) { var g = new GroupInfo[1024]; return g[..s.CopyGroups(g)]; }
    private static int[] Squads(BattleSim s) => Groups(s).Where(g => g.Kind == GroupKind.Squad && g.Able > 0).Select(g => g.Number).ToArray();
    /// <summary>A squad put down there; its number.</summary>
    private static int Put(BattleSim s, float x, float z) { var before = Squads(s).ToHashSet(); s.Do(new Cheat(CheatKind.Put, Index(s, "Soldiers, mixed"), 11, x, z)); s.Step(); return Squads(s).First(n => !before.Contains(n)); }

    /// <summary>A quiet war of so many hours: nobody of ours leaves the ship, and they hold their fire.</summary>
    private static int Grow(ulong seed, int threads, double hours)
    {
        using var s = From is not null ? Dirtside.Sim.Save.WarSave.Load(From, threads) : BattleSim.NewWar(seed, WarSetup.Standard, null, threads); if (From is null) foreach (var q in Squads(s)) s.Give(new Order(OrderKind.HoldFire, q, What: 1)); s.Building(s.War.Ours, out var ship); s.Building(s.War.Theirs, out var hive); _said = (int)s.Tick;
        Console.WriteLine($"standard planet {seed}: headquarters {Math.Sqrt((ship.X - hive.X) * (ship.X - hive.X) + (ship.Z - hive.Z) * (ship.Z - hive.Z)) / 1000:F1} km apart, {threads} threads");
        Console.WriteLine("hour  kept MB  ms a tick  times as fast  bytes a tick  stuck bugs | the Hive"); var w = Stopwatch.StartNew(); var fail = 0;
        for (var hour = 1; hour <= hours; hour++)
        {
            var t0 = w.Elapsed.TotalSeconds; var b0 = GC.GetTotalAllocatedBytes(); var n0 = 0; s.CopyClock(Was);
            for (var part = 0; part < 6; part++) { var done = 0; while (done < 12000) { var n = s.Run(Math.Min(1200, 12000 - done), out _); done += n; n0 += n; } Thoughts(s); }
            var sec = w.Elapsed.TotalSeconds - t0; var alloc = (GC.GetTotalAllocatedBytes() - b0) / (double)n0; var kept = GC.GetTotalMemory(true) / 1048576.0;
            s.CopyClock(Now); Console.WriteLine($"      parts, ms a tick: table {(Now[0] - Was[0]) / n0:F2}, groups and the war {(Now[1] - Was[1]) / n0:F2}, bodies {(Now[2] - Was[2]) / n0:F2}, results {(Now[3] - Was[3]) / n0:F2}");
            Console.WriteLine($"{s.Tick / 72000.0,4:F0}  {kept,7:F0}  {sec * 1000 / n0,9:F2}  {n0 / 20 / sec,13:F0}  {alloc,12:F1}  {s.Tally.StuckBugs,10} | {Line(s)} | stuck by duty {string.Join(" ", s.Tally.StuckBy.Select((v, k) => v > 0 ? $"{(k < Duties.Length ? Duties[k] : k.ToString())}:{v}" : "").Where(x => x != ""))}{(s.War.Awake ? "  AWAKE" : "")}");
            Console.Write(s.HivePlaces()); if (Keep is not null) { var held = Stopwatch.StartNew(); var save = Dirtside.Sim.Save.WarSave.Take(s, new Dirtside.Sim.Save.SaveInfo("hive", "", default, 0, "", "")); var still = held.Elapsed.TotalMilliseconds; save.Write(Keep); Console.WriteLine($"      saved as {Keep}: {new FileInfo(Keep).Length / 1048576.0:F1} MB, the war stood still {still:F0} ms"); }
            if (w.Elapsed.TotalMinutes > 14.5) { Console.WriteLine($"stopped at hour {hour}: 14.5 minutes of PC time"); break; }
        }
        var hv = s.Hive(); var patience = (BattleData.Load().Hive.Opening ?? new BattleData.OpeningData()).Patience; Console.WriteLine($"colonies at the landing {hv.Landed}, ever {hv.Colonies}, lost {hv.ColoniesLost}"); // v0.1.1 (A6): War.Awake now reads "the Hive has turned to war"; in a quiet war only the 2-hour clock may turn it
        if (s.War.Awake && (hv.Turned != 3 || s.Tick / 20.0 < patience * 60)) { Console.WriteLine("FAIL: the Hive turned to war in a quiet war before its time"); fail++; } if (hv.Places < 2 + hv.Landed) { Console.WriteLine("FAIL: it raised no new place"); fail++; } if (hv.Burrows < 8 + hv.Places - 1) { Console.WriteLine("FAIL: a place without its own burrow"); fail++; }
        Console.WriteLine(fail == 0 ? "the Hive grew" : $"{fail} checks failed"); return fail == 0 ? 0 : 1;
    }

    /// <summary>Squads beside its nests, fire held: nothing. Then one shoots: the nest answers, and within hive.wake seconds all of it is awake.</summary>
    private static int Near(ulong seed, int threads)
    {
        using var s = BattleSim.NewWar(seed, WarSetup.Standard, null, threads); s.Building(s.War.Theirs, out var hive); s.Building(s.War.Ours, out var ship); var fail = 0;
        var dx = ship.X - hive.X; var dz = ship.Z - hive.Z; var l = MathF.Sqrt(dx * dx + dz * dz); dx /= l; dz /= l; var ours = new List<int>();
        for (var k = 0; k < 3; k++) { var q = Put(s, hive.X + dx * 420 - dz * (k - 1) * 40, hive.Z + dz * 420 + dx * (k - 1) * 40); s.Give(new Order(OrderKind.HoldFire, q, What: 1)); ours.Add(q); }
        var nearest = Groups(s).Where(g => g.Kind == GroupKind.Household && g.Able > 0).Min(g => MathF.Sqrt((g.X - hive.X - dx * 420) * (g.X - hive.X - dx * 420) + (g.Z - hive.Z - dz * 420) * (g.Z - hive.Z - dz * 420)));
        Console.WriteLine($"three squads 420 m from the Hive holding fire; the nearest nest {nearest:F0} m from them");
        for (var i = 0; i < 20 * 600; i++) s.Step(); Thoughts(s); Console.WriteLine($"10 minutes: awake {s.War.Awake}, people lost {s.Tally.MenLost}, bugs lost {s.Tally.BugsLost}; {Line(s)}"); if (s.War.Awake || s.Tally.MenLost > 0) { Console.WriteLine("FAIL: it woke while nobody shot"); fail++; }
        s.Give(new Order(OrderKind.Attack, ours[1], hive.X + dx * 200, hive.Z + dz * 200)); var shot = s.Tick; while (!s.War.Awake && s.Tick - shot < 20 * 120) s.Step(); Console.WriteLine($"one squad told to attack: the Hive is awake after {(s.Tick - shot) / 20.0:F1} s"); if (!s.War.Awake) { Console.WriteLine("FAIL: it didn't wake"); fail++; }
        var woke = s.Tick; for (var i = 0; i < 20 * 70; i++) s.Step(); Thoughts(s); var asleep = Groups(s).Count(g => g.Kind == GroupKind.Household && g.Able > 0 && g.Doing is "Resting");
        Console.WriteLine($"70 s later: {Line(s)}; people lost {s.Tally.MenLost}, bugs lost {s.Tally.BugsLost}"); Console.WriteLine(fail == 0 ? "passive until shot at, then awake" : $"{fail} checks failed"); return fail == 0 ? 0 : 1;
    }

    /// <summary>Two camps of ours between the headquarters, a squad that wakes the Hive, and so many hours of its war. The defender sends two squads to a camp that has fewer than three.</summary>
    private static int War(ulong seed, int threads, double hours)
    {
        using var s = BattleSim.NewWar(seed, WarSetup.Standard, null, threads); s.Building(s.War.Theirs, out var hive); s.Building(s.War.Ours, out var ship); var w = Stopwatch.StartNew();
        float dx = ship.X - hive.X, dz = ship.Z - hive.Z, l = MathF.Sqrt(dx * dx + dz * dz); dx /= l; dz /= l; var depot = s.BuildingKinds.First(k => k.Name == "depot").Number; var camps = new[] { 4500f, 8000f }; var held = new List<int>[camps.Length];
        for (var c = 0; c < camps.Length; c++)
        {
            held[c] = []; float cx = hive.X + dx * camps[c], cz = hive.Z + dz * camps[c]; for (var r = 0f; r < 300; r += 20) { var od = new Order(OrderKind.Build, -1, cx + r, cz, What: depot); if (s.CanBuild(od).Can) { s.Give(od); break; } }
            for (var k = 0; k < (c == 0 ? 10 : 4); k++) held[c].Add(Put(s, cx - dz * (k - 4.5f) * 24, cz + dx * (k - 4.5f) * 24));
            // A bank before the first camp, on the Hive's side.
            if (c == 0) { var bank = s.BuildingKinds.First(k => k.Name == "bank").Number; s.Give(new Order(OrderKind.Build, -1, cx - dx * 25 - dz * 130, cz - dz * 25 + dx * 130, cx - dx * 25 + dz * 130, cz - dz * 25 - dx * 130, What: bank)); }
        }
        s.Step(); var bs = new BuildingNow[256]; var nb = s.CopyBuildings(bs); Console.WriteLine($"our buildings: {string.Join(", ", bs[..nb].Where(b => b.Side == Side.Humans).Select(b => $"{s.BuildingKinds[b.Kind].Name} ({b.X:F0}, {b.Z:F0})"))}");
        var waker = Put(s, hive.X + dx * 700, hive.Z + dz * 700); s.Give(new Order(OrderKind.Attack, waker, hive.X + dx * 250, hive.Z + dz * 250)); s.ShowAll = false;
        Console.WriteLine($"standard planet {seed}: camps at {camps[0] / 1000} and {camps[1] / 1000} km from the Hive (10 squads behind a bank, and 4), one squad sent to wake it"); var end = (long)(hours * 3600 * 20); var start = s.Tick; var lastLine = 0L; var ms = new List<double>();
        while (s.Tick - start < end)
        {
            var t = Stopwatch.GetTimestamp(); var n = s.Run(200, out _); ms.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds / n); Thoughts(s);
            if (s.Tick / 12000 != lastLine) { lastLine = s.Tick / 12000; var ourSquads = Squads(s).Length; if (s.Tally.LastStuck >= 0) Console.WriteLine("   last stuck: " + s.Describe(s.Tally.LastStuck)); Console.WriteLine($"{At(s.Tick)}  {ms.Average():F2} ms a tick | {Line(s)} | ours: {ourSquads} squads, lost {s.Tally.MenLost}; bugs lost {s.Tally.BugsLost}, stuck {s.Tally.StuckBugs} ({string.Join(" ", s.Tally.StuckBy.Select((v, k) => v > 0 ? $"{(k < Duties.Length ? Duties[k] : k.ToString())}:{v}" : "").Where(x => x != ""))})"); ms.Clear();
                for (var c = 0; c < camps.Length; c++) { var alive = Squads(s).ToHashSet(); held[c].RemoveAll(q => !alive.Contains(q)); if (held[c].Count < (c == 0 ? 6 : 3)) { float cx = hive.X + dx * camps[c], cz = hive.Z + dz * camps[c]; for (var k = 0; k < 2; k++) held[c].Add(Put(s, cx + k * 25, cz - 40)); Console.WriteLine($"   the defender sends two squads to the camp at {camps[c] / 1000} km"); } } }
            if (w.Elapsed.TotalMinutes > 14.5) { Console.WriteLine($"stopped at {At(s.Tick)}: 14.5 minutes of PC time"); break; }
        }
        var h = s.Hive(); Console.WriteLine($"{At(s.Tick)}: {Line(s)}; the war is {s.End}; PC time {w.Elapsed.TotalMinutes:F1} min");
        var fail = 0; if (h.Attacks < 2) { Console.WriteLine("FAIL: fewer than two attacks"); fail++; } if (h.CalledBack < 1) { Console.WriteLine("FAIL: no attack called back"); fail++; } Console.WriteLine(fail == 0 ? "it made war" : $"{fail} checks failed"); return fail == 0 ? 0 : 1;
    }

    /// <summary>A siege: eight squads 650 m from the Hive, and shells on its walls every 20 s for ten minutes (a cheat's shells count as fired from the ship). It must answer with its nests, not sit under them.</summary>
    private static int Siege(ulong seed, int threads)
    {
        using var s = BattleSim.NewWar(seed, WarSetup.Standard, null, threads); s.Building(s.War.Theirs, out var hive); s.Building(s.War.Ours, out var ship); float dx = ship.X - hive.X, dz = ship.Z - hive.Z, l = MathF.Sqrt(dx * dx + dz * dz); dx /= l; dz /= l;
        for (var k = 0; k < 8; k++) Put(s, hive.X + dx * 650 - dz * (k - 3.5f) * 28, hive.Z + dz * 650 + dx * (k - 3.5f) * 28); var men0 = s.Tally.MenLost; var bugs0 = s.Tally.BugsLost; var most = 0;
        for (var t = 0; t < 20 * 600; t++) { if (t % 400 == 0) s.Do(new Cheat(CheatKind.Burst, X: hive.X + dx * 22, Z: hive.Z + dz * 22, Size: 20)); s.Step(); if (t % 200 == 0) { most = Math.Max(most, s.Hive().Defending); Thoughts(s); } }
        Thoughts(s); s.Building(s.War.Theirs, out var after); Console.WriteLine($"ten minutes of siege: {Line(s)}; at most {most} nests defending; ours lost {s.Tally.MenLost - men0} of 88, bugs lost {s.Tally.BugsLost - bugs0}; Hive health {after.Health / after.HealthFull * 100:F1}%");
        var ok = most >= 6 && s.Tally.MenLost - men0 > 40; Console.WriteLine(ok ? "it answered the siege" : "FAIL: it sat under the shells"); return ok ? 0 : 1;
    }

    /// <summary>The Hive woken and then brought down: every nest goes wild.</summary>
    private static int Fall(ulong seed, int threads)
    {
        var d = BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.buildings.hive.health"] = 8000 }); using var s = BattleSim.NewWar(seed, WarSetup.Standard, d, threads); s.Building(s.War.Theirs, out var hive);
        for (var i = 0; i < 20 * 30; i++) s.Step(); s.Do(new Cheat(CheatKind.Burst, X: hive.X, Z: hive.Z + 23, Size: 5)); for (var i = 0; i < 20 * 90; i++) s.Step(); Thoughts(s); Console.WriteLine($"awake: {s.War.Awake}; {Line(s)}");
        for (var i = 0; i < 2000 && s.End == BattleEnd.None; i++) { if (i % 10 == 0) s.Do(new Cheat(CheatKind.Burst, X: hive.X + i % 30, Z: hive.Z + 21, Size: 50)); s.Step(); }
        Console.WriteLine($"the war is {s.End} at {At(s.Tick)}"); for (var i = 0; i < 20 * 60; i++) s.Step(); Thoughts(s); var h = s.Hive(); Console.WriteLine($"a minute later: {Line(s)}");
        var moving = 0; s.ShowAll = true; s.Step(); foreach (ref readonly var b in s.Bodies) if (b.Side == Side.Bugs && b.Act != Act.Dead && b.Velocity.LengthSquared() > 0.5f) moving++; Console.WriteLine($"{moving} bugs on the move");
        var ok = s.End == BattleEnd.Won && h.Wild == h.Nests && h.Nests > 0; Console.WriteLine(ok ? "every nest is wild" : "FAIL: not every nest went wild"); return ok ? 0 : 1;
    }

    /// <summary>A quiet war on one thread: after so many minutes, what each tick allocates, by its place in the second.</summary>
    private static int Alloc(ulong seed, double minutes)
    {
        using var s = BattleSim.NewWar(seed, WarSetup.Standard, null, 1); foreach (var q in Squads(s)) s.Give(new Order(OrderKind.HoldFire, q, What: 1)); var all = (int)(minutes * 1200); var done = 0; while (done < all) done += s.Run(Math.Min(1200, all - done), out _);
        var by = new long[40]; long sum = 0; for (var i = 0; i < 4000; i++) { var b = GC.GetAllocatedBytesForCurrentThread(); s.Run(1, out _); var a = GC.GetAllocatedBytesForCurrentThread() - b; by[s.Tick % 40] += a; sum += a; }
        Console.WriteLine($"{sum / 4000.0:F1} bytes a tick over 4000 ticks after {minutes} min; by tick % 40: {string.Join(" ", by.Select((v, k) => v > 0 ? $"{k}:{v / 100}" : "").Where(x => x != ""))}"); return 0;
    }

    /// <summary>The awake war on 1 and 4 threads; and saved half way, loaded, and played on.</summary>
    private static int Hash(ulong seed, double minutes)
    {
        var ticks = (int)(minutes * 60 * 20); ulong Play(int threads, string? keep)
        {
            using var s = BattleSim.NewWar(seed, WarSetup.Standard, null, threads); s.Building(s.War.Theirs, out var hive); s.Building(s.War.Ours, out var ship); float dx = ship.X - hive.X, dz = ship.Z - hive.Z, l = MathF.Sqrt(dx * dx + dz * dz); dx /= l; dz /= l;
            for (var k = 0; k < 3; k++) Put(s, hive.X + dx * 3000 + k * 30, hive.Z + dz * 3000); var waker = Put(s, hive.X + dx * 1300, hive.Z + dz * 1300); s.Give(new Order(OrderKind.Attack, waker, hive.X + dx * 250, hive.Z + dz * 250));
            for (var i = 0; i < ticks / 2; i++) s.Step(); if (keep is not null) { Dirtside.Sim.Save.WarSave.Take(s, new Dirtside.Sim.Save.SaveInfo("", "", default, 0, "", "")).Write(keep); }
            for (var i = 0; i < ticks - ticks / 2; i++) s.Step(); Console.WriteLine($"{threads} threads: {s.Hash():X16}; {Line(s)}"); return s.Hash();
        }
        var file = Path.Combine(Path.GetTempPath(), $"dirtside-hive-{Environment.ProcessId}.save"); var one = Play(1, null); var four = Play(4, file);
        ulong loaded; using (var s = Dirtside.Sim.Save.WarSave.Load(file, 4)) { for (var i = 0; i < ticks - ticks / 2; i++) s.Step(); loaded = s.Hash(); Console.WriteLine($"saved at half time, loaded: {loaded:X16}"); } File.Delete(file);
        var ok = one == four && four == loaded; Console.WriteLine(ok ? "the same war" : "DIFFERENT"); return ok ? 0 : 1;
    }
}
