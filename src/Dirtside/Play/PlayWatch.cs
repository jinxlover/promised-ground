using System.Diagnostics;

namespace Dirtside.Play;

/// <summary>What the window measures and keeps for the developer panel: where each frame's time goes, and the recording. Measuring costs a few clock readings a frame.</summary>
public sealed class PlayWatch
{
    public const int Frames = 300;
    /// <summary>Worked out on other threads: not part of the frame's length.</summary>
    public const string Beside = "rules (beside the picture)";
    private const string Tidying = "tidying memory";
    private readonly Dictionary<string, int> _at = []; private readonly List<string> _names = []; private double[] _now = new double[64], _usual = new double[64], _was = new double[64]; private long _lap; private double _paused; private int _n;
    private readonly (double Ms, int Part, double PartMs, double Usual)[] _frames = new (double, int, double, double)[Frames];

    /// <summary>Ticks the player asked for while the battle stands still.</summary>
    public int Steps { get; set; }
    public BattleTape? Tape { get; set; }
    public ProblemReport? Report { get; set; }
    /// <summary>Takes a picture and saves a report at the end of this frame.</summary>
    public Action AskReport { get; set; } = () => { };
    /// <summary>Lines about the sound and the window, asked for a few times a second.</summary>
    public Func<string> Sound { get; set; } = () => "";
    public Func<IEnumerable<(string Name, string Line)>> Parts { get; set; } = () => [];
    /// <summary>Card time by pass in the last frame, in milliseconds.</summary>
    public Func<(string Name, double Ms)[]> Card { get; set; } = () => [];
    public int Count => Math.Min(_n, Frames);

    public void Begin() { _lap = Stopwatch.GetTimestamp(); Array.Clear(_now, 0, _names.Count); }
    /// <summary>What went before has been counted already.</summary>
    public void Skip() => _lap = Stopwatch.GetTimestamp();
    /// <summary>The time since the last lap was this part's.</summary>
    public void Lap(string part) { var t = Stopwatch.GetTimestamp(); Add(part, (t - _lap) * 1000.0 / Stopwatch.Frequency); _lap = t; }
    public void Add(string part, double ms)
    {
        if (!_at.TryGetValue(part, out var i)) { _at[part] = i = _names.Count; _names.Add(part); if (i == _now.Length) { Array.Resize(ref _now, i * 2); Array.Resize(ref _usual, i * 2); Array.Resize(ref _was, i * 2); } } _now[i] += ms;
    }

    /// <summary>The frame is over. It is named after the part that took the most more than it usually does. Returns that.</summary>
    public (string Part, double Ms) End(double ms)
    {
        _tidied = 0; var p = GC.GetTotalPauseDuration().TotalMilliseconds; if (p > _paused) { if (_paused > 0) { Add(Tidying, p - _paused); _tidied = p - _paused; } _paused = p; } var known = 0.0; for (var i = 0; i < _names.Count; i++) if (_names[i] != Beside && _names[i] != Tidying) known += _now[i]; Add("outside the game (Windows, other programs)", Math.Max(0, ms - known)); var worst = 0; for (var i = 0; i < _names.Count; i++) if (_now[i] - _usual[i] > _now[worst] - _usual[worst]) worst = i; if (_names.Count == 0) return ("", 0);
        _frames[_n++ % Frames] = (ms, worst, _now[worst], _usual[worst]); var r = (_names[worst], _now[worst]); Array.Copy(_usual, _was, _names.Count); for (var i = 0; i < _names.Count; i++) _usual[i] += (_now[i] - _usual[i]) * 0.04; return r;
    }

    // ---- v0.3.11 (frame): for the log: what a slow frame was made of, and a minute of battle in numbers. Nothing is made until a line is written.

    /// <summary>A battle begins: what its loading took, and the tidying-up after it, is no frame's, and the minute starts anew.</summary>
    public void Fresh() { _paused = GC.GetTotalPauseDuration().TotalMilliseconds; _m = default; (_mRules, _mTicks) = (_rulesMs, _rulesTicks); Array.Clear(_usual); }

    private double _tidied, _rulesMs, _mRules; private long _rulesTicks, _mTicks;
    private struct Sums { public int N, Over25, Over50, Tidies; public double Ms, Worst, Main, Card, Tidied, Tick; } private Sums _m;

    /// <summary>The frame that just ended: its three longest parts with what each usually takes, the rules beside it, and whether the memory was tidied in it (a pause inside one of the parts).</summary>
    public string Worst()
    {
        Span<int> top = stackalloc int[3]; var n = 0; double beside = 0;
        for (var i = 0; i < _names.Count; i++)
        {
            if (_names[i] == Beside) { beside = _now[i]; continue; } if (_names[i] == Tidying) continue; var at = n < 3 ? n++ : _now[i] > _now[top[2]] ? 2 : -1; if (at < 0) continue;
            while (at > 0 && _now[top[at - 1]] < _now[i]) { top[at] = top[at - 1]; at--; } top[at] = i;
        }
        var words = ""; for (var k = 0; k < n; k++) words += FormattableString.Invariant($"{_names[top[k]]} {_now[top[k]]:0.0} ms (usually {_was[top[k]]:0.0}); "); // their names have commas
        return words + FormattableString.Invariant($"the rules beside it {beside:0.0} ms; {(_tidied > 0 ? FormattableString.Invariant($"memory tidied for {_tidied:0.0} ms") : "no tidying of memory")}");
    }

    /// <summary>What the rules have taken so far, and their longest tick since this was told last. While nothing steps.</summary>
    public void Rules(double ms, long ticks, double worst) { _rulesMs = ms; _rulesTicks = ticks; _m.Tick = Math.Max(_m.Tick, worst); }

    /// <summary>A frame of battle (after <see cref="End"/>): its length, the main thread's own work in it, the card's time. True: a minute of them is together; ask <see cref="MinuteLine"/>, which begins the next.</summary>
    public bool Minute(double ms, double main, double card)
    {
        ref var m = ref _m; m.N++; m.Ms += ms; m.Worst = Math.Max(m.Worst, ms); m.Main += main; m.Card += card; if (ms > 25) m.Over25++; if (ms > 50) m.Over50++; m.Tidied += _tidied; if (_tidied > 0) m.Tidies++; return m.Ms >= 60000;
    }
    public string MinuteLine()
    {
        var m = _m; var n = Math.Max(1, m.N); var ticks = _rulesTicks - _mTicks;
        var line = FormattableString.Invariant($"{1000 * m.N / Math.Max(1, m.Ms):0.0} frames a second, the worst {m.Worst:0} ms, {m.Over25} over 25 ms, {m.Over50} over 50 ms; the card {m.Card / n:0.0} ms a frame, the main thread {m.Main / n:0.0} ms; the rules {(_rulesMs - _mRules) / Math.Max(1, ticks):0.0} ms a tick, the worst {m.Tick:0} ms; memory tidied in {m.Tidies} frames, {m.Tidied:0} ms in all");
        _m = default; (_mRules, _mTicks) = (_rulesMs, _rulesTicks); return line;
    }

    /// <summary>0: the newest.</summary>
    public (double Ms, string Part, double PartMs, double Usual) Frame(int back) { var f = _frames[(_n - 1 - back + Frames * 4) % Frames]; return (f.Ms, _names.Count == 0 ? "" : _names[f.Part], f.PartMs, f.Usual); }
    public IEnumerable<(string Name, double Ms)> Usual() { for (var i = 0; i < _names.Count; i++) yield return (_names[i], _usual[i]); }
}
