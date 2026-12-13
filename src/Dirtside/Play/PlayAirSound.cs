using System.Numerics;
using Dirtside.Audio;
using Dirtside.Flight;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.3.10 (issue 92; docs/v0310/20-aircraft-plan.md 8.6, docs/v0310/16-sound-pipeline.md 6): our aircraft, what they let go, the strip, the hangars and the Rocket bug, as they are heard.
/// Only from what the viewer's side is shown (<see cref="IWar.CopyCraft"/>, <see cref="ISimView.CopyRounds"/>, the bodies and happenings it sees), so nothing hidden is ever given away.
/// <list type="bullet">
/// <item>The nearest few aircraft (data/audio.json air.crafts) are heard whole: engine near and far, wheels, the wind under the fans, coughing, burning, a gun that turns, passes. Of the rest only one of each
/// kind, from afar.</item>
/// <item>What begins or ends (an engine lit, a run, a landing, doors, ropes, a fall) is read from how an aircraft changed since the last tick. One seen for the first time is only looked at.</item>
/// <item>A pass is sent some seconds ahead while it flies straight towards its nearest point; the mixer starts it so that its loudest moment meets that point. It ends when the aircraft turns or is hit, or when the view
/// goes somewhere else.</item>
/// <item>From passes.mostRate (4x) on: engines, guns and bursts only. Zoomed far out: the same.</item>
/// </list>
/// <see cref="Hearing"/> calls it: <see cref="Begin"/>, then the happenings, the bodies, <see cref="End"/>. Everything it keeps is a fixed list, emptied by <see cref="StopAll"/> (another war, a save loaded);
/// nothing is made per tick or sound.
/// </summary>
public sealed class PlayAirSound
{
    private const float Dt = 1f / ISimView.TicksPerSecond;
    private const int Most = 64, MostRides = 96, MostDarts = 16, MostBugs = 8, MostHangars = 32, MostCans = 64, MostActs = 24, Layers = 8;
    private const double Never = double.NegativeInfinity;
    /// <summary>Quieter than this is not sent (as in Hearing).</summary>
    private const float Least = 0.0008f;

    /// <summary>One aircraft as the ears keep it. Number 0: a free place. At, Speed: where it is at the tick's end and how fast (m/s). High: over the ground. Far: from the ears. Spin, Aims: how fast it and its gun
    /// turn (radians a second). Push: how fast it gains speed (m/s a second, over some ticks: online every second tick repeats the last). Lit: its engine runs, since LitAt; RunsAt: the last moment it was seen to. Db: its engine's level now. PassAt: when its pass is heard nearest. The rest: when that sound may come again.</summary>
    private struct Plane
    {
        public int Number; public bool Here, Lit; public CraftView V; public Vector3 At, Speed; public float High, Far, Spin, Aims, Push, Db;
        public double LitAt, RunsAt, GunAt, HitAt, ClimbAt, WinchAt, DropAt, PassAt, PassNext;
    }
    /// <summary>A recording that goes along with something: an aircraft (Of: its Number) or a missile (below nought: its Serial). Heard: of a pass, when it is heard nearest. Ends: when it is over by itself. Stops: when it is to be cut, once that is known.</summary>
    private struct Going { public bool On, Pass, Gun; public LoopHandle H; public int Of; public double Heard, Ends, Stops; public float Db; public Vector3 At; }
    /// <summary>A Rocket bug's missile. Serial 0: a free place. Left: when its newest leg began. Climb: how far its whine has climbed. Falls: how many legs in a row it only fell.</summary>
    private struct Dart { public int Serial, Falls; public bool Here, Passed, Spent; public Vector3 At, Speed; public float Left, Climb; }
    /// <summary>A Rocket bug the viewer sees. Id -1: a free place.</summary>
    private struct Rearing { public int Id; public bool Here, Grows; public Act Act; public float X, Z; }
    /// <summary>A hangar. Number 0: a free place.</summary>
    private struct Shed { public int Number; public bool Here, Works; public BayJob Left, Right; public Vector3 At; }
    /// <summary>A smoke can on its way down: its cloud is told apart from a shell's by where and when.</summary>
    private struct Can { public bool On; public float X, Z; public double Lands; }
    /// <summary>A place and a time: Until 0, a free place.</summary>
    private struct Spot { public float X, Z; public double At, Until; }
    /// <summary>What a man near the ears was doing the last time he was looked at. Act Idle: a free place.</summary>
    private struct Busy { public int Id; public Act Act; public bool Here; }

    private readonly ISoundOut _out; private readonly SoundBank _bank; private readonly AirData _k; private readonly float _mostRate, _duckWithin;
    // by kind of aircraft (CraftKind)
    private readonly SoundDef[] _engine, _idle, _start, _stop, _lowPass, _highPass, _fall; private readonly SoundDef?[] _afar;
    private readonly SoundDef _takeoff, _climb, _land, _hurt, _wash, _roll, _gunTurns, _cannon, _chinGun, _release, _whistle, _thud, _clinker, _rain, _touch, _ramp, _door, _ropeOut, _ropeSlide, _ropeLand, _cargo,
        _winch, _lays, _hangarWork, _loadBomb, _loadBelt, _breath, _dig, _rise, _grow, _dartFly, _dartPass, _dartSpent, _hit, _burn, _crash, _settles;

    private readonly CraftView[] _view = new CraftView[Most]; private readonly RoundView[] _rounds = new RoundView[512]; private readonly HangarNow[] _hangars = new HangarNow[MostHangars];
    private readonly Plane[] _p = new Plane[Most]; private readonly Going[] _going = new Going[MostRides]; private readonly Dart[] _darts = new Dart[MostDarts]; private readonly Rearing[] _bugs = new Rearing[MostBugs];
    private readonly Shed[] _sheds = new Shed[MostHangars]; private readonly Can[] _cans = new Can[MostCans]; private readonly Busy[] _acts = new Busy[MostActs];
    private readonly Spot[] _settling = new Spot[8], _down = new Spot[8], _crackles = new Spot[8], _lost = new Spot[8]; private Spot _held;
    private readonly RocketMarkNow[] _marks = new RocketMarkNow[16]; private float _marksSeen; private Vector3 _looked; private bool _jumped; // the newest word of a Rocket bug; where the view was lately, and whether it has just gone elsewhere
    private int _canNext, _settleNext, _downNext, _crackleNext, _lostNext, _lastSerial; private bool _begun;
    private readonly int[] _near; private readonly float[] _nearD; private int _nearN;
    private readonly int[] _breathing; private readonly Vector3[] _breathAt; private readonly float[] _breathD, _breathDb; private int _breathN;
    private readonly LoopSet _loops, _dartLoops, _breaths, _work;
    private readonly Cue[] _one = new Cue[1]; private readonly Cue _ride; private int _seed; private readonly Random _random = new(29);
    private double _whistleAt = Never, _strikeAt = Never, _layAt = Never, _trolleyAt = Never;

    // This tick's, from Begin to End.
    private ISimView? _sim; private IWar? _war; private double _now; private Listener _ears; private int _ticks; private float _rate = 1, _fresh; private bool _quick, _silent, _wide; private Side _me = Side.Humans; private long _tick;

    /// <summary>Sounds sent so far, and loops kept now (the log).</summary>
    public long Sent { get; private set; }
    public int Loops => _loops.Count + _dartLoops.Count + _breaths.Count + _work.Count;

    /// <summary>What <see cref="Hearing"/> plays for the happenings themselves.</summary>
    public SoundDef Strikes { get; } public SoundDef Leaves { get; } public SoundDef Flies { get; } public SoundDef Bomb { get; } public SoundDef Bomblets { get; } public SoundDef FireBomb { get; } public SoundDef SmokePop { get; }
    public SoundDef RocketBurst { get; } public SoundDef BigBomb { get; } public SoundDef DartLaunch { get; } public SoundDef DartBurst { get; } public SoundDef BugDeath { get; } public SoundDef FireStrip { get; } public SoundDef SmokeRun { get; } public SoundDef WreckBurns { get; }

    public PlayAirSound(ISoundOut output, SoundBank bank)
    {
        var d = AudioData.Current; _out = output; _bank = bank; _k = d.Air; _mostRate = d.Passes.MostRate; _duckWithin = d.Duck.Within; SoundDef S(string n) => d.Sound(n);
        _engine = [S("sparrow_engine"), S("billygoat_engine"), S("lifter_engine")]; _idle = [S("sparrow_idle"), S("billygoat_idle"), S("lifter_engine")]; _start = [S("sparrow_start"), S("billygoat_start"), S("lifter_start")]; _stop = [S("sparrow_stop"), S("billygoat_stop"), S("lifter_stop")];
        _lowPass = [S("sparrow_pass_low"), S("billygoat_pass"), S("lifter_pass")]; _highPass = [S("sparrow_pass_high"), S("billygoat_pass"), S("lifter_pass")]; _fall = [S("sparrow_fall"), S("fans_fall"), S("fans_fall")];
        // One that isn't among the nearest: only its far take, whatever the distance. It stays in the far place, where the mixer gives it the far level and doesn't dull it: as a near take it would be dulled twice.
        _afar = [.. _engine.Select(e => e.FarGroup is not null ? e with { Name = e.Name + " afar", NearEnd = 0, FarFull = 0.01f } : null)];
        (_takeoff, _climb, _land, _hurt, _wash, _roll, _gunTurns) = (S("sparrow_takeoff"), S("sparrow_climb"), S("sparrow_land"), S("sparrow_hurt"), S("fan_wash"), S("strip_roll"), S("chin_gun_turn"));
        (_cannon, _chinGun, _release, _whistle, _thud, _clinker, _rain) = (S("cannon_air"), S("chin_gun"), S("bomb_release"), S("bomb_fall"), S("big_bomb_thud"), S("clinker_drop"), S("earth_rain"));
        (_touch, _ramp, _door, _ropeOut, _ropeSlide, _ropeLand, _cargo) = (S("lifter_touch"), S("lifter_ramp"), S("lifter_door"), S("rope_out"), S("rope_slide"), S("rope_land"), S("cargo_set"));
        (_winch, _lays, _hangarWork, _loadBomb, _loadBelt) = (S("hangar_winch"), S("strip_lay"), S("hangar_work"), S("load_bomb"), S("load_belt"));
        (_breath, _dig, _rise, _grow, _dartFly, _dartPass, _dartSpent) = (S("aabug_idle"), S("aabug_dig"), S("aabug_rise"), S("aabug_grow"), S("aamissile_fly"), S("aamissile_pass"), S("aamissile_spent"));
        (_hit, _burn, _crash, _settles) = (S("craft_hit"), S("craft_burn"), S("craft_crash"), S("wreck_settle"));
        (Strikes, Leaves, Flies, Bomb, Bomblets, FireBomb, SmokePop) = (S("cannon_strikes"), S("rocket_leave"), S("rocket_fly"), S("bomb_burst"), S("bomblets"), S("fire_bomb"), S("smoke_load_pop")); // not smoke_pop: that is an older sound of ours
        (RocketBurst, BigBomb, DartLaunch, DartBurst, BugDeath) = (S("rocket_burst"), S("big_bomb"), S("aabug_launch"), S("aa_burst"), S("aabug_death")); (FireStrip, SmokeRun, WreckBurns) = (S("fire_strip"), S("smoke_run"), S("wreck_burn"));
        _near = new int[Math.Max(1, _k.Crafts)]; _nearD = new float[_near.Length]; _loops = new LoopSet(_near.Length * Layers + 6, _engine[0]); _dartLoops = new LoopSet(Math.Max(1, _k.Darts), _dartFly);
        _breathing = new int[Math.Max(1, _k.Breaths)]; _breathAt = new Vector3[_breathing.Length]; _breathD = new float[_breathing.Length]; _breathDb = new float[_breathing.Length]; _breaths = new LoopSet(_breathing.Length, _breath);
        _work = new LoopSet(Math.Max(1, _k.Hangars), _hangarWork); _one[0] = new Cue(_release, 0, Vector3.Zero, 0, "aircraft"); _ride = new Cue(_takeoff, 0, Vector3.Zero, 0, "aircraft"); Forget();
    }

    // ---- Each tick

    /// <summary>Before the tick's happenings: the aircraft, the rounds in the air and the hangars, and what has changed on them. <paramref name="now"/>: when the tick began (battle seconds); <paramref name="ticks"/>:
    /// how many of the rules' ticks it stands for; <paramref name="fresh"/>: an act younger than this began in them; <paramref name="speed"/>: the game's speed; <paramref name="me"/>: the side whose ears these are.</summary>
    public void Begin(ISimView sim, IWar? war, double now, Listener ears, int ticks, float fresh, float speed, Side me)
    {
        _sim = sim; _war = war; _now = now; _ears = ears; _ticks = Math.Clamp(ticks, 1, 64); _fresh = fresh; _rate = MathF.Max(1, speed); _me = me; _tick++; _quick = speed >= _mostRate; _silent = speed >= _k.LoopsBelow;
        _wide = OrbitCamera.MinViewWidth + ears.Zoom * (OrbitCamera.MaxViewWidth - OrbitCamera.MinViewWidth) > _k.WideView; _breathN = 0; for (var i = 0; i < MostBugs; i++) _bugs[i].Here = false; for (var i = 0; i < MostActs; i++) _acts[i].Here = false;
        if (war is null) return; if (_quick) CutAll(guns: false); Looks(); Planes(war); Rounds(sim, war); Launches(war); Along(); if (_tick % 10 == 0) Hangars(war); Settle(); _begun = true;
    }

    /// <summary>After the happenings and the bodies: every loop where it is now.</summary>
    public void End()
    {
        _loops.Begin(); if (_war is not null && !_silent) Engines(); _loops.End(_out);
        _dartLoops.Begin(); if (_war is not null && !_silent && _k.Darts > 0) Missiles(); _dartLoops.End(_out);
        _breaths.Begin(); if (!_silent) for (var i = 0; i < _breathN; i++) _breaths.Want(_out, _breathing[i], _breath, _breathAt[i], _breathDb[i], seed: _breathing[i]); _breaths.End(_out);
        _work.Begin(); if (_war is not null && !_quick && !_wide && _k.Hangars > 0) Sheds(); _work.End(_out);
        for (var i = 0; i < MostBugs; i++) if (!_bugs[i].Here) { if (_bugs[i].Id >= 0) { _lost[_lostNext] = new Spot { X = _bugs[i].X, Z = _bugs[i].Z, Until = _now + Lately }; _lostNext = (_lostNext + 1) % _lost.Length; } _bugs[i] = new Rearing { Id = -1 }; }
        for (var i = 0; i < MostActs; i++) if (!_acts[i].Here) _acts[i] = default;
        _sim = null; _war = null; // no war is held on to once its tick is heard
    }

    /// <summary>Another war, or this one from another moment: everything stops and nothing of the old one is kept.</summary>
    public void StopAll() { CutAll(); _loops.StopAll(_out); _dartLoops.StopAll(_out); _breaths.StopAll(_out); _work.StopAll(_out); Forget(); }

    private void Forget()
    {
        Array.Clear(_p); Array.Clear(_going); Array.Clear(_darts); Array.Fill(_bugs, new Rearing { Id = -1 }); Array.Clear(_sheds); Array.Clear(_cans); Array.Clear(_acts); Array.Clear(_settling); Array.Clear(_down); Array.Clear(_crackles); Array.Clear(_lost); _held = default;
        _canNext = _settleNext = _downNext = _crackleNext = _lostNext = _lastSerial = _nearN = _breathN = 0; _marksSeen = 0; _looked = default; _jumped = _begun = false; _whistleAt = _strikeAt = _layAt = _trolleyAt = Never; _sim = null; _war = null;
    }

    // ---- Sending one

    /// <summary>After a big bomb's thud nothing small is heard near it until it goes off.</summary>
    private bool Held(Vector3 at) { if (_now < _held.At || _now >= _held.Until) return false; var dx = at.X - _held.X; var dz = at.Z - _held.Z; return dx * dx + dz * dz < _k.HeldWithin * _k.HeldWithin; }
    private bool TooFaint(SoundDef def, Vector3 at, float db) => Spatial.Gain(def, db, Vector3.Distance(at, _ears.Position), _ears.Zoom) < Least;

    /// <summary>One sound at a place. Small ones are left out at high speed, from far out and after a big bomb's thud; a burst never is. <paramref name="ducks"/>: the battle may step back for a burst.</summary>
    private void Play(SoundDef def, Vector3 at, double time, float db = 0, bool burst = false, bool ducks = true)
    {
        if (!burst && (_quick || _wide || Held(at)) || TooFaint(def, at, db)) return; var c = _one[0];
        c.Def = def; c.Time = c.At = (float)time; c.Position = at; c.Seed = _seed++ & 0xFFFFFF; c.GainDb = db; c.Ducks = burst && ducks && Vector3.Distance(at, _ears.Position) <= _duckWithin; _out.Add(_one); Sent++;
    }

    /// <summary>One recording that goes along with an aircraft or a missile until it ends, or what it goes along with turns, is hit or is gone. <paramref name="heard"/>: a pass, and when it is heard nearest.</summary>
    private bool Ride(SoundDef def, int of, Vector3 at, Vector3 speed, double time, double heard = 0, bool gun = false)
    {
        if (!gun && (_quick || _wide || Held(at)) || heard == 0 && TooFaint(def, at, 0)) return false; var k = Room(at, gun); if (k < 0) return false; var c = _ride;
        c.Def = def; c.Time = (float)time; c.Position = at; c.Velocity = speed; c.At = (float)_now + Dt; c.Seed = _seed++ & 0xFFFFFF; var h = _out.Ride(c); if (!h.Valid) return false; Sent++; if (_going[k].On) _out.StopLoop(_going[k].H); // the burst that gives way
        var ends = Math.Max(time + Vector3.Distance(at, _ears.Position) / Spatial.SpeedOfSound, heard) + (Long(def) + 0.5) * _rate; _going[k] = new Going { On = true, Pass = heard != 0, Gun = gun, H = h, Of = of, Heard = heard, Ends = ends, Stops = double.PositiveInfinity, At = at }; return true;
    }
    /// <summary>A place for one more. None is free: the furthest burst of a gun gives way, to a nearer one or to anything that is no gun.</summary>
    private int Room(Vector3 at, bool gun)
    {
        var k = -1; var far = gun ? Vector3.Distance(at, _ears.Position) : 0; for (var i = 0; i < MostRides; i++) { ref readonly var g = ref _going[i]; if (!g.On) return i; if (g.Gun && Vector3.Distance(g.At, _ears.Position) is var d && d > far) { far = d; k = i; } } return k;
    }
    private float Long(SoundDef def) { var s = 0f; for (var i = _bank.Variants(def.Group) - 1; i >= 0; i--) s = MathF.Max(s, _bank.Get(def.Group, i).Seconds); return s; }

    /// <summary>Each recording that goes along is told where its aircraft is now. A pass the mixer ended by itself before its moment (it turned, came far too late, or louder ones took its place) is over for its aircraft too: the
    /// steady engine comes up again, and it makes no other for a while. One whose aircraft is gone is cut when the last of it has got here, so that a fall runs into its crash.</summary>
    private void Along()
    {
        for (var i = 0; i < MostRides; i++)
        {
            ref var g = ref _going[i]; if (!g.On) continue; if (_now >= g.Ends) { g = default; continue; } if (_now >= g.Stops) { _out.StopLoop(g.H); g = default; continue; } if (!double.IsPositiveInfinity(g.Stops)) continue;
            if (g.Pass && _now < g.Heard && !_out.Sounding(g.H)) { if (PlaneOf(g.Of) is var ended and >= 0) { _p[ended].PassAt = Never; _p[ended].PassNext = _now + _k.PassAgain * _rate; } g = default; continue; }
            if (g.Of > 0 && PlaneOf(g.Of) is var k and >= 0) { g.At = _p[k].At; _out.MoveLoop(g.H, g.At, 0, 1, _p[k].Speed, (float)_now + Dt); }
            else if (g.Of < 0 && DartOf(-g.Of) is var d and >= 0) { g.At = _darts[d].At; _out.MoveLoop(g.H, g.At, 0, 1, _darts[d].Speed, _darts[d].Left); }
            else g.Stops = _now + Vector3.Distance(g.At, _ears.Position) / Spatial.SpeedOfSound;
        }
    }
    private void Cut(int of, bool passes = false) { for (var i = 0; i < MostRides; i++) if (_going[i].On && _going[i].Of == of && (!passes || _going[i].Pass)) { _out.StopLoop(_going[i].H); _going[i] = default; } }
    private void CutAll(bool guns = true) { for (var i = 0; i < MostRides; i++) if (_going[i].On && (guns || !_going[i].Gun)) { _out.StopLoop(_going[i].H); _going[i] = default; } }

    /// <summary>The view went somewhere else (the small map, Look), faster than it pans: a pass keeps the level it had for the old place, so it ends, and its aircraft may make another here. Where the view was follows
    /// it within half a second, as a jump is eased over some ticks.</summary>
    private void Looks()
    {
        if (!_begun) _looked = _ears.Position; _jumped = Vector3.Distance(_looked, _ears.Position) > _k.PassJump; if (!_jumped) { _looked += (_ears.Position - _looked) * MathF.Min(1, 0.1f * _ticks); return; } _looked = _ears.Position;
        for (var i = 0; i < MostRides; i++) { ref var g = ref _going[i]; if (!g.On || !g.Pass) continue; _out.StopLoop(g.H); if (PlaneOf(g.Of) is var k and >= 0) _p[k].PassAt = _p[k].PassNext = Never; g = default; }
    }

    // ---- Aircraft

    private int PlaneOf(int number) { for (var k = 0; k < Most; k++) if (_p[k].Number == number) return k; return -1; }
    /// <summary>The viewer's side may know what happens there: our own side knows its own aircraft wherever they are, the bugs only what they watch.</summary>
    private bool Knows(float x, float z) => _me != Side.Bugs || _war is null || _war.WatchedAt(x, z);
    private static bool Flying(CraftDoing d) => d is CraftDoing.Climbing or CraftDoing.Flying or CraftDoing.Circling or CraftDoing.Attacking or CraftDoing.Hovering or CraftDoing.Ropes or CraftDoing.Landing;
    private static int Kind(in CraftView v) => Math.Clamp((int)v.Kind, 0, 2);

    private void Planes(IWar war)
    {
        var n = war.CopyCraft(_view); for (var k = 0; k < Most; k++) _p[k].Here = false; var span = _ticks * Dt;
        for (var i = 0; i < n; i++)
        {
            ref readonly var v = ref _view[i]; if (v.Number <= 0) continue; var k = PlaneOf(v.Number); var first = k < 0; if (first)
            {
                k = 0; while (k < Most && _p[k].Number != 0) k++; if (k == Most) continue; // a place that was another's holds nothing of it
                _p[k] = new Plane { Number = v.Number, V = v, Db = float.NaN, RunsAt = _now, LitAt = Never, GunAt = Never, HitAt = Never, ClimbAt = Never, WinchAt = Never, DropAt = Never, PassAt = Never, PassNext = Never };
            }
            ref var p = ref _p[k]; var was = p.V; p.Here = true; p.V = v; p.At = new Vector3(v.ToX, v.ToY, v.ToZ); p.Speed = (p.At - new Vector3(v.X, v.Y, v.Z)) / Dt; if (!(p.Speed.LengthSquared() < 300 * 300)) p.Speed = default; // it was put somewhere else
            p.High = MathF.Max(0, v.ToY - _sim!.Ground(v.ToX, v.ToZ)); p.Far = Vector3.Distance(p.At, _ears.Position); p.Spin = MathF.Abs(MathF.IEEERemainder(v.Yaw - was.Yaw, MathF.Tau)) / span; p.Aims = MathF.Abs(MathF.IEEERemainder(v.GunYaw - was.GunYaw, MathF.Tau)) / span;
            if (first) p.Lit = Runs(p); else { p.Push += ((v.Speed - was.Speed) / span - p.Push) * MathF.Min(1, 0.2f * _ticks); Changed(ref p, was); } Passing(ref p);
        }
        for (var k = 0; k < Most; k++) if (_p[k].Number != 0 && !_p[k].Here) { Gone(_p[k]); _p[k] = default; }
    }

    /// <summary>Its engine runs, as the picture has it (<see cref="AirPart.EngineRuns"/>); one that falls has a sound of its own.</summary>
    private static bool Runs(in Plane p) => p.V.Doing != CraftDoing.Falling && AirPart.EngineRuns(p.V);

    /// <summary>What is heard once because it has just begun, ended or happened.</summary>
    private void Changed(ref Plane p, in CraftView was)
    {
        var v = p.V; var kind = Kind(v); var sparrow = v.Kind == CraftKind.Sparrow;
        if (v.Doing == CraftDoing.Falling) { if (was.Doing == CraftDoing.Falling) return; Cut(p.Number); p.Lit = false; p.PassAt = Never; Goes(p, _fall[kind]); return; }
        var back = AirPart.Backs(v); if (Runs(p)) { p.RunsAt = _now; if (!p.Lit) { p.Lit = true; p.LitAt = _now; p.Db = _k.StartDb; Goes(p, _start[kind]); } }
        else if (p.Lit && (back || v.Doing == CraftDoing.Readying || _now - p.RunsAt >= _k.StandsOff)) { p.Lit = false; Goes(p, _stop[kind]); }
        if (back && _now >= p.WinchAt) { p.WinchAt = _now + _k.WinchEvery * _rate; Play(_winch, p.At, _now); }
        if (sparrow && v.Doing == CraftDoing.Rolling && was.Doing != CraftDoing.Rolling) Goes(p, _takeoff);
        if (sparrow && was.Doing == CraftDoing.Attacking && v.Doing is CraftDoing.Flying or CraftDoing.Climbing && _now >= p.ClimbAt) { p.ClimbAt = _now + _k.ClimbAgain; Goes(p, _climb); } // full power after the drop
        if (v.Doing == CraftDoing.Landed && was.Doing == CraftDoing.Landing) { if (sparrow) Goes(p, _land); else Play(_touch, p.At, _now, v.Kind == CraftKind.Billygoat ? -3 : 0); }
        if (v.Kind == CraftKind.LifterMach1)
        {
            if (v.Doing == CraftDoing.Landed && (was.Doors <= 0 && v.Doors > 0 || was.Doors >= 1 && v.Doors < 1)) Play(_ramp, p.At, _now); // down, and up again
            bool roped = was.Doing == CraftDoing.Ropes, ropes = v.Doing == CraftDoing.Ropes; if (ropes != roped) { Play(_door, p.At, _now); if (ropes) Play(_ropeOut, p.At, _now + _k.RopeAfter); }
            if (v.Doing is CraftDoing.Landed or CraftDoing.Hovering && (v.Crates < was.Crates || v.Wounded < was.Wounded)) Play(_cargo, p.At - Vector3.UnitY * p.High, _now, v.Crates < was.Crates ? 0 : -3); // a crate on the ground, a stretcher brought out
        }
        var lost = was.Health - v.Health; if (lost < _k.HitLeast || _now < p.HitAt) return; p.HitAt = _now + _k.HitAgain * _rate; Play(_hit, p.At, _now, lost > 0.2f ? 0 : -5); if (lost > 0.1f) { Cut(p.Number, passes: true); p.PassAt = Never; }
    }
    private void Goes(in Plane p, SoundDef def) => Ride(def, p.Number, p.At, p.Speed, _now);

    /// <summary>It isn't there any more: it has struck the ground, or was lost where it stood. One that only flew out of the bugs' sight is gone without a sound.</summary>
    private void Gone(in Plane p)
    {
        var next = p.At + p.Speed * Dt; var aloft = Flying(p.V.Doing) || p.V.Doing == CraftDoing.Falling; if (!Knows(p.At.X, p.At.Z) || !Knows(next.X, next.Z) || _me == Side.Bugs && aloft && p.High > 15) { Cut(p.Number); return; }
        var ground = p.At - Vector3.UnitY * MathF.Max(0, p.High - 0.5f); if (aloft) Play(_crash, ground, _now + Dt, burst: true); else Play(_hit, ground, _now);
        _down[_downNext] = new Spot { X = p.At.X, Z = p.At.Z, Until = _now + 1 }; _downNext = (_downNext + 1) % _down.Length;
        _settling[_settleNext] = new Spot { X = p.At.X, Z = p.At.Z, At = _now + _k.SettleMost, Until = _now + _k.SettleFor }; _settleNext = (_settleNext + 1) % _settling.Length;
    }

    /// <summary>A pass made ready while it flies straight at its nearest point to the ears, and taken back when it turns first. One on fans brakes all the way to where it hangs or comes down, so nobody can say when it will be
    /// nearest: none is begun while it does, and one that is on its way is taken back if it will stop before that point.</summary>
    private void Passing(ref Plane p)
    {
        var v = p.V; if (p.Spin > _k.PassTurn * 2 && _now < p.PassAt) { Cut(p.Number, passes: true); p.PassAt = Never; p.PassNext = _now + 1; }
        var slows = v.Kind != CraftKind.Sparrow && (v.Doing == CraftDoing.Landing || p.Push < -0.5f); if (slows && _now < p.PassAt && Stops(p)) { Cut(p.Number, passes: true); p.PassAt = Never; p.PassNext = _now + _k.PassAgain * _rate; }
        if (slows || _quick || _wide || _jumped || !p.Lit || _now < p.PassNext || p.Spin > _k.PassTurn || v.Doing is not (CraftDoing.Flying or CraftDoing.Attacking or CraftDoing.Circling or CraftDoing.Landing)) return; var speed = p.Speed.Length(); if (speed < _k.PassLeast) return;
        var r = p.At - _ears.Position; var after = -Vector3.Dot(r, p.Speed) / (speed * speed); var near = (r + p.Speed * after).Length(); if (after <= 0 || near > (v.Kind == CraftKind.Sparrow ? _k.PassWithin : _k.PassFansWithin)) return;
        var heard = Dt + after + near / Spatial.SpeedOfSound; if (heard > _k.PassLead * _rate || heard < 0.8f) return; // not yet; or too near already to make ready
        var def = (p.High <= _k.PassLow && near <= _k.PassCross ? _lowPass : _highPass)[Kind(v)]; if (Ride(def, p.Number, p.At, p.Speed, _now, heard: _now + heard)) { p.PassAt = _now + heard; p.PassNext = p.PassAt + _k.PassAgain * _rate; } else p.PassNext = _now + 1;
    }

    /// <summary>Braking as it does now it stands still before it is past its nearest point to the ears.</summary>
    private bool Stops(in Plane p) { var speed = p.Speed.Length(); return speed < 1 || speed * speed < -2 * MathF.Min(p.Push, -0.5f) * -Vector3.Dot(p.At - _ears.Position, p.Speed) / speed; }

    // ---- Engines and all that goes on

    private void Engines()
    {
        _nearN = 0; for (var k = 0; k < Most; k++) { ref readonly var p = ref _p[k]; if (p.Number != 0 && (p.Lit || p.V.Doing == CraftDoing.Falling) && p.Far <= _k.Within) Nearest(k, p.Far); }
        for (var n = 0; n < _nearN; n++) Whole(ref _p[_near[n]]);
        for (var kind = 0; kind < _afar.Length; kind++)
        {
            if (_afar[kind] is not { } far) continue; var best = -1; for (var k = 0; k < Most; k++) { ref readonly var p = ref _p[k]; if (p.Number == 0 || !p.Lit || Kind(p.V) != kind || !Flying(p.V.Doing) || p.Far > _k.Within || IsNear(k) || best >= 0 && p.Far >= _p[best].Far) continue; best = k; }
            if (best >= 0) Layer(_p[best], 6, far);
        }
    }
    private bool IsNear(int k) { for (var n = 0; n < _nearN; n++) if (_near[n] == k) return true; return false; }
    private void Nearest(int k, float d)
    {
        var n = _nearN; if (n == _near.Length && d >= _nearD[n - 1]) return; if (n < _near.Length) _nearN++; else n--; while (n > 0 && _nearD[n - 1] > d) { _near[n] = _near[n - 1]; _nearD[n] = _nearD[n - 1]; n--; } _near[n] = k; _nearD[n] = d;
    }
    private void Layer(in Plane p, int layer, SoundDef def, float db = 0, float pitch = 1) => _loops.Want(_out, (long)p.Number * Layers + layer, def, p.At, db, pitch, seed: p.Number * 7 + layer, velocity: p.Speed, when: (float)_now + Dt);

    /// <summary>One of the nearest aircraft, with everything it makes heard.</summary>
    private void Whole(ref Plane p)
    {
        var v = p.V; var kind = Kind(v); var sparrow = v.Kind == CraftKind.Sparrow; var falls = v.Doing == CraftDoing.Falling; var aloft = Flying(v.Doing);
        if (p.Lit)
        {
            var db = _k.StartDb * (1 - (float)Math.Clamp((_now - p.LitAt) / _k.StartRise, 0, 1)); var pitch = 1f; var runs = sparrow && v.Doing == CraftDoing.Rolling; var idles = !aloft && !runs; if (runs) db = _k.RunDb; // its take-off is a recording of its own
            if (idles && v.Kind == CraftKind.LifterMach1) { db += _k.GroundDb; pitch = _k.GroundPitch; } if (Math.Abs(_now - p.PassAt) < 4 * _rate) db += _k.PassLoopDb; // its pass goes over
            p.Db = float.IsNaN(p.Db) ? db : p.Db + Math.Clamp(db - p.Db, -_ticks, _ticks); Layer(p, 0, idles ? _idle[kind] : _engine[kind], p.Db, pitch); // a decibel a tick: never a step
        }
        if (_wide) return; if (sparrow && p.Lit && aloft && (v.Health < _k.HurtBelow || v.EnginesOut != 0)) Layer(p, 1, _hurt); if (falls || aloft && v.Health < _k.BurnsBelow) Layer(p, 2, _burn, falls ? 0 : _k.BurnDb); if (_quick) return;
        if (!sparrow && p.Lit && p.High < _k.WashHigh && p.Far < _k.WashWithin && v.Doing != CraftDoing.Taxiing) Layer(p, 3, _wash, _k.WashDb * p.High / _k.WashHigh + (aloft ? 0 : -6)); // standing, the fans turn slowly
        if (!aloft && !falls && p.Speed.LengthSquared() > 1.5f * 1.5f) Layer(p, 4, _roll, _k.WheelsDb * (1 - Math.Clamp(p.Speed.Length() / _k.WheelsFull, 0, 1)));
        if (v.Kind == CraftKind.Billygoat && aloft && p.Far < _k.TurnWithin && p.Aims > _k.TurnLeast) Layer(p, 5, _gunTurns);
    }

    // ---- What they fire and let go

    /// <summary>A 30 mm round left an aircraft (the Shot's Body is its Number below nought): one recording is a whole burst, so the next begins only when that is over and the gun still fires.</summary>
    public void Round(in Happening h)
    {
        var k = PlaneOf(-h.Body); if (k < 0) return; ref var p = ref _p[k]; if (_now < p.GunAt) return; var sparrow = p.V.Kind == CraftKind.Sparrow;
        if (Ride(sparrow ? _cannon : _chinGun, p.Number, p.At, p.Speed, _now + h.At * Dt, gun: true)) p.GunAt = _now + (sparrow ? _k.CannonEvery : _k.ChinEvery) * _rate;
    }

    /// <summary>One of its shells struck the ground: whether that one is heard.</summary>
    public bool StrikeHeard() { if (_now < _strikeAt) return false; _strikeAt = _now + _k.StrikesEvery * _rate; return true; }

    /// <summary>A small bomb burst: the first of those close together stands for them all (its recording is the whole crackle).</summary>
    public bool CrackleHeard(in Happening h)
    {
        float x = (float)h.X, z = (float)h.Z; foreach (ref readonly var s in _crackles.AsSpan()) if (s.Until > _now && Near(s, x, z, _k.CrackleWithin)) return false;
        _crackles[_crackleNext] = new Spot { X = x, Z = z, Until = _now + _k.CrackleEvery * _rate }; _crackleNext = (_crackleNext + 1) % _crackles.Length; return true;
    }
    private static bool Near(in Spot s, double x, double z, float within) { var dx = s.X - x; var dz = s.Z - z; return dx * dx + dz * dz < within * within; }

    /// <summary>A big burst: its earth comes down a little later. It has gone off, so nothing is held back for it any more.</summary>
    public void Rains(in Happening h, float db) { _held = default; Play(_rain, new Vector3((float)h.X, _sim!.Ground(h.X, h.Z) + 1, (float)h.Z), _now + h.At * Dt + _k.RainAfter, db); }

    /// <summary>A cloud that comes from a can an aircraft dropped, not from a shell.</summary>
    public bool FromCan(in Happening h)
    {
        for (var i = 0; i < MostCans; i++) { ref var c = ref _cans[i]; if (!c.On || Math.Abs(c.X - h.X) + Math.Abs(c.Z - h.Z) > 1 || Math.Abs(c.Lands - _now) > 0.5 + _ticks * Dt) continue; c = default; return true; } return false;
    }

    /// <summary>A fire there is a wreck's, of an aircraft that came down this moment.</summary>
    public bool AtWreck(in Happening h) { foreach (ref readonly var s in _down.AsSpan()) if (s.Until > _now && Near(s, h.X, h.Z, 45)) return true; return false; }

    /// <summary>The rounds in the air: what has just left an aircraft (its hooks, the whistle, its clinker), and the missiles.</summary>
    private void Rounds(ISimView sim, IWar war)
    {
        var n = sim.CopyRounds(_rounds); var last = _lastSerial; for (var k = 0; k < MostDarts; k++) _darts[k].Here = false;
        for (var i = 0; i < n; i++)
        {
            ref readonly var r = ref _rounds[i]; if (r.Kind == RoundKind.Dart) { if (war.WatchedAt((float)r.FromX, (float)r.FromZ)) Leg(r); continue; } // only where somebody of the viewer's watches, as the picture draws it
            if (r.Serial <= last) continue; _lastSerial = Math.Max(_lastSerial, r.Serial); if (_begun) Left(r);
        }
        for (var k = 0; k < MostDarts; k++) if (_darts[k].Serial != 0 && !_darts[k].Here) _darts[k] = default;
    }

    private void Left(in RoundView r)
    {
        if (r.Kind is not (RoundKind.FlightBomb or RoundKind.SmallBomb or RoundKind.FireCan or RoundKind.SmokeCan or RoundKind.BigBomb or RoundKind.Clinker)) return; float x = (float)r.ToX, z = (float)r.ToZ; var to = new Vector3(x, r.ToY + 0.5f, z);
        if (r.Kind == RoundKind.SmokeCan) { _cans[_canNext] = new Can { On = true, X = x, Z = z, Lands = r.Lands }; _canNext = (_canNext + 1) % MostCans; }
        var k = -1; var best = float.MaxValue; var from = new Vector3((float)r.FromX, r.FromY, (float)r.FromZ); for (var j = 0; j < Most; j++)
        {
            ref readonly var o = ref _p[j]; if (o.Number == 0 || o.V.Kind != CraftKind.Sparrow && r.Kind != RoundKind.Clinker) continue; var d = Vector3.Distance(o.At, from); if (d < 14 + o.V.Speed * Dt * (_ticks + 1) && d < best) { best = d; k = j; }
        }
        if (k < 0 && r.Kind is RoundKind.FlightBomb or RoundKind.Clinker) return; // the ship's own bombs sound as they did
        if (k >= 0) { ref var p = ref _p[k]; if (r.Kind == RoundKind.Clinker) Ride(_clinker, p.Number, p.At, p.Speed, r.Left); else if (_now >= p.DropAt) { p.DropAt = _now + _k.DropEvery * _rate; Ride(_release, p.Number, p.At, p.Speed, r.Left); } }
        if (r.Kind is RoundKind.SmallBomb or RoundKind.SmokeCan or RoundKind.Clinker || !Knows(x, z)) return; if (r.Lands - _whistleAt >= _k.FallEvery) { _whistleAt = r.Lands; Play(_whistle, to, r.Lands - _k.FallBefore); }
        if (r.Kind != RoundKind.BigBomb) return; Play(_thud, to, r.Lands); _held = new Spot { X = x, Z = z, At = r.Lands, Until = r.Lands + _k.Held }; // and then nothing new until it goes off
    }

    // ---- The Rocket bug

    private int DartOf(int serial) { for (var k = 0; k < MostDarts; k++) if (_darts[k].Serial == serial) return k; return -1; }

    /// <summary>A missile's newest leg: its whine climbs as it closes on an aircraft. Burnt out it only falls, and is heard no more but for that.</summary>
    private void Leg(in RoundView r)
    {
        var k = DartOf(r.Serial); var first = k < 0; if (first) { k = 0; while (k < MostDarts && _darts[k].Serial != 0) k++; if (k == MostDarts) return; _darts[k] = new Dart { Serial = r.Serial }; } ref var m = ref _darts[k]; m.Here = true;
        var since = r.Left - m.Left; if (!first && since <= 0) return; /* the same leg again (online a frame stands for two ticks): the mixer carries it on */ var speed = new Vector3((float)(r.ToX - r.FromX), r.ToY - r.FromY, (float)(r.ToZ - r.FromZ)) / MathF.Max(1e-3f, r.Lands - r.Left);
        if (!first && !m.Spent)
        {
            var push = (speed - m.Speed) / since; m.Falls = push.Y < -6 && push.X * push.X + push.Z * push.Z < 1 && speed.X * speed.X + speed.Z * speed.Z > 25 ? m.Falls + 1 : 0; // nothing but the planet pulls at it now
            if (m.Falls >= 3) { m.Spent = true; Cut(-m.Serial); Play(_dartSpent, new Vector3((float)r.FromX, r.FromY, (float)r.FromZ), r.Left); }
        }
        m.At = new Vector3((float)r.FromX, r.FromY, (float)r.FromZ); m.Speed = speed; m.Left = r.Left; if (m.Spent) return; var want = 0f;
        for (var j = 0; j < Most; j++) { ref readonly var p = ref _p[j]; if (p.Number == 0 || !Flying(p.V.Doing)) continue; var to = p.At - m.At; if (Vector3.Dot(to, speed) > 0) want = MathF.Max(want, _k.DartClimb * (1 - Math.Clamp(to.Length() / _k.DartClimbFrom, 0, 1))); } m.Climb = first ? want : m.Climb + (want - m.Climb) * 0.3f;
        if (m.Passed || _quick || _wide) return; var v2 = speed.LengthSquared(); var off = m.At - _ears.Position; var after = v2 > 1 ? -Vector3.Dot(off, speed) / v2 : 0; if (after is < 0.2f or > 2) return; var near = (off + speed * after).Length(); if (near > _k.DartPass) return;
        m.Passed = Ride(_dartPass, -m.Serial, m.At, speed, _now, heard: _now + Dt + after + near / Spatial.SpeedOfSound);
    }

    private void Missiles()
    {
        for (var k = 0; k < MostDarts; k++)
        {
            ref readonly var m = ref _darts[k]; if (m.Serial == 0 || !m.Here || m.Spent || Vector3.Distance(m.At, _ears.Position) > _k.DartWithin) continue; _dartLoops.Want(_out, m.Serial, _dartFly, m.At, 0, 1 + m.Climb, seed: m.Serial, velocity: m.Speed, when: m.Left, arrives: true);
        }
    }

    private const float Lately = 2;
    /// <summary>A launch nobody watches, but that our side knows of all the same: the crew it fires at saw it, or a Mast heard it, and the mark on the maps is new (<see cref="IWar.CopyRocketMarks"/>). It is heard where that
    /// mark is, also a rough one, so it tells no more than the map. A launch nobody knows of stays silent. A mark is also new each second our people see the bug: then it is in sight, or was a moment ago.</summary>
    private void Launches(IWar war)
    {
        var n = war.CopyRocketMarks(_marks); var last = _marksSeen; for (var i = 0; i < n; i++)
        {
            ref readonly var m = ref _marks[i]; if (m.Seen <= last) continue; _marksSeen = MathF.Max(_marksSeen, m.Seen); if (!_begun || _now - m.Seen > Lately + _ticks * Dt || war.WatchedAt(m.X, m.Z)) continue; var seen = false;
            for (var k = 0; k < MostBugs; k++) seen |= _bugs[k].Id >= 0 && MathF.Abs(_bugs[k].X - m.X) + MathF.Abs(_bugs[k].Z - m.Z) < 15; foreach (ref readonly var s in _lost.AsSpan()) seen |= s.Until > _now && Near(s, m.X, m.Z, 15);
            if (!seen) Play(DartLaunch, new Vector3(m.X, _sim!.Ground(m.X, m.Z) + 5, m.Z), _now, burst: true, ducks: false);
        }
    }

    /// <summary>A Rocket bug the viewer's side sees (the list holds no other): it breathes, digs in, rears up, begins to grow the next missile. The launch itself is a Shot.</summary>
    public void Rocketeer(in BodyView b)
    {
        var at = new Vector3((float)b.X, _sim!.Ground(b.X, b.Z) + 1, (float)b.Z); var d = Vector3.Distance(at, _ears.Position); if (_k.Breaths > 0 && d <= _k.BreathWithin && !_wide) Breathes(b.Id, at, d, b.Act is Act.Walk or Act.Run ? _k.BreathWalkDb : 0);
        var k = -1; var free = -1; for (var i = 0; i < MostBugs && k < 0; i++) if (_bugs[i].Id == b.Id) k = i; else if (_bugs[i].Id < 0 && free < 0) free = i; var first = k < 0; if (first && (k = free) < 0) return;
        ref var w = ref _bugs[k]; var was = w; w = new Rearing { Id = b.Id, Here = true, Act = b.Act, Grows = b.Rockets >> 3 != 0, X = at.X, Z = at.Z }; if (first) { if (b.Act == Act.Lift && b.ActTime < 0.3f) Play(_rise, at, _now); return; }
        if (b.Act != was.Act) { if (b.Act == Act.Lift) Play(_rise, at, _now); else if (b.Act == Act.Burrow && was.Act is not (Act.Reload or Act.Aim or Act.Fire)) Play(_dig, at, _now); } if (w.Grows && !was.Grows) Play(_grow, at, _now); // not when it is grown as well: the next one begins within a second
    }
    private void Breathes(int id, Vector3 at, float d, float db)
    {
        var n = _breathN; if (n == _breathing.Length && d >= _breathD[n - 1]) return; if (n < _breathing.Length) _breathN++; else n--;
        while (n > 0 && _breathD[n - 1] > d) { (_breathing[n], _breathAt[n], _breathD[n], _breathDb[n]) = (_breathing[n - 1], _breathAt[n - 1], _breathD[n - 1], _breathDb[n - 1]); n--; } (_breathing[n], _breathAt[n], _breathD[n], _breathDb[n]) = (id, at, d, db);
    }

    // ---- Men at the ropes, the strip and the hangars

    /// <summary>One of our men: coming down a rope, letting go of it, pinning a plank down, behind a trolley.</summary>
    public void Man(in BodyView b)
    {
        if (b.Act is not (Act.RopeSlide or Act.RopeLand or Act.PinPlank or Act.PushTrolley) || _quick || _wide) return; var at = new Vector3((float)b.X, _sim!.Ground(b.X, b.Z) + b.Lift + 0.5f, (float)b.Z); if (Vector3.Distance(at, _ears.Position) > _k.WorkWithin) return; var began = Began(b);
        switch (b.Act)
        {
            case Act.RopeSlide: if (began) Play(_ropeSlide, at, _now); break;
            case Act.RopeLand: if (began) Play(_ropeLand, at, _now); break;
            case Act.PushTrolley: if (began && _now >= _trolleyAt) { _trolleyAt = _now + _k.WinchEvery; Play(_winch, at, _now, _k.TrolleyDb); } break;
            case Act.PinPlank: if (_now >= _layAt && (began || MathF.Floor(b.ActTime / _k.LayEvery) != MathF.Floor((b.ActTime - _fresh) / _k.LayEvery))) { _layAt = _now + _k.LayGap; Play(_lays, at, _now); } break;
        }
    }
    /// <summary>He began this now: he did something else the last time he was looked at. One who only came near the ears in the middle of it didn't.</summary>
    private bool Began(in BodyView b)
    {
        var k = -1; var free = -1; for (var i = 0; i < MostActs && k < 0; i++) if (_acts[i].Act == Act.Idle) { if (free < 0) free = i; } else if (_acts[i].Id == b.Id) k = i;
        if (k >= 0) { var same = _acts[k].Act == b.Act; _acts[k].Act = b.Act; _acts[k].Here = true; return !same; } if (free < 0) return false; _acts[free] = new Busy { Id = b.Id, Act = b.Act, Here = true }; return b.ActTime < 0.3f;
    }

    /// <summary>Twice a second: what is done in the hangars' bays (our own eyes only: the bugs are shown none).</summary>
    private void Hangars(IWar war)
    {
        var n = war.CopyHangars(_hangars); for (var i = 0; i < MostHangars; i++) _sheds[i].Here = false;
        for (var i = 0; i < n; i++)
        {
            ref readonly var h = ref _hangars[i]; var k = -1; var free = -1; for (var j = 0; j < MostHangars && k < 0; j++) if (_sheds[j].Number == h.Number) k = j; else if (_sheds[j].Number == 0 && free < 0) free = j;
            if (k < 0) { if (free < 0 || !war.Building(h.Number, out var b)) continue; k = free; _sheds[k] = new Shed { Number = h.Number, Left = h.Left.Job, Right = h.Right.Job, At = new Vector3(b.X, _sim!.Ground(b.X, b.Z) + 1.5f, b.Z) }; }
            ref var s = ref _sheds[k]; s.Here = true; if (h.Left.Job != s.Left) Job(s.At, h.Left.Job); if (h.Right.Job != s.Right) Job(s.At, h.Right.Job); s.Left = h.Left.Job; s.Right = h.Right.Job; s.Works = h.Left.State is BayState.Loading or BayState.Mending || h.Right.State is BayState.Loading or BayState.Mending;
        }
        for (var i = 0; i < MostHangars; i++) if (!_sheds[i].Here) _sheds[i] = default;
    }
    private void Job(Vector3 at, BayJob job) { if (job is BayJob.Hang or BayJob.TakeOff) Play(_loadBomb, at, _now, job == BayJob.Hang ? 0 : -3); else if (job is BayJob.Belts or BayJob.Rounds) Play(_loadBelt, at, _now); }
    private void Sheds() { for (var i = 0; i < MostHangars; i++) { ref readonly var s = ref _sheds[i]; if (s.Number != 0 && s.Works && Vector3.Distance(s.At, _ears.Position) <= _k.WorkWithin) _work.Want(_out, s.Number, _hangarWork, s.At, seed: s.Number); } }

    /// <summary>A wreck's iron ticks and sags now and then while it cools.</summary>
    private void Settle()
    {
        for (var i = 0; i < _settling.Length; i++)
        {
            ref var s = ref _settling[i]; if (s.Until <= 0) continue; if (_now > s.Until) { s = default; continue; } if (_now < s.At) continue; s.At = _now + _k.SettleLeast + _random.NextSingle() * MathF.Max(0, _k.SettleMost - _k.SettleLeast); Play(_settles, new Vector3(s.X, _sim!.Ground(s.X, s.Z) + 1, s.Z), _now);
        }
    }
}
