using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v034-thatch (B04; E:/Dirtside-data/v034-prep/plan-v034-thatch.md; docs/design/VEHICLES.md "The Thatch"; GAME_BIBLE 8.49): the Thatch, the anti-air vehicle. A low hull on the Ox's
// running gear, a turning hood of seven iron slats over three short 30 mm barrels in a fan, a spotter with his head out of a slot, a machine gun over the back for the ground. Crew 3.
// Made at the gun works once "Research: guns against the sky" is known (recipe thatch, war.json "thatch"). Like the Ox it is a squad (Trade.Thatch) riding one truck place for good
// (Ride.Thatch), body kind "thatch"; it takes every order a squad takes and drives where it is told. Its mount is the Sky gun's rule (BattleSim.War.SkyGun.cs, v034-sky): SkyAim picks a
// flyer its crew see and lays the mount, SkyShoot fires bursts at it, with the Thatch's own numbers (thatch.mount: three barrels, least 5 degrees). It shoots only what flies, never
// lower than its least: the ground is the back gunner's (Mans, as the Ox's rail gun). It fires on the move, the mount turning slower (thatch.moving). Hold fire hides it: a Thatch that
// does not fire is not marked for the Mourners' stones. Rounds: from Shells at a store within supply.fetch (thatch.perShell rounds a good). Driven by hand (T): W A S D drive, the
// mouse lays the hood at its own rates, held left fires. Crewless it is a wreck; lost with its crew alive they get out and are a small squad.
// One thread throughout (StepRides, StepSteer). Nothing allocated per tick.
public sealed partial class BattleSim
{
    private const string ThatchFiring = "Firing at flyers", ThatchWatching = "Watching the sky", ThatchNoRounds = "No rounds", ThatchFetching = "Fetching rounds", ThatchDriving = "Driving",
        ThatchWaiting = "Waiting", ThatchSkyOnly = "Fires only at flyers", ThatchQuiet = "Holding fire", ThatchReady = "Ready", ThatchLaying = "Laying";
    [Save.Made("words made from numbers when asked")] private string _thatchWhy = ""; [Save.Made("words made from numbers when asked")] private int _thatchWhyOf = -1;

    private int ThatchCount() { var n = 0; foreach (var r in _w!.Rides) if (r.Thatch && r.Lift != Lift.None) n++; return n; }

    /// <summary>"" or why the gun works can't begin another Thatch: the limit (thatch.most), the squads, the truck places. One thread; no new words unless the numbers changed.</summary>
    private string ThatchWhyNot()
    {
        var n = ThatchCount(); var most = _d.Thatch.Most;
        if (n >= most) { if (_thatchWhyOf != n * 1000 + most || _thatchWhy.Length == 0) { _thatchWhyOf = n * 1000 + most; _thatchWhy = $"Most Thatches: {n} of {most}"; } return _thatchWhy; }
        var room = false; for (var k = 0; k < Infantry && !room; k++) room = _squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count); if (!room) return "No room for more squads";
        return NextTruck() < 0 ? NoTruckFits : "";
    }

    /// <summary>The gun works has finished one: the Thatch and its crew stand in front of it, get on, and go to its meeting point. No room: the price goes back into the works' store.</summary>
    private void RaiseThatch(Structure s)
    {
        var w = _w!; var th = _d.Thatch; var m = th.M; var r = _d.Recipes[s.Recipe];
        void Back(string why) { for (var k = 1; k < WarState.Goods; k++) { s.Has[k] += r.Cost[(Good)k]; w.Out[(int)s.Side, k] -= r.Cost[(Good)k]; } s.Why = why; }
        if (ThatchWhyNot() is { Length: > 0 } why) { Back(why); return; }
        var (x, z) = ExitOf(s, KindOf(s).HalfDeep + 10); var t = NextTruck(); var k = RaiseSquad(Trade.Thatch, Math.Clamp(th.Crew, 1, _d.Squads.Size), x, z);
        if (k < 0 || t < 0 || !RaiseHand(Trade.Trucks, x, z, "thatch")) { Back("No room for another Thatch"); return; } // ThatchWhyNot saw room for both: not expected
        var truck = FirstTruck + t; ref var b = ref _b[truck]; b.Hp = b.Full = th.Health; b.Yaw = b.AimYaw = s.Yaw; var least = m.Least * MathF.PI / 180; b.AimPitch = least; var q = _squads[k]; q.Truck = truck;
        w.Rides[t] = new Ride { Lift = Lift.Driving, Squad = k, Since = _tick, Thatch = true, CrateAt = _tick, Shells = th.Rounds, TurnTo = s.Yaw, Target = -1, Chosen = -1, LastX = float.NaN, LastZ = float.NaN,
            Sky = new SkyMount { Yaw = s.Yaw, Pitch = least, Barrels = (byte)Math.Clamp(m.Barrels, 1, 8) } };
        _task[truck] = new Task { Duty = Duty.Hold, X = x, Z = z, Node = -1, Other = -1 };
        for (var i = q.First; i < q.First + q.Count; i++) { ref var man = ref _b[i]; man.Grenades = 0; man.Yaw = man.AimYaw = s.Yaw; } // they get on in the next half second (Thatch)
        float rx = s.RallyX - x, rz = s.RallyZ - z; if (s.RallyOn >= 0 || rx * rx + rz * rz > 20 * 20) Muster(q, s);
    }

    /// <summary>Twice a second, one thread (from <see cref="StepRides"/>): the crew get on, it takes rounds (and the back gunner's cartridges) at a store, and drives where its squad is told.
    /// It never stops to fight: the mount fires on the move (StepThatches). Following a squad, it stops thatch.followGap short of them.</summary>
    private void Thatch(int t, Squad q)
    {
        var w = _w!; var th = _d.Thatch; ref var r = ref w.Rides[t]; var truck = FirstTruck + t; ref var b = ref _b[truck]; var gunner = -1;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var m = ref _b[i]; if (!m.Able || m.Broken) continue; if (!m.Riding) { float mx = m.X - b.X, mz = m.Z - b.Z; if (mx * mx + mz * mz > 15 * 15) continue; m.Riding = true; m.Carrier = truck; Do(ref m, Act.Ride); } if (m.Role == Role.Gunner) gunner = i;
        }
        if (q.Able == 0) { Out(t); Kill(truck, Vector3.Zero, 0, 0); return; } // nobody left to drive it: a wreck
        var going = q.Order is Order.Reinforce or Order.Counter or Order.FallBack; float dx = q.GoX - b.X, dz = q.GoZ - b.Z, left = MathF.Sqrt(dx * dx + dz * dz);
        if (going && left < 8) { q.Order = Order.Hold; q.Since = _tick; going = false; }
        // Rounds (and the back gunner's cartridges): room for more and a store within supply.fetch: beside it, it takes them; holding with nothing in the sky, it drives there.
        var low = gunner >= 0 && WeaponOf(_b[gunner]) is var gun && (_b[gunner].Mags + _b[gunner].Rounds / (float)Math.Max(1, gun.Magazine)) / (gun.Magazines + 1) < _d.Squads.LowAmmo;
        var per = Math.Max(1, th.PerShell); var want = r.Shells + per <= th.Rounds;
        if ((want || low) && (_tick - r.CrateAt) * Dt >= th.CrateEvery && Draw(b.X, b.Z, _d.Supply.Fetch, want ? Good.Shells : Good.Cartridges) is { } store)
        {
            float sx = store.X - b.X, sz = store.Z - b.Z; var by = MathF.Max(KindOf(store).HalfWide, KindOf(store).HalfDeep) + 14;
            if (sx * sx + sz * sz <= by * by)
            {
                if (want) r.Shells = Math.Min(th.Rounds, r.Shells + TakeShells(store, (th.Rounds - r.Shells) / per) * per); r.CrateAt = _tick; RefillSmoke(t);
                if (low && store.Has[(int)Good.Cartridges] - store.Going[(int)Good.Cartridges] > 0) { store.Has[(int)Good.Cartridges]--; w.Out[1, (int)Good.Cartridges]++; ref var g = ref _b[gunner]; g.Load = (byte)Good.Cartridges; g.Many = 1; DealOut(gunner); for (var i = q.First; i < q.First + q.Count; i++) _b[i].Grenades = 0; }
            }
            else if (!going && !Steered(truck) && r.Sky.Target < 0) { _task[truck] = new Task { Duty = Duty.Go, X = store.X, Z = store.Z, Node = -1, Other = -1, Way = sx * sx + sz * sz < 60 * 60 ? 0 : 1 + w.Ways.Ask(store.X, store.Z, _tick, b.X, b.Z) }; return; }
        }
        if (Steered(truck)) return; // the hands drive it and lay the mount
        if (!going) { Stand(truck, ref b); return; }
        if (q.Follows >= 0 && q.Follows < Infantry && left < MathF.Max(8, th.FollowGap)) { Stand(truck, ref b); return; } // with the squad it follows: it keeps off their heels (FollowOn sends it on when they move)
        if (EscortLags(t, q, truck)) { Stand(truck, ref b); return; } // the squad sent with it fell behind: it waits for them (escort.waitMost at most; Tank.cs)
        _task[truck] = new Task { Duty = Duty.Go, X = q.GoX, Z = q.GoZ, Node = -1, Other = -1, Way = left < 60 ? 0 : 1 + w.Ways.Ask(q.GoX, q.GoZ, _tick, b.X, b.Z) };
    }

    /// <summary>Every tick, one thread (from <see cref="StepRides"/>, before anybody moves): each Thatch's mount. Driven: it turns toward the look at its rates (ThatchHands fires). Else its
    /// crew lay it on a flyer they see (SkyAim) and fire bursts once laid (SkyShoot), unless fire is held, the rounds are gone or the gun is out. The body's AimYaw, AimPitch follow the mount
    /// (the picture turns the hood and pitches the barrels from them).</summary>
    private void StepThatches()
    {
        var w = _w!; var first = FirstTruck; var th = _d.Thatch; var m = th.M; float least = m.Least * MathF.PI / 180, most = MathF.Max(m.Least, m.Most) * MathF.PI / 180;
        for (var t = 0; t < TruckSlots; t++)
        {
            ref var r = ref w.Rides[t]; if (!r.Thatch || r.Lift == Lift.None) continue; var i = first + t; ref var b = ref _b[i]; if (!b.Able || (uint)r.Squad >= (uint)Infantry) continue;
            var q = _squads[r.Squad]; if (r.Sky.Barrels == 0) r.Sky.Barrels = (byte)Math.Clamp(m.Barrels, 1, 8);
            var moving = b.VX * b.VX + b.VZ * b.VZ > 0.25f; var turn = TankTraverse(r, 1, th.Crew) * ArmourTurn(t) * (moving ? Math.Clamp(th.Moving, 0, 1) : 1);
            float x = b.X, y = _g.Walk(b.X, b.Z), z = b.Z;
            if (Steered(i))
            {
                // By hand the mount turns toward the look as the sky rule's SkyTurn does, and its two clocks (the next round, the next burst) run down here, as SkyAim runs them while
                // its crew lay it: without them SkyShoot would refuse every round after the first for as long as the Thatch is held.
                r.Sky.Target = -1; r.Sky.Cool = MathF.Max(0, r.Sky.Cool - Dt); r.Sky.Pause = MathF.Max(0, r.Sky.Pause - Dt);
                float yawStep = MathF.Max(0, m.Traverse) * turn * Dt, liftStep = MathF.Max(0, m.Elevate) * turn * Dt;
                if (!float.IsFinite(r.Sky.Yaw)) r.Sky.Yaw = b.Yaw; if (!float.IsFinite(r.Sky.Pitch)) r.Sky.Pitch = least;
                if (float.IsFinite(_steer.Yaw)) r.Sky.Yaw = MathF.IEEERemainder(r.Sky.Yaw + Math.Clamp(Angle(r.Sky.Yaw, _steer.Yaw), -yawStep, yawStep), MathF.Tau);
                if (float.IsFinite(_steer.Pitch)) r.Sky.Pitch += Math.Clamp(Math.Clamp(_steer.Pitch, least, most) - r.Sky.Pitch, -liftStep, liftStep);
                r.Sky.Pitch = Math.Clamp(r.Sky.Pitch, least, most); r.Sky.Firing = _tick - r.ShotAt < ISimView.TicksPerSecond / 2;
            }
            else
            {
                SkyAim(ref r.Sky, i, r.Squad, x, y, z, m, turn);
                var shots = r.Shells; if (!q.HoldFire && r.Shells > 0 && ArmourGun(t)) SkyShoot(ref r.Sky, i, x, y, z, m, false, ref r.Shells); else r.Sky.Firing = false;
                if (r.Shells < shots) r.ShotAt = (int)_tick;
            }
            b.AimYaw = r.Sky.Yaw; b.AimPitch = r.Sky.Pitch;
        }
    }

    /// <summary>VehicleHands for SteerMode.Thatch (StepSteer, one thread): W A S D drive (the drive's own rule), the hood follows the look at its rates (StepThatches), held left fires bursts
    /// at the mount's rate; each round bursts at the range of the flyer nearest the crosshair (the sky rule, byHand), else at full reach.</summary>
    private void ThatchHands(int truck)
    {
        if (_w is null || (uint)(truck - FirstTruck) >= (uint)TruckSlots) return; ref var r = ref _w.Rides[truck - FirstTruck]; if (!r.Thatch) return; ref var b = ref _b[truck];
        _steerWord = ThatchWhy(truck); var fire = (_steerHeld & SteerKeys.Fire) != 0;
        if (!fire || _steerWord.Length > 0) { r.Sky.Firing = false; return; }
        var shots = r.Shells; SkyShoot(ref r.Sky, truck, b.X, _g.Walk(b.X, b.Z), b.Z, _d.Thatch.M, true, ref r.Shells); if (r.Shells < shots) r.ShotAt = (int)_tick;
    }

    /// <summary>"" when the Thatch (hull i) can fire now; else why not, in a few words: no crew, no rounds, the gun out.</summary>
    private string ThatchWhy(int i)
    {
        if (_w is null || i < FirstTruck || i >= FirstTruck + TruckSlots) return OxNoCrew; ref readonly var r = ref _w.Rides[i - FirstTruck];
        if (!r.Thatch || r.Lift == Lift.None || !_b[i].Able || (uint)r.Squad >= (uint)Infantry || _squads[r.Squad].Able == 0) return OxNoCrew; if (r.Shells <= 0) return ThatchNoRounds; if (!ArmourGun(i - FirstTruck)) return OxGunOut; return "";
    }

    /// <summary>The Thatch in hand: its panel (SteerNow Mode 3): rounds aboard, the mount, its least and reach, the range the next round bursts at, the word.</summary>
    private SteerNow ThatchNow(int truck)
    {
        if (_w is null || (uint)(truck - FirstTruck) >= (uint)TruckSlots) return SteerNow.Nobody; ref var b = ref _b[truck]; ref readonly var r = ref _w.Rides[truck - FirstTruck]; var m = _d.Thatch.M;
        var why = ThatchWhy(truck); var fuze = ThatchFuze(truck, r.Sky.Yaw, r.Sky.Pitch); float least = m.Least * MathF.PI / 180, most = MathF.Max(m.Least, m.Most) * MathF.PI / 180;
        var gunner = GunnerOf(r.Squad); var rounds = gunner >= 0 ? _b[gunner].Rounds : 0; var mags = gunner >= 0 ? _b[gunner].Mags : 0;
        var on = MathF.Abs(Angle(r.Sky.Yaw, _steer.Yaw)) < 0.03f && MathF.Abs(Math.Clamp(_steer.Pitch, least, most) - r.Sky.Pitch) < 0.03f;
        var word = why.Length > 0 ? why : r.Sky.Firing ? ThatchFiring : on ? ThatchReady : ThatchLaying;
        return new SteerNow(b.Id, true, "", rounds, mags, 0, MathF.Max(0.0005f, m.AimError * MathF.PI / 180), b.Yaw, r.Sky.Yaw, r.Sky.Pitch, MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ), r.Shells,
            Least: least, Reach: m.Reach, OnBearing: on, Word: word, Mode: 3, EyeX: b.X, EyeY: _g.Walk(b.X, b.Z) + m.MuzzleUp, EyeZ: b.Z, Fuze: fuze);
    }

    /// <summary>The range (m) a round fired by hand along yaw and pitch bursts at now: the true distance of the flyer nearest the line within thatch.mount.handCone degrees, else the mount's
    /// reach (the sky rule's byHand fuze, for the panel). Loops the flights only, never every bug.</summary>
    private float ThatchFuze(int truck, float yaw, float pitch)
    {
        var m = _d.Thatch.M; ref readonly var v = ref _b[truck]; float ex = v.X, ey = _g.Walk(v.X, v.Z) + m.MuzzleUp, ez = v.Z; var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var bestCos = MathF.Cos(MathF.Max(0.1f, m.HandCone) * MathF.PI / 180); var best = -1f;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || !FlightHouse(h)) continue;
            for (var j = h.First; j < h.First + h.Used && j < _s.Length; j++)
            {
                if (!Flies(j)) continue; ref readonly var s = ref _s[j]; if (!s.Alive || s.Gone) continue; var to = new Vector3(s.X - ex, s.Foot + 0.4f - ey, s.Z - ez); var d = to.Length(); if (d < 1 || d > m.Reach) continue;
                var c = Vector3.Dot(to / d, dir); if (c > bestCos) { bestCos = c; best = d; }
            }
        }
        return best > 0 ? best : m.Reach;
    }

    /// <summary>What a Thatch is doing, for the strip of squads.</summary>
    private string ThatchDoing(Squad q)
    {
        if (q.Truck < 0 || _w is null) return "Lost"; ref readonly var r = ref _w.Rides[q.Truck - FirstTruck]; if (!r.Thatch) return "Lost";
        if (r.Sky.Firing || _tick - r.ShotAt < 40) return ThatchFiring; if (r.Shells <= 0) return ThatchNoRounds; if (OxWaits(q.Truck - FirstTruck)) return ThatchWaiting;
        if (q.Order is Order.Reinforce or Order.Counter or Order.FallBack) return ThatchDriving; if (_task[q.Truck].Duty == Duty.Go) return ThatchFetching; return q.HoldFire ? ThatchQuiet : ThatchWatching;
    }

    /// <summary>The Thatch's share of rounds aboard, for the strip of squads.</summary>
    private float ThatchRounds(Squad q) => q.Truck >= 0 && _w is not null && _w.Rides[q.Truck - FirstTruck].Thatch ? Math.Clamp(_w.Rides[q.Truck - FirstTruck].Shells / (float)Math.Max(1, _d.Thatch.Rounds), 0, 1) : 0;

    /// <summary>The Thatch's ride for a squad number, or -1 (the truck place).</summary>
    private int ThatchOf(int group) => _w is null || (uint)group >= (uint)Infantry || _squads[group] is not { Trade: Trade.Thatch, Truck: >= 0 } q || !_w.Rides[q.Truck - FirstTruck].Thatch ? -1 : q.Truck - FirstTruck;

    /// <summary>The Thatch's squad: Fire (G), smoke, a held line, a walk, shell kinds and Cease are refused (it fires only at flyers, by itself or by hand; Guess says why); every other order
    /// is a squad's. True: the order was the Thatch's.</summary>
    private bool ThatchOrder(Squad q, in Told o)
    {
        if (_w is null || q.Truck < 0 || !_w.Rides[q.Truck - FirstTruck].Thatch) return false;
        switch (o.Kind)
        {
            case OrderKind.Fire or OrderKind.Smoke or OrderKind.FireHold or OrderKind.FireWalk or OrderKind.Shell or OrderKind.Cease: return true;
            case OrderKind.Attack: _w.Rides[q.Truck - FirstTruck].Sky.Target = -1; return false; // it drives there (an attack-move); its crew pick their own flyers
            default: return false;
        }
    }

    /// <summary>A fire order's guess for a Thatch: refused, "Fires only at flyers".</summary>
    private static FireGuess ThatchGuess() => new(false, ThatchSkyOnly, 0, 0, 0, 0, 0, 0, false, 0, 0);
}
