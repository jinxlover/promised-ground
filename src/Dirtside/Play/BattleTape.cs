using System.Globalization;
using System.Text;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// Stands at the door of a battle (<see cref="IDoor"/>): writes down every order, cheat and changed number with its tick, and now and then the battle's number, so a recording can be
/// checked. Given a recording, it feeds that to the battle instead and lets nothing else in until it is over. One line each, readable: "412 order Attack 3 -60 12.5 0 0 0".
/// </summary>
public sealed class BattleTape : IDoor
{
    public sealed record Event(long Tick, string What, string Rest) { public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Tick} {What}{(Rest == "" ? "" : " " + Rest)}"); }
    public sealed record Recording(PlaySetup Setup, int SpareMen, int SpareBugs, string Version, List<Event> Events) { public long End => Events.Count == 0 ? 0 : Events[^1].Tick; }

    private readonly BattleSim _sim; private readonly BattleNumbers _numbers; private readonly Recording? _from; private readonly string? _file; private readonly StringBuilder _head = new(); private readonly List<Event> _events = []; private int _next; private bool _feeding; private int _turnedAway;
    /// <summary>A recording is being played and isn't over.</summary>
    public bool Playing => _from is not null && _next < _from.Events.Count;
    public Recording? From => _from;
    /// <summary>How many of the recording's numbers agreed with this battle, and the tick of the first that didn't (-1: none).</summary>
    public int Agreed { get; private set; }
    public long FirstWrong { get; private set; } = -1;
    /// <summary>The last check played back: its tick and the number this battle had there.</summary>
    public (long Tick, ulong Number) LastCheck { get; private set; }
    public IReadOnlyList<Event> Events => _events;
    /// <summary>The battle in the window now, for a crash.</summary>
    public static BattleTape? Current { get; set; }
    public PlaySetup Setup { get; }
    /// <summary>The changed battle files it began with, as they were then; empty when it began with the game's own.</summary>
    public IReadOnlyDictionary<string, byte[]> Battle { get; } = new Dictionary<string, byte[]>();

    /// <param name="file">Where the recording is kept while the game runs, or null.</param>
    public BattleTape(BattleSim sim, PlaySetup setup, int spareMen, int spareBugs, BattleNumbers numbers, Recording? from = null, string? file = null)
    {
        _sim = sim; Setup = setup; _numbers = numbers; _from = from; _file = file; _head.Append(CultureInfo.InvariantCulture, $"Battle recording 1\nversion {GameVersion}\nseed {setup.Seed}\nbugs {setup.Bugs}\nmen {setup.Men}{(setup.War is { } w ? FormattableString.Invariant($"\nwar {w.Half} {w.Apart} {w.Squads} {w.Bugs} {w.Stock} {(w.Works ? 1 : 0)} {w.Common} {w.Rich} {w.Pool} {(int)w.Player}") : "")}{(setup.Spectate ? "\nspectate" : "")}{(setup.Save is null ? "" : $"\nsave from tick {sim.Tick}")}\nspare {spareMen} {spareBugs}\nnumbers {(setup.Data is null ? "own" : "battle folder")}\nbegan {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n---");
        if (setup.Data is { } folder && Directory.Exists(folder)) Battle = Directory.GetFiles(folder, "*.json").ToDictionary(f => Path.GetFileName(f), File.ReadAllBytes);
        if (_file is not null) GameLog.Beside(_file, _head.ToString()); sim.Door = this;
    }

    /// <summary>Build 5: the full version, "0.1.0+commit date" (<see cref="Dirtside.GameVersion.Full"/>; Directory.Build.props).</summary>
    public static string GameVersion => Dirtside.GameVersion.Full;

    private static string N(float v) => v.ToString("R", CultureInfo.InvariantCulture);
    private void Note(long tick, string what, string rest) { var e = new Event(tick, what, rest); _events.Add(e); if (_file is not null) GameLog.Beside(_file, e.ToString()); }
    // v0.1.5: a spectate battle's own script gives its orders while its recording plays (only they reach this door: BattleSim.Spectated); they are let through, not fed
    private bool Shut(string what) { if (_feeding || !Playing || _sim.Spectated) return false; if (_turnedAway++ < 20) GameLog.Say(Area.Orders, $"Turned away while the recording plays: {what}"); return true; }

    // ---- The door

    public bool Pass(long tick, in Order o)
    {
        if (Shut("an order")) return false; Note(tick, "order", $"{o.Kind} {o.Group} {N(o.X)} {N(o.Z)} {N(o.ToX)} {N(o.ToZ)} {o.What}{(o.Shape != Formation.Line || o.Then ? $" {o.Shape} {(o.Then ? 1 : 0)}" : "")}"); if (o.Kind >= OrderKind.Build) { Flush(); GameLog.Say(Area.Orders, FormattableString.Invariant($"War order: {o.Kind} {o.What}, for {o.Group}, at {o.X:0.0}, {o.Z:0.0}")); return true; } var area = o.Kind is OrderKind.Fire or OrderKind.Smoke or OrderKind.Cease ? Area.Artillery : Area.Orders; var bugs = o.Group >= _sim.FirstHousehold;
        var why = ""; if (o.Kind is OrderKind.Fire or OrderKind.Smoke && !bugs) { var g = _sim.Guess(o); if (!g.Can) why = g.Why; else if (GameLog.On(Area.Artillery)) GameLog.Say(Area.Artillery, FormattableString.Invariant($"Fire order: first salvo in {g.Seconds:0.0} s, spread {g.Spread:0} m, {g.Shells} shells of {g.Left}, {g.Enemies} bugs and {g.Ours} of ours inside, {(g.Seen ? "seen" : "nobody sees it")}")); }
        else if (bugs && !_sim.HivePlayed && !_sim.PlayedByPerson(Side.Bugs)) why = "the bugs aren't yours"; /* v0.2.1: theirs in a war played as the bugs */ else if (!bugs && _sim.PlayerSide == Side.Bugs && !_sim.PlayedByPerson(Side.Humans)) why = "the men aren't yours"; /* v0.3: an online war's far player gives the other side's orders */ else if (bugs && o.Kind is OrderKind.Fire or OrderKind.Smoke or OrderKind.Cease) why = "bugs have no guns"; else if (!bugs && _sim.DoingOf(o.Group) == "Lost") why = "nobody of them is left";
        Told(tick, o, area, why); return true;
    }

    // v0.1.2 (app; 3-hour run issue 18): one line per order, not one per man: orders of one kind given in the same tick (a man alone each, or several squads at once)
    // are one line, with how many groups and men; it is written when something else comes, and after the step.
    private long _toldTick = -1; private OrderKind _toldKind; private Area _toldArea; private string _toldWhy = "", _toldFirst = ""; private float _toldX, _toldZ, _toldToX, _toldToZ; private int _toldWhat, _toldGroups, _toldMen;
    private void Told(long tick, in Order o, Area area, string why)
    {
        var men = o.Group < _sim.FirstHousehold ? _sim.AbleOf(o.Group) : 0;
        if (_toldGroups > 0 && tick == _toldTick && o.Kind == _toldKind && why == _toldWhy && o.Kind is not (OrderKind.Fire or OrderKind.Smoke)) { _toldGroups++; _toldMen += men; return; }
        Flush(); _toldTick = tick; _toldKind = o.Kind; _toldArea = area; _toldWhy = why; _toldFirst = Name(o.Group); _toldX = o.X; _toldZ = o.Z; _toldToX = o.ToX; _toldToZ = o.ToZ; _toldWhat = o.What; _toldGroups = 1; _toldMen = men;
    }
    /// <summary>The order line waiting to be written, if any.</summary>
    public void Flush()
    {
        if (_toldGroups == 0) return; var who = _toldGroups == 1 ? _toldFirst : string.Create(CultureInfo.InvariantCulture, $"{_toldGroups} groups ({_toldFirst} first)"); var fire = _toldKind is OrderKind.Fire or OrderKind.Smoke;
        GameLog.Say(_toldArea, FormattableString.Invariant($"Order: {who}, {_toldKind}, {_toldMen} men, at {_toldX:0.0}, {_toldZ:0.0}{(fire ? FormattableString.Invariant($" to {_toldToX:0.0}, {_toldToZ:0.0}, {(FireSize)_toldWhat}") : "")}{(_toldWhy == "" ? "" : ". REFUSED: " + _toldWhy)}")); _toldGroups = 0;
    }

    public bool Pass(long tick, in Cheat c)
    {
        if (Shut("a cheat")) return false; Flush(); Note(tick, "cheat", $"{c.Kind} {c.What} {c.Many} {N(c.X)} {N(c.Z)} {N(c.Size)}"); GameLog.Say(Area.Rules, c.Kind < CheatKind.AllOff ? $"Cheat: {BattleSim.Spaced(c.Kind.ToString())} {(c.What != 0 ? "on" : "off")}" : FormattableString.Invariant($"Cheat: {BattleSim.Spaced(c.Kind.ToString())}{(c.Kind == CheatKind.Put && (uint)c.What < (uint)_sim.Puttable.Count ? $" {c.Many} {_sim.Puttable[c.What].Name}" : c.Kind == CheatKind.Bring ? " " + Name(c.What) : "")} at {c.X:0.0}, {c.Z:0.0}, size {c.Size:0.##}")); return true;
    }

    public bool Pass(long tick, BattleData d)
    {
        if (Shut("changed numbers")) return false; var l = d.Changed is null ? "unknown" : string.Join(' ', d.Changed.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + N(x.Value))); if (d.Changed is null) GameLog.Say(Area.Rules, "WRONG: changed numbers came without saying what was changed; a replay can't follow"); Note(tick, "numbers", l);
        if (GameLog.On(Area.Rules) || tick == 0) GameLog.Say(Area.Rules, $"Numbers now: {(l == "" ? "the game's own" : l)}"); else GameLog.Say(Area.Rules, $"Numbers changed, {d.Changed?.Count ?? 0} differ from the game's own"); return true;
    }

    private string Name(int group) => Name(_sim, group);
    public static string Name(BattleSim s, int group) => group < 0 ? "nobody" : group >= s.FirstHousehold ? $"Nest {group - s.FirstHousehold + 1}" : group < s.Squads ? $"Squad {group + 1}" : group == s.Squads ? "Howitzers" : "Mortars";

    // ---- Each step

    /// <summary>Right before a step: what the recording says came in here.</summary>
    public void Feed()
    {
        if (!Playing) return; _feeding = true; try
        {
            while (Playing && _from!.Events[_next] is var e && e.Tick <= _sim.Tick)
            {
                _next++; var p = e.Rest.Split(' ', StringSplitOptions.RemoveEmptyEntries); float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture); int I(int i) => int.Parse(p[i], CultureInfo.InvariantCulture);
                if (_sim.Spectated && e.What != "check") continue; // v0.1.5: a spectate battle's script gives its orders again by itself; only the checks are played
                switch (e.What)
                {
                    case "order": _sim.Give(new Order(Enum.Parse<OrderKind>(p[0]), I(1), F(2), F(3), F(4), F(5), I(6), p.Length > 7 ? Enum.Parse<Formation>(p[7]) : Formation.Line, p.Length > 8 && p[8] == "1")); break;
                    case "cheat": _sim.Do(new Cheat(Enum.Parse<CheatKind>(p[0]), I(1), I(2), F(3), F(4), F(5))); break;
                    case "numbers": _sim.Change(_numbers.Make(p.Select(x => x.Split('=')).ToDictionary(x => x[0], x => float.Parse(x[1], CultureInfo.InvariantCulture)))); break;
                    case "check": { var h = _sim.Hash(); LastCheck = (e.Tick, h); if (ulong.Parse(p[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture) == h) Agreed++; else if (FirstWrong < 0) { FirstWrong = e.Tick; GameLog.Say(Area.Rules, $"WRONG: from tick {e.Tick} on at the latest this is no longer the battle that was recorded"); } break; }
                }
            }
        }
        finally { _feeding = false; }
        if (!Playing) GameLog.Say(Area.Rules, $"The recording is over at tick {_sim.Tick}: {Agreed} checks agreed, {(FirstWrong < 0 ? "none was wrong" : $"wrong from tick {FirstWrong}")}");
    }

    /// <summary>Right after a step, before anything comes in. v0.2: no battle number every 100 ticks any more (the war need not come out the same
    /// twice, the owner's rule of 5 December 2026); <see cref="Check"/> still writes one when a problem report is saved.</summary>
    public void Stepped() => Flush();
    public ulong Check() { var h = _sim.Hash(); if (_events.Count == 0 || _events[^1].What != "check" || _events[^1].Tick != _sim.Tick) Note(_sim.Tick, "check", h.ToString("X16", CultureInfo.InvariantCulture)); return h; }

    /// <summary>The whole recording as it is kept.</summary>
    public string Text() { var b = new StringBuilder(_head.ToString()).Append('\n'); foreach (var e in _events) b.Append(e).Append('\n'); return b.ToString(); }

    /// <param name="battle">The folder of battle files that came with it, or null.</param>
    /// <param name="save">The save it begins from that came with it, or null.</param>
    public static Recording Read(string text, string? battle, string? save = null)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries); if (lines.Length == 0 || lines[0] is not ("Battle recording 1" or "Dirtside recording 1")) throw new InvalidDataException("This is no recording of a battle."); var setup = new PlaySetup(); int men = 0, bugs = 0, i = 1; var version = "";
        for (; i < lines.Length && lines[i] != "---"; i++) { var (k, v) = lines[i].IndexOf(' ') is > 0 and var s ? (lines[i][..s], lines[i][(s + 1)..]) : (lines[i], ""); switch (k) { case "seed": setup = setup with { Seed = ulong.Parse(v, CultureInfo.InvariantCulture) }; break; case "bugs": setup = setup with { Bugs = int.Parse(v, CultureInfo.InvariantCulture) }; break; case "men": setup = setup with { Men = int.Parse(v, CultureInfo.InvariantCulture) }; break; case "war": { var w = v.Split(' ').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray(); setup = setup with { War = new WarSetup(w[0], w[1], (int)w[2], (int)w[3], w[4], w[5] != 0) { Common = w.Length > 6 ? w[6] : 1, Rich = w.Length > 7 ? w[7] : 1, Pool = w.Length > 8 ? w[8] : 1, Player = w.Length > 9 ? (Side)(int)w[9] : Side.Humans /* v0.2.1 */ } }; break; } case "spectate": setup = setup with { Spectate = true }; break; case "save": setup = setup with { Save = save ?? throw new InvalidDataException("The save this recording begins from is missing.") }; break; case "spare": { var w = v.Split(' '); men = int.Parse(w[0], CultureInfo.InvariantCulture); bugs = int.Parse(w[1], CultureInfo.InvariantCulture); break; } case "numbers": if (v != "own") setup = setup with { Data = battle ?? throw new InvalidDataException("The battle files of this recording are missing.") }; break; case "version": version = v; break; } }
        var events = new List<Event>(); for (i++; i < lines.Length; i++) { var p = lines[i].Split(' ', 3); if (p.Length < 2 || !long.TryParse(p[0], CultureInfo.InvariantCulture, out var t)) break; events.Add(new Event(t, p[1], p.Length > 2 ? p[2] : "")); } // a line cut short by a crash ends it
        return new Recording(setup, men, bugs, version, events);
    }
}
