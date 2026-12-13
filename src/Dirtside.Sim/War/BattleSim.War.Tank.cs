using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The battle tank, the Ox (Build 4, item 1; docs/design/VEHICLES.md "The Ox"; L-direct-control.md 3.3; the ox track owns this file). It kills the big bodies so that people on foot can deal
// with the small ones. GAME_BIBLE 8.13. Made at the gun works once "Research: battle tank" is known (recipe ox, war.json "battleTank").
// It is a squad (Trade.Tank, battleTank.crew people) riding one truck place for good (Ride.BattleTank), body kind "battle_tank" (supply never takes it: it is not a "truck"). It takes every order
// a squad takes, as the gun truck does: it drives where it is told, and on an attack it stops to fight while it has something to shoot. Its gunner rides on the deck and works the rail gun
// by the soldiers' own rules (Mans, as on a gun truck). Its own gun: twice a second it picks a bug its crew sees within its reach (the big ones first), every tick the turret turns towards it at
// battleTank.traverse and the gun dips or rises at battleTank.elevate (it can't dip more than pitchDown or rise more than pitchUp, nor hit anything nearer than least), and once on target and
// loaded it fires: a flat round from the muzzle along the gun, stopped by the first body or the ground on its way, that bursts there (Blast) after its flight (battleTank.speed). Not if one of
// ours is the first thing in the way. Shells: it takes them at a store within supply.fetch, as the howitzer tank does (TakeShells); its gunner's rounds as a gun truck's.
// Driven by hand (BattleSim.Steer.cs): W A S D drive the tracks (turn on the spot), the turret and the gun follow the look at their own rates, left fires (CannonAlong).
// It dies: the crew get out beside it and are an ordinary small squad from then on (Thrown, BattleSim.War.Rides.cs). Its crew all gone: a wreck.
public sealed partial class BattleSim
{
    private const string OxReady = "Ready", OxLoading = "Loading", OxNoShells = "No shells", OxNoCrew = "Nobody left to fire it", OxGunOut = "Gun out",
        OxFiring = "Firing", OxDriving = "Driving", OxAttacking = "Attacking", OxHolding = "Holding", OxFetching = "Fetching shells", /* v0.3.1 (plan 05 M-q) */ OxWaiting = "Waiting", OxTooNear = "Too near to hit";
    [Save.Made("words made from numbers when asked")] private string _oxWhy = ""; [Save.Made("words made from numbers when asked")] private int _oxWhyOf = -1;

    private int OxCount() { var n = 0; foreach (var r in _w!.Rides) if (r.BattleTank && r.Lift != Lift.None) n++; return n; }

    /// <summary>"" or why the gun works can't begin another battle tank: the limit (battleTank.most), the squads, the truck places. One thread; no new words unless the numbers changed.</summary>
    private string OxWhyNot()
    {
        var n = OxCount(); var most = _d.BattleTank.Most; if (n >= most) { if (_oxWhyOf != n * 1000 + most || _oxWhy.Length == 0) { _oxWhyOf = n * 1000 + most; _oxWhy = $"Most battle tanks: {n} of {most}"; } return _oxWhy; }
        var room = false; for (var k = 0; k < Infantry && !room; k++) room = _squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count); if (!room) return "No room for more squads";
        return NextTruck() < 0 ? NoTruckFits : "";
    }

    /// <summary>The gun works has finished one: the Ox and its crew stand in front of it, get on, and go to its meeting point. No room: the price goes back into the works' store. One thread.</summary>
    private void RaiseOx(Structure s)
    {
        var w = _w!; var o = _d.BattleTank; var r = _d.Recipes[s.Recipe];
        void Back(string why) { for (var k = 1; k < WarState.Goods; k++) { s.Has[k] += r.Cost[(Good)k]; w.Out[(int)s.Side, k] -= r.Cost[(Good)k]; } s.Why = why; }
        if (OxWhyNot() is { Length: > 0 } why) { Back(why); return; }
        var (x, z) = ExitOf(s, KindOf(s).HalfDeep + 10); var t = NextTruck(); var k = RaiseSquad(Trade.Tank, Math.Clamp(o.Crew, 1, _d.Squads.Size), x, z);
        if (k < 0 || t < 0 || !RaiseHand(Trade.Trucks, x, z, "battle_tank")) { Back("No room for another battle tank"); return; } // OxWhyNot saw room for both: not expected
        var truck = FirstTruck + t; ref var b = ref _b[truck]; b.Hp = b.Full = o.Health; b.Yaw = b.AimYaw = s.Yaw; b.AimPitch = 0; var q = _squads[k]; q.Truck = truck;
        w.Rides[t] = new Ride { Lift = Lift.Driving, Squad = k, Since = _tick, BattleTank = true, CrateAt = _tick, Shells = o.Shells, TurnTo = s.Yaw, Target = -1, Chosen = -1, LastX = float.NaN, LastZ = float.NaN };
        _task[truck] = new Task { Duty = Duty.Hold, X = x, Z = z, Node = -1, Other = -1 };
        for (var i = q.First; i < q.First + q.Count; i++) { ref var m = ref _b[i]; m.Grenades = 0; m.Yaw = m.AimYaw = s.Yaw; } // they get on in the next half second (Ox)
        float rx = s.RallyX - x, rz = s.RallyZ - z; if (s.RallyOn >= 0 || rx * rx + rz * rz > 20 * 20) Muster(q, s);
    }

    /// <summary>Twice a second, one thread (from <see cref="StepRides"/>): the crew get on, it takes shells and rounds at a store, picks what its gun shoots at, and drives where its squad is
    /// told; on an attack it stops while it has something to shoot.</summary>
    private void Ox(int t, Squad q)
    {
        var w = _w!; var o = _d.BattleTank; ref var r = ref w.Rides[t]; var truck = FirstTruck + t; ref var b = ref _b[truck]; var gunner = -1;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var m = ref _b[i]; if (!m.Able || m.Broken) continue; if (!m.Riding) { float mx = m.X - b.X, mz = m.Z - b.Z; if (mx * mx + mz * mz > 15 * 15) continue; m.Riding = true; m.Carrier = truck; Do(ref m, Act.Ride); } if (m.Role == Role.Gunner) gunner = i;
        }
        if (q.Able == 0) { Out(t); Kill(truck, Vector3.Zero, 0, 0); return; } // nobody left to drive it: a wreck
        var going = q.Order is Order.Reinforce or Order.Counter or Order.FallBack; float dx = q.GoX - b.X, dz = q.GoZ - b.Z, left = MathF.Sqrt(dx * dx + dz * dz);
        if (going && left < 8) { q.Order = Order.Hold; q.Since = _tick; going = false; }
        // Shells (and the rail gunner's rounds): room for more and a store within supply.fetch: beside it, it takes them; holding with nothing to shoot, it drives there.
        var low = gunner >= 0 && WeaponOf(_b[gunner]) is var gun && (_b[gunner].Mags + _b[gunner].Rounds / (float)Math.Max(1, gun.Magazine)) / (gun.Magazines + 1) < _d.Squads.LowAmmo;
        if ((r.Shells < o.Shells || low) && (_tick - r.CrateAt) * Dt >= o.CrateEvery && Draw(b.X, b.Z, _d.Supply.Fetch, r.Shells < o.Shells ? Good.Shells : Good.Cartridges) is { } store)
        {
            float sx = store.X - b.X, sz = store.Z - b.Z; var by = MathF.Max(KindOf(store).HalfWide, KindOf(store).HalfDeep) + 14;
            if (sx * sx + sz * sz <= by * by)
            {
                r.Shells += TakeShells(store, o.Shells - r.Shells); r.CrateAt = _tick; RefillSmoke(t); /* v0.1.2 (armour W4) */
                if (low && store.Has[(int)Good.Cartridges] - store.Going[(int)Good.Cartridges] > 0) { store.Has[(int)Good.Cartridges]--; w.Out[1, (int)Good.Cartridges]++; ref var g = ref _b[gunner]; g.Load = (byte)Good.Cartridges; g.Many = 1; DealOut(gunner); for (var i = q.First; i < q.First + q.Count; i++) _b[i].Grenades = 0; }
            }
            else if (!going && !r.Mission && !Steered(truck) && !(r.Target >= 0 && _s[r.Target].Alive)) { _task[truck] = new Task { Duty = Duty.Go, X = store.X, Z = store.Z, Node = -1, Other = -1, Way = sx * sx + sz * sz < 60 * 60 ? 0 : 1 + w.Ways.Ask(store.X, store.Z, _tick, b.X, b.Z) }; return; }
        }
        if (Steered(truck)) { r.Target = -1; r.Mission = false; return; } // the hands drive it and aim it
        if (r.Chosen >= 0 && !_s[r.Chosen].Alive) r.Chosen = -1; // v0.1.2 (armour W4): its own bug is dead
        r.Target = q.HoldFire || r.Shells <= 0 || r.Mission || !ArmourGun(t) ? -1 : OxTarget(truck, q);
        var busy = r.Target >= 0 || r.Mission;
        if (!going || r.Mission || q.Order == Order.Counter && busy) { Stand(truck, ref b); return; } // v0.1.2 (armour W4): a fire order on a spot stops it where it is
        if (EscortLags(t, q, truck)) { Stand(truck, ref b); return; } // v0.3.1 (plan 05 M-q step 4): the squad sent with it fell behind: it waits for them (escort.waitMost at most)
        _task[truck] = new Task { Duty = Duty.Go, X = q.GoX, Z = q.GoZ, Node = -1, Other = -1, Way = left < 60 ? 0 : 1 + w.Ways.Ask(q.GoX, q.GoZ, _tick, b.X, b.Z) };
    }

    /// <summary>What the Ox's gun goes for: a bug its crew sees, between battleTank.least and its reach, that the muzzle can see; the big ones (Shovellers, Biers) first, then the nearest.
    /// The one it already has is kept a little longer. -1: nothing.</summary>
    private int OxTarget(int truck, Squad q)
    {
        ref var b = ref _b[truck]; var o = _d.BattleTank; ref readonly var ride = ref _w!.Rides[truck - FirstTruck]; var was = ride.Target; var eye = _g.Walk(b.X, b.Z) + o.MuzzleUp; int one = -1, two = -1, three = -1; float s1 = 1e9f, s2 = 1e9f, s3 = 1e9f;
        var reach = o.Reach * ArmourReach(truck - FirstTruck); /* v0.1.2 (armour W4): its sight and commander */ var mine = ride.Chosen;
        for (var n = 0; n < q.SeenN; n++)
        {
            var t = q.Seen[n]; ref var s = ref _s[t]; if (!s.Alive) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < o.Least || d > reach) continue;
            if (MathF.Atan2((s.Foot + s.Head) * 0.5f - eye, MathF.Max(0.5f, d - o.MuzzleOut)) < -o.PitchDown * MathF.PI / 180) continue; // the gun can't dip onto it (in a hole below): it would be laid on for ever and never fired at
            if (t == mine && !(_cloudN > 0 && Smoked(b.X, b.Z, s.X, s.Z)) && _g.Clear(b.X, eye, b.Z, s.X, (s.Foot + s.Head) * 0.5f, s.Z)) return t; // v0.1.2 (armour W4, B13 gap 7): the bug it was told to attack, while its crew see it and the gun can dip onto it
            if (o.FriendClear > 0 && CountNear(s.X, s.Z, o.FriendClear, Side.Humans) > 0) continue; // v0.3.1 (plan 05 H6): never onto bugs among our men
            var score = d + (s.Kind == VergerKind ? -Vg.TankPull /* v0.3.3 (v033-hill) */ : s.Kind == SnufferKind ? -Sn.TankPull /* v0.3.10 (v0310-rocket-bug) */ : s.Kind is Shoveller or BierKind ? -250 : s.Kind == BeadleKind ? -60 : 0) + (t == was ? -20 : 0);
            if (score < s1) { s3 = s2; three = two; s2 = s1; two = one; s1 = score; one = t; } else if (score < s2) { s3 = s2; three = two; s2 = score; two = t; } else if (score < s3) { s3 = score; three = t; }
        }
        for (var k = 0; k < 3; k++)
        {
            var t = k == 0 ? one : k == 1 ? two : three; if (t < 0) break; ref var s = ref _s[t]; if (_cloudN > 0 && Smoked(b.X, b.Z, s.X, s.Z)) continue;
            if (_g.Clear(b.X, eye, b.Z, s.X, (s.Foot + s.Head) * 0.5f, s.Z)) return t;
        }
        return -1;
    }

    /// <summary>Every tick, one thread (from <see cref="StepRides"/>, before anybody moves): loading, the turret and the gun turn towards the look (driven) or the target, and the crew fire it
    /// once it is on target.</summary>
    private void StepOxen()
    {
        var w = _w!; var first = FirstTruck; var o = _d.BattleTank; float down = -o.PitchDown * MathF.PI / 180, up = o.PitchUp * MathF.PI / 180;
        for (var t = 0; t < TruckSlots; t++)
        {
            ref var r = ref w.Rides[t]; if (!r.BattleTank || r.Lift == Lift.None) continue; var i = first + t; ref var b = ref _b[i]; if (!b.Able) continue;
            r.Cool = MathF.Max(0, r.Cool - Dt); var steered = Steered(i); float yaw, pitch;
            if (steered) { yaw = _steer.Yaw; pitch = _steer.Pitch; }
            else if (r.Mission && float.IsFinite(r.AimX + r.AimZ)) (yaw, pitch) = OxLay(i, r.AimX, _g.Walk(r.AimX, r.AimZ) + 0.3f, r.AimZ); // v0.1.2 (armour W4, B13 gap 7): fire at a spot
            else if (r.Target >= 0 && _s[r.Target].Alive) { ref var s = ref _s[r.Target]; (yaw, pitch) = OxLay(i, s.X, (s.Foot + s.Head) * 0.5f, s.Z); }
            else { r.Target = -1; yaw = b.AimYaw; pitch = 0; }
            r.TurnTo = yaw; var most = TankTraverse(r, o.Traverse, o.Crew) * ArmourTurn(t) * Dt; /* v0.1.2 (B1 2.9, the owner q4): slower short of crew; armour W4: its turret ring and gunner */ b.AimYaw = MathF.IEEERemainder(b.AimYaw + Math.Clamp(Angle(b.AimYaw, yaw), -most, most), MathF.Tau);
            var lift = o.Elevate * Dt; b.AimPitch += Math.Clamp(Math.Clamp(pitch, down, up) - b.AimPitch, -lift, lift);
            if (r.Mission && (r.Shells <= 0 || !ArmourGun(t) && SeatTaken(t, SeatGunner))) { r.Mission = false; continue; } // nothing to fire, or the gun is broken: the order is over
            if (!OxShellStep(t, ref r, steered)) continue; // v0.3.2 (v032-guns, G21): the round in the breech changed to the kind wanted; smoke chosen: the crew fire none at their own targets (Guns032.cs)
            if (steered || r.Target < 0 && !r.Mission || r.Cool > 0 || r.Shells <= 0 || _squads[r.Squad].HoldFire && !r.Mission || !ArmourGun(t)) continue;
            if (MathF.Abs(Angle(b.AimYaw, yaw)) > 0.02f || MathF.Abs(Math.Clamp(pitch, down, up) - b.AimPitch) > 0.02f || pitch < down - 0.02f) { if (r.Mission && pitch < down - 0.02f) r.Mission = false; continue; } // not on target yet, or it can't dip that far
            if (FireOx(i, ref r, b.AimYaw, b.AimPitch, true) && r.Mission && --r.Left <= 0) r.Mission = false;
        }
    }

    /// <summary>The bearing and the gun's pitch from the Ox's muzzle to a point (a flat round: no drop).</summary>
    private (float Yaw, float Pitch) OxLay(int i, float x, float y, float z)
    {
        ref var b = ref _b[i]; var o = _d.BattleTank; float dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var yaw = MathF.Atan2(dx, dz);
        var eye = _g.Walk(b.X, b.Z) + o.MuzzleUp; return (yaw, MathF.Atan2(y - eye, MathF.Max(0.5f, d - o.MuzzleOut)));
    }

    /// <summary>"" when the Ox (hull i) can fire now; else why not, in a few words: no crew, no shells, loading.</summary>
    private string OxWhy(int i)
    {
        if (_w is null || i < FirstTruck || i >= FirstTruck + TruckSlots) return OxNoCrew; ref readonly var r = ref _w.Rides[i - FirstTruck];
        if (!r.BattleTank || r.Lift == Lift.None || !_b[i].Able || _squads[r.Squad].Able == 0) return OxNoCrew; if (r.Shells <= 0) return OxNoShells; if (!ArmourGun(i - FirstTruck)) return OxGunOut; /* v0.1.2 (armour W4) */ if (r.Cool > 0) return OxLoading; return "";
    }

    /// <summary>One round from hull i along yaw and pitch: flat from the muzzle, it stops at the first body or the ground on its way (its reach at most) and bursts there after its flight.
    /// Careful (the crew, not the hands): not when one of ours is the first thing in the way. Emits the Shot (flash) and the Cannon (sound) at the muzzle. One thread.</summary>
    private bool FireOx(int i, ref Ride r, float yaw, float pitch, bool careful)
    {
        ref var b = ref _b[i]; var o = _d.BattleTank; var t = i - FirstTruck; if (r.Shells <= 0 || r.Cool > 0 || !ArmourGun(t)) return false; var loose = ArmourLoose(t); // v0.1.2 (armour W4): a broken breech or barrel, no gunner; a hit barrel throws it wide
        yaw += Bell(ref b.Dice) * 0.0015f * loose; pitch += Bell(ref b.Dice) * 0.001f * loose; var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        float mx = b.X + dir.X * o.MuzzleOut, mz = b.Z + dir.Z * o.MuzzleOut, my = _g.Walk(b.X, b.Z) + o.MuzzleUp + dir.Y * o.MuzzleOut;
        var most = _g.Strike(mx, my, mz, dir, o.Reach); var far = most; var hit = Meets(i, mx, my, mz, dir, most, ref far, -1, 0); var at = hit >= 0 ? far : most;
        if (careful && hit >= 0 && _s[hit].Side == Side.Humans) return false; // one of ours in the way: the crew wait
        var kind = OxLoadedKind(r); var pierce = _d.OxShells.Pierce ?? OxPierce0; // v0.3.2 (v032-guns, G21): the kind in the breech; the slug goes on through, so the crew look further along its line
        if (careful && FriendOnLine(i, mx, my, mz, dir, (hit >= 0 ? far : most) + 3 + (kind == 1 ? MathF.Max(0, pierce.Reach) * Math.Max(0, pierce.Through) : 0))) return false; // v0.1.2 (armour W4; lasers' rule): nobody shoots through our own, the crew's gun neither
        if (careful && at + o.MuzzleOut < o.Least) return false; // something nearer than least got in the way: its burst would reach the crew on the deck, so the crew wait
        var edge = _g.Half - 2; float x = Math.Clamp(mx + dir.X * at, -edge, edge), z = Math.Clamp(mz + dir.Z * at, -edge, edge);
        if (careful && !r.Mission && kind != 3 && o.FriendClear > 0 && CountNear(x, z, o.FriendClear, Side.Humans) > 0) return false; // v0.3.1 (plan 05 H6): the burst would land among our men: the crew wait (smoke hurts nobody)
        r.Shells--; r.Cool = o.Reload * ArmourReload(t); /* v0.1.2 (armour W4): no loader, a hit breech */ Tally.Shots++;
        _h.Add(new Happening(HappeningKind.Shot, _dice.Unit(), b.Id, hit >= 0 ? _b[hit].Id : -1, 3, mx, mz, o.MuzzleUp, dir, o.Calibre));
        _h.Add(new Happening(HappeningKind.Cannon, _dice.Unit(), b.Id, -1, 0, mx, mz, o.MuzzleUp, dir, o.Calibre));
        OxRound(i, kind, x, z, MathF.Max(Dt, at / MathF.Max(50, o.Speed)), hit, mx, my, mz); // the burst: Blast (BattleSim.Fight.cs), the howitzer's kind of shell at the round's own size; v0.3.2: or smoke, or the piercing slug (Guns032.cs)
        Log(b.Id, false, Side.Humans, Choice.Fire, careful ? Why.Nearest : Why.Ordered, x, z, 1); return true;
    }

    /// <summary>The Ox in hand: its panel (shells, loading, the word, speed, hull and turret).</summary>
    private SteerNow OxNow(int i)
    {
        ref var b = ref _b[i]; var o = _d.BattleTank; ref readonly var r = ref _w!.Rides[i - FirstTruck]; var why = OxWhy(i);
        var gunner = GunnerOf(r.Squad); var rounds = gunner >= 0 ? _b[gunner].Rounds : 0; var mags = gunner >= 0 ? _b[gunner].Mags : 0;
        var word = r.Swapping && r.Cool > 0 && r.Shells > 0 ? OxChanging : why.Length > 0 ? why : b.AimPitch <= -o.PitchDown * MathF.PI / 180 + 0.01f && _steer.Pitch < b.AimPitch - 0.05f ? OxTooNear : OxReady; // v0.3.2 (v032-guns): "Changing shells"
        return new SteerNow(b.Id, true, "", rounds, mags, r.Cool > 0 ? Math.Clamp(1 - r.Cool / MathF.Max(0.1f, o.Reload), 0, 1) : 0, 0.0015f, b.Yaw, b.AimYaw, b.AimPitch, MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ),
            r.Shells, Least: o.Least, Reach: o.Reach, OnBearing: MathF.Abs(Angle(b.AimYaw, _steer.Yaw)) < 0.02f, Word: word, ShellKind: r.ShellWant, Loaded: OxLoadedKind(r));
    }

    /// <summary>What a battle tank is doing, for the strip of squads.</summary>
    private string OxDoing(Squad q)
    {
        if (q.Truck < 0 || _w is null) return "Lost"; ref readonly var r = ref _w.Rides[q.Truck - FirstTruck]; if (!r.BattleTank) return "Lost";
        if (r.Target >= 0 || r.Mission || r.Cool > 0 && _tick - q.Opened < 60) return OxFiring; if (r.Shells == 0) return OxNoShells; if (OxWaits(q.Truck - FirstTruck)) return OxWaiting;
        return q.Order switch { Order.Reinforce or Order.FallBack => OxDriving, Order.Counter => OxAttacking, _ => _task[q.Truck].Duty == Duty.Go ? OxFetching : OxHolding };
    }

    /// <summary>v0.3.1 (plan 05 M-q step 4): by vehicle, since when the Ox has waited for its escort (-1: not waiting), and whether it waited escort.waitMost and drives on until they close up.</summary>
    [Save.Made("v0.3.1: a load forgets the wait, harmless")] private int[] _oxWaitAt = []; [Save.Made("v0.3.1: a load forgets the wait")] private bool[] _oxWaitDone = [];
    private bool OxWaits(int t) => (uint)t < (uint)_oxWaitAt.Length && _oxWaitAt[t] >= 0 && !_oxWaitDone[t];

    /// <summary>Plan 05 M-q step 4 (from Ox, one thread): a squad following the Ox has its middle more than escort.lag behind: it halts for them, at most escort.waitMost seconds at a time, then
    /// drives on until they have closed up. Never on a forced order (never overruled).</summary>
    private bool EscortLags(int t, Squad q, int truck)
    {
        if (_oxWaitAt.Length != TruckSlots) { _oxWaitAt = new int[TruckSlots]; Array.Fill(_oxWaitAt, -1); _oxWaitDone = new bool[TruckSlots]; } var e = _d.Escort; ref var b = ref _b[truck];
        var lag = false; var any = false; if (!q.Forced && e.Lag > 0) for (var k = 0; k < Infantry; k++) { var f = _squads[k]; if (f.Follows != q.I || f.Able == 0) continue; any = true; if ((f.X - b.X) * (f.X - b.X) + (f.Z - b.Z) * (f.Z - b.Z) > e.Lag * e.Lag) lag = true; }
        if (!lag) { _oxWaitAt[t] = -1; _oxWaitDone[t] = false; return false; } if (!any || _oxWaitDone[t]) return false;
        if (_oxWaitAt[t] < 0) _oxWaitAt[t] = (int)_tick; if (_tick - _oxWaitAt[t] >= e.WaitMost * ISimView.TicksPerSecond) { _oxWaitDone[t] = true; return false; } return true;
    }

    /// <summary>The Ox's share of shells aboard, for the strip of squads.</summary>
    private float OxShells(Squad q) => q.Truck >= 0 && _w is not null && _w.Rides[q.Truck - FirstTruck].BattleTank ? Math.Clamp(_w.Rides[q.Truck - FirstTruck].Shells / (float)Math.Max(1, _d.BattleTank.Shells), 0, 1) : 0;

    /// <summary>The Ox is lost while its crew still stand: they get out beside it, and are an ordinary small squad from then on (VEHICLES.md: "When it dies they get out and run").</summary>
    private void OxBailOut(int truck, Squad q)
    {
        ref var b = ref _b[truck]; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Riding && _b[i].Carrier == truck) Down(i, b.X, b.Z, b.Yaw);
        if (q.Able > 0) { q.Trade = Trade.Soldiers; q.Order = Order.Hold; q.Since = _tick; Lost(); }
    }
    // ---- v0.1.2 (armour W4, B13 gap 7): the Ox attacks one chosen bug and fires at a spot

    /// <summary>The Ox's squad: an attack order on a bug makes that bug its own target while its crew see it; Fire (G) puts its shells on a spot, flat from its gun, Cease ends that;
    /// smoke is its crew's own (they throw it by themselves). Anything that moves it ends the fire. True: the order was the Ox's.</summary>
    private bool OxOrder(Squad q, in Told o)
    {
        if (_w is null || q.Truck < 0) return false; ref var r = ref _w.Rides[q.Truck - FirstTruck]; if (!r.BattleTank) return false;
        switch (o.Kind)
        {
            case OrderKind.Fire or OrderKind.Smoke:
            {
                if (!float.IsFinite(o.X + o.Z + o.ToX + o.ToZ)) return true; var (x, z) = FireSpot(o); r.Mission = true; r.AimX = x; r.AimZ = z; r.Left = Salvos(o.What); r.Chosen = -1; r.Target = -1;
                r.MissionKind = o.Kind == OrderKind.Smoke ? (byte)3 : (byte)0; Log(_b[q.Truck].Id, false, Side.Humans, Choice.Fire, Why.Ordered, x, z, 1); return true; // v0.3.2 (v032-guns, G21): Shift+G: smoke rounds on the spot
            }
            case OrderKind.Shell: r.ShellWant = (byte)Math.Clamp(o.What, 0, 3); return true; // v0.3.2 (v032-guns, G21): the kind its crew load from now on (0: their own choice)
            case OrderKind.Cease: r.Mission = false; return true;
            case OrderKind.Attack: r.Mission = false; r.Chosen = ChosenBug(q, o.X, o.Z); return false;
            case OrderKind.Move or OrderKind.Back or OrderKind.Stop or OrderKind.Patrol or OrderKind.Follow: r.Mission = false; r.Chosen = -1; return false;
            default: return false;
        }
    }

    /// <summary>The Ox's ride for a squad number, or -1 (the truck place).</summary>
    private int OxOf(int group) => _w is null || (uint)group >= (uint)Infantry || _squads[group] is not { Trade: Trade.Tank, Truck: >= 0 } q || !_w.Rides[q.Truck - FirstTruck].BattleTank ? -1 : q.Truck - FirstTruck;

    /// <summary>"" when the Ox can fire at the ground at X, Z (near enough, not too near, its gun able to dip onto it); else why not.</summary>
    private string OxSpotWhy(int t, float x, float z)
    {
        var i = FirstTruck + t; var why = OxWhy(i); if (why.Length > 0 && !ReferenceEquals(why, OxLoading)) return why; ref var b = ref _b[i]; var o = _d.BattleTank;
        float dx = x - b.X, dz = z - b.Z, d2 = dx * dx + dz * dz; if (d2 < o.Least * o.Least) return OxTooNear; if (d2 > o.Reach * o.Reach) return TankTooFar;
        var (_, pitch) = OxLay(i, x, _g.Walk(x, z) + 0.3f, z); return pitch < -o.PitchDown * MathF.PI / 180 ? OxTooNear : "";
    }

    /// <summary>What the player would get from a fire order to an Ox: its gun's flight and spread, shells, bugs and ours near the spot.</summary>
    private FireGuess OxGuess(int t, in Told fire)
    {
        if (fire.Kind is OrderKind.FireHold or OrderKind.FireWalk) return new FireGuess(false, GunPitsOnly, 0, 0, 0, 0, 0, 0, false, 0, 0); // v0.3.2 (v032-guns): a flat gun holds no line
        ref readonly var r = ref _w!.Rides[t]; ref var b = ref _b[FirstTruck + t]; var o = _d.BattleTank; var (x, z) = FireSpot(fire); var why = OxSpotWhy(t, x, z);
        if (fire.Kind == OrderKind.Smoke) { var wide = MathF.Max(1, (_d.OxShells.Smoke ?? OxSmoke0).Wide); var cloud = new LandMark(new Vector2(x, z), new Vector2(0, 1), wide, 0, 0, MarkShape.Disc); float sx = x - b.X, sz = z - b.Z; return new FireGuess(why.Length == 0, why, r.Cool + MathF.Sqrt(sx * sx + sz * sz) / MathF.Max(50, o.Speed), wide * 0.5f, Math.Min(r.Shells, Salvos(fire.What)), r.Shells, 0, 0, Watched(x, z), 0, 0, cloud, 0); } // v0.3.2 (G21): its smoke round: the cloud's width
        float dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var mark = OxMark(t, x, z); var can = why.Length == 0;
        var turn = MathF.Abs(Angle(b.AimYaw, MathF.Atan2(dx, dz))) / MathF.Max(0.01f, TankTraverse(r, o.Traverse, o.Crew) * MathF.Max(0.05f, ArmourTurn(t)));
        return new FireGuess(can, can ? "" : why, MathF.Max(r.Cool, turn) + d / MathF.Max(50, o.Speed), mark.Wide * 0.5f, Math.Min(r.Shells, Salvos(fire.What)), r.Shells, Inside(mark, 0, Side.Bugs), Inside(mark, Root3(o.RoundKg) * _d.Burst.Far, Side.Humans), Watched(x, z), 0, 0, mark, Root3(o.RoundKg) * _d.Burst.Far); // v0.3.1 (plan 05 H6): ours near the mark, by the burst's own reach
    }
    private static float Root3(float kg) => MathF.Cbrt(MathF.Max(0.01f, kg));

    /// <summary>The Ox's mark at X, Z: a small circle, its gun's spread at that range (a hit barrel wider).</summary>
    private LandMark OxMark(int t, float x, float z) { ref var b = ref _b[FirstTruck + t]; var d = MathF.Sqrt((x - b.X) * (x - b.X) + (z - b.Z) * (z - b.Z)); return new LandMark(new Vector2(x, z), new Vector2(0, 1), MathF.Max(2, d * 0.006f * ArmourLoose(t)), 0, 0, MarkShape.Disc); }

    /// <summary>What an Ox's fire order has come to.</summary>
    private FireNow OxFireNow(int t)
    {
        ref readonly var r = ref _w!.Rides[t]; if (!r.Mission) return default; var o = _d.BattleTank;
        return new FireNow(true, r.MissionKind == 3 /* v0.3.2 (v032-guns): smoke rounds */, Watched(r.AimX, r.AimZ), r.AimX, r.AimZ, r.AimX, r.AimZ, 0, r.Cool, MathF.Max(0.1f, o.Reload), r.Left == int.MaxValue ? -1 : r.Left, OxMark(t, r.AimX, r.AimZ));
    }
}
