using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>The last things the battle decided and did, kept as numbers and made into words only when somebody reads them. Also writes them to the log where it is told to say everything.</summary>
public sealed class DevFeed
{
    private const int Keep = 4096; private readonly BattleSim _sim; private readonly Entry[] _all = new Entry[Keep]; private long _n, _part; private readonly Decision[] _new = new Decision[4096]; private readonly Dictionary<int, Decision> _whyOf = []; private readonly int[] _was = new int[8]; private long _lost; private int _quiet;
    public readonly record struct Entry(long Tick, bool Event, Decision D, Happening H);
    public static DevFeed? Current { get; private set; }

    public DevFeed(BattleSim sim) { _sim = sim; Current = this; }

    public long Count => _n;
    /// <summary>0: the newest.</summary>
    public ref readonly Entry Back(int i) => ref _all[(_n - 1 - i) % Keep];
    public int Kept => (int)Math.Min(_n, Keep);
    /// <summary>The last thing a group (or somebody in its name) chose.</summary>
    public bool Last(int group, out Decision d) => _whyOf.TryGetValue(group, out d);

    private void Add(in Entry e) => _all[_n++ % Keep] = e;

    public void Tick()
    {
        var n = _sim.CopyDecisions(_new); var all = GameLog.On(Area.Decisions); for (var i = 0; i < n; i++) { ref var d = ref _new[i]; var e = new Entry(_sim.Tick, false, d, default); Add(e); if (d.Group && _sim.GroupOf(d) is >= 0 and var g) _whyOf[g] = d; if (all) GameLog.Say(Area.Decisions, Words(e)); }
        var guns = GameLog.On(Area.Artillery); var rules = GameLog.On(Area.Rules); foreach (ref readonly var h in _sim.Happenings)
        {
            if (h.Kind is not (HappeningKind.Blast or HappeningKind.Death or HappeningKind.Smoke) && !(h.Kind == HappeningKind.Shot && h.Size > 75)) continue; var e = new Entry(_sim.Tick, true, default, h); Add(e); if (h.Kind == HappeningKind.Death ? rules : guns) GameLog.Say(h.Kind == HappeningKind.Death ? Area.Rules : Area.Artillery, Words(e));
        }
        var lost = _sim.ShellsLost + _sim.DeedsLost; if (lost > _lost && --_quiet < 0) { _quiet = 5; GameLog.Say(Area.Rules, $"GIVEN UP: {lost - _lost} shells and deeds found no room in this battle's lists ({lost} so far)"); _lost = lost; }
        var t = _sim.Tally; var part = _sim.Tick / (rules ? 100 : 1200); /* v0.3.11 (frame): a picture tick may cover several */ if (part != _part) { _part = part; GameLog.Say(Area.Rules, $"People {t.Men}, down {t.Down}, bugs {t.Bugs} and {t.Inside} in their burrows; died {t.MenLost} people, {t.BugsLost} bugs; {t.Shots} shots, {t.Blasts} blasts{(_sim.AtWar && Records.LostTo(_sim.Records) is { Length: > 0 } lostTo ? $"; people lost to: {lostTo}" : "")}{(_sim.AtWar && _sim.Records.VehiclesLost > 0 ? $"; vehicles lost {_sim.Records.VehiclesLost}" : "")}{(t.StuckMen + t.StuckBugs > 0 ? $"; stood stuck so far: {t.StuckMen} people, {t.StuckBugs} bugs" : "")}; steps take {_sim.Timings()} ms"); }
    }

    /// <summary>Every few seconds: what the picture and the sound had to leave out, always; how they do, where the log says everything.</summary>
    public void Look(PlayWatch w)
    {
        if (Effects.EffectsPart.Current is { } fx) { var (v, f, p) = fx.Given; if (v > _was[0]) GameLog.Say(Area.Effects, $"GIVEN UP: {v - _was[0]} clouds gave way to newer ones"); if (f > _was[1]) GameLog.Say(Area.Effects, $"GIVEN UP: the particles were full for {f - _was[1]} frames ({p} now)"); _was[0] = v; _was[1] = f; }
        if (GameLog.On(Area.Effects)) foreach (var (name, line) in w.Parts()) GameLog.Say(Area.Effects, $"{name}: {line}"); if (GameLog.On(Area.Sound)) GameLog.Say(Area.Sound, w.Sound());
        if (GameLog.On(Area.Graphics) && w.Count > 0) { var sum = 0.0; var worst = 0.0; var n = Math.Min(200, w.Count); for (var i = 0; i < n; i++) { var ms = w.Frame(i).Ms; sum += ms; worst = Math.Max(worst, ms); } GameLog.Say(Area.Graphics, FormattableString.Invariant($"Frames {sum / n:0.0} ms, worst {worst:0.0}; card: {string.Join(", ", w.Card().Select(c => FormattableString.Invariant($"{c.Name} {c.Ms:0.00}")))}; parts: {string.Join(", ", w.Usual().Where(u => u.Ms > 0.05).Select(u => FormattableString.Invariant($"{u.Name} {u.Ms:0.00}")))}")); }
    }

    // ---- In words

    public string Name(int group) => BattleTape.Name(_sim, group);

    public string Words(in Entry e)
    {
        if (e.Event) { var h = e.H; return h.Kind switch { HappeningKind.Death => FormattableString.Invariant($"Number {h.Body} ({Name(_sim.GroupOf(h.Body))}) died at {h.X:0}, {h.Z:0}"), HappeningKind.Shot => FormattableString.Invariant($"A gun fired at {h.X:0}, {h.Z:0} ({h.Size:0} mm)"), HappeningKind.Smoke => FormattableString.Invariant($"Smoke at {h.X:0}, {h.Z:0}"), _ => FormattableString.Invariant($"{(h.What < BattleSim.Munitions.Length ? BattleSim.Munitions[h.What] : "?")} burst at {h.X:0}, {h.Z:0} ({h.Size:0.#} kg)") }; }
        var d = e.D; var group = _sim.GroupOf(d); var who = d.Group ? group < 0 ? "The commander" : Name(group) : $"Number {d.Who} ({Name(group)})"; return FormattableString.Invariant($"{who}: {BattleSim.Spaced(d.What.ToString())}{(d.Why == Why.None ? "" : ", because: " + BattleSim.Spaced(d.Why.ToString()))}{(d.X != 0 || d.Z != 0 ? FormattableString.Invariant($", at {d.X:0}, {d.Z:0}") : "")}");
    }

    /// <summary>For a crash. May be called while a step is half done, so whatever goes wrong here is left out.</summary>
    public List<string> LastWords(int most)
    {
        var l = new List<string>(); for (var i = Math.Min(most, Kept) - 1; i >= 0; i--) try { var e = Back(i); l.Add($"{e.Tick,6}  {Words(e)}"); } catch (Exception) { } return l;
    }
}
