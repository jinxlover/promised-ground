using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Tool;

/// <summary>The whole war played once on the standard planet, headless, in fast time, made ONLY from player orders (no cheats). LOOP.md, "The whole war, played once".
/// A scripted player looks at what our side may know every 10 game seconds and gives orders. The referee (this tool) also reads what the player may not know, only to write it down.
/// Runs in legs: --wall minutes of PC time, then the war is saved (--keep) and the next leg begins --from it. The player keeps nothing of its own: it decides from the war alone.</summary>
internal static class WholeTool
{
    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; const string usage = """
            Dirtside.Tool whole [--seed N] [--threads N] [--wall MIN] [--hours H] [--from FILE] [--keep FILE] [--lose]
              plays the war by orders: land, mines, works, depots, a bank line, research, a howitzer, wake the Hive, hold, push depots to it, bring it down
              --lose: wake the Hive at once and do nothing else, until the ship falls
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i < args.Length; i++) { if (args[i] is "--lose" or "--look") o[args[i]] = ""; else if (i + 1 < args.Length) { o[args[i]] = args[i + 1]; i++; } else { Console.Error.WriteLine(usage); return 1; } }
        double Num(string k, double d) => o.TryGetValue(k, out var v) ? double.Parse(v) : d;
        var seed = (ulong)Num("--seed", 1); var threads = (int)Num("--threads", 4); var wall = Num("--wall", 13); var hours = Num("--hours", 40); var lose = o.ContainsKey("--lose");
        var made = Stopwatch.StartNew(); using var s = o.TryGetValue("--from", out var from) ? WarSave.Load(from, threads) : BattleSim.NewWar(seed, WarSetup.Standard, null, threads);
        s.Building(s.War.Ours, out var ship); s.Building(s.War.Theirs, out var hive);
        Console.WriteLine($"war on planet {seed}{(from is null ? "" : " loaded from " + from)} at {Clock(s.Tick)}, ready in {made.Elapsed.TotalSeconds:F1} s; ship {ship.X:F0},{ship.Z:F0}, Hive {hive.X:F0},{hive.Z:F0}, {Vector2.Distance(new(ship.X, ship.Z), new(hive.X, hive.Z)) / 1000:F1} km apart; {(lose ? "playing to lose" : "playing to win")}");
        if (o.ContainsKey("--look"))
        {
            s.Building(s.War.Theirs, out var hv); Console.WriteLine($"Hive health {hv.Health:F0} of {hv.HealthFull:F0}; ship {s.War.OursHealth:F4}");
            var g = new GroupInfo[1024]; var gn = s.CopyGroups(g); foreach (var x in g[..gn]) if (x.Side == Side.Humans && x.Kind is GroupKind.Howitzers or GroupKind.Mortars or GroupKind.Vehicle) Console.WriteLine($"{x.Kind} {x.Number}: able {x.Able}/{x.Full}, ammo {x.Ammo:P0}, '{x.Doing}', at {x.X:F0},{x.Z:F0}, {Vector2.Distance(new(x.X, x.Z), new(hv.X, hv.Z)):F0} m from the Hive; firing {s.Firing(x.Number)}");
            var b = new BuildingNow[2048]; var bn = s.CopyBuildings(b); var st = new StoreNow[16]; foreach (var x in b[..bn]) if (x.Side == Side.Humans && !x.Ruin && (Vector2.Distance(new(x.X, x.Z), new(hv.X, hv.Z)) < 1000 || s.BuildingKinds[x.Kind].Does is Purpose.Works or Purpose.Headquarters or Purpose.Mine)) { var n = s.CopyStore(x.Number, st); Console.WriteLine($"{s.BuildingKinds[x.Kind].Name} {x.Number} {Vector2.Distance(new(x.X, x.Z), new(hv.X, hv.Z)):F0} m from the Hive, built {x.Built:F2}, health {x.Health:F0}, recipe {x.Recipe}, '{x.Why}' [{string.Join(" ", st[..n].Select(q => $"{q.Good} {q.Has}+{q.Coming} want {q.Want}"))}]"); }
            var news = new News[20]; var nn = s.CopyNews(news); foreach (var x in news[..nn]) Console.WriteLine($"news {Clock(x.Tick)} {x.Kind}: {x.Words}"); return 0;
        }
        var p = new Player(s, lose); var w = Stopwatch.StartNew(); var hourAt = w.Elapsed.TotalSeconds; var hourTick = s.Tick; var nextHour = (s.Tick / 72000 + 1) * 72000;
        while (s.End == BattleEnd.None && s.Tick < hours * 72000 && w.Elapsed.TotalMinutes < wall)
        {
            p.Think(); var n = 0; while (n < 200 && s.End == BattleEnd.None) n += s.Run(200 - n, out _); p.Watch();
            if (s.Tick >= nextHour) { var sec = w.Elapsed.TotalSeconds - hourAt; Console.WriteLine($"HOUR {s.Tick / 72000}: {1000 * sec / Math.Max(1, s.Tick - hourTick):F2} ms a tick, {(s.Tick - hourTick) / 20.0 / Math.Max(0.01, sec):F0} times as fast, {GC.GetTotalMemory(true) / 1048576} MB kept, {Environment.WorkingSet / 1048576} MB in all; {p.Say()}"); hourAt = w.Elapsed.TotalSeconds; hourTick = s.Tick; nextHour += 72000; }
        }
        Console.WriteLine($"END at {Clock(s.Tick)} after {w.Elapsed.TotalMinutes:F1} min of PC time: {s.End}; {p.Say()}");
        if (s.End == BattleEnd.None && o.TryGetValue("--keep", out var keep)) { WarSave.Take(s, new SaveInfo("whole", "", default, 0, "", "")).Write(keep); Console.WriteLine($"saved to {keep} for the next leg"); }
        return s.End == BattleEnd.Lost && !lose ? 2 : 0;
    }

    public static string Clock(long tick) { var m = tick / 1200; return $"{m / 60}:{m % 60:D2}"; }

    /// <summary>The scripted player. Everything it decides comes from what a player sees: our buildings, stores, groups, found ore, known bugs, the Hive's place on the map.</summary>
    private sealed class Player
    {
        private readonly BattleSim _s; private readonly bool _lose; private readonly Vector2 _ship, _hive, _out, _side; private readonly float _apart;
        private readonly BuildingNow[] _b = new BuildingNow[2048]; private int _bn; private readonly GroupInfo[] _g = new GroupInfo[1024]; private int _gn; private readonly PatchNow[] _p = new PatchNow[4096]; private int _pn;
        private readonly KnownBugs[] _k = new KnownBugs[1024]; private int _kn; private readonly StoreNow[] _st = new StoreNow[16]; private readonly QueueNow[] _q = new QueueNow[64];
        private readonly Dictionary<string, string> _steps = []; private readonly List<string> _faults = []; private int _near = -1, _peak; private string _lastWhy = "";

        public Player(BattleSim s, bool lose)
        {
            _s = s; _lose = lose; s.Building(s.War.Ours, out var a); s.Building(s.War.Theirs, out var h); _ship = new(a.X, a.Z); _hive = new(h.X, h.Z); _apart = Vector2.Distance(_ship, _hive); _out = Vector2.Normalize(_hive - _ship); _side = new(-_out.Y, _out.X);
            // A war loaded from an earlier leg: what the player had decided shows in the war itself (depots far out are built only after an attack was held).
            _bn = _s.CopyBuildings(_b); if (s.War.Awake && Ours("depot").Any(d => Along(new(d.X, d.Z)) > 2000)) { _steps["attack held"] = "earlier leg"; _steps["attack comes"] = "earlier leg"; }
        }

        private int Kind(string name) => _s.BuildingKinds.First(k => k.Name == name).Number;
        private int MakeOf(Made m) => _s.Makes.First(x => x.Made == m && x.Side == Side.Humans).Number;
        private MakeInfo MakeInfoOf(string name) => _s.Makes.First(x => x.Name == name);
        private IEnumerable<BuildingNow> Ours(string name) { var k = Kind(name); for (var i = 0; i < _bn; i++) if (_b[i].Kind == k && _b[i].Side == Side.Humans && !_b[i].Ruin) yield return _b[i]; }
        private int Stock(Good g) { var st = new StockNow[16]; var n = _s.CopyStocks(Side.Humans, st); foreach (var x in st[..n]) if (x.Good == g) return x.Has; return 0; }
        private float Along(Vector2 at) => Vector2.Dot(at - _ship, _out);
        private void Step(string name, string what) { if (_steps.ContainsKey(name)) return; _steps[name] = Clock(_s.Tick); Console.WriteLine($"STEP {Clock(_s.Tick)} {name}: {what}"); }
        private void Fault(string what) { if (_faults.Contains(what)) return; _faults.Add(what); Console.WriteLine($"FAULT {Clock(_s.Tick)}: {what}"); }

        /// <summary>Put a building down as near to this place as the rules let. False: not now (no place, or not paid for yet).</summary>
        private bool Put(string name, Vector2 at, int group = -1, float reach = 300)
        {
            var kind = Kind(name); for (var r = 0f; r <= reach; r += 10) for (var a = 0; a < (r == 0 ? 1 : 16); a++)
            {
                var x = at.X + r * MathF.Cos(a * MathF.Tau / 16); var z = at.Y + r * MathF.Sin(a * MathF.Tau / 16); var order = new Order(OrderKind.Build, group, x, z, x + _out.X, z + _out.Y, What: kind); var g = _s.CanBuild(order);
                if (!g.Can) continue; if (!g.CanPay) { _lastWhy = $"{name}: not paid for yet"; return false; } _s.Give(order); Console.WriteLine($"  {Clock(_s.Tick)} build {name} at {x:F0},{z:F0} ({Along(new(x, z)) / 1000:F1} km out, {Vector2.Distance(new(x, z), _hive) / 1000:F1} km from the Hive)"); return true;
            }
            _lastWhy = $"{name}: no place near {at.X:F0},{at.Y:F0}"; return false;
        }

        private int Queued() => _s.CopyQueue(_s.War.Ours, _q);
        private bool Make(Made m) { var mk = _s.Makes.First(x => x.Made == m && x.Side == Side.Humans); if (mk.Why != "" || Queued() >= 3) return false; _s.Give(new Order(OrderKind.Make, _s.War.Ours, What: mk.Number)); return true; }
        private IEnumerable<GroupInfo> Groups(GroupKind k) { for (var i = 0; i < _gn; i++) if (_g[i].Side == Side.Humans && _g[i].Kind == k && _g[i].Able > 0) yield return _g[i]; }
        private PatchNow? Field(Good g, int skip = 0, float most = 9000) => _p[.._pn].Where(x => x.Found && x.Good == g && x.Left > 0 && Vector2.Distance(new(x.X, x.Z), _ship) < most).OrderBy(x => Vector2.Distance(new(x.X, x.Z), _ship)).Skip(skip).Cast<PatchNow?>().FirstOrDefault();
        private int MinesOn(Good g) { var n = 0; foreach (var m in Ours("mine")) foreach (var p in _p[.._pn]) if (p.Good == g && Vector2.Distance(new(p.X, p.Z), new(m.X, m.Z)) < p.Radius + 40) { n++; break; } return n; }

        public void Think()
        {
            _bn = _s.CopyBuildings(_b); _gn = _s.CopyGroups(_g); _pn = _s.CopyPatches(_p); _kn = _s.CopyKnownBugs(_k); var t = _s.Tick; var war = _s.War;
            if (_lose) { if (!war.Awake && t % 1200 == 0) WakeAtOnce(); return; }
            var squads = Groups(GroupKind.Squad).OrderBy(x => x.Number).ToList(); var eg = Groups(GroupKind.Engineers).FirstOrDefault(); var engineers = eg with { Number = eg.Able > 0 ? eg.Number : -1 };

            // 1. The base by the ship: mines on the nearest found iron and nitre, a works, a farm, a depot, a bank line where the bugs would come.
            if (MinesOn(Good.Iron) == 0 && Field(Good.Iron) is { } fe) Put("mine", new(fe.X, fe.Z), engineers.Number);
            if (MinesOn(Good.Nitre) == 0 && Field(Good.Nitre) is { } fn) Put("mine", new(fn.X, fn.Z), engineers.Number);
            if (!Ours("ammo_works").Any()) Put("ammo_works", _ship - _side * 80, engineers.Number);
            if (!Ours("farm").Any()) Put("farm", _ship + _side * 90 - _out * 40, engineers.Number);
            if (!Ours("depot").Any(d => Along(new(d.X, d.Z)) < 600)) Put("depot", _ship + _out * 220, engineers.Number);
            if (!_steps.ContainsKey("trench line") && Ours("depot").Any() && engineers.Number >= 0) { var a = _ship + _out * 300 - _side * 90; var b = _ship + _out * 300 + _side * 90; _s.Give(new Order(OrderKind.Build, engineers.Number, a.X, a.Y, b.X, b.Y, What: Kind("bank"))); Step("trench line", $"a bank line 180 m long, 300 m out, ordered to Engineers {engineers.Number}"); }
            var mines = Ours("mine").Count(); var works = Ours("ammo_works").Count(); var depots = Ours("depot").Count();
            if (mines >= 2 && works >= 1 && depots >= 1 && Ours("mine").Concat(Ours("ammo_works")).Concat(Ours("depot")).All(x => x.Built >= 1)) Step("base", $"{mines} mines, {works} ammunition works, {depots} depot standing");

            // 2. People and trucks, a few at a time. Workers for every crew, a truck for every two stores, squads up to 24 before the Hive is woken, 32 after.
            var crews = 0; for (var i = 0; i < _bn; i++) if (_b[i].Side == Side.Humans && !_b[i].Ruin) crews += _b[i].CrewFull;
            if (war.Workers < crews + 4 && war.Workers < 236) Make(Made.Worker);
            if (war.Trucks < Math.Min(60, 4 + 2 * (depots + works + mines))) Make(Made.Truck);
            if (squads.Count < (war.Awake ? 32 : 24) && Stock(Good.Food) > 60) Make(Made.Squad);
            if (Ours("farm").Count() < 1 + squads.Count / 12 && Ours("farm").All(f => f.Built >= 1)) Put("farm", _ship + _side * (90 + 30 * Ours("farm").Count()) - _out * 40, engineers.Number);

            // 3. Look round: three squads walk out 3, then 6 km, so fields are found (copper lies in the hills).
            for (var k = 0; k < 3 && k < squads.Count; k++)
            {
                var q = squads[k]; var dir = Vector2.Normalize(_out + _side * (k - 1) * 1.2f); var leg = Field(Good.Copper) is null || t < 72000 / 2 ? (t < 20 * 60 * 25 ? 3000 : 6000) : 0; var goal = leg == 0 ? _ship + _out * 400 : _ship + dir * leg;
                if (!war.Awake && t % 6000 == 100 && Vector2.Distance(new(q.ToX, q.ToZ), goal) > 50) _s.Give(new Order(OrderKind.Move, q.Number, goal.X, goal.Y));
            }
            if (Field(Good.Copper) is { } fc) { Step("copper found", $"copper {Vector2.Distance(new(fc.X, fc.Z), _ship) / 1000:F1} km from the ship"); if (MinesOn(Good.Copper) == 0) Put("mine", new(fc.X, fc.Z), engineers.Number); }

            // 4. Research, a gun works making howitzers, a second works for shells, more iron.
            var known = MakeInfoOf("artillery").Done || MakeInfoOf("artillery").Why == "Known"; if (known) Step("research", "artillery is known");
            if (!known && Queued() == 0 && MakeInfoOf("artillery").Why == "") _s.Give(new Order(OrderKind.Make, war.Ours, What: MakeInfoOf("artillery").Number));
            if (known && !Ours("gun_works").Any()) Put("gun_works", _ship + _side * 100 + _out * 40, engineers.Number);
            // The ship gets no iron while works nearer the mines want it all (ore goes to the nearest works first): a player stands the works still until the ship has iron to build with.
            var sn = _s.CopyStore(war.Ours, _st); var shipIron = _st[..sn].FirstOrDefault(x => x.Good == Good.Iron).Has; var starve = shipIron < 60; var fed = shipIron >= 200;
            if (starve) { foreach (var x in Ours("gun_works").Concat(Ours("ammo_works"))) if (x.Recipe >= 0) _s.Give(new Order(OrderKind.Switch, x.Number, What: -1)); _lastWhy = $"works stood still: the ship has {shipIron} iron"; Step("works stood still", $"the ship has {shipIron} iron to build with; the player stands every works still"); }
            if (!fed && !starve && Ours("ammo_works").Any(x => x.Recipe < 0)) { } else if (!starve)
            {
            var first = Ours("ammo_works").OrderBy(x => x.Number).FirstOrDefault(); if (first.Number > 0 && first.Recipe < 0) _s.Give(new Order(OrderKind.Switch, first.Number, What: _s.Recipes.First(r => r.Makes == Good.Rounds).Number));
            foreach (var gw in Ours("gun_works")) { var how = _s.Recipes.First(r => r.Makes == Good.Howitzer).Number; var truck = _s.Recipes.First(r => r.Shown == "Gun truck").Number; var want = Groups(GroupKind.Vehicle).Count() < 2 && Stock(Good.Howitzer) >= 2 ? truck : Stock(Good.Howitzer) + Ours("howitzer_pit").Count() < 10 ? how : -1; if (gw.Recipe != want && (want != truck || gw.Busy == 0)) _s.Give(new Order(OrderKind.Switch, gw.Number, What: want)); }
            if (Stock(Good.Howitzer) > 0) Step("howitzer", $"{Stock(Good.Howitzer)} howitzer(s) made and in store");
            if (Groups(GroupKind.Vehicle).Any()) Step("gun truck", "a gun truck made at the gun works");
            if (MinesOn(Good.Iron) < 1 + (known ? 2 : 0) && Field(Good.Iron, MinesOn(Good.Iron)) is { } fi) Put("mine", new(fi.X, fi.Z), engineers.Number);
            if (known && MinesOn(Good.Nitre) < 2 && Field(Good.Nitre, MinesOn(Good.Nitre)) is { } fn2) Put("mine", new(fn2.X, fn2.Z), engineers.Number);
            if (known && works < 3 && Ours("ammo_works").All(x => x.Built >= 1)) Put("ammo_works", _ship - _side * (80 + 40 * works), engineers.Number);
            var shells = _s.Recipes.First(r => r.Makes == Good.Shells).Number; var ws = Ours("ammo_works").OrderBy(x => x.Number).ToList(); for (var i = 1; i < ws.Count; i++) if (ws[i].Recipe != shells) _s.Give(new Order(OrderKind.Switch, ws[i].Number, What: shells));
            }

            // 5. Wake the Hive by shooting: once 20 squads stand at home and two howitzers wait, one squad walks to 1.5 km of the Hive and attacks what it finds there.
            if (!war.Awake && squads.Count >= 20 && Stock(Good.Howitzer) >= 2 && squads.Count > 3)
            {
                var q = squads[3]; var near = _hive - _out * 1500; var there = Vector2.Distance(new(q.X, q.Z), _hive) < 1700; if (!there && Vector2.Distance(new(q.ToX, q.ToZ), near) > 100) { _s.Give(new Order(OrderKind.Move, q.Number, near.X, near.Y)); Step("waker sent", $"squad {q.Number} sent to 1.5 km of the Hive"); }
                else if (there) { var bug = _k[.._kn].OrderBy(b => Vector2.Distance(new(b.X, b.Z), new(q.X, q.Z))).FirstOrDefault(); var at = _kn > 0 ? new Vector2(bug.X, bug.Z) : _hive; if (Vector2.Distance(new(q.ToX, q.ToZ), at) > 50) _s.Give(new Order(OrderKind.Attack, q.Number, at.X, at.Y)); }
            }
            if (war.Awake) Step("Hive awake", "the Hive is awake");

            // 6. After the attack has been held: depots every 2.5 km towards the Hive, the last 900 m from it; howitzer pits 650 m from it; a front group of squads and the gun trucks at the newest depot.
            if (!_steps.ContainsKey("attack held")) return;
            var chain = Ours("depot").Where(d => d.Built >= 1).Select(d => new Vector2(d.X, d.Z)).OrderBy(Along).ToList(); var front = chain.Count > 0 ? chain[^1] : _ship; var left = Vector2.Distance(front, _hive);
            if (Ours("depot").All(d => d.Built >= 1)) { if (left > 3400) Put("depot", front + _out * 2500, engineers.Number); else if (left > 1000) Put("depot", _hive - _out * 900, engineers.Number); else if (left > 820) Put("depot", _hive - _out * 760, engineers.Number, 60); }
            // Only the last depot is kept full: a depot in the middle kept full passes nothing on (found in this run, see the report).
            var lastDepot = Ours("depot").Where(d => d.Built >= 1).OrderBy(d => Along(new(d.X, d.Z))).LastOrDefault().Number;
            foreach (var d in Ours("depot")) if (d.Built >= 1) { var n = _s.CopyStore(d.Number, _st); var want = _st[..n].FirstOrDefault(x => x.Good == Good.Shells).Want; if (d.Number == lastDepot && left < 1000 && want < 150) _s.Give(new Order(OrderKind.Want, d.Number, What: 100)); else if (d.Number != lastDepot && want > 100) _s.Give(new Order(OrderKind.Want, d.Number, What: 50)); }
            if (left < 2000) Step("depot chain", $"a depot stands {left / 1000:F1} km from the Hive");
            var frontSquads = squads.Skip(4).Take(10).Concat(Groups(GroupKind.Vehicle)).ToList(); var stand = front - _out * 60;
            if (t % 1200 == 0) foreach (var q in frontSquads) if (Vector2.Distance(new(q.ToX, q.ToZ), stand) > 80) _s.Give(new Order(OrderKind.Attack, q.Number, stand.X + _side.X * (q.Number % 7 - 3) * 25, stand.Y + _side.Y * (q.Number % 7 - 3) * 25));
            if (left < 1000)
            {
                var pits = Ours("howitzer_pit").ToList(); if (pits.All(x => x.Built >= 1) && Stock(Good.Howitzer) > 0 && pits.Count < 8) Put("howitzer_pit", _hive - _out * 650 + _side * (pits.Count - 3.5f) * 16, engineers.Number, 60);
                if (pits.Any(x => x.Built >= 1)) Step("howitzer pit", $"{pits.Count(x => x.Built >= 1)} howitzer pit(s) 650 m from the Hive");
                var bat = _g[.._gn].FirstOrDefault(x => x.Side == Side.Humans && x.Kind == GroupKind.Howitzers && x.Able > 0);
                if (bat.Able > 0 && !_s.Firing(bat.Number).Busy && t % 600 == 0) { var fire = new Order(OrderKind.Fire, bat.Number, _hive.X, _hive.Y, _hive.X, _hive.Y, What: (int)FireSize.UntilTold); var guess = _s.Guess(fire); if (guess.Can) { _s.Give(fire); Step("firing", "the howitzers fire at the Hive until told"); } else if (guess.Why != _lastWhy) { _lastWhy = guess.Why; Console.WriteLine($"  {Clock(t)} howitzers can't fire: {guess.Why}"); } }
            }
        }

        /// <summary>The losing war: one squad walks at the Hive and attacks the first nest it finds. Nothing else is done.</summary>
        private void WakeAtOnce()
        {
            var q = Groups(GroupKind.Squad).OrderBy(x => x.Number).First(); var near = _hive - _out * 1500; if (Vector2.Distance(new(q.X, q.Z), _hive) > 1700) { if (Vector2.Distance(new(q.ToX, q.ToZ), near) > 100) { _s.Give(new Order(OrderKind.Move, q.Number, near.X, near.Y)); Step("waker sent", $"squad {q.Number}"); } return; }
            var at = _kn > 0 ? new Vector2(_k[0].X, _k[0].Z) : _hive; _s.Give(new Order(OrderKind.Attack, q.Number, at.X, at.Y));
        }

        /// <summary>The referee: things only a referee knows (bugs near the ship) decide what is written down, never what the player does.</summary>
        public void Watch()
        {
            var war = _s.War; if (!war.Awake) return; _gn = _s.CopyGroups(_g); var near = 0; for (var i = 0; i < _gn; i++) if (_g[i].Side == Side.Bugs && _g[i].Able > 0 && Vector2.Distance(new(_g[i].X, _g[i].Z), _ship) < 2500) near += _g[i].Able;
            if (near > 0 && _near <= 0) Step("attack comes", $"{near} bugs within 2.5 km of the ship"); _peak = Math.Max(_peak, near);
            if (_steps.ContainsKey("attack comes") && _peak >= 100 && near * 20 <= _peak && war.OursHealth > 0) Step("attack held", $"none left within 2.5 km; at most {_peak} were; ship at {war.OursHealth:F0} health");
            _near = near;
        }

        public string Say()
        {
            var war = _s.War; _gn = _s.CopyGroups(_g); _kn = _s.CopyKnownBugs(_k); var sq = Groups(GroupKind.Squad).OrderBy(x => x.Number).ToList(); var wk = sq.Count > 3 ? sq[3] : default; var waker = $"waker {wk.Number} {Vector2.Distance(new(wk.X, wk.Z), _hive) / 1000:F1} km from the Hive, going {Vector2.Distance(new(wk.ToX, wk.ToZ), _hive) / 1000:F1}, '{wk.Doing}', able {wk.Able}; known nests {_kn}"; _bn = _s.CopyBuildings(_b); var ln = new LineNow[512]; var lc = _s.CopyLines(ln); var dep = string.Join(" ", Ours("depot").OrderBy(d => Along(new(d.X, d.Z))).Select(d => { var n = _s.CopyStore(d.Number, _st); var r = _st[..n].FirstOrDefault(x => x.Good == Good.Rounds); var sh = _st[..n].FirstOrDefault(x => x.Good == Good.Shells); return $"{Along(new(d.X, d.Z)) / 1000:F1}km:{r.Has}+{r.Coming}/{sh.Has}+{sh.Coming}w{sh.Want}"; }));
            var lines = string.Join(" ", ln[..lc].Where(l => l.State != LineState.Quiet).Select(l => $"{l.From}>{l.To}:{l.State}{l.Trucks}{(l.Why == "" ? "" : "(" + l.Why + ")")}"));
            return $"{waker}; depots {dep}; lines {lines}; ship {war.OursHealth:F3}, Hive {war.TheirsHealth:F4}, awake {war.Awake}; soldiers {war.Soldiers}, engineers {war.Engineers}, workers {war.Workers}, trucks {war.Trucks} ({war.TrucksIdle} idle), bugs {war.Bugs}; iron {Stock(Good.Iron)}, copper {Stock(Good.Copper)}, nitre {Stock(Good.Nitre)}, food {Stock(Good.Food)}, rounds {Stock(Good.Rounds)}, shells {Stock(Good.Shells)}, howitzers {Stock(Good.Howitzer)}; buildings {_bn}; last: {_lastWhy}";
        }
    }
}
