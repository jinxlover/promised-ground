using System.Numerics;
using System.Text.Json;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>The panel where the player balances the game while it runs (F1). Every change goes into the battle before its next step; what can't is said, and waits for a new battle.</summary>
public sealed class SettingsPart : IPlayPart
{
    private static readonly Vector4 Dim = new(0.36f, 0.34f, 0.30f, 1), Orange = new(0.90f, 0.28f, 0.05f, 1), Bone = new(0.78f, 0.735f, 0.64f, 1);
    // What the player left open stays so from one battle to the next.
    private static bool _open, _quick = true, _more, _counting; private static int _tab; private static string _find = "";

    public string Name => "Balance";
    public int Order => 50;
    public IReadOnlyList<(string Key, string What)> Keys => [("F1", "change the game's numbers while it runs"), ("F2, held", "see the game's own numbers act for a moment")];
    public bool Open { get => _open; set => _open = value; }
    public SettingsState State { get; }
    public SettingsCounts Counts { get; } = new();
    /// <summary>The player holds the key that shows the game's own numbers.</summary>
    public bool Comparing { get; private set; }
    /// <summary>How many changes need a new battle.</summary>
    public int Waiting { get; private set; }

    private sealed record Row(BattleNumber Number, string Label, string Tip, string Format);
    private enum Asking { Nothing, Save, Load, ResetAll }
    private readonly IChanging? _battle; private readonly Dictionary<string, float> _begun = []; private readonly Row[] _rows; private readonly Dictionary<string, string[]> _moves = []; private readonly string[] _tabs;
    private int _acted = -1, _kept, _mine; private bool _actedOwn; private float _sinceChange, _saidFor; private string _summary = "", _name = "", _note = "", _said = "", _handleOpen = ""; private bool _bad; private Asking _asking; private List<(string Path, string Name, string Date, string Note)> _files = [];

    public SettingsPart(PlayContext c)
    {
        State = new SettingsState(); State.LoadLast(); var n = State.Numbers; _tabs = [.. n.Tabs]; _battle = c.Battle as IChanging ?? c.Live?.Sim as IChanging;
        // The size of this battle is what was asked for, wherever that was. The other numbers it began with are in its folder.
        var begun = State.Version; if (State[Bugs] != c.Setup.Bugs) { State.Set(Bugs, Bugs.Own); if (n.Handles.FirstOrDefault(h => h.Id == "bugs") is { } h) State.Set(h, c.Setup.Bugs / Bugs.Own); if (State[Bugs] != c.Setup.Bugs) State.Set(Bugs, c.Setup.Bugs); } if (State[Men] != c.Setup.Men) State.Set(Men, c.Setup.Men); _kept = State.Version; if (begun != _kept) Remember();
        if (c.Setup.Data is { } folder) try { foreach (var (k, v) in n.Read(folder)) _begun[k] = v; } catch (Exception e) when (e is IOException or JsonException) { } _begun[Bugs.Key] = State[Bugs]; _begun[Men.Key] = State[Men];
        _rows = [.. n.All.Select(x => new Row(x, (x.Percent ? x.Name + " (%)" : x.Name) + x.Acts switch { Acts.New => " *", Acts.Next => " +", _ => "" }, (x.Name + "\n" + x.Means + x.Acts switch { Acts.New => "\n* Needs a new battle.", Acts.Next => "\n+ Felt when he next loads.", _ => "\nFelt at once." }).Replace("\n\n", "\n"), FormatOf(x.Step * x.Shown)))]; Act();
    }

    private BattleNumber Bugs => State.Numbers.Find("battle.bugs")!;
    private BattleNumber Men => State.Numbers.Find("battle.men")!;
    private static string FormatOf(float step) => step > 0.99f ? "0" : step > 0.099f ? "0.#" : step > 0.0099f ? "0.##" : step > 0.00099f ? "0.###" : "0.####";
    private float Begun(BattleNumber n) => _begun.GetValueOrDefault(n.Key, n.Own);

    public void Update(PlayContext c, PlayInput input)
    {
        if (input.Take("F1")) _open = !_open; input.Take("F2"); Comparing = input.Held.Contains("F2") && _mine > 0; if (_acted != State.Version || _actedOwn != Comparing) Act();
        if (_kept != State.Version) { _kept = State.Version; _sinceChange = 0.001f; } else if (_sinceChange > 0 && (_sinceChange += input.Dt) > 0.6f) Remember(); if (_saidFor > 0) _saidFor -= input.Dt;
    }

    /// <summary>Gives the running battle its numbers. Those that need a new battle stay as this one began, so nothing half happens.</summary>
    private void Act()
    {
        _acted = State.Version; _actedOwn = Comparing; Waiting = 0; var use = new Dictionary<string, float>(); foreach (var n in State.Numbers.All) { var fresh = n.Acts == Acts.New; var v = fresh ? Begun(n) : Comparing ? n.Own : State[n]; if (v != n.Own) use[n.Key] = v; if (fresh && State[n] != Begun(n)) Waiting++; }
        _battle?.Change(State.Numbers.Make(use)); _moves.Clear(); var many = _mine = State.Changed.Keys.Count(k => !k.StartsWith("battle.")); _summary = many == 0 ? "Everything is the game's own." : many == 1 ? "1 number is yours. Hold F2 to see the game's own." : $"{many} numbers are yours. Hold F2 to see the game's own.";
    }

    private void Remember() { _sinceChange = 0; if (State.SaveLast() is { } e) Say(e, true); }
    private void Say(string words, bool bad = false) { _said = words; _bad = bad; _saidFor = 6; }

    private void Again(PlayContext c)
    {
        Remember(); try { c.Begin(c.Setup with { Bugs = (int)State[Bugs], Men = (int)State[Men], Data = State.MakeBattleFiles() }); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Say("The battle files could not be written: " + e.Message, true); }
    }

    public void OnTick(PlayContext c) => Counts.Tick(c.Battle);

    public void Draw(PlayContext c, IUi ui)
    {
        if (Comparing) ui.TextAt(new Vector2(ui.Size.X / 2, 100), "THE GAME'S OWN NUMBERS (let go of F2 for yours)", Orange, 18, middle: true); if (!_open) return;
        var wide = MathF.Min(600, ui.Size.X - 16); if (ui.Panel("settings", "Balance (F1)", new Vector2(ui.Size.X - wide - 8, 52), new Vector2(wide, ui.Size.Y - 112))) Body(c, ui); ui.EndPanel(); if (_counting) Tell(c, ui);
    }

    private void Body(PlayContext c, IUi ui)
    {
        var s = State; ui.Text(_summary, _mine == 0 ? Dim : Orange, 14);
        if (ui.Button("Start again with these")) Again(c); ui.SameLine(); ui.Text(Waiting == 0 ? "The same battle from the beginning." : Waiting == 1 ? "1 change waits for this." : $"{Waiting} changes wait for this.", Waiting == 0 ? Dim : Orange, 14);
        if (ui.Button("Save as...")) _asking = _asking == Asking.Save ? Asking.Nothing : Asking.Save; ui.SameLine(); if (ui.Button("Load")) { _asking = _asking == Asking.Load ? Asking.Nothing : Asking.Load; _files = s.List(); } ui.SameLine();
        if (ui.Button("Copy my changes")) { if (SettingsClipboard.Copy(s.Readable())) Say("Copied. Paste it wherever you like."); else Say("Windows wouldn't give up the clipboard. Try again.", true); } ui.SameLine(); if (ui.Button("Reset all")) _asking = Asking.ResetAll;
        switch (_asking)
        {
            case Asking.Save:
                ui.Text("Name", Dim, 14); ui.TextBox("save name", ref _name, 300); ui.Text("A note to yourself, if you like", Dim, 14); ui.TextBox("save note", ref _note);
                if (ui.Button("Save")) { if (s.Save(_name, _note) is { } e) Say(e, true); else { Say($"Saved as {_name.Trim()}."); _asking = Asking.Nothing; } } ui.SameLine(); if (ui.Button("Not now")) _asking = Asking.Nothing; break;
            case Asking.Load:
                if (_files.Count == 0) ui.Text("Nothing is saved yet.", Dim, 14); foreach (var (path, name, date, note) in _files) { if (ui.Button(name)) { if (s.Load(path) is { } e) Say(e, true); else { (_name, _note) = (name, note); Say($"{name} is in use."); _asking = Asking.Nothing; } } ui.SameLine(); ui.Text(note == "" ? date : $"{date}  {note}", Dim, 14); }
                if (ui.Button("Not now")) _asking = Asking.Nothing; break;
            case Asking.ResetAll:
                ui.Text("Everything back to the game's own? What you saved stays saved.", Orange, 14); if (ui.Button("Yes, reset all")) { s.Reset(); _asking = Asking.Nothing; } ui.SameLine(); if (ui.Button("No")) _asking = Asking.Nothing; break;
        }
        ui.Text(_saidFor > 0 ? _said : " ", _bad ? Orange : Bone, 14); ui.Toggle("Quick changes", ref _quick); ui.SameLine(); ui.Toggle("More", ref _more); ui.SameLine(); ui.Toggle("Counts", ref _counting);
        if (_quick) foreach (var h in s.Numbers.Handles)
        {
            if (ui.Button(_handleOpen == h.Id ? "-" : "+", 24)) _handleOpen = _handleOpen == h.Id ? "" : h.Id; ui.SameLine(); var v = MathF.Round(s[h] * 100);
            if (ui.SliderOwn("handle " + h.Id, h.Name + " (%)", ref v, 100, h.Least * 100, h.Most * 100, "0", h.Means + "\nThe + shows every number it moves.")) s.Set(h, v / 100); if (_handleOpen == h.Id) foreach (var line in Moves(h)) ui.Text(line, Dim, 14);
        }
        ui.Space(6); ui.Text("Find", Dim, 14); ui.SameLine(); ui.TextBox("find", ref _find, 260); if (_find != "") { ui.SameLine(); if (ui.Button("Clear")) _find = ""; }
        if (_find.Trim() is { Length: > 0 } words) { List(ui, Found(words), true); return; }
        ui.Tabs("tabs", ref _tab, _tabs); _tab = Math.Clamp(_tab, 0, _tabs.Length - 1); if (ui.Button("Reset this tab")) s.Reset(_tabs[_tab]); ui.SameLine(); ui.Text("* needs a new battle    + felt at the next reload", Dim, 14);
        List(ui, _rows.Where(r => r.Number.Tab == _tabs[_tab] && (_more || !r.Number.More || s[r.Number] != r.Number.Own)), false);
    }

    private IEnumerable<Row> Found(string words)
    {
        var all = words.Split(' ', StringSplitOptions.RemoveEmptyEntries); return _rows.Where(r => all.All(w => r.Number.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || r.Number.Group.Contains(w, StringComparison.OrdinalIgnoreCase) || r.Number.Means.Contains(w, StringComparison.OrdinalIgnoreCase) || r.Number.Tab.Contains(w, StringComparison.OrdinalIgnoreCase) || r.Number.Key.Contains(w, StringComparison.OrdinalIgnoreCase))).OrderBy(r => all.All(w => r.Number.Name.Contains(w, StringComparison.OrdinalIgnoreCase)) ? 0 : 1);
    }

    private void List(IUi ui, IEnumerable<Row> rows, bool tabs)
    {
        var group = ""; foreach (var r in rows)
        {
            var n = r.Number; var head = tabs ? n.Tab + ": " + n.Group : n.Group; if (head != group) { group = head; ui.Space(6); ui.Text(head, Bone, 17); }
            var v = State[n] * n.Shown; if (ui.SliderOwn(n.Key, r.Label, ref v, n.Own * n.Shown, n.Least * n.Shown, n.Most * n.Shown, r.Format, r.Tip)) State.Set(n, v / n.Shown);
        }
        if (group == "") ui.Text("Nothing is called that.", Dim, 14);
    }

    private string[] Moves(BattleHandle h)
    {
        if (_moves.TryGetValue(h.Id, out var l)) return l; return _moves[h.Id] = [.. h.Moves.Select(m => $"    {m.Number.Name}: {m.Number.Text(m.Number.Own)}{(State[m.Number] == m.Number.Own ? "" : " -> " + m.Number.Text(State[m.Number]))}")];
    }

    private void Tell(PlayContext c, IUi ui)
    {
        if (ui.Panel("settings counts", "This battle so far", new Vector2(8, 52), new Vector2(330, 0)))
        {
            var k = Counts; ui.Text(FormattableString.Invariant($"{c.Time / 60:0.0} minutes")); ui.Text($"Shells used: {k.Shells} howitzer, {k.Bombs} mortar"); ui.Space(6); ui.Text("Bugs killed by", Dim, 14); for (var i = 0; i < k.Bugs.Length; i++) if (k.Bugs[i] > 0) ui.Text($"{SettingsCounts.Names[i]}: {k.Bugs[i]}", null, 14);
            ui.Space(6); ui.Text("People killed by", Dim, 14); for (var i = 0; i < k.Men.Length; i++) if (k.Men[i] > 0) ui.Text($"{(i < (int)SettingsCounts.Cause.Bursting ? "Own " + SettingsCounts.Names[i].ToLowerInvariant() : SettingsCounts.Names[i])}: {k.Men[i]}", null, 14);
            ui.Space(6); ui.Text("Lost", Dim, 14); for (var i = 0; i < k.Lost.Length; i++) if (k.Lost[i] > 0) { var many = State.Numbers.Called(c.Battle.Kinds[i].Name); ui.Text($"{(many == "" ? c.Battle.Kinds[i].Name : char.ToUpperInvariant(many[0]) + many[1..])}: {k.Lost[i]}", null, 14); }
        }
        ui.EndPanel();
    }

    public void Dispose() { if (_sinceChange > 0 || _kept != State.Version) Remember(); }
}
