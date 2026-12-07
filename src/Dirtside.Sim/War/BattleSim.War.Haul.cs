using System.Numerics;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

/// <summary>What one truck is carrying for nobody's orders. Stage: 0 free, 1 on the way to the store it loads at, 2 loading, 3 on the way with the load, 4 unloading.</summary>
internal struct Haul { public byte Stage; public Good Good; public int From, To, FromSlot, ToSlot, Many, Until, AskedAt; }

/// <summary>A line of supply as last planned: from one store to another. Why: <see cref="Haulage.NoTruck"/>, <see cref="Haulage.Empty"/> or 0. Men: carried on foot (v0.1.1), Trucks then counts the men on it.</summary>
internal struct SupplyLine { public int From, To, Trucks; public LineState State; public byte Why; public float X, Z; public bool Men; }

/// <summary>v0.1.1 (A2): a worker carrying ammunition by hand. Stage: 0 free, 1 on the way to the store he takes from, 2 on the way with the load. Many: what he was promised, then what he carries.</summary>
internal struct Carry { public byte Stage; public Good Good; public int From, To, FromSlot, ToSlot, Many, AskedAt; }

/// <summary>v0.1.1 (A2), by squad: its runner filling its ammo crate from a supply depot or the ship, or (a gun crew) one of the crew fetching shells for the stack by the gun.
/// Stage: 0 none, 1 on the way to the store, 2 on the way back with the load. Man: his body. Rounds, Shells, Rockets: what was promised, then what he carries.</summary>
internal struct Run { public byte Stage; public int Man, From, To, FromSlot, ToSlot, Rounds, Shells, Rockets, Way; }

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
    /// <summary>v0.1.1 (A2), by worker: what he carries by hand. By squad: its runner's trip to fill its ammo crate, or a gun crew's trip for shells.</summary>
    public Carry[] Hands = []; public Run[] Runs = [];
    /// <summary>v0.1.1 (A2): where a man carrying ammunition was lost lately (that walk is drawn red for supply.cutFor; sending goes on).</summary>
    public readonly LineCut[] Lost = new LineCut[MostCuts];
    /// <summary>v0.1.1 (A2): ammunition made by a works waits to be carried to a supply depot with room (then nobody goes home). Worked out once a second.</summary>
    [Made("worked out once a second")] public bool AmmoWaits;
    /// <summary>Build 5 (the repair depot), by truck: the number of the repair depot a damaged cargo truck drives to or waits at to be mended (it carries nothing meanwhile); -1 none.</summary>
    public int[] MendAt = [];
    public struct Job { public int From, To, Need; public Good Good; public byte First; }
    [Made("scratch of one planning")] public float[] Key = [], Home = []; [Made("scratch of one planning")] public int[] Order = [], Need = [], Crew = [], Free = []; [Made("scratch of one planning")] public Job[] Jobs = []; [Made("scratch")] public int JobsN, FreeN, HandsN; [Made("scratch of one planning")] public int[] FreeHands = [];

    public Haulage() { }
    public Haulage(int trucks, int workers) { Trucks = new Haul[trucks]; WorksAt = new int[workers]; WorksSlot = new int[workers]; Idle = new float[workers]; Array.Fill(WorksAt, -1); ((ILoaded)this).Loaded(); }
    void ILoaded.Loaded() { if (Idle.Length != WorksAt.Length) Idle = new float[WorksAt.Length]; /* a save from before Build 4 */ if (MendAt.Length != Trucks.Length) { MendAt = new int[Trucks.Length]; Array.Fill(MendAt, -1); } Key = new float[WarState.Most]; Home = new float[WarState.Most]; Order = new int[WarState.Most]; Need = new int[WarState.Most * WarState.Goods]; Crew = new int[WarState.Most]; Free = new int[Trucks.Length]; Jobs = new Job[MostJobs]; if (Hands.Length != WorksAt.Length) Hands = new Carry[WorksAt.Length]; FreeHands = new int[WorksAt.Length]; }
}

// Trucks and workers with nobody's orders. v0.1.1 (A2, the owner): trucks carry NO ammunition. Ore goes the short way: a works takes its inputs from the nearest store that has them,
// in any direction; what no works nearer wants goes home, store by store, as far as the room allows. Works' goods that aren't ammunition go to the ship; the building put first is served
// first. A truck that dies cuts its line for supply.cutFor seconds. Workers walk by themselves to mines, farms and works that need them.
// Ammunition goes on foot: belts and inserters carry it from a works to a supply depot; where none take it, idle workers carry it by hand to the emptiest supply depot (the ship counts as one);
// a squad's runner fills the ammo crate near his squad from a supply depot or the ship; a man of a gun's crew stacks shells by his gun (PlanCarries, below).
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
            if (!b.Able) { Cut(u.From, u.To, b.X, b.Z); Drop(t); Tell(NewsKind.Bad, "A truck was lost", b.X, b.Z); continue; }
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
        var w = _w!; if ((uint)f.B >= (uint)w.Buildings.Count || (uint)f.A >= (uint)_b.Length) return; if (f.V == CarryMark) { Carried(f); return; } /* v0.1.1 (A2): a man on foot, before rearming */ var s = w.Buildings[f.B]; ref var b = ref _b[f.A]; var t = f.A - FirstTruck;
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
            if (u.Stage == 0 && (_haul.MendAt[i - FirstTruck] >= 0 || TruckHeld(i - FirstTruck) /* v0.1.1: the player's word (BattleSim.War.TruckOrders.cs) */)) { if (GoTo(i, ref b, t.X, t.Z, -1, Wheels(b), 3)) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); } else Do(ref b, Act.Run); return; } // Build 5: to the repair depot, and parked there (StepRepairDepots)
            Move(i, ref b, 0, 0, false); Do(ref b, u.Stage is 2 or 4 ? Act.Work : Act.Idle); return;
        }
        if (b.Role == Role.Hand && t.Duty == Duty.Carry && CarriesBy(i, ref b, fx)) return; // v0.1.1 (A2): ammunition by hand
        if (b.Role == Role.Hand && t.Duty == Duty.Build && Building(i, ref b, q, ref t, fx)) return; // Build 4 (workers-dig): a worker on a trench or bank line digs it (BattleSim.War.Build.cs)
        if (b.Role == Role.Hand && t.Duty == Duty.Go) { if (GoTo(i, ref b, t.X, t.Z, -1, _d.Kinds[b.Kind].Run * b.Pace, 1.2f)) Do(ref b, Act.Work); else Do(ref b, Act.Run); return; }
        if (b.Role == Role.Hand && t.Duty == Duty.Leave) { if (GoTo(i, ref b, t.X, t.Z, -1, _d.Kinds[b.Kind].Walk * b.Pace, HomeNear() - 1)) Do(ref b, Act.Idle); else Do(ref b, Act.Walk); return; } // Build 4: back to the ship; Workers() takes him off there
        Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle);
    }

    private bool IdleHand(int i) => _b[i].Load == 0 && _b[i].Act == Act.Idle && !HandCarries(i - FirstWorker) && !(_b[i].Role == Role.Driver && (uint)(i - FirstTruck) < TruckSlots && _w!.Rides[i - FirstTruck].Armed); // a gun truck is never a free truck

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
                var best = -1; var bd = float.MaxValue; for (var u = 0; u < h.WorksAt.Length; u++) { if (h.WorksAt[u] >= 0 || HandCarries(u)) continue; /* v0.1.1 (A2): never taken mid-trip */ ref var b = ref _b[FirstWorker + u]; if (!b.Able || b.Role != Role.Hand) continue; float dx = b.X - s.X, dz = b.Z - s.Z, dd = dx * dx + dz * dz; if (dd < bd) { bd = dd; best = u; } }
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
        if (_haul.AmmoWaits) return true; // v0.1.1 (A2): ammunition waits to be carried to a supply depot with room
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
            var i = FirstWorker + u; ref var b = ref _b[i]; ref var t = ref _task[i]; if (!b.Able || b.Role != Role.Hand || h.WorksAt[u] >= 0 || HandCarries(u)) { h.Idle[u] = 0; continue; } // v0.1.1 (A2): a carrier never goes home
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
        for (var k = 0; k < n; k++) h.Home[k] = Apart(w.Buildings[k], ship);
        Array.Clear(h.Need, 0, n * WarState.Goods);
        // v0.1.1 (A2): no ammunition by truck. Supply depots are filled on foot and by belts (PlanCarries), rockets for the repair depots too.

        // Works: their inputs from the nearest store that has them, in any direction, before anything goes home (v0.1.1b, tutorial-run notes 27 and 29: the hand furnace's iron went
        // to the ship and the ammunition works beside it waited for iron for ever). Then what they made, less what another works was promised of it, to the ship.
        for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; if (s.Side != Side.Humans || !s.Stands || !Maker(s)) continue; // works, and the hand furnace (Build 4)
            for (var g = 1; g < WarState.Goods; g++)
            {
                if (InEach(s, (Good)g) <= 0) continue;
                var need = WantOf(s, (Good)g) - (s.Has[g] - s.Going[g]) - s.Coming[g]; h.Need[k * WarState.Goods + g] = Math.Max(0, need); if (need < su.Least) continue;
                Structure? from = null; var bd = float.MaxValue; for (var o = 0; o < n; o++) { var x = w.Buildings[o]; if (x == s || x.Side != Side.Humans || !x.Stands || !Source(KindOf(x).Does) /* Build 4 yards: Supply.cs */ || Spare(x, (Good)g) <= 0 || CutUntil(x.Number, s.Number) > 0) continue; var a = Apart(x, s) + (Spare(x, (Good)g) < Math.Min(need, su.Least) ? 1e6f : 0); if (a < bd) { bd = a; from = x; } } /* a store with too little only when none has more */
                if (from is null) { ref var l = ref Line(ship, s); l.Why = Haulage.Empty; continue; } Line(from, s); Job(from, s, (Good)g, need, s.First, true); // v0.1.1b: a works is fed before anything goes home
            }
        }
        for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; if (s.Side != Side.Humans || !s.Stands || !Maker(s)) continue; var many = OutEach(s);
            for (var g = 1; g < WarState.Goods; g++)
            {
                if (InEach(s, (Good)g) > 0 || Ammo((Good)g)) continue; /* v0.1.1 (A2): ammunition goes on foot or by belt (PlanCarries) */ var made = s.Has[g] - s.Going[g] - Promised(s, (Good)g);
                if (made > 0 && (made >= su.Least || g is (int)Good.Howitzer or (int)Good.Mortar || s.Has[g] + many > KindOf(s).Holds)) /* build: a gun goes as soon as it is made (one howitzer never made a load of 25) */ { Line(s, ship); Job(s, ship, (Good)g, made, ship.First); }
            }
        }

        // Ore and food, homeward: from mines, farms and depots to the ship, unless a works that wants it is nearer. v0.1.1b (tutorial-run notes 29 and 34): never into a supply depot,
        // which keeps ammunition and what belts bring it; before, trucks filled the starter kit's supply depot with coal.
        for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; var p = s.Side == Side.Humans && s.Stands ? KindOf(s).Does : Purpose.Bank; if (!Homeward(p)) continue; /* Build 4 yards: Supply.cs */ var over = p == Purpose.Depot ? -OreRoom(s) : 0;
            foreach (var good in Bulk) // an explicit list: iron ore lies at the end of the goods (Build 4)
            {
                var g = (int)good;
                var free = s.Has[g] - s.Going[g]; if (free <= 0 || free < Math.Max(su.Least, Math.Min(su.TruckCarries, KindOf(s).Holds) / 2) && over <= 0 && s.Has[g] < KindOf(s).Holds) continue; /* a mine waits for half a load */ Structure? to = null; var bd = float.MaxValue; var room = 0;
                for (var o = 0; o < n; o++)
                {
                    var x = w.Buildings[o]; if (x == s || x.Side != Side.Humans || !x.Stands || h.Home[o] >= h.Home[k] || CutUntil(s.Number, x.Number) > 0) continue; var left = KindOf(x).Does == Purpose.Headquarters ? KindOf(x).Holds - x.Has[g] - x.Coming[g] : 0;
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
    /// A furnace gives only what it made (Build 4: iron; v0.1.1: the advanced furnace its steel), and the ship keeps no iron ore or steel back: no building is made of them (v0.1.1: steel goes on to a gun works for a tank).</summary>
    private int Spare(Structure x, Good g) { var p = KindOf(x).Does; if (GivesOnlyMade(p) && g != MadeBy(x)) return 0; return x.Has[(int)g] - x.Going[(int)g] - (p == Purpose.Headquarters && !Ammo(g) && g is not (Good.IronOre or Good.Steel) ? _d.Supply.ShipKeeps : 0); }

    /// <summary>v0.1.1b: how much of a good planned jobs this second want to take out of a store for works (so it doesn't go home instead).</summary>
    private int Promised(Structure from, Good g) { var h = _haul; var n = 0; for (var j = 0; j < h.JobsN; j++) if (h.Jobs[j].From == from.Slot && h.Jobs[j].Good == g) n += h.Jobs[j].Need; return n; }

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
        var w = _w!; var h = _haul; var su = _d.Supply; h.FreeN = 0; for (var t = 0; t < TruckSlots; t++) { ref var b = ref _b[FirstTruck + t]; if (h.Trucks[t].Stage == 0 && h.MendAt[t] < 0 /* Build 5: going to be mended */ && b.Able && Hauler(b) && b.Load == 0 && !b.Broken && w.Rides[t].Lift == Lift.None && !Steered(FirstTruck + t) /* v0.1.1 (direct): not while driven by hand */ && !TruckHeld(t) /* v0.1.1: nor while it waits on the player's word */) h.Free[h.FreeN++] = t; }
        var carries = Math.Max(1, (int)(su.TruckCarries * Raised("supply.truckCarries"))); // build: research "bigger trucks"
        for (var first = 0; first < 3; first++) for (var j = 0; j < h.JobsN; j++)
        {
            ref var job = ref h.Jobs[j]; if (job.First != first) continue; var from = w.Buildings[job.From]; var to = w.Buildings[job.To]; var g = (int)job.Good; ref var line = ref Line(from, to); if (line.State == LineState.Cut) continue;
            var left = Math.Min(job.Need, Spare(from, job.Good));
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

    // ---- v0.1.1 (A2, the owner): ammunition on foot. Trucks carry none of it. Once a second, one thread (PlanCarries, after the trucks): idle workers carry what a works made to the
    // emptiest supply depot where no belt takes it, and rockets to the repair depots; a squad's runner fills the ammo crate near his squad from a supply depot or the ship; a man of a gun's
    // crew stacks shells by his gun. The men walk by themselves (CarriesBy, RunWalk: many threads, deeds only); the goods change hands by FxKind.Goods deeds marked CarryMark (Carried, one
    // thread, before rearming). Promises: Going where it is taken, Coming where it goes; freed when the man dies or is taken off, a store falls, or where it goes is marked for Deconstruct.
    // A dead man's load is lost (counted spent, w.Out) and his walk is drawn red for supply.cutFor; sending goes on. Nothing is allocated: fixed arrays sized when the war is made.

    private const ushort CarryMark = 0xCA22, TakeIt = 1, PutIt = 2;

    /// <summary>A worker carrying ammunition by hand now: never taken for anything else mid-trip.</summary>
    private bool HandCarries(int u) => (uint)u < (uint)_haul.Hands.Length && _haul.Hands[u].Stage != 0;

    /// <summary>How many of a good one worker carries by hand (supply.handRounds, handShells, handRockets) and a runner (supply.runner*). 0: none.</summary>
    private int HandOf(Good g) { var su = _d.Supply; return Math.Max(0, g == Good.Rounds ? su.HandRounds : g == Good.Shells ? su.HandShells : g == Good.Rockets ? su.HandRockets : 0); }
    private int RunnerOf(Good g) { var su = _d.Supply; return Math.Max(0, g == Good.Rounds ? su.RunnerRounds : g == Good.Shells ? su.RunnerShells : g == Good.Rockets ? su.RunnerRockets : 0); }
    private float CarryPace => Math.Clamp(_d.Supply.CarryPace, 0.1f, 1);

    /// <summary>Belts carry it away: the building is a store of a yard and an inserter takes from it (Build 4 belts and inserters).</summary>
    private bool BeltTakes(Structure s)
    {
        var y = Y; var k = s.Slot; if ((uint)k >= (uint)y.ThingOf.Length || y.ThingOf[k] < 0 || y.Number[k] != s.Number || Grid(y.YardOf[k]) is not { } g) return false;
        var store = g.Works.Things[y.ThingOf[k]].Slot; if (store < 0) return false;
        foreach (ref readonly var a in g.Works.Arms) if (!a.Gone && a.From.Kind == Dirtside.Sim.Factory.Holder.Store && a.From.Slot == store) return true; return false;
    }

    /// <summary>Where ammunition from a works goes (the owner): the emptiest supply depot of ours by its share of room, the nearest when two are as empty; the ship counts as one
    /// (measured against a supply depot's room, so a new depot is filled before the ship). Null: no room anywhere.</summary>
    private Structure? AmmoHome(Structure from, Good g)
    {
        var w = _w!; var room = 0; foreach (var k in _d.Buildings) if (k.Does == Purpose.Depot) { room = k.Holds / AmmoKinds(); break; }
        Structure? best = null; var bs = float.MaxValue; var bd = float.MaxValue;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters)) continue; var most = MostOf(s, g); var held = s.Has[(int)g] + s.Coming[(int)g]; if (held >= most) continue;
            var share = held / (float)Math.Max(1, s == w.Ship && room > 0 ? room : most); var d = Apart(s, from); if (share < bs - 0.01f || share <= bs + 0.01f && d < bd) { bs = MathF.Min(bs, share); bd = d; best = s; }
        }
        return best;
    }

    /// <summary>The nearest standing ammo crate of ours within supply.crateReach of x, z that is not marked for Deconstruct, or null.</summary>
    private Structure? CrateNear(float x, float z)
    {
        Structure? best = null; var bd = _d.Supply.CrateReach * _d.Supply.CrateReach; foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does != Purpose.Crate) continue; float dx = s.X - x, dz = s.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = s; } } return best;
    }

    /// <summary>Free workers, for one planning.</summary>
    private void FreeHandsNow() { var h = _haul; h.HandsN = 0; if (h.FreeHands.Length < WorkerSlots || h.WorksAt.Length < WorkerSlots) return; for (var u = 0; u < WorkerSlots; u++) if (FreeHand(u) && !_b[FirstWorker + u].Broken) h.FreeHands[h.HandsN++] = u; }
    /// <summary>The free worker nearest a place, taken off the free list; -1: none.</summary>
    private int TakeHand(float x, float z)
    {
        var h = _haul; var best = -1; var bd = float.MaxValue; for (var k = 0; k < h.HandsN; k++) { ref var b = ref _b[FirstWorker + h.FreeHands[k]]; float dx = b.X - x, dz = b.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = k; } }
        if (best < 0) return -1; var u = h.FreeHands[best]; h.FreeHands[best] = h.FreeHands[--h.HandsN]; return u;
    }

    /// <summary>Once a second, one thread: who carries ammunition on foot now, and the lines for the map and the Supply panel.</summary>
    private void PlanCarries()
    {
        var w = _w!; var h = _haul; var n = w.Buildings.Count; h.AmmoWaits = false; if (w.Ship.Ruin || h.Hands.Length < WorkerSlots) return; FreeHandsNow(); var unserved = false; // a carry nobody free could take
        // Works to supply depot: what a works made, where no belt takes it, to the emptiest supply depot (the ship counts as one).
        for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; if (s.Side != Side.Humans || !s.Stands || !Maker(s)) continue; var g = MadeBy(s); if (!Ammo(g)) continue; var made = s.Has[(int)g] - s.Going[(int)g]; if (made <= 0 || BeltTakes(s)) continue;
            while (made > 0)
            {
                var to = AmmoHome(s, g); if (to is null) break; h.AmmoWaits = true; var many = Math.Min(Math.Min(made, HandOf(g)), MostOf(to, g) - to.Has[(int)g] - to.Coming[(int)g]); if (many <= 0) break;
                var u = TakeHand(s.X, s.Z); if (u < 0) { ref var l = ref MenLine(s, to); l.Why = Haulage.NoTruck; unserved = true; break; } GiveCarry(u, s, to, g, many); made -= many;
            }
        }
        // Rockets to the repair depots (the Sower fills up there), from the nearest supply depot or the ship with rockets to spare.
        for (var k = 0; k < n; k++)
        {
            var r = w.Buildings[k]; if (!Ours(r, Purpose.RepairDepot) || r.Doomed) continue; var need = WantOf(r, Good.Rockets) - (r.Has[(int)Good.Rockets] - r.Going[(int)Good.Rockets]) - r.Coming[(int)Good.Rockets];
            while (need > 0)
            {
                Structure? from = null; var bd = float.MaxValue; for (var o = 0; o < n; o++) { var x = w.Buildings[o]; if (x.Side != Side.Humans || !x.Stands || KindOf(x).Does is not (Purpose.Depot or Purpose.Headquarters) || Spare(x, Good.Rockets) <= 0) continue; var a = Apart(x, r); if (a < bd) { bd = a; from = x; } }
                if (from is null) break; var many = Math.Min(Math.Min(need, HandOf(Good.Rockets)), Spare(from, Good.Rockets)); if (many <= 0) break; h.AmmoWaits = true;
                var u = TakeHand(from.X, from.Z); if (u < 0) { ref var l = ref MenLine(from, r); l.Why = Haulage.NoTruck; unserved = true; break; } GiveCarry(u, from, r, Good.Rockets, many); need -= many;
            }
        }
        // Nobody free on the field: one comes out of the ship.
        if (unserved && _shipHands > 0 /* review: only when a carry went untaken, not whenever the free men ran out exactly */ && RaiseHand(Trade.Workers, w.Ship.X - 26, w.Ship.Z - 34)) _shipHands--;
        PlanRuns();
        // What every walk is doing now.
        for (var u = 0; u < h.Hands.Length; u++) { ref var c = ref h.Hands[u]; if (c.Stage == 0) continue; var a = Store(c.From, c.FromSlot); var b = Store(c.To, c.ToSlot); if (a is null || b is null) continue; ref var l = ref MenLine(a, b); l.Trucks++; if (l.State != LineState.Cut) l.State = LineState.Moving; }
        for (var k = 0; k < h.Runs.Length; k++) { ref var r = ref h.Runs[k]; if (r.Stage == 0) continue; var a = Store(r.From, r.FromSlot); var b = Store(r.To, r.ToSlot); if (a is null || b is null) continue; ref var l = ref MenLine(a, b); l.Trucks++; if (l.State != LineState.Cut) l.State = LineState.Moving; }
        for (var k = 0; k < h.LinesN; k++) { ref var l = ref h.Lines[k]; if (l.Men && l.State == LineState.Quiet && l.Why != 0) l.State = LineState.Waiting; }
    }

    /// <summary>A walk of men on foot as a supply line: made if it isn't there yet, red while a man was lost on it lately (picture only).</summary>
    private ref SupplyLine MenLine(Structure from, Structure to)
    {
        ref var l = ref Line(from, to); if (l.Men) return ref l; l.Men = true;
        foreach (ref readonly var c in _haul.Lost.AsSpan()) if (c.From == from.Number && c.To == to.Number && c.Until > _tick) { l.State = LineState.Cut; l.X = c.X; l.Z = c.Z; }
        return ref l;
    }

    /// <summary>A man carrying ammunition was lost on the walk from one store to another: drawn red for supply.cutFor (nobody stops sending).</summary>
    private void LostOn(int from, int to, float x, float z)
    {
        var h = _haul; var at = 0; for (var k = 0; k < Haulage.MostCuts; k++) { ref var c = ref h.Lost[k]; if (c.From == from && c.To == to) { at = k; break; } if (c.Until < h.Lost[at].Until) at = k; }
        h.Lost[at] = new LineCut { From = from, To = to, Until = _tick + (int)(_d.Supply.CutFor * ISimView.TicksPerSecond), X = x, Z = z };
    }

    /// <summary>A worker is sent to carry so many of a good from one store to another; both ends are promised.</summary>
    private void GiveCarry(int u, Structure from, Structure to, Good g, int many)
    {
        var h = _haul; h.Hands[u] = new Carry { Stage = 1, Good = g, From = from.Number, To = to.Number, FromSlot = from.Slot, ToSlot = to.Slot, Many = many }; from.Going[(int)g] += many; to.Coming[(int)g] += many;
        if ((uint)u < (uint)h.Idle.Length) h.Idle[u] = 0; HeadCarry(u, from);
    }
    /// <summary>His way to a store: asked again every 5 seconds, as a truck's is.</summary>
    private void HeadCarry(int u, Structure to)
    {
        var i = FirstWorker + u; ref var b = ref _b[i]; float dx = to.X - b.X, dz = to.Z - b.Z; _haul.Hands[u].AskedAt = _tick;
        _task[i] = new Task { Duty = Duty.Carry, X = to.X, Z = to.Z, Node = -1, Other = to.Number, Way = dx * dx + dz * dz < 80 * 80 ? 0 : 1 + _w!.Ways.Ask(to.X, to.Z, _tick, b.X, b.Z) };
    }

    /// <summary>A worker stops carrying: what was promised is free again; a load on him is lost (spent). Died: his walk is drawn red. One thread.</summary>
    private void DropCarry(int u, bool died = false)
    {
        if (!HandCarries(u)) return; var w = _w!; ref var c = ref _haul.Hands[u]; var g = (int)c.Good; var from = Store(c.From, c.FromSlot); var to = Store(c.To, c.ToSlot); var i = FirstWorker + u; ref var b = ref _b[i];
        if (c.Stage == 1 && from is not null) from.Going[g] = Math.Max(0, from.Going[g] - c.Many); if (to is not null) to.Coming[g] = Math.Max(0, to.Coming[g] - c.Many);
        if (c.Stage == 2) { w.Out[1, g] += c.Many; b.Load = 0; b.Many = 0; } if (died) LostOn(c.From, c.To, b.X, b.Z);
        c = default; if (b.Able && _task[i].Duty == Duty.Carry) _task[i] = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 };
    }

    /// <summary>Every tick, one thread: carriers and runners who died, were taken off or lost where they go give it up.</summary>
    private void StepCarries()
    {
        var h = _haul;
        for (var u = 0; u < h.Hands.Length; u++)
        {
            ref var c = ref h.Hands[u]; if (c.Stage == 0) continue; var i = FirstWorker + u; ref var b = ref _b[i]; if (!b.Able || b.Role != Role.Hand) { DropCarry(u, true); continue; }
            var from = Store(c.From, c.FromSlot); var to = Store(c.To, c.ToSlot); if (to is null || to.Doomed || c.Stage == 1 && from is null || _task[i].Duty != Duty.Carry) { DropCarry(u); continue; }
            if (_tick - c.AskedAt >= 100) HeadCarry(u, c.Stage == 1 ? from! : to);
        }
        for (var k = 0; k < h.Runs.Length; k++)
        {
            ref var r = ref h.Runs[k]; if (r.Stage == 0) continue; ref var b = ref _b[r.Man]; if (!b.Able) { DropRun(k, true); continue; }
            var gun = k >= Infantry; var from = Store(r.From, r.FromSlot); var to = Store(r.To, r.ToSlot);
            if (to is null || to.Doomed || r.Stage == 1 && (from is null || from.Doomed) /* review: the store he goes to marked for Deconstruct frees it too */ || b.Broken || b.Group != k || (gun ? to.Tube != k - Infantry : _squads[k].Fetcher != r.Man)) DropRun(k, false);
        }
    }

    /// <summary>A worker's walk with his load (many threads: writes only himself and a deed).</summary>
    private bool CarriesBy(int i, ref Body b, FxList fx)
    {
        var u = i - FirstWorker; if ((uint)u >= (uint)_haul.Hands.Length) return false; ref readonly var c = ref _haul.Hands[u]; if (c.Stage == 0) return false; var w = _w!; var slot = c.Stage == 1 ? c.FromSlot : c.ToSlot; if ((uint)slot >= (uint)w.Buildings.Count) return false;
        var s = w.Buildings[slot]; var d = KindOf(s); var loaded = c.Stage == 2; var speed = _d.Kinds[b.Kind].Run * b.Pace * (loaded ? CarryPace : 1);
        if (!GoTo(i, ref b, s.X, s.Z, -1, speed, MathF.Max(d.HalfWide, d.HalfDeep) + 2.5f)) { Do(ref b, loaded ? Act.Carry : Act.Run); return true; }
        Do(ref b, Act.Lift); ref var f = ref fx.Add(FxKind.Goods, i, slot); f.V = CarryMark; f.W = loaded ? PutIt : TakeIt; return true;
    }

    /// <summary>A runner's or a gun crew's man's walk (many threads: writes only himself and a deed). Speed: his running pace; loaded, supply.carryPace of it.</summary>
    private void RunWalk(int i, ref Body b, in Run r, float speed, FxList fx)
    {
        var w = _w!; var slot = r.Stage == 1 ? r.FromSlot : r.ToSlot; if ((uint)slot >= (uint)w.Buildings.Count) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; } var s = w.Buildings[slot]; var d = KindOf(s); var loaded = r.Stage == 2;
        if (!GoTo(i, ref b, s.X, s.Z, -1, speed * (loaded ? CarryPace : 1), MathF.Max(d.HalfWide, d.HalfDeep) + 2)) { Do(ref b, b.Climb > 0 ? Act.Emerge : loaded ? Act.Carry : Act.Run); return; }
        Do(ref b, Act.Lift); ref var f = ref fx.Add(FxKind.Goods, i, slot); f.V = CarryMark; f.W = loaded ? PutIt : TakeIt;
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
            if (to is not null) to.Coming[g] = Math.Max(0, to.Coming[g] - (c.Many - n)); if (n == 0) { c = default; _task[i] = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; return; }
            s.Has[g] -= n; c.Many = n; c.Stage = 2; b.Load = (byte)g; b.Many = (ushort)n; HeadCarry(u, to!);
        }
        else if (what == PutIt && c.Stage == 2 && s.Number == c.To)
        {
            s.Has[g] += c.Many; s.Coming[g] = Math.Max(0, s.Coming[g] - c.Many); b.Load = 0; b.Many = 0; c = default; _task[i] = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 };
        }
    }

    // ---- Runners: a rifle squad's runner fills the ammo crate near his squad; a man of a gun's crew stacks shells by his gun. Planned once a second with the carrying.

    private static int Of(in Run r, Good g) => g == Good.Rounds ? r.Rounds : g == Good.Shells ? r.Shells : g == Good.Rockets ? r.Rockets : 0;
    private static void Set(ref Run r, Good g, int n) { if (g == Good.Rounds) r.Rounds = n; else if (g == Good.Shells) r.Shells = n; else if (g == Good.Rockets) r.Rockets = n; }
    /// <summary>The way a runner on a trip walks (his squad's thinking keeps it on him), or the way he had.</summary>
    private int RunWay(int group, int i, int way) => (uint)group < (uint)_haul.Runs.Length && _haul.Runs[group] is { Stage: not 0 } r && r.Man == i ? r.Way : way;

    private void PlanRuns()
    {
        var w = _w!; var h = _haul; var su = _d.Supply; if (h.Runs.Length != _squads.Length) h.Runs = new Run[_squads.Length]; // sized once, when the war's first planning comes
        for (var k = 0; k < Infantry; k++)
        {
            // A rifle squad, not moving, not in melee, not short itself (then its runner fetches for it): the crate nearest it under supply.crateLow full.
            var q = _squads[k]; if (h.Runs[k].Stage != 0 || q.Trade != Trade.Soldiers || q.Able <= 2 || q.Fetcher >= 0 || q.Enter >= 0 || q.Truck >= 0 || q.Order is Order.FallBack or Order.Counter or Order.Reinforce || q.Ammo < _d.Squads.LowAmmo) continue;
            if (CrateNear(q.X, q.Z) is not { } crate || InMelee(q)) continue; var share = 0f; var kinds = 0; foreach (var g in AmmoGoods) { var most = MostOf(crate, g); if (most <= 0) continue; share += (crate.Has[(int)g] + crate.Coming[(int)g]) / (float)most; kinds++; }
            if (kinds == 0 || share / kinds >= su.CrateLow) continue;
            Structure? from = null; var bd = float.MaxValue; foreach (var s in w.Buildings)
            {
                if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters)) continue; var any = false; foreach (var g in AmmoGoods) if (Math.Min(RunnerOf(g), Math.Min(MostOf(crate, g) - crate.Has[(int)g] - crate.Coming[(int)g], s.Has[(int)g] - s.Going[(int)g])) > 0) any = true;
                if (!any) continue; var d = Apart(s, crate); if (d < bd) { bd = d; from = s; }
            }
            if (from is null) continue; var man = -1; for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Role is Role.Gunner or Role.Leader || _task[i].Duty == Duty.Help || b.Carries >= 0 || b.Load != 0) continue; if (man < 0 || b.Role == Role.Assistant || _b[man].Role == Role.Engineer && b.Role != Role.Engineer) man = i; }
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
    }

    /// <summary>The way down the war's maps to a store, for a far one (0: straight there).</summary>
    private int WayTo(int i, Structure to) { ref var b = ref _b[i]; float dx = to.X - b.X, dz = to.Z - b.Z; return dx * dx + dz * dz < 80 * 80 ? 0 : 1 + _w!.Ways.Ask(to.X, to.Z, _tick, b.X, b.Z); }

    /// <summary>A runner's trip is given up: promises freed; a load is lost (spent). Died: his walk is drawn red. One thread.</summary>
    private void DropRun(int k, bool died)
    {
        var h = _haul; ref var r = ref h.Runs[k]; if (r.Stage == 0) return; var w = _w!; var from = Store(r.From, r.FromSlot); var to = Store(r.To, r.ToSlot); ref var b = ref _b[r.Man];
        foreach (var g in AmmoGoods) { var n = Of(r, g); if (n <= 0) continue; if (r.Stage == 1 && from is not null) from.Going[(int)g] = Math.Max(0, from.Going[(int)g] - n); if (to is not null) to.Coming[(int)g] = Math.Max(0, to.Coming[(int)g] - n); if (r.Stage == 2) w.Out[1, (int)g] += n; }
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
            foreach (var g in AmmoGoods) { var n = Of(r, g); if (n <= 0) continue; s.Has[(int)g] += n; s.Coming[(int)g] = Math.Max(0, s.Coming[(int)g] - n); }
            b.Load = 0; b.Many = 0; var q = _squads[k]; if (q.Fetcher == r.Man) q.Fetcher = -1; if (k >= Infantry) _task[r.Man].Way = 0; r = default;
        }
    }

    // ---- Shown

    public int CopyLines(Span<LineNow> into)
    {
        if (_w is null) return 0; var h = _haul; var n = Math.Min(h.LinesN, into.Length); for (var k = 0; k < n; k++)
        {
            ref readonly var l = ref h.Lines[k]; var why = l.State switch { LineState.Cut => l.Men ? "A man was lost here" : "A truck was lost here", LineState.Moving => "", _ => l.Why == Haulage.NoTruck ? l.Men ? "Waiting for workers" : "Every truck is busy" : l.Why == Haulage.Empty ? "Nothing there to bring" : "" };
            into[k] = new LineNow(l.From, l.To, l.State, l.Trucks, l.X, l.Z, why, l.Men);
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
