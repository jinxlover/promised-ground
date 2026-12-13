namespace Dirtside.Audio;

/// <summary>One limiter's numbers (data/audio.json "limiters"): no peak leaves it over <paramref name="CeilingDb"/>; it starts to lean half of
/// <paramref name="KneeDb"/> below that, a little at first (0: not until the ceiling); it lets go again over about <paramref name="Release"/> seconds.</summary>
public sealed record LimiterData(float CeilingDb, float KneeDb, float Release);

/// <summary>
/// A limiter: stereo-linked, 2 ms look-ahead, so stacked blasts and the cook-off never clip or jump. The last one looks at the peaks between
/// samples too (a windowed-sinc estimate at three points between each pair), so the true peak stays under its ceiling; a group's needn't, for the last one
/// comes after it. The gain drops smoothly over the look-ahead before a peak. v0.3.10: the mixer has four (<see cref="Mixer"/>): one for the bursts, one for the guns and aircraft, one for all the
/// rest, and a last one over their sum. With a single one, every big burst pulled the whole battle down with it.
/// </summary>
public sealed class Limiter
{
    public const int Lookahead = 96; // 2 ms at 48 kHz
    private const int Window = Lookahead + 1;
    private readonly float _ceiling, _start, _knee, _ceilingDb;
    private readonly float _release;
    private readonly float[] _delayL = new float[Window], _delayR = new float[Window], _needOf = new float[Window];
    // The lowest gain needed in the look-ahead window: the candidates still in it, rising (the first is the lowest).
    private readonly float[] _need = new float[Window];
    private readonly long[] _needAt = new long[Window];
    private int _first, _held;
    private long _at;
    private int _head;
    private float _gain = 1f;
    private int _quiet = Taps;
    public float MinGain { get; private set; } = 1f;
    /// <summary>Samples gone through, and how many of them it held down by more than 3 dB (reports).</summary>
    public long Samples { get; private set; }
    public long Over3 { get; private set; }
    private static readonly float Three = Db.ToGain(-3f);

    private readonly bool _between;

    /// <param name="d">Its numbers.</param>
    /// <param name="between">Whether it minds the peaks between samples.</param>
    public Limiter(LimiterData d, bool between)
    {
        _between = between;
        _ceilingDb = d.CeilingDb;
        _knee = d.KneeDb;
        _ceiling = Db.ToGain(d.CeilingDb);
        _start = Db.ToGain(d.CeilingDb - d.KneeDb / 2f);
        Array.Fill(_needOf, 1f);
        _release = 1f - MathF.Exp(-1f / (d.Release * SoundBank.Rate));
    }

    /// <summary>The gain a peak needs: 1 under the knee, then a growing lean (a soft knee), then whatever brings it to the ceiling.</summary>
    private float Need(float peak)
    {
        if (peak <= _start)
            return 1f;
        if (_knee <= 0f)
            return _ceiling / peak;
        var over = Db.FromGain(peak) - _ceilingDb;
        return over >= _knee / 2f ? _ceiling / peak : Db.ToGain(-(over + _knee / 2f) * (over + _knee / 2f) / (2f * _knee));
    }

    /// <summary>Processes interleaved stereo in place (the output is <see cref="Lookahead"/> samples late).</summary>
    public void Process(Span<float> stereo)
    {
        for (var i = 0; i < stereo.Length; i += 2)
        {
            float l = stereo[i], r = stereo[i + 1];
            var need = Need(_between ? TruePeak(l, r) : MathF.Max(MathF.Abs(l), MathF.Abs(r)));
            _head = _head + 1 == Window ? 0 : _head + 1;
            _delayL[_head] = l;
            _delayR[_head] = r;
            _needOf[_head] = need;

            // Into the window: candidates no lower than the newcomer can never be the lowest again; the first leaves when its sample has.
            while (_held > 0 && _need[Wrap(_first + _held - 1)] >= need)
                _held--;
            if (_held > 0 && _needAt[_first] <= _at - Window)
            {
                _first = _first + 1 == Window ? 0 : _first + 1;
                _held--;
            }
            var last = Wrap(_first + _held);
            (_need[last], _needAt[last]) = (need, _at);
            _held++;
            var target = _need[_first];
            if (target < _gain)
                _gain = MathF.Max(target, _gain - (_gain - target) * 4f / Lookahead);
            else
                _gain += (target - _gain) * _release;
            // Never let a peak through: the sample leaving now must fit.
            var o = _head + 1 == Window ? 0 : _head + 1;
            var g = MathF.Min(_gain, _needOf[o]);
            MinGain = MathF.Min(MinGain, g);
            if (g < Three)
                Over3++;
            stereo[i] = _delayL[o] * g;
            stereo[i + 1] = _delayR[o] * g;
            _at++;
        }
        Samples += stereo.Length / 2;
    }

    private static int Wrap(int i) => i >= Window ? i - Window : i;

    // True-peak estimate: 4x oversampling with a 12-tap windowed-sinc interpolator (as the loudness standard's meter
    // does), evaluated between the middle two samples of the last twelve.
    private const int Taps = 12;
    private static readonly float[][] Phases = Enumerable.Range(1, 3).Select(p =>
    {
        var c = new float[Taps];
        for (var k = 0; k < Taps; k++)
        {
            var x = (Taps / 2 - 1) + p / 4f - k; // distance from tap k to the point between taps 5 and 6
            var sinc = MathF.Abs(x) < 1e-6f ? 1f : MathF.Sin(MathF.PI * x) / (MathF.PI * x);
            var w = 0.5f + 0.5f * MathF.Cos(MathF.PI * x / (Taps / 2f)); // Hann
            c[k] = sinc * w;
        }
        return c;
    }).ToArray();
    /// <summary>The most a point between samples can stand over the samples round it.</summary>
    private static readonly float Reach = Phases.Max(c => c.Sum(MathF.Abs));
    private readonly float[] _histL = new float[Taps * 2], _histR = new float[Taps * 2]; // each sample twice, so the last twelve always lie in a row
    private int _hist;

    private float TruePeak(float l, float r)
    {
        _histL[_hist] = _histL[_hist + Taps] = l;
        _histR[_hist] = _histR[_hist + Taps] = r;
        _hist = _hist + 1 == Taps ? 0 : _hist + 1;
        var m = MathF.Max(MathF.Abs(l), MathF.Abs(r));
        // Twelve samples in a row too low for any point between them to matter: no need to work those points out.
        _quiet = m * Reach < _start ? Math.Min(_quiet + 1, Taps) : 0;
        if (_quiet >= Taps)
            return m;
        ReadOnlySpan<float> hl = _histL.AsSpan(_hist, Taps), hr = _histR.AsSpan(_hist, Taps); // oldest first
        foreach (var c in Phases)
        {
            float vl = 0f, vr = 0f;
            for (var k = 0; k < c.Length && k < hl.Length && k < hr.Length; k++)
            {
                vl += hl[k] * c[k];
                vr += hr[k] * c[k];
            }
            m = MathF.Max(m, MathF.Max(MathF.Abs(vl), MathF.Abs(vr)));
        }
        return m;
    }
}
