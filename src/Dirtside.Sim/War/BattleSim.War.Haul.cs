using System.Numerics;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

/// <summary>A walk of supply as last planned: from one store to another. Why: <see cref="Haulage.NoHands"/>, <see cref="Haulage.Empty"/> or 0. Men: carried on foot (always, v0.1.2);
/// Trucks counts the men on it (the name is kept for the picture's LineNow).</summary>
internal struct SupplyLine { public int From, To, Trucks; public LineState State; public byte Why; public float X, Z; public bool Men; }

/// <summary>v0.1.2 (economy W1, B1 2.3): a labourer carrying a good on foot. Stage: 0 free, 1 walking to the store he takes from, 2 lifting (until Until), 3 walking with the load,
/// 4 setting it down or feeding a works (until Until). Many: what he was promised, then what he carries. Lead: the worker place + 1 of the team's leader when men carry as a team
/// (a howitzer by carry.howitzerTeam), 0 alone; Team: men in the team (the leader's); Place: his place in it (0 the leader). Feed: he tips it into a works' hopper.
/// v0.1.4 (note 4): AimX, AimZ: his own spot by the wall of the store he walks to now (<see cref="BattleSim"/>.CarrySpot).</summary>
internal struct Carry { public byte Stage, Team, Place; public bool Feed; public Good Good; public int From, To, FromSlot, ToSlot, Many, AskedAt, Until, Lead; public float AimX, AimZ; }

/// <summary>v0.1.4 (note 4): a walk from one store to another that a labourer gave up on (no headway, or empty pickups): nobody is sent on it again until Until. Strikes: empty pickups so far.</summary>
internal struct Shun { public int From, To, Until, Strikes; }

/// <summary>v0.1.1 (A2), by squad: its runner filling its ammo crate from a supply depot or the ship, or (a gun crew) one of the crew fetching shells for the stack by the gun.
/// Stage: 0 none, 1 on the way to the store, 2 on the way back with the load. Man: his body. Rounds, Shells, Rockets: what was promised, then what he carries.</summary>
internal struct Run { public byte Stage; public int Man, From, To, FromSlot, ToSlot, Rounds, Shells, Rockets, Way; }

/// <summary>Where a man carrying was lost lately: that walk is drawn red until then.</summary>
internal struct LineCut { public int From, To, Until; public float X, Z; }

/// <summary>Everything that carries in a war: where each labourer works, what each carries, the walks as last planned and those where a man was lost. Scratch for the planning lies here too.</summary>
internal sealed class Haulage : ILoaded
{
    public const int MostLines = 1024, MostCuts = 64, MostShuns = 64; public const byte NoHands = 1, Empty = 2;
    /// <summary>v0.1.4 (note 4), by labourer: the nearest he came to the wall he walks to on this leg, and the tick he last gained carry.stuckGain on it.</summary>
    public float[] Best = []; public int[] BestAt = [];
    /// <summary>v0.1.4 (note 4): walks given up lately (a fixed ring).</summary>
    public readonly Shun[] Shuns = new Shun[MostShuns];
    public int[] WorksAt = [], WorksSlot = [];
    /// <summary>v0.3.2 (contract; v032-workers, G02), by labourer: the job the player gave him by hand. Tie: a building's Number, a wreck's code (-2 - its Number), or -1 (none: the automatic
    /// share). TieHow: 0 none, 1 work (crew), 2 carry to a store, 3 labour (build, dig, take down, clear), 4 stand (walk to TieX, TieZ and wait). Sized with WorksAt (an old save: on load).</summary>
    public int[] Tie = []; public byte[] TieHow = []; public float[] TieX = [], TieZ = [];
    /// <summary>By labourer: seconds he has stood with nothing to do; after works.idleLeave he walks to wait by the nearest home or supply depot (v0.1.2: never into the ship).</summary>
    public float[] Idle = [];
    /// <summary>v0.1.8 (item 28), by labourer: the home or depot he waits by (its number, -1: none), kept while it stands so he settles there; and how many of his spots round it
    /// he could not reach (the next is tried; after three he waits where he stands).</summary>
    public int[] WaitAt = [], WaitTry = [];
    public readonly SupplyLine[] Lines = new SupplyLine[MostLines]; public int LinesN;
    /// <summary>By building place: seconds of work since its ground was last burnt, and how often it was.</summary>
    public readonly float[] Burnt = new float[WarState.Most]; public readonly int[] Scorched = new int[WarState.Most];
    /// <summary>v0.1.2 (3-hour run issue 1), by building place: seconds it has stood stalled (full, nothing to make, enough, or waiting for goods nobody brings). At crews.freeAfter its
    /// labourers are freed and it takes none until it can work again.</summary>
    public readonly float[] Stalled = new float[WarState.Most];
    /// <summary>By labourer: what he carries. By squad: its runner's trip to fill its ammo crate, or a gun crew's trip for shells.</summary>
    public Carry[] Hands = []; public Run[] Runs = [];
    /// <summary>Where a man carrying was lost lately (that walk is drawn red for supply.cutFor; sending goes on).</summary>
    public readonly LineCut[] Lost = new LineCut[MostCuts];
    /// <summary>Goods wait to be carried and nobody free took them (worked out once a second).</summary>
    [Made("worked out once a second")] public bool Waits;
    [Made("scratch of one planning")] public int[] Order = [], Planned = [], Crew = [], FreeHands = []; [Made("scratch")] public int HandsN; [Made("scratch of one second")] public bool[] StallNow = [];
    /// <summary>By building place: the count last said in its "Enough ..." words (they are made again only when it changes).</summary>
    [Made("words made from numbers")] public int[] EnoughSaid = [];

    public Haulage() { }
    public Haulage(int workers) { WorksAt = new int[workers]; WorksSlot = new int[workers]; Idle = new float[workers]; Array.Fill(WorksAt, -1); ((ILoaded)this).Loaded(); }
    void ILoaded.Loaded()
    {
        if (Idle.Length != WorksAt.Length) Idle = new float[WorksAt.Length]; Order = new int[WarState.Most]; Planned = new int[WarState.Most * WarState.Goods]; Crew = new int[WarState.Most]; StallNow = new bool[WarState.Most];
        if (Hands.Length != WorksAt.Length) Hands = new Carry[WorksAt.Length]; FreeHands = new int[WorksAt.Length]; EnoughSaid = new int[WarState.Most]; Array.Fill(EnoughSaid, -1);
        if (Best.Length != WorksAt.Length) { Best = new float[WorksAt.Length]; Array.Fill(Best, float.MaxValue); } if (BestAt.Length != WorksAt.Length) BestAt = new int[WorksAt.Length];
        if (WaitAt.Length != WorksAt.Length) { WaitAt = new int[WorksAt.Length]; Array.Fill(WaitAt, -1); } if (WaitTry.Length != WorksAt.Length) WaitTry = new int[WorksAt.Length];
        if (Tie.Length != WorksAt.Length) { Tie = new int[WorksAt.Length]; Array.Fill(Tie, -1); TieHow = new byte[WorksAt.Length]; TieX = new float[WorksAt.Length]; TieZ = new float[WorksAt.Length]; } // v0.3.2 (contract)
    }
}

// v0.1.2 (economy W1; the owner's AoE turn, B1 2.1-2.3, 3-hour run issues 1, 2, 7). Trucks carry nothing: the CX-12 Troop Transport carries a squad and goes only where the player sends it.
// Labourers carry on foot: what mines and farms dig, and piles left on the ground, to the nearest store that takes it; ammunition from the works to the depots (to the emptiest);
// rockets to the repair depots. v0.1.4 (note 9): bulk goods and guns go to the nearest linked store, the ship too, while that good has room in the network (BattleSim.War.Store.cs);
// works take their inputs straight from the network, so nothing is carried to them. Each man lifts, walks loaded and sets his load down; a howitzer goes on the shoulders of
// carry.howitzerTeam men. A man killed or taken off drops his load as a pile where he stood. v0.1.4 (note 4): a carrier walks to his own spot by the wall facing him and is there by the
// building's outline; with no headway for carry.stuckAfter seconds (or carry.pickupFails empty pickups) he gives the job up, that walk is shunned a while, and he is free again.
// Crews come first (crews.priority), then lines, Deconstruct and wrecks, then carrying. Planned once a second on one thread; men walk on many (deeds only); goods change hands on one.
public sealed partial class BattleSim
{
    private readonly Haulage _haul = new(WorkerSlots);
    private int FirstWorker => FirstTruck + TruckSlots;
    /// <summary>The kind "truck", plus one; 0: not looked up yet.</summary>
    [Made("from the data")] private int _truckKind1;
    /// <summary>A CX-12 Troop Transport with its driver (body kind "truck"; not the armed one, whose kind is another).</summary>
    private bool Hauler(in Body b) { if (_truckKind1 == 0) _truckKind1 = 1 + Array.FindIndex(_d.Kinds, k => k.Name == "truck"); return b.Role == Role.Driver && b.Kind == _truckKind1 - 1; }

    /// <summary>True: all 80 places for vehicles are taken. Why says so for the ship's panel.</summary>
    private static readonly string MostTrucks = $"Most vehicles: {TruckSlots} of {TruckSlots}";
    private bool TrucksFull(out string why)
    {
        why = ""; var n = 0; for (var t = 0; t < TruckSlots; t++) { ref var b = ref _b[FirstTruck + t]; if (b.Act != Act.Dead || !b.Gone) n++; } if (n < TruckSlots) return false; why = MostTrucks; return true;
    }

    /// <summary>A standing store of ours (or a pile) by number, found by its place first.</summary>
    private Structure? Store(int number, int slot) { var w = _w!; var s = (uint)slot < (uint)w.Buildings.Count && w.Buildings[slot].Number == number ? w.Buildings[slot] : Find(number); return s is { Stands: true } ? s : null; }

    /// <summary>A <see cref="FxKind.Goods"/> is carried out: a man on foot takes or puts down his load, or one who fights takes a crate of rounds. One thread.</summary>
    private void Handled(in Fx f)
    {
        var w = _w!; if ((uint)f.B >= (uint)w.Buildings.Count || (uint)f.A >= (uint)_b.Length) return; if (f.V == CarryMark) { var was = GC.GetAllocatedBytesForCurrentThread(); _measuring = true; Carried(f); _measuring = false; _economyBytes += GC.GetAllocatedBytesForCurrentThread() - was; return; } if (f.P < 0) Rearmed(ref _b[f.A], w.Buildings[f.B], f);
    }

    /// <summary>One labourer or vehicle driver for one tick (many threads: writes only itself and its deeds).</summary>
    private void Hand(int i, ref Body b, Squad q, FxList fx)
    {
        if (b.Role == Role.Driver && Drives(i, ref b)) return; ref var t = ref _task[i];
        if (b.Role == Role.Hand && _w is not null && HandFlees(i, ref b)) return; // v0.3.1 (plan 05 H4): bugs near: he runs (War/BattleSim.War.FootCrews.cs)
        if (b.Role == Role.Driver) // a vehicle nobody rides: where the player sent it (BattleSim.War.TruckOrders.cs), else parked
        {
            if (t.Duty == Duty.Go) { if (GoTo(i, ref b, t.X, t.Z, -1, Wheels(b), 3)) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); } else Do(ref b, Act.Run); b.Job = BodyJob.Driving; return; }
            Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); b.Job = BodyJob.Idle; return;
        }
        if (b.Role == Role.Hand && t.Duty == Duty.Carry && CarriesBy(i, ref b, fx)) return;
        if (b.Role == Role.Hand && t.Duty == Duty.Build && Building(i, ref b, q, ref t, fx)) { if (b.Job != BodyJob.LayingStrip /* v0310-strip */) b.Job = BodyJob.Digging; b.JobOf = 0; return; } // a labourer on a trench or bank line, Deconstruct or a wreck (BattleSim.War.Build.cs)
        var u = i - FirstWorker; var crew = (uint)u < (uint)_haul.WorksAt.Length && _haul.WorksAt[u] >= 0;
        if (b.Role == Role.Hand && t.Duty == Duty.Go && t.Other >= HangarWork && crew) { HangarHand(i, ref b, ref t); return; } // v0310-hangar: at work on an aircraft (BattleSim.War.HangarLoads.cs)
        if (b.Role == Role.Hand && t.Duty == Duty.Go)
        {
            var there = GoTo(i, ref b, t.X, t.Z, -1, _d.Kinds[b.Kind].Run * b.Pace, 1.2f); if (there) Do(ref b, crew ? Act.Work : Act.Idle); else Do(ref b, Act.Run);
            b.Job = crew ? BodyJob.Crew : there && (uint)u < (uint)_haul.TieHow.Length && _haul.TieHow[u] == TieStand ? BodyJob.Waiting /* v0.3.2 (v032-workers, G02): sent by hand, he waits where he was sent */ : BodyJob.Running; b.JobOf = crew && (uint)_haul.WorksSlot[u] < (uint)_w!.Buildings.Count ? (ushort)_w.Buildings[_haul.WorksSlot[u]].Kind : (ushort)0; return;
        }
        if (b.Role == Role.Hand && t.Duty == Duty.Leave) { if (GoTo(i, ref b, t.X, t.Z, -1, _d.Kinds[b.Kind].Walk * b.Pace, 3)) Do(ref b, Act.Idle); else Do(ref b, Act.Walk); b.Job = BodyJob.Waiting; b.JobOf = 0; return; } // to wait by a home or supply depot
        Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); b.Job = BodyJob.Idle; b.JobOf = 0;
    }

    private bool IdleHand(int i) => _b[i].Load == 0 && _b[i].Act == Act.Idle && !HandCarries(i - FirstWorker) && !(_b[i].Role == Role.Driver && (uint)(i - FirstTruck) < TruckSlots && _w!.Rides[i - FirstTruck].Armed); // a gun truck is never idle

    // ---- Crews: once a second, one thread. Mines, farms, furnaces and works that can work get labourers in the order of crews.priority (then the oldest first); a building stalled
    // crews.freeAfter seconds lets its crew go (3-hour run issue 1). Idle labourers come first, then carriers (who set their load down as a pile); never a man digging.

    private static bool Crewed(Purpose p) => p is Purpose.Mine or Purpose.Farm or Purpose.Works or Purpose.HandFurnace or Purpose.AdvancedFurnace or Purpose.Hangar /* v0310-hangar */; // v0.1.2 (C0): the advanced furnace is crewed by labourers

    /// <summary>By building kind: its place in crews.priority (the length of the list when it isn't named). Made once from the data.</summary>
    [Made("from the data")] private int[]? _crewRank;
    private int CrewRank(Structure s)
    {
        if (_crewRank is null) { var list = _d.Crews.Priority ?? []; _crewRank = new int[_d.Buildings.Length]; for (var k = 0; k < _crewRank.Length; k++) { var at = Array.IndexOf(list, _d.Buildings[k].Name); _crewRank[k] = at < 0 ? list.Length : at; } }
        return (uint)s.Kind < (uint)_crewRank.Length ? _crewRank[s.Kind] : int.MaxValue;
    }
    private float FreeAfter => MathF.Max(1, _d.Crews.FreeAfter);

    private void Workers()
    {
        HandsFlee(); // v0.3.1 (plan 05 H4): labourers with bugs near drop what they do and run
        var w = _w!; var h = _haul; var n = w.Buildings.Count; Array.Clear(h.Crew, 0, n); for (var k = 0; k < n; k++) { var s = w.Buildings[k]; if (s.Side == Side.Humans && Crewed(KindOf(s).Does)) s.Crew = 0; }
        IdleWait(); var free = FreeAfter; TiedCrews(); // v0.3.2 (v032-workers, G02): labourers set to a site by hand first, never freed for a stall (BattleSim.War.HandJobs.cs)
        for (var u = 0; u < h.WorksAt.Length; u++)
        {
            if (h.WorksAt[u] < 0 || h.TieHow[u] == TieWork) continue; var i = FirstWorker + u; var s = Store(h.WorksAt[u], h.WorksSlot[u]); if (!_b[i].Able || s is null || h.Crew[s.Slot] >= Want(s) /* v0.3.2: the crew the player set */ || h.Stalled[s.Slot] >= free) { Unwork(u); continue; } // stalled: freed (issue 1)
            h.WorksSlot[u] = s.Slot; h.Crew[s.Slot]++; ref var b = ref _b[i]; ref var t = ref _task[i]; float dx = t.X - b.X, dz = t.Z - b.Z; if (dx * dx + dz * dz < 4 * 4 || InYard(s, b.X, b.Z) /* v0310-hangar: he goes about in it */) s.Crew++; else if ((_tick / 20 + u) % 5 == 0) Toward(i, t.X, t.Z); // the way, asked again every 5 s
        }
        var m = 0; for (var k = 0; k < n; k++) { var s = w.Buildings[k]; var d = KindOf(s); if (s.Side == Side.Humans && s.Stands && Crewed(d.Does) && h.Stalled[k] < free && h.Crew[k] < Want(s) && m < h.Order.Length) h.Order[m++] = k; }
        for (var a = 1; a < m; a++) { var v = h.Order[a]; var s = w.Buildings[v]; var r = CrewRank(s); var j = a - 1; while (j >= 0 && (CrewRank(w.Buildings[h.Order[j]]) > r || CrewRank(w.Buildings[h.Order[j]]) == r && w.Buildings[h.Order[j]].Number > s.Number)) { h.Order[j + 1] = h.Order[j]; j--; } h.Order[j + 1] = v; }
        for (var o = 0; o < m; o++)
        {
            var k = h.Order[o]; var s = w.Buildings[k]; var d = KindOf(s); var want = Want(s);
            while (h.Crew[k] < want)
            {
                var best = CrewHand(s.X, s.Z); if (best < 0) return; if (HandCarries(best)) DropCarry(best); // B1 2.3: crews before carrying; his load lies where he stood
                var at = h.Crew[k]++; h.WorksAt[best] = s.Number; h.WorksSlot[best] = k; var a = at * MathF.Tau / MathF.Max(1, d.Crew) + s.Yaw; var r = MathF.Max(d.HalfWide, d.HalfDeep) + 2.5f; if (d.Does == Purpose.Hangar) { var stand = HangarStand(s, at); Toward(FirstWorker + best, stand.X, stand.Y); continue; } /* v0310-hangar */ Toward(FirstWorker + best, s.X + r * MathF.Sin(a), s.Z + r * MathF.Cos(a));
            }
        }
    }

    /// <summary>The labourer nearest a place who may be taken for a crew: idle ones first, then carriers; never one at work, digging or on a line. -1: none.</summary>
    private int CrewHand(float x, float z)
    {
        var h = _haul; var best = -1; var bd = float.MaxValue; var carrier = true;
        for (var u = 0; u < WorkerSlots && u < h.WorksAt.Length; u++)
        {
            if (h.WorksAt[u] >= 0 || _handDigs[u] != -1 || HandFleeing(u) || Tied(u)) continue; ref var b = ref _b[FirstWorker + u]; /* v0.3.2: never one set to a job by hand */ if (!b.Able || b.Broken || b.Role != Role.Hand) continue; var carries = HandCarries(u);
            float dx = b.X - x, dz = b.Z - z, d = dx * dx + dz * dz; if (carries && !carrier) continue; if (!carries && carrier) { carrier = false; bd = d; best = u; continue; } if (d < bd) { bd = d; best = u; }
        }
        return best;
    }

    // ---- Idle labourers never vanish (3-hour run issue 1): after works.idleLeave seconds with nothing to do one walks to the nearest home or supply depot of ours and waits beside it,
    // counted idle, ready for the next job. Once a second, one thread (from Workers).

    private void IdleWait()
    {
        var h = _haul; if (h.Idle.Length != h.WorksAt.Length || h.WaitAt.Length != h.WorksAt.Length) return; var wait = MathF.Max(0, _d.Works.IdleLeave);
        for (var u = 0; u < h.WorksAt.Length; u++)
        {
            var i = FirstWorker + u; ref var b = ref _b[i]; ref var t = ref _task[i]; if (!b.Able || b.Role != Role.Hand || h.WorksAt[u] >= 0 || HandCarries(u) || _handDigs[u] != -1 || HandFleeing(u) || Tied(u) /* v0.3.2: sent by hand, he stays */) { h.Idle[u] = 0; h.WaitAt[u] = -1; h.WaitTry[u] = 0; continue; }
            if (t.Duty == Duty.Leave)
            {
                float lx = t.X - b.X, lz = t.Z - b.Z; if (lx * lx + lz * lz < 16) { h.Idle[u] = 0; t = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; continue; } // there: he waits
                h.Idle[u] += 1; if (h.Idle[u] < wait) continue; h.Idle[u] = 0; h.WaitTry[u]++; t = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; // v0.1.8: he could not get there; his next spot
            }
            else if (t.Duty is not (Duty.Hold or Duty.Rest) || b.Act != Act.Idle || b.Load != 0) { h.Idle[u] = 0; h.WaitAt[u] = -1; h.WaitTry[u] = 0; continue; }
            else { h.Idle[u] += 1; if (h.Idle[u] < wait) continue; h.Idle[u] = 0; }
            // v0.1.8 (item 28): the building he waits by is kept while it stands, so he settles; only a new man, or one whose building fell, chooses again
            var by = h.WaitAt[u] >= 0 && Find(h.WaitAt[u]) is { } was && WaitsBy(was) ? was : WaitBy(b.X, b.Z, u); if (by is null) { h.WaitAt[u] = -1; continue; }
            if (by.Number != h.WaitAt[u]) { h.WaitAt[u] = by.Number; h.WaitTry[u] = 0; } if (h.WaitTry[u] >= 3) continue; // three spots he could not reach: he waits where he is
            var (x, z) = WaitSpot(by, u, h.WaitTry[u]);
            float dx = x - b.X, dz = z - b.Z; if (dx * dx + dz * dz < 6 * 6) continue; // already at his spot (v0.1.8, item 28: was 25 m, so men who stopped work together stayed in a knot)
            t = new Task { Duty = Duty.Leave, X = x, Z = z, Node = -1, Other = by.Number, Way = dx * dx + dz * dz < 80 * 80 ? 0 : 1 + WayAsk(x, z, _tick, b.X, b.Z) };
        }
    }

    /// <summary>Where labourer u waits: v0.1.8 (item 28) one of the standing homes and supply depots of ours no more than works.idleShare metres further than the nearest, chosen by
    /// u, so the idle spread over the base instead of crowding the one nearest; null: none.</summary>
    private Structure? WaitBy(float x, float z, int u)
    {
        var bd = float.MaxValue; foreach (var s in _w!.Buildings) { if (!WaitsBy(s)) continue; float dx = s.X - x, dz = s.Z - z; bd = MathF.Min(bd, MathF.Sqrt(dx * dx + dz * dz)); }
        if (bd == float.MaxValue) return null; var reach = bd + MathF.Max(0, _d.Works.IdleShare); var n = 0;
        foreach (var s in _w.Buildings) { if (!WaitsBy(s)) continue; float dx = s.X - x, dz = s.Z - z; if (dx * dx + dz * dz <= reach * reach) n++; }
        var pick = u % Math.Max(1, n); foreach (var s in _w.Buildings) { if (!WaitsBy(s)) continue; float dx = s.X - x, dz = s.Z - z; if (dx * dx + dz * dz <= reach * reach && pick-- == 0) return s; }
        return null;
    }
    private bool WaitsBy(Structure s) => s.Side == Side.Humans && s.Stands && !s.Doomed && KindOf(s).Does is Purpose.Home or Purpose.Depot;

    /// <summary>v0.1.8 (item 28): labourer u's own spot round building s: all the way round it, works.idleYard metres off its walls, each man at his own angle (the golden angle
    /// apart, so any few of them spread out) and in one of three rows works.idleGap apart. Never all in one block before the door. A spot on another building is passed over for
    /// the next angle; try moves him on to a later angle after a spot he could not reach.</summary>
    private (float X, float Z) WaitSpot(Structure s, int u, int tries)
    {
        var k = KindOf(s); float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw); var row = u / 5 % 3 * MathF.Max(1, _d.Works.IdleGap) + MathF.Max(1, _d.Works.IdleYard); (float X, float Z) spot = (s.X, s.Z);
        for (var step = 0; step < 8; step++)
        {
            var a = (u + tries * 3 + step) * 2.3999632f; float dx = MathF.Sin(a), dz = MathF.Cos(a);
            float across = dx * c - dz * n, along = dx * n + dz * c; // the way out in the building's own frame (across its front, and out of it)
            var wall = MathF.Min(k.HalfWide / MathF.Max(1e-3f, MathF.Abs(across)), k.HalfDeep / MathF.Max(1e-3f, MathF.Abs(along))); // how far out its wall is that way
            var r = wall + row; spot = (s.X + dx * r, s.Z + dz * r); if (!OnABuilding(spot.X, spot.Z, s)) return spot;
        }
        return spot;
    }
    private bool OnABuilding(float x, float z, Structure but) { foreach (var o in _w!.Buildings) if (o != but && !o.Ruin && Over(o, x, z)) return true; return false; }

    private void Toward(int i, float x, float z) { ref var b = ref _b[i]; float dx = x - b.X, dz = z - b.Z; _task[i] = new Task { Duty = Duty.Go, X = x, Z = z, Node = -1, Other = -1, Way = dx * dx + dz * dz < 80 * 80 ? 0 : 1 + WayAsk(x, z, _tick, b.X, b.Z) }; }
    private void Unwork(int u) { _haul.WorksAt[u] = -1; ref var t = ref _task[FirstWorker + u]; ref var b = ref _b[FirstWorker + u]; t = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; }

    // ---- What goes where

    private static float Apart(Structure a, Structure b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }
    private bool Ours(Structure s, Purpose p) => s.Side == Side.Humans && s.Stands && KindOf(s).Does == p;
    private bool IsPile(Structure s) => KindOf(s).Does == Purpose.Pile;

    /// <summary>What may be taken out of a store: all it holds that isn't on its way already; a furnace gives only what it made; a pile gives all it holds.</summary>
    private int Spare(Structure x, Good g) { var p = KindOf(x).Does; if (GivesOnlyMade(p) && g != MadeBy(x)) return 0; return x.Has[(int)g] - x.Going[(int)g]; }

    /// <summary>What one labourer carries of a good (war.json carry); a gun is one, carried by a team.</summary>
    private int LoadOf(Good g)
    {
        var c = _d.Carry; var n = Math.Max(1, g switch
        {
            Good.Cartridges => c.Cartridges, Good.Shells => c.Shells, Good.Rockets => c.Rockets, Good.Iron => c.Iron, Good.Copper => c.Copper, Good.Coal => c.Coal, Good.Food => c.Food, Good.IronOre => c.IronOre,
            Good.Steel => c.Steel, Good.Stone => c.Stone /* v0.3.4 (v034-stores, B11) */, Good.Howitzer or Good.Mortar => 1, _ => c.Ore,
        });
        return Bulk(g) ? Math.Max(1, (int)(n * _carryBulk)) : n; // v0.3.4 (v034-stores, B24): Extra carry weight (BattleSim.War.Stores.cs)
    }
    /// <summary>Men who carry one of a good together: a howitzer carry.howitzerTeam, a mortar carry.mortarTeam, the rest one.</summary>
    private int TeamOf(Good g) => Math.Clamp(g == Good.Howitzer ? _d.Carry.HowitzerTeam : g == Good.Mortar ? _d.Carry.MortarTeam : 1, 1, 8);

    /// <summary>Room a store has left for a good that carriers may fill: a supply depot's ammunition by its share, a repair depot's rockets. v0.1.4 (note 9): a pooled good, the
    /// network's room in the ship or a linked depot, a depot's own room when it is not linked.</summary>
    private int RoomFor(Structure s, Good g)
    {
        if (s.Side != Side.Humans || !s.Stands || s.Doomed) return 0; var p = KindOf(s).Does;
        if (Pooled(g)) return p is Purpose.Headquarters or Purpose.Depot ? NetOn(s) ? NetRoom(g) : p == Purpose.Depot ? OwnRoom(s, g) : 0 : 0;
        if (AmmoStore(p)) return Ammo(g) ? Math.Max(0, MostOf(s, g) - s.Has[(int)g] - s.Coming[(int)g]) : 0; // v0.3.4 (v034-stores, B13): a Magazine as a depot's ammunition
        if (p == Purpose.RepairDepot) return Math.Max(0, MostOf(s, g) - s.Has[(int)g] - s.Coming[(int)g]); return 0;
    }

    /// <summary>Where a good goes from a store: ammunition to the emptiest supply depot; v0.1.4 (note 9, the owner): a pooled good to the nearest store that takes it, the ship too. From a
    /// building in the network only a linked store, while the network has room for that good; from one outside (or a pile) also a depot not linked, in its own room. Shun: walks given up
    /// lately are left out (never for the words a full mine says). Null: none.</summary>
    private Structure? HomeFor(Structure from, Good g, bool shun = true)
    {
        if (Ammo(g)) return AmmoHome(from, g); if (!Pooled(g)) return null; var on = NetOn(from); var net = NetRoom(g); Structure? best = null; var bd = float.MaxValue;
        foreach (var s in _w!.Buildings)
        {
            if (s == from || !Storage(s) || !s.Stands || s.Doomed) continue; var linked = NetOn(s); if (on && !linked) continue; var room = linked ? net : KindOf(s).Does == Purpose.Depot ? OwnRoom(s, g) : 0;
            if (room <= 0 || shun && Shunned(from.Number, s.Number)) continue; var d = Apart(s, from); if (d < bd) { bd = d; best = s; }
        }
        return best;
    }

    /// <summary>Where ammunition from a works goes (the owner): the emptiest supply depot of ours by its share of room, the nearest when two are as empty. v0.1.2: never the ship. Null: no room.</summary>
    private Structure? AmmoHome(Structure from, Good g)
    {
        Structure? best = null; var bs = float.MaxValue; var bd = float.MaxValue;
        foreach (var s in _w!.Buildings)
        {
            if (s == from || s.Side != Side.Humans || !s.Stands || s.Doomed || !AmmoStore(KindOf(s).Does) /* v0.3.4 (v034-stores, B13): or a Magazine */) continue; var most = MostOf(s, g); var held = s.Has[(int)g] + s.Coming[(int)g]; if (held >= most) continue;
            var share = held / (float)Math.Max(1, most); var d = Apart(s, from); if (share < bs - 0.01f || share <= bs + 0.01f && d < bd) { bs = MathF.Min(bs, share); bd = d; best = s; }
        }
        return best;
    }

    /// <summary>The nearest standing ammo crate of ours within supply.crateReach of x, z that is not marked for Deconstruct and not being carried (crates W2), or null.</summary>
    private Structure? CrateNear(float x, float z)
    {
        Structure? best = null; var bd = _d.Supply.CrateReach * _d.Supply.CrateReach; foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does != Purpose.Crate || Lifted(s)) continue; float dx = s.X - x, dz = s.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = s; } } return best;
    }

    // ---- Piles (B1 2.5): goods set down on the ground. A drop within carry.pileJoin of a pile of that good joins it; past carry.pilesMost a drop joins the nearest pile of the good,
    // else it is lost. A pile is nobody's building (Side.Nobody): never a target, never seen by, never in the way, never counted for prices. Labourers carry it away; empty, it is gone.

    [Made("from the data")] private int[]? _pileKind;
    /// <summary>The building kind a pile of this good is: "pile_iron" and so on, else the plain "pile". -1: none.</summary>
    private int PileKind(Good g)
    {
        if (_pileKind is null) { _pileKind = new int[WarState.Goods]; var plain = BuildingKind("pile"); for (var k = 0; k < WarState.Goods; k++) { var own = BuildingKind("pile_" + PileName((Good)k)); _pileKind[k] = own >= 0 ? own : plain; } }
        return (uint)g < (uint)_pileKind.Length ? _pileKind[(int)g] : -1;
    }
    private static string PileName(Good g) => g switch { Good.IronOre => "iron_ore", _ => g.ToString().ToLowerInvariant() };

    /// <summary>n of a good set down at x, z: into a pile. One thread.</summary>
    private void SetDown(float x, float z, Good g, int n)
    {
        if (n <= 0 || _w is not { } w) return; var kind = PileKind(g); var join = MathF.Max(0, _d.Carry.PileJoin); Structure? near = null, nearest = null; float bd = join * join, nd = float.MaxValue; var piles = 0;
        foreach (var s in w.Buildings)
        {
            if (s.Ruin || KindOf(s).Does != Purpose.Pile) continue; piles++; if (s.Kind != kind) continue; float dx = s.X - x, dz = s.Z - z, d = dx * dx + dz * dz; if (d <= bd) { bd = d; near = s; } if (d < nd) { nd = d; nearest = s; }
        }
        if (near is null && kind >= 0 && piles < Math.Max(0, _d.Carry.PilesMost) && Room() && MathF.Abs(x) < _g.Half - 2 && MathF.Abs(z) < _g.Half - 2)
        {
            near = Place(kind, x, z, (x * 7.31f + z * 3.17f) % MathF.Tau, 0); if (near is not null) { near.Side = Side.Nobody; near.Known = true; near.Built = 1; near.Version++; }
        }
        near ??= nearest; if (near is null) { w.Out[1, (int)g] += n; return; } // nowhere to lie: lost
        near.Has[(int)g] += n; near.Version++;
    }

    /// <summary>A pile with nothing left in it (or promised out of it) is gone at once.</summary>
    private void PileGone(Structure s)
    {
        if (!IsPile(s) || s.Ruin) return; for (var g = 1; g < WarState.Goods; g++) if (s.Has[g] > 0 || s.Going[g] > 0) return; s.Ruin = true; s.RuinAt = LongFaded; s.Hp = 0; s.Version++;
    }

    // ---- Planning: once a second, one thread. Who carries what, from where to where. Nothing is allocated: scratch made when the war was made.

    private const ushort CarryMark = 0xCA22, TakeIt = 1, PutIt = 2;

    /// <summary>A labourer carrying now.</summary>
    private bool HandCarries(int u) => (uint)u < (uint)_haul.Hands.Length && _haul.Hands[u].Stage != 0;

    /// <summary>How many of a good a runner fetches (supply.runner*). 0: none.</summary>
    private int RunnerOf(Good g) { var su = _d.Supply; return Math.Max(0, g == Good.Cartridges ? su.RunnerRounds : g == Good.Shells ? su.RunnerShells : g == Good.Rockets ? su.RunnerRockets : 0); }
    private float CarryPace => Math.Clamp(_d.Supply.CarryPace, 0.1f, 1);

    /// <summary>Free labourers, for one planning.</summary>
    private void FreeHandsNow() { var h = _haul; h.HandsN = 0; if (h.FreeHands.Length < WorkerSlots || h.WorksAt.Length < WorkerSlots) return; for (var u = 0; u < WorkerSlots; u++) if (FreeHand(u) && !_b[FirstWorker + u].Broken) h.FreeHands[h.HandsN++] = u; }
    /// <summary>The free labourer nearest a place, taken off the free list; -1: none.</summary>
    private int TakeHand(float x, float z)
    {
        var h = _haul; var best = -1; var bd = float.MaxValue; for (var k = 0; k < h.HandsN; k++) { ref var b = ref _b[FirstWorker + h.FreeHands[k]]; float dx = b.X - x, dz = b.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = k; } }
        if (best < 0) return -1; var u = h.FreeHands[best]; h.FreeHands[best] = h.FreeHands[--h.HandsN]; return u;
    }

    /// <summary>One carry planned: a man (or a team for a gun) sent. False: not enough free hands, and the walk says so.</summary>
    private bool Send(Structure from, Structure to, Good g, int many)
    {
        var h = _haul; var team = TeamOf(g); if (Shunned(from.Number, to.Number)) return false; /* v0.1.4 (note 4): a walk given up lately */ if (h.HandsN < team) { ref var l = ref MenLine(from, to); l.Why = Haulage.NoHands; h.Waits = true; return false; }
        var lead = TakeHand(from.X, from.Z); if (lead < 0) return false; GiveCarry(lead, from, to, g, many, team > 1 ? lead + 1 : 0, (byte)team, 0);
        for (var p = 1; p < team; p++) { var u = TakeHand(from.X, from.Z); if (u < 0) break; GiveCarry(u, from, to, g, 0, lead + 1, 0, (byte)p); }
        MenLine(from, to); return true;
    }

    /// <summary>Once a second, one thread: who carries what on foot now, and the walks for the map and the Supply panel.</summary>
    private void PlanCarries()
    {
        var w = _w!; var h = _haul; var n = w.Buildings.Count; h.Waits = false; h.LinesN = 0; if (h.Hands.Length < WorkerSlots) return; FreeHandsNow(); Array.Clear(h.Planned, 0, Math.Min(h.Planned.Length, n * WarState.Goods));
        PlanTiedCarries(); // v0.3.2 (v032-workers, G02): labourers sent by hand to carry to one store (BattleSim.War.HandJobs.cs)
        // 1. (v0.1.4, note 9: works' inputs are no longer carried; they come straight from the network.) 2. Piles on the ground, to the nearest store that takes the good.
        for (var k = 0; k < n; k++)
        {
            var p = w.Buildings[k]; if (!IsPile(p) || !p.Stands) continue;
            for (var g = 1; g < WarState.Goods; g++)
            {
                var left = p.Has[g] - p.Going[g]; while (left > 0) { if (HomeFor(p, (Good)g) is not { } to) break; var many = Math.Min(Math.Min(left, LoadOf((Good)g)), Math.Max(1, RoomFor(to, (Good)g))); if (!Send(p, to, (Good)g, many)) break; left -= many; }
            }
        }
        // 3. What works made: ammunition to the emptiest supply depot (v0.1.4: pooled goods went straight into the network); a whole load at a time unless the works is nearly full.
        for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; if (s.Side != Side.Humans || !s.Stands || !Maker(s)) continue; var g = MadeBy(s); if (g == Good.None || Pooled(g)) continue; var made = s.Has[(int)g] - s.Going[(int)g];
            var least = Ammo(g) || g is Good.Howitzer or Good.Mortar || s.Has[(int)g] + OutEach(s) > KindOf(s).Holds ? 1 : LoadOf(g);
            while (made >= least && made > 0) { if (HomeFor(s, g) is not { } to) break; var many = Math.Min(Math.Min(made, LoadOf(g)), Math.Max(1, RoomFor(to, g))); if (!Send(s, to, g, many)) break; made -= many; }
        }
        // 4. Mines and farms: what they dug to the nearest supply depot with room. 3-hour run issue 2: the trip is skipped only when this mine already has a job this second (a works
        // nearer took it); a mine sends a whole load at a time, but a small one when it is full.
        for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; var d = KindOf(s); if (s.Side != Side.Humans || !s.Stands || d.Does is not (Purpose.Mine or Purpose.Farm)) continue; var g = d.Does == Purpose.Farm || s.Patch < 0 ? Good.Food : DugAt(s);
            if (h.Planned[k * WarState.Goods + (int)g] > 0) continue; var free = s.Has[(int)g] - s.Going[(int)g]; var least = s.Has[(int)g] >= d.Holds ? 1 : LoadOf(g);
            while (free >= least && free > 0) { if (HomeFor(s, g) is not { } to) break; var many = Math.Min(Math.Min(free, LoadOf(g)), Math.Max(1, RoomFor(to, g))); if (!Send(s, to, g, many)) break; free -= many; }
        }
        // 5. Rockets to the repair depots (the Sower fills up there), from the nearest supply depot or the ship with rockets to spare.
        for (var k = 0; k < n; k++)
        {
            var r = w.Buildings[k]; if (!Ours(r, Purpose.RepairDepot) || r.Doomed) continue; var need = WantOf(r, Good.Rockets) - (r.Has[(int)Good.Rockets] - r.Going[(int)Good.Rockets]) - r.Coming[(int)Good.Rockets];
            while (need > 0)
            {
                Structure? from = null; var bd = float.MaxValue; for (var o = 0; o < n; o++) { var x = w.Buildings[o]; if (x.Side != Side.Humans || !x.Stands || KindOf(x).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Magazine /* v0.3.4 (v034-stores) */) || Spare(x, Good.Rockets) <= 0) continue; var a = Apart(x, r); if (a < bd) { bd = a; from = x; } }
                if (from is null) break; var many = Math.Min(Math.Min(need, LoadOf(Good.Rockets)), Spare(from, Good.Rockets)); if (many <= 0 || !Send(from, r, Good.Rockets, many)) break; need -= many;
            }
        }
        PlanHangarCarries(); // 6. v0310-hangar: the hangars' own stores (BattleSim.War.Hangar.cs)
        PlanRuns();
        // What every walk is doing now.
        for (var u = 0; u < h.Hands.Length; u++) { ref var c = ref h.Hands[u]; if (c.Stage == 0 || c.Lead != 0 && c.Lead - 1 != u) continue; var a = Store(c.From, c.FromSlot); var b = Store(c.To, c.ToSlot); if (a is null || b is null) continue; ref var l = ref MenLine(a, b); l.Trucks += Math.Max(1, (int)c.Team); if (l.State != LineState.Cut) l.State = LineState.Moving; }
        for (var k = 0; k < h.Runs.Length; k++) { ref var r = ref h.Runs[k]; if (r.Stage == 0) continue; var a = Store(r.From, r.FromSlot); var b = Store(r.To, r.ToSlot); if (a is null || b is null) continue; ref var l = ref MenLine(a, b); l.Trucks++; if (l.State != LineState.Cut) l.State = LineState.Moving; }
        for (var k = 0; k < h.LinesN; k++) { ref var l = ref h.Lines[k]; if (l.State == LineState.Quiet && l.Why != 0) l.State = LineState.Waiting; }
    }

    /// <summary>The walk from one store to another, made if it isn't there yet; red while a man was lost on it lately (picture only).</summary>
    private ref SupplyLine MenLine(Structure from, Structure to)
    {
        var h = _haul; for (var k = 0; k < h.LinesN; k++) if (h.Lines[k].From == from.Number && h.Lines[k].To == to.Number) return ref h.Lines[k]; if (h.LinesN == Haulage.MostLines) return ref h.Lines[Haulage.MostLines - 1];
        ref var l = ref h.Lines[h.LinesN++]; l = new SupplyLine { From = from.Number, To = to.Number, State = LineState.Quiet, Men = true };
        foreach (ref readonly var c in h.Lost.AsSpan()) if (c.From == from.Number && c.To == to.Number && c.Until > _tick) { l.State = LineState.Cut; l.X = c.X; l.Z = c.Z; }
        return ref l;
    }

    /// <summary>A man carrying was lost on the walk from one store to another: drawn red for supply.cutFor (nobody stops sending).</summary>
    private void LostOn(int from, int to, float x, float z)
    {
        var h = _haul; var at = 0; for (var k = 0; k < Haulage.MostCuts; k++) { ref var c = ref h.Lost[k]; if (c.From == from && c.To == to) { at = k; break; } if (c.Until < h.Lost[at].Until) at = k; }
        h.Lost[at] = new LineCut { From = from, To = to, Until = _tick + (int)(_d.Supply.CutFor * ISimView.TicksPerSecond), X = x, Z = z };
    }

    /// <summary>A labourer is sent to carry so many of a good from one store to another; both ends are promised (only by the leader of a team: Many 0 for the others).</summary>
    private void GiveCarry(int u, Structure from, Structure to, Good g, int many, int lead = 0, byte team = 0, byte place = 0)
    {
        var h = _haul; h.Hands[u] = new Carry { Stage = 1, Good = g, From = from.Number, To = to.Number, FromSlot = from.Slot, ToSlot = to.Slot, Many = many, Lead = lead, Team = team, Place = place, Feed = Maker(to) && g is Good.IronOre or Good.Coal or Good.Copper or Good.Iron };
        if (many > 0) { from.Going[(int)g] += many; to.Coming[(int)g] += many; } if ((uint)u < (uint)h.Idle.Length) h.Idle[u] = 0; Watch(u); HeadCarry(u, from);
    }
    /// <summary>His way to a store: to his own spot by its wall (v0.1.4, note 4), asked again every 5 seconds.</summary>
    private void HeadCarry(int u, Structure to)
    {
        var i = FirstWorker + u; ref var b = ref _b[i]; ref var c = ref _haul.Hands[u]; var at = CarrySpot(to, u, b.X, b.Z); c.AimX = at.X; c.AimZ = at.Y; float dx = at.X - b.X, dz = at.Y - b.Z; c.AskedAt = _tick;
        _task[i] = new Task { Duty = Duty.Carry, X = at.X, Z = at.Y, Node = -1, Other = to.Number, Way = dx * dx + dz * dz < 80 * 80 ? 0 : 1 + WayAsk(at.X, at.Y, _tick, b.X, b.Z) };
    }

    /// <summary>v0.1.4 (note 4): where carrier u stands to take from or set down at a store: just outside the wall that faces him (carry.edgeGap), each man at his own place along it
    /// (carry.edgeSpread apart), as the bug workers each keep their own spot round a dig, so nobody walks into the middle of a building or queues at one corner. Any thread: reads only.</summary>
    private Vector2 CarrySpot(Structure s, int u, float fromX, float fromZ)
    {
        var d = KindOf(s); if (d.Does == Purpose.Hangar) return HangarFill(s, u); /* v0310-hangar: from behind, never among the aircraft */ float gap = MathF.Max(0, _d.Carry.EdgeGap), spread = MathF.Max(0, _d.Carry.EdgeSpread), c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), dx = fromX - s.X, dz = fromZ - s.Z;
        float lu = dx * c - dz * n, lv = dx * n + dz * c, hw = MathF.Max(0.3f, d.HalfWide), hd = MathF.Max(0.3f, d.HalfDeep), k = u * 7 % 13 - 6, pu, pv;
        if (MathF.Abs(lu) / hw >= MathF.Abs(lv) / hd) { pu = lu < 0 ? -hw - gap : hw + gap; pv = Math.Clamp(lv + k * spread, -hd, hd); }
        else { pv = lv < 0 ? -hd - gap : hd + gap; pu = Math.Clamp(lu + k * spread, -hw, hw); }
        return new(s.X + pu * c + pv * n, s.Z - pu * n + pv * c);
    }
    /// <summary>v0.1.4 (note 4): he stands by the store: within reach of its real outline (carry.edgeGap and a couple of steps; a man of a team further, by his place), or nearly there
    /// and pressed in a crowd at it (as the bug workers: in a crowd, nearly there is there). Any thread.</summary>
    private bool ByStore(Structure s, in Body b, int place = 0) { if (!BehindHangar(s, b.X, b.Z)) return false; /* v0310-hangar */ var e = Edge(s, b.X, b.Z, out _); var gap = MathF.Max(0, _d.Carry.EdgeGap); return e <= gap + 2.5f + place * 1.2f || e <= gap + 8 && b.Held > 0.8f; }

    // ---- v0.1.4 (note 4): stuck carriers. The leader (or a man alone) on his way to a store is watched every tick; no headway of carry.stuckGain on its wall for carry.stuckAfter
    // seconds (a team's leader: the furthest of his team, while they gather) and he gives the job up: bookings freed, a load set down as a pile, the walk shunned for carry.shunFor
    // seconds; he is a free hand again (counted idle) and planning gives him another job if there is one. carry.pickupFails empty pickups on one walk shun it too.

    private int StuckTicks => (int)(MathF.Max(1, _d.Carry.StuckAfter) * ISimView.TicksPerSecond);
    /// <summary>The watch on u starts again (a new leg).</summary>
    private void Watch(int u) { var h = _haul; if ((uint)u >= (uint)h.Best.Length || (uint)u >= (uint)h.BestAt.Length) return; h.Best[u] = float.MaxValue; h.BestAt[u] = _tick; }
    /// <summary>The walk from one store to the other was given up lately. One thread (or reads only).</summary>
    private bool Shunned(int from, int to) { foreach (ref readonly var x in _haul.Shuns.AsSpan()) if (x.From == from && x.To == to && x.Until > _tick) return true; return false; }
    /// <summary>The walk is shunned now (given up), or (an empty pickup) it gets a strike, and at carry.pickupFails strikes it is shunned. One thread.</summary>
    private void Shun(int from, int to, bool now)
    {
        var h = _haul.Shuns; var at = 0; for (var k = 0; k < h.Length; k++) { if (h[k].From == from && h[k].To == to) { at = k; break; } if (h[k].Until < h[at].Until) at = k; }
        if (h[at].From != from || h[at].To != to) h[at] = new Shun { From = from, To = to };
        if (!now && ++h[at].Strikes < Math.Max(1, _d.Carry.PickupFails)) return; h[at].Strikes = 0; h[at].Until = _tick + (int)(MathF.Max(0, _d.Carry.ShunFor) * ISimView.TicksPerSecond);
    }
    /// <summary>He (and his team) give the job up. One thread.</summary>
    private void GiveUp(int u) { ref var c = ref _haul.Hands[u]; Shun(c.From, c.To, true); DropCarry(u); Watch(u); }
    /// <summary>How far from a store's wall the furthest man of u's team stands (u himself counted).</summary>
    private float TeamFar(int u, Structure s)
    {
        var h = _haul; var key = u + 1; var far = Edge(s, _b[FirstWorker + u].X, _b[FirstWorker + u].Z, out _);
        for (var m = 0; m < h.Hands.Length; m++) { if (m == u || h.Hands[m].Stage == 0 || h.Hands[m].Lead != key) continue; far = MathF.Max(far, Edge(s, _b[FirstWorker + m].X, _b[FirstWorker + m].Z, out _)); } return far;
    }

    /// <summary>The leader of u's team (u himself when alone).</summary>
    private int LeadOf(int u) { var l = _haul.Hands[u].Lead; return l == 0 ? u : l - 1; }
    private bool Mate(int u) => _haul.Hands[u].Lead != 0 && _haul.Hands[u].Lead - 1 != u;

    /// <summary>A labourer stops carrying (with his whole team): what was promised is free again; a load on him is set down as a pile where he stands. Died: his walk is drawn red. One thread.</summary>
    private void DropCarry(int u, bool died = false)
    {
        if (!HandCarries(u)) return; var h = _haul; if (Mate(u)) { var lead = LeadOf(u); if (died) LostOn(h.Hands[u].From, h.Hands[u].To, _b[FirstWorker + u].X, _b[FirstWorker + u].Z); if (HandCarries(lead) && h.Hands[lead].Lead == lead + 1) { DropCarry(lead); return; } h.Hands[u] = default; _b[FirstWorker + u].Load = 0; Rest(u); return; }
        ref var c = ref h.Hands[u]; var g = (int)c.Good; var from = Store(c.From, c.FromSlot); var to = Store(c.To, c.ToSlot); ref var b = ref _b[FirstWorker + u];
        if (c.Stage == 1 && from is not null) from.Going[g] = Math.Max(0, from.Going[g] - c.Many); if (to is not null) to.Coming[g] = Math.Max(0, to.Coming[g] - c.Many);
        if (c.Stage >= 2 && c.Many > 0) SetDown(b.X, b.Z, c.Good, c.Many); /* B1 2.5: his load lies where he stood */ b.Load = 0; b.Many = 0; if (died) LostOn(c.From, c.To, b.X, b.Z);
        var key = c.Lead; c = default; Rest(u); if (from is not null) PileGone(from);
        if (key != 0) for (var m = 0; m < h.Hands.Length; m++) if (h.Hands[m].Stage != 0 && h.Hands[m].Lead == key) { h.Hands[m] = default; _b[FirstWorker + m].Load = 0; _b[FirstWorker + m].Many = 0; Rest(m); }
    }
    private void Rest(int u) { var i = FirstWorker + u; ref var b = ref _b[i]; if (b.Able && _task[i].Duty == Duty.Carry) _task[i] = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; }

    /// <summary>Every tick, one thread: carriers and runners who died, were taken off or lost where they go give it up; a lift or a setting down that is done goes on.</summary>
    private void StepCarries()
    {
        var h = _haul;
        for (var u = 0; u < h.Hands.Length; u++)
        {
            ref var c = ref h.Hands[u]; if (c.Stage == 0) continue; var i = FirstWorker + u; ref var b = ref _b[i]; if (!b.Able || b.Role != Role.Hand) { DropCarry(u, true); continue; }
            if (Mate(u)) { if (!HandCarries(LeadOf(u)) || h.Hands[LeadOf(u)].Lead != c.Lead) { c = default; b.Load = 0; b.Many = 0; Rest(u); } else if (_task[i].Duty != Duty.Carry) DropCarry(u); continue; } // the leader decides for his team
            var from = Store(c.From, c.FromSlot); var to = Store(c.To, c.ToSlot); if (to is null || to.Doomed || c.Stage == 1 && from is null || _task[i].Duty != Duty.Carry) { DropCarry(u); continue; }
            if (c.Team > 1 && !TeamWhole(u)) { DropCarry(u); continue; } // a mate lost: the gun is set down, a new team comes
            if (c.Stage == 2 && _tick >= c.Until) { c.Stage = 3; Watch(u); HeadCarry(u, to); TeamStage(u, 3, 0); }
            else if (c.Stage == 4 && _tick >= c.Until) Deliver(u, to);
            else if (c.Stage is 1 or 3 && _tick - c.AskedAt >= 100) HeadCarry(u, c.Stage == 1 ? from! : to);
            if (c.Stage is 1 or 3 && (uint)u < (uint)h.Best.Length && (uint)u < (uint)h.BestAt.Length) // v0.1.4 (note 4): the watch
            {
                float ax = c.AimX - b.X, az = c.AimZ - b.Z; var far = c.Stage == 1 && c.Team > 1 ? TeamFar(u, from!) : Left(ref b, c.AimX, c.AimZ, -1, MathF.Sqrt(ax * ax + az * az)); // the way still to walk: a detour round something is headway, back and forth is not
                if (far < h.Best[u] - MathF.Max(0, _d.Carry.StuckGain)) { h.Best[u] = far; h.BestAt[u] = _tick; } else if (_tick - h.BestAt[u] > StuckTicks) GiveUp(u);
            }
        }
        for (var k = 0; k < h.Runs.Length; k++)
        {
            ref var r = ref h.Runs[k]; if (r.Stage == 0) continue; ref var b = ref _b[r.Man]; if (!b.Able) { DropRun(k, true); continue; }
            var gun = k >= Infantry; var from = Store(r.From, r.FromSlot); var to = Store(r.To, r.ToSlot);
            if (to is null || to.Doomed || Lifted(to) || r.Stage == 1 && (from is null || from.Doomed || Lifted(from)) /* v0.1.2 (crates W2): a crate picked up by a team is no store to go to; a loaded runner sets his load down */ /* review: the store he goes to marked for Deconstruct frees it too */ || b.Broken || b.Group != k || (gun ? to.Tube != k - Infantry && !PostRunTo(k, to) /* v0.3.4 (v034-sky): a post's run goes to its own post */ : _squads[k].Fetcher != r.Man)) DropRun(k, false);
        }
    }

    /// <summary>Every man of u's team is alive and still in it.</summary>
    private bool TeamWhole(int u)
    {
        var h = _haul; var key = u + 1; var n = 1; for (var m = 0; m < h.Hands.Length; m++) if (m != u && h.Hands[m].Stage != 0 && h.Hands[m].Lead == key) { ref var b = ref _b[FirstWorker + m]; if (!b.Able || b.Role != Role.Hand) return false; n++; }
        return n >= h.Hands[u].Team;
    }
    /// <summary>The leader's team goes to the stage he is at (from one thread).</summary>
    private void TeamStage(int u, byte stage, int until)
    {
        var h = _haul; if (h.Hands[u].Team <= 1) return; var key = u + 1; for (var m = 0; m < h.Hands.Length; m++) { if (m == u || h.Hands[m].Stage == 0 || h.Hands[m].Lead != key) continue; h.Hands[m].Stage = stage; h.Hands[m].Until = until; _task[FirstWorker + m] = new Task { Duty = Duty.Carry, X = _b[FirstWorker + u].X, Z = _b[FirstWorker + u].Z, Node = -1, Other = -1 }; }
    }

    /// <summary>The load is down: into the store at last; he (and his team) are free. One thread.</summary>
    private void Deliver(int u, Structure to)
    {
        ref var c = ref _haul.Hands[u]; var g = (int)c.Good; to.Has[g] += c.Many; to.Coming[g] = Math.Max(0, to.Coming[g] - c.Many); to.Version++; Delivered(to, (Good)g, c.Many); /* v0.3.2 (contract; v032-field, G19) */ ref var b = ref _b[FirstWorker + u]; b.Load = 0; b.Many = 0;
        var key = c.Team > 1 ? u + 1 : -1; c = default; Rest(u); if (key > 0) for (var m = 0; m < _haul.Hands.Length; m++) if (_haul.Hands[m].Stage != 0 && _haul.Hands[m].Lead == key) { _haul.Hands[m] = default; _b[FirstWorker + m].Load = 0; Rest(m); }
    }

    /// <summary>A labourer's walk with his load (many threads: writes only himself and a deed). He lifts, walks loaded, sets down or feeds; in a team the others keep their places
    /// round the leader, who lifts for them all once they are there.</summary>
    private bool CarriesBy(int i, ref Body b, FxList fx)
    {
        var u = i - FirstWorker; if ((uint)u >= (uint)_haul.Hands.Length) return false; ref readonly var c = ref _haul.Hands[u]; if (c.Stage == 0) return false; var w = _w!;
        var mate = c.Lead != 0 && c.Lead - 1 != u; var run = _d.Kinds[b.Kind].Run * b.Pace;
        b.Job = !mate && c.Stage is 1 or 3 && (uint)u < (uint)_haul.BestAt.Length && _tick - _haul.BestAt[u] > StuckTicks / 2 ? BodyJob.Stuck : BodyJob.Carrying; b.JobOf = (ushort)c.Good; // v0.1.4 (note 4): "Stuck" while he makes no headway
        switch (c.Stage)
        {
            case 1:
            {
                if ((uint)c.FromSlot >= (uint)w.Buildings.Count) return false; var s = w.Buildings[c.FromSlot];
                if (!ByStore(s, b, c.Place) && !GoTo(i, ref b, c.AimX, c.AimZ, -1, run, 1f)) { Do(ref b, Act.Run); return true; } // v0.1.4 (note 4): to his spot; there by the outline
                Move(i, ref b, 0, 0, false); if (mate || c.Team > 1 && !TeamThere(u, s)) { Do(ref b, Act.Idle); return true; } // a team lifts together
                Do(ref b, Act.Lift); ref var f = ref fx.Add(FxKind.Goods, i, c.FromSlot); f.V = CarryMark; f.W = TakeIt; return true;
            }
            case 2: Move(i, ref b, 0, 0, false); Do(ref b, Act.Lift); return true;
            case 3:
            {
                if (mate) // keeps his place round his leader
                {
                    ref readonly var lead = ref _b[FirstWorker + c.Lead - 1]; var (sin, cos) = MathF.SinCos(lead.Yaw); var (ax, az) = TeamSpot(c.Place); float x = lead.X + cos * ax + sin * az, z = lead.Z - sin * ax + cos * az;
                    if (GoTo(i, ref b, x, z, -1, run * 1.2f, 0.3f)) { Move(i, ref b, 0, 0, false); b.Yaw = lead.Yaw; } Do(ref b, Act.TeamCarry); return true;
                }
                if ((uint)c.ToSlot >= (uint)w.Buildings.Count) return false; var s = w.Buildings[c.ToSlot]; var pace = run * CarryPace * (c.Team > 1 ? Math.Clamp(_d.Supply.CratePace / CarryPace, 0.3f, 1) : 1);
                if (!ByStore(s, b) && !GoTo(i, ref b, c.AimX, c.AimZ, -1, pace, 1f)) { Do(ref b, c.Team > 1 ? Act.TeamCarry : Act.Carry); return true; }
                Move(i, ref b, 0, 0, false); Do(ref b, c.Feed ? Act.Feed : Act.SetDown); ref var f = ref fx.Add(FxKind.Goods, i, c.ToSlot); f.V = CarryMark; f.W = PutIt; return true;
            }
            default: Move(i, ref b, 0, 0, false); Do(ref b, c.Feed ? Act.Feed : Act.SetDown); return true;
        }
    }

    /// <summary>Where a man of a team walks, in his leader's frame (across, along): the leader at the front left of the frame, the others beside and behind him.</summary>
    internal static (float Across, float Along) TeamSpot(int place) => place switch { 1 => (1.3f, 0), 2 => (0, -2.4f), 3 => (1.3f, -2.4f), 4 => (0.65f, -3.4f), _ => (0.65f * (place % 3), -1.2f * (place / 3)) };

    /// <summary>Every man of the leader u's team stands by the store, by its outline (any thread: reads only).</summary>
    private bool TeamThere(int u, Structure s)
    {
        var h = _haul; var key = u + 1; for (var m = 0; m < h.Hands.Length; m++) { if (m == u || h.Hands[m].Stage == 0 || h.Hands[m].Lead != key) continue; ref readonly var b = ref _b[FirstWorker + m]; if (!ByStore(s, b, h.Hands[m].Place + 3)) return false; } return true;
    }

    /// <summary>A runner's or a gun crew's man's walk (many threads: writes only himself and a deed). Speed: his running pace; loaded, supply.carryPace of it.</summary>
    private void RunWalk(int i, ref Body b, in Run r, float speed, FxList fx)
    {
        var w = _w!; var slot = r.Stage == 1 ? r.FromSlot : r.ToSlot; if ((uint)slot >= (uint)w.Buildings.Count) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; } var s = w.Buildings[slot]; var d = KindOf(s); var loaded = r.Stage == 2;
        if (!GoTo(i, ref b, s.X, s.Z, -1, speed * (loaded ? CarryPace : 1), MathF.Max(d.HalfWide, d.HalfDeep) + 2)) { Do(ref b, b.Climb > 0 ? Act.Emerge : loaded ? Act.Carry : Act.Run); return; }
        Do(ref b, loaded ? Act.SetDown : Act.Lift); ref var f = ref fx.Add(FxKind.Goods, i, slot); f.V = CarryMark; f.W = loaded ? PutIt : TakeIt; // v0.1.2 (crates W2): he sets his load down by the crate or the gun
    }

    /// <summary>A man on foot takes or puts down his load (FxKind.Goods with CarryMark). One thread.</summary>
    private void Carried(in Fx f)
    {
        var s = _w!.Buildings[f.B]; ref var b = ref _b[f.A]; var u = f.A - FirstWorker;
        if ((uint)u < (uint)_haul.Hands.Length && b.Role == Role.Hand) { HandDeed(u, s, f.W); return; }
        var k = b.Group; if ((uint)k < (uint)_haul.Runs.Length && _haul.Runs[k].Stage != 0 && _haul.Runs[k].Man == f.A) RunDeed(k, s, f.W);
    }

    private void HandDeed(int u, Structure s, ushort what)
    {
        ref var c = ref _haul.Hands[u]; var i = FirstWorker + u; ref var b = ref _b[i]; var g = (int)c.Good;
        if (what == TakeIt && c.Stage == 1 && s.Number == c.From)
        {
            var to = Store(c.To, c.ToSlot); var n = s.Stands && to is not null ? Math.Clamp(Math.Min(c.Many, s.Has[g]), 0, ushort.MaxValue) : 0; s.Going[g] = Math.Max(0, s.Going[g] - c.Many);
            if (to is not null) to.Coming[g] = Math.Max(0, to.Coming[g] - (c.Many - n)); if (n == 0) { Shun(c.From, c.To, false); /* v0.1.4 (note 4): an empty pickup is a strike */ c.Many = 0; DropCarry(u); PileGone(s); return; }
            s.Has[g] -= n; s.Version++; c.Many = n; c.Stage = 2; c.Until = _tick + (int)MathF.Ceiling(MathF.Max(0, _d.Carry.LiftSeconds) * ISimView.TicksPerSecond); b.Load = (byte)g; b.Many = (ushort)n;
            TeamStage(u, 2, c.Until); // a team carries it on its poles: only the leader holds the load, so the gun is drawn once, in the middle of the team (review)
            PileGone(s);
        }
        else if (what == PutIt && c.Stage == 3 && s.Number == c.To)
        {
            c.Stage = 4; c.Until = _tick + (int)MathF.Ceiling(MathF.Max(0, c.Feed ? _d.Carry.FeedSeconds : _d.Carry.SetSeconds) * ISimView.TicksPerSecond); TeamStage(u, 4, c.Until);
        }
    }

    // ---- Runners: a rifle squad's runner fills the ammo crate near his squad; a man of a gun's crew stacks shells by his gun. Planned once a second with the carrying.

    private static int Of(in Run r, Good g) => g == Good.Cartridges ? r.Rounds : g == Good.Shells ? r.Shells : g == Good.Rockets ? r.Rockets : 0;
    private static void Set(ref Run r, Good g, int n) { if (g == Good.Cartridges) r.Rounds = n; else if (g == Good.Shells) r.Shells = n; else if (g == Good.Rockets) r.Rockets = n; }
    /// <summary>The way a runner on a trip walks (his squad's thinking keeps it on him), or the way he had.</summary>
    private int RunWay(int group, int i, int way) => (uint)group < (uint)_haul.Runs.Length && _haul.Runs[group] is { Stage: not 0 } r && r.Man == i ? r.Way : way;

    private void PlanRuns()
    {
        var w = _w!; var h = _haul; var su = _d.Supply; if (h.Runs.Length != _squads.Length) h.Runs = new Run[_squads.Length]; // sized once, when the war's first planning comes
        for (var k = 0; k < Infantry; k++)
        {
            // A rifle squad, not moving, not in melee, not short itself (then its runner fetches for it): the crate nearest it under supply.crateLow full.
            var q = _squads[k]; if (h.Runs[k].Stage != 0 || q.Trade != Trade.Soldiers || q.Able <= 2 || q.Fetcher >= 0 || q.Enter >= 0 || q.Carried || q.Order is Order.FallBack or Order.Counter or Order.Reinforce || q.Ammo < _d.Squads.LowAmmo) continue;
            if (CrateNear(q.X, q.Z) is not { } crate || InMelee(q)) continue; var share = 0f; var kinds = 0; foreach (var g in AmmoGoods) { var most = MostOf(crate, g); if (most <= 0) continue; share += (crate.Has[(int)g] + crate.Coming[(int)g]) / (float)most; kinds++; }
            if (kinds == 0 || share / kinds >= su.CrateLow) continue;
            Structure? from = null; var bd = float.MaxValue; foreach (var s in w.Buildings)
            {
                if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Magazine /* v0.3.4 (v034-stores) */)) continue; var any = false; foreach (var g in AmmoGoods) if (Math.Min(RunnerOf(g), Math.Min(MostOf(crate, g) - crate.Has[(int)g] - crate.Coming[(int)g], s.Has[(int)g] - s.Going[(int)g])) > 0) any = true;
                if (!any) continue; var d = Apart(s, crate); if (d < bd) { bd = d; from = s; }
            }
            if (from is null) continue; var man = -1; for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Role is Role.Gunner or Role.Leader || _task[i].Duty == Duty.Help || b.Carries >= 0 || b.Load != 0 || IsCarrier(i)) continue; if (man < 0 || b.Role == Role.Assistant || _b[man].Role == Role.Engineer && b.Role != Role.Engineer) man = i; }
            if (man < 0) continue; ref var r = ref h.Runs[k]; r = new Run { Stage = 1, Man = man, From = from.Number, FromSlot = from.Slot, To = crate.Number, ToSlot = crate.Slot };
            foreach (var g in AmmoGoods) { var n = Math.Max(0, Math.Min(RunnerOf(g), Math.Min(MostOf(crate, g) - crate.Has[(int)g] - crate.Coming[(int)g], from.Has[(int)g] - from.Going[(int)g]))); Set(ref r, g, n); from.Going[(int)g] += n; crate.Coming[(int)g] += n; }
            q.Fetcher = man; _task[man].Duty = Duty.Fetch; r.Way = WayTo(man, from); _task[man].Way = r.Way;
        }
        foreach (var s in w.Buildings)
        {
            // A gun: one of its crew fetches supply.runnerShells shells from a store within supply.gunStackFrom while the stack has room for them (supply.gunStack).
            if (s.Tube < 0 || s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.Gun) continue; var k = Infantry + s.Tube; if ((uint)k >= (uint)h.Runs.Length || h.Runs[k].Stage != 0) continue;
            var most = MostOf(s, Good.Shells); var room = most - s.Has[(int)Good.Shells] - s.Coming[(int)Good.Shells]; var each = RunnerOf(Good.Shells); if (each <= 0 || room <= 0) continue; // review: up to the cap, the last trip carries what fits (with room under one load it stopped at 8 of 10)
            if (Draw(s.X, s.Z, MathF.Max(0, su.GunStackFrom), Good.Shells) is not { Doomed: false } from) continue; var many = Math.Min(Math.Min(each, room), from.Has[(int)Good.Shells] - from.Going[(int)Good.Shells]); if (many <= 0) continue;
            var q = _squads[k]; var able = 0; var man = -1; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && !_b[i].Broken && _b[i].Load == 0) { able++; man = i; }
            if (man < 0 || able <= 2 && s.Has[(int)Good.Shells] > 0 || InMelee(q)) continue; // two keep the gun firing while there are shells by it; none goes while the crew is in melee (the owner's runner rule)
            ref var r = ref h.Runs[k]; r = new Run { Stage = 1, Man = man, From = from.Number, FromSlot = from.Slot, To = s.Number, ToSlot = s.Slot, Shells = many }; from.Going[(int)Good.Shells] += many; s.Coming[(int)Good.Shells] += many;
            r.Way = WayTo(man, from); _task[man].Way = r.Way;
        }
        PostRuns(); // v0.3.4 (contract; v034-sky): a Sky gun's or a Gun nest's crewman fetches
    }

    /// <summary>Asks the war's way maps for a way there (their own; warmed as each is first asked): what they make is not the economy's, so the measuring leaves it out.</summary>
    private int WayAsk(float x, float z, int tick, float fromX, float fromZ) { var was = GC.GetAllocatedBytesForCurrentThread(); var way = _w!.Ways.Ask(x, z, tick, fromX, fromZ); if (_measuring) _economyBytes -= GC.GetAllocatedBytesForCurrentThread() - was; return way; }

    /// <summary>The way down the war's maps to a store, for a far one (0: straight there).</summary>
    private int WayTo(int i, Structure to) { ref var b = ref _b[i]; float dx = to.X - b.X, dz = to.Z - b.Z; return dx * dx + dz * dz < 80 * 80 ? 0 : 1 + WayAsk(to.X, to.Z, _tick, b.X, b.Z); }

    /// <summary>A runner's trip is given up: promises freed; a load in his arms is set down where he stands as a pile (v0.1.2, the owner: "a runner's crate destroyed while carried:
    /// the crate is dropped"; labourers carry it on). Died: his walk is drawn red. One thread.</summary>
    private void DropRun(int k, bool died)
    {
        var h = _haul; ref var r = ref h.Runs[k]; if (r.Stage == 0) return; var w = _w!; var from = Store(r.From, r.FromSlot); var to = Store(r.To, r.ToSlot); ref var b = ref _b[r.Man];
        foreach (var g in AmmoGoods) { var n = Of(r, g); if (n <= 0) continue; if (r.Stage == 1 && from is not null) from.Going[(int)g] = Math.Max(0, from.Going[(int)g] - n); if (to is not null) to.Coming[(int)g] = Math.Max(0, to.Coming[(int)g] - n); if (r.Stage == 2) SetDown(b.X, b.Z, g, n); }
        if (r.Stage == 2) { b.Load = 0; b.Many = 0; } if (died) LostOn(r.From, r.To, b.X, b.Z); var q = _squads[k]; if (q.Fetcher == r.Man) q.Fetcher = -1; if (k >= Infantry) _task[r.Man].Way = 0; r = default;
    }

    private void RunDeed(int k, Structure s, ushort what)
    {
        ref var r = ref _haul.Runs[k]; ref var b = ref _b[r.Man];
        if (what == TakeIt && r.Stage == 1 && s.Number == r.From)
        {
            var to = Store(r.To, r.ToSlot); var got = 0; var first = Good.None;
            foreach (var g in AmmoGoods)
            {
                var want = Of(r, g); if (want <= 0) continue; s.Going[(int)g] = Math.Max(0, s.Going[(int)g] - want); var n = s.Stands && to is not null ? Math.Clamp(s.Has[(int)g], 0, want) : 0; s.Has[(int)g] -= n;
                if (to is not null) to.Coming[(int)g] = Math.Max(0, to.Coming[(int)g] - (want - n)); Set(ref r, g, n); got += n; if (n > 0 && first == Good.None) first = g;
            }
            if (got == 0 || to is null) { var q = _squads[k]; if (q.Fetcher == r.Man) q.Fetcher = -1; if (k >= Infantry) _task[r.Man].Way = 0; r = default; return; }
            r.Stage = 2; b.Load = (byte)first; b.Many = (ushort)Math.Min(got, ushort.MaxValue); r.Way = WayTo(r.Man, to); _task[r.Man].Way = r.Way;
        }
        else if (what == PutIt && r.Stage == 2 && s.Number == r.To)
        {
            foreach (var g in AmmoGoods) { var n = Of(r, g); if (n <= 0) continue; s.Coming[(int)g] = Math.Max(0, s.Coming[(int)g] - n); if (KindOf(s).Does == Purpose.Crate && (s.Takes & Bit(g)) == 0) SetDown(b.X, b.Z, g, n); else s.Has[(int)g] += n; } // v0.1.2 (crates W2): a kind switched off on the way never goes in: it is set down by the crate
            b.Load = 0; b.Many = 0; var q = _squads[k]; if (q.Fetcher == r.Man) q.Fetcher = -1; if (k >= Infantry) _task[r.Man].Way = 0; r = default;
        }
    }

    // ---- Shown

    public int CopyLines(Span<LineNow> into)
    {
        if (_w is null) return 0; var h = _haul; var n = 0; for (var k = 0; k < h.LinesN && n < into.Length; k++)
        {
            ref readonly var l = ref h.Lines[k]; if (BugEyes && !ShowAllNow && (Find(l.From) is not { } a || !KnownToViewer(a) || Find(l.To) is not { } b || !KnownToViewer(b))) continue; /* v0.2.1: seen by the bugs, a line only between works they have found */ var why = l.State switch { LineState.Cut => "A labourer was lost here", LineState.Moving => "", _ => l.Why == Haulage.NoHands ? "Waiting for carriers" : l.Why == Haulage.Empty ? "Nothing there to bring" : "" };
            into[n++] = new LineNow(l.From, l.To, l.State, l.Trucks, l.X, l.Z, why, true);
        }
        return n;
    }

    /// <summary>The way men walk a line: straight from one store to the other.</summary>
    public int CopyLineWay(in LineNow line, Span<Vector2> into)
    {
        if (_w is null || into.Length < 2 || Find(line.From) is not { } a || Find(line.To) is not { } b) return 0;
        into[0] = new(a.X, a.Z); into[1] = new(b.X, b.Z); return 2;
    }
}
