using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// The war's panels: the building in hand (the headquarters with its two lines, a works and what it makes, a depot and its supply), and beside them research, supply over the
/// whole side. Everything shown is asked of <see cref="IWar"/>; every button gives an <see cref="Order"/>. What can't be done now is grey and says why, with the count where a limit bites.
/// v0.1.2 (ui-build W4; B13 gaps 25, 45-47, 49, 53): Ctrl+click on one of our buildings takes every one of its kind on screen (the panel says how many; a recipe, Stop production, the
/// meeting point and Deconstruct go to all); at the ship a right click on a make tile keeps making it (a loop mark; it waits for goods, never stops), Shift+click queues five, each
/// tile says how many wait and a right click takes the last back; Improve where research gave a better kind; the next idle building on its key; while Supply is open, faint lines
/// from each building to where its goods go, amber where they wait, red where cut.
/// </summary>
public sealed partial class WarPanels : IPlayPart
{
    private const float Wide = 400; private static Vector4 Green => Palette.Good; private static Vector4 Amber => Palette.Warn; private static Vector4 Red => Palette.Bad; // v0.1.2 (app): good, careful and bad from the colour set the player chose (AppLook.cs)
    private readonly IWar? _war; private readonly QueueNow[] _queue = new QueueNow[32]; private readonly StoreNow[] _store = new StoreNow[16]; private readonly StockNow[] _stock = new StockNow[16]; private readonly LineNow[] _lines = new LineNow[256]; private readonly BuildingNow[] _all = new BuildingNow[IWar.MostBuildings + 64]; private readonly KitInfo[] _kits = new KitInfo[16]; private int _kitN;
    private IReadOnlyList<MakeInfo> _makes = []; private IReadOnlyList<RecipeInfo> _recipes = []; private IReadOnlyList<BuildingInfo> _kinds = []; private long _asked = -100; private int _linesN, _allN;
    private bool _rally, _supply, _point; private float _now; private long _treeAsked = -1; // v0.1.2 (defences W3): _point: a spotlight's Point waits for its spot
    // v0.1.2 (ui-build W4): several of one kind chosen at once (Ctrl+click): their Numbers, for the building in hand _groupOf; the window's size as last drawn; the next idle building's turn.
    private readonly int[] _group = new int[256]; private int _groupN, _groupOf = -1; private Vector2 _window = new(1920, 1080); private int _idleTurn = -1;
    /// <summary>Build 4: the research tree (Play/ResearchTree.cs), opened with I and the Research buttons. It replaced the Research list.</summary>
    private readonly ResearchTree _tree = new();
    /// <summary>v0.2.1 (v021-bugui): in a war played as the bugs, the lessons page takes the research tree's key and button, the swarm panel takes Supply's, and the bugs' own buildings
    /// have their own panels (BugPanels.cs, LessonsPage.cs).</summary>
    private readonly LessonsPage _lessons = new(); private readonly BugPanels _bug = new(); private bool _bugs;
    /// <summary>The research tree, or in a bug war the lessons page, is open.</summary>
    private bool TreeOpen { get => _bugs ? _lessons.Open : _tree.Open; set { if (_bugs) _lessons.Open = value; else _tree.Open = value; } }

    public string Name => "Panels";
    public int Order => 55;
    /// <summary>The meeting point is being chosen: the next click on the ground sets it.</summary>
    public bool Rallying => _rally;

    public WarPanels(PlayContext c)
    {
        _war = c.War;
        // v0.3.2 (playtest, item 2): the Meeting point tool takes a click on the small map too (WarMap asks c.MapPoint); made once here, no garbage a frame
        _mapRally = at => { if (!_rally || c.ChosenBuilding < 0) return false; foreach (var n in Chosen(c)) c.Battle.Give(new Order(OrderKind.Rally, n, at.X, at.Y)); c.Deeds.Did("rally"); _rally = false; return true; };
    }
    private readonly Func<Vector2, bool> _mapRally;
    /// <summary>Opens the Supply panel (the resource strip's click).</summary>
    public void ShowSupply(PlayContext c) { if (_supply) return; _supply = true; c.Deeds.Did("open supply"); }

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; _keyTile = -1; c.MakeLetters = false; if (_war is null) return; if (_rally && c.ChosenBuilding >= 0 && !Commands.SendsTroops(c, c.ChosenBuilding)) _rally = false; /* v0.3.10 (v0310-hand): another building was taken in hand, one without a meeting point (a hangar, from the Make bar) */ c.MapPoint = _rally ? _mapRally : null; _bugs = BugUi.Playing(c); if (_war.Tick - _asked >= 20 || _kinds.Count == 0) Ask();
        MakeKeys(c, input); // v0.3.4 (v034-hand, B29): a making building alone in hand: the build letters make by tile (first, before any deed that shares a letter)
        if (_groupOf != c.ChosenBuilding) { _groupN = 0; _groupOf = -1; } // the building in hand changed: the group is let go
        if (_groupOf != c.ChosenBuilding && c.ChosenBuilding >= 0 && c.ChosenBuildings.Count > 1 && c.ChosenBuildings.Contains(c.ChosenBuilding)) { _groupN = 0; foreach (var h in c.ChosenBuildings) if (_groupN < _group.Length) _group[_groupN++] = h; _groupOf = c.ChosenBuilding; } // Wave 4 join: a group the commands chose (a building number key, rtsui) is the panel's group too
        if (input.Ctrl && !input.Alt && input.LeftPressed && !input.OverPanel && c.Planning < 0 && !c.BarOpen && c.Direct == DirectView.None && !c.MapOpen) ManyOfKind(c, input); // Ctrl+click: every one of a kind
        if (!input.Ctrl && !input.Alt && !c.BarOpen && c.Direct == DirectView.None && input.Take(c.Map["idle.building"])) { if (_bugs) NextIdlePlace(c); else NextIdle(c); } // B13 gap 49 (v0.2.1: the humans' works only; v0.3.6, v036-bughand, D23: the bug player's places too)
        if (!input.Ctrl && !input.Alt && !c.BarOpen && c.Direct == DirectView.None && input.Take(c.Map["research"])) { TreeOpen = !TreeOpen; if (TreeOpen) c.Deeds.Did(_bugs ? "open lessons" : "open research"); }
        if (TreeOpen && input.Take("Escape") && (_bugs || !_tree.ClearFind())) TreeOpen = false; // Build 5 (item 22): Esc clears the research search first
        c.ResearchOpen = TreeOpen; // v0.1.8 (ui, item 13)
        if (_supply && !TreeOpen && input.Take("Escape")) _supply = false; // v0.1.1b (tutorial-run note 20): Esc closes an open panel before it opens the menu
        if (_point) { if (c.ChosenBuilding < 0 || input.Take("Escape") || input.RightPressed && !input.OverPanel) { _point = false; input.RightPressed = false; return; } if (input.LeftPressed && !input.OverPanel && c.Ground(input.Mouse) is { } spot) { input.LeftPressed = input.LeftDown = input.LeftReleased = false; c.Battle.Give(new Order(OrderKind.Point, c.ChosenBuilding, spot.X, spot.Y)); c.Deeds.Did("order point"); _point = false; } return; } // v0.1.2 (defences W3)
        if (!_rally && !input.Ctrl && input.LeftPressed && !input.OverPanel) { _groupN = 0; _groupOf = -1; c.ChosenBuildings.Clear(); } // a plain click lets the group go
        if (!_rally) return; if (c.ChosenBuilding < 0 || input.Take("Escape") || input.RightPressed && !input.OverPanel) { _rally = false; input.RightPressed = false; return; }
        if (input.LeftPressed && !input.OverPanel && c.Ground(input.Mouse) is { } at) { input.LeftPressed = input.LeftDown = input.LeftReleased = false; foreach (var n in Chosen(c)) c.Battle.Give(new Order(OrderKind.Rally, n, at.X, at.Y)); c.Deeds.Did("rally"); _rally = false; }
    }

    /// <summary>The building in hand, or every one of the group chosen with it (Ctrl+click).</summary>
    private ReadOnlySpan<int> Chosen(PlayContext c) { if (_groupN > 0 && _groupOf == c.ChosenBuilding) return _group.AsSpan(0, _groupN); _group[0] = c.ChosenBuilding; _groupOf = -1; _groupN = 0; return _group.AsSpan(0, c.ChosenBuilding >= 0 ? 1 : 0); }
    /// <summary>For the tests: how many are chosen with the building in hand (1 without a group).</summary>
    public int ChosenCount(PlayContext c) => _groupN > 0 && _groupOf == c.ChosenBuilding ? _groupN : c.ChosenBuilding >= 0 ? 1 : 0;

    /// <summary>v0.1.2 (ui-build W4; B13 gap 25): Ctrl+click on one of our standing buildings (no man under the mouse): it is in hand, and with it every one of its kind on screen.</summary>
    private void ManyOfKind(PlayContext c, PlayInput input)
    {
        if (c.Pick(input.Mouse, 12) >= 0 || c.Ground(input.Mouse) is not { } m) return; var n = _war!.CopyBuildings(_all); _allN = n; var hit = -1;
        for (var i = 0; i < n && hit < 0; i++) { ref var b = ref _all[i]; if (b.Side == Side.Humans && !b.Ruin && KindOf(b) is { } k && k.Does != Purpose.Headquarters && Under(b, k, m)) hit = i; }
        if (hit < 0) return; input.LeftPressed = input.LeftDown = input.LeftReleased = false; var kind = _all[hit].Kind; var built = _all[hit].Built >= 1;
        Span<Vector2> view = stackalloc Vector2[4]; var seen = View(c, view); _groupN = 0;
        for (var i = 0; i < n && _groupN < _group.Length; i++) { ref var b = ref _all[i]; if (b.Kind != kind || b.Side != Side.Humans || b.Ruin || b.Built >= 1 != built || i != hit && seen && !InQuad(view, new Vector2(b.X, b.Z))) continue; _group[_groupN++] = b.Number; }
        c.ChosenBuilding = _all[hit].Number; _groupOf = c.ChosenBuilding; c.Deeds.Did("buildings of a kind");
        c.ChosenBuildings.Clear(); if (_groupN > 1) for (var i = 0; i < _groupN; i++) c.ChosenBuildings.Add(_group[i]); // Wave 4 join: the commands see the same group (number keys, Look at selected; rtsui)
    }
    private static bool Under(in BuildingNow b, BuildingInfo k, Vector2 m) { float dx = m.X - b.X, dz = m.Y - b.Z; var (sin, cos) = MathF.SinCos(b.Yaw); return MathF.Abs(dx * cos - dz * sin) < MathF.Max(1.5f, k.HalfWide) + 1.2f && MathF.Abs(dx * sin + dz * cos) < MathF.Max(1.5f, k.HalfDeep) + 1.2f; }
    /// <summary>The ground seen in the window, as four corners (false: part of it is sky; then every one counts).</summary>
    private bool View(PlayContext c, Span<Vector2> q)
    {
        Span<Vector2> at = [Vector2.Zero, new(_window.X, 0), _window, new(0, _window.Y)]; for (var i = 0; i < 4; i++) { if (c.Ground(at[i]) is not { } g) return false; q[i] = g; } return true;
    }
    private static bool InQuad(ReadOnlySpan<Vector2> q, Vector2 p) { var sign = 0; for (var i = 0; i < 4; i++) { var a = q[i]; var b = q[(i + 1) & 3]; var cross = (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X); var s = MathF.Sign(cross); if (s == 0) continue; if (sign == 0) sign = s; else if (s != sign) return false; } return true; }

    /// <summary>v0.1.2 (ui-build W4; B13 gap 49): the next building of ours with nothing to do, in hand and looked at; the count is on the top bar.</summary>
    public void NextIdle(PlayContext c)
    {
        if (_war is null) return; _allN = _war.CopyBuildings(_all); var found = -1;
        for (var k = 1; k <= _allN && found < 0; k++) { var i = (_idleTurn + k) % Math.Max(1, _allN); if (i >= 0 && i < _allN && Idle(_war, _all[i], _kinds, _queue)) found = i; }
        if (found < 0) { c.ChosenBuilding = -1; return; } _idleTurn = found; ref var b = ref _all[found]; c.ChosenBuilding = b.Number; c.Camera.Focus = c.Live.Place(b.X, b.Z); c.Jump(new Vector2(b.X, b.Z), c.Camera.ViewWidthMetres); c.Deeds.Did("idle building");
    }

    private readonly PlaceNow[] _idlePlaces = new PlaceNow[256];
    /// <summary>v0.3.6 (v036-bughand, D23): the bug player's idle building key: the next Great Comb or Burrow of ours that stands with no household waiting to be raised, in hand and looked at.</summary>
    public void NextIdlePlace(PlayContext c)
    {
        if (_war is not IBugWar bw) return; var n = bw.CopyPlaces(_idlePlaces); var found = -1;
        for (var k = 1; k <= n && found < 0; k++) { var i = (_idleTurn + k) % Math.Max(1, n); ref readonly var p = ref _idlePlaces[i]; if (p.State == 1 && p.Queued == 0 && p.Building >= 0 && _war.Building(p.Building, out var b) && b.Side == Side.Bugs && !b.Ruin && b.Built >= 1) found = i; }
        if (found < 0) { c.ChosenBuilding = -1; return; } _idleTurn = found; ref readonly var at = ref _idlePlaces[found]; c.ChosenBuilding = at.Building; c.Camera.Focus = c.Live.Place(at.X, at.Z); c.Jump(new Vector2(at.X, at.Z), c.Camera.ViewWidthMetres); c.Deeds.Did("idle building");
    }

    /// <summary>A building of ours that makes things and does nothing now: a works with nothing chosen or held up, an Ore Mine or farm held up, the ship with nothing to make. A works
    /// that stood down because it holds enough is not idle (it was told so).</summary>
    public static bool Idle(IWar war, in BuildingNow b, IReadOnlyList<BuildingInfo> kinds, QueueNow[] queue)
    {
        if (b.Side != Side.Humans || b.Ruin || b.Built < 1 || b.Doomed || b.Enough || (uint)b.Kind >= (uint)kinds.Count) return false;
        switch (kinds[b.Kind].Does)
        {
            case Purpose.Works: return b.Recipe < 0 || b.Why != "";
            case Purpose.Mine or Purpose.Farm: return b.Why != "";
            case Purpose.Headquarters or Purpose.Muster /* v0.3.4 (v034-garrison, B10) */: { var n = war.CopyQueue(b.Number, queue); for (var i = 0; i < n; i++) if ((uint)queue[i].Make < (uint)war.Makes.Count && war.Makes[queue[i].Make].Made != Made.Research) return false; return true; }
            default: return false;
        }
    }
    private static readonly BuildingNow[] IdleAll = new BuildingNow[IWar.MostBuildings + 64]; private static readonly QueueNow[] IdleQueue = new QueueNow[64];
    /// <summary>How many of our buildings are idle (the top bar's count; the window's thread only).</summary>
    public static int IdleCount(IWar war) { var kinds = war.BuildingKinds; var n = war.CopyBuildings(IdleAll); var m = 0; for (var i = 0; i < n; i++) if (Idle(war, IdleAll[i], kinds, IdleQueue)) m++; return m; }

    private void Ask()
    {
        var w = _war!; _asked = w.Tick; _makes = w.Makes; _recipes = w.Recipes; _kinds = w.BuildingKinds; _linesN = w.CopyLines(_lines); _allN = w.CopyBuildings(_all); _kitN = w.CopyKits(_kits);
    }

    private BuildingInfo? KindOf(in BuildingNow b) => b.Kind >= 0 && b.Kind < _kinds.Count ? _kinds[b.Kind] : null;

    // ---- v0.1.1 (cards, A4 note 26, the owner): what is made, fitted or chosen is a picture tile with its name and price in icons (a number red while there is less in store);
    // grey with a short red reason when it can't be had now. Resting the mouse on a tile shows its card beside the panel: the big picture, the name, the price, the time, the crew taken
    // from idle workers, what it is, and in red why not. A window with no icons (the tests' paper) gets plain buttons of the same names.
    private readonly CostCard.Stock _have = new(); private readonly Dictionary<int, string> _many = [];
    /// <summary>How many tiles go on a line of the open panel, and how wide each is.</summary>
    private static (int Across, float Wide) Tiles(IUi ui) { var room = ui is Ui u ? u.Room : Wide - 20; var across = Math.Max(1, (int)((room + 7) / (UiStyle.Tile + 7))); return (across, MathF.Max(UiStyle.Tile, (room - (across - 1) * 7) / across)); }
    /// <summary>The i-th tile of a list (ui.Call its name first). True when clicked and it can be had.</summary>
    private bool Tile(IUi ui, int i, (int Across, float Wide) t, string picture, string label, string? off, in Cost cost, float seconds, string means, int crew, bool now = false)
    {
        var at = _tileN++; _keyHit = _lettersOn && at == _keyTile && off is null; // v0.3.4 (v034-hand, B29): the build letter of this tile was pressed
        if (i % t.Across != 0) ui.SameLine(); if (ui is not Ui u) return ui.Tile(picture, label, t.Wide, off) || _keyHit;
        var clicked = u.Tile(picture, label, t.Wide, off, cost, _have.Have); var spot = u.LastTile; if (now) ui.Box(spot.At + new Vector2(0, spot.Size.Y - UiStyle.Underline), new Vector2(spot.Size.X, UiStyle.Underline), Ui.Orange);
        if (_lettersOn && at < WarBar.Letters.Length) ui.TextAt(spot.At + new Vector2(5, 3), WarBar.Letters[at], Ui.Glow, 12); // its letter in the corner, as the build list's
        if (u.LastHover) u.Card(picture, label, means, cost, seconds, _have.Have, crew, off); return clicked || _keyHit;
    }

    // ---- v0.3.4 (v034-hand, B29): production keys. With one of our making buildings alone in hand (no men, nothing being placed, the build list shut), the twelve build letters
    // (WarBar.Letters, never in W A S D) pick its tiles in the order drawn; Shift+letter queues five (builders.queueMany) where a click would queue one. The ship, a works, the Muster
    // hall (its tiles are drawn with Tile), and for the bug player the Great Comb and a Burrow (BugPanels). Not the fitting hall: its kits repeat for every squad near it.
    private int _tileN, _keyTile = -1; private bool _keyShift, _keyHit, _lettersOn;
    /// <summary>The pressed letter was Shift+letter and its tile is the one being drawn: queue five.</summary>
    private bool KeyShift => _keyHit && _keyShift;
    private void MakeKeys(PlayContext c, PlayInput input)
    {
        if (!MakerInHand(c)) return; c.MakeLetters = true; if (input.Ctrl || input.Alt) return;
        for (var i = 0; i < WarBar.Letters.Length; i++) if (input.Take(WarBar.Letters[i])) { _keyTile = i; _keyShift = input.Shift; c.Deeds.Did("make key"); return; }
    }
    /// <summary>One of ours that makes things is alone in hand: built and standing; the ship, a works or a Muster hall (a war played as the bugs: the Great Comb or a Burrow).</summary>
    private bool MakerInHand(PlayContext c)
    {
        if (c.ChosenBuilding < 0 || c.Chosen.Count > 0 || c.ChosenMan >= 0 || c.HandsN > 0 || c.Planning >= 0 || c.BarOpen || TreeOpen || c.Direct != DirectView.None || c.MapOpen || _rally || _point || !_war!.Building(c.ChosenBuilding, out var b) || b.Ruin || b.Built < 1 || KindOf(b) is not { } k) return false;
        return _bugs ? b.Side == Side.Bugs && k.Does is Purpose.Headquarters or Purpose.Burrow : b.Side == Side.Humans && k.Does is Purpose.Headquarters or Purpose.Works or Purpose.Muster or Purpose.Hangar /* v0.3.10 (v0310-hand) */;
    }
    /// <summary>"Rifle squad (3)": a make's name with how many of it wait (v0.1.2, 3-hour run issue 15), kept once made.</summary>
    private string Waiting(string shown, int n) { var key = (shown, n); if (!_waits.TryGetValue(key, out var s)) _waits[key] = s = $"{shown} ({n})"; return s; }
    private readonly Dictionary<(string, int), string> _waits = [];
    /// <summary>"Makes 50", kept once made.</summary>
    private string Many(int n) { if (n <= 1) return ""; if (!_many.TryGetValue(n, out var s)) _many[n] = s = $"Makes {n}"; return s; }

    public void Draw(PlayContext c, IUi ui)
    {
        var ring = _ringHangar; _ringHangar = -1; // v0.3.10 (v0310-hand, WarPanels.Hangar.cs): taken even when nothing is drawn now, so it never shows late
        if (c.Direct != DirectView.None) return; // Build 5 (owner): first person hides the commander's side panels; T back to commanding brings them back
        if (_war is not { } w || c.MapOpen) return; var at = new Vector2(ui.Size.X - Wide - 8, UiStyle.PanelsY); _bugs = BugUi.Playing(c); _have.Refresh(w, _bugs ? Side.Bugs : Side.Humans); _window = ui.Size;
        if (_bugs) { Bugs(c, ui, w, at); return; } // v0.2.1 (v021-bugui): the bug player's own panels
        if (_supply) Flow(ui); // v0.1.2 (ui-build W4; B13 gap 53): where goods go, on the ground
        RingHangar(ui, ring); Corner(c, ui);
        if (!_tree.Open && !Records.Open) MakeBar(c, ui, w); // v0.3.3 (v033-panel, H10): the Make bar, top left (WarPanels.MakeBar.cs)
        if (_tree.Open) { if (_treeAsked != _asked) { _treeAsked = _asked; _tree.Set(_makes, (s, size) => ui is Ui u ? u.Measure(s, size) : s.Length * size * 0.5f); } _tree.Draw(c, ui, w); return; } // the tree covers the rest
        if (CraftPanel(c, ui, at)) at.X -= Wide + 8; // v0.3.10 (v0310-hand, WarPanels.Craft.cs): an aircraft in hand, never a building too
        else if (c.ChosenBuilding >= 0 && w.Building(c.ChosenBuilding, out var b) && b.Side == Side.Humans && KindOf(b) is { } k) { if (b.Ruin && k.Does == Purpose.Airstrip) c.ChosenBuilding = -1; /* v0.3.10 (v0310-hand): a strip taken down leaves nothing to show */ else { Building(c, ui, at, b, k); at.X -= Wide + 8; } }
        else if (c.ChosenBuilding >= 0 && w.Building(c.ChosenBuilding, out var wb) && wb.Side != Side.Humans && KindOf(wb) is { } wk) { Warren(ui, at, wb, wk); at.X -= Wide + 8; } // v0.1.3 (look, #7)
        if (_supply) Supply(c, ui, at);
    }

    /// <summary>v0.2.1 (v021-bugui): a war played as the bugs: the corner's buttons (Lessons, The swarm, Records), the lessons page over the rest while open, the building in hand
    /// (the Hive's own: BugPanels; one of ours as far as the bugs know it: the read-only card) and the swarm panel.</summary>
    private void Bugs(PlayContext c, IUi ui, IWar w, Vector2 at)
    {
        if (ui.Panel("war buttons", "", new Vector2(ui.Size.X - 156, ui.Size.Y - 280), new Vector2(148, 0), false))
        {
            var lessons = BugUi.Word("panel.lessons", "Lessons"); var swarm = BugUi.Word("panel.swarm", "The swarm");
            ui.Call("panel.grow"); if (ui.Button(BugUi.Word("bar.title", "Grow") + "  (" + KeyMap.Shown(c.Map["build"]) + ")", 124)) c.PanelAsks = "build"; // the build bar's own key, B
            ui.Call("panel.research"); if (ui.Button(_lessons.Open ? lessons + "  (open)" : lessons, 124)) { _lessons.Open = !_lessons.Open; if (_lessons.Open) c.Deeds.Did("open lessons"); }
            ui.Call("panel.supply"); if (ui.Button(_supply ? swarm + "  (open)" : swarm, 124)) { _supply = !_supply; c.Deeds.Did("open supply"); }
            ui.Call("panel.records"); if (ui.Button(Records.Open ? "Records  (open)" : "Records", 124)) Records.Open = !Records.Open;
            ResearchTip(c, ui); // v0.3.2 (playtest, item 9)
        }
        ui.EndPanel();
        if (_lessons.Open) { _lessons.Draw(c, ui, w); return; } // the page covers the rest
        if (c.ChosenBuilding >= 0 && w.Building(c.ChosenBuilding, out var b) && KindOf(b) is { } k)
        {
            if (b.Side == Side.Bugs) { _bug.KeyTile = c.MakeLetters ? _keyTile : -1; _bug.KeyShift = _keyShift; _bug.Letters = c.MakeLetters; _bug.Building(c, ui, at, w, b, k); _keyTile = -1; } else Warren(ui, at, b, k); at.X -= Wide + 8; // v0.3.4 (v034-hand, B29): the raise tiles' letters
        }
        if (_supply) _bug.Swarm(c, ui, at, w);
    }

    /// <summary>The right-hand panels end above the corner's buttons, and scroll (nothing lies over anything else).</summary>
    private static float Tall(IUi ui, Vector2 at) => MathF.Max(160, ui.Size.Y - 290 - at.Y);

    /// <summary>The buttons that open the side's panels.</summary>
    private void Corner(PlayContext c, IUi ui)
    {
        if (ui.Panel("war buttons", "", new Vector2(ui.Size.X - 156, ui.Size.Y - 280), new Vector2(148, 0), false))
        {
            ui.Call("panel.research"); if (ui.Button(_tree.Open ? "Research  (open)" : "Research", 124)) { _tree.Open = !_tree.Open; if (_tree.Open) c.Deeds.Did("open research"); }
            ui.Call("panel.supply"); if (ui.Button(_supply ? "Supply  (open)" : "Supply", 124)) { _supply = !_supply; c.Deeds.Did("open supply"); }
            ui.Call("panel.records"); if (ui.Button(Records.Open ? "Records  (open)" : "Records", 124)) Records.Open = !Records.Open; // v0.1.2 (app; B13 gap 54)
            ResearchTip(c, ui); // v0.3.2 (playtest, item 9)
        }
        ui.EndPanel();
    }

    private string _researchKey = "", _researchTip = "";
    /// <summary>v0.3.2 (playtest, item 9): the Research (the bugs: Lessons) button's key on hover, read from the player's keys and made again only when it changes. Supply and Records have none.</summary>
    private void ResearchTip(PlayContext c, IUi ui)
    {
        var k = c.Map["research"]; if (!ReferenceEquals(k, _researchKey)) { _researchKey = k; _researchTip = "Key: " + KeyMap.Shown(k); }
        if (ui is Ui u && u.Where("panel.research", out var p)) ui.Hint(p.At, p.Size, _researchTip);
    }

    // ---- The building in hand

    /// <summary>A bunker of ours with men inside: "Leave" sends each squad inside to just behind its door (a move elsewhere takes them out; Stop and Hold keep them in). The bodies are read only on the click.</summary>
    private static void Bunker(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (b.Side != Side.Humans || b.Inside <= 0) return;
        ui.Text($"Inside: {b.Inside} of {b.Room}", Ui.Bone, 14); ui.Call("bunker.leave");
        if (!ui.Button("Leave", 120)) return;
        float x = b.X - MathF.Sin(b.Yaw) * (k.HalfDeep + 5), z = b.Z - MathF.Cos(b.Yaw) * (k.HalfDeep + 5); var sent = new HashSet<int>();
        foreach (ref readonly var m in c.Battle.Bodies) if (m.Side == Side.Humans && m.Within == b.Number && WhereIs.InBuilding(m.Where) && c.Battle.GroupOf(m.Id) is >= 0 and var g && sent.Add(g)) c.Battle.Give(new Order(OrderKind.Move, g, x, z));
        c.Deeds.Did("bunker leave");
    }

    private void Building(PlayContext c, IUi ui, Vector2 at, in BuildingNow b, BuildingInfo k)
    {
        if (!ui.Panel("building", k.Shown, at, new Vector2(Wide, Tall(ui, at)), false)) { ui.EndPanel(); return; }
        var many = ChosenCount(c); if (many > 1) ui.Text(Count(many), Ui.Glow, 15); // v0.1.2 (ui-build W4): several of one kind
        if (k.Does == Purpose.Airstrip) { Airstrip(c, ui, b, k); ui.EndPanel(); return; } // v0.3.10 (v0310-hand, WarPanels.Strip.cs)
        if (k.Does is Purpose.Depot or Purpose.Crate or Purpose.Magazine /* v0.3.4 (contract; v034-stores) */) { Holder(c, ui, b, k); ui.EndPanel(); return; } // v0.1.1 (A2, the owner): a supply depot or an ammo crate only shows what it holds
        if (k.Means != "") ui.Text(k.Means, Ui.Dim, 14); // v0.1.3 (#35, the owner: "Trench should be very simple"): the trench says nothing more than its name
        BurningLine(ui, b); // v0.3.5 (contract; v035-siege, C13): "Burning" while it burns (Play/WarPanels.V035.cs)
        if (b.Ruin) ui.Text("In ruins. " + WarLabels.RuinWords + ".", Amber, 14); // v0.3.4 (v034-hand for v034-hive, B15)
        else if (b.Built < 1) ui.Text($"Being built, {WarBar.Done(b.Built)}%{WarLabels.Left(b.Built, b.Gain)}{(b.Why != "" ? ". " + b.Why : "")}", Amber, 14); // v0.3.4 (v034-hand, B20): and about how long is left
        else if (b.Why != "") ui.Text(b.Why, Amber, 14);
        if (b.HealthFull > 0 && !k.Does.IsDug()) /* v0.1.3 (#35): a dug line has no health that could drop (a shell's crater reshapes the ground itself): none shown */ ui.Text($"Health {b.Health / b.HealthFull * 100:0}%{(b.CrewFull > 0 && b.CrewMost <= 0 ? $"    Labourers {b.Crew} of {b.CrewFull}" : "")}", Ui.Bone, 14); // v0.3.2 (v032-workers): our own sites' crew has its own row with - and + (CrewRow, WarPanelsCrew.cs)
        _tileN = 0; _lettersOn = c.MakeLetters && b.Number == c.ChosenBuilding; // v0.3.4 (v034-hand, B29): the making tiles below carry the build letters
        if (!b.Ruin && b.Built >= 1)
            switch (k.Does)
            {
                case Purpose.Headquarters: Headquarters(c, ui, b); break;
                case Purpose.Works: Works(c, ui, b, k); break;
                case Purpose.Bunker: Bunker(c, ui, b, k); break;
                case Purpose.Fitting: Fitting(c, ui, b, k); break;
                case Purpose.Home: Home(ui, b); MusterPanel(c, ui, b, k); break; // v0.1.2 (economy W1). v0.3.4 (v034-garrison, B23): the Quarters' line (Play/WarPanels.Muster.cs; nothing for a plain home)
                case Purpose.Light: Spotlight(c, ui, b); break; // v0.1.2 (defences W3)
                case Purpose.Muster: MusterPanel(c, ui, b, k); break; // v0.3.4 (contract; v034-garrison: Play/WarPanels.Muster.cs)
                case Purpose.Hangar: Hangar(c, ui, b, k); break; // v0.3.10 (v0310-hand: Play/WarPanels.Hangar.cs)
                default: if (k.Fixed && b.Beds > 0) Home(ui, b); break; // v0.3.4 (v034-garrison, B23): the Foundry stack and the Mast keep their beds
            }
        _lettersOn = false; _keyTile = -1;
        if (!b.Ruin && b.Built >= 1) { CrewRow(c, ui, b, k); RecrewRow(c, ui, b, k); /* v0.3.5 (contract; v035-orders, C11): Crew it again (Play/WarPanels.V035.cs) */ FlagRow(c, ui, b, k); KitRows(c, ui, b, k); } // v0.3.2 (contract; WarPanelsV032.cs): v032-workers, v032-field, v032-orbit
        if (k.Does is not (Purpose.Headquarters or Purpose.Home or Purpose.Cradle /* v0.3.5 (v035-raid): a cradle holds no goods */ or Purpose.Hangar /* v0.3.10 (v0310-hand): its own panel has it */)) Store(ui, b);
        ui.Space(4); if (k.Does is not (Purpose.Headquarters or Purpose.Cradle /* v0.3.5 (v035-raid): never taken down */) && !k.Fixed /* v0.3.4 (contract; v034-garrison): the ship and its sections, whatever they do */ && !(k.Does == Purpose.Home && !k.CanBuild) /* v0.3.3 (v033-ages): a section of the ship is never taken down */)
        {
            Improve(c, ui, b, k); // v0.1.2 (ui-build W4; B13 gap 47)
            ui.Call("building.remove"); if (ui.Button(b.Doomed ? "Keep it" : b.Built < 1 ? "Cancel" /* v0.3.4 (v034-hand, B29): a site not yet built is cancelled, all paid back */ : "Deconstruct", 140, b.Doomed ? null : StripBook.Of(c).WhyHeld(_war!, Chosen(c)) /* v0.3.10 (v0310-hand): "Aircraft inside" */)) { var keep = b.Doomed; foreach (var n in Chosen(c)) if (_war!.Building(n, out var one)) c.Battle.Give(new Order(OrderKind.Deconstruct, n, one.X, one.Z, one.X, one.Z, Then: keep)); c.Deeds.Did(keep ? "keep" : "deconstruct"); if (b.Built < 1) c.ChosenBuilding = -1; } // Build 5 (item 11): smart Deconstruct replaces "Take it down"; v0.1.2: to every one chosen
            if (b.Doomed) ui.Text("Marked for Deconstruct", Ui.Dim, 13);
        }
        ui.EndPanel();
    }

    /// <summary>v0.1.3 (look, playtest #7): a chosen Warren (or the Hive): its health, the rooms cleared, and the floor the cutaway shows (Floor up / Floor down step it). Nothing to order.</summary>
    private static void Warren(IUi ui, Vector2 at, in BuildingNow b, BuildingInfo k)
    {
        if (!ui.Panel("building", k.Shown, at, new Vector2(Wide, 0), false)) { ui.EndPanel(); return; }
        if (b.HealthFull > 0) ui.Text($"Health {b.Health / b.HealthFull * 100:0}%", Ui.Bone, 14);
        if (b.RoomsAll > 0) ui.Text($"Rooms cleared {b.RoomsCleared} of {b.RoomsAll}", b.Secured >= 0 ? Green : Ui.Bone, 14);
        if (Dirtside.Places.CutAway.FloorShown(b.Number, out var floor, out var floors)) ui.Text($"Floor {floor + 1} of {floors}", Ui.Bone, 14);
        ui.EndPanel();
    }

    private readonly Dictionary<int, string> _counts = [];
    /// <summary>"4 chosen", kept once made.</summary>
    private string Count(int n) { if (!_counts.TryGetValue(n, out var s)) _counts[n] = s = $"{n} chosen"; return s; }

    /// <summary>v0.1.2 (ui-build W4; B13 gap 47): "Improve: Bunkhouse" where research gave a better kind of this one (war.json "improves"): Engineers build it here, over this one, which
    /// works until it is finished. Grey with the rules' reason where it can't be (the price is not a reason: it waits for goods).</summary>
    private void Improve(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (b.Built < 1 || b.Ruin || b.Doomed) return;
        foreach (var better in _kinds)
        {
            if (better.Improves != k.Name || better.Side != Side.Humans || !better.CanBuild || better.Locked != "") continue; var o = new Order(OrderKind.Build, -1, b.X, b.Z, b.X, b.Z, better.Number, Force: true); var g = _war!.CanBuild(o);
            ui.Call("building.improve." + better.Name); var words = Improving(better.Shown);
            if (ui is Ui u ? u.IconButton("order.improve", words, Wide - 28, g.Can ? null : g.Why) : ui.Button(words, Wide - 28)) { foreach (var n in Chosen(c)) if (_war.Building(n, out var one)) c.Battle.Give(o with { X = one.X, Z = one.Z, ToX = one.X, ToZ = one.Z }); c.Deeds.Did("improve " + better.Name); }
        }
    }
    private readonly Dictionary<string, string> _improving = [];
    private string Improving(string shown) { if (!_improving.TryGetValue(shown, out var s)) _improving[shown] = s = $"Improve: {shown}"; return s; }

    /// <summary>A fitting hall (plan K): for every squad of soldiers within its reach, a button for each kit (grey: "Needs X", or it has it); a chosen squad further off can be
    /// called in. Then the kits, their prices, and what waits. Veterancy is never here: it is earned in battle.</summary>
    private void Fitting(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        ui.Space(4); ui.Text("Fit a squad near the hall with kit", Ui.Bone, 15); var reach = MathF.Max(k.HalfWide, k.HalfDeep) + k.Reach; var here = 0;
        if (c.Sight is { } sight) foreach (ref readonly var g in sight.Groups)
        {
            if (g.Side != Side.Humans || g.Kind != GroupKind.Squad || g.Able == 0 || !g.Player) continue; var far = Vector2.Distance(new Vector2(g.X, g.Z), new Vector2(b.X, b.Z));
            if (far > reach)
            {
                if (!c.Chosen.Contains(g.Number)) continue; ui.Text($"Squad {g.Number + 1} is {far:0} m away.", Amber, 13); ui.SameLine(); ui.Call("fitting.come");
                if (ui.Button("Come here", 120)) { c.Battle.Give(new Order(OrderKind.Move, g.Number, b.X + MathF.Sin(b.Yaw) * (k.HalfDeep + 6), b.Z + MathF.Cos(b.Yaw) * (k.HalfDeep + 6))); c.Deeds.Did("fitting come"); } continue;
            }
            here++; var has = ""; for (var i = 0; i < _kitN; i++) if ((g.Kits & 1u << _kits[i].Number) != 0) has += (has == "" ? "" : ", ") + _kits[i].Shown.ToLowerInvariant();
            ui.Text($"Squad {g.Number + 1}{(g.Squads > 1 ? $" ({g.Squads} squads joined)" : "")}: {(has == "" ? "no kit yet" : has)}", Ui.Bone, 14); var tiles = Tiles(ui);
            for (var i = 0; i < _kitN; i++)
            {
                var kit = _kits[i]; var off = kit.Locked != "" ? "Needs Research" : (g.Kits & 1u << kit.Number) != 0 ? "Has it" : null;
                ui.Call($"kit.{kit.Name}.{g.Number}"); if (Tile(ui, i, tiles, CostCard.KitPicture(kit.Name), kit.Shown, off, kit.Cost, kit.Seconds, kit.Means, 0)) { c.Battle.Give(new Order(OrderKind.Make, b.Number, g.Number + 1, What: kit.Number)); c.Deeds.Did("kit " + kit.Name); }
            }
        }
        if (here == 0) ui.Text("No squad near", Ui.Dim, 13);
        var n = _war!.CopyQueue(b.Number, _queue); for (var i = 0; i < n; i++)
        {
            var q = _queue[i]; var name = q.Make >= 0 && q.Make < _kitN ? _kits[q.Make].Shown : "Kit"; ui.Call($"queue.kit.{i}");
            if (ui.Button($"{name}{(q.Part > 0 ? $"  {q.Part * 100:0}%" : q.Paid ? "  paid" : "")}{(q.Why != "" ? "  (" + q.Why + ")" : "")}   x", Wide - 28)) { c.Battle.Give(new Order(OrderKind.Unmake, b.Number, What: i)); c.Deeds.Did("unmake"); }
        }
    }

    /// <summary>v0.1.2 (economy W1): a home: its beds, and the population over the whole side (the cap the homes give).</summary>
    /// <summary>v0.1.2 (defences W3): a spotlight: Point (the next click on the ground: it turns there and holds) and Sweep (back to sweeping its arc).</summary>
    private void Spotlight(PlayContext c, IUi ui, in BuildingNow b)
    {
        ui.Call("order.point"); if (ui is Ui u ? u.IconButton("order.point", _point ? "[Point]" : "Point", 140, null, _point) : ui.Button(_point ? "[Point]" : "Point", 140)) { _point = !_point; _rally = false; if (_point) c.Deeds.Did("point"); }
        ui.SameLine(); ui.Call("order.sweep"); if (ui is Ui u2 ? u2.IconButton("order.sweep", "Sweep", 140, null, false) : ui.Button("Sweep", 140)) { _point = false; c.Battle.Give(new Order(OrderKind.Sweep, b.Number)); c.Deeds.Did("order sweep"); }
        if (_point) ui.Text("Click where it points", Ui.Dim, 13);
    }

    private void Home(IUi ui, in BuildingNow b)
    {
        var w = _war!.War; ui.Text($"Population {w.Population} / {w.PopulationCap}", w.Population >= w.PopulationCap ? Amber : Ui.Bone, 14); ui.Text($"Its beds add {b.Beds} to the limit", Ui.Dim, 13); // v0.1.8 (ui, lead's note 2): which number limits what
    }

    /// <summary>The ship: two lines, one for research and one for people, vehicles and officers. Several wait in each; the first goes on. v0.1.2: its bunks count toward the cap;
    /// each make's tile says how many of it wait (3-hour run issue 15).</summary>
    private void Headquarters(PlayContext c, IUi ui, in BuildingNow b)
    {
        StudyLine(ui, b); // v0.3.5 (contract; v035-raid, C17): "Study 2:10" while a young is studied here (Play/WarPanels.V035.cs)
        var w = _war!.War; ui.Text($"Population {w.Population} / {w.PopulationCap}", w.Population >= w.PopulationCap ? Amber : Ui.Bone, 14); ui.Text($"Its bunks add {b.Beds} to the limit; homes add the rest", Ui.Dim, 13); // v0.1.8 (ui, lead's note 2): the bunks are part of the limit, not a second count
        ui.Space(4); ui.Text("Make", Ui.Bone, 15); var queued = _war.CopyQueue(b.Number, _queue);
        var making = -1; for (var i = 0; i < queued; i++) if ((uint)_queue[i].Make < (uint)_makes.Count && _makes[_queue[i].Make].Made != Made.Research) { making = _queue[i].Make; break; } // v0.3.3 (v033-panel): the one being made now is underlined, as at the works
        var n = 0; var tiles = Tiles(ui); foreach (var m in _makes)
        {
            if (m.Side != Side.Humans || m.Made is Made.Research or Made.Craft /* v0.3.10 (v0310-hand): made at a hangar */) continue; ui.Call("make." + m.Name); var waits = 0; var last = -1; var loop = false; for (var i = 0; i < queued; i++) if (_queue[i].Make == m.Number) { waits++; last = i; loop |= _queue[i].Repeat; }
            var clicked = Tile(ui, n++, tiles, CostCard.MakePicture(m.Name), waits > 0 ? Waiting(m.Shown, waits) : m.Shown, m.Why != "" ? m.Why : null, m.Cost, m.Seconds, m.Means, m.Crew, m.Number == making);
            var u = ui as Ui; if (u is not null && loop) Loop(u, u.LastTile);
            MakeClicks(c, b.Number, m, waits, last, loop, clicked, u is { Shift: true } || KeyShift /* v0.3.4 (v034-hand): Shift+letter */, u?.RightOnLastTile == true); // v0.3.3 (v033-panel, H10): the clicks shared with the Make bar (WarPanels.MakeBar.cs)
        }
        Queue(c, ui, b, false); /* v0.1.1b (tutorial-run note 17): the waiting ones only, as buttons with their x; no heading, no "Nothing queued" */ ui.Space(4); ui.Text("Research", Ui.Bone, 15); Queue(c, ui, b, true); ui.Call("ship.research"); if (ui.Button(_tree.Open ? "Research tree (open)" : "Research tree  (I)", 180)) { _tree.Open = !_tree.Open; if (_tree.Open) c.Deeds.Did("open research"); } /* the tree itself is in the research tree, so this one stays short */
        ui.Space(4); ui.Call("rally"); if (ui.Button(_rally ? "Click on the ground" : "Meeting point", 180)) _rally = !_rally; // v0.1.1b (note 17): the button alone
    }


    /// <summary>The loop mark in a make tile's corner: it is made again and again (its icon; a small word on a window without the sheet).</summary>
    private static void Loop(Ui u, UiPlace spot) => Loop(u, spot, MathF.Max(14, UiStyle.Tile * 0.3f));
    /// <summary>v0.3.3 (v033-panel): the same at a given size (the Make bar's smaller tiles).</summary>
    private static void Loop(Ui u, UiPlace spot, float size)
    {
        var at = spot.At + new Vector2(spot.Size.X - size - 3, 3);
        if (!u.Icon("order.repeat", at, size)) { u.Box(at, new Vector2(size), Ui.Orange, 3); u.TextAt(at + new Vector2(size / 2, size / 2 - 7), "R", Ui.Bone, 11, true); }
    }

    /// <summary>v0.1.2 (ui-build W4; B13 gap 53): while Supply is open, a faint line on the ground from each building to where its goods go: thicker for more carriers on it, amber
    /// where they wait, red where it is cut.</summary>
    private void Flow(IUi ui)
    {
        var look = InterfaceData.Now.Flow;
        for (var i = 0; i < _linesN; i++)
        {
            ref var l = ref _lines[i]; if (!_war!.Building(l.From, out var f) || !_war.Building(l.To, out var t)) continue;
            var ink = l.State switch { LineState.Cut => Ink(look.Cut), LineState.Waiting => Ink(look.Waiting), LineState.Moving => Ink(look.Moving), _ => Ink(look.Moving) with { W = Ink(look.Moving).W * 0.5f } };
            var width = MathF.Min(look.Widest, look.Width + look.PerCarrier * Math.Max(0, l.Trucks)); var a = new Vector2(f.X, f.Z); var e = new Vector2(t.X, t.Z); ui.Line(a, e, ink, width);
            if (l.State == LineState.Cut && float.IsFinite(l.X + l.Z) && (l.X != 0 || l.Z != 0)) ui.Ring(new Vector2(l.X, l.Z), 2, ink, 2);
        }
    }
    private static Vector4 Ink(float[] c) => c is { Length: >= 4 } ? new Vector4(c[0], c[1], c[2], c[3]) : Vector4.One;

    /// <summary>What waits in one of the two lines. A click takes one back and pays it back.</summary>
    private void Queue(PlayContext c, IUi ui, in BuildingNow b, bool research)
    {
        var n = _war!.CopyQueue(b.Number, _queue); var shown = 0; for (var i = 0; i < n; i++)
        {
            var q = _queue[i]; if (q.Make < 0 || q.Make >= _makes.Count || (_makes[q.Make].Made == Made.Research) != research) continue; var m = _makes[q.Make];
            var words = $"{m.Shown}{(q.Part > 0 ? $"  {q.Part * 100:0}%" : q.Paid ? "  paid" : "")}{(q.Why != "" ? "  (" + q.Why + ")" : "")}"; ui.Call($"queue.{(research ? "research" : "make")}.{shown}");
            if (ui.Button(words + "   x", Wide - 28)) { c.Battle.Give(research ? new Order(OrderKind.Research, -1, -1, What: q.Make) : new Order(OrderKind.Unmake, b.Number, What: i)); c.Deeds.Did(research ? "research remove" : "unmake"); } shown++;
        }
    }

    /// <summary>A works: what it makes, chosen from its own recipes. The gun works has the guns and the armed truck.</summary>
    private void Works(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        ui.Space(4); if (b.Enough && b.Recipe >= 0 && b.Recipe < _recipes.Count) ui.Text("Starts again when stock runs low", Ui.Dim, 14); // v0.1.8 (ui, item 3): stood down, so no green "Makes" under the amber reason (which names the goods)
        else ui.Text(b.Recipe >= 0 && b.Recipe < _recipes.Count ? $"Makes {_recipes[b.Recipe].Shown.ToLowerInvariant()}{(b.Busy > 0 ? $": {b.Busy * 100:0}%" : "")}" : "Choose what to make:", b.Recipe >= 0 ? Green : Amber, 15);
        var n = 0; var tiles = Tiles(ui); foreach (var r in _recipes)
        {
            if (r.Building != k.Name) continue; ui.Call("recipe." + WarBar.Key(r.Shown)); // the one making now is underlined
            if (Tile(ui, n++, tiles, CostCard.RecipePicture(r.Name, r.Makes), r.Shown, r.Locked != "" ? "Needs Research" : null, r.From, r.Seconds, Many(r.Many), r.Crew, r.Number == b.Recipe)) { foreach (var one in Chosen(c)) c.Battle.Give(new Order(OrderKind.Switch, one, What: r.Number)); c.Deeds.Did("recipe " + WarBar.Key(r.Shown)); } // v0.1.2: to every one chosen
        }
        if (b.Recipe >= 0 || ChosenCount(c) > 1) { ui.Call("recipe.none"); if (ui.Button("Stop production", 140)) foreach (var one in Chosen(c)) c.Battle.Give(new Order(OrderKind.Switch, one, What: -1)); }
    }

    private void Store(IUi ui, in BuildingNow b)
    {
        var n = _war!.CopyStore(b.Number, _store); if (n == 0) return; string s = "", shared = ""; for (var i = 0; i < n; i++) { ref var g = ref _store[i]; if (g.Has == 0 && g.Coming == 0) continue; var one = $"{_war.NameOf(g.Good)} {g.Has}{(g.Coming > 0 ? $" ({g.Coming} coming)" : "")}"; /* v0.1.8 round 2 (item 6): as the hover says it */ if (g.Shared) shared += (shared == "" ? "" : "   ") + one; else s += (s == "" ? "" : "   ") + one; }
        if (shared != "") ui.Text("All linked stores: " + shared, Ui.Bone, 14); // v0.1.8 (ui, item 23): the ship's pooled goods are every linked store's together
        if (s != "") ui.Text("Holds: " + s, Ui.Bone, 14); // v0.1.8 (ui, item 29): no "Holds nothing." line beside a label that lists the goods at 0
    }

    /// <summary>v0.1.1 (A2, the owner): a supply depot or an ammo crate: its name (the panel's title), health, what it holds and the most it holds ("Laser cartridges 120 / 200"),
    /// nothing else. Ammunition it has none of is red. v0.1.2 (crates W2, B2): an ammo crate isn't built, so it has no Deconstruct; it shows its three kinds with a switch for each
    /// (lit: that kind is put in it; off: never, what is in it stays and can still be taken).</summary>
    private void Holder(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (b.Ruin) ui.Text("In ruins", Amber, 14); else if (b.Built < 1) ui.Text($"Being built, {WarBar.Done(b.Built)}%{WarLabels.Left(b.Built, b.Gain)}", Amber, 14); // v0.3.4 (v034-hand, B20)
        if (b.HealthFull > 0) ui.Text($"Health {b.Health / b.HealthFull * 100:0}%", Ui.Bone, 14);
        if (b.Ruin || b.Built < 1) return; DepotRows(c, ui, b, k); /* v0.3.2 (contract; v032-field): "Running short", the fall-back flag */ var n = _war!.CopyStore(b.Number, _store);
        if (k.Does == Purpose.Crate) { Crate(c, ui, b, n); return; }
        // v0.1.8 (ui, item 23): a linked depot's pooled goods are every linked store's together ("Iron 135 / 700" was the network's, not this depot's), so they stand under their own heading
        var any = false; for (var i = 0; i < n; i++) if (_store[i].Shared && _store[i].Has > 0) any = true; if (any) { ui.Text("All linked stores", Ui.Dim, 13); HolderLines(ui, n, true); ui.Text("This depot", Ui.Dim, 13); }
        HolderLines(ui, n, false);
    }

    private void HolderLines(IUi ui, int n, bool shared)
    {
        for (var i = 0; i < n; i++) { ref var g = ref _store[i]; if (g.Shared != shared) continue; var ammo = g.Good is Good.Cartridges or Good.Shells or Good.Rockets; if (!ammo && g.Has == 0 || g.Most <= 0 && g.Has == 0) continue; var ink = ammo && g.Has == 0 ? Red : Ui.Bone; if (ui is Ui u) u.Holding(g.Good, g.Has, Math.Max(g.Most, g.Has), ink, name: _war!.NameOf(g.Good)); else ui.Text($"{_war!.NameOf(g.Good)} {g.Has} / {Math.Max(g.Most, g.Has)}", ink, 14); }
    }

    private static readonly Good[] CrateGoods = [Good.Cartridges, Good.Shells, Good.Rockets];
    private static readonly string[] CrateSwitches = ["crate.takes.ammo", "crate.takes.shells", "crate.takes.rockets"], CrateWords = ["Cartridges", "Shells", "Rockets"];
    /// <summary>v0.1.2 (crates W2): an ammo crate's three kinds, each "has / most" (most: what a crate holds of it, war.json supply), and the three switches in a row.</summary>
    private void Crate(PlayContext c, IUi ui, in BuildingNow b, int n)
    {
        var su = c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Supply : null;
        for (var j = 0; j < CrateGoods.Length; j++)
        {
            var good = CrateGoods[j]; var has = 0; for (var i = 0; i < n; i++) if (_store[i].Good == good) has = _store[i].Has;
            var most = Math.Max(has, good switch { Good.Cartridges => su?.CrateCartridges ?? 0, Good.Shells => su?.CrateShells ?? 0, _ => su?.CrateRockets ?? 0 }); var on = (b.Takes & 1 << j) != 0; var ink = !on ? Ui.Dim : has == 0 ? Red : Ui.Bone;
            if (ui is Ui u) u.Holding(good, has, most, ink, name: _war!.NameOf(good)); else ui.Text($"{_war!.NameOf(good)} {has} / {most}", ink, 14);
        }
        ui.Space(4); var wide = MathF.Floor((Wide - 2 * UiStyle.Pad - 2 * 7) / 3);
        for (var j = 0; j < CrateSwitches.Length; j++)
        {
            if (j > 0) ui.SameLine(); var name = CrateSwitches[j]; var on = (b.Takes & 1 << j) != 0; ui.Call(name);
            if (ui is Ui u ? u.IconButton(name, CrateWords[j], wide, null, on) : ui.Button(on ? "[" + CrateWords[j] + "]" : CrateWords[j], wide)) { c.Battle.Give(new Order(OrderKind.Takes, b.Number, What: b.Takes ^ 1 << j)); c.Deeds.Did("crate takes"); }
        }
    }

    /// <summary>v0.1.1b (tutorial-run note 30): one line of supply that needs the player: held up (no labourer free) or cut. "Ore Mine to supply depot: waiting for carriers".</summary>
    private void Line(IUi ui, in LineNow l)
    {
        var from = _war!.Building(l.From, out var f) && KindOf(f) is { } k ? k.Shown : "?"; var to = _war.Building(l.To, out var t) && KindOf(t) is { } k2 ? k2.Shown : "?";
        ui.Text($"{from} to {to.ToLowerInvariant()}: {(l.Why == "" ? "" : char.ToLowerInvariant(l.Why[0]) + l.Why[1..])}", l.State == LineState.Cut ? Red : Amber, 14);
    }
    private static bool Stuck(in LineNow l) => l.State == LineState.Cut || l.State == LineState.Waiting && l.Why is not ("" or "Nothing there to bring");

    // ---- The side's panels

    /// <summary>The Supply panel, short (v0.1.1b, note 30): labourers, goods running low, and only the lines that are held up or cut.</summary>
    private void Supply(PlayContext c, IUi ui, Vector2 at)
    {
        if (ui.Panel("supply", "Supply", at, new Vector2(Wide, Tall(ui, at)), false))
        {
            var w = _war!.War; ui.Text($"Labourers {w.Labourers}: {Math.Max(0, w.Labourers - w.Carrying - w.LabourersIdle)} at work, {w.Carrying} carrying, {w.LabourersIdle} idle", Ui.Bone, 14); // v0.1.2 (3-hour run issue 1)
            ui.Text($"Population {w.Population} / {w.PopulationCap}", w.Population >= w.PopulationCap ? Amber : Ui.Dim, 14);
            var low = ""; var n = _war.CopyStocks(Side.Humans, _stock); for (var i = 0; i < n; i++) { ref var s = ref _stock[i]; if (s.Out > s.In && s.Ready < (s.Out - s.In) * 5) low += (low == "" ? "" : ", ") + _war.NameOf(s.Good).ToLowerInvariant(); }
            if (low != "") ui.Text("Running low: " + low, Amber, 14);
            for (var i = 0; i < _linesN; i++) if (Stuck(_lines[i])) Line(ui, _lines[i]);
            // v0.1.2 (3-hour run issue 9): buildings held up for hands, each kind of want kept apart: no crew, waiting for carriers, waiting for diggers.
            var shown = 0; var stopped = 0; for (var i = 0; i < _allN; i++)
            {
                ref var b = ref _all[i]; if (b.Side != Side.Humans || b.Ruin || KindOf(b) is not { } k) continue; if (b.Enough) { stopped++; continue; } // v0.1.8 (ui, item 3): stood down on purpose: counted, below, never in place of a real want
                if (shown >= 10 || !(b.Why.StartsWith("No crew", StringComparison.Ordinal) || b.Why is "Waiting for carriers" or "Waiting for diggers" or "Waiting for a supply depot")) continue;
                ui.Text($"{k.Shown}: {b.Why}", Amber, 14); shown++;
            }
            if (stopped > 0) ui.Text(stopped == 1 ? "1 building stopped, enough in store" : $"{stopped} buildings stopped, enough in store", Ui.Dim, 14); // grey, as its "II" mark: nothing to do
        }
        ui.EndPanel();
    }

    public void Dispose() { }
}
