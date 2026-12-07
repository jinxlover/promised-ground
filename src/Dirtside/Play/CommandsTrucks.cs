using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.1.1 (A3.3, the owner: every unit kind its own panel; owed-window track): cargo trucks can be selected. A click takes one, Shift+click adds or takes it out, Ctrl+click every
// cargo truck on screen, a box over trucks alone takes them; a double click follows it. They are a hand of their own, as the workers are: taking anything else lets them go.
// Their panel: Move (M, or a right click on the ground), Stop (they park where they are), Back to work (End: the rules' hauling again). T drives the first of them.
// The rules: an order with Group -1 and Man = the truck's body (War/BattleSim.War.TruckOrders.cs). Stand-in look: a white ring round each truck in hand.
public sealed partial class Commands
{
    private readonly int[] _trucks = new int[32]; private int _truckN; private readonly bool[] _truckSeen = new bool[32];
    /// <summary>The cargo trucks in hand (body Ids), for the panel and the tests.</summary>
    public ReadOnlySpan<int> Trucks => _trucks.AsSpan(0, _truckN);
    private const int RoleDriver = 15; // Battle/State.cs Role.Driver: a truck with its driver
    private int _cargoKind = -2;

    /// <summary>A cargo truck of ours: the plain truck (not the Sower, Look 1), no group's, not wrecked.</summary>
    private bool Cargo(PlayContext c, in BodyView b)
    {
        if (_cargoKind == -2) { _cargoKind = -1; for (var k = 0; k < c.Battle.Kinds.Count; k++) if (c.Battle.Kinds[k].Name == "truck") { _cargoKind = k; break; } }
        return b.Kind == _cargoKind && b.Side == Side.Humans && b.Role == RoleDriver && b.Look != 1 && b.Act != Act.Dead && b.Health > 0 && c.Battle.GroupOf(b.Id) < 0;
    }
    private bool IsCargo(PlayContext c, int body) { foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == body) return Cargo(c, b); return false; }
    private int TruckAt(int id) => Array.IndexOf(_trucks, id, 0, _truckN);
    private void AddTruck(int id) { if (TruckAt(id) >= 0 || _truckN == _trucks.Length) return; if (_truckN == 0) { _chosen.Clear(); _menN = _partialN = 0; _workers = false; } _trucks[_truckN++] = id; }
    private void RemoveTruckAt(int k) { Array.Copy(_trucks, k + 1, _trucks, k, _truckN - k - 1); _truckN--; }

    /// <summary>A click on a cargo truck: it alone; Shift adds or takes it out; Ctrl every cargo truck on screen; twice: it, and the camera follows it.</summary>
    private void ClickTruck(PlayContext c, int body, PlayInput input)
    {
        var twice = body == _clickedMan && _now - _lastClick < DoubleClick; _clickedMan = body; _clicked = -1; _lastClick = _now;
        if (input.Ctrl)
        {
            if (!input.Shift) ClearAll(); foreach (ref readonly var b in c.Battle.Bodies) if (Cargo(c, b) && Seen(c, (float)b.X, (float)b.Z, 1.5f)) AddTruck(b.Id);
            _clickedMan = -1; c.Deeds.Did("select truck"); return;
        }
        if (twice) { ClearAll(); AddTruck(body); _followBody = body; _followGroup = -1; StartFollow(c, "Following: cargo truck (Esc)"); return; }
        if (input.Shift && _truckN > 0) { if (TruckAt(body) is >= 0 and var k) RemoveTruckAt(k); else AddTruck(body); }
        else { ClearAll(); AddTruck(body); }
        c.Deeds.Did("select truck");
    }

    /// <summary>A box over cargo trucks and nothing else of ours: those trucks.</summary>
    private void BoxTrucks(PlayContext c, ReadOnlySpan<Vector2> q)
    {
        var any = false; foreach (ref readonly var b in c.Battle.Bodies) if (Cargo(c, b) && Within(q, new Vector2((float)b.X, (float)b.Z))) { AddTruck(b.Id); any = true; }
        if (any) c.Deeds.Did("select truck");
    }

    /// <summary>Every frame: trucks lost, wrecked or taken for a squad (then a group's) leave the hand.</summary>
    private void TruckTick(PlayContext c)
    {
        if (_truckN == 0) return; Array.Clear(_truckSeen, 0, _truckN);
        foreach (ref readonly var b in c.Battle.Bodies) if (TruckAt(b.Id) is >= 0 and var k && Cargo(c, b)) _truckSeen[k] = true;
        var n = 0; for (var k = 0; k < _truckN; k++) if (_truckSeen[k]) _trucks[n++] = _trucks[k]; _truckN = n;
    }

    /// <summary>The trucks in hand drive to this place, side by side across the way, and wait there.</summary>
    private void TrucksTo(PlayContext c, Vector2 to)
    {
        var from = Vector2.Zero; var n = 0; foreach (ref readonly var b in c.Battle.Bodies) if (TruckAt(b.Id) >= 0) { from += new Vector2((float)b.X, (float)b.Z); n++; } if (n == 0) return; from /= n;
        var way = to - from; var side = way.LengthSquared() < 1 ? new Vector2(1, 0) : Vector2.Normalize(new Vector2(-way.Y, way.X)); var gap = TruckGap(c);
        for (var k = 0; k < _truckN; k++) { var p = to + side * ((k - (_truckN - 1) / 2f) * gap); c.Battle.Give(new Order(OrderKind.Move, -1, p.X, p.Y, Man: _trucks[k])); LastOrder = new Order(OrderKind.Move, -1, p.X, p.Y, Man: _trucks[k]); }
        _sent = to; _sentAt = _now; _sentWar = false; _hand = Hand.Free; c.Deeds.Did("order move");
    }
    /// <summary>Metres between trucks sent side by side (interface.json trucks.gap).</summary>
    private static float TruckGap(PlayContext c) => InterfaceData.Now.Trucks.Gap is > 0 and var g && float.IsFinite(g) ? g : 9;

    /// <summary>An order key or panel button with cargo trucks in hand.</summary>
    private void TruckDeed(PlayContext c, string deed)
    {
        switch (deed)
        {
            case "move": _hand = Hand.Move; _armedKind = OrderKind.Move; _then = false; _saidUntil = 0; return;
            case "stop" or "hold": for (var k = 0; k < _truckN; k++) { c.Battle.Give(new Order(OrderKind.Stop, -1, Man: _trucks[k])); LastOrder = new Order(OrderKind.Stop, -1, Man: _trucks[k]); } _hand = Hand.Free; Say("Stopped"); c.Deeds.Did("order stop"); return;
            case "work": TrucksWork(c); return;
        }
    }

    /// <summary>Back to work: the trucks in hand haul for the rules again.</summary>
    private void TrucksWork(PlayContext c)
    {
        for (var k = 0; k < _truckN; k++) { c.Battle.Give(new Order(OrderKind.Auto, -1, Man: _trucks[k])); LastOrder = new Order(OrderKind.Auto, -1, Man: _trucks[k]); }
        _hand = Hand.Free; Say("Back to work"); c.Deeds.Did("order work");
    }

    /// <summary>Some truck in hand waits on the player's word (asked of the rules; without them: yes).</summary>
    private bool TrucksWait(PlayContext c) { if (c.Battle is not ITruckHands h) return true; for (var k = 0; k < _truckN; k++) if (h.TruckWaits(_trucks[k])) return true; return false; }

    private string _truckHeader = ""; private int _truckHeaderKey = int.MinValue;
    /// <summary>The panel's header: "Cargo truck", "Cargo truck, waiting", "3 cargo trucks".</summary>
    private string TruckHeader(PlayContext c)
    {
        var waits = _truckN == 1 && c.Battle is ITruckHands h && h.TruckWaits(_trucks[0]); var key = _truckN * 2 + (waits ? 1 : 0); if (key == _truckHeaderKey) return _truckHeader; _truckHeaderKey = key;
        return _truckHeader = _truckN > 1 ? $"{_truckN} cargo trucks" : waits ? "Cargo truck, waiting" : "Cargo truck";
    }

    /// <summary>A white ring round each cargo truck in hand.</summary>
    private void DrawTrucks(PlayContext c, IUi ui)
    {
        if (_truckN == 0) return; foreach (ref readonly var b in c.Battle.Bodies) if (TruckAt(b.Id) >= 0) ui.Ring(Where(c, b), 4.5f, White with { W = 0.8f }, 2);
    }
}
