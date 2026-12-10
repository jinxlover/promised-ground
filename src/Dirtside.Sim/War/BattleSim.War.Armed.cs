using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 5, item 20 (Z5 item 20; the sower track owns this file): THE SOWER, an unguided multiple-rocket truck, our own design. It replaces Build 3's gun truck outright (the owner:
// "literally transformed"): the same recipe key gun_truck at the gun works, shown "Sower", behind Rocketry. Why it exists (GAME_BIBLE): bug crowds mass out of rifle reach and the pits
// are fixed and slow. Its shape: many cheap rockets on one light truck, fired in seconds, which then drives off. Its price: it can't hit a point, it reloads only at a supply depot or
// the repair depot, its dust and howl give it away, and its fire burns our men as readily as bugs.
// It is a squad (Trade.Armed, crews.sower people taken from idle workers) riding one truck place for good (Ride.Armed), body kind "truck" marked by Body.Shell = SowerShell (the picture
// draws the rack by it). THE RACK FIRES OVER THE CAB (the owner): it faces forward and turns only rocketTruck.traverseMost either way, so the truck itself turns to face the target.
// Before firing it stops and puts its legs down (settle s); legs up (unsettle s) before it can drive. Rockets ripple out one every `ripple` s; each lands at a random point in an oval
// round the laid point, long along the flight (spreadLong x spreadWide of the distance), flies through RocketPath with the salvo motor (BattleSim.Rockets.cs), bursts through Blast
// (SalvoRocket) and leaves a fire that burns bugs and our men alike (BattleSim.Fires.cs). The back-blast goes out behind the truck. Mid-ripple a new aim point is followed at the rack's
// rates, so a salvo can be walked along a line. Left alone and holding it fires at the biggest crowd somebody reported within reach with none of ours near the oval, then scoots and goes
// to reload. A fire mission (G, or the panel's Fire mission: a spot or a line) gives it one salvo; Cease ends it. Hold: it doesn't scoot or drive off to reload; Hold fire: it doesn't fire.
// Ride fields as the Sower uses them (all saved): Armed (it is a Sower); Legs 0 up, 1 going down, 2 down, 3 going up, since CrateAt (a tick), TurnTo the hull's bearing while they are down; StillSince (the tick since the hull
// stood still); RocketsLeft; Rippling (rockets are leaving or about to: men keep out of the back-blast, BattleSim.SelfCare.cs); AimYaw (the rack off the hull, rad) and AimPitch (its
// elevation, rad); Mission with Left rockets still to fire and Ranged fired, from LastX, LastZ walking to AimX, AimZ (the same point for a spot; driven by hand AimX, AimZ is the
// cursor); Cool (seconds until the next rocket may leave, or the next rocket is loaded); Shells 1 while it scoots to LastX, LastZ after a salvo, 2 while it drives to reload.
public sealed partial class BattleSim
{
    /// <summary>The truck body's Shell that marks a Sower (the picture draws the rack by it; C0: the variant mark is Body.Shell).</summary>
    internal const byte SowerShell = 1;
    /// <summary>Where the rack's pivot stands on the truck: metres up from the ground and behind the truck's middle (the stand-in's; the model's sidecar gives the same).</summary>
    internal const float RackUp = 2.9f, RackBack = 0.8f;
    private const string SowerReady = "Ready", SowerSettling = "Settling", SowerLegsUp = "Legs up: Space sets them down", SowerRaising = "Raising the legs", SowerTurn = "Turn the truck",
        SowerLaying = "Laying the rack", SowerLoading = "Loading", SowerEmpty = "Out of rockets", SowerTooNear = "Too near", SowerTooFar = "Too far",
        SowerMoving = "Stop to fire", SowerNoCrew = "Nobody left to fire it", SowerGunOut = "Gun out", SowerHoldFire = "Hold fire is on", SowerNoSmoke = "No smoke rockets",
        SowerFiringWord = "Firing", SowerReloading = "Reloading", SowerDriving = "Driving", SowerHolding = "Holding", SowerFetching = "Fetching rockets", SowerScooting = "Moving off after firing",
        SowerNoStore = "Out of rockets, none near", SowerStopFirst = "Stop first";
    private static readonly string NoTruckFits = $"Most vehicles: {TruckSlots} of {TruckSlots}";
    /// <summary>The last "most Sowers" sentence and the two numbers it was made from, so the works says it without making a new one each time.</summary>
    [Save.Made("words made from numbers when asked")] private string _armedWhy = ""; [Save.Made("words made from numbers when asked")] private int _armedWhyOf = -1;

    private int ArmedCount() { var n = 0; foreach (var r in _w!.Rides) if (r.Armed && r.Lift != Lift.None) n++; return n; }
    /// <summary>The truck place that <see cref="RaiseHand"/> fills next (nobody alive in it, as <see cref="NextTruck"/>), or -1. Build 5 (C11, vehicles-wire): a destroyed truck leaves a wreck
    /// object, not its body, so a wreck never keeps a place; an Ox or howitzer tank lying dead gives its place up too (RaiseHand takes the body away).</summary>
    private int FreeTruck() => NextTruck();

    /// <summary>v0.1.5: where a vehicle made at a works comes out: <paramref name="off"/> metres in front of it, or beside that spot, a vehicle's width at a time, while one of ours
    /// still stands there (one made before that has not moved off yet). Before, the next one came out on top of the last, and the two were locked together for good.</summary>
    private (float X, float Z) ExitOf(Structure s, float off)
    {
        const float apart = 7; float fx = MathF.Sin(s.Yaw), fz = MathF.Cos(s.Yaw), x0 = s.X + fx * off, z0 = s.Z + fz * off; var first = FirstTruck;
        for (var k = 0; k < 9; k++)
        {
            var side = (k + 1) / 2 * (k % 2 == 1 ? apart : -apart); float x = x0 + fz * side, z = z0 - fx * side; var free = true;
            for (var t = 0; t < TruckSlots && free; t++) { ref readonly var v = ref _b[first + t]; free = v.Act == Act.Dead || (v.X - x) * (v.X - x) + (v.Z - z) * (v.Z - z) >= (apart - 1) * (apart - 1); }
            if (free) return (x, z);
        }
        return (x0, z0); // a works ringed with vehicles: as before
    }

    /// <summary>"" or why the gun works can't begin another Sower: the limit (rocketTruck.most), the squads, the trucks. One thread.</summary>
    private string ArmedWhyNot()
    {
        var n = ArmedCount(); var most = _d.RocketTruck.Most; if (n >= most) { if (_armedWhyOf != n * 1000 + most || _armedWhy.Length == 0) { _armedWhyOf = n * 1000 + most; _armedWhy = $"Most Sowers: {n} of {most}"; } return _armedWhy; }
        var room = false; for (var k = 0; k < Infantry && !room; k++) room = _squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count); if (!room) return "No room for more squads";
        return FreeTruck() < 0 ? NoTruckFits : "";
    }

    /// <summary>The gun works has finished one: the Sower and its crew (from idle workers) stand in front of it, get on, and go to its meeting point. It comes loaded. No room: the price
    /// goes back into the works' own store, where it was taken from. One thread.</summary>
    private void RaiseArmed(Structure s)
    {
        var w = _w!; var a = _d.RocketTruck; var r = _d.Recipes[s.Recipe]; var crew = r.Pop;
        void Back(string why) { for (var g = 1; g < WarState.Goods; g++) { s.Has[g] += r.Cost[(Good)g]; w.Out[(int)s.Side, g] -= r.Cost[(Good)g]; } s.Why = why; }
        if (ArmedWhyNot() is { Length: > 0 } why) { Back(why); return; }
        if (!TakePeople(crew, out var few)) { Back(few); return; } // v0.1.2 (economy W1): its crew needs room under the population cap (Crews.cs)
        var (x, z) = ExitOf(s, KindOf(s).HalfDeep + 9); var t = FreeTruck(); var k = RaiseSquad(Trade.Armed, Math.Clamp(a.Crew, 1, _d.Squads.Size), x, z);
        if (k < 0 || t < 0 || !RaiseHand(Trade.Trucks, x, z)) { Back("No room for another Sower"); return; } // ArmedWhyNot saw room for both: not expected
        var truck = FirstTruck + t; ref var b = ref _b[truck]; b.Hp = b.Full = a.Health; b.Yaw = b.AimYaw = s.Yaw; b.AimPitch = a.FireLeast; b.Shell = SowerShell; var q = _squads[k]; q.Truck = truck;
        w.Rides[t] = new Ride { Lift = Lift.Driving, Squad = k, Since = _tick, Armed = true, CrateAt = _tick, StillSince = _tick, RocketsLeft = Math.Max(0, a.Rockets), AimYaw = 0, AimPitch = a.FireLeast, LastX = float.NaN, LastZ = float.NaN };
        _task[truck] = new Task { Duty = Duty.Hold, X = x, Z = z, Node = -1, Other = -1 };
        for (var i = q.First; i < q.First + q.Count; i++) { ref var m = ref _b[i]; m.Grenades = 0; m.Yaw = m.AimYaw = s.Yaw; } // they get on in the next half second (Armed): the truck isn't in this tick's table yet
        float rx = s.RallyX - x, rz = s.RallyZ - z; if (s.RallyOn >= 0 || rx * rx + rz * rz > 20 * 20) Muster(q, s); // the works' meeting point, as the ship's (BattleSim.War.Build.cs)
    }

    /// <summary>Twice a second, one thread (from <see cref="StepRides"/>): the crew get on; it drives where its squad is told, turns to face a fire mission's target, scoots after a salvo,
    /// drives to reload, and left alone chooses a crowd to fire at. Legs and rack, firing and loading go every tick (<see cref="StepSowers"/>).</summary>
    private void Armed(int t, Squad q)
    {
        var w = _w!; var a = _d.RocketTruck; ref var r = ref w.Rides[t]; var truck = FirstTruck + t; ref var b = ref _b[truck];
        var tipped = Tipped(truck); // v031-melee (plan 07 A.8): rolled over: its crew wait off it, and it neither drives nor fires until it is righted
        for (var i = q.First; i < q.First + q.Count && !tipped; i++) { ref var m = ref _b[i]; if (!m.Able || m.Broken || m.Riding || m.Killer != 0 || m.KnockUntil != 0 || m.Air > 0 || m.VY != 0) continue; float mx = m.X - b.X, mz = m.Z - b.Z; if (mx * mx + mz * mz > 15 * 15) continue; m.Riding = true; m.Carrier = truck; Do(ref m, Act.Ride); }
        if (q.Able == 0) { Out(t); Kill(truck, Vector3.Zero, 0, 0); return; } // v0.1.1 (item 3): nobody left to man it: a wreck, as the howitzer tank
        if (tipped) { r.Mission = r.Rippling = false; Stand(truck, ref b); return; }
        if (Steered(truck)) { r.Shells = 0; return; } // the hands drive it (BattleSim.Steer.cs)
        var going = q.Order is Order.Reinforce or Order.Counter or Order.FallBack; float dx = q.GoX - b.X, dz = q.GoZ - b.Z, left = MathF.Sqrt(dx * dx + dz * dz);
        if (going && left < 8) { q.Order = Order.Hold; q.Since = _tick; going = false; }
        if (going && q.Order == Order.Counter && !r.Mission && !r.Holding && !q.HoldFire && r.RocketsLeft > 0 && ArmourGun(truck - FirstTruck) && (_tick / 10 + t) % 4 == 0) SowerChooses(truck, ref r); // v0.1.2 (armour W4, B13 gap 5): attacking, it stops to fire on the way
        if (going && !r.Holding && !(q.Order == Order.Counter && r.Mission)) { r.Mission = r.Rippling = false; r.Shells = 0; Drive(t, ref r, ref b, q.GoX, q.GoZ); return; } // told to move: it goes, whatever it was doing (v0.3.2: a Hold given on the way stops it; a move order ends the Hold, SowerOrder)
        if (r.Holding && !r.Mission) { SowerHolds(t, truck, ref r, ref b); return; } // v0.3.2 (v032-guns, G04): laid on a Hold line, it waits for a bug to cross (BattleSim.War.Guns032.cs)
        if (r.Mission)
        {
            var (x, z) = WalkPoint(r); var why = SowerWhy(truck, x, z);
            if (ReferenceEquals(why, SowerTooNear) || ReferenceEquals(why, SowerTooFar) || ReferenceEquals(why, SowerEmpty) || ReferenceEquals(why, SowerNoCrew) || ReferenceEquals(why, SowerGunOut)) { r.Mission = r.Rippling = false; Stand(truck, ref b); return; } // it can't: the order is over
            if (ReferenceEquals(why, SowerTurn))
            {
                if (r.Ranged > 0) { Salvoed(truck, ref r); return; } // a walked line that bends out past the rack's turn: the salvo ends there
                if (r.Legs != 0) { Drive(t, ref r, ref b, b.X, b.Z); return; } Stand(truck, ref b); FaceTo(truck, x, z, a.TraverseMost * 0.5f); return; // it fires over the cab: the truck turns to face it (v0.1.2, drive W3: a real turn where it stands, Drive.cs Facing)
            }
            Stand(truck, ref b); return; // stopped: StepSowers puts the legs down, lays the rack and ripples
        }
        if (r.Shells == 1) // shoot and scoot: away from where it fired, then it is free again
        {
            if (q.Holds || !float.IsFinite(r.LastX + r.LastZ)) { r.Shells = 0; Stand(truck, ref b); return; } // Hold means hold: it stays where it fired
            float sx = r.LastX - b.X, sz = r.LastZ - b.Z; if (sx * sx + sz * sz < 8 * 8) { r.Shells = 0; Stand(truck, ref b); return; } Drive(t, ref r, ref b, r.LastX, r.LastZ); return;
        }
        if (r.RocketsLeft * 2 < a.Rockets && !q.Holds) // under half: to a supply depot or the repair depot with rockets (and nowhere else)
        {
            var reach = _d.RepairDepot.Reach; if (RocketsNear(b.X, b.Z, reach - 3) is not null) { r.Shells = 0; Stand(truck, ref b); return; } // beside one: StepSowers loads it rocket by rocket
            if (RocketsNear(b.X, b.Z, _d.Supply.Fetch) is { } store) { r.Shells = 2; var k = KindOf(store); var by = MathF.Max(k.HalfWide, k.HalfDeep) + reach * 0.5f; float ex = b.X - store.X, ez = b.Z - store.Z, el = MathF.Max(0.1f, MathF.Sqrt(ex * ex + ez * ez)); Drive(t, ref r, ref b, store.X + ex / el * by, store.Z + ez / el * by); return; }
        }
        r.Shells = 0; Stand(truck, ref b); if (!q.HoldFire && q.Aide == 0 && r.RocketsLeft > 0 && r.Legs != 3 && (_tick / 10 + t) % 4 == 0) SowerChooses(truck, ref r); // left alone: every two seconds it looks for a crowd
    }

    /// <summary>The truck drives to X, Z: first its legs come up (it stands until they are), then it goes, by the ways when it is far.</summary>
    private void Drive(int t, ref Ride r, ref Body b, float x, float z)
    {
        var truck = FirstTruck + t; if (r.Legs != 0) { if (r.Legs is 1 or 2) { r.Legs = 3; r.CrateAt = _tick; } Stand(truck, ref b); return; }
        float dx = x - b.X, dz = z - b.Z; _task[truck] = new Task { Duty = Duty.Go, X = x, Z = z, Node = -1, Other = -1, Way = dx * dx + dz * dz < 60 * 60 ? 0 : 1 + _w!.Ways.Ask(x, z, _tick, b.X, b.Z) };
    }

    /// <summary>Left alone and holding: the biggest crowd any squad has reported within its reach, with none of ours near where its oval would fall, gets one full salvo. v0.1.6 (item 4): the biggest once our guns already on it are counted (Shared).</summary>
    private void SowerChooses(int truck, ref Ride r)
    {
        ref var b = ref _b[truck]; var a = _d.RocketTruck; var best = 0f; var crowd = 0; float bx = 0, bz = 0; var held = _squads[r.Squad].Holds; var self = truck - FirstTruck; // Hold means hold: it fires only where the rack already looks, never turning the truck
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; for (var n = 0; n < q.ToldN; n++)
            {
                var s = q.Told[n]; if (s.Bodies <= best || s.Bodies < a.AiCrowd) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < a.Least || d > a.Reach) continue;
                if (held && MathF.Abs(Angle(b.Yaw, MathF.Atan2(dx, dz))) > a.TraverseMost) continue;
                var worth = Shared(s.Bodies, s.X, s.Z, null, null, self); if (worth <= best) continue; // v0.1.6 (item 4): shared out with our other guns
                if (PeopleNear(s.X, s.Z, a.DangerClose + a.SpreadLong * d) > 0) continue; /* v0.3.1 (v031-infantry, plan 05 Q16): our wounded too */ best = worth; crowd = s.Bodies; bx = s.X; bz = s.Z;
            }
        }
        if (best <= 0) return; r.Mission = true; r.AimX = r.LastX = bx; r.AimZ = r.LastZ = bz; r.Left = Math.Max(1, a.Rockets); r.Ranged = 0; r.Shells = 0;
        Log(b.Id, false, Side.Humans, Choice.FireForEffect, Why.Nearest, bx, bz, crowd);
    }

    /// <summary>Where the salvo aims now: along the line from LastX, LastZ to AimX, AimZ, by the share of the mission's rockets already fired (a spot: both ends are the same).</summary>
    private static (float X, float Z) WalkPoint(in Ride r)
    {
        if (!float.IsFinite(r.LastX + r.LastZ)) return (r.AimX, r.AimZ); var all = r.Ranged + r.Left; var s = all <= 1 ? 0.5f : Math.Clamp(r.Ranged / (float)(all - 1), 0, 1);
        return (r.LastX + (r.AimX - r.LastX) * s, r.LastZ + (r.AimZ - r.LastZ) * s);
    }

    /// <summary>The rack's pivot in the world for the truck body b.</summary>
    private Vector3 RackAt(in Body b) => new(b.X - MathF.Sin(b.Yaw) * RackBack, _g.Walk(b.X, b.Z) + RackUp, b.Z - MathF.Cos(b.Yaw) * RackBack);

    /// <summary>Whether the legs of the Sower driven by hand keep it from moving (BattleSim.Steer.cs Driven).</summary>
    private bool SowerLegsHeld(int truck) => _w is not null && (uint)(truck - FirstTruck) < TruckSlots && _w.Rides[truck - FirstTruck] is { Armed: true, Legs: not 0 };

    /// <summary>Every tick, one thread (from <see cref="StepRides"/>, before anybody moves): stillness, the legs, the rack laid toward the aim, the ripple and loading.</summary>
    private void StepSowers()
    {
        var w = _w!; var first = FirstTruck; var a = _d.RocketTruck; var motor = SalvoMotor;
        for (var t = 0; t < TruckSlots; t++)
        {
            ref var r = ref w.Rides[t]; if (!r.Armed || r.Lift == Lift.None) continue; var i = first + t; ref var b = ref _b[i]; if (!b.Able) continue; if (Tipped(i)) { r.Rippling = false; continue; } // v031-melee: on its side, its rack waits
            if (!float.IsFinite(r.AimYaw)) r.AimYaw = 0; if (!float.IsFinite(r.AimPitch)) r.AimPitch = a.FireLeast;
            if (r.Legs != 0 && float.IsFinite(r.TurnTo)) { b.Yaw = r.TurnTo; b.VX = b.VZ = 0; } // its legs are on the ground: nothing shoves or turns it
            var moving = b.VX * b.VX + b.VZ * b.VZ > 0.04f; if (moving) r.StillSince = _tick; r.Cool = MathF.Max(0, r.Cool - Dt);
            var since = (_tick - r.CrateAt) * Dt; if (r.Legs == 1 && since >= a.Settle) r.Legs = 2; else if (r.Legs == 3 && since >= a.Unsettle) r.Legs = 0;
            var steered = Steered(i); var trigger = steered ? (_steerHeld & SteerKeys.Fire) != 0 : r.Mission;
            float x = float.NaN, z = float.NaN; if (steered) { x = r.AimX; z = r.AimZ; } else if (r.Mission || r.Holding) (x, z) = WalkPoint(r); // v0.3.2 (v032-guns): a Hold's rack is laid on its spot, waiting
            // The rack: toward the aim at its rates (within traverseMost of straight ahead, at least fireLeast up); with nothing to aim at and the legs up, back to rest.
            float wantYaw = 0, wantPitch = a.FireLeast; var rack = RackAt(b);
            if (float.IsFinite(x + z)) { float dx = x - rack.X, dz = z - rack.Z, d = MathF.Sqrt(dx * dx + dz * dz); wantYaw = Math.Clamp(Angle(b.Yaw, MathF.Atan2(dx, dz)), -a.TraverseMost, a.TraverseMost); wantPitch = RocketPath.Elevation(motor, d, _g.Walk(x, z) - rack.Y, a.FireLeast, 1.2f); }
            else if (r.Legs != 0) { wantYaw = r.AimYaw; wantPitch = r.AimPitch; }
            var turn = TankTraverse(r, a.Traverse, _d.Crews.Sower) * ArmourTurn(t) * Dt; /* v0.1.2 (armour W4): its rack mount and gunner */ /* v0.1.2 (B1 2.9, the owner q4: every crewed gun): the rack turns slower short of crew */ r.AimYaw += Math.Clamp(wantYaw - r.AimYaw, -turn, turn); r.AimPitch += Math.Clamp(wantPitch - r.AimPitch, -a.ElevateRate * Dt, a.ElevateRate * Dt); b.AimYaw = b.Yaw + r.AimYaw; b.AimPitch = r.AimPitch;
            // Left alone with a mission, stopped and facing it: the legs go down.
            if (!steered && (r.Mission || r.Holding) && r.Legs == 0 && !moving && _task[i].Duty == Duty.Hold && float.IsFinite(x + z) && MathF.Abs(Angle(b.Yaw, MathF.Atan2(x - b.X, z - b.Z))) <= a.TraverseMost) { r.Legs = 1; r.CrateAt = _tick; r.TurnTo = b.Yaw; }
            r.Rippling = trigger && r.Legs is 1 or 2 && r.RocketsLeft > 0 && (steered || !_squads[r.Squad].HoldFire); // about to fire or firing: our men keep out from behind it (BattleSim.SelfCare.cs)
            if (trigger && float.IsFinite(x + z))
            {
                var why = SowerWhy(i, x, z); if (steered) _steerWord = why;
                if (why.Length == 0) FireSowerRocket(i, ref r, x, z);
                if (!steered && r.Mission && (r.Left <= 0 || r.RocketsLeft <= 0)) Salvoed(i, ref r); // the salvo is over
                continue;
            }
            // Loading: stopped beside a supply depot or the repair depot that has rockets, one at a time (rocketTruck.reload for a full load).
            if (r.RocketsLeft < a.Rockets && !moving && r.Cool <= 0.001f && TakeRockets(b.X, b.Z, 1) == 1) { r.RocketsLeft++; r.Cool = a.Reload / MathF.Max(1, a.Rockets) * ArmourReload(t); RefillSmoke(t); } // v0.1.2 (armour W4): no loader, a hit launcher: slower; its smoke filled
        }
    }

    /// <summary>The salvo is over: left alone it lifts its legs and moves off (shoot and scoot), unless told Hold.</summary>
    private void Salvoed(int i, ref Ride r)
    {
        r.Mission = r.Rippling = false; r.Left = 0; var q = _squads[r.Squad]; if (q.Holds) return; ref var b = ref _b[i]; var a = _d.RocketTruck; if (a.Scoot <= 0) return;
        float fx = MathF.Sin(b.Yaw), fz = MathF.Cos(b.Yaw); var side = (r.Squad & 1) == 0 ? 1 : -1; var edge = _g.Half - 20;
        r.LastX = Math.Clamp(b.X + (-fx * 0.6f + fz * 0.8f * side) * a.Scoot, -edge, edge); r.LastZ = Math.Clamp(b.Z + (-fz * 0.6f - fx * 0.8f * side) * a.Scoot, -edge, edge); r.Shells = 1;
        if (r.Legs is 1 or 2) { r.Legs = 3; r.CrateAt = _tick; }
    }

    /// <summary>"" when the Sower (truck body i) can fire a rocket at X, Z now; else why not, in a few words.</summary>
    private string SowerWhy(int i, float x, float z)
    {
        if (_w is null || i < FirstTruck || i >= FirstTruck + TruckSlots) return SowerNoCrew; ref readonly var r = ref _w.Rides[i - FirstTruck]; ref var b = ref _b[i]; var a = _d.RocketTruck;
        if (!r.Armed || r.Lift == Lift.None || !b.Able || _squads[r.Squad].Able == 0) return SowerNoCrew; if (r.RocketsLeft <= 0) return SowerEmpty; var steered = Steered(i); if (!ArmourGun(i - FirstTruck)) return SowerGunOut; // v0.1.2 (armour W4)
        if (!steered && _squads[r.Squad].HoldFire) return SowerHoldFire;
        float dx = x - b.X, dz = z - b.Z, d2 = dx * dx + dz * dz; if (d2 < a.Least * a.Least) return SowerTooNear; if (d2 > a.Reach * a.Reach) return SowerTooFar;
        if (MathF.Abs(Angle(b.Yaw, MathF.Atan2(dx, dz))) > a.TraverseMost + 0.02f) return SowerTurn;
        if (b.VX * b.VX + b.VZ * b.VZ > 0.04f) return SowerMoving;
        if (r.Legs != 2) return r.Legs == 1 ? SowerSettling : r.Legs == 3 ? SowerRaising : steered ? SowerLegsUp : SowerSettling;
        if (r.Ranged == 0) // the first rocket waits for the rack to be laid; later ones walk with it
        {
            var rack = RackAt(b); float rx = x - rack.X, rz = z - rack.Z; var want = RocketPath.Elevation(SalvoMotor, MathF.Sqrt(rx * rx + rz * rz), _g.Walk(x, z) - rack.Y, a.FireLeast, 1.2f);
            var yaw = Math.Clamp(Angle(b.Yaw, MathF.Atan2(rx, rz)), -a.TraverseMost, a.TraverseMost); if (MathF.Abs(yaw - r.AimYaw) > 0.004f || MathF.Abs(want - r.AimPitch) > 0.002f) return SowerLaying;
        }
        if (r.Cool > 0.001f) return SowerLoading; return ""; // (a little slack: a quarter second is five ticks, not six)
    }

    /// <summary>Where the rack lays its rockets now: along the rack's bearing, as far as its elevation carries them (to the ground at the aim point's height). Also the flight's seconds.</summary>
    private (float X, float Z, float D, float Flight) Laid(in Body b, in Ride r, float aimX, float aimZ)
    {
        var a = _d.RocketTruck; var m = SalvoMotor; var rack = RackAt(b); var rise = float.IsFinite(aimX + aimZ) ? _g.Walk(aimX, aimZ) - rack.Y : -RackUp; var pitch = float.IsFinite(r.AimPitch) ? r.AimPitch : a.FireLeast;
        var d = RocketPath.Range(m, pitch, rise, a.Reach * 1.5f); var yaw = b.Yaw + (float.IsFinite(r.AimYaw) ? r.AimYaw : 0); var edge = _g.Half - 2;
        return (Math.Clamp(rack.X + MathF.Sin(yaw) * d, -edge, edge), Math.Clamp(rack.Z + MathF.Cos(yaw) * d, -edge, edge), d, m.TimeTo(d / MathF.Max(0.2f, MathF.Cos(pitch))));
    }

    /// <summary>One rocket off the rack (<see cref="SowerWhy"/> said yes): it lands at a random point in the oval round the laid point, long along the flight. One thread.</summary>
    private void FireSowerRocket(int i, ref Ride r, float x, float z)
    {
        ref var b = ref _b[i]; var a = _d.RocketTruck; var m = SalvoMotor; var rack = RackAt(b); var laid = Laid(b, r, x, z);
        float fx = laid.X - rack.X, fz = laid.Z - rack.Z, fl = MathF.Max(0.1f, MathF.Sqrt(fx * fx + fz * fz)); fx /= fl; fz /= fl;
        var u = MathF.Sqrt(_dice.Unit()); var th = _dice.Unit() * MathF.Tau; float along = u * MathF.Cos(th) * a.SpreadLong * laid.D, across = u * MathF.Sin(th) * a.SpreadWide * laid.D; var edge = _g.Half - 2;
        float px = Math.Clamp(laid.X + fx * along + fz * across, -edge, edge), pz = Math.Clamp(laid.Z + fz * along - fx * across, -edge, edge), dx = px - rack.X, dz = pz - rack.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        var pitch = RocketPath.Elevation(m, d, _g.Walk(px, pz) - rack.Y, 0, 1.3f); var dir = RocketPath.Along(MathF.Atan2(dx, dz), pitch);
        r.RocketsLeft--; r.Ranged++; if (r.Mission) r.Left--; r.Cool = MathF.Max(0.02f, a.Ripple); b.ActTime = 0;
        FireSalvo(i, rack, dir, _squads[r.Squad].Lookout);
        if (r.Ranged == 1 || r.Ranged % 8 == 0) Log(b.Id, false, Side.Humans, Choice.FireForEffect, Steered(i) || r.Mission && r.Left > 0 ? Why.Ordered : Why.Nearest, x, z, 1);
    }

    /// <summary>What the picture needs of a Sower's truck (body i): rockets in the rack and how far down its legs are (BodyView.Rockets, Legs). One thread (Show).</summary>
    private void SowerView(int i, ref BodyView v)
    {
        var t = i - FirstTruck; if ((uint)t >= TruckSlots) return; ref readonly var r = ref _w!.Rides[t]; if (!r.Armed) return; var a = _d.RocketTruck; var since = (_tick - r.CrateAt) * Dt;
        v.Rockets = (byte)Math.Clamp(r.RocketsLeft, 0, 255); var down = r.Legs switch { 1 => since / MathF.Max(0.05f, a.Settle), 2 => 1f, 3 => 1 - since / MathF.Max(0.05f, a.Unsettle), _ => 0f };
        v.Legs = (byte)(Math.Clamp(down, 0, 1) * 255);
    }

    /// <summary>The Sower's panel and aim marks (direct control): rockets in the rack, the legs, the rack, the laid point and its oval, the flight, the word.</summary>
    private SteerNow SowerNow(int i, string why)
    {
        ref var b = ref _b[i]; var a = _d.RocketTruck; ref readonly var r = ref _w!.Rides[i - FirstTruck]; var laid = Laid(b, r, r.AimX, r.AimZ); float dx = r.AimX - b.X, dz = r.AimZ - b.Z;
        var reloading = r.RocketsLeft < a.Rockets && !r.Rippling && RocketsNear(b.X, b.Z, _d.RepairDepot.Reach) is not null;
        var word = why.Length == 0 ? SowerReady : why; if (reloading && (why.Length == 0 || ReferenceEquals(why, SowerEmpty) || ReferenceEquals(why, SowerLoading))) word = SowerReloading; else if (r.RocketsLeft == 0 && ReferenceEquals(why, SowerEmpty)) word = SowerNoStore;
        return new SteerNow(b.Id, true, "", Reload: reloading ? r.RocketsLeft / (float)Math.Max(1, a.Rockets) : 0, HullYaw: b.Yaw, TurretYaw: b.Yaw + r.AimYaw, TurretPitch: r.AimPitch,
            Speed: MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ), Settled: r.Legs == 2, Least: a.Least, Reach: a.Reach, LandX: laid.X, LandZ: laid.Z, Flight: laid.Flight,
            OnBearing: MathF.Abs(Angle(b.Yaw, MathF.Atan2(dx, dz))) <= a.TraverseMost, Word: word, Rockets: r.RocketsLeft, Legs: r.Legs, RackPitch: r.AimPitch,
            SpreadLong: a.SpreadLong * laid.D, SpreadWide: a.SpreadWide * laid.D, Rippling: r.Rippling);
    }

    /// <summary>The Sower driven by hand (BattleSim.Steer.cs VehicleHands): the aim point from the hands, Space puts the legs down or up. Held left ripples (<see cref="StepSowers"/>).</summary>
    private void SowerHands(int i)
    {
        ref var r = ref _w!.Rides[i - FirstTruck]; ref var b = ref _b[i]; r.Mission = false; r.Shells = 0; r.AimX = _steer.AimX; r.AimZ = _steer.AimZ;
        if ((_steerPressed & SteerKeys.Legs) != 0)
        {
            if (r.Legs is 0 && b.VX * b.VX + b.VZ * b.VZ > 0.04f) { _steerWord = SowerStopFirst; return; }
            if (r.Legs == 0) r.TurnTo = b.Yaw; r.Legs = r.Legs is 0 or 3 ? (byte)1 : (byte)3; r.CrateAt = _tick;
        }
        if ((_steerHeld & SteerKeys.Fire) == 0) { _steerWord = SowerWhy(i, r.AimX, r.AimZ); if (ReferenceEquals(_steerWord, SowerLoading)) _steerWord = ""; r.Ranged = 0; } // let go: the next press lays the rack again first
    }

    /// <summary>What a Sower is doing, for the strip of squads.</summary>
    private string Driving(Squad q)
    {
        if (q.Truck < 0 || _w is null) return "Lost"; ref readonly var r = ref _w.Rides[q.Truck - FirstTruck]; if (!r.Armed) return "Lost"; var i = q.Truck;
        if (r.Mission) { var (x, z) = WalkPoint(r); var why = SowerWhy(i, x, z); return why.Length == 0 || ReferenceEquals(why, SowerLoading) ? SowerFiringWord : why; }
        if (r.Holding) return HoldingLine; /* v0.3.2 (v032-guns) */ if (r.Shells == 1) return SowerScooting; if (r.Shells == 2) return SowerFetching;
        if (r.RocketsLeft < _d.RocketTruck.Rockets && RocketsNear(_b[i].X, _b[i].Z, _d.RepairDepot.Reach) is not null && _b[i].VX * _b[i].VX + _b[i].VZ * _b[i].VZ <= 0.04f) return SowerReloading;
        if (r.RocketsLeft == 0) return SowerNoStore; if (q.Order is Order.Reinforce or Order.Counter or Order.FallBack) return SowerDriving; return SowerHolding;
    }

    /// <summary>The Sower's squad: Fire or Fire mission gives it one salvo on the spot or walked along the drawn line (G's short fire: half a rack), Cease ends it, Smoke it can't.
    /// Anything that moves it ends the mission and goes on as for any squad (false). True: the order was the Sower's.</summary>
    private bool SowerOrder(Squad q, in Told o)
    {
        if (_w is null || q.Truck < 0) return false; ref var r = ref _w.Rides[q.Truck - FirstTruck]; if (!r.Armed) return false; var a = _d.RocketTruck;
        switch (o.Kind)
        {
            case OrderKind.Fire or OrderKind.FireMission:
            {
                if (!float.IsFinite(o.X + o.Z)) return true; var line = float.IsFinite(o.ToX + o.ToZ) && (o.ToX - o.X) * (o.ToX - o.X) + (o.ToZ - o.Z) * (o.ToZ - o.Z) > 4;
                r.Mission = true; r.Holding = false; /* v0.3.2: a fire mission ends a Hold */ r.LastX = o.X; r.LastZ = o.Z; r.AimX = line ? o.ToX : o.X; r.AimZ = line ? o.ToZ : o.Z; r.Ranged = 0; r.Shells = 0;
                r.Left = o.Kind == OrderKind.Fire && o.What == (int)FireSize.Short ? Math.Max(1, a.Rockets / 2) : Math.Max(1, a.Rockets);
                Log(_b[q.Truck].Id, false, Side.Humans, Choice.FireForEffect, Why.Ordered, (o.X + r.AimX) / 2, (o.Z + r.AimZ) / 2, 1); return true;
            }
            case OrderKind.FireHold: SowerHoldOrder(q, ref r, o); return true; // v0.3.2 (v032-guns, G04): its whole rack laid on a spot or a line, waiting (BattleSim.War.Guns032.cs)
            case OrderKind.Smoke: return true; // it carries no smoke rockets (Guess says so)
            case OrderKind.Cease: r.Mission = r.Rippling = r.Holding = false; r.Left = 0; return true;
            case OrderKind.Move or OrderKind.Attack or OrderKind.Back or OrderKind.Stop or OrderKind.Patrol or OrderKind.Follow: r.Mission = r.Rippling = r.Holding = false; r.Left = 0; r.Shells = 0; return false;
            default: return false;
        }
    }

    /// <summary>The Sower's ride for a squad number, or -1 (the truck place).</summary>
    private int SowerOf(int group) => _w is null || (uint)group >= (uint)Infantry || _squads[group] is not { Trade: Trade.Armed, Truck: >= 0 } q || !_w.Rides[q.Truck - FirstTruck].Armed ? -1 : q.Truck - FirstTruck;

    /// <summary>What the player would get from a fire order to a Sower now: seconds until the first rocket lands, its oval, rockets, bugs and ours near.</summary>
    private FireGuess SowerGuess(int t, in Told fire)
    {
        if (fire.Kind == OrderKind.Smoke) return new FireGuess(false, SowerNoSmoke, 0, 0, 0, 0, 0, 0, false, 0, 0);
        if (fire.Kind == OrderKind.FireWalk) return new FireGuess(false, GunPitsOnly, 0, 0, 0, 0, 0, 0, false, 0, 0); // v0.3.2 (v032-guns): its walk is its fire mission's line
        var truck = FirstTruck + t; ref readonly var r = ref _w!.Rides[t]; ref var b = ref _b[truck]; var a = _d.RocketTruck; float x = fire.X, z = fire.Z; var why = SowerWhy(truck, x, z);
        var can = why.Length == 0 || ReferenceEquals(why, SowerTurn) || ReferenceEquals(why, SowerLaying) || ReferenceEquals(why, SowerLoading) || ReferenceEquals(why, SowerSettling) || ReferenceEquals(why, SowerMoving) || ReferenceEquals(why, SowerRaising) || ReferenceEquals(why, SowerHoldFire);
        float dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var flight = SalvoMotor.TimeTo(d * 1.05f); var wait = r.Legs == 2 ? 0 : a.Settle;
        var n = Math.Min(r.RocketsLeft, fire.What == (int)FireSize.Short ? Math.Max(1, a.Rockets / 2) : a.Rockets); var oval = a.SpreadLong * d; var mark = SowerMark(t, fire.X, fire.Z, fire.ToX, fire.ToZ); // v0.1.2 (B8): its oval, or the strip it walks
        return new FireGuess(can, can ? "" : why, wait + flight, oval, n, r.RocketsLeft, Inside(mark, 0, Side.Bugs), Inside(mark, a.DangerClose, Side.Humans), Watched(x, z), a.SpreadLong * d * 2, a.SpreadWide * d * 2, mark, a.DangerClose);
    }

    /// <summary>What a Sower's fire mission has come to: its line (or spot), rockets still to come, the next one in.</summary>
    private FireNow SowerFiring(int t)
    {
        ref readonly var r = ref _w!.Rides[t]; if (!r.Mission) return r.Holding ? SowerHoldNow(t) : default; /* v0.3.2 (v032-guns): laid on a Hold line */ float lx = float.IsFinite(r.LastX) ? r.LastX : r.AimX, lz = float.IsFinite(r.LastZ) ? r.LastZ : r.AimZ;
        return new FireNow(true, false, Watched(r.AimX, r.AimZ), lx, lz, r.AimX, r.AimZ, 0, r.Cool, MathF.Max(0.05f, _d.RocketTruck.Ripple), r.Left, SowerMark(t, lx, lz, r.AimX, r.AimZ));
    }

    /// <summary>v0.1.2 (B8): the Sower's mark for a salvo from X, Z to ToX, ToZ (the same point: a spot). A spot: its oval (rocketTruck spreadLong by spreadWide of the range from the rack,
    /// long along the flight), the hard edge every rocket lands in. A line: the strip the oval walks along, as wide as the oval is long at the farther end (it holds every rocket).</summary>
    private LandMark SowerMark(int t, float x, float z, float toX, float toZ)
    {
        if (!float.IsFinite(x + z)) return default; ref var b = ref _b[FirstTruck + t]; var a = _d.RocketTruck; var rack = RackAt(b); var from = new Vector2(rack.X, rack.Z); Vector2 p = new(x, z), q = float.IsFinite(toX + toZ) ? new Vector2(toX, toZ) : p;
        var line = q - p; var len = line.Length(); var mid = (p + q) / 2;
        if (len <= 2) { var way = p - from; var d = way.Length(); way = d > 0.1f ? way / d : new Vector2(0, 1); return new LandMark(p, way, 2 * a.SpreadWide * d, 2 * a.SpreadLong * d, 0, MarkShape.Oval); }
        var far = MathF.Max(Vector2.Distance(from, p), Vector2.Distance(from, q)); return new LandMark(mid, line / len, 2 * MathF.Max(a.SpreadLong, a.SpreadWide) * far, len, 0, MarkShape.Walk);
    }

    /// <summary>The crew of a vehicle that rides it (BattleSim.Men.cs): on a Sower they only ride (the rockets are the truck's); on the Ox its gunner works its rail gun (BattleSim.War.Tank.cs),
    /// turning his gun by himself and shooting by the soldiers' rules. Many threads: writes only himself and deeds.</summary>
    private void Mans(int i, ref Body b, Squad q, FxList fx)
    {
        if (q.Trade == Trade.Armed || SeatedInside(i)) { RidesAlong(ref b); return; } // v0.1.2 (armour W4): moved over to a seat inside, he works no deck gun
        var aim = b.AimYaw; var act = b.Act; var since = b.ActTime; RidesAlong(ref b); if (!b.Riding) return; b.Yaw = b.AimYaw = aim; if (act is Act.Aim or Act.Fire or Act.Reload) { b.Act = act; b.ActTime = since; } if (b.Down) return;
        b.Cool -= Dt; b.Think -= Dt; if (b.Think <= 0) { b.Think = 0.2f + 0.1f * b.Dice.Unit(); b.Grenades = 0; Look(i, ref b, q, fx); }
        var w = WeaponOf(b); if (b.Reload > 0) { Do(ref b, Act.Reload); b.Reload -= Dt; if (b.Reload <= 0) Loaded(ref b); return; }
        var has = b.Target >= 0 && _s[b.Target].Alive && b.Rounds > 0;
        if (b.Mags > 0 && (b.Rounds == 0 || b.Rounds < w.Magazine * 0.4f && q.Near == 0 && !has)) { b.Reload = w.Reload * b.Dice.Range(0.85f, 1.25f) / b.Skill; fx.Decide(i, false, Choice.Reload, b.Rounds == 0 ? Why.Empty : Why.Quiet, b.X, b.Z); return; }
        if (has) { b.Alert = 2; Shooting(i, ref b, w, q, fx); return; }
        b.Burst = 0; b.Alert -= Dt; if (b.Alert <= 0) Do(ref b, Act.Ride);
    }
}
