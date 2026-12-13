using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.1 (plan 05 H3, H4; v031-infantry). The slim squad brain of gun crews and labour gangs, on top of the base layer every man on foot runs (BattleSim.FootBase.cs):
//   - they see bugs: crews and worker gangs have no lookout of their own, so they read the side's sight (only what our side has seen; a pit with none of ours in sight of the bugs sees
//     them only close by, as a lone crew would);
//   - gun crews (the owner, Q3: "they break and run"): once a second, with more seen bugs within gunCrew.breakAt of the gun than able crewmen, the whole crew breaks: nerve to
//     people.broken, the tube marked broken (they don't rally by nerve while it is). They run to the nearer of the nearest sound squad of ours and cover behind them, never by a way that
//     passes seen bugs. After gunCrew.quietBack seconds with no seen bug within breakAt of the gun they are steadied and walk back to their places; the gun waits for two at it.
//     While calm (gun not busy, no seen bug within breakAt for gunCrew.rescueCalm seconds) one crewman pulls a wounded mate gunCrew.dragBack metres behind the gun;
//   - labourers and crate carriers: a seen bug within selfCare.handsFlee of a labourer, or a danger on him, drops his load and his job (one thread) and sends him running to a bunker,
//     the headquarters or a home away from the bug; he takes jobs again after selfCare.handsBack seconds with neither. A crate team sets its crate down (everything kept) for a seen bug
//     within selfCare.handsFlee of it, a danger on a carrier, or a bug at arm's length.
public sealed partial class BattleSim
{
    /// <summary>By labourer: the tick a bug came within selfCare.handsFlee of him (or a danger was on him) last, and where he runs.</summary>
    [Save.Made("v0.3.1: found again from what is seen, a second after a load")] private int[] _handBugAt = [];
    [Save.Made("v0.3.1: found again from what is seen")] private float[] _handToX = [], _handToZ = [];

    private bool IsTubeCrew(Squad q) => (uint)(q.I - Infantry) < (uint)_tubes.Length;
    /// <summary>Gun crews and labour gangs look with the side's eyes (plan 05 H3 review).</summary>
    private bool SeesWithSide(Squad q) => _w is not null && (IsTubeCrew(q) || IsPostCrew(q) /* v0.3.4 (contract; v034-sky) */ || q.Trade == Trade.Workers);

    // ---- gun crews (one thread, once a second, from SelfCareTick)

    private void CrewTick()
    {
        if (_w is null) return;
        for (var k = 0; k < _tubes.Length; k++)
        {
            var t = _tubes[k]; var q = _squads[Infantry + k]; if (t.Missing || Standing(q) == 0) { t.Broken = false; continue; }
            CrewNerve(q, t.X, t.Z, ref t.Broken, ref t.BugAt, ref t.RallyX, ref t.RallyZ);
        }
        PostCrewTick(); // v0.3.4 (contract; v034-sky): the post crews by the same rule
    }

    /// <summary>One crew's nerve, once a second (v0.3.4, v034-sky: the gun crews' rule, shared with the post crews): with more seen bugs within gunCrew.breakAt of the gun at x, z than
    /// able crewmen, the whole crew breaks and runs (broken), and is steadied after gunCrew.quietBack seconds with none (bugAt: the last tick one was near). A flyer overhead is never "near":
    /// the ground is what breaks a crew.</summary>
    private void CrewNerve(Squad q, float x, float z, ref bool broken, ref int bugAt, ref float rallyX, ref float rallyZ)
    {
        var gc = _d.GunCrew; var tps = ISimView.TicksPerSecond; var p = _d.People;
        var near = 0; var reach = MathF.Max(0, gc.BreakAt); for (var n = 0; n < q.SeenN; n++) { var j = q.Seen[n]; ref var s = ref _s[j]; if (s.Alive && !Flies(j) && (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < reach * reach) near++; }
        if (near > 0) bugAt = (int)_tick;
        var able = 0; var running = false; for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able) continue; if (b.Broken) running = true; else able++; }
        if (near > able && able > 0 && reach > 0) // more of them close than of us: they break and run
        {
            for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken) continue; b.Broken = true; b.Target = -1; b.Nerve = MathF.Min(b.Nerve, p.Broken); }
            broken = true; running = true; Log(_b[q.First].Id, false, Side.Humans, Choice.Run, Why.Crowded, x, z, near);
        }
        if (running || broken) { var to = CrewRallyAt(q, new Vector2(x, z)); rallyX = q.RallyX = to.X; rallyZ = q.RallyZ = to.Y; } else { q.RallyX = q.RallyZ = float.NaN; }
        if (broken && _tick - bugAt >= gc.QuietBack * tps) // quiet again: steadied, back to the gun
        {
            for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || !b.Broken) continue; b.Broken = false; b.Nerve = MathF.Max(b.Nerve, p.Shaken); }
            broken = false; q.RallyX = q.RallyZ = float.NaN; Log(_b[q.First].Id, false, Side.Humans, Choice.Rally, Why.Calm, x, z, -1);
        }
    }

    /// <summary>Where a broken crew runs: the nearer of the nearest sound squad of ours (able, not broken, not a gun crew) and cover behind the gun (<see cref="BackTo"/>), skipping either if its
    /// straight way passes bugs the crew sees (selfCare.backClear). "Away" is worked out here, from the gun and the bugs the crew sees (<see cref="ThinnestAway"/>): a crew never runs
    /// Lives, so its own flee point is never set.</summary>
    private Vector2 CrewRally(Squad q, Tube t) => CrewRallyAt(q, new Vector2(t.X, t.Z));
    /// <summary>The same from any gun's place (v0.3.4, v034-sky: a post's).</summary>
    private Vector2 CrewRallyAt(Squad q, Vector2 from)
    {
        var cover = BackTo(q, from, ThinnestAway(q, from), out var clear); var best = clear ? cover : new Vector2(float.NaN); var bd = clear ? Vector2.DistanceSquared(cover, from) : float.MaxValue;
        for (var k = 0; k < Infantry; k++)
        {
            var o = _squads[k]; if (o.Able < 2 || o.Nerve < _d.People.Shaken || o.Trade is not (Trade.Soldiers or Trade.Engineers) || o.Truck >= 0 || o.Enter >= 0) continue; var at = new Vector2(o.X, o.Z); var d = Vector2.DistanceSquared(at, from);
            if (d < bd && WayClear(q, from, at)) { bd = d; best = at; }
        }
        return float.IsNaN(best.X) ? cover : best;
    }

    /// <summary>No bug the squad sees lies within selfCare.backClear of the straight way from a to b (plan 05 H7).</summary>
    private bool WayClear(Squad q, Vector2 a, Vector2 b)
    {
        var clear = _d.SelfCare?.BackClear ?? 15; var ab = b - a; var len2 = MathF.Max(1e-3f, ab.LengthSquared());
        for (var n = 0; n < q.SeenN; n++) { ref var s = ref _s[q.Seen[n]]; if (!s.Alive) continue; var p = new Vector2(s.X, s.Z); var f = Math.Clamp(Vector2.Dot(p - a, ab) / len2, 0, 1); if (Vector2.DistanceSquared(a + ab * f, p) < clear * clear) return false; }
        return true;
    }

    /// <summary>A crewman of a crew that broke as one: he doesn't rally by nerve until the crew is steadied (CrewTick).</summary>
    private bool CrewBroken(Squad q) => IsTubeCrew(q) && _tubes[q.I - Infantry].Broken || PostBroken(q); // v0.3.4 (contract; v034-sky): a post crew

    /// <summary>The crew's own think (from ThinkSquad, its own thread, writes only its men's tasks): while calm, one crewman pulls a wounded mate out to the gun's rear.</summary>
    private void CrewRescue(Squad q)
    {
        if (!IsTubeCrew(q)) { PostRescue(q); return; } /* v0.3.4 (contract; v034-sky) */ var t = _tubes[q.I - Infantry];
        CrewRescueAt(q, t.Busy, t.Broken, t.BugAt, t.X, t.Z, t.Yaw);
    }

    /// <summary>The rescue itself, for any gun at x, z facing yaw (v0.3.4, v034-sky: shared with the post crews). Busy: the gun works now; broken, bugAt: as the crew's nerve has them.</summary>
    private void CrewRescueAt(Squad q, bool busy, bool broken, int bugAt, float x, float z, float yaw)
    {
        var helpers = 0;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var tk = ref _task[i]; if (tk.Duty != Duty.Help) continue; ref var b = ref _b[i]; var v = tk.Other;
            if (b.Able && !b.Broken && (uint)v < (uint)_b.Length && _b[v].Down && !_b[v].Stable && _b[v].Act != Act.Dead && (b.Carries == v || _b[v].Carrier < 0)) { helpers++; continue; }
            if (b.Carries >= 0) continue; tk.Duty = Duty.Hold; tk.Other = -1; tk.X = b.X; tk.Z = b.Z; tk.Node = -1;
        }
        if (_w is not null) return; /* v0.3.9 (v039-medics): only medics drag and treat: a crewman is a job on their list as anybody is */ var gc = _d.GunCrew; var calm = !busy && !broken && _tick - bugAt > gc.RescueCalm * ISimView.TicksPerSecond; if (!calm || helpers > 0) return;
        for (var v = q.First; v < q.First + q.Count; v++)
        {
            ref var w = ref _b[v]; if (!w.Down || w.Stable || w.Act == Act.Dead || w.Carrier >= 0 || InDanger(w.X, w.Z)) continue; var best = -1; var bd = float.MaxValue;
            for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Carries >= 0) continue; var d = (b.X - w.X) * (b.X - w.X) + (b.Z - w.Z) * (b.Z - w.Z); if (d < bd) { bd = d; best = i; } }
            if (best < 0) return; var back = new Vector2(x - MathF.Sin(yaw) * gc.DragBack, z - MathF.Cos(yaw) * gc.DragBack); _task[best] = new Task { Duty = Duty.Help, Other = v, X = back.X, Z = back.Y, Node = -1, Why = Why.Bleeding }; return;
        }
    }

    // ---- labourers (one thread, once a second, from Workers)

    private void HandsFlee()
    {
        var sc = _d.SelfCare; if (_w is null || sc is null) return; var h = _haul; var n = Math.Min(WorkerSlots, h.WorksAt.Length); if (_handBugAt.Length != n) { _handBugAt = new int[n]; Array.Fill(_handBugAt, -100000); _handToX = new float[n]; _handToZ = new float[n]; }
        var reach = MathF.Max(0, sc.HandsFlee); var back = sc.HandsBack * ISimView.TicksPerSecond;
        for (var u = 0; u < n; u++)
        {
            var i = FirstWorker + u; ref var b = ref _b[i]; if (!b.Able || b.Role != Role.Hand || b.Broken) continue; var q = _squads[b.Group];
            var bug = -1; var bd = reach * reach; for (var m = 0; m < q.SeenN; m++) { ref var s = ref _s[q.Seen[m]]; if (!s.Alive) continue; var d = (s.X - b.X) * (s.X - b.X) + (s.Z - b.Z) * (s.Z - b.Z); if (d < bd) { bd = d; bug = q.Seen[m]; } }
            var danger = InDanger(b.X, b.Z);
            if (bug >= 0 || danger)
            {
                var was = _tick - _handBugAt[u] < back; _handBugAt[u] = (int)_tick; var from = bug >= 0 ? new Vector2(_s[bug].X, _s[bug].Z) : new Vector2(b.X, b.Z) + new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw));
                if (!was || bug >= 0) { var to = Refuge(new Vector2(b.X, b.Z), from); _handToX[u] = to.X; _handToZ[u] = to.Y; }
                if (!was) Log(b.Id, false, Side.Humans, Choice.Run, bug >= 0 ? Why.Crowded : Why.Afraid, b.X, b.Z, -1);
            }
            if (_tick - _handBugAt[u] >= back) continue;
            // Fleeing: whatever he held or worked at is let go, on this one thread.
            if (HandCarries(u)) DropCarry(u); if (h.WorksAt[u] >= 0) Unwork(u); if (_handDigs[u] != -1) LetGo(u);
        }
    }
    /// <summary>A labourer runs from bugs now (any thread, reads only).</summary>
    private bool HandFleeing(int u) => (uint)u < (uint)_handBugAt.Length && _tick - _handBugAt[u] < (_d.SelfCare?.HandsBack ?? 20) * ISimView.TicksPerSecond;

    /// <summary>A fleeing labourer's tick (from Hand, his own thread): to his refuge at a run, then down there.</summary>
    private bool HandFlees(int i, ref Body b)
    {
        var u = i - FirstWorker; if (!HandFleeing(u)) return false; b.Job = BodyJob.Running; b.JobOf = 0;
        if (GoTo(i, ref b, _handToX[u], _handToZ[u], -1, _d.Kinds[b.Kind].Run * b.Pace, 2.5f)) { Move(i, ref b, 0, 0, false); Do(ref b, Act.TakeCover); } else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run);
        return true;
    }

    /// <summary>Where a labourer runs from a bug at from: the nearest bunker, headquarters or home of ours that doesn't lie towards it, close behind it; else the ship.</summary>
    private Vector2 Refuge(Vector2 here, Vector2 from)
    {
        var w = _w!; var away = here - from; if (away.LengthSquared() < 1e-3f) away = new Vector2(w.Ship.X, w.Ship.Z) - here; away = away.LengthSquared() < 1e-3f ? Vector2.UnitX : Vector2.Normalize(away);
        var best = new Vector2(w.Ship.X, w.Ship.Z); var bd = float.MaxValue;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does is not (Purpose.Bunker or Purpose.Headquarters or Purpose.Home) && KindOf(s).Beds <= 0 /* v0.3.4 (contract; v034-garrison): any row with beds */) continue; var at = new Vector2(s.X, s.Z); if (Vector2.Dot(at - here, away) < -5 || InGas(at.X, at.Y)) continue;
            var d = Vector2.DistanceSquared(at, here); if (d < bd) { bd = d; best = at + away * (MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep) + 2); }
        }
        return best;
    }

    /// <summary>Plan 05 H4 for crate teams (from StepLift, one thread): the crate is set down for a seen bug of the squad within selfCare.handsFlee of it, a danger on a carrier, or a bug at
    /// arm's length of one.</summary>
    private bool CrateInDanger(in CrateLift l)
    {
        var sc = _d.SelfCare; if (sc is null || (uint)l.Squad >= (uint)_squads.Length) return false; var q = _squads[l.Squad]; var reach = MathF.Max(0, sc.HandsFlee);
        for (var m = 0; m < q.SeenN; m++) { ref var s = ref _s[q.Seen[m]]; if (s.Alive && (s.X - l.X) * (s.X - l.X) + (s.Z - l.Z) * (s.Z - l.Z) < reach * reach) return true; }
        for (var p = 0; p < 4; p++) { var i = SlotOf(ManOf(l, p)); if (i < 0) continue; ref var b = ref _b[i]; if (InDanger(b.X, b.Z) || b.Threat >= 0 && _s[b.Threat].Alive && Distance(ref b, b.Threat) < sc.ArmsLength) return true; }
        return false;
    }

    /// <summary>By squad: the crate (its Number + 1, 0 none) its team set down for bugs or a shell, and when; they take it up again once it is quiet there (selfCare.handsBack).</summary>
    private int[] _crateBack = [], _crateBackAt = [];
    private void CrateLater(in CrateLift l)
    {
        if (_crateBack.Length != Infantry) { _crateBack = new int[Infantry]; _crateBackAt = new int[Infantry]; } if ((uint)l.Squad >= (uint)_crateBack.Length || l.Crate < 0) return;
        _crateBack[l.Squad] = l.Crate + 1; _crateBackAt[l.Squad] = (int)_tick;
    }

    /// <summary>Once a second, one thread: a team that set its crate down takes it up again (the squad's own Get crate) after selfCare.handsBack seconds with no bug it sees within
    /// selfCare.handsFlee of it and no danger on it, while the squad stands (not on a move, not forced) and carries nothing else. Gone or taken: forgotten.</summary>
    private void CratesAgain()
    {
        var sc = _d.SelfCare; if (_w is null || sc is null || _crateBack.Length != Infantry) return; var reach = MathF.Max(0, sc.HandsFlee);
        for (var k = 0; k < Infantry; k++)
        {
            if (_crateBack[k] == 0) continue; var q = _squads[k]; var crate = Find(_crateBack[k] - 1);
            if (crate is null || crate.Ruin || !crate.Stands || KindOf(crate).Does != Purpose.Crate || q.Able == 0 || q.Trade != Trade.Soldiers || LiftOfSquad(k) >= 0) { _crateBack[k] = 0; continue; }
            var near = InDanger(crate.X, crate.Z); for (var n = 0; n < q.SeenN && !near; n++) { ref var t = ref _s[q.Seen[n]]; near = t.Alive && (t.X - crate.X) * (t.X - crate.X) + (t.Z - crate.Z) * (t.Z - crate.Z) < reach * reach; }
            if (near) { _crateBackAt[k] = (int)_tick; continue; }
            if (_tick - _crateBackAt[k] < sc.HandsBack * ISimView.TicksPerSecond || q.Forced || q.Order is Order.Reinforce or Order.Counter or Order.FallBack || q.Band >= 0 && q.Band != q.I) continue;
            _crateBack[k] = 0; FetchOrder(new Dirtside.Sim.Order(OrderKind.Fetch, k, crate.Takes, 0, What: crate.Number));
        }
    }
}
