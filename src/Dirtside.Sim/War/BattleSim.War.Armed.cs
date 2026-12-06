namespace Dirtside.Sim.Battle;

// The gun truck (the owner said yes to one armed vehicle, 4 December 2026): a truck with a machine gun and a crew, made at the gun works, driven like a truck. TRACK "build" OWNS THIS FILE.
// It is a squad (Trade.Armed) whose people ride one truck for good (Ride.Armed). So it takes every order a squad takes and opens fire by the soldiers' rules; the truck drives where the squad is told.
// STAND-IN: the ordinary truck body with more health and three people on it; only the gunner fires. Ammunition as works' Rearms: when low it drives to a store within supply.fetch and takes one crate.
// When its crew is all gone it is an ordinary truck again; when the truck is gone its crew is a small squad on foot.
public sealed partial class BattleSim
{
    private static readonly string NoTruckFits = $"Most trucks: {TruckSlots} of {TruckSlots}";
    /// <summary>The last "most gun trucks" sentence and the two numbers it was made from, so the works says it without making a new one each time.</summary>
    private string _armedWhy = ""; private int _armedWhyOf = -1;

    private int ArmedCount() { var n = 0; foreach (var r in _w!.Rides) if (r.Armed) n++; return n; }
    /// <summary>The truck place that <see cref="RaiseHand"/> fills next, or -1.</summary>
    private int FreeTruck() { var first = FirstTruck; for (var t = 0; t < TruckSlots; t++) if (_b[first + t].Act == Act.Dead && _b[first + t].Gone) return t; return -1; }

    /// <summary>"" or why the gun works can't begin another gun truck: the limit on F1, the squads, the trucks. One thread.</summary>
    private string ArmedWhyNot()
    {
        var n = ArmedCount(); var most = _d.Armed.Most; if (n >= most) { if (_armedWhyOf != n * 1000 + most) { _armedWhyOf = n * 1000 + most; _armedWhy = $"Most gun trucks: {n} of {most}"; } return _armedWhy; }
        var room = false; for (var k = 0; k < Infantry && !room; k++) room = _squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count); if (!room) return "No more squads fit into this war";
        return FreeTruck() < 0 ? NoTruckFits : "";
    }

    /// <summary>The gun works has finished one: the truck and its crew stand in front of it, get on, and go to its rally point. One thread.</summary>
    private void RaiseArmed(Structure s)
    {
        var w = _w!; var a = _d.Armed; var r = _d.Recipes[s.Recipe]; var why = ArmedWhyNot(); if (why.Length == 0 && !TakeIdleWorkers(CrewOf(Made.Sower), out var crew)) why = crew; /* Build 5: its crew from idle workers (Crews.cs) */ if (why.Length > 0) { for (var g = 1; g < WarState.Goods; g++) { s.Has[g] += r.Cost[(Good)g]; w.Out[(int)s.Side, g] -= r.Cost[(Good)g]; } s.Why = why; return; } // its price goes back into the works' own store, where it was taken from
        var off = KindOf(s).HalfDeep + 9; float x = s.X + MathF.Sin(s.Yaw) * off, z = s.Z + MathF.Cos(s.Yaw) * off; var t = FreeTruck(); var k = RaiseSquad(Trade.Armed, Math.Clamp(a.Crew, 1, _d.Squads.Size), x, z); if (k < 0 || !RaiseHand(Trade.Trucks, x, z)) return;
        var truck = FirstTruck + t; ref var b = ref _b[truck]; b.Hp = b.Full = a.Health; b.Yaw = b.AimYaw = s.Yaw; var q = _squads[k]; q.Truck = truck; w.Rides[t] = new Ride { Lift = Lift.Driving, Squad = k, Since = _tick, Armed = true, CrateAt = _tick };
        _task[truck] = new Task { Duty = Duty.Hold, X = x, Z = z, Node = -1, Other = -1 };
        for (var i = q.First; i < q.First + q.Count; i++) { ref var m = ref _b[i]; m.Grenades = 0; m.Yaw = m.AimYaw = s.Yaw; } // they get on in the next half second (Armed): the truck isn't in this tick's table yet
        Tell(NewsKind.Good, "Gun truck ready", x, z); float rx = s.RallyX - x, rz = s.RallyZ - z; if (s.RallyOn >= 0 || rx * rx + rz * rz > 20 * 20) Muster(q, s); // the works' meeting point, as the ship's (BattleSim.War.Build.cs)
    }

    /// <summary>Twice a second, one thread (from <see cref="StepRides"/>): the truck goes where its squad is told, and stops to fight on an attack. Crew within 15 m get on; a crate when the gunner runs low.</summary>
    private void Armed(int t, Squad q)
    {
        var w = _w!; ref var r = ref w.Rides[t]; var truck = FirstTruck + t; ref var b = ref _b[truck]; var gunner = -1;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var m = ref _b[i]; if (!m.Able || m.Broken) continue; if (!m.Riding) { float mx = m.X - b.X, mz = m.Z - b.Z; if (mx * mx + mz * mz > 15 * 15) continue; m.Riding = true; m.Carrier = truck; Do(ref m, Act.Ride); } if (m.Role == Role.Gunner) gunner = i;
        }
        if (q.Able == 0) { Out(t); return; } // nobody left to man it: an ordinary truck again
        if (gunner >= 0)
        {
            ref var g = ref _b[gunner]; var gun = WeaponOf(g); if ((g.Mags + g.Rounds / (float)Math.Max(1, gun.Magazine)) / (gun.Magazines + 1) < _d.Squads.LowAmmo && (_tick - r.CrateAt) * Dt >= _d.Armed.CrateEvery && Draw(b.X, b.Z, _d.Supply.Fetch, Good.Rounds) is { } store)
            {
                // Like a squad (works' Rearms): a store within supply.fetch, the truck drives up to it and takes one crate. On the move or in a fight it takes it only once it is beside the store.
                float sx = store.X - b.X, sz = store.Z - b.Z; var by = MathF.Max(KindOf(store).HalfWide, KindOf(store).HalfDeep) + 12; var holding = q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack);
                if (sx * sx + sz * sz <= by * by) { if (store.Has[(int)Good.Rounds] - store.Going[(int)Good.Rounds] > 0) { store.Has[(int)Good.Rounds]--; w.Out[1, (int)Good.Rounds]++; r.CrateAt = _tick; g.Load = (byte)Good.Rounds; g.Many = 1; DealOut(gunner); for (var i = q.First; i < q.First + q.Count; i++) _b[i].Grenades = 0; } }
                else if (holding && !(_b[gunner].Target >= 0 && _s[_b[gunner].Target].Alive)) { _task[truck] = new Task { Duty = Duty.Go, X = store.X, Z = store.Z, Node = -1, Other = -1 }; return; }
            }
        }
        var busy = gunner >= 0 && _b[gunner].Target >= 0 && _s[_b[gunner].Target].Alive; var going = q.Order is Order.Reinforce or Order.Counter or Order.FallBack; float dx = q.GoX - b.X, dz = q.GoZ - b.Z, left = MathF.Sqrt(dx * dx + dz * dz);
        if (going && left < 8) { q.Order = Order.Hold; q.Since = _tick; going = false; }
        if (!going || q.Order == Order.Counter && busy) { _task[truck] = new Task { Duty = Duty.Hold, X = b.X, Z = b.Z, Node = -1, Other = -1 }; return; }
        _task[truck] = new Task { Duty = Duty.Go, X = q.GoX, Z = q.GoZ, Node = -1, Other = -1, Way = left < 60 ? 0 : 1 + w.Ways.Ask(q.GoX, q.GoZ, _tick, b.X, b.Z) };
    }

    /// <summary>The gunner of a gun truck: he rides, turns his gun by himself, and shoots by the soldiers' rules. Many threads: writes only himself and deeds.</summary>
    private void Mans(int i, ref Body b, Squad q, FxList fx)
    {
        var aim = b.AimYaw; var act = b.Act; var since = b.ActTime; RidesAlong(ref b); if (!b.Riding) return; b.Yaw = b.AimYaw = aim; if (act is Act.Aim or Act.Fire or Act.Reload) { b.Act = act; b.ActTime = since; } if (b.Down) return;
        if (_steerMode == SteerMode.Truck && b.Carrier == _steerI && _steerI >= 0) // the truck is driven by hand: the gun turns towards where the hands look, at its own rate (steer.truck.traverse); StepSteer fires it
        {
            var most = (_d.Steer.Truck?.Traverse ?? 2.5f) * Dt; b.Yaw = b.AimYaw = aim + Math.Clamp(Angle(aim, _steer.Yaw), -most, most); b.AimPitch = _steer.Pitch; b.Target = -1; b.Cool -= Dt;
            if (b.Reload > 0) { Do(ref b, Act.Reload); b.Reload -= Dt; if (b.Reload <= 0) Loaded(ref b); return; } if (b.Act != Act.Fire || b.ActTime > 0.35f) Do(ref b, Act.Aim); return;
        }
        b.Cool -= Dt; b.Think -= Dt; if (b.Think <= 0) { b.Think = 0.2f + 0.1f * b.Dice.Unit(); b.Grenades = 0; Look(i, ref b, q, fx); }
        var w = WeaponOf(b); if (b.Reload > 0) { Do(ref b, Act.Reload); b.Reload -= Dt; if (b.Reload <= 0) Loaded(ref b); return; }
        var has = b.Target >= 0 && _s[b.Target].Alive && b.Rounds > 0;
        if (b.Mags > 0 && (b.Rounds == 0 || b.Rounds < w.Magazine * 0.4f && q.Near == 0 && !has)) { b.Reload = w.Reload * b.Dice.Range(0.85f, 1.25f) / b.Skill; fx.Decide(i, false, Choice.Reload, b.Rounds == 0 ? Why.Empty : Why.Quiet, b.X, b.Z); return; }
        if (has) { b.Alert = 2; Shooting(i, ref b, w, q, fx); return; }
        b.Burst = 0; b.Alert -= Dt; if (b.Alert <= 0) Do(ref b, Act.Ride);
    }

    /// <summary>What a gun truck is doing, for the strip of squads.</summary>
    private string Driving(Squad q)
    {
        var shooting = _tick - q.Opened < 60; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Role == Role.Gunner && _b[i].Riding) { if (_b[i].Rounds == 0 && _b[i].Mags == 0) return "Out of ammunition"; if (_b[i].Target >= 0) shooting = true; }
        return q.Order switch { Order.Reinforce => shooting ? "Driving, firing" : "Driving", Order.Counter => shooting ? "Attacking, firing" : "Attacking", Order.FallBack => "Falling back", _ => shooting ? "Firing" : "Holding" };
    }
}
