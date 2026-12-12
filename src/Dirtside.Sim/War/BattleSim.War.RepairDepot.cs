using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 5 (the owner's Q4 and item 20). OWNER: the supply track (wave 2); vehicles-wire (wave 4) adds the parked-truck look.
// The repair depot (research repair_depot) mends vehicles parked within war.json repairDepot.reach of its walls, repairDepot.atOnce at a time, repairDepot.mend health a
// second each, paying one iron for every repairDepot.ironPer health from the ship and supply depots (as Engineers pay), with no Engineers. The player parks a vehicle in reach, or
// (v0.3.9, v039-upkeep, the owner's Q6) a damaged one left idle drives here by itself and back once whole (StepMendErrands). It stores rockets (repairDepot.rocketsRoom), which labourers bring on foot (.Haul.cs).
// Nobody else mends a vehicle by himself. Wrecks are dead bodies: never mended here, only cleared (BattleSim.War.Wrecks.cs).
public sealed partial class BattleSim
{
    private const string MendWaitsIron = "Waiting for iron";

    /// <summary>Once a second, one thread, from the war's step: each depot mends the nearest parked vehicles.</summary>
    internal void StepRepairDepots()
    {
        var w = _w!; var rd = _d.RepairDepot;
        // Depots: the nearest parked damaged vehicles within reach, atOnce at a time, each mended by one depot only.
        Span<bool> taken = stackalloc bool[TruckSlots]; Span<int> pick = stackalloc int[Math.Clamp(rd.AtOnce, 0, 8)];
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.RepairDepot) continue; var k = KindOf(s); var reach = MathF.Max(k.HalfWide, k.HalfDeep) + MathF.Max(0, rd.Reach);
            var n = 0; for (var slot = 0; slot < pick.Length; slot++)
            {
                var near = -1; var nd = reach * reach; for (var t = 0; t < TruckSlots; t++)
                {
                    if (taken[t]) continue; ref var b = ref _b[FirstTruck + t]; if (!b.Able || b.Full <= 0 || b.Hp >= b.Full && !PartsHurt(t) || b.VX * b.VX + b.VZ * b.VZ > 0.25f) continue; // parked: (nearly) still; v0.1.2 (armour W4): or a part hurt
                    float dx = b.X - s.X, dz = b.Z - s.Z, d = dx * dx + dz * dz; if (d <= nd) { nd = d; near = t; }
                }
                if (near < 0) break; taken[near] = true; pick[n++] = near;
            }
            s.Busy = pick.Length == 0 ? 0 : n / (float)pick.Length; if (n == 0) { if (ReferenceEquals(s.Why, MendWaitsIron)) s.Why = ""; continue; }
            var paid = true; for (var j = 0; j < n; j++)
            {
                ref var b = ref _b[FirstTruck + pick[j]]; var much = MathF.Min(MathF.Max(0, rd.Mend), b.Full - b.Hp); var parts = DepotMend(pick[j]); /* v0.1.2 (armour W4): its worst part, the worst first; iron for each part mended */ if (much <= 0 && parts <= 0) continue; var owed = MathF.Max(0, much) / MathF.Max(1, rd.IronPer) + parts;
                s.Work += owed; // iron owed, paid a whole one at a time
                while (s.Work >= 1) { if (!Pay(Side.Humans, new Cost(1, 0, 0, 0))) { paid = false; break; } s.Work -= 1; }
                if (!paid) { s.Work = MathF.Max(0, s.Work - owed); break; } b.Hp = MathF.Min(b.Full, b.Hp + MathF.Max(0, much));
            }
            if (!paid) s.Why = MendWaitsIron; else if (ReferenceEquals(s.Why, MendWaitsIron)) s.Why = "";
        }
        StepMendErrands();
    }

    // ---- v0.3.9 (v039-upkeep, T15; the owner's Q6): a damaged vehicle parked idle drives to a repair depot and back by itself. Any order it is given meanwhile wins.

    /// <summary>By vehicle slot: on a mend errand; where it stood before; the spot by the depot it was sent to; its squad's Since as the errand left it (another: somebody gave it an order).</summary>
    private readonly bool[] _mendGoing = new bool[TruckSlots];
    private readonly float[] _mendHomeX = new float[TruckSlots], _mendHomeZ = new float[TruckSlots], _mendToX = new float[TruckSlots], _mendToZ = new float[TruckSlots];
    private readonly int[] _mendSince = new int[TruckSlots];

    /// <summary>Once a second, one thread: sends hurt idle vehicles to mend, and whole ones home.</summary>
    private void StepMendErrands()
    {
        var w = _w!; var rd = _d.RepairDepot;
        for (var t = 0; t < TruckSlots; t++)
        {
            var truck = FirstTruck + t; ref var b = ref _b[truck]; ref readonly var r = ref w.Rides[t];
            // Only the fighting vehicles and the Plough, which a squad drives; never the transport (it goes only where the player sends it).
            if (!b.Able || b.Side != Side.Humans || b.Full <= 0 || r.Lift == Lift.None || (uint)r.Squad >= (uint)Infantry || VehicleOf(_squads[r.Squad]) != truck || Steered(truck)) { _mendGoing[t] = false; continue; }
            var q = _squads[r.Squad]; var whole = b.Hp >= b.Full && !PartsHurt(t);
            if (_mendGoing[t] && q.Since != _mendSince[t])
            {
                // Its own arrival turns the order to Hold and stamps Since too; anything else is somebody's order, and that wins.
                if (q.Order == Order.Hold && !q.Holds && q.GoX == _mendToX[t] && q.GoZ == _mendToZ[t]) _mendSince[t] = q.Since; else _mendGoing[t] = false;
            }
            if (q.Able == 0 || q.Order != Order.Hold || b.VX * b.VX + b.VZ * b.VZ > 0.25f) continue; // on its way somewhere
            if (_mendGoing[t])
            {
                if (whole) { if (BugsWithin(b.X, b.Z, rd.Calm, out _)) continue; MendSend(t, q, _mendHomeX[t], _mendHomeZ[t]); _mendGoing[t] = false; continue; }
                if (AtRepairDepot(b.X, b.Z)) { if (q.Trade == Trade.Plough) q.Since = _mendSince[t] = _tick; continue; } // a Plough takes work again some seconds after it arrived (builders.digAfter): not before it is whole
            }
            else if (whole || q.Holds || q.Hand == 2 || q.QueueN > 0 || q.Patrols || q.Follows >= 0 || b.Hp >= b.Full * rd.DriveBelow && !PartsBad(t) || AtRepairDepot(b.X, b.Z)) continue;
            if (r.Mission || r.Holding || r.Rippling || r.Holds >= 0 || q.Site >= 0 || TruckHeld(t) || Tipped(truck) || ArmourPace(t) <= 0 || _drive[t].Says == DriveSaysCant || StoreFirst(r, b) || BugsWithin(b.X, b.Z, rd.Calm, out _)) continue;
            if (MendDepot(b.X, b.Z) is not { } s) { if (_mendGoing[t]) { MendSend(t, q, _mendHomeX[t], _mendHomeZ[t]); _mendGoing[t] = false; } continue; } // the depot it was at is gone, and no other is near
            if (!_mendGoing[t]) { _mendHomeX[t] = b.X; _mendHomeZ[t] = b.Z; }
            var a = t * 1.3f; MendSend(t, q, s.X + 14 * MathF.Cos(a), s.Z + 14 * MathF.Sin(a)); _mendGoing[t] = true; _mendToX[t] = q.GoX; _mendToZ[t] = q.GoZ; _mendSince[t] = q.Since; // as the player's wrench click (CommandsIntent.cs)
        }
    }

    /// <summary>A Move for this one vehicle, as the AI commander's orders go (GiveAide): not through GiveAny, which would take it back from its commander, send its whole band along, or hitch a packed gun.</summary>
    private void MendSend(int t, Squad q, float x, float z) { var o = new Told(OrderKind.Move, q.I, x, z); VehicleTold(o); GiveSquad(q, o); }

    /// <summary>Any part damaged enough to show (the card's "Damaged") or destroyed.</summary>
    private bool PartsBad(int t) { if (Known(t) is not { } l) return false; for (var p = 0; p < l.N; p++) if (l.Does[p] < DoesDriver && PartState(t, l, p) > 0) return true; return false; }

    /// <summary>It has its own errand to a store for shells or rockets first (Armed, Ox, GunTank, Thatch): sent to the depot now, it would only drive off again.</summary>
    private bool StoreFirst(in Ride r, in Body b)
    {
        var fetch = _d.Supply.Fetch; if (r.Armed) return r.RocketsLeft * 2 < _d.RocketTruck.Rockets && RocketsNear(b.X, b.Z, fetch) is not null;
        var room = r.GunTank ? r.Shells < _d.GunTank.Shells : r.BattleTank ? r.Shells < _d.BattleTank.Shells : r.Thatch && r.Shells + Math.Max(1, _d.Thatch.PerShell) <= _d.Thatch.Rounds;
        return room && Draw(b.X, b.Z, fetch, Good.Shells) is not null;
    }

    /// <summary>The nearest standing repair depot of ours within repairDepot.callReach, or null.</summary>
    private Structure? MendDepot(float x, float z)
    {
        Structure? best = null; var bd = _d.RepairDepot.CallReach * _d.RepairDepot.CallReach; var all = _w!.Buildings;
        for (var k = 0; k < all.Count; k++) { var s = all[k]; if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.RepairDepot) continue; float dx = s.X - x, dz = s.Z - z, d = dx * dx + dz * dz; if (d <= bd) { bd = d; best = s; } }
        return best;
    }

    /// <summary>x, z is within a repair depot's reach (where it mends). Any thread; reads only.</summary>
    private bool AtRepairDepot(float x, float z)
    {
        var all = _w!.Buildings; for (var k = 0; k < all.Count; k++)
        {
            var s = all[k]; if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.RepairDepot) continue; var d = KindOf(s); var reach = MathF.Max(d.HalfWide, d.HalfDeep) + MathF.Max(0, _d.RepairDepot.Reach);
            if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) <= reach * reach) return true;
        }
        return false;
    }

    /// <summary>For its card, while it drives there.</summary>
    private string? MendSays(int t) => _mendGoing[t] && !AtRepairDepot(_b[FirstTruck + t].X, _b[FirstTruck + t].Z) ? "Off to the repair depot" : null;

    /// <summary>The nearest supply depot or repair depot of ours with rockets to give, whose walls are within <paramref name="reach"/> of x, z; null: none. The ship, works and cargo trucks
    /// never give the Sower rockets (the owner: "resupplied only at a supply depot or the repair depot, whichever has rockets stored"). Any thread; reads only.</summary>
    internal Structure? RocketsNear(float x, float z, float reach)
    {
        if (_w is null) return null; Structure? best = null; var bd = float.MaxValue; foreach (var s in _w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does is not (Purpose.Depot or Purpose.RepairDepot or Purpose.Crate) || s.Has[(int)Good.Rockets] - s.Going[(int)Good.Rockets] <= 0 || Lifted(s)) continue; // v0.1.1 (A2, EXEC011 q14): an ammo crate holds rockets too; v0.1.2 (crates W2): not one being carried
            var k = KindOf(s); float dx = s.X - x, dz = s.Z - z, d = MathF.Sqrt(dx * dx + dz * dz) - MathF.Max(k.HalfWide, k.HalfDeep); if (d <= reach && d < bd) { bd = d; best = s; }
        }
        return best;
    }

    /// <summary>The Sower at x, z takes up to n rockets from a supply depot or repair depot within repairDepot.reach of its walls that has them. How many it got (0: none there). One thread.</summary>
    internal int TakeRockets(float x, float z, int n)
    {
        if (_w is null || n <= 0 || RocketsNear(x, z, MathF.Max(0, _d.RepairDepot.Reach)) is not { } s) return 0; var r = (int)Good.Rockets;
        var k = Math.Clamp(s.Has[r] - s.Going[r], 0, n); s.Has[r] -= k; _w.Out[(int)Side.Humans, r] += k; return k;
    }
}
