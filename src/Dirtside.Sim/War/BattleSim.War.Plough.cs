using System.Numerics;

namespace Dirtside.Sim.Battle;

// The Plough, the Engineers' digging machine (item 22; plan J; owner of this file: the builders track). The owner: a research upgrade for Engineers ("Research: Plough" at the ship, then made
// there like a truck). It builds everything Engineers build and mends: trench lines as war.plough.lineTeams teams of Engineers, the rest as buildTeams, on top of any Engineers there.
// It works the rear: bugs within plough.keepAway and it drives that far back towards the ship, and tries again after plough.calm seconds of quiet. Engineers stay the front.
// It is a squad (Trade.Plough, two crew) whose people ride one truck place for good (Ride.Plough), as the gun truck is. Its body kind is "plough", so supply never takes it (Haul.cs Hauler).
// Sent by hand (Move) it drives there and stands, then takes work again after builders.digAfter; Hold keeps it until told otherwise; Build or Mend give it that work. Its crew all lost: a wreck.
// One thread (StepRides, twice a second). Its work goes into Structure.Machine, which StepBuilding adds to the men's and clears each second.
public sealed partial class BattleSim
{
    [Save.Made("words made from numbers when asked")] private string _ploughWhy = ""; [Save.Made("words made from numbers when asked")] private int _ploughWhyOf = -1; // both, or a loaded key with no words lets a 5th Plough through
    /// <summary>"Digging line, n%" for each n, made when first asked (the strip asks every frame).</summary>
    [Save.Made("words made from numbers when asked")] private string?[]? _digging;
    private const string BackingOff = "Bugs near: backing off", NoWork = "Nothing to build", Raising = "Building", Mending = "Mending", OnTheWay = "Driving", PloughLost = "Plough lost: its crew is gone";

    private int PloughCount() { var n = 0; foreach (var r in _w!.Rides) if (r.Plough && r.Lift != Lift.None) n++; return n; }
    private bool PloughsLeft() { foreach (var r in _w!.Rides) if (r.Plough && r.Lift != Lift.None) return true; return false; }
    /// <summary>The truck place <see cref="RaiseHand"/> fills next (the first with nobody alive in it), or -1.</summary>
    private int NextTruck() { var first = FirstTruck; for (var t = 0; t < TruckSlots; t++) if (_b[first + t].Act == Act.Dead) return t; return -1; }

    /// <summary>"" or why the ship can't begin another Plough: the limit (plough.most), the squads, the trucks. One thread; no new words unless the numbers changed.</summary>
    private string PloughWhyNot()
    {
        var n = PloughCount(); var most = _d.Plough.Most; if (n >= most) { if (_ploughWhyOf != n * 1000 + most || _ploughWhy.Length == 0) { _ploughWhyOf = n * 1000 + most; _ploughWhy = $"Most Ploughs: {n} of {most}"; } return _ploughWhy; }
        var room = false; for (var k = 0; k < Infantry && !room; k++) room = _squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count); if (!room) return "No more squads fit into this war";
        return NextTruck() < 0 ? NoTruckFits : "";
    }

    /// <summary>A Plough is made at a headquarters (from StepLine, <see cref="Made.Plough"/>): it and its crew stand beside it, get on, and look for work. No room: the price goes back.</summary>
    private void RaisePlough(Structure from)
    {
        var w = _w!; var p = _d.Plough; var m = MakeOf(Made.Plough);
        if (PloughWhyNot() is { Length: > 0 } why) { if (m is not null) PayBack(from.Side, m.Cost); from.Why = why; return; }
        float x = from.X - 30, z = from.Z + 24; var t = NextTruck(); var k = RaiseSquad(Trade.Plough, Math.Clamp(p.Crew, 1, _d.Squads.Size), x, z);
        if (k < 0 || t < 0 || !RaiseHand(Trade.Trucks, x, z, "plough")) { if (m is not null) PayBack(from.Side, m.Cost); return; } // PloughWhyNot saw room for both: not expected
        var truck = FirstTruck + t; ref var b = ref _b[truck]; b.Hp = b.Full = p.Health; b.Yaw = b.AimYaw = from.Yaw; var q = _squads[k]; q.Truck = truck; q.Hand = 0; q.Site = -1;
        w.Rides[t] = new Ride { Lift = Lift.Driving, Squad = k, Since = _tick, Plough = true, CrateAt = 0 };
        _task[truck] = new Task { Duty = Duty.Hold, X = x, Z = z, Node = -1, Other = -1 };
        for (var i = q.First; i < q.First + q.Count; i++) { ref var c = ref _b[i]; c.Grenades = 0; c.Yaw = c.AimYaw = from.Yaw; } // they get on in the next half second (Plough)
        Tell(NewsKind.Good, "Plough ready", x, z);
    }

    private BattleData.MakeData? MakeOf(Made made) { foreach (var m in _d.Makes) if (m.Made == made) return m; return null; }

    /// <summary>Twice a second, one thread (from <see cref="StepRides"/>, for rides with Plough set): the Plough t and its crew q at work.</summary>
    private void Plough(int t, Squad q)
    {
        var w = _w!; var p = _d.Plough; ref var r = ref w.Rides[t]; var truck = FirstTruck + t; ref var b = ref _b[truck];
        for (var i = q.First; i < q.First + q.Count; i++) { ref var m = ref _b[i]; if (!m.Able || m.Broken || m.Riding) continue; float mx = m.X - b.X, mz = m.Z - b.Z; if (mx * mx + mz * mz > 15 * 15) continue; m.Riding = true; m.Carrier = truck; Do(ref m, Act.Ride); }
        if (q.Able == 0) { float lx = b.X, lz = b.Z; Out(t); Kill(truck, Vector3.Zero, 0, 0); Tell(NewsKind.Bad, PloughLost, lx, lz); return; } // nobody left to drive it: a wreck (no new crew in Build 3)
        if (Steered(truck)) { Stand(truck, ref b); return; } // Build 5 (C4, vehicles-wire review): driven by hand with its arm stowed, it digs nothing until let go (the hands move it, not the task)

        // The rear only: bugs near, it drives away from the nearest, keepAway beyond it (leaning towards the ship), and waits for quiet. Engineers on the same work keep at it.
        if (BugsWithin(b.X, b.Z, p.KeepAway, out var bug))
        {
            r.CrateAt = _tick + (int)(p.Calm * ISimView.TicksPerSecond); var away = new Vector2(b.X, b.Z) - bug; if (away.LengthSquared() < 1) away = new Vector2(w.Ship.X - b.X, w.Ship.Z - b.Z); if (away.LengthSquared() < 1) away = Vector2.UnitX;
            var home = new Vector2(w.Ship.X - b.X, w.Ship.Z - b.Z); var dir = Vector2.Normalize(away) + (home.LengthSquared() > 1 ? Vector2.Normalize(home) * 0.3f : Vector2.Zero); dir = dir.LengthSquared() < 1e-4f ? Vector2.Normalize(away) : Vector2.Normalize(dir);
            var to = bug + dir * (p.KeepAway + 10); _task[truck] = new Task { Duty = Duty.Go, X = to.X, Z = to.Y, Node = -1, Other = -1 }; return;
        }
        // Sent by hand: it drives there and stands; after builders.digAfter standing it takes work again. Hold: until told otherwise. The commander's own wait for its orders.
        if (q.Hand != 0 && Site(q) is null)
        {
            float gx = q.GoX - b.X, gz = q.GoZ - b.Z; var going = q.Order is Order.Reinforce or Order.Counter or Order.FallBack;
            if (going && gx * gx + gz * gz < 8 * 8) { q.Order = Order.Hold; q.Since = _tick; going = false; }
            if (going) { _task[truck] = new Task { Duty = Duty.Go, X = q.GoX, Z = q.GoZ, Node = -1, Other = -1, Way = gx * gx + gz * gz < 60 * 60 ? 0 : 1 + w.Ways.Ask(q.GoX, q.GoZ, _tick, b.X, b.Z) }; return; }
            Stand(truck, ref b); if (q.Hand == 1 && q.Aide == 0 && (_tick - q.Since) * Dt > _d.Builders.DigAfter) q.Hand = 0; return;
        }

        if (_tick < r.CrateAt) { Stand(truck, ref b); return; } // CrateAt: for a Plough, the tick until which it waits for quiet before taking work (a hand order is obeyed at once)

        var s = Site(q); if (s is not null && (!Wants(s) || BugsWithin(DigHead(s, b.X, b.Z), p.KeepAway))) { s = null; q.Site = -1; }
        if (s is null && q.Hand == 0 && q.Aide == 0 && _tick / 10 % 2 == 0) { s = PloughWork(q, b.X, b.Z); if (s is not null) { q.Site = s.Number; q.SiteAt = s.Slot; } }
        if (s is { Long: > 0, Built: < 1 } && TeamStretch(q, s, q.Aide > 0) < 0) { s = null; q.Site = -1; } // Build 5 (item 6): it holds one stretch as one team, dug from its near end
        if (s is null) { Stand(truck, ref b); return; }

        // To the dig head (a line: a few metres ahead of the cut, its wheel at the back on it; a building: the side towards it), then work while within plough.workReach.
        var at = PloughHead(s, q, b.X, b.Z); float hx = at.X - b.X, hz = at.Y - b.Z; var far = hx * hx + hz * hz;
        if (far > p.WorkReach * p.WorkReach) { _task[truck] = new Task { Duty = Duty.Go, X = at.X, Z = at.Y, Node = -1, Other = -1, Way = far < 60 * 60 ? 0 : 1 + w.Ways.Ask(at.X, at.Y, _tick, b.X, b.Z) }; return; }
        Stand(truck, ref b);
        var teams = (s.Long > 0 && KindOf(s).Does == Purpose.Trench ? p.LineTeams : p.BuildTeams) * 10 * Dt; // a half second's work, in team-seconds
        if (s.Built < 1 && s.Long > 0 && (uint)q.I < (uint)_stretchOf.Length && _stretchSite[q.I] == s.Number && _stretchOf[q.I] >= 0) { Pieces(s); s.Mach![_stretchOf[q.I]] += teams; } // Build 5: on its own stretch
        else if (s.Built < 1) s.Machine += teams; else MendBy(s, teams);
    }

    private void Stand(int truck, ref Body b) => _task[truck] = new Task { Duty = Duty.Hold, X = b.X, Z = b.Z, Node = -1, Other = -1 };

    /// <summary>Where the Plough works at s: on a line, 4.5 m ahead of the dug end of the nearest stretch still to dig (its wheel, at the back, on the cut); at a building, the side towards it.</summary>
    private Vector2 DigHead(Structure s, float fromX, float fromZ) => s.Long > 0 ? LineWorkAt(s, fromX, fromZ) : WorkAt(s, fromX, fromZ);
    /// <summary>Build 5 (item 6): where Plough q works at s: on a line, 4.5 m ahead of the dug end of its own stretch (kept within it); else as <see cref="DigHead"/>.</summary>
    private Vector2 PloughHead(Structure s, Squad q, float fromX, float fromZ)
    {
        if (s.Long <= 0 || s.Built >= 1 || (uint)q.I >= (uint)_stretchOf.Length || _stretchSite[q.I] != s.Number || _stretchOf[q.I] < 0) return DigHead(s, fromX, fromZ);
        var k = _stretchOf[q.I]; var (a, e) = StretchSpan(s, k); var f = StretchFront(s, k, out var way); return LinePoint(s, Math.Clamp(f + way * 4.5f, a, e), 0);
    }

    /// <summary>The Plough's own choice: the work put first, else the one whose dig head is nearest (so a chained line is dug piece by piece), mending last.
    /// Never work with bugs within plough.keepAway; work another Plough is on only when nothing else is left.</summary>
    private Structure? PloughWork(Squad q, float x, float z)
    {
        Structure? best = null; var bd = float.MaxValue; var keep = _d.Plough.KeepAway;
        foreach (var s in _w!.Buildings)
        {
            if (!Wants(s) || s.Long > 0 && s.Built < 1 && !HasFreeStretch(s)) continue; /* Build 5: a line with every stretch taken is full */ var at = DigHead(s, x, z); var d = Vector2.Distance(at, new(x, z)); if (s.Built >= 1) d += 300; if (s.First) d -= 1e6f; if (_ploughed is not null && _ploughed[s.Slot]) d += 300;
            if (d >= bd || BugsWithin(at, keep)) continue; bd = d; best = s;
        }
        return best;
    }

    private bool BugsWithin(Vector2 p, float within) => BugsWithin(p.X, p.Y, within, out _);
    /// <summary>True: a living bug, or a standing bug building, within so many metres (of its walls, for a building). Nearest: where the nearest of them is.</summary>
    private bool BugsWithin(float x, float z, float within, out Vector2 nearest)
    {
        nearest = default; if (within <= 0) return false; var best = within * within; var any = false;
        for (var i = FirstBug; i < _b.Length; i++) { ref var b = ref _b[i]; if (b.Gone || b.Act == Act.Dead) continue; float dx = b.X - x, dz = b.Z - z, d = dx * dx + dz * dz; if (d <= best) { best = d; nearest = new(b.X, b.Z); any = true; } }
        foreach (var s in _w!.Buildings) { if (s.Side != Side.Bugs || s.Ruin) continue; var e = Edge(s, x, z, out var at); if (e * e <= best) { best = e * e; nearest = at; any = true; } }
        return any;
    }

    /// <summary>What a Plough is doing, for the strip of squads and its hover. Allocates nothing after the first time each percentage is asked.</summary>
    private string Ploughing(Squad q)
    {
        if (q.Truck < 0 || _w is null) return "Lost"; var r = _w.Rides[q.Truck - FirstTruck]; if (!r.Plough) return "Lost"; if (_tick < r.CrateAt && !(q.Hand != 0 && q.Order is Order.Reinforce or Order.Counter or Order.FallBack)) return BackingOff;
        if (Site(q) is not { } s) return q.Order is Order.Reinforce or Order.Counter or Order.FallBack ? OnTheWay : NoWork;
        if (s.Built >= 1) return Mending; if (s.Long <= 0) return Raising;
        var n = Math.Clamp((int)(s.Built * 100), 0, 100); _digging ??= new string?[101]; return _digging[n] ??= $"Digging line, {n}%";
    }
}
