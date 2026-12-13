using System.Numerics;
using System.Runtime.InteropServices;

namespace Dirtside.Sim.Battle;

/// <summary>How big a battle, on what ground, with how many threads (0: as many as suit the machine, at most ten).</summary>
public sealed record BattleSetup(ulong Seed, int Bugs, int Men, BattleField Field, int Threads = 0)
{
    public BattleData? Data { get; init; }
    /// <summary>True: the households lie gathered in the nearest dead ground and have scouted on days before, so the first attack comes within half a minute. False: they begin at home and know nothing.</summary>
    public bool Gathered { get; init; }
    /// <summary>Places kept free for people and bugs that come later (<see cref="CheatKind.Put"/>). None: the battle can't grow.</summary>
    public int SpareMen { get; init; }
    public int SpareBugs { get; init; }
    /// <summary>The breaking test only (docs/DEMO.md): the places for soldiers put in later are not held to squads of the usual size, so the PC is the limit and not a number in our code. Never set in a real game.</summary>
    public bool NoCaps { get; init; }
    /// <summary>A war on a large map (the field must come from <see cref="Planet"/>; use <see cref="BattleSim.NewWar"/>). Null: a battle.</summary>
    public WarSetup? War { get; init; }
}

/// <summary>
/// The battle: people in a trench against households of bugs, both played by the computer, each from what it has seen, heard or been told.
/// Each tick: everybody is copied into a table (so all can be read while all move); groups think; bodies think and move, many at once, writing
/// only themselves; then what they did to each other is carried out in a fixed order. So the number of threads changes nothing but the time.
/// </summary>
public sealed partial class BattleSim : ISim, ICommanded, IEarthed, IDisposable
{
    internal const float Dt = 1f / ISimView.TicksPerSecond; internal const int Hurrier = 0, Shoveller = 1, BierKind = 2, Rifleman = 3, GunnerKind = 4, BeadleKind = 5, CenserKind = 6, PorterKind = 7, TaperKind = 10, MasonKind = 14; /* 8 truck, 9 worker, 10 the Flame bug, 11 the Plough, 14 the Builder bug (v0.1.2 bugart: its own body): bodies.json order */ private const int Piece = 64;
    /// <summary>What <see cref="Happening.What"/> of a <see cref="HappeningKind.Blast"/> means.</summary>
    public static readonly string[] Munitions = ["howitzer_155_he", "mortar_81_he", "grenade_m67", "rpg_pg7", "fuel_fire", "resin"];
    private const byte Howitzer = 0, Mortar = 1, Grenade = 2, Rocket = 3, CrudeBurst = 4, Resin = 5, BugSmoke = 7, BugGas = 8; /* 6 is SmokeShell (Fires.cs) */

    private BattleData _d; private readonly Footing _g; private readonly Crew _crew; private readonly BattleField _field;
    private readonly Body[] _b; private readonly Snap[] _s; private readonly Task[] _task; private readonly BodyView[] _out; private int _outN; private readonly PlaceView[] _places; private readonly List<Happening> _h = new(8192);
    private readonly Squad[] _squads; private readonly Household[] _houses; private readonly Tube[] _tubes; private readonly FxList[] _bodyFx, _groupFx; private readonly Finder[] _finders; private readonly Action<int, int> _snap, _prepare, _groups, _bodies, _look;
    private readonly Flying[] _fly = new Flying[2048]; private int _flyN; private readonly int[] _fired = new int[MostEyes]; private UInt128 _firedNow, _firedLast;
    /// <summary>The most squads that can look about at once: one bit for each, in what every 4 m square says of who sees it.</summary>
    internal const int MostEyes = 128; private static int First(UInt128 eyes) => (int)UInt128.TrailingZeroCount(eyes); private static int Many(UInt128 eyes) => (int)UInt128.PopCount(eyes);
    private int _tick; private readonly float _dumpX, _dumpZ; private int _dump; private readonly int _dumpNode;
    private readonly Decision[] _log = new Decision[1 << 16]; private long _logN; private long _logTick; private Dice _dice; private bool _first = true; private readonly KindInfo[] _kinds;

    /// <summary>Counts of what happened so far, for curves and checks.</summary>
    public readonly BattleTally Tally = new();

    /// <summary>v0.1.5: the most threads one war takes. The game never lowers it; the sim tests run many small wars side by side and keep each to a couple (a war's threads
    /// spin while they wait, so a dozen wars of ten threads each took turns for minutes).</summary>
    [Save.Made("the test runner's limit, never the war's")] internal static int MostThreads = int.MaxValue;

    public BattleSim(BattleSetup setup)
    {
        Seed = setup.Seed; _d = setup.Data ?? BattleData.Load(); _field = setup.Field; Deepen(setup.Field, _d); _dice = new Dice(setup.Seed ^ 0x5EED); _g = new Footing(setup.Field); HashSide = setup.War is null ? (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(256, (int)(2 * setup.Field.HalfSize / HashCell) + 2)) : 512; if (setup.War is null) setup.Field.Land?.Reserve(setup.Field.HalfSize); else BeginWar(setup);
        _crew = new Crew(Math.Min(setup.Threads > 0 ? setup.Threads : Math.Clamp(Environment.ProcessorCount - 2, 1, 10), MostThreads)); _snap = SnapBodies; _prepare = Prepare; _groups = GroupPiece; _bodies = BodyPiece; _look = LookPiece;
        _kinds = MakeKinds();
        (_squads, _tubes, _houses, _b) = _w is null ? Muster(setup) : MusterWar(setup); var n = _b.Length; _aside = new float[n]; _tends = new int[n]; Array.Fill(_tends, -1); /* v0.3.1 (contract; v031-medbug) */ _aloft = new int[Math.Max(0, _d.Thrown.Aloft)]; _s = new Snap[n]; _task = new Task[n]; _out = new BodyView[n]; for (var i = 0; i < n; i++) { _task[i].Node = -1; _task[i].Other = -1; }
        (_dumpX, _dumpZ) = DumpSpot(); _dumpNode = NodeNear(-1, _dumpX, _dumpZ); _dump = _d.Squads.DumpLoads; _places = []; _batteries = MakeBatteries();
        _hashStart = new int[HashSide * HashRow]; _rowUsed = new bool[HashSide]; _hashAt = new Near[n]; _hashCell = new int[n]; _big = new int[n]; Array.Fill(_hashCell, -1); _box = new Rect[_houses.Length]; _asleep = new bool[_houses.Length];
        _bodyFx = new FxList[(n + Piece - 1) / Piece]; for (var i = 0; i < _bodyFx.Length; i++) _bodyFx[i] = new FxList(); _groupFx = new FxList[_squads.Length + _houses.Length]; for (var i = 0; i < _groupFx.Length; i++) _groupFx[i] = new FxList();
        _finders = new Finder[_crew.Workers]; for (var i = 0; i < _finders.Length; i++) _finders[i] = new Finder(_w is null ? _g.C * _g.C : 0);
        foreach (var h in _houses) { h.Heat = _w is null ? new float[HeatSide * HeatSide] : []; h.Field = _w is null ? new int[_g.C * _g.C] : []; }
        foreach (var c in setup.Field.OldCraters) _g.Crater(c.X, c.Y, c.Z, 0.5f + 0.5f * _dice.Unit());
        if (_w is null && _field.Land is { } land) foreach (var t in _tubes) // gun pits: trodden earth behind a low bank
        {
            land.Wear(t.X + 1, t.Z, t.Mortar ? 3.5f : 6.5f, 0.85f); var out_ = t.Mortar ? 1.9f : 3.4f; for (var i = -2; i <= 2; i++) { var a = i * 0.42f; _g.Mound(t.X - MathF.Cos(a) * out_, t.Z + MathF.Sin(a) * out_ * 1.15f, t.Mortar ? 0.8f : 1.35f, t.Mortar ? 0.5f : 0.85f); }
        }
        _g.Lookout = _w is null ? MakeLookouts() : WarLookouts(); Array.Fill(_fired, -100000); if (_w is null) _crew.Run(_look, _g.Lookout.Length); _dead = _w is null ? DeadGround() : new float[MostEyes]; if (_w is null) Settle(setup.Gathered); else SettleWar(); _places = _w is null ? MakePlaces() : WarPlaces(); for (var i = 0; i < n; i++) if (_b[i].Side == Side.Humans) SetPost(i); for (var i = 0; i < _squads.Length; i++) Count(_squads[i], _groupFx[i]);
        Show();
    }

    /// <summary>The shared ground (only on a field that has one).</summary>
    public Earth Earth => _field.Land ?? throw new InvalidOperationException("This battle's field has no Earth.");
    public long Tick => _tick; public ulong Seed { get; } public double HalfSize => _field.HalfSize; public IReadOnlyList<string> Items => _field.Items;
    public IReadOnlyList<KindInfo> Kinds => _kinds; public ReadOnlySpan<BodyView> Bodies => _out.AsSpan(0, _outN); public ReadOnlySpan<PlaceView> Places => _w is null ? _places : _w.Shown.AsSpan(0, _w.ShownN); public ReadOnlySpan<Happening> Happenings => CollectionsMarshal.AsSpan(_h);
    public float Ground(double x, double z) => _g.Drawn((float)x, (float)z);
    public int Threads => _crew.Workers;

    /// <summary>The choices made during the last tick, oldest first.</summary>
    public int CopyDecisions(Span<Decision> into) { var n = (int)Math.Min(Math.Min(_logN - _logTick, _log.Length), into.Length); for (var i = 0; i < n; i++) into[i] = _log[(_logTick + i) & (_log.Length - 1)]; return n; }

    public void Step()
    {
        _tick++; if (!_keep) _h.Clear(); _logTick = _logN; if (_stage is not null) Staged(); /* v0.1.5 (spectate): the script first */ if (_first) { _first = false; foreach (var c in _field.OldCraters) _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, c.X, c.Y, 0, default, c.Z)); }
        if (_todo.Count > 0) Obey(); if (_on != 0) Grant();
        var t = System.Diagnostics.Stopwatch.GetTimestamp(); _firedLast = _firedNow; _firedNow = 0; _crew.Run(_snap, (_b.Length + SnapPiece - 1) / SnapPiece); Meter(MSnap, t); var tp = System.Diagnostics.Stopwatch.GetTimestamp(); if (_w is not null) BeginLooks(); _crew.Run(_prepare, _w is null ? 2 : 2 + WarEyes + _w.Ways.Pieces); Meter(MPrepare, tp); Clock(0, ref t);
        _crew.Run(_groups, _groupFx.Length); foreach (var h in _houses) Publish(h); foreach (var f in _groupFx) Carry(f); if (!Frozen(Side.Humans)) { Queues(); if (_tick % 20 == 0 && _w is null) Command(); Guns(); Batteries(); } if (_w is not null) StepWar(); Clock(1, ref t);
        _crew.Run(_bodies, _bodyFx.Length); Clock(2, ref t); foreach (var f in _bodyFx) Carry(f); Kills(); /* v0.1.2 (kills W3): the kill moves' beats, the knocked (BattleSim.Kills.cs) */ _w?.Ways.Gather(); Land(); Rockets(); Aloft(); if (_field.Land is { } e) Tread(e); Clock(3, ref t); if (!_hush) { Show(); if (_farShown is not null) ShowFor(_online!.Far, _farShown); } /* v0.3: the far side's own view, online only (War/BattleSim.War.Online.cs) */ Clock(4, ref t); Recorded(); // v0.1.2 (app): the war's records (BattleSim.War.Records.cs)
        if (_tick % MinuteTicks == 0) Minute(); // v0.3.7 (pace, F19): the last whole minute's clocks
    }

    /// <summary>Feet press the grass down, a few bodies each tick.</summary>
    private void Tread(Earth e)
    {
        e.Now = _tick; var r = _tick % 32; if (_w is null) { for (var i = r; i < _b.Length; i += 32) Treads(e, i); return; }
        // In a war thousands may walk at once: at most so many feet a tick, beginning each time somewhere else, so a march costs the same as a patrol.
        var n = (_b.Length - r + 31) / 32; var start = (int)((uint)(_tick / 32) * 2654435761u % (uint)Math.Max(1, n)); var left = MostTread; for (var j = 0; j < n && left > 0; j++) if (Treads(e, r + (start + j) % n * 32)) left--;
    }
    /// <summary>Feet a tick in a war, at most. One costs some microseconds on the one thread; 5,000 bugs on the march made 155 a tick.</summary>
    private const int MostTread = 24;
    private bool Treads(Earth e, int i)
    {
        ref var b = ref _b[i]; if (b.Gone || b.Riding || b.InTrench || b.VX * b.VX + b.VZ * b.VZ <= 0.1f) return false; var r = Math.Clamp(_d.Kinds[b.Kind].Radius, 0.35f, 1.6f);
        NoteTrample(b.X, b.Z, r, 0.4f, b.Side); // v0.3: the far player's ground gets the feet too (BattleSim.Ground.cs)
        if (_w is not null && b.Side == Side.Bugs && !_w.Sight.Watched(b.X, b.Z)) { Pend(b.X, b.Z, r); return true; } // Build 5 (item 14): their paths show only once we look there
        e.Trample(b.X, b.Z, r, 0.4f); return true;
    }

    // Measuring only: nothing in the battle reads these.
    private readonly long[] _clock = new long[5]; private void Clock(int k, ref long t) { var now = System.Diagnostics.Stopwatch.GetTimestamp(); _clock[k] += now - t; t = now; }
    /// <summary>Where the time went, in milliseconds a tick since the start.</summary>
    public string Timings() { var f = 1000.0 / System.Diagnostics.Stopwatch.Frequency / Math.Max(1, _tick); return FormattableString.Invariant($"table {_clock[0] * f:F2}, groups {_clock[1] * f:F2}, bodies {_clock[2] * f:F2}, results {_clock[3] * f:F2}, view {_clock[4] * f:F2}"); }

    /// <summary>v0.3.7 (pace, F19): measuring only, nothing in the battle reads these. Stopwatch ticks since the start: the snapshot's and the preparing's crew runs (wall time),
    /// then each prepared piece (the table, the way maps' slice, the six eyes, the way pieces summed over threads), Show wherever it runs, and the time the rules' thread waited
    /// at the end of a crew run for the others (its join). War: each part of StepWar (<see cref="WarParts"/>). Plain numbers, nothing made each tick.</summary>
    private const int MSnap = 0, MPrepare = 1, MTable = 2, MSlice = 3, MEyes = 4, MWays = 10, MShow = 11, MJoin = 12, Meters = 13, MinuteTicks = 1200;
    private static readonly string[] MeterNames = ["snapshot", "preparing", "table", "way-map slice", "eye 1", "eye 2", "ground 1", "ground 2", "ground 3", "ground 4", "way pieces", "Show", "crew join"];
    [Save.Made("measuring only")] private readonly long[] _meter = new long[Meters], _meterMark = new long[Meters], _meterMinute = new long[Meters], _clockMark = new long[5], _clockMinute = new long[5];
    [Save.Made("measuring only")] private long _crewMark, _crewWakeMark, _crewMinuteRuns, _crewMinuteWakes, _showN; [Save.Made("measuring only")] private int _minuteAt, _minuteTicks;
    private void Meter(int k, long from) => _meter[k] += System.Diagnostics.Stopwatch.GetTimestamp() - from;
    /// <summary>The last whole minute (MinuteTicks ticks): what each clock gained in it.</summary>
    private void Minute()
    {
        _meter[MJoin] = _crew.JoinTicks; for (var k = 0; k < Meters; k++) { _meterMinute[k] = _meter[k] - _meterMark[k]; _meterMark[k] = _meter[k]; } for (var k = 0; k < _clock.Length; k++) { _clockMinute[k] = _clock[k] - _clockMark[k]; _clockMark[k] = _clock[k]; }
        for (var k = 0; k < WarParts.Length; k++) { _warMinute[k] = _warClock[k] - _warMark[k]; _warMark[k] = _warClock[k]; }
        _crewMinuteRuns = _crew.Runs - _crewMark; _crewMark = _crew.Runs; _crewMinuteWakes = _crew.Wakes - _crewWakeMark; _crewWakeMark = _crew.Wakes; _minuteTicks = _tick - _minuteAt; _minuteAt = _tick;
    }
    /// <summary>v0.3.7 (pace, F19): the parts of StepWar, in its order, for its clocks.</summary>
    private static readonly string[] WarParts = ["defences", "survey", "ways asked", "rides", "supply", "building", "making", "calls", "kit crates", "posts", "aide", "human mind", "dig-in, depots", "ages", "Hive", "Vergers", "flights", "ore", "sight", "rot", "marks, way turn", "footing tidy", "eyes chosen", "land tidy", "medics", "danger", "v0.3.5 steps"];
    [Save.Made("measuring only")] private readonly long[] _warClock = new long[WarParts.Length], _warMark = new long[WarParts.Length], _warMinute = new long[WarParts.Length];
    private void W(int k, ref long t) { var now = System.Diagnostics.Stopwatch.GetTimestamp(); _warClock[k] += now - t; t = now; }
    /// <summary>v0.3.7 (pace, F03): fast-time batches the clock ended (the picture waited and its time was up); measuring only.</summary>
    [Save.Made("measuring only")] public long ClockStops { get; private set; }
    /// <summary>v0.3.7 (pace, S1): bug slots left out this tick as whole sleeping nests; measuring only.</summary>
    [Save.Made("measuring only")] public int SkippedSlots { get; private set; }
    /// <summary>v0.3.7 (pace): the last Show's milliseconds (fast time takes it apart from the ticks), and Show's count.</summary>
    [Save.Made("measuring only")] public double ShowMs { get; private set; }
    /// <summary>v0.3.7 (pace, F19): every clock in words, since the start and over the last whole minute; for the smoke script's state line and the log. Made only when asked.</summary>
    public string Measures()
    {
        _meter[MJoin] = _crew.JoinTicks; var f = 1000.0 / System.Diagnostics.Stopwatch.Frequency; var all = Math.Max(1, _tick); var min = Math.Max(1, _minuteTicks); var sb = new System.Text.StringBuilder(2048);
        sb.Append(FormattableString.Invariant($"rules ms a tick since the start ({_tick} ticks): {Timings()}; the last minute ({_minuteTicks} ticks): table {_clockMinute[0] * f / min:F2}, groups {_clockMinute[1] * f / min:F2}, bodies {_clockMinute[2] * f / min:F2}, results {_clockMinute[3] * f / min:F2}, view {_clockMinute[4] * f / min:F2}"));
        sb.Append('\n').Append("  inside table, ms a tick (start / last minute):"); for (var k = 0; k < Meters; k++) if (k != MShow && k != MJoin) sb.Append(FormattableString.Invariant($" {MeterNames[k]} {_meter[k] * f / all:F3}/{_meterMinute[k] * f / min:F3};"));
        sb.Append('\n').Append(FormattableString.Invariant($"  Show:{_showN} times, {_meter[MShow] * f / Math.Max(1, _showN):F3} ms each, last {ShowMs:F3} ms; crew: {_crew.Workers} threads, {_crew.Runs} runs ({_crewMinuteRuns} last minute), {_crew.Wakes} had to wake sleepers ({_crewMinuteWakes} last minute), {_crew.Woken} woken, join wait {_meter[MJoin] * f / all:F3}/{_meterMinute[MJoin] * f / min:F3} ms a tick, all crew runs {_crew.RunTicks * f / all:F3} ms a tick; fast time stopped by the clock {ClockStops} times; sleeping nests skipped {SkippedSlots} slots this tick"));
        if (_w is not null) { sb.Append('\n').Append("  war step, ms a tick (start / last minute):"); for (var k = 0; k < WarParts.Length; k++) sb.Append(FormattableString.Invariant($" {WarParts[k]} {_warClock[k] * f / all:F3}/{_warMinute[k] * f / min:F3};")); }
        return sb.ToString();
    }

    private void Prepare(int piece, int worker)
    {
        var t = System.Diagnostics.Stopwatch.GetTimestamp(); // v0.3.7 (pace, F19): each piece its own clock (one thread each; the way pieces add up together)
        if (piece == 0) BuildTable(); else if (_w is not null) { if (piece == 1) _w.Ways.Slice(); else if (piece < 2 + WarEyes) LookWar(piece - 2); else _w.Ways.Piece(piece - 2 - WarEyes); } else { if (_tick % 12 == 0 && _g.NextLook() is >= 0 and var k) _g.Look(k); if (_tick % 3 == 0) LookAbout(); }
        var d = System.Diagnostics.Stopwatch.GetTimestamp() - t; if (piece < 2) _meter[piece + MTable] += d; else if (_w is null || piece >= 2 + WarEyes) Interlocked.Add(ref _meter[MWays], d); else { var eye = piece - 2; if (eye < LookPieces) Interlocked.Add(ref _meter[MEyes + eye / Footing.LookParts], d); else _meter[MEyes + 2 + eye - LookPieces] += d; } // v0.3.11 (frame): an eye's clock adds up its pieces
    }
    private void LookPiece(int k, int worker) => _g.Look(k);
    private void GroupPiece(int i, int worker) { var f = _groupFx[i]; f.N = 0; if (Frozen(i < _squads.Length ? Side.Humans : Side.Bugs)) return; if (i < _squads.Length) ThinkSquad(_squads[i], f); else ThinkHouse(_houses[i - _squads.Length], f, worker); }
    private void BodyPiece(int piece, int worker)
    {
        var f = _bodyFx[piece]; f.N = 0; var end = Math.Min(_b.Length, (piece + 1) * Piece);
        for (var i = piece * Piece; i < end; i++) { if (_w is not null && Skipped(ref i, end)) continue; /* v0.3.7 (pace, S1) */ ref var b = ref _b[i]; if (b.Gone) { if (b.Under > 0 && !Frozen(b.Side) && --b.Under == 0) ComesOut(ref b); continue; } if (b.Act != Act.Dead && Frozen(b.Side)) { b.VX = b.VZ = 0; continue; } if (Rises(b)) { Rising(i, ref b); continue; } /* Build 5: up out of a hole */ if (_w is not null && DeepAsleep(i, b)) continue; /* hive */ b.ActTime += Dt; if (b.Act == Act.Dead) { Dead(ref b); continue; } if (_w is not null && Coasts(i, ref b)) continue; if (b.Side == Side.Humans) { if (!HeldOrKnocked(b)) Man(i, ref b, f); /* v0.1.2 (kills W3): held by a bug, or knocked flying or lying: he does nothing */ } else Bug(i, ref b, f); }
    }

    /// <summary>The dead lie still, unless somebody carries them.</summary>
    private void Dead(ref Body b)
    {
        if (b.Carrier < 0) return; ref var c = ref _s[b.Carrier]; if (!c.Alive || c.Down) { b.Carrier = -1; return; }
        b.X = c.X - MathF.Sin(c.Yaw) * 0.3f; b.Z = c.Z - MathF.Cos(c.Yaw) * 0.3f; b.Yaw = c.Yaw; b.InTrench = false;
    }

    private void Publish(Household h) => h.Say = new Say { Plan = h.Plan, Target = h.Target, Goal = h.Goal, Able = h.Able, Beadles = h.Beadles, Breach = h.Breach, Accord = h.Accord, X = h.X, Z = h.Z, Ready = h.Ready, Signal = h.Signal, MassX = h.MassX, MassZ = h.MassZ, GoX = h.GoX, GoZ = h.GoZ, Since = h.Since };

    private void Show()
    {
        _headsAt = 0; /* v0.3.11 (frame): a commander may have asked in the middle of the tick (IWar.War): the picture counts anew */ var shown = System.Diagnostics.Stopwatch.GetTimestamp(); // v0.3.7 (pace, F19; F03): Show's own clock, apart from the ticks
        var n = ShowBodies(_out, ref _deadX, ref _deadZ, ref _deadSeen, true, out var bugs, out var men, out var down, out var inside); /* v0.3: the far side's own view (ShowFor) makes the same list into its own buffers */
        if (_w is not null) _w.ShownN = ShowWar(_w.Shown, true); _outN = n; Tally.Bugs = bugs; Tally.Men = men; Tally.Down = down; Tally.Inside = inside;
        var took = System.Diagnostics.Stopwatch.GetTimestamp() - shown; _meter[MShow] += took; _showN++; ShowMs = took * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    /// <summary>The bodies as the viewer's side sees them (<see cref="Viewer"/>), into outs; the dead as that side last saw them in deadX, deadZ, deadSeen (made on first use).
    /// here: this PC's own view (the developer's "only known" applies); false: the far side's (v0.3, ShowFor). Returns how many. Nothing is made but those arrays, once.</summary>
    private int ShowBodies(BodyView[] outs, ref float[] deadX, ref float[] deadZ, ref bool[] deadSeen, bool here, out int bugs, out int men, out int down, out int inside)
    {
        var n = 0; bugs = 0; men = 0; down = 0; inside = 0;
        for (var i = 0; i < _b.Length; i++)
        {
            if (_w is not null && NobodyYet(ref i, _b.Length)) continue; ref var b = ref _b[i]; var dead = 1;
            if (_w is not null && b.Act == Act.Dead) { dead = DeadView(i, b, ref deadX, ref deadZ, ref deadSeen); if (dead == 0) continue; } else if (b.Gone) { if (b.Act != Act.Dead) inside++; continue; } else if (i < deadSeen.Length) deadSeen[i] = false; // Build 5 (item 14): the dead as last seen
            // v0.3.7 (pace, S3): the living are counted, and those the viewer can't see left out, before anything is filled in (the same tests as before, both sides)
            if (b.Act != Act.Dead)
            {
                if (b.Side == Side.Bugs) { bugs++; if (here && OnlyKnown && !Known(b) || _w is not null && !BugEyes && (Hidden(b) || b.Where == WhereIs.Room && !ShowAllNow && !RoomSeen(i))) continue; /* v0.1.2 (rooms W4): nobody sees through walls */ }
                else { if (b.Down) down++; else men++; if (BugEyes && (b.Where == WhereIs.Aircraft /* v0.3.10 (issue 102): nor anybody aboard an aircraft */ || Hidden(b))) continue; /* v0.2.1: seen by the bugs, men where no bug watches are hidden */ }
            }
            if (n == outs.Length) break; ref var v = ref outs[n++]; v.Id = b.Id; v.Kind = b.Kind; v.Side = b.Side; v.Act = b.Act; v.X = b.X; v.Z = b.Z; v.Yaw = b.Yaw; v.AimYaw = b.AimYaw; v.AimPitch = b.AimPitch; v.Velocity = new Vector2(b.VX, b.VZ);
            v.ActTime = b.ActTime; v.Health = Math.Clamp(b.Hp / b.Full, 0, 1); v.PartsLost = b.PartsLost; v.Look = b.Shell; v.Carrier = b.Carrier >= 0 && (b.Riding && !b.Rushed || b.Act == Act.Dead) ? _b[b.Carrier].Id : b.Role == Role.Chrism && b.Act is Act.Board or Act.Ride or Act.Fire /* v031-medbug: it spits from the back */ && b.Air <= 0 && (uint)i < (uint)_tends.Length && _tends[i] >= 0 ? _b[_tends[i]].Id : -1; /* v0.3.1 (contract): a Medbug climbing on or clinging (v031-medbug) */ v.Load = b.Load != 0 ? new Cargo(b.Load, Math.Max((ushort)1, b.Many)) : _w is not null && b.Job == BodyJob.Crew && b.Act == Act.Carry ? new Cargo((byte)Good.Shells, 1) : default; /* v0.1.6 (crews): a gun's ammo carrier bringing the loader a shell from the stack is drawn with it; the rules give him none to hold (the stack's count is the gun's) */
            v.Within = b.Within < 0 ? -1 : b.Where == 4 ? (uint)b.Within < (uint)_b.Length ? _b[b.Within].Id : -1 : b.Within; v.Where = b.Where; v.By = b.By; v.Level = b.Level; v.Asleep = b.Asleep; v.Slot = (byte)Math.Min(255, b.Slot); v.Role = (byte)b.Role; v.Pose = b.Pose; v.Broken = b.Broken && b.Act != Act.Dead; /* Build 5 (C0) */
            // Lift is above the drawn ground, which has the trench cut in: people in a trench stand on its floor (v0.1.4, note 8: never lifted), big bodies and those who cross stay on top.
            v.Lift = b.Riding && b.Side == Side.Humans ? b.Where == WhereIs.Aircraft ? AboardHigh(i, b) /* v0.3.10 (contract; v0310-lift) */ : 1.1f : b.Riding ? _d.Kinds[BierKind].Height * 0.72f * b.Climb : b.Carrier >= 0 && b.Act == Act.Dead ? (_b[b.Carrier].Role == Role.Mourner ? 0 : 0.9f) /* v0.3.3 (v033-bomber): hung between two Mourners, at its own height (Air) */ : b.InTrench ? 0 /* v0.1.4 (note 8): never lifted off the trench floor; it is shallow enough to fire over standing */ : _g.NodeOn(b.X, b.Z) == Footing.Nowhere ? 0 : _g.Cut(b.X, b.Z) * (b.Act == Act.Dead && _d.Kinds[b.Kind].Radius < 1 ? 0 : 1);
            if (b.Act == Act.OnStretcher && b.Where != WhereIs.Aircraft) v.Lift = BedLift(b); // v0.3.9 (v039-medics): on the bed between his bearers
            if (b.Air > 0) v.Lift += b.Air; // thrown by a blast: its height in the air (BattleSim.Thrown.cs)
            if (_w is not null && (b.Where == WhereIs.Room || b.Act == Act.Climb)) v.Lift = b.Where == WhereIs.Room ? (i < _rmY.Length ? _rmY[i] : 0) : ClimbLift(i); // v0.1.2 (rooms W4): his floor's height above the building's foot (Where 6), or how far up the wall
            if (_w is not null && b.Where == 3) v.Lift += PortLift(i); // v0.3.4 (v034-garrison, B09): inside a bunker at his place's floor (a gun tower's platform)
            v.Job = (byte)b.Job; v.JobOf = b.JobOf; v.Move = b.Move; v.Killer = b.Killer > 0 && b.Killer <= _b.Length ? _b[b.Killer - 1].Id : -1; v.Steer = v.Slip = 0; /* v0.1.2 (C0): the job label, the kill move; Steer and Slip are drive W3's */
            if (b.Side == Side.Humans) { v.Officer = b.Group >= 0 && b.Group < _squads.Length && _squads[b.Group].Officer == i && _squads[b.Group].OfficerId == b.Id; var mag = WeaponFor(b.Role).Magazine; v.Charge = (byte)(mag > 0 ? Math.Clamp(b.Rounds * 255 / mag, 0, 255) : 255); } else { v.Officer = false; v.Charge = b.Role == Role.Chrism ? (byte)Math.Clamp(b.Sac * 255 / MathF.Max(1, _d.Chrism.Sac), 0, 255) : (byte)0; } /* v0.1.2 (humans W5): the officer's own body; the cartridge window. v0.3.1: a Medbug's sac */
            v.Born = b.Born != 0 ? b.Born : b.Id; v.Tip = 0; v.GrowPart = b.GrowPart; v.Grow = (byte)Math.Clamp(b.Grow * 255, 0, 255); /* v0.3.1 (contract): the first Id (v031-regroup); a vehicle's roll is set in DriveView (v031-melee); a part growing back (v031-medbug) */
            v.Marks = b.Marks; v.Helper = HelperId(b.Helper); v.Helper2 = HelperId(b.Helper2); v.Rank = b.Rank; // v0.3.9 (contract two): v039-medics' marks and bearers; v039-temper's rank
            if (b.Role == Role.Driver && _w is not null) DriveView(i, ref v); // v0.1.2 (drive W3): the front wheels' angle or the tracks' difference, and wheel spin (War/BattleSim.War.Drive.cs)
            v.Rockets = v.Legs = 0; if (b.Shell == SowerShell && b.Role == Role.Driver && _w is not null) SowerView(i, ref v); else if (b.Role == Role.Snuffer && _w is not null) SnufferView(i, ref v); /* v0.3.10 (v0310-rocket-bug) */ // Build 5: the Sower's rack and legs (BattleSim.War.Armed.cs)
            if (dead == 2) { v.X = deadX[i]; v.Z = deadZ[i]; v.Carrier = -1; v.Velocity = default; v.Lift = 0; } else if (Rises(b)) v.Lift -= Below(b); // Build 5: where it was last seen; coming up out of a hole
            /* v0.1.2 (squads W4): stalls are counted where they happen, on every tick, fast time too (BattleSim.Move.cs Count) */
        }
        return n;
    }

    /// <summary>Build 5 (item 14, fog W2): where each dead body was when our side last saw it, and whether it has been seen dead there. Saved: it is what our side remembers.</summary>
    private float[] _deadX = [], _deadZ = []; private bool[] _deadSeen = [];
    /// <summary>A dead body in a war: 1 shown where it is (somebody watches it), 2 shown where it was last seen (nobody watches it now; it may have been carried off or eaten), 0 not shown
    /// (never seen dead, or we looked where it lay and it was gone). The window's "show all" shows every one where it is.</summary>
    private int DeadView(int i, in Body b, ref float[] deadX, ref float[] deadZ, ref bool[] deadSeen)
    {
        if (deadSeen.Length != _b.Length) { deadX = new float[_b.Length]; deadZ = new float[_b.Length]; deadSeen = new bool[_b.Length]; }
        if (BugEyes && b.Side == Side.Bugs) return b.Gone ? 0 : 1; // v0.2.1: seen by the bugs, their own dead are where they lie
        var s = ViewSight; int view; if (!b.Gone && s.Watched(b.X, b.Z)) { deadSeen[i] = true; deadX[i] = b.X; deadZ[i] = b.Z; view = 1; }
        else if (!deadSeen[i]) view = 0; else if (s.Watched(deadX[i], deadZ[i])) { deadSeen[i] = false; view = 0; } else view = 2;
        return ShowAllNow ? b.Gone ? 0 : 1 : view;
    }

    private void Log(int who, bool group, Side side, Choice what, Why why, float x, float z, int other)
    {
        _log[_logN++ & (_log.Length - 1)] = new Decision(_tick, who, group, side, what, why, x, z, other); Tally.Choices[(int)what]++; Chose(who, group, side, what, why); /* v0.3.9 (v039-think) */
    }

    /// <summary>What each group is about, for maps and checks.</summary>
    public int CopyGroups(Span<GroupView> into)
    {
        var n = 0; foreach (var q in _squads) if (n < into.Length && !(q.Spare && q.Used == 0)) into[n++] = new GroupView(Side.Humans, q.I, q.Order.ToString(), q.X, q.Z, q.Anchor >= 0 ? _g.Node[q.Anchor].X : q.X, q.Anchor >= 0 ? _g.Node[q.Anchor].Y : q.Z, q.Able, q.Ammo, q.Nerve);
        foreach (var h in _houses) if (n < into.Length && !(h.Spare && h.Used == 0)) { var l = h.Target >= 0 ? _g.Lookout[h.Target] : new Vector3(h.X, 0, h.Z); into[n++] = new GroupView(Side.Bugs, h.I, h.Plan.ToString(), h.X, h.Z, l.X, l.Z, h.Able, h.Accord, h.Front); } return n;
    }

    /// <summary>How many lookouts of the line see a place (0: dead ground).</summary>
    public int SeenFrom(float x, float z) => Many(_g.Seen(x, z));

    /// <summary>Everything about one body in words, for finding out why it does what it does.</summary>
    public string Describe(int id) { for (var i = 0; i < _b.Length; i++) if (_b[i].Id == id) { ref var b = ref _b[i]; ref var t = ref _task[i]; return FormattableString.Invariant($"{id} {b.Role} {b.Act} ({b.X:F1},{b.Z:F1}) v({b.VX:F2},{b.VZ:F2}) trench {b.InTrench} node {b.Node} climb {b.Climb:F2} press {b.Press:F2} nerve {b.Nerve:F0} target {b.Target} shots {b.Rounds}+{b.Mags} reload {b.Reload:F1} stuck {b.SinceMoved:F1}; wants {t.Duty} ({t.X:F1},{t.Z:F1}) node {t.Node} other {t.Other}, way {(b.Node >= 0 && t.Node >= 0 ? _g.PathLength(b.Node, t.Node) : -1):F0}"); } return "nobody"; }

    /// <summary>One number for everything that matters (bodies, plans, ground), to compare two runs.</summary>
    public ulong Hash()
    {
        ulong h = (ulong)_tick; foreach (ref var b in _b.AsSpan())
        {
            h = Dice.Mix(h ^ BitConverter.SingleToUInt32Bits(b.X)); h = Dice.Mix(h ^ BitConverter.SingleToUInt32Bits(b.Z) ^ (ulong)BitConverter.SingleToUInt32Bits(b.Hp) << 32); h = Dice.Mix(h ^ (ulong)b.Act ^ (ulong)b.PartsLost << 8 ^ (ulong)(uint)b.Rounds << 32);
        }
        foreach (var o in _houses) { h = Dice.Mix(h ^ (ulong)o.Plan ^ (ulong)(uint)o.Target << 8 ^ (ulong)(uint)o.Goal << 32); h = Dice.Mix(h ^ BitConverter.SingleToUInt32Bits(o.Accord) ^ (ulong)BitConverter.SingleToUInt32Bits(o.MassX) << 32); }
        foreach (var q in _squads) h = Dice.Mix(h ^ (ulong)q.Order ^ (ulong)(uint)q.Anchor << 8 ^ (ulong)(uint)q.Leader << 32); foreach (var t in _tubes) h = Dice.Mix(h ^ (ulong)(uint)t.Rounds ^ (ulong)BitConverter.SingleToUInt32Bits(t.AimX) << 32);
        h ^= _g.Hash(); if (_w is not null) h = HashWar(h); return _told == 0 ? h : Dice.Mix(h ^ _told);
    }

    public void Dispose() => _crew.Dispose();

    /// <summary>v0.1.4 (note 8): the one trench depth (war.json digIn.depth) handed to the field and its ground before the footing reads them, so cover, shots, feet and the drawn cut agree.</summary>
    private static void Deepen(BattleField f, BattleData d) { f.TrenchDepth = d.DigIn.Depth; if (f.Land is { } e) { e.TrenchDepth = d.DigIn.Depth; e.TrenchHeap = d.DigIn.Heap; } }
    private static float Angle(float from, float to) => MathF.IEEERemainder(to - from, MathF.Tau);
    private static float Turn(float a, float b, float most) => a + Math.Clamp(Angle(a, b) * 0.35f, -most, most);
    private static void Do(ref Body b, Act a) { if (a == Act.Run && b.HopFor > 0) a = b.Hop; /* v0.3.9 (v039-motions): over a bank, down into a trench */ if (b.Act == a) return; b.Act = a; b.ActTime = 0; }
}

/// <summary>Running totals of a battle.</summary>
public sealed class BattleTally
{
    /// <summary>Bugs that are in their burrows just now.</summary>
    public int Inside; public int Men, Bugs, Down, MenLost, BugsLost, Shots, RoundsHit, Bounced, PartsOff, Blasts, Rescued, WentDown, DownKilled, Bled, Bandaged, CarriedHome, PeopleCarried, ByRounds, ByBlast, ByBlade, FriendlyHits, StuckMen, StuckBugs, ShellsLeft; public int LastStuck; public readonly int[] StuckBy = new int[16]; public readonly long[] Choices = new long[128];
}

/// <summary>A squad or household at a glance. A and B: ammunition and nerve for people, accord and distance to its aim for bugs.</summary>
public readonly record struct GroupView(Side Side, int Number, string Doing, float X, float Z, float ToX, float ToZ, int Able, float A, float B);
