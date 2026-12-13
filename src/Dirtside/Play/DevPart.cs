using System.Diagnostics;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// The developer panel (F12): cheats, tools for the mouse, looking inside the battle, its last decisions, where the time goes, and problem reports. Whatever changes the battle goes
/// through <see cref="ICheatable.Do"/>. What it shows on the ground is in DevDraw.cs.
/// </summary>
public sealed partial class DevPart : IPlayPart
{
    private enum Tool { None, Put, Burst, Kill, Hurt, Heal, Bring, Airfield /* v0.3.10 (v0310-hand) */ }
    private static readonly Vector4 Orange = Ui.Glow, Bone = Ui.Bone, Dim = new(0.50f, 0.47f, 0.42f, 1);
    private static readonly (CheatKind Kind, string Name)[] Switches =
    [
        (CheatKind.OursLive, "Our side can't die"), (CheatKind.TheirsLive, "Their side can't die"), (CheatKind.OneHit, "One hit kills"), (CheatKind.EndlessAmmo, "Nobody runs out of ammunition"), (CheatKind.NoReload, "No reload"), (CheatKind.NoPanic, "Nobody panics"), (CheatKind.NoStun, "Nobody is stunned or pinned"),
        (CheatKind.ArtilleryNow, "Artillery at once, without limit"), (CheatKind.FreezeBugs, "Freeze the bugs"), (CheatKind.FreezeOurs, "Freeze our side"), (CheatKind.CommandBugs, "Command the bugs too"),
    ];
    private static readonly float[] Sizes = [0.5f, 7, 50, 400]; private static readonly string[] SizeNames = ["Small", "A shell", "Big", "Enormous"]; private static readonly int[] Counts = [1, 10, 100]; private static readonly (string Name, float Speed)[] Speeds = [("1/10", 0.1f), ("1/4", 0.25f), ("1/2", 0.5f), ("1x", 1), ("2x", 2), ("4x", 4), ("8x", 8)];
    // What the player left open stays so from one battle to the next.
    private static bool _open; private static int _tab; private static bool _onlyKnown; private static readonly bool[] _more = new bool[Enum.GetValues<Area>().Length];
    private static int _what, _count = 1, _size = 1; private static float _radius = 10;

    private readonly BattleSim? _sim; private readonly DevFeed? _feed; private readonly List<string> _tell = []; private Tool _tool; private Vector2? _at; private string _said = ""; private float _saidFor; private int _body = -1; private bool _follow, _showReport; private ProblemReport? _report; private double _looked; private string[] _parts = []; private string _sound = "", _on = ""; private string _find = ""; private bool _ours = true, _theirs = true, _events = true, _single = true; private readonly double[] _clock = new double[5], _clockWas = new double[5]; private long _clockTick; private string _rules = "";

    public string Name => "Developer";
    /// <summary>Before the hands: while a tool is in hand, clicks on the ground are the tool's.</summary>
    public int Order => 40;
    public bool Open { get => _open; set => _open = value; }
    public int Tab { get => _tab; set => _tab = value; }
    public DevFeed? Feed => _feed;

    /// <summary>v0.3.9: a spectate battle: nothing here may change it, so no Cheats tab, no tools, and everything is seen.</summary>
    private readonly bool _watch;
    public DevPart(PlayContext c) { _watch = c.Setup.Spectate; _sim = c.Battle as BattleSim; if (_sim is null) return; _feed = new DevFeed(_sim); _sim.OnlyKnown = _onlyKnown && !_watch; _report = c.Watch.Report; for (var i = 0; i < _more.Length; i++) _more[i] = GameLog.On((Area)i); }

    private void Say(string words) { _said = words; _saidFor = 5; }

    // ---- The hands

    public void Update(PlayContext c, PlayInput input)
    {
        _cursor = input.Mouse;         if (!input.Ctrl && input.Take("F12")) { _open = !_open; if (!_open) _tool = Tool.None; } if (_sim is null) return; if (_saidFor > 0) _saidFor -= input.Dt; if (c.Watch.Report != _report) { _report = c.Watch.Report; _showReport = true; }
        _at = input.OverPanel ? null : c.Ground(input.Mouse); Point(c, input);
        if (_tool != Tool.None)
        {
            if (input.RightPressed || input.Take("Escape")) { _tool = Tool.None; input.RightPressed = false; } else if (input.LeftPressed && _at is { } at) { Use(c, at); input.LeftPressed = input.LeftReleased = false; }
        }
        else if (_open && _tab == 1 && _pick && input.LeftPressed && !input.OverPanel) { _body = c.Pick(input.Mouse, 18); input.LeftPressed = input.LeftReleased = false; }
        if (_follow && (input.Held.Contains("W") || input.Held.Contains("A") || input.Held.Contains("S") || input.Held.Contains("D") || input.MiddleDown && input.Alt)) _follow = false; if (_follow && _body >= 0) { var d = Vector2.Zero; var found = false; foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == _body) { d = new Vector2((float)b.X - b.Velocity.X * (1 - c.Live.Blend) / ISimView.TicksPerSecond, (float)b.Z - b.Velocity.Y * (1 - c.Live.Blend) / ISimView.TicksPerSecond); found = true; break; } if (found) c.Camera.Focus = c.Camera.Focus with { X = (float)(d.X - c.Live.OriginX), Z = (float)(d.Y - c.Live.OriginZ) }; else _follow = false; }
    }

    /// <summary>Something for the rules. While the battle stands still it goes on by one tick, so that one sees what was done.</summary>
    private void Do(PlayContext c, in Cheat cheat) { Say(_sim!.Do(cheat)); if (c.Speed == 0) c.Watch.Steps = Math.Max(c.Watch.Steps, 1); }

    private void Use(PlayContext c, Vector2 at)
    {
        switch (_tool)
        {
            case Tool.Put: if (Headroom.Refuse(Counts[_count]) is { } no) Say(no); else Do(c, new Cheat(CheatKind.Put, _what, Counts[_count], at.X, at.Y)); break;
            case Tool.Airfield: Do(c, new Cheat(CheatKind.Airfield, X: at.X, Z: at.Y)); break;
            case Tool.Burst: Do(c, new Cheat(CheatKind.Burst, X: at.X, Z: at.Y, Size: Sizes[_size])); break;
            case Tool.Kill or Tool.Hurt or Tool.Heal: Do(c, new Cheat(_tool == Tool.Kill ? CheatKind.Kill : _tool == Tool.Hurt ? CheatKind.Hurt : CheatKind.Heal, X: at.X, Z: at.Y, Size: _radius)); break;
            case Tool.Bring:
                if (c.Chosen.Count == 0) { Say("Select some groups first, then use this"); break; } var n = 0; var wide = (int)MathF.Ceiling(MathF.Sqrt(c.Chosen.Count)); foreach (var g in c.Chosen.ToArray()) { Do(c, new Cheat(CheatKind.Bring, g, 0, at.X + (n / wide - (wide - 1) / 2f) * 18, at.Y + (n % wide - (wide - 1) / 2f) * 18)); n++; } break;
        }
    }

    public void OnTick(PlayContext c) => _feed?.Tick();

    // ---- The panel

    public void Draw(PlayContext c, IUi ui)
    {
        if (_sim is null) return; if (Environment.TickCount64 / 1000.0 is var now && now - _looked > 3) { _looked = now; _feed!.Look(c.Watch); }
        _on = ""; foreach (var (k, name) in Switches) if (_sim.On(k)) _on += (_on == "" ? "" : ", ") + name.ToLowerInvariant(); if (_onlyKnown && !_watch) _on += (_on == "" ? "" : ", ") + "only what our side sees"; if (_on != "" && !_watch) { var line = "CHEATS: " + _on; var w = ((Ui)ui).Measure(line, 14) + 20; var at = new Vector2((ui.Size.X - w) / 2, UiStyle.NoticeY + 30); ui.Box(at, new Vector2(w, 24), UiStyle.Glass, UiStyle.Round); ui.TextAt(new Vector2(ui.Size.X / 2, at.Y + 12), line, Orange, 14, middle: true); c.Labels.Keep(at, new Vector2(w, 24)); }
        Think(c, ui); if (_open) Ground(c, ui); if (_tool != Tool.None) Held(ui); if (_showReport) Report(c, ui); if (!_open) return;
        /* in a war it ends above the order buttons and the small map at the bottom left, and scrolls */ if (ui.Panel("developer", "Developer (F12)", new Vector2(8, UiStyle.PanelsY), new Vector2(MathF.Min(540, ui.Size.X - 16), c.War is not null && !_watch ? MathF.Max(280, ui.Size.Y - 524) : ui.Size.Y - 160)))
        {
            ui.Toggle("Thoughts: point at a unit to read what it is thinking", ref _think); ui.Space(4); ui.Call("dev.tabs");
            if (_watch) { var t = Math.Max(_tab, 1) - 1; ui.Tabs("developer tabs", ref t, "Look inside", "What happened", "Speed", "Problem", "The Hive thinks"); _tab = t + 1; }
            else ui.Tabs("developer tabs", ref _tab, "Cheats", "Look inside", "What happened", "Speed", "Problem", "The Hive thinks"); ui.Space(4); ui.Text(_saidFor > 0 ? _said : " ", Orange, 15); // its line is always there, so that nothing moves away under the mouse
            switch (_tab) { case 0: Cheats(c, ui); break; case 1: Inside(c, ui); break; case 2: Happened(c, ui); break; case 3: Speed(c, ui); break; case 5: Thoughts(c, ui); break; default: Problem(c, ui); break; }
        }
        ui.EndPanel(); if (_tab == 3) Graph(c, ui);
    }

    private void Cheats(PlayContext c, IUi ui)
    {
        var s = _sim!; ui.Text(_on == "" ? "No cheats are on." : "The orange ones are on.", _on == "" ? Dim : Orange, 14); ui.SameLine(); if (ui.Button("All cheats off")) { Do(c, new Cheat(CheatKind.AllOff)); _onlyKnown = s.OnlyKnown = s.ShowAll = false; }
        for (var i = 0; i < Switches.Length; i++) { var (k, name) = Switches[i]; var on = s.On(k); if (ui.Cheat(name, ref on)) Do(c, new Cheat(k, on ? 1 : 0)); if (k == CheatKind.FreezeOurs) { var all = s.On(CheatKind.FreezeBugs) && s.On(CheatKind.FreezeOurs); ui.SameLine(); if (ui.Cheat("Freeze everybody", ref all)) { Do(c, new Cheat(CheatKind.FreezeBugs, all ? 1 : 0)); Do(c, new Cheat(CheatKind.FreezeOurs, all ? 1 : 0)); } } else if (i is 0 or 2 or 5 or 8) ui.SameLine(); }
        if (c.War is not null) { var all = s.ShowAll; if (ui.Cheat("Show all of the planet and every bug", ref all)) { s.ShowAll = all; if (c.Speed == 0) c.Watch.Steps = 1; } } else if (ui.Cheat("Show only what our side sees", ref _onlyKnown)) { s.OnlyKnown = _onlyKnown; if (c.Speed == 0) c.Watch.Steps = 1; }
        ui.Space(); ui.Text("Tools: choose one, then click on the ground. Right click or Esc puts it away.", Bone, 15);
        Pick(ui, "Put somebody here", Tool.Put); ui.SameLine(); Pick(ui, "Explosion here", Tool.Burst); ui.SameLine(); Pick(ui, "Move groups here", Tool.Bring); Pick(ui, "Kill", Tool.Kill); ui.SameLine(); Pick(ui, "Hurt", Tool.Hurt); ui.SameLine(); Pick(ui, "Heal", Tool.Heal); ui.SameLine(); if (ui.Button("Clear the dead")) Do(c, new Cheat(CheatKind.ClearDead));
        if (_tool == Tool.Put)
        {
            var wide = 0; for (var i = 0; i < s.Puttable.Count; i++) { if (wide++ % 4 != 0) ui.SameLine(); if (i == 7) wide = 1; var (name, _, side) = s.Puttable[i]; if (Lit(ui, name, _what == i)) _what = i; if (i == 6) wide = 0; }
            ui.Text("How many", Dim, 14); for (var i = 0; i < Counts.Length; i++) { ui.SameLine(); if (Lit(ui, Counts[i].ToString(), _count == i)) _count = i; } ui.SameLine(); ui.Text($"Room for {s.Room(Side.Bugs)} bugs, {s.Room(Side.Humans)} people", Dim, 14);
        }
        else if (_tool == Tool.Burst) { ui.Text("How big", Dim, 14); for (var i = 0; i < Sizes.Length; i++) { ui.SameLine(); if (Lit(ui, SizeNames[i], _size == i)) _size = i; } ui.SameLine(); ui.Text(FormattableString.Invariant($"{Sizes[_size]:0.#} kg"), Dim, 14); }
        else if (_tool is Tool.Kill or Tool.Hurt or Tool.Heal) ui.Slider("tool radius", "Circle, metres", ref _radius, 1, 100, "0");
        ui.Space(); ui.Text("Time", Bone, 15); if (ui.Button("One tick")) { c.Speed = 0; c.Watch.Steps++; } foreach (var (name, v) in Speeds) { ui.SameLine(); if (Lit(ui, name, MathF.Abs(c.Speed - v) < 0.001f)) c.Speed = v; }
        if (c.War is not null && s.Teachable.Count > 0) { ui.Space(); ui.Text("Teach the hive (what it would learn from its losses)", Bone, 15); for (var i = 0; i < s.Teachable.Count; i++) { if (i % 4 != 0) ui.SameLine(); if (ui.Button("Teach the hive: " + s.Teachable[i])) Do(c, new Cheat(CheatKind.Teach, i)); } }
        if (c.War is not null) { ui.Space(); ui.Text("Ages", Bone, 15); if (ui.Button("Next age now")) Do(c, new Cheat(CheatKind.AgeUp)); ui.SameLine(); if (ui.Button("The Hive grows now")) Do(c, new Cheat(CheatKind.HiveGrows)); } // v0.3.3 (v033-ages)
        if (c.War is not null) { ui.Space(); ui.Text("Aircraft (click where the airstrip begins, near the base)", Bone, 15); Pick(ui, "Airstrip, hangars and aircraft here", Tool.Airfield); } // v0.3.10 (v0310-hand)
        ui.Space(); ui.Text("The battle", Bone, 15); if (ui.Button("End it: won")) Do(c, new Cheat(CheatKind.Win)); ui.SameLine(); if (ui.Button("End it: lost")) Do(c, new Cheat(CheatKind.Lose)); ui.SameLine(); if (ui.Button($"Start again (number {c.Setup.Seed})")) c.Begin(c.Setup);
    }

    private void Pick(IUi ui, string words, Tool t) { if (Lit(ui, words, _tool == t)) _tool = _tool == t ? Tool.None : t; }
    private static bool Lit(IUi ui, string words, bool on) => ui is Ui u ? u.Button(words, 0, on) : ui.Button(on ? "[" + words + "]" : words);

    private void Held(IUi ui)
    {
        if (_at is not { } at) return; var (r, words) = _tool switch { Tool.Put => (2f, $"{Counts[_count]} x {_sim!.Puttable[_what].Name}"), Tool.Burst => (2.3f * MathF.Cbrt(Sizes[_size]), SizeNames[_size]), Tool.Bring => (4f, "Move them here"), Tool.Airfield => (12f, "Airstrip from here"), _ => (_radius, _tool.ToString()) };
        ui.Ring(at, r, Orange, 2.5f); if (_tool == Tool.Burst) ui.Ring(at, 7.2f * MathF.Cbrt(Sizes[_size]), Orange with { W = 0.35f }, 1.5f); ui.Word(at, 2, words, Orange, 15); if (!_open && _saidFor > 0) ui.Word(at, 4, _said, Orange, 15);
    }

    // ---- What happened

    private readonly Thought[] _thoughts = new Thought[64];
    /// <summary>What the Hive is about, in plain words with places, newest first (IWar.CopyThoughts). It tells what our side can't know: for the developer only. A click goes there.</summary>
    private void Thoughts(PlayContext c, IUi ui)
    {
        if (c.War is not { } war) { ui.Text("Only in a war.", Dim, 14); return; } var n = war.CopyThoughts(_thoughts); if (n == 0) { ui.Text("It has thought nothing yet.", Dim, 14); return; }
        for (var i = 0; i < n && i < 30; i++)
        {
            var t = _thoughts[i]; var ago = (war.Tick - t.Tick) / ISimView.TicksPerSecond; var words = $"{(ago < 90 ? $"{ago} s" : $"{ago / 60} min")} ago: {t.Words}"; ui.Text(words, Bone, 14); if ((t.X != 0 || t.Z != 0) && ui.Button("Look there", 100)) c.Go(new System.Numerics.Vector2(t.X, t.Z), Math.Clamp(c.Camera.ViewWidthMetres, 120, 600));
        }
    }

    private void Happened(PlayContext c, IUi ui)
    {
        var f = _feed!; ui.Toggle("Ours", ref _ours); ui.SameLine(); ui.Toggle("Theirs", ref _theirs); ui.SameLine(); ui.Toggle("Single bodies too", ref _single); ui.SameLine(); ui.Toggle("Bursts and deaths", ref _events); ui.Text("Only with", Dim, 14); ui.SameLine(); ui.TextBox("feed find", ref _find, 260); if (_find != "") { ui.SameLine(); if (ui.Button("Clear")) _find = ""; }
        var shown = 0; for (var i = 0; i < f.Kept && shown < 26; i++)
        {
            ref readonly var e = ref f.Back(i); if (e.Event ? !_events : !(e.D.Side == Side.Humans ? _ours : _theirs) || !_single && !e.D.Group) continue; var w = f.Words(e); if (_find != "" && !w.Contains(_find, StringComparison.OrdinalIgnoreCase)) continue; shown++; ui.Text(FormattableString.Invariant($"{e.Tick / 20.0:0.0}  {w}"), e.Event ? Dim : e.D.Side == Side.Humans ? Bone : new Vector4(0.75f, 0.45f, 0.30f, 1), 13);
        }
        if (shown == 0) ui.Text("Nothing like that yet.", Dim, 14); ui.Space(); ui.Text("Write everything into the log about", Bone, 15); for (var i = 1; i < _more.Length; i++) { if ((i - 1) % 4 != 0) ui.SameLine(); ref var on = ref _more[i]; on = GameLog.On((Area)i); if (ui.Toggle(((Area)i).ToString(), ref on)) { GameLog.More = on ? GameLog.More | 1 << i : GameLog.More & ~(1 << i); GameLog.Say(Area.Game, $"The log says {(on ? "everything" : "the usual")} about {((Area)i).ToString().ToLowerInvariant()}"); } }
        ui.Text(GameLog.Path == "" ? "There is no log." : Homes.Shown(GameLog.Path), Dim, 13); if (GameLog.Path != "" && ui.Button("Show the log's folder")) Show(GameLog.Path);
    }

    private static void Show(string file) { try { GameLog.Settle(); Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"")); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { GameLog.Say(Area.Files, "WRONG: the folder couldn't be shown: " + e.Message); } }

    // ---- Speed

    private double _partsAt;
    private void Speed(PlayContext c, IUi ui)
    {
        var w = c.Watch; if (Environment.TickCount64 / 1000.0 is var now && now - _partsAt > 0.5)
        {
            _partsAt = now; _parts = [.. w.Parts().Select(p => $"{p.Name}: {p.Line}")]; _sound = w.Sound(); _sim!.CopyClock(_clock); var t = Math.Max(1, _sim.Tick - _clockTick); if (_sim.Tick > _clockTick) _rules = FormattableString.Invariant($"Rules: {(_clock.Sum() - _clockWas.Sum()) / t:0.0} ms a tick of 50 (everybody's places {(_clock[0] - _clockWas[0]) / t:0.0}, groups thinking {(_clock[1] - _clockWas[1]) / t:0.0}, bodies {(_clock[2] - _clockWas[2]) / t:0.0}, what they did {(_clock[3] - _clockWas[3]) / t:0.0}, the view {(_clock[4] - _clockWas[4]) / t:0.0})"); _clock.CopyTo(_clockWas, 0); _clockTick = _sim.Tick;
        }
        var n = w.Count; if (n == 0) return; var sum = 0.0; for (var i = 0; i < n; i++) sum += w.Frame(i).Ms; ui.Text(FormattableString.Invariant($"{sum / n:0.0} ms a frame, {1000 * n / sum:0} a second")); ui.Text("The worst of the last frames", Dim, 14);
        foreach (var f in Enumerable.Range(0, n).Select(w.Frame).OrderByDescending(f => f.Ms).Take(5)) ui.Text(FormattableString.Invariant($"{f.Ms:0.0} ms: {f.Part} took {f.PartMs:0.0}, usually {f.Usual:0.0}"), null, 14);
        ui.Space(4); ui.Text(_rules, null, 14); var s = _sim!; ui.Text($"{s.Bodies.Length} bodies of {s.Capacity} places ({Crowd.CrowdPart.Current?.InView ?? 0} in the picture), {s.FlyingNow} shells in the air, {s.SmokeNow} smoke clouds, {Effects.EffectsPart.Current?.Given.Particles ?? 0} particles, {Effects.EffectsPart.Current?.VolumesNow ?? 0} marched clouds", null, 14);
        ui.Text($"Memory: {Environment.WorkingSet >> 20} MB in all, {GC.GetTotalMemory(false) >> 20} MB of it the game's own things, tidied {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)} times", null, 14);
        ui.Space(4); ui.Text("The card, milliseconds", Dim, 14); var card = w.Card(); ui.Text(FormattableString.Invariant($"{card.Sum(p => p.Ms):0.0} in all: {string.Join(", ", card.Where(p => p.Ms >= 0.05).OrderByDescending(p => p.Ms).Select(p => FormattableString.Invariant($"{p.Name} {p.Ms:0.0}")))}"), null, 14);
        ui.Text("The processor, milliseconds a frame", Dim, 14); ui.Text(string.Join(", ", w.Usual().Where(p => p.Ms >= 0.05).OrderByDescending(p => p.Ms).Select(p => FormattableString.Invariant($"{p.Name} {p.Ms:0.0}"))), null, 14); ui.Space(4); foreach (var l in _parts) ui.Text(l, Dim, 13); ui.Text("sound: " + _sound, Dim, 13);
    }

    /// <summary>One bar a frame. Lines at 60 and 30 a second.</summary>
    private static void Graph(PlayContext c, IUi ui)
    {
        const float high = 110, full = 50; var w = c.Watch; var at = new Vector2(MathF.Min(566, ui.Size.X * 0.4f), 140); const float bar = 2; ui.Box(at - new Vector2(6, 4), new Vector2(PlayWatch.Frames * bar + 12, high + 8), new Vector4(0.0045f, 0.0045f, 0.005f, 0.85f), 4);
        for (var i = 0; i < w.Count; i++) { var ms = (float)w.Frame(i).Ms; var h = MathF.Min(high, ms / full * high); ui.Box(at + new Vector2((PlayWatch.Frames - 1 - i) * bar, high - h), new Vector2(bar, h), ms > 34 ? new Vector4(0.9f, 0.05f, 0.02f, 1) : ms > 17.5f ? Orange : new Vector4(0.25f, 0.42f, 0.22f, 1)); }
        foreach (var (ms, words) in (ReadOnlySpan<(float, string)>)[(16.7f, "60 a second"), (33.3f, "30")]) { var y = at.Y + high - ms / full * high; ui.Box(new Vector2(at.X, y), new Vector2(PlayWatch.Frames * bar, 1), Bone with { W = 0.4f }); ui.TextAt(new Vector2(at.X + 4, y - 16), words, Bone with { W = 0.7f }, 12); }
    }

    // ---- Problems

    private const string Tell = "To tell us, send this file to whoever gave you the game, or press \"Copy a short description\" and paste that to them. Say what you were doing.";
    private bool _copied;
    private void Copy(IUi ui) { if (ui.Button(_copied ? "Copied" : "Copy a short description")) _copied = SettingsClipboard.Copy(ProblemReport.Short(null)); }
    private void Problem(PlayContext c, IUi ui)
    {
        ui.Text("When something goes wrong, press this (or Ctrl+F12 at any time). It makes one file with the log, a picture, your changed numbers and a recording of the whole battle, so that we can see exactly what you saw."); ui.Text("The game sends nothing by itself. The file stays on this PC. Your name, the PC's name and your folders are not in it."); ui.Text(Tell, Dim, 14); ui.Space();
        if (ui.Button("SAVE A PROBLEM REPORT", 260)) c.Watch.AskReport(); ui.Space(); if (c.Watch.Report is { } r) { ui.Text("The last one", Dim, 14); ui.Text(r.Busy ? "Being saved..." : r.Trouble != "" ? "It could not be saved: " + r.Trouble : Homes.Shown(r.File), r.Trouble != "" ? Orange : Bone, 14); if (r.Saved) { if (ui.Button("Show the file")) Show(r.File); ui.SameLine(); Copy(ui); ui.SameLine(); if (!_showReport && ui.Button("Add words to it")) _showReport = true; } }
        ui.Space(); ui.Text("If the game stops by itself it writes such a file too, and tells you where.", Dim, 14); if (_sim is { } s && c.Watch.Tape is { } t) ui.Text($"This battle: number {c.Setup.Seed}, {c.Setup.Bugs} bugs, {c.Setup.Men} people, tick {s.Tick}, {t.Events.Count} things recorded. Game version {BattleTape.GameVersion}", Dim, 13);
    }

    private void Report(PlayContext c, IUi ui)
    {
        if (_report is not { } r) return; const float wide = 560; if (ui.Panel("problem report", "Problem report", new Vector2((ui.Size.X - wide) / 2, ui.Size.Y * 0.3f), new Vector2(wide, 0)))
        {
            if (r.Trouble != "") ui.Text("It could not be saved: " + r.Trouble, Orange); else if (r.Busy) ui.Text("Saving..."); else { ui.Text("Saved here:"); ui.Text(Homes.Shown(r.File), Orange, 14); ui.Text(Tell, Dim, 14); }
            ui.Space(); ui.Text("What went wrong? Type it here if you like, then press the button."); ui.TextBox("report words", ref r.Words); if (r.Saved && !r.WordsIn) { if (ui.Button("Put my words into the file")) r.AddWords(); ui.SameLine(); } else if (r.Saved && r.Words != "") ui.Text("Your words are in the file.", Dim, 14);
            if (r.Saved) { if (ui.Button("Show the file")) Show(r.File); ui.SameLine(); Copy(ui); ui.SameLine(); } if (ui.Button("Close")) { if (!r.WordsIn) r.AddWords(); if (!r.Busy) _showReport = false; }
        }
        ui.EndPanel();
    }

    public void Dispose() { Reading = false; if (_report is { WordsIn: false } r) r.AddWords(); }
}
