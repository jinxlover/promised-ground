using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The howitzer tank (Build 4, item 2; L-direct-control.md 3.4; the steer-rules track owns this file). Mobile artillery: the pits' howitzer on a tracked hull, made at the gun works
// once "Research: howitzer tank" is known (recipe gun_tank, war.json "gunTank"). Why it exists: pits take long to build and stay where the bugs learn they are. Its price: little armour,
// it must stop to fire, shells are dear and it carries few. GAME_BIBLE 8.13.
// It is a squad (Trade.GunTank, war.json gunTank.crew) riding one truck place for good (Ride.GunTank), body kind "howitzer_tank" (supply never takes it). It takes every order a squad
// takes (it drives where it is told), and G: a fire order puts its shells on the spot, salvo by salvo, as the pits do (FireSize). Left alone and holding, it fires by itself at the biggest
// crowd somebody has reported within its reach, as the pits do. Driven by hand (BattleSim.Steer.cs) the turret follows the aim point.
// It fires the pits' shell through the pits' path (Launch, Blast) with the pits' spread: blind unseen, first seen, settled once a watcher has seen one land there. It fires ONLY when stopped
// and settled (gunTank.settle seconds), the turret on the bearing (within a degree), loaded, and the spot between gunTank.least and gunTank.reach; else it refuses and says why.
// Shells: it takes them from a store within supply.fetch when it has room, as the gun truck takes rounds (BattleSim.War.Supply.cs TakeShells). The turret is the hull body's AimYaw.
// Every tick (StepGunTanks, from StepRides, one thread): stillness, turret, loading, firing. Twice a second (GunTank, from StepRides): boarding, driving, shells, choosing a target.
public sealed partial class BattleSim
{
    private const string TankReady = "Ready", TankSettling = "Settling", TankTurning = "Turning", TankLoading = "Loading", TankNoShells = "No shells", TankTooNear = "Too near",
        TankTooFar = "Too far", TankMoving = "Stop to fire", TankNoCrew = "Nobody left to fire it",
        TankGunOut = "Gun out", TankFiring = "Firing", TankNoSmoke = "No smoke shells", TankDriving = "Driving", TankHolding = "Holding", TankFetching = "Fetching shells";
    [Save.Made("words made from numbers when asked")] private string _gunTankWhy = ""; [Save.Made("words made from numbers when asked")] private int _gunTankWhyOf = -1;

    private int GunTankCount() { var n = 0; foreach (var r in _w!.Rides) if (r.GunTank && r.Lift != Lift.None) n++; return n; }

    /// <summary>"" or why the gun works can't begin another howitzer tank: the limit (gunTank.most), the squads, the truck places. One thread; no new words unless the numbers changed.</summary>
    private string GunTankWhyNot()
    {
        var n = GunTankCount(); var most = _d.GunTank.Most; if (n >= most) { if (_gunTankWhyOf != n * 1000 + most || _gunTankWhy.Length == 0) { _gunTankWhyOf = n * 1000 + most; _gunTankWhy = $"Most howitzer tanks: {n} of {most}"; } return _gunTankWhy; }
        var room = false; for (var k = 0; k < Infantry && !room; k++) room = _squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count); if (!room) return "No room for more squads";
        return NextTruck() < 0 ? NoTruckFits : "";
    }

    /// <summary>The gun works has finished one: the tank and its crew stand in front of it, get on, and go to its meeting point. No room: the price goes back into the works' store. One thread.</summary>
    private void RaiseGunTank(Structure s)
    {
        var w = _w!; var g = _d.GunTank; var r = _d.Recipes[s.Recipe];
        void Back(string why) { for (var k = 1; k < WarState.Goods; k++) { s.Has[k] += r.Cost[(Good)k]; w.Out[(int)s.Side, k] -= r.Cost[(Good)k]; } s.Why = why; }
        if (GunTankWhyNot() is { Length: > 0 } why) { Back(why); return; }
        var (x, z) = ExitOf(s, KindOf(s).HalfDeep + 10); var t = NextTruck(); var k = RaiseSquad(Trade.GunTank, Math.Clamp(g.Crew, 1, _d.Squads.Size), x, z);
        if (k < 0 || t < 0 || !RaiseHand(Trade.Trucks, x, z, "howitzer_tank")) { Back("No room for another howitzer tank"); return; } // GunTankWhyNot saw room for both: not expected
        var truck = FirstTruck + t; ref var b = ref _b[truck]; b.Hp = b.Full = g.Health; b.Yaw = b.AimYaw = s.Yaw; var q = _squads[k]; q.Truck = truck; GunTankRoles(q); // v0.1.6 (crews): no rocket tube in a gun's crew
        w.Rides[t] = new Ride { Lift = Lift.Driving, Squad = k, Since = _tick, GunTank = true, CrateAt = _tick, Shells = g.Shells, StillSince = _tick, TurnTo = s.Yaw, LastX = float.NaN, LastZ = float.NaN };
        _task[truck] = new Task { Duty = Duty.Hold, X = x, Z = z, Node = -1, Other = -1 };
        for (var i = q.First; i < q.First + q.Count; i++) { ref var m = ref _b[i]; m.Grenades = 0; m.Yaw = m.AimYaw = s.Yaw; } // they get on in the next half second (GunTank)
        float rx = s.RallyX - x, rz = s.RallyZ - z; if (s.RallyOn >= 0 || rx * rx + rz * rz > 20 * 20) Muster(q, s);
    }

    /// <summary>Twice a second, one thread (from <see cref="StepRides"/>): the crew get on, it fetches shells, drives where its squad is told, stops to fire, and chooses a target by itself.</summary>
    private void GunTank(int t, Squad q)
    {
        var w = _w!; var g = _d.GunTank; ref var r = ref w.Rides[t]; var truck = FirstTruck + t; ref var b = ref _b[truck];
        for (var i = q.First; i < q.First + q.Count; i++) { ref var m = ref _b[i]; if (!m.Able || m.Broken || m.Riding) continue; float mx = m.X - b.X, mz = m.Z - b.Z; if (mx * mx + mz * mz > 15 * 15) continue; m.Riding = true; m.Carrier = truck; Do(ref m, Act.Ride); }
        if (q.Able == 0) { Out(t); Kill(truck, Vector3.Zero, 0, 0); return; } // nobody left to drive it: a wreck
        if (Steered(truck)) return; // the hands drive it
        var going = q.Order is Order.Reinforce or Order.Counter or Order.FallBack; float dx = q.GoX - b.X, dz = q.GoZ - b.Z, left = MathF.Sqrt(dx * dx + dz * dz);
        if (going && left < 8) { q.Order = Order.Hold; q.Since = _tick; going = false; }
        // Shells: room for more and a store within supply.fetch: beside it, it takes what it has room for; holding with nothing to shoot, it drives there.
        if (r.Shells < g.Shells && (_tick - r.CrateAt) * Dt >= g.CrateEvery && Draw(b.X, b.Z, _d.Supply.Fetch, Good.Shells) is { } store)
        {
            float sx = store.X - b.X, sz = store.Z - b.Z; var by = MathF.Max(KindOf(store).HalfWide, KindOf(store).HalfDeep) + 14;
            if (sx * sx + sz * sz <= by * by) { r.Shells += TakeShells(store, g.Shells - r.Shells); r.CrateAt = _tick; RefillSmoke(t); /* v0.1.2 (armour W4) */ }
            else if (!going && !r.Mission && (!r.Holding || r.Shells == 0)) { _task[truck] = new Task { Duty = Duty.Go, X = store.X, Z = store.Z, Node = -1, Other = -1, Way = sx * sx + sz * sz < 60 * 60 ? 0 : 1 + w.Ways.Ask(store.X, store.Z, _tick, b.X, b.Z) }; return; }
        }
        if (going && q.Order == Order.Counter && !r.Mission && !r.Holding && !q.HoldFire && r.Shells > 0 && _tick % 20 == 3) Chooses(truck, ref r); // v0.1.2 (armour W4, B13 gap 5): attacking, it stops to fire on the way
        if (!going || r.Mission || r.Holding) { Stand(truck, ref b); if (r.Holding) GunTankHolds(t, ref r); /* v0.3.2: a Hold stops it where it is, as a fire order does; a move order ends the Hold (GunTankOrder) */ /* v0.3.2 (v032-guns, G04): laid on a Hold line (BattleSim.War.Guns032.cs) */ else if (!going && !r.Mission && !q.HoldFire && r.Shells > 0 && _tick % 20 == 3) Chooses(truck, ref r); return; } // a fire order stops it where it is
        _task[truck] = new Task { Duty = Duty.Go, X = q.GoX, Z = q.GoZ, Node = -1, Other = -1, Way = left < 60 ? 0 : 1 + w.Ways.Ask(q.GoX, q.GoZ, _tick, b.X, b.Z) };
    }

    /// <summary>Left alone and holding: the biggest crowd any squad has reported within its reach, with none of ours near it, gets one shell. v0.1.6 (item 4): the biggest once our guns already on it are counted (Shared).</summary>
    private void Chooses(int truck, ref Ride r)
    {
        ref var b = ref _b[truck]; var g = _d.GunTank; var h = _d.Howitzer; var best = 0f; float bx = 0, bz = 0; var self = truck - FirstTruck;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; for (var n = 0; n < q.ToldN; n++)
            {
                var s = q.Told[n]; if (s.Bodies <= best || s.Bodies < h.SnapCrowd) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < g.Least || d > g.Reach) continue;
                var worth = Shared(s.Bodies, s.X, s.Z, null, null, self); if (worth <= best) continue; // v0.1.6 (item 4): shared out with our other guns
                if (PeopleNear(s.X, s.Z, h.Danger + ShellSure * GunTankLoose(self, r, s.X, s.Z, d)) > 0) continue; /* v0.3.1 (v031-infantry, plan 05 Q16): our wounded too */ /* v0.1.2 (B8): none of ours within the mark's edge and the burst's reach */ best = worth; bx = s.X; bz = s.Z;
            }
        }
        if (best <= 0) return; r.Mission = true; r.AimX = bx; r.AimZ = bz; r.Left = 1;
    }

    /// <summary>Every tick, one thread (from <see cref="StepRides"/>, before anybody moves): stillness, the turret, loading, and the fire mission's shells.</summary>
    private void StepGunTanks()
    {
        var w = _w!; var first = FirstTruck; var g = _d.GunTank; for (var t = 0; t < TruckSlots; t++)
        {
            ref var r = ref w.Rides[t]; if (!r.GunTank || r.Lift == Lift.None) continue; var held = r.Hold; r.Hold = 0; /* v0.1.6 (crews): kept only while the crew go on making ready */ var i = first + t; ref var b = ref _b[i]; if (!b.Able) continue;
            if (b.VX * b.VX + b.VZ * b.VZ > 0.04f) r.StillSince = _tick; r.Cool = MathF.Max(0, r.Cool - Dt);
            var steered = Steered(i); if (!steered && !r.Mission && !r.Holding) continue; /* v0.3.2: a Hold keeps the turret on its spot */ float ax = r.AimX, az = r.AimZ; if (!float.IsFinite(ax + az)) continue;
            float dx = ax - b.X, dz = az - b.Z; if (dx * dx + dz * dz > 1) r.TurnTo = MathF.Atan2(dx, dz); var most = TankTraverse(r, g.Traverse, g.Crew) * ArmourTurn(t) * Dt; /* v0.1.2 (B1 2.9, q4): slower short of crew; armour W4: its turret ring and gunner */ b.AimYaw += Math.Clamp(Angle(b.AimYaw, r.TurnTo), -most, most);
            b.AimPitch = Math.Clamp(LaunchPitch(b.X, b.Z, ax, az, _d.Howitzer.Arc), 0, 1.2f); // shown only: v0.1.6 (shells) the barrel laid at the angle its shell really leaves (RoundPath)
            if (steered || !r.Mission) continue; var why = GunTankWhy(i, ax, az);
            if (why.Length == 0) { var ready = _d.GunCrew.Ready; if (ready > 0 && (r.Hold = held + Dt) < ready) continue; r.Hold = 0; /* v0.1.6 (crews): a mission's shell: the crew make ready (the layer fires it from his seat, the rest duck), then it goes */ if (FireGunTank(i, ref r, ax, az)) { r.Cool = MathF.Max(0, r.Cool - ready); if (--r.Left <= 0) r.Mission = false; } }
            else if (ReferenceEquals(why, TankTooNear) || ReferenceEquals(why, TankTooFar) || ReferenceEquals(why, TankNoShells) || ReferenceEquals(why, TankNoCrew) || ReferenceEquals(why, TankGunOut)) r.Mission = false; // it can't: the order is over
        }
    }

    /// <summary>"" when the howitzer tank (hull i) can fire at X, Z now; else why not, in a few words: no crew, no shells, too near, too far, moving, settling, turning, loading.</summary>
    private string GunTankWhy(int i, float x, float z)
    {
        if (_w is null || i < FirstTruck || i >= FirstTruck + TruckSlots) return TankNoCrew; ref readonly var r = ref _w.Rides[i - FirstTruck]; ref var b = ref _b[i]; var g = _d.GunTank;
        if (!r.GunTank || r.Lift == Lift.None || !b.Able || _squads[r.Squad].Able == 0) return TankNoCrew; if (r.Shells <= 0) return TankNoShells; if (!ArmourGun(i - FirstTruck)) return TankGunOut; // v0.1.2 (armour W4)
        float dx = x - b.X, dz = z - b.Z, d2 = dx * dx + dz * dz; if (d2 < g.Least * g.Least) return TankTooNear; if (d2 > g.Reach * g.Reach) return TankTooFar;
        if (b.VX * b.VX + b.VZ * b.VZ > 0.04f) return TankMoving; if ((_tick - r.StillSince) * Dt < g.Settle) return TankSettling;
        if (MathF.Abs(Angle(b.AimYaw, MathF.Atan2(dx, dz))) > 0.01745f) return TankTurning; if (r.Cool > 0) return TankLoading; return "";
    }

    /// <summary>How loose its next shell at X, Z will be: the pits' blind (nobody sees the spot), first (somebody sees it), settled (a watcher saw one of its shells land there).
    /// v0.1.2 (B8, the owner q29): plus the drift of the range it flies, metres (howitzer perKm a km).</summary>
    private float GunTankLoose(int t, in Ride r, float x, float z, float metres) => GunTankLoose(r, x, z, metres) * ArmourLoose(t) / MathF.Max(0.1f, ArmourReach(t)); // v0.1.2 (armour W4): a hit barrel or sight
    private float GunTankLoose(in Ride r, float x, float z, float metres) { var h = _d.Howitzer; if (!Watched(x, z)) return Drift(h.Blind, h.PerKm, metres); var same = float.IsFinite(r.LastX) && (x - r.LastX) * (x - r.LastX) + (z - r.LastZ) * (z - r.LastZ) < 30 * 30; return Drift(same && r.Ranged > 0 ? h.Settled : h.First, h.PerKm, metres); }
    /// <summary>v0.1.2 (B8): the howitzer tank's mark at X, Z: a circle fire.sure times its loose there; its edge holds every shell.</summary>
    private LandMark GunTankMark(int t, float x, float z) { ref readonly var r = ref _w!.Rides[t]; ref var b = ref _b[FirstTruck + t]; var d = MathF.Sqrt((x - b.X) * (x - b.X) + (z - b.Z) * (z - b.Z)); return new LandMark(new Vector2(x, z), new Vector2(0, 1), 0, 0, ShellSure * GunTankLoose(t, r, x, z, d), MarkShape.Disc); }
    /// <summary>v0.1.2 (B1 2.9, the owner q4: every crewed gun): a vehicle's turret turns at its rate by the share of its crew able (crew in data), never below guns.turnLeast of it.</summary>
    private float TankTraverse(in Ride r, float rate, int crew) => CrewTurn(rate, (uint)r.Squad < (uint)Infantry ? _squads[r.Squad].Able : crew, crew);

    /// <summary>One howitzer shell from hull i at X, Z (<see cref="GunTankWhy"/> said yes): the pits' shell and flight (howitzer arc), with the pits' spread. One thread.</summary>
    private bool FireGunTank(int i, ref Ride r, float x, float z)
    {
        ref var b = ref _b[i]; var h = _d.Howitzer; float dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var loose = GunTankLoose(i - FirstTruck, r, x, z, d); var seen = Watched(x, z);
        var same = float.IsFinite(r.LastX) && (x - r.LastX) * (x - r.LastX) + (z - r.LastZ) * (z - r.LastZ) < 30 * 30; r.Ranged = seen ? same ? r.Ranged + 1 : 1 : same ? r.Ranged : 0; r.LastX = x; r.LastZ = z;
        var edge = _g.Half - 2; var off = Scatter(ref _dice, loose, ShellSure * loose); /* v0.1.2 (B8, q31): never outside the mark's edge */ var lx = Math.Clamp(x + off.X, -edge, edge); var lz = Math.Clamp(z + off.Y, -edge, edge);
        r.Shells--; r.ShotAt = _tick; /* v0.1.6 (crews) */ r.Cool = _d.GunTank.Reload * ArmourReload(i - FirstTruck); /* v0.1.2 (armour W4): no loader, a hit breech */ var dir = Vector3.Normalize(new Vector3(dx, 0.8f * d, dz));
        _h.Add(new Happening(HappeningKind.Shot, _dice.Unit(), b.Id, -1, 3, b.X + dir.X * 3, b.Z + dir.Z * 3, 2.6f, dir, h.Calibre)); Tally.Shots++;
        Launch(Howitzer, lx, lz, MathF.Max(0.5f, h.Arc * MathF.Sqrt(d)), i, 0, Muzzle(Howitzer)); Log(b.Id, false, Side.Humans, Choice.FireForEffect, Steered(i) ? Why.Ordered : r.Left > 1 ? Why.Ordered : Why.Nearest, x, z, 1); return true;
    }

    /// <summary>The howitzer tank's panel and aim marks: where the shell would land now (the aim point, held to the reach), its flight, the spread, shells, loading, the word.</summary>
    private SteerNow GunTankNow(int i, string why)
    {
        ref var b = ref _b[i]; var g = _d.GunTank; ref readonly var r = ref _w!.Rides[i - FirstTruck]; float x = r.AimX, z = r.AimZ, dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        if (d > g.Reach && d > 0.1f) { x = b.X + dx / d * g.Reach; z = b.Z + dz / d * g.Reach; d = g.Reach; }
        var settled = b.VX * b.VX + b.VZ * b.VZ <= 0.04f && (_tick - r.StillSince) * Dt >= g.Settle; var on = MathF.Abs(Angle(b.AimYaw, MathF.Atan2(dx, dz))) <= 0.01745f;
        return new SteerNow(b.Id, true, "", Reload: r.Cool > 0 ? Math.Clamp(1 - r.Cool / MathF.Max(0.1f, g.Reload), 0, 1) : 0, Spread: ShellSure * GunTankLoose(i - FirstTruck, r, x, z, d), /* v0.1.2 (B8): the ring the aim view draws is the mark's edge, as on the map */ HullYaw: b.Yaw, TurretYaw: b.AimYaw, TurretPitch: b.AimPitch,
            Speed: MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ), Shells: r.Shells, Settled: settled, Least: g.Least, Reach: g.Reach, LandX: x, LandZ: z, Flight: _d.Howitzer.Arc * MathF.Sqrt(d), OnBearing: on,
            Word: why.Length == 0 ? TankReady : why);
    }

    /// <summary>What a howitzer tank is doing, for the strip of squads.</summary>
    private string GunTankDoing(Squad q)
    {
        if (q.Truck < 0 || _w is null) return "Lost"; ref readonly var r = ref _w.Rides[q.Truck - FirstTruck]; if (!r.GunTank) return "Lost"; var i = q.Truck;
        if (r.Mission) { var why = GunTankWhy(i, r.AimX, r.AimZ); return why.Length == 0 || ReferenceEquals(why, TankLoading) ? TankFiring : why; }
        if (r.Shells == 0) return TankNoShells; if (r.Holding) return HoldingLine; /* v0.3.2 (v032-guns) */ if (q.Order is Order.Reinforce or Order.Counter or Order.FallBack) return TankDriving; if (_task[i].Duty == Duty.Go) return TankFetching; return TankHolding;
    }

    /// <summary>The howitzer tank's squad, its ride: Fire puts a mission on it (G, the size as the pits'), Cease ends it, Smoke it can't. Anything that moves it ends the mission and goes
    /// on as for any squad (false). True: the order was the tank's.</summary>
    private bool GunTankOrder(Squad q, in Told o)
    {
        if (_w is null || q.Truck < 0) return false; ref var r = ref _w.Rides[q.Truck - FirstTruck]; if (!r.GunTank) return false;
        switch (o.Kind)
        {
            case OrderKind.FireHold: GunTankHoldOrder(q, ref r, o); return true; // v0.3.2 (v032-guns, G04): laid on a spot, waiting (BattleSim.War.Guns032.cs)
            case OrderKind.Fire: { var (x, z) = FireSpot(o); r.Mission = true; r.Holding = false; r.AimX = x; r.AimZ = z; r.Left = Salvos(o.What); Log(_b[q.Truck].Id, false, Side.Humans, Choice.FireForEffect, Why.Ordered, x, z, 1); return true; }
            case OrderKind.Smoke: return true; // it carries no smoke shells
            case OrderKind.Cease: r.Mission = r.Holding = false; return true;
            case OrderKind.Move or OrderKind.Attack or OrderKind.Back or OrderKind.Stop or OrderKind.Patrol or OrderKind.Follow: r.Mission = r.Holding = false; return false;
            default: return false;
        }
    }

    /// <summary>Where a fire order points: the middle of a drawn line, or the click.</summary>
    private static (float X, float Z) FireSpot(in Told o) => (o.ToX - o.X) * (o.ToX - o.X) + (o.ToZ - o.Z) * (o.ToZ - o.Z) > 4 ? ((o.X + o.ToX) / 2, (o.Z + o.ToZ) / 2) : (o.X, o.Z);

    /// <summary>The howitzer tank's ride for a squad number, or -1 (the truck place).</summary>
    private int GunTankOf(int group) => _w is null || (uint)group >= (uint)Infantry || _squads[group] is not { Trade: Trade.GunTank, Truck: >= 0 } q || !_w.Rides[q.Truck - FirstTruck].GunTank ? -1 : q.Truck - FirstTruck;

    /// <summary>What the player would get from a fire order to a howitzer tank now (G): seconds until it lands, how loose, shells, ours near.</summary>
    private FireGuess GunTankGuess(int t, in Told fire)
    {
        if (fire.Kind == OrderKind.Smoke) return new FireGuess(false, TankNoSmoke, 0, 0, 0, 0, 0, 0, false, 0, 0); // GunTankOrder takes smoke and does nothing: say so before it is given
        if (fire.Kind == OrderKind.FireWalk) return new FireGuess(false, GunPitsOnly, 0, 0, 0, 0, 0, 0, false, 0, 0); // v0.3.2 (v032-guns): one gun makes no front
        var truck = FirstTruck + t; ref readonly var r = ref _w!.Rides[t]; ref var b = ref _b[truck]; var (x, z) = FireSpot(fire); var why = GunTankWhy(truck, x, z); var can = why.Length == 0 || ReferenceEquals(why, TankTurning) || ReferenceEquals(why, TankLoading) || ReferenceEquals(why, TankSettling) || ReferenceEquals(why, TankMoving);
        float dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var loose = GunTankLoose(t, r, x, z, d); var wait = MathF.Max(r.Cool, MathF.Max(0, _d.GunTank.Settle - (_tick - r.StillSince) * Dt)) + MathF.Abs(Angle(b.AimYaw, MathF.Atan2(dx, dz))) / MathF.Max(0.01f, TankTraverse(r, _d.GunTank.Traverse, _d.GunTank.Crew));
        var mark = GunTankMark(t, x, z); var shells = Math.Min(r.Shells, Salvos(fire.What));
        return new FireGuess(can, can ? "" : why, wait + _d.Howitzer.Arc * MathF.Sqrt(d), loose, shells, r.Shells, Inside(mark, 0, Side.Bugs), Inside(mark, _d.Howitzer.Danger, Side.Humans), Watched(x, z), 0, 0, mark, _d.Howitzer.Danger);
    }

    /// <summary>What a howitzer tank's fire order has come to (the block is its one spot).</summary>
    private FireNow GunTankFiring(int t)
    {
        ref readonly var r = ref _w!.Rides[t]; if (!r.Mission) return r.Holding ? GunTankHoldNow(t, default) : default; /* v0.3.2 (v032-guns) */ ref var b = ref _b[FirstTruck + t]; float dx = r.AimX - b.X, dz = r.AimZ - b.Z; var flight = _d.Howitzer.Arc * MathF.Sqrt(MathF.Sqrt(dx * dx + dz * dz));
        var now = new FireNow(true, false, Watched(r.AimX, r.AimZ), r.AimX, r.AimZ, r.AimX, r.AimZ, 0, r.Cool + flight, MathF.Max(0.1f, _d.GunTank.Reload + flight), r.Left == int.MaxValue ? -1 : r.Left, GunTankMark(t, r.AimX, r.AimZ));
        return r.Holding ? GunTankHoldNow(t, now) : now; // v0.3.2 (v032-guns): a tripped Hold still shows its trip line
    }
}
