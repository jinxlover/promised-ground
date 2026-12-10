using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>The menu's page for a new war: which planet, how large, what lies in it, and a picture of the one it will be. The planet is made beside the window, again after every change.</summary>
public sealed class NewWar(PlayApp app)
{
    private const int Grid = 200; private static readonly Vector4 Ours = new(0.95f, 0.93f, 0.88f, 1), Theirs = new(0.62f, 0.02f, 0.42f, 1), Dark = new(0.004f, 0.004f, 0.004f, 0.9f);
    private readonly record struct Strip(short X, short Y, short W, Vector4 Colour); private sealed record Made(string Key, PlanetMap? Map, Strip[] Land, OreMark[] Ores, string Trouble); private readonly record struct OreMark(Vector2 At, float Size, Vector4 Colour, bool Known);
    private string _name = app.Settings.Planet; private int _size = app.Settings.War is { } w ? Math.Clamp(Array.FindIndex(Sizes, s => s.Across / 2 == w.Half), 0, Sizes.Length - 1) : 1; private bool _asItComes = app.Settings.War is not { Apart: > 0 }, _all;
    private float _apart = (app.Settings.War?.Apart ?? 0) / 1000, _common = (app.Settings.War?.Common ?? 1) * 100, _rich = (app.Settings.War?.Rich ?? 1) * 100, _pool = (app.Settings.War?.Pool ?? 1) * 100, _stock = (app.Settings.War?.Stock ?? 1) * 100, _bugs = app.Settings.War?.Bugs ?? OwnBugs, _squads = app.Settings.War?.Squads ?? OwnSquads, _bold = -1;
    /// <summary>The Hive's quickness (Build 3, item 4): the only difficulty is how long it takes to decide. v0.3.3 (v033-playtest, H11): it opens at Normal once per run of the game
    /// (an Expert from an earlier sitting no longer comes back) and keeps the player's pick for the rest of the run; Begin always gives the war what the tab shows.</summary>
    private int _quick = 2; private static readonly string[] Quick = ["Recruit", "Easy", "Normal", "Hard", "Expert"]; private static readonly float[] QuickDelay = [10, 5, 2.5f, 0.7f, 0];
    /// <summary>v0.1.2 (maps W2, B3 4): bug colonies at the landing. Each time the page opens it starts at the planet's own count (the owner: the slider starts there) and the war takes the
    /// planet's rules; once moved on this page, it keeps the player's number.</summary>
    private float _colonies = -1; private bool _coloniesTouched;
    /// <summary>v0.2.1: the side the person plays, 0 the humans, 1 the bugs (WarSetup.Player); the other is the computer's. Remembered with the last war.</summary>
    private int _side = app.Settings.War?.Player == Side.Bugs ? 1 : 0;
    private bool BugsPlayed => _side == 1;
    private Task<Made>? _making; private Made? _made; private string _wanted = ""; private double _since; private BattleData? _data; private int _dataOf = -1; private SettingsState? _own;

    private static readonly BattleData.PlanetData Own = BattleData.Load().Planet; private static BattleData.PlanetSize[] Sizes => Own.Sizes; private static readonly string[] Names = [.. Own.Sizes.Select(s => s.Shown)];
    /// <summary>The player's numbers: the balance panel's own list while there is a battle, so neither overwrites the other.</summary>
    private SettingsState State { get { if (app.Parts.OfType<SettingsPart>().FirstOrDefault() is { } p) return p.State; if (_own is null) { _own = new SettingsState(); _own.LoadLast(); } return _own; } }
    /// <summary>The picture on the page is of the planet that is asked for now.</summary>
    public bool Ready => _made is { } m && m.Key == _wanted && m.Map is not null;
    public PlanetMap? Map => _made?.Map;

    /// <summary>Words are a planet too: any text is a number.</summary>
    public static ulong NumberOf(string text) { var s = text.Trim(); if (ulong.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var seed)) return seed; seed = 7; foreach (var c in s) seed = unchecked(seed * 31 + c); return seed; }

    private WarSetup Setup() => new(Sizes[_size].Across / 2, _asItComes ? 0 : MathF.Round(_apart * 1000), (int)_squads, (int)_bugs, _stock / 100, Works: true) { /* v0.1.1 (item 14): every war begins with the starter kit */ Common = _common / 100, Rich = _rich / 100, Pool = _pool / 100, Colonies = _coloniesTouched ? (int)MathF.Round(MathF.Max(0, _colonies)) : -1, Player = BugsPlayed ? Side.Bugs : Side.Humans };

    /// <summary>v0.3.3 (v033-playtest, P1): the row with the side and Begin, under the page, always in sight (at least a row and its padding, or Ui.Panel takes it for a strip).</summary>
    private static float Foot => UiStyle.Row + 2 * UiStyle.Pad + 2;
    /// <summary>v0.3.3 (v033-playtest, P1): the rarely used settings are under "More settings", shut when the game starts and kept as left for the run. A fold, not a switch:
    /// every value reaches the war the same whether it is open or shut.</summary>
    private static bool _more;
    /// <summary>The fold is open (the smoke script reads it).</summary>
    internal static bool MoreOpen => _more;

    public void Draw(Ui ui, Vector2 at)
    {
        var state = State; var bold = state.Numbers.Find("hive.hive.boldness")!; if (_bold < 0) _bold = state[bold] * 100; var delay = state.Numbers.Find(BugsPlayed ? "war.humanAi.delay" : "hive.hive.delay"); /* v0.2.1: the difficulty is the computer side's quickness: the ship's when the person plays the bugs */
        var tall = ui.Size.Y - at.Y - 16; const float wide = 430;
        if (ui.Panel("page new war", "", at, new Vector2(wide, MathF.Max(Foot, tall - Foot - 6)), false)) // v0.3.3 (v033-playtest, P1): Begin's row has its own panel under this one
        {
            ui.Text("New Game", null, 22); ui.Space(4);
            Presets(ui, state, bold); ui.Space(); // v0.3.3 (v033-playtest, H11): Quick battle, Standard, Long war (interface.json newGame.presets)
            ui.Text("Planet (a name or a number)"); ui.TextBox("planet", ref _name, 210); ui.SameLine(); if (ui.Button("Surprise me")) _name = Random.Shared.Next(1, 1000000).ToString(CultureInfo.InvariantCulture); ui.Text("The same name and settings give the same planet.", Ui.Dim, 14); ui.Space();
            ui.Text("Size"); ui.Tabs("size", ref _size, Names); var size = Sizes[_size]; ui.Text($"{size.Across / 1000:0} km across", Ui.Dim, 14); ui.Space(); if (!_asItComes) _apart = Math.Clamp(_apart, size.Near / 1000, size.Far / 1000); // kept inside the size's range with the fold shut too
            var foe = BugsPlayed ? "ship" : "Hive"; /* v0.2.1: the computer side's quickness */ ui.Text(BugsPlayed ? "Ship's quickness (the difficulty)" : "Hive's quickness (the difficulty)"); ui.Call("newwar.quickness"); ui.Tabs("quick", ref _quick, Quick);
            ui.Text(QuickDelay[_quick] <= 0 ? $"The {foe} answers what it sees at once" : FormattableString.Invariant($"The {foe} takes {QuickDelay[_quick]:0.#} s to answer what it sees"), Ui.Dim, 14); ui.Space(); // v0.1.8 (ui, lead's note 1): plain words; the order limits stay on the F1 page
            if (Fold(ui)) _more = !_more;
            if (_more)
            {
                ui.Toggle($"Any distance between {(BugsPlayed ? "the ship" : "us")} and the Hive, {size.Near / 1000:0.#} to {size.Far / 1000:0.#} km", ref _asItComes);
                if (!_asItComes) { ui.Slider("apart", "Distance (km)", ref _apart, size.Near / 1000, size.Far / 1000, "0.0"); } ui.Space();
                // v0.1.8 (ui, lead's note 1): every slider with a usual value has it in the middle, marked, as on the F1 numbers page, so no bar reads as "full" at the game's own number
                ui.Text("In the ground", Ui.Dim, 14); ui.SliderOwn("common", "How many fields (%)", ref _common, 100, 40, 250, "0", "Ore fields across the planet"); ui.SliderOwn("rich", "How rich they are (%)", ref _rich, 100, 20, 500, "0", "Ore in each field"); ui.SliderOwn("pool", "Ore beside each start (%)", ref _pool, 100, 20, 500, "0", "The same for both sides."); ui.Space();
                ui.Text("At the start", Ui.Dim, 14); ui.SliderOwn("stock", BugsPlayed ? "Goods the ship lands with (%)" : "Goods we land with (%)", ref _stock, 100, 0, 1000, "0", "Ore, metal, food and ammunition at the ship"); ui.SliderOwn("squads", "Rifle squads", ref _squads, OwnSquads, 0, 50, "0"); ui.SliderOwn("bugs", "Bugs of the Hive", ref _bugs, OwnBugs, 0, 10000, "0"); Colonies(ui); if (!BugsPlayed) /* v0.2.1: the Hive's own boldness means nothing when the person plays it */ ui.SliderOwn("bold", "How bold the Hive is (%)", ref _bold, bold.Own * 100, 0, 100, "0", "How often and how hard it attacks"); ui.Space();
                Sides(ui, state);
            }
            else if (Changed(state, bold) is { Length: > 0 } changed) ui.Text(changed, Ui.Dim, 14); // v0.3.3 (v033-playtest, P1): a value changed under the shut fold is never a surprise
        }
        ui.EndPanel();
        // v0.3.3 (v033-playtest, P1): the side and Begin on a row of their own at the bottom of the page, always in sight; it follows the page's real bottom (the page shrinks to what it holds).
        var under = ui.HeightOf("page new war"); if (under <= 0) under = MathF.Max(Foot, tall - Foot - 6);
        if (ui.Panel("page new war begin", "", new Vector2(at.X, at.Y + under + 6), new Vector2(wide, Foot), false))
        {
            var say = ui.Reserve(ui.Measure("Play as", UiStyle.TextBody) + 4, UiStyle.Row); ui.TextAt(say.At + new Vector2(0, (UiStyle.Row - UiStyle.TextBody * 1.2f) / 2), "Play as", Ui.Bone, UiStyle.TextBody); // words as wide as they are, so the tabs sit beside them
            ui.SameLine(); ui.Tabs("side", ref _side, "Humans", "Bugs"); ui.SameLine();
            var gap = ui.Room - 160 - 7; if (gap > 0) { ui.Reserve(gap, UiStyle.Row); ui.SameLine(); } // Begin at the row's right end
            ui.Call("newwar.begin"); if (ui.Button("Begin", 160)) Begin(state, bold, delay);
        }
        ui.EndPanel(); Keep(state); var side = MathF.Max(200, MathF.Min(tall - 84, ui.Size.X - at.X - wide - 12 - 16 - 24)); Preview(ui, new Vector2(at.X + wide + 12, at.Y), side);
    }

    // ---- v0.3.3 (v033-playtest, H11): presets, the fold, and what is changed under it

    /// <summary>The presets' buttons, in a row (interface.json newGame.presets): the one the page's values all match is lit; a click sets the page to it.</summary>
    private void Presets(Ui ui, SettingsState state, BattleNumber bold)
    {
        var presets = InterfaceData.Now.NewGame.Presets;
        for (var i = 0; i < presets.Length; i++)
        {
            if (i > 0) ui.SameLine(); ui.Call(i < PresetCalls.Length ? PresetCalls[i] : "newwar.preset"); if (ui.Button(presets[i].Name, 0, Matches(presets[i], state, bold))) Apply(presets[i], state, bold);
        }
    }
    private static readonly string[] PresetCalls = [.. Enumerable.Range(0, 16).Select(i => "newwar.preset." + i.ToString(CultureInfo.InvariantCulture))];

    private int SizeOf(NewGamePreset p) { var k = Array.FindIndex(Sizes, s => s.Name == p.Size); return k >= 0 ? k : Math.Min(1, Sizes.Length - 1); }
    private static float SideOwn(Setting d, BattleNumber first) => d.Times ? 100 : first.Own;
    /// <summary>A Both sides value as the page holds it, or as the player's numbers give it when its slider hasn't been drawn yet (the fold shut).</summary>
    private static float SideNow(Setting d, SettingsState state, BattleNumber first) => !float.IsNaN(d.Value) ? d.Value : d.Times ? (first.Own == 0 ? state[first] * 100 : (d.Inverse ? first.Own / MathF.Max(1e-3f, state[first]) : state[first] / first.Own) * 100) : state[first];
    private static bool Near(float a, float b) => MathF.Abs(a - b) < 0.5f;

    private void Apply(NewGamePreset p, SettingsState state, BattleNumber bold)
    {
        _size = SizeOf(p); var size = Sizes[_size]; _asItComes = p.Apart <= 0; if (!_asItComes) _apart = Math.Clamp(p.Apart, size.Near / 1000, size.Far / 1000);
        _common = p.Common ?? 100; _rich = p.Rich ?? 100; _pool = p.Pool ?? 100; _stock = p.Stock ?? 100; _squads = p.Squads ?? OwnSquads; _bugs = p.Bugs ?? OwnBugs; _bold = p.Bold ?? bold.Own * 100;
        _coloniesTouched = p.Colonies is >= 0; _colonies = p.Colonies is >= 0 and var c ? c : -1;
        foreach (var d in _sides) { if (state.Numbers.Find(d.Keys[0]) is not { } first) continue; d.Value = p.Sides.TryGetValue(d.Id, out var v) ? Math.Clamp(v, d.Least, d.Most) : SideOwn(d, first); }
    }

    private bool Matches(NewGamePreset p, SettingsState state, BattleNumber bold)
    {
        if (_size != SizeOf(p) || _asItComes != p.Apart <= 0 || !_asItComes && MathF.Abs(_apart - p.Apart) > 0.05f) return false;
        if (!Near(_common, p.Common ?? 100) || !Near(_rich, p.Rich ?? 100) || !Near(_pool, p.Pool ?? 100) || !Near(_stock, p.Stock ?? 100) || !Near(_squads, p.Squads ?? OwnSquads) || !Near(_bugs, p.Bugs ?? OwnBugs)) return false;
        if (!BugsPlayed && !Near(_bold, p.Bold ?? bold.Own * 100)) return false;
        if (p.Colonies is >= 0 and var c ? !_coloniesTouched || !Near(_colonies, c) : _coloniesTouched) return false;
        foreach (var d in _sides) { if (d.HiveOwn && BugsPlayed || state.Numbers.Find(d.Keys[0]) is not { } first) continue; if (MathF.Abs(SideNow(d, state, first) - (p.Sides.TryGetValue(d.Id, out var v) ? v : SideOwn(d, first))) > Tolerance(d)) return false; }
        return true;
    }
    private static float Tolerance(Setting d) => d.Times ? 0.5f : MathF.Max(0.05f, (d.Most - d.Least) * 0.005f);

    /// <summary>The "More settings" heading: a full-width row with the panel title's chevron (right when shut, down when open). True when clicked.</summary>
    private static bool Fold(Ui ui)
    {
        var row = ui.Reserve(ui.Room, UiStyle.Row + 2); ui.Call("newwar.more", row.At, row.Size); var (hover, _, clicked) = ui.Area("more", row.At, row.Size);
        if (hover) ui.Box(row.At, row.Size, Ui.Bone with { W = UiStyle.HoverFrom }, UiStyle.Round);
        var m = row.At + new Vector2(10, row.Size.Y / 2); Vector2 v, q, tip; if (_more) { v = new(4, -2.5f); q = new(-4, -2.5f); tip = new(0, 2.5f); } else { v = new(-2.5f, 4); q = new(-2.5f, -4); tip = new(3, 0); }
        ui.Line2(m + q, m + tip, Ui.Orange, 2); ui.Line2(m + tip, m + v, Ui.Orange, 2); ui.TextAt(row.At + new Vector2(22, (row.Size.Y - 15 * 1.2f) / 2), "More settings", Ui.Bone, 15);
        return clicked;
    }

    private int _changedFor; private string _changed = ""; private readonly List<string> _changes = [];
    /// <summary>What under the shut fold differs from the game's own values, in short labels ("Changed: Rifle squads, Bug colonies"); made again only when a value changes.</summary>
    private string Changed(SettingsState state, BattleNumber bold)
    {
        var h = new HashCode(); h.Add(_asItComes); h.Add(_apart); h.Add(_common); h.Add(_rich); h.Add(_pool); h.Add(_stock); h.Add(_squads); h.Add(_bugs); h.Add(_bold); h.Add(_coloniesTouched); h.Add(_colonies); h.Add(_side); h.Add(state.Version);
        foreach (var d in _sides) h.Add(d.Value); var key = h.ToHashCode(); if (_changedMade && key == _changedFor) return _changed; _changedFor = key; _changedMade = true; _changes.Clear();
        if (!_asItComes) _changes.Add("Distance"); if (!Near(_common, 100)) _changes.Add("How many fields"); if (!Near(_rich, 100)) _changes.Add("How rich"); if (!Near(_pool, 100)) _changes.Add("Ore beside each start");
        if (!Near(_stock, 100)) _changes.Add("Goods"); if (!Near(_squads, OwnSquads)) _changes.Add("Rifle squads"); if (!Near(_bugs, OwnBugs)) _changes.Add("Bugs of the Hive"); if (_coloniesTouched) _changes.Add("Bug colonies"); if (!BugsPlayed && !Near(_bold, bold.Own * 100)) _changes.Add("How bold the Hive is");
        foreach (var d in _sides) { if (d.HiveOwn && BugsPlayed || state.Numbers.Find(d.Keys[0]) is not { } first) continue; if (MathF.Abs(SideNow(d, state, first) - SideOwn(d, first)) > Tolerance(d)) _changes.Add(d.Says.Split(" (")[0]); }
        _changed = _changes.Count == 0 ? "" : "Changed: " + string.Join(", ", _changes); return _changed;
    }
    private bool _changedMade;

    /// <summary>The colony slider, and how many fit when more are asked for than the planet's fields allow. Never where they are.</summary>
    private void Colonies(Ui ui)
    {
        var most = PlanetMap.MostColonies(_data?.Hive.Colonies ?? new BattleData.ColoniesData()); if (!_coloniesTouched && Ready) _colonies = _made!.Map!.OwnColonies; var c = Math.Clamp(_colonies, 0, most);
        if (ui.SliderOwn("colonies", "Bug colonies", ref c, Ready ? _made!.Map!.OwnColonies : c, 0, most, "0")) { _colonies = c; _coloniesTouched = true; }
        if (Ready && _made!.Map is { } m && m.Asked > m.Colonies.Count) ui.Text(FormattableString.Invariant($"Bug colonies: {m.Colonies.Count} of {m.Asked} fit"), Ui.Dim, 14);
    }

    // ---- Both sides (docs/DEMO.md 5): changed numbers, the same route as F1, so they are saved with the war and add nothing to the rules.

    /// <summary>A slider of the page: what it says, the numbers it moves, and how. Times: each number is its own value times the slider; else the slider is the number itself.</summary>
    /// <summary>v0.2.1: BugTip: the tip when the person plays the bugs ("": as Tip). HiveOwn: it steers the Hive's own choices, which are the person's when they play the bugs, so it is hidden then.</summary>
    private sealed record Setting(string Id, string Says, string Tip, string[] Keys, bool Times, float Least, float Most, bool Inverse = false, string BugTip = "", bool HiveOwn = false) { public float Value = float.NaN; }
    private static readonly string[] People = ["squad", "engineers", "labourers", "officer"]; // v0.1.2 (economy W1): the make is "labourers"
    private readonly Setting[] _sides =
    [
        new("hive stock", "Hive's stock (%)", "Iron, copper, coal and sap at the Hive at the start", ["hive.hive.iron", "hive.hive.copper", "hive.hive.coal", "hive.hive.food"], true, 0, 1000),
        new("ship health", "Ship's health (%)", "Our headquarters. If it falls, the war is lost.", ["war.buildings.ship.health"], true, 5, 500, BugTip: "Their headquarters. If it falls, the war is won."),
        new("ship armour", "Ship's armour", "0 to 10. Rifles hardly scratch 7.", ["war.buildings.ship.armour"], false, 0, 10),
        new("hive health", "Hive's health (%)", "Their headquarters. If it falls, the war is won.", ["war.buildings.hive.health"], true, 5, 500, BugTip: "Our headquarters. If it falls, the war is lost."),
        new("hive armour", "Hive's armour", "0 to 10.", ["war.buildings.hive.armour"], false, 0, 10),
        new("people price", "Cost of new people (%)", "Squads, Engineers, labourers and officers.", [.. People.SelectMany(p => new[] { $"war.makes.{p}.food", $"war.makes.{p}.iron" })], true, 10, 500),
        new("link", "Reach of the Hive's call (m)", "Bugs further out lose heart", ["hive.hive.link"], false, 200, 3000), // v0.1.8 (ui, lead's note 1): what each does, in plain words
        new("spread", "How fast the Hive grows (%)", "New nests, towers and digs", ["hive.hive.spread"], true, 10, 500, Inverse: true, HiveOwn: true),
        new("change", "How fast bugs adapt (%)", "New nests copy the shell that did best against us. 0: never", ["hive.hive.change"], true, 0, 500, HiveOwn: true),
    ];

    private void Sides(Ui ui, SettingsState state)
    {
        ui.Text("Both sides", Ui.Dim, 14);
        foreach (var d in _sides)
        {
            if (d.HiveOwn && BugsPlayed) continue; var first = state.Numbers.Find(d.Keys[0]); if (first is null) { ui.Text(d.Says.Split(" (")[0] + ": not in this version yet", Ui.Dim, 13); continue; }
            if (float.IsNaN(d.Value)) d.Value = SideNow(d, state, first);
            ui.Call("newwar." + d.Id.Replace(' ', '.')); ui.SliderOwn(d.Id, d.Says, ref d.Value, d.Times ? 100 : first.Own, d.Least, d.Most, "0", BugsPlayed && d.BugTip != "" ? d.BugTip : d.Tip); // v0.1.8 (ui, lead's note 1): the game's own number in the middle
        }
    }

    /// <summary>The page's numbers into the player's changed numbers.</summary>
    private void PutSides(SettingsState state)
    {
        foreach (var d in _sides)
        {
            if (float.IsNaN(d.Value) || d.HiveOwn && BugsPlayed) continue; foreach (var key in d.Keys) if (state.Numbers.Find(key) is { } n) state.Set(n, !d.Times ? d.Value : n.Own == 0 ? d.Value / 100 : d.Inverse ? n.Own / MathF.Max(0.01f, d.Value / 100) : n.Own * d.Value / 100);
        }
    }

    /// <summary>The rifle squads and bugs a war has when the player sets nothing (as the page's own start).</summary>
    private const float OwnSquads = 10, OwnBugs = 4000;

    private void Begin(SettingsState state, BattleNumber bold, BattleNumber? delay)
    {
        state.Set(bold, _bold / 100); if (delay is not null) state.Set(delay, QuickDelay[_quick]); /* v0.3.3 (v033-playtest, H11): always what the tab shows */ PutSides(state); if (state.SaveLast() is { } e) app.Menu.Trouble = e; var war = Setup(); app.Remember(app.Settings with { War = war, Planet = _name }); app.Begin(app.Setup with { Seed = NumberOf(_name), War = war, Data = state.MakeBattleFiles(), Spectate = false }); // v0.1.5 fix: New Game is always a war, even after a Spectate battle
    }

    /// <summary>A third of a second after the last change the planet is made anew; never two at once.</summary>
    private void Keep(SettingsState state)
    {
        if (_data is null || _dataOf != state.Version) { _data = state.Numbers.Make(state.Changed); _dataOf = state.Version; } var war = Setup(); var seed = NumberOf(_name); var key = FormattableString.Invariant($"{seed} {war.Half} {war.Apart} {war.Common} {war.Rich} {war.Pool} {war.Colonies} {_dataOf}"); var now = Environment.TickCount64 / 1000.0; if (key != _wanted) { _wanted = key; _since = now; }
        if (_making is { IsCompleted: true } done) { _made = done.Result; _making = null; } if (_making is not null || _made?.Key == key || _made is not null && now - _since < 0.33) return; var data = _data; _making = Task.Run(() => Make(key, seed, war, data));
    }

    private static Made Make(string key, ulong seed, WarSetup war, BattleData data)
    {
        try
        {
            var m = PlanetMap.Make(seed, war, data); var (ground, share) = Ground(); var p = PlanetPicture.Draw(m.Overview, Grid, ground, share); /* v0.1.8 (ui, item 26): the land in the planet's own colour */ var land = new List<Strip>(Grid * Grid); for (var y = 0; y < Grid; y++) for (var x = 0; x < Grid;) { var c = At(p, x, y); var w = 1; while (x + w < Grid && At(p, x + w, y) == c) w++; land.Add(new Strip((short)x, (short)y, (short)w, Linear(c.R, c.G, c.B))); x += w; }
            var ores = m.Fields.OrderByDescending(f => f.Amount).Select(f => { var c = Convert.ToInt32(data.Planet.Ores[f.Ore].Colour[1..], 16); return new OreMark(Share(m, new Vector2(f.X, f.Z)), 2.6f + MathF.Sqrt(f.Amount) / 110, Linear(c >> 16, c >> 8 & 255, c & 255), f.Start); }).ToArray(); return new Made(key, m, [.. land], ores, "");
        }
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException) { return new Made(key, null, [], [], e.Message); }
        // Neighbours that look alike become one strip.
        static (int R, int G, int B) At(byte[] p, int x, int y) { var i = (y * Grid + x) * 4; return (p[i] / 5 * 5 + 2, p[i + 1] / 5 * 5 + 2, p[i + 2] / 5 * 5 + 2); }
    }
    /// <summary>v0.1.8 (ui, item 26): the planet's ground colour and how far dry land turns toward it (interface.json smallMap.previewGround, previewGroundShare); 0: as before.</summary>
    private static (Vector3 Ground, float Share) Ground()
    {
        var look = InterfaceData.Now.SmallMap; if (look.PreviewGround is not { Length: 7 } hex || !int.TryParse(hex[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var c)) return (default, 0);
        return (new Vector3(c >> 16 & 255, c >> 8 & 255, c & 255), Math.Clamp(look.PreviewGroundShare, 0, 1));
    }
    private static Vector2 Share(PlanetMap m, Vector2 p) => (p + new Vector2(m.Half)) / (2 * m.Half);
    private static Vector4 Linear(int r, int g, int b) { static float L(int v) { var f = v / 255f; return f <= 0.04045f ? f / 12.92f : MathF.Pow((f + 0.055f) / 1.055f, 2.4f); } return new Vector4(L(r), L(g), L(b), 1); }

    private void Preview(Ui ui, Vector2 at, float side)
    {
        if (ui.Panel("page planet", "", at, new Vector2(side + 24, side + 84), false))
        {
            var o = at + new Vector2(12); var cell = side / Grid; ui.Space(side + 26); ui.Toggle("Show everything", ref _all); ui.SameLine(); ui.Text(Words(), _made is { Trouble: not "" } ? Ui.Glow : Ui.Dim, 14); if (_made is { } d) foreach (var s in d.Land) Land(ui, o, cell, s);
            if (_made is { Map: { } m } made)
            {
                var rim = InterfaceData.Now.SmallMap.OreRim is { Length: >= 4 } k ? new Vector4(k[0], k[1], k[2], k[3]) : Ui.Bone; // v0.1.8 (ui, item 26): a light ring, so iron shows on water and coal on dark ground
                foreach (var r in made.Ores) { if (!r.Known && !_all) continue; var q = o + r.At * side; Dot(ui, q, r.Size + 2.4f, Dark); Dot(ui, q, r.Size + 1.2f, rim); Dot(ui, q, r.Size, r.Colour); }
                Flag(ui, o + Share(m, m.Ship) * side, "The ship", Ours, o, side); Flag(ui, o + Share(m, m.Hive) * side, "The Hive", Theirs, o, side); var five = 5000 / (2 * m.Half) * side; var b = o + new Vector2(14, side - 16); ui.Box(b - new Vector2(1), new Vector2(five + 2, 6), Dark); ui.Box(b, new Vector2(five, 4), Ours); ui.TextAt(b + new Vector2(0, -20), "5 km", Ours, 13);
                var x = o.X + 2; foreach (var ore in _data!.Planet.Ores) { if (!ore.Used) continue; var c = Convert.ToInt32(ore.Colour[1..], 16); Dot(ui, new Vector2(x + 6, o.Y + side + 14), 6.2f, rim); Dot(ui, new Vector2(x + 6, o.Y + side + 14), 5, Linear(c >> 16, c >> 8 & 255, c & 255)); ui.TextAt(new Vector2(x + 16, o.Y + side + 5), ore.Shown, Ui.Bone, 14); x += 28 + ui.Measure(ore.Shown, 14); }
            }
        }
        ui.EndPanel();
    }

    private string Words()
    {
        if (_made is not { } d) return "Making the planet..."; if (d.Trouble != "") return d.Trouble; var m = d.Map!; if (d.Key != _wanted) return "Making the planet..."; var hidden = d.Ores.Count(r => !r.Known); return FormattableString.Invariant($"{m.Apart / 1000:0.0} km apart, {m.Walk / 1000:0} km to walk. {hidden} fields to find.");
    }
    // Each strip reaches half a screen pixel into the next: an edge landing on a half pixel could round the wrong way and leave a one-pixel seam across the map.
    private static void Land(Ui ui, Vector2 o, float cell, Strip s)
    {
        var over = 0.5f / MathF.Max(0.01f, ui.Scale); ui.Box(o + new Vector2(s.X, s.Y) * cell, new Vector2(s.W, 1) * cell + new Vector2(over), s.Colour);
    }
    private static void Dot(Ui ui, Vector2 at, float r, Vector4 colour) => ui.Box(at - new Vector2(r), new Vector2(2 * r), colour, r);
    private static void Flag(Ui ui, Vector2 at, string words, Vector4 colour, Vector2 o, float side)
    {
        for (var k = 0; k < 4; k++) { var v = new Vector2(k is 0 or 3 ? -13 : 13, k < 2 ? -13 : 13); var w = new Vector2(k < 2 ? 13 : -13, k is 0 or 3 ? -13 : 13); ui.Line2(at + v, at + w, Dark, 5); } for (var k = 0; k < 4; k++) { var v = new Vector2(k is 0 or 3 ? -13 : 13, k < 2 ? -13 : 13); var w = new Vector2(k < 2 ? 13 : -13, k is 0 or 3 ? -13 : 13); ui.Line2(at + v, at + w, colour, 2.5f); }
        var wide = ui.Measure(words, 15); ui.TextAt(new Vector2(Math.Clamp(at.X - wide / 2, o.X + 3, o.X + side - wide - 3), at.Y + (at.Y - o.Y < 46 ? 16 : -35)), words, Ui.Bone, 15);
    }
}
