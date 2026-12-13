using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.3, v033-bomber (H08; E:/Dirtside-data/v033-prep/plan-v033-bomber.md): the Mourner, our men's Bomber bug. This file: the body's own tick and every rule that hurts or marks it.
// Its household (a flight) and the Hive's use of it are in BattleSim.War.MournerHive.cs.
// - Its height is Body.Air (metres above the ground under it), written only here (and by the thrown fall once it is dead). A living Mourner is never on the thrown list.
//   Flies(i) (BattleSim.V033.cs) is the one test every way a bug can be hurt asks: bullets meet it at its height (the table's Foot), bursts reach it by the real distance
//   (FlyerReach), flame, gas, mines, wire, vehicles, bayonets and charges never reach it aloft.
// - Its own tick (Wings, many threads) writes only its body, its _wing entry and its deeds; it reads others only through the snapshot (_s). Phases: perched on the ground,
//   the take-off run (Act.Run), in the air in file (Act.Fly), the bombing run, home, the glide in and the landing (Act.Land), the lift of a body (Act.Lift), carrying in tandem
//   (Act.Carry), a wing shot off (it spirals down: Act.Fall), and lame on the ground (it waddles home; a Medbug may grow the wing back).
// - The stone: taken perched at the roost while the place's dig stands (Load = iron ore, one: the picture's "stone in the cradle"; no goods are counted), let go a fall's lead
//   short of whatever of ours has fired within its sight (FxKind.Drop), a round of Stone (18) that falls the whole way and lands through Blast.
// Nothing here allocates once the war runs: the per-body arrays are made once (lazily, on one thread).
public sealed partial class BattleSim
{
    /// <summary>Per body: a Mourner's own state (<see cref="WingState"/>). Sized lazily in StepFlights (one thread); an old save lacks it.</summary>
    private WingState[] _wing = [];
    /// <summary>Per body: the tick it last fired (ours only; -100000 never). What a Mourner on a raid looks for. Sized lazily in Fired (one thread).</summary>
    private int[] _shotAt = [];
    /// <summary>A ring of bunkers whose ports have fired lately: the building's Number, where it stands, when (the men inside are hidden by its roof; the bunker is not).</summary>
    private readonly int[] _portNumber = new int[32], _portAt = new int[32]; private readonly float[] _portX = new float[32], _portZ = new float[32]; private int _portN;

    /// <summary>The Mourner's wing parts (bodies.json part order: the twelve of every bug, then wing_l 12, wing_r 13).</summary>
    private const int WingL = 12, WingR = 13; private const ushort WingBits = 1 << WingL | 1 << WingR;
    /// <summary>What a stone in the cradle is to the picture: a load of one iron ore (the Hive's stores never see it).</summary>
    private const byte StoneLoad = (byte)Good.IronOre;
    /// <summary>The bomb run's "no target".</summary>
    private const int NoMark = -1;

    /// <summary>Its cruise height over the ground ahead: the kind's "flies" (bodies.json), else tactics mourner.cruise.</summary>
    private float CruiseOf(BattleData.KindData k) => k.Flies > 0 ? k.Flies : Mo.Cruise;

    /// <summary>The Medbugs' regrow mask: legs, working limbs, plates; a Mourner's wings too.</summary>
    private static int RegrowMask(in Body q) => 0x7FF | (q.Role == Role.Mourner ? WingBits : 0);

    // ================================================================================================================================================================
    // The body's own tick (many threads).

    partial void Wings(int i, ref Body b, Household h, FxList fx, ref bool took)
    {
        took = true; var k = _d.Kinds[b.Kind]; b.InTrench = false; b.Job = BodyJob.None;
        if (_w is null || (uint)i >= (uint)_wing.Length) { b.Air = 0; b.VY = 0; Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; } // a battle has no flights; before StepFlights sized the table it waits
        ref var w = ref _wing[i]; if (w.Id != b.Id) w = WingState.Fresh(b.Id, _tick);
        var f = (uint)h.I < (uint)_flights.Length && _flights[h.I].Id == _b[h.First].Id ? _flights[h.I] : default;
        var lame = (b.PartsLost & WingBits) != 0;
        if (w.Phase == WingState.Falling) { Spiral(i, ref b, ref w, fx); return; }
        if (lame && b.Air > 0.05f) { w.Phase = WingState.Falling; w.PhaseAt = _tick; b.VY = 0; DropPair(ref w); Spiral(i, ref b, ref w, fx); return; } // a wing gone aloft: down it comes
        if (lame) { Lame(i, ref b, ref w, h, in f, k); return; }
        if (w.Phase == WingState.Grounded) Phase(ref w, WingState.Perched); // its wing grew back
        if (w.Corpse >= 0 && !w.Leads && Mates(i, ref b, ref w, fx)) return; // the second of a carrying pair keeps station on the first
        switch (w.Phase)
        {
            case WingState.Perched: Perched(i, ref b, ref w, h, in f, k); return;
            case WingState.TakeOff: Running(i, ref b, ref w, k, fx); return;
            case WingState.Landing: Landing(i, ref b, ref w, fx); return;
            case WingState.Lift: Lifting(i, ref b, ref w, fx); return;
        }
        Aloft(i, ref b, ref w, h, in f, k, fx);
    }

    private void Phase(ref WingState w, byte phase) { if (w.Phase == phase) return; w.Phase = phase; w.PhaseAt = _tick; }
    private float Since(in WingState w) => (_tick - w.PhaseAt) * Dt;
    /// <summary>Its slot in the flight (0 leads), for its place in the file and its spot on the ground.</summary>
    private static int SlotIn(int i, Household h) => Math.Max(0, i - h.First);
    /// <summary>Its own spot round a point on the ground (a ring, so a flight never lands on itself).</summary>
    private (float, float) SpotRound(float x, float z, int slot, float r)
    {
        if (slot == 0) return (x, z); var a = slot * 2.39996f; var edge = _g.Half - 4; return (Math.Clamp(x + r * MathF.Sin(a), -edge, edge), Math.Clamp(z + r * MathF.Cos(a), -edge, edge));
    }
    private float Ring(BattleData.KindData k) => MathF.Max(4, k.Radius * 4);

    /// <summary>On the ground, whole: a stone at the roost, the trade, men too near, and the flight's order. Reads others through the table and the snapshot.</summary>
    private void Perched(int i, ref Body b, ref WingState w, Household h, in FlightState f, BattleData.KindData k)
    {
        var mo = Mo; b.Air = 0; b.VY = 0; Move(i, ref b, 0, 0, false); if (b.Act != Act.Throw || b.ActTime > mo.DropClip) Do(ref b, Act.Idle);
        if (Wild(h)) return; // gone wild it sits where it landed
        var slot = SlotIn(i, h); var (rx, rz) = SpotRound(f.RoostX, f.RoostZ, slot, Ring(k)); var atRoost = f.Id != 0 && Dist(b.X, b.Z, rx, rz) < mo.GlideFrom;
        if (atRoost && f.Stones && b.Load == 0 && w.Corpse < 0 && Since(w) >= mo.Reload) { b.Load = StoneLoad; b.Many = 1; } // a stone from the dig's spoil
        if (w.Corpse >= 0) { if (w.Leads || w.Mate >= 0) { var (cx, cz) = CorpseSpot(i, ref w); StartRun(i, ref b, ref w, WingState.Cruise, cx, cz); } return; } // the trade: out to the body
        if ((i + _tick) % ISimView.TicksPerSecond == 0 && b.Hp > b.Full * 0.5f && Closest(b.X, b.Z, mo.FleeNear, Side.Humans, false) >= 0) { w.CircleX = b.X; w.CircleZ = b.Z; StartRun(i, ref b, ref w, WingState.Circle, b.X, b.Z); return; } // men too near: up and away
        if (f.Id == 0) return;
        switch (f.Ord)
        {
            case FlightState.Raid: if (b.Load != 0) StartRun(i, ref b, ref w, WingState.Cruise, f.X, f.Z); else if (!atRoost) StartRun(i, ref b, ref w, WingState.Home, rx, rz); break; // home for a stone first
            case FlightState.Move or FlightState.Hold: { var (sx, sz) = SpotRound(f.X, f.Z, slot, Ring(k)); if (Dist(b.X, b.Z, sx, sz) > mo.GlideFrom * 0.6f) StartRun(i, ref b, ref w, WingState.Cruise, sx, sz); break; }
            default: if (!atRoost) StartRun(i, ref b, ref w, WingState.Home, rx, rz); break;
        }
    }

    /// <summary>The take-off run begins: down the steepest slope within mourner.runProbe m (mourner.runSlope m), on the flat towards where it goes (mourner.runFlat m).</summary>
    private void StartRun(int i, ref Body b, ref WingState w, byte after, float gx, float gz)
    {
        var mo = Mo; float here = _g.Walk(b.X, b.Z), best = 0, yaw = MathF.Atan2(gx - b.X, gz - b.Z); var probe = MathF.Max(1, mo.RunProbe);
        for (var n = 0; n < 8; n++) { var a = n * MathF.Tau / 8; var drop = (here - _g.Walk(b.X + probe * MathF.Sin(a), b.Z + probe * MathF.Cos(a))) / probe; if (drop > best) { best = drop; yaw = a; } } // the eight ways round it
        w.RunYaw = yaw; w.RunLeft = best >= mo.SlopeLeast ? mo.RunSlope : mo.RunFlat; w.After = after; w.HeadX = gx; w.HeadZ = gz; Phase(ref w, WingState.TakeOff);
    }

    /// <summary>The take-off run: a walker through Move (wire, trenches and footing hold it), then it climbs out.</summary>
    private void Running(int i, ref Body b, ref WingState w, BattleData.KindData k, FxList fx)
    {
        var mo = Mo; b.Air = 0; b.VY = 0; var legs = BitOperations.PopCount((uint)(b.PartsLost & 15)); var v = MathF.Max(0.5f, mo.Run * (1 - 0.2f * legs)); float x0 = b.X, z0 = b.Z;
        Move(i, ref b, MathF.Sin(w.RunYaw) * v, MathF.Cos(w.RunYaw) * v, true); Do(ref b, Act.Run); if (b.Carries >= 0) CarryDeed(i, fx);
        w.RunLeft -= MathF.Sqrt((b.X - x0) * (b.X - x0) + (b.Z - z0) * (b.Z - z0));
        if (Since(w) > mo.RunStuck + mo.RunSlack * MathF.Max(mo.RunFlat, mo.RunSlope) / v) { w.RunYaw += MathF.PI * 0.5f; w.PhaseAt = _tick; } // held up: another way
        if (w.RunLeft > 0) return; b.Air = 0.05f; b.VX = MathF.Sin(b.Yaw) * v; b.VZ = MathF.Cos(b.Yaw) * v; Phase(ref w, w.After); Do(ref b, b.Carries >= 0 ? Act.Carry : Act.Fly);
    }

    /// <summary>Touched down: Act.Land for mourner.landTime, then perched (or lifting a body, or a body brought home).</summary>
    private void Landing(int i, ref Body b, ref WingState w, FxList fx)
    {
        b.Air = 0; b.VY = 0; Move(i, ref b, 0, 0, false); Do(ref b, Act.Land); if (b.Carries >= 0) CarryDeed(i, fx); if (Since(w) < Mo.LandTime) return;
        if (w.After == WingState.Lift) { Phase(ref w, WingState.Lift); Do(ref b, Act.Lift); return; }
        if (b.Carries >= 0 && Dist(b.X, b.Z, w.HomeX, w.HomeZ) < Mo.GlideFrom) { ref var d = ref fx.Add(FxKind.Home, i); d.W = 0; d.At = 0.5f; } // the body is home: the deed pass hands it to the Hive (BroughtHome); the pair stays up top. Down anywhere else (gone wild): StepFlights lets it go there
        Phase(ref w, WingState.Perched); Do(ref b, Act.Idle);
    }

    /// <summary>The first of a pair at the body: the second at its legs, a while lifting, then the Pick deed and up.</summary>
    private void Lifting(int i, ref Body b, ref WingState w, FxList fx)
    {
        b.Air = 0; Move(i, ref b, 0, 0, false); Do(ref b, Act.Lift); var c = w.Corpse;
        if (!w.Leads || c < 0) { if (c < 0) Phase(ref w, WingState.Perched); return; } // the second waits in Mates
        if (b.Carries == c) { var (rx, rz) = (w.HomeX, w.HomeZ); StartRun(i, ref b, ref w, WingState.Carry, rx, rz); w.HeadX = rx; w.HeadZ = rz; return; } // lifted: home
        var m = w.Mate; var ready = (uint)m < (uint)_s.Length && _s[m].Alive && !_s[m].Aloft && _s[m].Act == Act.Lift && Dist(_s[m].X, _s[m].Z, b.X, b.Z) < Mo.PairGap + 4;
        if (ready && b.ActTime >= Mo.LiftTime && (_tick + i) % 4 == 0) fx.Add(FxKind.Pick, i, c); // the deed pass takes it if it still lies there (Fight.cs Pick)
        if (Since(w) > Mo.LiftMost) { w.Corpse = -1; w.Mate = -1; Phase(ref w, WingState.Perched); } // nothing came of it: FlightHive frees the second and the body
    }

    /// <summary>The second of a carrying pair: once the first has the body, it keeps station pairGap behind and pairUp above (the man hangs between them); on the ground it lifts
    /// beside it. False: not carrying yet (it flies out and lands by its own tick).</summary>
    private bool Mates(int i, ref Body b, ref WingState w, FxList fx)
    {
        var lead = w.Mate; var c = w.Corpse; if ((uint)lead >= (uint)_s.Length || (uint)c >= (uint)_b.Length) { w.Mate = w.Corpse = -1; return false; }
        ref readonly var s = ref _s[lead]; var carried = _b[c].Carrier == lead; // the body is written only in the deed pass: safe to read here
        if (!s.Alive || s.Gone) { w.Mate = w.Corpse = -1; if (b.Air > 0.05f) { Phase(ref w, WingState.Home); return false; } Phase(ref w, WingState.Perched); return false; }
        if (!carried) { if (_b[c].Gone || _b[c].Carrier >= 0) { w.Mate = w.Corpse = -1; Phase(ref w, b.Air > 0.05f ? WingState.Home : WingState.Perched); } return false; } // delivered, or taken by another
        var mo = Mo; float sy = MathF.Sin(s.Yaw), cy = MathF.Cos(s.Yaw), lx = s.X + s.VX * Dt, lz = s.Z + s.VZ * Dt; var edge = _g.Half - 2;
        b.X = Math.Clamp(lx - sy * mo.PairGap, -edge, edge); b.Z = Math.Clamp(lz - cy * mo.PairGap, -edge, edge); b.VX = s.VX; b.VZ = s.VZ; b.Yaw = b.AimYaw = s.Yaw;
        var leadAir = s.Aloft ? MathF.Max(0, s.Foot - _g.Walk(s.X, s.Z)) : 0; b.Air = leadAir > 0.05f ? MathF.Max(0.05f, s.Foot + mo.PairUp - _g.Walk(b.X, b.Z)) : 0; b.VY = 0; b.LastX = b.X; b.LastZ = b.Z;
        Do(ref b, s.Act switch { Act.Run => Act.Run, Act.Land => Act.Land, Act.Lift => Act.Lift, Act.Idle => Act.Idle, _ => Act.Carry }); Phase(ref w, b.Air > 0.05f ? WingState.Carry : WingState.Lift); return true;
    }

    /// <summary>Where the first of a pair lands at the body (its shoulders) and the second (its legs): along the way from home.</summary>
    private (float, float) CorpseSpot(int i, ref WingState w)
    {
        var c = w.Corpse; if ((uint)c >= (uint)_b.Length) return (_b[i].X, _b[i].Z); ref readonly var v = ref _b[c]; float dx = v.X - w.HomeX, dz = v.Z - w.HomeZ, d = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz));
        var half = Mo.PairGap * 0.5f; var side = w.Leads ? 1 : -1; return (v.X + dx / d * half * side, v.Z + dz / d * half * side);
    }

    /// <summary>A Mourner without a wing on the ground: it waddles home on its wrists and four legs, and stands for a Medbug. It never takes off.</summary>
    private void Lame(int i, ref Body b, ref WingState w, Household h, in FlightState f, BattleData.KindData k)
    {
        b.Air = 0; b.VY = 0; if (w.Phase != WingState.Grounded) { Phase(ref w, WingState.Grounded); DropPair(ref w); b.Load = 0; b.Many = 0; }
        if (Wild(h) || f.Id == 0) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; }
        var (rx, rz) = SpotRound(f.RoostX, f.RoostZ, SlotIn(i, h), Ring(k)); float dx = rx - b.X, dz = rz - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var v = k.Walk * b.Pace;
        if (d < Mo.HomeNear) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; } // home: it waits there for a Medbug (one climbs on it walking too: it is slow)
        Move(i, ref b, dx / d * v, dz / d * v, true); Do(ref b, Act.Walk);
    }

    /// <summary>A wing gone aloft: no more lift, it drifts on and spirals towards the lost side; hard ground kills it (mourner.fallKills), softer it lies lame.</summary>
    private void Spiral(int i, ref Body b, ref WingState w, FxList fx)
    {
        var mo = Mo; var g = global::Dirtside.Sim.Planet.Gravity; var edge = _g.Half - 2; var side = (b.PartsLost & 1 << WingL) != 0 ? 1f : -1f;
        b.Yaw = b.AimYaw = b.Yaw + side * mo.Spiral * Dt; var flat = MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ); var drag = Math.Clamp(1 - mo.SpiralDrag * Dt, 0, 1); b.VX = MathF.Sin(b.Yaw) * flat * drag; b.VZ = MathF.Cos(b.Yaw) * flat * drag;
        var y = _g.Walk(b.X, b.Z) + b.Air; float nx = Math.Clamp(b.X + b.VX * Dt, -edge, edge), nz = Math.Clamp(b.Z + b.VZ * Dt, -edge, edge); if (_g.Top(nx, nz) > y) { nx = b.X; nz = b.Z; b.VX = b.VZ = 0; }
        b.VY -= g * Dt; y += b.VY * Dt; b.X = nx; b.Z = nz; var floor = _g.Walk(nx, nz); Do(ref b, Act.Fall); b.Load = 0; b.Many = 0;
        if (y > floor) { b.Air = y - floor; return; }
        var hard = -b.VY; b.Air = 0; b.VY = 0; b.VX = b.VZ = 0; b.LastX = b.X; b.LastZ = b.Z; Phase(ref w, WingState.Grounded);
        if (hard >= mo.FallKills) { b.Hp = 0; fx.Add(FxKind.Die, i).At = 0.5f; } // the ground kills it: the deed pass's Die
        else Do(ref b, Act.Flinch);
    }

    /// <summary>The pair it belonged to is broken by its own fall: the body it carried is let go by the deed pass (StepFlights sees the pair broken); it forgets the pair.</summary>
    private static void DropPair(ref WingState w) { if (!w.Leads) { w.Mate = -1; w.Corpse = -1; } w.Target = NoMark; }

    // ---- In the air.

    private void Aloft(int i, ref Body b, ref WingState w, Household h, in FlightState f, BattleData.KindData k, FxList fx)
    {
        var mo = Mo; var slot = SlotIn(i, h); var wild = Wild(h);
        float gx, gz, high = CruiseOf(k), speed = mo.Fly; var act = Act.Fly;
        if (wild && w.Phase is not (WingState.Glide)) { w.After = WingState.Perched; w.HeadX = b.X + MathF.Sin(b.Yaw) * b.Air / MathF.Max(0.05f, mo.Glide); w.HeadZ = b.Z + MathF.Cos(b.Yaw) * b.Air / MathF.Max(0.05f, mo.Glide); Phase(ref w, WingState.Glide); }
        switch (w.Phase)
        {
            case WingState.Carry:
            {
                if (b.Carries < 0) { Phase(ref w, WingState.Home); goto case WingState.Home; } // the body was let go (its second fell)
                gx = w.HomeX; gz = w.HomeZ; speed = mo.CarrySpeed; high = mo.CarryHigh; act = Act.Carry; CarryDeed(i, fx);
                if (Dist(b.X, b.Z, gx, gz) < GlideStart(b.Air)) { w.After = WingState.Perched; w.HeadX = gx; w.HeadZ = gz; Phase(ref w, WingState.Glide); }
                else SkyBend(b.X, b.Z, ref gx, ref gz); // v0.3.4 (v034-thatch, B05): round the sky guns it knows (BattleSim.War.SkyLesson.cs)
                break;
            }
            case WingState.Run:
            {
                if (b.Load == 0) { Phase(ref w, WingState.Home); goto case WingState.Home; }
                if (!MarkAt(i, in w, out var tx, out var tz, out var tvx, out var tvz) || Since(w) > 3 * mo.Sight / MathF.Max(1, mo.Fly)) { w.Target = NoMark; Phase(ref w, WingState.Cruise); goto default; } // gone, hidden, or the run is hopeless
                var y = _g.Walk(b.X, b.Z) + b.Air; var fall = MathF.Sqrt(2 * MathF.Max(0.5f, y - _g.Walk(tx, tz)) / global::Dirtside.Sim.Planet.Gravity); float lx = tx + tvx * fall, lz = tz + tvz * fall, px = b.X + b.VX * fall, pz = b.Z + b.VZ * fall;
                float fwx = MathF.Sin(b.Yaw), fwz = MathF.Cos(b.Yaw), ox = lx - px, oz = lz - pz, along = ox * fwx + oz * fwz, across = MathF.Abs(-ox * fwz + oz * fwx);
                if (ox * ox + oz * oz < mo.AimSlack * mo.AimSlack || along < 0 && across < mo.AimSlack * 2) { Release(i, ref b, ref w, px, pz, y, fall, fx); goto case WingState.Home; }
                gx = lx; gz = lz; b.Job = BodyJob.Bombing; break;
            }
            case WingState.Home:
            {
                var (rx, rz) = SpotRound(f.Id != 0 ? f.RoostX : b.X, f.Id != 0 ? f.RoostZ : b.Z, slot, Ring(k)); gx = rx; gz = rz; SkyBend(b.X, b.Z, ref gx, ref gz); /* v0.3.4 (v034-thatch) */ File(i, h, ref gx, ref gz, ref speed);
                if (Dist(b.X, b.Z, rx, rz) < GlideStart(b.Air)) { w.After = WingState.Perched; w.HeadX = rx; w.HeadZ = rz; Phase(ref w, WingState.Glide); }
                break;
            }
            case WingState.Glide:
            {
                gx = w.HeadX; gz = w.HeadZ; speed = mo.Fly * mo.GlideSpeed; act = b.Carries >= 0 ? Act.Carry : Act.Fly; if (b.Carries >= 0) CarryDeed(i, fx);
                var d = Dist(b.X, b.Z, gx, gz); if (d < mo.TouchNear && b.Air < mo.TouchHigh || b.Air < 0.15f && d < GlideStart(0) * 0.5f) { b.Air = 0; b.VX *= 0.3f; b.VZ *= 0.3f; Phase(ref w, WingState.Landing); Do(ref b, Act.Land); return; }
                Fly(i, ref b, gx, gz, speed, MathF.Max(0, d - 1) * mo.Glide, true, act); return;
            }
            case WingState.Circle:
            {
                // Put up by men near its perch: round the spot until none are near, then in again (or off on the flight's order).
                var a = (_tick + i * 37) * Dt * mo.Fly / MathF.Max(10, mo.GlideFrom); gx = w.CircleX + MathF.Sin(a) * mo.GlideFrom; gz = w.CircleZ + MathF.Cos(a) * mo.GlideFrom;
                if (f.Id != 0 && f.Ord != FlightState.Roost && !(f.Ord == FlightState.Raid && b.Load == 0)) { Phase(ref w, WingState.Cruise); break; }
                if (Since(w) > mo.CircleMost && (i + _tick) % ISimView.TicksPerSecond == 0 && Closest(w.CircleX, w.CircleZ, mo.FleeNear * mo.FleeClear, Side.Humans, false) < 0) { w.After = WingState.Perched; w.HeadX = w.CircleX; w.HeadZ = w.CircleZ; Phase(ref w, WingState.Glide); }
                break;
            }
            default: // Cruise: the flight's order, in file
            {
                if (w.Corpse >= 0 && w.Leads || w.Corpse >= 0 && w.Mate >= 0)
                {
                    var (cx, cz) = CorpseSpot(i, ref w); gx = cx; gz = cz; SkyBend(b.X, b.Z, ref gx, ref gz); /* v0.3.4 (v034-thatch) */ File(i, h, ref gx, ref gz, ref speed); high = mo.CarryHigh;
                    if (Dist(b.X, b.Z, cx, cz) < GlideStart(b.Air)) { w.After = WingState.Lift; w.HeadX = cx; w.HeadZ = cz; Phase(ref w, WingState.Glide); }
                    break;
                }
                var (rx, rz) = SpotRound(f.RoostX, f.RoostZ, slot, Ring(k));
                if (f.Id == 0 || f.Ord == FlightState.Roost) { Phase(ref w, WingState.Home); gx = rx; gz = rz; SkyBend(b.X, b.Z, ref gx, ref gz); /* v0.3.4 (v034-thatch) */ break; }
                if (f.Ord is FlightState.Move or FlightState.Hold)
                {
                    var (sx, sz) = SpotRound(f.X, f.Z, slot, Ring(k)); gx = sx; gz = sz; SkyBend(b.X, b.Z, ref gx, ref gz); /* v0.3.4 (v034-thatch) */ File(i, h, ref gx, ref gz, ref speed);
                    if (Dist(b.X, b.Z, sx, sz) < GlideStart(b.Air)) { w.After = WingState.Perched; w.HeadX = sx; w.HeadZ = sz; Phase(ref w, WingState.Glide); }
                    break;
                }
                // A raid: without a stone, home for one; with one, to the point, looking for whatever of ours has been firing.
                if (b.Load == 0) { Phase(ref w, WingState.Home); gx = rx; gz = rz; SkyBend(b.X, b.Z, ref gx, ref gz); /* v0.3.4 (v034-thatch) */ break; }
                b.Job = BodyJob.Bombing; gx = f.X; gz = f.Z; var ring = MathF.Max(10, mo.SeekRing); var near = Dist(b.X, b.Z, f.X, f.Z) < ring;
                if (near) { var a = (_tick + i * 53) * Dt * mo.Fly / ring; gx = f.X + MathF.Sin(a) * ring; gz = f.Z + MathF.Cos(a) * ring; w.Seek += Dt; } else { SkyBend(b.X, b.Z, ref gx, ref gz); /* v0.3.4 (v034-thatch) */ File(i, h, ref gx, ref gz, ref speed); }
                if (_tick >= w.LookAt) { w.LookAt = _tick + Math.Max(1, (int)(mo.Look * ISimView.TicksPerSecond)); if (Look(i, ref b, ref w, in f, near)) { Phase(ref w, WingState.Run); break; } }
                if (near && !f.Person && w.Seek > mo.SeekMost / MathF.Max(1, mo.Fly)) { w.Empty = true; w.Seek = 0; Phase(ref w, WingState.Home); } // nothing to stone there: the Hive's raid brings the stone home
                break;
            }
        }
        Fly(i, ref b, gx, gz, speed, high, false, act);
    }

    /// <summary>How far out the glide in begins from this height (never nearer than mourner.glideFrom; mourner.glideSlack m to spare).</summary>
    private float GlideStart(float air) => MathF.Max(Mo.GlideFrom, air / MathF.Max(0.05f, Mo.Glide) + Mo.GlideSlack);

    /// <summary>In file: the nearest of its flight ahead of it in slot order that is flying is followed fileGap behind and a little aside; nobody ahead, it goes where it was going.
    /// Read from the snapshot only.</summary>
    private void File(int i, Household h, ref float gx, ref float gz, ref float speed)
    {
        var mo = Mo; var mk = MournerKind; var ahead = -1; for (var j = i - 1; j >= h.First; j--) { ref readonly var s = ref _s[j]; if (s.Alive && s.Aloft && s.Kind == mk && s.Act is Act.Fly) { ahead = j; break; } }
        if (ahead < 0) return; ref readonly var t = ref _s[ahead]; ref readonly var me = ref _b[i]; if (Dist(t.X, t.Z, gx, gz) > Dist(me.X, me.Z, gx, gz) + mo.FileGap) return; // it isn't going our way
        if (Dist(me.X, me.Z, gx, gz) < mo.GlideFrom * 3) return; // nearly there: each to its own spot
        float sy = MathF.Sin(t.Yaw), cy = MathF.Cos(t.Yaw), side = (i - h.First) % 2 == 0 ? 1 : -1; var px = t.X - sy * mo.FileGap + cy * mo.FileStagger * side; var pz = t.Z - cy * mo.FileGap - sy * mo.FileStagger * side;
        var d = Dist(me.X, me.Z, px, pz); var behind = (px - me.X) * MathF.Sin(me.Yaw) + (pz - me.Z) * MathF.Cos(me.Yaw); speed *= Math.Clamp(1 + behind / MathF.Max(1, mo.FileCatch), mo.FileSlow, MathF.Max(mo.FileSlow, mo.FileFast)); if (d > 2) { gx = px + sy * mo.FileLead; gz = pz + cy * mo.FileLead; }
    }

    /// <summary>One tick of flight towards (gx, gz): it turns at most mourner.turn rad/s, holds its speed, and keeps <paramref name="high"/> m over the highest ground within lookAhead
    /// (glide: over the ground at the spot), climbing at most climb m/s and sinking at most sink (a glide sinks along its slope). It never goes through the ground.</summary>
    private void Fly(int i, ref Body b, float gx, float gz, float speed, float high, bool glide, Act act)
    {
        var mo = Mo; var edge = _g.Half - 2; var want = MathF.Atan2(gx - b.X, gz - b.Z); var turn = Angle(b.Yaw, want); var most = mo.Turn * Dt * (glide ? mo.GlideTurn : 1);
        b.Yaw = b.Yaw + Math.Clamp(turn, -most, most); b.AimYaw = b.Yaw; float fx = MathF.Sin(b.Yaw), fz = MathF.Cos(b.Yaw);
        var y = _g.Walk(b.X, b.Z) + b.Air; b.VX = fx * speed; b.VZ = fz * speed; float nx = Math.Clamp(b.X + b.VX * Dt, -edge, edge), nz = Math.Clamp(b.Z + b.VZ * Dt, -edge, edge);
        var floor = _g.Walk(nx, nz); float target;
        if (glide) target = _g.Walk(gx, gz) + high;
        else { var top = floor; var ahead = MathF.Max(10, mo.LookAhead); for (var n = 1; n <= 3; n++) top = MathF.Max(top, _g.Walk(Math.Clamp(nx + fx * ahead * n / 3, -edge, edge), Math.Clamp(nz + fz * ahead * n / 3, -edge, edge))); target = MathF.Max(top + high, floor + mo.Least); }
        var sink = glide ? MathF.Max(mo.Sink, speed * mo.Glide * 2) : mo.Sink; y += Math.Clamp(target - y, -sink * Dt, mo.Climb * Dt); if (_g.Top(nx, nz) > y) y = _g.Top(nx, nz) + 0.05f; // a wall or a rise faster than it climbs: it scrapes over
        b.X = nx; b.Z = nz; b.Air = MathF.Max(0.05f, y - floor); b.VY = 0; b.LastX = b.X; b.LastZ = b.Z; b.SinceMoved = b.Held = 0;
        if (b.Act == Act.Throw && b.ActTime < mo.DropClip) return; Do(ref b, act);
    }

    /// <summary>The stone leaves the cradle: the Drop deed (one thread) launches it. It turns home for another.</summary>
    private void Release(int i, ref Body b, ref WingState w, float x, float z, float y, float fall, FxList fx)
    {
        ref var d = ref fx.Add(FxKind.Drop, i, w.Target >= 0 ? w.Target : -1); d.X = x; d.Z = z; d.Y = y; d.P = fall; d.DX = b.VX; d.DZ = b.VZ; d.At = 0.5f; d.W = 0;
        b.Load = 0; b.Many = 0; if (w.Sorties < 255) w.Sorties++; w.Target = NoMark; w.Seek = 0; Do(ref b, Act.Throw); Phase(ref w, WingState.Home);
    }

    /// <summary>The first of a carrying pair asks the deed pass to hang the body between the two of them where they are now (after everybody moved).</summary>
    private static void CarryDeed(int i, FxList fx) { ref var d = ref fx.Add(FxKind.Drop, i); d.W = 1; d.At = 0.5f; }

    // ---- What it stones (honest: only what fired within its sight, what shoots at it, or a gun the Hive has seen).

    /// <summary>Once every mourner.look s on a raid: the one of ours that shot at it (while within its sight), else whatever of ours has fired within mourner.firedWithin s within its
    /// sight with a clear line from its eye (nearest to its way first; vehicles by their own body), else a bunker whose ports fired, else (at the order's point) a gun building
    /// the Hive knows of within mourner.seekMost of the point that it sees. Men inside a bunker or a truck are hidden by the roof. True: it has a mark (w.Target).</summary>
    private bool Look(int i, ref Body b, ref WingState w, in FlightState f, bool atPoint)
    {
        var mo = Mo; var since = _tick - (int)(mo.FiredWithin * ISimView.TicksPerSecond); var eye = _g.Walk(b.X, b.Z) + b.Air; var sight2 = mo.Sight * mo.Sight; var n = Math.Min(FirstBug, _s.Length);
        var round = !f.Person && _skyRingN > 0 && Knows(Lesson.Round); // v0.3.4 (v034-thatch, B05): the computer's Mourners leave alone what stands inside a sky ring they know (SkyLesson.cs)
        if (w.StungBy >= 0 && w.StungAt >= since && (uint)w.StungBy < (uint)n && Markable(w.StungBy, b.X, b.Z, eye, sight2) && !(round && InSkyRing(_s[w.StungBy].X, _s[w.StungBy].Z))) { w.Target = w.StungBy; return true; }
        var best = -1; var bs = float.MaxValue; var shot = _shotAt; float fwx = MathF.Sin(b.Yaw), fwz = MathF.Cos(b.Yaw);
        if (shot.Length >= n) for (var j = 0; j < n; j++)
        {
            if (shot[j] < since || HoodHides(j) /* v0.3.4 (contract; v034-sky) */) continue; ref readonly var s = ref _s[j]; if (!s.Alive || s.Gone || s.Inside || s.Side != Side.Humans) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d2 = dx * dx + dz * dz; if (d2 > sight2 || round && InSkyRing(s.X, s.Z)) continue;
            var d = MathF.Sqrt(d2); var score = d + (1 - (dx * fwx + dz * fwz) / MathF.Max(1, d)) * mo.AheadWeight; if (score < bs) { bs = score; best = j; }
        }
        if (best >= 0 && Markable(best, b.X, b.Z, eye, sight2)) { w.Target = best; return true; }
        // A bunker firing from its ports: the stone falls on its roof.
        for (var p = 0; p < _portNumber.Length; p++)
        {
            if (_portAt[p] < since || _portAt[p] == 0 || round && InSkyRing(_portX[p], _portZ[p])) continue; float dx = _portX[p] - b.X, dz = _portZ[p] - b.Z; if (dx * dx + dz * dz > sight2 || !_g.Clear(b.X, eye, b.Z, _portX[p], _g.Walk(_portX[p], _portZ[p]) + 2, _portZ[p])) continue;
            w.Target = -2 - _portNumber[p]; w.TargetX = _portX[p]; w.TargetZ = _portZ[p]; return true;
        }
        if (_craftDownN > 0 && ParkedMark(b.X, eye, b.Z, sight2, round, ref w)) return true; /* v0.3.10 (v0310-minds): an aircraft on the ground */ if (!atPoint) return false;
        // Nothing firing: a gun of ours the Hive knows near the point, if it sees it.
        var known = _hive.Mind.Buildings; var reach = mo.SeekMost * mo.SeekMost; var bd = float.MaxValue; var pick = -1;
        for (var q = 0; q < known.Count; q++)
        {
            var kn = known[q]; if (kn.Gone || (uint)kn.Kind >= (uint)_d.Buildings.Length || !IsGunPost(_d.Buildings[kn.Kind].Does) /* v0.3.4 (contract; v034-sky) */ && !AirMark(kn.Kind) /* v0.3.10 (v0310-minds): or a hangar, or a strip */) continue; float ex = kn.X - f.X, ez = kn.Z - f.Z; if (ex * ex + ez * ez > reach || round && InSkyRing(kn.X, kn.Z)) continue;
            float dx = kn.X - b.X, dz = kn.Z - b.Z, d2 = dx * dx + dz * dz; if (d2 > sight2 || d2 >= bd || !_g.Clear(b.X, eye, b.Z, kn.X, _g.Walk(kn.X, kn.Z) + 1.5f, kn.Z)) continue; bd = d2; pick = q;
        }
        if (pick < 0) return false; w.Target = -2 - known[pick].Number; w.TargetX = known[pick].X; w.TargetZ = known[pick].Z; return true;
    }

    /// <summary>One of ours it may stone: alive, in the open (not inside), within its sight, a clear line from its eye.</summary>
    private bool Markable(int j, float x, float z, float eye, float sight2)
    {
        ref readonly var s = ref _s[j]; if (!s.Alive || s.Gone || s.Inside || s.Side != Side.Humans) return false; float dx = s.X - x, dz = s.Z - z; if (dx * dx + dz * dz > sight2) return false;
        return _g.Clear(x, eye, z, s.X, (s.Foot + s.Head) * 0.5f, s.Z);
    }

    /// <summary>Where its mark is now and how it moves (a body from the snapshot; a building where it was seen). False: gone or hidden.</summary>
    private bool MarkAt(int i, in WingState w, out float x, out float z, out float vx, out float vz)
    {
        x = z = vx = vz = 0; var t = w.Target; if (t == NoMark) return false;
        if (t >= 0) { if ((uint)t >= (uint)_s.Length) return false; ref readonly var s = ref _s[t]; if (!s.Alive || s.Gone || s.Inside) return false; x = s.X; z = s.Z; vx = s.VX; vz = s.VZ; return true; }
        x = w.TargetX; z = w.TargetZ; return true;
    }

    // ================================================================================================================================================================
    // The deed pass, the table, rounds, bursts and deaths (one thread unless said).

    /// <summary>A body of ours fired (a shot, a rocket, anything launched): marked for the Mourners' eyes. A man firing from a truck marks the truck; from a bunker's port, the bunker.</summary>
    partial void Fired(int by, int what)
    {
        if (_w is null || (uint)by >= (uint)_b.Length) return; ref readonly var m = ref _b[by]; if (m.Side != Side.Humans) return;
        if (what >= 0 && what is not (Howitzer or Mortar or Grenade or Rocket or SmokeShell or SalvoRocket or OxPierce or SkyShot /* v0.3.4 (contract; v034-sky) */)) return; // fired, not set off (mines, the dead's bursts, calls from orbit)
        if (_shotAt.Length != _b.Length) { _shotAt = new int[_b.Length]; Array.Fill(_shotAt, -100000); } // once
        { var marked = false; HoodFired(by, ref marked); if (marked) return; } // v0.3.4 (contract; v034-sky): a Sky gun crewman marks his hood, not himself
        _shotAt[by] = _tick; if (m.Where == 4 && (uint)m.Within < (uint)_b.Length) _shotAt[m.Within] = _tick; // riding a vehicle: the vehicle
        if (m.Within >= 0 && InBuilding(m) && Find(m.Within) is { Stands: true } s)
        {
            var slot = -1; for (var p = 0; p < _portNumber.Length; p++) if (_portAt[p] != 0 && _portNumber[p] == s.Number) { slot = p; break; } if (slot < 0) slot = _portN++ % _portNumber.Length;
            _portNumber[slot] = s.Number; _portX[slot] = s.X; _portZ[slot] = s.Z; _portAt[slot] = _tick;
        }
    }

    /// <summary>The deed pass: W 0 a stone leaves the cradle (a Stone round falling the whole way to where it was let go for); W 1 the carried body hangs between the pair now.</summary>
    partial void DropDeed(in Fx f)
    {
        if ((uint)f.A >= (uint)_b.Length) return; ref var m = ref _b[f.A];
        if (f.W == 1) { Hang(f.A); return; }
        var g = _g.Walk(m.X, m.Z); var y = MathF.Max(g + 0.5f, f.Y); // let go in its own tick: it falls even if the Mourner was killed since
        Launch(Stone, f.X, f.Z, MathF.Max(0.1f, f.P), f.A, 0, new RoundFrom(m.X, y, m.Z, (_tick - 1 + f.At) * Dt, RoundKind.Stone));
        if (_w is not null && (uint)m.Group < (uint)_houses.Length && (uint)m.Group < (uint)_flights.Length) _flights[m.Group].Dropped++;
        if (_w is not null && !PersonBugs) Used(Lesson.Sky, "", m.X, m.Z); // the first stone of the war stops fast time once (as Flame bugs; nothing is said)
    }

    /// <summary>The body a pair carries, between them: the middle of the two, their height less mourner.hang, along their way.</summary>
    private void Hang(int lead)
    {
        ref readonly var a = ref _b[lead]; var c = a.Carries; if ((uint)c >= (uint)_b.Length || _b[c].Carrier != lead) return; ref var v = ref _b[c];
        var mate = (uint)lead < (uint)_wing.Length ? _wing[lead].Mate : -1; float ya = _g.Walk(a.X, a.Z) + a.Air, x, z, y;
        if ((uint)mate < (uint)_b.Length && _b[mate].Alive && !_b[mate].Gone) { ref readonly var o = ref _b[mate]; x = (a.X + o.X) * 0.5f; z = (a.Z + o.Z) * 0.5f; y = (ya + _g.Walk(o.X, o.Z) + o.Air) * 0.5f; }
        else { x = a.X - MathF.Sin(a.Yaw) * Mo.PairGap * 0.5f; z = a.Z - MathF.Cos(a.Yaw) * Mo.PairGap * 0.5f; y = ya; }
        v.X = x; v.Z = z; v.Yaw = a.Yaw; var under = _g.Walk(x, z); v.Air = MathF.Max(0, y - Mo.Hang - under); v.VX = v.VZ = 0; v.VY = 0; v.InTrench = false;
    }

    partial void StoneBlast(int what, float size, ref (float Kg, float Damage, float Pen) r) { if (what == Stone) { var s = Ms; r = (MathF.Max(0.001f, s.Kg), s.Damage, s.Pen); } }
    partial void StoneVs(int what, ref float vs) { if (what == Stone) vs = MathF.Max(0, Ms.VsBuildings); }

    /// <summary>A stone lands: the one of ours it falls on (mourner.struckNear) takes it whole, then a small burst of earth and shards through Blast (craters, throws, walls as any).</summary>
    partial void StoneLands(in Flying f, float at, ref bool took)
    {
        if (f.What != Stone) return; took = true; var struck = Closest(f.X, f.Z, MathF.Max(0.05f, Mo.StruckNear), Side.Humans, false); var by = (uint)f.By < (uint)_b.Length ? f.By : 0;
        Blast(f.X, f.Z, 0.05f, Stone, by, struck, at, Ms.Kg); StoneNear(f.X, f.Z); // v0.3.4 (v034-thatch): the ship's computer player notes it (BattleSim.War.HumanSky.cs)
    }

    /// <summary>The table: a Mourner's feet at its height in the air, every tick, standing still or not (bullets aim at it and meet it there; landed, on the ground again).</summary>
    partial void FlyerFoot(int i, in Body b, ref Snap s) => s.Foot = _g.Walk(b.X, b.Z) + MathF.Max(0, b.Air);

    /// <summary>A round from below (it climbs to it) finds a wing mourner.wingShare of the time: the wing on the side it came from.</summary>
    partial void FlyerPart(ref Body b, Vector3 dir, ref int part)
    {
        if (dir.Y <= 0.1f || !b.Dice.Chance(Mo.WingShare)) return; var angle = Angle(b.Yaw, MathF.Atan2(-dir.X, -dir.Z)); part = angle > 0 ? WingL : WingR; // the legs' own rule: a hit from the left side (angle > 0) is the left
    }

    /// <summary>A round of ours struck it: it answers who fired (Look takes him first while it has a stone and he is in sight).</summary>
    partial void FlyerStung(int flyer, int by) { if ((uint)flyer >= (uint)_wing.Length || (uint)by >= (uint)_b.Length || _b[by].Side != Side.Humans) return; _wing[flyer].StungBy = by; _wing[flyer].StungAt = _tick; }

    /// <summary>A burst reaches a flyer by the real distance: its height over the burst's eye counts.</summary>
    partial void FlyerReach(int i, in BurstAt u, ref float full) { ref readonly var b = ref _b[i]; if (b.Air <= 0.05f) return; var h = MathF.Abs(_g.Walk(b.X, b.Z) + b.Air - u.Eye); /* v0.3.4 (v034-sky): true 3D both ways (an air burst above a flyer reaches down as far as up) */ full = MathF.Sqrt(full * full + h * h); }

    /// <summary>One of its bugs killed by a burst of ours fired from further than mourner.farFrom (or from orbit): what teaches it "sky".</summary>
    partial void FarKilled(int i, in BurstAt u)
    {
        if (_w is null || (uint)i >= (uint)_b.Length || _b[i].Side != Side.Bugs || (uint)u.By >= (uint)_b.Length || !OursBurst(u.What, u.By) || Nobodys(u.What) && !_unpointed /* v0.3.10 (v0310-strike): nobody pointed, but it did come from the sky */) return; // v0.3.4 (v034-stores): nor a Magazine going up
        if (u.What is OrbitShell or FlightBomb || FromCraft(u.What) /* v0.3.10 (contract) */) { _hive.FarLost++; if (FromCraft(u.What)) AirStruck(_b[i]); /* v0.3.10 (v0310-minds) */ return; } ref readonly var o = ref _b[u.By]; if (Dist(o.X, o.Z, _b[i].X, _b[i].Z) > Mo.FarFrom) _hive.FarLost++;
    }

    /// <summary>Kill (Act.Dead and the carried body let go already): killed aloft it falls from its height (the thrown fall, its death at height); the body it carried falls too.</summary>
    partial void KilledFlyer(int i, ref Body b)
    {
        if (_w is null) return; float vx = (uint)i < (uint)_s.Length ? _s[i].VX : 0, vz = (uint)i < (uint)_s.Length ? _s[i].VZ : 0; b.Load = 0; b.Many = 0; b.Job = BodyJob.None;
        if ((uint)i < (uint)_wing.Length)
        {
            ref var w = ref _wing[i]; var c = w.Corpse; if (w.Leads && (uint)c < (uint)_b.Length && _b[c].Carrier < 0 && !_b[c].Gone && _b[c].Air > 0.02f) Drop(c, _b[c].Air, vx, vz); // it hung between them
            w.Corpse = -1; w.Mate = -1; w.Target = NoMark; w.Phase = WingState.Perched;
        }
        if (b.Air > 0.02f) { var h = b.Air; Drop(i, h, vx, vz); _chrismLift = h; }
    }

    /// <summary>What our side's hover says: bombing on a raid with a stone, flying in the air, carrying with a body (as any carrier); else as any bug.</summary>
    partial void FlyerDoing(int i, ref byte doing)
    {
        if ((uint)i >= (uint)_b.Length || _b[i].Role != Role.Mourner) return; ref readonly var b = ref _b[i]; var w = (uint)i < (uint)_wing.Length ? _wing[i] : default;
        if (b.Carries >= 0 || w.Corpse >= 0 && w.Phase is WingState.Carry or WingState.Lift) { doing = BugCarries; return; }
        if (b.Air > Mo.Aloft) doing = b.Job == BodyJob.Bombing ? BugBombs : BugFlies; else if (doing == BugFights && b.Act == Act.Throw) doing = BugRests;
    }

    /// <summary>A squad's eyes and a flyer up high: seen against the sky within its sight (the real distance), at night only as far as the night lets them; smoke hides it only while
    /// it is lower than mourner.overSmoke (then the ground rule stands).</summary>
    partial void SkySeen(int t, float d, float sight, ref bool seen)
    {
        ref readonly var s = ref _s[t]; var h = s.Foot - _g.Walk(s.X, s.Z); if (h < Mo.OverSmoke) return; var full = MathF.Sqrt(d * d + h * h);
        seen = full <= sight && NightSees(full, sight, s.X, s.Z);
    }
}

/// <summary>v0.3.3 (v033-bomber): one Mourner's own state (BattleSim.War.Mourner.cs). Id: the body it belongs to (a place raised again starts fresh). Phase and when it began; After: the
/// phase after the take-off run or the glide; Sorties: stones dropped. Leads: the first of a carrying pair; Mate: the other (its place, -1); Corpse: the body they go to or carry (-1);
/// HomeX, HomeZ: where a pair takes it. Target: the mark of a bomb run (a body's place; -2 - a building's Number; -1 none) and where a building stands; StungBy, StungAt: the last of ours
/// whose round struck it, when. LookAt: its next look; Seek: seconds circling the raid's point; Empty: it came home with its stone (StepFlights counts it). RunYaw, RunLeft: the
/// take-off run; HeadX, HeadZ: where its glide comes down; CircleX, CircleZ: the spot it circles when put up.</summary>
internal struct WingState
{
    public const byte Perched = 0, TakeOff = 1, Cruise = 2, Run = 3, Home = 4, Glide = 5, Landing = 6, Falling = 7, Grounded = 8, Lift = 9, Carry = 10, Circle = 11;
    public byte Phase, After, Sorties; public bool Leads, Empty;
    public int Id, PhaseAt, Mate, Corpse, Target, StungBy, StungAt, LookAt;
    public float HomeX, HomeZ, TargetX, TargetZ, RunYaw, RunLeft, HeadX, HeadZ, CircleX, CircleZ, Seek;

    public static WingState Fresh(int id, int tick) => new() { Id = id, PhaseAt = tick, Mate = -1, Corpse = -1, Target = -1, StungBy = -1, StungAt = -100000 };
}
