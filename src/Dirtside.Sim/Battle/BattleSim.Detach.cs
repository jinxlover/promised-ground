namespace Dirtside.Sim.Battle;

// Build 5 (C0, critic C1; item 24). OWNER: the select track (wave 1).
// Ctrl+number on loose men, and any order given to loose men: one Detach order a man (Group: his body Id, What: the number, 0: none), then one with Group -1 to end it. The men
// split off as a new squad: copied in order into the places of a free squad slot (his job, kit, rank and ammunition travel on the man), their old places left as nobody.
// More than a squad's places: several squads, joined as one band. Riflemen, Engineers and Medics never share a squad (the trade belongs to the squad): a squad (or band) for each. CopyMade then
// lists the new squads as the player sees them (a band by its head); DetachWhy says why men were left out. Only in a war: a plain battle has no free squad slots.
// Nobody is made and nothing is paid: it only uses squad slots. Small squads are never topped up (item 25): they grow through medics and hospitals, or by joining.
public sealed partial class BattleSim
{
    [Save.Made("the answer to the last Detach, read by the hands in the same frame")] private string _detachWhy = "";
    /// <summary>The men named by the Detach orders of this tick (body Ids), until the order that ends it.</summary>
    [Save.Made("the men of a Detach being given between two steps; empty once it ends")] private readonly int[] _detachMen = new int[256];
    [Save.Made("how many men a Detach has been given so far, and on which tick")] private int _detachN, _detachAt = -1;
    /// <summary>The squads the last Detach made, as the player sees them (a band by its head).</summary>
    [Save.Made("the answer to the last Detach, read by the hands in the same frame")] private readonly int[] _made = new int[32];
    [Save.Made("how many squads the last Detach made")] private int _madeN;
    /// <summary>Scratch while moving men: their places, by trade (TradeTurn).</summary>
    [Save.Made("scratch of one Detach, empty between steps")] private readonly int[] _detachTake = new int[256], _detachSort = new int[256];

    /// <summary>One Detach order (Battle/BattleSim.Orders.cs passes it here before anything else, in battles and wars alike).</summary>
    private void DetachOrder(in Dirtside.Sim.Order o)
    {
        if (o.Group >= 0) { if (_detachAt != _tick) { _detachN = 0; _detachAt = _tick; } if (_detachN < _detachMen.Length) _detachMen[_detachN++] = o.Group; return; }
        var n = _detachAt == _tick ? _detachN : 0; _detachN = 0; _detachAt = -1; _detachWhy = Detach(_detachMen.AsSpan(0, n), o.What);
    }

    public string DetachWhy => _detachWhy;
    public int CopyMade(Span<int> into) { var n = Math.Min(_madeN, into.Length); _made.AsSpan(0, n).CopyTo(into); return n; }

    /// <summary>Why this man can't be split off now, or null when he can.</summary>
    private string? CantDetach(int i)
    {
        ref var b = ref _b[i]; if (b.Side != Side.Humans || b.Group >= Infantry || _squads[b.Group].Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics)) return "Only soldiers, Engineers and Medics can be split off";
        if (!b.Able || b.Asleep || b.Carrier >= 0) return "The fallen stay where they are";
        if (b.Killer != 0 || b.Move != 0 || b.KnockUntil > _tick || b.Air > 0 || b.VY != 0) return "The fallen stay where they are"; // v0.3.1 (join review): held by a bug, knocked flat or thrown: the kill moves and the thrown list know him by his place
        if (b.Broken) return "He is running";
        if (b.Within >= 0 || b.Riding || InBuilding(b) || b.Where == 4 || _squads[b.Group].Carried) return "Get them out first"; // a bunker, a truck, a hospital ward or bed
        if (b.Carries >= 0) return "He is carrying a man";
        if (i == _steerI) return "The man you drive stays with his squad";
        return null;
    }

    /// <summary>Splits these men (body Ids) off as new squads. The number is the hands' Ctrl number (0: none); the rules don't keep it. Why men were left out or all was refused,
    /// or "" when everybody went. Nothing moves when there is no room for every new squad. One thread, between steps.</summary>
    internal string Detach(ReadOnlySpan<int> men, int number)
    {
        _madeN = 0; if (_w is null) return "Only in a war"; if (men.Length == 0) return "Nobody to split off";
        string? why = null; var n = 0; var most = Math.Min(_detachTake.Length, Math.Max(1, _d.Detach.MostMen));
        foreach (var id in men)
        {
            var i = SlotOf(id); if (i < 0) continue; if (CantDetach(i) is { } no) { why ??= no; continue; }
            var twice = false; for (var k = 0; k < n; k++) twice |= _detachTake[k] == i; if (twice) continue; if (n == most) { why ??= $"{most} men at most at once"; break; } _detachTake[n++] = i;
        }
        if (n == 0) return why ?? "Nobody to split off";
        // A whole squad (every man still standing in it) on its own, in no band: it isn't copied, it simply is the squad.
        var first = _squads[_b[_detachTake[0]].Group]; var one = true; for (var k = 1; k < n; k++) one &= _b[_detachTake[k]].Group == first.I;
        if (one && first.Band < 0 && Standing(first) == n) { _made[_madeN++] = first.I; return why ?? ""; }
        // Riflemen first, then Engineers, then Medics, each in the order given: one or more squads each.
        int at = 0, need = 0, size = Math.Max(1, _d.Squads.Size); Span<int> many = stackalloc int[Trades];
        for (var turn = 0; turn < Trades; turn++) { var from = at; for (var k = 0; k < n; k++) if (TradeTurn(_squads[_b[_detachTake[k]].Group].Trade) == turn) _detachSort[at++] = _detachTake[k]; many[turn] = at - from; need += (many[turn] + size - 1) / size; }
        if (FreeSquads(need) < need) return "No room for another squad";
        at = 0; for (var turn = 0; turn < Trades; turn++) { if (many[turn] > 0) Muster(_detachSort.AsSpan(at, many[turn]), size); at += many[turn]; }
        return why ?? "";
    }
    /// <summary>The trades whose men can be split off (CantDetach), and the turn each takes: a squad is of one trade.</summary>
    private const int Trades = 3;
    private static int TradeTurn(Trade t) => t switch { Trade.Soldiers => 0, Trade.Engineers => 1, _ => 2 };

    /// <summary>How many squad slots are free, counting no further than enough.</summary>
    private int FreeSquads(int enough) { var n = 0; for (var k = 0; k < Infantry && n < enough; k++) { var q = _squads[k]; if (q.Spare && q.Used == 0 || Empty(q.First, q.Count)) n++; } return n; }

    /// <summary>Men of one trade into new squads of at most size, joined as a band when more than one. The new squads go into <see cref="_made"/> (a band once, by its head).</summary>
    private void Muster(ReadOnlySpan<int> men, int size)
    {
        // v0.1.2 (squads W4): a band never passes squads.most men; past it the next squad heads a band of its own.
        Span<bool> took = stackalloc bool[Infantry]; took.Clear(); foreach (var m in men) if (RealLead(_squads[_b[m].Group]) == m) took[_b[m].Group] = true; // v0.3.9 (v039-chain): squads that lose their sergeant to this split
        var head = -1; var inBand = 0; for (var from = 0; from < men.Length;)
        {
            var k = FreeSquad(); if (k < 0) return; var q = _squads[k]; var take = men.Slice(from, Math.Min(Math.Min(Math.Min(size, q.Count), MostInSquad), men.Length - from)); if (take.IsEmpty) return; from += take.Length; NewSquad(q, _squads[_b[take[0]].Group], take); q.Split = true; // v0.3.9 (v039-chain): split off by hand, it doesn't join up again by itself; nor does a squad whose sergeant was taken
            foreach (var m in take) if (_b[m].Group is var g && took[g] && RealLead(_squads[g]) < 0) _squads[g].Split = true;
            if (head >= 0 && inBand + take.Length > MostInSquad) head = -1;
            if (head < 0) { head = k; inBand = take.Length; if (_madeN < _made.Length) _made[_madeN++] = k; } else { q.Band = head; _squads[head].Band = head; inBand += take.Length; }
        }
    }

    /// <summary>A free squad slot takes these men: what the squad was told to keep (hold fire, Hold, formation) comes from the squad of the first of them; it starts standing (Stop),
    /// under the player's hand (taken from the AI commander), in no band, with no orders waiting. Each man is copied into the next place and his old place is left as nobody.</summary>
    private void NewSquad(Squad q, Squad from, ReadOnlySpan<int> men)
    {
        LeaveBand(q); q.Trade = from.Trade; q.Team = TeamNumber(q.Trade); /* owed-rules review: men split off a team are a new team, with the next number */ q.HoldFire = from.HoldFire; q.Holds = from.Holds; q.Shape = from.Shape; q.Sure = from.Sure; q.Arc = from.Arc; q.RearX = from.RearX; q.RearZ = from.RearZ; q.FleeX = from.FleeX; q.FleeZ = from.FleeZ; q.Nerve = from.Nerve;
        q.Player = true; q.Aide = 0; q.Band = -1; q.Kills = 0; q.Site = -1; q.SiteAt = -1; q.Way = 0; q.Fetcher = -1; q.Truck = -1; q.Enter = -1; q.Follows = -1; q.Face = float.NaN; q.Patrols = q.Suspended = q.Forced = q.Away = q.Quick = q.Led = false;
        q.QueueN = 0; Array.Clear(q.QHas); Array.Fill(q.PendAt, -1); q.Hand = q.Trade == Trade.Engineers ? 1 : 0; q.Heaped = 0; q.HeapWork = 0; q.JoinWay = 0; q.Wall = -1; q.Officer = -1; q.OfficerId = 0; q.Lookout = q.Anchor = -1; q.AnchorX = q.AnchorZ = float.NaN;
        q.SeenN = q.ReportN = q.ToldN = 0; q.Near = q.Inside = q.Heard = q.Crowd = 0; q.Opened = -1000; q.OwnAt = -1; q.CoverSeen = 0; q.IdleSince = q.Since = q.Quiet = _tick; q.Order = q.Before = Order.Hold; q.Spare = true; q.Used = men.Length; q.Able = q.Fit = men.Length; q.Ammo = from.Ammo; Fresh039(q); Fresh0310(q); FreshMind(q);
        float x = 0, z = 0; for (var j = 0; j < men.Length; j++)
        {
            var src = men[j]; var dst = q.First + j; var old = _squads[_b[src].Group]; CareMoves(src, dst); /* v0.3.9 (fix-men): a medic on his way lets his job go */ old.MovedOut++; ref var b = ref _b[dst];
            b = _b[src]; b.Id = NewId(dst); InvMoved(src, dst); MovedBody0310(src, dst); /* v0.3.10 (contract) */ /* v0.1.2 (sergeant W5): his kit goes with him */ b.Group = q.I; b.Slot = j; b.Target = -1; b.GoX = b.X; b.GoZ = b.Z; _s[dst] = _s[src]; _s[dst].Group = q.I; _aside[dst] = _aside[src];
            if (b.Born == 0) b.Born = _b[src].Id; Shifted(_b[src].Id, b.Id); // v0.3.1 (v031-regroup): he keeps his first number for the picture, which follows him to his new place
            _task[dst] = new Task { Duty = Duty.Hold, X = b.X, Z = b.Z, Node = -1, Other = -1 }; var node = b.InTrench ? _g.NodeOn(b.X, b.Z) : Footing.Nowhere;
            q.PostX[j] = b.X; q.PostZ[j] = b.Z; q.PostNode[j] = node == Footing.Nowhere ? -1 : node; q.PostYaw[j] = b.Yaw; x += b.X; z += b.Z;
            if (old.Officer == src) { q.Officer = dst; q.OfficerId = b.Id; old.Officer = -1; } // the officer goes with his men
            if (old.Fetcher == src) old.Fetcher = -1; if (old.Lookout == src) old.Lookout = -1; if (old.Anchor == src) old.Anchor = -1;
            _b[src] = Nobody(_b[src].Id, old.I, _b[src].Slot, Side.Humans); _s[src].Alive = false; _s[src].Gone = true; _hashCell[src] = -1; _aside[src] = 0; _task[src] = new Task { Node = -1, Other = -1 };
            if (old.Leader == src || old.OldLeader == src) { var lead = old.First; for (var i = old.First; i < old.First + old.Count; i++) if (_b[i].Able) { lead = i; break; } old.Leader = old.OldLeader = lead; }
        }
        q.X = q.GoX = x / men.Length; q.Z = q.GoZ = z / men.Length; q.Leader = q.OldLeader = q.First; SergeantOrder(q, q.X, q.Z, false); // v0.1.2 (sergeant W5): a new squad, a new plan
    }

    // ---- v0.3.1 (plan 05 L6, the owner's Q4): remnants of one or two men join the nearest squad of their kind, by themselves, after a fall back of their own.

    /// <summary>By squad: it fell back by itself and has arrived (Bounds), so a remnant may now join another (one thread, once a second).</summary>
    [Save.Made("v0.3.1: a load forgets it, harmless")] private bool[] _mergeWant = [];
    private void WantMerge(Squad q) { if ((uint)q.I < (uint)_mergeWant.Length) _mergeWant[q.I] = true; }

    /// <summary>Once a second, one thread: a player's squad of squads.mergeBelow able men or fewer that has just fallen back by itself joins the nearest squad of the same trade with room
    /// within squads.mergeReach (not in a band, a truck or a bunker; the owner's squads only, never the AI commander's or the computer player's). Its men move into that squad's free places: the squad is one squad, not a band.</summary>
    private void Remnants()
    {
        if (_w is null) return; if (_mergeWant.Length != Infantry) { _mergeWant = new bool[Infantry]; return; } var s = _d.Squads;
        for (var k = 0; k < Infantry; k++)
        {
            if (!_mergeWant[k]) continue; _mergeWant[k] = false; var q = _squads[k]; var able = Standing(q);
            if (able == 0 || able > Math.Max(0, s.MergeBelow) || !q.Player || q.Aide != 0 || q.Band >= 0 || q.Carried || WaitsForLift(q) /* v0310-fix-lift */ || q.Enter >= 0 || q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics) || _steerI >= 0 && q.I == _steerGroup) continue;
            Squad? into = null; var bd = s.MergeReach * s.MergeReach;
            for (var o = 0; o < Infantry; o++)
            {
                var r = _squads[o]; if (o == k || r.Trade != q.Trade || !r.Player || r.Aide != 0 || r.Band >= 0 || r.Carried || WaitsForLift(r) || r.Enter >= 0 || Standing(r) == 0 || r.Forced || _steerI >= 0 && o == _steerGroup) continue;
                var d = (r.X - q.X) * (r.X - q.X) + (r.Z - q.Z) * (r.Z - q.Z); if (d >= bd || FreePlaces(r) < able || Standing(r) + able > MostInSquad) continue; bd = d; into = r;
            }
            if (into is null) continue; var n = 0; for (var i = q.First; i < q.First + q.Count && n < _detachTake.Length; i++) if (_b[i].Able && CantDetach(i) is null) _detachTake[n++] = i;
            if (n == 0) continue; MergeInto(into, _detachTake.AsSpan(0, n)); MenMerged(q, into); /* v0.3.9 (contract; v039-orders) */ Log(into.I, true, Side.Humans, Choice.Regroup, Why.Losses, into.X, into.Z, q.I);
        }
    }
    /// <summary>Places of a squad nobody holds (never had a man, or his body is gone).</summary>
    private int FreePlaces(Squad r) { var n = 0; for (var i = r.First; i < r.First + r.Count; i++) if (_b[i].Gone && _b[i].Act == Act.Dead) n++; return n; }

    /// <summary>These men (places) move into the free places of squad into, each copied as Detach copies a man (his job, kit, rank and ammunition travel with him), his old place left
    /// as nobody; the picture keeps him by his first number (Body.Born, NoteMoved).</summary>
    private void MergeInto(Squad into, ReadOnlySpan<int> men)
    {
        var j = 0; foreach (var src in men)
        {
            while (j < into.Count && !(_b[into.First + j].Gone && _b[into.First + j].Act == Act.Dead)) j++; if (j >= into.Count) break; var dst = into.First + j; var old = _squads[_b[src].Group]; var was = _b[src].Id; CareMoves(src, dst); /* v0.3.9 (fix-men), as in NewSquad */ old.MovedOut++;
            ref var b = ref _b[dst]; b = _b[src]; b.Born = _b[src].Born != 0 ? _b[src].Born : was; b.Id = NewId(dst); InvMoved(src, dst); MovedBody0310(src, dst); /* v0.3.10 (contract) */ b.Group = into.I; b.Slot = j; b.Target = -1; b.GoX = b.X; b.GoZ = b.Z; _s[dst] = _s[src]; _s[dst].Group = into.I; _aside[dst] = _aside[src];
            _task[dst] = new Task { Duty = Duty.Hold, X = b.X, Z = b.Z, Node = -1, Other = -1 }; var node = b.InTrench ? _g.NodeOn(b.X, b.Z) : Footing.Nowhere;
            into.PostX[j] = b.X; into.PostZ[j] = b.Z; into.PostNode[j] = node == Footing.Nowhere ? -1 : node; into.PostYaw[j] = float.NaN; into.PlanSector[j] = 0; into.PlanTarget[j] = -1;
            if (old.Officer == src) { old.Officer = -1; if (!HasOfficer(into)) { into.Officer = dst; into.OfficerId = b.Id; } } /* the officer keeps his post in the squad he joins, as in NewSquad */ if (old.Fetcher == src) old.Fetcher = -1; if (old.Lookout == src) old.Lookout = -1; if (old.Anchor == src) old.Anchor = -1;
            _b[src] = Nobody(was, old.I, _b[src].Slot, Side.Humans); _s[src].Alive = false; _s[src].Gone = true; _hashCell[src] = -1; _aside[src] = 0; _task[src] = new Task { Node = -1, Other = -1 };
            if (old.Leader == src || old.OldLeader == src) { var lead = old.First; for (var i = old.First; i < old.First + old.Count; i++) if (_b[i].Able) { lead = i; break; } old.Leader = old.OldLeader = lead; }
            if (into.Spare && j >= into.Used) into.Used = j + 1; else if (into.MovedOut > 0) into.MovedOut--; /* a place that had a man is filled again */ Shifted(was, b.Id); /* v0.3.1 (join review): Shifted, not NoteMoved alone, so this PC's own picture (TakeMoved) keeps him too */ j++;
        }
        into.PlanSettled = false; PostsFresh(into); // the sergeant settles the newcomers into the squad's ground
    }

    /// <summary>One man as his profile card shows him (item 24), by body Id.</summary>
    public bool CopyMan(int body, out ManInfo man)
    {
        man = default; var i = SlotOf(body); if (i < 0) return false; ref var b = ref _b[i]; if (b.Gone || b.Side != Side.Humans) return false;
        float toNext = 0; var steps = _d.Veterancy.Levels; if (steps is not null && b.Level < steps.Length) { float from = b.Level == 0 ? 0 : steps[b.Level - 1].Xp, to = steps[b.Level].Xp; toNext = to > from ? Math.Clamp((b.Xp - from) / (to - from), 0, 1) : 0; }
        var w = WeaponOf(b); var ammo = w.Magazine > 0 ? Math.Clamp((b.Mags + b.Rounds / (float)w.Magazine) / (w.Magazines + 1), 0, 1) : 1;
        var officer = b.Group < Infantry && _squads[b.Group].Officer == i && _squads[b.Group].OfficerId == b.Id;
        man = new ManInfo((byte)b.Role, (byte)Math.Min(255, b.Slot), b.Level, toNext, b.Full > 0 ? Math.Clamp(b.Hp / b.Full, 0, 1) : 0, b.Rounds, b.Mags, b.Grenades, b.Kit, officer, b.Where, GroupOf(body), b.Heavy, b.Broken && b.Act != Act.Dead, ammo, b.Rank, b.Temper, b.Marks);
        return true;
    }
}
