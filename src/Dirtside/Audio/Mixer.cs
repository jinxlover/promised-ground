using System.Numerics;

namespace Dirtside.Audio;

/// <summary>Counters of one mixer (reports and tests).</summary>
public sealed class MixStats
{
    public int Started, Dropped, Stolen, PeakVoices, Seeks, Ducks;
    /// <summary>v0.1.3 (perf, playtests 36, 46): sounds that joined the same sound playing in the same spot (louder) instead of taking a voice.</summary>
    public int Merged;
    /// <summary>v0.3.1 (plan 04): sounds not played because they rest: the same sound too soon near the same place, or every take of a group still resting.</summary>
    public int Rested;
}

/// <summary>A live loop (an engine, a fire, a swarm) the game started, moves and stops (<see cref="Mixer.StartLoop"/>).
/// A handle whose loop has ended is simply ignored.</summary>
public readonly record struct LoopHandle(int Slot, int Generation)
{
    public static readonly LoopHandle None = new(-1, 0);
    public bool Valid => Slot >= 0;
}

/// <summary>
/// The sound engine: plays the scene's <see cref="Cue"/>s against scene time, in blocks of <see cref="Block"/> stereo
/// frames at 48 kHz. Each one-shot starts when its sound reaches the listener (emission time + distance / speed of
/// sound); loops follow their <see cref="Cue.Control"/> or, live, their handle (<see cref="StartLoop"/>). Every voice is
/// placed (falloff, distance low-pass, near/far crossfade, pan), the category and zoom levels come from data/audio.json,
/// each group's take comes from a shuffle bag (never one of the last few), at most <see cref="MaxVoices"/> one-shots play
/// (a full group or mixer lets the quietest of the same priority class, then of a less important class, give way), big
/// blasts duck the small sounds and the music. The bursts, the guns and all the rest each go through a gentle limiter of their own, then the volume
/// setting and, summed, the last <see cref="Limiter"/> (v0.3.10: a big burst no longer pulls the whole battle down with it).
/// <para>The same class renders the offline mix for captures and the live window's sound; with the same seed, cues,
/// listener and calls it gives the same samples. <see cref="Seek"/> is a cut (loop wrap, replay): every voice stops within
/// one block (persistent ambience excepted) and what is sounding at the new time starts part-way, so nothing is left stuck
/// or doubled. A scene rate of 0 (pause) fades the effects out within one block and freezes; the music goes on.</para>
/// <para>Live cues and voices are pooled: after warm-up, sending sounds and rendering allocates nothing.</para>
/// </summary>
public sealed class Mixer
{
    public const int Rate = SoundBank.Rate;
    public const int Block = 256;
    /// <summary>One-shots heard at once (data/audio.json voices.oneShots).</summary>
    public static int MaxVoices => AudioData.Current.OneShots;
    /// <summary>Loops heard at once; beyond this the quietest are muted (kept running) until they are among the loudest.</summary>
    public static int MaxLoops => AudioData.Current.Loops;
    /// <summary>How late the mix comes out (samples): the look-ahead of a group's limiter and of the last one.</summary>
    public const int Late = Limiter.Lookahead * 2;
    private const int Groups = 3; // LimitGroup
    /// <summary>Default volume setting (0..1); 0.5 is the calibrated level, 1 is +6 dB.</summary>
    public const float DefaultVolume = 0.5f;

    private sealed class Voice
    {
        public Cue Cue = null!;
        public int CueIndex;
        public SoundTake Near = null!;
        public SoundTake? Far;
        /// <summary>Where it is in its near and its far take (each take's own samples: they differ in length and may differ in rate).</summary>
        public double Pos, FarPos;
        public int Wait;
        /// <summary>Pitch as started, and the part of it that is the take's own random spread (a live loop's pitch is that times its cue's).</summary>
        public float Pitch, Spread, JitterDb;
        /// <summary>Seconds since the cue began (part-way starts included): the loops' fade-in.</summary>
        public float Elapsed;
        public OnePole2 Filter;
        public float GainL, GainR;
        /// <summary>How much of it is its far take now (0..1).</summary>
        public float FarW;
        public bool Stopping, Primed;
        /// <summary>v0.3.10: its own fade (0..1) and where that is going: a pass that joins late comes up, one whose craft turned away or was hit goes down.</summary>
        public float Fade, FadeTo;
        /// <summary>How fast it was read in the last block (the pitch glides from there).</summary>
        public float Step;
        /// <summary>A loop over <see cref="MaxLoops"/>: it keeps running silently.</summary>
        public bool Virtual;
        public float Loudness;
        /// <summary>0: the sound itself; 1..: its layers, which end with it.</summary>
        public int Layer;
        public Voice? Lead;
        public long LeadId, Id;
        /// <summary>Its ducking slot (index in data's duck targets), or -1.</summary>
        public int Duck;
        /// <summary>Layers fade out with distance where the lead crossfades to its far version.</summary>
        public bool FadeFar;
        /// <summary>v0.1.3: its group's number (Mixer's own), and how many more of the same sound joined it (<see cref="Mixer.Merge"/>).</summary>
        public int GroupId, Merged;
        /// <summary>v0.1.3: how much louder (dB) the copies that joined it make it.</summary>
        public float MergeDb;
        /// <summary>The share of it still to come (0..1).</summary>
        public float Left => MathF.Max(0f, 1f - (float)Math.Min(Pos / Math.Max(1, Near.Length), Far is { } f ? FarPos / Math.Max(1, f.Length) : 1));
    }

    private readonly SoundBank _bank;
    private readonly AudioData _data;
    private readonly List<Cue> _cues;
    // A live battle has no script: cues come as things happen (Add), after the scripted ones, and their places are used again.
    private readonly int _scripted;
    private readonly Stack<int> _free = new();
    private readonly List<int> _refs = [], _gen = [], _variant = [];
    private readonly List<float> _pitchOf = [], _jitterOf = [];
    // v0.3.10: where in its take a live loop begins (0..1); where a live one-shot was made; and a pass's nearest moment as heard (scene time), its metres then and the ears it was worked out for.
    private readonly List<float> _beginOf = [], _heardOf = [], _nearestOf = [];
    private readonly List<Vector3> _madeAt = [], _earsOf = [], _wayOf = []; // _wayOf: how a pass flew when it began
    private readonly List<int> _loopStarts = [];
    private bool _begun;
    private readonly List<Voice> _voices = [];
    private readonly Stack<Voice> _spare = new();
    private long _ids;
    private readonly List<int> _pending = [];
    private readonly float[] _mix = new float[Block * 2];
    /// <summary>One voice's block, from its near take and from its far one.</summary>
    private readonly float[] _near = new float[Block], _far = new float[Block];
    private float[] _loud = new float[64];
    // v0.3.10: each limiter group's own sum and limiter, then the last over them all.
    private readonly float[][] _groups = [new float[Block * 2], new float[Block * 2], new float[Block * 2]];
    private readonly Limiter[] _limiters;
    private readonly float _farGain;
    private readonly Limiter _limiter;
    private int _next;
    private float _outGain;
    private readonly Random _random;
    private readonly Dictionary<string, ShuffleBag> _bags = [];
    // v0.3.1 (plan 04): each sound's cooldown near the same place, and where the ears were at the last block (the merge reach grows with distance).
    private readonly Rests _rests = new();
    // v0.3.10: the same for interface sounds, by the mixer's own clock (they play through a pause) and wherever they are.
    private readonly Rests _uiRests = new(16);
    private Vector3 _ears;
    // v0.1.3 (perf, playtests 36, 46): each group's number, and how many of each play now (counted afresh at each choice; nothing allocated).
    private readonly Dictionary<string, int> _groupIds = []; private int[] _copies = new int[64];
    // Ducking: one envelope (dB) per target, and one for the music.
    private readonly float[] _duckDb, _duckHeld;
    private float _musicDuckDb, _musicDuckHeld;
    // v0.3.10: the radio's step back (dB): the guns' and the rest's sums and the music go down under a call, the bursts don't.
    private float _radioDb, _radioHeld = float.NegativeInfinity, _radioWas = 1f;
    private readonly int[] _duckByCategory;
    private readonly int _duckSmall = -1;
    private double _clock;

    /// <summary>Kept in double: after some hours of battle a block is less than a float can add (v0.3.10).</summary>
    private double _scene;
    public float SceneTime => (float)_scene;
    public float Volume { get; set; } = DefaultVolume;
    public bool Muted { get; set; }
    public MixStats Stats { get; } = new();
    /// <summary>The soundtrack, mixed in after the effects' volume (it has its own) and played through pauses.</summary>
    public MusicPlayer? Music { get; set; }
    /// <summary>The interface's clicks and order answers: heard through a pause, at the effects' volume (<see cref="UiVoices"/>).</summary>
    public UiVoices? Interface { get; set; }
    /// <summary>v0.1.2 (app; B13 gap 61): the player's Master (over everything, the music too), Interface (clicks, answers, ui sounds) and Ambience levels, 0..1.</summary>
    public float Master { get; set; } = 1; public float InterfaceLevel { get; set; } = 1; public float AmbienceLevel { get; set; } = 1;
    /// <summary>v0.3.10 (issue 92): the player's Aircraft level, 0..1: engines, passes, starts, landings and falls (category aircraft). Their guns and bombs are Effects.</summary>
    public float AircraftLevel { get; set; } = 1;

    public int ActiveVoices
    {
        get
        {
            var n = 0;
            foreach (var v in _voices)
                if (!v.Stopping && v.Layer == 0)
                    n++;
            return n;
        }
    }

    public IReadOnlyList<Cue> Cues => _cues;
    /// <summary>Labels of the voices playing now (tests: nothing doubled).</summary>
    public IEnumerable<(int Cue, string Label)> Playing => _voices.Where(v => !v.Stopping && v.Layer == 0).Select(v => (v.CueIndex, v.Cue.Label));
    /// <summary>The lowest the last limiter went.</summary>
    public float LimiterMinGain => _limiter.MinGain;
    /// <summary>How hard each limiter worked so far: its deepest cut, and the share of the time it cut more than 3 dB.</summary>
    public string Limits()
    {
        static string One(string n, Limiter l) => FormattableString.Invariant($"{n} {Db.FromGain(l.MinGain):F1} dB ({(l.Samples > 0 ? 100.0 * l.Over3 / l.Samples : 0):F1}% over 3)");
        return string.Join(", ", One("bursts", _limiters[0]), One("guns", _limiters[1]), One("rest", _limiters[2]), One("last", _limiter));
    }
    /// <summary>The radio's step back now (dB, 0 or below).</summary>
    public float RadioDb => _radioDb;
    /// <summary>The music's duck now (dB, 0 or below).</summary>
    public float MusicDuckDb => _musicDuckDb;
    /// <summary>A target category's duck now (dB), by its place in data's duck targets.</summary>
    public float DuckDb(int target) => _duckDb[target];

    public Mixer(SoundBank bank, IEnumerable<Cue> cues, int seed = 1)
    {
        _bank = bank;
        _data = AudioData.Current;
        _limiters = [new Limiter(_data.Limiters.Bursts, between: false), new Limiter(_data.Limiters.Guns, between: false), new Limiter(_data.Limiters.Rest, between: false)];
        _limiter = new Limiter(_data.Limiters.Last, between: true);
        _farGain = Db.ToGain(_data.Ears.FarDb);
        _random = new Random(seed);
        _cues = cues.OrderBy(c => c.Time).ToList();
        _scripted = _cues.Count;
        _duckDb = new float[_data.Duck.Targets.Length];
        _duckHeld = new float[_data.Duck.Targets.Length];
        _duckByCategory = new int[Enum.GetValues<SoundCategory>().Length];
        Array.Fill(_duckByCategory, -1);
        for (var i = 0; i < _data.Duck.Targets.Length; i++)
            if (_data.Duck.Targets[i] == "weapons_small") _duckSmall = i;
            else if (Enum.TryParse<SoundCategory>(_data.Duck.Targets[i], true, out var cat)) _duckByCategory[(int)cat] = i;
        foreach (var g in bank.Groups)
            _bags[g] = new ShuffleBag();
        Grow(_scripted - 1);
        for (var i = 0; i < _scripted; i++)
            Choose(i);
        for (var i = 0; i < 64; i++)
            _spare.Push(new Voice());
    }

    /// <summary>True: sounds come as they happen (<see cref="Add"/>), and a jump of the clock moves the clock without cutting what plays.</summary>
    public bool Live { get; init; }

    private void Grow(int i)
    {
        while (_refs.Count <= i) { _refs.Add(0); _gen.Add(1); _variant.Add(0); _pitchOf.Add(1); _jitterOf.Add(0); _beginOf.Add(0); _heardOf.Add(0); _nearestOf.Add(0); _madeAt.Add(default); _earsOf.Add(default); _wayOf.Add(default); }
    }

    /// <summary>The take, pitch and level of the cue at <paramref name="index"/>: drawn once, when it comes.</summary>
    private void Choose(int index)
    {
        var c = _cues[index];
        if (c.Def.Loop && index >= _scripted)
        {
            // v0.3.10: what a live loop plays comes from its own seed (the craft, the building), not from the order things came: each keeps its take, its place in it
            // and its small change of pitch, however often it goes out of hearing, and four alike never hum as one.
            var own = new SeededRandom((uint)c.Seed * 31UL + (uint)GroupId(c.Def.Group) * 7919UL);
            _variant[index] = own.Below(_bank.Variants(c.Def.Group));
            _pitchOf[index] = Semitones(c.Def.PitchSemis * own.Signed());
            _jitterOf[index] = c.Def.GainJitterDb * own.Signed();
            _beginOf[index] = own.Next();
            return;
        }
        _variant[index] = Pick(c.Def.Group, c.Time, c.Def.TakeCooldown, c.Def.MustPlay || c.Def.Loop || index < _scripted); // v0.3.1 (plan 04): -1 when every take rests
        _pitchOf[index] = Semitones(c.Def.PitchSemis * Signed());
        _jitterOf[index] = c.Def.GainJitterDb * Signed();
    }

    private float Signed() => (float)(_random.NextDouble() * 2 - 1);
    private static float Semitones(float s) => MathF.Pow(2f, s / 12f);

    /// <summary>The next take of a group from its shuffle bag. v0.3.1 (plan 04): a take picked less than <paramref name="rest"/> seconds before
    /// <paramref name="now"/> rests; when all rest, the longest rested (<paramref name="mustPlay"/>) or -1 (the sound is not played).</summary>
    private int Pick(string group, double now = 0, float rest = 0, bool mustPlay = true)
    {
        var n = _bank.Variants(group);
        if (n <= 1 && rest <= 0)
            return 0;
        if (!_bags.TryGetValue(group, out var bag))
            _bags[group] = bag = new ShuffleBag();
        return bag.Next(n, _data.NoRepeat, _random, now, rest, mustPlay);
    }

    /// <summary>A place for a live cue: a copy of <paramref name="c"/> in one of the mixer's own pooled cues.</summary>
    private int Take(Cue c)
    {
        if (_free.TryPop(out var i))
            _cues[i].CopyFrom(c);
        else
        {
            i = _cues.Count;
            _cues.Add(new Cue(c.Def, c.Time, c.Position, c.Seed, c.Label).CopyFrom(c));
            Grow(i);
        }
        _refs[i] = 1;
        _madeAt[i] = c.Position;
        Choose(i);
        return i;
    }

    /// <summary>A one-shot that has just happened: it plays when its sound arrives. False when too many are on their way,
    /// when its group has no sound, or when it is a loop (<see cref="StartLoop"/>). The cue is copied: the caller may reuse it.</summary>
    public bool Add(Cue c) => Send(c, c.Velocity != default) >= 0;

    /// <summary>v0.3.10: a one-shot that goes with something moving (a falling wreck), or a recorded pass (<see cref="SoundDef.Pass"/>). Say where it is and how fast it goes
    /// (<see cref="Cue.Position"/>, <see cref="Cue.Velocity"/>, <see cref="Cue.At"/>), tell it again as it flies (<see cref="MoveLoop"/>), and call <see cref="StopLoop"/> when
    /// the craft turns off or is hit: it fades in passes.fade seconds. Send a pass a good while before the craft is nearest: it waits, then starts early enough for its
    /// loudest moment to meet the moment the nearest point is heard. The handle is dead once the sound has ended. None when it can't play.</summary>
    public LoopHandle Ride(Cue c) => Send(c, true) is var i and >= 0 ? new LoopHandle(i, _gen[i]) : LoopHandle.None;

    private int Send(Cue c, bool rides)
    {
        if (c.Def.Loop || _pending.Count >= 400 || !_bank.Has(c.Def.Group))
            return -1;
        // v0.3.1 (plan 04): the same sound too soon near the same place (its cooldown, within the merge reach) is not played.
        if (c.Def.Cooldown > 0 && _rests.Resting(c.Def, c.Time, c.Position, RestReach(c.Position)))
        {
            Stats.Rested++;
            return -1;
        }
        var i = Take(c);
        if (_variant[i] < 0) // every take of its group still rests, and it need not play
        {
            Release(i);
            Stats.Rested++;
            return -1;
        }
        _cues[i].Rides = rides;
        if (!float.IsFinite(_cues[i].At)) _cues[i].At = c.Time;
        _pending.Add(i);
        _rests.Played(c.Def, c.Time, c.Position);
        return i;
    }

    /// <summary>v0.3.1 (plan 04): how near counts as "the same place" for a cooldown: voices.mergeMetres, or voices.mergeShare of the distance to the ears.</summary>
    private float RestReach(Vector3 at) => MathF.Max(_data.MergeMetres, Vector3.Distance(at, _ears) * _data.MergeShare);

    /// <summary>Starts a live loop (an engine, a fire, a swarm bed) now; move it with <see cref="MoveLoop"/>, end it with
    /// <see cref="StopLoop"/>. <see cref="LoopHandle.None"/> when the cue is not a loop or its group has no sound.</summary>
    public LoopHandle StartLoop(Cue c)
    {
        if (!c.Def.Loop || !_bank.Has(c.Def.Group))
            return LoopHandle.None;
        var i = Take(c);
        var cue = _cues[i];
        if (!float.IsFinite(cue.At)) cue.At = SceneTime;
        cue.Time = cue.Arrives ? cue.At + Spatial.Delay(Vector3.Distance(cue.Position, _ears)) : SceneTime;
        cue.Until = float.PositiveInfinity;
        cue.Control = null;
        _loopStarts.Add(i);
        return new LoopHandle(i, _gen[i]);
    }

    private bool Holds(LoopHandle h) => h.Slot >= _scripted && h.Slot < _cues.Count && _gen[h.Slot] == h.Generation && _refs[h.Slot] > 0;

    /// <summary>A live loop's place, extra level (dB) and pitch (1 = as recorded) from now on. v0.3.10: something that moves also says how fast (m/s) and the scene time it was
    /// there: it glides on between two calls, is heard from where it was when the sound left it, and (a loop only) its pitch rises coming and falls going. Also
    /// moves a one-shot that rides (<see cref="Ride"/>); its pitch stays as it started.</summary>
    public void MoveLoop(LoopHandle h, Vector3 position, float gainDb = 0f, float pitch = 1f, Vector3 velocity = default, float at = float.NaN)
    {
        if (!Holds(h))
            return;
        var c = _cues[h.Slot];
        c.Position = position;
        c.GainDb = gainDb;
        c.Velocity = velocity;
        c.At = float.IsFinite(at) ? at : SceneTime;
        if (c.Def.Loop)
            c.Pitch = pitch;
    }

    /// <summary>Ends a live loop: it fades away over its sound's fadeOut seconds. A one-shot that rides fades in passes.fade seconds, or never starts if it was still to come.</summary>
    public void StopLoop(LoopHandle h)
    {
        if (!Holds(h))
            return;
        var c = _cues[h.Slot];
        if (!c.Def.Loop)
        {
            if (_pending.Remove(h.Slot))
                Release(h.Slot);
            else
                foreach (var v in _voices)
                    if (v.CueIndex == h.Slot)
                        v.FadeTo = 0f;
            return;
        }
        if (!float.IsPositiveInfinity(c.Until))
            return;
        c.Until = c.Arrives ? SceneTime + Spatial.Delay(Vector3.Distance(c.Position + c.Velocity * Math.Clamp(SceneTime - c.At, 0f, Ahead), _ears)) : SceneTime;
    }

    /// <summary>v0.3.10: seconds something moving is carried on past the last word of it.</summary>
    private const float Ahead = 0.25f;

    /// <summary>v0.3.10: where a live sound is heard from at scene time <paramref name="t"/>: where it was when what is heard now left it, carried on from the last word of it.
    /// What stands still is where it is.</summary>
    private static Vector3 PlaceOf(Cue c, float t, Vector3 ears)
    {
        if (c.Velocity == default)
            return c.Position;
        var since = MathF.Max(t - c.At, -10f);
        var from = Spatial.Heard(c.Position + c.Velocity * since, c.Velocity, ears, out var lag);
        var over = since - lag - Ahead;
        return over > 0f ? from - c.Velocity * over : from;
    }

    /// <summary>v0.3.10: the scene time at which a craft flying on as it does now is heard from its nearest point, and how many metres off that is.</summary>
    private static (float Heard, float Metres) Nearest(Cue c, Vector3 ears)
    {
        var r = c.Position - ears;
        var v2 = c.Velocity.LengthSquared();
        var after = v2 > 1f ? -Vector3.Dot(r, c.Velocity) / v2 : 0f;
        var metres = (r + c.Velocity * after).Length();
        return (c.At + after + Spatial.Delay(metres), metres);
    }

    /// <summary>v0.3.10: something that flew one way flies another now, further off it than passes.turned (degrees). One that stands still has turned nowhere.</summary>
    private bool TurnedOff(Vector3 was, Vector3 now) => Vector3.Dot(was, now) < MathF.Cos(Math.Clamp(_data.Passes.Turned, 1f, 180f) * (MathF.PI / 180f)) * was.Length() * now.Length();

    /// <summary>True while the loop is starting or sounding; of a one-shot that rides (<see cref="Ride"/>): while it is still to come or is heard.</summary>
    public bool Sounding(LoopHandle h) => Holds(h);

    private void Release(int index)
    {
        if (index < _scripted || index >= _refs.Count || _refs[index] <= 0)
            return;
        if (--_refs[index] > 0)
            return;
        _gen[index]++;
        _free.Push(index);
    }

    /// <summary>The bank variant a cue plays and its pitch and level, as drawn when it came (scripted cues: when the mixer was made).</summary>
    public (int Variant, float Pitch, float JitterDb) VariationOf(int index) => (_variant[index], _cues[index].Pitch * _pitchOf[index], _jitterOf[index]);

    /// <summary>Seconds the one-shot cue at <paramref name="index"/> sounds (its longest version).</summary>
    public float LengthOf(int index)
    {
        var c = _cues[index];
        if (!_bank.Has(c.Def.Group))
            return 0f;
        var (v, pitch, _) = VariationOf(index);
        return MathF.Max(_bank.Get(c.Def.Group, v).Seconds, c.Def.FarGroup is { } f && _bank.Has(f) ? _bank.Get(f, v).Seconds : 0f) / pitch;
    }

    private static Vector3 PositionOf(Cue c, float t) => c.Control is { } ctl ? ctl(t).Position : c.Position;

    /// <summary>Scene time at which the listener hears the start of a one-shot cue.</summary>
    public static float Arrival(Cue c, Vector3 source, Listener l) =>
        c.Time + (c.Positional && SoundTable.Positional(c.Def.Category) ? Spatial.Delay(Vector3.Distance(source, l.Position)) : 0f);

    /// <summary>A cut to scene time <paramref name="t"/>: stop what plays (except persistent ambience) and start what
    /// is sounding at <paramref name="t"/> part-way through.</summary>
    public void Seek(float t, Listener l)
    {
        Stats.Seeks++;
        if (Live && _begun)
        {
            if (t < SceneTime - 1f || t > SceneTime + 5f) // another battle: what was on its way belongs to the old one
            {
                foreach (var i in _pending)
                    Release(i);
                _pending.Clear();
            }
            // Live loops keep going through a jump of the clock: their times move with it, so none fades out or comes back.
            var shift = t - SceneTime;
            foreach (var v in _voices)
                if (v.CueIndex >= _scripted && v.Layer == 0)
                {
                    v.Cue.At += shift;
                    _heardOf[v.CueIndex] += shift;
                    if (!v.Cue.Def.Loop) continue;
                    v.Cue.Time += shift;
                    v.Cue.Until += shift;
                }
            foreach (var i in _loopStarts)
                (_cues[i].Time, _cues[i].At, _cues[i].Until) = (_cues[i].Arrives ? _cues[i].Time + shift : t, _cues[i].At + shift, _cues[i].Until + shift);
            _scene = t;
            return;
        }
        _begun = true;
        foreach (var v in _voices)
            if (!v.Cue.Persistent)
                v.Stopping = true;
        _pending.Clear();
        _next = 0;
        while (_next < _scripted && _cues[_next].Time <= t)
            _next++;
        for (var i = 0; i < _next; i++)
        {
            var c = _cues[i];
            if (c.Def.Loop)
            {
                if (t >= c.Until)
                    continue;
                if (c.Persistent && Sounds(i))
                    continue;
                Start(i, t - c.Time, 0, l, t);
            }
            else
            {
                var arrival = Arrival(c, PositionOf(c, c.Time), l);
                if (arrival > t)
                    _pending.Add(i);
                else if (t - arrival < LengthOf(i))
                    Start(i, t - arrival, 0, l, t);
            }
        }
        _scene = t;
    }

    private bool Sounds(int index)
    {
        foreach (var v in _voices)
            if (v.CueIndex == index && !v.Stopping)
                return true;
        return false;
    }

    /// <summary>Renders <see cref="Block"/> stereo frames into <paramref name="stereo"/> and moves scene time on by
    /// <paramref name="sceneRate"/> scene seconds per real second (1 = normal, 0 = paused).</summary>
    public void Render(Span<float> stereo, float sceneRate, Listener l)
    {
        if (stereo.Length < Block * 2)
            throw new ArgumentException($"a block is {Block} stereo frames", nameof(stereo));
        var t0 = SceneTime;
        _ears = l.Position;
        var rate = MathF.Max(sceneRate, 0f);
        var next = _scene + Block / (double)Rate * rate;
        var t1 = (float)next;
        Array.Clear(_mix);
        foreach (var g in _groups)
            Array.Clear(g);
        // The player's volume comes after the groups' limiters: turning the sound down or up never changes how they work.
        var target = Muted || rate <= 0f ? 0f : Math.Clamp(Volume, 0f, 1f) / DefaultVolume * Math.Clamp(Master, 0f, 1f);
        var frozen = rate <= 0f && _outGain <= 0f;
        StepDucks();
        if (!frozen)
        {
            if (rate > 0f)
                Trigger(t0, t1, rate, l);
            LimitLoops();
            for (var i = 0; i < _voices.Count; i++)
                if (!RenderVoice(_voices[i], t0, l))
                {
                    var v = _voices[i];
                    Release(v.CueIndex);
                    _voices.RemoveAt(i--);
                    v.Cue = null!; v.Lead = null;
                    _spare.Push(v);
                }
            Stats.PeakVoices = Math.Max(Stats.PeakVoices, ActiveVoices);
        }
        // Down (pause, mute) within one block; back up over about 40 ms, so a resume never bursts in.
        if (target > _outGain)
            target = MathF.Min(target, _outGain + MathF.Max(target, 1e-3f) / 8f);
        var radio = Db.ToGain(_radioDb);
        var level = Db.ToGain(SoundTable.MasterDb);
        for (var b = 0; b < Groups; b++)
        {
            var sum = _groups[b];
            var (was, now) = b == (int)LimitGroup.Bursts ? (level, level) : (level * _radioWas, level * radio);
            for (var f = 0; f < Block; f++)
            {
                var g = was + (now - was) * (f + 1) / Block;
                sum[2 * f] *= g;
                sum[2 * f + 1] *= g;
            }
            _limiters[b].Process(sum);
            for (var f = 0; f < Block; f++)
            {
                var g = _outGain + (target - _outGain) * (f + 1) / Block;
                _mix[2 * f] += sum[2 * f] * g;
                _mix[2 * f + 1] += sum[2 * f + 1] * g;
            }
        }
        _radioWas = radio;
        _outGain = target;
        Interface?.Render(_mix, Muted ? 0f : Db.ToGain(SoundTable.MasterDb) * Math.Clamp(Volume, 0f, 1f) / DefaultVolume * Math.Clamp(Master, 0f, 1f) * Math.Clamp(InterfaceLevel, 0f, 1f));
        Music?.Render(_mix, Muted, _musicDuckDb + _radioDb);
        _limiter.Process(_mix);
        _mix.CopyTo(stereo);
        _scene = next;
        _clock += Block / (double)Rate;
    }

    /// <summary>Loops over the limit are muted (kept running), quietest first; allocates nothing.</summary>
    private void LimitLoops()
    {
        var n = 0;
        foreach (var v in _voices)
            if (v.Cue.Def.Loop && !v.Stopping && v.Layer == 0)
            {
                v.Virtual = false;
                if (n == _loud.Length) Array.Resize(ref _loud, n * 2);
                _loud[n++] = v.Loudness;
            }
        var most = MaxLoops;
        if (n <= most)
            return;
        var span = _loud.AsSpan(0, n);
        span.Sort();
        var threshold = span[n - most]; // the quietest of the loudest 'most'
        var louder = 0;
        foreach (var x in span)
            if (x > threshold) louder++;
        var equalsKept = most - louder;
        foreach (var v in _voices)
            if (v.Cue.Def.Loop && !v.Stopping && v.Layer == 0)
            {
                if (v.Loudness > threshold) continue;
                if (v.Loudness == threshold && equalsKept-- > 0) continue;
                v.Virtual = true;
            }
    }

    private void Trigger(float t0, float t1, float rate, Listener l)
    {
        while (_next < _scripted && _cues[_next].Time <= t1)
        {
            var c = _cues[_next];
            if (c.Def.Loop)
            {
                if (c.Until > c.Time)
                    Start(_next, MathF.Max(0f, t0 - c.Time), FramesUntil(c.Time, t0, rate), l, t0);
            }
            else
                _pending.Add(_next);
            _next++;
        }
        for (var k = 0; k < _loopStarts.Count; k++)
        {
            var c = _cues[_loopStarts[k]];
            if (c.Time > t1) // what begins as it happens is still on its way
                continue;
            if (c.Until <= c.Time)
                Release(_loopStarts[k]);
            else
                Start(_loopStarts[k], 0f, FramesUntil(c.Time, t0, rate), l, t0);
            _loopStarts.RemoveAt(k--);
        }
        for (var k = 0; k < _pending.Count; k++)
        {
            var index = _pending[k];
            var c = _cues[index];
            float arrival;
            if (c.Def.Pass && index >= _scripted)
            {
                // v0.3.10: a recorded pass starts so early that its loudest moment and the craft's nearest point are heard together. The craft may still change
                // its way: that is worked out afresh each block until it starts. The recording runs at its own speed whatever the game's, so it starts later in a faster game.
                (_heardOf[index], _nearestOf[index]) = Nearest(c, l.Position);
                _earsOf[index] = l.Position;
                _wayOf[index] = c.Velocity;
                var (take, pitch, _) = VariationOf(index);
                arrival = _heardOf[index] - _bank.Get(c.Def.Group, take).PeakAt / pitch * rate;
                if (rate >= _data.Passes.MostRate)
                {
                    Release(index);
                    _pending.RemoveAt(k--);
                    continue;
                }
            }
            else
                arrival = Arrival(c, index >= _scripted ? _madeAt[index] : PositionOf(c, c.Time), l);
            if (arrival > t1)
                continue;
            var late = MathF.Max(0f, t0 - arrival) / (c.Def.Pass ? rate : 1f);
            if (late < LengthOf(_pending[k]))
                Start(_pending[k], late, FramesUntil(arrival, t0, rate), l, t0);
            else
                Release(_pending[k]);
            _pending.RemoveAt(k--);
        }
    }

    private static int FramesUntil(float time, float t0, float rate) =>
        time <= t0 ? 0 : Math.Clamp((int)((time - t0) / rate * Rate), 0, Block - 1);

    private int DuckSlot(SoundDef d) => d.Category == SoundCategory.Weapons && d.Class >= 2 && _duckSmall >= 0 ? _duckSmall : _duckByCategory[(int)d.Category];

    private void Start(int index, float offsetSeconds, int wait, Listener l, float now)
    {
        var c = _cues[index];
        if (!_bank.Has(c.Def.Group))
        {
            Release(index);
            return;
        }
        var (variant, pitch, jitterDb) = VariationOf(index);
        if (variant < 0) // v0.3.1: a take that rests (never reached here by Add; a safety for anything else)
        {
            Release(index);
            return;
        }
        var position = index >= _scripted ? PlaceOf(c, now, l.Position) : PositionOf(c, MathF.Max(now, c.Time));
        var loudness = Spatial.Gain(c.Def, c.GainDb + jitterDb, c.Def.Pass && index >= _scripted ? _nearestOf[index] : Vector3.Distance(position, l.Position), l.Zoom, c.Positional)
            * (c.Control is { } ctl ? ctl(MathF.Max(now, c.Time)).Gain : 1f);
        // v0.1.3 (perf, playtests 36, 46): the same sound again, just begun, in the same spot (a squad's volley, a salvo's bursts): it joins the one playing, louder, and
        // takes no voice. So the cap holds and the fight still sounds full.
        if (!c.Def.Loop && Live && !c.Rides && Merge(c, position, l, wait))
        {
            Stats.Merged++;
            if (c.Ducks)
                DuckNow();
            Release(index);
            return;
        }
        // Voice limit for one-shots: per sound group, then the whole mixer by priority class. Loops (engines, tracks, fire,
        // wind) are never stolen or dropped: they are limited separately (MaxLoops) by muting the quietest for a while.
        if (!c.Def.Loop && (!MakeRoom(c.Def, true, c.Def.MaxVoices, loudness) || !MakeRoom(c.Def, false, MaxVoices, loudness)))
        {
            Stats.Dropped++;
            Release(index);
            return;
        }
        var lead = AddVoice(c, index, _bank.Get(c.Def.Group, variant), c.Def.FarGroup is { } far && _bank.Has(far) ? _bank.Get(far, variant) : null,
            pitch, _pitchOf[index], jitterDb, wait, loudness, offsetSeconds, 0, null);
        if (c.Def.Layers is { } layers && !c.Def.Standing)
            for (var k = 0; k < layers.Length; k++)
                if (_bank.Has(layers[k]))
                {
                    if (index >= _scripted) _refs[index]++;
                    var spread = Semitones(c.Def.PitchSemis * Signed());
                    AddVoice(c, index, _bank.Get(layers[k], Pick(layers[k])), null, c.Pitch * spread, spread, c.Def.GainJitterDb * Signed(),
                        wait, loudness, offsetSeconds, k + 1, lead);
                }
        if (c.Ducks)
            DuckNow();
        Stats.Started++;
    }

    private Voice AddVoice(Cue c, int index, SoundTake near, SoundTake? far, float pitch, float spread, float jitterDb, int wait, float loudness, float offsetSeconds, int layer, Voice? lead)
    {
        var v = _spare.TryPop(out var s) ? s : new Voice();
        v.Cue = c; v.CueIndex = index; v.Near = near; v.Far = far; v.Pitch = pitch; v.Spread = spread; v.JitterDb = jitterDb; v.Wait = wait; v.Loudness = loudness;
        v.Pos = offsetSeconds * near.Rate * pitch; v.FarPos = far is null ? 0 : offsetSeconds * far.Rate * pitch; v.Elapsed = offsetSeconds; v.Filter = default; v.GainL = v.GainR = 0; v.Stopping = v.Primed = v.Virtual = false;
        v.Layer = layer; v.Lead = lead; v.LeadId = lead?.Id ?? 0; v.Id = ++_ids; v.Duck = DuckSlot(c.Def); v.FadeFar = layer > 0 && c.Def.FarGroup is not null; v.GroupId = GroupId(c.Def.Group); v.Merged = 0; v.MergeDb = 0;
        v.Fade = c.Def.Pass && offsetSeconds > 0f ? 0f : 1f; v.FadeTo = 1f; v.Step = float.NaN;
        if (c.Def.Loop && index >= _scripted)
        {
            v.Pos += _beginOf[index] * near.Length;
            if (far is not null) v.FarPos += _beginOf[index] * far.Length;
        }
        if (c.Def.Loop)
        {
            v.Pos %= near.Length;
            if (far is not null) v.FarPos %= far.Length;
        }
        _voices.Add(v);
        return v;
    }

    /// <summary>The mixer's own number for a sound group (made once per group).</summary>
    private int GroupId(string group)
    {
        if (_groupIds.TryGetValue(group, out var id)) return id;
        id = _groupIds.Count; _groupIds[group] = id; if (_copies.Length <= id) Array.Resize(ref _copies, _copies.Length * 2); return id;
    }

    /// <summary>v0.1.3 (perf, playtests 36, 46): a one-shot of the same sound as one that began within data's voices.mergeWithin seconds, as near it as voices.mergeMetres
    /// (or voices.mergeShare of the distance to the ears, whichever is more): that one gets louder by the copies' power sum (10 log10 n dB, at most voices.mergeMostDb) and
    /// this one takes no voice. True: joined.</summary>
    private bool Merge(Cue c, Vector3 position, Listener l, int wait)
    {
        var within = _data.MergeWithin; if (within <= 0) return false; var reach = MathF.Max(_data.MergeMetres, Vector3.Distance(position, l.Position) * _data.MergeShare); var reach2 = reach * reach;
        Voice? best = null; var bestD = float.MaxValue;
        foreach (var v in _voices)
        {
            if (v.Stopping || v.Layer != 0 || v.Cue.Def.Loop || v.Cue.Rides || v.Cue.Def.Group != c.Def.Group || v.Elapsed - (v.Wait - wait) / (float)Rate > within) continue;
            var d = Vector3.DistanceSquared(v.Cue.Position, position); if (d <= reach2 && d < bestD) { best = v; bestD = d; }
        }
        if (best is null) return false;
        var was = Boost(best.Merged); best.Merged++; var by = Boost(best.Merged) - was; if (by <= 0) return true; // already as loud as a merge may make it: still one voice
        best.MergeDb += by; best.Loudness *= Db.ToGain(by); return true;
        float Boost(int merged) => MathF.Min(_data.MergeMostDb, 10f * MathF.Log10(1 + merged));
    }

    /// <summary>Room for one more one-shot of <paramref name="def"/>: in its own group (<paramref name="group"/>: the quietest
    /// of the group gives way if quieter than the newcomer) or in the whole mixer (the quietest of the newcomer's priority class
    /// gives way if quieter; otherwise the quietest of the least important class below it does). Class 0 (alarms, the
    /// interface) never gives way to another class.</summary>
    private bool MakeRoom(SoundDef def, bool group, int max, float loudness)
    {
        var live = 0;
        Voice? same = null, lower = null;
        float sameLeast = float.MaxValue, lowerLeast = float.MaxValue;
        var lowerClass = -1;
        // v0.1.3 (perf, playtests 36, 46): nearer, louder and rarer win. Loudness here already holds the distance; a sound with many copies playing claims less
        // (voices.rarity), so ten rifles give way before the one blast or scream among them.
        var rare = Live && !group && _data.Rarity > 0; var mine = rare ? GroupId(def.Group) : 0; // the live game's mixer; the film viewer's scripted mixes stay as they were
        if (rare)
        {
            Array.Clear(_copies);
            foreach (var v in _voices)
                if (!Ending(v) && v.Layer == 0 && !v.Cue.Def.Loop)
                    _copies[v.GroupId]++;
            loudness /= 1f + _data.Rarity * _copies[mine];
        }
        foreach (var v in _voices)
        {
            if (Ending(v) || v.Layer != 0 || v.Cue.Def.Loop)
                continue;
            if (group && v.Cue.Def.Group != def.Group)
                continue;
            live++;
            var left = v.Loudness * v.Left;
            if (rare)
                left /= 1f + _data.Rarity * (_copies[v.GroupId] - 1);
            var cls = v.Cue.Def.Class;
            if (group || cls == def.Class)
            {
                if (left < sameLeast) { sameLeast = left; same = v; }
            }
            else if (cls > def.Class && (cls > lowerClass || (cls == lowerClass && left < lowerLeast)))
            {
                lowerClass = cls; lowerLeast = left; lower = v;
            }
        }
        if (live < max)
            return true;
        var gives = same is not null && sameLeast <= loudness ? same : lower;
        if (gives is null)
            return false;
        // v0.3.10: what goes along with something (a pass, a fall) is long and in the middle of it: it fades, as when its craft turns. Anything else is gone within the block.
        if (gives.Cue.Rides)
        {
            foreach (var v in _voices)
                if (v.CueIndex == gives.CueIndex)
                    v.FadeTo = 0f;
        }
        else
            gives.Stopping = true;
        Stats.Stolen++;
        return true;
    }

    /// <summary>v0.3.10: it is on its way out, and takes nobody's room any more: it stops in this block, or it fades (a ride that was stopped or gave way).</summary>
    private static bool Ending(Voice v) => v.Stopping || v.FadeTo <= 0f;

    // ---- The ducking bus

    /// <summary>A big blast is heard now: the targets and the music go down (attack), stay (hold) and come back (release).</summary>
    public void DuckNow()
    {
        var d = _data.Duck;
        for (var i = 0; i < _duckHeld.Length; i++)
            _duckHeld[i] = (float)_clock + d.Attack + d.Hold;
        _musicDuckHeld = (float)_clock + d.Attack + d.Hold;
        Stats.Ducks++;
    }

    /// <summary>v0.3.10: an interface sound now (<see cref="UiVoices"/>); a call on the radio (<see cref="SoundDef.StepBack"/>) makes the battle step back for its moment.
    /// False, and nothing happens, when the same sound played less than its cooldown ago: several calls at once are one click.</summary>
    public bool PlayInterface(SoundDef def, float extraDb = 0f)
    {
        if (_uiRests.Resting(def, _clock, default, 0f))
        {
            Stats.Rested++;
            return false;
        }
        if (Interface?.Play(def, extraDb) is not true)
            return false;
        _uiRests.Played(def, _clock, default);
        if (def.StepBack)
            _radioHeld = (float)_clock + _data.Radio.Attack + _data.Radio.Hold;
        return true;
    }

    /// <summary>The targets and the music stay down while a pass goes over (asked for each block of it).</summary>
    private void HoldDucks()
    {
        if (_clock >= _musicDuckHeld) { DuckNow(); return; }
        var until = (float)_clock + _data.Duck.Attack + _data.Duck.Hold;
        for (var i = 0; i < _duckHeld.Length; i++)
            _duckHeld[i] = until;
        _musicDuckHeld = until;
    }

    private void StepDucks()
    {
        var d = _data.Duck;
        var dt = Block / (float)Rate;
        for (var i = 0; i < _duckDb.Length; i++)
            _duckDb[i] = Envelope(_duckDb[i], _duckHeld[i], d.Db, d.Attack, d.Release * (1f + 0.25f * i), dt);
        _radioDb = Envelope(_radioDb, _radioHeld, _data.Radio.Db, _data.Radio.Attack, _data.Radio.Release, dt);
        _musicDuckDb = Envelope(_musicDuckDb, _musicDuckHeld, _data.Music.DuckDb, d.Attack, d.Release, dt);
    }

    /// <summary>One block of a duck's envelope (dB): down to <paramref name="depth"/> over the attack while held, then back to 0 over the release.</summary>
    private float Envelope(float now, float heldUntil, float depth, float attack, float release, float dt) =>
        _clock < heldUntil ? MathF.Max(depth, now + depth * dt / attack) : MathF.Min(0f, now - depth * dt / release);

    /// <summary>Adds one voice's block to the mix; false when it is finished.</summary>
    private bool RenderVoice(Voice v, float t0, Listener l)
    {
        var c = v.Cue;
        if (v.Lead is { } lead && (lead.Id != v.LeadId || lead.Stopping))
            v.Stopping = true; // a layer ends with its sound
        var ctl = c.Control?.Invoke(MathF.Max(t0, c.Time));
        var live = v.CueIndex >= _scripted;
        var position = ctl?.Position ?? (live ? PlaceOf(c, t0, l.Position) : c.Position);
        // A recorded pass rises and falls by itself: its level, its dulling and its near and far are those of the nearest point, only left and right follow the craft.
        var pass = live && c.Def.Pass;
        var distance = pass ? _nearestOf[v.CueIndex] : Vector3.Distance(position, l.Position);
        if (pass && v.Layer == 0)
        {
            var heard = _heardOf[v.CueIndex];
            // Turned away before it got here? Asked of the way it flies, not of the clock: one that brakes for its drop is late and still goes by. Only when it is so late that the recording
            // doesn't fit any more does that end it too, asked of the ears as they were when it started, so moving the camera never ends a pass.
            if (t0 < heard && (TurnedOff(_wayOf[v.CueIndex], c.Velocity) || MathF.Abs(Nearest(c, _earsOf[v.CueIndex]).Heard - heard) > _data.Passes.Slips))
                v.FadeTo = 0f;
            if (v.FadeTo > 0f && distance <= _data.Duck.Within && MathF.Abs(t0 - heard) <= _data.Passes.DuckAround && (AircraftLevel > 0f || c.Def.Category != SoundCategory.Aircraft)) // never for a pass the player has turned off
                HoldDucks();
        }
        if (v.Fade != v.FadeTo)
        {
            var by = Block / (float)Rate / _data.Passes.Fade;
            v.Fade = v.FadeTo > v.Fade ? MathF.Min(v.FadeTo, v.Fade + by) : MathF.Max(v.FadeTo, v.Fade - by);
        }
        var positional = c.Positional && SoundTable.Positional(c.Def.Category);
        var envelope = 1f;
        if (c.Def.Loop)
        {
            envelope = Math.Clamp(v.Elapsed / MathF.Max(c.FadeIn, 1e-3f), 0f, 1f);
            if (t0 > c.Until)
            {
                envelope *= MathF.Max(0f, 1f - (t0 - c.Until) / c.Def.FadeOut);
                if (envelope <= 0f)
                    return false;
            }
        }
        envelope *= v.Fade;
        var duck = v.Duck >= 0 ? Db.ToGain(_duckDb[v.Duck]) : 1f;
        var merged = v.Layer == 0 ? v.MergeDb : v.Lead is { } ld && ld.Id == v.LeadId ? ld.MergeDb : 0f; // v0.1.3: the copies that joined it (its layers with it)
        var gain = v.Stopping ? 0f : Spatial.Gain(c.Def, c.GainDb + v.JitterDb + merged, distance, l.Zoom, c.Positional) * (ctl?.Gain ?? 1f) * envelope * duck * (c.Def.Category == SoundCategory.Ambience ? Math.Clamp(AmbienceLevel, 0f, 1f) : c.Def.Category == SoundCategory.Ui ? Math.Clamp(InterfaceLevel, 0f, 1f) : c.Def.Category == SoundCategory.Aircraft ? Math.Clamp(AircraftLevel, 0f, 1f) : 1f);
        v.Loudness = gain / MathF.Max(envelope * duck, 1e-3f);
        if (v.Virtual)
            gain = 0f;
        var farWeight = v.Far is not null && positional ? Spatial.FarWeight(c.Def, distance) : 0f;
        if (v.FadeFar && positional)
            gain *= 1f - Spatial.FarWeight(c.Def, distance);
        v.Filter.SetCutoff(positional ? Spatial.CutoffHz(distance) : 20000f, Rate);
        var (pl, pr) = Spatial.PanGains(positional ? Spatial.Pan(l, position) : c.Pan);
        float targetL = gain * pl, targetR = gain * pr;
        if (!v.Primed)
        {
            // A new voice starts at its level (its own attack is in the sound); after that levels glide per block.
            (v.GainL, v.GainR, v.FarW, v.Primed) = (targetL, targetR, farWeight, true);
            if (v.Pos > 0)
                (v.GainL, v.GainR) = (0f, 0f); // started part-way (a cut): fade in over the block, no click
        }
        // A live loop's pitch follows its cue (MoveLoop) times its own spread; everything else plays as it started.
        // v0.3.10: and as it passes, higher coming and lower going (never a one-shot: a recorded pass has that in it).
        var step = c.Def.Loop && c.Control is null && live ? v.Spread * c.Pitch * (c.Velocity == default || !positional ? 1f : Spatial.PassingPitch(position, c.Velocity, l.Position)) : v.Pitch * (ctl?.Pitch ?? 1f);
        if (float.IsNaN(v.Step))
            v.Step = step;
        // The block is read from each take in one go, then set to its level and added: cheap loops, one after another.
        var from = Math.Min(v.Wait, Block);
        v.Wait -= from;
        var n = Block - from;
        if (n > 0)
        {
            var loop = c.Def.Loop;
            if (!loop && v.Pos >= v.Near.Length && (v.Far is null || v.FarPos >= v.Far.Length))
                return false;
            // The distance filter works on the near take only (v0.3.10): a far take was recorded or made far off, and was dulled a second time here.
            float w0 = v.FarW, w1 = farWeight, dw = (w1 - w0) / Block;
            var near = _near.AsSpan(0, n);
            v.Near.Read(ref v.Pos, v.Step, step, loop, near, w0 < 1f || w1 < 1f);
            if (w0 < 1f || w1 < 1f)
                v.Filter.Process(near);
            if (v.Far is { } far)
            {
                var other = _far.AsSpan(0, n);
                far.Read(ref v.FarPos, v.Step, step, loop, other, w0 > 0f || w1 > 0f);
                if (w0 > 0f || w1 > 0f)
                    for (var f = 0; f < near.Length && f < other.Length; f++)
                    {
                        var w = w0 + dw * (from + f + 1);
                        near[f] = near[f] * (1f - w) + other[f] * w * _farGain;
                    }
            }
            var sum = _groups[(int)c.Def.Limit].AsSpan(2 * from, 2 * n);
            float l0 = v.GainL, r0 = v.GainR, dl = (targetL - l0) / Block, dr = (targetR - r0) / Block;
            for (var f = 0; f < near.Length; f++)
            {
                var k = from + f + 1;
                sum[2 * f] += near[f] * (l0 + dl * k);
                sum[2 * f + 1] += near[f] * (r0 + dr * k);
            }
        }
        v.Step = step;
        v.GainL = targetL;
        v.GainR = targetR;
        v.FarW = farWeight;
        v.Elapsed += Block / (float)Rate;
        return !v.Stopping && (v.Fade > 0f || v.FadeTo > 0f);
    }
}
