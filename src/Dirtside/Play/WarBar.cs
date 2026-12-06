using System.Numerics;
using Dirtside.Sim;
using BattleDrawing = Dirtside.Sim.Battle.BattleData.DrawingData;

namespace Dirtside.Play;

/// <summary>
/// The build bar (B, docs/CONTROLS.md 2): every kind of building our side may put down, each on a letter that avoids W A S D, Q, E and Y, and below them what the ship and the works can make.
/// A letter or click picks a building up; nothing is paid until the click on the ground. The ghost follows the mouse, red with the rules' reason (<see cref="IWar.CanBuild"/>) where it can't stand.
/// R turns it, or hold the left button and drag. Banks and trench lines are drawn (Build 3, item 14): click where they begin, then each click puts a piece down and the
/// next starts from its end. Ends snap onto our lines of the same kind (war.json drawing), Shift turns the piece in steps from the one before, Ctrl snaps nothing;
/// right click or Esc ends the chain, and again puts the tool away. It only asks the rules and gives orders.
/// Build 4 power (the power track): a Power tab holds the offshore pump, pipe, boiler, steam engine and the three poles. A pole goes down with a click, or a dragged line of them spaced at
/// its wire reach; pipes are drawn like trench lines. "Take down a pole" removes the pole nearest a click. The power view (each pole's supply square tinted by its grid, the wire reach
/// round a pole in hand, "Grid: 640 of 900 kW" over steam engines) shows while a power thing is in hand or chosen, and while Alt is held.
/// </summary>
public sealed class WarBar : IPlayPart
{
    /// <summary>The bar's letters, in the order of the kinds. None of W A S D, Q, E, Y (the view and Stop work always), B is the bar itself.</summary>
    public static readonly string[] Letters = ["R", "T", "F", "G", "H", "J", "Z", "X", "C", "V", "N", "M"];
    private const float TurnStep = MathF.PI / 4, DragPixels = 9;
    private static readonly Vector4 Can = new(0.30f, 0.85f, 0.30f, 1), Cannot = new(0.95f, 0.10f, 0.05f, 1), Dark = new(0.004f, 0.004f, 0.005f, 0.92f);

    private readonly IWar? _war; private readonly List<BuildingInfo> _kinds = []; private readonly List<MakeInfo> _makes = []; private readonly List<RecipeInfo> _recipes = []; private readonly BuildingNow[] _all = new BuildingNow[1300];
    private bool _open; private float _yaw = -MathF.PI / 2, _now, _saidUntil; private Vector2? _at, _from, _press; private bool _turning; private BuildGuess _guess; private string _said = "", _guessKey = "", _words = ""; private long _asked = -100; private int _chosenWas = -1, _countWas;
    // Drawing lines: the previous piece's way, whether the start is a joint (chained or snapped), how the end snapped, Shift held, our lines' ends of this kind.
    private Vector2? _before; private bool _fromJoint, _straight; private SnapTo _endSnap; private readonly (Vector2 A, Vector2 B)[] _ends = new (Vector2, Vector2)[1300]; private int _endsN; private long _endsAt = -100; private int _endsKind = -1;
    private readonly PatchNow[] _patches = new PatchNow[512]; private int _patchesN; private long _patchesAt = -100;
    // Build 4 power: the tab shown (0 buildings, 1 power), the kinds on it, the take-down tool, Alt held; the net as last asked (each half second), and the engines' words.
    private int _tab; private readonly List<BuildingInfo> _shown = []; private bool _takeDown, _alt; private readonly PowerPoleView[] _poles = new PowerPoleView[2000]; private int _polesN;
    private readonly PowerView[] _grids = new PowerView[512]; private int _gridsN; private long _netAt = -100; private readonly Dictionary<int, (int Supply, int Demand, int Share, string Words, string Key)> _engineWords = []; private IReadOnlyList<BuildingInfo> _every = [];
    private static readonly Vector4[] GridInk = [new(0.35f, 0.75f, 0.95f, 1), new(0.95f, 0.80f, 0.25f, 1), new(0.55f, 0.90f, 0.45f, 1), new(0.90f, 0.50f, 0.85f, 1), new(0.95f, 0.55f, 0.35f, 1), new(0.60f, 0.65f, 0.98f, 1)];
    private static readonly Vector4 NoGrid = new(0.55f, 0.53f, 0.48f, 1);
    /// <summary>The kinds the Power tab holds.</summary>
    public static bool IsPower(Purpose p) => p is Purpose.PowerPole or Purpose.Pipe or Purpose.Pump or Purpose.Boiler or Purpose.SteamEngine;

    public string Name => "Building";
    /// <summary>Before the commands (60): while the bar is open its letters are its own.</summary>
    public int Order => 50;
    public IReadOnlyList<(string Key, string What)> Keys => _war is null ? [] : [("B", "the build bar; B or Esc closes it"), ("R T F G H J Z X C V N M", "with the bar open: pick a building up"), ("Left click", "put it down there. Shift: put down more"), ("R, or hold left and drag", "turn it"), ("Right click", "put it back"),
        ("Trench line, bank: clicks", "each click a piece; the next starts at its end. Ends snap onto lines of the same kind"), ("Shift, drawing a line", "straight on, or in steps of 15 degrees from the piece before"), ("Ctrl, drawing a line", "no snapping"), ("Right click or Esc, drawing a line", "end the line; again: put the tool away"),
        ("Pole: click, or hold left and drag", "one pole, or a line of them a wire's reach apart"), ("Alt", "the power view: supply squares and grids")];
    /// <summary>The bar is open.</summary>
    public bool Open => _open;
    /// <summary>What the rules said about the place under the mouse, for the tests.</summary>
    public BuildGuess Guess => _guess;

    public WarBar(PlayContext c) => _war = c.War;

    private void Look()
    {
        _kinds.Clear(); _makes.Clear(); _recipes.Clear(); if (_war is null) return; _asked = _war.Tick;
        _every = _war.BuildingKinds; foreach (var k in _every) if (k.Side == Side.Humans && k.CanBuild) _kinds.Add(k); Shown();
        foreach (var m in _war.Makes) if (m.Side == Side.Humans && m.Made != Made.Research) _makes.Add(m);
        foreach (var r in _war.Recipes) if (_war.BuildingKinds.FirstOrDefault(k => k.Name == r.Building) is { Side: Side.Humans, Does: Purpose.Works } && (r.Makes is Good.None or Good.Howitzer or Good.Mortar || r.Makes > Good.Mortar)) _recipes.Add(r); // guns and what drives (the gun truck makes no goods: None): things one orders, not goods
    }

    /// <summary>The kinds on the tab shown: the Power tab's, or everything else.</summary>
    private void Shown() { _shown.Clear(); foreach (var k in _kinds) if (IsPower(k.Does) == (_tab == 1)) _shown.Add(k); }
    private BuildingInfo? Planned(PlayContext c) { foreach (var k in _kinds) if (k.Number == c.Planning) return k; return null; }
    private void Say(string words) { _said = words; _saidUntil = _now + 3.5f; }

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; if (_war is null || c.War is null) return; if (_kinds.Count == 0 || _war.Tick - _asked >= 40) Look();
        _alt = input.Alt; var bar = c.Map["build"]; var lineHand = c.Planning >= 0 && Planned(c)?.Does.IsLine() == true; if (input.Alt || input.Ctrl && !lineHand) { c.BarOpen = _open && c.Planning < 0; return; } // Ctrl while drawing a line: no snapping
        // The bar closes by itself when the selection changes.
        var count = c.Chosen.Count; if (_open && c.Planning < 0 && (c.ChosenBuilding != _chosenWas || count != _countWas) && (count > 0 || c.ChosenBuilding >= 0)) _open = false; _chosenWas = c.ChosenBuilding; _countWas = count;
        if (!input.Ctrl && input.Take(bar)) { if (c.Planning >= 0) Drop(c); else _open = !_open; if (_open) c.Deeds.Did("open build"); }
        if (c.Planning >= 0) Place(c, input);
        else if (_takeDown) TakeDown(c, input);
        else if (_open)
        {
            if (input.Take("Escape")) _open = false;
            for (var i = 0; i < Letters.Length; i++) if (input.Take(Letters[i]) && i < _shown.Count) Pick(c, _shown[i]); // the bar's letters are its own while it is open, used or not
            if (input.RightPressed && !input.OverPanel) { _open = false; input.RightPressed = false; }
        }
        c.BarOpen = _open && c.Planning < 0;
    }

    private void Pick(PlayContext c, in BuildingInfo k)
    {
        if (k.Locked != "") { Say($"First research: {k.Locked}"); return; } _takeDown = false; c.Planning = k.Number; EndLine(); _press = null; _turning = false; c.Deeds.Did("pick " + k.Name);
    }
    private void Drop(PlayContext c) { c.Planning = -1; EndLine(); _press = null; _turning = false; }
    private void EndLine() { _from = null; _before = null; _fromJoint = false; _endSnap = SnapTo.None; }

    /// <summary>A building in hand: the ghost follows the mouse until a left click puts it down.</summary>
    private void Place(PlayContext c, PlayInput input)
    {
        if (Planned(c) is not { } k) { Drop(c); return; }
        if (k.Does == Purpose.PowerPole) { PlacePoles(c, k, input); return; }
        var line = k.Does.IsLine();
        if (input.Take("Escape") || input.RightPressed && !input.OverPanel) { input.RightPressed = false; if (line && _from is not null) EndLine(); else Drop(c); return; } // a line: first the chain ends, then the tool goes
        if (!input.Ctrl && input.Take("R")) _yaw += TurnStep;
        _at = input.OverPanel ? null : c.Ground(input.Mouse); _straight = line && input.Shift; if (line) Aim(c, k, input);
        if (!line && _press is { } p && input.LeftDown) { if (Vector2.Distance(p, input.Mouse) > DragPixels) _turning = true; if (_turning && _from is { } f && _at is { } a && Vector2.Distance(f, a) > 0.5f) _yaw = MathF.Atan2(a.X - f.X, a.Y - f.Y); }
        if (input.LeftPressed && !input.OverPanel && _at is { } here)
        {
            input.LeftPressed = false; if (line) { if (_from is null) { _from = here; _fromJoint = _endSnap != SnapTo.None; return; } PutLine(c, k, _from.Value, here); return; }
            _press = input.Mouse; _from = here; _turning = false;
        }
        if (!line && _press is not null && (input.LeftReleased || !input.LeftDown)) { input.LeftReleased = false; var at = _from!.Value; _press = null; _from = null; Put(c, k, Plan(k, at, at + Ahead(_yaw) * 10), input.Shift); }
        if (input.LeftDown) input.LeftDown = false;
    }

    private static Vector2 Ahead(float yaw) => new(MathF.Sin(yaw), MathF.Cos(yaw));
    private static Order Plan(in BuildingInfo k, Vector2 at, Vector2 to) => new(OrderKind.Build, -1, at.X, at.Y, to.X, to.Y, k.Number);

    /// <summary>The numbers for drawing lines: as the battle goes by them now (settings), else war.json's.</summary>
    private static BattleDrawing Drawing(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Drawing : DefaultDrawing;
    private float _step = 10; // metres a line's price is for (war.json builders.lineStep)
    private static readonly BattleDrawing DefaultDrawing = new();

    /// <summary>Where the piece being drawn ends: Shift turns it in steps from the piece before (or the screen's up), then, unless Ctrl, the end snaps onto our lines of the same kind.</summary>
    private void Aim(PlayContext c, in BuildingInfo k, PlayInput input)
    {
        _endSnap = SnapTo.None; if (c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } data }) _step = MathF.Max(1, data.Builders.LineStep); if (_at is not { } raw) return; var d = Drawing(c);
        if (_war!.Tick != _endsAt || _endsKind != k.Number) { _endsAt = _war.Tick; _endsKind = k.Number; var n = _war.CopyBuildings(_all); _endsN = LineDraw.Ends(_all.AsSpan(0, n), k.Number, _ends); }
        var end = raw; if (_from is { } f && input.Shift) end = LineDraw.Straight(f, raw, _before ?? Up(c, input.Mouse), d.AngleStep);
        if (!input.Ctrl)
        {
            var reach = d.Snap; if (c.Ground(input.Mouse + new Vector2(d.SnapPixels, 0)) is { } side) reach = MathF.Max(reach, Vector2.Distance(side, raw)); // 14 screen points, if that is more
            var snap = LineDraw.Snap(end, _ends.AsSpan(0, _endsN), reach, d.MiddleSnap, out var at); if (snap != SnapTo.None && (_from is not { } g || Vector2.Distance(g, at) > 1)) { end = at; _endSnap = snap; }
        }
        _at = end;
    }
    /// <summary>The screen's up, on the ground under the mouse: what "straight" means for the first piece.</summary>
    private static Vector2 Up(PlayContext c, Vector2 mouse) => c.Ground(mouse) is { } a && c.Ground(mouse - new Vector2(0, 40)) is { } b && Vector2.DistanceSquared(a, b) > 1e-4f ? Vector2.Normalize(b - a) : new Vector2(0, 1);

    /// <summary>A piece of line from "from" to "to", its joints lengthened so the dug floors overlap at the corner. Done: the next piece starts at its end.</summary>
    private Order LinePlan(in BuildingInfo k, Vector2 from, Vector2 to)
    {
        var past = k.Does == Purpose.Trench ? Earth.FloorHalf : 0; var (a, b) = LineDraw.Joined(from, to, _fromJoint, _endSnap != SnapTo.None, past); return Plan(k, a, b);
    }
    private void PutLine(PlayContext c, in BuildingInfo k, Vector2 from, Vector2 to)
    {
        if (Vector2.Distance(from, to) < 0.5f) return; if (!Put(c, k, LinePlan(k, from, to), true)) return; // refused: the start stays, try another end
        _before = Vector2.Normalize(to - from); _from = to; _fromJoint = true; _endsAt = -100; c.Deeds.Did("line piece");
    }

    private readonly GroupInfo[] _teams = new GroupInfo[256];
    /// <summary>Gives the order if the rules allow it; true when given. A chosen group of Engineers, or a Plough, builds it themselves (Group), else whoever is free (-1).</summary>
    private bool Put(PlayContext c, in BuildingInfo k, in Order o, bool more)
    {
        var line = k.Does.IsLine(); var g = _war!.CanBuild(o); _guess = g; if (!g.Can) { Say(g.Why); if (!line) _from = null; return false; } if (!g.CanPay) { Say(Price(k.Cost, "Not enough: needs ")); if (!line) _from = null; return false; }
        c.Battle.Give(o with { Group = Diggers(c, k) }); c.Deeds.Did("place " + k.Name); if (!line) _from = null; if (!more) { Drop(c); _open = false; } return true;
    }
    /// <summary>Build 4 (the owner: workers dig too): a bank or trench line goes to the workers when "Workers dig it" is chosen, else to the chosen Engineers or whoever is free.</summary>
    private bool _byHands;
    private int Diggers(PlayContext c, in BuildingInfo k) => _byHands && k.Does.IsDug() && _war is { WorkersGroup: >= 0 and var hands } ? hands : Team(c);

    /// <summary>The first chosen group of Engineers or Ploughs, or -1.</summary>
    private int Team(PlayContext c)
    {
        if (c.Chosen.Count == 0) return -1; var n = _war!.CopyGroups(_teams); for (var i = 0; i < n; i++) if (_teams[i].Kind is GroupKind.Engineers or GroupKind.Plough && _teams[i].Side == Side.Humans && c.Chosen.Contains(_teams[i].Number)) return _teams[i].Number; return -1;
    }

    private string Price(Cost cost, string head = "")
    {
        var s = head; foreach (var g in (ReadOnlySpan<Good>)[Good.Iron, Good.Copper, Good.Coal, Good.Food, Good.Howitzer, Good.Mortar]) if (cost[g] > 0) s += $"{(s == head ? "" : ", ")}{cost[g]} {_war!.NameOf(g).ToLowerInvariant()}"; return s == head ? head + "nothing" : s;
    }

    public void Draw(PlayContext c, IUi ui)
    {
        if (_war is null || c.War is null || c.MapOpen) return;
        if (PowerViewOn(c)) PowerView(c, ui); if (Planned(c) is { } k) { if (k.Does == Purpose.PowerPole) PoleGhost(c, ui, k); else Ghost(c, ui, k); } Lines(ui);
        // The button that opens it stays on the window, so that the bar can be found without knowing B.
        var at = new Vector2(ui.Size.X - 156, ui.Size.Y - 128); if (ui.Panel("build button", "", at, new Vector2(148, 0), false)) { ui.Call("build"); if (ui.Button(_open ? "Close (B)" : "Build (B)", 124)) { _open = !_open; if (_open) c.Deeds.Did("open build"); else Drop(c); } } ui.EndPanel();
        if (_open) Bar(c, ui);
        if (_now < _saidUntil) { var w = _said.Length * 7.6f + 28; var p = new Vector2(ui.Size.X / 2 - w / 2, ui.Size.Y - 330); ui.Box(p, new Vector2(w, 26), Dark, 4); c.Labels.Keep(p, new Vector2(w, 26)); ui.TextAt(p + new Vector2(w / 2, 13), _said, Cannot with { Y = 0.45f }, 15, true); }
    }

    private void Bar(PlayContext c, IUi ui)
    {
        const float wide = 740; var at = new Vector2(MathF.Max(270, (ui.Size.X - wide) / 2 - 120), ui.Size.Y - 340);
        if (ui.Panel("build", "Build", at, new Vector2(wide, 0), false))
        {
            if (ui.Button(_tab == 0 ? "[Buildings]" : "Buildings", 120)) { _tab = 0; Shown(); } ui.SameLine(); ui.Call("build.power"); if (ui.Button(_tab == 1 ? "[Power]" : "Power", 120)) { _tab = 1; Shown(); }
            if (_tab == 1) { ui.SameLine(); ui.Call("build.takedown"); if (ui.Button(_takeDown ? "Taking down poles" : "Take down a pole", 176)) { _takeDown = !_takeDown; if (_takeDown) { Drop(c); Say("Click near a pole to take it down. Right click ends"); } } }
            ui.Text(c.Planning < 0 ? "Pick a building. Engineers build it. Nothing is paid until you put it down." : Planned(c)?.Does.IsLine() == true ? "Click where it begins, then click for each piece. Shift: straight. Ctrl: no snapping. Right click ends the line." : "Click on the ground to put it there. R turns it. Right click puts it back.", Ui.Dim, 14);
            for (var i = 0; i < _shown.Count; i++)
            {
                var k = _shown[i]; var key = i < Letters.Length ? Letters[i] + "  " : ""; if (i % 4 != 0) ui.SameLine(); ui.Call("build." + k.Name);
                var off = k.Locked != "" ? $"First research: {k.Locked}" : null; if (ui.Button($"{key}{k.Shown}", 176, off)) Pick(c, k);
            }
            ui.Space(2); if (c.Planning >= 0 && Planned(c) is { } p) ui.Text($"{p.Shown}: {p.Means} Costs {Price(p.Cost)}.", Ui.Bone, 14);
            if (c.Planning >= 0 && Planned(c) is { } dug && dug.Does.IsDug()) { ui.Call("build.diggers"); if (ui.Button(_byHands ? "Dug by: workers" : "Dug by: Engineers", 176)) { _byHands = !_byHands; Say(_byHands ? "Free workers dig the lines you draw now" : "Engineers dig the lines you draw now"); } }
            Making(c, ui);
        }
        ui.EndPanel();
    }

    /// <summary>What the ship and the works make, ordered from here too: one click, one more.</summary>
    private void Making(PlayContext c, IUi ui)
    {
        if (_makes.Count == 0 && _recipes.Count == 0) return; ui.Space(4); ui.Text("Make", Ui.Dim, 14); var ship = _war!.War.Ours; var n = 0;
        foreach (var m in _makes)
        {
            if (n++ % 4 != 0) ui.SameLine(); ui.Call("make." + m.Name); if (ui.Button(WarPanels.Shown(c, m), 176, m.Why != "" ? m.Why : null)) { c.Battle.Give(new Order(OrderKind.Make, ship, WarPanels.FillFor(c, m), What: m.Number)); c.Deeds.Did("make " + m.Name); }
        }
        foreach (var r in _recipes)
        {
            if (n++ % 4 != 0) ui.SameLine(); var works = Works(r.Building); ui.Call("recipe." + Key(r.Shown)); var off = r.Locked != "" ? r.Locked : works < 0 ? $"Needs a {Shown(r.Building).ToLowerInvariant()}" : null;
            if (ui.Button(r.Shown, 176, off)) { c.Battle.Give(new Order(OrderKind.Switch, works, What: r.Number)); c.Deeds.Did("recipe " + Key(r.Shown)); Say($"The {Shown(r.Building).ToLowerInvariant()} makes {r.Shown.ToLowerInvariant()} now"); }
        }
    }
    /// <summary>A name made of words, for the tutorial: "Gun truck" is "gun_truck".</summary>
    public static string Key(string shown) => shown.ToLowerInvariant().Replace(' ', '_');
    private string Shown(string kind) { foreach (var k in _war!.BuildingKinds) if (k.Name == kind) return k.Shown; return kind; }
    /// <summary>Our first finished works of that kind, or -1.</summary>
    private int Works(string kind)
    {
        var n = _war!.CopyBuildings(_all); var kinds = _every; for (var i = 0; i < n; i++) { ref var b = ref _all[i]; if (b.Side == Side.Humans && !b.Ruin && b.Built >= 1 && b.Kind < kinds.Count && kinds[b.Kind].Name == kind) return b.Number; } return -1;
    }

    /// <summary>Banks and trench lines still to be dug: a line on the ground, the dug part solid. The picture leaves lines out.</summary>
    private void Lines(IUi ui)
    {
        var n = _war!.CopyBuildings(_all); for (var i = 0; i < n; i++)
        {
            ref var b = ref _all[i]; if (b.Long <= 0 || b.Built >= 1 || b.Ruin || b.Side != Side.Humans) continue; var dir = new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); var a = new Vector2(b.X, b.Z) - dir * (b.Long / 2); var e = a + dir * b.Long;
            ui.Line(a, e, Can with { W = 0.45f }, 2); ui.Line(a, a + dir * (b.Long * b.Built), Can, 4);
        }
    }

    /// <summary>The building's outline on the ground where it would stand, green or red, and the rules' reason beside it.</summary>
    private void Ghost(PlayContext c, IUi ui, in BuildingInfo k)
    {
        if (_at is not { } here) return; var line = k.Does.IsLine(); var a = _from ?? here; var o = line ? _from is null ? Plan(k, a, here) : LinePlan(k, a, here) : Plan(k, a, a + Ahead(_yaw) * 10);
        var key = $"{o.X:0.0} {o.Z:0.0} {o.ToX:0.0} {o.ToZ:0.0} {k.Number}"; if (key != _guessKey || _war!.Tick % 10 == 0) { _guessKey = key; _guess = _war!.CanBuild(o); _words = Words(k, a, here, line); }
        var ok = _guess.Can && _guess.CanPay; var ink = ok ? Can : Cannot;
        if (line)
        {
            ui.Line(a, here, ink, 4); if (_from is null) ui.Ring(here, 1.5f, ink, 2); if (_endSnap != SnapTo.None) ui.Ring(here, 2.2f, Ui.Bone, 2.5f); // the snap: a ring where it joins
            if (_straight && _from is { } f && _before is { } way) for (var i = 0; i < 10; i++) ui.Line(f + way * (i * 4), f + way * (i * 4 + 2), Ui.Bone with { W = 0.5f }, 1.5f); // straight on from the piece before
        }
        else
        {
            var f = Ahead(_yaw); var r = new Vector2(f.Y, -f.X); float w = MathF.Max(1, k.HalfWide), d = MathF.Max(1, k.HalfDeep); Span<Vector2> q = [a - r * w - f * d, a + r * w - f * d, a + r * w + f * d, a - r * w + f * d];
            for (var i = 0; i < 4; i++) ui.Line(q[i], q[(i + 1) & 3], ink, 3); ui.Line(a, a + f * (d + 3), ink, 2); if (k.Reach > 0 && k.Does is Purpose.Depot or Purpose.Headquarters) ui.Ring(a, k.Reach, ink with { W = 0.5f }, 1.5f);
        }
        c.Labels.Say(ui, "plan", here, MathF.Max(2, k.Height) + 1, Labels.Chosen, _words, ok ? Ui.Bone : Cannot with { Y = 0.45f, Z = 0.3f }, 15);
    }

    /// <summary>The ghost's words: why not, or the price and time; a line's length; for a mine, which ore lies under it and how much is left.</summary>
    private string Words(in BuildingInfo k, Vector2 a, Vector2 here, bool line)
    {
        if (!_guess.Can) return _guess.Why; if (!_guess.CanPay) return Price(k.Cost, "Not enough: needs ");
        var price = Price(k.Cost); var words = !line ? $"{k.Shown}: {price}, {_guess.Seconds:0} s for one team of Engineers" : _from is null ? $"{k.Shown}: click where it begins" : $"{k.Shown}, {Vector2.Distance(a, here):0} m{(price == "nothing" ? "" : $": {price} each {_step:0} m")}, {(_byHands && k.Does.IsDug() ? "dug by free workers" : $"{_guess.Seconds:0} s for one team of Engineers")}";
        if (k.Does == Purpose.Mine && _guess.Patch >= 0)
        {
            if (_war!.Tick - _patchesAt >= 20) { _patchesAt = _war.Tick; _patchesN = _war.CopyPatches(_patches); }
            for (var i = 0; i < _patchesN; i++) if (_patches[i].Number == _guess.Patch) { ref var p = ref _patches[i]; words += ". On " + WarLabels.OreWords(_war.NameOf(p.Good), p.Good, p.Left, p.Full).ToLowerInvariant(); break; }
        }
        return words;
    }

    // ---- Build 4 power (the power track)

    /// <summary>A pole in hand: a click puts one down; hold left and drag for a line of them a wire's reach apart (the rules space them). It stays in hand; right click or Esc puts it away.</summary>
    private void PlacePoles(PlayContext c, in BuildingInfo k, PlayInput input)
    {
        if (input.Take("Escape") || input.RightPressed && !input.OverPanel) { input.RightPressed = false; if (_from is not null) _from = null; else Drop(c); return; }
        _at = input.OverPanel ? null : c.Ground(input.Mouse);
        if (input.LeftPressed && !input.OverPanel && _at is { } here) { input.LeftPressed = false; _from = here; }
        if (_from is { } f && (input.LeftReleased || !input.LeftDown)) { input.LeftReleased = false; var to = _at ?? f; if (Vector2.Distance(f, to) < 2) to = f; _from = null; Put(c, k, Plan(k, f, to), true); }
        if (input.LeftDown) input.LeftDown = false;
    }

    /// <summary>The take-down tool: a click takes down the pole nearest it (the rules look within 3 m); right click or Esc ends it.</summary>
    private void TakeDown(PlayContext c, PlayInput input)
    {
        if (input.Take("Escape") || input.RightPressed && !input.OverPanel) { input.RightPressed = false; _takeDown = false; return; }
        if (input.LeftPressed && !input.OverPanel && c.Ground(input.Mouse) is { } at) { input.LeftPressed = false; c.Battle.Give(new Order(OrderKind.Remove, -1, at.X, at.Y, What: Dirtside.Sim.Battle.BattleSim.TakeDownPole)); c.Deeds.Did("take down pole"); }
        if (input.LeftDown) input.LeftDown = false;
    }

    /// <summary>The power view is shown: Alt held, a power thing in hand or chosen, or the take-down tool.</summary>
    private bool PowerViewOn(PlayContext c)
    {
        if (_alt || _takeDown || _open && _tab == 1) return true; if (Planned(c) is { } k && IsPower(k.Does)) return true;
        return c.ChosenBuilding >= 0 && _war!.Building(c.ChosenBuilding, out var b) && b.Kind < _every.Count && IsPower(_every[b.Kind].Does);
    }

    /// <summary>The spacing of a dragged line of poles of this kind: as the rules space them.</summary>
    private float Spacing(PlayContext c, in BuildingInfo k) => c.Battle is Dirtside.Sim.Battle.BattleSim s ? s.PoleSpacing(k.Number) : 10;
    private float SupplyHalf(PlayContext c, byte size) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? (size switch { 1 => d.Power.MediumPole, 2 => d.Power.BigPole, _ => d.Power.SmallPole }).Supply / 2 : 3.75f;
    private float WireOf(PlayContext c, in BuildingInfo k) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? (k.Name switch { "medium_pole" => d.Power.MediumPole, "big_pole" => d.Power.BigPole, _ => d.Power.SmallPole }).Wire : 10;
    private static byte SizeOf(in BuildingInfo k) => k.Name switch { "medium_pole" => 1, "big_pole" => 2, _ => 0 };

    private void AskNet()
    {
        if (_war!.Tick - _netAt < 10 && _war.Tick >= _netAt) return; _netAt = _war.Tick; _polesN = _war.CopyPoles(_poles); _gridsN = _war.CopyGrids(_grids);
    }

    /// <summary>Each pole's supply square, tinted by its grid (grey: rising or on no grid), near the middle of the window; "Grid: 640 of 900 kW" over every steam engine.</summary>
    private void PowerView(PlayContext c, IUi ui)
    {
        AskNet(); var mid = c.Ground(ui.Size / 2) ?? Vector2.Zero; const float near = 900;
        for (var i = 0; i < _polesN; i++)
        {
            ref var p = ref _poles[i]; if (MathF.Abs(p.X - mid.X) > near || MathF.Abs(p.Z - mid.Y) > near) continue; var ink = p.Grid >= 0 && p.Built >= 1 ? GridInk[p.Grid % GridInk.Length] : NoGrid; var h = SupplyHalf(c, p.Size);
            Square(ui, new Vector2(p.X, p.Z), h, ink with { W = 0.55f }, 1.5f); ui.Ring(new Vector2(p.X, p.Z), 0.6f, ink, 2);
        }
        var n = _war!.CopyBuildings(_all); var kinds = _every; // as last asked: BuildingKinds makes a new list each call
        for (var i = 0; i < n; i++)
        {
            ref var b = ref _all[i]; if (b.Side != Side.Humans || b.Ruin || b.Built < 1 || b.Kind >= kinds.Count || kinds[b.Kind].Does != Purpose.SteamEngine) continue; var g = _war.GridOf(b.Number);
            var (words, label) = EngineWords(b.Number, g); c.Labels.Say(ui, label, new Vector2(b.X, b.Z), kinds[b.Kind].Height + 2, Labels.Trouble, words, g >= 0 ? GridInk[g % GridInk.Length] : NoGrid, 14);
        }
    }

    /// <summary>"Grid: 640 of 900 kW" (asked of given), with the share when it falls short; made again only when the numbers change.</summary>
    private (string Words, string Key) EngineWords(int engine, int g)
    {
        int supply = -1, demand = -1, share = -1; if ((uint)g < (uint)_gridsN) { supply = (int)MathF.Round(_grids[g].SupplyKw); demand = (int)MathF.Round(_grids[g].DemandKw); share = (int)(_grids[g].Share * 100); }
        var had = _engineWords.TryGetValue(engine, out var w); if (had && w.Supply == supply && w.Demand == demand && w.Share == share) return (w.Words, w.Key);
        var words = g < 0 ? "Not on a grid: put a pole beside it" : $"Grid: {demand} of {supply} kW{(share < 100 ? $", everything at {share}%" : "")}"; var key = had ? w.Key : "power " + engine;
        _engineWords[engine] = (supply, demand, share, words, key); return (words, key);
    }

    private static void Square(IUi ui, Vector2 at, float h, Vector4 ink, float width)
    {
        Vector2 a = at + new Vector2(-h, -h), b = at + new Vector2(h, -h), c = at + new Vector2(h, h), d = at + new Vector2(-h, h); ui.Line(a, b, ink, width); ui.Line(b, c, ink, width); ui.Line(c, d, ink, width); ui.Line(d, a, ink, width);
    }

    /// <summary>The poles in hand: where each would go (one, or a line from where the left button went down), its supply square, its wire reach, and the rules' words.</summary>
    private void PoleGhost(PlayContext c, IUi ui, in BuildingInfo k)
    {
        if (_at is not { } here) return; var a = _from ?? here; var o = Plan(k, a, here); var key = $"{o.X:0.0} {o.Z:0.0} {o.ToX:0.0} {o.ToZ:0.0} {k.Number}";
        if (key != _guessKey || _war!.Tick % 10 == 0) { _guessKey = key; _guess = _war!.CanBuild(o); }
        var ok = _guess.Can && _guess.CanPay; var ink = ok ? Can : Cannot; Span<Vector2> at = stackalloc Vector2[64]; var n = LineDraw.Poles(a, here, Spacing(c, k), at); var h = SupplyHalf(c, SizeOf(k));
        for (var i = 0; i < n; i++) { ui.Ring(at[i], 0.8f, ink, 3); Square(ui, at[i], h, ink with { W = 0.5f }, 1.5f); if (i > 0) ui.Line(at[i - 1], at[i], ink with { W = 0.7f }, 1.5f); }
        ui.Ring(here, WireOf(c, k), Ui.Bone with { W = 0.35f }, 1.5f); // how far its wires reach
        var words = !_guess.Can ? _guess.Why : !_guess.CanPay ? Price(k.Cost, "Not enough: needs ") : n > 1 ? $"{n} {k.Shown.ToLowerInvariant()}s: {Price(k.Cost)} each, each rises in {k.Seconds:0} s" : $"{k.Shown}: {Price(k.Cost)}. Drag for a line. It rises in {k.Seconds:0} s";
        c.Labels.Say(ui, "plan", here, MathF.Max(2, k.Height) + 1, Labels.Chosen, words, ok ? Ui.Bone : Cannot with { Y = 0.45f, Z = 0.3f }, 15);
    }

    public void Dispose() { }
}
