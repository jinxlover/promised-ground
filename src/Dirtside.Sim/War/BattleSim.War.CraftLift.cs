using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

internal enum TripKind : byte { None, Fetch, Route }

/// <summary>v0310-lift: how far a trip is. Waits: no aircraft has it, or (a route) it stands in its bay. Comes: on its way to fetch them. Lands: over them, or coming down there. Boards: doors open, they come in. Goes: on its way
/// with them, or with crates. Puts: it lands or stands there, and they come out. Ropes: it hangs there with its ropes out, or lowers crates. Brings: wounded aboard, on its way to the ship. Unloads: it stands and they are taken
/// off. Back: it goes home with what it has aboard. Kept in saves: append only.</summary>
internal enum TripStage : byte { Waits, Comes, Lands, Boards, Goes, Puts, Ropes, Brings, Unloads, Back }

/// <summary>v0310-lift: one trip: at most as many men as there are seats, so a large group is several trips; or one supply route. Number 0: the place is free. Craft: the Number of the aircraft that flies it (0 none). Squad1: the
/// first squad it fetches, + 1. X, Z: where it was told to go; ToX, ToZ: the place there it will use, turned to ToYaw; FromX, FromZ: where it fetches them. Since: the battle second this stage began. Held: the seconds it has
/// waited for a clear place. Opened: its doors are wide open since (0: not yet); its ropes are out since. Second: it has begun to shut its doors or draw in its ropes. Runs: flights that have brought men there. Way0 to Way3: when
/// the next may use that rope, or that way out. Turns: why it goes home once the men on its ropes are down. Ends: the player wants no more of it. Told: its men were told something else meanwhile, and do that once they are out.
/// A route: Crates aboard, with Cartridges, Shells and Rockets in all; NextAt: when it may look again; Hook: how far down its hook is.</summary>
internal struct TripSlot
{
    public int Number; public TripKind Kind; public TripStage Stage; public bool Ropes, Ends, Told, Second; public int Craft, Squad1, Runs; public float X, Z, ToX, ToZ, ToYaw, FromX, FromZ, Since, Held, Opened, Way0, Way1, Way2, Way3;
    public CraftWhy Turns; public int Crates, Cartridges, Shells, Rockets; public float NextAt, Hook;
}

// v0.3.10 (v0310-lift, issue 82; docs/v0310/20-aircraft-plan.md 2.3 and 5.5): a Lifter Mach 1 fetches the squads it is told to and brings them where the player clicked. The owner: "Lands them and ropes, you can choose."
// - One Call is one group. Each trip takes as many whole squads as it has seats for, so a large group is several trips; each trip has its own place, and any lifter that is free flies it.
// - It always lands to fetch them. There it lands (Dir 0) or lets them down its ropes (Dir 1). It never changes that by itself.
// - 10 bugs within 60 m (lifting.bugs, bugsNear; over its ropes only those within lifting.upon): it waits high, and after lifting.wait seconds goes home and says so. The men aboard get out there.
// - It stands lifting.ground seconds at most, and leaves with whoever is aboard; who is left behind is fetched by the next flight.
// - Lost in the air everybody aboard dies, those on the ropes too. Men left behind wait for another lifter. Hit, it goes home with whoever is aboard; those on the ropes come down first.
// - A squad that is told something else before it is aboard isn't fetched any more. Told something in the air, it does that once it is out.
// The men's moves: CraftLiftMen.cs. Places: CraftLiftSpot.cs. Supply routes: CraftLiftRoute.cs. One thread (StepWar, after the aircraft have moved); nothing is made.
public sealed partial class BattleSim
{
    private const int MostTrips = 48; private const string LiftNone2 = "No Lifter Mach 1", LiftWalkers = "Squads only", LiftGetOut = "Get them out first", LiftNobody = "Nobody left to fetch", LiftFull = "Too many trips", LiftThere = "They are there";
    private readonly TripSlot[] _trips = new TripSlot[MostTrips]; private int _tripsGiven;

    private int TripAt(int number) { if (number > 0) for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number == number) return t; return -1; }
    private int TripOfCraft(int craft) { if (craft > 0) for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number != 0 && _trips[t].Craft == craft) return t; return -1; }
    private static void TripGoes(ref TripSlot p, TripStage stage, float now) { p.Stage = stage; p.Since = now; p.Held = p.Opened = 0; p.Second = false; p.Way0 = p.Way1 = p.Way2 = p.Way3 = 0; }

    // ---- Asked and given. Strike's hooks in BattleSim.War.Overhead.cs, which is strike's file: a Lift never has a place among the ship's calls

    partial void LiftGuess(in Told o, BattleData.CallData r, ref CallGuess g) => g = TripGuess(o, r);
    partial void LiftGiven(in Told o, BattleData.CallData r, ref string why) => why = TripGiven(o, r);
    partial void LiftWhy(ref string why) { if (Lifters() == 0) why = LiftNone2; }

    /// <summary>GuessCall: what this Lift would do. It can be given while every lifter is busy: they are fetched when one is free.</summary>
    private CallGuess TripGuess(in Told o, BattleData.CallData r)
    {
        static CallGuess No(string why) => new(false, why, -1, 0, 0, 0);
        if (_w is null) return No(CallOnlyWar); if (BugEyes) return No(CallNotOurs); if (o.Dir > 1 || !r.CanCall) return No(CallUnknown); if (!Unlocked(r.Needs)) return No(CallNeedsResearch); if (LifterRow is not { } a || Lifters() == 0) return No(LiftNone2);
        var ropes = o.Dir == 1; var d = _d.Lifting; TripSize(); var yaw = 0f; var fetch = o.Group >= 0; float x = 0, z = 0; var mine = -1;
        if (fetch) { var why = CanFetch(o.Group, out x, out z); if (why != "") return No(why); mine = TripAt(_tripOf[o.Group]); if (mine < 0) mine = Shares(o.X, o.Z, ropes, x, z, Men(o.Group)); }
        var ok = TripPlace(o.X, o.Z, ropes, mine, TripReach(ropes), out var px, out var pz, ref yaw, out var no); var wide = ropes ? d.Hole : d.Square; var mark = new LandMark(new Vector2(px, pz), new Vector2(0, 1), wide, wide, 0, ropes ? MarkShape.Disc : MarkShape.Block); if (!ok) return No(no) with { Mark = mark };
        if (fetch && Dist(x, z, px, pz) < d.Square) return No(LiftThere) with { Mark = mark }; var near = ropes ? d.Upon : d.BugsNear; var bugs = Inside(new LandMark(new Vector2(px, pz), new Vector2(0, 1), near * 2, near * 2, 0, MarkShape.Disc), 0, Side.Bugs);
        var trips = fetch ? TripsFor(o.Group) : 0; return new CallGuess(true, "", -1, TripSeconds(a, fetch, x, z, px, pz, ropes, trips), bugs, 0, mark, 0, Trips: trips);
    }

    /// <summary>CallGiven: "" and the trips are in the list; or why not.</summary>
    private string TripGiven(in Told o, BattleData.CallData r)
    {
        var g = TripGuess(o, r); if (!g.Can) return g.Why; var ropes = o.Dir == 1; if (o.Group < 0) return RouteGiven(o);
        var head = _squads[o.Group]; if (_byHand) TakeBack(o.Group); /* a person's own; the computer player's squads stay its own */ var need = 0; for (var k = 0; k < Infantry; k++) if (InGroup(head, _squads[k]) && Standing(_squads[k]) > 0) need++; var room = 0; for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number == 0) room++; if (room < need) return LiftFull;
        var last = -1; var seats = Math.Max(1, _d.Lifting.Seats); var taken = 0; for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (!InGroup(head, q)) continue; var men = Standing(q); if (men == 0) continue; Rejoin(q, false); q.HasLast = false; q.LineState = 0; q.QueueN = 0;
            if (q.InCraft == 0 && (OnTheMove(q) || q.Patrols || q.Follows >= 0)) Halt(q); // on its way somewhere: it waits here for its lifter
            if (TripAt(_tripOf[k]) is var had and >= 0) { Retold(had, o.X, o.Z, ropes); continue; } // it is being fetched, or is in the air: somewhere else now
            if (last < 0 || taken + men > seats)
            {
                var (mx, mz) = MidOf(q); last = Shares(o.X, o.Z, ropes, mx, mz, men); taken = last >= 0 ? ToFetch(_trips[last], out _, out _, out _) : 0;
                if (last < 0) { last = NewTrip(TripKind.Fetch, o.X, o.Z, ropes); if (last < 0) return LiftFull; _trips[last].Squad1 = k + 1; if (!ToPlace(last)) { TripEnds(last); return LiftNoRoom; } }
            }
            _tripOf[k] = _trips[last].Number; taken += men; for (var i = q.First; i < q.First + q.Count && i < _tripMan.Length; i++) if (_b[i].Where != WhereIs.Aircraft) _tripMan[i] = default;
        }
        return "";
    }
    /// <summary>A trip to that very place that has nobody aboard yet, has seats left for so many men, and fetches its own close by x, z: small squads in one hand are one call each, and fly together. -1: none.</summary>
    private int Shares(float toX, float toZ, bool ropes, float x, float z, int men)
    {
        for (var t = 0; t < _trips.Length; t++)
        {
            ref readonly var p = ref _trips[t]; if (p.Number == 0 || p.Kind != TripKind.Fetch || p.Stage is not (TripStage.Waits or TripStage.Comes) || p.Runs > 0 || p.Ends || p.Told || p.X != toX || p.Z != toZ || p.Ropes != ropes) continue;
            var n = ToFetch(p, out var mx, out var mz, out var aboard); if (n > 0 && aboard == 0 && n + men <= Math.Max(1, _d.Lifting.Seats) && Dist(x, z, mx, mz) < _d.Lifting.Reach) return t;
        }
        return -1;
    }
    private int Men(int group) { var n = 0; var head = _squads[group]; for (var k = 0; k < Infantry; k++) if (InGroup(head, _squads[k])) n += Standing(_squads[k]); return n; }
    private static bool InGroup(Squad head, Squad q) => q == head || head.Band >= 0 && q.Band == head.Band;

    private int NewTrip(TripKind kind, float x, float z, bool ropes) { for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number == 0) { _trips[t] = new TripSlot { Number = ++_tripsGiven, Kind = kind, X = x, Z = z, ToX = x, ToZ = z, Ropes = ropes, Since = _tick * Dt }; return t; } return -1; }
    /// <summary>The place this trip will use is looked for again. False: there is none near where it was told.</summary>
    private bool ToPlace(int t) { ref var p = ref _trips[t]; var yaw = p.ToYaw; if (!TripPlace(p.X, p.Z, p.Ropes, t, TripReach(p.Ropes), out var x, out var z, ref yaw, out _)) return false; p.ToX = x; p.ToZ = z; p.ToYaw = yaw; return true; }

    /// <summary>A trip that is under way goes somewhere else, or the other way down. Once they are getting out it is too late.</summary>
    private void Retold(int t, float x, float z, bool ropes)
    {
        ref var p = ref _trips[t]; var k = CraftAt(p.Craft); if (p.X == x && p.Z == z && p.Ropes == ropes || p.Stage == TripStage.Ropes || p.Stage == TripStage.Puts && (k < 0 || !Aloft(_craft[k]))) return; var was = p; p.X = x; p.Z = z; p.Ropes = ropes; if (!ToPlace(t)) { p = was; return; }
        p.Told = p.Ends = false; p.Runs = 0; for (var q = 0; q < Infantry; q++) if (_tripOf[q] == p.Number) for (var i = _squads[q].First; i < _squads[q].First + _squads[q].Count; i++) _tripMan[i].There = false; // those it has brought to the old place already are fetched from there
        if (k < 0) return; ref var c = ref _craft[k]; var turns = p.Stage == TripStage.Back && Aloft(c) && c.Home && c.Aim != CraftAim.Land && c.EnginesOut == 0; if (turns) { c.Home = false; c.Why = c.Wait = CraftWhy.None; } /* on its way home with them, and unhurt */ if (turns || p.Stage is TripStage.Goes or TripStage.Puts) { TripGoes(ref p, TripStage.Goes, _tick * Dt); SendCraft(k, p.ToX, p.ToZ); } if (!c.Home) TripTask(ref c, p);
    }

    /// <summary>Why this group can't be fetched, "" when it can; and the middle of those who are to fly.</summary>
    private string CanFetch(int group, out float x, out float z)
    {
        var men = 0; x = z = 0; if ((uint)group >= (uint)Infantry) return LiftWalkers; var head = _squads[group]; for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (!InGroup(head, q)) continue; if (q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics)) return LiftWalkers; if (q.Truck >= 0 || q.Enter >= 0) return LiftGetOut;
            for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able) { men++; x += _b[i].X; z += _b[i].Z; }
        }
        if (men == 0) return LiftNobody; x /= men; z /= men; return "";
    }

    /// <summary>How many flights this group takes: whole squads together while they fit.</summary>
    private int TripsFor(int group)
    {
        var seats = Math.Max(1, _d.Lifting.Seats); var head = _squads[group]; var n = 0; var taken = 0;
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (!InGroup(head, q)) continue; var men = Standing(q); if (men == 0) continue; if (n == 0 || taken + men > seats) { n += (men + seats - 1) / seats; taken = (men - 1) % seats + 1; } else taken += men; } return n;
    }

    private int Lifters() { var n = 0; for (var k = 0; k < _craft.Length; k++) if (IsLifter(_craft[k])) n++; return n; }
    private static bool IsLifter(in CraftSlot c) => c.Number != 0 && c.Kind == CraftKind.LifterMach1 && c.Hp > 0 && !Downed(c.Doing);

    /// <summary>About how long until the last of them is down there: the lifter that could come soonest, its way, the seconds on the ground.</summary>
    private float TripSeconds(BattleData.AircraftData a, bool fetch, float x, float z, float toX, float toZ, bool ropes, int trips)
    {
        var best = float.MaxValue; var pace = MathF.Max(5, a.Speed) * 0.85f; for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (!IsLifter(c)) continue; var s = 60f; var t = TripOfCraft(c.Number); var h = HangarAt(c.Hangar);
            if (t >= 0 && _trips[t].Kind == TripKind.Fetch) s = (Dist(c.X, c.Z, _trips[t].FromX, _trips[t].FromZ) + Dist(_trips[t].FromX, _trips[t].FromZ, _trips[t].ToX, _trips[t].ToZ)) / pace + 60; else if (h >= 0 && InBay(c, _hangars[h])) { var r = ReadyIn(k); if (r < 1e6f) s = r + LeavesIn(k); }
            s += Dist(c.X, c.Z, fetch ? x : toX, fetch ? z : toZ) / pace; if (s < best) best = s;
        }
        if (best > 1e6f) best = 60; var way = fetch ? Dist(x, z, toX, toZ) / pace : 0; return best + 12 + (fetch ? 22 + way : 0) + (ropes ? 8 + _d.Lifting.RopeTime : 12) + Math.Max(0, trips - 1) * (2 * way + 50);
    }

    // ---- The step (every tick)

    partial void StepTrips()
    {
        TripSize(); var now = _tick * Dt; for (var t = 0; t < _trips.Length; t++) { if (_trips[t].Number == 0) continue; if (_trips[t].Kind == TripKind.Fetch) FetchStep(t, now); else RouteStep(t, now); }
        for (var k = 0; k < _craft.Length; k++) if (IsLifter(_craft[k])) LifterStep(k, now); if (_tick % 20 == 3) for (var q = 0; q < _tripOf.Length; q++) if (_tripOf[q] != 0 && TripAt(_tripOf[q]) < 0) _tripOf[q] = 0; HandsDrag(); // the labourers who bring the wounded in from the ramp: CraftLiftRoute.cs
    }

    /// <summary>Every lifter, every tick: how far it has flown on its coal; its guns; and whoever is still aboard with no trip to let him out gets out where it stands.</summary>
    private void LifterStep(int k, float now)
    {
        ref var c = ref _craft[k]; if (c.Coal) c.Flown = 0; else if (Aloft(c)) c.Flown += c.Speed * Dt; DoorGuns(k, now); if (Aloft(c) || (_tick + k) % 10 != 0 || TripOfCraft(c.Number) >= 0 || AboardCraft(c.Number, out _) == 0) return;
        for (var i = 0; i < FirstBug && i < _tripMan.Length; i++) { ref var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != c.Number || b.Act == Act.Dead || FliesHer(b)) continue; ref var m = ref _tripMan[i]; m.Does = TripDoes.Sits; m.F = RampEnd - 1 - b.Slot / 2; m.R = (b.Slot & 1) == 0 ? -1 : 1; GetsOff(i, c); m = default; }
    }

    /// <summary>Who of this trip is still to be fetched (able, on the ground, not there yet) and their middle; how many are aboard its aircraft.</summary>
    private int ToFetch(in TripSlot p, out float x, out float z, out int aboard)
    {
        var n = 0; x = z = 0; aboard = 0; for (var k = 0; k < Infantry; k++)
        {
            if (_tripOf[k] != p.Number) continue; var q = _squads[k]; for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (!b.Able) continue; if (b.Where == WhereIs.Aircraft) { if (b.Within == p.Craft) aboard++; continue; } if (_tripMan[i].There) continue; n++; x += b.X; z += b.Z; }
        }
        if (n > 0) { x /= n; z /= n; } return n;
    }

    private static void TripTask(ref CraftSlot c, in TripSlot p)
    {
        var told = p.Kind == TripKind.Route && p.Stage is not (TripStage.Goes or TripStage.Puts or TripStage.Ropes); c.Task = p.Kind == TripKind.Fetch ? CraftTask.Lift : CraftTask.Route; c.TaskX = p.FromX; c.TaskZ = p.FromZ; c.TaskToX = told ? p.X : p.ToX; c.TaskToZ = told ? p.Z : p.ToZ; c.TaskSquad1 = p.Squad1; c.Ropes = p.Ropes;
    }

    /// <summary>The lifter that can be at x, z soonest and has nothing else to do, or -1: in its bay, coaled and fit; one on its way home with coal left for more; or one whose route waits. A supply route (route) takes only one
    /// that stands in its bay with nothing to do. One with medics aboard is asked last: it has work of its own.</summary>
    private int FreeLifter(float x, float z, bool route)
    {
        var best = -1; var least = float.MaxValue; for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (!IsLifter(c) || c.EnginesOut != 0 || c.Hp < CraftKindOf(c).Health * _d.Craft.HurtHome || c.Breaks > 0) continue; var t = TripOfCraft(c.Number); if (t >= 0 ? route || _trips[t].Kind != TripKind.Route || _trips[t].Stage != TripStage.Waits : c.Task != CraftTask.None) continue;
            var h = HangarAt(c.Hangar); var bay = h >= 0 && InBay(c, _hangars[h]); if (Aloft(c) ? route || !c.Home || c.Why is CraftWhy.Told or CraftWhy.Hit or CraftWhy.RocketBug || c.Flown > _d.Lifting.Range || c.Aim == CraftAim.Land || AboardCraft(c.Number, out _) > 0 : !bay || !c.Coal || HangarOf(h) is not { Alight: <= 0 }) continue;
            var d = Dist(c.X, c.Z, x, z) + (bay ? 200 : 0) + (c.Medics > 0 ? 100000 : 0) + (t >= 0 ? 400 : 0); if (d >= least) continue; least = d; best = k;
        }
        return best;
    }

    /// <summary>It sets out for x, z, from its bay or from where it flies. False: it can't.</summary>
    private bool LifterGoes(int k, float x, float z)
    {
        ref var c = ref _craft[k]; if (TripOfCraft(c.Number) is var t and >= 0 && _trips[t].Kind == TripKind.Route) RouteLetsGo(t); if (!Aloft(c)) return SendsOut(k, x, z, true); c.Home = false; c.Why = c.Wait = CraftWhy.None; return SendCraft(k, x, z);
    }

    private void FetchStep(int t, float now)
    {
        ref var p = ref _trips[t]; var k = CraftAt(p.Craft); if (p.Craft != 0 && (k < 0 || !IsLifter(_craft[k]))) { p.Craft = 0; k = -1; TripGoes(ref p, TripStage.Waits, now); } // lost, and whoever was aboard with it
        if (k < 0)
        {
            if ((_tick + t) % 20 != 0) return; if (ToFetch(p, out var x, out var z, out _) == 0 || Lifters() == 0 || p.Ends || WentIn(p) || p.Runs > 0 && Dist(x, z, p.ToX, p.ToZ) < _d.Lifting.Square * 2 /* its lifter was lost there as they got out */) { TripEnds(t); return; } k = FreeLifter(x, z, false); if (k < 0) return; var yaw = 0f;
            if (!TripPlace(x, z, false, t, _d.Lifting.Reach, out var fx, out var fz, ref yaw, out _) || p.Runs == 0 && !ToPlace(t)) { if (++p.Held > _d.Lifting.Wait) TripEnds(t); return; }
            if (!LifterGoes(k, fx, fz)) return; p.Craft = _craft[k].Number; p.FromX = fx; p.FromZ = fz; TripGoes(ref p, TripStage.Comes, now); TripTask(ref _craft[k], p); return;
        }
        ref var c = ref _craft[k]; if (c.Home && p.Stage != TripStage.Back) { TurnsBack(t, k, now); return; } if (c.Task == CraftTask.None) TripTask(ref c, p); // the squad it was named by is gone (CraftClears), not the trip
        switch (p.Stage)
        {
            case TripStage.Comes:
                if (!Aloft(c)) { if (!GoesOut(c.Goes)) { p.Craft = 0; NoTask(ref c); TripGoes(ref p, TripStage.Waits, now); } else if ((_tick + t) % 20 == 0 && ToFetch(p, out _, out _, out _) == 0) TripEnds(t); return; } // it couldn't leave after all (CraftStays)
                if (Dist(c.X, c.Z, p.FromX, p.FromZ) < 90) TripGoes(ref p, TripStage.Lands, now); return;
            case TripStage.Lands:
            {
                if (!Aloft(c)) { TripGoes(ref p, TripStage.Boards, now); return; } if (c.Aim == CraftAim.Land || (_tick + t) % 10 != 0) return; if (ToFetch(p, out var x, out var z, out _) == 0) { TripEnds(t); return; }
                var yaw = 0f; if (Dist(x, z, p.FromX, p.FromZ) > MathF.Max(_d.Lifting.Square * 2, _d.Lifting.Reach) && TripPlace(x, z, false, t, _d.Lifting.Reach, out var nx, out var nz, ref yaw, out _)) { p.FromX = nx; p.FromZ = nz; } // they have moved since it set out (driven back, or another squad came in on this flight)
                if (MayLand(ref p, k, x, z, false, t, ref p.FromX, ref p.FromZ, ref yaw)) LandCraft(k, p.FromX, p.FromZ, p.FromX, p.FromZ); else if (p.Held > _d.Lifting.Wait) { p.Ends = true; HomeCraft(k, c.Wait == CraftWhy.None ? CraftWhy.NoRoom : c.Wait); return; } TripTask(ref c, p); return;
            }
            case TripStage.Boards: Boarding(t, k, now); return;
            case TripStage.Goes or TripStage.Puts or TripStage.Ropes: BringsMen(t, k, now); return;
            case TripStage.Back: WithThemHome(t, k, now); return;
            default: p.Craft = 0; TripGoes(ref p, TripStage.Waits, now); return;
        }
    }
    /// <summary>A squad of this trip has gone into a building or onto a truck: it has another way.</summary>
    private bool WentIn(in TripSlot p) { for (var k = 0; k < Infantry; k++) if (_tripOf[k] == p.Number && (_squads[k].Truck >= 0 || _squads[k].Enter >= 0)) return true; return false; }

    /// <summary>Twice a second, over the place: may it come down now? Too many bugs there, somebody under it, or the place taken meanwhile: it waits high over it, and Held counts. A place that is gone is looked for again near wantX,
    /// wantZ.</summary>
    private bool MayLand(ref TripSlot p, int k, float wantX, float wantZ, bool ropes, int t, ref float x, ref float z, ref float yaw)
    {
        ref var c = ref _craft[k]; var d = _d.Lifting; if (c.Breaks > 0) return false; p.Held += 0.5f; if (CountNear(x, z, ropes ? d.Upon : d.BugsNear, Side.Bugs) >= Math.Max(1, d.Bugs)) { c.Wait = CraftWhy.BugsThere; High(k, x, z); return false; }
        var why = TripPlaceWhy(x, z, ropes, t, ref yaw); if (why == "" && !ropes && SomebodyUnder(x, z, d.Square / 2 - 1)) { if (p.Held < 6) { High(k, x, z); return false; } why = LiftNoRoom; } // the men it fetches step aside: a moment first
        if (why != "") { if (TripPlace(wantX, wantZ, ropes, t, TripReach(ropes), out var nx, out var nz, ref yaw, out _) && (nx != x || nz != z)) { x = nx; z = nz; } else c.Wait = CraftWhy.NoRoom; High(k, x, z); return false; }
        if (Dist(c.X, c.Z, x, z) > 90) { High(k, x, z); return false; } c.Wait = CraftWhy.None; return true;
    }
    private void High(int k, float x, float z) { ref var c = ref _craft[k]; if (c.Aim is not (CraftAim.Go or CraftAim.Hover) || c.AimX != x || c.AimZ != z || c.High != 0) SendCraft(k, x, z); }
    /// <summary>Anybody of ours on his feet stands within r metres of x, z. A few bugs don't keep it from coming down.</summary>
    private bool SomebodyUnder(float x, float z, float r) => CountNear(x, z, r, Side.Humans) > 0;

    /// <summary>Its doors open once it stands (lifting.shut seconds), and the ramp comes down. True: wide open.</summary>
    private bool DoorsOpen(ref TripSlot p, ref CraftSlot c, float now) { c.Doors = MathF.Min(1, c.Doors + Dt / MathF.Max(0.1f, _d.Lifting.Shut)); if (c.Doors < 1) return false; if (p.Opened == 0) p.Opened = now; return true; }
    private bool DoorsShut(ref CraftSlot c) { c.Doors = MathF.Max(0, c.Doors - Dt / MathF.Max(0.1f, _d.Lifting.Shut)); return c.Doors <= 0; }
    /// <summary>Bugs are upon it while it stands: as many as keep it from landing, within lifting.upon metres.</summary>
    private bool BugsUpon(in CraftSlot c) => CountNear(c.X, c.Z, _d.Lifting.Upon, Side.Bugs) >= Math.Max(1, _d.Lifting.Bugs);

    /// <summary>It stands where they are, doors open: they come in by the ramp. It leaves when all are in or it is full, after lifting.ground seconds, or with bugs upon it, with whoever is aboard.</summary>
    private void Boarding(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; if (Aloft(c)) { TripGoes(ref p, TripStage.Lands, now); return; } var left = ToFetch(p, out _, out _, out var aboard); var d = _d.Lifting; var moving = Settling(c.Number);
        if (!p.Second) // it stands open
        {
            for (var q = 0; q < Infantry; q++) if (_tripOf[q] == p.Number && Standing(_squads[q]) > 0) _squads[q].InCraft = c.Number; // on the way into one: nothing else is asked of them (Squad.Carried)
            var open = DoorsOpen(ref p, ref c, now); var upon = open && BugsUpon(c); var seat = FreeSeat(c.Number); if (open && now >= p.Way0 && seat >= 0 && !upon && NextIn(p, c) is var i and >= 0 && StepsIn(i, k, seat)) { p.Way0 = now + MathF.Max(0.1f, d.InEach); return; }
            if (!open || left > 0 && seat >= 0 && !upon && now - p.Opened < d.Ground) return; p.Second = true;
            for (var q = 0; q < Infantry; q++) if (_tripOf[q] == p.Number && !AnyAboard(_squads[q])) _squads[q].InCraft = 0; if (upon) p.Turns = CraftWhy.BugsThere; return;
        }
        if (moving || !DoorsShut(ref c)) return; var chased = p.Turns == CraftWhy.BugsThere; p.Turns = CraftWhy.None; p.FromX = c.X; p.FromZ = c.Z;
        if (aboard == 0) { if (chased && left > 0) { SendCraft(k, c.X, c.Z); TripGoes(ref p, TripStage.Lands, now); return; } TripEnds(t, left > 0 ? CraftWhy.NobodyCame : CraftWhy.None); return; } // with bugs at the doors it goes up and tries again
        SendCraft(k, p.ToX, p.ToZ); TripGoes(ref p, TripStage.Goes, now); TripTask(ref c, p);
    }
    /// <summary>Whoever of them stands at the foot of the ramp, the nearest first; -1 nobody.</summary>
    private int NextIn(in TripSlot p, in CraftSlot c)
    {
        var foot = OnField(c, RampEnd - 0.4f, 0); var best = -1; var bd = 2.2f; for (var k = 0; k < Infantry; k++) { if (_tripOf[k] != p.Number) continue; var q = _squads[k]; for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (CanBoard(i, b) && Dist(b.X, b.Z, foot.X, foot.Y) is var d && d < bd) { bd = d; best = i; } } } return best;
    }

    /// <summary>Those who have come to their place inside sit down there, or lie in their rack. True: somebody is still between it and the ground.</summary>
    private bool Settling(int number)
    {
        var any = false; Span<Vector3> w = stackalloc Vector3[5]; for (var i = 0; i < FirstBug && i < _tripMan.Length; i++)
        {
            ref readonly var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != number || b.Act == Act.Dead) continue; ref var m = ref _tripMan[i]; if (m.Does == TripDoes.Sits) continue; var walks = m.Does == TripDoes.GoesIn; if (!walks && m.Does != TripDoes.RollsIn) { any = true; continue; }
            var n = walks ? PathIn(SeatAt(b.Port), m.FromF, m.FromR, w) : PathRack(b.Port - RackSeat, w); if (m.T * (walks ? InPace : RollPace) < PathLong(w[..n])) any = true; else m.Does = TripDoes.Sits;
        }
        return any;
    }

    /// <summary>On its way to the place with them, and there: down on its skids, or over its ropes, until the last one is out.</summary>
    private void BringsMen(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; if (!p.Second && (_tick + t) % 20 == 0 && AboardCraft(c.Number, out _) == 0) { ThenMore(t, k, now); return; } // they are out some other way
        switch (p.Stage)
        {
            case TripStage.Goes:
                if (!Aloft(c)) { SendCraft(k, p.ToX, p.ToZ); return; } if (Dist(c.X, c.Z, p.ToX, p.ToZ) > 90 || (_tick + t) % 10 != 0) return; var may = MayLand(ref p, k, p.X, p.Z, p.Ropes, t, ref p.ToX, ref p.ToZ, ref p.ToYaw); TripTask(ref c, p);
                if (!may) { if (p.Held > _d.Lifting.Wait) HomeCraft(k, c.Wait == CraftWhy.None ? CraftWhy.NoRoom : c.Wait); } // with them: they get out at home (TurnsBack)
                else if (!p.Ropes) { LandCraft(k, p.ToX, p.ToZ, p.ToX, p.ToZ); TripGoes(ref p, TripStage.Puts, now); } else if (Dist(c.X, c.Z, p.ToX, p.ToZ) < 3) { HoverCraft(k, p.ToX, p.ToZ, MathF.Max(3, _d.Lifting.RopeUp)); TripGoes(ref p, TripStage.Ropes, now); } else High(k, p.ToX, p.ToZ); return;
            case TripStage.Puts:
                if (Aloft(c)) { if (c.Aim != CraftAim.Land) TripGoes(ref p, TripStage.Goes, now); return; } if (p.Second) { if (DoorsShut(ref c)) ThenMore(t, k, now); return; } if (!DoorsOpen(ref p, ref c, now)) return; if (AllWalkOut(ref p, c, now)) p.Second = true; if (p.Way0 + p.Way1 + p.Way2 + p.Way3 > 0) SendsOn(ref p); return;
            case TripStage.Ropes: RopesOut(t, k, now); return;
        }
    }

    /// <summary>It comes down to its ropes' length over the place and turns; the ropes fall; they go down them; the ropes are drawn in.</summary>
    private void RopesOut(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; if (p.Second) { c.Doing = CraftDoing.Hovering; if (now >= p.Way0) ThenMore(t, k, now); return; } // drawn in first
        if (c.Doing != CraftDoing.Ropes)
        {
            if (c.Breaks > 0) return; var off = Angle(c.Yaw, p.ToYaw); if (c.Speed < 1) c.Yaw = MathF.IEEERemainder(c.Yaw + Math.Clamp(off, -0.5f * Dt, 0.5f * Dt), MathF.Tau); if (Dist(c.X, c.Z, p.ToX, p.ToZ) < 0.6f && c.Speed < 0.5f && MathF.Abs(off) < 0.03f && MathF.Abs(c.Y - LiftHangs(c)) < 0.3f && MathF.Abs(c.Rise) < 0.4f) { c.Doing = CraftDoing.Ropes; p.Opened = now; }
            else if (now - p.Since > 40) { TripGoes(ref p, TripStage.Goes, now); SendCraft(k, p.ToX, p.ToZ); } return;
        }
        if (now - p.Opened < 1.2f) return; var left = AllRopeDown(ref p, c, now, p.Turns == CraftWhy.None, out var hanging); if (hanging > 0) SendsOn(ref p); if (hanging > 0 || p.Turns == CraftWhy.None && left > 0) return; // they fall, then the men go
        if (p.Turns != CraftWhy.None) { var why = p.Turns; p.Turns = CraftWhy.None; c.Doing = CraftDoing.Hovering; HomeCraft(k, why); if (why == CraftWhy.Hit) { c.LookAgain = 0; CraftHurt(k); } /* hurt badly: it sets down near by, as it would have at once without men on its ropes */ return; } p.Second = true; p.Way0 = now + 2;
    }

    /// <summary>FlyHeight, for a lifter that hangs over its ropes or lowers a crate: its drums lifting.ropeUp metres over the lowest of the four feet, whatever stands round about. The model's drums are 2.86 m over its skids.</summary>
    private float LiftHangs(in CraftSlot c)
    {
        var low = _g.Drawn(c.X, c.Z); if (c.Task == CraftTask.Lift) { low = float.MaxValue; for (var r = 0; r < RopeMost; r++) { var q = RopeFoot(c.X, c.Z, c.Yaw, r); low = MathF.Min(low, _g.Drawn(q.X, q.Y)); } } return low + MathF.Max(3, _d.Lifting.RopeUp) - 2.86f + CraftKindOf(c).Tall / 2;
    }
    private static bool HangsLow(in CraftSlot c) => c.Aim == CraftAim.Hover && c.High > 0 && c.Kind == CraftKind.LifterMach1 && c.Task is CraftTask.Lift or CraftTask.Route;

    /// <summary>The first of them is on his way out: from now on the trip's place is theirs to hold. A squad that was told something else meanwhile does that.</summary>
    private void SendsOn(ref TripSlot p)
    {
        if (p.Runs > 0) return; p.Runs = 1; if (p.Told) return; var first = Dist(p.ToX, p.ToZ, p.X, p.Z) < _d.Lifting.Square + 4; float x = first ? p.X : p.ToX, z = first ? p.Z : p.ToZ; for (var k = 0; k < Infantry; k++) if (_tripOf[k] == p.Number && Standing(_squads[k]) > 0) GiveSquad(_squads[k], new Told(OrderKind.Move, k, x, z));
    }

    /// <summary>Everybody aboard is out. Some were left behind: it goes for them while its coal lasts, else the next free one does. Nobody left: the trip is over and it goes home.</summary>
    private void ThenMore(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; p.Runs = Math.Max(1, p.Runs); if (ToFetch(p, out var x, out var z, out _) == 0 || p.Ends || Dist(x, z, p.ToX, p.ToZ) < _d.Lifting.Square * 2) { TripEnds(t); return; } var yaw = 0f;
        if (c.Flown < _d.Lifting.Range && TripPlace(x, z, false, t, _d.Lifting.Reach, out var fx, out var fz, ref yaw, out _)) { p.FromX = fx; p.FromZ = fz; SendCraft(k, fx, fz); TripGoes(ref p, TripStage.Comes, now); TripTask(ref c, p); return; }
        p.Craft = 0; TripGoes(ref p, TripStage.Waits, now); LeavesFor(k, CraftWhy.None);
    }

    /// <summary>It rises, if it stands in the field, and goes home. One in its bay or on the hangar's ground is left to the hangar.</summary>
    private void LeavesFor(int k, CraftWhy why)
    {
        ref var c = ref _craft[k]; NoTask(ref c); if (!Aloft(c)) { if (c.Goes != CraftGoes.Nowhere || HangarAt(c.Hangar) is var h and >= 0 && InBay(c, _hangars[h])) return; SendCraft(k, c.X, c.Z); } HomeCraft(k, why);
    }

    /// <summary>The trip is over: its squads are free, and its aircraft goes home (one on its way out of the hangar goes back in).</summary>
    private void TripEnds(int t, CraftWhy why = CraftWhy.None)
    {
        ref var p = ref _trips[t]; var number = p.Number; var k = CraftAt(p.Craft); for (var q = 0; q < _tripOf.Length; q++) if (_tripOf[q] == number) { _tripOf[q] = 0; LetBe(_squads[q]); }
        p = default; if (k < 0 || !IsLifter(_craft[k])) return; ref var c = ref _craft[k]; if (GoesOut(c.Goes)) { NoTask(ref c); StaysHere(k, CraftWhy.None); } else if (Aloft(c) && c.Home) NoTask(ref c); else LeavesFor(k, why);
    }
    /// <summary>Nothing of a trip is left with this squad. Whoever is still aboard gets out by LifterStep.</summary>
    private void LetBe(Squad s) { if (s.InCraft != 0 && !AnyAboard(s)) s.InCraft = 0; for (var i = s.First; i < s.First + s.Count && i < _tripMan.Length; i++) if (_b[i].Where != WhereIs.Aircraft) _tripMan[i] = default; }

    /// <summary>It has turned for home (hit, called home, a Rocket bug, no place). Men on its ropes come down first. With men aboard it takes them along, and they get out where it lands; with none, another may fetch them, but if the
    /// player called it home, or it found no place, the trip is over.</summary>
    private void TurnsBack(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; var why = c.Why; if (why == CraftWhy.Told) p.Ends = true;
        if (p.Stage == TripStage.Ropes && !p.Second) { AllRopeDown(ref p, c, now, false, out var hanging); if (hanging > 0) { c.Home = false; p.Turns = why == CraftWhy.None ? CraftWhy.Told : why; HoverCraft(k, p.ToX, p.ToZ, MathF.Max(3, _d.Lifting.RopeUp)); c.Doing = CraftDoing.Ropes; TripTask(ref c, p); return; } }
        if (AboardCraft(c.Number, out _) > 0)
        {
            for (var i = 0; i < FirstBug && i < _tripMan.Length; i++) if (_b[i].Where == WhereIs.Aircraft && _b[i].Within == c.Number && _tripMan[i].Does == TripDoes.ToDoor) _tripMan[i].Does = TripDoes.Sits; TripGoes(ref p, TripStage.Back, now); TripTask(ref c, p); return;
        }
        if (p.Ends) { TripEnds(t); return; } p.Craft = 0; NoTask(ref c); TripGoes(ref p, TripStage.Waits, now);
    }

    /// <summary>Back: wherever it comes down, at its hangar or hit in the field, they get out there and hold. Its Task is kept till then, or the hangar would draw it in with them aboard (BaysGiven).</summary>
    private void WithThemHome(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; if (Aloft(c)) return; if (p.Second) { if (DoorsShut(ref c)) { NoTask(ref c); p.Craft = 0; TripEnds(t); } return; } if (!DoorsOpen(ref p, ref c, now)) return;
        if (!p.Told) { p.Told = true; var at = OnField(c, RampEnd - 14, 0); for (var q = 0; q < Infantry; q++) if (_tripOf[q] == p.Number && AnyAboard(_squads[q])) GiveSquad(_squads[q], new Told(OrderKind.Move, q, at.X, at.Y)); } if (AllWalkOut(ref p, c, now)) p.Second = true;
    }

    // ---- The player changes his mind

    /// <summary>GiveSquad: a person's own order to a squad. Not aboard yet: it isn't fetched any more. In the air: it is done once they are out.</summary>
    private void LiftTold(Squad q, in Told o)
    {
        if ((uint)q.I >= (uint)_tripOf.Length || _tripOf[q.I] == 0 || o.Kind is OrderKind.HoldFire or OrderKind.Stance or OrderKind.Face or OrderKind.Post or OrderKind.FireAt) return; var t = TripAt(_tripOf[q.I]); if (t >= 0 && AnyAboard(q)) { _trips[t].Told = true; return; } _tripOf[q.I] = 0; LetBe(q); // its trip sees that nobody is left
    }

    /// <summary>CraftDo, come home, for one that stands on the ground (one in the air turns by HomeCraft): in its bay its route is over; with its doors open whoever is aboard gets out again.</summary>
    private void LiftStops(int k)
    {
        if ((uint)k >= (uint)_craft.Length || Aloft(_craft[k]) || TripOfCraft(_craft[k].Number) is not (var t and >= 0)) return; ref var p = ref _trips[t]; p.Ends = true; if (p.Kind == TripKind.Route) { RouteStops(t); return; }
        if (AboardCraft(_craft[k].Number, out _) == 0) { TripEnds(t, CraftWhy.Told); return; } if (p.Stage == TripStage.Boards) { TripGoes(ref p, TripStage.Puts, _tick * Dt); p.Runs = Math.Max(1, p.Runs); } // they keep the posts they had
    }
}
