using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-hangar, issue 77, second half; docs/v0310/20-aircraft-plan.md 4.5, 4.6, 4.8 and 9): what is done to an aircraft in its bay: mended, coaled, its boxes of clinker and its cannon filled, a load
// hung pass by pass, a Billygoat's gun and pods filled. The goods come out of the hangar's own store as each piece of work begins. Both bays are worked on at once, each as fast as the labourers there allow: one
// never waits for the other. With fewer labourers it goes slower, with none nothing is done. Then: those labourers at work (who stands where, and which clip), and a hangar that burns.
// The load: the one the player fixed for the bay; else one asked for once (HangsFor, a strike); else what hangs there already; else the one of the mix (craftLoads.mix) there is too little of, of those the store can pay.
// One thread (StepWar), except HangarHand (the labourer's own). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    private const string WaitHands = "No labourers", WaitShells = "No shells", WaitCoal = "No coal", WaitRockets = "No rockets", WaitIron = "Not enough iron", WaitFire = "On fire", BesideStrip = "Beside the strip";
    private static string WaitWord(BayWait w) => w switch { BayWait.Hands => WaitHands, BayWait.Shells => WaitShells, BayWait.Coal => WaitCoal, BayWait.Rockets => WaitRockets, BayWait.Iron => WaitIron, BayWait.Fire => WaitFire, _ => "" };

    // ---- Loads

    /// <summary>The row of a load that hangs under a Sparrow's wings or fills its cannon; null: none (Crew, or from the ship).</summary>
    private BattleData.CraftLoadData? LoadRow(CraftLoad load) => load is > CraftLoad.Crew and <= CraftLoad.BigBomb && (int)load <= _d.CraftLoads.Length ? _d.CraftLoads[(int)load - 1] : null;
    /// <summary>Our people know how to make it.</summary>
    private bool LoadOpen(CraftLoad load) => LoadRow(load) is { } r && Unlocked(r.Needs);
    /// <summary>Research "ground_crews": loading takes craft.crews of the time, and every load but the big bomb has one pass more.</summary>
    private bool GroundCrews => _w!.Known.Contains("ground_crews");
    private int CannonPasses => LoadRow(CraftLoad.Cannon) is { } r ? Math.Clamp(r.Passes + (GroundCrews ? 1 : 0), 1, 20) : 0;
    /// <summary>It carries more than one pass, or the big bomb: it needs the long run (airstrip.full). One pass: airstrip.light will do.</summary>
    private static bool Heavy(in CraftSlot c) => Laden(c) && (c.Passes != 1 || c.Load == CraftLoad.BigBomb);

    /// <summary>How many passes of a load aircraft c can leave with from its strip as that is now: all of them from a full one, one from a short one, and no big bomb there. While nothing at all can leave, what hangs there
    /// stays, as the strip is being mended.</summary>
    private int PassesFor(in CraftSlot c, CraftLoad load)
    {
        if (load <= CraftLoad.Cannon || LoadRow(load) is not { } r) return 0; var all = Math.Clamp(r.Passes + (GroundCrews && load != CraftLoad.BigBomb ? 1 : 0), 1, 20); var s = StripAt(c.Strip); if (s < 0) return all; ref readonly var t = ref _strips[s];
        if (t.Longest >= _d.Airstrip.Full - 0.5f) return all; if (t.Longest < _d.Airstrip.Light - 0.5f && (Hung(c, load) || Dist(t.X, t.Z, t.ToX, t.ToZ) >= _d.Airstrip.Full - 0.5f)) return Hung(c, load) ? Math.Min(all, c.Passes) : all; return load == CraftLoad.BigBomb ? 0 : 1;
        static bool Hung(in CraftSlot c, CraftLoad load) => c.Load == load && c.Passes > 0;
    }

    /// <summary>What one piece of work takes out of the stores.</summary>
    private (int Shells, int Coal, int Rockets, int Iron) JobPrice(BayJob job, in CraftSlot c, CraftLoad load)
    {
        switch (job)
        {
            case BayJob.Coal: return (0, Math.Max(0, CraftKindOf(c).Coal), 0, 0);
            case BayJob.Belts: load = CraftLoad.Cannon; break;
            case BayJob.Hang or BayJob.TakeOff: break;
            case BayJob.Rounds: var v = _d.Cover; return c.Rounds < v.Rounds ? ((int)MathF.Ceiling(Math.Max(0, v.Shells) * Math.Clamp(1 - c.Rounds / (float)Math.Max(1, v.Rounds), 0, 1)), 0, 0, 0) : (0, 0, Math.Max(0, v.Rockets - c.Rockets), 0); // first its gun, then its pods: one never waits for the other's goods
            default: return default;
        }
        return LoadRow(load) is { } r ? (r.Shells, r.Coal, r.Rockets, r.Iron) : default;
    }
    /// <summary>The hangar's store, and for iron the shared stock, can pay it; else what is short.</summary>
    private BayWait ShortOf(Structure s, in (int Shells, int Coal, int Rockets, int Iron) p) => s.Has[(int)Good.Shells] < p.Shells ? BayWait.Shells : s.Has[(int)Good.Coal] < p.Coal ? BayWait.Coal : s.Has[(int)Good.Rockets] < p.Rockets ? BayWait.Rockets : p.Iron > 0 && !CanPay(Side.Humans, new Cost(p.Iron, 0, 0, 0)) ? BayWait.Iron : BayWait.None;
    /// <summary>It is taken out (way 1), or put back (way -1).</summary>
    private void GoodsMove(Structure s, in (int Shells, int Coal, int Rockets, int Iron) p, int way)
    {
        Move(Good.Shells, p.Shells); Move(Good.Coal, p.Coal); Move(Good.Rockets, p.Rockets); if (p.Iron > 0) { if (way > 0) Pay(Side.Humans, new Cost(p.Iron, 0, 0, 0)); else PayBack(Side.Humans, new Cost(p.Iron, 0, 0, 0)); }
        void Move(Good g, int n) { if (n == 0) return; s.Has[(int)g] -= n * way; _w!.Out[(int)Side.Humans, (int)g] += n * way; }
    }

    /// <summary>The work in hand at a bay stops: what was taken for it goes back to the store. s null: its hangar is gone, and the goods with it.</summary>
    private void JobStops(ref BaySlot y, Structure? s)
    {
        if (y.Paid && s is not null && CraftAt(y.Craft) is var k and >= 0) GoodsMove(s, JobPrice(y.Job, _craft[k], y.Hangs), -1); y.Job = BayJob.None; y.Done = y.Time = y.Left = 0; y.Paid = false;
    }

    /// <summary>The load bay b's Sparrow should have under its wings. Cannon: nothing but its cannon. Crew: nothing it could have now. s null: what the store holds isn't asked.</summary>
    private CraftLoad LoadFor(int k, in BaySlot y, Structure? s)
    {
        ref readonly var c = ref _craft[k]; if (y.Want == CraftLoad.Cannon || y.Want != CraftLoad.Crew && LoadOpen(y.Want) && PassesFor(c, y.Want) > 0) return y.Want; if (y.Fixed == CraftLoad.Cannon || y.Fixed != CraftLoad.Crew && LoadOpen(y.Fixed) && PassesFor(c, y.Fixed) > 0) return y.Fixed;
        if (Laden(c) && c.Passes > 0 && PassesFor(c, c.Load) > 0) return c.Load; if (s is null) return CraftLoad.Crew; if (y.Job == BayJob.Hang) return y.Hangs;
        Span<int> have = stackalloc int[8]; have.Clear(); for (var j = 0; j < _craft.Length; j++) if (j != k && _craft[j].Number != 0 && _craft[j].Passes > 0 && Laden(_craft[j])) have[(int)_craft[j].Load]++; // how many have each already, or get it now
        for (var j = 0; j < _bays.Length; j++) if (_bays[j].Job == BayJob.Hang && _bays[j].Craft != c.Number && CraftAt(_bays[j].Craft) is var o and >= 0 && _craft[o].Passes == 0) have[(int)_bays[j].Hangs & 7]++; var best = CraftLoad.Crew; var least = float.MaxValue; var paid = false;
        for (var l = CraftLoad.Bombs; l <= CraftLoad.BigBomb; l++)
        {
            if (LoadRow(l) is not { Mix: > 0 } r || !LoadOpen(l) || PassesFor(c, l) <= 0) continue; var pays = ShortOf(s, JobPrice(BayJob.Hang, c, l)) == BayWait.None; if (paid && !pays) continue; var share = (have[(int)l] + 1) / (float)r.Mix; if (pays && !paid || share < least) { least = share; best = l; paid = pays; }
        }
        return best;
    }

    /// <summary>The next thing to do to aircraft k in its bay. s: only what that store can pay, and wait says what is short for the first that it can't; null: whatever is left to do. hangs: which load. None: it is ready,
    /// or (wait) it stands still.</summary>
    private BayJob NextJob(int k, in BaySlot y, Structure? s, out CraftLoad hangs, out BayWait wait)
    {
        ref readonly var c = ref _craft[k]; var a = CraftKindOf(c); hangs = CraftLoad.Crew; wait = BayWait.None; if (!Whole(c)) return BayJob.Mend; if (!c.Coal && Pays(BayJob.Coal, c, CraftLoad.Crew, ref wait)) return BayJob.Coal; if (c.Boxes < a.Boxes) return BayJob.Box;
        if (c.Kind == CraftKind.Billygoat) return RoundsLeft(c) > 0 && Pays(BayJob.Rounds, c, CraftLoad.Crew, ref wait) ? BayJob.Rounds : BayJob.None;
        if (!NeedsRun(a)) return BayJob.None; var want = LoadFor(k, y, s); hangs = want; var passes = PassesFor(c, want); if (Laden(c) && c.Passes > 0 && (want != CraftLoad.Crew && want != c.Load || c.Passes > passes && want == c.Load)) { hangs = c.Load; return BayJob.TakeOff; }
        if (c.Belts < CannonPasses && Pays(BayJob.Belts, c, CraftLoad.Cannon, ref wait)) return BayJob.Belts; if (want > CraftLoad.Cannon && c.Passes < passes && Pays(BayJob.Hang, c, want, ref wait)) return BayJob.Hang; return BayJob.None;
        bool Pays(BayJob job, in CraftSlot c, CraftLoad load, ref BayWait wait) { if (s is null) return true; var what = ShortOf(s, JobPrice(job, c, load)); if (wait == BayWait.None) wait = what; return what == BayWait.None; }
    }

    /// <summary>A Billygoat's fillings still to do: its gun, its pods (once rockets can be made).</summary>
    private int RoundsLeft(in CraftSlot c) => (c.Rounds < _d.Cover.Rounds ? 1 : 0) + (RocketsOpen() && c.Rockets < _d.Cover.Rockets ? 1 : 0);
    /// <summary>Nothing is left to do to aircraft k, wherever it stands: whole, coaled, filled and hung as its bay wants it.</summary>
    private bool AllDone(int k) => BayOf(k) is var j and >= 0 && NextJob(k, _bays[j], null, out _, out _) == BayJob.None;
    /// <summary>The place in _bays of aircraft k's bay, or -1.</summary>
    private int BayOf(int k) => HangarAt(_craft[k].Hangar) is var h and >= 0 ? h * 2 + _craft[k].Bay : -1;

    /// <summary>The seconds one piece of work takes with all the labourers there (mending: so many health a second, NextJob).</summary>
    private float JobTime(BayJob job)
    {
        var d = _d.Craft; var t = job switch { BayJob.Coal => d.CoalTime, BayJob.Box => d.ClinkerTime, BayJob.Belts => d.BeltTime, BayJob.Hang => d.LoadTime, BayJob.TakeOff => d.OffTime, BayJob.Rounds => _d.Cover.Reload / 2 /* its gun, and as long its pods */, _ => 0 }; return MathF.Max(0.5f, t * (GroundCrews ? Math.Clamp(d.Crews, 0.1f, 1) : 1));
    }

    /// <summary>The seconds until aircraft k is ready if load hangs under it (Crew: whatever its bay wants), with all the labourers there, from what it has on it now.</summary>
    private float ReadyIn(int k, CraftLoad load = CraftLoad.Crew)
    {
        var j = BayOf(k); if (j < 0) return float.MaxValue; ref readonly var c = ref _craft[k]; ref readonly var y = ref _bays[j]; var a = CraftKindOf(c); var t = Whole(c) ? 0 : MathF.Max(0, a.Health - c.Hp) / MathF.Max(1, _d.Craft.Mend); if (!c.Coal) t += JobTime(BayJob.Coal); t += Math.Max(0, a.Boxes - c.Boxes) * JobTime(BayJob.Box);
        if (c.Kind == CraftKind.Billygoat) { t += RoundsLeft(c) * JobTime(BayJob.Rounds); }
        else if (NeedsRun(a))
        {
            if (load == CraftLoad.Crew) load = y.Job == BayJob.Hang ? y.Hangs : LoadFor(k, y, HangarOf(j / 2)); t += Math.Max(0, CannonPasses - c.Belts) * JobTime(BayJob.Belts); var has = Laden(c) ? c.Passes : 0; var want = PassesFor(c, load); if (load == CraftLoad.Crew) want = has;
            if (has > 0 && c.Load != load && load != CraftLoad.Crew) { t += has * JobTime(BayJob.TakeOff); has = 0; } t += has > want ? (has - want) * JobTime(BayJob.TakeOff) : (want - has) * JobTime(BayJob.Hang);
        }
        return y.Job is BayJob.None or BayJob.Mend ? t : MathF.Max(0, t - y.Done);
    }

    /// <summary>For strike (78): no ready Sparrow has this load: the seconds until the one that can have it soonest does, and begin: it is given it now (BaySlot.Want, kept until it has flown). k: which, -1 (and -1 s)
    /// none can. Never one whose load the player fixed to another, nor one that has a task. The one that waits beside the strip, or goes there, counts too: BesideTurn sends it in, and its way back is in the seconds.</summary>
    private float HangsFor(CraftLoad load, bool begin, out int k)
    {
        k = -1; var best = float.MaxValue; if (!LoadOpen(load)) return -1; for (var h = 0; h < _hangars.Length; h++)
        {
            if (HangarOf(h) is not { Stands: true, Doomed: false, Alight: <= 0 } s) continue; for (var b = 0; b < 2; b++)
            {
                ref readonly var y = ref _bays[h * 2 + b]; if (CraftAt(y.Craft) is not (var j and >= 0) || _craft[j].Hp <= 0 || !NeedsRun(CraftKindOf(_craft[j])) || !(InBay(_craft[j], _hangars[h]) || _craft[j].Beside || _craft[j].Goes == CraftGoes.Beside) || _craft[j].Task != CraftTask.None || _strike[j].Call != 0 /* v0310-strike: kept for a line already */ || y.Fixed != CraftLoad.Crew && y.Fixed != load || load > CraftLoad.Cannon && PassesFor(_craft[j], load) <= 0) continue;
                if (!(Laden(_craft[j]) && _craft[j].Load == load && _craft[j].Passes > 0) && ShortOf(s, JobPrice(load == CraftLoad.Cannon ? BayJob.Belts : BayJob.Hang, _craft[j], load)) != BayWait.None) continue; var t = ReadyIn(j, load) + WayBack(_craft[j], _hangars[h]); if (t < best) { best = t; k = j; }
            }
        }
        if (k < 0) return -1; if (begin) { ref var y = ref _bays[BayOf(k)]; if (y.Job is BayJob.Hang or BayJob.TakeOff && y.Hangs != load) JobStops(ref y, HangarOf(BayOf(k) / 2)); y.Want = load; } return best;
    }

    /// <summary>The seconds until a Sparrow that waits beside the strip, or is on its way there, is in its bay again, the lane being free. In its bay: 0.</summary>
    private float WayBack(in CraftSlot c, in HangarSlot g)
    {
        if (InBay(c, g)) return 0; var p = BayPoint(g, c.Bay, ApronOut); var way = (Dist(c.X, c.Z, p.X, p.Y) / MathF.Max(0.5f, _d.Craft.Taxi) + 4) * (c.Goes == CraftGoes.Beside ? 1 : 2); return way + 6 + (ApronOut - ParkAt(c.Kind)) / MathF.Max(0.1f, _d.Hangar.Winch);
    }

    // ---- The work, once a second

    /// <summary>One bay of a standing hangar for one second. share: how many of its labourers are there (0..1).</summary>
    private void BayWorks(int h, int b, Structure s, float share)
    {
        ref var y = ref _bays[h * 2 + b]; var k = CraftAt(y.Craft); if (k < 0) return; ref var c = ref _craft[k]; if (c.Hp <= 0) return; /* lost: StepCraft takes it away in this very tick, and nobody mends it before */ y.Wait = BayWait.None; if (!InBay(c, _hangars[h])) { JobStops(ref y, s); if (Aloft(c)) y.Want = CraftLoad.Crew; return; }
        if (s.Alight > 0 || s.Doomed) { JobStops(ref y, s); y.State = BayState.Waiting; if (s.Alight > 0) y.Wait = BayWait.Fire; c.Doing = CraftDoing.Parked; return; }
        if (y.Job == BayJob.None)
        {
            y.Job = NextJob(k, y, s, out var hangs, out var wait); y.Done = 0; if (y.Job == BayJob.None) { y.Wait = wait; y.State = wait == BayWait.None ? BayState.Ready : BayState.Waiting; y.Left = 0; c.Doing = CraftDoing.Parked; return; }
            y.Hangs = hangs; y.Time = JobTime(y.Job); if (share > 0 && y.Job is not (BayJob.Mend or BayJob.TakeOff or BayJob.Box)) { GoodsMove(s, JobPrice(y.Job, c, hangs), 1); y.Paid = true; } else if (share <= 0) { y.Job = BayJob.None; y.Wait = BayWait.Hands; y.State = BayState.Waiting; y.Left = ReadyIn(k); c.Doing = CraftDoing.Parked; return; }
        }
        y.State = y.Job == BayJob.Mend ? BayState.Mending : BayState.Loading; c.Doing = CraftDoing.Readying; if (share <= 0) { y.State = BayState.Waiting; y.Wait = BayWait.Hands; y.Left = ReadyIn(k); return; }
        if (y.Job == BayJob.Mend) { var full = CraftKindOf(c).Health; c.Hp = MathF.Min(full, c.Hp + _d.Craft.Mend * share); y.Done += share; y.Time = y.Done + (full - c.Hp) / MathF.Max(1, _d.Craft.Mend); if (c.Hp >= full - 0.5f) { c.Hp = full; c.EnginesOut = 0; y.Job = BayJob.None; } }
        else { y.Done += share; if (y.Done >= y.Time) { JobDone(ref y, ref c, s); y.Job = BayJob.None; y.Paid = false; y.Done = 0; } } y.Left = ReadyIn(k) / MathF.Max(0.1f, share);
    }

    private void JobDone(ref BaySlot y, ref CraftSlot c, Structure s)
    {
        switch (y.Job)
        {
            case BayJob.Coal: c.Coal = true; break;
            case BayJob.Box: c.Boxes++; break;
            case BayJob.Belts: c.Belts++; break;
            case BayJob.Rounds: if (c.Rounds < _d.Cover.Rounds) c.Rounds = _d.Cover.Rounds; else c.Rockets = Math.Max(c.Rockets, _d.Cover.Rockets); break;
            case BayJob.Hang: if (c.Load != y.Hangs) { c.Load = y.Hangs; c.Passes = 0; } c.Passes++; break;
            case BayJob.TakeOff: GoodsMove(s, JobPrice(BayJob.TakeOff, c, c.Load), -1); if (c.Passes > 0) c.Passes--; if (c.Passes == 0) c.Load = CraftLoad.Crew; break;
        }
    }

    /// <summary>StepHangars, once a second: its labourers are counted and sent to their places, and both bays go on.</summary>
    private void HangarWorks(int h, Structure s)
    {
        Span<int> men = stackalloc int[40]; var n = 0; var there = 0; var w = _haul.WorksAt; for (var u = 0; u < w.Length && u < WorkerSlots; u++) // 40: the most its row may ask for (settings.json "*.crew")
        {
            if (w[u] != s.Number) continue; ref readonly var b = ref _b[FirstWorker + u]; if (!b.Able || b.Broken || b.Role != Role.Hand || HandFleeing(u)) continue; if (n < men.Length) men[n++] = u; if (InYard(s, b.X, b.Z)) there++;
        }
        var share = Math.Clamp(there / (float)Math.Max(1, KindOf(s).Crew), 0, 1); for (var b = 0; b < 2; b++) BayWorks(h, b, s, share); HandsPlaced(h, s, men[..n]);
    }
    /// <summary>x, z lies on a hangar's floor, its apron or close round it: a labourer there is at his work, wherever on it. Any other building: no. Any thread.</summary>
    private bool InYard(Structure s, float x, float z)
    {
        if (!IsHangar(KindOf(s))) return false; float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z, u = dx * c - dz * n, v = dx * n + dz * c; return MathF.Abs(u) < KindOf(s).HalfWide + 2 && v > -_d.Hangar.Deep / 2 - 2 && v < _d.Hangar.Deep / 2 + _d.Hangar.Apron;
    }

    // ---- Its labourers at work. Task.Other of a labourer on his way to or at such a place: HangarWork + 64 * what he does there (HandActs) + the way he faces (a 64th of a turn each). So there is no list to clear.

    private const int HangarWork = 1 << 24, HandWaits = 0, HandWork = 1, HandPush = 2, HandHang = 3, HandWinch = 4, HandStands = 5, HandMends = 6;
    private static readonly Act[] HandActs = [Act.Idle, Act.Work, Act.PushTrolley, Act.HangBomb, Act.TurnWinch, Act.AtPost, Act.Work];
    /// <summary>Metres a second behind a trolley: the clip's own pace.</summary>
    private const float TrolleyPace = 1.36f;

    /// <summary>Each of these labourers gets his place and his work: two at the winch while an aircraft is drawn in, the rest shared between the bays that are worked on.</summary>
    private void HandsPlaced(int h, Structure s, ReadOnlySpan<int> men)
    {
        ref readonly var g = ref _hangars[h]; Span<int> at = stackalloc int[men.Length]; Span<int> many = stackalloc int[2]; at.Fill(-1); var first = 0; var burns = s.Alight > 0 || s.Doomed;
        for (var b = 0; b < 2 && !burns; b++)
        {
            if (CraftAt(_bays[h * 2 + b].Craft) is not (var k and >= 0) || _craft[k].Hangar != g.Number || _craft[k].Goes is not (CraftGoes.Apron or CraftGoes.Back)) continue; var turns = _craft[k].Aim == CraftAim.Winch && _craft[k].Speed > 0;
            for (var i = 0; i < 2 && first < men.Length; i++) { var p = BayPoint(g, b, WinchAt - WinchStand); var aside = HangarSide(g, i == 0 ? -WinchGrip : WinchGrip); HandSent(men[first], p.X + aside.X, p.Y + aside.Y, turns ? HandWinch : HandStands, g.Yaw); at[first++] = -2; } // both begin in the same second: the two cranks are one shaft
        }
        bool w0 = !burns && Works(h, 0), w1 = !burns && Works(h, 1); var pair = w0 && _bays[h * 2].Job == BayJob.Hang || !(w1 && _bays[h * 2 + 1].Job == BayJob.Hang) ? 0 : 1; // the bay where two must lift together has the odd man
        for (var n = first; n < men.Length; n++) { if (!w0 && !w1) break; var b = w0 && w1 ? (n - first) % 2 == 0 ? pair : 1 - pair : w0 ? 0 : 1; if (many[b] >= 3) continue; at[n] = b; many[b]++; } // there are three places at a bay: who is over stands ready, and counts (HangarWorks)
        Span<int> seen = stackalloc int[2]; for (var n = first; n < men.Length; n++)
        {
            var b = at[n]; if (b < 0) { var stand = HangarStand(s, n); HandSent(men[n], stand.X, stand.Y, HandWaits, g.Yaw); continue; } var i = seen[b]++; ref readonly var y = ref _bays[h * 2 + b]; var k = CraftAt(y.Craft);
            var (u, v, face, what) = HandPlace(y.Job, y.Hangs, _craft[k].Kind, b, i, many[b], Math.Clamp(y.Done / MathF.Max(0.1f, y.Time), 0, 1)); var p = HangarPoint(g, u, v);
            if (what == HandHang && !(HandThere(men[n], p) && Other(men, at, n, b) is var o and >= 0 && HandThere(men[o], Mate(g, _craft[k].Kind, y, b, 1 - i, many[b])))) what = HandStands; HandSent(men[n], p.X, p.Y, what, g.Yaw + face); // both lift in the same second
        }
        bool Works(int h, int b) => _bays[h * 2 + b].Job != BayJob.None && CraftAt(_bays[h * 2 + b].Craft) is var k and >= 0 && InBay(_craft[k], _hangars[h]);
        static int Other(ReadOnlySpan<int> men, ReadOnlySpan<int> at, int n, int b) { for (var j = 0; j < men.Length; j++) if (j != n && at[j] == b) return j; return -1; }
        static Vector2 Mate(in HangarSlot g, CraftKind kind, in BaySlot y, int b, int i, int many) { var (u, v, _, _) = HandPlace(y.Job, y.Hangs, kind, b, i, many, Math.Clamp(y.Done / MathF.Max(0.1f, y.Time), 0, 1)); return HangarPoint(g, u, v); }
    }
    private static Vector2 HangarSide(in HangarSlot g, float u) => new(u * MathF.Cos(g.Yaw), -u * MathF.Sin(g.Yaw));
    private bool HandThere(int u, Vector2 p) { ref readonly var b = ref _b[FirstWorker + u]; return Dist(b.X, b.Z, p.X, p.Y) < 0.6f; }

    // The model's places again (assets/places/hangar.place, hangar_winch.place): the winch on a bay's line, the men behind it, each at his crank. +U and +V as in Hangar.cs.
    private const float WinchAt = -7.6f, WinchStand = 0.49f, WinchGrip = 0.85f;

    /// <summary>Where the i-th of so many labourers at bay b stands in the hangar's frame, the way he faces (0: out of the front) and what he does there; done: the share of the work that is done.</summary>
    private static (float U, float V, float Face, int What) HandPlace(BayJob job, CraftLoad load, CraftKind kind, int b, int i, int many, float done)
    {
        float s = b == 0 ? -1 : 1, x = s * BayAside, v = ParkAt(kind); const float In = MathF.PI, Right = MathF.PI / 2; // s: the outer side of the bay; the store and the middle wall are at -s
        switch (job)
        {
            case BayJob.Hang when load == CraftLoad.BigBomb: // its trolley goes in under the tail, the jacks lift it
                if (i == 0) return done < 0.2f ? (s * 2.2f, -3.15f, In, HandWork) : done < 0.45f ? (x, v - 5.5f, 0, HandPush) : (x + s * 1.1f, v - 1.2f, -s * Right, HandWork); return i == 1 ? (x - s * 1.1f, v - 1.2f, s * Right, done < 0.45f ? HandStands : HandWork) : (x + s * 2.2f, v - 4, In, HandStands);
            case BayJob.Hang or BayJob.TakeOff: // a man at each end of the bomb, under the inner wing and then the outer one
            {
                if (job == BayJob.Hang && i == 0 && done < 0.3f) return done < 0.12f ? (s * 2.2f, -6.4f, In, HandWork) : (x - s * 2.75f, v - 5.6f, 0, HandPush); if (i > 1) return (x + s * 1.8f, v + 4, -s * Right, HandWork);
                var hook = x + (done < 0.65f ? -s : s) * 2.75f; var does = job == BayJob.TakeOff || many < 2 ? HandWork : done < 0.3f ? HandStands : HandHang; return i == 0 ? (hook, v + 0.03f - 0.9f, 0, does) : (hook, v + 0.03f + 0.9f, In, does);
            }
            case BayJob.Belts or BayJob.Rounds: // a trolley of belts to the nose
                if (i == 0) return done < 0.15f ? (s * 4.75f, -7.4f, In, HandWork) : done < 0.6f ? (x - s * 2.2f, v + 3.6f, 0, HandPush) : (x - s * 1.4f, v + 4.4f, s * Right, HandWork); return i == 1 ? (x + s * 1.4f, v + 4.4f, -s * Right, HandWork) : (x + s * 1.6f, v + 2.6f, -s * Right, HandWork);
            case BayJob.Coal: // into its back
                if (i == 0) return done < 0.25f ? (s * 11.6f, -6.4f, In, HandWork) : done < 0.6f ? (x + s * 1.6f, v - 4.4f, -s * Right, HandPush) : (x + s * 1.4f, v - 4.2f, -s * Right, HandWork); return i == 1 ? (x - s * 1.4f, v - 4.2f, s * Right, HandWork) : (x + s * 2.6f, v - 5, -s * Right, HandStands);
            case BayJob.Box: return ((i & 1) == 0 ? x + s * 1.2f : x - s * 1.2f, v - 4.6f - i / 2, (i & 1) == 0 ? -s * Right : s * Right, HandWork);
            default: return i == 0 ? (x + s * 1.7f, v + 2.4f, -s * Right, HandMends) : i == 1 ? (x - s * 1.7f, v - 2.2f, s * Right, HandMends) : (x + s * 1.5f, v - 3.6f, -s * Right, HandMends);
        }
    }

    /// <summary>Labourer u is to stand at x, z, facing that way, and do that there. Told again only when it changes.</summary>
    private void HandSent(int u, float x, float z, int what, float yaw)
    {
        var face = (int)MathF.Round(yaw / MathF.Tau * 64) & 63; var code = HangarWork + what * 64 + face; var i = FirstWorker + u; ref var t = ref _task[i]; ref readonly var b = ref _b[i]; if (t.Duty == Duty.Go && t.Other == code && Dist(t.X, t.Z, x, z) < 0.05f) return;
        t = new Task { Duty = Duty.Go, X = x, Z = z, Node = -1, Other = code, Way = Dist(b.X, b.Z, x, z) < 80 ? 0 : 1 + WayAsk(x, z, _tick, b.X, b.Z) };
    }

    /// <summary>Hand, for a labourer HandSent has sent: he walks there (a trolley before him: at its pace), turns, and does his work. His own thread: he writes only himself.</summary>
    private void HangarHand(int i, ref Body b, ref Task t)
    {
        var code = t.Other - HangarWork; var what = Math.Clamp(code >> 6, 0, HandActs.Length - 1); var kind = _d.Kinds[b.Kind]; var far = Dist(b.X, b.Z, t.X, t.Z); var push = what == HandPush && far < 25; b.Job = what == HandMends ? BodyJob.Mending : what == HandWaits ? BodyJob.Crew : BodyJob.LoadingAircraft; b.JobOf = 0;
        if (what == HandWaits && (uint)(i - FirstWorker) < (uint)_haul.WorksSlot.Length && (uint)_haul.WorksSlot[i - FirstWorker] < (uint)_w!.Buildings.Count) b.JobOf = (ushort)_w.Buildings[_haul.WorksSlot[i - FirstWorker]].Kind;
        if (!GoTo(i, ref b, t.X, t.Z, -1, push ? TrolleyPace : (far > 20 ? kind.Run : kind.Walk) * b.Pace, 0.4f)) { Do(ref b, push ? Act.PushTrolley : far > 20 ? Act.Run : Act.Walk); return; }
        Move(i, ref b, 0, 0, false); b.Yaw = b.AimYaw = Turn(b.Yaw, (code & 63) * MathF.Tau / 64, 4 * Dt); Do(ref b, what == HandPush ? Act.Work : HandActs[what]);
    }

    // ---- It burns

    /// <summary>Once a second while it is alight: its coal makes the fire hotter (hangar.burns with the store full) and burns away with it, and what stands in the bays is hurt (hangar.fire). It may fall: its slot is free then.</summary>
    private void HangarBurns(int h, Structure s)
    {
        for (var b = 0; b < 2; b++) if (CraftAt(_bays[h * 2 + b].Craft) is var k and >= 0 && InBay(_craft[k], _hangars[h])) HurtCraft(k, _d.Hangar.Fire); var coal = s.Has[(int)Good.Coal]; if (coal <= 0) return;
        s.Hp -= FullHp(s) * Math.Clamp(Bu.Hurt, 0, 1) * MathF.Max(0, _d.Hangar.Burns - 1) * MathF.Min(1, coal / (float)Math.Max(1, _d.Hangar.Coal)); s.Has[(int)Good.Coal]--; _w!.Out[(int)Side.Humans, (int)Good.Coal]++; if (s.Hp <= 0) { s.Hp = 0; Wreck(s); }
    }
    /// <summary>CatchFromFires: a fire on the ground at x, z, r across its radius, lights it. A hangar is earth and iron: only a fire that reaches the store at its back does, so an aircraft burning in one bay doesn't burn
    /// the one in the next. Any other building: yes.</summary>
    private bool FireTakes(Structure s, float x, float z, float r) => !IsHangar(KindOf(s)) || (x - s.X) * MathF.Sin(s.Yaw) + (z - s.Z) * MathF.Cos(s.Yaw) - r < StoreFront;
    /// <summary>The front of its store, along z (the model's).</summary>
    private const float StoreFront = -5.5f;

    // ---- One that set down in the field

    /// <summary>Once a second: one that stands hurt where nobody can draw it in, in the field or (a Sparrow) at a strip where it has no bay, is patched by its own crew (craft.patch health a second) until it is fit to
    /// fly home (craft.hurtHome): then GoIn sends it.</summary>
    private void FieldMends()
    {
        for (var k = 0; k < _craft.Length; k++)
        {
            ref var c = ref _craft[k]; if (c.Number == 0 || c.Hp <= 0 || Aloft(c) || Downed(c.Doing) || c.Goes != CraftGoes.Nowhere || c.Aim != CraftAim.Stay || HangarAt(c.Hangar) is var h and >= 0 && (NeedsRun(CraftKindOf(c)) ? _hangars[h].Strip == c.Strip : InBay(c, _hangars[h]))) continue;
            var fit = CraftKindOf(c).Health * Math.Clamp(_d.Craft.HurtHome, 0, 1); if (c.Hp < fit) c.Hp = MathF.Min(fit, c.Hp + MathF.Max(0.1f, _d.Craft.Patch)); if (c.Hp >= fit) c.EnginesOut = 0;
        }
    }
}
