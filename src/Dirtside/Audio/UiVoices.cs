namespace Dirtside.Audio;

/// <summary>
/// The interface's own few voices: button clicks and the answer to an order. They have no place in the world, never wait for the
/// speed of sound and play on while the battle is paused (the effects freeze then; a click must still be heard). Mixed in by the
/// <see cref="Mixer"/> after the effects, at the effects' volume. Takes come from each sound's shuffle bag with its pitch and level
/// spread, so no click is ever the same twice. Fixed voices, nothing allocated after start.
/// </summary>
public sealed class UiVoices
{
    public const int Most = 8;
    private readonly SoundBank _bank;
    private readonly Random _random = new(7);
    private readonly Dictionary<string, ShuffleBag> _bags = [];
    private readonly float[]?[] _take = new float[Most][];
    private readonly double[] _pos = new double[Most];
    private readonly float[] _step = new float[Most], _gain = new float[Most];

    public UiVoices(SoundBank bank) => _bank = bank;

    /// <summary>Voices sounding now (checks).</summary>
    public int Sounding { get { var n = 0; foreach (var t in _take) if (t is not null) n++; return n; } }

    /// <summary>Starts one take of <paramref name="def"/> now. The oldest voice gives way when all are busy. False: the sound has no takes.</summary>
    public bool Play(SoundDef def, float extraDb = 0)
    {
        if (!_bank.Has(def.Group)) return false;
        var n = _bank.Variants(def.Group);
        if (!_bags.TryGetValue(def.Group, out var bag)) _bags[def.Group] = bag = new ShuffleBag();
        var take = _bank.Get(def.Group, n <= 1 ? 0 : bag.Next(n, AudioData.Current.NoRepeat, _random));
        var k = -1; var oldest = -1.0;
        for (var i = 0; i < Most; i++)
        {
            if (_take[i] is null) { k = i; break; }
            var age = _pos[i] / Math.Max(1, _take[i]!.Length);
            if (age > oldest) { oldest = age; k = i; }
        }
        _take[k] = take; _pos[k] = 0;
        _step[k] = MathF.Pow(2f, def.PitchSemis * Signed() / 12f);
        _gain[k] = Spatial.Gain(def, extraDb + def.GainJitterDb * Signed(), 0, 0, positional: false);
        return true;
    }

    private float Signed() => (float)(_random.NextDouble() * 2 - 1);

    /// <summary>Adds the interface's voices to one stereo block (frames interleaved) at <paramref name="volume"/> (master and setting).</summary>
    public void Render(Span<float> stereo, float volume)
    {
        var frames = stereo.Length / 2;
        for (var i = 0; i < Most; i++)
        {
            if (_take[i] is not { } t) continue;
            var g = _gain[i] * volume * 0.70710677f; var pos = _pos[i]; var step = _step[i];
            for (var f = 0; f < frames; f++)
            {
                var j = (int)pos; if (j + 1 >= t.Length) { _take[i] = null; break; }
                var x = t[j] + (t[j + 1] - t[j]) * (float)(pos - j);
                stereo[2 * f] += x * g; stereo[2 * f + 1] += x * g; pos += step;
            }
            _pos[i] = pos;
        }
    }
}
