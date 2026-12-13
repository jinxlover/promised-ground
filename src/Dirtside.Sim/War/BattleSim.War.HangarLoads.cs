using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-hangar, issue 77, second half; docs/v0310/20-aircraft-plan.md 4.5, 4.6, 4.8 and 9): what is done to an aircraft in its bay: mended, coaled, its boxes of clinker and its cannon filled, a load
// hung pass by pass, a Billygoat's gun and pods filled. The goods come out of the hangar's own store as each piece of work begins. Both bays are worked on at once, each as fast as the labourers there allow: one
// never waits for the other. With fewer labourers it goes slower, with none nothing is done. Then: those labourers at work (who stands where, and which clip), and a hangar that burns.
// v0310-trolley: the clock of a piece of work (Done) goes on only while its men are where it is done, or have hold of its trolley (WorkGoes); who they are is kept (Hand0 to Hand2), so they go straight from one piece to the
// next. If they can't come others are sent, and after hangar.waits seconds it goes on without them. The seconds told (ReadyIn) have the walks in them.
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
        if (y.Paid && s is not null && CraftAt(y.Craft) is var k and >= 0) GoodsMove(s, JobPrice(y.Job, _craft[k], y.Hangs), -1); y.Job = BayJob.None; y.Done = y.Time = y.Left = y.Late = 0; y.Paid = y.Sent = y.Holds = false; // the trolley stands where he had it last (CartAt)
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

    /// <summary>The seconds until aircraft k is ready if load hangs under it (Crew: whatever its bay wants), from what it has on it now: the work, with that share of the labourers there, and the walks of the man who leads it,
    /// from where he is now (v0310-trolley).</summary>
    private float ReadyIn(int k, CraftLoad load = CraftLoad.Crew, float share = 1)
    {
        var j = BayOf(k); if (j < 0) return float.MaxValue; ref readonly var c = ref _craft[k]; var v = _bays[j]; /* a copy: the work is gone through on it */ var a = CraftKindOf(c); share = Math.Clamp(share, 0.1f, 1); var at = new Vector2(0, NoseStand); if (v.Hand0 > 0) at = HandAt(_hangars[j / 2], v.Hand0 - 1);
        var t = Whole(c) ? 0 : MathF.Max(0, a.Health - c.Hp) / MathF.Max(1, _d.Craft.Mend) / share; int coal = c.Coal ? 0 : 1, boxes = Math.Max(0, a.Boxes - c.Boxes), rounds = 0, off = 0, belts = 0, hang = 0;
        if (c.Kind == CraftKind.Billygoat) rounds = RoundsLeft(c);
        else if (NeedsRun(a))
        {
            if (load == CraftLoad.Crew) load = v.Job == BayJob.Hang ? v.Hangs : LoadFor(k, v, HangarOf(j / 2)); belts = Math.Max(0, CannonPasses - c.Belts); var has = Laden(c) ? c.Passes : 0; var want = PassesFor(c, load); if (load == CraftLoad.Crew) want = has;
            if (has > 0 && c.Load != load && load != CraftLoad.Crew) { off = has; has = 0; } off += Math.Max(0, has - want); hang = Math.Max(0, want - has);
        }
        var goes = v.Job switch { BayJob.Coal => coal-- > 0, BayJob.Box => boxes-- > 0, BayJob.Rounds => rounds-- > 0, BayJob.Belts => belts-- > 0, BayJob.TakeOff => off-- > 0, BayJob.Hang => v.Hangs == load && hang-- > 0, _ => false }; // the piece in hand first, if it is still wanted
        if (goes) t += WorkTakes(ref v, ref at, c.Kind, j & 1, share); v.Holds = false;
        t += Many(BayJob.Coal, CraftLoad.Crew, coal, ref v, ref at, c.Kind, j & 1, share) + Many(BayJob.Box, CraftLoad.Crew, boxes, ref v, ref at, c.Kind, j & 1, share) + Many(BayJob.Rounds, CraftLoad.Crew, rounds, ref v, ref at, c.Kind, j & 1, share);
        return t + Many(BayJob.TakeOff, c.Load, off, ref v, ref at, c.Kind, j & 1, share) + Many(BayJob.Belts, CraftLoad.Cannon, belts, ref v, ref at, c.Kind, j & 1, share) + Many(BayJob.Hang, load, hang, ref v, ref at, c.Kind, j & 1, share); // as NextJob has them

        float Many(BayJob job, CraftLoad load, int n, ref BaySlot v, ref Vector2 at, CraftKind kind, int b, float share)
        {
            if (n <= 0) return 0; v.Job = job; v.Hangs = load; v.Time = JobTime(job); v.Done = 0; var first = WorkTakes(ref v, ref at, kind, b, share); if (n == 1) return first; v.Done = 0; return first + (n - 1) * WorkTakes(ref v, ref at, kind, b, share); // from the second on each begins where the last one ended
        }
    }

    /// <summary>The seconds the rest of the piece of work v.Job takes, the walks and all, for a man who is at at (the hangar's frame); at and the trolley are then where they will be.</summary>
    private float WorkTakes(ref BaySlot v, ref Vector2 at, CraftKind kind, int b, float share)
    {
        var rest = MathF.Max(0, v.Time - v.Done); if (v.Hand0 == 0 && v.Late >= 2 && v.Late < HandsWait) { var waits = HandsWait - v.Late; v.Late = HandsWait; return waits + rest / share; } if (v.Late >= HandsWait) return rest / share; /* nobody comes: it goes on without them */
        var (cart, fetched, brought, side) = WorkParts(v.Job, v.Hangs); var part = PartOf(v); var t = 0f; var walk = MathF.Max(0.5f, _d.Kinds[LabourerKind].Walk); var time = v.Time;
        if (cart >= 0 && part < brought)
        {
            if (!v.Holds && CartAt(ref v, cart) is var left and not 0) { t += Walks(ref at, SpotAt(left), walk); v.Holds = true; } // it stands somewhere: he goes there first, and takes it along
            if (part < fetched || !v.Holds) { t += Walks(ref at, Stands(v, kind, b, 0), v.Holds ? TrolleyPace : walk); if (part < fetched) { t += Secs((fetched - part) * time, share); part = fetched; } }
            t += MathF.Max(Walks(ref at, Stands(v, kind, b, fetched), TrolleyPace), Secs((brought - part) * time, share)); CartAt(ref v, cart) = Spot(at); v.Holds = false; part = brought;
        }
        while (part < 1) { var to = part < side ? side : 1; t += Walks(ref at, Stands(v, kind, b, part), walk) + Secs((to - part) * time, share); part = to; } return t;

        static Vector2 Stands(in BaySlot v, CraftKind kind, int b, float part) { var (x, z, _, _) = HandPlace(v.Job, v.Hangs, kind, b, 0, 2, part); return new(x, z); }
        static float Walks(ref Vector2 at, Vector2 to, float pace) { var d = Vector2.Distance(at, to); at = to; return d < HandNearIt ? 0 : d / pace + 0.5f; } // half a second: he is seen there once a second
        static float Secs(float work, float share) => MathF.Ceiling(work / share - 0.01f);
    }

    /// <summary>For strike (78): no ready Sparrow has this load: the seconds until the one that can have it soonest does, and begin: it is given it now (BaySlot.Want, kept until it has flown). k: which, -1 (and -1 s)
    /// none can. Never one whose load the player fixed to another, nor one that has a task. The one that waits beside the strip, or goes there, counts too: BesideTurn sends it in, and its way back is in the seconds.</summary>
    private float HangsFor(CraftLoad load, bool begin, out int k)
    {
        k = -1; var best = float.MaxValue; if (!LoadOpen(load)) return -1; for (var h = 0; h < _hangars.Length; h++)
        {
            if (HangarOf(h) is not { Stands: true, Doomed: false, Alight: <= 0 }) continue; for (var b = 0; b < 2; b++)
            {
                ref readonly var y = ref _bays[h * 2 + b]; if (CraftAt(y.Craft) is not (var j and >= 0) || _craft[j].Hp <= 0 || !NeedsRun(CraftKindOf(_craft[j])) || !(InBay(_craft[j], _hangars[h]) || _craft[j].Beside || _craft[j].Goes == CraftGoes.Beside) || _craft[j].Task != CraftTask.None || _strike[j].Call != 0 /* v0310-strike: kept for a line already */ || y.Fixed != CraftLoad.Crew && y.Fixed != load || Grounded(j, load) != CraftWhy.None /* v0310-strike: it can't be hung, or it couldn't leave with it */) continue;
                var t = ReadyIn(j, load) + WayBack(_craft[j], _hangars[h]); if (t < best) { best = t; k = j; }
            }
        }
        if (k < 0) return -1; if (begin) { ref var y = ref _bays[BayOf(k)]; if (y.Job == BayJob.Hang && y.Hangs != load || y.Job == BayJob.TakeOff && y.Hangs == load /* what must come off in any case goes on coming off */) JobStops(ref y, HangarOf(BayOf(k) / 2)); y.Want = load; } return best;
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
        var begins = y.Job == BayJob.None; if (begins && !JobBegins(ref y, k, s, share)) return; c.Doing = CraftDoing.Readying; if (share <= 0) { y.State = BayState.Waiting; y.Wait = BayWait.Hands; y.Left = ReadyIn(k); return; } y.State = y.Job == BayJob.Mend ? BayState.Mending : BayState.Loading;
        if (y.Job == BayJob.Mend) { var full = CraftKindOf(c).Health; c.Hp = MathF.Min(full, c.Hp + _d.Craft.Mend * share); y.Done += share; y.Time = y.Done + (full - c.Hp) / MathF.Max(1, _d.Craft.Mend); if (c.Hp >= full - 0.5f) { c.Hp = full; c.EnginesOut = 0; y.Job = BayJob.None; if (!JobBegins(ref y, k, s, share)) return; } }
        else if (!begins) { WorkGoes(ref y, _hangars[h], c.Kind, b, share); if (y.Done >= y.Time) { JobDone(ref y, ref c, s); y.Job = BayJob.None; y.Paid = y.Holds = false; y.Done = 0; if (!JobBegins(ref y, k, s, share)) return; } } // the next piece at once, so its men go straight to it
        y.Left = ReadyIn(k, share: share);
    }

    /// <summary>The next piece of work for aircraft k in bay y is chosen, and its goods are taken. False: there is none, or it waits (the bay says why).</summary>
    private bool JobBegins(ref BaySlot y, int k, Structure s, float share)
    {
        ref var c = ref _craft[k]; y.Job = NextJob(k, y, s, out var hangs, out var wait); y.Done = 0; if (y.Job == BayJob.None) { y.Wait = wait; y.State = wait == BayWait.None ? BayState.Ready : BayState.Waiting; y.Left = y.Late = 0; y.Sent = false; c.Doing = CraftDoing.Parked; return false; }
        y.Hangs = hangs; y.Time = JobTime(y.Job); if (share <= 0) { y.Job = BayJob.None; y.Wait = BayWait.Hands; y.State = BayState.Waiting; y.Left = ReadyIn(k); c.Doing = CraftDoing.Parked; return false; }
        if (y.Job is not (BayJob.Mend or BayJob.TakeOff or BayJob.Box)) { GoodsMove(s, JobPrice(y.Job, c, hangs), 1); y.Paid = true; } y.State = y.Job == BayJob.Mend ? BayState.Mending : BayState.Loading; return true;
    }

    /// <summary>One second of a piece of work (not mending). It goes on only if the man who leads it is where it is done now, with his mate where two lift; while he brings the trolley, as long as he has it in his hands, and no
    /// further than that until he is there. Else Late counts: at half of hangar.waits others are sent (HandsPlaced), at the whole of it the work goes on without them, so a bay never stands for ever.</summary>
    private void WorkGoes(ref BaySlot y, in HangarSlot g, CraftKind kind, int b, float share)
    {
        var (cart, fetched, brought, side) = WorkParts(y.Job, y.Hangs); var part = PartOf(y); if (y.Hand0 == 0) y.Holds = false; var there = SeatThere(y, g, kind, b, 0); var goes = there; var brings = false;
        if (cart >= 0 && part < brought)
        {
            ref var at = ref CartAt(ref y, cart); if (y.Holds) { at = Spot(HandAt(g, y.Hand0 - 1)); if (part >= fetched) goes = brings = true; else if (there) { y.Holds = false; at = 0; } } // he brings it; or he draws it back to the store, and is there
            else if (part >= fetched || at != 0) { goes = false; y.Holds = there; } // it stands somewhere: he goes there, and takes its bar
        }
        else if (Pairs(y.Job) && y.Hand1 != 0 && !SeatThere(y, g, kind, b, 1)) goes = false;
        var edge = part < fetched ? fetched : part < brought ? brought : part < side ? side : 1; var end = edge * y.Time; var next = y.Done + share; if (next >= end - 0.001f) next = brings && !there ? MathF.Max(y.Done, end - 0.02f) : edge >= 1 ? y.Time : end + 0.001f; // never past the end of a part before its men are there
        if (goes && next > y.Done) { y.Done = next; y.Late = 0; y.Sent = false; if (cart >= 0 && PartOf(y) is var now) { if (part < fetched && now >= fetched) y.Holds = true; else if (part < brought && now >= brought) y.Holds = false; } return; }
        y.Late += 1; if (y.Late < HandsWait) return; y.Late = HandsWait; y.Done = MathF.Min(y.Time, y.Done + share); if (cart >= 0 && PartOf(y) >= brought) y.Holds = false; // a man who has the trolley keeps it: he may still come, and then it goes on with him
    }
    /// <summary>The seconds in a row a piece of work waits for its labourers (strip.json hangar.waits).</summary>
    private float HandsWait => MathF.Max(1, _d.Hangar.Waits);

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
        var share = Math.Clamp(there / (float)Math.Max(1, KindOf(s).Crew), 0, 1); SeatsKept(h, s, men[..n]); for (var b = 0; b < 2; b++) BayWorks(h, b, s, share); HandsPlaced(h, s, men[..n]);
    }
    /// <summary>x, z lies on a hangar's floor, its apron or close round it: a labourer there is at his work, wherever on it. Any other building: no. Any thread.</summary>
    private bool InYard(Structure s, float x, float z)
    {
        if (!IsHangar(KindOf(s))) return false; float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z, u = dx * c - dz * n, v = dx * n + dz * c; return MathF.Abs(u) < KindOf(s).HalfWide + 2 && v > -_d.Hangar.Deep / 2 - 2 && v < _d.Hangar.Deep / 2 + _d.Hangar.Apron;
    }

    // ---- Its labourers at work. Task.Other of a labourer on his way to or at such a place: HangarWork + 64 * what he does there (HandActs) + the way he faces (a 64th of a turn each). So there is no list to clear.

    private const int HangarWork = 1 << 24, HandWaits = 0, HandWork = 1, HandPush = 2, HandHang = 3, HandWinch = 4, HandStands = 5, HandMends = 6, HandDraws = 7;
    private static readonly Act[] HandActs = [Act.Idle, Act.Work, Act.PushTrolley, Act.HangBomb, Act.TurnWinch, Act.AtPost, Act.Work, Act.Work];
    /// <summary>Metres a second behind a trolley: the clip's own pace.</summary>
    private const float TrolleyPace = 1.36f;

    // Who works where is kept in the bay (Hand0 to Hand2), so nobody changes his work because another came or went.

    private static ref int HandSeat(ref BaySlot y, int i) { if (i == 0) return ref y.Hand0; if (i == 1) return ref y.Hand1; return ref y.Hand2; }
    private static ref int CartAt(ref BaySlot y, int n) { if (n == 0) return ref y.Cart0; if (n == 1) return ref y.Cart1; if (n == 2) return ref y.Cart2; return ref y.Cart3; }
    /// <summary>A place in a hangar's frame in one number, to the centimetre; never 0.</summary>
    private static int Spot(Vector2 p) { var v = (int)MathF.Round(Math.Clamp(p.X, -300, 300) * 100) << 16 | (ushort)(short)MathF.Round(Math.Clamp(p.Y, -300, 300) * 100); return v == 0 ? 1 : v; }
    private static Vector2 SpotAt(int v) => new((short)(v >> 16) / 100f, (short)v / 100f);
    private static float PartOf(in BaySlot y) => Math.Clamp(y.Done / MathF.Max(0.1f, y.Time), 0, 1);
    /// <summary>Two lift together, if there are two.</summary>
    private static bool Pairs(BayJob job) => job is BayJob.Hang or BayJob.TakeOff;
    private Vector2 HandAt(in HangarSlot g, int u) { ref readonly var b = ref _b[FirstWorker + u]; HangarFrom(g, b.X, b.Z, out var x, out var z); return new(x, z); }
    private bool SeatThere(in BaySlot y, in HangarSlot g, CraftKind kind, int b, int i) { var u = (i == 0 ? y.Hand0 : i == 1 ? y.Hand1 : y.Hand2) - 1; if (u < 0) return false; var (x, z, _, _) = SeatPlace(y, kind, b, i); return HandThere(u, HangarPoint(g, x, z)); }
    /// <summary>He is on its ground, and not one who found no way to where he was sent.</summary>
    private bool HandCan(int u, Structure s) { ref readonly var b = ref _b[FirstWorker + u]; ref readonly var t = ref _task[FirstWorker + u]; return InYard(s, b.X, b.Z) && (b.Job != BodyJob.Stuck || Dist(b.X, b.Z, t.X, t.Z) < HandNearIt); }

    /// <summary>Who isn't here any more (killed, fled, sent elsewhere), or can't get there, has no place at a bay.</summary>
    private void SeatsKept(int h, Structure s, ReadOnlySpan<int> men) { for (var b = 0; b < 2; b++) for (var i = 0; i < 3; i++) { ref var y = ref _bays[h * 2 + b]; var u = HandSeat(ref y, i) - 1; if (u >= 0 && !(men.Contains(u) && HandCan(u, s))) SeatLeft(ref y, _hangars[h], i); } }
    /// <summary>He leaves his place. The trolley he had in his hands stays there.</summary>
    private void SeatLeft(ref BaySlot y, in HangarSlot g, int i)
    {
        ref var seat = ref HandSeat(ref y, i); if (i == 0 && y.Holds) { y.Holds = false; if (seat > 0 && WorkParts(y.Job, y.Hangs).Cart is var n and >= 0) { ref var left = ref CartAt(ref y, n); var p = HandAt(g, seat - 1); if (left == 0 || Vector2.Distance(p, SpotAt(left)) < 2) left = Spot(p); } } seat = 0;
    }
    /// <summary>The nearest labourer to p (world) who has no work here: his place among them + 1, or 0.</summary>
    private int HandFor(int h, Structure s, ReadOnlySpan<int> men, ReadOnlySpan<int> winch, Vector2 p)
    {
        var best = 0; var bd = float.MaxValue; foreach (var u in men) { if (HasSeat(h, winch, u + 1) || !HandCan(u, s)) continue; ref readonly var b = ref _b[FirstWorker + u]; var d = Dist(b.X, b.Z, p.X, p.Y); if (d < bd) { bd = d; best = u + 1; } } return best;
    }
    private bool HasSeat(int h, ReadOnlySpan<int> winch, int hand) { if (winch.Contains(hand)) return true; for (var b = 0; b < 2; b++) { ref readonly var y = ref _bays[h * 2 + b]; if (y.Hand0 == hand || y.Hand1 == hand || y.Hand2 == hand) return true; } return false; }
    /// <summary>One who only helps at a bay leaves it for more needful work; never the one who leads. 0: there is none.</summary>
    private static int Spare(ref BaySlot y) { var hand = y.Hand2; if (hand != 0) { y.Hand2 = 0; return hand; } hand = y.Hand1; y.Hand1 = 0; return hand; }
    /// <summary>The place at a bay for one more: 1, 2, or -1. Nobody becomes the mate in the middle of a lift: it would stand still till he came.</summary>
    private static int Room(in BaySlot y) => y.Hand1 == 0 && (!Pairs(y.Job) || y.Done <= 0) ? 1 : y.Hand2 == 0 ? 2 : -1;

    /// <summary>Each of these labourers gets his place and his work: one to lead at each bay that is worked on, before all else; two at the winch while an aircraft is drawn in; a mate where two lift; the rest shared.</summary>
    private void HandsPlaced(int h, Structure s, ReadOnlySpan<int> men)
    {
        ref readonly var g = ref _hangars[h]; Span<int> winch = stackalloc int[4]; /* two for each bay */ winch.Clear(); Span<bool> works = stackalloc bool[2]; Span<CraftKind> kind = stackalloc CraftKind[2]; var burns = s.Alight > 0 || s.Doomed;
        for (var b = 0; b < 2; b++)
        {
            ref var y = ref _bays[h * 2 + b]; var k = CraftAt(y.Craft); works[b] = !burns && k >= 0 && y.Job != BayJob.None && InBay(_craft[k], g); if (!works[b]) { SeatLeft(ref y, g, 0); y.Hand1 = y.Hand2 = 0; continue; } kind[b] = _craft[k].Kind;
            if (y.Hand0 == 0) { if (y.Hand1 != 0) { y.Hand0 = y.Hand1; y.Hand1 = 0; } else { y.Hand0 = y.Hand2; y.Hand2 = 0; } } if (y.Hand1 == 0 && y.Hand2 != 0 && Room(y) == 1) { y.Hand1 = y.Hand2; y.Hand2 = 0; }
        }
        for (var b = 0; b < 2; b++) // one to lead; and if those who should come don't, somebody else
        {
            if (!works[b]) continue; ref var y = ref _bays[h * 2 + b]; if (y.Hand0 == 0) { y.Hand0 = HandFor(h, s, men, winch, Place(g, y, kind[b], b, 0)); if (y.Hand0 == 0 && works[1 - b]) y.Hand0 = Spare(ref _bays[h * 2 + 1 - b]); }
            if (y.Job == BayJob.Mend || y.Sent || y.Late < HandsWait / 2) continue; y.Sent = true;
            if (!SeatThere(y, g, kind[b], b, 0)) { var other = HandFor(h, s, men, winch, Place(g, y, kind[b], b, 0)); if (other == 0) other = Spare(ref y); if (other == 0 && works[1 - b]) other = Spare(ref _bays[h * 2 + 1 - b]); if (other != 0) { SeatLeft(ref y, g, 0); y.Hand0 = other; } }
            else if (y.Hand1 != 0) { if (y.Hand2 == 0) y.Hand2 = y.Hand1; y.Hand1 = 0; } // the mate doesn't come: the other lifts alone
        }
        for (var b = 0; b < 2 && !burns; b++)
        {
            if (CraftAt(_bays[h * 2 + b].Craft) is not (var k and >= 0) || _craft[k].Hangar != g.Number || _craft[k].Goes is not (CraftGoes.Apron or CraftGoes.Back)) continue; var turns = _craft[k].Aim == CraftAim.Winch && _craft[k].Speed > 0;
            for (var i = 0; i < 2; i++)
            {
                if (winch[b * 2 + i] != 0) continue; var p = BayPoint(g, b, WinchAt - WinchStand) + HangarSide(g, i == 0 ? -WinchGrip : WinchGrip); var hand = 0; foreach (var u in men) if (Dist(_task[FirstWorker + u].X, _task[FirstWorker + u].Z, p.X, p.Y) < 0.05f && !HasSeat(h, winch, u + 1) && HandCan(u, s)) { hand = u + 1; break; } // he is at it already
                if (hand == 0) hand = HandFor(h, s, men, winch, p); if (hand == 0 && works[1 - b]) hand = Spare(ref _bays[h * 2 + 1 - b]); if (hand == 0) break; winch[b * 2 + i] = hand; HandSent(hand - 1, p.X, p.Y, turns ? HandWinch : HandStands, g.Yaw); // both begin in the same second: the two cranks are one shaft
            }
        }
        for (var b = 0; b < 2; b++) // a mate, when the lift begins
        {
            ref var y = ref _bays[h * 2 + b]; if (!works[b] || !Pairs(y.Job) || Room(y) != 1) continue; y.Hand1 = HandFor(h, s, men, winch, Place(g, y, kind[b], b, 1)); ref var o = ref _bays[h * 2 + 1 - b]; if (y.Hand1 == 0 && works[1 - b] && (o.Hand2 != 0 || !Pairs(o.Job))) y.Hand1 = Spare(ref o);
        }
        for (var n = 0; n < 4; n++) // there are three places at a bay: who is over stands ready, and counts (HangarWorks)
        {
            var b = -1; var least = 9; for (var j = 0; j < 2; j++) { ref readonly var o = ref _bays[h * 2 + j]; var many = (o.Hand0 != 0 ? 1 : 0) + (o.Hand1 != 0 ? 1 : 0) + (o.Hand2 != 0 ? 1 : 0); if (works[j] && Room(o) >= 0 && many < least) { least = many; b = j; } }
            if (b < 0) break; ref var y = ref _bays[h * 2 + b]; var i = Room(y); var hand = HandFor(h, s, men, winch, Place(g, y, kind[b], b, i)); if (hand == 0) break; HandSeat(ref y, i) = hand;
        }
        for (var b = 0; b < 2; b++) for (var i = 0; i < 3; i++)
        {
            ref var y = ref _bays[h * 2 + b]; var u = HandSeat(ref y, i) - 1; if (!works[b] || u < 0) continue; var (x, z, face, what) = SeatPlace(y, kind[b], b, i); var p = HangarPoint(g, x, z);
            if (what == HandHang && !(SeatThere(y, g, kind[b], b, 0) && SeatThere(y, g, kind[b], b, 1))) what = HandStands; HandSent(u, p.X, p.Y, what, g.Yaw + face); // both lift in the same second
        }
        for (var n = 0; n < men.Length; n++) if (!HasSeat(h, winch, men[n] + 1)) { var stand = HangarStand(s, n); HandSent(men[n], stand.X, stand.Y, HandWaits, g.Yaw); }

        static Vector2 Place(in HangarSlot g, in BaySlot y, CraftKind kind, int b, int i) { var (x, z, _, _) = SeatPlace(y, kind, b, i); return HangarPoint(g, x, z); }
    }
    private static Vector2 HangarSide(in HangarSlot g, float u) => new(u * MathF.Cos(g.Yaw), -u * MathF.Sin(g.Yaw));
    private bool HandThere(int u, Vector2 p) { ref readonly var b = ref _b[FirstWorker + u]; return Dist(b.X, b.Z, p.X, p.Y) < HandNearIt; }
    /// <summary>So near (m) to his place he is there.</summary>
    private const float HandNearIt = 0.6f;
    /// <summary>The row of a labourer in bodies.json (BattleSim.cs).</summary>
    private const int LabourerKind = 9;

    // The model's places again (assets/places/hangar.place, hangar_winch.place): the winch on a bay's line, the men behind it, each at his crank. +U and +V as in Hangar.cs.
    private const float WinchAt = -7.6f, WinchStand = 0.49f, WinchGrip = 0.85f;

    /// <summary>The trolley a piece of work needs (the n of CartAt; -1 none), and its parts, as shares of its time: until fetched it is loaded at the store, until brought its man brings it; from side on they work on the other
    /// wing (1: there is no such part).</summary>
    private static (int Cart, float Fetched, float Brought, float Side) WorkParts(BayJob job, CraftLoad load) => job switch
    {
        BayJob.Hang or BayJob.TakeOff => load == CraftLoad.BigBomb ? (3, 0.2f, 0.45f, 1) : (0, 0.12f, 0.3f, 0.65f), BayJob.Belts or BayJob.Rounds => (1, 0.15f, 0.6f, 1), BayJob.Coal => (2, 0.25f, 0.6f, 1), _ => (-1, 0, 0, 1),
    };

    /// <summary>Where the i-th at bay b (Hand0 to Hand2) has to be now, the way he faces and what he does there: HandPlace; but the one who leads goes first to where the trolley was left, and draws it back to the store.</summary>
    private static (float U, float V, float Face, int What) SeatPlace(in BaySlot y, CraftKind kind, int b, int i)
    {
        var part = PartOf(y); var place = HandPlace(y.Job, y.Hangs, kind, b, i, y.Hand1 != 0 ? 2 : 1, part); if (i != 0) return place; var (cart, fetched, brought, _) = WorkParts(y.Job, y.Hangs); if (cart < 0 || part >= brought) return place;
        if (y.Holds) return part < fetched ? place with { What = HandDraws } : place; var left = cart switch { 0 => y.Cart0, 1 => y.Cart1, 2 => y.Cart2, _ => y.Cart3 }; var face = HandPlace(y.Job, y.Hangs, kind, b, 0, 2, fetched).Face;
        if (left != 0) { var p = SpotAt(left); return (p.X, p.Y, face, HandStands); } return part < fetched ? place : HandPlace(y.Job, y.Hangs, kind, b, 0, 2, 0) with { What = HandStands }; // the last: nobody has it yet, though it should be on its way
    }

    /// <summary>Where the i-th of so many labourers at bay b stands in the hangar's frame, the way he faces (0: out of the front) and what he does there; done: the share of the work that is done.</summary>
    private static (float U, float V, float Face, int What) HandPlace(BayJob job, CraftLoad load, CraftKind kind, int b, int i, int many, float done)
    {
        float s = b == 0 ? -1 : 1, x = s * BayAside, v = ParkAt(kind); const float In = MathF.PI, Right = MathF.PI / 2; var (_, fetched, brought, side) = WorkParts(job, load); // s: the outer side of the bay; the store and the middle wall are at -s
        switch (job)
        {
            case BayJob.Hang or BayJob.TakeOff when load == CraftLoad.BigBomb: // its trolley goes in under the tail, the jacks lift it; v0310-picture: or take it down
                if (i == 0) return done < fetched ? (s * 2.2f, -3.15f, In, HandWork) : done < brought ? (x, v - 5.5f, 0, HandPush) : (x + s * 1.1f, v - 1.2f, -s * Right, HandWork); return i == 1 ? (x - s * 1.1f, v - 1.2f, s * Right, done < brought ? HandStands : HandWork) : (x + s * 2.2f, v - 4, In, HandStands);
            case BayJob.Hang or BayJob.TakeOff: // a man at each end of the bomb, under the inner wing and then the outer one
            {
                if (i == 0 && done < brought) /* v0310-picture: to take a load off he brings the trolley too, empty */ return done < fetched ? (s * 2.2f, -6.4f, In, HandWork) : (x - s * 2.75f, v - 5.6f, 0, HandPush); if (i > 1) return (x + s * 1.8f, v + 4, -s * Right, HandWork);
                var hook = x + (done < side ? -s : s) * 2.75f; var does = job == BayJob.TakeOff || many < 2 ? HandWork : done < brought ? HandStands : HandHang; return i == 0 ? (hook, v + 0.03f - 0.9f, 0, does) : (hook, v + 0.03f + 0.9f, In, does);
            }
            case BayJob.Belts or BayJob.Rounds: // a trolley of belts to the nose
                if (i == 0) return done < fetched ? (s * 4.75f, -7.4f, In, HandWork) : done < brought ? (x - s * 2.2f, v + 3.6f, 0, HandPush) : (x - s * 1.4f, v + 4.4f, s * Right, HandWork); return i == 1 ? (x + s * 1.4f, v + 4.4f, -s * Right, HandWork) : (x + s * 1.6f, v + 2.6f, -s * Right, HandWork);
            case BayJob.Coal: // into its back
                if (i == 0) return done < fetched ? (s * 11.6f, -6.4f, In, HandWork) : done < brought ? (x + s * 1.6f, v - 4.4f, -s * Right, HandPush) : (x + s * 1.4f, v - 4.2f, -s * Right, HandWork); return i == 1 ? (x - s * 1.4f, v - 4.2f, s * Right, HandWork) : (x + s * 2.6f, v - 5, -s * Right, HandStands);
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

    /// <summary>Hand, for a labourer HandSent has sent: he walks there (a trolley before him, or drawn after him: at its pace), turns, and does his work. His own thread: he writes only himself.</summary>
    private void HangarHand(int i, ref Body b, ref Task t)
    {
        var code = t.Other - HangarWork; var what = Math.Clamp(code >> 6, 0, HandActs.Length - 1); var kind = _d.Kinds[b.Kind]; var far = Dist(b.X, b.Z, t.X, t.Z); var push = what is HandPush or HandDraws && far < 25; b.Job = what == HandMends ? BodyJob.Mending : what == HandWaits ? BodyJob.Crew : BodyJob.LoadingAircraft; b.JobOf = 0;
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
