using System.Numerics;
using Dirtside.Sim;
using BattleDrawing = Dirtside.Sim.Battle.BattleData.DrawingData;

namespace Dirtside.Play;

/// <summary>
/// The build bar (B, docs/CONTROLS.md 2): every kind of building our side may put down, each on a letter that avoids W A S D, Q, E and Y. v0.1.1 (item 19): one list, no tabs,
/// only kinds whose research is done, the most used first; no Make list (the ship and the works make things in their own panels).
/// A letter or click picks a building up; nothing is paid until the click on the ground. The ghost follows the mouse, red with the rules' reason (<see cref="IWar.CanBuild"/>) where it can't stand.
/// R turns it a quarter, Shift+R back. Build 5 (item 9, b5-ghosts): what is in hand is shown as itself, a ghost of the building as it will stand (<see cref="Places.GhostPass"/>):
/// green where it may go, red with the reason where not, amber where it would wait for goods (it may be put down before it can be paid: it waits, like Factorio's blueprints);
/// free buildings snap to war.json drawing.grid. v0.1.1 (A3.5, item 12, the owner): no rows of copies; Shift+click places another and keeps it in hand; holding right and dragging turns
/// the ghost's front towards the drag, a quick right click puts it back; a mine off its ore is red and never ordered (the rules refuse it). Ordered ghosts that wait for goods flash an
/// icon; its own label says what it waits for (lines: the hover here). Pointing outside our influence shows its edge (<see cref="InfluenceLine"/>). Banks and trench lines are drawn (Build 3, item 14): click where they begin, then each click puts a piece down and the
/// next starts from its end. Ends snap onto our lines of the same kind (war.json drawing), Shift turns the piece in steps from the one before, Ctrl snaps nothing;
/// right click or Esc ends the chain, and again puts the tool away. It only asks the rules and gives orders.
/// Build 4 power (the power track; v0.1.1: in the one list, no tabs): the offshore pump, pipe, boiler, steam engine and the three poles. A pole goes down with a click, or a dragged line of them spaced at
/// its wire reach; pipes are drawn like trench lines. "Take down a pole" removes the pole nearest a click. The power view (each pole's supply square tinted by its grid, the wire reach
/// round a pole in hand, "Grid: 640 of 900 kW" over steam engines) shows while a power thing is in hand or chosen, and while Alt is held.
/// Build 4 yards (the yards-look track, item 8, plan Q 3.8): the belt, arm, yard box, electric mine, electric furnace and hand furnace. Belts go down Factorio's way: click
/// for one tile (R turns it), or hold the left button and drag over the grid for an L of belt that follows the mouse (first along the way the mouse first went, then the other way); dragging
/// over belts that run another way turns them. Arms, yard boxes and electric machines snap to the yard's cells and R turns them a quarter. "Deconstruct" (Build 5: was "Take up belts and arms") removes what lies in a
/// dragged square. While a works thing is in hand the power view shows too, with each stretch of belt green while it runs and red while it stands without power,
/// and each arm a ring of the same; the yards' edges show while a belt or grid building is in hand.
/// </summary>
public sealed class WarBar : IPlayPart
{
    /// <summary>The bar's letters, in the order of the kinds. None of W A S D, Q, E, Y (the view and Stop work always), B is the bar itself.</summary>
    public static readonly string[] Letters = ["R", "T", "F", "G", "H", "J", "Z", "X", "C", "V", "N", "M"];
    private const float TurnStep = MathF.PI / 2, DragPixels = 9; // Build 5 (owner): R turns a ghost 90 degrees, Shift+R back
    private static readonly Vector4 Can = new(0.30f, 0.85f, 0.30f, 1), Cannot = new(0.95f, 0.10f, 0.05f, 1), Dark = new(0.004f, 0.004f, 0.005f, 0.92f);

    private readonly IWar? _war; private readonly List<BuildingInfo> _kinds = []; private readonly BuildingNow[] _all = new BuildingNow[1300];
    private bool _open; private float _yaw = -MathF.PI / 2, _now, _saidUntil; private Vector2? _at, _from; private BuildGuess _guess; private string _said = "", _guessKey = ""; private long _asked = -100; private int _chosenWas = -1, _countWas;
    // Drawing lines: the previous piece's way, whether the start is a joint (chained or snapped), how the end snapped, Shift held, our lines' ends of this kind.
    private Vector2? _before; private bool _fromJoint, _straight; private SnapTo _endSnap; private readonly (Vector2 A, Vector2 B)[] _ends = new (Vector2, Vector2)[1300]; private int _endsN; private long _endsAt = -100; private int _endsKind = -1;
    private readonly PatchNow[] _patches = new PatchNow[512]; private int _patchesN; private long _patchesAt = -100;
    // Build 4 power: the kinds in the menu, the take-down tool, Alt held; the net as last asked (each half second), and the engines' words.
    // v0.1.1 (item 19, the owner): one list, no tabs: only kinds whose research is done, the most used first (how many of each we have, ordered, standing or laid on a yard).
    private readonly List<BuildingInfo> _shown = []; private readonly int[] _used = new int[256]; private readonly Comparison<BuildingInfo> _byUse; private bool _takeDown, _alt; private readonly PowerPoleView[] _poles = new PowerPoleView[2000]; private int _polesN;
    private readonly PowerView[] _grids = new PowerView[512]; private int _gridsN; private long _netAt = -100; private readonly Dictionary<int, (int Supply, int Demand, int Share, string Words, string Key)> _engineWords = []; private IReadOnlyList<BuildingInfo> _every = [];
    private static readonly Vector4[] GridInk = [new(0.35f, 0.75f, 0.95f, 1), new(0.95f, 0.80f, 0.25f, 1), new(0.55f, 0.90f, 0.45f, 1), new(0.90f, 0.50f, 0.85f, 1), new(0.95f, 0.55f, 0.35f, 1), new(0.60f, 0.65f, 0.98f, 1)];
    private static readonly Vector4 NoGrid = new(0.55f, 0.53f, 0.48f, 1);
    // Build 4 yards: the belt being dragged (its first cell, which way the L goes first), a clicked belt's way (R), the take-up tool, the yards and their belts and arms as last asked.
    private (int X, int Z)? _beltA; private Vector2 _beltCorner; private bool? _xFirst; private byte _beltDir = 1; private bool _takeUp; private readonly DeconstructTool _decon = new(); /* Build 5 (item 11): smart Deconstruct (DeconstructTool.cs) */ private readonly (int AX, int AZ, int BX, int BZ, byte Dir)[] _pieces = new (int, int, int, int, byte)[2];
    private readonly YardView[] _yards = new YardView[16]; private int _yardsN; private readonly LaneStrip[] _lanes = new LaneStrip[16384]; private int _lanesN; private readonly YardThing[] _gridThings = new YardThing[24576]; private int _gridThingsN; private long _yardsAt = -100;
    private readonly BuildGuess[] _pieceGuess = new BuildGuess[2]; private string _beltKey = "";
    // Build 5 (item 9, b5-ghosts): the influence edge, ours ordered and waiting, the builders' reach.
    // v0.1.1 (A3.5, the owner): no rows of copies. Holding right and dragging aims the front (_rightAt: where right went down on the window; _aimAt: where the ghost stays while it turns).
    private Vector2? _rightAt, _aimAt; private bool _aiming; private readonly InfluenceLine _edge = new(); private Func<float, float, float>? _depthOf; private float _drawnAt;
    // v0.1.1 (A3 notes 15 and 29): the ghost's words, at most three short lines (name and price; the ore under a mine; what it would wait for). The goods held, as last asked.
    private string _say1 = "", _say2 = "", _say3 = "", _sayAll = ""; private Cost? _sayCost; private float _saySeconds; // v0.1.1 (cards, A4): the first line's price drawn as icons; _sayAll: the same in words, for a window with no icons
    private readonly StockNow[] _stocks = new StockNow[32]; private int _stocksN; private long _stocksAt = -100;
    private readonly CostCard.Stock _have = new(); // v0.1.1 (cards): what is in store, for the red numbers on the tiles and the card
    private readonly BuildingNow[] _mine = new BuildingNow[1300]; private int _mineN; private long _mineAt = -100; private static readonly Vector4 Waits = new(0.95f, 0.70f, 0.20f, 1); private Vector2 _mouse; private bool _overPanel;
    /// <summary>Kinds that stand on a yard's cells, facing one of four ways (the belt is drawn, not put). v0.1.1 (A5): the advanced furnace too.</summary>
    public static bool IsGrid(Purpose p) => p is Purpose.Arm or Purpose.ElectricMine or Purpose.ElectricFurnace or Purpose.AdvancedFurnace;
    /// <summary>Kinds that need power (the power view shows with them).</summary>
    private static bool IsPowered(Purpose p) => p is Purpose.Belt or Purpose.Arm or Purpose.ElectricMine or Purpose.ElectricFurnace or Purpose.AdvancedFurnace;
    /// <summary>The power net's own kinds (the power view shows with them).</summary>
    public static bool IsPower(Purpose p) => p is Purpose.PowerPole or Purpose.Pipe or Purpose.Pump or Purpose.Boiler or Purpose.SteamEngine;

    public string Name => "Building";
    /// <summary>Before the commands (60): while the bar is open its letters are its own.</summary>
    public int Order => 50;
    /// <summary>The bar is open.</summary>
    public bool Open => _open;
    /// <summary>What the rules said about the place under the mouse, for the tests.</summary>
    public BuildGuess Guess => _guess;

    public WarBar(PlayContext c) { _war = c.War; _byUse = (a, b) => (uint)a.Number < (uint)_used.Length && (uint)b.Number < (uint)_used.Length && _used[a.Number] != _used[b.Number] ? _used[b.Number].CompareTo(_used[a.Number]) : a.Number.CompareTo(b.Number); }

    /// <summary>The kinds of building, asked again (every two seconds, every half second while the menu is open, and when it opens). The menu's list is made again with them,
    /// except that an open menu keeps its order unless research added a kind (nothing jumps under the mouse).</summary>
    private void Look()
    {
        _kinds.Clear(); if (_war is null) return; _asked = _war.Tick;
        _every = _war.BuildingKinds; foreach (var k in _every) if (k.Side == Side.Humans && k.CanBuild) _kinds.Add(k);
        if (!_open || Available() != _shown.Count) Shown();
    }
    private int Available() { var n = 0; foreach (var k in _kinds) if (k.Locked == "" && k.By(_for)) n++; return n; }

    /// <summary>v0.1.1 (item 19, the owner): the menu's one list: every kind this builder may build whose research is done (locked ones are hidden; ones not yet paid for show,
    /// their orders wait for goods), the most used first, then in war.json's order.</summary>
    private void Shown()
    {
        _shown.Clear(); foreach (var k in _kinds) if (k.Locked == "" && k.By(_for)) _shown.Add(k); if (_war is null || _shown.Count < 2) return;
        Array.Clear(_used); var n = _war.CopyBuildings(_all); for (var i = 0; i < n; i++) { ref var b = ref _all[i]; if (b.Side == Side.Humans && !b.Ruin && (uint)b.Kind < (uint)_used.Length) _used[b.Kind]++; }
        AskYards(); for (var i = 0; i < _gridThingsN; i++) if ((uint)_gridThings[i].Kind < (uint)_used.Length) _used[_gridThings[i].Kind]++;
        _shown.Sort(_byUse);
    }
    /// <summary>The menu opens: what is available is asked again at once (a kind researched a moment ago is there).</summary>
    private void OpenMenu(PlayContext c) { _open = true; Look(); Shown(); c.Deeds.Did("open build"); }
    /// <summary>Build 5 (item 4): whose menu it is, from the command panel (PlayContext.Builder): "engineers" (also with nothing in hand), "plough" (the Construction Vehicle: the same list),
    /// "workers" or "squad" (a rifle squad: no menu, its Trench button takes the trench line). Each list is the kinds whose war.json "builtBy" names that builder.</summary>
    private string _for = "engineers"; private float _barH;
    private BuildingInfo? Planned(PlayContext c) { foreach (var k in _kinds) if (k.Number == c.Planning) return k; return null; }
    private void Say(string words) { _said = words; _saidUntil = _now + 3.5f; }

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; _mouse = input.Mouse; _overPanel = input.OverPanel; if (c.Planning < 0 || c.MapOpen || c.Direct != DirectView.None) Places.GhostHand.Clear(); if (_war is null || c.War is null) return; if (_kinds.Count == 0 || _war.Tick - _asked >= (_open ? 10 : 40) || _war.Tick < _asked) Look();
        _alt = input.Alt; var bar = c.Map["build"]; var lineHand = c.Planning >= 0 && Planned(c)?.Does.IsLine() == true; if (input.Alt || input.Ctrl && !lineHand) { c.BarOpen = _open && c.Planning < 0; return; } // Ctrl while drawing a line: no snapping
        // The bar closes by itself when the selection changes.
        var count = c.Chosen.Count; if (_open && c.Planning < 0 && (c.ChosenBuilding != _chosenWas || count != _countWas) && (count > 0 || c.ChosenBuilding >= 0)) _open = false; _chosenWas = c.ChosenBuilding; _countWas = count;
        var builder = c.Builder is "plough" or "workers" or "squad" ? c.Builder : "engineers"; if (builder != _for) { _for = builder; _barH = 0; if (c.Planning < 0) _open = false; Shown(); }
        var asks = c.PanelAsks; c.PanelAsks = ""; // the command panel's Build, Trench and Deconstruct buttons (CommandPanel.cs)
        if (asks == "trench" || asks == "build" && _for == "squad") Trench(c); else if (asks == "build") { if (c.Planning >= 0) Drop(c); if (_open) _open = false; else OpenMenu(c); } else if (asks == "deconstruct") Deconstruct(c);
        if (!input.Ctrl && input.Take(bar)) { if (c.Planning >= 0) Drop(c); else if (_for == "squad") Trench(c); else if (_open) _open = false; else OpenMenu(c); } // v0.1.1 (A3 note 12): B with nothing in hand opens the menu; the Build button is the panel's own
        if (!input.Ctrl && c.Planning < 0 && c.Direct == DirectView.None && !(_open && Letters.Contains(c.Map["deconstruct"])) && input.Take(c.Map["deconstruct"])) // Build 5: the take-up tool's key opens Deconstruct (the place-rules track makes it smart)
            Deconstruct(c);
        if (c.Planning >= 0) Place(c, input);
        else if (_takeDown) TakeDown(c, input);
        else if (_takeUp) TakeUp(c, input);
        else if (_open)
        {
            if (input.Take("Escape")) _open = false;
            for (var i = 0; i < Letters.Length; i++) if (input.Take(Letters[i]) && i < _shown.Count) Pick(c, _shown[i]); // the bar's letters are its own while it is open, used or not
            if (input.RightPressed && !input.OverPanel) { _open = false; input.RightPressed = false; }
        }
        c.BarOpen = _open && c.Planning < 0;
    }

    /// <summary>The take-up tool (U, or the panel's Deconstruct), on or off.</summary>
    private void Deconstruct(PlayContext c) { if (c.Planning >= 0) Drop(c); _takeUp = !_takeUp; if (_takeUp) { _open = true; _takeDown = false; Say("Deconstruct"); } }
    /// <summary>A rifle squad's Trench: the trench line in hand at once; their own engineer digs what is drawn.</summary>
    private void Trench(PlayContext c) { foreach (var k in _kinds) if (k.Does == Purpose.Trench && k.By("squad")) { Pick(c, k); Say("Click where the trench begins, then each piece"); return; } }

    private void Pick(PlayContext c, in BuildingInfo k)
    {
        if (k.Locked != "") { Say($"Needs research: {k.Locked}"); return; } _takeDown = false; _takeUp = false; c.Planning = k.Number; EndLine(); EndAim(); c.Deeds.Did("pick " + k.Name);
    }
    private void Drop(PlayContext c) { c.Planning = -1; EndLine(); EndAim(); _beltA = null; _xFirst = null; Places.GhostHand.Clear(); }
    private void EndAim() { _rightAt = null; _aimAt = null; _aiming = false; }
    private void EndLine() { _from = null; _before = null; _fromJoint = false; _endSnap = SnapTo.None; }

    /// <summary>A building in hand: the ghost follows the mouse until a left click puts it down.</summary>
    private void Place(PlayContext c, PlayInput input)
    {
        if (Planned(c) is not { } k) { Drop(c); return; }
        if (k.Does == Purpose.PowerPole) { PlacePoles(c, k, input); return; }
        if (k.Does == Purpose.Belt) { PlaceBelt(c, k, input); return; }
        var grid = IsGrid(k.Does);
        var line = k.Does.IsLine();
        if (input.Take("Escape")) { EndAim(); if (line && _from is not null) EndLine(); else Drop(c); return; }
        if (line && input.RightPressed && !input.OverPanel) { input.RightPressed = false; if (_from is not null) EndLine(); else Drop(c); return; } // a line: first the chain ends, then the tool goes
        if (!line && Turn(c, input, grid)) return; // v0.1.1 (A3.5): hold right and drag aims the front; a quick right click puts it back
        if (!input.Ctrl && input.Take("R")) { var way = input.Shift ? -1 : 1; _yaw = grid ? (LineDraw.DirOf(_yaw) + 4 + way) % 4 * MathF.PI / 2 : _yaw + way * TurnStep; } // Build 5: R a quarter on, Shift+R a quarter back
        _at = input.OverPanel ? null : c.Ground(input.Mouse); _straight = line && input.Shift; if (line) Aim(c, k, input); else if (!grid && _at is { } free) _at = LineDraw.OnGrid(free, Drawing(c).Grid); // Build 5: free buildings on the world grid
        if (_aimAt is { } held) _at = held; // turning: the ghost stays where right went down
        if (input.LeftPressed && !input.OverPanel && _at is { } here && !_aiming)
        {
            input.LeftPressed = false; if (line) { if (_from is null) { _from = here; _fromJoint = _endSnap != SnapTo.None; return; } PutLine(c, k, _from.Value, here); return; }
            Put(c, k, Plan(k, here, here + Ahead(_yaw) * 10, grid ? LineDraw.DirOf(_yaw) : (byte)0), input.Shift); // v0.1.1 (A3.5, the owner): one click, one building; Shift+click keeps it in hand for another. A drag lays no copies
        }
        if (input.LeftReleased) input.LeftReleased = false; if (input.LeftDown) input.LeftDown = false;
    }

    /// <summary>v0.1.1 (A3.5, item 12, the owner): the right button with a building (not a line) in hand. Held and dragged past DragPixels, the ghost stays where it went down and turns
    /// its front (the door arrow) towards the mouse: any angle, or quarter turns for kinds on a yard's grid. Let go: it stays turned and follows the mouse again. A quick right click
    /// (no drag) puts it back, as before. True: the building was put back.</summary>
    private bool Turn(PlayContext c, PlayInput input, bool grid)
    {
        if (input.RightPressed && !input.OverPanel) { input.RightPressed = false; _rightAt = input.Mouse; _aiming = false; _aimAt = _at ?? c.Ground(input.Mouse); } // the ghost stays where it was (or under the mouse, just off a panel)
        if (_rightAt is not { } down) return false;
        if (!_aiming && Vector2.Distance(down, input.Mouse) > DragPixels && _aimAt is not null) _aiming = true;
        if (_aiming && _aimAt is { } anchor && !input.OverPanel && c.Ground(input.Mouse) is { } m && Vector2.DistanceSquared(m, anchor) > 0.25f)
        {
            var yaw = MathF.Atan2(m.X - anchor.X, m.Y - anchor.Y); _yaw = grid ? LineDraw.DirOf(yaw) * MathF.PI / 2 : yaw; // the front faces the drag
        }
        var up = input.RightReleased || !input.RightDown; input.RightReleased = false; input.RightDown = false;
        if (!up) return false;
        var turned = _aiming; EndAim(); if (turned) return false;
        Drop(c); return true; // a quick right click: put back
    }

    private static Vector2 Ahead(float yaw) => new(MathF.Sin(yaw), MathF.Cos(yaw));
    private static Order Plan(in BuildingInfo k, Vector2 at, Vector2 to, byte dir = 0) => new(OrderKind.Build, -1, at.X, at.Y, to.X, to.Y, k.Number, Dir: dir);

    /// <summary>The numbers for drawing lines: as the battle goes by them now (settings), else war.json's.</summary>
    private static BattleDrawing Drawing(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Drawing : DefaultDrawing;
    private float _step = 10, _least = 6; // metres a line's price is for (war.json builders.lineStep); Build 5: a shorter leftover joins the stretch before (builders.stretchLeast)
    private static readonly BattleDrawing DefaultDrawing = new();

    /// <summary>Where the piece being drawn ends: Shift turns it in steps from the piece before (or the screen's up), then, unless Ctrl, the end snaps onto our lines of the same kind.</summary>
    private void Aim(PlayContext c, in BuildingInfo k, PlayInput input)
    {
        _endSnap = SnapTo.None; if (c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } data }) { _step = MathF.Max(1, data.Builders.LineStep); _least = data.Builders.StretchLeast; } if (_at is not { } raw) return; var d = Drawing(c);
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
        var line = k.Does.IsLine(); var g = _war!.CanBuild(o); _guess = g; if (!g.Can) { Say(g.Why); if (g.Outside) _edge.Flash(InterfaceData.Now.Influence.Flash); if (!line) _from = null; return false; }
        // Build 5 (the owner): no refusal for want of goods: it is ordered and waits for them, like Factorio's blueprints.
        c.Battle.Give(o with { Group = Diggers(c, k) }); c.Deeds.Did("place " + k.Name); if (!g.CanPay) Say(WaitingFor(k.Cost)); if (!line) _from = null; if (!more) { Drop(c); _open = false; } return true;
    }

    /// <summary>v0.1.1 (A3 note 29): "Waiting for iron", or "Waiting for iron and copper", for the goods of a price we don't hold enough of now ("Waiting for goods" when the store counts it as held).</summary>
    private string WaitingFor(Cost cost, int times = 1)
    {
        if (_war!.Tick - _stocksAt >= 10 || _war.Tick < _stocksAt) { _stocksAt = _war.Tick; _stocksN = _war.CopyStocks(Side.Humans, _stocks); }
        Span<Good> shortOf = stackalloc Good[8]; var n = 0;
        foreach (var g in (ReadOnlySpan<Good>)[Good.Iron, Good.Copper, Good.Coal, Good.Food, Good.Howitzer, Good.Mortar, Good.Steel])
        {
            var need = cost[g] * times; if (need <= 0) continue; var has = 0; for (var i = 0; i < _stocksN; i++) if (_stocks[i].Good == g) has += _stocks[i].Has; if (has < need && n < shortOf.Length) shortOf[n++] = g;
        }
        if (n == 0) return "Waiting for goods"; var s = "Waiting for "; for (var i = 0; i < n; i++) s += (i == 0 ? "" : i == n - 1 ? " and " : ", ") + _war.NameOf(shortOf[i]).ToLowerInvariant(); return s;
    }
    /// <summary>Build 4 (the owner: workers dig too): a bank or trench line goes to the workers when "Workers dig it" is chosen, else to the chosen Engineers or whoever is free.</summary>
    private bool _byHands;
    private int Diggers(PlayContext c, in BuildingInfo k) => (_for == "workers" || _byHands && _for == "engineers") && k.Does.IsDug() && _war is { WorkersGroup: >= 0 and var hands } ? hands : _for == "squad" ? Squad(c) : Team(c);
    /// <summary>The first chosen rifle squad, or -1 (item 4: its Trench).</summary>
    private int Squad(PlayContext c) { if (c.Chosen.Count == 0) return -1; var n = _war!.CopyGroups(_teams); for (var i = 0; i < n; i++) if (_teams[i].Kind == GroupKind.Squad && _teams[i].Side == Side.Humans && c.Chosen.Contains(_teams[i].Number)) return _teams[i].Number; return -1; }

    /// <summary>The first chosen group of Engineers or Ploughs, or -1.</summary>
    private int Team(PlayContext c)
    {
        if (c.Chosen.Count == 0) return -1; var n = _war!.CopyGroups(_teams); for (var i = 0; i < n; i++) if (_teams[i].Kind is GroupKind.Engineers or GroupKind.Plough && _teams[i].Side == Side.Humans && c.Chosen.Contains(_teams[i].Number)) return _teams[i].Number; return -1;
    }

    /// <summary>v0.1.1 (cards, A4): the ghost's first line: its words, and its price drawn as icons after them (null: words only). The words-only copy is made here, when the line changes.</summary>
    private void Say1(string words, Cost? price = null, float seconds = 0)
    {
        if (words == _say1 && price == _sayCost && seconds == _saySeconds) return; _say1 = words; _sayCost = price; _saySeconds = seconds;
        _sayAll = price is not { } p ? words : $"{words} {Fallback.Price(p)}{(seconds > 0 ? $", {seconds:0} s" : "")}";
    }

    public void Draw(PlayContext c, IUi ui)
    {
        Places.GhostHand.Clear(); var dt = Math.Clamp(_now - _drawnAt, 0, 0.25f); _drawnAt = _now;
        if (_war is null || c.War is null || c.MapOpen || c.Direct != DirectView.None) return; // Build 5 (owner): hidden in first person, back on T
        if (_open || c.Planning >= 0) _have.Refresh(_war); // v0.1.1 (cards, A4.4): what is in store, for the red numbers on the tiles, the card and the placing label
        Waiting(c, ui); // Build 5: ordered ghosts that wait (a flashing icon) and what each waits for under the mouse
        if (PowerViewOn(c)) PowerView(c, ui); if (Planned(c) is { } k) { if (k.Does == Purpose.PowerPole) PoleGhost(c, ui, k); else if (k.Does == Purpose.Belt) BeltGhost(c, ui, k); else Ghost(c, ui, k); if (k.Does == Purpose.Belt || IsGrid(k.Does)) YardEdges(c, ui); } if (_takeUp) TakeUpGhost(c, ui); _decon.Marks(c, ui); Lines(ui); Edge(c, ui, dt);
        if (_open) Bar(c, ui); // v0.1.1 (A3 note 12): one Build button, the command panel's (and B); the separate "Build (B)" box is gone
        if (_now < _saidUntil) { var w = _said.Length * 7.6f + 28; var p = new Vector2(ui.Size.X / 2 - w / 2, ui.Size.Y - 330); ui.Box(p, new Vector2(w, 26), Dark, 4); c.Labels.Keep(p, new Vector2(w, 26)); ui.TextAt(p + new Vector2(w / 2, 13), _said, Cannot with { Y = 0.45f }, 15, true); }
    }

    /// <summary>The menu sits ABOVE the command panel (the owner), its width, growing upward; with nothing in hand, above the same corner. It scrolls when the window is short.</summary>
    private void Bar(PlayContext c, IUi ui)
    {
        if (_for == "squad") return; var wide = 4 * 92f + 22; var bottom = new Vector2(ui.Size.X - 164 - wide, ui.Size.Y - 8);
        if (ui is Ui u) { if (u.Where("orders.block", out var block)) { wide = block.Size.X; bottom = block.At - new Vector2(0, 6); } if (_barH <= 0 && u.Where("panel build", out var was)) _barH = was.Size.Y; }
        var room = MathF.Max(160, bottom.Y - 60); var tall = _barH > 0 ? MathF.Min(_barH, room) : 380; var at = new Vector2(bottom.X, bottom.Y - tall);
        if (ui.Panel("build", _for switch { "plough" => "Build: Construction Vehicle", "workers" => "Build: workers", _ => "Build" }, at, new Vector2(wide, _barH > room ? room : 0), false))
        {
            // v0.1.1 (item 19, A3 note 13, the owner): one list, no tabs, nothing locked shown, no Make list (units are made at the ship, recipes at each works).
            if (_for is "engineers" or "plough" or "workers") { ui.Call("build.takeup"); if (ui.Button(_takeUp ? "Deconstructing" : "Deconstruct", 176)) Deconstruct(c); } // Build 5 (item 11, the owner): one Deconstruct for everything
            ui.Text(Help(c), Ui.Dim, 14);
            // v0.1.1 (cards, A4 note 26, the owner): picture tiles, each with its name and price in icons (red where short) and its letter in the corner; resting the mouse on one shows its card
            // beside the bar, and the card of what is in hand stays there while placing.
            var inner = ui is Ui r ? r.Room : wide - 20; var across = Math.Max(1, (int)((inner + 7) / (UiStyle.Tile + 7))); var tile = MathF.Max(UiStyle.Tile, (inner - (across - 1) * 7) / across); float? inHand = null; var hovered = false;
            for (var i = 0; i < _shown.Count; i++)
            {
                var k = _shown[i]; if (i % across != 0) ui.SameLine(); ui.Call("build." + k.Name); var picture = CostCard.BuildingPicture(k.Name);
                if (ui is not Ui t) { if (ui.Tile(picture, k.Shown, tile)) Pick(c, k); continue; }
                if (t.Tile(picture, k.Shown, tile, null, k.Cost, _have.Have)) Pick(c, k);
                var spot = t.LastTile; if (i < Letters.Length) ui.TextAt(spot.At + new Vector2(5, 3), Letters[i], Ui.Glow, 12); if (k.Number == c.Planning) inHand = spot.At.Y;
                if (t.LastHover) { hovered = true; t.Card(picture, k.Shown, k.Means, k.Cost, k.Seconds, _have.Have, 0, null); }
            }
            if (!hovered && inHand is { } top && ui is Ui u2 && Planned(c) is { } p) u2.Card(CostCard.BuildingPicture(p.Name), p.Shown, p.Means, p.Cost, p.Seconds, _have.Have, 0, null, top);
            ui.Space(2);
            if (_for == "engineers" && c.Planning >= 0 && Planned(c) is { } dug && dug.Does.IsDug()) { ui.Call("build.diggers"); if (ui.Button(_byHands ? "Dug by: workers" : "Dug by: Engineers", 176)) { _byHands = !_byHands; Say(_byHands ? "Workers dig it" : "Engineers dig it"); } }
        }
        ui.EndPanel();
    }

    /// <summary>The menu's help line, short (A3 added point 12, note 29): what the mouse does with what is in hand.</summary>
    private string Help(PlayContext c) => Planned(c) is not { } k ? _for == "workers" ? "Pick a line" : "Pick a building"
        : k.Does == Purpose.Belt ? "Click: one tile. Drag: a line of belt. R: turn. Right click: put back"
        : k.Does == Purpose.PowerPole ? "Click: one pole. Drag: a line of poles. Right click: put back"
        : k.Does.IsLine() ? "Click where it begins, then each piece. Shift: straight. Ctrl: no snap. Right click: end"
        : "Click: place. Shift+click: place more. Right drag: turn. Right click: put back";
    /// <summary>A name made of words, for the tutorial: "Gun truck" is "gun_truck".</summary>
    public static string Key(string shown) => shown.ToLowerInvariant().Replace(' ', '_');

    /// <summary>Banks and trench lines still to be dug: a line on the ground, the dug part solid. The picture leaves lines out.</summary>
    private void Lines(IUi ui)
    {
        var n = _war!.CopyBuildings(_all); for (var i = 0; i < n; i++)
        {
            ref var b = ref _all[i]; if (b.Long <= 0 || b.Built >= 1 || b.Ruin || b.Side != Side.Humans) continue; var dir = new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); var a = new Vector2(b.X, b.Z) - dir * (b.Long / 2); var e = a + dir * b.Long;
            ui.Line(a, e, Can with { W = 0.45f }, 2); var n2 = Dirtside.Sim.Battle.LineStretches.Count(b.Long, _step, _least); // Build 5 (item 6): each finished stretch solid (any order: BuildingNow.Dug)
            for (var k = 0; k < n2; k++) { if ((b.Dug >> k & 1) == 0) continue; var (s0, s1) = Dirtside.Sim.Battle.LineStretches.Span(b.Long, _step, _least, k); ui.Line(a + dir * s0, a + dir * s1, Can, 4); }
        }
    }

    /// <summary>Build 5: the hand's look for the ghost pass: green (may go), amber (would wait for goods), red (refused).</summary>
    private static Places.GhostHand.Look LookOf(in BuildGuess g) => !g.Can ? Places.GhostHand.Look.Refused : !g.CanPay ? Places.GhostHand.Look.Waiting : Places.GhostHand.Look.Good;
    private static Vector4 InkOf(in BuildGuess g) => !g.Can ? Cannot : !g.CanPay ? Waits : Can;

    /// <summary>The building in hand: its ghost (the ghost pass draws the building itself; here its footprint on the ground, green, amber or red) and the rules' reason beside it.
    /// Lines: the piece being drawn.</summary>
    private void Ghost(PlayContext c, IUi ui, in BuildingInfo k)
    {
        if (_at is not { } here) return; var line = k.Does.IsLine(); var a = _from ?? here; var grid = IsGrid(k.Does);
        if (!line && !grid) { FreeGhost(c, ui, k, a, here); return; }
        var o = line ? _from is null ? Plan(k, a, here) : LinePlan(k, a, here) : Plan(k, a, a + Ahead(_yaw) * 10, grid ? LineDraw.DirOf(_yaw) : (byte)0);
        var key = $"{o.X:0.0} {o.Z:0.0} {o.ToX:0.0} {o.ToZ:0.0} {k.Number}"; if (key != _guessKey || _war!.Tick % 10 == 0) { _guessKey = key; _guess = _war!.CanBuild(o); Words(k, a, here, line); }
        var ink = InkOf(_guess);
        if (line)
        {
            Places.GhostHand.Add(k.Number, o.X, o.Z, o.ToX, o.ToZ, 0, LookOf(_guess));
            ui.Line(a, here, ink, 4); if (_from is null) ui.Ring(here, 1.5f, ink, 2); if (_endSnap != SnapTo.None) ui.Ring(here, 2.2f, Ui.Bone, 2.5f); // the snap: a ring where it joins
            if (_straight && _from is { } f && _before is { } way) for (var i = 0; i < 10; i++) ui.Line(f + way * (i * 4), f + way * (i * 4 + 2), Ui.Bone with { W = 0.5f }, 1.5f); // straight on from the piece before
        }
        else
        {
            // On the yard's cells, as the rules will snap it: its square, the cells' lines inside it, and an arrow out of its front.
            var dir = LineDraw.DirOf(_yaw); var corner = YardCorner(c, a); var (mid, ex, ez) = LineDraw.Snapped(a, corner, k.HalfWide, k.HalfDeep, dir); var f = Ahead(dir * MathF.PI / 2);
            Places.GhostHand.Add(k.Number, mid.X, mid.Y, mid.X, mid.Y, dir * MathF.PI / 2, LookOf(_guess));
            Rect(ui, mid - new Vector2(ex, ez), mid + new Vector2(ex, ez), ink, 3); for (var x = mid.X - ex + LineDraw.Cell; x < mid.X + ex - 0.1f; x += LineDraw.Cell) ui.Line(new(x, mid.Y - ez), new(x, mid.Y + ez), ink with { W = 0.35f }, 1); for (var z = mid.Y - ez + LineDraw.Cell; z < mid.Y + ez - 0.1f; z += LineDraw.Cell) ui.Line(new(mid.X - ex, z), new(mid.X + ex, z), ink with { W = 0.35f }, 1);
            var reach = (dir & 1) == 0 ? ez : ex; Arrow(ui, mid, f, reach + 1.2f, ink); if (k.Does == Purpose.Arm) Arrow(ui, mid - f * LineDraw.Cell, f, LineDraw.Cell * 0.8f, ink with { W = 0.5f }); // an arm: from the tile behind to the tile ahead
        }
        Reach(c, ui); Blocker(ui, _guess); SayPlan(c, ui, here, MathF.Max(2, k.Height) + 1);
    }

    /// <summary>v0.1.1 (A3 note 15): the ghost's one label, in short lines (_say1, _say2, _say3): white, or red with the rules' reason; a waiting line amber.</summary>
    private void SayPlan(PlayContext c, IUi ui, Vector2 map, float lift) => SayPlan(c, ui, map, lift, _guess.Can);
    private void SayPlan(PlayContext c, IUi ui, Vector2 map, float lift, bool can)
    {
        var ink = can ? Ui.Bone : Cannot with { Y = 0.45f, Z = 0.3f };
        if (ui is not Ui u) { ui.Word(map, lift, _sayAll, ink, 15); if (_say2 != "") ui.Word(map, lift, _say2, ink, 14); if (_say3 != "") ui.Word(map, lift, _say3, Waits, 14); return; }
        if (u.Project is not { } project || !project(map, lift, out var at) || at.X < -50 || at.Y < -20 || at.X > ui.Size.X + 50 || at.Y > ui.Size.Y + 50) return;
        Span<LabelLine> lines = [new LabelLine(_say1, ink, 15, _sayCost, _saySeconds, _have.Have), new LabelLine(_say2, _say2.StartsWith("Waiting for", StringComparison.Ordinal) ? Waits : ink, 14), new LabelLine(_say3, Waits, 14)];
        var n = _say3 != "" ? 3 : _say2 != "" ? 2 : 1; c.Labels.Say("plan", at, Labels.Chosen, lines[..n]);
    }

    /// <summary>X 9.3: what stands in the way (<see cref="BuildGuess.Blocker"/>, the rules' answer) outlined in red.</summary>
    private void Blocker(IUi ui, in BuildGuess g)
    {
        if (g.Can || g.Blocker < 0) return;
        for (var i = 0; i < _mineN; i++)
        {
            ref var b = ref _mine[i]; if (b.Number != g.Blocker || (uint)b.Kind >= (uint)_every.Count) continue; var k = _every[b.Kind]; var f = Ahead(b.Yaw); var r = new Vector2(f.Y, -f.X); var p = new Vector2(b.X, b.Z);
            float w = b.Long > 0 ? MathF.Max(1, k.HalfWide) : MathF.Max(1, k.HalfWide) + 0.3f, d = b.Long > 0 ? b.Long / 2 : MathF.Max(1, k.HalfDeep) + 0.3f; Span<Vector2> q = [p - r * w - f * d, p + r * w - f * d, p + r * w + f * d, p - r * w + f * d];
            for (var j = 0; j < 4; j++) ui.Line(q[j], q[(j + 1) & 3], Cannot, 4); return;
        }
    }

    /// <summary>A free building in hand: its footprint (its edge, the keep-clear dashes, an arrow out of its door), its ghost, and the words. v0.1.1 (A3.5): one ghost, never a row;
    /// while the right button turns it, it stands where the button went down.</summary>
    private void FreeGhost(PlayContext c, IUi ui, in BuildingInfo k, Vector2 a, Vector2 here)
    {
        var p = here; var key = $"{p.X:0.0} {p.Y:0.0} {_yaw:0.00} {k.Number}";
        if (key != _guessKey || _war!.Tick % 10 == 0) { _guessKey = key; _guess = _war!.CanBuild(Plan(k, p, p + Ahead(_yaw) * 10)); Words(k, p, p, false); }
        var fw = Ahead(_yaw); var r = new Vector2(fw.Y, -fw.X); float w = MathF.Max(1, k.HalfWide), d = MathF.Max(1, k.HalfDeep); Span<Vector2> q = stackalloc Vector2[4]; var ink = InkOf(_guess);
        Places.GhostHand.Add(k.Number, p.X, p.Y, p.X, p.Y, _yaw, LookOf(_guess));
        q[0] = p - r * w - fw * d; q[1] = p + r * w - fw * d; q[2] = p + r * w + fw * d; q[3] = p - r * w + fw * d; for (var j = 0; j < 4; j++) ui.Line(q[j], q[(j + 1) & 3], ink, 3);
        for (var j = 0; j < 4; j++) { var b0 = q[j] + Vector2.Normalize(q[j] - p) * 2.1f; var b1 = q[(j + 1) & 3] + Vector2.Normalize(q[(j + 1) & 3] - p) * 2.1f; for (var t = 0f; t < 0.99f; t += 0.2f) ui.Line(Vector2.Lerp(b0, b1, t), Vector2.Lerp(b0, b1, t + 0.1f), ink with { W = 0.4f }, 1.5f); } // the 1.5 m kept clear, dashed
        Arrow(ui, p + fw * d, fw, _aiming ? 6 : 3, ink); if (k.Reach > 0 && k.Does is Purpose.Depot or Purpose.Headquarters or Purpose.RepairDepot or Purpose.Crate) ui.Ring(p, k.Reach, ink with { W = 0.5f }, 1.5f); // turning: a longer arrow
        Reach(c, ui); Blocker(ui, _guess); SayPlan(c, ui, p, MathF.Max(2, k.Height) + 1);
    }

    /// <summary>The chosen Engineers' (or Plough's) own reach, faint: information only. Placing further is allowed; they walk there (the owner).</summary>
    private void Reach(PlayContext c, IUi ui)
    {
        if (_for != "engineers" && _for != "plough" || c.Battle is not Dirtside.Sim.Battle.IChanging { Data: { } d } || d.Builders.Reach <= 0) return; var team = Team(c); if (team < 0) return;
        var n = _war!.CopyGroups(_teams); for (var i = 0; i < n; i++) if (_teams[i].Number == team) { ui.Ring(new Vector2(_teams[i].X, _teams[i].Z), d.Builders.Reach, Ui.Bone with { W = 0.25f }, 1.5f); return; }
    }

    /// <summary>The influence edge (item 19): only while what is in hand points outside it, or just after a click refused for it.</summary>
    private void Edge(PlayContext c, IUi ui, float dt)
    {
        var outside = c.Planning >= 0 && _at is not null && _guess.Outside; _depthOf ??= _war!.EdgeDepth; var look = InterfaceData.Now.Influence;
        _edge.Frame(dt, outside, _at ?? new Vector2(float.NaN), _depthOf, _war!.InfluenceVersion, look); _edge.Draw(ui, look);
    }

    /// <summary>Ours ordered and not yet built: a flashing icon over each that waits for goods; under the mouse, what it waits for (goods, or builders).</summary>
    private void Waiting(PlayContext c, IUi ui)
    {
        if (_war!.Tick - _mineAt >= 10 || _war.Tick < _mineAt) { _mineAt = _war.Tick; _mineN = _war.CopyBuildings(_mine); }
        var flash = MathF.Max(0.1f, InterfaceData.Now.Ghost.Flash); var on = 0.55f + 0.45f * MathF.Cos(_now * MathF.Tau / flash); var mouse = c.Planning < 0 && !_overPanel ? c.Ground(_mouse) : null; var hovered = -1;
        for (var i = 0; i < _mineN; i++)
        {
            ref var b = ref _mine[i]; if (b.Side != Side.Humans || b.Ruin || b.Built >= 1 && !b.Waiting || (uint)b.Kind >= (uint)_every.Count) continue; var k = _every[b.Kind];
            if (b.Waiting && b.Short != Good.None && ui is Ui u && u.Project is { } project && project(new Vector2(b.X, b.Z), MathF.Max(2, k.Height) + 2.5f, out var at) && at.X > -30 && at.Y > -30 && at.X < ui.Size.X + 30 && at.Y < ui.Size.Y + 30)
            {
                var box = new Vector2(22, 22); ui.Box(at - box / 2, box, Waits with { W = 0.85f * on }, 5); ui.TextAt(at, "!", Dark with { W = on }, 17, true); // the flashing icon: goods are short (Build 5 gaps: only while they are)
            }
            if (mouse is { } m && hovered < 0 && b.Long > 0 && Over(b, k, m)) hovered = i; // v0.1.1 (A3 note 16): one label per outline: buildings have their own (WarLabels); only lines, which have none, are told here
        }
        WaitingGrid(ui, on); if (hovered < 0) return; ref var h = ref _mine[hovered]; var kind = _every[h.Kind]; var shortNow = h.Waiting && h.Short != Good.None;
        var words = h.Built > 0 ? $"Being built, {h.Built * 100:0}%" : h.Why != "" ? h.Why : "Waiting for Engineers"; // the rules' own words: "Waiting for iron", "Waiting for Engineers"
        c.Labels.Say(ui, "waits", new Vector2(h.X, h.Z), MathF.Max(2, kind.Height) + 1, Labels.Chosen, words, shortNow ? Waits : Ui.Bone, 14);
    }

    /// <summary>Build 5 (gaps; item 9, the owner: a flashing icon over a waiting ghost while goods are short): belt and inserter ghosts on a yard's grid, laid but not paid, whose goods are
    /// short (YardThing.Short). One icon for a run of them (none within 26 pixels of the last). v0.1.1 (A3 note 16): what one waits for is its own label's (WarLabels), not a second one here.</summary>
    private void WaitingGrid(IUi ui, float on)
    {
        AskYards(); var last = new Vector2(-1000);
        for (var i = 0; i < _gridThingsN; i++)
        {
            ref var t = ref _gridThings[i]; if (t.Short == Good.None || t.Built >= 1) continue;
            if (ui is Ui u && u.Project is { } project && project(new Vector2(t.X, t.Z), 2.5f, out var at) && at.X > -30 && at.Y > -30 && at.X < ui.Size.X + 30 && at.Y < ui.Size.Y + 30 && Vector2.DistanceSquared(at, last) > 26 * 26)
            {
                last = at; var box = new Vector2(18, 18); ui.Box(at - box / 2, box, Waits with { W = 0.85f * on }, 4); ui.TextAt(at, "!", Dark with { W = on }, 15, true);
            }
        }
    }
    /// <summary>The mouse is over an ordered building's footprint, or near an ordered line.</summary>
    private static bool Over(in BuildingNow b, in BuildingInfo k, Vector2 m)
    {
        var f = new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); var d = m - new Vector2(b.X, b.Z);
        if (b.Long > 0) return MathF.Abs(Vector2.Dot(d, f)) <= b.Long / 2 + 1 && MathF.Abs(Vector2.Dot(d, new Vector2(f.Y, -f.X))) <= 2.5f;
        return MathF.Abs(Vector2.Dot(d, f)) <= MathF.Max(1.5f, k.HalfDeep) && MathF.Abs(Vector2.Dot(d, new Vector2(f.Y, -f.X))) <= MathF.Max(1.5f, k.HalfWide);
    }

    /// <summary>v0.1.1 (A3 notes 15, 29): the ghost's words in short lines: why not; or "Mine: 30 iron, 20 s" (a line: its length and price for each stretch), for a mine
    /// "On iron ore: 91,941 left", and "Waiting for iron" when it would wait for goods.</summary>
    private void Words(in BuildingInfo k, Vector2 a, Vector2 here, bool line)
    {
        _say2 = _say3 = ""; if (!_guess.Can) { Say1(_guess.Why); return; } var free = CostCard.Free(k.Cost); var seconds = _byHands && k.Does.IsDug() ? 0 : _guess.Seconds; // v0.1.1 (cards): the price as icons after the words
        if (!line) Say1(k.Shown, k.Cost, _guess.Seconds); else if (_from is null) Say1(k.Shown);
        else Say1($"{k.Shown}: {Vector2.Distance(a, here):0} m{(free ? "" : $", each {_step:0} m")}", free && seconds <= 0 ? null : k.Cost, seconds);
        if (k.Does is Purpose.Mine or Purpose.ElectricMine && _guess.Patch >= 0)
        {
            if (_war!.Tick - _patchesAt >= 20 || _war.Tick < _patchesAt) { _patchesAt = _war.Tick; _patchesN = _war.CopyPatches(_patches); }
            for (var i = 0; i < _patchesN; i++) if (_patches[i].Number == _guess.Patch) { ref var p = ref _patches[i]; _say2 = $"On {_war.NameOf(p.Good).ToLowerInvariant()}{(p.Good is Good.Iron or Good.Copper ? " ore" : "")}: {Math.Max(0, p.Left).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} left"; break; }
        }
        if (!_guess.CanPay) { var wait = WaitingFor(k.Cost, line ? Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(a, here) / MathF.Max(1, _step) - 0.001f)) : 1); if (_say2 == "") _say2 = wait; else _say3 = wait; }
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
        if (_alt || _takeDown || _takeUp) return true; if (Planned(c) is { } k && (IsPower(k.Does) || IsPowered(k.Does))) return true;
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
        // Build 4 yards: each stretch of belt a line along it, green while it runs and red while it has no power; each arm a ring of the same.
        AskYards(); for (var i = 0; i < _lanesN; i++)
        {
            ref var s = ref _lanes[i]; var corner = CornerOf(s.Yard); var a = LineDraw.CellMid(s.FromX, s.FromZ, corner); var b = LineDraw.CellMid(s.ToX, s.ToZ, corner); if (MathF.Abs(a.X - mid.X) > near || MathF.Abs(a.Y - mid.Y) > near) continue;
            ui.Line(a, b, s.Speed > 0.001f ? Can with { W = 0.8f } : Cannot with { W = 0.8f }, 2);
        }
        var armKind = ArmKind(); for (var i = 0; i < _gridThingsN; i++)
        {
            ref var t = ref _gridThings[i]; if (t.Kind != armKind || t.Built < 1 || MathF.Abs(t.X - mid.X) > near || MathF.Abs(t.Z - mid.Y) > near) continue; ui.Ring(new Vector2(t.X, t.Z), 0.5f, t.Power > 0.01f ? Can : Cannot, 2);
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
        var ink = InkOf(_guess); Span<Vector2> at = stackalloc Vector2[64]; var n = LineDraw.Poles(a, here, Spacing(c, k), at); var h = SupplyHalf(c, SizeOf(k));
        for (var i = 0; i < n; i++) { Places.GhostHand.Add(k.Number, at[i].X, at[i].Y, at[i].X, at[i].Y, 0, LookOf(_guess)); ui.Ring(at[i], 0.8f, ink, 3); Square(ui, at[i], h, ink with { W = 0.5f }, 1.5f); if (i > 0) ui.Line(at[i - 1], at[i], ink with { W = 0.7f }, 1.5f); }
        ui.Ring(here, WireOf(c, k), Ui.Bone with { W = 0.35f }, 1.5f); // how far its wires reach
        _say2 = _say3 = ""; if (!_guess.Can) Say1(_guess.Why); else if (n > 1) Say1($"{n} {k.Shown.ToLowerInvariant()}s, each", k.Cost, k.Seconds); else Say1(k.Shown, k.Cost, k.Seconds); if (_guess.Can && !_guess.CanPay) _say2 = WaitingFor(k.Cost, n); // v0.1.1 (A3 note 29)
        SayPlan(c, ui, here, MathF.Max(2, k.Height) + 1);
    }

    // ---- Build 4 yards (the yards-look track)

    /// <summary>The yards and their belts and arms, asked at most every half second.</summary>
    private void AskYards()
    {
        if (_war!.Tick - _yardsAt < 10 && _war.Tick >= _yardsAt) return; _yardsAt = _war.Tick; _yardsN = _war.CopyYards(_yards); _lanesN = 0; _gridThingsN = 0;
        for (var i = 0; i < _yardsN; i++) { _lanesN += _war.CopyLanes(_yards[i].Number, _lanes.AsSpan(_lanesN)); _gridThingsN += _war.CopyYardThings(_yards[i].Number, _gridThings.AsSpan(_gridThingsN)); }
    }
    private int ArmKind() { foreach (var k in _every) if (k.Does == Purpose.Arm) return k.Number; return -1; }
    /// <summary>A yard's north-west corner (by its number), or the lattice's 0, 0.</summary>
    private Vector2 CornerOf(int yard) { for (var i = 0; i < _yardsN; i++) if (_yards[i].Number == yard) return new(_yards[i].X - _yards[i].Half, _yards[i].Z - _yards[i].Half); return Vector2.Zero; }
    /// <summary>The corner of the grid under a place: its yard's, or the lattice's (the yard the first piece founds lies on it).</summary>
    private Vector2 YardCorner(PlayContext c, Vector2 p)
    {
        AskYards(); for (var i = 0; i < _yardsN; i++) { ref var y = ref _yards[i]; if (MathF.Abs(p.X - y.X) < y.Half && MathF.Abs(p.Y - y.Z) < y.Half) return new(y.X - y.Half, y.Z - y.Half); } return Vector2.Zero;
    }

    /// <summary>A belt in hand: a click lays one tile running the way R last turned it; holding the left button and dragging lays an L of belt on the grid (first along the way the
    /// mouse first went), as one or two straight pieces. It stays in hand; right click or Esc puts it away (first ends a drag).</summary>
    private void PlaceBelt(PlayContext c, in BuildingInfo k, PlayInput input)
    {
        if (input.Take("Escape") || input.RightPressed && !input.OverPanel) { input.RightPressed = false; if (_beltA is not null) { _beltA = null; _xFirst = null; } else Drop(c); return; }
        if (!input.Ctrl && input.Take("R")) _beltDir = (byte)((_beltDir + (input.Shift ? 3 : 1)) & 3); // Build 5 (owner): R a quarter on, Shift+R a quarter back
        _at = input.OverPanel ? null : c.Ground(input.Mouse);
        if (_at is not { } here) { if (_beltA is not null && (input.LeftReleased || !input.LeftDown)) { input.LeftReleased = false; _beltA = null; _xFirst = null; } if (input.LeftDown) input.LeftDown = false; return; } // let go off the ground: the drag ends, nothing is laid later
        var corner = _beltA is not null ? _beltCorner : YardCorner(c, here); var cell = LineDraw.CellOf(here, corner); // a drag keeps the grid it began on (cells of two grids never mix)
        if (input.LeftPressed && !input.OverPanel) { input.LeftPressed = false; _beltA = cell; _beltCorner = corner; _xFirst = null; }
        if (_beltA is { } a && _xFirst is null && cell != a) _xFirst = Math.Abs(cell.X - a.X) >= Math.Abs(cell.Z - a.Z); // the L goes first the way the mouse first went
        if (_beltA is { } from && (input.LeftReleased || !input.LeftDown))
        {
            input.LeftReleased = false; _beltA = null; var n = LineDraw.BeltPath(from, cell, _xFirst ?? true, _beltDir, _pieces); _xFirst = null;
            for (var i = 0; i < n; i++) if (Put(c, k, BeltOrder(k, _pieces[i], corner), true)) c.Deeds.Did("belt piece"); // a piece the rules refuse says why; the other is still laid
        }
        if (input.LeftDown) input.LeftDown = false;
    }
    private static Order BeltOrder(in BuildingInfo k, (int AX, int AZ, int BX, int BZ, byte Dir) p, Vector2 corner) { var a = LineDraw.CellMid(p.AX, p.AZ, corner); var b = LineDraw.CellMid(p.BX, p.BZ, corner); return Plan(k, a, b, p.Dir); }

    /// <summary>The belt in hand: each tile it would lay, a square with an arrow the way it runs, green, or red with the rules' reason; its length, price and time.</summary>
    private void BeltGhost(PlayContext c, IUi ui, in BuildingInfo k)
    {
        if (_at is not { } here) return; var corner = _beltA is not null ? _beltCorner : YardCorner(c, here); var cell = LineDraw.CellOf(here, corner); var n = LineDraw.BeltPath(_beltA ?? cell, cell, _xFirst ?? true, _beltDir, _pieces);
        var key = $"{corner.X} {corner.Y} {_pieces[0]} {(n > 1 ? _pieces[1] : default)} {n}"; if (key != _beltKey || _war!.Tick % 10 == 0) { _beltKey = key; for (var i = 0; i < n; i++) _pieceGuess[i] = _war!.CanBuild(BeltOrder(k, _pieces[i], corner)); }
        Span<(int X, int Z)> cells = stackalloc (int, int)[256]; var tiles = 0; var ok = true; var pay = true; var why = ""; var seconds = 0f;
        for (var i = 0; i < n; i++)
        {
            var g = _pieceGuess[i]; var good = g.Can; pay &= g.CanPay; if (!good && ok) { ok = false; why = g.Why; } seconds += g.Seconds; var ink = InkOf(g); var f = Ahead(_pieces[i].Dir * MathF.PI / 2);
            var m = LineDraw.PieceCells(_pieces[i], cells); tiles += m; for (var j = 0; j < m; j++) { var mid = LineDraw.CellMid(cells[j].X, cells[j].Z, corner); var h = LineDraw.Cell / 2 - 0.08f; Places.GhostHand.Add(k.Number, mid.X, mid.Y, mid.X, mid.Y, _pieces[i].Dir * MathF.PI / 2, LookOf(g)); Rect(ui, mid - new Vector2(h), mid + new Vector2(h), ink, 2); Arrow(ui, mid - f * 0.45f, f, 0.9f, ink); }
        }
        _say2 = _say3 = ""; if (!ok) Say1(why); else Say1(tiles == 1 ? k.Shown : $"{k.Shown}: {tiles} tiles, each", k.Cost, seconds); if (ok && !pay) _say2 = WaitingFor(k.Cost, tiles); // v0.1.1 (A3 note 29)
        SayPlan(c, ui, here, 1.5f, ok);
    }

    /// <summary>Build 5 (item 11): smart Deconstruct (DeconstructTool.cs): drag a square, where it starts decides what goes; a click marks one thing. Right click or Esc ends it.</summary>
    private void TakeUp(PlayContext c, PlayInput input) { if (!_decon.Update(c, input)) _takeUp = false; }
    private void TakeUpGhost(PlayContext c, IUi ui) => _decon.Draw(c, ui);

    /// <summary>The edges of the yards near the view, faint, so one sees where belts may go.</summary>
    private void YardEdges(PlayContext c, IUi ui)
    {
        AskYards(); var mid = c.Ground(ui.Size / 2) ?? Vector2.Zero; for (var i = 0; i < _yardsN; i++) { ref var y = ref _yards[i]; if (MathF.Abs(y.X - mid.X) > y.Half + 1500 || MathF.Abs(y.Z - mid.Y) > y.Half + 1500) continue; Rect(ui, new(y.X - y.Half, y.Z - y.Half), new(y.X + y.Half, y.Z + y.Half), Ui.Bone with { W = 0.4f }, 2); }
    }

    private static void Rect(IUi ui, Vector2 lo, Vector2 hi, Vector4 ink, float width) { ui.Line(lo, new(hi.X, lo.Y), ink, width); ui.Line(new(hi.X, lo.Y), hi, ink, width); ui.Line(hi, new(lo.X, hi.Y), ink, width); ui.Line(new(lo.X, hi.Y), lo, ink, width); }
    /// <summary>An arrow on the ground from a place, so long, pointing along f.</summary>
    private static void Arrow(IUi ui, Vector2 from, Vector2 f, float length, Vector4 ink) { var tip = from + f * length; var r = new Vector2(f.Y, -f.X); ui.Line(from, tip, ink, 2); ui.Line(tip, tip - f * 0.35f + r * 0.25f, ink, 2); ui.Line(tip, tip - f * 0.35f - r * 0.25f, ink, 2); }

    public void Dispose() { }
}
