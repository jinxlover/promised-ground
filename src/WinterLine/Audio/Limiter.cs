namespace WinterLine.Audio;

/// <summary>
/// The master limiter: stereo-linked, 2 ms look-ahead, so stacked blasts and the cook-off never clip or jump. It looks
/// at the peaks between samples too (a cubic estimate at three points between each pair), so the true peak stays under
/// the ceiling. The gain drops smoothly over the look-ahead before a peak and recovers over about 0.25 s.
/// </summary>
public sealed class Limiter
{
    public const int Lookahead = 96; // 2 ms at 48 kHz
    private readonly float _ceiling;
    private readonly float _release;
    private readonly float[] _needL = new float[Lookahead + 1];
    private readonly float[] _delayL = new float[Lookahead + 1], _delayR = new float[Lookahead + 1];
    private int _head;
    private float _gain = 1f;
    public float MinGain { get; private set; } = 1f;

    public Limiter(float ceilingDb, int sampleRate = SoundBank.Rate)
    {
        _ceiling = Db.ToGain(ceilingDb);
        _release = 1f - MathF.Exp(-1f / (0.25f * sampleRate));
        Array.Fill(_needL, 1f);
    }

    /// <summary>Processes interleaved stereo in place (the output is <see cref="Lookahead"/> samples late).</summary>
    public void Process(Span<float> stereo)
    {
        for (var i = 0; i < stereo.Length; i += 2)
        {
            float l = stereo[i], r = stereo[i + 1];
            var peak = TruePeak(l, r);
            var need = peak > _ceiling ? _ceiling / peak : 1f;

            _head = (_head + 1) % _needL.Length;
            _needL[_head] = need;
            _delayL[_head] = l;
            _delayR[_head] = r;

            // The lowest gain needed in the look-ahead window, reached by a straight ramp so nothing jumps.
            var target = 1f;
            for (var k = 0; k < _needL.Length; k++)
                target = MathF.Min(target, _needL[k]);
            if (target < _gain)
                _gain = MathF.Max(target, _gain - (_gain - target) * 4f / Lookahead);
            else
                _gain += (target - _gain) * _release;
            // Never let a peak through: the sample leaving now must fit.
            var o = (_head + 1) % _needL.Length;
            var g = MathF.Min(_gain, _needL[o]);
            MinGain = MathF.Min(MinGain, g);
            stereo[i] = _delayL[o] * g;
            stereo[i + 1] = _delayR[o] * g;
        }
    }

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
    private readonly float[] _histL = new float[Taps], _histR = new float[Taps];
    private int _hist;

    private float TruePeak(float l, float r)
    {
        _histL[_hist] = l;
        _histR[_hist] = r;
        _hist = (_hist + 1) % Taps;
        var m = MathF.Max(MathF.Abs(l), MathF.Abs(r));
        foreach (var c in Phases)
        {
            float vl = 0f, vr = 0f;
            for (var k = 0; k < Taps; k++)
            {
                var i = (_hist + k) % Taps; // oldest first
                vl += _histL[i] * c[k];
                vr += _histR[i] * c[k];
            }
            m = MathF.Max(m, MathF.Max(MathF.Abs(vl), MathF.Abs(vr)));
        }
        return m;
    }
}
