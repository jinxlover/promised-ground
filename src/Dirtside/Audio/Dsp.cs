namespace Dirtside.Audio;

/// <summary>A small seeded random source (SplitMix64): the same seed always gives the same numbers, on any machine.</summary>
public struct SeededRandom(ulong seed)
{
    private ulong _state = seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;

    public ulong NextULong()
    {
        var z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>0 (inclusive) to 1 (exclusive).</summary>
    public float Next() => (NextULong() >> 40) / (float)(1UL << 24);
    public float Range(float a, float b) => a + (b - a) * Next();
    /// <summary>-1..1.</summary>
    public float Signed() => Next() * 2f - 1f;
    public int Below(int n) => (int)(NextULong() % (ulong)Math.Max(n, 1));

    /// <summary>A well-mixed hash of a few integers (cue seeds).</summary>
    public static ulong Hash(params int[] parts)
    {
        var r = new SeededRandom(0xC0FFEEUL);
        ulong h = 1469598103934665603UL;
        foreach (var p in parts)
        {
            h ^= (uint)p;
            h *= 1099511628211UL;
            r = new SeededRandom(h);
            h = r.NextULong();
        }
        return h;
    }
}

/// <summary>RBJ biquad (low-pass, high-pass, band-pass, peaking), direct form 1, one channel.</summary>
public struct Biquad
{
    private float _b0, _b1, _b2, _a1, _a2, _x1, _x2, _y1, _y2;

    public static Biquad LowPass(float hz, float sampleRate, float q = 0.7071f) => Make(hz, sampleRate, q, 0);
    public static Biquad HighPass(float hz, float sampleRate, float q = 0.7071f) => Make(hz, sampleRate, q, 1);
    public static Biquad BandPass(float hz, float sampleRate, float q = 1f) => Make(hz, sampleRate, q, 2);
    public static Biquad Peak(float hz, float sampleRate, float q, float gainDb) => Make(hz, sampleRate, q, 3, gainDb);

    private static Biquad Make(float hz, float sampleRate, float q, int kind, float gainDb = 0f)
    {
        hz = Math.Clamp(hz, 5f, sampleRate * 0.49f);
        var w = 2f * MathF.PI * hz / sampleRate;
        var cos = MathF.Cos(w);
        var alpha = MathF.Sin(w) / (2f * q);
        float b0, b1, b2, a0, a1, a2;
        switch (kind)
        {
            case 0: b0 = (1 - cos) / 2; b1 = 1 - cos; b2 = b0; break;
            case 1: b0 = (1 + cos) / 2; b1 = -(1 + cos); b2 = b0; break;
            case 2: b0 = alpha; b1 = 0; b2 = -alpha; break;
            default:
                var A = MathF.Pow(10f, gainDb / 40f);
                b0 = 1 + alpha * A; b1 = -2 * cos; b2 = 1 - alpha * A;
                a0 = 1 + alpha / A; a1 = -2 * cos; a2 = 1 - alpha / A;
                return new Biquad { _b0 = b0 / a0, _b1 = b1 / a0, _b2 = b2 / a0, _a1 = a1 / a0, _a2 = a2 / a0 };
        }
        a0 = 1 + alpha; a1 = -2 * cos; a2 = 1 - alpha;
        return new Biquad { _b0 = b0 / a0, _b1 = b1 / a0, _b2 = b2 / a0, _a1 = a1 / a0, _a2 = a2 / a0 };
    }

    public float Process(float x)
    {
        var y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
        _x2 = _x1; _x1 = x; _y2 = _y1; _y1 = y;
        return y;
    }

    /// <summary>Filters a whole buffer in place.</summary>
    public static void Apply(float[] s, Biquad f)
    {
        for (var i = 0; i < s.Length; i++)
            s[i] = f.Process(s[i]);
    }
}

/// <summary>Two cascaded one-pole low-passes (12 dB per octave): the mixer's per-voice distance filter. Cheap, and its
/// cutoff can change every block without clicks.</summary>
public struct OnePole2
{
    private float _a, _y1, _y2;

    public void SetCutoff(float hz, float sampleRate) =>
        _a = hz >= sampleRate * 0.45f ? 1f : 1f - MathF.Exp(-2f * MathF.PI * hz / sampleRate);

    /// <summary>Filters a block in place.</summary>
    public void Process(Span<float> s)
    {
        float a = _a, y1 = _y1, y2 = _y2;
        for (var i = 0; i < s.Length; i++)
        {
            y1 += a * (s[i] - y1);
            y2 += a * (y1 - y2);
            s[i] = y2;
        }
        // Below anything that can be heard: exactly nothing, so a silent voice never drags the processor through the smallest numbers there are.
        (_y1, _y2) = (MathF.Abs(y1) < 1e-15f ? 0f : y1, MathF.Abs(y2) < 1e-15f ? 0f : y2);
    }
}

public static class Db
{
    public static float ToGain(float db) => MathF.Pow(10f, db / 20f);
    public static float FromGain(float g) => 20f * MathF.Log10(MathF.Max(g, 1e-9f));
}
