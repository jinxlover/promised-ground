using System.Numerics;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

/// <summary>What one truck is carrying for nobody's orders. Stage: 0 free, 1 on the way to the store it loads at, 2 loading, 3 on the way with the load, 4 unloading.</summary>
internal struct Haul { public byte Stage; public Good Good; public int From, To, FromSlot, ToSlot, Many, Until, AskedAt; }

/// <summary>A line of supply as last planned: from one store to another. Why: <see cref="Haulage.NoTruck"/>, <see cref="Haulage.Empty"/> or 0.</summary>
internal struct SupplyLine { public int From, To, Trucks; public LineState State; public byte Why; public float X, Z; }

/// <summary>Where a truck was lost: nobody drives from that store to that one until then.</summary>
internal struct LineCut { public int From, To, Until; public float X, Z; }

/// <summary>Everything that carries in a war: what each truck does, where each worker works, the lines as last planned and those cut. Scratch for the planning lies here too.</summary>
internal sealed class Haulage : ILoaded
{
    public const int MostLines = 1024, MostCuts = 64, MostJobs = 2048; public const byte NoTruck = 1, Empty = 2;
    public Haul[] Trucks = []; public int[] WorksAt = [], WorksSlot = [];
    /// <summary>Build 4, by worker: seconds he has stood with nothing to do; after works.idleLeave he walks back to the ship and is gone. WentHome: those gone since the news last said so.</summary>
    public float[] Idle = []; public int WentHome; public readonly SupplyLine[] Lines = new SupplyLine[MostLines]; public int LinesN; public readonly LineCut[] Cuts = new LineCut[MostCuts];
    /// <summary>By building place: seconds of work since its ground was last burnt, and how often it was.</summary>
    public readonly float[] Burnt = new float[WarState.Most]; public readonly int[] Scorched = new int[WarState.Most];
    /// <summary>By building place, as last planned: ammunition wanted by the depots that are filled from it (rounds, shells, rockets: Build 5).</summary>
    public readonly int[] Extra = new int[WarState.Most * 3];
    /// <summary>Build 5 (the repair depot), by truck: the number of the repair depot a damaged cargo truck drives to or waits at to be mended (it carries nothing meanwhile); -1 none.</summary>
    public int[] MendAt = [];
    public struct Job { public int From, To, Need; public Good Good; public byte First; }
    [Made("scratch of one planning")] public float[] Key = [], Home = []; [Made("scratch of one planning")] public int[] Order = [], Need = [], Crew = [], Free = []; [Made("scratch of one planning")] public Job[] Jobs = []; [Made("scratch")] public int JobsN, FreeN;

    public Haulage() { }
    public Haulage(int trucks, int workers) { Trucks = new Haul[trucks]; WorksAt = new int[workers]; WorksSlot = new int[workers]; Idle = new float[workers]; Array.Fill(WorksAt, -1); ((ILoaded)this).Loaded(); }
    void ILoaded.Loaded() { if (Idle.Length != WorksAt.Length) Idle = new float[WorksAt.Length]; /* a save from before Build 4 */ if (MendAt.Length != Trucks.Length) { MendAt = new int[Trucks.Length]; Array.Fill(MendAt, -1); } Key = new float[WarState.Most]; Home = new float[WarState.Most]; Order = new int[WarState.Most]; Need = new int[WarState.Most * WarState.Goods]; Crew = new int[WarState.Most]; Free = new int[Trucks.Length]; Jobs = new Job[MostJobs]; }
    public int ExtraOf(int slot) => (uint)slot < WarState.Most ? Extra[slot * 3] + Extra[slot * 3 + 1] + Extra[slot * 3 + 2] : 0;
}

// Trucks and workers with nobody's orders. AMMUNITION goes outward: every depot is filled from the nearest store that lies nearer to the ship, and asks for what the depots behind it want too,
// so a chain makes itself and a truck drives only its own stretch. ORE goes the short way: a works takes its inputs from the nearest store that has them, in any direction; what no works nearer
// wants goes home, store by store, as far as the room allows. Works' goods go to the ship. Ammunition first, ore in the room left over; the building put first is served first.
// A truck that dies cuts its line for supply.cutFor seconds. Workers walk by themselves to mines, farms and works that need them.
public sealed partial class BattleSim
{
    private readonly Haulage _haul = new(TruckSlots, WorkerSlots);
    private int FirstWorker => FirstTruck + TruckSlots;
    /// <summary>The kind "truck", plus one; 0: not looked up yet.</summary>
    [Made("from the data")] private int _truckKind1;
    /// <summary>A truck that carries: an ordinary truck with its driver (not the armed one, whose kind is another).</summary>
    private bool Hauler(in Body b) { if (_truckKind1 == 0) _truckKind1 = 1 + Array.FindIndex(_d.Kinds, k => k.Name == "truck"); return b.Role == Role.Driver && b.Kind == _truckKind1 - 1; }

    /// <summary>True: all 80 places for trucks are taken. Why says so for the ship's panel.</summary>
    private static readonly string MostTrucks = $"Most trucks: {TruckSlots} of {TruckSlots}";
    private bool TrucksFull(out string why)
    {
        why = ""; var n = 0; for (var t = 0; t < TruckSlots; t++) { ref var b = ref _b[FirstTruck + t]; if (b.Act != Act.Dead || !b.Gone) n++; } if (n < TruckSlots) return false; why = MostTrucks; return true;
    }

    // ---- Every tick, one thread: what each truck does next.

    private void StepTrucks()
    {
        var w = _w!; var h = _haul; for (var t = 0; t < TruckSlots; t++)
        {
            ref var u = ref h.Trucks[t]; if (u.Stage == 0) continue; var i = FirstTruck + t; ref var b = ref _b[i];
            if (!b.Able) { Cut(u.From, u.To, b.X, b.Z); Drop(t); Tell(NewsKind.Bad, "A truck was lost. Its road is shut for a while.", b.X, b.Z); continue; }
            if (w.Rides[t].Lift != Lift.None) { Drop(t); continue; } // taken for a squad
            var from = Store(u.From, u.FromSlot); var to = Store(u.To, u.ToSlot); if (to is null || u.Stage == 1 && from is null) { Drop(t); continue; }
            if (u.Stage is 2 or 4) { if (_tick < u.Until) continue; if (u.Stage == 4) { u.Stage = 0; _task[i] = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; continue; } u.Stage = 3; Head(t, to); continue; }
            if (_tick - u.AskedAt >= 100) Head(t, u.Stage == 1 ? from! : to);
        }
    }

    /// <summary>A standing store of ours by number, found by its place first.</summary>
    private Structure? Store(int number, int slot) { var w = _w!; var s = (uint)slot < (uint)w.Buildings.Count && w.Buildings[slot].Number == number ? w.Buildings[slot] : Find(number); return s is { Stands: true } ? s : null; }

    /// <summary>The truck's way to a store: asked again at least every 5 seconds, so a map given away to another goal is asked for anew.</summary>
    private void Head(int t, Structure to)
    {
        var i = FirstTruck + t; ref var b = ref _b[i]; float dx = to.X - b.X, dz = to.Z - b.Z; _task[i] = new Task { Duty = Duty.Go, X = to.X, Z = to.Z, Node = -1, Other = to.Number, Way = dx * dx + dz * dz < 80 * 80 ? 0 : 1 + _w!.Ways.Ask(to.X, to.Z, _tick, b.X, b.Z) }; _haul.Trucks[t].AskedAt = _tick;
    }

    /// <summary>The truck gives up its errand: what it promised is free again, a load on it is lost.</summary>
    private void Drop(int t)
    {
        var w = _w!; ref var u = ref _haul.Trucks[t]; var g = (int)u.Good; var from = Store(u.From, u.FromSlot); var to = Store(u.To, u.ToSlot);
        if (u.Stage == 1 && from is not null) from.Going[g] = Math.Max(0, from.Going[g] - u.Many); if (u.Stage <= 3 && to is not null) to.Coming[g] = Math.Max(0, to.Coming[g] - u.Many);
        ref var b = ref _b[FirstTruck + t]; if (u.Stage is 2 or 3 && b.Load != 0) { w.Out[1, g] += b.Many; b.Load = 0; b.Many = 0; } u = default;
    }

    private void Cut(int from, int to, float x, float z)
    {
        var h = _haul; var at = 0; for (var k = 0; k < Haulage.MostCuts; k++) { ref var c = ref h.Cuts[k]; if (c.From == from && c.To == to || c.Until < h.Cuts[at].Until) at = k; if (c.From == from && c.To == to) break; }
        h.Cuts[at] = new LineCut { From = from, To = to, Until = _tick + (int)(_d.Supply.CutFor * ISimView.TicksPerSecond), X = x, Z = z };
        for (var t = 0; t < TruckSlots; t++) if (h.Trucks[t].Stage == 1 && h.Trucks[t].From == from && h.Trucks[t].To == to) Drop(t); // nobody else drives into it
    }
    private int CutUntil(int from, int to) { foreach (ref readonly var c in _haul.Cuts.AsSpan()) if (c.From == from && c.To == to && c.Until > _tick) return c.Until; return 0; }

    /// <summary>A <see cref="FxKind.Goods"/> is carried out: goods change hands, if they are still there. One thread.</summary>
    private void Handled(in Fx f)
    {
        var w = _w!; if ((uint)f.B >= (uint)w.Buildings.Count || (uint)f.A >= (uint)_b.Length) return; var s = w.Buildings[f.B]; ref var b = ref _b[f.A]; var t = f.A - FirstTruck;
        if (!Hauler(b) || (uint)t >= TruckSlots) { if (f.P < 0) Rearmed(ref b, s, f); return; }
        ref var u = ref _haul.Trucks[t]; var g = (int)u.Good; var step = _d.Supply.TruckLoading * ISimView.TicksPerSecond;
        if (u.Stage == 1 && s.Number == u.From)
        {
            var to = Store(u.To, u.ToSlot); var n = s.Stands ? Math.Clamp(Math.Min(u.Many, s.Has[g]), 0, ushort.MaxValue) : 0; s.Going[g] = Math.Max(0, s.Going[g] - u.Many); if (to is not null) to.Coming[g] = Math.Max(0, to.Coming[g] - (u.Many - n));
            if (n == 0 || to is null) { if (to is not null) to.Coming[g] = Math.Max(0, to.Coming[g] - n); u = default; return; } s.Has[g] -= n; b.Load = (byte)g; b.Many = (ushort)n; u.Many = n; u.Stage = 2; u.Until = _tick + (int)MathF.Ceiling(n * step);
        }
        else if (u.Stage == 3 && s.Number == u.To && b.Load != 0)
        {
            s.Has[g] += b.Many; s.Coming[g] = Math.Max(0, s.Coming[g] - u.Many); u.Stage = 4; u.Until = _tick + (int)MathF.Ceiling(b.Many * step); b.Load = 0; b.Many = 0;
        }
    }

    /// <summary>One worker or truck for one tick (many threads: writes only itself and its deeds).</summary>
    private void Hand(int i, ref Body b, Squad q, FxList fx)
    {
        if (b.Role == Role.Driver && Drives(i, ref b)) return; ref var t = ref _task[i];
        if (b.Role == Role.Driver && Hauler(b) && (uint)(i - FirstTruck) < TruckSlots)
        {
            ref readonly var u = ref _haul.Trucks[i - FirstTruck]; if (u.Stage is 1 or 3)
            {
                var slot = u.Stage == 1 ? u.FromSlot : u.ToSlot; var w = _w!; if ((uint)slot >= (uint)w.Buildings.Count) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; } var s = w.Buildings[slot]; var d = KindOf(s);
                if (!GoTo(i, ref b, s.X, s.Z, -1, Wheels(b), MathF.Max(d.HalfWide, d.HalfDeep) + 5)) { Do(ref b, Act.Run); return; } Do(ref b, Act.Work); ref var f = ref fx.Add(FxKind.Goods, i, slot); f.W = (ushort)u.Good; f.P = u.Stage == 1 ? -u.Many : u.Many; return;
            }
            if (u.Stage == 0 && _haul.MendAt[i - FirstTruck] >= 0) { if (GoTo(i, ref b, t.X, t.Z, -1, Wheels(b), 3)) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); } else Do(ref b, Act.Run); return; } // Build 5: to the repair depot, and parked there (StepRepairDepots)
            Move(i, ref b, 0, 0, false); Do(ref b, u.Stage is 2 or 4 ? Act.Work : Act.Idle); return;
        }
        if (b.Role == Role.Hand && t.Duty == Duty.Build && Building(i, ref b, q, ref t, fx)) return; // Build 4 (workers-dig): a worker on a trench or bank line digs it (BattleSim.War.Build.cs)
        if (b.Role == Role.Hand && t.Duty == Duty.Go) { if (GoTo(i, ref b, t.X, t.Z, -1, _d.Kinds[b.Kind].Run * b.Pace, 1.2f)) Do(ref b, Act.Work); else Do(ref b, Act.Run); return; }
        if (b.Role == Role.Hand && t.Duty == Duty.Leave) { if (GoTo(i, ref b, t.X, t.Z, -1, _d.Kinds[b.Kind].Walk * b.Pace, HomeNear() - 1)) Do(ref b, Act.Idle); else Do(ref b, Act.Walk); return; } // Build 4: back to the ship; Workers() takes him off there
        Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle);
    }

    private bool IdleHand(int i) => _b[i].Load == 0 && _b[i].Act == Act.Idle && !(_b[i].Role == Role.Driver && (uint)(i - FirstTruck) < TruckSlots && _w!.Rides[i - FirstTruck].Armed); // a gun truck is never a free truck

    // ---- Workers: once a second, one thread. Mines, farms and works that need people get the nearest free ones; those who arrived are their crew.

    private static bool Crewed(Purpose p) => p is Purpose.Mine or Purpose.Farm or Purpose.Works or Purpose.HandFurnace;

    private void Workers()
    {
        var w = _w!; var h = _haul; var n = w.Buildings.Count; Array.Clear(h.Crew, 0, n); for (var k = 0; k < n; k++) { var s = w.Buildings[k]; if (s.Side == Side.Humans && Crewed(KindOf(s).Does)) s.Crew = 0; }
        GoingHome();
        for (var u = 0; u < h.WorksAt.Length; u++)
        {
            if (h.WorksAt[u] < 0) continue; var i = FirstWorker + u; var s = Store(h.WorksAt[u], h.WorksSlot[u]); if (!_b[i].Able || s is null || h.Crew[s.Slot] >= KindOf(s).Crew) { Unwork(u); continue; }
            h.WorksSlot[u] = s.Slot; h.Crew[s.Slot]++; ref var b = ref _b[i]; ref var t = ref _task[i]; float dx = t.X - b.X, dz = t.Z - b.Z; if (dx * dx + dz * dz < 4 * 4) s.Crew++; else if ((_tick / 20 + u) % 5 == 0) Toward(i, t.X, t.Z); // the way, asked again every 5 s
        }
        for (var pass = 0; pass < 2; pass++) for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; var d = KindOf(s); if (s.Side != Side.Humans || !s.Stands || !Crewed(d.Does) || s.First != (pass == 0)) continue;
            while (h.Crew[k] < d.Crew)
            {
                var best = -1; var bd = float.MaxValue; for (var u = 0; u < h.WorksAt.Length; u++) { if (h.WorksAt[u] >= 0) continue; ref var b = ref _b[FirstWorker + u]; if (!b.Able || b.Role != Role.Hand) continue; float dx = b.X - s.X, dz = b.Z - s.Z, dd = dx * dx + dz * dz; if (dd < bd) { bd = dd; best = u; } }
                if (best < 0) return; var at = h.Crew[k]++; h.WorksAt[best] = s.Number; h.WorksSlot[best] = k; var a = at * MathF.Tau / MathF.Max(1, d.Crew) + s.Yaw; var r = MathF.Max(d.HalfWide, d.HalfDeep) + 2.5f; Toward(FirstWorker + best, s.X + r * MathF.Sin(a), s.Z + r * MathF.Cos(a));
            }
        }
    }

    // ---- Build 4: workers who are not needed go back to the ship. Once a second, one thread (from Workers()).
    // A worker with no work (replaced, his building gone, or never given any) who has stood idle works.idleLeave seconds walks back to the ship and is gone there: no corpse, no food back,
    // and his place is free for a new one. ADDITION to the owner's words: nobody leaves, and the clock stands, while an outline of a building that wants workers waits to be built,
    // so workers bought ahead of building stay. News: "N workers went back to the ship" once the last of a group is gone.

    /// <summary>How near the ship a worker going home is there: past its corners, so one coming in at a slant is never stopped by the hull short of it (review fix).</summary>
    private float HomeNear() { var d = KindOf(_w!.Ship); return MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep) + 4; }

    /// <summary>An outline of ours that will want workers when it stands, or a line given to workers that is short of hands (join of wave 2): then nobody goes home.</summary>
    private bool CrewWaits()
    {
        foreach (var s in _w!.Buildings) if (s.Side == Side.Humans && !s.Ruin && s.Built < 1 && Crewed(KindOf(s).Does) && KindOf(s).Crew > 0) return true;
        var most = Math.Max(1, _d.Builders.HandsPerLine);
        foreach (var n in _handLines) { var s = Find(n); if (s is not null && !s.Ruin && s.Built < 1 && s.Side == Side.Humans && HandsOn(n) < most) return true; }
        return false;
    }

    private void GoingHome()
    {
        var w = _w!; var h = _haul; var ship = w.Ship; if (ship.Ruin || h.Idle.Length != h.WorksAt.Length) return; var waits = CrewWaits(); var wait = MathF.Max(0, _d.Works.IdleLeave); var near = HomeNear(); var leaving = false;
        for (var u = 0; u < h.WorksAt.Length; u++)
        {
            var i = FirstWorker + u; ref var b = ref _b[i]; ref var t = ref _task[i]; if (!b.Able || b.Role != Role.Hand || h.WorksAt[u] >= 0) { h.Idle[u] = 0; continue; }
            if (t.Duty == Duty.Leave)
            {
                if (waits) { h.Idle[u] = 0; t = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; continue; } // an outline came: he stays where he is
                float dx = ship.X - b.X, dz = ship.Z - b.Z; if (dx * dx + dz * dz > near * near) { leaving = true; continue; }
                b.Act = Act.Dead; b.Hp = 0; TakeOff(i); h.Idle[u] = 0; t = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; h.WentHome++; WentIntoShip(); continue; /* Build 5: he waits in the ship for a crew (Crews.cs) */ // gone into the ship: the slot is free for a new worker
            }
            if (t.Duty is not (Duty.Hold or Duty.Rest) || b.Act != Act.Idle || b.Load != 0) { h.Idle[u] = 0; continue; } // busy at something else (walking, digging)
            if (waits) continue; h.Idle[u] += 1; if (h.Idle[u] < wait) continue;
            float ax = ship.X - b.X, az = ship.Z - b.Z; t = new Task { Duty = Duty.Leave, X = ship.X, Z = ship.Z, Node = -1, Other = ship.Number, Way = ax * ax + az * az < 80 * 80 ? 0 : 1 + w.Ways.Ask(ship.X, ship.Z, _tick, b.X, b.Z) }; leaving = true;
        }
        if (h.WentHome > 0 && !leaving) { Tell(NewsKind.Told, h.WentHome == 1 ? "1 worker went back to the ship" : $"{h.WentHome} workers went back to the ship", ship.X, ship.Z); h.WentHome = 0; }
    }

    private void Toward(int i, float x, float z) { ref var b = ref _b[i]; float dx = x - b.X, dz = z - b.Z; _task[i] = new Task { Duty = Duty.Go, X = x, Z = z, Node = -1, Other = -1, Way = dx * dx + dz * dz < 80 * 80 ? 0 : 1 + _w!.Ways.Ask(x, z, _tick, b.X, b.Z) }; }
    private void Unwork(int u) { _haul.WorksAt[u] = -1; ref var t = ref _task[FirstWorker + u]; ref var b = ref _b[FirstWorker + u]; t = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; }

    // ---- Planning: once a second, one thread. What is wanted where, from where, and which free truck goes.

    private static float Apart(Structure a, Structure b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }
    private bool Ours(Structure s, Purpose p) => s.Side == Side.Humans && s.Stands && KindOf(s).Does == p;

    private void PlanHauls()
    {
        var w = _w!; var h = _haul; var su = _d.Supply; var n = w.Buildings.Count; var ship = w.Ship; h.JobsN = 0; h.LinesN = 0; if (ship.Ruin) return;
        for (var k = 0; k < n; k++) { h.Home[k] = Apart(w.Buildings[k], ship); h.Extra[k * 3] = h.Extra[k * 3 + 1] = h.Extra[k * 3 + 2] = 0; }
        Array.Clear(h.Need, 0, n * WarState.Goods);

        // Ammunition, outward: depots from the farthest in, each from the nearest store nearer to the ship, asking also for what the depots behind it want.
        var m = 0; for (var k = 0; k < n; k++) if (Ours(w.Buildings[k], Purpose.Depot)) { h.Key[m] = -h.Home[k]; h.Order[m++] = k; } Array.Sort(h.Key, h.Order, 0, m);
        for (var j = 0; j < m; j++)
        {
            var d = w.Buildings[h.Order[j]]; Structure up = ship; var bd = Apart(d, ship); for (var k = 0; k < n; k++) { var s = w.Buildings[k]; if (s == d || !Ours(s, Purpose.Depot) || h.Home[k] >= h.Home[d.Slot]) continue; var a = Apart(s, d); if (a < bd) { bd = a; up = s; } }
            for (var gi = 0; gi < AmmoGoods.Length; gi++) // rounds and shells have half of the depot each; after Rocketry, a third each with rockets (Build 5)
            {
                var g = AmmoGoods[gi]; var need = Math.Min(MostOf(d, g) - d.Has[(int)g] - d.Coming[(int)g], WantOf(d, g) + h.Extra[d.Slot * 3 + gi] - (d.Has[(int)g] - d.Going[(int)g]) - d.Coming[(int)g]); Line(up, d); if (need <= 0) continue; if (up != ship) h.Extra[up.Slot * 3 + gi] += need; if (need < su.Least && d.Has[(int)g] > 0) continue; Job(up, d, g, need, d.First);
            }
        }

        // Build 5: rockets for the repair depots (the Sower rearms there or at a supply depot), from the nearest supply depot or the ship that has some to spare.
        for (var k = 0; k < n; k++)
        {
            var r = w.Buildings[k]; if (!Ours(r, Purpose.RepairDepot)) continue; var need = WantOf(r, Good.Rockets) - (r.Has[(int)Good.Rockets] - r.Going[(int)Good.Rockets]) - r.Coming[(int)Good.Rockets]; if (need <= 0 || need < Math.Min(su.Least, WantOf(r, Good.Rockets)) && r.Has[(int)Good.Rockets] > 0) continue;
            Structure? from = null; var bd = float.MaxValue; for (var o = 0; o < n; o++) { var x = w.Buildings[o]; if (x.Side != Side.Humans || !x.Stands || KindOf(x).Does is not (Purpose.Depot or Purpose.Headquarters) || Spare(x, Good.Rockets) <= 0 || CutUntil(x.Number, r.Number) > 0) continue; var a = Apart(x, r); if (a < bd) { bd = a; from = x; } }
            if (from is null) { ref var l = ref Line(ship, r); l.Why = Haulage.Empty; continue; } Line(from, r); Job(from, r, Good.Rockets, need, r.First);
        }

        // Works: their inputs from the nearest store that has them, in any direction; what they made, to the ship.
        for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; if (s.Side != Side.Humans || !s.Stands || !Maker(s)) continue; var many = OutEach(s); // works, and the hand furnace (Build 4)
            for (var g = 1; g < WarState.Goods; g++)
            {
                if (InEach(s, (Good)g) <= 0) { var made = s.Has[g] - s.Going[g]; if (made > 0 && (made >= su.Least || g is (int)Good.Howitzer or (int)Good.Mortar || s.Has[g] + many > KindOf(s).Holds)) /* build: a gun goes as soon as it is made (one howitzer never made a load of 25) */ { Line(s, ship); Job(s, ship, (Good)g, made, ship.First); } continue; }
                var need = WantOf(s, (Good)g) - (s.Has[g] - s.Going[g]) - s.Coming[g]; h.Need[k * WarState.Goods + g] = Math.Max(0, need); if (need < su.Least) continue;
                Structure? from = null; var bd = float.MaxValue; for (var o = 0; o < n; o++) { var x = w.Buildings[o]; if (x == s || x.Side != Side.Humans || !x.Stands || !Source(KindOf(x).Does) /* Build 4 yards: Supply.cs */ || Spare(x, (Good)g) <= 0 || CutUntil(x.Number, s.Number) > 0) continue; var a = Apart(x, s) + (Spare(x, (Good)g) < Math.Min(need, su.Least) ? 1e6f : 0); if (a < bd) { bd = a; from = x; } } /* a store with too little only when none has more */
                if (from is null) { ref var l = ref Line(ship, s); l.Why = Haulage.Empty; continue; } Line(from, s); Job(from, s, (Good)g, need, s.First);
            }
        }

        // Ore and food, homeward: from mines, farms and depots to the nearest store nearer to the ship with room, unless a works that wants it is nearer.
        for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; var p = s.Side == Side.Humans && s.Stands ? KindOf(s).Does : Purpose.Bank; if (!Homeward(p)) continue; /* Build 4 yards: Supply.cs */ var over = p == Purpose.Depot ? -OreRoom(s) : 0;
            foreach (var good in Bulk) // an explicit list: iron ore lies at the end of the goods (Build 4)
            {
                var g = (int)good;
                var free = s.Has[g] - s.Going[g]; if (free <= 0 || free < Math.Max(su.Least, Math.Min(su.TruckCarries, KindOf(s).Holds) / 2) && over <= 0 && s.Has[g] < KindOf(s).Holds) continue; /* a mine waits for half a load */ Structure? to = null; var bd = float.MaxValue; var room = 0;
                for (var o = 0; o < n; o++)
                {
                    var x = w.Buildings[o]; if (x == s || x.Side != Side.Humans || !x.Stands || h.Home[o] >= h.Home[k] || CutUntil(s.Number, x.Number) > 0) continue; var xp = KindOf(x).Does; var left = xp == Purpose.Headquarters ? KindOf(x).Holds - x.Has[g] - x.Coming[g] : xp == Purpose.Depot ? OreRoom(x) : 0;
                    if (left < Math.Min(su.Least, free)) continue; var a = Apart(x, s); if (a < bd) { bd = a; to = x; room = left; }
                }
                if (to is null) continue; var wanted = false; for (var o = 0; o < n && !wanted; o++) wanted = h.Need[o * WarState.Goods + g] > 0 && Apart(w.Buildings[o], s) <= bd; if (wanted) continue;
                Line(s, to); Job(s, to, (Good)g, Math.Min(free, room), to.First, over > 0);
            }
        }
        Assign();
    }

    /// <summary>Something to carry. First: for the building put first. Soon: ore that lies where ammunition should, which goes right after ammunition.</summary>
    /// <summary>What may be taken out of a store. The headquarters keeps supply.shipKeeps of each ore and food for building and making people; works get only what lies above that.
    /// A hand furnace gives only the iron it made (Build 4), and the ship keeps no iron ore: nothing is built of it.</summary>
    private int Spare(Structure x, Good g) { var p = KindOf(x).Does; if (GivesIronOnly(p) && g != Good.Iron) return 0; return x.Has[(int)g] - x.Going[(int)g] - (p == Purpose.Headquarters && !Ammo(g) && g != Good.IronOre ? _d.Supply.ShipKeeps : 0); }

    private void Job(Structure from, Structure to, Good g, int need, bool first, bool soon = false)
    {
        var h = _haul; if (need <= 0 || h.JobsN >= Haulage.MostJobs) return; h.Jobs[h.JobsN++] = new Haulage.Job { From = from.Slot, To = to.Slot, Need = need, Good = g, First = (byte)(first ? 0 : Ammo(g) || soon ? 1 : 2) };
    }

    /// <summary>The line from one store to another, made if it isn't there yet.</summary>
    private ref SupplyLine Line(Structure from, Structure to)
    {
        var h = _haul; for (var k = 0; k < h.LinesN; k++) if (h.Lines[k].From == from.Number && h.Lines[k].To == to.Number) return ref h.Lines[k]; if (h.LinesN == Haulage.MostLines) return ref h.Lines[Haulage.MostLines - 1];
        ref var l = ref h.Lines[h.LinesN++]; l = new SupplyLine { From = from.Number, To = to.Number, State = LineState.Quiet }; foreach (ref readonly var c in h.Cuts.AsSpan()) if (c.From == from.Number && c.To == to.Number && c.Until > _tick) { l.State = LineState.Cut; l.X = c.X; l.Z = c.Z; } return ref l;
    }

    /// <summary>Free trucks go to the jobs: the building put first, then ammunition, then the rest; the nearest truck to where it loads.</summary>
    private void Assign()
    {
        var w = _w!; var h = _haul; var su = _d.Supply; h.FreeN = 0; for (var t = 0; t < TruckSlots; t++) { ref var b = ref _b[FirstTruck + t]; if (h.Trucks[t].Stage == 0 && h.MendAt[t] < 0 /* Build 5: going to be mended */ && b.Able && Hauler(b) && b.Load == 0 && !b.Broken && w.Rides[t].Lift == Lift.None) h.Free[h.FreeN++] = t; }
        var carries = Math.Max(1, (int)(su.TruckCarries * Raised("supply.truckCarries"))); // build: research "bigger trucks"
        for (var first = 0; first < 3; first++) for (var j = 0; j < h.JobsN; j++)
        {
            ref var job = ref h.Jobs[j]; if (job.First != first) continue; var from = w.Buildings[job.From]; var to = w.Buildings[job.To]; var g = (int)job.Good; ref var line = ref Line(from, to); if (line.State == LineState.Cut) continue;
            var left = Math.Min(job.Need, Spare(from, job.Good) - (KindOf(from).Does == Purpose.Depot && Ammo(job.Good) ? Math.Max(0, WantOf(from, job.Good) - h.Extra[from.Slot * 3 + AmmoIx(job.Good)]) : 0)); // a depot passes on what those behind it ask for, so a long chain carries at every stretch at once (loop-whole: it carried 100 at a time down the whole chain)
            if (left <= 0) { if (line.Why == 0) line.Why = Haulage.Empty; continue; } // Build 5: this was inside the comment above
            while (left > 0 && (left >= Math.Min(su.Least, job.Need) || from.Has[g] >= KindOf(from).Holds))
            {
                var best = -1; var bd = float.MaxValue; for (var k = 0; k < h.FreeN; k++) { ref var b = ref _b[FirstTruck + h.Free[k]]; float dx = b.X - from.X, dz = b.Z - from.Z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = k; } }
                if (best < 0) { line.Why = Haulage.NoTruck; break; } var t = h.Free[best]; h.Free[best] = h.Free[--h.FreeN]; var many = Math.Min(left, carries); left -= many;
                h.Trucks[t] = new Haul { Stage = 1, Good = job.Good, From = from.Number, To = to.Number, FromSlot = from.Slot, ToSlot = to.Slot, Many = many }; from.Going[g] += many; to.Coming[g] += many; line.Why = 0; Head(t, from);
            }
        }
        // What every line is doing now.
        for (var t = 0; t < TruckSlots; t++) { ref var u = ref h.Trucks[t]; if (u.Stage == 0) continue; var a = Store(u.From, u.FromSlot); var b = Store(u.To, u.ToSlot); if (a is null || b is null) continue; ref var l = ref Line(a, b); l.Trucks++; if (l.State != LineState.Cut) l.State = LineState.Moving; }
        for (var k = 0; k < h.LinesN; k++) { ref var l = ref h.Lines[k]; if (l.State == LineState.Quiet && l.Why != 0) l.State = LineState.Waiting; }
    }

    // ---- Shown

    public int CopyLines(Span<LineNow> into)
    {
        if (_w is null) return 0; var h = _haul; var n = Math.Min(h.LinesN, into.Length); for (var k = 0; k < n; k++)
        {
            ref readonly var l = ref h.Lines[k]; var why = l.State switch { LineState.Cut => "A truck was lost here", LineState.Moving => "", _ => l.Why == Haulage.NoTruck ? "Every truck is busy" : l.Why == Haulage.Empty ? "Nothing there to bring" : "" };
            into[k] = new LineNow(l.From, l.To, l.State, l.Trucks, l.X, l.Z, why);
        }
        return n;
    }

    /// <summary>The way trucks drive a line: down the map of a loaded truck on it, else straight.</summary>
    public int CopyLineWay(in LineNow line, Span<Vector2> into)
    {
        if (_w is not { } w || into.Length < 2 || Find(line.From) is not { } a || Find(line.To) is not { } b) return 0;
        for (var t = 0; t < TruckSlots; t++) { ref readonly var u = ref _haul.Trucks[t]; if (u.Stage != 3 || u.From != line.From || u.To != line.To) continue; var way = _task[FirstTruck + t].Way - 1; if (way < 0 || !w.Ways.Holds(way)) continue; var n = w.Ways.Copy(way, a.X, a.Z, into[..^1]); if (n >= 2) { into[n - 1] = new(b.X, b.Z); return n; } }
        into[0] = new(a.X, a.Z); into[1] = new(b.X, b.Z); return 2;
    }
}
