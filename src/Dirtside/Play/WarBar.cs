using System.Numerics;
using Dirtside.Sim;
using BattleDrawing = Dirtside.Sim.Battle.BattleData.DrawingData;

namespace Dirtside.Play;

/// <summary>
/// The build bar (B, docs/CONTROLS.md 2): every kind of building our side may put down, each on a letter that avoids W A S D, Q, E and Y. v0.1.1 (item 19): one list, no tabs,
/// only kinds whose research is done, always in war.json's order (v0.1.1b, tutorial-run note 23: the same button stays in the same place); no Make list (the ship and the works make things in their own panels).
/// A letter or click picks a building up; nothing is paid until the click on the ground. The ghost follows the mouse, red with the rules' reason (<see cref="IWar.CanBuild"/>) where it can't stand.
/// R turns it a quarter, Shift+R back. Build 5 (item 9, b5-ghosts): what is in hand is shown as itself, a ghost of the building as it will stand (<see cref="Places.GhostPass"/>):
/// green where it may go, red with the reason where not, amber where it would wait for goods (it may be put down before it can be paid: it waits, like Factorio's blueprints);
/// free buildings snap to war.json drawing.grid. v0.1.1 (A3.5, item 12, the owner): no rows of copies; Shift+click places another and keeps it in hand; holding right and dragging turns
/// the ghost's front towards the drag, a quick right click puts it back; a mine off its ore is red and never ordered (the rules refuse it). Ordered ghosts that wait for goods flash an
/// icon; its own label says what it waits for (lines: the hover here). Pointing outside our influence shows its edge (<see cref="InfluenceLine"/>). Banks and trench lines are drawn (Build 3, item 14): click where they begin, then each click puts a piece down and the
/// next starts from its end. Ends snap onto our lines of the same kind (war.json drawing), Shift turns the piece in steps from the one before, Ctrl snaps nothing;
/// right click or Esc ends the chain, and again puts the tool away. It only asks the rules and gives orders.
/// v0.1.2 (C0): belts, inserters, yards, poles and power are gone, and with them the power view and the yards' grid.
/// v0.1.2 (ui-build W4; B5, board q20/q21/q50, B13 gaps 44, 47, 48; the owner's newest building aim): press and hold the LEFT button where the building goes, drag to turn its front
/// freely, it is placed when the button comes up (a quick click places it facing as last turned; lines still drag as lines; Shift keeps one in hand; a right click puts it back).
/// The card of what is in hand stays on the build panel; by the ghost only its name and price (v0.1.3, playtest #23). Ctrl+C and a drag copies our buildings, Ctrl+V takes the copy again (<see cref="CopyTool"/>), Ctrl+Z takes back the last placing
/// or Deconstruct box (<see cref="UndoRing"/>), R over one of our outlines not yet begun turns it, Same building (Backspace) over one of ours takes that kind in hand, an Ore Mine in
/// hand lights every found field's edge. Letters go by position; past twelve, Tab flips to the next page of twelve, so every building has a key. The better kind of a building
/// (war.json "improves") put over one of ours is built there in its place (Improve). Saved layouts: the copy in hand kept under a name (<see cref="LayoutStore"/>).
/// </summary>
public sealed partial class WarBar : IPlayPart
{
    /// <summary>v0.1.4 (note 8): the share built as a whole percent, rounded down, so a line still being dug never shows 100% until it is done.</summary>
    public static int Done(float built) => built >= 1 ? 100 : Math.Clamp((int)(built * 100), 0, 99);
    /// <summary>The bar's letters, in the order of the kinds. None of W A S D, Q, E, Y (the view and Stop work always), B is the bar itself.</summary>
    public static readonly string[] Letters = ["R", "T", "F", "G", "H", "J", "Z", "X", "C", "V", "N", "M"];
    private const float TurnStep = MathF.PI / 2; // Build 5 (owner): R turns a ghost 90 degrees, Shift+R back
    private static readonly Vector4 Can = new(0.30f, 0.85f, 0.30f, 1), Cannot = new(0.95f, 0.10f, 0.05f, 1), Dark = new(0.004f, 0.004f, 0.005f, 0.92f);

    private readonly IWar? _war; private readonly List<BuildingInfo> _kinds = []; private readonly BuildingNow[] _all = new BuildingNow[IWar.MostBuildings + 64];
    private bool _open; private float _yaw = -MathF.PI / 2, _now, _saidUntil; private Vector2? _at, _from; private BuildGuess _guess; private string _said = "", _guessKey = ""; private long _asked = -100; private int _chosenWas = -1, _countWas;
    // Drawing lines: the previous piece's way, whether the start is a joint (chained or snapped), how the end snapped, Shift held, our lines' ends of this kind.
    private Vector2? _before; private bool _fromJoint, _straight; private SnapTo _endSnap; private readonly (Vector2 A, Vector2 B)[] _ends = new (Vector2, Vector2)[IWar.MostBuildings + 64]; private int _endsN; private long _endsAt = -100; private int _endsKind = -1;
    private readonly PatchNow[] _patches = new PatchNow[Sim.PlanetMap.MostFields]; private int _patchesN; private long _patchesAt = -100;
    // v0.1.1 (item 19, the owner): one list, no tabs: only kinds whose research is done. v0.1.1b (note 23): always in war.json's order, never by use, so a button never moves.
    private readonly List<BuildingInfo> _shown = []; private IReadOnlyList<BuildingInfo> _every = [];
    // The take-up tool: Build 5 (item 11) smart Deconstruct (DeconstructTool.cs).
    private bool _takeUp; private readonly DeconstructTool _decon = new(); private readonly StripTool _strip = new(); // v0.3.10 (v0310-hand): the airstrip in hand (StripTool.cs)
    // Build 5 (item 9, b5-ghosts): the influence edge, ours ordered and waiting, the builders' reach.
    // v0.1.1 (A3.5, the owner): no rows of copies. Holding right and dragging aims the front (_rightAt: where right went down on the window; _aimAt: where the ghost stays while it turns).
    private Vector2? _aimAt; private bool _aiming; private readonly InfluenceLine _edge = new(); private Func<float, float, float>? _depthOf; private float _drawnAt;
    // v0.1.1 (A3 notes 15 and 29): the ghost's words, at most three short lines (name and price; the ore under a mine; what it would wait for). The goods held, as last asked.
    private string _say1 = "", _say2 = "", _say3 = "", _sayAll = ""; private Cost? _sayCost; private float _saySeconds; // v0.1.1 (cards, A4): the first line's price drawn as icons; _sayAll: the same in words, for a window with no icons
    private readonly StockNow[] _stocks = new StockNow[32]; private int _stocksN; private long _stocksAt = -100;
    private readonly CostCard.Stock _have = new(); // v0.1.1 (cards): what is in store, for the red numbers on the tiles and the card
    private readonly BuildingNow[] _mine = new BuildingNow[IWar.MostBuildings + 64]; private int _mineN; private long _mineAt = -100; private static readonly Vector4 Waits = new(0.95f, 0.70f, 0.20f, 1); private Vector2 _mouse; private bool _overPanel;
    // v0.1.2 (ui-build W4): copy and paste, undo, the page of letters, the left press that aims (_leftAt: where it went down on the window), a better kind put over one of ours (_over: its Number).
    private readonly CopyTool _copy = new(); private readonly UndoRing _undo = new(); private int _page; private Vector2? _leftAt; private int _over = -1; private string _layoutName = "";
    private readonly UndoRing.Spot[] _one = new UndoRing.Spot[1];
    // v0.3.4 (v034-hand, B19): the build list that never moves. Every kind has its square (war.json page and slot: page 1.., slot 1..12 is the letter R T F G H J Z X C V N M); a kind
    // not yet researched keeps a dark square (no picture, name or letter) that says Needs Research (v0.3.5, v035-hand C07); an empty slot is a plain dark square; research landing moves nothing. _pageOf: the pages that hold any kind of this list.
    // A rifle squad's short list stays packed (one page, no gaps). A kind with no square, or a clash, takes the first free square after the fixed ones (and a log line).
    private const int MostPages = 6; private readonly BuildingInfo?[] _lay = new BuildingInfo?[MostPages * 12]; private readonly bool[] _dark = new bool[MostPages * 12];
    private readonly int[] _pageOf = new int[MostPages]; private int _pagesN = 1; private readonly List<BuildingInfo> _late = []; private readonly HashSet<int> _logged = [];
    private static readonly string[] OurPages = ["Work", "Army", "Defences", "Aircraft"]; // war.json buildPages; the online guest has no battle data
    private static readonly Vector4 DarkSquare = new(0.025f, 0.025f, 0.028f, 0.80f);
    // v0.3.4 (v034-hand, B21): a line laid by a drag (the left press's spot and point on the window, whether it snapped, whether the drag began); a gate or tower on a wall (its facing);
    // B29: a free building lined up with one of ours (its facing). Yaw is the facing the ghost and the order use.
    private Vector2? _pressAt, _pressMouse; private bool _pressJoint, _dragging; private float? _wallYaw, _snapYaw; private readonly BuildingNow[] _walls = new BuildingNow[IWar.MostBuildings + 64];
    private float Yaw => _wallYaw ?? _snapYaw ?? _yaw;
    private const float KeepClear = 1.5f; // metres the rules keep clear between buildings beyond their larger halves (CanBuild, BattleSim.War.Build.cs)
    // v0.3.4 (v034-hand, B22): the bug player's places, for the slot counts and the place ring by the ghost.
    private readonly PlaceNow[] _places = new PlaceNow[256]; private int _placesN; private long _placesAt = -100;
    /// <summary>For the tests: the copy tool and the undo steps.</summary>
    public CopyTool Copier => _copy; public UndoRing Undos => _undo;
    /// <summary>The page of letters shown now (0: the first twelve).</summary>
    public int Page => _page;
    public string Name => "Building";
    /// <summary>Before the commands (60): while the bar is open its letters are its own.</summary>
    public int Order => 50;
    /// <summary>The bar is open.</summary>
    public bool Open => _open;
    /// <summary>What the rules said about the place under the mouse, for the tests.</summary>
    public BuildGuess Guess => _guess;

    public WarBar(PlayContext c) => _war = c.War;

    /// <summary>The kinds of building, asked again (every two seconds, every half second while the menu is open, and when it opens). The menu's list is made again with them,
    /// except that an open menu keeps its order unless research added a kind (nothing jumps under the mouse).</summary>
    private void Look()
    {
        _kinds.Clear(); if (_war is null) return; _asked = _war.Tick;
        _every = _war.BuildingKinds; foreach (var k in _every) if (k.Side == _side && k.CanBuild) _kinds.Add(k); // v0.2.1 (v021-bugui): the side the person plays
        if (!_open || Available() != _shown.Count) Shown();
    }
    private int Available() { var n = 0; foreach (var k in _kinds) if (k.Locked == "" && k.By(_for)) n++; return n; }

    /// <summary>v0.1.1 (item 19, the owner): the menu's one list: every kind this builder may build whose research is done (locked ones are hidden; ones not yet paid for show,
    /// their orders wait for goods). v0.1.1b (tutorial-run note 23): in war.json's order, every time it opens: a button and its letter never move.</summary>
    private void Shown() { _shown.Clear(); foreach (var k in _kinds) if (k.Locked == "" && k.By(_for)) _shown.Add(k); Lay(); }

    /// <summary>v0.3.4 (v034-hand, B19): every kind of this list on its own square (war.json page and slot), locked ones dark; a rifle squad's list packed. Then the pages that hold any.</summary>
    private void Lay()
    {
        Array.Clear(_lay); Array.Clear(_dark); _pagesN = 0;
        if (_for == "squad") { for (var i = 0; i < _shown.Count && i < _lay.Length; i++) _lay[i] = _shown[i]; }
        else
        {
            var last = -1; _late.Clear();
            foreach (var k in _kinds)
            {
                if (!k.By(_for)) continue; var at = k.Page >= 1 && k.Slot is >= 1 and <= 12 ? (k.Page - 1) * Letters.Length + k.Slot - 1 : -1;
                if (at < 0 || at >= _lay.Length || _lay[at] is not null) { _late.Add(k); continue; } _lay[at] = k; _dark[at] = k.Locked != ""; last = Math.Max(last, at);
            }
            foreach (var k in _late)
            {
                var at = last + 1; while (at < _lay.Length && _lay[at] is not null) at++; if (at >= _lay.Length) break; _lay[at] = k; _dark[at] = k.Locked != ""; last = at;
                if (_logged.Add(k.Number)) GameLog.Say(Area.Game, $"Build list: {k.Name} has no square of its own (war.json page {k.Page}, slot {k.Slot}); it stands on square {at + 1}");
            }
        }
        for (var p = 0; p < MostPages; p++) for (var j = 0; j < Letters.Length; j++) if (_lay[p * Letters.Length + j] is not null) { _pageOf[_pagesN++] = p; break; }
        if (_pagesN == 0) _pageOf[_pagesN++] = 0; if (_page >= _pagesN) _page = 0;
    }
    /// <summary>v0.3.5 (v035-hand, C07): a locked square's words, small and dim in its middle: "Needs Research" on one line where it fits, else on two. No picture, name or letter
    /// (the owner: the list shows what is available, v0.1.1 item 19; every lock reads Needs Research, v0.1.3 #21). Measured at the size drawn, so it never leaves a small square.</summary>
    private static void Locked(Ui d, Vector2 at, Vector2 size)
    {
        const float Size = 11, Tall = 14; var one = d.Measure(WarPanels.NeedsResearch, Size);
        if (one + 8 <= size.X) { d.TextAt(at + new Vector2((size.X - one) / 2, (size.Y - Tall) / 2), WarPanels.NeedsResearch, Ui.Dim, Size); return; }
        var top = at.Y + (size.Y - 2 * Tall) / 2; d.TextAt(new Vector2(at.X + (size.X - d.Measure(LockedTop, Size)) / 2, top), LockedTop, Ui.Dim, Size); d.TextAt(new Vector2(at.X + (size.X - d.Measure(LockedFoot, Size)) / 2, top + Tall), LockedFoot, Ui.Dim, Size);
    }
    private static readonly string LockedTop = WarPanels.NeedsResearch[..WarPanels.NeedsResearch.IndexOf(' ')], LockedFoot = WarPanels.NeedsResearch[(WarPanels.NeedsResearch.IndexOf(' ') + 1)..];
    /// <summary>For the tests: the names in the menu, in order.</summary>
    public string[] ShownNames => [.. _shown.Select(k => k.Name)];
    /// <summary>The menu opens: what is available is asked again at once (a kind researched a moment ago is there).</summary>
    private void OpenMenu(PlayContext c) { _open = true; Look(); Shown(); c.Deeds.Did("open build"); }
    /// <summary>Build 5 (item 4): whose menu it is, from the command panel (PlayContext.Builder): "engineers" (also with nothing in hand), "plough" (the Construction Vehicle: the same list),
    /// "workers" or "squad" (a rifle squad: v0.3.3, its own list, opened with the trench line in hand). Each list is the kinds whose war.json "builtBy" names that builder.</summary>
    private string _for = "engineers"; private float _barH;
    /// <summary>v0.2.1 (v021-bugui): the side the person plays. In a war played as the bugs the bar holds the bugs' own buildings (war.json builtBy empty: the "engineers" list), each
    /// grown where the rules allow (<see cref="IWar.CanBuild"/> answers for the Hive), with no Deconstruct, copy or undo (a bug building is taken back from its own panel).</summary>
    private Side _side = Side.Humans; private bool Bugs => _side == Side.Bugs;
    private string Shown(in BuildingInfo k) => Bugs ? BugUi.Building(k.Name, k.Shown) : k.Shown;
    private BuildingInfo? Planned(PlayContext c) { foreach (var k in _kinds) if (k.Number == c.Planning) return k; return null; }
    private void Say(string words) { _said = words; _saidUntil = _now + 3.5f; }

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; _mouse = input.Mouse; _overPanel = input.OverPanel; c.DigLabel = false; var side = BugUi.Me(c); if (side != _side) { _side = side; _asked = -100; _kinds.Clear(); _open = false; } if (c.Planning < 0 || c.MapOpen || c.Direct != DirectView.None) Places.GhostHand.Clear(); if (_war is null || c.War is null) return; if (_kinds.Count == 0 || _war.Tick - _asked >= (_open ? 10 : 40) || _war.Tick < _asked) Look();
        c.DigLabel = !c.MapOpen && c.Direct == DirectView.None && HoleUnder(c); // v0.1.8 (round 2, item 3): in Update, so the man's own line never depends on which part draws first
        if (c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } data }) { _undo.Most = data.Builders.UndoMost; if (data.BuildPages is { Length: > 0 } names && !ReferenceEquals(names, _pageNames)) { _pageNames = names; _pageKey = -1; } } // v0.3.4 (v034-hand, B19): the pages' names (war.json buildPages)
        if (input.Ctrl && !input.Alt && c.Direct == DirectView.None) { if (!Bugs) Keys(c, input); else if (input.Take("Z")) Undo(c); } // v0.1.2 (ui-build W4): Ctrl+C copy, Ctrl+V paste again, Ctrl+Z undo; v0.3.4 (v034-hand, B22): the bug player's Ctrl+Z takes back the last growing not yet begun
        if (_copy.Active) { if (c.Planning >= 0) Drop(c); _takeUp = false; if (!_copy.Update(c, input, _every, Team(c), Drawing(c).Grid, _undo, Say)) _copy.End(); c.BarOpen = false; return; }
        var bar = c.Map["build"]; var lineHand = c.Planning >= 0 && Planned(c)?.Does.IsLine() == true; if (input.Alt || input.Ctrl && !lineHand) { c.BarOpen = _open && c.Planning < 0; return; } // Ctrl while drawing a line: no snapping
        // The bar closes by itself when the selection changes.
        var count = c.Chosen.Count; if (_open && c.Planning < 0 && (c.ChosenBuilding != _chosenWas || count != _countWas) && (count > 0 || c.ChosenBuilding >= 0)) _open = false; _chosenWas = c.ChosenBuilding; _countWas = count;
        var builder = !Bugs && c.Builder is "plough" or "workers" or "squad" ? c.Builder : "engineers"; if (builder != _for) { _for = builder; _barH = 0; if (c.Planning < 0) _open = false; Shown(); }
        var asks = c.PanelAsks; c.PanelAsks = ""; // the command panel's Build and Deconstruct buttons (CommandPanel.cs)
        if (asks == "build") { if (_for == "squad") SquadBuild(c); else { if (c.Planning >= 0) Drop(c); if (_open) _open = false; else OpenMenu(c); } } else if (asks == "deconstruct") Deconstruct(c);
        if (!input.Ctrl && input.Take(bar)) { if (_for == "squad") SquadBuild(c); else if (c.Planning >= 0) Drop(c); else if (_open) _open = false; else OpenMenu(c); } // v0.1.1 (A3 note 12): B with nothing in hand opens the menu; the Build button is the panel's own
        if (!Bugs && !input.Ctrl && c.Planning < 0 && c.Direct == DirectView.None && !(_open && Letters.Contains(c.Map["deconstruct"])) && input.Take(c.Map["deconstruct"])) // Build 5: the take-up tool's key opens Deconstruct (the place-rules track makes it smart)
            Deconstruct(c);
        if (c.Planning < 0 && !_takeUp && c.Direct == DirectView.None && input.Pressed.Contains(c.Map["pipette"])) Pipette(c, input); // v0.1.2 (ui-build W4): Same building
        if (!Bugs && c.Planning < 0 && !_open && !_takeUp && c.Direct == DirectView.None && c.Chosen.Count == 0 && c.ChosenMan < 0 && !c.MakeLetters /* v0.3.4 (v034-hand, B29): a making building in hand makes on R */ && input.Pressed.Contains("R")) TurnOutline(c, input); // R over an outline not yet begun
        if (c.Planning >= 0) Place(c, input);
        else if (_takeUp) TakeUp(c, input);
        else if (_open)
        {
            if (input.Take("Escape")) _open = false;
            var pages = Pages; if (_page >= pages) _page = 0; if (pages > 1 && input.Take("Tab")) _page = input.Shift ? (_page + pages - 1) % pages : (_page + 1) % pages; // v0.1.2 (ui-build W4, board q50): past twelve, Tab flips the page; v0.3.4 (v034-hand, B19): Shift+Tab back
            for (var i = 0; i < Letters.Length; i++) if (input.Take(Letters[i]) && Square(i) is var sq && _lay[sq] is { } k && !_dark[sq]) Pick(c, k); // the bar's letters are its own while it is open, used or not (a dark square's does nothing)
            if (!Bugs && _for != "squad" && input.Pressed.Contains(c.Map["mend"])) { if (Team(c) < 0) { input.Take(c.Map["mend"]); Say("Choose Engineers first"); } else _open = false; } // v0.3.4 (v034-hand, B29): K closes the list and the commands open the Mend box with it, this frame
            if (input.RightPressed && !input.OverPanel) { _open = false; input.RightPressed = false; }
        }
        c.BarOpen = _open && c.Planning < 0;
    }

    /// <summary>How many pages of twelve letters the menu has (v0.1.2, board q50: letters by position, a second page past twelve).</summary>
    public int Pages => Math.Max(1, _pagesN);
    /// <summary>v0.3.4 (v034-hand, B19): the square of the i-th letter on the page shown now.</summary>
    private int Square(int i) => _pageOf[Math.Clamp(_page, 0, Math.Max(0, _pagesN - 1))] * Letters.Length + i;
    /// <summary>The letter of a square of the list ("" off the page shown now, or dark).</summary>
    public string LetterOf(int square) => (uint)square < (uint)_lay.Length && _lay[square] is not null && !_dark[square] && square / Letters.Length == _pageOf[Math.Clamp(_page, 0, Math.Max(0, _pagesN - 1))] ? Letters[square % Letters.Length] : "";

    /// <summary>v0.1.2 (ui-build W4): Ctrl+C (the copy box), Ctrl+V (the last copy again), Ctrl+Z (undo).</summary>
    private void Keys(PlayContext c, PlayInput input)
    {
        if (input.Take("C")) { if (c.Planning >= 0) Drop(c); _takeUp = false; _copy.StartBox(); Say("Copy: drag over our buildings"); }
        if (input.Take("V")) { if (c.Planning >= 0) Drop(c); _takeUp = false; if (!_copy.TakeLast()) Say("Nothing copied"); }
        if (input.Take("Z")) Undo(c);
    }
    /// <summary>Ctrl+Z or the Undo button: the last placing (or Deconstruct box) taken back, only what has not begun.</summary>
    private void Undo(PlayContext c) { if (_war is null) return; var n = _undo.Undo(_war, c.Battle, _side); Say(n > 0 ? "Undone" : Bugs ? BugUi.Word("why.noundo", "Nothing to undo") : "Nothing to undo"); if (n > 0) c.Deeds.Did("undo"); } // v0.3.4 (v034-hand, B22): the bug player's too; nothing taken back (all begun, a husk's growing starts begun): nothing to undo

    /// <summary>The building of ours under the mouse (standing or ordered, never the ship), from the copy asked every half second; -1: none.</summary>
    private int Hovered(PlayContext c, PlayInput input)
    {
        if (_war is null || input.OverPanel || c.Ground(input.Mouse) is not { } m) return -1; if (_war.Tick - _mineAt >= 10 || _war.Tick < _mineAt) { _mineAt = _war.Tick; _mineN = _war.CopyBuildings(_mine); }
        for (var i = 0; i < _mineN; i++) { ref var b = ref _mine[i]; if (b.Side != _side || b.Ruin || (uint)b.Kind >= (uint)_every.Count || _every[b.Kind].Does == Purpose.Headquarters) continue; if (Over(b, _every[b.Kind], m)) return i; }
        return -1;
    }

    /// <summary>v0.1.2 (ui-build W4, Same building): over one of ours, its kind in hand, facing as it does. Only kinds this builder may build now.</summary>
    private void Pipette(PlayContext c, PlayInput input)
    {
        var i = Hovered(c, input); if (i < 0) return; input.Take(c.Map["pipette"]); ref var b = ref _mine[i]; if (_kinds.Count == 0) Look();
        foreach (var k in _kinds) if (k.Number == b.Kind) { if (!k.By(_for)) { Say("Not built by these"); return; } Pick(c, k); if (c.Planning == k.Number) { _yaw = b.Yaw; c.Deeds.Did("same building"); } return; }
    }

    /// <summary>v0.1.2 (ui-build W4): R (Shift+R back) over one of our outlines not yet begun turns it a quarter (the rules check it still fits); begun ones say so.</summary>
    private void TurnOutline(PlayContext c, PlayInput input)
    {
        var i = Hovered(c, input); if (i < 0) return; ref var b = ref _mine[i]; if (b.Built >= 1 || b.Long > 0) return; input.Take("R");
        if (b.Built > 0) { Say("Already begun"); return; } c.Battle.Give(new Order(OrderKind.Turn, b.Number, What: input.Shift ? -1 : 1)); _mineAt = -100; c.Deeds.Did("turn outline");
    }

    /// <summary>The take-up tool (U, or the panel's Deconstruct), on or off.</summary>
    private void Deconstruct(PlayContext c) { if (c.Planning >= 0) Drop(c); _takeUp = !_takeUp; if (_takeUp) { _open = true; Say("Deconstruct"); } }
    /// <summary>A rifle squad's Trench: the trench line in hand at once; their own engineer digs what is drawn.</summary>
    /// <summary>v0.1.8 (ui, lead's note 8): a line's card, before it is picked, says how it is laid (a drag does nothing); made once a kind. Once in hand, the panel's help line says it.</summary>
    private const string LineHow = "Click where it begins, then click each piece, or drag a piece. Right click: end."; // v0.3.4 (v034-hand, B21): drag
    private readonly Dictionary<int, string> _cardMeans = [];
    private const string StripHow = "Press at the home end, drag, let go."; // v0.3.10 (v0310-hand)
    private string CardMeans(in BuildingInfo k) { if (k.Does == Purpose.Growth) return GrowthMeans(k); /* v0.3.3 (v033-ages) */ if (!k.Does.IsLine()) return k.Means; if (!_cardMeans.TryGetValue(k.Number, out var s)) _cardMeans[k.Number] = s = k.Does == Purpose.Airstrip ? k.Means + " " + StripHow : k.Means == "" ? LineHow : k.Means + " " + LineHow; return s; }
    private void Trench(PlayContext c) { foreach (var k in _kinds) if (k.Does == Purpose.Trench && k.By("squad")) { Pick(c, k); Say("Click where the trench begins, then each piece"); return; } }
    /// <summary>v0.3.3 (v033-panel, H05): a rifle squad's Build (B, or the panel's button). Its list opens above the panel, as every builder's does, with the trench line already in hand,
    /// so B then a click still digs a trench; a click on the barbed wire tile takes the wire instead. Again (the list open, or something in hand): everything closes. Was: B and a Trench
    /// button took the trench, and a second Build button opened a list that was never drawn yet held the order keys (WarBar.Bar returned before drawing it for a squad).</summary>
    private void SquadBuild(PlayContext c) { if (_open || c.Planning >= 0) { if (c.Planning >= 0) Drop(c); _open = false; return; } OpenMenu(c); Trench(c); }

    private void Pick(PlayContext c, in BuildingInfo k)
    {
        if (k.Locked != "") { Say("Needs Research"); return; } _takeUp = false; c.Planning = k.Number; EndLine(); EndAim(); c.Deeds.Did("pick " + k.Name);
        for (var sq = 0; sq < _lay.Length; sq++) if (_lay[sq] is { } on && on.Number == k.Number) { for (var p = 0; p < _pagesN; p++) if (_pageOf[p] == sq / Letters.Length) _page = p; break; } // v0.3.4 (v034-hand, B19): the list turns to its page (Same building)
    }
    private void Drop(PlayContext c) { c.Planning = -1; EndLine(); EndAim(); Places.GhostHand.Clear(); _over = -1; }
    /// <summary>v0.3.3 (v033-panel, review 1): the tool put back by hand (right click or Esc). A rifle squad's list goes with it, so the squad takes orders again at once (its list
    /// holds G, H, M, F, Z, X, C, V and eats the next right click while open); an engineer's list stays open for the next pick, as before.</summary>
    private void PutBack(PlayContext c) { Drop(c); if (_for == "squad") _open = false; }
    private void EndAim() { _leftAt = null; _aimAt = null; _aiming = false; _pressAt = null; _pressMouse = null; _dragging = false; _wallYaw = null; _snapYaw = null; }
    private void EndLine() { _strip.Close(); /* v0.3.10 (v0310-hand) */ _from = null; _before = null; _fromJoint = false; _endSnap = SnapTo.None; _pieces = 0; }
    /// <summary>v0.1.2 (entrench W2, the Engineers bug): pieces of the line being drawn already given; the next ones wait their turn after them (Order.Then).</summary>
    private int _pieces;

    /// <summary>A building in hand: the ghost follows the mouse until a left click puts it down.</summary>
    private void Place(PlayContext c, PlayInput input)
    {
        if (Planned(c) is not { } k) { Drop(c); return; } if (k.Does == Purpose.Airstrip) { StripHand(c, k, input); return; } // v0.3.10 (v0310-hand)
        var line = k.Does.IsLine();
        if (input.Take("Escape")) { EndAim(); if (line && _from is not null) EndLine(); else PutBack(c); return; }
        if (input.RightPressed && !input.OverPanel) { input.RightPressed = false; EndAim(); if (line && _from is not null) EndLine(); else PutBack(c); return; } // a line: first the chain ends, then the tool goes; a building: put back
        if (input.RightReleased) input.RightReleased = false; if (input.RightDown) input.RightDown = false;
        if (!input.Ctrl && input.Take("R")) { var way = input.Shift ? -1 : 1; _yaw += way * TurnStep; } // Build 5: R a quarter on, Shift+R a quarter back
        _at = input.OverPanel ? null : c.Ground(input.Mouse); _straight = line && input.Shift; if (line) Aim(c, k, input);
        else if (_at is { } free)
        {
            _at = LineDraw.OnGrid(free, Drawing(c).Grid); // Build 5: free buildings on the world grid
            if (_aimAt is null) { _wallYaw = null; _snapYaw = null; if (!Bugs && k.OnWall > 0 && OnWall(c, k, free) is { } onWall) _at = onWall; /* v0.3.4 (v034-hand, B21): a gate or tower onto our wall */ else { Over(c, k); /* v0.1.2: over the kind it improves, on it */ if (_over < 0 && !Bugs && k.OnWall != 2 && k.Does != Purpose.Hangar /* v0.3.10 (v0310-hand): the rules put it beside its strip */) EdgeSnap(c, k); /* v0.3.4 (v034-hand, B29): flush with one of ours */ } }
            else if (_aiming) _snapYaw = null; // the drag turns it: the lined-up facing lets go
        }
        if (_aimAt is { } held) _at = held; // aiming: the ghost stays where the left button went down
        if (line) { if (PlateHand(c, k, input) || LineHand(c, k, input)) return; } // v0.3.4 (v034-hand, B21): a click as before (on the button's release), or a drag lays one piece; v0.3.5 (v035-siege, C14): on our wall, the Plated wall plates it
        else if (AimBuilding(c, k, input)) return; // v0.1.2 (ui-build W4, the owner's newest aim): press, drag to turn, let go to place
        if (input.LeftPressed && !input.OverPanel) { input.LeftPressed = false; if (_at is null) Say("Not on the ground"); } // v0.3.2 (playtest, item 5): with a building in hand the left button is the placing's, even where the pointer finds no ground (the sky, the far edge); it never falls through to selecting (which let the selection go)
        if (input.LeftReleased) input.LeftReleased = false; if (input.LeftDown) input.LeftDown = false;
    }

    /// <summary>v0.3.10 (v0310-hand): the airstrip in hand (StripTool.cs draws it and gives StripDraw). Laid: a new one is an undo step, and the labourers in hand, or the Engineers once it stands in the list, build it.</summary>
    private void StripHand(PlayContext c, in BuildingInfo k, PlayInput input)
    {
        var step = _strip.Update(c, input, Drawing(c).DragPixels); _at = _strip.At; _guess = _strip.Guess; if (step == StripTool.Step.Closed) { PutBack(c); return; } if (step != StripTool.Step.Laid) return;
        var o = _strip.Given; var g = _strip.GivenGuess; if (_for == "workers" && c.HandsN > 0) Commands.GiveLabour(c, c.Hands.AsSpan(0, c.HandsN), (byte)(o.What < 0 ? 2 : 0), Math.Max(0, o.What));
        if (Team(c) is >= 0 and var team) _strip.Builds(team, o, input.Shift); if (o.What < 0 && g.Pieces > 0) { _one[0] = new UndoRing.Spot(k.Number, (g.X + g.ToX) / 2, (g.Z + g.ToZ) / 2, true); _undo.Placed(_one); } if (g.Pieces > 0 && !g.CanPay) Say(WaitingFor(g.Price));
        if (!_strip.More) { Drop(c); _open = false; }
    }

    /// <summary>v0.1.2 (ui-build W4; the owner, 6 Dec: "press and hold the left button where it goes, drag the mouse around to turn its front freely, and it is placed when you let go").
    /// With a building (not a line) in hand: the left button down holds the ghost where it went down; dragged past DragPixels, its front (the door arrow) turns towards the mouse, any
    /// angle; the button up places it there facing that way (a quick click: facing as last turned). Shift held as it comes up keeps another in hand. A refused spot keeps it in hand,
    /// turned. True: this frame's left button was the aim's.</summary>
    private bool AimBuilding(PlayContext c, in BuildingInfo k, PlayInput input)
    {
        if (input.LeftPressed && !input.OverPanel && _at is { } here) { input.LeftPressed = false; _leftAt = input.Mouse; _aiming = false; _aimAt = here; }
        if (_leftAt is not { } down || _aimAt is not { } anchor) return false; if (input.LeftGone) { EndAim(); return false; } // v0.3.10: the button was taken away (F10, or let go under Alt), not let go: nothing is put down, it stays in hand
        if (!_aiming && Vector2.Distance(down, input.Mouse) > MathF.Max(2, Drawing(c).DragPixels)) _aiming = true; // v0.3.4 (v034-hand): war.json drawing.dragPixels
        if (_aiming && _wallYaw is null && c.Ground(input.Mouse) is { } m && Vector2.DistanceSquared(m, anchor) > 0.25f) _yaw = MathF.Atan2(m.X - anchor.X, m.Y - anchor.Y); // the front faces the drag (on a wall it keeps the wall's)
        var up = input.LeftReleased; input.LeftReleased = false; input.LeftDown = false; if (!up) return true;
        var yaw = Yaw; EndAim(); Put(c, k, Plan(k, anchor, anchor + Ahead(yaw) * 10), input.Shift); return true; // v0.1.1 (A3.5, the owner): one building a press; Shift keeps it in hand. A drag lays no copies
    }

    /// <summary>v0.1.2 (ui-build W4; B13 gap 47): a better kind in hand over one of ours of the kind it improves: the ghost stands on it, facing as it does, and is ordered as an Improve.</summary>
    private void Over(PlayContext c, in BuildingInfo k)
    {
        _over = -1; if (_war is null || _at is not { } at || Improves(k) is not { } from) return; if (_war.Tick - _mineAt >= 10 || _war.Tick < _mineAt) { _mineAt = _war.Tick; _mineN = _war.CopyBuildings(_mine); }
        for (var i = 0; i < _mineN; i++)
        {
            ref var b = ref _mine[i]; if (b.Side != _side || b.Ruin || b.Built < 1 || b.Doomed || (uint)b.Kind >= (uint)_every.Count || _every[b.Kind].Name != from || !Over(b, _every[b.Kind], at)) continue;
            _over = b.Number; _at = new Vector2(b.X, b.Z); _yaw = b.Yaw; return;
        }
    }
    private static string? Improves(in BuildingInfo k) => k.Improves is { Length: > 0 } f ? f : null;

    /// <summary>v0.3.5 (v035-siege, C14): a line kind that improves another (the Plated wall) in hand, no line begun, the pointer on one of our standing walls of the kind it improves (within
    /// a crib's half thickness of its axis, drawing.middleSnap or a quarter of its length from its ends, so a new wall drawn on from a wall's end still begins there): a press plates that wall (an Improve over
    /// it, the rules' CanPlate). Shift keeps it in hand. Off a wall, the line tool as ever. True: this frame's left button was the plating's.</summary>
    private bool PlateHand(PlayContext c, in BuildingInfo k, PlayInput input)
    {
        if (!input.LeftPressed || input.OverPanel || _from is not null || _pressAt is not null || Improves(k) is not { } from || _war is null || _at is not { } at) return false;
        if (_war.Tick - _mineAt >= 10 || _war.Tick < _mineAt) { _mineAt = _war.Tick; _mineN = _war.CopyBuildings(_mine); }
        var on = -1; var ends = Drawing(c).MiddleSnap; // the ends kept free: war.json drawing.middleSnap (a crib's length), at most a quarter of a short wall's length
        for (var i = 0; i < _mineN && on < 0; i++)
        {
            ref var b = ref _mine[i]; if (b.Side != _side || b.Ruin || b.Built < 1 || b.Doomed || b.Long <= 0 || (uint)b.Kind >= (uint)_every.Count || _every[b.Kind].Name != from) continue;
            var dir = Ahead(b.Yaw); var start = new Vector2(b.X, b.Z) - dir * (b.Long / 2); var along = Vector2.Dot(at - start, dir); var off = MathF.Abs(Vector2.Dot(at - start, new Vector2(dir.Y, -dir.X)));
            var end = MathF.Min(ends, b.Long / 4); var thick = MathF.Max(_every[b.Kind].HalfWide, _every[b.Kind].HalfDeep); // its crib's half thickness (the wall row's halfWide, halfDeep)
            if (along >= end && along <= b.Long - end && off <= thick) on = i;
        }
        if (on < 0) return false;
        input.LeftPressed = false; var o = new Order(OrderKind.Build, Diggers(c, k), at.X, at.Y, at.X, at.Y, k.Number, Force: true); var g = _war.CanBuild(o); _guess = g;
        if (!g.Can) { Say(g.Why); return true; }
        c.Battle.Give(o); c.Deeds.Did("improve " + k.Name);
        if (!g.CanPay) { var w = _every[_mine[on].Kind].Cost; var steps = Math.Max(1, (int)MathF.Ceiling(_mine[on].Long / MathF.Max(1, _step) - 0.001f)); Say(WaitingFor(PlateStep(k.Cost, w), steps)); } // the plating's price: the plated row's line less the wall's (the rules' PlatePrice)
        if (!input.Shift) { Drop(c); _open = false; } return true;
    }

    /// <summary>What plating a wall costs a line step: the plated row's price less the wall's, never below nothing (as the rules' PlatePrice).</summary>
    private static Cost PlateStep(Cost all, Cost old) => new(Math.Max(0, all.Iron - old.Iron), Math.Max(0, all.Copper - old.Copper), Math.Max(0, all.Coal - old.Coal), Math.Max(0, all.Food - old.Food),
        Steel: Math.Max(0, all.Steel - old.Steel), Stone: Math.Max(0, all.Stone - old.Stone));

    /// <summary>v0.3.4 (v034-hand, B21): a line in hand. A press is remembered; let go within DragPixels it is a click and does what a click always did (the first: where the line
    /// begins; then each: a piece to there). Dragged further, one piece is laid from the press to where the button comes up: from the chain's end when the press was on it, else a new
    /// chain from the press (its snap kept); the chain goes on from its end. Shift (straight) and Ctrl (no snap) work for the end. True: this frame's left button was the line's.</summary>
    private bool LineHand(PlayContext c, in BuildingInfo k, PlayInput input)
    {
        var d = Drawing(c);
        if (input.LeftPressed && !input.OverPanel && _at is { } here) { input.LeftPressed = false; _pressAt = here; _pressMouse = input.Mouse; _pressJoint = _endSnap != SnapTo.None; _dragging = false; }
        if (_pressAt is not { } at0 || _pressMouse is not { } m0) return false; if (input.LeftGone) { if (_dragging && _pieces == 0 && _from == at0) EndLine(); _pressAt = null; _pressMouse = null; _dragging = false; return false; } // v0.3.10: as a building: no piece is laid
        if (!_dragging && Vector2.Distance(m0, input.Mouse) > MathF.Max(2, d.DragPixels)) { _dragging = true; if (_from is not { } f || Vector2.Distance(f, at0) > MathF.Max(1, d.Snap)) { EndLine(); _from = at0; _fromJoint = _pressJoint; } }
        var up = input.LeftReleased; input.LeftReleased = false; input.LeftDown = false; if (!up) return true;
        var dragged = _dragging; _pressAt = null; _pressMouse = null; _dragging = false;
        if (dragged) { if (_at is { } to && _from is { } from) { PutLine(c, k, from, to); c.Deeds.Did("line drag"); } return true; }
        if (_from is null) { _from = at0; _fromJoint = _pressJoint; return true; } PutLine(c, k, _from.Value, at0); return true;
    }

    /// <summary>v0.3.4 (v034-hand, B21): a kind that stands on a wall (war.json onWall: 2 must, the gate; 1 may, the gun tower) near one of our wall pieces (built or ordered, not marked
    /// to come down, within drawing.wallSnap m of the pointer, found with the rules' own WallMath): the spot on the piece's line under the pointer, kept so its half width stays on the piece
    /// (the rules refuse a spot nearer a piece's end, so neither kind snaps to the end). It turns across the wall as the rules turn it: out, away from the building of ours nearest the
    /// piece's middle (none: the ship), WallMath.Inside as the walls' own placing. Null: no wall near (the rules say why where it must).</summary>
    private Vector2? OnWall(PlayContext c, in BuildingInfo k, Vector2 m)
    {
        if (_war is null) return null; var d = Drawing(c); if (_war.Tick - _mineAt >= 10 || _war.Tick < _mineAt) { _mineAt = _war.Tick; _mineN = _war.CopyBuildings(_mine); }
        var n = 0; for (var i = 0; i < _mineN; i++) { ref var b = ref _mine[i]; if (b.Side == _side && !b.Ruin && !b.Doomed && b.Long > 0 && (uint)b.Kind < (uint)_every.Count && _every[b.Kind].Does == Purpose.Wall) _walls[n++] = b; }
        var best = float.MaxValue; var pick = -1; var spot = m;
        for (var i = 0; i < n; i++) { if (!WallMath.OnLine(_walls.AsSpan(i, 1), m.X, m.Y, MathF.Max(0.5f, d.WallSnap), out var x, out var z, out _, out _)) continue; var dd = Vector2.DistanceSquared(new Vector2(x, z), m); if (dd < best) { best = dd; pick = i; spot = new Vector2(x, z); } }
        if (pick < 0) return null; ref var w = ref _walls[pick]; var dir = Ahead(w.Yaw); var start = new Vector2(w.X, w.Z) - dir * (w.Long / 2); var along = Vector2.Dot(spot - start, dir); var half = MathF.Max(0.5f, k.HalfWide);
        const float Margin = 0.02f; along = w.Long <= 2 * (half + Margin) ? w.Long / 2 : Math.Clamp(along, half + Margin, w.Long - half - Margin); // within the piece by a hair: the rules measure it again
        var p = start + dir * along; var end = start + dir * w.Long; var mid = (start + end) / 2; var near = _war.Building(_war.War.Ours, out var ship) ? new Vector2(ship.X, ship.Z) : mid; var bd = float.MaxValue;
        for (var i = 0; i < _mineN; i++) { ref var o = ref _mine[i]; if (o.Side != _side || o.Ruin || o.Long > 0 || (uint)o.Kind >= (uint)_every.Count || _every[o.Kind].Does is Purpose.Pile or Purpose.Gate or Purpose.Crate) continue; var dd = Vector2.DistanceSquared(new Vector2(o.X, o.Z), mid); if (dd < bd) { bd = dd; near = new Vector2(o.X, o.Z); } }
        _wallYaw = w.Yaw - WallMath.Inside(start, end, near) * MathF.PI / 2; return p; // the rules: host.Yaw + host.Out * pi/2, Out = -Inside
    }

    /// <summary>v0.3.4 (v034-hand, B29): a free building of ours whose ghost comes within drawing.edgeSnap m of standing flush beside one of ours (built or ordered; never a line, pile,
    /// crate, ruin or the ship) turns to that one's facing (the quarter nearest its own, so R still turns it) and sits at the gap the rules keep clear, centre lines lined up when within
    /// the snap. Moving the pointer on lets go. Rows and streets come out straight.</summary>
    private void EdgeSnap(PlayContext c, in BuildingInfo k)
    {
        if (_war is null || _at is not { } at) return; var snap = Drawing(c).EdgeSnap; if (snap <= 0) return; if (_war.Tick - _mineAt >= 10 || _war.Tick < _mineAt) { _mineAt = _war.Tick; _mineN = _war.CopyBuildings(_mine); }
        float gw = MathF.Max(1, k.HalfWide), gd = MathF.Max(1, k.HalfDeep), gr = MathF.Max(k.HalfWide, k.HalfDeep), best = snap; Vector2? to = null; var turned = _yaw; const float Quarter = MathF.PI / 2;
        for (var i = 0; i < _mineN; i++)
        {
            ref var b = ref _mine[i]; if (b.Side != _side || b.Ruin || b.Long > 0 || (uint)b.Kind >= (uint)_every.Count) continue; var kb = _every[b.Kind]; if (kb.Does is Purpose.Pile or Purpose.Crate or Purpose.Headquarters || kb.Does.IsLine()) continue;
            var fb = Ahead(b.Yaw); var rb = new Vector2(fb.Y, -fb.X); var o = at - new Vector2(b.X, b.Z); float u = Vector2.Dot(o, rb), v = Vector2.Dot(o, fb);
            var q = MathF.Round((_yaw - b.Yaw) / Quarter); var odd = ((int)MathF.Abs(q) & 1) == 1; float ew = odd ? gd : gw, ed = odd ? gw : gd, bw = MathF.Max(1, kb.HalfWide), bd = MathF.Max(1, kb.HalfDeep);
            var sideways = MathF.Abs(u) - (bw + ew) > MathF.Abs(v) - (bd + ed); float along = sideways ? MathF.Abs(u) : MathF.Abs(v), across = sideways ? v : u, beside = sideways ? bd + ed : bw + ew;
            if (MathF.Abs(across) > beside) continue; var lined = MathF.Abs(across) <= snap ? 0 : across; var r = MathF.Max(kb.HalfWide, kb.HalfDeep) + gr + KeepClear + 0.1f;
            var flush = MathF.Max((sideways ? bw + ew : bd + ed) + KeepClear, MathF.Sqrt(MathF.Max(0, r * r - lined * lined))); var miss = MathF.Abs(along - flush) + MathF.Abs(across - lined); if (MathF.Abs(along - flush) > snap || miss >= best) continue;
            best = miss; turned = b.Yaw + q * Quarter; to = new Vector2(b.X, b.Z) + (sideways ? rb * (MathF.Sign(u) * flush) + fb * lined : fb * (MathF.Sign(v) * flush) + rb * lined);
        }
        if (to is { } spot) { _at = spot; _snapYaw = turned; }
    }

    // ---- v0.3.4 (v034-hand, B18): reach rings while placing. The ghost draws what it reaches in its own ink (green, amber, red); every one of that kind already ours draws the same
    // faintly, so gaps in cover show before the click. Guns: their fire reach (a fan where they turn only so far) and their least range dashed; the Sky gun a dashed sky ring (never read
    // as a ground gun); the spotlight its beam's fan; stores, the ship, the repair depot, crates, the listening post, the fitting hall and the bugs' towers, floors and cisterns their
    // row reach. Drawing only.
    private static bool RowRing(Purpose p) => p is Purpose.Depot or Purpose.Headquarters or Purpose.RepairDepot or Purpose.Crate or Purpose.Post or Purpose.Fitting or Purpose.Tower or Purpose.Feeler or Purpose.Cistern;
    private static bool HasRing(in BuildingInfo k) => k.Fire > 0 || k.SkyReach > 0 || k.Reach > 0 && RowRing(k.Does);
    private static void Rings(IUi ui, in BuildingInfo k, Vector2 p, float yaw, Vector4 ink, float alpha)
    {
        var look = InterfaceData.Now.Rings; var a = ink with { W = alpha }; var w = MathF.Max(0.5f, look.Width); var dashes = Math.Max(8, look.Dashes);
        if (k.Fire > 0) { if (k.Arc is > 0 and < 180) ui.Fan(p, yaw, k.Arc * MathF.PI / 180, k.Fire, a, w); else ui.Ring(p, k.Fire, a, w); if (k.FireLeast > 0) ui.DashedRing(p, k.FireLeast, a with { W = alpha * look.Least }, w, dashes); }
        if (k.SkyReach > 0) ui.DashedRing(p, k.SkyReach, a, w, dashes);
        if (k.Reach > 0 && RowRing(k.Does)) ui.Ring(p, k.Does == Purpose.Fitting ? k.Reach + MathF.Max(k.HalfWide, k.HalfDeep) /* squads fitted within (WarPanels.Fitting) */ : k.Reach, a, w);
    }
    /// <summary>The faint rings of every one of that kind already ours, standing or ordered (the bug player's Combs draw their own circles: BugCircles).</summary>
    private void OwnedRings(IUi ui, in BuildingInfo k)
    {
        if (_war is null || !HasRing(k) || Bugs && k.Does == Purpose.Tower || k.Does == Purpose.Headquarters) return; if (_war.Tick - _mineAt >= 10 || _war.Tick < _mineAt) { _mineAt = _war.Tick; _mineN = _war.CopyBuildings(_mine); }
        var alpha = InterfaceData.Now.Rings.Owned; var drawn = 0;
        for (var i = 0; i < _mineN && drawn < 96; i++) { ref var b = ref _mine[i]; if (b.Kind != k.Number || b.Side != _side || b.Ruin || b.Long > 0) continue; Rings(ui, k, new Vector2(b.X, b.Z), b.Yaw, Ui.Bone, alpha); drawn++; }
    }

    // ---- v0.3.4 (v034-hand, B22): the bug hand. With a Grow card in hand the ghost rings the place it would join (bugPlayer.placeReach) and says that place's slots; a refusal names its
    // fault in the bugs' words (bug_names.json why.noplace, why.taken.<kind>). The rules pick the place (BuildGuess.Place, its building's Number) and the key (BuildGuess.Key).
    private bool PlaceOf(int building, out PlaceNow place, out int index)
    {
        place = default; index = -1; if (building < 0 || _war is not IBugWar bw) return false; if (_war.Tick - _placesAt >= 10 || _war.Tick < _placesAt) { _placesAt = _war.Tick; _placesN = bw.CopyPlaces(_places); }
        for (var i = 0; i < _placesN; i++) if (_places[i].Building == building) { place = _places[i]; index = i; return true; } return false;
    }
    private float PlaceReach(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.BugPlayer.PlaceReach : 600; // the online guest has no battle data: hive.json's first number
    /// <summary>"Seam 0/1, Gardens 1/2" (a colony also "Burrow 1/1, Comb 0/1"; with a warren, cistern or listening floor in hand its own count too), in the bugs' words.</summary>
    private string Slots(in PlaceNow p, int index, in BuildingInfo k)
    {
        var gardens = Math.Max(p.Gardens, (p.Garden >= 0 ? 1 : 0) + (p.Garden2 >= 0 ? 1 : 0)); var s = $"{BugUi.Word("place.pit", "Seam")} {(p.Pit >= 0 ? 1 : 0)}/1, {BugUi.Word("place.garden", "Gardens")} {gardens}/{Math.Max(gardens, p.GardensMost)}";
        if (index > 0) s += $", {BugUi.Word("place.burrow", "Burrow")} {(Standing(p.Building) ? 1 : 0)}/1, {BugUi.Word("place.tower", "Comb")} {(p.Tower >= 0 ? 1 : 0)}/1";
        if (k.Does == Purpose.Warren) s += $", {BugUi.Word("place.warren", "Warren")} {p.Warrens}"; else if (k.Does == Purpose.Cistern) s += $", {BugUi.Word("place.cistern", "Cistern")} {(p.Cistern >= 0 ? 1 : 0)}/1"; else if (k.Does == Purpose.Feeler) s += $", {BugUi.Word("place.floor", "Listening floor")} {(p.Feeler >= 0 ? 1 : 0)}/1";
        return s;
    }
    private bool Standing(int number) { for (var i = 0; i < _mineN; i++) if (_mine[i].Number == number) return !_mine[i].Ruin; return false; }
    /// <summary>A refusal in the bugs' words: "taken" per kind ("This place has its dig"), else why.key; the rules' own words when there is no key.</summary>
    private string BugWhy(in BuildingInfo k) => _guess.Key switch { "" => _guess.Why, "taken" => BugUi.Word("why.taken." + k.Name, _guess.Why), var key => BugUi.Why(key) is { Length: > 0 } w ? w : _guess.Why };

    private static Vector2 Ahead(float yaw) => new(MathF.Sin(yaw), MathF.Cos(yaw));
    /// <summary>v0.3.3 (v033-ages): a work of the Hive on the Grow bar: the dead it needs ("Dead home 210 / 400") when it is the next; "Grown" when the Hive has grown it; else why not
    /// (growing already, or the one before it first). Made again when they change.</summary>
    private string GrowthMeans(in BuildingInfo k)
    {
        var n = _war is IBugWar bw ? bw.BugSummary : default; var key = (k.Number, n.GrowNext, n.DeadHome, n.DeadNeed, n.Growing >= 0, n.Grown); if (key == _growKey) return _growMeans; _growKey = key;
        var grows = _war is null ? 0 : AgesWords.GrowthOf(_war, k.Number); // the growth this work brings (hive.json growths.rows order)
        return _growMeans = grows > 0 && grows <= 1 + n.Grown ? BugUi.Why("grown") : n.Growing >= 0 ? BugUi.Why("growing") : n.GrowNext != k.Number ? BugUi.Why("growth")
            : $"{BugUi.Word("panel.dead", "Dead home")} {n.DeadHome} / {n.DeadNeed}"; // the bugs' own words (data/bug_names.json)
    }
    private (int, int, int, int, bool, int) _growKey = (-1, -2, -1, -1, false, -1); private string _growMeans = "";

    private Order Plan(in BuildingInfo k, Vector2 at, Vector2 to, byte dir = 0) => new(k.Does == Purpose.Growth ? OrderKind.Grow /* v0.3.3 (v033-ages): the Hive's next work */ : OrderKind.Build, -1, at.X, at.Y, to.X, to.Y, k.Number, Dir: dir, Force: _over >= 0 && !k.Does.IsLine()); // Force: built over one of ours (Improve)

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

    /// <summary>v0.1.3 (#35): a trench's card says what it takes to dig the piece being drawn (its time is for each metre); before the first click no time at all (one metre's would
    /// read as the whole trench's).</summary>
    /// <summary>v0.1.4 (note 6, the owner: "the price and time is already displayed with an icon doesnt ALSO need text"): a line's price is for each builders.lineStep metres and its time
    /// for each metre; the card says so small beside the icons, not in its words. A trench being drawn shows its whole time (TrenchSeconds), so no "/m" then.</summary>
    private string PricePer(in BuildingInfo k) => k.Does == Purpose.Airstrip ? CostCard.PerStep(_strip.Piece) /* v0.3.10 (v0310-hand): a piece */ : k.Does.IsLine() ? CostCard.PerStep(_step) : "";
    private string TimePer(in BuildingInfo k, bool held) => k.Does == Purpose.Airstrip ? PricePer(k) : k.Does.IsLine() && !(held && k.Does == Purpose.Trench) ? CostCard.PerMetre : "";
    private float TrenchSeconds(in BuildingInfo k) => k.Does != Purpose.Trench ? k.Seconds : _from is { } f && _at is { } t && Vector2.Distance(f, t) is var m && float.IsFinite(m) && m >= 1 ? k.Seconds * m : 0;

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
        var line = k.Does.IsLine(); var g = _war!.CanBuild(o); _guess = g; if (!g.Can) { /* v0.1.8 (ui, item 14): the reason shows once, on the ghost at the cursor (_guess is this click's answer), not again at the bottom */ if (g.Outside) _edge.Flash(InterfaceData.Now.Influence.Flash); if (!line) _from = null; return false; }
        // Build 5 (the owner): no refusal for want of goods: it is ordered and waits for them, like Factorio's blueprints.
        c.Battle.Give(o with { Group = Diggers(c, k), Then = line ? _pieces++ > 0 : more }); /* v0.1.2: Shift+click (and a line's next pieces) go after what the team does, first to last */ c.Deeds.Did("place " + k.Name);
        if (_for == "workers" && c.HandsN > 0 && (!line || _pieces == 1)) Commands.GiveLabour(c, c.Hands.AsSpan(0, c.HandsN), 2, 0); // v0.3.2 (v032-workers, G02): the labourers in hand build it (a line: from its first piece on)
        if (k.Does != Purpose.Growth) { _one[0] = !Bugs && g.Snapped && k.OnWall == 0 ? new UndoRing.Spot(k.Number, g.SnapX, g.SnapZ) /* v0.3.10 (v0310-hand): where the rules put it */ : new UndoRing.Spot(k.Number, o.Force ? Centre(o).X : (o.X + (line ? o.ToX : o.X)) / 2, o.Force ? Centre(o).Y : (o.Z + (line ? o.ToZ : o.Z)) / 2, line); _undo.Placed(_one); } /* v0.1.2 (ui-build W4): one step for Ctrl+Z; v0.3.4 (v034-hand): never the Hive's next work */ if (!g.CanPay) Say(WaitingFor(k.Cost)); if (!line) _from = null; if (!more) { Drop(c); _open = false; } return true;
    }

    /// <summary>An Improve stands where the building it replaces stands (the ghost was put on it).</summary>
    private Vector2 Centre(in Order o) { for (var i = 0; i < _mineN; i++) if (_mine[i].Number == _over) return new Vector2(_mine[i].X, _mine[i].Z); return new Vector2(o.X, o.Z); }

    /// <summary>v0.1.1 (A3 note 29): "Waiting for iron", or "Waiting for iron and copper", for the goods of a price we don't hold enough of now ("Waiting for goods" when the store counts it as held).</summary>
    private string WaitingFor(Cost cost, int times = 1)
    {
        if (_war!.Tick - _stocksAt >= 10 || _war.Tick < _stocksAt) { _stocksAt = _war.Tick; _stocksN = _war.CopyStocks(_side, _stocks); }
        Span<Good> shortOf = stackalloc Good[8]; var n = 0;
        foreach (var g in (ReadOnlySpan<Good>)[Good.Iron, Good.Copper, Good.Coal, Good.Food, Good.Howitzer, Good.Mortar, Good.Steel, Good.Stone /* v0.3.4 (v034-stores) */])
        {
            var need = cost[g] * times; if (need <= 0) continue; var has = 0; for (var i = 0; i < _stocksN; i++) if (_stocks[i].Good == g) has += _stocks[i].Has; if (has < need && n < shortOf.Length) shortOf[n++] = g;
        }
        if (n == 0) return "Waiting for goods"; var s = "Waiting for "; for (var i = 0; i < n; i++) s += (i == 0 ? "" : i == n - 1 ? " and " : ", ") + (Bugs ? BugUi.Good(_war, shortOf[i]) : _war.NameOf(shortOf[i])).ToLowerInvariant(); return s;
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
        if (_open || c.Planning >= 0) _have.Refresh(_war, _side); // v0.1.1 (cards, A4.4): what is in store, for the red numbers on the tiles, the card and the placing label
        Waiting(c, ui); // Build 5: ordered ghosts that wait (a flashing icon) and what each waits for under the mouse
        var inHand = Planned(c); Places.OreYard.Placing = inHand is { Does: Purpose.Mine }; Places.OreYard.PlacingDigs = inHand is { Does: Purpose.Mine } dig ? dig.Digs : null; /* v0.3.4 (v034-stores): a quarry brightens stone fields only */ Places.OreYard.PlacingPatch = Places.OreYard.Placing && _guess.Can ? _guess.Patch : -1; // v0.1.2 (ui-build W4): bright field edges with an Ore Mine in hand
        if (inHand is { } k) Ghost(c, ui, k); if (_takeUp) TakeUpGhost(c, ui); _decon.Marks(c, ui); _strip.Marks(c, ui, _mouse, _overPanel, dt, inHand is { Does: Purpose.Airstrip }); /* v0.3.10 (v0310-hand) */ Lines(ui); Edge(c, ui, dt); if (_copy.Active) _copy.Draw(c, ui, _every);
        if (_open || _copy.Holding) Bar(c, ui); // v0.1.1 (A3 note 12): one Build button, the command panel's (and B); the separate "Build (B)" box is gone; v0.1.2: open while a copy is in hand (to save it)
        if (_now < _saidUntil) { var w = _said.Length * 7.6f + 28; var p = new Vector2(ui.Size.X / 2 - w / 2, ui.Size.Y - 330); ui.Box(p, new Vector2(w, 26), Dark, 4); c.Labels.Keep(p, new Vector2(w, 26)); ui.TextAt(p + new Vector2(w / 2, 13), _said, Cannot with { Y = 0.45f }, 15, true); }
    }

    /// <summary>The menu sits ABOVE the command panel (the owner), its width, growing upward; with nothing in hand, above the same corner. It scrolls when the window is short.</summary>
    private void Bar(PlayContext c, IUi ui)
    {
        var wide = 4 * 92f + 22; /* v0.3.3 (v033-panel, H05): a squad's list is drawn too (it was hidden, and held the order keys while "open") */ var bottom = new Vector2(ui.Size.X - 164 - wide, ui.Size.Y - 8);
        if (ui is Ui u) { if (u.Where("orders.block", out var block)) { wide = block.Size.X; bottom = block.At - new Vector2(0, 6); } if (_barH <= 0 && u.Where("panel build", out var was)) _barH = was.Size.Y; }
        var room = MathF.Max(160, bottom.Y - 60); var tall = _barH > 0 ? MathF.Min(_barH, room) : 380; var at = new Vector2(bottom.X, bottom.Y - tall);
        if (ui.Panel("build", Bugs ? BugUi.Word("bar.title", "Grow") : _for switch { "plough" => "Build: Construction Vehicle", "workers" => "Build: labourers", "squad" => "Build: rifle squad", _ => "Build" }, at, new Vector2(wide, _barH > room ? room : 0), false))
        {
            // v0.1.1 (item 19, A3 note 13, the owner): one list, no tabs, nothing locked shown (v0.3.4: a locked kind's square stays dark; v0.3.5: it says Needs Research, nothing more), no Make list (units are made at the ship, recipes at each works).
            if (!Bugs && _for is "engineers" or "plough" or "workers") { ui.Call("build.takeup"); if (ui.Button(_takeUp ? "Deconstructing" : "Deconstruct", 176)) Deconstruct(c); } // Build 5 (item 11, the owner): one Deconstruct for everything
            if (!Bugs && _for is "engineers" or "plough") Tools(c, ui); // v0.1.2 (ui-build W4): Copy, Undo, the pages, saved layouts
            ui.Text(Help(c), Ui.Dim, 14);
            // v0.1.1 (cards, A4 note 26, the owner): picture tiles, each with its name and price in icons (red where short) and its letter in the corner; resting the mouse on one shows its card
            // beside the bar, and the card of what is in hand stays there while placing.
            var inner = ui is Ui r ? r.Room : wide - 20; var hovered = false; var across = Math.Max(1, (int)((inner + 7) / (UiStyle.Tile + 7))); var tile = MathF.Max(UiStyle.Tile, (inner - (across - 1) * 7) / across);
            if (_page >= Pages) _page = 0; var drawn = 0; var squad = _for == "squad"; // v0.1.3 (playtest #45): only the page shown, so every tile on it has its letter
            for (var j = 0; j < Letters.Length; j++)
            {
                var sq = Square(j); var on = _lay[sq]; if (squad && on is null) break; // v0.3.4 (v034-hand, B19): every square of the page; a rifle squad's list packed
                if (on is not { } k || _dark[sq]) { if (ui is not Ui d) continue; if (drawn++ % across != 0) ui.SameLine(); var box = d.Reserve(tile, CostCard.TileTall(tile, 1, 0)); ui.Box(box.At, box.Size, DarkSquare, 4); if (on is not null) Locked(d, box.At, box.Size); continue; } // empty: a dark square, nothing in it; locked: the same square, saying Needs Research
                if (drawn++ % across != 0) ui.SameLine(); ui.Call("build." + k.Name); var picture = CostCard.BuildingPicture(k.Name);
                if (ui is not Ui t) { if (ui.Tile(picture, Shown(k), tile)) Pick(c, k); continue; }
                if (t.Tile(picture, Shown(k), tile, null, k.Cost, _have.Have)) Pick(c, k);
                var spot = t.LastTile; ui.TextAt(spot.At + new Vector2(5, 3), Letters[j], Ui.Glow, 12); // v0.1.2 (board q50): the letters of the page shown
                if (t.LastHover) { t.Card(picture, Shown(k), CardMeans(k), k.Cost, k.Does == Purpose.Trench ? 0 : k.Seconds /* v0.1.3 (#35): a trench's time is for each metre */, _have.Have, 0, null, null, true, PricePer(k), TimePer(k, false)); hovered = true; } // v0.1.1b (note 11): on top of the menu, not over the middle
            }
            if (!hovered && Planned(c) is { } held && ui is Ui panel) panel.Card(CostCard.BuildingPicture(held.Name), Shown(held), held.Means /* v0.1.8 (ui): in hand, the help line above says how to lay it */, held.Cost, TrenchSeconds(held) /* v0.1.3 (#35) */, _have.Have, 0, null, null, true, PricePer(held), TimePer(held, true)); // v0.1.3 (playtest #23): the card of what is in hand stays on the build panel, never over the field
            if (Pages > 1) { ui.Call("build.page"); if (ui.Button(PageWords(), 260)) _page = (_page + 1) % Pages; } // v0.1.2 (board q50): Tab, or this, flips the letters to the next twelve
            if (Bugs) { var bu = ui as Ui; ui.Call("build.undo"); var undo = _bugUndo ??= BugUi.Word("button.undo", "Undo") + " (Ctrl+Z)"; if (bu?.IconButton("order.undo", undo, 176, _undo.Count == 0 ? BugUi.Word("why.noundo", "Nothing to undo") : null) ?? ui.Button(undo, 176)) Undo(c); } // v0.3.4 (v034-hand, B22): the bug player's Undo
            ui.Space(2);
            if (_for == "engineers" && c.Planning >= 0 && Planned(c) is { } dug && dug.Does.IsDug()) { ui.Call("build.diggers"); if (ui.Button(_byHands ? "Dug by: labourers" : "Dug by: Engineers", 176)) { _byHands = !_byHands; Say(_byHands ? "Labourers dig it" : "Engineers dig it"); } }
        }
        ui.EndPanel();
    }

    /// <summary>The menu's help line, short (A3 added point 12, note 29): what the mouse does with what is in hand.</summary>
    private string Help(PlayContext c) => _copy.Holding ? "Click: place. R: turn. Right click: cancel" : Planned(c) is not { } k ? "Pick a building"
        : k.Does == Purpose.Airstrip ? "Press at the home end and drag. Shift: another. Right click: cancel"
        : k.Does.IsLine() ? "Click where it begins, then each piece, or drag a piece. Shift: straight. Ctrl: no snap. Right click: end"
        : k.Does == Purpose.Hangar ? "Click beside an airstrip. Shift: place more. Right click: cancel" // v0.3.10 (v0310-hand)
        : "Hold and drag: turn. Shift: place more. Right click: cancel"; // v0.1.2 (ui-build W4): the left button aims. v0.1.8 (ui, item 29): "cancel", as everywhere else

    private string _pageWords = ""; private int _pageKey = -1;
    /// <summary>"Page 2 of 2 (Tab)", made again only when the page or their number changes.</summary>
    private string PageWords()
    {
        var real = _pageOf[Math.Clamp(_page, 0, Math.Max(0, _pagesN - 1))]; var key = (_page * 64 + Pages) * 64 + real + (Bugs ? 1 << 20 : 0) + (_for == "squad" ? 1 << 21 : 0); if (key == _pageKey) return _pageWords; _pageKey = key;
        var name = _for == "squad" ? "" : Bugs ? real switch { 0 => BugUi.Word("page.places", "Places"), 1 => BugUi.Word("page.growths", "Growths"), _ => "" } : PageName(real); // v0.3.4 (v034-hand, B19): "Page 2 of 3: Army (Tab)"
        return _pageWords = name == "" ? $"Page {_page + 1} of {Pages} (Tab)" : $"Page {_page + 1} of {Pages}: {name} (Tab)";
    }
    private string[] _pageNames = OurPages; private string? _bugUndo;
    private string PageName(int real) => (uint)real < (uint)_pageNames.Length ? _pageNames[real] : "";

    /// <summary>v0.1.2 (ui-build W4; B5 item 1, B13 gap 48): Copy and Undo with their icons, then the copy in hand kept under a name, and the saved layouts, each with its small plan.</summary>
    private void Tools(PlayContext c, IUi ui)
    {
        var u = ui as Ui; ui.Call("build.copy"); if (u?.IconButton("order.copy", "Copy (Ctrl+C)", 176, null, _copy.Boxing) ?? ui.Button("Copy (Ctrl+C)", 176)) { if (c.Planning >= 0) Drop(c); _takeUp = false; _copy.StartBox(); }
        ui.SameLine(); ui.Call("build.undo"); if (u?.IconButton("order.undo", "Undo (Ctrl+Z)", 176, _undo.Count == 0 ? "Nothing to undo" : null) ?? ui.Button("Undo (Ctrl+Z)", 176)) Undo(c);
        if (_copy.Holding)
        {
            ui.Call("build.layout.name"); ui.TextBox("layout name", ref _layoutName, 176); ui.SameLine(); ui.Call("build.layout.save");
            if (u?.IconButton("order.layout", "Save layout", 176, LayoutStore.Clean(_layoutName) == "" ? "Name it first" : null) ?? ui.Button("Save layout", 176)) { if (LayoutStore.Save(_layoutName, _copy.InHand, _every)) { Say("Saved"); c.Deeds.Did("save layout"); } else Say("Not saved"); }
        }
        var all = LayoutStore.All; if (all.Count == 0) return; ui.Text("Saved layouts", Ui.Bone, 14);
        for (var i = 0; i < all.Count; i++)
        {
            var l = all[i]; var pieces = LayoutStore.Pieces(l, _every); if (u is not null) { var spot = u.Reserve(36, 36); CopyTool.Plan(ui, spot.At, 36, pieces, _every); ui.SameLine(); }
            ui.Call("build.layout." + l.Name); if (ui.Button(l.Name, 220)) { if (c.Planning >= 0) Drop(c); _takeUp = false; _copy.Take(pieces); c.Deeds.Did("layout " + l.Name); }
            ui.SameLine(); ui.Call("build.layout.forget." + l.Name); if (ui.Button("x", 30)) { LayoutStore.Forget(l.Name); return; }
        }
    }
    /// <summary>A name made of words, for the smoke scripts: "Gun truck" is "gun_truck".</summary>
    public static string Key(string shown) => shown.ToLowerInvariant().Replace(' ', '_');

    /// <summary>Banks and trench lines still to be dug: a line on the ground, the dug part solid. The picture leaves lines out.</summary>
    private void Lines(IUi ui)
    {
        var n = _war!.CopyBuildings(_all); for (var i = 0; i < n; i++)
        {
            ref var b = ref _all[i]; if (b.Long <= 0 || b.Built >= 1 || b.Ruin || b.Side != _side || (uint)b.Kind < (uint)_every.Count && _every[b.Kind].Does == Purpose.Airstrip /* v0.3.10: StripTool.Marks */) continue; var dir = new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); var a = new Vector2(b.X, b.Z) - dir * (b.Long / 2); var e = a + dir * b.Long;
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
        if (k.Does == Purpose.Airstrip) { _strip.Draw(c, ui, _have.Have); Blocker(ui, _guess); return; } // v0.3.10 (v0310-hand)
        if (_at is not { } here) return; var line = k.Does.IsLine(); var a = _from ?? here;
        if (!line) { FreeGhost(c, ui, k, a, here); GhostIcon(c, ui, k, here); return; }
        var o = _from is null ? Plan(k, a, here) : LinePlan(k, a, here);
        var key = $"{o.X:0.0} {o.Z:0.0} {o.ToX:0.0} {o.ToZ:0.0} {k.Number}"; if (key != _guessKey || c.Live.Due(_war!.Tick, 10)) { _guessKey = key; _guess = _war!.CanBuild(o); Words(k, a, here, line); }
        var ink = InkOf(_guess);
        Places.GhostHand.Add(k.Number, o.X, o.Z, o.ToX, o.ToZ, 0, LookOf(_guess));
        ui.Line(a, here, ink, 4); if (_from is null) ui.Ring(here, 1.5f, ink, 2); if (_endSnap != SnapTo.None) ui.Ring(here, 2.2f, Ui.Bone, 2.5f); // the snap: a ring where it joins
        if (_straight && _from is { } f && _before is { } way) for (var i = 0; i < 10; i++) ui.Line(f + way * (i * 4), f + way * (i * 4 + 2), Ui.Bone with { W = 0.5f }, 1.5f); // straight on from the piece before
        Reach(c, ui); Blocker(ui, _guess); SayPlan(c, ui, here, MathF.Max(2, k.Height) + 1); if (_from is null) GhostIcon(c, ui, k, here);
    }

    /// <summary>v0.3.2 (playtest, item 5): seen from far off (past interface.json cards.ghostIconFrom metres across) the footprint's lines are thinner than a point, so the building's own
    /// picture stands on the spot too, tinted as the ghost is (green, amber waiting, red refused).</summary>
    private void GhostIcon(PlayContext c, IUi ui, in BuildingInfo k, Vector2 here)
    {
        var look = InterfaceData.Now.Cards; if (c.Camera.ViewWidthMetres <= look.GhostIconFrom || ui is not Ui u || u.Project is not { } project || !project(here, 0, out var at)) return;
        var size = look.GhostIcon; var ink = InkOf(_guess) with { W = 1 }; u.Box(at - new Vector2(size / 2 + 3), new Vector2(size + 6), new Vector4(0, 0, 0, 0.6f), 4); u.Box(at - new Vector2(size / 2 + 3), new Vector2(size + 6, 2), ink, 0);
        u.Icon(CostCard.BuildingPicture(k.Name), at - new Vector2(size / 2), size, ink);
    }

    /// <summary>v0.1.1 (A3 note 15): the ghost's one label, in short lines (_say1, _say2, _say3): white, or red with the rules' reason; a waiting line amber.</summary>
    private void SayPlan(PlayContext c, IUi ui, Vector2 map, float lift) => SayPlan(c, ui, map, lift, _guess.Can);
    private void SayPlan(PlayContext c, IUi ui, Vector2 map, float lift, bool can)
    {
        var ink = can ? Ui.Bone : Cannot with { Y = 0.45f, Z = 0.3f };
        if (ui is not Ui u) { if (_sayAll != "") ui.Word(map, lift, _sayAll, ink, 15); if (_say2 != "") ui.Word(map, lift, _say2, ink, 14); if (_say3 != "") ui.Word(map, lift, _say3, Waits, 14); return; }
        if (_say1 == "" && _say2 == "" && _say3 == "") return; // v0.1.2 (ui-build W4): only what changes as the mouse moves; the card on the build panel has the rest
        if (u.Project is not { } project || !project(map, lift, out var at) || at.X < -50 || at.Y < -20 || at.X > ui.Size.X + 50 || at.Y > ui.Size.Y + 50) return;
        Span<LabelLine> lines = [default, default, default]; var n = 0;
        if (_say1 != "") lines[n++] = new LabelLine(_say1, ink, 15, _sayCost, _saySeconds, _have.Have); if (_say2 != "") lines[n++] = new LabelLine(_say2, _say2.StartsWith("Waiting for", StringComparison.Ordinal) ? Waits : ink, 14); if (_say3 != "") lines[n++] = new LabelLine(_say3, Waits, 14);
        c.Labels.Say("plan", at, Labels.Chosen, lines[..n]);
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
        var p = here; var yaw = Yaw; var key = $"{p.X:0.0} {p.Y:0.0} {yaw:0.00} {k.Number}";
        if (key != _guessKey || c.Live.Due(_war!.Tick, 10)) { _guessKey = key; _guess = _war!.CanBuild(Plan(k, p, p + Ahead(yaw) * 10)); Words(k, p, p, false); if (k.Does == Purpose.Hangar) HangarWords(c, k); /* v0.3.10 (v0310-hand) */ }
        if (_guess.Snapped && (Bugs || k.OnWall == 0)) /* v0.3.10 (v0310-hand): and whatever the rules move to its place, a hangar beside its strip */ { p = new Vector2(_guess.SnapX, _guess.SnapZ); yaw = _guess.SnapYaw; } // v0.3.4 (v034-hand for v034-hive, B15): grown on a husk of its kind: the ghost stands on it
        var fw = Ahead(yaw); var r = new Vector2(fw.Y, -fw.X); float w = MathF.Max(1, k.HalfWide), d = MathF.Max(1, k.HalfDeep); Span<Vector2> q = stackalloc Vector2[4]; var ink = InkOf(_guess);
        Places.GhostHand.Add(k.Number, p.X, p.Y, p.X, p.Y, yaw, LookOf(_guess));
        q[0] = p - r * w - fw * d; q[1] = p + r * w - fw * d; q[2] = p + r * w + fw * d; q[3] = p - r * w + fw * d; for (var j = 0; j < 4; j++) ui.Line(q[j], q[(j + 1) & 3], ink, 3);
        for (var j = 0; j < 4; j++) { var b0 = q[j] + Vector2.Normalize(q[j] - p) * 2.1f; var b1 = q[(j + 1) & 3] + Vector2.Normalize(q[(j + 1) & 3] - p) * 2.1f; for (var t = 0f; t < 0.99f; t += 0.2f) ui.Line(Vector2.Lerp(b0, b1, t), Vector2.Lerp(b0, b1, t + 0.1f), ink with { W = 0.4f }, 1.5f); } // the 1.5 m kept clear, dashed
        Arrow(ui, p + fw * d, fw, _aiming ? 6 : 3, ink); // turning: a longer arrow
        Rings(ui, k, p, yaw, ink, InterfaceData.Now.Rings.Ghost); OwnedRings(ui, k); // v0.3.4 (v034-hand, B18): what it reaches, and the same of ours already standing, faint
        if (Bugs && PlaceOf(_guess.Place, out var place, out _)) ui.Ring(new Vector2(place.X, place.Z), PlaceReach(c), BugCircles.LinkInk with { W = 0.45f }, 2); // v0.3.4 (v034-hand, B22): the place it would join
        if (k.Does == Purpose.Hangar) HangarLot(c, ui, ink); // v0.3.10 (v0310-hand, WarBar.Hangar.cs)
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
            ref var b = ref _mine[i]; if (b.Side != _side || b.Ruin || b.Built >= 1 && !b.Waiting || (uint)b.Kind >= (uint)_every.Count) continue; var k = _every[b.Kind];
            if (b.Waiting && b.Short != Good.None && ui is Ui u && u.Project is { } project && project(new Vector2(b.X, b.Z), MathF.Max(2, k.Height) + 2.5f, out var at) && at.X > -30 && at.Y > -30 && at.X < ui.Size.X + 30 && at.Y < ui.Size.Y + 30)
            {
                var box = new Vector2(22, 22); c.Labels.Keep(at - box / 2, box); ui.Box(at - box / 2, box, Waits with { W = 0.85f * on }, 5); ui.TextAt(at, "!", Dark with { W = on }, 17, true); // the flashing icon: goods are short (Build 5 gaps: only while they are)
            }
            if (mouse is { } m && hovered < 0 && b.Long > 0 && k.Does != Purpose.Airstrip /* v0.3.10: StripTool.Marks */ && Over(b, k, m)) hovered = i; // v0.1.1 (A3 note 16): one label per outline: buildings have their own (WarLabels); only lines, which have none, are told here
        }
        if (hovered < 0) return; ref var h = ref _mine[hovered]; var kind = _every[h.Kind]; var shortNow = h.Waiting && h.Short != Good.None;
        var words = h.Built > 0 || h.Gain > 0 ? $"{(kind.Does.IsDug() ? "Digging in" : Bugs ? BugNames.Shown("label.growing", "Being grown") : "Being built")}, {Done(h.Built)}%{WarLabels.Left(h.Built, h.Gain)}" : h.Why != "" ? h.Why : "Waiting for Engineers"; // v0.3.4 (v034-hand, B20): and about how long is left // v0.1.8 (ui, item 7): a trench or foxhole being dug says it once, with how far // the rules' own words: "Waiting for iron", "Waiting for Engineers"
        c.Labels.Say(ui, "waits", new Vector2(h.X, h.Z), MathF.Max(2, kind.Height) + 1, Labels.Chosen, words, shortNow ? Waits : Ui.Bone, 14);
    }

    /// <summary>v0.1.8 (round 2, item 3): the line under the mouse (as <see cref="Waiting"/> finds it) is a trench or foxhole being dug, so its "Digging in, N%" label shows.</summary>
    private bool HoleUnder(PlayContext c)
    {
        if (c.Planning >= 0 || _overPanel || c.Ground(_mouse) is not { } m) return false; if (_war!.Tick - _mineAt >= 10 || _war.Tick < _mineAt) { _mineAt = _war.Tick; _mineN = _war.CopyBuildings(_mine); }
        for (var i = 0; i < _mineN; i++)
        {
            ref var b = ref _mine[i]; if (b.Side != _side || b.Ruin || b.Built >= 1 && !b.Waiting || (uint)b.Kind >= (uint)_every.Count || b.Long <= 0) continue; var k = _every[b.Kind];
            if (Over(b, k, m)) return b.Built > 0 && k.Does.IsDug();
        }
        return false;
    }

    /// <summary>The mouse is over an ordered building's footprint, or near an ordered line.</summary>
    private static bool Over(in BuildingNow b, in BuildingInfo k, Vector2 m)
    {
        var f = new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); var d = m - new Vector2(b.X, b.Z);
        if (b.Long > 0) return MathF.Abs(Vector2.Dot(d, f)) <= b.Long / 2 + 1 && MathF.Abs(Vector2.Dot(d, new Vector2(f.Y, -f.X))) <= MathF.Max(2.5f, k.HalfWide) /* v0.3.10 (v0310-hand): an airstrip is wide */;
        return MathF.Abs(Vector2.Dot(d, f)) <= MathF.Max(1.5f, k.HalfDeep) && MathF.Abs(Vector2.Dot(d, new Vector2(f.Y, -f.X))) <= MathF.Max(1.5f, k.HalfWide);
    }

    /// <summary>v0.1.1 (A3 notes 15, 29): the ghost's words in short lines: why not; or "Mine: 30 iron, 20 s" (a line: its length and price for each stretch), for a mine
    /// "On iron ore: 91,941 left", and "Waiting for iron" when it would wait for goods.</summary>
    private void Words(in BuildingInfo k, Vector2 a, Vector2 here, bool line)
    {
        _say2 = _say3 = ""; var slots = Bugs && !line && PlaceOf(_guess.Place, out var pl, out var pi) ? Slots(pl, pi, k) : ""; // v0.3.4 (v034-hand, B22): the place's slots
        if (!_guess.Can) { Say1(Bugs ? BugWhy(k) : _guess.Why); _say2 = slots; return; } var free = CostCard.Free(k.Cost); var seconds = _byHands && k.Does.IsDug() ? 0 : _guess.Seconds; // v0.1.1 (cards): the price as icons after the words
        if (!line) Say1(_over >= 0 ? "Improve" : Shown(k), free && seconds <= 0 ? null : k.Cost, seconds); else if (_from is null) Say1(Shown(k)); // v0.1.3 (playtest #23): no card over the field; one small line by the ghost, its name and price
        else Say1($"{k.Shown}: {Vector2.Distance(a, here):0} m{(free ? "" : $", each {_step:0} m")}", free && seconds <= 0 ? null : k.Cost, seconds);
        if (k.Does is Purpose.Mine && _guess.Patch >= 0)
        {
            if (_war!.Tick - _patchesAt >= 20 || _war.Tick < _patchesAt) { _patchesAt = _war.Tick; _patchesN = _war.CopyPatches(_patches); }
            for (var i = 0; i < _patchesN; i++) if (_patches[i].Number == _guess.Patch) { ref var p = ref _patches[i]; _say2 = $"On {_war.NameOf(p.Good).ToLowerInvariant()}{(p.Good is Good.Iron or Good.Copper ? " ore" : "")}: {Math.Max(0, p.Left).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} left"; break; }
        }
        if (slots != "") { if (_say2 == "") _say2 = slots; else _say3 = slots; }
        if (!_guess.CanPay) { var wait = WaitingFor(k.Cost, line ? Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(a, here) / MathF.Max(1, _step) - 0.001f)) : 1); if (_say2 == "") _say2 = wait; else _say3 = wait; }
    }

    /// <summary>Build 5 (item 11): smart Deconstruct (DeconstructTool.cs): drag a square, where it starts decides what goes; a click marks one thing. Right click or Esc ends it.</summary>
    private void TakeUp(PlayContext c, PlayInput input) { if (!_decon.Update(c, input)) _takeUp = false; if (_decon.Given is { } box) { _decon.Given = null; _undo.Marked(box.From, box.To); } } // v0.1.2 (ui-build W4): a box of marks is one undo step
    private void TakeUpGhost(PlayContext c, IUi ui) => _decon.Draw(c, ui);

    /// <summary>An arrow on the ground from a place, so long, pointing along f.</summary>
    private static void Arrow(IUi ui, Vector2 from, Vector2 f, float length, Vector4 ink) { var tip = from + f * length; var r = new Vector2(f.Y, -f.X); ui.Line(from, tip, ink, 2); ui.Line(tip, tip - f * 0.35f + r * 0.25f, ink, 2); ui.Line(tip, tip - f * 0.35f - r * 0.25f, ink, 2); }

    public void Dispose() => Places.GhostHand.Clear(); // v0.3.10 (v0310-hand): what was in hand is static and would stand in the next battle drawn without a build bar (Spectate, behind the menu)
}
