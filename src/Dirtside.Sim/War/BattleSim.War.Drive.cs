using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.1.2 (drive W3; plan B12 2.1-2.7, 2.9-2.11, B13 gaps 1, 2, 3, 15; board q40, q41, q52-q57). OWNER: the drive track. Vehicles drive for real in the rules.
// Every vehicle (the CX-12 Troop Transport, the Sower, the Construction Vehicle, the howitzer tank, the Ox) moves only through DriveStep: a kinematic model with its own speed along
// its nose. Wheels (data drive.json: a wheelbase) steer their front wheels and turn through an arc (yaw rate = speed x tan(steer) / wheelbase), never on the spot; a bend taken
// faster than the grip allows runs wide. Tracks (a gauge) turn by running one track faster than the other, and pivot on the spot. The ground decides how fast: slopes (too steep
// up or across is refused: nothing ever tips over; downhill it runs a little faster, braked at downMost), rough ground, soft ground and bog (mud only slows, down to a crawl, never stuck for good), roads, trenches (crossed at a crawl
// where no wider along the way than the kind's trenchGap: trucks the narrow ones, tanks and the Construction Vehicle wider; they dip through harmlessly), wire and traps (the
// defences' GroundSlow hook). Vehicles are boxes (long x wide): men and bugs are pushed out of the box (BattleSim.Move.cs), vehicles and walls stop them, big bugs are rammed,
// small bugs run down; our own men are hurt only by a vehicle driven by hand faster than a walk (board q52). Computer drivers plan their way on a grid round them with room for
// their width (PlanWay: buildings grown by half the width, closed water, slopes, deep holes, bog and trenches too wide; men in the way cost more), look ahead along it, slow
// before bends and bad ground, make three-point turns, wait for men ahead and creep on after waitMost, back up and try again when stuck, and give up ("Can't get there") after
// their tries, so nothing loops for ever. Reverse (an order: button and key, board q40) backs it along its way with the nose kept; a move a short way behind backs up by itself
// (reverseNear, board q41); Fall back backs its first stretch; Face turns a stopped vehicle (tracks pivot, wheels shuffle). Sent with men on foot it keeps to their pace (B13 15).
// Ruts (board q56): plain, pressed into the Earth twice a second on one thread, fading like foot paths, oldest first.
// Threads: DriveTo, DriveHand and DriveStep run on the body threads and write only their own vehicle (body, Drive slot, task, hit list). Plans, hits and ruts are one thread
// (StepDrive, every tick before anybody moves). Nothing is allocated after the first tick.
public sealed partial class BattleSim
{
    /// <summary>One vehicle's driving, by truck slot (saved).</summary>
    internal struct DriveState
    {
        /// <summary>The body this is for: a new vehicle in the slot starts afresh.</summary>
        public int Id;
        /// <summary>V: speed along its nose (m/s, below 0 backing). Steer: the front wheels' angle (rad; above 0 the yaw grows). YawRate (rad/s). Left, Right: the tracks' speeds.
        /// Slip: how much faster the wheels or tracks run than the ground goes by (0 none). Bog: 0..1 how far it has sunk in. Pitch, Roll: of the hull on the ground (rad).</summary>
        public float V, Steer, YawRate, Left, Right, Slip, Bog, Pitch, Roll;
        /// <summary>The land's wetness where it was last read, and the tick it was read.</summary>
        public float Wet; public int WetAt;
        /// <summary>The goal it drives to (HasGoal), how near counts, and whether it backs there (Gear -1) or drives (1).</summary>
        public bool HasGoal; public float GoalX, GoalZ; public sbyte Gear;
        /// <summary>Its way: Plan 0 none, 1 wanted, 2 have, 3 failed; WayN points in its buffer, WayAt the next; PlannedAt the tick; Partial: the way ends short of the goal.</summary>
        public byte Plan; public int WayN, WayAt, PlannedAt; public bool Partial;
        /// <summary>A manoeuvre: Turn 0 none, 1 backing on full lock, 2 forward on full lock (a three-point turn, a try, or turning to Face); TurnLeft: metres of the stage left;
        /// TurnSide: which way the nose swings; Turns: how many this move.</summary>
        public byte Turn; public float TurnLeft, TurnSide; public int Turns;
        /// <summary>Headway: Tries made, seconds without headway, the way point it was at and how far from it.</summary>
        public int Tries; public float NoHead, ToWay; public int WayBest;
        /// <summary>v0.3.1 (contract; v031-melee, plan 07 A.8): a shove from a charging big bug (m/s, worn off by its grip; its own driving is cut while over charge.shoveStill); its roll about
        /// the far wheels' edge (Tip rad, + to its right; TipRate rad/s); how it lies (0 wheels, 1 side, 2 roof: not Body.Over); team-seconds of righting done.</summary>
        public float ShoveX, ShoveZ, Tip, TipRate; public byte Lies; public float RightWork;
        /// <summary>v031-melee (plan 07 A.8): the bug that rolled it (its place + 1, 0 none) and that charge's Start (riders thrown and men under it are marked struck by it); TipOver: it
        /// has passed its balance (riders thrown); Righting: its last rightRoll seconds back onto its wheels.</summary>
        public int TipBy, TipStart; public bool TipOver, Righting;
        /// <summary>Men in the way: seconds waited for them, and seconds since they were last there. Cant: it gave up ("Can't get there"); CantSaid: the one-thread pass has ended its order.</summary>
        public float Waited, Clear; public bool Cant, CantSaid;
        /// <summary>Reverse told (Ordered) to RevX, RevZ; BackLeft: metres Fall back still backs. Face: a facing told (FaceYaw). Unload: everyone out once it stands.</summary>
        public bool Ordered; public float RevX, RevZ, BackLeft; public bool HasFace; public float FaceYaw; public bool Unload;
        /// <summary>Sent with men on foot: their pace (m/s, 0 none) and the tick the order came (resolved in its next step).</summary>
        public float PaceCap; public int PaceAt;
        /// <summary>Ruts: the last points pressed, left and right, and whether there are any.</summary>
        public float RutLX, RutLZ, RutRX, RutRZ; public bool Rutted;
        /// <summary>Driven by hand this tick. Says: what its label adds (DriveSays).</summary>
        public bool Hand; public byte Says;
    }

    /// <summary>A hit found while a vehicle moved, applied in one thread: 1 a man or small bug run down, 2 a big bug rammed, 3 another vehicle rammed, 4 a wall or building rammed.</summary>
    private struct DriveHit { public byte Kind; public int Other; public float Speed, X, Z; }
    /// <summary>A vehicle's box as the table was made (every tick): middle, nose (sin, cos of its yaw), half its length and width, speed, mass; Live: there and whole.</summary>
    private struct VBox { public float X, Z, S, C, HL, HW, VX, VZ, Mass; public bool Live; }

    private const int DriveWayMost = 48, DriveHitsEach = 8, DriveSaysReversing = 1, DriveSaysWaiting = 2, DriveSaysCant = 3, DriveSaysTurning = 4, DriveSaysBogged = 5;
    private const float Gravity = 8.83f;
    private readonly DriveState[] _drive = new DriveState[TruckSlots];
    /// <summary>Each slot's way: DriveWayMost points of x, z and a mark (1: a trench is crossed to get there).</summary>
    private readonly float[] _driveWay = new float[TruckSlots * DriveWayMost * 3];
    [Save.Made("filled on the body threads and emptied before the next tick moves")] private readonly DriveHit[] _driveHits = new DriveHit[TruckSlots * DriveHitsEach];
    [Save.Made("the same")] private readonly int[] _driveHitN = new int[TruckSlots];
    [Save.Made("worked out with the table every tick")] private readonly VBox[] _vbox = new VBox[TruckSlots];
    /// <summary>The vehicles standing now (body places), from the table.</summary>
    [Save.Made("worked out with the table every tick")] private readonly int[] _vlive = new int[TruckSlots]; [Save.Made("the same")] private int _vliveN;
    /// <summary>Who was run down last by each vehicle (body places, a ring of 4) and when, so one body is hit once, not every tick it stays in front.</summary>
    [Save.Made("a second's memory of who was run down")] private readonly int[] _driveLastHit = new int[TruckSlots * 4], _driveLastAt = new int[TruckSlots * 4];
    /// <summary>Men on foot sent in this tick and the slowest of them (B13 gap 15).</summary>
    private int _paceAt = -1; private float _paceWalk;
    /// <summary>The next slot a plan is made for (turn by turn).</summary>
    private int _planNext;
    [Save.Made("from the data")] private BattleData.DriveKind?[] _driveKinds = [];

    // ---- What a vehicle is, and its numbers

    /// <summary>Body i is in a vehicle's place (a war's truck slots).</summary>
    private bool IsVehicle(int i) => _w is not null && (uint)(i - FirstTruck) < TruckSlots;
    private static readonly BattleData.DriveKind DefaultDrive = new(Wheelbase: 4.3f, SteerMost: 0.56f, SteerRate: 0.9f, SteerBack: 1.5f, CraterDeep: 0.8f);
    /// <summary>The drive numbers of a body kind (drive.json, by the kind's name; the transport's when there is no block).</summary>
    private BattleData.DriveKind DK(int kind)
    {
        if (_driveKinds.Length != _d.Kinds.Length)
        {
            var a = new BattleData.DriveKind?[_d.Kinds.Length]; var dd = _d.Drive; for (var k = 0; k < a.Length; k++) a[k] = _d.Kinds[k].Name switch { "truck" => dd.Truck, "plough" => dd.Plough, "howitzer_tank" => dd.Howitzer_tank, "battle_tank" => dd.Battle_tank, "thatch" => dd.Thatch /* v0.3.4 (v034-thatch) */, _ => null };
            _driveKinds = a;
        }
        return (uint)kind < (uint)_driveKinds.Length ? _driveKinds[kind] ?? _d.Drive.Truck ?? DefaultDrive : DefaultDrive;
    }
    private BattleData.DrivePlan PlanNumbers => _d.Drive.Plan ?? new BattleData.DrivePlan();
    private int Seats => Math.Max(1, _d.Transport.Seats);

    /// <summary>Its top speed forward on this ground before ground and bog: the transport, the Sower and the Construction Vehicle by their kind (faster on roads), the tanks by war.json.</summary>
    private float DriveTop(int i, in Body b)
    {
        var road = _w!.Ways.Road(b.X, b.Z); ref readonly var r = ref _w.Rides[i - FirstTruck];
        if (r.GunTank) { var g = _d.GunTank; return g.Ground + (g.Road - g.Ground) * road; }
        if (r.BattleTank) { var o = _d.BattleTank; return o.Ground + (o.Road - o.Ground) * road; }
        if (r.Thatch) { var th = _d.Thatch; return th.Ground + (th.Road - th.Ground) * road; } // v0.3.4 (v034-thatch)
        return _d.Kinds[b.Kind].Run * (1 + _d.March.RoadFaster * road);
    }

    /// <summary>A fresh slot for a new vehicle.</summary>
    private void DriveFresh(int t, int id) { _drive[t] = new DriveState { Id = id, Gear = 1, PaceAt = -1 }; _driveHitN[t] = 0; }

    /// <summary>Forget where it was going (a new order, or the hands took it).</summary>
    private static void DriveForget(ref DriveState d) { d.HasGoal = false; d.Plan = 0; d.WayN = d.WayAt = 0; d.Turn = 0; d.Turns = 0; d.Tries = 0; d.NoHead = 0; d.Waited = 0; d.Cant = d.CantSaid = false; d.Gear = 1; d.Says = 0; }

    // ---- The ground under it

    /// <summary>How soft the ground is here, 0 firm .. 1 the softest bog: the land's bog (read every half second), water and blood or bug juice.</summary>
    private float Soft(ref DriveState d, float x, float z)
    {
        if (_tick - d.WetAt >= 10 || d.WetAt == 0) { d.WetAt = _tick; d.Wet = WetAt(x, z); }
        return SoftAt(d.Wet, x, z);
    }
    private float WetAt(float x, float z) { if (_field.Land is not { } e) return 0; e.Land.Sample(x, z, out var kind); return Math.Clamp(kind.Wet, 0, 1); }
    private float SoftAt(float wet, float x, float z)
    {
        var soft = wet; var water = _g.Water(x, z); if (water > 0) soft = MathF.Max(soft, MathF.Min(1, water * 1.5f));
        if (_field.Land is { } e && e.Liquid.Depth(x, z) is > 0 and var deep) soft = MathF.Max(soft, MathF.Min(1, deep / MathF.Max(0.05f, PlanNumbers.Bog)));
        return soft;
    }

    /// <summary>The trench under a point is wider than <paramref name="most"/> metres along the way (dx, dz a unit), looked at from the point on. False also where there is no trench.</summary>
    private bool TooWide(float x, float z, float dx, float dz, float most)
    {
        if (!_g.Dug(x, z)) return false; var back = 0f; while (back < 3 && _g.Dug(x - dx * (back + 0.25f), z - dz * (back + 0.25f))) back += 0.25f;
        var on = 0f; while (on < most + 0.5f && _g.Dug(x + dx * (on + 0.25f), z + dz * (on + 0.25f))) on += 0.25f; return back + on + 0.25f > most;
    }

    // ---- One step of the model (body threads; writes only itself)

    /// <summary>Moves vehicle i one tick: towards the wanted speed <paramref name="want"/> (m/s along its nose, below 0 backing) and the wanted steer (wheels: the front wheels'
    /// angle; tracks: the yaw rate). By hand: our own men in its way may be run down; computer drivers never run down our men.</summary>
    private void DriveStep(int i, ref Body b, BattleData.DriveKind k, float want, float steer, bool byHand)
    {
        var t = i - FirstTruck; ref var d = ref _drive[t]; var dt = Dt; var wheels = k.Wheels; d.Hand = byHand;
        if (d.Lies != 0 || d.Tip != 0 || d.TipRate != 0) { d.V = 0; d.Steer = 0; d.YawRate = 0; d.Left = d.Right = 0; b.VX = b.VZ = 0; Shoved(ref b, k, ref d, dt); b.Held = 0; return; } // v031-melee (plan 07 A.8): rolling or on its side: it can't drive or turn
        float hx = MathF.Sin(b.Yaw), hz = MathF.Cos(b.Yaw), rx = -hz, rz = hx, hl = k.Long * 0.5f, hw = k.Wide * 0.5f;
        // The ground: the slope along and across, how rough, how soft.
        float fF = _g.Walk(b.X + hx * hl * 0.8f, b.Z + hz * hl * 0.8f), fB = _g.Walk(b.X - hx * hl * 0.8f, b.Z - hz * hl * 0.8f), fR = _g.Walk(b.X + rx * hw, b.Z + rz * hw), fL = _g.Walk(b.X - rx * hw, b.Z - rz * hw), fC = _g.Walk(b.X, b.Z);
        var grade = (fF - fB) / MathF.Max(0.5f, k.Long * 0.8f); var roll = (fR - fL) / MathF.Max(0.5f, k.Wide); var rough = MathF.Min(2, MathF.Abs(fC - (fF + fB) * 0.5f) + MathF.Abs(fC - (fL + fR) * 0.5f));
        if (!float.IsFinite(grade + roll + rough)) { grade = roll = rough = 0; }
        d.Pitch = MathF.Atan(grade); d.Roll = MathF.Atan(roll); var soft = Soft(ref d, b.X, b.Z); var road = _w!.Ways.Road(b.X, b.Z);
        // What it may go at here.
        var top = DriveTop(i, b) / (1 + k.RoughSlow * rough * (1 - road)) / (1 + k.SoftSlow * soft) * GroundSlow(i); // v0.1.2 (C0 hook): wire and traps slow it (defences W3)
        var parts = ArmourPace(t); top *= parts; // v0.1.2 (armour W4): a hit engine, gearbox or track slows it, a destroyed one or an empty driver's seat stops it (BattleSim.War.Armour.cs)
        var over = _g.Dug(b.X, b.Z) || _g.Dug(b.X + hx * hl, b.Z + hz * hl) || _g.Dug(b.X - hx * hl, b.Z - hz * hl); if (over) top = MathF.Min(top, k.TrenchCrawl);
        var pushing = MathF.Abs(want) > 0.1f; d.Bog = soft >= k.BogAt && pushing ? MathF.Min(1, d.Bog + dt * 0.4f) : MathF.Max(0, d.Bog - dt * (soft >= k.BogAt ? 0.1f : 0.6f));
        if (d.Bog > 0) top = MathF.Max(MathF.Min(top, k.BogCrawl), top * (1 - d.Bog)); // mud only slows: never below a crawl (board q54)
        if (_w.Rides[t].Lift == Lift.Boarding && !byHand) top = 0;
        want = Math.Clamp(want, -MathF.Min(k.ReverseMost, MathF.Max(k.BogCrawl, top)), MathF.Max(0, top));
        if (d.ShoveX * d.ShoveX + d.ShoveZ * d.ShoveZ > MathF.Pow(_d.Kills.Charge?.ShoveStill ?? 0.5f, 2)) want = 0; // v031-melee (plan 07 A.8): shoved hard, its own driving is cut
        if (parts <= 0) { want = 0; steer = 0; } // it can't move, nor turn on its tracks
        // Uphill steeper than it climbs: refused (it stops and holds).
        var going = MathF.Abs(d.V) > 0.05f ? MathF.Sign(d.V) : MathF.Sign(want); var up = grade * going; if (up > k.ClimbMost && want * going > 0) want = 0;
        // Downhill flat out, the weight pulls it on: up to downMost over its top speed, then the brakes hold (B12 2.3). A driver who wants less (a bend, a crawl, the end) brakes to it.
        var downhill = up < 0 && going > 0 && want > 0 && want >= top * 0.98f && !over && d.Bog <= 0; if (downhill) want *= 1 + MathF.Min(MathF.Max(0, k.DownMost), -up);
        // Speed: the engine pulls (less uphill; flat out downhill the weight adds), the brakes hold.
        var accel = MathF.Max(0.2f, _d.Kinds[b.Kind].Accel - Gravity * (downhill ? up : MathF.Max(0, up)) / MathF.Sqrt(1 + up * up));
        var speeding = want * d.V >= 0 && MathF.Abs(want) > MathF.Abs(d.V); var rate = speeding ? accel : k.Brake;
        d.V += Math.Clamp(want - d.V, -rate * dt, rate * dt); if (MathF.Abs(want) < 0.01f && MathF.Abs(d.V) < 0.05f) d.V = 0;
        // Steering.
        float yawRate; var lat = (k.Grip + (k.GripSoft - k.Grip) * soft) * Gravity;
        if (wheels)
        {
            var wantSteer = Math.Clamp(steer, -k.SteerMost, k.SteerMost); var steerRate = byHand && MathF.Abs(steer) < 1e-3f ? k.SteerBack : k.SteerRate;
            d.Steer += Math.Clamp(wantSteer - d.Steer, -steerRate * dt, steerRate * dt); yawRate = d.V * MathF.Tan(d.Steer) / MathF.Max(0.5f, k.Wheelbase);
            if (MathF.Abs(d.V * yawRate) > lat) yawRate = MathF.Sign(yawRate) * lat / MathF.Max(0.1f, MathF.Abs(d.V)); // faster than the grip: it runs wide
            d.Slip = d.Bog * 2 * (pushing ? 1 : 0) + (MathF.Abs(want - d.V) > 1.5f && soft > 0.3f ? 0.4f : 0);
        }
        else
        {
            var most = k.PivotRate * (1 - (1 - k.PivotSoft) * soft); yawRate = Math.Clamp(steer, -most, most);
            if (MathF.Abs(yawRate) > 0.01f && MathF.Abs(d.V) > 0.05f) d.V -= MathF.Sign(d.V) * MathF.Min(MathF.Abs(d.V), k.TurnDrag * MathF.Abs(yawRate) / MathF.Max(0.01f, most) * MathF.Abs(d.V) * dt);
            d.Left = d.V - yawRate * k.Gauge * 0.5f; d.Right = d.V + yawRate * k.Gauge * 0.5f; d.Slip = d.Bog * 1.5f * (pushing ? 1 : 0);
        }
        d.YawRate = yawRate;
        // Where that takes it, unless something stops it.
        var yaw = MathF.IEEERemainder(b.Yaw + yawRate * dt, MathF.Tau); float nhx = MathF.Sin(yaw), nhz = MathF.Cos(yaw); float nx = b.X + nhx * d.V * dt, nz = b.Z + nhz * d.V * dt;
        var edge = _g.Half - 6; nx = Math.Clamp(nx, -edge, edge); nz = Math.Clamp(nz, -edge, edge);
        var stop = DriveBlocked(i, ref b, k, ref d, nx, nz, yaw, out var other, out var kind);
        if (stop)
        {
            if (MathF.Abs(d.V) > k.RamSpeed && kind != 0) AddDriveHit(t, kind, other, MathF.Abs(d.V), b.X, b.Z);
            d.V = 0; if (!DriveBlocked(i, ref b, k, ref d, b.X, b.Z, yaw, out _, out _)) b.Yaw = yaw; // it may still turn where it stands (tracks)
        }
        else { b.X = nx; b.Z = nz; b.Yaw = yaw; }
        b.VX = MathF.Sin(b.Yaw) * d.V; b.VZ = MathF.Cos(b.Yaw) * d.V; Shoved(ref b, k, ref d, dt); // v031-melee: a charge's shove slides it on, worn off by its grip
        if (MathF.Abs(d.V) > k.CrushSpeed) RunDown(i, ref b, k, ref d, byHand);
        // Held: seconds it wants to go and doesn't (as Move keeps it for men).
        if (MathF.Abs(want) > 0.5f && MathF.Abs(d.V) < 0.3f) b.Held += dt; else b.Held = 0;
        if (MathF.Abs(want) > 0.5f) b.SinceMoved = 0; b.LastX = b.X; b.LastZ = b.Z;
        if (d.Bog > 0.3f) d.Says = DriveSaysBogged; else if (d.Says == DriveSaysBogged) d.Says = 0;
    }

    /// <summary>Whether its box at x, z, yaw would stand where it can't: a wall or building newly under it, a trench too wide met by its leading end, a tilt across past sideMost
    /// (growing), another vehicle's box, or a body too heavy to run down. Kind: what (0 nothing to ram, 2 a big bug, 3 a vehicle, 4 a wall).</summary>
    private bool DriveBlocked(int i, ref Body b, BattleData.DriveKind k, ref DriveState d, float x, float z, float yaw, out int other, out byte kind)
    {
        other = -1; kind = 0; float hx = MathF.Sin(yaw), hz = MathF.Cos(yaw), rx = -hz, rz = hx, hl = k.Long * 0.5f, hw = k.Wide * 0.5f; float ox = MathF.Sin(b.Yaw), oz = MathF.Cos(b.Yaw);
        // Walls: twelve points round the box (v0.3.11, v0311-spectate: the four between the corners and the middle of its sides; a wall is thinner than half an Ox, so one turning beside a wall's end slipped over it and stood astride it for good); one that is in a wall now but wasn't a moment ago stops it (so a vehicle pushed into a corner can still drive out).
        for (var p = 0; p < 12; p++)
        {
            float f = p switch { 0 or 1 or 2 => hl, 3 or 4 => 0, 8 or 9 => hl * 0.5f, 10 or 11 => -hl * 0.5f, _ => -hl }, s = p switch { 0 or 3 or 5 or 8 or 10 => -hw, 1 or 6 => 0, _ => hw };
            if (_g.Stuck(x + hx * f + rx * s, z + hz * f + rz * s) && !_g.Stuck(b.X + ox * f - oz * s, b.Z + oz * f + ox * s)) { kind = 4; return true; }
        }
        // A trench: the leading end meets it; wider along the way than it crosses, and it is refused.
        var way = d.V >= 0 ? 1 : -1; float lx = x + hx * hl * way, lz = z + hz * hl * way;
        if (_g.Dug(lx, lz) && !_g.Dug(b.X + ox * hl * way, b.Z + oz * hl * way) && TooWide(lx, lz, hx * way, hz * way, k.TrenchGap)) return true;
        if (b.Side == Side.Humans && LineBlocks(Purpose.Ridge, b.Side, true) && RidgeAt(lx, lz) && !RidgeAt(b.X + ox * hl * way, b.Z + oz * hl * way)) return true; // v0.3.4 (v034-walls): the leading end may not climb onto their Ridge
        // Too steep across (it never tips: board q55).
        float l = _g.Walk(x - rx * hw, z - rz * hw), r = _g.Walk(x + rx * hw, z + rz * hw); var tilt = MathF.Abs(r - l) / MathF.Max(0.5f, k.Wide);
        if (tilt > k.SideMost && tilt > MathF.Abs(MathF.Tan(d.Roll)) + 0.005f) return true;
        // Too steep along, the way it goes.
        float f1 = _g.Walk(x + hx * hl * 0.8f, z + hz * hl * 0.8f), b1 = _g.Walk(x - hx * hl * 0.8f, z - hz * hl * 0.8f); var rise = (f1 - b1) / MathF.Max(0.5f, k.Long * 0.8f) * way;
        if (rise > k.ClimbMost && rise > MathF.Tan(d.Pitch) * way + 0.005f) return true;
        // Other vehicles.
        var t = i - FirstTruck;
        for (var o = 0; o < TruckSlots; o++)
        {
            if (o == t) continue; ref readonly var v = ref _vbox[o]; if (!v.Live || MathF.Abs(v.X - x) > hl + v.HL + hw + v.HW || MathF.Abs(v.Z - z) > hl + v.HL + hw + v.HW) continue;
            if (BoxesMeet(x, z, hx, hz, hl, hw, v) && !BoxesMeet(b.X, b.Z, ox, oz, hl, hw, v) || BoxesMeet(x, z, hx, hz, hl, hw, v) && Closer(x, z, b.X, b.Z, v.X, v.Z)) { other = FirstTruck + o; kind = 3; return true; }
        }
        // Bodies too heavy to run down (big bugs): in the box, the way it goes.
        var reach = hl + hw + 4; var half = _g.Half; int x0 = HashAxis(x - reach, half), x1 = HashAxis(x + reach, half), z0 = HashAxis(z - reach, half), z1 = HashAxis(z + reach, half);
        for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1;)
        {
            var from = Along(cz, ref cx, x1, out var to);
            for (var e = from; e < to; e++)
            {
                ref readonly var n = ref _hashAt[e]; if (n.Mass < k.CrushMass || IsVehicle(n.I) || n.Inside || n.InTrench || n.Up /* v0.3.3 (contract; v033-bomber): a flyer is never in the way */) continue; float dx = n.X - x, dz = n.Z - z, u = dx * rx + dz * rz, w = dx * hx + dz * hz;
                if (MathF.Abs(u) < hw + n.R * 0.8f && MathF.Abs(w) < hl + n.R * 0.8f && w * way > hl * 0.3f) { other = n.I; kind = 2; return true; } // in front of it, the way it goes
            }
        }
        return false;
    }

    /// <summary>The middle of a box comes nearer the other's than it was.</summary>
    private static bool Closer(float x, float z, float ox, float oz, float vx, float vz) => (x - vx) * (x - vx) + (z - vz) * (z - vz) < (ox - vx) * (ox - vx) + (oz - vz) * (oz - vz) - 1e-4f;

    /// <summary>Two boxes overlap (separating axes): one at x, z with nose hx, hz and half length and width, and a vehicle's.</summary>
    private static bool BoxesMeet(float x, float z, float hx, float hz, float hl, float hw, in VBox v)
    {
        float dx = v.X - x, dz = v.Z - z; Span<float> ax = [hx, hz, -hz, hx, v.S, v.C, -v.C, v.S];
        for (var a = 0; a < 4; a++)
        {
            float px = ax[a * 2], pz = ax[a * 2 + 1]; var dist = MathF.Abs(dx * px + dz * pz);
            var mine = hl * MathF.Abs(hx * px + hz * pz) + hw * MathF.Abs(-hz * px + hx * pz); var theirs = v.HL * MathF.Abs(v.S * px + v.C * pz) + v.HW * MathF.Abs(-v.C * px + v.S * pz);
            if (dist > mine + theirs) return false;
        }
        return true;
    }

    /// <summary>Men and small bugs caught by the front of the box faster than crushSpeed are run down (hits applied in one thread). Our own men only by hand (board q52).</summary>
    private void RunDown(int i, ref Body b, BattleData.DriveKind k, ref DriveState d, bool byHand)
    {
        var t = i - FirstTruck; float hx = MathF.Sin(b.Yaw), hz = MathF.Cos(b.Yaw), rx = -hz, rz = hx, hl = k.Long * 0.5f, hw = k.Wide * 0.5f; var way = d.V >= 0 ? 1 : -1; var reach = hl + hw + 2; var half = _g.Half;
        int x0 = HashAxis(b.X - reach, half), x1 = HashAxis(b.X + reach, half), z0 = HashAxis(b.Z - reach, half), z1 = HashAxis(b.Z + reach, half);
        for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1;)
        {
            var from = Along(cz, ref cx, x1, out var to);
            for (var e = from; e < to; e++)
            {
                ref readonly var n = ref _hashAt[e]; if (n.Mass >= k.CrushMass || n.Inside || n.InTrench || n.OnBack /* v0.3.1 (v031-medbug): it goes with its patient */ || n.Up /* v0.3.3 (contract; v033-bomber): never crushed in the air */ || IsVehicle(n.I) || n.I == i) continue; if (n.Side == Side.Humans && (!byHand || DugIn(_b[n.I]))) continue;
                float dx = n.X - b.X, dz = n.Z - b.Z, u = dx * rx + dz * rz, w = (dx * hx + dz * hz) * way; if (MathF.Abs(u) > hw + n.R || w < hl * 0.3f || w > hl + n.R + 0.3f) continue;
                if (RecentlyHit(t, n.I)) continue; AddDriveHit(t, 1, n.I, MathF.Abs(d.V), b.X, b.Z);
            }
        }
    }

    private bool RecentlyHit(int t, int body) { for (var k = 0; k < 4; k++) if (_driveLastHit[t * 4 + k] == body + 1 && _tick - _driveLastAt[t * 4 + k] < 20) return true; return false; }
    private void AddDriveHit(int t, byte kind, int other, float speed, float x, float z)
    {
        if (_driveHitN[t] >= DriveHitsEach) return; ref var h = ref _driveHits[t * DriveHitsEach + _driveHitN[t]++]; h.Kind = kind; h.Other = other; h.Speed = speed; h.X = x; h.Z = z;
        if (kind == 1 || kind == 2) { var at = t * 4 + (_tick & 3); _driveLastHit[at] = other + 1; _driveLastAt[at] = _tick; }
    }

    // ---- Driving to a place (computer drivers; body threads)

    /// <summary>Drives towards x, z by its planned way. True once it stands there (and faces what it was told).</summary>
    private bool DriveTo(int i, ref Body b, float x, float z, float near)
    {
        var t = i - FirstTruck; ref var d = ref _drive[t]; var k = DK(b.Kind); var p = PlanNumbers;
        if (d.PaceAt >= 0) { d.PaceCap = d.PaceAt == _paceAt ? _paceWalk * k.WithWalkers : 0; d.PaceAt = -1; } // sent in one go with men on foot: their pace (B13 gap 15)
        if (!d.HasGoal || (d.GoalX - x) * (d.GoalX - x) + (d.GoalZ - z) * (d.GoalZ - z) > 9) NewGoal(ref d, b, k, x, z);
        float dx = x - b.X, dz = z - b.Z, left = MathF.Sqrt(dx * dx + dz * dz);
        if (d.Cant) { DriveStep(i, ref b, k, 0, 0, false); b.Job = BodyJob.Stuck; return true; }
        if (left < near) { d.PaceCap = 0; d.BackLeft = 0; if (MathF.Abs(d.V) > 0.3f) { DriveStep(i, ref b, k, 0, 0, false); return false; } return Facing(i, ref b, k, ref d); }
        // Its way: planned on one thread (StepDrive); planned again now and then, and when the end of a short way is near.
        if (d.Plan == 2 && (_tick - d.PlannedAt > 20 || d.WayN == 0) && !Crossing(t, d, b, k) && ((_tick - d.PlannedAt) * Dt > p.Again || d.Partial && d.WayAt >= d.WayN - 1 && Near2(b, _driveWay[t * DriveWayMost * 3 + (d.WayN - 1) * 3], _driveWay[t * DriveWayMost * 3 + (d.WayN - 1) * 3 + 1]) < 100)) d.Plan = 1;
        if (d.Plan == 3) { if (_tick - d.PlannedAt > 30) { d.Tries++; if (d.Tries > k.Tries) { GiveUp(ref d); DriveStep(i, ref b, k, 0, 0, false); return true; } d.Plan = 1; } }
        float cx, cz; bool jump;
        if (d.WayN == 0) { if (left > 14 || !_g.Open(b.X, b.Z, x, z)) { DriveStep(i, ref b, k, 0, d.Steer, false); return false; } cx = x; cz = z; jump = false; } // no way yet: it waits for one
        else Carrot(t, ref d, b, k, out cx, out cz, out jump);
        // Which way round: backing (Reverse told, a short move behind, the first stretch of Fall back) or forwards.
        var back = d.Gear < 0; if (d.BackLeft > 0) { d.BackLeft -= MathF.Abs(d.V) * Dt; if (d.BackLeft <= 0 && !(d.Ordered && (d.RevX - d.GoalX) * (d.RevX - d.GoalX) + (d.RevZ - d.GoalZ) * (d.RevZ - d.GoalZ) < 9)) d.Gear = 1; }
        var travel = back ? b.Yaw + MathF.PI : b.Yaw; var alpha = Angle(travel, MathF.Atan2(cx - b.X, cz - b.Z));
        float want, steer; var top = back ? k.ReverseMost : DriveTop(i, b); if (d.PaceCap > 0) top = MathF.Min(top, d.PaceCap);
        var toCarrot = MathF.Sqrt(Near2(b, cx, cz));
        if (d.Turn != 0) { (want, steer) = Turning(i, ref b, k, ref d, alpha, toCarrot); }
        else if (k.Wheels && left > 3 && (MathF.Abs(alpha) > 1.75f || MathF.Abs(alpha) > 0.3f && ArcRadius(toCarrot, alpha) < TurnRadius(k) * 0.95f)) // behind it, or inside its circle: it can't get there forwards
        {
            if (back) { d.Gear = 1; d.BackLeft = 0; want = 0; steer = 0; } // what it backs towards lies in front of its nose now: it drives forwards
            else { d.Turn = 1; d.TurnLeft = k.BackUp; d.TurnSide = MathF.Sign(alpha); d.Turns++; d.Says = DriveSaysTurning; (want, steer) = Turning(i, ref b, k, ref d, alpha, toCarrot); }
        }
        else if (!k.Wheels && MathF.Abs(alpha) > 0.9f && MathF.Abs(d.V) < 1.2f) { want = 0; steer = MathF.Sign(alpha) * k.PivotRate; } // tracks: pivot round first
        else
        {
            var kappa = 2 * MathF.Sin(alpha) / MathF.Max(2, toCarrot); // pure pursuit: the arc through the point it steers at
            steer = k.Wheels ? Math.Clamp(MathF.Atan(k.Wheelbase * kappa) * (back ? -1 : 1), -k.SteerMost, k.SteerMost) : kappa * MathF.Max(1, MathF.Abs(d.V));
            want = MathF.Min(top, Bends(t, ref d, b, k, top, left, near)) * MathF.Max(0.3f, MathF.Cos(alpha)); if (jump && Near2(b, cx, cz) < 36) want = MathF.Min(want, k.TrenchCrawl);
            // Men in the way: it stops and waits, plans round them, then creeps on (board q52: computer drivers never run our men down).
            if (ManAhead(i, b, k, back ? -1 : 1, MathF.Abs(d.V) * MathF.Abs(d.V) / (2 * MathF.Max(0.5f, k.Brake)) + 3))
            {
                d.Clear = 0; if (d.Waited == 0 && !(jump && toCarrot < k.Long + 2) && !Astride(b, k)) d.Plan = d.Plan == 2 ? (byte)1 : d.Plan; /* not mid-crossing: it keeps its line over the trench */ d.Waited += Dt; d.Says = DriveSaysWaiting;
                want = d.Waited > k.WaitMost ? MathF.Min(want, k.Creep) : 0;
            }
            else { d.Clear += Dt; if (d.Clear > 1) { d.Waited = 0; if (d.Says == DriveSaysWaiting) d.Says = 0; } }
            if (_stripRed != 0 && b.Side == Side.Humans && AtRedLamp(b.X, b.Z, MathF.Sin(travel), MathF.Cos(travel), k.Long * 0.5f, d.V * d.V / (2 * MathF.Max(0.5f, k.Brake)) + 2)) { want = 0; d.Clear = 0; d.Says = DriveSaysWaiting; } // v0310-strip: it waits at the edge of an airstrip whose lamps are red
            if (back) want = -want;
            if (d.Says is DriveSaysTurning) d.Says = 0; if (back && d.Says == 0) d.Says = DriveSaysReversing; else if (!back && d.Says == DriveSaysReversing) d.Says = 0;
        }
        DriveStep(i, ref b, k, want, steer, false);
        Headway(i, ref b, k, ref d, want);
        b.Job = d.Says == DriveSaysWaiting ? BodyJob.Waiting : BodyJob.Driving; return false;
    }

    /// <summary>Mid-crossing: over a trench, or the point it makes for is the far side of one and near: its way is not planned again until it is over (a plan made astride a trench
    /// would send it along it).</summary>
    private bool Crossing(int t, in DriveState d, in Body b, BattleData.DriveKind k)
    {
        if (Astride(b, k)) return true; if (d.WayN == 0 || d.WayAt >= d.WayN) return false; var o = t * DriveWayMost * 3 + d.WayAt * 3; return _driveWay[o + 2] > 0 && Near2(b, _driveWay[o], _driveWay[o + 1]) < (k.Long + 4) * (k.Long + 4);
    }

    /// <summary>Its middle or either end is over a trench (crossing one).</summary>
    private bool Astride(in Body b, BattleData.DriveKind k) { float hx = MathF.Sin(b.Yaw) * k.Long * 0.5f, hz = MathF.Cos(b.Yaw) * k.Long * 0.5f; return _g.Dug(b.X, b.Z) || _g.Dug(b.X + hx, b.Z + hz) || _g.Dug(b.X - hx, b.Z - hz); }

    private static float Near2(in Body b, float x, float z) => (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z);

    /// <summary>A new goal: its way is wanted; whether it backs there (Reverse told to this spot, or a short move behind it: board q41).</summary>
    private void NewGoal(ref DriveState d, in Body b, BattleData.DriveKind k, float x, float z)
    {
        var face = d.HasFace; var faceYaw = d.FaceYaw; var ordered = d.Ordered && (d.RevX - x) * (d.RevX - x) + (d.RevZ - z) * (d.RevZ - z) < 9; var backLeft = d.BackLeft;
        var told = d.Ordered; DriveForget(ref d); d.HasGoal = true; d.GoalX = x; d.GoalZ = z; d.Plan = 1; d.HasFace = face; d.FaceYaw = faceYaw; d.Ordered = told; d.BackLeft = backLeft; d.WayBest = -1; d.ToWay = float.MaxValue;
        float dx = x - b.X, dz = z - b.Z, far = MathF.Sqrt(dx * dx + dz * dz); var behind = MathF.Abs(Angle(b.Yaw, MathF.Atan2(dx, dz))) > 2.1f;
        d.Gear = (sbyte)(ordered || backLeft > 0 || behind && far < k.ReverseNear ? -1 : 1); // a Reverse told for this spot (kept for a queued one), Fall back, or a short move behind
    }

    /// <summary>The point it steers at: on its way, lookAhead (more at speed) from where it is; a crossing of a trench is steered at straight (Jump).</summary>
    private void Carrot(int t, ref DriveState d, in Body b, BattleData.DriveKind k, out float cx, out float cz, out bool jump)
    {
        var w = _driveWay; var o = t * DriveWayMost * 3; var look = MathF.Max(2, k.LookAhead + k.LookPerSpeed * MathF.Abs(d.V));
        // Points reached (or passed) count as done.
        while (d.WayAt < d.WayN - 1)
        {
            float px = w[o + d.WayAt * 3], pz = w[o + d.WayAt * 3 + 1]; var near = Near2(b, px, pz); if (w[o + (d.WayAt + 1) * 3 + 2] > 0 && near > 2.5f * 2.5f) break;
            float nx = w[o + (d.WayAt + 1) * 3], nz = w[o + (d.WayAt + 1) * 3 + 1]; float sx = nx - px, sz = nz - pz; var along = (b.X - px) * sx + (b.Z - pz) * sz;
            if (near < MathF.Max(2.5f, look * 0.5f) * MathF.Max(2.5f, look * 0.5f) || along > 0) { d.WayAt++; continue; } break;
        }
        cx = w[o + d.WayAt * 3]; cz = w[o + d.WayAt * 3 + 1]; jump = w[o + d.WayAt * 3 + 2] > 0; var have = MathF.Sqrt(Near2(b, cx, cz));
        for (var n = d.WayAt + 1; n < d.WayN && have < look && !jump; n++)
        {
            float nx = w[o + n * 3], nz = w[o + n * 3 + 1]; if (w[o + n * 3 + 2] > 0) break; var seg = MathF.Sqrt((nx - cx) * (nx - cx) + (nz - cz) * (nz - cz)); if (seg < 1e-3f) continue;
            var need = look - have; if (seg >= need) { cx += (nx - cx) * need / seg; cz += (nz - cz) * need / seg; break; } cx = nx; cz = nz; have += seg;
        }
    }

    /// <summary>The speed it may have now so it takes the next bend of its way, the ground ahead and the end without overrunning.</summary>
    private float Bends(int t, ref DriveState d, in Body b, BattleData.DriveKind k, float top, float left, float near)
    {
        var w = _driveWay; var o = t * DriveWayMost * 3; var v = top; var brake = MathF.Max(0.5f, k.Brake) * 0.7f;
        v = MathF.Min(v, MathF.Sqrt(2 * brake * MathF.Max(0, left - near * 0.5f)) + 0.4f); // the end
        var lat = k.Grip * Gravity; var rmin = k.Wheels ? k.Wheelbase / MathF.Max(0.05f, MathF.Tan(k.SteerMost)) : 3;
        float px = b.X, pz = b.Z, run = 0;
        for (var n = d.WayAt; n < d.WayN - 1 && n < d.WayAt + 4; n++)
        {
            float ax = w[o + n * 3], az = w[o + n * 3 + 1], bx = w[o + (n + 1) * 3], bz = w[o + (n + 1) * 3 + 1]; run += MathF.Sqrt((ax - px) * (ax - px) + (az - pz) * (az - pz));
            float ix = ax - px, iz = az - pz, ux = bx - ax, uz = bz - az; var li = MathF.Sqrt(ix * ix + iz * iz); var lu = MathF.Sqrt(ux * ux + uz * uz); px = ax; pz = az; if (li < 0.5f || lu < 0.5f) continue;
            if (w[o + (n + 1) * 3 + 2] > 0) { v = MathF.Min(v, MathF.Sqrt(k.TrenchCrawl * k.TrenchCrawl + 2 * brake * run)); continue; } // a trench crossed there: at a crawl
            var bend = MathF.Acos(Math.Clamp((ix * ux + iz * uz) / (li * lu), -1, 1)); if (bend < 0.3f) continue;
            var corner = MathF.Max(1.2f, top * (1 - bend / MathF.PI)); if (bend > 0.8f) corner = MathF.Min(corner, MathF.Sqrt(lat * rmin)); v = MathF.Min(v, MathF.Sqrt(corner * corner + 2 * brake * run));
        }
        return v;
    }

    /// <summary>A three-point turn (wheels): backing on full lock (stage 1) until the point it steers at can be reached on an arc, then forward on the other lock (stage 2) until it lies
    /// ahead. Each counts towards its tries.</summary>
    private (float Want, float Steer) Turning(int i, ref Body b, BattleData.DriveKind k, ref DriveState d, float alpha, float dist)
    {
        var lockAngle = k.SteerMost; var rmin = TurnRadius(k); var arc = ArcRadius(dist, alpha);
        d.TurnLeft -= MathF.Abs(d.V) * Dt; var blocked = b.Held > 0.6f;
        if (!k.Wheels)
        {
            // v0.3.11 (v0311-spectate): tracks have no circle to get out of, only a corner caught on something: straight back off it, or with no room behind straight on, at a creep while a man of ours stands there; then it pivots. Turning as it goes, the caught corner stays caught.
            // Before, the arc of nought ended it at once: a tank with its nose or its tail at a wall stood there for good.
            var way = d.Turn == 1 ? -1 : 1; if (d.TurnLeft > 0 && !blocked) return (way * (ManAhead(i, b, k, way, 2) ? k.Creep : MathF.Min(k.ReverseMost, 2)), 0);
            b.Held = 0; if (d.Turn == 1 && d.TurnLeft > 0) { d.Turn = 2; d.TurnLeft = k.BackUp * 0.5f; } else d.Turn = 0; return (0, 0);
        }
        if (d.Turn == 1)
        {
            if (d.TurnLeft <= 0 || blocked || arc >= rmin * 1.2f && MathF.Abs(alpha) < 1.4f) { d.Turn = 2; d.TurnLeft = MathF.Tau * rmin; b.Held = 0; }
            else { var side = d.TurnSide == 0 ? 1 : d.TurnSide; return (-MathF.Min(k.ReverseMost, 2), -side * lockAngle); }
        }
        if (d.TurnLeft <= 0 || blocked || MathF.Abs(alpha) < 0.45f || arc >= rmin * 1.3f && MathF.Abs(alpha) < 1.4f)
        {
            d.Turn = 0; b.Held = 0; if (d.Says == DriveSaysTurning) d.Says = 0; if (d.Turns > k.Tries * 3) { GiveUp(ref d); return (0, 0); }
            return (0, 0);
        }
        return (MathF.Min(DriveTop(i, b), 2.5f), MathF.Sign(alpha) * lockAngle);
    }

    /// <summary>Its tightest circle (m, to its middle): wheelbase / tan(steerMost); tracks none.</summary>
    private static float TurnRadius(BattleData.DriveKind k) => k.Wheels ? k.Wheelbase / MathF.Max(0.05f, MathF.Tan(k.SteerMost)) : 0;
    /// <summary>The radius of the arc from here, along its nose, through a point <paramref name="dist"/> away and <paramref name="alpha"/> off its nose.</summary>
    private static float ArcRadius(float dist, float alpha) { var s = MathF.Abs(MathF.Sin(alpha)); return s < 1e-3f ? float.MaxValue : dist / (2 * s); }

    /// <summary>Headway along its way; none for stuckAfter seconds: a try (it backs up a little on the other lock and its way is planned again); past its tries it gives up.</summary>
    private void Headway(int i, ref Body b, BattleData.DriveKind k, ref DriveState d, float want)
    {
        if (d.WayN == 0) return; var o = (i - FirstTruck) * DriveWayMost * 3; var to = MathF.Sqrt(Near2(b, _driveWay[o + d.WayAt * 3], _driveWay[o + d.WayAt * 3 + 1]));
        if (d.WayAt != d.WayBest) { d.WayBest = d.WayAt; d.ToWay = to; } // a new point to make for (a replan doesn't count as headway)
        else if (to < d.ToWay - 0.5f) { d.ToWay = to; d.NoHead = 0; return; }
        if (d.Turn != 0 || d.Says == DriveSaysWaiting || MathF.Abs(want) < 0.4f && MathF.Abs(d.V) > 0.05f) return; d.NoHead += Dt; if (d.NoHead < k.StuckAfter) return;
        d.NoHead = 0; d.Tries++; d.ToWay = float.MaxValue; if (d.Tries > k.Tries) { GiveUp(ref d); return; }
        d.Turn = 1; d.TurnLeft = k.BackUp; d.TurnSide = (d.Tries & 1) == 0 ? 1 : -1; d.Plan = 1; if (!k.Wheels) b.Held = 0; /* v0.3.11 (v0311-spectate): a tank with its nose at a wall was Held already, so it never backed off and stood there for good */ // back off on a lock and plan again
    }

    private static void GiveUp(ref DriveState d) { d.Cant = true; d.Turn = 0; d.Says = DriveSaysCant; d.WayN = 0; d.Plan = 0; }

    /// <summary>Stopped where it was sent: turns to the facing it was told, if any (tracks pivot; wheels shuffle forward and back on full lock). True once done.</summary>
    private bool Facing(int i, ref Body b, BattleData.DriveKind k, ref DriveState d)
    {
        if (!d.HasFace) { DriveStep(i, ref b, k, 0, 0, false); if (d.Says is DriveSaysReversing or DriveSaysTurning or DriveSaysWaiting) d.Says = 0; return true; }
        var err = Angle(b.Yaw, d.FaceYaw); if (MathF.Abs(err) < 0.12f || d.Turns > 12) { d.HasFace = false; d.Turn = 0; DriveStep(i, ref b, k, 0, 0, false); if (d.Says == DriveSaysTurning) d.Says = 0; return true; }
        d.Says = DriveSaysTurning;
        if (!k.Wheels) { DriveStep(i, ref b, k, 0, Math.Clamp(err * 2, -k.PivotRate, k.PivotRate), false); return false; }
        // Wheels: forward with the wheels to the side it turns, then back with them the other way; the nose swings round both times.
        if (d.Turn == 0) { d.Turn = 2; d.TurnLeft = 3; d.Turns++; }
        var side = MathF.Sign(err); d.TurnLeft -= MathF.Abs(d.V) * Dt; var blocked = b.Held > 0.6f;
        if (d.TurnLeft <= 0 || blocked) { d.Turn = (byte)(d.Turn == 2 ? 1 : 2); d.TurnLeft = 3; d.Turns++; b.Held = 0; }
        var go = d.Turn == 2 ? 1.5f : -1.5f; if (ManAhead(i, b, k, d.Turn == 2 ? 1 : -1, 2)) go = 0; // never shuffles into one of our men
        DriveStep(i, ref b, k, go, d.Turn == 2 ? side * k.SteerMost : -side * k.SteerMost, false); return false;
    }

    /// <summary>One thread: a vehicle that stands turns to face x, z (its work, its target, its tailgate to the men who board), unless it nearly does already (within <paramref name="slack"/> rad).</summary>
    private void FaceTo(int truck, float x, float z, float slack = 0.35f)
    {
        if (!IsVehicle(truck)) return; ref var b = ref _b[truck]; ref var d = ref _drive[truck - FirstTruck]; float dx = x - b.X, dz = z - b.Z; if (dx * dx + dz * dz < 1 || d.HasFace) return;
        var yaw = MathF.Atan2(dx, dz); if (MathF.Abs(Angle(b.Yaw, yaw)) < slack) return; d.HasFace = true; d.FaceYaw = yaw;
    }

    /// <summary>Not going anywhere: it brakes (and turns to a facing told).</summary>
    private void DriveHold(int i, ref Body b)
    {
        var t = i - FirstTruck; ref var d = ref _drive[t]; var k = DK(b.Kind); if (d.HasGoal) { var cant = d.Cant; DriveForget(ref d); if (cant) d.Says = DriveSaysCant; }
        if (d.HasFace && MathF.Abs(d.V) < 0.3f) Facing(i, ref b, k, ref d); else DriveStep(i, ref b, k, 0, 0, false);
        if (!d.HasFace && d.Says is DriveSaysReversing or DriveSaysWaiting or DriveSaysTurning) d.Says = 0;
    }

    /// <summary>One of our men on foot in the corridor ahead (or behind, backing) of a computer driver, within <paramref name="length"/> metres of its end. Reads the table.</summary>
    private bool ManAhead(int i, in Body b, BattleData.DriveKind k, int way, float length)
    {
        float hx = MathF.Sin(b.Yaw) * way, hz = MathF.Cos(b.Yaw) * way, rx = -hz, rz = hx, hl = k.Long * 0.5f, hw = k.Wide * 0.5f + 0.6f; var reach = hl + length + hw; var half = _g.Half;
        float mx = b.X + hx * (hl + length * 0.5f), mz = b.Z + hz * (hl + length * 0.5f); int x0 = HashAxis(mx - reach, half), x1 = HashAxis(mx + reach, half), z0 = HashAxis(mz - reach, half), z1 = HashAxis(mz + reach, half);
        for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1;)
        {
            var from = Along(cz, ref cx, x1, out var to);
            for (var e = from; e < to; e++)
            {
                ref readonly var n = ref _hashAt[e]; if (n.Side != Side.Humans || n.Inside || n.InTrench || n.I == i || IsVehicle(n.I)) continue;
                float dx = n.X - b.X, dz = n.Z - b.Z, u = dx * rx + dz * rz, w = dx * hx + dz * hz; if (MathF.Abs(u) < hw + n.R && w > hl * 0.2f && w < hl + length + n.R && !DugIn(_b[n.I])) return true;
            }
        }
        return false;
    }

    // ---- Driving by hand (T; body threads)

    /// <summary>The hands drive it: W throttle, S brakes then backs, A / D steer (wheels: the front wheels, which come back to the middle when let go; tracks: one track faster,
    /// on the spot when standing). The same model as computer drivers; by hand our own men can be run down (board q52).</summary>
    private void DriveHand(int i, ref Body b)
    {
        var t = i - FirstTruck; ref var d = ref _drive[t]; if (d.Id != b.Id) DriveFresh(t, b.Id); var k = DK(b.Kind); if (d.HasGoal) DriveForget(ref d); d.HasFace = d.Unload = false;
        if (_steerMode == SteerMode.Truck && SowerLegsHeld(i)) { DriveStep(i, ref b, k, 0, 0, true); Do(ref b, Act.Idle); return; } // Build 5: the Sower's legs are down (or moving): it can't drive
        float throttle = _steer.Move.Y, turn = _steer.Move.X; var top = DriveTop(i, b);
        var want = throttle > 0.05f ? d.V < -0.5f ? 0 : top * throttle : throttle < -0.05f ? d.V > 0.5f ? 0 : -k.ReverseMost * -throttle : 0;
        var steer = k.Wheels ? -turn * k.SteerMost : -turn * k.PivotRate; // D turns right: a yaw that grows turns left (steer-look)
        DriveStep(i, ref b, k, want, steer, true); d.Says = want < -0.1f ? (byte)DriveSaysReversing : d.Says == DriveSaysReversing ? (byte)0 : d.Says;
        Do(ref b, MathF.Abs(want) > 0.1f || MathF.Abs(d.V) > 0.3f ? Act.Run : Act.Idle); b.Job = BodyJob.Driving;
    }

    /// <summary>Somebody calls Move on a vehicle (the old way of moving): taken as a wish to go that way at that speed, through the model.</summary>
    private void DriveMove(int i, ref Body b, float wx, float wz)
    {
        var t = i - FirstTruck; ref var d = ref _drive[t]; if (d.Id != b.Id) DriveFresh(t, b.Id); var k = DK(b.Kind); var want = MathF.Sqrt(wx * wx + wz * wz);
        if (want < 0.05f) { DriveStep(i, ref b, k, 0, 0, false); return; } var alpha = Angle(b.Yaw, MathF.Atan2(wx, wz)); var kappa = 2 * MathF.Sin(alpha) / MathF.Max(2, k.LookAhead);
        DriveStep(i, ref b, k, want * MathF.Max(0.2f, MathF.Cos(alpha)), k.Wheels ? MathF.Atan(k.Wheelbase * kappa) : MathF.Sign(alpha) * MathF.Min(k.PivotRate, MathF.Abs(alpha)), false);
    }

    // ---- One thread, every tick before anybody moves (from StepRides)

    /// <summary>Hits of the last tick, plans for those that want a way, ruts (twice a second), and vehicles that gave up end their orders.</summary>
    private void StepDrive()
    {
        if (_w is null) return; EnsurePlanner(); var first = FirstTruck;
        for (var t = 0; t < TruckSlots; t++) { if (_driveHitN[t] > 0) DriveHits(t); ref var b = ref _b[first + t]; if (b.Act == Act.Dead || b.Gone) continue; if (_drive[t].Id != b.Id) DriveFresh(t, b.Id); }
        var made = 0; var most = Math.Max(1, PlanNumbers.PerTick);
        for (var n = 0; n < TruckSlots && made < most; n++) { var t = (_planNext + n) % TruckSlots; ref var d = ref _drive[t]; if (d.Plan != 1 || !d.HasGoal || !_b[first + t].Able) continue; PlanWay(t); made++; _planNext = (t + 1) % TruckSlots; }
        for (var t = 0; t < TruckSlots; t++)
        {
            ref var d = ref _drive[t]; if (d.Cant && !d.CantSaid) { d.CantSaid = true; CantGetThere(t); }
            if (d.Unload && MathF.Abs(d.V) < 0.25f) { d.Unload = false; UnloadNow(t); }
        }
        if (_tick % 10 == 3) Ruts();
        StepTips(); // v031-melee (plan 07 A.8): vehicles rolling, landing, and being put back on their wheels (BattleSim.War.Tip.cs)
    }

    /// <summary>Gave up: the order of whoever it carries or is ends, and it waits where it stands.</summary>
    private void CantGetThere(int t)
    {
        var i = FirstTruck + t; ref var b = ref _b[i]; _task[i] = new Task { Duty = Duty.Hold, X = b.X, Z = b.Z, Node = -1, Other = -1 }; ref var r = ref _w!.Rides[t]; _truckHeld[t] = 0;
        if (r.Lift == Lift.None || (uint)r.Squad >= (uint)_squads.Length) return; var q = _squads[r.Squad];
        if (r.Holds >= 0) { q.GoX = b.X; q.GoZ = b.Z; _rideGoX[t] = q.GoX; _rideGoZ[t] = q.GoZ; q.Order = Order.Hold; q.Since = _tick; return; } // aboard: they wait for a new order
        if (q.Order is Order.Reinforce or Order.Counter or Order.FallBack) { q.Order = Order.Hold; q.Since = _tick; q.GoX = b.X; q.GoZ = b.Z; }
    }

    private void DriveHits(int t)
    {
        var n = _driveHitN[t]; _driveHitN[t] = 0; var truck = FirstTruck + t; ref var v = ref _b[truck]; if (!v.Able) return; var k = DK(v.Kind); ref var d = ref _drive[t]; var mass = _d.Kinds[v.Kind].Mass;
        for (var h = 0; h < n; h++)
        {
            var hit = _driveHits[t * DriveHitsEach + h]; var o = hit.Other; float hx = MathF.Sin(v.Yaw), hz = MathF.Cos(v.Yaw); var dir = new Vector3(hx * MathF.Sign(d.V == 0 ? 1 : d.V), 0.4f, hz * MathF.Sign(d.V == 0 ? 1 : d.V));
            switch (hit.Kind)
            {
                case 1: // run down
                {
                    if ((uint)o >= (uint)_b.Length) break; ref var m = ref _b[o]; if (m.Act == Act.Dead || m.Gone) break; var harm = k.CrushHarm * hit.Speed * m.Dice.Range(0.7f, 1.3f);
                    _h.Add(new Happening(HappeningKind.Hit, 0, m.Id, v.Id, 255, m.X, m.Z, 0.6f, dir * hit.Speed, MathF.Min(1, harm / MathF.Max(1, m.Full))));
                    if (m.Side == Side.Humans) { m.Climb = MathF.Max(m.Climb, 1.2f); m.VX += dir.X * hit.Speed; m.VZ += dir.Z * hit.Speed; HurtPerson(o, harm, dir * (2 + hit.Speed), 0.15f, 0, _d.People.Down, 0, LossCause.Vehicles); }
                    else { Spilled(m, harm); m.Hp -= Mighty(harm, m.Hp); if (m.Hp <= 0 && !Spared(ref m)) { Tally.ByBlade++; Kill(o, dir * (2 + hit.Speed), 0.3f, 0); } }
                    d.V *= 0.92f; break;
                }
                case 2: // a big bug rammed: both hurt, by mass
                {
                    if ((uint)o >= (uint)_b.Length) break; ref var m = ref _b[o]; if (m.Act == Act.Dead || m.Gone) break; var theirs = _d.Kinds[m.Kind].Mass; var share = mass / (mass + theirs);
                    var harm = k.RamHarm * hit.Speed * share * 10; Spilled(m, harm); m.Hp -= Mighty(harm, m.Hp); if (m.Hp <= 0 && !Spared(ref m)) Kill(o, dir * hit.Speed, 0.2f, 0);
                    HurtVehicle(truck, k.RamHarm * hit.Speed * (1 - share) * 10, -dir); break;
                }
                case 3: // another vehicle
                {
                    if ((uint)o >= (uint)_b.Length || !_b[o].Able) break; var theirs = _d.Kinds[_b[o].Kind].Mass; var share = mass / (mass + theirs);
                    HurtVehicle(o, k.RamHarm * hit.Speed * share * 10, dir); HurtVehicle(truck, k.RamHarm * hit.Speed * (1 - share) * 10, -dir); break;
                }
                case 4: HurtVehicle(truck, k.RamHarm * hit.Speed * 10, -dir); break; // a wall
            }
        }
    }

    /// <summary>A vehicle takes a knock: v0.1.2 (armour W4) through its plate and on into the parts in the way (BattleSim.War.Armour.cs ArmourKnock); destroyed at nought.</summary>
    private void HurtVehicle(int truck, float harm, Vector3 dir)
    {
        ref var b = ref _b[truck]; if (!b.Able || harm <= 0) return; ArmourKnock(truck, harm, dir);
    }

    /// <summary>Ruts (board q56): every half second, one stroke a side for each vehicle that has gone rutEvery metres since its last, the longest waiting first, at most plan.ruts a pass;
    /// on soft ground pressed in (Earth.Rut), on firm ground worn (Earth.Wear), both fading like foot paths. A pivoting tank churns where it turns. Roads are worn as before.</summary>
    private void Ruts()
    {
        var w = _w!; var e = _field.Land; var most = PlanNumbers.Ruts; var first = FirstTruck;
        for (var pass = 0; pass < most; pass++)
        {
            var best = -1; var bestOwed = 0f;
            for (var t = 0; t < TruckSlots; t++)
            {
                ref var b = ref _b[first + t]; if (!b.Able || b.Role != Role.Driver) continue; ref var d = ref _drive[t]; var k = DK(b.Kind); var (lx, lz, rx, rz) = Wheels4(b, k);
                if (!d.Rutted) { d.RutLX = lx; d.RutLZ = lz; d.RutRX = rx; d.RutRZ = rz; d.Rutted = true; continue; }
                var owed = MathF.Sqrt((lx - d.RutLX) * (lx - d.RutLX) + (lz - d.RutLZ) * (lz - d.RutLZ)) / MathF.Max(0.5f, k.RutEvery); var churn = !k.Wheels && MathF.Abs(d.YawRate) > 0.25f && MathF.Abs(d.V) < 0.5f;
                if (churn) owed = MathF.Max(owed, 1.01f); if (owed >= 1 && owed > bestOwed) { bestOwed = owed; best = t; }
            }
            if (best < 0) break;
            {
                ref var b = ref _b[first + best]; ref var d = ref _drive[best]; var k = DK(b.Kind); var (lx, lz, rx, rz) = Wheels4(b, k); var soft = SoftAt(d.Wet, b.X, b.Z);
                var onStrip = OnStrip(b.X, b.Z); // v0310-strip: an airstrip takes no ruts and never becomes a road
                if (e is not null && !onStrip)
                {
                    if (!k.Wheels && MathF.Abs(d.YawRate) > 0.25f && MathF.Abs(d.V) < 0.5f) GroundWear(e, b.X, b.Z, k.Long * 0.5f, k.Churn, true, b.Side); // a pivot churns a ring
                    else if (soft > 0.3f) { if (!Trenched(d.RutLX, d.RutLZ, lx, lz)) GroundRut(e, d.RutLX, d.RutLZ, lx, lz, k.RutWidth * 0.5f, b.Side); if (!Trenched(d.RutRX, d.RutRZ, rx, rz)) GroundRut(e, d.RutRX, d.RutRZ, rx, rz, k.RutWidth * 0.5f, b.Side); } // never across a trench: it dips through harmlessly (board q57)
                    else { GroundWear(e, (d.RutLX + lx) * 0.5f, (d.RutLZ + lz) * 0.5f, k.RutWidth, k.RutPress, true, b.Side); GroundWear(e, (d.RutRX + rx) * 0.5f, (d.RutRZ + rz) * 0.5f, k.RutWidth, k.RutPress, true, b.Side); }
                }
                if (b.VX * b.VX + b.VZ * b.VZ > 4 && !onStrip) w.Ways.Wear(b.X, b.Z, 4); // wheels make roads (as before)
                d.RutLX = lx; d.RutLZ = lz; d.RutRX = rx; d.RutRZ = rz;
            }
        }
    }

    /// <summary>A rut stroke from a to b would cross a trench (its ends, its middle).</summary>
    private bool Trenched(float ax, float az, float bx, float bz) => _g.Dug(ax, az) || _g.Dug(bx, bz) || _g.Dug((ax + bx) * 0.5f, (az + bz) * 0.5f);

    /// <summary>Where its back wheels (or track ends) are: left x, z, right x, z.</summary>
    private static (float, float, float, float) Wheels4(in Body b, BattleData.DriveKind k)
    {
        float hx = MathF.Sin(b.Yaw), hz = MathF.Cos(b.Yaw), rx = -hz, rz = hx, back = k.Long * 0.3f, side = MathF.Max(0.3f, k.Wide * 0.5f - 0.35f);
        return (b.X - hx * back - rx * side, b.Z - hz * back - rz * side, b.X - hx * back + rx * side, b.Z - hz * back + rz * side);
    }

    // ---- The table's boxes, and men and bugs against them (BattleSim.Move.cs)

    /// <summary>Every tick with the table, one thread: each vehicle's box as it stands now.</summary>
    private void VehicleBoxes()
    {
        _vliveN = 0; if (_w is null) return; var first = FirstTruck;
        for (var t = 0; t < TruckSlots; t++)
        {
            ref var b = ref _b[first + t]; ref var v = ref _vbox[t]; v.Live = b.Act != Act.Dead && !b.Gone && b.Role == Role.Driver; if (!v.Live) continue; var k = DK(b.Kind); _vlive[_vliveN++] = first + t;
            v.X = b.X; v.Z = b.Z; v.S = MathF.Sin(b.Yaw); v.C = MathF.Cos(b.Yaw); v.HL = k.Long * 0.5f; v.HW = k.Wide * 0.5f; v.VX = b.VX; v.VZ = b.VZ; v.Mass = _d.Kinds[b.Kind].Mass;
            ref readonly var d = ref _drive[t]; if (d.Id == b.Id && d.Lies != 0) { var (off, hw) = LyingBox(k, d.Lies, MathF.Sign(d.Tip)); v.X += -v.C * off; v.Z += v.S * off; v.HW = hw; } // v031-melee (plan 07 A.8): on its side or roof, where the rolled hull lies
        }
    }

    /// <summary>A man or bug against a vehicle's box: pushed out of it by mass, the shortest way; a man in front of one that comes at him steps aside. In a trench (or dug in) nothing:
    /// a tank dips over him harmlessly (board q57).</summary>
    private void BoxBeside(ref Body b, BattleData.KindData k, int vehicle, ref float px, ref float pz)
    {
        if (b.InTrench || b.Riding || DugIn(b)) return; ref readonly var v = ref _vbox[vehicle - FirstTruck]; if (!v.Live) return;
        float dx = b.X - v.X, dz = b.Z - v.Z, rx = -v.C, rz = v.S, u = dx * rx + dz * rz, w = dx * v.S + dz * v.C, r = k.Radius;
        float pu = v.HW + r - MathF.Abs(u), pw = v.HL + r - MathF.Abs(w); var share = v.Mass / (v.Mass + k.Mass);
        if (pu > 0 && pw > 0)
        {
            if (pu < pw) { var p = MathF.Min(pu, 1.2f) * 7 * share * MathF.Sign(u == 0 ? 1 : u); px += rx * p; pz += rz * p; }
            else { var p = MathF.Min(pw, 1.2f) * 7 * share * MathF.Sign(w == 0 ? 1 : w); px += v.S * p; pz += v.C * p; }
            return;
        }
        // Coming at him: he steps out of its way.
        if (b.Side != Side.Humans) return; var speed = v.VX * v.S + v.VZ * v.C; if (MathF.Abs(speed) < 0.5f) return; var ahead = w * MathF.Sign(speed);
        if (ahead > v.HL - 0.5f && ahead < v.HL + 3 + MathF.Abs(speed) && MathF.Abs(u) < v.HW + r + 0.6f) { var side = (u >= 0 ? 1 : -1) * 2.2f; px += rx * side; pz += rz * side; }
    }

    /// <summary>How far a point is from a vehicle's box (0 inside).</summary>
    private float BoxGap(int vehicle, float x, float z)
    {
        ref readonly var v = ref _vbox[vehicle - FirstTruck]; float dx = x - v.X, dz = z - v.Z, u = MathF.Abs(dx * -v.C + dz * v.S) - v.HW, w = MathF.Abs(dx * v.S + dz * v.C) - v.HL;
        return MathF.Sqrt(MathF.Max(0, u) * MathF.Max(0, u) + MathF.Max(0, w) * MathF.Max(0, w));
    }

    /// <summary>v0.1.7: the nearest point of vehicle i's hull box (oriented length and width from its data) to x, z, for a bug going to bite it. False if i isn't a live vehicle.
    /// Inside the box: the middle, and <paramref name="inside"/> is set (it is as close as it gets). Reads only.</summary>
    private bool HullPoint(int i, float x, float z, out float px, out float pz, out bool inside)
    {
        px = pz = 0; inside = false; if (!IsVehicle(i)) return false; ref readonly var v = ref _vbox[i - FirstTruck]; if (!v.Live) return false;
        float dx = x - v.X, dz = z - v.Z, u = dx * -v.C + dz * v.S, w = dx * v.S + dz * v.C, cu = Math.Clamp(u, -v.HW, v.HW), cw = Math.Clamp(w, -v.HL, v.HL);
        if (cu == u && cw == w) { inside = true; px = v.X; pz = v.Z; return true; }
        px = v.X - cu * v.C + cw * v.S; pz = v.Z + cu * v.S + cw * v.C; return true;
    }

    // ---- For the picture and the panels

    /// <summary>View.cs (BodyView Steer and Slip, drive W3): the front wheels' angle (wheels; above 0 the nose swings as the yaw grows) or the right track's speed less the left's
    /// (tracks); and how much faster the wheels or tracks run than the ground (spinning in mud).</summary>
    private void DriveView(int i, ref BodyView v)
    {
        if (!IsVehicle(i)) return; ref readonly var d = ref _drive[i - FirstTruck]; if (d.Id != _b[i].Id) return; var k = DK(_b[i].Kind); v.Steer = k.Wheels ? d.Steer : d.Right - d.Left; v.Slip = d.Slip; v.Tip = d.Tip; // v031-melee: its roll (BodyView.Tip)
    }

    /// <summary>What a vehicle's label adds now: "Reversing", "Waiting", "Can't get there", "Turning", "Bogged down"; null for nothing.</summary>
    private string? DriveSays(int truck) => !IsVehicle(truck) || _drive[truck - FirstTruck].Id != _b[truck].Id ? null : _drive[truck - FirstTruck].Says switch
    {
        DriveSaysReversing => "Reversing", DriveSaysWaiting => "Waiting", DriveSaysCant => "Can't get there", DriveSaysTurning => "Turning", DriveSaysBogged => "Bogged down", _ => MendSays(truck - FirstTruck), /* v0.3.9 (v039-upkeep): "Off to the repair depot" (BattleSim.War.RepairDepot.cs) */
    };
}
