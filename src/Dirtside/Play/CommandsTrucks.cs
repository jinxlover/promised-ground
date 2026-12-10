using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.1.1 (A3.3, the owner: every unit kind its own panel; owed-window track): cargo trucks can be selected; since v0.1.2 they are the CX-12 Troop Transport. A click takes one, Shift+click adds or takes it out, Ctrl+click every
// cargo truck on screen, a box over trucks alone takes them; a double click follows it. They are a hand of their own, as the workers are: taking anything else lets them go.
// Their panel: Move (M, or a right click on the ground), Stop, Unload, Reverse, Face, Tow (CommandPanel's Truck row). T drives the first of them.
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
        return b.Kind == _cargoKind && b.Side == Side.Humans && _me == Side.Humans /* v0.2.1: never the enemy's, in a war played as the bugs */ && b.Role == RoleDriver && b.Look != 1 && b.Act != Act.Dead && b.Health > 0 && c.Battle.GroupOf(b.Id) < 0;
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
        if (twice) { ClearAll(); AddTruck(body); _followBody = body; _followGroup = -1; StartFollow(c, "Following: transport (Esc)"); return; }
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

    /// <summary>The trucks in hand drive to this place, side by side across the way, and wait there. v0.1.2 (drive W3): Reverse: they back there, noses kept.</summary>
    private void TrucksTo(PlayContext c, Vector2 to, OrderKind kind = OrderKind.Move)
    {
        var from = Vector2.Zero; var n = 0; foreach (ref readonly var b in c.Battle.Bodies) if (TruckAt(b.Id) >= 0) { from += new Vector2((float)b.X, (float)b.Z); n++; } if (n == 0) return; from /= n;
        var way = to - from; var side = way.LengthSquared() < 1 ? new Vector2(1, 0) : Vector2.Normalize(new Vector2(-way.Y, way.X)); var gap = TruckGap(c);
        for (var k = 0; k < _truckN; k++) { var p = to + side * ((k - (_truckN - 1) / 2f) * gap); c.Battle.Give(new Order(kind, -1, p.X, p.Y, Man: _trucks[k])); LastOrder = new Order(kind, -1, p.X, p.Y, Man: _trucks[k]); }
        _sent = to; _sentAt = _now; _sentWar = false; _hand = Hand.Free; c.Deeds.Did(kind == OrderKind.Reverse ? "order reverse" : "order move");
    }
    /// <summary>Metres between trucks sent side by side (interface.json trucks.gap).</summary>
    private static float TruckGap(PlayContext c) => InterfaceData.Now.Trucks.Gap is > 0 and var g && float.IsFinite(g) ? g : 9;

    /// <summary>An order key or panel button with cargo trucks in hand.</summary>
    private void TruckDeed(PlayContext c, string deed)
    {
        switch (deed)
        {
            case "move": _hand = Hand.Move; _armedKind = OrderKind.Move; _then = false; _saidUntil = 0; return;
            case "reverse": _hand = Hand.Move; _armedKind = OrderKind.Reverse; _then = false; _saidUntil = 0; c.Deeds.Did("order reverse"); return; // v0.1.2 (drive W3): then a click: they back there
            case "face": _hand = Hand.Move; _armedKind = OrderKind.Face; _then = false; _saidUntil = 0; return; // then a click: they turn to face it
            case "unload": for (var k = 0; k < _truckN; k++) { c.Battle.Give(new Order(OrderKind.Unload, -1, Man: _trucks[k])); LastOrder = new Order(OrderKind.Unload, -1, Man: _trucks[k]); } _hand = Hand.Free; Say("Unload"); c.Deeds.Did("order unload"); return;
            case "stop" or "hold": for (var k = 0; k < _truckN; k++) { c.Battle.Give(new Order(OrderKind.Stop, -1, Man: _trucks[k])); LastOrder = new Order(OrderKind.Stop, -1, Man: _trucks[k]); } _hand = Hand.Free; Say("Stopped"); c.Deeds.Did("order stop"); return;
        }
    }

    /// <summary>v0.1.2 (drive W3): the transports in hand turn to face this place once they stand.</summary>
    private void TrucksFace(PlayContext c, Vector2 to) { for (var k = 0; k < _truckN; k++) { var o = new Order(OrderKind.Face, -1, to.X, to.Y, Man: _trucks[k]); c.Battle.Give(o); LastOrder = o; } _hand = Hand.Free; c.Deeds.Did("order face"); }

    private string _truckHeader = ""; private int _truckHeaderKey = int.MinValue; private string? _truckSaid;
    /// <summary>The panel's header: "Troop Transport", "Troop Transport, 6 aboard", "Troop Transport: Reversing", "3 Troop Transports".</summary>
    private string TruckHeader(PlayContext c)
    {
        var h = c.Battle as ITruckHands; var says = _truckN == 1 ? h?.TruckSays(_trucks[0]) : null; var aboard = _truckN == 1 && h is not null ? h.TruckSeats(_trucks[0]).Aboard : 0;
        var key = _truckN * 1000 + aboard; if (key == _truckHeaderKey && ReferenceEquals(says, _truckSaid)) return _truckHeader; _truckHeaderKey = key; _truckSaid = says;
        return _truckHeader = _truckN > 1 ? $"{_truckN} Troop Transports" : says is not null ? $"Troop Transport: {says}" : aboard > 0 ? $"Troop Transport, {aboard} aboard" : "Troop Transport";
    }

    /// <summary>A white ring round each cargo truck in hand.</summary>
    private void DrawTrucks(PlayContext c, IUi ui)
    {
        if (_truckN == 0) return; foreach (ref readonly var b in c.Battle.Bodies) if (TruckAt(b.Id) >= 0) ui.Ring(Where(c, b), 4.5f, White with { W = 0.8f }, 2);
    }
}
