using System.Numerics;

namespace Dirtside.Sim.Battle;

// The Plough (shown "Construction Vehicle" since v0.1.1; code names stay plough), the Engineers' digging machine (item 22; plan J). The owner: a research upgrade for Engineers, made at the
// ship like a truck. v0.1.1 (A5, note 27): it comes late ("Research: Construction Vehicle" needs "Research: steel") and costs steel. It builds every kind Engineers build (BuildingInfo.By)
// and mends: trench lines as war.plough.lineTeams teams of Engineers, the rest as buildTeams, on top of any Engineers there.
// It works the rear: bugs within plough.keepAway and it drives that far back towards the ship, and tries again after plough.calm seconds of quiet. Engineers stay the front.
// It is a squad (Trade.Plough, two crew) whose people ride one truck place for good (Ride.Plough), as the gun truck is. Its body kind is "plough", so supply never takes it (Haul.cs Hauler).
// Sent by hand (Move) it drives there and stands, then takes work again after builders.digAfter; Hold keeps it until told otherwise; Build or Mend give it that work. Its crew all lost: a wreck.
// One thread (StepRides, twice a second): where it stands and what it works at. Build 5 (item 35, AD 5; the plough track): the work itself is done bucket by bucket by the arm, every tick
// (StepPloughs, below): a scoop every plough.scoop seconds bites a piece of trench (laid at once: the ground is carved at the bite), lifts, slews and dumps the spoil at the back, toward
// base, as a heap that is also a piece of a low bank (cover). Buildings and mending get the same cycle with dust only; their work lands at the bite.
public sealed partial class BattleSim
{
    [Save.Made("words made from numbers when asked")] private string _ploughWhy = ""; [Save.Made("words made from numbers when asked")] private int _ploughWhyOf = -1; // both, or a loaded key with no words lets a 5th Plough through
    /// <summary>"Digging line, n%" for each n, made when first asked (the strip asks every frame).</summary>
    [Save.Made("words made from numbers when asked")] private string?[]? _digging;
    private const string BackingOff = "Bugs near: backing off", NoWork = "Nothing to build", Raising = "Building", Mending = "Mending", OnTheWay = "Driving", BugsHeld = "Bugs near: holding", Righting = "Righting a vehicle";

    /// <summary>v031-melee (plan 07 A.8, N1): the Construction Vehicle rights a vehicle lying on its side or roof within its reach (Ride.Target, a truck place; borrowed: a Plough has no gun):
    /// it drives within plough.workReach and stands facing it; its scoops push it back over (StepPloughs, x buildTeams). False: nothing to right.</summary>
    private bool PloughRights(Squad q, int truck, ref Ride r, ref Body b)
    {
        var tv = r.Target >= 0 && Righted(r.Target) ? r.Target : ChooseTipped(q); r.Target = tv; if (tv < 0) return false; var p = _d.Plough;
        var at = RightPoint(tv, b.X, b.Z); float hx = at.X - b.X, hz = at.Y - b.Z; var far = hx * hx + hz * hz;
        if (far > p.WorkReach * p.WorkReach) { _task[truck] = new Task { Duty = Duty.Go, X = at.X, Z = at.Y, Node = -1, Other = -1, Way = far < 60 * 60 ? 0 : 1 + _w!.Ways.Ask(at.X, at.Y, _tick, b.X, b.Z) }; return true; }
        Stand(truck, ref b); FaceTo(truck, at.X, at.Y, 0.8f); return true;
    }

    /// <summary>The nearest point of a tipped vehicle's lying box to x, z (where the Construction Vehicle's arm pushes).</summary>
    private Vector2 RightPoint(int t, float x, float z) => HullPoint(FirstTruck + t, x, z, out var px, out var pz, out _) ? new Vector2(px, pz) : VehicleAt(t);

    /// <summary>The arm's aim at a vehicle being righted: AimX the bearing to it, AimZ a little aside (no spoil), TurnTo the reach, on the surface. False: out of reach.</summary>
    private bool PloughRightAims(int i, ref Ride r)
    {
        ref var b = ref _b[i]; var p = _d.Plough; var at = RightPoint(r.Target, b.X, b.Z); var d = Vector2.Distance(at, new(b.X, b.Z)); if (d > p.WorkReach + 1) return false;
        r.AimX = MathF.Atan2(at.X - b.X, at.Y - b.Z); r.AimZ = r.AimX + 0.6f; r.TurnTo = MathF.Min(MathF.Max(ArmLeast, d), MathF.Max(ArmLeast + 1, p.ReachMost)); r.Ranged = 1; return true;
    }

    private int PloughCount() { var n = 0; foreach (var r in _w!.Rides) if (r.Plough && r.Lift != Lift.None) n++; return n; }
    private bool PloughsLeft() { foreach (var r in _w!.Rides) if (r.Plough && r.Lift != Lift.None) return true; return false; }
    /// <summary>The truck place <see cref="RaiseHand"/> fills next (the first with nobody alive in it), or -1.</summary>
    private int NextTruck() { var first = FirstTruck; for (var t = 0; t < TruckSlots; t++) if (_b[first + t].Act == Act.Dead) return t; return -1; }

    /// <summary>"" or why the ship can't begin another Plough: the limit (plough.most), the squads, the trucks. One thread; no new words unless the numbers changed.</summary>
    private string PloughWhyNot()
    {
        var n = PloughCount(); var most = _d.Plough.Most; if (n >= most) { if (_ploughWhyOf != n * 1000 + most || _ploughWhy.Length == 0) { _ploughWhyOf = n * 1000 + most; _ploughWhy = $"Most Construction Vehicles: {n} of {most}"; } return _ploughWhy; }
        var room = false; for (var k = 0; k < Infantry && !room; k++) room = _squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count); if (!room) return "No room for more squads";
        return NextTruck() < 0 ? NoTruckFits : "";
    }

    /// <summary>A Plough is made at a headquarters (from StepLine, <see cref="Made.Plough"/>): it and its crew stand beside it, get on, and look for work. No room: the price goes back.</summary>
    private void RaisePlough(Structure from)
    {
        var w = _w!; var p = _d.Plough; var m = MakeOf(Made.Plough);
        var crew = MenOf(Made.Plough); // v0.1.2 (economy W1): crews.plough men; their room under the population cap was held while it was made (Crews.cs)
        if ((PloughWhyNot() is { Length: > 0 } why ? why : TakePeople(m?.Pop ?? crew, out var few) ? "" : few) is { Length: > 0 } no) { if (m is not null) PayBack(from.Side, m.Cost); from.Why = no; return; }
        float x = from.X - 30, z = from.Z + 24; var t = NextTruck(); var k = t < 0 ? -1 : RaiseSquad(Trade.Plough, Math.Clamp(crew, 1, _d.Squads.Size), x, z);
        if (k < 0 || t < 0 || !RaiseHand(Trade.Trucks, x, z, "plough")) { if (m is not null) PayBack(from.Side, m.Cost); return; } // PloughWhyNot saw room for both: not expected
        var truck = FirstTruck + t; ref var b = ref _b[truck]; b.Hp = b.Full = p.Health; b.Yaw = b.AimYaw = from.Yaw; b.AimPitch = float.NaN; var q = _squads[k]; q.Truck = truck; q.Hand = 0; q.Site = -1; // NaN: the arm stowed (0 would be a scoop's start)
        w.Rides[t] = new Ride { Lift = Lift.Driving, Squad = k, Since = _tick, Plough = true, CrateAt = 0, AimYaw = from.Yaw, AimPitch = float.NaN };
        _task[truck] = new Task { Duty = Duty.Hold, X = x, Z = z, Node = -1, Other = -1 };
        for (var i = q.First; i < q.First + q.Count; i++) { ref var c = ref _b[i]; c.Grenades = 0; c.Yaw = c.AimYaw = from.Yaw; } // they get on in the next half second (Plough)
    }

    private BattleData.MakeData? MakeOf(Made made) { foreach (var m in _d.Makes) if (m.Made == made) return m; return null; }

    /// <summary>Twice a second, one thread (from <see cref="StepRides"/>, for rides with Plough set): the Plough t and its crew q at work.</summary>
    private void Plough(int t, Squad q)
    {
        var w = _w!; var p = _d.Plough; ref var r = ref w.Rides[t]; var truck = FirstTruck + t; ref var b = ref _b[truck];
        for (var i = q.First; i < q.First + q.Count; i++) { ref var m = ref _b[i]; if (!m.Able || m.Broken || m.Riding) continue; float mx = m.X - b.X, mz = m.Z - b.Z; if (mx * mx + mz * mz > 15 * 15) continue; m.Riding = true; m.Carrier = truck; Do(ref m, Act.Ride); }
        if (q.Able == 0) { Out(t); Kill(truck, Vector3.Zero, 0, 0); return; } // nobody left to drive it: a wreck (no new crew in Build 3)
        if (Steered(truck)) { Stand(truck, ref b); return; } // Build 5 (C4, vehicles-wire review): driven by hand with its arm stowed, it digs nothing until let go (the hands move it, not the task); check-AD d: the arm stays stowed (StepPloughs) and it takes no work
        var held = q.Hand == 2 && q.Aide == 0; // the player's Hold (or Stop): it stays where it is, whatever comes (check-AD e)
        if (q.Aide == 0) Anchor(q); // Build 5 (items 3, 34): its own jobs only within builders.reach of where it was last sent (BattleSim.War.Jobs.cs)

        // The rear only: bugs near, it drives away from the nearest, keepAway beyond it (leaning towards the ship), and waits for quiet. Engineers on the same work keep at it.
        // Under Hold it stays put: the arm is stowed (no work while bugs are near), but it never backs off.
        if (BugsWithin(b.X, b.Z, p.KeepAway, out var bug))
        {
            r.CrateAt = _tick + (int)(p.Calm * ISimView.TicksPerSecond); if (held) { Stand(truck, ref b); return; }
            var away = new Vector2(b.X, b.Z) - bug; if (away.LengthSquared() < 1) away = new Vector2(w.Ship.X - b.X, w.Ship.Z - b.Z); if (away.LengthSquared() < 1) away = Vector2.UnitX;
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
        if (q.Hand == 0 && PloughRights(q, truck, ref r, ref b)) return; // v031-melee (plan 07 A.8, N1): a vehicle on its side in reach is righted first (BattleSim.War.Tip.cs)

        var s = Site(q); if (s is not null && (!Wants(s) || BugsWithin(DigHead(s, b.X, b.Z), p.KeepAway))) { s = null; q.Site = -1; }
        if (s is null && q.Hand == 0 && q.Aide == 0 && _tick / 10 % 2 == 0) { s = PloughWork(q, b.X, b.Z); if (s is not null) { q.Site = s.Number; q.SiteAt = s.Slot; } }
        if (s is { Long: > 0, Built: < 1 } && TeamStretch(q, s, q.Aide > 0) < 0) { s = null; q.Site = -1; } // Build 5 (item 6): it holds one stretch as one team, dug from its near end
        if (s is null) { Stand(truck, ref b); return; }

        // Where it stands. A line: on the undug ground ahead of its stretch's dug end, close enough for the arm to reach back into the cut; it moves on when the cut has come too near
        // (every two or three scoops). A building: the side towards it, within plough.workReach. The work itself is the arm's (StepPloughs).
        if (s.Long > 0 && s.Built < 1 && OwnStretch(q, s) is var k and >= 0)
        {
            var f = StretchFront(s, k, out var way); var front = LinePoint(s, f, WallAside(s)); /* v0.3.4 (v034-walls): along a wall's ditch, never into its own cribs */ var ahead = Along(s) * way;
            if (PloughPlace(b.X, b.Z, front, ahead, out var go)) { Stand(truck, ref b); return; }
            _task[truck] = new Task { Duty = Duty.Go, X = go.X, Z = go.Y, Node = -1, Other = -1, Way = Vector2.DistanceSquared(go, new(b.X, b.Z)) < 60 * 60 ? 0 : 1 + w.Ways.Ask(go.X, go.Y, _tick, b.X, b.Z) }; return;
        }
        var at = DigHead(s, b.X, b.Z); float hx = at.X - b.X, hz = at.Y - b.Z; var far = hx * hx + hz * hz;
        if (far > p.WorkReach * p.WorkReach) { _task[truck] = new Task { Duty = Duty.Go, X = at.X, Z = at.Y, Node = -1, Other = -1, Way = far < 60 * 60 ? 0 : 1 + w.Ways.Ask(at.X, at.Y, _tick, b.X, b.Z) }; return; }
        Stand(truck, ref b); FaceTo(truck, at.X, at.Y, 0.8f); // v0.1.2 (drive W3, B12 2.4): parked, it turns to face its work
    }

    private void Stand(int truck, ref Body b) => _task[truck] = new Task { Duty = Duty.Hold, X = b.X, Z = b.Z, Node = -1, Other = -1 };

    /// <summary>Where the Plough works at s, roughly (for choosing and for bugs near it): on a line, beside the dug end of the nearest stretch still to dig; at a building, the side towards it.</summary>
    private Vector2 DigHead(Structure s, float fromX, float fromZ) => s.Long > 0 ? LineWorkAt(s, fromX, fromZ) : WorkAt(s, fromX, fromZ);
    /// <summary>The stretch of line s that Plough q holds, or -1.</summary>
    private int OwnStretch(Squad q, Structure s) => (uint)q.I < (uint)_stretchOf.Length && _stretchSite[q.I] == s.Number && _stretchOf[q.I] >= 0 && s.Got is not null ? _stretchOf[q.I] : -1;

    /// <summary>A driving truck stops within this many metres of where it goes (Drives in BattleSim.War.Rides.cs): the Plough aims beyond the place it wants by as much.</summary>
    private const float PloughStops = 5;
    /// <summary>The nearest the arm digs to the slew ring (m), and how far ahead of the cut the hull must stand (so it never stands in its own trench).</summary>
    private const float ArmLeast = 2.5f, AheadLeast = 1.5f;

    /// <summary>True: a Plough at x, z can dig at the cut's end <paramref name="front"/> (the line runs on along <paramref name="ahead"/>): it stands ahead of the cut, within its arm's
    /// reach (plough.reachMost) and not too near. False: <paramref name="go"/> is where to drive (aimed past the place wanted by <see cref="PloughStops"/>, so it stops in it).</summary>
    private bool PloughPlace(float x, float z, Vector2 front, Vector2 ahead, out Vector2 go)
    {
        var p = _d.Plough; var most = MathF.Max(ArmLeast + 1, p.ReachMost); var off = new Vector2(x, z) - front; var d = off.Length(); var along = Vector2.Dot(off, ahead);
        go = default; if (along >= AheadLeast && d >= ArmLeast && d <= most + 0.5f) return true;
        go = d > most && along >= AheadLeast ? front + ahead * MathF.Max(AheadLeast, p.StandOff - PloughStops) /* too far: in towards the cut; it stops about plough.standOff from it */ : front + ahead * (most + PloughStops - 0.5f); // too near or behind: on ahead
        return false;
    }

    /// <summary>The Plough's own choice, within builders.reach of its anchor (Build 5): the work put first, else the one whose dig head is nearest (so a chained line is dug piece by piece), mending last.
    /// Never work with bugs within plough.keepAway; work another Plough is on only when nothing else is left.</summary>
    private Structure? PloughWork(Squad q, float x, float z)
    {
        Structure? best = null; var bd = float.MaxValue; var keep = _d.Plough.KeepAway;
        foreach (var s in _w!.Buildings)
        {
            if (!Wants(s) || s.Long > 0 && s.Built < 1 && !HasFreeStretch(s) || q.Aide == 0 && !InReach(q, s)) continue; /* Build 5: a line with every stretch taken is full; only within builders.reach (items 3, 34; check-AD f) */ var at = DigHead(s, x, z); var d = Vector2.Distance(at, new(x, z)); if (s.Built >= 1) d += 300; if (_ploughed is not null && _ploughed[s.Slot]) d += 300;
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
        if (q.Truck < 0 || _w is null) return "Lost"; var r = _w.Rides[q.Truck - FirstTruck]; if (!r.Plough) return "Lost"; if (_tick < r.CrateAt && !(q.Hand != 0 && q.Order is Order.Reinforce or Order.Counter or Order.FallBack)) return q.Hand == 2 && q.Aide == 0 ? BugsHeld : BackingOff;
        if (r.Target >= 0 && Righted(r.Target)) return Righting;
        if (Site(q) is not { } s) return q.Order is Order.Reinforce or Order.Counter or Order.FallBack ? OnTheWay : NoWork;
        if (s.Built >= 1) return Mending; if (s.Long <= 0) return Raising;
        var n = Math.Clamp((int)(s.Built * 100), 0, 100); _digging ??= new string?[101]; return _digging[n] ??= $"Digging line, {n}%";
    }

    // ---- Build 5 (item 35; AD 5 as corrected by check5-AD; the plough track): the arm, bucket by bucket, every tick, one thread (from StepBuilding, which follows StepRides).
    // A scoop takes plough.scoop seconds (3: today's pace, the owner's "a scoop about every 3 s"): reach out over the cut (0-0.30), bite (0.30-0.45), lift (0.45-0.60), slew to the spoil side
    // (0.60-0.75), dump (0.75-0.85), slew back (0.85-1). At the bite a trench line's own stretch is dug by plough.scoop x lineTeams team-seconds (2 m today) and laid at once, so the cut
    // grows bucket by bucket; at the dump that earth goes on a heap at the BACK of the line, toward base (plough.spoil: metres out, radius, height), which is also a piece of the line's
    // spoil bank: a low Earth bank (BattleSim.War.Cover.cs SpoilBank) that cover and formSnap find like any bank. A bank line: its earth is heaped on it at the dump. A building or
    // mending: the same cycle, dust only, the work lands at the bite (scoop x buildTeams). Labour is only ever added at a bite, so an interrupted cycle (bugs near, an order, driven by
    // hand) neither loses nor doubles any: it finishes its swing-back with the bucket emptied and no heap, then the arm is stowed.
    // Rules state, in the Plough's Ride (saved): ArmPhase 0..1 through the scoop; AimYaw the deck's world bearing; AimPitch NaN while stowed, else what the picture reads (below).
    // Fields of the Ride a Plough borrows (no gun of its own): AimX the bearing to the bite, AimZ the bearing to the dump, TurnTo the arm's reach to the bite (m), Ranged 1 when the
    // bite is on the surface (a building, a bank line: no trench), Shells what the bucket holds (0 nothing, 1 spoil, 2 earth for a bank line), LastX/LastZ where it goes,
    // Left the number of the line it came from and Cool the metre of that line it came from.

    private const float PloughBiteAt = 0.375f, PloughDumpAt = 0.80f;

    /// <summary>The picture's reading of a working Plough's AimPitch (BodyView.AimPitch; one line in View.cs): the whole part is the arm's reach to the bite in quarter metres
    /// (0..63), plus 64 when the bite is on the surface (no trench); the fraction is the phase. NaN: stowed. CrowdPieces.cs reads it back.</summary>
    public static float PloughArm(float phase, float reach, bool surface) => (surface ? 64 : 0) + Math.Clamp((int)MathF.Round(reach * 4), 0, 63) + Math.Clamp(phase, 0, 0.9999f);

    private void StepPloughs()
    {
        var w = _w!; var p = _d.Plough; var scoop = Math.Clamp(p.Scoop, 0.5f, 30); var first = FirstTruck;
        for (var t = 0; t < TruckSlots; t++)
        {
            ref var r = ref w.Rides[t]; if (!r.Plough || r.Lift == Lift.None) continue; var i = first + t; ref var b = ref _b[i]; if (!b.Able) continue; var q = _squads[r.Squad];
            if (!float.IsFinite(r.AimYaw)) r.AimYaw = b.Yaw; if (!float.IsFinite(r.ArmPhase)) r.ArmPhase = 0;
            var stopped = i == _steerI || _tick < r.CrateAt || _task[i].Duty != Duty.Hold || b.VX * b.VX + b.VZ * b.VZ > 0.25f; // interrupted: driven by hand, bugs near (or waiting for quiet), on the move
            var site = q.Able == 0 ? null : Site(q); var s = stopped ? null : site; var righting = !stopped && q.Able > 0 && r.Target >= 0 && Righted(r.Target) && ArmourGun(t) && PloughRightAims(i, ref r); if (righting) s = null; /* v031-melee: righting a tipped vehicle (BattleSim.War.Tip.cs) */ var work = righting || s is not null && Wants(s) && ArmourGun(t) && PloughAims(q, s, i, ref r); /* v0.1.2 (armour W4): its arm and operator */
            if (!float.IsFinite(r.AimPitch))
            {
                var want = work ? r.AimX : site is null || i == _steerI ? b.Yaw : r.AimYaw; // stowed: forward to drive, or kept where it is while it moves on along its work
                r.AimYaw += Math.Clamp(Angle(r.AimYaw, want), -p.Slew * Dt, p.Slew * Dt); // the deck slews round to the cut, or forward to drive
                if (work && MathF.Abs(Angle(r.AimYaw, r.AimX)) < 0.05f) { r.ArmPhase = 0; r.Shells = 0; r.AimPitch = PloughArm(0, r.TurnTo, r.Ranged != 0); _h.Add(new Happening(HappeningKind.Plough, 0, b.Id, -1, 0, b.X, b.Z, 0, default, 0)); }
            }
            else
            {
                if (stopped) r.Shells = 0; // the bucket is emptied where it is: no heap
                var was = r.ArmPhase; var now = was + Dt / scoop;
                if (work && was < PloughBiteAt && now >= PloughBiteAt) { if (righting) { RightBy(r.Target, scoop * p.BuildTeams); r.Shells = 0; var at = RightPoint(r.Target, b.X, b.Z); _h.Add(new Happening(HappeningKind.Plough, 0, b.Id, 1, 1, at.X, at.Y, 0, new Vector3(MathF.Sin(r.AimX), 0, MathF.Cos(r.AimX)), 1.2f)); } else PloughBite(q, s!, i, ref r, scoop); }
                if (was < PloughDumpAt && now >= PloughDumpAt) PloughDump(i, ref r, scoop);
                if (now >= 1) { if (work) { now -= 1; r.Shells = 0; _h.Add(new Happening(HappeningKind.Plough, 0, b.Id, -1, 0, b.X, b.Z, 0, default, 0)); } else { now = 0; r.AimPitch = float.NaN; } }
                r.ArmPhase = now; if (float.IsFinite(r.AimPitch)) { r.AimPitch = PloughArm(now, r.TurnTo, r.Ranged != 0); r.AimYaw = PloughSlew(now, r.AimX, r.AimZ); }
                r.AimYaw = MathF.IEEERemainder(r.AimYaw, MathF.Tau);
            }
            if (work && s is { Long: > 0 }) b.Yaw = MathF.IEEERemainder(b.Yaw + Math.Clamp(Angle(b.Yaw, r.AimX + MathF.PI), -_d.Kinds[b.Kind].Turn * Dt, _d.Kinds[b.Kind].Turn * Dt), MathF.Tau); // at a line the hull turns to face on along it, away from the cut; the deck looks back over it
            b.AimYaw = r.AimYaw; b.AimPitch = r.AimPitch; // the picture: the deck's bearing; the arm (NaN stowed)
        }
    }

    /// <summary>The deck's bearing through a scoop: at the cut until the lift ends, slewing to the spoil side, there for the dump, slewing back.</summary>
    private static float PloughSlew(float phase, float dig, float dump)
    {
        static float Ease(float a, float b, float x) { var k = Math.Clamp((x - a) / (b - a), 0, 1); return k * k * (3 - 2 * k); }
        var k = phase < 0.60f ? 0 : phase < 0.75f ? Ease(0.60f, 0.75f, phase) : phase < 0.85f ? 1 : 1 - Ease(0.85f, 1, phase); return dig + Angle(dig, dump) * k;
    }

    /// <summary>Whether Plough q (its body i) can work at s from where it stands now, and where its arm goes: r.AimX the bearing to the bite, AimZ to the dump, TurnTo the reach,
    /// Ranged 1 on the surface. Allocates nothing.</summary>
    private bool PloughAims(Squad q, Structure s, int i, ref Ride r)
    {
        ref var b = ref _b[i]; var p = _d.Plough; var me = new Vector2(b.X, b.Z); Vector2 bite, dump; var surface = true;
        if (s.Long > 0 && s.Built < 1)
        {
            var k = OwnStretch(q, s); if (k < 0) return false; var f = StretchFront(s, k, out var way); var ahead = Along(s) * way; bite = LinePoint(s, f, WallAside(s)); // v0.3.4 (v034-walls): a wall's ditch
            if (!PloughPlace(b.X, b.Z, bite, ahead, out _)) return false;
            var back = SpoilSide(s); var piece = f + way * MathF.Min(1, StretchLong(s, k) / 2); // the middle of the piece this scoop digs
            if (KindOf(s).Does == Purpose.Trench) { surface = false; dump = LinePoint(s, piece, back * SpoilOut()); }
            else if (IsWallLine(s)) { surface = false; bite = LinePoint(s, piece, WallAside(s)); dump = LinePoint(s, piece, 0); } // v0.3.4 (v034-walls): the ditch dug, its earth into the cribs
            else { dump = LinePoint(s, piece, 0); bite = LinePoint(s, piece, -back * SpoilOut()); } // a bank: earth from beside it (away from base), heaped on it
        }
        else
        {
            var at = DigHead(s, b.X, b.Z); if (Vector2.DistanceSquared(at, me) > p.WorkReach * p.WorkReach) return false;
            var mid = new Vector2(s.X, s.Z); var to = mid - me; if (to.LengthSquared() < 0.01f) to = new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); to = Vector2.Normalize(to);
            bite = me + to * MathF.Min(Vector2.Distance(mid, me), p.ReachMost); var side = new Vector2(to.Y, -to.X); var home = new Vector2(_w!.Ship.X - b.X, _w.Ship.Z - b.Z);
            dump = me + (to + side * (Vector2.Dot(side, home) >= 0 ? 1 : -1)) * 0.5f * MathF.Max(3, p.StandOff);
        }
        r.AimX = MathF.Atan2(bite.X - b.X, bite.Y - b.Z); r.AimZ = MathF.Atan2(dump.X - b.X, dump.Y - b.Z); r.TurnTo = Vector2.Distance(bite, me); r.Ranged = surface ? 1 : 0; return true;
    }

    /// <summary>The bite: the work of one scoop at s. A trench line's own stretch is dug and laid at once (the spoil to be dumped); a bank line's earth is taken to be heaped at
    /// the dump; a building gets scoop x buildTeams team-seconds (StepBuilding adds them), and one standing is mended by as much. Dust happens at the bite either way.</summary>
    private void PloughBite(Squad q, Structure s, int i, ref Ride r, float scoop)
    {
        var p = _d.Plough; var d = KindOf(s); ref var b = ref _b[i]; var at = new Vector2(b.X + MathF.Sin(r.AimX) * r.TurnTo, b.Z + MathF.Cos(r.AimX) * r.TurnTo); r.Shells = 0;
        if (s.Long > 0 && s.Built < 1 && OwnStretch(q, s) is var k and >= 0)
        {
            var f = StretchFront(s, k, out var way); var per = LinePer(s, k); // v0310-strip: a strip's pieces by their earth
            if (d.Does == Purpose.Trench)
            {
                var got = PloughDig(s, k, scoop * p.LineTeams / per); if (got > 0) { var mid = f + way * got / 2; var heap = LinePoint(s, mid, SpoilSide(s) * SpoilOut()); r.Shells = 1; r.LastX = heap.X; r.LastZ = heap.Y; r.Left = s.Number; r.Cool = mid; }
            }
            else { r.Shells = 2; r.Left = s.Number; r.Cool = scoop * p.BuildTeams / per; var on = LinePoint(s, f + way * MathF.Min(1, StretchLong(s, k) / 2), 0); r.LastX = on.X; r.LastZ = on.Y; } // a bank: heaped at the dump
        }
        else if (s.Built < 1) s.Machine += scoop * p.BuildTeams; else MendBy(s, scoop * p.BuildTeams);
        _h.Add(new Happening(HappeningKind.Plough, 0, b.Id, r.Ranged != 0 ? 1 : 0, 1, at.X, at.Y, 0, new Vector3(MathF.Sin(r.AimX), 0, MathF.Cos(r.AimX)), r.Ranged != 0 ? 1.2f : 0.8f));
    }

    /// <summary>The dump: spoil on its heap (and that piece of the line's spoil bank), or a bank line's earth heaped on it; dust only when the bucket is empty.</summary>
    private void PloughDump(int i, ref Ride r, float scoop)
    {
        ref var b = ref _b[i]; var sp = _d.Plough.Spoil; float radius = sp is { Length: >= 3 } ? MathF.Max(0.2f, sp[1]) : 1.2f, high = sp is { Length: >= 3 } ? MathF.Max(0, sp[2]) : 0.45f;
        var at = new Vector2(b.X + MathF.Sin(r.AimZ) * r.TurnTo, b.Z + MathF.Cos(r.AimZ) * r.TurnTo); var earth = false;
        if (r.Shells == 1 && Find(r.Left) is { Ruin: false } line)
        {
            at = new Vector2(r.LastX, r.LastZ); var other = LinePoint(line, r.Cool, -SpoilSide(line) * SpoilOut()); // the same place on the other side, where no spoil goes: the ground as it was, parapet and all
            var up = Math.Clamp(_d.Plough.SpoilBank - (_g.Walk(at.X, at.Y) - _g.Walk(other.X, other.Y)), 0, high); // heaps on the same place pile up to plough.spoilBank, no higher
            if (up > 0.02f) { GroundMound(at.X, at.Y, radius, up, b.Side); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Mound, at.X, at.Y, up, new Vector3(0, up, 0), radius)); /* Earth.Apply reads the height from From.Y */ }
            SpoilBank(line, r.Cool); earth = true;
        }
        else if (r.Shells == 2 && Find(r.Left) is { Ruin: false, Long: > 0, Built: < 1 } bank)
        {
            Pieces(bank); at = new Vector2(r.LastX, r.LastZ); PloughDig(bank, StretchOfMetre(bank, Metre(bank, r.LastX, r.LastZ)), r.Cool); earth = true;
        }
        r.Shells = 0; _h.Add(new Happening(HappeningKind.Plough, 0, b.Id, earth ? 0 : 1, 2, at.X, at.Y, 2.2f, default, radius));
    }

    /// <summary>The side of line s toward our base (the ship): +1 its right, -1 its left (LinePoint's aside). The spoil goes there (the owner: at the back, toward base).</summary>
    private float SpoilSide(Structure s) { var dir = Along(s); var right = new Vector2(dir.Y, -dir.X); var home = new Vector2(_w!.Ship.X - s.X, _w.Ship.Z - s.Z); return Vector2.Dot(right, home) >= 0 ? 1 : -1; }
    /// <summary>Metres from the line to the middle of the spoil heap (plough.spoil[0]).</summary>
    private float SpoilOut() => _d.Plough.Spoil is { Length: >= 3 } sp ? MathF.Max(0.5f, sp[0]) : 2.4f;
}
