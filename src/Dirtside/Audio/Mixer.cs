using System.Numerics;

namespace Dirtside.Audio;

/// <summary>Counters of one mixer (reports and tests).</summary>
public sealed class MixStats
{
    public int Started, Dropped, Stolen, PeakVoices, Seeks;
}

/// <summary>
/// The sound engine: plays the scene's <see cref="Cue"/>s against scene time, in blocks of <see cref="Block"/> stereo
/// frames at 48 kHz. Each one-shot starts when its sound reaches the listener (emission time + distance / speed of
/// sound); loops follow their <see cref="Cue.Control"/>. Every voice is placed (falloff, distance low-pass, near/far
/// crossfade, pan), the category and zoom levels come from <see cref="SoundTable"/>, at most <see cref="MaxVoices"/> play
/// (a full group or a full mixer lets the quietest give way), and the sum goes through the volume setting and the
/// master <see cref="Limiter"/>.
/// <para>The same class renders the offline mix for captures and the live window's sound, and it is deterministic:
/// the same cues, listener and calls give the same samples. <see cref="Seek"/> is a cut (loop wrap, replay): every
/// voice stops within one block (persistent ambience excepted) and what is sounding at the new time starts part-way,
/// so nothing is left stuck or doubled. A scene rate of 0 (pause) fades out within one block and freezes.</para>
/// </summary>
public sealed class Mixer
{
    public const int Rate = SoundBank.Rate;
    public const int Block = 256;
    public const int MaxVoices = 48;
    /// <summary>Loops heard at once; beyond this the quietest are muted (kept running) until they are among the loudest.</summary>
    public const int MaxLoops = 24;
    /// <summary>Limiter ceiling (dB, sample and estimated between-sample peaks): keeps the true peak under -6 dBTP.</summary>
    public const float CeilingDb = -7.5f;
    /// <summary>Default volume setting (0..1); 0.5 is the calibrated level, 1 is +6 dB.</summary>
    public const float DefaultVolume = 0.5f;

    private sealed class Voice
    {
        public required Cue Cue;
        public required int CueIndex;
        public required float[] Near;
        public float[]? Far;
        public double Pos;
        public int Wait;
        public float Pitch, JitterDb;
        /// <summary>Seconds since the cue began (part-way starts included): the loops' fade-in.</summary>
        public float Elapsed;
        public OnePole2 Filter;
        public float GainL, GainR;
        public bool Stopping, Primed;
        /// <summary>A loop over <see cref="MaxLoops"/>: it keeps running silently.</summary>
        public bool Virtual;
        public float Loudness;
        public int Length => Math.Max(Near.Length, Far?.Length ?? 0);
    }

    private readonly SoundBank _bank;
    private readonly List<Cue> _cues;
    // A live battle has no script: cues come as things happen (Add), after the scripted ones, and their places are used again.
    private readonly int _scripted;
    private readonly Stack<int> _free = new();
    private bool _begun;
    private readonly List<Voice> _voices = [];
    private readonly List<int> _pending = [];
    private readonly float[] _mix = new float[Block * 2];
    private Limiter _limiter = new(CeilingDb);
    private int _next;
    private float _outGain;

    public float SceneTime { get; private set; }
    public float Volume { get; set; } = DefaultVolume;
    public bool Muted { get; set; }
    public MixStats Stats { get; } = new();
    public int ActiveVoices => _voices.Count(v => !v.Stopping);
    public IReadOnlyList<Cue> Cues => _cues;
    /// <summary>Labels of the voices playing now (tests: nothing doubled).</summary>
    public IEnumerable<(int Cue, string Label)> Playing => _voices.Where(v => !v.Stopping).Select(v => (v.CueIndex, v.Cue.Label));
    public float LimiterMinGain => _limiter.MinGain;

    public Mixer(SoundBank bank, IEnumerable<Cue> cues)
    {
        _bank = bank;
        _cues = cues.OrderBy(c => c.Time).ToList();
        _scripted = _cues.Count;
    }

    /// <summary>True: sounds come as they happen (<see cref="Add"/>), and a jump of the clock moves the clock without cutting what plays.</summary>
    public bool Live { get; init; }

    /// <summary>A one-shot that has just happened: it plays when its sound arrives. False when too many are on their way.</summary>
    public bool Add(Cue c)
    {
        if (c.Def.Loop || _pending.Count >= 400)
            return false;
        if (!_free.TryPop(out var i))
        {
            i = _cues.Count;
            _cues.Add(c);
        }
        _cues[i] = c;
        _pending.Add(i);
        return true;
    }

    private void Release(int index)
    {
        if (index >= _scripted)
            _free.Push(index);
    }

    /// <summary>The bank variant a cue plays (from its seed) and its seeded pitch and level.</summary>
    public (int Variant, float Pitch, float JitterDb) VariationOf(Cue c)
    {
        var r = new SeededRandom(SeededRandom.Hash(c.Seed, c.Def.Near.Length, c.Def.Near[0]));
        var variant = r.Below(Math.Max(1, _bank.Variants(c.Def.Near)));
        return (variant, c.Pitch * (1f + c.Def.PitchJitter * r.Signed()), c.Def.GainJitterDb * r.Signed());
    }

    /// <summary>Seconds a one-shot cue sounds (its longest version).</summary>
    public float LengthOf(Cue c)
    {
        var (v, pitch, _) = VariationOf(c);
        var n = Math.Max(_bank.Get(c.Def.Near, v).Length, c.Def.Far is { } f ? _bank.Get(f, v).Length : 0);
        return n / (float)Rate / pitch;
    }

    private Vector3 PositionOf(Cue c, float t) => c.Control is { } ctl ? ctl(t).Position : c.Position;

    /// <summary>Scene time at which the listener hears the start of a one-shot cue.</summary>
    public static float Arrival(Cue c, Vector3 source, Listener l) =>
        c.Time + (c.Positional ? Spatial.Delay(Vector3.Distance(source, l.Position)) : 0f);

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
            SceneTime = t;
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
                if (c.Persistent && _voices.Any(v => v.CueIndex == i && !v.Stopping))
                    continue;
                Start(i, t - c.Time, 0, l, t);
            }
            else
            {
                var arrival = Arrival(c, PositionOf(c, c.Time), l);
                if (arrival > t)
                    _pending.Add(i);
                else if (t - arrival < LengthOf(c))
                    Start(i, t - arrival, 0, l, t);
            }
        }
        SceneTime = t;
    }

    /// <summary>Renders <see cref="Block"/> stereo frames into <paramref name="stereo"/> and moves scene time on by
    /// <paramref name="sceneRate"/> scene seconds per real second (1 = normal, 0 = paused).</summary>
    public void Render(Span<float> stereo, float sceneRate, Listener l)
    {
        if (stereo.Length < Block * 2)
            throw new ArgumentException($"a block is {Block} stereo frames", nameof(stereo));
        var t0 = SceneTime;
        var rate = MathF.Max(sceneRate, 0f);
        var t1 = t0 + Block / (float)Rate * rate;
        Array.Clear(_mix);
        var target = Muted || rate <= 0f ? 0f : Db.ToGain(SoundTable.MasterDb) * Math.Clamp(Volume, 0f, 1f) / DefaultVolume;
        var frozen = rate <= 0f && _outGain <= 0f;
        if (!frozen)
        {
            if (rate > 0f)
                Trigger(t0, t1, rate, l);
            var loops = _voices.Where(v => v.Cue.Def.Loop && !v.Stopping).ToList();
            foreach (var v in loops)
                v.Virtual = false;
            if (loops.Count > MaxLoops)
                foreach (var v in loops.OrderByDescending(v => v.Loudness).ThenBy(v => v.CueIndex).Skip(MaxLoops))
                    v.Virtual = true;
            for (var i = 0; i < _voices.Count; i++)
                if (!RenderVoice(_voices[i], t0, l))
                {
                    Release(_voices[i].CueIndex);
                    _voices.RemoveAt(i--);
                }
            Stats.PeakVoices = Math.Max(Stats.PeakVoices, _voices.Count);
        }
        // Down (pause, mute) within one block; back up over about 40 ms, so a resume never bursts in.
        if (target > _outGain)
            target = MathF.Min(target, _outGain + MathF.Max(target, 1e-3f) / 8f);
        for (var f = 0; f < Block; f++)
        {
            var g = _outGain + (target - _outGain) * (f + 1) / Block;
            _mix[2 * f] *= g;
            _mix[2 * f + 1] *= g;
        }
        _outGain = target;
        _limiter.Process(_mix);
        _mix.CopyTo(stereo);
        SceneTime = t1;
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
        for (var k = 0; k < _pending.Count; k++)
        {
            var c = _cues[_pending[k]];
            var arrival = Arrival(c, PositionOf(c, c.Time), l);
            if (arrival > t1)
                continue;
            var late = MathF.Max(0f, t0 - arrival);
            if (late < LengthOf(c))
                Start(_pending[k], late, FramesUntil(arrival, t0, rate), l, t0);
            else
                Release(_pending[k]);
            _pending.RemoveAt(k--);
        }
    }

    private static int FramesUntil(float time, float t0, float rate) =>
        time <= t0 ? 0 : Math.Clamp((int)((time - t0) / rate * Rate), 0, Block - 1);

    private void Start(int index, float offsetSeconds, int wait, Listener l, float now)
    {
        var c = _cues[index];
        var (variant, pitch, jitterDb) = VariationOf(c);
        var position = PositionOf(c, MathF.Max(now, c.Time));
        var loudness = Spatial.Gain(c.Def, c.GainDb + jitterDb, Vector3.Distance(position, l.Position), l.Zoom, c.Positional)
            * (c.Control is { } ctl ? ctl(MathF.Max(now, c.Time)).Gain : 1f);
        // Voice limit for one-shots: per sound group, then the whole mixer. The quietest one-shot (by level left to
        // play) gives way, if the newcomer is louder; otherwise the newcomer is dropped. Loops (engines, tracks, fire,
        // wind) are never stolen or dropped: they are limited separately (MaxLoops) by muting the quietest for a while.
        if (!c.Def.Loop && (!MakeRoom(v => !v.Cue.Def.Loop && v.Cue.Def.Near == c.Def.Near, c.Def.MaxVoices, loudness)
            || !MakeRoom(v => !v.Cue.Def.Loop, MaxVoices, loudness)))
        {
            Stats.Dropped++;
            Release(index);
            return;
        }
        var near = _bank.Get(c.Def.Near, variant);
        var v = new Voice
        {
            Cue = c, CueIndex = index, Near = near, Far = c.Def.Far is { } far ? _bank.Get(far, variant) : null,
            Pitch = pitch, JitterDb = jitterDb, Wait = wait, Loudness = loudness,
        };
        v.Pos = offsetSeconds * Rate * pitch;
        v.Elapsed = offsetSeconds;
        if (c.Def.Loop)
            v.Pos %= near.Length;
        _voices.Add(v);
        Stats.Started++;
    }

    private bool MakeRoom(Func<Voice, bool> counts, int max, float loudness)
    {
        var live = _voices.Where(v => !v.Stopping && counts(v)).ToList();
        if (live.Count < max)
            return true;
        Voice? quietest = null;
        var least = float.MaxValue;
        foreach (var v in live)
        {
            var left = v.Cue.Def.Loop ? v.Loudness : v.Loudness * MathF.Max(0f, 1f - (float)(v.Pos / Math.Max(v.Length, 1)));
            if (left < least)
            {
                least = left;
                quietest = v;
            }
        }
        if (quietest is null || least > loudness)
            return false;
        quietest.Stopping = true;
        Stats.Stolen++;
        return true;
    }

    /// <summary>Adds one voice's block to the mix; false when it is finished.</summary>
    private bool RenderVoice(Voice v, float t0, Listener l)
    {
        var c = v.Cue;
        var ctl = c.Control?.Invoke(MathF.Max(t0, c.Time));
        var position = ctl?.Position ?? c.Position;
        var distance = Vector3.Distance(position, l.Position);
        var envelope = 1f;
        if (c.Def.Loop)
        {
            envelope = Math.Clamp(v.Elapsed / MathF.Max(c.FadeIn, 1e-3f), 0f, 1f);
            if (t0 > c.Until)
            {
                envelope *= MathF.Max(0f, 1f - (t0 - c.Until) / 0.5f);
                if (envelope <= 0f)
                    return false;
            }
        }
        var gain = v.Stopping ? 0f : Spatial.Gain(c.Def, c.GainDb + v.JitterDb, distance, l.Zoom, c.Positional) * (ctl?.Gain ?? 1f) * envelope;
        v.Loudness = gain / MathF.Max(envelope, 1e-3f);
        if (v.Virtual)
            gain = 0f;
        var farWeight = v.Far is not null && c.Positional ? Spatial.FarWeight(distance) : 0f;
        v.Filter.SetCutoff(c.Positional ? Spatial.CutoffHz(distance) : 20000f, Rate);
        var (pl, pr) = Spatial.PanGains(c.Positional ? Spatial.Pan(l, position) : c.Pan);
        float targetL = gain * pl, targetR = gain * pr;
        if (!v.Primed)
        {
            // A new voice starts at its level (its own attack is in the sound); after that levels glide per block.
            (v.GainL, v.GainR, v.Primed) = (targetL, targetR, true);
            if (v.Pos > 0)
                (v.GainL, v.GainR) = (0f, 0f); // started part-way (a cut): fade in over the block, no click
        }
        var step = v.Pitch * (ctl?.Pitch ?? 1f);
        var near = v.Near;
        var far = v.Far;
        var loop = c.Def.Loop;
        var length = v.Length;
        for (var f = 0; f < Block; f++)
        {
            if (v.Wait > 0)
            {
                v.Wait--;
                continue;
            }
            if (!loop && v.Pos >= length)
                return false;
            var x = Read(near, v.Pos, loop);
            if (far is not null && farWeight > 0f)
                x = x * (1f - farWeight) + Read(far, v.Pos, loop) * farWeight;
            var y = v.Filter.Process(x);
            var k = (f + 1) / (float)Block;
            _mix[2 * f] += y * (v.GainL + (targetL - v.GainL) * k);
            _mix[2 * f + 1] += y * (v.GainR + (targetR - v.GainR) * k);
            v.Pos += step;
            if (loop && v.Pos >= near.Length)
                v.Pos -= near.Length;
        }
        v.GainL = targetL;
        v.GainR = targetR;
        v.Elapsed += Block / (float)Rate;
        return !v.Stopping;
    }

    private static float Read(float[] s, double pos, bool loop)
    {
        var i = (int)pos;
        if (i >= s.Length)
        {
            if (!loop)
                return 0f;
            i %= s.Length;
        }
        var frac = (float)(pos - Math.Floor(pos));
        var j = i + 1;
        var b = j < s.Length ? s[j] : loop ? s[0] : 0f;
        return s[i] + (b - s[i]) * frac;
    }
}
