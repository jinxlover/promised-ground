using System.Numerics;

namespace Dirtside.Sim.Battle;

// Build 5 (builders W2; items 3 and 34, Z5-critic C7, the owner's answers on repair and wrecks). Who takes which job, in one order:
//   build stretches > mend buildings > repair vehicles > (workers) take down what is marked for Deconstruct and clear marked wrecks.
// Range: an Engineers team takes jobs on its own only within war.json builders.reach of its anchor (Squad.AnchorX/Z: where the player last sent it, or the site it was given; v0.1.4: where it stands once nothing is left in reach, inside our influence).
// A job beyond every team's reach is taken only when the player placed it (the nearest idle team is sent and walks there; with none idle, the first team with nothing in its own
// reach goes) or assigned it (Build or Mend with that team in hand, the hammer, or ordering the team into the area: once there and idle it builds what is near).
// The AI commander's jobs are orders: its own teams are given them (Aide.cs) and range never applies. Nobody mends himself: Engineers repair trucks, Sowers, the Ox and Ploughs
// when no build or mend job is in reach. One thread, except the readers marked "any thread".
public sealed partial class BattleSim
{
    private const string NoneInReach = "Waiting for Engineers";
    /// <summary>True only while an order of the AI commander's is given (Aide.cs GiveAide): what it lays is not the player's own (Structure.Asked).</summary>
    [Save.Made("only while one of the commander's orders is given")] private bool _aideGives;
    /// <summary>By truck place: team-seconds of mending a vehicle since iron was last paid (as Structure.Mended for buildings).</summary>
    private readonly float[] _vehicleMended = new float[TruckSlots];
    /// <summary>By worker place: the stretch of the line he digs (-1: none, or not a line).</summary>
    private readonly int[] _handStretch = NoLines();

    // ---- The anchor and the reach

    /// <summary>Each second: a team the player sent (Hand 1 going: where it goes; Hand 1 or 2 standing: where it stands) is anchored there. A team never anchored: where it is.</summary>
    private void Anchor(Squad q)
    {
        if (q.Hand == 0 && !float.IsNaN(q.AnchorX)) return; var going = q.Order is Order.Reinforce or Order.Counter or Order.FallBack;
        if (q.Hand == 1 && going) { q.AnchorX = q.GoX; q.AnchorZ = q.GoZ; } else { q.AnchorX = q.X; q.AnchorZ = q.Z; }
    }
    private static void SetAnchor(Squad q, float x, float z) { q.AnchorX = x; q.AnchorZ = z; }

    /// <summary>v0.1.4 (orders, note 10; the owner: "they cleared all the jobs in their radius, but didnt continue searching ... using their new position as the center"): a team working on
    /// its own (Hand 0) with nothing left within reach of its centre moves its centre to where it stands, so it works its way from job to job. Only inside our area of influence, so a
    /// team never wanders off to the front by itself. True: the centre moved (look again).</summary>
    private bool Recentre(Squad q)
    {
        if (q.Hand != 0 || q.Aide != 0 || float.IsNaN(q.AnchorX) || !InInfluence(q.X, q.Z)) return false;
        if (Vector2.DistanceSquared(new Vector2(q.AnchorX, q.AnchorZ), new Vector2(q.X, q.Z)) < 4 * 4) return false; SetAnchor(q, q.X, q.Z); return true;
    }
    private static Vector2 AnchorOf(Squad q) => float.IsNaN(q.AnchorX) ? new Vector2(q.X, q.Z) : new Vector2(q.AnchorX, q.AnchorZ);

    /// <summary>Metres from x, z to the nearest part of s: a line's nearest point, a building's walls (roughly).</summary>
    private float JobDistance(Structure s, Vector2 p)
    {
        if (s.Long > 0) { var t = Math.Clamp(Vector2.Dot(p - LineStart(s), Along(s)), 0, s.Long); return Vector2.Distance(LinePoint(s, t, 0), p); }
        var d = KindOf(s); return MathF.Max(0, Vector2.Distance(new(s.X, s.Z), p) - MathF.Max(d.HalfWide, d.HalfDeep));
    }

    /// <summary>The job s lies within builders.reach of team q's anchor.</summary>
    private bool InReach(Squad q, Structure s) => JobDistance(s, AnchorOf(q)) <= _d.Builders.Reach;
    private bool InReach(Squad q, Vector2 p) => Vector2.Distance(AnchorOf(q), p) <= _d.Builders.Reach;

    /// <summary>Some Engineers team of the player's has s within its reach.</summary>
    private bool TeamReaches(Structure s) { for (var k = 0; k < Infantry; k++) if (_squads[k] is { Trade: Trade.Engineers, Able: > 0, Aide: 0 } q && InReach(q, s)) return true; return false; }

    /// <summary>The player placed s with no team in hand: a team within reach takes it as usual; else the nearest idle team is sent and its anchor moves there; else it waits,
    /// saying so, and the first team with nothing in its own reach goes (Choose).</summary>
    private void SendFar(Structure s)
    {
        var d = KindOf(s); if (d.BuiltBy is { } by && Array.IndexOf(by, "engineers") < 0 || TeamReaches(s) || s.Waiting && NoBeds(s)) return; /* v0.3.6 (v036-minds review, D04): no team sent to one that can't get beds (Teams would drop it again) */ Squad? best = null; var bd = float.MaxValue;
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q is not { Trade: Trade.Engineers, Able: > 0, Aide: 0, Hand: 0 } || q.Site != -1 && q.Site < RepairBase) continue; /* busy: a building, a line or a ghost (a vehicle repair gives way) */ var e = JobDistance(s, new(q.X, q.Z)); if (e < bd) { bd = e; best = q; } }
        if (best is null) { s.Why = NoneInReach; return; } best.Site = s.Number; best.SiteAt = s.Slot; SetAnchor(best, s.X, s.Z); JobTaken(best);
    }

    // ---- Vehicles: repaired by Engineers when no build or mend job waits in reach

    /// <summary>The truck place t holds a vehicle that is there and hurt.</summary>
    private bool VehicleHurt(int t) { if ((uint)t >= TruckSlots) return false; ref var b = ref _b[FirstTruck + t]; return b.Act != Act.Dead && !b.Gone && b.Full > 0 && (b.Hp < b.Full * 0.98f || Righted(t)); } // v031-melee (plan 07 A.8): or lying on its side, to be righted
    private Vector2 VehicleAt(int t) { ref var b = ref _b[FirstTruck + t]; return new(b.X, b.Z); }

    /// <summary>The nearest hurt vehicle within team q's reach that no other team repairs. -1: none.</summary>
    private int ChooseVehicle(Squad q)
    {
        var tipped = ChooseTipped(q); if (tipped >= 0) return tipped; // v031-melee: righting comes first among vehicle work (BattleSim.War.Tip.cs)
        var best = -1; var bd = float.MaxValue; var here = new Vector2(q.X, q.Z);
        for (var t = 0; t < TruckSlots; t++)
        {
            if (!VehicleHurt(t)) continue; var at = VehicleAt(t); if (!InReach(q, at)) continue; var taken = false; for (var k = 0; k < Infantry && !taken; k++) taken = k != q.I && _squads[k].Site == RepairBase + t && _squads[k].Able > 0;
            if (taken) continue; var d = Vector2.DistanceSquared(at, here); if (d < bd) { bd = d; best = t; }
        }
        return best;
    }

    /// <summary>The player's Repair order (the hammer on a hurt vehicle, place-rules W3): Engineers in hand repair the vehicle of body Id What, or (What -1) the hurt one nearest X, Z
    /// within 12 m. Assigned, so no range; the team's anchor moves there. A Plough or anyone else: nothing.</summary>
    private void RepairOrder(in Dirtside.Sim.Order o)
    {
        if ((uint)o.Group >= (uint)Infantry || _squads[o.Group] is not { Trade: Trade.Engineers, Able: > 0 } q) return; var t = -1;
        if (o.What >= 0) { var i = SlotOf(o.What); if (i >= FirstTruck && i < FirstTruck + TruckSlots) t = i - FirstTruck; }
        else { var bd = 12f * 12f; for (var v = 0; v < TruckSlots; v++) { if (!VehicleHurt(v)) continue; var d = Vector2.DistanceSquared(VehicleAt(v), new(o.X, o.Z)); if (d < bd) { bd = d; t = v; } } }
        if (t < 0 || !VehicleHurt(t)) return; q.Site = RepairBase + t; q.SiteAt = -1; q.Hand = 0; var at = VehicleAt(t); SetAnchor(q, at.X, at.Y); JobTaken(q);
    }

    /// <summary>An Engineer's work at the vehicle his team repairs: round it, within reach (his group's thinking; any thread, writes only his task). False: on the way with his squad, or done.</summary>
    private bool RepairWork(ref Body b, ref Task t, Squad q)
    {
        var v = q.Site - RepairBase; if (!VehicleHurt(v)) return false; var c = VehicleAt(v); var a = b.Slot * 1.6f + 0.4f; var at = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 3.2f;
        if (Vector2.DistanceSquared(at, new(b.X, b.Z)) > 90 * 90) return false; t.Duty = Duty.Build; t.Other = q.Site; t.X = at.X; t.Z = at.Y; t.Node = -1; t.Way = 0; return true;
    }

    /// <summary>A vehicle is mended by so many team-seconds; every 10 team-seconds cost builders.mendIron, as a building's do. One thread.</summary>
    private void MendVehicle(int t, float team)
    {
        if (!VehicleHurt(t)) return; if (Righted(t)) { RightBy(t, team); return; } /* v031-melee: righting first, then repairs */ var bd = _d.Builders; ref var b = ref _b[FirstTruck + t];
        if (_vehicleMended[t] <= 0) { if (bd.MendIron > 0 && !Pay(Side.Humans, new Cost(bd.MendIron, 0, 0, 0))) return; _vehicleMended[t] = 10; }
        _vehicleMended[t] -= team; b.Hp = MathF.Min(b.Full, b.Hp + bd.Mend * team);
    }

    /// <summary>Where a job with a team code is (a vehicle, a wreck), for a man's work at it; false when it is gone or done. Any thread.</summary>
    private bool CodeAt(int code, out float x, out float z)
    {
        x = z = 0; if (code >= WreckBase) { var w = code - WreckBase; if (_w is not { } war || (uint)w >= (uint)war.Wrecks.Length || !war.Wrecks[w].Used || !war.Wrecks[w].Doomed) return false; x = war.Wrecks[w].X; z = war.Wrecks[w].Z; return true; }
        if (!VehicleHurt(code - RepairBase)) return false; var p = VehicleAt(code - RepairBase); x = p.X; z = p.Y; return true;
    }

    // ---- Workers: lines in gangs, then what is marked for Deconstruct, then marked wrecks

    /// <summary>A labourer place u is free for work: alive, no works of his own, no line or job, carrying nothing, resting, holding or on his way to wait by a home or depot.</summary>
    private bool FreeHand(int u)
    {
        var i = FirstWorker + u; ref var b = ref _b[i]; return _haul.WorksAt[u] < 0 && _handDigs[u] == -1 && !HandCarries(u) && !Tied(u) /* v0.3.2 (v032-workers): never one sent by hand */ && b.Able && b.Role == Role.Hand && b.Load == 0 && _task[i].Duty is Duty.Rest or Duty.Hold or Duty.Leave; // v0.1.1 (A2): never a man carrying ammunition
    }

    /// <summary>The free labourer nearest p; with none free, the nearest carrier (v0.1.2, B1 2.3: lines, Deconstruct and wrecks come before carrying; his load is set down as a pile). -1: none.</summary>
    private int NearestHand(Vector2 p)
    {
        var best = -1; var bd = float.MaxValue; for (var u = 0; u < WorkerSlots; u++) { if (!FreeHand(u)) continue; ref var b = ref _b[FirstWorker + u]; var d = Vector2.DistanceSquared(new(b.X, b.Z), p); if (d < bd) { bd = d; best = u; } } if (best >= 0) return best;
        for (var u = 0; u < WorkerSlots; u++) { if (!HandCarries(u) || _haul.WorksAt[u] >= 0 || _handDigs[u] != -1 || Tied(u)) continue; ref var b = ref _b[FirstWorker + u]; if (!b.Able || b.Broken) continue; var d = Vector2.DistanceSquared(new(b.X, b.Z), p); if (d < bd) { bd = d; best = u; } }
        if (best >= 0) DropCarry(best); return best;
    }

    private void LetGo(int u) { var i = FirstWorker + u; _handDigs[u] = -1; _handStretch[u] = -1; if (_haul.WorksAt[u] < 0 && _task[i].Duty is Duty.Build or Duty.Go) _task[i] = new Task { Duty = Duty.Rest, X = _b[i].X, Z = _b[i].Z, Node = -1, Other = -1 }; }

    /// <summary>A worker goes to his spot and works there (Other: the building's slot, or a team code).</summary>
    private void HandTo(int u, Vector2 at, int other)
    {
        var i = FirstWorker + u; ref var b = ref _b[i]; float dx = at.X - b.X, dz = at.Y - b.Z;
        if (dx * dx + dz * dz > 45 * 45) { if (_task[i].Duty != Duty.Go || (_tick / ISimView.TicksPerSecond + u) % 5 == 0) Toward(i, at.X, at.Y); } // far: down the ways, asked again every 5 s
        else _task[i] = new Task { Duty = Duty.Build, X = at.X, Z = at.Y, Node = -1, Other = other };
    }

    /// <summary>Once a second, one thread: free workers go to the lines given to them in gangs of builders.handsPerGang, one gang to a stretch (builders.handsPerLine a line);
    /// then to buildings marked for Deconstruct, and to marked wrecks, a gang each. A mine, farm or works that wants people takes them back first (Workers).
    /// Done or lost work lets its workers go; a gang taken away frees its stretch (claims are made again each second).</summary>
    private void HandsDig()
    {
        var h = _haul; if (h.WorksAt.Length < WorkerSlots) return; var gang = Math.Max(1, _d.Builders.HandsPerGang); var w = _w!;
        for (var u = 0; u < WorkerSlots; u++)
        {
            TieDig(u); // v0.3.2 (v032-workers, G02): a labourer sent by hand to build, take down or clear: his job is the one he was given (BattleSim.War.HandJobs.cs)
            var job = _handDigs[u]; if (job == -1) continue; var i = FirstWorker + u; var tied = TiedTo(u, job); var mine = _task[i].Duty is Duty.Build or Duty.Go || tied; var keep = mine && _b[i].Able && h.WorksAt[u] < 0;
            if (keep && job >= 0)
            {
                var s = Find(job); keep = s is { Ruin: false, Side: Side.Humans } && (s.Doomed || s.Built < 1 && s.Long > 0 && (tied || _handStretch[u] >= 0 && !StretchDone(s, _handStretch[u])) || s.Built < 1 && s.Long <= 0 && (tied || _handLines.Contains(s.Number)) || tied && s.Built >= 1 && s.Long <= 0 && s.Fox < 0 && s.Hp < FullHp(s) || !tied && FireKeeps(s) /* v0.3.5 (v035-siege, C13): one sent to a fire stays while it burns (BattleSim.War.Burning.cs) */); // v0.1.1 (A2): an ammo crate given to workers; v0.3.4 (v034-stores, B28): one sent by hand to mend keeps at it until it is whole
                if (keep && tied && s!.Long > 0 && _handStretch[u] >= 0 && StretchDone(s, _handStretch[u])) _handStretch[u] = -1; // his stretch is dug: the next one (below)
            }
            else if (keep) keep = WreckPlace(-2 - job) >= 0;
            if (!keep) { if (tied) TieDone(u, job); else LetGo(u); }
        }

        var most = Math.Max(1, _d.Builders.HandsPerLine);
        for (var l = _handLines.Count - 1; l >= 0; l--)
        {
            var s = Find(_handLines[l]); if (s is null || s.Ruin || s.Built >= 1 || s.Side != Side.Humans || s.Doomed) { _handLines.RemoveAt(l); continue; }
            if (s.Waiting && IsStrip(s)) { StripLetsGo(s); continue; } // v0310-strip: no goods for the next piece: they do other work until there are
            if (s.Long <= 0) // v0.1.1 (A2): an ammo crate given to workers: a gang round it
            {
                var near = HandsOn(s.Number); while (near < gang) { var u = NearestHand(new(s.X, s.Z)); if (u < 0) break; _handDigs[u] = s.Number; _handStretch[u] = -1; near++; }
                var m = 0; for (var u = 0; u < WorkerSlots; u++) if (_handDigs[u] == s.Number) HandTo(u, Spot(s, m++ + u, null), s.Slot); continue;
            }
            Pieces(s);
            for (var u = 0; u < WorkerSlots; u++) if (_handDigs[u] == s.Number && _handStretch[u] < 0 && TiedTo(u, s.Number)) _handStretch[u] = TiedStretch(s, u, gang); // v0.3.2 (G02): those sent here by hand first
            var on = HandsOn(s.Number);
            while (on < most)
            {
                var k = -1; for (var j = 0; j < StretchCount(s) && k < 0; j++) if (!StretchDone(s, j) && s.Claims[j] == -1 && HandsOnStretch(s.Number, j) < gang) k = j; // a gang still short of hands
                if (k < 0 && !HasFreeStretch(s)) break; var u = NearestHand(LineWorkAt(s, s.X, s.Z)); if (u < 0) break; ref var b = ref _b[FirstWorker + u]; // v0310-strip: work first, then the man: NearestHand makes a carrier drop his load
                if (k < 0) { k = FreeStretch(s, b.X, b.Z); if (k < 0) break; s.Claims[k] = -1; var (a, e) = StretchSpan(s, k); if (s.Got![k] <= 0) { if (Vector2.DistanceSquared(LinePoint(s, e, 0), new(b.X, b.Z)) < Vector2.DistanceSquared(LinePoint(s, a, 0), new(b.X, b.Z))) s.FromEnd |= 1UL << k; else s.FromEnd &= ~(1UL << k); } }
                _handDigs[u] = s.Number; _handStretch[u] = k; on++;
            }
            var side = MathF.Max(0.5f, _d.Builders.DigSide);
            for (var u = 0; u < WorkerSlots; u++)
            {
                if (_handDigs[u] != s.Number || _handStretch[u] < 0) continue; var k = _handStretch[u]; var idx = 0; for (var o = 0; o < u; o++) if (_handDigs[o] == s.Number && _handStretch[o] == k) idx++;
                var t = ManMetre(s, k, idx, Math.Max(1, HandsOnStretch(s.Number, k)), false); HandTo(u, LinePoint(s, t, WorkAside(s, idx, false, side) /* v0310-strip */), s.Slot);
            }
        }

        TiedOutlines(); // v0.3.2 (v032-workers, G02): labourers sent by hand to a building's outline, round it (BattleSim.War.HandJobs.cs)
        FireGangs(gang); // v0.3.5 (v035-siege, C13): free labourers near a building of ours alight go and beat it out (BattleSim.War.Burning.cs)
        // Deconstruct (marked by the player, place-rules W3): a gang to each, round it; then marked wrecks.
        for (var bi = 0; bi < w.Buildings.Count; bi++) // v0.3.6 (contract, D01): by index, as NearestHand may drop a carrier's load as a new pile (DropCarry > SetDown > Place)
        {
            var s = w.Buildings[bi]; if (!s.Doomed || s.Ruin || s.Side != Side.Humans || s == w.Ship) continue; var on = HandsOn(s.Number);
            while (on < gang) { var u = NearestHand(new(s.X, s.Z)); if (u < 0) break; _handDigs[u] = s.Number; _handStretch[u] = -1; on++; }
            var n = 0; for (var u = 0; u < WorkerSlots; u++) if (_handDigs[u] == s.Number) { var at = s.Long > 0 ? LinePoint(s, (n + 0.5f) / gang * s.Long, 1.6f) : Spot(s, n + u, null); n++; HandTo(u, at, s.Slot); }
        }
        for (var r = 0; r < w.Wrecks.Length; r++)
        {
            ref var wr = ref w.Wrecks[r]; if (!wr.Used || !wr.Doomed) continue; var code = -2 - wr.Number; var on = HandsOn(code);
            while (on < gang) { var u = NearestHand(new(wr.X, wr.Z)); if (u < 0) break; _handDigs[u] = code; _handStretch[u] = -1; on++; }
            var n = 0; var e = WreckEdge(r); /* v0.3.4 (v034-hive, B15): round a ruin's edge, not its middle */ for (var u = 0; u < WorkerSlots; u++) if (_handDigs[u] == code) { var a = n++ * MathF.Tau / gang; HandTo(u, new Vector2(wr.X + e * MathF.Cos(a), wr.Z + e * MathF.Sin(a)), WreckBase + r); }
        }
    }

    /// <summary>How many workers dig stretch k of line number.</summary>
    private int HandsOnStretch(int number, int k) { var n = 0; for (var u = 0; u < WorkerSlots; u++) if (_handDigs[u] == number && _handStretch[u] == k) n++; return n; }

    /// <summary>The place in WarState.Wrecks of the marked wreck of that number, or -1.</summary>
    private int WreckPlace(int number) { var list = _w!.Wrecks; for (var r = 0; r < list.Length; r++) if (list[r].Used && list[r].Doomed && list[r].Number == number) return r; return -1; }

    /// <summary>Marks a wreck to be cleared by workers (place-rules W3 calls this for Deconstruct over a wreck and for the clear cursor). False: no such wreck.</summary>
    internal bool DoomWreck(int number) { var list = _w!.Wrecks; for (var r = 0; r < list.Length; r++) if (list[r].Used && list[r].Number == number) { list[r].Doomed = true; return true; } return false; }

    /// <summary>Workers' labour on a marked wreck: war.json wrecks.clearSeconds of a gang clears it (some iron back). One thread.</summary>
    private void WreckLabour(int place, float p)
    {
        var list = _w!.Wrecks; if ((uint)place >= (uint)list.Length || !list[place].Used || !list[place].Doomed) return; list[place].Work += p / ISimView.TicksPerSecond / Math.Max(1, _d.Builders.HandsPerGang);
        if (list[place].Work >= (list[place].Kind == WreckKind.Ruin ? _d.Ruins.ClearSeconds : _d.Wrecks.ClearSeconds) /* v0.3.4 (v034-hive, B15): a ruin's own time */) { ClearWreck(list[place].Number); _w.CoverVersion++; }
    }

    /// <summary>Workers' labour on a building marked for Deconstruct: war.json deconstruct.perThing seconds of a gang takes it down, deconstruct.share of its price back
    /// (an unfinished outline: all of it). One thread.</summary>
    private void UndoLabour(Structure s, float p)
    {
        if (s.Ruin || s == _w!.Ship) return; s.Undo += p / ISimView.TicksPerSecond / Math.Max(1, _d.Builders.HandsPerGang); if (s.Undo >= _d.Deconstruct.PerThing) TakeDown(s, _d.Deconstruct.Share);
    }

    /// <summary>One of ours is taken down: its price comes back as piles where it stood (a share, or all of it if it never stood), a gun whole beside it, its crew packs up; a ruin stays, quietly.</summary>
    private void TakeDown(Structure s, float share)
    {
        var price = IsStrip(s) ? StripPaidFor(s) /* v0310-strip */ : PriceOf(s); /* v0.3.5 (v035-siege, C14): a plating outline was priced at the difference (Build.cs PriceOf) */ if (!s.Waiting || IsStrip(s) /* v0310-strip: paid piece by piece */) { GunsBack(s, price); PayShare(price with { Howitzer = 0, Mortar = 0 }, s.Built < 1 && !StripStarted(s) ? 1 : share, s.X, s.Z); } /* v0.1.2 (B1 2.1): what comes back lies there as piles */
        for (var g = 1; g < WarState.Goods && !s.Ruin; g++) if (s.Has[g] > 0) { SetDown(s.X, s.Z, (Good)g, s.Has[g]); s.Has[g] = 0; } // and what it held /* Build 5 (item 9): a ghost never paid gives nothing back */
        if (s.Tube >= 0) PackUp(s.Tube); Wreck(s, quiet: true); _w!.CoverVersion++;
    }
}
