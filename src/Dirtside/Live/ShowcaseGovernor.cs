namespace Dirtside.Live;

/// <summary>The numbers the film's governor may move in this copy. (A copy with more to scale adds its own beside these.)</summary>
public sealed class ShowcaseBudget
{
    /// <summary>The scene is drawn at this share of the film's size and rebuilt full size by TAA.</summary>
    public float Scale { get; set; } = 0.64f;
    public int Bugs { get; set; } = 1500;
}

/// <summary>
/// One rung of the governor's ladder. <see cref="Down"/> and <see cref="Up"/> change only numbers.
/// </summary>
/// <param name="Live">True: the number can change between two frames of the film. False: the picture has to be made again for it (render scale, how many bugs),
/// so it is only taken while the film is being sized, before frame 0.</param>
/// <param name="Card">True: it takes work off the graphics card. False: off the processor.</param>
/// <param name="CardOver">RT: true: taken only while the card itself is over its limit (a ray rung saves card time and costs the look, so it is not spent on a slow processor).</param>
/// <param name="Reach">RT: and only while the card is over its limit by less than this (ms): what the rung can save. Further over, something else costs the time and the rung would only cost the look.</param>
public sealed record GovernorStep(string Name, bool Live, bool Card, Action Down, Action Up, bool CardOver = false, double Reach = double.PositiveInfinity);

public enum GovernorMove : byte { None, Down, Up, Held }

/// <summary>What the governor did about one frame. Step: the rung's place in the ladder, -1 for None.</summary>
public readonly record struct GovernorVerdict(GovernorMove Move, int Step);

/// <summary>
/// Holds 60 frames a second by numbers: reads the measured time of the last ten frames and walks a ladder of steps down when the card is above 14.5 ms (or the whole
/// frame above 16.4), and back up when the card is below 12.0 (and the frame below 14.0). One step in twenty frames. A step that was taken back and had to be taken
/// again at once stays taken, so it never swings to and fro.
/// </summary>
public sealed class ShowcaseGovernor
{
    public const double CardHigh = 14.5, CardLow = 12.0, FrameHigh = 16.4, FrameLow = 14.0;
    /// <summary>Frames whose mean is read, and the least frames between two steps.</summary>
    public const int Window = 10, Wait = 20;
    /// <summary>A step given back and needed again within this many frames is never given back again.</summary>
    public const int Swing = 240;
    /// <summary>Below this share of the frame spent waiting for the card (and the card itself within its limit), the card is not what holds the frame up.</summary>
    public const double CardShare = 0.25;
    /// <summary>The fewer-bugs step never goes below this (the plan's last resort: 2500 to 1500 in the wide shots); a film started here has no such step.</summary>
    public const int FewestBugs = 1500;

    private readonly GovernorStep[] _ladder; private readonly bool[] _on, _locked; private readonly long[] _gaveBack; private readonly int[] _order; private int _taken;
    private readonly double[] _card = new double[Window], _frame = new double[Window], _wait = new double[Window]; private int _filled; private long _n, _since;
    private readonly List<(long Frame, string What)> _log = [];

    public ShowcaseGovernor(IReadOnlyList<GovernorStep> ladder)
    {
        _ladder = [.. ladder]; _on = new bool[_ladder.Length]; _locked = new bool[_ladder.Length]; _gaveBack = new long[_ladder.Length]; Array.Fill(_gaveBack, long.MinValue / 2); _order = new int[_ladder.Length];
    }

    public IReadOnlyList<GovernorStep> Ladder => _ladder;
    /// <summary>How many steps are taken now.</summary>
    public int Level => _taken;
    public bool Taken(int step) => _on[step];
    /// <summary>True while the film is being sized: steps are only taken, so the picture is never made again to and fro.</summary>
    public bool NeverUp { get; set; }
    /// <summary>Times it wanted a step that can't be taken while the film runs.</summary>
    public int Held { get; private set; }
    /// <summary>Times it wanted a step while the film ran but the ladder had none left (counted like <see cref="Held"/>: at most once in twenty frames).</summary>
    public int NoneLeft { get; private set; }
    /// <summary>Frames of the film (fed with remake false) whose own card time was above <see cref="CardHigh"/> or whose own frame time was above <see cref="FrameHigh"/>.</summary>
    public int Over { get; private set; }
    /// <summary>Frames of the film fed so far (remake false).</summary>
    public int FilmFrames { get; private set; }
    /// <summary>Every step taken or given back: the frame fed when it happened, and what.</summary>
    public IReadOnlyList<(long Frame, string What)> Log => _log;
    public string Now => _taken == 0 ? "nothing scaled down" : string.Join(", ", Enumerable.Range(0, _taken).Select(i => _ladder[_order[i]].Name));

    /// <summary>One measured frame, in ms: the card's own time (GPU timestamps), the whole frame on the clock, and the part of it spent waiting for the card.</summary>
    /// <param name="remake">Whether steps that need the picture made again may be taken now.</param>
    public GovernorVerdict Feed(double cardMs, double frameMs, double waitMs, bool remake)
    {
        if (!remake) { FilmFrames++; if (cardMs > CardHigh || frameMs > FrameHigh) Over++; }
        var at = (int)(_n % Window); _card[at] = cardMs; _frame[at] = frameMs; _wait[at] = waitMs; _n++; _since++; if (_filled < Window) _filled++;
        if (_since < Wait || _filled < Window) return new(GovernorMove.None, -1);
        double card = 0, frame = 0, wait = 0; for (var i = 0; i < Window; i++) { card += _card[i] / Window; frame += _frame[i] / Window; wait += _wait[i] / Window; }
        if (card > CardHigh || frame > FrameHigh)
        {
            var cardIsIt = card > CardHigh || wait >= CardShare * frame; var pick = -1;
            for (var i = 0; i < _ladder.Length && pick < 0; i++) if (!_on[i] && (cardIsIt || !_ladder[i].Card) && (!_ladder[i].CardOver || card > CardHigh) && card - CardHigh < _ladder[i].Reach) pick = i; // RT: CardOver, Reach
            if (pick < 0) { if (!remake) { NoneLeft++; _since = 0; } return new(GovernorMove.None, -1); } // the bottom of the ladder: nothing left to take, but it is counted
            _since = 0;
            if (!_ladder[pick].Live && !remake) { Held++; return new(GovernorMove.Held, pick); }
            if (_n - _gaveBack[pick] <= Swing) _locked[pick] = true;
            _on[pick] = true; _order[_taken++] = pick; _filled = 0; _ladder[pick].Down(); _log.Add((_n, FormattableString.Invariant($"down: {_ladder[pick].Name} (card {card:F1} ms, frame {frame:F1} ms)"))); return new(GovernorMove.Down, pick);
        }
        if (card < CardLow && frame < FrameLow && _taken > 0 && !NeverUp)
        {
            var last = _order[_taken - 1]; if (_locked[last] || !_ladder[last].Live && !remake) return new(GovernorMove.None, -1);
            _on[last] = false; _taken--; _gaveBack[last] = _n; _since = 0; _filled = 0; _ladder[last].Up(); _log.Add((_n, FormattableString.Invariant($"up: {_ladder[last].Name} (card {card:F1} ms, frame {frame:F1} ms)"))); return new(GovernorMove.Up, last);
        }
        return new(GovernorMove.None, -1);
    }

    /// <summary>After the picture was made again: old readings say nothing about the new one.</summary>
    public void Forget() { _filled = 0; _since = 0; }

    /// <summary>This copy's ladder: render scale 0.77, 0.70, 0.64, then fewer bugs. <paramref name="first"/>: steps another copy puts before these.
    /// <paramref name="fewerBugs"/>: false when that step was taken already (it is taken once).</summary>
    public static ShowcaseGovernor For(ShowcaseBudget b, IEnumerable<GovernorStep>? first = null, bool fewerBugs = true)
    {
        float scale = b.Scale; int bugs = b.Bugs; var steps = new List<GovernorStep>(first ?? []);
        var above = scale;
        foreach (var to in (ReadOnlySpan<float>)[0.70f, 0.64f])
        {
            if (to >= above - 0.005f) continue; var back = above;
            steps.Add(new GovernorStep(FormattableString.Invariant($"render scale {to:0.00}"), false, true, () => b.Scale = to, () => b.Scale = back)); above = to;
        }
        var fewer = Math.Max(Math.Min(bugs, FewestBugs), bugs * 3 / 5); if (fewerBugs && fewer < bugs) steps.Add(new GovernorStep($"bugs {bugs} to {fewer}", false, false, () => b.Bugs = fewer, () => b.Bugs = bugs));
        return new ShowcaseGovernor(steps);
    }
}
