using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.1 (A3.3, the owner: every unit kind its own panel; owed-window track): a cargo truck takes the player's word. An order with Group -1 and Man = the truck's body Id:
// Move drives it to X, Z and it waits there; Stop and Hold park it where it stands; Auto gives it back to the rules' hauling ("Back to work"). A truck under the player's word
// takes no loads; a load it carries when told goes back to the store it came from. Hooks: BattleSim.Orders.cs Give (the order), BattleSim.War.Haul.cs Hand (where it drives)
// and PlanTrucks (it is no free truck).
/// <summary>v0.1.1 (owed-window): what the window may ask of cargo trucks (outside View.cs, as <see cref="IChanging"/>).</summary>
public interface ITruckHands
{
    /// <summary>This cargo truck (body Id) waits on the player's word: it takes no loads until told Back to work.</summary>
    bool TruckWaits(int body);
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
        if (_w is null || o.Group != -1 || o.Man < 0 || o.Kind is not (OrderKind.Move or OrderKind.Stop or OrderKind.Hold or OrderKind.Auto)) return false;
        var i = SlotOf(o.Man); var t = i - FirstTruck; if (i < 0 || (uint)t >= TruckSlots || !float.IsFinite(o.X + o.Z)) return true; ref var b = ref _b[i];
        if (!b.Able || b.Side != Side.Humans || !Hauler(b) || _w.Rides[t].Lift != Lift.None || Steered(i)) return true; // a squad's ride or one driven by hand keeps its own
        if (o.Kind == OrderKind.Auto) { if (!TruckHeld(t)) return true; _truckHeld[t] = 0; _task[i] = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; return true; }
        TruckLetGo(t); _truckHeld[t] = b.Id + 1; var edge = _g.Half - 6; float x = b.X, z = b.Z;
        if (o.Kind == OrderKind.Move) { x = Math.Clamp(o.X, -edge, edge); z = Math.Clamp(o.Z, -edge, edge); }
        float dx = x - b.X, dz = z - b.Z; _task[i] = new Task { Duty = Duty.Go, X = x, Z = z, Node = -1, Other = -1, Way = dx * dx + dz * dz < 80 * 80 ? 0 : 1 + _w.Ways.Ask(x, z, _tick, b.X, b.Z) };
        return true;
    }

    /// <summary>The truck gives up its errand for the player: a load on it goes back to the store it came from (not lost), then the errand is dropped as usual.</summary>
    private void TruckLetGo(int t)
    {
        ref var u = ref _haul.Trucks[t]; if (u.Stage == 0) return; ref var b = ref _b[FirstTruck + t];
        if (u.Stage is 2 or 3 && b.Load != 0 && Store(u.From, u.FromSlot) is { } from) { from.Has[(int)u.Good] += b.Many; b.Load = 0; b.Many = 0; }
        Drop(t);
    }
}
