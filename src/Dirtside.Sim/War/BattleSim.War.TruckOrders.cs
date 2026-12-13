using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.1 (A3.3, the owner: every unit kind its own panel; owed-window track): a vehicle with nobody aboard takes the player's word. An order with Group -1 and Man = the truck's body Id:
// Move drives it to X, Z and it waits there; Stop and Hold park it where it stands. v0.1.2 (economy W1, the owner): the CX-12 Troop Transport carries no goods and nothing drives it
// but the player; Back to work is gone. Hooks: BattleSim.Orders.cs Give (the order), BattleSim.War.Haul.cs Hand (where it drives). Its driving, Unload and boarding are drive W3's.
/// <summary>v0.1.1 (owed-window): what the window may ask of cargo trucks (outside View.cs, as <see cref="IChanging"/>).</summary>
public interface ITruckHands
{
    /// <summary>This transport (body Id) was sent somewhere by the player.</summary>
    bool TruckWaits(int body);
    /// <summary>v0.1.2 (drive W3): what a vehicle (body Id) is doing that its label should say ("Reversing", "Waiting", "Can't get there", "Turning", "Bogged down"), or null.</summary>
    string? TruckSays(int body);
    /// <summary>v0.1.2 (drive W3): men aboard this transport (body Id), and how many it seats.</summary>
    (int Aboard, int Seats) TruckSeats(int body);
}

public sealed partial class BattleSim : ITruckHands
{
    /// <summary>By truck slot: the body Id + 1 of the truck the player holds (0: the rules' own). By Id, so a new truck in the slot starts as the rules' own.</summary>
    private readonly int[] _truckHeld = new int[TruckSlots];

    /// <summary>The truck in this slot is under the player's word.</summary>
    private bool TruckHeld(int t) => (uint)t < TruckSlots && _truckHeld[t] != 0 && _truckHeld[t] == _b[FirstTruck + t].Id + 1;

    /// <summary>For the window and the tests: this cargo truck (body Id) waits on the player's word.</summary>
    public bool TruckWaits(int body) { if (_w is null) return false; var i = SlotOf(body); return i >= FirstTruck && TruckHeld(i - FirstTruck); }

    /// <summary>An order to one cargo truck (Group -1, Man its body Id). True: it was a truck order (taken or refused), nothing else looks at it.</summary>
    private bool TruckOrder(in Told o)
    {
        if (_w is null || o.Group != -1 || o.Man < 0 || o.Kind is not (OrderKind.Move or OrderKind.Stop or OrderKind.Hold)) return false;
        var i = SlotOf(o.Man); var t = i - FirstTruck; if (i < 0 || (uint)t >= TruckSlots || !float.IsFinite(o.X + o.Z)) return true; ref var b = ref _b[i];
        if (!b.Able || b.Side != Side.Humans || !Hauler(b) || Steered(i)) return true; // one driven by hand keeps its own
        ref readonly var r = ref _w.Rides[t]; if (r.Lift != Lift.None && !(r.Holds >= 0 && r.Lift is Lift.Driving or Lift.Boarding)) return true; // v0.1.2 (drive W3): with a squad aboard the player drives it too (Ferry waits on him); told while they still climb in, it goes once all are aboard (final pass: the order was lost)
        _truckHeld[t] = b.Id + 1; var edge = _g.Half - 6; float x = b.X, z = b.Z;
        if (o.Kind == OrderKind.Move) { x = Math.Clamp(o.X, -edge, edge); z = Math.Clamp(o.Z, -edge, edge); }
        float dx = x - b.X, dz = z - b.Z; _task[i] = new Task { Duty = Duty.Go, X = x, Z = z, Node = -1, Other = -1, Way = dx * dx + dz * dz < 80 * 80 ? 0 : 1 + _w.Ways.Ask(x, z, _tick, b.X, b.Z) };
        return true;
    }

    // ---- v0.1.2 (drive W3): Reverse, Face, Unload, boarding a squad too big, and men and vehicles sent together (B13 gaps 1, 3, 15; board q40, q41; the owner's boarding notes)

    /// <summary>For the window: what the vehicle's label adds now.</summary>
    public string? TruckSays(int body) { if (_w is null) return null; var i = SlotOf(body); return IsVehicle(i) ? DriveSays(i) : null; }
    /// <summary>For the window: men aboard a transport and its seats.</summary>
    public (int Aboard, int Seats) TruckSeats(int body) { if (_w is null) return (0, 0); var i = SlotOf(body); return IsVehicle(i) ? (Aboard(i), Seats) : (0, 0); }

    [Save.Made("true only inside one call that gives a Reverse as a move")] private bool _reversing;

    /// <summary>Every order passes here first (Battle/BattleSim.Orders.cs Give). Notes men on foot and vehicles sent in one go (B13 gap 15) and new orders to vehicles (a new move forgets
    /// the old way, Fall back backs its first stretch); takes Reverse, a vehicle's Face, a transport's Unload, and boarding by a squad too big for the seats. True: taken (or refused).</summary>
    private bool VehicleOrder(in Told o)
    {
        if (_w is null || !float.IsFinite(o.X + o.Z)) return false;
        var v = VehicleTold(o); // the vehicle the order is for, or -1
        switch (o.Kind)
        {
            case OrderKind.Reverse:
            {
                var at = v >= 0 ? v : RiddenBy(o); if (at < 0) return true; ref var d = ref _drive[at - FirstTruck]; var edge = _g.Half - 6; d.Ordered = true; d.RevX = Math.Clamp(o.X, -edge, edge); d.RevZ = Math.Clamp(o.Z, -edge, edge); if (!o.Then) d.HasGoal = false; // queued: it backs there when that move's turn comes
                _reversing = true; try { GiveAny(o with { Kind = OrderKind.Move, X = d.RevX, Z = d.RevZ, What = 0 }); } finally { _reversing = false; } return true;
            }
            case OrderKind.Face when v >= 0:
            {
                ref var b = ref _b[v]; ref var d = ref _drive[v - FirstTruck]; float dx = o.X - b.X, dz = o.Z - b.Z; if (dx * dx + dz * dz < 1) return true; d.HasFace = true; d.FaceYaw = MathF.Atan2(dx, dz); d.Turns = 0; return true;
            }
            case OrderKind.Unload:
            {
                var at = o.Group == -1 && o.Man >= 0 ? SlotOf(o.Man) : RiddenBy(o); if (!IsVehicle(at) || !Hauler(_b[at])) return o.Group == -1; _drive[at - FirstTruck].Unload = true; return true; // a transport: everyone out (crates W2 takes a squad's crate)
            }
            case OrderKind.Move or OrderKind.Attack when o.What == 2: return BoardSplit(o);
        }
        return false;
    }

    /// <summary>The vehicle an order goes to (a transport by its body, or the vehicle of a gun truck, Construction Vehicle or tank squad), with what a new order does to its driving:
    /// a move forgets the old way (and the facing told), Fall back backs its first stretch, a stop forgets everything. Men on foot sent in this tick set the pace of vehicles sent with them.</summary>
    private int VehicleTold(in Told o)
    {
        var v = -1; if (o.Group == -1 && o.Man >= 0) { var i = SlotOf(o.Man); if (IsVehicle(i)) v = i; } else if ((uint)o.Group < (uint)Infantry) v = VehicleOf(_squads[o.Group]);
        var moves = o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol or OrderKind.Back or OrderKind.Follow;
        if (v >= 0)
        {
            ref var d = ref _drive[v - FirstTruck]; if (d.Id != _b[v].Id) DriveFresh(v - FirstTruck, _b[v].Id);
            if ((moves || o.Kind is OrderKind.Stop or OrderKind.Hold) && !o.Then) // a queued order (Shift) changes nothing until its turn
            {
                d.HasGoal = false; d.Cant = d.CantSaid = false; d.Unload = false; if (!_reversing) d.Ordered = false; d.HasFace = false; if (d.Says == DriveSaysCant) d.Says = 0;
                d.BackLeft = o.Kind == OrderKind.Back ? DK(_b[v].Kind).FallBack : 0; if (moves) d.PaceAt = _tick;
                // A move dragged as a line (What 1): once there it turns to face the way the line faces, as men do (B13 gap 3; Hands.cs FrameOf: left of the line as one looks along it).
                if (o.Kind is OrderKind.Move or OrderKind.Attack && o.What == 1 && float.IsFinite(o.ToX + o.ToZ)) { float ax = o.ToX - o.X, az = o.ToZ - o.Z; if (ax * ax + az * az > 0.25f) { d.HasFace = true; d.FaceYaw = MathF.Atan2(-az, ax); d.Turns = 0; } }
            }
        }
        else if (moves && (uint)o.Group < (uint)Infantry && _squads[o.Group].Trade is Trade.Soldiers or Trade.Engineers or Trade.Medics)
        {
            var q = _squads[o.Group]; if (_paceAt != _tick) { _paceAt = _tick; _paceWalk = float.MaxValue; }
            for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m != q && (q.Band < 0 || m.Band != q.Band)) continue; for (var i = m.First; i < m.First + m.Count; i++) { ref readonly var b = ref _b[i]; if (b.Able && !b.Riding) _paceWalk = MathF.Min(_paceWalk, _d.Kinds[b.Kind].Run * MathF.Max(0.2f, b.Pace)); } }
        }
        return v;
    }

    /// <summary>The vehicle of a squad that drives one (Sower, Construction Vehicle, howitzer tank, Ox), or -1.</summary>
    private int VehicleOf(Squad q) => q.Trade is Trade.Armed or Trade.Plough or Trade.GunTank or Trade.Tank or Trade.Thatch /* v0.3.4 (v034-thatch) */ && IsVehicle(q.Truck) ? q.Truck : -1;
    /// <summary>The transport a squad boarded by order rides (the order's group), or -1.</summary>
    private int RiddenBy(in Told o) => (uint)o.Group < (uint)Infantry && _squads[o.Group] is { Truck: >= 0 } q && IsVehicle(q.Truck) && Ordered(q) ? q.Truck : -1;

    /// <summary>Unload, once the transport stands: everyone out over the tailgate where it is, and they hold there.</summary>
    private void UnloadNow(int t)
    {
        var truck = FirstTruck + t; ref readonly var r = ref _w!.Rides[t]; if (r.Lift == Lift.None || r.Armed || r.Plough || r.GunTank || r.BattleTank || r.Thatch /* v0.3.4 (v034-thatch) */) return;
        Span<int> off = stackalloc int[16]; var n = 0; for (var k = 0; k < Infantry && n < off.Length; k++) if (_squads[k].Truck == truck) off[n++] = k;
        Out(t, tailgate: true); for (var k = 0; k < n; k++) { var q = _squads[off[k]]; if (Standing(q) == 0) continue; Halt(q); q.Holds = false; SergeantOrder(q, q.X, q.Z, false); } // v0.3.1 (plan 05 M-a, Q5): an ordinary hold where they got down, as on arrival: they spread and take cover (Hold, H, stays the player's)
    }

    /// <summary>Told into a transport with more men than its seats (a band; the owner: "a squad too big for a vehicle splits off a separate full squad that fits"): the squad of the
    /// band nearest the tailgate whose sergeant stands and whose men all fit leaves the band and gets in, riflemen of the rest filling any seats left (a bigger vehicle); the rest stay
    /// outside as their own squad. If no full squad can be formed (no sergeant, or none fits), the men nearest the transport, up to its seats, split off as a new squad and get in.
    /// False: it fits (boarded the usual way) or it is no transport.</summary>
    private bool BoardSplit(in Told o)
    {
        if ((uint)o.Group >= (uint)Infantry || o.Man >= 0 || !EnterAt(o.X, o.Z, out var bunker, out var truck) || bunker is not null || truck < 0) return false;
        var t = truck - FirstTruck; ref readonly var r = ref _w!.Rides[t]; if (r.Armed || r.Plough || !Hauler(_b[truck]) || !_b[truck].Able || r.Lift != Lift.None) return false;
        var q = _squads[o.Group]; if (!OnFoot(q)) return false; var seats = Seats; var all = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m == q || q.Band >= 0 && m.Band == q.Band) all += Goers(m); }
        if (all <= seats) return false; TakeBack(o); var order = o.Kind == OrderKind.Attack ? Order.Counter : Order.Reinforce; var door = Tailgate(_b[truck]);
        // A full squad that fits, nearest the tailgate.
        var best = -1; var bd = float.MaxValue;
        for (var k = 0; k < Infantry; k++)
        {
            var m = _squads[k]; if (m != q && (q.Band < 0 || m.Band != q.Band)) continue; var n = Goers(m); if (n == 0 || n > seats || !_b[m.Leader].Able || _b[m.Leader].Role != Role.Leader) continue;
            var d = (m.X - door.X) * (m.X - door.X) + (m.Z - door.Y) * (m.Z - door.Y); if (d < bd) { bd = d; best = k; }
        }
        Span<int> ids = stackalloc int[Math.Min(256, seats)]; var count = 0;
        if (best >= 0)
        {
            var m = _squads[best]; var band = m.Band; if (band >= 0) LeaveBand(m); var spare = seats - Goers(m);
            for (; spare > 0 && count < ids.Length; spare--) // riflemen of the rest fill the seats left, the nearest first
            {
                var pick = -1; var pd = float.MaxValue; for (var k = 0; k < Infantry; k++) { var s = _squads[k]; if (band < 0 || s.Band != band || s == m) continue; for (var i = s.First; i < s.First + s.Count; i++) { ref readonly var b = ref _b[i]; if (b.Role != Role.Rifleman || !Goes(b) || CantDetach(i) is not null || ids[..count].Contains(b.Id)) continue; var d = (b.X - door.X) * (b.X - door.X) + (b.Z - door.Y) * (b.Z - door.Y); if (d < pd) { pd = d; pick = b.Id; } } }
                if (pick < 0) break; ids[count++] = pick;
            }
            if (count > 0 && Detach(ids[..count], 0) is not null && _madeN > 0) { m.Band = m.I; for (var k = 0; k < _madeN; k++) { var h = _made[k]; for (var j = 0; j < Infantry; j++) if (j == h || _squads[h].Band >= 0 && _squads[j].Band == _squads[h].Band) _squads[j].Band = m.I; } }
            BoardAll(m, truck, order); return true;
        }
        // No full squad: the men nearest it, up to its seats.
        for (var c = 0; c < ids.Length; c++)
        {
            var pick = -1; var pd = float.MaxValue; for (var k = 0; k < Infantry; k++) { var s = _squads[k]; if (s != q && (q.Band < 0 || s.Band != q.Band)) continue; for (var i = s.First; i < s.First + s.Count; i++) { ref readonly var b = ref _b[i]; if (!Goes(b) || CantDetach(i) is not null || ids[..count].Contains(b.Id)) continue; var d = (b.X - door.X) * (b.X - door.X) + (b.Z - door.Y) * (b.Z - door.Y); if (d < pd) { pd = d; pick = b.Id; } } }
            if (pick < 0) break; ids[count++] = pick;
        }
        if (count == 0) return true; Detach(ids[..count], 0); if (_madeN == 0) return true;
        var head = _squads[_made[0]]; if (_madeN > 1) { if (head.Band < 0) head.Band = head.I; var hb = head.Band; for (var k = 1; k < _madeN; k++) { var s = _squads[_made[k]]; if (s.Band >= 0 && s.Band != hb) { var ob = s.Band; for (var j = 0; j < Infantry; j++) if (_squads[j].Band == ob) _squads[j].Band = hb; } else s.Band = hb; } } // riflemen and Engineers split into two squads: both get in
        BoardAll(head, truck, order); return true;
    }

    /// <summary>A squad, and every squad of its band, get on one transport.</summary>
    private void BoardAll(Squad head, int truck, Order order)
    {
        if (!Board(head, truck, order)) return; if (head.Band < 0) return; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m != head && m.Band == head.Band && Standing(m) > 0) Board(m, truck, order); }
    }
}
