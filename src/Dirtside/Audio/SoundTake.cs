namespace Dirtside.Audio;

/// <summary>
/// One take in memory: mono, two bytes a sample (v0.3.10; it was four), at 48 kHz or, for far takes, which hold nothing that high, 24 kHz.
/// Voices read it between its samples on a smooth curve (four points), so neither a changed pitch nor the lower rate dulls or roughens it.
/// </summary>
public sealed class SoundTake(short[] samples, int rate = SoundBank.Rate)
{
    private const float Unit = 1f / 32768f;
    private readonly short[] _s = samples;
    private float _peakAt = -1f;
    private volatile bool _ready = true;
    public short[] Samples => _s;
    public int Rate { get; } = rate;
    public int Length => Samples.Length;
    /// <summary>Its own samples for each one of the mixer's (1, or 0.5 at 24 kHz).</summary>
    public float Step { get; } = rate / (float)SoundBank.Rate;
    public float Seconds => Samples.Length / (float)Rate;

    /// <summary>False while a long sound is still being unpacked from its Ogg file: until then it is silence of the right length.</summary>
    public bool Ready => _ready;

    /// <summary>Room for a sound that is unpacked into <see cref="Samples"/> later, on another thread; <see cref="Unpacked"/> when it is done.</summary>
    public static SoundTake Later(int length, int rate) => new(new short[length], rate) { _ready = false };

    /// <summary>It is all there now. <paramref name="pass"/>: work out its loudest moment too, here and not while the sound thread plays.</summary>
    public void Unpacked(bool pass)
    {
        _ready = true;
        if (pass) _ = PeakAt;
    }

    /// <summary>From floats in -1..1.</summary>
    public static SoundTake From(float[] s, int rate = SoundBank.Rate)
    {
        var b = new short[s.Length];
        for (var i = 0; i < s.Length; i++)
            b[i] = (short)Math.Clamp(MathF.Round(s[i] * 32768f), -32768f, 32767f); // exact for samples that came from a 16-bit file
        return new SoundTake(b, rate);
    }

    /// <summary>The level at <paramref name="pos"/> samples in (not below 0). Past the end: silence, or round again for a loop.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public float At(double pos, bool loop)
    {
        var s = _s;
        var i = (int)pos;
        var t = (float)(pos - i);
        return (uint)(i - 1) < (uint)(s.Length - 3) && i + 2 < s.Length ? Curve(s[i - 1], s[i], s[i + 1], s[i + 2], t) : Edge(i, t, loop);
    }

    /// <summary>The next block of it from <paramref name="pos"/> on, which moves along: read at <paramref name="was"/> times its own speed at first, gliding to
    /// <paramref name="now"/> over a whole mixer block. Past the end: silence, or round again for a loop. Not <paramref name="heard"/>: silence, but it moves on.</summary>
    public void Read(ref double pos, float was, float now, bool loop, Span<float> into, bool heard)
    {
        double at = pos, step = was * (double)Step, glide = (now - was) * (double)Step / Mixer.Block;
        var n = _s.Length;
        if (!heard)
        {
            into.Clear();
            at += step * into.Length + glide * into.Length * (into.Length + 1) / 2;
            pos = loop && at >= n ? at % n : at;
            return;
        }
        for (var f = 0; f < into.Length; f++)
        {
            into[f] = At(at, loop);
            step += glide;
            at += step;
            if (loop && at >= n)
                at -= n;
        }
        pos = at;
    }

    private float Edge(int i, float t, bool loop)
    {
        var s = _s;
        float a, b, c, d;
        if (loop)
        {
            var n = s.Length;
            i %= n;
            (a, b, c, d) = (s[(i + n - 1) % n], s[i], s[(i + 1) % n], s[(i + 2) % n]);
        }
        else
            (a, b, c, d) = (i >= 1 && i <= s.Length ? s[i - 1] : 0, i < s.Length ? s[i] : 0, i + 1 < s.Length ? s[i + 1] : 0, i + 2 < s.Length ? s[i + 2] : 0);
        return Curve(a, b, c, d, t);
    }

    private static float Curve(float a, float b, float c, float d, float t) =>
        Unit * (b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d + t * (3f * (b - c) + d - a))));

    /// <summary>Seconds in where it is loudest (the middle of its loudest twentieth of a second): a recorded pass overhead.</summary>
    public float PeakAt
    {
        get
        {
            if (_peakAt >= 0f) return _peakAt;
            if (!_ready) return Seconds * 0.42f; // still being unpacked: where the cutter puts a pass's loudest moment (tools/audio/cut.py)
            var w = Math.Min(Math.Max(1, Rate / 20), Math.Max(1, Samples.Length));
            long sum = 0, most = -1;
            var at = 0;
            for (var i = 0; i < Samples.Length; i++)
            {
                sum += Samples[i] * (long)Samples[i];
                if (i >= w) sum -= Samples[i - w] * (long)Samples[i - w];
                if (i >= w - 1 && sum > most) (most, at) = (sum, i);
            }
            return _peakAt = Math.Max(0, at - w / 2) / (float)Rate;
        }
    }
}
