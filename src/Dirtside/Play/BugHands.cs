using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.2.1 (playable bugs; E:/Dirtside-data/v021-prep/00-design.md, track v021-bugui): what the bug player's screen asks in one place. "Mine" is the side the person plays
/// (<see cref="ISideWar.PlayerSide"/>); every word on screen in a bug war comes from data/bug_names.json through <see cref="BugNames"/>, with the game's usual words behind it.
/// </summary>
public static class BugUi
{
    /// <summary>The person plays the bugs in this war.</summary>
    public static bool Playing(PlayContext c) => c.War is not null && c.Battle is ISideWar { PlayerSide: Side.Bugs };
    /// <summary>The same for a war seen from outside a part (the top bar, the field book).</summary>
    public static bool Playing(object? war) => war is IWar { AtWar: true } and ISideWar { PlayerSide: Side.Bugs };
    /// <summary>The side the person plays.</summary>
    public static Side Me(PlayContext c) => Playing(c) ? Side.Bugs : Side.Humans;

    private static readonly Dictionary<string, string> Keys = new()
    {
        ["hive"] = "place.hive", ["hive_pit"] = "place.pit", ["hive_garden"] = "place.garden", ["bug_burrow"] = "place.burrow", ["psy_tower"] = "place.tower",
        ["turning_place"] = "place.turning", ["hearth"] = "place.hearth", ["moulting_hall"] = "place.moulting", // v0.3.3 (v033-ages): the Hive's grown works
        ["warren_low"] = "place.warren", ["warren_tall"] = "place.tallwarren", ["cistern"] = "place.cistern", ["listening_floor"] = "place.floor", // v0.3.4 (v034-hive): housing, the store, the floor
    };
    private static readonly Dictionary<(string, string), string> _said = [];
    /// <summary>A building kind in the bugs' words (bug_names.json "place.pit" for hive_pit...; others "building.name"), else its usual name.</summary>
    public static string Building(string name, string shown)
    {
        lock (_said) { if (_said.TryGetValue((name, shown), out var s)) return s; return _said[(name, shown)] = BugNames.Shown(Keys.TryGetValue(name, out var k) ? k : "building." + name, shown); }
    }
    /// <summary>A body kind (bodies.json name, "bug_beadle") in the bugs' words, else the short name with a capital.</summary>
    public static string Kind(string name)
    {
        var bare = name.StartsWith("bug_", StringComparison.Ordinal) ? name[4..] : name; var usual = bare.Length > 0 ? char.ToUpperInvariant(bare[0]) + bare[1..] : bare;
        lock (_said) { if (_said.TryGetValue((name, "kind"), out var s)) return s; return _said[(name, "kind")] = BugNames.Shown("kind." + bare, usual); }
    }
    /// <summary>A good in the bugs' words (bug_names.json "good.food": Sap), else the war's name for it.</summary>
    public static string Good(IWar war, Good g) => BugNames.Shown(GoodKey(g), war.NameOf(g));
    private static readonly string[] GoodKeys = Enum.GetValues<Good>().Select(g => "good." + g.ToString().ToLowerInvariant()).ToArray();
    private static string GoodKey(Good g) => (int)g < GoodKeys.Length ? GoodKeys[(int)g] : "good.none";
    /// <summary>A lesson's name ("lesson.flame": Tapers), else the data's words.</summary>
    public static string Lesson(string name, string shown) => BugNames.Shown("lesson." + name, shown);
    /// <summary>A shell's name ("shell.iron"), else the data's words.</summary>
    public static string Shell(string name, string shown) => BugNames.Shown("shell." + name, shown);
    /// <summary>One of the screen's words by key, with its usual words.</summary>
    public static string Word(string key, string usual) => BugNames.Shown(key, usual);
    /// <summary>A word with a number in it ("{x} households out of reach"), made once for each number.</summary>
    public static string With(string key, string usual, int x)
    {
        lock (_said) { var k = (key, "#" + x.ToString(CultureInfo.InvariantCulture)); if (_said.TryGetValue(k, out var s)) return s; return _said[k] = BugNames.Shown(key, usual).Replace("{x}", x.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal); }
    }

    /// <summary>The words every refusal key falls back to (the contract's list, section 1.5).</summary>
    private static string Usual(string key) => key switch
    {
        "reach" => "Out of reach", "wild" => "Gone wild", "room" => "No room", "pay" => "Not enough", "place" => "No place to grow it", "field" => "Not a found field",
        "far" => "Too near another place", "kind" => "Can't be grown", "flame" => "Needs flame first", "known" => "Known already", "busy" => "Busy", "full" => "Queue full", "gone" => "Joined another",
        "growth" => "Grow the one before first", "dead" => "Not enough dead home", "growing" => "Growing already", "ring" => "Too far from the Great Comb", "grown" => "Grown", "hearth" => "Needs a Hearth", /* v0.3.3 (v033-ages) */ _ => "Can't",
    };
    /// <summary>Why a bug order was refused, in words: bug_names.json "why.key", else the contract's words.</summary>
    public static string Why(string key) { lock (_said) { if (_said.TryGetValue((key, "why"), out var s)) return s; return _said[(key, "why")] = BugNames.Shown("why." + key, Usual(key)); } }

    /// <summary>Why a lesson can't be picked now (<see cref="LessonNow.Why"/>), in words; null when it can. after: the words of the lesson it needs first.</summary>
    public static string? LessonWhy(in LessonNow l, string after) => l.Why switch
    {
        0 => null, 1 => Word("lessonwhy.1", "Known"), 2 => Word("lessonwhy.2", "Learning"), 3 => Filled("lessonwhy.3", "Needs {x} first", after), 4 => With("lessonwhy.4", "{x} more points", l.Short), 5 => Word("lessonwhy.5", "Learning another"), 6 => Filled("lessonwhy.6", "Needs the {x}", after) /* v0.3.3 (v033-ages): after is the work it waits for */, _ => "",
    };
    private static string Filled(string key, string usual, string x) { lock (_said) { if (_said.TryGetValue((key, x), out var s)) return s; return _said[(key, x)] = BugNames.Shown(key, usual).Replace("{x}", x, StringComparison.Ordinal); } }
}

/// <summary>
/// v0.2.1 (track v021-bugui): the bug player's hand on the ground. While "Found here" or "Dig" is armed (the nest panel's buttons) it takes the left click and its release before
/// the commands see them: Found: the next click on a field the bugs have found sends the chosen household there to found a colony; Dig: a click where the Tunnel bug goes under, then
/// a click where it comes up (on one of our lone bug holes, that hole is the way down). A right click or Esc puts it away. Unarmed it takes nothing.
/// It also tells why the last bug order was refused (<see cref="IBugWar.BugWhy"/>, worded through bug_names.json), and shows the early warning: households out of every circle with no
/// Beadle, or cut off from the link; a click on it looks at the first of them.
/// v0.3.1 (v031-regroup, plan 02 2.7): when a weak household's bugs join another (BugNow.Regroups rises), one short line, "A household joins another"; a click on it looks at where they run.
/// The household they joined takes the weak one's place in hand and in the number groups (<see cref="Commands.HandOver"/>).
/// </summary>
public sealed class BugHands : IPlayPart
{
    /// <summary>What the next click does.</summary>
    public enum Hand : byte { None, Found, DigFrom, DigTo, /* v0.3.3 (v033-pit): Lie in wait: the next click is where a Lych lies */ Pit }
    private static readonly Vector4 Red = new(0.95f, 0.10f, 0.05f, 1), Dark = new(0.004f, 0.004f, 0.005f, 0.92f);
    private static BugHands? _now;

    private readonly IWar? _war; private Hand _hand; private readonly List<int> _nests = new(64); private Vector2 _digFrom; private Vector2? _mouse; private Vector2 _mouseWin;
    private readonly PatchNow[] _patches = new PatchNow[Sim.PlanetMap.MostFields]; private readonly NestNow[] _nestsNow = new NestNow[2048]; private int _nestsN; private long _nestsAt = -100;
    private readonly BuildingNow[] _all = new BuildingNow[IWar.MostBuildings + 64];
    private bool _eatRelease; private float _clock, _saidUntil; private string _said = ""; private string _deedWas = ""; private int _deedTimes;
    private Vector2 _warnAt, _warnSize; private bool _warnShown;
    /// <summary>v0.3.1 (v031-regroup): regroups seen so far (-1: none asked yet), where the last one's bugs run, how long its line stays, and where the line is drawn.</summary>
    private int _regroups = -1; private Vector2 _regroupAt, _lineAt, _lineSize; private float _regroupUntil; private bool _lineShown;

    public string Name => "Bug hands";
    /// <summary>Before the commands (60): while armed the click is ours.</summary>
    public int Order => 59;
    /// <summary>What the next click does now.</summary>
    public Hand Armed => _hand;
    /// <summary>Where a Dig goes under, once its first click is in.</summary>
    public Vector2 DigFrom => _digFrom;

    public BugHands(PlayContext c) { _war = c.War; _now = this; }

    /// <summary>The nest panel's "Found here": the next click on a found field sends the first of these households.</summary>
    public static void ArmFound(PlayContext c, IEnumerable<int> nests) => _now?.Arm(c, Hand.Found, nests);
    /// <summary>The nest panel's "Dig": two clicks, where it goes under and where it comes up.</summary>
    public static void ArmDig(PlayContext c, IEnumerable<int> nests) => _now?.Arm(c, Hand.DigFrom, nests);
    /// <summary>v0.3.3 (v033-pit): the nest panel's "Lie in wait": the next click on the ground sends the nearest free Lych of the first chosen household to lie under it.</summary>
    public static void ArmPit(PlayContext c, IEnumerable<int> nests) => _now?.Arm(c, Hand.Pit, nests);
    /// <summary>What is armed now, for the circles (none outside a bug war).</summary>
    public static Hand ArmedNow => _now?._hand ?? Hand.None;

    private void Arm(PlayContext c, Hand hand, IEnumerable<int> nests)
    {
        _nests.Clear(); _nests.AddRange(nests); if (_nests.Count == 0) { Say(BugUi.Word("hint.none", "Nobody selected")); return; }
        _hand = _hand == hand ? Hand.None : hand; c.Deeds.Did(hand == Hand.Found ? "bug arm found" : hand == Hand.Pit ? "bug arm pit" : "bug arm dig");
    }

    public void Update(PlayContext c, PlayInput input)
    {
        _clock += input.Dt; _mouseWin = input.Mouse; if (_war is null || !BugUi.Playing(c)) { _hand = Hand.None; return; }
        _mouse = input.OverPanel ? null : c.Ground(input.Mouse);
        if (_warnShown && input.LeftPressed && !input.OverPanel && Inside(input.Mouse, _warnAt, _warnSize)) { input.LeftPressed = false; _eatRelease = true; LookAtBare(c); return; }
        Regrouped(c); if (_lineShown && input.LeftPressed && !input.OverPanel && Inside(input.Mouse, _lineAt, _lineSize)) { input.LeftPressed = false; _eatRelease = true; c.Jump(_regroupAt, 0); c.Deeds.Did("bug regroup"); return; }
        if (_eatRelease) { if (input.LeftReleased || !input.LeftDown) { input.LeftReleased = false; _eatRelease = false; } input.LeftDown = false; }
        if (_hand == Hand.None) return;
        if (c.MapOpen || c.Direct != DirectView.None) { _hand = Hand.None; return; }
        if (input.Take("Escape") || input.RightPressed && !input.OverPanel) { input.RightPressed = false; input.RightReleased = false; _hand = Hand.None; return; }
        if (!input.LeftPressed || input.OverPanel || _mouse is not { } at) return;
        input.LeftPressed = false; input.LeftReleased = false; _eatRelease = true;
        switch (_hand)
        {
            case Hand.Found: Found(c, at); break;
            case Hand.DigFrom: _digFrom = at; _hand = Hand.DigTo; break;
            case Hand.DigTo: Dig(c, _digFrom, at); break;
            case Hand.Pit: Pit(c, at); break; // v0.3.3 (v033-pit)
        }
    }

    /// <summary>Found: the first chosen household walks to the found field under the click and founds a colony there.</summary>
    private void Found(PlayContext c, Vector2 at)
    {
        var w = _war!; var n = w.CopyPatches(_patches); var best = -1; var near = float.MaxValue;
        for (var i = 0; i < n; i++) { ref var p = ref _patches[i]; if (!p.Found) continue; var d = Vector2.Distance(at, new Vector2(p.X, p.Z)); if (d <= MathF.Max(p.Radius, 12) + 6 && d < near) { near = d; best = i; } }
        if (best < 0) { Say(BugUi.Why("field")); return; }
        ref var f = ref _patches[best]; c.Battle.Give(new Order(OrderKind.Found, _nests[0], f.X, f.Z)); c.Deeds.Did("order found"); _hand = Hand.None; Told(c);
    }

    /// <summary>Dig: the chosen household's free Tunnel bug (or the one nearest), under at A (a lone bug hole of ours there is the way down) and up towards B.</summary>
    private void Dig(PlayContext c, Vector2 from, Vector2 to)
    {
        var w = _war!; var group = -1; Nests(w, true);
        foreach (var g in _nests) for (var i = 0; i < _nestsN && group < 0; i++) if (_nestsNow[i].Group == g && _nestsNow[i].TunnelBugs > 0) group = g;
        var hole = -1; var kinds = w.BuildingKinds; var n = w.CopyBuildings(_all); var near = 8f;
        for (var i = 0; i < n; i++)
        {
            ref var b = ref _all[i]; if (b.Side != Side.Bugs || b.Ruin || b.Pair >= 0 || (uint)b.Kind >= (uint)kinds.Count || kinds[b.Kind].Does != Purpose.BugHole) continue;
            var d = Vector2.Distance(from, new Vector2(b.X, b.Z)); if (d < near) { near = d; hole = b.Number; from = new Vector2(b.X, b.Z); }
        }
        c.Battle.Give(new Order(OrderKind.Dig, group, from.X, from.Y, to.X, to.Y, hole)); c.Deeds.Did("order dig"); _hand = Hand.None; Told(c);
    }

    /// <summary>v0.3.3 (v033-pit): Lie in wait: the first chosen household with a free Lych sends it to lie under the click (the rules pick the Lych and refuse bad ground).</summary>
    private void Pit(PlayContext c, Vector2 at)
    {
        var w = _war!; var group = _nests[0]; Nests(w, true); foreach (var g in _nests) for (var i = 0; i < _nestsN; i++) if (_nestsNow[i].Group == g && _nestsNow[i].Lychs - _nestsNow[i].LychsBelow > 0) { group = g; goto found; }
        found: c.Battle.Give(new Order(OrderKind.Pit, group, at.X, at.Y)); c.Deeds.Did("order pit"); _hand = Hand.None; Told(c);
    }

    /// <summary>The households of the Hive, asked again at most twice a second (now: at once).</summary>
    private int Nests(IWar w, bool now = false)
    {
        if (now || w.Tick - _nestsAt >= 10 || w.Tick < _nestsAt) { _nestsAt = w.Tick; _nestsN = w is IBugWar b ? b.CopyNests(_nestsNow) : 0; } return _nestsN;
    }

    /// <summary>The warning's click: the first household out of reach (outside every circle with no Beadle) or cut off, in view.</summary>
    private void LookAtBare(PlayContext c)
    {
        var n = Nests(_war!, true); for (var i = 0; i < n; i++) { ref var h = ref _nestsNow[i]; if (h.Wild || !(h.Cut || !h.InRange && h.Psybugs == 0)) continue; c.Jump(new Vector2(h.X, h.Z), 0); c.Deeds.Did("bug warning"); return; }
    }

    /// <summary>v0.3.1 (v031-regroup): a regroup the rules made since the last look: its line, and the hand-over of the selection and the number groups. A war just loaded says nothing.</summary>
    private void Regrouped(PlayContext c)
    {
        if (c.Battle is not IBugWar b) return; var now = b.BugSummary; if (_regroups < 0 || now.Regroups < _regroups) { _regroups = now.Regroups; return; } if (now.Regroups == _regroups) return; var seen = _regroups; _regroups = now.Regroups;
        _regroupAt = new Vector2(now.RegroupX, now.RegroupZ); _regroupUntil = _clock + 6;
        // This PC's war: every regroup since the last look, oldest first (fast time may run several in one picture; a chain A into B, B into C follows through). A guest's: the frame's last.
        if (c.Battle is Dirtside.Sim.Battle.BattleSim own) { for (var k = Math.Max(seen + 1, now.Regroups - 15); k <= now.Regroups; k++) if (own.RegroupPair(k, out var from, out var to)) Commands.HandOver(from, to); }
        else if (now.RegroupFrom >= 0 && now.RegroupTo >= 0) Commands.HandOver(now.RegroupFrom, now.RegroupTo);
    }

    /// <summary>Says why the last bug order was refused, if it was.</summary>
    public static void Told(PlayContext c) { if (_now is { } me && c.Battle is IBugWar b && b.BugWhy is { Length: > 0 } key) me.Say(BugUi.Why(key)); }
    /// <summary>A refusal key told for several households at once: "Not enough (2)" when more than one was refused.</summary>
    public static void Tell(string key, int many) { if (_now is { } me) me.Say(many > 1 ? $"{BugUi.Why(key)} ({many})" : BugUi.Why(key)); }
    private void Say(string words) { _said = words; _saidUntil = _clock + 3.5f; }

    public void Draw(PlayContext c, IUi ui)
    {
        _warnShown = false; if (_war is null || !BugUi.Playing(c)) return;
        Watch(c); if (c.MapOpen || c.Direct != DirectView.None) return;
        Warning(c, ui); Regroup(c, ui);
        if (_hand == Hand.DigTo && _mouse is { } m) { ui.Line(_digFrom, m, Ui.Bone with { W = 0.8f }, 3); ui.Ring(_digFrom, 2.5f, Ui.Bone, 2.5f); }
        if (_hand != Hand.None)
        {
            var words = _hand switch { Hand.Found => BugUi.Word("hint.found", "Click a found field"), Hand.DigFrom => BugUi.Word("hint.dig1", "Click where it goes under"), Hand.Pit => BugUi.Word("hint.pit", "Click where it lies in wait"), /* v0.3.3 (v033-pit) */ _ => BugUi.Word("hint.dig2", "Click where it comes up") };
            Plate(c, ui, words, Ui.Bone, ui.Size.Y - 362);
        }
        if (_clock < _saidUntil) Plate(c, ui, _said, Red with { Y = 0.45f }, ui.Size.Y - 330);
    }

    /// <summary>After any order the person gave (the commands' too), the refusal's words, if the rules refused it.</summary>
    private void Watch(PlayContext c)
    {
        var last = c.Deeds.Last; var times = c.Deeds.Times(last); if (last == _deedWas && times == _deedTimes) return; _deedWas = last; _deedTimes = times;
        if (last.StartsWith("order ", StringComparison.Ordinal) || last.StartsWith("place ", StringComparison.Ordinal) || last.StartsWith("make ", StringComparison.Ordinal) || last is "unmake" or "learn" or "remove") Told(c);
    }

    /// <summary>The early warning, under the top bar: households outside every circle with no Beadle, and households cut off from the link. A click looks at the first.</summary>
    private void Warning(PlayContext c, IUi ui)
    {
        if (c.Battle is not IBugWar b) return; var now = b.BugSummary; var out_ = now.Bare + now.Cut; if (out_ <= 0) return;
        var words = BugUi.With("warn.reach", "{x} households out of reach", out_); var wide = (ui is Ui u ? u.Measure(words, 15) : words.Length * 7.6f) + 28;
        _warnAt = new Vector2(ui.Size.X / 2 - wide / 2, UiStyle.TopBar + 6); _warnSize = new Vector2(wide, 26); _warnShown = true;
        var beat = 0.6f + 0.4f * MathF.Cos(_clock * 3); ui.Box(_warnAt, _warnSize, Dark, 4); ui.Box(_warnAt, new Vector2(4, 26), Red with { W = beat }, 2); c.Labels.Keep(_warnAt, _warnSize);
        ui.TextAt(_warnAt + new Vector2(wide / 2, 13), words, Red with { Y = 0.35f }, 15, true); ui.Call("bug.warning", _warnAt, _warnSize);
    }

    /// <summary>v0.3.1 (v031-regroup): the regroup's line, under the warning, for a few seconds: a click looks at where its bugs run.</summary>
    private void Regroup(PlayContext c, IUi ui)
    {
        _lineShown = false; if (_clock >= _regroupUntil) return; var words = BugUi.Word("say.regroup", "A household joins another"); var wide = (ui is Ui u ? u.Measure(words, 15) : words.Length * 7.6f) + 28;
        _lineAt = new Vector2(ui.Size.X / 2 - wide / 2, UiStyle.TopBar + 6 + (_warnShown ? 32 : 0)); _lineSize = new Vector2(wide, 26); _lineShown = true;
        ui.Box(_lineAt, _lineSize, Dark, 4); ui.Box(_lineAt, new Vector2(4, 26), Ui.Glow, 2); c.Labels.Keep(_lineAt, _lineSize); ui.TextAt(_lineAt + new Vector2(wide / 2, 13), words, Ui.Bone, 15, true); ui.Call("bug.regroup", _lineAt, _lineSize);
    }

    private void Plate(PlayContext c, IUi ui, string words, Vector4 ink, float y)
    {
        var w = (ui is Ui u ? u.Measure(words, 15) : words.Length * 7.6f) + 28; var p = new Vector2(ui.Size.X / 2 - w / 2, y); ui.Box(p, new Vector2(w, 26), Dark, 4); c.Labels.Keep(p, new Vector2(w, 26)); ui.TextAt(p + new Vector2(w / 2, 13), words, ink, 15, true);
    }

    private static bool Inside(Vector2 m, Vector2 at, Vector2 size) => m.X >= at.X && m.Y >= at.Y && m.X < at.X + size.X && m.Y < at.Y + size.Y;

    public void Dispose() { if (ReferenceEquals(_now, this)) _now = null; }
}
