namespace Dirtside.Sim.Battle;

// v0.2.1 (playable bugs; E:/Dirtside-data/v021-prep/00-design.md, track v021-bugsim): the bug player's war at a glance (IBugWar, SideView.cs). Read between steps, like IWar.
// No words: names, keys and codes only (the window words them through data/bug_names.json). Copies into the window's spans; nothing here allocates once the shells are worked out.
public sealed partial class BattleSim
{
    public string BugWhy => _bugWhy;

    public Cost PsybugCost => _d.BugPlayer.Psybug.Cost;
    /// <summary>v0.3.1 (contract): one Medbug (hive.json bugPlayer.chrism).</summary>
    public Cost ChrismCost => _d.BugPlayer.Chrism?.Cost ?? default;
    /// <summary>v0.3.1 (contract): bugs of a weak nest walking in to join h (v031-regroup); Medbugs with h and walking to it (v031-medbug).</summary>
    partial void JoiningCount(Household h, ref int joining);
    partial void ChrismCount(Household h, ref int with, ref int coming);

    /// <summary>Inside a circle: within the Hive's link of the standing Hive, or within the reach of any standing psy tower (as the link itself counts them, once a second).</summary>
    public bool InNestRange(float x, float z)
    {
        if (_w is not { } w) return true; if (!w.Hive.Ruin) { float dx = x - w.Hive.X, dz = z - w.Hive.Z, l = _d.Hive.Link; if (dx * dx + dz * dz < l * l) return true; }
        for (var k = 0; k < _towerN; k++) { float dx = x - _towerX[k], dz = z - _towerZ[k]; if (dx * dx + dz * dz < _towerR[k] * _towerR[k]) return true; }
        return false;
    }

    /// <summary>A nest of the Hive the bug player counts: its own (a place holds it), living, or away in a tunnel.</summary>
    private bool HiveNest(Household h) => h.Used > 0 && (h.Able > 0 || InTunnel(h.I) > 0) && (uint)h.I < (uint)_hive.PlaceOf.Length && _hive.PlaceOf[h.I] >= 0;

    public BugNow BugSummary
    {
        get
        {
            if (_w is not { } w || _hive.PlaceOf.Length == 0) return default; var m = _hive; int nests = 0, bugs = 0, psy = 0, coming = 0, cut = 0, wild = 0, bare = 0, places = 0, towers = 0;
            foreach (var h in _houses)
            {
                if (!HiveNest(h)) continue; nests++; bugs += h.Able; var with = PsybugsWith(h); psy += with; coming += ComingTo(h, Role.Beadle); var i = h.I;
                if (m.Wild[i]) wild++; else if (m.Cut[i] >= 0) cut++; if (!m.Wild[i] && with == 0 && !InNestRange(h.X, h.Z)) bare++;
            }
            foreach (var p in m.Places) if (p.State == HivePlace.Standing) places++;
            foreach (var s in w.Buildings) if (s.Side == Side.Bugs && s.Stands && KindOf(s).Does == Purpose.Tower) towers++;
            var all = _d.Hive.Lessons ?? []; var k = m.Learning; var part = (uint)k < (uint)all.Length ? LessonPart(k) : 0; var ship = false; ShipSeenByBugs(ref ship);
            var g0 = Infantry + _batteries.Length; // v0.3.1 (contract; v031-regroup): the last regroup, as group numbers
            var v = new BugNow(nests, bugs, psy, coming, cut, wild, bare, places, towers, m.Points, (uint)k < (uint)all.Length ? k : -1, part, ship, w.Hive.Known,
                m.Regroups, m.RegroupFrom >= 0 ? g0 + m.RegroupFrom : -1, m.RegroupTo1 >= 0 ? g0 + m.RegroupTo1 : -1, m.RegroupX, m.RegroupZ, Grown: m.WorksGrown, DeadHome: m.BodiesHome, Growing: m.Growing, TakeBack: Math.Clamp(Bp.TakeBack, 0, 1) /* v0.3.4 (v034-hive) */);
            GrowthSummary(ref v); return v; // v0.3.3 (contract; v033-ages): GrowNext, DeadNeed, GrowPart
        }
    }

    public int CopyNests(Span<NestNow> into)
    {
        if (_w is not { } w || _hive.PlaceOf.Length == 0) return 0; var m = _hive; var n = 0; var first = Infantry + _batteries.Length;
        foreach (var h in _houses)
        {
            if (n == into.Length) break; if (!HiveNest(h)) continue; var i = h.I; var k = m.PlaceOf[i]; var place = k == 0 ? w.Hive.Number : (uint)k < (uint)m.Places.Count && m.Places[k].Den is { } den ? den.Number : -1;
            var tunnel = 0; for (var b = h.First; b < h.First + h.Used; b++) { ref readonly var x = ref _b[b]; if (x.Role == Role.Bier && x.Able && !x.Riding && Errand(b) == ErrandNone && !BierBusy(b)) tunnel++; }
            int joining = 0, chrisms = 0, chrismsComing = 0; JoiningCount(h, ref joining); ChrismCount(h, ref chrisms, ref chrismsComing); // v0.3.1 (contract): v031-regroup, v031-medbug
            int lychs = 0, below = 0; LychCount(h, ref lychs, ref below); // v0.3.3 (contract; v033-pit)
            into[n++] = new NestNow(first + i, h.X, h.Z, h.Able, PsybugsWith(h), ComingTo(h, Role.Beadle), InNestRange(h.X, h.Z), m.Cut[i] >= 0 && !m.Wild[i], m.Wild[i], HeldByPlayer(i), place, m.Doing[i], tunnel, h.Seam,
                joining, chrisms, chrismsComing, lychs, below);
        }
        return n;
    }

    public int CopyPlaces(Span<PlaceNow> into)
    {
        if (_w is not { } w || _hive.PlaceOf.Length == 0) return 0; var m = _hive; var n = 0;
        for (var k = 0; k < m.Places.Count && n < into.Length; k++)
        {
            var p = m.Places[k]; var building = k == 0 ? w.Hive.Number : p.Den?.Number ?? -1;
            var gardens = (Num(p.Garden) >= 0 ? 1 : 0) + (Num(p.Garden2) >= 0 ? 1 : 0) + (Num(p.Garden3) >= 0 ? 1 : 0) + (Num(p.Garden4) >= 0 ? 1 : 0);
            into[n++] = new PlaceNow(building, p.X, p.Z, p.State, p.Bugs, p.Room, p.Nests, p.Field, Num(p.Pit), k == 0 ? -1 : Num(p.Tower), Num(p.Garden), Num(p.Garden2), Num(p.Warren), p.QueueN, p.AwakeAt >= 0,
                gardens, Math.Clamp(Bp.GardensMost, 0, 4), p.Warrens, p.WarrenRoom, Num(p.Feeler), Num(p.Cistern)); // v0.3.4 (v034-hive): gardens and their most, housing warrens and their room, Listening floor, Cistern
        }
        return n;
        static int Num(Structure? s) => s is { Ruin: false } ? s.Number : -1;
    }

    public int CopyLessons(Span<LessonNow> into)
    {
        if (_w is null) return 0; var all = _d.Hive.Lessons ?? []; var of = LessonOf(); var m = _hive; var n = 0;
        for (var k = 0; k < all.Length && n < into.Length; k++)
        {
            if (of[k] < 0) continue; var d = all[k]; var why = LessonWhy(k, out var short_); var known = (m.Known & 1UL << of[k]) != 0;
            into[n++] = new LessonNow(k, d.Name, d.Shown, Math.Max(0, d.Points), AfterOf(k), known, m.Learning == k, m.Learning == k ? LessonPart(k) : known ? 1 : 0, why, short_);
        }
        return n;
    }

    /// <summary>How far the picked lesson is, 0..1.</summary>
    private float LessonPart(int k)
    {
        var all = _d.Hive.Lessons ?? []; var of = LessonOf(); if ((uint)k >= (uint)all.Length || (uint)of[k] >= (uint)_hive.LearnAt.Length) return 0; var at = _hive.LearnAt[of[k]]; if (at < 0) return 0;
        return all[k].Settle <= 0 ? 1 : Math.Clamp((_tick - at) * Dt / all[k].Settle, 0, 1);
    }

    [Save.Made("worked out from the data when first asked")] private ShellPick[]? _shellPicks;

    /// <summary>The shells a new nest may be raised in: the distinct names of tactics.json household.seams, by their place in bodies.json "shells".</summary>
    public int CopyNestShells(Span<ShellPick> into)
    {
        if (_shellPicks is null)
        {
            var list = new List<ShellPick>(); foreach (var name in _d.Household.Seams) { var s = Array.FindIndex(_d.Shells, x => x.Name == name); if (s < 0 || list.Exists(p => p.Number == s)) continue; list.Add(new ShellPick(s, name, name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..])); }
            _shellPicks = list.ToArray();
        }
        var n = Math.Min(_shellPicks.Length, into.Length); _shellPicks.AsSpan(0, n).CopyTo(into); return n;
    }

    /// <summary>CopyQueue for the Hive or a colony's burrow: the nests waiting there, the head's part the nest's seconds since the place last raised one.</summary>
    private int CopyNestQueue(Structure s, Span<QueueNow> into)
    {
        var k = PlaceOfNests(s); if (k < 0) return 0; var p = _hive.Places[k]; var n = 0;
        for (var j = 0; j < p.QueueN && n < into.Length; j++)
        {
            var kind = (byte)Math.Clamp(p.Queue[j] / 1000, NestMixed, NestFlight); var nest = NestMakeOf(kind) ?? NestMake(); var make = nest is null ? -1 : Array.IndexOf(_d.Makes, nest); // v0.3.3 (contract): each entry its own make and kind
            into[n++] = new QueueNow(make, j == 0 && nest is not null ? Math.Clamp((_tick - p.LastRaise) * Dt / MathF.Max(0.1f, nest.Seconds), 0, 1) : 0, false, "", RaiseRepeats(p, p.Queue[j]), kind, (byte)Math.Clamp(p.Queue[j] % 1000, 0, 255)); /* v0.3.6 (v036-bughand, D25): its repeat and its shell */
        }
        return n;
    }
}
