using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Tool;

/// <summary>Supply on the standard planet, without a picture and made only from player orders: a base, a chain of supply depots out to a squad, a works beside a far mine, a man carrying
/// ammunition lost and his walk drawn red then healing, a save in the middle of carrying, the same war on 1 and 4 threads, and what a quiet war allocates.
/// v0.1.1 (A2): trucks carry no ammunition; workers carry it on foot from the works to the emptiest supply depot.</summary>
internal static class SupplyTool
{
    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; const string usage = """
            Dirtside.Tool supply --chain    a base built by orders feeds a chain of supply depots to a squad 8 km out (workers carry the ammunition); then a carrier is killed, a save is made while men carry, and a quiet stretch is measured
            Dirtside.Tool supply --far      a mine on a far field with an ammunition works beside it: the works takes its iron there
            Dirtside.Tool supply --hash     the chain for --minutes (30) on 1 and 4 threads: the same war?
            All: [--seed N] [--threads N] [--km K] [--minutes M]
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i < args.Length; i++) { if (args[i] is "--chain" or "--far" or "--hash" or "--verbose") o[args[i]] = ""; else if (i + 1 < args.Length) { o[args[i]] = args[i + 1]; i++; } }
        double Num(string k, double d) => o.TryGetValue(k, out var v) ? double.Parse(v) : d; var seed = (ulong)Num("--seed", 7); var threads = (int)Num("--threads", 4); var km = (float)Num("--km", 8); Verbose = o.ContainsKey("--verbose");
        if (o.ContainsKey("--chain")) return Chain(seed, threads, km, Num("--minutes", 150));
        if (o.ContainsKey("--far")) return Far(seed, threads, Num("--minutes", 60));
        if (o.ContainsKey("--hash")) { ulong first = 0; foreach (var t in (int[])[1, 4]) { var w = Stopwatch.StartNew(); using var s = War(seed, t); var b = new Base(s, km); b.Play(Num("--minutes", 30) * 1200, quiet: true); var h = s.Hash(); Console.WriteLine($"{t} threads: {h:X16} after {s.Tick / 1200} min, {w.Elapsed.TotalSeconds:F0} s; {b.Say()}"); if (first == 0) first = h; else if (h != first) { Console.WriteLine("DIFFERENT"); return 1; } } Console.WriteLine("same war"); return 0; }
        Console.Error.WriteLine(usage); return 1;
    }

    private static bool Verbose;
    private static BattleSim War(ulong seed, int threads) => BattleSim.NewWar(seed, WarSetup.Standard, null, threads);
    private static int Kind(BattleSim s, string name) => s.BuildingKinds.First(b => b.Name == name).Number;

    /// <summary>What the player does: mines on the iron and coal by the ship, an ammunition works, depots every few kilometres towards the Hive, a squad sent to the last one, more trucks.</summary>
    private sealed class Base
    {
        private readonly BattleSim _s; private readonly Vector2 _ship, _out; private readonly List<(string Kind, Vector2 At)> _todo = []; public readonly List<int> Depots = []; private readonly int _squad; private bool _sent; private int _trucks;
        public int Squad => _squad; public Vector2 Last { get; private set; }
        public Base(BattleSim s, float km)
        {
            _s = s; s.Building(s.War.Ours, out var ship); s.Building(s.War.Theirs, out var hive); _ship = new(ship.X, ship.Z); _out = Vector2.Normalize(new Vector2(hive.X, hive.Z) - _ship);
            var p = new PatchNow[4096]; var n = s.CopyPatches(p); foreach (var g in (Good[])[Good.Iron, Good.Coal]) { var near = p[..n].Where(x => x.Good == g).OrderBy(x => Vector2.Distance(new(x.X, x.Z), _ship)).First(); _todo.Add(("mine", new(near.X, near.Z))); }
            _todo.Add(("ammo_works", _ship + new Vector2(0, -70))); var steps = Math.Max(1, (int)MathF.Ceiling(km / 2.7f)); for (var k = 1; k <= steps; k++) _todo.Add(("depot", _ship + _out * (km * 1000 * k / steps)));
            var groups = new GroupInfo[512]; var gn = s.CopyGroups(groups); _squad = groups[..gn].First(g => g.Kind == GroupKind.Squad && g.Able >= 10).Number;
        }
        /// <summary>Puts down what can be paid for now, near where it was meant to stand.</summary>
        private void Build()
        {
            for (var k = 0; k < _todo.Count; k++)
            {
                var (name, at) = _todo[k]; var kind = Kind(_s, name); var done = false; for (var r = 0f; r <= 400 && !done; r += 12) for (var a = 0; a < (r == 0 ? 1 : 12) && !done; a++)
                {
                    var x = at.X + r * MathF.Cos(a * MathF.Tau / 12); var z = at.Y + r * MathF.Sin(a * MathF.Tau / 12); var order = new Order(OrderKind.Build, -1, x, z, What: kind); var g = _s.CanBuild(order); if (!g.Can) continue; if (!g.CanPay) return;
                    _s.Give(order); done = true; Console.WriteLine($"  {_s.Tick / 1200.0,5:F1} min: {name} ordered at {x:F0}, {z:F0} ({Vector2.Distance(new(x, z), _ship) / 1000:F1} km from the ship)"); if (name == "depot") Last = new(x, z);
                }
                if (!done) { Console.WriteLine($"  {name}: no place near {at.X:F0}, {at.Y:F0}"); } _todo.RemoveAt(k); k--;
            }
        }
        public void Step(int ticks, bool quiet)
        {
            if (_s.Tick % 200 == 0 && _todo.Count > 0) Build(); if (_s.Tick % 200 == 0 && _trucks < 5 && _s.Makes.First(m => m.Made == Made.Transport) is var mk && mk.Why == "") { _s.Give(new Order(OrderKind.Make, _s.War.Ours, What: mk.Number)); _trucks++; }
            if (!_sent && _todo.Count == 0 && Last != default) { _s.Give(new Order(OrderKind.Move, _squad, Last.X + _out.X * 60, Last.Y + _out.Y * 60)); _sent = true; Console.WriteLine($"  {_s.Tick / 1200.0,5:F1} min: squad {_squad} sent to the last depot"); }
            var done = 0; while (done < ticks) done += quiet ? _s.Run(Math.Min((int)(200 - _s.Tick % 200), ticks - done), out _) : Step1();
            int Step1() { _s.Step(); return 1; }
        }
        public void Play(double ticks, bool quiet) { var end = _s.Tick + ticks; while (_s.Tick < end) Step((int)Math.Min((int)(200 - _s.Tick % 200), end - _s.Tick), quiet); }
        public string Say()
        {
            var b = new BuildingNow[2048]; var n = _s.CopyBuildings(b); var depots = b[..n].Where(x => x.Kind == Kind(_s, "depot") && !x.Ruin).OrderBy(x => Vector2.Distance(new(x.X, x.Z), _ship)).ToArray(); var st = new StoreNow[16];
            string Of(BuildingNow d) { var k = _s.CopyStore(d.Number, st); var r = st[..k].FirstOrDefault(x => x.Good == Good.Cartridges).Has; var sh = st[..k].FirstOrDefault(x => x.Good == Good.Shells).Has; return d.Built < 1 ? "outline" : $"{r}/{sh}"; }
            var l = new LineNow[512]; var ln = _s.CopyLines(l); var w = _s.War; var groups = new GroupInfo[512]; var gn = _s.CopyGroups(groups); var q = groups[..gn].First(g => g.Number == _squad);
            var stock = new StockNow[16]; var sn = _s.CopyStocks(Side.Humans, stock); string Has(Good g) => stock[..sn].First(x => x.Good == g).Has.ToString();
            return $"iron {Has(Good.Iron)}, coal {Has(Good.Coal)}, rounds {Has(Good.Cartridges)}; depots (rounds/shells) {string.Join(" ", depots.Select(Of))}; labourers {w.Labourers} ({w.LabourersIdle} idle); lines {l[..ln].Count(x => x.State == LineState.Moving)} moving, {l[..ln].Count(x => x.State == LineState.Waiting)} waiting, {l[..ln].Count(x => x.State == LineState.Cut)} cut; squad {Vector2.Distance(new(q.X, q.Z), Last) / 1000:F1} km from the last depot, ammunition {q.Ammo:P0}";
        }
        /// <summary>Every building of ours but the depots: what it says, its crew, its store.</summary>
        public string Works()
        {
            var b = new BuildingNow[2048]; var n = _s.CopyBuildings(b); var st = new StoreNow[16]; var kinds = _s.BuildingKinds; var parts = new List<string>();
            foreach (var x in b[..n]) { if (x.Side != Side.Humans || x.Ruin || kinds[x.Kind].Does is not (Purpose.Mine or Purpose.Farm or Purpose.Works)) continue; var k = _s.CopyStore(x.Number, st); parts.Add($"{kinds[x.Kind].Name} {x.Number} '{x.Why}' {x.Crew}/{x.CrewFull} [{string.Join(" ", st[..k].Where(q => q.Has > 0 || q.Coming > 0).Select(q => $"{_s.NameOf(q.Good)} {q.Has}+{q.Coming}"))}]"); }
            var haul = typeof(BattleSim).GetField("_haul", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(_s)!; var trucks = (Array)haul.GetType().GetField("Trucks")!.GetValue(haul)!;
            for (var t = 0; t < trucks.Length; t++) { var u = trucks.GetValue(t)!; var f = u.GetType().GetFields(); var stage = (byte)f.First(x => x.Name == "Stage").GetValue(u)!; if (stage != 0) parts.Add($"truck {t}: " + string.Join(" ", f.Select(x => $"{x.Name}={x.GetValue(u)}"))); }
            return string.Join("; ", parts);
        }
        /// <summary>The player switches the ammunition works to shells: the depots out there have none yet.</summary>
        public void Shells() { var into = new BuildingNow[2048]; var n = _s.CopyBuildings(into); var works = into[..n].First(x => x.Kind == Kind(_s, "ammo_works")).Number; var r = _s.Recipes.First(x => x.Makes == Good.Shells).Number; _s.Give(new Order(OrderKind.Switch, works, What: r)); Console.WriteLine($"  {_s.Tick / 1200.0,5:F1} min: the works makes shells now"); }
        public int RoundsAtLast() { var st = new StoreNow[16]; var b = new BuildingNow[2048]; var n = _s.CopyBuildings(b); var d = b[..n].Where(x => x.Kind == Kind(_s, "depot") && !x.Ruin).OrderBy(x => Vector2.Distance(new(x.X, x.Z), _ship)).LastOrDefault(); if (d.Number == 0 || d.Built < 1 || Vector2.Distance(new(d.X, d.Z), Last) > 1 || _todo.Count > 0) return 0; var k = _s.CopyStore(d.Number, st); return st[..k].FirstOrDefault(x => x.Good == Good.Cartridges).Has; }
    }

    private static int Chain(ulong seed, int threads, float km, double minutes)
    {
        var w = Stopwatch.StartNew(); using var s = War(seed, threads); var b = new Base(s, km); Console.WriteLine($"a war on planet {seed}, made in {w.Elapsed.TotalSeconds:F0} s; depots every {km / Math.Ceiling(km / 2.7):F1} km out to {km} km");
        var arrived = -1.0; while (s.Tick < minutes * 1200)
        {
            b.Play(1200 * 5, quiet: true); Console.WriteLine($"{s.Tick / 1200,4} min ({w.Elapsed.TotalSeconds:F0} s): {b.Say()}"); if (Verbose) Console.WriteLine("      " + b.Works());
            if (arrived < 0 && b.RoundsAtLast() > 0) { arrived = s.Tick / 1200.0; Console.WriteLine($"ROUNDS ARRIVED at the last supply depot after {arrived:F0} min"); b.Shells(); }
            if (arrived >= 0 && s.Tick / 1200.0 > arrived + 10) break;
        }
        if (arrived < 0) { Console.WriteLine("FAILED: no rounds at the last supply depot"); return 1; }

        // v0.1.1 (A2): a man carrying ammunition is killed on his way: his walk is drawn red (sending goes on), and later it is drawn as before.
        var lines = new LineNow[512]; LineNow hit = default; Vector2 at = default;
        for (var tries = 0; tries < 2400 && hit.From == 0; tries++)
        {
            s.Step(); var n = s.CopyLines(lines); foreach (var l in lines[..n]) { if (!l.Men || l.State != LineState.Moving || !s.Building(l.From, out var a) || !s.Building(l.To, out var c)) continue; var A = new Vector2(a.X, a.Z); var C = new Vector2(c.X, c.Z); if (Vector2.Distance(A, C) < 1500) continue;
                foreach (ref readonly var x in s.Bodies) { if (!x.Load.Any || x.Side != Side.Humans || x.Act == Act.Dead || x.Velocity.LengthSquared() < 1) continue; var p = new Vector2((float)x.X, (float)x.Z); if (Vector2.Distance(p, A) < 400 || Vector2.Distance(p, C) < 400) continue; var along = Vector2.Dot(p - A, Vector2.Normalize(C - A)); var off = Vector2.Distance(p, A + Vector2.Normalize(C - A) * along); if (off < 200 && along > 0 && along < Vector2.Distance(A, C)) { hit = l; at = p; break; } } if (hit.From != 0) break; }
        }
        if (hit.From == 0) { Console.WriteLine("FAILED: found no man carrying on a long walk"); return 1; }
        s.Do(new Cheat(CheatKind.Kill, X: at.X, Z: at.Y, Size: 4)); for (var i = 0; i < 40; i++) s.Step(); var cut = Find(s, hit); if (cut.State != LineState.Cut) { var all = new LineNow[512]; var an = s.CopyLines(all); foreach (var l in all[..an]) if (l.State == LineState.Cut && l.Men) { Console.WriteLine($"  (the man killed was carrying on {l.From} -> {l.To}, not on the walk he was found beside)"); hit = l; cut = l; break; } } Console.WriteLine($"carrier killed at {at.X:F0}, {at.Y:F0} on the walk {hit.From} -> {hit.To}: now {cut.State} at {cut.X:F0}, {cut.Z:F0} ({cut.Why})"); if (cut.State != LineState.Cut) { Console.WriteLine("FAILED: the walk isn't drawn red"); return 1; }
        for (var i = 0; i < 20 * 60 && Find(s, hit).State == LineState.Cut; i++) s.Step(); var t0 = s.Tick; for (var i = 0; i < 20 * 180 && Find(s, hit).State == LineState.Cut; i++) s.Step(); var healed = Find(s, hit); Console.WriteLine($"then: {healed.State} after {(s.Tick - t0) / 20 + 60} s ({healed.Trucks} carrying)"); if (healed.State == LineState.Cut) { Console.WriteLine("FAILED: the walk stays red"); return 1; }

        // A save while men carry loads to the same war.
        b.Play(20 * 30, quiet: false); var moving = s.CopyLines(lines); var file = Path.Combine(Path.GetTempPath(), $"dirtside-supply-{Environment.ProcessId}.war"); WarSave.Take(s, new SaveInfo("supply", "", default, 0, "", "")).Write(file);
        using (var l = WarSave.Load(file, threads)) { for (var i = 0; i < 2000; i++) { s.Step(); l.Step(); } var same = s.Hash() == l.Hash(); Console.WriteLine($"saved with {lines[..moving].Count(x => x.State == LineState.Moving)} lines moving ({lines[..moving].Count(x => x.State == LineState.Moving && x.Men)} on foot); loaded and 100 s on: {(same ? "the same war" : "DIFFERENT: " + string.Join("; ", l.DiffersFrom(s).Take(5)))} ({s.Hash():X16})"); File.Delete(file); if (!same) return 1; }

        // A quiet stretch with men carrying and trucks driving: what is allocated each tick.
        b.Play(20 * 20, quiet: false); using var probe = new Allocations(); var before = GC.GetTotalAllocatedBytes(true); var ticks = 0; var t = Stopwatch.StartNew(); while (ticks < 6000) ticks += s.Run(200, out _); var bytes = (GC.GetTotalAllocatedBytes(true) - before) / (double)ticks;
        Console.WriteLine($"quiet: {ticks / 20 / 60} min with {s.War.Labourers - s.War.LabourersIdle} trucks busy, {bytes:F0} bytes a tick, {t.Elapsed.TotalMilliseconds / ticks:F2} ms a tick; {b.Say()}");
        Console.WriteLine($"done in {w.Elapsed.TotalSeconds:F0} s"); if (bytes > 0) Console.WriteLine("allocated (samples by type): " + probe.Say()); return 0;
    }

    private static LineNow Find(BattleSim s, in LineNow line) { var l = new LineNow[512]; var n = s.CopyLines(l); foreach (var x in l[..n]) if (x.From == line.From && x.To == line.To) return x; return default; }

    /// <summary>The nearest field of iron 3 to 8 km out, a mine on it and an ammunition works beside it: the works takes its iron there, not from the ship.</summary>
    private static int Far(ulong seed, int threads, double minutes)
    {
        var w = Stopwatch.StartNew(); using var s = War(seed, threads); s.Building(s.War.Ours, out var ship); var home = new Vector2(ship.X, ship.Z); var p = new PatchNow[4096]; var n = s.CopyPatches(p);
        var far = p[..n].Where(x => x.Good == Good.Iron && Vector2.Distance(new(x.X, x.Z), home) is > 3000 and < 8000).OrderBy(x => Vector2.Distance(new(x.X, x.Z), home)).First(); Console.WriteLine($"iron {Vector2.Distance(new(far.X, far.Z), home) / 1000:F1} km out, {far.Left} in it");
        int Put(string name, Vector2 at) { var kind = Kind(s, name); for (var r = 0f; r <= 300; r += 10) for (var a = 0; a < 16; a++) { var x = at.X + r * MathF.Cos(a * MathF.Tau / 16); var z = at.Y + r * MathF.Sin(a * MathF.Tau / 16); var o = new Order(OrderKind.Build, -1, x, z, What: kind); var g = s.CanBuild(o); if (!g.Can || !g.CanPay) continue; s.Give(o); s.Step(); var b = new BuildingNow[2048]; var c = s.CopyBuildings(b); var made = b[..c].Where(q => q.Kind == kind).MaxBy(q => q.Number); Console.WriteLine($"{name} {made.Number} at {x:F0}, {z:F0}"); return made.Number; } return -1; }
        var mine = Put("mine", new(far.X, far.Z)); var works = Put("ammo_works", new Vector2(far.X, far.Z) + Vector2.Normalize(home - new Vector2(far.X, far.Z)) * (far.Radius + 40)); if (mine < 0 || works < 0) { Console.WriteLine("FAILED: couldn't build"); return 1; }
        var l = new LineNow[512]; var st = new StoreNow[16]; var seen = false; var made = 0;
        while (s.Tick < minutes * 1200)
        {
            var done = 0; while (done < 1200 * 2) done += s.Run(1200, out _); var ln = s.CopyLines(l); var k = s.CopyStore(works, st); made = st[..k].FirstOrDefault(x => x.Good == Good.Cartridges).Has; s.Building(works, out var wn); s.Building(mine, out var mn);
            var into = l[..ln].Where(x => x.To == works).Select(x => $"{x.From}->{x.To} {x.State} {x.Trucks}").ToArray(); seen |= l[..ln].Any(x => x.From == mine && x.To == works && x.State == LineState.Moving);
            Console.WriteLine($"{s.Tick / 1200,4} min: mine '{mn.Why}' crew {mn.Crew}/{mn.CrewFull}, works '{wn.Why}' crew {wn.Crew}/{wn.CrewFull}, rounds made {made}; lines into the works: {string.Join(", ", into)}");
            if (seen && made > 0) break;
        }
        Console.WriteLine(seen && made > 0 ? $"the works beside the far mine takes its iron there and makes rounds; {w.Elapsed.TotalSeconds:F0} s" : "FAILED"); return seen && made > 0 ? 0 : 1;
    }

    /// <summary>Which types are allocated, from the runtime's own samples (one about every 100 KB).</summary>
    private sealed class Allocations : System.Diagnostics.Tracing.EventListener
    {
        private readonly Dictionary<string, int> _seen = [];
        protected override void OnEventSourceCreated(System.Diagnostics.Tracing.EventSource source) { if (source.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(source, System.Diagnostics.Tracing.EventLevel.Verbose, (System.Diagnostics.Tracing.EventKeywords)0x1); }
        protected override void OnEventWritten(System.Diagnostics.Tracing.EventWrittenEventArgs e) { if (e.EventName?.StartsWith("GCAllocationTick") != true || e.Payload is null) return; var i = e.PayloadNames!.IndexOf("TypeName"); if (i < 0) return; var t = e.Payload[i]?.ToString() ?? "?"; lock (_seen) _seen[t] = _seen.GetValueOrDefault(t) + 1; }
        public string Say() { lock (_seen) return string.Join(", ", _seen.OrderByDescending(x => x.Value).Take(8).Select(x => $"{x.Key} {x.Value}")); }
    }
}
