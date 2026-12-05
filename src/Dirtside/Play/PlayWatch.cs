using System.Diagnostics;

namespace Dirtside.Play;

/// <summary>What the window measures and keeps for the developer panel: where each frame's time goes, and the recording. Measuring costs a few clock readings a frame.</summary>
public sealed class PlayWatch
{
    public const int Frames = 300;
    /// <summary>Worked out on other threads: not part of the frame's length.</summary>
    public const string Beside = "rules (beside the picture)";
    private readonly Dictionary<string, int> _at = []; private readonly List<string> _names = []; private double[] _now = new double[64], _usual = new double[64]; private long _lap; private double _paused; private int _n;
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
        if (!_at.TryGetValue(part, out var i)) { _at[part] = i = _names.Count; _names.Add(part); if (i == _now.Length) { Array.Resize(ref _now, i * 2); Array.Resize(ref _usual, i * 2); } } _now[i] += ms;
    }

    /// <summary>The frame is over. It is named after the part that took the most more than it usually does. Returns that.</summary>
    public (string Part, double Ms) End(double ms)
    {
        var p = GC.GetTotalPauseDuration().TotalMilliseconds; if (p > _paused) { if (_paused > 0) Add("tidying memory", p - _paused); _paused = p; } var known = 0.0; for (var i = 0; i < _names.Count; i++) if (_names[i] != Beside && _names[i] != "tidying memory") known += _now[i]; Add("outside the game (Windows, other programs)", Math.Max(0, ms - known)); var worst = 0; for (var i = 0; i < _names.Count; i++) if (_now[i] - _usual[i] > _now[worst] - _usual[worst]) worst = i; if (_names.Count == 0) return ("", 0);
        _frames[_n++ % Frames] = (ms, worst, _now[worst], _usual[worst]); var r = (_names[worst], _now[worst]); for (var i = 0; i < _names.Count; i++) _usual[i] += (_now[i] - _usual[i]) * 0.04; return r;
    }

    /// <summary>0: the newest.</summary>
    public (double Ms, string Part, double PartMs, double Usual) Frame(int back) { var f = _frames[(_n - 1 - back + Frames * 4) % Frames]; return (f.Ms, _names.Count == 0 ? "" : _names[f.Part], f.PartMs, f.Usual); }
    public IEnumerable<(string Name, double Ms)> Usual() { for (var i = 0; i < _names.Count; i++) yield return (_names[i], _usual[i]); }
}
