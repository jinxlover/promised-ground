namespace Dirtside.Sim.Factory;

/// <summary>
/// The bugs' computer player: what the household wants next, and where it goes. It may only do what a person playing them can: propose a chamber, ask
/// for a trade. A proposal costs accord, which Beadles bring back by going about; stuff and work are the household's own.
/// </summary>
public sealed class Elders
{
    private readonly World _world; private readonly Household _h; private readonly Catalog _c; private readonly Map _m; private readonly double _x, _z; private int _salt, _sap;
    /// <summary>Why each chamber was wanted, what it waits for.</summary>
    public string Wants { get; private set; } = "";

    public Elders(World world, Household h)
    {
        _world = world; _h = h; _c = h.Cat; _m = h.Map; _x = _m.Wx(Site.HeartX); _z = _m.Wx(Site.HeartZ); _salt = _c.Item("Barrow salt"); _sap = _c.Item("Sap");
    }

    /// <summary>The first household walks in with what it can carry.</summary>
    public void Settle()
    {
        Place("name_wall", "they build it first", true); Place("larder", "keeps what they brought", true); Water(); Place("turning_place", "opens barrow earth for shell and salt", true); Seam("Barrow earth", true); Place("nursery", "raises the young", true); Place("moulting_hall", "where the young take a trade", true);
        Place("garden", "food: light, water and salt into sap", true); Place("garden", "food: light, water and salt into sap", true); Seam("Stone", true);
        var larder = _h.All("larder").First(); foreach (var (item, n) in _c.Amounts(_c.Bugs.GetProperty("brought"))) { larder.Put(item, n); _h.Ledger.Brought[item] += n; }
        var d = _world.DiceFor("arrival"); foreach (var p in _c.Bugs.GetProperty("first_household").EnumerateObject()) for (var i = 0; i < p.Value.GetInt32(); i++) { var a = d.Range(0, 6.28f); var r = larder.R + d.Range(2, 8); _h.Arrive(_h.TradeOf(p.Name).Index, larder, larder.X + MathF.Cos(a) * r, larder.Z + MathF.Sin(a) * r, false); }
    }
    private void Water()
    {
        // the nearest bank of the stream; if it is far, a spring nearer home
        var best = (D: double.MaxValue, X: 0.0, Z: 0.0); for (var z = 4; z < _m.N - 4; z += 2) for (var x = 4; x < _m.N / 2; x += 2) { if (!_m.Water[_m.At(x, z)]) continue; var d = Math.Abs(_m.Wx(x) - _x) + Math.Abs(_m.Wx(z) - _z); if (d < best.D) best = (d, _m.Wx(x), _m.Wx(z)); }
        if (best.D < 70) { Found("spring", best.X, best.Z + 6, "water from the stream", true); return; } Place("spring", "water wells up here", true);
    }

    public void Think() { if (_world.Tick % 200 != 111) return; Orders(); Propose(); }

    // ---- who is raised next ----
    private float Share(Trade t, float fighters) => t.Fights ? t.Share * fighters : t.Share * (1 - fighters) / 0.82f;
    public float FightersWanted => Math.Clamp(0.06f + 0.05f * _h.Day, 0.1f, 0.5f);
    private void Orders()
    {
        var halls = _h.All("moulting_hall").Where(c => c.Live).ToList(); if (halls.Count == 0) return; var waiting = halls.Sum(c => c.Orders.Count); if (waiting >= halls.Count * 8) return;
        Span<int> have = stackalloc int[_h.Trades.Length]; for (var i = 0; i < have.Length; i++) have[i] = _h.Count[i]; foreach (var c in halls) { foreach (var o in c.Orders) have[o]++; foreach (var q in c.Cocoons) have[q.Trade]++; }
        var total = 0; foreach (var n in have) total += n; long sap = 0; foreach (var c in _h.Chambers) sap += c.Has[_sap]; if (sap < _h.Living * 0.5f) { Wants = "food first"; return; }
        var size = total + 14; Trade? best = null; var most = 0f;
        foreach (var t in _h.Trades)
        {
            var share = Share(t, FightersWanted); if (share <= 0) continue; if (!CanMake(t)) continue; var lazy = _h.Idleness(t.Index); var target = share * size * (t.Fights ? 1 : Math.Clamp(1.35f - lazy * 1.6f, 0.35f, 1.35f)); if (t.Name == "Crucible") target = Math.Max(target, _h.All("hearth").Count(c => c.Live) * 3); if (t.Name == "Beadle") target = Math.Max(target, 1);
            var lack = (target - have[t.Index]) / Math.Max(1, target); if (lack > most && target >= have[t.Index] + 0.5f) { most = lack; best = t; }
        }
        if (best is null) return; halls.MinBy(c => c.Orders.Count)!.Orders.Add(best.Index); Wants = $"wants a {best.Name}";
    }
    /// <summary>Only what the household has, or digs and melts, can be asked for.</summary>
    private bool CanMake(Trade t)
    {
        foreach (var (item, n) in t.MadeOf) { long have = 0; foreach (var c in _h.Chambers) have += c.Has[item]; if (have >= n) continue; var name = _c.Items[item]; var from = name switch { "Iron slab" => "Iron ore", "Copper slab" => "Copper ore", "Heavy slab" => "Heavy ore", "Shell" => "Barrow earth", _ => name }; if (!_h.Chambers.Exists(c => c.Live && c.Ore > 0 && !c.Spent && _c.Items[c.Ore] == from)) return false; if (name.EndsWith("slab", StringComparison.Ordinal) && !_h.Chambers.Exists(c => c.Live && c.Is("hearth"))) return false; }
        return true;
    }

    // ---- what is dug and raised next ----
    private int N(string kind) => _h.Chambers.Count(c => c.Is(kind));
    private bool HasSeam(string ore) => _h.Chambers.Exists(c => c.Is("seam") && c.Ore == _c.Item(ore));
    private void Propose()
    {
        var open = _h.Chambers.Count(c => !c.Live); if (open >= 1 + _h.Living / 110 || _h.Accord < 0.35f) return; long sap = 0; foreach (var c in _h.Chambers) sap += c.Has[_sap]; var day = _h.Day; var living = _h.Living;
        float eaten = 0; foreach (var t in _h.Trades) eaten += _h.Count[t.Index] * t.Food; var gardens = N("garden"); var need = eaten * 1.15f + 70 + living * 0.25f; var gives = gardens * 64 * _h.GardenBonus;
        if (sap < living * 1.5f && gives < need * 1.5f || gives < need) { if (gardens < 24 && Do("garden", $"{living} to feed, {gives:F0} sap a day from {gardens}")) return; }
        if (!HasSeam("Iron ore") && Seam("Iron ore", false)) return; if (!HasSeam("Coal") && Seam("Coal", false)) return; if (N("hearth") == 0 && Do("hearth", "ore lies by the seam and nobody melts it")) return; if (N("cistern") == 0 && Do("cistern", "the gardens are far from water")) return;
        if (N("drum") == 0 && Do("drum", "more than one can talk over")) return; if (N("muster") == 0 && _h.Fighters > 6 && Do("muster", "the fighters have nowhere to lie")) return; if (N("gate") == 0 && day >= 2 && Do("gate", "the side the humans are on")) return; if (!HasSeam("Copper ore") && day >= 2 && Seam("Copper ore", false)) return;
        // Another of something that works comes only when those there are have hardly rested for a day, and what they give is short.
        var young = 0; foreach (var c in _h.Chambers) if (c.Live) young += c.Want[_c.Item("Pale young")] - c.Has[_c.Item("Pale young")];
        if (More("moulting_hall", 4, 0.72f, living > 60, "ranks of cocoons full", $"{_h.All("moulting_hall").Sum(c => c.Orders.Count)} trades asked for and waiting")) return; if (More("nursery", 4, 0.8f, young >= 4, "brood places full", $"the halls wait for {young} young")) return;
        if (N("larder") < 1 + living / 170 && Do("larder", "the walk for food has grown long")) return; float shell = _h.Need(_c.Item("Shell")), salt = _h.Need(_salt), iron = _h.Need(_c.Item("Iron slab")), copper = _h.Need(_c.Item("Copper slab"));
        if (More("turning_place", 4, 0.75f, Math.Max(shell, salt) > 0.45f, "at work", shell > salt ? $"shell is {100 * shell:F0}% short" : $"salt is {100 * salt:F0}% short")) return; if (More("hearth", 4, 0.75f, Math.Max(iron, copper) > 0.45f, "at work", iron > copper ? $"iron slabs are {100 * iron:F0}% short" : $"copper slabs are {100 * copper:F0}% short")) return;
        if (_h.Fighters > 6 && N("muster") < 1 + _h.Fighters / 60 && Do("muster", $"{_h.Fighters} fighters and room for {60 * N("muster")} to lie")) return; if (N("gate") < 2 && day >= 6 && Do("gate", "a second way in, watched")) return; if (N("cistern") < gardens / 7 && Do("cistern", "water for the outer gardens")) return;
    }
    private bool More(string kind, int most, float used, bool wanted, string how, string shortOf)
    {
        if (!wanted) return false; var n = 0; var use = 1f; var choked = 0f; foreach (var c in _h.Chambers) { if (!c.Is(kind)) continue; if (!c.Live || _world.Tick - c.Since < People.DaySeconds * World.Second * (n == 0 && kind is "moulting_hall" ? 0.4f : 1)) return false; n++; use = Math.Min(use, c.Use); choked = Math.Max(choked, c.Choked); }
        return n > 0 && n < most && use >= used && choked < 0.15f && Do(kind, $"{(n == 1 ? "the one there is" : $"each of the {n}")} had {100 * use:F0}% of the last day {how}, and {shortOf}");
    }
    private bool Do(string kind, string why) { if (!Place(kind, why, false)) return false; _h.Accord -= 0.22f; _h.Log.Add($"day {_h.Day} agreed: {kind}, because {why}"); return true; }
    private bool Seam(string ore, bool done)
    {
        var item = _c.Item(ore); Patch? best = null; var bd = double.MaxValue; foreach (var p in _m.Patches) { if (!p.Bugs || p.Item != item || p.Left < 500 || _h.Chambers.Exists(c => c.Patch == p)) continue; var d = Math.Pow(_m.Wx(p.X) - _x, 2) + Math.Pow(_m.Wx(p.Z) - _z, 2); if (d < bd) { bd = d; best = p; } }
        if (best is null) return false; _h.Found(_h.KindOf("seam"), _m.Wx(best.X + 0.5), _m.Wx(best.Z + 0.5), $"cuts {ore.ToLowerInvariant()}", best, done); if (!done) { _h.Accord -= 0.22f; _h.Log.Add($"day {_h.Day} agreed: a seam in the {ore.ToLowerInvariant()}"); } return true;
    }

    /// <summary>Who wants to be near whom. Positive draws, negative drives away; the sum of walks decides.</summary>
    private static (string Near, float Weight)[] Likes(string kind) => kind switch
    {
        "name_wall" => [("heart", 0.6f)], "larder" => [("heart", 1), ("larder", -0.9f)], "turning_place" => [("Barrow earth", 1), ("larder", 0.9f), ("turning_place", -0.4f)], "hearth" => [("Iron ore", 1), ("Coal", 1), ("larder", 0.8f), ("nursery", 0.3f), ("hearth", -0.2f)], "nursery" => [("larder", 1), ("hearth", 0.7f), ("moulting_hall", 0.6f)], "moulting_hall" => [("larder", 1), ("nursery", 0.8f), ("hearth", 0.3f)],
        "garden" => [("spring", 0.8f), ("cistern", 0.8f), ("larder", 0.5f), ("garden", 0.25f), ("hearth", -0.3f)], "cistern" => [("garden", 1), ("spring", 0.4f)], "drum" => [("heart", 1)], "spring" => [("heart", 0.6f), ("larder", -0.2f)], "muster" => [("gate", 1), ("east", 0.6f), ("larder", 0.2f)], "gate" => [("east", 1), ("gate", -0.5f)], _ => [("heart", 1)],
    };
    private bool Place(string kind, string why, bool done)
    {
        var k = _h.KindOf(kind); var likes = Likes(kind); var best = (S: double.MaxValue, X: 0.0, Z: 0.0); var d = _world.DiceFor(kind + _h.Chambers.Count);
        for (var i = 0; i < 1500; i++)
        {
            var r = 6 + Math.Sqrt(i / 1500.0) * 175; var a = i * 2.399963; double x = _x + Math.Cos(a) * r, z = _z + Math.Sin(a) * r; if (!Clear(k, x, z)) continue; var s = d.Unit() * 5.0;
            foreach (var (near, w) in likes)
            {
                double dist = 0; var n = 0; void Add(double px, double pz) { dist += Math.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z)); n++; } if (near == "heart") Add(_x, _z); else if (near == "east") Add(_x + 105, _z); else if (char.IsUpper(near[0])) { foreach (var p in _m.Patches) if (p.Bugs && p.Item == _c.Item(near)) Add(_m.Wx(p.X), _m.Wx(p.Z)); } else { var close = double.MaxValue; foreach (var c in _h.Chambers) if (c.Is(near)) close = Math.Min(close, Math.Sqrt((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z))); if (close < double.MaxValue) { dist = close; n = 1; } } if (n > 0) s += w * dist / n;
            }
            if (s < best.S) best = (s, x, z);
        }
        if (best.S == double.MaxValue) return false; Found(kind, best.X, best.Z, why, done); return true;
    }
    private void Found(string kind, double x, double z, string why, bool done) => _h.Found(_h.KindOf(kind), x, z, why, null, done);
    private bool Clear(ChamberKind k, double x, double z)
    {
        foreach (var c in _h.Chambers) { var gap = c.R + k.Radius + (k.Open && c.Kind.Open ? 4.5 : 9); if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < gap * gap) return false; } foreach (var p in _m.Patches) { var gap = p.Radius * Map.Tile + k.Radius + 5; if (Math.Pow(_m.Wx(p.X) - x, 2) + Math.Pow(_m.Wx(p.Z) - z, 2) < gap * gap) return false; }
        var r = k.Radius + 3; if (Math.Abs(x) + r > _m.HalfSize - 6 || Math.Abs(z) + r > _m.HalfSize - 6) return false; for (var a = 0; a < 8; a++) if (_m.Water[_m.At(_m.Tx(x + Math.Cos(a * 0.785) * r), _m.Tx(z + Math.Sin(a * 0.785) * r))]) return false; return true;
    }
    public string Line()
    {
        long sap = 0; foreach (var c in _h.Chambers) sap += c.Has[_sap]; var (came, there) = _h.Weight(); long S(long[] a, string n) => a[_c.Item(n)];
        return $"household: {_h.Living} living ({_h.Fighters} fighters), {_h.Chambers.Count(c => c.Live)} chambers and {_h.Chambers.Count(c => !c.Live)} begun, sap {sap}; " + string.Join(" ", _h.Trades.Where(t => _h.Count[t.Index] > 0).Select(t => $"{t.Name} {_h.Count[t.Index]}{(t.Fights ? "" : $"({100 * _h.Idleness(t.Index):F0}% idle)")}")) +
            $"; dug iron {S(_h.Ledger.Dug, "Iron ore")} earth {S(_h.Ledger.Dug, "Barrow earth")} coal {S(_h.Ledger.Dug, "Coal")} stone {S(_h.Ledger.Dug, "Stone")} copper {S(_h.Ledger.Dug, "Copper ore")}; slabs {S(_h.Ledger.Made, "Iron slab")}+{S(_h.Ledger.Made, "Copper slab")}; sap grown {S(_h.Ledger.Made, "Sap")} eaten {S(_h.Ledger.Eaten, "Sap")}; died old {_h.DiedOfAge} hungry {_h.DiedOfHunger}; weight came {came} there {there}; accord {_h.Accord:F2}";
    }
}
