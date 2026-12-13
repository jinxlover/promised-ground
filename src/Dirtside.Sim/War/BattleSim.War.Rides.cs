using System.Numerics;

namespace Dirtside.Sim.Battle;

// Squads ride in trucks. The player orders nothing: a squad told to move far, with no enemy near, is fetched by the nearest empty truck, one truck for a squad. They get out near the
// place, when an enemy is near, when they are told something else, and when the truck is destroyed. Who finds no truck walks. Wheels wear roads, and on a road everybody's trucks are faster.
public sealed partial class BattleSim
{
    internal enum Lift : byte { None, Coming, Boarding, Driving }
    /// <summary>What one truck does for a squad. Holds: boarded by order (BattleSim.War.Garrison.cs): it waits for them, then goes where they are told.</summary>
    internal struct Ride
    {
        public Lift Lift; public int Squad, Since; /* Armed: a gun truck, never given up (BattleSim.War.Armed.cs); CrateAt: when it last took a crate */ public bool Armed; public int CrateAt;
        /// <summary>Plough: a Plough, the Engineers' digging machine (BattleSim.War.Plough.cs). Holds: the squad that boarded it by order, or -1.</summary>
        public bool Plough; [Dirtside.Sim.Save.Starts(-1)] public int Holds = -1;
        /// <summary>Build 4: GunTank: a howitzer tank (gunTank in war.json; the steer-rules track drives it). BattleTank: the Ox (battleTank; the ox track).</summary>
        public bool GunTank, BattleTank;
        /// <summary>The howitzer tank (BattleSim.War.GunTank.cs): shells aboard; seconds until loaded; the tick since which the hull has stood still; a fire mission (Mission) at AimX, AimZ
        /// with Left salvos still to come (int.MaxValue: until told); the last spot it fired at and how many of its shells somebody watched land there (Ranged); TurnTo: the bearing the turret wants.</summary>
        public int Shells; public float Cool; public int StillSince; public bool Mission; public float AimX, AimZ; public int Left; public float LastX, LastZ; public int Ranged; public float TurnTo;
        /// <summary>v0.1.6 (crews): the howitzer tank's crew: seconds they have been making ready for a fire mission's next shell (Hold; it leaves at gunCrew.ready) and the tick of its last shot.</summary>
        public float Hold; [Dirtside.Sim.Save.Starts(-100000)] public int ShotAt = -100000;
        /// <summary>The Ox (BattleSim.War.Tank.cs): the bug its gun is laid on (a place in the body list), or -1. Shells, Cool, CrateAt and TurnTo serve it as they serve the howitzer tank.</summary>
        [Dirtside.Sim.Save.Starts(-1)] public int Target = -1;
        /// <summary>v0.1.2 (armour W4, B13 gap 7): the Ox's own bug from an attack order on it (a place in the body list), its target while its crew see it; -1: none. The Ox's fire at a
        /// spot uses Mission, AimX, AimZ and Left as the howitzer tank's do.</summary>
        [Dirtside.Sim.Save.Starts(-1)] public int Chosen = -1;
        /// <summary>Build 5 (C0). The Sower (sower W3): Legs 0 up, 1 going down, 2 down, 3 going up; RocketsLeft in the rack; Rippling: a salvo is leaving. The Plough (plough W4): its arm's aim,
        /// AimYaw and AimPitch (radians; NaN: stowed, nothing aimed yet), and ArmPhase 0..1 through a scoop.</summary>
        public byte Legs; public int RocketsLeft; public bool Rippling; [Dirtside.Sim.Save.Starts(float.NaN)] public float AimYaw = float.NaN; [Dirtside.Sim.Save.Starts(float.NaN)] public float AimPitch = float.NaN; public float ArmPhase;
        /// <summary>v0.3.2 (v032-guns, G04): a Hold line laid by the Sower or the howitzer tank (BattleSim.War.Guns032.cs): Holding, the trip line from TripA to TripB and the band TripDepth
        /// back from it to the spot, and when a seen bug last crossed it (s); HoldForce: given with ours inside (accepted). The spot is AimX, AimZ (a Sower's line: LastX, LastZ to AimX, AimZ).</summary>
        public bool Holding, HoldForce; public float TripAX, TripAZ, TripBX, TripBZ, TripDepth; [Dirtside.Sim.Save.Starts(-100000f)] public float TripAt = -100000;
        /// <summary>v0.3.2 (v032-guns, G21): the Ox's shells: ShellWant 0 the crew's choice, 1 piercing, 2 blast, 3 smoke; Loaded the kind in the breech (0 read as blast); MissionKind the kind a
        /// fire order asked for (0 the chosen one, 3 smoke from Shift+G); Swapping: the round in the breech is being changed (the word "Changing shells").</summary>
        public byte ShellWant, Loaded, MissionKind; public bool Swapping;
        /// <summary>v0.3.4 (contract; v034-thatch, B04): Thatch: the anti-air vehicle; Sky: its mount (the sky mount rule, BattleSim.War.SkyGun.cs). Its rounds aboard are Shells.</summary>
        public bool Thatch; public SkyMount Sky = new();
        public Ride() { }
        public static Ride[] Many(int n) { var a = new Ride[n]; Array.Fill(a, new Ride()); return a; }
    }

    private int FirstTruck => _squads[Infantry + _tubes.Length].First;
    /// <summary>A truck that may be taken for a squad: there, whole and empty. (Whoever gives trucks work may be stricter.)</summary>
    private bool CanLift(int truck) => _b[truck].Able && _b[truck].Role == Role.Driver && _b[truck].Load == 0 && _w!.Rides[truck - FirstTruck].Lift == Lift.None && !Tipped(truck); // v031-melee: never one on its side
    private Lift LiftOf(Squad q) => q.Truck < 0 || _w is null ? Lift.None : _w.Rides[q.Truck - FirstTruck].Lift;
    private float Wheels(in Body b) => _d.Kinds[b.Kind].Run * (1 + _d.March.RoadFaster * _w!.Ways.Road(b.X, b.Z));

    /// <summary>Twice a second, one thread. Every tick first: bunkers and trucks entered by order (BattleSim.War.Garrison.cs).</summary>
    private void StepRides()
    {
        StepDrive(); /* v0.1.2 (drive W3): hits, plans, ruts (War/BattleSim.War.Drive.cs) */ StepGarrison(); StepGunTanks(); /* every tick: turrets turn, guns load and fire (BattleSim.War.GunTank.cs) */ StepOxen(); /* and the Ox's (BattleSim.War.Tank.cs) */ StepThatches(); /* v0.3.4 (v034-thatch): the Thatches' sky mounts (BattleSim.War.Thatch.cs) */ StepSowers(); /* Build 5: the Sowers' legs, racks, ripples and loading (BattleSim.War.Armed.cs) */ StepArmour(); /* v0.1.2 (armour W4): parts, seats, fires, smoke and mending (BattleSim.War.Armour.cs) */ if (_tick % 10 != 3) return; WreckWorn(); /* Build 5: worn to a wreck (war.json vehicleLooks.wreckAt) */ var w = _w!; var m = _d.March; var first = FirstTruck; for (var t = 0; t < TruckSlots; t++)
        {
            ref var r = ref w.Rides[t]; ref var b = ref _b[first + t]; /* v0.1.2 (drive W3): roads and ruts are worn in the ruts pass (Drive.cs) */ if (r.Lift == Lift.None) continue; var q = _squads[r.Squad]; if (!b.Able || q.Truck != first + t) { Out(t); continue; } if (r.Armed) { Armed(t, q); continue; } if (r.GunTank) { GunTank(t, q); continue; } if (r.BattleTank) { Ox(t, q); continue; } if (r.Thatch) { Thatch(t, q); continue; } /* v0.3.4 (v034-thatch) */ if (r.Plough) { Plough(t, q); continue; } if (r.Holds >= 0) { Ferry(t, q); continue; } // boarded by order: it goes where they are told
            float dx = q.GoX - b.X, dz = q.GoZ - b.Z, left = MathF.Sqrt(dx * dx + dz * dz), sx = q.X - b.X, sz = q.Z - b.Z, off = MathF.Sqrt(sx * sx + sz * sz); if (q.Able == 0 || q.Order != Order.Reinforce || !CalmAt(b.X, b.Z, Side.Humans)) { Out(t); continue; }
            switch (r.Lift)
            {
                case Lift.Coming: _task[first + t] = new Task { Duty = Duty.Go, X = q.X, Z = q.Z, Node = -1, Other = -1, Way = off < 60 ? 0 : 1 + w.Ways.Ask(q.X, q.Z, _tick, b.X, b.Z) }; if (off < 14) { r.Lift = Lift.Boarding; r.Since = _tick; } else if (_tick - r.Since > 2400) Out(t); break;
                case Lift.Boarding: { var aboard = 0; var fit = 0; for (var i = q.First; i < q.First + q.Count; i++) { if (!_b[i].Able || _b[i].Broken) continue; fit++; if (_b[i].Riding) aboard++; } if (aboard < fit && _tick - r.Since < m.Boarding * ISimView.TicksPerSecond) break; if (aboard == 0) { Out(t); break; } r.Lift = Lift.Driving; r.Since = _tick; goto case Lift.Driving; }
                case Lift.Driving: if (left < m.GetOut || left < m.GetOut * 4 && b.Held > 3) { Out(t); break; } _task[first + t] = new Task { Duty = Duty.Go, X = q.GoX, Z = q.GoZ, Node = -1, Other = -1, Way = 1 + w.Ways.Ask(q.GoX, q.GoZ, _tick, b.X, b.Z) }; break;
            }
        }
        // v0.1.2 (economy W1, the owner: "player-controlled troop transports"): no transport fetches a squad by itself any more; a squad boards one by order (Garrison.cs).
    }

    /// <summary>Everybody gets down beside the truck, and it is free again. v0.1.2 (drive W3): everybody on it (a band's squads ride one transport); <paramref name="tailgate"/>: out over the
    /// tailgate behind it, in a short fan (Unload).</summary>
    private void Out(int t, bool tailgate = false)
    {
        ref var r = ref _w!.Rides[t]; var truck = FirstTruck + t; r = new Ride(); ref var b = ref _b[truck];
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Truck != truck) continue; q.Truck = -1; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Riding && _b[i].Carrier == truck) { if (tailgate) DownBehind(i, b); else Down(i, b.X, b.Z, b.Yaw); } }
    }

    /// <summary>v0.1.2 (drive W3): off over the tailgate: behind the truck, four abreast, by his seat.</summary>
    private void DownBehind(int i, in Body truck)
    {
        ref var m = ref _b[i]; var door = Tailgate(truck); float hx = MathF.Sin(truck.Yaw), hz = MathF.Cos(truck.Yaw); var col = m.Slot % 4 - 1.5f; var row = m.Slot / 4; var gap = MathF.Max(1.1f, _d.Squads.PostGap); // v0.3.1 (plan 05 M-a): squads.postGap apart, not a tight block
        float x = door.X - hx * (1.2f + row * gap) - hz * col * gap, z = door.Y - hz * (1.2f + row * gap) + hx * col * gap;
        if (_g.Stuck(x, z)) { Down(i, truck.X, truck.Z, truck.Yaw); return; } m.Riding = false; m.Carrier = -1; if (m.Where == 4) { m.Where = 0; m.Within = -1; } m.VX = m.VZ = 0; m.X = m.LastX = x; m.Z = m.LastZ = z; m.Yaw = m.AimYaw = truck.Yaw + MathF.PI; m.SinceMoved = m.Held = 0; Do(ref m, Act.Idle);
    }
    private void Down(int i, float x, float z, float yaw) { ref var m = ref _b[i]; m.Riding = false; m.Carrier = -1; if (m.Where == 4) { m.Where = 0; m.Within = -1; } m.VX = m.VZ = 0; for (var n = 0; n < 8; n++) { var a = yaw + 0.6f + m.Slot * 0.571f + n * 0.785f; float px = x + 3.1f * MathF.Sin(a), pz = z + 3.1f * MathF.Cos(a); if (_g.Stuck(px, pz)) continue; m.X = px; m.Z = pz; break; } m.LastX = m.X; m.LastZ = m.Z; m.SinceMoved = m.Held = 0; Do(ref m, Act.Idle); }

    /// <summary>A truck is destroyed: those on it are thrown out, and hurt. From an Ox they get out (<see cref="OxBailOut"/>). Build 5 (C11): a truck, a Sower or a Plough then becomes a wreck
    /// that stays until it is cleared (BattleSim.War.Wrecks.cs), and its truck place is free at once.</summary>
    private void Thrown(int truck)
    {
        if (truck < FirstTruck || truck >= FirstTruck + TruckSlots) return;
        if (_w!.Rides[truck - FirstTruck].Lift != Lift.None)
        {
            var q = _squads[_w.Rides[truck - FirstTruck].Squad];
            if (_w.Rides[truck - FirstTruck].BattleTank || _w.Rides[truck - FirstTruck].Thatch) OxBailOut(truck, q); /* the Ox (and v0.3.4's Thatch): its crew get out (BattleSim.War.Tank.cs) */
            else
            {
                for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Riding && _b[i].Carrier == truck) { Down(i, _b[truck].X, _b[truck].Z, _b[truck].Yaw); HurtPerson(i, _b[i].Full * _b[i].Dice.Range(0.1f, 1.2f), new Vector3(0, 3, 0), 0.1f, 0.5f, _d.People.DownBlast, 0, LossCause.Vehicles); }
                // v0.3.1 (plan 05 M-b): a wrecked Sower's or howitzer tank's crew on foot are soldiers, a Plough's Engineers, as the Ox's are: the sergeant, falling back, cover.
                ref readonly var rd = ref _w.Rides[truck - FirstTruck]; if (rd.Armed || rd.GunTank || rd.Plough) { q.Trade = rd.Plough ? Trade.Engineers : Trade.Soldiers; q.Order = Order.Hold; q.Since = _tick; Lost(); }
            }
            Out(truck - FirstTruck);
        }
        Wrecked(truck);
    }

    /// <summary>Build 5 (item 7): where seat <paramref name="seat"/> of a truck's benches is, metres forward of its middle and to its right (bodies.json "benches"). Seat 0 is the sergeant's,
    /// last on the right bench by the tailgate; then the rest of the right bench from the front, then the left bench from the front. More men than seats stand between the benches.</summary>
    internal Vector2 Bench(int seat)
    {
        var d = _d.Benches; var right = Math.Clamp(d.Right, 0, Math.Max(1, d.Seats)); var seats = Math.Max(1, d.Seats);
        if (seat >= seats) return new Vector2(d.Front - (seat - seats) % Math.Max(1, seats - right) * d.Pitch, 0);
        if (seat == 0 && right > 0) return new Vector2(d.Front - (right - 1) * d.Pitch, d.Side);
        return seat < right ? new Vector2(d.Front - (seat - 1) * d.Pitch, d.Side) : new Vector2(d.Front - (seat - right) * d.Pitch, -d.Side);
    }

    /// <summary>Build 5 (item 7): where men climb into a truck: behind it, over the tailgate (bodies.json benches.door).</summary>
    private Vector2 Tailgate(in Body truck) => new(truck.X - MathF.Sin(truck.Yaw) * _d.Benches.Door, truck.Z - MathF.Cos(truck.Yaw) * _d.Benches.Door);

    /// <summary>A soldier on a truck. Writes only himself.</summary>
    private void RidesAlong(ref Body b) { ref var s = ref _s[b.Carrier]; if (!s.Alive) { b.Riding = false; b.Carrier = -1; if (b.Where == 4) { b.Where = 0; b.Within = -1; } return; } float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw); var seat = Bench(b.Slot);
        if (b.Act == Act.Board && b.ActTime < ClimbSeconds) { var door = Tailgate(_b[b.Carrier]); var share = b.ActTime / ClimbSeconds; float sx = s.X + n * seat.X - c * seat.Y, sz = s.Z + c * seat.X + n * seat.Y; b.X = b.LastX = door.X + (sx - door.X) * share; b.Z = b.LastZ = door.Y + (sz - door.Y) * share; b.VX = s.VX; b.VZ = s.VZ; b.Yaw = b.AimYaw = s.Yaw; b.Press = 0; b.Up = false; b.Job = BodyJob.Boarding; return; } /* v0.1.2 (drive W3): he climbs in over the tailgate (Act.Board) */
        float f = seat.X, r = seat.Y; /* Build 5: on the benches (bodies.json benches) */ b.X = b.LastX = s.X + n * f - c * r; b.Z = b.LastZ = s.Z + c * f + n * r; /* the truck's right is (-cos, sin), as the model's +Z */ b.VX = s.VX; b.VZ = s.VZ; b.Yaw = b.AimYaw = s.Yaw; b.Press = 0; b.Up = false; Do(ref b, Act.Ride); b.Job = BodyJob.Riding; }

    /// <summary>A soldier whose squad is being fetched: he waits, then gets in. Writes only himself. False: he does as ordinary. v0.1.2 (drive W3, the owner: "men queuing up to get
    /// in"): boarded by order, his squad (and band mates on the same transport) line up behind the tailgate in the order they are let in, and each climbs in when his turn comes.</summary>
    private bool Boards(int i, ref Body b, Squad q)
    {
        var lift = LiftOf(q); if (lift == Lift.Coming) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return true; } if (lift != Lift.Boarding) return false; ref var s = ref _s[q.Truck]; if (!s.Alive) return false; var door = Tailgate(_b[q.Truck]); float dx = door.X - b.X, dz = door.Y - b.Z; if (dx * dx + dz * dz > 40 * 40) return false; // Build 5: in over the tailgate
        if (!Ordered(q)) { if (dx * dx + dz * dz < 3.6f * 3.6f) { b.Riding = true; b.Carrier = q.Truck; b.Act = Act.Ride; b.ActTime = 0; b.Where = 4; b.Within = q.Truck; return true; } GoTo(i, ref b, door.X, door.Y, -1, _d.Kinds[b.Kind].Run * b.Pace, 1.5f); Do(ref b, Act.Run); return true; }
        // His place in the queue: those of the same transport not yet aboard who stand before him (squad by squad, seat by seat), one pace apart behind the tailgate.
        var truck = q.Truck; var place = 0; for (var k = 0; k < Infantry; k++) { var o = _squads[k]; if (o.Truck != truck || o.I > q.I) continue; for (var j = o.First; j < o.First + o.Count; j++) { if (o.I == q.I && j >= i) break; ref readonly var m = ref _b[j]; if (m.Able && !m.Riding && !m.Broken && !m.Asleep) place++; } }
        ref readonly var v = ref _b[truck]; float hx = MathF.Sin(v.Yaw), hz = MathF.Cos(v.Yaw); float qx = door.X - hx * (0.6f + place * 0.9f), qz = door.Y - hz * (0.6f + place * 0.9f); b.Job = BodyJob.Boarding;
        if (GoTo(i, ref b, qx, qz, -1, _d.Kinds[b.Kind].Run * b.Pace, 0.5f)) { Move(i, ref b, 0, 0, false); b.Yaw = Turn(b.Yaw, v.Yaw, 4 * Dt); Do(ref b, Act.Idle); } else Do(ref b, place > 0 && dx * dx + dz * dz < 64 ? Act.Walk : Act.Run); return true; // StepGarrison lets the first in every board.each seconds
    }

    /// <summary>v0.1.2 (drive W3): seconds a man takes to climb in over the tailgate (war.json board.each: the next is let in after him).</summary>
    private float ClimbSeconds => MathF.Max(0.3f, _d.Board.Each * 1.5f);

    /// <summary>A vehicle's body for one tick (body threads; writes only itself). v0.1.2 (drive W3): every vehicle, through the drive model (War/BattleSim.War.Drive.cs): sent somewhere
    /// (Duty.Go) it drives there by its way; boarding it waits; told Unload it stops; else it stands (and turns to a facing told). False: not a vehicle.</summary>
    private bool Drives(int i, ref Body b)
    {
        if (!IsVehicle(i)) return false; var t = i - FirstTruck; ref var d = ref _drive[t]; if (d.Id != b.Id) DriveFresh(t, b.Id); var lift = _w!.Rides[t].Lift; ref var task = ref _task[i];
        if (d.Unload || lift == Lift.Boarding) { DriveHold(i, ref b); Do(ref b, Act.Idle); b.Job = BodyJob.Waiting; return true; }
        if (_stripRed != 0 && DrivesOffPlate(i, b, task, out var off)) { if (DriveTo(i, ref b, off.X, off.Y, DriveNear)) { Do(ref b, Act.Idle); if (b.Job != BodyJob.Stuck) b.Job = BodyJob.Idle; } else Do(ref b, Act.Run); return true; } // v0.3.10: off an airstrip whose lamps are red
        if (task.Duty == Duty.Go)
        {
            var near = lift == Lift.Coming ? 8 : lift != Lift.None ? 5 : 3;
            if (DriveTo(i, ref b, task.X, task.Z, near)) { Do(ref b, Act.Idle); if (b.Job != BodyJob.Stuck) b.Job = BodyJob.Idle; if (d.Cant) task = new Task { Duty = Duty.Hold, X = b.X, Z = b.Z, Node = -1, Other = -1 }; } else Do(ref b, Act.Run);
            return true;
        }
        DriveHold(i, ref b); Do(ref b, MathF.Abs(d.V) > 0.3f ? Act.Run : Act.Idle); b.Job = d.Says == DriveSaysCant ? BodyJob.Stuck : BodyJob.Idle; return true;
    }
}
