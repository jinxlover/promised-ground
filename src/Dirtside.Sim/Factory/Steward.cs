using System.Text.Json;

namespace Dirtside.Sim.Factory;

/// <summary>
/// The human computer player. It may only do what a person can: place plans, choose studies, say how many of each job it wants, say what is kept where.
/// It follows its list of first steps, then widens whatever is busy all the time.
/// </summary>
public sealed class Steward
{
    private sealed record Step(string What, string Name, int N, string Needs) { public bool Done; }
    private readonly World _world; private readonly Works _w; private readonly Catalog _c; private readonly People _p; public readonly Blueprint Plans; private readonly JsonElement _plan; private readonly List<Step> _steps = []; private Dice _d;
    private readonly Dictionary<string, int> _town = []; private readonly HashSet<string> _known = []; private Study? _study; private readonly Dictionary<int, int> _paid = []; private int _stores, _ships, _houses; private long[] _wasWorked = new long[64], _wasTotal = new long[64], _wasDug = new long[64], _wasDigTime = new long[64];
    public readonly List<string> Log = []; public readonly List<string> Studied = [];
    public int Backlog { get; private set; }
    public string Studying => _study?.Name ?? "nothing";
    public int Packs { get; private set; }

    public Steward(World world, Works w, People p, Blueprint plans)
    {
        _world = world; _w = w; _c = w.Cat; _p = p; Plans = plans; p.Plans = plans; _plan = _c.Plan; _d = world.DiceFor("steward"); p.PackWanted = Want; p.PackUsed = Paid;
        foreach (var s in _plan.GetProperty("steps").EnumerateArray())
        {
            var needs = s.TryGetProperty("needs", out var q) ? q.GetString()! : ""; var n = s.TryGetProperty("n", out var k) ? k.GetInt32() : 1; var what = s.EnumerateObject().First().Name; _steps.Add(new Step(what, s.GetProperty(what).ValueKind == JsonValueKind.String ? s.GetProperty(what).GetString()! : "", n, needs));
        }
    }
    private void Say(string s) => Log.Add($"day {_p.Day} {(int)_p.Hour / 100:00}h {s}");

    /// <summary>The lander comes down with people and crates.</summary>
    public void Land()
    {
        var l = Plans.Lander(); var s = _w.Stores[_w.Things[l].Slot]; foreach (var (item, n) in _c.Amounts(_plan.GetProperty("kit"))) { s.Put(item, n); _w.Ledger.Brought[item] += n; }
        _p.Square(Plans.TownX + 20, Plans.TownZ + 7); var t = _w.Things[l]; for (var i = 0; i < _plan.GetProperty("landing_people").GetInt32(); i++) _p.Arrive(_w.Map.Wx(t.X + i % 10), _w.Map.Wx(t.Z + t.H + 1 + i / 10), Job.Builder);
        int px = Plans.X0 - 12, n2 = Plans.Z0 - 24; _p.Posts = [(px, n2), (px - 4, n2 + 16), (px - 6, n2 + 34), (px - 4, n2 + 52), (px, n2 + 70), (px + 8, n2 + 84)]; Jobs();
    }

    public void Think()
    {
        if (_world.Tick % 100 != 50) return; Stock(); Backlog = 0; foreach (var t in _w.Things) if (!t.Live && !t.Gone) Backlog++;
        Take(); if (_world.Tick % 1200 == 50) { Jobs(); _p.Count(); Ships(); Dead(); } if (_world.Tick % 3600 == 50) Widen();
    }

    // ---- what is kept where ----
    private void Stock()
    {
        for (; _stores < _w.Stores.Count; _stores++)
        {
            var s = _w.Stores[_stores]; var b = _w.Of(s.Thing); if (s.Only <= 0) continue; var name = _c.Items[s.Only]; if (_plan.GetProperty(b.Name == "shed" ? "shed_limits" : "chest_limits").TryGetProperty(name, out var l)) s.Limit = Math.Min(s.Cap, l.GetInt32());
        }
        foreach (var s in _w.Stores)
            switch (_w.Of(s.Thing).Does)
            {
                case Does.Mess: s.Want[I("Bread")] = Math.Min(400, _p.Living * 2 + 20); break;
                case Does.Study: if (Known("Copperwork")) s.Want[I("Works study")] = 30; s.Want[I("Field study")] = 40; break;
                case Does.Armoury: s.Want[I("Service rifle")] = 12; s.Want[I("Infantry kit")] = 12; s.Want[I("Service rounds")] = 40; s.Want[I("Grenade")] = 80; s.Want[I("Machine gun")] = 8; s.Want[I("Mortar tube")] = 6; break;
                case Does.Aid: s.Want[I("Dressing")] = 24; break;
            }
    }
    /// <summary>What the builders wait for: parts wanted on sites and not to be had anywhere.</summary>
    public string Waiting()
    {
        var lack = new SortedDictionary<int, int>(); for (var k = _p.FirstOpen; k < Math.Min(Plans.Order.Count, _p.FirstOpen + People.Window); k++) { var id = Plans.Order[k]; ref var t = ref _w.Things[id]; if (t.Live || t.Gone) continue; var c = _w.Of(id).Cost; for (var j = 0; j < c.Length; j++) lack[c[j].Item] = lack.GetValueOrDefault(c[j].Item) + c[j].Count - t.Got[j]; }
        return string.Join(", ", lack.Where(l => l.Value > 0).Select(l => { var have = 0; foreach (var s in _w.Stores) if (s.Want[l.Key] == 0) have += s.Has[l.Key]; return (l.Key, l.Value, have); }).Where(l => l.have < l.Value).Select(l => $"{_c.Items[l.Key]} {l.have}/{l.Value}"));
    }
    private int I(string n) => _c.Item(n);
    private bool Known(string study) => _known.Contains(study);

    // ---- what to build next ----
    private void Take()
    {
        if (Backlog > 130) return; var ahead = 0;
        foreach (var s in _steps)
        {
            if (s.Done) continue; if (s.Needs != "" && !Known(s.Needs)) continue;
            switch (s.What)
            {
                case "water": Plans.Water(); break; case "column": Plans.Extend(s.Name, s.N); break;
                case "mine": { var item = I(s.Name); while (Plans.MineCount(item) < s.N) if (!Plans.AddMine(item)) break; break; }
                case "town": while (_town.GetValueOrDefault(s.Name) < s.N) { if (!Plans.AddTown(s.Name)) break; _town[s.Name] = _town.GetValueOrDefault(s.Name) + 1; } break;
            }
            s.Done = true; Say($"{s.What} {s.Name} {s.N}"); if (++ahead >= 1) return;
        }
    }

    private readonly HashSet<int> _replaced = [];
    /// <summary>Whatever has worked without a pause since the last look is too small; whoever feeds it is asked first.</summary>
    private void Widen()
    {
        if (_wasWorked.Length < _w.Machines.Length) { Array.Resize(ref _wasWorked, _w.Machines.Length * 2); Array.Resize(ref _wasTotal, _w.Machines.Length * 2); }
        if (_wasDug.Length < _w.Extractors.Length) { Array.Resize(ref _wasDug, _w.Extractors.Length * 2); Array.Resize(ref _wasDigTime, _w.Extractors.Length * 2); }
        var busy = new Dictionary<int, (double Busy, double Hungry, int N)>(); var dig = new Dictionary<int, (double Busy, int N)>();
        for (var i = 0; i < _w.Machines.Length; i++)
        {
            ref var m = ref _w.Machines[i]; var total = m.Worked + m.Starved + m.Full + m.Dark; var dt = total - _wasTotal[i]; var dw = m.Worked - _wasWorked[i]; _wasTotal[i] = total; _wasWorked[i] = m.Worked; if (dt < 2000) continue;
            var k = busy.GetValueOrDefault(m.Recipe); busy[m.Recipe] = (k.Busy + (double)dw / dt, k.Hungry + (m.State == Doing.Starved ? 1 : 0), k.N + 1);
        }
        for (var i = 0; i < _w.Extractors.Length; i++)
        {
            ref var e = ref _w.Extractors[i]; var total = e.Worked + e.Blocked + e.Dark; var dt = total - _wasDigTime[i]; var dw = e.Worked - _wasDug[i]; _wasDigTime[i] = total; _wasDug[i] = e.Worked; if (dt < 2000) continue; var k = dig.GetValueOrDefault(e.Item); dig[e.Item] = (k.Busy + (double)dw / dt, k.N + 1);
        }
        // Fire and power come before everything else that waits.
        if (_w.PowerAsked > _w.PowerSupply * 0.85f && Urgent(() => Grow("power house", "power is short"))) return;
        for (var i = 0; i < _w.Extractors.Length; i++) { ref var e = ref _w.Extractors[i]; if (!e.Spent || !_replaced.Add(i)) continue; var item = e.Item; if (Urgent(() => Plans.AddMine(item))) { Say($"a new one for {_c.Items[item]}: the old spot is dug out"); return; } }
        var cold = 0; foreach (ref var m in _w.Machines) if (m.State == Doing.NoFuel) cold++; var coal = dig.GetValueOrDefault(I("Coal"));
        if ((cold > 0 || Started("power house") && _w.Engines.Length > 0 && Cold()) && coal.N > 0 && coal.N >= Plans.MineCount(I("Coal")) && coal.Busy / coal.N > 0.8 && Urgent(() => Plans.AddMine(I("Coal")))) { Say("another for Coal: fires are going out"); return; }
        if (Backlog > 170) return; var hands = _p.Living * 1.9; if (_w.Machines.Length + _w.Extractors.Length > hands) return;
        foreach (var (item, (b, n)) in dig.OrderByDescending(x => x.Value.Busy / x.Value.N))
        {
            if (b / n < 0.93 || !_plan.GetProperty("mines").TryGetProperty(_c.Items[item], out var most) || Plans.MineCount(item) >= most.GetInt32() || n < Plans.MineCount(item)) continue; if (!Hungry(item, busy)) continue;
            if (Urgent(() => Plans.AddMine(item))) { Say($"another for {_c.Items[item]}: never idle, and somebody waits for it"); return; }
        }
        foreach (var name in Plans.ColumnNames)
        {
            if (!Plans.Started(name)) continue; var slots = Plans.SlotNames(name); var built = Plans.SlotsBuilt(name); if (built >= slots.Length) { var more = "second " + name; if (Plans.ColumnNames.Contains(more) && Busy(slots[0]) && Urgent(() => Grow(more, $"the {name} is full"))) return; continue; }
            for (var k = built; k < Math.Min(slots.Length, built + 2); k++)   // two machines that hand to each other come together
            {
                var next = slots[k].TrimEnd('!'); if (!_c.HasRecipe(next) || !_w.Allowed[_c.Recipe(next).Index] || !Busy(next)) continue; var to = k + 1; if (Urgent(() => Grow(name, $"{next} is never idle", to))) return;
            }
        }
        bool Started(string c) => Plans.Started(c); bool Cold() { foreach (ref var e in _w.Engines) if (e.Fuel == 0) return true; return false; }
        bool Urgent(Func<bool> plan) { Plans.UrgentAt = _p.FirstOpen; var ok = plan(); Plans.UrgentAt = -1; return ok; }
        bool Busy(string recipe) => busy.TryGetValue(_c.Recipe(recipe).Index, out var k) && k.Busy / k.N > 0.9;
        bool Grow(string column, string why, int to = 0) { var n = Plans.SlotsBuilt(column); if (n >= Plans.Slots(column)) return false; foreach (var id in Plans.ThingsOf(column)) if (!_w.Things[id].Live && !_w.Things[id].Gone) return false; to = Math.Max(to, n + 1); Plans.Extend(column, to); Say($"{column} to {to}: {why}"); return true; }
    }
    private bool Hungry(int item, Dictionary<int, (double Busy, double Hungry, int N)> busy) { if (item == I("Coal")) return true; foreach (var (r, k) in busy) if (k.Hungry > 0 && _c.Recipes[r].In.Any(i => i.Item == item)) return true; return false; }

    // ---- who does what ----
    private readonly List<int> _machines = [], _pits = [], _fields = []; private readonly List<Person>[] _by = Enumerable.Range(0, 12).Select(_ => new List<Person>()).ToArray();
    private void Jobs()
    {
        _machines.Clear(); _pits.Clear(); _fields.Clear(); var study = false; var aid = false;
        for (var t = 0; t < _w.Count; t++) { if (!_w.Things[t].Live) continue; switch (_w.Of(t).Does) { case Does.Machine: if (_w.Allowed[_w.Machines[_w.Things[t].Slot].Recipe]) _machines.Add(t); break; case Does.Extractor: (_w.Of(t).Runs == "Field plot" ? _fields : _pits).Add(t); break; case Does.Study: study = true; break; case Does.Aid: aid = true; break; } }
        _machines.Sort((a, b) => _w.Things[a].Group != _w.Things[b].Group ? _w.Things[a].X.CompareTo(_w.Things[b].X) : a.CompareTo(b));
        Span<int> want = stackalloc int[12]; want.Clear(); var left = _p.Living; void Ask(Span<int> w, Job j, int n) { n = Math.Clamp(n, 0, left); w[(int)j] = n; left -= n; }
        int packs = 0; foreach (var s in _w.Stores) packs += s.Has[I("Field study")] + s.Has[I("Works study")]; var armed = 0; foreach (var q in _p.All) if (!q.Dead && q.Rifle) armed++; var rifles = 0; foreach (var s in _w.Stores) rifles += s.Has[I("Service rifle")];
        var share = 0f; foreach (var e in _plan.GetProperty("soldiers_wanted").EnumerateArray()) if (_p.Day >= e[0].GetInt32()) share = e[1].GetSingle();
        Ask(want, Job.Builder, Backlog > 80 ? Math.Max(8, _p.Living / 4) : Backlog > 10 ? Math.Max(6, _p.Living / 6) : 4); Ask(want, Job.FieldHand, (_fields.Count + 2) / 3); Ask(want, Job.Miner, (_pits.Count + 2) / 3);
        if (study) Ask(want, Job.Researcher, packs > 60 ? 3 : packs > 0 ? 2 : 1); if (aid) Ask(want, Job.Medic, 1); Ask(want, Job.Unassigned, _p.Living / 20 + 1); Ask(want, Job.Soldier, (int)Math.Min(_p.Living * share, armed + rifles));
        Ask(want, Job.Minder, (_machines.Count + 2) / 3); want[(int)Job.Builder] += left;
        foreach (var l in _by) l.Clear(); foreach (var q in _p.All) if (!q.Dead) _by[(int)q.Job].Add(q);
        for (var j = 0; j < 12; j++) while (_by[j].Count > want[j]) { var to = 0; while (to < 12 && _by[to].Count >= want[to]) to++; if (to == 12) break; var q = _by[j][^1]; if (j == (int)Job.Soldier) q = _by[j].Find(s => !s.Rifle) ?? q; _by[j].Remove(q); _p.SetJob(q, (Job)to); _by[to].Add(q); }
        Share(_by[(int)Job.Minder], _machines); Share(_by[(int)Job.Miner], _pits); Share(_by[(int)Job.FieldHand], _fields); var n = 0; foreach (var q in _by[(int)Job.Soldier]) q.NightWatch = n++ % 3 == _p.Day % 3;
    }
    private static void Share(List<Person> who, List<int> what) { for (var i = 0; i < who.Count; i++) for (var k = 0; k < 3; k++) who[i].Tends[k] = i * 3 + k < what.Count ? what[i * 3 + k] : -1; }

    // ---- ships, houses, graves ----
    private void Ships()
    {
        var day = _p.Day; var houses = 0; for (var t = 0; t < _w.Count; t++) if (_w.Things[t].Live && _w.Of(t).Does == Does.House) houses++; if (houses != _houses) { _houses = houses; _p.MoveHouse(); }
        if (day < 4 + _ships * 3 || _p.Hour < 400) return; var bread = 0; foreach (var s in _w.Stores) bread += s.Has[I("Bread")]; var free = _w.Beds - _p.Living; if (free < 6 || bread < _p.Living * 2) return;
        var n = Math.Min(free, 10 + _d.Below(5)); for (var i = 0; i < n; i++) _p.Arrive(_w.Map.Wx(Plans.TownX - 6 + i % 5), _w.Map.Wx(Plans.TownZ + 10 + i / 5), Job.Unassigned); _ships++; Say($"a ship lands {n} people"); _p.MoveHouse(); Jobs();
        _world.Say(HappeningKind.Horn, _w.Map.Wx(Plans.TownX - 4), _w.Map.Wx(Plans.TownZ + 10));
        if (free - n < 14) { Plans.AddTown("house"); Plans.AddTown("house"); }
    }
    private int _graves;
    private readonly Dictionary<Person, int> _graveOf = [];
    private void Dead()
    {
        foreach (var q in _p.All)
        {
            if (!q.Dead || q.Buried) continue; if (!_graveOf.TryGetValue(q, out var g)) { g = Plans.Grave(_graves++); if (g >= 0) _graveOf[q] = g; continue; }
            if (_w.Things[g].Live) { q.Buried = true; _world.Bodies.Remove(q.Body); Say($"{q.Name} is buried"); }
        }
    }

    // ---- study ----
    private int Want()
    {
        if (_study is null)
        {
            foreach (var n in _plan.GetProperty("studies").EnumerateArray()) { var s = _c.Studies.Find(x => x.Name == n.GetString()); if (s is null || Known(s.Name) || !s.Needs.All(Known)) continue; _study = s; _paid.Clear(); Say($"study {s.Name}"); break; }
            if (_study is null) { foreach (var s in _c.Studies) if (!Known(s.Name) && s.Needs.All(Known) && s.Cost.All(c => c.Item == I("Field study") || c.Item == I("Works study"))) { _study = s; _paid.Clear(); Say($"study {s.Name}"); break; } }
            if (_study is null) return 0;
        }
        foreach (var (item, n) in _study.Cost) if (_paid.GetValueOrDefault(item) < n) return item; return 0;
    }
    private void Paid(int item)
    {
        if (_study is null) return; Packs++; _paid[item] = _paid.GetValueOrDefault(item) + 1; if (_study.Cost.Any(c => _paid.GetValueOrDefault(c.Item) < c.Count)) return;
        _known.Add(_study.Name); Studied.Add(_study.Name); foreach (var u in _study.Unlocks) if (_c.HasRecipe(u)) _w.Allowed[_c.Recipe(u).Index] = true; Say($"learned {_study.Name}"); _world.Say(HappeningKind.Research, _w.Map.Wx(Plans.TownX + 50), _w.Map.Wx(Plans.TownZ)); _study = null;
    }
}
